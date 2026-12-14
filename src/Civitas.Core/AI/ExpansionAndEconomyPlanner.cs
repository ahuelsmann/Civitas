using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.AI;

/// <summary>
/// Modular planner #2: evaluates camp founding, city upgrades, deposit-directed movement,
/// and spaceport-gated orbital/colony launches strictly from Fog-revealed knowledge.
/// </summary>
public static class ExpansionAndEconomyPlanner
{
    /// <summary>Food cost required to upgrade a Pioneer Camp to an Ancient City.</summary>
    public const int CityUpgradeFoodCost = 10;

    /// <summary>Materials cost required to upgrade a Pioneer Camp to an Ancient City.</summary>
    public const int CityUpgradeMaterialsCost = 8;

    /// <summary>Energy cost required to launch a spaceport mission.</summary>
    public const int SpaceMissionEnergyCost = 6;

    /// <summary>Materials cost required to launch a spaceport mission.</summary>
    public const int SpaceMissionMaterialsCost = 6;

    /// <summary>
    /// Evaluates expansion and economy candidates on <see cref="MapScale.Planet"/>.
    /// </summary>
    public static IReadOnlyList<AiTurnDecision> PlanPlanet(FogFilteredPlanetView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        RivalNationState rival = view.Rival;
        AiUtilityWeights weights = rival.Strategy.GetUtilityWeights();
        var candidates = new List<AiTurnDecision>();

        EvaluateCityUpgrades(view, rival, weights, candidates);
        EvaluateSettlingAndMovement(view, rival, weights, candidates);
        EvaluatePlanetSpaceLaunch(rival, weights, candidates);

        return candidates;
    }

    /// <summary>
    /// Evaluates space colonization and asteroid/lunar resource missions on <see cref="MapScale.StarSystem"/>
    /// or <see cref="MapScale.Galaxy"/> when <see cref="RivalNationState.HasSpaceport"/> is true.
    /// </summary>
    public static IReadOnlyList<AiTurnDecision> PlanSpace(FogFilteredSpaceView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        RivalNationState rival = view.Rival;
        if (!rival.HasSpaceport)
        {
            return [];
        }

        if (rival.ResourceStockpile.Get(ResourceKind.Energy) < SpaceMissionEnergyCost ||
            rival.ResourceStockpile.Get(ResourceKind.Materials) < SpaceMissionMaterialsCost)
        {
            return [];
        }

        AiUtilityWeights weights = rival.Strategy.GetUtilityWeights();
        var candidates = new List<AiTurnDecision>();

        foreach (HexCoord coord in view.EnumerateRevealedCoords())
        {
            if (rival.SpaceOutpostPositions.Contains(coord))
            {
                continue;
            }

            if (!view.TryGetRevealedObject(coord, out SpaceObjectKind spaceObj))
            {
                continue;
            }

            bool hasDeposit = view.TryGetRevealedDeposit(coord, out TileResourceDeposit deposit);
            bool isColonizableTarget = spaceObj is SpaceObjectKind.Planet or SpaceObjectKind.Moon or SpaceObjectKind.AsteroidBelt or SpaceObjectKind.StarSystem;
            if (!hasDeposit && !isColonizableTarget)
            {
                continue;
            }

            int depositScore = hasDeposit ? deposit.YieldPerTurn * weights.EconomyWeight : 0;
            int colonyBonus = spaceObj is SpaceObjectKind.Planet or SpaceObjectKind.StarSystem ? weights.ExpandWeight * 3 : 0;
            int utility = checked((weights.SpaceWeight * 4) + depositScore + colonyBonus);

            candidates.Add(new AiTurnDecision(
                utilityScore: utility,
                actionKind: AiActionKind.LaunchSpaceMission,
                scale: view.Scale,
                targetCoord: coord,
                reason: $"Launch {view.Scale} colony/mining mission toward {spaceObj}."));
        }

        return candidates;
    }

    private static void EvaluateCityUpgrades(
        FogFilteredPlanetView view,
        RivalNationState rival,
        AiUtilityWeights weights,
        List<AiTurnDecision> candidates)
    {
        if (rival.CampPositions.Count == 0)
        {
            return;
        }

        if (rival.ResourceStockpile.Get(ResourceKind.Food) < CityUpgradeFoodCost ||
            rival.ResourceStockpile.Get(ResourceKind.Materials) < CityUpgradeMaterialsCost)
        {
            return;
        }

        foreach (HexCoord campCoord in rival.CampPositions)
        {
            long localYield = ComputeRevealedNeighborhoodYield(view, campCoord, rival.HasSpaceport);
            long rawUtility = (weights.EconomyWeight * 5L) + (weights.ExpandWeight * 3L) + (localYield * 2L);
            int utility = (int)Math.Clamp(rawUtility, int.MinValue, int.MaxValue);
            candidates.Add(new AiTurnDecision(
                utilityScore: utility,
                actionKind: AiActionKind.UpgradeToCity,
                scale: MapScale.Planet,
                targetCoord: campCoord,
                reason: $"Upgrade Pioneer Camp to Ancient City (revealed local yield {localYield})."));
        }
    }

