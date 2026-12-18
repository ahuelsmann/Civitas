using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds crossed alpha-cutout 3D foliage and wildflower sprite cards using crisp RGBA textures
/// under <c>res://assets/textures/foliage/</c>, eliminating low-poly pyramid/cube flowers and tufts.
/// </summary>
internal static class FoliageCardFactory
{
    public const int GrassTuftLayer = 0;
    public const int WildflowerLayer = 1;
    public const int FernFrondLayer = 2;
    public const int DesertScrubLayer = 3;

    private static readonly string[] CardPaths =
    [
        "res://assets/textures/foliage/grass_tuft_card.png",
        "res://assets/textures/foliage/wildflower_card.png",
        "res://assets/textures/foliage/fern_frond_card.png",
        "res://assets/textures/foliage/desert_scrub_card.png",
    ];

    private const string FoliageCardShaderSource = """
        shader_type spatial;
        render_mode cull_disabled, depth_prepass_alpha, specular_schlick_ggx;

        uniform float zoom_scale = 1.0;
        uniform sampler2DArray foliage_card_arr : source_color, filter_linear_mipmap_anisotropic, repeat_disable;

        varying vec4 v_color;
        varying vec2 v_uv;
        varying vec2 v_uv2;

        void vertex()
        {
            float sway_w = clamp(1.0 - UV.y, 0.0, 1.0);
            vec3 world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            float t = mod(TIME, 3600.0);
            float breeze = sin(t * 1.85 + world_pos.x * 2.3 + world_pos.z * 1.7) * 0.018 * sway_w;
            VERTEX = (VERTEX + vec3(breeze, 0.0, breeze * 0.6)) * zoom_scale;

            v_color = COLOR;
            v_uv = UV;
            v_uv2 = UV2;
        }

        void fragment()
        {
            float layer = clamp(round(v_uv2.x), 0.0, 3.0);
            vec4 tex = texture(foliage_card_arr, vec3(v_uv, layer));
            if (tex.a < 0.42)
            {
                discard;
            }

            vec3 tex_lin = OUTPUT_IS_SRGB ? pow(max(tex.rgb, vec3(0.0)), vec3(2.2)) : tex.rgb;
            vec3 tint_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            vec3 albedo_lin = clamp(tex_lin * tint_lin * 1.12, vec3(0.015), vec3(0.92));
            ALBEDO = OUTPUT_IS_SRGB ? pow(albedo_lin, vec3(1.0 / 2.2)) : albedo_lin;
            ROUGHNESS = 0.84;
            METALLIC = 0.0;
            SPECULAR = 0.12;
        }
        """;

    private static readonly object CacheLock = new();
    private static Texture2DArray? _cachedArray;
    private static Shader? _sharedShader;
    private static readonly Dictionary<(int Layer, int WidthMm, int HeightMm), ArrayMesh> CachedMeshes = [];

    public static ShaderMaterial CreateMaterial()
    {
        _sharedShader ??= new Shader { Code = FoliageCardShaderSource };
        var mat = new ShaderMaterial { Shader = _sharedShader };
        mat.SetShaderParameter("foliage_card_arr", GetCardTextureArray());
        mat.SetShaderParameter("zoom_scale", 1.0f);
        return mat;
    }

    public static ArrayMesh GetCrossedCardMesh(int cardLayer, float width, float height)
    {
        var key = (cardLayer, (int)MathF.Round(width * 1000.0f), (int)MathF.Round(height * 1000.0f));
        lock (CacheLock)
        {
            if (CachedMeshes.TryGetValue(key, out ArrayMesh? existing))
            {
                return existing;
            }

            ArrayMesh mesh = BuildCrossedCardMesh(cardLayer, width, height);
            CachedMeshes[key] = mesh;
            return mesh;
        }
    }

    public static void DisposeAll()
    {
        lock (CacheLock)
        {
            foreach (ArrayMesh mesh in CachedMeshes.Values)
            {
                mesh.Dispose();
            }

            CachedMeshes.Clear();
            _cachedArray?.Dispose();
            _cachedArray = null;
            _sharedShader?.Dispose();
            _sharedShader = null;
        }
    }

