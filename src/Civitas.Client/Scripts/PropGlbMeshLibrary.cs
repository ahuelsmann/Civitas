using Godot;

namespace Civitas.Client;

/// <summary>
/// Loads the sculpted Stone Age &amp; Antiquity multi-variant <c>.glb</c> packs under
/// <c>res://assets/models/props/</c>, extracts each named variant mesh, bakes per-surface
/// <see cref="PropPbrLayer"/> indices into <c>UV2.x</c> + material albedo into vertex colors,
/// and caches merged shaded + emissive <see cref="ArrayMesh"/> pairs for GPU <see cref="MultiMesh"/>
/// instancing and static entity placement.
/// </summary>
internal static class PropGlbMeshLibrary
{
    internal readonly record struct PropMeshPair(ArrayMesh ShadedMesh, ArrayMesh? EmissiveMesh);

    private static readonly string[] PackPaths =
    [
        "res://assets/models/props/stoneage_trees.glb",
        "res://assets/models/props/stoneage_desert.glb",
        "res://assets/models/props/stoneage_highlands.glb",
        "res://assets/models/props/stoneage_antiquity_sites.glb",
        "res://assets/models/props/stoneage_wildlife.glb",
    ];

    private static readonly string[] NativePbrPackPaths =
    [
        "res://assets/models/props/cc0_style4_nordic_pine.glb",
        "res://assets/models/props/cc0_style4_mossy_boulder.glb",
    ];

    private static readonly object LoadLock = new();
    private static readonly Dictionary<string, PropMeshPair> Variants = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Mesh> NativePbrVariants = new(StringComparer.Ordinal);
    private static bool _loaded;

    public static int LoadedVariantCount
    {
        get
        {
            EnsureLoaded();
            lock (LoadLock)
            {
                return Variants.Count;
            }
        }
    }

    public static bool TryGetVariant(string variantName, out PropMeshPair pair)
    {
        EnsureLoaded();
        lock (LoadLock)
        {
            return Variants.TryGetValue(variantName, out pair);
        }
    }

    public static bool TryGetNativePbrVariant(string variantName, out Mesh mesh)
    {
        EnsureLoaded();
        lock (LoadLock)
        {
            if (NativePbrVariants.TryGetValue(variantName, out Mesh? found) && found is not null)
            {
                mesh = found;
                return true;
            }
        }

        mesh = null!;
        return false;
    }

    public static bool AppendVariantToSurfaces(
        SurfaceTool shaded,
        SurfaceTool? emissive,
        string variantName,
        Vector3 worldPos,
        float yawRadians,
        float scale,
        Color? shadedTint = null,
        Color? emissiveTint = null)
    {
        ArgumentNullException.ThrowIfNull(shaded);
        if (!TryGetVariant(variantName, out PropMeshPair pair))
        {
            return false;
        }

        Basis posBasis = Basis.Identity.Rotated(Vector3.Up, yawRadians).Scaled(new Vector3(scale, scale, scale));
        Basis normBasis = Basis.Identity.Rotated(Vector3.Up, yawRadians);

        if (pair.ShadedMesh.GetSurfaceCount() > 0)
        {
            AppendMeshSurface(pair.ShadedMesh, 0, shaded, posBasis, normBasis, worldPos, shadedTint ?? Colors.White, includeUvAndTangent: true);
        }

        if (emissive is not null && pair.EmissiveMesh is { } emMesh && emMesh.GetSurfaceCount() > 0)
        {
            AppendMeshSurface(emMesh, 0, emissive, posBasis, normBasis, worldPos, emissiveTint ?? Colors.White, includeUvAndTangent: false);
        }

        return true;
    }

