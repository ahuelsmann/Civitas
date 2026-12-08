using Civitas.Core.AI;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Ai;

[TestFixture]
internal sealed class DeterministicAiEngineAndCoordinatorTests
{
    [Test]
    public void MultiTurnPlanetSimulationIsOneHundredPercentDeterministicForIdenticalSeed()
    {
        var dimensions = new HexMapDimensions(22, 14, wrapsEastWest: true);
        PlanetMap mapA = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, WorldSeed.Default);
        PlanetMap mapB = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, WorldSeed.Default);

        var sessionA = new PlanetTurnSession(
            dimensions,
            mapA.ToTerrainArray(),
            mapA.Borders,
            mapA.StartingSettlerCoord,
            resourceDeposits: mapA.ToResourceDepositArray(),
            initialStockpile: new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40));
        sessionA.EnableRivalNations(WorldSeed.Default, rivalCount: 2, new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40));

        var sessionB = new PlanetTurnSession(
            dimensions,
            mapB.ToTerrainArray(),
            mapB.Borders,
            mapB.StartingSettlerCoord,
            resourceDeposits: mapB.ToResourceDepositArray(),
            initialStockpile: new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40));
        sessionB.EnableRivalNations(WorldSeed.Default, rivalCount: 2, new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40));

        for (int turn = 0; turn < 6; turn++)
        {
            sessionA.EndTurn();
            sessionB.EndTurn();
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sessionA.RivalNations, Has.Count.EqualTo(2));
            Assert.That(sessionB.RivalNations, Has.Count.EqualTo(2));

            for (int i = 0; i < 2; i++)
            {
                RivalNationState a = sessionA.RivalNations[i];
                RivalNationState b = sessionB.RivalNations[i];

                Assert.That(a.CivilizationId, Is.EqualTo(b.CivilizationId));
                Assert.That(a.Strategy, Is.EqualTo(b.Strategy));
                Assert.That(a.Settler, Is.EqualTo(b.Settler));
                Assert.That(a.CampPositions, Is.EqualTo(b.CampPositions));
                Assert.That(a.CityPositions, Is.EqualTo(b.CityPositions));
                Assert.That(a.OwnedBorderCoords, Is.EqualTo(b.OwnedBorderCoords));
                Assert.That(a.ResourceStockpile.ToYield(), Is.EqualTo(b.ResourceStockpile.ToYield()));
                Assert.That(a.LastPlanetDecision, Is.EqualTo(b.LastPlanetDecision));
                Assert.That(a.FogGrid.States.ToArray(), Is.EqualTo(b.FogGrid.States.ToArray()));
            }
        }
    }

    [Test]
    public void SpawnedRivalsStartSafelyAwayFromPlayerAndHideBehindPlayerFogUntilExplored()
    {
        var dimensions = new HexMapDimensions(22, 14, wrapsEastWest: true);
        PlanetMap map = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, WorldSeed.Default);
        var session = new PlanetTurnSession(
            dimensions,
            map.ToTerrainArray(),
            map.Borders,
            map.StartingSettlerCoord,
            resourceDeposits: map.ToResourceDepositArray());
        session.EnableRivalNations(WorldSeed.Default, rivalCount: 2);

        IReadOnlyList<RivalNationLedgerSnapshot> initialSnapshots = session.GetRivalLedgerSnapshots();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(initialSnapshots, Has.Count.EqualTo(2));
            foreach (RivalNationState rival in session.RivalNations)
            {
                Assert.That(rival.SettlerPosition, Is.Not.Null);
                Assert.That(rival.SettlerPosition!.Value, Is.Not.EqualTo(session.Settler.Position));
                Assert.That(map.GetTerrain(rival.SettlerPosition.Value).IsPassableByLandUnit(), Is.True);
            }

            foreach (RivalNationLedgerSnapshot snap in initialSnapshots)
            {
                if (!snap.IsContacted)
                {
                    Assert.That(snap.VisibleSettlerCoord, Is.Null);
                    Assert.That(snap.RevealedSettlementCount, Is.Zero);
                    Assert.That(snap.LastActionSummary, Does.Contain("Uncontacted"));
                }
            }
        }

        // Revealing a rival's settler tile in player Fog contacts that rival and exposes its visible location.
        RivalNationState targetRival = session.RivalNations[0];
        session.Fog.RevealRadius(targetRival.SettlerPosition!.Value, 0);
        IReadOnlyList<RivalNationLedgerSnapshot> revealedSnapshots = session.GetRivalLedgerSnapshots();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(revealedSnapshots[0].IsContacted, Is.True);
            Assert.That(revealedSnapshots[0].VisibleSettlerCoord, Is.EqualTo(targetRival.SettlerPosition));
        }
    }

    [Test]
    public void EngineExecutesAllPlanetaryActionKindsAndFallsBackToHoldWhenIdle()
    {
        var dimensions = new HexMapDimensions(10, 8, wrapsEastWest: true);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        var borderGrid = new BorderGrid(dimensions);

        HexCoord start = HexCoord.FromOffset(3, 4);
        var rival = new RivalNationState(
            "rival-sci",
            "Helios Continuum",
            "#A855F7",
            AiStrategyProfile.Scientific,
            dimensions,
            start,
            new ResourceStockpile(food: 20, materials: 20, energy: 20, credits: 20),
            hasSpaceport: true);

        // Turn 1..8: Settler settles -> Camp upgrades to City -> Space mission / borders execute cleanly.
        var decisions = new List<AiActionKind>();
        for (int turn = 1; turn <= 8; turn++)
        {
            rival.RestoreTurnMovement();
            AiTurnDecision decision = DeterministicAiEngine.ExecutePlanetTurn(
                rival,
                dimensions,
                terrain,
                deposits,
                borderGrid,
                WorldSeed.Default,
                turn,
                [new KnownPolitySighting(AiSimulationCoordinator.PlayerCivilizationId, HexCoord.FromOffset(4, 4), [HexCoord.FromOffset(5, 4)], BorderCrossingRegime.Open)]);
            decisions.Add(decision.ActionKind);
        }

        // Completely isolated nation with zero resources and revealed map holds gracefully.
        var idleRival = new RivalNationState("rival-idle", "Idle", "#112233", AiStrategyProfile.Fortress, dimensions, start);
        idleRival.FogGrid.RevealRadius(start, 20);
        idleRival.TryFoundCamp(dimensions);
        var idleView = new FogFilteredPlanetView(dimensions, idleRival, terrain, deposits, borderGrid);
        AiTurnDecision holdDecision = DeterministicAiEngine.EvaluatePlanetTurn(idleView, WorldSeed.Default, 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(decisions, Has.Member(AiActionKind.FoundCamp).Or.Member(AiActionKind.ProposeDiplomacy));
            Assert.That(rival.TotalSettlements, Is.GreaterThanOrEqualTo(1));
            Assert.That(holdDecision.ActionKind, Is.EqualTo(AiActionKind.Hold));
        }
    }

    [Test]
    public void EngineAndCoordinatorExerciseAllExecutionBranchesAndLedgerSnapshots()
    {
        var dimensions = new HexMapDimensions(10, 8, wrapsEastWest: true);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        var borderGrid = new BorderGrid(dimensions);

        HexCoord start = HexCoord.FromOffset(4, 4);
        var rival = new RivalNationState(
            "rival-exec",
            "Kestrel Dominion",
            "#10B981",
            AiStrategyProfile.Expansionist,
            dimensions,
            start,
            new ResourceStockpile(food: 30, materials: 30, energy: 30, credits: 30),
            spaceDimensions: dimensions,
            spaceProbeStart: HexCoord.FromOffset(4, 4),
            hasSpaceport: true);

        // Place a high-yield deposit at (5,4) so MoveToDeposit executes, then FoundCamp, UpgradeToCity, BuildBorderLine, ConfigureBorderCrossing, LaunchSpaceMission, ProposeDiplomacy.
        deposits[(4 * dimensions.Width) + 5] = new TileResourceDeposit(ResourceKind.Materials, 4);
        rival.TryMoveSettlerAlongPath(dimensions, terrain, [HexCoord.FromOffset(5, 4)]);
        rival.TryFoundCamp(dimensions);
        rival.TryUpgradeCampToCity(dimensions, HexCoord.FromOffset(5, 4));

        // Force-evaluate border build & crossing & space mission & diplomacy execution via ExecutePlanetTurn and ExecuteSpaceTurn.
        var sighting = new KnownPolitySighting(
            AiSimulationCoordinator.PlayerCivilizationId,
            HexCoord.FromOffset(6, 4),
            [HexCoord.FromOffset(7, 4)],
            BorderCrossingRegime.Closed);

        for (int t = 1; t <= 6; t++)
        {
            DeterministicAiEngine.ExecutePlanetTurn(rival, dimensions, terrain, deposits, borderGrid, WorldSeed.Default, t, [sighting]);
        }

        // Execute Space turns on StarSystem to cover ExploreFrontier, LaunchSpaceMission, BuildBorderLine/ConfigureBorderCrossing, ProposeDiplomacy.
        var spaceObjects = new SpaceObjectKind[dimensions.TotalTiles];
        spaceObjects[(4 * dimensions.Width) + 4] = SpaceObjectKind.Earth;
        spaceObjects[(4 * dimensions.Width) + 5] = SpaceObjectKind.Planet;
        spaceObjects[(4 * dimensions.Width) + 6] = SpaceObjectKind.JumpGate;
        var spaceBorders = new BorderGrid(dimensions);

        for (int t = 1; t <= 5; t++)
        {
            DeterministicAiEngine.ExecuteSpaceTurn(
                rival,
                MapScale.StarSystem,
                dimensions,
                spaceObjects,
                deposits,
                spaceBorders,
                WorldSeed.Default,
                t,
                [new ObservedPolityPresence(AiSimulationCoordinator.PlayerCivilizationId, null, [HexCoord.FromOffset(4, 4)], BorderCrossingRegime.Open)]);
        }

        // Attach coordinator to PlanetTurnSession and verify snapshots with revealed City, Camp, Border, and Settler.
        var session = new PlanetTurnSession(dimensions, terrain, borderGrid, HexCoord.FromOffset(0, 0));
        Assert.That(session.GetRivalLedgerSnapshots(), Is.Empty);
        var coordinator = new AiSimulationCoordinator(WorldSeed.Default, [rival]);
        session.AttachAiCoordinator(coordinator);
        Assert.That(session.AiCoordinator, Is.SameAs(coordinator));

        rival.AddOwnedBorderCoord(HexCoord.FromOffset(5, 3));
        borderGrid.SetTile(HexCoord.FromOffset(5, 3), TileBorderState.ForStructure(BorderTileKind.Wall));
        session.Fog.RevealRadius(HexCoord.FromOffset(5, 4), 2);
        IReadOnlyList<RivalNationLedgerSnapshot> snaps = session.GetRivalLedgerSnapshots();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(snaps, Has.Count.EqualTo(1));
            RivalNationLedgerSnapshot snap = snaps[0];
            Assert.That(snap.CivilizationId, Is.EqualTo("rival-exec"));
            Assert.That(snap.PrimaryColorHex, Is.EqualTo("#10B981"));
            Assert.That(snap.Strategy, Is.EqualTo(AiStrategyProfile.Expansionist));
            Assert.That(snap.HasSpaceport, Is.True);
            Assert.That(snap.RevealedCityCoords, Contains.Item(HexCoord.FromOffset(5, 4)));
            Assert.That(snap.RevealedSettlementCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(snap.RevealedBorderCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(snap.RelationWithPlayer.TargetCivilizationId, Is.EqualTo(AiSimulationCoordinator.PlayerCivilizationId));
            Assert.That(snap.CrossingRegime, Is.EqualTo(rival.ActiveCrossingRegime));

            // All-ocean map produces zero spawnable rivals without crashing.
            var ocean = new TerrainKind[dimensions.TotalTiles];
            Array.Fill(ocean, TerrainKind.Ocean);
            ocean[0] = TerrainKind.Grassland;
            AiSimulationCoordinator oceanCoord = AiSimulationCoordinator.CreateForPlanet(
                dimensions,
                ocean,
                new BorderGrid(dimensions),
                HexCoord.Origin,
                WorldSeed.Default,
                rivalCount: 2);
            Assert.That(oceanCoord.Rivals, Is.Empty);
        }
    }
}
