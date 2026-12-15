using Civitas.Application.Presentation;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Generates, caches, and disposes GPU PBR textures (<c>Albedo</c>, <c>Normal</c>, and glTF-packed
/// <c>AO/Roughness/Metallic</c> ORM maps), triplanar/UV-safe materials, and grounding contact shadow
/// discs for all 9 GLB models, 6 planetary unit types, 3 space unit types, and 4 Turkish miniatures.
/// </summary>
internal static class UnitPbrMaterialLibrary
{
    public const int TextureSize = UnitPbrTextureSynthesizer.DefaultTextureSize;
    private const int ShadowTextureSize = 64;

    internal sealed record UnitGpuTextureSet(
        ImageTexture Albedo,
        ImageTexture Normal,
        ImageTexture Orm);

    private static readonly object BufferLock = new();
    private static readonly object ResourceLock = new();

    private const string VertexEmissiveShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        uniform float emission_energy = 1.45;

        varying vec4 v_color;

        void vertex()
        {
            v_color = COLOR;
        }

        void fragment()
        {
            vec3 col = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = col;
            ROUGHNESS = 0.28;
            METALLIC = 0.08;
            EMISSION = col * emission_energy;
        }
        """;

    private static IReadOnlyList<UnitPbrTextureData>? _textureBuffers;
    private static readonly Dictionary<UnitMaterialClass, UnitGpuTextureSet> TextureSets = new();
    private static readonly Dictionary<(UnitMaterialClass Class, int ScaleKey), StandardMaterial3D> SurfaceMaterials = new();
    private static readonly Dictionary<int, ShaderMaterial> EmissiveMaterials = new();
    private static Shader? _emissiveShader;
    private static readonly List<Material> GlbMaterialCache = [];
    private static ImageTexture? _contactShadowTexture;
    private static StandardMaterial3D? _contactShadowMaterial;
    private static ArrayMesh? _contactShadowDiscMesh;

    /// <summary>
    /// Precomputes pure-C# procedural unit PBR byte buffers off-thread so main-thread GPU upload
    /// performs zero CPU synthesis work.
    /// </summary>
    public static Task PrewarmTextureBuffersAsync(CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _textureBuffers) is not null)
        {
            return Task.CompletedTask;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() => _ = EnsureTextureBuffers(cancellationToken), cancellationToken);
    }

    public static UnitGpuTextureSet GetTextureSet(UnitMaterialClass materialClass)
    {
        lock (ResourceLock)
        {
            if (TextureSets.TryGetValue(materialClass, out UnitGpuTextureSet? cached))
            {
                return cached;
            }

            IReadOnlyList<UnitPbrTextureData> buffers = EnsureTextureBuffers(CancellationToken.None);
            UnitPbrTextureData data = buffers[(int)materialClass];

            ImageTexture? albedo = null;
            ImageTexture? normal = null;
            ImageTexture? orm = null;
            try
            {
                albedo = CreateMipmappedTexture(data.Size, Image.Format.Rgb8, data.AlbedoRgb.Span);
                normal = CreateMipmappedTexture(data.Size, Image.Format.Rgb8, data.NormalRgb.Span);
                orm = CreateMipmappedTexture(data.Size, Image.Format.Rgb8, data.OrmRgb.Span);

                var created = new UnitGpuTextureSet(albedo, normal, orm);
                TextureSets[materialClass] = created;
                return created;
            }
            catch
            {
                orm?.Dispose();
                normal?.Dispose();
                albedo?.Dispose();
                throw;
            }
        }
    }

    public static StandardMaterial3D GetSurfaceMaterial(UnitMaterialClass materialClass, float uvScale = 2.8f)
    {
        int scaleKey = (int)MathF.Round(uvScale * 100.0f);
        lock (ResourceLock)
        {
            if (SurfaceMaterials.TryGetValue((materialClass, scaleKey), out StandardMaterial3D? existing))
            {
                return existing;
            }

            UnitGpuTextureSet textures = GetTextureSet(materialClass);
            var material = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                VertexColorIsSrgb = true,
                AlbedoTexture = textures.Albedo,
                NormalEnabled = true,
                NormalTexture = textures.Normal,
                NormalScale = ResolveNormalScale(materialClass),
                Roughness = 1.0f,
                RoughnessTexture = textures.Orm,
                RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Green,
                Metallic = 1.0f,
                MetallicTexture = textures.Orm,
                MetallicTextureChannel = BaseMaterial3D.TextureChannel.Blue,
                AOEnabled = true,
                AOTexture = textures.Orm,
                AOTextureChannel = BaseMaterial3D.TextureChannel.Red,
                AOLightAffect = 0.55f,
                MetallicSpecular = ResolveSpecular(materialClass),
                Uv1Triplanar = true,
                Uv1WorldTriplanar = false,
                Uv1Scale = Vector3.One * uvScale,
                Uv1TriplanarSharpness = 6.0f,
            };

            SurfaceMaterials[(materialClass, scaleKey)] = material;
            return material;
        }
    }

    public static ShaderMaterial GetEmissiveMaterial(float emissionEnergy = 1.35f)
    {
        int key = (int)MathF.Round(emissionEnergy * 100.0f);
        lock (ResourceLock)
        {
            if (EmissiveMaterials.TryGetValue(key, out ShaderMaterial? existing))
            {
                return existing;
            }

            _emissiveShader ??= new Shader { Code = VertexEmissiveShaderSource };
            var material = new ShaderMaterial
            {
                Shader = _emissiveShader,
            };
            material.SetShaderParameter("emission_energy", emissionEnergy);
            EmissiveMaterials[key] = material;
            return material;
        }
    }

    public static bool TryEnhanceGlbMaterial(
        Material source,
        CivitasModelKind kind,
        bool meshHasUv,
        bool applyPainterlyGrading,
        out Material? enhanced)
    {
        if (source is not BaseMaterial3D baseMat)
        {
            enhanced = null;
            return false;
        }

        var clone = (BaseMaterial3D)baseMat.Duplicate(false);
        clone.ResourceName = baseMat.ResourceName;
        if (applyPainterlyGrading)
        {
            clone.AlbedoColor = clone.AlbedoTexture is not null
                ? new Color(
                    Math.Clamp(clone.AlbedoColor.R, 0.08f, 0.90f),
                    Math.Clamp(clone.AlbedoColor.G, 0.08f, 0.90f),
                    Math.Clamp(clone.AlbedoColor.B, 0.08f, 0.90f),
                    clone.AlbedoColor.A)
                : GradePbrAlbedo(clone.AlbedoColor);
        }

        if (clone.EmissionEnabled)
        {
            if (applyPainterlyGrading)
            {
                clone.Emission = GradePbrAlbedo(clone.Emission);
                clone.EmissionEnergyMultiplier = MathF.Min(clone.EmissionEnergyMultiplier, 1.45f);
            }

            clone.MetallicSpecular = MathF.Min(clone.MetallicSpecular, 0.24f);
            lock (ResourceLock)
            {
                GlbMaterialCache.Add(clone);
            }

            enhanced = clone;
            return true;
        }

        UnitMaterialClass? mappedClass = ResolveGlbMaterialClass(clone, kind);
        if (mappedClass is { } materialClass && clone is StandardMaterial3D std)
        {
            UnitGpuTextureSet textures = GetTextureSet(materialClass);
            if (std.AlbedoTexture is null)
            {
                std.AlbedoTexture = textures.Albedo;
            }

            if (std.NormalTexture is null)
            {
                std.NormalEnabled = true;
                std.NormalTexture = textures.Normal;
                std.NormalScale = ResolveNormalScale(materialClass) * 0.85f;
            }

            if (std.RoughnessTexture is null)
            {
                std.RoughnessTexture = textures.Orm;
                std.RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Green;
                std.Roughness = Math.Clamp(
                    std.Roughness > 0.05f ? MathF.Max(std.Roughness, 0.85f) : 0.95f,
                    0.55f,
                    1.0f);
            }

            if (std.MetallicTexture is null && std.Metallic > 0.10f)
            {
                std.MetallicTexture = textures.Orm;
                std.MetallicTextureChannel = BaseMaterial3D.TextureChannel.Blue;
                std.Metallic = Math.Clamp(MathF.Max(std.Metallic, 0.72f), 0.15f, 1.0f);
            }

            if (std.AOTexture is null)
            {
                std.AOEnabled = true;
                std.AOTexture = textures.Orm;
                std.AOTextureChannel = BaseMaterial3D.TextureChannel.Red;
                std.AOLightAffect = 0.45f;
            }

            if (!meshHasUv)
            {
                std.Uv1Triplanar = true;
                std.Uv1WorldTriplanar = false;
                std.Uv1Scale = Vector3.One * ResolveGlbTriplanarScale(kind, materialClass);
                std.Uv1TriplanarSharpness = 5.5f;
            }

            std.MetallicSpecular = ResolveSpecular(materialClass);
        }
        else if (clone is StandardMaterial3D fallbackStd)
        {
            fallbackStd.Roughness = fallbackStd.Metallic > 0.35f
                ? MathF.Max(fallbackStd.Roughness, 0.42f)
                : MathF.Max(fallbackStd.Roughness, 0.80f);
            fallbackStd.MetallicSpecular = MathF.Min(fallbackStd.MetallicSpecular, 0.18f);
        }

        lock (ResourceLock)
        {
            GlbMaterialCache.Add(clone);
        }

        enhanced = clone;
        return true;
    }

    public static MeshInstance3D CreateContactShadowNode(
        string name,
        float radius = 0.28f,
        float yOffset = 0.010f,
        Vector3? surfaceNormal = null)
    {
        EnsureContactShadowResources();
        Basis shadowBasis = Basis.Identity.Scaled(new Vector3(radius, 1.0f, radius));
        if (surfaceNormal is { } n && n.LengthSquared() > 1e-6f)
        {
            Vector3 up = n.Normalized();
            if (up.Y < 0.9995f)
            {
                Vector3 right = up.Cross(Vector3.Back).Normalized();
                Vector3 forward = right.Cross(up).Normalized();
                shadowBasis = new Basis(right * radius, up, forward * radius);
            }
        }

        return new MeshInstance3D
        {
            Name = name,
            Mesh = _contactShadowDiscMesh,
            MaterialOverride = _contactShadowMaterial,
            Transform = new Transform3D(shadowBasis, new Vector3(0.0f, yOffset, 0.0f)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    /// <summary>
    /// Releases all cached GPU textures, materials, and shadow meshes on shutdown.
    /// </summary>
    public static void DisposeAll()
    {
        lock (ResourceLock)
        {
            foreach (UnitGpuTextureSet set in TextureSets.Values)
            {
                set.Albedo.Dispose();
                set.Normal.Dispose();
                set.Orm.Dispose();
            }

            TextureSets.Clear();

            foreach (StandardMaterial3D mat in SurfaceMaterials.Values)
            {
                mat.Dispose();
            }

            SurfaceMaterials.Clear();

            foreach (ShaderMaterial mat in EmissiveMaterials.Values)
            {
                mat.Dispose();
            }

            EmissiveMaterials.Clear();
            _emissiveShader?.Dispose();
            _emissiveShader = null;

            foreach (Material mat in GlbMaterialCache)
            {
                mat.Dispose();
            }

            GlbMaterialCache.Clear();

            _contactShadowDiscMesh?.Dispose();
            _contactShadowDiscMesh = null;
            _contactShadowMaterial?.Dispose();
            _contactShadowMaterial = null;
            _contactShadowTexture?.Dispose();
            _contactShadowTexture = null;
        }
    }

    private static void EnsureContactShadowResources()
    {
        lock (ResourceLock)
        {
            if (_contactShadowDiscMesh is not null && _contactShadowMaterial is not null)
            {
                return;
            }

            var rgba = new byte[ShadowTextureSize * ShadowTextureSize * 4];
            for (int y = 0; y < ShadowTextureSize; y++)
            {
                float ny = (((y + 0.5f) / ShadowTextureSize) * 2.0f) - 1.0f;
                for (int x = 0; x < ShadowTextureSize; x++)
                {
                    float nx = (((x + 0.5f) / ShadowTextureSize) * 2.0f) - 1.0f;
                    float r = MathF.Sqrt((nx * nx) + (ny * ny));
                    float t = Math.Clamp(1.0f - r, 0.0f, 1.0f);
                    float alpha = t * t * (3.0f - (2.0f * t)) * 0.44f;

                    int idx = ((y * ShadowTextureSize) + x) * 4;
                    rgba[idx] = 10;
                    rgba[idx + 1] = 12;
                    rgba[idx + 2] = 18;
                    rgba[idx + 3] = (byte)Math.Clamp((int)MathF.Round(alpha * 255.0f), 0, 255);
                }
            }

            using Image img = Image.CreateFromData(ShadowTextureSize, ShadowTextureSize, false, Image.Format.Rgba8, rgba);
            img.GenerateMipmaps();
            _contactShadowTexture = ImageTexture.CreateFromImage(img);

            _contactShadowMaterial = new StandardMaterial3D
            {
                AlbedoTexture = _contactShadowTexture,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
                NoDepthTest = false,
            };

            using var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            AddShadowQuad(st);
            _contactShadowDiscMesh = st.Commit();
        }
    }

    private static void AddShadowQuad(SurfaceTool st)
    {
        var v0 = new Vector3(-1.0f, 0.0f, -1.0f);
        var v1 = new Vector3(1.0f, 0.0f, -1.0f);
        var v2 = new Vector3(1.0f, 0.0f, 1.0f);
        var v3 = new Vector3(-1.0f, 0.0f, 1.0f);

        st.SetNormal(Vector3.Up);
        st.SetUV(new Vector2(0.0f, 0.0f));
        st.AddVertex(v0);
        st.SetNormal(Vector3.Up);
        st.SetUV(new Vector2(1.0f, 0.0f));
        st.AddVertex(v1);
        st.SetNormal(Vector3.Up);
        st.SetUV(new Vector2(1.0f, 1.0f));
        st.AddVertex(v2);

        st.SetNormal(Vector3.Up);
        st.SetUV(new Vector2(0.0f, 0.0f));
        st.AddVertex(v0);
        st.SetNormal(Vector3.Up);
        st.SetUV(new Vector2(1.0f, 1.0f));
        st.AddVertex(v2);
        st.SetNormal(Vector3.Up);
        st.SetUV(new Vector2(0.0f, 1.0f));
        st.AddVertex(v3);
    }

    private static UnitMaterialClass? ResolveGlbMaterialClass(BaseMaterial3D mat, CivitasModelKind kind)
    {
        string name = mat.ResourceName ?? string.Empty;
        if (name.Contains("pine", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("foliage", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("snow", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("moss", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (name.Contains("wood", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("trunk", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("crate", StringComparison.OrdinalIgnoreCase))
        {
            return UnitMaterialClass.WeatheredWood;
        }

        if (name.Contains("cream", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("tent", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("canvas", StringComparison.OrdinalIgnoreCase))
        {
            return UnitMaterialClass.WovenCanvas;
        }

        if (name.Contains("gold", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("brass", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("horn", StringComparison.OrdinalIgnoreCase))
        {
            return UnitMaterialClass.BrushedBrass;
        }

        if (name.Contains("solar", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("stealth", StringComparison.OrdinalIgnoreCase))
        {
            return UnitMaterialClass.StealthComposite;
        }

        if (name.Contains("iron", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("silver", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("truss", StringComparison.OrdinalIgnoreCase))
        {
            return UnitMaterialClass.ForgedSteel;
        }

        if (name.Contains("hull", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("steel", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("shuttle", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("dish", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("heatshield", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("tank", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("barrier", StringComparison.OrdinalIgnoreCase))
        {
            return UnitMaterialClass.ArmoredHull;
        }

        if (name.Contains("ox_", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("cloth", StringComparison.OrdinalIgnoreCase))
        {
            return UnitMaterialClass.UniformCloth;
        }

        if (name.Contains("stone", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("slate", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("concrete", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("cobble", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("plaza", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("roof", StringComparison.OrdinalIgnoreCase))
        {
            return UnitMaterialClass.CarvedStone;
        }

        return kind switch
        {
            CivitasModelKind.SpaceProbe or CivitasModelKind.ColonyShip =>
                mat.Metallic > 0.55f ? UnitMaterialClass.BrushedBrass : UnitMaterialClass.ArmoredHull,
            CivitasModelKind.SettlerWagon =>
                mat.Metallic > 0.45f ? UnitMaterialClass.ForgedSteel : UnitMaterialClass.WeatheredWood,
            CivitasModelKind.BorderCrossing or CivitasModelKind.Spaceport =>
                mat.Metallic > 0.35f ? UnitMaterialClass.ArmoredHull : UnitMaterialClass.CarvedStone,
            CivitasModelKind.MountainPeak => UnitMaterialClass.CarvedStone,
            _ => null,
        };
    }

    private static float ResolveGlbTriplanarScale(CivitasModelKind kind, UnitMaterialClass materialClass) =>
        kind switch
        {
            CivitasModelKind.SpaceProbe or CivitasModelKind.ColonyShip => 3.4f,
            CivitasModelKind.SettlerWagon => materialClass == UnitMaterialClass.WovenCanvas ? 4.2f : 3.2f,
            CivitasModelKind.MountainPeak => 1.6f,
            _ => 2.6f,
        };

    private static float ResolveNormalScale(UnitMaterialClass materialClass) =>
        materialClass switch
        {
            UnitMaterialClass.ArmoredHull => 0.72f,
            UnitMaterialClass.StealthComposite => 0.68f,
            UnitMaterialClass.CarvedStone => 0.78f,
            UnitMaterialClass.WeatheredWood => 0.66f,
            UnitMaterialClass.WovenCanvas => 0.58f,
            UnitMaterialClass.UniformCloth => 0.52f,
            UnitMaterialClass.ForgedSteel => 0.50f,
            UnitMaterialClass.BrushedBrass => 0.44f,
            _ => 0.60f,
        };

    private static float ResolveSpecular(UnitMaterialClass materialClass) =>
        materialClass switch
        {
            UnitMaterialClass.BrushedBrass => 0.52f,
            UnitMaterialClass.ForgedSteel => 0.46f,
            UnitMaterialClass.ArmoredHull => 0.34f,
            UnitMaterialClass.StealthComposite => 0.28f,
            _ => 0.14f,
        };

    private static Color GradePbrAlbedo(Color c)
    {
        float avg = (c.R + c.G + c.B) / 3.0f;
        float r = Mathf.Lerp(avg, c.R, 0.86f);
        float g = Mathf.Lerp(avg, c.G, 0.86f);
        float b = Mathf.Lerp(avg, c.B, 0.86f);
        return new Color(
            Math.Clamp(r * 0.94f, 0.06f, 0.78f),
            Math.Clamp(g * 0.93f, 0.06f, 0.78f),
            Math.Clamp(b * 0.90f, 0.06f, 0.78f),
            c.A);
    }

    private static IReadOnlyList<UnitPbrTextureData> EnsureTextureBuffers(CancellationToken cancellationToken)
    {
        IReadOnlyList<UnitPbrTextureData>? existing = Volatile.Read(ref _textureBuffers);
        if (existing is not null)
        {
            return existing;
        }

        cancellationToken.ThrowIfCancellationRequested();
        lock (BufferLock)
        {
            if (_textureBuffers is not null)
            {
                return _textureBuffers;
            }

            IReadOnlyList<UnitPbrTextureData> created = UnitPbrTextureSynthesizer.GenerateAllClasses(TextureSize, cancellationToken);
            Volatile.Write(ref _textureBuffers, created);
            return created;
        }
    }

    private static ImageTexture CreateMipmappedTexture(int size, Image.Format format, ReadOnlySpan<byte> data)
    {
        using Image image = Image.CreateFromData(size, size, useMipmaps: false, format, data);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
