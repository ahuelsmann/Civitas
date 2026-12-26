using System.Collections.ObjectModel;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Application.Services;

/// <summary>
/// Full persisted planetary surface state (settlements, sites, units, improvements, roads, weather,
/// terraformed tiles, progression, stockpile, and city interiors) for non-active planets and off-world homeworlds.
/// </summary>
public sealed record PlanetSurfaceSaveEntry(
    int SystemQ,
    int SystemR,
    int PlanetQ,
    int PlanetR,
    bool IsColonized,
    bool HasManualSpaceport,
    StockpileSnapshot Stockpile,
    IReadOnlyList<SettlementSaveEntry> Settlements,
    IReadOnlyList<SpecializedSiteSaveEntry> SpecializedSites,
    IReadOnlyList<PlanetaryUnitSaveEntry> Units,
    IReadOnlyList<string> UnlockedProgressionNodeIds,
    IReadOnlyList<TileImprovementSaveEntry> Improvements,
    IReadOnlyList<HexCoordSaveEntry> RoadTiles,
    IReadOnlyList<WeatherCellSaveEntry> ActiveWeather,
    IReadOnlyList<TerraformedTileSaveEntry> TerraformedTiles,
    IReadOnlyList<CityMapSaveEntry> CityMaps)
{
    /// <summary>Optional Fire research turn progress (0..5) for this planetary surface.</summary>
    public int? FireResearchProgressTurns { get; init; }
}

public sealed partial record CampaignSaveSnapshot
{
    /// <summary>
    /// Optional full surface and city-interior states for non-active planets (including the homeworld
    /// when saving off-world and all inactive colonies).
    /// </summary>
    public IReadOnlyList<PlanetSurfaceSaveEntry>? NonActivePlanetSurfaces { get; init; }

    internal static IReadOnlyList<CityMapSaveEntry> CaptureCityMaps(PlanetTurnSession session)
    {
        if (session.CityMaps.Count == 0)
        {
            return [];
        }

        int[] sortedKeys = [.. session.CityMaps.Keys];
        Array.Sort(sortedKeys);

        var entries = new List<CityMapSaveEntry>(sortedKeys.Length);
        foreach (int tileIndex in sortedKeys)
        {
            CityMap cityMap = session.CityMaps[tileIndex];
            var tiles = new List<CityTileSaveEntry>();
            foreach (CityTileState tile in cityMap.Tiles)
            {
                if (tile.IsEmpty)
                {
                    continue;
                }

                tiles.Add(new CityTileSaveEntry(
                    tile.Coord.Q,
                    tile.Coord.R,
                    tile.HasRoad,
                    tile.Zone,
                    tile.Landmark,
                    tile.DevelopmentLevel));
            }

            var queue = new List<CityBuildQueueSaveEntry>(cityMap.BuildQueue.Count);
            foreach (CityBuildQueueItem item in cityMap.BuildQueue)
            {
                queue.Add(new CityBuildQueueSaveEntry(
                    item.Landmark,
                    item.TargetCoord.Q,
                    item.TargetCoord.R,
                    item.TotalTurns,
                    item.RemainingTurns,
                    new StockpileSnapshot(
                        item.PaidCost.Food,
                        item.PaidCost.Materials,
                        item.PaidCost.Energy,
                        item.PaidCost.Credits,
                        item.PaidCost.SpaceMetals,
                        item.PaidCost.FusionFuel,
                        item.PaidCost.Exotics)));
            }

            entries.Add(new CityMapSaveEntry(
                cityMap.PlanetCoord.Q,
                cityMap.PlanetCoord.R,
                cityMap.Population,
                cityMap.HasSpaceport,
                tiles.AsReadOnly(),
                queue.AsReadOnly()));
        }

        return entries.AsReadOnly();
    }

    internal static IReadOnlyList<SettlementSaveEntry> CaptureSettlements(PlanetTurnSession session)
    {
        HexMapDimensions dimensions = session.Dimensions;
        int[] sortedKeys = [.. session.Settlements.Keys];
        Array.Sort(sortedKeys);

        var settlements = new List<SettlementSaveEntry>(sortedKeys.Length);
        foreach (int tileIndex in sortedKeys)
        {
            int col = tileIndex % dimensions.Width;
            int row = tileIndex / dimensions.Width;
            HexCoord coord = HexCoord.FromOffset(col, row);
            settlements.Add(new SettlementSaveEntry(coord.Q, coord.R, session.Settlements[tileIndex]));
        }

        return settlements.AsReadOnly();
    }

    internal static IReadOnlyList<SpecializedSiteSaveEntry> CaptureSpecializedSites(PlanetTurnSession session)
    {
        var sites = new List<SpecializedSiteSaveEntry>(session.Sites.AllSites.Count);
        foreach (SpecializedSiteState site in session.Sites.AllSites)
        {
            sites.Add(new SpecializedSiteSaveEntry(
                site.Id,
                site.Kind,
                site.OwnerCivId,
                site.Position.Q,
                site.Position.R,
                site.Name,
                site.FoundedTurn,
                site.IsConcealed,
                site.IsRevealedToRivals));
        }

        return sites.AsReadOnly();
    }

