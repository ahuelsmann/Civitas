using Godot;

namespace Civitas.Client;

internal static partial class ContinuousTerrainMeshBuilder
{
    internal sealed record ChunkMeshBuffers(
        string Name,
        Vector3[] Vertices,
        Vector3[] Normals,
        Color[] Colors,
        byte[]? Custom0Bytes = null,
        byte[]? Custom1Bytes = null,
        byte[]? Custom2Bytes = null);

    internal sealed record PlanetTerrainChunkBuffers(
        IReadOnlyList<ChunkMeshBuffers> LandChunks,
        IReadOnlyList<ChunkMeshBuffers> WaterChunks,
        ChunkMeshBuffers? OuterOceanApron);

    private sealed class MeshBufferAccumulator(int initialVertexCapacity, bool trackCustomChannels = false)
    {
        public List<Vector3> Vertices { get; } = new(initialVertexCapacity);
        public List<Vector3> Normals { get; } = new(initialVertexCapacity);
        public List<Color> Colors { get; } = new(initialVertexCapacity);
        private readonly List<byte>? _custom0 = trackCustomChannels ? new(initialVertexCapacity * 4) : null;
        private readonly List<byte>? _custom1 = trackCustomChannels ? new(initialVertexCapacity * 4) : null;
        private readonly List<byte>? _custom2 = trackCustomChannels ? new(initialVertexCapacity * 4) : null;

        public void AddTriangle(
            in Vector3 aPos,
            in Vector3 bPos,
            in Vector3 cPos,
            in Vector3 aNorm,
            in Vector3 bNorm,
            in Vector3 cNorm,
            in Color aCol,
            in Color bCol,
            in Color cCol)
        {
            Vertices.Add(aPos);
            Vertices.Add(bPos);
            Vertices.Add(cPos);

            Normals.Add(aNorm);
            Normals.Add(bNorm);
            Normals.Add(cNorm);

            Colors.Add(aCol);
            Colors.Add(bCol);
            Colors.Add(cCol);
        }

        public void AddLandTriangle(
            in ContinuousTerrainField.GridVertex a,
            in ContinuousTerrainField.GridVertex b,
            in ContinuousTerrainField.GridVertex c)
        {
            AddTriangle(
                a.Position, b.Position, c.Position,
                a.Normal, b.Normal, c.Normal,
                a.LandColor, b.LandColor, c.LandColor);

            if (_custom0 is not null && _custom1 is not null && _custom2 is not null)
            {
                AppendRgba8Unorm(_custom0, a.BiomeWeights0);
                AppendRgba8Unorm(_custom0, b.BiomeWeights0);
                AppendRgba8Unorm(_custom0, c.BiomeWeights0);

                AppendRgba8Unorm(_custom1, a.BiomeWeights1);
                AppendRgba8Unorm(_custom1, b.BiomeWeights1);
                AppendRgba8Unorm(_custom1, c.BiomeWeights1);

                AppendRgba8Unorm(_custom2, a.BiomeWeights2);
                AppendRgba8Unorm(_custom2, b.BiomeWeights2);
                AppendRgba8Unorm(_custom2, c.BiomeWeights2);
            }
        }

        public ChunkMeshBuffers ToBuffers(string name) =>
            new(
                name,
                [.. Vertices],
                [.. Normals],
                [.. Colors],
                _custom0 is null ? null : [.. _custom0],
                _custom1 is null ? null : [.. _custom1],
                _custom2 is null ? null : [.. _custom2]);

        private static void AppendRgba8Unorm(List<byte> target, in Color c)
        {
            target.Add(ToUnormByte(c.R));
            target.Add(ToUnormByte(c.G));
            target.Add(ToUnormByte(c.B));
            target.Add(ToUnormByte(c.A));
        }

        private static byte ToUnormByte(float value) =>
            (byte)Math.Clamp((int)MathF.Round(value * 255.0f), 0, 255);
    }

