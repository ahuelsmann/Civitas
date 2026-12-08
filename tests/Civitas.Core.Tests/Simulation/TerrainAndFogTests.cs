using Civitas.Core.Simulation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Simulation;

[TestFixture]
internal sealed class TerrainAndFogTests
{
    [Test]
    public void TerrainKindPassabilityAndMovementCostFollowRules()
    {
        TerrainKind[] waterKinds = [TerrainKind.Ocean, TerrainKind.Coast, TerrainKind.CoralReef];
        TerrainKind[] lightLandKinds =
        [
            TerrainKind.Grassland,
            TerrainKind.Plains,
            TerrainKind.Forest,
            TerrainKind.Hills,
            TerrainKind.Desert,
            TerrainKind.Oasis,
            TerrainKind.Tundra,
        ];
        TerrainKind[] heavyLandKinds =
        [
            TerrainKind.DesertDunes,
            TerrainKind.Jungle,
            TerrainKind.Marsh,
            TerrainKind.Snow,
        ];
        TerrainKind[] impassableLandKinds =
        [
            TerrainKind.Mountain,
            TerrainKind.Glacier,
            TerrainKind.Volcano,
        ];

        using (Assert.EnterMultipleScope())
        {
            foreach (TerrainKind water in waterKinds)
            {
                Assert.That(water.IsWaterTerrain(), Is.True);
                Assert.That(water.IsPassableByLandUnit(), Is.False);
                Assert.Throws<InvalidOperationException>(() => water.GetMovementCost());
                Assert.That(water.GetDisplayName(), Is.Not.Null.And.Not.Empty);
            }

            foreach (TerrainKind light in lightLandKinds)
            {
                Assert.That(light.IsWaterTerrain(), Is.False);
                Assert.That(light.IsPassableByLandUnit(), Is.True);
                Assert.That(light.GetMovementCost(), Is.EqualTo(1));
                Assert.That(light.GetDisplayName(), Is.Not.Null.And.Not.Empty);
            }

            foreach (TerrainKind heavy in heavyLandKinds)
            {
                Assert.That(heavy.IsWaterTerrain(), Is.False);
                Assert.That(heavy.IsPassableByLandUnit(), Is.True);
                Assert.That(heavy.GetMovementCost(), Is.EqualTo(2));
                Assert.That(heavy.GetDisplayName(), Is.Not.Null.And.Not.Empty);
            }

            foreach (TerrainKind mountainLike in impassableLandKinds)
            {
                Assert.That(mountainLike.IsWaterTerrain(), Is.False);
                Assert.That(mountainLike.IsPassableByLandUnit(), Is.False);
                Assert.Throws<InvalidOperationException>(() => mountainLike.GetMovementCost());
                Assert.That(mountainLike.GetDisplayName(), Is.Not.Null.And.Not.Empty);
            }

            const TerrainKind invalid = (TerrainKind)99;
            Assert.Throws<ArgumentOutOfRangeException>(() => invalid.IsWaterTerrain());
            Assert.Throws<ArgumentOutOfRangeException>(() => invalid.IsPassableByLandUnit());
            Assert.Throws<ArgumentOutOfRangeException>(() => invalid.GetMovementCost());
            Assert.Throws<ArgumentOutOfRangeException>(() => invalid.GetDisplayName());
        }
    }

    [Test]
    public void FogGridStartsUnexploredAndRevealsExactHexDiskRadius()
    {
        var dimensions = new HexMapDimensions(width: 12, height: 10, wrapsEastWest: true);
        var fog = new FogGrid(dimensions);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => new FogGrid(null!));
            Assert.That(fog.States.Length, Is.EqualTo(dimensions.TotalTiles));
            Assert.That(fog.CountStates(VisibilityState.Unexplored), Is.EqualTo(dimensions.TotalTiles));
            Assert.That(fog.CountStates(VisibilityState.Explored), Is.Zero);
            Assert.That(fog.CountStates(VisibilityState.Visible), Is.Zero);

            HexCoord center = HexCoord.FromOffset(6, 5);
            fog.RevealRadius(center, 0);
            Assert.That(fog.GetVisibility(6, 5), Is.EqualTo(VisibilityState.Visible));
            Assert.That(fog.CountStates(VisibilityState.Visible), Is.EqualTo(1));

