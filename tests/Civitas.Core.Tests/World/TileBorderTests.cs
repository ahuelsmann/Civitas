using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.World;

[TestFixture]
internal sealed class TileBorderTests
{
    private static readonly BorderTileKind[] BarrierKinds =
    [
        BorderTileKind.Fence,
        BorderTileKind.Wall,
        BorderTileKind.FortifiedLine,
    ];

    private static readonly MapScale[] ExpectedMapScales =
    [
        MapScale.Planet,
        MapScale.StarSystem,
        MapScale.Galaxy,
        MapScale.City,
    ];

    [Test]
    public void TileBorderStateDefaultAndFactoryMethodsEnforceDomainInvariants()
    {
        TileBorderState defaultState = default;
        TileBorderState customsCrossing = TileBorderState.ForCrossing(BorderCrossingRegime.Customs);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(defaultState, Is.EqualTo(TileBorderState.None));
            Assert.That(defaultState.Kind, Is.EqualTo(BorderTileKind.None));
            Assert.That(defaultState.CrossingRegime, Is.Null);
            Assert.That(defaultState.IsBorderTile, Is.False);
            Assert.That(defaultState.IsBarrier, Is.False);
            Assert.That(defaultState.IsCrossing, Is.False);

            foreach (BorderTileKind barrierKind in BarrierKinds)
            {
                TileBorderState barrier = TileBorderState.ForStructure(barrierKind);
                Assert.That(barrier.Kind, Is.EqualTo(barrierKind));
                Assert.That(barrier.CrossingRegime, Is.Null);
                Assert.That(barrier.IsBorderTile, Is.True);
                Assert.That(barrier.IsBarrier, Is.True);
                Assert.That(barrier.IsCrossing, Is.False);
            }

            Assert.That(customsCrossing.Kind, Is.EqualTo(BorderTileKind.BorderCrossing));
            Assert.That(customsCrossing.CrossingRegime, Is.EqualTo(BorderCrossingRegime.Customs));
            Assert.That(customsCrossing.IsBorderTile, Is.True);
            Assert.That(customsCrossing.IsBarrier, Is.False);
            Assert.That(customsCrossing.IsCrossing, Is.True);

            foreach (BorderCrossingRegime regime in Enum.GetValues<BorderCrossingRegime>())
            {
                TileBorderState crossing = TileBorderState.ForCrossing(regime);
                Assert.That(crossing.Kind, Is.EqualTo(BorderTileKind.BorderCrossing));
                Assert.That(crossing.CrossingRegime, Is.EqualTo(regime));
                Assert.That(crossing.IsCrossing, Is.True);

                TileBorderState updated = customsCrossing.WithCrossingRegime(regime);
                Assert.That(updated, Is.EqualTo(crossing));
            }

            Assert.Throws<ArgumentException>(() => new TileBorderState(BorderTileKind.BorderCrossing));
            Assert.Throws<ArgumentException>(() => new TileBorderState(BorderTileKind.BorderCrossing, null));
            Assert.Throws<ArgumentException>(() => TileBorderState.ForStructure(BorderTileKind.BorderCrossing));
            Assert.Throws<ArgumentException>(() => new TileBorderState(BorderTileKind.Wall, BorderCrossingRegime.Open));
            Assert.Throws<ArgumentException>(() => new TileBorderState(BorderTileKind.None, BorderCrossingRegime.Closed));
            Assert.Throws<InvalidOperationException>(() => TileBorderState.None.WithCrossingRegime(BorderCrossingRegime.Open));
            Assert.Throws<InvalidOperationException>(
                () => TileBorderState.ForStructure(BorderTileKind.Wall).WithCrossingRegime(BorderCrossingRegime.Restricted));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TileBorderState((BorderTileKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => TileBorderState.ForCrossing((BorderCrossingRegime)99));
        }
    }

