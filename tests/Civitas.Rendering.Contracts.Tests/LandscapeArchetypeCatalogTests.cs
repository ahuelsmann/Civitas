using Civitas.Rendering.Contracts.Assets;
using Civitas.Rendering.Contracts.Catalog;
using Civitas.Rendering.Contracts.World;
using NUnit.Framework;

namespace Civitas.Rendering.Contracts.Tests;

[TestFixture]
internal sealed class LandscapeArchetypeCatalogTests
{
    [Test]
    public void CatalogSeedsOver100UniqueValidatedArchetypesCoveringAll51Biomes()
    {
        IReadOnlyList<LandscapeArchetypeDefinition> all = LandscapeArchetypeCatalog.All;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(all.Count, Is.GreaterThanOrEqualTo(130));
            Assert.That(all.Select(static a => a.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count(), Is.EqualTo(all.Count));
            Assert.That(all.All(static a => !string.IsNullOrWhiteSpace(a.DisplayNameDe)), Is.True);
            Assert.That(all.All(static a => !string.IsNullOrWhiteSpace(a.DisplayNameEn)), Is.True);
            Assert.That(all.All(static a => !string.IsNullOrWhiteSpace(a.ClimateZone)), Is.True);
            Assert.That(all.All(static a => a.SoilTintHex.StartsWith('#') && a.SoilTintHex.Length == 7), Is.True);
        }

        // Verify all 51 canonical BiomeKind entries are covered
        HashSet<BiomeKind> coveredBiomes = [.. all.Select(static a => a.BaseBiomeFallback)];
        Assert.That(coveredBiomes, Is.SupersetOf(Enum.GetValues<BiomeKind>()));

        // Verify curated archetypes from Andreas's 1,000-landscape vision exist
        string[] expectedHighlights =
        [
            "dolomiten_kalkturm",
            "enzian_hochwiese",
            "goldener_laerchen_hang",
            "mammutbaum_riesenhain",
            "silberbirken_wiese",
            "apfelblueten_talhain",
            "roter_klatschmohn_hang",
            "krokus_schneeschmelz_wiese",
            "baobab_savanne",
            "nebel_wolkenwald",
            "tuerkiser_kalksinter_fluss",
            "smaragdgruene_cenote",
            "schwarzer_vulkan_strand",
            "bernstein_spuelsaum_strand",
            "quarzader_felswand",
            "amethyst_fels_hoehle",
            "flussgold_sandbank",
            "honig_wildbienen_wiese",
            "zimt_rinden_hain",
            "exo_riesenpilz_dschungel",
            "exo_kristall_saeulen_wueste",
            "exo_purpur_savanne",
            "exo_indigo_ozean_archipel",
            "exo_gold_sporen_moor",
            "exo_biolumineszente_nacht_lagune",
            "europa_eiskrusten_spaltenfeld",
            "europa_kristall_kryogeysir",
            "titan_goldener_methan_see",
            "titan_wassereis_felsengebirge",
        ];

        foreach (string id in expectedHighlights)
        {
            Assert.That(LandscapeArchetypeCatalog.TryGet(id, out LandscapeArchetypeDefinition? def), Is.True, $"Missing expected archetype '{id}'.");
            Assert.That(def, Is.Not.Null);
            Assert.That(def!.PropRules, Is.Not.Empty, $"Archetype '{id}' must define validated 3D prop rules.");
        }
    }

    [Test]
    public void EveryPropRuleAssetIdPassesZeroProceduralPlaceholdersManifestValidation()
    {
        TileAssetDescriptor[][] manifests =
        [
            ShowcaseAssetManifest.CreateCanonical32x32Earth(),
            ShowcaseAssetManifest.CreateCanonical24x24Earth(),
            ShowcaseAssetManifest.CreateCanonical12x12(),
            ShowcaseAssetManifest.CreateCanonical5x5(),
        ];

        foreach (TileAssetDescriptor[] manifest in manifests)
        {
            IReadOnlyList<string> errors = LandscapeArchetypeCatalog.ValidateAgainstManifest(manifest);
            Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
        }
    }

    [Test]
    public void ForestAndJungleArchetypesFlagIsForestOrJungleForZeroForestAnimalsRule()
    {
        string[] forestIds =
        [
            "pineTaiga",
            "oakForest",
            "birchForest",
            "tropicalJungle",
            "mixedForest",
            "orchidRainforest",
            "fernJungle",
            "cedarHighland",
            "goldener_laerchen_hang",
            "mammutbaum_riesenhain",
            "silberbirken_wiese",
            "apfelblueten_talhain",
            "nebel_wolkenwald",
            "zimt_rinden_hain",
            "jade_bambus_schlucht",
        ];

        foreach (string id in forestIds)
        {
            Assert.That(LandscapeArchetypeCatalog.TryGet(id, out LandscapeArchetypeDefinition? def), Is.True);
            Assert.That(def!.IsForestOrJungle, Is.True, $"Forest/jungle archetype '{id}' must set IsForestOrJungle=true.");
        }
    }

    [Test]
    public void JsonRoundTripPreservesAllArchetypesAndPropRules()
    {
        LandscapeArchetypeCatalogDocument original = LandscapeArchetypeCatalog.CreateDocument();
        string json = LandscapeArchetypeCatalog.ToJson(original);
        LandscapeArchetypeCatalogDocument roundTripped = LandscapeArchetypeCatalog.FromJson(json);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(roundTripped.SchemaVersion, Is.EqualTo(LandscapeArchetypeCatalog.CurrentSchemaVersion));
            Assert.That(roundTripped.Count, Is.EqualTo(original.Count));
            Assert.That(roundTripped.Archetypes, Has.Count.EqualTo(original.Archetypes.Count));
            Assert.That(roundTripped.Archetypes[0].Id, Is.EqualTo(original.Archetypes[0].Id));
            Assert.That(roundTripped.Archetypes[^1].Id, Is.EqualTo(original.Archetypes[^1].Id));
        }
    }

    [Test]
    public void Showcase32x32EarthAssignsValidCustomCatalogArchetypes()
    {
        WorldMapBlueprint earth32 = WorldBlueprintGenerator.CreateShowcase32x32MiniatureWorlds();
        List<HexTileBlueprint> customTiles = [.. earth32.Tiles.Where(static t => !string.IsNullOrWhiteSpace(t.ArchetypeId))];

        Assert.That(customTiles.Count, Is.GreaterThanOrEqualTo(40));
        foreach (HexTileBlueprint tile in customTiles)
        {
            Assert.That(
                LandscapeArchetypeCatalog.TryGet(tile.ArchetypeId, out LandscapeArchetypeDefinition? def),
                Is.True,
                $"Tile {tile.Coord} references unknown ArchetypeId '{tile.ArchetypeId}'.");
            Assert.That(def, Is.Not.Null);
        }
    }
}
