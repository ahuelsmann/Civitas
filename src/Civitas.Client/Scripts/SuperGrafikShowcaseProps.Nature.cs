using Godot;

namespace Civitas.Client;

/// <summary>
/// Nature scatter (<see cref="MultiMeshInstance3D"/> boulders, ferns, boreal spruce forest),
/// GLB scene loading &amp; PBR material re-shading, GPU particles, and deterministic RNG helpers.
/// </summary>
internal static partial class SuperGrafikShowcaseProps
{
    private static void PopulateMossyBoulders(Node3D root, ref uint rng)
    {
        Mesh? boulderMesh = ExtractFirstMeshFromGlb("res://assets/models/props/cc0_style4_mossy_boulder.glb");
        if (boulderMesh is null) return;

        var transforms = new List<Transform3D>();

        for (int i = 0; i < 42; i++)
        {
            float angle = -MathF.PI * 0.92f + (i / 41.0f) * MathF.PI * 0.88f;
            float dist = 7.4f + NextFloat(ref rng) * 7.8f;
            float x = MathF.Cos(angle) * dist * 1.15f;
            float z = MathF.Sin(angle) * dist * 0.95f - 1.2f;
            float y = SuperGrafikShowcaseTerrain.EvaluateHeight(x, z) - 0.12f;
            float scale = 1.6f + NextFloat(ref rng) * 2.8f;
            transforms.Add(CreatePropTransform(x, y, z, ref rng, scale, scale * (0.65f + NextFloat(ref rng) * 0.45f)));
        }

        Vector2[] heroCorners =
        [
            new(-6.8f, 4.2f), new(-5.4f, 5.8f), new(5.8f, 4.6f), new(7.4f, 5.2f),
            new(8.8f, -1.8f), new(-8.2f, -0.5f), new(-3.2f, 7.2f), new(3.6f, 7.8f),
            new(10.5f, 8.2f), new(-9.5f, 9.5f), new(0.8f, 12.2f), new(-5.2f, 11.4f),
        ];
        foreach (Vector2 c in heroCorners)
        {
            float y = SuperGrafikShowcaseTerrain.EvaluateHeight(c.X, c.Y) - 0.10f;
            float scale = 1.45f + NextFloat(ref rng) * 1.65f;
            transforms.Add(CreatePropTransform(c.X, y, c.Y, ref rng, scale, scale * 0.78f));
        }

        AddMultiMesh(root, "PolyHavenMossyBoulders", boulderMesh, transforms);
    }

    private static void PopulateTreeStumps(Node3D root, ref uint rng)
    {
        Vector2[] stumpCoords =
        [
            new(-6.2f, 2.2f), new(4.8f, 2.6f), new(9.5f, -3.5f),
        ];
        for (int i = 0; i < stumpCoords.Length; i++)
        {
            Vector2 p = stumpCoords[i];
            PlaceGlbProp(root, "res://assets/models/showcase/ph_tree_stump_01.glb", $"PolyHavenStump_{i}",
                new Vector3(p.X, 0.0f, p.Y), NextFloat(ref rng) * MathF.Tau, 0.68f + NextFloat(ref rng) * 0.25f,
                null, null, null);
        }
    }

    private static void PopulateForestFerns(Node3D root, ref uint rng)
    {
        Mesh? fernMesh = ExtractFirstMeshFromGlb("res://assets/models/showcase/ph_fern_02.glb");
        if (fernMesh is null) return;

        var transforms = new List<Transform3D>();
        for (int i = 0; i < 36; i++)
        {
            float a = NextFloat(ref rng) * MathF.Tau;
            float r = 5.4f + NextFloat(ref rng) * 10.5f;
            float x = MathF.Cos(a) * r;
            float z = MathF.Sin(a) * r;
            float y = SuperGrafikShowcaseTerrain.EvaluateHeight(x, z);
            if (y < SuperGrafikShowcaseTerrain.WaterLevel + 0.18f) continue;

            float scale = 1.15f + NextFloat(ref rng) * 0.90f;
            transforms.Add(CreatePropTransform(x, y - 0.03f, z, ref rng, scale, scale));
        }

        AddMultiMesh(root, "PolyHavenForestFerns", fernMesh, transforms, castShadow: false);
    }

