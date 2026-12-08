using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Civitas.Core.AI;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Progression;
using Civitas.Core.World;

namespace Civitas.Core.Simulation;

/// <summary>
/// Minimal, deterministic planetary turn simulation managing terrain, fog of war, borders,
/// strategic resource stockpiles and yields, the active Settler unit, and the Settler -&gt; Pioneer Camp -&gt; City founding loop.
/// </summary>
public sealed class PlanetTurnSession
{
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
    private readonly Dictionary<int, SettlementStage> _settlements = [];
    private readonly ReadOnlyDictionary<int, SettlementStage> _readOnlySettlements;
    private readonly Dictionary<int, CityMap> _cityMaps = [];
    private readonly ReadOnlyDictionary<int, CityMap> _readOnlyCityMaps;
    private AiSimulationCoordinator? _aiCoordinator;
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
        Stockpile = initialStockpile is null ? new ResourceStockpile() : initialStockpile.Clone();
        Progression = new ProgressionState(progressionGraph ?? DefaultProgressionCatalog.CreateGraph(), Stockpile);
        _readOnlySettlements = new ReadOnlyDictionary<int, SettlementStage>(_settlements);
        _readOnlyCityMaps = new ReadOnlyDictionary<int, CityMap>(_cityMaps);
        TurnNumber = 1;
        Settler = new SettlerUnit(canonicalStart, settlerMaxMovementPoints, settlerMaxMovementPoints, IsAlive: true);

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
    /// Gets the fog-of-war visibility grid for this planet.
    /// </summary>
    public FogGrid Fog { get; }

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
        if (_settlements.GetValueOrDefault(tileIndex, SettlementStage.None) == SettlementStage.None)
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
            TerrainKind.Grassland => new ResourceYield(food: 1),
            TerrainKind.Forest => new ResourceYield(materials: 1),
            TerrainKind.Hills => new ResourceYield(materials: 1),
            TerrainKind.Coast => new ResourceYield(food: 1),
            TerrainKind.Ocean or TerrainKind.Mountain => ResourceYield.Zero,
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

        return new ResourceYield(credits: credits);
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

