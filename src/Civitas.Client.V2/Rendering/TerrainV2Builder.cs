using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal sealed class TerrainV2Builder
{
    private const int TextureLayerSize = 1024;

    private static readonly string[] AlbedoPaths =
    [
        "res://assets/textures/biomes/nordic_moss_albedo.jpg",
        "res://assets/textures/biomes/nordic_mud_albedo.jpg",
        "res://assets/textures/biomes/plains_albedo.webp",
        "res://assets/textures/biomes/snow_ice_albedo.webp",
        "res://assets/textures/biomes/nordic_cliff_albedo.jpg",
    ];

    private static readonly string[] NormalPaths =
    [
        "res://assets/textures/biomes/nordic_moss_normal.jpg",
        "res://assets/textures/biomes/nordic_mud_normal.jpg",
        "res://assets/textures/biomes/plains_normal.webp",
        "res://assets/textures/biomes/snow_ice_normal.webp",
        "res://assets/textures/biomes/nordic_cliff_normal.jpg",
    ];

    private static readonly string[] ArmPaths =
    [
        "res://assets/textures/biomes/nordic_moss_arm.jpg",
        "res://assets/textures/biomes/nordic_mud_arm.jpg",
        "res://assets/textures/biomes/plains_props.webp",
        "res://assets/textures/biomes/snow_ice_props.webp",
        "res://assets/textures/biomes/nordic_cliff_arm.jpg",
    ];

    public ShaderMaterial? TerrainMaterial { get; private set; }

    public Node3D BuildTerrainAndWater(WorldRenderSnapshotV2 snapshot)
    {
        var root = new Node3D { Name = "TerrainAndWaterV2" };

        var terrainMesh = BuildContinuousTerrainMesh(snapshot);
        TerrainMaterial = BuildTerrainMaterial(snapshot);
        var terrainInstance = new MeshInstance3D
        {
            Name = "ContinuousTerrainMeshV2",
            Mesh = terrainMesh,
            MaterialOverride = TerrainMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
        root.AddChild(terrainInstance);

        var waterMesh = BuildRiverWaterMesh(snapshot);
        var waterShader = GD.Load<Shader>("res://Shaders/river_water_v2.gdshader");
        var waterMat = new ShaderMaterial { Shader = waterShader };
        var waterInstance = new MeshInstance3D
        {
            Name = "NordicRiverWaterV2",
            Mesh = waterMesh,
            MaterialOverride = waterMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        root.AddChild(waterInstance);

        return root;
    }

    public void SetHexGridVisible(bool visible)
    {
        TerrainMaterial?.SetShaderParameter("hex_grid_alpha", visible ? 0.15f : 0.0f);
    }

    private static ArrayMesh BuildContinuousTerrainMesh(WorldRenderSnapshotV2 snapshot)
    {
        int res = snapshot.HeightmapResolution;
        int vertCount = res * res;
        var vertices = new Vector3[vertCount];
        var normals = new Vector3[vertCount];
        var uvs = new Vector2[vertCount];

        for (int gz = 0; gz < res; gz++)
        {
            float v = gz / (float)(res - 1);
            float z = Mathf.Lerp(snapshot.WorldMinZ, snapshot.WorldMaxZ, v);
            for (int gx = 0; gx < res; gx++)
            {
                float u = gx / (float)(res - 1);
                float x = Mathf.Lerp(snapshot.WorldMinX, snapshot.WorldMaxX, u);
                int idx = (gz * res) + gx;
                float y = snapshot.Heights[idx];

                vertices[idx] = new Vector3(x, y, z);
                normals[idx] = snapshot.SampleNormal(x, z);
                uvs[idx] = new Vector2(u, v);
            }
        }

        int quadCount = (res - 1) * (res - 1);
        var indices = new int[quadCount * 6];
        int ptr = 0;
        for (int gz = 0; gz < res - 1; gz++)
        {
            for (int gx = 0; gx < res - 1; gx++)
            {
                int i00 = (gz * res) + gx;
                int i10 = i00 + 1;
                int i01 = i00 + res;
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

    private static ArrayMesh BuildRiverWaterMesh(WorldRenderSnapshotV2 snapshot)
    {
        const int waterRes = 96;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var gridPos = new Vector3[waterRes * waterRes];
        var gridDepth = new float[waterRes * waterRes];

        for (int gz = 0; gz < waterRes; gz++)
        {
            float v = gz / (float)(waterRes - 1);
            float z = Mathf.Lerp(snapshot.WorldMinZ, snapshot.WorldMaxZ, v);
            for (int gx = 0; gx < waterRes; gx++)
            {
                float u = gx / (float)(waterRes - 1);
                float x = Mathf.Lerp(snapshot.WorldMinX, snapshot.WorldMaxX, u);
                float terrainH = snapshot.SampleHeight(x, z);
                float depth = Mathf.Clamp((snapshot.WaterLevel - terrainH) / 0.78f, 0f, 1f);
                int idx = (gz * waterRes) + gx;
                gridPos[idx] = new Vector3(x, snapshot.WaterLevel, z);
                gridDepth[idx] = depth;
            }
        }

        for (int gz = 0; gz < waterRes - 1; gz++)
        {
            for (int gx = 0; gx < waterRes - 1; gx++)
            {
                int i00 = (gz * waterRes) + gx;
                int i10 = i00 + 1;
                int i01 = i00 + waterRes;
                int i11 = i01 + 1;

                // Only emit water quads where at least one corner is submerged or shoreline
                if (gridDepth[i00] <= 0.001f && gridDepth[i10] <= 0.001f &&
                    gridDepth[i01] <= 0.001f && gridDepth[i11] <= 0.001f)
                {
                    continue;
                }

                EmitWaterVertex(st, gridPos[i00], gridDepth[i00]);
                EmitWaterVertex(st, gridPos[i10], gridDepth[i10]);
                EmitWaterVertex(st, gridPos[i01], gridDepth[i01]);

                EmitWaterVertex(st, gridPos[i10], gridDepth[i10]);
                EmitWaterVertex(st, gridPos[i11], gridDepth[i11]);
                EmitWaterVertex(st, gridPos[i01], gridDepth[i01]);
            }
        }

        return st.Commit();
    }

    private static void EmitWaterVertex(SurfaceTool st, Vector3 pos, float depth)
    {
        st.SetNormal(Vector3.Up);
        st.SetColor(new Color(depth, 0f, 0f, 1f));
        st.AddVertex(pos);
    }

    private static ShaderMaterial BuildTerrainMaterial(WorldRenderSnapshotV2 snapshot)
    {
        var shader = GD.Load<Shader>("res://Shaders/terrain_v2.gdshader");
        var mat = new ShaderMaterial { Shader = shader };

        Texture2DArray albedoArr = BuildTextureArray(AlbedoPaths, new Color(0.28f, 0.34f, 0.22f));
        Texture2DArray normalArr = BuildTextureArray(NormalPaths, new Color(0.5f, 0.5f, 1.0f));
        Texture2DArray armArr = BuildTextureArray(ArmPaths, new Color(1.0f, 0.85f, 0.0f));
        ImageTexture splatTex = BuildSplatmapTexture(snapshot);

        mat.SetShaderParameter("albedo_array", albedoArr);
        mat.SetShaderParameter("normal_array", normalArr);
        mat.SetShaderParameter("arm_array", armArr);
        mat.SetShaderParameter("splat_map", splatTex);
        mat.SetShaderParameter("water_level", snapshot.WaterLevel);
        mat.SetShaderParameter("world_min_x", snapshot.WorldMinX);
        mat.SetShaderParameter("world_max_x", snapshot.WorldMaxX);
        mat.SetShaderParameter("world_min_z", snapshot.WorldMinZ);
        mat.SetShaderParameter("world_max_z", snapshot.WorldMaxZ);
        mat.SetShaderParameter("hex_radius", snapshot.HexRadius);
        mat.SetShaderParameter("hex_grid_alpha", 0.0f);

        return mat;
    }

    private static ImageTexture BuildSplatmapTexture(WorldRenderSnapshotV2 snapshot)
    {
        int res = snapshot.HeightmapResolution;
        var img = Image.CreateEmpty(res, res, false, Image.Format.Rgba8);
        for (int gz = 0; gz < res; gz++)
        {
            for (int gx = 0; gx < res; gx++)
            {
                img.SetPixel(gx, gz, snapshot.BiomeWeights[(gz * res) + gx]);
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static Texture2DArray BuildTextureArray(string[] resPaths, Color fallbackColor)
    {
        var images = new Godot.Collections.Array<Image>();
        foreach (string resPath in resPaths)
        {
            Image img = LoadOrFallbackImage(resPath, fallbackColor);
            if (img.IsCompressed())
            {
                _ = img.Decompress();
            }

            if (img.GetFormat() != Image.Format.Rgba8)
            {
                img.Convert(Image.Format.Rgba8);
            }

            if (img.GetWidth() != TextureLayerSize || img.GetHeight() != TextureLayerSize)
            {
                img.Resize(TextureLayerSize, TextureLayerSize, Image.Interpolation.Bilinear);
            }

            _ = img.GenerateMipmaps();
            images.Add(img);
        }

        var array = new Texture2DArray();
        Error err = array.CreateFromImages(images);
        if (err != Error.Ok)
        {
            GD.PushWarning($"TerrainV2Builder: Texture2DArray creation returned {err}");
        }

        return array;
    }

    private static Image LoadOrFallbackImage(string resPath, Color fallbackColor)
    {
        string globalPath = ProjectSettings.GlobalizePath(resPath);
        if (System.IO.File.Exists(globalPath))
        {
            var img = new Image();
            if (img.Load(globalPath) == Error.Ok)
            {
                return img;
            }
        }

        var fallback = Image.CreateEmpty(64, 64, false, Image.Format.Rgba8);
        fallback.Fill(fallbackColor);
        return fallback;
    }
}
