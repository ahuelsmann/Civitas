namespace Civitas.Core.AI;

/// <summary>
/// Immutable, deterministic bilateral relation record tracking numeric standing (<c>-100..+100</c>)
/// and impersonal <see cref="DiplomaticStance"/> toward another civilization.
/// </summary>
public readonly record struct DiplomaticRelation
{
    /// <summary>
    /// Minimum permitted bilateral relation score.
    /// </summary>
    public const int MinScore = -100;

    /// <summary>
    /// Maximum permitted bilateral relation score.
    /// </summary>
    public const int MaxScore = 100;

    /// <summary>
    /// Initializes a validated <see cref="DiplomaticRelation"/>.
    /// </summary>
    public DiplomaticRelation(
        string targetCivilizationId,
        int relationScore = 0,
        DiplomaticStance stance = DiplomaticStance.Neutral,
        int lastUpdatedTurn = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetCivilizationId);
        if (!Enum.IsDefined(stance))
        {
            throw new ArgumentOutOfRangeException(nameof(stance), stance, "DiplomaticStance must be a defined enum value.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(lastUpdatedTurn, 0);

        TargetCivilizationId = targetCivilizationId;
        RelationScore = Math.Clamp(relationScore, MinScore, MaxScore);
        Stance = stance;
        LastUpdatedTurn = lastUpdatedTurn;
    }

    /// <summary>Gets the identifier of the counterparty civilization.</summary>
    public string TargetCivilizationId { get; }

    /// <summary>Gets the clamped bilateral standing score in <c>[-100, +100]</c>.</summary>
    public int RelationScore { get; }

    /// <summary>Gets the active impersonal diplomatic stance.</summary>
    public DiplomaticStance Stance { get; }

    /// <summary>Gets the turn number when this relation was last evaluated or updated.</summary>
    public int LastUpdatedTurn { get; }

    /// <summary>
    /// Returns a new <see cref="DiplomaticRelation"/> with <paramref name="delta"/> applied and
    /// <see cref="Stance"/> deterministically transitioned according to <paramref name="actorStrategy"/>.
    /// </summary>
    public DiplomaticRelation WithAdjustedScore(
        int delta,
        int turnNumber,
        AiStrategyProfile actorStrategy)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 0);

        int nextScore = Math.Clamp(checked(RelationScore + delta), MinScore, MaxScore);
        DiplomaticStance nextStance = EvaluateStanceTransition(nextScore, actorStrategy);
        return new DiplomaticRelation(TargetCivilizationId, nextScore, nextStance, turnNumber);
    }

    /// <summary>
    /// Returns a copy of this relation with an explicit <paramref name="stance"/> at <paramref name="turnNumber"/>.
    /// </summary>
    public DiplomaticRelation WithStance(DiplomaticStance stance, int turnNumber) =>
        new(TargetCivilizationId, RelationScore, stance, turnNumber);

    /// <summary>
    /// Computes the deterministic <see cref="DiplomaticStance"/> corresponding to <paramref name="score"/>
    /// under <paramref name="actorStrategy"/>.
    /// </summary>
    public static DiplomaticStance EvaluateStanceTransition(int score, AiStrategyProfile actorStrategy)
    {
        if (!Enum.IsDefined(actorStrategy))
        {
            throw new ArgumentOutOfRangeException(nameof(actorStrategy), actorStrategy, "AiStrategyProfile must be a defined enum value.");
        }

        int warThreshold = actorStrategy == AiStrategyProfile.Expansionist ? -55 : -65;
        int embargoThreshold = actorStrategy == AiStrategyProfile.Fortress ? -20 : -25;
        int tradeThreshold = actorStrategy == AiStrategyProfile.Mercantile ? 15 : 20;
        int allianceThreshold = actorStrategy is AiStrategyProfile.Mercantile or AiStrategyProfile.Scientific ? 55 : 60;

        if (score <= warThreshold)
        {
            return DiplomaticStance.War;
        }

        if (score <= embargoThreshold)
        {
            return DiplomaticStance.Embargo;
        }

        if (score >= allianceThreshold)
        {
            return DiplomaticStance.Alliance;
        }

        if (score >= tradeThreshold)
        {
            return DiplomaticStance.OpenTrade;
        }

        return DiplomaticStance.Neutral;
    }
}
