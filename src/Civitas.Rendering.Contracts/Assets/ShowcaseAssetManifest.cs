using Civitas.Rendering.Contracts.World;

namespace Civitas.Rendering.Contracts.Assets;

/// <summary>
/// Canonical verified asset manifests for Civitas Living Miniature Worlds showcases (5x5 and 12x12).
/// Every entry actually loaded by the Godot renderer carries verified CC0 1.0 or AuthoredOriginal
/// provenance and satisfies the permanent Zero Procedural Placeholders quality gate.
/// </summary>
public static class ShowcaseAssetManifest
{
    private static readonly AssetProvenance Cc0PolyHaven = new(
        SourceName: "Poly Haven CC0 1.0",
        Author: "Poly Haven Contributors",
        License: AssetLicenseKind.Cc0PublicDomain,
        SourceReference: "https://polyhaven.com/license");

    private static readonly AssetProvenance Cc0Quaternius = new(
        SourceName: "Quaternius Ultimate Animated Animals & Fish CC0 1.0",
        Author: "Tomas Laulhe (Quaternius)",
        License: AssetLicenseKind.Cc0PublicDomain,
        SourceReference: "https://quaternius.com/packs/ultimateanimatedanimals.html");

    private static readonly AssetProvenance AuthoredCivitas = new(
        SourceName: "Civitas Studio Original",
        Author: "Civitas Art Pipeline",
        License: AssetLicenseKind.AuthoredOriginal,
        SourceReference: "https://github.com/ahuelsmann/Civitas");

