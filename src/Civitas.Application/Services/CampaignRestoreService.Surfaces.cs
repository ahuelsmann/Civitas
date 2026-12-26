using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Application.Services;

public sealed partial class CampaignRestoreService
{
    private static void RestorePlanetSurfaceState(
        PlanetTurnSession session,
        int turnNumber,
        ResourceYield stockpileBalances,
        IReadOnlyList<TerraformedTileSaveEntry>? terraformedTiles,
        IReadOnlyList<SettlementSaveEntry> settlements,
        IReadOnlyList<SpecializedSiteSaveEntry> specializedSites,
        IReadOnlyList<PlanetaryUnitSaveEntry> units,
        IReadOnlyList<string> unlockedProgressionNodeIds,
        IReadOnlyList<TileImprovementSaveEntry> improvements,
        IReadOnlyList<HexCoordSaveEntry> roadTiles,
        IReadOnlyList<WeatherCellSaveEntry> activeWeather,
        bool hasManualSpaceport,
        IReadOnlyList<CityMapSaveEntry>? cityMaps,
        int fireResearchProgressTurns = 0)
    {
        IEnumerable<(HexCoord Coord, TerrainKind Terrain)>? terrainOverrides = terraformedTiles?
            .Select(static t => t is null
                ? throw new InvalidDataException("Saved terraformed tile entry must not be null.")
                : (new HexCoord(t.Q, t.R), t.Terrain));

        IEnumerable<(HexCoord Coord, SettlementStage Stage)> mappedSettlements = settlements
            .Select(static s => s is null
                ? throw new InvalidDataException("Saved settlement entry must not be null.")
                : (new HexCoord(s.Q, s.R), s.Stage));

        IEnumerable<SpecializedSiteState> mappedSites = specializedSites
            .Select(static s => s is null
                ? throw new InvalidDataException("Saved specialized site entry must not be null.")
                : new SpecializedSiteState(
                    s.Id,
                    s.Kind,
                    s.OwnerCivId,
                    new HexCoord(s.Q, s.R),
                    s.Name,
                    s.FoundedTurn,
                    s.IsConcealed,
                    s.IsRevealedToRivals));

        IEnumerable<PlanetaryUnitState> mappedUnits = MaterializePlanetaryUnits(units, session.ContentCatalog);

        IEnumerable<(HexCoord Coord, TileImprovementKind Kind)> mappedImprovements = improvements
            .Select(static i => i is null
                ? throw new InvalidDataException("Saved tile improvement entry must not be null.")
                : (new HexCoord(i.Q, i.R), i.Kind));

        IEnumerable<HexCoord> mappedRoads = roadTiles
            .Select(static r => r is null
                ? throw new InvalidDataException("Saved road tile entry must not be null.")
                : new HexCoord(r.Q, r.R));

        IEnumerable<WeatherCell> mappedWeather = activeWeather
            .Select(static w => w is null
                ? throw new InvalidDataException("Saved weather cell entry must not be null.")
                : new WeatherCell(new HexCoord(w.Q, w.R), w.Kind, w.RemainingTurns));

        session.RestoreState(
            turnNumber,
            stockpileBalances,
            terrainOverrides,
            mappedSettlements,
            mappedSites,
            mappedUnits,
            unlockedProgressionNodeIds,
            mappedImprovements,
            mappedRoads,
            mappedWeather,
            hasManualSpaceport,
            fireResearchProgressTurns);

        if (cityMaps is not null && session.BodyKind.SupportsTerrestrialSettler())
        {
            RestoreCityMaps(session, cityMaps);
        }
    }

