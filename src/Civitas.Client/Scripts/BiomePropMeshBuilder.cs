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
        PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial,
        bool isOrganicContinuous = false,
        bool omitOasisPalms = false,
        string? planetArchetypeId = null)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        if ((!isOrganicContinuous || string.Equals(planetArchetypeId, "planet.gas_giant", StringComparison.Ordinal)) &&
            TryAddExoticArchetypeProps(
                shadedSurface,
                emissiveSurface,
                planetArchetypeId,
                terrain,
                tileTop,
                seed,
                leaveCenterClear,
                variant))
        {
            return;
        }

        if (isOrganicContinuous && !string.IsNullOrWhiteSpace(planetArchetypeId) &&
            planetArchetypeId is "planet.lava_world" or "planet.volcanic_moon" or "planet.crystal_world" or
                "planet.ice_moon" or "planet.cryo_world" or "planet.ringed_ice_giant" or
                "planet.bio_alien_world" or "planet.basalt_moon" or "planet.desert_moon")
        {
            return;
        }

        switch (terrain)
        {
            case TerrainKind.Grassland:
                if (!isOrganicContinuous || bodyKind is not (PlanetBodyKind.Terrestrial or PlanetBodyKind.DesertWorld))
                {
                    AddGrasslandVariantProps(shadedSurface, tileTop, seed, leaveCenterClear, variant);
                }
                break;
            case TerrainKind.Plains:
                if (!isOrganicContinuous || bodyKind is not (PlanetBodyKind.Terrestrial or PlanetBodyKind.DesertWorld))
                {
                    AddPlainsVariantWildflowers(shadedSurface, tileTop, seed, leaveCenterClear, variant);
                }
                break;
            case TerrainKind.Desert:
                if (!isOrganicContinuous || bodyKind != PlanetBodyKind.Terrestrial)
                {
                    AddDesertVariantAccents(shadedSurface, tileTop, seed, leaveCenterClear, variant, bodyKind);
                }
                break;
            case TerrainKind.DesertDunes:
                if (!isOrganicContinuous || bodyKind != PlanetBodyKind.Terrestrial)
                {
                    AddDesertDunesVariant(shadedSurface, tileTop, seed, leaveCenterClear, variant, bodyKind);
                }
                break;
            case TerrainKind.Oasis:
                AddOasisVariantPalms(shadedSurface, emissiveSurface, tileTop, seed, leaveCenterClear, variant, omitOasisPalms);
                break;
            case TerrainKind.Jungle:
                if (!isOrganicContinuous)
                {
                    AddJungleVariantCanopy(shadedSurface, tileTop, seed, leaveCenterClear, variant);
                }
                break;
            case TerrainKind.Marsh:
                AddMarshVariantWetlands(shadedSurface, tileTop, seed, leaveCenterClear, variant, omitReedsAndMounds: isOrganicContinuous);
                break;
            case TerrainKind.Tundra:
                if (!isOrganicContinuous || bodyKind != PlanetBodyKind.Terrestrial)
                {
                    AddTundraVariantFrostPines(shadedSurface, tileTop, seed, leaveCenterClear, variant);
                }
                break;
            case TerrainKind.Snow:
                if (!isOrganicContinuous || bodyKind != PlanetBodyKind.Terrestrial)
                {
                    AddSnowVariantDrifts(shadedSurface, tileTop, seed, leaveCenterClear, variant, bodyKind);
                }
                break;
            case TerrainKind.Glacier:
                AddGlacierVariantSpires(shadedSurface, emissiveSurface, tileTop, seed, variant, omitBaseSlab: isOrganicContinuous);
                break;
            case TerrainKind.Volcano:
                AddVolcanoVariantCrater(shadedSurface, emissiveSurface, tileTop, seed, variant);
                break;
            case TerrainKind.CoralReef:
                AddCoralReefVariantClusters(shadedSurface, emissiveSurface, tileTop, seed, variant, omitLagoonRing: isOrganicContinuous);
                break;
        }
    }

    public static void AddOrganicVolcanoDetails(
        SurfaceTool shaded,
        SurfaceTool emissive,
        ContinuousTerrainField field,
        Vector3 center,
        int seed,
        bool isDormant = false)
    {
        ArgumentNullException.ThrowIfNull(shaded);
        ArgumentNullException.ThrowIfNull(emissive);
        ArgumentNullException.ThrowIfNull(field);

        Color lavaCore = Color.FromHtml("#E05A1C");
        Color lavaBright = Color.FromHtml("#F0A42A");
        Color steamTop = Color.FromHtml("#DCE3EB");
        Color steamSoft = Color.FromHtml("#A6B2C2");

        float centerY = field.SampleSurfaceHeight(center.X, center.Z);
        float rimY = centerY;
        for (int i = 0; i < 6; i++)
        {
            float a = MathF.Tau * i / 6.0f;
            float rx = center.X + (0.34f * MathF.Cos(a));
            float rz = center.Z + (0.34f * MathF.Sin(a));
            rimY = MathF.Max(rimY, field.SampleSurfaceHeight(rx, rz));
        }

        float poolY = MathF.Max(centerY + 0.04f, rimY - 0.08f);
        if (isDormant)
        {
            // Extinct shield volcano (e.g. Olympus Mons): dark basalt caldera floor, no lava glow or steam.
            HexMeshBuilder.AddFlatDisc(shaded, center, 0.24f, poolY, 7, Color.FromHtml("#3A2A24"));
            HexMeshBuilder.AddFlatDisc(shaded, center, 0.14f, poolY + 0.012f, 7, Color.FromHtml("#2A1E1A"));
            return;
        }

        HexMeshBuilder.AddFlatDisc(emissive, center, 0.22f, poolY, 7, lavaCore);
        HexMeshBuilder.AddFlatDisc(emissive, center, 0.13f, poolY + 0.015f, 7, lavaBright);

        float drift = (seed & 1) == 0 ? 1.0f : -1.0f;
        for (int s = 0; s < 2; s++)
        {
            float flowAngle = (s == 0 ? 0.55f : 3.45f) + (drift * 0.25f);
            float cos = MathF.Cos(flowAngle);
            float sin = MathF.Sin(flowAngle);
            Vector3 pPrev = new(center.X + (cos * 0.26f), rimY + 0.025f, center.Z + (sin * 0.26f));
            for (int step = 1; step <= 4; step++)
            {
                float dist = 0.26f + (step * 0.16f);
                float px = center.X + (cos * dist);
                float pz = center.Z + (sin * dist);
                Vector3 pNext = new(px, field.SampleSurfaceHeight(px, pz) + 0.032f, pz);
                HexMeshBuilder.AddRibbonSegment(emissive, pPrev, pNext, 0.032f, 0.016f, lavaCore, lavaBright);
                pPrev = pNext;
            }
        }

        HexMeshBuilder.AddFacetedCloudSphere(shaded, new Vector3(center.X + (0.04f * drift), rimY + 0.16f, center.Z), new Vector3(0.09f, 0.06f, 0.09f), 1, steamTop, steamSoft);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, new Vector3(center.X + (0.13f * drift), rimY + 0.30f, center.Z - 0.04f), new Vector3(0.11f, 0.07f, 0.10f), 1, steamTop, steamSoft);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, new Vector3(center.X + (0.22f * drift), rimY + 0.44f, center.Z - 0.08f), new Vector3(0.075f, 0.05f, 0.075f), 1, steamTop, steamSoft);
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
        Color trunkLight = Color.FromHtml("#8A6848");
        Color trunkDark = Color.FromHtml("#634931");
        Color frondBright = Color.FromHtml("#5B7D48");
        Color frondDeep = Color.FromHtml("#446339");
        Color coconut = Color.FromHtml("#5A3E28");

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
        Color trunkDark = Color.FromHtml("#543C29");
        Color canopyDeep = Color.FromHtml("#345838");
        Color canopyMid = Color.FromHtml("#436C44");
        Color canopyBright = Color.FromHtml("#59804D");
        Color bloomCoral = Color.FromHtml("#B36A5E");
        Color bloomGold = Color.FromHtml("#B5964C");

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
            HexMeshBuilder.AddTaperedFrustum(shaded, p, r * 0.25f, r * 0.14f, h * 0.65f, 6, trunkDark, trunkDark);
            Color topCol = i % 3 == 0 ? canopyBright : (i % 3 == 1 ? canopyMid : canopyDeep);
            HexMeshBuilder.AddFacetedCloudSphere(shaded, p + new Vector3(0.0f, h * 0.70f, 0.0f), new Vector3(r, r * 0.72f, r), 1, topCol, canopyDeep);
            HexMeshBuilder.AddFacetedCloudSphere(shaded, p + new Vector3(0.03f, h * 0.84f, -0.02f), new Vector3(r * 0.70f, r * 0.56f, r * 0.70f), 1, canopyBright, canopyMid);
        }

        if (!leaveCenterClear)
        {
            AddPalmTree(shaded, tileTop + new Vector3(0.28f, 0.0f, 0.28f), height: 0.46f, leanX: 0.08f, leanZ: 0.06f, seed);
            AddPalmTree(shaded, tileTop + new Vector3(-0.24f, 0.0f, -0.04f), height: 0.42f, leanX: -0.07f, leanZ: 0.05f, seed + 13);
            HexMeshBuilder.AddBox(shaded, tileTop + new Vector3(-0.14f, 0.36f, -0.10f), new Vector3(0.045f, 0.04f, 0.045f), bloomCoral, bloomCoral);
            HexMeshBuilder.AddBox(shaded, tileTop + new Vector3(0.16f, 0.38f, 0.06f), new Vector3(0.040f, 0.04f, 0.040f), bloomGold, bloomGold);
        }
    }

    private static void AddMarshWetlands(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear, bool omitReedsAndMounds = false)
    {
        uint h = unchecked((uint)seed);
        Color bogWater = Color.FromHtml("#2F5C61");
        Color mossLight = Color.FromHtml("#647D4E");
        Color reedGreen = Color.FromHtml("#556E44");
        Color cattailBrown = Color.FromHtml("#624732");

        float flip = (h & 1) == 0 ? 1.0f : -1.0f;
        Vector3 poolA = tileTop + new Vector3(leaveCenterClear ? -0.36f * flip : -0.14f * flip, 0.0f, -0.14f);
        HexMeshBuilder.AddFlatDisc(shaded, poolA, 0.24f, tileTop.Y + 0.012f, 9, bogWater);
        if (!leaveCenterClear)
        {
            HexMeshBuilder.AddFlatDisc(shaded, tileTop + new Vector3(0.20f * flip, 0.0f, 0.18f), 0.20f, tileTop.Y + 0.012f, 9, bogWater);
        }

        if (omitReedsAndMounds)
        {
            return;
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
        Color trunk = Color.FromHtml("#5A4535");
        Color frostPine = Color.FromHtml("#47685E");
        Color snowTip = Color.FromHtml("#B7BEC5");
        Color rock = Color.FromHtml("#6E747D");

        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;
        Vector3 rockPos = tileTop + new Vector3(-0.28f * flip, 0.0f, 0.22f);
        HexMeshBuilder.AddTaperedFrustum(shaded, rockPos, 0.13f, 0.08f, 0.09f, 5, rock, Color.FromHtml("#585E67"));

        ReadOnlySpan<(float Dx, float Dz, float H)> pines = leaveCenterClear
            ? [(-0.44f * flip, -0.18f, 0.34f), (0.44f * flip, 0.16f, 0.32f)]
            : [(0.18f * flip, -0.16f, 0.36f), (-0.18f * flip, -0.24f, 0.28f), (0.24f * flip, 0.22f, 0.30f)];
        foreach ((float px, float pz, float ph) in pines)
        {
            Vector3 tp = tileTop + new Vector3(px, 0.0f, pz);
            HexMeshBuilder.AddTaperedFrustum(shaded, tp, 0.036f, 0.020f, 0.09f, 5, trunk, trunk);
            HexMeshBuilder.AddCone(shaded, tp + new Vector3(0.0f, 0.06f, 0.0f), 0.14f, ph * 0.56f, 6, frostPine);
            HexMeshBuilder.AddCone(shaded, tp + new Vector3(0.0f, 0.06f + (ph * 0.34f), 0.0f), 0.10f, ph * 0.50f, 6, snowTip);
        }
    }

    private static void AddSnowDrifts(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear, PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial)
    {
        Color snowTop = Color.FromHtml("#BDC1C5");
        Color snowShade = Color.FromHtml("#A2ABB6");
        Color pine = Color.FromHtml("#42615A");

        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;
        if (!leaveCenterClear)
        {
            HexMeshBuilder.AddFacetedCloudSphere(shaded, tileTop + new Vector3(-0.18f * flip, 0.01f, 0.12f), new Vector3(0.28f, 0.09f, 0.22f), 1, snowTop, snowShade);
        }

        if (bodyKind == PlanetBodyKind.Terrestrial)
        {
            Vector3 treePos = tileTop + new Vector3(0.30f * flip, 0.0f, -0.20f);
            HexMeshBuilder.AddCone(shaded, treePos + new Vector3(0.0f, 0.04f, 0.0f), 0.13f, 0.22f, 6, pine);
            HexMeshBuilder.AddCone(shaded, treePos + new Vector3(0.0f, 0.14f, 0.0f), 0.10f, 0.18f, 6, snowTop);
        }
    }

    public static void AddMountainFoothills(SurfaceTool shaded, Vector3 tileTop, int seed, PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial)
    {
        ArgumentNullException.ThrowIfNull(shaded);

        uint h = unchecked((uint)seed);
        bool isMoon = bodyKind == PlanetBodyKind.Moon;
        bool isMartian = bodyKind == PlanetBodyKind.DesertWorld;
        Color foothillRock = isMoon ? Color.FromHtml("#9CA3AF") : isMartian ? Color.FromHtml("#744135") : Color.FromHtml("#6E747D");
        Color foothillMoss = isMoon ? Color.FromHtml("#4B5563") : isMartian ? Color.FromHtml("#5A3128") : Color.FromHtml("#5D6B4F");
        Color boulderDark = isMoon ? Color.FromHtml("#4B5563") : isMartian ? Color.FromHtml("#47261F") : Color.FromHtml("#5C626B");
        Color alpinePine = Color.FromHtml("#44623E");

        // Broad tapered stone/regolith foothill apron so peaks settle organically into terrain
        HexMeshBuilder.AddTaperedFrustum(shaded, tileTop + new Vector3(0.0f, -0.02f, 0.0f), 0.76f, 0.64f, 0.08f, 7, foothillRock, foothillMoss);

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
        Color basaltDark = Color.FromHtml("#3C3533");
        Color basaltWarm = Color.FromHtml("#574D49");
        Color ashFoothill = Color.FromHtml("#4D4440");
        Color lavaCore = Color.FromHtml("#D9561C");
        Color lavaBright = Color.FromHtml("#E09428");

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
        Color steamTop = Color.FromHtml("#B9BFC6");
        Color steamSoft = Color.FromHtml("#8B95A3");
        HexMeshBuilder.AddFacetedCloudSphere(shaded, tileTop + new Vector3(0.03f * drift, craterH + 0.16f, 0.01f), new Vector3(0.09f, 0.06f, 0.09f), 1, steamTop, steamSoft);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, tileTop + new Vector3(0.11f * drift, craterH + 0.31f, -0.04f), new Vector3(0.11f, 0.07f, 0.10f), 1, steamTop, steamSoft);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, tileTop + new Vector3(0.20f * drift, craterH + 0.45f, -0.08f), new Vector3(0.07f, 0.05f, 0.07f), 1, steamTop, steamSoft);
    }

    private static void AddCoralReefClusters(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, int seed, bool omitLagoonRing = false)
    {
        _ = emissive;
        uint h = unchecked((uint)seed);
        float flip = (h & 1) == 0 ? 1.0f : -1.0f;

        Color lagoonRing = Color.FromHtml("#3CBAC8");
        Color shelfStone = Color.FromHtml("#8C8575");
        Color shelfShade = Color.FromHtml("#69655A");
        Color reefSand = Color.FromHtml("#C8B48A");
        Color coralMuted = Color.FromHtml("#B66E60");
        Color coralOchre = Color.FromHtml("#C48A5A");
        Color kelpOlive = Color.FromHtml("#5D7E48");

        // Submerged organic limestone reef shelves (continuous turquoise shallows are painted by the water shader).
        if (!omitLagoonRing)
        {
            HexMeshBuilder.AddFlatRing(shaded, tileTop, 0.30f, 0.48f, tileTop.Y + 0.008f, 16, lagoonRing);
        }
        HexMeshBuilder.AddTaperedFrustum(shaded, tileTop + new Vector3(-0.08f * flip, 0.0f, 0.04f), 0.36f, 0.28f, 0.022f, 7, shelfStone, shelfShade);
        HexMeshBuilder.AddTaperedFrustum(shaded, tileTop + new Vector3(0.18f * flip, 0.0f, -0.10f), 0.24f, 0.17f, 0.018f, 6, reefSand, shelfShade);

        ReadOnlySpan<(float Dx, float Dz, float Rx, float Ry, float Rz, Color Top, Color Base)> mounds =
        [
            (-0.18f, -0.12f, 0.10f, 0.038f, 0.09f, coralMuted, shelfShade),
            (0.16f, -0.12f, 0.09f, 0.034f, 0.08f, coralOchre, shelfShade),
            (0.02f, 0.18f, 0.11f, 0.036f, 0.09f, kelpOlive, shelfStone),
            (-0.22f, 0.16f, 0.08f, 0.030f, 0.07f, coralOchre, shelfShade),
            (0.24f, 0.12f, 0.08f, 0.032f, 0.08f, coralMuted, shelfStone),
        ];

        for (int i = 0; i < mounds.Length; i++)
        {
            (float dx, float dz, float rx, float ry, float rz, Color topCol, Color baseCol) = mounds[i];
            Vector3 mp = tileTop + new Vector3(dx * flip, 0.016f, dz);
            HexMeshBuilder.AddFacetedCloudSphere(shaded, mp, new Vector3(rx, ry, rz), 1, topCol, baseCol);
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
