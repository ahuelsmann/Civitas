using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Space;

/// <summary>
/// Shared unit-roster, Fog-safe movement, and deterministic AutoExplore engine used by both
/// <see cref="StarSystemTurnSession"/> and <see cref="GalaxyTurnSession"/>.
/// </summary>
internal sealed class SpaceUnitRoster
{
    private readonly List<SpaceUnitState> _units = [];
    private readonly MapScale _scale;
    private readonly HexMapDimensions _dimensions;
    private readonly SpaceObjectKind[] _objects;
    private readonly FogGrid _fog;
    private int _nextUnitId = 1;

    public SpaceUnitRoster(
        MapScale scale,
        HexMapDimensions dimensions,
        SpaceObjectKind[] objects,
        FogGrid fog)
    {
        _scale = scale;
        _dimensions = dimensions;
        _objects = objects;
        _fog = fog;
    }

    public IReadOnlyList<SpaceUnitState> Units => _units;

    public bool TryGetUnit(int unitId, out SpaceUnitState? unit)
    {
        foreach (SpaceUnitState candidate in _units)
        {
            if (candidate.Id == unitId)
            {
                unit = candidate;
                return true;
            }
        }

        unit = null;
        return false;
    }

    public SpaceUnitState Spawn(
        SpaceUnitKind kind,
        HexCoord position,
        bool autoExplore = false,
        string ownerCivId = SpaceUnitState.DefaultPlayerCivId,
        int? movementPoints = null,
        int? maxMovementPoints = null,
        int? visionRadius = null,
        bool revealFog = true,
        bool isDeployed = false)
    {
        int index = _dimensions.ResolveAxialIndex(position, out HexCoord canonical);
        if (!_objects[index].IsPassableBySpaceUnit())
        {
            throw new ArgumentException(
                $"Space object '{_objects[index]}' at {canonical} is impassable to spacecraft.",
                nameof(position));
        }

        int resolvedMaxMp = maxMovementPoints ?? kind.GetDefaultMaxMovementPoints();
        int resolvedMp = isDeployed ? 0 : (movementPoints ?? resolvedMaxMp);
        int resolvedVision = visionRadius ?? kind.GetDefaultVisionRadius();

        var unit = new SpaceUnitState(
            _nextUnitId++,
            kind,
            ownerCivId,
            canonical,
            resolvedMp,
            resolvedMaxMp,
            resolvedVision,
            _scale,
            autoExplore,
            isDeployed);

        _units.Add(unit);
        if (revealFog)
        {
            _fog.RevealRadius(canonical, resolvedVision);
        }

        return unit;
    }

    public bool TryPlaceOrReplaceUnit(
        SpaceUnitKind kind,
        HexCoord coord,
        out SpaceUnitState? placedUnit,
        int? maxMovementPoints = null,
        int? visionRadius = null)
    {
        if (!_dimensions.TryResolveAxialIndex(coord, out int index, out HexCoord canonical) ||
            !_objects[index].IsPassableBySpaceUnit())
        {
            placedUnit = null;
            return false;
        }

        for (int i = 0; i < _units.Count; i++)
        {
            if (_units[i].Position == canonical)
            {
                _units.RemoveAt(i);
                break;
            }
        }

        placedUnit = Spawn(
            kind,
            canonical,
            autoExplore: false,
            maxMovementPoints: maxMovementPoints,
            visionRadius: visionRadius,
            revealFog: true);
        return true;
    }

    public bool CanDeploySensorBuoy(int unitId) =>
        TryGetUnit(unitId, out SpaceUnitState? unit) &&
        unit is not null &&
        unit.Kind == SpaceUnitKind.SensorBuoy &&
        !unit.IsDeployed;

    public bool TryDeploySensorBuoy(int unitId)
    {
        int idx = FindUnitIndex(unitId);
        if (idx < 0)
        {
            return false;
        }

        SpaceUnitState unit = _units[idx];
        if (unit.Kind != SpaceUnitKind.SensorBuoy || unit.IsDeployed)
        {
            return false;
        }

        SpaceUnitState deployed = unit.WithDeployed();
        _units[idx] = deployed;
        _fog.RevealRadius(deployed.Position, deployed.VisionRadius);
        return true;
    }

    public void RestoreUnits(IEnumerable<SpaceUnitState> units)
    {
        ArgumentNullException.ThrowIfNull(units);
        var restored = new List<SpaceUnitState>();
        var seenIds = new HashSet<int>();
        int maxId = 0;

        foreach (SpaceUnitState unit in units)
        {
            ArgumentNullException.ThrowIfNull(unit);
            if (!seenIds.Add(unit.Id))
            {
                throw new ArgumentException($"Duplicate space unit ID {unit.Id} in restore payload.", nameof(units));
            }

            _ = _dimensions.ResolveAxialIndex(unit.Position, out HexCoord canonical);
            restored.Add(new SpaceUnitState(
                unit.Id,
                unit.Kind,
                unit.OwnerCivId,
                canonical,
                unit.MovementPoints,
                unit.MaxMovementPoints,
                unit.VisionRadius,
                _scale,
                unit.AutoExplore,
                unit.IsDeployed));
            if (unit.Id > maxId)
            {
                maxId = unit.Id;
            }
        }

        _units.Clear();
        _units.AddRange(restored);
        _nextUnitId = maxId + 1;
    }