        return AddSettlementWorkedTiles(centerIndex, [], total);
    }

    /// <summary>
    /// Calculates the net per-turn <see cref="ResourceYield"/> across all active settlements
    /// (deduplicating overlapping worked tiles), city districts/landmarks, plus open/customs border crossing credit tariffs.
    /// </summary>
    public ResourceYield CalculateTurnYield()
    {
        ResourceYield total = CalculateBorderTariffYield();
        if (_settlements.Count == 0)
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

            total = AddSettlementWorkedTiles(tileIndex, workedIndices, total);
        }

        return total;
    }

    private ResourceYield AddSettlementWorkedTiles(int centerIndex, HashSet<int> workedIndices, ResourceYield total)
    {
        if (workedIndices.Add(centerIndex))
        {
            total = total.Add(CalculateTileIndexYield(centerIndex));
        }

        HexCoord center = HexCoord.FromOffset(
            centerIndex % Dimensions.Width,
            centerIndex / Dimensions.Width);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                Dimensions.TryResolveAxialIndex(neighbor, out int neighborIndex, out _) &&
                workedIndices.Add(neighborIndex))
            {
                total = total.Add(CalculateTileIndexYield(neighborIndex));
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
    public bool CanMoveSettlerTo(HexCoord target) =>
        TryValidateMove(target, out _, out _, out _);

    /// <summary>
    /// Returns all adjacent passable hex coordinates the active Settler can currently enter.
    /// </summary>
    public IReadOnlyList<HexCoord> GetValidMoveTargets()
    {
        if (!Settler.IsAlive || Settler.MovementPoints <= 0)
        {
            return [];
        }

        var targets = new List<HexCoord>(6);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!Dimensions.TryResolveNeighbor(Settler.Position, dir, out HexCoord neighbor))
            {
                continue;
            }

            int index = Dimensions.ResolveAxialIndex(neighbor, out HexCoord canonicalNeighbor);
            if (canonicalNeighbor == Settler.Position || targets.Contains(canonicalNeighbor))
            {
                continue;
            }

            TerrainKind terrain = _terrain[index];
            if (terrain.IsPassableByLandUnit() && Settler.MovementPoints >= terrain.GetMovementCost())
            {
                targets.Add(canonicalNeighbor);
            }
        }

        return targets;
    }

    /// <summary>
    /// Attempts to move the Settler to an adjacent passable <paramref name="target"/> hex,
    /// deducting terrain movement points and revealing Fog radius 2 around the new position.
    /// </summary>
    public bool TryMoveSettler(HexCoord target)
    {
        if (!TryValidateMove(target, out HexCoord canonicalTarget, out _, out int moveCost))
        {
            return false;
        }

        Settler = Settler with
        {
            Position = canonicalTarget,
            MovementPoints = Settler.MovementPoints - moveCost,
        };

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Attempts to move the Settler step-by-step along <paramref name="steps"/>, validating that the Settler
    /// is alive, the path is non-empty, every step is adjacent and passable, and the total cost fits within
    /// <see cref="SettlerUnit.MovementPoints"/>. Reveals Fog radius 2 at every traversed step.
    /// </summary>
    public bool TryMoveSettlerAlongPath(IReadOnlyList<HexCoord> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);

        if (!Settler.IsAlive || steps.Count == 0)
        {
            return false;
        }

        var resolvedSteps = new (HexCoord Coord, int Cost)[steps.Count];
        HexCoord previous = Settler.Position;
        int totalCost = 0;

        for (int i = 0; i < steps.Count; i++)
        {
            if (!Dimensions.TryResolveAxialIndex(steps[i], out int stepIndex, out HexCoord canonicalStep))
            {
                return false;
            }

            if (!IsAdjacent(previous, canonicalStep))
            {
                return false;
            }

            TerrainKind stepTerrain = _terrain[stepIndex];
            if (!stepTerrain.IsPassableByLandUnit())
            {
                return false;
            }

            int stepCost = stepTerrain.GetMovementCost();
            totalCost = checked(totalCost + stepCost);
            if (totalCost > Settler.MovementPoints)
            {
                return false;
            }

            resolvedSteps[i] = (canonicalStep, stepCost);
            previous = canonicalStep;
        }

        for (int i = 0; i < resolvedSteps.Length; i++)
        {
            (HexCoord stepCoord, int stepCost) = resolvedSteps[i];
            Settler = Settler with
            {
                Position = stepCoord,
                MovementPoints = Settler.MovementPoints - stepCost,
            };
            Fog.RevealRadius(stepCoord, SettlerVisionRadius);
        }

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Computes the shortest passable land path from the Settler's current tile to <paramref name="goal"/>
    /// within its remaining movement points and moves along it if reachable.
    /// </summary>
    public bool TryMoveSettlerTo(HexCoord goal)
    {
        if (!Settler.IsAlive)
        {
            return false;
        }

        HexPathResult path = HexPathfinder.FindLandPath(
            Dimensions,
            _terrain,
            Settler.Position,
            goal,
            Settler.MovementPoints);

        if (!path.IsReachable || path.Steps.Count == 0)
        {
            return false;
        }

        return TryMoveSettlerAlongPath(path.Steps);
    }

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
        _settlements[index] = SettlementStage.PioneerCamp;
        Settler = new SettlerUnit(canonicalPos, 0, Settler.MaxMovementPoints, IsAlive: false);

        RefreshActiveVision();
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

        foreach ((int tileIndex, CityMap cityMap) in _cityMaps)
        {
            SettlementStage stage = _settlements[tileIndex];
            ResourceYield settlementSupply = AddSettlementWorkedTiles(tileIndex, [], CalculateSettlementBaseYield(stage));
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

        RefreshActiveVision();
    }

    internal static ResourceYield CalculateTileYield(
        TerrainKind terrain,
        TileResourceDeposit? deposit,
        bool hasSpaceport)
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

    private ResourceYield CalculateTileIndexYield(int tileIndex) =>
        CalculateTileYield(_terrain[tileIndex], _resourceDeposits[tileIndex], HasSpaceport);

    private bool TryValidateMove(
        HexCoord target,
        out HexCoord canonicalTarget,
        out int targetIndex,
        out int moveCost)
    {
        canonicalTarget = default;
        targetIndex = -1;
        moveCost = 0;

        if (!Settler.IsAlive || !Dimensions.TryResolveAxialIndex(target, out targetIndex, out canonicalTarget))
        {
            return false;
        }

        if (canonicalTarget == Settler.Position)
        {
            return false;
        }

        if (!IsAdjacent(Settler.Position, canonicalTarget))
        {
            return false;
        }

        TerrainKind targetTerrain = _terrain[targetIndex];
        if (!targetTerrain.IsPassableByLandUnit())
        {
            return false;
        }

        moveCost = targetTerrain.GetMovementCost();
        return Settler.MovementPoints >= moveCost;
    }

    private bool IsAdjacent(HexCoord origin, HexCoord canonicalTarget) =>
        AreAdjacent(Dimensions, origin, canonicalTarget);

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

        if (Settler.IsAlive)
        {
            Fog.RevealRadius(Settler.Position, SettlerVisionRadius);
        }
    }
}
