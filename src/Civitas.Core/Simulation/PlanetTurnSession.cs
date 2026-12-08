using System.Collections.ObjectModel;
using Civitas.Core.World;

namespace Civitas.Core.Simulation;

/// <summary>
/// Minimal, deterministic planetary turn simulation managing terrain, fog of war, borders,
/// the active Settler unit, and the Settler -&gt; Pioneer Camp -&gt; City founding loop.
/// </summary>
public sealed class PlanetTurnSession
{
    /// <summary>
    /// Vision radius revealed by an active Settler unit.
    /// </summary>
    public const int SettlerVisionRadius = 2;

    /// <summary>
    /// Vision radius maintained by a Pioneer Camp settlement.
    /// </summary>
    public const int PioneerCampVisionRadius = 2;

    /// <summary>
    /// Vision radius maintained by an upgraded City settlement.
    /// </summary>
    public const int CityVisionRadius = 3;

    private readonly TerrainKind[] _terrain;
    private readonly Dictionary<int, SettlementStage> _settlements = [];
    private readonly ReadOnlyDictionary<int, SettlementStage> _readOnlySettlements;

    /// <summary>
    /// Initializes a new planetary turn session at Turn 1 with the active Settler revealed in Fog of War.
    /// </summary>
    public PlanetTurnSession(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        BorderGrid borderGrid,
        HexCoord settlerStart,
        int settlerMaxMovementPoints = SettlerUnit.DefaultMaxMovementPoints)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(borderGrid);
        ArgumentOutOfRangeException.ThrowIfLessThan(settlerMaxMovementPoints, 1);

        if (!Equals(borderGrid.Dimensions, dimensions))
        {
            throw new ArgumentException(
                "BorderGrid dimensions must match PlanetTurnSession dimensions.",
                nameof(borderGrid));
        }