    public bool TryRemoveUnit(int unitId, out SpaceUnitState? removed)
    {
        for (int i = 0; i < _units.Count; i++)
        {
            if (_units[i].Id == unitId)
            {
                removed = _units[i];
                _units.RemoveAt(i);
                return true;
            }
        }

        removed = null;
        return false;
    }

    public bool TrySetAutoExplore(int unitId, bool enabled)
    {
        for (int i = 0; i < _units.Count; i++)
        {
            if (_units[i].Id == unitId)
            {
                if (_units[i].IsDeployed && enabled)
                {
                    return false;
                }

                _units[i] = _units[i].WithAutoExplore(enabled);
                return true;
            }
        }

        return false;
    }

    public IReadOnlyList<HexCoord> GetValidMoveTargets(int unitId)
    {
        if (!TryGetUnit(unitId, out SpaceUnitState? unit) || unit is null || unit.IsDeployed || unit.MovementPoints <= 0)
        {
            return [];
        }

        var targets = new List<HexCoord>(6);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!_dimensions.TryResolveNeighbor(unit.Position, dir, out HexCoord neighbor))
            {
                continue;
            }

            int index = _dimensions.ResolveAxialIndex(neighbor, out HexCoord canonical);
            if (canonical == unit.Position || targets.Contains(canonical))
            {
                continue;
            }

