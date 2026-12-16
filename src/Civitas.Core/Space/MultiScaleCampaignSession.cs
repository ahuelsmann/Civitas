using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Events;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Space;

/// <summary>
/// Summary of an available planetary surface theater within the active star system.
/// </summary>
[CLSCompliant(false)]
public sealed record AvailablePlanetSummary(
    HexCoord SystemCoord,
    PlanetDescriptor Descriptor,
    bool IsHomeworld,
    PlanetTurnSession Session);

/// <summary>
/// Unified multi-scale campaign facade coordinating planetary turns (Earth + lazily colonized bodies),
/// star system exploration (<see cref="StarSystemTurnSession"/>), galactic exploration (<see cref="GalaxyTurnSession"/>),
/// active <see cref="MapScale"/> selection, and synchronized single-cadence <see cref="EndTurn"/> progression.
/// </summary>
[CLSCompliant(false)]
public sealed partial class MultiScaleCampaignSession
{
    /// <summary>
    /// Initializes a complete multi-scale campaign session from <paramref name="worldSeed"/>.
    /// </summary>
    public MultiScaleCampaignSession(
        WorldSeed worldSeed,
        HexMapDimensions? planetDimensions = null,
        HexMapDimensions? starSystemDimensions = null,
        HexMapDimensions? galaxyDimensions = null,
        ResourceStockpile? initialStockpile = null,
        int rivalCount = 2,
        IGameContentCatalog? contentCatalog = null,
        HexMapDimensions? outerPlanetDimensions = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rivalCount);

        ContentCatalog = contentCatalog ?? GameContentCatalog.Default;
        WorldSeed = worldSeed;
        PlanetDimensions = planetDimensions ?? GameContentCatalog.ResolveEarthPlanetDimensions(ContentCatalog, StarSystemTurnSession.DefaultPlanetDimensions, overrideOnlyWhenCustom: true);
        OuterPlanetDimensions = outerPlanetDimensions ?? ResolveDefaultOuterPlanetDimensions(PlanetDimensions);
        StarSystemDimensions = starSystemDimensions ?? GalaxyTurnSession.DefaultStarSystemDimensions;
        GalaxyDimensions = galaxyDimensions ?? new HexMapDimensions(15, 11, wrapsEastWest: false);

        StarSystemMap homeSystemMap = StarSystemGenerator.GenerateHomeSystem(StarSystemDimensions, worldSeed, ContentCatalog);
        HomePlanetDescriptor = homeSystemMap.Planets[0];
        PlanetBodyKind homeBodyKind = GameContentCatalog.ResolveArchetypeAndBodyKind(ContentCatalog, HomePlanetDescriptor.Kind, PlanetBodyKind.Terrestrial, HomePlanetDescriptor.ArchetypeId, out string? homeArchetypeId);
        HomePlanetMap = PlanetMapGenerator.GenerateParallel(
            PlanetDimensions,
            HomePlanetDescriptor.Kind,
            HomePlanetDescriptor.PlanetSeed,
            includeSampleBorder: true,
            bodyKind: homeBodyKind,
            useEarthTemplate: HomePlanetDescriptor.UseEarthTemplate,
            contentCatalog: ContentCatalog,
            planetArchetypeId: homeArchetypeId);

