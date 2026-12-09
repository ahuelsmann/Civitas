using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

internal static partial class HexMeshBuilder
{
    public static void AddPineCluster(
        SurfaceTool surface,
        Vector3 tileTopCenter,
        int seed,
        bool leaveCenterCorridorClear = false,
        TerrainVariant variant = default)
    {
        ArgumentNullException.ThrowIfNull(surface);

        int effectiveSeed = seed ^ (variant.Index * 7919);
        switch (variant.Index & 3)
        {
            case 1:
                AddBirchAndClearingGrove(surface, tileTopCenter, effectiveSeed, leaveCenterCorridorClear);
                break;
            case 2:
                AddMixedLeafyPineCopse(surface, tileTopCenter, effectiveSeed, leaveCenterCorridorClear);
                break;
            case 3:
                AddStaggeredHillsideGrove(surface, tileTopCenter, effectiveSeed, leaveCenterCorridorClear);
                break;
            default:
                AddDenseSpruceCluster(surface, tileTopCenter, effectiveSeed, leaveCenterCorridorClear);
                break;
        }
    }

    public static void AddHillsMounds(
        SurfaceTool surface,
        Vector3 tileTopCenter,
        int seed,
        TerrainVariant variant = default,
        PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial)
    {
        ArgumentNullException.ThrowIfNull(surface);

        bool isMartian = bodyKind == PlanetBodyKind.DesertWorld;
        bool isMoon = bodyKind == PlanetBodyKind.Moon;
        Color hillPrimary = isMoon ? Color.FromHtml("#9CA3AF") : isMartian ? Color.FromHtml("#93523B") : Color.FromHtml("#6E7D55");
        Color hillSecondary = isMoon ? Color.FromHtml("#4B5563") : isMartian ? Color.FromHtml("#733D2B") : Color.FromHtml("#5A6644");
        Color hillSunlit = isMoon ? Color.FromHtml("#B5BCC6") : isMartian ? Color.FromHtml("#AF6B49") : Color.FromHtml("#7F8E5E");
        Color torStone = isMoon ? Color.FromHtml("#B4BBC4") : isMartian ? Color.FromHtml("#744135") : Color.FromHtml("#6E747D");
        Color torDark = isMoon ? Color.FromHtml("#4B5563") : isMartian ? Color.FromHtml("#562E25") : Color.FromHtml("#5C626B");
        Color shrub = isMoon ? Color.FromHtml("#6B7280") : isMartian ? Color.FromHtml("#824834") : Color.FromHtml("#526F44");
        int effectiveSeed = seed ^ (variant.Index * 7919);
        float flip = (effectiveSeed & 1) == 0 ? 1.0f : -1.0f;

        switch (variant.Index & 3)
        {
            case 1:
                // Terraced rocky knoll with weathered slate-granite tor outcrop & scree
                AddTaperedFrustum(surface, tileTopCenter + new Vector3(-0.08f * flip, -0.02f, -0.05f), 0.52f, 0.38f, 0.11f, sides: 7, hillPrimary, hillSecondary);
                AddTaperedFrustum(surface, tileTopCenter + new Vector3(-0.04f * flip, 0.09f, -0.02f), 0.34f, 0.22f, 0.10f, sides: 6, hillSunlit, hillPrimary);
                AddCone(surface, tileTopCenter + new Vector3(0.02f * flip, 0.18f, 0.02f), 0.16f, 0.16f, sides: 6, torStone);
                AddCone(surface, tileTopCenter + new Vector3(-0.15f * flip, 0.09f, 0.11f), 0.11f, 0.10f, sides: 5, torDark);
                AddTaperedFrustum(surface, tileTopCenter + new Vector3(0.28f * flip, -0.01f, -0.18f), 0.10f, 0.06f, 0.07f, sides: 5, torStone, torDark);
                break;

            case 2:
                // Multi-mound rolling upland with flank scree
                AddTaperedFrustum(surface, tileTopCenter + new Vector3(-0.20f * flip, -0.02f, -0.14f), 0.42f, 0.20f, 0.16f, sides: 7, hillSunlit, hillPrimary);
                AddCone(surface, tileTopCenter + new Vector3(-0.20f * flip, 0.12f, -0.14f), 0.20f, 0.10f, sides: 7, hillSunlit);
                AddTaperedFrustum(surface, tileTopCenter + new Vector3(0.24f * flip, -0.02f, 0.16f), 0.36f, 0.16f, 0.14f, sides: 7, hillPrimary, hillSecondary);
                AddCone(surface, tileTopCenter + new Vector3(0.06f * flip, -0.02f, -0.24f), 0.22f, 0.12f, sides: 6, torStone);
                break;

            case 3:
                // Sunlit upland ridge with granite spur & scrub
                AddHillRidge(surface, tileTopCenter + new Vector3(0.0f, -0.01f, 0.0f), halfLen: 0.54f, halfWidth: 0.31f, height: 0.24f, yaw: 0.38f * flip, hillSunlit, hillSecondary);
                AddCone(surface, tileTopCenter + new Vector3(-0.32f * flip, -0.01f, 0.24f), 0.20f, 0.13f, sides: 6, torStone);
                AddCone(surface, tileTopCenter + new Vector3(0.30f * flip, -0.01f, -0.22f), 0.11f, 0.09f, sides: 5, shrub);
                break;

            default:
                // Soft rounded organic dome with granite shoulder
                AddFacetedCloudSphere(surface, tileTopCenter + new Vector3(-0.06f * flip, -0.01f, -0.04f), new Vector3(0.48f, 0.22f, 0.43f), subdivisions: 2, hillPrimary, hillSecondary);
                AddTaperedFrustum(surface, tileTopCenter + new Vector3(0.27f * flip, -0.02f, 0.20f), 0.24f, 0.13f, 0.11f, sides: 6, torStone, torDark);
                break;
        }
    }