    private static readonly TileAssetDescriptor[] SharedShowcaseAssets =
    [
        // Stylized Flora & Biome Props (Authored Original)
        new("biome-oak-tree-a", BiomeKind.OakForest, "assets/glb/tree_stylized_oak_a.glb", AuthoredCivitas),
        new("biome-oak-tree-b", BiomeKind.OakForest, "assets/glb/tree_stylized_oak_b.glb", AuthoredCivitas),
        new("biome-birch-tree", BiomeKind.BirchForest, "assets/glb/tree_stylized_birch.glb", AuthoredCivitas),
        new("biome-pine-tree", BiomeKind.PineTaiga, "assets/glb/tree_stylized_pine.glb", AuthoredCivitas),
        new("biome-jungle-canopy", BiomeKind.TropicalJungle, "assets/glb/jungle_canopy_tree.glb", AuthoredCivitas),
        new("biome-swamp-willow", BiomeKind.MistySwamp, "assets/glb/swamp_willow.glb", AuthoredCivitas),
        new("biome-palm-tropical", BiomeKind.DesertOasis, "assets/glb/palm_tropical.glb", AuthoredCivitas),
        new("biome-wheat-clump", BiomeKind.GoldenWheat, "assets/glb/wheat_stalk_clump.glb", AuthoredCivitas),
        new("biome-wildflower-a", BiomeKind.WildflowerMeadow, "assets/glb/wildflower_clump_a.glb", AuthoredCivitas),
        new("biome-wildflower-b", BiomeKind.WildflowerMeadow, "assets/glb/wildflower_clump_b.glb", AuthoredCivitas),
        new("biome-grapevine", BiomeKind.WineHills, "assets/glb/wild_grapevine.glb", AuthoredCivitas),
        new("biome-gold-outcrop", BiomeKind.GoldHill, "assets/glb/resource_gold_outcrop.glb", AuthoredCivitas),
        new("biome-gold-crystal", BiomeKind.GoldHill, "assets/glb/gold_crystal_rock.glb", AuthoredCivitas),
        new("biome-glacier-spire", BiomeKind.SnowGlacier, "assets/glb/glacier_ice_spire.glb", AuthoredCivitas),
        new("biome-lilypad-lotus", BiomeKind.CrystalPond, "assets/glb/lilypad_lotus.glb", AuthoredCivitas),
        new("biome-cattail-reed", BiomeKind.MistySwamp, "assets/glb/cattail_reed.glb", AuthoredCivitas),
        new("biome-fern-stylized", BiomeKind.OakForest, "assets/glb/fern_stylized.glb", AuthoredCivitas),
        new("biome-boulder-stylized-a", BiomeKind.RockyMesa, "assets/glb/boulder_stylized_a.glb", AuthoredCivitas),

        // Sculpted Humankind-Style Alpine Massifs, Stepped Mesa Cliffs & Coastal Crags (Authored Original)
        new("geology-alpine-massif-a", BiomeKind.AlpineMountain, "assets/glb/alpine_massif_ridge_a.glb", AuthoredCivitas),
        new("geology-alpine-massif-b", BiomeKind.AlpineMountain, "assets/glb/alpine_massif_ridge_b.glb", AuthoredCivitas),
        new("geology-mesa-cliff-a", BiomeKind.RockyMesa, "assets/glb/mesa_cliff_terrace_a.glb", AuthoredCivitas),
        new("geology-mesa-cliff-b", BiomeKind.RockyMesa, "assets/glb/mesa_cliff_terrace_b.glb", AuthoredCivitas),
        new("geology-coastal-cliff", BiomeKind.CoastalCove, "assets/glb/coastal_cliff_crag.glb", AuthoredCivitas),

        // Civitas #118 — Expanded Unique Landscape-Field Hero Props (Authored Original, Blender 5.3.1)
        new("biome-acacia-savanna", BiomeKind.AcaciaSavanna, "assets/glb/tree_acacia_savanna.glb", AuthoredCivitas),
        new("biome-bamboo-grove", BiomeKind.BambooGrove, "assets/glb/prop_bamboo_grove.glb", AuthoredCivitas),
        new("biome-sunflower-patch", BiomeKind.SunflowerMeadow, "assets/glb/prop_sunflower_patch.glb", AuthoredCivitas),
        new("biome-geyser-vent", BiomeKind.GeyserBasin, "assets/glb/prop_geyser_vent.glb", AuthoredCivitas),
        new("biome-basalt-columns", BiomeKind.BasaltCliffs, "assets/glb/prop_basalt_columns.glb", AuthoredCivitas),
        new("biome-coral-reef", BiomeKind.CoralReefAtoll, "assets/glb/prop_coral_reef.glb", AuthoredCivitas),
        new("biome-mangrove-roots", BiomeKind.MangroveDelta, "assets/glb/prop_mangrove_roots.glb", AuthoredCivitas),
        new("biome-volcanic-caldera", BiomeKind.VolcanicCaldera, "assets/glb/prop_volcanic_caldera.glb", AuthoredCivitas),
        new("biome-chalk-cliff", BiomeKind.ChalkCliffs, "assets/glb/prop_chalk_cliff.glb", AuthoredCivitas),

        // Civitas #118 — Handcrafted 3D Natural Resources (Authored Original, Blender 5.3.1)
        new("res-gold-vein", BiomeKind.GoldHill, "assets/glb/res_gold_vein.glb", AuthoredCivitas),
        new("res-silver-vein", BiomeKind.AlpineMountain, "assets/glb/res_silver_vein.glb", AuthoredCivitas),
        new("res-copper-vein", BiomeKind.CopperCrag, "assets/glb/res_copper_vein.glb", AuthoredCivitas),
        new("res-coal-seam", BiomeKind.BasaltCliffs, "assets/glb/res_coal_seam.glb", AuthoredCivitas),
        new("res-oil-seep", BiomeKind.DesertDunes, "assets/glb/res_oil_seep.glb", AuthoredCivitas),
        new("res-diamond-crystal", BiomeKind.VolcanicCaldera, "assets/glb/res_diamond_crystal.glb", AuthoredCivitas),
        new("res-cotton-bolls", BiomeKind.CottonPlains, "assets/glb/res_cotton_bolls.glb", AuthoredCivitas),
        new("res-pearl-oysters", BiomeKind.CoralReefAtoll, "assets/glb/res_pearl_oysters.glb", AuthoredCivitas),
        new("res-crabs-cluster", BiomeKind.CoastalCove, "assets/glb/res_crabs_cluster.glb", AuthoredCivitas),
        new("res-fish-shoal", BiomeKind.Ocean, "assets/glb/res_fish_shoal.glb", Cc0Quaternius),
        new("res-tuna-school", BiomeKind.Ocean, "assets/glb/res_tuna_school.glb", Cc0Quaternius),
        new("res-amber-resin", BiomeKind.ChalkCliffs, "assets/glb/res_amber_resin.glb", AuthoredCivitas),
        new("res-spice-blossoms", BiomeKind.TropicalJungle, "assets/glb/res_spice_blossoms.glb", AuthoredCivitas),
        new("res-jade-outcrop", BiomeKind.BambooGrove, "assets/glb/res_jade_outcrop.glb", AuthoredCivitas),

        // Civitas #126 — 8 New Handcrafted 3D Natural Resources & 4+ Biome Landmarks (Authored Original, Blender 5.3.1)
        new("res-tea-terraces", BiomeKind.TerracedHills, "assets/glb/res_tea_terraces.glb", AuthoredCivitas),
        new("res-coffee-shrubs", BiomeKind.CedarHighland, "assets/glb/res_coffee_shrubs.glb", AuthoredCivitas),
        new("res-cocoa-pods", BiomeKind.OrchidRainforest, "assets/glb/res_cocoa_pods.glb", AuthoredCivitas),
        new("res-silk-cocoons", BiomeKind.CherryBlossomGrove, "assets/glb/res_silk_cocoons.glb", AuthoredCivitas),
        new("res-salt-crystals", BiomeKind.SaltFlats, "assets/glb/res_salt_crystals.glb", AuthoredCivitas),
        new("res-obsidian-spires", BiomeKind.VolcanicCaldera, "assets/glb/res_obsidian_spires.glb", AuthoredCivitas),
        new("res-truffle-mounds", BiomeKind.OakForest, "assets/glb/res_truffle_mounds.glb", AuthoredCivitas),
        new("res-ivory-tusks", BiomeKind.AcaciaSavanna, "assets/glb/res_ivory_tusks.glb", AuthoredCivitas),
        new("biome-heather-tuft", BiomeKind.HeatherMoor, "assets/glb/prop_heather_tuft.glb", AuthoredCivitas),
        new("biome-edelweiss-alpine", BiomeKind.EdelweissMeadow, "assets/glb/prop_edelweiss_alpine.glb", AuthoredCivitas),
        new("biome-cypress-swamp", BiomeKind.CypressSwamp, "assets/glb/prop_cypress_swamp.glb", AuthoredCivitas),
        new("biome-ice-arch", BiomeKind.IceCavern, "assets/glb/prop_ice_arch.glb", AuthoredCivitas),
        new("wildlife-butterfly", BiomeKind.WildflowerMeadow, "assets/wildlife/wildlife_butterfly.glb", AuthoredCivitas),
        new("wildlife-seagull", BiomeKind.CoastalCove, "assets/wildlife/wildlife_seagull.glb", AuthoredCivitas),

        // Civitas #129 — Unique Exoplanet Worlds + Landable Europa & Titan Hero Meshes (Authored Original, Blender 5.3.1)
        new("exo-giant-mushroom", BiomeKind.OrchidRainforest, "assets/glb/exo_giant_mushroom.glb", AuthoredCivitas),
        new("exo-crystal-spire", BiomeKind.IceCavern, "assets/glb/exo_crystal_spire.glb", AuthoredCivitas),
        new("europa-cryo-geyser", BiomeKind.SnowGlacier, "assets/glb/europa_cryo_geyser.glb", AuthoredCivitas),
        new("titan-ice-crag", BiomeKind.RockyMesa, "assets/glb/titan_ice_crag.glb", AuthoredCivitas),

        // Photogrammetry Rocks & Foliage (Poly Haven CC0 1.0)
        new("biome-boulder-mossy", BiomeKind.AlpineMountain, "assets/glb/boulder_mossy_lod.glb", Cc0PolyHaven),
        new("biome-boulder-namaqualand", BiomeKind.RockyMesa, "assets/glb/namaqualand_boulder_02.glb", Cc0PolyHaven),
        new("biome-coast-rocks-01", BiomeKind.CoastalCove, "assets/glb/coast_rocks_01.glb", Cc0PolyHaven),
        new("biome-coast-rocks-02", BiomeKind.CoastalCove, "assets/glb/coast_rocks_02.glb", Cc0PolyHaven),
        new("biome-fern-lod", BiomeKind.TropicalJungle, "assets/glb/fern_02_lod.glb", Cc0PolyHaven),

        // Living Wildlife (Authored Original)
        new("wildlife-alpine-bird", BiomeKind.AlpineMountain, "assets/wildlife/animal_bird.glb", AuthoredCivitas),
        new("wildlife-pond-duck", BiomeKind.CrystalPond, "assets/wildlife/animal_duck.glb", AuthoredCivitas),

        // Civitas #119 — Diverse Exotic Jungle Flora (Authored Original, Blender 5.3.1)
        new("flora-giant-fern", BiomeKind.FernJungle, "assets/glb/flora_giant_fern.glb", AuthoredCivitas),
        new("flora-exotic-orchids", BiomeKind.OrchidRainforest, "assets/glb/flora_exotic_orchids.glb", AuthoredCivitas),
        new("flora-liana-canopy", BiomeKind.OrchidRainforest, "assets/glb/flora_liana_canopy.glb", AuthoredCivitas),

        // Civitas #119 — Living Animal Kingdom (+Z-Facing Authored Original, Blender 5.3.1)
        new("wildlife-lion", BiomeKind.AcaciaSavanna, "assets/wildlife/animal_lion.glb", AuthoredCivitas),
        new("wildlife-wolf", BiomeKind.MixedForest, "assets/wildlife/animal_wolf.glb", Cc0Quaternius),
        new("wildlife-bear", BiomeKind.PineTaiga, "assets/wildlife/animal_bear.glb", AuthoredCivitas),
        new("wildlife-deer", BiomeKind.MixedForest, "assets/wildlife/animal_deer.glb", Cc0Quaternius),
        new("wildlife-horse", BiomeKind.WildflowerMeadow, "assets/wildlife/animal_horse.glb", Cc0Quaternius),
        new("wildlife-elephant", BiomeKind.AcaciaSavanna, "assets/wildlife/animal_elephant.glb", AuthoredCivitas),
        new("wildlife-camel", BiomeKind.DesertDunes, "assets/wildlife/animal_camel.glb", AuthoredCivitas),
        new("wildlife-penguin", BiomeKind.SnowGlacier, "assets/wildlife/animal_penguin.glb", AuthoredCivitas),
        new("wildlife-fox", BiomeKind.CrimsonMapleGrove, "assets/wildlife/animal_fox.glb", Cc0Quaternius),
        new("wildlife-flamingo", BiomeKind.CoralReefAtoll, "assets/wildlife/animal_flamingo.glb", AuthoredCivitas),
        new("wildlife-whale", BiomeKind.Ocean, "assets/wildlife/animal_whale.glb", Cc0Quaternius),

        // Civitas #119 — 1/4-Scale Diorama Insects, Arachnids & Small Reptiles (Authored Original, Blender 5.3.1)
        new("critter-spider", BiomeKind.OrchidRainforest, "assets/wildlife/critter_spider.glb", AuthoredCivitas),
        new("critter-dragonfly", BiomeKind.CrystalPond, "assets/wildlife/critter_dragonfly.glb", AuthoredCivitas),
        new("critter-snake", BiomeKind.FernJungle, "assets/wildlife/critter_snake.glb", AuthoredCivitas),
        new("critter-scorpion", BiomeKind.DesertDunes, "assets/wildlife/critter_scorpion.glb", AuthoredCivitas),
        new("critter-frog", BiomeKind.MangroveDelta, "assets/wildlife/critter_frog.glb", AuthoredCivitas),

        // Painterly Foliage & Bark Textures (Authored Original)
        new("texture-foliage-painterly-tuft", BiomeKind.OakForest, "assets/textures/foliage_painterly_tuft.png", AuthoredCivitas),
        new("texture-leaf-oak", BiomeKind.OakForest, "assets/textures/painterly/leaf_cluster_oak.png", AuthoredCivitas),
        new("texture-leaf-birch", BiomeKind.BirchForest, "assets/textures/painterly/leaf_cluster_birch.png", AuthoredCivitas),
        new("texture-leaf-pine", BiomeKind.PineTaiga, "assets/textures/painterly/leaf_cluster_pine.png", AuthoredCivitas),
        new("texture-bark-oak", BiomeKind.OakForest, "assets/textures/painterly/bark_stylized.png", AuthoredCivitas),
        new("texture-bark-birch", BiomeKind.BirchForest, "assets/textures/painterly/bark_birch_stylized.png", AuthoredCivitas),

        // Ground PBR Texture Sets (Poly Haven CC0 1.0)
        new("texture-meadow-grass-diff", BiomeKind.WildflowerMeadow, "assets/textures/meadow_grass/diff.jpg", Cc0PolyHaven),
        new("texture-meadow-grass-nor", BiomeKind.WildflowerMeadow, "assets/textures/meadow_grass/nor_gl.jpg", Cc0PolyHaven),
        new("texture-meadow-grass-rough", BiomeKind.WildflowerMeadow, "assets/textures/meadow_grass/rough.jpg", Cc0PolyHaven),
        new("texture-forest-ground-04-diff", BiomeKind.OakForest, "assets/textures/forest_ground_04/diff.jpg", Cc0PolyHaven),
        new("texture-forest-ground-04-nor", BiomeKind.OakForest, "assets/textures/forest_ground_04/nor_gl.jpg", Cc0PolyHaven),
        new("texture-forest-ground-04-arm", BiomeKind.OakForest, "assets/textures/forest_ground_04/arm.jpg", Cc0PolyHaven),
        new("texture-cliff-rock-diff", BiomeKind.AlpineMountain, "assets/textures/cliff_rock/diff.jpg", Cc0PolyHaven),
        new("texture-cliff-rock-nor", BiomeKind.AlpineMountain, "assets/textures/cliff_rock/nor_gl.jpg", Cc0PolyHaven),
        new("texture-cliff-rock-rough", BiomeKind.AlpineMountain, "assets/textures/cliff_rock/rough.jpg", Cc0PolyHaven),
        new("texture-river-rocks-diff", BiomeKind.CrystalPond, "assets/textures/river_small_rocks/diff.jpg", Cc0PolyHaven),
        new("texture-river-rocks-nor", BiomeKind.CrystalPond, "assets/textures/river_small_rocks/nor_gl.jpg", Cc0PolyHaven),
        new("texture-river-rocks-arm", BiomeKind.CrystalPond, "assets/textures/river_small_rocks/arm.jpg", Cc0PolyHaven),
    ];

