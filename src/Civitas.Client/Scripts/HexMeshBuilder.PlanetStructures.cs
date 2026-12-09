using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class HexMeshBuilder
{
    public static void AddPineCluster(
        SurfaceTool surface,
        Vector3 tileTopCenter,
        int seed,
        bool leaveCenterCorridorClear = false)
    {
        ArgumentNullException.ThrowIfNull(surface);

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

    public static void AddHillsMounds(
        SurfaceTool surface,
        Vector3 tileTopCenter,
        int seed)
    {
        ArgumentNullException.ThrowIfNull(surface);

        Color hillPrimary = Color.FromHtml("#7A8A45");
        Color hillSecondary = Color.FromHtml("#687739");
        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;

        AddCone(surface, tileTopCenter + new Vector3(-0.16f * flip, -0.02f, -0.10f), 0.46f, 0.22f, sides: 7, hillPrimary);
        AddCone(surface, tileTopCenter + new Vector3(0.24f * flip, -0.02f, 0.16f), 0.34f, 0.16f, sides: 7, hillSecondary);
    }

    public static void AddMountainPeaks(
        SurfaceTool surface,
        Vector3 tileTopCenter,
        int seed)
    {
        ArgumentNullException.ThrowIfNull(surface);

        Color rockDark = Color.FromHtml("#464E58");
        Color rockLight = Color.FromHtml("#525B66");
        Color snowColor = Color.FromHtml("#DCE4EE");

        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;
        AddSnowCappedPeak(surface, tileTopCenter + new Vector3(-0.10f * flip, 0.0f, -0.05f), 0.56f, 0.84f, 0.60f, rockDark, snowColor);
        AddSnowCappedPeak(surface, tileTopCenter + new Vector3(0.28f * flip, 0.0f, 0.20f), 0.38f, 0.54f, 0.66f, rockLight, snowColor);
    }

    public static void AddHexOutline(
        SurfaceTool lineSurface,
        Vector3 center,
        float radius,
        float y,
        Color color)
    {
        ArgumentNullException.ThrowIfNull(lineSurface);

        for (int i = 0; i < 6; i++)
        {
            Vector3 c0 = center + HexGridLayout.GetCornerOffset(i, radius);
            Vector3 c1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, radius);
            AddLineSegment(lineSurface, new Vector3(c0.X, y, c0.Z), new Vector3(c1.X, y, c1.Z), color);
        }
    }

    public static void AddHexHighlightRing(
        SurfaceTool surface,
        Vector3 center,
        float outerRadius,
        float innerRadius,
        float y,
        Color color)
    {
        ArgumentNullException.ThrowIfNull(surface);

        for (int i = 0; i < 6; i++)
        {
            Vector3 o0 = center + HexGridLayout.GetCornerOffset(i, outerRadius);
            Vector3 o1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, outerRadius);
            Vector3 i0 = center + HexGridLayout.GetCornerOffset(i, innerRadius);
            Vector3 i1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, innerRadius);

            AddFlatQuad(
                surface,
                new Vector3(i1.X, y, i1.Z),
                new Vector3(i0.X, y, i0.Z),
                new Vector3(o0.X, y, o0.Z),
                new Vector3(o1.X, y, o1.Z),
                color);
        }
    }

    public static void AddSettlerWagon(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        Vector3 tileTopCenter)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        var metalWheel = new Color(0.28f, 0.22f, 0.18f);
        var oxHide = new Color(0.46f, 0.28f, 0.16f);
        var oxDark = new Color(0.32f, 0.19f, 0.10f);
        var oxHorn = new Color(0.92f, 0.88f, 0.76f);

        // Glowing cyan faction base ring clearly readable in 2D and 3D across 360 rotation
        AddFlatRing(emissiveSurface, tileTopCenter, 0.34f, 0.45f, tileTopCenter.Y + 0.025f, 20, CyanFaction);
        AddFlatRing(shadedSurface, tileTopCenter, 0.30f, 0.34f, tileTopCenter.Y + 0.025f, 20, CyanDarkRim);

        // Four chunky low-poly wheels (shifted slightly West so oxen fit cleanly on +X)
        Vector3 wagonOrigin = tileTopCenter + new Vector3(-0.10f, 0.0f, 0.0f);
        ReadOnlySpan<(float Dx, float Dz)> wheelOffsets =
        [
            (-0.14f, -0.14f),
            (0.14f, -0.14f),
            (-0.14f, 0.14f),
            (0.14f, 0.14f),
        ];
        foreach ((float wx, float wz) in wheelOffsets)
        {
            AddBox(
                shadedSurface,
                wagonOrigin + new Vector3(wx, 0.08f, wz),
                new Vector3(0.11f, 0.12f, 0.05f),
                WoodDark,
                metalWheel);
        }

        // Wooden wagon bed + hitch tongue pointing East (+X) toward oxen yoke
        AddBox(shadedSurface, wagonOrigin + new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.44f, 0.07f, 0.25f), WoodWarm, WoodDark);
        AddBox(shadedSurface, wagonOrigin + new Vector3(0.32f, 0.12f, 0.0f), new Vector3(0.26f, 0.03f, 0.04f), WoodWarm, WoodDark);
        AddBox(shadedSurface, wagonOrigin + new Vector3(0.42f, 0.13f, 0.0f), new Vector3(0.04f, 0.04f, 0.24f), WoodWarm, WoodDark);

        // Pair of low-poly oxen silhouettes hitched ahead of the wagon
        ReadOnlySpan<float> oxenZ = [-0.09f, 0.09f];
        foreach (float oz in oxenZ)
        {
            Vector3 oxCenter = wagonOrigin + new Vector3(0.42f, 0.0f, oz);
            AddBox(shadedSurface, oxCenter + new Vector3(0.0f, 0.11f, 0.0f), new Vector3(0.18f, 0.11f, 0.09f), oxHide, oxDark);
            AddBox(shadedSurface, oxCenter + new Vector3(0.11f, 0.13f, 0.0f), new Vector3(0.08f, 0.08f, 0.07f), oxHide, oxDark);
            AddBox(shadedSurface, oxCenter + new Vector3(0.13f, 0.18f, -0.04f), new Vector3(0.02f, 0.04f, 0.02f), oxHorn, oxHorn);
            AddBox(shadedSurface, oxCenter + new Vector3(0.13f, 0.18f, 0.04f), new Vector3(0.02f, 0.04f, 0.02f), oxHorn, oxHorn);
        }

        // Arched low-poly pioneer canvas canopy
        float baseY = wagonOrigin.Y + 0.175f;
        float midY = wagonOrigin.Y + 0.33f;
        float ridgeY = wagonOrigin.Y + 0.41f;
        float x0 = wagonOrigin.X - 0.20f;
        float x1 = wagonOrigin.X + 0.20f;
        const float zW = 0.125f;
        const float zMid = 0.105f;

        var flB = new Vector3(x1, baseY, wagonOrigin.Z - zW);
        var frB = new Vector3(x1, baseY, wagonOrigin.Z + zW);
        var blB = new Vector3(x0, baseY, wagonOrigin.Z - zW);
        var brB = new Vector3(x0, baseY, wagonOrigin.Z + zW);

        var flM = new Vector3(x1, midY, wagonOrigin.Z - zMid);
        var frM = new Vector3(x1, midY, wagonOrigin.Z + zMid);
        var blM = new Vector3(x0, midY, wagonOrigin.Z - zMid);
        var brM = new Vector3(x0, midY, wagonOrigin.Z + zMid);

        var fRidge = new Vector3(x1, ridgeY, wagonOrigin.Z);
        var bRidge = new Vector3(x0, ridgeY, wagonOrigin.Z);

        // Canopy sides & roof slopes (clockwise from outside)
        AddFlatQuad(shadedSurface, flM, blM, blB, flB, CreamShade);
        AddFlatQuad(shadedSurface, brM, frM, frB, brB, CreamShade);
        AddFlatQuad(shadedSurface, fRidge, bRidge, blM, flM, CreamLight);
        AddFlatQuad(shadedSurface, bRidge, fRidge, frM, brM, CreamLight);

        // Front (+X) & Back (-X) canvas caps
        AddFlatQuad(shadedSurface, frM, flM, flB, frB, WoodDark);
        AddFlatTriangle(shadedSurface, frM, fRidge, flM, WoodDark);
        AddFlatQuad(shadedSurface, blM, brM, brB, blB, CreamShade);
        AddFlatTriangle(shadedSurface, blM, bRidge, brM, CreamLight);

        // Survey flag mast + glowing double-sided cyan pennant on rear-left corner
        Vector3 flagBase = wagonOrigin + new Vector3(-0.18f, 0.17f, -0.14f);
        AddBox(shadedSurface, flagBase + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.025f, 0.44f, 0.025f), WoodWarm, WoodDark);
        Vector3 p0 = flagBase + new Vector3(0.0f, 0.43f, 0.0f);
        Vector3 p1 = flagBase + new Vector3(0.0f, 0.30f, 0.0f);
        Vector3 p2 = flagBase + new Vector3(-0.19f, 0.365f, 0.0f);
        AddFlatTriangle(emissiveSurface, p0, p1, p2, CyanFaction);
        AddFlatTriangle(emissiveSurface, p0, p2, p1, CyanFaction);
    }

    public static void AddPioneerCamp(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        Vector3 tileTopCenter)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        // Glowing cyan camp perimeter ring
        AddFlatRing(emissiveSurface, tileTopCenter, 0.38f, 0.48f, tileTopCenter.Y + 0.024f, 20, CyanFaction);
        AddFlatRing(shadedSurface, tileTopCenter, 0.34f, 0.38f, tileTopCenter.Y + 0.024f, 20, CyanDarkRim);

        // Stylized cream A-frame pioneer tent with timber ridge pole
        Vector3 tentCenter = tileTopCenter + new Vector3(-0.12f, 0.0f, -0.04f);
        float baseY = tentCenter.Y + 0.01f;
        float peakY = tentCenter.Y + 0.34f;
        float x0 = tentCenter.X - 0.22f;
        float x1 = tentCenter.X + 0.22f;
        float z0 = tentCenter.Z - 0.18f;
        float z1 = tentCenter.Z + 0.18f;

        var n0 = new Vector3(x0, baseY, z0);
        var n1 = new Vector3(x1, baseY, z0);
        var s0 = new Vector3(x0, baseY, z1);
        var s1 = new Vector3(x1, baseY, z1);
        var r0 = new Vector3(x0, peakY, tentCenter.Z);
        var r1 = new Vector3(x1, peakY, tentCenter.Z);

        AddFlatQuad(shadedSurface, r1, r0, n0, n1, CreamLight);
        AddFlatQuad(shadedSurface, r0, r1, s1, s0, CreamShade);
        AddFlatTriangle(shadedSurface, s1, r1, n1, WoodDark);
        AddFlatTriangle(shadedSurface, n0, r0, s0, CreamShade);
        AddBox(shadedSurface, tentCenter + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.48f, 0.03f, 0.03f), WoodWarm, WoodDark);

        // Stacked timber logs beside the tent
        Vector3 logBase = tileTopCenter + new Vector3(0.20f, 0.04f, 0.16f);
        AddBox(shadedSurface, logBase + new Vector3(0.0f, 0.0f, -0.05f), new Vector3(0.24f, 0.06f, 0.06f), WoodWarm, WoodDark);
        AddBox(shadedSurface, logBase + new Vector3(0.0f, 0.0f, 0.04f), new Vector3(0.24f, 0.06f, 0.06f), WoodWarm, WoodDark);
        AddBox(shadedSurface, logBase + new Vector3(0.0f, 0.055f, -0.005f), new Vector3(0.22f, 0.06f, 0.06f), WoodWarm, WoodDark);

        // Tall cyan banner flagpole
        Vector3 poleBase = tileTopCenter + new Vector3(0.22f, 0.01f, -0.18f);
        AddBox(shadedSurface, poleBase + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.035f, 0.68f, 0.035f), WoodWarm, WoodDark);
        Vector3 bTop = poleBase + new Vector3(0.0f, 0.67f, 0.0f);
        Vector3 bBot = poleBase + new Vector3(0.0f, 0.45f, 0.0f);
        Vector3 bTip = poleBase + new Vector3(0.26f, 0.56f, 0.0f);
        AddFlatTriangle(emissiveSurface, bTop, bTip, bBot, CyanFaction);
        AddFlatTriangle(emissiveSurface, bTop, bBot, bTip, CyanFaction);
    }

    public static void AddCity(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        Vector3 tileTopCenter)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        var stoneLight = new Color(0.84f, 0.85f, 0.88f);
        var stoneDark = new Color(0.60f, 0.63f, 0.68f);
        var roofTerra = new Color(0.82f, 0.34f, 0.22f);
        var roofShade = new Color(0.64f, 0.24f, 0.15f);

        // Glowing cyan city ring
        AddFlatRing(emissiveSurface, tileTopCenter, 0.44f, 0.55f, tileTopCenter.Y + 0.025f, 24, CyanFaction);
        AddFlatRing(shadedSurface, tileTopCenter, 0.39f, 0.44f, tileTopCenter.Y + 0.025f, 24, CyanDarkRim);

        // Central Citadel Keep + spire roof
        Vector3 keepCenter = tileTopCenter + new Vector3(0.0f, 0.0f, -0.04f);
        AddBox(shadedSurface, keepCenter + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.32f, 0.44f, 0.32f), stoneLight, stoneDark);
        AddBox(shadedSurface, keepCenter + new Vector3(0.0f, 0.46f, 0.0f), new Vector3(0.36f, 0.06f, 0.36f), stoneLight, stoneDark);
        AddCone(shadedSurface, keepCenter + new Vector3(0.0f, 0.49f, 0.0f), 0.24f, 0.26f, sides: 4, roofTerra);

        // Surrounding low-poly houses with terracotta pitched roofs
        ReadOnlySpan<(float Dx, float Dz, float W, float H, float D)> houses =
        [
            (-0.30f, 0.16f, 0.18f, 0.18f, 0.16f),
            (0.28f, 0.18f, 0.20f, 0.16f, 0.16f),
            (-0.26f, -0.22f, 0.16f, 0.15f, 0.15f),
            (0.28f, -0.18f, 0.17f, 0.17f, 0.15f),
        ];

        foreach ((float hx, float hz, float w, float h, float d) in houses)
        {
            Vector3 hc = tileTopCenter + new Vector3(hx, 0.0f, hz);
            AddBox(shadedSurface, hc + new Vector3(0.0f, h * 0.5f, 0.0f), new Vector3(w, h, d), CreamLight, CreamShade);
            AddCone(shadedSurface, hc + new Vector3(0.0f, h, 0.0f), MathF.Max(w, d) * 0.72f, 0.12f, sides: 4, roofShade);
        }

        // Tall glowing cyan citadel banner above keep
        Vector3 mastBase = keepCenter + new Vector3(0.0f, 0.74f, 0.0f);
        AddBox(shadedSurface, mastBase + new Vector3(0.0f, 0.16f, 0.0f), new Vector3(0.03f, 0.32f, 0.03f), WoodWarm, WoodDark);
        Vector3 f0 = mastBase + new Vector3(0.0f, 0.31f, 0.0f);
        Vector3 f1 = mastBase + new Vector3(0.0f, 0.13f, 0.0f);
        Vector3 f2 = mastBase + new Vector3(0.26f, 0.22f, 0.0f);
        AddFlatTriangle(emissiveSurface, f0, f2, f1, CyanFaction);
        AddFlatTriangle(emissiveSurface, f0, f1, f2, CyanFaction);
    }

    public static void AddSpecializedSite(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        Vector3 tileTopCenter,
        SpecializedSiteKind kind)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        switch (kind)
        {
            case SpecializedSiteKind.Outpost:
                AddOutpostSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.SmallCity:
                AddCity(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.LargeCity:
                AddLargeCitySite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.BorderPost:
                AddBorderPostSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.IndustrialDistrict:
                AddIndustrialDistrictSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.SecretResearchFacility:
                AddSecretResearchFacilitySite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.IntelligenceHeadquarters:
                AddIntelligenceHqSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.MilitaryZone:
                AddMilitaryZoneSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
        }
    }

    private static void AddOutpostSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        AddFlatRing(emissive, pos, 0.36f, 0.45f, pos.Y + 0.024f, 18, CyanFaction);
        AddFlatRing(shaded, pos, 0.32f, 0.36f, pos.Y + 0.024f, 18, CyanDarkRim);

        // Timber watchtower + palisade corners
        AddBox(shaded, pos + new Vector3(-0.04f, 0.24f, 0.0f), new Vector3(0.20f, 0.48f, 0.20f), WoodWarm, WoodDark);
        AddBox(shaded, pos + new Vector3(-0.04f, 0.50f, 0.0f), new Vector3(0.26f, 0.06f, 0.26f), WoodWarm, WoodDark);
        AddCone(shaded, pos + new Vector3(-0.04f, 0.53f, 0.0f), 0.20f, 0.16f, 4, CreamLight);

        ReadOnlySpan<(float Dx, float Dz)> posts = [(-0.26f, -0.22f), (0.24f, -0.22f), (-0.26f, 0.22f), (0.24f, 0.22f)];
        foreach ((float px, float pz) in posts)
        {
            AddBox(shaded, pos + new Vector3(px, 0.10f, pz), new Vector3(0.06f, 0.20f, 0.06f), WoodWarm, WoodDark);
        }

        Vector3 mast = pos + new Vector3(0.22f, 0.0f, 0.18f);
        AddBox(shaded, mast + new Vector3(0.0f, 0.28f, 0.0f), new Vector3(0.03f, 0.56f, 0.03f), WoodWarm, WoodDark);
        AddFlatTriangle(emissive, mast + new Vector3(0.0f, 0.55f, 0.0f), mast + new Vector3(0.22f, 0.46f, 0.0f), mast + new Vector3(0.0f, 0.37f, 0.0f), CyanFaction);
        AddFlatTriangle(emissive, mast + new Vector3(0.0f, 0.55f, 0.0f), mast + new Vector3(0.0f, 0.37f, 0.0f), mast + new Vector3(0.22f, 0.46f, 0.0f), CyanFaction);
    }

    private static void AddLargeCitySite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        var goldRing = Color.FromHtml("#FBBF24");
        var steelLight = new Color(0.76f, 0.82f, 0.88f);
        var steelDark = new Color(0.46f, 0.52f, 0.60f);
        var towerGlass = new Color(0.22f, 0.48f, 0.66f);

        AddFlatRing(emissive, pos, 0.48f, 0.60f, pos.Y + 0.026f, 24, goldRing);
        AddFlatRing(emissive, pos, 0.41f, 0.46f, pos.Y + 0.025f, 24, CyanFaction);

        // Grand central metropolis spire
        AddBox(shaded, pos + new Vector3(0.0f, 0.40f, 0.0f), new Vector3(0.28f, 0.80f, 0.28f), steelLight, towerGlass);
        AddBox(shaded, pos + new Vector3(0.0f, 0.84f, 0.0f), new Vector3(0.18f, 0.14f, 0.18f), steelLight, steelDark);
        AddCone(emissive, pos + new Vector3(0.0f, 0.91f, 0.0f), 0.12f, 0.24f, 4, goldRing);

        // Four urban district towers
        ReadOnlySpan<(float Dx, float Dz, float H)> blocks =
        [
            (-0.32f, -0.20f, 0.44f),
            (0.32f, -0.22f, 0.38f),
            (-0.30f, 0.26f, 0.36f),
            (0.30f, 0.24f, 0.48f),
        ];
        foreach ((float bx, float bz, float bh) in blocks)
        {
            AddBox(shaded, pos + new Vector3(bx, bh * 0.5f, bz), new Vector3(0.20f, bh, 0.20f), steelLight, steelDark);
        }
    }

    private static void AddBorderPostSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        var emerald = Color.FromHtml("#34D399");
        var stoneLight = new Color(0.68f, 0.72f, 0.78f);
        var stoneDark = new Color(0.42f, 0.47f, 0.54f);

        AddFlatRing(emissive, pos, 0.38f, 0.48f, pos.Y + 0.024f, 20, emerald);
        AddBox(shaded, pos + new Vector3(-0.24f, 0.24f, 0.0f), new Vector3(0.18f, 0.48f, 0.22f), stoneLight, stoneDark);
        AddBox(shaded, pos + new Vector3(0.24f, 0.24f, 0.0f), new Vector3(0.18f, 0.48f, 0.22f), stoneLight, stoneDark);
        AddBox(shaded, pos + new Vector3(0.0f, 0.46f, 0.0f), new Vector3(0.66f, 0.10f, 0.18f), stoneLight, stoneDark);
        AddBox(emissive, pos + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.34f, 0.06f, 0.06f), emerald, emerald);
    }

    private static void AddIndustrialDistrictSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        var amber = Color.FromHtml("#F59E0B");
        var brick = new Color(0.56f, 0.34f, 0.24f);
        var brickDark = new Color(0.38f, 0.22f, 0.16f);
        var steel = new Color(0.48f, 0.52f, 0.58f);

        AddFlatRing(emissive, pos, 0.40f, 0.50f, pos.Y + 0.024f, 20, amber);
        AddBox(shaded, pos + new Vector3(-0.08f, 0.15f, 0.04f), new Vector3(0.46f, 0.30f, 0.36f), steel, brick);
        AddBox(shaded, pos + new Vector3(0.22f, 0.34f, -0.18f), new Vector3(0.10f, 0.68f, 0.10f), brick, brickDark);
        AddBox(shaded, pos + new Vector3(0.06f, 0.29f, -0.22f), new Vector3(0.10f, 0.58f, 0.10f), brick, brickDark);
        AddBox(emissive, pos + new Vector3(0.22f, 0.69f, -0.18f), new Vector3(0.08f, 0.05f, 0.08f), amber, amber);
        AddBox(emissive, pos + new Vector3(-0.08f, 0.14f, 0.23f), new Vector3(0.28f, 0.08f, 0.04f), amber, amber);
    }

    private static void AddSecretResearchFacilitySite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        // Area 51: stealth black-slate dome + perimeter beacons + violet classified ring
        var violet = Color.FromHtml("#A855F7");
        var stealthDark = new Color(0.16f, 0.20f, 0.28f);
        var stealthPlate = new Color(0.28f, 0.34f, 0.44f);

        AddFlatRing(emissive, pos, 0.40f, 0.52f, pos.Y + 0.025f, 24, violet);
        AddFlatRing(emissive, pos, 0.28f, 0.33f, pos.Y + 0.025f, 24, CyanFaction);

        AddPrism(shaded, pos + new Vector3(0.0f, 0.02f, 0.0f), 0.34f, 0.10f, 8, stealthPlate, stealthDark);
        AddCone(shaded, pos + new Vector3(0.0f, 0.12f, 0.0f), 0.28f, 0.26f, 8, stealthPlate);
        AddBox(shaded, pos + new Vector3(0.0f, 0.42f, 0.0f), new Vector3(0.04f, 0.22f, 0.04f), stealthPlate, stealthDark);
        AddBox(emissive, pos + new Vector3(0.0f, 0.54f, 0.0f), new Vector3(0.09f, 0.07f, 0.09f), violet, violet);
    }

    private static void AddIntelligenceHqSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        var obsidianTop = new Color(0.24f, 0.32f, 0.44f);
        var obsidianSide = new Color(0.12f, 0.18f, 0.28f);

        AddFlatRing(emissive, pos, 0.38f, 0.49f, pos.Y + 0.024f, 20, CyanFaction);
        AddBox(shaded, pos + new Vector3(0.0f, 0.28f, 0.0f), new Vector3(0.30f, 0.56f, 0.30f), obsidianTop, obsidianSide);
        AddBox(shaded, pos + new Vector3(-0.22f, 0.14f, 0.16f), new Vector3(0.16f, 0.28f, 0.16f), obsidianTop, obsidianSide);
        AddBox(shaded, pos + new Vector3(0.22f, 0.14f, -0.16f), new Vector3(0.16f, 0.28f, 0.16f), obsidianTop, obsidianSide);
        AddBox(emissive, pos + new Vector3(0.0f, 0.59f, 0.0f), new Vector3(0.18f, 0.07f, 0.18f), CyanFaction, CyanFaction);
    }

    private static void AddMilitaryZoneSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        var tacticalRed = Color.FromHtml("#F87171");
        var armorLight = new Color(0.42f, 0.46f, 0.42f);
        var armorDark = new Color(0.26f, 0.30f, 0.26f);

        AddFlatRing(emissive, pos, 0.42f, 0.52f, pos.Y + 0.025f, 16, tacticalRed);
        AddBox(shaded, pos + new Vector3(0.0f, 0.16f, 0.0f), new Vector3(0.36f, 0.32f, 0.36f), armorLight, armorDark);

        ReadOnlySpan<(float Dx, float Dz)> turrets = [(-0.24f, -0.24f), (0.24f, -0.24f), (-0.24f, 0.24f), (0.24f, 0.24f)];
        foreach ((float tx, float tz) in turrets)
        {
            AddBox(shaded, pos + new Vector3(tx, 0.20f, tz), new Vector3(0.14f, 0.40f, 0.14f), armorLight, armorDark);
        }

        AddBox(emissive, pos + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.16f, 0.05f, 0.16f), tacticalRed, tacticalRed);
    }

}
