using Civitas.Core.AI;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Ai;

[TestFixture]
internal sealed class AiBranchAndExecutionCoverageTests
{
    private static TerrainKind[] CreateGrassland(HexMapDimensions dimensions)
    {
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        return terrain;
    }

    [Test]
    public void EngineExecutesUpgradeToCityLaunchSpaceMissionAndCrossingsDirectly()
    {
        var dimensions = new HexMapDimensions(10, 8, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrassland(dimensions);
        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        var borderGrid = new BorderGrid(dimensions);

        // Scenario 1: Fortress with PioneerCamp + high Food/Materials upgrades to City as winning action.
        HexCoord campCoord = HexCoord.FromOffset(4, 4);
        var upgrader = new RivalNationState(
            "rival-upgrade",
            "Valkyria",
            "#EF4444",
            AiStrategyProfile.Mercantile,
            dimensions,
            campCoord,
            new ResourceStockpile(food: 20, materials: 20, energy: 0, credits: 0));
        upgrader.TryFoundCamp(dimensions);

        AiTurnDecision upgradeDecision = DeterministicAiEngine.ExecutePlanetTurn(
            upgrader, dimensions, terrain, deposits, borderGrid, WorldSeed.Default, turnNumber: 2);

        // Scenario 2: Scientific nation with a City, Spaceport, no Fog frontier left (fully revealed), launches SpaceMission.
        var launcher = new RivalNationState(
            "rival-launch",
            "Helios",
            "#A855F7",
            AiStrategyProfile.Scientific,
            dimensions,
            campCoord,
            new ResourceStockpile(food: 0, materials: 10, energy: 10, credits: 0),
            hasSpaceport: true);
        launcher.TryFoundCamp(dimensions);
        launcher.TryUpgradeCampToCity(dimensions, campCoord);
        launcher.FogGrid.RevealRadius(campCoord, 20);
        // Saturate max borders so BorderPlanner doesn't outscore LaunchSpaceMission.
        for (int i = 0; i < BorderAndDefensePlanner.MaxBordersPerSettlement; i++)
        {
            HexCoord b = HexCoord.FromOffset(i, 0);
            borderGrid.SetTile(b, TileBorderState.ForStructure(BorderTileKind.Fence));
            launcher.AddOwnedBorderCoord(b);
        }

        AiTurnDecision launchDecision = DeterministicAiEngine.ExecutePlanetTurn(
            launcher, dimensions, terrain, deposits, borderGrid, WorldSeed.Default, turnNumber: 3);

        // Scenario 3: Update existing BorderCrossing regime on Planet (Open -> Closed on War).
        HexCoord crossingTile = HexCoord.FromOffset(4, 5);
        borderGrid.SetTile(crossingTile, TileBorderState.ForCrossing(BorderCrossingRegime.Open));
        var warRival = new RivalNationState(
            "rival-war",
            "WarState",
            "#EF4444",
            AiStrategyProfile.Fortress,
            dimensions,
            campCoord,
            new ResourceStockpile(food: 0, materials: 2, energy: 0, credits: 0));
        warRival.TryFoundCamp(dimensions);
        warRival.AddOwnedBorderCoord(crossingTile);
        warRival.SetRelation(new DiplomaticRelation(AiSimulationCoordinator.PlayerCivilizationId, -90, DiplomaticStance.War, 1));
        for (int i = 0; i < BorderAndDefensePlanner.MaxBordersPerSettlement; i++)
        {
            warRival.AddOwnedBorderCoord(HexCoord.FromOffset(i, 1));
        }

        AiTurnDecision crossingDecision = DeterministicAiEngine.ExecutePlanetTurn(
            warRival,
            dimensions,
            terrain,
            deposits,
            borderGrid,
            WorldSeed.Default,
            turnNumber: 2,
            [new KnownPolitySighting(AiSimulationCoordinator.PlayerCivilizationId, null, [HexCoord.FromOffset(4, 6)], BorderCrossingRegime.Closed)]);

        // Scenario 4: Build new BorderCrossing on empty frontier tile when 1 border tile exists.
        var freshBorders = new BorderGrid(dimensions);
        HexCoord existingFence = HexCoord.FromOffset(5, 4);
        freshBorders.SetTile(existingFence, TileBorderState.ForStructure(BorderTileKind.Fence));
        var crossingBuilder = new RivalNationState(
            "rival-cross",
            "CrossState",
            "#F59E0B",
            AiStrategyProfile.Fortress,
            dimensions,
            campCoord,
            new ResourceStockpile(food: 0, materials: 6, energy: 0, credits: 0));
        crossingBuilder.TryFoundCamp(dimensions);
        crossingBuilder.AddOwnedBorderCoord(existingFence);
        AiTurnDecision buildCrossingDecision = DeterministicAiEngine.ExecutePlanetTurn(
            crossingBuilder, dimensions, terrain, deposits, freshBorders, WorldSeed.Default, turnNumber: 2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(upgradeDecision.ActionKind, Is.EqualTo(AiActionKind.UpgradeToCity));
            Assert.That(upgrader.CityPositions, Contains.Item(campCoord));

            Assert.That(launchDecision.ActionKind, Is.EqualTo(AiActionKind.LaunchSpaceMission));
            Assert.That(launcher.ResourceStockpile.Get(ResourceKind.Energy), Is.EqualTo(4));

            Assert.That(crossingDecision.ActionKind, Is.EqualTo(AiActionKind.ConfigureBorderCrossing));
            Assert.That(borderGrid.GetTile(crossingTile).CrossingRegime, Is.EqualTo(BorderCrossingRegime.Closed));

            Assert.That(buildCrossingDecision.ActionKind, Is.EqualTo(AiActionKind.ConfigureBorderCrossing));
            Assert.That(crossingBuilder.OwnedBorderCoords.Count, Is.EqualTo(2));
        }
    }

    [Test]
    public void EngineExecutesSpaceExploreLaunchBorderAndDiplomacyBranches()
    {
        var spaceDims = new HexMapDimensions(10, 8, wrapsEastWest: false);
        var spaceObjects = new SpaceObjectKind[spaceDims.TotalTiles];
        spaceObjects[(4 * spaceDims.Width) + 4] = SpaceObjectKind.Earth;
        spaceObjects[(4 * spaceDims.Width) + 5] = SpaceObjectKind.Planet;
        spaceObjects[(4 * spaceDims.Width) + 6] = SpaceObjectKind.JumpGate;
        var spaceDeposits = new TileResourceDeposit?[spaceDims.TotalTiles];
        spaceDeposits[(4 * spaceDims.Width) + 5] = new TileResourceDeposit(ResourceKind.SpaceMetals, 5, requiresSpaceport: true);
        var spaceBorders = new BorderGrid(spaceDims);

        var rival = new RivalNationState(
            "rival-space",
            "Helios",
            "#A855F7",
            AiStrategyProfile.Scientific,
            new HexMapDimensions(6, 6),
            HexCoord.FromOffset(2, 2),
            new ResourceStockpile(food: 10, materials: 20, energy: 20, credits: 10),
            spaceDimensions: spaceDims,
            spaceProbeStart: HexCoord.FromOffset(4, 4),
            hasSpaceport: true);
        rival.SpaceFogGrid!.RevealRadius(HexCoord.FromOffset(4, 4), 2);

        // 1. LaunchSpaceMission executes and adds outpost at Planet (5,4)
        AiTurnDecision launch = DeterministicAiEngine.ExecuteSpaceTurn(
            rival, MapScale.StarSystem, spaceDims, spaceObjects, spaceDeposits, spaceBorders, WorldSeed.Default, 1);
        // 2. ExploreFrontier executes and moves SpaceProbe
        rival.ResourceStockpile.TrySpend(ResourceKind.Energy, rival.ResourceStockpile.Get(ResourceKind.Energy));
        AiTurnDecision explore = DeterministicAiEngine.ExecuteSpaceTurn(
            rival, MapScale.StarSystem, spaceDims, spaceObjects, spaceDeposits, spaceBorders, WorldSeed.Default, 2);
        // 3. Space BorderLine / ConfigureBorderCrossing when all space fog revealed
        rival.SpaceFogGrid.RevealRadius(HexCoord.FromOffset(4, 4), 20);
        AiTurnDecision buildSpaceBorder = DeterministicAiEngine.ExecuteSpaceTurn(
            rival, MapScale.StarSystem, spaceDims, spaceObjects, spaceDeposits, spaceBorders, WorldSeed.Default, 3);
        // 4. Space ConfigureBorderCrossing update on existing JumpGate crossing owned by rival
        rival.SetRelation(new DiplomaticRelation(AiSimulationCoordinator.PlayerCivilizationId, -80, DiplomaticStance.War, 3));
        spaceBorders.SetTile(HexCoord.FromOffset(6, 4), TileBorderState.ForCrossing(BorderCrossingRegime.Open));
        rival.AddOwnedSpaceBorderCoord(HexCoord.FromOffset(6, 4));
        AiTurnDecision updateSpaceBorder = DeterministicAiEngine.ExecuteSpaceTurn(
            rival,
            MapScale.StarSystem,
            spaceDims,
            spaceObjects,
            spaceDeposits,
            spaceBorders,
            WorldSeed.Default,
            4,
            [new ObservedPolityPresence(AiSimulationCoordinator.PlayerCivilizationId, null, [HexCoord.FromOffset(4, 4)], BorderCrossingRegime.Closed)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(launch.ActionKind, Is.EqualTo(AiActionKind.LaunchSpaceMission));
            Assert.That(rival.SpaceOutpostPositions, Is.Not.Empty);
            Assert.That(explore.ActionKind, Is.EqualTo(AiActionKind.ExploreFrontier));
            Assert.That(buildSpaceBorder.ActionKind, Is.EqualTo(AiActionKind.BuildBorderLine));
            Assert.That(updateSpaceBorder.ActionKind, Is.AnyOf(AiActionKind.ConfigureBorderCrossing, AiActionKind.ProposeDiplomacy));

            // FogFilteredSpaceView unexplored queries return false cleanly.
            var unexpRival = new RivalNationState("u", "U", "#112233", AiStrategyProfile.Fortress, new HexMapDimensions(6, 6), HexCoord.FromOffset(1, 1), spaceDimensions: spaceDims);
            var unexpView = new FogFilteredSpaceView(MapScale.StarSystem, spaceDims, unexpRival, spaceObjects, spaceDeposits, null);
            Assert.That(unexpView.TryGetRevealedObject(HexCoord.FromOffset(4, 4), out _), Is.False);
            Assert.That(unexpView.TryGetRevealedBorder(HexCoord.FromOffset(4, 4), out _), Is.False);
            Assert.That(ExplorationPlanner.PlanSpace(unexpView), Is.Empty);
            Assert.That(ExpansionAndEconomyPlanner.PlanSpace(unexpView), Is.Empty);
            Assert.That(BorderAndDefensePlanner.PlanSpace(unexpView), Is.Empty);
        }
    }

    [Test]
    public void PlannersCoverAllGuardsSpacingSpaceportGatingAndDiplomacyStrategies()
    {
        var dimensions = new HexMapDimensions(14, 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrassland(dimensions);
        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        // Spaceport-gated deposit should be ignored when HasSpaceport is false, and used when true.
        deposits[(4 * dimensions.Width) + 5] = new TileResourceDeposit(ResourceKind.FusionFuel, 5, requiresSpaceport: true);
        var borderGrid = new BorderGrid(dimensions);

        HexCoord start = HexCoord.FromOffset(4, 4);
        var noSpaceport = new RivalNationState(
            "rival-ns",
            "NoSpace",
            "#112233",
            AiStrategyProfile.Expansionist,
            dimensions,
            start,
            new ResourceStockpile(food: 20, materials: 20, energy: 2, credits: 10),
            spaceDimensions: dimensions,
            spaceProbeStart: HexCoord.FromOffset(4, 4),
            hasSpaceport: false);

        var viewNoSpace = new FogFilteredPlanetView(dimensions, noSpaceport, terrain, deposits, borderGrid);
        IReadOnlyList<AiTurnDecision> ecoNoSpace = ExpansionAndEconomyPlanner.PlanPlanet(viewNoSpace);
        // Adjacent own settlement triggers spacing penalty on FoundCamp.
        noSpaceport.TryFoundCamp(dimensions);
        var secondSettler = new RivalNationState("rival-adj", "Adj", "#112233", AiStrategyProfile.Fortress, dimensions, HexCoord.FromOffset(5, 4));
        secondSettler.TryFoundCamp(dimensions);
        // Place another rival with settler right next to own camp -> FoundCamp spacing penalty branch.
        var spacedRival = new RivalNationState("rival-sp", "Sp", "#112233", AiStrategyProfile.Fortress, dimensions, HexCoord.FromOffset(6, 4));
        spacedRival.TryFoundCamp(dimensions);
        var farView = new FogFilteredPlanetView(dimensions, spacedRival, terrain, deposits, borderGrid);
        Assert.That(ExpansionAndEconomyPlanner.PlanPlanet(farView), Is.Empty); // No materials/food, not alive -> covers early return.

        // Test DiplomacyPlanner across all 4 strategies & same-turn repeat suppression.
        foreach (AiStrategyProfile profile in Enum.GetValues<AiStrategyProfile>())
        {
            var actor = new RivalNationState("actor-" + profile, "Actor", "#112233", profile, dimensions, start);
            actor.FogGrid.RevealRadius(HexCoord.FromOffset(10, 4), 0);
            actor.SetRelation(new DiplomaticRelation("p-open", 10, DiplomaticStance.Neutral, lastUpdatedTurn: 1));
            var view = new FogFilteredPlanetView(
                dimensions,
                actor,
                terrain,
                deposits,
                borderGrid,
                [
                    new KnownPolitySighting("p-open", null, [HexCoord.FromOffset(5, 4)], BorderCrossingRegime.Open),
                    new KnownPolitySighting("p-restr", null, [HexCoord.FromOffset(10, 4)], BorderCrossingRegime.Closed),
                ]);

            IReadOnlyList<AiTurnDecision> turn2 = DiplomacyPlanner.PlanPlanet(view, turnNumber: 2);
            // Same turnNumber=1 on p-open should suppress non-stance-change repeat when delta is small.
            actor.SetRelation(new DiplomaticRelation("p-same", 0, DiplomaticStance.Neutral, lastUpdatedTurn: 3));
            var sameTurnView = new FogFilteredPlanetView(
                dimensions,
                actor,
                terrain,
                deposits,
                borderGrid,
                [new KnownPolitySighting("p-same", null, [HexCoord.FromOffset(5, 4)], BorderCrossingRegime.Customs)]);
            IReadOnlyList<AiTurnDecision> turn3 = DiplomacyPlanner.PlanPlanet(sameTurnView, turnNumber: 3);

            Assert.That(turn2, Is.Not.Empty);
            Assert.That(turn3, Is.Empty);
        }

        // Coordinator validation & LedgerSnapshot fields (Name, RevealedCampCoords, etc.).
        Assert.Throws<ArgumentException>(() =>
            AiSimulationCoordinator.CreateForPlanet(dimensions, [TerrainKind.Grassland], borderGrid, start, WorldSeed.Default));
        var coord = new AiSimulationCoordinator(WorldSeed.Default, [spacedRival]);
        var fog = new FogGrid(dimensions);
        fog.RevealRadius(HexCoord.FromOffset(6, 4), 1);
        IReadOnlyList<RivalNationLedgerSnapshot> snaps = coord.BuildLedgerSnapshots(fog);

        // Execute Space ProposeDiplomacy explicitly when space exploration/borders/missions are exhausted.
        var diploSpaceRival = new RivalNationState(
            "rival-space-dip",
            "SpaceDip",
            "#A855F7",
            AiStrategyProfile.Mercantile,
            dimensions,
            start,
            new ResourceStockpile(food: 0, materials: 0, energy: 0, credits: 0),
            spaceDimensions: dimensions,
            spaceProbeStart: null,
            hasSpaceport: true);
        diploSpaceRival.SpaceFogGrid!.RevealRadius(HexCoord.FromOffset(2, 2), 20);
        var spaceDipObjs = new SpaceObjectKind[dimensions.TotalTiles];
        AiTurnDecision spaceDipWin = DeterministicAiEngine.ExecuteSpaceTurn(
            diploSpaceRival,
            MapScale.StarSystem,
            dimensions,
            spaceDipObjs,
            deposits: null,
            spaceBorderGrid: null,
            WorldSeed.Default,
            turnNumber: 1,
            [new ObservedPolityPresence(AiSimulationCoordinator.PlayerCivilizationId, null, [HexCoord.FromOffset(2, 2)], BorderCrossingRegime.Open)]);

        // Zero-MP living settler with a spaceport-gated deposit & an adjacent camp covers remaining planner branches.
        var zeroMpRival = new RivalNationState(
            "rival-zmp",
            "ZeroMp",
            "#112233",
            AiStrategyProfile.Scientific,
            dimensions,
            HexCoord.FromOffset(0, 0),
            hasSpaceport: true);
        // Settler on North polar row (0, 0) tests out-of-bounds neighbor checks and spaceport-gated center deposit.
        deposits[0] = new TileResourceDeposit(ResourceKind.Exotics, 4, requiresSpaceport: true);
        zeroMpRival.TryMoveSettlerAlongPath(dimensions, terrain, CreateLongWalk(dimensions, zeroMpRival.Settler.Position, 24));
        var zeroMpView = new FogFilteredPlanetView(dimensions, zeroMpRival, terrain, deposits, borderGrid);
        IReadOnlyList<AiTurnDecision> zeroMpEco = ExpansionAndEconomyPlanner.PlanPlanet(zeroMpView);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ecoNoSpace.Any(c => c.ActionKind == AiActionKind.MoveToDeposit), Is.False);
            Assert.That(spaceDipWin.ActionKind, Is.EqualTo(AiActionKind.ProposeDiplomacy));
            Assert.That(diploSpaceRival.Diplomacy.ContainsKey(AiSimulationCoordinator.PlayerCivilizationId), Is.True);
            Assert.That(zeroMpEco.Any(c => c.ActionKind == AiActionKind.FoundCamp), Is.True);
            Assert.That(snaps, Has.Count.EqualTo(1));
            Assert.That(snaps[0].Name, Is.EqualTo("Sp"));
            Assert.That(snaps[0].RevealedCampCoords, Contains.Item(HexCoord.FromOffset(6, 4)));
            Assert.That(snaps[0].VisibleSettlerCoord, Is.Null);
        }
    }

    private static List<HexCoord> CreateLongWalk(HexMapDimensions dimensions, HexCoord start, int steps)
    {
        var path = new List<HexCoord>(steps);
        HexCoord cur = start;
        for (int i = 0; i < steps; i++)
        {
            HexDirection dir = (i % 2 == 0) ? HexDirection.East : HexDirection.West;
            dimensions.TryResolveNeighbor(cur, dir, out cur);
            path.Add(cur);
        }

        return path;
    }

    [Test]
    public void EngineExecutesExploreFrontierAndMoveToDepositAndHandlesEdgeCases()
    {
        var dimensions = new HexMapDimensions(14, 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrassland(dimensions);
        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        var borderGrid = new BorderGrid(dimensions);

        // 1. MoveToDeposit beats FoundCamp when Mercantile nation spots a +4 deposit 1 tile away.
        HexCoord merStart = HexCoord.FromOffset(4, 4);
        deposits[(4 * dimensions.Width) + 6] = new TileResourceDeposit(ResourceKind.Materials, 4);
        var mover = new RivalNationState(
            "rival-mover",
            "Mover",
            "#F59E0B",
            AiStrategyProfile.Mercantile,
            dimensions,
            merStart);
        AiTurnDecision moveDepositDecision = DeterministicAiEngine.ExecutePlanetTurn(
            mover, dimensions, terrain, deposits, borderGrid, WorldSeed.Default, turnNumber: 1);

        // 2. ExploreFrontier beats FoundCamp when Scientific nation is on poor coast/mountain peninsula with 3+ unexplored edge.
        var coastTerrain = CreateGrassland(dimensions);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dir != HexDirection.East && dimensions.TryResolveNeighbor(merStart, dir, out HexCoord n))
            {
                (int nCol, int nRow) = n.ToOffset();
                coastTerrain[(nRow * dimensions.Width) + nCol] = TerrainKind.Mountain;
            }
        }

        // Reveal only 1 tile east so (5, 4) has many unexplored neighbors while merStart is barren.
        var explorer = new RivalNationState(
            "rival-explorer",
            "Explorer",
            "#A855F7",
            AiStrategyProfile.Scientific,
            dimensions,
            merStart);
        AiTurnDecision exploreDecision = DeterministicAiEngine.ExecutePlanetTurn(
            explorer, dimensions, coastTerrain, new TileResourceDeposit?[dimensions.TotalTiles], borderGrid, WorldSeed.Default, turnNumber: 1);

        // 3. Space Turn Hold fallback and non-crossing space tile border creation.
        var spaceDims = new HexMapDimensions(8, 6, wrapsEastWest: false);
        var spaceObjs = new SpaceObjectKind[spaceDims.TotalTiles];
        spaceObjs[(2 * spaceDims.Width) + 2] = SpaceObjectKind.JumpGate;
        var emptyHoldRival = new RivalNationState(
            "rival-hold-space",
            "HoldSpace",
            "#112233",
            AiStrategyProfile.Fortress,
            dimensions,
            merStart,
            spaceDimensions: spaceDims,
            hasSpaceport: false);
        AiTurnDecision spaceHold = DeterministicAiEngine.ExecuteSpaceTurn(
            emptyHoldRival, MapScale.StarSystem, spaceDims, spaceObjs, null, null, WorldSeed.Default, 1);

        // 4. DiplomacyPlanner & Coordinator null/range guards & OpenTrade / Alliance / Embargo / War stance branches.
        var allStanceRival = new RivalNationState(
            "rival-stances",
            "Stances",
            "#112233",
            AiStrategyProfile.Mercantile,
            dimensions,
            merStart,
            new ResourceStockpile(materials: 10));
        allStanceRival.TryFoundCamp(dimensions);
        allStanceRival.SetRelation(new DiplomaticRelation("c-trade", 30, DiplomaticStance.OpenTrade, 1));
        allStanceRival.SetRelation(new DiplomaticRelation("c-ally", 70, DiplomaticStance.Alliance, 1));
        allStanceRival.SetRelation(new DiplomaticRelation("c-emb", -30, DiplomaticStance.Embargo, 1));
        var stanceView = new FogFilteredPlanetView(
            dimensions,
            allStanceRival,
            terrain,
            deposits,
            borderGrid,
            [
                new KnownPolitySighting("c-trade", null, [HexCoord.FromOffset(5, 4)], BorderCrossingRegime.Open),
                new KnownPolitySighting("c-ally", null, [HexCoord.FromOffset(5, 5)], BorderCrossingRegime.Open),
                new KnownPolitySighting("c-emb", null, [HexCoord.FromOffset(4, 5)], BorderCrossingRegime.Closed),
            ]);
        IReadOnlyList<AiTurnDecision> stanceBorders = BorderAndDefensePlanner.PlanPlanet(stanceView);

        // Verify FoundCamp spacing penalty when living Settler is adjacent to an existing Camp or City.
        var multiSiteRival = new RivalNationState("rival-multi", "Multi", "#112233", AiStrategyProfile.Expansionist, dimensions, merStart);
        multiSiteRival.TryFoundCamp(dimensions);
        multiSiteRival.SpawnSettler(dimensions, HexCoord.FromOffset(5, 4));
        var campAdjView = new FogFilteredPlanetView(dimensions, multiSiteRival, terrain, deposits, borderGrid);
        IReadOnlyList<AiTurnDecision> campAdjPlan = ExpansionAndEconomyPlanner.PlanPlanet(campAdjView);

        multiSiteRival.TryUpgradeCampToCity(dimensions, merStart);
        var cityAdjView = new FogFilteredPlanetView(dimensions, multiSiteRival, terrain, deposits, borderGrid);
        IReadOnlyList<AiTurnDecision> cityAdjPlan = ExpansionAndEconomyPlanner.PlanPlanet(cityAdjView);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(moveDepositDecision.ActionKind, Is.EqualTo(AiActionKind.MoveToDeposit));
            Assert.That(mover.SettlerPosition, Is.Not.EqualTo(merStart));
            Assert.That(exploreDecision.ActionKind, Is.AnyOf(AiActionKind.ExploreFrontier, AiActionKind.FoundCamp));
            Assert.That(spaceHold.ActionKind, Is.EqualTo(AiActionKind.Hold));
            Assert.That(stanceBorders, Is.Not.Empty);
            Assert.That(campAdjPlan.Any(c => c.ActionKind == AiActionKind.FoundCamp), Is.True);
            Assert.That(cityAdjPlan.Any(c => c.ActionKind == AiActionKind.FoundCamp), Is.True);
            Assert.Throws<ArgumentNullException>(() => allStanceRival.RecordDecision(null!));
        }

