using Civitas.Core.AI;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Ai;

[TestFixture]
internal sealed class AiMutationKillingTests
{
    private static TerrainKind[] CreateGrassland(HexMapDimensions dimensions)
    {
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        return terrain;
    }

    [Test]
    public void PublicAiApisEnforceNullAndRangeGuards()
    {
        var dimensions = new HexMapDimensions(10, 8, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrassland(dimensions);
        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        var borderGrid = new BorderGrid(dimensions);
        HexCoord start = HexCoord.FromOffset(3, 4);
        var rival = new RivalNationState("rival-a", "Aurelia", "#F59E0B", AiStrategyProfile.Mercantile, dimensions, start);
        var view = new FogFilteredPlanetView(dimensions, rival, terrain, deposits, borderGrid);

        var spaceDims = new HexMapDimensions(8, 6, wrapsEastWest: false);
        var spaceObjects = new SpaceObjectKind[spaceDims.TotalTiles];
        var spaceRival = new RivalNationState("rival-s", "Helios", "#A855F7", AiStrategyProfile.Scientific, dimensions, start, spaceDimensions: spaceDims, spaceProbeStart: HexCoord.FromOffset(2, 2), hasSpaceport: true);
        var spaceView = new FogFilteredSpaceView(MapScale.StarSystem, spaceDims, spaceRival, spaceObjects);

        var coordinator = new AiSimulationCoordinator(WorldSeed.Default, [rival]);
        var session = new PlanetTurnSession(dimensions, terrain, borderGrid, start);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.RivalNations, Is.Empty);
            Assert.Throws<ArgumentNullException>(() => session.AttachAiCoordinator(null!));

            Assert.Throws<ArgumentNullException>(() => ExplorationPlanner.PlanPlanet(null!));
            Assert.Throws<ArgumentNullException>(() => ExplorationPlanner.PlanSpace(null!));
            Assert.Throws<ArgumentNullException>(() => ExpansionAndEconomyPlanner.PlanPlanet(null!));
            Assert.Throws<ArgumentNullException>(() => ExpansionAndEconomyPlanner.PlanSpace(null!));
            Assert.Throws<ArgumentNullException>(() => BorderAndDefensePlanner.PlanPlanet(null!));
            Assert.Throws<ArgumentNullException>(() => BorderAndDefensePlanner.PlanSpace(null!));
            Assert.Throws<ArgumentNullException>(() => DiplomacyPlanner.PlanPlanet(null!, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => DiplomacyPlanner.PlanPlanet(view, 0));
            Assert.Throws<ArgumentNullException>(() => DiplomacyPlanner.PlanSpace(null!, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => DiplomacyPlanner.PlanSpace(spaceView, 0));

            Assert.Throws<ArgumentNullException>(() => DeterministicAiEngine.EvaluatePlanetCandidates(null!, WorldSeed.Default, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeterministicAiEngine.EvaluatePlanetCandidates(view, WorldSeed.Default, 0));
            Assert.Throws<ArgumentNullException>(() => DeterministicAiEngine.EvaluateSpaceCandidates(null!, WorldSeed.Default, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeterministicAiEngine.EvaluateSpaceCandidates(spaceView, WorldSeed.Default, 0));

            Assert.Throws<ArgumentNullException>(() => DeterministicAiEngine.ExecutePlanetTurn(null!, dimensions, terrain, deposits, borderGrid, WorldSeed.Default, 1));
            Assert.Throws<ArgumentNullException>(() => DeterministicAiEngine.ExecutePlanetTurn(rival, null!, terrain, deposits, borderGrid, WorldSeed.Default, 1));
            Assert.Throws<ArgumentNullException>(() => DeterministicAiEngine.ExecutePlanetTurn(rival, dimensions, terrain, null!, borderGrid, WorldSeed.Default, 1));
            Assert.Throws<ArgumentNullException>(() => DeterministicAiEngine.ExecutePlanetTurn(rival, dimensions, terrain, deposits, null!, WorldSeed.Default, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeterministicAiEngine.ExecutePlanetTurn(rival, dimensions, terrain, deposits, borderGrid, WorldSeed.Default, 0));

            Assert.Throws<ArgumentNullException>(() => DeterministicAiEngine.ExecuteSpaceTurn(null!, MapScale.StarSystem, spaceDims, spaceObjects, null, null, WorldSeed.Default, 1));
            Assert.Throws<ArgumentNullException>(() => DeterministicAiEngine.ExecuteSpaceTurn(spaceRival, MapScale.StarSystem, null!, spaceObjects, null, null, WorldSeed.Default, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeterministicAiEngine.ExecuteSpaceTurn(spaceRival, MapScale.StarSystem, spaceDims, spaceObjects, null, null, WorldSeed.Default, 0));

            Assert.Throws<ArgumentNullException>(() => new AiSimulationCoordinator(WorldSeed.Default, null!));
            Assert.Throws<ArgumentNullException>(() => AiSimulationCoordinator.CreateForPlanet(null!, terrain, borderGrid, start, WorldSeed.Default));
            Assert.Throws<ArgumentNullException>(() => AiSimulationCoordinator.CreateForPlanet(dimensions, terrain, null!, start, WorldSeed.Default));
            Assert.Throws<ArgumentOutOfRangeException>(() => AiSimulationCoordinator.CreateForPlanet(dimensions, terrain, borderGrid, start, WorldSeed.Default, rivalCount: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => AiSimulationCoordinator.CreateForPlanet(dimensions, terrain, borderGrid, start, WorldSeed.Default, rivalCount: 5));

            Assert.Throws<ArgumentOutOfRangeException>(() => coordinator.AdvancePlanetTurn(0, dimensions, terrain, deposits, borderGrid, start, new Dictionary<int, SettlementStage>()));
            Assert.Throws<ArgumentNullException>(() => coordinator.AdvancePlanetTurn(1, null!, terrain, deposits, borderGrid, start, new Dictionary<int, SettlementStage>()));
            Assert.Throws<ArgumentNullException>(() => coordinator.AdvancePlanetTurn(1, dimensions, terrain, null!, borderGrid, start, new Dictionary<int, SettlementStage>()));
            Assert.Throws<ArgumentNullException>(() => coordinator.AdvancePlanetTurn(1, dimensions, terrain, deposits, null!, start, new Dictionary<int, SettlementStage>()));
            Assert.Throws<ArgumentNullException>(() => coordinator.AdvancePlanetTurn(1, dimensions, terrain, deposits, borderGrid, start, null!));
            Assert.Throws<ArgumentNullException>(() => coordinator.BuildLedgerSnapshots(null!));

            Assert.Throws<ArgumentNullException>(() => rival.TryFoundCamp(null!));
            Assert.Throws<ArgumentNullException>(() => rival.TryUpgradeCampToCity(null!, start));
            Assert.Throws<ArgumentNullException>(() => rival.MoveSpaceProbe(null!, HexCoord.Origin));
            Assert.Throws<ArgumentNullException>(() => rival.AddSpaceOutpost(null!, HexCoord.Origin));
            Assert.Throws<ArgumentNullException>(() => rival.RefreshVision(null!));
            Assert.Throws<ArgumentNullException>(() => rival.RefreshSpaceVision(null!));
            Assert.Throws<ArgumentNullException>(() => rival.SpawnSettler(null!, start));
            Assert.Throws<ArgumentNullException>(() => rival.CalculatePerTurnYield(null!, terrain));
            Assert.Throws<ArgumentNullException>(() => AiDeterministicTieBreaker.ComputeHash(WorldSeed.Default, 1, null!, AiTurnDecision.Hold(MapScale.Planet)));
            Assert.Throws<ArgumentNullException>(() => AiDeterministicTieBreaker.ComputeHash(WorldSeed.Default, 1, "c", null!));
            Assert.Throws<ArgumentNullException>(() => AiDeterministicTieBreaker.HashStringFnv1a(null!));
            Assert.Throws<ArgumentNullException>(() => AiDeterministicTieBreaker.CompareDescending(null!, AiTurnDecision.Hold(MapScale.Planet), WorldSeed.Default, 1, "c"));
            Assert.Throws<ArgumentNullException>(() => AiDeterministicTieBreaker.CompareDescending(AiTurnDecision.Hold(MapScale.Planet), null!, WorldSeed.Default, 1, "c"));
        }
    }

    [Test]
    public void ExactUtilityScoresAndExactBoundariesAreVerifiedAcrossAllFourPlanners()
    {
        var dimensions = new HexMapDimensions(16, 12, wrapsEastWest: false);
        TerrainKind[] terrain = CreateGrassland(dimensions);
        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        var borderGrid = new BorderGrid(dimensions);

        // 1. Exact ExplorationPlanner utility formula:
        // ExploreWeight(Mercantile)=9. Reveal radius 1 around (5,5) -> neighbors at dist 1 each have 3 unexplored neighbors.
        // Expected utility for dist 1 candidate with 3 unexplored neighbors: (3 * 9) + (12 - 1) = 38.
        HexCoord expStart = HexCoord.FromOffset(5, 5);
        var expRival = new RivalNationState("r-exp", "Exp", "#F59E0B", AiStrategyProfile.Mercantile, dimensions, expStart);
        expRival.FogGrid.DimVisibleToExplored();
        var expOnlyFog = new RivalNationState("r-exp2", "Exp2", "#F59E0B", AiStrategyProfile.Mercantile, dimensions, expStart);
        // Settler reveals radius 2 (37 hexes), outer ring at dist 2 has 3 unexplored neighbors & cost 2 -> 3*9 + (12-2) = 37.
        var expView = new FogFilteredPlanetView(dimensions, expOnlyFog, terrain, deposits, borderGrid);
        IReadOnlyList<AiTurnDecision> expDecisions = ExplorationPlanner.PlanPlanet(expView);
        AiTurnDecision bestExp = expDecisions.OrderByDescending(d => d.UtilityScore).First();

        // 2. Exact ExpansionAndEconomyPlanner UpgradeToCity & MoveToDeposit & LaunchSpaceMission boundaries:
        // Exact cost Food=10, Materials=8 must succeed; Food=9 or Materials=7 must NOT emit UpgradeToCity.
        HexCoord site = HexCoord.FromOffset(4, 4);
        var exactUpgrade = new RivalNationState("r-u1", "U1", "#F59E0B", AiStrategyProfile.Mercantile, dimensions, site, new ResourceStockpile(food: 10, materials: 8));
        exactUpgrade.TryFoundCamp(dimensions);
        var u1Decisions = ExpansionAndEconomyPlanner.PlanPlanet(new FogFilteredPlanetView(dimensions, exactUpgrade, terrain, deposits, borderGrid));
        // Mercantile: EconomyWeight=14, ExpandWeight=9 -> 14*5 + 9*3 + localYield(7)*2 = 70 + 27 + 14 = 111.
        AiTurnDecision upgradeDecision = u1Decisions.Single(d => d.ActionKind == AiActionKind.UpgradeToCity);

        var shortFood = new RivalNationState("r-u2", "U2", "#F59E0B", AiStrategyProfile.Mercantile, dimensions, site, new ResourceStockpile(food: 9, materials: 8));
        shortFood.TryFoundCamp(dimensions);
        var u2Decisions = ExpansionAndEconomyPlanner.PlanPlanet(new FogFilteredPlanetView(dimensions, shortFood, terrain, deposits, borderGrid));

        // Exact Space Launch boundary: Energy=6, Materials=6 succeeds; Energy=5 fails.
        var exactSpace = new RivalNationState("r-sp1", "Sp1", "#A855F7", AiStrategyProfile.Scientific, dimensions, site, new ResourceStockpile(energy: 6, materials: 6), hasSpaceport: true);
        exactSpace.TryFoundCamp(dimensions);
        exactSpace.TryUpgradeCampToCity(dimensions, site);
        var sp1Decisions = ExpansionAndEconomyPlanner.PlanPlanet(new FogFilteredPlanetView(dimensions, exactSpace, terrain, deposits, borderGrid));
        // Scientific: SpaceWeight=15, EconomyWeight=11 -> 15*5 + 11*2 = 97.
        AiTurnDecision sp1Launch = sp1Decisions.Single(d => d.ActionKind == AiActionKind.LaunchSpaceMission);

        var shortEnergy = new RivalNationState("r-sp2", "Sp2", "#A855F7", AiStrategyProfile.Scientific, dimensions, site, new ResourceStockpile(energy: 5, materials: 6), hasSpaceport: true);
        shortEnergy.TryFoundCamp(dimensions);
        shortEnergy.TryUpgradeCampToCity(dimensions, site);
        var sp2Decisions = ExpansionAndEconomyPlanner.PlanPlanet(new FogFilteredPlanetView(dimensions, shortEnergy, terrain, deposits, borderGrid));

        // 3. Exact BorderAndDefensePlanner boundary: Materials == 4 succeeds; Materials == 3 fails; Fortress DefenseWeight=15 -> 15*4 + 10 = 70.
        var exactBorder = new RivalNationState("r-b1", "B1", "#EF4444", AiStrategyProfile.Fortress, dimensions, site, new ResourceStockpile(materials: 4));
        exactBorder.TryFoundCamp(dimensions);
        var b1Decisions = BorderAndDefensePlanner.PlanPlanet(new FogFilteredPlanetView(dimensions, exactBorder, terrain, deposits, borderGrid));
        AiTurnDecision bestBorder = b1Decisions.OrderByDescending(d => d.UtilityScore).First();

        var shortMatBorder = new RivalNationState("r-b2", "B2", "#EF4444", AiStrategyProfile.Fortress, dimensions, site, new ResourceStockpile(materials: 3));
        shortMatBorder.TryFoundCamp(dimensions);
        var b2Decisions = BorderAndDefensePlanner.PlanPlanet(new FogFilteredPlanetView(dimensions, shortMatBorder, terrain, deposits, borderGrid));

        // 4. Exact DiplomacyPlanner utility & relation score assertions:
        // Mercantile (Trade=14) vs Open crossing (+4) at proximity 1 (+2) + strategy (+3) = +9 -> OpenTrade (no, 0+9=9 < 15 -> Neutral, isFirstContact=true -> 14*2 + 9 + 14 = 51).
        // With starting score 10 -> 10+9=19 >= 15 -> stanceChanged to OpenTrade -> 14*4 + 22 = 78!
        var dipActor = new RivalNationState("r-d1", "D1", "#F59E0B", AiStrategyProfile.Mercantile, dimensions, site);
        dipActor.SetRelation(new DiplomaticRelation("p-1", 10, DiplomaticStance.Neutral, 1));
        var dipView = new FogFilteredPlanetView(
            dimensions,
            dipActor,
            terrain,
            deposits,
            borderGrid,
            [new KnownPolitySighting("p-1", null, [HexCoord.FromOffset(5, 4)], BorderCrossingRegime.Open)]);
        AiTurnDecision dipDecision = DiplomacyPlanner.PlanPlanet(dipView, turnNumber: 2).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(bestExp.ActionKind, Is.EqualTo(AiActionKind.ExploreFrontier));
            Assert.That(bestExp.UtilityScore, Is.EqualTo(37));

            Assert.That(upgradeDecision.UtilityScore, Is.EqualTo(111));
            Assert.That(u2Decisions.Any(d => d.ActionKind == AiActionKind.UpgradeToCity), Is.False);

            Assert.That(sp1Launch.UtilityScore, Is.EqualTo(97));
            Assert.That(sp2Decisions.Any(d => d.ActionKind == AiActionKind.LaunchSpaceMission), Is.False);

            Assert.That(bestBorder.ActionKind, Is.EqualTo(AiActionKind.BuildBorderLine));
            Assert.That(bestBorder.UtilityScore, Is.EqualTo(70));
            Assert.That(bestBorder.TargetBorderKind, Is.EqualTo(BorderTileKind.FortifiedLine));
            Assert.That(b2Decisions, Is.Empty);

            Assert.That(dipDecision.UtilityScore, Is.EqualTo(78));
            Assert.That(dipDecision.TargetStance, Is.EqualTo(DiplomaticStance.OpenTrade));
            Assert.That(dipDecision.TargetCrossingRegime, Is.EqualTo(BorderCrossingRegime.Open));
        }
    }

    [Test]
    public void SpacePlannersAndSessionEndTurnWithDeadSettlerAndPlayerCrossingExecuteExactStateTransitions()
    {
        var dimensions = new HexMapDimensions(12, 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrassland(dimensions);
        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        var borderGrid = new BorderGrid(dimensions);

        HexCoord playerStart = HexCoord.FromOffset(1, 1);
        HexCoord playerCrossing = HexCoord.FromOffset(2, 1);
        borderGrid.SetTile(playerCrossing, TileBorderState.ForCrossing(BorderCrossingRegime.Open));

        var session = new PlanetTurnSession(dimensions, terrain, borderGrid, playerStart);
        session.EnableRivalNations(WorldSeed.Default, rivalCount: 2, new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40));

        // Kill player settler by settling, then EndTurn to exercise playerSettlerCoord == null and ResolvePrimaryPlayerCrossingRegime(Open).
        Assert.That(session.TrySettle(), Is.True);
        session.EndTurn();
        Assert.That(session.TurnNumber, Is.EqualTo(2));
        Assert.That(session.RivalNations, Has.Count.EqualTo(2));

        // Space ExplorationPlanner distance == 4 vs distance == 5 boundary & exact utility check:
        var spaceDims = new HexMapDimensions(12, 8, wrapsEastWest: false);
        var spaceObjs = new SpaceObjectKind[spaceDims.TotalTiles];
        spaceObjs[(3 * spaceDims.Width) + 5] = SpaceObjectKind.Planet;
        spaceObjs[(3 * spaceDims.Width) + 7] = SpaceObjectKind.AsteroidBelt;
        var spaceDeps = new TileResourceDeposit?[spaceDims.TotalTiles];
        spaceDeps[(3 * spaceDims.Width) + 7] = new TileResourceDeposit(ResourceKind.SpaceMetals, 3, requiresSpaceport: true);

        var spRival = new RivalNationState(
            "r-sp-exact",
            "Helios",
            "#A855F7",
            AiStrategyProfile.Scientific,
            dimensions,
            playerStart,
            new ResourceStockpile(energy: 6, materials: 6),
            spaceDimensions: spaceDims,
            spaceProbeStart: HexCoord.FromOffset(1, 3),
            hasSpaceport: true);
        // Reveal (5, 3) (dist 4) and (6, 3) (dist 5).
        spRival.SpaceFogGrid!.RevealRadius(HexCoord.FromOffset(5, 3), 0);
        spRival.SpaceFogGrid.RevealRadius(HexCoord.FromOffset(6, 3), 0);
        var spaceView = new FogFilteredSpaceView(MapScale.StarSystem, spaceDims, spRival, spaceObjs, spaceDeps);
        IReadOnlyList<AiTurnDecision> spaceExp = ExplorationPlanner.PlanSpace(spaceView);

        // Exact LaunchSpaceMission score on Planet (5,3): Scientific SpaceWeight=15, EconomyWeight=11, ExpandWeight=8 -> 15*4 + 0 + 8*3 = 84.
        IReadOnlyList<AiTurnDecision> spaceEco = ExpansionAndEconomyPlanner.PlanSpace(spaceView);
        AiTurnDecision planetMission = spaceEco.Single(d => d.TargetCoord == HexCoord.FromOffset(5, 3));

        // Space ExplorationPlanner with dist 4 present and dist 5 excluded:
        using (Assert.EnterMultipleScope())
        {
            Assert.That(spaceExp.Any(d => d.TargetCoord == HexCoord.FromOffset(5, 3)), Is.True);
            Assert.That(spaceExp.Any(d => d.TargetCoord == HexCoord.FromOffset(6, 3)), Is.False);
            Assert.That(planetMission.UtilityScore, Is.EqualTo(84));
        }
    }
}
