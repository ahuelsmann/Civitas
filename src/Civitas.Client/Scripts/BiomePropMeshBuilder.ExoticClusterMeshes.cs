using Godot;

namespace Civitas.Client;

internal enum BiomeClusterKind
{
    CrystalCathedral = 0,
    CrystalOutcrop = 1,
    BasaltPillarCluster = 2,
    ObsidianCalderaVent = 3,
    BioMushroomGrove = 4,
    BioCoralSpire = 5,
    CryoIceArch = 6,
    CryoIceSpireCluster = 7,
    TerrestrialBoulderOutcrop = 8,
    AncientStoneMonolith = 9,
    WoodenWindmill = 10,
    GrasslandFloweringGrove = 11,
    DesertSandstoneMesa = 12,
    DesertRockArch = 13,
    DesertObeliskRuins = 14,
    DesertCactusCluster = 15,
    OasisPalmGrove = 16,
    MountainJaggedPeakCluster = 17,
    MountainWaterfall = 18,
    TundraBorealPines = 19,
    CoastalSeaStack = 20,
    CoastalLighthouse = 21,
    CoralReefAtoll = 22,
    DesertSandstoneTwinSpire = 23,
    DesertSandstoneHogback = 24,
    DesertRuinsColumns = 25,
    DesertCactusClump = 26,
    DesertScrubScatter = 27,
    OasisReedsScatter = 28,
    GrasslandOakBroad1 = 29,
    GrasslandOakBroad2 = 30,
    GrasslandBirchOlive = 31,
    GrasslandCypress = 32,
    SavannaAcacia = 33,
    StoneAgeCampfire = 34,
    StoneAgeHut = 35,
    StoneAgeTent = 36,
    AntiqueTempleRuins = 37,
    AntiqueBrokenColumns = 38,
    GrasslandBushScatter1 = 39,
    GrasslandBushScatter2 = 40,
    GrassTuftScatter = 41,
    WildflowerPatchScatter = 42,
    FallenLogScatter = 43,
    MountainTwinPeak = 44,
    MountainHornSpire = 45,
    MountainCliffRidge = 46,
    TerrestrialBoulderSlab = 47,
    TerrestrialBoulderErratic = 48,
    StoneAgeStoneCircle = 49,
    StoneAgeDolmen = 50,
    AlpinePine = 51,
    ScreePebbleScatter = 52,
    ForestFernScatter = 53,
}

internal static partial class BiomePropMeshBuilder
{
    private readonly record struct ClusterPrototypePair(ArrayMesh ShadedMesh, ArrayMesh? EmissiveMesh);

