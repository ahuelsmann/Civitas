using Civitas.Core.AI;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Space;

[TestFixture]
internal sealed class GasGiantPlausibilityTests
{
    [Test]
    public void PlanetBodyKindSupportsTerrestrialSettlerExcludesGasGiantsAndValidatesEnum()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(PlanetBodyKind.GasGiant.SupportsTerrestrialSettler(), Is.False);
            Assert.That(PlanetBodyKind.Terrestrial.SupportsTerrestrialSettler(), Is.True);
            Assert.That(PlanetBodyKind.DesertWorld.SupportsTerrestrialSettler(), Is.True);
            Assert.That(PlanetBodyKind.IceWorld.SupportsTerrestrialSettler(), Is.True);
            Assert.That(PlanetBodyKind.Moon.SupportsTerrestrialSettler(), Is.True);
            Assert.That(PlanetBodyKind.Barren.SupportsTerrestrialSettler(), Is.True);
            Assert.That(PlanetBodyKind.Volcanic.SupportsTerrestrialSettler(), Is.True);
            Assert.Throws<ArgumentOutOfRangeException>(() => ((PlanetBodyKind)99).SupportsTerrestrialSettler());
        }
    }

    [Test]
    public void GasGiantPlanetTurnSessionBlocksSettlersLandUnitsRivalsAndRestoreBypass()
    {
        var dims = new HexMapDimensions(16, 10, wrapsEastWest: true);
        PlanetMap gasMap = PlanetMapGenerator.Generate(
            dims,
            PlanetKind.AridMars,
            new WorldSeed(5150UL),
            includeSampleBorder: false,
            bodyKind: PlanetBodyKind.GasGiant,
            contentCatalog: GameContentCatalog.Default,
            planetArchetypeId: "planet.gas_giant");

        var stockpile = new ResourceStockpile(food: 100, materials: 100, energy: 100, credits: 200);
        var session = new PlanetTurnSession(
            dims,
            gasMap.ToTerrainArray(),
            gasMap.Borders,
            gasMap.StartingSettlerCoord,
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: gasMap.ToResourceDepositArray(),
            initialStockpile: stockpile,
            progressionGraph: null,
            worldSeed: gasMap.Seed,
            bodyKind: PlanetBodyKind.GasGiant,
            riverTiles: gasMap.ToRiverArray(),
            contentCatalog: GameContentCatalog.Default,
            planetArchetypeId: gasMap.PlanetArchetypeId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.Settler.IsAlive, Is.False);
            Assert.That(session.Settler.MovementPoints, Is.Zero);
            Assert.That(session.Units, Is.Empty);
            Assert.That(session.TrySettle(), Is.False);
            Assert.That(session.CanEstablishSpecializedSite(gasMap.StartingSettlerCoord, Civitas.Core.Sites.SpecializedSiteKind.Outpost, checkCost: false), Is.False);
            Assert.That(session.TryEstablishSpecializedSite(gasMap.StartingSettlerCoord, Civitas.Core.Sites.SpecializedSiteKind.Outpost), Is.False);
            Assert.That(session.Fog.GetVisibility(gasMap.StartingSettlerCoord), Is.EqualTo(VisibilityState.Visible));

            Assert.That(session.CanRecruitUnit(UnitKind.Settler, gasMap.StartingSettlerCoord), Is.False);
            Assert.That(session.CanRecruitUnit(UnitKind.Warrior, gasMap.StartingSettlerCoord), Is.False);
            Assert.That(session.CanRecruitUnitByCatalogId("unit.settler", gasMap.StartingSettlerCoord), Is.False);
            Assert.That(session.RecruitUnit(UnitKind.Settler, gasMap.StartingSettlerCoord), Is.Null);
            Assert.That(session.RecruitUnitByCatalogId("unit.settler", gasMap.StartingSettlerCoord), Is.Null);
            Assert.That(session.SpawnHostileUnit(UnitKind.Settler, gasMap.StartingSettlerCoord, "rival_1"), Is.Null);
            Assert.That(session.TryPlaceOrReplaceUnit(gasMap.StartingSettlerCoord, UnitKind.Settler, out _, out _), Is.False);

            // Rivals cannot initialize terrestrial settlers on gas giants.
            session.EnableRivalNations(gasMap.Seed, rivalCount: 2, stockpile);
            Assert.That(session.RivalNations, Is.Empty);
            Assert.That(session.AiCoordinator, Is.Null);
            var dummyCoordinator = new AiSimulationCoordinator(gasMap.Seed, [], GameContentCatalog.Default);
            Assert.Throws<InvalidOperationException>(() => session.AttachAiCoordinator(dummyCoordinator));

            // Air-domain atmospheric craft remain plausible on gas giants, whereas land units stay blocked.
            Assert.That(session.CanRecruitUnit(UnitKind.ReconAirship, gasMap.StartingSettlerCoord), Is.True);
            PlanetaryUnitState? airship = session.RecruitUnit(UnitKind.ReconAirship, gasMap.StartingSettlerCoord);
            Assert.That(airship, Is.Not.Null);
            Assert.That(airship!.Kind, Is.EqualTo(UnitKind.ReconAirship));

            // Both RestoreState and RestoreUnits strip saved land and naval units (Settler/Warrior/ExplorerShip) and terrestrial settlements/sites.
            // Direct site registry mutation boundaries also reject establishing or restoring sites on gas giants.
            var legacySettler = new PlanetaryUnitState(99, UnitKind.Settler, gasMap.StartingSettlerCoord, PlanetaryUnitState.DefaultPlayerCivId);
            var legacyWarrior = new PlanetaryUnitState(100, UnitKind.Warrior, gasMap.StartingSettlerCoord, PlanetaryUnitState.DefaultPlayerCivId);
            var legacyShip = new PlanetaryUnitState(101, UnitKind.ExplorerShip, gasMap.StartingSettlerCoord, PlanetaryUnitState.DefaultPlayerCivId);
            var legacyOutpost = new Civitas.Core.Sites.SpecializedSiteState(
                1,
                Civitas.Core.Sites.SpecializedSiteKind.Outpost,
                PlanetaryUnitState.DefaultPlayerCivId,
                gasMap.StartingSettlerCoord,
                "GasOutpost",
                1,
                isConcealed: false);
            Assert.That(session.CanRecruitUnit(UnitKind.ExplorerShip, gasMap.StartingSettlerCoord), Is.False);
            Assert.That(session.Sites.CanEstablishSite(gasMap.StartingSettlerCoord, Civitas.Core.Sites.SpecializedSiteKind.Outpost), Is.False);
            Assert.That(session.Sites.TryEstablishSite(PlanetaryUnitState.DefaultPlayerCivId, gasMap.StartingSettlerCoord, Civitas.Core.Sites.SpecializedSiteKind.Outpost, 1, stockpile), Is.False);
            Assert.Throws<InvalidOperationException>(() => session.Sites.RestoreSites([legacyOutpost]));
            Assert.That(session.Sites.AllSites, Is.Not.InstanceOf<List<Civitas.Core.Sites.SpecializedSiteState>>());
            Assert.That(session.Sites.AllSites, Is.Not.InstanceOf<System.Collections.ICollection>());
            Assert.That(session.Sites.Count, Is.Zero);
            Assert.That(session.ResolveAvailableTileImprovement(gasMap.StartingSettlerCoord), Is.EqualTo(TileImprovementKind.None));
            Assert.That(session.CanBuildTileImprovement(gasMap.StartingSettlerCoord, TileImprovementKind.Farm, checkCost: false), Is.False);
            Assert.That(session.TryBuildTileImprovement(gasMap.StartingSettlerCoord, TileImprovementKind.Farm), Is.False);
            session.RestoreState(
                1,
                stockpile.ToYield(),
                terrainOverrides: null,
                settlements: [(gasMap.StartingSettlerCoord, SettlementStage.PioneerCamp)],
                sites: [legacyOutpost],
                units: [legacySettler, legacyWarrior, legacyShip, airship],
                unlockedProgressionNodeIds: [],
                improvements: [(gasMap.StartingSettlerCoord, TileImprovementKind.Farm)],
                roadTiles: [gasMap.StartingSettlerCoord],
                weatherCells: []);
            Assert.That(session.Settler.IsAlive, Is.False);
            Assert.That(session.Settlements, Is.Empty);
            Assert.That(session.Sites.Count, Is.Zero);
            Assert.That(session.GetTileImprovement(gasMap.StartingSettlerCoord), Is.EqualTo(TileImprovementKind.None));
            Assert.That(session.RoadTiles, Is.Empty);
            Assert.That(session.Units.Select(static u => u.Kind), Is.EqualTo(new[] { UnitKind.ReconAirship }));
            Assert.That(session.TryExecuteUnitAction(legacySettler.Id, UnitActionKind.FoundSettlement), Is.False);

            session.RestoreUnits([legacySettler, legacyWarrior, legacyShip]);
            Assert.That(session.Settler.IsAlive, Is.False);
            Assert.That(session.Units, Is.Empty);
        }
    }

    [Test]
    public void SolJupiterSaturnAndOuterGasGiantsRejectSettlersColonyShipsAndColonizeRestoreFlags()
    {
        var stockpile = new ResourceStockpile(food: 80, materials: 120, energy: 80, credits: 200, fusionFuel: 30);
        var campaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            planetDimensions: new HexMapDimensions(22, 14, wrapsEastWest: true),
            starSystemDimensions: new HexMapDimensions(24, 24, wrapsEastWest: false),
            galaxyDimensions: new HexMapDimensions(16, 12, wrapsEastWest: false),
            initialStockpile: stockpile,
            rivalCount: 0);

        StarSystemTurnSession solSys = campaign.HomeStarSystemSession;
        PlanetDescriptor jupiter = solSys.Map.Planets.Single(static p => p.Name == "Jupiter");
        PlanetDescriptor saturn = solSys.Map.Planets.Single(static p => p.Name == "Saturn");
        HexCoord moonCoord = solSys.Map.MoonCoord;

        // Atomic guard: failed TryRestoreActiveLocation(..., markColonized: true) from Earth does not switch ActivePlanetSession.
        campaign.SwitchToHomePlanet();
        Assert.That(campaign.IsOnHomePlanet, Is.True);
        Assert.That(campaign.TryRestoreActiveLocation(campaign.GalaxySession.Map.HomeSystemCoord, jupiter.SystemCoord, markColonized: true), Is.False);
        Assert.That(campaign.IsOnHomePlanet, Is.True);
        Assert.That(campaign.ActivePlanetDescriptor.Name, Is.EqualTo("Earth"));

        foreach (PlanetDescriptor gasWorld in new[] { jupiter, saturn })
        {
            solSys.Fog.RevealRadius(gasWorld.SystemCoord, 0);
            // Direct TryMarkPlanetColonized on an unmaterialized gas giant rejects before creating/caching a surface.
            Assert.That(solSys.TryMarkPlanetColonized(gasWorld.SystemCoord), Is.False);
            Assert.That(
                solSys.EnumerateMaterializedPlanetSurfaces().Any(b => b.Descriptor.SystemCoord == gasWorld.SystemCoord),
                Is.False);
            Assert.That(campaign.TrySelectPlanet(gasWorld.SystemCoord), Is.True);
            Assert.That(campaign.ActivePlanetSession.BodyKind, Is.EqualTo(PlanetBodyKind.GasGiant));
            Assert.That(campaign.ActivePlanetSession.Settler.IsAlive, Is.False);
            Assert.That(campaign.ActivePlanetSession.Units, Is.Empty);

            Assert.That(solSys.TryPlaceOrReplaceToolboxUnit(SpaceUnitKind.ColonyShip, gasWorld.SystemCoord, out SpaceUnitState? ship), Is.True);
            Assert.That(ship, Is.Not.Null);
            Assert.That(solSys.CanLandColonyShip(ship!.Id), Is.False);
            Assert.That(solSys.TryLandColonyShip(ship.Id, out _), Is.False);
            Assert.That(solSys.TryGetUnit(ship.Id, out _), Is.True);
            Assert.That(solSys.ColonizedPlanets.ContainsKey(gasWorld.SystemCoord), Is.False);
            Assert.That(solSys.TryMarkPlanetColonized(gasWorld.SystemCoord), Is.False);
            Assert.That(campaign.TryRestoreActiveLocation(campaign.GalaxySession.Map.HomeSystemCoord, gasWorld.SystemCoord, markColonized: true), Is.False);
        }

        // Control: Moon landing still succeeds with a ColonyShip.
        Assert.That(solSys.TryPlaceOrReplaceToolboxUnit(SpaceUnitKind.ColonyShip, moonCoord, out SpaceUnitState? moonShip), Is.True);
        Assert.That(solSys.CanLandColonyShip(moonShip!.Id), Is.True);
        Assert.That(solSys.TryLandColonyShip(moonShip.Id, out ColonizedBody? moonColony), Is.True);
        Assert.That(moonColony, Is.Not.Null);

        // Verify outer planet.gas_giant and planet.ringed_ice_giant: atomic TryRestoreActiveLocation failure
        // leaves unvisited star systems unmaterialized and unexplored, and valid landings/settlers stay blocked.
        StarSystem unvisitedGasSys = campaign.Universe.StarSystems.First(s =>
            !s.IsHomeSystem && s.Planets.Any(p => p.PlanetArchetypeId == "planet.gas_giant"));
        Planet unvisitedGas = unvisitedGasSys.Planets.First(p => p.PlanetArchetypeId == "planet.gas_giant");
        Assert.That(campaign.GalaxySession.VisitedStarSystems.ContainsKey(unvisitedGasSys.Coord), Is.False);
        Assert.That(campaign.GalaxySession.Fog.GetVisibility(unvisitedGasSys.Coord), Is.EqualTo(VisibilityState.Unexplored));
        Assert.That(campaign.TryRestoreActiveLocation(unvisitedGasSys.Coord, unvisitedGas.Coord, markColonized: true), Is.False);
        Assert.That(campaign.GalaxySession.VisitedStarSystems.ContainsKey(unvisitedGasSys.Coord), Is.False);
        Assert.That(campaign.GalaxySession.Fog.GetVisibility(unvisitedGasSys.Coord), Is.EqualTo(VisibilityState.Unexplored));
        Assert.That(campaign.TryRestoreActiveLocation(unvisitedGasSys.Coord, new HexCoord(-99, -99), markColonized: false), Is.False);
        Assert.That(campaign.GalaxySession.VisitedStarSystems.ContainsKey(unvisitedGasSys.Coord), Is.False);

        foreach (string archetypeId in new[] { "planet.gas_giant", "planet.ringed_ice_giant" })
        {
            StarSystem outerSys = campaign.Universe.StarSystems.First(s =>
                !s.IsHomeSystem && s.Planets.Any(p => p.PlanetArchetypeId == archetypeId));
            Planet outerGas = outerSys.Planets.First(p => p.PlanetArchetypeId == archetypeId);

            campaign.GalaxySession.Fog.RevealRadius(outerSys.Coord, 0);
            Assert.That(campaign.TrySelectStarSystem(outerSys.Coord), Is.True);
            campaign.ActiveStarSystemSession.Fog.RevealRadius(outerGas.Coord, 0);
            Assert.That(campaign.TrySelectPlanet(outerGas.Coord), Is.True);
            Assert.That(campaign.ActivePlanetSession.BodyKind, Is.EqualTo(PlanetBodyKind.GasGiant));
            Assert.That(campaign.ActivePlanetSession.Settler.IsAlive, Is.False);
            Assert.That(campaign.ActivePlanetSession.Units, Is.Empty);

            Assert.That(campaign.ActiveStarSystemSession.TryPlaceOrReplaceToolboxUnit(SpaceUnitKind.ColonyShip, outerGas.Coord, out SpaceUnitState? outerShip), Is.True);
            Assert.That(campaign.ActiveStarSystemSession.CanLandColonyShip(outerShip!.Id), Is.False);
            Assert.That(campaign.ActiveStarSystemSession.TryLandColonyShip(outerShip.Id, out _), Is.False);
            Assert.That(campaign.ActiveStarSystemSession.TryMarkPlanetColonized(outerGas.Coord), Is.False);
        }
    }
}