    public static TileAssetDescriptor[] CreateCanonical5x5() =>
    [
        new("terrain-mesh", BiomeKind.WildflowerMeadow, "assets/glb/terrain_leckerbissen_5x5.glb", AuthoredCivitas),
        new("terrain-splat-a", BiomeKind.WildflowerMeadow, "assets/textures/splat_a.png", AuthoredCivitas),
        new("terrain-splat-b", BiomeKind.WildflowerMeadow, "assets/textures/splat_b.png", AuthoredCivitas),
        new("terrain-coast-sdf", BiomeKind.CoastalCove, "assets/textures/coast_sdf.png", AuthoredCivitas),
        ..SharedShowcaseAssets,
    ];

    public static TileAssetDescriptor[] CreateCanonical12x12() =>
    [
        new("terrain-mesh", BiomeKind.WildflowerMeadow, "assets/glb/terrain_wegC_12x12.glb", AuthoredCivitas),
        new("terrain-splat-a", BiomeKind.WildflowerMeadow, "assets/textures/splat_a_12x12.png", AuthoredCivitas),
        new("terrain-splat-b", BiomeKind.WildflowerMeadow, "assets/textures/splat_b_12x12.png", AuthoredCivitas),
        new("terrain-coast-sdf", BiomeKind.CoastalCove, "assets/textures/coast_sdf_12x12.png", AuthoredCivitas),
        new("wildlife-meadow-bunny", BiomeKind.WildflowerMeadow, "assets/wildlife/animal_bunny.glb", AuthoredCivitas),
        ..SharedShowcaseAssets,
    ];

