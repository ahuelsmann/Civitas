using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Procedural flat-shaded low-poly mesh builder for flush beveled Pointy-Top hex tiles, terrain props,
/// cyan civilization borders, Jump Gate portals, stylized fog clouds, Settler wagons, Pioneer Camps,
/// Cities, and celestial bodies.
/// Uses Godot clockwise front-face winding with outward normals computed via (v2 - v0).Cross(v1 - v0).
/// </summary>
internal static partial class HexMeshBuilder
{
    private static readonly Color CyanFaction = Color.FromHtml("#3D8E9B");
    private static readonly Color CyanDarkRim = Color.FromHtml("#265963");
    private static readonly Color WoodWarm = Color.FromHtml("#7A5638");
    private static readonly Color WoodDark = Color.FromHtml("#543A25");
    private static readonly Color CreamLight = Color.FromHtml("#C4BDA9");
    private static readonly Color CreamShade = Color.FromHtml("#A8A08B");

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

    public static void AddSmoothTriangle(
        SurfaceTool surface,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        Vector3 n0,
        Vector3 n1,
        Vector3 n2,
        Color c0,
        Color c1,
        Color c2)
    {
        ArgumentNullException.ThrowIfNull(surface);

        surface.SetNormal(n0);
        surface.SetColor(c0);
        surface.AddVertex(v0);

        surface.SetNormal(n1);
        surface.SetColor(c1);
        surface.AddVertex(v1);

        surface.SetNormal(n2);
        surface.SetColor(c2);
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
        const int sides = 6;
        float screeRatio = Math.Clamp(snowLineRatio - 0.14f, 0.25f, 0.80f);
        float screeY = baseCenter.Y + (height * screeRatio);
        float midY = baseCenter.Y + (height * snowLineRatio);
        float screeRadius = radius * (1.0f - (screeRatio * 0.88f));
        float snowRadius = radius * (1.0f - snowLineRatio);
        Color screeColor = rockColor.Lerp(snowColor, 0.36f);
        var apex = new Vector3(baseCenter.X, baseCenter.Y + height, baseCenter.Z);

        for (int i = 0; i < sides; i++)
        {
            float a0 = MathF.Tau * i / sides;
            float a1 = MathF.Tau * ((i + 1) % sides) / sides;
            float jitter0 = ((i & 1) == 0 ? 1.04f : 0.96f);
            float jitter1 = (((i + 1) & 1) == 0 ? 1.04f : 0.96f);

            var b0 = new Vector3(baseCenter.X + (radius * jitter0 * MathF.Cos(a0)), baseCenter.Y, baseCenter.Z + (radius * jitter0 * MathF.Sin(a0)));
            var b1 = new Vector3(baseCenter.X + (radius * jitter1 * MathF.Cos(a1)), baseCenter.Y, baseCenter.Z + (radius * jitter1 * MathF.Sin(a1)));
            var s0 = new Vector3(baseCenter.X + (screeRadius * MathF.Cos(a0)), screeY, baseCenter.Z + (screeRadius * MathF.Sin(a0)));
            var s1 = new Vector3(baseCenter.X + (screeRadius * MathF.Cos(a1)), screeY, baseCenter.Z + (screeRadius * MathF.Sin(a1)));
            var m0 = new Vector3(baseCenter.X + (snowRadius * MathF.Cos(a0)), midY, baseCenter.Z + (snowRadius * MathF.Sin(a0)));
            var m1 = new Vector3(baseCenter.X + (snowRadius * MathF.Cos(a1)), midY, baseCenter.Z + (snowRadius * MathF.Sin(a1)));

            AddFlatQuad(surface, s1, s0, b0, b1, rockColor);
            AddFlatQuad(surface, m1, m0, s0, s1, screeColor);
            AddFlatTriangle(surface, m1, apex, m0, snowColor);
        }
    }

    public static void AddTaperedFrustum(
        SurfaceTool surface,
        Vector3 baseCenter,
        float bottomRadius,
        float topRadius,
        float height,
        int sides,
        Color topColor,
        Color sideColor,
        float yawOffset = 0.0f)
    {
        ArgumentNullException.ThrowIfNull(surface);

        var topCenter = new Vector3(baseCenter.X, baseCenter.Y + height, baseCenter.Z);
        for (int i = 0; i < sides; i++)
        {
            float a0 = yawOffset + (MathF.Tau * i / sides);
            float a1 = yawOffset + (MathF.Tau * ((i + 1) % sides) / sides);
            var b0 = new Vector3(baseCenter.X + (bottomRadius * MathF.Cos(a0)), baseCenter.Y, baseCenter.Z + (bottomRadius * MathF.Sin(a0)));
            var b1 = new Vector3(baseCenter.X + (bottomRadius * MathF.Cos(a1)), baseCenter.Y, baseCenter.Z + (bottomRadius * MathF.Sin(a1)));
            var t0 = new Vector3(baseCenter.X + (topRadius * MathF.Cos(a0)), baseCenter.Y + height, baseCenter.Z + (topRadius * MathF.Sin(a0)));
            var t1 = new Vector3(baseCenter.X + (topRadius * MathF.Cos(a1)), baseCenter.Y + height, baseCenter.Z + (topRadius * MathF.Sin(a1)));

            AddFlatTriangle(surface, topCenter, t0, t1, topColor);
            AddFlatQuad(surface, t1, t0, b0, b1, sideColor);
        }
    }

    public static void AddCone(SurfaceTool surface, Vector3 baseCenter, float radius, float height, int sides, Color color)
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

    public static void AddPrism(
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

    public static void AddFlatDisc(SurfaceTool surface, Vector3 center, float radius, float y, int segments, Color color)
    {
        var centerVert = new Vector3(center.X, y, center.Z);
        for (int i = 0; i < segments; i++)
        {
            float a0 = MathF.Tau * i / segments;
            float a1 = MathF.Tau * ((i + 1) % segments) / segments;
            var p0 = new Vector3(center.X + (radius * MathF.Cos(a0)), y, center.Z + (radius * MathF.Sin(a0)));
            var p1 = new Vector3(center.X + (radius * MathF.Cos(a1)), y, center.Z + (radius * MathF.Sin(a1)));
            AddFlatTriangle(surface, centerVert, p0, p1, color);
        }
    }

    private static void AddGradientQuad(
        SurfaceTool surface,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        Vector3 v3,
        Color c0,
        Color c1,
        Color c2,
        Color c3)
    {
        AddGradientTriangle(surface, v0, v1, v2, c0, c1, c2);
        AddGradientTriangle(surface, v0, v2, v3, c0, c2, c3);
    }

    private static void AddGradientTriangle(
        SurfaceTool surface,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        Color c0,
        Color c1,
        Color c2)
    {
        Vector3 normal = (v2 - v0).Cross(v1 - v0);
        normal = normal.LengthSquared() > 0.000001f ? normal.Normalized() : Vector3.Up;

        surface.SetNormal(normal);
        surface.SetColor(c0);
        surface.AddVertex(v0);

        surface.SetNormal(normal);
        surface.SetColor(c1);
        surface.AddVertex(v1);

        surface.SetNormal(normal);
        surface.SetColor(c2);
        surface.AddVertex(v2);
    }

    private static Color AdjustColorLuminance(Color color, float delta) =>
        new(
            Math.Clamp(color.R + delta, 0.04f, 0.78f),
            Math.Clamp(color.G + delta, 0.04f, 0.78f),
            Math.Clamp(color.B + delta, 0.04f, 0.78f),
            color.A);

    private static uint NextHash(uint x)
    {
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        return x;
    }
}
