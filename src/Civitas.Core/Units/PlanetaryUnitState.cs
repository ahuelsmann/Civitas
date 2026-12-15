using Civitas.Core.Catalogs;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Units;

/// <summary>
/// Stateful planetary unit instance tracking location, movement points, action points,
/// health, fortification, and stealth state.
/// </summary>
public sealed class PlanetaryUnitState
{
    /// <summary>Default civilization identifier assigned to player-controlled planetary units.</summary>
    public const string DefaultPlayerCivId = "player-terran-pioneers";

    /// <summary>Maximum hit points for any planetary unit.</summary>
    public const int MaxHealth = 100;

    /// <summary>
    /// Initializes a validated <see cref="PlanetaryUnitState"/> from its <see cref="UnitCatalog"/> specification.
    /// </summary>
    public PlanetaryUnitState(
        int id,
        UnitKind kind,
        HexCoord position,
        string ownerCivId = DefaultPlayerCivId,
        int? movementPoints = null,
        int? maxMovementPoints = null,
        int? actionPoints = null,
        int? maxActionPoints = null,
        int? health = null,
        bool isFortified = false,
        bool? isStealthed = null,
        int? visionRadius = null,
        int? maxHealth = null,
        string? catalogUnitId = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(id, 1);
        UnitSpec spec = UnitCatalog.GetSpec(kind);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerCivId);

        int resolvedMaxMp = maxMovementPoints ?? spec.MaxMovementPoints;
        ArgumentOutOfRangeException.ThrowIfLessThan(resolvedMaxMp, 1);

        int resolvedMp = movementPoints ?? resolvedMaxMp;
        ArgumentOutOfRangeException.ThrowIfNegative(resolvedMp);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(resolvedMp, resolvedMaxMp);

        int resolvedMaxAp = maxActionPoints ?? spec.MaxActionPoints;
        ArgumentOutOfRangeException.ThrowIfLessThan(resolvedMaxAp, 1);

        int resolvedAp = actionPoints ?? resolvedMaxAp;
        ArgumentOutOfRangeException.ThrowIfNegative(resolvedAp);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(resolvedAp, resolvedMaxAp);

        int resolvedMaxHealth = maxHealth ?? MaxHealth;
        ArgumentOutOfRangeException.ThrowIfLessThan(resolvedMaxHealth, 1);

        int resolvedHealth = health ?? resolvedMaxHealth;
        ArgumentOutOfRangeException.ThrowIfNegative(resolvedHealth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(resolvedHealth, resolvedMaxHealth);

        int resolvedVision = visionRadius ?? spec.VisionRadius;
        ArgumentOutOfRangeException.ThrowIfNegative(resolvedVision);

        Id = id;
        Kind = kind;
        OwnerCivId = ownerCivId;
        Position = position;
        MovementPoints = resolvedMp;
        MaxMovementPoints = resolvedMaxMp;
        ActionPoints = resolvedAp;
        MaxActionPoints = resolvedMaxAp;
        MaxUnitHealth = resolvedMaxHealth;
        Health = resolvedHealth;
        IsFortified = resolvedHealth > 0 && isFortified;
        IsStealthed = resolvedHealth > 0 && (isStealthed ?? spec.StealthLevel > 0);
        VisionRadius = resolvedVision;
        CatalogUnitId = string.IsNullOrWhiteSpace(catalogUnitId) ? null : catalogUnitId;
    }

    /// <summary>Gets the unique unit identifier within the planetary session.</summary>
    public int Id { get; }

    /// <summary>Gets the optional catalog <see cref="UnitDefinition.Id"/> used to recruit this unit variant.</summary>
    public string? CatalogUnitId { get; }

    /// <summary>Gets the specialized unit archetype.</summary>
    public UnitKind Kind { get; }

    /// <summary>Gets the owning civilization identifier.</summary>
    public string OwnerCivId { get; }

    /// <summary>Gets the canonical axial hex coordinate currently occupied by this unit.</summary>
    public HexCoord Position { get; private set; }

    /// <summary>Gets the remaining movement points in the current turn.</summary>
    public int MovementPoints { get; private set; }

    /// <summary>Gets the maximum movement points restored each turn.</summary>
    public int MaxMovementPoints { get; }

    /// <summary>Gets the remaining action points in the current turn.</summary>
    public int ActionPoints { get; private set; }

    /// <summary>Gets the maximum action points restored each turn.</summary>
    public int MaxActionPoints { get; }

    /// <summary>Gets the unit's current health in the range <c>[0, MaxUnitHealth]</c>.</summary>
    public int Health { get; private set; }

    /// <summary>Gets this unit's maximum health (catalog override or <see cref="MaxHealth"/>).</summary>
    public int MaxUnitHealth { get; }

    /// <summary>Gets whether the unit is alive (<c>Health &gt; 0</c>).</summary>
    public bool IsAlive => Health > 0;

    /// <summary>Gets whether the unit is currently fortified in defensive positions.</summary>
    public bool IsFortified { get; private set; }

    /// <summary>Gets whether the unit is currently hidden from hostile normal vision.</summary>
    public bool IsStealthed { get; private set; }

    /// <summary>Gets the Fog-of-War vision radius for this unit.</summary>
    public int VisionRadius { get; }

    /// <summary>Gets whether the next contiguous step onto a road tile is discounted to <c>0</c> MP.</summary>
    public bool HasRoadStrideBonus { get; private set; }

    /// <summary>Gets the active border patrol defense bonus granted on the current tile.</summary>
    public int BorderDefenseBonus { get; private set; }

    /// <summary>Gets the immutable catalog specification for <see cref="Kind"/>.</summary>
    public UnitSpec Spec => UnitCatalog.GetSpec(Kind);