    public static TileAssetDescriptor[] CreateCanonical24x24Earth() =>
    [
        new("terrain-mesh", BiomeKind.WildflowerMeadow, "assets/glb/terrain_wegC_24x24_earth.glb", AuthoredCivitas),
        new("terrain-splat-a", BiomeKind.WildflowerMeadow, "assets/textures/splat_a_24x24_earth.png", AuthoredCivitas),
        new("terrain-splat-b", BiomeKind.WildflowerMeadow, "assets/textures/splat_b_24x24_earth.png", AuthoredCivitas),
        new("terrain-coast-sdf", BiomeKind.CoastalCove, "assets/textures/coast_sdf_24x24_earth.png", AuthoredCivitas),
        new("wildlife-meadow-bunny", BiomeKind.WildflowerMeadow, "assets/wildlife/animal_bunny.glb", AuthoredCivitas),
        ..SharedShowcaseAssets,
    ];

    public static TileAssetDescriptor[] CreateCanonical40x40Earth() =>
    [
        new("terrain-mesh", BiomeKind.WildflowerMeadow, "assets/glb/terrain_wegC_40x40_earth.glb", AuthoredCivitas),
        new("terrain-splat-a", BiomeKind.WildflowerMeadow, "assets/textures/splat_a_40x40_earth.png", AuthoredCivitas),
        new("terrain-splat-b", BiomeKind.WildflowerMeadow, "assets/textures/splat_b_40x40_earth.png", AuthoredCivitas),
        new("terrain-coast-sdf", BiomeKind.CoastalCove, "assets/textures/coast_sdf_40x40_earth.png", AuthoredCivitas),
        new("wildlife-meadow-bunny", BiomeKind.WildflowerMeadow, "assets/wildlife/animal_bunny.glb", AuthoredCivitas),
        ..SharedShowcaseAssets,
    ];