    private static void RestoreNonActivePlanetSurfaces(
        MultiScaleCampaignSession campaign,
        int turnNumber,
        IReadOnlyList<PlanetSurfaceSaveEntry> surfaces)
    {
        var seenBodies = new HashSet<(StarSystemTurnSession System, HexCoord Planet)>();
        HexCoord earthCoord = campaign.HomeStarSystemSession.Map.EarthCoord;
        HexCoord canonicalActivePlanet = CanonicalizeCoord(campaign.ActiveStarSystemSession.Map.Dimensions, campaign.ActivePlanetCoord);

        foreach (PlanetSurfaceSaveEntry entry in surfaces)
        {
            if (entry is null ||
                entry.Stockpile is null ||
                entry.Settlements is null ||
                entry.SpecializedSites is null ||
                entry.Units is null ||
                entry.UnlockedProgressionNodeIds is null ||
                entry.Improvements is null ||
                entry.RoadTiles is null ||
                entry.ActiveWeather is null ||
                entry.TerraformedTiles is null ||
                entry.CityMaps is null)
            {
                throw new InvalidDataException("Saved non-active planet surface entry contains null fields.");
            }

            var rawSysCoord = new HexCoord(entry.SystemQ, entry.SystemR);
            HexCoord sysCoord = CanonicalizeCoord(campaign.GalaxySession.Map.Dimensions, rawSysCoord);
            var rawPlanetCoord = new HexCoord(entry.PlanetQ, entry.PlanetR);

            if (!campaign.GalaxySession.TryGetOrMaterializeStarSystem(sysCoord, out StarSystemTurnSession? targetSystem, allowUnexplored: true) ||
                targetSystem is null)
            {
                throw new InvalidDataException(
                    $"Saved planet star system coordinate ({entry.SystemQ}, {entry.SystemR}) is invalid.");
            }

            HexCoord canonicalPlanetCoord = CanonicalizeCoord(targetSystem.Map.Dimensions, rawPlanetCoord);
            if (!seenBodies.Add((targetSystem, canonicalPlanetCoord)))
            {
                throw new InvalidDataException(
                    $"Duplicate saved planet surface for System ({entry.SystemQ}, {entry.SystemR}) Planet ({canonicalPlanetCoord.Q}, {canonicalPlanetCoord.R}).");
            }

            if (ReferenceEquals(targetSystem, campaign.HomeStarSystemSession) && canonicalPlanetCoord == earthCoord)
            {
                if (campaign.IsOnHomePlanet)
                {
                    throw new InvalidDataException("Homeworld cannot appear in NonActivePlanetSurfaces while active.");
                }

                RestorePlanetSurfaceState(
                    campaign.HomePlanetSession,
                    turnNumber,
                    entry.Stockpile.ToStockpile().ToYield(),
                    entry.TerraformedTiles,
                    entry.Settlements,
                    entry.SpecializedSites,
                    entry.Units,
                    entry.UnlockedProgressionNodeIds,
                    entry.Improvements,
                    entry.RoadTiles,
                    entry.ActiveWeather,
                    entry.HasManualSpaceport,
                    entry.CityMaps,
                    entry.FireResearchProgressTurns ?? 0);

                continue;
            }

            if (ReferenceEquals(targetSystem, campaign.ActiveStarSystemSession) && canonicalPlanetCoord == canonicalActivePlanet)
            {
                throw new InvalidDataException(
                    $"Active planet System ({entry.SystemQ}, {entry.SystemR}) Planet ({canonicalPlanetCoord.Q}, {canonicalPlanetCoord.R}) cannot appear in NonActivePlanetSurfaces.");
            }

            campaign.GalaxySession.Map.Fog.RevealRadius(sysCoord, 0);

            if (!targetSystem.TryGetOrCreatePlanetSurface(canonicalPlanetCoord, out ColonizedBody? body, allowUnexplored: true) || body is null)
            {
                throw new InvalidDataException(
                    $"Saved off-world planet coordinate ({entry.PlanetQ}, {entry.PlanetR}) in system ({entry.SystemQ}, {entry.SystemR}) is invalid.");
            }

            targetSystem.Fog.RevealRadius(canonicalPlanetCoord, 0);
            if (entry.IsColonized &&
                body.Session.BodyKind.SupportsTerrestrialSettler() &&
                !targetSystem.TryMarkPlanetColonized(canonicalPlanetCoord))
            {
                throw new InvalidDataException(
                    $"Saved planet ({entry.PlanetQ}, {entry.PlanetR}) in system ({entry.SystemQ}, {entry.SystemR}) cannot be marked colonized.");
            }

            RestorePlanetSurfaceState(
                body.Session,
                turnNumber,
                entry.Stockpile.ToStockpile().ToYield(),
                entry.TerraformedTiles,
                entry.Settlements,
                entry.SpecializedSites,
                entry.Units,
                entry.UnlockedProgressionNodeIds,
                entry.Improvements,
                entry.RoadTiles,
                entry.ActiveWeather,
                entry.HasManualSpaceport,
                entry.CityMaps,
                entry.FireResearchProgressTurns ?? 0);
        }
    }

