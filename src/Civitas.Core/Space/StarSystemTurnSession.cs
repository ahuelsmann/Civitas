using System.Collections.ObjectModel;
using Civitas.Core.Catalogs;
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
public sealed partial class StarSystemTurnSession
{
    /// <summary>
    /// Default planetary dimensions used when lazily materializing a colonized planet or moon.
    /// </summary>
    public static HexMapDimensions DefaultPlanetDimensions { get; } = new(22, 14, wrapsEastWest: true);

    /// <summary>
    /// Expanded deterministic planetary dimensions used for non-Sol outer star system demo worlds.
    /// </summary>
    public static HexMapDimensions DefaultDemoPlanetDimensions { get; } = new(64, 48, wrapsEastWest: true);

    private readonly SpaceObjectKind[] _objects;
    private readonly SpaceUnitRoster _roster;
    private readonly Dictionary<HexCoord, ColonizedBody> _colonizedPlanets = [];
    private readonly Dictionary<HexCoord, ColonizedBody> _planetSurfaces = [];
    private readonly ReadOnlyDictionary<HexCoord, ColonizedBody> _readOnlyColonizedPlanets;
    private bool _hasManualSpaceport;
    private bool _hasPlanetDerivedSpaceport;

    /// <summary>
    /// Initializes a new <see cref="StarSystemTurnSession"/> from <paramref name="map"/>.
    /// </summary>
    public StarSystemTurnSession(
        StarSystemMap map,
        HexMapDimensions? planetDimensions = null,
        ResourceStockpile? stockpile = null,
        bool hasSpaceport = false,
        IGameContentCatalog? contentCatalog = null)
    {
        ArgumentNullException.ThrowIfNull(map);

        ContentCatalog = contentCatalog ?? GameContentCatalog.Default;
        Map = map;
        PlanetDimensions = planetDimensions ?? DefaultPlanetDimensions;
        Stockpile = stockpile ?? new ResourceStockpile();
        BorderGrid = new BorderGrid(map.Dimensions);
        _objects = map.ToObjectArray();
        _roster = new SpaceUnitRoster(MapScale.StarSystem, map.Dimensions, _objects, map.Fog);
        _readOnlyColonizedPlanets = new ReadOnlyDictionary<HexCoord, ColonizedBody>(_colonizedPlanets);
        HasSpaceport = hasSpaceport;
        TurnNumber = 1;
    }

    /// <summary>Gets the active data-driven game content catalog propagated to colonized planetary surfaces.</summary>
    public IGameContentCatalog ContentCatalog { get; }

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
    public bool HasSpaceport
    {
        get => _hasManualSpaceport || _hasPlanetDerivedSpaceport;
        set => _hasManualSpaceport = value;
    }

    internal void SetPlanetDerivedSpaceport(bool active) => _hasPlanetDerivedSpaceport = active;

    /// <summary>Gets the current 1-based turn counter.</summary>
    public int TurnNumber { get; private set; }

    /// <summary>Gets all active player spacecraft currently operating in this star system.</summary>
    public IReadOnlyList<SpaceUnitState> Units => _roster.Units;

    /// <summary>Gets all lazily colonized planets and moons keyed by canonical star-system coordinate.</summary>
    public IReadOnlyDictionary<HexCoord, ColonizedBody> ColonizedPlanets => _readOnlyColonizedPlanets;

    /// <summary>Enumerates all materialized planetary surfaces (colonized or inspected) in this star system.</summary>
    public IEnumerable<ColonizedBody> EnumerateMaterializedPlanetSurfaces() => _planetSurfaces.Values;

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
    /// Launches a <see cref="SpaceUnitKind.SensorBuoy"/> into Earth's orbital hex if <see cref="HasSpaceport"/>
    /// is <see langword="true"/> and <paramref name="stockpile"/> covers <see cref="SpaceUnitCostsAndSpecs.SensorBuoyLaunchCost"/>.
    /// </summary>
    public SpaceUnitState? LaunchSensorBuoy(ResourceStockpile stockpile) =>
        TryLaunchUnit(SpaceUnitKind.SensorBuoy, stockpile, autoExplore: false);

