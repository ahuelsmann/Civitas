using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.City;

[TestFixture]
internal sealed class CityStreetsAndZoningTests
{
    private static HexCoord FindStarterRoadStub(CityMap cityMap)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (cityMap.Dimensions.TryResolveNeighbor(cityMap.TownHallCoord, dir, out HexCoord neighbor) &&
                cityMap.GetTile(neighbor).HasRoad)
            {
                return neighbor;
            }
        }

        throw new InvalidOperationException("Expected at least one starter road stub.");
    }

    [Test]
    public void PreviewRoadSegmentAndSelectionValidatePathsCostsJunctionsAndZeroMutation()
    {
        var cityMap = new CityMap(WorldSeed.Default, HexCoord.FromOffset(4, 5));
        var stockpile = new ResourceStockpile(materials: 20, credits: 50);
        CityMapSnapshot initialSnapshot = cityMap.CaptureSnapshot();
        ResourceYield initialStock = stockpile.ToYield();

        // Find a clear open corridor starting from TownHallCoord -> East
        (int thCol, int thRow) = cityMap.TownHallCoord.ToOffset();
        HexCoord stub = FindStarterRoadStub(cityMap);
        HexCoord start = HexCoord.FromOffset(thCol + 1, thRow);
        if (!cityMap.GetTile(start).IsEmpty)
        {
            start = HexCoord.FromOffset(thCol - 1, thRow);
        }

        // Single-hex preview (start == end) on open hex and on existing road hex
        CityRoadPreview singleOpen = cityMap.PreviewRoadSegment(start, start, stockpile);
        CityRoadPreview singleExisting = cityMap.PreviewRoadSegment(stub, stub, stockpile);

        // Multi-hex connected road segment preview from stub to a tile 3 steps away
        HexCoord target = HexCoord.FromOffset(thCol + 3, thRow);
        CityRoadPreview multiPreview = cityMap.PreviewRoadSegment(stub, target, stockpile);

        // Preview without stockpile (null stockpile assumes affordable)
        CityRoadPreview noStockPreview = cityMap.PreviewRoadSegment(stub, target, stockpile: null);

        // Preview with insufficient stockpile
        var poorStock = new ResourceStockpile(materials: 1, credits: 1);
        CityRoadPreview unaffordable = cityMap.PreviewRoadSegment(stub, target, poorStock);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(singleOpen.IsValid, Is.True);
            Assert.That(singleOpen.CanConfirm, Is.True);
            Assert.That(singleOpen.PlannedCoords, Is.EqualTo(new[] { start }));
            Assert.That(singleOpen.TotalCost, Is.EqualTo(CityMap.RoadCost));

            Assert.That(singleExisting.IsValid, Is.False);
            Assert.That(singleExisting.CanConfirm, Is.False);
            Assert.That(singleExisting.PlannedCoords, Is.Empty);
            Assert.That(singleExisting.ExistingRoadCoords, Is.EqualTo(new[] { stub }));
            Assert.That(singleExisting.TotalCost, Is.EqualTo(ResourceYield.Zero));

            Assert.That(multiPreview.IsValid, Is.True);
            Assert.That(multiPreview.CanConfirm, Is.True);
            Assert.That(multiPreview.StartCoord, Is.EqualTo(stub));
            Assert.That(multiPreview.EndCoord, Is.EqualTo(target));
            Assert.That(multiPreview.PathCoords[0], Is.EqualTo(stub));
            Assert.That(multiPreview.PathCoords[^1], Is.EqualTo(target));
            Assert.That(multiPreview.ExistingRoadCoords, Does.Contain(stub));
            Assert.That(multiPreview.ConnectsToTownHall, Is.True);
            Assert.That(multiPreview.TotalCost.Materials, Is.EqualTo(multiPreview.PlannedCoords.Count * CityMap.RoadCost.Materials));
            Assert.That(multiPreview.TotalCost.Credits, Is.EqualTo(multiPreview.PlannedCoords.Count * CityMap.RoadCost.Credits));

            // Every consecutive hex in PathCoords must be adjacent (distance 1)
            for (int i = 1; i < multiPreview.PathCoords.Count; i++)
            {
                Assert.That(multiPreview.PathCoords[i - 1].DistanceTo(multiPreview.PathCoords[i]), Is.EqualTo(1));
            }

            Assert.That(noStockPreview.CanAfford, Is.True);
            Assert.That(noStockPreview.CanConfirm, Is.True);
            Assert.That(unaffordable.IsValid, Is.True);
            Assert.That(unaffordable.CanAfford, Is.False);
            Assert.That(unaffordable.CanConfirm, Is.False);

            // Preview must NEVER mutate CityMap or ResourceStockpile
            Assert.That(cityMap.CaptureSnapshot().StructuralEquals(initialSnapshot), Is.True);
            Assert.That(stockpile.ToYield(), Is.EqualTo(initialStock));
        }
    }

    [Test]
    public void DrawConnectedRoadWithJunctionAndZoneAdjoiningResidentialTradeAndWorkshopDistricts()
    {
        var cityMap = new CityMap(WorldSeed.Default, HexCoord.FromOffset(6, 6));
        var stockpile = new ResourceStockpile(food: 50, materials: 100, energy: 20, credits: 300);

        // Pick a clear quadrant away from starter stubs by extending from (7,7) East to (11,7)
        // First check if (8,7) is empty or already starter stub; either way PreviewRoadSegment handles it.
        HexCoord trunkStart = cityMap.TownHallCoord;
        HexCoord trunkEnd = HexCoord.FromOffset(11, 7);
        CityRoadPreview trunkPreview = cityMap.PreviewRoadSegment(trunkStart, trunkEnd, stockpile);
        Assert.That(trunkPreview.IsValid, Is.True);
        Assert.That(cityMap.TryBuildRoadSegment(trunkStart, trunkEnd, stockpile), Is.True);

        // Now branch off the middle hex (9,7) North-East / North to form a T-junction!
        HexCoord junctionCoord = HexCoord.FromOffset(9, 7);
        HexCoord branchEnd = HexCoord.FromOffset(9, 5);
        CityRoadPreview branchPreview = cityMap.PreviewRoadSegment(junctionCoord, branchEnd, stockpile);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(branchPreview.IsValid, Is.True);
            Assert.That(branchPreview.FormsJunction, Is.True);
            Assert.That(branchPreview.ConnectsToTownHall, Is.True);
        }

        Assert.That(cityMap.TryBuildRoadSegment(branchPreview.PathCoords, stockpile), Is.True);
        Assert.That(cityMap.GetRoadConnectionMask(junctionCoord).EdgeCount, Is.GreaterThanOrEqualTo(3));

        // Assign contiguous parcels adjoining the road to all 3 districts:
        // 1. Residential along South side of trunk: (9,8)..(10,8)
        // 2. Commercial (Trade) along South side of trunk: (11,8)..(12,8)
        // 3. Industrial (Workshop) along North side of trunk: (11,6)..(12,6)
        HexCoord resAnchor = HexCoord.FromOffset(9, 8);
        HexCoord resCorner = HexCoord.FromOffset(10, 8);
        HexCoord comAnchor = HexCoord.FromOffset(11, 8);
        HexCoord comCorner = HexCoord.FromOffset(12, 8);
        HexCoord indAnchor = HexCoord.FromOffset(11, 6);
        HexCoord indCorner = HexCoord.FromOffset(12, 6);

        CityZonePreview resPreview = cityMap.PreviewZoneParcel(resAnchor, resCorner, CityZoneKind.Residential, stockpile);
        CityZonePreview comPreview = cityMap.PreviewZoneParcel(comAnchor, comCorner, CityZoneKind.Commercial, stockpile);
        CityZonePreview indPreview = cityMap.PreviewZoneParcel(indAnchor, indCorner, CityZoneKind.Industrial, stockpile);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(resPreview.IsValid, Is.True);
            Assert.That(resPreview.AnchorCoord, Is.EqualTo(resAnchor));
            Assert.That(resPreview.CornerCoord, Is.EqualTo(resCorner));
            Assert.That(resPreview.PlannedCoords, Has.Count.EqualTo(2));
            Assert.That(resPreview.ConnectedToRoadCoords, Has.Count.EqualTo(2));
            Assert.That(resPreview.UnconnectedCoords, Is.Empty);

            Assert.That(comPreview.IsValid, Is.True);
            Assert.That(comPreview.PlannedCoords, Has.Count.EqualTo(2));
            Assert.That(comPreview.UnconnectedCoords, Is.Empty);

            Assert.That(indPreview.IsValid, Is.True);
            Assert.That(indPreview.PlannedCoords, Has.Count.EqualTo(2));
            Assert.That(indPreview.UnconnectedCoords, Is.Empty);
        }

        int popBeforeZones = cityMap.Population;
        int creditsBeforeZones = stockpile.Get(ResourceKind.Credits);
        Assert.That(cityMap.TryAssignZoneParcel(resAnchor, resCorner, CityZoneKind.Residential, stockpile), Is.True);
        Assert.That(cityMap.TryAssignZoneParcel(comAnchor, comCorner, CityZoneKind.Commercial, stockpile), Is.True);
        Assert.That(cityMap.TryAssignZoneParcel(indPreview.PlannedCoords, CityZoneKind.Industrial, stockpile), Is.True);

        using (Assert.EnterMultipleScope())
        {
            // Existing economic rules: 6 zoned hexes * 4 Cr = 24 Cr; 2 connected L0 residential * 25 = +50 pop
            Assert.That(stockpile.Get(ResourceKind.Credits), Is.EqualTo(creditsBeforeZones - 24));
            Assert.That(cityMap.Population, Is.EqualTo(popBeforeZones + 50));

            Assert.That(cityMap.GetTile(resAnchor).Zone, Is.EqualTo(CityZoneKind.Residential));
            Assert.That(cityMap.GetTile(resCorner).Zone, Is.EqualTo(CityZoneKind.Residential));
            Assert.That(cityMap.GetTile(comAnchor).Zone, Is.EqualTo(CityZoneKind.Commercial));
            Assert.That(cityMap.GetTile(comCorner).Zone, Is.EqualTo(CityZoneKind.Commercial));
            Assert.That(cityMap.GetTile(indAnchor).Zone, Is.EqualTo(CityZoneKind.Industrial));
            Assert.That(cityMap.GetTile(indCorner).Zone, Is.EqualTo(CityZoneKind.Industrial));
        }

        // Existing turn rules: AdvanceTurn grows all 3 connected districts to L1 and produces Food + Credits + Materials
        cityMap.AdvanceTurn();
        ResourceYield turnYield = cityMap.CalculateTurnYield();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cityMap.GetTile(resAnchor).DevelopmentLevel, Is.EqualTo(1));
            Assert.That(cityMap.GetTile(comAnchor).DevelopmentLevel, Is.EqualTo(1));
            Assert.That(cityMap.GetTile(indAnchor).DevelopmentLevel, Is.EqualTo(1));
            Assert.That(turnYield, Is.EqualTo(new ResourceYield(food: 2, materials: 2, credits: 2)));
        }
    }

    [Test]
    public void RoadAndZoneEdgeCasesRejectInvalidNonAdjoiningOccupiedQueuedAndUnaffordableInputs()
    {
        var cityMap = new CityMap(WorldSeed.Default, HexCoord.FromOffset(2, 8));
        var stockpile = new ResourceStockpile(materials: 40, credits: 100);

        HexCoord occupiedZone = HexCoord.FromOffset(2, 2);
        HexCoord queuedSite = HexCoord.FromOffset(3, 2);
        HexCoord landmarkTile = HexCoord.FromOffset(4, 2);
        Assert.That(cityMap.TryAssignZone(occupiedZone, CityZoneKind.Residential, stockpile), Is.True);
        Assert.That(cityMap.TryEnqueueBuilding(queuedSite, CityLandmarkKind.Granary, stockpile), Is.True);
        Assert.That(cityMap.TryBuildLandmark(landmarkTile, CityLandmarkKind.Marketplace, stockpile), Is.True);

        // Surround an open tile (0,0) with landmarks/zones to verify unreachable BFS path
        HexCoord pocket = HexCoord.FromOffset(0, 0);
        Assert.That(cityMap.TryAssignZone(HexCoord.FromOffset(1, 0), CityZoneKind.Commercial, stockpile), Is.True);
        Assert.That(cityMap.TryAssignZone(HexCoord.FromOffset(0, 1), CityZoneKind.Industrial, stockpile), Is.True);

        CityMapSnapshot snapBefore = cityMap.CaptureSnapshot();
        ResourceYield stockBefore = stockpile.ToYield();
        HexCoord oob = HexCoord.FromOffset(-1, 0);

        using (Assert.EnterMultipleScope())
        {
            // Argument validation
            Assert.Throws<ArgumentNullException>(() => cityMap.PreviewRoadSelection(null!));
            Assert.Throws<ArgumentNullException>(() => cityMap.TryBuildRoadSegment(HexCoord.Origin, HexCoord.Origin, null!));
            Assert.Throws<ArgumentNullException>(() => cityMap.TryBuildRoadSegment((IReadOnlyList<HexCoord>)null!, stockpile));
            Assert.Throws<ArgumentNullException>(() => cityMap.TryBuildRoadSegment(Array.Empty<HexCoord>(), null!));
            Assert.Throws<ArgumentNullException>(() => cityMap.PreviewZoneSelection(null!, CityZoneKind.Residential));
            Assert.Throws<ArgumentOutOfRangeException>(() => cityMap.PreviewZoneParcel(HexCoord.Origin, HexCoord.Origin, (CityZoneKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => cityMap.PreviewZoneSelection([HexCoord.Origin], (CityZoneKind)99));
            Assert.Throws<ArgumentNullException>(() => cityMap.TryAssignZoneParcel(HexCoord.Origin, HexCoord.Origin, CityZoneKind.Residential, null!));
            Assert.Throws<ArgumentNullException>(() => cityMap.TryAssignZoneParcel((IReadOnlyList<HexCoord>)null!, CityZoneKind.Residential, stockpile));
            Assert.Throws<ArgumentNullException>(() => cityMap.TryAssignZoneParcel(Array.Empty<HexCoord>(), CityZoneKind.Residential, null!));

            // Empty / None selections
            Assert.That(cityMap.PreviewRoadSelection([]).IsValid, Is.False);
            Assert.That(cityMap.TryBuildRoadSegment(Array.Empty<HexCoord>(), stockpile), Is.False);
            Assert.That(cityMap.PreviewZoneParcel(HexCoord.FromOffset(5, 5), HexCoord.FromOffset(5, 5), CityZoneKind.None).IsValid, Is.False);
            Assert.That(cityMap.PreviewZoneSelection([], CityZoneKind.Residential).IsValid, Is.False);
            Assert.That(cityMap.PreviewZoneSelection([HexCoord.FromOffset(5, 5)], CityZoneKind.None).IsValid, Is.False);
            Assert.That(cityMap.TryAssignZoneParcel(HexCoord.FromOffset(5, 5), HexCoord.FromOffset(5, 5), CityZoneKind.None, stockpile), Is.False);
            Assert.That(cityMap.TryAssignZoneParcel(Array.Empty<HexCoord>(), CityZoneKind.Residential, stockpile), Is.False);

            // Out-of-bounds endpoints / blocked endpoints
            Assert.That(cityMap.PreviewRoadSegment(oob, oob).IsValid, Is.False);
            Assert.That(cityMap.PreviewRoadSegment(HexCoord.FromOffset(5, 5), oob).IsValid, Is.False);
            Assert.That(cityMap.PreviewRoadSegment(occupiedZone, HexCoord.FromOffset(5, 5)).IsValid, Is.False);
            Assert.That(cityMap.PreviewRoadSegment(queuedSite, HexCoord.FromOffset(5, 5)).IsValid, Is.False);
            Assert.That(cityMap.PreviewRoadSegment(landmarkTile, HexCoord.FromOffset(5, 5)).IsValid, Is.False);
            Assert.That(cityMap.TryBuildRoadSegment(oob, HexCoord.FromOffset(5, 5), stockpile), Is.False);

            // Unreachable walled-off road target
            CityRoadPreview walledOff = cityMap.PreviewRoadSegment(HexCoord.FromOffset(5, 5), pocket, stockpile);
            Assert.That(walledOff.IsValid, Is.False);
            Assert.That(walledOff.BlockedCoords, Is.EqualTo(new[] { pocket }));

            // Non-adjoining explicit road coords rejected
            HexCoord farA = HexCoord.FromOffset(12, 12);
            HexCoord farB = HexCoord.FromOffset(14, 14);
            CityRoadPreview nonAdjRoad = cityMap.PreviewRoadSelection([farA, farB], stockpile);
            Assert.That(nonAdjRoad.IsValid, Is.False);
            Assert.That(nonAdjRoad.BlockedCoords, Does.Contain(farB));
            Assert.That(cityMap.TryBuildRoadSegment([farA, farB], stockpile), Is.False);
            Assert.That(cityMap.PreviewRoadSelection([farA, farA, oob], stockpile).IsValid, Is.False);

            // Isolated road segment reports ConnectsToTownHall = false and FormsJunction = false
            CityRoadPreview isolatedRoad = cityMap.PreviewRoadSegment(farA, HexCoord.FromOffset(13, 12), stockpile);
            Assert.That(isolatedRoad.IsValid, Is.True);
            Assert.That(isolatedRoad.ConnectsToTownHall, Is.False);
            Assert.That(isolatedRoad.FormsJunction, Is.False);

            // Out-of-bounds or blocked anchor for zone parcel
            Assert.That(cityMap.PreviewZoneParcel(oob, oob, CityZoneKind.Residential).IsValid, Is.False);
            Assert.That(cityMap.PreviewZoneParcel(HexCoord.FromOffset(5, 5), oob, CityZoneKind.Residential).IsValid, Is.False);
            Assert.That(cityMap.PreviewZoneParcel(occupiedZone, HexCoord.FromOffset(2, 3), CityZoneKind.Residential).IsValid, Is.False);
            Assert.That(cityMap.PreviewZoneParcel(queuedSite, HexCoord.FromOffset(3, 3), CityZoneKind.Residential).IsValid, Is.False);

            // Non-adjoining explicit zone coords rejected
            CityZonePreview nonAdjZone = cityMap.PreviewZoneSelection([farA, farB], CityZoneKind.Commercial, stockpile);
            Assert.That(nonAdjZone.IsValid, Is.False);
            Assert.That(nonAdjZone.BlockedCoords, Does.Contain(farB));
            Assert.That(cityMap.TryAssignZoneParcel([farA, farB], CityZoneKind.Commercial, stockpile), Is.False);
            Assert.That(cityMap.PreviewZoneSelection([farA, farA, oob], CityZoneKind.Commercial, stockpile).IsValid, Is.False);

            // Box drag next to occupied/road tiles extracts contiguous open parcel and excludes blocked tiles
            CityZonePreview mixedBox = cityMap.PreviewZoneParcel(
                HexCoord.FromOffset(2, 3),
                HexCoord.FromOffset(4, 2),
                CityZoneKind.Industrial,
                stockpile);
            Assert.That(mixedBox.IsValid, Is.True);
            Assert.That(mixedBox.BlockedCoords, Does.Contain(occupiedZone));
            Assert.That(mixedBox.BlockedCoords, Does.Contain(queuedSite));
            Assert.That(mixedBox.BlockedCoords, Does.Contain(landmarkTile));
            Assert.That(mixedBox.UnconnectedCoords, Is.Not.Empty);

            // Insufficient funds fail atomically
            var broke = new ResourceStockpile(credits: 2);
            Assert.That(cityMap.TryBuildRoadSegment(farA, HexCoord.FromOffset(13, 12), broke), Is.False);
            Assert.That(cityMap.TryAssignZoneParcel(farA, HexCoord.FromOffset(13, 12), CityZoneKind.Residential, broke), Is.False);
            Assert.That(cityMap.PreviewZoneParcel(farA, farA, CityZoneKind.Residential, null).CanAfford, Is.True);

            // Zero mutation from all failed operations & previews
            Assert.That(cityMap.CaptureSnapshot().StructuralEquals(snapBefore), Is.True);
            Assert.That(stockpile.ToYield(), Is.EqualTo(stockBefore));
        }
    }

    [Test]
    public void RoadPreviewRoutesAroundObstaclesAndDetectsTownHallAndIntermediateJunctions()
    {
        var cityMap = new CityMap(WorldSeed.Default, HexCoord.FromOffset(3, 3));
        var stockpile = new ResourceStockpile(materials: 40, credits: 100);

        // Place an obstacle between (5,5) and (7,5) -> (6,5) is landmark
        HexCoord obstacle = HexCoord.FromOffset(6, 5);
        Assert.That(cityMap.TryBuildLandmark(obstacle, CityLandmarkKind.Library, stockpile), Is.True);

        CityRoadPreview routed = cityMap.PreviewRoadSegment(HexCoord.FromOffset(5, 5), HexCoord.FromOffset(7, 5), stockpile);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(routed.IsValid, Is.True);
            Assert.That(routed.PathCoords, Does.Not.Contain(obstacle));
            Assert.That(routed.PathCoords.Count, Is.GreaterThanOrEqualTo(3));
        }

        // Building a single road tile directly adjacent to TownHall creates a 3-way junction on TownHallCoord
        HexCoord? adjacentEmptyToTownHall = null;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (cityMap.Dimensions.TryResolveNeighbor(cityMap.TownHallCoord, dir, out HexCoord neighbor) &&
                cityMap.GetTile(neighbor).IsEmpty)
            {
                adjacentEmptyToTownHall = neighbor;
                break;
            }
        }

        Assert.That(adjacentEmptyToTownHall, Is.Not.Null);
        CityRoadPreview thJunction = cityMap.PreviewRoadSegment(adjacentEmptyToTownHall!.Value, adjacentEmptyToTownHall.Value, stockpile);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(thJunction.IsValid, Is.True);
            Assert.That(thJunction.FormsJunction, Is.True);
            Assert.That(thJunction.ConnectsToTownHall, Is.True);
        }
    }
}
