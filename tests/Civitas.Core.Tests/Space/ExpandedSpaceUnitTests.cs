using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Space;

[TestFixture]
internal sealed class ExpandedSpaceUnitTests
{
    private static StarSystemTurnSession CreateSystemWithBeltAndDeposit(
        out HexCoord beltCoord,
        out HexCoord depositOnlyCoord,
        out HexCoord sunCoord,
        out ResourceStockpile stockpile)
    {
        var dims = new HexMapDimensions(9, 7, wrapsEastWest: false);
        var objects = new SpaceObjectKind[dims.TotalTiles];
        Array.Fill(objects, SpaceObjectKind.Empty);

        sunCoord = HexCoord.FromOffset(1, 3);
        HexCoord earthCoord = HexCoord.FromOffset(3, 3);
        HexCoord moonCoord = HexCoord.FromOffset(4, 3);
        beltCoord = HexCoord.FromOffset(5, 3);
        depositOnlyCoord = HexCoord.FromOffset(6, 3);

        objects[(3 * dims.Width) + 1] = SpaceObjectKind.Sun;
        objects[(3 * dims.Width) + 3] = SpaceObjectKind.Earth;
        objects[(3 * dims.Width) + 4] = SpaceObjectKind.Moon;
        objects[(3 * dims.Width) + 5] = SpaceObjectKind.AsteroidBelt;

        var deposits = new TileResourceDeposit?[dims.TotalTiles];
        deposits[(3 * dims.Width) + 6] = new TileResourceDeposit(ResourceKind.SpaceMetals, 2, requiresSpaceport: true, flavor: ResourceDepositFlavor.TitaniumAsteroids);

        var map = new StarSystemMap(
            dims,
            new WorldSeed(1234UL),
            objects,
            deposits,
            new FogGrid(dims),
            sunCoord,
            earthCoord,
            moonCoord,
            [new PlanetDescriptor(0, "Earth", PlanetKind.EarthLike, earthCoord, new WorldSeed(99UL), UseEarthTemplate: true)]);
        stockpile = new ResourceStockpile(food: 50, materials: 100, energy: 100, credits: 150, fusionFuel: 20);
        return new StarSystemTurnSession(map, stockpile: stockpile, hasSpaceport: true);
    }

