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
    NordicWildlifeStag = 54,
    NordicWildlifeWolf = 55,
    NordicWildlifeBear = 56,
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
                BuildCrystalCathedralPrototype(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.CrystalOutcrop:
                BuildCrystalOutcropPrototype(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.BasaltPillarCluster:
                BuildBasaltPillarClusterPrototype(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.ObsidianCalderaVent:
                BuildObsidianCalderaVentPrototype(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.BioMushroomGrove:
                BuildBioMushroomGrovePrototype(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.BioCoralSpire:
                BuildBioCoralSpirePrototype(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.CryoIceArch:
                BuildCryoIceArchPrototype(shaded, emissive);
                hasEmissive = true;
                break;
            case BiomeClusterKind.CryoIceSpireCluster:
                BuildCryoIceSpireClusterPrototype(shaded, emissive);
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

    private static void BuildCrystalCathedralPrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color baseStone = new(0.46f, 0.38f, 0.52f);
        Color baseDark = new(0.28f, 0.22f, 0.34f);
        Color crystalMain = new(0.88f, 0.84f, 0.98f);
        Color crystalSide = new(0.68f, 0.62f, 0.84f);
        Color glowBright = new(1.00f, 0.92f, 1.00f);

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.02f, 0.0f), 0.38f, 0.28f, 0.12f, 7, baseStone, baseDark);

        // Towering central crystal spire + 6 angled flanking faceted crystal shards
        AddFacetedCrystalSpire(shaded, Vector3.Zero, Vector3.Up, baseRadius: 0.17f, height: 1.28f, sides: 6, crystalMain, crystalSide);
        ReadOnlySpan<(float Ox, float Oz, float TiltX, float TiltZ, float R, float H)> shards =
        [
            (0.18f, 0.06f, 0.28f, -0.14f, 0.110f, 0.84f),
            (-0.17f, 0.10f, -0.25f, -0.18f, 0.100f, 0.74f),
            (0.04f, -0.19f, 0.08f, 0.30f, 0.105f, 0.78f),
            (-0.14f, -0.13f, -0.22f, 0.24f, 0.086f, 0.58f),
            (0.14f, -0.14f, 0.20f, 0.22f, 0.082f, 0.54f),
            (0.02f, 0.21f, -0.06f, -0.28f, 0.092f, 0.64f),
        ];
        foreach ((float ox, float oz, float tx, float tz, float r, float h) in shards)
        {
            Vector3 dir = new Vector3(tx, 1.0f, tz).Normalized();
            AddFacetedCrystalSpire(shaded, new Vector3(ox, 0.04f, oz), dir, r, h, 5, crystalMain, crystalSide);
        }

        // Emissive inner heart + base energy collar + 3 hovering crystal shards
        AddFacetedCrystalSpire(emissive, new Vector3(0.0f, 0.12f, 0.0f), Vector3.Up, 0.090f, 0.92f, 6, glowBright, crystalSide);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.24f, 0.36f, 0.028f, 8, glowBright with { A = 0.85f });
        AddFloatingCrystalDiamond(emissive, new Vector3(0.22f, 1.14f, -0.10f), 0.068f, 0.20f, glowBright);
        AddFloatingCrystalDiamond(emissive, new Vector3(-0.20f, 1.02f, 0.14f), 0.056f, 0.17f, glowBright);
        AddFloatingCrystalDiamond(emissive, new Vector3(0.02f, 1.38f, 0.04f), 0.048f, 0.15f, glowBright);
    }

    private static void BuildCrystalOutcropPrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color baseStone = new(0.50f, 0.42f, 0.54f);
        Color baseDark = new(0.30f, 0.24f, 0.36f);
        Color crystalMain = new(0.92f, 0.88f, 1.00f);
        Color crystalSide = new(0.72f, 0.66f, 0.86f);
        Color glowBright = new(1.00f, 0.94f, 1.00f);

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.02f, 0.0f), 0.28f, 0.20f, 0.09f, 6, baseStone, baseDark);
        AddFacetedCrystalSpire(shaded, Vector3.Zero, new Vector3(0.10f, 1.0f, -0.05f).Normalized(), 0.11f, 0.66f, 6, crystalMain, crystalSide);
        AddFacetedCrystalSpire(shaded, new Vector3(0.14f, 0.02f, 0.08f), new Vector3(0.32f, 1.0f, 0.16f).Normalized(), 0.082f, 0.46f, 5, crystalMain, crystalSide);
        AddFacetedCrystalSpire(shaded, new Vector3(-0.12f, 0.02f, 0.10f), new Vector3(-0.28f, 1.0f, 0.22f).Normalized(), 0.078f, 0.42f, 5, crystalSide, baseStone);
        AddFacetedCrystalSpire(shaded, new Vector3(-0.04f, 0.02f, -0.13f), new Vector3(-0.12f, 1.0f, -0.32f).Normalized(), 0.070f, 0.36f, 5, crystalMain, crystalSide);

        AddFacetedCrystalSpire(emissive, new Vector3(0.0f, 0.06f, 0.0f), Vector3.Up, 0.058f, 0.48f, 5, glowBright, crystalSide);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.16f, 0.25f, 0.024f, 6, glowBright with { A = 0.80f });
    }

    private static void BuildBasaltPillarClusterPrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color basaltTop = new(0.86f, 0.84f, 0.88f);
        Color basaltSide = new(0.56f, 0.52f, 0.56f);
        Color magmaGlow = new(1.00f, 0.92f, 0.72f);

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.02f, 0.0f), 0.42f, 0.34f, 0.08f, 7, basaltSide, basaltSide);

        ReadOnlySpan<(float Ox, float Oz, float R, float H)> columns =
        [
            (0.00f, 0.00f, 0.145f, 1.02f),
            (-0.18f, -0.08f, 0.125f, 0.74f),
            (0.17f, -0.10f, 0.115f, 0.66f),
            (-0.12f, 0.17f, 0.125f, 0.56f),
            (0.16f, 0.15f, 0.110f, 0.48f),
            (0.02f, -0.22f, 0.098f, 0.40f),
            (-0.24f, 0.08f, 0.092f, 0.34f),
        ];
        foreach ((float ox, float oz, float r, float h) in columns)
        {
            HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(ox, 0.02f, oz), r, r * 0.90f, h, 6, basaltTop, basaltSide);
        }

        // Glowing magma fissure ring + molten seam pools at base of basalt columns
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.24f, 0.36f, 0.028f, 7, magmaGlow);
        HexMeshBuilder.AddRibbonSegment(emissive, new Vector3(-0.28f, 0.032f, 0.04f), new Vector3(0.28f, 0.032f, -0.06f), 0.052f, 0.022f, magmaGlow, magmaGlow);
    }

    private static void BuildObsidianCalderaVentPrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color obsidianTop = new(0.84f, 0.78f, 0.80f);
        Color obsidianDark = new(0.46f, 0.42f, 0.44f);
        Color lavaCore = new(1.00f, 0.94f, 0.82f);

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.02f, 0.0f), 0.48f, 0.38f, 0.12f, 7, obsidianTop, obsidianDark);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, 0.09f, 0.0f), 0.40f, 0.18f, 0.64f, 7, obsidianTop, obsidianDark);
        HexMeshBuilder.AddCone(shaded, new Vector3(-0.28f, 0.04f, 0.18f), 0.14f, 0.38f, 5, obsidianDark);
        HexMeshBuilder.AddCone(shaded, new Vector3(0.26f, 0.04f, -0.20f), 0.12f, 0.32f, 5, obsidianTop);
        // Sculpted rising volcanic ash plume above caldera crater
        HexMeshBuilder.AddFacetedCloudSphere(shaded, new Vector3(0.02f, 0.90f, -0.02f), new Vector3(0.13f, 0.09f, 0.13f), 1, obsidianDark, obsidianDark);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, new Vector3(-0.04f, 1.06f, 0.04f), new Vector3(0.17f, 0.11f, 0.17f), 1, obsidianTop, obsidianDark);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, new Vector3(0.05f, 1.24f, -0.03f), new Vector3(0.20f, 0.12f, 0.20f), 1, obsidianDark, obsidianDark);

        HexMeshBuilder.AddFlatDisc(emissive, Vector3.Zero, 0.17f, 0.735f, 7, lavaCore);
        HexMeshBuilder.AddRibbonSegment(emissive, new Vector3(0.08f, 0.71f, 0.08f), new Vector3(0.32f, 0.04f, 0.26f), 0.058f, 0.024f, lavaCore, lavaCore);
        HexMeshBuilder.AddRibbonSegment(emissive, new Vector3(-0.10f, 0.71f, -0.06f), new Vector3(-0.30f, 0.04f, -0.24f), 0.048f, 0.020f, lavaCore, lavaCore);
        AddFloatingCrystalDiamond(emissive, new Vector3(0.02f, 0.86f, 0.01f), 0.045f, 0.11f, lavaCore);
    }

    private static void BuildBioMushroomGrovePrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color stemLight = new(0.84f, 0.96f, 0.90f);
        Color stemShade = new(0.56f, 0.74f, 0.70f);
        Color capBright = new(1.00f, 1.00f, 0.98f);
        Color capShade = new(0.66f, 0.78f, 0.74f);
        Color glowBright = new(1.00f, 0.98f, 0.98f);

        ReadOnlySpan<(float Ox, float Oz, float LeanX, float LeanZ, float H, float CapR)> shrooms =
        [
            (0.00f, 0.00f, 0.05f, -0.03f, 0.88f, 0.34f),
            (-0.22f, 0.14f, -0.06f, 0.04f, 0.56f, 0.22f),
            (0.21f, -0.12f, 0.05f, -0.04f, 0.46f, 0.19f),
        ];

        foreach ((float ox, float oz, float lx, float lz, float h, float capR) in shrooms)
        {
            Vector3 p0 = new(ox, -0.02f, oz);
            Vector3 pMid = new(ox + (lx * 0.45f), h * 0.48f, oz + (lz * 0.45f));
            Vector3 pTop = new(ox + lx, h, oz + lz);
            HexMeshBuilder.AddTaperedFrustum(shaded, p0, capR * 0.24f, capR * 0.16f, h * 0.52f, 6, stemLight, stemShade);
            HexMeshBuilder.AddTaperedFrustum(shaded, pMid, capR * 0.16f, capR * 0.20f, h * 0.54f, 6, stemLight, stemShade);

            // Broad umbrella mushroom dome + hanging spore tendrils
            HexMeshBuilder.AddFacetedCloudSphere(shaded, pTop + new Vector3(0.0f, capR * 0.18f, 0.0f), new Vector3(capR, capR * 0.48f, capR), 1, capBright, capShade);

            // Bioluminescent underside gill disc + glowing rim ring
            HexMeshBuilder.AddFlatDisc(emissive, pTop, capR * 0.88f, pTop.Y - 0.005f, 8, glowBright);
            HexMeshBuilder.AddFlatRing(emissive, pTop, capR * 0.84f, capR * 0.98f, pTop.Y + 0.015f, 8, glowBright);
        }

        // Secondary upper tier cap + hanging spore filaments + floating bioluminescent motes
        Vector3 upperTier = new(0.06f, 1.06f, -0.04f);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.05f, 0.86f, -0.03f), 0.045f, 0.032f, 0.20f, 6, stemLight, stemShade);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, upperTier, new Vector3(0.20f, 0.095f, 0.20f), 1, capBright, capShade);
        HexMeshBuilder.AddFlatRing(emissive, upperTier, 0.15f, 0.19f, upperTier.Y - 0.01f, 8, glowBright);
        HexMeshBuilder.AddBox(emissive, new Vector3(-0.18f, 0.70f, 0.10f), new Vector3(0.016f, 0.22f, 0.016f), glowBright, glowBright);
        HexMeshBuilder.AddBox(emissive, new Vector3(0.20f, 0.72f, -0.14f), new Vector3(0.016f, 0.20f, 0.016f), glowBright, glowBright);
        AddFloatingCrystalDiamond(emissive, new Vector3(-0.14f, 1.16f, 0.16f), 0.038f, 0.08f, glowBright);
        AddFloatingCrystalDiamond(emissive, new Vector3(0.18f, 1.08f, 0.12f), 0.034f, 0.07f, glowBright);
        AddFloatingCrystalDiamond(emissive, new Vector3(0.02f, 1.26f, -0.10f), 0.032f, 0.07f, glowBright);
    }

    private static void BuildBioCoralSpirePrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color padShade = new(0.58f, 0.74f, 0.70f);
        Color tubeBright = new(0.96f, 0.98f, 0.96f);
        Color glowBright = new(1.00f, 1.00f, 0.98f);

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.02f, 0.0f), 0.30f, 0.22f, 0.08f, 7, tubeBright, padShade);
        ReadOnlySpan<(float Ox, float Oz, float TiltX, float TiltZ, float R0, float R1, float H)> tubes =
        [
            (0.00f, 0.00f, 0.04f, 0.02f, 0.082f, 0.132f, 0.90f),
            (-0.15f, 0.08f, -0.24f, 0.14f, 0.065f, 0.104f, 0.64f),
            (0.14f, -0.10f, 0.22f, -0.18f, 0.060f, 0.098f, 0.58f),
            (0.08f, 0.14f, 0.12f, 0.24f, 0.054f, 0.086f, 0.46f),
        ];
        foreach ((float ox, float oz, float tx, float tz, float r0, float r1, float h) in tubes)
        {
            Vector3 dir = new Vector3(tx, 1.0f, tz).Normalized();
            Vector3 baseP = new(ox, 0.04f, oz);
            Vector3 topP = baseP + (dir * h);
            AddOrientedTaperedPrism(shaded, baseP, topP, r0, r1, 6, tubeBright, padShade);
            HexMeshBuilder.AddFlatDisc(emissive, topP, r1 * 0.85f, topP.Y + 0.008f, 6, glowBright);
        }
    }

    private static void BuildCryoIceArchPrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color iceBright = new(0.96f, 0.99f, 1.00f);
        Color iceDeep = new(0.64f, 0.82f, 0.94f);
        Color cryoGlow = new(0.84f, 0.96f, 1.00f);

        // Two angled glacial arch legs meeting at a tall sculpted keystone + side ice spires
        AddOrientedTaperedPrism(shaded, new Vector3(-0.38f, -0.02f, 0.0f), new Vector3(-0.19f, 0.68f, 0.0f), 0.18f, 0.14f, 6, iceBright, iceDeep);
        AddOrientedTaperedPrism(shaded, new Vector3(-0.20f, 0.66f, 0.0f), new Vector3(0.02f, 0.88f, 0.0f), 0.14f, 0.12f, 6, iceBright, iceDeep);
        AddOrientedTaperedPrism(shaded, new Vector3(0.38f, -0.02f, 0.0f), new Vector3(0.19f, 0.68f, 0.0f), 0.18f, 0.14f, 6, iceBright, iceDeep);
        AddOrientedTaperedPrism(shaded, new Vector3(0.20f, 0.66f, 0.0f), new Vector3(-0.02f, 0.88f, 0.0f), 0.14f, 0.12f, 6, iceBright, iceDeep);
        AddFacetedCrystalSpire(shaded, new Vector3(-0.42f, 0.0f, 0.14f), new Vector3(-0.20f, 1.0f, 0.12f).Normalized(), 0.095f, 0.58f, 5, iceBright, iceDeep);
        AddFacetedCrystalSpire(shaded, new Vector3(0.40f, 0.0f, -0.14f), new Vector3(0.22f, 1.0f, -0.12f).Normalized(), 0.090f, 0.54f, 5, iceBright, iceDeep);

        // Glowing sapphire cryo-rift pool beneath the arch
        HexMeshBuilder.AddFlatDisc(emissive, new Vector3(0.0f, 0.0f, 0.0f), 0.26f, 0.024f, 8, cryoGlow);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.24f, 0.34f, 0.028f, 8, cryoGlow with { A = 0.72f });
    }

    private static void BuildCryoIceSpireClusterPrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color iceBright = new(0.98f, 0.99f, 1.00f);
        Color iceDeep = new(0.62f, 0.80f, 0.94f);
        Color cryoGlow = new(0.86f, 0.97f, 1.00f);

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.02f, 0.0f), 0.36f, 0.25f, 0.12f, 6, iceBright, iceDeep);
        AddFacetedCrystalSpire(shaded, Vector3.Zero, new Vector3(0.06f, 1.0f, -0.04f).Normalized(), 0.145f, 1.12f, 5, iceBright, iceDeep);
        AddFacetedCrystalSpire(shaded, new Vector3(-0.16f, 0.02f, 0.10f), new Vector3(-0.26f, 1.0f, 0.18f).Normalized(), 0.100f, 0.72f, 5, iceBright, iceDeep);
        AddFacetedCrystalSpire(shaded, new Vector3(0.17f, 0.02f, -0.08f), new Vector3(0.28f, 1.0f, -0.14f).Normalized(), 0.094f, 0.64f, 4, iceBright, iceDeep);
        AddFacetedCrystalSpire(shaded, new Vector3(0.06f, 0.02f, 0.18f), new Vector3(0.10f, 1.0f, 0.30f).Normalized(), 0.078f, 0.48f, 4, iceDeep, iceBright);

        // Cryo geyser vent + rising frozen mist crystals
        HexMeshBuilder.AddFlatDisc(emissive, new Vector3(-0.12f, 0.0f, -0.14f), 0.12f, 0.102f, 6, cryoGlow);
        AddFloatingCrystalDiamond(emissive, new Vector3(-0.10f, 0.46f, -0.12f), 0.052f, 0.14f, cryoGlow);
        AddFloatingCrystalDiamond(emissive, new Vector3(-0.08f, 0.72f, -0.10f), 0.042f, 0.11f, cryoGlow);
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
