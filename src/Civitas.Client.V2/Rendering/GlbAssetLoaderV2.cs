using Godot;

namespace Civitas.Client.V2.Rendering;

internal readonly record struct GlbCalibrationV2(
    float TargetHeight,
    float Metallic,
    float Roughness,
    bool GenerateLods = true);

internal static class GlbAssetLoaderV2
{
    public static readonly GlbCalibrationV2 OrganicDefault = new(1.0f, Metallic: 0.0f, Roughness: 0.86f, GenerateLods: true);
    public static readonly GlbCalibrationV2 IronOreCalibration = new(1.0f, Metallic: 0.22f, Roughness: 0.70f, GenerateLods: true);

    public static ArrayMesh? LoadCalibratedMesh(string resPath, GlbCalibrationV2 calibration)
    {
        string globalPath = ProjectSettings.GlobalizePath(resPath);
        if (!System.IO.File.Exists(globalPath))
        {
            GD.PushWarning($"GlbAssetLoaderV2: Missing GLB '{resPath}' ({globalPath})");
            return null;
        }

        var doc = new GltfDocument();
        var state = new GltfState();
        Error err = doc.AppendFromFile(globalPath, state);
        if (err != Error.Ok)
        {
            GD.PushWarning($"GlbAssetLoaderV2: Failed to parse '{resPath}' ({err})");
            return null;
        }

        Node? sceneRoot = doc.GenerateScene(state);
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
            float scale = calibration.TargetHeight / rawHeight;
            Vector3 pivotOffset = new(
                -(bounds.Position.X + (bounds.Size.X * 0.5f)),
                -bounds.Position.Y,
                -(bounds.Position.Z + (bounds.Size.Z * 0.5f)));

            var normXform = Transform3D.Identity.Scaled(new Vector3(scale, scale, scale))
                * new Transform3D(Basis.Identity, pivotOffset);

            var importer = new ImporterMesh();
            foreach ((Mesh srcMesh, Transform3D meshXform) in collected)
            {
                Transform3D combinedXform = normXform * meshXform;
                int surfaceCount = srcMesh.GetSurfaceCount();
                for (int s = 0; s < surfaceCount; s++)
                {
                    Godot.Collections.Array arrays = srcMesh.SurfaceGetArrays(s);
                    TransformVertexArrays(arrays, combinedXform);

                    Material? srcMat = srcMesh.SurfaceGetMaterial(s);
                    Material calibratedMat = CalibrateMaterial(srcMat, calibration);
                    importer.AddSurface(Mesh.PrimitiveType.Triangles, arrays, null, null, calibratedMat);
                }
            }

            if (calibration.GenerateLods)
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

    private static StandardMaterial3D CalibrateMaterial(Material? source, GlbCalibrationV2 calibration)
    {
        if (source is StandardMaterial3D std)
        {
            var copy = (StandardMaterial3D)std.Duplicate();
            copy.Metallic = calibration.Metallic;
            copy.Roughness = calibration.Roughness;
            copy.MetallicTexture = null;
            copy.RoughnessTexture = null;
            copy.SpecularMode = BaseMaterial3D.SpecularModeEnum.SchlickGgx;
            copy.DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley;
            copy.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
            return copy;
        }

        return new StandardMaterial3D
        {
            AlbedoColor = new Color(0.55f, 0.52f, 0.48f),
            Metallic = calibration.Metallic,
            Roughness = calibration.Roughness,
        };
    }
}
