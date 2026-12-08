using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Space;

/// <summary>
/// Space tile passability and Fog-safe shortest-path navigation across <see cref="MapScale.StarSystem"/>
/// and <see cref="MapScale.Galaxy"/> hex grids.
/// </summary>
public static class SpacePathfinder
{
    /// <summary>
    /// Returns whether a spacecraft can enter a tile containing <paramref name="spaceObject"/>
    /// (all space tiles except <see cref="SpaceObjectKind.Sun"/> are passable at 1 MP per step).
    /// </summary>
    public static bool IsPassableBySpaceUnit(this SpaceObjectKind spaceObject)
    {
        if (!Enum.IsDefined(spaceObject))
        {
            throw new ArgumentOutOfRangeException(nameof(spaceObject), spaceObject, "SpaceObjectKind must be a defined enum value.");
        }

        return spaceObject != SpaceObjectKind.Sun;
    }

    /// <summary>
    /// Finds a deterministic shortest passable path from <paramref name="start"/> to <paramref name="goal"/>
    /// within <paramref name="maxSteps"/> movement steps. When <paramref name="fog"/> is provided,
    /// <see cref="VisibilityState.Unexplored"/> tiles are treated as passable so hidden obstacles are never leaked.
    /// </summary>
    public static HexPathResult FindPath(
        HexMapDimensions dimensions,
        ReadOnlySpan<SpaceObjectKind> objects,
        HexCoord start,
        HexCoord goal,
        int maxSteps,
        FogGrid? fog = null)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentOutOfRangeException.ThrowIfNegative(maxSteps);

        if (objects.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} space tiles for {dimensions.Width}x{dimensions.Height} map, got {objects.Length}.",
                nameof(objects));
        }

        if (fog is not null && !Equals(fog.Dimensions, dimensions))
        {
            throw new ArgumentException("FogGrid dimensions must match map dimensions.", nameof(fog));
        }

        if (!dimensions.TryResolveAxialIndex(start, out int startIndex, out _) ||
            !dimensions.TryResolveAxialIndex(goal, out int goalIndex, out _))
        {
            return HexPathResult.Unreachable;
        }

        if (!IsTilePassable(objects, fog, startIndex) || !IsTilePassable(objects, fog, goalIndex))
        {
            return HexPathResult.Unreachable;
        }

        if (startIndex == goalIndex)
        {
            return HexPathResult.CreateReachable([], 0);
        }

        if (maxSteps == 0)
        {
            return HexPathResult.Unreachable;
        }

        var parentByIndex = new Dictionary<int, int> { [startIndex] = -1 };
        var queue = new Queue<int>();
        queue.Enqueue(startIndex);

        int width = dimensions.Width;
        int steps = 0;

        while (queue.Count > 0 && steps < maxSteps)
        {
            int levelCount = queue.Count;
            steps++;

            for (int i = 0; i < levelCount; i++)
            {
                int currentIndex = queue.Dequeue();
                HexCoord currentCoord = HexCoord.FromOffset(currentIndex % width, currentIndex / width);

                foreach (HexDirection direction in HexDirectionExtensions.All)
                {
                    if (!dimensions.TryResolveNeighbor(currentCoord, direction, out HexCoord neighbor))
                    {
                        continue;
                    }

                    int neighborIndex = dimensions.ResolveAxialIndex(neighbor, out _);
                    if (parentByIndex.ContainsKey(neighborIndex))
                    {
                        continue;
                    }

                    if (!IsTilePassable(objects, fog, neighborIndex))
                    {
                        continue;
                    }

                    parentByIndex[neighborIndex] = currentIndex;
                    if (neighborIndex == goalIndex)
                    {
                        return ReconstructPath(width, parentByIndex, goalIndex, steps);
                    }

                    queue.Enqueue(neighborIndex);
                }
            }
        }

        return HexPathResult.Unreachable;
    }

    private static bool IsTilePassable(ReadOnlySpan<SpaceObjectKind> objects, FogGrid? fog, int index)
    {
        if (fog is not null && fog.States[index] == VisibilityState.Unexplored)
        {
            return true;
        }

        return objects[index].IsPassableBySpaceUnit();
    }

    private static HexPathResult ReconstructPath(
        int width,
        Dictionary<int, int> parentByIndex,
        int goalIndex,
        int totalSteps)
    {
        var path = new HexCoord[totalSteps];
        int cursor = goalIndex;

        for (int i = totalSteps - 1; i >= 0; i--)
        {
            path[i] = HexCoord.FromOffset(cursor % width, cursor / width);
            cursor = parentByIndex[cursor];
        }

        return HexPathResult.CreateReachable(path, totalSteps);
    }
}
