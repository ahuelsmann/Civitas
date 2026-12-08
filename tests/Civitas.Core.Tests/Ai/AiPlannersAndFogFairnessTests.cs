using Civitas.Core.AI;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Ai;

[TestFixture]
internal sealed class AiPlannersAndFogFairnessTests
{
    private static TerrainKind[] CreateGrassland(HexMapDimensions dimensions)
    {
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        return terrain;
    }

    [Test]
    public void FogFairnessProofMutatingUnexploredTilesNeverAltersAnyPlannerOrEngineDecision()
    {
        var dimensions = new HexMapDimensions(16, 12, wrapsEastWest: true);
        TerrainKind[] terrainA = CreateGrassland(dimensions);
        TerrainKind[] terrainB = CreateGrassland(dimensions);
        var depositsA = new TileResourceDeposit?[dimensions.TotalTiles];
        var depositsB = new TileResourceDeposit?[dimensions.TotalTiles];
        var bordersA = new BorderGrid(dimensions);
        var bordersB = new BorderGrid(dimensions);

        HexCoord rivalStart = HexCoord.FromOffset(4, 5);
        var rivalA = new RivalNationState(
            "rival-aurelia",
            "Aurelia",
            "#F59E0B",
            AiStrategyProfile.Mercantile,
            dimensions,
            rivalStart,
            new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40));
        var rivalB = new RivalNationState(
            "rival-aurelia",
            "Aurelia",
            "#F59E0B",
            AiStrategyProfile.Mercantile,
            dimensions,
            rivalStart,
            new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40));

        // Put a revealed deposit at distance 1 so ExpansionAndEconomyPlanner also runs over revealed tiles.
        depositsA[(5 * dimensions.Width) + 5] = new TileResourceDeposit(ResourceKind.Food, 3);
        depositsB[(5 * dimensions.Width) + 5] = new TileResourceDeposit(ResourceKind.Food, 3);

        // Mutate every single Unexplored tile in scenario B: Mountains, high-yield deposits, borders, and an unseen enemy!
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                if (rivalA.FogGrid.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    int idx = (row * dimensions.Width) + col;
                    terrainB[idx] = (col + row) % 2 == 0 ? TerrainKind.Mountain : TerrainKind.Ocean;
                    depositsB[idx] = new TileResourceDeposit(ResourceKind.Materials, 9);
                    bordersB.SetTile(col, row, TileBorderState.ForCrossing(BorderCrossingRegime.Closed));
                }
            }
        }

        HexCoord hiddenEnemyUnit = HexCoord.FromOffset(12, 8);
        HexCoord hiddenEnemyCity = HexCoord.FromOffset(13, 8);
        Assert.That(rivalA.FogGrid.GetVisibility(hiddenEnemyUnit), Is.EqualTo(VisibilityState.Unexplored));

        var sightingsA = new KnownPolitySighting[]
        {
            new(AiSimulationCoordinator.PlayerCivilizationId, null, []),
        };
        var sightingsB = new KnownPolitySighting[]
        {
            new(AiSimulationCoordinator.PlayerCivilizationId, hiddenEnemyUnit, [hiddenEnemyCity], BorderCrossingRegime.Closed),
        };

        var viewA = new FogFilteredPlanetView(dimensions, rivalA, terrainA, depositsA, bordersA, sightingsA);
        var viewB = new FogFilteredPlanetView(dimensions, rivalB, terrainB, depositsB, bordersB, sightingsB);

        IReadOnlyList<AiTurnDecision> expA = ExplorationPlanner.PlanPlanet(viewA);
        IReadOnlyList<AiTurnDecision> expB = ExplorationPlanner.PlanPlanet(viewB);
        IReadOnlyList<AiTurnDecision> ecoA = ExpansionAndEconomyPlanner.PlanPlanet(viewA);
        IReadOnlyList<AiTurnDecision> ecoB = ExpansionAndEconomyPlanner.PlanPlanet(viewB);
        IReadOnlyList<AiTurnDecision> brdA = BorderAndDefensePlanner.PlanPlanet(viewA);
        IReadOnlyList<AiTurnDecision> brdB = BorderAndDefensePlanner.PlanPlanet(viewB);
        IReadOnlyList<AiTurnDecision> dipA = DiplomacyPlanner.PlanPlanet(viewA, turnNumber: 1);
        IReadOnlyList<AiTurnDecision> dipB = DiplomacyPlanner.PlanPlanet(viewB, turnNumber: 1);

        AiTurnDecision winA = DeterministicAiEngine.EvaluatePlanetTurn(viewA, WorldSeed.Default, turnNumber: 1);
        AiTurnDecision winB = DeterministicAiEngine.EvaluatePlanetTurn(viewB, WorldSeed.Default, turnNumber: 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(expB, Is.EqualTo(expA));
            Assert.That(ecoB, Is.EqualTo(ecoA));
            Assert.That(brdB, Is.EqualTo(brdA));
            Assert.That(dipB, Is.EqualTo(dipA));
            Assert.That(dipA, Is.Empty);
            Assert.That(winB, Is.EqualTo(winA));
            Assert.That(viewB.ObservedPolities, Is.Empty);
            Assert.That(viewB.TryGetRevealedTerrain(hiddenEnemyUnit, out _), Is.False);
            Assert.That(viewB.TryGetRevealedDeposit(hiddenEnemyUnit, out _), Is.False);
            Assert.That(viewB.TryGetRevealedBorder(hiddenEnemyUnit, out _), Is.False);
        }
    }

    [Test]
    public void FogFairnessHidesMobileUnitOnExploredButNotVisibleTile()
    {
        var dimensions = new HexMapDimensions(12, 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrassland(dimensions);
        HexCoord start = HexCoord.FromOffset(2, 5);
        var rival = new RivalNationState("rival-a", "Aurelia", "#F59E0B", AiStrategyProfile.Mercantile, dimensions, start);

        // Reveal (6,5) as Explored (not Visible) by revealing then dimming and refreshing at (2,5).
        HexCoord exploredOnlyCoord = HexCoord.FromOffset(6, 5);
        rival.FogGrid.RevealRadius(exploredOnlyCoord, 0);
        rival.RefreshVision(dimensions);

        Assert.That(rival.FogGrid.GetVisibility(exploredOnlyCoord), Is.EqualTo(VisibilityState.Explored));

        var view = new FogFilteredPlanetView(
            dimensions,
            rival,
            terrain,
            otherPolities: [new KnownPolitySighting(AiSimulationCoordinator.PlayerCivilizationId, exploredOnlyCoord, [])]);

        Assert.That(view.ObservedPolities, Is.Empty);
    }

    [Test]
    public void BorderAndDefensePlannerBuildsContiguousBordersAndShiftsCrossingRegimeOnWar()
    {
        var dimensions = new HexMapDimensions(12, 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrassland(dimensions);
        var borderGrid = new BorderGrid(dimensions);
        HexCoord start = HexCoord.FromOffset(4, 5);

        var rival = new RivalNationState(
            "rival-valkyria",
            "Valkyria Citadel",
            "#EF4444",
            AiStrategyProfile.Fortress,
            dimensions,
            start,
            new ResourceStockpile(food: 5, materials: 20));
        rival.TryFoundCamp(dimensions);

        // Build first border tile.
        var view1 = new FogFilteredPlanetView(dimensions, rival, terrain, borderGrid: borderGrid);
        IReadOnlyList<AiTurnDecision> firstCandidates = BorderAndDefensePlanner.PlanPlanet(view1);
        Assert.That(firstCandidates.Any(c => c.ActionKind == AiActionKind.BuildBorderLine && c.TargetBorderKind == BorderTileKind.FortifiedLine), Is.True);

        // Add one border tile and declare War; planner should propose BorderCrossing (Closed) or update existing crossing to Closed.
        HexCoord crossingCoord = HexCoord.FromOffset(5, 5);
        borderGrid.SetTile(crossingCoord, TileBorderState.ForCrossing(BorderCrossingRegime.Open));
        rival.AddOwnedBorderCoord(crossingCoord);
        rival.SetRelation(new DiplomaticRelation(AiSimulationCoordinator.PlayerCivilizationId, -80, DiplomaticStance.War, 2));

        var sightings = new KnownPolitySighting[]
        {
            new(AiSimulationCoordinator.PlayerCivilizationId, null, [HexCoord.FromOffset(5, 4)], BorderCrossingRegime.Open),
        };
        var view2 = new FogFilteredPlanetView(dimensions, rival, terrain, borderGrid: borderGrid, otherPolities: sightings);
        IReadOnlyList<AiTurnDecision> warCandidates = BorderAndDefensePlanner.PlanPlanet(view2);

        Assert.That(
            warCandidates.Any(c =>
                c.ActionKind == AiActionKind.ConfigureBorderCrossing &&
                c.TargetCoord == crossingCoord &&
                c.TargetCrossingRegime == BorderCrossingRegime.Closed),
            Is.True);
    }

    [Test]
    public void SpaceScalePlannersOperateUnderStrictFogIsolationAcrossStarSystemAndGalaxy()
    {
        var spaceDimensions = new HexMapDimensions(11, 9, wrapsEastWest: false);
        StarSystemMap starSystem = StarSystemGenerator.Generate(spaceDimensions, WorldSeed.Default);
        GalaxyMap galaxy = GalaxyGenerator.Generate(spaceDimensions, WorldSeed.Default);

        HexCoord probeStart = starSystem.EarthCoord;
        var rival = new RivalNationState(
            "rival-helios",
            "Helios Continuum",
            "#A855F7",
            AiStrategyProfile.Scientific,
            new HexMapDimensions(10, 8),
            HexCoord.FromOffset(2, 2),
            new ResourceStockpile(food: 20, materials: 20, energy: 20, credits: 30),
            spaceDimensions: spaceDimensions,
            spaceProbeStart: probeStart,
            hasSpaceport: true);

        // Reveal Moon and an outer tile in rival's space fog.
        rival.SpaceFogGrid!.RevealRadius(starSystem.MoonCoord, 1);

        var sysObjectsA = starSystem.ToObjectArray();
        var sysObjectsB = starSystem.ToObjectArray();
        // Mutate unexplored space hexes in B; Fog-filtered planning must stay invariant.
        for (int i = 0; i < sysObjectsB.Length; i++)
        {
            int col = i % spaceDimensions.Width;
            int row = i / spaceDimensions.Width;
            if (rival.SpaceFogGrid.GetVisibility(col, row) == VisibilityState.Unexplored)
            {
                sysObjectsB[i] = SpaceObjectKind.JumpGate;
            }
        }

        var spaceBorders = new BorderGrid(spaceDimensions);
        var viewA = new FogFilteredSpaceView(
            MapScale.StarSystem,
            spaceDimensions,
            rival,
            sysObjectsA,
            starSystem.ToResourceDepositArray(),
            spaceBorders,
            [new ObservedPolityPresence(AiSimulationCoordinator.PlayerCivilizationId, null, [starSystem.EarthCoord], BorderCrossingRegime.Open)]);
        var viewB = new FogFilteredSpaceView(
            MapScale.StarSystem,
            spaceDimensions,
            rival,
            sysObjectsB,
            starSystem.ToResourceDepositArray(),
            spaceBorders,
            [new ObservedPolityPresence(AiSimulationCoordinator.PlayerCivilizationId, null, [starSystem.EarthCoord], BorderCrossingRegime.Open)]);

        AiTurnDecision sysWinA = DeterministicAiEngine.EvaluateSpaceTurn(viewA, WorldSeed.Default, turnNumber: 3);
        AiTurnDecision sysWinB = DeterministicAiEngine.EvaluateSpaceTurn(viewB, WorldSeed.Default, turnNumber: 3);
        IReadOnlyList<AiTurnDecision> sysExp = ExplorationPlanner.PlanSpace(viewA);
        IReadOnlyList<AiTurnDecision> sysEco = ExpansionAndEconomyPlanner.PlanSpace(viewA);
        IReadOnlyList<AiTurnDecision> sysBrd = BorderAndDefensePlanner.PlanSpace(viewA);
        IReadOnlyList<AiTurnDecision> sysDip = DiplomacyPlanner.PlanSpace(viewA, turnNumber: 3);

        var galaxyView = new FogFilteredSpaceView(
            MapScale.Galaxy,
            spaceDimensions,
            rival,
            galaxy.ToObjectArray(),
            borderGrid: spaceBorders);
        AiTurnDecision galWin = DeterministicAiEngine.ExecuteSpaceTurn(
            rival,
            MapScale.Galaxy,
            spaceDimensions,
            galaxy.Objects,
            deposits: null,
            spaceBorders,
            WorldSeed.Default,
            turnNumber: 4);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sysWinB, Is.EqualTo(sysWinA));
            Assert.That(sysExp, Is.Not.Empty);
            Assert.That(sysEco, Is.Not.Empty);
            Assert.That(sysBrd, Is.Not.Empty);
            Assert.That(sysDip, Is.Not.Empty);
            Assert.That(galaxyView.Scale, Is.EqualTo(MapScale.Galaxy));
            Assert.That(galWin.Scale, Is.EqualTo(MapScale.Galaxy));
            Assert.That(rival.LastSpaceDecision, Is.EqualTo(galWin));
        }
    }

    [Test]
    public void PlannersValidateArgumentsAndCoverNonWrappingSpaceDepositsAndDiplomacyTransitions()
    {
        var nonWrapDims = new HexMapDimensions(8, 6, wrapsEastWest: false);
        var terrain = CreateGrassland(nonWrapDims);
        var deposits = new TileResourceDeposit?[nonWrapDims.TotalTiles];
        deposits[(3 * nonWrapDims.Width) + 4] = new TileResourceDeposit(ResourceKind.Materials, 3);
        var borderGrid = new BorderGrid(nonWrapDims);
        HexCoord start = HexCoord.FromOffset(2, 3);

        var rival = new RivalNationState(
            "rival-mer",
            "Aurelia",
            "#F59E0B",
            AiStrategyProfile.Mercantile,
            nonWrapDims,
            start,
            new ResourceStockpile(food: 25, materials: 25, energy: 25, credits: 25),
            spaceDimensions: nonWrapDims,
            spaceProbeStart: HexCoord.FromOffset(2, 2),
            hasSpaceport: true);

        // Reveal deposit and check MoveToDeposit + FoundCamp + UpgradeToCity + LaunchSpaceMission.
        var view = new FogFilteredPlanetView(
            nonWrapDims,
            rival,
            terrain,
            deposits,
            borderGrid,
            [
                new KnownPolitySighting("rival-mer", start, [start]),
                new KnownPolitySighting(AiSimulationCoordinator.PlayerCivilizationId, HexCoord.FromOffset(3, 3), [HexCoord.FromOffset(4, 3)], BorderCrossingRegime.Open),
                new KnownPolitySighting("rival-closed", null, [HexCoord.FromOffset(3, 2)], BorderCrossingRegime.Closed),
            ]);

        IReadOnlyList<AiTurnDecision> ecoCandidates = ExpansionAndEconomyPlanner.PlanPlanet(view);
        IReadOnlyList<AiTurnDecision> dipCandidates = DiplomacyPlanner.PlanPlanet(view, turnNumber: 1);

        rival.TryFoundCamp(nonWrapDims);
        rival.TryUpgradeCampToCity(nonWrapDims, start);
        var cityView = new FogFilteredPlanetView(nonWrapDims, rival, terrain, deposits, borderGrid);
        IReadOnlyList<AiTurnDecision> launchCandidates = ExpansionAndEconomyPlanner.PlanPlanet(cityView);

        // Border planner: verify max border cap & contiguous crossing creation on Planet and Space.
        borderGrid.SetTile(HexCoord.FromOffset(3, 3), TileBorderState.ForStructure(BorderTileKind.Fence));
        rival.AddOwnedBorderCoord(HexCoord.FromOffset(3, 3));
        var borderView = new FogFilteredPlanetView(nonWrapDims, rival, terrain, deposits, borderGrid);
        IReadOnlyList<AiTurnDecision> crossingBuildCandidates = BorderAndDefensePlanner.PlanPlanet(borderView);

        // Space border crossing update (non-matching regime -> ConfigureBorderCrossing).
        var spaceObjects = new SpaceObjectKind[nonWrapDims.TotalTiles];
        spaceObjects[(2 * nonWrapDims.Width) + 2] = SpaceObjectKind.JumpGate;
        spaceObjects[(2 * nonWrapDims.Width) + 3] = SpaceObjectKind.Planet;
        var spaceBorders = new BorderGrid(nonWrapDims);
        spaceBorders.SetTile(HexCoord.FromOffset(2, 2), TileBorderState.ForCrossing(BorderCrossingRegime.Closed));
        var spaceView = new FogFilteredSpaceView(
            MapScale.StarSystem,
            nonWrapDims,
            rival,
            spaceObjects,
            deposits,
            spaceBorders,
            [new ObservedPolityPresence(AiSimulationCoordinator.PlayerCivilizationId, null, [HexCoord.FromOffset(2, 3)], BorderCrossingRegime.Open)]);
        // Unowned space crossing must NOT be overwritten; once owned, rival reconfigures it.
        Assert.That(BorderAndDefensePlanner.PlanSpace(spaceView).Any(c => c.ActionKind == AiActionKind.ConfigureBorderCrossing), Is.False);
        rival.AddOwnedSpaceBorderCoord(HexCoord.FromOffset(2, 2));
        IReadOnlyList<AiTurnDecision> spaceBorderCandidates = BorderAndDefensePlanner.PlanSpace(spaceView);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(view.GetWrappedDistance(start, HexCoord.FromOffset(4, 3)), Is.EqualTo(2));
            Assert.That(ecoCandidates.Any(c => c.ActionKind == AiActionKind.MoveToDeposit), Is.True);
            Assert.That(ecoCandidates.Any(c => c.ActionKind == AiActionKind.FoundCamp), Is.True);
            Assert.That(dipCandidates.Any(c => c.TargetCivId == AiSimulationCoordinator.PlayerCivilizationId), Is.True);
            Assert.That(dipCandidates.Any(c => c.TargetCivId == "rival-closed"), Is.True);
            Assert.That(launchCandidates.Any(c => c.ActionKind == AiActionKind.LaunchSpaceMission), Is.True);
            Assert.That(crossingBuildCandidates.Any(c => c.ActionKind == AiActionKind.ConfigureBorderCrossing), Is.True);
            Assert.That(spaceBorderCandidates.Any(c => c.ActionKind == AiActionKind.ConfigureBorderCrossing), Is.True);

            // Validation guards
            Assert.Throws<ArgumentException>(() => new FogFilteredPlanetView(nonWrapDims, rival, [TerrainKind.Grassland]));
            Assert.Throws<ArgumentException>(() => new FogFilteredPlanetView(nonWrapDims, rival, terrain, new TileResourceDeposit?[1]));
            Assert.Throws<ArgumentException>(() => new FogFilteredPlanetView(nonWrapDims, rival, terrain, deposits, new BorderGrid(new HexMapDimensions(4, 4))));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FogFilteredSpaceView(MapScale.Planet, nonWrapDims, rival, spaceObjects));
            Assert.Throws<ArgumentException>(() => new FogFilteredSpaceView(MapScale.StarSystem, new HexMapDimensions(4, 4), rival, new SpaceObjectKind[16]));
            Assert.Throws<ArgumentException>(() => new FogFilteredSpaceView(MapScale.StarSystem, nonWrapDims, rival, spaceObjects, new TileResourceDeposit?[1]));
            Assert.Throws<ArgumentException>(() => new FogFilteredSpaceView(MapScale.StarSystem, nonWrapDims, rival, spaceObjects, deposits, new BorderGrid(new HexMapDimensions(4, 4))));
            Assert.Throws<ArgumentException>(() => new FogFilteredSpaceView(MapScale.StarSystem, nonWrapDims, rival, [SpaceObjectKind.Empty]));
        }
    }
}