    private static void PopulateBorealPineForest(Node3D root, Texture2D mossNormal, ref uint rng)
    {
        Mesh? pineMesh = ExtractFirstMeshFromGlb("res://assets/models/props/cc0_style4_nordic_pine.glb");
        if (pineMesh is null) return;

        // Upgrade pine bough material with dark Nordic spruce albedo + micro-normal detail
        for (int s = 0; s < pineMesh.GetSurfaceCount(); s++)
        {
            if (pineMesh.SurfaceGetMaterial(s) is StandardMaterial3D std)
            {
                var upgraded = (StandardMaterial3D)std.Duplicate();
                upgraded.AlbedoColor = new Color(0.56f, 0.70f, 0.58f);
                upgraded.Roughness = 0.90f;
                upgraded.Metallic = 0.0f;
                upgraded.NormalEnabled = true;
                upgraded.NormalTexture = mossNormal;
                upgraded.NormalScale = 0.85f;
                pineMesh.SurfaceSetMaterial(s, upgraded);
            }
        }

        var transforms = new List<Transform3D>();
        var colors = new List<Color>();

        for (int i = 0; i < 125; i++)
        {
            float x = (NextFloat(ref rng) * 2.0f - 1.0f) * 21.5f;
            float z = (NextFloat(ref rng) * 2.0f - 1.0f) * 21.5f;

            float campDist = MathF.Sqrt(x * x + (z - 0.4f) * (z - 0.4f));
            float stoneDist = MathF.Sqrt((x - 5.6f) * (x - 5.6f) + (z + 4.6f) * (z + 4.6f));
            float stagDist = MathF.Sqrt((x - 6.6f) * (x - 6.6f) + (z - 3.9f) * (z - 3.9f));
            float riverDist = MathF.Abs(z - SuperGrafikShowcaseTerrain.GetRiverCenterZ(x));
            float riverHalfW = SuperGrafikShowcaseTerrain.GetRiverHalfWidth(x) + 1.15f;
            if (campDist < 6.8f || stoneDist < 3.8f || stagDist < 2.6f || riverDist < riverHalfW) continue;

            // Keep both Hero and Valley Overview southern camera corridors unobstructed!
            if (x > -11.5f && x < 7.5f && z > 3.0f && z < 22.0f) continue;

            float y = SuperGrafikShowcaseTerrain.EvaluateHeight(x, z);
            if (y < SuperGrafikShowcaseTerrain.WaterLevel + 0.15f) continue;

            float scale = 4.8f + NextFloat(ref rng) * 4.4f;
            transforms.Add(CreatePropTransform(x, y - 0.12f, z, ref rng, scale, scale * (0.90f + NextFloat(ref rng) * 0.26f), maxTilt: 0.06f));

            float shade = 0.72f + NextFloat(ref rng) * 0.28f;
            colors.Add(new Color(shade * 0.86f, shade * 0.96f, shade * 0.86f));
        }

        AddMultiMesh(root, "BorealSpruceForest", pineMesh, transforms, colors);
    }

    private static Node3D? PlaceGlbProp(
        Node3D parent,
        string resPath,
        string nodeName,
        Vector3 position,
        float yaw,
        float targetHeight,
        Texture2D? detailNormal,
        Texture2D? detailArm,
        Color? nordicTint,
        bool useLocalPos = false)
    {
        Node? loaded = LoadGlbScene(resPath);
        if (loaded is not Node3D sceneRoot)
        {
            loaded?.QueueFree();
            return null;
        }

        Aabb bounds = ComputeHierarchyAabb(sceneRoot);
        float rawHeight = MathF.Max(0.05f, bounds.Size.Y);
        float scale = targetHeight / rawHeight;

        if (detailNormal is not null || nordicTint.HasValue)
        {
            ApplyNordicPbrReshade(sceneRoot, detailNormal, detailArm, nordicTint ?? Colors.White);
        }

        var wrapper = new Node3D { Name = nodeName };
        float y = useLocalPos ? position.Y : SuperGrafikShowcaseTerrain.EvaluateHeight(position.X, position.Z);
        wrapper.Position = new Vector3(position.X, y, position.Z);
        wrapper.Rotation = new Vector3(0.0f, yaw, 0.0f);

        sceneRoot.Scale = new Vector3(scale, scale, scale);
        sceneRoot.Position = new Vector3(
            -(bounds.Position.X + bounds.Size.X * 0.5f) * scale,
            -bounds.Position.Y * scale - 0.02f,
            -(bounds.Position.Z + bounds.Size.Z * 0.5f) * scale);

        wrapper.AddChild(sceneRoot);
        parent.AddChild(wrapper);
        return wrapper;
    }

