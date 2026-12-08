using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.AI;

/// <summary>
/// Modular planner #3: plans contiguous tile-owned border barriers (<see cref="BorderTileKind"/>)
/// and checkpoint transit regimes (<see cref="BorderCrossingRegime"/>) aligned with strategy and stance.
/// </summary>
public static class BorderAndDefensePlanner
{
    /// <summary>Materials cost required to construct a frontier border tile or crossing.</summary>
    public const int BorderBuildMaterialsCost = 4;

    /// <summary>Maximum number of border tiles an AI nation builds per settlement to prevent map clutter.</summary>
    public const int MaxBordersPerSettlement = 5;

    /// <summary>
    /// Evaluates border construction and crossing regime adjustments on <see cref="MapScale.Planet"/>.
    /// </summary>
    public static IReadOnlyList<AiTurnDecision> PlanPlanet(FogFilteredPlanetView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        RivalNationState rival = view.Rival;
        if (rival.TotalSettlements == 0)
        {
            return [];
        }

        AiUtilityWeights weights = rival.Strategy.GetUtilityWeights();
        DiplomaticStance relevantStance = ResolveMostUrgentStance(rival, view.ObservedPolities);
        BorderCrossingRegime desiredRegime = rival.Strategy.GetPreferredCrossingRegime(relevantStance);
        var candidates = new List<AiTurnDecision>();

        EvaluateCrossingPolicy(view, rival, weights, relevantStance, desiredRegime, candidates);
        EvaluateBorderLineExpansion(view, rival, weights, desiredRegime, candidates);

        return candidates;
    }

    /// <summary>
    /// Evaluates space surveillance/checkpoint placement on <see cref="MapScale.StarSystem"/>
    /// or <see cref="MapScale.Galaxy"/>.
    /// </summary>
    public static IReadOnlyList<AiTurnDecision> PlanSpace(FogFilteredSpaceView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        RivalNationState rival = view.Rival;
        if (!rival.HasSpaceport ||
            rival.ResourceStockpile.Get(ResourceKind.Materials) < BorderBuildMaterialsCost)
        {
            return [];
        }

        AiUtilityWeights weights = rival.Strategy.GetUtilityWeights();
        DiplomaticStance relevantStance = ResolveMostUrgentStance(rival, view.ObservedPolities);
        BorderCrossingRegime desiredRegime = rival.Strategy.GetPreferredCrossingRegime(relevantStance);
        var candidates = new List<AiTurnDecision>();

        foreach (HexCoord coord in view.EnumerateRevealedCoords())
        {
            if (!view.TryGetRevealedObject(coord, out SpaceObjectKind spaceObj))
            {
                continue;
            }

            if (spaceObj is not (SpaceObjectKind.JumpGate or SpaceObjectKind.StarSystem or SpaceObjectKind.Planet))
            {
                continue;
            }

            if (view.TryGetRevealedBorder(coord, out TileBorderState existing) && existing.IsBorderTile)
            {
                if (existing.IsCrossing &&
                    existing.CrossingRegime != desiredRegime &&
                    rival.OwnedSpaceBorderCoords.Contains(coord))
                {
                    int updateScore = checked((weights.DefenseWeight * 3) + (weights.SpaceWeight * 2));
                    candidates.Add(new AiTurnDecision(
                        utilityScore: updateScore,
                        actionKind: AiActionKind.ConfigureBorderCrossing,
                        scale: view.Scale,
                        targetCoord: coord,
                        targetCrossingRegime: desiredRegime,
                        targetBorderKind: BorderTileKind.BorderCrossing,
                        reason: $"Update {view.Scale} checkpoint regime at {spaceObj} to {desiredRegime}."));
                }

                continue;
            }

            int buildScore = checked((weights.DefenseWeight * 3) + weights.SpaceWeight);
            candidates.Add(new AiTurnDecision(
                utilityScore: buildScore,
                actionKind: AiActionKind.BuildBorderLine,
                scale: view.Scale,
                targetCoord: coord,
                targetCrossingRegime: desiredRegime,
                targetBorderKind: BorderTileKind.BorderCrossing,
                reason: $"Establish {view.Scale} surveillance checkpoint ({desiredRegime}) at {spaceObj}."));
        }

        return candidates;
    }

    private static void EvaluateCrossingPolicy(
        FogFilteredPlanetView view,
        RivalNationState rival,
        AiUtilityWeights weights,
        DiplomaticStance relevantStance,
        BorderCrossingRegime desiredRegime,
        List<AiTurnDecision> candidates)
    {
        foreach (HexCoord ownedCoord in rival.OwnedBorderCoords)
        {
            if (view.TryGetRevealedBorder(ownedCoord, out TileBorderState border) &&
                border.IsCrossing &&
                border.CrossingRegime != desiredRegime)
            {
                int stanceBonus = relevantStance is DiplomaticStance.War or DiplomaticStance.Embargo ? 24 : 12;
                int utility = checked((weights.DefenseWeight * 3) + (weights.DiplomacyTradeWeight * 2) + stanceBonus);
                candidates.Add(new AiTurnDecision(
                    utilityScore: utility,
                    actionKind: AiActionKind.ConfigureBorderCrossing,
                    scale: MapScale.Planet,
                    targetCoord: ownedCoord,
                    targetCrossingRegime: desiredRegime,
                    targetBorderKind: BorderTileKind.BorderCrossing,
                    reason: $"Shift Border Crossing regime to {desiredRegime} under {relevantStance} posture."));
                return;
            }
        }
    }