    [Test]
    public void SpaceUnitCatalogSpecsCostsAndDisplayNamesCoverSensorBuoyAndMiningVessel()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(SpaceUnitKind.SensorBuoy.GetDefaultMaxMovementPoints(), Is.EqualTo(2));
            Assert.That(SpaceUnitKind.MiningVessel.GetDefaultMaxMovementPoints(), Is.EqualTo(4));
            Assert.That(SpaceUnitKind.SensorBuoy.GetDefaultVisionRadius(), Is.EqualTo(4));
            Assert.That(SpaceUnitKind.MiningVessel.GetDefaultVisionRadius(), Is.EqualTo(2));
            Assert.That(SpaceUnitKind.SensorBuoy.GetLaunchCost(), Is.EqualTo(SpaceUnitCostsAndSpecs.SensorBuoyLaunchCost));
            Assert.That(SpaceUnitKind.MiningVessel.GetLaunchCost(), Is.EqualTo(SpaceUnitCostsAndSpecs.MiningVesselLaunchCost));
            Assert.That(SpaceUnitKind.SensorBuoy.GetDisplayName(), Is.EqualTo("Sensor Buoy"));
            Assert.That(SpaceUnitKind.MiningVessel.GetDisplayName(), Is.EqualTo("Mining Vessel"));
        }
    }

    [Test]
    public void SensorBuoyDeploysLocksMovementAndExpandsDeepSpaceVisionInStarSystemAndGalaxy()
    {
        StarSystemTurnSession sysSession = CreateSystemWithBeltAndDeposit(out HexCoord beltCoord, out _, out HexCoord sunCoord, out ResourceStockpile stockpile);

        SpaceUnitState? buoy = sysSession.LaunchSensorBuoy(stockpile);
        Assert.That(buoy, Is.Not.Null);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(buoy!.Kind, Is.EqualTo(SpaceUnitKind.SensorBuoy));
            Assert.That(buoy.VisionRadius, Is.EqualTo(4));
            Assert.That(buoy.IsDeployed, Is.False);
            Assert.That(sysSession.CanDeploySensorBuoy(buoy.Id), Is.True);
            Assert.That(sysSession.TryMoveUnit(buoy.Id, beltCoord), Is.True);
        }

        Assert.That(sysSession.TryDeploySensorBuoy(buoy.Id), Is.True);
        Assert.That(sysSession.TryGetUnit(buoy.Id, out SpaceUnitState? deployed), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(deployed!.IsDeployed, Is.True);
            Assert.That(deployed.MovementPoints, Is.Zero);
            Assert.That(deployed.VisionRadius, Is.EqualTo(6));
            Assert.That(sysSession.CanDeploySensorBuoy(buoy.Id), Is.False);
            Assert.That(sysSession.TryDeploySensorBuoy(buoy.Id), Is.False);
            Assert.That(sysSession.GetValidMoveTargets(buoy.Id), Is.Empty);
            Assert.That(sysSession.TryMoveUnit(buoy.Id, HexCoord.FromOffset(6, 3)), Is.False);
            Assert.That(sysSession.TryMoveUnitAlongPath(buoy.Id, [HexCoord.FromOffset(6, 3)]), Is.False);
            Assert.That(sysSession.Fog.GetVisibility(HexCoord.FromOffset(8, 3)), Is.EqualTo(VisibilityState.Visible));
        }

        // Deployed buoy stays anchored at 0 MP across EndTurn.
        sysSession.EndTurn();
        Assert.That(sysSession.TryGetUnit(buoy.Id, out SpaceUnitState? afterTurn), Is.True);
        Assert.That(afterTurn!.MovementPoints, Is.Zero);
        Assert.That(afterTurn.IsDeployed, Is.True);

        // Toolbox placement & deployment on GalaxyTurnSession.
        var galDims = new HexMapDimensions(7, 5, wrapsEastWest: false);
        GalaxyMap galMap = GalaxyGenerator.Generate(galDims, new WorldSeed(777UL));
        var galSession = new GalaxyTurnSession(galMap);
        HexCoord galEmpty = HexCoord.FromOffset(0, 0);
        Assert.That(galSession.TryPlaceOrReplaceToolboxUnit(SpaceUnitKind.SensorBuoy, galEmpty, out SpaceUnitState? galBuoy), Is.True);
        Assert.That(galSession.CanDeploySensorBuoy(galBuoy!.Id), Is.True);
        Assert.That(galSession.TryDeploySensorBuoy(galBuoy.Id), Is.True);
        Assert.That(galSession.TryGetUnit(galBuoy.Id, out SpaceUnitState? galDeployed), Is.True);
        Assert.That(galDeployed!.IsDeployed, Is.True);

        // Impassable Sun rejects toolbox placement.
        Assert.That(sysSession.TryPlaceOrReplaceToolboxUnit(SpaceUnitKind.SensorBuoy, sunCoord, out _), Is.False);
    }

    [Test]
    public void MiningVesselExtractsYieldsFromAsteroidBeltsAndSpaceDeposits()
    {
        StarSystemTurnSession sysSession = CreateSystemWithBeltAndDeposit(out HexCoord beltCoord, out HexCoord depositOnlyCoord, out _, out ResourceStockpile stockpile);

        SpaceUnitState? miner = sysSession.LaunchMiningVessel(stockpile);
        Assert.That(miner, Is.Not.Null);
        Assert.That(sysSession.CanDeploySensorBuoy(miner!.Id), Is.False);

        // At Earth (no belt or deposit), MiningVessel adds 0 extraction yield.
        Assert.That(sysSession.CalculateMiningVesselYield(), Is.EqualTo(ResourceYield.Zero));

        // Move onto AsteroidBelt -> +2 SpaceMetals, +1 Materials, +1 Exotics.
        Assert.That(sysSession.TryMoveUnit(miner.Id, beltCoord), Is.True);
        Assert.That(sysSession.CalculateMiningVesselYield(), Is.EqualTo(new ResourceYield(materials: 1, spaceMetals: 2, exotics: 1)));

        int metalsBefore = stockpile.Get(ResourceKind.SpaceMetals);
        int exoticsBefore = stockpile.Get(ResourceKind.Exotics);
        sysSession.EndTurn();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(stockpile.Get(ResourceKind.SpaceMetals), Is.GreaterThanOrEqualTo(metalsBefore + 2));
            Assert.That(stockpile.Get(ResourceKind.Exotics), Is.GreaterThanOrEqualTo(exoticsBefore + 1));
        }

        // Move onto a non-asteroid resource deposit -> +1 SpaceMetals, +1 Materials.
        Assert.That(sysSession.TryMoveUnit(miner.Id, depositOnlyCoord), Is.True);
        Assert.That(sysSession.CalculateMiningVesselYield(), Is.EqualTo(new ResourceYield(materials: 1, spaceMetals: 1)));
    }

    [Test]
    public void MultiScaleCampaignLaunchesNewSpaceUnitsWhenUnlockedAndRestoresSpaceUnits()
    {
        var campaign = new MultiScaleCampaignSession(
            new WorldSeed(20260401UL),
            new HexMapDimensions(16, 10, wrapsEastWest: true),
            new HexMapDimensions(9, 7, wrapsEastWest: false),
            new HexMapDimensions(7, 5, wrapsEastWest: false),
            new ResourceStockpile(food: 50, materials: 100, energy: 100, credits: 250, fusionFuel: 20));

        // Build spaceport on Earth.
        Assert.That(campaign.HomePlanetSession.TrySettle(), Is.True);
        Assert.That(campaign.TryBuildSpaceport(), Is.True);

        // Launch SensorBuoy & MiningVessel via MultiScaleCampaignSession facade.
        SpaceUnitState? buoy = campaign.LaunchSensorBuoy();
        SpaceUnitState? miner = campaign.LaunchMiningVessel();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(buoy, Is.Not.Null);
            Assert.That(miner, Is.Not.Null);
            Assert.That(campaign.HomeStarSystemSession.Units, Has.Count.EqualTo(2));
        }

        // RestoreUnits replaces units & guards duplicates.
        Assert.Throws<ArgumentException>(() => campaign.HomeStarSystemSession.RestoreUnits([buoy!, buoy!]));
        campaign.HomeStarSystemSession.RestoreUnits([buoy!.WithDeployed(), miner!]);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(campaign.HomeStarSystemSession.TryGetUnit(buoy.Id, out SpaceUnitState? restoredBuoy), Is.True);
            Assert.That(restoredBuoy!.IsDeployed, Is.True);
            Assert.That(restoredBuoy.MovementPoints, Is.Zero);
        }

        // Deployed SensorBuoy cannot transit JumpGate, enter star systems from Galaxy, or enable AutoExplore.
        HexCoord? gateCoord = campaign.HomeStarSystemSession.FindJumpGateCoord();
        Assert.That(gateCoord.HasValue, Is.True);
        Assert.That(campaign.HomeStarSystemSession.TryPlaceOrReplaceToolboxUnit(SpaceUnitKind.SensorBuoy, gateCoord!.Value, out SpaceUnitState? gateBuoy), Is.True);
        Assert.That(campaign.HomeStarSystemSession.TryDeploySensorBuoy(gateBuoy!.Id), Is.True);
        Assert.That(campaign.HomeStarSystemSession.TryGetUnit(gateBuoy.Id, out SpaceUnitState? deployedGateBuoy), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(campaign.HomeStarSystemSession.TrySetAutoExplore(gateBuoy.Id, true), Is.False);
            Assert.That(campaign.TryTransitJumpGateToGalaxy(gateBuoy.Id, out _), Is.False);
            Assert.That(campaign.HomeStarSystemSession.EnumerateMaterializedPlanetSurfaces().Any(), Is.True);
            Assert.Throws<ArgumentException>(() => campaign.GalaxySession.EnterUnitFromJumpGate(deployedGateBuoy!));
        }

        HexCoord galSystemCoord = campaign.GalaxySession.Map.HomeSystemCoord;
        Assert.That(campaign.GalaxySession.TryPlaceOrReplaceToolboxUnit(SpaceUnitKind.SensorBuoy, galSystemCoord, out SpaceUnitState? galBuoy), Is.True);
        Assert.That(campaign.GalaxySession.TryDeploySensorBuoy(galBuoy!.Id), Is.True);
        Assert.That(campaign.TryEnterStarSystemFromGalaxy(galBuoy.Id, out _), Is.False);
        campaign.GalaxySession.RestoreUnits([galBuoy]);
        Assert.That(campaign.GalaxySession.Units, Has.Count.EqualTo(1));

        // Toolbox replace on a stacked hex replaces only one unit, keeping stacked partners intact.
        Assert.That(campaign.HomeStarSystemSession.TryPlaceOrReplaceToolboxUnit(SpaceUnitKind.MiningVessel, gateCoord.Value, out SpaceUnitState? stackedMiner), Is.True);
        Assert.That(stackedMiner, Is.Not.Null);
        Assert.That(campaign.HomeStarSystemSession.Units.Count(u => u.Position == gateCoord.Value), Is.EqualTo(1));
        Assert.That(campaign.HomeStarSystemSession.LaunchSpaceProbe(campaign.EmpireStockpile), Is.Not.Null);
        HexCoord earthCoord = campaign.HomeStarSystemSession.Map.EarthCoord;
        int earthUnitsBefore = campaign.HomeStarSystemSession.Units.Count(u => u.Position == earthCoord);
        Assert.That(earthUnitsBefore, Is.GreaterThanOrEqualTo(2));
        Assert.That(campaign.HomeStarSystemSession.TryPlaceOrReplaceToolboxUnit(SpaceUnitKind.SensorBuoy, earthCoord, out _), Is.True);
        Assert.That(campaign.HomeStarSystemSession.Units.Count(u => u.Position == earthCoord), Is.EqualTo(earthUnitsBefore));

        // Custom catalog omitting space unit defs falls back cleanly without throwing.
        var minimalCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            GameContentCatalog.Default.Units.Where(u => !u.SpaceUnitType.HasValue),
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            GameContentCatalog.Default.PlanetArchetypes);
        var minimalCampaign = new MultiScaleCampaignSession(
            new WorldSeed(20260402UL),
            new HexMapDimensions(16, 10, wrapsEastWest: true),
            new HexMapDimensions(9, 7, wrapsEastWest: false),
            new HexMapDimensions(7, 5, wrapsEastWest: false),
            new ResourceStockpile(food: 50, materials: 100, energy: 100, credits: 250, fusionFuel: 20),
            contentCatalog: minimalCatalog);
        Assert.That(minimalCampaign.HomePlanetSession.TrySettle(), Is.True);
        Assert.That(minimalCampaign.TryBuildSpaceport(), Is.True);
        foreach (SpaceUnitKind kind in Enum.GetValues<SpaceUnitKind>())
        {
            _ = minimalCampaign.CanLaunchSpaceUnit(kind);
        }
    }
}
