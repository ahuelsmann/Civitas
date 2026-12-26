using System.Collections.ObjectModel;
using Civitas.Core.AI;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Events;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Core.Simulation;

/// <summary>
/// Minimal, deterministic planetary turn simulation managing terrain, fog of war, borders,
/// strategic resource stockpiles and yields, the active Settler unit, and the Settler -&gt; Pioneer Camp -&gt; City founding loop.
/// </summary>
public sealed partial class PlanetTurnSession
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

    /// <summary>
    /// Number of turns required to research Fire (<see cref="DefaultProgressionCatalog.FireNodeId"/>)
    /// once the player's first planetary settlement has been founded.
    /// </summary>
    public const int FireResearchTurns = 5;

    private readonly TerrainKind[] _terrain;
    private readonly TileResourceDeposit?[] _resourceDeposits;
    private readonly TileImprovementKind[] _tileImprovements;
    private readonly bool[] _riverTiles;
    private readonly Dictionary<int, SettlementStage> _settlements = [];
    private readonly ReadOnlyDictionaryView<int, SettlementStage> _readOnlySettlements;
    private readonly Dictionary<int, CityMap> _cityMaps = [];
    private readonly ReadOnlyDictionaryView<int, CityMap> _readOnlyCityMaps;
    private readonly List<PlanetaryUnitState> _units = [];
    private readonly ReadOnlyListView<PlanetaryUnitState> _readOnlyUnits;
    private readonly HashSet<HexCoord> _roadTiles = [];
    private readonly ReadOnlySet<HexCoord> _readOnlyRoadTiles;
    private int _nextUnitId = 1;
    private int? _primarySettlerUnitId;
    private AiSimulationCoordinator? _aiCoordinator;
    private WorldSeed _weatherSeed;
    private bool _hasManualSpaceport;
    private DomainEventCollector _events = new();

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
        WorldSeed worldSeed,
        PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial,
        bool[]? riverTiles = null,
        IGameContentCatalog? contentCatalog = null,
        string? planetArchetypeId = null)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(borderGrid);
        ArgumentOutOfRangeException.ThrowIfLessThan(settlerMaxMovementPoints, 1);
        if (!Enum.IsDefined(bodyKind))
        {
            throw new ArgumentOutOfRangeException(nameof(bodyKind), bodyKind, "PlanetBodyKind must be a defined enum value.");
        }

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
        _riverTiles = new bool[dimensions.TotalTiles];
        if (riverTiles is not null)
        {
            if (riverTiles.Length != dimensions.TotalTiles)
            {
                throw new ArgumentException(
                    $"Expected {dimensions.TotalTiles} river slots for {dimensions.Width}x{dimensions.Height} map, got {riverTiles.Length}.",
                    nameof(riverTiles));
            }

            Array.Copy(riverTiles, _riverTiles, dimensions.TotalTiles);
        }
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

        ContentCatalog = GameContentCatalog.ScopeToPlanet(contentCatalog ?? GameContentCatalog.Default, planetArchetypeId);
        PlanetArchetypeId = planetArchetypeId;
        int startIndex = dimensions.ResolveAxialIndex(settlerStart, out HexCoord canonicalStart);
        if (!GameContentCatalog.IsTerrainPassable(ContentCatalog, _terrain[startIndex]))
        {
            throw new ArgumentException(
                $"Settler starting terrain '{_terrain[startIndex]}' at {canonicalStart} is impassable.",
                nameof(settlerStart));
        }

        Dimensions = dimensions;
        WorldSeed = worldSeed;
        BodyKind = bodyKind;
        BorderGrid = borderGrid;
        Fog = new FogGrid(dimensions);
        Weather = new WeatherGrid(dimensions);
        _weatherSeed = worldSeed;
        Stockpile = initialStockpile is null ? new ResourceStockpile() : initialStockpile.Clone();
        Progression = new ProgressionState(progressionGraph ?? BuildProgressionGraph(ContentCatalog), Stockpile);
        Sites = new SpecializedSiteRegistry(dimensions, _terrain, ContentCatalog, bodyKind.SupportsTerrestrialSettler());
        _readOnlySettlements = new ReadOnlyDictionaryView<int, SettlementStage>(_settlements);
        _readOnlyCityMaps = new ReadOnlyDictionaryView<int, CityMap>(_cityMaps);
        _readOnlyUnits = new ReadOnlyListView<PlanetaryUnitState>(_units);
        _readOnlyRoadTiles = new ReadOnlySet<HexCoord>(_roadTiles);
        TurnNumber = 1;
        if (bodyKind.SupportsTerrestrialSettler())
        {
            Settler = new SettlerUnit(canonicalStart, settlerMaxMovementPoints, settlerMaxMovementPoints, IsAlive: true);
            UnitSpec settlerSpec = UnitCatalog.GetSpec(UnitKind.Settler);
            bool hasCatalogSettler = ContentCatalog.TryGetUnitVariant(UnitKind.Settler, PlayerCivilizationId, out UnitDefinition? settlerDef);
            var startingSettler = new PlanetaryUnitState(
                _nextUnitId++,
                UnitKind.Settler,
                canonicalStart,
                PlanetaryUnitState.DefaultPlayerCivId,
                movementPoints: settlerMaxMovementPoints,
                maxMovementPoints: settlerMaxMovementPoints,
                maxActionPoints: hasCatalogSettler ? settlerDef!.ActionPoints : settlerSpec.MaxActionPoints,
                visionRadius: hasCatalogSettler ? settlerDef!.SightRange : settlerSpec.VisionRadius,
                maxHealth: hasCatalogSettler ? settlerDef!.MaxHealth : null,
                catalogUnitId: hasCatalogSettler ? settlerDef!.Id : null);
            _units.Add(startingSettler);
            _primarySettlerUnitId = startingSettler.Id;
            RefreshActiveVision();
        }
        else
        {
            Settler = new SettlerUnit(canonicalStart, 0, settlerMaxMovementPoints, IsAlive: false);
            _primarySettlerUnitId = null;
            RefreshActiveVision();
            Fog.RevealRadius(canonicalStart, SettlerVisionRadius);
        }
    }

    internal static ProgressionGraph BuildProgressionGraph(IGameContentCatalog contentCatalog)
    {
        ArgumentNullException.ThrowIfNull(contentCatalog);

        var techsById = new Dictionary<string, TechDefinition>(contentCatalog.Techs.Count, StringComparer.Ordinal);
        foreach (TechDefinition tech in contentCatalog.Techs)
        {
            techsById.TryAdd(tech.Id, tech);
        }

        ProgressionGraph baseline = DefaultProgressionCatalog.CreateGraph();
        var nodes = new List<ProgressionNode>(baseline.Nodes.Count);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (ProgressionNode node in baseline.Nodes)
        {
            seenIds.Add(node.Id);
            if (node.Tree == ProgressionTreeKind.Technology &&
                techsById.TryGetValue(node.Id, out TechDefinition? techDef))
            {
                List<string> mergedPrerequisites = GameContentCatalogValidator.BuildMergedTechPrerequisites(baseline, node, techDef);

                nodes.Add(new ProgressionNode(
                    node.Id,
                    techDef.DisplayNameKey,
                    node.Tree,
                    techDef.Era,
                    techDef.ResearchCost,
                    node.Summary,
                    node.ExclusiveBranchGroupId,
                    mergedPrerequisites,
                    node.ExcludesNodeIds,
                    node.ForbiddenByNodeIds,
                    techDef.ResearchTurns > 0 ? techDef.ResearchTurns : node.ResearchTurns));
            }
            else
            {
                nodes.Add(node);
            }
        }

        foreach (TechDefinition tech in contentCatalog.Techs)
        {
            if (seenIds.Add(tech.Id))
            {
                nodes.Add(new ProgressionNode(
                    tech.Id,
                    tech.DisplayNameKey,
                    ProgressionTreeKind.Technology,
                    tech.Era,
                    tech.ResearchCost,
                    tech.DisplayNameKey,
                    requiresNodeIds: tech.PrerequisiteTechIds,
                    researchTurns: tech.ResearchTurns));
            }
        }

        return new ProgressionGraph(nodes);
    }

    /// <summary>
    /// Gets the active data-driven content catalog governing biome yields, units, sites, and technologies.
    /// </summary>
    public IGameContentCatalog ContentCatalog { get; }

    /// <summary>
    /// Gets the optional catalog planet archetype ID scoping biome rules for this session.
    /// </summary>
    public string? PlanetArchetypeId { get; }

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
    /// Gets the celestial body classification governing atmosphere and weather support.
    /// </summary>
    public PlanetBodyKind BodyKind { get; }

    /// <summary>
    /// Gets the planetary terrain buffer in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<TerrainKind> TerrainTiles => _terrain;

    /// <summary>
    /// Gets the planetary tile improvement buffer in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<TileImprovementKind> TileImprovements => _tileImprovements;

    /// <summary>
    /// Gets the planetary fresh-water river mask buffer in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<bool> RiverTiles => _riverTiles;

    /// <summary>
    /// Returns whether a fresh-water river flows across <c>(col, row)</c>.
    /// </summary>
    public bool HasRiver(int col, int row) =>
        _riverTiles[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Returns whether a fresh-water river flows across <paramref name="coord"/>.
    /// </summary>
    public bool HasRiver(HexCoord coord) =>
        _riverTiles[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Returns whether <paramref name="coord"/> lies on or adjacent to a fresh-water river (honoring wrapping).
    /// </summary>
    public bool HasFreshWaterAccess(HexCoord coord)
    {
        int tileIndex = Dimensions.ResolveAxialIndex(coord, out _);
        return !_terrain[tileIndex].IsWaterTerrain() && (_riverTiles[tileIndex] || HasAdjacentRiver(tileIndex));
    }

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

    /// <summary>Gets whether the Fire technology (<see cref="DefaultProgressionCatalog.FireNodeId"/>) is unlocked.</summary>
    public bool HasFireTechUnlocked => Progression.IsUnlocked(DefaultProgressionCatalog.FireNodeId);

    /// <summary>Gets the number of turns progressed toward researching Fire (0 to <see cref="FireResearchTurns"/>).</summary>
    public int FireResearchProgressTurns { get; private set; }

    /// <summary>Gets the number of turns required to research Fire (<see cref="DefaultProgressionCatalog.FireNodeId"/>).</summary>
    public int GetFireRequiredTurns() =>
        Progression.Graph.TryGetNode(DefaultProgressionCatalog.FireNodeId, out ProgressionNode? fireNode) &&
        fireNode.ResearchTurns > 0
            ? fireNode.ResearchTurns
            : FireResearchTurns;

    /// <summary>Gets whether the player has founded at least one settlement on this planet.</summary>
    public bool HasFoundedFirstSettlement
    {
        get
        {
            if (_settlements.Count > 0)
            {
                return true;
            }

            foreach (SpecializedSiteState site in Sites.GetSitesByOwner(PlayerCivilizationId))
            {
                if (site.Kind is SpecializedSiteKind.Outpost or SpecializedSiteKind.SmallCity or SpecializedSiteKind.LargeCity)
                {
                    return true;
                }
            }

            return false;
        }
    }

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
    /// Gets the deterministic domain event collector recording actions and turn transitions for this session.
    /// </summary>
    public DomainEventCollector Events => _events;

    /// <summary>
    /// Gets the optional celestial body name stamped onto planetary domain events for multi-planet attribution.
    /// </summary>
    public string? PlanetName { get; private set; }

    internal void AttachEventCollector(DomainEventCollector collector, string? planetName = null)
    {
        ArgumentNullException.ThrowIfNull(collector);
        _events = collector;
        if (!string.IsNullOrWhiteSpace(planetName))
        {
            PlanetName = planetName;
        }
    }

    internal void SyncTurnNumber(int turnNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);
        TurnNumber = turnNumber;
    }

    /// <summary>
    /// Attempts to unlock progression node <paramref name="nodeId"/> using <see cref="Stockpile"/> credits
    /// and enforcing all prerequisite, exclusive-fork, and cross-tree constraints.
    /// </summary>
    public bool TryUnlockProgressionNode(string nodeId)
    {
        if (string.Equals(nodeId, DefaultProgressionCatalog.FireNodeId, StringComparison.Ordinal) &&
            !HasFoundedFirstSettlement)
        {
            return false;
        }

        if (!Progression.TryUnlock(nodeId))
        {
            return false;
        }

        ProgressionNode unlocked = Progression.Graph.GetNode(nodeId);
        if (string.Equals(unlocked.Id, DefaultProgressionCatalog.FireNodeId, StringComparison.Ordinal))
        {
            FireResearchProgressTurns = GetFireRequiredTurns();
        }

        _events.Record(new TechUnlockedEvent(
            TurnNumber,
            unlocked.Id,
            unlocked.Name,
            unlocked.Tree,
            unlocked.Era,
            unlocked.CreditCost));
        return true;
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
}
