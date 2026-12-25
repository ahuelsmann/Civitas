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
        float scale,
        PlanetVisualArchetype archetype = PlanetVisualArchetype.Earth)
    {
        bool isSolMars = archetype == PlanetVisualArchetype.Mars;
        switch (flavor)
        {
            case ResourceDepositFlavor.Horses:
                AddPasturePaddockBase(glbShadedSurface, proceduralShadedSurface, pos, hash, scale, includeWaterTrough: false);
                return true;
            case ResourceDepositFlavor.Deer:
                AddDeerClearingGlade(glbShadedSurface, proceduralShadedSurface, pos, hash, scale);
                return true;
            case ResourceDepositFlavor.Cacao:
                AddCacaoGrove(glbShadedSurface, proceduralShadedSurface, pos, hash);
                return true;
            case ResourceDepositFlavor.Copper:
                if (isSolMars)
                {
                    AddMarsCopperTerraceSlabs(glbShadedSurface, pos, hash, Color.FromHtml("#BA744E"), Color.FromHtml("#D28446"), Color.FromHtml("#6E9E8C"), scale);
                }
                else
                {
                    AddOreOutcrop(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, hash, Color.FromHtml("#9E8A78"), Color.FromHtml("#DC8348"), scale);
                }
                return true;
            case ResourceDepositFlavor.Salt:
                AddSaltFlats(glbShadedSurface, proceduralShadedSurface, pos, hash);
                return true;
            case ResourceDepositFlavor.Quartz:
                if (isSolMars)
                {
                    AddMarsMineralSpireCluster(glbShadedSurface, pos, hash, Color.FromHtml("#D69B78"), Color.FromHtml("#EAE2D6"), Color.FromHtml("#F6F0E8"), scale);
                }
                else
                {
                    AddCrystalCluster(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, hash, Color.FromHtml("#DFD6E8"), Color.FromHtml("#B3D0E8"), scale);
                }
                return true;
            case ResourceDepositFlavor.Crabs:
                AddCrabsShoreCluster(glbShadedSurface, proceduralShadedSurface, pos, hash);
                return true;
            case ResourceDepositFlavor.Furs:
                AddFursTrapperCamp(proceduralShadedSurface, pos);
                return true;
            case ResourceDepositFlavor.WaterIce:
                AddWaterIceBlocks(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, hash);
                return true;
            case ResourceDepositFlavor.RareEarths:
                if (isSolMars)
                {
                    AddMarsHexColumnCluster(glbShadedSurface, pos, hash, Color.FromHtml("#B8785B"), Color.FromHtml("#6CA294"), Color.FromHtml("#8BBDB0"), scale);
                }
                else
                {
                    AddCrystalCluster(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, hash, Color.FromHtml("#68AEB8"), Color.FromHtml("#8AC47A"), scale);
                }
                return true;
            case ResourceDepositFlavor.IronOxide:
                AddOreOutcrop(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, hash,
                    isSolMars ? Color.FromHtml("#E6B698") : Color.FromHtml("#A6604A"),
                    isSolMars ? Color.FromHtml("#D8643C") : Color.FromHtml("#DB6442"),
                    scale,
                    includeScree: !isSolMars);
                return true;
            case ResourceDepositFlavor.IceCraters:
                AddIceCrater(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, hash, scale);
                return true;
            case ResourceDepositFlavor.Helium3Craters:
                AddHelium3Crater(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, hash, scale);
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

    private static void AddCacaoGrove(SurfaceTool glbShaded, SurfaceTool procShaded, Vector3 pos, uint hash)
    {
        Color bark = Color.FromHtml("#6E4B32");
        Color canopyTint = new(0.84f, 0.96f, 0.80f);
        Color podGold = Color.FromHtml("#CF8638");
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        Vector3 topPos = pos + new Vector3(0.03f * MathF.Cos(yaw), 0.24f, 0.03f * MathF.Sin(yaw));

        AddTexturedColumn(glbShaded, pos + new Vector3(0.0f, -0.01f, 0.0f), topPos, 0.046f, 0.028f, 6, 0.0f, bark, bark.Darkened(0.2f), PropPbrLayer.TreeBark);
        if (!PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "bush_cluster_v1", topPos + new Vector3(0.0f, -0.03f, 0.0f), yaw, 0.78f, canopyTint))
        {
            _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "fern_clump_v1", pos, yaw, 0.88f, canopyTint);
        }

        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(0.052f, 0.15f, 0.034f), new Vector3(0.050f, 0.076f, 0.050f), podGold, podGold);
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(-0.048f, 0.13f, -0.034f), new Vector3(0.046f, 0.068f, 0.046f), podGold, podGold);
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

    private static void AddWaterIceBlocks(SurfaceTool glbShaded, SurfaceTool procShaded, SurfaceTool emissive, Vector3 pos, uint hash)
    {
        _ = procShaded;
        Color iceBright = Color.FromHtml("#C4DAE4");
        Color iceDeep = Color.FromHtml("#73A8C0");
        Color sheen = Color.FromHtml("#78CAE0");
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "boulder_outcrop_v1", pos + new Vector3(-0.04f, -0.01f, 0.0f), yaw, 0.72f, iceDeep);
        AddTexturedCrystalSpire(glbShaded, pos + new Vector3(-0.06f, 0.04f, -0.04f), new Vector3(-0.18f, 1.0f, 0.10f).Normalized(), 0.095f, 0.24f, 5, iceBright, iceDeep);
        AddTexturedCrystalSpire(glbShaded, pos + new Vector3(0.10f, 0.03f, 0.07f), new Vector3(0.22f, 1.0f, 0.14f).Normalized(), 0.078f, 0.19f, 5, iceBright, iceDeep);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.0f, 0.12f, 0.02f), 0.056f, 0.18f, 5, sheen);
    }

    private static void AddIceCrater(SurfaceTool glbShaded, SurfaceTool procShaded, SurfaceTool emissive, Vector3 pos, uint hash, float scale)
    {
        _ = procShaded;
        Color rim = Color.FromHtml("#F0BEA0");
        Color frost = Color.FromHtml("#8CC4DC");
        Color iceCore = Color.FromHtml("#4B94B4");
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;

        if (!PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "boulder_outcrop_v2", pos + new Vector3(0.0f, -0.01f, 0.0f), yaw, 0.85f * scale, rim))
        {
            AddRockyMoundBase(glbShaded, pos, 0.28f * scale, 0.09f * scale, rim, rim.Darkened(0.25f), PropPbrLayer.RedSandstone, unchecked((int)hash));
        }

        _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "scree_pebbles_v1", pos + new Vector3(0.16f * scale, -0.01f, -0.10f * scale), yaw + 1.4f, 0.82f * scale, rim);
        AddTexturedCrystalSpire(glbShaded, pos + new Vector3(-0.04f * scale, 0.04f * scale, 0.02f * scale), new Vector3(-0.18f, 1.0f, 0.12f).Normalized(), 0.072f * scale, 0.22f * scale, 5, frost, iceCore);
        AddTexturedCrystalSpire(glbShaded, pos + new Vector3(0.08f * scale, 0.03f * scale, -0.06f * scale), new Vector3(0.24f, 1.0f, -0.14f).Normalized(), 0.056f * scale, 0.17f * scale, 5, frost, iceCore);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.02f * scale, 0.06f * scale, 0.04f * scale), 0.042f * scale, 0.12f * scale, 5, iceCore);
    }

    private static void AddHelium3Crater(SurfaceTool glbShaded, SurfaceTool procShaded, SurfaceTool emissive, Vector3 pos, uint hash, float scale)
    {
        _ = procShaded;
        Color rim = Color.FromHtml("#909AA8");
        Color basin = Color.FromHtml("#4B5563");
        Color he3Glow = Color.FromHtml("#5FD0F2");
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;

        if (!PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "boulder_outcrop_v3", pos + new Vector3(0.0f, -0.01f, 0.0f), yaw, 0.88f * scale, rim))
        {
            AddRockyMoundBase(glbShaded, pos, 0.30f * scale, 0.10f * scale, rim, basin, PropPbrLayer.GraniteRock, unchecked((int)hash));
        }

        _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "scree_pebbles_v1", pos + new Vector3(-0.16f * scale, -0.01f, 0.12f * scale), yaw + 1.1f, 0.85f * scale, rim);
        AddTexturedCrystalSpire(glbShaded, pos + new Vector3(0.03f * scale, 0.05f * scale, -0.02f * scale), new Vector3(0.16f, 1.0f, 0.10f).Normalized(), 0.075f * scale, 0.25f * scale, 5, he3Glow, basin);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.0f, 0.06f * scale, 0.0f), 0.052f * scale, 0.18f * scale, 5, he3Glow);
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

    private static void ResetTriplanarPropAttributes(SurfaceTool glbShaded)
    {
        glbShaded.SetUV(Vector2.Zero);
        glbShaded.SetUV2(Vector2.Zero);
        glbShaded.SetTangent(new Plane(1.0f, 0.0f, 0.0f, 1.0f));
    }

    private static void AddMarsMineralSpireCluster(
        SurfaceTool glbShaded,
        Vector3 pos,
        uint hash,
        Color rockBase,
        Color spireColor,
        Color tipColor,
        float scale)
    {
        ResetTriplanarPropAttributes(glbShaded);
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        float c = MathF.Cos(yaw);
        float s = MathF.Sin(yaw);
        Vector3 Rotate(float lx, float ly, float lz) =>
            pos + new Vector3((lx * c) - (lz * s), ly, (lx * s) + (lz * c));

        // Quartz: three slender pointed spires on a low mineral mound.
        HexMeshBuilder.AddFacetedCloudSphere(glbShaded, pos + new Vector3(0.0f, 0.025f * scale, 0.0f), new Vector3(0.20f * scale, 0.075f * scale, 0.18f * scale), 1, rockBase, rockBase.Darkened(0.22f));
        HexMeshBuilder.AddCone(glbShaded, Rotate(-0.04f * scale, 0.03f * scale, -0.03f * scale), 0.068f * scale, 0.34f * scale, 5, spireColor);
        HexMeshBuilder.AddCone(glbShaded, Rotate(0.09f * scale, 0.02f * scale, 0.05f * scale), 0.054f * scale, 0.25f * scale, 5, tipColor);
        HexMeshBuilder.AddCone(glbShaded, Rotate(-0.02f * scale, 0.02f * scale, 0.10f * scale), 0.044f * scale, 0.19f * scale, 5, spireColor);
    }

    private static void AddMarsHexColumnCluster(
        SurfaceTool glbShaded,
        Vector3 pos,
        uint hash,
        Color rockBase,
        Color columnColor,
        Color topColor,
        float scale)
    {
        ResetTriplanarPropAttributes(glbShaded);
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        float c = MathF.Cos(yaw);
        float s = MathF.Sin(yaw);
        Vector3 Rotate(float lx, float ly, float lz) =>
            pos + new Vector3((lx * c) - (lz * s), ly, (lx * s) + (lz * c));

        // RareEarths: stepped flat-topped hexagonal basalt-mineral columns.
        HexMeshBuilder.AddFacetedCloudSphere(glbShaded, pos + new Vector3(0.0f, 0.020f * scale, 0.0f), new Vector3(0.22f * scale, 0.070f * scale, 0.20f * scale), 1, rockBase, rockBase.Darkened(0.22f));
        HexMeshBuilder.AddPrism(glbShaded, Rotate(0.0f, 0.02f * scale, 0.0f), 0.075f * scale, 0.24f * scale, 6, topColor, columnColor);
        HexMeshBuilder.AddPrism(glbShaded, Rotate(-0.10f * scale, 0.02f * scale, 0.06f * scale), 0.060f * scale, 0.16f * scale, 6, topColor, columnColor);
        HexMeshBuilder.AddPrism(glbShaded, Rotate(0.10f * scale, 0.02f * scale, -0.05f * scale), 0.055f * scale, 0.13f * scale, 6, topColor, columnColor);
        HexMeshBuilder.AddPrism(glbShaded, Rotate(0.03f * scale, 0.02f * scale, 0.11f * scale), 0.048f * scale, 0.10f * scale, 6, topColor, columnColor);
    }

    private static void AddMarsUraniumRodCluster(
        SurfaceTool glbShaded,
        Vector3 pos,
        uint hash,
        Color rockBase,
        Color rodColor,
        Color tipColor,
        float scale)
    {
        ResetTriplanarPropAttributes(glbShaded);
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        float c = MathF.Cos(yaw);
        float s = MathF.Sin(yaw);
        Vector3 Rotate(float lx, float ly, float lz) =>
            pos + new Vector3((lx * c) - (lz * s), ly, (lx * s) + (lz * c));

        // Uranium: asymmetric splayed mineral rods radiating from a cratered rock cradle.
        HexMeshBuilder.AddTaperedFrustum(glbShaded, pos, 0.21f * scale, 0.15f * scale, 0.07f * scale, 6, rockBase, rockBase.Darkened(0.25f));
        AddOrientedTaperedPrism(glbShaded, Rotate(0.0f, 0.05f * scale, 0.0f), Rotate(0.08f * scale, 0.30f * scale, 0.03f * scale), 0.046f * scale, 0.022f * scale, 5, tipColor, rodColor);
        AddOrientedTaperedPrism(glbShaded, Rotate(-0.04f * scale, 0.05f * scale, 0.04f * scale), Rotate(-0.14f * scale, 0.23f * scale, 0.09f * scale), 0.038f * scale, 0.018f * scale, 5, tipColor, rodColor);
        AddOrientedTaperedPrism(glbShaded, Rotate(0.03f * scale, 0.05f * scale, -0.05f * scale), Rotate(0.04f * scale, 0.21f * scale, -0.14f * scale), 0.036f * scale, 0.016f * scale, 5, tipColor, rodColor);
    }

    private static void AddMarsGemFacetCluster(
        SurfaceTool glbShaded,
        Vector3 pos,
        uint hash,
        Color rockBase,
        Color gemColor,
        Color highlightColor,
        float scale)
    {
        ResetTriplanarPropAttributes(glbShaded);
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        float c = MathF.Cos(yaw);
        float s = MathF.Sin(yaw);
        Vector3 Rotate(float lx, float ly, float lz) =>
            pos + new Vector3((lx * c) - (lz * s), ly, (lx * s) + (lz * c));

        // Gems: low faceted diamond-cut polyhedra nestled in sandstone.
        HexMeshBuilder.AddFacetedCloudSphere(glbShaded, pos + new Vector3(0.0f, 0.025f * scale, 0.0f), new Vector3(0.20f * scale, 0.075f * scale, 0.18f * scale), 1, rockBase, rockBase.Darkened(0.22f));
        HexMeshBuilder.AddFacetedCloudSphere(glbShaded, Rotate(-0.04f * scale, 0.11f * scale, 0.02f * scale), new Vector3(0.085f * scale, 0.095f * scale, 0.085f * scale), 0, highlightColor, gemColor);
        HexMeshBuilder.AddFacetedCloudSphere(glbShaded, Rotate(0.08f * scale, 0.09f * scale, -0.05f * scale), new Vector3(0.068f * scale, 0.075f * scale, 0.068f * scale), 0, gemColor, gemColor.Darkened(0.20f));
    }

    private static void AddMarsCopperTerraceSlabs(
        SurfaceTool glbShaded,
        Vector3 pos,
        uint hash,
        Color rockBase,
        Color copperOre,
        Color patinaColor,
        float scale)
    {
        ResetTriplanarPropAttributes(glbShaded);
        // Copper: stepped flat-topped metallic strata slabs with subtle oxidized verdigris seam.
        HexMeshBuilder.AddBox(glbShaded, pos + new Vector3(0.0f, 0.045f * scale, 0.0f), new Vector3(0.32f * scale, 0.09f * scale, 0.24f * scale), rockBase, rockBase.Darkened(0.24f));
        HexMeshBuilder.AddBox(glbShaded, pos + new Vector3(-0.04f * scale, 0.115f * scale, 0.02f * scale), new Vector3(0.20f * scale, 0.07f * scale, 0.16f * scale), copperOre, rockBase);
        HexMeshBuilder.AddBox(glbShaded, pos + new Vector3(0.06f * scale, 0.105f * scale, -0.04f * scale), new Vector3(0.11f * scale, 0.05f * scale, 0.10f * scale), patinaColor, copperOre);
        _ = hash;
    }
}
