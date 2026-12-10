using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds the continuous organic 3D continent mesh, generous deep-ocean water surface with
/// continuous coastal shallowness gradients, and terrain-conforming hex grid/highlight overlays.
/// </summary>
internal static partial class ContinuousTerrainMeshBuilder
{
    private const float OuterOceanApronExtent = 75.0f;

    public static void BuildPlanetSurfaces(
        ContinuousTerrainField field,
        VisualSkin3DProfile skin,
        int wrapMarginCols,
        SurfaceTool landSurface,
        SurfaceTool waterSurface)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(landSurface);
        ArgumentNullException.ThrowIfNull(waterSurface);

        int subX = ContinuousTerrainField.SubDivisionsPerHex;
        int ixStart = field.Dimensions.WrapsEastWest ? -wrapMarginCols * subX : 0;
        int ixEnd = field.Dimensions.WrapsEastWest
            ? (field.Dimensions.Width + wrapMarginCols) * subX
            : field.GridWidth - 1;
        int izEnd = field.GridHeight - 1;

        Color deepOcean = skin.GetTerrainStyle(Civitas.Core.Simulation.TerrainKind.Ocean).Top;
        Color shallowTurquoise = skin.CoastGlowInnerColor with { A = 1.0f };

        for (int iz = 0; iz < izEnd; iz++)
        {
            for (int ix = ixStart; ix < ixEnd; ix++)
            {
                ContinuousTerrainField.GridVertex v00 = SampleWrappedGridVertex(field, ix, iz);
                ContinuousTerrainField.GridVertex v10 = SampleWrappedGridVertex(field, ix + 1, iz);
                ContinuousTerrainField.GridVertex v01 = SampleWrappedGridVertex(field, ix, iz + 1);
                ContinuousTerrainField.GridVertex v11 = SampleWrappedGridVertex(field, ix + 1, iz + 1);

                bool flipDiag = ((ix + iz) & 1) == 1;
                if (flipDiag)
                {
                    EmitLandTriangle(field, landSurface, v00, v10, v11);
                    EmitLandTriangle(field, landSurface, v00, v11, v01);

                    if (field.HasLiquidOcean)
                    {
                        EmitWaterTriangle(waterSurface, v00, v10, v11, deepOcean, shallowTurquoise);
                        EmitWaterTriangle(waterSurface, v00, v11, v01, deepOcean, shallowTurquoise);
                    }
                }
                else
                {
                    EmitLandTriangle(field, landSurface, v00, v10, v01);
                    EmitLandTriangle(field, landSurface, v10, v11, v01);

                    if (field.HasLiquidOcean)
                    {
                        EmitWaterTriangle(waterSurface, v00, v10, v01, deepOcean, shallowTurquoise);
                        EmitWaterTriangle(waterSurface, v10, v11, v01, deepOcean, shallowTurquoise);
                    }
                }
            }
        }

