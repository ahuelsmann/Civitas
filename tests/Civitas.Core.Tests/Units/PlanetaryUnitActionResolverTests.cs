using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Weather;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Units;

[TestFixture]
internal sealed class PlanetaryUnitActionResolverTests
{
    private static (HexMapDimensions Dimensions, TerrainKind[] Terrain, FogGrid Fog, BorderGrid BorderGrid, List<PlanetaryUnitState> Units, HashSet<HexCoord> Roads, Dictionary<int, SettlementStage> Settlements, PlanetaryUnitActionContext Context)
        CreateContext(int width = 16, int height = 10, bool wrapsEastWest = true)
    {
        var dimensions = new HexMapDimensions(width, height, wrapsEastWest);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        var fog = new FogGrid(dimensions);
        var borderGrid = new BorderGrid(dimensions);
        var units = new List<PlanetaryUnitState>();
        var roads = new HashSet<HexCoord>();
        var settlements = new Dictionary<int, SettlementStage>();
        var context = new PlanetaryUnitActionContext(dimensions, terrain, fog, borderGrid, units, roads, settlements);
        return (dimensions, terrain, fog, borderGrid, units, roads, settlements, context);
    }

    [Test]
    public void ContextResultAndStaticValidationGuardsRejectInvalidInputs()
    {
        var (dims, terrain, fog, borders, units, roads, settlements, ctx) = CreateContext(width: 8, height: 6, wrapsEastWest: false);
        var otherDims = new HexMapDimensions(width: 10, height: 6);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => new PlanetaryUnitActionContext(null!, terrain, fog, borders, units, roads, settlements));
            Assert.Throws<ArgumentNullException>(() => new PlanetaryUnitActionContext(dims, null!, fog, borders, units, roads, settlements));
            Assert.Throws<ArgumentNullException>(() => new PlanetaryUnitActionContext(dims, terrain, null!, borders, units, roads, settlements));
            Assert.Throws<ArgumentNullException>(() => new PlanetaryUnitActionContext(dims, terrain, fog, null!, units, roads, settlements));
            Assert.Throws<ArgumentNullException>(() => new PlanetaryUnitActionContext(dims, terrain, fog, borders, null!, roads, settlements));
            Assert.Throws<ArgumentNullException>(() => new PlanetaryUnitActionContext(dims, terrain, fog, borders, units, null!, settlements));
            Assert.Throws<ArgumentNullException>(() => new PlanetaryUnitActionContext(dims, terrain, fog, borders, units, roads, null!));
            Assert.Throws<ArgumentException>(() => new PlanetaryUnitActionContext(dims, [TerrainKind.Grassland], fog, borders, units, roads, settlements));
            Assert.Throws<ArgumentException>(() => new PlanetaryUnitActionContext(dims, terrain, new FogGrid(otherDims), borders, units, roads, settlements));
            Assert.Throws<ArgumentException>(() => new PlanetaryUnitActionContext(dims, terrain, fog, new BorderGrid(otherDims), units, roads, settlements));
            Assert.That(ctx.Terrain.Length, Is.EqualTo(dims.TotalTiles));

            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitActionResult(false, (UnitActionKind)99, 1, HexCoord.Origin, 0, "bad"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitActionResult(false, UnitActionKind.Attack, -1, HexCoord.Origin, 0, "bad"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitActionResult(false, UnitActionKind.Attack, 1, HexCoord.Origin, -1, "bad"));
            Assert.Throws<ArgumentException>(() => new UnitActionResult(false, UnitActionKind.Attack, 1, HexCoord.Origin, 0, " "));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitActionResult(false, UnitActionKind.Attack, 1, HexCoord.Origin, 0, "x", damageDealt: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitActionResult(false, UnitActionKind.Attack, 1, HexCoord.Origin, 0, "x", counterDamageTaken: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitActionResult(false, UnitActionKind.Attack, 1, HexCoord.Origin, 0, "x", exposedUnitCount: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitActionResult(false, UnitActionKind.Attack, 1, HexCoord.Origin, 0, "x", revealedTileCount: -1));

            Assert.Throws<ArgumentOutOfRangeException>(() => PlanetaryUnitActionResolver.CanPerformAction((UnitKind)99, UnitActionKind.Attack));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlanetaryUnitActionResolver.CanPerformAction(UnitKind.Warrior, (UnitActionKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlanetaryUnitActionResolver.GetActionPointCost((UnitActionKind)99));
            Assert.Throws<ArgumentNullException>(() => PlanetaryUnitActionResolver.GetWrappedDistance(null!, HexCoord.Origin, HexCoord.Origin));
            Assert.Throws<ArgumentNullException>(() => PlanetaryUnitActionResolver.Execute(null!, UnitActionKind.Attack, null, ctx));
            Assert.Throws<ArgumentNullException>(() => PlanetaryUnitActionResolver.Execute(new PlanetaryUnitState(1, UnitKind.Warrior, HexCoord.Origin), UnitActionKind.Attack, null, null!));

            Assert.That(PlanetaryUnitActionResolver.GetWrappedDistance(dims, HexCoord.FromOffset(0, 2), HexCoord.FromOffset(5, 2)), Is.EqualTo(5));

            var wrapDims = new HexMapDimensions(width: 12, height: 6, wrapsEastWest: true);
            Assert.That(PlanetaryUnitActionResolver.GetWrappedDistance(wrapDims, HexCoord.FromOffset(0, 2), HexCoord.FromOffset(11, 2)), Is.EqualTo(1));

            // Full CanPerformAction matrix check across all 6 UnitKinds and 9 UnitActionKinds.
            foreach (UnitKind uk in Enum.GetValues<UnitKind>())
            {
                foreach (UnitActionKind ak in Enum.GetValues<UnitActionKind>())
                {
                    bool expected = (uk, ak) switch
                    {
                        (UnitKind.Settler, UnitActionKind.FoundSettlement) => true,
                        (UnitKind.Warrior, UnitActionKind.Attack or UnitActionKind.Fortify) => true,
                        (UnitKind.SecretAgent, UnitActionKind.ReconEspionage) => true,
                        (UnitKind.SecretPolice, UnitActionKind.CounterIntelligence or UnitActionKind.Fortify) => true,
                        (UnitKind.BorderGuard, UnitActionKind.PatrolBorder or UnitActionKind.Fortify) => true,
                        (UnitKind.RoadBuilder, UnitActionKind.BuildRoad or UnitActionKind.Terraform or UnitActionKind.BuildImprovement) => true,
                        (UnitKind.Scout, UnitActionKind.SurveyArea or UnitActionKind.Fortify) => true,
                        (UnitKind.ExplorerShip, UnitActionKind.ChartWaters or UnitActionKind.BuildImprovement or UnitActionKind.Fortify) => true,
                        (UnitKind.Envoy, UnitActionKind.DiplomaticMission or UnitActionKind.Fortify) => true,
                        (UnitKind.ReconAirship, UnitActionKind.AerialRecon or UnitActionKind.Fortify) => true,
                        _ => false,
                    };
                    Assert.That(PlanetaryUnitActionResolver.CanPerformAction(uk, ak), Is.EqualTo(expected));
                }
            }

            Assert.Throws<ArgumentException>(() => new PlanetaryUnitActionContext(
                dims, terrain, fog, borders, units, roads, settlements,
                resourceDeposits: [null]));
            Assert.Throws<ArgumentException>(() => new PlanetaryUnitActionContext(
                dims, terrain, fog, borders, units, roads, settlements,
                tileImprovements: [TileImprovementKind.None]));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitActionResult(
                false, UnitActionKind.Terraform, 1, HexCoord.Origin, 0, "x",
                resultingTerrain: (TerrainKind)999));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitActionResult(
                false, UnitActionKind.BuildImprovement, 1, HexCoord.Origin, 0, "x",
                builtImprovementKind: (TileImprovementKind)999));
        }
    }

