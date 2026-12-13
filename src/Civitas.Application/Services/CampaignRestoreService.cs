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
    /// <inheritdoc />
    public MultiScaleCampaignSession RestoreSession(
        CampaignSaveSnapshot snapshot,
        CampaignGenerationRequest? generationOverrides = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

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
        if (snapshot.PlanetDimensions is null ||
            snapshot.StarSystemDimensions is null ||
            snapshot.GalaxyDimensions is null ||
            snapshot.RivalCount is null ||
            snapshot.ActiveStarSystemCoord is null ||
            snapshot.ActivePlanetCoord is null)
        {
            throw new InvalidDataException(
                "CampaignSaveSnapshot is missing required world metadata (dimensions, rivalCount, or active coordinates).");
        }

        if (snapshot.RivalCount.Value < 0)
        {
            throw new InvalidDataException($"Saved RivalCount must be non-negative, got {snapshot.RivalCount.Value}.");
        }

        HexMapDimensions planetDims = snapshot.PlanetDimensions.ToDimensions();
        HexMapDimensions starSystemDims = snapshot.StarSystemDimensions.ToDimensions();
        HexMapDimensions galaxyDims = snapshot.GalaxyDimensions.ToDimensions();
        int rivalCount = snapshot.RivalCount.Value;
        bool revealStartingSlice = generationOverrides?.RevealStartingSlice ?? true;

        ResourceStockpile empireStockpile = snapshot.Stockpile.ToStockpile();
        var request = new CampaignGenerationRequest(
            seed,
            planetDims,
            starSystemDims,
            galaxyDims,
            generationOverrides?.InitialStockpile?.Clone(),
            rivalCount,
            revealStartingSlice);

        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(request);

        var targetSystemCoord = new HexCoord(snapshot.ActiveStarSystemCoord.Q, snapshot.ActiveStarSystemCoord.R);
        var targetPlanetCoord = new HexCoord(snapshot.ActivePlanetCoord.Q, snapshot.ActivePlanetCoord.R);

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
}
