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

        // Photogrammetry Rocks & Foliage (Poly Haven CC0 1.0)
        new("biome-boulder-mossy", BiomeKind.AlpineMountain, "assets/glb/boulder_mossy_lod.glb", Cc0PolyHaven),
        new("biome-boulder-namaqualand", BiomeKind.RockyMesa, "assets/glb/namaqualand_boulder_02.glb", Cc0PolyHaven),
        new("biome-coast-rocks-01", BiomeKind.CoastalCove, "assets/glb/coast_rocks_01.glb", Cc0PolyHaven),
        new("biome-coast-rocks-02", BiomeKind.CoastalCove, "assets/glb/coast_rocks_02.glb", Cc0PolyHaven),
        new("biome-fern-lod", BiomeKind.TropicalJungle, "assets/glb/fern_02_lod.glb", Cc0PolyHaven),

        // Living Wildlife (Authored Original)
        new("wildlife-alpine-bird", BiomeKind.AlpineMountain, "assets/wildlife/animal_bird.glb", AuthoredCivitas),
        new("wildlife-pond-duck", BiomeKind.CrystalPond, "assets/wildlife/animal_duck.glb", AuthoredCivitas),

        // Painterly Foliage & Bark Textures (Authored Original)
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

    public static TileAssetDescriptor[] CreateCanonical24x24Kepler() =>
    [
        new("terrain-mesh", BiomeKind.WildflowerMeadow, "assets/glb/terrain_wegC_24x24_kepler.glb", AuthoredCivitas),
        new("terrain-splat-a", BiomeKind.WildflowerMeadow, "assets/textures/splat_a_24x24_kepler.png", AuthoredCivitas),
        new("terrain-splat-b", BiomeKind.WildflowerMeadow, "assets/textures/splat_b_24x24_kepler.png", AuthoredCivitas),
        new("terrain-coast-sdf", BiomeKind.CoastalCove, "assets/textures/coast_sdf_24x24_kepler.png", AuthoredCivitas),
        new("wildlife-meadow-bunny", BiomeKind.WildflowerMeadow, "assets/wildlife/animal_bunny.glb", AuthoredCivitas),
        ..SharedShowcaseAssets,
    ];
}