    [Test]
    public void AllSevenSpecializedActionsExecuteDeterministicallyAndEnforceApCosts()
    {
        var (dims, terrain, fog, borders, units, roads, settlements, ctx) = CreateContext();
        terrain[(4 * dims.Width) + 8] = TerrainKind.Hills;

        var roadBuilder = new PlanetaryUnitState(1, UnitKind.RoadBuilder, HexCoord.FromOffset(4, 4));
        var warrior = new PlanetaryUnitState(2, UnitKind.Warrior, HexCoord.FromOffset(7, 4));
        var hostileWarrior = new PlanetaryUnitState(3, UnitKind.Warrior, HexCoord.FromOffset(8, 4), ownerCivId: "rival-valkyria");
        var borderGuard = new PlanetaryUnitState(4, UnitKind.BorderGuard, HexCoord.FromOffset(5, 6));
        var settler = new PlanetaryUnitState(5, UnitKind.Settler, HexCoord.FromOffset(2, 2));
        var agent = new PlanetaryUnitState(6, UnitKind.SecretAgent, HexCoord.FromOffset(10, 5));
        var hostilePolice = new PlanetaryUnitState(7, UnitKind.SecretPolice, HexCoord.FromOffset(15, 5), ownerCivId: "rival-valkyria");
        var hostileAgent = new PlanetaryUnitState(8, UnitKind.SecretAgent, HexCoord.FromOffset(13, 5), ownerCivId: "rival-valkyria");
        var playerPolice = new PlanetaryUnitState(9, UnitKind.SecretPolice, HexCoord.FromOffset(12, 5));

        units.AddRange([roadBuilder, warrior, hostileWarrior, borderGuard, settler, agent, hostilePolice, hostileAgent, playerPolice]);

        using (Assert.EnterMultipleScope())
        {
            // 1. RoadBuilder -> BuildRoad
            UnitActionResult roadRes = PlanetaryUnitActionResolver.Execute(roadBuilder, UnitActionKind.BuildRoad, null, ctx);
            Assert.That(roadRes.Succeeded, Is.True);
            Assert.That(roadRes.ActionKind, Is.EqualTo(UnitActionKind.BuildRoad));
            Assert.That(roadRes.UnitId, Is.EqualTo(roadBuilder.Id));
            Assert.That(roadRes.TargetCoord, Is.EqualTo(HexCoord.FromOffset(4, 4)));
            Assert.That(roadRes.RoadBuilt, Is.True);
            Assert.That(roadRes.ActionPointsSpent, Is.EqualTo(1));
            Assert.That(roadRes.Summary, Is.Not.Empty);
            Assert.That(roads, Contains.Item(HexCoord.FromOffset(4, 4)));
            Assert.That(roadBuilder.ActionPoints, Is.EqualTo(1));

            // Duplicate road fails without spending AP.
            UnitActionResult dupRoad = PlanetaryUnitActionResolver.Execute(roadBuilder, UnitActionKind.BuildRoad, null, ctx);
            Assert.That(dupRoad.Succeeded, Is.False);
            Assert.That(roadBuilder.ActionPoints, Is.EqualTo(1));

            // 2. BorderGuard -> PatrolBorder (Fence -> Wall -> FortifiedLine) & Fortify
            UnitActionResult patrol1 = PlanetaryUnitActionResolver.Execute(borderGuard, UnitActionKind.PatrolBorder, null, ctx);
            Assert.That(patrol1.Succeeded, Is.True);
            Assert.That(patrol1.BorderPatrolled, Is.True);
            Assert.That(borders.GetTile(5, 6).Kind, Is.EqualTo(BorderTileKind.Fence));
            Assert.That(borderGuard.BorderDefenseBonus, Is.EqualTo(PlanetaryUnitActionResolver.BorderPatrolDefenseBonus));

            UnitActionResult patrol2 = PlanetaryUnitActionResolver.Execute(borderGuard, UnitActionKind.PatrolBorder, null, ctx);
            Assert.That(patrol2.Succeeded, Is.True);
            Assert.That(borders.GetTile(5, 6).Kind, Is.EqualTo(BorderTileKind.Wall));
            Assert.That(borderGuard.ActionPoints, Is.Zero);

            // Exhausted AP rejects Fortify.
            UnitActionResult noApFortify = PlanetaryUnitActionResolver.Execute(borderGuard, UnitActionKind.Fortify, null, ctx);
            Assert.That(noApFortify.Succeeded, Is.False);
            Assert.That(noApFortify.ActionPointsSpent, Is.Zero);

            borderGuard.ResetTurnPoints();
            UnitActionResult patrol3 = PlanetaryUnitActionResolver.Execute(borderGuard, UnitActionKind.PatrolBorder, null, ctx);
            Assert.That(patrol3.Succeeded, Is.True);
            Assert.That(borders.GetTile(5, 6).Kind, Is.EqualTo(BorderTileKind.FortifiedLine));

            UnitActionResult patrol4 = PlanetaryUnitActionResolver.Execute(borderGuard, UnitActionKind.PatrolBorder, null, ctx);
            Assert.That(patrol4.Succeeded, Is.True);
            Assert.That(borders.GetTile(5, 6).Kind, Is.EqualTo(BorderTileKind.FortifiedLine));

            borderGuard.ResetTurnPoints();
            UnitActionResult fortifyRes = PlanetaryUnitActionResolver.Execute(borderGuard, UnitActionKind.Fortify, null, ctx);
            Assert.That(fortifyRes.Succeeded, Is.True);
            Assert.That(borderGuard.IsFortified, Is.True);
            Assert.That(PlanetaryUnitActionResolver.Execute(borderGuard, UnitActionKind.Fortify, null, ctx).Succeeded, Is.False);

            // 3. Warrior -> Attack adjacent hostile on Hills (deterministic, no randomness)
            UnitActionResult hostileFortify = PlanetaryUnitActionResolver.Execute(hostileWarrior, UnitActionKind.Fortify, null, ctx);
            Assert.That(hostileFortify.Succeeded, Is.True);
            UnitActionResult attack1 = PlanetaryUnitActionResolver.Execute(warrior, UnitActionKind.Attack, HexCoord.FromOffset(8, 4), ctx);
            Assert.That(attack1.Succeeded, Is.True);
            Assert.That(attack1.DamageDealt, Is.GreaterThan(0));
            Assert.That(attack1.CounterDamageTaken, Is.GreaterThan(0));
            Assert.That(attack1.TargetDefeated, Is.False);
            Assert.That(hostileWarrior.Health, Is.EqualTo(100 - attack1.DamageDealt));
            Assert.That(warrior.Health, Is.EqualTo(100 - attack1.CounterDamageTaken));

            // 4. SecretAgent -> ReconEspionage reveals extended radius (VisionRadius + 2 = 5) while staying stealthed (police at 15,5 is distance 5 > 3).
            // Test both non-self target within VisionRadius and center target.
            UnitActionResult reconTarget = PlanetaryUnitActionResolver.Execute(agent, UnitActionKind.ReconEspionage, HexCoord.FromOffset(8, 5), ctx);
            Assert.That(reconTarget.Succeeded, Is.True);
            Assert.That(reconTarget.TargetCoord, Is.EqualTo(HexCoord.FromOffset(8, 5)));
            Assert.That(agent.IsStealthed, Is.True);
            Assert.That(fog.GetVisibility(3, 5), Is.EqualTo(VisibilityState.Visible));

            UnitActionResult recon1 = PlanetaryUnitActionResolver.Execute(agent, UnitActionKind.ReconEspionage, null, ctx);
            Assert.That(recon1.Succeeded, Is.True);
            Assert.That(recon1.RevealedTileCount, Is.GreaterThanOrEqualTo(0));
            Assert.That(agent.IsStealthed, Is.True);
            Assert.That(fog.GetVisibility(10, 0), Is.EqualTo(VisibilityState.Visible));

            // Move agent next to hostile SecretPolice (at 15,5) -> recon exposes agent!
            agent.ResetTurnPoints();
            Assert.That(agent.MoveAlongPath(dims, terrain, [HexCoord.FromOffset(11, 5), HexCoord.FromOffset(12, 5), HexCoord.FromOffset(13, 5), HexCoord.FromOffset(14, 5)]), Is.True);
            UnitActionResult recon2 = PlanetaryUnitActionResolver.Execute(agent, UnitActionKind.ReconEspionage, null, ctx);
            Assert.That(recon2.Succeeded, Is.True);
            Assert.That(agent.IsStealthed, Is.False);

            // 5. SecretPolice -> CounterIntelligence detects & exposes stealthed hostile SecretAgent within radius 3.
            Assert.That(hostileAgent.IsStealthed, Is.True);
            UnitActionResult counterRes = PlanetaryUnitActionResolver.Execute(playerPolice, UnitActionKind.CounterIntelligence, null, ctx);
            Assert.That(counterRes.Succeeded, Is.True);
            Assert.That(counterRes.ExposedUnitCount, Is.EqualTo(1));
            Assert.That(hostileAgent.IsStealthed, Is.False);

            // Second sweep finds zero remaining stealthed agents.
            UnitActionResult counterEmpty = PlanetaryUnitActionResolver.Execute(playerPolice, UnitActionKind.CounterIntelligence, null, ctx);
            Assert.That(counterEmpty.Succeeded, Is.True);
            Assert.That(counterEmpty.ExposedUnitCount, Is.Zero);

            // 6. Settler -> FoundSettlement consumes Settler and creates PioneerCamp.
            UnitActionResult settleRes = PlanetaryUnitActionResolver.Execute(settler, UnitActionKind.FoundSettlement, null, ctx);
            Assert.That(settleRes.Succeeded, Is.True);
            Assert.That(settleRes.SettlementFounded, Is.True);
            Assert.That(settler.IsAlive, Is.False);
            Assert.That(units, Does.Not.Contain(settler));
            Assert.That(settlements[(2 * dims.Width) + 2], Is.EqualTo(SettlementStage.PioneerCamp));

            // Dead settler cannot act again.
            Assert.That(PlanetaryUnitActionResolver.Execute(settler, UnitActionKind.FoundSettlement, null, ctx).Succeeded, Is.False);
        }
    }

