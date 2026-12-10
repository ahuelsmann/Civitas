using System.Collections.ObjectModel;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Space;

/// <summary>
/// Playable Star System turn simulation wrapping <see cref="StarSystemMap"/>, Turn-1 Fog-of-War,
/// <see cref="BorderGrid"/>, spaceborne units (<see cref="SpaceUnitKind.SpaceProbe"/>,
/// <see cref="SpaceUnitKind.ColonyShip"/>, <see cref="SpaceUnitKind.Freighter"/>),
/// Fog-safe <see cref="SpacePathfinder"/> movement, deterministic auto-exploration,
/// space resource collection, and lazy planetary landing into <see cref="ColonizedPlanets"/>.
/// </summary>
[CLSCompliant(false)]
public sealed class StarSystemTurnSession
{
    /// <summary>
    /// Default planetary dimensions used when lazily materializing a colonized planet or moon.
    /// </summary>
    public static HexMapDimensions DefaultPlanetDimensions { get; } = new(22, 14, wrapsEastWest: true);

    private readonly SpaceObjectKind[] _objects;
    private readonly SpaceUnitRoster _roster;
    private readonly Dictionary<HexCoord, ColonizedBody> _colonizedPlanets = [];
    private readonly Dictionary<HexCoord, ColonizedBody> _planetSurfaces = [];
    private readonly ReadOnlyDictionary<HexCoord, ColonizedBody> _readOnlyColonizedPlanets;

    private readonly WorldGenerationVersion _generationVersion;

    /// <summary>
    /// Initializes a new <see cref="StarSystemTurnSession"/> from <paramref name="map"/>.
    /// </summary>
    public StarSystemTurnSession(
        StarSystemMap map,
        HexMapDimensions? planetDimensions = null,
        ResourceStockpile? stockpile = null,
        bool hasSpaceport = false,
        WorldGenerationVersion generationVersion = WorldGenerationVersion.CurrentV2)
    {
        ArgumentNullException.ThrowIfNull(map);

        Map = map;
        PlanetDimensions = planetDimensions ?? DefaultPlanetDimensions;
        Stockpile = stockpile ?? new ResourceStockpile();
        _generationVersion = generationVersion;
        BorderGrid = new BorderGrid(map.Dimensions);
        _objects = map.ToObjectArray();
        _roster = new SpaceUnitRoster(MapScale.StarSystem, map.Dimensions, _objects, map.Fog);
        _readOnlyColonizedPlanets = new ReadOnlyDictionary<HexCoord, ColonizedBody>(_colonizedPlanets);
        HasSpaceport = hasSpaceport;
        TurnNumber = 1;
    }

    /// <summary>Gets the underlying deterministic <see cref="StarSystemMap"/>.</summary>
    public StarSystemMap Map { get; }

    /// <summary>Gets the planetary map dimensions used when landing colony ships on bodies in this system.</summary>
    public HexMapDimensions PlanetDimensions { get; }

    /// <summary>Gets the Fog-of-War visibility grid for this star system.</summary>
    public FogGrid Fog => Map.Fog;

    /// <summary>Gets the tile-owned border layer at <see cref="MapScale.StarSystem"/>.</summary>
    public BorderGrid BorderGrid { get; }

    /// <summary>Gets the stockpile receiving spaceborne resource yields on <see cref="EndTurn"/>.</summary>
    public ResourceStockpile Stockpile { get; }

    /// <summary>Gets or sets whether an operational Spaceport exists to launch spacecraft and harvest space deposits.</summary>
    public bool HasSpaceport { get; set; }

    /// <summary>Gets the current 1-based turn counter.</summary>
    public int TurnNumber { get; private set; }

    /// <summary>Gets all active player spacecraft currently operating in this star system.</summary>
    public IReadOnlyList<SpaceUnitState> Units => _roster.Units;

