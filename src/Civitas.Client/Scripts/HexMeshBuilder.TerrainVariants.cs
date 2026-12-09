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
        Color hillPrimary = isMoon ? Color.FromHtml("#9CA3AF") : isMartian ? Color.FromHtml("#A64E32") : Color.FromHtml("#688642");
        Color hillSecondary = isMoon ? Color.FromHtml("#4B5563") : isMartian ? Color.FromHtml("#823A24") : Color.FromHtml("#557035");
        Color hillSunlit = isMoon ? Color.FromHtml("#D1D5DB") : isMartian ? Color.FromHtml("#C96A42") : Color.FromHtml("#7D9C48");
        Color torStone = isMoon ? Color.FromHtml("#D1D5DB") : isMartian ? Color.FromHtml("#7D4234") : Color.FromHtml("#7C7A72");
        Color torDark = isMoon ? Color.FromHtml("#4B5563") : isMartian ? Color.FromHtml("#592C22") : Color.FromHtml("#575650");
        int effectiveSeed = seed ^ (variant.Index * 7919);
        float flip = (effectiveSeed & 1) == 0 ? 1.0f : -1.0f;

        switch (variant.Index & 3)
        {
            case 1:
                // Terraced rocky knoll with weathered stone tor outcrop
                AddPrism(surface, tileTopCenter + new Vector3(-0.08f * flip, -0.02f, -0.06f), 0.50f, 0.11f, sides: 7, hillPrimary, hillSecondary);
                AddPrism(surface, tileTopCenter + new Vector3(-0.04f * flip, 0.09f, -0.02f), 0.31f, 0.10f, sides: 6, hillSunlit, hillPrimary);
                AddCone(surface, tileTopCenter + new Vector3(0.02f * flip, 0.18f, 0.02f), 0.17f, 0.15f, sides: 5, torStone);
                AddCone(surface, tileTopCenter + new Vector3(-0.14f * flip, 0.09f, 0.10f), 0.11f, 0.10f, sides: 5, torDark);
                break;

            case 2:
                // Twin low asymmetric mounds
                AddCone(surface, tileTopCenter + new Vector3(-0.22f * flip, -0.02f, -0.14f), 0.40f, 0.21f, sides: 7, hillPrimary);
                AddCone(surface, tileTopCenter + new Vector3(0.24f * flip, -0.02f, 0.16f), 0.36f, 0.18f, sides: 7, hillSecondary);
                AddCone(surface, tileTopCenter + new Vector3(0.06f * flip, -0.02f, -0.24f), 0.22f, 0.12f, sides: 6, hillSunlit);
                break;

            case 3:
                // Sunlit grassy ridge
                AddHillRidge(surface, tileTopCenter + new Vector3(0.0f, -0.01f, 0.0f), halfLen: 0.52f, halfWidth: 0.30f, height: 0.24f, yaw: 0.38f * flip, hillSunlit, hillSecondary);
                AddCone(surface, tileTopCenter + new Vector3(-0.32f * flip, -0.01f, 0.24f), 0.22f, 0.12f, sides: 6, hillPrimary);
                break;

            default:
                // Soft rounded green dome
                AddFacetedCloudSphere(surface, tileTopCenter + new Vector3(-0.06f * flip, -0.01f, -0.04f), new Vector3(0.46f, 0.22f, 0.42f), subdivisions: 1, hillPrimary, hillSecondary);
                AddCone(surface, tileTopCenter + new Vector3(0.26f * flip, -0.02f, 0.20f), 0.24f, 0.13f, sides: 7, hillSecondary);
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
        Color rockDark = isMoon ? Color.FromHtml("#4B5563") : isMartian ? Color.FromHtml("#5C2C24") : Color.FromHtml("#464E58");
        Color rockLight = isMoon ? Color.FromHtml("#9CA3AF") : isMartian ? Color.FromHtml("#824234") : Color.FromHtml("#5B6572");
        Color basaltDark = isMoon ? Color.FromHtml("#374151") : isMartian ? Color.FromHtml("#45211B") : Color.FromHtml("#2E343C");
        Color basaltSlate = isMoon ? Color.FromHtml("#6B7280") : isMartian ? Color.FromHtml("#6B3429") : Color.FromHtml("#404854");
        Color snowColor = isMoon ? Color.FromHtml("#D1D5DB") : isMartian ? Color.FromHtml("#BD6648") : Color.FromHtml("#E6EEF7");
        Color snowWarm = isMoon ? Color.FromHtml("#B8C0CC") : isMartian ? Color.FromHtml("#A45238") : Color.FromHtml("#DCE4EE");
        int effectiveSeed = seed ^ (variant.Index * 7919);
        float flip = (effectiveSeed & 1) == 0 ? 1.0f : -1.0f;

        switch (variant.Index & 3)
        {
            case 1:
                // Twin-peaked jagged massif: two offset peaks of distinct heights + saddle crag
                AddSnowCappedPeak(surface, tileTopCenter + new Vector3(-0.20f * flip, 0.0f, -0.10f), 0.44f, 0.90f, 0.58f, rockDark, snowColor);
                AddSnowCappedPeak(surface, tileTopCenter + new Vector3(0.24f * flip, 0.0f, 0.16f), 0.36f, 0.64f, 0.64f, rockLight, snowWarm);
                AddCone(surface, tileTopCenter + new Vector3(0.02f * flip, 0.0f, 0.04f), 0.22f, 0.34f, sides: 5, rockDark);
                break;

            case 2:
                // Broad craggy rocky ridge with terraced shoulders & snow-dusted spine
                AddPrism(surface, tileTopCenter + new Vector3(0.0f, 0.0f, 0.0f), 0.56f, 0.18f, sides: 6, rockLight, rockDark);
                AddPrism(surface, tileTopCenter + new Vector3(-0.04f * flip, 0.18f, -0.02f), 0.38f, 0.16f, sides: 6, rockLight, rockDark);
                AddSnowCappedPeak(surface, tileTopCenter + new Vector3(-0.08f * flip, 0.32f, -0.04f), 0.30f, 0.42f, 0.50f, rockLight, snowColor);
                AddCone(surface, tileTopCenter + new Vector3(0.26f * flip, 0.16f, 0.18f), 0.19f, 0.26f, sides: 5, rockDark);
                AddCone(surface, tileTopCenter + new Vector3(-0.30f * flip, 0.16f, 0.22f), 0.17f, 0.22f, sides: 5, rockDark);
                break;

            case 3:
                // Steep dark basalt spire with dramatic snow cap & talus shards
                AddSnowCappedPeak(surface, tileTopCenter + new Vector3(0.04f * flip, 0.0f, -0.02f), 0.38f, 1.04f, 0.72f, basaltDark, snowColor);
                AddCone(surface, tileTopCenter + new Vector3(-0.28f * flip, 0.0f, 0.18f), 0.18f, 0.34f, sides: 4, basaltSlate);
                AddCone(surface, tileTopCenter + new Vector3(0.30f * flip, 0.0f, -0.18f), 0.16f, 0.28f, sides: 4, basaltDark);
                break;

            default:
                // Classic single snow-capped alpine peak
                AddSnowCappedPeak(surface, tileTopCenter + new Vector3(-0.04f * flip, 0.0f, -0.02f), 0.54f, 0.88f, 0.60f, rockDark, snowColor);
                AddCone(surface, tileTopCenter + new Vector3(0.32f * flip, 0.0f, 0.22f), 0.22f, 0.26f, sides: 5, rockLight);
                break;
        }
    }

    private static void AddDenseSpruceCluster(SurfaceTool surface, Vector3 tileTopCenter, int seed, bool leaveCenterCorridorClear)
    {
        ReadOnlySpan<(float Dx, float Dz, float Height, float Radius)> trees = leaveCenterCorridorClear
            ?
            [
                (-0.50f, -0.18f, 0.42f, 0.16f),
                (-0.42f, 0.18f, 0.34f, 0.14f),
                (-0.28f, -0.38f, 0.38f, 0.15f),
                (0.48f, 0.16f, 0.44f, 0.17f),
                (0.42f, -0.22f, 0.36f, 0.14f),
                (0.26f, 0.40f, 0.38f, 0.15f),
            ]
            :
            [
                (-0.34f, -0.26f, 0.48f, 0.18f),
                (0.28f, -0.28f, 0.42f, 0.16f),
                (0.02f, 0.26f, 0.52f, 0.20f),
                (-0.30f, 0.24f, 0.36f, 0.15f),
                (0.36f, 0.14f, 0.44f, 0.17f),
                (-0.04f, -0.36f, 0.38f, 0.15f),
                (-0.44f, 0.02f, 0.34f, 0.14f),
                (0.16f, -0.02f, 0.46f, 0.17f),
                (-0.14f, 0.04f, 0.40f, 0.16f),
            ];

        Color trunkColor = Color.FromHtml("#5C3A21");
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

            AddPrism(surface, treeBase, r * 0.24f, 0.10f, sides: 5, trunkColor, trunkColor);

            Color lowerGreen = i % 3 == 0
                ? Color.FromHtml("#1B5A20")
                : i % 3 == 1
                    ? Color.FromHtml("#246B26")
                    : Color.FromHtml("#2B792D");
            Color upperGreen = i % 2 == 0
                ? Color.FromHtml("#2E8534")
                : Color.FromHtml("#3A963C");

            AddCone(surface, treeBase + new Vector3(0.0f, 0.08f, 0.0f), r, h * 0.62f, sides: 6, lowerGreen);
            AddCone(surface, treeBase + new Vector3(0.0f, 0.08f + (h * 0.36f), 0.0f), r * 0.74f, h * 0.58f, sides: 6, upperGreen);
        }
    }

    private static void AddBirchAndClearingGrove(SurfaceTool surface, Vector3 tileTopCenter, int seed, bool leaveCenterCorridorClear)
    {
        Color birchWhite = Color.FromHtml("#E7E5DC");
        Color birchBark = Color.FromHtml("#9E9A8E");
        Color canopyLime = Color.FromHtml("#5A9B3B");
        Color canopyGold = Color.FromHtml("#7CA038");
        Color canopyDeep = Color.FromHtml("#357229");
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
            AddPrism(surface, p, r * 0.22f, h * 0.52f, sides: 5, birchWhite, birchBark);
            Color topCol = i % 3 == 0 ? canopyGold : (i % 3 == 1 ? canopyLime : canopyDeep);
            AddFacetedCloudSphere(surface, p + new Vector3(0.0f, h * 0.66f, 0.0f), new Vector3(r * 1.1f, r * 0.95f, r * 1.1f), 1, topCol, canopyDeep);
        }
    }

    private static void AddMixedLeafyPineCopse(SurfaceTool surface, Vector3 tileTopCenter, int seed, bool leaveCenterCorridorClear)
    {
        Color trunkDark = Color.FromHtml("#573720");
        Color pineDark = Color.FromHtml("#1B5A28");
        Color pineMid = Color.FromHtml("#2C7234");
        Color oakBright = Color.FromHtml("#458F32");
        Color oakDeep = Color.FromHtml("#2A6B28");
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
            AddPrism(surface, p, r * 0.22f, h * 0.30f, sides: 5, trunkDark, trunkDark);
            if (isLeafy)
            {
                AddFacetedCloudSphere(surface, p + new Vector3(0.0f, h * 0.54f, 0.0f), new Vector3(r * 1.05f, r * 0.88f, r * 1.05f), 1, oakBright, oakDeep);
            }
            else
            {
                AddCone(surface, p + new Vector3(0.0f, h * 0.22f, 0.0f), r, h * 0.54f, sides: 6, pineDark);
                AddCone(surface, p + new Vector3(0.0f, h * 0.48f, 0.0f), r * 0.72f, h * 0.52f, sides: 6, pineMid);
            }
        }
    }

    private static void AddStaggeredHillsideGrove(SurfaceTool surface, Vector3 tileTopCenter, int seed, bool leaveCenterCorridorClear)
    {
        Color trunk = Color.FromHtml("#5E3A22");
        Color spruceDeep = Color.FromHtml("#1F662B");
        Color spruceBright = Color.FromHtml("#36943B");
        Color boulder = Color.FromHtml("#737B80");
        Color boulderDark = Color.FromHtml("#50575C");
        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;

        if (!leaveCenterCorridorClear)
        {
            AddPrism(surface, tileTopCenter + new Vector3(-0.08f * flip, 0.0f, 0.06f), 0.14f, 0.09f, sides: 5, boulder, boulderDark);
            AddBox(surface, tileTopCenter + new Vector3(0.12f * flip, 0.03f, -0.06f), new Vector3(0.20f, 0.05f, 0.05f), trunk, trunk);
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
            AddPrism(surface, p, r * 0.22f, 0.09f, sides: 5, trunk, trunk);
            AddCone(surface, p + new Vector3(0.0f, 0.08f, 0.0f), r, h * 0.60f, sides: 6, spruceDeep);
            AddCone(surface, p + new Vector3(0.0f, 0.08f + (h * 0.35f), 0.0f), r * 0.72f, h * 0.55f, sides: 6, spruceBright);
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