            fog.RevealRadius(center, 2);
            // Hex disk of radius 2 has 1 + 6 + 12 = 19 tiles.
            Assert.That(fog.CountStates(VisibilityState.Visible), Is.EqualTo(19));
            Assert.That(fog.CountStates(VisibilityState.Unexplored), Is.EqualTo(dimensions.TotalTiles - 19));

            // Distance 2 tile is Visible; distance 3 tile remains Unexplored.
            Assert.That(fog.GetVisibility(HexCoord.FromOffset(8, 5)), Is.EqualTo(VisibilityState.Visible));
            Assert.That(fog.GetVisibility(HexCoord.FromOffset(9, 5)), Is.EqualTo(VisibilityState.Unexplored));

            Assert.That(fog.TryGetVisibility(HexCoord.FromOffset(6, -1), out _), Is.False);
            Assert.That(fog.TryGetVisibility(HexCoord.FromOffset(6, 5), out VisibilityState state), Is.True);
            Assert.That(state, Is.EqualTo(VisibilityState.Visible));
        }
    }

    [Test]
    public void FogGridRevealRadiusSupportsCylindricalWrappingAndPolarClipping()
    {
        var wrapping = new HexMapDimensions(width: 10, height: 6, wrapsEastWest: true);
        var fog = new FogGrid(wrapping);

        // Reveal around west seam at (0, 0) with radius 1 -> wraps to col 9 and clips north pole.
        fog.RevealRadius(HexCoord.FromOffset(0, 0), 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(fog.GetVisibility(0, 0), Is.EqualTo(VisibilityState.Visible));
            Assert.That(fog.GetVisibility(1, 0), Is.EqualTo(VisibilityState.Visible));
            Assert.That(fog.GetVisibility(9, 0), Is.EqualTo(VisibilityState.Visible));
            Assert.That(fog.GetVisibility(0, 1), Is.EqualTo(VisibilityState.Visible));
            Assert.That(fog.GetVisibility(9, 1), Is.EqualTo(VisibilityState.Visible));
            Assert.That(fog.CountStates(VisibilityState.Visible), Is.EqualTo(5));

            // Dim transitions only Visible -> Explored and leaves Unexplored untouched.
            fog.DimVisibleToExplored();
            Assert.That(fog.CountStates(VisibilityState.Visible), Is.Zero);
            Assert.That(fog.CountStates(VisibilityState.Explored), Is.EqualTo(5));
            Assert.That(fog.CountStates(VisibilityState.Unexplored), Is.EqualTo(wrapping.TotalTiles - 5));

            // Second dim keeps Explored as Explored.
            fog.DimVisibleToExplored();
            Assert.That(fog.CountStates(VisibilityState.Explored), Is.EqualTo(5));

            Assert.Throws<ArgumentOutOfRangeException>(() => fog.RevealRadius(HexCoord.FromOffset(0, 0), -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => fog.RevealRadius(HexCoord.FromOffset(0, -1), 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => fog.CountStates((VisibilityState)99));

            // Large or extreme radii bound work to map size without overflow.
            fog.RevealRadius(HexCoord.FromOffset(0, 0), int.MaxValue);
            Assert.That(fog.CountStates(VisibilityState.Visible), Is.EqualTo(wrapping.TotalTiles));

            // Narrow tall wrapping map exercises row-span fill below full-map threshold.
            var tallNarrow = new HexMapDimensions(width: 2, height: 100, wrapsEastWest: true);
            var tallFog = new FogGrid(tallNarrow);
            tallFog.RevealRadius(HexCoord.FromOffset(0, 0), 50);
            Assert.That(tallFog.GetVisibility(1, 50), Is.EqualTo(VisibilityState.Visible));
            Assert.That(tallFog.GetVisibility(0, 51), Is.EqualTo(VisibilityState.Unexplored));
        }
    }

    [Test]
    public void FogGridNonWrappingMapClipsAtEastWestEdges()
    {
        var bounded = new HexMapDimensions(width: 8, height: 6, wrapsEastWest: false);
        var fog = new FogGrid(bounded);

        fog.RevealRadius(HexCoord.FromOffset(0, 2), 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(fog.GetVisibility(0, 2), Is.EqualTo(VisibilityState.Visible));
            Assert.That(fog.GetVisibility(1, 2), Is.EqualTo(VisibilityState.Visible));
            Assert.That(fog.GetVisibility(7, 2), Is.EqualTo(VisibilityState.Unexplored));
            Assert.That(fog.CountStates(VisibilityState.Visible), Is.EqualTo(4));
        }
    }
}
