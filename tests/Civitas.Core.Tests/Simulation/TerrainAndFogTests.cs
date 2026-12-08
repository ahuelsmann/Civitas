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
        using (Assert.EnterMultipleScope())
        {
            Assert.That(TerrainKind.Grassland.IsPassableByLandUnit(), Is.True);
            Assert.That(TerrainKind.Forest.IsPassableByLandUnit(), Is.True);
            Assert.That(TerrainKind.Hills.IsPassableByLandUnit(), Is.True);

            Assert.That(TerrainKind.Ocean.IsPassableByLandUnit(), Is.False);
            Assert.That(TerrainKind.Coast.IsPassableByLandUnit(), Is.False);
            Assert.That(TerrainKind.Mountain.IsPassableByLandUnit(), Is.False);

            Assert.That(TerrainKind.Grassland.GetMovementCost(), Is.EqualTo(1));
            Assert.That(TerrainKind.Forest.GetMovementCost(), Is.EqualTo(1));
            Assert.That(TerrainKind.Hills.GetMovementCost(), Is.EqualTo(1));

            Assert.Throws<InvalidOperationException>(() => TerrainKind.Ocean.GetMovementCost());
            Assert.Throws<InvalidOperationException>(() => TerrainKind.Coast.GetMovementCost());
            Assert.Throws<InvalidOperationException>(() => TerrainKind.Mountain.GetMovementCost());

            const TerrainKind invalid = (TerrainKind)99;
            Assert.Throws<ArgumentOutOfRangeException>(() => invalid.IsPassableByLandUnit());
            Assert.Throws<ArgumentOutOfRangeException>(() => invalid.GetMovementCost());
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
