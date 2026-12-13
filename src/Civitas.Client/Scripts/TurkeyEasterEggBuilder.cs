using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds Civitas #66 visual Easter eggs exclusively in the client presentation layer:
/// (1) an Earth territory highlight in Turkish Flag crimson red with a crisp white Crescent &amp; 5-pointed Star
/// over modern Turkey (Anatolia + Eastern Thrace) plus 4 stylized Made-in-Turkey 3D vehicle miniatures, and
/// (2) a 3D metallic flagpole with an animated waving Turkish National Flag adjacent to the starting Settler on Mars.
/// </summary>
internal static partial class TurkeyEasterEggBuilder
{
    private const int EarthTemplateReferenceCols = 160;
    private const int EarthTemplateReferenceRows = 128;

    private static readonly Color TurkishFlagCrimson = Color.FromHtml("#E30A17");
    private static readonly Color TurkishFlagBorderCrimson = Color.FromHtml("#A80610");

    public static bool IsEarthWithTemplate(PlanetBodyKind bodyKind, PlanetDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        return bodyKind == PlanetBodyKind.Terrestrial && descriptor.UseEarthTemplate;
    }

    public static bool IsMarsWorld(PlanetBodyKind bodyKind, PlanetDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        return bodyKind == PlanetBodyKind.DesertWorld &&
               (descriptor.Kind == PlanetKind.Mars ||
                string.Equals(descriptor.Name, "Mars", StringComparison.OrdinalIgnoreCase));
    }

    public static HexCoord? AttachPlanet3DEasterEggs(
        Node3D terrain3DRoot,
        Node3D propModelsRoot,
        PlanetTurnSession session,
        PlanetMap planetMap,
        PlanetDescriptor descriptor,
        PlanetBodyKind bodyKind,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver,
        int wrapMarginCols,
        float hexRadius)
    {
        ArgumentNullException.ThrowIfNull(terrain3DRoot);
        ArgumentNullException.ThrowIfNull(propModelsRoot);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(planetMap);
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(fallbackHeightResolver);

        if (IsEarthWithTemplate(bodyKind, descriptor))
        {
            AttachEarthTurkey3DOverlay(
                terrain3DRoot,
                session,
                terrainField,
                fallbackHeightResolver,
                wrapMarginCols,
                hexRadius);
            AttachTurkishVehicleMiniatures3D(
                propModelsRoot,
                session,
                planetMap,
                terrainField,
                fallbackHeightResolver,
                wrapMarginCols,
                hexRadius);
            return null;
        }

        if (IsMarsWorld(bodyKind, descriptor))
        {
            return AttachMarsTurkeyFlagpole3D(
                propModelsRoot,
                session,
                planetMap,
                terrainField,
                fallbackHeightResolver,
                wrapMarginCols,
                hexRadius);
        }

        return null;
    }

    public static void AttachPlanet2DEasterEggs(
        Node3D decals2DRoot,
        PlanetTurnSession session,
        PlanetMap planetMap,
        PlanetDescriptor descriptor,
        PlanetBodyKind bodyKind,
        int wrapMarginCols,
        float hexRadius,
        HexCoord? marsFlagCoordOverride = null)
    {
        ArgumentNullException.ThrowIfNull(decals2DRoot);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(planetMap);
        ArgumentNullException.ThrowIfNull(descriptor);

        if (IsEarthWithTemplate(bodyKind, descriptor))
        {
            AttachEarthTurkey2DOverlay(decals2DRoot, session, wrapMarginCols, hexRadius);
        }
        else if (IsMarsWorld(bodyKind, descriptor))
        {
            AttachMarsTurkeyFlag2D(decals2DRoot, session, planetMap, wrapMarginCols, hexRadius, marsFlagCoordOverride);
        }
    }

    private static float SampleTurkishCrescentAndStar(float dx, float dy, float scaleG)
    {
        float relX = dx + (0.14f * scaleG);
        float relY = dy;
        float step = scaleG / 140.0f;

        int hits = 0;
        const int subSamples = 3;
        for (int sy = 0; sy < subSamples; sy++)
        {
            float oy = ((sy + 0.5f) / subSamples - 0.5f) * step;
            for (int sx = 0; sx < subSamples; sx++)
            {
                float ox = ((sx + 0.5f) / subSamples - 0.5f) * step;
                if (IsInsideTurkishCrescentOrStar(relX + ox, relY + oy, scaleG))
                {
                    hits++;
                }
            }
        }

        return hits / (float)(subSamples * subSamples);
    }

