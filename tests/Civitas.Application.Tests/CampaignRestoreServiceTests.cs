using Civitas.Application.Services;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class CampaignRestoreServiceTests
{
    [Test]
    public async Task SaveLoadAndRestoreAsyncReconstructsPlayableCampaignAcrossAllDomainSystems()
    {
        MultiScaleCampaignSession original = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(918273645UL),
                PlanetDimensions: new HexMapDimensions(28, 18, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(16, 16, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(18, 14, wrapsEastWest: false),
                InitialStockpile: new ResourceStockpile(food: 160, materials: 160, energy: 100, credits: 350),
                RivalCount: 1,
                RevealStartingSlice: true));

        PlanetTurnSession planet = original.ActivePlanetSession;
        HexCoord settlerStart = planet.Settler.Position;
        HexCoord movedSettlerTarget = FindAdjacentPassableTile(planet, settlerStart);
        Assert.That(planet.TryMoveSettler(movedSettlerTarget), Is.True);
        Assert.That(planet.TrySettle(), Is.True);
        Assert.That(planet.TryUpgradeCampToCity(movedSettlerTarget), Is.True);

        PlanetaryUnitState? roadBuilder = planet.RecruitUnit(UnitKind.RoadBuilder, movedSettlerTarget);
        PlanetaryUnitState? warrior = planet.RecruitUnit(UnitKind.Warrior, movedSettlerTarget);
        Assert.That(roadBuilder, Is.Not.Null);
        Assert.That(warrior, Is.Not.Null);

        HexCoord roadCoord = FindAdjacentPassableTile(planet, movedSettlerTarget);
        Assert.That(planet.TryMoveUnit(roadBuilder!.Id, roadCoord), Is.True);
        Assert.That(planet.TryExecuteUnitAction(roadBuilder.Id, UnitActionKind.BuildRoad), Is.True);

        TileImprovementKind improvementKind = planet.ResolveAvailableTileImprovement(roadCoord);
        if (improvementKind != TileImprovementKind.None)
        {
            Assert.That(planet.TryBuildTileImprovement(roadCoord, improvementKind), Is.True);
        }

        HexCoord? terraformCoord = FindTerraformableTile(planet);
        if (terraformCoord.HasValue)
        {
            Assert.That(planet.TryTerraformTile(terraformCoord.Value), Is.True);
        }

        HexCoord siteCoord = FindAdjacentUnoccupiedPassableTile(planet, roadCoord, movedSettlerTarget);
        Assert.That(planet.TryEstablishSpecializedSite(siteCoord, SpecializedSiteKind.Outpost, "Citadel Alpha"), Is.True);

        string unlockedNodeId = FindFirstAvailableNodeId(planet.Progression);
        Assert.That(planet.TryUnlockProgressionNode(unlockedNodeId), Is.True);
        Assert.That(original.TryBuildSpaceport(), Is.True);

        original.EndTurn();
        Assert.That(planet.TryMoveUnit(warrior!.Id, roadCoord), Is.True);
        original.EndTurn();
        original.SetActiveScale(MapScale.StarSystem);

        CampaignSaveSnapshot snapshot = CampaignSaveSnapshot.FromCampaign(original);

        string tempDir = Path.Combine(Path.GetTempPath(), "CivitasRestoreTests", Guid.NewGuid().ToString("N"));
        string savePath = Path.Combine(tempDir, "quicksave.json");
        var saveService = new JsonCampaignSaveService();
        var restoreService = new CampaignRestoreService();

        try
        {
            await saveService.SaveAsync(snapshot, savePath).ConfigureAwait(false);
            CampaignSaveSnapshot loadedSnapshot = await saveService.LoadAsync(savePath).ConfigureAwait(false);
            MultiScaleCampaignSession restored = restoreService.RestoreSession(loadedSnapshot);

            PlanetTurnSession restoredPlanet = restored.ActivePlanetSession;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(restored.WorldSeed, Is.EqualTo(original.WorldSeed));
                Assert.That(restored.TurnNumber, Is.EqualTo(original.TurnNumber));
                Assert.That(restored.ActiveScale, Is.EqualTo(MapScale.StarSystem));
                Assert.That(restored.IsOnHomePlanet, Is.True);
                Assert.That(restored.EmpireStockpile.ToYield(), Is.EqualTo(original.EmpireStockpile.ToYield()));
                Assert.That(restoredPlanet.TurnNumber, Is.EqualTo(planet.TurnNumber));
                Assert.That(restoredPlanet.Settler.IsAlive, Is.False);
                Assert.That(restoredPlanet.GetSettlementStage(movedSettlerTarget), Is.EqualTo(SettlementStage.City));
                Assert.That(restoredPlanet.RoadTiles, Is.EquivalentTo(planet.RoadTiles));
                Assert.That(restoredPlanet.Progression.UnlockedNodeIds, Is.EqualTo(planet.Progression.UnlockedNodeIds));
                Assert.That(restoredPlanet.HasSpaceport, Is.True);
                Assert.That(restored.HomeStarSystemSession.HasSpaceport, Is.True);
                Assert.That(restoredPlanet.Sites.AllSites, Has.Count.EqualTo(planet.Sites.AllSites.Count));
                Assert.That(restoredPlanet.Sites.TryGetSiteAt(siteCoord, out SpecializedSiteState? restoredSite), Is.True);
                Assert.That(restoredSite!.Name, Is.EqualTo("Citadel Alpha"));
                Assert.That(restoredPlanet.Units, Has.Count.EqualTo(planet.Units.Count));
                Assert.That(restoredPlanet.Weather.GetActiveCells(), Is.EqualTo(planet.Weather.GetActiveCells()));

                if (improvementKind != TileImprovementKind.None)
                {
                    Assert.That(restoredPlanet.GetTileImprovement(roadCoord), Is.EqualTo(improvementKind));
                }

                if (terraformCoord.HasValue)
                {
                    Assert.That(restoredPlanet.GetTerrain(terraformCoord.Value), Is.EqualTo(planet.GetTerrain(terraformCoord.Value)));
                }
            }

            foreach (PlanetaryUnitState origUnit in planet.Units)
            {
                Assert.That(restoredPlanet.TryGetUnit(origUnit.Id, out PlanetaryUnitState? restUnit), Is.True);
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(restUnit!.Kind, Is.EqualTo(origUnit.Kind));
                    Assert.That(restUnit.Position, Is.EqualTo(origUnit.Position));
                    Assert.That(restUnit.MovementPoints, Is.EqualTo(origUnit.MovementPoints));
                    Assert.That(restUnit.ActionPoints, Is.EqualTo(origUnit.ActionPoints));
                    Assert.That(restUnit.Health, Is.EqualTo(origUnit.Health));
                }
            }

            // Confirm restored campaign remains playable across turns and unit recruitment.
            int turnBefore = restored.TurnNumber;
            restored.EndTurn();
            Assert.That(restored.TurnNumber, Is.EqualTo(turnBefore + 1));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Test]
    public async Task SaveLoadAndRestoreAsyncPreservesMarsColonyTheaterAndSnapshotPrecedence()
    {
        MultiScaleCampaignSession original = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(44556677UL),
                PlanetDimensions: new HexMapDimensions(24, 16, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(16, 16, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(18, 14, wrapsEastWest: false),
                InitialStockpile: new ResourceStockpile(food: 80, materials: 80, energy: 40, credits: 120),
                RivalCount: 0));

        HexCoord marsCoord = original.HomeStarSystemSession.Map.MarsCoord!.Value;
        Assert.That(original.TrySelectPlanet(marsCoord), Is.True);
        Assert.That(original.ActivePlanetSession.TrySettle(), Is.True);
        original.EndTurn();

        CampaignSaveSnapshot marsSnapshot = CampaignSaveSnapshot.FromCampaign(original);

        string tempDir = Path.Combine(Path.GetTempPath(), "CivitasMarsRestoreTests", Guid.NewGuid().ToString("N"));
        string savePath = Path.Combine(tempDir, "mars-save.json");
        var saveService = new JsonCampaignSaveService();
        var restoreService = new CampaignRestoreService();

        try
        {
            await saveService.SaveAsync(marsSnapshot, savePath).ConfigureAwait(false);
            CampaignSaveSnapshot loaded = await saveService.LoadAsync(savePath).ConfigureAwait(false);
            MultiScaleCampaignSession restored = restoreService.RestoreSession(loaded);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(restored.IsOnHomePlanet, Is.False);
                Assert.That(restored.ActivePlanetCoord, Is.EqualTo(marsCoord));
                Assert.That(restored.ActivePlanetDescriptor.Name, Is.EqualTo("Mars"));
                Assert.That(restored.ActivePlanetSession.CountSettlements(SettlementStage.PioneerCamp), Is.EqualTo(1));
                Assert.That(restored.EmpireStockpile.ToYield(), Is.EqualTo(original.EmpireStockpile.ToYield()));
                Assert.That(restored.ActivePlanetSession.Stockpile.ToYield(), Is.EqualTo(original.ActivePlanetSession.Stockpile.ToYield()));
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }

        // Snapshot dimensions and rival count take precedence over fallback generationOverrides.
        var fallbackOverrides = new CampaignGenerationRequest(
            new WorldSeed(marsSnapshot.SeedValue),
            PlanetDimensions: new HexMapDimensions(40, 28, wrapsEastWest: true),
            RivalCount: 2);
        MultiScaleCampaignSession restoredWithOverrides = restoreService.RestoreSession(marsSnapshot, fallbackOverrides);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(restoredWithOverrides.PlanetDimensions.Width, Is.EqualTo(24));
            Assert.That(restoredWithOverrides.PlanetDimensions.Height, Is.EqualTo(16));
            Assert.That(restoredWithOverrides.HomePlanetSession.RivalNations, Is.Empty);
        }
    }

    [Test]
    public void RestoreSessionValidatesSnapshotAndRejectsUnsupportedFormatOrLocations()
    {
        var restoreService = new CampaignRestoreService();
        CampaignSaveSnapshot valid = CampaignSaveSnapshot.FromCampaign(
            AsyncCampaignGeneratorService.GenerateSynchronously(new CampaignGenerationRequest(WorldSeed.Default, RivalCount: 0)));

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => restoreService.RestoreSession(null!));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { FormatVersion = 1 }));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { FormatVersion = 99 }));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { TurnNumber = 0 }));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { PlanetDimensions = null }));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { StarSystemDimensions = null }));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { GalaxyDimensions = null }));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { RivalCount = null }));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { RivalCount = -1 }));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { ActiveStarSystemCoord = null }));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { ActivePlanetCoord = null }));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with
            {
                ActiveStarSystemCoord = new HexCoordSaveEntry(999, 999),
            }));
        }
    }

    [Test]
    public async Task BundledSampleUniverseJsonLoadsAndRestoresCleanlyAsSchemaRegressionGuard()
    {
        string samplePath = LocateSampleUniversePath();
        Assert.That(File.Exists(samplePath), Is.True, $"Expected sample save at '{samplePath}'.");

        var saveService = new JsonCampaignSaveService();
        var restoreService = new CampaignRestoreService();

        CampaignSaveSnapshot snapshot = await saveService.LoadAsync(samplePath).ConfigureAwait(false);
        MultiScaleCampaignSession restored = restoreService.RestoreSession(snapshot);
        PlanetTurnSession planet = restored.ActivePlanetSession;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(restored.WorldSeed.Value, Is.EqualTo(2026120938UL));
            Assert.That(restored.PlanetDimensions, Is.EqualTo(new HexMapDimensions(256, 128, wrapsEastWest: true)));
            Assert.That(restored.StarSystemDimensions, Is.EqualTo(new HexMapDimensions(28, 28, wrapsEastWest: false)));
            Assert.That(restored.GalaxyDimensions, Is.EqualTo(new HexMapDimensions(32, 24, wrapsEastWest: false)));
            Assert.That(restored.HomePlanetMap.RiverPaths, Is.Not.Empty);
            Assert.That(restored.HomeStarSystemSession.Map.Planets, Has.Count.EqualTo(8));
            Assert.That(restored.TurnNumber, Is.EqualTo(3));
            Assert.That(restored.ActiveScale, Is.EqualTo(MapScale.Planet));
            Assert.That(restored.IsOnHomePlanet, Is.True);
            Assert.That(restored.HomeStarSystemSession.Map.MarsCoord, Is.Not.Null);
            Assert.That(planet.CountSettlements(SettlementStage.PioneerCamp), Is.EqualTo(1));
            Assert.That(planet.Units, Has.Count.EqualTo(2));
            Assert.That(planet.Units.Any(static u => u.Kind == UnitKind.Settler && u.IsAlive), Is.True);
            Assert.That(planet.Units.Any(static u => u.Kind == UnitKind.RoadBuilder && u.IsAlive), Is.True);
            Assert.That(planet.Progression.UnlockedCount, Is.EqualTo(1));
            Assert.That(planet.RoadTiles, Has.Count.EqualTo(1));
            Assert.That(planet.Weather.CountTotalActive(), Is.EqualTo(7));
            Assert.That(restored.EmpireStockpile.Get(ResourceKind.Credits), Is.GreaterThan(0));
        }

        // Restoring, advancing, re-saving, and reloading samples/universe.json preserves full parity.
        restored.EndTurn();
        Assert.That(restored.TurnNumber, Is.EqualTo(4));
        CampaignSaveSnapshot resavedSample = CampaignSaveSnapshot.FromCampaign(restored);
        MultiScaleCampaignSession reloadedSample = restoreService.RestoreSession(resavedSample);
        Assert.That(reloadedSample.PlanetDimensions, Is.EqualTo(new HexMapDimensions(256, 128, wrapsEastWest: true)));
        Assert.That(reloadedSample.HomePlanetMap.RiverPaths, Has.Count.EqualTo(restored.HomePlanetMap.RiverPaths.Count));
        Assert.That(reloadedSample.HomePlanetMap.ToRiverArray(), Is.EqualTo(restored.HomePlanetMap.ToRiverArray()));
        Assert.That(reloadedSample.Universe.StarSystems, Has.Count.EqualTo(restored.Universe.StarSystems.Count));

        // Saving and restoring when active on an off-world planet with custom dimensions (20x12 Mars vs 28x16 Earth)
        // indexes settlements/improvements/terrain with the active surface dimensions and restores both accurately.
        var customPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int earthIdx = customPlanets.FindIndex(static p => p.Id == "planet.earth_like");
        int marsIdx = customPlanets.FindIndex(static p => p.Id == "planet.mars");
        PlanetArchetypeDefinition origEarth = customPlanets[earthIdx];
        PlanetArchetypeDefinition origMars = customPlanets[marsIdx];
        customPlanets[earthIdx] = new PlanetArchetypeDefinition(
            origEarth.Id, origEarth.PlanetType, origEarth.DisplayNameKey,
            defaultWidth: 28, defaultHeight: 16, origEarth.HasAtmosphere, origEarth.HasOcean,
            origEarth.AllowedBiomeIds, origEarth.Tags, origEarth.BodyKind);
        customPlanets[marsIdx] = new PlanetArchetypeDefinition(
            origMars.Id, origMars.PlanetType, origMars.DisplayNameKey,
            defaultWidth: 20, defaultHeight: 12, origMars.HasAtmosphere, origMars.HasOcean,
            origMars.AllowedBiomeIds, origMars.Tags, origMars.BodyKind);
        var offWorldCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, customPlanets);

        var offWorldCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, RivalCount: 0, RevealStartingSlice: true, ContentCatalog: offWorldCatalog));
        HexCoord marsCoord = offWorldCampaign.HomeStarSystemSession.Map.MarsCoord!.Value;
        Assert.That(offWorldCampaign.TrySelectPlanet(marsCoord), Is.True);
        Assert.That(offWorldCampaign.ActivePlanetSession.Dimensions, Is.EqualTo(new HexMapDimensions(20, 12, wrapsEastWest: true)));
        Assert.That(offWorldCampaign.ActivePlanetSession.TrySettle(), Is.True);

        CampaignSaveSnapshot marsSnapshot = CampaignSaveSnapshot.FromCampaign(offWorldCampaign);
        var offWorldRestoreService = new CampaignRestoreService(offWorldCatalog);
        MultiScaleCampaignSession restoredMarsCampaign = offWorldRestoreService.RestoreSession(marsSnapshot);
        Assert.That(restoredMarsCampaign.PlanetDimensions, Is.EqualTo(new HexMapDimensions(28, 16, wrapsEastWest: true)));
        Assert.That(restoredMarsCampaign.ActivePlanetSession.Dimensions, Is.EqualTo(new HexMapDimensions(20, 12, wrapsEastWest: true)));
        Assert.That(restoredMarsCampaign.ActivePlanetSession.CountSettlements(SettlementStage.PioneerCamp), Is.EqualTo(1));
    }

    private static string LocateSampleUniversePath()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Civitas.slnx")))
            {
                return Path.Combine(current.FullName, "samples", "universe.json");
            }

            current = current.Parent;
        }

        throw new InvalidOperationException(
            $"Could not locate Civitas.slnx walking upward from '{AppContext.BaseDirectory}'.");
    }

    private static HexCoord FindAdjacentPassableTile(PlanetTurnSession planet, HexCoord center)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (planet.Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                planet.GetTerrain(neighbor).IsPassableByLandUnit())
            {
                return neighbor;
            }
        }

        throw new InvalidOperationException("Expected at least one passable neighbor.");
    }

    private static HexCoord FindAdjacentUnoccupiedPassableTile(
        PlanetTurnSession planet,
        HexCoord center,
        HexCoord excludedCoord)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (planet.Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                neighbor != excludedCoord &&
                planet.GetTerrain(neighbor).IsPassableByLandUnit() &&
                planet.GetSettlementStage(neighbor) == SettlementStage.None)
            {
                return neighbor;
            }
        }

        return center;
    }

    private static HexCoord? FindTerraformableTile(PlanetTurnSession planet)
    {
        for (int row = 0; row < planet.Dimensions.Height; row++)
        {
            for (int col = 0; col < planet.Dimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                if (planet.CanTerraformTile(coord, checkCost: true))
                {
                    return coord;
                }
            }
        }

        return null;
    }

    private static string FindFirstAvailableNodeId(ProgressionState progression)
    {
        foreach (ProgressionNode node in progression.Graph.Nodes)
        {
            if (progression.EvaluateNode(node.Id) == ProgressionNodeStatus.Available)
            {
                return node.Id;
            }
        }

        throw new InvalidOperationException("Expected at least one available progression node.");
    }

    [Test]
    public void RestoreSessionFailsClosedOnActiveBodyMismatchOrIncompatibleCatalogUnitId()
    {
        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(424242UL),
                PlanetDimensions: new HexMapDimensions(16, 10, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
                InitialStockpile: new ResourceStockpile(food: 60, materials: 60, energy: 40, credits: 80),
                RivalCount: 0,
                RevealStartingSlice: true));

        _ = campaign.ActivePlanetSession.RecruitUnit(UnitKind.Warrior, campaign.ActivePlanetSession.Settler.Position);
        CampaignSaveSnapshot baseline = CampaignSaveSnapshot.FromCampaign(campaign);
        var restoreService = new CampaignRestoreService();

        CampaignSaveSnapshot wrongBodySnapshot = baseline with { ActivePlanetBodyKind = PlanetBodyKind.GasGiant };
        Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(wrongBodySnapshot));

        CampaignSaveSnapshot wrongTerrainHashSnapshot = baseline with { ActivePlanetBaseTerrainHash = baseline.ActivePlanetBaseTerrainHash ^ 0x1UL };
        Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(wrongTerrainHashSnapshot));

        var badUnits = new List<PlanetaryUnitSaveEntry>(baseline.Units);
        int warriorIdx = badUnits.FindIndex(static u => u.Kind == UnitKind.Warrior);
        badUnits[warriorIdx] = badUnits[warriorIdx] with { CatalogUnitId = "unit.space_probe" };
        CampaignSaveSnapshot wrongUnitCatalogSnapshot = baseline with { Units = badUnits };
        Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(wrongUnitCatalogSnapshot));

        // Saving while viewing Mars preserves HomePlanetSession tech unlocks for spacecraft launches after restore.
        var gatedTechs = new List<TechDefinition>(GameContentCatalog.Default.Techs);
        int agGateIdx = gatedTechs.FindIndex(static t => t.Id == DefaultProgressionCatalog.AgricultureNodeId);
        TechDefinition origGateAg = gatedTechs[agGateIdx];
        gatedTechs[agGateIdx] = new TechDefinition(
            origGateAg.Id, origGateAg.DisplayNameKey, origGateAg.Era, researchCost: 5,
            origGateAg.PrerequisiteTechIds, ["unit.space_probe"], origGateAg.UnlocksSiteIds, origGateAg.Tags);
        var gatedCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            gatedTechs, GameContentCatalog.Default.PlanetArchetypes);
        var offworldRestoreService = new CampaignRestoreService(gatedCatalog);
        MultiScaleCampaignSession offworldCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(424242UL),
                PlanetDimensions: new HexMapDimensions(16, 10, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
                InitialStockpile: new ResourceStockpile(food: 60, materials: 60, energy: 40, credits: 120),
                RivalCount: 0,
                RevealStartingSlice: true,
                ContentCatalog: gatedCatalog));
        Assert.That(offworldCampaign.HomePlanetSession.TrySettle(), Is.True);
        Assert.That(offworldCampaign.TryBuildSpaceport(), Is.True);
        Assert.That(offworldCampaign.HomePlanetSession.TryUnlockProgressionNode(DefaultProgressionCatalog.FireNodeId), Is.True);
        Assert.That(offworldCampaign.HomePlanetSession.TryUnlockProgressionNode(DefaultProgressionCatalog.AgricultureNodeId), Is.True);
        HexCoord marsCoord = offworldCampaign.HomeStarSystemSession.Map.MarsCoord!.Value;
        Assert.That(offworldCampaign.TrySelectPlanet(marsCoord), Is.True);
        Assert.That(offworldCampaign.IsOnHomePlanet, Is.False);
        CampaignSaveSnapshot offworldSnapshot = CampaignSaveSnapshot.FromCampaign(offworldCampaign);
        MultiScaleCampaignSession restoredOffworld = offworldRestoreService.RestoreSession(offworldSnapshot);
        Assert.That(restoredOffworld.IsOnHomePlanet, Is.False);
        Assert.That(restoredOffworld.HomePlanetSession.Progression.IsUnlocked(DefaultProgressionCatalog.AgricultureNodeId), Is.True);
        Assert.That(restoredOffworld.LaunchSpaceProbe(), Is.Not.Null);

        // Saving/restoring a GasGiant active or non-active surface never spawns Settlers and strips legacy IsColonized=true (#99).
        MultiScaleCampaignSession gasCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(424242UL),
                PlanetDimensions: new HexMapDimensions(16, 10, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
                InitialStockpile: new ResourceStockpile(food: 60, materials: 60, energy: 40, credits: 120),
                RivalCount: 0,
                RevealStartingSlice: true));
        HexCoord jupiterCoord = gasCampaign.HomeStarSystemSession.Map.Planets.Single(static p => p.Name == "Jupiter").SystemCoord;
        gasCampaign.HomeStarSystemSession.Fog.RevealRadius(jupiterCoord, 0);
        Assert.That(gasCampaign.TrySelectPlanet(jupiterCoord), Is.True);
        HexCoord jupStart = gasCampaign.ActivePlanetMap.StartingSettlerCoord;
        var dirtySettler = new PlanetaryUnitSaveEntry(
            777,
            UnitKind.Settler,
            PlanetTurnSession.PlayerCivilizationId,
            jupStart.Q,
            jupStart.R,
            24,
            24,
            1,
            1,
            100,
            false,
            false,
            2);
        var validAirship = new PlanetaryUnitSaveEntry(
            778,
            UnitKind.ReconAirship,
            PlanetTurnSession.PlayerCivilizationId,
            jupStart.Q,
            jupStart.R,
            4,
            4,
            1,
            1,
            100,
            false,
            false,
            3);
        var dirtyShip = new PlanetaryUnitSaveEntry(
            779,
            UnitKind.ExplorerShip,
            PlanetTurnSession.PlayerCivilizationId,
            jupStart.Q,
            jupStart.R,
            4,
            4,
            1,
            1,
            100,
            false,
            false,
            2);
        var dirtyWarrior = new PlanetaryUnitSaveEntry(
            780,
            UnitKind.Warrior,
            PlanetTurnSession.PlayerCivilizationId,
            jupStart.Q,
            jupStart.R,
            4,
            4,
            1,
            1,
            100,
            false,
            false,
            2);
        var legacyStaleCityMap = new CityMapSaveEntry(
            jupStart.Q,
            jupStart.R,
            Population: 1,
            HasSpaceport: false,
            Tiles: [],
            BuildQueue: []);

        CampaignSaveSnapshot jupiterActiveSnap = CampaignSaveSnapshot.FromCampaign(gasCampaign) with
        {
            Units = [dirtySettler, dirtyWarrior, dirtyShip, validAirship],
            Settlements = [new SettlementSaveEntry(jupStart.Q, jupStart.R, SettlementStage.PioneerCamp)],
            Improvements = [new TileImprovementSaveEntry(jupStart.Q, jupStart.R, TileImprovementKind.Farm)],
            RoadTiles = [new HexCoordSaveEntry(jupStart.Q, jupStart.R)],
            CityMaps = [legacyStaleCityMap],
        };
        MultiScaleCampaignSession restoredJupiter = restoreService.RestoreSession(jupiterActiveSnap);
        Assert.That(restoredJupiter.ActivePlanetSession.BodyKind, Is.EqualTo(PlanetBodyKind.GasGiant));
        Assert.That(restoredJupiter.ActivePlanetSession.Settler.IsAlive, Is.False);
        Assert.That(restoredJupiter.ActivePlanetSession.Settlements, Is.Empty);
        Assert.That(restoredJupiter.ActivePlanetSession.GetTileImprovement(jupStart), Is.EqualTo(TileImprovementKind.None));
        Assert.That(restoredJupiter.ActivePlanetSession.RoadTiles, Is.Empty);
        Assert.That(restoredJupiter.ActivePlanetSession.CityMaps, Is.Empty);
        Assert.That(restoredJupiter.ActivePlanetSession.Units.Select(static u => u.Kind), Is.EqualTo(new[] { UnitKind.ReconAirship }));

        CampaignSaveSnapshot colonizedActiveGasSnap = jupiterActiveSnap with { IsActivePlanetColonized = true };
        MultiScaleCampaignSession restoredColonizedActiveGas = restoreService.RestoreSession(colonizedActiveGasSnap);
        Assert.That(restoredColonizedActiveGas.ActivePlanetDescriptor.Name, Is.EqualTo("Jupiter"));
        Assert.That(restoredColonizedActiveGas.ActiveStarSystemSession.ColonizedPlanets.ContainsKey(jupiterCoord), Is.False);
        Assert.That(restoredColonizedActiveGas.ActivePlanetSession.Settler.IsAlive, Is.False);
        Assert.That(restoredColonizedActiveGas.ActivePlanetSession.Units.Select(static u => u.Kind), Is.EqualTo(new[] { UnitKind.ReconAirship }));

        gasCampaign.SwitchToHomePlanet();
        CampaignSaveSnapshot jupiterNonActiveSnap = CampaignSaveSnapshot.FromCampaign(gasCampaign);
        var dirtyNonActiveSurfaces = jupiterNonActiveSnap.NonActivePlanetSurfaces!
            .Select(s => s.PlanetQ == jupiterCoord.Q && s.PlanetR == jupiterCoord.R
                ? s with
                {
                    Units = [dirtySettler, dirtyWarrior, dirtyShip, validAirship],
                    Settlements = [new SettlementSaveEntry(jupStart.Q, jupStart.R, SettlementStage.PioneerCamp)],
                    Improvements = [new TileImprovementSaveEntry(jupStart.Q, jupStart.R, TileImprovementKind.Farm)],
                    RoadTiles = [new HexCoordSaveEntry(jupStart.Q, jupStart.R)],
                    CityMaps = [legacyStaleCityMap],
                }
                : s)
            .ToArray();
        MultiScaleCampaignSession restoredDirtyNonActive = restoreService.RestoreSession(
            jupiterNonActiveSnap with { NonActivePlanetSurfaces = dirtyNonActiveSurfaces });
        Assert.That(restoredDirtyNonActive.TrySelectPlanet(jupiterCoord, allowUnexplored: true), Is.True);
        Assert.That(restoredDirtyNonActive.ActivePlanetSession.Settler.IsAlive, Is.False);
        Assert.That(restoredDirtyNonActive.ActivePlanetSession.Settlements, Is.Empty);
        Assert.That(restoredDirtyNonActive.ActivePlanetSession.GetTileImprovement(jupStart), Is.EqualTo(TileImprovementKind.None));
        Assert.That(restoredDirtyNonActive.ActivePlanetSession.RoadTiles, Is.Empty);
        Assert.That(restoredDirtyNonActive.ActivePlanetSession.CityMaps, Is.Empty);
        Assert.That(restoredDirtyNonActive.ActivePlanetSession.Units.Select(static u => u.Kind), Is.EqualTo(new[] { UnitKind.ReconAirship }));

        // Legacy saves with IsActivePlanetColonized=true on a gas giant load cleanly and strip the colony flag (#99).
        CampaignSaveSnapshot legacyActiveColonizedGasSnap = jupiterActiveSnap with { IsActivePlanetColonized = true };
        MultiScaleCampaignSession restoredLegacyActiveGas = restoreService.RestoreSession(legacyActiveColonizedGasSnap);
        Assert.That(restoredLegacyActiveGas.ActivePlanetDescriptor.Name, Is.EqualTo("Jupiter"));
        Assert.That(restoredLegacyActiveGas.ActiveStarSystemSession.ColonizedPlanets.ContainsKey(jupiterCoord), Is.False);
        Assert.That(restoredLegacyActiveGas.ActivePlanetSession.Settler.IsAlive, Is.False);

        // Legacy saves with IsColonized=true on a non-active gas giant load cleanly and strip the colony flag (#99).
        var updatedSurfaces = jupiterNonActiveSnap.NonActivePlanetSurfaces!
            .Select(s => s.PlanetQ == jupiterCoord.Q && s.PlanetR == jupiterCoord.R ? s with { IsColonized = true } : s)
            .ToArray();
        CampaignSaveSnapshot legacyColonizedGasSnap = jupiterNonActiveSnap with { NonActivePlanetSurfaces = updatedSurfaces };
        MultiScaleCampaignSession restoredLegacyColonizedGas = restoreService.RestoreSession(legacyColonizedGasSnap);
        Assert.That(restoredLegacyColonizedGas.HomeStarSystemSession.ColonizedPlanets.ContainsKey(jupiterCoord), Is.False);
        Assert.That(restoredLegacyColonizedGas.TrySelectPlanet(jupiterCoord, allowUnexplored: true), Is.True);
        Assert.That(restoredLegacyColonizedGas.ActivePlanetSession.Settler.IsAlive, Is.False);

        // Legacy OtherPlanetUnits containing a Settler and IsColonized=true on Jupiter strip both on restore while ReconAirship survives.
        var legacyBodyUnits = new ColonizedPlanetUnitsSaveEntry(
            gasCampaign.GalaxySession.Map.HomeSystemCoord.Q,
            gasCampaign.GalaxySession.Map.HomeSystemCoord.R,
            jupiterCoord.Q,
            jupiterCoord.R,
            [dirtySettler, dirtyWarrior, dirtyShip, validAirship],
            IsColonized: false);
        CampaignSaveSnapshot legacyOtherSnap = jupiterNonActiveSnap with
        {
            NonActivePlanetSurfaces = null,
            OtherPlanetUnits = [legacyBodyUnits],
        };
        MultiScaleCampaignSession restoredLegacyOther = restoreService.RestoreSession(legacyOtherSnap);
        Assert.That(restoredLegacyOther.TrySelectPlanet(jupiterCoord, allowUnexplored: true), Is.True);
        Assert.That(restoredLegacyOther.ActivePlanetSession.Settler.IsAlive, Is.False);
        Assert.That(restoredLegacyOther.ActivePlanetSession.Units.Select(static u => u.Kind), Is.EqualTo(new[] { UnitKind.ReconAirship }));

        CampaignSaveSnapshot legacyColonizedOtherGasSnap = legacyOtherSnap with
        {
            OtherPlanetUnits = [legacyBodyUnits with { IsColonized = true }],
        };
        MultiScaleCampaignSession restoredLegacyColonizedOther = restoreService.RestoreSession(legacyColonizedOtherGasSnap);
        Assert.That(restoredLegacyColonizedOther.HomeStarSystemSession.ColonizedPlanets.ContainsKey(jupiterCoord), Is.False);
        Assert.That(restoredLegacyColonizedOther.TrySelectPlanet(jupiterCoord, allowUnexplored: true), Is.True);
        Assert.That(restoredLegacyColonizedOther.ActivePlanetSession.Settler.IsAlive, Is.False);
        Assert.That(restoredLegacyColonizedOther.ActivePlanetSession.Units.Select(static u => u.Kind), Is.EqualTo(new[] { UnitKind.ReconAirship }));
    }

    [Test]
    public void FireResearchProgressTurnsRoundTripsAcrossSaveAndRestore()
    {
        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(101010UL),
                PlanetDimensions: new HexMapDimensions(16, 10, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
                RivalCount: 0,
                RevealStartingSlice: true));

        Assert.That(campaign.HomePlanetSession.TrySettle(), Is.True);
        campaign.HomePlanetSession.EndTurn();
        campaign.HomePlanetSession.EndTurn();
        Assert.That(campaign.HomePlanetSession.FireResearchProgressTurns, Is.EqualTo(2));
        Assert.That(campaign.HomePlanetSession.HasFireTechUnlocked, Is.False);

        CampaignSaveSnapshot snapshot = CampaignSaveSnapshot.FromCampaign(campaign);
        Assert.That(snapshot.FireResearchProgressTurns, Is.EqualTo(2));

        var restoreService = new CampaignRestoreService();
        MultiScaleCampaignSession restored = restoreService.RestoreSession(snapshot);
        Assert.That(restored.HomePlanetSession.FireResearchProgressTurns, Is.EqualTo(2));
        Assert.That(restored.HomePlanetSession.HasFireTechUnlocked, Is.False);

        for (int i = 0; i < 3; i++)
        {
            restored.HomePlanetSession.EndTurn();
        }

        Assert.That(restored.HomePlanetSession.HasFireTechUnlocked, Is.True);
        Assert.That(restored.HomePlanetSession.FireResearchProgressTurns, Is.EqualTo(PlanetTurnSession.FireResearchTurns));
    }
}