    public static void AddMountainPeaks(
        SurfaceTool surface,
        Vector3 tileTopCenter,
        int seed,
        TerrainVariant variant = default,
        PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial)
    {
        ArgumentNullException.ThrowIfNull(surface);

        bool isMartian = bodyKind == PlanetBodyKind.DesertWorld;
        bool isMoon = bodyKind == PlanetBodyKind.Moon;
        Color rockDark = isMoon ? Color.FromHtml("#4B5563") : isMartian ? Color.FromHtml("#5A3128") : Color.FromHtml("#5C626B");
        Color rockLight = isMoon ? Color.FromHtml("#9CA3AF") : isMartian ? Color.FromHtml("#834A3B") : Color.FromHtml("#6E747D");
        Color basaltDark = isMoon ? Color.FromHtml("#374151") : isMartian ? Color.FromHtml("#47261F") : Color.FromHtml("#484D54");
        Color basaltSlate = isMoon ? Color.FromHtml("#6B7280") : isMartian ? Color.FromHtml("#69392E") : Color.FromHtml("#5C626B");
        Color snowColor = isMoon ? Color.FromHtml("#B4BBC4") : isMartian ? Color.FromHtml("#B97455") : Color.FromHtml("#BDC1C5");
        Color snowWarm = isMoon ? Color.FromHtml("#A5ADB8") : isMartian ? Color.FromHtml("#A26045") : Color.FromHtml("#B4B9C1");
        int effectiveSeed = seed ^ (variant.Index * 7919);
        float flip = (effectiveSeed & 1) == 0 ? 1.0f : -1.0f;

        switch (variant.Index & 3)
        {
            case 1:
                // Twin-peaked jagged massif: two offset stepped peaks + central ridge saddle + scree spurs
                AddSnowCappedPeak(surface, tileTopCenter + new Vector3(-0.20f * flip, 0.0f, -0.10f), 0.45f, 0.90f, 0.58f, rockDark, snowColor);
                AddSnowCappedPeak(surface, tileTopCenter + new Vector3(0.24f * flip, 0.0f, 0.16f), 0.36f, 0.65f, 0.64f, rockLight, snowWarm);
                AddHillRidge(surface, tileTopCenter + new Vector3(0.02f * flip, 0.0f, 0.03f), halfLen: 0.34f, halfWidth: 0.18f, height: 0.34f, yaw: 0.55f * flip, rockLight, rockDark);
                AddCone(surface, tileTopCenter + new Vector3(-0.34f * flip, 0.0f, 0.24f), 0.18f, 0.24f, sides: 5, basaltSlate);
                break;

            case 2:
                // Multi-ridge terraced massif with shoulder buttresses & snow-dusted summit
                AddTaperedFrustum(surface, tileTopCenter + new Vector3(0.0f, 0.0f, 0.0f), 0.58f, 0.44f, 0.18f, sides: 7, rockLight, rockDark);
                AddTaperedFrustum(surface, tileTopCenter + new Vector3(-0.04f * flip, 0.18f, -0.02f), 0.40f, 0.28f, 0.16f, sides: 6, rockLight, rockDark);
                AddSnowCappedPeak(surface, tileTopCenter + new Vector3(-0.08f * flip, 0.32f, -0.04f), 0.30f, 0.44f, 0.50f, rockLight, snowColor);
                AddCone(surface, tileTopCenter + new Vector3(0.26f * flip, 0.16f, 0.18f), 0.19f, 0.28f, sides: 5, rockDark);
                AddCone(surface, tileTopCenter + new Vector3(-0.30f * flip, 0.16f, 0.22f), 0.17f, 0.24f, sides: 5, basaltSlate);
                break;

            case 3:
                // Steep slate-basalt spire with stepped shoulder ridge & talus shards
                AddSnowCappedPeak(surface, tileTopCenter + new Vector3(0.04f * flip, 0.0f, -0.02f), 0.39f, 1.02f, 0.70f, basaltDark, snowColor);
                AddSnowCappedPeak(surface, tileTopCenter + new Vector3(-0.22f * flip, 0.0f, 0.14f), 0.24f, 0.48f, 0.74f, basaltSlate, snowWarm);
                AddCone(surface, tileTopCenter + new Vector3(0.30f * flip, 0.0f, -0.18f), 0.17f, 0.28f, sides: 5, basaltSlate);
                break;

            default:
                // Classic stepped alpine massif with secondary ridge & foothills
                AddSnowCappedPeak(surface, tileTopCenter + new Vector3(-0.04f * flip, 0.0f, -0.02f), 0.54f, 0.88f, 0.60f, rockDark, snowColor);
                AddSnowCappedPeak(surface, tileTopCenter + new Vector3(0.28f * flip, 0.0f, 0.20f), 0.28f, 0.42f, 0.72f, rockLight, snowWarm);
                AddCone(surface, tileTopCenter + new Vector3(-0.32f * flip, 0.0f, -0.24f), 0.20f, 0.24f, sides: 5, basaltSlate);
                break;
        }
    }

