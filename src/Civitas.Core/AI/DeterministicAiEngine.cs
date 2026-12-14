using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.AI;

/// <summary>
/// Orchestrates all four modular planners (<see cref="ExplorationPlanner"/>,
/// <see cref="ExpansionAndEconomyPlanner"/>, <see cref="BorderAndDefensePlanner"/>, and
/// <see cref="DiplomacyPlanner"/>) with deterministic tie-breaking across planetary and space theaters.
/// </summary>
[CLSCompliant(false)]
public sealed class DeterministicAiEngine
{
    /// <summary>
    /// Evaluates and returns all deterministically ordered candidate decisions on <see cref="MapScale.Planet"/>.
    /// </summary>
    public static IReadOnlyList<AiTurnDecision> EvaluatePlanetCandidates(
        FogFilteredPlanetView view,
        WorldSeed worldSeed,
        int turnNumber)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);

        var candidates = new List<AiTurnDecision>();
        candidates.AddRange(ExplorationPlanner.PlanPlanet(view));
        candidates.AddRange(ExpansionAndEconomyPlanner.PlanPlanet(view));
        candidates.AddRange(BorderAndDefensePlanner.PlanPlanet(view));
        candidates.AddRange(DiplomacyPlanner.PlanPlanet(view, turnNumber));

        if (candidates.Count == 0)
        {
            candidates.Add(AiTurnDecision.Hold(MapScale.Planet));
        }
        else
        {
            string civId = view.Rival.CivilizationId;
            candidates.Sort((left, right) =>
                AiDeterministicTieBreaker.CompareDescending(left, right, worldSeed, turnNumber, civId));
        }

        return candidates;
    }

    /// <summary>
    /// Evaluates the highest-utility planetary <see cref="AiTurnDecision"/> using deterministic tie-breaking.
    /// </summary>
    public static AiTurnDecision EvaluatePlanetTurn(
        FogFilteredPlanetView view,
        WorldSeed worldSeed,
        int turnNumber) =>
        EvaluatePlanetCandidates(view, worldSeed, turnNumber)[0];

    /// <summary>
    /// Evaluates and returns all deterministically ordered candidate decisions on <see cref="MapScale.StarSystem"/>
    /// or <see cref="MapScale.Galaxy"/>.
    /// </summary>
    public static IReadOnlyList<AiTurnDecision> EvaluateSpaceCandidates(
        FogFilteredSpaceView view,
        WorldSeed worldSeed,
        int turnNumber)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);

        var candidates = new List<AiTurnDecision>();
        candidates.AddRange(ExplorationPlanner.PlanSpace(view));
        candidates.AddRange(ExpansionAndEconomyPlanner.PlanSpace(view));
        candidates.AddRange(BorderAndDefensePlanner.PlanSpace(view));
        candidates.AddRange(DiplomacyPlanner.PlanSpace(view, turnNumber));

        if (candidates.Count == 0)
        {
            candidates.Add(AiTurnDecision.Hold(view.Scale, $"No {view.Scale} actions ready."));
        }
        else
        {
            string civId = view.Rival.CivilizationId;
            candidates.Sort((left, right) =>
                AiDeterministicTieBreaker.CompareDescending(left, right, worldSeed, turnNumber, civId));
        }

        return candidates;
    }

    /// <summary>
    /// Evaluates the highest-utility space <see cref="AiTurnDecision"/> using deterministic tie-breaking.
    /// </summary>
    public static AiTurnDecision EvaluateSpaceTurn(
        FogFilteredSpaceView view,
        WorldSeed worldSeed,
        int turnNumber) =>
        EvaluateSpaceCandidates(view, worldSeed, turnNumber)[0];

    /// <summary>
    /// Evaluates and executes a full planetary turn for <paramref name="rival"/> under strict Fog-of-War isolation.
    /// </summary>
    public static AiTurnDecision ExecutePlanetTurn(
        RivalNationState rival,
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        TileResourceDeposit?[] deposits,
        BorderGrid borderGrid,
        WorldSeed worldSeed,
        int turnNumber,
        IReadOnlyList<KnownPolitySighting>? otherPolities = null,
        IReadOnlySet<HexCoord>? blockedRoadTiles = null,
        Catalogs.IGameContentCatalog? contentCatalog = null)
    {
        ArgumentNullException.ThrowIfNull(rival);
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(deposits);
        ArgumentNullException.ThrowIfNull(borderGrid);
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);

        var view = new FogFilteredPlanetView(dimensions, rival, terrain, deposits, borderGrid, otherPolities, contentCatalog);
        AiTurnDecision decision = EvaluatePlanetTurn(view, worldSeed, turnNumber);
        ApplyPlanetDecision(rival, view, dimensions, terrain, borderGrid, decision, turnNumber, blockedRoadTiles, contentCatalog);
        rival.RecordDecision(decision);
        return decision;
    }

    /// <summary>
    /// Evaluates and executes a full space-scale turn for <paramref name="rival"/> under strict Fog-of-War isolation.
    /// </summary>
    public static AiTurnDecision ExecuteSpaceTurn(
        RivalNationState rival,
        MapScale scale,
        HexMapDimensions spaceDimensions,
        ReadOnlySpan<SpaceObjectKind> objects,
        TileResourceDeposit?[]? deposits,
        BorderGrid? spaceBorderGrid,
        WorldSeed worldSeed,
        int turnNumber,
        IReadOnlyList<ObservedPolityPresence>? observedPolities = null)
    {
        ArgumentNullException.ThrowIfNull(rival);
        ArgumentNullException.ThrowIfNull(spaceDimensions);
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);

        var view = new FogFilteredSpaceView(scale, spaceDimensions, rival, objects, deposits, spaceBorderGrid, observedPolities);
        AiTurnDecision decision = EvaluateSpaceTurn(view, worldSeed, turnNumber);
        ApplySpaceDecision(rival, spaceDimensions, spaceBorderGrid, view.ObservedPolities, decision, turnNumber);
        rival.RecordDecision(decision);
        return decision;
    }

    private static void ApplyPlanetDecision(
        RivalNationState rival,
        FogFilteredPlanetView view,
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        BorderGrid borderGrid,
        AiTurnDecision decision,
        int turnNumber,
        IReadOnlySet<HexCoord>? blockedRoadTiles = null,
        Catalogs.IGameContentCatalog? contentCatalog = null)
    {
        switch (decision.ActionKind)
        {
            case AiActionKind.ExploreFrontier:
            case AiActionKind.MoveToDeposit:
                {
                    HexPathResult path = view.FindRevealedLandPath(
                        rival.Settler.Position,
                        decision.TargetCoord!.Value,
                        rival.Settler.MovementPoints);
                    if (path.IsReachable && path.Steps.Count > 0)
                    {
                        rival.TryMoveSettlerAlongPath(dimensions, terrain, path.Steps, contentCatalog);
                    }

                    break;
                }

            case AiActionKind.FoundCamp:
                rival.TryFoundCamp(dimensions, blockedRoadTiles);
                break;

            case AiActionKind.UpgradeToCity:
                if (TrySpendPair(
                        rival.ResourceStockpile,
                        ResourceKind.Food,
                        ExpansionAndEconomyPlanner.CityUpgradeFoodCost,
                        ResourceKind.Materials,
                        ExpansionAndEconomyPlanner.CityUpgradeMaterialsCost))
                {
                    rival.TryUpgradeCampToCity(dimensions, decision.TargetCoord!.Value);
                }

                break;

            case AiActionKind.LaunchSpaceMission:
                if (TrySpendPair(
                        rival.ResourceStockpile,
                        ResourceKind.Energy,
                        ExpansionAndEconomyPlanner.SpaceMissionEnergyCost,
                        ResourceKind.Materials,
                        ExpansionAndEconomyPlanner.SpaceMissionMaterialsCost))
                {
                    rival.RecordPlanetSpaceMissionLaunch();
                }

                break;

            case AiActionKind.BuildBorderLine:
                {
                    HexCoord borderCoord = decision.TargetCoord!.Value;
                    BorderTileKind borderKind = decision.TargetBorderKind!.Value;
                    if (borderGrid.TryGetTile(borderCoord, out TileBorderState currentBorder) &&
                        !currentBorder.IsBorderTile &&
                        rival.ResourceStockpile.TrySpend(ResourceKind.Materials, BorderAndDefensePlanner.BorderBuildMaterialsCost))
                    {
                        borderGrid.SetTile(borderCoord, TileBorderState.ForStructure(borderKind));
                        rival.AddOwnedBorderCoord(borderCoord);
                    }

                    break;
                }

            case AiActionKind.ConfigureBorderCrossing:
                ApplyCrossingTile(
                    borderGrid,
                    rival,
                    decision.TargetCoord!.Value,
                    decision.TargetCrossingRegime!.Value,
                    isSpaceScale: false);
                break;

            case AiActionKind.ProposeDiplomacy:
                ApplyDiplomacyDecision(rival, view.ObservedPolities, decision, turnNumber, view);
                break;
        }
    }

    private static void ApplySpaceDecision(
        RivalNationState rival,
        HexMapDimensions spaceDimensions,
        BorderGrid? spaceBorderGrid,
        IReadOnlyList<ObservedPolityPresence> observedPolities,
        AiTurnDecision decision,
        int turnNumber)
    {
        switch (decision.ActionKind)
        {
            case AiActionKind.ExploreFrontier:
                rival.MoveSpaceProbe(spaceDimensions, decision.TargetCoord!.Value);
                break;

            case AiActionKind.LaunchSpaceMission:
                if (TrySpendPair(
                        rival.ResourceStockpile,
                        ResourceKind.Energy,
                        ExpansionAndEconomyPlanner.SpaceMissionEnergyCost,
                        ResourceKind.Materials,
                        ExpansionAndEconomyPlanner.SpaceMissionMaterialsCost))
                {
                    rival.AddSpaceOutpost(spaceDimensions, decision.TargetCoord!.Value);
                }

                break;

            case AiActionKind.BuildBorderLine:
            case AiActionKind.ConfigureBorderCrossing:
                if (spaceBorderGrid is not null)
                {
                    ApplyCrossingTile(
                        spaceBorderGrid,
                        rival,
                        decision.TargetCoord!.Value,
                        decision.TargetCrossingRegime!.Value,
                        isSpaceScale: true);
                }

                break;

            case AiActionKind.ProposeDiplomacy:
                ApplyDiplomacyDecision(rival, observedPolities, decision, turnNumber);
                break;
        }
    }

    private static bool TrySpendPair(
        ResourceStockpile stockpile,
        ResourceKind firstKind,
        int firstAmount,
        ResourceKind secondKind,
        int secondAmount)
    {
        if (stockpile.Get(firstKind) < firstAmount || stockpile.Get(secondKind) < secondAmount)
        {
            return false;
        }

        stockpile.TrySpend(firstKind, firstAmount);
        stockpile.TrySpend(secondKind, secondAmount);
        return true;
    }

    private static void ApplyCrossingTile(
        BorderGrid borderGrid,
        RivalNationState rival,
        HexCoord coord,
        BorderCrossingRegime regime,
        bool isSpaceScale)
    {
        if (!borderGrid.TryGetTile(coord, out TileBorderState existing))
        {
            return;
        }

        if (existing.IsCrossing)
        {
            borderGrid.SetTile(coord, existing.WithCrossingRegime(regime));
            rival.ActiveCrossingRegime = regime;
        }
        else if (!existing.IsBorderTile &&
                 rival.ResourceStockpile.TrySpend(ResourceKind.Materials, BorderAndDefensePlanner.BorderBuildMaterialsCost))
        {
            borderGrid.SetTile(coord, TileBorderState.ForCrossing(regime));
            if (isSpaceScale)
            {
                rival.AddOwnedSpaceBorderCoord(coord);
            }
            else
            {
                rival.AddOwnedBorderCoord(coord);
            }

            rival.ActiveCrossingRegime = regime;
        }
    }

    private static void ApplyDiplomacyDecision(
        RivalNationState rival,
        IReadOnlyList<ObservedPolityPresence> observedPolities,
        AiTurnDecision decision,
        int turnNumber,
        FogFilteredPlanetView? planetView = null)
    {
        string targetCivId = decision.TargetCivId!;
        ObservedPolityPresence? counterparty = null;
        foreach (ObservedPolityPresence candidate in observedPolities)
        {
            if (string.Equals(candidate.CivilizationId, targetCivId, StringComparison.Ordinal))
            {
                counterparty = candidate;
                break;
            }
        }

        DiplomaticRelation current = rival.Diplomacy.TryGetValue(targetCivId, out DiplomaticRelation existing)
            ? existing
            : new DiplomaticRelation(targetCivId, relationScore: 0, DiplomaticStance.Neutral, turnNumber);

        int minProximity = counterparty is not null && planetView is not null
            ? DiplomacyPlanner.ComputeMinPlanetProximity(planetView, rival, counterparty)
            : 6;
        BorderCrossingRegime regime = counterparty?.ObservedCrossingRegime ?? BorderCrossingRegime.Customs;
        int delta = DiplomacyPlanner.ComputeRelationDelta(regime, rival.Strategy, minProximity);

        DiplomaticRelation updated = current.WithAdjustedScore(delta, turnNumber, rival.Strategy);
        if (decision.TargetStance is { } explicitStance)
        {
            updated = updated.WithStance(explicitStance, turnNumber);
        }

        rival.SetRelation(updated);
        if (decision.TargetCrossingRegime is { } nextRegime)
        {
            rival.ActiveCrossingRegime = nextRegime;
        }
    }
}