        if (terrain.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} terrain tiles for {dimensions.Width}x{dimensions.Height} map, got {terrain.Length}.",
                nameof(terrain));
        }

        _terrain = new TerrainKind[terrain.Length];
        for (int i = 0; i < terrain.Length; i++)
        {
            if (!Enum.IsDefined(terrain[i]))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(terrain),
                    terrain[i],
                    $"Terrain tile at index {i} must be a defined TerrainKind.");
            }

            _terrain[i] = terrain[i];
        }

        int startIndex = dimensions.ResolveAxialIndex(settlerStart, out HexCoord canonicalStart);
        if (!_terrain[startIndex].IsPassableByLandUnit())
        {
            throw new ArgumentException(
                $"Settler starting terrain '{_terrain[startIndex]}' at {canonicalStart} is impassable.",
                nameof(settlerStart));
        }

        Dimensions = dimensions;
        BorderGrid = borderGrid;
        Fog = new FogGrid(dimensions);
        _readOnlySettlements = new ReadOnlyDictionary<int, SettlementStage>(_settlements);
        TurnNumber = 1;
        Settler = new SettlerUnit(canonicalStart, settlerMaxMovementPoints, settlerMaxMovementPoints, IsAlive: true);

        RefreshActiveVision();
    }

    /// <summary>
    /// Gets the map dimensions governing bounds and East-West cylindrical wrapping.
    /// </summary>
    public HexMapDimensions Dimensions { get; }

    /// <summary>
    /// Gets the planetary terrain buffer in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<TerrainKind> TerrainTiles => _terrain;

    /// <summary>
    /// Gets the fog-of-war visibility grid for this planet.
    /// </summary>
    public FogGrid Fog { get; }

    /// <summary>
    /// Gets the tile-owned border layer for this planet.
    /// </summary>
    public BorderGrid BorderGrid { get; }

    /// <summary>
    /// Gets the current Settler unit state.
    /// </summary>
    public SettlerUnit Settler { get; private set; }

    /// <summary>
    /// Gets the read-only map of row-major tile indices to active <see cref="SettlementStage"/> values.
    /// </summary>
    public IReadOnlyDictionary<int, SettlementStage> Settlements => _readOnlySettlements;

    /// <summary>
    /// Gets the current 1-based turn counter.
    /// </summary>
    public int TurnNumber { get; private set; }

    /// <summary>
    /// Gets the terrain classification at canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public TerrainKind GetTerrain(int col, int row) =>
        _terrain[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets the terrain classification at <paramref name="coord"/>, applying East-West wrapping when enabled.
    /// </summary>
    public TerrainKind GetTerrain(HexCoord coord) =>
        _terrain[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Gets the <see cref="SettlementStage"/> at <paramref name="coord"/>, or <see cref="SettlementStage.None"/> if unsettled.
    /// </summary>
    public SettlementStage GetSettlementStage(HexCoord coord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _))
        {
            return SettlementStage.None;
        }

        return _settlements.GetValueOrDefault(index, SettlementStage.None);
    }

    /// <summary>
    /// Counts how many settlements currently exist at the requested <paramref name="stage"/>.
    /// </summary>
    public int CountSettlements(SettlementStage stage)
    {
        if (!Enum.IsDefined(stage))
        {
            throw new ArgumentOutOfRangeException(nameof(stage), stage, "SettlementStage must be a defined enum value.");
        }

        if (stage == SettlementStage.None)
        {
            return Dimensions.TotalTiles - _settlements.Count;
        }

        int count = 0;
        foreach (SettlementStage value in _settlements.Values)
        {
            if (value == stage)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Checks whether the active Settler can move to <paramref name="target"/> in its current turn state.
    /// </summary>
    public bool CanMoveSettlerTo(HexCoord target) =>
        TryValidateMove(target, out _, out _, out _);

    /// <summary>
    /// Returns all adjacent passable hex coordinates the active Settler can currently enter.
    /// </summary>
    public IReadOnlyList<HexCoord> GetValidMoveTargets()
    {
        if (!Settler.IsAlive || Settler.MovementPoints <= 0)
        {
            return [];
        }

        var targets = new List<HexCoord>(6);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!Dimensions.TryResolveNeighbor(Settler.Position, dir, out HexCoord neighbor))
            {
                continue;
            }

            int index = Dimensions.ResolveAxialIndex(neighbor, out HexCoord canonicalNeighbor);
            if (canonicalNeighbor == Settler.Position || targets.Contains(canonicalNeighbor))
            {
                continue;
            }

            TerrainKind terrain = _terrain[index];
            if (terrain.IsPassableByLandUnit() && Settler.MovementPoints >= terrain.GetMovementCost())
            {
                targets.Add(canonicalNeighbor);
            }
        }

        return targets;
    }

    /// <summary>
    /// Attempts to move the Settler to an adjacent passable <paramref name="target"/> hex,
    /// deducting terrain movement points and revealing Fog radius 2 around the new position.
    /// </summary>
    public bool TryMoveSettler(HexCoord target)
    {
        if (!TryValidateMove(target, out HexCoord canonicalTarget, out _, out int moveCost))
        {
            return false;
        }

        Settler = Settler with
        {
            Position = canonicalTarget,
            MovementPoints = Settler.MovementPoints - moveCost,
        };

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Attempts to move the Settler step-by-step along <paramref name="steps"/>, validating that the Settler
    /// is alive, the path is non-empty, every step is adjacent and passable, and the total cost fits within
    /// <see cref="SettlerUnit.MovementPoints"/>. Reveals Fog radius 2 at every traversed step.
    /// </summary>
    public bool TryMoveSettlerAlongPath(IReadOnlyList<HexCoord> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);

        if (!Settler.IsAlive || steps.Count == 0)
        {
            return false;
        }

        var resolvedSteps = new (HexCoord Coord, int Cost)[steps.Count];
        HexCoord previous = Settler.Position;
        int totalCost = 0;

        for (int i = 0; i < steps.Count; i++)
        {
            if (!Dimensions.TryResolveAxialIndex(steps[i], out int stepIndex, out HexCoord canonicalStep))
            {
                return false;
            }

            if (!IsAdjacent(previous, canonicalStep))
            {
                return false;
            }

            TerrainKind stepTerrain = _terrain[stepIndex];
            if (!stepTerrain.IsPassableByLandUnit())
            {
                return false;
            }

            int stepCost = stepTerrain.GetMovementCost();
            totalCost = checked(totalCost + stepCost);
            if (totalCost > Settler.MovementPoints)
            {
                return false;
            }

            resolvedSteps[i] = (canonicalStep, stepCost);
            previous = canonicalStep;
        }

        for (int i = 0; i < resolvedSteps.Length; i++)
        {
            (HexCoord stepCoord, int stepCost) = resolvedSteps[i];
            Settler = Settler with
            {
                Position = stepCoord,
                MovementPoints = Settler.MovementPoints - stepCost,
            };
            Fog.RevealRadius(stepCoord, SettlerVisionRadius);
        }

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Computes the shortest passable land path from the Settler's current tile to <paramref name="goal"/>
    /// within its remaining movement points and moves along it if reachable.
    /// </summary>
    public bool TryMoveSettlerTo(HexCoord goal)
    {
        if (!Settler.IsAlive)
        {
            return false;
        }

        HexPathResult path = HexPathfinder.FindLandPath(
            Dimensions,
            _terrain,
            Settler.Position,
            goal,
            Settler.MovementPoints);

        if (!path.IsReachable || path.Steps.Count == 0)
        {
            return false;
        }

        return TryMoveSettlerAlongPath(path.Steps);
    }

    /// <summary>
    /// Consumes the living Settler on its current passable unsettled tile to establish a
    /// <see cref="SettlementStage.PioneerCamp"/> and reveal Fog radius 2.
    /// </summary>
    public bool TrySettle()
    {
        if (!Settler.IsAlive)
        {
            return false;
        }

        int index = Dimensions.ResolveAxialIndex(Settler.Position, out HexCoord canonicalPos);
        _settlements[index] = SettlementStage.PioneerCamp;
        Settler = new SettlerUnit(canonicalPos, 0, Settler.MaxMovementPoints, IsAlive: false);

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Upgrades an existing <see cref="SettlementStage.PioneerCamp"/> at <paramref name="tile"/>
    /// to a <see cref="SettlementStage.City"/> and expands its Fog vision radius to 3.
    /// </summary>
    public bool TryUpgradeCampToCity(HexCoord tile)
    {
        if (!Dimensions.TryResolveAxialIndex(tile, out int index, out _))
        {
            return false;
        }

        if (_settlements.GetValueOrDefault(index, SettlementStage.None) != SettlementStage.PioneerCamp)
        {
            return false;
        }

        _settlements[index] = SettlementStage.City;
        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Advances the turn counter, restores movement points for a living Settler,
    /// and maintains active settlement and unit vision in the Fog grid.
    /// </summary>
    public void EndTurn()
    {
        TurnNumber = checked(TurnNumber + 1);
        if (Settler.IsAlive)
        {
            Settler = Settler with { MovementPoints = Settler.MaxMovementPoints };
        }

        RefreshActiveVision();
    }

    private bool TryValidateMove(
        HexCoord target,
        out HexCoord canonicalTarget,
        out int targetIndex,
        out int moveCost)
    {
        canonicalTarget = default;
        targetIndex = -1;
        moveCost = 0;

        if (!Settler.IsAlive || !Dimensions.TryResolveAxialIndex(target, out targetIndex, out canonicalTarget))
        {
            return false;
        }

        if (canonicalTarget == Settler.Position)
        {
            return false;
        }

        if (!IsAdjacent(Settler.Position, canonicalTarget))
        {
            return false;
        }

        TerrainKind targetTerrain = _terrain[targetIndex];
        if (!targetTerrain.IsPassableByLandUnit())
        {
            return false;
        }

        moveCost = targetTerrain.GetMovementCost();
        return Settler.MovementPoints >= moveCost;
    }

    private bool IsAdjacent(HexCoord origin, HexCoord canonicalTarget)
    {
        if (canonicalTarget == origin)
        {
            return false;
        }

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (Dimensions.TryResolveNeighbor(origin, dir, out HexCoord neighbor) &&
                neighbor == canonicalTarget)
            {
                return true;
            }
        }

        return false;
    }

    private void RefreshActiveVision()
    {
        Fog.DimVisibleToExplored();

        foreach ((int tileIndex, SettlementStage stage) in _settlements)
        {
            int col = tileIndex % Dimensions.Width;
            int row = tileIndex / Dimensions.Width;
            HexCoord settlementCoord = HexCoord.FromOffset(col, row);
            int visionRadius = stage == SettlementStage.City
                ? CityVisionRadius
                : PioneerCampVisionRadius;
            Fog.RevealRadius(settlementCoord, visionRadius);
        }

        if (Settler.IsAlive)
        {
            Fog.RevealRadius(Settler.Position, SettlerVisionRadius);
        }
    }
}
