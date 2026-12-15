using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Units;

[TestFixture]
internal sealed class UnitCatalogAndStateTests
{
    private static TerrainKind[] CreateGrasslandTerrain(HexMapDimensions dimensions)
    {
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        return terrain;
    }

    [Test]
    public void UnitCatalogProvidesDeterministicSpecsForAllSixUnitKinds()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(UnitCatalog.AllKinds, Has.Count.EqualTo(10));
            Assert.That(UnitCatalog.AllSpecs, Has.Count.EqualTo(10));

            Assert.That(UnitKind.Settler.GetPrimaryAction(), Is.EqualTo(UnitActionKind.FoundSettlement));
            Assert.That(UnitKind.Warrior.GetPrimaryAction(), Is.EqualTo(UnitActionKind.Attack));
            Assert.That(UnitKind.SecretAgent.GetPrimaryAction(), Is.EqualTo(UnitActionKind.ReconEspionage));
            Assert.That(UnitKind.SecretPolice.GetPrimaryAction(), Is.EqualTo(UnitActionKind.CounterIntelligence));
            Assert.That(UnitKind.BorderGuard.GetPrimaryAction(), Is.EqualTo(UnitActionKind.PatrolBorder));
            Assert.That(UnitKind.RoadBuilder.GetPrimaryAction(), Is.EqualTo(UnitActionKind.BuildRoad));

            foreach (UnitKind kind in UnitCatalog.AllKinds)
            {
                UnitSpec spec = UnitCatalog.GetSpec(kind);
                Assert.That(spec.Kind, Is.EqualTo(kind));
                Assert.That(spec.DisplayName, Is.EqualTo(kind.GetDisplayName()));
                Assert.That(spec.MaxMovementPoints, Is.GreaterThanOrEqualTo(3));
                Assert.That(spec.MaxActionPoints, Is.GreaterThanOrEqualTo(1));
                Assert.That(spec.VisionRadius, Is.GreaterThanOrEqualTo(2));
                Assert.That(spec.RecruitmentCost, Is.EqualTo(kind.GetRecruitmentCost()));
                Assert.That(spec.RecruitmentCost.TotalPlanetary, Is.GreaterThan(0));
                Assert.That(UnitCatalog.TryGetSpec(kind, out UnitSpec? lookedUp), Is.True);
                Assert.That(lookedUp, Is.EqualTo(spec));
            }

            foreach (UnitActionKind actionKind in Enum.GetValues<UnitActionKind>())
            {
                Assert.That(actionKind.GetDisplayName(), Is.Not.Empty);
            }

            Assert.That(UnitKind.SecretAgent.GetSpec().StealthLevel, Is.GreaterThan(0));
            Assert.That(UnitKind.SecretPolice.GetSpec().DetectionLevel, Is.GreaterThanOrEqualTo(UnitKind.SecretAgent.GetSpec().StealthLevel));
            Assert.That(UnitKind.Warrior.GetSpec().CombatStrength, Is.GreaterThan(UnitKind.RoadBuilder.GetSpec().CombatStrength));
            Assert.That(UnitCatalog.TryGetSpec((UnitKind)99, out UnitSpec? missing), Is.False);
            Assert.That(missing, Is.Null);
            Assert.Throws<ArgumentOutOfRangeException>(() => UnitCatalog.GetSpec((UnitKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => ((UnitActionKind)99).GetDisplayName());
        }
    }

