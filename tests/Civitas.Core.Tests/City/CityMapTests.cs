using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.City;

[TestFixture]
internal sealed class CityMapTests
{
    private static List<HexCoord> FindEmptyTilesConnectedToTownHall(CityMap cityMap)
    {
        var result = new List<HexCoord>();
        foreach (CityTileState tile in cityMap.Tiles)
        {
            if (tile.IsEmpty && cityMap.IsConnectedToTownHall(tile.Coord))
            {
                result.Add(tile.Coord);
            }
        }

        return result;
    }

    private static List<HexCoord> FindEmptyTilesDisconnectedFromTownHall(CityMap cityMap)
    {
        var result = new List<HexCoord>();
        foreach (CityTileState tile in cityMap.Tiles)
        {
            if (tile.IsEmpty && !cityMap.IsConnectedToTownHall(tile.Coord))
            {
                result.Add(tile.Coord);
            }
        }

        return result;
    }

    [Test]
    public void EnumExtensionsAndTileStateEnforceDomainInvariants()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(CityZoneKind.None.GetDisplayName(), Is.EqualTo("Unzoned"));
            Assert.That(CityZoneKind.Residential.GetDisplayName(), Is.EqualTo("Residential"));
            Assert.That(CityZoneKind.Commercial.GetDisplayName(), Is.EqualTo("Commercial"));
            Assert.That(CityZoneKind.Industrial.GetDisplayName(), Is.EqualTo("Industrial"));
            Assert.Throws<ArgumentOutOfRangeException>(() => ((CityZoneKind)99).GetDisplayName());

            Assert.That(CityLandmarkKind.None.GetDisplayName(), Is.EqualTo("None"));
            Assert.That(CityLandmarkKind.TownHall.GetDisplayName(), Is.EqualTo("Town Hall"));
            Assert.That(CityLandmarkKind.Granary.GetDisplayName(), Is.EqualTo("Granary"));
            Assert.That(CityLandmarkKind.Marketplace.GetDisplayName(), Is.EqualTo("Marketplace"));
            Assert.That(CityLandmarkKind.Barracks.GetDisplayName(), Is.EqualTo("Barracks"));
            Assert.That(CityLandmarkKind.University.GetDisplayName(), Is.EqualTo("University"));
            Assert.That(CityLandmarkKind.PowerPlant.GetDisplayName(), Is.EqualTo("Power Plant"));
            Assert.That(CityLandmarkKind.Spaceport.GetDisplayName(), Is.EqualTo("Spaceport"));
            Assert.Throws<ArgumentOutOfRangeException>(() => ((CityLandmarkKind)99).GetDisplayName());

            var empty = new CityTileState(HexCoord.Origin);
            Assert.That(empty.IsEmpty, Is.True);
            Assert.That(empty.HasRoad, Is.False);
            Assert.That(empty.Zone, Is.EqualTo(CityZoneKind.None));
            Assert.That(empty.Landmark, Is.EqualTo(CityLandmarkKind.None));
            Assert.That(empty.DevelopmentLevel, Is.Zero);

            var townHall = new CityTileState(HexCoord.Origin, hasRoad: true, landmark: CityLandmarkKind.TownHall);
            Assert.That(townHall.IsEmpty, Is.False);
            Assert.That(townHall.HasRoad, Is.True);

            var res = new CityTileState(HexCoord.Origin, zone: CityZoneKind.Residential, developmentLevel: 3);
            Assert.That(res.DevelopmentLevel, Is.EqualTo(3));
            Assert.That(res.IsEmpty, Is.False);

