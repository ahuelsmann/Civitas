using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal static class StylizedCliffsAndPropsV2Builder
{
    public static void BuildAllCliffsAndProps(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        if (snapshot.IsRealEarth)
        {
            EarthNatureScatterV2Builder.BuildEarthCliffsAndRocks(root, snapshot, ref rng);
            return;
        }

        BuildTriplanarCliffAssemblies(root, snapshot, ref rng);
        BuildMegaKitRiverRocks(root, snapshot, ref rng);
        BuildMegaKitPebblesAndPathStones(root, snapshot, ref rng);
        StylizedCampPropsV2Builder.BuildWoodenPlankFord(root, snapshot);
        StylizedCampPropsV2Builder.BuildCampProps(root, snapshot);
    }

    private static void BuildTriplanarCliffAssemblies(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ShaderMaterial cliffMat = BuildTriplanarCliffMaterial();

        string[] rockPaths =
        [
            "res://assets/megakit/Rock_Medium_1.gltf",
            "res://assets/megakit/Rock_Medium_2.gltf",
            "res://assets/megakit/Rock_Medium_3.gltf",
        ];

        var meshes = new List<ArrayMesh>(rockPaths.Length);
        foreach (string path in rockPaths)
        {
            ArrayMesh? mesh = GlbAssetLoaderV2.LoadMegaKitMesh(
                path,
                new MegaKitLoadOptionsV2(TargetHeight: 1.0f, GenerateLods: true, OverrideMaterial: cliffMat));
            if (mesh is not null)
            {
                meshes.Add(mesh);
            }
        }

        if (meshes.Count == 0)
        {
            return;
        }

        var buckets = CreateBuckets(meshes.Count);

        // Curated B2 terraced granite cliff walls framing left, back-center, and right valley slopes
        (Vector2 xz, float yawDeg, Vector3 scale)[] cliffPlacements =
        [
            (new(-16.5f, -3.5f),  22f, new(3.6f, 2.8f, 2.8f)),
            (new(-14.2f, -6.4f),  34f, new(4.0f, 3.1f, 3.0f)),
            (new(-11.8f, -9.2f),  42f, new(3.8f, 2.9f, 2.8f)),
            (new(-9.6f, -11.5f),  50f, new(3.5f, 2.6f, 2.6f)),
            (new(-19.5f, -7.8f),  18f, new(4.6f, 3.6f, 3.4f)),
            (new(-16.2f, -12.8f), 30f, new(5.0f, 4.0f, 3.6f)),

            (new(-6.8f, -17.5f),   8f, new(4.4f, 3.4f, 3.2f)),
            (new(-3.2f, -18.8f),  -4f, new(4.8f, 3.8f, 3.2f)),
            (new(0.8f,  -19.2f), -12f, new(4.6f, 3.6f, 3.2f)),
            (new(4.6f,  -18.2f), -22f, new(4.2f, 3.2f, 3.0f)),
            (new(-9.5f, -15.8f),  24f, new(4.0f, 3.0f, 2.8f)),

            (new(14.5f, -10.5f), -44f, new(4.0f, 3.0f, 2.8f)),
            (new(16.8f,  -7.2f), -35f, new(4.2f, 3.3f, 3.0f)),
            (new(18.6f,  -3.4f), -24f, new(4.3f, 3.4f, 3.0f)),
            (new(19.8f,   0.8f), -18f, new(4.0f, 3.1f, 2.8f)),
            (new(21.2f, -11.5f), -38f, new(5.0f, 4.0f, 3.6f)),
            (new(23.5f,  -6.0f), -28f, new(4.8f, 3.9f, 3.4f)),
        ];

        int variant = 0;
        foreach ((Vector2 xz, float yawDeg, Vector3 scale) in cliffPlacements)
        {
            float h = snapshot.SampleHeight(xz.X, xz.Y);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.05f, 0.05f), Mathf.DegToRad(yawDeg), rng.Range(-0.05f, 0.05f)))
                .Scaled(scale);
            buckets[variant++ % buckets.Length].Add(new Transform3D(b, new Vector3(xz.X, h - 0.75f, xz.Y)));
        }

        int total = cliffPlacements.Length;
        for (int attempt = 0; attempt < 260 && total < 46; attempt++)
        {
            float x = rng.Range(-30.0f, 30.0f);
            float z = rng.Range(-30.0f, 4.0f);
            float h = snapshot.SampleHeight(x, z);
            if (h < 3.4f || h > 8.6f)
            {
                continue;
            }

            Vector3 n = snapshot.SampleNormal(x, z);
            if (n.Y > 0.86f)
            {
                continue;
            }

            float sx = rng.Range(2.8f, 4.6f);
            float sy = rng.Range(2.1f, 3.6f);
            float sz = rng.Range(2.4f, 3.6f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.08f, 0.08f), rng.Range(0f, MathF.Tau), rng.Range(-0.08f, 0.08f)))
                .Scaled(new Vector3(sx, sy, sz));
            buckets[variant++ % buckets.Length].Add(new Transform3D(b, new Vector3(x, h - 0.65f, z)));
            total++;
        }

        for (int i = 0; i < meshes.Count; i++)
        {
            AddMultiMesh(root, $"TriplanarCliffAssembly_{i + 1}", meshes[i], buckets[i], castShadows: true);
        }
    }

    private static void BuildMegaKitRiverRocks(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        string[] rockPaths =
        [
            "res://assets/megakit/Rock_Medium_1.gltf",
            "res://assets/megakit/Rock_Medium_2.gltf",
            "res://assets/megakit/Rock_Medium_3.gltf",
        ];

        var meshes = new List<ArrayMesh>(rockPaths.Length);
        foreach (string path in rockPaths)
        {
            ArrayMesh? mesh = GlbAssetLoaderV2.LoadMegaKitMesh(
                path,
                new MegaKitLoadOptionsV2(TargetHeight: 0.78f, GenerateLods: true));
            if (mesh is not null)
            {
                meshes.Add(mesh);
            }
        }

        if (meshes.Count == 0)
        {
            return;
        }

        var buckets = CreateBuckets(meshes.Count);

        (Vector2 xz, float scale)[] riverAnchors =
        [
            (snapshot.FordCenterXZ + new Vector2(-1.45f, -0.75f), 0.78f),
            (snapshot.FordCenterXZ + new Vector2(-1.10f,  0.95f), 0.62f),
            (snapshot.FordCenterXZ + new Vector2(1.45f,  -0.60f), 0.88f),
            (snapshot.FordCenterXZ + new Vector2(1.25f,   0.85f), 0.58f),
            (snapshot.RiffleCenterXZ + new Vector2(-1.55f, -0.45f), 1.02f),
            (snapshot.RiffleCenterXZ + new Vector2(1.35f,  -0.65f), 0.94f),
            (snapshot.RiffleCenterXZ + new Vector2(-1.20f,  0.85f), 0.72f),
            (new Vector2(8.8f, -5.8f), 1.12f),
            (new Vector2(3.6f, -5.6f), 0.80f),
        ];

        int variant = 0;
        foreach ((Vector2 xz, float s) in riverAnchors)
        {
            float h = MathF.Max(snapshot.SampleHeight(xz.X, xz.Y), snapshot.WaterLevel - 0.10f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.10f, 0.10f), rng.Range(0f, MathF.Tau), rng.Range(-0.10f, 0.10f)))
                .Scaled(new Vector3(s * 1.15f, s * 0.78f, s));
            buckets[variant++ % buckets.Length].Add(new Transform3D(b, new Vector3(xz.X, h - (0.14f * s), xz.Y)));
        }

        int total = riverAnchors.Length;
        for (int attempt = 0; attempt < 520 && total < 68; attempt++)
        {
            float x = rng.Range(-22.0f, 22.0f);
            float z = rng.Range(-20.0f, 14.0f);
            var p = new Vector2(x, z);

            if ((p - snapshot.CampfireXZ).Length() < 4.5f ||
                (p - snapshot.SettlementCenterXZ).Length() < 4.2f ||
                snapshot.DistanceToDirtPath(p) < 1.85f)
            {
                continue;
            }

            float riverDist = snapshot.DistanceToRiver(p);
            bool nearBank = riverDist > 1.25f && riverDist < 2.85f;
            float h = snapshot.SampleHeight(x, z);
            if (!nearBank && (h < snapshot.WaterLevel + 0.4f || h > 5.2f))
            {
                continue;
            }

            float s = nearBank ? rng.Range(0.42f, 0.92f) : rng.Range(0.50f, 1.12f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.15f, 0.15f), rng.Range(0f, MathF.Tau), rng.Range(-0.15f, 0.15f)))
                .Scaled(new Vector3(s * rng.Range(0.9f, 1.25f), s * rng.Range(0.65f, 0.90f), s));
            buckets[variant++ % buckets.Length].Add(new Transform3D(b, new Vector3(x, h - (0.16f * s), z)));
            total++;
        }

        for (int i = 0; i < meshes.Count; i++)
        {
            AddMultiMesh(root, $"MegaKitRiverRock_{i + 1}", meshes[i], buckets[i], castShadows: true);
        }
    }

    private static void BuildMegaKitPebblesAndPathStones(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        string[] pebblePaths =
        [
            "res://assets/megakit/Pebble_Round_1.gltf",
            "res://assets/megakit/Pebble_Round_2.gltf",
            "res://assets/megakit/Pebble_Round_3.gltf",
        ];

        var pebbleMeshes = new List<ArrayMesh>(pebblePaths.Length);
        foreach (string path in pebblePaths)
        {
            ArrayMesh? mesh = GlbAssetLoaderV2.LoadMegaKitMesh(
                path,
                new MegaKitLoadOptionsV2(TargetHeight: 0.18f, GenerateLods: false));
            if (mesh is not null)
            {
                pebbleMeshes.Add(mesh);
            }
        }

        if (pebbleMeshes.Count > 0)
        {
            var buckets = CreateBuckets(pebbleMeshes.Count);
            int variant = 0;
            int total = 0;
            for (int attempt = 0; attempt < 600 && total < 96; attempt++)
            {
                float x = rng.Range(-16.0f, 16.0f);
                float z = rng.Range(-14.0f, 10.0f);
                var p = new Vector2(x, z);

                float riverDist = snapshot.DistanceToRiver(p);
                float pathDist = snapshot.DistanceToDirtPath(p);
                bool nearBankOrEdge = (riverDist > 1.3f && riverDist < 3.1f) || (pathDist > 0.9f && pathDist < 2.2f);
                if (!nearBankOrEdge)
                {
                    continue;
                }

                float h = snapshot.SampleHeight(x, z);
                if (h < snapshot.WaterLevel - 0.05f || h > 3.6f)
                {
                    continue;
                }

                float s = rng.Range(0.75f, 1.45f);
                Basis b = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f)).Scaled(new Vector3(s, s * 0.8f, s));
                buckets[variant++ % buckets.Length].Add(new Transform3D(b, new Vector3(x, h - 0.03f, z)));
                total++;
            }

            for (int i = 0; i < pebbleMeshes.Count; i++)
            {
                AddMultiMesh(root, $"MegaKitPebble_{i + 1}", pebbleMeshes[i], buckets[i], castShadows: false, visEnd: 34.0f);
            }
        }

        // Subtle stone path accents near the ford approaches & camp entrance
        ArrayMesh? rockPathMesh = GlbAssetLoaderV2.LoadMegaKitMesh(
            "res://assets/megakit/RockPath_Round_Wide.gltf",
            new MegaKitLoadOptionsV2(TargetHeight: 0.10f, GenerateLods: false));
        if (rockPathMesh is not null)
        {
            (Vector2 xz, float yawDeg, float scale)[] pathAccents =
            [
                (new(3.85f, -2.15f),  12f, 0.90f),
                (new(8.65f, -2.25f), -18f, 0.88f),
                (new(-3.20f, 0.35f),  28f, 0.82f),
            ];
            var xforms = new List<Transform3D>(pathAccents.Length);
            foreach ((Vector2 xz, float yawDeg, float s) in pathAccents)
            {
                float h = snapshot.SampleHeight(xz.X, xz.Y);
                Basis b = Basis.FromEuler(new Vector3(0f, Mathf.DegToRad(yawDeg), 0f)).Scaled(new Vector3(s, s, s));
                xforms.Add(new Transform3D(b, new Vector3(xz.X, h - 0.02f, xz.Y)));
            }

            AddMultiMesh(root, "MegaKitRockPathAccentsV2", rockPathMesh, xforms, castShadows: false, visEnd: 40.0f);
        }
    }

    private static ShaderMaterial BuildTriplanarCliffMaterial()
    {
        var shader = GD.Load<Shader>("res://Shaders/cliff_triplanar_b2.gdshader");
        var mat = new ShaderMaterial { Shader = shader };

        ImageTexture? cliffAlbedo = GlbAssetLoaderV2.LoadTexture2D("res://assets/textures_b2/b2_cliff_albedo.png");
        ImageTexture? cliffNormal = GlbAssetLoaderV2.LoadTexture2D("res://assets/textures_b2/b2_cliff_normal.png");
        ImageTexture? grassAlbedo = GlbAssetLoaderV2.LoadTexture2D("res://assets/textures_b2/b2_grass_albedo.png");

        if (cliffAlbedo is not null)
        {
            mat.SetShaderParameter("cliff_albedo", cliffAlbedo);
        }

        if (cliffNormal is not null)
        {
            mat.SetShaderParameter("cliff_normal", cliffNormal);
        }

        if (grassAlbedo is not null)
        {
            mat.SetShaderParameter("grass_albedo", grassAlbedo);
        }

        return mat;
    }

    private static List<Transform3D>[] CreateBuckets(int count)
    {
        var buckets = new List<Transform3D>[count];
        for (int i = 0; i < count; i++)
        {
            buckets[i] = [];
        }

        return buckets;
    }

    private static void AddMultiMesh(
        Node3D root,
        string name,
        ArrayMesh mesh,
        List<Transform3D> transforms,
        bool castShadows,
        float visEnd = 0.0f)
    {
        if (transforms.Count == 0)
        {
            return;
        }

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = mesh,
            InstanceCount = transforms.Count,
        };
        for (int i = 0; i < transforms.Count; i++)
        {
            mm.SetInstanceTransform(i, transforms[i]);
        }

        var inst = new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = mm,
            CastShadow = castShadows
                ? GeometryInstance3D.ShadowCastingSetting.On
                : GeometryInstance3D.ShadowCastingSetting.Off,
        };

        if (visEnd > 0.0f)
        {
            inst.VisibilityRangeEnd = visEnd;
            inst.VisibilityRangeEndMargin = 5.0f;
        }

        root.AddChild(inst);
    }
}
