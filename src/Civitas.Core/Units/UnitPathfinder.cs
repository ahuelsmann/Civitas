using Civitas.Core.Catalogs;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Units;

/// <summary>
/// Deterministic road-aware shortest-path finder for <see cref="PlanetaryUnitState"/> land movement.
/// Supports half-cost road stride transitions, Fog-masked unexplored terrain preview, and cylindrical E-W wrapping.
/// </summary>
public static class UnitPathfinder
{
    /// <summary>
    /// Finds a minimum-MP passable land path from <paramref name="unit"/>'s current position to <paramref name="goal"/>
    /// within its remaining <see cref="PlanetaryUnitState.MovementPoints"/>, honoring <paramref name="roadTiles"/>
    /// and optionally masking unexplored tiles via <paramref name="fog"/>.
    /// </summary>
    public static HexPathResult FindPath(
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        PlanetaryUnitState unit,
        HexCoord goal,
        IReadOnlySet<HexCoord>? roadTiles = null,
        FogGrid? fog = null,
        IGameContentCatalog? contentCatalog = null)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(unit);

        if (terrain.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} terrain tiles for {dimensions.Width}x{dimensions.Height} map, got {terrain.Length}.",
                nameof(terrain));
        }

        if (!unit.IsAlive ||
            !dimensions.TryResolveAxialIndex(unit.Position, out int startIndex, out _) ||
            !dimensions.TryResolveAxialIndex(goal, out int goalIndex, out _))
        {
            return HexPathResult.Unreachable;
        }

        if (!IsPassable(terrain, fog, startIndex, contentCatalog) || !IsPassable(terrain, fog, goalIndex, contentCatalog))
        {
            return HexPathResult.Unreachable;
        }

        if (startIndex == goalIndex)
        {
            return new HexPathResult(isReachable: true, steps: Array.AsReadOnly(Array.Empty<HexCoord>()), totalCost: 0);
        }

        int width = dimensions.Width;
        var bestCost = new Dictionary<(int Index, bool StrideReady), (int Cost, int Steps)>
        {
            [(startIndex, unit.HasRoadStrideBonus)] = (0, 0),
        };
        var parentByState = new Dictionary<(int Index, bool StrideReady), (int PrevIndex, bool PrevStrideReady)>();
        var queue = new PriorityQueue<(int Index, bool StrideReady, int Cost, int Steps), (int Cost, int Steps, int Order)>();
        int order = 0;
        queue.Enqueue((startIndex, unit.HasRoadStrideBonus, 0, 0), (0, 0, order++));

        while (queue.Count > 0)
        {
            (int currentIndex, bool currentStride, int currentCost, int currentSteps) = queue.Dequeue();
            if (bestCost.TryGetValue((currentIndex, currentStride), out (int Cost, int Steps) recorded) &&
                (currentCost > recorded.Cost || (currentCost == recorded.Cost && currentSteps > recorded.Steps)))
            {
                continue;
            }

            if (currentIndex == goalIndex)
            {
                return ReconstructPath(width, parentByState, startIndex, unit.HasRoadStrideBonus, currentIndex, currentStride, currentCost, currentSteps);
            }

            HexCoord currentCoord = HexCoord.FromOffset(currentIndex % width, currentIndex / width);
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!dimensions.TryResolveNeighbor(currentCoord, dir, out HexCoord neighbor))
                {
                    continue;
                }

                int neighborIndex = dimensions.ResolveAxialIndex(neighbor, out HexCoord canonicalNeighbor);
                if (!IsPassable(terrain, fog, neighborIndex, contentCatalog))
                {
                    continue;
                }

                int rawCost = fog is not null && fog.States[neighborIndex] == VisibilityState.Unexplored
                    ? 1
                    : GameContentCatalog.GetTerrainMovementCost(contentCatalog, terrain[neighborIndex]);
                bool isRoad = roadTiles is not null && roadTiles.Contains(canonicalNeighbor);

                int stepCost;
                bool nextStride;
                if (isRoad && currentStride)
                {
                    stepCost = 0;
                    nextStride = false;
                }
                else if (isRoad)
                {
                    stepCost = rawCost;
                    nextStride = true;
                }
                else
                {
                    stepCost = rawCost;
                    nextStride = false;
                }

                if (stepCost > unit.MovementPoints - currentCost)
                {
                    continue;
                }

                int nextCost = currentCost + stepCost;

                int nextSteps = checked(currentSteps + 1);
                var nextState = (neighborIndex, nextStride);
                if (bestCost.TryGetValue(nextState, out (int Cost, int Steps) existing) &&
                    (nextCost > existing.Cost || (nextCost == existing.Cost && nextSteps >= existing.Steps)))
                {
                    continue;
                }

                bestCost[nextState] = (nextCost, nextSteps);
                parentByState[nextState] = (currentIndex, currentStride);
                queue.Enqueue((neighborIndex, nextStride, nextCost, nextSteps), (nextCost, nextSteps, order++));
            }
        }

        return HexPathResult.Unreachable;
    }

    private static bool IsPassable(ReadOnlySpan<TerrainKind> terrain, FogGrid? fog, int index, IGameContentCatalog? contentCatalog)
    {
        if (fog is not null && fog.States[index] == VisibilityState.Unexplored)
        {
            return true;
        }

        return GameContentCatalog.IsTerrainPassable(contentCatalog, terrain[index]);
    }

    private static HexPathResult ReconstructPath(
        int width,
        Dictionary<(int Index, bool StrideReady), (int PrevIndex, bool PrevStrideReady)> parentByState,
        int startIndex,
        bool startStride,
        int goalIndex,
        bool goalStride,
        int totalCost,
        int totalSteps)
    {
        var steps = new HexCoord[totalSteps];
        (int Index, bool StrideReady) cursor = (goalIndex, goalStride);

        for (int i = totalSteps - 1; i >= 0; i--)
        {
            steps[i] = HexCoord.FromOffset(cursor.Index % width, cursor.Index / width);
            cursor = parentByState[cursor];
        }

        return new HexPathResult(isReachable: true, steps: Array.AsReadOnly(steps), totalCost: totalCost);
    }
}
