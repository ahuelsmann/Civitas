using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Space;

[TestFixture]
internal sealed class SpaceUnitAndPathfinderTests
{
    [Test]
    public void SpaceUnitSpecsCostsAndValidationEnforceInvariants()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(SpaceUnitKind.SpaceProbe.GetDefaultMaxMovementPoints(), Is.EqualTo(6));
            Assert.That(SpaceUnitKind.ColonyShip.GetDefaultMaxMovementPoints(), Is.EqualTo(4));
            Assert.That(SpaceUnitKind.Freighter.GetDefaultMaxMovementPoints(), Is.EqualTo(5));

            Assert.That(SpaceUnitKind.SpaceProbe.GetDefaultVisionRadius(), Is.EqualTo(2));
            Assert.That(SpaceUnitKind.ColonyShip.GetDefaultVisionRadius(), Is.EqualTo(1));
            Assert.That(SpaceUnitKind.Freighter.GetDefaultVisionRadius(), Is.EqualTo(1));

            Assert.That(SpaceUnitKind.SpaceProbe.GetLaunchCost(), Is.EqualTo(SpaceUnitCostsAndSpecs.SpaceProbeLaunchCost));
            Assert.That(SpaceUnitKind.ColonyShip.GetLaunchCost(), Is.EqualTo(SpaceUnitCostsAndSpecs.ColonyShipLaunchCost));
            Assert.That(SpaceUnitKind.Freighter.GetLaunchCost(), Is.EqualTo(SpaceUnitCostsAndSpecs.FreighterLaunchCost));

            Assert.That(SpaceUnitKind.SpaceProbe.GetDisplayName(), Is.EqualTo("Space Probe"));
            Assert.That(SpaceUnitKind.ColonyShip.GetDisplayName(), Is.EqualTo("Colony Ship"));
            Assert.That(SpaceUnitKind.Freighter.GetDisplayName(), Is.EqualTo("Freighter"));

