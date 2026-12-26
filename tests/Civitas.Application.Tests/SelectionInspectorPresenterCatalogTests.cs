using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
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
internal sealed class SelectionInspectorPresenterCatalogTests
{
    [Test]
    public void InspectorUsesCatalogUnitStatsVariantsBiomeYieldsAndPlanetAtmosphere()
    {
        var biomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int grassIdx = biomes.FindIndex(static b => b.TerrainType == TerrainKind.Grassland);
        BiomeDefinition origGrass = biomes[grassIdx];
        biomes[grassIdx] = new BiomeDefinition(
            origGrass.Id, origGrass.TerrainType, origGrass.DisplayNameKey,
            movementCost: 5, baseFood: 7, origGrass.BaseMaterials,
            origGrass.BaseEnergy, origGrass.BaseCredits, origGrass.Passable, origGrass.Tags);

        var units = new List<UnitDefinition>(GameContentCatalog.Default.Units);
        int warriorIdx = units.FindIndex(static u => u.Id == "unit.warrior");
        UnitDefinition origWarrior = units[warriorIdx];
        units[warriorIdx] = new UnitDefinition(
            origWarrior.Id, origWarrior.UnitType, origWarrior.CivilizationId, origWarrior.VariantId,
            origWarrior.DisplayNameKey, maxHealth: 175, origWarrior.MovementPoints, origWarrior.SightRange,
            attackStrength: 27, defenseStrength: 19, origWarrior.Domain, origWarrior.Layer,
            origWarrior.Tags, origWarrior.SpaceUnitType, origWarrior.ActionPoints, origWarrior.RecruitmentCost,
            origWarrior.ArchetypeId, origWarrior.ModelKey, origWarrior.EmblemKey);

        var sites = new List<SiteDefinition>(GameContentCatalog.Default.Sites);
        int outpostIdx = sites.FindIndex(static s => s.SiteKind == SpecializedSiteKind.Outpost);
        SiteDefinition origOutpost = sites[outpostIdx];
        sites[outpostIdx] = new SiteDefinition(
            origOutpost.Id, origOutpost.SiteKind, "Frontier Bastion",
            origOutpost.BuildCostMaterials, origOutpost.MaintenanceCredits, origOutpost.YieldBonus,
            origOutpost.UnlockTechId, origOutpost.Tags, origOutpost.BuildCost,
            origOutpost.WorkedTileRadius, visionRadius: 6, defenseBonus: 13,
            origOutpost.BorderTariffBonus, origOutpost.IsConcealed, origOutpost.IsRestrictedAccess);

        var planets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int earthIdx = planets.FindIndex(static p => p.Id == "planet.earth_like");
        PlanetArchetypeDefinition origEarth = planets[earthIdx];
        planets[earthIdx] = new PlanetArchetypeDefinition(
            origEarth.Id, origEarth.PlanetType, origEarth.DisplayNameKey,
            origEarth.DefaultWidth, origEarth.DefaultHeight,
            hasAtmosphere: false, hasOcean: origEarth.HasOcean,
            origEarth.AllowedBiomeIds, origEarth.Tags, origEarth.BodyKind);

        var catalog = new GameContentCatalog(
            biomes, units, sites,
            GameContentCatalog.Default.Techs, planets);

        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, PlanetDimensions: new HexMapDimensions(16, 10, true), RivalCount: 0, RevealStartingSlice: true, ContentCatalog: catalog));
        PlanetTurnSession session = campaign.HomePlanetSession;
        session.Stockpile.AddYields(new ResourceYield(materials: 100, energy: 20, credits: 100));

        HexCoord? grassTile = null;
        for (int r = 0; r < session.Dimensions.Height && !grassTile.HasValue; r++)
        {
            for (int c = 0; c < session.Dimensions.Width; c++)
            {
                if (session.GetTerrain(c, r) == TerrainKind.Grassland)
                {
                    grassTile = HexCoord.FromOffset(c, r);
                    break;
                }
            }
        }

        Assert.That(grassTile.HasValue, Is.True);
        PlanetaryUnitState? warrior = session.RecruitUnit(UnitKind.Warrior, grassTile!.Value);
        Assert.That(warrior, Is.Not.Null);
        Assert.That(session.TryEstablishSpecializedSite(grassTile.Value, SpecializedSiteKind.Outpost), Is.True);

        var presenter = new SelectionInspectorPresenter();
        SelectionInspectorSnapshot snapshot = presenter.Inspect(
            campaign, MapScale.Planet, grassTile.Value, isFogEnabled: false, selectedPlanetUnitId: warrior!.Id);

        Assert.That(snapshot.UnitStats, Is.Not.Null);
        Assert.That(snapshot.UnitStats!.MaxHealth, Is.EqualTo(175));
        Assert.That(snapshot.UnitStats.CombatStrength, Is.EqualTo(27));
        Assert.That(snapshot.Properties.Any(static p => p.Label == "Access"), Is.False);
        Assert.That(snapshot.SummaryLine, Does.Contain("5 MP"));
        Assert.That(snapshot.HeaderTooltip, Does.Contain("5 MP"));
        Assert.That(snapshot.Properties.Any(static p => p.Label == "Yield" && p.Value.Contains("+7F", StringComparison.Ordinal)), Is.True);
        Assert.That(snapshot.Properties.Any(static p => p.Label == "Site" && p.Value.Contains("Frontier Bastion", StringComparison.Ordinal)), Is.True);
        Assert.That(snapshot.Properties.Any(static p => p.Label == "Site Stats" && p.Value.Contains("+13", StringComparison.Ordinal) && p.Value.Contains("Vis 6", StringComparison.Ordinal)), Is.True);

        // Variant recruited by catalog ID preserves its localized name and variant strength.
        PlanetaryUnitState? altay = session.RecruitUnitByCatalogId("unit.turkey.altay_mbt", grassTile.Value);
        Assert.That(altay, Is.Not.Null);
        SelectionInspectorSnapshot altaySnapshot = presenter.Inspect(
            campaign, MapScale.Planet, grassTile.Value, isFogEnabled: false, selectedPlanetUnitId: altay!.Id);
        Assert.That(altaySnapshot.UnitStats, Is.Not.Null);
        Assert.That(altaySnapshot.UnitStats!.DisplayName, Is.EqualTo("Altay MBT"));
        Assert.That(altaySnapshot.UnitStats.CombatStrength, Is.EqualTo(16));

        // StarSystem inspector honors HasAtmosphere=false override on EarthLike.
        SelectionInspectorSnapshot starSystemEarth = presenter.Inspect(
            campaign, MapScale.StarSystem, campaign.HomeStarSystemSession.Map.EarthCoord, isFogEnabled: false);
        Assert.That(starSystemEarth.Properties.Any(static p => p.Label == "Atmosphere" && p.Value.Contains("Airless", StringComparison.Ordinal)), Is.True);

        // StarSystem inspector honors BodyKind override on Mars even if an uncataloged descriptor carried DesertWorld.
        var volcanicPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int marsVolcanicIdx = volcanicPlanets.FindIndex(static p => p.Id == "planet.mars");
        PlanetArchetypeDefinition origMarsVolcanic = volcanicPlanets[marsVolcanicIdx];
        volcanicPlanets[marsVolcanicIdx] = new PlanetArchetypeDefinition(
            origMarsVolcanic.Id, origMarsVolcanic.PlanetType, origMarsVolcanic.DisplayNameKey,
            origMarsVolcanic.DefaultWidth, origMarsVolcanic.DefaultHeight,
            origMarsVolcanic.HasAtmosphere, origMarsVolcanic.HasOcean, origMarsVolcanic.AllowedBiomeIds,
            origMarsVolcanic.Tags, PlanetBodyKind.Volcanic);
        var volcanicCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, volcanicPlanets);
        MultiScaleCampaignSession volcanicCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, PlanetDimensions: new HexMapDimensions(16, 10, true), RivalCount: 0, RevealStartingSlice: true, ContentCatalog: volcanicCatalog));
        SelectionInspectorSnapshot starSystemMars = presenter.Inspect(
            volcanicCampaign, MapScale.StarSystem, volcanicCampaign.HomeStarSystemSession.Map.MarsCoord!.Value, isFogEnabled: false);
        Assert.That(starSystemMars.Properties.Any(static p => p.Label == "Body Kind" && p.Value.Contains("Volcanic", StringComparison.Ordinal)), Is.True);

        // Extreme baseFood (int.MaxValue) + Farm (+2F) + Tornado (-2F) matches core PlanetTurnSession yield in long precision (int.MaxValue).
        var maxBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int maxGrassIdx = maxBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Grassland);
        BiomeDefinition maxGrassOrig = maxBiomes[maxGrassIdx];
        maxBiomes[maxGrassIdx] = new BiomeDefinition(
            maxGrassOrig.Id, maxGrassOrig.TerrainType, maxGrassOrig.DisplayNameKey, maxGrassOrig.MovementCost,
            baseFood: int.MaxValue, baseMaterials: 0, baseEnergy: 0, baseCredits: 0, maxGrassOrig.Passable, maxGrassOrig.Tags);
        var maxCatalog = new GameContentCatalog(
            maxBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        MultiScaleCampaignSession maxCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, PlanetDimensions: new HexMapDimensions(16, 10, true), RivalCount: 0, RevealStartingSlice: true, ContentCatalog: maxCatalog));
        PlanetTurnSession maxSession = maxCampaign.HomePlanetSession;
        HexCoord? maxGrassTile = null;
        for (int r = 0; r < maxSession.Dimensions.Height && !maxGrassTile.HasValue; r++)
        {
            for (int c = 0; c < maxSession.Dimensions.Width; c++)
            {
                if (maxSession.GetTerrain(c, r) == TerrainKind.Grassland)
                {
                    maxGrassTile = HexCoord.FromOffset(c, r);
                    break;
                }
            }
        }

        Assert.That(maxGrassTile.HasValue, Is.True);
        maxSession.RestoreState(
            turnNumber: 1,
            new ResourceYield(),
            terrainOverrides: [(maxGrassTile!.Value, TerrainKind.Grassland)],
            settlements: [],
            sites: [],
            units: [.. maxSession.Units],
            unlockedProgressionNodeIds: [],
            improvements: [(maxGrassTile.Value, TileImprovementKind.Farm)],
            roadTiles: [],
            weatherCells: [new WeatherCell(maxGrassTile.Value, WeatherKind.Tornado, 2)]);
        int expectedCoreFood = maxSession.CalculateTileYield(maxGrassTile.Value).Food;
        Assert.That(expectedCoreFood, Is.EqualTo(int.MaxValue));
        SelectionInspectorSnapshot maxTileSnapshot = presenter.Inspect(maxCampaign, MapScale.Planet, maxGrassTile.Value, isFogEnabled: false);
        string? yieldText = maxTileSnapshot.Properties.FirstOrDefault(static p => p.Label == "Yield").Value;
        Assert.That(yieldText, Does.Contain($"+{expectedCoreFood}F"));

        // Event chronicle resolves localized tech display names instead of raw catalog DisplayNameKey tokens.
        using var eventLog = new Civitas.Application.Events.CampaignEventLogService(
            new Civitas.Application.Localization.EmbeddedJsonLocalizationService(Civitas.Application.Localization.CivitasLanguage.English),
            new Civitas.Application.Events.DomainEventBus());
        maxSession.Stockpile.AddYields(new ResourceYield(credits: 25));
        Assert.That(maxSession.TrySettle(), Is.True);
        Assert.That(maxSession.TryUnlockProgressionNode(Civitas.Core.Progression.DefaultProgressionCatalog.FireNodeId), Is.True);
        Assert.That(maxSession.TryUnlockProgressionNode(Civitas.Core.Progression.DefaultProgressionCatalog.AgricultureNodeId), Is.True);
        var unlockEvt = maxSession.Events.PeekAll().OfType<Civitas.Core.Events.TechUnlockedEvent>().Last();
        string formattedUnlock = eventLog.FormatEvent(unlockEvt);
        Assert.That(formattedUnlock, Does.Contain("Agriculture"));
        Assert.That(formattedUnlock, Does.Not.Contain("tech.agriculture"));

        // Custom same-terrain biome name, custom planet archetype name, and catalog unit name surface cleanly in UI presenters/helpers.
        var customBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes)
        {
            new("biome.emerald_basin", TerrainKind.Grassland, "Emerald Basin", 1, 2, 0, 0, 1, true, ["land", "custom"]),
        };
        var customPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int earthCustomIdx = customPlanets.FindIndex(static p => p.Id == "planet.earth_like");
        PlanetArchetypeDefinition origEarthCustom = customPlanets[earthCustomIdx];
        customPlanets[earthCustomIdx] = new PlanetArchetypeDefinition(
            origEarthCustom.Id, origEarthCustom.PlanetType, origEarthCustom.DisplayNameKey,
            origEarthCustom.DefaultWidth, origEarthCustom.DefaultHeight,
            origEarthCustom.HasAtmosphere, origEarthCustom.HasOcean,
            origEarthCustom.AllowedBiomeIds.Select(static id => id == "biome.grassland" ? "biome.emerald_basin" : id).ToArray(),
            origEarthCustom.Tags, origEarthCustom.BodyKind);
        int marsCustomIdx = customPlanets.FindIndex(static p => p.Id == "planet.mars");
        PlanetArchetypeDefinition origMarsCustom = customPlanets[marsCustomIdx];
        customPlanets[marsCustomIdx] = new PlanetArchetypeDefinition(
            origMarsCustom.Id, origMarsCustom.PlanetType, "Ares Red",
            origMarsCustom.DefaultWidth, origMarsCustom.DefaultHeight,
            origMarsCustom.HasAtmosphere, origMarsCustom.HasOcean, origMarsCustom.AllowedBiomeIds,
            origMarsCustom.Tags, origMarsCustom.BodyKind);
        var uiNameCatalog = new GameContentCatalog(
            customBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, customPlanets);
        MultiScaleCampaignSession uiNameCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, PlanetDimensions: new HexMapDimensions(16, 10, true), RivalCount: 0, RevealStartingSlice: true, ContentCatalog: uiNameCatalog));
        PlanetTurnSession uiPlanet = uiNameCampaign.HomePlanetSession;
        HexCoord uiGrassTile = uiPlanet.Settler.Position;
        uiPlanet.RestoreState(
            turnNumber: 1,
            new ResourceYield(food: 50, materials: 50, energy: 50, credits: 200),
            terrainOverrides: [(uiGrassTile, TerrainKind.Grassland)],
            settlements: [],
            sites: [],
            units: [.. uiPlanet.Units],
            unlockedProgressionNodeIds: [],
            improvements: [],
            roadTiles: [],
            weatherCells: []);
        PlanetaryUnitState? uiAltay = uiPlanet.RecruitUnitByCatalogId("unit.turkey.altay_mbt", uiGrassTile);
        Assert.That(uiAltay, Is.Not.Null);

        SelectionInspectorSnapshot uiBiomeSnap = presenter.Inspect(
            uiNameCampaign, MapScale.Planet, uiGrassTile, isFogEnabled: false, selectedPlanetUnitId: uiAltay!.Id);
        Assert.That(uiBiomeSnap.SummaryLine, Does.Contain("Emerald Basin"));
        Assert.That(uiBiomeSnap.HeaderTooltip, Does.Contain("Emerald Basin"));

        SelectionInspectorSnapshot uiMarsSnap = presenter.Inspect(
            uiNameCampaign, MapScale.StarSystem, uiNameCampaign.HomeStarSystemSession.Map.MarsCoord!.Value, isFogEnabled: false);
        Assert.That(uiMarsSnap.Properties.Any(static p => p.Label == "Body Kind" && p.Value == "Ares Red"), Is.True);
        var enLoc = new Civitas.Application.Localization.EmbeddedJsonLocalizationService(Civitas.Application.Localization.CivitasLanguage.English);
        Assert.That(
            Civitas.Application.Localization.LocalizationDisplayHelpers.GetPlanetArchetypeName(
                enLoc, uiNameCatalog, PlanetKind.Mars, PlanetBodyKind.DesertWorld, "planet.mars"),
            Is.EqualTo("Ares Red"));

        var ledgerPresenter = new CampaignLedgerPresenter(enLoc);
        IReadOnlyList<LedgerRowViewModel> overviewRows = ledgerPresenter.BuildLedgerRows(
            uiNameCampaign, LedgerTabKind.Overview, MapScale.Planet, isGridVisible: false, isFogEnabled: false, selectedCoord: uiGrassTile);
        LedgerRowViewModel altayLedgerRow = overviewRows.First(r => r.Category == "Unit" && r.Item.Contains($"#{uiAltay.Id}", StringComparison.Ordinal));
        Assert.That(altayLedgerRow.Item, Does.Contain("Altay MBT"));
        Assert.That(altayLedgerRow.Item, Does.Not.Contain("Warrior"));
        Assert.That(overviewRows.First(static r => r.Category == "Selected Hex").Item, Is.EqualTo("Emerald Basin"));

        // Economy ledger uses the custom biome name consistently across Surveyed Biome, Tile Improvement, Deposit, and Weather rows.
        HexCoord? depositTile = null;
        for (int r = 0; r < uiPlanet.Dimensions.Height && !depositTile.HasValue; r++)
        {
            for (int c = 0; c < uiPlanet.Dimensions.Width; c++)
            {
                if (uiPlanet.GetResourceDeposit(c, r) is not null)
                {
                    depositTile = HexCoord.FromOffset(c, r);
                    break;
                }
            }
        }

        Assert.That(depositTile.HasValue, Is.True);
        uiPlanet.RestoreState(
            turnNumber: 1,
            new ResourceYield(food: 50, materials: 50, energy: 50, credits: 200),
            terrainOverrides: [(uiGrassTile, TerrainKind.Grassland), (depositTile!.Value, TerrainKind.Grassland)],
            settlements: [],
            sites: [],
            units: [.. uiPlanet.Units],
            unlockedProgressionNodeIds: [],
            improvements: [(uiGrassTile, TileImprovementKind.Farm)],
            roadTiles: [],
            weatherCells: [new WeatherCell(uiGrassTile, WeatherKind.RainCloud, 2)]);
        IReadOnlyList<LedgerRowViewModel> ecoRows = ledgerPresenter.BuildLedgerRows(
            uiNameCampaign, LedgerTabKind.Economy, MapScale.Planet, isGridVisible: false, isFogEnabled: false, selectedCoord: uiGrassTile);
        Assert.That(ecoRows.Any(static r => r.Category == "Surveyed Biome" && r.Item == "Emerald Basin"), Is.True);
        Assert.That(ecoRows.Any(static r => r.Category == "Tile Improvement" && r.Status.Contains("on Emerald Basin", StringComparison.Ordinal)), Is.True);
        Assert.That(ecoRows.Any(static r => r.Category == "Planetary Deposit" && r.Status.Contains("on Emerald Basin", StringComparison.Ordinal)), Is.True);
        Assert.That(ecoRows.Any(static r => r.Category == "Weather" && r.Status.Contains("Emerald Basin", StringComparison.Ordinal)), Is.True);

        // Barren planet switcher fallback uses Session.BodyKind / Session.PlanetArchetypeId when descriptor omits them.
        var barrenPlanets = new List<PlanetArchetypeDefinition>(customPlanets);
        int barrenIdx = barrenPlanets.FindIndex(static p => p.Id == "planet.barren_rock");
        PlanetArchetypeDefinition origBarren = barrenPlanets[barrenIdx];
        barrenPlanets[barrenIdx] = new PlanetArchetypeDefinition(
            origBarren.Id, origBarren.PlanetType, "Cinder Rock",
            origBarren.DefaultWidth, origBarren.DefaultHeight,
            origBarren.HasAtmosphere, origBarren.HasOcean, origBarren.AllowedBiomeIds,
            origBarren.Tags, origBarren.BodyKind);
        var barrenCatalog = new GameContentCatalog(
            customBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, barrenPlanets);
        string resolvedBarrenSwitcherName = Civitas.Application.Localization.LocalizationDisplayHelpers.GetPlanetArchetypeName(
            enLoc, barrenCatalog, PlanetKind.VolcanicToxic, PlanetBodyKind.Barren, "planet.barren_rock");
        Assert.That(resolvedBarrenSwitcherName, Is.EqualTo("Cinder Rock"));

        // Sites ledger displays custom catalog SiteDefinition DisplayNameKey for both site type and upgrade target.
        Assert.That(uiPlanet.TryEstablishSpecializedSite(uiGrassTile, SpecializedSiteKind.Outpost), Is.True);
        IReadOnlyList<LedgerRowViewModel> defaultSitesRows = ledgerPresenter.BuildLedgerRows(
            campaign, LedgerTabKind.Sites, MapScale.Planet, isGridVisible: false, isFogEnabled: false, selectedCoord: grassTile.Value);
        Assert.That(defaultSitesRows.Any(static r => r.Category == "Specialized Site" && r.Item.Contains("Frontier Bastion", StringComparison.Ordinal)), Is.True);

        // StarSystem inspector keeps Luna Airless when Complete catalog omits planet.lunar_moon despite EarthLike/AridMars presence.
        var earthAndMarsCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites, GameContentCatalog.Default.Techs,
            [
                GameContentCatalog.Default.PlanetArchetypes.First(static p => p.Id == "planet.earth_like"),
                GameContentCatalog.Default.PlanetArchetypes.First(static p => p.Id == "planet.arid_mars"),
            ]);
        MultiScaleCampaignSession moonlessCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, PlanetDimensions: new HexMapDimensions(16, 10, true), RivalCount: 0, RevealStartingSlice: true, ContentCatalog: earthAndMarsCatalog));
        SelectionInspectorSnapshot moonSnap = presenter.Inspect(
            moonlessCampaign, MapScale.StarSystem, moonlessCampaign.HomeStarSystemSession.Map.MoonCoord, isFogEnabled: false);
        Assert.That(moonSnap.Properties.Any(static p => p.Label == "Atmosphere" && p.Value.Contains("Airless", StringComparison.Ordinal)), Is.True);

        // Space unit catalog DisplayNameKey override renders in StarSystem inspector and Overview ledger.
        var spaceNameUnits = new List<UnitDefinition>(GameContentCatalog.Default.Units);
        int probeIdx = spaceNameUnits.FindIndex(static u => u.Id == "unit.space_probe");
        UnitDefinition origProbe = spaceNameUnits[probeIdx];
        spaceNameUnits[probeIdx] = new UnitDefinition(
            origProbe.Id, origProbe.UnitType, origProbe.CivilizationId, origProbe.VariantId,
            "Deep Void Probe", origProbe.MaxHealth, origProbe.MovementPoints, origProbe.SightRange,
            origProbe.AttackStrength, origProbe.DefenseStrength, origProbe.Domain, origProbe.Layer,
            origProbe.Tags, origProbe.SpaceUnitType, origProbe.ActionPoints, origProbe.RecruitmentCost,
            origProbe.ArchetypeId, origProbe.ModelKey, origProbe.EmblemKey);
        var spaceNameCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, spaceNameUnits, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        MultiScaleCampaignSession spaceNameCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, PlanetDimensions: new HexMapDimensions(16, 10, true), RivalCount: 0, RevealStartingSlice: true, ContentCatalog: spaceNameCatalog));
        spaceNameCampaign.HomePlanetSession.TrySettle();
        spaceNameCampaign.HomeStarSystemSession.HasSpaceport = true;
        spaceNameCampaign.EmpireStockpile.AddYields(new ResourceYield(materials: 30, energy: 30, credits: 100));
        SpaceUnitState? launchedProbe = spaceNameCampaign.HomeStarSystemSession.LaunchSpaceProbe(spaceNameCampaign.EmpireStockpile);
        Assert.That(launchedProbe, Is.Not.Null);
        SelectionInspectorSnapshot probeSnap = presenter.Inspect(
            spaceNameCampaign, MapScale.StarSystem, launchedProbe!.Position, isFogEnabled: false, selectedSpaceUnitId: launchedProbe.Id);
        Assert.That(probeSnap.UnitStats!.DisplayName, Is.EqualTo("Deep Void Probe"));
        IReadOnlyList<LedgerRowViewModel> starOverviewRows = ledgerPresenter.BuildLedgerRows(
            spaceNameCampaign, LedgerTabKind.Overview, MapScale.StarSystem, isGridVisible: false, isFogEnabled: false, selectedCoord: null);
        Assert.That(starOverviewRows.Any(static r => r.Category == "Spacecraft" && r.Item == "Deep Void Probe"), Is.True);
        IReadOnlyList<LedgerRowViewModel> starSitesRows = ledgerPresenter.BuildLedgerRows(
            spaceNameCampaign, LedgerTabKind.Sites, MapScale.StarSystem, isGridVisible: false, isFogEnabled: false, selectedCoord: null);
        Assert.That(starSitesRows.Any(static r => r.Category == "Space Unit" && r.Item == "Deep Void Probe"), Is.True);

        // StarSystem-only spacecraft retains its custom catalog DisplayNameKey after jumping to Galaxy scale.
        SpaceUnitState jumpedGalaxyProbe = spaceNameCampaign.GalaxySession.EnterUnitFromJumpGate(launchedProbe);
        SelectionInspectorSnapshot galProbeSnap = presenter.Inspect(
            spaceNameCampaign, MapScale.Galaxy, jumpedGalaxyProbe.Position, isFogEnabled: false, selectedSpaceUnitId: jumpedGalaxyProbe.Id);
        Assert.That(galProbeSnap.UnitStats!.DisplayName, Is.EqualTo("Deep Void Probe"));
        IReadOnlyList<LedgerRowViewModel> galOverviewRows = ledgerPresenter.BuildLedgerRows(
            spaceNameCampaign, LedgerTabKind.Overview, MapScale.Galaxy, isGridVisible: false, isFogEnabled: false, selectedCoord: null);
        Assert.That(galOverviewRows.Any(static r => r.Category == "Starship" && r.Item == "Deep Void Probe"), Is.True);
        IReadOnlyList<LedgerRowViewModel> galSitesRows = ledgerPresenter.BuildLedgerRows(
            spaceNameCampaign, LedgerTabKind.Sites, MapScale.Galaxy, isGridVisible: false, isFogEnabled: false, selectedCoord: null);
        Assert.That(galSitesRows.Any(static r => r.Category == "Galactic Unit" && r.Item == "Deep Void Probe"), Is.True);

        // StarSystem inspector matches StarSystemTurnSession AridMars/Moon preference over EarthLike/Moon when planet.lunar_moon changes body kind.
        var lunarPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int lunarIdx = lunarPlanets.FindIndex(static p => p.Id == "planet.lunar_moon");
        PlanetArchetypeDefinition origLunar = lunarPlanets[lunarIdx];
        lunarPlanets[lunarIdx] = new PlanetArchetypeDefinition(
            origLunar.Id, origLunar.PlanetType, origLunar.DisplayNameKey, origLunar.DefaultWidth, origLunar.DefaultHeight,
            origLunar.HasAtmosphere, origLunar.HasOcean, origLunar.AllowedBiomeIds, origLunar.Tags, PlanetBodyKind.Barren);
        lunarPlanets.Add(new PlanetArchetypeDefinition(
            "planet.earth_moon_alt", PlanetKind.EarthLike, "Earthlike Moon", 10, 8, hasAtmosphere: true, hasOcean: false, ["biome.grassland"], ["moon"], PlanetBodyKind.Moon));
        lunarPlanets.Add(new PlanetArchetypeDefinition(
            "planet.arid_moon_alt", PlanetKind.AridMars, "Arid Moon", 10, 8, hasAtmosphere: false, hasOcean: false, ["biome.desert"], ["moon"], PlanetBodyKind.Moon));
        var splitMoonCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, lunarPlanets);
        MultiScaleCampaignSession splitMoonCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, PlanetDimensions: new HexMapDimensions(16, 10, true), RivalCount: 0, RevealStartingSlice: true, ContentCatalog: splitMoonCatalog));
        SelectionInspectorSnapshot splitMoonSnap = presenter.Inspect(
            splitMoonCampaign, MapScale.StarSystem, splitMoonCampaign.HomeStarSystemSession.Map.MoonCoord, isFogEnabled: false);
        Assert.That(splitMoonSnap.Properties.Any(static p => p.Label == "Atmosphere" && p.Value.Contains("Airless", StringComparison.Ordinal)), Is.True);
        Assert.That(splitMoonSnap.Subtitle, Does.Contain("Arid Moon"));
    }
}
