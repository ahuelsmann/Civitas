using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Simulation;

[TestFixture]
internal sealed class PlanetTurnSessionTests
{
    private static TerrainKind[] CreateGrasslandTerrain(HexMapDimensions dimensions)
    {
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        return terrain;
    }

    private static void SetTerrain(HexMapDimensions dimensions, TerrainKind[] terrain, int col, int row, TerrainKind kind)
    {
        terrain[(row * dimensions.Width) + col] = kind;
    }

    [Test]
    public void ConstructorValidatesInputsAndRevealsInitialSettlerVision()
    {
        var dimensions = new HexMapDimensions(width: 12, height: 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);
        SetTerrain(dimensions, terrain, 2, 2, TerrainKind.Mountain);
        SetTerrain(dimensions, terrain, 2, 3, TerrainKind.Ocean);
        SetTerrain(dimensions, terrain, 2, 4, TerrainKind.Coast);

        var borderGrid = new BorderGrid(dimensions);
        var start = HexCoord.FromOffset(6, 5);
        var session = new PlanetTurnSession(dimensions, terrain, borderGrid, start);

        // Mutating caller terrain array must not mutate session state.
        terrain[(5 * dimensions.Width) + 6] = TerrainKind.Mountain;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.TurnNumber, Is.EqualTo(1));
            Assert.That(session.Settler.IsAlive, Is.True);
            Assert.That(session.Settler.Position, Is.EqualTo(start));
            Assert.That(session.Settler.MovementPoints, Is.EqualTo(24));
            Assert.That(session.Settler.MaxMovementPoints, Is.EqualTo(SettlerUnit.DefaultMaxMovementPoints));
            Assert.That(session.GetTerrain(6, 5), Is.EqualTo(TerrainKind.Grassland));
            Assert.That(session.GetTerrain(HexCoord.FromOffset(2, 2)), Is.EqualTo(TerrainKind.Mountain));
            Assert.That(session.TerrainTiles.Length, Is.EqualTo(dimensions.TotalTiles));
            Assert.That(session.BorderGrid, Is.SameAs(borderGrid));
            Assert.That(session.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(19));
            Assert.That(session.Settlements, Is.Empty);
            Assert.That(session.Settlements, Is.Not.InstanceOf<Dictionary<int, SettlementStage>>());
            Assert.That(session.CountSettlements(SettlementStage.PioneerCamp), Is.Zero);
            Assert.That(session.CountSettlements(SettlementStage.City), Is.Zero);
            Assert.That(session.CountSettlements(SettlementStage.None), Is.EqualTo(dimensions.TotalTiles));