            Assert.Throws<ArgumentOutOfRangeException>(() => ((SpaceUnitKind)99).GetDefaultMaxMovementPoints());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((SpaceUnitKind)99).GetDefaultVisionRadius());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((SpaceUnitKind)99).GetLaunchCost());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((SpaceUnitKind)99).GetDisplayName());

            var pos = HexCoord.FromOffset(3, 4);
            var unit = new SpaceUnitState(1, SpaceUnitKind.SpaceProbe, "player", pos, 4, 6, 2, MapScale.StarSystem, autoExplore: true);
            Assert.That(unit.Id, Is.EqualTo(1));
            Assert.That(unit.Kind, Is.EqualTo(SpaceUnitKind.SpaceProbe));
            Assert.That(unit.OwnerCivId, Is.EqualTo("player"));
            Assert.That(unit.Position, Is.EqualTo(pos));
            Assert.That(unit.MovementPoints, Is.EqualTo(4));
            Assert.That(unit.MaxMovementPoints, Is.EqualTo(6));
            Assert.That(unit.VisionRadius, Is.EqualTo(2));
            Assert.That(unit.Scale, Is.EqualTo(MapScale.StarSystem));
            Assert.That(unit.AutoExplore, Is.True);

            SpaceUnitState moved = unit.WithPositionAndMovement(HexCoord.FromOffset(4, 4), 3);
            Assert.That(moved.Position, Is.EqualTo(HexCoord.FromOffset(4, 4)));
            Assert.That(moved.MovementPoints, Is.EqualTo(3));

            SpaceUnitState restored = moved.WithRestoredMovement();
            Assert.That(restored.MovementPoints, Is.EqualTo(6));

            SpaceUnitState toggled = restored.WithAutoExplore(false);
            Assert.That(toggled.AutoExplore, Is.False);

            SpaceUnitState transferred = toggled.WithTransfer(9, MapScale.Galaxy, HexCoord.FromOffset(7, 5), movementPoints: 2);
            Assert.That(transferred.Id, Is.EqualTo(9));
            Assert.That(transferred.Scale, Is.EqualTo(MapScale.Galaxy));
            Assert.That(transferred.MovementPoints, Is.EqualTo(2));

            SpaceUnitState transferredDefaultMp = toggled.WithTransfer(10, MapScale.Galaxy, HexCoord.FromOffset(7, 5));
            Assert.That(transferredDefaultMp.MovementPoints, Is.EqualTo(6));

            Assert.Throws<ArgumentOutOfRangeException>(() => new SpaceUnitState(0, SpaceUnitKind.SpaceProbe, "player", pos, 4, 6, 2, MapScale.StarSystem));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpaceUnitState(1, (SpaceUnitKind)99, "player", pos, 4, 6, 2, MapScale.StarSystem));
            Assert.Throws<ArgumentException>(() => new SpaceUnitState(1, SpaceUnitKind.SpaceProbe, " ", pos, 4, 6, 2, MapScale.StarSystem));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpaceUnitState(1, SpaceUnitKind.SpaceProbe, "player", pos, 0, 0, 2, MapScale.StarSystem));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpaceUnitState(1, SpaceUnitKind.SpaceProbe, "player", pos, -1, 6, 2, MapScale.StarSystem));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpaceUnitState(1, SpaceUnitKind.SpaceProbe, "player", pos, 7, 6, 2, MapScale.StarSystem));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpaceUnitState(1, SpaceUnitKind.SpaceProbe, "player", pos, 4, 6, -1, MapScale.StarSystem));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpaceUnitState(1, SpaceUnitKind.SpaceProbe, "player", pos, 4, 6, 2, MapScale.Planet));
        }
    }

    [Test]
    public void SpaceCostSpendingIsAtomicWhenAnyResourceIsShort()
    {
        var stock = new ResourceStockpile(materials: 10, energy: 4, credits: 14, fusionFuel: 2);
        Assert.Throws<ArgumentNullException>(() => SpaceUnitCostsAndSpecs.CanAfford(null!, SpaceUnitCostsAndSpecs.SpaceProbeLaunchCost));

        // Colony ship needs 15 credits; stock has 14 -> fails atomically without deducting anything.
        Assert.That(SpaceUnitCostsAndSpecs.CanAfford(stock, SpaceUnitCostsAndSpecs.ColonyShipLaunchCost), Is.False);
        Assert.That(SpaceUnitCostsAndSpecs.TrySpendCost(stock, SpaceUnitCostsAndSpecs.ColonyShipLaunchCost), Is.False);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stock.Get(ResourceKind.Materials), Is.EqualTo(10));
            Assert.That(stock.Get(ResourceKind.Energy), Is.EqualTo(4));
            Assert.That(stock.Get(ResourceKind.Credits), Is.EqualTo(14));
            Assert.That(stock.Get(ResourceKind.FusionFuel), Is.EqualTo(2));
        }

        stock.Add(ResourceKind.Credits, 1);
        Assert.That(SpaceUnitCostsAndSpecs.TrySpendCost(stock, SpaceUnitCostsAndSpecs.ColonyShipLaunchCost), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(stock.Get(ResourceKind.Materials), Is.Zero);
            Assert.That(stock.Get(ResourceKind.Energy), Is.Zero);
            Assert.That(stock.Get(ResourceKind.Credits), Is.Zero);
            Assert.That(stock.Get(ResourceKind.FusionFuel), Is.Zero);
        }
    }

    [Test]
    public void SpacePathfinderAvoidsVisibleSunAndMasksUnexploredTilesSafely()
    {
        var dimensions = new HexMapDimensions(7, 5, wrapsEastWest: false);
        var objects = new SpaceObjectKind[dimensions.TotalTiles];
        Array.Fill(objects, SpaceObjectKind.Empty);

        HexCoord sun = HexCoord.FromOffset(3, 2);
        objects[dimensions.ResolveAxialIndex(sun, out _)] = SpaceObjectKind.Sun;

        var fog = new FogGrid(dimensions);
        fog.RevealRadius(HexCoord.FromOffset(2, 2), 2);

        HexCoord start = HexCoord.FromOffset(2, 2);
        HexCoord eastOfSun = HexCoord.FromOffset(4, 2);

        HexPathResult aroundSun = SpacePathfinder.FindPath(dimensions, objects, start, eastOfSun, maxSteps: 6, fog);
        HexPathResult intoSun = SpacePathfinder.FindPath(dimensions, objects, start, sun, maxSteps: 6, fog);
        HexPathResult zeroBudget = SpacePathfinder.FindPath(dimensions, objects, start, eastOfSun, maxSteps: 0, fog);
        HexPathResult sameTile = SpacePathfinder.FindPath(dimensions, objects, start, start, maxSteps: 6, fog);
        HexPathResult outOfBounds = SpacePathfinder.FindPath(dimensions, objects, start, HexCoord.FromOffset(0, -1), maxSteps: 6, fog);

        // Unexplored Sun must be treated as passable in Fog-safe pathing so hidden obstacles are never leaked.
        var freshFog = new FogGrid(dimensions);
        freshFog.RevealRadius(start, 0);
        HexPathResult fogMasked = SpacePathfinder.FindPath(dimensions, objects, start, sun, maxSteps: 3, freshFog);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(SpaceObjectKind.Sun.IsPassableBySpaceUnit(), Is.False);
            Assert.That(SpaceObjectKind.Nebula.IsPassableBySpaceUnit(), Is.True);
            Assert.Throws<ArgumentOutOfRangeException>(() => ((SpaceObjectKind)99).IsPassableBySpaceUnit());

            Assert.That(aroundSun.IsReachable, Is.True);
            Assert.That(aroundSun.TotalCost, Is.EqualTo(3));
            Assert.That(aroundSun.Steps, Does.Not.Contain(sun));

            Assert.That(intoSun.IsReachable, Is.False);
            Assert.That(zeroBudget.IsReachable, Is.False);
            Assert.That(sameTile.IsReachable, Is.True);
            Assert.That(sameTile.Steps, Is.Empty);
            Assert.That(outOfBounds.IsReachable, Is.False);

            // Moving directly from start (2,2) to hidden sun (3,2) appears reachable under Fog.
            Assert.That(fogMasked.IsReachable, Is.True);
            Assert.That(fogMasked.TotalCost, Is.EqualTo(1));

            Assert.Throws<ArgumentNullException>(() => SpacePathfinder.FindPath(null!, objects, start, eastOfSun, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => SpacePathfinder.FindPath(dimensions, objects, start, eastOfSun, -1));
            Assert.Throws<ArgumentException>(() => SpacePathfinder.FindPath(dimensions, [SpaceObjectKind.Empty], start, eastOfSun, 3));
            Assert.Throws<ArgumentException>(() => SpacePathfinder.FindPath(dimensions, objects, start, eastOfSun, 3, new FogGrid(new HexMapDimensions(3, 3))));

            // Start on Sun is unreachable when no fog masks it.
            Assert.That(SpacePathfinder.FindPath(dimensions, objects, sun, eastOfSun, 3).IsReachable, Is.False);
        }
    }
}
