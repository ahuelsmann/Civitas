using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Application.UndoRedo;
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

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class UndoRedoServiceTests
{
    private sealed class FakeCounterCommand(
        string actionKey,
        Func<bool> onExecute,
        Action onUndo,
        params object[] actionArgs) : IGameCommand
    {
        public string ActionKey { get; } = actionKey;

        public IReadOnlyList<object> ActionArgs { get; } = Array.AsReadOnly(actionArgs);

        public bool Execute() => onExecute();

        public void Undo() => onUndo();
    }

    [Test]
    public void ServiceInitialStateValidationAndHistoryChangedEventsWorkCorrectly()
    {
        var loc = new EmbeddedJsonLocalizationService(CivitasLanguage.English);

        Assert.Throws<ArgumentNullException>(() => _ = new UndoRedoService(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new UndoRedoService(loc, maxHistoryDepth: 0));

        var service = new UndoRedoService(loc);
        int changeCount = 0;
        service.HistoryChanged += (_, _) => changeCount++;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(service.MaxHistoryDepth, Is.EqualTo(UndoRedoService.DefaultMaxHistoryDepth));
            Assert.That(service.ClearOnFogReveal, Is.True);
            Assert.That(service.CanUndo, Is.False);
            Assert.That(service.CanRedo, Is.False);
            Assert.That(service.UndoCount, Is.EqualTo(0));
            Assert.That(service.RedoCount, Is.EqualTo(0));
            Assert.That(service.NextUndoLabel, Is.Null);
            Assert.That(service.NextRedoLabel, Is.Null);
            Assert.That(service.Undo(), Is.False);
            Assert.That(service.Redo(), Is.False);
        }

        // Clear on empty is a no-op and does not fire HistoryChanged.
        service.Clear("empty");
        Assert.That(changeCount, Is.EqualTo(0));
        Assert.Throws<ArgumentNullException>(() => service.Execute(null!));
    }

    [Test]
    public void ExecuteUndoRedoAndNewCommandClearingRedoStackBehaveDeterministically()
    {
        var loc = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var service = new UndoRedoService(loc);
        int value = 0;
        int historyEvents = 0;
        service.HistoryChanged += (_, _) => historyEvents++;

        var addOne = new FakeCounterCommand("undo.action.build_road", () => { value += 1; return true; }, () => value -= 1);
        var addTen = new FakeCounterCommand("undo.action.settle", () => { value += 10; return true; }, () => value -= 10);
        var addHundred = new FakeCounterCommand("undo.action.terraform", () => { value += 100; return true; }, () => value -= 100);

        Assert.That(service.Execute(addOne), Is.True);
        Assert.That(service.Execute(addTen), Is.True);
        Assert.That(value, Is.EqualTo(11));
        Assert.That(service.UndoCount, Is.EqualTo(2));
        Assert.That(service.RedoCount, Is.EqualTo(0));

        Assert.That(service.Undo(), Is.True);
        Assert.That(value, Is.EqualTo(1));
        Assert.That(service.CanUndo, Is.True);
        Assert.That(service.CanRedo, Is.True);
        Assert.That(service.NextUndoLabel, Is.EqualTo("Build Road"));
        Assert.That(service.NextRedoLabel, Is.EqualTo("Found Pioneer Camp"));

        // Executing a new command after Undo clears the Redo stack.
        Assert.That(service.Execute(addHundred), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(value, Is.EqualTo(101));
            Assert.That(service.UndoCount, Is.EqualTo(2));
            Assert.That(service.RedoCount, Is.EqualTo(0));
            Assert.That(service.CanRedo, Is.False);
            Assert.That(service.NextUndoLabel, Is.EqualTo("Terraform Tile"));
            Assert.That(historyEvents, Is.EqualTo(4));
        }

        Assert.That(service.Undo(), Is.True);
        Assert.That(value, Is.EqualTo(1));
        Assert.That(service.Redo(), Is.True);
        Assert.That(value, Is.EqualTo(101));
    }

    [Test]
    public void BoundedHistoryDepthEvictsOldestCommandAndFailSafeRollbackDoesNotPolluteHistory()
    {
        var loc = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var service = new UndoRedoService(loc, maxHistoryDepth: 3);
        int value = 0;

        for (int i = 1; i <= 5; i++)
        {
            int delta = i;
            Assert.That(
                service.Execute(new FakeCounterCommand("undo.action.move_unit", () => { value += delta; return true; }, () => value -= delta)),
                Is.True);
        }

        Assert.That(value, Is.EqualTo(15));
        Assert.That(service.UndoCount, Is.EqualTo(3));

        // Undoing 1 step so Redo stack is non-empty, then executing a failing command must NOT touch stacks.
        Assert.That(service.Undo(), Is.True);
        Assert.That(value, Is.EqualTo(10));
        Assert.That(service.UndoCount, Is.EqualTo(2));
        Assert.That(service.RedoCount, Is.EqualTo(1));

        var failingCommand = new FakeCounterCommand("undo.action.attack", () => false, () => { });
        Assert.That(service.Execute(failingCommand), Is.False);

        var throwingCommand = new FakeCounterCommand("undo.action.attack", () => throw new InvalidOperationException("boom"), () => { });
        Assert.Throws<InvalidOperationException>(() => service.Execute(throwingCommand));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(value, Is.EqualTo(10));
            Assert.That(service.UndoCount, Is.EqualTo(2));
            Assert.That(service.RedoCount, Is.EqualTo(1));
        }

        // Remaining 2 undo steps revert delta=4 and delta=3; delta=1 and delta=2 were evicted cleanly.
        Assert.That(service.Undo(), Is.True);
        Assert.That(service.Undo(), Is.True);
        Assert.That(service.Undo(), Is.False);
        Assert.That(value, Is.EqualTo(3));
    }

    [Test]
    public void PlanetCommandsRoundTripMoveSettleUpgradeRoadImprovementTerraformSiteRecruitAndToolbox()
    {
        MultiScaleCampaignSession campaign = CreateTestCampaign(new WorldSeed(424242UL), rivalCount: 1);
        PlanetTurnSession session = campaign.HomePlanetSession;
        session.Stockpile.AddYields(new ResourceYield(food: 200, materials: 200, energy: 100, credits: 500));

        var loc = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        // Disable Fog-reveal checkpoint in this test so we can verify every planet command's Undo/Redo cleanly.
        var service = new UndoRedoService(loc) { ClearOnFogReveal = false };

        HexCoord startCoord = session.Settler.Position;
        HexCoord moveTarget = FindPassableNeighbor(session, startCoord);
        int settlerId = session.Units[0].Id;

        // 1. MoveUnitCommand
        int mpBeforeMove = session.Units[0].MovementPoints;
        Assert.That(service.Execute(new MoveUnitCommand(session, settlerId, [moveTarget])), Is.True);
        Assert.That(session.Settler.Position, Is.EqualTo(moveTarget));
        Assert.That(service.Undo(), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.Settler.Position, Is.EqualTo(startCoord));
            Assert.That(session.Units[0].MovementPoints, Is.EqualTo(mpBeforeMove));
        }
        Assert.That(service.Redo(), Is.True);
        Assert.That(session.Settler.Position, Is.EqualTo(moveTarget));

        // 2. SettleCommand + 3. UpgradeSettlementCommand (Ur-Siedlung -> Outpost -> City)
        Assert.That(service.Execute(new SettleCommand(session, settlerId)), Is.True);
        Assert.That(session.GetSettlementStage(moveTarget), Is.EqualTo(SettlementStage.PioneerCamp));
        Assert.That(session.Settler.IsAlive, Is.False);

        Assert.That(service.Execute(new UpgradeSettlementCommand(session, moveTarget, isSpecializedSite: false)), Is.True);
        Assert.That(session.GetSettlementStage(moveTarget), Is.EqualTo(SettlementStage.Outpost));
        Assert.That(service.Execute(new UpgradeSettlementCommand(session, moveTarget, isSpecializedSite: false)), Is.True);
        Assert.That(session.GetSettlementStage(moveTarget), Is.EqualTo(SettlementStage.City));

        Assert.That(service.Undo(), Is.True);
        Assert.That(session.GetSettlementStage(moveTarget), Is.EqualTo(SettlementStage.Outpost));
        Assert.That(service.Undo(), Is.True);
        Assert.That(session.GetSettlementStage(moveTarget), Is.EqualTo(SettlementStage.PioneerCamp));
        Assert.That(service.Undo(), Is.True);
        Assert.That(session.GetSettlementStage(moveTarget), Is.EqualTo(SettlementStage.None));
        Assert.That(session.Settler.IsAlive, Is.True);

        Assert.That(service.Redo(), Is.True);
        Assert.That(service.Redo(), Is.True);
        Assert.That(service.Redo(), Is.True);
        Assert.That(session.GetSettlementStage(moveTarget), Is.EqualTo(SettlementStage.City));

        // 4. RecruitUnitCommand + 5. PlanetUnitActionCommand (BuildRoad, BuildImprovement, Terraform)
        HexCoord spawnCoord = moveTarget;
        var recruitCmd = new RecruitUnitCommand(session, UnitKind.RoadBuilder, spawnCoord);
        Assert.That(service.Execute(recruitCmd), Is.True);
        PlanetaryUnitState builder = recruitCmd.RecruitedUnit!;
        HexCoord workTile = FindFlatPassableNeighbor(session, spawnCoord);
        Assert.That(service.Execute(new MoveUnitCommand(session, builder.Id, [workTile])), Is.True);
        Assert.That(service.Execute(new PlanetUnitActionCommand(session, builder.Id, UnitActionKind.BuildRoad)), Is.True);
        Assert.That(session.RoadTiles, Does.Contain(workTile));

        TileImprovementKind availImp = session.ResolveAvailableTileImprovement(workTile);
        if (availImp != TileImprovementKind.None)
        {
            Assert.That(service.Execute(new PlanetUnitActionCommand(session, builder.Id, UnitActionKind.BuildImprovement, workTile, availImp)), Is.True);
            Assert.That(session.GetTileImprovement(workTile), Is.EqualTo(availImp));
            Assert.That(service.Undo(), Is.True);
            Assert.That(session.GetTileImprovement(workTile), Is.EqualTo(TileImprovementKind.None));
            Assert.That(service.Redo(), Is.True);
            Assert.That(session.GetTileImprovement(workTile), Is.EqualTo(availImp));
        }

        // Undo road + move + recruit -> builder gone, road gone
        if (availImp != TileImprovementKind.None)
        {
            Assert.That(service.Undo(), Is.True);
        }
        Assert.That(service.Undo(), Is.True); // BuildRoad
        Assert.That(session.RoadTiles, Does.Not.Contain(workTile));
        Assert.That(service.Undo(), Is.True); // Move builder
        Assert.That(service.Undo(), Is.True); // Recruit builder
        Assert.That(session.TryGetUnit(builder.Id, out _), Is.False);
        Assert.That(service.Redo(), Is.True); // Recruit builder again
        Assert.That(session.TryGetUnit(builder.Id, out _), Is.True);

        // 6. EstablishSpecializedSiteCommand + 7. UnlockProgressionNodeCommand + 8. BuildSpaceportCommand
        HexCoord siteCoord = FindPassableNeighbor(session, workTile, spawnCoord);
        Assert.That(service.Execute(new EstablishSpecializedSiteCommand(session, siteCoord, SpecializedSiteKind.Outpost)), Is.True);
        Assert.That(session.Sites.TryGetSiteAt(siteCoord, out _), Is.True);
        Assert.That(service.Undo(), Is.True);
        Assert.That(session.Sites.TryGetSiteAt(siteCoord, out _), Is.False);
        Assert.That(service.Redo(), Is.True);
        Assert.That(session.Sites.TryGetSiteAt(siteCoord, out _), Is.True);

        ProgressionNode firstNode = FindFirstAvailableNode(session.Progression);
        int creditsBeforeUnlock = session.Stockpile.Get(ResourceKind.Credits);
        Assert.That(service.Execute(new UnlockProgressionNodeCommand(session, firstNode.Id, firstNode.Name)), Is.True);
        Assert.That(session.Progression.IsUnlocked(firstNode.Id), Is.True);
        Assert.That(service.Undo(), Is.True);
        Assert.That(session.Progression.IsUnlocked(firstNode.Id), Is.False);
        Assert.That(session.Stockpile.Get(ResourceKind.Credits), Is.EqualTo(creditsBeforeUnlock));

        Assert.That(service.Execute(new BuildSpaceportCommand(campaign)), Is.True);
        Assert.That(session.HasSpaceport, Is.True);
        Assert.That(campaign.HomeStarSystemSession.HasSpaceport, Is.True);
        Assert.That(service.Undo(), Is.True);
        Assert.That(session.HasSpaceport, Is.False);
        Assert.That(campaign.HomeStarSystemSession.HasSpaceport, Is.False);

        // 9. ToolboxPlanetActionCommand with Showcase figure replacement & Undo
        var showcaseState = new Dictionary<HexCoord, ShowcaseFigureKind>
        {
            [siteCoord] = ShowcaseFigureKind.AltayMbt,
        };
        var toolboxCmd = new ToolboxPlanetActionCommand(
            session,
            () =>
            {
                if (!session.TryPlaceOrReplaceUnit(siteCoord, UnitKind.Warrior, out _, out _))
                {
                    return false;
                }

                showcaseState.Remove(siteCoord);
                return true;
            },
            () => [.. showcaseState.Select(static kv => new ShowcaseFigureSaveEntry(kv.Key.Q, kv.Key.R, kv.Value))],
            entries =>
            {
                showcaseState.Clear();
                foreach (ShowcaseFigureSaveEntry e in entries)
                {
                    showcaseState[new HexCoord(e.Q, e.R)] = e.Kind;
                }
            },
            "undo.action.toolbox_replace",
            UnitKind.Warrior);

        Assert.That(service.Execute(toolboxCmd), Is.True);
        Assert.That(showcaseState.ContainsKey(siteCoord), Is.False);
        Assert.That(service.Undo(), Is.True);
        Assert.That(showcaseState[siteCoord], Is.EqualTo(ShowcaseFigureKind.AltayMbt));
        Assert.That(service.Redo(), Is.True);
        Assert.That(showcaseState.ContainsKey(siteCoord), Is.False);
    }

    [Test]
    public void TerraformCommandRestoresOriginalTerrainAndStockpileOnUndoAndRedo()
    {
        MultiScaleCampaignSession campaign = CreateTestCampaign(new WorldSeed(888111UL), rivalCount: 0);
        PlanetTurnSession session = campaign.HomePlanetSession;
        session.Stockpile.AddYields(new ResourceYield(food: 200, materials: 200, energy: 100, credits: 500));

        // Find any terraformable tile on the map
        HexCoord? terraformCoord = null;
        TerrainKind originalTerrain = default;
        for (int r = 0; r < session.Dimensions.Height && !terraformCoord.HasValue; r++)
        {
            for (int c = 0; c < session.Dimensions.Width; c++)
            {
                HexCoord candidate = HexCoord.FromOffset(c, r);
                if (session.CanTerraformTile(candidate, checkCost: false))
                {
                    terraformCoord = candidate;
                    originalTerrain = session.GetTerrain(candidate);
                    break;
                }
            }
        }

        Assert.That(terraformCoord, Is.Not.Null);
        HexCoord target = terraformCoord!.Value;
        TerrainTransformationRule rule = TerrainTransformationCatalog.GetRule(originalTerrain);
        PlanetaryUnitState builder = session.RecruitUnit(UnitKind.RoadBuilder, target)!;
        Assert.That(builder, Is.Not.Null);

        var loc = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var service = new UndoRedoService(loc) { ClearOnFogReveal = false };
        ResourceYield beforeStockpile = session.Stockpile.ToYield();

        Assert.That(service.Execute(new PlanetUnitActionCommand(session, builder.Id, UnitActionKind.Terraform, target)), Is.True);
        Assert.That(session.GetTerrain(target), Is.EqualTo(rule.TargetTerrain));

        Assert.That(service.Undo(), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.GetTerrain(target), Is.EqualTo(originalTerrain));
            Assert.That(session.Stockpile.ToYield(), Is.EqualTo(beforeStockpile));
            Assert.That(session.TryGetUnit(builder.Id, out PlanetaryUnitState? restoredBuilder), Is.True);
            Assert.That(restoredBuilder!.ActionPoints, Is.EqualTo(restoredBuilder.MaxActionPoints));
        }

        Assert.That(service.Redo(), Is.True);
        Assert.That(session.GetTerrain(target), Is.EqualTo(rule.TargetTerrain));
    }

    [Test]
    public void CityEditCommandsUndoAndRedoRoadZoneLandmarkAndDemolishWithStockpileParity()
    {
        MultiScaleCampaignSession campaign = CreateTestCampaign(new WorldSeed(991122UL), rivalCount: 0);
        PlanetTurnSession session = campaign.HomePlanetSession;
        session.Stockpile.AddYields(new ResourceYield(food: 100, materials: 100, energy: 100, credits: 200));

        HexCoord settleCoord = session.Settler.Position;
        Assert.That(session.TrySettle(), Is.True);
        CityMap cityMap = session.GetOrCreateCityMap(settleCoord);

        HexCoord roadCoord = FindEmptyCityNeighbor(cityMap, cityMap.TownHallCoord);
        HexCoord zoneCoord = FindEmptyCityNeighbor(cityMap, roadCoord);
        HexCoord landmarkCoord = FindEmptyCityNeighbor(cityMap, zoneCoord);

        var loc = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var service = new UndoRedoService(loc);
        ResourceYield initialStockpile = session.Stockpile.ToYield();
        int initialPop = cityMap.Population;

        Assert.That(service.Execute(CityEditCommand.BuildRoad(session, settleCoord, roadCoord)), Is.True);
        Assert.That(service.Execute(CityEditCommand.AssignZone(session, settleCoord, zoneCoord, CityZoneKind.Residential)), Is.True);
        Assert.That(service.Execute(CityEditCommand.BuildLandmark(session, settleCoord, landmarkCoord, CityLandmarkKind.Spaceport)), Is.True);
        Assert.That(cityMap.HasSpaceport, Is.True);
        Assert.That(cityMap.Population, Is.GreaterThan(initialPop));

        // Demolish the landmark and then undo all 4 steps cleanly
        Assert.That(service.Execute(CityEditCommand.Demolish(session, settleCoord, landmarkCoord)), Is.True);
        Assert.That(cityMap.HasSpaceport, Is.False);

        Assert.That(service.Undo(), Is.True); // Undo Demolish -> Spaceport back
        Assert.That(cityMap.HasSpaceport, Is.True);

        Assert.That(service.Undo(), Is.True); // Undo Spaceport
        Assert.That(service.Undo(), Is.True); // Undo Zone
        Assert.That(service.Undo(), Is.True); // Undo Road

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cityMap.GetTile(roadCoord).IsEmpty, Is.True);
            Assert.That(cityMap.GetTile(zoneCoord).IsEmpty, Is.True);
            Assert.That(cityMap.GetTile(landmarkCoord).IsEmpty, Is.True);
            Assert.That(cityMap.Population, Is.EqualTo(initialPop));
            Assert.That(session.Stockpile.ToYield(), Is.EqualTo(initialStockpile));
        }

        // Redo all 3 builds back to Spaceport state
        Assert.That(service.Redo(), Is.True);
        Assert.That(service.Redo(), Is.True);
        Assert.That(service.Redo(), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cityMap.GetTile(roadCoord).HasRoad, Is.True);
            Assert.That(cityMap.GetTile(zoneCoord).Zone, Is.EqualTo(CityZoneKind.Residential));
            Assert.That(cityMap.GetTile(landmarkCoord).Landmark, Is.EqualTo(CityLandmarkKind.Spaceport));
            Assert.That(cityMap.HasSpaceport, Is.True);
        }
    }

    [Test]
    public void EndTurnAndCampaignLoadCheckpointsClearUndoAndRedoHistory()
    {
        MultiScaleCampaignSession campaign = CreateTestCampaign(new WorldSeed(554433UL), rivalCount: 0);
        PlanetTurnSession session = campaign.HomePlanetSession;
        var loc = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var service = new UndoRedoService(loc) { ClearOnFogReveal = false };

        Assert.That(service.Execute(new SettleCommand(session, session.Units[0].Id)), Is.True);
        Assert.That(service.CanUndo, Is.True);

        // End Turn checkpoint clears history
        service.Clear("end_turn");
        campaign.EndTurn();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(service.CanUndo, Is.False);
            Assert.That(service.CanRedo, Is.False);
            Assert.That(service.UndoCount, Is.EqualTo(0));
            Assert.That(service.RedoCount, Is.EqualTo(0));
        }

        // Load checkpoint clears history after restore
        HexCoord siteCoord = FindPassableNeighbor(session, session.Settler.Position);
        Assert.That(service.Execute(new EstablishSpecializedSiteCommand(session, siteCoord, SpecializedSiteKind.Outpost)), Is.True);
        Assert.That(service.Undo(), Is.True);
        Assert.That(service.CanRedo, Is.True);

        CampaignSaveSnapshot snapshot = CampaignSaveSnapshot.FromCampaign(campaign);
        _ = new CampaignRestoreService().RestoreSession(snapshot);
        service.Clear("load_campaign");
        using (Assert.EnterMultipleScope())
        {
            Assert.That(service.CanUndo, Is.False);
            Assert.That(service.CanRedo, Is.False);
        }
    }

    [Test]
    public void FogRevealExploitGuardClearsStackWhenRevealingUnexploredTilesWhileKeepingExploredMovesUndoable()
    {
        MultiScaleCampaignSession campaign = CreateTestCampaign(new WorldSeed(123123123UL), rivalCount: 0);
        PlanetTurnSession session = campaign.HomePlanetSession;
        var loc = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var service = new UndoRedoService(
            loc,
            unexploredTileCountProvider: () => session.Fog.CountStates(VisibilityState.Unexplored))
        {
            ClearOnFogReveal = true,
        };

        // Pre-reveal a neighbor tile's entire radius 2 BEFORE the unit moves there so moving within explored space is allowed.
        HexCoord startCoord = session.Settler.Position;
        HexCoord exploredNeighbor = FindPassableNeighbor(session, startCoord);
        session.Fog.RevealRadius(exploredNeighbor, PlanetTurnSession.SettlerVisionRadius);

        int settlerId = session.Units[0].Id;
        Assert.That(service.Execute(new MoveUnitCommand(session, settlerId, [exploredNeighbor])), Is.True);
        Assert.That(service.CanUndo, Is.True, "Moving inside already-explored territory must remain undoable.");
        Assert.That(service.UndoCount, Is.EqualTo(1));

        // Now move outward into truly unexplored territory so new Fog tiles are revealed -> stack MUST clear!
        HexCoord? frontierTarget = FindPassableNeighborThatRevealsUnexplored(session, exploredNeighbor, startCoord);
        Assert.That(frontierTarget, Is.Not.Null);
        Assert.That(service.Execute(new MoveUnitCommand(session, settlerId, [frontierTarget!.Value])), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(service.CanUndo, Is.False, "Revealing unexplored Fog tiles must clear Undo stack to prevent scouting exploits.");
            Assert.That(service.CanRedo, Is.False);
            Assert.That(service.UndoCount, Is.EqualTo(0));
        }

        // When Fog guard is disabled (e.g. DEBUG Fog OFF), even moves that reveal Fog remain undoable.
        service.ClearOnFogReveal = false;
        HexCoord? secondFrontier = FindPassableNeighborThatRevealsUnexplored(session, frontierTarget.Value, exploredNeighbor);
        if (secondFrontier.HasValue)
        {
            Assert.That(service.Execute(new MoveUnitCommand(session, settlerId, [secondFrontier.Value])), Is.True);
            Assert.That(service.CanUndo, Is.True);
            Assert.That(service.UndoCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void UndoRedoActionLabelsSwitchLiveBetweenEnglishAndGerman()
    {
        MultiScaleCampaignSession campaign = CreateTestCampaign(new WorldSeed(667788UL), rivalCount: 0);
        PlanetTurnSession session = campaign.HomePlanetSession;
        session.Stockpile.AddYields(new ResourceYield(food: 50, materials: 50, energy: 50, credits: 100));

        var loc = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var service = new UndoRedoService(loc) { ClearOnFogReveal = false };

        HexCoord startCoord = session.Settler.Position;
        HexCoord flatTile = FindFlatPassableNeighbor(session, startCoord);
        PlanetaryUnitState builder = session.RecruitUnit(UnitKind.RoadBuilder, flatTile)!;
        Assert.That(service.Execute(new PlanetUnitActionCommand(session, builder.Id, UnitActionKind.BuildRoad)), Is.True);
        Assert.That(service.NextUndoLabel, Is.EqualTo("Build Road"));
        Assert.That(loc.Format("hud.toolbar.undo_tooltip", service.NextUndoLabel!), Is.EqualTo("Undo: Build Road [Ctrl+Z]"));

        loc.SetLanguage(CivitasLanguage.German);
        Assert.That(service.NextUndoLabel, Is.EqualTo("Straße bauen"));
        Assert.That(loc.Format("hud.toolbar.undo_tooltip", service.NextUndoLabel!), Is.EqualTo("Rückgängig: Straße bauen [Strg+Z]"));

        // Verify parameterized labels (Build Improvement, City Zone) switch dynamically too.
        Assert.That(service.Undo(), Is.True);
        Assert.That(service.NextRedoLabel, Is.EqualTo("Straße bauen"));
        Assert.That(service.Redo(), Is.True);

        TileImprovementKind impKind = session.ResolveAvailableTileImprovement(flatTile);
        if (impKind != TileImprovementKind.None)
        {
            Assert.That(service.Execute(new PlanetUnitActionCommand(session, builder.Id, UnitActionKind.BuildImprovement, flatTile, impKind)), Is.True);
            Assert.That(service.NextUndoLabel, Is.EqualTo($"{loc.GetImprovementName(impKind)} bauen"));
            loc.SetLanguage(CivitasLanguage.English);
            Assert.That(service.NextUndoLabel, Is.EqualTo($"Build {loc.GetImprovementName(impKind)}"));
            loc.SetLanguage(CivitasLanguage.German);
        }

        Assert.That(service.Execute(new SettleCommand(session, session.Units[0].Id)), Is.True);
        CityMap cityMap = session.GetOrCreateCityMap(startCoord);
        HexCoord cityLot = FindEmptyCityNeighbor(cityMap, cityMap.TownHallCoord);
        Assert.That(service.Execute(CityEditCommand.AssignZone(session, startCoord, cityLot, CityZoneKind.Residential)), Is.True);
        Assert.That(service.NextUndoLabel, Is.EqualTo("Zone Wohngebiet ausweisen"));

        loc.SetLanguage(CivitasLanguage.English);
        Assert.That(service.NextUndoLabel, Is.EqualTo("Zone Residential"));
    }

    [Test]
    public void RegressionTestsCoverLazyCityMapRedoOffHomeworldSpaceportFailedActionMessageAndHostileSpotting()
    {
        // 1. H2: Settle -> enter City -> edit tile -> Undo x2 -> Redo x2 attaches cleanly to live CityMap
        MultiScaleCampaignSession campaign = CreateTestCampaign(new WorldSeed(314159UL), rivalCount: 0);
        PlanetTurnSession session = campaign.HomePlanetSession;
        session.Stockpile.AddYields(new ResourceYield(food: 100, materials: 100, energy: 100, credits: 200));

        var loc = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var service = new UndoRedoService(loc) { ClearOnFogReveal = false };
        HexCoord settleCoord = session.Settler.Position;
        int settlerId = session.Units[0].Id;

        Assert.That(service.Execute(new SettleCommand(session, settlerId)), Is.True);
        CityMap initialCity = session.GetOrCreateCityMap(settleCoord);
        HexCoord roadCoord = FindEmptyCityNeighbor(initialCity, initialCity.TownHallCoord);
        Assert.That(service.Execute(CityEditCommand.BuildRoad(session, settleCoord, roadCoord)), Is.True);

        Assert.That(service.Undo(), Is.True); // Undo CityRoad
        Assert.That(service.Undo(), Is.True); // Undo Settle (removes city map)
        Assert.That(service.Redo(), Is.True); // Redo Settle
        Assert.That(service.Redo(), Is.True); // Redo CityRoad onto live CityMap!

        CityMap liveCityAfterRedo = session.GetOrCreateCityMap(settleCoord);
        Assert.That(liveCityAfterRedo.GetTile(roadCoord).HasRoad, Is.True);

        // 2. M1: Failed PlanetUnitActionCommand preserves failure LastUnitActionResult for HUD
        PlanetaryUnitState guard = session.RecruitUnit(UnitKind.BorderGuard, settleCoord)!;
        Assert.That(service.Execute(new PlanetUnitActionCommand(session, guard.Id, UnitActionKind.BuildRoad)), Is.False);
        Assert.That(session.LastUnitActionResult, Is.Not.Null);
        Assert.That(session.LastUnitActionResult!.Succeeded, Is.False);

        // 3. M2: Off-homeworld Spaceport (Mars) refunds EmpireStockpile on Undo and re-spends on Redo
        HexCoord marsCoord = campaign.HomeStarSystemSession.Map.MarsCoord!.Value;
        Assert.That(campaign.TrySelectPlanet(marsCoord), Is.True);
        PlanetTurnSession marsSession = campaign.ActivePlanetSession;
        Assert.That(marsSession.TrySettle(), Is.True);
        ResourceYield empireBeforeSpaceport = campaign.EmpireStockpile.ToYield();
        Assert.That(service.Execute(new BuildSpaceportCommand(campaign)), Is.True);
        Assert.That(marsSession.HasSpaceport, Is.True);
        Assert.That(campaign.EmpireStockpile.ToYield(), Is.Not.EqualTo(empireBeforeSpaceport));
        Assert.That(service.Undo(), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(marsSession.HasSpaceport, Is.False);
            Assert.That(campaign.EmpireStockpile.ToYield(), Is.EqualTo(empireBeforeSpaceport));
        }
        Assert.That(service.Redo(), Is.True);
        Assert.That(marsSession.HasSpaceport, Is.True);

        // 4. M5: FogIntelObservation clears Undo when spotting a newly visible hostile under Explored fog,
        //    and ReconEspionage forces a checkpoint when Fog is active; moving away from a spotted hostile stays undoable.
        var hostileKeys = new HashSet<long>();
        var intelService = new UndoRedoService(loc)
        {
            ClearOnFogReveal = true,
        };
        intelService.SetFogIntelObservationProvider(() => new FogIntelObservation(100, new HashSet<long>(hostileKeys)));

        int counter = 0;
        Assert.That(intelService.Execute(new FakeCounterCommand("undo.action.move_unit", () => { counter++; return true; }, () => counter--)), Is.True);
        Assert.That(intelService.UndoCount, Is.EqualTo(1));

        // Moving spots a new hostile unit -> must clear Undo stack
        Assert.That(intelService.Execute(new FakeCounterCommand(
            "undo.action.move_unit",
            () => { hostileKeys.Add(999); return true; },
            () => hostileKeys.Remove(999))), Is.True);
        Assert.That(intelService.CanUndo, Is.False);

        // ReconEspionage forces checkpoint when ClearOnFogReveal = true
        Assert.That(intelService.Execute(new FakeCounterCommand("undo.action.move_unit", () => { counter++; return true; }, () => counter--)), Is.True);
        PlanetaryUnitState agent = session.RecruitUnit(UnitKind.SecretAgent, settleCoord)!;
        Assert.That(intelService.Execute(new PlanetUnitActionCommand(session, agent.Id, UnitActionKind.ReconEspionage, settleCoord)), Is.True);
        Assert.That(intelService.CanUndo, Is.False);
    }

    private static MultiScaleCampaignSession CreateTestCampaign(WorldSeed seed, int rivalCount) =>
        AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                seed,
                PlanetDimensions: new HexMapDimensions(24, 16, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                RivalCount: rivalCount,
                RevealStartingSlice: false));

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

    private static HexCoord FindFlatPassableNeighbor(PlanetTurnSession session, HexCoord center)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (session.Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                session.GetTerrain(neighbor).IsPassableByLandUnit() &&
                !session.RoadTiles.Contains(neighbor))
            {
                return neighbor;
            }
        }

        throw new InvalidOperationException("Expected a flat passable planetary neighbor.");
    }

    private static HexCoord? FindPassableNeighborThatRevealsUnexplored(
        PlanetTurnSession session,
        HexCoord center,
        HexCoord excluded)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!session.Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) ||
                neighbor == excluded ||
                !session.GetTerrain(neighbor).IsPassableByLandUnit())
            {
                continue;
            }

            // Check if any tile within radius 2 of neighbor is currently unexplored.
            for (int dr = -2; dr <= 2; dr++)
            {
                for (int dq = Math.Max(-2, -dr - 2); dq <= Math.Min(2, -dr + 2); dq++)
                {
                    var probe = new HexCoord(neighbor.Q + dq, neighbor.R + dr);
                    if (session.Fog.TryGetVisibility(probe, out VisibilityState state) &&
                        state == VisibilityState.Unexplored)
                    {
                        return neighbor;
                    }
                }
            }
        }

        return null;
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

    private static ProgressionNode FindFirstAvailableNode(ProgressionState progression)
    {
        foreach (ProgressionNode node in progression.Graph.Nodes)
        {
            if (progression.EvaluateNode(node.Id) == ProgressionNodeStatus.Available)
            {
                return node;
            }
        }

        throw new InvalidOperationException("Expected an available progression node.");
    }
}
