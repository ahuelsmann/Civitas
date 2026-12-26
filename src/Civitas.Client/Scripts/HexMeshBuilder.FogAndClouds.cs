using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class HexMeshBuilder
{
    internal const float UnexploredFogDeckY = 3.10f;
    internal const float Symbolic2DFogDeckY = 0.85f;

    internal static float ComputeUnexploredFogSurfaceY(float baseTerrainHeight) =>
        MathF.Max(UnexploredFogDeckY, baseTerrainHeight + 1.65f);

    /// <summary>
    /// Builds a continuous, seam-free vertex-masked mist mesh covering Unexplored and Explored tiles
    /// across wrap margins and polar aprons for the world-space FBM mist shader.
    /// Vertex <c>COLOR.r</c> encodes Unexplored coverage and <c>COLOR.g</c> encodes Explored haze coverage.
    /// </summary>
    public static void AddPlanetFbmMistSurface(
        SurfaceTool surface,
        HexMapDimensions dimensions,
        float radius,
        int wrapMarginCols,
        int polarApronRows,
        bool isFlat2D,
        Func<int, int, VisibilityState> getVisibility,
        Func<int, int, float> getTerrainHeight,
        Func<float, float, float>? sampleWorldHeight = null)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(getVisibility);
        ArgumentNullException.ThrowIfNull(getTerrainHeight);

        VisibilityState SampleVisibility(HexCoord coord)
        {
            (int rawCol, int rawRow) = coord.ToOffset();
            if (rawRow < 0 || rawRow >= dimensions.Height)
            {
                return VisibilityState.Unexplored;
            }

            int canonCol = dimensions.WrapsEastWest
                ? dimensions.WrapOffsetColumn(rawCol)
                : rawCol;
            if (!dimensions.IsOffsetInBounds(canonCol, rawRow))
            {
                return VisibilityState.Unexplored;
            }

            return getVisibility(canonCol, rawRow);
        }

        float SampleSurfaceHeight(HexCoord coord, VisibilityState vis)
        {
            if (isFlat2D)
            {
                return Symbolic2DFogDeckY;
            }

            (int rawCol, int rawRow) = coord.ToOffset();
            if (rawRow < 0 || rawRow >= dimensions.Height)
            {
                return UnexploredFogDeckY;
            }

            int canonCol = dimensions.WrapsEastWest
                ? dimensions.WrapOffsetColumn(rawCol)
                : rawCol;
            float baseH = dimensions.IsOffsetInBounds(canonCol, rawRow)
                ? getTerrainHeight(canonCol, rawRow)
                : 0.25f;

            return vis == VisibilityState.Unexplored
                ? ComputeUnexploredFogSurfaceY(baseH)
                : MathF.Max(baseH + 0.55f, 1.15f);
        }

        Span<Color> cornerColors = stackalloc Color[6];
        Span<Vector3> cornerPositions = stackalloc Vector3[6];
        Span<VisibilityState> neighborVis = stackalloc VisibilityState[6];
        Span<HexCoord> neighborCoords = stackalloc HexCoord[6];
        int effectiveMargin = dimensions.WrapsEastWest ? Math.Min(wrapMarginCols, dimensions.Width) : 0;

        for (int row = -polarApronRows; row < dimensions.Height + polarApronRows; row++)
        {
            for (int col = -effectiveMargin; col < dimensions.Width + effectiveMargin; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                VisibilityState selfVis = SampleVisibility(coord);

                bool touchesNonVisible = selfVis != VisibilityState.Visible;
                bool touchesUnexplored = selfVis == VisibilityState.Unexplored;
                for (int d = 0; d < 6; d++)
                {
                    HexCoord nCoord = coord.Neighbor((HexDirection)d);
                    neighborCoords[d] = nCoord;
                    VisibilityState nVis = SampleVisibility(nCoord);
                    neighborVis[d] = nVis;
                    if (nVis != VisibilityState.Visible)
                    {
                        touchesNonVisible = true;
                    }

                    if (nVis == VisibilityState.Unexplored)
                    {
                        touchesUnexplored = true;
                    }
                }

                if (!touchesNonVisible)
                {
                    continue;
                }

                // Keep unexplored frontier tiles on the same smooth horizontal cloud-deck plane so the
                // camera never sees a steep 3D geometric triangle cliff along the fog-of-war edge.
                float selfH = touchesUnexplored && !isFlat2D
                    ? ComputeUnexploredFogSurfaceY(SampleSurfaceHeight(coord, VisibilityState.Visible) - 0.55f)
                    : SampleSurfaceHeight(coord, selfVis);
                float centerUnexp = selfVis == VisibilityState.Unexplored ? 1.0f : 0.0f;
                float centerExp = selfVis == VisibilityState.Explored ? 1.0f : 0.0f;

                for (int k = 0; k < 6; k++)
                {
                    int prevIdx = (k + 5) % 6;
                    VisibilityState prevVis = neighborVis[prevIdx];
                    VisibilityState nextVis = neighborVis[k];

                    int unexpCount =
                        (selfVis == VisibilityState.Unexplored ? 1 : 0) +
                        (prevVis == VisibilityState.Unexplored ? 1 : 0) +
                        (nextVis == VisibilityState.Unexplored ? 1 : 0);
                    int expCount =
                        (selfVis == VisibilityState.Explored ? 1 : 0) +
                        (prevVis == VisibilityState.Explored ? 1 : 0) +
                        (nextVis == VisibilityState.Explored ? 1 : 0);

                    cornerColors[k] = new Color(unexpCount / 3.0f, expCount / 3.0f, 0.0f, 1.0f);

                    float hPrev = SampleSurfaceHeight(neighborCoords[prevIdx], prevVis);
                    float hNext = SampleSurfaceHeight(neighborCoords[k], nextVis);
                    Vector3 cornerOffset = HexGridLayout.GetCornerOffset(k, radius);
                    Vector3 center = HexGridLayout.GetHexCenter(coord, radius);
                    float cornerX = center.X + cornerOffset.X;
                    float cornerZ = center.Z + cornerOffset.Z;
                    float avgCornerH = !isFlat2D && sampleWorldHeight is not null
                        ? sampleWorldHeight(cornerX, cornerZ) + 0.24f
                        : (selfH + hPrev + hNext) / 3.0f;
                    float maxUnexpH = MathF.Max(selfH, MathF.Max(hPrev, hNext));
                    float cornerY = (unexpCount > 0 || touchesUnexplored) && !isFlat2D
                        ? MathF.Max(avgCornerH, maxUnexpH)
                        : avgCornerH;
                    cornerPositions[k] = new Vector3(cornerX, cornerY, cornerZ);
                }

                Vector3 centerPos = HexGridLayout.GetHexCenter(coord, radius, selfH);
                var centerColor = new Color(centerUnexp, centerExp, 0.0f, 1.0f);

                for (int i = 0; i < 6; i++)
                {
                    int nextIdx = (i + 1) % 6;
                    Color c0 = cornerColors[i];
                    Color c1 = cornerColors[nextIdx];
                    if (centerColor.R <= 0.001f && centerColor.G <= 0.001f &&
                        c0.R <= 0.001f && c0.G <= 0.001f &&
                        c1.R <= 0.001f && c1.G <= 0.001f)
                    {
                        continue;
                    }

                    surface.SetNormal(Vector3.Up);
                    surface.SetColor(centerColor);
                    surface.AddVertex(centerPos);

                    surface.SetNormal(Vector3.Up);
                    surface.SetColor(c0);
                    surface.AddVertex(cornerPositions[i]);

                    surface.SetNormal(Vector3.Up);
                    surface.SetColor(c1);
                    surface.AddVertex(cornerPositions[nextIdx]);
                }
            }
        }
    }

    public static void AddExploredMistTile(
        SurfaceTool mistSurface,
        Vector3 center,
        float radius,
        float height)
    {
        ArgumentNullException.ThrowIfNull(mistSurface);

        float overlapRadius = radius * 1.006f;
        float y = height + 0.025f;
        var mistColor = new Color(0.10f, 0.16f, 0.26f, 0.14f);
        var centerVert = new Vector3(center.X, y, center.Z);

        for (int i = 0; i < 6; i++)
        {
            Vector3 o0 = center + HexGridLayout.GetCornerOffset(i, overlapRadius);
            Vector3 o1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, overlapRadius);
            AddFlatTriangle(
                mistSurface,
                centerVert,
                new Vector3(o0.X, y, o0.Z),
                new Vector3(o1.X, y, o1.Z),
                mistColor);
        }
    }

    public static void AddFacetedCloudSphere(
        SurfaceTool surface,
        Vector3 center,
        Vector3 radii,
        int subdivisions,
        Color upperColor,
        Color lowerColor)
    {
        ArgumentNullException.ThrowIfNull(surface);
        List<(Vector3 A, Vector3 B, Vector3 C)> tris = BuildIcosphereTriangles(subdivisions);
        foreach ((Vector3 a, Vector3 b, Vector3 c) in tris)
        {
            Vector3 va = center + new Vector3(a.X * radii.X, a.Y * radii.Y, a.Z * radii.Z);
            Vector3 vb = center + new Vector3(b.X * radii.X, b.Y * radii.Y, b.Z * radii.Z);
            Vector3 vc = center + new Vector3(c.X * radii.X, c.Y * radii.Y, c.Z * radii.Z);
            float avgNy = (a.Y + b.Y + c.Y) / 3.0f;
            float t = Math.Clamp((avgNy + 0.55f) / 1.25f, 0.0f, 1.0f);
            Color col = lowerColor.Lerp(upperColor, t);
            AddFlatTriangle(surface, va, vc, vb, col);
        }
    }

    public static void AddSmoothCloudEllipsoid(
        SurfaceTool surface,
        Vector3 center,
        Vector3 radii,
        int subdivisions,
        Color upperColor,
        Color lowerColor)
    {
        ArgumentNullException.ThrowIfNull(surface);

        float invRx = 1.0f / MathF.Max(radii.X, 0.001f);
        float invRy = 1.0f / MathF.Max(radii.Y, 0.001f);
        float invRz = 1.0f / MathF.Max(radii.Z, 0.001f);

        Vector3 EllipsoidNormal(Vector3 unit) =>
            new Vector3(unit.X * invRx, unit.Y * invRy, unit.Z * invRz).Normalized();

        Color EllipsoidColor(Vector3 unit) =>
            lowerColor.Lerp(upperColor, Math.Clamp((unit.Y + 0.55f) / 1.25f, 0.0f, 1.0f));

        List<(Vector3 A, Vector3 B, Vector3 C)> tris = BuildIcosphereTriangles(subdivisions);
        foreach ((Vector3 a, Vector3 b, Vector3 c) in tris)
        {
            Vector3 va = center + new Vector3(a.X * radii.X, a.Y * radii.Y, a.Z * radii.Z);
            Vector3 vb = center + new Vector3(b.X * radii.X, b.Y * radii.Y, b.Z * radii.Z);
            Vector3 vc = center + new Vector3(c.X * radii.X, c.Y * radii.Y, c.Z * radii.Z);

            AddSmoothTriangle(
                surface,
                va, vc, vb,
                EllipsoidNormal(a), EllipsoidNormal(c), EllipsoidNormal(b),
                EllipsoidColor(a), EllipsoidColor(c), EllipsoidColor(b));
        }
    }
}
