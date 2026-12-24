using Civitas.Application.City;
using Civitas.Application.Localization;
using Civitas.Application.Services;
using Civitas.Application.UndoRedo;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests.City;

[TestFixture]
internal sealed class CityBatchPlacementSessionTests
{
    private static (PlanetTurnSession Session, HexCoord SettlementCoord, CityMap CityMap) CreateSettledCity()
    {
        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(757575UL),
                PlanetDimensions: new HexMapDimensions(20, 14, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                RivalCount: 0,
                RevealStartingSlice: false));

        PlanetTurnSession session = campaign.HomePlanetSession;
        session.Stockpile.AddYields(new ResourceYield(food: 50, materials: 100, energy: 20, credits: 300));
        HexCoord settleCoord = session.Settler.Position;
        Assert.That(session.TrySettle(), Is.True);
        CityMap cityMap = session.GetOrCreateCityMap(settleCoord);
        return (session, settleCoord, cityMap);
    }

    [Test]
    public void PreviewConfirmCancelUndoRedoWorkflowPreservesZeroMutationOnCancelAndAtomicSingleStepUndo()
    {
        (PlanetTurnSession session, HexCoord settleCoord, CityMap cityMap) = CreateSettledCity();
        var loc = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var undoRedo = new UndoRedoService(loc) { ClearOnFogReveal = false };
        var placement = new CityBatchPlacementSession();

        // 1. Preview road segment via hover + drag -> zero state mutation during preview
        placement.SetMode(CityBatchToolMode.Road);
        HexCoord roadStart = cityMap.TownHallCoord;
        HexCoord roadEnd = HexCoord.FromOffset(11, 7);

        CityMapSnapshot snapBefore = cityMap.CaptureSnapshot();
        ResourceYield stockBefore = session.Stockpile.ToYield();

        placement.UpdateHover(cityMap, roadStart, session.Stockpile);
        Assert.That(placement.HasPreview, Is.True);
        Assert.That(placement.IsStaged, Is.False);

        placement.BeginDrag(cityMap, roadStart, session.Stockpile);
        placement.UpdateDrag(cityMap, HexCoord.FromOffset(9, 7), session.Stockpile);
        Assert.That(placement.IsDragging, Is.True);
        Assert.That(placement.EndDrag(cityMap, roadEnd, session.Stockpile), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(placement.IsDragging, Is.False);
            Assert.That(placement.IsStaged, Is.True);
            Assert.That(placement.CanConfirm, Is.True);
            Assert.That(placement.PlannedHexCount, Is.GreaterThanOrEqualTo(3));
            Assert.That(cityMap.CaptureSnapshot().StructuralEquals(snapBefore), Is.True, "Preview must not mutate CityMap.");
            Assert.That(session.Stockpile.ToYield(), Is.EqualTo(stockBefore), "Preview must not spend resources.");
        }

        // 2. Cancel discards preview with zero state change
        placement.Cancel();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(placement.HasPreview, Is.False);
            Assert.That(placement.IsStaged, Is.False);
            Assert.That(placement.CanConfirm, Is.False);
            Assert.That(cityMap.CaptureSnapshot().StructuralEquals(snapBefore), Is.True);
            Assert.That(session.Stockpile.ToYield(), Is.EqualTo(stockBefore));
            Assert.That(undoRedo.CanUndo, Is.False);
        }

        // 3. Re-drag and confirm trunk road -> single undoable action
        placement.BeginDrag(cityMap, roadStart, session.Stockpile);
        Assert.That(placement.EndDrag(cityMap, roadEnd, session.Stockpile), Is.True);
        int expectedRoadCount = placement.PlannedHexCount;
        ResourceYield expectedRoadCost = placement.PreviewCost;
        Assert.That(placement.TryConfirm(session, settleCoord, undoRedo), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(placement.HasPreview, Is.False);
            Assert.That(undoRedo.UndoCount, Is.EqualTo(1));
            Assert.That(cityMap.GetTile(roadEnd).HasRoad, Is.True);
            Assert.That(session.Stockpile.ToYield().Materials, Is.EqualTo(stockBefore.Materials - expectedRoadCost.Materials));
            Assert.That(session.Stockpile.ToYield().Credits, Is.EqualTo(stockBefore.Credits - expectedRoadCost.Credits));
            Assert.That(undoRedo.NextUndoLabel, Is.EqualTo($"Pave Street ({expectedRoadCount} hexes)"));
        }

        // Verify German label switching too
        loc.SetLanguage(CivitasLanguage.German);
        Assert.That(undoRedo.NextUndoLabel, Is.EqualTo($"Straße pflastern ({expectedRoadCount} Felder)"));
        loc.SetLanguage(CivitasLanguage.English);

        // 4. Draw junction branch starting at (9,7) -> (9,5)
        HexCoord junctionCoord = HexCoord.FromOffset(9, 7);
        HexCoord branchEnd = HexCoord.FromOffset(9, 5);
        placement.BeginDrag(cityMap, junctionCoord, session.Stockpile);
        Assert.That(placement.EndDrag(cityMap, branchEnd, session.Stockpile), Is.True);
        Assert.That(placement.RoadPreview!.FormsJunction, Is.True);
        Assert.That(placement.TryConfirm(session, settleCoord, undoRedo), Is.True);
        Assert.That(cityMap.GetRoadConnectionMask(junctionCoord).EdgeCount, Is.GreaterThanOrEqualTo(3));

        // 5. Zone contiguous parcels for Residential, Commercial (Trade), and Industrial (Workshop)
        placement.SetMode(CityBatchToolMode.Residential);
        placement.BeginDrag(cityMap, HexCoord.FromOffset(9, 8), session.Stockpile);
        Assert.That(placement.EndDrag(cityMap, HexCoord.FromOffset(10, 8), session.Stockpile), Is.True);
        Assert.That(placement.TryConfirm(session, settleCoord, undoRedo), Is.True);
        Assert.That(undoRedo.NextUndoLabel, Is.EqualTo("Zone Residential (2 hexes)"));

        placement.SetMode(CityBatchToolMode.Commercial);
        placement.BeginDrag(cityMap, HexCoord.FromOffset(11, 8), session.Stockpile);
        Assert.That(placement.EndDrag(cityMap, HexCoord.FromOffset(12, 8), session.Stockpile), Is.True);
        Assert.That(placement.TryConfirm(session, settleCoord, undoRedo), Is.True);

        placement.SetMode(CityBatchToolMode.Industrial);
        placement.BeginDrag(cityMap, HexCoord.FromOffset(11, 6), session.Stockpile);
        Assert.That(placement.EndDrag(cityMap, HexCoord.FromOffset(12, 6), session.Stockpile), Is.True);
        Assert.That(placement.TryConfirm(session, settleCoord, undoRedo), Is.True);

        Assert.That(undoRedo.UndoCount, Is.EqualTo(5));

        // Undo Industrial parcel in ONE step, then Undo Commercial, Residential, Junction, Trunk!
        Assert.That(undoRedo.Undo(), Is.True);
        Assert.That(cityMap.GetTile(11, 6).IsEmpty, Is.True);
        Assert.That(cityMap.GetTile(12, 6).IsEmpty, Is.True);

        Assert.That(undoRedo.Undo(), Is.True);
        Assert.That(cityMap.GetTile(11, 8).IsEmpty, Is.True);
        Assert.That(cityMap.GetTile(12, 8).IsEmpty, Is.True);

        Assert.That(undoRedo.Undo(), Is.True);
        Assert.That(cityMap.GetTile(9, 8).IsEmpty, Is.True);
        Assert.That(cityMap.GetTile(10, 8).IsEmpty, Is.True);

        Assert.That(undoRedo.Undo(), Is.True);
        Assert.That(cityMap.GetTile(branchEnd).IsEmpty, Is.True);

        Assert.That(undoRedo.Undo(), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cityMap.CaptureSnapshot().StructuralEquals(snapBefore), Is.True);
            Assert.That(session.Stockpile.ToYield(), Is.EqualTo(stockBefore));
        }

        // Redo all 5 batches back cleanly
        for (int i = 0; i < 5; i++)
        {
            Assert.That(undoRedo.Redo(), Is.True);
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cityMap.GetRoadConnectionMask(junctionCoord).EdgeCount, Is.GreaterThanOrEqualTo(3));
            Assert.That(cityMap.GetTile(9, 8).Zone, Is.EqualTo(CityZoneKind.Residential));
            Assert.That(cityMap.GetTile(11, 8).Zone, Is.EqualTo(CityZoneKind.Commercial));
            Assert.That(cityMap.GetTile(11, 6).Zone, Is.EqualTo(CityZoneKind.Industrial));
        }
    }

    [Test]
    public void PlacementSessionHandlesEdgeCasesInvalidSelectionsAndModeSwitching()
    {
        (PlanetTurnSession session, HexCoord settleCoord, CityMap cityMap) = CreateSettledCity();
        var undoRedo = new UndoRedoService(new EmbeddedJsonLocalizationService(CivitasLanguage.English)) { ClearOnFogReveal = false };
        var placement = new CityBatchPlacementSession();

        // Mode None ignores hover/drag/confirm
        placement.UpdateHover(cityMap, HexCoord.FromOffset(2, 2));
        placement.BeginDrag(cityMap, HexCoord.FromOffset(2, 2));
        Assert.That(placement.HasPreview, Is.False);
        Assert.That(placement.IsDragging, Is.False);
        Assert.That(placement.TryConfirm(session, settleCoord, undoRedo), Is.False);
        Assert.Throws<ArgumentOutOfRangeException>(() => placement.SetMode((CityBatchToolMode)99));

        // Unstaged active drag cannot be confirmed directly
        placement.SetMode(CityBatchToolMode.Road);
        HexCoord singleRoad = HexCoord.FromOffset(0, 0);
        placement.BeginDrag(cityMap, singleRoad, session.Stockpile);
        Assert.That(placement.IsDragging, Is.True);
        Assert.That(placement.IsStaged, Is.False);
        Assert.That(placement.TryConfirm(session, settleCoord, undoRedo), Is.False);

        // Single-hex drag (anchor == end) commits 1 hex and uses singular undo key
        Assert.That(placement.EndDrag(cityMap, singleRoad, session.Stockpile), Is.True);
        Assert.That(placement.PlannedHexCount, Is.EqualTo(1));
        Assert.That(placement.TryConfirm(session, settleCoord, undoRedo), Is.True);
        Assert.That(undoRedo.NextUndoLabel, Is.EqualTo("City Road"));

        // Road confirmation refuses to charge for an existing road tile demolished after staging
        HexCoord nextRoad = HexCoord.FromOffset(1, 0);
        placement.BeginDrag(cityMap, singleRoad, session.Stockpile);
        Assert.That(placement.EndDrag(cityMap, nextRoad, session.Stockpile), Is.True);
        Assert.That(placement.PlannedHexCount, Is.EqualTo(1));
        Assert.That(cityMap.TryClearTile(singleRoad), Is.True);
        Assert.That(placement.TryConfirm(session, settleCoord, undoRedo), Is.False);
        Assert.That(cityMap.GetTile(nextRoad).IsEmpty, Is.True);
        placement.Cancel();

        // Mode switch or re-selecting active mode discards active drag/preview
        placement.SetMode(CityBatchToolMode.Residential);
        placement.BeginDrag(cityMap, HexCoord.FromOffset(1, 0), session.Stockpile);
        Assert.That(placement.IsDragging, Is.True);
        placement.SetMode(CityBatchToolMode.Residential);
        Assert.That(placement.IsDragging, Is.False);
        Assert.That(placement.HasPreview, Is.False);

        placement.BeginDrag(cityMap, HexCoord.FromOffset(1, 0), session.Stockpile);
        Assert.That(placement.EndDrag(cityMap, HexCoord.FromOffset(2, 0), session.Stockpile), Is.True);
        Assert.That(placement.IsStaged, Is.True);
        placement.SetMode(CityBatchToolMode.Commercial);
        Assert.That(placement.IsStaged, Is.False);
        Assert.That(placement.HasPreview, Is.False);

        // Hover clears cleanly when ClearHover called, but not while staged
        placement.UpdateHover(cityMap, HexCoord.FromOffset(3, 3), session.Stockpile);
        Assert.That(placement.HasPreview, Is.True);
        placement.ClearHover();
        Assert.That(placement.HasPreview, Is.False);

        // Out-of-bounds drag on blocked/empty end returns false if nothing staged, or stages blocked feedback
        HexCoord oob = HexCoord.FromOffset(-1, -1);
        placement.BeginDrag(cityMap, oob, session.Stockpile);
        Assert.That(placement.EndDrag(cityMap, oob, session.Stockpile), Is.True);
        Assert.That(placement.IsValidPreview, Is.False);
        Assert.That(placement.CanConfirm, Is.False);
        Assert.That(placement.BlockedHexCount, Is.GreaterThan(0));
        Assert.That(placement.TryConfirm(session, settleCoord, undoRedo), Is.False);

        // RefreshPreview updates affordability when stockpile changes
        HexCoord affordableHex = HexCoord.FromOffset(5, 5);
        var poorStock = new ResourceStockpile(credits: 1);
        placement.Cancel();
        placement.BeginDrag(cityMap, affordableHex, poorStock);
        Assert.That(placement.EndDrag(cityMap, affordableHex, poorStock), Is.True);
        Assert.That(placement.CanConfirm, Is.False);
        poorStock.Add(ResourceKind.Credits, 10);
        placement.RefreshPreview(cityMap, poorStock);
        Assert.That(placement.CanConfirm, Is.True);

        // Reject non-adjoining coords in CityEditCommand.AssignZoneParcel / BuildRoadSegment
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CityEditCommand.AssignZoneParcel(session, settleCoord, [affordableHex], (CityZoneKind)99));
        Assert.That(
            undoRedo.Execute(CityEditCommand.AssignZoneParcel(session, settleCoord, [HexCoord.FromOffset(0, 14), HexCoord.FromOffset(14, 14)], CityZoneKind.Residential)),
            Is.False);
        Assert.That(
            undoRedo.Execute(CityEditCommand.BuildRoadSegment(session, settleCoord, [HexCoord.FromOffset(0, 14), HexCoord.FromOffset(14, 14)])),
            Is.False);
    }
}
