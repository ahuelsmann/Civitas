using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.AI;

/// <summary>
/// Modular planner #1: evaluates Fog-faithful frontier exploration across planetary and space theaters.
/// Never inspects <see cref="VisibilityState.Unexplored"/> tiles.
/// </summary>
public static class ExplorationPlanner
{
    /// <summary>
    /// Evaluates candidate frontier exploration moves on <see cref="MapScale.Planet"/>.
    /// </summary>
    public static IReadOnlyList<AiTurnDecision> PlanPlanet(FogFilteredPlanetView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        RivalNationState rival = view.Rival;
        if (!rival.Settler.IsAlive || rival.Settler.MovementPoints <= 0)
        {
            return [];
        }

        AiUtilityWeights weights = rival.Strategy.GetUtilityWeights();
        HexCoord settlerPos = rival.Settler.Position;
        var candidates = new List<AiTurnDecision>();

        foreach (HexCoord coord in view.EnumerateRevealedCoords())
        {
            if (coord == settlerPos || !view.IsRevealedPassableTile(coord))
            {
                continue;
            }

            int unexploredNeighbors = view.CountUnexploredNeighbors(coord);
            if (unexploredNeighbors == 0)
            {
                continue;
            }

            HexPathResult path = view.FindRevealedLandPath(settlerPos, coord, rival.Settler.MovementPoints);
            if (!path.IsReachable || path.Steps.Count == 0)
            {
                continue;
            }

            int proximityBonus = Math.Max(0, 12 - path.TotalCost);
            int utility = checked((unexploredNeighbors * weights.ExploreWeight) + proximityBonus);
            candidates.Add(new AiTurnDecision(
                utilityScore: utility,
                actionKind: AiActionKind.ExploreFrontier,
                scale: MapScale.Planet,
                targetCoord: coord,
                reason: $"Explore planetary fog frontier ({unexploredNeighbors} adjacent unexplored hexes, {path.TotalCost} MP)."));
        }

        return candidates;
    }

    /// <summary>
    /// Evaluates candidate frontier exploration moves on <see cref="MapScale.StarSystem"/>
    /// or <see cref="MapScale.Galaxy"/> when the rival operates a spaceport.
    /// </summary>
    public static IReadOnlyList<AiTurnDecision> PlanSpace(FogFilteredSpaceView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        RivalNationState rival = view.Rival;
        if (!rival.HasSpaceport || rival.SpaceProbePosition is not { } probePos)
        {
            return [];
        }

        AiUtilityWeights weights = rival.Strategy.GetUtilityWeights();
        var candidates = new List<AiTurnDecision>();

        foreach (HexCoord coord in view.EnumerateRevealedCoords())
        {
            if (coord == probePos)
            {
                continue;
            }

            int unexploredNeighbors = view.CountUnexploredNeighbors(coord);
            if (unexploredNeighbors == 0)
            {
                continue;
            }

            int dist = probePos.DistanceTo(coord);
            if (dist > 4)
            {
                continue;
            }

            int proximityBonus = Math.Max(0, 10 - dist);
            int utility = checked((unexploredNeighbors * (weights.ExploreWeight + (weights.SpaceWeight / 2))) + proximityBonus);
            candidates.Add(new AiTurnDecision(
                utilityScore: utility,
                actionKind: AiActionKind.ExploreFrontier,
                scale: view.Scale,
                targetCoord: coord,
                reason: $"Dispatch space probe to {view.Scale} frontier ({unexploredNeighbors} unexplored sectors nearby)."));
        }

        return candidates;
    }
}
