using Civitas.Core.Simulation;
using Civitas.Core.World;
using Xunit;

namespace Civitas.Core.Tests.World;

public sealed class HexTopologyTests
{
    [Fact]
    public void HexDirectionAllContainsSixDistinctClockwiseDirections()
    {
        ReadOnlySpan<HexDirection> all = HexDirectionExtensions.All;

        Assert.Equal(6, all.Length);
        Assert.Equal(HexDirection.NorthEast, all[0]);
        Assert.Equal(HexDirection.East, all[1]);
        Assert.Equal(HexDirection.SouthEast, all[2]);
        Assert.Equal(HexDirection.SouthWest, all[3]);
        Assert.Equal(HexDirection.West, all[4]);
        Assert.Equal(HexDirection.NorthWest, all[5]);
    }

    [Fact]
    public void HexDirectionOppositeAndRotationsAreSymmetricInvariants()
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            HexDirection opposite = dir.Opposite();
            Assert.NotEqual(dir, opposite);
            Assert.Equal(dir, opposite.Opposite());
            Assert.Equal(dir, dir.RotateClockwise().RotateCounterClockwise());
            Assert.Equal(opposite, dir.RotateClockwise().RotateClockwise().RotateClockwise());
        }
    }

    [Fact]
    public void HexDirectionOutOfRangeThrowsArgumentOutOfRangeException()
    {
        const HexDirection invalid = (HexDirection)99;

        Assert.Throws<ArgumentOutOfRangeException>(() => invalid.Opposite());
        Assert.Throws<ArgumentOutOfRangeException>(() => invalid.RotateClockwise());
        Assert.Throws<ArgumentOutOfRangeException>(() => invalid.RotateCounterClockwise());
        Assert.Throws<ArgumentOutOfRangeException>(() => HexCoord.Origin.Neighbor(invalid));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(7, -3)]
    [InlineData(-12, 19)]
    [InlineData(255, 159)]
    public void HexCoordCubeSumInvariantAlwaysEqualsZero(int q, int r)
    {
        var hex = new HexCoord(q, r);

        Assert.Equal(0, hex.Q + hex.R + hex.S);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(-4, 7)]
    [InlineData(13, -8)]
    public void HexCoordNeighborSymmetrySteppingThereAndOppositeReturnsOrigin(int q, int r)
    {
        var origin = new HexCoord(q, r);

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            HexCoord neighbor = origin.Neighbor(dir);
            Assert.Equal(1, origin.DistanceTo(neighbor));
            Assert.Equal(1, neighbor.DistanceTo(origin));
            Assert.Equal(origin, neighbor.Neighbor(dir.Opposite()));
        }
    }

    [Fact]
    public void HexCoordDistanceToSatisfiesMetricSpaceAxiomsAndLargeCoordinateSafety()
    {
        var a = new HexCoord(-5, 9);
        var b = new HexCoord(4, -2);
        var c = new HexCoord(11, 3);

        Assert.Equal(0, a.DistanceTo(a));
        Assert.Equal(a.DistanceTo(b), b.DistanceTo(a));
        Assert.True(a.DistanceTo(c) <= a.DistanceTo(b) + b.DistanceTo(c));

        var farWest = new HexCoord(-1_000_000_000, 0);
        var farEast = new HexCoord(1_000_000_000, 0);
        Assert.Equal(2_000_000_000, farWest.DistanceTo(farEast));
    }

    [Fact]
    public void HexCoordExtremeCoordinateOverflowThrowsOverflowExceptionInsteadOfWrapping()
    {
        var maxEast = new HexCoord(int.MaxValue, 0);
        var minWest = new HexCoord(int.MinValue, 0);
        var minusOneWest = new HexCoord(-1, 0);

        Assert.Equal(2_147_483_648L, maxEast.LongDistanceTo(minusOneWest));
        Assert.Throws<OverflowException>(() => maxEast.DistanceTo(minusOneWest));
        Assert.Throws<OverflowException>(() => minWest.S);
        Assert.Throws<OverflowException>(() => maxEast.Neighbor(HexDirection.East));
        Assert.Throws<OverflowException>(() => minWest.Neighbor(HexDirection.West));
        Assert.Throws<OverflowException>(() => new HexCoord(int.MaxValue, 2).ToOffset());
        Assert.Throws<OverflowException>(() => HexCoord.FromOffset(int.MaxValue, -2));
    }

    [Fact]
    public void HexCoordOddROffsetConversionRoundtripsAcrossNegativeZeroAndPositiveGrid()
    {
        for (int row = -9; row <= 9; row++)
        {
            for (int col = -9; col <= 9; col++)
            {
                HexCoord axial = HexCoord.FromOffset(col, row);
                (int roundtripCol, int roundtripRow) = axial.ToOffset();

                Assert.Equal(col, roundtripCol);
                Assert.Equal(row, roundtripRow);
            }
        }
    }

    [Fact]
    public void HexEdgeMaskSharedEdgeOperationsMaintainReciprocalBorderSymmetry()
    {
        HexEdgeMask westState = HexEdgeMask.None;
        HexEdgeMask eastState = HexEdgeMask.None;

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            (HexEdgeMask updatedTile, HexEdgeMask updatedNeighbor) =
                HexEdgeMask.WithSharedEdge(westState, eastState, dir);

            Assert.True(updatedTile.HasEdge(dir));
            Assert.True(updatedNeighbor.HasEdge(dir.Opposite()));
            Assert.True(updatedTile.HasReciprocalEdgeWith(updatedNeighbor, dir));
            Assert.True(updatedNeighbor.HasReciprocalEdgeWith(updatedTile, dir.Opposite()));
            Assert.Equal(1, updatedTile.EdgeCount);
            Assert.Equal(1, updatedNeighbor.EdgeCount);

            Assert.False(updatedTile.HasReciprocalEdgeWith(HexEdgeMask.None, dir));

            (HexEdgeMask clearedTile, HexEdgeMask clearedNeighbor) =
                HexEdgeMask.WithoutSharedEdge(updatedTile, updatedNeighbor, dir);

            Assert.False(clearedTile.Any);
            Assert.False(clearedNeighbor.Any);
            Assert.Equal(HexEdgeMask.None, clearedTile);
            Assert.Equal(HexEdgeMask.None, clearedNeighbor);
        }
    }

    [Fact]
    public void HexEdgeMaskBitwiseAndEdgesValidationEnforcesSixBitDomain()
    {
        HexEdgeMask ne = HexEdgeMask.ForDirection(HexDirection.NorthEast);
        HexEdgeMask sw = HexEdgeMask.ForDirection(HexDirection.SouthWest);
        HexEdgeMask combined = ne | sw;

        Assert.Equal(2, combined.EdgeCount);
        Assert.Equal(HexEdges.NorthEast | HexEdges.SouthWest, combined.Edges);
        Assert.Equal(ne, combined & HexEdgeMask.FromEdges(HexEdges.NorthEast));
        Assert.Equal(6, HexEdgeMask.All.EdgeCount);

        Assert.Throws<ArgumentOutOfRangeException>(() => HexEdgeMask.FromBits(0x40));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexEdgeMask.FromEdges((HexEdges)0x80));
    }

    [Fact]
    public void HexMapDimensionsCylindricalEastWestWrapAndPolarBoundsAreExactAndSymmetric()
    {
        var map = new HexMapDimensions(width: 8, height: 6, wrapsEastWest: true);

        Assert.Equal(7, map.WrapOffsetColumn(-1));
        Assert.Equal(0, map.WrapOffsetColumn(8));
        Assert.Equal(5, map.WrapOffsetColumn(-11));

        HexCoord northEdge = HexCoord.FromOffset(3, 0);
        Assert.False(map.TryResolveNeighbor(northEdge, HexDirection.NorthEast, out _));
        Assert.False(map.TryResolveNeighbor(northEdge, HexDirection.NorthWest, out _));
        Assert.True(map.TryResolveNeighbor(northEdge, HexDirection.East, out _));

        HexCoord southEdge = HexCoord.FromOffset(3, map.Height - 1);
        Assert.False(map.TryResolveNeighbor(southEdge, HexDirection.SouthEast, out _));
        Assert.False(map.TryResolveNeighbor(southEdge, HexDirection.SouthWest, out _));

        for (int row = 0; row < map.Height; row++)
        {
            for (int col = 0; col < map.Width; col++)
            {
                HexCoord origin = HexCoord.FromOffset(col, row);

                foreach (HexDirection dir in HexDirectionExtensions.All)
                {
                    if (!map.TryResolveNeighbor(origin, dir, out HexCoord neighbor))
                    {
                        continue;
                    }

                    (int nCol, int nRow) = neighbor.ToOffset();
                    Assert.True(map.IsOffsetInBounds(nCol, nRow));

                    Assert.True(map.TryResolveNeighbor(neighbor, dir.Opposite(), out HexCoord backToOrigin));
                    Assert.Equal(origin, backToOrigin);
                }
            }
        }
    }

    [Fact]
    public void HexMapDimensionsNonWrappingMapRejectsEastAndWestEdgeCrossings()
    {
        var bounded = new HexMapDimensions(width: 8, height: 6, wrapsEastWest: false);

        HexCoord westEdgeEvenRow = HexCoord.FromOffset(0, 0);
        Assert.False(bounded.TryResolveNeighbor(westEdgeEvenRow, HexDirection.West, out _));
        Assert.False(bounded.TryResolveNeighbor(westEdgeEvenRow, HexDirection.SouthWest, out _));

        HexCoord eastEdgeOddRow = HexCoord.FromOffset(7, 1);
        Assert.False(bounded.TryResolveNeighbor(eastEdgeOddRow, HexDirection.East, out _));
        Assert.False(bounded.TryResolveNeighbor(eastEdgeOddRow, HexDirection.NorthEast, out _));
    }

    [Fact]
    public void HexMapDimensionsPresetsChunkIndexingAndMaxDimensionBoundsBehaveExpectedly()
    {
        Assert.Equal(2, HexMapDimensions.MinDimension);
        Assert.Equal(16_384, HexMapDimensions.MaxDimension);
        Assert.Equal(32, HexMapDimensions.ChunkSize);
        Assert.Equal(1024, HexMapDimensions.TilesPerChunk);

        Assert.Equal((2, 1), (HexMapDimensions.Compact.ChunkColumns, HexMapDimensions.Compact.ChunkRows));
        Assert.Equal((8, 5), (HexMapDimensions.Epic.ChunkColumns, HexMapDimensions.Epic.ChunkRows));
        Assert.Equal((12, 8), (HexMapDimensions.Gigantic.ChunkColumns, HexMapDimensions.Gigantic.ChunkRows));
        Assert.Equal(98_304, HexMapDimensions.Gigantic.TotalTiles);

        var minMap = new HexMapDimensions(HexMapDimensions.MinDimension, HexMapDimensions.MinDimension);
        Assert.Equal(4, minMap.TotalTiles);
        Assert.Equal(1, minMap.ChunkColumns);
        Assert.Equal(1, minMap.ChunkRows);
        Assert.Equal(1, minMap.TotalChunks);

        Assert.Equal(int.MaxValue, new HexCoord(int.MinValue, 1).S);

        var maxMap = new HexMapDimensions(HexMapDimensions.MaxDimension, HexMapDimensions.MaxDimension);
        Assert.Equal(268_435_456, maxMap.TotalTiles);
        Assert.Equal(512, maxMap.ChunkColumns);
        Assert.Equal(512, maxMap.ChunkRows);
        Assert.Equal(262_144, maxMap.TotalChunks);

        (int chunkCol, int chunkRow, int localCol, int localRow) =
            HexMapDimensions.Epic.GetChunkLocation(col: 67, row: 99);
        Assert.Equal((2, 3, 3, 3), (chunkCol, chunkRow, localCol, localRow));

        Assert.Throws<ArgumentOutOfRangeException>(() => new HexMapDimensions(1, 32));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HexMapDimensions(32, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HexMapDimensions(0, 32));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HexMapDimensions(32, -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new HexMapDimensions(HexMapDimensions.MaxDimension + 1, 32));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new HexMapDimensions(32, HexMapDimensions.MaxDimension + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HexMapDimensions(int.MaxValue, 32));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexMapDimensions.Compact.GetChunkLocation(64, 0));

        Assert.Equal(0, (int)CameraViewMode.TopDown2D);
        Assert.Equal(1, (int)CameraViewMode.Isometric25D);
    }
}
