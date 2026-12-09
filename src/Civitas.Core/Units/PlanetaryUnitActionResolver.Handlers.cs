using System.Globalization;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Units;

public static partial class PlanetaryUnitActionResolver
{
    private static UnitActionResult ExecuteBuildRoad(
        PlanetaryUnitState unit,
        HexCoord canonicalTarget,
        int targetIndex,
        int cost,
        PlanetaryUnitActionContext context)
    {
        if (canonicalTarget != unit.Position)
        {
            return UnitActionResult.Failure(UnitActionKind.BuildRoad, unit.Id, canonicalTarget, "Road Builder must stand on the target tile.");
        }

        if (!context.TerrainArray[targetIndex].IsPassableByLandUnit())
        {
            return UnitActionResult.Failure(UnitActionKind.BuildRoad, unit.Id, canonicalTarget, "Cannot build road on impassable terrain.");
        }

        if ((context.Settlements.TryGetValue(targetIndex, out SettlementStage existingStage) && existingStage != SettlementStage.None) ||
            context.HasSpecializedSite?.Invoke(canonicalTarget) == true ||
            context.IsRivalSettlementTile?.Invoke(canonicalTarget) == true)
        {
            return UnitActionResult.Failure(UnitActionKind.BuildRoad, unit.Id, canonicalTarget, "Cannot build a road on a tile occupied by a settlement or specialized site.");
        }

        if (context.RoadTiles.Contains(canonicalTarget))
        {
            return UnitActionResult.Failure(UnitActionKind.BuildRoad, unit.Id, canonicalTarget, "A planetary road already exists on this tile.");
        }

        _ = unit.TryConsumeActionPoint(cost);
        _ = context.RoadTiles.Add(canonicalTarget);
        return new UnitActionResult(
            succeeded: true,
            actionKind: UnitActionKind.BuildRoad,
            unitId: unit.Id,
            targetCoord: canonicalTarget,
            actionPointsSpent: cost,
            summary: string.Create(CultureInfo.InvariantCulture, $"Constructed planetary road at {FormatCoord(canonicalTarget)}."),
            roadBuilt: true);
    }

