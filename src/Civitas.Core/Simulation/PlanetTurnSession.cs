using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Civitas.Core.AI;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Core.Simulation;

/// <summary>
/// Minimal, deterministic planetary turn simulation managing terrain, fog of war, borders,
/// strategic resource stockpiles and yields, the active Settler unit, and the Settler -&gt; Pioneer Camp -&gt; City founding loop.
/// </summary>
public sealed class PlanetTurnSession
{
    /// <summary>
    /// Stable civilization identifier representing the human player polity.
    /// </summary>
    public const string PlayerCivilizationId = "player-terran-pioneers";

    /// <summary>
    /// Vision radius revealed by an active Settler unit.
    /// </summary>
    public const int SettlerVisionRadius = 2;

    /// <summary>
    /// Vision radius maintained by a Pioneer Camp settlement.
    /// </summary>
    public const int PioneerCampVisionRadius = 2;

    /// <summary>
    /// Vision radius maintained by an upgraded City settlement.
    /// </summary>
    public const int CityVisionRadius = 3;

    private readonly TerrainKind[] _terrain;
    private readonly TileResourceDeposit?[] _resourceDeposits;
    private readonly TileImprovementKind[] _tileImprovements;
    private readonly Dictionary<int, SettlementStage> _settlements = [];
    private readonly ReadOnlyDictionary<int, SettlementStage> _readOnlySettlements;
    private readonly Dictionary<int, CityMap> _cityMaps = [];
    private readonly ReadOnlyDictionary<int, CityMap> _readOnlyCityMaps;
    private readonly List<PlanetaryUnitState> _units = [];
    private readonly ReadOnlyCollection<PlanetaryUnitState> _readOnlyUnits;
    private readonly HashSet<HexCoord> _roadTiles = [];
    private readonly ReadOnlySet<HexCoord> _readOnlyRoadTiles;
    private int _nextUnitId = 1;
    private int? _primarySettlerUnitId;
    private AiSimulationCoordinator? _aiCoordinator;
    private WorldSeed _weatherSeed;
    private bool _hasManualSpaceport;

    /// <summary>
    /// Initializes a new planetary turn session at Turn 1 with the active Settler revealed in Fog of War.
    /// </summary>
    public PlanetTurnSession(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        BorderGrid borderGrid,
        HexCoord settlerStart,
        int settlerMaxMovementPoints = SettlerUnit.DefaultMaxMovementPoints,
        TileResourceDeposit?[]? resourceDeposits = null,
        ResourceStockpile? initialStockpile = null,
        ProgressionGraph? progressionGraph = null)
        : this(
            dimensions,
            terrain,
            borderGrid,
            settlerStart,
            settlerMaxMovementPoints,
            resourceDeposits,
            initialStockpile,
            progressionGraph,
            WorldSeed.Default)
    {
    }

    /// <summary>
    /// Initializes a new planetary turn session with an explicit <see cref="WorldSeed"/> for deterministic city generation.
    /// </summary>
    [CLSCompliant(false)]
    public PlanetTurnSession(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        BorderGrid borderGrid,
        HexCoord settlerStart,
        int settlerMaxMovementPoints,
        TileResourceDeposit?[]? resourceDeposits,
        ResourceStockpile? initialStockpile,
        ProgressionGraph? progressionGraph,
        WorldSeed worldSeed)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(borderGrid);
        ArgumentOutOfRangeException.ThrowIfLessThan(settlerMaxMovementPoints, 1);

        if (!Equals(borderGrid.Dimensions, dimensions))
        {
            throw new ArgumentException(
                "BorderGrid dimensions must match PlanetTurnSession dimensions.",
                nameof(borderGrid));
        }