    public static TileAssetDescriptor[] CreateCanonical32x32Earth() =>
    [
        new("terrain-mesh", BiomeKind.WildflowerMeadow, "assets/glb/terrain_wegC_32x32_earth.glb", AuthoredCivitas),
        new("terrain-splat-a", BiomeKind.WildflowerMeadow, "assets/textures/splat_a_32x32_earth.png", AuthoredCivitas),
        new("terrain-splat-b", BiomeKind.WildflowerMeadow, "assets/textures/splat_b_32x32_earth.png", AuthoredCivitas),
        new("terrain-coast-sdf", BiomeKind.CoastalCove, "assets/textures/coast_sdf_32x32_earth.png", AuthoredCivitas),
        new("wildlife-meadow-bunny", BiomeKind.WildflowerMeadow, "assets/wildlife/animal_bunny.glb", AuthoredCivitas),
        ..SharedShowcaseAssets,
    ];

    private static readonly TileAssetDescriptor[] MarsHeroGeologyAssets =
    [
        // Civitas #121 — Dedicated Martian Hero Geology Meshes (Authored Original, Blender 5.3.1)
        new("mars-olympus-volcano", BiomeKind.VolcanicCaldera, "assets/glb/mars_olympus_volcano.glb", AuthoredCivitas),
        new("mars-crater-rim", BiomeKind.CopperCrag, "assets/glb/mars_crater_rim.glb", AuthoredCivitas),
        new("mars-canyon-butte", BiomeKind.RockyMesa, "assets/glb/mars_canyon_butte.glb", AuthoredCivitas),
        new("mars-ice-spire", BiomeKind.SnowGlacier, "assets/glb/mars_ice_spire.glb", AuthoredCivitas),
    ];

