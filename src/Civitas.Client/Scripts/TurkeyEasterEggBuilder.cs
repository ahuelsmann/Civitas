using Godot;

namespace Civitas.Client;

/// <summary>
/// Shared 3D geometry helpers for <c>TurkeyEasterEggBuilder.Units.cs</c> showcase miniatures
/// in the DEBUG Figure Toolbox (Earth &amp; Mars flag/territory Easter eggs removed for neutrality).
/// </summary>
internal static partial class TurkeyEasterEggBuilder
{
    private static readonly Color TurkishFlagCrimson = Color.FromHtml("#E30A17");

    private static void AddOctaSphere(
        SurfaceTool surface,
        Vector3 center,
        float radius,
        int latSteps,
        int lonSteps,
        Color color)
    {
        for (int lat = 0; lat < latSteps; lat++)
        {
            float theta0 = (lat / (float)latSteps) * MathF.PI;
            float theta1 = ((lat + 1) / (float)latSteps) * MathF.PI;
            float sinT0 = MathF.Sin(theta0);
            float cosT0 = MathF.Cos(theta0);
            float sinT1 = MathF.Sin(theta1);
            float cosT1 = MathF.Cos(theta1);

            for (int lon = 0; lon < lonSteps; lon++)
            {
                float phi0 = (lon / (float)lonSteps) * MathF.Tau;
                float phi1 = (((lon + 1) % lonSteps) / (float)lonSteps) * MathF.Tau;

                Vector3 p00 = center + new Vector3(sinT0 * MathF.Cos(phi0), cosT0, sinT0 * MathF.Sin(phi0)) * radius;
                Vector3 p10 = center + new Vector3(sinT0 * MathF.Cos(phi1), cosT0, sinT0 * MathF.Sin(phi1)) * radius;
                Vector3 p01 = center + new Vector3(sinT1 * MathF.Cos(phi0), cosT1, sinT1 * MathF.Sin(phi0)) * radius;
                Vector3 p11 = center + new Vector3(sinT1 * MathF.Cos(phi1), cosT1, sinT1 * MathF.Sin(phi1)) * radius;

                if (lat == 0)
                {
                    AddRadialSphereTriangle(surface, center, p00, p01, p11, color);
                }
                else if (lat == latSteps - 1)
                {
                    AddRadialSphereTriangle(surface, center, p00, p11, p10, color);
                }
                else
                {
                    AddRadialSphereTriangle(surface, center, p00, p01, p11, color);
                    AddRadialSphereTriangle(surface, center, p00, p11, p10, color);
                }
            }
        }
    }

    private static void AddRadialSphereTriangle(
        SurfaceTool surface,
        Vector3 center,
        Vector3 p0,
        Vector3 p1,
        Vector3 p2,
        Color color)
    {
        Vector3 n0 = (p0 - center).LengthSquared() > 1e-10f ? (p0 - center).Normalized() : Vector3.Up;
        Vector3 n1 = (p1 - center).LengthSquared() > 1e-10f ? (p1 - center).Normalized() : Vector3.Up;
        Vector3 n2 = (p2 - center).LengthSquared() > 1e-10f ? (p2 - center).Normalized() : Vector3.Up;
        HexMeshBuilder.AddSmoothTriangle(surface, p0, p1, p2, n0, n1, n2, color, color, color);
    }

    private static void AddWedge(
        SurfaceTool surface,
        Vector3 backCenterBottom,
        float lengthX,
        float widthZ,
        float heightBack,
        float heightFront,
        Color topColor,
        Color sideColor)
    {
        float hz = widthZ * 0.5f;
        float x0 = backCenterBottom.X;
        float x1 = x0 + lengthX;
        float yB = backCenterBottom.Y;

        var b0 = new Vector3(x0, yB, -hz);
        var b1 = new Vector3(x0, yB, hz);
        var f0 = new Vector3(x1, yB, -hz * 0.65f);
        var f1 = new Vector3(x1, yB, hz * 0.65f);

        var tb0 = new Vector3(x0, yB + heightBack, -hz);
        var tb1 = new Vector3(x0, yB + heightBack, hz);
        var tf0 = new Vector3(x1, yB + heightFront, -hz * 0.65f);
        var tf1 = new Vector3(x1, yB + heightFront, hz * 0.65f);

        HexMeshBuilder.AddFlatQuad(surface, tb0, tf0, tf1, tb1, topColor);
        HexMeshBuilder.AddFlatQuad(surface, b0, b1, f1, f0, sideColor);
        HexMeshBuilder.AddFlatQuad(surface, tf0, f0, f1, tf1, sideColor);
        HexMeshBuilder.AddFlatQuad(surface, tb1, b1, b0, tb0, sideColor);
        HexMeshBuilder.AddFlatQuad(surface, tb1, tf1, f1, b1, sideColor);
        HexMeshBuilder.AddFlatQuad(surface, tf0, tb0, b0, f0, sideColor);
    }

