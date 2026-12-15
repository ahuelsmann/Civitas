using Civitas.Core.AI;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Units;

/// <summary>
/// Immutable outcome of executing a specialized <see cref="UnitActionKind"/> via <see cref="PlanetaryUnitActionResolver"/>.
/// </summary>
public sealed record UnitActionResult
{
    /// <summary>
    /// Initializes a <see cref="UnitActionResult"/>.
    /// </summary>
    public UnitActionResult(
        bool succeeded,
        UnitActionKind actionKind,
        int unitId,
        HexCoord targetCoord,
        int actionPointsSpent,
        string summary,
        int damageDealt = 0,
        int counterDamageTaken = 0,
        bool targetDefeated = false,
        int exposedUnitCount = 0,
        int revealedTileCount = 0,
        bool roadBuilt = false,
        bool borderPatrolled = false,
        bool settlementFounded = false,
        bool terrainTransformed = false,
        bool improvementBuilt = false,
        TerrainKind? resultingTerrain = null,
        TileImprovementKind builtImprovementKind = TileImprovementKind.None,
        bool diplomaticMissionCompleted = false,
        int diplomaticCreditsGained = 0,
        int revealedRadius = 0,
        string? diplomaticRivalName = null,
        int diplomaticRelationDelta = 0,
        DiplomaticStance? diplomaticNewStance = null)
    {
        if (!Enum.IsDefined(actionKind))
        {
            throw new ArgumentOutOfRangeException(nameof(actionKind), actionKind, "UnitActionKind must be a defined enum value.");
        }

        if (resultingTerrain.HasValue && !Enum.IsDefined(resultingTerrain.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(resultingTerrain), resultingTerrain, "TerrainKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(builtImprovementKind))
        {
            throw new ArgumentOutOfRangeException(nameof(builtImprovementKind), builtImprovementKind, "TileImprovementKind must be a defined enum value.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(unitId);
        ArgumentOutOfRangeException.ThrowIfNegative(actionPointsSpent);
        ArgumentException.ThrowIfNullOrWhiteSpace(summary);
        ArgumentOutOfRangeException.ThrowIfNegative(damageDealt);
        ArgumentOutOfRangeException.ThrowIfNegative(counterDamageTaken);
        ArgumentOutOfRangeException.ThrowIfNegative(exposedUnitCount);
        ArgumentOutOfRangeException.ThrowIfNegative(revealedTileCount);
        if (diplomaticNewStance.HasValue && !Enum.IsDefined(diplomaticNewStance.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(diplomaticNewStance), diplomaticNewStance, "DiplomaticStance must be a defined enum value.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(revealedRadius);
        ArgumentOutOfRangeException.ThrowIfNegative(diplomaticCreditsGained);

        Succeeded = succeeded;
        ActionKind = actionKind;
        UnitId = unitId;
        TargetCoord = targetCoord;
        ActionPointsSpent = actionPointsSpent;
        Summary = summary;
        DamageDealt = damageDealt;
        CounterDamageTaken = counterDamageTaken;
        TargetDefeated = targetDefeated;
        ExposedUnitCount = exposedUnitCount;
        RevealedTileCount = revealedTileCount;
        RoadBuilt = roadBuilt;
        BorderPatrolled = borderPatrolled;
        SettlementFounded = settlementFounded;
        TerrainTransformed = terrainTransformed;
        ImprovementBuilt = improvementBuilt;
        ResultingTerrain = resultingTerrain;
        BuiltImprovementKind = builtImprovementKind;
        DiplomaticMissionCompleted = diplomaticMissionCompleted;
        DiplomaticCreditsGained = diplomaticCreditsGained;
        RevealedRadius = revealedRadius;
        DiplomaticRivalName = diplomaticRivalName;
        DiplomaticRelationDelta = diplomaticRelationDelta;
        DiplomaticNewStance = diplomaticNewStance;
    }

    /// <summary>Gets whether the action met all preconditions and executed.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the action kind attempted.</summary>
    public UnitActionKind ActionKind { get; }

    /// <summary>Gets the acting unit ID.</summary>
    public int UnitId { get; }

    /// <summary>Gets the canonical target coordinate (or unit coordinate for self-targeted actions).</summary>
    public HexCoord TargetCoord { get; }

    /// <summary>Gets the action points deducted (0 on failure).</summary>
    public int ActionPointsSpent { get; }

    /// <summary>Gets a human-readable summary of the action result.</summary>
    public string Summary { get; }

    /// <summary>Gets damage dealt to an attacked hostile unit or outpost.</summary>
    public int DamageDealt { get; }

    /// <summary>Gets counter-damage taken by the attacking unit.</summary>
    public int CounterDamageTaken { get; }

    /// <summary>Gets whether an attacked hostile unit or outpost was defeated.</summary>
    public bool TargetDefeated { get; }

    /// <summary>Gets the count of stealthed hostile agents exposed by counter-intelligence.</summary>
    public int ExposedUnitCount { get; }

    /// <summary>Gets the count of tiles revealed to active visibility by espionage reconnaissance.</summary>
    public int RevealedTileCount { get; }

    /// <summary>Gets whether a planetary road tile was constructed.</summary>
    public bool RoadBuilt { get; }

    /// <summary>Gets whether a border tile was established or reinforced.</summary>
    public bool BorderPatrolled { get; }

    /// <summary>Gets whether a new Pioneer Camp settlement was founded.</summary>
    public bool SettlementFounded { get; }

    /// <summary>Gets whether the target tile's terrain was transformed.</summary>
    public bool TerrainTransformed { get; }

    /// <summary>Gets whether a planetary tile improvement was constructed.</summary>
    public bool ImprovementBuilt { get; }

    /// <summary>Gets the resulting <see cref="TerrainKind"/> after a successful terraforming action, if any.</summary>
    public TerrainKind? ResultingTerrain { get; }

    /// <summary>Gets the constructed <see cref="TileImprovementKind"/> after a successful build-improvement action, or <see cref="TileImprovementKind.None"/>.</summary>
    public TileImprovementKind BuiltImprovementKind { get; }

    /// <summary>Gets whether a peaceful diplomatic mission was completed.</summary>
    public bool DiplomaticMissionCompleted { get; }

    /// <summary>Gets Credits earned from a diplomatic trade mission.</summary>
    public int DiplomaticCreditsGained { get; }

    /// <summary>Gets the reveal radius used by reconnaissance actions, or 0 when not applicable.</summary>
    public int RevealedRadius { get; }

    /// <summary>Gets the rival polity name contacted by a diplomatic mission, if any.</summary>
    public string? DiplomaticRivalName { get; }

    /// <summary>Gets the bilateral relation delta applied by a diplomatic mission.</summary>
    public int DiplomaticRelationDelta { get; }

    /// <summary>Gets the resulting diplomatic stance after a diplomatic mission, if any.</summary>
    public DiplomaticStance? DiplomaticNewStance { get; }

    /// <summary>Creates a failed <see cref="UnitActionResult"/> spending zero action points.</summary>
    public static UnitActionResult Failure(UnitActionKind actionKind, int unitId, HexCoord targetCoord, string summary) =>
        new(
            succeeded: false,
            actionKind: actionKind,
            unitId: unitId,
            targetCoord: targetCoord,
            actionPointsSpent: 0,
            summary: summary);
}