    /// <summary>
    /// Launches a <see cref="SpaceUnitKind.MiningVessel"/> into Earth's orbital hex if <see cref="HasSpaceport"/>
    /// is <see langword="true"/> and <paramref name="stockpile"/> covers <see cref="SpaceUnitCostsAndSpecs.MiningVesselLaunchCost"/>.
    /// </summary>
    public SpaceUnitState? LaunchMiningVessel(ResourceStockpile stockpile) =>
        TryLaunchUnit(SpaceUnitKind.MiningVessel, stockpile, autoExplore: false);

    /// <summary>
    /// Returns whether <paramref name="unitId"/> is an undeployed <see cref="SpaceUnitKind.SensorBuoy"/>.
    /// </summary>
    public bool CanDeploySensorBuoy(int unitId) =>
        _roster.CanDeploySensorBuoy(unitId);

    /// <summary>
    /// Deploys <see cref="SpaceUnitKind.SensorBuoy"/> <paramref name="unitId"/> into a stationary orbital sensor beacon
    /// with expanded Fog-of-War radius (<c>max(VisionRadius + 2, 6)</c>).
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
        bool hasUnitDef = GameContentCatalog.TryResolveSpaceUnit(ContentCatalog, kind, out UnitDefinition? unitDef);
        if (!_roster.TryPlaceOrReplaceUnit(
                kind,
                coord,
                out placedUnit,
                maxMovementPoints: hasUnitDef ? unitDef!.MovementPoints : null,
                visionRadius: hasUnitDef ? unitDef!.SightRange : null))
        {
            return false;
        }

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Restores saved spacecraft onto this star system session and refreshes active vision.
    /// </summary>
    public void RestoreUnits(IEnumerable<SpaceUnitState> units)
    {
        _roster.RestoreUnits(units);
        RefreshActiveVision();
    }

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

        if (_planetSurfaces.TryGetValue(targetCoord, out ColonizedBody? existingSurface))
        {
            colonized = existingSurface;
        }
        else
        {
            colonized = CreatePlanetSurface(descriptor);
            _planetSurfaces[targetCoord] = colonized;
        }

        if (!_roster.TryRemoveUnit(unitId, out _))
        {
            colonized = null;
            return false;
        }

        _colonizedPlanets[targetCoord] = colonized;
        RefreshActiveVision();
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
    /// Calculates active extraction yields contributed by stationed <see cref="SpaceUnitKind.MiningVessel"/> units
    /// over asteroid belts and space resource deposits.
    /// </summary>
    public ResourceYield CalculateMiningVesselYield()
    {
        ResourceYield total = ResourceYield.Zero;
        foreach (SpaceUnitState unit in _roster.Units)
        {
            if (unit.Kind != SpaceUnitKind.MiningVessel)
            {
                continue;
            }

            SpaceObjectKind obj = Map.GetObject(unit.Position);
            if (obj == SpaceObjectKind.AsteroidBelt)
            {
                total = total.AddSaturating(new ResourceYield(materials: 1, spaceMetals: 2, exotics: 1));
            }
            else if (Map.GetResourceDeposit(unit.Position) is not null)
            {
                total = total.AddSaturating(new ResourceYield(materials: 1, spaceMetals: 1));
            }
        }

        return total;
    }

    /// <summary>
    /// Calculates the per-turn space <see cref="ResourceYield"/> from all revealed deposits (when
    /// <see cref="HasSpaceport"/> is <see langword="true"/>) plus active <see cref="SpaceUnitKind.MiningVessel"/> extraction.
    /// </summary>
    public ResourceYield CalculateSpaceDepositYield()
    {
        ResourceYield total = CalculateMiningVesselYield();
        if (!HasSpaceport)
        {
            return total;
        }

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
                    total = total.AddSaturating(deposit.ToYield());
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
        Stockpile.AddYieldsSaturating(CalculateSpaceDepositYield());
        RefreshActiveVision();
    }

