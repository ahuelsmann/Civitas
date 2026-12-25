using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using Civitas.Core.AI;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal readonly record struct LiveTelemetrySnapshotInput(
    WorldSeed Seed,
    MultiScaleCampaignSession Campaign,
    MapScale ActiveScale,
    Vector3 CameraTarget,
    float CameraOrthoSize,
    HexCoord? SelectedCoord,
    int? SelectedUnitId,
    HexCoord NearbyAnchorCoord,
    bool IsFogEnabled);

/// <summary>
/// Lightweight, fail-safe local-only telemetry writer exporting live game state (<c>state.json</c>),
/// gameplay event stream (<c>events.jsonl</c>), and F9 viewport snapshots (<c>latest-view.png</c>)
/// under <c>%APPDATA%\Civitas\live-telemetry\</c>.
/// </summary>
internal sealed class LiveCompanionTelemetry
{
    private const int NearbyTileRadius = 6;
    private const long MaxEventsFileBytes = 2L * 1024L * 1024L;

    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions PrettyJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };
    private static readonly JsonSerializerOptions CompactJsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly object _ioLock = new();
    private readonly string _outputDirectory;
    private readonly string _stateFilePath;
    private readonly string _eventsFilePath;
    private readonly string _eventsBackupPath;
    private readonly string _snapshotFilePath;

    public LiveCompanionTelemetry()
        : this(ResolveDefaultDirectory())
    {
    }

    internal LiveCompanionTelemetry(string outputDirectory)
    {
        _outputDirectory = outputDirectory;
        _stateFilePath = Path.Combine(outputDirectory, "state.json");
        _eventsFilePath = Path.Combine(outputDirectory, "events.jsonl");
        _eventsBackupPath = Path.Combine(outputDirectory, "events.1.jsonl");
        _snapshotFilePath = Path.Combine(outputDirectory, "latest-view.png");
    }

    public string SnapshotFilePath => _snapshotFilePath;

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Live telemetry must never crash the game.")]
    public void WriteState(in LiveTelemetrySnapshotInput input)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_outputDirectory))
            {
                return;
            }

            StatePayload payload = BuildStatePayload(in input);
            string json = JsonSerializer.Serialize(payload, PrettyJsonOptions);

            lock (_ioLock)
            {
                Directory.CreateDirectory(_outputDirectory);
                WriteFileAtomic(_stateFilePath, json);
            }
        }
        catch (Exception)
        {
            // Telemetry is best-effort and must never interrupt gameplay.
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Live telemetry must never crash the game.")]
    public void AppendEvent(
        string eventType,
        int turnNumber,
        MapScale activeScale,
        string planetName,
        string? detail = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_outputDirectory) || string.IsNullOrWhiteSpace(eventType))
            {
                return;
            }

            var entry = new EventLinePayload(
                DateTimeOffset.UtcNow.ToString("O"),
                eventType,
                turnNumber,
                activeScale.ToString(),
                string.IsNullOrWhiteSpace(planetName) ? "Earth" : planetName,
                detail);
            string line = JsonSerializer.Serialize(entry, CompactJsonOptions) + "\n";

            lock (_ioLock)
            {
                Directory.CreateDirectory(_outputDirectory);
                if (File.Exists(_eventsFilePath) && new FileInfo(_eventsFilePath).Length >= MaxEventsFileBytes)
                {
                    File.Move(_eventsFilePath, _eventsBackupPath, overwrite: true);
                }

                File.AppendAllText(_eventsFilePath, line, Utf8NoBom);
            }
        }
        catch (Exception)
        {
            // Telemetry is best-effort and must never interrupt gameplay.
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Live telemetry must never crash the game.")]
    public bool TrySaveSnapshotImage(Image? image)
    {
        if (image is null || string.IsNullOrWhiteSpace(_outputDirectory))
        {
            return false;
        }

        string tempPngPath = Path.Combine(_outputDirectory, $"latest-view.{Guid.NewGuid():N}.tmp.png");
        try
        {
            lock (_ioLock)
            {
                Directory.CreateDirectory(_outputDirectory);
                Error err = image.SavePng(tempPngPath);
                if (err != Error.Ok)
                {
                    TryDeleteQuietly(tempPngPath);
                    return false;
                }

                File.Move(tempPngPath, _snapshotFilePath, overwrite: true);
                return true;
            }
        }
        catch (Exception)
        {
            TryDeleteQuietly(tempPngPath);
            return false;
        }
    }

    private static string ResolveDefaultDirectory()
    {
        string appData = System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData);
        return string.IsNullOrWhiteSpace(appData)
            ? string.Empty
            : Path.Combine(appData, "Civitas", "live-telemetry");
    }

    private static void WriteFileAtomic(string targetPath, string content)
    {
        string tempPath = string.Concat(targetPath, ".", Guid.NewGuid().ToString("N"), ".tmp");
        try
        {
            File.WriteAllText(tempPath, content, Utf8NoBom);
            File.Move(tempPath, targetPath, overwrite: true);
        }
        catch
        {
            TryDeleteQuietly(tempPath);
            throw;
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Cleanup of abandoned temporary telemetry files must not throw.")]
    private static void TryDeleteQuietly(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception)
        {
            // Ignore temp cleanup failure.
        }
    }

    private static StatePayload BuildStatePayload(in LiveTelemetrySnapshotInput input)
    {
        MultiScaleCampaignSession campaign = input.Campaign;
        PlanetTurnSession session = campaign.ActivePlanetSession;
        ResourceStockpile stockpile = campaign.EmpireStockpile;

        string activeSystemName = campaign.Universe.FindStarSystem(campaign.ActiveStarSystemCoord)?.Name ?? "Sol";
        string activePlanetName = string.IsNullOrWhiteSpace(campaign.ActivePlanetDescriptor.Name)
            ? "Earth"
            : campaign.ActivePlanetDescriptor.Name;

        return new StatePayload(
            UpdatedAtUtc: DateTimeOffset.UtcNow.ToString("O"),
            Seed: input.Seed.ToString(),
            TurnNumber: campaign.TurnNumber,
            Era: session.HasSpaceEraUnlocked() ? "Space" : "Ancient",
            ActiveScale: input.ActiveScale.ToString(),
            ActiveSystemName: activeSystemName,
            ActivePlanetName: activePlanetName,
            ActivePlanetCoord: new CoordPayload(campaign.ActivePlanetCoord.Q, campaign.ActivePlanetCoord.R),
            CameraTarget: new Vector3Payload(
                SanitizeFloat(input.CameraTarget.X),
                SanitizeFloat(input.CameraTarget.Y),
                SanitizeFloat(input.CameraTarget.Z)),
            CameraOrthoSize: SanitizeFloat(input.CameraOrthoSize),
            Stockpile: new StockpilePayload(
                stockpile.Get(ResourceKind.Food),
                stockpile.Get(ResourceKind.Materials),
                stockpile.Get(ResourceKind.Energy),
                stockpile.Get(ResourceKind.Credits)),
            SelectedCoord: BuildSelectedCoord(session, input.ActiveScale, input.SelectedCoord, input.IsFogEnabled),
            SelectedUnitId: input.SelectedUnitId,
            Units: BuildUnits(session),
            Settlements: BuildSettlements(session, input.IsFogEnabled),
            NearbyRevealedTiles: BuildNearbyRevealedTiles(session, input.NearbyAnchorCoord, input.IsFogEnabled));
    }

    private static float SanitizeFloat(float value) =>
        float.IsFinite(value) ? MathF.Round(value, 3) : 0.0f;

    private static SelectedCoordPayload? BuildSelectedCoord(
        PlanetTurnSession session,
        MapScale activeScale,
        HexCoord? selectedCoord,
        bool isFogEnabled)
    {
        if (!selectedCoord.HasValue)
        {
            return null;
        }

        HexCoord coord = selectedCoord.Value;
        if (activeScale is not (MapScale.Planet or MapScale.City))
        {
            return new SelectedCoordPayload(coord.Q, coord.R, TerrainKind: null, Resource: null, Owner: null);
        }

        if (!TryResolveCanonicalCoord(session.Dimensions, coord, out _, out HexCoord canonical))
        {
            return new SelectedCoordPayload(coord.Q, coord.R, TerrainKind: null, Resource: null, Owner: null);
        }

        if (isFogEnabled && session.Fog.GetVisibility(canonical) == VisibilityState.Unexplored)
        {
            return new SelectedCoordPayload(canonical.Q, canonical.R, TerrainKind: "Unexplored", Resource: null, Owner: null);
        }

        string terrainKind = session.GetTerrain(canonical).ToString();
        string? resource = session.GetResourceDeposit(canonical)?.Kind.ToString();
        string? owner = ResolveTileOwner(session, canonical, isFogEnabled);
        return new SelectedCoordPayload(canonical.Q, canonical.R, terrainKind, resource, owner);
    }

    private static string? ResolveTileOwner(PlanetTurnSession session, HexCoord canonical, bool isFogEnabled)
    {
        if (session.GetSettlementStage(canonical) != SettlementStage.None)
        {
            return PlanetTurnSession.PlayerCivilizationId;
        }

        if (session.Sites.TryGetSiteAt(canonical, out SpecializedSiteState? site) &&
            (!isFogEnabled ||
             !site.IsConcealed ||
             string.Equals(site.OwnerCivId, PlanetTurnSession.PlayerCivilizationId, StringComparison.Ordinal) ||
             site.IsRevealedToRivals))
        {
            return site.OwnerCivId;
        }

        foreach (RivalNationState rival in session.RivalNations)
        {
            if (rival.CityPositions.Contains(canonical) ||
                rival.CampPositions.Contains(canonical) ||
                rival.OwnedBorderCoords.Contains(canonical))
            {
                return rival.CivilizationId;
            }
        }

        return session.BorderGrid.GetTile(canonical).IsBorderTile
            ? PlanetTurnSession.PlayerCivilizationId
            : null;
    }

    private static List<UnitPayload> BuildUnits(PlanetTurnSession session)
    {
        var units = new List<UnitPayload>(session.Units.Count);
        foreach (PlanetaryUnitState unit in session.Units)
        {
            units.Add(new UnitPayload(
                unit.Id,
                unit.Kind.ToString(),
                unit.OwnerCivId,
                unit.Position.Q,
                unit.Position.R,
                unit.Health,
                unit.MovementPoints,
                unit.MaxMovementPoints,
                unit.IsAlive));
        }

        return units;
    }

    private static List<SettlementPayload> BuildSettlements(PlanetTurnSession session, bool isFogEnabled)
    {
        var settlements = new List<SettlementPayload>();
        int width = session.Dimensions.Width;
        foreach ((int tileIndex, SettlementStage stage) in session.Settlements)
        {
            if (stage == SettlementStage.None)
            {
                continue;
            }

            HexCoord coord = HexCoord.FromOffset(tileIndex % width, tileIndex / width);
            settlements.Add(new SettlementPayload(
                coord.Q,
                coord.R,
                stage.ToString(),
                Name: null,
                Owner: PlanetTurnSession.PlayerCivilizationId));
        }

        foreach (SpecializedSiteState site in session.Sites.AllSites)
        {
            if (site.Kind is not (SpecializedSiteKind.Outpost or SpecializedSiteKind.SmallCity or SpecializedSiteKind.LargeCity))
            {
                continue;
            }

            if (isFogEnabled &&
                !string.Equals(site.OwnerCivId, PlanetTurnSession.PlayerCivilizationId, StringComparison.Ordinal) &&
                session.Fog.GetVisibility(site.Position) == VisibilityState.Unexplored)
            {
                continue;
            }

            settlements.Add(new SettlementPayload(
                site.Position.Q,
                site.Position.R,
                site.Kind.ToString(),
                site.Name,
                site.OwnerCivId));
        }

        foreach (RivalNationState rival in session.RivalNations)
        {
            foreach (HexCoord camp in rival.CampPositions)
            {
                if (!isFogEnabled || session.Fog.GetVisibility(camp) != VisibilityState.Unexplored)
                {
                    settlements.Add(new SettlementPayload(
                        camp.Q,
                        camp.R,
                        SettlementStage.PioneerCamp.ToString(),
                        rival.Name,
                        rival.CivilizationId));
                }
            }

            foreach (HexCoord city in rival.CityPositions)
            {
                if (!isFogEnabled || session.Fog.GetVisibility(city) != VisibilityState.Unexplored)
                {
                    settlements.Add(new SettlementPayload(
                        city.Q,
                        city.R,
                        SettlementStage.City.ToString(),
                        rival.Name,
                        rival.CivilizationId));
                }
            }
        }

        return settlements;
    }

    private static List<RevealedTilePayload> BuildNearbyRevealedTiles(
        PlanetTurnSession session,
        HexCoord anchorCoord,
        bool isFogEnabled)
    {
        HexMapDimensions dims = session.Dimensions;
        if (!TryResolveCanonicalCoord(dims, anchorCoord, out _, out HexCoord canonicalCenter) &&
            !TryResolveCanonicalCoord(dims, session.Settler.Position, out _, out canonicalCenter))
        {
            return [];
        }

        var tiles = new List<RevealedTilePayload>();
        var visited = new HashSet<int>();
        int drMin = Math.Max(-NearbyTileRadius, -canonicalCenter.R);
        int drMax = Math.Min(NearbyTileRadius, (dims.Height - 1) - canonicalCenter.R);

        for (int dr = drMin; dr <= drMax; dr++)
        {
            int row = canonicalCenter.R + dr;
            int dqMin = Math.Max(-NearbyTileRadius, -dr - NearbyTileRadius);
            int dqMax = Math.Min(NearbyTileRadius, -dr + NearbyTileRadius);

            for (int dq = dqMin; dq <= dqMax; dq++)
            {
                HexCoord candidate = new(canonicalCenter.Q + dq, row);
                if (!TryResolveCanonicalCoord(dims, candidate, out int index, out HexCoord canonical) ||
                    !visited.Add(index))
                {
                    continue;
                }

                if (isFogEnabled && session.Fog.GetVisibility(canonical) == VisibilityState.Unexplored)
                {
                    continue;
                }

                TileImprovementKind improvement = session.GetTileImprovement(canonical);
                tiles.Add(new RevealedTilePayload(
                    canonical.Q,
                    canonical.R,
                    session.GetTerrain(canonical).ToString(),
                    session.GetResourceDeposit(canonical)?.Kind.ToString(),
                    improvement == TileImprovementKind.None ? null : improvement.ToString(),
                    session.RoadTiles.Contains(canonical)));
            }
        }

        return tiles;
    }

    private static bool TryResolveCanonicalCoord(
        HexMapDimensions dims,
        HexCoord coord,
        out int index,
        out HexCoord canonical)
    {
        (int rawCol, int row) = coord.ToOffset();
        if (!dims.IsRowInBounds(row))
        {
            index = -1;
            canonical = default;
            return false;
        }

        int col;
        if (dims.WrapsEastWest)
        {
            col = dims.WrapOffsetColumn(rawCol);
        }
        else if ((uint)rawCol < (uint)dims.Width)
        {
            col = rawCol;
        }
        else
        {
            index = -1;
            canonical = default;
            return false;
        }

        canonical = HexCoord.FromOffset(col, row);
        index = (row * dims.Width) + col;
        return true;
    }

    private sealed record CoordPayload(int Q, int R);

    private sealed record Vector3Payload(float X, float Y, float Z);

    private sealed record StockpilePayload(int Food, int Materials, int Energy, int Credits);

    private sealed record SelectedCoordPayload(int Q, int R, string? TerrainKind, string? Resource, string? Owner);

    private sealed record UnitPayload(
        int Id,
        string Kind,
        string CivId,
        int Q,
        int R,
        int Hp,
        int MovementPoints,
        int MaxMovementPoints,
        bool IsAlive);

    private sealed record SettlementPayload(int Q, int R, string Stage, string? Name, string? Owner);

    private sealed record RevealedTilePayload(
        int Q,
        int R,
        string Terrain,
        string? Resource,
        string? Improvement,
        bool HasRoad);

    private sealed record StatePayload(
        string UpdatedAtUtc,
        string Seed,
        int TurnNumber,
        string Era,
        string ActiveScale,
        string ActiveSystemName,
        string ActivePlanetName,
        CoordPayload ActivePlanetCoord,
        Vector3Payload CameraTarget,
        float CameraOrthoSize,
        StockpilePayload Stockpile,
        SelectedCoordPayload? SelectedCoord,
        int? SelectedUnitId,
        List<UnitPayload> Units,
        List<SettlementPayload> Settlements,
        List<RevealedTilePayload> NearbyRevealedTiles);

    private sealed record EventLinePayload(
        string TsUtc,
        string Type,
        int Turn,
        string Scale,
        string Planet,
        string? Detail);
}
