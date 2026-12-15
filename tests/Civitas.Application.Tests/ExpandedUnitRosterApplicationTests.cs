using Civitas.Application.Catalogs;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Application.UndoRedo;
using Civitas.Core.AI;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class ExpandedUnitRosterApplicationTests
{
    [Test]
    public void JsonCatalogLoaderRoundTripsAllSixNewUnitsWithoutErrors()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", "..", "..", ".."));
        string catalogDir = Path.Combine(repoRoot, "data", "catalogs");
        var loader = new JsonGameContentCatalogLoader(repoRoot);
        GameContentCatalog catalog = loader.Load(catalogDir, CatalogLoadMode.Complete);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(catalog.TryGetUnit("unit.scout", out UnitDefinition? scout), Is.True);
            Assert.That(scout!.UnitType, Is.EqualTo(UnitKind.Scout));
            Assert.That(scout.Domain, Is.EqualTo(UnitDomain.Land));

            Assert.That(catalog.TryGetUnit("unit.explorer_ship", out UnitDefinition? explorer), Is.True);
            Assert.That(explorer!.UnitType, Is.EqualTo(UnitKind.ExplorerShip));
            Assert.That(explorer.Domain, Is.EqualTo(UnitDomain.Naval));

            Assert.That(catalog.TryGetUnit("unit.envoy", out UnitDefinition? envoy), Is.True);
            Assert.That(envoy!.UnitType, Is.EqualTo(UnitKind.Envoy));
            Assert.That(envoy.Domain, Is.EqualTo(UnitDomain.Land));

            Assert.That(catalog.TryGetUnit("unit.recon_airship", out UnitDefinition? airship), Is.True);
            Assert.That(airship!.UnitType, Is.EqualTo(UnitKind.ReconAirship));
            Assert.That(airship.Domain, Is.EqualTo(UnitDomain.Air));

            Assert.That(catalog.TryGetUnit("unit.sensor_buoy", out UnitDefinition? buoy), Is.True);
            Assert.That(buoy!.SpaceUnitType, Is.EqualTo(SpaceUnitKind.SensorBuoy));
            Assert.That(buoy.Domain, Is.EqualTo(UnitDomain.Space));

            Assert.That(catalog.TryGetUnit("unit.mining_vessel", out UnitDefinition? miner), Is.True);
            Assert.That(miner!.SpaceUnitType, Is.EqualTo(SpaceUnitKind.MiningVessel));
            Assert.That(miner.Domain, Is.EqualTo(UnitDomain.Space));
        }
    }

    [Test]
    public async Task SaveAndRestoreRoundTripsAllExpandedPlanetaryAndSpaceUnits()
    {
        var campaign = new MultiScaleCampaignSession(
            new WorldSeed(918273645UL),
            new HexMapDimensions(16, 10, wrapsEastWest: true),
            new HexMapDimensions(9, 7, wrapsEastWest: false),
            new HexMapDimensions(7, 5, wrapsEastWest: false),
            new ResourceStockpile(food: 100, materials: 150, energy: 100, credits: 250, fusionFuel: 20));

        PlanetTurnSession planet = campaign.HomePlanetSession;
        Assert.That(planet.TrySettle(), Is.True);
        Assert.That(campaign.TryBuildSpaceport(), Is.True);

        // Place Scout, ExplorerShip, Envoy, ReconAirship on four distinct coordinates
        HexCoord? waterCoord = null;
        var landCoords = new List<HexCoord>();
        for (int r = 0; r < planet.Dimensions.Height; r++)
        {
            for (int c = 0; c < planet.Dimensions.Width; c++)
            {
                HexCoord coord = HexCoord.FromOffset(c, r);
                TerrainKind t = planet.GetTerrain(c, r);
                if (!waterCoord.HasValue && t.IsWaterTerrain())
                {
                    waterCoord = coord;
                }
                else if (landCoords.Count < 3 && t.IsPassableByLandUnit())
                {
                    landCoords.Add(coord);
                }
            }
        }

        Assert.That(waterCoord.HasValue, Is.True);
        Assert.That(landCoords, Has.Count.EqualTo(3));

        Assert.That(planet.TryPlaceOrReplaceUnit(landCoords[0], UnitKind.Scout, out PlanetaryUnitState? scout, out _), Is.True);
        Assert.That(planet.TryPlaceOrReplaceUnit(waterCoord!.Value, UnitKind.ExplorerShip, out PlanetaryUnitState? explorer, out _), Is.True);
        Assert.That(planet.TryPlaceOrReplaceUnit(landCoords[1], UnitKind.Envoy, out _, out _), Is.True);
        Assert.That(planet.TryPlaceOrReplaceUnit(landCoords[2], UnitKind.ReconAirship, out _, out _), Is.True);

        SpaceUnitState? buoy = campaign.LaunchSensorBuoy();
        SpaceUnitState? miner = campaign.LaunchMiningVessel();
        Assert.That(buoy, Is.Not.Null);
        Assert.That(miner, Is.Not.Null);
        Assert.That(campaign.HomeStarSystemSession.TryDeploySensorBuoy(buoy!.Id), Is.True);

        var saveService = new JsonCampaignSaveService();
        CampaignSaveSnapshot snapshot = CampaignSaveSnapshot.FromCampaign(campaign);
        string tempDir = Path.Combine(Path.GetTempPath(), "CivitasExpandedSaveTests", Guid.NewGuid().ToString("N"));
        string savePath = Path.Combine(tempDir, "save.json");
        CampaignSaveSnapshot loaded;
        try
        {
            await saveService.SaveAsync(snapshot, savePath).ConfigureAwait(false);
            loaded = await saveService.LoadAsync(savePath).ConfigureAwait(false);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }

        var restoreService = new CampaignRestoreService();
        MultiScaleCampaignSession restored = restoreService.RestoreSession(loaded);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(restored.HomePlanetSession.Units.Any(u => u.Kind == UnitKind.Scout && u.CatalogUnitId == "unit.scout"), Is.True);
            Assert.That(restored.HomePlanetSession.Units.Any(u => u.Kind == UnitKind.ExplorerShip && u.CatalogUnitId == "unit.explorer_ship"), Is.True);
            Assert.That(restored.HomePlanetSession.Units.Any(u => u.Kind == UnitKind.Envoy && u.CatalogUnitId == "unit.envoy"), Is.True);
            Assert.That(restored.HomePlanetSession.Units.Any(u => u.Kind == UnitKind.ReconAirship && u.CatalogUnitId == "unit.recon_airship"), Is.True);

            Assert.That(restored.HomeStarSystemSession.Units.Any(u => u.Kind == SpaceUnitKind.SensorBuoy && u.IsDeployed), Is.True);
            Assert.That(restored.HomeStarSystemSession.Units.Any(u => u.Kind == SpaceUnitKind.MiningVessel), Is.True);
        }

        _ = scout;
        _ = explorer;
    }

    [Test]
    public void FigureToolboxAndUndoCommandsSupportAllSixExpandedUnitsWithFullDeEnParity()
    {
        var en = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var de = new EmbeddedJsonLocalizationService(CivitasLanguage.German);

        foreach (SpaceUnitKind spaceKind in Enum.GetValues<SpaceUnitKind>())
        {
            Assert.That(FigureToolboxCatalog.TryGetBySpaceUnitKind(spaceKind, out FigureToolboxEntry? entry), Is.True);
            Assert.That(entry!.CanPlaceOnSpaceObject(SpaceObjectKind.Empty), Is.True);
            Assert.That(entry.CanPlaceOnSpaceObject(SpaceObjectKind.AsteroidBelt), Is.True);
            Assert.That(entry.CanPlaceOnSpaceObject(SpaceObjectKind.Sun), Is.False);
            Assert.That(entry.CanPlaceOnTerrain(TerrainKind.Grassland), Is.False);
        }

        FigureToolboxEntry explorerEntry = FigureToolboxCatalog.TryGetByUnitKind(UnitKind.ExplorerShip, out FigureToolboxEntry? exp)
            ? exp!
            : throw new InvalidOperationException();
        FigureToolboxEntry airshipEntry = FigureToolboxCatalog.TryGetByUnitKind(UnitKind.ReconAirship, out FigureToolboxEntry? air)
            ? air!
            : throw new InvalidOperationException();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(explorerEntry.CanPlaceOnTerrain(TerrainKind.Ocean), Is.True);
            Assert.That(explorerEntry.CanPlaceOnTerrain(TerrainKind.Grassland), Is.False);
            Assert.That(airshipEntry.CanPlaceOnTerrain(TerrainKind.Mountain), Is.True);
            Assert.That(airshipEntry.CanPlaceOnTerrain(TerrainKind.Ocean), Is.True);
            Assert.That(FigureToolboxCatalog.TryGetBySpaceUnitKind((SpaceUnitKind)999, out _), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => airshipEntry.CanPlaceOnSpaceObject((SpaceObjectKind)999));

            foreach (string key in en.GetCatalog(CivitasLanguage.English).Keys)
            {
                Assert.That(de.GetCatalog(CivitasLanguage.German).ContainsKey(key), Is.True, $"Missing German key: {key}");
            }

            foreach (string key in de.GetCatalog(CivitasLanguage.German).Keys)
            {
                Assert.That(en.GetCatalog(CivitasLanguage.English).ContainsKey(key), Is.True, $"Missing English key: {key}");
            }
        }

        // Undo/Redo check for RecruitUnitCommand + PlanetUnitActionCommand (SurveyArea).
        var dims = new HexMapDimensions(12, 8, wrapsEastWest: false);
        var terrain = new TerrainKind[dims.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        var session = new PlanetTurnSession(dims, terrain, new BorderGrid(dims), HexCoord.FromOffset(3, 3), initialStockpile: new ResourceStockpile(food: 50, materials: 50, credits: 100));
        var history = new UndoRedoService(en);

        var recruitScout = new RecruitUnitCommand(session, UnitKind.Scout, HexCoord.FromOffset(3, 3));
        Assert.That(history.Execute(recruitScout), Is.True);
        Assert.That(recruitScout.RecruitedUnit, Is.Not.Null);
        int scoutId = recruitScout.RecruitedUnit!.Id;

        var surveyAction = new PlanetUnitActionCommand(session, scoutId, UnitActionKind.SurveyArea, HexCoord.FromOffset(4, 3));
        Assert.That(history.Execute(surveyAction), Is.True);
        Assert.That(surveyAction.ActionKey, Is.EqualTo("undo.action.survey_area"));
        Assert.That(history.Undo(), Is.True);
        Assert.That(session.TryGetUnit(scoutId, out PlanetaryUnitState? restoredScout), Is.True);
        Assert.That(restoredScout!.ActionPoints, Is.EqualTo(2));
        Assert.That(history.Redo(), Is.True);
        Assert.That(session.TryGetUnit(scoutId, out PlanetaryUnitState? redoneScout), Is.True);
        Assert.That(redoneScout!.ActionPoints, Is.EqualTo(1));

        // Localized UnitActionResult formatting works in both EN and DE without raw English leakage.
        var reconResult = new UnitActionResult(true, UnitActionKind.AerialRecon, scoutId, HexCoord.FromOffset(4, 3), 1, "raw", revealedTileCount: 7, revealedRadius: 8);
        var diploResult = new UnitActionResult(true, UnitActionKind.DiplomaticMission, scoutId, HexCoord.FromOffset(4, 3), 1, "raw", diplomaticMissionCompleted: true, diplomaticCreditsGained: 12, diplomaticRivalName: "Aurelia", diplomaticRelationDelta: 20, diplomaticNewStance: DiplomaticStance.OpenTrade);
        var boatsResult = new UnitActionResult(true, UnitActionKind.BuildImprovement, scoutId, HexCoord.FromOffset(4, 3), 1, "raw", improvementBuilt: true, builtImprovementKind: TileImprovementKind.FishingBoats);
        var noApDiplo = UnitActionResult.Failure(UnitActionKind.DiplomaticMission, scoutId, HexCoord.FromOffset(4, 3), "Diplomatic Mission requires 1 AP.");
        using (Assert.EnterMultipleScope())
        {
            Assert.That(de.FormatUnitActionStatus(reconResult), Does.Contain("Luftaufklärung").And.Contain("Radius 8"));
            Assert.That(en.FormatUnitActionStatus(reconResult), Does.Contain("Aerial Recon").And.Contain("radius 8"));
            Assert.That(de.FormatUnitActionStatus(diploResult), Does.Contain("Gesandtenmission").And.Contain("Freier Handel"));
            Assert.That(en.FormatUnitActionStatus(diploResult), Does.Contain("Envoy mission").And.Contain("Open Trade"));
            Assert.That(de.FormatUnitActionStatus(boatsResult), Does.Contain("Fischerboote"));
            Assert.That(en.FormatUnitActionStatus(boatsResult), Does.Contain("Fishing Boats"));
            Assert.That(de.FormatUnitActionStatus(noApDiplo), Does.Contain("Aktionspunkte"));
            Assert.That(en.FormatUnitActionStatus(noApDiplo), Does.Contain("action points"));
        }
    }

    [Test]
    public async Task SaveAndRestorePreservesRivalDiplomacyHomeUnitsAndOuterSystemCraftWhenViewingMars()
    {
        var campaign = new MultiScaleCampaignSession(
            new WorldSeed(55667788UL),
            new HexMapDimensions(16, 10, wrapsEastWest: true),
            new HexMapDimensions(9, 7, wrapsEastWest: false),
            new HexMapDimensions(15, 11, wrapsEastWest: false),
            new ResourceStockpile(food: 100, materials: 150, energy: 100, credits: 250, fusionFuel: 20),
            rivalCount: 1);

        Assert.That(campaign.HomePlanetSession.TrySettle(), Is.True);
        Assert.That(campaign.TryBuildSpaceport(), Is.True);

        RivalNationState rival = campaign.HomePlanetSession.RivalNations[0];
        rival.SetRelation(new DiplomaticRelation(PlanetTurnSession.PlayerCivilizationId, 20, DiplomaticStance.OpenTrade, 1));
        Assert.That(campaign.HomePlanetSession.RecruitUnit(UnitKind.Envoy, campaign.HomePlanetSession.Settler.Position), Is.Not.Null);

        // Send a MiningVessel into an outer star system.
        HexCoord? foundOuter = null;
        for (int r = 0; r < campaign.GalaxyDimensions.Height && !foundOuter.HasValue; r++)
        {
            for (int c = 0; c < campaign.GalaxyDimensions.Width; c++)
            {
                HexCoord candidate = HexCoord.FromOffset(c, r);
                if (candidate != campaign.GalaxySession.Map.HomeSystemCoord &&
                    campaign.GalaxySession.Map.GetObject(candidate) == SpaceObjectKind.StarSystem)
                {
                    foundOuter = candidate;
                    break;
                }
            }
        }

        Assert.That(foundOuter.HasValue, Is.True);
        HexCoord outerSystemCoord = foundOuter!.Value;
        campaign.GalaxySession.Map.Fog.RevealRadius(outerSystemCoord, 0);

        Assert.That(campaign.GalaxySession.TryGetOrMaterializeStarSystem(outerSystemCoord, out StarSystemTurnSession? outerSystem), Is.True);
        Assert.That(outerSystem!.TryPlaceOrReplaceToolboxUnit(SpaceUnitKind.MiningVessel, outerSystem.Map.EarthCoord, out _), Is.True);

        // Switch to colonized Mars, place a Scout on Mars, then switch back to Earth before saving so Mars is inactive!
        HexCoord marsCoord = campaign.HomeStarSystemSession.Map.MarsCoord!.Value;
        Assert.That(campaign.TryRestoreActiveLocation(campaign.GalaxySession.Map.HomeSystemCoord, marsCoord, markColonized: true), Is.True);
        Assert.That(campaign.ActivePlanetSession.TryPlaceOrReplaceUnit(HexCoord.FromOffset(3, 3), UnitKind.Scout, out _, out _), Is.True);
        Assert.That(campaign.TrySelectPlanet(campaign.HomeStarSystemSession.Map.EarthCoord), Is.True);
        Assert.That(campaign.IsOnHomePlanet, Is.True);

        CampaignSaveSnapshot snapshot = CampaignSaveSnapshot.FromCampaign(campaign);
        string tempDir = Path.Combine(Path.GetTempPath(), "CivitasMultiSystemSaveTests", Guid.NewGuid().ToString("N"));
        string savePath = Path.Combine(tempDir, "save.json");
        CampaignSaveSnapshot loaded;
        try
        {
            var saveService = new JsonCampaignSaveService();
            await saveService.SaveAsync(snapshot, savePath).ConfigureAwait(false);
            loaded = await saveService.LoadAsync(savePath).ConfigureAwait(false);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }

        MultiScaleCampaignSession restored = new CampaignRestoreService().RestoreSession(loaded);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(restored.HomePlanetSession.Units.Any(u => u.Kind == UnitKind.Envoy), Is.True);
            Assert.That(restored.HomeStarSystemSession.TryGetColonizedPlanet(marsCoord, out ColonizedBody? restoredMars), Is.True);
            Assert.That(restoredMars!.Session.Units.Any(u => u.Kind == UnitKind.Scout), Is.True);
            Assert.That(restored.HomePlanetSession.RivalNations[0].Diplomacy[PlanetTurnSession.PlayerCivilizationId].Stance, Is.EqualTo(DiplomaticStance.OpenTrade));
            Assert.That(restored.GalaxySession.VisitedStarSystems.TryGetValue(outerSystemCoord, out StarSystemTurnSession? restoredOuter), Is.True);
            Assert.That(restoredOuter!.Units.Any(u => u.Kind == SpaceUnitKind.MiningVessel), Is.True);
        }
    }
}