    /// <summary>Marks the planet or moon at <paramref name="coord"/> as colonized, materializing its surface if needed.</summary>
    public bool TryMarkPlanetColonized(HexCoord coord)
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
        if (sourceUnit.IsDeployed)
        {
            throw new ArgumentException("Deployed stationary units cannot transfer between star systems.", nameof(sourceUnit));
        }
        bool hasSystemDef = GameContentCatalog.TryResolveSpaceUnit(
            ContentCatalog,
            sourceUnit.Kind,
            out UnitDefinition? systemDef,
            sourceUnit.OwnerCivId,
            targetLayer: MapScale.StarSystem);
        int maxMp = hasSystemDef ? systemDef!.MovementPoints : sourceUnit.MaxMovementPoints;
        int mp = GameContentCatalog.ScaleTransferMovementPoints(sourceUnit.MovementPoints, sourceUnit.MaxMovementPoints, maxMp);
        int visionRadius = hasSystemDef ? systemDef!.SightRange : sourceUnit.VisionRadius;
        SpaceUnitState spawned = _roster.Spawn(
            sourceUnit.Kind,
            arrivalCoord,
            autoExplore: sourceUnit.AutoExplore,
            ownerCivId: sourceUnit.OwnerCivId,
            movementPoints: mp,
            maxMovementPoints: maxMp,
            visionRadius: visionRadius,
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

        bool hasUnitDef = GameContentCatalog.TryResolveSpaceUnit(ContentCatalog, kind, out UnitDefinition? unitDef);
        ResourceYield cost = hasUnitDef ? unitDef!.RecruitmentCost : kind.GetLaunchCost();
        if (!SpaceUnitCostsAndSpecs.TrySpendCost(stockpile, cost))
        {
            return null;
        }

        SpaceUnitState spawned = _roster.Spawn(
            kind,
            Map.EarthCoord,
            autoExplore,
            maxMovementPoints: hasUnitDef ? unitDef!.MovementPoints : null,
            visionRadius: hasUnitDef ? unitDef!.SightRange : null);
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
            PlanetDescriptor? mapMoon = Map.FindMoonAt(canonicalCoord)
                ?? (canonicalCoord == Map.MoonCoord ? Map.MoonDescriptor : null);
            string? requestedMoonArchId = mapMoon is not null ? mapMoon.ArchetypeId : "planet.lunar_moon";
            string? resolvedMoonArchId = requestedMoonArchId is not null &&
                ContentCatalog.TryGetPlanetArchetype(requestedMoonArchId, out PlanetArchetypeDefinition? moonArch) &&
                moonArch.BodyKind == PlanetBodyKind.Moon
                    ? requestedMoonArchId
                    : null;
            descriptor = new PlanetDescriptor(
                Id: mapMoon?.Id ?? Map.Planets.Count,
                Name: mapMoon?.Name ?? "Luna",
                Kind: mapMoon?.Kind ?? PlanetKind.AridMars,
                SystemCoord: canonicalCoord,
                PlanetSeed: mapMoon?.PlanetSeed ?? Map.Seed.Derive(0x4D4F_4F4E_4C55_4E41UL),
                BodyKind: PlanetBodyKind.Moon,
                ArchetypeId: resolvedMoonArchId,
                HasRings: mapMoon?.HasRings ?? false,
                ParentPlanetId: mapMoon?.ParentPlanetId,
                AllowImplicitCatalogArchetype: mapMoon?.AllowImplicitCatalogArchetype ?? true);
            return true;
        }