    internal static IReadOnlyList<TileImprovementSaveEntry> CaptureImprovements(PlanetTurnSession session)
    {
        HexMapDimensions dimensions = session.Dimensions;
        var improvements = new List<TileImprovementSaveEntry>();
        ReadOnlySpan<TileImprovementKind> improvementSpan = session.TileImprovements;
        for (int index = 0; index < improvementSpan.Length; index++)
        {
            TileImprovementKind kind = improvementSpan[index];
            if (kind == TileImprovementKind.None)
            {
                continue;
            }

            int col = index % dimensions.Width;
            int row = index / dimensions.Width;
            HexCoord coord = HexCoord.FromOffset(col, row);
            improvements.Add(new TileImprovementSaveEntry(coord.Q, coord.R, kind));
        }

        return improvements.AsReadOnly();
    }

    internal static IReadOnlyList<TerraformedTileSaveEntry> CaptureTerraformedTiles(PlanetTurnSession session, PlanetMap baseMap)
    {
        HexMapDimensions dimensions = session.Dimensions;
        var terraformed = new List<TerraformedTileSaveEntry>();
        ReadOnlySpan<TerrainKind> terrainSpan = session.TerrainTiles;
        for (int index = 0; index < terrainSpan.Length; index++)
        {
            int col = index % dimensions.Width;
            int row = index / dimensions.Width;
            if (terrainSpan[index] != baseMap.GetTerrain(col, row))
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                terraformed.Add(new TerraformedTileSaveEntry(coord.Q, coord.R, terrainSpan[index]));
            }
        }

        return terraformed.AsReadOnly();
    }

    internal static IReadOnlyList<HexCoordSaveEntry> CaptureRoads(PlanetTurnSession session)
    {
        var roads = new List<HexCoordSaveEntry>(session.RoadTiles.Count);
        foreach (HexCoord roadCoord in session.RoadTiles)
        {
            roads.Add(new HexCoordSaveEntry(roadCoord.Q, roadCoord.R));
        }

        return roads.AsReadOnly();
    }

    internal static IReadOnlyList<WeatherCellSaveEntry> CaptureWeather(PlanetTurnSession session)
    {
        IReadOnlyList<WeatherCell> activeWeatherCells = session.Weather.GetActiveCells();
        var weather = new List<WeatherCellSaveEntry>(activeWeatherCells.Count);
        foreach (WeatherCell cell in activeWeatherCells)
        {
            weather.Add(new WeatherCellSaveEntry(cell.Coord.Q, cell.Coord.R, cell.Kind, cell.RemainingTurns));
        }

        return weather.AsReadOnly();
    }

    private static ReadOnlyCollection<PlanetSurfaceSaveEntry> CaptureNonActivePlanetSurfaces(MultiScaleCampaignSession campaign)
    {
        var entries = new List<PlanetSurfaceSaveEntry>();
        if (!campaign.IsOnHomePlanet)
        {
            HexCoord homeSysCoord = campaign.GalaxySession.Map.HomeSystemCoord;
            HexCoord earthCoord = campaign.HomeStarSystemSession.Map.EarthCoord;
            entries.Add(CaptureSinglePlanetSurface(
                homeSysCoord,
                earthCoord,
                isColonized: true,
                campaign.HomePlanetSession,
                campaign.HomePlanetMap));
        }

        List<KeyValuePair<HexCoord, StarSystemTurnSession>> sortedSystems = [.. campaign.GalaxySession.VisitedStarSystems];
        sortedSystems.Sort(static (a, b) => CompareCoords(a.Key, b.Key));

        foreach ((HexCoord systemCoord, StarSystemTurnSession system) in sortedSystems)
        {
            List<ColonizedBody> sortedBodies = [.. system.EnumerateMaterializedPlanetSurfaces()];
            sortedBodies.Sort(static (a, b) => CompareCoords(a.Descriptor.SystemCoord, b.Descriptor.SystemCoord));

            foreach (ColonizedBody body in sortedBodies)
            {
                if (ReferenceEquals(body.Session, campaign.ActivePlanetSession) ||
                    ReferenceEquals(body.Session, campaign.HomePlanetSession))
                {
                    continue;
                }

                entries.Add(CaptureSinglePlanetSurface(
                    systemCoord,
                    body.Descriptor.SystemCoord,
                    isColonized: system.ColonizedPlanets.ContainsKey(body.Descriptor.SystemCoord),
                    body.Session,
                    body.Map));
            }
        }

        return entries.AsReadOnly();
    }

    private static PlanetSurfaceSaveEntry CaptureSinglePlanetSurface(
        HexCoord systemCoord,
        HexCoord planetCoord,
        bool isColonized,
        PlanetTurnSession session,
        PlanetMap baseMap) =>
        new(
            systemCoord.Q,
            systemCoord.R,
            planetCoord.Q,
            planetCoord.R,
            isColonized,
            session.HasManualSpaceport,
            StockpileSnapshot.FromStockpile(session.Stockpile),
            CaptureSettlements(session),
            CaptureSpecializedSites(session),
            CapturePlanetaryUnits(session.Units).AsReadOnly(),
            Array.AsReadOnly([.. session.Progression.UnlockedNodeIds]),
            CaptureImprovements(session),
            CaptureRoads(session),
            CaptureWeather(session),
            CaptureTerraformedTiles(session, baseMap),
            CaptureCityMaps(session))
        {
            FireResearchProgressTurns = session.FireResearchProgressTurns > 0 ? session.FireResearchProgressTurns : null,
        };

    private static int CompareCoords(HexCoord a, HexCoord b)
    {
        int qCmp = a.Q.CompareTo(b.Q);
        return qCmp != 0 ? qCmp : a.R.CompareTo(b.R);
    }
}
