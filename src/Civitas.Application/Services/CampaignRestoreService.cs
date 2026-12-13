using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Application.Services;

/// <summary>
/// Default <see cref="ICampaignRestoreService"/> reconstructing deterministic worlds from
/// <see cref="CampaignSaveSnapshot"/> payloads and hydrating saved turn state.
/// </summary>
[CLSCompliant(false)]
public sealed class CampaignRestoreService : ICampaignRestoreService
{
    private static readonly HexMapDimensions LegacyDefaultPlanetDimensions = new(40, 28, wrapsEastWest: true);
    private static readonly HexMapDimensions LegacyV2V3DefaultPlanetDimensions = new(96, 48, wrapsEastWest: true);
    private static readonly HexMapDimensions CurrentDefaultPlanetDimensions = new(160, 128, wrapsEastWest: true);
    private static readonly HexMapDimensions LegacyDefaultStarSystemDimensions = new(24, 24, wrapsEastWest: false);
    private static readonly HexMapDimensions CurrentDefaultStarSystemDimensions = new(28, 28, wrapsEastWest: false);
    private static readonly HexMapDimensions DefaultGalaxyDimensions = new(32, 24, wrapsEastWest: false);

    /// <inheritdoc />
    public MultiScaleCampaignSession RestoreSession(
        CampaignSaveSnapshot snapshot,
        CampaignGenerationRequest? generationOverrides = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (generationOverrides is not null &&
            (generationOverrides.GenerationVersion == WorldGenerationVersion.None ||
             !Enum.IsDefined(generationOverrides.GenerationVersion)))
        {
            throw new ArgumentOutOfRangeException(
                nameof(generationOverrides),
                generationOverrides.GenerationVersion,
                "CampaignGenerationRequest.GenerationVersion must be a defined non-None enum value.");
        }

        if (snapshot.FormatVersion != CampaignSaveSnapshot.CurrentFormatVersion)
        {
            throw new InvalidDataException(
                $"Unsupported campaign save format version {snapshot.FormatVersion} (expected {CampaignSaveSnapshot.CurrentFormatVersion}).");
        }

        if (snapshot.TurnNumber < 1)
        {
            throw new InvalidDataException($"Saved TurnNumber must be at least 1, got {snapshot.TurnNumber}.");
        }

        ArgumentNullException.ThrowIfNull(snapshot.Stockpile);
        ArgumentNullException.ThrowIfNull(snapshot.Settlements);
        ArgumentNullException.ThrowIfNull(snapshot.SpecializedSites);
        ArgumentNullException.ThrowIfNull(snapshot.Units);
        ArgumentNullException.ThrowIfNull(snapshot.UnlockedProgressionNodeIds);
        ArgumentNullException.ThrowIfNull(snapshot.Improvements);
        ArgumentNullException.ThrowIfNull(snapshot.RoadTiles);
        ArgumentNullException.ThrowIfNull(snapshot.ActiveWeather);

        var seed = new WorldSeed(snapshot.SeedValue);
        if (snapshot.GenerationVersion is { } rawVersion &&
            rawVersion is not ((int)WorldGenerationVersion.LegacyV1 or (int)WorldGenerationVersion.CurrentV2 or (int)WorldGenerationVersion.CurrentV3 or (int)WorldGenerationVersion.CurrentV4))
        {
            throw new InvalidDataException(
                $"Unsupported campaign generation version {rawVersion} (expected {(int)WorldGenerationVersion.LegacyV1}, {(int)WorldGenerationVersion.CurrentV2}, {(int)WorldGenerationVersion.CurrentV3}, or {(int)WorldGenerationVersion.CurrentV4}).");
        }

        WorldGenerationVersion generationVersion = snapshot.GenerationVersion switch
        {
            CampaignSaveSnapshot.CurrentGenerationVersion => WorldGenerationVersion.CurrentV4,
            (int)WorldGenerationVersion.CurrentV3 => WorldGenerationVersion.CurrentV3,
            (int)WorldGenerationVersion.CurrentV2 => WorldGenerationVersion.CurrentV2,
            _ => WorldGenerationVersion.LegacyV1,
        };
        HexMapDimensions fallbackPlanetDimensions = generationVersion switch
        {
            < WorldGenerationVersion.CurrentV2 => LegacyDefaultPlanetDimensions,
            < WorldGenerationVersion.CurrentV4 => LegacyV2V3DefaultPlanetDimensions,
            _ => CurrentDefaultPlanetDimensions,
        };
        HexMapDimensions? overridePlanetDimensions = generationVersion < WorldGenerationVersion.CurrentV2 &&
            generationOverrides?.GenerationVersion >= WorldGenerationVersion.CurrentV2
                ? null
                : generationOverrides?.PlanetDimensions;
        HexMapDimensions planetDims = snapshot.PlanetDimensions?.ToDimensions()
            ?? overridePlanetDimensions
            ?? fallbackPlanetDimensions;
        HexMapDimensions fallbackStarSystemDimensions = generationVersion < WorldGenerationVersion.CurrentV3
            ? LegacyDefaultStarSystemDimensions
            : CurrentDefaultStarSystemDimensions;
        HexMapDimensions starSystemDims = snapshot.StarSystemDimensions?.ToDimensions()
            ?? generationOverrides?.StarSystemDimensions
            ?? fallbackStarSystemDimensions;
        HexMapDimensions galaxyDims = snapshot.GalaxyDimensions?.ToDimensions()
            ?? generationOverrides?.GalaxyDimensions
            ?? DefaultGalaxyDimensions;
        int rivalCount = snapshot.RivalCount ?? generationOverrides?.RivalCount ?? 2;
        bool revealStartingSlice = generationOverrides?.RevealStartingSlice ?? true;

        ResourceStockpile empireStockpile = snapshot.Stockpile.ToStockpile();
        var request = new CampaignGenerationRequest(
            seed,
            planetDims,
            starSystemDims,
            galaxyDims,
            generationOverrides?.InitialStockpile?.Clone(),
            rivalCount,
            revealStartingSlice,
            generationVersion);

        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(request);

        HexCoord targetSystemCoord = snapshot.ActiveStarSystemCoord is { } sysCoord
            ? ResolveRestoredStarSystemCoord(
                campaign,
                galaxyDims,
                new HexCoord(sysCoord.Q, sysCoord.R),
                isLegacyPreOuterArmLayout: snapshot.UsesOuterArmSol != true)
            : campaign.GalaxySession.Map.HomeSystemCoord;
        HexCoord targetPlanetCoord = snapshot.ActivePlanetCoord is { } planetCoord
            ? new HexCoord(planetCoord.Q, planetCoord.R)
            : campaign.HomeStarSystemSession.Map.EarthCoord;

        if (!campaign.TryRestoreActiveLocation(targetSystemCoord, targetPlanetCoord, snapshot.IsActivePlanetColonized))
        {
            throw new InvalidDataException(
                $"Saved campaign location System ({targetSystemCoord.Q}, {targetSystemCoord.R}) / Planet ({targetPlanetCoord.Q}, {targetPlanetCoord.R}) is invalid.");
        }

        campaign.EmpireStockpile.SetBalances(empireStockpile.ToYield());
        if (snapshot.HomeHasSpaceport)
        {
            campaign.HomePlanetSession.HasSpaceport = true;
            campaign.HomeStarSystemSession.HasSpaceport = true;
        }

        campaign.RestoreTurnNumber(snapshot.TurnNumber);
        campaign.SetActiveScale(snapshot.ActiveScale);

        ResourceYield activeStockpileBalances = campaign.IsOnHomePlanet
            ? empireStockpile.ToYield()
            : (snapshot.ActivePlanetStockpile ?? snapshot.Stockpile).ToStockpile().ToYield();

        IEnumerable<(HexCoord Coord, TerrainKind Terrain)>? terrainOverrides = snapshot.TerraformedTiles?
            .Select(static t => (new HexCoord(t.Q, t.R), t.Terrain));

        IEnumerable<(HexCoord Coord, SettlementStage Stage)> settlements = snapshot.Settlements
            .Select(static s => (new HexCoord(s.Q, s.R), s.Stage));

        IEnumerable<SpecializedSiteState> sites = snapshot.SpecializedSites
            .Select(static s => new SpecializedSiteState(
                s.Id,
                s.Kind,
                s.OwnerCivId,
                new HexCoord(s.Q, s.R),
                s.Name,
                s.FoundedTurn,
                s.IsConcealed,
                s.IsRevealedToRivals));

        IEnumerable<PlanetaryUnitState> units = snapshot.Units
            .Select(static u => new PlanetaryUnitState(
                u.Id,
                u.Kind,
                new HexCoord(u.Q, u.R),
                u.OwnerCivId,
                u.MovementPoints,
                u.MaxMovementPoints,
                u.ActionPoints,
                u.MaxActionPoints,
                u.Health,
                u.IsFortified,
                u.IsStealthed));

        IEnumerable<(HexCoord Coord, TileImprovementKind Kind)> improvements = snapshot.Improvements
            .Select(static i => (new HexCoord(i.Q, i.R), i.Kind));

        IEnumerable<HexCoord> roadTiles = snapshot.RoadTiles
            .Select(static r => new HexCoord(r.Q, r.R));

        IEnumerable<WeatherCell> weatherCells = snapshot.ActiveWeather
            .Select(static w => new WeatherCell(new HexCoord(w.Q, w.R), w.Kind, w.RemainingTurns));

        campaign.ActivePlanetSession.RestoreState(
            snapshot.TurnNumber,
            activeStockpileBalances,
            terrainOverrides,
            settlements,
            sites,
            units,
            snapshot.UnlockedProgressionNodeIds,
            improvements,
            roadTiles,
            weatherCells,
            snapshot.HasSpaceport);

        if (snapshot.HasSpaceport)
        {
            campaign.ActiveStarSystemSession.HasSpaceport = true;
        }

        return campaign;
    }

