using Godot;

namespace Civitas.Client;

internal enum CivitasModelKind
{
    SettlerWagon = 0,
    PioneerCamp = 1,
    AncientCity = 2,
    BorderCrossing = 3,
    PineCluster = 4,
    MountainPeak = 5,
    Spaceport = 6,
    SpaceProbe = 7,
    ColonyShip = 8,
}

/// <summary>
/// Runtime glTF 2.0 (.glb) asset loader and prototype cache. Prefers Godot's imported <see cref="PackedScene"/>
/// in exported builds and falls back to <see cref="GltfDocument"/> + <see cref="GltfState"/> when loading
/// unimported .glb files directly from disk or resource bytes.
/// </summary>
internal sealed class CivitasModelLibrary : IDisposable
{
    private static readonly (CivitasModelKind Kind, string ResourcePath)[] ModelManifest =
    [
        (CivitasModelKind.SettlerWagon, "res://assets/models/settler_wagon.glb"),
        (CivitasModelKind.PioneerCamp, "res://assets/models/pioneer_camp.glb"),
        (CivitasModelKind.AncientCity, "res://assets/models/ancient_city.glb"),
        (CivitasModelKind.BorderCrossing, "res://assets/models/border_crossing.glb"),
        (CivitasModelKind.PineCluster, "res://assets/models/pine_cluster.glb"),
        (CivitasModelKind.MountainPeak, "res://assets/models/mountain_peak.glb"),
        (CivitasModelKind.Spaceport, "res://assets/models/spaceport.glb"),
        (CivitasModelKind.SpaceProbe, "res://assets/models/space_probe.glb"),
        (CivitasModelKind.ColonyShip, "res://assets/models/colony_ship.glb"),
    ];

    private readonly Dictionary<CivitasModelKind, Node3D> _prototypes = new();
    private readonly HashSet<CivitasModelKind> _enhancedKinds = [];
    private readonly List<Mesh> _duplicatedMeshes = [];
    private bool _disposed;

    public CivitasModelLibrary()
    {
        _ = UnitPbrMaterialLibrary.PrewarmTextureBuffersAsync();
        PreloadAll();
    }

    public int LoadedCount => _prototypes.Count;

    public static int TotalCount => ModelManifest.Length;

    public void EnsureLoaded()
    {
        if (!_disposed)
        {
            return;
        }

        _disposed = false;
        PreloadAll();
    }

    public bool HasModel(CivitasModelKind kind) => !_disposed && _prototypes.ContainsKey(kind);

    public Node3D? Instantiate(
        CivitasModelKind kind,
        string nodeName,
        Vector3 position,
        float yawRadians = 0.0f,
        float scale = 1.0f)
    {
        if (_disposed)
        {
            EnsureLoaded();
        }

        if (!_prototypes.TryGetValue(kind, out Node3D? prototype) || !GodotObject.IsInstanceValid(prototype))
        {
            return null;
        }

        if (_enhancedKinds.Add(kind))
        {
            ApplyPbrMaterialsAndGrading(prototype, kind, applyPainterlyGrading: IsPlanetaryModel(kind), _duplicatedMeshes);
        }

        if (prototype.Duplicate(0) is not Node3D instance)
        {
            return null;
        }

        instance.Name = nodeName;
        instance.Position = position;
        instance.Rotation = new Vector3(0.0f, yawRadians, 0.0f);
        instance.Scale = Vector3.One * scale;
        return instance;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (Node3D prototype in _prototypes.Values)
        {
            if (GodotObject.IsInstanceValid(prototype))
            {
                prototype.Free();
            }
        }

        _prototypes.Clear();
        _enhancedKinds.Clear();

        foreach (Mesh mesh in _duplicatedMeshes)
        {
            mesh.Dispose();
        }

        _duplicatedMeshes.Clear();
    }

    private void PreloadAll()
    {
        foreach ((CivitasModelKind kind, string resourcePath) in ModelManifest)
        {
            Node3D? prototype = LoadGlbPrototype(resourcePath);
            if (prototype is not null)
            {
                _prototypes[kind] = prototype;
            }
        }

        GD.Print($"CivitasModelLibrary: Loaded {LoadedCount}/{TotalCount} GLB models.");
    }