    private static void AppendMeshSurface(
        ArrayMesh source,
        int surfaceIndex,
        SurfaceTool target,
        Basis posBasis,
        Basis normBasis,
        Vector3 offset,
        Color tint,
        bool includeUvAndTangent)
    {
        Godot.Collections.Array arrays = source.SurfaceGetArrays(surfaceIndex);
        if (arrays.Count <= (int)Mesh.ArrayType.Vertex)
        {
            return;
        }

        Vector3[] positions = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Vector3[] normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        Vector2[] uvs = includeUvAndTangent ? arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array() : [];
        Vector2[] uv2s = includeUvAndTangent ? arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array() : [];
        float[] tangents = includeUvAndTangent ? arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array() : [];
        Color[] colors = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        int[] indices = arrays.Count > (int)Mesh.ArrayType.Index
            ? arrays[(int)Mesh.ArrayType.Index].AsInt32Array()
            : [];

        bool hasNormals = normals.Length == positions.Length;
        bool hasUvs = includeUvAndTangent && uvs.Length == positions.Length;
        bool hasUv2s = includeUvAndTangent && uv2s.Length == positions.Length;
        bool hasTangents = includeUvAndTangent && tangents.Length == positions.Length * 4;
        bool hasColors = colors.Length == positions.Length;

        int count = indices.Length > 0 ? indices.Length : positions.Length;
        for (int i = 0; i < count; i++)
        {
            int vi = indices.Length > 0 ? indices[i] : i;
            if ((uint)vi >= (uint)positions.Length)
            {
                continue;
            }

            Vector3 n = hasNormals ? (normBasis * normals[vi]).Normalized() : Vector3.Up;
            target.SetNormal(n);
            if (includeUvAndTangent)
            {
                target.SetUV(hasUvs ? uvs[vi] : Vector2.Zero);
                target.SetUV2(hasUv2s ? uv2s[vi] : Vector2.Zero);
                if (hasTangents)
                {
                    int tBase = vi * 4;
                    Vector3 tDir = (normBasis * new Vector3(tangents[tBase], tangents[tBase + 1], tangents[tBase + 2])).Normalized();
                    target.SetTangent(new Plane(tDir.X, tDir.Y, tDir.Z, tangents[tBase + 3]));
                }
                else
                {
                    target.SetTangent(new Plane(1.0f, 0.0f, 0.0f, 1.0f));
                }
            }

            Color c = (hasColors ? colors[vi] : Colors.White) * tint;
            target.SetColor(c);
            target.AddVertex((posBasis * positions[vi]) + offset);
        }
    }

    public static void EnsureLoaded()
    {
        lock (LoadLock)
        {
            if (_loaded)
            {
                return;
            }

            _loaded = true;
            foreach (string path in PackPaths)
            {
                LoadPack(path, nativePbr: false);
            }

            foreach (string path in NativePbrPackPaths)
            {
                LoadPack(path, nativePbr: true);
            }

            GD.Print($"PropGlbMeshLibrary: Loaded {Variants.Count} sculpted Stone Age & Antiquity prop variants from {PackPaths.Length} GLB packs and {NativePbrVariants.Count} native CC0 PBR GLB variants.");
        }
    }

    public static void DisposeAll()
    {
        lock (LoadLock)
        {
            foreach (PropMeshPair pair in Variants.Values)
            {
                pair.ShadedMesh.Dispose();
                pair.EmissiveMesh?.Dispose();
            }

            foreach (Mesh nativeMesh in NativePbrVariants.Values)
            {
                nativeMesh.Dispose();
            }

            Variants.Clear();
            NativePbrVariants.Clear();
            _loaded = false;
        }
    }

    private static void LoadPack(string resourcePath, bool nativePbr)
    {
        Node? root = null;
        try
        {
            if (ResourceLoader.Exists(resourcePath))
            {
                PackedScene? packed = ResourceLoader.Load<PackedScene>(resourcePath);
                root = packed?.Instantiate();
            }

            if (root is null)
            {
                using var doc = new GltfDocument();
                using var state = new GltfState();
                string globalPath = ProjectSettings.GlobalizePath(resourcePath);
                Error err;
                if (File.Exists(globalPath))
                {
                    err = doc.AppendFromFile(globalPath, state);
                }
                else if (Godot.FileAccess.FileExists(resourcePath))
                {
                    byte[] bytes = Godot.FileAccess.GetFileAsBytes(resourcePath);
                    err = doc.AppendFromBuffer(bytes, string.Empty, state);
                }
                else
                {
                    GD.PushWarning($"PropGlbMeshLibrary: Pack not found at '{resourcePath}'.");
                    return;
                }

                if (err != Error.Ok)
                {
                    GD.PushWarning($"PropGlbMeshLibrary: Failed to parse '{resourcePath}' ({err}).");
                    return;
                }

                root = doc.GenerateScene(state);
            }

            if (root is null)
            {
                return;
            }

            if (nativePbr)
            {
                ExtractNativePbrVariants(root);
            }
            else
            {
                ExtractMeshVariants(root);
            }
        }
        finally
        {
            root?.Free();
        }
    }

    private static void ExtractNativePbrVariants(Node node)
    {
        if (node is MeshInstance3D meshInstance &&
            meshInstance.Mesh is not null &&
            meshInstance.Mesh.GetSurfaceCount() > 0 &&
            !string.IsNullOrWhiteSpace(meshInstance.Name))
        {
            string key = meshInstance.Name.ToString();
            Mesh mesh = meshInstance.Mesh;
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                if (mesh.SurfaceGetMaterial(s) is BaseMaterial3D baseMat)
                {
                    baseMat.VertexColorUseAsAlbedo = true;
                }
            }

            NativePbrVariants[key] = mesh;
        }

