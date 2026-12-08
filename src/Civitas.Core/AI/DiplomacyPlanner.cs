using Civitas.Core.World;

namespace Civitas.Core.AI;

/// <summary>
/// Modular planner #4: evaluates impersonal state diplomacy across contacted and Fog-observed polities
/// using border proximity, crossing tariffs/regimes, and <see cref="AiStrategyProfile"/> alignment.
/// </summary>
public static class DiplomacyPlanner
{
    /// <summary>
    /// Evaluates diplomatic relation shifts and stance proposals on <see cref="MapScale.Planet"/>.
    /// </summary>
    public static IReadOnlyList<AiTurnDecision> PlanPlanet(FogFilteredPlanetView view, int turnNumber)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);

        RivalNationState rival = view.Rival;
        IReadOnlyList<ObservedPolityPresence> observed = view.ObservedPolities;
        if (observed.Count == 0)
        {
            return [];
        }

        AiUtilityWeights weights = rival.Strategy.GetUtilityWeights();
        var candidates = new List<AiTurnDecision>(observed.Count);

        foreach (ObservedPolityPresence counterparty in observed)
        {
            int minProximity = ComputeMinPlanetProximity(view, rival, counterparty);
            AiTurnDecision? decision = EvaluateCounterparty(
                rival,
                weights,
                counterparty,
                minProximity,
                MapScale.Planet,
                turnNumber);

            if (decision is not null)
            {
                candidates.Add(decision);
            }
        }

        return candidates;
    }

    /// <summary>
    /// Evaluates diplomatic relation shifts and stance proposals on <see cref="MapScale.StarSystem"/>
    /// or <see cref="MapScale.Galaxy"/>.
    /// </summary>
    public static IReadOnlyList<AiTurnDecision> PlanSpace(FogFilteredSpaceView view, int turnNumber)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);

        RivalNationState rival = view.Rival;
        if (!rival.HasSpaceport || view.ObservedPolities.Count == 0)
        {
            return [];
        }

        AiUtilityWeights weights = rival.Strategy.GetUtilityWeights();
        var candidates = new List<AiTurnDecision>(view.ObservedPolities.Count);

        foreach (ObservedPolityPresence counterparty in view.ObservedPolities)
        {
            AiTurnDecision? decision = EvaluateCounterparty(
                rival,
                weights,
                counterparty,
                minProximity: 6,
                view.Scale,
                turnNumber);

            if (decision is not null)
            {
                candidates.Add(decision);
            }
        }

        return candidates;
    }

    private static AiTurnDecision? EvaluateCounterparty(
        RivalNationState rival,
        AiUtilityWeights weights,
        ObservedPolityPresence counterparty,
        int minProximity,
        MapScale scale,
        int turnNumber)
    {
        bool isFirstContact = !rival.Diplomacy.TryGetValue(counterparty.CivilizationId, out DiplomaticRelation current);
        if (isFirstContact)
        {
            current = new DiplomaticRelation(counterparty.CivilizationId, relationScore: 0, DiplomaticStance.Neutral, turnNumber);
        }

        int totalDelta = ComputeRelationDelta(
            counterparty.ObservedCrossingRegime,
            rival.Strategy,
            minProximity);
        DiplomaticRelation next = current.WithAdjustedScore(totalDelta, turnNumber, rival.Strategy);
        bool stanceChanged = next.Stance != current.Stance;

        if (!isFirstContact &&
            !stanceChanged &&
            (next.RelationScore == current.RelationScore ||
             current.LastUpdatedTurn == turnNumber ||
             Math.Abs(totalDelta) < 2))
        {
            return null;
        }

        BorderCrossingRegime preferredCrossing = rival.Strategy.GetPreferredCrossingRegime(next.Stance);
        int utilityScore;
        if (next.Stance is DiplomaticStance.OpenTrade or DiplomaticStance.Alliance)
        {
            utilityScore = checked((weights.DiplomacyTradeWeight * 4) + (stanceChanged ? 22 : 8) + (isFirstContact ? 10 : 0));
        }
        else if (next.Stance is DiplomaticStance.Embargo or DiplomaticStance.War)
        {
            utilityScore = checked((weights.AggressionWeight * 4) + (weights.DefenseWeight * 2) + (stanceChanged ? 24 : 8));
        }
        else
        {
            utilityScore = checked((weights.DiplomacyTradeWeight * 2) + Math.Abs(totalDelta) + (isFirstContact ? 14 : 0));
        }

        return new AiTurnDecision(
            utilityScore: utilityScore,
            actionKind: AiActionKind.ProposeDiplomacy,
            scale: scale,
            targetCivId: counterparty.CivilizationId,
            targetCrossingRegime: preferredCrossing,
            targetStance: next.Stance,
            reason: $"Adjust state relation with {counterparty.CivilizationId} ({current.RelationScore} -> {next.RelationScore}, {next.Stance.GetDisplayName()}).");
    }

    internal static int ComputeMinPlanetProximity(
        FogFilteredPlanetView view,
        RivalNationState rival,
        ObservedPolityPresence counterparty)
    {
        var ownCoords = new List<HexCoord>(rival.CampPositions.Count + rival.CityPositions.Count + 1);
        ownCoords.AddRange(rival.CampPositions);
        ownCoords.AddRange(rival.CityPositions);
        if (rival.Settler.IsAlive)
        {
            ownCoords.Add(rival.Settler.Position);
        }

        var foreignCoords = new List<HexCoord>(counterparty.RevealedSettlementCoords.Count + 1);
        foreignCoords.AddRange(counterparty.RevealedSettlementCoords);
        if (counterparty.VisibleUnitCoord.HasValue)
        {
            foreignCoords.Add(counterparty.VisibleUnitCoord.Value);
        }

        int minDist = int.MaxValue;
        foreach (HexCoord own in ownCoords)
        {
            foreach (HexCoord foreign in foreignCoords)
            {
                minDist = Math.Min(minDist, view.GetWrappedDistance(own, foreign));
            }
        }

        return minDist;
    }

    internal static int ComputeRelationDelta(
        BorderCrossingRegime observedCrossingRegime,
        AiStrategyProfile strategy,
        int minProximity)
    {
        int regimeDelta = observedCrossingRegime switch
        {
            BorderCrossingRegime.Open => 4,
            BorderCrossingRegime.Customs => 1,
            BorderCrossingRegime.Restricted => -2,
            BorderCrossingRegime.Closed => -5,
            _ => 0,
        };

        int proximityDelta = minProximity <= 4
            ? (strategy is AiStrategyProfile.Mercantile or AiStrategyProfile.Scientific ? 2 : -4)
            : 1;

        int strategyBaseline = strategy switch
        {
            AiStrategyProfile.Mercantile => 3,
            AiStrategyProfile.Scientific => 2,
            AiStrategyProfile.Fortress => -1,
            AiStrategyProfile.Expansionist => -2,
            _ => 0,
        };

        return checked(regimeDelta + proximityDelta + strategyBaseline);
    }
}
