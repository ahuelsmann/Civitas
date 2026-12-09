using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Playful, lovingly detailed low-poly 3D prop builder for rich climate biomes (oases, desert dunes,
/// tropical jungles, wildflower plains, mossy marshes, tundra, glaciers, glowing volcanoes, coral reefs),
/// marine wildlife (breaching whales, circling sharks, tuna schools), and natural resource mini-figures.
/// </summary>
internal static partial class BiomePropMeshBuilder
{
    public static void AddBiomeProps(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        TerrainKind terrain,
        Vector3 tileTop,
        int seed,
        bool leaveCenterClear,
        TerrainVariant variant = default,
        PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        switch (terrain)
        {
            case TerrainKind.Grassland:
                AddGrasslandVariantProps(shadedSurface, tileTop, seed, leaveCenterClear, variant);
                break;
            case TerrainKind.Plains:
                AddPlainsVariantWildflowers(shadedSurface, tileTop, seed, leaveCenterClear, variant);
                break;
            case TerrainKind.Desert:
                AddDesertVariantAccents(shadedSurface, tileTop, seed, leaveCenterClear, variant, bodyKind);
                break;
            case TerrainKind.DesertDunes:
                AddDesertDunesVariant(shadedSurface, tileTop, seed, leaveCenterClear, variant, bodyKind);
                break;
            case TerrainKind.Oasis:
                AddOasisVariantPalms(shadedSurface, emissiveSurface, tileTop, seed, leaveCenterClear, variant);
                break;
            case TerrainKind.Jungle:
                AddJungleVariantCanopy(shadedSurface, tileTop, seed, leaveCenterClear, variant);
                break;
            case TerrainKind.Marsh:
                AddMarshVariantWetlands(shadedSurface, tileTop, seed, leaveCenterClear, variant);
                break;
            case TerrainKind.Tundra:
                AddTundraVariantFrostPines(shadedSurface, tileTop, seed, leaveCenterClear, variant);
                break;
            case TerrainKind.Snow:
                AddSnowVariantDrifts(shadedSurface, tileTop, seed, leaveCenterClear, variant);
                break;
            case TerrainKind.Glacier:
                AddGlacierVariantSpires(shadedSurface, emissiveSurface, tileTop, seed, variant);
                break;
            case TerrainKind.Volcano:
                AddVolcanoVariantCrater(shadedSurface, emissiveSurface, tileTop, seed, variant);
                break;
            case TerrainKind.CoralReef:
                AddCoralReefVariantClusters(shadedSurface, emissiveSurface, tileTop, seed, variant);
                break;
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

    public static void AddMountainFoothills(SurfaceTool shaded, Vector3 tileTop, int seed, PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial)
    {
        ArgumentNullException.ThrowIfNull(shaded);

        uint h = unchecked((uint)seed);
        bool isMoon = bodyKind == PlanetBodyKind.Moon;
        bool isMartian = bodyKind == PlanetBodyKind.DesertWorld;
        Color foothillRock = isMoon ? Color.FromHtml("#9CA3AF") : isMartian ? Color.FromHtml("#773A2D") : Color.FromHtml("#5B625C");
        Color foothillMoss = isMoon ? Color.FromHtml("#4B5563") : isMartian ? Color.FromHtml("#5C2A21") : Color.FromHtml("#606C4A");
        Color boulderDark = isMoon ? Color.FromHtml("#4B5563") : isMartian ? Color.FromHtml("#421D16") : Color.FromHtml("#4A5158");
        Color alpinePine = Color.FromHtml("#2A622E");

        // Broad stepped stone/regolith foothill collar so peaks sit organically in the terrain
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

        if (!isMoon && !isMartian)
        {
            // Tiny alpine pines tucked among the lower terrestrial foothills
            HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.56f * flip, 0.04f, 0.12f), 0.09f, 0.20f, 5, alpinePine);
            HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.52f * flip, 0.04f, 0.08f), 0.08f, 0.18f, 5, alpinePine);
        }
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

    private static uint NextHash(uint x)
    {
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        return x;
    }
}