    private static Node3D? LoadGlbPrototype(string resourcePath)
    {
        // Prefer Godot's imported PackedScene when available (supports standalone exported builds).
        if (ResourceLoader.Exists(resourcePath))
        {
            PackedScene? packed = ResourceLoader.Load<PackedScene>(resourcePath);
            if (packed?.Instantiate() is Node packedInstance)
            {
                if (TryWrapRenderableRoot(packedInstance, out Node3D? wrappedPacked))
                {
                    return wrappedPacked;
                }

                packedInstance.Free();
            }
        }

        using var gltfDocument = new GltfDocument();
        using var gltfState = new GltfState();

        string globalPath = ProjectSettings.GlobalizePath(resourcePath);
        Error loadError;
        if (File.Exists(globalPath))
        {
            loadError = gltfDocument.AppendFromFile(globalPath, gltfState);
        }
        else if (Godot.FileAccess.FileExists(resourcePath))
        {
            byte[] glbBytes = Godot.FileAccess.GetFileAsBytes(resourcePath);
            loadError = gltfDocument.AppendFromBuffer(glbBytes, string.Empty, gltfState);
        }
        else
        {
            GD.PushWarning($"CivitasModelLibrary: Model file not found at '{resourcePath}' ('{globalPath}').");
            return null;
        }

        if (loadError != Error.Ok)
        {
            GD.PushWarning($"CivitasModelLibrary: Failed to parse GLB '{resourcePath}' ({loadError}).");
            return null;
        }

        Node? sceneRoot = gltfDocument.GenerateScene(gltfState);
        if (sceneRoot is null)
        {
            GD.PushWarning($"CivitasModelLibrary: GenerateScene returned null for '{resourcePath}'.");
            return null;
        }

        if (TryWrapRenderableRoot(sceneRoot, out Node3D? wrapped))
        {
            return wrapped;
        }

        GD.PushWarning($"CivitasModelLibrary: Model '{resourcePath}' contains no renderable mesh surfaces.");
        sceneRoot.Free();
        return null;
    }

    private static bool TryWrapRenderableRoot(Node root, out Node3D? root3D)
    {
        if (!ContainsRenderableMesh(root))
        {
            root3D = null;
            return false;
        }

        if (root is Node3D existing3D)
        {
            root3D = existing3D;
            return true;
        }

        var wrapper = new Node3D { Name = root.Name };
        wrapper.AddChild(root);
        root3D = wrapper;
        return true;
    }

    private static bool ContainsRenderableMesh(Node node)
    {
        if (node is MeshInstance3D meshInstance &&
            meshInstance.Mesh is not null &&
            meshInstance.Mesh.GetSurfaceCount() > 0)
        {
            return true;
        }

        foreach (Node child in node.GetChildren())
        {
            if (ContainsRenderableMesh(child))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPlanetaryModel(CivitasModelKind kind) => kind is
        CivitasModelKind.SettlerWagon or
        CivitasModelKind.PioneerCamp or
        CivitasModelKind.AncientCity or
        CivitasModelKind.BorderCrossing or
        CivitasModelKind.PineCluster or
        CivitasModelKind.MountainPeak;

    private static void ApplyPbrMaterialsAndGrading(
        Node node,
        CivitasModelKind kind,
        bool applyPainterlyGrading,
        List<Mesh> duplicatedMeshes)
    {
        if (node is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
        {
            Mesh duplicatedMesh = (Mesh)meshInstance.Mesh.Duplicate(false);
            duplicatedMeshes.Add(duplicatedMesh);
            Material? meshWideOverride = meshInstance.MaterialOverride;
            int surfaceCount = duplicatedMesh.GetSurfaceCount();
            bool migratedAllOverrides = meshWideOverride is not null;

            for (int i = 0; i < surfaceCount; i++)
            {
                bool hasUvAndTangents = SurfaceHasUvAndTangents(duplicatedMesh, i);
                Material? effectiveOverride = meshWideOverride ?? meshInstance.GetSurfaceOverrideMaterial(i);
                if (effectiveOverride is not null)
                {
                    if (UnitPbrMaterialLibrary.TryEnhanceGlbMaterial(
                        effectiveOverride,
                        kind,
                        hasUvAndTangents,
                        applyPainterlyGrading,
                        out Material? enhancedOverride))
                    {
                        meshInstance.SetSurfaceOverrideMaterial(i, enhancedOverride);
                    }
                    else if (meshWideOverride is not null)
                    {
                        migratedAllOverrides = false;
                    }
                }

                Material? mat = duplicatedMesh.SurfaceGetMaterial(i);
                if (mat is not null &&
                    UnitPbrMaterialLibrary.TryEnhanceGlbMaterial(
                        mat,
                        kind,
                        hasUvAndTangents,
                        applyPainterlyGrading,
                        out Material? enhancedSurface))
                {
                    duplicatedMesh.SurfaceSetMaterial(i, enhancedSurface);
                }
            }

            if (meshWideOverride is not null && migratedAllOverrides)
            {
                meshInstance.MaterialOverride = null;
            }

            meshInstance.Mesh = duplicatedMesh;
        }

        foreach (Node child in node.GetChildren())
        {
            ApplyPbrMaterialsAndGrading(child, kind, applyPainterlyGrading, duplicatedMeshes);
        }
    }

    private static bool SurfaceHasUvAndTangents(Mesh mesh, int surfaceIndex)
    {
        if (mesh is ArrayMesh arrayMesh)
        {
            const Mesh.ArrayFormat required = Mesh.ArrayFormat.FormatTexUV | Mesh.ArrayFormat.FormatTangent;
            return (arrayMesh.SurfaceGetFormat(surfaceIndex) & required) == required;
        }

        Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surfaceIndex);
        return arrays.Count > (int)Mesh.ArrayType.Tangent &&
               arrays[(int)Mesh.ArrayType.TexUV].VariantType != Variant.Type.Nil &&
               arrays[(int)Mesh.ArrayType.Tangent].VariantType != Variant.Type.Nil;
    }
}