    private static void ApplyNordicPbrReshade(Node node, Texture2D? detailNormal, Texture2D? detailArm, Color tint)
    {
        if (node is MeshInstance3D mi && mi.Mesh is not null)
        {
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                Material? src = mi.GetActiveMaterial(s) ?? mi.Mesh.SurfaceGetMaterial(s);
                StandardMaterial3D mat = src is StandardMaterial3D std
                    ? (StandardMaterial3D)std.Duplicate()
                    : new StandardMaterial3D();

                Color baseCol = mat.AlbedoColor;
                float luma = baseCol.R * 0.299f + baseCol.G * 0.587f + baseCol.B * 0.114f;
                Color muted = baseCol.Lerp(new Color(luma, luma, luma), 0.32f);
                mat.AlbedoColor = new Color(muted.R * tint.R, muted.G * tint.G, muted.B * tint.B, baseCol.A);
                mat.Metallic = 0.0f;
                mat.Roughness = 0.90f;
                mat.SpecularMode = BaseMaterial3D.SpecularModeEnum.SchlickGgx;

                if (detailNormal is not null)
                {
                    mat.NormalEnabled = true;
                    mat.NormalTexture = detailNormal;
                    mat.NormalScale = 1.15f;
                    mat.Uv1Triplanar = true;
                    mat.Uv1Scale = new Vector3(2.4f, 2.4f, 2.4f);
                }

                if (detailArm is not null)
                {
                    mat.RoughnessTexture = detailArm;
                    mat.RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Green;
                }

                mi.SetSurfaceOverrideMaterial(s, mat);
            }
        }