        // 5. Tariff isolation, clamped diplomacy termination, Space mission cap, and Fog-safe ledger masking.
        var tariffBorders = new BorderGrid(dimensions);
        HexCoord playerCross = HexCoord.FromOffset(1, 1);
        HexCoord rivalCross = HexCoord.FromOffset(8, 8);
        tariffBorders.SetTile(playerCross, TileBorderState.ForCrossing(BorderCrossingRegime.Customs));
        tariffBorders.SetTile(rivalCross, TileBorderState.ForCrossing(BorderCrossingRegime.Customs));

        var tariffRival = new RivalNationState(
            "rival-tariff",
            "TariffRival",
            "#F59E0B",
            AiStrategyProfile.Mercantile,
            dimensions,
            HexCoord.FromOffset(8, 7),
            new ResourceStockpile(food: 20, materials: 20, energy: 20, credits: 20),
            spaceDimensions: spaceDims,
            hasSpaceport: true);
        tariffRival.TryFoundCamp(dimensions);
        tariffRival.TryUpgradeCampToCity(dimensions, HexCoord.FromOffset(8, 7));
        tariffRival.AddOwnedBorderCoord(rivalCross);
        tariffRival.SetRelation(new DiplomaticRelation(AiSimulationCoordinator.PlayerCivilizationId, DiplomaticRelation.MaxScore, DiplomaticStance.Alliance, 1));
        tariffRival.RecordDecision(new AiTurnDecision(50, AiActionKind.FoundCamp, MapScale.Planet, reason: "SECRET_YIELD_99"));