    private static void AddDenseSpruceCluster(SurfaceTool surface, Vector3 tileTopCenter, int seed, bool leaveCenterCorridorClear)
    {
        ReadOnlySpan<(float Dx, float Dz, float Height, float Radius)> trees = leaveCenterCorridorClear
            ?
            [
                (-0.50f, -0.18f, 0.44f, 0.16f),
                (-0.42f, 0.18f, 0.35f, 0.14f),
                (-0.28f, -0.38f, 0.39f, 0.15f),
                (0.48f, 0.16f, 0.45f, 0.17f),
                (0.42f, -0.22f, 0.37f, 0.14f),
                (0.26f, 0.40f, 0.38f, 0.15f),
            ]
            :
            [
                (-0.34f, -0.26f, 0.48f, 0.18f),
                (0.28f, -0.28f, 0.42f, 0.16f),
                (0.02f, 0.26f, 0.54f, 0.20f),
                (-0.30f, 0.24f, 0.36f, 0.15f),
                (0.36f, 0.14f, 0.45f, 0.17f),
                (-0.04f, -0.36f, 0.39f, 0.15f),
                (-0.44f, 0.02f, 0.34f, 0.14f),
                (0.16f, -0.02f, 0.47f, 0.17f),
                (-0.14f, 0.04f, 0.40f, 0.16f),
            ];

        Color trunkBase = Color.FromHtml("#5B412D");
        Color trunkUpper = Color.FromHtml("#70523B");
        Color shrubDeep = Color.FromHtml("#3C5936");
        Color shrubSage = Color.FromHtml("#577548");

        for (int i = 0; i < trees.Length; i++)
        {
            if (!leaveCenterCorridorClear && ((seed + i) & 0x7) == 7)
            {
                continue;
            }

            (float dx, float dz, float h, float r) = trees[i];
            float jitterX = (((seed >> (i * 2)) & 1) == 0 ? 1.0f : -1.0f) * 0.028f;
            float jitterZ = (((seed >> ((i * 2) + 1)) & 1) == 0 ? 1.0f : -1.0f) * 0.028f;
            Vector3 treeBase = tileTopCenter + new Vector3(dx + jitterX, 0.0f, dz + jitterZ);
            float yaw = ((i * 1.13f) + ((seed & 0xF) * 0.21f)) % MathF.Tau;

            // Tapered wooden trunk + flared root base
            AddTaperedFrustum(surface, treeBase, r * 0.24f, r * 0.13f, 0.12f, sides: 6, trunkUpper, trunkBase, yaw);

            (Color tier1, Color tier2, Color tier3) = (i % 4) switch
            {
                0 => (Color.FromHtml("#395734"), Color.FromHtml("#4A6B40"), Color.FromHtml("#587A4B")),
                1 => (Color.FromHtml("#3E5F38"), Color.FromHtml("#4E7044"), Color.FromHtml("#628250")),
                2 => (Color.FromHtml("#426139"), Color.FromHtml("#567448"), Color.FromHtml("#6C8652")),
                _ => (Color.FromHtml("#4A623B"), Color.FromHtml("#687B49"), Color.FromHtml("#83894E")), // Olive/warm tint
            };

            // 3 tiered overlapping organic canopy layers
            AddCone(surface, treeBase + new Vector3(0.0f, 0.09f, 0.0f), r * 1.04f, h * 0.46f, sides: 7, tier1);
            AddCone(surface, treeBase + new Vector3(MathF.Cos(yaw) * 0.012f, 0.09f + (h * 0.26f), MathF.Sin(yaw) * 0.012f), r * 0.80f, h * 0.44f, sides: 7, tier2);
            AddCone(surface, treeBase + new Vector3(-MathF.Cos(yaw) * 0.008f, 0.09f + (h * 0.50f), -MathF.Sin(yaw) * 0.008f), r * 0.52f, h * 0.42f, sides: 6, tier3);
        }

        // Low undergrowth shrubs tucked between trunks
        if (!leaveCenterCorridorClear)
        {
            float flip = (seed & 1) == 0 ? 1.0f : -1.0f;
            AddFacetedCloudSphere(surface, tileTopCenter + new Vector3(-0.18f * flip, 0.03f, -0.14f), new Vector3(0.09f, 0.06f, 0.08f), 1, shrubSage, shrubDeep);
            AddFacetedCloudSphere(surface, tileTopCenter + new Vector3(0.22f * flip, 0.03f, 0.16f), new Vector3(0.08f, 0.055f, 0.09f), 1, shrubSage, shrubDeep);
        }
    }

