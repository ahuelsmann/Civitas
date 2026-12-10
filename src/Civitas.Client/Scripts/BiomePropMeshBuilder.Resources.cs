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

        switch (deposit.Flavor)
        {
            case ResourceDepositFlavor.Whales:
                AddWhaleFigure(shadedSurface, emissiveSurface, pos, h);
                break;
            case ResourceDepositFlavor.Sharks:
                AddSharkFigure(shadedSurface, emissiveSurface, pos, h);
                break;
            case ResourceDepositFlavor.TunaSchools:
                AddTunaSchoolFigure(shadedSurface, emissiveSurface, pos, h);
                break;
            case ResourceDepositFlavor.Fish:
                AddFishFigure(shadedSurface, pos, h);
                break;
            case ResourceDepositFlavor.Pearls:
                AddPearlsFigure(shadedSurface, emissiveSurface, pos);
                break;
            case ResourceDepositFlavor.Wheat:
                AddWheatSheaves(shadedSurface, pos, h);
                break;
            case ResourceDepositFlavor.Cattle:
                AddCattleHerd(shadedSurface, pos, h);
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
                AddOreOutcrop(shadedSurface, emissiveSurface, pos, Color.FromHtml("#625E57"), Color.FromHtml("#B59143"), emissiveOre: true);
                break;
            case ResourceDepositFlavor.Gems:
                AddCrystalCluster(shadedSurface, emissiveSurface, pos, Color.FromHtml("#9E5E72"), Color.FromHtml("#7D5B94"));
                break;
            case ResourceDepositFlavor.Spices:
                AddSpicesStall(shadedSurface, pos);
                break;
            case ResourceDepositFlavor.AncientRuins:
                AddAncientRuins(shadedSurface, emissiveSurface, pos);
                break;
            case ResourceDepositFlavor.Iron:
                AddOreOutcrop(shadedSurface, emissiveSurface, pos, Color.FromHtml("#585F68"), Color.FromHtml("#839BB2"), emissiveOre: false);
                break;
            case ResourceDepositFlavor.Stone:
                AddStoneQuarryBlocks(shadedSurface, pos);
                break;
            case ResourceDepositFlavor.Hardwood:
                AddHardwoodLogs(shadedSurface, pos);
                break;
            case ResourceDepositFlavor.Coal:
                AddCoalMound(shadedSurface, emissiveSurface, pos);
                break;
            case ResourceDepositFlavor.Oil:
                AddOilDerrickAndPool(shadedSurface, pos);
                break;
            case ResourceDepositFlavor.Uranium:
                AddCrystalCluster(shadedSurface, emissiveSurface, pos, Color.FromHtml("#759648"), Color.FromHtml("#9AB362"));
                break;
            case ResourceDepositFlavor.GeothermalVent:
                AddGeothermalGeyser(shadedSurface, emissiveSurface, pos);
                break;
            default:
                _ = TryAddExtraResourceDepositProps(shadedSurface, emissiveSurface, deposit.Flavor, pos, h);
                break;
        }
    }

    // -------------------------------------------------------------------------
    // BIOME PROPS
    // -------------------------------------------------------------------------

    private static void AddWhaleFigure(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, uint hash)
    {
        _ = emissive;
        float yaw = ((hash & 0xF) / 16.0f) * MathF.Tau;
        float cos = MathF.Cos(yaw);
        float sin = MathF.Sin(yaw);
        Vector3 Rot(float lx, float ly, float lz) =>
            pos + new Vector3((lx * cos) - (lz * sin), ly, (lx * sin) + (lz * cos));

        Color whaleBack = Color.FromHtml("#2B4666");
        Color whaleMid = Color.FromHtml("#3C5F82");
        Color whaleBelly = Color.FromHtml("#8CA3B8");
        Color mistSoft = Color.FromHtml("#A7B8C4");
        Color rippleBlue = Color.FromHtml("#4B7F94");

        // Sleek smooth low-poly arched whale body + tapered head + tail peduncle & horizontal flukes
        HexMeshBuilder.AddFacetedCloudSphere(shaded, Rot(0.04f, 0.06f, 0.0f), new Vector3(0.20f, 0.085f, 0.095f), 2, whaleBack, whaleBelly);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, Rot(0.19f, 0.045f, 0.0f), new Vector3(0.10f, 0.068f, 0.082f), 1, whaleMid, whaleBelly);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, Rot(-0.14f, 0.065f, 0.0f), new Vector3(0.10f, 0.045f, 0.048f), 1, whaleBack, whaleMid);
        HexMeshBuilder.AddBox(shaded, Rot(-0.24f, 0.11f, -0.055f), new Vector3(0.065f, 0.018f, 0.09f), whaleBack, whaleMid);
        HexMeshBuilder.AddBox(shaded, Rot(-0.24f, 0.11f, 0.055f), new Vector3(0.065f, 0.018f, 0.09f), whaleBack, whaleMid);

        // Subtle soft water ripple + delicate translucent-look mist spout (no clunky white rings or spheres)
        HexMeshBuilder.AddFlatRing(shaded, pos, 0.17f, 0.21f, pos.Y + 0.010f, 14, rippleBlue);
        Vector3 blowhole = Rot(0.14f, 0.13f, 0.0f);
        HexMeshBuilder.AddCone(shaded, blowhole, 0.018f, 0.11f, 5, mistSoft);
        HexMeshBuilder.AddCone(shaded, blowhole + new Vector3(0.02f * cos, 0.04f, 0.02f * sin), 0.032f, 0.07f, 5, mistSoft);
    }

    private static void AddSharkFigure(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, uint hash)
    {
        _ = emissive;
        float yaw = ((hash & 0xF) / 16.0f) * MathF.Tau;
        float cos = MathF.Cos(yaw);
        float sin = MathF.Sin(yaw);
        Vector3 Rot(float lx, float ly, float lz) =>
            pos + new Vector3((lx * cos) - (lz * sin), ly, (lx * sin) + (lz * cos));

        Color finDark = Color.FromHtml("#3E4956");
        Color finEdge = Color.FromHtml("#687482");
        Color wakeSoft = Color.FromHtml("#5D8EA4");

        // Sleek compact swept shark dorsal fin
        Vector3 fFront = Rot(0.07f, 0.01f, 0.0f);
        Vector3 fBack = Rot(-0.06f, 0.01f, 0.0f);
        Vector3 fTip = Rot(-0.05f, 0.15f, 0.0f);
        Vector3 fLeft = Rot(0.0f, 0.01f, -0.020f);
        Vector3 fRight = Rot(0.0f, 0.01f, 0.020f);

        HexMeshBuilder.AddFlatTriangle(shaded, fFront, fTip, fLeft, finDark);
        HexMeshBuilder.AddFlatTriangle(shaded, fFront, fRight, fTip, finEdge);
        HexMeshBuilder.AddFlatTriangle(shaded, fLeft, fTip, fBack, finDark);
        HexMeshBuilder.AddFlatTriangle(shaded, fBack, fTip, fRight, finEdge);

        // Subtle small tail tip slicing surface behind dorsal fin
        Vector3 tBase = Rot(-0.16f, 0.01f, 0.0f);
        HexMeshBuilder.AddCone(shaded, tBase, 0.022f, 0.075f, 4, finDark);

        // Soft shaded water wake (without harsh glowing white sticks)
        HexMeshBuilder.AddRibbonSegment(shaded, Rot(0.08f, 0.012f, 0.0f), Rot(-0.19f, 0.010f, -0.08f), 0.010f, 0.002f, wakeSoft, wakeSoft);
        HexMeshBuilder.AddRibbonSegment(shaded, Rot(0.08f, 0.012f, 0.0f), Rot(-0.19f, 0.010f, 0.08f), 0.010f, 0.002f, wakeSoft, wakeSoft);
    }

    private static void AddTunaSchoolFigure(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, uint hash)
    {
        Color tunaTop = Color.FromHtml("#346582");
        Color tunaSilver = Color.FromHtml("#AAB9C4");
        Color ripple = Color.FromHtml("#4D879A");

        HexMeshBuilder.AddFlatRing(shaded, pos, 0.18f, 0.22f, pos.Y + 0.010f, 12, ripple);
        _ = emissive;
        for (int i = 0; i < 5; i++)
        {
            float a = ((hash & 0x7) * 0.4f) + (i * (MathF.Tau / 5.0f));
            float r = i == 0 ? 0.04f : 0.13f;
            float y = pos.Y + 0.035f + ((i & 1) * 0.035f);
            var fp = new Vector3(pos.X + (r * MathF.Cos(a)), y, pos.Z + (r * MathF.Sin(a)));
            HexMeshBuilder.AddBox(shaded, fp, new Vector3(0.09f, 0.04f, 0.035f), tunaTop, tunaSilver);
            HexMeshBuilder.AddBox(shaded, fp + new Vector3(-0.055f, 0.005f, 0.0f), new Vector3(0.03f, 0.05f, 0.018f), tunaTop, tunaSilver);
        }
    }

    private static void AddFishFigure(SurfaceTool shaded, Vector3 pos, uint hash)
    {
        Color fishGold = Color.FromHtml("#B3884B");
        Color fishSilver = Color.FromHtml("#AAB5BF");
        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;

        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.06f * flip, 0.06f, -0.05f), new Vector3(0.11f, 0.055f, 0.045f), fishGold, fishSilver);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.07f * flip, 0.09f, 0.06f), new Vector3(0.10f, 0.050f, 0.040f), fishSilver, fishGold);
    }

    private static void AddPearlsFigure(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color shellOuter = Color.FromHtml("#9D7B7F");
        Color shellInner = Color.FromHtml("#BEB4AB");
        Color pearlGlow = Color.FromHtml("#C4BEB0");

        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.16f, pos.Y + 0.025f, 8, shellOuter);
        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.12f, pos.Y + 0.030f, 8, shellInner);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.12f, -0.10f), new Vector3(0.20f, 0.14f, 0.04f), shellOuter, shellInner);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, pos + new Vector3(0.0f, 0.08f, 0.01f), new Vector3(0.065f, 0.065f, 0.065f), 1, pearlGlow, shellInner);
        _ = emissive;
    }

    private static void AddWheatSheaves(SurfaceTool shaded, Vector3 pos, uint hash)
    {
        Color wheatGold = Color.FromHtml("#BE9F54");
        Color wheatStem = Color.FromHtml("#9E8040");
        Color tieBand = Color.FromHtml("#7D552E");

        ReadOnlySpan<(float Dx, float Dz)> sheaves = [(-0.10f, -0.06f), (0.10f, -0.04f), (0.0f, 0.10f)];
        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;
        foreach ((float dx, float dz) in sheaves)
        {
            Vector3 sp = pos + new Vector3(dx * flip, 0.0f, dz);
            HexMeshBuilder.AddPrism(shaded, sp, 0.05f, 0.12f, 5, wheatStem, wheatStem);
            HexMeshBuilder.AddBox(shaded, sp + new Vector3(0.0f, 0.07f, 0.0f), new Vector3(0.09f, 0.025f, 0.09f), tieBand, tieBand);
            HexMeshBuilder.AddCone(shaded, sp + new Vector3(0.0f, 0.11f, 0.0f), 0.08f, 0.10f, 6, wheatGold);
        }
    }

    private static void AddCattleHerd(SurfaceTool shaded, Vector3 pos, uint hash)
    {
        Color cowWhite = Color.FromHtml("#C4BEB0");
        Color cowBrown = Color.FromHtml("#6E4429");
        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;

        AddSingleCow(shaded, pos + new Vector3(-0.10f * flip, 0.0f, -0.06f), cowWhite, cowBrown);
        AddSingleCow(shaded, pos + new Vector3(0.11f * flip, 0.0f, 0.08f), cowBrown, cowWhite);
    }

    private static void AddSingleCow(SurfaceTool shaded, Vector3 p, Color coat, Color patch)
    {
        HexMeshBuilder.AddBox(shaded, p + new Vector3(0.0f, 0.07f, 0.0f), new Vector3(0.14f, 0.08f, 0.08f), coat, patch);
        HexMeshBuilder.AddBox(shaded, p + new Vector3(0.08f, 0.09f, 0.0f), new Vector3(0.06f, 0.06f, 0.06f), patch, coat);
    }

    private static void AddBananaCluster(SurfaceTool shaded, Vector3 pos)
    {
        AddPalmTree(shaded, pos + new Vector3(-0.04f, 0.0f, 0.0f), height: 0.30f, leanX: 0.04f, leanZ: 0.02f, seed: 11);
        Color bananaYellow = Color.FromHtml("#BEAA50");
        Color bananaWarm = Color.FromHtml("#A28C3C");
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.04f, 0.21f, 0.04f), new Vector3(0.07f, 0.08f, 0.06f), bananaYellow, bananaWarm);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.02f, 0.20f, -0.04f), new Vector3(0.06f, 0.08f, 0.06f), bananaYellow, bananaWarm);
    }

    private static void AddDatesBasket(SurfaceTool shaded, Vector3 pos)
    {
        Color basket = Color.FromHtml("#9B7245");
        Color datesAmber = Color.FromHtml("#6D3D24");
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(-0.07f, 0.0f, 0.04f), 0.075f, 0.08f, 6, basket, basket);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(-0.07f, 0.08f, 0.04f), 0.065f, 0.06f, 6, datesAmber);
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(0.08f, 0.0f, -0.05f), 0.065f, 0.07f, 6, basket, basket);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.08f, 0.07f, -0.05f), 0.055f, 0.05f, 6, datesAmber);
    }

    private static void AddGrapeVineyard(SurfaceTool shaded, Vector3 pos)
    {
        Color wood = Color.FromHtml("#6E4B32");
        Color leaf = Color.FromHtml("#557845");
        Color grapePurple = Color.FromHtml("#6E4378");

        for (int row = -1; row <= 1; row += 2)
        {
            float rz = row * 0.09f;
            HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.12f, 0.08f, rz), new Vector3(0.03f, 0.16f, 0.03f), wood, wood);
            HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.12f, 0.08f, rz), new Vector3(0.03f, 0.16f, 0.03f), wood, wood);
            HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.14f, rz), new Vector3(0.28f, 0.06f, 0.07f), leaf, leaf);
            HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.05f, 0.09f, rz), new Vector3(0.05f, 0.06f, 0.05f), grapePurple, grapePurple);
            HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.05f, 0.09f, rz), new Vector3(0.05f, 0.06f, 0.05f), grapePurple, grapePurple);
        }
    }

    private static void AddOreOutcrop(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, Color rock, Color vein, bool emissiveOre)
    {
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(-0.06f, 0.0f, -0.04f), 0.17f, 0.22f, 5, rock);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.10f, 0.0f, 0.08f), 0.12f, 0.16f, 5, rock);

        SurfaceTool oreSurf = emissiveOre ? emissive : shaded;
        HexMeshBuilder.AddBox(oreSurf, pos + new Vector3(-0.03f, 0.12f, 0.05f), new Vector3(0.06f, 0.06f, 0.06f), vein, vein);
        HexMeshBuilder.AddBox(oreSurf, pos + new Vector3(0.09f, 0.09f, 0.02f), new Vector3(0.05f, 0.05f, 0.05f), vein, vein);
    }

    private static void AddCrystalCluster(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, Color c1, Color c2)
    {
        Color rock = Color.FromHtml("#464E57");
        HexMeshBuilder.AddPrism(shaded, pos, 0.15f, 0.06f, 6, rock, rock);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(-0.05f, 0.05f, -0.03f), 0.055f, 0.22f, 5, c1);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.06f, 0.05f, 0.04f), 0.048f, 0.18f, 5, c2);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.01f, 0.05f, 0.08f), 0.040f, 0.14f, 4, c1);
    }

    private static void AddSpicesStall(SurfaceTool shaded, Vector3 pos)
    {
        Color crate = Color.FromHtml("#7A5233");
        Color crimson = Color.FromHtml("#A64C42");
        Color saffron = Color.FromHtml("#B88940");
        Color cinnamon = Color.FromHtml("#8C5532");

        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.04f, 0.0f), new Vector3(0.26f, 0.07f, 0.16f), crate, crate);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(-0.08f, 0.07f, 0.0f), 0.055f, 0.07f, 6, crimson);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.0f, 0.07f, 0.0f), 0.055f, 0.08f, 6, saffron);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.08f, 0.07f, 0.0f), 0.055f, 0.065f, 6, cinnamon);
    }

    private static void AddAncientRuins(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color stoneLight = Color.FromHtml("#B5A88F");
        Color stoneDark = Color.FromHtml("#847863");
        Color runeGlow = Color.FromHtml("#4B9DA8");

        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(-0.11f, 0.0f, -0.05f), 0.04f, 0.22f, 6, stoneLight, stoneDark);
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(0.11f, 0.0f, -0.05f), 0.04f, 0.22f, 6, stoneLight, stoneDark);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.23f, -0.05f), new Vector3(0.28f, 0.05f, 0.08f), stoneLight, stoneDark);
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(-0.08f, 0.0f, 0.10f), 0.038f, 0.12f, 6, stoneLight, stoneDark);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(0.08f, 0.09f, 0.09f), new Vector3(0.05f, 0.18f, 0.05f), runeGlow, runeGlow);
    }

    private static void AddStoneQuarryBlocks(SurfaceTool shaded, Vector3 pos)
    {
        Color stoneTop = Color.FromHtml("#9EA5AE");
        Color stoneSide = Color.FromHtml("#737A83");
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.07f, 0.06f, 0.0f), new Vector3(0.14f, 0.12f, 0.14f), stoneTop, stoneSide);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.09f, 0.05f, 0.05f), new Vector3(0.11f, 0.10f, 0.11f), stoneTop, stoneSide);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.02f, 0.15f, 0.02f), new Vector3(0.10f, 0.08f, 0.10f), stoneTop, stoneSide);
    }

    private static void AddHardwoodLogs(SurfaceTool shaded, Vector3 pos)
    {
        Color bark = Color.FromHtml("#5B3D28");
        Color cutEnd = Color.FromHtml("#B3906B");
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.035f, -0.04f), new Vector3(0.22f, 0.06f, 0.06f), bark, cutEnd);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.035f, 0.04f), new Vector3(0.22f, 0.06f, 0.06f), bark, cutEnd);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.090f, 0.0f), new Vector3(0.20f, 0.055f, 0.055f), bark, cutEnd);
    }

    private static void AddCoalMound(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color coalDark = Color.FromHtml("#272C34");
        Color coalFacet = Color.FromHtml("#3D4550");
        Color ember = Color.FromHtml("#C8682B");

        HexMeshBuilder.AddCone(shaded, pos, 0.17f, 0.16f, 6, coalDark);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.09f, 0.0f, 0.06f), 0.11f, 0.11f, 5, coalFacet);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(-0.04f, 0.08f, 0.05f), new Vector3(0.04f, 0.03f, 0.04f), ember, ember);
    }

    private static void AddOilDerrickAndPool(SurfaceTool shaded, Vector3 pos)
    {
        Color oilBlack = Color.FromHtml("#20242A");
        Color steel = Color.FromHtml("#555E68");
        Color accent = Color.FromHtml("#B28442");

        HexMeshBuilder.AddFlatDisc(shaded, pos + new Vector3(-0.05f, 0.0f, 0.05f), 0.15f, pos.Y + 0.015f, 9, oilBlack);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.07f, 0.0f, -0.04f), 0.08f, 0.24f, 4, steel);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.07f, 0.24f, -0.04f), new Vector3(0.14f, 0.03f, 0.04f), accent, steel);
    }

    private static void AddGeothermalGeyser(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color rim = Color.FromHtml("#9DA5AE");
        Color cyanGlow = Color.FromHtml("#4B9AA6");
        Color steam = Color.FromHtml("#B6C0C6");

        HexMeshBuilder.AddPrism(shaded, pos, 0.16f, 0.05f, 7, rim, Color.FromHtml("#646D77"));
        HexMeshBuilder.AddFlatDisc(emissive, pos, 0.11f, pos.Y + 0.055f, 8, cyanGlow);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, pos + new Vector3(0.0f, 0.16f, 0.0f), new Vector3(0.09f, 0.08f, 0.09f), 1, steam, cyanGlow);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, pos + new Vector3(0.04f, 0.28f, -0.02f), new Vector3(0.11f, 0.09f, 0.11f), 1, steam, rim);
    }

    // -------------------------------------------------------------------------
    // TILE IMPROVEMENTS (#28)
    // -------------------------------------------------------------------------

}