    private static UnitActionResult ExecuteAttack(
        PlanetaryUnitState unit,
        HexCoord? explicitTarget,
        HexCoord canonicalTarget,
        int targetIndex,
        int cost,
        PlanetaryUnitActionContext context)
    {
        if (!explicitTarget.HasValue)
        {
            return UnitActionResult.Failure(UnitActionKind.Attack, unit.Id, unit.Position, "Attack requires an adjacent target coordinate.");
        }

        if (!PlanetTurnSession.AreAdjacent(context.Dimensions, unit.Position, canonicalTarget))
        {
            return UnitActionResult.Failure(UnitActionKind.Attack, unit.Id, canonicalTarget, "Attack target must be adjacent.");
        }

        PlanetaryUnitState? defender = FindStrongestHostileUnitAt(unit.OwnerCivId, canonicalTarget, context.Units);
        int attackerIndex = context.Dimensions.ResolveAxialIndex(unit.Position, out _);
        int attackerTerrainBonus = context.TerrainArray[attackerIndex] == TerrainKind.Hills ? 2 : 0;
        int attackerBorderBonus = unit.BorderDefenseBonus > 0 ? 1 : 0;
        int attackerStrength = unit.Spec.CombatStrength + attackerTerrainBonus + attackerBorderBonus;

        if (defender is not null)
        {
            TerrainKind defenderTerrain = context.TerrainArray[targetIndex];
            int defenderTerrainBonus = defenderTerrain switch
            {
                TerrainKind.Hills => 3,
                TerrainKind.Forest or TerrainKind.Jungle => 2,
                TerrainKind.Marsh or TerrainKind.DesertDunes => 1,
                _ => 0,
            };
            int defenderFortifyBonus = defender.IsFortified ? FortifyDefenseBonus : 0;
            int defenderStrength = defender.Spec.CombatStrength + defenderTerrainBonus + defenderFortifyBonus + defender.BorderDefenseBonus;

            int advantage = attackerStrength - defenderStrength;
            int damageDealt = Math.Clamp(30 + (advantage * 5), 10, 100);
            int counterDamage = defender.Spec.CombatStrength == 0
                ? 0
                : Math.Clamp(20 - (advantage * 3), 5, 60);

            _ = unit.TryConsumeActionPoint(cost);
            unit.SetFortified(false);
            unit.SetStealthed(false);

            defender.ApplyDamage(damageDealt);
            bool targetDefeated = !defender.IsAlive;
            if (targetDefeated)
            {
                _ = context.Units.Remove(defender);
            }

            unit.ApplyDamage(counterDamage);
            if (!unit.IsAlive)
            {
                _ = context.Units.Remove(unit);
            }

            return new UnitActionResult(
                succeeded: true,
                actionKind: UnitActionKind.Attack,
                unitId: unit.Id,
                targetCoord: canonicalTarget,
                actionPointsSpent: cost,
                summary: targetDefeated
                    ? string.Create(CultureInfo.InvariantCulture, $"Defeated {defender.Spec.DisplayName} at {FormatCoord(canonicalTarget)} ({damageDealt} dmg, {counterDamage} counter).")
                    : string.Create(CultureInfo.InvariantCulture, $"Struck {defender.Spec.DisplayName} for {damageDealt} dmg ({counterDamage} counter)."),
                damageDealt: damageDealt,
                counterDamageTaken: counterDamage,
                targetDefeated: targetDefeated);
        }

        if (context.TryAttackHostileOutpost?.Invoke(canonicalTarget, attackerStrength) is { } outpostOutcome)
        {
            _ = unit.TryConsumeActionPoint(cost);
            unit.SetFortified(false);
            unit.SetStealthed(false);
            if (outpostOutcome.CounterDamageTaken > 0)
            {
                unit.ApplyDamage(outpostOutcome.CounterDamageTaken);
                if (!unit.IsAlive)
                {
                    _ = context.Units.Remove(unit);
                }
            }

            return new UnitActionResult(
                succeeded: true,
                actionKind: UnitActionKind.Attack,
                unitId: unit.Id,
                targetCoord: canonicalTarget,
                actionPointsSpent: cost,
                summary: outpostOutcome.Defeated
                    ? string.Create(CultureInfo.InvariantCulture, $"Cleared hostile outpost at {FormatCoord(canonicalTarget)}.")
                    : string.Create(CultureInfo.InvariantCulture, $"Raided hostile outpost at {FormatCoord(canonicalTarget)} ({outpostOutcome.DamageDealt} dmg)."),
                damageDealt: outpostOutcome.DamageDealt,
                counterDamageTaken: outpostOutcome.CounterDamageTaken,
                targetDefeated: outpostOutcome.Defeated);
        }

        return UnitActionResult.Failure(UnitActionKind.Attack, unit.Id, canonicalTarget, "No hostile unit or outpost at target coordinate.");
    }

    private static UnitActionResult ExecuteFortify(
        PlanetaryUnitState unit,
        HexCoord canonicalTarget,
        int cost)
    {
        if (canonicalTarget != unit.Position)
        {
            return UnitActionResult.Failure(UnitActionKind.Fortify, unit.Id, canonicalTarget, "Unit can only fortify on its current tile.");
        }

        if (unit.IsFortified)
        {
            return UnitActionResult.Failure(UnitActionKind.Fortify, unit.Id, canonicalTarget, "Unit is already fortified.");
        }

        _ = unit.TryConsumeActionPoint(cost);
        unit.SetFortified(true);
        return new UnitActionResult(
            succeeded: true,
            actionKind: UnitActionKind.Fortify,
            unitId: unit.Id,
            targetCoord: canonicalTarget,
            actionPointsSpent: cost,
            summary: string.Create(CultureInfo.InvariantCulture, $"{unit.Spec.DisplayName} fortified at {FormatCoord(canonicalTarget)} (+{FortifyDefenseBonus} DEF)."));
    }

