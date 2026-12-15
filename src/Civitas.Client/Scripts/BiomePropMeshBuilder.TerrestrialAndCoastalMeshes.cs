using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    private static void BuildWoodenWindmillPrototype(SurfaceTool shaded)
    {
        Color stoneBase = Color.FromHtml("#8B8478");
        Color stoneShade = Color.FromHtml("#645E55");
        Color timberWall = Color.FromHtml("#DDD0B4");
        Color timberTrim = Color.FromHtml("#6E482C");
        Color roofTop = Color.FromHtml("#B84A34");
        Color sailCream = Color.FromHtml("#F6F0E0");

        // Stone foundation + tapered timber-plaster tower + conical shingled roof (~0.92 tall)
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.02f, 0.0f), 0.24f, 0.19f, 0.18f, 8, stoneBase, stoneShade);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, 0.16f, 0.0f), 0.185f, 0.135f, 0.44f, 8, timberWall, timberTrim);
        HexMeshBuilder.AddCone(shaded, new Vector3(0.0f, 0.59f, 0.0f), 0.165f, 0.24f, 8, roofTop);
        HexMeshBuilder.AddBox(shaded, new Vector3(0.0f, 0.12f, 0.17f), new Vector3(0.08f, 0.16f, 0.04f), timberTrim, timberTrim);

        // Hub axle + 4 diagonal lattice windmill sails facing +Z
        HexMeshBuilder.AddBox(shaded, new Vector3(0.0f, 0.54f, 0.17f), new Vector3(0.07f, 0.07f, 0.09f), timberTrim, timberTrim);
        Vector3 hub = new(0.0f, 0.54f, 0.20f);
        ReadOnlySpan<(float Dx, float Dy)> sailDirs = [(0.707f, 0.707f), (-0.707f, 0.707f), (-0.707f, -0.707f), (0.707f, -0.707f)];
        foreach ((float dx, float dy) in sailDirs)
        {
            Vector3 sparEnd = hub + new Vector3(dx * 0.36f, dy * 0.36f, 0.0f);
            AddOrientedTaperedPrism(shaded, hub, sparEnd, 0.018f, 0.012f, 4, timberTrim, timberTrim);
            Vector3 perp = new(-dy, dx, 0.0f);
            Vector3 p0 = hub + new Vector3(dx * 0.10f, dy * 0.10f, 0.008f);
            Vector3 p1 = hub + new Vector3(dx * 0.34f, dy * 0.34f, 0.008f);
            Vector3 p2 = p1 + (perp * 0.088f);
            Vector3 p3 = p0 + (perp * 0.088f);
            HexMeshBuilder.AddFlatQuad(shaded, p0, p1, p2, p3, sailCream);
            HexMeshBuilder.AddFlatQuad(shaded, p3, p2, p1, p0, sailCream * 0.90f);
        }
    }

    private static void BuildGrasslandFloweringGrovePrototype(SurfaceTool shaded)
    {
        Color trunk = Color.FromHtml("#684830");
        Color cypress = Color.FromHtml("#3C7D2C");
        Color oak = Color.FromHtml("#589634");
        Color blossom = Color.FromHtml("#F2A8B8");
        Color stone = Color.FromHtml("#8C887E");
        Color stoneDark = Color.FromHtml("#66625A");

        // Tall slender cypress + flowering deciduous tree + stone cairn marker
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.14f, -0.02f, -0.06f), 0.036f, 0.020f, 0.22f, 6, trunk, trunk);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.14f, 0.18f, -0.06f), 0.11f, 0.08f, 0.28f, 7, cypress, cypress * 0.82f);
        HexMeshBuilder.AddCone(shaded, new Vector3(-0.14f, 0.44f, -0.06f), 0.085f, 0.32f, 7, cypress * 1.08f);

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.14f, -0.02f, 0.08f), 0.038f, 0.022f, 0.24f, 6, trunk, trunk);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, new Vector3(0.14f, 0.30f, 0.08f), new Vector3(0.15f, 0.11f, 0.15f), 1, oak, oak * 0.78f);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, new Vector3(0.18f, 0.38f, 0.10f), new Vector3(0.10f, 0.075f, 0.10f), 1, blossom, oak);

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.02f, -0.02f, -0.18f), 0.09f, 0.055f, 0.14f, 5, stone, stoneDark);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.02f, 0.11f, -0.18f), 0.055f, 0.030f, 0.09f, 5, stone, stoneDark);
    }

    private static void BuildDesertSandstoneMesaPrototype(SurfaceTool shaded)
    {
        Color strataBase = Color.FromHtml("#BD6C42");
        Color strataMid = Color.FromHtml("#D48554");
        Color strataTop = Color.FromHtml("#E39E68");
        Color strataShade = Color.FromHtml("#8F4A2B");

        // Tall stepped canyon mesa (~0.98 tall) + slender eroded hoodoo needle
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.04f, -0.02f, 0.0f), 0.44f, 0.34f, 0.26f, 7, strataBase, strataShade);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.04f, 0.23f, 0.0f), 0.31f, 0.24f, 0.30f, 7, strataMid, strataBase);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.04f, 0.52f, 0.0f), 0.23f, 0.20f, 0.22f, 7, strataTop, strataMid);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.28f, -0.02f, 0.16f), 0.13f, 0.055f, 0.64f, 6, strataMid, strataShade);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.28f, 0.61f, 0.16f), 0.088f, 0.068f, 0.12f, 6, strataTop, strataBase);
    }

    private static void BuildDesertRockArchPrototype(SurfaceTool shaded)
    {
        Color sandLight = Color.FromHtml("#DC8B58");
        Color sandDeep = Color.FromHtml("#984E2E");

        // Natural sculpted canyon sandstone arch (~0.82 tall) + base talus rocks
        AddOrientedTaperedPrism(shaded, new Vector3(-0.36f, -0.02f, 0.0f), new Vector3(-0.20f, 0.56f, 0.0f), 0.16f, 0.12f, 6, sandLight, sandDeep);
        AddOrientedTaperedPrism(shaded, new Vector3(-0.21f, 0.54f, 0.0f), new Vector3(0.03f, 0.74f, 0.0f), 0.12f, 0.105f, 6, sandLight, sandDeep);
        AddOrientedTaperedPrism(shaded, new Vector3(0.36f, -0.02f, 0.0f), new Vector3(0.20f, 0.56f, 0.0f), 0.16f, 0.12f, 6, sandLight, sandDeep);
        AddOrientedTaperedPrism(shaded, new Vector3(0.21f, 0.54f, 0.0f), new Vector3(-0.03f, 0.74f, 0.0f), 0.12f, 0.105f, 6, sandLight, sandDeep);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.34f, -0.02f, 0.16f), 0.14f, 0.08f, 0.22f, 5, sandLight, sandDeep);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.32f, -0.02f, -0.15f), 0.12f, 0.07f, 0.18f, 5, sandLight, sandDeep);
    }

    private static void BuildDesertObeliskRuinsPrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color sandstone = Color.FromHtml("#DFC48D");
        Color sandstoneShade = Color.FromHtml("#A88A56");
        Color goldGlow = Color.FromHtml("#FFD24C");

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.02f, 0.0f), 0.34f, 0.28f, 0.08f, 6, sandstone, sandstoneShade);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, 0.06f, 0.0f), 0.11f, 0.068f, 0.78f, 4, sandstone, sandstoneShade);
        HexMeshBuilder.AddCone(shaded, new Vector3(0.0f, 0.84f, 0.0f), 0.068f, 0.14f, 4, goldGlow);
        // Broken half-buried temple columns flanking the obelisk
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.22f, 0.04f, 0.12f), 0.068f, 0.058f, 0.36f, 6, sandstone, sandstoneShade);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.22f, 0.04f, -0.10f), 0.068f, 0.058f, 0.24f, 6, sandstone, sandstoneShade);

        HexMeshBuilder.AddBox(emissive, new Vector3(0.0f, 0.80f, 0.0f), new Vector3(0.085f, 0.06f, 0.085f), goldGlow, goldGlow);
        HexMeshBuilder.AddBox(emissive, new Vector3(0.0f, 0.42f, 0.082f), new Vector3(0.036f, 0.24f, 0.024f), goldGlow, goldGlow);
    }

    private static void BuildDesertCactusClusterPrototype(SurfaceTool shaded)
    {
        Color cactusMain = Color.FromHtml("#4A8C42");
        Color cactusShade = Color.FromHtml("#2F612B");
        Color rock = Color.FromHtml("#B8895C");

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.14f, -0.02f, 0.10f), 0.13f, 0.08f, 0.12f, 5, rock, rock * 0.78f);

        // Tall central saguaro (~0.62 tall) with side arms + two smaller saguaros
        HexMeshBuilder.AddTaperedFrustum(shaded, Vector3.Zero, 0.058f, 0.048f, 0.62f, 6, cactusMain, cactusShade);
        HexMeshBuilder.AddBox(shaded, new Vector3(0.09f, 0.34f, 0.0f), new Vector3(0.11f, 0.05f, 0.05f), cactusMain, cactusShade);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.13f, 0.34f, 0.0f), 0.038f, 0.032f, 0.20f, 6, cactusMain, cactusShade);
        HexMeshBuilder.AddBox(shaded, new Vector3(-0.08f, 0.26f, 0.0f), new Vector3(0.09f, 0.045f, 0.045f), cactusMain, cactusShade);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.11f, 0.26f, 0.0f), 0.034f, 0.028f, 0.16f, 6, cactusMain, cactusShade);

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.20f, 0.0f, -0.14f), 0.045f, 0.038f, 0.42f, 6, cactusMain, cactusShade);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.20f, 0.0f, 0.16f), 0.038f, 0.032f, 0.32f, 6, cactusMain, cactusShade);
    }

    private static void BuildOasisPalmGrovePrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color trunkLight = Color.FromHtml("#966E49");
        Color trunkDark = Color.FromHtml("#684A2F");
        Color frondBright = Color.FromHtml("#58A244");
        Color frondDeep = Color.FromHtml("#3C7A32");
        Color waterGlow = Color.FromHtml("#34D4E6");
        Color stoneRim = Color.FromHtml("#C4B08B");

        // Desert spring pool rim + glowing turquoise oasis water
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.02f, 0.0f), 0.32f, 0.28f, 0.06f, 8, stoneRim, stoneRim * 0.80f);
        HexMeshBuilder.AddFlatDisc(emissive, Vector3.Zero, 0.23f, 0.044f, 8, waterGlow);

        ReadOnlySpan<(float Ox, float Oz, float LeanX, float LeanZ, float H, float FrondR)> palms =
        [
            (-0.16f, 0.10f, 0.10f, -0.06f, 0.84f, 0.28f),
            (0.18f, -0.08f, -0.08f, 0.07f, 0.64f, 0.23f),
            (0.04f, 0.22f, 0.06f, 0.05f, 0.50f, 0.19f),
        ];

        foreach ((float ox, float oz, float lx, float lz, float h, float frondR) in palms)
        {
            Vector3 p0 = new(ox, 0.02f, oz);
            Vector3 pMid = new(ox + (lx * 0.4f), h * 0.50f, oz + (lz * 0.4f));
            Vector3 pTop = new(ox + lx, h, oz + lz);
            AddOrientedTaperedPrism(shaded, p0, pMid, 0.044f, 0.032f, 6, trunkLight, trunkDark);
            AddOrientedTaperedPrism(shaded, pMid, pTop, 0.032f, 0.024f, 6, trunkLight, trunkDark);

            for (int f = 0; f < 6; f++)
            {
                float a = f * (MathF.Tau / 6.0f);
                float dx = MathF.Cos(a);
                float dz = MathF.Sin(a);
                float rx = -dz;
                float rz = dx;

                Vector3 arch = pTop + new Vector3(dx * frondR * 0.50f, frondR * 0.28f, dz * frondR * 0.50f);
                Vector3 tip = pTop + new Vector3(dx * frondR, -frondR * 0.20f, dz * frondR);
                Vector3 sideL = arch + new Vector3(rx * frondR * 0.24f, -0.01f, rz * frondR * 0.24f);
                Vector3 sideR = arch - new Vector3(rx * frondR * 0.24f, 0.01f, rz * frondR * 0.24f);
                Color col = (f & 1) == 0 ? frondBright : frondDeep;
                HexMeshBuilder.AddFlatTriangle(shaded, pTop, tip, sideL, col);
                HexMeshBuilder.AddFlatTriangle(shaded, pTop, sideR, tip, col);
            }
        }
    }

    private static void BuildMountainJaggedPeakClusterPrototype(SurfaceTool shaded)
    {
        Color rockMid = Color.FromHtml("#848B92");
        Color rockDark = Color.FromHtml("#575D64");
        Color snowCap = Color.FromHtml("#F4F8FC");

        // Dramatic towering jagged mountain crags (~1.06 tall) + crisp snow-capped ridges
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.04f, 0.0f), 0.34f, 0.16f, 0.64f, 6, rockMid, rockDark);
        HexMeshBuilder.AddCone(shaded, new Vector3(0.0f, 0.58f, 0.0f), 0.16f, 0.48f, 6, snowCap);

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.22f, -0.04f, 0.14f), 0.24f, 0.10f, 0.44f, 5, rockMid, rockDark);
        HexMeshBuilder.AddCone(shaded, new Vector3(-0.22f, 0.38f, 0.14f), 0.10f, 0.30f, 5, snowCap);

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.22f, -0.04f, -0.14f), 0.22f, 0.09f, 0.38f, 5, rockDark, rockDark);
        HexMeshBuilder.AddCone(shaded, new Vector3(0.22f, 0.32f, -0.14f), 0.09f, 0.26f, 5, snowCap);
    }

    private static void BuildMountainWaterfallPrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color cliffLight = Color.FromHtml("#7D848B");
        Color cliffDark = Color.FromHtml("#545B62");
        Color pine = Color.FromHtml("#3A7524");
        Color waterStream = Color.FromHtml("#62E6FA");
        Color foam = Color.FromHtml("#EAFBFF");

        // Rugged granite cliff buttresses flanking a cascading mountain waterfall
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.20f, -0.02f, -0.08f), 0.22f, 0.12f, 0.72f, 6, cliffLight, cliffDark);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.20f, -0.02f, -0.08f), 0.20f, 0.11f, 0.68f, 6, cliffLight, cliffDark);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.02f, -0.14f), 0.26f, 0.16f, 0.62f, 6, cliffDark, cliffDark);
        HexMeshBuilder.AddCone(shaded, new Vector3(-0.22f, 0.46f, 0.12f), 0.09f, 0.28f, 6, pine);
        HexMeshBuilder.AddCone(shaded, new Vector3(0.22f, 0.42f, 0.10f), 0.08f, 0.24f, 6, pine);

        HexMeshBuilder.AddRibbonSegment(emissive, new Vector3(0.0f, 0.60f, -0.04f), new Vector3(0.0f, 0.04f, 0.26f), 0.14f, 0.026f, waterStream, foam);
        HexMeshBuilder.AddFlatDisc(emissive, new Vector3(0.0f, 0.0f, 0.26f), 0.20f, 0.032f, 8, foam);
        HexMeshBuilder.AddFlatRing(emissive, new Vector3(0.0f, 0.0f, 0.26f), 0.18f, 0.26f, 0.028f, 8, waterStream);
    }

    private static void BuildTundraBorealPinesPrototype(SurfaceTool shaded)
    {
        Color trunk = Color.FromHtml("#573F2D");
        Color pine = Color.FromHtml("#2F6440");
        Color frostTip = Color.FromHtml("#E6F2F6");
        Color boulder = Color.FromHtml("#7D868E");

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.16f, -0.02f, 0.14f), 0.13f, 0.07f, 0.15f, 5, boulder, boulder * 0.78f);

        ReadOnlySpan<(float Ox, float Oz, float H)> pines =
        [
            (0.00f, 0.00f, 0.92f),
            (-0.18f, 0.10f, 0.68f),
            (0.16f, -0.14f, 0.56f),
        ];

        foreach ((float ox, float oz, float h) in pines)
        {
            HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(ox, -0.02f, oz), 0.038f, 0.022f, h * 0.22f, 6, trunk, trunk);
            HexMeshBuilder.AddCone(shaded, new Vector3(ox, h * 0.16f, oz), 0.15f * (h / 0.92f), h * 0.34f, 7, pine);
            HexMeshBuilder.AddCone(shaded, new Vector3(ox, h * 0.38f, oz), 0.12f * (h / 0.92f), h * 0.34f, 7, pine * 1.12f);
            HexMeshBuilder.AddCone(shaded, new Vector3(ox, h * 0.62f, oz), 0.085f * (h / 0.92f), h * 0.38f, 6, frostTip);
        }
    }

    private static void BuildCoastalSeaStackPrototype(SurfaceTool shaded)
    {
        Color rockTop = Color.FromHtml("#7C858D");
        Color rockDark = Color.FromHtml("#4D565E");
        Color surfFoam = Color.FromHtml("#E8FAFF");

        // Tall dramatic ocean sea stack anchored into deep seabed (-0.36 so even min scale 0.72 reaches -0.194 world Y) + surf ring at sea level
        HexMeshBuilder.AddFlatRing(shaded, Vector3.Zero, 0.22f, 0.38f, 0.018f, 8, surfFoam);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.36f, 0.0f), 0.32f, 0.12f, 1.14f, 6, rockTop, rockDark);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(-0.20f, -0.36f, 0.12f), 0.19f, 0.07f, 0.80f, 5, rockTop, rockDark);
        HexMeshBuilder.AddCone(shaded, new Vector3(0.0f, 0.76f, 0.0f), 0.12f, 0.20f, 6, rockTop);
    }

    private static void BuildCoastalLighthousePrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color rock = Color.FromHtml("#767D84");
        Color rockDark = Color.FromHtml("#4B5158");
        Color whiteStone = Color.FromHtml("#F4F2EA");
        Color redStripe = Color.FromHtml("#C83B32");
        Color roofSlate = Color.FromHtml("#2F3844");
        Color beaconGlow = Color.FromHtml("#FFE074");

        // Rocky coastal reef headland anchored to deep seabed (-0.36) + red/white striped lighthouse tower + glowing beacon
        HexMeshBuilder.AddFlatRing(shaded, Vector3.Zero, 0.28f, 0.42f, 0.018f, 8, Color.FromHtml("#E6FAFF"));
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.36f, 0.0f), 0.36f, 0.22f, 0.54f, 7, rock, rockDark);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, 0.16f, 0.0f), 0.13f, 0.11f, 0.22f, 8, whiteStone, whiteStone * 0.88f);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, 0.37f, 0.0f), 0.11f, 0.095f, 0.20f, 8, redStripe, redStripe * 0.88f);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, 0.56f, 0.0f), 0.095f, 0.082f, 0.22f, 8, whiteStone, whiteStone * 0.88f);
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, 0.77f, 0.0f), 0.115f, 0.115f, 0.04f, 8, roofSlate, roofSlate);
        HexMeshBuilder.AddCone(shaded, new Vector3(0.0f, 0.90f, 0.0f), 0.105f, 0.16f, 8, redStripe);

        HexMeshBuilder.AddTaperedFrustum(emissive, new Vector3(0.0f, 0.80f, 0.0f), 0.072f, 0.072f, 0.11f, 8, beaconGlow, beaconGlow);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.14f, 0.24f, 0.85f, 8, beaconGlow with { A = 0.78f });
    }

    private static void BuildCoralReefAtollPrototype(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color reefRock = Color.FromHtml("#84A69E");
        Color coralPink = Color.FromHtml("#F06C8A");
        Color coralOrange = Color.FromHtml("#F29C4C");
        Color coralTeal = Color.FromHtml("#3CD8C8");

        // Emergent shallow reef rock anchored to deep seabed (-0.36) + branching staghorn coral spires
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.36f, 0.0f), 0.36f, 0.22f, 0.45f, 7, reefRock, reefRock * 0.80f);
        AddOrientedTaperedPrism(shaded, new Vector3(0.0f, 0.05f, 0.0f), new Vector3(0.04f, 0.42f, 0.02f), 0.065f, 0.088f, 6, coralPink, coralPink * 0.82f);
        AddOrientedTaperedPrism(shaded, new Vector3(-0.12f, 0.05f, 0.08f), new Vector3(-0.20f, 0.34f, 0.14f), 0.052f, 0.070f, 6, coralOrange, coralOrange * 0.82f);
        AddOrientedTaperedPrism(shaded, new Vector3(0.14f, 0.05f, -0.10f), new Vector3(0.22f, 0.30f, -0.16f), 0.048f, 0.065f, 6, coralPink, coralPink * 0.82f);

        HexMeshBuilder.AddFlatDisc(emissive, new Vector3(0.04f, 0.0f, 0.02f), 0.072f, 0.425f, 6, coralTeal);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.24f, 0.34f, 0.015f, 8, coralTeal with { A = 0.72f });
    }
}
