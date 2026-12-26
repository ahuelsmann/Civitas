using Godot;

namespace Civitas.Client;

/// <summary>Owns reduced meshes for the five shared woodland models. The mesh library owns the originals.</summary>
internal sealed class PlanetSceneryMeshLod : IDisposable
{
    internal enum Detail
    {
        Original,
        Medium,
        Far,
    }

    private static readonly string[] WoodlandModels =
    [
        "jungle_umbrella_v1",
        "jungle_palm_v1",
        "jungle_kapok_v1",
        "oak_broad_v1",
        "birch_olive_v1",
    ];

    private sealed record MeshLevels(ArrayMesh Original, ArrayMesh Medium, ArrayMesh Far);

    private readonly Dictionary<ulong, MeshLevels> _levelsByMeshId = [];
    private readonly List<ArrayMesh> _ownedVariants = [];
    private bool _prepared;

    internal static Detail Resolve(Detail current, float orthoSize) => current switch
    {
        _ when orthoSize >= 100.0f => Detail.Far,
        Detail.Far when orthoSize > 90.0f => Detail.Far,
        _ when orthoSize >= 42.0f => Detail.Medium,
        Detail.Medium or Detail.Far when orthoSize > 36.0f => Detail.Medium,
        _ => Detail.Original,
    };

    internal void Prepare()
    {
        if (_prepared)
        {
            return;
        }

        _prepared = true;
        foreach (string model in WoodlandModels)
        {
            if (PropGlbMeshLibrary.TryGetVariant(model, out PropGlbMeshLibrary.PropMeshPair pair))
            {
                PrepareModel(pair.ShadedMesh);
            }
        }
    }

    internal void Apply(MultiMeshInstance3D batch, Detail detail)
    {
        if (batch.Multimesh is not { Mesh: { } current } multiMesh ||
            !_levelsByMeshId.TryGetValue(current.GetInstanceId(), out MeshLevels? levels))
        {
            return;
        }

        ArrayMesh target = detail switch
        {
            Detail.Medium => levels.Medium,
            Detail.Far => levels.Far,
            _ => levels.Original,
        };

        if (!ReferenceEquals(current, target))
        {
            multiMesh.Mesh = target;
        }
    }

    public void Dispose()
    {
        foreach (ArrayMesh variant in _ownedVariants)
        {
            variant.Dispose();
        }

        _ownedVariants.Clear();
        _levelsByMeshId.Clear();
    }

    private void PrepareModel(ArrayMesh original)
    {
        // The known shaded variants have one triangle surface. Leave other layouts untouched.
        if (original.GetSurfaceCount() != 1 ||
            original.SurfaceGetPrimitiveType(0) != Mesh.PrimitiveType.Triangles ||
            _levelsByMeshId.ContainsKey(original.GetInstanceId()))
        {
            return;
        }

        using var tool = new SurfaceTool();
        tool.CreateFrom(original, 0);
        tool.Index();
        using ArrayMesh indexed = tool.Commit();
        using ImporterMesh importer = ImporterMesh.FromMesh(indexed);
        importer.GenerateLods(60.0f, 0.0f, new Godot.Collections.Array());

        int levelCount = importer.GetSurfaceLodCount(0);
        if (levelCount == 0)
        {
            return;
        }

        Godot.Collections.Array arrays = importer.GetSurfaceArrays(0);
        Material? material = original.SurfaceGetMaterial(0);
        ArrayMesh medium = CreateVariant(arrays, importer.GetSurfaceLodIndices(0, 0), material);
        ArrayMesh far = levelCount == 1
            ? medium
            : CreateVariant(arrays, importer.GetSurfaceLodIndices(0, levelCount - 1), material);
        var levels = new MeshLevels(original, medium, far);
        _levelsByMeshId[original.GetInstanceId()] = levels;
        _levelsByMeshId[medium.GetInstanceId()] = levels;
        _levelsByMeshId[far.GetInstanceId()] = levels;
    }

    private ArrayMesh CreateVariant(Godot.Collections.Array arrays, int[] indices, Material? material)
    {
        Godot.Collections.Array variantArrays = arrays.Duplicate();
        variantArrays[(int)Mesh.ArrayType.Index] = indices;
        var variant = new ArrayMesh();
        variant.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, variantArrays);
        variant.SurfaceSetMaterial(0, material);
        _ownedVariants.Add(variant);
        return variant;
    }
}
