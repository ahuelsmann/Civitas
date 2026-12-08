using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Procedural flat-shaded low-poly mesh builder for flush beveled Pointy-Top hex tiles, terrain props,
/// cyan civilization borders, Jump Gate portals, stylized fog clouds, Settler wagons, Pioneer Camps,
/// Cities, and celestial bodies.
/// Uses Godot clockwise front-face winding with outward normals computed via (v2 - v0).Cross(v1 - v0).
/// </summary>
internal static class HexMeshBuilder
{
    private static readonly Color CyanFaction = new(0.16f, 0.90f, 1.00f);
    private static readonly Color CyanDarkRim = new(0.06f, 0.38f, 0.48f);
    private static readonly Color WoodWarm = new(0.56f, 0.35f, 0.19f);
    private static readonly Color WoodDark = new(0.36f, 0.22f, 0.12f);
    private static readonly Color CreamLight = new(0.97f, 0.94f, 0.84f);
    private static readonly Color CreamShade = new(0.86f, 0.82f, 0.71f);

    public static void AddBeveledHexTile(
        SurfaceTool surface,
        Vector3 center,
        float radius,
        float plateauHeight,
        float bevelDrop,
        Color plateauColor,
        Color bevelColor,
        Color skirtColor)
    {
        ArgumentNullException.ThrowIfNull(surface);

        const float innerScale = 0.88f;
        float topY = plateauHeight;
        float rimY = MathF.Max(0.02f, plateauHeight - bevelDrop);
        var innerCenter = new Vector3(center.X, topY, center.Z);

        for (int i = 0; i < 6; i++)
        {
            Vector3 outer0 = HexGridLayout.GetCornerOffset(i, radius);
            Vector3 outer1 = HexGridLayout.GetCornerOffset((i + 1) % 6, radius);
            Vector3 inner0 = outer0 * innerScale;
            Vector3 inner1 = outer1 * innerScale;

            var i0 = new Vector3(center.X + inner0.X, topY, center.Z + inner0.Z);
            var i1 = new Vector3(center.X + inner1.X, topY, center.Z + inner1.Z);
            var o0 = new Vector3(center.X + outer0.X, rimY, center.Z + outer0.Z);
            var o1 = new Vector3(center.X + outer1.X, rimY, center.Z + outer1.Z);
            var b0 = new Vector3(center.X + outer0.X, 0.0f, center.Z + outer0.Z);
            var b1 = new Vector3(center.X + outer1.X, 0.0f, center.Z + outer1.Z);

            // Top plateau triangle (clockwise when viewed from +Y)
            AddFlatTriangle(surface, innerCenter, i0, i1, plateauColor);

            // Bevel rim quad (clockwise when viewed from outside/+Y)
            AddFlatQuad(surface, i1, i0, o0, o1, bevelColor);

            // Vertical terrain skirt down to baseline (clockwise when viewed from outside)
            if (rimY > 0.005f)
            {
                AddFlatQuad(surface, o1, o0, b0, b1, skirtColor);
            }
        }
    }