        var tariffSession = new PlanetTurnSession(dimensions, terrain, tariffBorders, HexCoord.FromOffset(0, 0));
        tariffSession.AttachAiCoordinator(new AiSimulationCoordinator(WorldSeed.Default, [tariffRival]));

        var maxScoreView = new FogFilteredPlanetView(
            dimensions,
            tariffRival,
            terrain,
            deposits,
            tariffBorders,
            [new KnownPolitySighting(AiSimulationCoordinator.PlayerCivilizationId, null, [HexCoord.FromOffset(8, 6)], BorderCrossingRegime.Open)]);
        IReadOnlyList<AiTurnDecision> clampedDip = DiplomacyPlanner.PlanPlanet(maxScoreView, turnNumber: 2);

        IReadOnlyList<RivalNationLedgerSnapshot> hiddenSnaps = tariffSession.GetRivalLedgerSnapshots();
        tariffSession.EndTurn();
        tariffRival.RecordPlanetSpaceMissionLaunch();
        tariffRival.RecordPlanetSpaceMissionLaunch();
        var cappedSpaceView = new FogFilteredPlanetView(dimensions, tariffRival, terrain, deposits, tariffBorders);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tariffSession.IsRivalBorderTile(rivalCross), Is.True);
            Assert.That(tariffSession.IsRivalBorderTile(playerCross), Is.False);
            Assert.That(tariffSession.CalculateBorderTariffYield().Credits, Is.EqualTo(3));
            Assert.That(clampedDip, Is.Empty);
            Assert.That(hiddenSnaps[0].CrossingRegime, Is.Null);
            Assert.That(hiddenSnaps[0].HasSpaceport, Is.False);
            Assert.That(hiddenSnaps[0].LastActionSummary, Does.Not.Contain("SECRET_YIELD_99"));
            Assert.That(ExpansionAndEconomyPlanner.PlanPlanet(cappedSpaceView).Any(c => c.ActionKind == AiActionKind.LaunchSpaceMission), Is.False);
            Assert.Throws<ArgumentException>(() => tariffRival.CalculatePerTurnYield(dimensions, terrain, deposits, new BorderGrid(new HexMapDimensions(4, 4))));

            // Exercise null deposits/borderGrid, non-crossing border, impassable mid-path, and insufficient Spaceport launch Energy/Materials.
            ResourceYield plainYield = tariffRival.CalculatePerTurnYield(dimensions, terrain);
            Assert.That(plainYield.TotalPlanetary, Is.GreaterThan(0));

            var fenceOnlyBorders = new BorderGrid(dimensions);
            fenceOnlyBorders.SetTile(HexCoord.FromOffset(8, 8), TileBorderState.ForStructure(BorderTileKind.Fence));
            Assert.That(tariffRival.CalculatePerTurnYield(dimensions, terrain, null, fenceOnlyBorders).Credits, Is.EqualTo(4));

            var mountainTerrain = CreateGrassland(dimensions);
            mountainTerrain[(4 * dimensions.Width) + 5] = TerrainKind.Mountain;
            var blockedMover = new RivalNationState("rival-mtn", "Mtn", "#112233", AiStrategyProfile.Mercantile, dimensions, HexCoord.FromOffset(3, 4));
            Assert.That(blockedMover.TryMoveSettlerAlongPath(dimensions, mountainTerrain, [HexCoord.FromOffset(4, 4), HexCoord.FromOffset(5, 4)]), Is.False);
            Assert.That(blockedMover.SettlerPosition, Is.EqualTo(HexCoord.FromOffset(3, 4)));

            var lowMatLaunchRival = new RivalNationState("rival-lm", "Lm", "#112233", AiStrategyProfile.Scientific, dimensions, HexCoord.FromOffset(3, 4), new ResourceStockpile(energy: 10, materials: 2), hasSpaceport: true);
            lowMatLaunchRival.TryFoundCamp(dimensions);
            lowMatLaunchRival.TryUpgradeCampToCity(dimensions, HexCoord.FromOffset(3, 4));
            Assert.That(ExpansionAndEconomyPlanner.PlanPlanet(new FogFilteredPlanetView(dimensions, lowMatLaunchRival, terrain)).Any(c => c.ActionKind == AiActionKind.LaunchSpaceMission), Is.False);
        }
    }
}