    private static UnitActionResult ExecuteReconEspionage(
        PlanetaryUnitState unit,
        HexCoord canonicalTarget,
        int cost,
        PlanetaryUnitActionContext context)
    {
        int distanceToTarget = GetWrappedDistance(context.Dimensions, unit.Position, canonicalTarget);
        if (distanceToTarget > unit.VisionRadius)
        {
            return UnitActionResult.Failure(
                UnitActionKind.ReconEspionage,
                unit.Id,
                canonicalTarget,
                string.Create(CultureInfo.InvariantCulture, $"Recon target must be within {unit.VisionRadius} hexes."));
        }

        _ = unit.TryConsumeActionPoint(cost);

        int extendedRadius = unit.VisionRadius + 2;
        int visibleBefore = context.Fog.CountStates(VisibilityState.Visible);
        context.Fog.RevealRadius(canonicalTarget, extendedRadius);
        int visibleAfter = context.Fog.CountStates(VisibilityState.Visible);
        int newlyVisible = Math.Max(0, visibleAfter - visibleBefore);

        bool detectedBySecretPolice = false;
        foreach (PlanetaryUnitState other in context.Units)
        {
            if (!other.IsAlive || string.Equals(other.OwnerCivId, unit.OwnerCivId, StringComparison.Ordinal))
            {
                continue;
            }

            if (other.Kind != UnitKind.SecretPolice && other.Spec.DetectionLevel < unit.Spec.StealthLevel)
            {
                continue;
            }

            int detectRadius = Math.Max(other.VisionRadius, other.Spec.DetectionLevel);
            if (GetWrappedDistance(context.Dimensions, unit.Position, other.Position) <= detectRadius)
            {
                detectedBySecretPolice = true;
                break;
            }
        }

        unit.SetStealthed(!detectedBySecretPolice);

        return new UnitActionResult(
            succeeded: true,
            actionKind: UnitActionKind.ReconEspionage,
            unitId: unit.Id,
            targetCoord: canonicalTarget,
            actionPointsSpent: cost,
            summary: detectedBySecretPolice
                ? string.Create(CultureInfo.InvariantCulture, $"Espionage recon revealed radius {extendedRadius} (+{newlyVisible} visible), but agent was detected by Secret Police!")
                : string.Create(CultureInfo.InvariantCulture, $"Stealth recon revealed radius {extendedRadius} (+{newlyVisible} visible) while remaining hidden."),
            revealedTileCount: newlyVisible);
    }

    private static UnitActionResult ExecuteCounterIntelligence(
        PlanetaryUnitState unit,
        HexCoord canonicalTarget,
        int cost,
        PlanetaryUnitActionContext context)
    {
        if (canonicalTarget != unit.Position)
        {
            return UnitActionResult.Failure(
                UnitActionKind.CounterIntelligence,
                unit.Id,
                canonicalTarget,
                "Counter-intelligence sweep originates from the Secret Police tile.");
        }

        _ = unit.TryConsumeActionPoint(cost);

        int detectionRadius = Math.Max(unit.VisionRadius, unit.Spec.DetectionLevel);
        int exposedCount = 0;

        foreach (PlanetaryUnitState other in context.Units)
        {
            if (!other.IsAlive ||
                !other.IsStealthed ||
                string.Equals(other.OwnerCivId, unit.OwnerCivId, StringComparison.Ordinal))
            {
                continue;
            }

            if (unit.Spec.DetectionLevel < other.Spec.StealthLevel)
            {
                continue;
            }

            if (GetWrappedDistance(context.Dimensions, unit.Position, other.Position) <= detectionRadius)
            {
                other.SetStealthed(false);
                context.Fog.RevealRadius(other.Position, 0);
                exposedCount++;
            }
        }

        return new UnitActionResult(
            succeeded: true,
            actionKind: UnitActionKind.CounterIntelligence,
            unitId: unit.Id,
            targetCoord: canonicalTarget,
            actionPointsSpent: cost,
            summary: exposedCount > 0
                ? string.Create(CultureInfo.InvariantCulture, $"Counter-intelligence exposed {exposedCount} stealthed hostile agent(s) within radius {detectionRadius}.")
                : string.Create(CultureInfo.InvariantCulture, $"Counter-intelligence sweep within radius {detectionRadius} found no hostile agents."),
            exposedUnitCount: exposedCount);
    }

