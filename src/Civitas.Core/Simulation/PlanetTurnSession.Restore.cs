using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Core.Simulation;

public sealed partial class PlanetTurnSession
{
    /// <summary>
    /// Restores saved turn state onto this planetary session and refreshes active Fog vision.
    /// </summary>
    public void RestoreState(
        int turnNumber,
        ResourceYield stockpileBalances,
        IEnumerable<(HexCoord Coord, TerrainKind Terrain)>? terrainOverrides,
        IEnumerable<(HexCoord Coord, SettlementStage Stage)> settlements,
        IEnumerable<SpecializedSiteState> sites,
        IEnumerable<PlanetaryUnitState> units,
        IEnumerable<string> unlockedProgressionNodeIds,
        IEnumerable<(HexCoord Coord, TileImprovementKind Kind)> improvements,
        IEnumerable<HexCoord> roadTiles,
        IEnumerable<WeatherCell> weatherCells,
        bool hasSpaceport = false,
        int fireResearchProgressTurns = 0)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);
        ArgumentNullException.ThrowIfNull(settlements);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(unlockedProgressionNodeIds);
        ArgumentNullException.ThrowIfNull(improvements);
        ArgumentNullException.ThrowIfNull(roadTiles);
        ArgumentNullException.ThrowIfNull(weatherCells);

        // Validate all inputs up front so failed restores do not leave partial state.
        var validatedTerrain = new List<(int Index, TerrainKind Terrain)>();
        if (terrainOverrides is not null)
        {
            foreach ((HexCoord coord, TerrainKind terrain) in terrainOverrides)
            {
                if (!Enum.IsDefined(terrain))
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(terrainOverrides),
                        terrain,
                        "TerrainKind must be a defined enum value.");
                }

                validatedTerrain.Add((Dimensions.ResolveAxialIndex(coord, out _), terrain));
            }
        }

        var validatedSettlements = new List<(int Index, SettlementStage Stage)>();
        foreach ((HexCoord coord, SettlementStage stage) in settlements)
        {
            if (!Enum.IsDefined(stage))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(settlements),
                    stage,
                    "SettlementStage must be a defined enum value.");
            }

            int index = Dimensions.ResolveAxialIndex(coord, out _);
            if (stage != SettlementStage.None)
            {
                validatedSettlements.Add((index, stage));
            }
        }

        var restoredUnits = new List<PlanetaryUnitState>();
        var seenUnitIds = new HashSet<int>();
        int maxUnitId = 0;
        PlanetaryUnitState? primarySettler = null;
        foreach (PlanetaryUnitState unit in units)
        {
            ArgumentNullException.ThrowIfNull(unit);
            if (!seenUnitIds.Add(unit.Id))
            {
                throw new ArgumentException($"Duplicate unit ID {unit.Id} in restore payload.", nameof(units));
            }

            if (!IsUnitAllowedOnBody(unit.Kind.GetDomain()))
            {
                continue;
            }

            _ = Dimensions.ResolveAxialIndex(unit.Position, out HexCoord canonicalPos);
            var copy = new PlanetaryUnitState(
                unit.Id,
                unit.Kind,
                canonicalPos,
                unit.OwnerCivId,
                unit.MovementPoints,
                unit.MaxMovementPoints,
                unit.ActionPoints,
                unit.MaxActionPoints,
                unit.Health,
                unit.IsFortified,
                unit.IsStealthed,
                unit.VisionRadius,
                unit.MaxUnitHealth,
                unit.CatalogUnitId);
            restoredUnits.Add(copy);
            if (copy.Id > maxUnitId)
            {
                maxUnitId = copy.Id;
            }

            if (primarySettler is null &&
                BodyKind.SupportsTerrestrialSettler() &&
                copy.Kind == UnitKind.Settler &&
                copy.IsAlive &&
                string.Equals(copy.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                primarySettler = copy;
            }
        }

        var validatedImprovements = new List<(int Index, TileImprovementKind Kind)>();
        foreach ((HexCoord coord, TileImprovementKind kind) in improvements)
        {
            if (!Enum.IsDefined(kind))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(improvements),
                    kind,
                    "TileImprovementKind must be a defined enum value.");
            }

            int index = Dimensions.ResolveAxialIndex(coord, out _);
            if (kind != TileImprovementKind.None)
            {
                validatedImprovements.Add((index, kind));
            }
        }

        var validatedRoads = new HashSet<HexCoord>();
        foreach (HexCoord coord in roadTiles)
        {
            _ = Dimensions.ResolveAxialIndex(coord, out HexCoord canonicalRoad);
            validatedRoads.Add(canonicalRoad);
        }

        var validatedWeather = new List<WeatherCell>();
        foreach (WeatherCell cell in weatherCells)
        {
            if (!Enum.IsDefined(cell.Kind))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(weatherCells),
                    cell.Kind,
                    "WeatherKind must be a defined enum value.");
            }

            ArgumentOutOfRangeException.ThrowIfNegative(cell.RemainingTurns);
            _ = Dimensions.ResolveAxialIndex(cell.Coord, out HexCoord canonicalWeatherCoord);
            validatedWeather.Add(new WeatherCell(canonicalWeatherCoord, cell.Kind, cell.RemainingTurns));
        }

        var validatedProgressionIds = new List<string>();
        foreach (string nodeId in unlockedProgressionNodeIds)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(nodeId);
            _ = Progression.Graph.GetNode(nodeId);
            validatedProgressionIds.Add(nodeId);
        }

        Sites.RestoreSites(BodyKind.SupportsTerrestrialSettler() ? sites : []);
        Progression.RestoreUnlockedNodes(validatedProgressionIds);
        int requiredFireTurns = GetFireRequiredTurns();
        FireResearchProgressTurns = HasFireTechUnlocked
            ? requiredFireTurns
            : Math.Clamp(fireResearchProgressTurns, 0, requiredFireTurns);

        TurnNumber = turnNumber;
        Stockpile.SetBalances(stockpileBalances);

        foreach ((int index, TerrainKind terrain) in validatedTerrain)
        {
            _terrain[index] = terrain;
            Sites.UpdateTerrainTile(index, terrain);
        }

        _settlements.Clear();
        _cityMaps.Clear();
        if (BodyKind.SupportsTerrestrialSettler())
        {
            foreach ((int index, SettlementStage stage) in validatedSettlements)
            {
                _settlements[index] = stage;
            }
        }

        _units.Clear();
        _units.AddRange(restoredUnits);
        _nextUnitId = maxUnitId + 1;
        if (primarySettler is not null)
        {
            _primarySettlerUnitId = primarySettler.Id;
            Settler = new SettlerUnit(
                primarySettler.Position,
                primarySettler.MovementPoints,
                primarySettler.MaxMovementPoints,
                IsAlive: true);
        }
        else
        {
            _primarySettlerUnitId = null;
            Settler = new SettlerUnit(Settler.Position, 0, Settler.MaxMovementPoints, IsAlive: false);
        }

        Array.Clear(_tileImprovements);
        _roadTiles.Clear();
        if (BodyKind.SupportsTerrestrialSettler())
        {
            foreach ((int index, TileImprovementKind kind) in validatedImprovements)
            {
                _tileImprovements[index] = kind;
            }

            foreach (HexCoord roadCoord in validatedRoads)
            {
                int roadIndex = Dimensions.ResolveAxialIndex(roadCoord, out HexCoord canonicalRoad);
                if (_settlements.GetValueOrDefault(roadIndex, SettlementStage.None) != SettlementStage.None ||
                    Sites.TryGetSiteAt(canonicalRoad, out _) ||
                    IsRivalSettlementTile(canonicalRoad))
                {
                    continue;
                }

                _roadTiles.Add(canonicalRoad);
            }
        }

        Weather.ClearAll();
        if (SupportsAtmosphereAndWeather())
        {
            bool allowBlizzards = BodyKind.SupportsBlizzards();
            foreach (WeatherCell cell in validatedWeather)
            {
                if (cell.Kind == WeatherKind.Blizzard && !allowBlizzards)
                {
                    continue;
                }

                Weather.SetWeather(cell.Coord, cell.Kind, cell.RemainingTurns);
            }
        }
        else
        {
            IsWeatherEnabled = false;
        }

        _hasManualSpaceport = hasSpaceport;
        LastUnitActionResult = null;
        RefreshActiveVision();
    }

    /// <summary>
    /// Restores a persisted <see cref="CityMap"/> layout and build queue for an existing settlement
    /// or specialized urban site at <paramref name="settlementCoord"/>.
    /// </summary>
    public CityMap RestoreCityMap(
        HexCoord settlementCoord,
        IEnumerable<CityTileState> nonEmptyTiles,
        int population,
        bool hasSpaceport,
        IEnumerable<CityBuildQueueItem> buildQueue)
    {
        CityMap cityMap = GetOrCreateCityMap(settlementCoord);
        cityMap.RestorePersistedState(nonEmptyTiles, population, hasSpaceport, buildQueue, ContentCatalog);
        return cityMap;
    }
}