    private static void AddBirchAndClearingGrove(SurfaceTool surface, Vector3 tileTopCenter, int seed, bool leaveCenterCorridorClear)
    {
        Color birchWhite = Color.FromHtml("#BDB8AA");
        Color birchBark = Color.FromHtml("#8C8678");
        Color canopyOlive = Color.FromHtml("#6D894E");
        Color canopyAutumn = Color.FromHtml("#987E48");
        Color canopyDeep = Color.FromHtml("#4A6B40");
        Color shrub = Color.FromHtml("#587A4B");
        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;

        ReadOnlySpan<(float Dx, float Dz, float H, float R)> birches = leaveCenterCorridorClear
            ?
            [
                (-0.48f * flip, -0.22f, 0.46f, 0.15f),
                (-0.38f * flip, 0.26f, 0.38f, 0.13f),
                (0.46f * flip, 0.18f, 0.44f, 0.15f),
                (0.38f * flip, -0.24f, 0.40f, 0.14f),
            ]
            :
            [
                (-0.36f * flip, -0.26f, 0.56f, 0.17f),
                (0.32f * flip, -0.24f, 0.48f, 0.15f),
                (-0.34f * flip, 0.24f, 0.44f, 0.15f),
                (0.36f * flip, 0.22f, 0.52f, 0.16f),
                (0.02f * flip, -0.36f, 0.50f, 0.16f),
                (-0.08f * flip, 0.34f, 0.42f, 0.14f),
            ];

        for (int i = 0; i < birches.Length; i++)
        {
            (float dx, float dz, float h, float r) = birches[i];
            Vector3 p = tileTopCenter + new Vector3(dx, 0.0f, dz);
            AddTaperedFrustum(surface, p, r * 0.23f, r * 0.12f, h * 0.52f, sides: 6, birchWhite, birchBark);
            Color crownTop = i % 3 == 0 ? canopyAutumn : (i % 3 == 1 ? canopyOlive : canopyDeep);
            Color crownLow = i % 3 == 0 ? canopyOlive : canopyDeep;
            AddFacetedCloudSphere(surface, p + new Vector3(0.0f, h * 0.62f, 0.0f), new Vector3(r * 1.12f, r * 0.85f, r * 1.12f), 1, crownTop, crownLow);
            AddFacetedCloudSphere(surface, p + new Vector3(0.03f * flip, h * 0.78f, -0.02f), new Vector3(r * 0.78f, r * 0.68f, r * 0.78f), 1, crownTop, crownLow);
        }

        if (!leaveCenterCorridorClear)
        {
            AddFacetedCloudSphere(surface, tileTopCenter + new Vector3(0.05f * flip, 0.03f, 0.02f), new Vector3(0.11f, 0.06f, 0.10f), 1, shrub, canopyDeep);
        }
    }

