using Civitas.Core.Simulation;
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
            Assert.That(session.Settler.MovementPoints, Is.EqualTo(2));
            Assert.That(session.Settler.MaxMovementPoints, Is.EqualTo(2));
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
        var dimensions = new HexMapDimensions(width: 12, height: 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);

        // Start at (5, 5). Neighbors:
        // East: (6, 5) Grassland (cost 1)
        // NorthEast (odd row 5): (6, 4) Mountain (impassable)
        // NorthWest (odd row 5): (5, 4) Ocean (impassable)
        // West: (4, 5) Coast (impassable)
        // SouthEast (odd row 5): (6, 6) Forest (cost 2)
        // SouthWest (odd row 5): (5, 6) Hills (cost 2)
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

            // Move to East Grassland (cost 1) -> 1 MP remaining.
            HexCoord east = HexCoord.FromOffset(6, 5);
            Assert.That(session.CanMoveSettlerTo(east), Is.True);
            Assert.That(session.TryMoveSettler(east), Is.True);
            Assert.That(session.Settler.Position, Is.EqualTo(east));
            Assert.That(session.Settler.MovementPoints, Is.EqualTo(1));

            // Old far-west tiles dimmed to Explored while new radius 2 is Visible.
            Assert.That(session.Fog.GetVisibility(3, 5), Is.EqualTo(VisibilityState.Explored));
            Assert.That(session.Fog.GetVisibility(8, 5), Is.EqualTo(VisibilityState.Visible));

            // Cannot enter adjacent Forest (6, 6) or adjacent Hills (7, 6) with only 1 MP remaining.
            Assert.That(session.CanMoveSettlerTo(HexCoord.FromOffset(6, 6)), Is.False);
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(6, 6)), Is.False);
            Assert.That(session.CanMoveSettlerTo(HexCoord.FromOffset(7, 6)), Is.False);
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(7, 6)), Is.False);

            // Spend last 1 MP moving East to (7, 5).
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(7, 5)), Is.True);
            Assert.That(session.Settler.MovementPoints, Is.Zero);
            Assert.That(session.GetValidMoveTargets(), Is.Empty);
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(8, 5)), Is.False);

            // EndTurn restores 2 MP and advances TurnNumber.
            session.EndTurn();
            Assert.That(session.TurnNumber, Is.EqualTo(2));
            Assert.That(session.Settler.MovementPoints, Is.EqualTo(2));

            // Now with 2 MP at (7, 5), move SouthWest to (7, 6) Forest (cost 2).
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(7, 6)), Is.True);
            Assert.That(session.Settler.Position, Is.EqualTo(HexCoord.FromOffset(7, 6)));
            Assert.That(session.Settler.MovementPoints, Is.Zero);

            // EndTurn and move East onto adjacent (8, 6) Hills (cost 2).
            session.EndTurn();
            Assert.That(session.TurnNumber, Is.EqualTo(3));
            Assert.That(session.TryMoveSettler(HexCoord.FromOffset(8, 6)), Is.True);
            Assert.That(session.Settler.Position, Is.EqualTo(HexCoord.FromOffset(8, 6)));
            Assert.That(session.Settler.MovementPoints, Is.Zero);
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
}