    public static TileAssetDescriptor[] CreateCanonical24x24Kepler() =>
    [
        new("terrain-mesh", BiomeKind.WildflowerMeadow, "assets/glb/terrain_wegC_24x24_kepler.glb", AuthoredCivitas),
        new("terrain-splat-a", BiomeKind.WildflowerMeadow, "assets/textures/splat_a_24x24_kepler.png", AuthoredCivitas),
        new("terrain-splat-b", BiomeKind.WildflowerMeadow, "assets/textures/splat_b_24x24_kepler.png", AuthoredCivitas),
        new("terrain-coast-sdf", BiomeKind.CoastalCove, "assets/textures/coast_sdf_24x24_kepler.png", AuthoredCivitas),
        new("wildlife-meadow-bunny", BiomeKind.WildflowerMeadow, "assets/wildlife/animal_bunny.glb", AuthoredCivitas),
        ..SharedShowcaseAssets,
    ];

    public static TileAssetDescriptor[] CreateCanonical24x24Mars() =>
    [
        new("terrain-mesh", BiomeKind.RockyMesa, "assets/glb/terrain_wegC_24x24_mars.glb", AuthoredCivitas),
        new("terrain-splat-a", BiomeKind.RockyMesa, "assets/textures/splat_a_24x24_mars.png", AuthoredCivitas),
        new("terrain-splat-b", BiomeKind.DesertDunes, "assets/textures/splat_b_24x24_mars.png", AuthoredCivitas),
        new("terrain-coast-sdf", BiomeKind.SaltFlats, "assets/textures/coast_sdf_24x24_mars.png", AuthoredCivitas),
        ..MarsHeroGeologyAssets,
        ..SharedShowcaseAssets,
    ];

