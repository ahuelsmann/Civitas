using Civitas.Rendering.Contracts.Hex;
using NUnit.Framework;

namespace Civitas.Rendering.Contracts.Tests;

[TestFixture]
internal sealed class HexCoordTests
{
    [Test]
    public void ToWorldXZProjectsPointyTopOddRCorrectly()
    {
        float radius = 2.0f;
        float expectedSqrt3 = MathF.Sqrt(3.0f);

        (float x0, float z0) = new HexCoord(0, 0).ToWorldXZ(radius);
        (float x1, float z1) = new HexCoord(1, 0).ToWorldXZ(radius);
        (float xOdd, float zOdd) = new HexCoord(0, 1).ToWorldXZ(radius);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(x0, Is.EqualTo(0.0f).Within(1e-5f));
            Assert.That(z0, Is.EqualTo(0.0f).Within(1e-5f));
            Assert.That(x1, Is.EqualTo(radius * expectedSqrt3).Within(1e-5f));
            Assert.That(z1, Is.EqualTo(0.0f).Within(1e-5f));
            Assert.That(xOdd, Is.EqualTo(radius * expectedSqrt3 * 0.5f).Within(1e-5f));
            Assert.That(zOdd, Is.EqualTo(radius * 1.5f).Within(1e-5f));
        }
    }

    [Test]
    public void ToWorldXZRejectsNonPositiveRadius()
    {
        var coord = new HexCoord(0, 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => coord.ToWorldXZ(0.0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => coord.ToWorldXZ(-1.5f));
        }
    }

    [Test]
    public void AxialConversionRoundTripsAcrossGrid()
    {
        for (int r = -6; r <= 6; r++)
        {
            for (int q = -6; q <= 6; q++)
            {
                var original = new HexCoord(q, r);
                (int axialQ, int axialR) = original.ToAxial();
                HexCoord roundTripped = HexCoord.FromAxial(axialQ, axialR);

                Assert.That(roundTripped, Is.EqualTo(original));
            }
        }
    }

    [Test]
    public void NeighborsAreSixDistinctSymmetricDistanceOneCoords()
    {
        HexCoord[] samples =
        [
            new(0, 0),
            new(1, 1),
            new(2, 2),
            new(3, 3),
            new(-2, -1),
        ];

        foreach (HexCoord center in samples)
        {
            IReadOnlyList<HexCoord> neighbors = center.GetNeighbors();

            Assert.That(neighbors, Has.Count.EqualTo(6));
            Assert.That(neighbors.Distinct().Count(), Is.EqualTo(6));

            foreach (HexCoord neighbor in neighbors)
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(center.DistanceTo(neighbor), Is.EqualTo(1));
                    Assert.That(neighbor.DistanceTo(center), Is.EqualTo(1));
                    Assert.That(neighbor.GetNeighbors(), Does.Contain(center));
                }
            }
        }
    }

    [Test]
    public void DistanceIsZeroToSelfAndSymmetricAcrossPairs()
    {
        var a = new HexCoord(2, 0);
        var b = new HexCoord(0, 4);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(a.DistanceTo(a), Is.EqualTo(0));
            Assert.That(a.DistanceTo(b), Is.EqualTo(b.DistanceTo(a)));
            Assert.That(a.DistanceTo(b), Is.EqualTo(4));
        }
    }

    [Test]
    public void IsInBoundsValidatesGridExtents()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(new HexCoord(0, 0).IsInBounds(5, 5), Is.True);
            Assert.That(new HexCoord(4, 4).IsInBounds(5, 5), Is.True);
            Assert.That(new HexCoord(-1, 0).IsInBounds(5, 5), Is.False);
            Assert.That(new HexCoord(5, 2).IsInBounds(5, 5), Is.False);
            Assert.That(new HexCoord(2, 5).IsInBounds(5, 5), Is.False);
        }
    }
}