    private static UnitActionResult ExecutePatrolBorder(
        PlanetaryUnitState unit,
        HexCoord canonicalTarget,
        int targetIndex,
        int cost,
        PlanetaryUnitActionContext context)
    {
        if (canonicalTarget != unit.Position)
        {
            return UnitActionResult.Failure(UnitActionKind.PatrolBorder, unit.Id, canonicalTarget, "Border Guard must stand on the patrolled tile.");
        }

        if (!context.TerrainArray[targetIndex].IsPassableByLandUnit())
        {
            return UnitActionResult.Failure(UnitActionKind.PatrolBorder, unit.Id, canonicalTarget, "Cannot establish border patrol on impassable terrain.");
        }

        if (context.IsRivalBorderTile?.Invoke(canonicalTarget) == true)
        {
            return UnitActionResult.Failure(UnitActionKind.PatrolBorder, unit.Id, canonicalTarget, "Cannot overwrite a rival nation's border tile.");
        }

        TileBorderState current = context.BorderGrid.GetTile(canonicalTarget);
        TileBorderState updated = current.Kind switch
        {
            BorderTileKind.None => TileBorderState.ForStructure(BorderTileKind.Fence),
            BorderTileKind.Fence => TileBorderState.ForStructure(BorderTileKind.Wall),
            BorderTileKind.Wall => TileBorderState.ForStructure(BorderTileKind.FortifiedLine),
            _ => current,
        };

        _ = unit.TryConsumeActionPoint(cost);
        context.BorderGrid.SetTile(canonicalTarget, updated);
        unit.SetBorderDefenseBonus(BorderPatrolDefenseBonus);

        return new UnitActionResult(
            succeeded: true,
            actionKind: UnitActionKind.PatrolBorder,
            unitId: unit.Id,
            targetCoord: canonicalTarget,
            actionPointsSpent: cost,
            summary: string.Create(CultureInfo.InvariantCulture, $"Patrolled border ({updated.Kind}) at {FormatCoord(canonicalTarget)} (+{BorderPatrolDefenseBonus} DEF)."),
            borderPatrolled: true);
    }

    private static UnitActionResult ExecuteFoundSettlement(
        PlanetaryUnitState unit,
        HexCoord canonicalTarget,
        int targetIndex,
        int cost,
        PlanetaryUnitActionContext context)
    {
        if (canonicalTarget != unit.Position)
        {
            return UnitActionResult.Failure(UnitActionKind.FoundSettlement, unit.Id, canonicalTarget, "Settler must stand on the settlement tile.");
        }

        if (!context.TerrainArray[targetIndex].IsPassableByLandUnit())
        {
            return UnitActionResult.Failure(UnitActionKind.FoundSettlement, unit.Id, canonicalTarget, "Cannot found a settlement on impassable terrain.");
        }

        if (context.Settlements.TryGetValue(targetIndex, out SettlementStage existing) && existing != SettlementStage.None)
        {
            return UnitActionResult.Failure(UnitActionKind.FoundSettlement, unit.Id, canonicalTarget, "A settlement already exists on this tile.");
        }

        if (context.HasSpecializedSite?.Invoke(canonicalTarget) == true ||
            context.IsRivalSettlementTile?.Invoke(canonicalTarget) == true)
        {
            return UnitActionResult.Failure(UnitActionKind.FoundSettlement, unit.Id, canonicalTarget, "A settlement or specialized strategic site already occupies this tile.");
        }

        if (context.RoadTiles.Contains(canonicalTarget))
        {
            return UnitActionResult.Failure(UnitActionKind.FoundSettlement, unit.Id, canonicalTarget, "Cannot found a settlement on a road tile.");
        }

        _ = unit.TryConsumeActionPoint(cost);
        context.Settlements[targetIndex] = SettlementStage.PioneerCamp;
        if (context.TileImprovements is not null)
        {
            context.TileImprovements[targetIndex] = TileImprovementKind.None;
        }

        unit.ConsumeForSettlement();
        _ = context.Units.Remove(unit);
        context.Fog.RevealRadius(canonicalTarget, PlanetTurnSession.PioneerCampVisionRadius);

        return new UnitActionResult(
            succeeded: true,
            actionKind: UnitActionKind.FoundSettlement,
            unitId: unit.Id,
            targetCoord: canonicalTarget,
            actionPointsSpent: cost,
            summary: string.Create(CultureInfo.InvariantCulture, $"Founded Pioneer Camp at {FormatCoord(canonicalTarget)}."),
            settlementFounded: true);
    }

