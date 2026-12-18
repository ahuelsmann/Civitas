using Civitas.Core.Economy;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    private static bool TryAddExtraResourceDepositProps(
        SurfaceTool glbShadedSurface,
        SurfaceTool proceduralShadedSurface,
        SurfaceTool emissiveSurface,
        ResourceDepositFlavor flavor,
        Vector3 pos,
        uint hash,
        float scale)
    {
        switch (flavor)
        {
            case ResourceDepositFlavor.Horses:
                AddPasturePaddockBase(glbShadedSurface, proceduralShadedSurface, pos, hash, scale, includeWaterTrough: false);
                return true;
            case ResourceDepositFlavor.Deer:
                AddDeerClearingGlade(glbShadedSurface, proceduralShadedSurface, pos, hash, scale);
                return true;
            case ResourceDepositFlavor.Cacao:
                AddCacaoGrove(proceduralShadedSurface, pos);
                return true;
            case ResourceDepositFlavor.Copper:
                AddOreOutcrop(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, hash, Color.FromHtml("#9E8A78"), Color.FromHtml("#DC8348"), scale);
                return true;
            case ResourceDepositFlavor.Salt:
                AddSaltFlats(glbShadedSurface, proceduralShadedSurface, pos, hash);
                return true;
            case ResourceDepositFlavor.Quartz:
                AddCrystalCluster(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, hash, Color.FromHtml("#DFD6E8"), Color.FromHtml("#B3D0E8"), scale);
                return true;
            case ResourceDepositFlavor.Crabs:
                AddCrabsShoreCluster(glbShadedSurface, proceduralShadedSurface, pos, hash);
                return true;
            case ResourceDepositFlavor.Furs:
                AddFursTrapperCamp(proceduralShadedSurface, pos);
                return true;
            case ResourceDepositFlavor.WaterIce:
                AddWaterIceBlocks(proceduralShadedSurface, emissiveSurface, pos);
                return true;
            case ResourceDepositFlavor.RareEarths:
                AddCrystalCluster(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, hash, Color.FromHtml("#68AEB8"), Color.FromHtml("#8AC47A"), scale);
                return true;
            case ResourceDepositFlavor.IronOxide:
                AddOreOutcrop(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, hash, Color.FromHtml("#A6604A"), Color.FromHtml("#DB6442"), scale);
                return true;
            case ResourceDepositFlavor.IceCraters:
                AddIceCrater(proceduralShadedSurface, emissiveSurface, pos, scale);
                return true;
            case ResourceDepositFlavor.Helium3Craters:
                AddHelium3Crater(proceduralShadedSurface, emissiveSurface, pos, scale);
                return true;
            case ResourceDepositFlavor.TitaniumAsteroids:
                AddOreOutcrop(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, hash, Color.FromHtml("#848E9B"), Color.FromHtml("#BBD3ED"), scale);
                return true;
            case ResourceDepositFlavor.AncientTreasure:
                AddAncientTreasureChest(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, hash, scale);
                return true;
            default:
                return false;
        }
    }

    private static void AddDeerClearingGlade(SurfaceTool glbShaded, SurfaceTool procShaded, Vector3 pos, uint hash, float scale)
    {
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;
        if (PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "fallen_log_v1", pos + new Vector3(-0.14f * flip * scale, -0.01f, 0.12f * scale), yaw, scale * 1.05f))
        {
            _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "fern_clump_v1", pos + new Vector3(0.18f * flip * scale, -0.01f, -0.14f * scale), yaw + 1.2f, scale);
            return;
        }

        Color bark = Color.FromHtml("#5C3E29");
        Color stone = Color.FromHtml("#747A82");
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(-0.22f * flip * scale, 0.045f * scale, 0.16f * scale), new Vector3(0.28f * scale, 0.065f * scale, 0.075f * scale), bark, bark);
        HexMeshBuilder.AddFacetedCloudSphere(procShaded, pos + new Vector3(0.24f * flip * scale, 0.04f * scale, -0.18f * scale), new Vector3(0.11f * scale, 0.08f * scale, 0.10f * scale), 1, stone, stone.Darkened(0.2f));
    }

    private static void AddCacaoGrove(SurfaceTool shaded, Vector3 pos)
    {
        Color bark = Color.FromHtml("#5B3D28");
        Color canopy = Color.FromHtml("#418238");
        Color canopyShade = Color.FromHtml("#2B5E27");
        Color podGold = Color.FromHtml("#CF8638");

        HexMeshBuilder.AddTaperedFrustum(shaded, pos, 0.050f, 0.028f, 0.24f, 5, bark, bark);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, pos + new Vector3(0.0f, 0.30f, 0.0f), new Vector3(0.20f, 0.14f, 0.20f), 1, canopy, canopyShade);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.058f, 0.18f, 0.036f), new Vector3(0.052f, 0.078f, 0.052f), podGold, podGold);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.052f, 0.16f, -0.036f), new Vector3(0.046f, 0.068f, 0.046f), podGold, podGold);
    }

    private static void AddSaltFlats(SurfaceTool glbShaded, SurfaceTool procShaded, Vector3 pos, uint hash)
    {
        Color saltBright = Color.FromHtml("#EAE6DF");
        Color saltPink = Color.FromHtml("#DFC9C4");
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        if (PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "boulder_outcrop_v1", pos + new Vector3(0.0f, -0.01f, 0.0f), yaw, 0.88f, saltBright))
        {
            _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "scree_pebbles_v1", pos + new Vector3(0.16f * MathF.Cos(yaw), -0.01f, 0.16f * MathF.Sin(yaw)), yaw + 1.0f, 0.95f, saltPink);
            return;
        }

        HexMeshBuilder.AddCone(procShaded, pos + new Vector3(-0.10f, 0.0f, -0.06f), 0.105f, 0.16f, 4, saltBright);
        HexMeshBuilder.AddCone(procShaded, pos + new Vector3(0.11f, 0.0f, 0.07f), 0.095f, 0.13f, 4, saltPink);
    }

    private static void AddCrabsShoreCluster(SurfaceTool glbShaded, SurfaceTool procShaded, Vector3 pos, uint hash)
    {
        Color rock = Color.FromHtml("#7C838C");
        Color crabShell = Color.FromHtml("#CC563D");
        Color crabClaw = Color.FromHtml("#DF7852");
        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;

        if (!PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "scree_pebbles_v1", pos + new Vector3(-0.10f * flip, -0.01f, -0.08f), flip * 0.7f, 1.15f, rock))
        {
            HexMeshBuilder.AddFacetedCloudSphere(procShaded, pos + new Vector3(-0.10f * flip, 0.03f, -0.08f), new Vector3(0.14f, 0.065f, 0.12f), 1, rock, rock.Darkened(0.2f));
        }
        Vector3 c1 = pos + new Vector3(0.09f * flip, 0.046f, 0.06f);
        HexMeshBuilder.AddFacetedCloudSphere(procShaded, c1, new Vector3(0.068f, 0.032f, 0.056f), 1, crabShell, crabClaw);
        HexMeshBuilder.AddFacetedCloudSphere(procShaded, c1 + new Vector3(0.068f, 0.012f, -0.058f), new Vector3(0.030f, 0.020f, 0.024f), 1, crabClaw, crabShell);
        HexMeshBuilder.AddFacetedCloudSphere(procShaded, c1 + new Vector3(0.068f, 0.012f, 0.058f), new Vector3(0.030f, 0.020f, 0.024f), 1, crabClaw, crabShell);
    }

    private static void AddFursTrapperCamp(SurfaceTool shaded, Vector3 pos)
    {
        Color wood = Color.FromHtml("#6B4B32");
        Color peltWarm = Color.FromHtml("#9E744D");
        Color peltSilver = Color.FromHtml("#AEB6C0");

        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.13f, 0.13f, 0.0f), new Vector3(0.035f, 0.26f, 0.035f), wood, wood);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.13f, 0.13f, 0.0f), new Vector3(0.035f, 0.26f, 0.035f), wood, wood);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.24f, 0.0f), new Vector3(0.32f, 0.032f, 0.034f), wood, wood);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.065f, 0.15f, 0.024f), new Vector3(0.095f, 0.14f, 0.028f), peltWarm, peltWarm);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.065f, 0.15f, 0.024f), new Vector3(0.095f, 0.14f, 0.028f), peltSilver, peltSilver);
    }

    private static void AddWaterIceBlocks(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color iceBright = Color.FromHtml("#C4DAE4");
        Color iceDeep = Color.FromHtml("#73A8C0");
        Color sheen = Color.FromHtml("#78CAE0");

        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.08f, 0.085f, -0.05f), new Vector3(0.18f, 0.17f, 0.16f), iceBright, iceDeep);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.11f, 0.065f, 0.08f), new Vector3(0.14f, 0.13f, 0.13f), iceDeep, iceBright);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.0f, 0.13f, 0.02f), 0.068f, 0.21f, 5, sheen);
    }

    private static void AddIceCrater(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, float scale)
    {
        Color rim = Color.FromHtml("#9B624E");
        Color frost = Color.FromHtml("#C4D6E0");
        Color iceCore = Color.FromHtml("#7EC4DE");

        HexMeshBuilder.AddFlatRing(shaded, pos, 0.20f * scale, 0.32f * scale, pos.Y + 0.038f * scale, 12, rim);
        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.20f * scale, pos.Y + 0.020f * scale, 12, frost);
        HexMeshBuilder.AddFlatDisc(emissive, pos, 0.12f * scale, pos.Y + 0.026f * scale, 10, iceCore);
    }

    private static void AddHelium3Crater(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, float scale)
    {
        Color rim = Color.FromHtml("#909AA8");
        Color basin = Color.FromHtml("#4B5563");
        Color he3Glow = Color.FromHtml("#5FD0F2");

        HexMeshBuilder.AddFlatRing(shaded, pos, 0.21f * scale, 0.34f * scale, pos.Y + 0.044f * scale, 12, rim);
        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.21f * scale, pos.Y + 0.018f * scale, 12, basin);
        HexMeshBuilder.AddFlatDisc(emissive, pos, 0.13f * scale, pos.Y + 0.028f * scale, 10, he3Glow);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.0f, 0.03f * scale, 0.0f), 0.055f * scale, 0.16f * scale, 5, he3Glow);
    }

    private static void AddAncientTreasureChest(SurfaceTool glbShaded, SurfaceTool procShaded, SurfaceTool emissive, Vector3 pos, uint hash, float scale)
    {
        Color woodDark = Color.FromHtml("#6B4224");
        Color brassTrim = Color.FromHtml("#CC9E42");
        Color goldGlow = Color.FromHtml("#F2C84B");
        Color gemCyan = Color.FromHtml("#5CD2E2");

        HexMeshBuilder.AddFlatRing(emissive, pos, 0.24f * scale, 0.30f * scale, pos.Y + 0.016f, 12, goldGlow with { A = 0.44f });
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "scree_pebbles_v1", pos + new Vector3(-0.18f * scale, -0.01f, 0.12f * scale), yaw, scale * 0.90f);
        _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "grass_tuft_v1", pos + new Vector3(0.19f * scale, -0.01f, -0.11f * scale), yaw + 1.1f, scale);
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(0.0f, 0.085f * scale, 0.0f), new Vector3(0.26f * scale, 0.145f * scale, 0.19f * scale), woodDark, brassTrim);
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(0.0f, 0.165f * scale, -0.035f * scale), new Vector3(0.27f * scale, 0.080f * scale, 0.12f * scale), woodDark, brassTrim);
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(-0.085f * scale, 0.095f * scale, 0.0f), new Vector3(0.032f * scale, 0.17f * scale, 0.198f * scale), brassTrim, brassTrim);
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(0.085f * scale, 0.095f * scale, 0.0f), new Vector3(0.032f * scale, 0.17f * scale, 0.198f * scale), brassTrim, brassTrim);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(0.0f, 0.145f * scale, 0.045f * scale), new Vector3(0.15f * scale, 0.058f * scale, 0.075f * scale), goldGlow, goldGlow);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.0f, 0.175f * scale, 0.055f * scale), 0.042f * scale, 0.082f * scale, 4, gemCyan);
    }
}
