using Civitas.Application.Services;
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
    public async Task SaveLoadAndRestoreAsyncPreservesMarsColonyTheaterAndLegacyV1Compatibility()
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

        // Legacy v1 snapshot without optional init properties (including null PlanetDimensions/GenerationVersion)
        // restores to 40x28 LegacyV1 cleanly (ignoring V2 96x48 overrides), and FromCampaign preserves LegacyV1 (1).
        var baseRequest = new CampaignGenerationRequest(
            new WorldSeed(44556677UL),
            PlanetDimensions: new HexMapDimensions(40, 28, wrapsEastWest: true),
            RivalCount: 0,
            GenerationVersion: WorldGenerationVersion.LegacyV1);
        MultiScaleCampaignSession legacySource = AsyncCampaignGeneratorService.GenerateSynchronously(baseRequest);
        CampaignSaveSnapshot fullSnapshot = CampaignSaveSnapshot.FromCampaign(legacySource);
        Assert.That(fullSnapshot.GenerationVersion, Is.EqualTo((int)WorldGenerationVersion.LegacyV1));
        StarSystem legacyForeign = legacySource.Universe.StarSystems.First(s => !s.IsHomeSystem);
        var minimalLegacy = new CampaignSaveSnapshot(
            CampaignSaveSnapshot.CurrentFormatVersion,
            fullSnapshot.SeedValue,
            fullSnapshot.TurnNumber,
            fullSnapshot.ActiveScale,
            fullSnapshot.Stockpile,
            fullSnapshot.Settlements,
            fullSnapshot.SpecializedSites,
            fullSnapshot.Units,
            fullSnapshot.UnlockedProgressionNodeIds,
            fullSnapshot.Improvements,
            fullSnapshot.RoadTiles,
            fullSnapshot.ActiveWeather)
        {
            ActiveStarSystemCoord = new HexCoordSaveEntry(legacyForeign.Coord.Q, legacyForeign.Coord.R),
        };

        var v2MenuDefaults = new CampaignGenerationRequest(new WorldSeed(44556677UL));
        MultiScaleCampaignSession restoredLegacy = restoreService.RestoreSession(minimalLegacy, v2MenuDefaults);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(restoredLegacy.WorldSeed, Is.EqualTo(legacySource.WorldSeed));
            Assert.That(restoredLegacy.GenerationVersion, Is.EqualTo(WorldGenerationVersion.LegacyV1));
            Assert.That(restoredLegacy.PlanetDimensions, Is.EqualTo(new HexMapDimensions(40, 28, wrapsEastWest: true)));
            Assert.That(restoredLegacy.ActiveStarSystemCoord, Is.EqualTo(legacyForeign.Coord));
            Assert.That(restoredLegacy.HomePlanetMap.RiverPaths, Is.Empty);
        }

        // V2 saves (24x24 Sol, #52 continents) continue restoring deterministically after #53 bumped CurrentV3.
        MultiScaleCampaignSession v2Source = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, RivalCount: 0, GenerationVersion: WorldGenerationVersion.CurrentV2));
        CampaignSaveSnapshot v2Snapshot = CampaignSaveSnapshot.FromCampaign(v2Source);
        MultiScaleCampaignSession restoredV2 = restoreService.RestoreSession(v2Snapshot);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(v2Snapshot.GenerationVersion, Is.EqualTo((int)WorldGenerationVersion.CurrentV2));
            Assert.That(restoredV2.GenerationVersion, Is.EqualTo(WorldGenerationVersion.CurrentV2));
            Assert.That(restoredV2.StarSystemDimensions, Is.EqualTo(new HexMapDimensions(24, 24, wrapsEastWest: false)));
            Assert.That(restoredV2.HomeStarSystemSession.Map.EarthCoord, Is.EqualTo(new HexCoord(3, 17)));
            Assert.That(restoredV2.HomePlanetMap.RiverPaths, Is.Not.Empty);
        }
        // V3 saves (28x28 Sol, 96x48 #53 Earth) continue restoring deterministically after #54 bumped CurrentV4.
        MultiScaleCampaignSession v3Source = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, RivalCount: 0, GenerationVersion: WorldGenerationVersion.CurrentV3));
        CampaignSaveSnapshot v3Snapshot = CampaignSaveSnapshot.FromCampaign(v3Source);
        MultiScaleCampaignSession restoredV3 = restoreService.RestoreSession(v3Snapshot);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(v3Snapshot.GenerationVersion, Is.EqualTo((int)WorldGenerationVersion.CurrentV3));
            Assert.That(restoredV3.GenerationVersion, Is.EqualTo(WorldGenerationVersion.CurrentV3));
            Assert.That(restoredV3.PlanetDimensions, Is.EqualTo(new HexMapDimensions(96, 48, wrapsEastWest: true)));
            Assert.That(restoredV3.HomePlanetMap.ToTerrainArray(), Is.EqualTo(v3Source.HomePlanetMap.ToTerrainArray()));
        }
    }

    [Test]
    public void RestoreSessionValidatesSnapshotAndRejectsUnsupportedVersionsOrLocations()
    {
        var restoreService = new CampaignRestoreService();
        CampaignSaveSnapshot valid = CampaignSaveSnapshot.FromCampaign(
            AsyncCampaignGeneratorService.GenerateSynchronously(new CampaignGenerationRequest(WorldSeed.Default, RivalCount: 0)));

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => restoreService.RestoreSession(null!));
            Assert.Throws<ArgumentOutOfRangeException>(() => restoreService.RestoreSession(
                valid,
                new CampaignGenerationRequest(WorldSeed.Default, GenerationVersion: WorldGenerationVersion.None)));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { FormatVersion = 99 }));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { GenerationVersion = 0 }));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { GenerationVersion = 5 }));
            Assert.Throws<InvalidDataException>(() => restoreService.RestoreSession(valid with { TurnNumber = 0 }));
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
            Assert.That(restored.PlanetDimensions, Is.EqualTo(new HexMapDimensions(40, 28, wrapsEastWest: true)));
            Assert.That(restored.HomePlanetMap.RiverPaths, Is.Empty);
            Assert.That(restored.HomePlanetMap.CountResourceDeposits(), Is.EqualTo(98));
            Assert.That(restored.Universe.StarSystems, Has.Count.EqualTo(13));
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
            Assert.That(planet.Weather.CountTotalActive(), Is.EqualTo(4));
            Assert.That(restored.EmpireStockpile.Get(ResourceKind.Credits), Is.GreaterThan(0));
        }

        // Restoring, advancing, re-saving, and reloading samples/universe.json keeps LegacyV1 parity.
        restored.EndTurn();
        Assert.That(restored.TurnNumber, Is.EqualTo(4));
        CampaignSaveSnapshot resavedSample = CampaignSaveSnapshot.FromCampaign(restored);
        Assert.That(resavedSample.GenerationVersion, Is.EqualTo((int)WorldGenerationVersion.LegacyV1));
        MultiScaleCampaignSession reloadedSample = restoreService.RestoreSession(resavedSample);
        Assert.That(reloadedSample.PlanetDimensions, Is.EqualTo(new HexMapDimensions(40, 28, wrapsEastWest: true)));
        Assert.That(reloadedSample.HomePlanetMap.CountResourceDeposits(), Is.EqualTo(98));
        Assert.That(reloadedSample.Universe.StarSystems, Has.Count.EqualTo(13));

        // Legacy pre-#39 v1 snapshot pointing to old galactic center (10, 12) transparently remaps to outer-arm Sol,
        // even when a rival star system happens to generate at (10, 12) (such as seed 72) or when an outer system shifted (seed 0).
        CampaignSaveSnapshot legacyCenterSave = snapshot with
        {
            ActiveStarSystemCoord = new HexCoordSaveEntry(10, 12),
            UsesOuterArmSol = null,
        };
        MultiScaleCampaignSession restoredLegacyCenter = restoreService.RestoreSession(legacyCenterSave);
        Assert.That(restoredLegacyCenter.ActiveStarSystemCoord, Is.EqualTo(restoredLegacyCenter.GalaxySession.Map.HomeSystemCoord));
        Assert.That(restoredLegacyCenter.IsOnHomePlanet, Is.True);

        CampaignSaveSnapshot seed72CenterSave = CampaignSaveSnapshot.FromCampaign(
            AsyncCampaignGeneratorService.GenerateSynchronously(new CampaignGenerationRequest(new WorldSeed(72UL), RivalCount: 0))) with
        {
            ActiveStarSystemCoord = new HexCoordSaveEntry(10, 12),
            UsesOuterArmSol = null,
        };
        MultiScaleCampaignSession restoredSeed72 = restoreService.RestoreSession(seed72CenterSave);
        Assert.That(restoredSeed72.ActiveStarSystemCoord, Is.EqualTo(restoredSeed72.GalaxySession.Map.HomeSystemCoord));

        CampaignSaveSnapshot seed0OuterSave = CampaignSaveSnapshot.FromCampaign(
            AsyncCampaignGeneratorService.GenerateSynchronously(new CampaignGenerationRequest(new WorldSeed(0UL), RivalCount: 0))) with
        {
            ActiveStarSystemCoord = new HexCoordSaveEntry(0, 10),
            UsesOuterArmSol = null,
        };
        MultiScaleCampaignSession restoredSeed0Outer = restoreService.RestoreSession(seed0OuterSave);
        Assert.That(restoredSeed0Outer.Universe.FindStarSystem(restoredSeed0Outer.ActiveStarSystemCoord), Is.Not.Null);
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
}