    private static void AddMixedLeafyPineCopse(SurfaceTool surface, Vector3 tileTopCenter, int seed, bool leaveCenterCorridorClear)
    {
        Color trunkDark = Color.FromHtml("#5A402C");
        Color trunkLight = Color.FromHtml("#73553C");
        Color pineDark = Color.FromHtml("#3C5D38");
        Color pineMid = Color.FromHtml("#4E7245");
        Color pineTop = Color.FromHtml("#62834F");
        Color oakBright = Color.FromHtml("#6E8B4D");
        Color oakWarm = Color.FromHtml("#8F7845");
        Color oakDeep = Color.FromHtml("#4A6B40");
        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;

        ReadOnlySpan<(float Dx, float Dz, float H, float R, bool IsLeafy)> trees = leaveCenterCorridorClear
            ?
            [
                (-0.48f * flip, -0.18f, 0.42f, 0.16f, false),
                (-0.34f * flip, 0.28f, 0.36f, 0.17f, true),
                (0.46f * flip, 0.20f, 0.46f, 0.17f, false),
                (0.36f * flip, -0.24f, 0.38f, 0.17f, true),
            ]
            :
            [
                (-0.28f * flip, -0.22f, 0.54f, 0.18f, false),
                (0.24f * flip, -0.26f, 0.44f, 0.19f, true),
                (-0.18f * flip, 0.24f, 0.40f, 0.18f, true),
                (0.32f * flip, 0.18f, 0.50f, 0.17f, false),
                (0.04f * flip, 0.02f, 0.60f, 0.20f, false),
                (-0.42f * flip, 0.06f, 0.36f, 0.15f, true),
                (0.06f * flip, -0.34f, 0.40f, 0.16f, true),
            ];

        for (int i = 0; i < trees.Length; i++)
        {
            (float dx, float dz, float h, float r, bool isLeafy) = trees[i];
            Vector3 p = tileTopCenter + new Vector3(dx, 0.0f, dz);
            AddTaperedFrustum(surface, p, r * 0.24f, r * 0.13f, h * 0.34f, sides: 6, trunkLight, trunkDark);
            if (isLeafy)
            {
                Color topC = (i == 3 || i == 6) ? oakWarm : oakBright;
                AddFacetedCloudSphere(surface, p + new Vector3(0.0f, h * 0.50f, 0.0f), new Vector3(r * 1.08f, r * 0.85f, r * 1.08f), 1, topC, oakDeep);
                AddFacetedCloudSphere(surface, p + new Vector3(-0.02f * flip, h * 0.66f, 0.02f), new Vector3(r * 0.78f, r * 0.68f, r * 0.78f), 1, topC, oakDeep);
            }
            else
            {
                AddCone(surface, p + new Vector3(0.0f, h * 0.20f, 0.0f), r, h * 0.44f, sides: 7, pineDark);
                AddCone(surface, p + new Vector3(0.0f, h * 0.42f, 0.0f), r * 0.76f, h * 0.40f, sides: 7, pineMid);
                AddCone(surface, p + new Vector3(0.0f, h * 0.62f, 0.0f), r * 0.50f, h * 0.36f, sides: 6, pineTop);
            }
        }
    }

