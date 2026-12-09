using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Playful, lovingly detailed low-poly 3D prop builder for rich climate biomes (oases, desert dunes,
/// tropical jungles, wildflower plains, mossy marshes, tundra, glaciers, glowing volcanoes, coral reefs),
/// marine wildlife (breaching whales, circling sharks, tuna schools), and natural resource mini-figures.
/// </summary>
internal static class BiomePropMeshBuilder
{
    public static void AddBiomeProps(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        TerrainKind terrain,
        Vector3 tileTop,
        int seed,
        bool leaveCenterClear)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        switch (terrain)
        {
            case TerrainKind.Plains:
                AddPlainsWildflowers(shadedSurface, tileTop, seed, leaveCenterClear);
                break;
            case TerrainKind.Desert:
                AddDesertAccents(shadedSurface, tileTop, seed, leaveCenterClear);
                break;
            case TerrainKind.DesertDunes:
                AddDesertDunes(shadedSurface, tileTop, seed, leaveCenterClear);
                break;
            case TerrainKind.Oasis:
                AddOasisPalms(shadedSurface, emissiveSurface, tileTop, seed, leaveCenterClear);
                break;
            case TerrainKind.Jungle:
                AddJungleCanopy(shadedSurface, tileTop, seed, leaveCenterClear);
                break;
            case TerrainKind.Marsh:
                AddMarshWetlands(shadedSurface, tileTop, seed, leaveCenterClear);
                break;
            case TerrainKind.Tundra:
                AddTundraFrostPines(shadedSurface, tileTop, seed, leaveCenterClear);
                break;
            case TerrainKind.Snow:
                AddSnowDrifts(shadedSurface, tileTop, seed, leaveCenterClear);
                break;
            case TerrainKind.Glacier:
                AddGlacierSpires(shadedSurface, emissiveSurface, tileTop, seed);
                break;
            case TerrainKind.Volcano:
                AddVolcanoCrater(shadedSurface, emissiveSurface, tileTop, seed);
                break;
            case TerrainKind.CoralReef:
                AddCoralReefClusters(shadedSurface, emissiveSurface, tileTop, seed);
                break;
        }
    }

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

    private static void AddPlainsWildflowers(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear)
    {
        uint h = unchecked((uint)seed);
        Color stemGreen = Color.FromHtml("#4D9B24");
        Color[] petalColors =
        [
            Color.FromHtml("#FDE047"), // sunny buttercup
            Color.FromHtml("#FFFDF7"), // daisy white
            Color.FromHtml("#F472B6"), // wild rose pink
            Color.FromHtml("#C084FC"), // meadow lavender
        ];

        int count = leaveCenterClear ? 4 : 7;
        for (int i = 0; i < count; i++)
        {
            uint s = NextHash(h ^ ((uint)i * 747796405u));
            float angle = ((s & 0xFF) / 255.0f) * MathF.Tau;
            float dist = leaveCenterClear
                ? 0.44f + (((s >> 8) & 0x3F) / 63.0f * 0.22f)
                : 0.14f + (((s >> 8) & 0x3F) / 63.0f * 0.52f);
            Vector3 p = tileTop + new Vector3(MathF.Cos(angle) * dist, 0.0f, MathF.Sin(angle) * dist);
            Color blossom = petalColors[(s >> 16) % (uint)petalColors.Length];

            HexMeshBuilder.AddCone(shaded, p, 0.045f, 0.065f, 5, stemGreen);
            HexMeshBuilder.AddBox(shaded, p + new Vector3(0.0f, 0.072f, 0.0f), new Vector3(0.055f, 0.030f, 0.055f), blossom, blossom);
        }
    }

    private static void AddDesertAccents(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear)
    {
        uint h = unchecked((uint)seed);
        Color sandStone = Color.FromHtml("#C48F45");
        Color sandStoneShade = Color.FromHtml("#9E6D2E");
        Color cactusGreen = Color.FromHtml("#3F8F45");
        Color cactusDark = Color.FromHtml("#2E6B33");

        float sign = (h & 1) == 0 ? 1.0f : -1.0f;
        Vector3 rockPos = tileTop + new Vector3(-0.36f * sign, 0.0f, -0.22f);
        HexMeshBuilder.AddPrism(shaded, rockPos, 0.11f, 0.08f, 5, sandStone, sandStoneShade);

        Vector3 cactusPos = tileTop + new Vector3((leaveCenterClear ? 0.45f : 0.26f) * sign, 0.0f, 0.24f);
        HexMeshBuilder.AddPrism(shaded, cactusPos, 0.036f, 0.18f, 6, cactusGreen, cactusDark);
        HexMeshBuilder.AddBox(shaded, cactusPos + new Vector3(0.055f, 0.11f, 0.0f), new Vector3(0.06f, 0.025f, 0.025f), cactusGreen, cactusDark);
        HexMeshBuilder.AddPrism(shaded, cactusPos + new Vector3(0.075f, 0.11f, 0.0f), 0.020f, 0.07f, 5, cactusGreen, cactusDark);
    }

    private static void AddDesertDunes(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear)
    {
        uint h = unchecked((uint)seed);
        Color sunlitSand = Color.FromHtml("#F9DF8B");
        Color shadowSand = Color.FromHtml("#C99B3B");
        float yaw = ((h & 0x3F) / 63.0f - 0.5f) * 0.70f;

        if (!leaveCenterClear)
        {
            AddSandDuneRidge(shaded, tileTop + new Vector3(-0.08f, -0.01f, -0.14f), 0.52f, 0.20f, 0.22f, yaw, sunlitSand, shadowSand);
            AddSandDuneRidge(shaded, tileTop + new Vector3(0.16f, -0.01f, 0.24f), 0.42f, 0.16f, 0.16f, yaw + 0.18f, sunlitSand, shadowSand);
        }
        else
        {
            AddSandDuneRidge(shaded, tileTop + new Vector3(-0.42f, -0.01f, -0.28f), 0.30f, 0.13f, 0.15f, yaw, sunlitSand, shadowSand);
            AddSandDuneRidge(shaded, tileTop + new Vector3(0.42f, -0.01f, 0.28f), 0.30f, 0.13f, 0.15f, yaw, sunlitSand, shadowSand);
        }
    }

    private static void AddSandDuneRidge(
        SurfaceTool shaded,
        Vector3 center,
        float halfLength,
        float halfWidth,
        float height,
        float yaw,
        Color sunlitColor,
        Color shadowColor)
    {
        float cos = MathF.Cos(yaw);
        float sin = MathF.Sin(yaw);
        Vector3 Rotate(float lx, float ly, float lz) =>
            center + new Vector3((lx * cos) - (lz * sin), ly, (lx * sin) + (lz * cos));

        Vector3 endL = Rotate(-halfLength, 0.0f, 0.0f);
        Vector3 endR = Rotate(halfLength, 0.0f, 0.0f);
        Vector3 midCrest = Rotate(0.0f, height, -halfWidth * 0.12f);
        Vector3 frontMid = Rotate(0.0f, 0.0f, halfWidth);
        Vector3 backMid = Rotate(0.0f, 0.0f, -halfWidth * 0.75f);

        // Windward sunlit slope (+Z side)
        HexMeshBuilder.AddFlatTriangle(shaded, endL, midCrest, frontMid, sunlitColor);
        HexMeshBuilder.AddFlatTriangle(shaded, frontMid, midCrest, endR, sunlitColor);

        // Steep leeward slipface (-Z side)
        HexMeshBuilder.AddFlatTriangle(shaded, endR, midCrest, backMid, shadowColor);
        HexMeshBuilder.AddFlatTriangle(shaded, backMid, midCrest, endL, shadowColor);
    }

    private static void AddOasisPalms(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, int seed, bool leaveCenterClear)
    {
        uint h = unchecked((uint)seed);
        Color poolDeep = Color.FromHtml("#06B6D4");
        Color poolGlow = Color.FromHtml("#67E8F9");
        Color rimGrass = Color.FromHtml("#65B832");
        Color stoneRim = Color.FromHtml("#B89C72");

        Vector3 poolCenter = leaveCenterClear ? tileTop + new Vector3(-0.32f, 0.0f, 0.24f) : tileTop + new Vector3(-0.04f, 0.0f, 0.04f);
        float poolRadius = leaveCenterClear ? 0.22f : 0.34f;
        HexMeshBuilder.AddFlatDisc(shaded, poolCenter, poolRadius * 1.24f, tileTop.Y + 0.010f, 10, rimGrass);
        HexMeshBuilder.AddFlatDisc(emissive, poolCenter, poolRadius, tileTop.Y + 0.016f, 10, poolDeep);
        HexMeshBuilder.AddFlatRing(emissive, poolCenter, poolRadius * 0.72f, poolRadius * 0.94f, tileTop.Y + 0.018f, 10, poolGlow with { A = 0.65f });
        HexMeshBuilder.AddBox(shaded, poolCenter + new Vector3(poolRadius * 0.95f, 0.03f, -poolRadius * 0.35f), new Vector3(0.10f, 0.06f, 0.09f), stoneRim, stoneRim);

        float flip = (h & 1) == 0 ? 1.0f : -1.0f;
        AddPalmTree(shaded, poolCenter + new Vector3(poolRadius * 0.75f * flip, 0.0f, -poolRadius * 0.70f), height: 0.42f, leanX: -0.10f * flip, leanZ: 0.08f, seed);
        AddPalmTree(shaded, poolCenter + new Vector3(-poolRadius * 0.85f * flip, 0.0f, poolRadius * 0.52f), height: 0.34f, leanX: 0.08f * flip, leanZ: -0.06f, seed + 17);
        if (!leaveCenterClear)
        {
            AddPalmTree(shaded, poolCenter + new Vector3(poolRadius * 0.55f * flip, 0.0f, poolRadius * 0.78f), height: 0.30f, leanX: -0.05f * flip, leanZ: -0.07f, seed + 43);
        }
    }

    private static void AddPalmTree(SurfaceTool shaded, Vector3 basePos, float height, float leanX, float leanZ, int seed)
    {
        Color trunkLight = Color.FromHtml("#9A6B3F");
        Color trunkDark = Color.FromHtml("#704B2A");
        Color frondBright = Color.FromHtml("#34B83A");
        Color frondDeep = Color.FromHtml("#1F8A2E");
        Color coconut = Color.FromHtml("#5C371C");

        const int segments = 4;
        Vector3 prev = basePos;
        for (int s = 1; s <= segments; s++)
        {
            float t = s / (float)segments;
            float curve = t * t;
            Vector3 next = basePos + new Vector3(leanX * curve, height * t, leanZ * curve);
            Vector3 mid = (prev + next) * 0.5f;
            float thick = MathF.Max(0.022f, 0.044f * (1.0f - (t * 0.45f)));
            HexMeshBuilder.AddBox(shaded, mid, new Vector3(thick, (height / segments) * 1.1f, thick), trunkLight, trunkDark);
            prev = next;
        }

        // Tiny coconuts tucked under crown
        HexMeshBuilder.AddBox(shaded, prev + new Vector3(0.025f, -0.025f, 0.015f), new Vector3(0.04f, 0.04f, 0.04f), coconut, coconut);
        HexMeshBuilder.AddBox(shaded, prev + new Vector3(-0.022f, -0.028f, -0.015f), new Vector3(0.038f, 0.038f, 0.038f), coconut, coconut);

        // 5 arching emerald palm fronds
        float baseYaw = ((uint)seed & 0xF) * 0.4f;
        for (int f = 0; f < 5; f++)
        {
            float a = baseYaw + (f * (MathF.Tau / 5.0f));
            float dx = MathF.Cos(a);
            float dz = MathF.Sin(a);
            float rx = -dz;
            float rz = dx;

            Vector3 tip = prev + new Vector3(dx * 0.24f, -0.05f, dz * 0.24f);
            Vector3 arch = prev + new Vector3(dx * 0.12f, 0.07f, dz * 0.12f);
            Vector3 sideL = arch + new Vector3(rx * 0.065f, -0.01f, rz * 0.065f);
            Vector3 sideR = arch - new Vector3(rx * 0.065f, 0.01f, rz * 0.065f);

            Color frondColor = (f & 1) == 0 ? frondBright : frondDeep;
            HexMeshBuilder.AddFlatTriangle(shaded, prev, tip, sideL, frondColor);
            HexMeshBuilder.AddFlatTriangle(shaded, prev, sideR, tip, frondColor);
        }
    }

    private static void AddJungleCanopy(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear)
    {
        Color trunkDark = Color.FromHtml("#4F331C");
        Color canopyDeep = Color.FromHtml("#146E33");
        Color canopyMid = Color.FromHtml("#1F9342");
        Color canopyBright = Color.FromHtml("#3AC24B");
        Color bloomCoral = Color.FromHtml("#FB7185");
        Color bloomGold = Color.FromHtml("#FACC15");

        ReadOnlySpan<(float Dx, float Dz, float H, float R)> trees = leaveCenterClear
            ?
            [
                (-0.46f, -0.20f, 0.34f, 0.20f),
                (-0.36f, 0.22f, 0.30f, 0.18f),
                (0.46f, 0.18f, 0.36f, 0.21f),
                (0.34f, -0.24f, 0.32f, 0.18f),
            ]
            :
            [
                (-0.32f, -0.22f, 0.38f, 0.24f),
                (0.28f, -0.20f, 0.35f, 0.22f),
                (0.02f, 0.24f, 0.42f, 0.25f),
                (-0.30f, 0.24f, 0.30f, 0.19f),
                (0.36f, 0.14f, 0.34f, 0.21f),
                (-0.04f, -0.34f, 0.31f, 0.19f),
                (-0.42f, 0.02f, 0.28f, 0.18f),
                (0.14f, 0.02f, 0.40f, 0.23f),
            ];

        for (int i = 0; i < trees.Length; i++)
        {
            (float dx, float dz, float h, float r) = trees[i];
            Vector3 p = tileTop + new Vector3(dx, 0.0f, dz);
            HexMeshBuilder.AddPrism(shaded, p, r * 0.24f, h * 0.65f, 5, trunkDark, trunkDark);
            Color topCol = i % 3 == 0 ? canopyBright : (i % 3 == 1 ? canopyMid : canopyDeep);
            HexMeshBuilder.AddFacetedCloudSphere(shaded, p + new Vector3(0.0f, h * 0.72f, 0.0f), new Vector3(r, r * 0.72f, r), 1, topCol, canopyDeep);
        }

        if (!leaveCenterClear)
        {
            AddPalmTree(shaded, tileTop + new Vector3(0.28f, 0.0f, 0.28f), height: 0.46f, leanX: 0.08f, leanZ: 0.06f, seed);
            AddPalmTree(shaded, tileTop + new Vector3(-0.24f, 0.0f, -0.04f), height: 0.42f, leanX: -0.07f, leanZ: 0.05f, seed + 13);
            HexMeshBuilder.AddBox(shaded, tileTop + new Vector3(-0.14f, 0.36f, -0.10f), new Vector3(0.045f, 0.04f, 0.045f), bloomCoral, bloomCoral);
            HexMeshBuilder.AddBox(shaded, tileTop + new Vector3(0.16f, 0.38f, 0.06f), new Vector3(0.040f, 0.04f, 0.040f), bloomGold, bloomGold);
        }
    }

    private static void AddMarshWetlands(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear)
    {
        uint h = unchecked((uint)seed);
        Color bogWater = Color.FromHtml("#1B6B73");
        Color mossLight = Color.FromHtml("#659B3E");
        Color reedGreen = Color.FromHtml("#4B7C38");
        Color cattailBrown = Color.FromHtml("#5E3A22");

        float flip = (h & 1) == 0 ? 1.0f : -1.0f;
        Vector3 poolA = tileTop + new Vector3(leaveCenterClear ? -0.36f * flip : -0.14f * flip, 0.0f, -0.14f);
        HexMeshBuilder.AddFlatDisc(shaded, poolA, 0.24f, tileTop.Y + 0.012f, 9, bogWater);
        if (!leaveCenterClear)
        {
            HexMeshBuilder.AddFlatDisc(shaded, tileTop + new Vector3(0.20f * flip, 0.0f, 0.18f), 0.20f, tileTop.Y + 0.012f, 9, bogWater);
        }

        HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.28f * flip, 0.0f, -0.20f), 0.16f, 0.07f, 6, mossLight);

        ReadOnlySpan<(float Dx, float Dz)> reeds = leaveCenterClear
            ? [(-0.46f * flip, 0.14f), (0.44f * flip, -0.22f)]
            : [(-0.28f * flip, 0.08f), (-0.20f * flip, 0.14f), (0.12f * flip, -0.26f), (0.30f * flip, 0.24f)];
        foreach ((float rx, float rz) in reeds)
        {
            Vector3 rp = tileTop + new Vector3(rx, 0.0f, rz);
            HexMeshBuilder.AddBox(shaded, rp + new Vector3(0.0f, 0.11f, 0.0f), new Vector3(0.018f, 0.22f, 0.018f), reedGreen, reedGreen);
            HexMeshBuilder.AddBox(shaded, rp + new Vector3(0.0f, 0.19f, 0.0f), new Vector3(0.032f, 0.055f, 0.032f), cattailBrown, cattailBrown);
        }
    }

    private static void AddTundraFrostPines(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear)
    {
        Color trunk = Color.FromHtml("#574131");
        Color frostPine = Color.FromHtml("#3C7066");
        Color snowTip = Color.FromHtml("#E2EFF8");
        Color rock = Color.FromHtml("#6B767E");

        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;
        Vector3 rockPos = tileTop + new Vector3(-0.28f * flip, 0.0f, 0.22f);
        HexMeshBuilder.AddPrism(shaded, rockPos, 0.12f, 0.09f, 5, rock, Color.FromHtml("#4B555D"));

        ReadOnlySpan<(float Dx, float Dz, float H)> pines = leaveCenterClear
            ? [(-0.44f * flip, -0.18f, 0.34f), (0.44f * flip, 0.16f, 0.32f)]
            : [(0.18f * flip, -0.16f, 0.36f), (-0.18f * flip, -0.24f, 0.28f), (0.24f * flip, 0.22f, 0.30f)];
        foreach ((float px, float pz, float ph) in pines)
        {
            Vector3 tp = tileTop + new Vector3(px, 0.0f, pz);
            HexMeshBuilder.AddPrism(shaded, tp, 0.035f, 0.08f, 5, trunk, trunk);
            HexMeshBuilder.AddCone(shaded, tp + new Vector3(0.0f, 0.06f, 0.0f), 0.14f, ph * 0.60f, 6, frostPine);
            HexMeshBuilder.AddCone(shaded, tp + new Vector3(0.0f, 0.06f + (ph * 0.38f), 0.0f), 0.10f, ph * 0.52f, 6, snowTip);
        }
    }

    private static void AddSnowDrifts(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear)
    {
        Color snowTop = Color.FromHtml("#F4FAFF");
        Color snowShade = Color.FromHtml("#C4D9EA");
        Color pine = Color.FromHtml("#2E5E5A");

        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;
        if (!leaveCenterClear)
        {
            HexMeshBuilder.AddFacetedCloudSphere(shaded, tileTop + new Vector3(-0.18f * flip, 0.01f, 0.12f), new Vector3(0.28f, 0.09f, 0.22f), 1, snowTop, snowShade);
        }

        Vector3 treePos = tileTop + new Vector3(0.30f * flip, 0.0f, -0.20f);
        HexMeshBuilder.AddCone(shaded, treePos + new Vector3(0.0f, 0.04f, 0.0f), 0.13f, 0.22f, 6, pine);
        HexMeshBuilder.AddCone(shaded, treePos + new Vector3(0.0f, 0.14f, 0.0f), 0.10f, 0.18f, 6, snowTop);
    }

    public static void AddMountainFoothills(SurfaceTool shaded, Vector3 tileTop, int seed)
    {
        ArgumentNullException.ThrowIfNull(shaded);

        uint h = unchecked((uint)seed);
        Color foothillRock = Color.FromHtml("#5B625C");
        Color foothillMoss = Color.FromHtml("#64724B");
        Color boulderDark = Color.FromHtml("#4A5158");
        Color alpinePine = Color.FromHtml("#25622B");

        // Broad stepped stone/moss foothill collar so mountain peaks sit organically in the terrain
        HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(0.0f, -0.02f, 0.0f), 0.74f, 0.08f, 7, foothillRock, foothillMoss);

        float flip = (h & 1) == 0 ? 1.0f : -1.0f;
        ReadOnlySpan<(float Dx, float Dz, float R, float H)> crags =
        [
            (-0.46f * flip, -0.22f, 0.26f, 0.24f),
            (0.44f * flip, -0.18f, 0.22f, 0.20f),
            (-0.34f * flip, 0.36f, 0.24f, 0.21f),
            (0.38f * flip, 0.32f, 0.20f, 0.17f),
        ];
        for (int i = 0; i < crags.Length; i++)
        {
            (float dx, float dz, float r, float ch) = crags[i];
            HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(dx, 0.03f, dz), r, ch, 5, (i & 1) == 0 ? foothillRock : boulderDark);
        }

        // Tiny alpine pines tucked among the lower foothills
        HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.56f * flip, 0.04f, 0.12f), 0.09f, 0.20f, 5, alpinePine);
        HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.52f * flip, 0.04f, 0.08f), 0.08f, 0.18f, 5, alpinePine);
    }

    private static void AddGlacierSpires(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, int seed)
    {
        Color iceLight = Color.FromHtml("#E0F2FE");
        Color iceMid = Color.FromHtml("#7DD3FC");
        Color iceDeep = Color.FromHtml("#0284C7");
        Color iceShelf = Color.FromHtml("#BAE6FD");
        Color iceGlow = Color.FromHtml("#38BDF8");

        // Broad crystalline ice-shelf apron blending glacier spires into surrounding snow/coast
        HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(0.0f, -0.02f, 0.0f), 0.72f, 0.09f, 6, iceShelf, iceMid);

        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;
        HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.10f * flip, 0.04f, -0.06f), 0.44f, 0.72f, 5, iceMid);
        HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.28f * flip, 0.04f, 0.18f), 0.32f, 0.50f, 5, iceLight);
        HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.34f * flip, 0.03f, 0.24f), 0.26f, 0.38f, 4, iceDeep);
        HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.36f * flip, 0.03f, -0.26f), 0.22f, 0.30f, 4, iceLight);
        HexMeshBuilder.AddFlatRing(emissive, tileTop, 0.36f, 0.48f, tileTop.Y + 0.016f, 6, iceGlow with { A = 0.38f });
    }

    private static void AddVolcanoCrater(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, int seed)
    {
        Color basaltDark = Color.FromHtml("#362F2D");
        Color basaltWarm = Color.FromHtml("#524540");
        Color ashFoothill = Color.FromHtml("#4A403C");
        Color lavaCore = Color.FromHtml("#FF5500");
        Color lavaBright = Color.FromHtml("#FFB800");
        Color smokeMid = Color.FromHtml("#CBD5E1");
        Color smokeDark = Color.FromHtml("#64748B");

        // Broad dark basalt & ash foothill apron + flanking volcanic boulders
        HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(0.0f, -0.02f, 0.0f), 0.76f, 0.08f, 7, ashFoothill, basaltDark);
        float drift = (seed & 1) == 0 ? 1.0f : -1.0f;
        HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.48f * drift, 0.03f, 0.22f), 0.22f, 0.20f, 5, basaltWarm);
        HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.50f * drift, 0.03f, -0.18f), 0.20f, 0.18f, 5, basaltDark);

        const int sides = 7;
        const float baseR = 0.62f;
        const float rimR = 0.24f;
        const float craterH = 0.66f;
        float rimY = tileTop.Y + craterH;

        for (int i = 0; i < sides; i++)
        {
            float a0 = MathF.Tau * i / sides;
            float a1 = MathF.Tau * ((i + 1) % sides) / sides;

            var b0 = new Vector3(tileTop.X + (baseR * MathF.Cos(a0)), tileTop.Y + 0.04f, tileTop.Z + (baseR * MathF.Sin(a0)));
            var b1 = new Vector3(tileTop.X + (baseR * MathF.Cos(a1)), tileTop.Y + 0.04f, tileTop.Z + (baseR * MathF.Sin(a1)));
            var t0 = new Vector3(tileTop.X + (rimR * MathF.Cos(a0)), rimY, tileTop.Z + (rimR * MathF.Sin(a0)));
            var t1 = new Vector3(tileTop.X + (rimR * MathF.Cos(a1)), rimY, tileTop.Z + (rimR * MathF.Sin(a1)));

            Color slopeCol = (i & 1) == 0 ? basaltDark : basaltWarm;
            HexMeshBuilder.AddFlatQuad(shaded, t1, t0, b0, b1, slopeCol);

            // Glowing molten lava stream trickling down two gullies
            if (i is 1 or 4)
            {
                Vector3 l0 = t0.Lerp(t1, 0.35f) + new Vector3(0.0f, 0.01f, 0.0f);
                Vector3 l1 = t0.Lerp(t1, 0.65f) + new Vector3(0.0f, 0.01f, 0.0f);
                Vector3 lb0 = b0.Lerp(b1, 0.42f).Lerp(l0, 0.38f) + new Vector3(0.0f, 0.015f, 0.0f);
                Vector3 lb1 = b0.Lerp(b1, 0.58f).Lerp(l1, 0.38f) + new Vector3(0.0f, 0.015f, 0.0f);
                HexMeshBuilder.AddFlatQuad(emissive, l1, l0, lb0, lb1, lavaCore);
            }
        }

        // Glowing molten caldera pool at crater summit
        HexMeshBuilder.AddFlatDisc(emissive, tileTop, rimR * 0.90f, rimY - 0.01f, sides, lavaCore);
        HexMeshBuilder.AddFlatDisc(emissive, tileTop, rimR * 0.52f, rimY + 0.005f, sides, lavaBright);

        // Subtle airy volcanic steam wisps drifting gently above the crater
        Color steamTop = Color.FromHtml("#E2E8F0");
        Color steamSoft = Color.FromHtml("#94A3B8");
        HexMeshBuilder.AddFacetedCloudSphere(shaded, tileTop + new Vector3(0.03f * drift, craterH + 0.16f, 0.01f), new Vector3(0.09f, 0.06f, 0.09f), 1, steamTop, steamSoft);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, tileTop + new Vector3(0.11f * drift, craterH + 0.31f, -0.04f), new Vector3(0.11f, 0.07f, 0.10f), 1, steamTop, steamSoft);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, tileTop + new Vector3(0.20f * drift, craterH + 0.45f, -0.08f), new Vector3(0.07f, 0.05f, 0.07f), 1, steamTop, steamSoft);
    }

    private static void AddCoralReefClusters(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, int seed)
    {
        uint h = unchecked((uint)seed);
        Color coralPink = Color.FromHtml("#FB7185");
        Color coralOrange = Color.FromHtml("#FB923C");
        Color coralCyan = Color.FromHtml("#22D3EE");
        Color reefSand = Color.FromHtml("#FDE68A");

        HexMeshBuilder.AddFlatRing(emissive, tileTop, 0.24f, 0.42f, tileTop.Y + 0.015f, 12, coralCyan with { A = 0.48f });
        HexMeshBuilder.AddFlatDisc(shaded, tileTop + new Vector3(-0.18f, 0.0f, 0.16f), 0.14f, tileTop.Y + 0.012f, 7, reefSand);

        ReadOnlySpan<(float Dx, float Dz, float H, Color Col)> corals =
        [
            (-0.24f, -0.18f, 0.11f, coralPink),
            (0.22f, -0.16f, 0.12f, coralOrange),
            (0.04f, 0.24f, 0.10f, coralCyan),
            (-0.14f, 0.26f, 0.09f, coralPink),
            (0.28f, 0.14f, 0.10f, coralOrange),
        ];

        float flip = (h & 1) == 0 ? 1.0f : -1.0f;
        for (int i = 0; i < corals.Length; i++)
        {
            (float dx, float dz, float ch, Color col) = corals[i];
            Vector3 cp = tileTop + new Vector3(dx * flip, 0.0f, dz);
            HexMeshBuilder.AddCone(emissive, cp + new Vector3(0.0f, 0.01f, 0.0f), 0.065f, ch, 5, col);
            HexMeshBuilder.AddBox(emissive, cp + new Vector3(0.03f, ch * 0.72f, 0.0f), new Vector3(0.04f, 0.04f, 0.04f), col, col);
        }
    }

    // -------------------------------------------------------------------------
    // SEA LIFE & NATURAL RESOURCE MINI-FIGURES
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

    public static void AddTileImprovementProps(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        TileImprovementKind improvement,
        ResourceDepositFlavor? depositFlavor,
        Vector3 tileTop,
        int seed,
        bool offsetFromCenter)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        if (improvement == TileImprovementKind.None)
        {
            return;
        }

        uint h = unchecked((uint)seed);
        Vector3 pos = offsetFromCenter
            ? tileTop + new Vector3(-0.34f, 0.0f, -0.24f)
            : tileTop;

        switch (improvement)
        {
            case TileImprovementKind.Mine:
                AddMineImprovement(shadedSurface, emissiveSurface, pos, depositFlavor, h);
                break;
            case TileImprovementKind.Farm:
                AddFarmImprovement(shadedSurface, pos, h);
                break;
            case TileImprovementKind.Plantation:
                AddPlantationImprovement(shadedSurface, pos, depositFlavor, h);
                break;
            case TileImprovementKind.OilWell:
                AddOilWellImprovement(shadedSurface, emissiveSurface, pos, h);
                break;
            case TileImprovementKind.FishingBoats:
                AddFishingBoatsImprovement(shadedSurface, emissiveSurface, pos, h);
                break;
        }
    }

    private static void AddMineImprovement(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 pos,
        ResourceDepositFlavor? depositFlavor,
        uint hash)
    {
        Color timberLight = Color.FromHtml("#9A6B3F");
        Color timberDark = Color.FromHtml("#5C371C");
        Color iron = Color.FromHtml("#475569");
        Color railSilver = Color.FromHtml("#94A3B8");
        Color tunnelDark = Color.FromHtml("#0F172A");
        Color lanternGlow = Color.FromHtml("#FDE047");

        Color oreColor = depositFlavor switch
        {
            ResourceDepositFlavor.Gold => Color.FromHtml("#FACC15"),
            ResourceDepositFlavor.Gems => Color.FromHtml("#EC4899"),
            ResourceDepositFlavor.Iron => Color.FromHtml("#93C5FD"),
            ResourceDepositFlavor.Uranium => Color.FromHtml("#A3E635"),
            ResourceDepositFlavor.Coal => Color.FromHtml("#1E293B"),
            _ => Color.FromHtml("#CBD5E1"),
        };

        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;
        Vector3 shaftPos = pos + new Vector3(-0.10f * flip, 0.0f, -0.08f);

        // Timber shaft portal + dark adit opening
        HexMeshBuilder.AddBox(shaded, shaftPos + new Vector3(0.0f, 0.09f, 0.0f), new Vector3(0.18f, 0.18f, 0.14f), timberDark, tunnelDark);
        HexMeshBuilder.AddBox(shaded, shaftPos + new Vector3(0.0f, 0.08f, 0.06f), new Vector3(0.11f, 0.13f, 0.04f), tunnelDark, tunnelDark);

        // Wooden timber headframe tower + pulley wheel
        HexMeshBuilder.AddBox(shaded, shaftPos + new Vector3(-0.07f, 0.19f, 0.0f), new Vector3(0.032f, 0.34f, 0.032f), timberLight, timberDark);
        HexMeshBuilder.AddBox(shaded, shaftPos + new Vector3(0.07f, 0.19f, 0.0f), new Vector3(0.032f, 0.34f, 0.032f), timberLight, timberDark);
        HexMeshBuilder.AddBox(shaded, shaftPos + new Vector3(0.0f, 0.36f, 0.0f), new Vector3(0.20f, 0.035f, 0.06f), timberLight, timberDark);
        HexMeshBuilder.AddPrism(shaded, shaftPos + new Vector3(0.0f, 0.38f, 0.0f), 0.055f, 0.03f, 8, iron, railSilver);

        // Glowing mine lantern hung under the headframe
        HexMeshBuilder.AddBox(emissive, shaftPos + new Vector3(0.09f, 0.16f, 0.07f), new Vector3(0.036f, 0.045f, 0.036f), lanternGlow, lanternGlow);

        // Steel rail tracks & tiny ore-filled mine cart
        Vector3 cartBase = pos + new Vector3(0.14f * flip, 0.0f, 0.14f);
        HexMeshBuilder.AddRibbonSegment(shaded, shaftPos + new Vector3(-0.03f, 0.018f, 0.04f), cartBase + new Vector3(0.10f * flip, 0.018f, 0.06f), 0.012f, 0.010f, railSilver, iron);
        HexMeshBuilder.AddRibbonSegment(shaded, shaftPos + new Vector3(0.03f, 0.018f, 0.04f), cartBase + new Vector3(0.16f * flip, 0.018f, 0.02f), 0.012f, 0.010f, railSilver, iron);

        HexMeshBuilder.AddBox(shaded, cartBase + new Vector3(0.0f, 0.065f, 0.0f), new Vector3(0.13f, 0.08f, 0.09f), iron, railSilver);
        SurfaceTool oreSurf = depositFlavor is ResourceDepositFlavor.Gold or ResourceDepositFlavor.Gems or ResourceDepositFlavor.Uranium
            ? emissive
            : shaded;
        HexMeshBuilder.AddCone(oreSurf, cartBase + new Vector3(0.0f, 0.10f, 0.0f), 0.055f, 0.06f, 5, oreColor);

        // Side ore pile
        Vector3 pilePos = pos + new Vector3(0.24f * flip, 0.0f, -0.10f);
        HexMeshBuilder.AddCone(shaded, pilePos, 0.11f, 0.10f, 6, iron);
        HexMeshBuilder.AddBox(oreSurf, pilePos + new Vector3(0.0f, 0.07f, 0.02f), new Vector3(0.055f, 0.050f, 0.055f), oreColor, oreColor);
    }

    private static void AddFarmImprovement(SurfaceTool shaded, Vector3 pos, uint hash)
    {
        Color soilDark = Color.FromHtml("#78350F");
        Color cropGreen = Color.FromHtml("#4D9B24");
        Color cropGold = Color.FromHtml("#FACC15");
        Color barnRed = Color.FromHtml("#DC2626");
        Color barnShade = Color.FromHtml("#991B1B");
        Color trimWhite = Color.FromHtml("#F8FAFC");
        Color roofSlate = Color.FromHtml("#475569");
        Color siloMetal = Color.FromHtml("#CBD5E1");

        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;

        // Neat golden-green plowed crop rows
        for (int r = -2; r <= 1; r++)
        {
            float rz = r * 0.105f;
            Vector3 rowPos = pos + new Vector3(-0.12f * flip, 0.0f, rz + 0.05f);
            HexMeshBuilder.AddBox(shaded, rowPos + new Vector3(0.0f, 0.020f, 0.0f), new Vector3(0.42f, 0.025f, 0.060f), soilDark, soilDark);
            Color topCrop = (r & 1) == 0 ? cropGold : cropGreen;
            HexMeshBuilder.AddBox(shaded, rowPos + new Vector3(0.0f, 0.042f, 0.0f), new Vector3(0.40f, 0.028f, 0.045f), topCrop, cropGreen);
        }

        // Tiny red barn with white trim & pitched roof
        Vector3 barnPos = pos + new Vector3(0.24f * flip, 0.0f, -0.14f);
        HexMeshBuilder.AddBox(shaded, barnPos + new Vector3(0.0f, 0.09f, 0.0f), new Vector3(0.20f, 0.16f, 0.16f), barnRed, barnShade);
        HexMeshBuilder.AddBox(shaded, barnPos + new Vector3(0.0f, 0.07f, 0.082f), new Vector3(0.08f, 0.11f, 0.015f), trimWhite, trimWhite);
        HexMeshBuilder.AddPrism(shaded, barnPos + new Vector3(0.0f, 0.17f, 0.0f), 0.135f, 0.09f, 4, roofSlate, barnShade);

        // Mini grain silo beside the barn
        Vector3 siloPos = barnPos + new Vector3(0.14f * flip, 0.0f, 0.04f);
        HexMeshBuilder.AddPrism(shaded, siloPos + new Vector3(0.0f, 0.01f, 0.0f), 0.055f, 0.21f, 8, siloMetal, roofSlate);
        HexMeshBuilder.AddCone(shaded, siloPos + new Vector3(0.0f, 0.22f, 0.0f), 0.060f, 0.06f, 8, trimWhite);
    }

    private static void AddPlantationImprovement(
        SurfaceTool shaded,
        Vector3 pos,
        ResourceDepositFlavor? depositFlavor,
        uint hash)
    {
        Color wood = Color.FromHtml("#78350F");
        Color leafBright = Color.FromHtml("#3AC24B");
        Color leafDeep = Color.FromHtml("#1F8A2E");
        Color shedWall = Color.FromHtml("#E7D6B5");
        Color shedRoof = Color.FromHtml("#B45309");

        bool isVineyard = depositFlavor == ResourceDepositFlavor.Grapes;
        Color fruitColor = depositFlavor switch
        {
            ResourceDepositFlavor.Grapes => Color.FromHtml("#7E22CE"),
            ResourceDepositFlavor.Bananas => Color.FromHtml("#FDE047"),
            ResourceDepositFlavor.Dates => Color.FromHtml("#D97706"),
            ResourceDepositFlavor.Spices => Color.FromHtml("#EF4444"),
            _ => Color.FromHtml("#84CC16"),
        };

        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;

        if (isVineyard)
        {
            // Tidy vineyard trellises with purple grape clusters
            for (int r = -1; r <= 1; r++)
            {
                float rz = r * 0.14f;
                Vector3 rowCenter = pos + new Vector3(-0.06f * flip, 0.0f, rz);
                HexMeshBuilder.AddBox(shaded, rowCenter + new Vector3(-0.19f, 0.08f, 0.0f), new Vector3(0.025f, 0.16f, 0.025f), wood, wood);
                HexMeshBuilder.AddBox(shaded, rowCenter + new Vector3(0.0f, 0.08f, 0.0f), new Vector3(0.025f, 0.16f, 0.025f), wood, wood);
                HexMeshBuilder.AddBox(shaded, rowCenter + new Vector3(0.19f, 0.08f, 0.0f), new Vector3(0.025f, 0.16f, 0.025f), wood, wood);
                HexMeshBuilder.AddBox(shaded, rowCenter + new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.42f, 0.065f, 0.075f), leafBright, leafDeep);
                HexMeshBuilder.AddBox(shaded, rowCenter + new Vector3(-0.10f, 0.09f, 0.02f), new Vector3(0.048f, 0.058f, 0.048f), fruitColor, fruitColor);
                HexMeshBuilder.AddBox(shaded, rowCenter + new Vector3(0.10f, 0.09f, 0.02f), new Vector3(0.048f, 0.058f, 0.048f), fruitColor, fruitColor);
            }
        }
        else
        {
            // Neat orchard rows with leafy canopies & colorful harvest fruit
            for (int r = -1; r <= 1; r += 2)
            {
                for (int c = -1; c <= 1; c++)
                {
                    Vector3 treePos = pos + new Vector3((c * 0.16f) - (0.06f * flip), 0.0f, r * 0.13f);
                    HexMeshBuilder.AddPrism(shaded, treePos, 0.026f, 0.10f, 5, wood, wood);
                    HexMeshBuilder.AddFacetedCloudSphere(shaded, treePos + new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.09f, 0.075f, 0.09f), 1, leafBright, leafDeep);
                    HexMeshBuilder.AddBox(shaded, treePos + new Vector3(0.03f, 0.12f, 0.05f), new Vector3(0.036f, 0.036f, 0.036f), fruitColor, fruitColor);
                }
            }
        }

        // Small plantation packing shed & harvest crate
        Vector3 shedPos = pos + new Vector3(0.28f * flip, 0.0f, 0.16f);
        HexMeshBuilder.AddBox(shaded, shedPos + new Vector3(0.0f, 0.065f, 0.0f), new Vector3(0.14f, 0.12f, 0.12f), shedWall, wood);
        HexMeshBuilder.AddCone(shaded, shedPos + new Vector3(0.0f, 0.12f, 0.0f), 0.11f, 0.075f, 4, shedRoof);
    }

    private static void AddOilWellImprovement(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, uint hash)
    {
        Color padSlate = Color.FromHtml("#64748B");
        Color steelDark = Color.FromHtml("#334155");
        Color beamAmber = Color.FromHtml("#F59E0B");
        Color tankSilver = Color.FromHtml("#CBD5E1");
        Color oilBlack = Color.FromHtml("#0F172A");
        Color beaconCyan = Color.FromHtml("#22D3EE");

        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;

        // Concrete well pad & oil sump
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(0.0f, 0.005f, 0.0f), 0.28f, 0.025f, 6, padSlate, steelDark);
        HexMeshBuilder.AddFlatDisc(shaded, pos + new Vector3(-0.12f * flip, 0.0f, 0.06f), 0.11f, pos.Y + 0.032f, 8, oilBlack);

        // Steel A-frame Samson post + nodding pumpjack walking beam
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.02f * flip, 0.13f, -0.03f), new Vector3(0.05f, 0.22f, 0.05f), steelDark, padSlate);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.02f * flip, 0.13f, 0.03f), new Vector3(0.05f, 0.22f, 0.05f), steelDark, padSlate);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.02f * flip, 0.25f, 0.0f), new Vector3(0.32f, 0.045f, 0.065f), beamAmber, steelDark);
        // Horsehead & pump rod dipping into wellhead
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.14f * flip, 0.22f, 0.0f), new Vector3(0.06f, 0.11f, 0.075f), beamAmber, steelDark);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.14f * flip, 0.11f, 0.0f), new Vector3(0.022f, 0.18f, 0.022f), tankSilver, steelDark);
        // Counterweight block
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.16f * flip, 0.18f, 0.0f), new Vector3(0.09f, 0.10f, 0.09f), steelDark, beamAmber);

        // Storage tank + glowing status beacon
        Vector3 tankPos = pos + new Vector3(0.22f * flip, 0.0f, -0.14f);
        HexMeshBuilder.AddPrism(shaded, tankPos + new Vector3(0.0f, 0.02f, 0.0f), 0.085f, 0.15f, 8, tankSilver, padSlate);
        HexMeshBuilder.AddBox(emissive, tankPos + new Vector3(0.0f, 0.19f, 0.0f), new Vector3(0.04f, 0.04f, 0.04f), beaconCyan, beaconCyan);
    }

    private static void AddFishingBoatsImprovement(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, uint hash)
    {
        Color hullWood = Color.FromHtml("#92400E");
        Color hullDark = Color.FromHtml("#5C2D12");
        Color cabinWhite = Color.FromHtml("#F8FAFC");
        Color trimCyan = Color.FromHtml("#22D3EE");
        Color netAmber = Color.FromHtml("#F59E0B");
        Color buoyRed = Color.FromHtml("#EF4444");
        Color lanternGold = Color.FromHtml("#FDE047");
        Color wakeWhite = Color.FromHtml("#E0F2FE");

        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;
        Vector3 boatPos = pos + new Vector3(-0.08f * flip, 0.0f, -0.04f);

        // Foam wake ring under boat
        HexMeshBuilder.AddFlatRing(emissive, boatPos, 0.16f, 0.22f, boatPos.Y + 0.018f, 12, wakeWhite with { A = 0.70f });

        // Cute miniature wooden fishing boat + white wheelhouse + cyan trim + mast + amber nets
        HexMeshBuilder.AddBox(shaded, boatPos + new Vector3(0.0f, 0.048f, 0.0f), new Vector3(0.30f, 0.065f, 0.13f), hullWood, hullDark);
        HexMeshBuilder.AddBox(shaded, boatPos + new Vector3(0.16f * flip, 0.056f, 0.0f), new Vector3(0.08f, 0.055f, 0.07f), hullWood, hullDark);
        HexMeshBuilder.AddBox(emissive, boatPos + new Vector3(0.0f, 0.082f, 0.0f), new Vector3(0.28f, 0.016f, 0.136f), trimCyan, trimCyan);
        HexMeshBuilder.AddBox(shaded, boatPos + new Vector3(-0.04f * flip, 0.135f, 0.0f), new Vector3(0.11f, 0.095f, 0.09f), cabinWhite, trimCyan);
        HexMeshBuilder.AddBox(shaded, boatPos + new Vector3(0.08f * flip, 0.105f, 0.0f), new Vector3(0.075f, 0.045f, 0.075f), netAmber, hullWood);
        HexMeshBuilder.AddBox(shaded, boatPos + new Vector3(0.04f * flip, 0.20f, 0.0f), new Vector3(0.022f, 0.18f, 0.022f), hullWood, hullDark);

        // Bobbing red & white navigation buoy with glowing beacon
        Vector3 buoyPos = pos + new Vector3(0.26f * flip, 0.0f, 0.18f);
        HexMeshBuilder.AddPrism(shaded, buoyPos + new Vector3(0.0f, 0.01f, 0.0f), 0.060f, 0.085f, 6, buoyRed, cabinWhite);
        HexMeshBuilder.AddCone(shaded, buoyPos + new Vector3(0.0f, 0.095f, 0.0f), 0.040f, 0.07f, 6, cabinWhite);
        HexMeshBuilder.AddBox(emissive, buoyPos + new Vector3(0.0f, 0.175f, 0.0f), new Vector3(0.036f, 0.036f, 0.036f), lanternGold, lanternGold);
    }

    private static uint NextHash(uint x)
    {
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        return x;
    }
}