    [Test]
    public void UnitSpecAndStateValidateConstructorArgumentsAndDeadGuards()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitSpec((UnitKind)99, "X", 1, 1, 1, 0, 0, 0, ResourceYield.Zero, UnitActionKind.Attack));
            Assert.Throws<ArgumentException>(() => new UnitSpec(UnitKind.Warrior, " ", 1, 1, 1, 0, 0, 0, ResourceYield.Zero, UnitActionKind.Attack));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitSpec(UnitKind.Warrior, "W", 0, 1, 1, 0, 0, 0, ResourceYield.Zero, UnitActionKind.Attack));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitSpec(UnitKind.Warrior, "W", 1, 0, 1, 0, 0, 0, ResourceYield.Zero, UnitActionKind.Attack));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitSpec(UnitKind.Warrior, "W", 1, 1, -1, 0, 0, 0, ResourceYield.Zero, UnitActionKind.Attack));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitSpec(UnitKind.Warrior, "W", 1, 1, 1, -1, 0, 0, ResourceYield.Zero, UnitActionKind.Attack));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitSpec(UnitKind.Warrior, "W", 1, 1, 1, 0, -1, 0, ResourceYield.Zero, UnitActionKind.Attack));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitSpec(UnitKind.Warrior, "W", 1, 1, 1, 0, 0, -1, ResourceYield.Zero, UnitActionKind.Attack));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitSpec(UnitKind.Warrior, "W", 1, 1, 1, 0, 0, 0, ResourceYield.Zero, (UnitActionKind)99));

            HexCoord pos = HexCoord.FromOffset(2, 2);
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetaryUnitState(0, UnitKind.Warrior, pos));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetaryUnitState(1, (UnitKind)99, pos));
            Assert.Throws<ArgumentException>(() => new PlanetaryUnitState(1, UnitKind.Warrior, pos, ownerCivId: " "));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetaryUnitState(1, UnitKind.Warrior, pos, maxMovementPoints: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetaryUnitState(1, UnitKind.Warrior, pos, movementPoints: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetaryUnitState(1, UnitKind.Warrior, pos, movementPoints: 99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetaryUnitState(1, UnitKind.Warrior, pos, maxActionPoints: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetaryUnitState(1, UnitKind.Warrior, pos, actionPoints: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetaryUnitState(1, UnitKind.Warrior, pos, actionPoints: 99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetaryUnitState(1, UnitKind.Warrior, pos, health: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetaryUnitState(1, UnitKind.Warrior, pos, health: 101));

            var agent = new PlanetaryUnitState(7, UnitKind.SecretAgent, pos);
            Assert.That(agent.Id, Is.EqualTo(7));
            Assert.That(agent.IsStealthed, Is.True);
            Assert.That(agent.IsFortified, Is.False);
            Assert.That(agent.IsAlive, Is.True);
            Assert.That(agent.Health, Is.EqualTo(100));
            Assert.That(agent.MovementPoints, Is.EqualTo(5));
            Assert.That(agent.ActionPoints, Is.EqualTo(2));

            var dead = new PlanetaryUnitState(8, UnitKind.Warrior, pos, health: 0, isFortified: true, isStealthed: true);
            Assert.That(dead.IsAlive, Is.False);
            Assert.That(dead.IsFortified, Is.False);
            Assert.That(dead.IsStealthed, Is.False);
            dead.ResetTurnPoints();
            dead.ApplyDamage(10);
            dead.SetFortified(true);
            dead.SetStealthed(true);
            dead.SetBorderDefenseBonus(2);
            Assert.That(dead.MovementPoints, Is.Zero);
            Assert.That(dead.ActionPoints, Is.Zero);
            Assert.That(dead.IsFortified, Is.False);
            Assert.That(dead.IsStealthed, Is.False);
            Assert.That(dead.BorderDefenseBonus, Is.Zero);
        }
    }

    [Test]
    public void MoveAlongPathEnforcesTerrainCostsHalfCostRoadsAndResetsTurnPoints()
    {
        var dimensions = new HexMapDimensions(width: 14, height: 8, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);
        terrain[(4 * dimensions.Width) + 5] = TerrainKind.Mountain;
        var fog = new FogGrid(dimensions);

        var unit = new PlanetaryUnitState(1, UnitKind.Warrior, HexCoord.FromOffset(2, 4));
        var roads = new HashSet<HexCoord>
        {
            HexCoord.FromOffset(3, 4),
            HexCoord.FromOffset(4, 4),
            HexCoord.FromOffset(5, 5),
            HexCoord.FromOffset(6, 5),
        };

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => unit.MoveAlongPath(null!, terrain, [HexCoord.FromOffset(3, 4)]));
            Assert.Throws<ArgumentNullException>(() => unit.MoveAlongPath(dimensions, terrain, null!));
            Assert.Throws<ArgumentException>(() => unit.MoveAlongPath(dimensions, [TerrainKind.Grassland], [HexCoord.FromOffset(3, 4)]));

            // Empty, out of bounds, non-adjacent, impassable, and over-budget paths fail atomically.
            Assert.That(unit.MoveAlongPath(dimensions, terrain, []), Is.False);
            Assert.That(unit.MoveAlongPath(dimensions, terrain, [HexCoord.FromOffset(2, -1)]), Is.False);
            Assert.That(unit.MoveAlongPath(dimensions, terrain, [HexCoord.FromOffset(4, 4)]), Is.False);
            Assert.That(unit.MoveAlongPath(dimensions, terrain, [HexCoord.FromOffset(3, 4), HexCoord.FromOffset(4, 4), HexCoord.FromOffset(5, 4)]), Is.False);
            Assert.That(unit.Position, Is.EqualTo(HexCoord.FromOffset(2, 4)));
            Assert.That(unit.MovementPoints, Is.EqualTo(4));

            // Move across 2 connected road tiles (3,4) -> (4,4): costs 1 + 0 = 1 MP!
            unit.SetFortified(true);
            unit.SetBorderDefenseBonus(3);
            Assert.That(unit.MoveAlongPath(dimensions, terrain, [HexCoord.FromOffset(3, 4), HexCoord.FromOffset(4, 4)], roads, fog), Is.True);
            Assert.That(unit.Position, Is.EqualTo(HexCoord.FromOffset(4, 4)));
            Assert.That(unit.MovementPoints, Is.EqualTo(3));
            Assert.That(unit.IsFortified, Is.False);
            Assert.That(unit.BorderDefenseBonus, Is.Zero);
            Assert.That(fog.GetVisibility(6, 4), Is.EqualTo(VisibilityState.Visible));

            // Off-road step (4,3) -> (3,3) -> (2,3) costs 3 MP (total 3 MP remaining -> 0 MP).
            Assert.That(unit.MoveAlongPath(dimensions, terrain, [HexCoord.FromOffset(4, 3), HexCoord.FromOffset(3, 3), HexCoord.FromOffset(2, 3)], roads, fog), Is.True);
            Assert.That(unit.MovementPoints, Is.Zero);
            Assert.That(unit.MoveAlongPath(dimensions, terrain, [HexCoord.FromOffset(1, 3)], roads, fog), Is.False);

            // Action points consume & restore cleanly.
            Assert.Throws<ArgumentOutOfRangeException>(() => unit.TryConsumeActionPoint(-1));
            Assert.That(unit.TryConsumeActionPoint(1), Is.True);
            Assert.That(unit.ActionPoints, Is.EqualTo(1));
            Assert.That(unit.TryConsumeActionPoint(2), Is.False);
            Assert.That(unit.ActionPoints, Is.EqualTo(1));

            unit.ResetTurnPoints();
            Assert.That(unit.MovementPoints, Is.EqualTo(4));
            Assert.That(unit.ActionPoints, Is.EqualTo(2));
            Assert.That(unit.HasRoadStrideBonus, Is.False);

            unit.ApplyDamage(100);
            Assert.That(unit.IsAlive, Is.False);
            Assert.That(unit.TryConsumeActionPoint(1), Is.False);
            Assert.That(unit.MoveAlongPath(dimensions, terrain, [HexCoord.FromOffset(1, 3)]), Is.False);
        }
    }

    [Test]
    public void UnitPathfinderFindsRoadAcceleratedFogMaskedAndNonWrappingPaths()
    {
        var dimensions = new HexMapDimensions(width: 12, height: 6, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);
        terrain[(2 * dimensions.Width) + 5] = TerrainKind.Mountain;

        var roads = new HashSet<HexCoord>
        {
            HexCoord.FromOffset(1, 2),
            HexCoord.FromOffset(2, 2),
            HexCoord.FromOffset(3, 2),
            HexCoord.FromOffset(4, 2),
        };

        var unit = new PlanetaryUnitState(1, UnitKind.BorderGuard, HexCoord.FromOffset(0, 2)); // 3 MP
        HexPathResult pathViaRoads = UnitPathfinder.FindPath(dimensions, terrain, unit, HexCoord.FromOffset(4, 2), roads);

        var flatDims = new HexMapDimensions(width: 6, height: 4, wrapsEastWest: false);
        TerrainKind[] flatTerrain = CreateGrasslandTerrain(flatDims);
        flatTerrain[(1 * flatDims.Width) + 2] = TerrainKind.Mountain;
        var flatFog = new FogGrid(flatDims);
        flatFog.RevealRadius(HexCoord.FromOffset(0, 1), 1); // (2, 1) stays Unexplored!
        var flatUnit = new PlanetaryUnitState(2, UnitKind.Warrior, HexCoord.FromOffset(0, 1));
        var deadUnit = new PlanetaryUnitState(3, UnitKind.Warrior, HexCoord.FromOffset(0, 1), health: 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => UnitPathfinder.FindPath(null!, terrain, unit, HexCoord.FromOffset(1, 2)));
            Assert.Throws<ArgumentNullException>(() => UnitPathfinder.FindPath(dimensions, terrain, null!, HexCoord.FromOffset(1, 2)));
            Assert.Throws<ArgumentException>(() => UnitPathfinder.FindPath(dimensions, [TerrainKind.Grassland], unit, HexCoord.FromOffset(1, 2)));

            // 4 road tiles cost 1 + 0 + 1 + 0 = 2 MP, well within 3 MP budget!
            Assert.That(pathViaRoads.IsReachable, Is.True);
            Assert.That(pathViaRoads.Steps, Has.Count.EqualTo(4));
            Assert.That(pathViaRoads.TotalCost, Is.EqualTo(2));
            Assert.That(unit.MoveAlongPath(dimensions, terrain, pathViaRoads.Steps, roads), Is.True);
            Assert.That(unit.Position, Is.EqualTo(HexCoord.FromOffset(4, 2)));
            Assert.That(unit.MovementPoints, Is.EqualTo(1));

            // Self-target returns 0-cost empty path; impassable, dead, over-budget, or out-of-bounds returns Unreachable.
            HexPathResult selfPath = UnitPathfinder.FindPath(dimensions, terrain, unit, HexCoord.FromOffset(4, 2), roads);
            Assert.That(selfPath.IsReachable, Is.True);
            Assert.That(selfPath.Steps, Is.Empty);
            Assert.That(UnitPathfinder.FindPath(dimensions, terrain, unit, HexCoord.FromOffset(5, 2), roads).IsReachable, Is.False);
            Assert.That(UnitPathfinder.FindPath(dimensions, terrain, unit, HexCoord.FromOffset(4, -1), roads).IsReachable, Is.False);
            Assert.That(UnitPathfinder.FindPath(flatDims, flatTerrain, deadUnit, HexCoord.FromOffset(1, 1)).IsReachable, Is.False);
            Assert.That(UnitPathfinder.FindPath(flatDims, flatTerrain, flatUnit, HexCoord.FromOffset(5, 3)).IsReachable, Is.False);

            // Impassable start tile returns Unreachable when Fog is null.
            var mountainUnit = new PlanetaryUnitState(4, UnitKind.Warrior, HexCoord.FromOffset(2, 1));
            Assert.That(UnitPathfinder.FindPath(flatDims, flatTerrain, mountainUnit, HexCoord.FromOffset(3, 1)).IsReachable, Is.False);

            // Fog-masked preview treats Unexplored Mountain at (2, 1) as passable without leaking terrain.
            HexPathResult fogMasked = UnitPathfinder.FindPath(flatDims, flatTerrain, flatUnit, HexCoord.FromOffset(3, 1), fog: flatFog);
            Assert.That(fogMasked.IsReachable, Is.True);
            Assert.That(fogMasked.TotalCost, Is.EqualTo(3));

            // Road stride ready into off-road tile resets stride without giving free off-road move.
            var roadUnit = new PlanetaryUnitState(5, UnitKind.Warrior, HexCoord.FromOffset(1, 2));
            Assert.That(roadUnit.MoveAlongPath(dimensions, terrain, [HexCoord.FromOffset(2, 2)], roads), Is.True);
            Assert.That(roadUnit.HasRoadStrideBonus, Is.True);
            HexPathResult offRoadFromStride = UnitPathfinder.FindPath(dimensions, terrain, roadUnit, HexCoord.FromOffset(2, 3), roads);
            Assert.That(offRoadFromStride.IsReachable, Is.True);
            Assert.That(offRoadFromStride.TotalCost, Is.EqualTo(1));

            // E-W cylindrical seam crossing (col 11 <-> col 0) works for both FindPath and MoveAlongPath.
            var seamUnit = new PlanetaryUnitState(6, UnitKind.Warrior, HexCoord.FromOffset(11, 2));
            HexPathResult seamPath = UnitPathfinder.FindPath(dimensions, terrain, seamUnit, HexCoord.FromOffset(1, 2), roads);
            Assert.That(seamPath.IsReachable, Is.True);
            Assert.That(seamPath.Steps, Has.Count.EqualTo(2));
            Assert.That(seamPath.TotalCost, Is.EqualTo(2));
            Assert.That(seamUnit.MoveAlongPath(dimensions, terrain, seamPath.Steps, roads), Is.True);
            Assert.That(seamUnit.Position, Is.EqualTo(HexCoord.FromOffset(1, 2)));
        }
    }
}
