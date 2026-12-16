using Civitas.Application.Catalogs;
using Civitas.Application.Localization;
using Civitas.Application.Services;
using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests.Catalogs;

[TestFixture]
internal sealed partial class JsonGameContentCatalogLoaderTests
{
    [Test]
    public void ShippedBaselineJsonCatalogsLoadCleanlyAndMatchBuiltInDefaults()
    {
        string repoRoot = LocateRepositoryRoot();
        string dataCatalogsDir = Path.Combine(repoRoot, "data", "catalogs");

        var loader = new JsonGameContentCatalogLoader(repoRoot);
        GameContentCatalog complete = loader.Load(dataCatalogsDir, CatalogLoadMode.Complete);
        GameContentCatalog merged = loader.LoadFromSubdirectory(repoRoot, Path.Combine("data", "catalogs"), CatalogLoadMode.MergeWithDefaults);
        GameContentCatalog builtIn = GameContentCatalog.CreateDefault();

        AssertCatalogsEquivalent(complete, builtIn);
        AssertCatalogsEquivalent(merged, builtIn);
    }

    [Test]
    public void AllDefaultDisplayNameKeysResolveInEnglishAndGermanLocalization()
    {
        var localization = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        GameContentCatalog catalog = GameContentCatalog.Default;

        string[] allKeys =
        [
            .. catalog.Biomes.Select(static b => b.DisplayNameKey),
            .. catalog.Units.Select(static u => u.DisplayNameKey),
            .. catalog.Sites.Select(static s => s.DisplayNameKey),
            .. catalog.Techs.Select(static t => t.DisplayNameKey),
            .. catalog.PlanetArchetypes.Select(static p => p.DisplayNameKey),
            .. catalog.CityBuildings.Select(static c => c.DisplayNameKey),
        ];

        using (Assert.EnterMultipleScope())
        {
            foreach (string key in allKeys)
            {
                Assert.That(localization.TryGet(key, out string enVal), Is.True, $"Missing en-US key '{key}'");
                Assert.That(enVal, Is.Not.Empty);
            }

            localization.SetLanguage(CivitasLanguage.German);
            foreach (string key in allKeys)
            {
                Assert.That(localization.TryGet(key, out string deVal), Is.True, $"Missing de-DE key '{key}'");
                Assert.That(deVal, Is.Not.Empty);
            }
        }
    }

    [Test]
    public async Task SaveAndLoadAsyncRoundTripsCompleteCatalog()
    {
        string tempDir = CreateTempCatalogDir();
        try
        {
            var loader = new JsonGameContentCatalogLoader(tempDir);
            GameContentCatalog original = GameContentCatalog.CreateDefault();

            loader.Save(original, tempDir);
            GameContentCatalog reloaded = await loader.LoadAsync(tempDir, CatalogLoadMode.Complete).ConfigureAwait(false);

            AssertCatalogsEquivalent(reloaded, original);

            // Non-default values on every unit, site, biome, tech, and planet field round-trip cleanly.
            var customUnits = new List<UnitDefinition>(original.Units);
            UnitDefinition u0 = customUnits[0];
            customUnits[0] = new UnitDefinition(
                u0.Id, u0.UnitType, "custom_civ", "custom_var", u0.DisplayNameKey,
                maxHealth: 175, movementPoints: 9, sightRange: 6, attackStrength: 13, defenseStrength: 11,
                u0.Domain, u0.Layer, ["custom_tag"], u0.SpaceUnitType, actionPoints: 4,
                recruitmentCost: new Civitas.Core.Economy.ResourceYield(food: 3, materials: 5, energy: 2, credits: 9, spaceMetals: 1, fusionFuel: 1, exotics: 1),
                archetypeId: "custom_arch", modelKey: "custom_model", emblemKey: "CUS");
            var customSites = new List<SiteDefinition>(original.Sites);
            SiteDefinition s3 = customSites[3];
            customSites[3] = new SiteDefinition(
                s3.Id, s3.SiteKind, s3.DisplayNameKey, buildCostMaterials: 9, maintenanceCredits: 3,
                yieldBonus: new Civitas.Core.Economy.ResourceYield(credits: 4, exotics: 1),
                unlockTechId: "tech_agriculture", ["site_tag"],
                buildCost: new Civitas.Core.Economy.ResourceYield(food: 2, materials: 9, energy: 1, credits: 14),
                workedTileRadius: 2, visionRadius: 6, defenseBonus: 12, borderTariffBonus: 5,
                isConcealed: true, isRestrictedAccess: true);
            var customTechs = new List<TechDefinition>(original.Techs);
            TechDefinition t0 = customTechs[0];
            customTechs[0] = new TechDefinition(t0.Id, t0.DisplayNameKey, t0.Era, 19, t0.PrerequisiteTechIds, [u0.Id], [s3.Id], ["tech_tag"]);
            var customCatalog = new GameContentCatalog(original.Biomes, customUnits, customSites, customTechs, original.PlanetArchetypes);

            loader.Save(customCatalog, tempDir);
            GameContentCatalog reloadedCustom = await loader.LoadAsync(tempDir, CatalogLoadMode.Complete).ConfigureAwait(false);
            AssertCatalogsEquivalent(reloadedCustom, customCatalog);
        }
        finally
        {
            DeleteDirectorySafe(tempDir);
        }
    }