    private static HexCoord CanonicalizeCoord(HexMapDimensions dimensions, HexCoord coord)
    {
        (int col, int row) = coord.ToOffset();
        if (dimensions.WrapsEastWest)
        {
            int w = dimensions.Width;
            col = ((col % w) + w) % w;
        }

        return HexCoord.FromOffset(col, row);
    }

    private static void RestoreCityMaps(
        PlanetTurnSession session,
        IReadOnlyList<CityMapSaveEntry> savedCityMaps)
    {
        var seenCityCoords = new HashSet<HexCoord>();
        foreach (CityMapSaveEntry entry in savedCityMaps)
        {
            if (entry is null || entry.Tiles is null || entry.BuildQueue is null)
            {
                throw new InvalidDataException("Saved CityMap entry is malformed or missing required collections.");
            }

            try
            {
                var planetCoord = new HexCoord(entry.PlanetQ, entry.PlanetR);
                (int col, int row) = planetCoord.ToOffset();
                if (session.Dimensions.WrapsEastWest)
                {
                    int w = session.Dimensions.Width;
                    col = ((col % w) + w) % w;
                }

                HexCoord canonicalCityCoord = HexCoord.FromOffset(col, row);
                if (!seenCityCoords.Add(canonicalCityCoord))
                {
                    throw new InvalidDataException(
                        $"Duplicate saved CityMap coordinate ({canonicalCityCoord.Q}, {canonicalCityCoord.R}).");
                }

                var tiles = new List<CityTileState>(entry.Tiles.Count);
                foreach (CityTileSaveEntry tile in entry.Tiles)
                {
                    if (tile is null)
                    {
                        throw new InvalidDataException("Saved CityTile entry must not be null.");
                    }

                    if (!Enum.IsDefined(tile.Zone))
                    {
                        throw new InvalidDataException($"Saved CityTile zone '{tile.Zone}' is invalid.");
                    }

                    if (!Enum.IsDefined(tile.Landmark))
                    {
                        throw new InvalidDataException($"Saved CityTile landmark '{tile.Landmark}' is invalid.");
                    }

                    tiles.Add(new CityTileState(
                        new HexCoord(tile.Q, tile.R),
                        tile.HasRoad,
                        tile.Zone,
                        tile.Landmark,
                        tile.DevelopmentLevel));
                }

                var queue = new List<CityBuildQueueItem>(entry.BuildQueue.Count);
                foreach (CityBuildQueueSaveEntry item in entry.BuildQueue)
                {
                    if (item is null || item.PaidCost is null)
                    {
                        throw new InvalidDataException("Saved CityBuildQueue entry is malformed.");
                    }

                    if (!Enum.IsDefined(item.Landmark))
                    {
                        throw new InvalidDataException($"Saved CityBuildQueue landmark '{item.Landmark}' is invalid.");
                    }

                    queue.Add(new CityBuildQueueItem(
                        item.Landmark,
                        new HexCoord(item.TargetQ, item.TargetR),
                        item.TotalTurns,
                        item.RemainingTurns,
                        item.PaidCost.ToStockpile().ToYield()));
                }

                _ = session.RestoreCityMap(
                    canonicalCityCoord,
                    tiles,
                    entry.Population,
                    entry.HasSpaceport,
                    queue);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OverflowException)
            {
                throw new InvalidDataException($"Saved CityMap at ({entry.PlanetQ}, {entry.PlanetR}) is invalid: {ex.Message}", ex);
            }
        }
    }
}
