using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    public static void AddResourceDepositProps(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        TileResourceDeposit deposit,
        Vector3 tileTop,
        int seed,
        bool offsetFromCenter)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        uint h = unchecked((uint)seed);
        float angle = (h & 0xFF) / 256.0f * MathF.Tau;
        Vector3 pos = offsetFromCenter
            ? tileTop + new Vector3(0.40f * MathF.Cos(angle), 0.0f, 0.36f * MathF.Sin(angle))
            : tileTop;
        float scale = offsetFromCenter ? 0.72f : 1.0f;

        switch (deposit.Flavor)
        {
            case ResourceDepositFlavor.Whales:
                AddWaterSurfaceRings(shadedSurface, pos, 0.24f * scale, 0.34f * scale, Color.FromHtml("#5B9EB5"));
                break;
            case ResourceDepositFlavor.Sharks:
                AddWaterSurfaceRings(shadedSurface, pos, 0.18f * scale, 0.26f * scale, Color.FromHtml("#4B879E"));
                break;
            case ResourceDepositFlavor.TunaSchools:
                AddWaterSurfaceRings(shadedSurface, pos, 0.22f * scale, 0.32f * scale, Color.FromHtml("#5BA8BF"));
                break;
            case ResourceDepositFlavor.Fish:
                AddWaterSurfaceRings(shadedSurface, pos, 0.19f * scale, 0.28f * scale, Color.FromHtml("#62ADC2"));
                break;
            case ResourceDepositFlavor.Pearls:
                AddPearlsFigure(shadedSurface, emissiveSurface, pos);
                break;
            case ResourceDepositFlavor.Wheat:
                AddWheatFieldBase(shadedSurface, pos, h, scale);
                break;
            case ResourceDepositFlavor.Cattle:
                AddPasturePaddockBase(shadedSurface, pos, h, scale, includeWaterTrough: true);
                break;
            case ResourceDepositFlavor.Bananas:
                AddBananaCluster(shadedSurface, pos);
                break;
            case ResourceDepositFlavor.Dates:
                AddDatesBasket(shadedSurface, pos);
                break;
            case ResourceDepositFlavor.Grapes:
                AddGrapeVineyard(shadedSurface, pos);
                break;
            case ResourceDepositFlavor.Gold:
                AddOreOutcrop(shadedSurface, emissiveSurface, pos, Color.FromHtml("#686157"), Color.FromHtml("#F0C246"), scale);
                break;
            case ResourceDepositFlavor.Gems:
                AddCrystalCluster(shadedSurface, emissiveSurface, pos, Color.FromHtml("#D66890"), Color.FromHtml("#9B72CF"), scale);
                break;
            case ResourceDepositFlavor.Spices:
                AddSpicesStall(shadedSurface, pos);
                break;
            case ResourceDepositFlavor.AncientRuins:
                AddAncientRuins(shadedSurface, emissiveSurface, pos, scale);
                break;
            case ResourceDepositFlavor.Iron:
                AddOreOutcrop(shadedSurface, emissiveSurface, pos, Color.FromHtml("#59626C"), Color.FromHtml("#9DC2E6"), scale);
                break;
            case ResourceDepositFlavor.Stone:
                AddStoneQuarryBlocks(shadedSurface, pos, scale);
                break;
            case ResourceDepositFlavor.Hardwood:
                AddHardwoodLogs(shadedSurface, pos);
                break;
            case ResourceDepositFlavor.Coal:
                AddCoalMound(shadedSurface, emissiveSurface, pos, scale);
                break;
            case ResourceDepositFlavor.Oil:
                AddOilDerrickAndPool(shadedSurface, pos, scale);
                break;
            case ResourceDepositFlavor.Uranium:
                AddCrystalCluster(shadedSurface, emissiveSurface, pos, Color.FromHtml("#8CC449"), Color.FromHtml("#B5E06C"), scale);
                break;
            case ResourceDepositFlavor.GeothermalVent:
                AddGeothermalGeyser(shadedSurface, emissiveSurface, pos);
                break;
            default:
                _ = TryAddExtraResourceDepositProps(shadedSurface, emissiveSurface, deposit.Flavor, pos, h, scale);
                break;
        }
    }

    private static void AddWaterSurfaceRings(SurfaceTool shaded, Vector3 pos, float innerR, float outerR, Color ringColor)
    {
        HexMeshBuilder.AddFlatRing(shaded, pos, innerR, outerR, pos.Y + 0.014f, 16, ringColor);
        HexMeshBuilder.AddFlatRing(shaded, pos, innerR * 0.52f, innerR * 0.68f, pos.Y + 0.012f, 14, ringColor);
    }

    private static void AddWheatFieldBase(SurfaceTool shaded, Vector3 pos, uint hash, float scale)
    {
        Color soilDark = Color.FromHtml("#7D5A2E");
        Color furrowWarm = Color.FromHtml("#9E773B");
        Color wheatGold = Color.FromHtml("#DFB442");
        Color wheatStem = Color.FromHtml("#B88E38");
        Color tieBand = Color.FromHtml("#7A5229");

        float fieldR = 0.50f * scale;
        HexMeshBuilder.AddFlatDisc(shaded, pos, fieldR, pos.Y + 0.012f, 10, soilDark);
        for (int r = -2; r <= 2; r++)
        {
            float zOff = r * 0.14f * scale;
            float rowLen = MathF.Sqrt(MathF.Max(0.05f, (fieldR * fieldR * 0.85f) - (zOff * zOff))) * 1.65f;
            HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.018f, zOff), new Vector3(rowLen, 0.020f, 0.055f * scale), furrowWarm, soilDark);
        }

        // Stacked harvest sheaves along the edge so the tilled field has silhouette & depth.
        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;
        ReadOnlySpan<(float Dx, float Dz)> sheaves = [(-0.24f * scale, -0.18f * scale), (0.24f * scale, 0.18f * scale)];
        foreach ((float dx, float dz) in sheaves)
        {
            Vector3 sp = pos + new Vector3(dx * flip, 0.0f, dz);
            HexMeshBuilder.AddPrism(shaded, sp, 0.075f * scale, 0.17f * scale, 5, wheatStem, wheatStem);
            HexMeshBuilder.AddBox(shaded, sp + new Vector3(0.0f, 0.10f * scale, 0.0f), new Vector3(0.13f * scale, 0.032f * scale, 0.13f * scale), tieBand, tieBand);
            HexMeshBuilder.AddCone(shaded, sp + new Vector3(0.0f, 0.16f * scale, 0.0f), 0.115f * scale, 0.14f * scale, 6, wheatGold);
        }
    }

    private static void AddPasturePaddockBase(SurfaceTool shaded, Vector3 pos, uint hash, float scale, bool includeWaterTrough)
    {
        Color pastureBright = Color.FromHtml("#629B40");
        Color pastureRich = Color.FromHtml("#4B7C30");
        Color postWood = Color.FromHtml("#7B5434");
        Color railWood = Color.FromHtml("#966B44");
        Color hayGold = Color.FromHtml("#D6AF49");
        Color troughWater = Color.FromHtml("#3C92A8");

        float padR = 0.52f * scale;
        HexMeshBuilder.AddFlatDisc(shaded, pos, padR, pos.Y + 0.012f, 10, pastureBright);
        HexMeshBuilder.AddFlatDisc(shaded, pos, padR * 0.72f, pos.Y + 0.015f, 8, pastureRich);

        // Hexagonal split-rail wooden paddock fence with an open front gate gap.
        const int posts = 6;
        float yawOffset = ((hash & 0x7) / 8.0f) * MathF.Tau;
        float fenceR = padR * 0.88f;
        Span<Vector3> postTops = stackalloc Vector3[posts];
        for (int i = 0; i < posts; i++)
        {
            float a = yawOffset + (i * (MathF.Tau / posts));
            Vector3 p = pos + new Vector3(fenceR * MathF.Cos(a), 0.0f, fenceR * MathF.Sin(a));
            postTops[i] = p;
            HexMeshBuilder.AddBox(shaded, p + new Vector3(0.0f, 0.075f * scale, 0.0f), new Vector3(0.036f * scale, 0.15f * scale, 0.036f * scale), postWood, postWood);
        }

        for (int i = 0; i < posts; i++)
        {
            if (i == 0)
            {
                // Leave one side open as the paddock gate.
                continue;
            }

            Vector3 a = postTops[i];
            Vector3 b = postTops[(i + 1) % posts];
            HexMeshBuilder.AddRibbonSegment(shaded, a + new Vector3(0.0f, 0.115f * scale, 0.0f), b + new Vector3(0.0f, 0.115f * scale, 0.0f), 0.012f * scale, 0.022f * scale, railWood, postWood);
            HexMeshBuilder.AddRibbonSegment(shaded, a + new Vector3(0.0f, 0.062f * scale, 0.0f), b + new Vector3(0.0f, 0.062f * scale, 0.0f), 0.012f * scale, 0.020f * scale, railWood, postWood);
        }

        Vector3 hayPos = pos + new Vector3(-0.24f * scale, 0.045f * scale, 0.22f * scale);
        HexMeshBuilder.AddBox(shaded, hayPos, new Vector3(0.14f * scale, 0.075f * scale, 0.095f * scale), hayGold, railWood);

        if (includeWaterTrough)
        {
            Vector3 troughPos = pos + new Vector3(0.24f * scale, 0.032f * scale, -0.20f * scale);
            HexMeshBuilder.AddBox(shaded, troughPos, new Vector3(0.15f * scale, 0.055f * scale, 0.078f * scale), postWood, postWood);
            HexMeshBuilder.AddBox(shaded, troughPos + new Vector3(0.0f, 0.024f * scale, 0.0f), new Vector3(0.12f * scale, 0.020f * scale, 0.052f * scale), troughWater, troughWater);
        }
    }

    private static void AddPearlsFigure(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color shellOuter = Color.FromHtml("#A87F85");
        Color shellInner = Color.FromHtml("#D4CAC0");
        Color pearlGlow = Color.FromHtml("#F5F0E2");

        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.24f, pos.Y + 0.028f, 10, shellOuter);
        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.18f, pos.Y + 0.036f, 10, shellInner);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.18f, -0.14f), new Vector3(0.30f, 0.20f, 0.055f), shellOuter, shellInner);
        HexMeshBuilder.AddFacetedCloudSphere(emissive, pos + new Vector3(0.0f, 0.11f, 0.02f), new Vector3(0.095f, 0.095f, 0.095f), 1, pearlGlow, shellInner);
    }

    private static void AddBananaCluster(SurfaceTool shaded, Vector3 pos)
    {
        Color bananaYellow = Color.FromHtml("#DFC44B");
        Color bananaWarm = Color.FromHtml("#B89B35");
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.07f, 0.24f, 0.05f), new Vector3(0.095f, 0.11f, 0.080f), bananaYellow, bananaWarm);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.04f, 0.23f, -0.05f), new Vector3(0.085f, 0.10f, 0.075f), bananaYellow, bananaWarm);
    }

    private static void AddDatesBasket(SurfaceTool shaded, Vector3 pos)
    {
        Color basket = Color.FromHtml("#AB7E4A");
        Color datesAmber = Color.FromHtml("#7D4424");
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(-0.09f, 0.0f, 0.06f), 0.105f, 0.11f, 6, basket, basket);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(-0.09f, 0.11f, 0.06f), 0.092f, 0.085f, 6, datesAmber);
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(0.11f, 0.0f, -0.06f), 0.095f, 0.10f, 6, basket, basket);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.11f, 0.10f, -0.06f), 0.080f, 0.075f, 6, datesAmber);
    }

    private static void AddGrapeVineyard(SurfaceTool shaded, Vector3 pos)
    {
        Color wood = Color.FromHtml("#7B5436");
        Color leaf = Color.FromHtml("#5B8A45");
        Color grapePurple = Color.FromHtml("#814A8E");

        for (int row = -1; row <= 1; row += 2)
        {
            float rz = row * 0.13f;
            HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.18f, 0.11f, rz), new Vector3(0.04f, 0.22f, 0.04f), wood, wood);
            HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.18f, 0.11f, rz), new Vector3(0.04f, 0.22f, 0.04f), wood, wood);
            HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.20f, rz), new Vector3(0.42f, 0.085f, 0.10f), leaf, leaf);
            HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.08f, 0.13f, rz), new Vector3(0.07f, 0.085f, 0.07f), grapePurple, grapePurple);
            HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.08f, 0.13f, rz), new Vector3(0.07f, 0.085f, 0.07f), grapePurple, grapePurple);
        }
    }

    private static void AddOreOutcrop(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, Color rock, Color vein, float scale)
    {
        Color rockShade = rock.Darkened(0.24f);
        HexMeshBuilder.AddPrism(shaded, pos, 0.34f * scale, 0.05f * scale, 7, rock, rockShade);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(-0.08f * scale, 0.03f * scale, -0.06f * scale), 0.24f * scale, 0.36f * scale, 5, rock);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.15f * scale, 0.03f * scale, 0.11f * scale), 0.18f * scale, 0.26f * scale, 5, rockShade);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.06f * scale, 0.03f * scale, -0.16f * scale), 0.14f * scale, 0.20f * scale, 5, rock);

        // Bold metallic/mineral ore veins & nuggets using pulsing specular-glint emissive material.
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(-0.04f * scale, 0.20f * scale, 0.08f * scale), new Vector3(0.10f * scale, 0.09f * scale, 0.10f * scale), vein, vein);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(0.14f * scale, 0.14f * scale, 0.04f * scale), new Vector3(0.085f * scale, 0.085f * scale, 0.085f * scale), vein, vein);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(-0.14f * scale, 0.11f * scale, -0.02f * scale), new Vector3(0.075f * scale, 0.11f * scale, 0.070f * scale), vein, vein);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.04f * scale, 0.16f * scale, -0.13f * scale), 0.060f * scale, 0.12f * scale, 4, vein);
    }

    private static void AddCrystalCluster(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, Color c1, Color c2, float scale)
    {
        Color rock = Color.FromHtml("#464E57");
        HexMeshBuilder.AddPrism(shaded, pos, 0.26f * scale, 0.085f * scale, 6, rock, rock.Darkened(0.22f));
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(-0.07f * scale, 0.075f * scale, -0.04f * scale), 0.085f * scale, 0.36f * scale, 5, c1);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.09f * scale, 0.075f * scale, 0.06f * scale), 0.072f * scale, 0.28f * scale, 5, c2);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.02f * scale, 0.075f * scale, 0.12f * scale), 0.060f * scale, 0.22f * scale, 4, c1);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(-0.10f * scale, 0.075f * scale, 0.09f * scale), 0.055f * scale, 0.20f * scale, 4, c2);
    }

    private static void AddSpicesStall(SurfaceTool shaded, Vector3 pos)
    {
        Color crate = Color.FromHtml("#7A5233");
        Color crimson = Color.FromHtml("#C45245");
        Color saffron = Color.FromHtml("#DDA042");
        Color cinnamon = Color.FromHtml("#9E5E35");

        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.055f, 0.0f), new Vector3(0.36f, 0.10f, 0.22f), crate, crate);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(-0.11f, 0.10f, 0.0f), 0.075f, 0.10f, 6, crimson);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.0f, 0.10f, 0.0f), 0.075f, 0.115f, 6, saffron);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.11f, 0.10f, 0.0f), 0.075f, 0.095f, 6, cinnamon);
    }

    private static void AddAncientRuins(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, float scale)
    {
        Color stoneLight = Color.FromHtml("#C2B499");
        Color stoneDark = Color.FromHtml("#8C7E66");
        Color runeGlow = Color.FromHtml("#52C6D4");
        Color goldAura = Color.FromHtml("#E0B84C");

        HexMeshBuilder.AddFlatRing(emissive, pos, 0.28f * scale, 0.35f * scale, pos.Y + 0.018f, 12, goldAura with { A = 0.45f });
        HexMeshBuilder.AddPrism(shaded, pos, 0.28f * scale, 0.04f * scale, 6, stoneDark, stoneDark);
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(-0.16f * scale, 0.03f * scale, -0.07f * scale), 0.058f * scale, 0.34f * scale, 6, stoneLight, stoneDark);
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(0.16f * scale, 0.03f * scale, -0.07f * scale), 0.058f * scale, 0.34f * scale, 6, stoneLight, stoneDark);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.37f * scale, -0.07f * scale), new Vector3(0.42f * scale, 0.075f * scale, 0.115f * scale), stoneLight, stoneDark);
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(-0.12f * scale, 0.03f * scale, 0.14f * scale), 0.055f * scale, 0.18f * scale, 6, stoneLight, stoneDark);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(0.12f * scale, 0.15f * scale, 0.13f * scale), new Vector3(0.075f * scale, 0.26f * scale, 0.075f * scale), runeGlow, runeGlow);
    }

    private static void AddStoneQuarryBlocks(SurfaceTool shaded, Vector3 pos, float scale)
    {
        Color stoneTop = Color.FromHtml("#AEB5BF");
        Color stoneSide = Color.FromHtml("#7B828C");
        Color timber = Color.FromHtml("#7D5636");

        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.36f * scale, pos.Y + 0.012f, 8, stoneSide);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.10f * scale, 0.095f * scale, 0.0f), new Vector3(0.22f * scale, 0.18f * scale, 0.22f * scale), stoneTop, stoneSide);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.14f * scale, 0.075f * scale, 0.08f * scale), new Vector3(0.17f * scale, 0.14f * scale, 0.17f * scale), stoneTop, stoneSide);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.03f * scale, 0.23f * scale, 0.03f * scale), new Vector3(0.15f * scale, 0.12f * scale, 0.15f * scale), stoneTop, stoneSide);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.16f * scale, 0.22f * scale, -0.10f * scale), new Vector3(0.04f * scale, 0.28f * scale, 0.04f * scale), timber, timber);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.06f * scale, 0.35f * scale, -0.10f * scale), new Vector3(0.22f * scale, 0.036f * scale, 0.036f * scale), timber, timber);
    }

    private static void AddHardwoodLogs(SurfaceTool shaded, Vector3 pos)
    {
        Color bark = Color.FromHtml("#5B3D28");
        Color cutEnd = Color.FromHtml("#C29D74");
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.048f, -0.06f), new Vector3(0.32f, 0.085f, 0.085f), bark, cutEnd);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.048f, 0.06f), new Vector3(0.32f, 0.085f, 0.085f), bark, cutEnd);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.128f, 0.0f), new Vector3(0.29f, 0.080f, 0.080f), bark, cutEnd);
    }

    private static void AddCoalMound(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, float scale)
    {
        Color coalDark = Color.FromHtml("#262B33");
        Color coalFacet = Color.FromHtml("#3F4854");
        Color ember = Color.FromHtml("#D9722E");

        HexMeshBuilder.AddCone(shaded, pos, 0.26f * scale, 0.25f * scale, 6, coalDark);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.13f * scale, 0.0f, 0.09f * scale), 0.17f * scale, 0.17f * scale, 5, coalFacet);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(-0.06f * scale, 0.12f * scale, 0.07f * scale), new Vector3(0.065f * scale, 0.045f * scale, 0.065f * scale), ember, ember);
    }

    private static void AddOilDerrickAndPool(SurfaceTool shaded, Vector3 pos, float scale)
    {
        Color oilBlack = Color.FromHtml("#1D2127");
        Color steel = Color.FromHtml("#5C6670");
        Color accent = Color.FromHtml("#C69448");

        HexMeshBuilder.AddFlatDisc(shaded, pos + new Vector3(-0.07f * scale, 0.0f, 0.07f * scale), 0.24f * scale, pos.Y + 0.016f, 10, oilBlack);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.10f * scale, 0.0f, -0.06f * scale), 0.115f * scale, 0.36f * scale, 4, steel);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.10f * scale, 0.36f * scale, -0.06f * scale), new Vector3(0.20f * scale, 0.045f * scale, 0.06f * scale), accent, steel);
    }

    private static void AddGeothermalGeyser(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color rim = Color.FromHtml("#9DA5AE");
        Color cyanGlow = Color.FromHtml("#52B2C2");
        Color steam = Color.FromHtml("#C6D0D6");

        HexMeshBuilder.AddPrism(shaded, pos, 0.24f, 0.075f, 7, rim, Color.FromHtml("#646D77"));
        HexMeshBuilder.AddFlatDisc(emissive, pos, 0.16f, pos.Y + 0.080f, 8, cyanGlow);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, pos + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.13f, 0.11f, 0.13f), 1, steam, cyanGlow);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, pos + new Vector3(0.06f, 0.38f, -0.03f), new Vector3(0.15f, 0.12f, 0.15f), 1, steam, rim);
    }
}