    private static void EvaluateBorderLineExpansion(
        FogFilteredPlanetView view,
        RivalNationState rival,
        AiUtilityWeights weights,
        BorderCrossingRegime desiredRegime,
        List<AiTurnDecision> candidates)
    {
        if (rival.ResourceStockpile.Get(ResourceKind.Materials) < BorderBuildMaterialsCost)
        {
            return;
        }

        int maxAllowedBorders = checked(rival.TotalSettlements * MaxBordersPerSettlement);
        if (rival.OwnedBorderCoords.Count >= maxAllowedBorders)
        {
            return;
        }

        bool needsCrossing = !HasOwnedCrossing(view, rival) && rival.OwnedBorderCoords.Count >= 1;
        BorderTileKind preferredBarrier = rival.Strategy.GetPreferredBorderBarrier();

        foreach (HexCoord coord in view.EnumerateRevealedCoords())
        {
            if (!view.IsRevealedPassableTile(coord, allowOwnSettlement: false))
            {
                continue;
            }

            if (!view.TryGetRevealedBorder(coord, out TileBorderState existing) || existing.IsBorderTile)
            {
                continue;
            }

            int minDist = GetMinDistanceToOwnSettlement(view, rival, coord);
            if (minDist is < 1 or > 3)
            {
                continue;
            }

            int adjacentOwnBorders = CountAdjacentOwnBorders(view, rival, coord);
            if (rival.OwnedBorderCoords.Count > 0 && adjacentOwnBorders == 0 && minDist != 2)
            {
                continue;
            }

            int distanceBonus = minDist == 2 ? 10 : 4;
            int contiguityBonus = adjacentOwnBorders * 9;

            if (needsCrossing && adjacentOwnBorders > 0)
            {
                int crossingScore = checked((weights.DefenseWeight * 4) + contiguityBonus + distanceBonus + 4);
                candidates.Add(new AiTurnDecision(
                    utilityScore: crossingScore,
                    actionKind: AiActionKind.ConfigureBorderCrossing,
                    scale: MapScale.Planet,
                    targetCoord: coord,
                    targetCrossingRegime: desiredRegime,
                    targetBorderKind: BorderTileKind.BorderCrossing,
                    reason: $"Construct contiguous Border Crossing ({desiredRegime}) along frontier."));
            }
            else
            {
                int lineScore = checked((weights.DefenseWeight * 4) + contiguityBonus + distanceBonus);
                candidates.Add(new AiTurnDecision(
                    utilityScore: lineScore,
                    actionKind: AiActionKind.BuildBorderLine,
                    scale: MapScale.Planet,
                    targetCoord: coord,
                    targetBorderKind: preferredBarrier,
                    reason: $"Construct contiguous {preferredBarrier} frontier tile ({adjacentOwnBorders} border links)."));
            }
        }
    }

    private static bool HasOwnedCrossing(FogFilteredPlanetView view, RivalNationState rival)
    {
        foreach (HexCoord coord in rival.OwnedBorderCoords)
        {
            if (view.TryGetRevealedBorder(coord, out TileBorderState state) && state.IsCrossing)
            {
                return true;
            }
        }

        return false;
    }

    private static int CountAdjacentOwnBorders(FogFilteredPlanetView view, RivalNationState rival, HexCoord coord)
    {
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (view.Dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                rival.OwnedBorderCoords.Contains(neighbor))
            {
                count++;
            }
        }

        return count;
    }

    private static int GetMinDistanceToOwnSettlement(FogFilteredPlanetView view, RivalNationState rival, HexCoord coord)
    {
        int minDist = int.MaxValue;
        foreach (HexCoord camp in rival.CampPositions)
        {
            minDist = Math.Min(minDist, view.GetWrappedDistance(coord, camp));
        }

        foreach (HexCoord city in rival.CityPositions)
        {
            minDist = Math.Min(minDist, view.GetWrappedDistance(coord, city));
        }

        return minDist;
    }

    private static DiplomaticStance ResolveMostUrgentStance(
        RivalNationState rival,
        IReadOnlyList<ObservedPolityPresence> observedPolities)
    {
        DiplomaticStance urgent = DiplomaticStance.Neutral;
        int highestSeverity = -1;

        foreach (ObservedPolityPresence observed in observedPolities)
        {
            if (!rival.Diplomacy.TryGetValue(observed.CivilizationId, out DiplomaticRelation rel))
            {
                continue;
            }

            int severity = rel.Stance switch
            {
                DiplomaticStance.War => 4,
                DiplomaticStance.Embargo => 3,
                DiplomaticStance.OpenTrade => 2,
                DiplomaticStance.Alliance => 1,
                _ => 0,
            };

            if (severity > highestSeverity)
            {
                highestSeverity = severity;
                urgent = rel.Stance;
            }
        }

        return urgent;
    }
}
