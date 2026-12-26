using Godot;

namespace Civitas.Client;

/// <summary>Owns reduced meshes for shared woodland and native CC0 PBR scenery models. The mesh library owns the originals.</summary>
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

    private static readonly (string Name, int NearMaxTris, int MediumTargetTris, int FarMaxTris)[] NativePbrModels =
    [
        ("cc0_style4_nordic_pine", 700, 300, 100),
        ("cc0_style4_mossy_boulder", 700, 300, 100),
        ("trellis_nordic_stag", 1800, 600, 180),
        ("trellis_nordic_wolf", 1600, 550, 160),
        ("trellis_nordic_bear", 2000, 650, 180),
        ("trellis_nordic_cattle", 1800, 600, 180),
        ("trellis_nordic_sheep", 1800, 600, 180),
        ("trellis_nordic_iron_ore", 2200, 750, 220),
        ("trellis_nordic_wheat", 2200, 700, 200),
    ];

    private sealed record MeshLevels(Mesh Near, ArrayMesh Medium, ArrayMesh Far);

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
                PrepareModel(model, pair.ShadedMesh, capNearToBudget: false, nearMaxTris: 0, mediumTargetTris: 0, farMaxTris: 0);
            }
        }

        foreach ((string model, int nearMax, int mediumTarget, int farMax) in NativePbrModels)
        {
            if (PropGlbMeshLibrary.TryGetNativePbrVariant(model, out Mesh nativeMesh))
            {
                PrepareModel(model, nativeMesh, capNearToBudget: true, nearMax, mediumTarget, farMax);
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

        Mesh target = detail switch
        {
            Detail.Medium => levels.Medium,
            Detail.Far => levels.Far,
            _ => levels.Near,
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

    private void PrepareModel(
        string modelName,
        Mesh original,
        bool capNearToBudget,
        int nearMaxTris,
        int mediumTargetTris,
        int farMaxTris)
    {
        int surfaceCount = original.GetSurfaceCount();
        if (surfaceCount <= 0 || _levelsByMeshId.ContainsKey(original.GetInstanceId()))
        {
            return;
        }

        if (original is ArrayMesh originalArrayMesh)
        {
            for (int s = 0; s < surfaceCount; s++)
            {
                if (originalArrayMesh.SurfaceGetPrimitiveType(s) != Mesh.PrimitiveType.Triangles)
                {
                    return;
                }
            }
        }

        var indexedMesh = new ArrayMesh();
        int sourceTris = 0;
        var surfaceMaterials = new Material?[surfaceCount];
        for (int s = 0; s < surfaceCount; s++)
        {
            surfaceMaterials[s] = original.SurfaceGetMaterial(s);
            using var tool = new SurfaceTool();
            tool.CreateFrom(original, s);
            tool.Index();
            Godot.Collections.Array arrays = tool.CommitToArrays();
            int[] idx = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            sourceTris += idx.Length / 3;
            indexedMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            if (surfaceMaterials[s] is { } mat)
            {
                indexedMesh.SurfaceSetMaterial(s, mat);
            }
        }

        using ArrayMesh indexedOwned = indexedMesh;
        using ImporterMesh importer = ImporterMesh.FromMesh(indexedOwned);
        float normalMergeAngle = capNearToBudget && sourceTris > 20000 ? 180.0f : 60.0f;
        importer.GenerateLods(normalMergeAngle, 0.0f, new Godot.Collections.Array());

        bool anyLods = false;
        for (int s = 0; s < surfaceCount; s++)
        {
            if (importer.GetSurfaceLodCount(s) > 0)
            {
                anyLods = true;
                break;
            }
        }

        if (!anyLods)
        {
            return;
        }

        Mesh nearMesh = original;
        int nearTris = sourceTris;
        if (capNearToBudget && sourceTris > nearMaxTris)
        {
            nearMesh = BuildMultiSurfaceLodVariant(importer, surfaceMaterials, nearMaxTris, preferUnderBudget: true, out nearTris);
        }

        ArrayMesh mediumMesh = capNearToBudget
            ? BuildMultiSurfaceLodVariant(importer, surfaceMaterials, mediumTargetTris, preferUnderBudget: false, out int medTris)
            : BuildIndexedLodVariant(importer, surfaceMaterials, useCoarsest: false, out medTris);

        ArrayMesh farMesh = capNearToBudget
            ? BuildMultiSurfaceLodVariant(importer, surfaceMaterials, farMaxTris, preferUnderBudget: true, out int farTris)
            : BuildIndexedLodVariant(importer, surfaceMaterials, useCoarsest: true, out farTris);

        var levels = new MeshLevels(nearMesh, mediumMesh, farMesh);
        _levelsByMeshId[original.GetInstanceId()] = levels;
        _levelsByMeshId[nearMesh.GetInstanceId()] = levels;
        _levelsByMeshId[mediumMesh.GetInstanceId()] = levels;
        _levelsByMeshId[farMesh.GetInstanceId()] = levels;

        if (capNearToBudget)
        {
            GD.Print($"PlanetSceneryMeshLod: {modelName} LODs prepared (source={sourceTris} -> near={nearTris}, medium={medTris}, far={farTris} tris).");
        }
    }

    private ArrayMesh BuildIndexedLodVariant(
        ImporterMesh importer,
        Material?[] materials,
        bool useCoarsest,
        out int totalTris)
    {
        var variant = new ArrayMesh();
        totalTris = 0;
        for (int s = 0; s < materials.Length; s++)
        {
            Godot.Collections.Array arrays = importer.GetSurfaceArrays(s);
            int lodCount = importer.GetSurfaceLodCount(s);
            int[] indices = lodCount > 0
                ? importer.GetSurfaceLodIndices(s, useCoarsest ? lodCount - 1 : 0)
                : arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            totalTris += indices.Length / 3;
            AddSurfaceVariant(variant, arrays, indices, materials[s]);
        }

        _ownedVariants.Add(variant);
        return variant;
    }

    private ArrayMesh BuildMultiSurfaceLodVariant(
        ImporterMesh importer,
        Material?[] materials,
        int targetTotalTris,
        bool preferUnderBudget,
        out int totalTris)
    {
        int surfaceCount = materials.Length;
        var sourceCounts = new int[surfaceCount];
        int totalSource = 0;
        for (int s = 0; s < surfaceCount; s++)
        {
            Godot.Collections.Array baseArrays = importer.GetSurfaceArrays(s);
            sourceCounts[s] = baseArrays[(int)Mesh.ArrayType.Index].AsInt32Array().Length / 3;
            totalSource += sourceCounts[s];
        }

        var variant = new ArrayMesh();
        totalTris = 0;
        for (int s = 0; s < surfaceCount; s++)
        {
            Godot.Collections.Array arrays = importer.GetSurfaceArrays(s);
            int lodCount = importer.GetSurfaceLodCount(s);
            int surfaceBudget = Math.Max(12, (int)MathF.Round(targetTotalTris * (sourceCounts[s] / (float)Math.Max(1, totalSource))));
            int[] bestIndices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            int bestTris = bestIndices.Length / 3;

            if (lodCount > 0)
            {
                int bestDiff = int.MaxValue;
                bool foundUnder = false;
                for (int l = 0; l < lodCount; l++)
                {
                    int[] cand = importer.GetSurfaceLodIndices(s, l);
                    int candTris = cand.Length / 3;
                    if (candTris <= 0)
                    {
                        continue;
                    }

                    if (preferUnderBudget)
                    {
                        if (candTris <= surfaceBudget)
                        {
                            if (!foundUnder || candTris > bestTris)
                            {
                                foundUnder = true;
                                bestIndices = cand;
                                bestTris = candTris;
                            }
                        }
                        else if (!foundUnder && candTris < bestTris)
                        {
                            bestIndices = cand;
                            bestTris = candTris;
                        }
                    }
                    else
                    {
                        int diff = Math.Abs(candTris - surfaceBudget);
                        if (diff < bestDiff)
                        {
                            bestDiff = diff;
                            bestIndices = cand;
                            bestTris = candTris;
                        }
                    }
                }
            }

            totalTris += bestTris;
            AddSurfaceVariant(variant, arrays, bestIndices, materials[s]);
        }

        _ownedVariants.Add(variant);
        return variant;
    }

    private static void AddSurfaceVariant(ArrayMesh variant, Godot.Collections.Array arrays, int[] indices, Material? material)
    {
        Godot.Collections.Array variantArrays = arrays.Duplicate();
        variantArrays[(int)Mesh.ArrayType.Index] = indices;
        int surfaceIdx = variant.GetSurfaceCount();
        variant.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, variantArrays);
        if (material is not null)
        {
            variant.SurfaceSetMaterial(surfaceIdx, material);
        }
    }
}