    private static void EvaluateSettlingAndMovement(
        FogFilteredPlanetView view,
        RivalNationState rival,
        AiUtilityWeights weights,
        List<AiTurnDecision> candidates)
    {
        if (!rival.Settler.IsAlive)
        {
            return;
        }

        HexCoord settlerPos = rival.Settler.Position;
        if (view.IsRevealedPassableTile(settlerPos, allowOwnSettlement: false))
        {
            long localYield = ComputeRevealedNeighborhoodYield(view, settlerPos, rival.HasSpaceport);
            bool hasOwnNeighborSettlement = HasSettlementWithinDistance(view, rival, settlerPos, maxDist: 1);
            int spacingModifier = hasOwnNeighborSettlement ? -35 : 22;
            long depositBonus = GetRevealedDepositYield(view, settlerPos, rival.HasSpaceport) * 6L;

            long rawSettleUtility = (weights.ExpandWeight * 4L) + (localYield * 3L) + depositBonus + spacingModifier;
            int settleUtility = (int)Math.Clamp(rawSettleUtility, int.MinValue, int.MaxValue);
            if (settleUtility > 0)
            {
                candidates.Add(new AiTurnDecision(
                    utilityScore: settleUtility,
                    actionKind: AiActionKind.FoundCamp,
                    scale: MapScale.Planet,
                    targetCoord: settlerPos,
                    reason: $"Found Pioneer Camp on revealed site (local yield {localYield})."));
            }
        }

        if (rival.Settler.MovementPoints <= 0)
        {
            return;
        }

        foreach (HexCoord coord in view.EnumerateRevealedCoords())
        {
            if (coord == settlerPos || !view.IsRevealedPassableTile(coord, allowOwnSettlement: false))
            {
                continue;
            }

            int bestDepositYield = GetBestWorkedDepositYield(view, coord, rival.HasSpaceport);
            if (bestDepositYield <= 0)
            {
                continue;
            }

            HexPathResult path = view.FindRevealedLandPath(settlerPos, coord, rival.Settler.MovementPoints);
            if (!path.IsReachable || path.Steps.Count == 0)
            {
                continue;
            }

            int utility = checked((bestDepositYield * weights.EconomyWeight) + (weights.ExpandWeight * 2) + Math.Max(0, 10 - path.TotalCost));
            candidates.Add(new AiTurnDecision(
                utilityScore: utility,
                actionKind: AiActionKind.MoveToDeposit,
                scale: MapScale.Planet,
                targetCoord: coord,
                reason: $"Move Settler toward revealed strategic deposit (yield +{bestDepositYield}, {path.TotalCost} MP)."));
        }
    }

    private static void EvaluatePlanetSpaceLaunch(
        RivalNationState rival,
        AiUtilityWeights weights,
        List<AiTurnDecision> candidates)
    {
        if (!rival.HasSpaceport ||
            rival.CityPositions.Count == 0 ||
            rival.SpaceMissionsLaunched >= rival.CityPositions.Count + 1)
        {
            return;
        }

        if (rival.ResourceStockpile.Get(ResourceKind.Energy) < SpaceMissionEnergyCost ||
            rival.ResourceStockpile.Get(ResourceKind.Materials) < SpaceMissionMaterialsCost)
        {
            return;
        }

        int utility = checked((weights.SpaceWeight * 5) + (weights.EconomyWeight * 2));
        candidates.Add(new AiTurnDecision(
            utilityScore: utility,
            actionKind: AiActionKind.LaunchSpaceMission,
            scale: MapScale.Planet,
            targetCoord: rival.CityPositions[0],
            reason: "Prepare Spaceport orbital probe and colonization payload."));
    }

    private static long ComputeRevealedNeighborhoodYield(FogFilteredPlanetView view, HexCoord center, bool hasSpaceport)
    {
        long score = GetSingleRevealedTileScore(view, center, hasSpaceport);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (view.Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor))
            {
                score += GetSingleRevealedTileScore(view, neighbor, hasSpaceport);
            }
        }

        return score;
    }

    private static long GetSingleRevealedTileScore(FogFilteredPlanetView view, HexCoord coord, bool hasSpaceport)
    {
        if (!view.TryGetRevealedTerrain(coord, out TerrainKind terrain))
        {
            return 0L;
        }

        ResourceYield baseYield = PlanetTurnSession.GetTerrainBaseYield(terrain, view.ContentCatalog);
        long total = (long)baseYield.Food + baseYield.Materials + baseYield.Energy + baseYield.Credits;
        return total + GetRevealedDepositYield(view, coord, hasSpaceport);
    }

    private static int GetBestWorkedDepositYield(FogFilteredPlanetView view, HexCoord coord, bool hasSpaceport)
    {
        int best = GetRevealedDepositYield(view, coord, hasSpaceport);

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (view.Dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor))
            {
                best = Math.Max(best, GetRevealedDepositYield(view, neighbor, hasSpaceport));
            }
        }

        return best;
    }

    private static int GetRevealedDepositYield(FogFilteredPlanetView view, HexCoord coord, bool hasSpaceport)
    {
        if (!view.TryGetRevealedDeposit(coord, out TileResourceDeposit deposit))
        {
            return 0;
        }

        bool needsSpaceport = deposit.RequiresSpaceport || deposit.Kind.IsSpace();
        return !needsSpaceport || hasSpaceport ? deposit.YieldPerTurn : 0;
    }

    private static bool HasSettlementWithinDistance(FogFilteredPlanetView view, RivalNationState rival, HexCoord coord, int maxDist)
    {
        foreach (HexCoord camp in rival.CampPositions)
        {
            if (view.GetWrappedDistance(coord, camp) <= maxDist)
            {
                return true;
            }
        }

        foreach (HexCoord city in rival.CityPositions)
        {
            if (view.GetWrappedDistance(coord, city) <= maxDist)
            {
                return true;
            }
        }

        return false;
    }
}