    private static UnitActionResult ExecuteTerraform(
        PlanetaryUnitState unit,
        HexCoord canonicalTarget,
        int targetIndex,
        int cost,
        PlanetaryUnitActionContext context)
    {
        if (canonicalTarget != unit.Position)
        {
            return UnitActionResult.Failure(UnitActionKind.Terraform, unit.Id, canonicalTarget, "Road Builder must stand on the target tile to terraform.");
        }

        if (context.IsRivalBorderTile?.Invoke(canonicalTarget) == true)
        {
            return UnitActionResult.Failure(UnitActionKind.Terraform, unit.Id, canonicalTarget, "Cannot terraform a rival nation's border tile.");
        }

        TerrainKind sourceTerrain = context.TerrainArray[targetIndex];
        if (!TerrainTransformationCatalog.TryGetRule(sourceTerrain, out TerrainTransformationRule? rule))
        {
            return UnitActionResult.Failure(
                UnitActionKind.Terraform,
                unit.Id,
                canonicalTarget,
                string.Create(CultureInfo.InvariantCulture, $"{sourceTerrain.GetDisplayName()} cannot be terraformed."));
        }

        TileResourceDeposit? deposit = context.ResourceDeposits?[targetIndex];
        TileImprovementKind existingImprovement = context.TileImprovements is not null
            ? context.TileImprovements[targetIndex]
            : TileImprovementKind.None;
        if (existingImprovement != TileImprovementKind.None &&
            !TileImprovementCatalog.CanBuild(existingImprovement, rule.TargetTerrain, deposit))
        {
            return UnitActionResult.Failure(
                UnitActionKind.Terraform,
                unit.Id,
                canonicalTarget,
                string.Create(CultureInfo.InvariantCulture, $"Cannot terraform {sourceTerrain.GetDisplayName()} while {existingImprovement.GetDisplayName()} is present."));
        }

        if (context.Stockpile is not null && !context.Stockpile.TrySpend(rule.BuildCost))
        {
            return UnitActionResult.Failure(
                UnitActionKind.Terraform,
                unit.Id,
                canonicalTarget,
                string.Create(CultureInfo.InvariantCulture, $"Insufficient resources for {rule.ActionLabel}."));
        }

        _ = unit.TryConsumeActionPoint(cost);
        context.TerrainArray[targetIndex] = rule.TargetTerrain;

        return new UnitActionResult(
            succeeded: true,
            actionKind: UnitActionKind.Terraform,
            unitId: unit.Id,
            targetCoord: canonicalTarget,
            actionPointsSpent: cost,
            summary: string.Create(CultureInfo.InvariantCulture, $"{rule.ActionLabel}: {sourceTerrain.GetDisplayName()} -> {rule.TargetTerrain.GetDisplayName()} at {FormatCoord(canonicalTarget)}."),
            terrainTransformed: true,
            resultingTerrain: rule.TargetTerrain);
    }

