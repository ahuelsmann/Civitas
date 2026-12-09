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
                AddOreOutcrop(shadedSurface, emissiveSurface, pos, Color.FromHtml("#57534E"), Color.FromHtml("#FACC15"), emissiveOre: true);
                break;
            case ResourceDepositFlavor.Gems:
                AddCrystalCluster(shadedSurface, emissiveSurface, pos, Color.FromHtml("#EC4899"), Color.FromHtml("#A855F7"));
                break;
            case ResourceDepositFlavor.Spices:
                AddSpicesStall(shadedSurface, pos);
                break;
            case ResourceDepositFlavor.AncientRuins:
                AddAncientRuins(shadedSurface, emissiveSurface, pos);
                break;
            case ResourceDepositFlavor.Iron:
                AddOreOutcrop(shadedSurface, emissiveSurface, pos, Color.FromHtml("#475569"), Color.FromHtml("#93C5FD"), emissiveOre: false);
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
                AddCrystalCluster(shadedSurface, emissiveSurface, pos, Color.FromHtml("#84CC16"), Color.FromHtml("#BEF264"));
                break;
            case ResourceDepositFlavor.GeothermalVent:
                AddGeothermalGeyser(shadedSurface, emissiveSurface, pos);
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

        Color whaleBack = Color.FromHtml("#1E3A8A");
        Color whaleMid = Color.FromHtml("#2563EB");
        Color whaleBelly = Color.FromHtml("#93C5FD");
        Color mistSoft = Color.FromHtml("#BAE6FD");
        Color rippleBlue = Color.FromHtml("#38BDF8");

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

        Color finDark = Color.FromHtml("#334155");
        Color finEdge = Color.FromHtml("#64748B");
        Color wakeSoft = Color.FromHtml("#60A5FA");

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
        Color tunaTop = Color.FromHtml("#0284C7");
        Color tunaSilver = Color.FromHtml("#E0F2FE");
        Color ripple = Color.FromHtml("#38BDF8");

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
        Color fishGold = Color.FromHtml("#F59E0B");
        Color fishSilver = Color.FromHtml("#E2E8F0");
        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;

        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.06f * flip, 0.06f, -0.05f), new Vector3(0.11f, 0.055f, 0.045f), fishGold, fishSilver);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.07f * flip, 0.09f, 0.06f), new Vector3(0.10f, 0.050f, 0.040f), fishSilver, fishGold);
    }

    private static void AddPearlsFigure(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color shellOuter = Color.FromHtml("#F472B6");
        Color shellInner = Color.FromHtml("#FCE7F3");
        Color pearlGlow = Color.FromHtml("#FFFBEB");

        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.16f, pos.Y + 0.025f, 8, shellOuter);
        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.12f, pos.Y + 0.030f, 8, shellInner);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.12f, -0.10f), new Vector3(0.20f, 0.14f, 0.04f), shellOuter, shellInner);
        HexMeshBuilder.AddFacetedCloudSphere(emissive, pos + new Vector3(0.0f, 0.08f, 0.01f), new Vector3(0.065f, 0.065f, 0.065f), 1, pearlGlow, pearlGlow);
    }

    private static void AddWheatSheaves(SurfaceTool shaded, Vector3 pos, uint hash)
    {
        Color wheatGold = Color.FromHtml("#FACC15");
        Color wheatStem = Color.FromHtml("#CA8A04");
        Color tieBand = Color.FromHtml("#B45309");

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
        Color cowWhite = Color.FromHtml("#FAF7F0");
        Color cowBrown = Color.FromHtml("#78350F");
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
        Color bananaYellow = Color.FromHtml("#FDE047");
        Color bananaWarm = Color.FromHtml("#EAB308");
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.04f, 0.21f, 0.04f), new Vector3(0.07f, 0.08f, 0.06f), bananaYellow, bananaWarm);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.02f, 0.20f, -0.04f), new Vector3(0.06f, 0.08f, 0.06f), bananaYellow, bananaWarm);
    }

    private static void AddDatesBasket(SurfaceTool shaded, Vector3 pos)
    {
        Color basket = Color.FromHtml("#B45309");
        Color datesAmber = Color.FromHtml("#7C2D12");
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(-0.07f, 0.0f, 0.04f), 0.075f, 0.08f, 6, basket, basket);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(-0.07f, 0.08f, 0.04f), 0.065f, 0.06f, 6, datesAmber);
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(0.08f, 0.0f, -0.05f), 0.065f, 0.07f, 6, basket, basket);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.08f, 0.07f, -0.05f), 0.055f, 0.05f, 6, datesAmber);
    }

    private static void AddGrapeVineyard(SurfaceTool shaded, Vector3 pos)
    {
        Color wood = Color.FromHtml("#78350F");
        Color leaf = Color.FromHtml("#4D9B24");
        Color grapePurple = Color.FromHtml("#7E22CE");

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
        Color rock = Color.FromHtml("#334155");
        HexMeshBuilder.AddPrism(shaded, pos, 0.15f, 0.06f, 6, rock, rock);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(-0.05f, 0.05f, -0.03f), 0.055f, 0.22f, 5, c1);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.06f, 0.05f, 0.04f), 0.048f, 0.18f, 5, c2);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.01f, 0.05f, 0.08f), 0.040f, 0.14f, 4, c1);
    }

    private static void AddSpicesStall(SurfaceTool shaded, Vector3 pos)
    {
        Color crate = Color.FromHtml("#92400E");
        Color crimson = Color.FromHtml("#EF4444");
        Color saffron = Color.FromHtml("#F59E0B");
        Color cinnamon = Color.FromHtml("#B45309");

        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.04f, 0.0f), new Vector3(0.26f, 0.07f, 0.16f), crate, crate);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(-0.08f, 0.07f, 0.0f), 0.055f, 0.07f, 6, crimson);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.0f, 0.07f, 0.0f), 0.055f, 0.08f, 6, saffron);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.08f, 0.07f, 0.0f), 0.055f, 0.065f, 6, cinnamon);
    }

    private static void AddAncientRuins(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color stoneLight = Color.FromHtml("#D6C7A9");
        Color stoneDark = Color.FromHtml("#9E8E72");
        Color runeGlow = Color.FromHtml("#22D3EE");

        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(-0.11f, 0.0f, -0.05f), 0.04f, 0.22f, 6, stoneLight, stoneDark);
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(0.11f, 0.0f, -0.05f), 0.04f, 0.22f, 6, stoneLight, stoneDark);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.23f, -0.05f), new Vector3(0.28f, 0.05f, 0.08f), stoneLight, stoneDark);
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(-0.08f, 0.0f, 0.10f), 0.038f, 0.12f, 6, stoneLight, stoneDark);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(0.08f, 0.09f, 0.09f), new Vector3(0.05f, 0.18f, 0.05f), runeGlow, runeGlow);
    }

    private static void AddStoneQuarryBlocks(SurfaceTool shaded, Vector3 pos)
    {
        Color stoneTop = Color.FromHtml("#CBD5E1");
        Color stoneSide = Color.FromHtml("#94A3B8");
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.07f, 0.06f, 0.0f), new Vector3(0.14f, 0.12f, 0.14f), stoneTop, stoneSide);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.09f, 0.05f, 0.05f), new Vector3(0.11f, 0.10f, 0.11f), stoneTop, stoneSide);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.02f, 0.15f, 0.02f), new Vector3(0.10f, 0.08f, 0.10f), stoneTop, stoneSide);
    }

    private static void AddHardwoodLogs(SurfaceTool shaded, Vector3 pos)
    {
        Color bark = Color.FromHtml("#5C3317");
        Color cutEnd = Color.FromHtml("#D4A373");
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.035f, -0.04f), new Vector3(0.22f, 0.06f, 0.06f), bark, cutEnd);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.035f, 0.04f), new Vector3(0.22f, 0.06f, 0.06f), bark, cutEnd);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.090f, 0.0f), new Vector3(0.20f, 0.055f, 0.055f), bark, cutEnd);
    }

    private static void AddCoalMound(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color coalDark = Color.FromHtml("#1E293B");
        Color coalFacet = Color.FromHtml("#334155");
        Color ember = Color.FromHtml("#F97316");

        HexMeshBuilder.AddCone(shaded, pos, 0.17f, 0.16f, 6, coalDark);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.09f, 0.0f, 0.06f), 0.11f, 0.11f, 5, coalFacet);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(-0.04f, 0.08f, 0.05f), new Vector3(0.04f, 0.03f, 0.04f), ember, ember);
    }

    private static void AddOilDerrickAndPool(SurfaceTool shaded, Vector3 pos)
    {
        Color oilBlack = Color.FromHtml("#0F172A");
        Color steel = Color.FromHtml("#475569");
        Color accent = Color.FromHtml("#F59E0B");

        HexMeshBuilder.AddFlatDisc(shaded, pos + new Vector3(-0.05f, 0.0f, 0.05f), 0.15f, pos.Y + 0.015f, 9, oilBlack);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.07f, 0.0f, -0.04f), 0.08f, 0.24f, 4, steel);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.07f, 0.24f, -0.04f), new Vector3(0.14f, 0.03f, 0.04f), accent, steel);
    }

    private static void AddGeothermalGeyser(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color rim = Color.FromHtml("#CBD5E1");
        Color cyanGlow = Color.FromHtml("#22D3EE");
        Color steam = Color.FromHtml("#ECFEFF");

        HexMeshBuilder.AddPrism(shaded, pos, 0.16f, 0.05f, 7, rim, Color.FromHtml("#64748B"));
        HexMeshBuilder.AddFlatDisc(emissive, pos, 0.11f, pos.Y + 0.055f, 8, cyanGlow);
        HexMeshBuilder.AddFacetedCloudSphere(emissive, pos + new Vector3(0.0f, 0.16f, 0.0f), new Vector3(0.09f, 0.08f, 0.09f), 1, steam, cyanGlow);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, pos + new Vector3(0.04f, 0.28f, -0.02f), new Vector3(0.11f, 0.09f, 0.11f), 1, steam, rim);
    }

    // -------------------------------------------------------------------------
    // TILE IMPROVEMENTS (#28)
    // -------------------------------------------------------------------------

}