    /// <summary>Gets all lazily colonized planets and moons keyed by canonical star-system coordinate.</summary>
    public IReadOnlyDictionary<HexCoord, ColonizedBody> ColonizedPlanets => _readOnlyColonizedPlanets;

    /// <summary>
    /// Launches a <see cref="SpaceUnitKind.SpaceProbe"/> into Earth's orbital hex if <see cref="HasSpaceport"/>
    /// is <see langword="true"/> and <paramref name="stockpile"/> covers <see cref="SpaceUnitCostsAndSpecs.SpaceProbeLaunchCost"/>.
    /// </summary>
    public SpaceUnitState? LaunchSpaceProbe(ResourceStockpile stockpile, bool autoExplore = false) =>
        TryLaunchUnit(SpaceUnitKind.SpaceProbe, stockpile, autoExplore);

    /// <summary>
    /// Launches a <see cref="SpaceUnitKind.ColonyShip"/> into Earth's orbital hex if <see cref="HasSpaceport"/>
    /// is <see langword="true"/> and <paramref name="stockpile"/> covers <see cref="SpaceUnitCostsAndSpecs.ColonyShipLaunchCost"/>.
    /// </summary>
    public SpaceUnitState? LaunchColonyShip(ResourceStockpile stockpile) =>
        TryLaunchUnit(SpaceUnitKind.ColonyShip, stockpile, autoExplore: false);

    /// <summary>
    /// Launches a <see cref="SpaceUnitKind.Freighter"/> into Earth's orbital hex if <see cref="HasSpaceport"/>
    /// is <see langword="true"/> and <paramref name="stockpile"/> covers <see cref="SpaceUnitCostsAndSpecs.FreighterLaunchCost"/>.
    /// </summary>
    public SpaceUnitState? LaunchFreighter(ResourceStockpile stockpile) =>
        TryLaunchUnit(SpaceUnitKind.Freighter, stockpile, autoExplore: false);

    /// <summary>
    /// Attempts to retrieve an active spacecraft by <paramref name="unitId"/>.
    /// </summary>
    public bool TryGetUnit(int unitId, out SpaceUnitState? unit) =>
        _roster.TryGetUnit(unitId, out unit);

    /// <summary>
    /// Toggles automatic frontier exploration for spacecraft <paramref name="unitId"/>.
    /// </summary>
    public bool TrySetAutoExplore(int unitId, bool enabled) =>
        _roster.TrySetAutoExplore(unitId, enabled);

    /// <summary>
    /// Returns all adjacent passable coordinates for spacecraft <paramref name="unitId"/>.
    /// </summary>
    public IReadOnlyList<HexCoord> GetValidMoveTargets(int unitId) =>
        _roster.GetValidMoveTargets(unitId);

    /// <summary>
    /// Computes the Fog-safe shortest path for spacecraft <paramref name="unitId"/> to <paramref name="targetCoord"/>.
    /// </summary>
    public HexPathResult FindPathTo(int unitId, HexCoord targetCoord) =>
        _roster.FindPathTo(unitId, targetCoord);