    private static void AddSweptWing(
        SurfaceTool surface,
        float rootX,
        float tipX,
        float rootChord,
        float tipChord,
        float spanZ,
        float y,
        float thickness,
        Color topColor,
        Color bottomColor)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            float zRoot = s * 0.05f;
            float zTip = s * spanZ;

            var rLeadT = new Vector3(rootX + (rootChord * 0.5f), y + thickness, zRoot);
            var rTrailT = new Vector3(rootX - (rootChord * 0.5f), y + thickness, zRoot);
            var tLeadT = new Vector3(tipX + (tipChord * 0.5f), y + thickness, zTip);
            var tTrailT = new Vector3(tipX - (tipChord * 0.5f), y + thickness, zTip);

            var rLeadB = new Vector3(rLeadT.X, y, zRoot);
            var rTrailB = new Vector3(rTrailT.X, y, zRoot);
            var tLeadB = new Vector3(tLeadT.X, y, zTip);
            var tTrailB = new Vector3(tTrailT.X, y, zTip);

            if (s > 0)
            {
                HexMeshBuilder.AddFlatQuad(surface, rLeadT, tLeadT, tTrailT, rTrailT, topColor);
                HexMeshBuilder.AddFlatQuad(surface, rTrailB, tTrailB, tLeadB, rLeadB, bottomColor);
                HexMeshBuilder.AddFlatQuad(surface, rLeadT, rLeadB, tLeadB, tLeadT, bottomColor);
                HexMeshBuilder.AddFlatQuad(surface, tTrailT, tTrailB, rTrailB, rTrailT, bottomColor);
                HexMeshBuilder.AddFlatQuad(surface, tLeadT, tLeadB, tTrailB, tTrailT, bottomColor);
            }
            else
            {
                HexMeshBuilder.AddFlatQuad(surface, rTrailT, tTrailT, tLeadT, rLeadT, topColor);
                HexMeshBuilder.AddFlatQuad(surface, rLeadB, tLeadB, tTrailB, rTrailB, bottomColor);
                HexMeshBuilder.AddFlatQuad(surface, tLeadT, tLeadB, rLeadB, rLeadT, bottomColor);
                HexMeshBuilder.AddFlatQuad(surface, rTrailT, rTrailB, tTrailB, tTrailT, bottomColor);
                HexMeshBuilder.AddFlatQuad(surface, tTrailT, tTrailB, tLeadB, tLeadT, bottomColor);
            }
        }
    }

    private static void AddCantedTailFin(
        SurfaceTool surface,
        float baseX,
        float baseZ,
        float cantSign,
        Color lightColor,
        Color darkColor)
    {
        float tipZ = baseZ + (cantSign * 0.048f);
        var bFront = new Vector3(baseX + 0.055f, 0.02f, baseZ);
        var bBack = new Vector3(baseX - 0.055f, 0.02f, baseZ);
        var tFront = new Vector3(baseX - 0.015f, 0.125f, tipZ);
        var tBack = new Vector3(baseX - 0.075f, 0.125f, tipZ);

        HexMeshBuilder.AddFlatQuad(surface, bFront, tFront, tBack, bBack, lightColor);
        HexMeshBuilder.AddFlatQuad(surface, bBack, tBack, tFront, bFront, darkColor);
    }

    private static void AddInvertedVTail(
        SurfaceTool surface,
        float tailX,
        float chordX,
        float halfSpanZ,
        float apexY,
        float baseY,
        Color topColor,
        Color bottomColor)
    {
        float xF = tailX + (chordX * 0.5f);
        float xB = tailX - (chordX * 0.5f);

        var aF = new Vector3(xF, apexY, 0.0f);
        var aB = new Vector3(xB, apexY, 0.0f);
        var rF = new Vector3(xF, baseY, halfSpanZ);
        var rB = new Vector3(xB, baseY, halfSpanZ);
        var lF = new Vector3(xF, baseY, -halfSpanZ);
        var lB = new Vector3(xB, baseY, -halfSpanZ);

        HexMeshBuilder.AddFlatQuad(surface, aF, rF, rB, aB, topColor);
        HexMeshBuilder.AddFlatQuad(surface, aB, rB, rF, aF, bottomColor);
        HexMeshBuilder.AddFlatQuad(surface, lF, aF, aB, lB, topColor);
        HexMeshBuilder.AddFlatQuad(surface, lB, aB, aF, lF, bottomColor);
    }
}
