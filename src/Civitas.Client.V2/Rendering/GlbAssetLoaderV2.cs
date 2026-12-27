using Godot;

namespace Civitas.Client.V2.Rendering;

internal readonly record struct GlbCalibrationV2(
    float TargetHeight,
    float Metallic,
    float Roughness,
    float BrightnessLift = 1.04f,
    float SaturationBoost = 1.05f,
    bool GenerateLods = true,
    Color? ShadowFillTint = null);

internal readonly record struct MegaKitLoadOptionsV2(
    float TargetHeight,
    bool ForceAlphaScissor = false,
    bool WhiteBarkBirch = false,
    bool GenerateLods = true,
    Material? OverrideMaterial = null);

internal static class GlbAssetLoaderV2
{
    public static readonly GlbCalibrationV2 HeroB2Default = new(1.0f, Metallic: 0.0f, Roughness: 0.85f, BrightnessLift: 1.04f, SaturationBoost: 1.05f, GenerateLods: true);
    public static readonly GlbCalibrationV2 HeroChildB2 = new(
        1.0f,
        Metallic: 0.0f,
        Roughness: 0.84f,
        BrightnessLift: 1.12f,
        SaturationBoost: 1.06f,
        GenerateLods: true,
        ShadowFillTint: new Color(0.68f, 0.62f, 0.56f));
    public static readonly GlbCalibrationV2 GatheringHallB2 = new(
        1.0f,
        Metallic: 0.0f,
        Roughness: 0.85f,
        BrightnessLift: 1.34f,
        SaturationBoost: 1.04f,
        GenerateLods: true,
        ShadowFillTint: new Color(0.88f, 0.82f, 0.72f));
    public static readonly GlbCalibrationV2 ExoBiolumB2 = new(
        1.0f,
        Metallic: 0.0f,
        Roughness: 0.72f,
        BrightnessLift: 1.24f,
        SaturationBoost: 1.22f,
        GenerateLods: true,
        ShadowFillTint: new Color(0.28f, 0.82f, 0.92f));
    public static readonly GlbCalibrationV2 ColonyDomeB2 = new(
        1.0f,
        Metallic: 0.0f,
        Roughness: 0.62f,
        BrightnessLift: 1.08f,
        SaturationBoost: 1.04f,
        GenerateLods: true,
        ShadowFillTint: new Color(0.56f, 0.64f, 0.76f));
    public static readonly GlbCalibrationV2 BrightWoolB2 = new(1.0f, Metallic: 0.0f, Roughness: 0.85f, BrightnessLift: 1.08f, SaturationBoost: 1.02f, GenerateLods: true);
    public static readonly GlbCalibrationV2 SunlitStoneB2 = new(
        1.0f,
        Metallic: 0.0f,
        Roughness: 0.86f,
        BrightnessLift: 1.06f,
        SaturationBoost: 1.02f,
        GenerateLods: true,
        ShadowFillTint: new Color(0.64f, 0.63f, 0.59f));
    public static readonly GlbCalibrationV2 ResourceSunlitB2 = new(
        1.0f,
        Metallic: 0.0f,
        Roughness: 0.80f,
        BrightnessLift: 1.26f,
        SaturationBoost: 1.16f,
        GenerateLods: true,
        ShadowFillTint: new Color(0.86f, 0.80f, 0.66f));
    public static readonly GlbCalibrationV2 ResourceOreB2 = new(
        1.0f,
        Metallic: 0.14f,
        Roughness: 0.66f,
        BrightnessLift: 1.52f,
        SaturationBoost: 1.18f,
        GenerateLods: true,
        ShadowFillTint: new Color(0.96f, 0.88f, 0.72f));

    private static readonly Dictionary<string, ImageTexture> TextureCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, StandardMaterial3D> MegaKitMaterialCache = new(StringComparer.OrdinalIgnoreCase);
    private static Shader? _heroStylizedShader;
    private static (Texture2DArray Albedos, Texture2DArray Normals)? _biomeArraysCache;

