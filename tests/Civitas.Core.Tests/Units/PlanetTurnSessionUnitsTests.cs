using Civitas.Core.AI;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Units;

[TestFixture]
internal sealed class PlanetTurnSessionUnitsTests
{
    private static TerrainKind[] CreateGrasslandTerrain(HexMapDimensions dimensions)
    {
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        return terrain;
    }

    [Test]
    public void SessionInitializesStartingSettlerInRosterAndKeepsSettlerSynchronized()
    {
        var dims = new HexMapDimensions(width: 14, height: 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dims);
        var start = HexCoord.FromOffset(4, 5);
        var session = new PlanetTurnSession(dims, terrain, new BorderGrid(dims), start);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.Units, Has.Count.EqualTo(1));
            PlanetaryUnitState startingSettler = session.Units[0];
            Assert.That(startingSettler.Kind, Is.EqualTo(UnitKind.Settler));
            Assert.That(startingSettler.Position, Is.EqualTo(start));
            Assert.That(startingSettler.MovementPoints, Is.EqualTo(SettlerUnit.DefaultMaxMovementPoints));
            Assert.That(startingSettler.ActionPoints, Is.EqualTo(1));

            // Moving via TryMoveUnit syncs Settler snapshot.
            Assert.That(session.TryMoveUnit(startingSettler.Id, HexCoord.FromOffset(6, 5)), Is.True);
            Assert.That(session.Settler.Position, Is.EqualTo(HexCoord.FromOffset(6, 5)));
            Assert.That(session.Settler.MovementPoints, Is.EqualTo(22));