    private static HexCoord ResolveRestoredStarSystemCoord(
        MultiScaleCampaignSession campaign,
        HexMapDimensions galaxyDims,
        HexCoord requestedSystemCoord,
        bool isLegacyPreOuterArmLayout)
    {
        (int col, int row) = requestedSystemCoord.ToOffset();
        if (!galaxyDims.IsOffsetInBounds(col, row))
        {
            return requestedSystemCoord;
        }

        if (!isLegacyPreOuterArmLayout)
        {
            return requestedSystemCoord;
        }

        // Backward compatibility for legacy v1 snapshots saved before #39 moved Sol off galactic center.
        HexCoord legacyCenter = HexCoord.FromOffset(galaxyDims.Width / 2, galaxyDims.Height / 2);
        if (requestedSystemCoord == legacyCenter)
        {
            return campaign.GalaxySession.Map.HomeSystemCoord;
        }

        if (campaign.Universe.FindStarSystem(requestedSystemCoord) is not null)
        {
            return requestedSystemCoord;
        }

        HexCoord nearest = campaign.GalaxySession.Map.HomeSystemCoord;
        int bestDistance = int.MaxValue;
        foreach (Civitas.Core.Universe.StarSystem system in campaign.Universe.StarSystems)
        {
            int dist = requestedSystemCoord.DistanceTo(system.Coord);
            if (dist < bestDistance)
            {
                bestDistance = dist;
                nearest = system.Coord;
            }
        }

        return nearest;
    }
}