    public static TileAssetDescriptor[] CreateCanonical12x12Moon() =>
    [
        new("terrain-mesh", BiomeKind.SaltFlats, "assets/glb/terrain_wegC_12x12_moon.glb", AuthoredCivitas),
        new("terrain-splat-a", BiomeKind.SaltFlats, "assets/textures/splat_a_12x12_moon.png", AuthoredCivitas),
        new("terrain-splat-b", BiomeKind.DesertDunes, "assets/textures/splat_b_12x12_moon.png", AuthoredCivitas),
        new("terrain-coast-sdf", BiomeKind.SaltFlats, "assets/textures/coast_sdf_12x12_moon.png", AuthoredCivitas),
        ..SharedShowcaseAssets,
    ];

    public static TileAssetDescriptor[] CreateCanonical12x12Europa() =>
    [
        new("terrain-mesh", BiomeKind.SnowGlacier, "assets/glb/terrain_wegC_12x12_moon.glb", AuthoredCivitas),
        new("terrain-splat-a", BiomeKind.SnowGlacier, "assets/textures/splat_a_12x12_moon.png", AuthoredCivitas),
        new("terrain-splat-b", BiomeKind.CopperCrag, "assets/textures/splat_b_12x12_moon.png", AuthoredCivitas),
        new("terrain-coast-sdf", BiomeKind.SnowGlacier, "assets/textures/coast_sdf_12x12_moon.png", AuthoredCivitas),
        ..SharedShowcaseAssets,
    ];

    public static TileAssetDescriptor[] CreateCanonical12x12Titan() =>
    [
        new("terrain-mesh", BiomeKind.DesertDunes, "assets/glb/terrain_wegC_12x12.glb", AuthoredCivitas),
        new("terrain-splat-a", BiomeKind.DesertDunes, "assets/textures/splat_a_12x12.png", AuthoredCivitas),
        new("terrain-splat-b", BiomeKind.RockyMesa, "assets/textures/splat_b_12x12.png", AuthoredCivitas),
        new("terrain-coast-sdf", BiomeKind.CoastalCove, "assets/textures/coast_sdf_12x12.png", AuthoredCivitas),
        ..SharedShowcaseAssets,
    ];
}
