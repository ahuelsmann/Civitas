using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Procedural flat-shaded low-poly mesh builder for beveled Pointy-Top hex tiles, terrain props,
/// civilization border lines, border crossings, units, fog, and celestial bodies.
/// Uses Godot clockwise front-face winding with outward normals computed via (v2 - v0).Cross(v1 - v0).
/// </summary>
internal static class HexMeshBuilder
{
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

        const float innerScale = 0.84f;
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
        Vector3 outer0 = center + HexGridLayout.GetCornerOffset(dirIndex, radius * 0.99f);
        Vector3 outer1 = center + HexGridLayout.GetCornerOffset((dirIndex + 1) % 6, radius * 0.99f);
        Vector3 inner0 = center + HexGridLayout.GetCornerOffset(dirIndex, radius * 0.85f);
        Vector3 inner1 = center + HexGridLayout.GetCornerOffset((dirIndex + 1) % 6, radius * 0.85f);

        float y = elevation + 0.015f;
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
                (-0.46f, -0.14f, 0.40f, 0.15f),
                (0.46f, 0.16f, 0.42f, 0.16f),
            ]
            :
            [
                (-0.28f, -0.18f, 0.44f, 0.17f),
                (0.24f, -0.22f, 0.38f, 0.15f),
                (0.02f, 0.24f, 0.48f, 0.19f),
                (-0.22f, 0.22f, 0.34f, 0.14f),
            ];

        var trunkColor = new Color(0.42f, 0.28f, 0.17f);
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
                ? new Color(0.14f, 0.39f, 0.22f)
                : new Color(0.17f, 0.44f, 0.25f);
            Color upperGreen = new(0.20f, 0.50f, 0.28f);

            AddCone(surface, treeBase + new Vector3(0.0f, 0.08f, 0.0f), r, h * 0.62f, sides: 6, lowerGreen);
            AddCone(surface, treeBase + new Vector3(0.0f, 0.08f + (h * 0.36f), 0.0f), r * 0.72f, h * 0.56f, sides: 6, upperGreen);
        }
    }

    public static void AddMountainPeaks(
        SurfaceTool surface,
        Vector3 tileTopCenter,
        int seed)
    {
        ArgumentNullException.ThrowIfNull(surface);

        var rockDark = new Color(0.37f, 0.40f, 0.44f);
        var rockLight = new Color(0.49f, 0.52f, 0.56f);
        var snowColor = new Color(0.93f, 0.96f, 0.99f);

        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;
        AddSnowCappedPeak(surface, tileTopCenter + new Vector3(-0.08f * flip, 0.0f, -0.04f), 0.52f, 0.72f, 0.66f, rockDark, snowColor);
        AddSnowCappedPeak(surface, tileTopCenter + new Vector3(0.28f * flip, 0.0f, 0.20f), 0.34f, 0.46f, 0.72f, rockLight, snowColor);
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

    public static void AddSettlerWagon(SurfaceTool surface, Vector3 tileTopCenter)
    {
        ArgumentNullException.ThrowIfNull(surface);

        var cyanFaction = new Color(0.18f, 0.84f, 0.96f);
        var darkRim = new Color(0.08f, 0.34f, 0.44f);
        var woodWarm = new Color(0.54f, 0.34f, 0.19f);
        var woodDark = new Color(0.36f, 0.22f, 0.12f);
        var creamCanopy = new Color(0.96f, 0.93f, 0.83f);
        var creamShade = new Color(0.86f, 0.82f, 0.71f);
        var metalWheel = new Color(0.28f, 0.22f, 0.18f);

        // Cyan faction base ring clearly readable in 2D and 3D across 360 rotation
        AddFlatRing(surface, tileTopCenter, 0.32f, 0.44f, tileTopCenter.Y + 0.025f, 18, cyanFaction);
        AddFlatRing(surface, tileTopCenter, 0.29f, 0.32f, tileTopCenter.Y + 0.025f, 18, darkRim);

        // Four chunky low-poly wheels
        ReadOnlySpan<(float Dx, float Dz)> wheelOffsets =
        [
            (-0.15f, -0.14f),
            (0.15f, -0.14f),
            (-0.15f, 0.14f),
            (0.15f, 0.14f),
        ];
        foreach ((float wx, float wz) in wheelOffsets)
        {
            AddBox(
                surface,
                tileTopCenter + new Vector3(wx, 0.08f, wz),
                new Vector3(0.11f, 0.12f, 0.05f),
                woodDark,
                metalWheel);
        }

        // Wooden wagon bed + hitch tongue pointing East (+X)
        AddBox(surface, tileTopCenter + new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.46f, 0.07f, 0.26f), woodWarm, woodDark);
        AddBox(surface, tileTopCenter + new Vector3(0.30f, 0.12f, 0.0f), new Vector3(0.18f, 0.03f, 0.04f), woodWarm, woodDark);

        // Arched low-poly pioneer canvas canopy
        float baseY = tileTopCenter.Y + 0.175f;
        float midY = tileTopCenter.Y + 0.33f;
        float ridgeY = tileTopCenter.Y + 0.40f;
        float x0 = tileTopCenter.X - 0.21f;
        float x1 = tileTopCenter.X + 0.21f;
        const float zW = 0.125f;
        const float zMid = 0.105f;

        var flB = new Vector3(x1, baseY, tileTopCenter.Z - zW);
        var frB = new Vector3(x1, baseY, tileTopCenter.Z + zW);
        var blB = new Vector3(x0, baseY, tileTopCenter.Z - zW);
        var brB = new Vector3(x0, baseY, tileTopCenter.Z + zW);

        var flM = new Vector3(x1, midY, tileTopCenter.Z - zMid);
        var frM = new Vector3(x1, midY, tileTopCenter.Z + zMid);
        var blM = new Vector3(x0, midY, tileTopCenter.Z - zMid);
        var brM = new Vector3(x0, midY, tileTopCenter.Z + zMid);

        var fRidge = new Vector3(x1, ridgeY, tileTopCenter.Z);
        var bRidge = new Vector3(x0, ridgeY, tileTopCenter.Z);

        // Canopy sides & roof slopes (clockwise from outside)
        AddFlatQuad(surface, flM, blM, blB, flB, creamShade);
        AddFlatQuad(surface, brM, frM, frB, brB, creamShade);
        AddFlatQuad(surface, fRidge, bRidge, blM, flM, creamCanopy);
        AddFlatQuad(surface, bRidge, fRidge, frM, brM, creamCanopy);

        // Front (+X) & Back (-X) canvas caps
        AddFlatQuad(surface, frM, flM, flB, frB, woodDark);
        AddFlatTriangle(surface, frM, fRidge, flM, woodDark);
        AddFlatQuad(surface, blM, brM, brB, blB, creamShade);
        AddFlatTriangle(surface, blM, bRidge, brM, creamCanopy);

        // Survey flag mast + double-sided cyan pennant on rear-left corner
        Vector3 flagBase = tileTopCenter + new Vector3(-0.20f, 0.17f, -0.14f);
        AddBox(surface, flagBase + new Vector3(0.0f, 0.21f, 0.0f), new Vector3(0.025f, 0.42f, 0.025f), woodWarm, woodDark);
        Vector3 p0 = flagBase + new Vector3(0.0f, 0.41f, 0.0f);
        Vector3 p1 = flagBase + new Vector3(0.0f, 0.29f, 0.0f);
        Vector3 p2 = flagBase + new Vector3(-0.18f, 0.35f, 0.0f);
        AddFlatTriangle(surface, p0, p1, p2, cyanFaction);
        AddFlatTriangle(surface, p0, p2, p1, cyanFaction);
    }

    public static StandardMaterial3D CreateVertexColorMaterial(bool unshaded = false, float roughness = 0.85f)
    {
        return new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Roughness = roughness,
            ShadingMode = unshaded
                ? BaseMaterial3D.ShadingModeEnum.Unshaded
                : BaseMaterial3D.ShadingModeEnum.PerPixel,
        };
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