    private static UnitActionResult ExecuteBuildImprovement(
        PlanetaryUnitState unit,
        HexCoord canonicalTarget,
        int targetIndex,
        int cost,
        PlanetaryUnitActionContext context)
    {
        if ((context.Settlements.TryGetValue(targetIndex, out SettlementStage existingStage) && existingStage != SettlementStage.None) ||
            context.HasSpecializedSite?.Invoke(canonicalTarget) == true)
        {
            return UnitActionResult.Failure(UnitActionKind.BuildImprovement, unit.Id, canonicalTarget, "Cannot build an improvement on an occupied settlement or site tile.");
        }

        if (context.IsRivalBorderTile?.Invoke(canonicalTarget) == true)
        {
            return UnitActionResult.Failure(UnitActionKind.BuildImprovement, unit.Id, canonicalTarget, "Cannot build an improvement on a rival nation's border tile.");
        }

        if (context.TileImprovements is not null && context.TileImprovements[targetIndex] != TileImprovementKind.None)
        {
            return UnitActionResult.Failure(UnitActionKind.BuildImprovement, unit.Id, canonicalTarget, "A tile improvement already exists on this tile.");
        }

        TerrainKind terrain = context.TerrainArray[targetIndex];
        TileResourceDeposit? deposit = context.ResourceDeposits?[targetIndex];
        TileImprovementKind improvementKind = TileImprovementCatalog.ResolveBestImprovement(terrain, deposit);
        if (improvementKind == TileImprovementKind.None)
        {
            return UnitActionResult.Failure(UnitActionKind.BuildImprovement, unit.Id, canonicalTarget, "No tile improvement is available for this tile.");
        }

        TileImprovementSpec spec = TileImprovementCatalog.GetSpec(improvementKind);
        if (terrain.IsWaterTerrain() && spec.AllowsWaterDeposit)
        {
            if (GetWrappedDistance(context.Dimensions, unit.Position, canonicalTarget) > unit.VisionRadius)
            {
                return UnitActionResult.Failure(UnitActionKind.BuildImprovement, unit.Id, canonicalTarget, "Road Builder must be within vision range to deploy marine improvements.");
            }
        }
        else if (canonicalTarget != unit.Position)
        {
            return UnitActionResult.Failure(UnitActionKind.BuildImprovement, unit.Id, canonicalTarget, "Road Builder must stand on the target tile.");
        }

        if (context.Stockpile is not null && !context.Stockpile.TrySpend(spec.BuildCost))
        {
            return UnitActionResult.Failure(
                UnitActionKind.BuildImprovement,
                unit.Id,
                canonicalTarget,
                string.Create(CultureInfo.InvariantCulture, $"Insufficient resources to build {spec.DisplayName}."));
        }

        _ = unit.TryConsumeActionPoint(cost);
        if (context.TileImprovements is not null)
        {
            context.TileImprovements[targetIndex] = improvementKind;
        }

        return new UnitActionResult(
            succeeded: true,
            actionKind: UnitActionKind.BuildImprovement,
            unitId: unit.Id,
            targetCoord: canonicalTarget,
            actionPointsSpent: cost,
            summary: string.Create(CultureInfo.InvariantCulture, $"Built {spec.DisplayName} at {FormatCoord(canonicalTarget)}."),
            improvementBuilt: true,
            builtImprovementKind: improvementKind);
    }

    private static PlanetaryUnitState? FindStrongestHostileUnitAt(
        string attackerCivId,
        HexCoord coord,
        IList<PlanetaryUnitState> units)
    {
        PlanetaryUnitState? best = null;
        foreach (PlanetaryUnitState candidate in units)
        {
            if (!candidate.IsAlive ||
                candidate.Position != coord ||
                string.Equals(candidate.OwnerCivId, attackerCivId, StringComparison.Ordinal))
            {
                continue;
            }

            if (best is null || candidate.Spec.CombatStrength > best.Spec.CombatStrength)
            {
                best = candidate;
            }
        }

        return best;
    }
}
