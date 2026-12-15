using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Units;

/// <summary>
/// Deterministic catalog of specifications for all ten planetary <see cref="UnitKind"/> archetypes.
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

    private static readonly UnitSpec ScoutSpec = new(
        kind: UnitKind.Scout,
        displayName: "Scout",
        maxMovementPoints: 6,
        maxActionPoints: 2,
        visionRadius: 4,
        combatStrength: 3,
        stealthLevel: 0,
        detectionLevel: 2,
        recruitmentCost: new ResourceYield(food: 2, materials: 3, credits: 6),
        primaryActionKind: UnitActionKind.SurveyArea,
        domain: UnitDomain.Land);

    private static readonly UnitSpec ExplorerShipSpec = new(
        kind: UnitKind.ExplorerShip,
        displayName: "Explorer Ship",
        maxMovementPoints: 6,
        maxActionPoints: 2,
        visionRadius: 3,
        combatStrength: 5,
        stealthLevel: 0,
        detectionLevel: 1,
        recruitmentCost: new ResourceYield(food: 2, materials: 8, credits: 10),
        primaryActionKind: UnitActionKind.ChartWaters,
        domain: UnitDomain.Naval);

    private static readonly UnitSpec EnvoySpec = new(
        kind: UnitKind.Envoy,
        displayName: "Envoy",
        maxMovementPoints: 5,
        maxActionPoints: 2,
        visionRadius: 3,
        combatStrength: 2,
        stealthLevel: 0,
        detectionLevel: 1,
        recruitmentCost: new ResourceYield(food: 4, materials: 2, credits: 14),
        primaryActionKind: UnitActionKind.DiplomaticMission,
        domain: UnitDomain.Land);

    private static readonly UnitSpec ReconAirshipSpec = new(
        kind: UnitKind.ReconAirship,
        displayName: "Recon Airship",
        maxMovementPoints: 7,
        maxActionPoints: 2,
        visionRadius: 5,
        combatStrength: 4,
        stealthLevel: 0,
        detectionLevel: 2,
        recruitmentCost: new ResourceYield(materials: 8, energy: 4, credits: 14),
        primaryActionKind: UnitActionKind.AerialRecon,
        domain: UnitDomain.Air);

    private static readonly UnitSpec[] SpecsByKind =
    [
        SettlerSpec,
        WarriorSpec,
        SecretAgentSpec,
        SecretPoliceSpec,
        BorderGuardSpec,
        RoadBuilderSpec,
        ScoutSpec,
        ExplorerShipSpec,
        EnvoySpec,
        ReconAirshipSpec,
    ];

    private static readonly UnitKind[] OrderedKinds =
    [
        UnitKind.Settler,
        UnitKind.Warrior,
        UnitKind.SecretAgent,
        UnitKind.SecretPolice,
        UnitKind.BorderGuard,
        UnitKind.RoadBuilder,
        UnitKind.Scout,
        UnitKind.ExplorerShip,
        UnitKind.Envoy,
        UnitKind.ReconAirship,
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

    /// <summary>Gets the operational <see cref="UnitDomain"/> for <paramref name="kind"/>.</summary>
    public static UnitDomain GetDomain(this UnitKind kind) => UnitCatalog.GetSpec(kind).Domain;

    /// <summary>
    /// Returns whether <paramref name="kind"/> is permitted to traverse foreign borders under <paramref name="regime"/>.
    /// </summary>
    public static bool CanCrossForeignBorders(this UnitKind kind, BorderCrossingRegime regime)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "UnitKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(regime))
        {
            throw new ArgumentOutOfRangeException(nameof(regime), regime, "BorderCrossingRegime must be a defined enum value.");
        }

        return kind switch
        {
            UnitKind.Envoy => regime is BorderCrossingRegime.Open or BorderCrossingRegime.Customs,
            UnitKind.ReconAirship => regime == BorderCrossingRegime.Open,
            _ => regime == BorderCrossingRegime.Open,
        };
    }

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
            UnitActionKind.SurveyArea => "Scout Survey",
            UnitActionKind.ChartWaters => "Chart Waters",
            UnitActionKind.DiplomaticMission => "Diplomatic Mission",
            UnitActionKind.AerialRecon => "Aerial Recon",
            _ => throw new ArgumentOutOfRangeException(nameof(actionKind), actionKind, "UnitActionKind must be a defined enum value."),
        };
}
