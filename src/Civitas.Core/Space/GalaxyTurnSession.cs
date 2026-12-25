using System.Collections.ObjectModel;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Space;

/// <summary>
/// Playable Galactic Sector turn simulation wrapping <see cref="GalaxyMap"/>,
/// initial Fog revealing the Home Star System plus immediate neighbor halo,
/// interstellar <see cref="SpaceUnitState"/> movement, deterministic auto-exploration,
/// and lazy deterministic materialization of visited <see cref="StarSystemTurnSession"/> instances.
/// </summary>
[CLSCompliant(false)]
public sealed class GalaxyTurnSession
{
    /// <summary>
    /// Default dimensions used when lazily materializing a visited outer star system.
    /// </summary>
    public static HexMapDimensions DefaultStarSystemDimensions { get; } = new(15, 11, wrapsEastWest: false);

    private readonly SpaceObjectKind[] _objects;
    private readonly SpaceUnitRoster _roster;
    private readonly Dictionary<HexCoord, StarSystemTurnSession> _visitedStarSystems = [];
    private readonly ReadOnlyDictionary<HexCoord, StarSystemTurnSession> _readOnlyVisitedStarSystems;

    /// <summary>
    /// Initializes a new <see cref="GalaxyTurnSession"/> from <paramref name="map"/>,
    /// revealing <see cref="GalaxyMap.HomeSystemCoord"/> and its immediate neighbor halo.
    /// </summary>
    public GalaxyTurnSession(
        GalaxyMap map,
        HexMapDimensions? starSystemDimensions = null,
        HexMapDimensions? planetDimensions = null,
        ResourceStockpile? stockpile = null,
        StarSystemTurnSession? homeStarSystem = null,
        IGameContentCatalog? contentCatalog = null,
        HexMapDimensions? outerPlanetDimensions = null)
    {
        ArgumentNullException.ThrowIfNull(map);

        ContentCatalog = contentCatalog ?? GameContentCatalog.Default;
        Map = map;
        StarSystemDimensions = starSystemDimensions ?? DefaultStarSystemDimensions;
        PlanetDimensions = planetDimensions ?? StarSystemTurnSession.DefaultPlanetDimensions;
        OuterPlanetDimensions = outerPlanetDimensions ?? PlanetDimensions;
        Stockpile = stockpile ?? new ResourceStockpile();
        BorderGrid = new BorderGrid(map.Dimensions);
        _objects = map.ToObjectArray();
        _roster = new SpaceUnitRoster(MapScale.Galaxy, map.Dimensions, _objects, map.Fog);
        _readOnlyVisitedStarSystems = new ReadOnlyDictionary<HexCoord, StarSystemTurnSession>(_visitedStarSystems);
        TurnNumber = 1;

        if (homeStarSystem is not null)
        {
            _visitedStarSystems[map.HomeSystemCoord] = homeStarSystem;
        }

        // Initial Galaxy Fog reveals Home Star System + immediate neighbor halo (radius 1).
        Map.Fog.RevealRadius(map.HomeSystemCoord, 1);
    }

    /// <summary>Gets the active data-driven game content catalog propagated to visited star systems.</summary>
    public IGameContentCatalog ContentCatalog { get; }

    /// <summary>Gets the underlying deterministic <see cref="GalaxyMap"/>.</summary>
    public GalaxyMap Map { get; }

    /// <summary>Gets the dimensions used when lazily generating visited star systems.</summary>
    public HexMapDimensions StarSystemDimensions { get; }

    /// <summary>Gets the dimensions used when colonizing planets inside the home star system.</summary>
    public HexMapDimensions PlanetDimensions { get; }

    /// <summary>Gets the dimensions used when materializing planets inside outer star systems.</summary>
    public HexMapDimensions OuterPlanetDimensions { get; }

    /// <summary>Gets the Fog-of-War visibility grid for this galactic sector.</summary>
    public FogGrid Fog => Map.Fog;

