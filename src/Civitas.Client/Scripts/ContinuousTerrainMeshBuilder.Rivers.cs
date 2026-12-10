using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class ContinuousTerrainMeshBuilder
{
    public static void BuildPlanetRiverSurfaces(
        PlanetMap planetMap,
        ContinuousTerrainField? field,
        PlanetBodyKind bodyKind,
        int wrapMarginCols,
        SurfaceTool river3DSurface,
        SurfaceTool river2DSurface,
        Func<int, int, VisibilityState>? visibilityResolver = null)
    {
        ArgumentNullException.ThrowIfNull(planetMap);
        ArgumentNullException.ThrowIfNull(river3DSurface);
        ArgumentNullException.ThrowIfNull(river2DSurface);

        if (!bodyKind.SupportsRivers(planetMap.Kind) ||
            planetMap.RiverPaths.Count == 0)
        {
            return;
        }

        HexMapDimensions dims = planetMap.Dimensions;
        float hexRadius = field?.HexRadius ?? WorldMapSceneBuilder.PlanetHexRadius;
        float colSpacing = MathF.Sqrt(3.0f) * hexRadius;
        float wrapPeriodX = dims.WrapsEastWest ? dims.Width * colSpacing : 0.0f;
        float marginWorld = dims.WrapsEastWest ? Math.Min(wrapMarginCols, dims.Width) * colSpacing : 0.0f;
        float minVisibleX = -marginWorld - (2.0f * hexRadius);
        float maxVisibleX = (dims.Width * colSpacing) + marginWorld + (2.0f * hexRadius);

        var centerline = new List<Vector3>(32);
        var pointVisible = new List<bool>(32);
        var unwrapped = new List<Vector3>(32);
        var nodeVisible = new List<bool>(32);

        foreach (RiverPath river in planetMap.RiverPaths)
        {
            BuildUnwrappedRiverCenters(dims, river, hexRadius, wrapPeriodX, visibilityResolver, unwrapped, nodeVisible);
            if (unwrapped.Count < 2)
            {
                continue;
            }

            SubdivideMeanderingRiver(unwrapped, nodeVisible, centerline, pointVisible, river.LandTiles[0]);
            if (centerline.Count < 3)
            {
                continue;
            }

            Span<int> shifts = dims.WrapsEastWest ? [-1, 0, 1] : [0];
            foreach (int shift in shifts)
            {
                float shiftX = shift * wrapPeriodX;
                if (!IsShiftVisible(centerline, shiftX, minVisibleX, maxVisibleX))
                {
                    continue;
                }

                EmitRiver3DRibbon(river3DSurface, field, centerline, pointVisible, shiftX);
                EmitRiver2DRibbon(river2DSurface, centerline, pointVisible, shiftX);
            }
        }
    }

    private static void BuildUnwrappedRiverCenters(
        HexMapDimensions dims,
        RiverPath river,
        float hexRadius,
        float wrapPeriodX,
        Func<int, int, VisibilityState>? visibilityResolver,
        List<Vector3> output,
        List<bool> nodeVisible)
    {
        output.Clear();
        nodeVisible.Clear();
        int totalCount = river.LandTiles.Count + 1;
        for (int i = 0; i < totalCount; i++)
        {
            HexCoord coord = i < river.LandTiles.Count ? river.LandTiles[i] : river.MouthWaterCoord;
            Vector3 p = HexGridLayout.GetHexCenter(coord, hexRadius);
            if (dims.WrapsEastWest && output.Count > 0)
            {
                float prevX = output[^1].X;
                float dx = p.X - prevX;
                if (dx > wrapPeriodX * 0.5f)
                {
                    p.X -= wrapPeriodX;
                }
                else if (dx < -wrapPeriodX * 0.5f)
                {
                    p.X += wrapPeriodX;
                }
            }

            bool isVisible = true;
            if (visibilityResolver is not null)
            {
                (int rawCol, int row) = coord.ToOffset();
                int col = dims.WrapsEastWest ? dims.WrapOffsetColumn(rawCol) : rawCol;
                isVisible = dims.IsOffsetInBounds(col, row) &&
                    visibilityResolver(col, row) != VisibilityState.Unexplored;
            }

            output.Add(p);
            nodeVisible.Add(isVisible);
        }
    }

    private static void SubdivideMeanderingRiver(
        List<Vector3> controlPoints,
        List<bool> nodeVisible,
        List<Vector3> output,
        List<bool> pointVisible,
        HexCoord seedCoord)
    {
        output.Clear();
        pointVisible.Clear();
        const int stepsPerSegment = 6;
        uint seed = unchecked((uint)((seedCoord.Q * 73856093) ^ (seedCoord.R * 19349663) ^ 0x41F2));
        float phase = (seed & 0xFF) / 255.0f * MathF.Tau;
        int segCount = controlPoints.Count - 1;

        for (int s = 0; s < segCount; s++)
        {
            Vector3 p0 = controlPoints[Math.Max(0, s - 1)];
            Vector3 p1 = controlPoints[s];
            Vector3 p2 = controlPoints[s + 1];
            Vector3 p3 = controlPoints[Math.Min(segCount, s + 2)];
            bool segStartVis = nodeVisible[s];
            bool segEndVis = nodeVisible[s + 1];

            int startStep = s == 0 ? 0 : 1;
            for (int step = startStep; step <= stepsPerSegment; step++)
            {
                float t = step / (float)stepsPerSegment;
                Vector3 pos = CatmullRom(p0, p1, p2, p3, t);
                Vector3 tangent = CatmullRomTangent(p0, p1, p2, p3, t);
                tangent.Y = 0.0f;
                if (tangent.LengthSquared() < 1e-6f)
                {
                    tangent = p2 - p1;
                    tangent.Y = 0.0f;
                }

                tangent = tangent.Normalized();
                var perp = new Vector3(-tangent.Z, 0.0f, tangent.X);

                float globalT = (s + t) / segCount;
                float env = MathF.Sin(globalT * MathF.PI);
                float meander = MathF.Sin((globalT * segCount * 2.4f) + phase) * 0.17f * env;
                output.Add(pos + (perp * meander));
                bool isSampleVisible = segStartVis && segEndVis
                    ? true
                    : t < 0.40f
                        ? segStartVis
                        : t > 0.60f && segEndVis;
                pointVisible.Add(isSampleVisible);
            }
        }
    }

    private static bool IsShiftVisible(List<Vector3> points, float shiftX, float minX, float maxX)
    {
        for (int i = 0; i < points.Count; i++)
        {
            float x = points[i].X + shiftX;
            if (x >= minX && x <= maxX)
            {
                return true;
            }
        }

        return false;
    }

    private static void EmitRiver3DRibbon(
        SurfaceTool surface,
        ContinuousTerrainField? field,
        List<Vector3> centerline,
        List<bool> pointVisible,
        float shiftX)
    {
        int count = centerline.Count;
        Span<Vector3> leftVerts = count <= 256 ? stackalloc Vector3[count] : new Vector3[count];
        Span<Vector3> rightVerts = count <= 256 ? stackalloc Vector3[count] : new Vector3[count];
        Span<float> vCoords = count <= 256 ? stackalloc float[count] : new float[count];
        Span<float> depthTints = count <= 256 ? stackalloc float[count] : new float[count];

        float accumLen = 0.0f;
        for (int i = 0; i < count; i++)
        {
            Vector3 curr = centerline[i] + new Vector3(shiftX, 0.0f, 0.0f);
            if (i > 0)
            {
                Vector3 prev = centerline[i - 1] + new Vector3(shiftX, 0.0f, 0.0f);
                accumLen += curr.DistanceTo(prev);
            }

            Vector3 dir = i == 0
                ? centerline[1] - centerline[0]
                : i == count - 1
                    ? centerline[count - 1] - centerline[count - 2]
                    : centerline[i + 1] - centerline[i - 1];
            dir.Y = 0.0f;
            dir = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector3.Right;
            var right = new Vector3(-dir.Z, 0.0f, dir.X);

            float t = i / (float)(count - 1);
            float halfW = Mathf.Lerp(0.055f, 0.165f, MathF.Pow(t, 0.85f));
            float mouthFade = t > 0.88f ? 1.0f - ((t - 0.88f) / 0.12f * 0.45f) : 1.0f;

            Vector3 pL = curr - (right * halfW);
            Vector3 pR = curr + (right * halfW);

            float lift = Mathf.Lerp(0.016f, 0.008f, t);
            float yC = (field is not null ? field.SampleSurfaceHeight(curr.X, curr.Z) : 0.25f) + lift;
            float yL = (field is not null ? field.SampleSurfaceHeight(pL.X, pL.Z) : 0.25f) + lift;
            float yR = (field is not null ? field.SampleSurfaceHeight(pR.X, pR.Z) : 0.25f) + lift;

            if (field is not null && t > 0.84f)
            {
                float mouthBlend = (t - 0.84f) / 0.16f;
                float waterY = ContinuousTerrainField.WaterLevel + 0.006f;
                yC = Mathf.Lerp(yC, waterY, mouthBlend * 0.72f);
                yL = Mathf.Lerp(yL, waterY, mouthBlend * 0.72f);
                yR = Mathf.Lerp(yR, waterY, mouthBlend * 0.72f);
            }

            // Conform each bank edge to local terrain height with gentle cross-slope clamping so banks never float.
            float clampedL = Math.Clamp(yL, yC - 0.018f, yC + 0.028f);
            float clampedR = Math.Clamp(yR, yC - 0.018f, yC + 0.028f);

            leftVerts[i] = new Vector3(pL.X, clampedL, pL.Z);
            rightVerts[i] = new Vector3(pR.X, clampedR, pR.Z);
            vCoords[i] = accumLen * 0.65f;
            depthTints[i] = t * mouthFade;
        }

        for (int i = 0; i < count - 1; i++)
        {
            if (!pointVisible[i] || !pointVisible[i + 1])
            {
                continue;
            }

            float visAlpha0 = i == 0 ? 0.45f : 0.96f;
            float visAlpha1 = i + 1 == count - 1 ? 0.30f : 0.96f;
            Color c0 = new(depthTints[i], 0.85f, 1.0f, visAlpha0);
            Color c1 = new(depthTints[i + 1], 0.85f, 1.0f, visAlpha1);

            AddRiverVertex(surface, leftVerts[i], new Vector2(0.0f, vCoords[i]), c0);
            AddRiverVertex(surface, rightVerts[i + 1], new Vector2(1.0f, vCoords[i + 1]), c1);
            AddRiverVertex(surface, rightVerts[i], new Vector2(1.0f, vCoords[i]), c0);

            AddRiverVertex(surface, leftVerts[i], new Vector2(0.0f, vCoords[i]), c0);
            AddRiverVertex(surface, leftVerts[i + 1], new Vector2(0.0f, vCoords[i + 1]), c1);
            AddRiverVertex(surface, rightVerts[i + 1], new Vector2(1.0f, vCoords[i + 1]), c1);
        }
    }

    private static void AddRiverVertex(SurfaceTool surface, Vector3 pos, Vector2 uv, Color color)
    {
        surface.SetNormal(Vector3.Up);
        surface.SetUV(uv);
        surface.SetColor(color);
        surface.AddVertex(pos);
    }

    private static void EmitRiver2DRibbon(
        SurfaceTool surface,
        List<Vector3> centerline,
        List<bool> pointVisible,
        float shiftX)
    {
        Color riverBank = Color.FromHtml("#2E7BA6");
        Color riverCore = Color.FromHtml("#4EC3D9");
        const float y = 0.052f;
        int count = centerline.Count;
        Span<Vector3> left2D = count <= 256 ? stackalloc Vector3[count] : new Vector3[count];
        Span<Vector3> right2D = count <= 256 ? stackalloc Vector3[count] : new Vector3[count];
        Span<Color> col2D = count <= 256 ? stackalloc Color[count] : new Color[count];

        for (int i = 0; i < count; i++)
        {
            Vector3 curr = centerline[i] + new Vector3(shiftX, 0.0f, 0.0f);
            Vector3 dir = i == 0
                ? centerline[1] - centerline[0]
                : i == count - 1
                    ? centerline[count - 1] - centerline[count - 2]
                    : centerline[i + 1] - centerline[i - 1];
            dir.Y = 0.0f;
            dir = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector3.Right;
            var right = new Vector3(-dir.Z, 0.0f, dir.X);

            float t = i / (float)(count - 1);
            float hw = Mathf.Lerp(0.045f, 0.115f, t);
            left2D[i] = new Vector3(curr.X - (right.X * hw), y, curr.Z - (right.Z * hw));
            right2D[i] = new Vector3(curr.X + (right.X * hw), y, curr.Z + (right.Z * hw));
            Color baseC = riverCore.Lerp(riverBank, t * 0.45f);
            col2D[i] = pointVisible[i] ? baseC : baseC with { A = 0.0f };
        }

        for (int i = 0; i < count - 1; i++)
        {
            if (!pointVisible[i] || !pointVisible[i + 1])
            {
                continue;
            }

            AddRiverVertex(surface, left2D[i], Vector2.Zero, col2D[i]);
            AddRiverVertex(surface, right2D[i + 1], Vector2.Zero, col2D[i + 1]);
            AddRiverVertex(surface, right2D[i], Vector2.Zero, col2D[i]);

            AddRiverVertex(surface, left2D[i], Vector2.Zero, col2D[i]);
            AddRiverVertex(surface, left2D[i + 1], Vector2.Zero, col2D[i + 1]);
            AddRiverVertex(surface, right2D[i + 1], Vector2.Zero, col2D[i + 1]);
        }
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * (
            (2.0f * p1) +
            ((-p0 + p2) * t) +
            (((2.0f * p0) - (5.0f * p1) + (4.0f * p2) - p3) * t2) +
            ((-p0 + (3.0f * p1) - (3.0f * p2) + p3) * t3));
    }

    private static Vector3 CatmullRomTangent(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        return 0.5f * (
            (-p0 + p2) +
            (2.0f * ((2.0f * p0) - (5.0f * p1) + (4.0f * p2) - p3) * t) +
            (3.0f * (-p0 + (3.0f * p1) - (3.0f * p2) + p3) * t2));
    }
}
