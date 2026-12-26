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

    private static bool TryAttachNativePbrClusterMultiMesh(
        Node3D propModelsRoot,
        BiomeClusterKind kind,
        int cx,
        int cz,
        List<ClusterPlacement> placements)
    {
        string? nativeKey = kind switch
        {
            BiomeClusterKind.TerrestrialBoulderOutcrop => "cc0_style4_mossy_boulder",
            BiomeClusterKind.TundraBorealPines or BiomeClusterKind.AlpinePine or BiomeClusterKind.GrasslandCypress => "cc0_style4_nordic_pine",
            BiomeClusterKind.NordicWildlifeStag => "trellis_nordic_stag",
            BiomeClusterKind.NordicWildlifeWolf => "trellis_nordic_wolf",
            BiomeClusterKind.NordicWildlifeBear => "trellis_nordic_bear",
            _ => null,
        };

        if (nativeKey is null ||
            !PropGlbMeshLibrary.TryGetNativePbrVariant(nativeKey, out Mesh nativeMesh) ||
            nativeMesh.GetSurfaceCount() == 0)
        {
            return false;
        }

        var multiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = nativeMesh,
            InstanceCount = placements.Count,
        };

        var minB = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        var maxB = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

        for (int i = 0; i < placements.Count; i++)
        {
            ClusterPlacement p = placements[i];
            multiMesh.SetInstanceTransform(i, p.Transform);
            float v = Math.Clamp(0.86f + (p.ShadedColor.G * 0.14f), 0.86f, 1.0f);
            multiMesh.SetInstanceColor(i, new Color(v, v, v));

            Vector3 o = p.Transform.Origin;
            minB = new Vector3(MathF.Min(minB.X, o.X), MathF.Min(minB.Y, o.Y), MathF.Min(minB.Z, o.Z));
            maxB = new Vector3(MathF.Max(maxB.X, o.X), MathF.Max(maxB.Y, o.Y), MathF.Max(maxB.Z, o.Z));
        }

        PlanetSceneryRoot.PlacementParent(propModelsRoot, cx, cz).AddChild(new MultiMeshInstance3D
        {
            Name = $"ExoticCluster_{kind}_{cx}_{cz}_NativePbr",
            Multimesh = multiMesh,
            CustomAabb = new Aabb(minB - new Vector3(1.5f, 1.5f, 1.5f), (maxB - minB) + new Vector3(3.0f, 3.8f, 3.0f)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });

        return true;
    }
}
