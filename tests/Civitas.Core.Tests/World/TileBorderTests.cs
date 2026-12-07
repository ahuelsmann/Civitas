using Civitas.Core.World;
using Xunit;

namespace Civitas.Core.Tests.World;

public sealed class TileBorderTests
{
    [Fact]
    public void TileBorderStateDefaultAndFactoryMethodsEnforceDomainInvariants()
    {
        TileBorderState defaultState = default;
        Assert.Equal(TileBorderState.None, defaultState);
        Assert.Equal(BorderTileKind.None, defaultState.Kind);
        Assert.Null(defaultState.CrossingRegime);
        Assert.False(defaultState.IsBorderTile);
        Assert.False(defaultState.IsBarrier);
        Assert.False(defaultState.IsCrossing);

        foreach (BorderTileKind barrierKind in new[]
        {
            BorderTileKind.Fence,
            BorderTileKind.Wall,
            BorderTileKind.FortifiedLine,
        })
        {
            TileBorderState barrier = TileBorderState.ForStructure(barrierKind);
            Assert.Equal(barrierKind, barrier.Kind);
            Assert.Null(barrier.CrossingRegime);
            Assert.True(barrier.IsBorderTile);
            Assert.True(barrier.IsBarrier);
            Assert.False(barrier.IsCrossing);
        }

        TileBorderState customsCrossing = TileBorderState.ForCrossing(BorderCrossingRegime.Customs);
        Assert.Equal(BorderTileKind.BorderCrossing, customsCrossing.Kind);
        Assert.Equal(BorderCrossingRegime.Customs, customsCrossing.CrossingRegime);
        Assert.True(customsCrossing.IsBorderTile);
        Assert.False(customsCrossing.IsBarrier);
        Assert.True(customsCrossing.IsCrossing);

        foreach (BorderCrossingRegime regime in Enum.GetValues<BorderCrossingRegime>())
        {
            TileBorderState crossing = TileBorderState.ForCrossing(regime);
            Assert.Equal(BorderTileKind.BorderCrossing, crossing.Kind);
            Assert.Equal(regime, crossing.CrossingRegime);
            Assert.True(crossing.IsCrossing);

            TileBorderState updated = customsCrossing.WithCrossingRegime(regime);
            Assert.Equal(crossing, updated);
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

    [Fact]
    public void BorderGridSetGetTryGetAndCountsBehaveConsistently()
    {
        var dimensions = new HexMapDimensions(width: 10, height: 8, wrapsEastWest: true);
        var grid = new BorderGrid(dimensions);

        Assert.Equal(0, grid.CountBorderTiles());
        Assert.Equal(dimensions.TotalTiles, grid.Tiles.Length);

        grid.SetTile(2, 3, TileBorderState.ForStructure(BorderTileKind.Fence));
        grid.SetTile(HexCoord.FromOffset(3, 3), TileBorderState.ForStructure(BorderTileKind.Wall));
        grid.SetTile(4, 3, TileBorderState.ForCrossing(BorderCrossingRegime.Restricted));

        Assert.Equal(BorderTileKind.Fence, grid.GetTile(2, 3).Kind);
        Assert.Equal(BorderTileKind.Wall, grid.GetTile(3, 3).Kind);
        Assert.Equal(BorderCrossingRegime.Restricted, grid.GetTile(HexCoord.FromOffset(4, 3)).CrossingRegime);
        Assert.Equal(3, grid.CountBorderTiles());
        Assert.Equal(1, grid.CountTiles(BorderTileKind.Fence));
        Assert.Equal(1, grid.CountTiles(BorderTileKind.Wall));
        Assert.Equal(1, grid.CountTiles(BorderTileKind.BorderCrossing));
        Assert.Equal(dimensions.TotalTiles - 3, grid.CountTiles(BorderTileKind.None));

        Assert.True(grid.TryGetTile(HexCoord.FromOffset(12, 3), out TileBorderState wrappedRead));
        Assert.Equal(BorderTileKind.Fence, wrappedRead.Kind);

        Assert.False(grid.TryGetTile(HexCoord.FromOffset(2, -1), out _));
        Assert.False(grid.TryGetTile(HexCoord.FromOffset(2, 8), out _));

        ArgumentOutOfRangeException colEx = Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetTile(-1, 0));
        Assert.Equal("col", colEx.ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetTile(10, 0));
        ArgumentOutOfRangeException rowEx = Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetTile(0, 8));
        Assert.Equal("row", rowEx.ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetConnectionMask(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetConnectionMask(10, 0));
        ArgumentOutOfRangeException maskRowEx = Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetConnectionMask(0, -1));
        Assert.Equal("row", maskRowEx.ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetTile(HexCoord.FromOffset(0, -1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.CountTiles((BorderTileKind)77));

        grid.Clear();
        Assert.Equal(0, grid.CountBorderTiles());
    }

    [Fact]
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

        // Adjacent non-border tile remains unconnected.
        Assert.Equal(HexEdgeMask.None, grid.GetConnectionMask(3, 3));
        Assert.Equal(HexEdgeMask.None, grid.GetConnectionMask(5, 3));

        // (4, 2) even row connects SouthEast to (4, 3).
        HexEdgeMask fenceMask = grid.GetConnectionMask(4, 2);
        Assert.Equal(HexEdgeMask.ForDirection(HexDirection.SouthEast), fenceMask);

        // (4, 3) odd row BorderCrossing connects NorthWest to (4, 2) and SouthWest to (4, 4).
        HexEdgeMask crossingMask = grid.GetConnectionMask(4, 3);
        Assert.Equal(
            HexEdgeMask.ForDirection(HexDirection.NorthWest) | HexEdgeMask.ForDirection(HexDirection.SouthWest),
            crossingMask);

        // (4, 4) even row connects NorthEast to (4, 3) and West to (3, 4).
        HexEdgeMask fortMask = grid.GetConnectionMask(4, 4);
        Assert.Equal(
            HexEdgeMask.ForDirection(HexDirection.NorthEast) | HexEdgeMask.ForDirection(HexDirection.West),
            fortMask);

        // (3, 4) connects East to (4, 4).
        HexEdgeMask wallMask = grid.GetConnectionMask(3, 4);
        Assert.Equal(HexEdgeMask.ForDirection(HexDirection.East), wallMask);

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
                        Assert.False(mask.HasEdge(dir));
                        continue;
                    }

                    HexEdgeMask neighborMask = grid.GetConnectionMask(neighbor);
                    Assert.True(mask.HasReciprocalEdgeWith(neighborMask, dir));
                }
            }
        }
    }

    [Fact]
    public void BorderGridConnectionMasksWrapAcrossEastWestCylindricalSeam()
    {
        var dimensions = new HexMapDimensions(width: 8, height: 6, wrapsEastWest: true);
        var grid = new BorderGrid(dimensions);

        // Place a border crossing at col = 0, row = 2 (even row) and wall at col = 7, row = 2 + NorthWest neighbor (7, 1).
        grid.SetTile(0, 2, TileBorderState.ForCrossing(BorderCrossingRegime.Open));
        grid.SetTile(7, 2, TileBorderState.ForStructure(BorderTileKind.Wall));
        grid.SetTile(7, 1, TileBorderState.ForStructure(BorderTileKind.FortifiedLine));

        HexEdgeMask westSeamMask = grid.GetConnectionMask(0, 2);
        Assert.True(westSeamMask.HasEdge(HexDirection.West));
        Assert.True(westSeamMask.HasEdge(HexDirection.NorthWest));
        Assert.Equal(2, westSeamMask.EdgeCount);

        HexEdgeMask eastSeamMask = grid.GetConnectionMask(7, 2);
        Assert.True(eastSeamMask.HasEdge(HexDirection.East));
        Assert.True(eastSeamMask.HasEdge(HexDirection.NorthEast));
        Assert.True(westSeamMask.HasReciprocalEdgeWith(eastSeamMask, HexDirection.West));

        HexEdgeMask northWestSeamMask = grid.GetConnectionMask(7, 1);
        Assert.True(northWestSeamMask.HasEdge(HexDirection.SouthEast));
        Assert.True(northWestSeamMask.HasEdge(HexDirection.SouthWest));
        Assert.True(westSeamMask.HasReciprocalEdgeWith(northWestSeamMask, HexDirection.NorthWest));

        // Verify static span helper produces identical masks.
        Assert.Equal(
            westSeamMask,
            BorderGrid.ComputeConnectionMask(dimensions, grid.Tiles, HexCoord.FromOffset(0, 2)));

        Assert.Throws<ArgumentException>(
            () => BorderGrid.ComputeConnectionMask(dimensions, [], HexCoord.Origin));
    }

    [Fact]
    public void BorderGridNonWrappingMapDoesNotConnectAcrossEastWestBoundaries()
    {
        var dimensions = new HexMapDimensions(width: 8, height: 6, wrapsEastWest: false);
        var grid = new BorderGrid(dimensions);

        grid.SetTile(0, 2, TileBorderState.ForStructure(BorderTileKind.Wall));
        grid.SetTile(7, 2, TileBorderState.ForStructure(BorderTileKind.Wall));

        Assert.Equal(HexEdgeMask.None, grid.GetConnectionMask(0, 2));
        Assert.Equal(HexEdgeMask.None, grid.GetConnectionMask(7, 2));
        Assert.False(grid.TryGetTile(HexCoord.FromOffset(-1, 2), out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetTile(HexCoord.FromOffset(8, 2)));
    }

    [Fact]
    public void MapScaleDefinesPlanetStarSystemAndGalaxyValues()
    {
        MapScale[] scales = Enum.GetValues<MapScale>();

        Assert.Equal([MapScale.Planet, MapScale.StarSystem, MapScale.Galaxy], scales);
    }
}
