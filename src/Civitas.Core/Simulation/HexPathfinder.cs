using System.Collections.ObjectModel;
using Civitas.Core.Catalogs;
using Civitas.Core.World;

namespace Civitas.Core.Simulation;

/// <summary>
/// Immutable result of a land pathfinding query between two planetary hex coordinates.
/// </summary>
public sealed record HexPathResult
{
    private readonly IReadOnlyList<HexCoord> _steps = Array.AsReadOnly(Array.Empty<HexCoord>());
    private readonly int _totalCost;

    /// <summary>
    /// Initializes an immutable <see cref="HexPathResult"/>, defensively copying <paramref name="steps"/>
    /// into a fresh read-only array wrapper.
    /// </summary>
    public HexPathResult(bool isReachable, IReadOnlyList<HexCoord> steps, int totalCost)
    {
        ArgumentNullException.ThrowIfNull(steps);
        IsReachable = isReachable;
        _steps = Array.AsReadOnly([.. steps]);
        TotalCost = totalCost;
    }

    private HexPathResult(bool isReachable, ReadOnlyCollection<HexCoord> ownedSteps, int totalCost)
    {
        IsReachable = isReachable;
        _steps = ownedSteps;
        TotalCost = totalCost;
    }

    /// <summary>
    /// Shared singleton representing an unreachable or invalid path query.
    /// </summary>
    public static HexPathResult Unreachable { get; } = new(
        isReachable: false,
        ownedSteps: Array.AsReadOnly(Array.Empty<HexCoord>()),
        totalCost: 0);

    /// <summary>
    /// Whether a valid passable land path within the step budget was found.
    /// </summary>
    public bool IsReachable { get; init; }

    /// <summary>
    /// Ordered sequence of canonical hex steps excluding the start tile and ending at the goal tile,
    /// or empty when unreachable or when start equals goal.
    /// </summary>
    public IReadOnlyList<HexCoord> Steps
    {
        get => _steps;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _steps = Array.AsReadOnly([.. value]);
        }
    }

    /// <summary>
    /// Total movement point cost of <see cref="Steps"/> (0 when unreachable or start equals goal).
    /// </summary>
    public int TotalCost
    {
        get => _totalCost;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _totalCost = value;
        }
    }

    internal static HexPathResult CreateReachable(HexCoord[] ownedSteps, int totalCost) =>
        new(isReachable: true, ownedSteps: Array.AsReadOnly(ownedSteps), totalCost: totalCost);
}

/// <summary>
/// Deterministic shortest-path land finder over a Pointy-Top hex grid with optional East-West cylindrical wrapping.
/// </summary>
public static class HexPathfinder
{
    /// <summary>
    /// Finds a deterministic shortest passable land path from <paramref name="start"/> to <paramref name="goal"/>
    /// within <paramref name="maxSteps"/> (step count when <paramref name="contentCatalog"/> is <see langword="null"/>,
    /// or movement-point budget when <paramref name="contentCatalog"/> is provided).
    /// </summary>
    /// <remarks>
    /// Uses breadth-first search (or catalog-weighted Dijkstra when <paramref name="contentCatalog"/> is non-null)
    /// iterating <see cref="HexDirection"/> in canonical <c>0..5</c> order (<see cref="HexDirectionExtensions.All"/>)
    /// and resolving neighbors through <see cref="HexMapDimensions.TryResolveNeighbor"/> so East-West seams wrap deterministically.
    /// Rejects out-of-bounds coordinates, unexplored tiles when <paramref name="visibilityFilter"/> is supplied,
    /// impassable terrain, and routes exceeding <paramref name="maxSteps"/>.
    /// </remarks>
    public static HexPathResult FindLandPath(
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        HexCoord start,
        HexCoord goal,
        int maxSteps,
        IGameContentCatalog? contentCatalog = null,
        ReadOnlySpan<VisibilityState> visibilityFilter = default)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentOutOfRangeException.ThrowIfNegative(maxSteps);

