using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Application.Services;

/// <summary>
/// Default <see cref="ICampaignRestoreService"/> reconstructing deterministic worlds from
/// <see cref="CampaignSaveSnapshot"/> payloads and hydrating saved turn state.
/// </summary>
[CLSCompliant(false)]
public sealed partial class CampaignRestoreService : ICampaignRestoreService
{
    private readonly IGameContentCatalog? _defaultContentCatalog;

    /// <summary>
    /// Initializes a new <see cref="CampaignRestoreService"/> with an optional default <see cref="IGameContentCatalog"/>.
    /// </summary>
    public CampaignRestoreService(IGameContentCatalog? defaultContentCatalog = null)
    {
        _defaultContentCatalog = defaultContentCatalog;
    }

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
            revealStartingSlice,
            generationOverrides?.ContentCatalog ?? _defaultContentCatalog,
            snapshot.OuterPlanetDimensions?.ToDimensions());

        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(request);

        var targetSystemCoord = new HexCoord(snapshot.ActiveStarSystemCoord.Q, snapshot.ActiveStarSystemCoord.R);
        var targetPlanetCoord = new HexCoord(snapshot.ActivePlanetCoord.Q, snapshot.ActivePlanetCoord.R);

        bool restoredLocation = campaign.TryRestoreActiveLocation(targetSystemCoord, targetPlanetCoord, snapshot.IsActivePlanetColonized);
        if (!restoredLocation && snapshot.IsActivePlanetColonized)
        {
            // Legacy save compatibility (#99): strip legacy IsActivePlanetColonized on non-terrestrial bodies (e.g. Gas Giants) and keep loading.
            restoredLocation = campaign.TryRestoreActiveLocation(targetSystemCoord, targetPlanetCoord, markColonized: false)
                && !campaign.ActivePlanetSession.BodyKind.SupportsTerrestrialSettler();
        }

        if (!restoredLocation)
        {
            throw new InvalidDataException(
                $"Saved campaign location System ({targetSystemCoord.Q}, {targetSystemCoord.R}) / Planet ({targetPlanetCoord.Q}, {targetPlanetCoord.R}) is invalid.");
        }

        if ((snapshot.ActivePlanetKind.HasValue && campaign.ActivePlanetDescriptor.Kind != snapshot.ActivePlanetKind.Value) ||
            (snapshot.ActivePlanetBodyKind.HasValue && campaign.ActivePlanetSession.BodyKind != snapshot.ActivePlanetBodyKind.Value) ||
            (!string.IsNullOrWhiteSpace(snapshot.ActivePlanetArchetypeId) &&
             !string.Equals(campaign.ActivePlanetMap.PlanetArchetypeId, snapshot.ActivePlanetArchetypeId, StringComparison.Ordinal)))
        {
            throw new InvalidDataException(
                $"Saved active planet body ({snapshot.ActivePlanetArchetypeId ?? snapshot.ActivePlanetKind?.ToString()}, {snapshot.ActivePlanetBodyKind}) does not match generated target ({campaign.ActivePlanetMap.PlanetArchetypeId ?? campaign.ActivePlanetDescriptor.Kind.ToString()}, {campaign.ActivePlanetSession.BodyKind}) at ({targetPlanetCoord.Q}, {targetPlanetCoord.R}).");
        }

        if (snapshot.ActivePlanetBaseTerrainHash.HasValue &&
            CampaignSaveSnapshot.ComputePlanetMapSignature(campaign.ActivePlanetMap) != snapshot.ActivePlanetBaseTerrainHash.Value)
        {
            throw new InvalidDataException(
                $"Saved active planet base terrain signature does not match current generated terrain at ({targetPlanetCoord.Q}, {targetPlanetCoord.R}).");
        }

        List<string>? validatedHomeProgressionIds = null;
        if (!campaign.IsOnHomePlanet && snapshot.HomeUnlockedProgressionNodeIds is not null)
        {
            validatedHomeProgressionIds = new List<string>(snapshot.HomeUnlockedProgressionNodeIds.Count);
            foreach (string nodeId in snapshot.HomeUnlockedProgressionNodeIds)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(nodeId);
                _ = campaign.HomePlanetSession.Progression.Graph.GetNode(nodeId);
                validatedHomeProgressionIds.Add(nodeId);
            }
        }

        campaign.EmpireStockpile.SetBalances(empireStockpile.ToYield());
        if (snapshot.NonActivePlanetSurfaces is null && snapshot.HomeHasSpaceport)
        {
            campaign.HomePlanetSession.HasSpaceport = true;
            campaign.HomeStarSystemSession.HasSpaceport = true;
        }

        if (snapshot.NonActivePlanetSurfaces is null && validatedHomeProgressionIds is not null)
        {
            campaign.HomePlanetSession.Progression.RestoreUnlockedNodes(validatedHomeProgressionIds);
        }

        campaign.RestoreTurnNumber(snapshot.TurnNumber);
        campaign.SetActiveScale(snapshot.ActiveScale);

        ResourceYield activeStockpileBalances = campaign.IsOnHomePlanet
            ? empireStockpile.ToYield()
            : (snapshot.ActivePlanetStockpile ?? snapshot.Stockpile).ToStockpile().ToYield();

        RestorePlanetSurfaceState(
            campaign.ActivePlanetSession,
            snapshot.TurnNumber,
            activeStockpileBalances,
            snapshot.TerraformedTiles,
            snapshot.Settlements,
            snapshot.SpecializedSites,
            snapshot.Units,
            snapshot.UnlockedProgressionNodeIds,
            snapshot.Improvements,
            snapshot.RoadTiles,
            snapshot.ActiveWeather,
            snapshot.HasSpaceport,
            snapshot.CityMaps,
            snapshot.FireResearchProgressTurns ?? 0);

        if (snapshot.NonActivePlanetSurfaces is not null)
        {
            RestoreNonActivePlanetSurfaces(campaign, snapshot.TurnNumber, snapshot.NonActivePlanetSurfaces);
        }
        else
        {
            if (!campaign.IsOnHomePlanet && snapshot.HomeCityMaps is not null)
            {
                RestoreCityMaps(campaign.HomePlanetSession, snapshot.HomeCityMaps);
            }

            if (!campaign.IsOnHomePlanet && snapshot.HomePlanetUnits is not null)
            {
                campaign.HomePlanetSession.RestoreUnits(
                    MaterializePlanetaryUnits(snapshot.HomePlanetUnits, campaign.HomePlanetSession.ContentCatalog));
            }
        }

        campaign.RefreshSpaceportStatus();

        if (snapshot.HomeStarSystemUnits is not null)
        {
            campaign.HomeStarSystemSession.RestoreUnits(ToSpaceUnitStates(snapshot.HomeStarSystemUnits, MapScale.StarSystem));
        }

        if (snapshot.GalaxyUnits is not null)
        {
            campaign.GalaxySession.RestoreUnits(ToSpaceUnitStates(snapshot.GalaxyUnits, MapScale.Galaxy));
        }

        if (snapshot.HomeRivalDiplomacy is not null)
        {
            foreach (RivalDiplomacySaveEntry entry in snapshot.HomeRivalDiplomacy)
            {
                if (!Enum.IsDefined(entry.Stance))
                {
                    throw new InvalidDataException($"Saved diplomatic stance '{entry.Stance}' is invalid.");
                }

                foreach (Civitas.Core.AI.RivalNationState rival in campaign.HomePlanetSession.RivalNations)
                {
                    if (string.Equals(rival.CivilizationId, entry.RivalCivilizationId, StringComparison.Ordinal))
                    {
                        rival.SetRelation(new Civitas.Core.AI.DiplomaticRelation(
                            entry.TargetCivilizationId,
                            entry.RelationScore,
                            entry.Stance,
                            entry.LastUpdatedTurn));
                        break;
                    }
                }
            }
        }

        if (snapshot.OuterStarSystemUnits is not null)
        {
            foreach (VisitedStarSystemSpaceUnitsSaveEntry systemEntry in snapshot.OuterStarSystemUnits)
            {
                var sysCoord = new HexCoord(systemEntry.SystemQ, systemEntry.SystemR);
                if (!campaign.GalaxySession.TryGetOrMaterializeStarSystem(sysCoord, out StarSystemTurnSession? targetSystem, allowUnexplored: true) ||
                    targetSystem is null)
                {
                    throw new InvalidDataException(
                        $"Saved outer star system coordinate ({systemEntry.SystemQ}, {systemEntry.SystemR}) is invalid.");
                }

                campaign.GalaxySession.Map.Fog.RevealRadius(sysCoord, 0);
                targetSystem.RestoreUnits(ToSpaceUnitStates(systemEntry.Units, MapScale.StarSystem));
            }
        }

        if (snapshot.NonActivePlanetSurfaces is null && snapshot.OtherPlanetUnits is not null)
        {
            foreach (ColonizedPlanetUnitsSaveEntry bodyEntry in snapshot.OtherPlanetUnits)
            {
                var sysCoord = new HexCoord(bodyEntry.SystemQ, bodyEntry.SystemR);
                if (!campaign.GalaxySession.TryGetOrMaterializeStarSystem(sysCoord, out StarSystemTurnSession? targetSystem, allowUnexplored: true) ||
                    targetSystem is null)
                {
                    throw new InvalidDataException(
                        $"Saved planet star system coordinate ({bodyEntry.SystemQ}, {bodyEntry.SystemR}) is invalid.");
                }

                campaign.GalaxySession.Map.Fog.RevealRadius(sysCoord, 0);

                var planetCoord = new HexCoord(bodyEntry.PlanetQ, bodyEntry.PlanetR);
                if (!targetSystem.TryGetOrCreatePlanetSurface(planetCoord, out ColonizedBody? body, allowUnexplored: true) || body is null)
                {
                    throw new InvalidDataException(
                        $"Saved off-world planet coordinate ({bodyEntry.PlanetQ}, {bodyEntry.PlanetR}) in system ({bodyEntry.SystemQ}, {bodyEntry.SystemR}) is invalid.");
                }

                targetSystem.Fog.RevealRadius(planetCoord, 0);
                if (bodyEntry.IsColonized &&
                    body.Session.BodyKind.SupportsTerrestrialSettler() &&
                    !targetSystem.TryMarkPlanetColonized(planetCoord))
                {
                    throw new InvalidDataException(
                        $"Saved planet ({bodyEntry.PlanetQ}, {bodyEntry.PlanetR}) in system ({bodyEntry.SystemQ}, {bodyEntry.SystemR}) cannot be marked colonized.");
                }

                body.Session.RestoreUnits(
                    MaterializePlanetaryUnits(bodyEntry.Units, body.Session.ContentCatalog));
            }
        }

        return campaign;
    }

    private static IEnumerable<PlanetaryUnitState> MaterializePlanetaryUnits(
        IReadOnlyList<PlanetaryUnitSaveEntry> savedUnits,
        IGameContentCatalog catalog) =>
        savedUnits.Select(u =>
        {
            if (u is null)
            {
                throw new InvalidDataException("Saved planetary unit entry must not be null.");
            }
            Civitas.Core.Catalogs.UnitDefinition? unitDef = null;
            bool hasCatalogUnit;
            if (!string.IsNullOrWhiteSpace(u.CatalogUnitId))
            {
                if (!catalog.TryGetUnit(u.CatalogUnitId, out unitDef) ||
                    unitDef.Layer != MapScale.Planet ||
                    unitDef.Domain != u.Kind.GetDomain() ||
                    unitDef.UnitType != u.Kind)
                {
                    throw new InvalidDataException(
                        $"Saved unit {u.Id} references unknown or incompatible CatalogUnitId '{u.CatalogUnitId}' for unit kind '{u.Kind}'.");
                }

                hasCatalogUnit = true;
            }
            else
            {
                hasCatalogUnit = catalog.TryGetUnitVariant(u.Kind, u.OwnerCivId, out unitDef);
            }

            return new PlanetaryUnitState(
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
                u.IsStealthed,
                u.VisionRadius ?? (hasCatalogUnit ? unitDef!.SightRange : null),
                u.MaxHealth ?? (hasCatalogUnit ? Math.Max(u.Health, unitDef!.MaxHealth) : null),
                u.CatalogUnitId ?? (hasCatalogUnit ? unitDef!.Id : null));
        });

    private static IEnumerable<SpaceUnitState> ToSpaceUnitStates(
        IReadOnlyList<SpaceUnitSaveEntry> entries,
        MapScale scale) =>
        entries.Select(e => new SpaceUnitState(
            e.Id,
            e.Kind,
            e.OwnerCivId,
            new HexCoord(e.Q, e.R),
            e.MovementPoints,
            e.MaxMovementPoints,
            e.VisionRadius,
            scale,
            e.AutoExplore,
            e.IsDeployed));
}
