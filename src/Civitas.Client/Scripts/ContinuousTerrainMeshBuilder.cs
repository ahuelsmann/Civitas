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
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(terrainRoot);
        ArgumentNullException.ThrowIfNull(waterRoot);
        ArgumentNullException.ThrowIfNull(terrainMaterial);
        ArgumentNullException.ThrowIfNull(waterMaterial);

        int sub = ContinuousTerrainField.SubDivisionsPerHex;
        int chunkSpan = ChunkHexSize * sub;
        int terrainWrapCols = field.Dimensions.WrapsEastWest
            ? Math.Min(wrapMarginCols, field.Dimensions.Width)
            : 0;
        int ixStart = field.Dimensions.WrapsEastWest ? -terrainWrapCols * sub : 0;
        int ixEnd = field.Dimensions.WrapsEastWest
            ? (field.Dimensions.Width + terrainWrapCols) * sub
            : field.GridWidth - 1;
        int izEnd = field.GridHeight - 1;

        Color deepOcean = skin.GetTerrainStyle(Civitas.Core.Simulation.TerrainKind.Ocean).Top;
        Color shallowTurquoise = skin.CoastGlowInnerColor with { A = 1.0f };

        int minChunkX = (int)MathF.Floor(ixStart / (float)chunkSpan);
        int maxChunkX = (int)MathF.Floor((ixEnd - 1) / (float)chunkSpan);
        int maxChunkZ = (int)MathF.Floor((izEnd - 1) / (float)chunkSpan);

        for (int cz = 0; cz <= maxChunkZ; cz++)
        {
            int cIzStart = cz * chunkSpan;
            int cIzEnd = Math.Min(izEnd, (cz + 1) * chunkSpan);
            if (cIzStart >= cIzEnd)
            {
                continue;
            }

            for (int cx = minChunkX; cx <= maxChunkX; cx++)
            {
                int cIxStart = Math.Max(ixStart, cx * chunkSpan);
                int cIxEnd = Math.Min(ixEnd, (cx + 1) * chunkSpan);
                if (cIxStart >= cIxEnd)
                {
                    continue;
                }

                using var landSurface = new SurfaceTool();
                landSurface.Begin(Mesh.PrimitiveType.Triangles);
                using var waterSurface = new SurfaceTool();
                waterSurface.Begin(Mesh.PrimitiveType.Triangles);

                bool hasLand = false;
                bool hasWater = false;

                for (int iz = cIzStart; iz < cIzEnd; iz++)
                {
                    for (int ix = cIxStart; ix < cIxEnd; ix++)
                    {
                        ContinuousTerrainField.GridVertex v00 = SampleWrappedGridVertex(field, ix, iz);
                        ContinuousTerrainField.GridVertex v10 = SampleWrappedGridVertex(field, ix + 1, iz);
                        ContinuousTerrainField.GridVertex v01 = SampleWrappedGridVertex(field, ix, iz + 1);
                        ContinuousTerrainField.GridVertex v11 = SampleWrappedGridVertex(field, ix + 1, iz + 1);

                        // Parity from the canonical column so every wrap copy (incl. odd-width maps) matches height sampling.
                        bool flipDiag = ((CanonicalGridIx(field, ix) + iz) & 1) == 1;
                        if (flipDiag)
                        {
                            hasLand |= EmitLandTriangle(field, landSurface, v00, v10, v11);
                            hasLand |= EmitLandTriangle(field, landSurface, v00, v11, v01);

                            if (field.HasLiquidOcean)
                            {
                                hasWater |= EmitWaterTriangle(waterSurface, v00, v10, v11, deepOcean, shallowTurquoise);
                                hasWater |= EmitWaterTriangle(waterSurface, v00, v11, v01, deepOcean, shallowTurquoise);
                            }
                        }
                        else
                        {
                            hasLand |= EmitLandTriangle(field, landSurface, v00, v10, v01);
                            hasLand |= EmitLandTriangle(field, landSurface, v10, v11, v01);

                            if (field.HasLiquidOcean)
                            {
                                hasWater |= EmitWaterTriangle(waterSurface, v00, v10, v01, deepOcean, shallowTurquoise);
                                hasWater |= EmitWaterTriangle(waterSurface, v10, v11, v01, deepOcean, shallowTurquoise);
                            }
                        }
                    }
                }

                if (hasLand)
                {
                    terrainRoot.AddChild(new MeshInstance3D
                    {
                        Name = $"PlanetTerrainChunk_{cx}_{cz}",
                        Mesh = landSurface.Commit(),
                        MaterialOverride = terrainMaterial,
                    });
                }

                if (hasWater)
                {
                    waterRoot.AddChild(new MeshInstance3D
                    {
                        Name = $"PlanetWaterChunk_{cx}_{cz}",
                        Mesh = waterSurface.Commit(),
                        MaterialOverride = waterMaterial,
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    });
                }
            }
        }

        if (field.HasLiquidOcean)
        {
            using var apronSurface = new SurfaceTool();
            apronSurface.Begin(Mesh.PrimitiveType.Triangles);
            EmitOuterOceanApron(field, apronSurface, ixStart, ixEnd, izEnd, deepOcean, shallowTurquoise);
            waterRoot.AddChild(new MeshInstance3D
            {
                Name = "PlanetWaterOuterApron",
                Mesh = apronSurface.Commit(),
                MaterialOverride = waterMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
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
        };
    }

    private static bool EmitLandTriangle(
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
                return false;
            }
        }

        landSurface.SetNormal(a.Normal);
        landSurface.SetColor(a.LandColor);
        landSurface.AddVertex(a.Position);

        landSurface.SetNormal(b.Normal);
        landSurface.SetColor(b.LandColor);
        landSurface.AddVertex(b.Position);

        landSurface.SetNormal(c.Normal);
        landSurface.SetColor(c.LandColor);
        landSurface.AddVertex(c.Position);
        return true;
    }

    private static bool EmitWaterTriangle(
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
            return false;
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
        return true;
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