            // Settling via TryExecuteUnitAction(FoundSettlement) syncs Settler.IsAlive = false.
            Assert.That(session.TryExecuteUnitAction(startingSettler.Id, UnitActionKind.FoundSettlement), Is.True);
            Assert.That(session.LastUnitActionResult?.SettlementFounded, Is.True);
            Assert.That(session.Settler.IsAlive, Is.False);
            Assert.That(session.Units, Is.Empty);
            Assert.That(session.GetSettlementStage(HexCoord.FromOffset(6, 5)), Is.EqualTo(SettlementStage.PioneerCamp));
        }
    }

    [Test]
    public void SessionRecruitsSpecializedUnitsBuildsRoadsAndResetsMpAndApOnEndTurn()
    {
        var dims = new HexMapDimensions(width: 16, height: 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dims);
        terrain[(5 * dims.Width) + 1] = TerrainKind.Mountain;
        var stockpile = new ResourceStockpile(food: 30, materials: 40, energy: 10, credits: 80);
        var start = HexCoord.FromOffset(4, 5);
        var session = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            start,
            initialStockpile: stockpile);

        using (Assert.EnterMultipleScope())
        {
            // Reject out-of-bounds, impassable, and unaffordable recruitment without mutating stockpile.
            Assert.That(session.RecruitUnit(UnitKind.Warrior, HexCoord.FromOffset(4, -1)), Is.Null);
            Assert.That(session.RecruitUnit(UnitKind.Warrior, HexCoord.FromOffset(1, 5)), Is.Null);

            var brokeSession = new PlanetTurnSession(dims, terrain, new BorderGrid(dims), start);
            Assert.That(brokeSession.RecruitUnit(UnitKind.Warrior, start), Is.Null);
            Assert.That(brokeSession.Units, Has.Count.EqualTo(1));

            // Recruit RoadBuilder, BorderGuard, SecretAgent, Warrior, SecretPolice.
            PlanetaryUnitState? roadBuilder = session.RecruitUnit(UnitKind.RoadBuilder, start);
            PlanetaryUnitState? borderGuard = session.RecruitUnit(UnitKind.BorderGuard, start);
            PlanetaryUnitState? secretAgent = session.RecruitUnit(UnitKind.SecretAgent, start);
            PlanetaryUnitState? warrior = session.RecruitUnit(UnitKind.Warrior, start);
            PlanetaryUnitState? secretPolice = session.RecruitUnit(UnitKind.SecretPolice, start);

            Assert.That(roadBuilder, Is.Not.Null);
            Assert.That(borderGuard, Is.Not.Null);
            Assert.That(secretAgent, Is.Not.Null);
            Assert.That(warrior, Is.Not.Null);
            Assert.That(secretPolice, Is.Not.Null);
            Assert.That(session.Units, Has.Count.EqualTo(6));

            // RoadBuilder constructs roads on (4,5) and (5,5)
            Assert.That(session.TryExecuteUnitAction(roadBuilder!.Id, UnitActionKind.BuildRoad), Is.True);
            Assert.That(session.TryMoveUnit(roadBuilder.Id, HexCoord.FromOffset(5, 5)), Is.True);
            Assert.That(session.TryExecuteUnitAction(roadBuilder.Id, UnitActionKind.BuildRoad), Is.True);
            Assert.That(session.RoadTiles, Has.Count.EqualTo(2));

            // Move Warrior across (5,5) and (6,5), check GetValidMoveTargets / FindUnitPath / invalid unit lookups.
            Assert.That(session.GetValidMoveTargets(warrior!.Id), Is.Not.Empty);
            Assert.That(session.GetValidMoveTargets(999), Is.Empty);
            Assert.That(session.FindUnitPath(999, start).IsReachable, Is.False);
            Assert.That(session.FindUnitPath(warrior.Id, HexCoord.FromOffset(6, 5), maskUnexplored: true).IsReachable, Is.True);
            Assert.That(session.TryMoveUnit(999, HexCoord.FromOffset(6, 5)), Is.False);
            Assert.That(session.TryMoveUnit(warrior.Id, HexCoord.FromOffset(1, 5)), Is.False);
            Assert.That(session.TryMoveUnitAlongPath(999, [HexCoord.FromOffset(5, 5)]), Is.False);
            Assert.That(session.TryMoveUnitAlongPath(warrior.Id, [HexCoord.FromOffset(12, 5)]), Is.False);
            Assert.That(session.TryExecuteUnitAction(999, UnitActionKind.Fortify), Is.False);
            Assert.That(session.LastUnitActionResult?.Succeeded, Is.False);

            // BorderGuard patrols border at start (4,5) -> Fence.
            Assert.That(session.TryExecuteUnitAction(borderGuard!.Id, UnitActionKind.PatrolBorder), Is.True);
            Assert.That(session.BorderGrid.GetTile(start).Kind, Is.EqualTo(BorderTileKind.Fence));

            // SecretAgent recon reveals extended radius 5.
            Assert.That(session.TryExecuteUnitAction(secretAgent!.Id, UnitActionKind.ReconEspionage), Is.True);
            Assert.That(session.Fog.GetVisibility(4, 0), Is.EqualTo(VisibilityState.Visible));

            // Spawn hostile SecretAgent near SecretPolice & hostile Warrior near Warrior.
            PlanetaryUnitState? hostileAgent = session.SpawnHostileUnit(UnitKind.SecretAgent, HexCoord.FromOffset(5, 5), "rival-aurelia");
            PlanetaryUnitState? hostileWarrior = session.SpawnHostileUnit(UnitKind.Warrior, HexCoord.FromOffset(5, 5), "rival-valkyria");
            Assert.That(hostileAgent, Is.Not.Null);
            Assert.That(hostileWarrior, Is.Not.Null);
            Assert.That(session.SpawnHostileUnit(UnitKind.Warrior, HexCoord.FromOffset(1, 5), "rival-valkyria"), Is.Null);
            Assert.Throws<ArgumentException>(() => session.SpawnHostileUnit(UnitKind.Warrior, start, PlanetaryUnitState.DefaultPlayerCivId));

            // SecretPolice exposes hostile SecretAgent.
            Assert.That(session.TryExecuteUnitAction(secretPolice!.Id, UnitActionKind.CounterIntelligence), Is.True);
            Assert.That(session.LastUnitActionResult?.ExposedUnitCount, Is.EqualTo(1));
            Assert.That(hostileAgent!.IsStealthed, Is.False);

            // Warrior attacks adjacent hostileWarrior at (5,5).
            Assert.That(session.TryExecuteUnitAction(warrior.Id, UnitActionKind.Attack, HexCoord.FromOffset(5, 5)), Is.True);
            Assert.That(hostileWarrior!.Health, Is.LessThan(100));

            // EndTurn restores MP and AP for all living units.
            session.EndTurn();
            Assert.That(roadBuilder.MovementPoints, Is.EqualTo(roadBuilder.MaxMovementPoints));
            Assert.That(roadBuilder.ActionPoints, Is.EqualTo(roadBuilder.MaxActionPoints));
            Assert.That(borderGuard.ActionPoints, Is.EqualTo(borderGuard.MaxActionPoints));
        }
    }

    [Test]
    public void SessionWarriorCanAttackAdjacentRivalBorderOutpost()
    {
        var dims = new HexMapDimensions(width: 18, height: 12, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dims);
        var borderGrid = new BorderGrid(dims);
        var stockpile = new ResourceStockpile(food: 20, materials: 20, energy: 10, credits: 40);
        var session = new PlanetTurnSession(dims, terrain, borderGrid, HexCoord.FromOffset(2, 2), initialStockpile: stockpile);
        session.EnableRivalNations(WorldSeed.Default, rivalCount: 1);

        RivalNationState rival = session.RivalNations[0];
        HexCoord rivalBorderCoord = HexCoord.FromOffset(10, 6);
        borderGrid.SetTile(rivalBorderCoord, TileBorderState.ForStructure(BorderTileKind.Fence));
        rival.AddOwnedBorderCoord(rivalBorderCoord);

        PlanetaryUnitState? warrior = session.RecruitUnit(UnitKind.Warrior, HexCoord.FromOffset(9, 6));
        Assert.That(warrior, Is.Not.Null);

        bool attacked = session.TryExecuteUnitAction(warrior!.Id, UnitActionKind.Attack, rivalBorderCoord);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(attacked, Is.True);
            Assert.That(session.LastUnitActionResult?.TargetDefeated, Is.True);
            Assert.That(borderGrid.GetTile(rivalBorderCoord).Kind, Is.EqualTo(BorderTileKind.None));
            Assert.That(warrior.Health, Is.LessThan(100));
        }
    }

    [Test]
    public void SessionSyncsSettlerMpOverRoadsAndMarksSettlerDeadWhenDefeatedInCombat()
    {
        var dims = new HexMapDimensions(width: 14, height: 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dims);
        var start = HexCoord.FromOffset(3, 5);
        var stockpile = new ResourceStockpile(food: 20, materials: 40, energy: 10, credits: 40);
        var session = new PlanetTurnSession(dims, terrain, new BorderGrid(dims), start, initialStockpile: stockpile);

        PlanetaryUnitState? roadBuilder = session.RecruitUnit(UnitKind.RoadBuilder, HexCoord.FromOffset(4, 5));
        Assert.That(roadBuilder, Is.Not.Null);
        Assert.That(session.TryExecuteUnitAction(roadBuilder!.Id, UnitActionKind.BuildRoad), Is.True);
        Assert.That(session.TryMoveUnit(roadBuilder.Id, HexCoord.FromOffset(5, 5)), Is.True);
        Assert.That(session.TryExecuteUnitAction(roadBuilder.Id, UnitActionKind.BuildRoad), Is.True);

        // Move primary Settler across (4,5) and (5,5) roads via TryMoveSettlerAlongPath -> 1 + 0 = 1 MP spent.
        Assert.That(session.TryMoveUnit(roadBuilder.Id, HexCoord.FromOffset(4, 4)), Is.True);
        Assert.That(session.TryMoveSettlerAlongPath([HexCoord.FromOffset(4, 5), HexCoord.FromOffset(5, 5)]), Is.True);
        Assert.That(session.Settler.MovementPoints, Is.EqualTo(23));
        Assert.That(session.Units[0].MovementPoints, Is.EqualTo(23));

        // Hostile Warriors attack and defeat primary Settler (CombatStrength 0 takes 80 dmg per hit).
        PlanetaryUnitState? hostile1 = session.SpawnHostileUnit(UnitKind.Warrior, HexCoord.FromOffset(6, 5), "rival-valkyria");
        PlanetaryUnitState? hostile2 = session.SpawnHostileUnit(UnitKind.Warrior, HexCoord.FromOffset(6, 5), "rival-valkyria");
        Assert.That(hostile1, Is.Not.Null);
        Assert.That(hostile2, Is.Not.Null);
        Assert.That(session.TryExecuteUnitAction(hostile1!.Id, UnitActionKind.Attack, HexCoord.FromOffset(5, 5)), Is.True);
        Assert.That(session.TryExecuteUnitAction(hostile2!.Id, UnitActionKind.Attack, HexCoord.FromOffset(5, 5)), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.LastUnitActionResult?.TargetDefeated, Is.True);
            Assert.That(session.Settler.IsAlive, Is.False);
            Assert.That(session.Settler.MovementPoints, Is.Zero);
            Assert.That(session.TrySettle(), Is.False);
        }

        // Recruited Settler cannot found a PioneerCamp on a tile already occupied by a SpecializedSite.
        HexCoord siteCoord = HexCoord.FromOffset(8, 5);
        Assert.That(session.TryEstablishSpecializedSite(siteCoord, SpecializedSiteKind.Outpost), Is.True);
        PlanetaryUnitState? recruitedSettler = session.RecruitUnit(UnitKind.Settler, siteCoord);
        Assert.That(recruitedSettler, Is.Not.Null);
        Assert.That(session.TryExecuteUnitAction(recruitedSettler!.Id, UnitActionKind.FoundSettlement), Is.False);
        Assert.That(session.LastUnitActionResult?.Succeeded, Is.False);
        Assert.That(recruitedSettler.IsAlive, Is.True);
    }
}