    private static ClusterPrototypePair BuildClusterPrototype(BiomeClusterKind kind)
    {
        if (TryGetFoliageCardPrototype(kind, out ClusterPrototypePair cardPair))
        {
            return cardPair;
        }

        if (TryGetGlbClusterPrototype(kind, out ClusterPrototypePair glbPair))
        {
            return glbPair;
        }

        using var shaded = new SurfaceTool();
        shaded.Begin(Mesh.PrimitiveType.Triangles);

        using var emissive = new SurfaceTool();
        emissive.Begin(Mesh.PrimitiveType.Triangles);
        bool hasEmissive = false;

        switch (kind)
        {
            case BiomeClusterKind.CrystalCathedral:
                BuildCrystalCathedralSculpt(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.CrystalOutcrop:
                BuildCrystalOutcropSculpt(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.BasaltPillarCluster:
                BuildBasaltPillarClusterSculpt(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.ObsidianCalderaVent:
                BuildObsidianCalderaVentSculpt(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.BioMushroomGrove:
                BuildBioMushroomGroveSculpt(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.BioCoralSpire:
                BuildBioCoralSpireSculpt(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.CryoIceArch:
                BuildCryoIceArchSculpt(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.CryoIceSpireCluster:
                BuildCryoIceSpireClusterSculpt(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.TerrestrialBoulderOutcrop:
            case BiomeClusterKind.TerrestrialBoulderSlab:
            case BiomeClusterKind.TerrestrialBoulderErratic:
            case BiomeClusterKind.ScreePebbleScatter:
                BuildTerrestrialBoulderOutcropPrototype(shaded);
                break;
            case BiomeClusterKind.AncientStoneMonolith:
            case BiomeClusterKind.StoneAgeStoneCircle:
            case BiomeClusterKind.StoneAgeDolmen:
            case BiomeClusterKind.AntiqueTempleRuins:
            case BiomeClusterKind.AntiqueBrokenColumns:
            case BiomeClusterKind.DesertRuinsColumns:
                BuildAncientStoneMonolithPrototype(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.WoodenWindmill:
                BuildWoodenWindmillPrototype(shaded);
                break;
            case BiomeClusterKind.GrasslandFloweringGrove:
            case BiomeClusterKind.GrasslandOakBroad1:
            case BiomeClusterKind.GrasslandOakBroad2:
            case BiomeClusterKind.GrasslandBirchOlive:
            case BiomeClusterKind.GrasslandCypress:
            case BiomeClusterKind.SavannaAcacia:
            case BiomeClusterKind.GrasslandBushScatter1:
            case BiomeClusterKind.GrasslandBushScatter2:
            case BiomeClusterKind.GrassTuftScatter:
            case BiomeClusterKind.WildflowerPatchScatter:
            case BiomeClusterKind.FallenLogScatter:
            case BiomeClusterKind.ForestFernScatter:
            case BiomeClusterKind.StoneAgeHut:
            case BiomeClusterKind.StoneAgeTent:
            case BiomeClusterKind.StoneAgeCampfire:
                BuildGrasslandFloweringGrovePrototype(shaded);
                break;
            case BiomeClusterKind.DesertSandstoneMesa:
            case BiomeClusterKind.DesertSandstoneTwinSpire:
            case BiomeClusterKind.DesertSandstoneHogback:
                BuildDesertSandstoneMesaPrototype(shaded);
                break;
            case BiomeClusterKind.DesertRockArch:
                BuildDesertRockArchPrototype(shaded);
                break;
            case BiomeClusterKind.DesertObeliskRuins:
                BuildDesertObeliskRuinsPrototype(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.DesertCactusCluster:
            case BiomeClusterKind.DesertCactusClump:
            case BiomeClusterKind.DesertScrubScatter:
            case BiomeClusterKind.OasisReedsScatter:
                BuildDesertCactusClusterPrototype(shaded);
                break;
            case BiomeClusterKind.OasisPalmGrove:
                BuildOasisPalmGrovePrototype(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.MountainJaggedPeakCluster:
            case BiomeClusterKind.MountainTwinPeak:
            case BiomeClusterKind.MountainHornSpire:
            case BiomeClusterKind.MountainCliffRidge:
                BuildMountainJaggedPeakClusterPrototype(shaded);
                break;
            case BiomeClusterKind.MountainWaterfall:
                BuildMountainWaterfallPrototype(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.TundraBorealPines:
            case BiomeClusterKind.AlpinePine:
                BuildTundraBorealPinesPrototype(shaded);
                break;
            case BiomeClusterKind.CoastalSeaStack:
                BuildCoastalSeaStackPrototype(shaded);
                break;
            case BiomeClusterKind.CoastalLighthouse:
                BuildCoastalLighthousePrototype(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.CoralReefAtoll:
                BuildCoralReefAtollPrototype(shaded, emissive);
                hasEmissive = true;
                break;
        }

        return new ClusterPrototypePair(
            shaded.Commit(),
            hasEmissive ? emissive.Commit() : null);
    }

    private static void BuildTerrestrialBoulderOutcropPrototype(SurfaceTool shaded)
    {
        Color rockLight = new(0.94f, 0.92f, 0.88f);
        Color rockDark = new(0.62f, 0.60f, 0.58f);

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.04f, -0.02f, -0.03f), 0.24f, 0.12f, 0.28f, 6, rockLight, rockDark);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.16f, -0.02f, 0.09f), 0.17f, 0.09f, 0.20f, 5, rockLight, rockDark);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.18f, -0.02f, 0.14f), 0.14f, 0.07f, 0.15f, 5, rockDark, rockDark);
        HexMeshBuilder.AddCone(shaded, new Vector3(0.06f, 0.16f, -0.08f), 0.12f, 0.24f, 5, rockLight);
    }

    private static void BuildAncientStoneMonolithPrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color stoneLight = new(0.95f, 0.92f, 0.86f);
        Color stoneDark = new(0.68f, 0.64f, 0.58f);
        Color runeGlow = new(0.55f, 0.95f, 1.00f);

        // Organically grounded megalithic trilithon (no flat hex pedestal slab underneath).
        HexMeshBuilder.AddBox(shaded, new Vector3(-0.16f, 0.30f, 0.0f), new Vector3(0.115f, 0.64f, 0.125f), stoneLight, stoneDark);
        HexMeshBuilder.AddBox(shaded, new Vector3(0.16f, 0.30f, 0.0f), new Vector3(0.115f, 0.64f, 0.125f), stoneLight, stoneDark);
        HexMeshBuilder.AddBox(shaded, new Vector3(0.0f, 0.64f, 0.0f), new Vector3(0.48f, 0.10f, 0.16f), stoneLight, stoneDark);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, new Vector3(-0.28f, 0.05f, 0.14f), new Vector3(0.10f, 0.07f, 0.09f), 1, stoneLight, stoneDark);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, new Vector3(0.26f, 0.04f, -0.12f), new Vector3(0.08f, 0.06f, 0.08f), 1, stoneDark, stoneDark);
        HexMeshBuilder.AddBox(emissive, new Vector3(0.0f, 0.32f, 0.06f), new Vector3(0.085f, 0.24f, 0.04f), runeGlow, runeGlow);
    }

    private static void AddFacetedCrystalSpire(
        SurfaceTool surf,
        Vector3 basePos,
        Vector3 axisDir,
        float baseRadius,
        float height,
        int sides,
        Color tipColor,
        Color baseColor)
    {
        Vector3 midPos = basePos + (axisDir * (height * 0.72f));
        Vector3 tipPos = basePos + (axisDir * height);
        AddOrientedTaperedPrism(surf, basePos, midPos, baseRadius, baseRadius * 0.76f, sides, baseColor, baseColor);
        AddOrientedTaperedPrism(surf, midPos, tipPos, baseRadius * 0.76f, 0.002f, sides, tipColor, tipColor);
    }

    private static void AddFloatingCrystalDiamond(
        SurfaceTool surf,
        Vector3 center,
        float radius,
        float halfHeight,
        Color color)
    {
        Vector3 top = center + new Vector3(0.0f, halfHeight, 0.0f);
        Vector3 bot = center - new Vector3(0.0f, halfHeight, 0.0f);
        AddOrientedTaperedPrism(surf, center, top, radius, 0.002f, 5, color, color);
        AddOrientedTaperedPrism(surf, center, bot, radius, 0.002f, 5, color, color);
    }

    private static void AddOrientedTaperedPrism(
        SurfaceTool surf,
        Vector3 p0,
        Vector3 p1,
        float r0,
        float r1,
        int sides,
        Color topColor,
        Color bottomColor)
    {
        Vector3 axis = p1 - p0;
        if (axis.LengthSquared() < 1e-6f)
        {
            return;
        }

        Vector3 w = axis.Normalized();
        Vector3 refVec = MathF.Abs(w.Y) < 0.92f ? Vector3.Up : Vector3.Right;
        Vector3 u = refVec.Cross(w).Normalized();
        Vector3 v = w.Cross(u);

        Span<Vector3> ring0 = stackalloc Vector3[sides];
        Span<Vector3> ring1 = stackalloc Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float ang = MathF.Tau * i / sides;
            Vector3 radial = (MathF.Cos(ang) * u) + (MathF.Sin(ang) * v);
            ring0[i] = p0 + (radial * r0);
            ring1[i] = p1 + (radial * r1);
        }

        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            if (r1 > 0.005f)
            {
                HexMeshBuilder.AddFlatQuad(surf, ring1[i], ring1[j], ring0[j], ring0[i], topColor.Lerp(bottomColor, 0.45f));
            }
            else
            {
                HexMeshBuilder.AddFlatTriangle(surf, ring0[i], p1, ring0[j], topColor);
            }
        }

        if (r1 > 0.005f)
        {
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                HexMeshBuilder.AddFlatTriangle(surf, p1, ring1[j], ring1[i], topColor);
            }
        }
    }
}
