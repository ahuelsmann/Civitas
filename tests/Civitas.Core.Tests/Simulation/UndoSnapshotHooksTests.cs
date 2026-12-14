using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Simulation;

[TestFixture]
internal sealed class UndoSnapshotHooksTests
{
    [Test]
    public void CityMapCaptureAndRestoreSnapshotRoundTripsAcrossRecreatedCityMapAndValidatesOwner()
    {
        var seed = new WorldSeed(20260412UL);
        var coord = HexCoord.FromOffset(5, 5);
        var cityMap = new CityMap(seed, coord);
        var recreatedSameCity = new CityMap(seed, coord);
        var otherCityMap = new CityMap(seed, HexCoord.FromOffset(6, 5));
        var stockpile = new ResourceStockpile(food: 50, materials: 50, energy: 50, credits: 100);

        HexCoord roadCoord = FindEmptyCityNeighbor(cityMap, cityMap.TownHallCoord);
        Assert.That(cityMap.TryBuildRoad(roadCoord, stockpile), Is.True);
        HexCoord zoneCoord = FindEmptyCityNeighbor(cityMap, roadCoord);
        Assert.That(cityMap.TryAssignZone(zoneCoord, CityZoneKind.Residential, stockpile), Is.True);
        HexCoord spaceportCoord = FindEmptyCityNeighbor(cityMap, zoneCoord);
        Assert.That(cityMap.TryBuildLandmark(spaceportCoord, CityLandmarkKind.Spaceport, stockpile), Is.True);

        CityMapSnapshot snapshot = cityMap.CaptureSnapshot();
        int savedPop = cityMap.Population;
        bool savedSpaceport = cityMap.HasSpaceport;

        // Mutate further after capture
        Assert.That(cityMap.TryClearTile(spaceportCoord), Is.True);
        Assert.That(cityMap.TryClearTile(zoneCoord), Is.True);
        Assert.That(cityMap.HasSpaceport, Is.False);
        Assert.That(cityMap.Population, Is.LessThan(savedPop));

        // Restore onto original and recreated instance for the same settlement
        cityMap.RestoreSnapshot(snapshot);
        recreatedSameCity.RestoreSnapshot(snapshot);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cityMap.Population, Is.EqualTo(savedPop));
            Assert.That(cityMap.HasSpaceport, Is.EqualTo(savedSpaceport));
            Assert.That(cityMap.GetTile(roadCoord).HasRoad, Is.True);
            Assert.That(cityMap.GetTile(zoneCoord).Zone, Is.EqualTo(CityZoneKind.Residential));
            Assert.That(cityMap.GetTile(spaceportCoord).Landmark, Is.EqualTo(CityLandmarkKind.Spaceport));

            Assert.That(recreatedSameCity.Population, Is.EqualTo(savedPop));
            Assert.That(recreatedSameCity.HasSpaceport, Is.EqualTo(savedSpaceport));
            Assert.That(recreatedSameCity.GetTile(spaceportCoord).Landmark, Is.EqualTo(CityLandmarkKind.Spaceport));