    public static (Texture2DArray Albedos, Texture2DArray Normals) LoadBiomeTextureArrays(int layerSize = 1024)
    {
        if (_biomeArraysCache is { } cached)
        {
            return cached;
        }

        // 0=Grass, 1=Plains, 2=Desert, 3=Snow, 4=Dirt, 5=Cliff, 6=Mars, 7=Lunar, 8=ExoBiolum
        (string albedoPath, string normalPath, string fallbackAlbedo, Color fallbackTint)[] layers =
        [
            ("res://assets/textures_b2/b2_grass_albedo.png",      "res://assets/textures_b2/b2_grass_normal.png",      "res://assets/textures_b2/b2_grass_albedo.png", Colors.White),
            ("res://assets/textures_b2/b2_plains_albedo.png",     "res://assets/textures_b2/b2_plains_normal.png",     "res://assets/textures_b2/b2_grass_albedo.png", new Color(1.12f, 1.04f, 0.78f)),
            ("res://assets/textures_b2/b2_desert_albedo.png",     "res://assets/textures_b2/b2_desert_normal.png",     "res://assets/textures_b2/b2_dirt_albedo.png",  new Color(1.26f, 1.12f, 0.82f)),
            ("res://assets/textures_b2/b2_snow_albedo.png",       "res://assets/textures_b2/b2_snow_normal.png",       "res://assets/textures_b2/b2_dirt_albedo.png",  new Color(1.55f, 1.62f, 1.70f)),
            ("res://assets/textures_b2/b2_dirt_albedo.png",       "res://assets/textures_b2/b2_dirt_normal.png",       "res://assets/textures_b2/b2_dirt_albedo.png",  Colors.White),
            ("res://assets/textures_b2/b2_cliff_albedo.png",      "res://assets/textures_b2/b2_cliff_normal.png",      "res://assets/textures_b2/b2_cliff_albedo.png", Colors.White),
            ("res://assets/textures_b2/b2_mars_albedo.png",       "res://assets/textures_b2/b2_mars_normal.png",       "res://assets/textures_b2/b2_desert_albedo.png", new Color(1.18f, 0.68f, 0.48f)),
            ("res://assets/textures_b2/b2_lunar_albedo.png",      "res://assets/textures_b2/b2_lunar_normal.png",      "res://assets/textures_b2/b2_cliff_albedo.png",  new Color(0.95f, 0.96f, 1.00f)),
            ("res://assets/textures_b2/b2_exo_biolum_albedo.png", "res://assets/textures_b2/b2_exo_biolum_normal.png", "res://assets/textures_b2/b2_grass_albedo.png",  new Color(0.35f, 0.88f, 0.96f)),
        ];

        var albedoImages = new Godot.Collections.Array<Image>();
        var normalImages = new Godot.Collections.Array<Image>();

        foreach ((string albedoPath, string normalPath, string fallbackAlbedo, Color fallbackTint) in layers)
        {
            Image albedoImg = LoadLayerImage(albedoPath, fallbackAlbedo, fallbackTint, layerSize, isNormal: false);
            Image normalImg = LoadLayerImage(normalPath, "res://assets/textures_b2/b2_grass_normal.png", Colors.White, layerSize, isNormal: true);
            albedoImages.Add(albedoImg);
            normalImages.Add(normalImg);
        }

        var albedoArr = new Texture2DArray();
        _ = albedoArr.CreateFromImages(albedoImages);

        var normalArr = new Texture2DArray();
        _ = normalArr.CreateFromImages(normalImages);

        _biomeArraysCache = (albedoArr, normalArr);
        return _biomeArraysCache.Value;
    }