    [Test]
    public void ResolverCoversCombatVictoryMutualKillOutpostsAndEdgeFailures()
    {
        var (dims, terrain, fog, borders, units, roads, settlements, _) = CreateContext();
        terrain[(5 * dims.Width) + 4] = TerrainKind.Hills;
        terrain[(5 * dims.Width) + 5] = TerrainKind.Forest;
        terrain[(2 * dims.Width) + 2] = TerrainKind.Mountain;
        settlements[(1 * dims.Width) + 1] = SettlementStage.PioneerCamp;

        bool outpostDefeated = false;
        var ctx = new PlanetaryUnitActionContext(
            dims,
            terrain,
            fog,
            borders,
            units,
            roads,
            settlements,
            isRivalBorderTile: coord => coord == HexCoord.FromOffset(6, 5),
            tryAttackHostileOutpost: (coord, _) =>
            {
                if (coord == HexCoord.FromOffset(6, 5))
                {
                    outpostDefeated = true;
                    return new OutpostCombatOutcome(DamageDealt: 100, CounterDamageTaken: 10, Defeated: true);
                }

                if (coord == HexCoord.FromOffset(7, 4))
                {
                    return new OutpostCombatOutcome(DamageDealt: 25, CounterDamageTaken: 0, Defeated: false);
                }

                return null;
            });

        var warriorOnHills = new PlanetaryUnitState(1, UnitKind.Warrior, HexCoord.FromOffset(4, 5));
        warriorOnHills.SetBorderDefenseBonus(1);
        var weakSettler = new PlanetaryUnitState(2, UnitKind.Settler, HexCoord.FromOffset(5, 5), ownerCivId: "rival-valkyria");
        var strongerDefender = new PlanetaryUnitState(3, UnitKind.BorderGuard, HexCoord.FromOffset(5, 5), ownerCivId: "rival-valkyria");
        var guard = new PlanetaryUnitState(4, UnitKind.BorderGuard, HexCoord.FromOffset(6, 5));
        var roadBuilder = new PlanetaryUnitState(5, UnitKind.RoadBuilder, HexCoord.FromOffset(2, 2));
        var settlerOnMountain = new PlanetaryUnitState(6, UnitKind.Settler, HexCoord.FromOffset(2, 2));
        var settlerOnCamp = new PlanetaryUnitState(7, UnitKind.Settler, HexCoord.FromOffset(1, 1));
        var agent = new PlanetaryUnitState(8, UnitKind.SecretAgent, HexCoord.FromOffset(10, 5));
        var police = new PlanetaryUnitState(9, UnitKind.SecretPolice, HexCoord.FromOffset(10, 4));
        var doomedAttacker = new PlanetaryUnitState(10, UnitKind.Warrior, HexCoord.FromOffset(4, 4), health: 5);
        var strongHostile = new PlanetaryUnitState(11, UnitKind.Warrior, HexCoord.FromOffset(3, 4), ownerCivId: "rival-valkyria");
        var dyingHostile = new PlanetaryUnitState(12, UnitKind.Settler, HexCoord.FromOffset(5, 4), ownerCivId: "rival-valkyria", health: 10);

        units.AddRange([warriorOnHills, weakSettler, strongerDefender, guard, roadBuilder, settlerOnMountain, settlerOnCamp, agent, police, doomedAttacker, strongHostile, dyingHostile]);

        using (Assert.EnterMultipleScope())
        {
            // Invalid action targets and terrain preconditions.
            Assert.That(PlanetaryUnitActionResolver.Execute(warriorOnHills, UnitActionKind.BuildRoad, null, ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(warriorOnHills, UnitActionKind.Attack, null, ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(warriorOnHills, UnitActionKind.Attack, HexCoord.FromOffset(8, 5), ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(warriorOnHills, UnitActionKind.Attack, HexCoord.FromOffset(5, -1), ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(warriorOnHills, UnitActionKind.Attack, HexCoord.FromOffset(3, 5), ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(warriorOnHills, UnitActionKind.Fortify, HexCoord.FromOffset(5, 5), ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(guard, UnitActionKind.PatrolBorder, null, ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(guard, UnitActionKind.PatrolBorder, HexCoord.FromOffset(5, 5), ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(roadBuilder, UnitActionKind.BuildRoad, HexCoord.FromOffset(5, 5), ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(roadBuilder, UnitActionKind.BuildRoad, null, ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(roadBuilder, UnitActionKind.PatrolBorder, null, ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(settlerOnMountain, UnitActionKind.FoundSettlement, null, ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(settlerOnCamp, UnitActionKind.FoundSettlement, null, ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(settlerOnCamp, UnitActionKind.FoundSettlement, HexCoord.FromOffset(2, 1), ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(agent, UnitActionKind.ReconEspionage, HexCoord.FromOffset(0, 0), ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(police, UnitActionKind.CounterIntelligence, HexCoord.FromOffset(0, 0), ctx).Succeeded, Is.False);

            // BorderGuard on impassable terrain fails PatrolBorder.
            var mountainGuard = new PlanetaryUnitState(13, UnitKind.BorderGuard, HexCoord.FromOffset(2, 2));
            units.Add(mountainGuard);
            Assert.That(PlanetaryUnitActionResolver.Execute(mountainGuard, UnitActionKind.PatrolBorder, null, ctx).Succeeded, Is.False);

            // Attack picks strongest stacked defender (BorderGuard over Settler) on Forest.
            UnitActionResult hitStrongest = PlanetaryUnitActionResolver.Execute(warriorOnHills, UnitActionKind.Attack, HexCoord.FromOffset(5, 5), ctx);
            Assert.That(hitStrongest.Succeeded, Is.True);
            Assert.That(strongerDefender.Health, Is.LessThan(100));
            Assert.That(weakSettler.Health, Is.EqualTo(100));

            // Attack kills dying hostile Settler (CombatStrength == 0 -> 0 counter-damage) and removes it from Units.
            UnitActionResult killSettler = PlanetaryUnitActionResolver.Execute(warriorOnHills, UnitActionKind.Attack, HexCoord.FromOffset(5, 4), ctx);
            Assert.That(killSettler.Succeeded, Is.True);
            Assert.That(killSettler.TargetDefeated, Is.True);
            Assert.That(killSettler.CounterDamageTaken, Is.Zero);
            Assert.That(units, Does.Not.Contain(dyingHostile));

            // Fatal counter-damage removes doomed attacker from Units.
            UnitActionResult fatalCounter = PlanetaryUnitActionResolver.Execute(doomedAttacker, UnitActionKind.Attack, HexCoord.FromOffset(3, 4), ctx);
            Assert.That(fatalCounter.Succeeded, Is.True);
            Assert.That(doomedAttacker.IsAlive, Is.False);
            Assert.That(units, Does.Not.Contain(doomedAttacker));

            // Outpost attacks: defeated & non-defeated.
            UnitActionResult outpostHit = PlanetaryUnitActionResolver.Execute(guard, UnitActionKind.Attack, HexCoord.FromOffset(6, 5), ctx);
            Assert.That(outpostHit.Succeeded, Is.False); // BorderGuard cannot Attack.

            var raider = new PlanetaryUnitState(14, UnitKind.Warrior, HexCoord.FromOffset(6, 4));
            units.Add(raider);
            UnitActionResult raidDefeat = PlanetaryUnitActionResolver.Execute(raider, UnitActionKind.Attack, HexCoord.FromOffset(6, 5), ctx);
            Assert.That(raidDefeat.Succeeded, Is.True);
            Assert.That(raidDefeat.TargetDefeated, Is.True);
            Assert.That(raidDefeat.CounterDamageTaken, Is.EqualTo(10));
            Assert.That(outpostDefeated, Is.True);
            Assert.That(raider.Health, Is.EqualTo(90));

            UnitActionResult raidPartial = PlanetaryUnitActionResolver.Execute(raider, UnitActionKind.Attack, HexCoord.FromOffset(7, 4), ctx);
            Assert.That(raidPartial.Succeeded, Is.True);
            Assert.That(raidPartial.TargetDefeated, Is.False);
            Assert.That(raidPartial.DamageDealt, Is.EqualTo(25));

            // Fatal counter-damage on outpost attack removes attacker.
            var frailRaider = new PlanetaryUnitState(15, UnitKind.Warrior, HexCoord.FromOffset(6, 4), health: 5);
            units.Add(frailRaider);
            UnitActionResult fatalOutpost = PlanetaryUnitActionResolver.Execute(frailRaider, UnitActionKind.Attack, HexCoord.FromOffset(6, 5), ctx);
            Assert.That(fatalOutpost.Succeeded, Is.True);
            Assert.That(frailRaider.IsAlive, Is.False);
            Assert.That(units, Does.Not.Contain(frailRaider));
        }
    }

    [Test]
    public void RoadBuilderTerraformAndBuildImprovementActionsEnforceRulesAndCosts()
    {
        var dims = new HexMapDimensions(width: 12, height: 8, wrapsEastWest: true);
        var terrain = new TerrainKind[dims.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        terrain[(2 * dims.Width) + 2] = TerrainKind.Marsh;
        terrain[(3 * dims.Width) + 2] = TerrainKind.Mountain; // (col=2, row=3)
        terrain[(2 * dims.Width) + 4] = TerrainKind.Coast;    // (col=4, row=2)
        terrain[(2 * dims.Width) + 6] = TerrainKind.Coast;    // (col=6, row=2)
        terrain[(2 * dims.Width) + 3] = TerrainKind.Grassland;// (col=3, row=2)
        terrain[(3 * dims.Width) + 3] = TerrainKind.Plains;   // (col=3, row=3)

        var deposits = new TileResourceDeposit?[dims.TotalTiles];
        deposits[(2 * dims.Width) + 4] = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Fish);
        deposits[(2 * dims.Width) + 6] = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Fish);
        deposits[(3 * dims.Width) + 3] = new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Grapes);

        var improvements = new TileImprovementKind[dims.TotalTiles];
        var fog = new FogGrid(dims);
        var borders = new BorderGrid(dims);
        var units = new List<PlanetaryUnitState>();
        var roads = new HashSet<HexCoord>();
        var settlements = new Dictionary<int, SettlementStage>
        {
            [(4 * dims.Width) + 4] = SettlementStage.PioneerCamp,
        };
        HexCoord siteCoord = HexCoord.FromOffset(4, 5);
        HexCoord rivalBorderCoord = HexCoord.FromOffset(5, 3);
        var stockpile = new ResourceStockpile(food: 10, materials: 20, energy: 10, credits: 30);

        var ctx = new PlanetaryUnitActionContext(
            dims,
            terrain,
            fog,
            borders,
            units,
            roads,
            settlements,
            isRivalBorderTile: c => c == rivalBorderCoord,
            resourceDeposits: deposits,
            tileImprovements: improvements,
            stockpile: stockpile,
            hasSpecializedSite: c => c == siteCoord);

        var builder = new PlanetaryUnitState(1, UnitKind.RoadBuilder, HexCoord.FromOffset(2, 2));
        units.Add(builder);

        using (Assert.EnterMultipleScope())
        {
            // Display names for new actions.
            Assert.That(UnitActionKind.Terraform.GetDisplayName(), Is.EqualTo("Terraform"));
            Assert.That(UnitActionKind.BuildImprovement.GetDisplayName(), Is.EqualTo("Build Improvement"));

            // Cannot terraform off-tile.
            Assert.That(PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.Terraform, HexCoord.FromOffset(3, 2), ctx).Succeeded, Is.False);

            // Drain Marsh -> Grassland.
            UnitActionResult drainRes = PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.Terraform, null, ctx);
            Assert.That(drainRes.Succeeded, Is.True);
            Assert.That(drainRes.TerrainTransformed, Is.True);
            Assert.That(drainRes.ResultingTerrain, Is.EqualTo(TerrainKind.Grassland));
            Assert.That(terrain[(2 * dims.Width) + 2], Is.EqualTo(TerrainKind.Grassland));

            // Build Farm on drained Grassland.
            UnitActionResult farmRes = PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.BuildImprovement, null, ctx);
            Assert.That(farmRes.Succeeded, Is.True);
            Assert.That(farmRes.ImprovementBuilt, Is.True);
            Assert.That(farmRes.BuiltImprovementKind, Is.EqualTo(TileImprovementKind.Farm));
            Assert.That(improvements[(2 * dims.Width) + 2], Is.EqualTo(TileImprovementKind.Farm));

            // Duplicate improvement fails.
            Assert.That(PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.BuildImprovement, null, ctx).Succeeded, Is.False);

            // Cannot Plant Forest on Grassland that already has an incompatible Farm.
            builder.ResetTurnPoints();
            Assert.That(PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.Terraform, null, ctx).Succeeded, Is.False);

            // Cannot improve off-tile for land tiles, or occupied settlement/site tiles.
            Assert.That(PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.BuildImprovement, HexCoord.FromOffset(3, 2), ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.BuildImprovement, HexCoord.FromOffset(4, 4), ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.BuildImprovement, siteCoord, ctx).Succeeded, Is.False);

            // Move builder from (2,2) to (3,2) Grassland, and verify Mountain (2,3) & out-of-range Coast (6,2) fail.
            Assert.That(builder.MoveAlongPath(dims, terrain, [HexCoord.FromOffset(3, 2)]), Is.True);
            Assert.That(PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.BuildImprovement, HexCoord.FromOffset(6, 2), ctx).Succeeded, Is.False);

            // Move builder to (3,3) (Plains with Grapes) -> builds Plantation.
            Assert.That(builder.MoveAlongPath(dims, terrain, [HexCoord.FromOffset(3, 3)]), Is.True);
            UnitActionResult plantationRes = PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.BuildImprovement, null, ctx);
            Assert.That(plantationRes.Succeeded, Is.True);
            Assert.That(plantationRes.BuiltImprovementKind, Is.EqualTo(TileImprovementKind.Plantation));

            // From (3,3), distance to (4,2) is 1 hex! Deploy FishingBoats on (4,2).
            builder.ResetTurnPoints();
            UnitActionResult boatRes = PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.BuildImprovement, HexCoord.FromOffset(4, 2), ctx);
            Assert.That(boatRes.Succeeded, Is.True);
            Assert.That(boatRes.BuiltImprovementKind, Is.EqualTo(TileImprovementKind.FishingBoats));

            // Insufficient resources fails cleanly without spending AP.
            var poorStockpile = new ResourceStockpile();
            var poorCtx = new PlanetaryUnitActionContext(
                dims,
                terrain,
                fog,
                borders,
                units,
                roads,
                settlements,
                resourceDeposits: deposits,
                tileImprovements: improvements,
                stockpile: poorStockpile);
            builder.ResetTurnPoints();
            Assert.That(builder.MoveAlongPath(dims, terrain, [HexCoord.FromOffset(2, 3) /* impassable Mountain */]), Is.False);
            Assert.That(builder.MoveAlongPath(dims, terrain, [HexCoord.FromOffset(3, 2)]), Is.True);
            Assert.That(PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.Terraform, null, poorCtx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.BuildImprovement, null, poorCtx).Succeeded, Is.False);
            Assert.That(builder.ActionPoints, Is.EqualTo(2));

            // Non-terraformable terrain (Hills) fails Terraform.
            terrain[(2 * dims.Width) + 3] = TerrainKind.Hills;
            Assert.That(PlanetaryUnitActionResolver.Execute(builder, UnitActionKind.Terraform, null, ctx).Succeeded, Is.False);

            // Rival border tile blocks Terraform and BuildImprovement.
            var rivalBuilder = new PlanetaryUnitState(2, UnitKind.RoadBuilder, rivalBorderCoord);
            units.Add(rivalBuilder);
            Assert.That(PlanetaryUnitActionResolver.Execute(rivalBuilder, UnitActionKind.Terraform, null, ctx).Succeeded, Is.False);
            Assert.That(PlanetaryUnitActionResolver.Execute(rivalBuilder, UnitActionKind.BuildImprovement, null, ctx).Succeeded, Is.False);

            // Settling via FoundSettlement clears existing improvement on target tile.
            HexCoord settleTarget = HexCoord.FromOffset(1, 1);
            improvements[(1 * dims.Width) + 1] = TileImprovementKind.Farm;
            var settler = new PlanetaryUnitState(3, UnitKind.Settler, settleTarget);
            units.Add(settler);
            Assert.That(PlanetaryUnitActionResolver.Execute(settler, UnitActionKind.FoundSettlement, null, ctx).Succeeded, Is.True);
            Assert.That(improvements[(1 * dims.Width) + 1], Is.EqualTo(TileImprovementKind.None));
        }
    }

    [Test]
    public void RoadAndSettlementSeparationPreventsCoexistenceAcrossUnitsSessionAndRestore()
    {
        var dimensions = new HexMapDimensions(width: 16, height: 12, wrapsEastWest: true);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        HexCoord start = HexCoord.FromOffset(4, 4);
        HexCoord roadCoord = HexCoord.FromOffset(5, 4);
        HexCoord siteCoord = HexCoord.FromOffset(6, 4);

        var session = new PlanetTurnSession(
            dimensions,
            terrain,
            new BorderGrid(dimensions),
            start,
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: new TileResourceDeposit?[dimensions.TotalTiles],
            new ResourceStockpile(food: 50, materials: 50, energy: 20, credits: 200),
            DefaultProgressionCatalog.CreateGraph(),
            WorldSeed.Default);

        using (Assert.EnterMultipleScope())
        {
            // Found PioneerCamp on start -> RoadBuilder cannot build road on PioneerCamp tile.
            Assert.That(session.TrySettle(), Is.True);
            PlanetaryUnitState? builder = session.RecruitUnit(UnitKind.RoadBuilder, start);
            Assert.That(builder, Is.Not.Null);
            Assert.That(session.TryExecuteUnitAction(builder!.Id, UnitActionKind.BuildRoad), Is.False);
            Assert.That(session.RoadTiles, Does.Not.Contain(start));

            // Move RoadBuilder to unoccupied roadCoord -> BuildRoad succeeds.
            Assert.That(session.TryMoveUnit(builder.Id, roadCoord), Is.True);
            Assert.That(session.TryExecuteUnitAction(builder.Id, UnitActionKind.BuildRoad), Is.True);
            Assert.That(session.RoadTiles, Contains.Item(roadCoord));

            // Specialized site cannot be founded on a road tile, and RoadBuilder cannot build a road on a specialized site.
            Assert.That(session.CanEstablishSpecializedSite(roadCoord, SpecializedSiteKind.Outpost, checkCost: false), Is.False);
            Assert.That(session.TryEstablishSpecializedSite(roadCoord, SpecializedSiteKind.Outpost), Is.False);
            Assert.That(session.TryEstablishSpecializedSite(siteCoord, SpecializedSiteKind.Outpost), Is.True);
            Assert.That(session.TryMoveUnit(builder.Id, siteCoord), Is.True);
            Assert.That(session.TryExecuteUnitAction(builder.Id, UnitActionKind.BuildRoad), Is.False);

            // Second Settler / TrySettle on road tile is rejected cleanly.
            var extraSettler = session.RecruitUnit(UnitKind.Settler, start);
            Assert.That(extraSettler, Is.Not.Null);
            Assert.That(session.TryMoveUnit(extraSettler!.Id, roadCoord), Is.True);
            Assert.That(session.TryExecuteUnitAction(extraSettler.Id, UnitActionKind.FoundSettlement), Is.False);

            // RestoreState filters out any legacy road tile overlapping a settlement or specialized site.
            var legacySites = new[] { session.Sites.AllSites[0] };
            session.RestoreState(
                turnNumber: 2,
                stockpileBalances: session.Stockpile.ToYield(),
                terrainOverrides: null,
                settlements: [(start, SettlementStage.PioneerCamp)],
                sites: legacySites,
                units: session.Units,
                unlockedProgressionNodeIds: Array.Empty<string>(),
                improvements: Array.Empty<(HexCoord, TileImprovementKind)>(),
                roadTiles: [start, siteCoord, roadCoord],
                weatherCells: Array.Empty<WeatherCell>());

            Assert.That(session.RoadTiles, Does.Not.Contain(start));
            Assert.That(session.RoadTiles, Does.Not.Contain(siteCoord));
            Assert.That(session.RoadTiles, Contains.Item(roadCoord));

            // Rival camp founding respects blockedRoadTiles and player RoadBuilder respects rival camps.
            var rival = new Civitas.Core.AI.RivalNationState("rival-alpha", "Valkyria", "#EF4444", Civitas.Core.AI.AiStrategyProfile.Expansionist, dimensions, roadCoord);
            Assert.That(rival.TryFoundCamp(dimensions, session.RoadTiles), Is.False);
            HexCoord rivalCampCoord = HexCoord.FromOffset(8, 6);
            var rivalBuilder = new PlanetaryUnitState(99, UnitKind.RoadBuilder, rivalCampCoord);
            var rivalCtx = new PlanetaryUnitActionContext(
                dimensions,
                terrain,
                session.Fog,
                session.BorderGrid,
                [rivalBuilder],
                new HashSet<HexCoord>(),
                new Dictionary<int, SettlementStage>(),
                isRivalSettlementTile: coord => coord == rivalCampCoord);
            Assert.That(PlanetaryUnitActionResolver.Execute(rivalBuilder, UnitActionKind.BuildRoad, null, rivalCtx).Succeeded, Is.False);
        }
    }
}