    private static Texture2DArray GetCardTextureArray()
    {
        lock (CacheLock)
        {
            if (_cachedArray is not null)
            {
                return _cachedArray;
            }

            var transientImages = new List<Image>(CardPaths.Length);
            var images = new Godot.Collections.Array<Image>();
            try
            {
                foreach (string path in CardPaths)
                {
                    Image img = LoadCardImage(path);
                    transientImages.Add(img);
                    images.Add(img);
                }

                var texArr = new Texture2DArray();
                Error err = texArr.CreateFromImages(images);
                if (err != Error.Ok)
                {
                    GD.PushWarning($"FoliageCardFactory: Failed to build Texture2DArray ({err}).");
                }

                _cachedArray = texArr;
                return texArr;
            }
            finally
            {
                foreach (Image img in transientImages)
                {
                    img.Dispose();
                }
            }
        }
    }

    private static Image LoadCardImage(string resourcePath)
    {
        Image? img = null;
        if (ResourceLoader.Exists(resourcePath) &&
            ResourceLoader.Load<Texture2D>(resourcePath) is { } resTex &&
            resTex.GetImage() is { } resImg &&
            !resImg.IsEmpty())
        {
            img = (Image)resImg.Duplicate();
        }
        else if (File.Exists(ProjectSettings.GlobalizePath(resourcePath)))
        {
            img = Image.LoadFromFile(ProjectSettings.GlobalizePath(resourcePath));
        }
        else if (Godot.FileAccess.FileExists(resourcePath))
        {
            img = new Image();
            if (img.LoadPngFromBuffer(Godot.FileAccess.GetFileAsBytes(resourcePath)) != Error.Ok)
            {
                img.Dispose();
                img = null;
            }
        }

        if (img is null || img.IsEmpty())
        {
            img = Image.CreateEmpty(256, 256, false, Image.Format.Rgba8);
            img.Fill(new Color(0.28f, 0.54f, 0.24f, 1.0f));
        }

        if (img.GetWidth() != 256 || img.GetHeight() != 256)
        {
            img.Resize(256, 256, Image.Interpolation.Bilinear);
        }

        if (img.GetFormat() != Image.Format.Rgba8)
        {
            img.Convert(Image.Format.Rgba8);
        }

        img.GenerateMipmaps();
        return img;
    }

    private static ArrayMesh BuildCrossedCardMesh(int cardLayer, float width, float height)
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        var uv2 = new Vector2(cardLayer, 1.0f);
        float hw = width * 0.5f;
        const int planes = 3;
        const float yBot = -0.018f;
        float yTop = height;

        for (int i = 0; i < planes; i++)
        {
            float ang = i * (MathF.PI / planes);
            float cx = MathF.Cos(ang);
            float cz = MathF.Sin(ang);
            float nx = -cz;
            float nz = cx;

            // Slight outward tilt per plane so cards read lush even from steep overhead camera
            float tilt = 0.032f;
            var b0 = new Vector3(-cx * hw, yBot, -cz * hw);
            var b1 = new Vector3(cx * hw, yBot, cz * hw);
            var t1 = new Vector3((cx * hw) + (nx * tilt), yTop, (cz * hw) + (nz * tilt));
            var t0 = new Vector3((-cx * hw) + (nx * tilt), yTop, (-cz * hw) + (nz * tilt));
            Vector3 normal = new Vector3(nx, 0.45f, nz).Normalized();

            void Emit(Vector3 p, Vector2 uv)
            {
                surf.SetNormal(normal);
                surf.SetUV(uv);
                surf.SetUV2(uv2);
                surf.SetColor(Colors.White);
                surf.AddVertex(p);
            }

            Emit(b0, new Vector2(0.0f, 1.0f));
            Emit(b1, new Vector2(1.0f, 1.0f));
            Emit(t1, new Vector2(1.0f, 0.0f));

            Emit(b0, new Vector2(0.0f, 1.0f));
            Emit(t1, new Vector2(1.0f, 0.0f));
            Emit(t0, new Vector2(0.0f, 0.0f));
        }

        return surf.Commit();
    }
}