        if (terrain.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} terrain tiles for {dimensions.Width}x{dimensions.Height} map, got {terrain.Length}.",
                nameof(terrain));
        }

        if (!visibilityFilter.IsEmpty && visibilityFilter.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} visibility states for {dimensions.Width}x{dimensions.Height} map, got {visibilityFilter.Length}.",
                nameof(visibilityFilter));
        }

        if (!dimensions.TryResolveAxialIndex(start, out int startIndex, out _) ||
            !dimensions.TryResolveAxialIndex(goal, out int goalIndex, out _))
        {
            return HexPathResult.Unreachable;
        }

        if ((!visibilityFilter.IsEmpty &&
             (visibilityFilter[startIndex] == VisibilityState.Unexplored ||
              visibilityFilter[goalIndex] == VisibilityState.Unexplored)) ||
            !GameContentCatalog.IsTerrainPassable(contentCatalog, terrain[startIndex]) ||
            !GameContentCatalog.IsTerrainPassable(contentCatalog, terrain[goalIndex]))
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

        if (contentCatalog is not null)
        {
            return FindWeightedLandPath(dimensions, terrain, contentCatalog, visibilityFilter, startIndex, goalIndex, maxSteps);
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

                    if ((!visibilityFilter.IsEmpty && visibilityFilter[neighborIndex] == VisibilityState.Unexplored) ||
                        !GameContentCatalog.IsTerrainPassable(contentCatalog, terrain[neighborIndex]))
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

    private static HexPathResult FindWeightedLandPath(
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        IGameContentCatalog contentCatalog,
        ReadOnlySpan<VisibilityState> visibilityFilter,
        int startIndex,
        int goalIndex,
        int maxBudget)
    {
        var bestCostByIndex = new Dictionary<int, int> { [startIndex] = 0 };
        var parentByIndex = new Dictionary<int, int> { [startIndex] = -1 };
        var queue = new PriorityQueue<(int Index, int Cost), (int Cost, int Sequence)>();
        int sequence = 0;
        queue.Enqueue((startIndex, 0), (0, sequence++));

        int width = dimensions.Width;
        while (queue.Count > 0)
        {
            (int currentIndex, int currentCost) = queue.Dequeue();
            if (currentCost > bestCostByIndex.GetValueOrDefault(currentIndex, int.MaxValue))
            {
                continue;
            }

            if (currentIndex == goalIndex)
            {
                return ReconstructWeightedPath(width, parentByIndex, goalIndex, currentCost);
            }

            HexCoord currentCoord = HexCoord.FromOffset(currentIndex % width, currentIndex / width);
            foreach (HexDirection direction in HexDirectionExtensions.All)
            {
                if (!dimensions.TryResolveNeighbor(currentCoord, direction, out HexCoord neighbor))
                {
                    continue;
                }

                int neighborIndex = dimensions.ResolveAxialIndex(neighbor, out _);
                if ((!visibilityFilter.IsEmpty && visibilityFilter[neighborIndex] == VisibilityState.Unexplored) ||
                    !GameContentCatalog.IsTerrainPassable(contentCatalog, terrain[neighborIndex]))
                {
                    continue;
                }

                int stepCost = GameContentCatalog.GetTerrainMovementCost(contentCatalog, terrain[neighborIndex]);
                if (stepCost > maxBudget - currentCost)
                {
                    continue;
                }

                int nextCost = currentCost + stepCost;
                if (!bestCostByIndex.TryGetValue(neighborIndex, out int existingCost) || nextCost < existingCost)
                {
                    bestCostByIndex[neighborIndex] = nextCost;
                    parentByIndex[neighborIndex] = currentIndex;
                    queue.Enqueue((neighborIndex, nextCost), (nextCost, sequence++));
                }
            }
        }

        return HexPathResult.Unreachable;
    }

    private static HexPathResult ReconstructWeightedPath(
        int width,
        Dictionary<int, int> parentByIndex,
        int goalIndex,
        int totalCost)
    {
        var reversed = new List<HexCoord>();
        int cursor = goalIndex;
        while (parentByIndex[cursor] != -1)
        {
            reversed.Add(HexCoord.FromOffset(cursor % width, cursor / width));
            cursor = parentByIndex[cursor];
        }

        reversed.Reverse();
        return HexPathResult.CreateReachable([.. reversed], totalCost);
    }
}
