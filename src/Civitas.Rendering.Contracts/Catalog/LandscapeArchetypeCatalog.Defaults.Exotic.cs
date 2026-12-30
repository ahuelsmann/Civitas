using Civitas.Rendering.Contracts.World;

namespace Civitas.Rendering.Contracts.Catalog;

public static partial class LandscapeArchetypeCatalog
{
    /// <summary>
    /// 26 dedicated exotic Exoplanet (16), Europa (5), and Titan (5) landscape archetypes
    /// inspired by Andreas's 1,000-landscape vision (#981-#1000) &amp; Civitas #125/#129.
    /// Composed exclusively from verified Blender 5.3.1 assets in <see cref="Assets.ShowcaseAssetManifest"/>.
    /// </summary>
    private static LandscapeArchetypeDefinition[] BuildExoticWorldArchetypes() =>
    [
        // --- Exotic Exoplanet Archetypes (16) ---
        Def("exo_riesenpilz_dschungel", "Riesenpilz-Dschungel", "Giant Mushroom Jungle", "Exoplanet", BiomeKind.OrchidRainforest, ElevationTier.L1Lowland, "#285862", true,
            [Rule("exo-giant-mushroom", 2, 3, 0.82f, 1.24f, 2.25f, 0.10f, 2.4f), Rule("flora-giant-fern", 3, 5, 0.80f, 1.18f, 0.95f, 0.06f, 2.5f)],
            ResourceKind.Spices, ResourceKind.Truffles),
        Def("exo_kristall_saeulen_wueste", "Kristall-Säulen-Wüste", "Crystal Spire Desert", "Exoplanet", BiomeKind.DesertDunes, ElevationTier.L2Highland, "#7A588C", false,
            [Rule("exo-crystal-spire", 3, 5, 0.88f, 1.36f, 2.45f, 0.12f, 2.3f), Rule("res-diamond-crystal", 2, 4, 0.82f, 1.20f, 0.82f, 0.08f, 2.3f)],
            ResourceKind.Diamonds, ResourceKind.Silver),
        Def("exo_purpur_savanne", "Purpur-Savanne", "Crimson-Purple Savanna", "Exoplanet", BiomeKind.AcaciaSavanna, ElevationTier.L1Lowland, "#8A4C7A", false,
            [Rule("biome-acacia-savanna", 2, 4, 0.86f, 1.20f, 1.65f, 0.10f, 2.4f), Rule("flora-exotic-orchids", 4, 7, 0.82f, 1.18f, 0.56f, 0.04f, 2.5f), Rule("exo-crystal-spire", 1, 2, 0.78f, 1.08f, 1.75f, 0.10f, 2.2f)],
            ResourceKind.Spices, ResourceKind.Silk),
        Def("exo_indigo_ozean_archipel", "Indigo-Ozean-Archipel", "Indigo Ocean Archipelago", "Exoplanet", BiomeKind.CoralReefAtoll, ElevationTier.L1Lowland, "#38568C", false,
            [Rule("biome-coral-reef", 3, 5, 0.86f, 1.22f, 0.58f, 0.06f, 2.2f, true), Rule("exo-crystal-spire", 1, 3, 0.80f, 1.16f, 1.85f, 0.12f, 2.1f), Rule("biome-coast-rocks-01", 2, 3, 0.74f, 1.08f, 0.76f, 0.12f, 2.3f)],
            ResourceKind.Pearls, ResourceKind.Diamonds),
        Def("exo_gold_sporen_moor", "Gold-Sporen-Moor", "Golden Spore Moor", "Exoplanet", BiomeKind.MistyMoor, ElevationTier.L1Lowland, "#94843E", false,
            [Rule("exo-giant-mushroom", 2, 4, 0.82f, 1.22f, 2.05f, 0.10f, 2.4f), Rule("biome-heather-tuft", 4, 7, 0.82f, 1.18f, 0.48f, 0.04f, 2.5f), Rule("biome-cattail-reed", 3, 5, 0.78f, 1.12f, 0.72f, 0.05f, 2.3f)],
            ResourceKind.Honey, ResourceKind.Amber),
        Def("exo_smaragd_saeure_see", "Smaragd-Säure-See", "Emerald Acid Lake", "Exoplanet", BiomeKind.GeyserBasin, ElevationTier.L1Lowland, "#2E8A68", false,
            [Rule("biome-geyser-vent", 2, 4, 0.86f, 1.24f, 1.35f, 0.10f, 2.2f), Rule("exo-crystal-spire", 2, 3, 0.80f, 1.16f, 1.80f, 0.12f, 2.2f), Rule("biome-basalt-columns", 2, 3, 0.80f, 1.14f, 1.45f, 0.14f, 2.3f)],
            ResourceKind.Jade, ResourceKind.Diamonds),
        Def("exo_obsidian_spiegel_ebene", "Obsidian-Spiegel-Ebene", "Obsidian Mirror Plain", "Exoplanet", BiomeKind.SaltFlats, ElevationTier.L1Lowland, "#343648", false,
            [Rule("res-obsidian-spires", 3, 5, 0.88f, 1.28f, 1.55f, 0.12f, 2.2f), Rule("exo-crystal-spire", 2, 3, 0.84f, 1.22f, 2.05f, 0.12f, 2.2f)],
            ResourceKind.Obsidian, ResourceKind.Diamonds),
        Def("exo_biolumineszente_nacht_lagune", "Biolumineszente Nacht-Lagune", "Bioluminescent Night Lagoon", "Exoplanet", BiomeKind.CrystalPond, ElevationTier.L1Lowland, "#245C7A", false,
            [Rule("exo-giant-mushroom", 2, 4, 0.80f, 1.18f, 1.95f, 0.10f, 2.3f), Rule("biome-coral-reef", 2, 4, 0.84f, 1.18f, 0.54f, 0.06f, 2.1f, true), Rule("biome-lilypad-lotus", 3, 5, 0.82f, 1.16f, 0.22f, 0.01f, 1.9f, true)],
            ResourceKind.Pearls),
        Def("exo_leuchtmoos_urwald", "Leuchtmoos-Urwald", "Luminous Moss Primeval Forest", "Exoplanet", BiomeKind.TropicalJungle, ElevationTier.L1Lowland, "#266858", true,
            [Rule("exo-giant-mushroom", 1, 2, 0.82f, 1.20f, 2.15f, 0.10f, 2.4f), Rule("biome-jungle-canopy", 2, 4, 0.86f, 1.22f, 2.35f, 0.10f, 2.4f), Rule("flora-exotic-orchids", 3, 6, 0.82f, 1.18f, 0.56f, 0.04f, 2.4f)],
            ResourceKind.Spices, ResourceKind.Jade),
        Def("exo_asche_diamant_steppe", "Asche-Diamant-Steppe", "Ash Diamond Steppe", "Exoplanet", BiomeKind.BasaltCliffs, ElevationTier.L1Lowland, "#585260", false,
            [Rule("res-diamond-crystal", 3, 5, 0.86f, 1.24f, 0.86f, 0.08f, 2.2f), Rule("res-obsidian-spires", 2, 4, 0.82f, 1.18f, 1.35f, 0.12f, 2.3f), Rule("biome-boulder-stylized-a", 1, 3, 0.76f, 1.08f, 0.88f, 0.12f, 2.3f)],
            ResourceKind.Diamonds, ResourceKind.Obsidian),
        Def("exo_doppelstern_schatten_canyon", "Doppelstern-Schatten-Canyon", "Binary-Star Shadow Canyon", "Exoplanet", BiomeKind.RedCanyon, ElevationTier.L2Highland, "#7A4858", false,
            [Rule("geology-mesa-cliff-a", 1, 2, 0.88f, 1.18f, 2.75f, 0.20f, 1.8f), Rule("exo-crystal-spire", 2, 4, 0.84f, 1.24f, 2.15f, 0.12f, 2.2f), Rule("biome-boulder-namaqualand", 2, 4, 0.78f, 1.12f, 0.92f, 0.12f, 2.3f)],
            ResourceKind.Copper, ResourceKind.Diamonds),
        Def("exo_gletscher_kristall_fjord", "Gletscher-Kristall-Fjord", "Glacier Crystal Fjord", "Exoplanet", BiomeKind.SnowGlacier, ElevationTier.L2Highland, "#6CA2C4", false,
            [Rule("biome-glacier-spire", 2, 4, 0.88f, 1.30f, 2.25f, 0.14f, 2.2f), Rule("exo-crystal-spire", 2, 4, 0.86f, 1.28f, 2.30f, 0.12f, 2.2f), Rule("biome-ice-arch", 1, 1, 0.86f, 1.12f, 2.05f, 0.14f, 1.8f)],
            ResourceKind.Diamonds, ResourceKind.Silver),
        Def("exo_korallen_kontinent", "Korallen-Kontinent", "Coral Continent", "Exoplanet", BiomeKind.CoralLagoon, ElevationTier.L1Lowland, "#4C8E8C", false,
            [Rule("biome-coral-reef", 4, 7, 0.88f, 1.26f, 0.62f, 0.06f, 2.3f, true), Rule("flora-exotic-orchids", 3, 5, 0.82f, 1.18f, 0.54f, 0.04f, 2.3f), Rule("res-pearl-oysters", 2, 4, 0.86f, 1.18f, 0.44f, 0.04f, 2.1f, true)],
            ResourceKind.Pearls, ResourceKind.Jade),
        Def("exo_sternenlicht_paradies_insel", "Sternenlicht-Paradies-Insel", "Starlight Paradise Island", "Exoplanet", BiomeKind.ShellLagoon, ElevationTier.L1Lowland, "#488878", false,
            [Rule("biome-palm-tropical", 2, 4, 0.86f, 1.22f, 2.20f, 0.10f, 2.3f), Rule("exo-giant-mushroom", 2, 3, 0.80f, 1.18f, 1.90f, 0.10f, 2.2f), Rule("flora-exotic-orchids", 3, 5, 0.82f, 1.16f, 0.52f, 0.04f, 2.3f)],
            ResourceKind.Pearls, ResourceKind.Spices),
        Def("exo_amethyst_sporen_wald", "Amethyst-Sporen-Wald", "Amethyst Spore Forest", "Exoplanet", BiomeKind.OakForest, ElevationTier.L1Lowland, "#58447A", true,
            [Rule("exo-giant-mushroom", 2, 3, 0.82f, 1.22f, 2.20f, 0.10f, 2.4f), Rule("exo-crystal-spire", 1, 3, 0.80f, 1.16f, 1.85f, 0.12f, 2.3f), Rule("flora-liana-canopy", 2, 3, 0.84f, 1.14f, 2.00f, 0.08f, 2.3f)],
            ResourceKind.Diamonds, ResourceKind.Silk),
        Def("exo_plasma_geysir_plateau", "Plasma-Geysir-Plateau", "Plasma Geyser Plateau", "Exoplanet", BiomeKind.AlpineMountain, ElevationTier.L3Alpine, "#5C4E78", false,
            [Rule("biome-geyser-vent", 2, 4, 0.88f, 1.24f, 1.45f, 0.10f, 2.2f), Rule("exo-crystal-spire", 3, 5, 0.92f, 1.38f, 2.65f, 0.12f, 2.2f), Rule("res-diamond-crystal", 2, 4, 0.84f, 1.20f, 0.82f, 0.08f, 2.1f)],
            ResourceKind.Diamonds, ResourceKind.Gold),

        // --- Europa Ice World Archetypes (5) ---
        Def("europa_eiskrusten_spaltenfeld", "Europa-Eiskrusten-Spaltenfeld", "Europa Fractured Ice Crust", "Europa", BiomeKind.SnowGlacier, ElevationTier.L1Lowland, "#B8D8EC", false,
            [Rule("biome-glacier-spire", 1, 3, 0.72f, 1.12f, 1.55f, 0.14f, 2.3f), Rule("biome-ice-arch", 1, 1, 0.78f, 1.05f, 1.75f, 0.14f, 1.9f)],
            ResourceKind.Silver),
        Def("europa_kristall_kryogeysir", "Europa-Kristall-Kryogeysir", "Europa Crystal Cryogeyser", "Europa", BiomeKind.GeyserBasin, ElevationTier.L1Lowland, "#8CC6E4", false,
            [Rule("europa-cryo-geyser", 2, 3, 0.88f, 1.28f, 1.85f, 0.12f, 2.1f), Rule("biome-glacier-spire", 1, 2, 0.78f, 1.16f, 1.70f, 0.14f, 2.2f)],
            ResourceKind.Diamonds, ResourceKind.Silver),
        Def("europa_roetliche_eis_verwerfung", "Europa-Rötliche-Eis-Verwerfung", "Europa Reddish Lineae Fault", "Europa", BiomeKind.CopperCrag, ElevationTier.L2Highland, "#A67C74", false,
            [Rule("europa-cryo-geyser", 1, 2, 0.84f, 1.18f, 1.65f, 0.12f, 2.1f), Rule("biome-boulder-namaqualand", 2, 3, 0.72f, 1.06f, 0.85f, 0.14f, 2.3f)],
            ResourceKind.Copper, ResourceKind.Salt),
        Def("europa_gletscher_graben", "Europa-Gletscher-Graben", "Europa Glacial Trench", "Europa", BiomeKind.IceCavern, ElevationTier.L2Highland, "#7EB0D4", false,
            [Rule("biome-ice-arch", 1, 2, 0.84f, 1.16f, 2.05f, 0.14f, 1.9f), Rule("biome-glacier-spire", 2, 4, 0.84f, 1.24f, 2.10f, 0.14f, 2.2f)],
            ResourceKind.Diamonds),
        Def("europa_subglazial_eisdom", "Europa-Subglazial-Eisdom", "Europa Subglacial Ice Dome", "Europa", BiomeKind.AlpineMountain, ElevationTier.L2Highland, "#CAE4F6", false,
            [Rule("europa-cryo-geyser", 2, 3, 0.92f, 1.32f, 2.15f, 0.12f, 2.0f), Rule("res-diamond-crystal", 2, 3, 0.82f, 1.16f, 0.78f, 0.08f, 2.1f)],
            ResourceKind.Diamonds, ResourceKind.Silver),

        // --- Titan Golden Amber World Archetypes (5) ---
        Def("titan_goldener_methan_see", "Titan-Goldener-Methan-See", "Titan Golden Methane Lake", "Titan", BiomeKind.CrystalPond, ElevationTier.L1Lowland, "#9E6A26", false,
            [Rule("titan-ice-crag", 1, 2, 0.76f, 1.10f, 1.45f, 0.12f, 2.2f), Rule("biome-coast-rocks-01", 2, 3, 0.72f, 1.04f, 0.72f, 0.12f, 2.3f)],
            ResourceKind.Oil, ResourceKind.Amber),
        Def("titan_orange_nebel_duene", "Titan-Orange-Nebel-Düne", "Titan Orange Haze Dune", "Titan", BiomeKind.DesertDunes, ElevationTier.L1Lowland, "#B87830", false,
            [Rule("titan-ice-crag", 1, 2, 0.72f, 1.04f, 1.25f, 0.12f, 2.3f), Rule("biome-boulder-namaqualand", 1, 2, 0.68f, 0.96f, 0.68f, 0.12f, 2.4f)],
            ResourceKind.Oil),
        Def("titan_wassereis_felsengebirge", "Titan-Wassereis-Felsengebirge", "Titan Water-Ice Crag Range", "Titan", BiomeKind.RockyMesa, ElevationTier.L2Highland, "#8C5824", false,
            [Rule("titan-ice-crag", 2, 4, 0.92f, 1.38f, 2.55f, 0.14f, 2.1f), Rule("geology-mesa-cliff-a", 1, 1, 0.82f, 1.08f, 2.40f, 0.20f, 1.7f)],
            ResourceKind.Amber, ResourceKind.Coal),
        Def("titan_bernstein_kueste", "Titan-Bernstein-Küste", "Titan Amber Methane Coast", "Titan", BiomeKind.CoastalCove, ElevationTier.L1Lowland, "#C48434", false,
            [Rule("titan-ice-crag", 1, 3, 0.80f, 1.18f, 1.65f, 0.12f, 2.2f), Rule("res-amber-resin", 2, 4, 0.84f, 1.18f, 0.60f, 0.06f, 2.2f)],
            ResourceKind.Amber, ResourceKind.Oil),
        Def("titan_kryovulkan_grat", "Titan-Kryovulkan-Grat", "Titan Cryovolcano Ridge", "Titan", BiomeKind.VolcanicCaldera, ElevationTier.L2Highland, "#7A481E", false,
            [Rule("titan-ice-crag", 2, 3, 0.90f, 1.34f, 2.35f, 0.14f, 2.1f), Rule("biome-geyser-vent", 1, 2, 0.82f, 1.14f, 1.25f, 0.10f, 2.1f)],
            ResourceKind.Oil, ResourceKind.Diamonds),
    ];
}