        ResourceStockpile startingStockpile = initialStockpile?.Clone()
            ?? new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40);

        int startingSettlerMp = ContentCatalog.TryGetUnitVariant(Units.UnitKind.Settler, PlanetTurnSession.PlayerCivilizationId, out UnitDefinition? settlerDef)
            ? settlerDef.MovementPoints
            : SettlerUnit.DefaultMaxMovementPoints;

        HomePlanetSession = new PlanetTurnSession(
            PlanetDimensions,
            HomePlanetMap.ToTerrainArray(),
            HomePlanetMap.Borders,
            HomePlanetMap.StartingSettlerCoord,
            startingSettlerMp,
            resourceDeposits: HomePlanetMap.ToResourceDepositArray(),
            initialStockpile: startingStockpile,
            progressionGraph: null,
            worldSeed: worldSeed,
            bodyKind: homeBodyKind,
            riverTiles: HomePlanetMap.ToRiverArray(),
            contentCatalog: ContentCatalog,
            planetArchetypeId: HomePlanetMap.PlanetArchetypeId);
        HomePlanetSession.AttachEventCollector(Events, HomePlanetDescriptor.Name);
        HomePlanetSession.EnableWeather(worldSeed);

        if (rivalCount > 0)
        {
            HomePlanetSession.EnableRivalNations(worldSeed, rivalCount, startingStockpile);
        }

        // StarSystemSession shares HomePlanetSession.Stockpile so space harvests and launch spending stay unified.
        HomeStarSystemSession = new StarSystemTurnSession(
            homeSystemMap,
            PlanetDimensions,
            HomePlanetSession.Stockpile,
            contentCatalog: ContentCatalog);

        GalaxyMap galaxyMap = GalaxyGenerator.Generate(GalaxyDimensions, worldSeed);
        GalaxySession = new GalaxyTurnSession(
            galaxyMap,
            StarSystemDimensions,
            PlanetDimensions,
            HomePlanetSession.Stockpile,
            HomeStarSystemSession,
            contentCatalog: ContentCatalog,
            outerPlanetDimensions: OuterPlanetDimensions);

        Universe = UniverseBuilder.Build(
            worldSeed,
            galaxyMap,
            homeSystemMap,
            HomePlanetMap,
            contentCatalog: ContentCatalog,
            outerPlanetDimensions: OuterPlanetDimensions);

        if (homeSystemMap.MarsCoord is { } marsCoord &&
            HomeStarSystemSession.TryGetOrCreatePlanetSurface(marsCoord, out ColonizedBody? marsSurface) &&
            marsSurface is not null)
        {
            marsSurface.Session.AttachEventCollector(Events, marsSurface.Descriptor.Name);
            Universe.HomeStarSystem.FindPlanetAt(marsCoord)?.AttachMaterializedMap(marsSurface.Map);
        }

        ActiveScale = MapScale.Planet;
        ActiveStarSystemCoord = galaxyMap.HomeSystemCoord;
        ActiveStarSystemSession = HomeStarSystemSession;
        ActivePlanetCoord = homeSystemMap.EarthCoord;
        ActivePlanetDescriptor = HomePlanetDescriptor;
        ActivePlanetMap = HomePlanetMap;
        ActivePlanetSession = HomePlanetSession;
        TurnNumber = 1;
    }

    /// <summary>Gets the active data-driven game content catalog for this campaign.</summary>
    public IGameContentCatalog ContentCatalog { get; }

    /// <summary>Gets the root deterministic world seed for this campaign.</summary>
    public WorldSeed WorldSeed { get; }

    /// <summary>Gets the shared planetary hex map dimensions for Sol worlds.</summary>
    public HexMapDimensions PlanetDimensions { get; }

    /// <summary>Gets the planetary hex map dimensions used for non-Sol outer star system worlds.</summary>
    public HexMapDimensions OuterPlanetDimensions { get; }

    /// <summary>Gets the shared star-system hex map dimensions.</summary>
    public HexMapDimensions StarSystemDimensions { get; }

    /// <summary>Gets the galactic sector hex map dimensions.</summary>
    public HexMapDimensions GalaxyDimensions { get; }

    /// <summary>Gets the Earth descriptor.</summary>
    public PlanetDescriptor HomePlanetDescriptor { get; }

    /// <summary>Gets the generated Earth map.</summary>
    public PlanetMap HomePlanetMap { get; }

    /// <summary>Gets Earth's live planetary turn session.</summary>
    public PlanetTurnSession HomePlanetSession { get; }

    /// <summary>Gets the Sol star system turn session.</summary>
    public StarSystemTurnSession HomeStarSystemSession { get; }

    /// <summary>Gets the galactic sector turn session.</summary>
    public GalaxyTurnSession GalaxySession { get; }

    /// <summary>Gets the strongly-typed OOP universe hierarchy spanning star systems, suns, planets, and hex fields.</summary>
    public Civitas.Core.Universe.Universe Universe { get; }

    /// <summary>Gets the central empire stockpile shared across homeworld and space theaters.</summary>
    public ResourceStockpile EmpireStockpile => HomePlanetSession.Stockpile;

    /// <summary>Gets the campaign-wide deterministic domain event collector.</summary>
    public DomainEventCollector Events { get; } = new();

    /// <summary>Gets the currently viewed spatial scale.</summary>
    public MapScale ActiveScale { get; private set; }

    /// <summary>Gets the galactic coordinate of the currently inspected star system.</summary>
    public HexCoord ActiveStarSystemCoord { get; private set; }

    /// <summary>Gets the currently inspected star system turn session.</summary>
    public StarSystemTurnSession ActiveStarSystemSession { get; private set; }

    /// <summary>Gets the star-system coordinate of the currently inspected planet or moon.</summary>
    public HexCoord ActivePlanetCoord { get; private set; }

    /// <summary>Gets the descriptor of the currently inspected planet or moon.</summary>
    public PlanetDescriptor ActivePlanetDescriptor { get; private set; }

    /// <summary>Gets the map of the currently inspected planet or moon.</summary>
    public PlanetMap ActivePlanetMap { get; private set; }

    /// <summary>Gets the live <see cref="PlanetTurnSession"/> of the currently inspected planet or moon.</summary>
    public PlanetTurnSession ActivePlanetSession { get; private set; }

    /// <summary>Gets whether the player is currently viewing Earth in the home star system.</summary>
    public bool IsOnHomePlanet =>
        ReferenceEquals(ActivePlanetSession, HomePlanetSession);

    /// <summary>Gets the synchronized campaign turn counter.</summary>
    public int TurnNumber { get; private set; }

    /// <summary>
    /// Updates <see cref="ActiveScale"/> to <paramref name="scale"/>.
    /// </summary>
    public void SetActiveScale(MapScale scale)
    {
        if (!Enum.IsDefined(scale))
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "MapScale must be a defined enum value.");
        }

        ActiveScale = scale;
    }

    /// <summary>
    /// Constructs an orbital Spaceport on <see cref="ActivePlanetSession"/> when at least one settlement
    /// exists on that planet and <see cref="EmpireStockpile"/> covers <see cref="SpaceUnitCostsAndSpecs.SpaceportBuildCost"/>.
    /// </summary>
    public bool TryBuildSpaceport()
    {
        if (ActivePlanetSession.HasSpaceport)
        {
            return false;
        }

        int settlementCount = ActivePlanetSession.CountSettlements(SettlementStage.PioneerCamp) +
                              ActivePlanetSession.CountSettlements(SettlementStage.City);
        if (settlementCount == 0)
        {
            return false;
        }

        if (!SpaceUnitCostsAndSpecs.TrySpendCost(EmpireStockpile, SpaceUnitCostsAndSpecs.SpaceportBuildCost))
        {
            return false;
        }

        ActivePlanetSession.HasSpaceport = true;
        SyncSpaceportForActivePlanet();
        return true;
    }

    /// <summary>
    /// Launches a <see cref="SpaceUnitKind.SpaceProbe"/> from Earth orbit in <see cref="HomeStarSystemSession"/>.
    /// </summary>
    public SpaceUnitState? LaunchSpaceProbe(bool autoExplore = false)
    {
        if (!GameContentCatalog.IsSpaceUnitUnlocked(ContentCatalog, SpaceUnitKind.SpaceProbe, HomePlanetSession.Progression))
        {
            return null;
        }

        SyncSpaceportStatus(HomeStarSystemSession);
        return HomeStarSystemSession.LaunchSpaceProbe(EmpireStockpile, autoExplore);
    }

    /// <summary>
    /// Launches a <see cref="SpaceUnitKind.ColonyShip"/> from Earth orbit in <see cref="HomeStarSystemSession"/>.
    /// </summary>
    public SpaceUnitState? LaunchColonyShip()
    {
        if (!GameContentCatalog.IsSpaceUnitUnlocked(ContentCatalog, SpaceUnitKind.ColonyShip, HomePlanetSession.Progression))
        {
            return null;
        }

        SyncSpaceportStatus(HomeStarSystemSession);
        return HomeStarSystemSession.LaunchColonyShip(EmpireStockpile);
    }

    /// <summary>
    /// Launches a <see cref="SpaceUnitKind.Freighter"/> from Earth orbit in <see cref="HomeStarSystemSession"/>.
    /// </summary>
    public SpaceUnitState? LaunchFreighter()
    {
        if (!GameContentCatalog.IsSpaceUnitUnlocked(ContentCatalog, SpaceUnitKind.Freighter, HomePlanetSession.Progression))
        {
            return null;
        }

        SyncSpaceportStatus(HomeStarSystemSession);
        return HomeStarSystemSession.LaunchFreighter(EmpireStockpile);
    }

    /// <summary>
    /// Launches a <see cref="SpaceUnitKind.SensorBuoy"/> from Earth orbit in <see cref="HomeStarSystemSession"/>.
    /// </summary>
    public SpaceUnitState? LaunchSensorBuoy()
    {
        if (!GameContentCatalog.IsSpaceUnitUnlocked(ContentCatalog, SpaceUnitKind.SensorBuoy, HomePlanetSession.Progression))
        {
            return null;
        }

        SyncSpaceportStatus(HomeStarSystemSession);
        return HomeStarSystemSession.LaunchSensorBuoy(EmpireStockpile);
    }

    /// <summary>
    /// Launches a <see cref="SpaceUnitKind.MiningVessel"/> from Earth orbit in <see cref="HomeStarSystemSession"/>.
    /// </summary>
    public SpaceUnitState? LaunchMiningVessel()
    {
        if (!GameContentCatalog.IsSpaceUnitUnlocked(ContentCatalog, SpaceUnitKind.MiningVessel, HomePlanetSession.Progression))
        {
            return null;
        }

        SyncSpaceportStatus(HomeStarSystemSession);
        return HomeStarSystemSession.LaunchMiningVessel(EmpireStockpile);
    }

    /// <summary>
    /// Lands Colony Ship <paramref name="unitId"/> in <see cref="ActiveStarSystemSession"/>, lazily materializing
    /// the target celestial body's deterministic <see cref="PlanetMap"/> and <see cref="PlanetTurnSession"/>.
    /// </summary>
    public bool TryLandColonyShip(int unitId, out ColonizedBody? colonized)
    {
        if (!ActiveStarSystemSession.TryLandColonyShip(unitId, out colonized) || colonized is null)
        {
            return false;
        }

        colonized.Session.AttachEventCollector(Events, colonized.Descriptor.Name);
        colonized.Session.SyncTurnNumber(TurnNumber);
        if (Universe.FindStarSystem(ActiveStarSystemCoord) is { } starSystem)
        {
            starSystem.AttachSpatialMap(ActiveStarSystemSession.Map);
            starSystem.FindPlanetAt(colonized.Descriptor.SystemCoord)?.AttachMaterializedMap(colonized.Map);
        }

        Events.Record(new PlanetColonizedEvent(
            TurnNumber,
            colonized.Descriptor.SystemCoord,
            colonized.Descriptor.Name,
            colonized.Session.BodyKind));

        return true;
    }

    /// <summary>
    /// Switches the active planetary theater to Earth or a colonized body at <paramref name="systemPlanetCoord"/>
    /// within <see cref="ActiveStarSystemSession"/>, preserving all planetary state across switches.
    /// </summary>
    public bool TrySwitchPlanet(HexCoord systemPlanetCoord)
    {
        if (TryActivateHomeEarth(systemPlanetCoord))
        {
            return true;
        }

        if (ActiveStarSystemSession.TryGetColonizedPlanet(systemPlanetCoord, out ColonizedBody? colonized) &&
            colonized is not null)
        {
            ActivatePlanet(colonized);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Switches back to Earth in the home star system.
    /// </summary>
    public void SwitchToHomePlanet()
    {
        ActiveStarSystemCoord = GalaxySession.Map.HomeSystemCoord;
        ActiveStarSystemSession = HomeStarSystemSession;
        ActivatePlanet(
            HomeStarSystemSession.Map.EarthCoord,
            HomePlanetDescriptor,
            HomePlanetMap,
            HomePlanetSession);
    }

    /// <summary>
    /// Switches the active star-system theater to a visited star system at <paramref name="galaxySystemCoord"/>.
    /// </summary>
    public bool TrySwitchStarSystem(HexCoord galaxySystemCoord)
    {
        if (!GalaxySession.Map.TryResolveStarSystemAnchor(galaxySystemCoord, out HexCoord canonical))
        {
            return false;
        }

        if (!GalaxySession.VisitedStarSystems.TryGetValue(canonical, out StarSystemTurnSession? system))
        {
            return false;
        }

        if (IsDemoGalaxyRevealed)
        {
            RevealAllBodiesInSystem(system);
        }

        ActiveStarSystemCoord = canonical;
        ActiveStarSystemSession = system;
        Universe.FindStarSystem(canonical)?.AttachSpatialMap(system.Map);
        SelectDefaultPlanetForSystem(canonical, system);
        return true;
    }

    /// <summary>
    /// Sends spacecraft <paramref name="starSystemUnitId"/> through a revealed <see cref="SpaceObjectKind.JumpGate"/>
    /// in <see cref="ActiveStarSystemSession"/> into <see cref="GalaxySession"/>.
    /// </summary>
    public bool TryTransitJumpGateToGalaxy(int starSystemUnitId, out SpaceUnitState? galaxyUnit)
    {
        if (!ActiveStarSystemSession.TryGetUnit(starSystemUnitId, out SpaceUnitState? unit) || unit is null || unit.IsDeployed)
        {
            galaxyUnit = null;
            return false;
        }

        if (ActiveStarSystemSession.Fog.GetVisibility(unit.Position) == VisibilityState.Unexplored ||
            ActiveStarSystemSession.Map.GetObject(unit.Position) != SpaceObjectKind.JumpGate)
        {
            galaxyUnit = null;
            return false;
        }

        if (!ActiveStarSystemSession.TryRemoveUnit(starSystemUnitId, out SpaceUnitState? removed) || removed is null)
        {
            galaxyUnit = null;
            return false;
        }

        galaxyUnit = GalaxySession.EnterUnitFromJumpGate(removed, ActiveStarSystemCoord);
        return true;
    }

    /// <summary>
    /// Transfers spacecraft <paramref name="galaxyUnitId"/> from a <see cref="SpaceObjectKind.StarSystem"/> tile
    /// on the Galaxy map into that star system's Jump Gate (or perimeter/Earth entry coordinate),
    /// lazily materializing the target star system if needed.
    /// </summary>
    public bool TryEnterStarSystemFromGalaxy(int galaxyUnitId, out SpaceUnitState? systemUnit)
    {
        if (!GalaxySession.TryGetUnit(galaxyUnitId, out SpaceUnitState? unit) || unit is null || unit.IsDeployed)
        {
            systemUnit = null;
            return false;
        }

        if (!GalaxySession.TryGetOrMaterializeStarSystem(unit.Position, out StarSystemTurnSession? targetSystem) ||
            targetSystem is null)
        {
            systemUnit = null;
            return false;
        }

        _ = GalaxySession.Map.TryResolveStarSystemAnchor(unit.Position, out HexCoord canonicalSystemCoord);

        if (!GalaxySession.TryRemoveUnit(galaxyUnitId, out SpaceUnitState? removed) || removed is null)
        {
            systemUnit = null;
            return false;
        }

        if (IsDemoGalaxyRevealed)
        {
            RevealAllBodiesInSystem(targetSystem);
        }

        HexCoord entryCoord = targetSystem.FindJumpGateCoord() ?? targetSystem.Map.EarthCoord;
        systemUnit = targetSystem.ReceiveTransferredUnit(removed, entryCoord);
        Universe.FindStarSystem(canonicalSystemCoord)?.AttachSpatialMap(targetSystem.Map);
        ActiveStarSystemCoord = canonicalSystemCoord;
        ActiveStarSystemSession = targetSystem;
        SelectDefaultPlanetForSystem(canonicalSystemCoord, targetSystem);
        return true;
    }

    /// <summary>
    /// Executes an interplanetary <see cref="FreighterTransfer"/> between two planetary sessions in the home system.
    /// </summary>
    public bool TryTransferResources(
        HexCoord fromPlanetCoord,
        HexCoord toPlanetCoord,
        ResourceKind kind,
        int amount,
        out FreighterTransferStatus status)
    {
        ResourceStockpile? source = ResolvePlanetStockpile(fromPlanetCoord);
        ResourceStockpile? destination = ResolvePlanetStockpile(toPlanetCoord);
        if (source is null || destination is null)
        {
            status = FreighterTransferStatus.InvalidAmount;
            return false;
        }

        return new FreighterTransfer(kind, amount).TryExecute(source, destination, out status);
    }

    /// <summary>
    /// Lists Earth (when in the home star system) and all colonized bodies in <see cref="ActiveStarSystemSession"/>.
    /// </summary>
    public IReadOnlyList<AvailablePlanetSummary> GetAvailablePlanets()
    {
        var list = new List<AvailablePlanetSummary>();
        if (ActiveStarSystemCoord == GalaxySession.Map.HomeSystemCoord)
        {
            list.Add(new AvailablePlanetSummary(
                HomeStarSystemSession.Map.EarthCoord,
                HomePlanetDescriptor,
                IsHomeworld: true,
                HomePlanetSession));
        }

        foreach ((HexCoord coord, ColonizedBody body) in ActiveStarSystemSession.ColonizedPlanets)
        {
            list.Add(new AvailablePlanetSummary(coord, body.Descriptor, IsHomeworld: false, body.Session));
        }

        return list;
    }

    /// <summary>
    /// Calculates combined per-turn yields from Earth, all colonized bodies across visited star systems,
    /// and revealed space deposits in visited star systems.
    /// </summary>
    public ResourceYield CalculateCombinedTurnYield()
    {
        ResourceYield total = HomePlanetSession.CalculateTurnYield();

        foreach (StarSystemTurnSession system in GalaxySession.VisitedStarSystems.Values)
        {
            SyncSpaceportStatus(system);
            total = total.AddSaturating(system.CalculateSpaceDepositYield());
            foreach (ColonizedBody colony in system.ColonizedPlanets.Values)
            {
                total = total.AddSaturating(colony.Session.CalculateTurnYield());
            }

            foreach (ColonizedBody surface in system.ExtraPlanetSurfaces)
            {
                total = total.AddSaturating(surface.Session.CalculateTurnYield());
            }
        }

        return total;
    }

    private void SyncSpaceportForActivePlanet()
    {
        if (ReferenceEquals(ActivePlanetSession, HomePlanetSession))
        {
            HomeStarSystemSession.HasSpaceport = true;
            return;
        }

        foreach (StarSystemTurnSession system in GalaxySession.VisitedStarSystems.Values)
        {
            foreach (ColonizedBody colony in system.ColonizedPlanets.Values)
            {
                if (ReferenceEquals(colony.Session, ActivePlanetSession))
                {
                    system.HasSpaceport = true;
                    return;
                }
            }

            foreach (ColonizedBody surface in system.ExtraPlanetSurfaces)
            {
                if (ReferenceEquals(surface.Session, ActivePlanetSession))
                {
                    system.HasSpaceport = true;
                    return;
                }
            }
        }
    }

    private void SelectDefaultPlanetForSystem(HexCoord systemCoord, StarSystemTurnSession system)
    {
        if (systemCoord == GalaxySession.Map.HomeSystemCoord)
        {
            ActivatePlanet(
                HomeStarSystemSession.Map.EarthCoord,
                HomePlanetDescriptor,
                HomePlanetMap,
                HomePlanetSession);
            return;
        }

        ColonizedBody? deterministicFirst = SelectDeterministicFirstBody(system.ColonizedPlanets.Values)
            ?? SelectDeterministicFirstBody(system.ExtraPlanetSurfaces);

        if (deterministicFirst is not null)
        {
            ActivatePlanet(deterministicFirst);
            return;
        }

        ActivatePlanet(
            HomeStarSystemSession.Map.EarthCoord,
            HomePlanetDescriptor,
            HomePlanetMap,
            HomePlanetSession);
    }

    private static ColonizedBody? SelectDeterministicFirstBody(IEnumerable<ColonizedBody> bodies)
    {
        ColonizedBody? best = null;
        (int Row, int Col) bestOffset = (int.MaxValue, int.MaxValue);
        foreach (ColonizedBody body in bodies)
        {
            (int col, int row) = body.Descriptor.SystemCoord.ToOffset();
            if ((row, col).CompareTo(bestOffset) < 0)
            {
                bestOffset = (row, col);
                best = body;
            }
        }

        return best;
    }

    private bool TryActivateHomeEarth(HexCoord coord)
    {
        if (ActiveStarSystemCoord != GalaxySession.Map.HomeSystemCoord ||
            !ActiveStarSystemSession.Map.Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonical) ||
            canonical != HomeStarSystemSession.Map.EarthCoord)
        {
            return false;
        }

        ActivatePlanet(
            HomeStarSystemSession.Map.EarthCoord,
            HomePlanetDescriptor,
            HomePlanetMap,
            HomePlanetSession);
        return true;
    }

    private void ActivatePlanet(ColonizedBody body) =>
        ActivatePlanet(body.Descriptor.SystemCoord, body.Descriptor, body.Map, body.Session);

    private void ActivatePlanet(
        HexCoord coord,
        PlanetDescriptor descriptor,
        PlanetMap map,
        PlanetTurnSession session)
    {
        ActivePlanetCoord = coord;
        ActivePlanetDescriptor = descriptor;
        ActivePlanetMap = map;
        ActivePlanetSession = session;
    }

    private void SyncSpaceportStatus(StarSystemTurnSession system)
    {
        if (system == HomeStarSystemSession && HomePlanetSession.HasSpaceport)
        {
            system.HasSpaceport = true;
            return;
        }

        foreach (ColonizedBody colony in system.ColonizedPlanets.Values)
        {
            if (colony.Session.HasSpaceport)
            {
                system.HasSpaceport = true;
                return;
            }
        }

        foreach (ColonizedBody surface in system.ExtraPlanetSurfaces)
        {
            if (surface.Session.HasSpaceport)
            {
                system.HasSpaceport = true;
                return;
            }
        }
    }

    private ResourceStockpile? ResolvePlanetStockpile(HexCoord systemPlanetCoord)
    {
        if (ActiveStarSystemCoord == GalaxySession.Map.HomeSystemCoord &&
            HomeStarSystemSession.Map.Dimensions.TryResolveAxialIndex(systemPlanetCoord, out _, out HexCoord canonicalHome) &&
            canonicalHome == HomeStarSystemSession.Map.EarthCoord)
        {
            return HomePlanetSession.Stockpile;
        }

        return ActiveStarSystemSession.TryGetColonizedPlanet(systemPlanetCoord, out ColonizedBody? colony)
            ? colony?.Session.Stockpile
            : null;
    }
}