    /// <summary>
    /// Moves spacecraft <paramref name="unitId"/> along the shortest Fog-safe hex path to <paramref name="targetCoord"/>,
    /// deducting 1 MP per step and revealing Fog around every stepped tile.
    /// </summary>
    public bool TryMoveUnit(int unitId, HexCoord targetCoord)
    {
        if (!_roster.TryMoveUnit(unitId, targetCoord))
        {
            return false;
        }

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Moves spacecraft <paramref name="unitId"/> step-by-step along <paramref name="steps"/>,
    /// revealing Fog around every traversed tile.
    /// </summary>
    public bool TryMoveUnitAlongPath(int unitId, IReadOnlyList<HexCoord> steps)
    {
        if (!_roster.TryMoveUnitAlongPath(unitId, steps))
        {
            return false;
        }

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Returns whether <paramref name="unitId"/> is a <see cref="SpaceUnitKind.ColonyShip"/> standing on a
    /// revealed, not-yet-colonized planet or moon (excluding <see cref="SpaceObjectKind.Earth"/>).
    /// </summary>
    public bool CanLandColonyShip(int unitId) =>
        TryResolveColonizableTarget(unitId, out _, out _);

    /// <summary>
    /// Lands <see cref="SpaceUnitKind.ColonyShip"/> <paramref name="unitId"/> on its current revealed
    /// colonizable planet or moon, consuming the ship and lazily materializing its deterministic
    /// <see cref="PlanetMap"/> and <see cref="PlanetTurnSession"/> into <see cref="ColonizedPlanets"/>.
    /// </summary>
    public bool TryLandColonyShip(int unitId) =>
        TryLandColonyShip(unitId, out _);

    /// <summary>
    /// Lands <see cref="SpaceUnitKind.ColonyShip"/> <paramref name="unitId"/> and outputs the materialized <see cref="ColonizedBody"/>.
    /// </summary>
    public bool TryLandColonyShip(int unitId, out ColonizedBody? colonized)
    {
        if (!TryResolveColonizableTarget(unitId, out HexCoord targetCoord, out PlanetDescriptor? descriptor) ||
            descriptor is null)
        {
            colonized = null;
            return false;
        }

        if (!_roster.TryRemoveUnit(unitId, out _))
        {
            colonized = null;
            return false;
        }

        if (_planetSurfaces.TryGetValue(targetCoord, out ColonizedBody? existingSurface))
        {
            colonized = existingSurface;
        }
        else
        {
            colonized = CreatePlanetSurface(descriptor);
            _planetSurfaces[targetCoord] = colonized;
        }

        _colonizedPlanets[targetCoord] = colonized;
        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Retrieves or lazily materializes the playable <see cref="ColonizedBody"/> surface theater
    /// (including <see cref="PlanetMap"/> and <see cref="PlanetTurnSession"/> with a starting Settler)
    /// for any revealed planet or moon at <paramref name="coord"/>.
    /// </summary>
    public bool TryGetOrCreatePlanetSurface(HexCoord coord, out ColonizedBody? surface)
    {
        if (!Map.Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonical))
        {
            surface = null;
            return false;
        }

        if (_colonizedPlanets.TryGetValue(canonical, out surface) ||
            _planetSurfaces.TryGetValue(canonical, out surface))
        {
            return true;
        }

        if (Fog.GetVisibility(canonical) == VisibilityState.Unexplored ||
            (Map.MarsCoord.HasValue && Map.GetObject(canonical) == SpaceObjectKind.Earth))
        {
            surface = null;
            return false;
        }

        if (!TryResolveBodyDescriptor(canonical, out PlanetDescriptor? descriptor) || descriptor is null)
        {
            surface = null;
            return false;
        }

        surface = CreatePlanetSurface(descriptor);
        _planetSurfaces[canonical] = surface;
        return true;
    }

    internal IEnumerable<ColonizedBody> ExtraPlanetSurfaces
    {
        get
        {
            foreach ((HexCoord coord, ColonizedBody body) in _planetSurfaces)
            {
                if (!_colonizedPlanets.ContainsKey(coord))
                {
                    yield return body;
                }
            }
        }
    }

    /// <summary>
    /// Looks up a colonized body by its canonical star-system <paramref name="coord"/>.
    /// </summary>
    public bool TryGetColonizedPlanet(HexCoord coord, out ColonizedBody? colonized)
    {
        if (!Map.Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonical))
        {
            colonized = null;
            return false;
        }

        return _colonizedPlanets.TryGetValue(canonical, out colonized);
    }

    /// <summary>
    /// Looks up a colonized body by its deterministic <see cref="PlanetDescriptor.PlanetSeed"/>.
    /// </summary>
    public bool TryGetColonizedPlanetBySeed(WorldSeed planetSeed, out ColonizedBody? colonized)
    {
        foreach (ColonizedBody entry in _colonizedPlanets.Values)
        {
            if (entry.Descriptor.PlanetSeed == planetSeed)
            {
                colonized = entry;
                return true;
            }
        }

        colonized = null;
        return false;
    }

    /// <summary>
    /// Finds the coordinate of a <see cref="SpaceObjectKind.JumpGate"/> in this star system, if present.
    /// </summary>
    public HexCoord? FindJumpGateCoord()
    {
        for (int row = 0; row < Map.Dimensions.Height; row++)
        {
            for (int col = 0; col < Map.Dimensions.Width; col++)
            {
                if (Map.GetObject(col, row) == SpaceObjectKind.JumpGate)
                {
                    return HexCoord.FromOffset(col, row);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Calculates the per-turn space <see cref="ResourceYield"/> from all revealed deposits in this star system
    /// when <see cref="HasSpaceport"/> is <see langword="true"/>.
    /// </summary>
    public ResourceYield CalculateSpaceDepositYield()
    {
        if (!HasSpaceport)
        {
            return ResourceYield.Zero;
        }

        ResourceYield total = ResourceYield.Zero;
        for (int row = 0; row < Map.Dimensions.Height; row++)
        {
            for (int col = 0; col < Map.Dimensions.Width; col++)
            {
                if (Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                if (Map.GetResourceDeposit(col, row) is { } deposit)
                {
                    total = total.Add(deposit.ToYield());
                }
            }
        }

        return total;
    }

    /// <summary>
    /// Advances the star system turn: restores spacecraft movement points, steps <see cref="SpaceUnitState.AutoExplore"/>
    /// probes deterministically toward the nearest Fog frontier, collects revealed space resource deposits
    /// when <see cref="HasSpaceport"/> is <see langword="true"/>, and refreshes active vision.
    /// </summary>
    public void EndTurn()
    {
        TurnNumber = checked(TurnNumber + 1);
        _roster.RestoreAllMovementPoints();
        _roster.StepAutoExploreUnits();
        Stockpile.AddYields(CalculateSpaceDepositYield());
        RefreshActiveVision();
    }

    internal bool TryMarkPlanetColonized(HexCoord coord)
    {
        if (!TryGetOrCreatePlanetSurface(coord, out ColonizedBody? surface) || surface is null)
        {
            return false;
        }

        _colonizedPlanets[surface.Descriptor.SystemCoord] = surface;
        RefreshActiveVision();
        return true;
    }

    internal void RestoreTurnNumber(int turnNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);
        TurnNumber = turnNumber;
    }

    internal bool TryRemoveUnit(int unitId, out SpaceUnitState? removed) =>
        _roster.TryRemoveUnit(unitId, out removed);

    internal SpaceUnitState ReceiveTransferredUnit(SpaceUnitState sourceUnit, HexCoord arrivalCoord)
    {
        ArgumentNullException.ThrowIfNull(sourceUnit);
        int mp = Math.Max(0, Math.Min(sourceUnit.MovementPoints, sourceUnit.MaxMovementPoints));
        SpaceUnitState spawned = _roster.Spawn(
            sourceUnit.Kind,
            arrivalCoord,
            autoExplore: sourceUnit.AutoExplore,
            ownerCivId: sourceUnit.OwnerCivId,
            movementPoints: mp,
            maxMovementPoints: sourceUnit.MaxMovementPoints,
            visionRadius: sourceUnit.VisionRadius,
            revealFog: true);
        RefreshActiveVision();
        return spawned;
    }

    private SpaceUnitState? TryLaunchUnit(SpaceUnitKind kind, ResourceStockpile stockpile, bool autoExplore)
    {
        ArgumentNullException.ThrowIfNull(stockpile);

        if (!HasSpaceport)
        {
            return null;
        }

        ResourceYield cost = kind.GetLaunchCost();
        if (!SpaceUnitCostsAndSpecs.TrySpendCost(stockpile, cost))
        {
            return null;
        }

        SpaceUnitState spawned = _roster.Spawn(kind, Map.EarthCoord, autoExplore);
        RefreshActiveVision();
        return spawned;
    }

    private bool TryResolveColonizableTarget(
        int unitId,
        out HexCoord canonicalCoord,
        out PlanetDescriptor? descriptor)
    {
        canonicalCoord = default;
        descriptor = null;

        if (!_roster.TryGetUnit(unitId, out SpaceUnitState? unit) ||
            unit is null ||
            unit.Kind != SpaceUnitKind.ColonyShip)
        {
            return false;
        }

        if (!Map.Dimensions.TryResolveAxialIndex(unit.Position, out _, out canonicalCoord))
        {
            return false;
        }

        if (Fog.GetVisibility(canonicalCoord) == VisibilityState.Unexplored)
        {
            return false;
        }

        if (_colonizedPlanets.ContainsKey(canonicalCoord))
        {
            return false;
        }

        if (Map.GetObject(canonicalCoord) == SpaceObjectKind.Earth)
        {
            return false;
        }

        return TryResolveBodyDescriptor(canonicalCoord, out descriptor);
    }

    private bool TryResolveBodyDescriptor(HexCoord canonicalCoord, out PlanetDescriptor? descriptor)
    {
        SpaceObjectKind occupant = Map.GetObject(canonicalCoord);
        if (occupant is SpaceObjectKind.Planet or SpaceObjectKind.Earth)
        {
            descriptor = Map.FindPlanetAt(canonicalCoord);
            return descriptor is not null;
        }

        if (occupant == SpaceObjectKind.Moon)
        {
            descriptor = new PlanetDescriptor(
                Id: Map.Planets.Count,
                Name: "Luna",
                Kind: PlanetKind.AridMars,
                SystemCoord: canonicalCoord,
                PlanetSeed: Map.Seed.Derive(0x4D4F_4F4E_4C55_4E41UL));
            return true;
        }

        descriptor = null;
        return false;
    }

    private ColonizedBody CreatePlanetSurface(PlanetDescriptor descriptor)
    {
        PlanetBodyKind bodyKind = Map.GetObject(descriptor.SystemCoord) == SpaceObjectKind.Moon
            ? PlanetBodyKind.Moon
            : UniverseBuilder.MapBodyKind(descriptor, isHomeworld: false);
        PlanetMap planetMap = descriptor.GenerateMap(PlanetDimensions, includeSampleBorder: false, bodyKind: bodyKind, generationVersion: _generationVersion);
        var starterStockpile = new ResourceStockpile(food: 12, materials: 10, energy: 6, credits: 16);
        var planetSession = new PlanetTurnSession(
            PlanetDimensions,
            planetMap.ToTerrainArray(),
            planetMap.Borders,
            planetMap.StartingSettlerCoord,
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: planetMap.ToResourceDepositArray(),
            initialStockpile: starterStockpile,
            progressionGraph: null,
            worldSeed: descriptor.PlanetSeed,
            bodyKind: bodyKind,
            riverTiles: planetMap.ToRiverArray(),
            generationVersion: _generationVersion);
        planetSession.EnableWeather(descriptor.PlanetSeed);
        return new ColonizedBody(descriptor, planetMap, planetSession);
    }

    private void RefreshActiveVision()
    {
        Fog.DimVisibleToExplored();
        foreach (HexCoord sunCoord in Map.SunCoords)
        {
            Fog.RevealRadius(sunCoord, 0);
        }

        Fog.RevealRadius(Map.EarthCoord, 0);
        Fog.RevealRadius(Map.MoonCoord, 0);
        if (Map.MarsCoord.HasValue)
        {
            Fog.RevealRadius(Map.MarsCoord.Value, 0);
        }

        foreach (HexCoord colonyCoord in _colonizedPlanets.Keys)
        {
            Fog.RevealRadius(colonyCoord, 1);
        }

        _roster.RevealActiveUnitVision();
    }
}
