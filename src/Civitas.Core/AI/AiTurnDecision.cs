using Civitas.Core.World;

namespace Civitas.Core.AI;

/// <summary>
/// Immutable, strongly typed utility decision emitted by a planner or <see cref="DeterministicAiEngine"/>
/// across planetary or space <see cref="MapScale"/> theaters.
/// </summary>
public sealed record AiTurnDecision
{
    /// <summary>
    /// Initializes a validated <see cref="AiTurnDecision"/>.
    /// </summary>
    public AiTurnDecision(
        int utilityScore,
        AiActionKind actionKind,
        MapScale scale,
        HexCoord? targetCoord = null,
        string? targetCivId = null,
        BorderCrossingRegime? targetCrossingRegime = null,
        DiplomaticStance? targetStance = null,
        BorderTileKind? targetBorderKind = null,
        string reason = "")
    {
        if (!Enum.IsDefined(actionKind))
        {
            throw new ArgumentOutOfRangeException(nameof(actionKind), actionKind, "AiActionKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(scale))
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "MapScale must be a defined enum value.");
        }

        if (targetCrossingRegime.HasValue && !Enum.IsDefined(targetCrossingRegime.Value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetCrossingRegime),
                targetCrossingRegime,
                "BorderCrossingRegime must be a defined enum value.");
        }

        if (targetStance.HasValue && !Enum.IsDefined(targetStance.Value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetStance),
                targetStance,
                "DiplomaticStance must be a defined enum value.");
        }

        if (targetBorderKind.HasValue && !Enum.IsDefined(targetBorderKind.Value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetBorderKind),
                targetBorderKind,
                "BorderTileKind must be a defined enum value.");
        }

        ArgumentNullException.ThrowIfNull(reason);

        UtilityScore = utilityScore;
        ActionKind = actionKind;
        Scale = scale;
        TargetCoord = targetCoord;
        TargetCivId = targetCivId;
        TargetCrossingRegime = targetCrossingRegime;
        TargetStance = targetStance;
        TargetBorderKind = targetBorderKind;
        Reason = reason;
    }

    /// <summary>Gets the deterministic utility score computed for this candidate action.</summary>
    public int UtilityScore { get; }

    /// <summary>Gets the selected <see cref="AiActionKind"/>.</summary>
    public AiActionKind ActionKind { get; }

    /// <summary>Gets the <see cref="MapScale"/> theater in which this decision applies.</summary>
    public MapScale Scale { get; }

    /// <summary>Gets the target hex coordinate, if applicable.</summary>
    public HexCoord? TargetCoord { get; }

    /// <summary>Gets the target counterparty civilization identifier, if applicable.</summary>
    public string? TargetCivId { get; }

    /// <summary>Gets the proposed <see cref="BorderCrossingRegime"/>, if applicable.</summary>
    public BorderCrossingRegime? TargetCrossingRegime { get; }

    /// <summary>Gets the proposed <see cref="DiplomaticStance"/>, if applicable.</summary>
    public DiplomaticStance? TargetStance { get; }

    /// <summary>Gets the proposed <see cref="BorderTileKind"/>, if applicable.</summary>
    public BorderTileKind? TargetBorderKind { get; }

    /// <summary>Gets the human-readable deterministic explanation for this decision.</summary>
    public string Reason { get; }

    /// <summary>
    /// Creates a fallback <see cref="AiActionKind.Hold"/> decision for <paramref name="scale"/>.
    /// </summary>
    public static AiTurnDecision Hold(MapScale scale, string reason = "No beneficial action available.") =>
        new(0, AiActionKind.Hold, scale, reason: reason);
}
