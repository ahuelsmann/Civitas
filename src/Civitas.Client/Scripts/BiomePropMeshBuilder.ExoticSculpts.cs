using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    private static void BuildCrystalCathedralSculpt(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color rockBase = new(0.32f, 0.24f, 0.40f);
        Color rockDark = new(0.18f, 0.14f, 0.24f);
        Color crystalTip = new(0.94f, 0.90f, 1.00f);
        Color crystalBody = new(0.68f, 0.58f, 0.86f);
        Color glowBright = new(1.00f, 0.92f, 1.00f);

        AddRockyMoundBase(shaded, Vector3.Zero, radius: 0.40f, height: 0.18f, rockBase, rockDark, PropPbrLayer.GraniteRock, seed: 101);
        AddTexturedCrystalSpire(shaded, new Vector3(0.0f, 0.06f, 0.0f), new Vector3(0.04f, 1.0f, -0.02f).Normalized(), 0.165f, 1.30f, 6, crystalTip, crystalBody);

        ReadOnlySpan<(float Ox, float Oz, float TiltX, float TiltZ, float R, float H)> shards =
        [
            (0.19f, 0.06f, 0.30f, -0.14f, 0.112f, 0.88f),
            (-0.18f, 0.11f, -0.26f, -0.18f, 0.104f, 0.78f),
            (0.05f, -0.20f, 0.08f, 0.32f, 0.106f, 0.82f),
            (-0.15f, -0.14f, -0.24f, 0.25f, 0.088f, 0.60f),
            (0.15f, -0.15f, 0.22f, 0.22f, 0.084f, 0.56f),
            (0.02f, 0.22f, -0.08f, -0.30f, 0.094f, 0.66f),
            (-0.26f, -0.02f, -0.38f, 0.06f, 0.068f, 0.44f),
        ];
        foreach ((float ox, float oz, float tx, float tz, float r, float h) in shards)
        {
            Vector3 dir = new Vector3(tx, 1.0f, tz).Normalized();
            AddTexturedCrystalSpire(shaded, new Vector3(ox, 0.05f, oz), dir, r, h, 5, crystalTip, crystalBody);
        }

        AddFacetedCrystalSpire(emissive, new Vector3(0.0f, 0.14f, 0.0f), Vector3.Up, 0.085f, 0.94f, 6, glowBright, crystalBody);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.20f, 0.32f, 0.042f, 8, glowBright with { A = 0.85f });
        AddFloatingCrystalDiamond(emissive, new Vector3(0.22f, 1.16f, -0.10f), 0.064f, 0.19f, glowBright);
        AddFloatingCrystalDiamond(emissive, new Vector3(-0.20f, 1.04f, 0.14f), 0.054f, 0.16f, glowBright);
    }

    private static void BuildCrystalOutcropSculpt(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color rockBase = new(0.36f, 0.28f, 0.42f);
        Color rockDark = new(0.20f, 0.16f, 0.26f);
        Color crystalTip = new(0.95f, 0.90f, 1.00f);
        Color crystalBody = new(0.70f, 0.62f, 0.88f);
        Color glowBright = new(1.00f, 0.94f, 1.00f);

        AddRockyMoundBase(shaded, Vector3.Zero, radius: 0.30f, height: 0.14f, rockBase, rockDark, PropPbrLayer.GraniteRock, seed: 202);
        AddTexturedCrystalSpire(shaded, new Vector3(0.0f, 0.05f, 0.0f), new Vector3(0.10f, 1.0f, -0.06f).Normalized(), 0.108f, 0.70f, 6, crystalTip, crystalBody);
        AddTexturedCrystalSpire(shaded, new Vector3(0.14f, 0.04f, 0.08f), new Vector3(0.32f, 1.0f, 0.16f).Normalized(), 0.082f, 0.48f, 5, crystalTip, crystalBody);
        AddTexturedCrystalSpire(shaded, new Vector3(-0.12f, 0.04f, 0.10f), new Vector3(-0.28f, 1.0f, 0.22f).Normalized(), 0.076f, 0.44f, 5, crystalBody, rockBase);
        AddTexturedCrystalSpire(shaded, new Vector3(-0.04f, 0.04f, -0.13f), new Vector3(-0.12f, 1.0f, -0.34f).Normalized(), 0.068f, 0.38f, 5, crystalTip, crystalBody);

        AddFacetedCrystalSpire(emissive, new Vector3(0.0f, 0.08f, 0.0f), Vector3.Up, 0.054f, 0.50f, 5, glowBright, crystalBody);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.14f, 0.23f, 0.036f, 6, glowBright with { A = 0.78f });
    }

    private static void BuildBasaltPillarClusterSculpt(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color basaltTop = new(0.86f, 0.84f, 0.88f);
        Color basaltSide = new(0.50f, 0.47f, 0.52f);
        Color talusDark = new(0.36f, 0.33f, 0.36f);
        Color magmaGlow = new(1.00f, 0.90f, 0.66f);

        AddRockyMoundBase(shaded, Vector3.Zero, radius: 0.42f, height: 0.14f, basaltSide, talusDark, PropPbrLayer.GraniteRock, seed: 303);

        ReadOnlySpan<(float Ox, float Oz, float Tx, float Tz, float R, float H, float Bevel)> columns =
        [
            (0.00f, 0.00f, 0.04f, -0.02f, 0.142f, 1.06f, 0.08f),
            (-0.18f, -0.08f, -0.10f, -0.04f, 0.122f, 0.78f, 0.06f),
            (0.17f, -0.10f, 0.09f, -0.06f, 0.114f, 0.68f, -0.05f),
            (-0.12f, 0.17f, -0.06f, 0.09f, 0.120f, 0.58f, 0.05f),
            (0.16f, 0.15f, 0.08f, 0.08f, 0.106f, 0.48f, -0.04f),
            (0.02f, -0.22f, 0.02f, -0.12f, 0.094f, 0.42f, 0.04f),
            (-0.24f, 0.08f, -0.12f, 0.05f, 0.088f, 0.34f, -0.03f),
        ];

        foreach ((float ox, float oz, float tx, float tz, float r, float h, float bevel) in columns)
        {
            Vector3 p0 = new(ox, 0.02f, oz);
            Vector3 p1 = new(ox + tx, h, oz + tz);
            AddTexturedColumn(shaded, p0, p1, r, r * 0.88f, sides: 6, bevel, basaltTop, basaltSide, PropPbrLayer.GraniteRock);
        }

        // Glowing magma fissure veins snaking between the fractured basalt columns above the talus mound
        HexMeshBuilder.AddRibbonSegment(emissive, new Vector3(-0.36f, 0.06f, 0.05f), new Vector3(0.02f, 0.135f, -0.02f), 0.048f, 0.026f, magmaGlow, magmaGlow);
        HexMeshBuilder.AddRibbonSegment(emissive, new Vector3(0.02f, 0.135f, -0.02f), new Vector3(0.34f, 0.058f, -0.10f), 0.042f, 0.024f, magmaGlow, magmaGlow);
        HexMeshBuilder.AddRibbonSegment(emissive, new Vector3(-0.04f, 0.130f, 0.02f), new Vector3(-0.18f, 0.055f, 0.34f), 0.036f, 0.022f, magmaGlow, magmaGlow);
    }

    private static void BuildObsidianCalderaVentSculpt(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color obsidianPeak = new(0.74f, 0.68f, 0.72f);
        Color obsidianWall = new(0.42f, 0.38f, 0.42f);
        Color obsidianDark = new(0.24f, 0.21f, 0.24f);
        Color lavaCore = new(1.00f, 0.94f, 0.78f);

        // Jagged rocky volcanic apron + stepped asymmetric caldera hornito (zero stacked spheres!)
        AddRockyMoundBase(shaded, Vector3.Zero, radius: 0.48f, height: 0.16f, obsidianWall, obsidianDark, PropPbrLayer.GraniteRock, seed: 404);
        AddTexturedColumn(shaded, new Vector3(0.0f, 0.06f, 0.0f), new Vector3(0.02f, 0.64f, -0.01f), 0.36f, 0.17f, 7, 0.04f, obsidianPeak, obsidianWall, PropPbrLayer.GraniteRock);
        AddTexturedColumn(shaded, new Vector3(0.02f, 0.56f, -0.01f), new Vector3(0.04f, 0.78f, -0.02f), 0.18f, 0.14f, 7, -0.03f, obsidianPeak, obsidianDark, PropPbrLayer.GraniteRock);

        // Jagged obsidian rim teeth & flanking volcanic buttress ridges
        ReadOnlySpan<(float Ox, float Oz, float Tx, float Tz, float R, float H)> crags =
        [
            (-0.28f, 0.16f, -0.10f, 0.06f, 0.125f, 0.48f),
            (0.26f, -0.18f, 0.09f, -0.08f, 0.115f, 0.44f),
            (-0.18f, -0.24f, -0.06f, -0.10f, 0.105f, 0.38f),
            (0.24f, 0.18f, 0.08f, 0.08f, 0.095f, 0.34f),
        ];
        foreach ((float ox, float oz, float tx, float tz, float r, float h) in crags)
        {
            Vector3 dir = new Vector3(tx, 1.0f, tz).Normalized();
            AddTexturedCrystalSpire(shaded, new Vector3(ox, 0.06f, oz), dir, r, h, 5, obsidianPeak, obsidianDark, PropPbrLayer.GraniteRock);
        }

        // Glowing caldera core & cascading magma rivulets down the flanks
        HexMeshBuilder.AddFlatDisc(emissive, new Vector3(0.04f, 0.0f, -0.02f), 0.125f, 0.808f, 7, lavaCore);
        HexMeshBuilder.AddRibbonSegment(emissive, new Vector3(0.06f, 0.72f, 0.06f), new Vector3(0.20f, 0.34f, 0.16f), 0.048f, 0.022f, lavaCore, lavaCore);
        HexMeshBuilder.AddRibbonSegment(emissive, new Vector3(0.20f, 0.34f, 0.16f), new Vector3(0.36f, 0.06f, 0.28f), 0.056f, 0.024f, lavaCore, lavaCore);
        HexMeshBuilder.AddRibbonSegment(emissive, new Vector3(-0.06f, 0.70f, -0.06f), new Vector3(-0.28f, 0.08f, -0.22f), 0.042f, 0.020f, lavaCore, lavaCore);
    }

    private static void BuildBioMushroomGroveSculpt(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color barkLight = new(0.68f, 0.82f, 0.78f);
        Color barkDark = new(0.38f, 0.52f, 0.50f);
        Color capBright = new(1.00f, 1.00f, 0.98f);
        Color capRim = new(0.70f, 0.84f, 0.80f);
        Color gillDark = new(0.42f, 0.56f, 0.54f);
        Color glowBright = new(1.00f, 0.98f, 0.98f);

        // Organic mossy root mound at base
        AddRockyMoundBase(shaded, Vector3.Zero, radius: 0.30f, height: 0.10f, barkLight, barkDark, PropPbrLayer.MossyBoulder, seed: 505);

        // Primary curved, fluted alien fungal tree + two varied angled companion canopies
        AddOrganicFungalCanopyTree(
            shaded,
            emissive,
            basePos: Vector3.Zero,
            lean: new Vector3(0.08f, 0.0f, -0.04f),
            height: 0.96f,
            trunkRadius: 0.092f,
            capRadius: 0.36f,
            lobeCount: 7,
            barkLight,
            barkDark,
            capBright,
            capRim,
            gillDark,
            glowBright);

        AddOrganicFungalCanopyTree(
            shaded,
            emissive,
            basePos: new Vector3(-0.22f, 0.02f, 0.14f),
            lean: new Vector3(-0.09f, 0.0f, 0.06f),
            height: 0.62f,
            trunkRadius: 0.064f,
            capRadius: 0.24f,
            lobeCount: 6,
            barkLight,
            barkDark,
            capBright,
            capRim,
            gillDark,
            glowBright);

        AddOrganicFungalCanopyTree(
            shaded,
            emissive,
            basePos: new Vector3(0.21f, 0.02f, -0.12f),
            lean: new Vector3(0.08f, 0.0f, -0.06f),
            height: 0.50f,
            trunkRadius: 0.054f,
            capRadius: 0.20f,
            lobeCount: 5,
            barkLight,
            barkDark,
            capBright,
            capRim,
            gillDark,
            glowBright);

        // Side branch shelf-fungi bracket + floating spore motes
        AddScallopedFungalCap(shaded, emissive, new Vector3(0.11f, 0.52f, 0.05f), capRadius: 0.15f, capHeight: 0.08f, lobeCount: 5, capBright, capRim, gillDark, glowBright);
        AddFloatingCrystalDiamond(emissive, new Vector3(-0.16f, 1.14f, 0.16f), 0.036f, 0.075f, glowBright);
        AddFloatingCrystalDiamond(emissive, new Vector3(0.18f, 1.06f, 0.12f), 0.032f, 0.068f, glowBright);
    }

    private static void BuildBioCoralSpireSculpt(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color baseRock = new(0.38f, 0.56f, 0.54f);
        Color baseDark = new(0.22f, 0.36f, 0.36f);
        Color branchBright = new(0.92f, 0.96f, 0.94f);
        Color branchShade = new(0.54f, 0.74f, 0.70f);
        Color polypGlow = new(0.92f, 1.00f, 0.98f);

        AddRockyMoundBase(shaded, Vector3.Zero, radius: 0.36f, height: 0.14f, baseRock, baseDark, PropPbrLayer.MossyBoulder, seed: 606);

        // Curved, bifurcating organic staghorn coral antlers with tapered tips & glowing polyp buds (zero straight cylinder pipes)
        ReadOnlySpan<(float Ox, float Oz, float MidX, float MidZ, float TipX, float TipZ, float R0, float H)> antlers =
        [
            (0.00f, 0.00f, 0.06f, -0.04f, 0.14f, 0.08f, 0.095f, 0.92f),
            (-0.10f, 0.06f, -0.24f, 0.12f, -0.34f, 0.22f, 0.072f, 0.68f),
            (0.10f, -0.08f, 0.24f, -0.14f, 0.32f, -0.24f, 0.068f, 0.62f),
            (0.04f, 0.10f, 0.14f, 0.24f, 0.18f, 0.32f, 0.056f, 0.48f),
        ];

        foreach ((float ox, float oz, float mx, float mz, float tx, float tz, float r0, float h) in antlers)
        {
            Vector3 p0 = new(ox, 0.05f, oz);
            Vector3 p1 = new(mx, h * 0.52f, mz);
            Vector3 p2 = new(tx, h, tz);
            Vector3 fork = new(mx - (ox * 0.5f) - (mz * 0.35f), h * 0.84f, mz + (mx * 0.35f));

            AddTexturedColumn(shaded, p0, p1, r0, r0 * 0.68f, 6, 0.0f, branchBright, branchShade, PropPbrLayer.LushFoliage);
            AddTexturedColumn(shaded, p1, p2, r0 * 0.68f, 0.014f, 6, 0.0f, branchBright, branchShade, PropPbrLayer.LushFoliage);
            AddTexturedColumn(shaded, p1, fork, r0 * 0.52f, 0.012f, 5, 0.0f, branchBright, branchShade, PropPbrLayer.LushFoliage);

            AddFloatingCrystalDiamond(emissive, p2 + new Vector3(0.0f, 0.02f, 0.0f), r0 * 0.42f, r0 * 0.65f, polypGlow);
            AddFloatingCrystalDiamond(emissive, fork + new Vector3(0.0f, 0.02f, 0.0f), r0 * 0.34f, r0 * 0.52f, polypGlow);
        }
    }

    private static void BuildCryoIceArchSculpt(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color moraine = new(0.42f, 0.52f, 0.60f);
        Color moraineDark = new(0.24f, 0.32f, 0.40f);
        Color iceBright = new(0.96f, 0.99f, 1.00f);
        Color iceDeep = new(0.64f, 0.82f, 0.95f);
        Color cryoGlow = new(0.84f, 0.96f, 1.00f);

        AddRockyMoundBase(shaded, new Vector3(-0.38f, 0.0f, 0.0f), 0.22f, 0.12f, moraine, moraineDark, PropPbrLayer.GraniteRock, seed: 707);
        AddRockyMoundBase(shaded, new Vector3(0.38f, 0.0f, 0.0f), 0.22f, 0.12f, moraine, moraineDark, PropPbrLayer.GraniteRock, seed: 708);

        AddTexturedColumn(shaded, new Vector3(-0.38f, 0.02f, 0.0f), new Vector3(-0.20f, 0.68f, 0.0f), 0.17f, 0.135f, 6, 0.02f, iceBright, iceDeep, PropPbrLayer.AntiqueLimestone);
        AddTexturedColumn(shaded, new Vector3(-0.21f, 0.66f, 0.0f), new Vector3(0.02f, 0.90f, 0.0f), 0.135f, 0.115f, 6, 0.02f, iceBright, iceDeep, PropPbrLayer.AntiqueLimestone);
        AddTexturedColumn(shaded, new Vector3(0.38f, 0.02f, 0.0f), new Vector3(0.20f, 0.68f, 0.0f), 0.17f, 0.135f, 6, 0.02f, iceBright, iceDeep, PropPbrLayer.AntiqueLimestone);
        AddTexturedColumn(shaded, new Vector3(0.21f, 0.66f, 0.0f), new Vector3(-0.02f, 0.90f, 0.0f), 0.135f, 0.115f, 6, 0.02f, iceBright, iceDeep, PropPbrLayer.AntiqueLimestone);

        AddTexturedCrystalSpire(shaded, new Vector3(-0.42f, 0.04f, 0.14f), new Vector3(-0.22f, 1.0f, 0.12f).Normalized(), 0.092f, 0.60f, 5, iceBright, iceDeep);
        AddTexturedCrystalSpire(shaded, new Vector3(0.40f, 0.04f, -0.14f), new Vector3(0.24f, 1.0f, -0.12f).Normalized(), 0.088f, 0.56f, 5, iceBright, iceDeep);

        HexMeshBuilder.AddFlatDisc(emissive, Vector3.Zero, 0.25f, 0.026f, 8, cryoGlow);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.23f, 0.34f, 0.030f, 8, cryoGlow with { A = 0.72f });
    }

    private static void BuildCryoIceSpireClusterSculpt(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color moraine = new(0.44f, 0.54f, 0.64f);
        Color moraineDark = new(0.26f, 0.34f, 0.42f);
        Color iceBright = new(0.98f, 0.99f, 1.00f);
        Color iceDeep = new(0.62f, 0.80f, 0.94f);
        Color cryoGlow = new(0.86f, 0.97f, 1.00f);

        AddRockyMoundBase(shaded, Vector3.Zero, radius: 0.36f, height: 0.14f, moraine, moraineDark, PropPbrLayer.GraniteRock, seed: 808);
        AddTexturedCrystalSpire(shaded, new Vector3(0.0f, 0.05f, 0.0f), new Vector3(0.06f, 1.0f, -0.04f).Normalized(), 0.142f, 1.14f, 5, iceBright, iceDeep);
        AddTexturedCrystalSpire(shaded, new Vector3(-0.16f, 0.04f, 0.10f), new Vector3(-0.26f, 1.0f, 0.18f).Normalized(), 0.098f, 0.74f, 5, iceBright, iceDeep);
        AddTexturedCrystalSpire(shaded, new Vector3(0.17f, 0.04f, -0.08f), new Vector3(0.28f, 1.0f, -0.14f).Normalized(), 0.092f, 0.66f, 4, iceBright, iceDeep);
        AddTexturedCrystalSpire(shaded, new Vector3(0.06f, 0.04f, 0.18f), new Vector3(0.10f, 1.0f, 0.30f).Normalized(), 0.076f, 0.50f, 4, iceDeep, iceBright);

        HexMeshBuilder.AddFlatDisc(emissive, new Vector3(-0.12f, 0.0f, -0.14f), 0.12f, 0.104f, 6, cryoGlow);
        AddFloatingCrystalDiamond(emissive, new Vector3(-0.10f, 0.46f, -0.12f), 0.048f, 0.13f, cryoGlow);
    }

    private static void AddOrganicFungalCanopyTree(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 basePos,
        Vector3 lean,
        float height,
        float trunkRadius,
        float capRadius,
        int lobeCount,
        Color barkLight,
        Color barkDark,
        Color capBright,
        Color capRim,
        Color gillDark,
        Color glowBright,
        bool emitPbrAttributes = true)
    {
        // Flared root buttresses gripping the terrain
        for (int b = 0; b < 3; b++)
        {
            float ang = b * (MathF.Tau / 3.0f) + 0.4f;
            Vector3 rootStart = basePos + new Vector3(MathF.Cos(ang) * trunkRadius * 2.1f, -0.02f, MathF.Sin(ang) * trunkRadius * 2.1f);
            Vector3 rootTop = basePos + new Vector3(MathF.Cos(ang) * trunkRadius * 0.45f, height * 0.24f, MathF.Sin(ang) * trunkRadius * 0.45f);
            AddTexturedColumn(shaded, rootStart, rootTop, trunkRadius * 0.48f, trunkRadius * 0.22f, 5, 0.0f, barkLight, barkDark, PropPbrLayer.TreeBark, emitPbrAttributes);
        }

        // 3-segment curved, tapering alien trunk
        Vector3 p0 = basePos + new Vector3(0.0f, -0.02f, 0.0f);
        Vector3 p1 = basePos + (lean * 0.22f) + new Vector3(0.0f, height * 0.34f, 0.0f);
        Vector3 p2 = basePos + (lean * 0.68f) + new Vector3(0.0f, height * 0.68f, 0.0f);
        Vector3 p3 = basePos + lean + new Vector3(0.0f, height, 0.0f);

        AddTexturedColumn(shaded, p0, p1, trunkRadius, trunkRadius * 0.72f, 7, 0.0f, barkLight, barkDark, PropPbrLayer.TreeBark, emitPbrAttributes);
        AddTexturedColumn(shaded, p1, p2, trunkRadius * 0.72f, trunkRadius * 0.56f, 7, 0.0f, barkLight, barkDark, PropPbrLayer.TreeBark, emitPbrAttributes);
        AddTexturedColumn(shaded, p2, p3, trunkRadius * 0.56f, trunkRadius * 0.76f, 7, 0.0f, barkLight, barkDark, PropPbrLayer.TreeBark, emitPbrAttributes);

        AddScallopedFungalCap(shaded, emissive, p3, capRadius, capRadius * 0.42f, lobeCount, capBright, capRim, gillDark, glowBright, emitPbrAttributes);
    }

    private static void AddScallopedFungalCap(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 capCenter,
        float capRadius,
        float capHeight,
        int lobeCount,
        Color capBright,
        Color capRim,
        Color gillDark,
        Color glowBright,
        bool emitPbrAttributes = true)
    {
        const int radialSegs = 14;
        Span<Vector3> midRing = stackalloc Vector3[radialSegs];
        Span<Vector3> outerRing = stackalloc Vector3[radialSegs];

        Vector3 apex = capCenter + new Vector3(0.0f, capHeight, 0.0f);
        Vector3 innerBase = capCenter + new Vector3(0.0f, -0.02f, 0.0f);

        for (int i = 0; i < radialSegs; i++)
        {
            float ang = MathF.Tau * i / radialSegs;
            float ruffle = 1.0f + (0.14f * MathF.Cos(ang * lobeCount));
            float waveY = 0.022f * MathF.Sin(ang * lobeCount);
            float rMid = capRadius * 0.56f * (1.0f + (0.06f * MathF.Cos(ang * lobeCount)));
            float rOut = capRadius * ruffle;

            midRing[i] = capCenter + new Vector3(MathF.Cos(ang) * rMid, capHeight * 0.62f + (waveY * 0.4f), MathF.Sin(ang) * rMid);
            outerRing[i] = capCenter + new Vector3(MathF.Cos(ang) * rOut, waveY, MathF.Sin(ang) * rOut);
        }

        for (int i = 0; i < radialSegs; i++)
        {
            int j = (i + 1) % radialSegs;
            float u0 = i / (float)radialSegs;
            float u1 = (i + 1) / (float)radialSegs;

            EmitTexturedTriangle(shaded, apex, midRing[i], midRing[j], new Vector2(0.5f, 0.0f), new Vector2(u0, 0.45f), new Vector2(u1, 0.45f), capBright, PropPbrLayer.LushFoliage, emitPbrAttributes);
            EmitTexturedQuad(shaded, midRing[i], outerRing[i], outerRing[j], midRing[j], new Vector2(u0, 0.45f), new Vector2(u0, 0.95f), new Vector2(u1, 0.95f), new Vector2(u1, 0.45f), capRim, PropPbrLayer.LushFoliage, emitPbrAttributes);
            // Underside gill cavity (clockwise looking from below)
            EmitTexturedTriangle(shaded, innerBase, outerRing[j], outerRing[i], new Vector2(0.5f, 0.0f), new Vector2(u1, 0.9f), new Vector2(u0, 0.9f), gillDark, PropPbrLayer.TreeBark, emitPbrAttributes);
        }

        HexMeshBuilder.AddFlatRing(emissive, capCenter, capRadius * 0.72f, capRadius * 0.92f, capCenter.Y - 0.008f, 10, glowBright);
    }

    private static void AddRockyMoundBase(
        SurfaceTool surf,
        Vector3 center,
        float radius,
        float height,
        Color topColor,
        Color sideColor,
        PropPbrLayer layer,
        int seed)
    {
        const int sides = 7;
        Span<Vector3> baseRing = stackalloc Vector3[sides];
        Span<Vector3> topRing = stackalloc Vector3[sides];
        Vector3 peak = center + new Vector3(0.0f, height, 0.0f);

        for (int i = 0; i < sides; i++)
        {
            uint h = NextHash(unchecked((uint)(seed + (i * 977))));
            float jitterR = 0.80f + ((h & 0x1Fu) / 31.0f * 0.40f);
            float jitterH = 0.72f + (((h >> 6) & 0x1Fu) / 31.0f * 0.48f);
            float ang = MathF.Tau * i / sides;
            baseRing[i] = center + new Vector3(MathF.Cos(ang) * radius * jitterR, -0.03f, MathF.Sin(ang) * radius * jitterR);
            topRing[i] = center + new Vector3(MathF.Cos(ang) * radius * 0.56f * jitterR, height * 0.68f * jitterH, MathF.Sin(ang) * radius * 0.56f * jitterR);
        }

        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            float u0 = i / (float)sides;
            float u1 = (i + 1) / (float)sides;
            EmitTexturedQuad(surf, topRing[j], topRing[i], baseRing[i], baseRing[j], new Vector2(u1, 0.4f), new Vector2(u0, 0.4f), new Vector2(u0, 1.0f), new Vector2(u1, 1.0f), sideColor, layer);
            EmitTexturedTriangle(surf, peak, topRing[i], topRing[j], new Vector2(0.5f, 0.0f), new Vector2(u0, 0.4f), new Vector2(u1, 0.4f), topColor, layer);
        }
    }

    private static void AddTexturedCrystalSpire(
        SurfaceTool surf,
        Vector3 basePos,
        Vector3 axisDir,
        float baseRadius,
        float height,
        int sides,
        Color tipColor,
        Color baseColor,
        PropPbrLayer layer = PropPbrLayer.AntiqueLimestone,
        bool emitPbrAttributes = true)
    {
        Vector3 midPos = basePos + (axisDir * (height * 0.72f));
        Vector3 tipPos = basePos + (axisDir * height);
        AddTexturedColumn(surf, basePos, midPos, baseRadius, baseRadius * 0.76f, sides, 0.0f, baseColor, baseColor, layer, emitPbrAttributes);
        AddTexturedColumn(surf, midPos, tipPos, baseRadius * 0.76f, 0.002f, sides, 0.0f, tipColor, tipColor, layer, emitPbrAttributes);
    }

    private static void AddTexturedColumn(
        SurfaceTool surf,
        Vector3 p0,
        Vector3 p1,
        float r0,
        float r1,
        int sides,
        float topSlopeBevel,
        Color topColor,
        Color sideColor,
        PropPbrLayer layer,
        bool emitPbrAttributes = true)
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
            float cos = MathF.Cos(ang);
            float sin = MathF.Sin(ang);
            Vector3 radial = (cos * u) + (sin * v);
            ring0[i] = p0 + (radial * r0);
            ring1[i] = p1 + (radial * r1) + (w * (cos * topSlopeBevel));
        }

        Color midSide = topColor.Lerp(sideColor, 0.58f);
        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            float u0 = i / (float)sides;
            float u1 = (i + 1) / (float)sides;
            if (r1 > 0.005f)
            {
                EmitTexturedQuad(surf, ring1[i], ring1[j], ring0[j], ring0[i], new Vector2(u0, 0.0f), new Vector2(u1, 0.0f), new Vector2(u1, 1.0f), new Vector2(u0, 1.0f), midSide, layer, emitPbrAttributes);
            }
            else
            {
                EmitTexturedTriangle(surf, ring0[i], p1, ring0[j], new Vector2(u0, 1.0f), new Vector2(0.5f, 0.0f), new Vector2(u1, 1.0f), topColor, layer, emitPbrAttributes);
            }
        }

        if (r1 > 0.005f)
        {
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                float a0 = MathF.Tau * i / sides;
                float a1 = MathF.Tau * j / sides;
                EmitTexturedTriangle(
                    surf,
                    p1,
                    ring1[j],
                    ring1[i],
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f + (MathF.Cos(a1) * 0.4f), 0.5f + (MathF.Sin(a1) * 0.4f)),
                    new Vector2(0.5f + (MathF.Cos(a0) * 0.4f), 0.5f + (MathF.Sin(a0) * 0.4f)),
                    topColor,
                    layer,
                    emitPbrAttributes);
            }
        }
    }

    private static void EmitTexturedQuad(
        SurfaceTool surf,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        Vector3 v3,
        Vector2 uv0,
        Vector2 uv1,
        Vector2 uv2,
        Vector2 uv3,
        Color color,
        PropPbrLayer layer,
        bool emitPbrAttributes = true)
    {
        EmitTexturedTriangle(surf, v0, v1, v2, uv0, uv1, uv2, color, layer, emitPbrAttributes);
        EmitTexturedTriangle(surf, v0, v2, v3, uv0, uv2, uv3, color, layer, emitPbrAttributes);
    }

    private static void EmitTexturedTriangle(
        SurfaceTool surf,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        Vector2 uv0,
        Vector2 uv1,
        Vector2 uv2,
        Color color,
        PropPbrLayer layer,
        bool emitPbrAttributes = true)
    {
        Vector3 normal = (v2 - v0).Cross(v1 - v0);
        normal = normal.LengthSquared() > 1e-12f ? normal.Normalized() : Vector3.Up;

        if (!emitPbrAttributes)
        {
            surf.SetNormal(normal);
            surf.SetColor(color);
            surf.AddVertex(v0);
            surf.SetNormal(normal);
            surf.SetColor(color);
            surf.AddVertex(v1);
            surf.SetNormal(normal);
            surf.SetColor(color);
            surf.AddVertex(v2);
            return;
        }

        Vector3 e1 = v1 - v0;
        Vector3 e2 = v2 - v0;
        float du1 = uv1.X - uv0.X;
        float dv1 = uv1.Y - uv0.Y;
        float du2 = uv2.X - uv0.X;
        float dv2 = uv2.Y - uv0.Y;
        float det = (du1 * dv2) - (du2 * dv1);
        Vector3 tangentDir;
        float tangentSign = 1.0f;
        if (MathF.Abs(det) > 1e-8f)
        {
            tangentDir = ((e1 * dv2) - (e2 * dv1)) / det;
            tangentDir -= normal * tangentDir.Dot(normal);
            if (tangentDir.LengthSquared() > 1e-10f)
            {
                tangentDir = tangentDir.Normalized();
                Vector3 bitangentDir = ((e2 * du1) - (e1 * du2)) / det;
                tangentSign = normal.Cross(tangentDir).Dot(bitangentDir) < 0.0f ? -1.0f : 1.0f;
            }
            else
            {
                tangentDir = MathF.Abs(normal.Y) < 0.92f ? normal.Cross(Vector3.Up).Normalized() : Vector3.Right;
            }
        }
        else
        {
            tangentDir = MathF.Abs(normal.Y) < 0.92f ? normal.Cross(Vector3.Up).Normalized() : Vector3.Right;
        }

        var uv2Layer = new Vector2((float)(int)layer, 1.0f);
        var tangentPlane = new Plane(tangentDir.X, tangentDir.Y, tangentDir.Z, tangentSign);

        void EmitVertex(Vector3 p, Vector2 uv)
        {
            surf.SetNormal(normal);
            surf.SetTangent(tangentPlane);
            surf.SetUV(uv);
            surf.SetUV2(uv2Layer);
            surf.SetColor(color);
            surf.AddVertex(p);
        }

        EmitVertex(v0, uv0);
        EmitVertex(v1, uv1);
        EmitVertex(v2, uv2);
    }

    private static float EvaluateClusterPatchDensity(Vector3 pos, float wrapPeriodX, uint salt)
    {
        float period = wrapPeriodX > 0.5f ? wrapPeriodX : 277.128129f;
        float ang = (pos.X / period) * MathF.Tau;
        float s0 = MathF.Sin((ang * 5.0f) + (pos.Z * 0.22f) + ((salt & 0xFFu) * 0.03f));
        float c0 = MathF.Cos((ang * 9.0f) - (pos.Z * 0.31f) + (((salt >> 8) & 0xFFu) * 0.03f));
        float s1 = MathF.Sin((ang * 13.0f) + (pos.Z * 0.47f));
        return Math.Clamp(0.50f + (s0 * 0.24f) + (c0 * 0.16f) + (s1 * 0.10f), 0.0f, 1.0f);
    }

    private static void CollectGasGiantClusters(
        Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>> chunks,
        TerrainKind terrain,
        ContinuousTerrainField field,
        Vector3 hexCenter,
        float hexRadius,
        float tileBaseAngle,
        uint rng,
        bool leaveCenterClear,
        Span<Vector3> tileOccupied,
        ref int tileOccupiedCount,
        int chunkX,
        int chunkZ)
    {
        if (terrain == TerrainKind.Volcano)
        {
            return;
        }

        float patch = EvaluateClusterPatchDensity(hexCenter, field.WrapPeriodX, 0x474153u);
        bool isRidge = terrain is TerrainKind.Mountain or TerrainKind.Hills;
        if (!isRidge && patch < 0.48f)
        {
            return;
        }

        if ((rng % 100u) >= (isRidge ? 72u : 46u))
        {
            return;
        }

        int count = isRidge ? (leaveCenterClear ? 1 : 2) : 1;
        for (int i = 0; i < count; i++)
        {
            rng = NextHash(rng ^ ((uint)i * 2654435761u));
            uint roll = (rng >> 4) % 100u;
            BiomeClusterKind kind = roll switch
            {
                < 28u => BiomeClusterKind.DesertSandstoneMesa,
                < 50u => BiomeClusterKind.DesertSandstoneTwinSpire,
                < 68u => BiomeClusterKind.DesertSandstoneHogback,
                < 82u => BiomeClusterKind.DesertRockArch,
                < 92u => BiomeClusterKind.CrystalOutcrop,
                _ => BiomeClusterKind.BasaltPillarCluster,
            };

            float baseScale = leaveCenterClear ? 0.64f : (isRidge ? 0.96f : 0.84f);
            float s = baseScale * (0.74f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.52f));
            float footprintR = 0.46f * s;
            if (!TrySampleSpacedPlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, i, count, leaveCenterClear, footprintR, tileOccupied, ref tileOccupiedCount, out float wx, out float wz))
            {
                continue;
            }

            float wy = field.SampleSurfaceHeight(wx, wz);
            float yaw = ((rng >> 8) & 0xFF) / 255.0f * MathF.Tau;
            Color shadedCol = kind is BiomeClusterKind.CrystalOutcrop or BiomeClusterKind.BasaltPillarCluster
                ? Color.FromHtml("#D88E46")
                : Color.FromHtml("#E6AC6C");
            Color glowCol = Color.FromHtml("#FFB84D");
            AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, wy - 0.02f, wz, yaw, s, shadedCol, glowCol);
        }
    }
}