    private static void AddStaggeredHillsideGrove(SurfaceTool surface, Vector3 tileTopCenter, int seed, bool leaveCenterCorridorClear)
    {
        Color trunk = Color.FromHtml("#5C412D");
        Color trunkLight = Color.FromHtml("#73553C");
        Color spruceDeep = Color.FromHtml("#3B5B35");
        Color spruceMid = Color.FromHtml("#4D6F42");
        Color spruceBright = Color.FromHtml("#65824B");
        Color boulder = Color.FromHtml("#6E747D");
        Color boulderDark = Color.FromHtml("#565B63");
        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;

        if (!leaveCenterCorridorClear)
        {
            AddTaperedFrustum(surface, tileTopCenter + new Vector3(-0.08f * flip, 0.0f, 0.06f), 0.15f, 0.09f, 0.09f, sides: 6, boulder, boulderDark);
            AddBox(surface, tileTopCenter + new Vector3(0.12f * flip, 0.03f, -0.06f), new Vector3(0.20f, 0.05f, 0.05f), trunkLight, trunk);
            AddFacetedCloudSphere(surface, tileTopCenter + new Vector3(-0.18f * flip, 0.03f, -0.10f), new Vector3(0.08f, 0.05f, 0.08f), 1, spruceBright, spruceDeep);
        }

        ReadOnlySpan<(float Dx, float Dz, float H, float R)> perimeter =
        [
            (-0.46f * flip, -0.26f, 0.46f, 0.16f),
            (-0.22f * flip, -0.36f, 0.36f, 0.14f),
            (0.42f * flip, -0.20f, 0.42f, 0.16f),
            (0.48f * flip, 0.18f, 0.48f, 0.17f),
            (-0.40f * flip, 0.26f, 0.38f, 0.15f),
            (0.16f * flip, 0.36f, 0.34f, 0.14f),
        ];

        for (int i = 0; i < perimeter.Length; i++)
        {
            (float dx, float dz, float h, float r) = perimeter[i];
            Vector3 p = tileTopCenter + new Vector3(dx, 0.0f, dz);
            AddTaperedFrustum(surface, p, r * 0.24f, r * 0.12f, 0.10f, sides: 6, trunkLight, trunk);
            AddCone(surface, p + new Vector3(0.0f, 0.08f, 0.0f), r, h * 0.46f, sides: 7, spruceDeep);
            AddCone(surface, p + new Vector3(0.0f, 0.08f + (h * 0.28f), 0.0f), r * 0.76f, h * 0.44f, sides: 7, spruceMid);
            AddCone(surface, p + new Vector3(0.0f, 0.08f + (h * 0.52f), 0.0f), r * 0.50f, h * 0.38f, sides: 6, spruceBright);
        }
    }

    private static void AddHillRidge(
        SurfaceTool surface,
        Vector3 center,
        float halfLen,
        float halfWidth,
        float height,
        float yaw,
        Color sunlit,
        Color shaded)
    {
        float cos = MathF.Cos(yaw);
        float sin = MathF.Sin(yaw);
        Vector3 Rot(float lx, float ly, float lz) =>
            center + new Vector3((lx * cos) - (lz * sin), ly, (lx * sin) + (lz * cos));

        Vector3 endL = Rot(-halfLen, 0.0f, 0.0f);
        Vector3 endR = Rot(halfLen, 0.0f, 0.0f);
        Vector3 crest = Rot(0.0f, height, 0.0f);
        Vector3 front = Rot(0.0f, 0.0f, halfWidth);
        Vector3 back = Rot(0.0f, 0.0f, -halfWidth);

        AddFlatTriangle(surface, endL, crest, front, sunlit);
        AddFlatTriangle(surface, front, crest, endR, sunlit);
        AddFlatTriangle(surface, endR, crest, back, shaded);
        AddFlatTriangle(surface, back, crest, endL, shaded);
    }
}
