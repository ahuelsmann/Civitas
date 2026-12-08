using Civitas.Core.Simulation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Simulation;

[TestFixture]
internal sealed class HexPathfinderTests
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
    public void FindLandPathValidatesInputsAndRejectsInvalidOrImpassableEndpoints()
    {
        var dimensions = new HexMapDimensions(width: 12, height: 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);
        SetTerrain(dimensions, terrain, 3, 3, TerrainKind.Mountain);
        SetTerrain(dimensions, terrain, 3, 4, TerrainKind.Ocean);
        SetTerrain(dimensions, terrain, 3, 5, TerrainKind.Coast);

        HexCoord valid = HexCoord.FromOffset(5, 5);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => HexPathfinder.FindLandPath(null!, terrain, valid, valid, 24));
            Assert.Throws<ArgumentOutOfRangeException>(() => HexPathfinder.FindLandPath(dimensions, terrain, valid, valid, -1));
            Assert.Throws<ArgumentException>(() => HexPathfinder.FindLandPath(dimensions, [TerrainKind.Grassland], valid, valid, 24));

            // Out-of-bounds start or goal (beyond North/South poles).
            HexPathResult oobStart = HexPathfinder.FindLandPath(dimensions, terrain, HexCoord.FromOffset(5, -1), valid, 24);
            HexPathResult oobGoal = HexPathfinder.FindLandPath(dimensions, terrain, valid, HexCoord.FromOffset(5, 10), 24);
            Assert.That(oobStart.IsReachable, Is.False);
            Assert.That(oobStart.Steps, Is.Empty);
            Assert.That(oobStart.TotalCost, Is.Zero);
            Assert.That(oobGoal.IsReachable, Is.False);

            // Impassable start or goal (Mountain, Ocean, Coast).
            Assert.That(HexPathfinder.FindLandPath(dimensions, terrain, HexCoord.FromOffset(3, 3), valid, 24).IsReachable, Is.False);
            Assert.That(HexPathfinder.FindLandPath(dimensions, terrain, valid, HexCoord.FromOffset(3, 3), 24).IsReachable, Is.False);
            Assert.That(HexPathfinder.FindLandPath(dimensions, terrain, valid, HexCoord.FromOffset(3, 4), 24).IsReachable, Is.False);
            Assert.That(HexPathfinder.FindLandPath(dimensions, terrain, valid, HexCoord.FromOffset(3, 5), 24).IsReachable, Is.False);

            // Start == goal returns empty 0-cost reachable result (even with maxSteps == 0 and non-canonical wrapping).
            HexPathResult sameTile = HexPathfinder.FindLandPath(dimensions, terrain, valid, HexCoord.FromOffset(5 + 12, 5), 0);
            Assert.That(sameTile.IsReachable, Is.True);
            Assert.That(sameTile.Steps, Is.Empty);
            Assert.That(sameTile.TotalCost, Is.Zero);

            // HexPathResult defensively copies mutable step collections (even ReadOnlyCollection views) passed directly or via 'with'.
            var mutable = new List<HexCoord> { HexCoord.FromOffset(6, 5) };
            var liveView = mutable.AsReadOnly();
            var constructed = new HexPathResult(isReachable: true, steps: liveView, totalCost: 1);
            var mutatedViaWith = sameTile with { Steps = liveView, TotalCost = 1 };
            mutable.Clear();
            Assert.That(constructed.Steps, Has.Count.EqualTo(1));
            Assert.That(mutatedViaWith.Steps, Has.Count.EqualTo(1));
            Assert.Throws<ArgumentNullException>(() => new HexPathResult(true, null!, 0));
            Assert.Throws<ArgumentNullException>(() => _ = sameTile with { Steps = null! });
            Assert.Throws<ArgumentOutOfRangeException>(() => new HexPathResult(true, [], -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = sameTile with { TotalCost = -1 });

            // Non-zero distance with maxSteps == 0 is unreachable.
            HexPathResult zeroBudget = HexPathfinder.FindLandPath(dimensions, terrain, valid, HexCoord.FromOffset(6, 5), 0);
            Assert.That(zeroBudget.IsReachable, Is.False);
        }
    }

    [Test]
    public void FindLandPathFindsDeterministicShortestPathAroundObstaclesAndRespectsMaxSteps()
    {
        var dimensions = new HexMapDimensions(width: 12, height: 10, wrapsEastWest: false);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);

        // Make Forest and Hills passable at 1 MP each, and place a Mountain/Ocean barrier between (2, 4) and (5, 4).
        SetTerrain(dimensions, terrain, 3, 4, TerrainKind.Mountain);
        SetTerrain(dimensions, terrain, 4, 4, TerrainKind.Ocean);
        SetTerrain(dimensions, terrain, 4, 3, TerrainKind.Coast);
        SetTerrain(dimensions, terrain, 3, 5, TerrainKind.Forest);
        SetTerrain(dimensions, terrain, 4, 5, TerrainKind.Hills);

        HexCoord start = HexCoord.FromOffset(2, 4);
        HexCoord goal = HexCoord.FromOffset(5, 4);

        HexPathResult path = HexPathfinder.FindLandPath(dimensions, terrain, start, goal, maxSteps: 24);
        HexPathResult repeat = HexPathfinder.FindLandPath(dimensions, terrain, start, goal, maxSteps: 24);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(path.IsReachable, Is.True);
            Assert.That(path.TotalCost, Is.EqualTo(4));
            Assert.That(path.Steps, Has.Count.EqualTo(4));
            Assert.That(path.Steps[0], Is.Not.EqualTo(start));
            Assert.That(path.Steps[^1], Is.EqualTo(goal));
            Assert.That(path.Steps, Is.EqualTo(repeat.Steps));

            // Every step must be passable and contiguous.
            HexCoord previous = start;
            foreach (HexCoord step in path.Steps)
            {
                Assert.That(previous.DistanceTo(step), Is.EqualTo(1));
                (int col, int row) = step.ToOffset();
                Assert.That(terrain[(row * dimensions.Width) + col].IsPassableByLandUnit(), Is.True);
                previous = step;
            }

            // Exact step budget succeeds; one fewer step is unreachable.
            Assert.That(HexPathfinder.FindLandPath(dimensions, terrain, start, goal, maxSteps: 4).IsReachable, Is.True);
            Assert.That(HexPathfinder.FindLandPath(dimensions, terrain, start, goal, maxSteps: 3).IsReachable, Is.False);
        }
    }

    [Test]
    public void FindLandPathWrapsAcrossEastWestSeamAndRejectsEnclosedIslands()
    {
        var wrapping = new HexMapDimensions(width: 22, height: 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(wrapping);

        // From (1, 5) to (20, 5): shortest path wraps West across seam (1,5)->(0,5)->(21,5)->(20,5) in 3 steps.
        HexCoord start = HexCoord.FromOffset(1, 5);
        HexCoord goal = HexCoord.FromOffset(20, 5);
        HexPathResult wrappedPath = HexPathfinder.FindLandPath(wrapping, terrain, start, goal, maxSteps: 24);

        // Enclose (10, 5) completely with impassable Mountain/Ocean/Coast ring.
        HexCoord islandGoal = HexCoord.FromOffset(10, 5);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            Assert.That(wrapping.TryResolveNeighbor(islandGoal, dir, out HexCoord ringTile), Is.True);
            (int rCol, int rRow) = ringTile.ToOffset();
            SetTerrain(wrapping, terrain, rCol, rRow, TerrainKind.Mountain);
        }

        HexPathResult blocked = HexPathfinder.FindLandPath(wrapping, terrain, start, islandGoal, maxSteps: 24);

        // On non-wrapping map, (1, 5) -> (20, 5) takes 19 steps East instead of 3 across seam.
        var nonWrapping = new HexMapDimensions(width: 22, height: 10, wrapsEastWest: false);
        TerrainKind[] nonWrapTerrain = CreateGrasslandTerrain(nonWrapping);
        HexPathResult nonWrapShortBudget = HexPathfinder.FindLandPath(nonWrapping, nonWrapTerrain, start, goal, maxSteps: 5);
        HexPathResult nonWrapFullBudget = HexPathfinder.FindLandPath(nonWrapping, nonWrapTerrain, start, goal, maxSteps: 24);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(wrappedPath.IsReachable, Is.True);
            Assert.That(wrappedPath.TotalCost, Is.EqualTo(3));
            Assert.That(
                wrappedPath.Steps,
                Is.EqualTo(new[]
                {
                    HexCoord.FromOffset(0, 5),
                    HexCoord.FromOffset(21, 5),
                    HexCoord.FromOffset(20, 5),
                }));

            Assert.That(blocked.IsReachable, Is.False);
            Assert.That(blocked.Steps, Is.Empty);
            Assert.That(blocked.TotalCost, Is.Zero);

            Assert.That(nonWrapShortBudget.IsReachable, Is.False);
            Assert.That(nonWrapFullBudget.IsReachable, Is.True);
            Assert.That(nonWrapFullBudget.TotalCost, Is.EqualTo(19));
        }
    }
}