    /// <summary>Gets the tile-owned border layer at <see cref="MapScale.Galaxy"/>.</summary>
    public BorderGrid BorderGrid { get; }

    /// <summary>Gets the shared resource stockpile passed to lazily materialized star systems.</summary>
    public ResourceStockpile Stockpile { get; }

    /// <summary>Gets the current 1-based turn counter.</summary>
    public int TurnNumber { get; private set; }

    /// <summary>Gets all active player spacecraft operating in the galactic sector.</summary>
    public IReadOnlyList<SpaceUnitState> Units => _roster.Units;

    /// <summary>Gets all visited or registered star systems keyed by galactic coordinate.</summary>
    public IReadOnlyDictionary<HexCoord, StarSystemTurnSession> VisitedStarSystems => _readOnlyVisitedStarSystems;

    /// <summary>
    /// Enters a <see cref="SpaceUnitState"/> (e.g., <see cref="SpaceUnitKind.SpaceProbe"/> or
    /// <see cref="SpaceUnitKind.ColonyShip"/>) into the Galaxy via a revealed Jump Gate at
    /// <paramref name="entryCoord"/> (defaulting to <see cref="GalaxyMap.HomeSystemCoord"/>).
    /// </summary>
    public SpaceUnitState EnterUnitFromJumpGate(
        SpaceUnitState sourceUnit,
        HexCoord? entryCoord = null)
    {
        ArgumentNullException.ThrowIfNull(sourceUnit);
        if (sourceUnit.IsDeployed)
        {
            throw new ArgumentException("Deployed stationary units cannot transit jump gates.", nameof(sourceUnit));
        }
        HexCoord spawn = entryCoord ?? Map.HomeSystemCoord;
        bool hasGalaxyOverride = GameContentCatalog.TryResolveSpaceUnit(
            ContentCatalog,
            sourceUnit.Kind,
            out UnitDefinition? galaxyDef,
            sourceUnit.OwnerCivId,
            targetLayer: MapScale.Galaxy);
        int maxMp = hasGalaxyOverride ? galaxyDef!.MovementPoints : sourceUnit.MaxMovementPoints;
        int mp = GameContentCatalog.ScaleTransferMovementPoints(sourceUnit.MovementPoints, sourceUnit.MaxMovementPoints, maxMp);
        int visionRadius = hasGalaxyOverride ? galaxyDef!.SightRange : sourceUnit.VisionRadius;
        SpaceUnitState entered = _roster.Spawn(
            sourceUnit.Kind,
            spawn,
            autoExplore: sourceUnit.AutoExplore,
            ownerCivId: sourceUnit.OwnerCivId,
            movementPoints: mp,
            maxMovementPoints: maxMp,
            visionRadius: visionRadius,
            revealFog: true);

        OnStepEntered(entered.Position);
        RefreshActiveVision();
        return entered;
    }

    /// <summary>
    /// Attempts to retrieve an active galactic spacecraft by <paramref name="unitId"/>.
    /// </summary>
    public bool TryGetUnit(int unitId, out SpaceUnitState? unit) =>
        _roster.TryGetUnit(unitId, out unit);

    /// <summary>
    /// Toggles automatic frontier exploration for galactic spacecraft <paramref name="unitId"/>.
    /// </summary>
    public bool TrySetAutoExplore(int unitId, bool enabled) =>
        _roster.TrySetAutoExplore(unitId, enabled);

    /// <summary>
    /// Returns whether <paramref name="unitId"/> is an undeployed <see cref="SpaceUnitKind.SensorBuoy"/>.
    /// </summary>
    public bool CanDeploySensorBuoy(int unitId) =>
        _roster.CanDeploySensorBuoy(unitId);

