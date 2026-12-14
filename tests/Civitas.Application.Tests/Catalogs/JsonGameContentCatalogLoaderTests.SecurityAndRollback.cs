using System.Diagnostics;
using Civitas.Application.Catalogs;
using Civitas.Application.Localization;
using Civitas.Application.Services;
using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.Progression;
using Civitas.Core.Space;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests.Catalogs;

internal sealed partial class JsonGameContentCatalogLoaderTests
{
    [Test]
    public void LoaderRejectsUnknownOrDuplicateJsonPropertiesAndWrongEntryTypes()
    {
        string tempDir = CreateTempCatalogDir();
        string fileAsDir = Path.Combine(tempDir, "file-not-dir.json");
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
                    "movementCost": 1,
                    "passable": true,
                    "unknownField": 123
                  }
                ]
                """);
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.TechsFileName),
                """
                [
                  {
                    "id": "tech_agriculture",
                    "displayNameKey": "tech.agriculture",
                    "era": "Ancient",
                    "researchCost": 8,
                    "researchCost": 99
                  }
                ]
                """);
            Directory.CreateDirectory(Path.Combine(tempDir, JsonGameContentCatalogLoader.UnitsFileName));
            File.WriteAllText(fileAsDir, "[]");

            var loader = new JsonGameContentCatalogLoader(tempDir);
            GameContentCatalogValidationException ex = Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults))!;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ex.Errors, Has.Some.Contains("Malformed JSON in 'biomes.json'"));
                Assert.That(ex.Errors, Has.Some.Contains("Malformed JSON in 'techs.json'"));
                Assert.That(ex.Errors, Has.Some.Contains("Expected a JSON file at 'units.json', but found a directory."));
                Assert.Throws<GameContentCatalogValidationException>(
                    () => loader.Load(fileAsDir, CatalogLoadMode.MergeWithDefaults));
            }
        }
        finally
        {
            DeleteDirectorySafe(tempDir);
        }
    }

    [Test]
    public void LocalizationOverridesExtendTranslationsWithoutAssemblyRebuild()
    {
        string tempDir = CreateTempCatalogDir();
        try
        {
            File.WriteAllText(
                Path.Combine(tempDir, "localization.en-US.json"),
                """
                {
                  "unit.germany.leopard_2": "Leopard 2A8"
                }
                """);
            File.WriteAllText(
                Path.Combine(tempDir, "localization.de-DE.json"),
                """
                {
                  "unit.germany.leopard_2": "Leopard 2A8 (DE)"
                }
                """);

            var loader = new JsonGameContentCatalogLoader(tempDir);
            IReadOnlyDictionary<CivitasLanguage, IReadOnlyDictionary<string, string>> overrides =
                loader.LoadLocalizationOverrides(tempDir);

            var localization = new EmbeddedJsonLocalizationService(CivitasLanguage.English, overrides);
            Assert.That(localization.Get("unit.germany.leopard_2"), Is.EqualTo("Leopard 2A8"));

            localization.SetLanguage(CivitasLanguage.German);
            Assert.That(localization.Get("unit.germany.leopard_2"), Is.EqualTo("Leopard 2A8 (DE)"));
            Assert.That(localization.Get("pause.resume"), Is.EqualTo("Fortsetzen"));
        }
        finally
        {
            DeleteDirectorySafe(tempDir);
        }
    }

    [Test]
    public void LoaderRejectsDirectoryJunctionOrSymlinkEscapeAndCommaFlagsEnums()
    {
        string tempRoot = CreateTempCatalogDir();
        string outsideDir = CreateTempCatalogDir();
        string junctionPath = Path.Combine(tempRoot, "linked-catalogs");

        try
        {
            File.WriteAllText(
                Path.Combine(outsideDir, JsonGameContentCatalogLoader.UnitsFileName),
                """
                [
                  {
                    "id": "unit.comma",
                    "displayNameKey": "k",
                    "maxHealth": 100,
                    "movementPoints": 2,
                    "sightRange": 1,
                    "attackStrength": 1,
                    "defenseStrength": 1,
                    "domain": "Land, Land",
                    "layer": "Planet"
                  }
                ]
                """);

            var loader = new JsonGameContentCatalogLoader(tempRoot);
            var outsideLoader = new JsonGameContentCatalogLoader(outsideDir);
            GameContentCatalogValidationException commaEx = Assert.Throws<GameContentCatalogValidationException>(
                () => outsideLoader.Load(outsideDir, CatalogLoadMode.MergeWithDefaults))!;
            Assert.That(commaEx.Errors, Has.Some.Contains("invalid UnitDomain value 'Land, Land'"));

            string subDir = Path.Combine(tempRoot, "CatalogSub");
            Directory.CreateDirectory(subDir);
            var caseStrictLoader = new JsonGameContentCatalogLoader(subDir);
            string wrongCaseDir = Path.Combine(tempRoot, "catalogsub");
            Assert.Throws<ArgumentException>(() => caseStrictLoader.Load(wrongCaseDir, CatalogLoadMode.MergeWithDefaults));

            Assert.That(TryCreateDirectoryJunction(junctionPath, outsideDir), Is.True, "Junction/symlink creation is required to verify reparse-point containment.");
            Assert.Throws<ArgumentException>(() => loader.Load(junctionPath, CatalogLoadMode.MergeWithDefaults));
            Assert.Throws<ArgumentException>(() => loader.LoadFromSubdirectory(tempRoot, "linked-catalogs", CatalogLoadMode.MergeWithDefaults));

            Directory.CreateDirectory(Path.Combine(outsideDir, "nested"));
            var junctionRootLoader = new JsonGameContentCatalogLoader(junctionPath);
            Assert.Throws<ArgumentException>(() => junctionRootLoader.LoadFromSubdirectory(junctionPath, "nested", CatalogLoadMode.MergeWithDefaults));
        }
        finally
        {
            DeleteDirectorySafe(junctionPath);
            DeleteDirectorySafe(tempRoot);
            DeleteDirectorySafe(outsideDir);
        }
    }

    [Test]
    public void SaveRollsBackAllFiveFilesWhenAnOverwriteOrFreshCommitFails()
    {
        string tempDir = CreateTempCatalogDir();
        string freshBlockedDir = CreateTempCatalogDir();
        try
        {
            var loader = new JsonGameContentCatalogLoader();
            GameContentCatalog baseline = GameContentCatalog.Default;
            GameContentCatalog overridden = BuildOverriddenCatalog();
            loader.Save(baseline, tempDir);

            // Deterministic cross-platform (Windows & Linux) commit failure on techs.json after biomes/units/sites committed.
            bool destExistedBeforeReplace = false;
            Assert.Throws<IOException>(() => loader.Save(
                overridden,
                tempDir,
                destPath =>
                {
                    if (string.Equals(Path.GetFileName(destPath), JsonGameContentCatalogLoader.TechsFileName, StringComparison.Ordinal))
                    {
                        destExistedBeforeReplace = File.Exists(destPath);
                        throw new IOException("Simulated commit failure on techs.json.");
                    }
                }));
            Assert.That(destExistedBeforeReplace, Is.True);

            GameContentCatalog reloaded = loader.Load(tempDir, CatalogLoadMode.Complete);
            AssertCatalogsEquivalent(reloaded, baseline);
            Assert.That(Directory.GetFiles(tempDir, "*.tmp"), Is.Empty);
            Assert.That(Directory.GetFiles(tempDir, "*.bak"), Is.Empty);

            // Rollback cleans up backup copies and preserves ReadOnly attributes when files are replaced and rolled back.
            string roBiomesPath = Path.Combine(tempDir, JsonGameContentCatalogLoader.BiomesFileName);
            string roTechsPath = Path.Combine(tempDir, JsonGameContentCatalogLoader.TechsFileName);
            if (!OperatingSystem.IsWindows())
            {
                File.SetAttributes(roBiomesPath, File.GetAttributes(roBiomesPath) | FileAttributes.ReadOnly);
            }

            File.SetAttributes(roTechsPath, File.GetAttributes(roTechsPath) | FileAttributes.ReadOnly);
            try
            {
                Assert.Catch<Exception>(() => loader.Save(
                    overridden,
                    tempDir,
                    destPath =>
                    {
                        if (string.Equals(Path.GetFileName(destPath), JsonGameContentCatalogLoader.TechsFileName, StringComparison.Ordinal))
                        {
                            throw new IOException("Simulated commit failure with ReadOnly source.");
                        }
                    }));
                Assert.That(Directory.GetFiles(tempDir, "*.bak"), Is.Empty);
                if (!OperatingSystem.IsWindows())
                {
                    Assert.That((File.GetAttributes(roBiomesPath) & FileAttributes.ReadOnly) != 0, Is.True);
                }
            }
            finally
            {
                foreach (string p in new[] { roBiomesPath, roTechsPath })
                {
                    if (File.Exists(p))
                    {
                        File.SetAttributes(p, File.GetAttributes(p) & ~FileAttributes.ReadOnly);
                    }
                }
            }

            // Trailing-separator allowed root does not walk ancestors above the allowed root.
            string outerJunctionContainer = CreateTempCatalogDir();
            string outerLink = Path.Combine(outerJunctionContainer, "linked_root");
            try
            {
                string realTarget = Path.Combine(outerJunctionContainer, "real_root");
                string nestedAllowed = Path.Combine(outerLink, "app_root");
                Directory.CreateDirectory(Path.Combine(realTarget, "app_root", "catalogs"));
                if (TryCreateDirectoryJunction(outerLink, realTarget))
                {
                    loader.Save(baseline, Path.Combine(realTarget, "app_root", "catalogs"));
                    var trailingSlashLoader = new JsonGameContentCatalogLoader(nestedAllowed + Path.DirectorySeparatorChar);
                    GameContentCatalog loadedFromTrailingRoot = trailingSlashLoader.Load(
                        Path.Combine(nestedAllowed, "catalogs"),
                        CatalogLoadMode.Complete);
                    AssertCatalogsEquivalent(loadedFromTrailingRoot, baseline);

                    // Unrooted loader walks all ancestors and rejects intermediate junctions.
                    var unrootedLoader = new JsonGameContentCatalogLoader();
                    Assert.Throws<ArgumentException>(() => unrootedLoader.Load(
                        Path.Combine(nestedAllowed, "catalogs"),
                        CatalogLoadMode.Complete));
                }
            }
            finally
            {
                DeleteDirectorySafe(outerLink);
                DeleteDirectorySafe(outerJunctionContainer);
            }

            Assert.Throws<IOException>(() => loader.Save(
                overridden,
                freshBlockedDir,
                destPath =>
                {
                    if (string.Equals(Path.GetFileName(destPath), JsonGameContentCatalogLoader.TechsFileName, StringComparison.Ordinal))
                    {
                        throw new IOException("Simulated fresh commit failure on techs.json.");
                    }
                }));

            Assert.That(File.Exists(Path.Combine(freshBlockedDir, JsonGameContentCatalogLoader.BiomesFileName)), Is.False);
            Assert.That(File.Exists(Path.Combine(freshBlockedDir, JsonGameContentCatalogLoader.UnitsFileName)), Is.False);
            Assert.That(File.Exists(Path.Combine(freshBlockedDir, JsonGameContentCatalogLoader.SitesFileName)), Is.False);
            Assert.That(Directory.GetFiles(freshBlockedDir, "*.tmp"), Is.Empty);
        }
        finally
        {
            DeleteDirectorySafe(tempDir);
            DeleteDirectorySafe(freshBlockedDir);
        }
    }

    [Test]
    public async Task ExplicitNullArrayAndOptionalScalarFieldsFailClosedAndConcurrentSaveLoadStayIsolated()
    {
        string tempDir = CreateTempCatalogDir();
        try
        {
            var loader = new JsonGameContentCatalogLoader(tempDir);

            await File.WriteAllTextAsync(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.TechsFileName),
                """
                [
                  {
                    "id": "tech_agriculture",
                    "prerequisiteTechIds": null
                  }
                ]
                """).ConfigureAwait(false);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults));
            File.Delete(Path.Combine(tempDir, JsonGameContentCatalogLoader.TechsFileName));

            await File.WriteAllTextAsync(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.BiomesFileName),
                """
                [
                  {
                    "id": "biome.grassland",
                    "baseFood": null
                  }
                ]
                """).ConfigureAwait(false);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults));
            File.Delete(Path.Combine(tempDir, JsonGameContentCatalogLoader.BiomesFileName));

            await File.WriteAllTextAsync(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.SitesFileName),
                """
                [
                  {
                    "id": "site.outpost",
                    "isConcealed": null,
                    "tags": null
                  }
                ]
                """).ConfigureAwait(false);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults));
            await File.WriteAllTextAsync(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.SitesFileName),
                """
                [
                  {
                    "id": "site.outpost",
                    "buildCost": null
                  }
                ]
                """).ConfigureAwait(false);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults));
            File.Delete(Path.Combine(tempDir, JsonGameContentCatalogLoader.SitesFileName));

            await File.WriteAllTextAsync(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.UnitsFileName),
                """
                [
                  {
                    "id": "unit.warrior",
                    "recruitmentCost": null
                  }
                ]
                """).ConfigureAwait(false);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults));
            await File.WriteAllTextAsync(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.UnitsFileName),
                """
                [
                  {
                    "id": "unit.warrior",
                    "unitType": null
                  }
                ]
                """).ConfigureAwait(false);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults));
            await File.WriteAllTextAsync(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.UnitsFileName),
                """
                [
                  {
                    "id": "unit.space_probe",
                    "spaceUnitType": null
                  }
                ]
                """).ConfigureAwait(false);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults));
            File.Delete(Path.Combine(tempDir, JsonGameContentCatalogLoader.UnitsFileName));

            await File.WriteAllTextAsync(
                Path.Combine(tempDir, "localization.en-US.json"),
                """
                {
                  "enum.unit.Warrior": null
                }
                """).ConfigureAwait(false);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.LoadLocalizationOverrides(tempDir));
            await File.WriteAllTextAsync(
                Path.Combine(tempDir, "localization.en-US.json"),
                """
                {
                  "enum.unit.Warrior": "   "
                }
                """).ConfigureAwait(false);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.LoadLocalizationOverrides(tempDir));
            await File.WriteAllTextAsync(
                Path.Combine(tempDir, "localization.en-US.json"),
                """
                {
                  " ": "Blank Key"
                }
                """).ConfigureAwait(false);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.LoadLocalizationOverrides(tempDir));
            File.Delete(Path.Combine(tempDir, "localization.en-US.json"));

            await File.WriteAllTextAsync(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.PlanetsFileName),
                """
                [
                  {
                    "id": "planet.mars",
                    "bodyKind": null
                  }
                ]
                """).ConfigureAwait(false);
            Assert.Throws<GameContentCatalogValidationException>(
                () => loader.Load(tempDir, CatalogLoadMode.MergeWithDefaults));
            File.Delete(Path.Combine(tempDir, JsonGameContentCatalogLoader.PlanetsFileName));

            GameContentCatalog baseline = GameContentCatalog.Default;
            GameContentCatalog overridden = BuildOverriddenCatalog();
            string parentRoot = Path.GetDirectoryName(tempDir)!;
            string subdirName = Path.GetFileName(tempDir);
            var rootedLoader = new JsonGameContentCatalogLoader(parentRoot);
            rootedLoader.Save(baseline, tempDir);

            Task[] workers = new Task[6];
            for (int i = 0; i < workers.Length; i++)
            {
                bool isWriter = i % 2 == 0;
                int readerKind = i;
                GameContentCatalog target = i % 4 == 0 ? overridden : baseline;
                if (!isWriter && readerKind == 1)
                {
                    workers[i] = Task.Run(async () =>
                    {
                        for (int iter = 0; iter < 5; iter++)
                        {
                            GameContentCatalog snapshot = await rootedLoader.LoadAsync(tempDir, CatalogLoadMode.Complete).ConfigureAwait(false);
                            AssertCorrelatedSnapshot(snapshot);
                        }
                    });
                }
                else
                {
                    workers[i] = Task.Run(() =>
                    {
                        for (int iter = 0; iter < 5; iter++)
                        {
                            if (isWriter)
                            {
                                rootedLoader.Save(target, tempDir);
                            }
                            else
                            {
                                string readTargetDir = OperatingSystem.IsWindows() && (readerKind + iter) % 2 == 1
                                    ? @"\\?\" + tempDir
                                    : tempDir;
                                GameContentCatalog snapshot = (readerKind + iter) % 2 == 0
                                    ? (iter == 0
                                        ? rootedLoader.LoadFromSubdirectory(parentRoot, subdirName, CatalogLoadMode.Complete)
                                        : rootedLoader.Load(tempDir, CatalogLoadMode.Complete))
                                    : loader.Load(readTargetDir, CatalogLoadMode.Complete);
                                AssertCorrelatedSnapshot(snapshot);
                            }
                        }
                    });
                }
            }

            await Task.WhenAll(workers).ConfigureAwait(false);

            static void AssertCorrelatedSnapshot(GameContentCatalog snapshot)
            {
                Assert.That(snapshot.TryGetBiome("biome.grassland", out BiomeDefinition? grass), Is.True);
                Assert.That(snapshot.TryGetUnit("unit.settler", out UnitDefinition? settler), Is.True);
                Assert.That(snapshot.TryGetSite("site.outpost", out SiteDefinition? outpost), Is.True);
                Assert.That(snapshot.TryGetTech("tech_agriculture", out TechDefinition? agri), Is.True);

                bool isBaseline = grass!.MovementCost == 1;
                if (isBaseline)
                {
                    Assert.That(settler!.SightRange, Is.EqualTo(2));
                    Assert.That(outpost!.BuildCostMaterials, Is.EqualTo(4));
                    Assert.That(agri!.ResearchCost, Is.EqualTo(8));
                }
                else
                {
                    Assert.That(grass.MovementCost, Is.EqualTo(2));
                    Assert.That(settler!.SightRange, Is.EqualTo(5));
                    Assert.That(outpost!.BuildCostMaterials, Is.EqualTo(9));
                    Assert.That(agri!.ResearchCost, Is.EqualTo(25));
                }
            }
        }
        finally
        {
            DeleteDirectorySafe(tempDir);
        }
    }

    private static bool TryCreateDirectoryJunction(string linkPath, string targetPath)
    {
        if (OperatingSystem.IsWindows())
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c mklink /J \"{linkPath}\" \"{targetPath}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            });
            process?.WaitForExit(5000);
            return process?.ExitCode == 0 && Directory.Exists(linkPath);
        }

        Directory.CreateSymbolicLink(linkPath, targetPath);
        return Directory.Exists(linkPath);
    }

    private static GameContentCatalog BuildOverriddenCatalog()
    {
        var biomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int grassIdx = biomes.FindIndex(static b => b.Id == "biome.grassland");
        BiomeDefinition origGrass = biomes[grassIdx];
        biomes[grassIdx] = new BiomeDefinition(
            origGrass.Id, origGrass.TerrainType, origGrass.DisplayNameKey, 2,
            origGrass.BaseFood + 1, origGrass.BaseMaterials, origGrass.BaseEnergy, origGrass.BaseCredits,
            origGrass.Passable, origGrass.Tags);

        var sites = new List<SiteDefinition>(GameContentCatalog.Default.Sites);
        int outpostIdx = sites.FindIndex(static s => s.Id == "site.outpost");
        SiteDefinition origOutpost = sites[outpostIdx];
        sites[outpostIdx] = new SiteDefinition(
            origOutpost.Id, origOutpost.SiteKind, origOutpost.DisplayNameKey, 9,
            origOutpost.MaintenanceCredits, origOutpost.YieldBonus, origOutpost.UnlockTechId,
            origOutpost.Tags, new Civitas.Core.Economy.ResourceYield(food: 2, materials: 9, credits: 6),
            origOutpost.WorkedTileRadius, origOutpost.VisionRadius, origOutpost.DefenseBonus,
            origOutpost.BorderTariffBonus, origOutpost.IsConcealed, origOutpost.IsRestrictedAccess);

        var units = new List<UnitDefinition>(GameContentCatalog.Default.Units);
        int settlerIdx = units.FindIndex(static u => u.Id == "unit.settler");
        UnitDefinition origSettler = units[settlerIdx];
        units[settlerIdx] = new UnitDefinition(
            origSettler.Id,
            origSettler.UnitType,
            origSettler.CivilizationId,
            origSettler.VariantId,
            origSettler.DisplayNameKey,
            origSettler.MaxHealth,
            origSettler.MovementPoints,
            sightRange: 5,
            origSettler.AttackStrength,
            origSettler.DefenseStrength,
            origSettler.Domain,
            origSettler.Layer,
            origSettler.Tags,
            origSettler.SpaceUnitType,
            origSettler.ActionPoints,
            origSettler.RecruitmentCost,
            origSettler.ArchetypeId,
            origSettler.ModelKey,
            origSettler.EmblemKey);

        var techs = new List<TechDefinition>(GameContentCatalog.Default.Techs);
        int agriIdx = techs.FindIndex(static t => t.Id == "tech_agriculture");
        TechDefinition orig = techs[agriIdx];
        techs[agriIdx] = new TechDefinition(orig.Id, orig.DisplayNameKey, orig.Era, 25, orig.PrerequisiteTechIds, orig.UnlocksUnitIds, orig.UnlocksSiteIds, orig.Tags);
        return new GameContentCatalog(
            biomes,
            units,
            sites,
            techs,
            GameContentCatalog.Default.PlanetArchetypes);
    }

    [Test]
    public void CanonicalLockDirectoryUnifiesMappedAndSubstDriveAliasesWithUncAndLocalTargets()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(JsonGameContentCatalogLoader.TryParseDosDeviceSubstTarget("\\??\\C:\\Work\\Civitas\0\0", out string? localSubst), Is.True);
            Assert.That(localSubst, Is.EqualTo(@"C:\Work\Civitas"));
            Assert.That(JsonGameContentCatalogLoader.TryParseDosDeviceSubstTarget("\\??\\UNC\\fileserver\\share\0\0", out string? uncSubst), Is.True);
            Assert.That(uncSubst, Is.EqualTo(@"\\fileserver\share"));
            Assert.That(JsonGameContentCatalogLoader.TryParseDosDeviceSubstTarget("\\Device\\HarddiskVolume3\0\0", out _), Is.False);
        }

        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        string? Resolver(string drive) => drive.ToUpperInvariant() switch
        {
            "Z:" => @"\\fileserver\share\root",
            "Y:" => @"C:\LocalTarget",
            _ => null,
        };

        string mappedUnc = JsonGameContentCatalogLoader.ResolveCanonicalLockDirectory(@"z:\catalogs\mods", Resolver);
        string directUnc = JsonGameContentCatalogLoader.ResolveCanonicalLockDirectory(@"\\fileserver\share\root\catalogs\mods", Resolver);
        string extendedUnc = JsonGameContentCatalogLoader.ResolveCanonicalLockDirectory(@"\\?\UNC\fileserver\share\root\catalogs\mods\", Resolver);
        string substPath = JsonGameContentCatalogLoader.ResolveCanonicalLockDirectory(@"y:\catalogs", Resolver);
        string directPath = JsonGameContentCatalogLoader.ResolveCanonicalLockDirectory(@"c:\LocalTarget\catalogs\", Resolver);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mappedUnc, Is.EqualTo(directUnc).IgnoreCase);
            Assert.That(extendedUnc, Is.EqualTo(directUnc).IgnoreCase);
            Assert.That(substPath, Is.EqualTo(directPath).IgnoreCase);
        }
    }

    [Test]
    public void CompleteTechLoadPreservesBaselinePrerequisitesWhenOmittedAndClearsWhenExplicitEmpty()
    {
        string tempDir = CreateTempCatalogDir();
        try
        {
            var loader = new JsonGameContentCatalogLoader();
            loader.Save(GameContentCatalog.Default, tempDir);

            // Omitting prerequisiteTechIds in Complete mode preserves baseline tech_agriculture -> tech_writing.
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.TechsFileName),
                """
                [
                  { "id": "tech_agriculture", "displayNameKey": "tech.agriculture", "era": "Ancient", "researchCost": 8 },
                  { "id": "tech_writing", "displayNameKey": "tech.writing", "era": "Ancient", "researchCost": 12 }
                ]
                """);
            GameContentCatalog omittedCatalog = loader.Load(tempDir, CatalogLoadMode.Complete);
            string savedRoundTripDir = Path.Combine(tempDir, "saved-roundtrip");
            loader.Save(omittedCatalog, savedRoundTripDir);
            GameContentCatalog reloadedOmittedCatalog = loader.Load(savedRoundTripDir, CatalogLoadMode.Complete);
            MultiScaleCampaignSession omittedCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
                new CampaignGenerationRequest(WorldSeed.Default, PlanetDimensions: new HexMapDimensions(16, 10, true), RivalCount: 0, ContentCatalog: reloadedOmittedCatalog));
            Assert.That(
                omittedCampaign.HomePlanetSession.Progression.EvaluateNode(DefaultProgressionCatalog.WritingNodeId),
                Is.EqualTo(ProgressionNodeStatus.LockedMissingPrerequisites));

            // Explicit [] in Complete mode clears baseline prerequisites so Writing is immediately available.
            File.WriteAllText(
                Path.Combine(tempDir, JsonGameContentCatalogLoader.TechsFileName),
                """
                [
                  { "id": "tech_agriculture", "displayNameKey": "tech.agriculture", "era": "Ancient", "researchCost": 8, "prerequisiteTechIds": [] },
                  { "id": "tech_writing", "displayNameKey": "tech.writing", "era": "Ancient", "researchCost": 12, "prerequisiteTechIds": [] }
                ]
                """);
            GameContentCatalog clearedCatalog = loader.Load(tempDir, CatalogLoadMode.Complete);
            MultiScaleCampaignSession clearedCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
                new CampaignGenerationRequest(WorldSeed.Default, PlanetDimensions: new HexMapDimensions(16, 10, true), RivalCount: 0, ContentCatalog: clearedCatalog));
            Assert.That(
                clearedCampaign.HomePlanetSession.Progression.EvaluateNode(DefaultProgressionCatalog.WritingNodeId),
                Is.EqualTo(ProgressionNodeStatus.Available));

            // Non-empty prerequisiteTechIds on TechDefinition is never dropped on Save even if hasExplicitPrerequisiteTechIds=false was passed.
            var guardedTech = new TechDefinition(
                "tech_custom_child", "tech.custom_child", ProgressionEra.Space, 20,
                ["tech_agriculture"], hasExplicitPrerequisiteTechIds: false);
            Assert.That(guardedTech.HasExplicitPrerequisiteTechIds, Is.True);
            var customTechCatalog = new GameContentCatalog(
                GameContentCatalog.Default.Biomes,
                GameContentCatalog.Default.Units,
                GameContentCatalog.Default.Sites,
                [.. GameContentCatalog.Default.Techs, guardedTech],
                GameContentCatalog.Default.PlanetArchetypes);
            string guardedDir = Path.Combine(tempDir, "guarded-tech");
            loader.Save(customTechCatalog, guardedDir);
            GameContentCatalog reloadedGuarded = loader.Load(guardedDir, CatalogLoadMode.Complete);
            Assert.That(reloadedGuarded.TryGetTech("tech_custom_child", out TechDefinition? reloadedChild), Is.True);
            Assert.That(reloadedChild!.PrerequisiteTechIds, Is.EqualTo(guardedTech.PrerequisiteTechIds));
        }
        finally
        {
            DeleteDirectorySafe(tempDir);
        }
    }
}