        if (field.HasLiquidOcean)
        {
            EmitOuterOceanApron(field, waterSurface, ixStart, ixEnd, izEnd, deepOcean, shallowTurquoise);
        }
    }

    public static void AddConformingHexOutline(
        SurfaceTool lineSurface,
        Vector3 center,
        float radius,
        Color color,
        Func<float, float, float> sampleHeight,
        int subdivisionsPerEdge = 8,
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
            LandColor = v.LandColor,
            Shallow = v.Shallow,
        };
    }

    private static void EmitLandTriangle(
        ContinuousTerrainField field,
        SurfaceTool landSurface,
        ContinuousTerrainField.GridVertex a,
        ContinuousTerrainField.GridVertex b,
        ContinuousTerrainField.GridVertex c)
    {
        if (field.HasLiquidOcean)
        {
            const float cullBelowWater = ContinuousTerrainField.WaterLevel - 0.105f;
            if (a.Position.Y <= cullBelowWater &&
                b.Position.Y <= cullBelowWater &&
                c.Position.Y <= cullBelowWater)
            {
                return;
            }
        }

        Vector3 normal = (c.Position - a.Position).Cross(b.Position - a.Position);
        normal = normal.LengthSquared() > 1e-7f ? normal.Normalized() : Vector3.Up;

        landSurface.SetNormal(normal);
        landSurface.SetColor(a.LandColor);
        landSurface.AddVertex(a.Position);

        landSurface.SetNormal(normal);
        landSurface.SetColor(b.LandColor);
        landSurface.AddVertex(b.Position);

        landSurface.SetNormal(normal);
        landSurface.SetColor(c.LandColor);
        landSurface.AddVertex(c.Position);
    }

    private static void EmitWaterTriangle(
        SurfaceTool waterSurface,
        ContinuousTerrainField.GridVertex a,
        ContinuousTerrainField.GridVertex b,
        ContinuousTerrainField.GridVertex c,
        Color deepOcean,
        Color shallowTurquoise)
    {
        const float skipInlandAbove = ContinuousTerrainField.WaterLevel + 0.145f;
        if (a.Position.Y > skipInlandAbove &&
            b.Position.Y > skipInlandAbove &&
            c.Position.Y > skipInlandAbove)
        {
            return;
        }

        const float y = ContinuousTerrainField.WaterLevel;
        Vector3 pa = new(a.Position.X, y, a.Position.Z);
        Vector3 pb = new(b.Position.X, y, b.Position.Z);
        Vector3 pc = new(c.Position.X, y, c.Position.Z);

        Color ca = deepOcean.Lerp(shallowTurquoise, a.Shallow) with { A = a.Shallow };
        Color cb = deepOcean.Lerp(shallowTurquoise, b.Shallow) with { A = b.Shallow };
        Color cc = deepOcean.Lerp(shallowTurquoise, c.Shallow) with { A = c.Shallow };

        waterSurface.SetNormal(Vector3.Up);
        waterSurface.SetColor(ca);
        waterSurface.AddVertex(pa);

        waterSurface.SetNormal(Vector3.Up);
        waterSurface.SetColor(cb);
        waterSurface.AddVertex(pb);

        waterSurface.SetNormal(Vector3.Up);
        waterSurface.SetColor(cc);
        waterSurface.AddVertex(pc);
    }

    private static void EmitOuterOceanApron(
        ContinuousTerrainField field,
        SurfaceTool waterSurface,
        int ixStart,
        int ixEnd,
        int izEnd,
        Color deepOcean,
        Color shallowTurquoise)
    {
        const float y = ContinuousTerrainField.WaterLevel;
        Color deepCol = deepOcean with { A = 0.0f };

        Color ColorFor(ContinuousTerrainField.GridVertex v) =>
            deepOcean.Lerp(shallowTurquoise, v.Shallow) with { A = v.Shallow };

        ContinuousTerrainField.GridVertex nw = SampleWrappedGridVertex(field, ixStart, 0);
        ContinuousTerrainField.GridVertex ne = SampleWrappedGridVertex(field, ixEnd, 0);
        ContinuousTerrainField.GridVertex sw = SampleWrappedGridVertex(field, ixStart, izEnd);
        ContinuousTerrainField.GridVertex se = SampleWrappedGridVertex(field, ixEnd, izEnd);

        float extMinX = nw.Position.X - OuterOceanApronExtent;
        float extMaxX = ne.Position.X + OuterOceanApronExtent;
        float extMinZ = nw.Position.Z - OuterOceanApronExtent;
        float extMaxZ = sw.Position.Z + OuterOceanApronExtent;

        // Stitch North and South aprons directly to each boundary vertex so jittered/waving edges never crack.
        for (int ix = ixStart; ix < ixEnd; ix++)
        {
            ContinuousTerrainField.GridVertex n0 = SampleWrappedGridVertex(field, ix, 0);
            ContinuousTerrainField.GridVertex n1 = SampleWrappedGridVertex(field, ix + 1, 0);
            EmitApronQuad(
                waterSurface,
                new Vector3(n0.Position.X, y, extMinZ),
                new Vector3(n1.Position.X, y, extMinZ),
                new Vector3(n0.Position.X, y, n0.Position.Z),
                new Vector3(n1.Position.X, y, n1.Position.Z),
                deepCol,
                deepCol,
                ColorFor(n0),
                ColorFor(n1));

            ContinuousTerrainField.GridVertex s0 = SampleWrappedGridVertex(field, ix, izEnd);
            ContinuousTerrainField.GridVertex s1 = SampleWrappedGridVertex(field, ix + 1, izEnd);
            EmitApronQuad(
                waterSurface,
                new Vector3(s0.Position.X, y, s0.Position.Z),
                new Vector3(s1.Position.X, y, s1.Position.Z),
                new Vector3(s0.Position.X, y, extMaxZ),
                new Vector3(s1.Position.X, y, extMaxZ),
                ColorFor(s0),
                ColorFor(s1),
                deepCol,
                deepCol);
        }

        // Stitch West and East aprons directly to each boundary vertex.
        for (int iz = 0; iz < izEnd; iz++)
        {
            ContinuousTerrainField.GridVertex w0 = SampleWrappedGridVertex(field, ixStart, iz);
            ContinuousTerrainField.GridVertex w1 = SampleWrappedGridVertex(field, ixStart, iz + 1);
            EmitApronQuad(
                waterSurface,
                new Vector3(extMinX, y, w0.Position.Z),
                new Vector3(w0.Position.X, y, w0.Position.Z),
                new Vector3(extMinX, y, w1.Position.Z),
                new Vector3(w1.Position.X, y, w1.Position.Z),
                deepCol,
                ColorFor(w0),
                deepCol,
                ColorFor(w1));

            ContinuousTerrainField.GridVertex e0 = SampleWrappedGridVertex(field, ixEnd, iz);
            ContinuousTerrainField.GridVertex e1 = SampleWrappedGridVertex(field, ixEnd, iz + 1);
            EmitApronQuad(
                waterSurface,
                new Vector3(e0.Position.X, y, e0.Position.Z),
                new Vector3(extMaxX, y, e0.Position.Z),
                new Vector3(e1.Position.X, y, e1.Position.Z),
                new Vector3(extMaxX, y, e1.Position.Z),
                ColorFor(e0),
                deepCol,
                ColorFor(e1),
                deepCol);
        }

        // Four outer corners sharing exact corner coordinates with the stitched boundary edges.
        EmitApronQuad(
            waterSurface,
            new Vector3(extMinX, y, extMinZ),
            new Vector3(nw.Position.X, y, extMinZ),
            new Vector3(extMinX, y, nw.Position.Z),
            new Vector3(nw.Position.X, y, nw.Position.Z),
            deepCol,
            deepCol,
            deepCol,
            ColorFor(nw));
        EmitApronQuad(
            waterSurface,
            new Vector3(ne.Position.X, y, extMinZ),
            new Vector3(extMaxX, y, extMinZ),
            new Vector3(ne.Position.X, y, ne.Position.Z),
            new Vector3(extMaxX, y, ne.Position.Z),
            deepCol,
            deepCol,
            ColorFor(ne),
            deepCol);
        EmitApronQuad(
            waterSurface,
            new Vector3(extMinX, y, sw.Position.Z),
            new Vector3(sw.Position.X, y, sw.Position.Z),
            new Vector3(extMinX, y, extMaxZ),
            new Vector3(sw.Position.X, y, extMaxZ),
            deepCol,
            ColorFor(sw),
            deepCol,
            deepCol);
        EmitApronQuad(
            waterSurface,
            new Vector3(se.Position.X, y, se.Position.Z),
            new Vector3(extMaxX, y, se.Position.Z),
            new Vector3(se.Position.X, y, extMaxZ),
            new Vector3(extMaxX, y, extMaxZ),
            ColorFor(se),
            deepCol,
            deepCol,
            deepCol);
    }

    private static void EmitApronQuad(
        SurfaceTool waterSurface,
        Vector3 p00,
        Vector3 p10,
        Vector3 p01,
        Vector3 p11,
        Color c00,
        Color c10,
        Color c01,
        Color c11)
    {
        HexMeshBuilder.AddSmoothTriangle(waterSurface, p00, p10, p11, Vector3.Up, Vector3.Up, Vector3.Up, c00, c10, c11);
        HexMeshBuilder.AddSmoothTriangle(waterSurface, p00, p11, p01, Vector3.Up, Vector3.Up, Vector3.Up, c00, c11, c01);
    }
}