    /// <summary>
    /// Computes all chunked terrain, water, and outer-ocean apron vertex/normal/color buffers
    /// in pure managed C# arrays using <see cref="Parallel"/> with zero Godot native object calls,
    /// safe for background <see cref="Task"/> execution.
    /// </summary>
    public static PlanetTerrainChunkBuffers BuildChunkedBuffers(
        ContinuousTerrainField field,
        VisualSkin3DProfile skin,
        int wrapMarginCols,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(skin);
        if (cancellationToken.IsCancellationRequested)
        {
            return new PlanetTerrainChunkBuffers([], [], null);
        }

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

        Color deepOcean = field.VisualTheme.DeepFluidColor;
        Color shallowTurquoise = field.VisualTheme.ShallowFluidColor;

        int minChunkX = (int)MathF.Floor(ixStart / (float)chunkSpan);
        int maxChunkX = (int)MathF.Floor((ixEnd - 1) / (float)chunkSpan);
        int maxChunkZ = (int)MathF.Floor((izEnd - 1) / (float)chunkSpan);

        var chunkSpecs = new List<(int Cx, int Cz, int CIxStart, int CIxEnd, int CIzStart, int CIzEnd)>();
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

                chunkSpecs.Add((cx, cz, cIxStart, cIxEnd, cIzStart, cIzEnd));
            }
        }

        var landResults = new ChunkMeshBuffers?[chunkSpecs.Count];
        var waterResults = new ChunkMeshBuffers?[chunkSpecs.Count];

        Parallel.For(
            0,
            chunkSpecs.Count,
            (i, loopState) =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    loopState.Stop();
                    return;
                }

                (int cx, int cz, int cIxStart, int cIxEnd, int cIzStart, int cIzEnd) = chunkSpecs[i];
                int estimatedVerts = Math.Max(64, (cIxEnd - cIxStart) * (cIzEnd - cIzStart) * 6);
                var landAcc = new MeshBufferAccumulator(estimatedVerts, trackCustomChannels: true);
                var waterAcc = field.HasLiquidOcean ? new MeshBufferAccumulator(estimatedVerts / 2) : null;

                for (int iz = cIzStart; iz < cIzEnd; iz++)
                {
                    for (int ix = cIxStart; ix < cIxEnd; ix++)
                    {
                        ContinuousTerrainField.GridVertex v00 = SampleWrappedGridVertex(field, ix, iz);
                        ContinuousTerrainField.GridVertex v10 = SampleWrappedGridVertex(field, ix + 1, iz);
                        ContinuousTerrainField.GridVertex v01 = SampleWrappedGridVertex(field, ix, iz + 1);
                        ContinuousTerrainField.GridVertex v11 = SampleWrappedGridVertex(field, ix + 1, iz + 1);

                        bool flipDiag = ((CanonicalGridIx(field, ix) + iz) & 1) == 1;
                        if (flipDiag)
                        {
                            EmitLandTriangleToBuffer(field, landAcc, v00, v10, v11);
                            EmitLandTriangleToBuffer(field, landAcc, v00, v11, v01);

                            if (waterAcc is not null)
                            {
                                EmitWaterTriangleToBuffer(waterAcc, v00, v10, v11, deepOcean, shallowTurquoise);
                                EmitWaterTriangleToBuffer(waterAcc, v00, v11, v01, deepOcean, shallowTurquoise);
                            }
                        }
                        else
                        {
                            EmitLandTriangleToBuffer(field, landAcc, v00, v10, v01);
                            EmitLandTriangleToBuffer(field, landAcc, v10, v11, v01);

                            if (waterAcc is not null)
                            {
                                EmitWaterTriangleToBuffer(waterAcc, v00, v10, v01, deepOcean, shallowTurquoise);
                                EmitWaterTriangleToBuffer(waterAcc, v10, v11, v01, deepOcean, shallowTurquoise);
                            }
                        }
                    }
                }

                if (landAcc.Vertices.Count > 0)
                {
                    landResults[i] = landAcc.ToBuffers($"PlanetTerrainChunk_{cx}_{cz}");
                }

                if (waterAcc is not null && waterAcc.Vertices.Count > 0)
                {
                    waterResults[i] = waterAcc.ToBuffers($"PlanetWaterChunk_{cx}_{cz}");
                }
            });

        if (cancellationToken.IsCancellationRequested)
        {
            return new PlanetTerrainChunkBuffers([], [], null);
        }

        var landChunks = new List<ChunkMeshBuffers>(chunkSpecs.Count);
        var waterChunks = new List<ChunkMeshBuffers>(chunkSpecs.Count);
        for (int i = 0; i < chunkSpecs.Count; i++)
        {
            if (landResults[i] is { } land)
            {
                landChunks.Add(land);
            }

            if (waterResults[i] is { } water)
            {
                waterChunks.Add(water);
            }
        }

        ChunkMeshBuffers? apron = null;
        if (field.HasLiquidOcean)
        {
            int apronVerts = ((ixEnd - ixStart) * 12) + (izEnd * 12) + 24;
            var apronAcc = new MeshBufferAccumulator(Math.Max(64, apronVerts));
            EmitOuterOceanApronToBuffer(field, apronAcc, ixStart, ixEnd, izEnd, deepOcean, shallowTurquoise);
            apron = apronAcc.ToBuffers("PlanetWaterOuterApron");
        }

        return new PlanetTerrainChunkBuffers(landChunks, waterChunks, apron);
    }

    /// <summary>
    /// Uploads precomputed <see cref="PlanetTerrainChunkBuffers"/> to Godot <see cref="ArrayMesh"/>
    /// nodes strictly on the Godot main thread.
    /// </summary>
    public static void AttachChunkedSurfacesFromBuffers(
        PlanetTerrainChunkBuffers buffers,
        Node3D terrainRoot,
        Node3D waterRoot,
        Material terrainMaterial,
        Material waterMaterial)
    {
        ArgumentNullException.ThrowIfNull(buffers);
        ArgumentNullException.ThrowIfNull(terrainRoot);
        ArgumentNullException.ThrowIfNull(waterRoot);
        ArgumentNullException.ThrowIfNull(terrainMaterial);
        ArgumentNullException.ThrowIfNull(waterMaterial);

        foreach (ChunkMeshBuffers land in buffers.LandChunks)
        {
            terrainRoot.AddChild(new MeshInstance3D
            {
                Name = land.Name,
                Mesh = BuildArrayMeshFromBuffers(land),
                MaterialOverride = terrainMaterial,
            });
        }

        foreach (ChunkMeshBuffers water in buffers.WaterChunks)
        {
            waterRoot.AddChild(new MeshInstance3D
            {
                Name = water.Name,
                Mesh = BuildArrayMeshFromBuffers(water),
                MaterialOverride = waterMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        if (buffers.OuterOceanApron is { Vertices.Length: > 0 } apron)
        {
            waterRoot.AddChild(new MeshInstance3D
            {
                Name = apron.Name,
                Mesh = BuildArrayMeshFromBuffers(apron),
                MaterialOverride = waterMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    private static ArrayMesh BuildArrayMeshFromBuffers(ChunkMeshBuffers chunk)
    {
        var mesh = new ArrayMesh();
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = chunk.Vertices;
        arrays[(int)Mesh.ArrayType.Normal] = chunk.Normals;
        arrays[(int)Mesh.ArrayType.Color] = chunk.Colors;

        Mesh.ArrayFormat flags = default;
        if (chunk.Custom0Bytes is not null &&
            chunk.Custom1Bytes is not null &&
            chunk.Custom2Bytes is not null)
        {
            arrays[(int)Mesh.ArrayType.Custom0] = chunk.Custom0Bytes;
            arrays[(int)Mesh.ArrayType.Custom1] = chunk.Custom1Bytes;
            arrays[(int)Mesh.ArrayType.Custom2] = chunk.Custom2Bytes;

            const long rg8 = (long)Mesh.ArrayCustomFormat.Rgba8Unorm;
            flags = (Mesh.ArrayFormat)(
                (rg8 << (int)Mesh.ArrayFormat.FormatCustom0Shift) |
                (rg8 << (int)Mesh.ArrayFormat.FormatCustom1Shift) |
                (rg8 << (int)Mesh.ArrayFormat.FormatCustom2Shift));
        }

        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: flags);
        return mesh;
    }

    private static void EmitLandTriangleToBuffer(
        ContinuousTerrainField field,
        MeshBufferAccumulator acc,
        in ContinuousTerrainField.GridVertex a,
        in ContinuousTerrainField.GridVertex b,
        in ContinuousTerrainField.GridVertex c)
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

        acc.AddLandTriangle(a, b, c);
    }

    private static void EmitWaterTriangleToBuffer(
        MeshBufferAccumulator acc,
        in ContinuousTerrainField.GridVertex a,
        in ContinuousTerrainField.GridVertex b,
        in ContinuousTerrainField.GridVertex c,
        in Color deepOcean,
        in Color shallowTurquoise)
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

        acc.AddTriangle(pa, pb, pc, Vector3.Up, Vector3.Up, Vector3.Up, ca, cb, cc);
    }

    private static void EmitOuterOceanApronToBuffer(
        ContinuousTerrainField field,
        MeshBufferAccumulator acc,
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

        for (int ix = ixStart; ix < ixEnd; ix++)
        {
            ContinuousTerrainField.GridVertex n0 = SampleWrappedGridVertex(field, ix, 0);
            ContinuousTerrainField.GridVertex n1 = SampleWrappedGridVertex(field, ix + 1, 0);
            EmitApronQuadToBuffer(
                acc,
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
            EmitApronQuadToBuffer(
                acc,
                new Vector3(s0.Position.X, y, s0.Position.Z),
                new Vector3(s1.Position.X, y, s1.Position.Z),
                new Vector3(s0.Position.X, y, extMaxZ),
                new Vector3(s1.Position.X, y, extMaxZ),
                ColorFor(s0),
                ColorFor(s1),
                deepCol,
                deepCol);
        }

        for (int iz = 0; iz < izEnd; iz++)
        {
            ContinuousTerrainField.GridVertex w0 = SampleWrappedGridVertex(field, ixStart, iz);
            ContinuousTerrainField.GridVertex w1 = SampleWrappedGridVertex(field, ixStart, iz + 1);
            EmitApronQuadToBuffer(
                acc,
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
            EmitApronQuadToBuffer(
                acc,
                new Vector3(e0.Position.X, y, e0.Position.Z),
                new Vector3(extMaxX, y, e0.Position.Z),
                new Vector3(e1.Position.X, y, e1.Position.Z),
                new Vector3(extMaxX, y, e1.Position.Z),
                ColorFor(e0),
                deepCol,
                ColorFor(e1),
                deepCol);
        }

        EmitApronQuadToBuffer(
            acc,
            new Vector3(extMinX, y, extMinZ),
            new Vector3(nw.Position.X, y, extMinZ),
            new Vector3(extMinX, y, nw.Position.Z),
            new Vector3(nw.Position.X, y, nw.Position.Z),
            deepCol,
            deepCol,
            deepCol,
            ColorFor(nw));
        EmitApronQuadToBuffer(
            acc,
            new Vector3(ne.Position.X, y, extMinZ),
            new Vector3(extMaxX, y, extMinZ),
            new Vector3(ne.Position.X, y, ne.Position.Z),
            new Vector3(extMaxX, y, ne.Position.Z),
            deepCol,
            deepCol,
            ColorFor(ne),
            deepCol);
        EmitApronQuadToBuffer(
            acc,
            new Vector3(extMinX, y, sw.Position.Z),
            new Vector3(sw.Position.X, y, sw.Position.Z),
            new Vector3(extMinX, y, extMaxZ),
            new Vector3(sw.Position.X, y, extMaxZ),
            deepCol,
            ColorFor(sw),
            deepCol,
            deepCol);
        EmitApronQuadToBuffer(
            acc,
            new Vector3(se.Position.X, y, se.Position.Z),
            new Vector3(extMaxX, y, se.Position.Z),
            new Vector3(se.Position.X, y, extMaxZ),
            new Vector3(extMaxX, y, extMaxZ),
            ColorFor(se),
            deepCol,
            deepCol,
            deepCol);
    }

    private static void EmitApronQuadToBuffer(
        MeshBufferAccumulator acc,
        in Vector3 p00,
        in Vector3 p10,
        in Vector3 p01,
        in Vector3 p11,
        in Color c00,
        in Color c10,
        in Color c01,
        in Color c11)
    {
        acc.AddTriangle(p00, p10, p11, Vector3.Up, Vector3.Up, Vector3.Up, c00, c10, c11);
        acc.AddTriangle(p00, p11, p01, Vector3.Up, Vector3.Up, Vector3.Up, c00, c11, c01);
    }
}