            Assert.Throws<ArgumentNullException>(() => new PlanetTurnSession(null!, terrain, borderGrid, start));
            Assert.Throws<ArgumentNullException>(() => new PlanetTurnSession(dimensions, null!, borderGrid, start));
            Assert.Throws<ArgumentNullException>(() => new PlanetTurnSession(dimensions, terrain, null!, start));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetTurnSession(dimensions, terrain, borderGrid, start, 0));

            var otherGrid = new BorderGrid(new HexMapDimensions(width: 8, height: 8));
            Assert.Throws<ArgumentException>(() => new PlanetTurnSession(dimensions, terrain, otherGrid, start));
            Assert.Throws<ArgumentException>(() => new PlanetTurnSession(dimensions, [TerrainKind.Grassland], borderGrid, start));

            TerrainKind[] badTerrain = CreateGrasslandTerrain(dimensions);
            badTerrain[4] = (TerrainKind)99;
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetTurnSession(dimensions, badTerrain, borderGrid, start));

            Assert.Throws<ArgumentException>(() => new PlanetTurnSession(dimensions, terrain, borderGrid, HexCoord.FromOffset(2, 2)));
            Assert.Throws<ArgumentException>(() => new PlanetTurnSession(dimensions, terrain, borderGrid, HexCoord.FromOffset(2, 3)));
            Assert.Throws<ArgumentException>(() => new PlanetTurnSession(dimensions, terrain, borderGrid, HexCoord.FromOffset(2, 4)));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetTurnSession(dimensions, terrain, borderGrid, HexCoord.FromOffset(6, -1)));
        }
    }

    [Test]
    public void SettlerMovementValidatesPassabilityTerrainCostDistanceAndRestoresMpOnEndTurn()
    {
        var dimensions = new HexMapDimensions(width: 30, height: 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);

        // Start at (5, 5). Neighbors:
        // East: (6, 5) Grassland (cost 1)
        // NorthEast (odd row 5): (6, 4) Mountain (impassable)
        // NorthWest (odd row 5): (5, 4) Ocean (impassable)
        // West: (4, 5) Coast (impassable)
        // SouthEast (odd row 5): (6, 6) Forest (cost 1)
        // SouthWest (odd row 5): (5, 6) Hills (cost 1)
        SetTerrain(dimensions, terrain, 6, 4, TerrainKind.Mountain);
        SetTerrain(dimensions, terrain, 5, 4, TerrainKind.Ocean);
        SetTerrain(dimensions, terrain, 4, 5, TerrainKind.Coast);
        SetTerrain(dimensions, terrain, 6, 6, TerrainKind.Forest);
        SetTerrain(dimensions, terrain, 5, 6, TerrainKind.Hills);
        SetTerrain(dimensions, terrain, 7, 6, TerrainKind.Forest);
        SetTerrain(dimensions, terrain, 8, 6, TerrainKind.Hills);

        HexCoord start = HexCoord.FromOffset(5, 5);
        var session = new PlanetTurnSession(dimensions, terrain, new BorderGrid(dimensions), start);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.Settler.MovementPoints, Is.EqualTo(24));
            IReadOnlyList<HexCoord> validInitial = session.GetValidMoveTargets();
            Assert.That(validInitial, Has.Count.EqualTo(3));
            Assert.That(validInitial, Contains.Item(HexCoord.FromOffset(6, 5)));
            Assert.That(validInitial, Contains.Item(HexCoord.FromOffset(6, 6)));
            Assert.That(validInitial, Contains.Item(HexCoord.FromOffset(5, 6)));

            // Reject impassable, same tile, non-adjacent, and out-of-bounds targets.
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(6, 4)), Is.False);
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(5, 4)), Is.False);
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(4, 5)), Is.False);
            Assert.That(session.TryMoveSettler(start), Is.False);
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(8, 5)), Is.False);
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(5, -1)), Is.False);

            // Move to East Grassland (cost 1) -> 23 MP remaining.
            HexCoord east = HexCoord.FromOffset(6, 5);
            Assert.That(session.CanMoveSettlerTo(east), Is.True);
            Assert.That(session.TryMoveSettler(east), Is.True);
            Assert.That(session.Settler.Position, Is.EqualTo(east));
            Assert.That(session.Settler.MovementPoints, Is.EqualTo(23));

            // Old far-west tiles dimmed to Explored while new radius 2 is Visible.
            Assert.That(session.Fog.GetVisibility(3, 5), Is.EqualTo(VisibilityState.Explored));
            Assert.That(session.Fog.GetVisibility(8, 5), Is.EqualTo(VisibilityState.Visible));

            // Move SouthEast to Forest (6, 6) (cost 1) -> 22 MP remaining.
            Assert.That(session.CanMoveSettlerTo(HexCoord.FromOffset(6, 6)), Is.True);
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(6, 6)), Is.True);
            Assert.That(session.Settler.Position, Is.EqualTo(HexCoord.FromOffset(6, 6)));
            Assert.That(session.Settler.MovementPoints, Is.EqualTo(22));

            // Move East to Forest (7, 6) and Hills (8, 6) (cost 1 each) -> 20 MP remaining.
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(7, 6)), Is.True);
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(8, 6)), Is.True);
            Assert.That(session.Settler.Position, Is.EqualTo(HexCoord.FromOffset(8, 6)));
            Assert.That(session.Settler.MovementPoints, Is.EqualTo(20));

            // Spend all remaining 20 MP stepping East along row 6.
            for (int step = 1; step <= 20; step++)
            {
                Assert.That(session.TryMoveSettler(HexCoord.FromOffset(8 + step, 6)), Is.True);
            }

            Assert.That(session.Settler.MovementPoints, Is.Zero);
            Assert.That(session.GetValidMoveTargets(), Is.Empty);
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(29, 6)), Is.False);

            // EndTurn restores 24 MP and advances TurnNumber.
            session.EndTurn();
            Assert.That(session.TurnNumber, Is.EqualTo(2));
            Assert.That(session.Settler.MovementPoints, Is.EqualTo(24));
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(29, 6)), Is.True);
            Assert.That(session.Settler.MovementPoints, Is.EqualTo(23));
        }
    }

    [Test]
    public void TryMoveSettlerAlongPathRevealsEveryTraversedStepAndRejectsInvalidPathsAtomically()
    {
        var dimensions = new HexMapDimensions(width: 22, height: 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);
        SetTerrain(dimensions, terrain, 4, 5, TerrainKind.Forest);
        SetTerrain(dimensions, terrain, 5, 5, TerrainKind.Hills);
        SetTerrain(dimensions, terrain, 7, 5, TerrainKind.Mountain);

        HexCoord start = HexCoord.FromOffset(2, 5);
        var session = new PlanetTurnSession(dimensions, terrain, new BorderGrid(dimensions), start, settlerMaxMovementPoints: 6);

        HexCoord[] validPath =
        [
            HexCoord.FromOffset(3, 5),
            HexCoord.FromOffset(4, 5),
            HexCoord.FromOffset(5, 5),
            HexCoord.FromOffset(6, 5),
        ];

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => session.TryMoveSettlerAlongPath(null!));

            // Reject empty, non-adjacent, out-of-bounds, impassable, and over-budget paths without mutating state.
            Assert.That(session.TryMoveSettlerAlongPath([]), Is.False);
            Assert.That(session.TryMoveSettlerAlongPath([HexCoord.FromOffset(4, 5)]), Is.False);
            Assert.That(session.TryMoveSettlerAlongPath([HexCoord.FromOffset(2, -1)]), Is.False);
            Assert.That(session.TryMoveSettlerAlongPath([HexCoord.FromOffset(3, 5), HexCoord.FromOffset(7, 5)]), Is.False);
            Assert.That(
                session.TryMoveSettlerAlongPath(
                    [
                        HexCoord.FromOffset(3, 5),
                        HexCoord.FromOffset(4, 5),
                        HexCoord.FromOffset(5, 5),
                        HexCoord.FromOffset(6, 5),
                        HexCoord.FromOffset(6, 4),
                        HexCoord.FromOffset(7, 4),
                        HexCoord.FromOffset(8, 4),
                    ]),
                Is.False);

            // Impassable intermediate/final tile along an otherwise adjacent path must fail atomically without mutating Fog.
            SetTerrain(dimensions, terrain, 7, 5, TerrainKind.Grassland);
            SetTerrain(dimensions, terrain, 8, 5, TerrainKind.Mountain);
            var blockedSession = new PlanetTurnSession(dimensions, terrain, new BorderGrid(dimensions), HexCoord.FromOffset(6, 5), 6);
            Assert.That(
                blockedSession.TryMoveSettlerAlongPath([HexCoord.FromOffset(6, 5)]),
                Is.False);
            Assert.That(
                blockedSession.TryMoveSettlerAlongPath([HexCoord.FromOffset(7, 5), HexCoord.FromOffset(8, 5)]),
                Is.False);
            Assert.That(blockedSession.Settler.Position, Is.EqualTo(HexCoord.FromOffset(6, 5)));
            Assert.That(blockedSession.Settler.MovementPoints, Is.EqualTo(6));
            Assert.That(blockedSession.Fog.GetVisibility(9, 5), Is.EqualTo(VisibilityState.Unexplored));

            // Execute valid 4-step path across Grassland, Forest, and Hills.
            Assert.That(session.TryMoveSettlerAlongPath(validPath), Is.True);
            Assert.That(session.Settler.Position, Is.EqualTo(HexCoord.FromOffset(6, 5)));
            Assert.That(session.Settler.MovementPoints, Is.EqualTo(2));

            // Intermediate corridor tiles (e.g. (3, 3) revealed when passing (3, 5) and (4, 3) when passing (4, 5))
            // are Explored, not Unexplored, while final radius 2 is Visible.
            Assert.That(session.Fog.GetVisibility(3, 3), Is.EqualTo(VisibilityState.Explored));
            Assert.That(session.Fog.GetVisibility(4, 3), Is.EqualTo(VisibilityState.Explored));
            Assert.That(session.Fog.GetVisibility(8, 5), Is.EqualTo(VisibilityState.Visible));

            // TryMoveSettlerTo rejects same tile, unreachable tile, or > remaining MP, and succeeds within budget.
            Assert.That(session.TryMoveSettlerTo(HexCoord.FromOffset(6, 5)), Is.False);
            Assert.That(session.TryMoveSettlerTo(HexCoord.FromOffset(7, 5)), Is.False);
            Assert.That(session.TryMoveSettlerTo(HexCoord.FromOffset(10, 5)), Is.False);
            Assert.That(session.TryMoveSettlerTo(HexCoord.FromOffset(6, 3)), Is.True);
            Assert.That(session.Settler.Position, Is.EqualTo(HexCoord.FromOffset(6, 3)));
            Assert.That(session.Settler.MovementPoints, Is.Zero);

            // Settled Settler cannot move along path or via TryMoveSettlerTo.
            Assert.That(session.TrySettle(), Is.True);
            Assert.That(session.TryMoveSettlerAlongPath([HexCoord.FromOffset(7, 3)]), Is.False);
            Assert.That(session.TryMoveSettlerTo(HexCoord.FromOffset(7, 3)), Is.False);
        }
    }

    [Test]
    public void SettlerMovementAndVisionWrapAcrossCylindricalEastWestSeam()
    {
        var dimensions = new HexMapDimensions(width: 10, height: 6, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);
        var session = new PlanetTurnSession(
            dimensions,
            terrain,
            new BorderGrid(dimensions),
            HexCoord.FromOffset(0, 2));

        // Step West across seam using non-canonical (-1, 2) -> canonical (9, 2).
        bool moved = session.TryMoveSettler(HexCoord.FromOffset(-1, 2));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(moved, Is.True);
            Assert.That(session.Settler.Position, Is.EqualTo(HexCoord.FromOffset(9, 2)));
            Assert.That(session.Fog.GetVisibility(1, 2), Is.EqualTo(VisibilityState.Visible));
            Assert.That(session.Fog.GetVisibility(7, 2), Is.EqualTo(VisibilityState.Visible));
        }
    }

    [Test]
    public void NarrowWrappingCylinderDeduplicatesValidTargetsAndRejectsSelfMove()
    {
        var narrow = new HexMapDimensions(width: 2, height: 2, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(narrow);
        var session = new PlanetTurnSession(narrow, terrain, new BorderGrid(narrow), HexCoord.FromOffset(0, 0));

        IReadOnlyList<HexCoord> targets = session.GetValidMoveTargets();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(targets, Has.Count.EqualTo(targets.Distinct().Count()));
            Assert.That(targets, Does.Not.Contain(session.Settler.Position));
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(2, 0)), Is.False);

            foreach (HexCoord target in targets)
            {
                Assert.That(session.CanMoveSettlerTo(target), Is.True);
            }
        }
    }

    [Test]
    public void TrySettleConsumesSettlerCreatesPioneerCampAndUpgradesToCity()
    {
        var dimensions = new HexMapDimensions(width: 14, height: 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);
        HexCoord site = HexCoord.FromOffset(7, 5);
        var session = new PlanetTurnSession(dimensions, terrain, new BorderGrid(dimensions), site);

        using (Assert.EnterMultipleScope())
        {
            // Cannot upgrade before founding.
            Assert.That(session.TryUpgradeCampToCity(site), Is.False);
            Assert.That(session.TryUpgradeCampToCity(HexCoord.FromOffset(7, -1)), Is.False);
            Assert.That(session.GetSettlementStage(HexCoord.FromOffset(7, -1)), Is.EqualTo(SettlementStage.None));

            // Settle -> PioneerCamp, consumes Settler, reveals radius 2 (19 tiles).
            Assert.That(session.TrySettle(), Is.True);
            Assert.That(session.Settler.IsAlive, Is.False);
            Assert.That(session.Settler.MovementPoints, Is.Zero);
            Assert.That(session.GetSettlementStage(site), Is.EqualTo(SettlementStage.PioneerCamp));
            Assert.That(session.CountSettlements(SettlementStage.PioneerCamp), Is.EqualTo(1));
            Assert.That(session.CountSettlements(SettlementStage.City), Is.Zero);
            Assert.That(session.CountSettlements(SettlementStage.None), Is.EqualTo(dimensions.TotalTiles - 1));
            Assert.That(session.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(19));

            // Consumed Settler cannot move, settle again, or revive on EndTurn.
            Assert.That(session.TrySettle(), Is.False);
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(8, 5)), Is.False);
            Assert.That(session.CanMoveSettlerTo(HexCoord.FromOffset(8, 5)), Is.False);
            Assert.That(session.GetValidMoveTargets(), Is.Empty);

            session.EndTurn();
            Assert.That(session.TurnNumber, Is.EqualTo(2));
            Assert.That(session.Settler.IsAlive, Is.False);
            Assert.That(session.Settler.MovementPoints, Is.Zero);
            Assert.That(session.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(19));

            // Upgrade PioneerCamp -> City, expands Fog radius to 3 (1 + 6 + 12 + 18 = 37 tiles).
            Assert.That(session.TryUpgradeCampToCity(site), Is.True);
            Assert.That(session.GetSettlementStage(site), Is.EqualTo(SettlementStage.City));
            Assert.That(session.CountSettlements(SettlementStage.PioneerCamp), Is.Zero);
            Assert.That(session.CountSettlements(SettlementStage.City), Is.EqualTo(1));
            Assert.That(session.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(37));

            // Cannot double-upgrade an existing City.
            Assert.That(session.TryUpgradeCampToCity(site), Is.False);

            session.EndTurn();
            Assert.That(session.TurnNumber, Is.EqualTo(3));
            Assert.That(session.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(37));

            Assert.Throws<ArgumentOutOfRangeException>(() => session.CountSettlements((SettlementStage)99));
        }
    }

    [Test]
    public void PlanetTurnSessionIntegratesProgressionStateAndStockpileCredits()
    {
        var dimensions = new HexMapDimensions(width: 8, height: 6, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);
        var stockpile = new ResourceStockpile(credits: 25);
        var session = new PlanetTurnSession(
            dimensions,
            terrain,
            new BorderGrid(dimensions),
            HexCoord.FromOffset(3, 3),
            initialStockpile: stockpile);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.Progression.Graph.Nodes, Has.Count.EqualTo(22));
            // Before founding the first settlement, Fire, Agriculture, and Cartography cannot be unlocked.
            Assert.That(session.TryUnlockProgressionNode(DefaultProgressionCatalog.FireNodeId), Is.False);
            Assert.That(session.TryUnlockProgressionNode(DefaultProgressionCatalog.AgricultureNodeId), Is.False);
            Assert.That(session.TryUnlockProgressionNode(DefaultProgressionCatalog.CartographyNodeId), Is.False);

            Assert.That(session.TrySettle(), Is.True);
            Assert.That(session.TryUnlockProgressionNode(DefaultProgressionCatalog.FireNodeId), Is.True);
            Assert.That(session.Stockpile.Get(ResourceKind.Credits), Is.EqualTo(20));

            Assert.That(session.Progression.EvaluateNode(DefaultProgressionCatalog.AgricultureNodeId), Is.EqualTo(ProgressionNodeStatus.Available));
            Assert.That(session.TryUnlockProgressionNode(DefaultProgressionCatalog.AgricultureNodeId), Is.True);
            Assert.That(session.Stockpile.Get(ResourceKind.Credits), Is.EqualTo(12));
            Assert.That(session.Progression.IsUnlocked(DefaultProgressionCatalog.AgricultureNodeId), Is.True);

            Assert.That(session.TryUnlockProgressionNode(DefaultProgressionCatalog.AuthoritarianOrderNodeId), Is.True);
            Assert.That(session.Stockpile.Get(ResourceKind.Credits), Is.EqualTo(2));
            Assert.That(session.TryUnlockProgressionNode(DefaultProgressionCatalog.CivicOpennessNodeId), Is.False);
            Assert.That(session.Progression.EvaluateNode(DefaultProgressionCatalog.CivicOpennessNodeId), Is.EqualTo(ProgressionNodeStatus.ForbiddenByExclusiveBranch));
        }

        var customGraph = new ProgressionGraph(
        [
            new ProgressionNode("custom_root", "Custom Root", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 5, "Custom node"),
        ]);
        var customSession = new PlanetTurnSession(
            dimensions,
            terrain,
            new BorderGrid(dimensions),
            HexCoord.FromOffset(3, 3),
            initialStockpile: new ResourceStockpile(credits: 10),
            progressionGraph: customGraph);

        Assert.That(customSession.Progression.Graph, Is.SameAs(customGraph));
        Assert.That(customSession.TryUnlockProgressionNode("custom_root"), Is.True);
        Assert.That(customSession.Stockpile.Get(ResourceKind.Credits), Is.EqualTo(5));
    }

    [Test]
    public void FireTechResearchesOverFiveTurnsAfterFoundingFirstSettlementAndSupportsUndoAndRestore()
    {
        var dimensions = new HexMapDimensions(width: 8, height: 6, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);
        var session = new PlanetTurnSession(dimensions, terrain, new BorderGrid(dimensions), HexCoord.FromOffset(3, 3));

        // Before founding the first settlement, neither EndTurn nor TryUnlockProgressionNode unlocks Fire, Agriculture, or Cartography.
        Assert.That(session.HasFoundedFirstSettlement, Is.False);
        Assert.That(session.HasFireTechUnlocked, Is.False);
        session.Stockpile.Add(ResourceKind.Credits, 25);
        Assert.That(session.TryUnlockProgressionNode(DefaultProgressionCatalog.FireNodeId), Is.False);
        Assert.That(session.TryUnlockProgressionNode(DefaultProgressionCatalog.AgricultureNodeId), Is.False);
        Assert.That(session.TryUnlockProgressionNode(DefaultProgressionCatalog.CartographyNodeId), Is.False);
        session.EndTurn();
        Assert.That(session.FireResearchProgressTurns, Is.Zero);
        Assert.That(session.HasFireTechUnlocked, Is.False);

        // Founding the first settlement enables the 5-turn Fire research countdown.
        Assert.That(session.TrySettle(), Is.True);
        Assert.That(session.HasFoundedFirstSettlement, Is.True);
        PlanetTurnSessionSnapshot beforeTurnResearch = session.CaptureUndoSnapshot();

        for (int i = 1; i <= 4; i++)
        {
            session.EndTurn();
            Assert.That(session.FireResearchProgressTurns, Is.EqualTo(i));
            Assert.That(session.HasFireTechUnlocked, Is.False);
        }

        // Undo snapshot restores FireResearchProgressTurns cleanly.
        session.RestoreUndoSnapshot(beforeTurnResearch);
        Assert.That(session.FireResearchProgressTurns, Is.Zero);
        Assert.That(session.HasFireTechUnlocked, Is.False);

        // 5 turns of EndTurn unlocks tech_fire without spending credits.
        for (int i = 0; i < PlanetTurnSession.FireResearchTurns; i++)
        {
            session.EndTurn();
        }

        Assert.That(session.FireResearchProgressTurns, Is.EqualTo(PlanetTurnSession.FireResearchTurns));
        Assert.That(session.HasFireTechUnlocked, Is.True);
        Assert.That(session.Progression.TryUnlockByResearch("nonexistent"), Is.False);
        Assert.That(session.Progression.TryUnlockByResearch(DefaultProgressionCatalog.FireNodeId), Is.False);

        // Stage-by-stage settlement upgrade: PioneerCamp (Ur-Siedlung) -> Outpost (Zelt-Siedlung) -> City.
        HexCoord siteCoord = HexCoord.FromOffset(3, 3);
        Assert.That(session.GetSettlementStage(siteCoord), Is.EqualTo(SettlementStage.PioneerCamp));
        Assert.That(session.TryUpgradeSettlementStage(HexCoord.FromOffset(3, -1)), Is.False);
        Assert.That(session.TryUpgradeSettlementStage(siteCoord), Is.True);
        Assert.That(session.GetSettlementStage(siteCoord), Is.EqualTo(SettlementStage.Outpost));
        Assert.That(PlanetTurnSession.CalculateSettlementBaseYield(SettlementStage.Outpost), Is.EqualTo(new ResourceYield(food: 3, materials: 2, energy: 1, credits: 2)));
        Assert.That(session.TryUpgradeSettlementStage(siteCoord), Is.True);
        Assert.That(session.GetSettlementStage(siteCoord), Is.EqualTo(SettlementStage.City));
        Assert.That(session.TryUpgradeSettlementStage(siteCoord), Is.False);

        // Specialized settlement (Outpost) counts as founding the first settlement; BorderPost alone does not.
        var outpostSession = new PlanetTurnSession(
            dimensions,
            terrain,
            new BorderGrid(dimensions),
            HexCoord.FromOffset(3, 3),
            initialStockpile: new ResourceStockpile(food: 50, materials: 50, energy: 50, credits: 50));
        Assert.That(outpostSession.TryEstablishSpecializedSite(HexCoord.FromOffset(1, 1), Civitas.Core.Sites.SpecializedSiteKind.BorderPost), Is.True);
        Assert.That(outpostSession.HasFoundedFirstSettlement, Is.False);
        Assert.That(outpostSession.TryEstablishSpecializedSite(HexCoord.FromOffset(5, 3), Civitas.Core.Sites.SpecializedSiteKind.Outpost), Is.True);
        Assert.That(outpostSession.HasFoundedFirstSettlement, Is.True);

        // Manual credit unlock of tech_fire completes FireResearchProgressTurns immediately, and RestoreState preserves custom researchTurns caps.
        Assert.That(outpostSession.TryUnlockProgressionNode(DefaultProgressionCatalog.FireNodeId), Is.True);
        Assert.That(outpostSession.FireResearchProgressTurns, Is.EqualTo(PlanetTurnSession.FireResearchTurns));
        outpostSession.EndTurn();
        outpostSession.RestoreState(
            1,
            ResourceYield.Zero,
            null,
            [],
            [],
            [],
            [DefaultProgressionCatalog.FireNodeId],
            [],
            [],
            []);
        Assert.That(outpostSession.HasFireTechUnlocked, Is.True);
        Assert.That(outpostSession.FireResearchProgressTurns, Is.EqualTo(PlanetTurnSession.FireResearchTurns));

        // ProgressionState.TryUnlockByResearch supports InsufficientCredits and rejects missing prerequisites.
        var customFireGraph = new ProgressionGraph(
        [
            new ProgressionNode("tech_prereq", "Prereq", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 10, "Prereq"),
            new ProgressionNode(DefaultProgressionCatalog.FireNodeId, "Fire", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 50, "Fire", requiresNodeIds: ["tech_prereq"], researchTurns: 8),
        ]);
        var fireState = new ProgressionState(customFireGraph, new ResourceStockpile(credits: 0));
        Assert.That(fireState.TryUnlockByResearch(DefaultProgressionCatalog.FireNodeId), Is.False);
        Assert.That(fireState.TryUnlockByResearch("tech_prereq"), Is.True);
        Assert.That(fireState.EvaluateNode(DefaultProgressionCatalog.FireNodeId), Is.EqualTo(ProgressionNodeStatus.InsufficientCredits));
        Assert.That(fireState.TryUnlockByResearch(DefaultProgressionCatalog.FireNodeId), Is.True);

        // Custom graph with 8-turn Fire preserves progress 6 across RestoreState; custom graph without tech_fire skips research safely.
        var eightTurnSession = new PlanetTurnSession(
            dimensions,
            terrain,
            new BorderGrid(dimensions),
            HexCoord.FromOffset(3, 3),
            initialStockpile: null,
            progressionGraph: customFireGraph);
        eightTurnSession.RestoreState(1, ResourceYield.Zero, null, [], [], [], [], [], [], [], fireResearchProgressTurns: 6);
        Assert.That(eightTurnSession.FireResearchProgressTurns, Is.EqualTo(6));

        // 0-turn Fire in custom graph falls back to FireResearchTurns (5), and blocked prerequisites skip unlock cleanly.
        var zeroTurnFireGraph = new ProgressionGraph(
        [
            new ProgressionNode("tech_prereq", "Prereq", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 10, "Prereq"),
            new ProgressionNode(DefaultProgressionCatalog.FireNodeId, "Fire", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 5, "Fire", requiresNodeIds: ["tech_prereq"], researchTurns: 0),
        ]);
        var zeroTurnSession = new PlanetTurnSession(
            dimensions,
            terrain,
            new BorderGrid(dimensions),
            HexCoord.FromOffset(3, 3),
            initialStockpile: null,
            progressionGraph: zeroTurnFireGraph);
        Assert.That(zeroTurnSession.TrySettle(), Is.True);
        for (int i = 0; i < PlanetTurnSession.FireResearchTurns; i++)
        {
            zeroTurnSession.EndTurn();
        }
        Assert.That(zeroTurnSession.FireResearchProgressTurns, Is.EqualTo(PlanetTurnSession.FireResearchTurns));
        Assert.That(zeroTurnSession.HasFireTechUnlocked, Is.False);
        zeroTurnSession.Stockpile.Add(ResourceKind.Credits, 20);
        Assert.That(zeroTurnSession.TryUnlockProgressionNode("tech_prereq"), Is.True);
        Assert.That(zeroTurnSession.TryUnlockProgressionNode(DefaultProgressionCatalog.FireNodeId), Is.True);

        var noFireGraph = new ProgressionGraph(
        [
            new ProgressionNode("custom_root", "Custom Root", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 5, "Custom node"),
        ]);
        var noFireSession = new PlanetTurnSession(
            dimensions,
            terrain,
            new BorderGrid(dimensions),
            HexCoord.FromOffset(3, 3),
            initialStockpile: new ResourceStockpile(credits: 10),
            progressionGraph: noFireGraph);
        Assert.That(noFireSession.TrySettle(), Is.True);
        noFireSession.EndTurn();
        Assert.That(noFireSession.FireResearchProgressTurns, Is.Zero);
        noFireSession.RestoreState(1, ResourceYield.Zero, null, [], [], [], [], [], [], [], fireResearchProgressTurns: 3);
        Assert.That(noFireSession.FireResearchProgressTurns, Is.EqualTo(3));
    }

    [Test]
    public void PlanetTurnSessionIntegratesSpecializedSitesYieldsTariffsVisionAndUpkeep()
    {
        var dimensions = new HexMapDimensions(width: 20, height: 14, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);
        SetTerrain(dimensions, terrain, 1, 1, TerrainKind.Ocean);
        SetTerrain(dimensions, terrain, 2, 1, TerrainKind.Mountain);

        var borderGrid = new BorderGrid(dimensions);
        borderGrid.SetTile(4, 5, TileBorderState.ForCrossing(BorderCrossingRegime.Customs));

        HexCoord start = HexCoord.FromOffset(8, 7);
        var initialStock = new ResourceStockpile(food: 50, materials: 120, energy: 60, credits: 200);
        var session = new PlanetTurnSession(dimensions, terrain, borderGrid, start, initialStockpile: initialStock);

        // Settle PioneerCamp at start (8, 7).
        Assert.That(session.TrySettle(), Is.True);

        using (Assert.EnterMultipleScope())
        {
            // Cannot place specialized site on classic settlement, water, mountain, or out-of-bounds.
            Assert.That(session.CanEstablishSpecializedSite(start, SpecializedSiteKind.Outpost), Is.False);
            Assert.That(session.TryEstablishSpecializedSite(start, SpecializedSiteKind.Outpost), Is.False);
            Assert.That(session.TryEstablishSpecializedSite(HexCoord.FromOffset(1, 1), SpecializedSiteKind.Outpost), Is.False);
            Assert.That(session.TryEstablishSpecializedSite(HexCoord.FromOffset(2, 1), SpecializedSiteKind.Outpost), Is.False);
            Assert.That(session.TryEstablishSpecializedSite(HexCoord.FromOffset(0, -1), SpecializedSiteKind.Outpost), Is.False);
            Assert.That(session.TryEstablishSpecializedSite(HexCoord.FromOffset(12, 7), SpecializedSiteKind.Outpost), Is.True);

            // Specialized site cannot be overwritten by TrySettle on another session.
            var collisionSession = new PlanetTurnSession(dimensions, terrain, new BorderGrid(dimensions), HexCoord.FromOffset(10, 7), initialStockpile: initialStock.Clone());
            Assert.That(collisionSession.TryEstablishSpecializedSite(HexCoord.FromOffset(10, 7), SpecializedSiteKind.BorderPost), Is.True);
            Assert.That(collisionSession.TrySettle(), Is.False);

            // Upgrade Outpost -> SmallCity -> LargeCity and verify worked radius 2 & Fog radius 4.
            HexCoord outpostCoord = HexCoord.FromOffset(12, 7);
            Assert.That(session.TryUpgradeSpecializedSite(outpostCoord), Is.True);
            Assert.That(session.TryUpgradeSpecializedSite(outpostCoord), Is.True);
            Assert.That(session.TryUpgradeSpecializedSite(outpostCoord), Is.False);
            Assert.That(session.Sites.TryGetSiteAt(outpostCoord, out SpecializedSiteState? largeCity), Is.True);
            Assert.That(largeCity!.Kind, Is.EqualTo(SpecializedSiteKind.LargeCity));
            Assert.That(session.Fog.GetVisibility(16, 7), Is.EqualTo(VisibilityState.Visible));
            Assert.That(session.IsTileWorked(HexCoord.FromOffset(14, 7)), Is.True);
            Assert.That(session.IsTileWorked(HexCoord.FromOffset(0, -1)), Is.False);
            Assert.That(session.IsTileWorked(HexCoord.FromOffset(8, 6)), Is.True);
            Assert.That(session.IsTileWorked(HexCoord.FromOffset(0, 0)), Is.False);

            // Foreign site cannot be upgraded via player session helper.
            HexCoord foreignCoord = HexCoord.FromOffset(15, 7);
            Assert.That(session.Sites.TryEstablishSite("rival-1", foreignCoord, SpecializedSiteKind.Outpost, 1, initialStock.Clone()), Is.True);
            Assert.That(session.TryUpgradeSpecializedSite(foreignCoord), Is.False);
            Assert.That(session.TryUpgradeSpecializedSite(HexCoord.FromOffset(0, -1)), Is.False);

            // CityMap works for specialized city settlements and advances cleanly on EndTurn.
            CityMap specializedCityMap = session.GetOrCreateCityMap(outpostCoord);
            Assert.That(specializedCityMap.PlanetCoord, Is.EqualTo(outpostCoord));

            // BorderPost adds BorderTariffBonus to CalculateBorderTariffYield without double-counting in CalculateTurnYield.
            int baseCrossingCredits = session.CalculateBorderTariffYield().Credits;
            Assert.That(baseCrossingCredits, Is.EqualTo(3));

            HexCoord borderPostCoord = HexCoord.FromOffset(4, 6);
            Assert.That(session.TryEstablishSpecializedSite(borderPostCoord, SpecializedSiteKind.BorderPost), Is.True);
            Assert.That(session.CalculateBorderTariffYield().Credits, Is.EqualTo(6));
            Assert.That(session.CalculateSpecializedSiteYield(borderPostCoord), Is.EqualTo(new ResourceYield(credits: 4)));
            Assert.That(session.CalculateSpecializedSiteYield(HexCoord.FromOffset(0, -1)), Is.EqualTo(ResourceYield.Zero));
            Assert.That(session.CalculateSpecializedSiteYield(outpostCoord).Food, Is.EqualTo(24));

            // Area 51 & Intelligence HQ extend Exotics + vision radius 5 + counter-intelligence.
            HexCoord area51Coord = HexCoord.FromOffset(17, 11);
            HexCoord intelCoord = HexCoord.FromOffset(3, 11);
            Assert.That(session.HasPlayerCounterIntelligence, Is.False);
            Assert.That(session.TryEstablishSpecializedSite(area51Coord, SpecializedSiteKind.SecretResearchFacility, "Site Omega"), Is.True);
            Assert.That(session.TryEstablishSpecializedSite(intelCoord, SpecializedSiteKind.IntelligenceHeadquarters), Is.True);
            Assert.That(session.HasPlayerCounterIntelligence, Is.True);
            Assert.That(session.Fog.GetVisibility(3, 6), Is.EqualTo(VisibilityState.Visible));

            ResourceYield beforeMilitary = session.CalculateTurnYield();
            Assert.That(beforeMilitary.Exotics, Is.EqualTo(1));

            // MilitaryZone deducts garrison upkeep credits cleanly.
            HexCoord militaryCoord = HexCoord.FromOffset(6, 11);
            Assert.That(session.TryEstablishSpecializedSite(militaryCoord, SpecializedSiteKind.MilitaryZone), Is.True);
            ResourceYield afterMilitary = session.CalculateTurnYield();
            Assert.That(afterMilitary.Credits, Is.EqualTo(beforeMilitary.Credits - 2));
            Assert.That(afterMilitary.Materials, Is.EqualTo(beforeMilitary.Materials + 1));

            // IndustrialDistrict adds Materials + Energy + worked radius 1 tiles.
            HexCoord industrialCoord = HexCoord.FromOffset(17, 3);
            Assert.That(session.TryEstablishSpecializedSite(industrialCoord, SpecializedSiteKind.IndustrialDistrict), Is.True);
            ResourceYield afterIndustrial = session.CalculateTurnYield();
            Assert.That(afterIndustrial.Energy, Is.EqualTo(afterMilitary.Energy + 3));

            session.EndTurn();
            Assert.That(session.TurnNumber, Is.EqualTo(2));

            // Upkeep larger than credit income clamps net credits at 0 cleanly without throwing.
            var lowCreditSession = new PlanetTurnSession(
                dimensions,
                terrain,
                new BorderGrid(dimensions),
                HexCoord.FromOffset(6, 6),
                initialStockpile: new ResourceStockpile(materials: 30, energy: 20, credits: 50));
            Assert.That(lowCreditSession.TryEstablishSpecializedSite(HexCoord.FromOffset(6, 6), SpecializedSiteKind.MilitaryZone), Is.True);
            Assert.That(lowCreditSession.CalculateTurnYield().Credits, Is.Zero);
        }
    }
}
