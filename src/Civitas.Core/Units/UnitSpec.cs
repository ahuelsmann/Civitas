using Civitas.Core.Catalogs;
using Civitas.Core.Economy;

namespace Civitas.Core.Units;

/// <summary>
/// Immutable capability and recruitment cost specification for a <see cref="UnitKind"/>.
/// </summary>
public sealed record UnitSpec
{
    /// <summary>
    /// Initializes a validated <see cref="UnitSpec"/>.
    /// </summary>
    public UnitSpec(
        UnitKind kind,
        string displayName,
        int maxMovementPoints,
        int maxActionPoints,
        int visionRadius,
        int combatStrength,
        int stealthLevel,
        int detectionLevel,
        ResourceYield recruitmentCost,
        UnitActionKind primaryActionKind,
        UnitDomain domain = UnitDomain.Land)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "UnitKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(domain))
        {
            throw new ArgumentOutOfRangeException(nameof(domain), domain, "UnitDomain must be a defined enum value.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxMovementPoints, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxActionPoints, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(visionRadius);
        ArgumentOutOfRangeException.ThrowIfNegative(combatStrength);
        ArgumentOutOfRangeException.ThrowIfNegative(stealthLevel);
        ArgumentOutOfRangeException.ThrowIfNegative(detectionLevel);

        if (!Enum.IsDefined(primaryActionKind))
        {
            throw new ArgumentOutOfRangeException(
                nameof(primaryActionKind),
                primaryActionKind,
                "UnitActionKind must be a defined enum value.");
        }

        Kind = kind;
        DisplayName = displayName;
        MaxMovementPoints = maxMovementPoints;
        MaxActionPoints = maxActionPoints;
        VisionRadius = visionRadius;
        CombatStrength = combatStrength;
        StealthLevel = stealthLevel;
        DetectionLevel = detectionLevel;
        RecruitmentCost = recruitmentCost;
        PrimaryActionKind = primaryActionKind;
        Domain = domain;
    }

    /// <summary>Gets the unit archetype.</summary>
    public UnitKind Kind { get; }

    /// <summary>Gets the human-readable display name.</summary>
    public string DisplayName { get; }

    /// <summary>Gets the maximum movement points restored each turn.</summary>
    public int MaxMovementPoints { get; }

    /// <summary>Gets the maximum action points restored each turn.</summary>
    public int MaxActionPoints { get; }

    /// <summary>Gets the base Fog-of-War vision radius.</summary>
    public int VisionRadius { get; }

    /// <summary>Gets the base deterministic combat strength.</summary>
    public int CombatStrength { get; }

    /// <summary>Gets the stealth rating (greater than zero indicates covert starting state).</summary>
    public int StealthLevel { get; }

    /// <summary>Gets the counter-intelligence detection rating.</summary>
    public int DetectionLevel { get; }

    /// <summary>Gets the strategic resource cost to recruit this unit.</summary>
    public ResourceYield RecruitmentCost { get; }

    /// <summary>Gets the primary specialized action associated with this unit archetype.</summary>
    public UnitActionKind PrimaryActionKind { get; }

    /// <summary>Gets the operational movement domain for this unit archetype.</summary>
    public UnitDomain Domain { get; }
}
