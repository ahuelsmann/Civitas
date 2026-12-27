using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal sealed class TerrainV2Builder
{
    private ImageTexture? _fogTexture;

    public ShaderMaterial? TerrainMaterial { get; private set; }
    public ShaderMaterial? WaterMaterial { get; private set; }

    public Node3D BuildTerrainAndWater(WorldRenderSnapshotV2 snapshot, Image? initialFogImage = null)
    {
        var root = new Node3D { Name = "TerrainAndWaterV2" };

        if (initialFogImage is not null)
        {
            _fogTexture = ImageTexture.CreateFromImage(initialFogImage);
        }

        TerrainMaterial = BuildTerrainMaterial(snapshot, _fogTexture);
        WaterMaterial = BuildWaterMaterial(snapshot, _fogTexture);

        int chunksX = snapshot.IsRealEarth ? 4 : 1;
        int chunksZ = snapshot.IsRealEarth ? 2 : 1;

        BuildChunkedTerrainMeshes(root, snapshot, TerrainMaterial, chunksX, chunksZ);
        if (snapshot.Theme is WorldThemeV2.Earth or WorldThemeV2.Exoplanet)
        {
            BuildChunkedWaterMeshes(root, snapshot, WaterMaterial, chunksX, chunksZ);
        }

        return root;
    }

    public void UpdateFogTexture(Image fogImage)
    {
        if (_fogTexture is null)
        {
            _fogTexture = ImageTexture.CreateFromImage(fogImage);
            TerrainMaterial?.SetShaderParameter("fog_map", _fogTexture);
            WaterMaterial?.SetShaderParameter("fog_map", _fogTexture);
            return;
        }

        _fogTexture.Update(fogImage);
    }

    public void SetHexGridVisible(bool visible)
    {
        TerrainMaterial?.SetShaderParameter("hex_grid_alpha", visible ? 0.18f : 0.0f);
    }

    public void SetFogOfWarEnabled(bool enabled)
    {
        TerrainMaterial?.SetShaderParameter("use_fog_of_war", enabled);
        WaterMaterial?.SetShaderParameter("use_fog_of_war", enabled);
    }

    private static void BuildChunkedTerrainMeshes(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        ShaderMaterial material,
        int chunksX,
        int chunksZ)
    {
        int fullW = snapshot.HeightmapWidth;
        int fullH = snapshot.HeightmapHeight;
        int quadsX = fullW - 1;
        int quadsZ = fullH - 1;

        for (int cz = 0; cz < chunksZ; cz++)
        {
            int zStart = (cz * quadsZ) / chunksZ;
            int zEnd = ((cz + 1) * quadsZ) / chunksZ;

            for (int cx = 0; cx < chunksX; cx++)
            {
                int xStart = (cx * quadsX) / chunksX;
                int xEnd = ((cx + 1) * quadsX) / chunksX;

                ArrayMesh chunkMesh = BuildTerrainChunkMesh(snapshot, xStart, xEnd, zStart, zEnd);
                root.AddChild(new MeshInstance3D
                {
                    Name = $"TerrainChunk_{cx}_{cz}",
                    Mesh = chunkMesh,
                    MaterialOverride = material,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
                });
            }
        }
    }

    private static ArrayMesh BuildTerrainChunkMesh(
        WorldRenderSnapshotV2 snapshot,
        int xStart,
        int xEnd,
        int zStart,
        int zEnd)
    {
        int fullW = snapshot.HeightmapWidth;
        int fullH = snapshot.HeightmapHeight;
        int localW = (xEnd - xStart) + 1;
        int localH = (zEnd - zStart) + 1;
        int vertCount = localW * localH;

        var vertices = new Vector3[vertCount];
        var normals = new Vector3[vertCount];
        var uvs = new Vector2[vertCount];

        for (int lz = 0; lz < localH; lz++)
        {
            int gz = zStart + lz;
            float v = gz / (float)(fullH - 1);
            float z = Mathf.Lerp(snapshot.WorldMinZ, snapshot.WorldMaxZ, v);

            for (int lx = 0; lx < localW; lx++)
            {
                int gx = xStart + lx;
                float u = gx / (float)(fullW - 1);
                float x = Mathf.Lerp(snapshot.WorldMinX, snapshot.WorldMaxX, u);

                int lIdx = (lz * localW) + lx;
                float y = snapshot.Heights[(gz * fullW) + gx];
                vertices[lIdx] = new Vector3(x, y, z);
                normals[lIdx] = snapshot.SampleNormal(x, z);
                uvs[lIdx] = new Vector2(u, v);
            }
        }

        int quadCount = (localW - 1) * (localH - 1);
        var indices = new int[quadCount * 6];
        int ptr = 0;
        for (int lz = 0; lz < localH - 1; lz++)
        {
            for (int lx = 0; lx < localW - 1; lx++)
            {
                int i00 = (lz * localW) + lx;
                int i10 = i00 + 1;
                int i01 = i00 + localW;
                int i11 = i01 + 1;

                indices[ptr++] = i00;
                indices[ptr++] = i10;
                indices[ptr++] = i01;

                indices[ptr++] = i10;
                indices[ptr++] = i11;
                indices[ptr++] = i01;
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static void BuildChunkedWaterMeshes(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        ShaderMaterial waterMat,
        int chunksX,
        int chunksZ)
    {
        int totalResX = snapshot.IsRealEarth ? 192 : 112;
        int totalResZ = snapshot.IsRealEarth ? 96 : 112;
        float maxDepthRange = snapshot.IsRealEarth ? 1.55f : 0.62f;

        for (int cz = 0; cz < chunksZ; cz++)
        {
            int zStart = (cz * (totalResZ - 1)) / chunksZ;
            int zEnd = ((cz + 1) * (totalResZ - 1)) / chunksZ;

            for (int cx = 0; cx < chunksX; cx++)
            {
                int xStart = (cx * (totalResX - 1)) / chunksX;
                int xEnd = ((cx + 1) * (totalResX - 1)) / chunksX;

                ArrayMesh? waterChunk = BuildWaterChunkMesh(snapshot, totalResX, totalResZ, xStart, xEnd, zStart, zEnd, maxDepthRange);
                if (waterChunk is null)
                {
                    continue;
                }

                root.AddChild(new MeshInstance3D
                {
                    Name = $"WaterChunk_{cx}_{cz}",
                    Mesh = waterChunk,
                    MaterialOverride = waterMat,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
        }
    }

    private static ArrayMesh? BuildWaterChunkMesh(
        WorldRenderSnapshotV2 snapshot,
        int totalResX,
        int totalResZ,
        int xStart,
        int xEnd,
        int zStart,
        int zEnd,
        float maxDepthRange)
    {
        int localW = (xEnd - xStart) + 1;
        int localH = (zEnd - zStart) + 1;
        var gridPos = new Vector3[localW * localH];
        var gridDepth = new float[localW * localH];

        for (int lz = 0; lz < localH; lz++)
        {
            float v = (zStart + lz) / (float)(totalResZ - 1);
            float z = Mathf.Lerp(snapshot.WorldMinZ, snapshot.WorldMaxZ, v);
            for (int lx = 0; lx < localW; lx++)
            {
                float u = (xStart + lx) / (float)(totalResX - 1);
                float x = Mathf.Lerp(snapshot.WorldMinX, snapshot.WorldMaxX, u);
                float terrainH = snapshot.SampleHeight(x, z);
                float depth = Mathf.Clamp((snapshot.WaterLevel - terrainH) / maxDepthRange, 0f, 1f);
                int idx = (lz * localW) + lx;
                gridPos[idx] = new Vector3(x, snapshot.WaterLevel, z);
                gridDepth[idx] = depth;
            }
        }

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        bool hasWater = false;

        for (int lz = 0; lz < localH - 1; lz++)
        {
            for (int lx = 0; lx < localW - 1; lx++)
            {
                int i00 = (lz * localW) + lx;
                int i10 = i00 + 1;
                int i01 = i00 + localW;
                int i11 = i01 + 1;

                if (gridDepth[i00] <= 0.001f && gridDepth[i10] <= 0.001f &&
                    gridDepth[i01] <= 0.001f && gridDepth[i11] <= 0.001f)
                {
                    continue;
                }

                hasWater = true;
                EmitWaterVertex(st, gridPos[i00], gridDepth[i00]);
                EmitWaterVertex(st, gridPos[i10], gridDepth[i10]);
                EmitWaterVertex(st, gridPos[i01], gridDepth[i01]);

                EmitWaterVertex(st, gridPos[i10], gridDepth[i10]);
                EmitWaterVertex(st, gridPos[i11], gridDepth[i11]);
                EmitWaterVertex(st, gridPos[i01], gridDepth[i01]);
            }
        }

        return hasWater ? st.Commit() : null;
    }

    private static void EmitWaterVertex(SurfaceTool st, Vector3 pos, float depth)
    {
        st.SetNormal(Vector3.Up);
        st.SetColor(new Color(depth, 0f, 0f, 1f));
        st.AddVertex(pos);
    }

    private static ShaderMaterial BuildTerrainMaterial(WorldRenderSnapshotV2 snapshot, ImageTexture? fogTex)
    {
        var shader = GD.Load<Shader>("res://Shaders/terrain_v2.gdshader");
        var mat = new ShaderMaterial { Shader = shader };

        mat.SetShaderParameter("splat_map", BuildColorTexture(snapshot.HeightmapWidth, snapshot.HeightmapHeight, snapshot.BiomeWeights));
        if (snapshot.BiomeWeightsExtra is not null)
        {
            mat.SetShaderParameter("splat_map_extra", BuildColorTexture(snapshot.HeightmapWidth, snapshot.HeightmapHeight, snapshot.BiomeWeightsExtra));
        }

        if (fogTex is not null)
        {
            mat.SetShaderParameter("fog_map", fogTex);
        }

        // 6-layer Biome Texture2DArray: 0=Grass, 1=Plains, 2=Desert, 3=Snow, 4=Dirt, 5=Cliff
        (Texture2DArray albedos, Texture2DArray normals) = GlbAssetLoaderV2.LoadBiomeTextureArrays();
        mat.SetShaderParameter("biome_albedos", albedos);
        mat.SetShaderParameter("biome_normals", normals);

        mat.SetShaderParameter("world_theme", (int)snapshot.Theme);
        mat.SetShaderParameter("use_earth_biomes", snapshot.IsRealEarth && snapshot.Theme == WorldThemeV2.Earth);
        mat.SetShaderParameter("use_fog_of_war", snapshot.IsRealEarth && snapshot.Theme == WorldThemeV2.Earth && fogTex is not null);
        mat.SetShaderParameter("use_edge_fade", snapshot.IsRealEarth);
        Color horizonColor = snapshot.Theme switch
        {
            WorldThemeV2.Mars => new Color(0.92f, 0.71f, 0.55f),
            WorldThemeV2.Moon => new Color(0.10f, 0.13f, 0.20f),
            WorldThemeV2.Exoplanet => new Color(0.24f, 0.60f, 0.68f),
            _ => new Color(0.796f, 0.878f, 0.941f),
        };
        mat.SetShaderParameter("horizon_fade_color", horizonColor);
        mat.SetShaderParameter("water_level", snapshot.WaterLevel);
        mat.SetShaderParameter("world_min_x", snapshot.WorldMinX);
        mat.SetShaderParameter("world_max_x", snapshot.WorldMaxX);
        mat.SetShaderParameter("world_min_z", snapshot.WorldMinZ);
        mat.SetShaderParameter("world_max_z", snapshot.WorldMaxZ);
        mat.SetShaderParameter("hex_radius", snapshot.HexRadius);
        mat.SetShaderParameter("hex_grid_alpha", 0.0f);

        Vector2 gridOrigin = snapshot.IsRealEarth ? snapshot.OffsetToWorldXZ(0, 0) : Vector2.Zero;
        mat.SetShaderParameter("hex_grid_origin", gridOrigin);

        return mat;
    }

    private static ShaderMaterial BuildWaterMaterial(WorldRenderSnapshotV2 snapshot, ImageTexture? fogTex)
    {
        var waterShader = GD.Load<Shader>("res://Shaders/river_water_v2.gdshader");
        var waterMat = new ShaderMaterial { Shader = waterShader };
        waterMat.SetShaderParameter("ford_center", snapshot.FordCenterXZ);
        waterMat.SetShaderParameter("riffle_center", snapshot.RiffleCenterXZ);
        waterMat.SetShaderParameter("world_min_x", snapshot.WorldMinX);
        waterMat.SetShaderParameter("world_max_x", snapshot.WorldMaxX);
        waterMat.SetShaderParameter("world_min_z", snapshot.WorldMinZ);
        waterMat.SetShaderParameter("world_max_z", snapshot.WorldMaxZ);
        waterMat.SetShaderParameter("use_fog_of_war", snapshot.IsRealEarth && snapshot.Theme == WorldThemeV2.Earth && fogTex is not null);
        waterMat.SetShaderParameter("use_edge_fade", snapshot.IsRealEarth);
        waterMat.SetShaderParameter("horizon_fade_color", snapshot.Theme == WorldThemeV2.Exoplanet
            ? new Color(0.24f, 0.60f, 0.68f)
            : new Color(0.796f, 0.878f, 0.941f));
        if (snapshot.Theme == WorldThemeV2.Exoplanet)
        {
            waterMat.SetShaderParameter("shallow_color", new Color(0.14f, 0.92f, 0.88f));
            waterMat.SetShaderParameter("deep_color", new Color(0.06f, 0.24f, 0.48f));
            waterMat.SetShaderParameter("foam_color", new Color(0.72f, 1.0f, 0.96f));
            waterMat.SetShaderParameter("biolum_glow", 0.42f);
        }
        else
        {
            waterMat.SetShaderParameter("biolum_glow", 0.0f);
        }

        if (fogTex is not null)
        {
            waterMat.SetShaderParameter("fog_map", fogTex);
        }

        return waterMat;
    }

    private static ImageTexture BuildColorTexture(int width, int height, Color[] pixels)
    {
        var img = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        for (int gz = 0; gz < height; gz++)
        {
            for (int gx = 0; gx < width; gx++)
            {
                img.SetPixel(gx, gz, pixels[(gz * width) + gx]);
            }
        }

        return ImageTexture.CreateFromImage(img);
    }
}
