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
    private bool _disposed;

    public CivitasModelLibrary()
    {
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
    }

    private void PreloadAll()
    {
        foreach ((CivitasModelKind kind, string resourcePath) in ModelManifest)
        {
            Node3D? prototype = LoadGlbPrototype(resourcePath);
            if (prototype is not null)
            {
                if (IsPlanetaryModel(kind))
                {
                    ApplyPainterlyColorGrading(prototype);
                }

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

    private static void ApplyPainterlyColorGrading(Node node)
    {
        if (node is MeshInstance3D meshInstance)
        {
            if (meshInstance.MaterialOverride is not null &&
                TryGradeMaterial(meshInstance.MaterialOverride, out Material? gradedOverride))
            {
                meshInstance.MaterialOverride = gradedOverride;
            }

            if (meshInstance.Mesh is not null)
            {
                Mesh duplicatedMesh = (Mesh)meshInstance.Mesh.Duplicate(false);
                int surfaceCount = duplicatedMesh.GetSurfaceCount();
                for (int i = 0; i < surfaceCount; i++)
                {
                    Material? surfaceOverride = meshInstance.GetSurfaceOverrideMaterial(i);
                    if (surfaceOverride is not null &&
                        TryGradeMaterial(surfaceOverride, out Material? gradedSurfaceOverride))
                    {
                        meshInstance.SetSurfaceOverrideMaterial(i, gradedSurfaceOverride);
                    }

                    Material? mat = duplicatedMesh.SurfaceGetMaterial(i);
                    if (mat is not null && TryGradeMaterial(mat, out Material? gradedSurface))
                    {
                        duplicatedMesh.SurfaceSetMaterial(i, gradedSurface);
                    }
                }

                meshInstance.Mesh = duplicatedMesh;
            }
        }

        foreach (Node child in node.GetChildren())
        {
            ApplyPainterlyColorGrading(child);
        }
    }

    private static bool TryGradeMaterial(Material source, out Material? graded)
    {
        if (source is BaseMaterial3D baseMat)
        {
            var clone = (BaseMaterial3D)baseMat.Duplicate(false);
            clone.AlbedoColor = GradePbrAlbedo(clone.AlbedoColor);
            if (clone is StandardMaterial3D std)
            {
                std.Roughness = std.Metallic > 0.35f
                    ? MathF.Max(std.Roughness, 0.48f)
                    : MathF.Max(std.Roughness, 0.82f);
            }

            clone.MetallicSpecular = MathF.Min(clone.MetallicSpecular, 0.14f);
            if (clone.EmissionEnabled)
            {
                clone.Emission = GradePbrAlbedo(clone.Emission);
                clone.EmissionEnergyMultiplier = MathF.Min(clone.EmissionEnergyMultiplier, 1.45f);
            }

            graded = clone;
            return true;
        }

        graded = null;
        return false;
    }

    private static Color GradePbrAlbedo(Color c)
    {
        // Keep diffuse albedo within physically grounded PBR luminance (<= 0.78 sRGB)
        // and gently desaturate toward warm painterly harmony.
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
}