        if (terrain.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} terrain tiles for {dimensions.Width}x{dimensions.Height} map, got {terrain.Length}.",
                nameof(terrain));
        }

        _terrain = new TerrainKind[terrain.Length];
        for (int i = 0; i < terrain.Length; i++)
        {
            if (!Enum.IsDefined(terrain[i]))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(terrain),
                    terrain[i],
                    $"Terrain tile at index {i} must be a defined TerrainKind.");
            }

            _terrain[i] = terrain[i];
        }

        _resourceDeposits = new TileResourceDeposit?[dimensions.TotalTiles];
        _tileImprovements = new TileImprovementKind[dimensions.TotalTiles];
        if (resourceDeposits is not null)
        {
            if (resourceDeposits.Length != dimensions.TotalTiles)
            {
                throw new ArgumentException(
                    $"Expected {dimensions.TotalTiles} resource deposit slots for {dimensions.Width}x{dimensions.Height} map, got {resourceDeposits.Length}.",
                    nameof(resourceDeposits));
            }

            for (int i = 0; i < resourceDeposits.Length; i++)
            {
                if (resourceDeposits[i] is { } deposit)
                {
                    if (deposit.YieldPerTurn < 1)
                    {
                        throw new ArgumentOutOfRangeException(
                            nameof(resourceDeposits),
                            deposit,
                            $"Resource deposit at index {i} must have a positive YieldPerTurn.");
                    }

                    _resourceDeposits[i] = deposit;
                }
            }
        }

        int startIndex = dimensions.ResolveAxialIndex(settlerStart, out HexCoord canonicalStart);
        if (!_terrain[startIndex].IsPassableByLandUnit())
        {
            throw new ArgumentException(
                $"Settler starting terrain '{_terrain[startIndex]}' at {canonicalStart} is impassable.",
                nameof(settlerStart));
        }

        Dimensions = dimensions;
        WorldSeed = worldSeed;
        BorderGrid = borderGrid;
        Fog = new FogGrid(dimensions);
        Weather = new WeatherGrid(dimensions);
        _weatherSeed = worldSeed;
        Stockpile = initialStockpile is null ? new ResourceStockpile() : initialStockpile.Clone();
        Progression = new ProgressionState(progressionGraph ?? DefaultProgressionCatalog.CreateGraph(), Stockpile);
        Sites = new SpecializedSiteRegistry(dimensions, _terrain);
        _readOnlySettlements = new ReadOnlyDictionary<int, SettlementStage>(_settlements);
        _readOnlyCityMaps = new ReadOnlyDictionary<int, CityMap>(_cityMaps);
        _readOnlyUnits = _units.AsReadOnly();
        _readOnlyRoadTiles = new ReadOnlySet<HexCoord>(_roadTiles);
        TurnNumber = 1;
        Settler = new SettlerUnit(canonicalStart, settlerMaxMovementPoints, settlerMaxMovementPoints, IsAlive: true);
        var startingSettler = new PlanetaryUnitState(
            _nextUnitId++,
            UnitKind.Settler,
            canonicalStart,
            PlanetaryUnitState.DefaultPlayerCivId,
            movementPoints: settlerMaxMovementPoints,
            maxMovementPoints: settlerMaxMovementPoints);
        _units.Add(startingSettler);
        _primarySettlerUnitId = startingSettler.Id;

        RefreshActiveVision();
    }

    /// <summary>
    /// Gets the map dimensions governing bounds and East-West cylindrical wrapping.
    /// </summary>
    public HexMapDimensions Dimensions { get; }

    /// <summary>
    /// Gets the deterministic world seed used when initializing city maps.
    /// </summary>
    [CLSCompliant(false)]
    public WorldSeed WorldSeed { get; }

    /// <summary>
    /// Gets the planetary terrain buffer in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<TerrainKind> TerrainTiles => _terrain;

    /// <summary>
    /// Gets the planetary tile improvement buffer in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<TileImprovementKind> TileImprovements => _tileImprovements;

    /// <summary>
    /// Gets the fog-of-war visibility grid for this planet.
    /// </summary>
    public FogGrid Fog { get; }

    /// <summary>
    /// Gets the dynamic per-tile weather grid for this planet.
    /// </summary>
    public WeatherGrid Weather { get; }

    /// <summary>
    /// Gets whether deterministic weather simulation (seeding and per-turn spawns) is enabled on this session.
    /// </summary>
    public bool IsWeatherEnabled { get; private set; }

    /// <summary>
    /// Gets the <see cref="WeatherKind"/> currently active at <paramref name="coord"/>.
    /// </summary>
    public WeatherKind GetWeatherAt(HexCoord coord) =>
        Weather.GetWeatherAt(coord);

    /// <summary>
    /// Gets the full <see cref="WeatherCell"/> currently at <paramref name="coord"/>.
    /// </summary>
    public WeatherCell GetWeatherCellAt(HexCoord coord) =>
        Weather.GetCell(coord);

    /// <summary>
    /// Enables deterministic dynamic weather simulation and seeds Turn-1 weather systems
    /// from <paramref name="weatherSeed"/> (or <see cref="WorldSeed"/> when omitted).
    /// </summary>
    [CLSCompliant(false)]
    public void EnableWeather(WorldSeed? weatherSeed = null)
    {
        _weatherSeed = weatherSeed ?? WorldSeed;
        IsWeatherEnabled = true;
        WeatherSimulation.SeedInitialWeather(Weather, _terrain, _weatherSeed, TurnNumber);
    }

    /// <summary>
    /// Gets whether Space-Era technology, a Power Plant, or a Spaceport is unlocked on this planet,
    /// enabling modern night illumination and Storm Cloud energy harvesting.
    /// </summary>
    public bool HasSpaceEraUnlocked()
    {
        if (HasSpaceport)
        {
            return true;
        }

        foreach (string nodeId in Progression.UnlockedNodeIds)
        {
            if (Progression.Graph.GetNode(nodeId).Era == ProgressionEra.Space)
            {
                return true;
            }
        }

        foreach (CityMap cityMap in _cityMaps.Values)
        {
            if (cityMap.HasLandmark(CityLandmarkKind.PowerPlant))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets the tile-owned border layer for this planet.
    /// </summary>
    public BorderGrid BorderGrid { get; }

    /// <summary>
    /// Gets the live planetary <see cref="ResourceStockpile"/> updated each turn.
    /// </summary>
    public ResourceStockpile Stockpile { get; }

    /// <summary>
    /// Gets the live <see cref="ProgressionState"/> governing Technology, Culture, and Laws unlocks.
    /// </summary>
    public ProgressionState Progression { get; }

    /// <summary>
    /// Gets the planetary <see cref="SpecializedSiteRegistry"/> managing outposts, cities, border posts,
    /// industrial districts, intelligence headquarters, military zones, and concealed research facilities.
    /// </summary>
    public SpecializedSiteRegistry Sites { get; }

    /// <summary>
    /// Gets whether the player operates an active <see cref="SpecializedSiteKind.IntelligenceHeadquarters"/>
    /// providing counter-intelligence detection of concealed rival sites.
    /// </summary>
    public bool HasPlayerCounterIntelligence => Sites.HasCounterIntelligence(PlayerCivilizationId);

    /// <summary>
    /// Attempts to unlock progression node <paramref name="nodeId"/> using <see cref="Stockpile"/> credits
    /// and enforcing all prerequisite, exclusive-fork, and cross-tree constraints.
    /// </summary>
    public bool TryUnlockProgressionNode(string nodeId) =>
        Progression.TryUnlock(nodeId);

    /// <summary>
    /// Gets or sets whether this planet has an operational spaceport unlocking spaceport-gated deposits.
    /// Automatically returns <see langword="true"/> when any city has constructed a <see cref="CityLandmarkKind.Spaceport"/>.
    /// </summary>
    public bool HasSpaceport
    {
        get
        {
            if (_hasManualSpaceport)
            {
                return true;
            }

            foreach (CityMap cityMap in _cityMaps.Values)
            {
                if (cityMap.HasSpaceport)
                {
                    return true;
                }
            }

            return false;
        }
        set => _hasManualSpaceport = value;
    }

    /// <summary>
    /// Gets the read-only map of row-major settlement tile indices to lazily instantiated <see cref="CityMap"/> interiors.
    /// </summary>
    public IReadOnlyDictionary<int, CityMap> CityMaps => _readOnlyCityMaps;

    /// <summary>
    /// Lazily retrieves or creates the deterministic <see cref="CityMap"/> for the founded settlement at <paramref name="settlementCoord"/>.
    /// </summary>
    public CityMap GetOrCreateCityMap(HexCoord settlementCoord)
    {
        int tileIndex = Dimensions.ResolveAxialIndex(settlementCoord, out HexCoord canonicalCoord);
        bool hasClassicSettlement = _settlements.GetValueOrDefault(tileIndex, SettlementStage.None) != SettlementStage.None;
        bool hasSpecializedCity = Sites.TryGetSiteAt(canonicalCoord, out SpecializedSiteState? site) &&
                                  site.Kind is SpecializedSiteKind.Outpost
                                      or SpecializedSiteKind.SmallCity
                                      or SpecializedSiteKind.LargeCity;
        if (!hasClassicSettlement && !hasSpecializedCity)
        {
            throw new ArgumentException(
                $"No settlement exists at coordinate {canonicalCoord}.",
                nameof(settlementCoord));
        }

        if (_cityMaps.TryGetValue(tileIndex, out CityMap? existing))
        {
            return existing;
        }

        var cityMap = new CityMap(WorldSeed, canonicalCoord);
        _cityMaps[tileIndex] = cityMap;
        return cityMap;
    }

    /// <summary>
    /// Attempts to retrieve an already-created <see cref="CityMap"/> for <paramref name="settlementCoord"/>.
    /// </summary>
    public bool TryGetCityMap(HexCoord settlementCoord, [NotNullWhen(true)] out CityMap? cityMap)
    {
        if (!Dimensions.TryResolveAxialIndex(settlementCoord, out int tileIndex, out _))
        {
            cityMap = null;
            return false;
        }

        return _cityMaps.TryGetValue(tileIndex, out cityMap);
    }

    /// <summary>
    /// Gets the current Settler unit state.
    /// </summary>
    public SettlerUnit Settler { get; private set; }

    /// <summary>
    /// Gets all active planetary units (player and hostile) registered in this session.
    /// </summary>
    public IReadOnlyList<PlanetaryUnitState> Units => _readOnlyUnits;

    /// <summary>
    /// Gets the read-only set of canonical hex coordinates containing constructed planetary roads.
    /// </summary>
    public IReadOnlySet<HexCoord> RoadTiles => _readOnlyRoadTiles;

    /// <summary>
    /// Gets the most recent <see cref="UnitActionResult"/> produced by <see cref="TryExecuteUnitAction"/>, if any.
    /// </summary>
    public UnitActionResult? LastUnitActionResult { get; private set; }

    /// <summary>
    /// Gets the read-only map of row-major tile indices to active <see cref="SettlementStage"/> values.
    /// </summary>
    public IReadOnlyDictionary<int, SettlementStage> Settlements => _readOnlySettlements;

    /// <summary>
    /// Gets the current 1-based turn counter.
    /// </summary>
    public int TurnNumber { get; private set; }

    /// <summary>
    /// Gets the active AI coordinator when rival nations are enabled, or <see langword="null"/> otherwise.
    /// </summary>
    [CLSCompliant(false)]
    public AiSimulationCoordinator? AiCoordinator => _aiCoordinator;

    /// <summary>
    /// Gets the simulated rival nations active in this planetary session.
    /// </summary>
    public IReadOnlyList<RivalNationState> RivalNations =>
        _aiCoordinator is null ? [] : _aiCoordinator.Rivals;

    /// <summary>
    /// Deterministically spawns <paramref name="rivalCount"/> rival nations safely away from the player's starting coordinate.
    /// </summary>
    [CLSCompliant(false)]
    public void EnableRivalNations(
        WorldSeed worldSeed,
        int rivalCount = 2,
        ResourceStockpile? rivalStartingStockpile = null)
    {
        _aiCoordinator = AiSimulationCoordinator.CreateForPlanet(
            Dimensions,
            _terrain,
            BorderGrid,
            Settler.Position,
            worldSeed,
            rivalCount,
            rivalStartingStockpile);
    }

    /// <summary>
    /// Attaches a preconfigured <see cref="AiSimulationCoordinator"/> to this session.
    /// </summary>
    [CLSCompliant(false)]
    public void AttachAiCoordinator(AiSimulationCoordinator coordinator)
    {
        ArgumentNullException.ThrowIfNull(coordinator);
        _aiCoordinator = coordinator;
    }

    /// <summary>
    /// Builds Fog-filtered ledger summaries for all simulated rival nations as observed by the player.
    /// </summary>
    public IReadOnlyList<RivalNationLedgerSnapshot> GetRivalLedgerSnapshots() =>
        _aiCoordinator is null ? [] : _aiCoordinator.BuildLedgerSnapshots(Fog);

    /// <summary>
    /// Returns whether <paramref name="coord"/> hosts a border tile constructed by a simulated rival nation.
    /// </summary>
    public bool IsRivalBorderTile(HexCoord coord) =>
        _aiCoordinator is not null &&
        Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonical) &&
        _aiCoordinator.IsRivalBorderTile(canonical);

    /// <summary>
    /// Gets the terrain classification at canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public TerrainKind GetTerrain(int col, int row) =>
        _terrain[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets the terrain classification at <paramref name="coord"/>, applying East-West wrapping when enabled.
    /// </summary>
    public TerrainKind GetTerrain(HexCoord coord) =>
        _terrain[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Gets the <see cref="TileResourceDeposit"/> at canonical offset coordinates <c>(col, row)</c>, or <see langword="null"/> if absent.
    /// </summary>
    public TileResourceDeposit? GetResourceDeposit(int col, int row) =>
        _resourceDeposits[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets the <see cref="TileResourceDeposit"/> at axial coordinate <paramref name="coord"/>, or <see langword="null"/> if absent.
    /// </summary>
    public TileResourceDeposit? GetResourceDeposit(HexCoord coord) =>
        _resourceDeposits[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Gets the <see cref="TileImprovementKind"/> at canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public TileImprovementKind GetTileImprovement(int col, int row) =>
        _tileImprovements[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets the <see cref="TileImprovementKind"/> at axial coordinate <paramref name="coord"/>.
    /// </summary>
    public TileImprovementKind GetTileImprovement(HexCoord coord) =>
        _tileImprovements[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Returns whether <paramref name="coord"/> can be terraformed (and optionally paid from <see cref="Stockpile"/>).
    /// </summary>
    public bool CanTerraformTile(HexCoord coord, bool checkCost = true)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            IsRivalBorderTile(canonicalCoord) ||
            !TerrainTransformationCatalog.TryGetRule(_terrain[tileIndex], out TerrainTransformationRule? rule))
        {
            return false;
        }

        TileImprovementKind existingImprovement = _tileImprovements[tileIndex];
        if (existingImprovement != TileImprovementKind.None &&
            !TileImprovementCatalog.CanBuild(existingImprovement, rule.TargetTerrain, _resourceDeposits[tileIndex]))
        {
            return false;
        }

        return !checkCost || HasSufficientResources(rule.BuildCost);
    }

    /// <summary>
    /// Deterministically terraforms the tile at <paramref name="coord"/> according to
    /// <see cref="TerrainTransformationCatalog"/>, spending the rule's build cost from <see cref="Stockpile"/>.
    /// </summary>
    public bool TryTerraformTile(HexCoord coord)
    {
        if (!CanTerraformTile(coord, checkCost: false))
        {
            return false;
        }

        int tileIndex = Dimensions.ResolveAxialIndex(coord, out _);
        TerrainTransformationRule rule = TerrainTransformationCatalog.GetRule(_terrain[tileIndex]);
        if (!Stockpile.TrySpend(rule.BuildCost))
        {
            return false;
        }

        _terrain[tileIndex] = rule.TargetTerrain;
        return true;
    }

    /// <summary>
    /// Resolves the highest-priority valid <see cref="TileImprovementKind"/> constructible at
    /// <paramref name="coord"/>, or <see cref="TileImprovementKind.None"/> if occupied, already improved, or ineligible.
    /// </summary>
    public TileImprovementKind ResolveAvailableTileImprovement(HexCoord coord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            _tileImprovements[tileIndex] != TileImprovementKind.None ||
            _settlements.GetValueOrDefault(tileIndex, SettlementStage.None) != SettlementStage.None ||
            Sites.TryGetSiteAt(canonicalCoord, out _) ||
            IsRivalBorderTile(canonicalCoord))
        {
            return TileImprovementKind.None;
        }

        return TileImprovementCatalog.ResolveBestImprovement(_terrain[tileIndex], _resourceDeposits[tileIndex]);
    }

    /// <summary>
    /// Returns whether <paramref name="kind"/> can be constructed at <paramref name="coord"/>
    /// (and optionally paid from <see cref="Stockpile"/>).
    /// </summary>
    public bool CanBuildTileImprovement(HexCoord coord, TileImprovementKind kind, bool checkCost = true)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "TileImprovementKind must be a defined enum value.");
        }

        if (kind == TileImprovementKind.None ||
            !Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            _tileImprovements[tileIndex] != TileImprovementKind.None ||
            _settlements.GetValueOrDefault(tileIndex, SettlementStage.None) != SettlementStage.None ||
            Sites.TryGetSiteAt(canonicalCoord, out _) ||
            IsRivalBorderTile(canonicalCoord))
        {
            return false;
        }

        if (!TileImprovementCatalog.CanBuild(kind, _terrain[tileIndex], _resourceDeposits[tileIndex]))
        {
            return false;
        }

        return !checkCost || HasSufficientResources(TileImprovementCatalog.GetBuildCost(kind));
    }

    /// <summary>
    /// Constructs <paramref name="kind"/> at <paramref name="coord"/>, spending its build cost from <see cref="Stockpile"/>.
    /// </summary>
    public bool TryBuildTileImprovement(HexCoord coord, TileImprovementKind kind)
    {
        if (!CanBuildTileImprovement(coord, kind, checkCost: false))
        {
            return false;
        }

        int tileIndex = Dimensions.ResolveAxialIndex(coord, out _);
        if (!Stockpile.TrySpend(TileImprovementCatalog.GetBuildCost(kind)))
        {
            return false;
        }

        _tileImprovements[tileIndex] = kind;
        return true;
    }

    private bool HasSufficientResources(ResourceYield cost)
    {
        foreach (ResourceKind kind in ResourceKindExtensions.All)
        {
            if (Stockpile.Get(kind) < cost.Get(kind))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns the base per-turn <see cref="ResourceYield"/> produced by a settlement of <paramref name="stage"/>.
    /// </summary>
    public static ResourceYield CalculateSettlementBaseYield(SettlementStage stage) =>
        stage switch
        {
            SettlementStage.None => ResourceYield.Zero,
            SettlementStage.PioneerCamp => new ResourceYield(food: 2, materials: 1, energy: 0, credits: 1),
            SettlementStage.City => new ResourceYield(food: 4, materials: 2, energy: 2, credits: 4),
            _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "SettlementStage must be a defined enum value."),
        };

    /// <summary>
    /// Returns the base terrain per-turn <see cref="ResourceYield"/> when <paramref name="terrain"/> is worked by a settlement.
    /// </summary>
    public static ResourceYield GetTerrainBaseYield(TerrainKind terrain) =>
        terrain switch
        {
            TerrainKind.Grassland or TerrainKind.Plains => new ResourceYield(food: 1),
            TerrainKind.Forest or TerrainKind.Hills => new ResourceYield(materials: 1),
            TerrainKind.Coast or TerrainKind.Marsh => new ResourceYield(food: 1),
            TerrainKind.Jungle => new ResourceYield(food: 1, materials: 1),
            TerrainKind.Oasis => new ResourceYield(food: 2, credits: 1),
            TerrainKind.CoralReef => new ResourceYield(food: 1, credits: 1),
            TerrainKind.Ocean or
            TerrainKind.Mountain or
            TerrainKind.Desert or
            TerrainKind.DesertDunes or
            TerrainKind.Tundra or
            TerrainKind.Snow or
            TerrainKind.Glacier or
            TerrainKind.Volcano => ResourceYield.Zero,
            _ => throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value."),
        };

    /// <summary>
    /// Calculates the per-turn <see cref="ResourceYield"/> of working the tile at <paramref name="coord"/>
    /// (terrain yield plus any active <see cref="TileResourceDeposit"/>).
    /// </summary>
    public ResourceYield CalculateTileYield(HexCoord coord) =>
        CalculateTileIndexYield(Dimensions.ResolveAxialIndex(coord, out _));

    /// <summary>
    /// Calculates the per-turn <see cref="ResourceYield"/> collected from active <see cref="BorderTileKind.BorderCrossing"/>
    /// tariffs (<see cref="BorderCrossingRegime.Customs"/> +3 Credits, <see cref="BorderCrossingRegime.Open"/> +1 Credit).
    /// </summary>
    public ResourceYield CalculateBorderTariffYield()
    {
        int credits = 0;
        ReadOnlySpan<TileBorderState> tiles = BorderGrid.Tiles;
        for (int i = 0; i < tiles.Length; i++)
        {
            TileBorderState tile = tiles[i];
            if (!tile.IsCrossing)
            {
                continue;
            }

            HexCoord coord = HexCoord.FromOffset(i % Dimensions.Width, i / Dimensions.Width);
            if (_aiCoordinator is not null && _aiCoordinator.IsRivalBorderTile(coord))
            {
                continue;
            }

            credits = checked(credits + (tile.CrossingRegime switch
            {
                BorderCrossingRegime.Customs => 3,
                BorderCrossingRegime.Open => 1,
                _ => 0,
            }));
        }

        credits = checked(credits + Sites.CalculateTotalBorderTariffBonus(PlayerCivilizationId));
        return new ResourceYield(credits: credits);
    }

    /// <summary>
    /// Calculates the individual per-turn <see cref="ResourceYield"/> of the specialized site at
    /// <paramref name="coord"/> (base output, tariff bonus, and any worked tiles within
    /// <see cref="SpecializedSiteSpec.WorkedTileRadius"/>), or <see cref="ResourceYield.Zero"/> if absent.
    /// </summary>
    public ResourceYield CalculateSpecializedSiteYield(HexCoord coord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int centerIndex, out HexCoord canonicalCoord) ||
            !Sites.TryGetSiteAt(canonicalCoord, out SpecializedSiteState? site))
        {
            return ResourceYield.Zero;
        }

        SpecializedSiteSpec spec = SpecializedSiteCatalog.GetSpec(site.Kind);
        ResourceYield total = Sites.CalculateSiteBonusYield(canonicalCoord);
        if (_cityMaps.TryGetValue(centerIndex, out CityMap? cityMap))
        {
            total = total.Add(cityMap.CalculateTurnYield());
        }

        if (spec.WorkedTileRadius > 0)
        {
            total = AddWorkedTilesInRadius(centerIndex, spec.WorkedTileRadius, [], total);
        }

        return total;
    }

    /// <summary>
    /// Calculates the individual per-turn <see cref="ResourceYield"/> of the settlement at <paramref name="coord"/>
    /// (base output plus its own tile and adjacent worked tiles), or <see cref="ResourceYield.Zero"/> if unsettled.
    /// </summary>
    public ResourceYield CalculateSettlementYield(HexCoord coord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int centerIndex, out _))
        {
            return ResourceYield.Zero;
        }

        SettlementStage stage = _settlements.GetValueOrDefault(centerIndex, SettlementStage.None);
        if (stage == SettlementStage.None)
        {
            return ResourceYield.Zero;
        }

        ResourceYield total = CalculateSettlementBaseYield(stage);
        if (_cityMaps.TryGetValue(centerIndex, out CityMap? cityMap))
        {
            total = total.Add(cityMap.CalculateTurnYield());
        }

        return AddWorkedTilesInRadius(centerIndex, radius: 1, [], total);
    }

    /// <summary>
    /// Returns whether <paramref name="coord"/> is currently worked by any player settlement
    /// or specialized site with a positive <see cref="SpecializedSiteSpec.WorkedTileRadius"/>.
    /// </summary>
    public bool IsTileWorked(HexCoord coord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonicalTarget))
        {
            return false;
        }

        foreach (int centerIndex in _settlements.Keys)
        {
            HexCoord center = HexCoord.FromOffset(centerIndex % Dimensions.Width, centerIndex / Dimensions.Width);
            if (FogFilteredPlanetView.ComputeWrappedDistance(Dimensions, center, canonicalTarget) <= 1)
            {
                return true;
            }
        }

        foreach (SpecializedSiteState site in Sites.GetSitesByOwner(PlayerCivilizationId))
        {
            int radius = SpecializedSiteCatalog.GetSpec(site.Kind).WorkedTileRadius;
            if (radius > 0 && FogFilteredPlanetView.ComputeWrappedDistance(Dimensions, site.Position, canonicalTarget) <= radius)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Calculates the net per-turn <see cref="ResourceYield"/> across all active settlements and player
    /// specialized sites (deduplicating overlapping worked tiles), city districts/landmarks,
    /// open/customs border crossing &amp; border-post credit tariffs, minus garrison upkeep.
    /// </summary>
    public ResourceYield CalculateTurnYield()
    {
        ResourceYield total = CalculateBorderTariffYield();
        IReadOnlyList<SpecializedSiteState> playerSites = Sites.GetSitesByOwner(PlayerCivilizationId);
        if (_settlements.Count == 0 && playerSites.Count == 0)
        {
            return total;
        }

        var workedIndices = new HashSet<int>();
        foreach ((int tileIndex, SettlementStage stage) in _settlements)
        {
            total = total.Add(CalculateSettlementBaseYield(stage));
            if (_cityMaps.TryGetValue(tileIndex, out CityMap? cityMap))
            {
                total = total.Add(cityMap.CalculateTurnYield());
            }

            total = AddWorkedTilesInRadius(tileIndex, radius: 1, workedIndices, total);
        }

        foreach (SpecializedSiteState site in playerSites)
        {
            SpecializedSiteSpec spec = SpecializedSiteCatalog.GetSpec(site.Kind);
            total = total.Add(spec.BaseYieldPerTurn);
            int siteTileIndex = Dimensions.ResolveAxialIndex(site.Position, out _);
            if (_cityMaps.TryGetValue(siteTileIndex, out CityMap? cityMap))
            {
                total = total.Add(cityMap.CalculateTurnYield());
            }

            if (spec.WorkedTileRadius > 0)
            {
                total = AddWorkedTilesInRadius(siteTileIndex, spec.WorkedTileRadius, workedIndices, total);
            }
        }

        int upkeepCredits = Sites.CalculateTotalGarrisonUpkeep(PlayerCivilizationId);
        if (upkeepCredits > 0)
        {
            int netCredits = Math.Max(0, total.Credits - upkeepCredits);
            total = new ResourceYield(
                food: total.Food,
                materials: total.Materials,
                energy: total.Energy,
                credits: netCredits,
                spaceMetals: total.SpaceMetals,
                fusionFuel: total.FusionFuel,
                exotics: total.Exotics);
        }

        return total;
    }

    private ResourceYield AddWorkedTilesInRadius(int centerIndex, int radius, HashSet<int> workedIndices, ResourceYield total)
    {
        HexCoord center = HexCoord.FromOffset(
            centerIndex % Dimensions.Width,
            centerIndex / Dimensions.Width);

        for (int dr = -radius; dr <= radius; dr++)
        {
            int dqMin = Math.Max(-radius, -dr - radius);
            int dqMax = Math.Min(radius, -dr + radius);
            for (int dq = dqMin; dq <= dqMax; dq++)
            {
                var candidate = new HexCoord(center.Q + dq, center.R + dr);
                if (Dimensions.TryResolveAxialIndex(candidate, out int tileIndex, out _) &&
                    workedIndices.Add(tileIndex))
                {
                    total = total.Add(CalculateTileIndexYield(tileIndex));
                }
            }
        }

        return total;
    }

    /// <summary>
    /// Gets the <see cref="SettlementStage"/> at <paramref name="coord"/>, or <see cref="SettlementStage.None"/> if unsettled.
    /// </summary>
    public SettlementStage GetSettlementStage(HexCoord coord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _))
        {
            return SettlementStage.None;
        }

        return _settlements.GetValueOrDefault(index, SettlementStage.None);
    }

    /// <summary>
    /// Counts how many settlements currently exist at the requested <paramref name="stage"/>.
    /// </summary>
    public int CountSettlements(SettlementStage stage)
    {
        if (!Enum.IsDefined(stage))
        {
            throw new ArgumentOutOfRangeException(nameof(stage), stage, "SettlementStage must be a defined enum value.");
        }

        if (stage == SettlementStage.None)
        {
            return Dimensions.TotalTiles - _settlements.Count;
        }

        int count = 0;
        foreach (SettlementStage value in _settlements.Values)
        {
            if (value == stage)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Checks whether the active Settler can move to <paramref name="target"/> in its current turn state.
    /// </summary>
    public bool CanMoveSettlerTo(HexCoord target)
    {
        if (!TryGetPrimarySettlerUnit(out PlanetaryUnitState? primarySettler) ||
            !Dimensions.TryResolveAxialIndex(target, out int targetIndex, out HexCoord canonicalTarget) ||
            canonicalTarget == primarySettler.Position ||
            !IsAdjacent(primarySettler.Position, canonicalTarget))
        {
            return false;
        }

        TerrainKind targetTerrain = _terrain[targetIndex];
        if (!targetTerrain.IsPassableByLandUnit())
        {
            return false;
        }

        int moveCost = _roadTiles.Contains(canonicalTarget) && primarySettler.HasRoadStrideBonus
            ? 0
            : targetTerrain.GetMovementCost();
        return primarySettler.MovementPoints >= moveCost;
    }

    /// <summary>
    /// Returns all adjacent passable hex coordinates the active Settler can currently enter.
    /// </summary>
    public IReadOnlyList<HexCoord> GetValidMoveTargets() =>
        TryGetPrimarySettlerUnit(out PlanetaryUnitState? primarySettler)
            ? GetValidMoveTargets(primarySettler.Id)
            : [];

    /// <summary>
    /// Attempts to move the Settler to an adjacent passable <paramref name="target"/> hex,
    /// deducting terrain movement points and revealing Fog radius 2 around the new position.
    /// </summary>
    public bool TryMoveSettler(HexCoord target)
    {
        if (!TryGetPrimarySettlerUnit(out PlanetaryUnitState? primarySettler) ||
            !Dimensions.TryResolveAxialIndex(target, out _, out HexCoord canonicalTarget) ||
            !IsAdjacent(primarySettler.Position, canonicalTarget))
        {
            return false;
        }

        return TryMoveUnitAlongPath(primarySettler.Id, [canonicalTarget]);
    }

    /// <summary>
    /// Attempts to move the Settler step-by-step along <paramref name="steps"/>, validating that the Settler
    /// is alive, the path is non-empty, every step is adjacent and passable, and the total cost fits within
    /// <see cref="SettlerUnit.MovementPoints"/>. Reveals Fog radius 2 at every traversed step.
    /// </summary>
    public bool TryMoveSettlerAlongPath(IReadOnlyList<HexCoord> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        return TryGetPrimarySettlerUnit(out PlanetaryUnitState? primarySettler) &&
               TryMoveUnitAlongPath(primarySettler.Id, steps);
    }

    /// <summary>
    /// Computes the shortest passable land path from the Settler's current tile to <paramref name="goal"/>
    /// within its remaining movement points and moves along it if reachable.
    /// </summary>
    public bool TryMoveSettlerTo(HexCoord goal) =>
        TryGetPrimarySettlerUnit(out PlanetaryUnitState? primarySettler) &&
        TryMoveUnit(primarySettler.Id, goal);

    /// <summary>
    /// Consumes the living Settler on its current passable unsettled tile to establish a
    /// <see cref="SettlementStage.PioneerCamp"/> and reveal Fog radius 2.
    /// </summary>
    public bool TrySettle()
    {
        if (!Settler.IsAlive)
        {
            return false;
        }

        int index = Dimensions.ResolveAxialIndex(Settler.Position, out HexCoord canonicalPos);
        if (Sites.TryGetSiteAt(canonicalPos, out _))
        {
            return false;
        }

        _settlements[index] = SettlementStage.PioneerCamp;
        _tileImprovements[index] = TileImprovementKind.None;
        Settler = new SettlerUnit(canonicalPos, 0, Settler.MaxMovementPoints, IsAlive: false);
        if (TryGetPrimarySettlerUnit(out PlanetaryUnitState? primarySettler))
        {
            primarySettler.ConsumeForSettlement();
            _ = _units.Remove(primarySettler);
            _primarySettlerUnitId = null;
        }

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Returns whether the player can establish a specialized site of <paramref name="kind"/> at
    /// <paramref name="coord"/> (not occupied by any classic settlement or specialized site).
    /// </summary>
    public bool CanEstablishSpecializedSite(HexCoord coord, SpecializedSiteKind kind, bool checkCost = true)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            _settlements.GetValueOrDefault(tileIndex, SettlementStage.None) != SettlementStage.None)
        {
            return false;
        }

        return Sites.CanEstablishSite(canonicalCoord, kind, checkCost ? Stockpile : null);
    }

    /// <summary>
    /// Attempts to establish a player-owned specialized site of <paramref name="kind"/> at
    /// <paramref name="coord"/>, spending its build cost from <see cref="Stockpile"/> and updating Fog vision.
    /// </summary>
    public bool TryEstablishSpecializedSite(HexCoord coord, SpecializedSiteKind kind, string? name = null)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            _settlements.GetValueOrDefault(tileIndex, SettlementStage.None) != SettlementStage.None)
        {
            return false;
        }

        if (!Sites.TryEstablishSite(PlayerCivilizationId, canonicalCoord, kind, TurnNumber, Stockpile, name, out _))
        {
            return false;
        }

        _tileImprovements[tileIndex] = TileImprovementKind.None;
        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Attempts to upgrade an existing player-owned specialized site at <paramref name="coord"/>
    /// (for example <c>Outpost -&gt; SmallCity -&gt; LargeCity</c>) and expands its Fog vision.
    /// </summary>
    public bool TryUpgradeSpecializedSite(HexCoord coord)
    {
        if (!Sites.TryGetSiteAt(coord, out SpecializedSiteState? site) ||
            !string.Equals(site.OwnerCivId, PlayerCivilizationId, StringComparison.Ordinal))
        {
            return false;
        }

        if (!Sites.TryUpgradeSite(coord, Stockpile, out _))
        {
            return false;
        }

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Attempts to retrieve an active planetary unit by <paramref name="unitId"/>.
    /// </summary>
    public bool TryGetUnit(int unitId, [NotNullWhen(true)] out PlanetaryUnitState? unit)
    {
        foreach (PlanetaryUnitState candidate in _units)
        {
            if (candidate.Id == unitId)
            {
                unit = candidate;
                return true;
            }
        }

        unit = null;
        return false;
    }

    /// <summary>
    /// Recruits a specialized player planetary unit of <paramref name="kind"/> at passable coordinate <paramref name="coord"/>,
    /// spending <see cref="UnitSpec.RecruitmentCost"/> from <see cref="Stockpile"/> and revealing unit vision.
    /// Returns <see langword="null"/> if the coordinate is invalid/impassable or funds are insufficient.
    /// </summary>
    public PlanetaryUnitState? RecruitUnit(UnitKind kind, HexCoord coord)
    {
        UnitSpec spec = UnitCatalog.GetSpec(kind);
        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            !_terrain[tileIndex].IsPassableByLandUnit())
        {
            return null;
        }

        if (!Stockpile.TrySpend(spec.RecruitmentCost))
        {
            return null;
        }

        var unit = new PlanetaryUnitState(
            _nextUnitId++,
            kind,
            canonicalCoord,
            PlanetaryUnitState.DefaultPlayerCivId);
        _units.Add(unit);
        RefreshActiveVision();
        return unit;
    }

    /// <summary>
    /// Spawns a hostile planetary unit for rival/scenario simulation at passable coordinate <paramref name="coord"/>
    /// without consuming player resources or revealing player Fog.
    /// </summary>
    public PlanetaryUnitState? SpawnHostileUnit(UnitKind kind, HexCoord coord, string ownerCivId)
    {
        _ = UnitCatalog.GetSpec(kind);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerCivId);
        if (string.Equals(ownerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
        {
            throw new ArgumentException("Hostile unit OwnerCivId must differ from the player civilization ID.", nameof(ownerCivId));
        }

        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            !_terrain[tileIndex].IsPassableByLandUnit())
        {
            return null;
        }

        var unit = new PlanetaryUnitState(_nextUnitId++, kind, canonicalCoord, ownerCivId);
        _units.Add(unit);
        return unit;
    }

    /// <summary>
    /// Returns all adjacent passable coordinates unit <paramref name="unitId"/> can currently enter.
    /// </summary>
    public IReadOnlyList<HexCoord> GetValidMoveTargets(int unitId)
    {
        if (!TryGetUnit(unitId, out PlanetaryUnitState? unit) || !unit.IsAlive)
        {
            return [];
        }

        var targets = new List<HexCoord>(6);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!Dimensions.TryResolveNeighbor(unit.Position, dir, out HexCoord neighbor))
            {
                continue;
            }

            int index = Dimensions.ResolveAxialIndex(neighbor, out HexCoord canonicalNeighbor);
            if (canonicalNeighbor == unit.Position || targets.Contains(canonicalNeighbor))
            {
                continue;
            }

            TerrainKind terrain = _terrain[index];
            if (!terrain.IsPassableByLandUnit())
            {
                continue;
            }

            bool isRoad = _roadTiles.Contains(canonicalNeighbor);
            int stepCost = isRoad && unit.HasRoadStrideBonus ? 0 : terrain.GetMovementCost();
            if (unit.MovementPoints >= stepCost)
            {
                targets.Add(canonicalNeighbor);
            }
        }

        return targets;
    }

    /// <summary>
    /// Computes the road-aware shortest passable land path for <paramref name="unitId"/> to <paramref name="targetCoord"/>.
    /// </summary>
    public HexPathResult FindUnitPath(int unitId, HexCoord targetCoord, bool maskUnexplored = false)
    {
        if (!TryGetUnit(unitId, out PlanetaryUnitState? unit))
        {
            return HexPathResult.Unreachable;
        }

        return UnitPathfinder.FindPath(
            Dimensions,
            _terrain,
            unit,
            targetCoord,
            _roadTiles,
            maskUnexplored ? Fog : null);
    }

    /// <summary>
    /// Attempts to move unit <paramref name="unitId"/> along the road-aware shortest passable path to <paramref name="targetCoord"/>.
    /// </summary>
    public bool TryMoveUnit(int unitId, HexCoord targetCoord)
    {
        if (!TryGetUnit(unitId, out PlanetaryUnitState? unit) || !unit.IsAlive)
        {
            return false;
        }

        HexPathResult path = UnitPathfinder.FindPath(Dimensions, _terrain, unit, targetCoord, _roadTiles);
        if (!path.IsReachable || path.Steps.Count == 0)
        {
            return false;
        }

        return TryMoveUnitAlongPath(unitId, path.Steps);
    }

    /// <summary>
    /// Attempts to move unit <paramref name="unitId"/> step-by-step along <paramref name="steps"/>,
    /// revealing player Fog when owned by the player and syncing <see cref="Settler"/> if applicable.
    /// </summary>
    public bool TryMoveUnitAlongPath(int unitId, IReadOnlyList<HexCoord> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (!TryGetUnit(unitId, out PlanetaryUnitState? unit) || !unit.IsAlive)
        {
            return false;
        }

        bool isPlayerUnit = string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal);
        if (!unit.MoveAlongPath(Dimensions, _terrain, steps, _roadTiles, isPlayerUnit ? Fog : null))
        {
            return false;
        }

        if (_primarySettlerUnitId == unit.Id)
        {
            Settler = Settler with
            {
                Position = unit.Position,
                MovementPoints = unit.MovementPoints,
            };
        }

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Attempts to execute specialized <paramref name="actionKind"/> for unit <paramref name="unitId"/>
    /// against optional <paramref name="targetCoord"/>, enforcing action point costs and deterministic rules.
    /// </summary>
    public bool TryExecuteUnitAction(int unitId, UnitActionKind actionKind, HexCoord? targetCoord = null)
    {
        if (!TryGetUnit(unitId, out PlanetaryUnitState? unit))
        {
            LastUnitActionResult = UnitActionResult.Failure(
                actionKind,
                Math.Max(0, unitId),
                targetCoord ?? default,
                "Selected unit no longer exists.");
            return false;
        }

        if (actionKind == UnitActionKind.FoundSettlement &&
            Sites.TryGetSiteAt(unit.Position, out _))
        {
            LastUnitActionResult = UnitActionResult.Failure(
                actionKind,
                unit.Id,
                unit.Position,
                "A specialized strategic site already occupies this tile.");
            return false;
        }

        var context = new PlanetaryUnitActionContext(
            Dimensions,
            _terrain,
            Fog,
            BorderGrid,
            _units,
            _roadTiles,
            _settlements,
            IsRivalBorderTile,
            TryAttackRivalOutpost,
            _resourceDeposits,
            _tileImprovements,
            Stockpile,
            coord => Sites.TryGetSiteAt(coord, out _));

        UnitActionResult result = PlanetaryUnitActionResolver.Execute(unit, actionKind, targetCoord, context);
        LastUnitActionResult = result;
        if (!result.Succeeded)
        {
            return false;
        }

        bool primaryWasAliveBefore = _primarySettlerUnitId.HasValue;
        SyncPrimarySettlerState();
        bool primaryKilledOrConsumed = primaryWasAliveBefore && !_primarySettlerUnitId.HasValue;

        if (actionKind == UnitActionKind.FoundSettlement || primaryKilledOrConsumed || !unit.IsAlive || result.TargetDefeated)
        {
            RefreshActiveVision();
        }

        return true;
    }

    /// <summary>
    /// Upgrades an existing <see cref="SettlementStage.PioneerCamp"/> at <paramref name="tile"/>
    /// to a <see cref="SettlementStage.City"/> and expands its Fog vision radius to 3.
    /// </summary>
    public bool TryUpgradeCampToCity(HexCoord tile)
    {
        if (!Dimensions.TryResolveAxialIndex(tile, out int index, out _))
        {
            return false;
        }

        if (_settlements.GetValueOrDefault(index, SettlementStage.None) != SettlementStage.PioneerCamp)
        {
            return false;
        }

        _settlements[index] = SettlementStage.City;
        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Advances the turn counter, applies <see cref="CalculateTurnYield"/> to <see cref="Stockpile"/>,
    /// restores movement points for a living Settler, and maintains active settlement and unit vision in the Fog grid.
    /// </summary>
    public void EndTurn()
    {
        int nextTurn = checked(TurnNumber + 1);
        Stockpile.AddYields(CalculateTurnYield());
        TurnNumber = nextTurn;
        if (Settler.IsAlive)
        {
            Settler = Settler with { MovementPoints = Settler.MaxMovementPoints };
        }

        foreach (PlanetaryUnitState unit in _units)
        {
            unit.ResetTurnPoints();
        }

        foreach ((int tileIndex, CityMap cityMap) in _cityMaps)
        {
            SettlementStage stage = _settlements.GetValueOrDefault(tileIndex, SettlementStage.None);
            ResourceYield baseSupply = stage != SettlementStage.None
                ? CalculateSettlementBaseYield(stage)
                : Sites.CalculateSiteBonusYield(cityMap.PlanetCoord);
            int radius = stage != SettlementStage.None
                ? 1
                : (Sites.TryGetSiteAt(cityMap.PlanetCoord, out SpecializedSiteState? site)
                    ? SpecializedSiteCatalog.GetSpec(site.Kind).WorkedTileRadius
                    : 1);
            ResourceYield settlementSupply = AddWorkedTilesInRadius(tileIndex, radius, [], baseSupply);
            cityMap.AdvanceTurn(settlementSupply.Energy);
        }

        if (_aiCoordinator is not null)
        {
            HexCoord? playerSettlerCoord = Settler.IsAlive ? Settler.Position : null;
            _aiCoordinator.AdvancePlanetTurn(
                nextTurn,
                Dimensions,
                _terrain,
                _resourceDeposits,
                BorderGrid,
                playerSettlerCoord,
                _settlements,
                ResolvePrimaryPlayerCrossingRegime());
        }

        if (IsWeatherEnabled)
        {
            WeatherSimulation.AdvanceTurn(Weather, _terrain, _weatherSeed, nextTurn, allowSpawning: true);
        }
        else if (Weather.CountTotalActive() > 0)
        {
            WeatherSimulation.AdvanceTurn(Weather, _terrain, _weatherSeed, nextTurn, allowSpawning: false);
        }

        RefreshActiveVision();
    }

    internal static ResourceYield CalculateTileYield(
        TerrainKind terrain,
        TileResourceDeposit? deposit,
        bool hasSpaceport,
        TileImprovementKind improvement = TileImprovementKind.None)
    {
        ResourceYield yield = GetTerrainBaseYield(terrain);
        if (deposit is { } dep)
        {
            bool needsSpaceport = dep.RequiresSpaceport || dep.Kind.IsSpace();
            if (!needsSpaceport || hasSpaceport)
            {
                yield = yield.Add(dep.ToYield());
            }
        }

        if (improvement != TileImprovementKind.None)
        {
            yield = yield.Add(TileImprovementCatalog.GetYieldBonus(improvement, terrain, deposit));
        }

        return yield;
    }

    internal static bool AreAdjacent(HexMapDimensions dimensions, HexCoord origin, HexCoord canonicalTarget)
    {
        if (canonicalTarget == origin)
        {
            return false;
        }

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(origin, dir, out HexCoord neighbor) &&
                neighbor == canonicalTarget)
            {
                return true;
            }
        }

        return false;
    }

    private BorderCrossingRegime ResolvePrimaryPlayerCrossingRegime()
    {
        ReadOnlySpan<TileBorderState> tiles = BorderGrid.Tiles;
        for (int i = 0; i < tiles.Length; i++)
        {
            if (!tiles[i].IsCrossing)
            {
                continue;
            }

            HexCoord coord = HexCoord.FromOffset(i % Dimensions.Width, i / Dimensions.Width);
            if (_aiCoordinator is not null && _aiCoordinator.IsRivalBorderTile(coord))
            {
                continue;
            }

            if (tiles[i].CrossingRegime is { } regime)
            {
                return regime;
            }
        }

        return BorderCrossingRegime.Customs;
    }

    private ResourceYield CalculateTileIndexYield(int tileIndex)
    {
        TerrainKind tileTerrain = _terrain[tileIndex];
        ResourceYield yield = CalculateTileYield(
            tileTerrain,
            _resourceDeposits[tileIndex],
            HasSpaceport,
            _tileImprovements[tileIndex]);
        if (tileTerrain.IsPassableByLandUnit() && HasAdjacentVolcano(tileIndex))
        {
            yield = yield.Add(new ResourceYield(food: 1));
        }

        WeatherKind weather = Weather.GetWeatherAt(tileIndex % Dimensions.Width, tileIndex / Dimensions.Width);
        if (weather != WeatherKind.Clear && !(weather == WeatherKind.RainCloud && !tileTerrain.IsPassableByLandUnit()))
        {
            yield = WeatherSimulation.ApplyWeatherToTileYield(yield, weather, HasSpaceEraUnlocked());
        }

        return yield;
    }

    private bool HasAdjacentVolcano(int tileIndex)
    {
        HexCoord center = HexCoord.FromOffset(tileIndex % Dimensions.Width, tileIndex / Dimensions.Width);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                Dimensions.TryResolveAxialIndex(neighbor, out int neighborIndex, out _) &&
                _terrain[neighborIndex] == TerrainKind.Volcano)
            {
                return true;
            }
        }

        return false;
    }

    private void SyncPrimarySettlerState()
    {
        if (!_primarySettlerUnitId.HasValue)
        {
            return;
        }

        if (TryGetUnit(_primarySettlerUnitId.Value, out PlanetaryUnitState? primarySettler) && primarySettler.IsAlive)
        {
            Settler = new SettlerUnit(
                primarySettler.Position,
                primarySettler.MovementPoints,
                primarySettler.MaxMovementPoints,
                IsAlive: true);
        }
        else
        {
            Settler = new SettlerUnit(Settler.Position, 0, Settler.MaxMovementPoints, IsAlive: false);
            _primarySettlerUnitId = null;
        }
    }

    private bool IsAdjacent(HexCoord origin, HexCoord canonicalTarget) =>
        AreAdjacent(Dimensions, origin, canonicalTarget);

    private bool TryGetPrimarySettlerUnit([NotNullWhen(true)] out PlanetaryUnitState? primarySettler)
    {
        if (_primarySettlerUnitId.HasValue &&
            TryGetUnit(_primarySettlerUnitId.Value, out PlanetaryUnitState? candidate) &&
            candidate.IsAlive)
        {
            primarySettler = candidate;
            return true;
        }

        primarySettler = null;
        return false;
    }

    private OutpostCombatOutcome? TryAttackRivalOutpost(HexCoord targetCoord, int attackerStrength)
    {
        if (_aiCoordinator is null || !_aiCoordinator.IsRivalBorderTile(targetCoord))
        {
            return null;
        }

        TileBorderState border = BorderGrid.GetTile(targetCoord);
        if (!border.IsBorderTile)
        {
            return null;
        }

        int defense = border.Kind switch
        {
            BorderTileKind.FortifiedLine => 10,
            BorderTileKind.Wall => 7,
            BorderTileKind.BorderCrossing => 6,
            _ => 4,
        };
        int damage = Math.Clamp(30 + ((attackerStrength - defense) * 5), 20, 100);
        int counterDamage = Math.Clamp(16 - ((attackerStrength - defense) * 2), 4, 30);
        bool defeated = damage >= 40 || border.Kind == BorderTileKind.Fence;
        if (defeated)
        {
            BorderGrid.SetTile(targetCoord, TileBorderState.None);
        }

        return new OutpostCombatOutcome(damage, counterDamage, defeated);
    }

    private void RefreshActiveVision()
    {
        Fog.DimVisibleToExplored();

        foreach ((int tileIndex, SettlementStage stage) in _settlements)
        {
            int col = tileIndex % Dimensions.Width;
            int row = tileIndex / Dimensions.Width;
            HexCoord settlementCoord = HexCoord.FromOffset(col, row);
            int visionRadius = stage == SettlementStage.City
                ? CityVisionRadius
                : PioneerCampVisionRadius;
            Fog.RevealRadius(settlementCoord, visionRadius);
        }

        foreach (SpecializedSiteState site in Sites.GetSitesByOwner(PlayerCivilizationId))
        {
            int visionRadius = SpecializedSiteCatalog.GetSpec(site.Kind).VisionRadius;
            Fog.RevealRadius(site.Position, visionRadius);
        }

        if (Settler.IsAlive)
        {
            Fog.RevealRadius(Settler.Position, SettlerVisionRadius);
        }

        foreach (PlanetaryUnitState unit in _units)
        {
            if (unit.IsAlive && string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                Fog.RevealRadius(unit.Position, unit.VisionRadius);
            }
        }
    }
}