            if (_objects[index].IsPassableBySpaceUnit())
            {
                targets.Add(canonical);
            }
        }

        return targets;
    }

    public HexPathResult FindPathTo(int unitId, HexCoord targetCoord)
    {
        if (!TryGetUnit(unitId, out SpaceUnitState? unit) || unit is null)
        {
            return HexPathResult.Unreachable;
        }

        return SpacePathfinder.FindPath(
            _dimensions,
            _objects,
            unit.Position,
            targetCoord,
            unit.MovementPoints,
            _fog);
    }

    public bool TryMoveUnit(int unitId, HexCoord targetCoord, Action<HexCoord>? onStepEntered = null)
    {
        if (!TryGetUnit(unitId, out SpaceUnitState? unit) || unit is null || unit.IsDeployed || unit.MovementPoints <= 0)
        {
            return false;
        }

        if (!_dimensions.TryResolveAxialIndex(targetCoord, out _, out HexCoord canonicalTarget) ||
            canonicalTarget == unit.Position)
        {
            return false;
        }

        HexPathResult path = SpacePathfinder.FindPath(
            _dimensions,
            _objects,
            unit.Position,
            canonicalTarget,
            unit.MovementPoints,
            _fog);

        if (!path.IsReachable || path.Steps.Count == 0)
        {
            return false;
        }

        // Follow the passable prefix if Fog concealed an impassable object (such as a Sun).
        var passablePrefix = new List<HexCoord>(path.Steps.Count);
        foreach (HexCoord step in path.Steps)
        {
            int stepIndex = _dimensions.ResolveAxialIndex(step, out _);
            if (!_objects[stepIndex].IsPassableBySpaceUnit())
            {
                break;
            }

            passablePrefix.Add(step);
        }

        return passablePrefix.Count > 0 && TryMoveUnitAlongPath(unitId, passablePrefix, onStepEntered);
    }

    public bool TryMoveUnitAlongPath(
        int unitId,
        IReadOnlyList<HexCoord> steps,
        Action<HexCoord>? onStepEntered = null)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Count == 0)
        {
            return false;
        }

        int unitIndex = FindUnitIndex(unitId);
        if (unitIndex < 0)
        {
            return false;
        }

        SpaceUnitState unit = _units[unitIndex];
        if (unit.IsDeployed || steps.Count > unit.MovementPoints)
        {
            return false;
        }

        var resolvedSteps = new HexCoord[steps.Count];
        HexCoord previous = unit.Position;
        for (int i = 0; i < steps.Count; i++)
        {
            if (!_dimensions.TryResolveAxialIndex(steps[i], out int stepTileIndex, out HexCoord canonicalStep))
            {
                return false;
            }

            if (!PlanetTurnSession.AreAdjacent(_dimensions, previous, canonicalStep))
            {
                return false;
            }

            if (!_objects[stepTileIndex].IsPassableBySpaceUnit())
            {
                return false;
            }

            resolvedSteps[i] = canonicalStep;
            previous = canonicalStep;
        }

        foreach (HexCoord step in resolvedSteps)
        {
            unit = unit.WithPositionAndMovement(step, unit.MovementPoints - 1);
            _units[unitIndex] = unit;
            _fog.RevealRadius(step, unit.VisionRadius);
            onStepEntered?.Invoke(step);
        }

        return true;
    }

    public void RestoreAllMovementPoints()
    {
        for (int i = 0; i < _units.Count; i++)
        {
            _units[i] = _units[i].WithRestoredMovement();
        }
    }

    public void StepAutoExploreUnits(Action<HexCoord>? onStepEntered = null)
    {
        for (int i = 0; i < _units.Count; i++)
        {
            SpaceUnitState unit = _units[i];
            if (!unit.AutoExplore || unit.IsDeployed)
            {
                continue;
            }

            List<HexCoord> path = FindBestFrontierPath(unit);
            if (path.Count == 0)
            {
                continue;
            }

            int stepCount = Math.Min(path.Count, unit.MovementPoints);
            var stepsThisTurn = new List<HexCoord>(stepCount);
            for (int s = 0; s < stepCount; s++)
            {
                int idx = _dimensions.ResolveAxialIndex(path[s], out _);
                if (!_objects[idx].IsPassableBySpaceUnit())
                {
                    break;
                }

                stepsThisTurn.Add(path[s]);
            }

            if (stepsThisTurn.Count > 0)
            {
                _ = TryMoveUnitAlongPath(unit.Id, stepsThisTurn, onStepEntered);
            }
        }
    }

    public void RevealActiveUnitVision()
    {
        foreach (SpaceUnitState unit in _units)
        {
            _fog.RevealRadius(unit.Position, unit.VisionRadius);
        }
    }

    private int FindUnitIndex(int unitId)
    {
        for (int i = 0; i < _units.Count; i++)
        {
            if (_units[i].Id == unitId)
            {
                return i;
            }
        }

        return -1;
    }

    private List<HexCoord> FindBestFrontierPath(SpaceUnitState unit)
    {
        int startIndex = _dimensions.ResolveAxialIndex(unit.Position, out _);
        var parentByIndex = new Dictionary<int, int> { [startIndex] = -1 };
        var queue = new Queue<int>();
        queue.Enqueue(startIndex);

        int width = _dimensions.Width;
        int bestTargetIndex = -1;
        int bestUnexploredScore = -1;
        (int Row, int Col) bestOffset = (int.MaxValue, int.MaxValue);

        while (queue.Count > 0 && bestTargetIndex < 0)
        {
            int levelSize = queue.Count;
            for (int i = 0; i < levelSize; i++)
            {
                int currentIndex = queue.Dequeue();
                HexCoord currentCoord = HexCoord.FromOffset(currentIndex % width, currentIndex / width);

                foreach (HexDirection dir in HexDirectionExtensions.All)
                {
                    if (!_dimensions.TryResolveNeighbor(currentCoord, dir, out HexCoord neighbor))
                    {
                        continue;
                    }

                    int neighborIndex = _dimensions.ResolveAxialIndex(neighbor, out HexCoord canonicalNeighbor);
                    if (parentByIndex.ContainsKey(neighborIndex))
                    {
                        continue;
                    }

                    bool isUnexplored = _fog.States[neighborIndex] == VisibilityState.Unexplored;
                    if (!isUnexplored && !_objects[neighborIndex].IsPassableBySpaceUnit())
                    {
                        continue;
                    }

                    parentByIndex[neighborIndex] = currentIndex;

                    int unexploredNeighbors = isUnexplored ? 1 : CountUnexploredNeighbors(canonicalNeighbor);
                    if (unexploredNeighbors > 0)
                    {
                        (int col, int row) = canonicalNeighbor.ToOffset();
                        if (unexploredNeighbors > bestUnexploredScore ||
                            (unexploredNeighbors == bestUnexploredScore && (row, col).CompareTo(bestOffset) < 0))
                        {
                            bestTargetIndex = neighborIndex;
                            bestUnexploredScore = unexploredNeighbors;
                            bestOffset = (row, col);
                        }
                    }

                    queue.Enqueue(neighborIndex);
                }
            }
        }

        if (bestTargetIndex < 0)
        {
            return [];
        }

        var reversed = new List<HexCoord>();
        int cursor = bestTargetIndex;
        while (cursor != startIndex)
        {
            reversed.Add(HexCoord.FromOffset(cursor % width, cursor / width));
            cursor = parentByIndex[cursor];
        }

        reversed.Reverse();
        return reversed;
    }

    private int CountUnexploredNeighbors(HexCoord coord)
    {
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (_dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                _fog.TryGetVisibility(neighbor, out VisibilityState vis) &&
                vis == VisibilityState.Unexplored)
            {
                count++;
            }
        }

        return count;
    }
}