    /// <summary>
    /// Deploys <see cref="SpaceUnitKind.SensorBuoy"/> <paramref name="unitId"/> as a stationary deep-space sensor beacon.
    /// </summary>
    public bool TryDeploySensorBuoy(int unitId)
    {
        if (!_roster.TryDeploySensorBuoy(unitId))
        {
            return false;
        }

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Atomically removes any existing spacecraft at <paramref name="coord"/> and places a newly spawned
    /// unit of <paramref name="kind"/> at <paramref name="coord"/> from the runtime toolbox.
    /// </summary>
    public bool TryPlaceOrReplaceToolboxUnit(SpaceUnitKind kind, HexCoord coord, out SpaceUnitState? placedUnit)
    {
        bool hasUnitDef = GameContentCatalog.TryResolveSpaceUnit(ContentCatalog, kind, out UnitDefinition? unitDef, targetLayer: MapScale.Galaxy);
        if (!_roster.TryPlaceOrReplaceUnit(
                kind,
                coord,
                out placedUnit,
                maxMovementPoints: hasUnitDef ? unitDef!.MovementPoints : null,
                visionRadius: hasUnitDef ? unitDef!.SightRange : null))
        {
            return false;
        }

        OnStepEntered(placedUnit!.Position);
        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Restores saved spacecraft onto this galaxy session and refreshes active vision.
    /// </summary>
    public void RestoreUnits(IEnumerable<SpaceUnitState> units)
    {
        _roster.RestoreUnits(units);
        RefreshActiveVision();
    }

    /// <summary>
    /// Returns all adjacent passable coordinates for galactic spacecraft <paramref name="unitId"/>.
    /// </summary>
    public IReadOnlyList<HexCoord> GetValidMoveTargets(int unitId) =>
        _roster.GetValidMoveTargets(unitId);

    /// <summary>
    /// Computes the Fog-safe shortest path for galactic spacecraft <paramref name="unitId"/> to <paramref name="targetCoord"/>.
    /// </summary>
    public HexPathResult FindPathTo(int unitId, HexCoord targetCoord) =>
        _roster.FindPathTo(unitId, targetCoord);

    /// <summary>
    /// Moves galactic spacecraft <paramref name="unitId"/> along the shortest Fog-safe path to <paramref name="targetCoord"/>,
    /// revealing neighbor star systems and lazily materializing any visited star system.
    /// </summary>
    public bool TryMoveUnit(int unitId, HexCoord targetCoord)
    {
        if (!_roster.TryMoveUnit(unitId, targetCoord, OnStepEntered))
        {
            return false;
        }

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Moves galactic spacecraft <paramref name="unitId"/> step-by-step along <paramref name="steps"/>,
    /// revealing Fog and lazily materializing any visited star system.
    /// </summary>
    public bool TryMoveUnitAlongPath(int unitId, IReadOnlyList<HexCoord> steps)
    {
        if (!_roster.TryMoveUnitAlongPath(unitId, steps, OnStepEntered))
        {
            return false;
        }

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Lazily materializes (or retrieves if already visited) the deterministic <see cref="StarSystemTurnSession"/>
    /// at revealed <paramref name="systemCoord"/> when it holds a <see cref="SpaceObjectKind.StarSystem"/>.
    /// </summary>
    public bool TryGetOrMaterializeStarSystem(HexCoord systemCoord, out StarSystemTurnSession? systemSession) =>
        TryGetOrMaterializeStarSystem(systemCoord, out systemSession, allowUnexplored: false);

    /// <summary>
    /// Lazily materializes (or retrieves if already visited) the deterministic <see cref="StarSystemTurnSession"/>
    /// at <paramref name="systemCoord"/>, optionally bypassing Fog-of-War checks when
    /// <paramref name="allowUnexplored"/> is <see langword="true"/>.
    /// </summary>
    public bool TryGetOrMaterializeStarSystem(
        HexCoord systemCoord,
        out StarSystemTurnSession? systemSession,
        bool allowUnexplored)
    {
        if (!Map.TryResolveStarSystemAnchor(systemCoord, out HexCoord canonical))
        {
            systemSession = null;
            return false;
        }

        if (_visitedStarSystems.TryGetValue(canonical, out systemSession))
        {
            return true;
        }

        if (!allowUnexplored && !IsAnyFootprintTileRevealed(canonical))
        {
            systemSession = null;
            return false;
        }

        systemSession = CreateStarSystemSession(canonical);
        CommitStarSystemSession(canonical, systemSession);
        return true;
    }

    internal bool TryPeekOrCreateStarSystem(
        HexCoord systemCoord,
        out StarSystemTurnSession? systemSession,
        out HexCoord canonical,
        out bool alreadyVisited)
    {
        if (!Map.TryResolveStarSystemAnchor(systemCoord, out canonical))
        {
            systemSession = null;
            alreadyVisited = false;
            return false;
        }

        if (_visitedStarSystems.TryGetValue(canonical, out systemSession))
        {
            alreadyVisited = true;
            return true;
        }

        alreadyVisited = false;
        systemSession = CreateStarSystemSession(canonical);
        return true;
    }

    internal void CommitStarSystemSession(HexCoord canonical, StarSystemTurnSession systemSession)
    {
        if (_visitedStarSystems.ContainsKey(canonical))
        {
            return;
        }

        _visitedStarSystems[canonical] = systemSession;
        foreach (HexCoord tile in Map.GetStarSystemFootprint(canonical))
        {
            Fog.RevealRadius(tile, 0);
        }
    }

    private StarSystemTurnSession CreateStarSystemSession(HexCoord canonical)
    {
        bool isMultiTile = Map.IsMultiTileStarSystem(canonical);
        WorldSeed systemSeed = Map.DeriveSystemSeed(canonical);
        HexCoord[] sunCoords = UniverseBuilder.BuildOuterSunCoords(systemSeed, StarSystemDimensions, isMultiTile);
        int minOrbitDistance = isMultiTile ? 4 : 2;
        StarSystemMap generatedMap = StarSystemGenerator.GenerateOuterSystem(StarSystemDimensions, systemSeed, sunCoords, ContentCatalog, minOrbitDistance);
        HexMapDimensions systemPlanetDimensions = canonical == Map.HomeSystemCoord
            ? PlanetDimensions
            : OuterPlanetDimensions;
        return new StarSystemTurnSession(generatedMap, systemPlanetDimensions, Stockpile, contentCatalog: ContentCatalog);
    }

    /// <summary>
    /// Advances the galactic turn: restores unit movement points, steps <see cref="SpaceUnitState.AutoExplore"/>
    /// probes deterministically toward the nearest Fog frontier, lazily materializing any visited star systems,
    /// and refreshes active vision.
    /// </summary>
    public void EndTurn()
    {
        TurnNumber = checked(TurnNumber + 1);
        _roster.RestoreAllMovementPoints();
        _roster.StepAutoExploreUnits(OnStepEntered);
        RefreshActiveVision();
    }

    internal void RestoreTurnNumber(int turnNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);
        TurnNumber = turnNumber;
    }

    internal bool TryRemoveUnit(int unitId, out SpaceUnitState? removed) =>
        _roster.TryRemoveUnit(unitId, out removed);

    private void OnStepEntered(HexCoord stepCoord)
    {
        if (Map.GetObject(stepCoord) == SpaceObjectKind.StarSystem)
        {
            _ = TryGetOrMaterializeStarSystem(stepCoord, out _);
        }
    }

    private bool IsAnyFootprintTileRevealed(HexCoord anchor)
    {
        foreach (HexCoord tile in Map.GetStarSystemFootprint(anchor))
        {
            if (Fog.GetVisibility(tile) != VisibilityState.Unexplored)
            {
                return true;
            }
        }

        return false;
    }

    private void RefreshActiveVision()
    {
        Fog.DimVisibleToExplored();
        Fog.RevealRadius(Map.HomeSystemCoord, 1);

        foreach (HexCoord systemCoord in _visitedStarSystems.Keys)
        {
            foreach (HexCoord tile in Map.GetStarSystemFootprint(systemCoord))
            {
                Fog.RevealRadius(tile, 0);
            }
        }

        _roster.RevealActiveUnitVision();
    }
}