        descriptor = null;
        return false;
    }

    private void ResolveCatalogSurfaceMetadata(
        PlanetDescriptor descriptor,
        out PlanetBodyKind bodyKind,
        out string? resolvedArchetypeId,
        out HexMapDimensions surfaceDimensions,
        out bool preserveLegacyKindWhenImplicit)
    {
        PlanetBodyKind legacyBodyKind = Map.GetObject(descriptor.SystemCoord) == SpaceObjectKind.Moon
            ? PlanetBodyKind.Moon
            : descriptor.BodyKind ?? UniverseBuilder.MapBodyKind(descriptor, isHomeworld: false);
        bodyKind = UniverseBuilder.ResolveBodyArchetypeOrFallback(
            ContentCatalog,
            descriptor.Kind,
            legacyBodyKind,
            descriptor.ArchetypeId,
            descriptor.AllowImplicitCatalogArchetype,
            out resolvedArchetypeId);
        surfaceDimensions = GameContentCatalog.ResolveBodyPlanetDimensions(
            ContentCatalog,
            descriptor.Kind,
            bodyKind,
            resolvedArchetypeId,
            PlanetDimensions,
            descriptor.AllowImplicitCatalogArchetype);
        preserveLegacyKindWhenImplicit = string.IsNullOrWhiteSpace(descriptor.ArchetypeId);
    }

    private ColonizedBody CreatePlanetSurface(PlanetDescriptor descriptor)
    {
        ResolveCatalogSurfaceMetadata(
            descriptor,
            out PlanetBodyKind bodyKind,
            out string? resolvedArchetypeId,
            out HexMapDimensions surfaceDimensions,
            out bool preserveLegacyKindWhenImplicit);
        return CreatePlanetSurface(
            descriptor,
            bodyKind,
            resolvedArchetypeId,
            surfaceDimensions,
            preserveLegacyKindWhenImplicit,
            prebuiltMap: null);
    }

    private ColonizedBody CreatePlanetSurface(
        PlanetDescriptor descriptor,
        PlanetBodyKind bodyKind,
        string? resolvedArchetypeId,
        HexMapDimensions surfaceDimensions,
        bool preserveLegacyKindWhenImplicit,
        PlanetMap? prebuiltMap)
    {
        PlanetMap planetMap = prebuiltMap ?? PlanetMapGenerator.GenerateForDescriptor(
            surfaceDimensions,
            descriptor.Kind,
            descriptor.PlanetSeed,
            includeSampleBorder: false,
            bodyKind: bodyKind,
            useEarthTemplate: descriptor.UseEarthTemplate,
            contentCatalog: ContentCatalog,
            planetArchetypeId: resolvedArchetypeId,
            preserveLegacyKindWhenImplicit: preserveLegacyKindWhenImplicit,
            useParallel: true,
            allowImplicitCatalogArchetype: descriptor.AllowImplicitCatalogArchetype);
        var starterStockpile = new ResourceStockpile(food: 12, materials: 10, energy: 6, credits: 16);
        int startingSettlerMp = ContentCatalog.TryGetUnitVariant(Civitas.Core.Units.UnitKind.Settler, PlanetTurnSession.PlayerCivilizationId, out UnitDefinition? settlerDef)
            ? settlerDef.MovementPoints
            : SettlerUnit.DefaultMaxMovementPoints;
        var planetSession = new PlanetTurnSession(
            surfaceDimensions,
            planetMap.ToTerrainArray(),
            planetMap.Borders,
            planetMap.StartingSettlerCoord,
            startingSettlerMp,
            resourceDeposits: planetMap.ToResourceDepositArray(),
            initialStockpile: starterStockpile,
            progressionGraph: null,
            worldSeed: descriptor.PlanetSeed,
            bodyKind: bodyKind,
            riverTiles: planetMap.ToRiverArray(),
            contentCatalog: ContentCatalog,
            planetArchetypeId: planetMap.PlanetArchetypeId);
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
