using Civitas.Rendering.Contracts.World;

namespace Civitas.Rendering.Contracts.Assets;

/// <summary>
/// Canonical verified asset manifest for the Civitas 5x5 Living Miniature Worlds showcase.
/// Every entry carries verified CC0 1.0 or AuthoredOriginal provenance and satisfies the
/// permanent Zero Procedural Placeholders quality gate.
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

    public static TileAssetDescriptor[] CreateCanonical5x5() =>
    [
        new("terrain-5x5-mesh", BiomeKind.WildflowerMeadow, "assets/glb/terrain_leckerbissen_5x5.glb", AuthoredCivitas),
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
        new("biome-gold-crystal", BiomeKind.GoldHill, "assets/glb/gold_crystal_rock.glb", AuthoredCivitas),
        new("biome-glacier-spire", BiomeKind.SnowGlacier, "assets/glb/glacier_ice_spire.glb", AuthoredCivitas),
        new("biome-lilypad-lotus", BiomeKind.CrystalPond, "assets/glb/lilypad_lotus.glb", AuthoredCivitas),
        new("biome-cattail-reed", BiomeKind.MistySwamp, "assets/glb/cattail_reed.glb", AuthoredCivitas),
        new("biome-boulder-mossy", BiomeKind.AlpineMountain, "assets/glb/boulder_mossy_lod.glb", Cc0PolyHaven),
        new("biome-boulder-namaqualand", BiomeKind.RockyMesa, "assets/glb/namaqualand_boulder_02.glb", Cc0PolyHaven),
        new("biome-coast-rocks-01", BiomeKind.CoastalCove, "assets/glb/coast_rocks_01.glb", Cc0PolyHaven),
        new("biome-coast-rocks-02", BiomeKind.CoastalCove, "assets/glb/coast_rocks_02.glb", Cc0PolyHaven),
        new("biome-fern-lod", BiomeKind.TropicalJungle, "assets/glb/fern_02_lod.glb", Cc0PolyHaven),
        new("texture-leaf-oak", BiomeKind.OakForest, "assets/textures/painterly/leaf_cluster_oak.png", AuthoredCivitas),
        new("texture-leaf-birch", BiomeKind.BirchForest, "assets/textures/painterly/leaf_cluster_birch.png", AuthoredCivitas),
        new("texture-leaf-pine", BiomeKind.PineTaiga, "assets/textures/painterly/leaf_cluster_pine.png", AuthoredCivitas),
        new("texture-bark-oak", BiomeKind.OakForest, "assets/textures/painterly/bark_stylized.png", AuthoredCivitas),
        new("texture-bark-birch", BiomeKind.BirchForest, "assets/textures/painterly/bark_birch_stylized.png", AuthoredCivitas),
    ];
}