    /// <summary>
    /// Atomically validates and moves this unit step-by-step along <paramref name="steps"/>,
    /// applying terrain movement costs, half-cost road stride bonuses, and optional Fog revelation.
    /// </summary>
    public bool MoveAlongPath(
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        IReadOnlyList<HexCoord> steps,
        IReadOnlySet<HexCoord>? roadTiles = null,
        FogGrid? fog = null,
        IGameContentCatalog? contentCatalog = null,
        Func<HexCoord, bool>? canEnterTile = null)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(steps);

        if (terrain.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} terrain tiles for {dimensions.Width}x{dimensions.Height} map, got {terrain.Length}.",
                nameof(terrain));
        }

        if (!IsAlive || steps.Count == 0)
        {
            return false;
        }

        var resolvedSteps = new (HexCoord Coord, int Cost, bool NextStrideReady)[steps.Count];
        HexCoord previous = Position;
        UnitDomain domain = Spec.Domain;
        int totalCost = 0;
        bool strideReady = domain == UnitDomain.Land && HasRoadStrideBonus;

        for (int i = 0; i < steps.Count; i++)
        {
            if (!dimensions.TryResolveAxialIndex(steps[i], out int stepIndex, out HexCoord canonicalStep))
            {
                return false;
            }

            if (!PlanetTurnSession.AreAdjacent(dimensions, previous, canonicalStep))
            {
                return false;
            }

            TerrainKind stepTerrain = terrain[stepIndex];
            if (!GameContentCatalog.IsTerrainPassableForUnit(contentCatalog, domain, stepTerrain) ||
                (canEnterTile is not null && !canEnterTile(canonicalStep)))
            {
                return false;
            }

            bool isRoad = domain == UnitDomain.Land && roadTiles is not null && roadTiles.Contains(canonicalStep);
            int rawCost = GameContentCatalog.GetTerrainMovementCostForUnit(contentCatalog, domain, stepTerrain);
            int stepCost;
            if (isRoad && strideReady)
            {
                stepCost = 0;
                strideReady = false;
            }
            else if (isRoad)
            {
                stepCost = rawCost;
                strideReady = true;
            }
            else
            {
                stepCost = rawCost;
                strideReady = false;
            }

            if (stepCost > MovementPoints - totalCost)
            {
                return false;
            }

            totalCost += stepCost;

            resolvedSteps[i] = (canonicalStep, stepCost, strideReady);
            previous = canonicalStep;
        }

        for (int i = 0; i < resolvedSteps.Length; i++)
        {
            (HexCoord stepCoord, int stepCost, bool nextStrideReady) = resolvedSteps[i];
            Position = stepCoord;
            MovementPoints -= stepCost;
            HasRoadStrideBonus = nextStrideReady;
            IsFortified = false;
            BorderDefenseBonus = 0;
            fog?.RevealRadius(stepCoord, VisionRadius);
        }

        return true;
    }

    /// <summary>
    /// Attempts to spend <paramref name="cost"/> action points from <see cref="ActionPoints"/>,
    /// returning <see langword="false"/> without mutating state if the unit is dead or lacks sufficient AP.
    /// </summary>
    public bool TryConsumeActionPoint(int cost)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cost);

        if (!IsAlive || ActionPoints < cost)
        {
            return false;
        }

        ActionPoints -= cost;
        return true;
    }

    /// <summary>
    /// Restores full <see cref="MovementPoints"/> and <see cref="ActionPoints"/> at the start of a new turn
    /// when the unit is alive, and clears transient road stride state.
    /// </summary>
    public void ResetTurnPoints()
    {
        HasRoadStrideBonus = false;
        if (!IsAlive)
        {
            MovementPoints = 0;
            ActionPoints = 0;
            return;
        }

        MovementPoints = MaxMovementPoints;
        ActionPoints = MaxActionPoints;
    }

    internal void ApplyDamage(int damage)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        if (!IsAlive)
        {
            return;
        }

        Health = Math.Max(0, Health - damage);
        if (!IsAlive)
        {
            MovementPoints = 0;
            ActionPoints = 0;
            IsFortified = false;
            IsStealthed = false;
            HasRoadStrideBonus = false;
            BorderDefenseBonus = 0;
        }
    }

    internal void SetFortified(bool fortified)
    {
        if (IsAlive)
        {
            IsFortified = fortified;
        }
    }

    internal void SetStealthed(bool stealthed)
    {
        if (IsAlive)
        {
            IsStealthed = stealthed;
        }
    }

    internal void SetBorderDefenseBonus(int bonus)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bonus);
        if (IsAlive)
        {
            BorderDefenseBonus = bonus;
        }
    }

    internal PlanetaryUnitState CloneForUndoSnapshot()
    {
        var copy = new PlanetaryUnitState(
            Id,
            Kind,
            Position,
            OwnerCivId,
            MovementPoints,
            MaxMovementPoints,
            ActionPoints,
            MaxActionPoints,
            Health,
            IsFortified,
            IsStealthed,
            VisionRadius,
            MaxUnitHealth,
            CatalogUnitId);
        copy.RestoreTransientState(HasRoadStrideBonus, BorderDefenseBonus);
        return copy;
    }

    internal void RestoreTransientState(bool hasRoadStrideBonus, int borderDefenseBonus)
    {
        HasRoadStrideBonus = hasRoadStrideBonus;
        BorderDefenseBonus = borderDefenseBonus;
    }

    internal void ConsumeForSettlement()
    {
        Health = 0;
        MovementPoints = 0;
        ActionPoints = 0;
        IsFortified = false;
        IsStealthed = false;
        HasRoadStrideBonus = false;
        BorderDefenseBonus = 0;
    }
}
