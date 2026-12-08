using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;

namespace Civitas.Core.Units;

/// <summary>
/// Deterministic catalog of specifications for all six planetary <see cref="UnitKind"/> archetypes.
/// </summary>
public static class UnitCatalog
{
    private static readonly UnitSpec SettlerSpec = new(
        kind: UnitKind.Settler,
        displayName: "Settler",
        maxMovementPoints: SettlerUnit.DefaultMaxMovementPoints,
        maxActionPoints: 1,
        visionRadius: PlanetTurnSession.SettlerVisionRadius,
        combatStrength: 0,
        stealthLevel: 0,
        detectionLevel: 0,
        recruitmentCost: new ResourceYield(food: 10, materials: 6, credits: 12),
        primaryActionKind: UnitActionKind.FoundSettlement);

    private static readonly UnitSpec WarriorSpec = new(
        kind: UnitKind.Warrior,
        displayName: "Warrior",
        maxMovementPoints: 4,
        maxActionPoints: 2,
        visionRadius: 2,
        combatStrength: 10,
        stealthLevel: 0,
        detectionLevel: 1,
        recruitmentCost: new ResourceYield(materials: 6, credits: 8),
        primaryActionKind: UnitActionKind.Attack);

    private static readonly UnitSpec SecretAgentSpec = new(
        kind: UnitKind.SecretAgent,
        displayName: "Secret Agent",
        maxMovementPoints: 5,
        maxActionPoints: 2,
        visionRadius: 3,
        combatStrength: 4,
        stealthLevel: 3,
        detectionLevel: 2,
        recruitmentCost: new ResourceYield(energy: 2, credits: 14),
        primaryActionKind: UnitActionKind.ReconEspionage);

    private static readonly UnitSpec SecretPoliceSpec = new(
        kind: UnitKind.SecretPolice,
        displayName: "Secret Police",
        maxMovementPoints: 4,
        maxActionPoints: 2,
        visionRadius: 2,
        combatStrength: 6,
        stealthLevel: 0,
        detectionLevel: 3,
        recruitmentCost: new ResourceYield(materials: 4, credits: 12),
        primaryActionKind: UnitActionKind.CounterIntelligence);

    private static readonly UnitSpec BorderGuardSpec = new(
        kind: UnitKind.BorderGuard,
        displayName: "Border Guard",
        maxMovementPoints: 3,
        maxActionPoints: 2,
        visionRadius: 2,
        combatStrength: 8,
        stealthLevel: 0,
        detectionLevel: 2,
        recruitmentCost: new ResourceYield(materials: 6, credits: 10),
        primaryActionKind: UnitActionKind.PatrolBorder);

    private static readonly UnitSpec RoadBuilderSpec = new(
        kind: UnitKind.RoadBuilder,
        displayName: "Road Builder",
        maxMovementPoints: 4,
        maxActionPoints: 2,
        visionRadius: 2,
        combatStrength: 1,
        stealthLevel: 0,
        detectionLevel: 0,
        recruitmentCost: new ResourceYield(materials: 5, credits: 6),
        primaryActionKind: UnitActionKind.BuildRoad);

    private static readonly UnitSpec[] SpecsByKind =
    [
        SettlerSpec,
        WarriorSpec,
        SecretAgentSpec,
        SecretPoliceSpec,
        BorderGuardSpec,
        RoadBuilderSpec,
    ];

    private static readonly UnitKind[] OrderedKinds =
    [
        UnitKind.Settler,
        UnitKind.Warrior,
        UnitKind.SecretAgent,
        UnitKind.SecretPolice,
        UnitKind.BorderGuard,
        UnitKind.RoadBuilder,
    ];

    /// <summary>Gets all planetary <see cref="UnitKind"/> values in canonical order.</summary>
    public static IReadOnlyList<UnitKind> AllKinds { get; } = Array.AsReadOnly(OrderedKinds);

    /// <summary>Gets all <see cref="UnitSpec"/> definitions in canonical <see cref="UnitKind"/> order.</summary>
    public static IReadOnlyList<UnitSpec> AllSpecs { get; } = Array.AsReadOnly(SpecsByKind);

    /// <summary>
    /// Returns the deterministic <see cref="UnitSpec"/> for <paramref name="kind"/>.
    /// </summary>
    public static UnitSpec GetSpec(UnitKind kind)
    {
        if (!TryGetSpec(kind, out UnitSpec? spec))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "UnitKind must be a defined enum value.");
        }

        return spec;
    }

    /// <summary>
    /// Attempts to retrieve the deterministic <see cref="UnitSpec"/> for <paramref name="kind"/>.
    /// </summary>
    public static bool TryGetSpec(UnitKind kind, [NotNullWhen(true)] out UnitSpec? spec)
    {
        int index = (int)kind;
        if ((uint)index < (uint)SpecsByKind.Length)
        {
            spec = SpecsByKind[index];
            return true;
        }

        spec = null;
        return false;
    }
}

/// <summary>
/// Convenience extension methods for <see cref="UnitKind"/> and <see cref="UnitActionKind"/>.
/// </summary>
public static class UnitKindExtensions
{
    /// <summary>Gets the catalog <see cref="UnitSpec"/> for <paramref name="kind"/>.</summary>
    public static UnitSpec GetSpec(this UnitKind kind) => UnitCatalog.GetSpec(kind);

    /// <summary>Gets the human-readable display name for <paramref name="kind"/>.</summary>
    public static string GetDisplayName(this UnitKind kind) => UnitCatalog.GetSpec(kind).DisplayName;

    /// <summary>Gets the primary specialized action for <paramref name="kind"/>.</summary>
    public static UnitActionKind GetPrimaryAction(this UnitKind kind) => UnitCatalog.GetSpec(kind).PrimaryActionKind;

    /// <summary>Gets the strategic resource recruitment cost for <paramref name="kind"/>.</summary>
    public static ResourceYield GetRecruitmentCost(this UnitKind kind) => UnitCatalog.GetSpec(kind).RecruitmentCost;

    /// <summary>Gets a human-readable label for <paramref name="actionKind"/>.</summary>
    public static string GetDisplayName(this UnitActionKind actionKind) =>
        actionKind switch
        {
            UnitActionKind.FoundSettlement => "Found Settlement",
            UnitActionKind.Attack => "Attack",
            UnitActionKind.Fortify => "Fortify",
            UnitActionKind.ReconEspionage => "Recon Espionage",
            UnitActionKind.CounterIntelligence => "Counter-Intelligence",
            UnitActionKind.PatrolBorder => "Patrol Border",
            UnitActionKind.BuildRoad => "Build Road",
            UnitActionKind.Terraform => "Terraform",
            UnitActionKind.BuildImprovement => "Build Improvement",
            _ => throw new ArgumentOutOfRangeException(nameof(actionKind), actionKind, "UnitActionKind must be a defined enum value."),
        };
}