            Assert.Throws<ArgumentNullException>(() => cityMap.RestoreSnapshot(null!));
            Assert.Throws<ArgumentException>(() => otherCityMap.RestoreSnapshot(snapshot));
        }
    }

    [Test]
    public void PlanetTurnSessionCaptureAndRestoreUndoSnapshotPreservesCityMapsUnitsBordersFogAndRivals()
    {
        var campaign = new MultiScaleCampaignSession(
            new WorldSeed(777888999UL),
            planetDimensions: new HexMapDimensions(24, 16, wrapsEastWest: true),
            rivalCount: 2);
        PlanetTurnSession session = campaign.HomePlanetSession;
        session.Stockpile.AddYields(new ResourceYield(food: 200, materials: 200, energy: 100, credits: 500));

        // Prepare city + unit + road + border + rival state before snapshot
        HexCoord settlerCoord = session.Settler.Position;
        HexCoord roadTile = FindPassableNeighbor(session, settlerCoord);
        HexCoord guardTile = FindPassableNeighbor(session, roadTile, settlerCoord);
        HexCoord siteTile = FindPassableNeighbor(session, guardTile, roadTile);

        Assert.That(session.TrySettle(), Is.True);
        CityMap cityMap = session.GetOrCreateCityMap(settlerCoord);
        HexCoord cityRoadCoord = FindEmptyCityNeighbor(cityMap, cityMap.TownHallCoord);
        Assert.That(cityMap.TryBuildRoad(cityRoadCoord, session.Stockpile), Is.True);

        PlanetaryUnitState builder = session.RecruitUnit(UnitKind.RoadBuilder, roadTile)!;
        PlanetaryUnitState guard = session.RecruitUnit(UnitKind.BorderGuard, guardTile)!;
        Assert.That(builder, Is.Not.Null);
        Assert.That(guard, Is.Not.Null);
        Assert.That(session.TryExecuteUnitAction(guard.Id, UnitActionKind.PatrolBorder), Is.True);
        Assert.That(session.TryExecuteUnitAction(builder.Id, UnitActionKind.BuildRoad), Is.True);
        Assert.That(session.TryMoveUnitAlongPath(builder.Id, [guardTile]), Is.True);

        // Capture snapshot mid-turn with active city map, road stride, border bonus, and rival settler
        PlanetTurnSessionSnapshot before = session.CaptureUndoSnapshot();
        int expectedUnexplored = session.Fog.CountStates(VisibilityState.Unexplored);
        ResourceYield expectedStockpile = session.Stockpile.ToYield();
        int expectedUnitCount = session.Units.Count;
        bool expectedGuardRoadStride = builder.HasRoadStrideBonus;
        int expectedGuardBorderDef = guard.BorderDefenseBonus;
        BorderTileKind expectedGuardBorderKind = session.BorderGrid.GetTile(guardTile).Kind;
        HexCoord? rivalSettlerBefore = session.RivalNations[0].SettlerPosition;
        Assert.That(rivalSettlerBefore, Is.Not.Null);

        // Perform multiple mutations after snapshot
        Assert.That(session.TryEstablishSpecializedSite(siteTile, SpecializedSiteKind.Outpost), Is.True);
        string firstNodeId = FindFirstAvailableNodeId(session.Progression);
        Assert.That(session.TryUnlockProgressionNode(firstNodeId), Is.True);
        session.HasSpaceport = true;
        Assert.That(session.TryPlaceOrReplaceUnit(rivalSettlerBefore!.Value, UnitKind.Warrior, out PlanetaryUnitState? placedWarrior, out _), Is.True);
        Assert.That(placedWarrior, Is.Not.Null);
        Assert.That(session.RivalNations[0].SettlerPosition, Is.Null);
        HexCoord cityZoneCoord = FindEmptyCityNeighbor(cityMap, cityRoadCoord);
        Assert.That(cityMap.TryAssignZone(cityZoneCoord, CityZoneKind.Commercial, session.Stockpile), Is.True);
        Assert.That(session.TryExecuteUnitAction(builder.Id, UnitActionKind.Fortify), Is.False);
        UnitActionResult? failureResult = session.LastUnitActionResult;

        // Restore with preserveLastUnitActionResult = true keeps failure message intact
        session.RestoreUndoSnapshot(before, preserveLastUnitActionResult: true);
        Assert.That(session.LastUnitActionResult, Is.EqualTo(failureResult));

        // Normal restore restores everything including LastUnitActionResult
        session.RestoreUndoSnapshot(before);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.Stockpile.ToYield(), Is.EqualTo(expectedStockpile));
            Assert.That(session.Units, Has.Count.EqualTo(expectedUnitCount));
            Assert.That(session.Sites.Count, Is.EqualTo(0));
            Assert.That(session.Progression.UnlockedCount, Is.EqualTo(0));
            Assert.That(session.HasSpaceport, Is.False);
            Assert.That(session.Fog.CountStates(VisibilityState.Unexplored), Is.EqualTo(expectedUnexplored));
            Assert.That(session.RivalNations[0].SettlerPosition, Is.EqualTo(rivalSettlerBefore));
            Assert.That(session.TryGetCityMap(settlerCoord, out CityMap? restoredCity), Is.True);
            Assert.That(restoredCity!.GetTile(cityRoadCoord).HasRoad, Is.True);
            Assert.That(restoredCity.GetTile(cityZoneCoord).Zone, Is.EqualTo(CityZoneKind.None));
            Assert.That(session.TryGetUnit(builder.Id, out PlanetaryUnitState? restoredBuilder), Is.True);
            Assert.That(restoredBuilder!.HasRoadStrideBonus, Is.EqualTo(expectedGuardRoadStride));
            Assert.That(session.TryGetUnit(guard.Id, out PlanetaryUnitState? restoredGuard), Is.True);
            Assert.That(restoredGuard!.BorderDefenseBonus, Is.EqualTo(expectedGuardBorderDef));
            Assert.That(session.BorderGrid.GetTile(guardTile).Kind, Is.EqualTo(expectedGuardBorderKind));
        }

        // Verify snapshot immutability: mutating restored unit does not corrupt 'before' snapshot.
        Assert.That(session.TryMoveUnitAlongPath(guard.Id, [roadTile]), Is.True);
        session.RestoreUndoSnapshot(before);
        Assert.That(session.TryGetUnit(guard.Id, out PlanetaryUnitState? reRestoredGuard), Is.True);
        Assert.That(reRestoredGuard!.Position, Is.EqualTo(guardTile));
    }

    [Test]
    public void SnapshotRestoreHooksValidateNullWrongOwnerBuffersAndRivalCountsAtomically()
    {
        var campaignA = new MultiScaleCampaignSession(new WorldSeed(111UL), planetDimensions: new HexMapDimensions(18, 12, true), rivalCount: 0);
        var campaignB = new MultiScaleCampaignSession(new WorldSeed(222UL), planetDimensions: new HexMapDimensions(18, 12, true), rivalCount: 1);
        PlanetTurnSession sessionA = campaignA.HomePlanetSession;
        PlanetTurnSession sessionB = campaignB.HomePlanetSession;
        PlanetTurnSessionSnapshot snapA = sessionA.CaptureUndoSnapshot();

        var badTerrainSnap = new PlanetTurnSessionSnapshot(
            sessionA,
            snapA.TurnNumber,
            snapA.StockpileBalances,
            [],
            snapA.TileImprovements,
            snapA.Settlements,
            snapA.CityMaps,
            snapA.Sites,
            snapA.Units,
            snapA.NextUnitId,
            snapA.PrimarySettlerUnitId,
            snapA.Settler,
            snapA.UnlockedProgressionNodeIds,
            snapA.RoadTiles,
            snapA.BorderTiles,
            snapA.FogStates,
            snapA.HasManualSpaceport,
            snapA.LastUnitActionResult,
            snapA.RivalSettlers);

        PlanetTurnSessionSnapshot snapB = sessionB.CaptureUndoSnapshot();
        var badRivalCountSnap = new PlanetTurnSessionSnapshot(
            sessionB,
            snapB.TurnNumber,
            snapB.StockpileBalances,
            snapB.Terrain,
            snapB.TileImprovements,
            snapB.Settlements,
            snapB.CityMaps,
            snapB.Sites,
            snapB.Units,
            snapB.NextUnitId,
            snapB.PrimarySettlerUnitId,
            snapB.Settler,
            snapB.UnlockedProgressionNodeIds,
            snapB.RoadTiles,
            snapB.BorderTiles,
            snapB.FogStates,
            snapB.HasManualSpaceport,
            snapB.LastUnitActionResult,
            []);

        var badRivalFogSnap = new PlanetTurnSessionSnapshot(
            sessionB,
            snapB.TurnNumber,
            snapB.StockpileBalances,
            snapB.Terrain,
            snapB.TileImprovements,
            snapB.Settlements,
            snapB.CityMaps,
            snapB.Sites,
            snapB.Units,
            snapB.NextUnitId,
            snapB.PrimarySettlerUnitId,
            snapB.Settler,
            snapB.UnlockedProgressionNodeIds,
            snapB.RoadTiles,
            snapB.BorderTiles,
            snapB.FogStates,
            snapB.HasManualSpaceport,
            snapB.LastUnitActionResult,
            [new PlanetTurnSessionSnapshot.RivalSettlerEntry(sessionB.RivalNations[0].Settler, [VisibilityState.Unexplored])]);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => sessionA.RestoreUndoSnapshot(null!));
            Assert.Throws<ArgumentException>(() => sessionB.RestoreUndoSnapshot(snapA));
            Assert.Throws<ArgumentException>(() => sessionA.RestoreUndoSnapshot(badTerrainSnap));
            Assert.Throws<ArgumentException>(() => sessionB.RestoreUndoSnapshot(badRivalCountSnap));
            Assert.Throws<ArgumentException>(() => sessionB.RestoreUndoSnapshot(badRivalFogSnap));
            Assert.Throws<ArgumentException>(() => sessionA.Fog.RestoreStates([VisibilityState.Unexplored]));
            Assert.Throws<ArgumentException>(() => sessionA.BorderGrid.RestoreTiles([TileBorderState.None]));
        }
    }

    private static HexCoord FindEmptyCityNeighbor(CityMap cityMap, HexCoord center)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (cityMap.Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                cityMap.TryGetTile(neighbor, out CityTileState tile) &&
                tile.IsEmpty)
            {
                return neighbor;
            }
        }

        throw new InvalidOperationException("Expected an empty city neighbor hex.");
    }

    private static HexCoord FindPassableNeighbor(
        PlanetTurnSession session,
        HexCoord center,
        HexCoord? excluded = null)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (session.Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                neighbor != excluded &&
                session.GetTerrain(neighbor).IsPassableByLandUnit())
            {
                return neighbor;
            }
        }

        throw new InvalidOperationException("Expected a passable planetary neighbor.");
    }

    private static string FindFirstAvailableNodeId(ProgressionState progression)
    {
        foreach (ProgressionNode node in progression.Graph.Nodes)
        {
            if (progression.EvaluateNode(node.Id) == ProgressionNodeStatus.Available)
            {
                return node.Id;
            }
        }

        throw new InvalidOperationException("Expected an available progression node.");
    }
}