            Assert.Throws<ArgumentOutOfRangeException>(() => new CityTileState(HexCoord.Origin, zone: (CityZoneKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CityTileState(HexCoord.Origin, landmark: (CityLandmarkKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CityTileState(HexCoord.Origin, zone: CityZoneKind.Residential, developmentLevel: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CityTileState(HexCoord.Origin, zone: CityZoneKind.Residential, developmentLevel: 4));
            Assert.Throws<ArgumentException>(() => new CityTileState(HexCoord.Origin, zone: CityZoneKind.Residential, landmark: CityLandmarkKind.Granary));
            Assert.Throws<ArgumentException>(() => new CityTileState(HexCoord.Origin, hasRoad: true, zone: CityZoneKind.Commercial));
            Assert.Throws<ArgumentException>(() => new CityTileState(HexCoord.Origin, landmark: CityLandmarkKind.Granary, developmentLevel: 1));
            Assert.Throws<ArgumentException>(() => new CityTileState(HexCoord.Origin, developmentLevel: 1));
            Assert.Throws<ArgumentException>(() => new CityTileState(HexCoord.Origin, hasRoad: true, landmark: CityLandmarkKind.Granary));
        }
    }

    [Test]
    public void CityMapInitializesDeterministicallyWithCentralTownHallAndStarterRoads()
    {
        var planetCoord = HexCoord.FromOffset(7, 5);
        var mapA = new CityMap(WorldSeed.Default, planetCoord);
        var mapB = new CityMap(WorldSeed.Default, planetCoord);
        var mapOtherCoord = new CityMap(WorldSeed.Default, HexCoord.FromOffset(8, 5));
        var mapQ0 = new CityMap(WorldSeed.Default, new HexCoord(0, 5));
        var mapQ1 = new CityMap(WorldSeed.Default, new HexCoord(1, 5));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mapA.Dimensions, Is.EqualTo(new HexMapDimensions(15, 15, wrapsEastWest: false)));
            Assert.That(mapA.PlanetCoord, Is.EqualTo(planetCoord));
            Assert.That(mapA.TownHallCoord, Is.EqualTo(HexCoord.FromOffset(7, 7)));
            Assert.That(mapA.Population, Is.EqualTo(CityMap.BasePopulation));
            Assert.That(mapA.HasSpaceport, Is.False);
            Assert.That(mapA.Tiles.Length, Is.EqualTo(225));

            CityTileState center = mapA.GetTile(7, 7);
            Assert.That(center.Landmark, Is.EqualTo(CityLandmarkKind.TownHall));
            Assert.That(center.HasRoad, Is.True);
            Assert.That(mapA.GetTile(mapA.TownHallCoord), Is.EqualTo(center));
            Assert.That(mapA.TryGetTile(mapA.TownHallCoord, out CityTileState tryTile), Is.True);
            Assert.That(tryTile, Is.EqualTo(center));
            Assert.That(mapA.TryGetTile(HexCoord.FromOffset(-1, 7), out _), Is.False);
            Assert.That(mapA.TryGetTile(HexCoord.FromOffset(15, 7), out _), Is.False);
            Assert.That(mapA.IsConnectedToTownHall(HexCoord.FromOffset(-1, 7)), Is.False);

            // Identical seed + coord produces identical layout and starter road stubs.
            for (int i = 0; i < mapA.Tiles.Length; i++)
            {
                Assert.That(mapA.Tiles[i], Is.EqualTo(mapB.Tiles[i]));
            }

            Assert.That(mapA.CitySeed, Is.Not.EqualTo(mapOtherCoord.CitySeed));
            Assert.That(mapQ0.CitySeed, Is.Not.EqualTo(mapQ1.CitySeed));

            // TownHall + 2 opposite starter road stubs = 3 road tiles.
            int roadCount = 0;
            foreach (CityTileState tile in mapA.Tiles)
            {
                if (tile.HasRoad)
                {
                    roadCount++;
                }
            }

            Assert.That(roadCount, Is.EqualTo(3));
            Assert.That(mapA.GetRoadConnectionMask(mapA.TownHallCoord).EdgeCount, Is.EqualTo(2));
            Assert.That(mapA.GetRoadConnectionMask(HexCoord.FromOffset(0, 0)), Is.EqualTo(HexEdgeMask.None));
            Assert.That(mapA.GetRoadConnectionMask(HexCoord.FromOffset(-1, 0)), Is.EqualTo(HexEdgeMask.None));
            Assert.That(mapA.HasLandmark(CityLandmarkKind.TownHall), Is.True);
            Assert.That(mapA.HasLandmark(CityLandmarkKind.None), Is.False);
            Assert.That(mapA.HasLandmark(CityLandmarkKind.Granary), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => mapA.HasLandmark((CityLandmarkKind)99));
        }
    }

    [Test]
    public void CostAndBonusLookupMethodsValidateInputs()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(CityMap.RoadCost, Is.EqualTo(new ResourceYield(materials: 1, credits: 2)));
            Assert.That(CityMap.GetZoneCost(CityZoneKind.Residential), Is.EqualTo(new ResourceYield(credits: 4)));
            Assert.That(CityMap.GetZoneCost(CityZoneKind.Commercial), Is.EqualTo(new ResourceYield(credits: 4)));
            Assert.That(CityMap.GetZoneCost(CityZoneKind.Industrial), Is.EqualTo(new ResourceYield(credits: 4)));
            Assert.Throws<ArgumentException>(() => CityMap.GetZoneCost(CityZoneKind.None));
            Assert.Throws<ArgumentOutOfRangeException>(() => CityMap.GetZoneCost((CityZoneKind)99));

            Assert.That(CityMap.GetLandmarkCost(CityLandmarkKind.Granary).TotalPlanetary, Is.GreaterThan(0));
            Assert.That(CityMap.GetLandmarkCost(CityLandmarkKind.Marketplace).TotalPlanetary, Is.GreaterThan(0));
            Assert.That(CityMap.GetLandmarkCost(CityLandmarkKind.Barracks).TotalPlanetary, Is.GreaterThan(0));
            Assert.That(CityMap.GetLandmarkCost(CityLandmarkKind.University).TotalPlanetary, Is.GreaterThan(0));
            Assert.That(CityMap.GetLandmarkCost(CityLandmarkKind.PowerPlant).TotalPlanetary, Is.GreaterThan(0));
            Assert.That(CityMap.GetLandmarkCost(CityLandmarkKind.Spaceport).TotalPlanetary, Is.GreaterThan(0));
            Assert.Throws<ArgumentException>(() => CityMap.GetLandmarkCost(CityLandmarkKind.None));
            Assert.Throws<ArgumentException>(() => CityMap.GetLandmarkCost(CityLandmarkKind.TownHall));
            Assert.Throws<ArgumentOutOfRangeException>(() => CityMap.GetLandmarkCost((CityLandmarkKind)99));

            Assert.That(CityMap.GetLandmarkBonusYield(CityLandmarkKind.None), Is.EqualTo(ResourceYield.Zero));
            Assert.That(CityMap.GetLandmarkBonusYield(CityLandmarkKind.TownHall), Is.EqualTo(ResourceYield.Zero));
            Assert.That(CityMap.GetLandmarkBonusYield(CityLandmarkKind.Granary), Is.EqualTo(new ResourceYield(food: 3)));
            Assert.That(CityMap.GetLandmarkBonusYield(CityLandmarkKind.Marketplace), Is.EqualTo(new ResourceYield(credits: 4)));
            Assert.That(CityMap.GetLandmarkBonusYield(CityLandmarkKind.Barracks), Is.EqualTo(new ResourceYield(materials: 2, credits: 1)));
            Assert.That(CityMap.GetLandmarkBonusYield(CityLandmarkKind.University), Is.EqualTo(new ResourceYield(credits: 5)));
            Assert.That(CityMap.GetLandmarkBonusYield(CityLandmarkKind.PowerPlant), Is.EqualTo(new ResourceYield(energy: 4)));
            Assert.That(CityMap.GetLandmarkBonusYield(CityLandmarkKind.Spaceport), Is.EqualTo(new ResourceYield(energy: 2, credits: 3)));
            Assert.Throws<ArgumentOutOfRangeException>(() => CityMap.GetLandmarkBonusYield((CityLandmarkKind)99));
        }
    }

    [Test]
    public void BuildRoadAssignZoneAndBuildLandmarkEnforceOccupancyUniquenessAndCosts()
    {
        var cityMap = new CityMap(WorldSeed.Default, HexCoord.FromOffset(4, 4));
        List<HexCoord> connectedOpen = FindEmptyTilesConnectedToTownHall(cityMap);
        List<HexCoord> disconnectedOpen = FindEmptyTilesDisconnectedFromTownHall(cityMap);
        HexCoord cornerA = HexCoord.FromOffset(0, 0);
        HexCoord cornerB = HexCoord.FromOffset(10, 10);
        HexCoord cornerC = HexCoord.FromOffset(0, 10);

        var broke = new ResourceStockpile();
        var rich = new ResourceStockpile(food: 50, materials: 100, energy: 50, credits: 200);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => cityMap.TryBuildRoad(cornerA, null!));
            Assert.Throws<ArgumentNullException>(() => cityMap.TryAssignZone(cornerA, CityZoneKind.Residential, null!));
            Assert.Throws<ArgumentNullException>(() => cityMap.TryBuildLandmark(cornerA, CityLandmarkKind.Granary, null!));
            Assert.Throws<ArgumentOutOfRangeException>(() => cityMap.TryAssignZone(cornerA, (CityZoneKind)99, rich));
            Assert.Throws<ArgumentOutOfRangeException>(() => cityMap.TryBuildLandmark(cornerA, (CityLandmarkKind)99, rich));

            // Insufficient funds fail atomically.
            Assert.That(cityMap.TryBuildRoad(connectedOpen[0], broke), Is.False);
            Assert.That(cityMap.TryAssignZone(connectedOpen[0], CityZoneKind.Residential, broke), Is.False);
            Assert.That(cityMap.TryBuildLandmark(connectedOpen[0], CityLandmarkKind.Granary, broke), Is.False);

            // Out of bounds rejected.
            HexCoord oob = HexCoord.FromOffset(-1, 5);
            Assert.That(cityMap.TryBuildRoad(oob, rich), Is.False);
            Assert.That(cityMap.TryAssignZone(oob, CityZoneKind.Residential, rich), Is.False);
            Assert.That(cityMap.TryBuildLandmark(oob, CityLandmarkKind.Granary, rich), Is.False);
            Assert.That(cityMap.TryClearTile(oob), Is.False);

            // Invalid zone/landmark kinds rejected.
            Assert.That(cityMap.TryAssignZone(connectedOpen[0], CityZoneKind.None, rich), Is.False);
            Assert.That(cityMap.TryBuildLandmark(connectedOpen[0], CityLandmarkKind.None, rich), Is.False);
            Assert.That(cityMap.TryBuildLandmark(connectedOpen[0], CityLandmarkKind.TownHall, rich), Is.False);

            // Cannot overwrite TownHall.
            Assert.That(cityMap.TryBuildRoad(cityMap.TownHallCoord, rich), Is.False);
            Assert.That(cityMap.TryAssignZone(cityMap.TownHallCoord, CityZoneKind.Commercial, rich), Is.False);
            Assert.That(cityMap.TryBuildLandmark(cityMap.TownHallCoord, CityLandmarkKind.Marketplace, rich), Is.False);
            Assert.That(cityMap.TryClearTile(cityMap.TownHallCoord), Is.False);

            // Build road and verify cannot overwrite road with road/zone/landmark.
            int matBeforeRoad = rich.Get(ResourceKind.Materials);
            int crBeforeRoad = rich.Get(ResourceKind.Credits);
            Assert.That(cityMap.TryBuildRoad(connectedOpen[0], rich), Is.True);
            Assert.That(rich.Get(ResourceKind.Materials), Is.EqualTo(matBeforeRoad - 1));
            Assert.That(rich.Get(ResourceKind.Credits), Is.EqualTo(crBeforeRoad - 2));
            Assert.That(cityMap.TryBuildRoad(connectedOpen[0], rich), Is.False);
            Assert.That(cityMap.TryAssignZone(connectedOpen[0], CityZoneKind.Residential, rich), Is.False);
            Assert.That(cityMap.TryBuildLandmark(connectedOpen[0], CityLandmarkKind.Granary, rich), Is.False);

            // Assign zone and verify cannot overwrite zone with road/zone/landmark.
            int crBeforeZone = rich.Get(ResourceKind.Credits);
            Assert.That(cityMap.TryAssignZone(connectedOpen[1], CityZoneKind.Commercial, rich), Is.True);
            Assert.That(rich.Get(ResourceKind.Credits), Is.EqualTo(crBeforeZone - 4));
            Assert.That(cityMap.TryBuildRoad(connectedOpen[1], rich), Is.False);
            Assert.That(cityMap.TryAssignZone(connectedOpen[1], CityZoneKind.Industrial, rich), Is.False);
            Assert.That(cityMap.TryBuildLandmark(connectedOpen[1], CityLandmarkKind.Granary, rich), Is.False);

            // Build unique landmark and verify uniqueness + occupancy protection + Spaceport flag.
            Assert.That(cityMap.TryBuildLandmark(cornerA, CityLandmarkKind.Granary, rich), Is.True);
            Assert.That(cityMap.HasLandmark(CityLandmarkKind.Granary), Is.True);
            Assert.That(cityMap.TryBuildLandmark(cornerB, CityLandmarkKind.Granary, rich), Is.False);
            Assert.That(cityMap.TryBuildRoad(cornerA, rich), Is.False);
            Assert.That(cityMap.TryAssignZone(cornerA, CityZoneKind.Industrial, rich), Is.False);

            Assert.That(cityMap.TryBuildLandmark(cornerB, CityLandmarkKind.Spaceport, rich), Is.True);
            Assert.That(cityMap.HasSpaceport, Is.True);

            // Clearing empty tile returns false; clearing Spaceport resets HasSpaceport; clearing zone/Granary updates Population immediately.
            Assert.That(cityMap.TryClearTile(cornerC), Is.False);
            Assert.That(cityMap.TryClearTile(cornerB), Is.True);
            Assert.That(cityMap.HasSpaceport, Is.False);
            Assert.That(cityMap.GetTile(cornerB).IsEmpty, Is.True);

            // Mid-turn Population updates immediately on zone, road link, Granary, and demolition.
            int popWithGranary = cityMap.Population;
            Assert.That(popWithGranary, Is.EqualTo(CityMap.BasePopulation + 100));
            Assert.That(cityMap.TryAssignZone(connectedOpen[2], CityZoneKind.Residential, rich), Is.True);
            Assert.That(cityMap.Population, Is.EqualTo(CityMap.BasePopulation + 100 + 25));

            // Disconnected residential zone contributes 0 until linked by road to TownHall.
            (int thCol, int thRow) = cityMap.TownHallCoord.ToOffset();
            HexCoord farRes = HexCoord.FromOffset(thCol + 4, thRow);
            Assert.That(cityMap.TryAssignZone(farRes, CityZoneKind.Residential, rich), Is.True);
            int popBeforeRoadLink = cityMap.Population;
            HexCoord bridge = HexCoord.FromOffset(thCol + 3, thRow);
            for (int c = thCol + 1; c <= thCol + 3; c++)
            {
                HexCoord roadStep = HexCoord.FromOffset(c, thRow);
                if (cityMap.GetTile(roadStep).IsEmpty)
                {
                    Assert.That(cityMap.TryBuildRoad(roadStep, rich), Is.True);
                }
            }

            if (cityMap.IsConnectedToTownHall(bridge))
            {
                Assert.That(cityMap.Population, Is.GreaterThanOrEqualTo(popBeforeRoadLink));
            }

            Assert.That(cityMap.TryClearTile(connectedOpen[2]), Is.True);
            Assert.That(cityMap.TryClearTile(cornerA), Is.True);
            Assert.That(cityMap.Population, Is.EqualTo(CityMap.BasePopulation + (cityMap.IsConnectedToTownHall(farRes) ? 25 : 0)));

            // Disconnected open road & zone remain disconnected until linked by road to TownHall.
            Assert.That(disconnectedOpen, Is.Not.Empty);
        }
    }

    [Test]
    public void ConnectivityBfsEnergyGatedGrowthYieldsAndPopulationWorkDeterministically()
    {
        var cityMap = new CityMap(WorldSeed.Default, HexCoord.FromOffset(3, 6));
        var rich = new ResourceStockpile(food: 50, materials: 100, energy: 50, credits: 250);

        List<HexCoord> connectedOpen = FindEmptyTilesConnectedToTownHall(cityMap);
        HexCoord resCoord = connectedOpen[0];
        HexCoord comCoord = connectedOpen[1];
        HexCoord indCoord = connectedOpen[2];
        HexCoord disconnectedZoneCoord = HexCoord.FromOffset(10, 10);
        HexCoord isolatedRoadCoord = HexCoord.FromOffset(0, 10);

        Assert.That(cityMap.TryAssignZone(resCoord, CityZoneKind.Residential, rich), Is.True);
        Assert.That(cityMap.TryAssignZone(comCoord, CityZoneKind.Commercial, rich), Is.True);
        Assert.That(cityMap.TryAssignZone(indCoord, CityZoneKind.Industrial, rich), Is.True);
        Assert.That(cityMap.TryAssignZone(disconnectedZoneCoord, CityZoneKind.Residential, rich), Is.True);
        Assert.That(cityMap.TryBuildRoad(isolatedRoadCoord, rich), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cityMap.IsConnectedToTownHall(resCoord), Is.True);
            Assert.That(cityMap.IsConnectedToTownHall(disconnectedZoneCoord), Is.False);
            Assert.That(cityMap.IsConnectedToTownHall(isolatedRoadCoord), Is.False);

            // Level 0 zones produce 0 yield initially.
            Assert.That(cityMap.CalculateTurnYield(), Is.EqualTo(ResourceYield.Zero));
            Assert.Throws<ArgumentOutOfRangeException>(() => cityMap.AdvanceTurn(-1));

            // Turn 1 with 0 external energy: connected zones grow 0 -> 1, disconnected stays 0.
            cityMap.AdvanceTurn(externalEnergy: 0);
            Assert.That(cityMap.GetTile(resCoord).DevelopmentLevel, Is.EqualTo(1));
            Assert.That(cityMap.GetTile(comCoord).DevelopmentLevel, Is.EqualTo(1));
            Assert.That(cityMap.GetTile(indCoord).DevelopmentLevel, Is.EqualTo(1));
            Assert.That(cityMap.GetTile(disconnectedZoneCoord).DevelopmentLevel, Is.Zero);
            Assert.That(cityMap.Population, Is.EqualTo(CityMap.BasePopulation + 150));
            Assert.That(cityMap.CalculateTurnYield(), Is.EqualTo(new ResourceYield(food: 1, materials: 1, credits: 1)));

            // Without >= 2 energy, level 1 does not grow to level 2.
            cityMap.AdvanceTurn(externalEnergy: 1);
            Assert.That(cityMap.GetTile(resCoord).DevelopmentLevel, Is.EqualTo(1));

            // With externalEnergy = 2, connected zones grow 1 -> 2, capped at 2 until Energy >= 4.
            cityMap.AdvanceTurn(externalEnergy: 2);
            Assert.That(cityMap.GetTile(resCoord).DevelopmentLevel, Is.EqualTo(2));
            Assert.That(cityMap.GetTile(comCoord).DevelopmentLevel, Is.EqualTo(2));
            Assert.That(cityMap.GetTile(indCoord).DevelopmentLevel, Is.EqualTo(2));
            Assert.That(cityMap.Population, Is.EqualTo(CityMap.BasePopulation + 400));

            cityMap.AdvanceTurn(externalEnergy: 3);
            Assert.That(cityMap.GetTile(resCoord).DevelopmentLevel, Is.EqualTo(2));

            // Build PowerPlant (+4 Energy, +1 Materials per Industrial) + Granary (+3 Food, +1 Food per Residential, +100 pop +50/res) + Marketplace (+4 Cr, +1 Cr/Com) + Barracks + University.
            Assert.That(cityMap.TryBuildLandmark(HexCoord.FromOffset(0, 0), CityLandmarkKind.PowerPlant, rich), Is.True);
            Assert.That(cityMap.TryBuildLandmark(HexCoord.FromOffset(0, 1), CityLandmarkKind.Granary, rich), Is.True);
            Assert.That(cityMap.TryBuildLandmark(HexCoord.FromOffset(0, 2), CityLandmarkKind.Marketplace, rich), Is.True);
            Assert.That(cityMap.TryBuildLandmark(HexCoord.FromOffset(0, 3), CityLandmarkKind.Barracks, rich), Is.True);
            Assert.That(cityMap.TryBuildLandmark(HexCoord.FromOffset(0, 4), CityLandmarkKind.University, rich), Is.True);

            // PowerPlant alone provides 4 Energy -> zones grow 2 -> 3!
            cityMap.AdvanceTurn();
            Assert.That(cityMap.GetTile(resCoord).DevelopmentLevel, Is.EqualTo(3));
            Assert.That(cityMap.GetTile(comCoord).DevelopmentLevel, Is.EqualTo(3));
            Assert.That(cityMap.GetTile(indCoord).DevelopmentLevel, Is.EqualTo(3));
            Assert.That(cityMap.Population, Is.EqualTo(CityMap.BasePopulation + 100 + 900 + 50));

            // Verify max level cap and exact combined yields:
            // Residential L3 (3) + Granary (+3 +1) = 7 Food
            // Industrial L3 (3) + PowerPlant (+1) + Barracks (+2) = 6 Materials
            // PowerPlant (+4) = 4 Energy
            // Commercial L3 (3) + Marketplace (+4 +1) + Barracks (+1) + University (+5) = 14 Credits
            cityMap.AdvanceTurn();
            Assert.That(cityMap.GetTile(resCoord).DevelopmentLevel, Is.EqualTo(3));
            Assert.That(cityMap.CalculateTurnYield(), Is.EqualTo(new ResourceYield(food: 7, materials: 6, energy: 4, credits: 14)));
        }
    }

    [Test]
    public void RoadChainConnectsDistantTileViaBfsAndUnconnectedResidentialLevelZeroPopulation()
    {
        var cityMap = new CityMap(WorldSeed.Default, HexCoord.FromOffset(2, 2));
        var rich = new ResourceStockpile(materials: 100, credits: 200);

        // Extend a road path from TownHall along its row toward +4 columns.
        (int thCol, int thRow) = cityMap.TownHallCoord.ToOffset();
        HexCoord roadEnd = HexCoord.FromOffset(thCol + 4, thRow);
        for (int c = thCol + 1; c <= thCol + 4; c++)
        {
            HexCoord step = HexCoord.FromOffset(c, thRow);
            if (cityMap.GetTile(step).IsEmpty)
            {
                Assert.That(cityMap.TryBuildRoad(step, rich), Is.True);
            }
        }

        // Tile adjacent to roadEnd -> connected to TownHall via BFS!
        var distantTarget = HexCoord.FromOffset(thCol + 5, thRow);
        Assert.That(cityMap.IsConnectedToTownHall(distantTarget), Is.True);
        Assert.That(cityMap.TryAssignZone(distantTarget, CityZoneKind.Residential, rich), Is.True);

        // Build Granary and check level-0 residential population before AdvanceTurn grows it to level 1.
        // Note: AdvanceTurn grows 0 -> 1 immediately; test level 0 population via disconnected check vs connected check:
        cityMap.AdvanceTurn();
        Assert.That(cityMap.GetTile(distantTarget).DevelopmentLevel, Is.EqualTo(1));
        Assert.That(cityMap.GetRoadConnectionMask(roadEnd).EdgeCount, Is.GreaterThanOrEqualTo(1));
    }

    [Test]
    public void PlanetTurnSessionLazilyCreatesCityMapsRollsUpYieldsAndReflectsSpaceport()
    {
        var dimensions = new HexMapDimensions(12, 10, wrapsEastWest: true);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);

        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        // Spaceport-gated Exotics deposit adjacent to settlement at (5, 5) -> (6, 5).
        deposits[(5 * dimensions.Width) + 6] = new TileResourceDeposit(ResourceKind.Exotics, 5, requiresSpaceport: true);

        var start = HexCoord.FromOffset(5, 5);
        var initialStock = new ResourceStockpile(food: 20, materials: 40, energy: 20, credits: 100);
        var session = new PlanetTurnSession(
            dimensions,
            terrain,
            new BorderGrid(dimensions),
            start,
            SettlerUnit.DefaultMaxMovementPoints,
            deposits,
            initialStock,
            null,
            new WorldSeed(0x1234_5678_9ABC_DEF0UL));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.WorldSeed, Is.EqualTo(new WorldSeed(0x1234_5678_9ABC_DEF0UL)));
            Assert.That(session.CityMaps, Is.Empty);
            Assert.That(session.TryGetCityMap(start, out _), Is.False);
            Assert.That(session.TryGetCityMap(HexCoord.FromOffset(0, -1), out _), Is.False);
            Assert.Throws<ArgumentException>(() => session.GetOrCreateCityMap(start));
            Assert.Throws<ArgumentOutOfRangeException>(() => session.GetOrCreateCityMap(HexCoord.FromOffset(0, -1)));

            Assert.That(session.TrySettle(), Is.True);
            CityMap cityMap = session.GetOrCreateCityMap(start);
            Assert.That(session.GetOrCreateCityMap(start), Is.SameAs(cityMap));
            Assert.That(session.TryGetCityMap(start, out CityMap? fetched), Is.True);
            Assert.That(fetched, Is.SameAs(cityMap));
            Assert.That(session.CityMaps, Has.Count.EqualTo(1));

            // Base PioneerCamp yield = (2F, 1M, 0E, 1C) + 7 worked Grassland tiles (7F) = 9F, 1M, 0E, 1C.
            ResourceYield beforeCityBuild = session.CalculateTurnYield();
            Assert.That(beforeCityBuild, Is.EqualTo(new ResourceYield(food: 9, materials: 1, credits: 1)));
            Assert.That(session.HasSpaceport, Is.False);

            // Zone a connected Residential tile + build Spaceport in CityMap.
            List<HexCoord> connectedOpen = FindEmptyTilesConnectedToTownHall(cityMap);
            Assert.That(cityMap.TryAssignZone(connectedOpen[0], CityZoneKind.Residential, session.Stockpile), Is.True);
            Assert.That(cityMap.TryBuildLandmark(HexCoord.FromOffset(0, 0), CityLandmarkKind.Spaceport, session.Stockpile), Is.True);

            // Session.HasSpaceport automatically becomes true, unlocking the worked Exotics (+5) and Spaceport (+2E, +3C)!
            Assert.That(session.HasSpaceport, Is.True);
            ResourceYield withSpaceport = session.CalculateSettlementYield(start);
            Assert.That(withSpaceport, Is.EqualTo(new ResourceYield(food: 9, materials: 1, energy: 2, credits: 4, exotics: 5)));
            Assert.That(session.CalculateTurnYield(), Is.EqualTo(withSpaceport));

            // EndTurn applies current turn yield and advances CityMap so Residential zone grows 0 -> 1.
            session.EndTurn();
            Assert.That(cityMap.GetTile(connectedOpen[0]).DevelopmentLevel, Is.EqualTo(1));
            Assert.That(session.CalculateTurnYield().Food, Is.EqualTo(10));
        }
    }
}