        foreach (Node child in node.GetChildren())
        {
            ApplyNordicPbrReshade(child, detailNormal, detailArm, tint);
        }
    }

    private static void PlayIdleAnimationIfPresent(Node node, double seekRatio)
    {
        AnimationPlayer? player = FindAnimationPlayer(node);
        if (player is null) return;

        string[] names = player.GetAnimationList();
        string? chosen = null;
        foreach (string n in names)
        {
            if (n.Contains("Idle", StringComparison.OrdinalIgnoreCase))
            {
                chosen = n;
                break;
            }
        }

        chosen ??= names.Length > 0 ? names[0] : null;
        if (chosen is not null)
        {
            player.Play(chosen);
            Animation? anim = player.GetAnimation(chosen);
            if (anim is not null && anim.Length > 0.01f)
            {
                player.Seek(anim.Length * seekRatio, true);
            }
        }
    }

    private static AnimationPlayer? FindAnimationPlayer(Node node)
    {
        if (node is AnimationPlayer ap) return ap;
        foreach (Node child in node.GetChildren())
        {
            AnimationPlayer? found = FindAnimationPlayer(child);
            if (found is not null) return found;
        }

        return null;
    }

    private static Node? LoadGlbScene(string resPath)
    {
        string globalPath = ProjectSettings.GlobalizePath(resPath);
        if (!File.Exists(globalPath))
        {
            GD.PushWarning($"SuperGrafikShowcase: Missing GLB '{globalPath}'.");
            return null;
        }

        using var doc = new GltfDocument();
        using var state = new GltfState();
        Error err = doc.AppendFromFile(globalPath, state);
        if (err != Error.Ok)
        {
            GD.PushWarning($"SuperGrafikShowcase: Failed to parse GLB '{resPath}' ({err}).");
            return null;
        }

        return doc.GenerateScene(state);
    }

    private static Mesh? ExtractFirstMeshFromGlb(string resPath)
    {
        Node? scene = LoadGlbScene(resPath);
        if (scene is null) return null;

        Mesh? found = FindLargestMesh(scene);
        scene.Free();
        return found;
    }

    private static Mesh? FindLargestMesh(Node node)
    {
        Mesh? best = null;
        int bestSurfaces = -1;
        void Walk(Node current)
        {
            if (current is MeshInstance3D mi && mi.Mesh is not null && mi.Mesh.GetSurfaceCount() > bestSurfaces)
            {
                best = mi.Mesh;
                bestSurfaces = mi.Mesh.GetSurfaceCount();
            }

            foreach (Node child in current.GetChildren()) Walk(child);
        }

        Walk(node);
        return best;
    }

    private static Aabb ComputeHierarchyAabb(Node root)
    {
        bool hasAny = false;
        Aabb result = default;
        void Walk(Node current, Transform3D parentXform)
        {
            Transform3D xform = current is Node3D n3 ? parentXform * n3.Transform : parentXform;
            if (current is MeshInstance3D mi && mi.Mesh is not null)
            {
                Aabb local = mi.Mesh.GetAabb();
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = xform * local.GetEndpoint(i);
                    result = hasAny ? result.Expand(corner) : new Aabb(corner, Vector3.Zero);
                    hasAny = true;
                }
            }

            foreach (Node child in current.GetChildren()) Walk(child, xform);
        }

        Walk(root, Transform3D.Identity);
        return hasAny ? result : new Aabb(Vector3.Zero, Vector3.One);
    }

    private static void AddMultiMesh(
        Node3D root,
        string name,
        Mesh mesh,
        List<Transform3D> transforms,
        List<Color>? colors = null,
        bool castShadow = true)
    {
        var mm = new MultiMesh
        {
            Mesh = mesh,
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = colors is not null,
            InstanceCount = transforms.Count,
        };
        for (int i = 0; i < transforms.Count; i++)
        {
            mm.SetInstanceTransform(i, transforms[i]);
            if (colors is not null) mm.SetInstanceColor(i, colors[i]);
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = mm,
            CastShadow = castShadow
                ? GeometryInstance3D.ShadowCastingSetting.On
                : GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static Transform3D CreatePropTransform(
        float x,
        float y,
        float z,
        ref uint rng,
        float scaleXZ,
        float scaleY,
        float maxTilt = 0.14f)
    {
        float yaw = NextFloat(ref rng) * MathF.Tau;
        float tiltX = (NextFloat(ref rng) - 0.5f) * maxTilt;
        float tiltZ = (NextFloat(ref rng) - 0.5f) * maxTilt;
        Basis basis = Basis.FromEuler(new Vector3(tiltX, yaw, tiltZ)).Scaled(new Vector3(scaleXZ, scaleY, scaleXZ));
        return new Transform3D(basis, new Vector3(x, y, z));
    }

    private static void AddTimberPole(Node3D parent, Material mat, Vector3 a, Vector3 b, float radius)
    {
        Vector3 delta = b - a;
        float len = delta.Length();
        if (len < 0.01f) return;

        var pole = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = radius * 0.85f, BottomRadius = radius, Height = len, RadialSegments = 7 },
            MaterialOverride = mat,
            Position = (a + b) * 0.5f,
        };
        Vector3 dir = delta / len;
        if (MathF.Abs(dir.Dot(Vector3.Up)) < 0.999f)
        {
            pole.Basis = Basis.LookingAt(dir, Vector3.Up) * Basis.FromEuler(new Vector3(MathF.PI * 0.5f, 0.0f, 0.0f));
        }

        parent.AddChild(pole);
    }

    private static void AddQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        st.SetUV(new Vector2(0, 1)); st.AddVertex(a);
        st.SetUV(new Vector2(1, 1)); st.AddVertex(b);
        st.SetUV(new Vector2(1, 0)); st.AddVertex(c);
        st.SetUV(new Vector2(0, 1)); st.AddVertex(a);
        st.SetUV(new Vector2(1, 0)); st.AddVertex(c);
        st.SetUV(new Vector2(0, 0)); st.AddVertex(d);
    }

    private static GpuParticles3D CreateSmokeParticles(string name, Vector3 pos, float scale, int amount)
    {
        var proc = new ParticleProcessMaterial
        {
            Direction = new Vector3(0.18f, 1.0f, -0.10f),
            Spread = 16.0f,
            InitialVelocityMin = 0.55f,
            InitialVelocityMax = 1.05f,
            Gravity = new Vector3(0.12f, 0.14f, -0.05f),
            ScaleMin = scale * 0.7f,
            ScaleMax = scale * 2.1f,
            Color = new Color(0.68f, 0.74f, 0.80f, 0.24f),
        };

        var smokeShader = new Shader
        {
            Code = """
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;
void vertex() {
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
    MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(vec4(length(MODEL_MATRIX[0].xyz), 0.0, 0.0, 0.0), vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0), vec4(0.0, 0.0, length(MODEL_MATRIX[2].xyz), 0.0), vec4(0.0, 0.0, 0.0, 1.0));
}
void fragment() {
    float d = length(UV - vec2(0.5)) * 2.0;
    float soft = pow(clamp(1.0 - d, 0.0, 1.0), 2.2);
    ALBEDO = vec3(0.62, 0.70, 0.78);
    ALPHA = soft * 0.24 * COLOR.a;
}
""",
        };
        var smokeMat = new ShaderMaterial { Shader = smokeShader };

        return new GpuParticles3D
        {
            Name = name,
            Position = pos,
            Amount = amount,
            Lifetime = 3.8f,
            Preprocess = 2.6f,
            ProcessMaterial = proc,
            DrawPass1 = new QuadMesh { Size = new Vector2(1.15f, 1.15f), Material = smokeMat },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private static GpuParticles3D CreateEmberSparks(string name, Vector3 pos)
    {
        var proc = new ParticleProcessMaterial
        {
            Direction = new Vector3(0.08f, 1.0f, -0.05f),
            Spread = 22.0f,
            InitialVelocityMin = 0.85f,
            InitialVelocityMax = 1.75f,
            Gravity = new Vector3(0.12f, 0.22f, 0.0f),
            ScaleMin = 0.55f,
            ScaleMax = 1.15f,
        };

        var sparkMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.65f, 0.15f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.55f, 0.10f),
            EmissionEnergyMultiplier = 6.5f,
        };

        return new GpuParticles3D
        {
            Name = name,
            Position = pos,
            Amount = 18,
            Lifetime = 1.6f,
            Preprocess = 1.2f,
            ProcessMaterial = proc,
            DrawPass1 = new SphereMesh { Radius = 0.022f, Height = 0.044f, RadialSegments = 6, Rings = 4, Material = sparkMat },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private static float NextFloat(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state & 0x00FFFFFFU) / 16777216.0f;
    }
}