    [Test]
    public void MergeWithDefaultsOverridesExistingAndAddsHorizontalExtensions()
    {
        string tempDir = CreateTempCatalogDir();
        try
        {
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.BiomesFileName),
                """
                [
                  {
                    "id": "biome.grassland",
                    "terrainType": "Grassland",
                    "displayNameKey": "enum.terrain.Grassland",
                    "movementCost": 2,
                    "baseFood": 3,
                    "baseMaterials": 1,
                    "passable": true,
                    "tags": ["land", "overridden"]
                  },
                  {
                    "id": "biome.xenoforest",
                    "terrainType": "Jungle",
                    "displayNameKey": "biome.xenoforest",
                    "movementCost": 2,
                    "baseFood": 1,
                    "baseMaterials": 2,
                    "baseEnergy": 1,
                    "passable": true
                  }
                ]
                """);

            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.UnitsFileName),
                """
                [
                  {
                    "id": "unit.germany.leopard_2",
                    "unitType": "Warrior",
                    "civilizationId": "germany",
                    "variantId": "leopard_2",
                    "displayNameKey": "unit.germany.leopard_2",
                    "maxHealth": 120,
                    "movementPoints": 5,
                    "actionPoints": 2,
                    "sightRange": 3,
                    "attackStrength": 18,
                    "defenseStrength": 16,
                    "domain": "Land",
                    "layer": "Planet",
                    "tags": ["armor", "germany"]
                  }
                ]
                """);

            var loader = new JsonGameContentCatalogLoader(tempDir);
            GameContentCatalog loaded = loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(loaded.Biomes, Has.Count.EqualTo(GameContentCatalog.Default.Biomes.Count + 1));
                Assert.That(loaded.TryGetBiome("biome.grassland", out BiomeDefinition? overriddenGrass), Is.True);
                Assert.That(overriddenGrass!.MovementCost, Is.EqualTo(2));
                Assert.That(overriddenGrass.BaseFood, Is.EqualTo(3));

                Assert.That(loaded.TryGetBiome("biome.xenoforest", out BiomeDefinition? xeno), Is.True);
                Assert.That(xeno!.BaseEnergy, Is.EqualTo(1));

                Assert.That(loaded.TryGetUnitVariant(UnitKind.Warrior, "germany", out UnitDefinition? leopard), Is.True);
                Assert.That(leopard!.AttackStrength, Is.EqualTo(18));
                Assert.That(loaded.TryGetUnitVariant(UnitKind.Warrior, "turkey", out UnitDefinition? altay), Is.True);
                Assert.That(altay!.Id, Is.EqualTo("unit.turkey.altay_mbt"));
            }

            // Partial override preserves omitted built-in fields (ActionPoints, RecruitmentCost, VisionRadius, BodyKind).
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.UnitsFileName),
                """
                [
                  {
                    "id": "unit.warrior",
                    "attackStrength": 14
                  }
                ]
                """);
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.SitesFileName),
                """
                [
                  {
                    "id": "site.outpost",
                    "buildCostMaterials": 7
                  }
                ]
                """);
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.PlanetsFileName),
                """
                [
                  {
                    "id": "planet.mars",
                    "hasOcean": false
                  }
                ]
                """);
            GameContentCatalog partial = loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(partial.TryGetUnit("unit.warrior", out UnitDefinition? partialWarrior), Is.True);
                Assert.That(partialWarrior!.AttackStrength, Is.EqualTo(14));
                Assert.That(partialWarrior.ActionPoints, Is.EqualTo(2));
                Assert.That(partialWarrior.RecruitmentCost.Materials, Is.EqualTo(6));

                Assert.That(partial.TryGetSite("site.outpost", out SiteDefinition? partialOutpost), Is.True);
                Assert.That(partialOutpost!.BuildCostMaterials, Is.EqualTo(7));
                Assert.That(partialOutpost.BuildCost.Materials, Is.EqualTo(7));
                Assert.That(partialOutpost.WorkedTileRadius, Is.EqualTo(1));
                Assert.That(partialOutpost.VisionRadius, Is.EqualTo(2));

                Assert.That(partial.TryGetPlanetArchetype("planet.mars", out PlanetArchetypeDefinition? partialMars), Is.True);
                Assert.That(partialMars!.BodyKind, Is.EqualTo(Civitas.Core.Universe.PlanetBodyKind.DesertWorld));
            }

            // Explicit null for a required field in MergeWithDefaults fails closed instead of inheriting existing default values.
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.UnitsFileName),
                """
                [
                  {
                    "id": "unit.warrior",
                    "maxHealth": null
                  }
                ]
                """);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults));

            // Mismatched buildCostMaterials vs buildCost.materials and negative buildCostMaterials fail closed with GameContentCatalogValidationException.
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.UnitsFileName),
                "[]");
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.SitesFileName),
                """
                [
                  {
                    "id": "site.outpost",
                    "buildCostMaterials": 9,
                    "buildCost": { "materials": 5 }
                  }
                ]
                """);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults));

            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.SitesFileName),
                """
                [
                  {
                    "id": "site.outpost",
                    "buildCostMaterials": -5
                  }
                ]
                """);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults));

            // Explicit null optional field (emblemKey: null) survives Save and MergeWithDefaults reload.
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.SitesFileName),
                "[]");
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.UnitsFileName),
                """
                [
                  {
                    "id": "unit.warrior",
                    "emblemKey": null
                  }
                ]
                """);
            GameContentCatalog clearedEmblem = loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults);
            loader.Save(clearedEmblem, tempDir);
            GameContentCatalog reloadedClearedEmblem = loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults);
            Assert.That(reloadedClearedEmblem.TryGetUnit("unit.warrior", out UnitDefinition? clearedWarrior), Is.True);
            Assert.That(clearedWarrior!.EmblemKey, Is.Null);

            // RecruitUnitCommand with catalogUnitId recruits the Altay MBT variant cleanly.
            var cmdDims = new HexMapDimensions(6, 4, wrapsEastWest: false);
            var cmdSession = new PlanetTurnSession(
                cmdDims,
                Enumerable.Repeat(TerrainKind.Grassland, cmdDims.TotalTiles).ToArray(),
                new BorderGrid(cmdDims),
                HexCoord.FromOffset(2, 2),
                SettlerUnit.DefaultMaxMovementPoints,
                resourceDeposits: null,
                initialStockpile: new Civitas.Core.Economy.ResourceStockpile(food: 40, materials: 40, energy: 20, credits: 50),
                progressionGraph: null,
                WorldSeed.Default,
                contentCatalog: reloadedClearedEmblem);
            var recruitAltay = new Civitas.Application.UndoRedo.RecruitUnitCommand(cmdSession, UnitKind.Warrior, HexCoord.FromOffset(2, 2), "unit.turkey.altay_mbt");
            Assert.That(recruitAltay.Execute(), Is.True);
            Assert.That(recruitAltay.RecruitedUnit?.CatalogUnitId, Is.EqualTo("unit.turkey.altay_mbt"));
        }
        finally
        {
            DeleteDirectorySafe(tempDir);
        }
    }

    [Test]
    public void MergeWithDefaultsReturnsDefaultsWhenDirectoryAbsentOrEmpty()
    {
        string tempDir = CreateTempCatalogDir();
        string nonExistent = Path.Combine(tempDir, "missing-subdir");
        try
        {
            var loader = new JsonGameContentCatalogLoader(tempDir);
            GameContentCatalog fromEmpty = loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults);
            GameContentCatalog fromMissing = loader.Load(nonExistent, CatalogLoadMode.MergeWithDefaults);

            AssertCatalogsEquivalent(fromEmpty, GameContentCatalog.Default);
            AssertCatalogsEquivalent(fromMissing, GameContentCatalog.Default);

            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(nonExistent, CatalogLoadMode.Complete));
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.Complete));
        }
        finally
        {
            DeleteDirectorySafe(tempDir);
        }
    }

    [Test]
    public void LoadFailsClosedOnMalformedJsonMissingFieldsDuplicatesInvalidRefsAndCycles()
    {
        string tempDir = CreateTempCatalogDir();
        try
        {
            File.WriteAllText(Path.Combine(tempDir, JsonGameContentCatalogLoader.BiomesFileName), "{ invalid json");
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.UnitsFileName),
                """
                [
                  { "id": "u1", "displayNameKey": "k1", "maxHealth": 100, "movementPoints": 2, "sightRange": 1, "attackStrength": 1, "defenseStrength": 1, "domain": "Land", "layer": "Planet" },
                  { "id": "u1", "displayNameKey": "k1", "maxHealth": 100, "movementPoints": 2, "sightRange": 1, "attackStrength": 1, "defenseStrength": 1, "domain": "Land", "layer": "Planet" },
                  { "id": "u2" }
                ]
                """);
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.SitesFileName),
                """
                [
                  { "id": "s1", "siteKind": "999", "displayNameKey": "k", "buildCostMaterials": -5, "maintenanceCredits": 0, "unlockTechId": "tech.missing" }
                ]
                """);
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.TechsFileName),
                """
                [
                  { "id": "t.a", "displayNameKey": "k.a", "era": "Ancient", "researchCost": 10, "prerequisiteTechIds": ["t.b"], "unlocksUnitIds": ["u.missing"], "unlocksSiteIds": ["s.missing"] },
                  { "id": "t.b", "displayNameKey": "k.b", "era": "Ancient", "researchCost": 10, "prerequisiteTechIds": ["t.a"] }
                ]
                """);
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.PlanetsFileName),
                """
                [
                  { "id": "p1", "planetType": "EarthLike", "displayNameKey": "k", "defaultWidth": 10, "defaultHeight": 10, "hasAtmosphere": true, "hasOcean": true, "allowedBiomeIds": ["biome.unknown"] }
                ]
                """);

            var loader = new JsonGameContentCatalogLoader(tempDir);
            GameContentCatalogValidationException ex = Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.Complete))!;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ex.Errors, Has.Some.Contains("Malformed JSON in 'biomes.json'"));
                Assert.That(ex.Errors, Has.Some.Contains("Duplicate Unit Id 'u1' in 'units.json'"));
                Assert.That(ex.Errors, Has.Some.Contains("missing required non-empty field 'displayNameKey'"));
                Assert.That(ex.Errors, Has.Some.Contains("invalid SpecializedSiteKind value '999'"));
                Assert.That(ex.Errors, Has.Some.Contains("missing required field 'yieldBonus'"));
                Assert.That(ex.Errors, Has.Some.Contains("Cyclic technology prerequisite"));
                Assert.That(ex.Errors, Has.Some.Contains("unknown ID 'u.missing'"));
                Assert.That(ex.Errors, Has.Some.Contains("unknown ID 's.missing'"));
                Assert.That(ex.Errors, Has.Some.Contains("unknown ID 'biome.unknown'"));
            }
        }
        finally
        {
            DeleteDirectorySafe(tempDir);
        }
    }

    [Test]
    public void LoadFailsClosedOnNegativeYieldComponentsInJson()
    {
        string tempDir = CreateTempCatalogDir();
        try
        {
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.UnitsFileName),
                """
                [
                  {
                    "id": "unit.bad_cost",
                    "displayNameKey": "k",
                    "maxHealth": 100,
                    "movementPoints": 2,
                    "sightRange": 1,
                    "attackStrength": 1,
                    "defenseStrength": 1,
                    "domain": "Land",
                    "layer": "Planet",
                    "recruitmentCost": { "food": -1, "credits": -2 }
                  }
                ]
                """);

            var loader = new JsonGameContentCatalogLoader(tempDir);
            GameContentCatalogValidationException ex = Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults))!;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ex.Errors, Has.Some.Contains("negative Food (-1)"));
                Assert.That(ex.Errors, Has.Some.Contains("negative Credits (-2)"));
            }
        }
        finally
        {
            DeleteDirectorySafe(tempDir);
        }
    }

    [Test]
    public void LoaderRejectsPathTraversalAndEscapesOutsideAllowedRoot()
    {
        string tempDir = CreateTempCatalogDir();
        string siblingDir = CreateTempCatalogDir();
        try
        {
            var unconstrained = new JsonGameContentCatalogLoader();
            var constrained = new JsonGameContentCatalogLoader(tempDir);

            using (Assert.EnterMultipleScope())
            {
                Assert.Throws<ArgumentException>(() => unconstrained.Load("../escape"));
                Assert.Throws<ArgumentException>(() => unconstrained.Load(Path.Combine(tempDir, "..", "escape")));
                Assert.Throws<ArgumentException>(() => unconstrained.LoadFromSubdirectory(tempDir, "../escape"));
                Assert.Throws<ArgumentException>(() => unconstrained.LoadFromSubdirectory(tempDir, siblingDir));
                Assert.Throws<ArgumentException>(() => constrained.Load(siblingDir));
                Assert.Throws<ArgumentException>(() => new JsonGameContentCatalogLoader("../bad-root"));
            }
        }
        finally
        {
            DeleteDirectorySafe(tempDir);
            DeleteDirectorySafe(siblingDir);
        }
    }

    [Test]
    public async Task AsyncCampaignGeneratorServiceInjectsContentCatalogWhenRequestedOrConfigured()
    {
        GameContentCatalog customCatalog = GameContentCatalog.CreateDefault();
        var service = new AsyncCampaignGeneratorService(customCatalog);

        MultiScaleCampaignSession sessionFromServiceDefault = await service.GenerateCampaignAsync(
            new CampaignGenerationRequest(
                new WorldSeed(99UL),
                PlanetDimensions: new HexMapDimensions(16, 12, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(11, 11, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(11, 11, wrapsEastWest: false),
                RivalCount: 0,
                RevealStartingSlice: false)).ConfigureAwait(false);

        Assert.That(sessionFromServiceDefault.ContentCatalog, Is.SameAs(customCatalog));
    }

    [Test]
    public void CampaignRestoreServicePreservesInjectedOrOverrideContentCatalog()
    {
        GameContentCatalog originalCatalog = BuildOverriddenCatalog();
        GameContentCatalog restoredCatalog = BuildOverriddenCatalog();

        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(1234UL),
                PlanetDimensions: new HexMapDimensions(16, 12, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(11, 11, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(11, 11, wrapsEastWest: false),
                RivalCount: 0,
                RevealStartingSlice: false,
                ContentCatalog: originalCatalog));

        CampaignSaveSnapshot snapshot = CampaignSaveSnapshot.FromCampaign(campaign);

        var restoreWithDefault = new CampaignRestoreService(restoredCatalog);
        MultiScaleCampaignSession restoredFromService = restoreWithDefault.RestoreSession(snapshot);
        Assert.That(restoredFromService.ContentCatalog, Is.SameAs(restoredCatalog));
        Assert.That(
            restoredFromService.HomePlanetSession.Progression.Graph.GetNode("tech_agriculture").CreditCost,
            Is.EqualTo(25));
        Assert.That(restoredFromService.HomePlanetSession.Units[0].VisionRadius, Is.EqualTo(5));

        GameContentCatalog overrideCatalog = BuildOverriddenCatalog();
        MultiScaleCampaignSession restoredFromOverride = restoreWithDefault.RestoreSession(
            snapshot,
            new CampaignGenerationRequest(new WorldSeed(1234UL), ContentCatalog: overrideCatalog));
        Assert.That(restoredFromOverride.ContentCatalog, Is.SameAs(overrideCatalog));
        Assert.That(
            restoredFromOverride.HomePlanetSession.Progression.Graph.GetNode("tech_agriculture").CreditCost,
            Is.EqualTo(25));
    }

    private static void AssertCatalogsEquivalent(GameContentCatalog actual, GameContentCatalog expected)
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(actual.Biomes.Select(static b => b.Id), Is.EqualTo(expected.Biomes.Select(static b => b.Id)));
            Assert.That(actual.Units.Select(static u => u.Id), Is.EqualTo(expected.Units.Select(static u => u.Id)));
            Assert.That(actual.Sites.Select(static s => s.Id), Is.EqualTo(expected.Sites.Select(static s => s.Id)));
            Assert.That(actual.Techs.Select(static t => t.Id), Is.EqualTo(expected.Techs.Select(static t => t.Id)));
            Assert.That(actual.PlanetArchetypes.Select(static p => p.Id), Is.EqualTo(expected.PlanetArchetypes.Select(static p => p.Id)));
            Assert.That(actual.CityBuildings.Select(static c => c.Id), Is.EqualTo(expected.CityBuildings.Select(static c => c.Id)));

            for (int i = 0; i < expected.Biomes.Count; i++)
            {
                Assert.That(actual.Biomes[i].TerrainType, Is.EqualTo(expected.Biomes[i].TerrainType));
                Assert.That(actual.Biomes[i].DisplayNameKey, Is.EqualTo(expected.Biomes[i].DisplayNameKey));
                Assert.That(actual.Biomes[i].MovementCost, Is.EqualTo(expected.Biomes[i].MovementCost));
                Assert.That(actual.Biomes[i].BaseYield, Is.EqualTo(expected.Biomes[i].BaseYield));
                Assert.That(actual.Biomes[i].Passable, Is.EqualTo(expected.Biomes[i].Passable));
                Assert.That(actual.Biomes[i].Tags, Is.EqualTo(expected.Biomes[i].Tags));
            }

            for (int i = 0; i < expected.Units.Count; i++)
            {
                Assert.That(actual.Units[i].UnitType, Is.EqualTo(expected.Units[i].UnitType));
                Assert.That(actual.Units[i].SpaceUnitType, Is.EqualTo(expected.Units[i].SpaceUnitType));
                Assert.That(actual.Units[i].CivilizationId, Is.EqualTo(expected.Units[i].CivilizationId));
                Assert.That(actual.Units[i].VariantId, Is.EqualTo(expected.Units[i].VariantId));
                Assert.That(actual.Units[i].DisplayNameKey, Is.EqualTo(expected.Units[i].DisplayNameKey));
                Assert.That(actual.Units[i].Domain, Is.EqualTo(expected.Units[i].Domain));
                Assert.That(actual.Units[i].Layer, Is.EqualTo(expected.Units[i].Layer));
                Assert.That(actual.Units[i].MaxHealth, Is.EqualTo(expected.Units[i].MaxHealth));
                Assert.That(actual.Units[i].MovementPoints, Is.EqualTo(expected.Units[i].MovementPoints));
                Assert.That(actual.Units[i].ActionPoints, Is.EqualTo(expected.Units[i].ActionPoints));
                Assert.That(actual.Units[i].SightRange, Is.EqualTo(expected.Units[i].SightRange));
                Assert.That(actual.Units[i].AttackStrength, Is.EqualTo(expected.Units[i].AttackStrength));
                Assert.That(actual.Units[i].DefenseStrength, Is.EqualTo(expected.Units[i].DefenseStrength));
                Assert.That(actual.Units[i].RecruitmentCost, Is.EqualTo(expected.Units[i].RecruitmentCost));
                Assert.That(actual.Units[i].ArchetypeId, Is.EqualTo(expected.Units[i].ArchetypeId));
                Assert.That(actual.Units[i].ModelKey, Is.EqualTo(expected.Units[i].ModelKey));
                Assert.That(actual.Units[i].EmblemKey, Is.EqualTo(expected.Units[i].EmblemKey));
                Assert.That(actual.Units[i].Tags, Is.EqualTo(expected.Units[i].Tags));
            }

            for (int i = 0; i < expected.Sites.Count; i++)
            {
                Assert.That(actual.Sites[i].SiteKind, Is.EqualTo(expected.Sites[i].SiteKind));
                Assert.That(actual.Sites[i].DisplayNameKey, Is.EqualTo(expected.Sites[i].DisplayNameKey));
                Assert.That(actual.Sites[i].BuildCostMaterials, Is.EqualTo(expected.Sites[i].BuildCostMaterials));
                Assert.That(actual.Sites[i].MaintenanceCredits, Is.EqualTo(expected.Sites[i].MaintenanceCredits));
                Assert.That(actual.Sites[i].YieldBonus, Is.EqualTo(expected.Sites[i].YieldBonus));
                Assert.That(actual.Sites[i].BuildCost, Is.EqualTo(expected.Sites[i].BuildCost));
                Assert.That(actual.Sites[i].WorkedTileRadius, Is.EqualTo(expected.Sites[i].WorkedTileRadius));
                Assert.That(actual.Sites[i].VisionRadius, Is.EqualTo(expected.Sites[i].VisionRadius));
                Assert.That(actual.Sites[i].DefenseBonus, Is.EqualTo(expected.Sites[i].DefenseBonus));
                Assert.That(actual.Sites[i].BorderTariffBonus, Is.EqualTo(expected.Sites[i].BorderTariffBonus));
                Assert.That(actual.Sites[i].IsConcealed, Is.EqualTo(expected.Sites[i].IsConcealed));
                Assert.That(actual.Sites[i].IsRestrictedAccess, Is.EqualTo(expected.Sites[i].IsRestrictedAccess));
                Assert.That(actual.Sites[i].UnlockTechId, Is.EqualTo(expected.Sites[i].UnlockTechId));
                Assert.That(actual.Sites[i].Tags, Is.EqualTo(expected.Sites[i].Tags));
            }

            for (int i = 0; i < expected.Techs.Count; i++)
            {
                Assert.That(actual.Techs[i].DisplayNameKey, Is.EqualTo(expected.Techs[i].DisplayNameKey));
                Assert.That(actual.Techs[i].Era, Is.EqualTo(expected.Techs[i].Era));
                Assert.That(actual.Techs[i].ResearchCost, Is.EqualTo(expected.Techs[i].ResearchCost));
                Assert.That(actual.Techs[i].PrerequisiteTechIds, Is.EqualTo(expected.Techs[i].PrerequisiteTechIds));
                Assert.That(actual.Techs[i].UnlocksUnitIds, Is.EqualTo(expected.Techs[i].UnlocksUnitIds));
                Assert.That(actual.Techs[i].UnlocksSiteIds, Is.EqualTo(expected.Techs[i].UnlocksSiteIds));
                Assert.That(actual.Techs[i].Tags, Is.EqualTo(expected.Techs[i].Tags));
            }

            for (int i = 0; i < expected.PlanetArchetypes.Count; i++)
            {
                Assert.That(actual.PlanetArchetypes[i].PlanetType, Is.EqualTo(expected.PlanetArchetypes[i].PlanetType));
                Assert.That(actual.PlanetArchetypes[i].BodyKind, Is.EqualTo(expected.PlanetArchetypes[i].BodyKind));
                Assert.That(actual.PlanetArchetypes[i].DisplayNameKey, Is.EqualTo(expected.PlanetArchetypes[i].DisplayNameKey));
                Assert.That(actual.PlanetArchetypes[i].DefaultWidth, Is.EqualTo(expected.PlanetArchetypes[i].DefaultWidth));
                Assert.That(actual.PlanetArchetypes[i].DefaultHeight, Is.EqualTo(expected.PlanetArchetypes[i].DefaultHeight));
                Assert.That(actual.PlanetArchetypes[i].HasAtmosphere, Is.EqualTo(expected.PlanetArchetypes[i].HasAtmosphere));
                Assert.That(actual.PlanetArchetypes[i].HasOcean, Is.EqualTo(expected.PlanetArchetypes[i].HasOcean));
                Assert.That(actual.PlanetArchetypes[i].AllowedBiomeIds, Is.EqualTo(expected.PlanetArchetypes[i].AllowedBiomeIds));
                Assert.That(actual.PlanetArchetypes[i].Tags, Is.EqualTo(expected.PlanetArchetypes[i].Tags));
            }

            for (int i = 0; i < expected.CityBuildings.Count; i++)
            {
                Assert.That(actual.CityBuildings[i].LandmarkKind, Is.EqualTo(expected.CityBuildings[i].LandmarkKind));
                Assert.That(actual.CityBuildings[i].DisplayNameKey, Is.EqualTo(expected.CityBuildings[i].DisplayNameKey));
                Assert.That(actual.CityBuildings[i].BuildCost, Is.EqualTo(expected.CityBuildings[i].BuildCost));
                Assert.That(actual.CityBuildings[i].BuildTurns, Is.EqualTo(expected.CityBuildings[i].BuildTurns));
                Assert.That(actual.CityBuildings[i].YieldBonus, Is.EqualTo(expected.CityBuildings[i].YieldBonus));
                Assert.That(actual.CityBuildings[i].PopulationBonus, Is.EqualTo(expected.CityBuildings[i].PopulationBonus));
                Assert.That(actual.CityBuildings[i].DefenseBonus, Is.EqualTo(expected.CityBuildings[i].DefenseBonus));
                Assert.That(actual.CityBuildings[i].UnlockTechId, Is.EqualTo(expected.CityBuildings[i].UnlockTechId));
                Assert.That(actual.CityBuildings[i].Tags, Is.EqualTo(expected.CityBuildings[i].Tags));
            }
        }
    }

    private static string CreateTempCatalogDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "CivitasCatalogTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void DeleteDirectorySafe(string dir)
    {
        if (Directory.Exists(dir))
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static string LocateRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Civitas.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException($"Could not locate Civitas.slnx from '{AppContext.BaseDirectory}'.");
    }
}