    [Test]
    public void BorderGridSetGetTryGetAndCountsBehaveConsistently()
    {
        var dimensions = new HexMapDimensions(width: 10, height: 8, wrapsEastWest: true);
        var grid = new BorderGrid(dimensions);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(grid.CountBorderTiles(), Is.Zero);
            Assert.That(grid.Tiles.Length, Is.EqualTo(dimensions.TotalTiles));

            grid.SetTile(2, 3, TileBorderState.ForStructure(BorderTileKind.Fence));
            grid.SetTile(HexCoord.FromOffset(3, 3), TileBorderState.ForStructure(BorderTileKind.Wall));
            grid.SetTile(4, 3, TileBorderState.ForCrossing(BorderCrossingRegime.Restricted));

            Assert.That(grid.GetTile(2, 3).Kind, Is.EqualTo(BorderTileKind.Fence));
            Assert.That(grid.GetTile(3, 3).Kind, Is.EqualTo(BorderTileKind.Wall));
            Assert.That(grid.GetTile(HexCoord.FromOffset(4, 3)).CrossingRegime, Is.EqualTo(BorderCrossingRegime.Restricted));
            Assert.That(grid.CountBorderTiles(), Is.EqualTo(3));
            Assert.That(grid.CountTiles(BorderTileKind.Fence), Is.EqualTo(1));
            Assert.That(grid.CountTiles(BorderTileKind.Wall), Is.EqualTo(1));
            Assert.That(grid.CountTiles(BorderTileKind.BorderCrossing), Is.EqualTo(1));
            Assert.That(grid.CountTiles(BorderTileKind.None), Is.EqualTo(dimensions.TotalTiles - 3));

            Assert.That(grid.TryGetTile(HexCoord.FromOffset(12, 3), out TileBorderState wrappedRead), Is.True);
            Assert.That(wrappedRead.Kind, Is.EqualTo(BorderTileKind.Fence));

            Assert.That(grid.TryGetTile(HexCoord.FromOffset(2, -1), out _), Is.False);
            Assert.That(grid.TryGetTile(HexCoord.FromOffset(2, 8), out _), Is.False);

            ArgumentOutOfRangeException? colEx = Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetTile(-1, 0));
            Assert.That(colEx?.ParamName, Is.EqualTo("col"));
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetTile(10, 0));
            ArgumentOutOfRangeException? rowEx = Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetTile(0, 8));
            Assert.That(rowEx?.ParamName, Is.EqualTo("row"));
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetConnectionMask(-1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetConnectionMask(10, 0));
            ArgumentOutOfRangeException? maskRowEx = Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetConnectionMask(0, -1));
            Assert.That(maskRowEx?.ParamName, Is.EqualTo("row"));
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetTile(HexCoord.FromOffset(0, -1)));
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.CountTiles((BorderTileKind)77));

            grid.Clear();
            Assert.That(grid.CountBorderTiles(), Is.Zero);
        }
    }

    [Test]
    public void BorderGridConnectionMasksConnectContiguousBordersAndCrossingsReciprocally()
    {
        var dimensions = new HexMapDimensions(width: 10, height: 8, wrapsEastWest: true);
        var grid = new BorderGrid(dimensions);

        // Build a contiguous frontier line from (4, 2) -> (4, 3) -> (4, 4) -> (3, 4)
        // with a BorderCrossing embedded at (4, 3).
        grid.SetTile(4, 2, TileBorderState.ForStructure(BorderTileKind.Fence));
        grid.SetTile(4, 3, TileBorderState.ForCrossing(BorderCrossingRegime.Customs));
        grid.SetTile(4, 4, TileBorderState.ForStructure(BorderTileKind.FortifiedLine));
        grid.SetTile(3, 4, TileBorderState.ForStructure(BorderTileKind.Wall));

        using (Assert.EnterMultipleScope())
        {
            // Adjacent non-border tile remains unconnected.
            Assert.That(grid.GetConnectionMask(3, 3), Is.EqualTo(HexEdgeMask.None));
            Assert.That(grid.GetConnectionMask(5, 3), Is.EqualTo(HexEdgeMask.None));

            // (4, 2) even row connects SouthEast to (4, 3).
            HexEdgeMask fenceMask = grid.GetConnectionMask(4, 2);
            Assert.That(fenceMask, Is.EqualTo(HexEdgeMask.ForDirection(HexDirection.SouthEast)));

            // (4, 3) odd row BorderCrossing connects NorthWest to (4, 2) and SouthWest to (4, 4).
            HexEdgeMask crossingMask = grid.GetConnectionMask(4, 3);
            Assert.That(
                crossingMask,
                Is.EqualTo(HexEdgeMask.ForDirection(HexDirection.NorthWest) | HexEdgeMask.ForDirection(HexDirection.SouthWest)));

            // (4, 4) even row connects NorthEast to (4, 3) and West to (3, 4).
            HexEdgeMask fortMask = grid.GetConnectionMask(4, 4);
            Assert.That(
                fortMask,
                Is.EqualTo(HexEdgeMask.ForDirection(HexDirection.NorthEast) | HexEdgeMask.ForDirection(HexDirection.West)));

            // (3, 4) connects East to (4, 4).
            HexEdgeMask wallMask = grid.GetConnectionMask(3, 4);
            Assert.That(wallMask, Is.EqualTo(HexEdgeMask.ForDirection(HexDirection.East)));

            // Verify global reciprocity invariant for every tile and every resolvable neighbor.
            for (int row = 0; row < dimensions.Height; row++)
            {
                for (int col = 0; col < dimensions.Width; col++)
                {
                    HexCoord coord = HexCoord.FromOffset(col, row);
                    HexEdgeMask mask = grid.GetConnectionMask(coord);

                    foreach (HexDirection dir in HexDirectionExtensions.All)
                    {
                        if (!dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor))
                        {
                            Assert.That(mask.HasEdge(dir), Is.False);
                            continue;
                        }

                        HexEdgeMask neighborMask = grid.GetConnectionMask(neighbor);
                        Assert.That(mask.HasReciprocalEdgeWith(neighborMask, dir), Is.True);
                    }
                }
            }
        }
    }

    [Test]
    public void BorderGridConnectionMasksWrapAcrossEastWestCylindricalSeam()
    {
        var dimensions = new HexMapDimensions(width: 8, height: 6, wrapsEastWest: true);
        var grid = new BorderGrid(dimensions);

        // Place a border crossing at col = 0, row = 2 (even row) and wall at col = 7, row = 2 + NorthWest neighbor (7, 1).
        grid.SetTile(0, 2, TileBorderState.ForCrossing(BorderCrossingRegime.Open));
        grid.SetTile(7, 2, TileBorderState.ForStructure(BorderTileKind.Wall));
        grid.SetTile(7, 1, TileBorderState.ForStructure(BorderTileKind.FortifiedLine));

        HexEdgeMask westSeamMask = grid.GetConnectionMask(0, 2);
        HexEdgeMask eastSeamMask = grid.GetConnectionMask(7, 2);
        HexEdgeMask northWestSeamMask = grid.GetConnectionMask(7, 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(westSeamMask.HasEdge(HexDirection.West), Is.True);
            Assert.That(westSeamMask.HasEdge(HexDirection.NorthWest), Is.True);
            Assert.That(westSeamMask.EdgeCount, Is.EqualTo(2));

            Assert.That(eastSeamMask.HasEdge(HexDirection.East), Is.True);
            Assert.That(eastSeamMask.HasEdge(HexDirection.NorthEast), Is.True);
            Assert.That(westSeamMask.HasReciprocalEdgeWith(eastSeamMask, HexDirection.West), Is.True);

            Assert.That(northWestSeamMask.HasEdge(HexDirection.SouthEast), Is.True);
            Assert.That(northWestSeamMask.HasEdge(HexDirection.SouthWest), Is.True);
            Assert.That(westSeamMask.HasReciprocalEdgeWith(northWestSeamMask, HexDirection.NorthWest), Is.True);

            // Verify static span helper produces identical masks.
            Assert.That(
                BorderGrid.ComputeConnectionMask(dimensions, grid.Tiles, HexCoord.FromOffset(0, 2)),
                Is.EqualTo(westSeamMask));

            Assert.Throws<ArgumentException>(
                () => BorderGrid.ComputeConnectionMask(dimensions, [], HexCoord.Origin));
        }
    }

    [Test]
    public void BorderGridNonWrappingMapDoesNotConnectAcrossEastWestBoundaries()
    {
        var dimensions = new HexMapDimensions(width: 8, height: 6, wrapsEastWest: false);
        var grid = new BorderGrid(dimensions);

        grid.SetTile(0, 2, TileBorderState.ForStructure(BorderTileKind.Wall));
        grid.SetTile(7, 2, TileBorderState.ForStructure(BorderTileKind.Wall));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(grid.GetConnectionMask(0, 2), Is.EqualTo(HexEdgeMask.None));
            Assert.That(grid.GetConnectionMask(7, 2), Is.EqualTo(HexEdgeMask.None));
            Assert.That(grid.TryGetTile(HexCoord.FromOffset(-1, 2), out _), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetTile(HexCoord.FromOffset(8, 2)));
        }
    }

    [Test]
    public void MapScaleDefinesPlanetStarSystemAndGalaxyValues()
    {
        MapScale[] scales = Enum.GetValues<MapScale>();

        Assert.That(scales, Is.EqualTo(ExpectedMapScales));
    }
}
