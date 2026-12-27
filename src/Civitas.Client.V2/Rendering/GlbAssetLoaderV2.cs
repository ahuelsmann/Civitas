using Godot;

namespace Civitas.Client.V2.Rendering;

internal readonly record struct GlbCalibrationV2(
    float TargetHeight,
    float Metallic,
    float Roughness,
    float BrightnessLift = 1.14f,
    float SaturationBoost = 1.16f,
    bool GenerateLods = true);

internal static class GlbAssetLoaderV2
{
    public static readonly GlbCalibrationV2 OrganicDefault = new(1.0f, Metallic: 0.0f, Roughness: 0.84f, BrightnessLift: 1.15f, SaturationBoost: 1.16f, GenerateLods: true);
    public static readonly GlbCalibrationV2 BrightWoolCalibration = new(1.0f, Metallic: 0.0f, Roughness: 0.88f, BrightnessLift: 1.24f, SaturationBoost: 1.08f, GenerateLods: true);

    private static Shader? _heroStylizedShader;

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

            Transform3D normXform = Transform3D.Identity.Scaled(new Vector3(scale, scale, scale))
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

    private static ShaderMaterial CalibrateMaterial(Material? source, GlbCalibrationV2 calibration)
    {
        _heroStylizedShader ??= GD.Load<Shader>("res://Shaders/stylized_hero_b2.gdshader");
        var mat = new ShaderMaterial { Shader = _heroStylizedShader };

        mat.SetShaderParameter("roughness_val", calibration.Roughness);
        mat.SetShaderParameter("metallic_val", calibration.Metallic);
        mat.SetShaderParameter("brightness_lift", calibration.BrightnessLift);
        mat.SetShaderParameter("saturation_boost", calibration.SaturationBoost);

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
            mat.SetShaderParameter("albedo_tint", new Color(0.76f, 0.72f, 0.66f));
            mat.SetShaderParameter("has_albedo_tex", false);
        }

        return mat;
    }
}
