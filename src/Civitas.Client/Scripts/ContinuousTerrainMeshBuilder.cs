using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds the continuous organic 3D continent mesh, generous deep-ocean water surface with
/// continuous coastal shallowness gradients, and terrain-conforming hex grid/highlight overlays.
/// </summary>
internal static partial class ContinuousTerrainMeshBuilder
{
    public const int ChunkHexSize = 16;
    private const float OuterOceanApronExtent = 75.0f;

    public static void BuildPlanetChunkedSurfaces(
        ContinuousTerrainField field,
        VisualSkin3DProfile skin,
        int wrapMarginCols,
        Node3D terrainRoot,
        Node3D waterRoot,
        Material terrainMaterial,
        Material waterMaterial)
    {
        PlanetTerrainChunkBuffers buffers = BuildChunkedBuffers(field, skin, wrapMarginCols);
        AttachChunkedSurfacesFromBuffers(buffers, terrainRoot, waterRoot, terrainMaterial, waterMaterial);
    }

    public static void AddConformingHexOutline(
        SurfaceTool lineSurface,
        Vector3 center,
        float radius,
        Color color,
        Func<float, float, float> sampleHeight,
        int subdivisionsPerEdge = 3,
        float yOffset = 0.036f)
    {
        ArgumentNullException.ThrowIfNull(lineSurface);
        ArgumentNullException.ThrowIfNull(sampleHeight);

        for (int edge = 0; edge < 6; edge++)
        {
            Vector3 c0 = center + HexGridLayout.GetCornerOffset(edge, radius);
            Vector3 c1 = center + HexGridLayout.GetCornerOffset((edge + 1) % 6, radius);

            Vector3 prev = new(c0.X, sampleHeight(c0.X, c0.Z) + yOffset, c0.Z);
            for (int s = 1; s <= subdivisionsPerEdge; s++)
            {
                float t = s / (float)subdivisionsPerEdge;
                float px = Mathf.Lerp(c0.X, c1.X, t);
                float pz = Mathf.Lerp(c0.Z, c1.Z, t);
                Vector3 next = new(px, sampleHeight(px, pz) + yOffset, pz);
                HexMeshBuilder.AddLineSegment(lineSurface, prev, next, color);
                prev = next;
            }
        }
    }

    public static void AddConformingHexHighlightRing(
        SurfaceTool surface,
        Vector3 center,
        float outerRadius,
        float innerRadius,
        Color color,
        Func<float, float, float> sampleHeight,
        float yOffset = 0.034f,
        int subdivisionsPerEdge = 2)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(sampleHeight);

        for (int edge = 0; edge < 6; edge++)
        {
            Vector3 oStart = center + HexGridLayout.GetCornerOffset(edge, outerRadius);
            Vector3 oEnd = center + HexGridLayout.GetCornerOffset((edge + 1) % 6, outerRadius);
            Vector3 iStart = center + HexGridLayout.GetCornerOffset(edge, innerRadius);
            Vector3 iEnd = center + HexGridLayout.GetCornerOffset((edge + 1) % 6, innerRadius);

            for (int s = 0; s < subdivisionsPerEdge; s++)
            {
                float t0 = s / (float)subdivisionsPerEdge;
                float t1 = (s + 1) / (float)subdivisionsPerEdge;

                Vector3 o0 = oStart.Lerp(oEnd, t0);
                Vector3 o1 = oStart.Lerp(oEnd, t1);
                Vector3 i0 = iStart.Lerp(iEnd, t0);
                Vector3 i1 = iStart.Lerp(iEnd, t1);

                o0.Y = sampleHeight(o0.X, o0.Z) + yOffset;
                o1.Y = sampleHeight(o1.X, o1.Z) + yOffset;
                i0.Y = sampleHeight(i0.X, i0.Z) + yOffset;
                i1.Y = sampleHeight(i1.X, i1.Z) + yOffset;

                HexMeshBuilder.AddFlatQuad(surface, i1, i0, o0, o1, color);
            }
        }
    }

    private static int CanonicalGridIx(ContinuousTerrainField field, int ix)
    {
        if (!field.Dimensions.WrapsEastWest)
        {
            return ix;
        }

        int nx = field.GridWidth;
        int local = ix % nx;
        return local < 0 ? local + nx : local;
    }

    private static ContinuousTerrainField.GridVertex SampleWrappedGridVertex(
        ContinuousTerrainField field,
        int ix,
        int iz)
    {
        int nx = field.GridWidth;
        if (!field.Dimensions.WrapsEastWest)
        {
            return field.GetGridVertex(ix, iz);
        }

        int periodShiftCount = (int)MathF.Floor(ix / (float)nx);
        int localIx = ix - (periodShiftCount * nx);
        ContinuousTerrainField.GridVertex v = field.GetGridVertex(localIx, iz);
        float shiftX = periodShiftCount * field.WrapPeriodX;
        return new ContinuousTerrainField.GridVertex
        {
            Position = new Vector3(v.Position.X + shiftX, v.Position.Y, v.Position.Z),
            Normal = v.Normal,
            LandColor = v.LandColor,
            Shallow = v.Shallow,
            BiomeWeights0 = v.BiomeWeights0,
            BiomeWeights1 = v.BiomeWeights1,
            BiomeWeights2 = v.BiomeWeights2,
        };
    }
}
