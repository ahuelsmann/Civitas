using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    internal static bool IsMicroScatterClusterKind(BiomeClusterKind kind) => kind is
        BiomeClusterKind.DesertScrubScatter or
        BiomeClusterKind.OasisReedsScatter or
        BiomeClusterKind.GrasslandBushScatter1 or
        BiomeClusterKind.GrasslandBushScatter2 or
        BiomeClusterKind.GrassTuftScatter or
        BiomeClusterKind.WildflowerPatchScatter or
        BiomeClusterKind.FallenLogScatter or
        BiomeClusterKind.ScreePebbleScatter or
        BiomeClusterKind.ForestFernScatter;

    internal static bool IsFoliageCardClusterKind(BiomeClusterKind kind) => kind is
        BiomeClusterKind.GrassTuftScatter or
        BiomeClusterKind.WildflowerPatchScatter or
        BiomeClusterKind.ForestFernScatter or
        BiomeClusterKind.DesertScrubScatter or
        BiomeClusterKind.OasisReedsScatter;

    private static bool TryGetFoliageCardPrototype(BiomeClusterKind kind, out ClusterPrototypePair pair)
    {
        (int layer, float w, float h)? spec = kind switch
        {
            BiomeClusterKind.GrassTuftScatter => (FoliageCardFactory.GrassTuftLayer, 0.24f, 0.20f),
            BiomeClusterKind.WildflowerPatchScatter => (FoliageCardFactory.WildflowerLayer, 0.26f, 0.24f),
            BiomeClusterKind.ForestFernScatter => (FoliageCardFactory.FernFrondLayer, 0.28f, 0.24f),
            BiomeClusterKind.DesertScrubScatter => (FoliageCardFactory.DesertScrubLayer, 0.24f, 0.20f),
            BiomeClusterKind.OasisReedsScatter => (FoliageCardFactory.DesertScrubLayer, 0.24f, 0.26f),
            _ => null,
        };

        if (spec is { } s)
        {
            pair = new ClusterPrototypePair(FoliageCardFactory.GetCrossedCardMesh(s.layer, s.w, s.h), null);
            return true;
        }

        pair = default;
        return false;
    }

    private static string? ResolveGlbVariantName(BiomeClusterKind kind) => kind switch
    {
        BiomeClusterKind.TerrestrialBoulderOutcrop => "boulder_outcrop_v1",
        BiomeClusterKind.TerrestrialBoulderSlab => "boulder_outcrop_v2",
        BiomeClusterKind.TerrestrialBoulderErratic => "boulder_outcrop_v3",
        BiomeClusterKind.DesertSandstoneMesa => "mesa_butte_v1",
        BiomeClusterKind.DesertSandstoneTwinSpire => "mesa_twin_spire_v2",
        BiomeClusterKind.DesertSandstoneHogback => "mesa_hogback_v3",
        BiomeClusterKind.DesertRockArch => "mesa_arch_v4",
        BiomeClusterKind.DesertObeliskRuins => "desert_pillar_v1",
        BiomeClusterKind.DesertRuinsColumns => "desert_ruins_v2",
        BiomeClusterKind.DesertCactusCluster => "desert_cactus_v1",
        BiomeClusterKind.DesertCactusClump => "desert_cactus_v2",
        BiomeClusterKind.DesertScrubScatter => "desert_scrub_v1",
        BiomeClusterKind.OasisReedsScatter => "oasis_reeds_v1",
        BiomeClusterKind.OasisPalmGrove => "oasis_palm_v1",
        BiomeClusterKind.TundraBorealPines => "tundra_pine_v1",
        BiomeClusterKind.MountainJaggedPeakCluster => "crag_massif_v1",
        BiomeClusterKind.MountainTwinPeak => "crag_twin_peak_v2",
        BiomeClusterKind.MountainHornSpire => "crag_spire_v3",
        BiomeClusterKind.MountainCliffRidge => "crag_ridge_v4",
        BiomeClusterKind.StoneAgeStoneCircle => "stone_circle_v1",
        BiomeClusterKind.StoneAgeDolmen => "dolmen_portal_v2",
        BiomeClusterKind.AlpinePine => "alpine_pine_v1",
        BiomeClusterKind.ScreePebbleScatter => "scree_pebbles_v1",
        BiomeClusterKind.GrasslandOakBroad1 => "oak_broad_v1",
        BiomeClusterKind.GrasslandOakBroad2 => "oak_broad_v2",
        BiomeClusterKind.GrasslandBirchOlive => "birch_olive_v1",
        BiomeClusterKind.GrasslandCypress => "cypress_slender_v1",
        BiomeClusterKind.SavannaAcacia => "savanna_acacia_v1",
        BiomeClusterKind.StoneAgeCampfire => "campfire_hearth_v1",
        BiomeClusterKind.StoneAgeHut => "primitive_hut_v1",
        BiomeClusterKind.StoneAgeTent => "primitive_tent_v2",
        BiomeClusterKind.AntiqueTempleRuins => "antique_temple_ruins_v1",
        BiomeClusterKind.AntiqueBrokenColumns => "antique_columns_v2",
        BiomeClusterKind.GrasslandBushScatter1 => "bush_cluster_v1",
        BiomeClusterKind.GrasslandBushScatter2 => "bush_cluster_v2",
        BiomeClusterKind.GrassTuftScatter => "grass_tuft_v1",
        BiomeClusterKind.WildflowerPatchScatter => "wildflower_patch_v1",
        BiomeClusterKind.FallenLogScatter => "fallen_log_v1",
        BiomeClusterKind.ForestFernScatter => "fern_clump_v1",
        _ => null,
    };

    private static bool TryGetGlbClusterPrototype(BiomeClusterKind kind, out ClusterPrototypePair pair)
    {
        if (ResolveGlbVariantName(kind) is { } variantName &&
            PropGlbMeshLibrary.TryGetVariant(variantName, out PropGlbMeshLibrary.PropMeshPair glbPair) &&
            glbPair.ShadedMesh.GetSurfaceCount() > 0)
        {
            pair = new ClusterPrototypePair(glbPair.ShadedMesh, glbPair.EmissiveMesh);
            return true;
        }

        pair = default;
        return false;
    }

    private static bool IsStoneAgePropPbrClusterKind(BiomeClusterKind kind) =>
        ResolveGlbVariantName(kind) is not null;
}