    public static void AddShorelineRim(
        SurfaceTool surface,
        Vector3 center,
        float radius,
        float elevation,
        HexDirection direction,
        Color rimColor)
    {
        ArgumentNullException.ThrowIfNull(surface);

        int dirIndex = (int)direction;
        Vector3 outer0 = center + HexGridLayout.GetCornerOffset(dirIndex, radius);
        Vector3 outer1 = center + HexGridLayout.GetCornerOffset((dirIndex + 1) % 6, radius);
        Vector3 inner0 = center + HexGridLayout.GetCornerOffset(dirIndex, radius * 0.84f);
        Vector3 inner1 = center + HexGridLayout.GetCornerOffset((dirIndex + 1) % 6, radius * 0.84f);

        float y = elevation + 0.014f;
        AddFlatQuad(
            surface,
            new Vector3(inner1.X, y, inner1.Z),
            new Vector3(inner0.X, y, inner0.Z),
            new Vector3(outer0.X, y, outer0.Z),
            new Vector3(outer1.X, y, outer1.Z),
            rimColor);
    }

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
                (-0.46f, -0.14f, 0.42f, 0.16f),
                (0.46f, 0.16f, 0.44f, 0.17f),
            ]
            :
            [
                (-0.28f, -0.18f, 0.46f, 0.18f),
                (0.24f, -0.22f, 0.40f, 0.16f),
                (0.02f, 0.24f, 0.50f, 0.20f),
                (-0.22f, 0.22f, 0.36f, 0.15f),
            ];

        Color trunkColor = Color.FromHtml("#5C3A21");
        for (int i = 0; i < trees.Length; i++)
        {
            if (!leaveCenterCorridorClear && ((seed + i) & 0x3) == 3 && i == 3)
            {
                continue;
            }

            (float dx, float dz, float h, float r) = trees[i];
            float jitterX = (((seed >> (i * 2)) & 1) == 0 ? 1.0f : -1.0f) * 0.03f;
            float jitterZ = (((seed >> ((i * 2) + 1)) & 1) == 0 ? 1.0f : -1.0f) * 0.03f;
            Vector3 treeBase = tileTopCenter + new Vector3(dx + jitterX, 0.0f, dz + jitterZ);

            AddPrism(surface, treeBase, r * 0.24f, 0.10f, sides: 5, trunkColor, trunkColor);

            Color lowerGreen = i % 2 == 0
                ? Color.FromHtml("#1F5E22")
                : Color.FromHtml("#256B28");
            Color upperGreen = Color.FromHtml("#2E7D32");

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

    public static void AddCloudFogTile(
        SurfaceTool fogSurface,
        Vector3 center,
        float radius,
        float y,
        int seed,
        bool isExploredOnly)
    {
        ArgumentNullException.ThrowIfNull(fogSurface);

        if (isExploredOnly)
        {
            var mistColor = new Color(0.102f, 0.149f, 0.212f, 0.28f);
            AddHexCap(fogSurface, center, radius, y - 0.02f, y, mistColor, mistColor);
            return;
        }

        Color cloudBaseTop = Color.FromHtml("#263447");
        Color cloudBaseSide = Color.FromHtml("#1A2636");
        Color cloudPuffTop = Color.FromHtml("#7E94AD");
        Color cloudPuffSide = Color.FromHtml("#536880");

        AddHexCap(fogSurface, center, radius, 0.10f, y, cloudBaseTop, cloudBaseSide);

        float flipX = (seed & 1) == 0 ? 1.0f : -1.0f;
        float flipZ = (seed & 2) == 0 ? 1.0f : -1.0f;
        AddHexCap(fogSurface, center + new Vector3(0.18f * flipX, 0.0f, -0.14f * flipZ), radius * 0.52f, y, y + 0.14f, cloudPuffTop, cloudPuffSide);
        AddHexCap(fogSurface, center + new Vector3(-0.22f * flipX, 0.0f, 0.16f * flipZ), radius * 0.42f, y, y + 0.10f, cloudPuffTop, cloudPuffSide);
    }

    public static void AddCosmicNebulaFogTile(
        SurfaceTool fogSurface,
        Vector3 center,
        float radius,
        float y,
        int seed,
        Color baseColor,
        Color puffColor)
    {
        ArgumentNullException.ThrowIfNull(fogSurface);

        AddHexCap(fogSurface, center, radius, y - 0.04f, y, baseColor, baseColor);
        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;
        AddHexCap(fogSurface, center + new Vector3(0.16f * flip, 0.0f, 0.10f * flip), radius * 0.56f, y, y + 0.09f, puffColor, baseColor);
    }

    public static void AddRibbonSegment(
        SurfaceTool surface,
        Vector3 start,
        Vector3 end,
        float halfWidth,
        float thickness,
        Color topColor,
        Color sideColor)
    {
        ArgumentNullException.ThrowIfNull(surface);

        Vector3 delta = end - start;
        delta.Y = 0.0f;
        if (delta.LengthSquared() < 0.00001f)
        {
            return;
        }

        Vector3 forward = delta.Normalized();
        Vector3 right = new(-forward.Z, 0.0f, forward.X);

        Vector3 sL = start + (right * halfWidth);
        Vector3 sR = start - (right * halfWidth);
        Vector3 eR = end - (right * halfWidth);
        Vector3 eL = end + (right * halfWidth);

        float yBotS = start.Y;
        float yBotE = end.Y;
        float yTopS = start.Y + thickness;
        float yTopE = end.Y + thickness;

        var sLTop = new Vector3(sL.X, yTopS, sL.Z);
        var sRTop = new Vector3(sR.X, yTopS, sR.Z);
        var eRTop = new Vector3(eR.X, yTopE, eR.Z);
        var eLTop = new Vector3(eL.X, yTopE, eL.Z);

        var sLBot = new Vector3(sL.X, yBotS, sL.Z);
        var sRBot = new Vector3(sR.X, yBotS, sR.Z);
        var eRBot = new Vector3(eR.X, yBotE, eR.Z);
        var eLBot = new Vector3(eL.X, yBotE, eL.Z);

        // Top face (clockwise from +Y)
        AddFlatQuad(surface, sRTop, eRTop, eLTop, sLTop, topColor);
        if (thickness > 0.005f)
        {
            AddFlatQuad(surface, sLTop, eLTop, eLBot, sLBot, sideColor);
            AddFlatQuad(surface, eRTop, sRTop, sRBot, eRBot, sideColor);
            AddFlatQuad(surface, sRTop, sLTop, sLBot, sRBot, sideColor);
            AddFlatQuad(surface, eLTop, eRTop, eRBot, eLBot, sideColor);
        }
    }

    public static void AddPathArrowhead(
        SurfaceTool surface,
        Vector3 baseCenter,
        Vector3 tip,
        float halfWidth,
        float thickness,
        Color topColor,
        Color sideColor)
    {
        ArgumentNullException.ThrowIfNull(surface);

        Vector3 delta = tip - baseCenter;
        delta.Y = 0.0f;
        if (delta.LengthSquared() < 0.00001f)
        {
            return;
        }

        Vector3 forward = delta.Normalized();
        Vector3 right = new(-forward.Z, 0.0f, forward.X);

        Vector3 bL = baseCenter + (right * halfWidth);
        Vector3 bR = baseCenter - (right * halfWidth);

        float yBotBase = baseCenter.Y;
        float yTopBase = baseCenter.Y + thickness;
        float yBotTip = tip.Y;
        float yTopTip = tip.Y + thickness;

        var bLTop = new Vector3(bL.X, yTopBase, bL.Z);
        var bRTop = new Vector3(bR.X, yTopBase, bR.Z);
        var tipTop = new Vector3(tip.X, yTopTip, tip.Z);

        var bLBot = new Vector3(bL.X, yBotBase, bL.Z);
        var bRBot = new Vector3(bR.X, yBotBase, bR.Z);
        var tipBot = new Vector3(tip.X, yBotTip, tip.Z);

        // Top face (clockwise from +Y)
        AddFlatTriangle(surface, bRTop, tipTop, bLTop, topColor);
        if (thickness > 0.005f)
        {
            AddFlatQuad(surface, bRTop, bLTop, bLBot, bRBot, sideColor);
            AddFlatQuad(surface, tipTop, bRTop, bRBot, tipBot, sideColor);
            AddFlatQuad(surface, bLTop, tipTop, tipBot, bLBot, sideColor);
        }
    }

    public static void AddHexCap(
        SurfaceTool surface,
        Vector3 center,
        float radius,
        float yBottom,
        float yTop,
        Color topColor,
        Color sideColor)
    {
        ArgumentNullException.ThrowIfNull(surface);

        var centerTop = new Vector3(center.X, yTop, center.Z);
        for (int i = 0; i < 6; i++)
        {
            Vector3 o0 = HexGridLayout.GetCornerOffset(i, radius);
            Vector3 o1 = HexGridLayout.GetCornerOffset((i + 1) % 6, radius);
            var t0 = new Vector3(center.X + o0.X, yTop, center.Z + o0.Z);
            var t1 = new Vector3(center.X + o1.X, yTop, center.Z + o1.Z);
            var b0 = new Vector3(center.X + o0.X, yBottom, center.Z + o0.Z);
            var b1 = new Vector3(center.X + o1.X, yBottom, center.Z + o1.Z);

            AddFlatTriangle(surface, centerTop, t0, t1, topColor);
            if (yTop - yBottom > 0.004f)
            {
                AddFlatQuad(surface, t1, t0, b0, b1, sideColor);
            }
        }
    }

    public static void AddBox(
        SurfaceTool surface,
        Vector3 center,
        Vector3 size,
        Color topColor,
        Color sideColor)
    {
        ArgumentNullException.ThrowIfNull(surface);

        float hx = size.X * 0.5f;
        float hy = size.Y * 0.5f;
        float hz = size.Z * 0.5f;

        var p000 = new Vector3(center.X - hx, center.Y - hy, center.Z - hz);
        var p100 = new Vector3(center.X + hx, center.Y - hy, center.Z - hz);
        var p101 = new Vector3(center.X + hx, center.Y - hy, center.Z + hz);
        var p001 = new Vector3(center.X - hx, center.Y - hy, center.Z + hz);

        var p010 = new Vector3(center.X - hx, center.Y + hy, center.Z - hz);
        var p110 = new Vector3(center.X + hx, center.Y + hy, center.Z - hz);
        var p111 = new Vector3(center.X + hx, center.Y + hy, center.Z + hz);
        var p011 = new Vector3(center.X - hx, center.Y + hy, center.Z + hz);

        // Top (+Y) & Bottom (-Y)
        AddFlatQuad(surface, p010, p110, p111, p011, topColor);
        AddFlatQuad(surface, p001, p101, p100, p000, sideColor);
        // Four exterior sides (+Z, -Z, -X, +X)
        AddFlatQuad(surface, p011, p111, p101, p001, sideColor);
        AddFlatQuad(surface, p110, p010, p000, p100, sideColor);
        AddFlatQuad(surface, p010, p011, p001, p000, sideColor);
        AddFlatQuad(surface, p111, p110, p100, p101, sideColor);
    }

    public static void AddFlatRing(
        SurfaceTool surface,
        Vector3 center,
        float innerRadius,
        float outerRadius,
        float y,
        int segments,
        Color color)
    {
        ArgumentNullException.ThrowIfNull(surface);

        for (int i = 0; i < segments; i++)
        {
            float a0 = MathF.Tau * i / segments;
            float a1 = MathF.Tau * ((i + 1) % segments) / segments;

            var i0 = new Vector3(center.X + (innerRadius * MathF.Cos(a0)), y, center.Z + (innerRadius * MathF.Sin(a0)));
            var i1 = new Vector3(center.X + (innerRadius * MathF.Cos(a1)), y, center.Z + (innerRadius * MathF.Sin(a1)));
            var o0 = new Vector3(center.X + (outerRadius * MathF.Cos(a0)), y, center.Z + (outerRadius * MathF.Sin(a0)));
            var o1 = new Vector3(center.X + (outerRadius * MathF.Cos(a1)), y, center.Z + (outerRadius * MathF.Sin(a1)));

            AddFlatQuad(surface, i1, i0, o0, o1, color);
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

    public static StandardMaterial3D CreateVertexColorMaterial(
        bool unshaded = false,
        float roughness = 0.85f,
        bool transparent = false,
        float emissionEnergy = 0.0f)
    {
        var material = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = roughness,
            ShadingMode = unshaded
                ? BaseMaterial3D.ShadingModeEnum.Unshaded
                : BaseMaterial3D.ShadingModeEnum.PerPixel,
        };

        if (transparent)
        {
            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        }

        if (emissionEnergy > 0.0f)
        {
            material.EmissionEnabled = true;
            material.Emission = CyanFaction;
            material.EmissionEnergyMultiplier = emissionEnergy;
        }

        return material;
    }

    public static void AddFlatTriangle(SurfaceTool surface, Vector3 v0, Vector3 v1, Vector3 v2, Color color)
    {
        ArgumentNullException.ThrowIfNull(surface);

        // Godot front faces are clockwise; (v2 - v0).Cross(v1 - v0) points toward the viewer.
        Vector3 normal = (v2 - v0).Cross(v1 - v0);
        normal = normal.LengthSquared() > 0.000001f ? normal.Normalized() : Vector3.Up;

        surface.SetNormal(normal);
        surface.SetColor(color);
        surface.AddVertex(v0);

        surface.SetNormal(normal);
        surface.SetColor(color);
        surface.AddVertex(v1);

        surface.SetNormal(normal);
        surface.SetColor(color);
        surface.AddVertex(v2);
    }

    public static void AddFlatQuad(SurfaceTool surface, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Color color)
    {
        AddFlatTriangle(surface, v0, v1, v2, color);
        AddFlatTriangle(surface, v0, v2, v3, color);
    }

    public static void AddLineSegment(SurfaceTool lineSurface, Vector3 start, Vector3 end, Color color)
    {
        ArgumentNullException.ThrowIfNull(lineSurface);
        lineSurface.SetColor(color);
        lineSurface.AddVertex(start);
        lineSurface.SetColor(color);
        lineSurface.AddVertex(end);
    }

    private static void AddSnowCappedPeak(
        SurfaceTool surface,
        Vector3 baseCenter,
        float radius,
        float height,
        float snowLineRatio,
        Color rockColor,
        Color snowColor)
    {
        const int sides = 5;
        float midY = baseCenter.Y + (height * snowLineRatio);
        float snowRadius = radius * (1.0f - snowLineRatio);
        var apex = new Vector3(baseCenter.X, baseCenter.Y + height, baseCenter.Z);

        for (int i = 0; i < sides; i++)
        {
            float a0 = MathF.Tau * i / sides;
            float a1 = MathF.Tau * ((i + 1) % sides) / sides;

            var b0 = new Vector3(baseCenter.X + (radius * MathF.Cos(a0)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a0)));
            var b1 = new Vector3(baseCenter.X + (radius * MathF.Cos(a1)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a1)));
            var m0 = new Vector3(baseCenter.X + (snowRadius * MathF.Cos(a0)), midY, baseCenter.Z + (snowRadius * MathF.Sin(a0)));
            var m1 = new Vector3(baseCenter.X + (snowRadius * MathF.Cos(a1)), midY, baseCenter.Z + (snowRadius * MathF.Sin(a1)));

            AddFlatQuad(surface, m1, m0, b0, b1, rockColor);
            AddFlatTriangle(surface, m1, apex, m0, snowColor);
        }
    }

    private static void AddCone(SurfaceTool surface, Vector3 baseCenter, float radius, float height, int sides, Color color)
    {
        var apex = new Vector3(baseCenter.X, baseCenter.Y + height, baseCenter.Z);
        for (int i = 0; i < sides; i++)
        {
            float a0 = MathF.Tau * i / sides;
            float a1 = MathF.Tau * ((i + 1) % sides) / sides;
            var b0 = new Vector3(baseCenter.X + (radius * MathF.Cos(a0)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a0)));
            var b1 = new Vector3(baseCenter.X + (radius * MathF.Cos(a1)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a1)));

            AddFlatTriangle(surface, b1, apex, b0, color);
        }
    }

    private static void AddPrism(
        SurfaceTool surface,
        Vector3 baseCenter,
        float radius,
        float height,
        int sides,
        Color topColor,
        Color sideColor)
    {
        var topCenter = new Vector3(baseCenter.X, baseCenter.Y + height, baseCenter.Z);
        for (int i = 0; i < sides; i++)
        {
            float a0 = MathF.Tau * i / sides;
            float a1 = MathF.Tau * ((i + 1) % sides) / sides;
            var b0 = new Vector3(baseCenter.X + (radius * MathF.Cos(a0)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a0)));
            var b1 = new Vector3(baseCenter.X + (radius * MathF.Cos(a1)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a1)));
            var t0 = new Vector3(b0.X, baseCenter.Y + height, b0.Z);
            var t1 = new Vector3(b1.X, baseCenter.Y + height, b1.Z);

            AddFlatTriangle(surface, topCenter, t0, t1, topColor);
            AddFlatQuad(surface, t1, t0, b0, b1, sideColor);
        }
    }
}