    private static Image LoadLayerImage(string primaryRes, string fallbackRes, Color fallbackTint, int size, bool isNormal)
    {
        string primaryGlobal = ProjectSettings.GlobalizePath(primaryRes);
        bool usedFallback = false;
        string pathToLoad = primaryGlobal;
        if (!System.IO.File.Exists(pathToLoad))
        {
            usedFallback = true;
            pathToLoad = ProjectSettings.GlobalizePath(fallbackRes);
        }

        var img = new Image();
        if (!System.IO.File.Exists(pathToLoad) || img.Load(pathToLoad) != Error.Ok)
        {
            img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
            img.Fill(isNormal ? new Color(0.5f, 0.5f, 1.0f, 1.0f) : new Color(0.6f, 0.7f, 0.5f, 1.0f));
        }
        else
        {
            if (img.GetFormat() != Image.Format.Rgba8)
            {
                img.Convert(Image.Format.Rgba8);
            }

            if (img.GetWidth() != size || img.GetHeight() != size)
            {
                img.Resize(size, size, Image.Interpolation.Bilinear);
            }

            if (usedFallback && !isNormal && fallbackTint != Colors.White)
            {
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        Color c = img.GetPixel(x, y);
                        img.SetPixel(x, y, new Color(
                            Mathf.Clamp(c.R * fallbackTint.R, 0f, 1f),
                            Mathf.Clamp(c.G * fallbackTint.G, 0f, 1f),
                            Mathf.Clamp(c.B * fallbackTint.B, 0f, 1f),
                            1f));
                    }
                }
            }
        }

        _ = img.GenerateMipmaps();
        _ = img.Compress(Image.CompressMode.S3Tc);
        return img;
    }

    public static ImageTexture? LoadTexture2D(string resPath, int maxSize = 1024)
    {
        string cacheKey = $"{resPath}|{maxSize}";
        if (TextureCache.TryGetValue(cacheKey, out ImageTexture? cached))
        {
            return cached;
        }

        string globalPath = ProjectSettings.GlobalizePath(resPath);
        if (!System.IO.File.Exists(globalPath))
        {
            GD.PushWarning($"GlbAssetLoaderV2: Missing texture '{resPath}' ({globalPath})");
            return null;
        }

        var img = new Image();
        Error err = img.Load(globalPath);
        if (err != Error.Ok)
        {
            GD.PushWarning($"GlbAssetLoaderV2: Failed to load texture '{resPath}' ({err})");
            return null;
        }

        if (maxSize > 0 && (img.GetWidth() > maxSize || img.GetHeight() > maxSize))
        {
            float scale = maxSize / (float)Math.Max(img.GetWidth(), img.GetHeight());
            int newW = Math.Max(4, (int)MathF.Round(img.GetWidth() * scale));
            int newH = Math.Max(4, (int)MathF.Round(img.GetHeight() * scale));
            img.Resize(newW, newH, Image.Interpolation.Bilinear);
        }

        _ = img.GenerateMipmaps();
        _ = img.Compress(Image.CompressMode.S3Tc);
        ImageTexture tex = ImageTexture.CreateFromImage(img);
        TextureCache[cacheKey] = tex;
        return tex;
    }

    public static ArrayMesh? LoadCalibratedMesh(string resPath, GlbCalibrationV2 calibration)
    {
        return LoadGltfNormalized(
            resPath,
            calibration.TargetHeight,
            calibration.GenerateLods,
            (srcMat, _) => CalibrateHeroMaterial(srcMat, calibration));
    }

    public static ArrayMesh? LoadMegaKitMesh(string resPath, MegaKitLoadOptionsV2 options)
    {
        return LoadGltfNormalized(
            resPath,
            options.TargetHeight,
            options.GenerateLods,
            (srcMat, _) => options.OverrideMaterial ?? CalibrateMegaKitMaterial(srcMat, options));
    }

    private static ArrayMesh? LoadGltfNormalized(
        string resPath,
        float targetHeight,
        bool generateLods,
        Func<Material?, int, Material> materialFactory)
    {
        string globalPath = ProjectSettings.GlobalizePath(resPath);
        if (!System.IO.File.Exists(globalPath))
        {
            GD.PushWarning($"GlbAssetLoaderV2: Missing glTF/GLB '{resPath}' ({globalPath})");
            return null;
        }

        var doc = new GltfDocument();
        var state = new GltfState();
        Error err = doc.AppendFromFile(globalPath, state);
        if (err != Error.Ok)
        {
            doc.Dispose();
            state.Dispose();
            GD.PushWarning($"GlbAssetLoaderV2: Failed to parse '{resPath}' ({err})");
            return null;
        }

        Node? sceneRoot = doc.GenerateScene(state);
        doc.Dispose();
        state.Dispose();
        if (sceneRoot is null)
        {
            return null;
        }

        try
        {
            var collected = new List<(Mesh Mesh, Transform3D Transform)>();
            CollectMeshes(sceneRoot, Transform3D.Identity, collected);
            if (collected.Count == 0)
            {
                return null;
            }

            Aabb bounds = ComputeCombinedAabb(collected);
            float rawHeight = MathF.Max(bounds.Size.Y, 0.001f);
            float scale = targetHeight / rawHeight;
            Vector3 pivotOffset = new(
                -(bounds.Position.X + (bounds.Size.X * 0.5f)),
                -bounds.Position.Y,
                -(bounds.Position.Z + (bounds.Size.Z * 0.5f)));

            Transform3D normXform = Transform3D.Identity.Scaled(new Vector3(scale, scale, scale))
                * new Transform3D(Basis.Identity, pivotOffset);

            var importer = new ImporterMesh();
            int surfaceIdx = 0;
            foreach ((Mesh srcMesh, Transform3D meshXform) in collected)
            {
                Transform3D combinedXform = normXform * meshXform;
                int surfaceCount = srcMesh.GetSurfaceCount();
                for (int s = 0; s < surfaceCount; s++)
                {
                    Godot.Collections.Array arrays = srcMesh.SurfaceGetArrays(s);
                    TransformVertexArrays(arrays, combinedXform);

                    Material? srcMat = srcMesh.SurfaceGetMaterial(s);
                    Material calibratedMat = materialFactory(srcMat, surfaceIdx++);
                    importer.AddSurface(Mesh.PrimitiveType.Triangles, arrays, null, null, calibratedMat);
                }
            }

            if (generateLods)
            {
                importer.GenerateLods(60.0f, 25.0f, []);
            }

            return importer.GetMesh();
        }
        finally
        {
            sceneRoot.Free();
        }
    }

    private static void CollectMeshes(Node node, Transform3D parentTransform, List<(Mesh, Transform3D)> output)
    {
        Transform3D current = node is Node3D n3d ? parentTransform * n3d.Transform : parentTransform;
        if (node is MeshInstance3D mi && mi.Mesh is not null)
        {
            output.Add((mi.Mesh, current));
        }

        foreach (Node child in node.GetChildren())
        {
            CollectMeshes(child, current, output);
        }
    }

    private static Aabb ComputeCombinedAabb(List<(Mesh Mesh, Transform3D Transform)> items)
    {
        bool initialized = false;
        Aabb combined = default;

        foreach ((Mesh mesh, Transform3D xform) in items)
        {
            Aabb local = mesh.GetAabb();
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = xform * local.GetEndpoint(c);
                if (!initialized)
                {
                    combined = new Aabb(corner, Vector3.Zero);
                    initialized = true;
                }
                else
                {
                    combined = combined.Expand(corner);
                }
            }
        }

        return combined;
    }

    private static void TransformVertexArrays(Godot.Collections.Array arrays, Transform3D xform)
    {
        Vector3[] verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        for (int i = 0; i < verts.Length; i++)
        {
            verts[i] = xform * verts[i];
        }

        arrays[(int)Mesh.ArrayType.Vertex] = verts;

        Variant normalVar = arrays[(int)Mesh.ArrayType.Normal];
        if (normalVar.VariantType == Variant.Type.PackedVector3Array)
        {
            Vector3[] normals = normalVar.AsVector3Array();
            Basis normalBasis = xform.Basis.Inverse().Transposed();
            for (int i = 0; i < normals.Length; i++)
            {
                normals[i] = (normalBasis * normals[i]).Normalized();
            }

            arrays[(int)Mesh.ArrayType.Normal] = normals;
        }
    }

    private static ShaderMaterial CalibrateHeroMaterial(Material? source, GlbCalibrationV2 calibration)
    {
        _heroStylizedShader ??= GD.Load<Shader>("res://Shaders/stylized_hero_b2.gdshader");
        var mat = new ShaderMaterial { Shader = _heroStylizedShader };

        mat.SetShaderParameter("roughness_val", calibration.Roughness);
        mat.SetShaderParameter("metallic_val", calibration.Metallic);
        mat.SetShaderParameter("brightness_lift", calibration.BrightnessLift);
        mat.SetShaderParameter("saturation_boost", calibration.SaturationBoost);
        if (calibration.ShadowFillTint is Color shadowTint)
        {
            mat.SetShaderParameter("sky_shadow_tint", shadowTint);
        }

        if (source is StandardMaterial3D std)
        {
            mat.SetShaderParameter("albedo_tint", std.AlbedoColor);
            if (std.AlbedoTexture is not null)
            {
                mat.SetShaderParameter("albedo_tex", std.AlbedoTexture);
                mat.SetShaderParameter("has_albedo_tex", true);
            }
            else
            {
                mat.SetShaderParameter("has_albedo_tex", false);
            }
        }
        else
        {
            mat.SetShaderParameter("albedo_tint", Colors.White);
            mat.SetShaderParameter("has_albedo_tex", false);
        }

        return mat;
    }

    private static StandardMaterial3D CalibrateMegaKitMaterial(Material? source, MegaKitLoadOptionsV2 options)
    {
        string matName = source is StandardMaterial3D srcStd ? (srcStd.ResourceName ?? string.Empty) : string.Empty;
        string cacheKey = $"{matName}|{options.ForceAlphaScissor}|{options.WhiteBarkBirch}";
        if (!string.IsNullOrEmpty(matName) && MegaKitMaterialCache.TryGetValue(cacheKey, out StandardMaterial3D? cached))
        {
            return cached;
        }

        bool isBark = matName.Contains("Bark", StringComparison.OrdinalIgnoreCase);
        bool isFoliage = !isBark && (
            options.ForceAlphaScissor ||
            matName.Contains("Leaf", StringComparison.OrdinalIgnoreCase) ||
            matName.Contains("Leaves", StringComparison.OrdinalIgnoreCase) ||
            matName.Contains("Flower", StringComparison.OrdinalIgnoreCase) ||
            matName.Contains("Grass", StringComparison.OrdinalIgnoreCase) ||
            (source is StandardMaterial3D s0 && s0.Transparency != BaseMaterial3D.TransparencyEnum.Disabled));

        var mat = new StandardMaterial3D
        {
            ResourceName = matName,
            Metallic = 0.0f,
            Roughness = 0.85f,
            DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };

        // Share deduplicated 512px-capped S3TC-compressed textures across all 23 MegaKit glTFs
        (string? albedoRes, string? normalRes) = ResolveSharedMegaKitTextures(matName);
        if (albedoRes is not null)
        {
            mat.AlbedoTexture = LoadTexture2D(albedoRes, maxSize: 512);
        }
        else if (source is StandardMaterial3D srcFallback)
        {
            mat.AlbedoTexture = srcFallback.AlbedoTexture;
        }

        if (normalRes is not null)
        {
            ImageTexture? nrm = LoadTexture2D(normalRes, maxSize: 512);
            if (nrm is not null)
            {
                mat.NormalEnabled = true;
                mat.NormalTexture = nrm;
            }
        }

        if (isFoliage)
        {
            mat.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
            mat.AlphaScissorThreshold = 0.45f;
            mat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            mat.AlbedoColor = new Color(1.04f, 1.05f, 0.98f);
        }
        else if (isBark)
        {
            mat.Transparency = BaseMaterial3D.TransparencyEnum.Disabled;
            mat.CullMode = BaseMaterial3D.CullModeEnum.Back;
            if (options.WhiteBarkBirch)
            {
                mat.AlbedoTexture = null;
                mat.AlbedoColor = new Color(0.91f, 0.89f, 0.84f);
            }
            else
            {
                mat.AlbedoColor = new Color(1.0f, 0.98f, 0.95f);
            }
        }
        else
        {
            mat.Transparency = BaseMaterial3D.TransparencyEnum.Disabled;
            mat.CullMode = BaseMaterial3D.CullModeEnum.Back;
            mat.AlbedoColor = Colors.White;
        }

        if (!string.IsNullOrEmpty(matName))
        {
            MegaKitMaterialCache[cacheKey] = mat;
        }

        return mat;
    }

    private static (string? AlbedoRes, string? NormalRes) ResolveSharedMegaKitTextures(string matName)
    {
        return matName switch
        {
            "Bark_NormalTree" => ("res://assets/megakit/Bark_NormalTree.png", "res://assets/megakit/Bark_NormalTree_Normal.png"),
            "Leaves_Pine" => ("res://assets/megakit/Leaf_Pine_C.png", null),
            "Leaves_NormalTree" => ("res://assets/megakit/Leaves_NormalTree_C.png", null),
            // Use lush summer green leaves for Nordic bushes instead of crimson autumn foliage
            "Leaves_TwistedTree" => ("res://assets/megakit/Leaves_NormalTree_C.png", null),
            "Leaves" => ("res://assets/megakit/Leaves.png", null),
            "Flowers" => ("res://assets/megakit/Flowers.png", null),
            "Grass" => ("res://assets/megakit/Grass.png", null),
            "Mushrooms" => ("res://assets/megakit/Mushrooms.png", null),
            "Rocks" => ("res://assets/megakit/Rocks_Diffuse.png", null),
            "PathRocks" => ("res://assets/megakit/PathRocks_Diffuse.png", null),
            _ => (null, null),
        };
    }
}
