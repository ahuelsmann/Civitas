using Civitas.Core.Simulation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.World;

[TestFixture]
internal sealed class HexTopologyTests
{
    [Test]
    public void HexDirectionAllContainsSixDistinctClockwiseDirections()
    {
        ReadOnlySpan<HexDirection> all = HexDirectionExtensions.All;

        Assert.That(all.Length, Is.EqualTo(6));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(all[0], Is.EqualTo(HexDirection.NorthEast));
            Assert.That(all[1], Is.EqualTo(HexDirection.East));
            Assert.That(all[2], Is.EqualTo(HexDirection.SouthEast));
            Assert.That(all[3], Is.EqualTo(HexDirection.SouthWest));
            Assert.That(all[4], Is.EqualTo(HexDirection.West));
            Assert.That(all[5], Is.EqualTo(HexDirection.NorthWest));
        }
    }

    [Test]
    public void HexDirectionOppositeAndRotationsAreSymmetricInvariants()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                HexDirection opposite = dir.Opposite();
                Assert.That(opposite, Is.Not.EqualTo(dir));
                Assert.That(opposite.Opposite(), Is.EqualTo(dir));
                Assert.That(dir.RotateClockwise().RotateCounterClockwise(), Is.EqualTo(dir));
                Assert.That(dir.RotateClockwise().RotateClockwise().RotateClockwise(), Is.EqualTo(opposite));
            }
        }
    }

    [Test]
    public void HexDirectionOutOfRangeThrowsArgumentOutOfRangeException()
    {
        const HexDirection invalid = (HexDirection)99;

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => invalid.Opposite());
            Assert.Throws<ArgumentOutOfRangeException>(() => invalid.RotateClockwise());
            Assert.Throws<ArgumentOutOfRangeException>(() => invalid.RotateCounterClockwise());
            Assert.Throws<ArgumentOutOfRangeException>(() => HexCoord.Origin.Neighbor(invalid));
        }
    }

    [TestCase(0, 0)]
    [TestCase(7, -3)]
    [TestCase(-12, 19)]
    [TestCase(255, 159)]
    public void HexCoordCubeSumInvariantAlwaysEqualsZero(int q, int r)
    {
        var hex = new HexCoord(q, r);

        Assert.That(hex.Q + hex.R + hex.S, Is.Zero);
    }

    [TestCase(0, 0)]
    [TestCase(1, 1)]
    [TestCase(-4, 7)]
    [TestCase(13, -8)]
    public void HexCoordNeighborSymmetrySteppingThereAndOppositeReturnsOrigin(int q, int r)
    {
        var origin = new HexCoord(q, r);

        using (Assert.EnterMultipleScope())
        {
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                HexCoord neighbor = origin.Neighbor(dir);
                Assert.That(origin.DistanceTo(neighbor), Is.EqualTo(1));
                Assert.That(neighbor.DistanceTo(origin), Is.EqualTo(1));
                Assert.That(neighbor.Neighbor(dir.Opposite()), Is.EqualTo(origin));
            }
        }
    }

    [Test]
    public void HexCoordDistanceToSatisfiesMetricSpaceAxiomsAndLargeCoordinateSafety()
    {
        var a = new HexCoord(-5, 9);
        var b = new HexCoord(4, -2);
        var c = new HexCoord(11, 3);

        var farWest = new HexCoord(-1_000_000_000, 0);
        var farEast = new HexCoord(1_000_000_000, 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(a.DistanceTo(a), Is.Zero);
            Assert.That(a.DistanceTo(b), Is.EqualTo(b.DistanceTo(a)));
            Assert.That(a.DistanceTo(c), Is.LessThanOrEqualTo(a.DistanceTo(b) + b.DistanceTo(c)));
            Assert.That(farWest.DistanceTo(farEast), Is.EqualTo(2_000_000_000));
        }
    }

    [Test]
    public void HexCoordExtremeCoordinateOverflowThrowsOverflowExceptionInsteadOfWrapping()
    {
        var maxEast = new HexCoord(int.MaxValue, 0);
        var minWest = new HexCoord(int.MinValue, 0);
        var minusOneWest = new HexCoord(-1, 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(maxEast.LongDistanceTo(minusOneWest), Is.EqualTo(2_147_483_648L));
            Assert.Throws<OverflowException>(() => maxEast.DistanceTo(minusOneWest));
            Assert.Throws<OverflowException>(() => _ = minWest.S);
            Assert.Throws<OverflowException>(() => maxEast.Neighbor(HexDirection.East));
            Assert.Throws<OverflowException>(() => minWest.Neighbor(HexDirection.West));
            Assert.Throws<OverflowException>(() => new HexCoord(int.MaxValue, 2).ToOffset());
            Assert.Throws<OverflowException>(() => HexCoord.FromOffset(int.MaxValue, -2));
        }
    }

    [Test]
    public void HexCoordOddROffsetConversionRoundtripsAcrossNegativeZeroAndPositiveGrid()
    {
        using (Assert.EnterMultipleScope())
        {
            for (int row = -9; row <= 9; row++)
            {
                for (int col = -9; col <= 9; col++)
                {
                    HexCoord axial = HexCoord.FromOffset(col, row);
                    (int roundtripCol, int roundtripRow) = axial.ToOffset();

                    Assert.That(roundtripCol, Is.EqualTo(col));
                    Assert.That(roundtripRow, Is.EqualTo(row));
                }
            }
        }
    }

    [Test]
    public void HexEdgeMaskSharedEdgeOperationsMaintainReciprocalBorderSymmetry()
    {
        HexEdgeMask westState = HexEdgeMask.None;
        HexEdgeMask eastState = HexEdgeMask.None;

        using (Assert.EnterMultipleScope())
        {
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                (HexEdgeMask updatedTile, HexEdgeMask updatedNeighbor) =
                    HexEdgeMask.WithSharedEdge(westState, eastState, dir);

                Assert.That(updatedTile.HasEdge(dir), Is.True);
                Assert.That(updatedNeighbor.HasEdge(dir.Opposite()), Is.True);
                Assert.That(updatedTile.HasReciprocalEdgeWith(updatedNeighbor, dir), Is.True);
                Assert.That(updatedNeighbor.HasReciprocalEdgeWith(updatedTile, dir.Opposite()), Is.True);
                Assert.That(updatedTile.EdgeCount, Is.EqualTo(1));
                Assert.That(updatedNeighbor.EdgeCount, Is.EqualTo(1));

                Assert.That(updatedTile.HasReciprocalEdgeWith(HexEdgeMask.None, dir), Is.False);

                (HexEdgeMask clearedTile, HexEdgeMask clearedNeighbor) =
                    HexEdgeMask.WithoutSharedEdge(updatedTile, updatedNeighbor, dir);

                Assert.That(clearedTile.Any, Is.False);
                Assert.That(clearedNeighbor.Any, Is.False);
                Assert.That(clearedTile, Is.EqualTo(HexEdgeMask.None));
                Assert.That(clearedNeighbor, Is.EqualTo(HexEdgeMask.None));
            }
        }
    }

    [Test]
    public void HexEdgeMaskBitwiseAndEdgesValidationEnforcesSixBitDomain()
    {
        HexEdgeMask ne = HexEdgeMask.ForDirection(HexDirection.NorthEast);
        HexEdgeMask sw = HexEdgeMask.ForDirection(HexDirection.SouthWest);
        HexEdgeMask combined = ne | sw;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(combined.EdgeCount, Is.EqualTo(2));
            Assert.That(combined.Edges, Is.EqualTo(HexEdges.NorthEast | HexEdges.SouthWest));
            Assert.That(combined & HexEdgeMask.FromEdges(HexEdges.NorthEast), Is.EqualTo(ne));
            Assert.That(HexEdgeMask.All.EdgeCount, Is.EqualTo(6));

            Assert.Throws<ArgumentOutOfRangeException>(() => HexEdgeMask.FromBits(0x40));
            Assert.Throws<ArgumentOutOfRangeException>(() => HexEdgeMask.FromEdges((HexEdges)0x80));
        }
    }

    [Test]
    public void HexMapDimensionsCylindricalEastWestWrapAndPolarBoundsAreExactAndSymmetric()
    {
        var map = new HexMapDimensions(width: 8, height: 6, wrapsEastWest: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(map.WrapOffsetColumn(-1), Is.EqualTo(7));
            Assert.That(map.WrapOffsetColumn(8), Is.Zero);
            Assert.That(map.WrapOffsetColumn(-11), Is.EqualTo(5));

            HexCoord northEdge = HexCoord.FromOffset(3, 0);
            Assert.That(map.TryResolveNeighbor(northEdge, HexDirection.NorthEast, out _), Is.False);
            Assert.That(map.TryResolveNeighbor(northEdge, HexDirection.NorthWest, out _), Is.False);
            Assert.That(map.TryResolveNeighbor(northEdge, HexDirection.East, out _), Is.True);

            HexCoord southEdge = HexCoord.FromOffset(3, map.Height - 1);
            Assert.That(map.TryResolveNeighbor(southEdge, HexDirection.SouthEast, out _), Is.False);
            Assert.That(map.TryResolveNeighbor(southEdge, HexDirection.SouthWest, out _), Is.False);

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
                        Assert.That(map.IsOffsetInBounds(nCol, nRow), Is.True);

                        Assert.That(map.TryResolveNeighbor(neighbor, dir.Opposite(), out HexCoord backToOrigin), Is.True);
                        Assert.That(backToOrigin, Is.EqualTo(origin));
                    }
                }
            }
        }
    }

    [Test]
    public void HexMapDimensionsNonWrappingMapRejectsEastAndWestEdgeCrossings()
    {
        var bounded = new HexMapDimensions(width: 8, height: 6, wrapsEastWest: false);

        HexCoord westEdgeEvenRow = HexCoord.FromOffset(0, 0);
        HexCoord eastEdgeOddRow = HexCoord.FromOffset(7, 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(bounded.TryResolveNeighbor(westEdgeEvenRow, HexDirection.West, out _), Is.False);
            Assert.That(bounded.TryResolveNeighbor(westEdgeEvenRow, HexDirection.SouthWest, out _), Is.False);

            Assert.That(bounded.TryResolveNeighbor(eastEdgeOddRow, HexDirection.East, out _), Is.False);
            Assert.That(bounded.TryResolveNeighbor(eastEdgeOddRow, HexDirection.NorthEast, out _), Is.False);
        }
    }

    [Test]
    public void HexMapDimensionsPresetsChunkIndexingAndMaxDimensionBoundsBehaveExpectedly()
    {
        var minMap = new HexMapDimensions(HexMapDimensions.MinDimension, HexMapDimensions.MinDimension);
        var maxMap = new HexMapDimensions(HexMapDimensions.MaxDimension, HexMapDimensions.MaxDimension);
        (int chunkCol, int chunkRow, int localCol, int localRow) =
            HexMapDimensions.Epic.GetChunkLocation(col: 67, row: 99);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(HexMapDimensions.MinDimension, Is.EqualTo(2));
            Assert.That(HexMapDimensions.MaxDimension, Is.EqualTo(16_384));
            Assert.That(HexMapDimensions.ChunkSize, Is.EqualTo(32));
            Assert.That(HexMapDimensions.TilesPerChunk, Is.EqualTo(1024));

            Assert.That((HexMapDimensions.Compact.ChunkColumns, HexMapDimensions.Compact.ChunkRows), Is.EqualTo((2, 1)));
            Assert.That((HexMapDimensions.Earth.ChunkColumns, HexMapDimensions.Earth.ChunkRows), Is.EqualTo((8, 4)));
            Assert.That((HexMapDimensions.EarthLarge.ChunkColumns, HexMapDimensions.EarthLarge.ChunkRows), Is.EqualTo((10, 5)));
            Assert.That((HexMapDimensions.Epic.ChunkColumns, HexMapDimensions.Epic.ChunkRows), Is.EqualTo((8, 5)));
            Assert.That((HexMapDimensions.Gigantic.ChunkColumns, HexMapDimensions.Gigantic.ChunkRows), Is.EqualTo((12, 8)));
            Assert.That(HexMapDimensions.Gigantic.TotalTiles, Is.EqualTo(98_304));

            Assert.That(minMap.TotalTiles, Is.EqualTo(4));
            Assert.That(minMap.ChunkColumns, Is.EqualTo(1));
            Assert.That(minMap.ChunkRows, Is.EqualTo(1));
            Assert.That(minMap.TotalChunks, Is.EqualTo(1));

            Assert.That(new HexCoord(int.MinValue, 1).S, Is.EqualTo(int.MaxValue));

            Assert.That(maxMap.TotalTiles, Is.EqualTo(268_435_456));
            Assert.That(maxMap.ChunkColumns, Is.EqualTo(512));
            Assert.That(maxMap.ChunkRows, Is.EqualTo(512));
            Assert.That(maxMap.TotalChunks, Is.EqualTo(262_144));

            Assert.That((chunkCol, chunkRow, localCol, localRow), Is.EqualTo((2, 3, 3, 3)));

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

            Assert.That((int)CameraViewMode.TopDown2D, Is.Zero);
            Assert.That((int)CameraViewMode.Isometric25D, Is.EqualTo(1));
        }
    }
}