        foreach (Node child in node.GetChildren())
        {
            ExtractNativePbrVariants(child);
        }
    }

    private static void ExtractMeshVariants(Node node)
    {
        if (node is MeshInstance3D meshInstance &&
            meshInstance.Mesh is not null &&
            meshInstance.Mesh.GetSurfaceCount() > 0 &&
            !string.IsNullOrWhiteSpace(meshInstance.Name))
        {
            string key = meshInstance.Name.ToString();
            PropMeshPair pair = ConvertMeshToMergedPair(meshInstance.Mesh);
            Variants[key] = pair;
        }

        foreach (Node child in node.GetChildren())
        {
            ExtractMeshVariants(child);
        }
    }

    private static PropMeshPair ConvertMeshToMergedPair(Mesh source)
    {
        using var shadedTool = new SurfaceTool();
        shadedTool.Begin(Mesh.PrimitiveType.Triangles);
        bool hasShaded = false;

        using var emissiveTool = new SurfaceTool();
        emissiveTool.Begin(Mesh.PrimitiveType.Triangles);
        bool hasEmissive = false;

        int surfaceCount = source.GetSurfaceCount();
        for (int s = 0; s < surfaceCount; s++)
        {
            Godot.Collections.Array arrays = source.SurfaceGetArrays(s);
            if (arrays.Count <= (int)Mesh.ArrayType.Index)
            {
                continue;
            }

            Vector3[] positions = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            Vector3[] normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            Vector2[] uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            float[] tangents = arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
            int[] indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            if (positions.Length == 0 || indices.Length == 0)
            {
                continue;
            }

            Material? mat = source.SurfaceGetMaterial(s);
            bool isEmissive = mat is BaseMaterial3D { EmissionEnabled: true };
            Color vertColor = Colors.White;
            PropPbrLayer layer = PropPbrLayer.GraniteRock;

            if (mat is BaseMaterial3D baseMat)
            {
                vertColor = isEmissive ? baseMat.Emission : baseMat.AlbedoColor;
                layer = ResolvePropLayer(baseMat.ResourceName ?? string.Empty);
            }

            SurfaceTool target = isEmissive ? emissiveTool : shadedTool;
            if (isEmissive)
            {
                hasEmissive = true;
            }
            else
            {
                hasShaded = true;
            }

            bool hasNormals = normals.Length == positions.Length;
            bool hasUvs = uvs.Length == positions.Length;
            bool hasTangents = tangents.Length == positions.Length * 4;
            var uv2 = new Vector2((float)(int)layer, hasUvs ? 1.0f : 0.0f);

            for (int i = 0; i < indices.Length; i++)
            {
                int vi = indices[i];
                if ((uint)vi >= (uint)positions.Length)
                {
                    continue;
                }

                target.SetNormal(hasNormals ? normals[vi] : Vector3.Up);
                target.SetUV(hasUvs ? uvs[vi] : Vector2.Zero);
                target.SetUV2(uv2);
                if (hasTangents)
                {
                    int tBase = vi * 4;
                    target.SetTangent(new Plane(tangents[tBase], tangents[tBase + 1], tangents[tBase + 2], tangents[tBase + 3]));
                }
                else
                {
                    target.SetTangent(new Plane(1.0f, 0.0f, 0.0f, 1.0f));
                }

                target.SetColor(vertColor);
                target.AddVertex(positions[vi]);
            }
        }

        ArrayMesh shadedMesh = hasShaded ? shadedTool.Commit() : new ArrayMesh();
        ArrayMesh? emissiveMesh = hasEmissive ? emissiveTool.Commit() : null;
        return new PropMeshPair(shadedMesh, emissiveMesh);
    }

    private static PropPbrLayer ResolvePropLayer(string materialName)
    {
        if (materialName.Contains("sandstone", StringComparison.OrdinalIgnoreCase))
        {
            return PropPbrLayer.RedSandstone;
        }

        if (materialName.Contains("bark", StringComparison.OrdinalIgnoreCase))
        {
            return PropPbrLayer.TreeBark;
        }

        if (materialName.Contains("foliage", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("pine", StringComparison.OrdinalIgnoreCase))
        {
            return PropPbrLayer.LushFoliage;
        }

        if (materialName.Contains("thatch", StringComparison.OrdinalIgnoreCase))
        {
            return PropPbrLayer.ThatchStraw;
        }

        if (materialName.Contains("wood", StringComparison.OrdinalIgnoreCase))
        {
            return PropPbrLayer.WeatheredWood;
        }

        if (materialName.Contains("limestone", StringComparison.OrdinalIgnoreCase))
        {
            return PropPbrLayer.AntiqueLimestone;
        }

        if (materialName.Contains("moss", StringComparison.OrdinalIgnoreCase))
        {
            return PropPbrLayer.MossyBoulder;
        }

        if (materialName.Contains("soil", StringComparison.OrdinalIgnoreCase))
        {
            return PropPbrLayer.FertileSoil;
        }

        return PropPbrLayer.GraniteRock;
    }
}
