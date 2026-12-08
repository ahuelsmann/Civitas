using Civitas.Core.AI;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Ai;

[TestFixture]
internal sealed class AiModelAndDiplomacyTests
{
    [Test]
    public void StrategyProfileWeightsCrossingRegimesAndBarriersMatchDomainRules()
    {
        using (Assert.EnterMultipleScope())
        {
            AiUtilityWeights exp = AiStrategyProfile.Expansionist.GetUtilityWeights();
            AiUtilityWeights mer = AiStrategyProfile.Mercantile.GetUtilityWeights();
            AiUtilityWeights frt = AiStrategyProfile.Fortress.GetUtilityWeights();
            AiUtilityWeights sci = AiStrategyProfile.Scientific.GetUtilityWeights();

            Assert.That(exp.ExpandWeight, Is.GreaterThan(frt.ExpandWeight));
            Assert.That(mer.DiplomacyTradeWeight, Is.GreaterThan(exp.DiplomacyTradeWeight));
            Assert.That(frt.DefenseWeight, Is.GreaterThan(mer.DefenseWeight));
            Assert.That(sci.SpaceWeight, Is.GreaterThan(frt.SpaceWeight));

            Assert.That(AiStrategyProfile.Expansionist.GetPreferredBorderBarrier(), Is.EqualTo(BorderTileKind.Wall));
            Assert.That(AiStrategyProfile.Fortress.GetPreferredBorderBarrier(), Is.EqualTo(BorderTileKind.FortifiedLine));
            Assert.That(AiStrategyProfile.Mercantile.GetPreferredBorderBarrier(), Is.EqualTo(BorderTileKind.Fence));
            Assert.That(AiStrategyProfile.Scientific.GetPreferredBorderBarrier(), Is.EqualTo(BorderTileKind.Fence));

            Assert.That(AiStrategyProfile.Mercantile.GetPreferredCrossingRegime(DiplomaticStance.OpenTrade), Is.EqualTo(BorderCrossingRegime.Open));
            Assert.That(AiStrategyProfile.Fortress.GetPreferredCrossingRegime(DiplomaticStance.OpenTrade), Is.EqualTo(BorderCrossingRegime.Restricted));
            Assert.That(AiStrategyProfile.Expansionist.GetPreferredCrossingRegime(DiplomaticStance.OpenTrade), Is.EqualTo(BorderCrossingRegime.Customs));
            Assert.That(AiStrategyProfile.Scientific.GetPreferredCrossingRegime(DiplomaticStance.Alliance), Is.EqualTo(BorderCrossingRegime.Open));
            Assert.That(AiStrategyProfile.Mercantile.GetPreferredCrossingRegime(DiplomaticStance.Embargo), Is.EqualTo(BorderCrossingRegime.Closed));
            Assert.That(AiStrategyProfile.Scientific.GetPreferredCrossingRegime(DiplomaticStance.War), Is.EqualTo(BorderCrossingRegime.Closed));
            Assert.That(AiStrategyProfile.Fortress.GetPreferredCrossingRegime(DiplomaticStance.Neutral), Is.EqualTo(BorderCrossingRegime.Closed));
            Assert.That(AiStrategyProfile.Expansionist.GetPreferredCrossingRegime(DiplomaticStance.Neutral), Is.EqualTo(BorderCrossingRegime.Restricted));
            Assert.That(AiStrategyProfile.Mercantile.GetPreferredCrossingRegime(DiplomaticStance.Neutral), Is.EqualTo(BorderCrossingRegime.Customs));

            Assert.That(AiStrategyProfile.Expansionist.GetDisplayName(), Is.EqualTo("Expansionist"));
            Assert.That(AiStrategyProfile.Mercantile.GetDisplayName(), Is.EqualTo("Mercantile"));
            Assert.That(AiStrategyProfile.Fortress.GetDisplayName(), Is.EqualTo("Fortress"));
            Assert.That(AiStrategyProfile.Scientific.GetDisplayName(), Is.EqualTo("Scientific"));

            Assert.Throws<ArgumentOutOfRangeException>(() => ((AiStrategyProfile)99).GetUtilityWeights());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((AiStrategyProfile)99).GetPreferredBorderBarrier());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((AiStrategyProfile)99).GetDisplayName());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((AiStrategyProfile)99).GetPreferredCrossingRegime(DiplomaticStance.Neutral));
            Assert.Throws<ArgumentOutOfRangeException>(() => AiStrategyProfile.Mercantile.GetPreferredCrossingRegime((DiplomaticStance)99));
        }
    }

    [Test]
    public void DiplomaticRelationClampsScoresAndTransitionsStancesDeterministically()
    {
        var initial = new DiplomaticRelation("player-terran-pioneers", relationScore: 0, DiplomaticStance.Neutral, lastUpdatedTurn: 1);

        DiplomaticRelation trade = initial.WithAdjustedScore(20, turnNumber: 2, AiStrategyProfile.Mercantile);
        DiplomaticRelation alliance = trade.WithAdjustedScore(40, turnNumber: 3, AiStrategyProfile.Mercantile);
        DiplomaticRelation clampedMax = alliance.WithAdjustedScore(90, turnNumber: 4, AiStrategyProfile.Mercantile);
        DiplomaticRelation embargo = initial.WithAdjustedScore(-30, turnNumber: 2, AiStrategyProfile.Fortress);
        DiplomaticRelation war = embargo.WithAdjustedScore(-40, turnNumber: 3, AiStrategyProfile.Expansionist);
        DiplomaticRelation clampedMin = war.WithAdjustedScore(-100, turnNumber: 4, AiStrategyProfile.Expansionist);
        DiplomaticRelation explicitStance = initial.WithStance(DiplomaticStance.OpenTrade, turnNumber: 5);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(trade.RelationScore, Is.EqualTo(20));
            Assert.That(trade.Stance, Is.EqualTo(DiplomaticStance.OpenTrade));
            Assert.That(alliance.RelationScore, Is.EqualTo(60));
            Assert.That(alliance.Stance, Is.EqualTo(DiplomaticStance.Alliance));
            Assert.That(clampedMax.RelationScore, Is.EqualTo(DiplomaticRelation.MaxScore));
            Assert.That(embargo.Stance, Is.EqualTo(DiplomaticStance.Embargo));
            Assert.That(war.Stance, Is.EqualTo(DiplomaticStance.War));
            Assert.That(clampedMin.RelationScore, Is.EqualTo(DiplomaticRelation.MinScore));
            Assert.That(explicitStance.Stance, Is.EqualTo(DiplomaticStance.OpenTrade));
            Assert.That(explicitStance.LastUpdatedTurn, Is.EqualTo(5));

            Assert.That(DiplomaticStance.Neutral.GetDisplayName(), Is.EqualTo("Neutral"));
            Assert.That(DiplomaticStance.OpenTrade.GetDisplayName(), Is.EqualTo("Open Trade"));
            Assert.That(DiplomaticStance.Alliance.GetDisplayName(), Is.EqualTo("Alliance"));
            Assert.That(DiplomaticStance.Embargo.GetDisplayName(), Is.EqualTo("Embargo"));
            Assert.That(DiplomaticStance.War.GetDisplayName(), Is.EqualTo("War"));

            Assert.Throws<ArgumentException>(() => new DiplomaticRelation(" ", 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DiplomaticRelation("civ", 0, (DiplomaticStance)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DiplomaticRelation("civ", 0, DiplomaticStance.Neutral, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => initial.WithAdjustedScore(1, -1, AiStrategyProfile.Mercantile));
            Assert.Throws<ArgumentOutOfRangeException>(() => DiplomaticRelation.EvaluateStanceTransition(0, (AiStrategyProfile)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => ((DiplomaticStance)99).GetDisplayName());
        }
    }

    [Test]
    public void AiTurnDecisionAndTieBreakerValidateInputsAndPreserveTotalOrder()
    {
        AiTurnDecision hold = AiTurnDecision.Hold(MapScale.Planet);
        var d1 = new AiTurnDecision(40, AiActionKind.ExploreFrontier, MapScale.Planet, HexCoord.FromOffset(3, 3), reason: "East");
        var d2 = new AiTurnDecision(40, AiActionKind.ExploreFrontier, MapScale.Planet, HexCoord.FromOffset(4, 3), reason: "Further East");
        var d3 = new AiTurnDecision(60, AiActionKind.FoundCamp, MapScale.Planet, HexCoord.FromOffset(2, 2), reason: "Settle");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(hold.ActionKind, Is.EqualTo(AiActionKind.Hold));
            Assert.That(hold.UtilityScore, Is.Zero);
            Assert.That(AiDeterministicTieBreaker.CompareDescending(d3, d1, WorldSeed.Default, 1, "civ-a"), Is.LessThan(0));
            Assert.That(AiDeterministicTieBreaker.CompareDescending(d1, d1, WorldSeed.Default, 1, "civ-a"), Is.Zero);
            Assert.That(
                AiDeterministicTieBreaker.CompareDescending(d1, d2, WorldSeed.Default, 1, "civ-a"),
                Is.EqualTo(-AiDeterministicTieBreaker.CompareDescending(d2, d1, WorldSeed.Default, 1, "civ-a")));

            Assert.That(
                AiDeterministicTieBreaker.HashStringFnv1a("rival-aurelia"),
                Is.EqualTo(AiDeterministicTieBreaker.HashStringFnv1a("rival-aurelia")));
            Assert.That(
                AiDeterministicTieBreaker.HashStringFnv1a("rival-aurelia"),
                Is.Not.EqualTo(AiDeterministicTieBreaker.HashStringFnv1a("rival-valkyria")));

            Assert.Throws<ArgumentOutOfRangeException>(() => new AiTurnDecision(1, (AiActionKind)99, MapScale.Planet));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AiTurnDecision(1, AiActionKind.Hold, (MapScale)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AiTurnDecision(1, AiActionKind.Hold, MapScale.Planet, targetCrossingRegime: (BorderCrossingRegime)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AiTurnDecision(1, AiActionKind.Hold, MapScale.Planet, targetStance: (DiplomaticStance)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AiTurnDecision(1, AiActionKind.Hold, MapScale.Planet, targetBorderKind: (BorderTileKind)99));
            Assert.Throws<ArgumentNullException>(() => new AiTurnDecision(1, AiActionKind.Hold, MapScale.Planet, reason: null!));
        }
    }

    [Test]
    public void RivalNationStateManagesSettlerSettlementsBordersSpaceAndYieldsFairly()
    {
        var dimensions = new HexMapDimensions(12, 10, wrapsEastWest: true);
        var spaceDimensions = new HexMapDimensions(9, 7, wrapsEastWest: false);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        terrain[(5 * dimensions.Width) + 5] = TerrainKind.Forest;
        terrain[(5 * dimensions.Width) + 6] = TerrainKind.Mountain;

        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        deposits[(5 * dimensions.Width) + 4] = new TileResourceDeposit(ResourceKind.Food, 2);
        deposits[(6 * dimensions.Width) + 5] = new TileResourceDeposit(ResourceKind.SpaceMetals, 4, requiresSpaceport: true);

        var borderGrid = new BorderGrid(dimensions);
        HexCoord start = HexCoord.FromOffset(4, 5);
        var rival = new RivalNationState(
            "rival-aurelia",
            "Aurelia Trade League",
            "#F59E0B",
            AiStrategyProfile.Mercantile,
            dimensions,
            start,
            initialStockpile: new ResourceStockpile(food: 12, materials: 10),
            spaceDimensions: spaceDimensions,
            spaceProbeStart: HexCoord.FromOffset(4, 3));

        HexCoord stepTarget = HexCoord.FromOffset(5, 5);
        HexCoord borderTile = HexCoord.FromOffset(3, 5);
        borderGrid.SetTile(borderTile, TileBorderState.ForCrossing(BorderCrossingRegime.Customs));
        rival.AddOwnedBorderCoord(borderTile);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rival.SettlerPosition, Is.EqualTo(start));
            Assert.That(rival.TryMoveSettlerAlongPath(dimensions, terrain, [HexCoord.FromOffset(6, 5)]), Is.False);
            Assert.That(rival.TryMoveSettlerAlongPath(dimensions, terrain, [stepTarget]), Is.True);
            Assert.That(rival.SettlerPosition, Is.EqualTo(stepTarget));
            Assert.That(rival.TryFoundCamp(dimensions), Is.True);
            Assert.That(rival.SettlerPosition, Is.Null);
            Assert.That(rival.TotalSettlements, Is.EqualTo(1));
            Assert.That(rival.GetSettlementStage(stepTarget), Is.EqualTo(SettlementStage.PioneerCamp));

            ResourceYield campYield = rival.CalculatePerTurnYield(dimensions, terrain, deposits, borderGrid);
            Assert.That(campYield.Food, Is.GreaterThanOrEqualTo(4));
            Assert.That(campYield.Credits, Is.EqualTo(4));
            Assert.That(campYield.SpaceMetals, Is.Zero);

            Assert.That(rival.TryUpgradeCampToCity(dimensions, stepTarget), Is.True);
            Assert.That(rival.GetSettlementStage(stepTarget), Is.EqualTo(SettlementStage.City));

            rival.MoveSpaceProbe(spaceDimensions, HexCoord.FromOffset(5, 3));
            rival.AddSpaceOutpost(spaceDimensions, HexCoord.FromOffset(6, 3));
            Assert.That(rival.SpaceProbePosition, Is.EqualTo(HexCoord.FromOffset(5, 3)));
            Assert.That(rival.SpaceOutpostPositions, Has.Count.EqualTo(1));

            Assert.Throws<ArgumentException>(() => new RivalNationState("id", "Name", "bad", AiStrategyProfile.Fortress, dimensions, start));
            Assert.Throws<ArgumentException>(() => new RivalNationState("id", "Name", "#ZZZZZZ", AiStrategyProfile.Fortress, dimensions, start));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RivalNationState("id", "Name", "#123456", (AiStrategyProfile)99, dimensions, start));
            Assert.Throws<ArgumentException>(() => rival.CalculatePerTurnYield(dimensions, [TerrainKind.Grassland]));
            Assert.Throws<ArgumentException>(() => rival.CalculatePerTurnYield(dimensions, terrain, new TileResourceDeposit?[1]));
        }

        // Exercise remaining Settler/Settlement edge cases, Spaceport yields, and TieBreaker fields.
        rival.HasSpaceport = true;
        ResourceYield spaceportYield = rival.CalculatePerTurnYield(dimensions, terrain, deposits, borderGrid);
        Assert.That(spaceportYield.SpaceMetals, Is.EqualTo(4));

        var rival2 = new RivalNationState("rival-b", "B", "#112233", AiStrategyProfile.Expansionist, dimensions, start);
        rival2.RefreshSpaceVision(spaceDimensions); // No SpaceFogGrid -> graceful no-op.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(rival2.TryMoveSettlerAlongPath(dimensions, terrain, []), Is.False);
            Assert.That(rival2.TryMoveSettlerAlongPath(dimensions, [TerrainKind.Grassland], [stepTarget]), Is.False);
            Assert.That(rival2.TryMoveSettlerAlongPath(dimensions, terrain, [HexCoord.FromOffset(4, -1)]), Is.False);
            Assert.That(rival2.TryMoveSettlerAlongPath(dimensions, terrain, [HexCoord.FromOffset(8, 5)]), Is.False);
            Assert.That(rival2.TryUpgradeCampToCity(dimensions, HexCoord.FromOffset(4, -1)), Is.False);
            Assert.That(rival2.TryUpgradeCampToCity(dimensions, start), Is.False);
            Assert.That(rival2.TryFoundCamp(dimensions), Is.True);
            Assert.That(rival2.TryFoundCamp(dimensions), Is.False);

            var lowMpRival = new RivalNationState("rival-c", "C", "#112233", AiStrategyProfile.Scientific, dimensions, start);
            var longPath = new List<HexCoord>();
            for (int q = 1; q <= 25; q++)
            {
                longPath.Add(HexCoord.FromOffset((4 + q) % dimensions.Width, 5));
            }

            Assert.That(lowMpRival.TryMoveSettlerAlongPath(dimensions, terrain, longPath), Is.False);
            Assert.That(lowMpRival.SettlerPosition, Is.EqualTo(start));
            Assert.That(lowMpRival.Settler.MovementPoints, Is.EqualTo(SettlerUnit.DefaultMaxMovementPoints));

            var tieA = new AiTurnDecision(50, AiActionKind.ProposeDiplomacy, MapScale.StarSystem, HexCoord.FromOffset(2, 2), "civ-1", BorderCrossingRegime.Open, DiplomaticStance.OpenTrade, BorderTileKind.BorderCrossing, "A");
            var tieB = new AiTurnDecision(50, AiActionKind.ProposeDiplomacy, MapScale.StarSystem, HexCoord.FromOffset(2, 2), "civ-2", BorderCrossingRegime.Closed, DiplomaticStance.War, BorderTileKind.Fence, "B");
            var tieBorderWall = new AiTurnDecision(50, AiActionKind.BuildBorderLine, MapScale.Planet, HexCoord.FromOffset(2, 2), targetBorderKind: BorderTileKind.Wall, reason: "Wall");
            var tieBorderFence = new AiTurnDecision(50, AiActionKind.BuildBorderLine, MapScale.Planet, HexCoord.FromOffset(2, 2), targetBorderKind: BorderTileKind.Fence, reason: "Fence");
            Assert.That(AiDeterministicTieBreaker.ComputeHash(WorldSeed.Default, 2, "rival-a", tieA), Is.Not.EqualTo(AiDeterministicTieBreaker.ComputeHash(WorldSeed.Default, 2, "rival-a", tieB)));
            Assert.That(AiDeterministicTieBreaker.ComputeHash(WorldSeed.Default, 2, "rival-a", tieBorderWall), Is.Not.EqualTo(AiDeterministicTieBreaker.ComputeHash(WorldSeed.Default, 2, "rival-a", tieBorderFence)));
            Assert.That(AiDeterministicTieBreaker.CompareDescending(tieA, tieB, WorldSeed.Default, 2, "rival-a"), Is.Not.Zero);
            Assert.That(AiDeterministicTieBreaker.CompareDescending(tieBorderWall, tieBorderFence, WorldSeed.Default, 2, "rival-a"), Is.Not.Zero);

            var weights = new AiUtilityWeights(1, 2, 3, 4, 5, 6, 7);
            Assert.That(weights.ExploreWeight, Is.EqualTo(1));
        }
    }
}
