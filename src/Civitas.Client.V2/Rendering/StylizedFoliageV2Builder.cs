using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal static class StylizedFoliageV2Builder
{
    public static void BuildAllFoliage(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        if (snapshot.IsRealEarth)
        {
            EarthNatureScatterV2Builder.BuildEarthFoliage(root, snapshot, ref rng);
            return;
        }

        BuildMegaKitPines(root, snapshot, ref rng);
        BuildMegaKitBroadleafAndBirches(root, snapshot, ref rng);
        BuildMegaKitBushes(root, snapshot, ref rng);
        BuildMegaKitGroundCover(root, snapshot, ref rng);
    }

    private static void BuildMegaKitPines(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        string[] pinePaths =
        [
            "res://assets/megakit/Pine_1.gltf",
            "res://assets/megakit/Pine_2.gltf",
            "res://assets/megakit/Pine_3.gltf",
            "res://assets/megakit/Pine_4.gltf",
        ];

        var meshes = new List<ArrayMesh>(pinePaths.Length);
        foreach (string path in pinePaths)
        {
            ArrayMesh? mesh = GlbAssetLoaderV2.LoadMegaKitMesh(
                path,
                new MegaKitLoadOptionsV2(TargetHeight: 4.55f, GenerateLods: true));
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

        // Curated foreground & valley-edge framing pines matching B2 composition
        Vector2[] curatedFraming =
        [
            new(-11.4f, 6.2f), new(-9.4f, 7.6f), new(-7.6f, 8.3f), new(-12.5f, 2.2f),
            new(-11.8f, -1.2f), new(-10.2f, -4.8f), new(-8.5f, -6.4f),
            new(6.8f, 6.6f), new(8.6f, 7.4f), new(10.2f, 5.4f),
            new(12.2f, -1.5f), new(14.5f, -2.2f), new(16.2f, 1.4f),
            new(-3.2f, -9.8f), new(-1.4f, -11.2f), new(0.2f, -10.5f),
            new(6.4f, -9.5f), new(8.4f, -8.8f), new(9.8f, -10.2f),
        ];

        int variant = 0;
        foreach (Vector2 pos in curatedFraming)
        {
            float h = snapshot.SampleHeight(pos.X, pos.Y);
            if (h < snapshot.WaterLevel + 0.35f)
            {
                continue;
            }

            float s = rng.Range(0.86f, 1.18f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.03f, 0.03f), rng.Range(0f, MathF.Tau), rng.Range(-0.03f, 0.03f)))
                .Scaled(new Vector3(s, s * rng.Range(0.94f, 1.14f), s));
            buckets[variant++ % buckets.Length].Add(new Transform3D(b, new Vector3(pos.X, h - 0.14f, pos.Y)));
        }

        int totalCount = curatedFraming.Length;
        for (int attempt = 0; attempt < 900 && totalCount < 76; attempt++)
        {
            float x = rng.Range(-32.0f, 32.0f);
            float z = rng.Range(-32.0f, 16.0f);
            var p = new Vector2(x, z);

            if (IsInOpenValleyClearZone(p, snapshot))
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel + 0.42f || h > 7.4f)
            {
                continue;
            }

            Vector3 normal = snapshot.SampleNormal(x, z);
            if (normal.Y < 0.72f)
            {
                continue;
            }

            float scale = rng.Range(0.76f, 1.28f);
            Basis basis = Basis.FromEuler(new Vector3(rng.Range(-0.04f, 0.04f), rng.Range(0f, MathF.Tau), rng.Range(-0.04f, 0.04f)))
                .Scaled(new Vector3(scale, scale * rng.Range(0.92f, 1.16f), scale));
            buckets[variant++ % buckets.Length].Add(new Transform3D(basis, new Vector3(x, h - 0.16f, z)));
            totalCount++;
        }

        for (int i = 0; i < meshes.Count; i++)
        {
            AddMultiMesh(root, $"MegaKitPine_{i + 1}", meshes[i], buckets[i], castShadows: true);
        }
    }

    private static void BuildMegaKitBroadleafAndBirches(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        (string path, bool whiteBirch, float height)[] specs =
        [
            ("res://assets/megakit/CommonTree_1.gltf", false, 4.10f),
            ("res://assets/megakit/CommonTree_2.gltf", true,  4.25f),
            ("res://assets/megakit/CommonTree_3.gltf", true,  4.00f),
        ];

        var meshes = new List<ArrayMesh>(specs.Length);
        foreach ((string path, bool whiteBirch, float height) in specs)
        {
            ArrayMesh? mesh = GlbAssetLoaderV2.LoadMegaKitMesh(
                path,
                new MegaKitLoadOptionsV2(TargetHeight: height, WhiteBarkBirch: whiteBirch, GenerateLods: true));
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

        Vector2[] curatedTrees =
        [
            new(-10.6f, 1.0f), new(-8.8f, -2.0f), new(-6.6f, 6.4f),
            new(-3.8f, -11.4f), new(1.8f, -13.5f), new(7.5f, -9.2f),
            new(11.4f, -0.8f), new(14.0f, 0.8f), new(15.2f, -3.6f),
            new(-13.8f, -4.4f), new(9.5f, -6.2f), new(-12.2f, 4.4f),
        ];

        int variant = 0;
        foreach (Vector2 p in curatedTrees)
        {
            float h = snapshot.SampleHeight(p.X, p.Y);
            if (h < snapshot.WaterLevel + 0.35f)
            {
                continue;
            }

            float s = rng.Range(0.86f, 1.15f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.04f, 0.04f), rng.Range(0f, MathF.Tau), rng.Range(-0.04f, 0.04f)))
                .Scaled(new Vector3(s, s * rng.Range(0.95f, 1.12f), s));
            buckets[variant++ % buckets.Length].Add(new Transform3D(b, new Vector3(p.X, h - 0.10f, p.Y)));
        }

        int totalCount = curatedTrees.Length;
        for (int attempt = 0; attempt < 200 && totalCount < 20; attempt++)
        {
            float x = rng.Range(-24.0f, 24.0f);
            float z = rng.Range(-24.0f, 10.0f);
            var p = new Vector2(x, z);

            if (IsInOpenValleyClearZone(p, snapshot))
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel + 0.40f || h > 4.6f)
            {
                continue;
            }

            Vector3 normal = snapshot.SampleNormal(x, z);
            if (normal.Y < 0.80f)
            {
                continue;
            }

            float s = rng.Range(0.78f, 1.18f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.05f, 0.05f), rng.Range(0f, MathF.Tau), rng.Range(-0.05f, 0.05f)))
                .Scaled(new Vector3(s, s * rng.Range(0.94f, 1.15f), s));
            buckets[variant++ % buckets.Length].Add(new Transform3D(b, new Vector3(x, h - 0.10f, z)));
            totalCount++;
        }

        for (int i = 0; i < meshes.Count; i++)
        {
            AddMultiMesh(root, $"MegaKitCommonTree_{i + 1}", meshes[i], buckets[i], castShadows: true);
        }
    }

    private static void BuildMegaKitBushes(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ArrayMesh? bushPlain = GlbAssetLoaderV2.LoadMegaKitMesh(
            "res://assets/megakit/Bush_Common.gltf",
            new MegaKitLoadOptionsV2(TargetHeight: 0.92f, ForceAlphaScissor: true, GenerateLods: true));
        ArrayMesh? bushFlower = GlbAssetLoaderV2.LoadMegaKitMesh(
            "res://assets/megakit/Bush_Common_Flowers.gltf",
            new MegaKitLoadOptionsV2(TargetHeight: 0.96f, ForceAlphaScissor: true, GenerateLods: true));

        var plainList = new List<Transform3D>(20);
        var flowerList = new List<Transform3D>(16);

        for (int attempt = 0; attempt < 350 && (plainList.Count < 16 || flowerList.Count < 12); attempt++)
        {
            float x = rng.Range(-22.0f, 22.0f);
            float z = rng.Range(-20.0f, 12.0f);
            var p = new Vector2(x, z);

            if ((p - snapshot.CampfireXZ).Length() < 4.8f ||
                (p - snapshot.SettlementCenterXZ).Length() < 4.2f ||
                snapshot.DistanceToDirtPath(p) < 1.95f ||
                snapshot.DistanceToRiver(p) < 2.2f)
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel + 0.30f || h > 4.4f)
            {
                continue;
            }

            Vector3 normal = snapshot.SampleNormal(x, z);
            if (normal.Y < 0.80f)
            {
                continue;
            }

            float s = rng.Range(0.75f, 1.25f);
            Basis b = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f)).Scaled(new Vector3(s, s * rng.Range(0.85f, 1.12f), s));
            var xf = new Transform3D(b, new Vector3(x, h - 0.05f, z));

            if (rng.NextFloat() < 0.58f && plainList.Count < 16)
            {
                plainList.Add(xf);
            }
            else if (flowerList.Count < 12)
            {
                flowerList.Add(xf);
            }
        }

        if (bushPlain is not null)
        {
            AddMultiMesh(root, "MegaKitBushCommonV2", bushPlain, plainList, castShadows: false, visEnd: 46.0f);
        }

        if (bushFlower is not null)
        {
            AddMultiMesh(root, "MegaKitBushFlowersV2", bushFlower, flowerList, castShadows: false, visEnd: 42.0f);
        }
    }

    private static void BuildMegaKitGroundCover(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ScatterGroundCover(root, snapshot, ref rng, "MegaKitGrassCommonV2", "res://assets/megakit/Grass_Common_Short.gltf",
            targetHeight: 0.34f, targetCount: 160, minRange: -19f, maxRange: 19f, visEnd: 34.0f, forceAlpha: true);

        ScatterGroundCover(root, snapshot, ref rng, "MegaKitGrassWispyV2", "res://assets/megakit/Grass_Wispy_Short.gltf",
            targetHeight: 0.38f, targetCount: 75, minRange: -18f, maxRange: 18f, visEnd: 32.0f, forceAlpha: true);

        ScatterGroundCover(root, snapshot, ref rng, "MegaKitFlower3V2", "res://assets/megakit/Flower_3_Group.gltf",
            targetHeight: 0.32f, targetCount: 52, minRange: -16f, maxRange: 16f, visEnd: 30.0f, forceAlpha: true);

        ScatterGroundCover(root, snapshot, ref rng, "MegaKitFlower4V2", "res://assets/megakit/Flower_4_Group.gltf",
            targetHeight: 0.32f, targetCount: 28, minRange: -15f, maxRange: 15f, visEnd: 28.0f, forceAlpha: true);

        ScatterGroundCover(root, snapshot, ref rng, "MegaKitFernV2", "res://assets/megakit/Fern_1.gltf",
            targetHeight: 0.44f, targetCount: 54, minRange: -18f, maxRange: 18f, visEnd: 34.0f, forceAlpha: true);

        ScatterGroundCover(root, snapshot, ref rng, "MegaKitCloverV2", "res://assets/megakit/Clover_1.gltf",
            targetHeight: 0.18f, targetCount: 44, minRange: -15f, maxRange: 15f, visEnd: 26.0f, forceAlpha: true);

        ScatterGroundCover(root, snapshot, ref rng, "MegaKitMushroomV2", "res://assets/megakit/Mushroom_Common.gltf",
            targetHeight: 0.22f, targetCount: 20, minRange: -16f, maxRange: 16f, visEnd: 24.0f, forceAlpha: false);
    }

    private static void ScatterGroundCover(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        ref DeterministicRngV2 rng,
        string nodeName,
        string resPath,
        float targetHeight,
        int targetCount,
        float minRange,
        float maxRange,
        float visEnd,
        bool forceAlpha)
    {
        ArrayMesh? mesh = GlbAssetLoaderV2.LoadMegaKitMesh(
            resPath,
            new MegaKitLoadOptionsV2(TargetHeight: targetHeight, ForceAlphaScissor: forceAlpha, GenerateLods: false));
        if (mesh is null)
        {
            return;
        }

        var transforms = new List<Transform3D>(targetCount);
        int maxAttempts = targetCount * 5;
        for (int attempt = 0; attempt < maxAttempts && transforms.Count < targetCount; attempt++)
        {
            float x = rng.Range(minRange, maxRange);
            float z = rng.Range(minRange, maxRange * 0.72f);
            var p = new Vector2(x, z);

            if ((p - snapshot.CampfireXZ).Length() < 3.1f ||
                (p - snapshot.SettlementCenterXZ).Length() < 2.4f ||
                snapshot.DistanceToDirtPath(p) < 1.30f ||
                snapshot.DistanceToRiver(p) < 2.15f)
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel + 0.18f || h > 4.1f)
            {
                continue;
            }

            Vector3 normal = snapshot.SampleNormal(x, z);
            if (normal.Y < 0.82f)
            {
                continue;
            }

            float s = rng.Range(0.75f, 1.30f);
            Basis b = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f))
                .Scaled(new Vector3(s, s * rng.Range(0.85f, 1.15f), s));
            transforms.Add(new Transform3D(b, new Vector3(x, h - 0.02f, z)));
        }

        AddMultiMesh(root, nodeName, mesh, transforms, castShadows: false, visEnd: visEnd);
    }

    private static bool IsInOpenValleyClearZone(Vector2 p, WorldRenderSnapshotV2 snapshot)
    {
        if ((p - snapshot.CampfireXZ).Length() < 5.6f ||
            (p - snapshot.SettlementCenterXZ).Length() < 5.0f ||
            (p - snapshot.FordCenterXZ).Length() < 3.4f ||
            snapshot.DistanceToDirtPath(p) < 2.25f ||
            snapshot.DistanceToRiver(p) < 2.65f)
        {
            return true;
        }

        // Keep sheep grazing meadow & family path wide open
        if (p.X > -9.2f && p.X < -2.2f && p.Y > -5.5f && p.Y < 3.5f)
        {
            return true;
        }

        // Keep Mid/Hero camera sightline corridor to camp & ford unobstructed
        if (p.X > -5.5f && p.X < 6.2f && p.Y > 2.2f && p.Y < 13.5f)
        {
            return true;
        }

        return false;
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
            LodBias = 0.55f,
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
