using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Space;

[TestFixture]
internal sealed class MarsAndContextSelectionTests
{
    [Test]
    public void HomeSystemGeneratesRevealedMarsWithMartianTerrainPolarIceCapsAndOlympusVolcano()
    {
        var spaceDims = new HexMapDimensions(24, 24, wrapsEastWest: false);
        var planetDims = new HexMapDimensions(40, 28, wrapsEastWest: true);

        StarSystemMap homeSys = StarSystemGenerator.GenerateHomeSystem(spaceDims, WorldSeed.Default);
        PlanetDescriptor? mars = homeSys.FindMars();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(homeSys.MarsCoord, Is.Not.Null);
            Assert.That(mars, Is.Not.Null);
            Assert.That(mars!.Name, Is.EqualTo("Mars"));
            Assert.That(mars.Kind, Is.EqualTo(PlanetKind.Mars));
            Assert.That(mars.SystemCoord, Is.EqualTo(homeSys.MarsCoord!.Value));
            Assert.That(homeSys.GetObject(homeSys.MarsCoord.Value), Is.EqualTo(SpaceObjectKind.Planet));
            Assert.That(homeSys.Fog.GetVisibility(homeSys.MarsCoord.Value), Is.EqualTo(VisibilityState.Visible));
            Assert.That(homeSys.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(4));
            Assert.That(homeSys.SunCoords, Has.Count.EqualTo(1));
            Assert.That(homeSys.EarthCoord.DistanceTo(homeSys.MarsCoord.Value), Is.InRange(1, 3));

            PlanetMap marsMap = mars.GenerateMap(planetDims, includeSampleBorder: false);
            Assert.That(marsMap.Kind, Is.EqualTo(PlanetKind.Mars));
            Assert.That(marsMap.SampleCrossingCoord, Is.Null);
            Assert.That(marsMap.GetTerrain(marsMap.StartingSettlerCoord), Is.EqualTo(TerrainKind.Desert));

            // Mars has no liquid oceans, has polar ice caps, dunes, mountains, and Olympus volcano.
            TerrainKind[] tiles = marsMap.ToTerrainArray();
            Assert.That(tiles.Count(static t => t.IsWaterTerrain()), Is.Zero);
            Assert.That(tiles, Does.Contain(TerrainKind.Desert));
            Assert.That(tiles, Does.Contain(TerrainKind.DesertDunes));
            Assert.That(tiles, Does.Contain(TerrainKind.Hills));
            Assert.That(tiles, Does.Contain(TerrainKind.Mountain));
            Assert.That(tiles, Does.Contain(TerrainKind.Volcano));
            Assert.That(tiles, Does.Contain(TerrainKind.Snow));
            Assert.That(tiles, Does.Contain(TerrainKind.Glacier));

            for (int col = 0; col < planetDims.Width; col++)
            {
                Assert.That(marsMap.GetTerrain(col, 0), Is.AnyOf(TerrainKind.Snow, TerrainKind.Glacier));
                Assert.That(marsMap.GetTerrain(col, planetDims.Height - 1), Is.AnyOf(TerrainKind.Snow, TerrainKind.Glacier));
            }

            Assert.That(TerrainVariantCatalog.GetVariantCount(PlanetKind.Mars, TerrainKind.Desert), Is.EqualTo(5));

            // Edge dimensions & tiny Mars maps also generate cleanly with passable Desert start.
            PlanetMap tinyMars = PlanetMapGenerator.Generate(new HexMapDimensions(4, 4, wrapsEastWest: false), PlanetKind.Mars, WorldSeed.Default, includeSampleBorder: false);
            Assert.That(tinyMars.GetTerrain(tinyMars.StartingSettlerCoord), Is.EqualTo(TerrainKind.Desert));
            Assert.That(tinyMars.GetTerrain(0, 0), Is.AnyOf(TerrainKind.Snow, TerrainKind.Glacier));

            StarSystemMap tinySys = StarSystemGenerator.GenerateHomeSystem(new HexMapDimensions(2, 2, wrapsEastWest: false), WorldSeed.Default);
            Assert.That(tinySys.MarsCoord, Is.Not.Null);
            StarSystemMap tiny2x2Full = StarSystemGenerator.GenerateHomeSystem(new HexMapDimensions(3, 3, wrapsEastWest: false), WorldSeed.Default);
            Assert.That(tiny2x2Full.MarsCoord, Is.Not.Null);
        }
    }

    [Test]
    public void CampaignInitializesPlayableSettlerOnMarsAndPreservesEarthAndMarsIndependently()
    {
        var campaign = new MultiScaleCampaignSession(WorldSeed.Default, rivalCount: 0);
        HexCoord earthCoord = campaign.HomeStarSystemSession.Map.EarthCoord;
        HexCoord? marsCoord = campaign.HomeStarSystemSession.Map.MarsCoord;
        HexCoord moonCoord = campaign.HomeStarSystemSession.Map.MoonCoord;

        Assert.That(marsCoord, Is.Not.Null);
        Planet? domainMars = campaign.Universe.HomeStarSystem.FindPlanetAt(marsCoord!.Value);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(domainMars, Is.Not.Null);
            Assert.That(domainMars!.Name, Is.EqualTo("Mars"));
            Assert.That(domainMars.BodyKind, Is.EqualTo(PlanetBodyKind.DesertWorld));
            Assert.That(domainMars.IsMapMaterialized, Is.True);

            // Switch to Mars on Turn 1 -> live Settler Wagon with 24 MP, Fog, Settle, and City Map!
            Assert.That(campaign.TrySelectPlanet(marsCoord.Value), Is.True);
            Assert.That(campaign.IsOnHomePlanet, Is.False);
            Assert.That(campaign.ActivePlanetDescriptor.Name, Is.EqualTo("Mars"));
            Assert.That(campaign.ActivePlanetCoord, Is.EqualTo(marsCoord.Value));

            PlanetTurnSession marsSession = campaign.ActivePlanetSession;
            Assert.That(marsSession, Is.Not.SameAs(campaign.HomePlanetSession));
            Assert.That(marsSession.Settler.IsAlive, Is.True);
            Assert.That(marsSession.Settler.MovementPoints, Is.EqualTo(SettlerUnit.DefaultMaxMovementPoints));
            Assert.That(marsSession.Units.Any(static u => u.Kind == UnitKind.Settler && u.IsAlive), Is.True);
            Assert.That(marsSession.Fog.GetVisibility(marsSession.Settler.Position), Is.EqualTo(VisibilityState.Visible));

            HexCoord marsSettleCoord = marsSession.Settler.Position;
            Assert.That(marsSession.TrySettle(), Is.True);
            CityMap marsCity = marsSession.GetOrCreateCityMap(marsSettleCoord);
            Assert.That(marsCity, Is.Not.Null);

            // Switch back to Earth -> Earth still has its unconsumed Settler and zero settlements!
            Assert.That(campaign.TrySelectPlanet(earthCoord), Is.True);
            Assert.That(campaign.IsOnHomePlanet, Is.True);
            Assert.That(campaign.ActivePlanetDescriptor.Name, Is.EqualTo("Earth"));
            Assert.That(campaign.HomePlanetSession.Settler.IsAlive, Is.True);
            Assert.That(campaign.HomePlanetSession.Settlements, Is.Empty);

            // Switch back to Mars -> Mars Pioneer Camp & CityMap are preserved; EndTurn & combined yields & Spaceport sync work on Mars.
            Assert.That(campaign.TrySelectPlanet(marsCoord.Value), Is.True);
            Assert.That(marsSession.CountSettlements(SettlementStage.PioneerCamp), Is.EqualTo(1));
            Assert.That(campaign.CalculateCombinedTurnYield().TotalPlanetary, Is.GreaterThan(0));
            Assert.That(campaign.TryBuildSpaceport(), Is.True);
            Assert.That(campaign.HomeStarSystemSession.HasSpaceport, Is.True);
            int marsTurnBefore = marsSession.TurnNumber;
            campaign.EndTurn();
            Assert.That(marsSession.TurnNumber, Is.EqualTo(marsTurnBefore + 1));

            // Selecting Moon creates Moon surface on demand; Home Earth direct TryGetOrCreatePlanetSurface is guarded.
            Assert.That(campaign.TrySelectPlanet(moonCoord), Is.True);
            Assert.That(campaign.ActivePlanetDescriptor.Name, Is.EqualTo("Luna"));
            Assert.That(campaign.TrySelectPlanet(moonCoord), Is.True);
            Assert.That(campaign.HomeStarSystemSession.TryGetOrCreatePlanetSurface(earthCoord, out _), Is.False);
            Assert.That(campaign.TrySelectPlanet(campaign.HomeStarSystemSession.Map.SunCoord), Is.False);
            Assert.That(campaign.TrySelectPlanet(HexCoord.FromOffset(-1, -1)), Is.False);
        }
    }

    [Test]
    public void LandingColonyShipOnMarsPromotesExistingMarsSurfaceWithoutLosingSettlements()
    {
        var stockpile = new ResourceStockpile(food: 50, materials: 80, energy: 50, credits: 100, fusionFuel: 20);
        var campaign = new MultiScaleCampaignSession(WorldSeed.Default, initialStockpile: stockpile, rivalCount: 0);
        HexCoord marsCoord = campaign.HomeStarSystemSession.Map.MarsCoord!.Value;

        // Settle on Mars first via test Settler.
        Assert.That(campaign.TrySelectPlanet(marsCoord), Is.True);
        PlanetTurnSession marsSession = campaign.ActivePlanetSession;
        Assert.That(marsSession.TrySettle(), Is.True);

        // Switch to Earth, settle, build Spaceport, launch ColonyShip, fly to Mars, and land.
        campaign.SwitchToHomePlanet();
        Assert.That(campaign.HomePlanetSession.TrySettle(), Is.True);
        Assert.That(campaign.TryBuildSpaceport(), Is.True);
        SpaceUnitState ship = campaign.LaunchColonyShip()!;

        HexPathResult path = SpacePathfinder.FindPath(
            campaign.StarSystemDimensions,
            campaign.HomeStarSystemSession.Map.Objects,
            ship.Position,
            marsCoord,
            campaign.StarSystemDimensions.TotalTiles);
        Assert.That(path.IsReachable, Is.True);
        Assert.That(campaign.HomeStarSystemSession.TryMoveUnitAlongPath(ship.Id, path.Steps), Is.True);
        Assert.That(campaign.TryLandColonyShip(ship.Id, out ColonizedBody? marsColony), Is.True);
        Assert.That(marsColony, Is.Not.Null);
        Assert.That(marsColony!.Session, Is.SameAs(marsSession));
        Assert.That(marsColony.Session.CountSettlements(SettlementStage.PioneerCamp), Is.EqualTo(1));
    }

    [Test]
    public void GalaxyContextSelectionMaterializesOuterStarSystemsWithMultipleSunsAndRevealsAllSuns()
    {
        var campaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            new HexMapDimensions(22, 14, wrapsEastWest: true),
            new HexMapDimensions(16, 12, wrapsEastWest: false),
            new HexMapDimensions(24, 18, wrapsEastWest: false),
            rivalCount: 0);

        // Reveal the entire galaxy on a test copy? Find a StarSystem in the Turn-1 visible halo (or reveal via probe).
        StarSystem? trinaryOrBinary = campaign.Universe.StarSystems.FirstOrDefault(s => !s.IsHomeSystem && s.Suns.Count >= 2);
        Assert.That(trinaryOrBinary, Is.Not.Null);

        // Reveal the target outer system in Galaxy Fog (as a probe scouting would).
        campaign.GalaxySession.Fog.RevealRadius(trinaryOrBinary!.Coord, 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => StarSystemGenerator.GenerateOuterSystem(campaign.StarSystemDimensions, WorldSeed.Default, null!));

            Assert.That(campaign.TrySelectStarSystem(trinaryOrBinary.Coord), Is.True);
            Assert.That(campaign.ActiveStarSystemCoord, Is.EqualTo(trinaryOrBinary.Coord));
            Assert.That(campaign.ActiveStarSystemSession.Map.SunCoords, Has.Count.EqualTo(trinaryOrBinary.Suns.Count));
            Assert.That(trinaryOrBinary.SpatialMap, Is.SameAs(campaign.ActiveStarSystemSession.Map));

            foreach (Sun sun in trinaryOrBinary.Suns)
            {
                Assert.That(campaign.ActiveStarSystemSession.Map.GetObject(sun.Coord), Is.EqualTo(SpaceObjectKind.Sun));
                Assert.That(campaign.ActiveStarSystemSession.Fog.GetVisibility(sun.Coord), Is.EqualTo(VisibilityState.Visible));
            }

            // Selecting an outer revealed planet inside that outer system initializes a playable surface named Inner World.
            HexCoord innerWorldCoord = campaign.ActiveStarSystemSession.Map.EarthCoord;
            Assert.That(campaign.TrySelectPlanet(innerWorldCoord), Is.True);
            Assert.That(campaign.ActivePlanetDescriptor.Name, Is.EqualTo("Inner World"));
            Assert.That(campaign.ActivePlanetSession.Settler.IsAlive, Is.True);

            // Re-entering Sol and returning to the outer system restores the previously visited outer planet surface.
            Assert.That(campaign.TrySelectStarSystem(campaign.GalaxySession.Map.HomeSystemCoord), Is.True);
            Assert.That(campaign.IsOnHomePlanet, Is.True);
            Assert.That(campaign.TrySelectStarSystem(trinaryOrBinary.Coord), Is.True);
            Assert.That(campaign.ActivePlanetDescriptor.Name, Is.EqualTo("Inner World"));

            // Empty/unexplored/out-of-bounds Galaxy targets return false cleanly.
            Assert.That(campaign.TrySelectStarSystem(HexCoord.FromOffset(-1, -1)), Is.False);
            Assert.That(campaign.TrySelectStarSystem(HexCoord.FromOffset(0, 0)), Is.False);

            // Empty explicit sun list falls back safely to primary sun.
            StarSystemMap fallbackSys = StarSystemGenerator.GenerateOuterSystem(campaign.StarSystemDimensions, WorldSeed.Default, []);
            Assert.That(fallbackSys.SunCoords, Has.Count.EqualTo(1));
        }
    }
}