    private static bool IsInsideTurkishCrescentOrStar(float x, float y, float scaleG)
    {
        // Outer crescent circle centered at (0, 0), radius 0.25 * G.
        float rOut = 0.25f * scaleG;
        bool inOuter = ((x * x) + (y * y)) <= (rOut * rOut);

        // Inner crescent cutout circle centered at (+0.0625 * G, 0), radius 0.20 * G.
        float innerDx = x - (0.0625f * scaleG);
        float rIn = 0.20f * scaleG;
        bool inInner = ((innerDx * innerDx) + (y * y)) <= (rIn * rIn);

        if (inOuter && !inInner)
        {
            return true;
        }

        // 5-pointed star centered at (+0.3208 * G, 0), outer radius 0.125 * G, vertex 0 pointing left (angle = PI).
        float starCx = 0.3208333f * scaleG;
        float rStar = 0.125f * scaleG;
        return IsInsideFivePointedStar(x - starCx, y, rStar);
    }

    private static bool IsInsideFivePointedStar(float x, float y, float outerRadius)
    {
        if (((x * x) + (y * y)) > (outerRadius * outerRadius))
        {
            return false;
        }

        // Regular pentagram inner vertex radius = outerRadius * sin(18 deg) / sin(54 deg).
        float innerRadius = outerRadius * 0.3819660f;
        Span<Vector2> vertices = stackalloc Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float angle = MathF.PI + (i * (MathF.Tau / 10.0f));
            float r = (i & 1) == 0 ? outerRadius : innerRadius;
            vertices[i] = new Vector2(MathF.Cos(angle) * r, MathF.Sin(angle) * r);
        }

        bool inside = false;
        for (int i = 0, j = 9; i < 10; j = i++)
        {
            Vector2 vi = vertices[i];
            Vector2 vj = vertices[j];
            if (((vi.Y > y) != (vj.Y > y)) &&
                (x < (((vj.X - vi.X) * (y - vi.Y)) / (vj.Y - vi.Y)) + vi.X))
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static float ComputePolygonSignedDistance(Vector2 p, Vector2[] polygon)
    {
        float minDistSq = float.MaxValue;
        bool inside = false;
        int n = polygon.Length;

        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            Vector2 a = polygon[j];
            Vector2 b = polygon[i];
            Vector2 ab = b - a;
            Vector2 ap = p - a;
            float lenSq = ab.LengthSquared();
            float t = lenSq > 1e-6f ? Math.Clamp(ap.Dot(ab) / lenSq, 0.0f, 1.0f) : 0.0f;
            Vector2 closest = a + (ab * t);
            minDistSq = MathF.Min(minDistSq, (p - closest).LengthSquared());

            if (((b.Y > p.Y) != (a.Y > p.Y)) &&
                (p.X < (((a.X - b.X) * (p.Y - b.Y)) / (a.Y - b.Y)) + b.X))
            {
                inside = !inside;
            }
        }

        float dist = MathF.Sqrt(minDistSq);
        return inside ? -dist : dist;
    }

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

    private static void AddTexturedQuad(
        SurfaceTool surface,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        Vector3 v3,
        Vector2 uv0,
        Vector2 uv1,
        Vector2 uv2,
        Vector2 uv3,
        Vector3 normal)
    {
        surface.SetNormal(normal);
        surface.SetUV(uv0);
        surface.AddVertex(v0);
        surface.SetNormal(normal);
        surface.SetUV(uv1);
        surface.AddVertex(v1);
        surface.SetNormal(normal);
        surface.SetUV(uv2);
        surface.AddVertex(v2);

        surface.SetNormal(normal);
        surface.SetUV(uv0);
        surface.AddVertex(v0);
        surface.SetNormal(normal);
        surface.SetUV(uv2);
        surface.AddVertex(v2);
        surface.SetNormal(normal);
        surface.SetUV(uv3);
        surface.AddVertex(v3);
    }

    private static IEnumerable<int> EnumerateWrapShifts(HexMapDimensions dims, float minCol, float maxCol, int wrapMarginCols)
    {
        yield return 0;
        if (!dims.WrapsEastWest)
        {
            yield break;
        }

        if (minCol < wrapMarginCols)
        {
            yield return 1;
        }

        if (maxCol >= dims.Width - wrapMarginCols)
        {
            yield return -1;
        }
    }

    private static IEnumerable<HexCoord> EnumerateWrappedCoords(HexCoord canonicalCoord, HexMapDimensions dims, int wrapMarginCols)
    {
        yield return canonicalCoord;
        if (!dims.WrapsEastWest)
        {
            yield break;
        }

        (int col, int row) = canonicalCoord.ToOffset();
        if (col < wrapMarginCols)
        {
            yield return HexCoord.FromOffset(col + dims.Width, row);
        }

        if (col >= dims.Width - wrapMarginCols)
        {
            yield return HexCoord.FromOffset(col - dims.Width, row);
        }
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0.0f, 1.0f);
        return t * t * (3.0f - (2.0f * t));
    }

    private static byte ToByte(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255.0f), 0, 255);
}
