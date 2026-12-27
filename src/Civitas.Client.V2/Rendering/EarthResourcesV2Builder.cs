using Civitas.Client.V2.World;
using Civitas.Core.Economy;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal static class EarthResourcesV2Builder
{
    private const int ChunksX = 2;
    private const int ChunksZ = 2;
    private const int TotalChunks = ChunksX * ChunksZ;

    public static void BuildEarthResources(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        if (snapshot.ResourceDeposits is null || snapshot.ResourceDeposits.Length == 0)
        {
            return;
        }

        ArrayMesh? wheatMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_wheat_lod1.glb",
            GlbAssetLoaderV2.ResourceSunlitB2 with { TargetHeight = 1.48f, GenerateLods = true });
        ArrayMesh? cattleMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_cattle_lod1.glb",
            GlbAssetLoaderV2.ResourceSunlitB2 with { TargetHeight = 1.18f, GenerateLods = true });
        ArrayMesh? stagMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_stag_lod1.glb",
            GlbAssetLoaderV2.ResourceSunlitB2 with { TargetHeight = 1.42f, GenerateLods = true });
        ArrayMesh? sheepMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_sheep_lod1.glb",
            GlbAssetLoaderV2.BrightWoolB2 with { TargetHeight = 0.92f, GenerateLods = true });
        ArrayMesh? oreMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_iron_ore_lod1.glb",
            GlbAssetLoaderV2.ResourceOreB2 with { TargetHeight = 1.52f, GenerateLods = true });
        ArrayMesh? goldRuneMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_runestone_lod0.glb",
            GlbAssetLoaderV2.ResourceSunlitB2 with { TargetHeight = 1.70f, BrightnessLift = 1.32f });

        Mesh fishShoalMesh = BuildFishShoalMesh();

        List<Transform3D>[] wheatChunks = CreateChunks();
        List<Transform3D>[] cattleChunks = CreateChunks();
        List<Transform3D>[] stagChunks = CreateChunks();
        List<Transform3D>[] sheepChunks = CreateChunks();
        List<Transform3D>[] oreChunks = CreateChunks();
        List<Transform3D>[] goldChunks = CreateChunks();
        List<Transform3D>[] fishChunks = CreateChunks();

        Vector2 startXZ = snapshot.HexToWorldXZ(snapshot.SettlerUnitHex);

        for (int row = 0; row < snapshot.GridHeight; row++)
        {
            for (int col = 0; col < snapshot.GridWidth; col++)
            {
                TileResourceDeposit? depositOpt = snapshot.GetResourceDepositAtOffset(col, row);
                if (!depositOpt.HasValue)
                {
                    continue;
                }

                Vector2 center = snapshot.OffsetToWorldXZ(col, row);
                if ((center - startXZ).Length() < 4.2f)
                {
                    continue;
                }

                int chunkIdx = ResolveChunkIndex(center, snapshot);
                ResourceDepositFlavor flavor = depositOpt.Value.Flavor;

                switch (flavor)
                {
                    case ResourceDepositFlavor.Fish:
                    case ResourceDepositFlavor.TunaSchools:
                    case ResourceDepositFlavor.Whales:
                    case ResourceDepositFlavor.Sharks:
                    case ResourceDepositFlavor.Crabs:
                    case ResourceDepositFlavor.Pearls:
                        AddFishShoal(fishChunks[chunkIdx], center, snapshot.WaterLevel, ref rng);
                        break;

                    case ResourceDepositFlavor.Wheat:
                    case ResourceDepositFlavor.Bananas:
                    case ResourceDepositFlavor.Dates:
                    case ResourceDepositFlavor.Grapes:
                    case ResourceDepositFlavor.Spices:
                    case ResourceDepositFlavor.Cacao:
                        AddCluster(wheatChunks[chunkIdx], snapshot, center, count: 4, spread: 0.92f, minScale: 0.92f, maxScale: 1.24f, sink: 0.04f, ref rng);
                        break;

                    case ResourceDepositFlavor.Cattle:
                    case ResourceDepositFlavor.Horses:
                        AddCluster(cattleChunks[chunkIdx], snapshot, center, count: 3, spread: 0.88f, minScale: 0.94f, maxScale: 1.14f, sink: 0.03f, ref rng);
                        break;

                    case ResourceDepositFlavor.Deer:
                        AddCluster(stagChunks[chunkIdx], snapshot, center, count: 2, spread: 0.82f, minScale: 0.95f, maxScale: 1.15f, sink: 0.03f, ref rng);
                        break;

                    case ResourceDepositFlavor.Furs:
                    case ResourceDepositFlavor.Salt:
                        AddCluster(sheepChunks[chunkIdx], snapshot, center, count: 3, spread: 0.85f, minScale: 0.95f, maxScale: 1.12f, sink: 0.02f, ref rng);
                        break;

                    case ResourceDepositFlavor.Gold:
                    case ResourceDepositFlavor.Gems:
                    case ResourceDepositFlavor.AncientRuins:
                    case ResourceDepositFlavor.AncientTreasure:
                        AddCluster(goldChunks[chunkIdx], snapshot, center, count: 2, spread: 0.68f, minScale: 0.95f, maxScale: 1.25f, sink: 0.08f, ref rng);
                        break;

                    default:
                        // Iron, Copper, Stone, Coal, Oil, Uranium, Hardwood, GeothermalVent, Quartz, RareEarths
                        AddCluster(oreChunks[chunkIdx], snapshot, center, count: 2, spread: 0.72f, minScale: 0.96f, maxScale: 1.26f, sink: 0.10f, ref rng);
                        break;
                }
            }
        }

        var resRoot = new Node3D { Name = "EarthResourcesV2" };
        root.AddChild(resRoot);

        if (wheatMesh is not null) EmitChunks(resRoot, "ResWheat", wheatMesh, wheatChunks, castShadows: true, visEnd: 0.0f);
        if (cattleMesh is not null) EmitChunks(resRoot, "ResCattle", cattleMesh, cattleChunks, castShadows: true, visEnd: 0.0f);
        if (stagMesh is not null) EmitChunks(resRoot, "ResStag", stagMesh, stagChunks, castShadows: true, visEnd: 0.0f);
        if (sheepMesh is not null) EmitChunks(resRoot, "ResSheep", sheepMesh, sheepChunks, castShadows: true, visEnd: 0.0f);
        if (oreMesh is not null) EmitChunks(resRoot, "ResOre", oreMesh, oreChunks, castShadows: true, visEnd: 0.0f);
        if (goldRuneMesh is not null) EmitChunks(resRoot, "ResGold", goldRuneMesh, goldChunks, castShadows: true, visEnd: 0.0f);
        EmitChunks(resRoot, "ResFishShoal", fishShoalMesh, fishChunks, castShadows: false, visEnd: 0.0f);
    }

    private static void AddCluster(
        List<Transform3D> bucket,
        WorldRenderSnapshotV2 snapshot,
        Vector2 center,
        int count,
        float spread,
        float minScale,
        float maxScale,
        float sink,
        ref DeterministicRngV2 rng)
    {
        float baseAngle = rng.Range(0f, MathF.Tau);
        for (int i = 0; i < count; i++)
        {
            float a = baseAngle + (i * MathF.Tau / count) + rng.Range(-0.35f, 0.35f);
            float r = count == 1 ? 0f : rng.Range(spread * 0.45f, spread);
            Vector2 p = center + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * r);
            float h = snapshot.SampleHeight(p.X, p.Y);
            if (h < snapshot.WaterLevel + 0.10f)
            {
                continue;
            }

            float s = rng.Range(minScale, maxScale);
            Basis b = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f))
                .Scaled(new Vector3(s, s * rng.Range(0.94f, 1.10f), s));
            bucket.Add(new Transform3D(b, new Vector3(p.X, h - sink, p.Y)));
        }
    }

    private static void AddFishShoal(
        List<Transform3D> bucket,
        Vector2 center,
        float waterLevel,
        ref DeterministicRngV2 rng)
    {
        float s = rng.Range(0.92f, 1.22f);
        Basis b = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f))
            .Scaled(new Vector3(s, 1f, s));
        bucket.Add(new Transform3D(b, new Vector3(center.X, waterLevel + 0.055f, center.Y)));
    }

    private static PlaneMesh BuildFishShoalMesh()
    {
        var shader = GD.Load<Shader>("res://Shaders/fish_shoal_v2.gdshader");
        var mat = new ShaderMaterial { Shader = shader };
        var quad = new PlaneMesh
        {
            Size = new Vector2(2.65f, 2.65f),
            Material = mat,
        };
        return quad;
    }

    private static List<Transform3D>[] CreateChunks()
    {
        var chunks = new List<Transform3D>[TotalChunks];
        for (int i = 0; i < TotalChunks; i++) chunks[i] = [];
        return chunks;
    }

    private static int ResolveChunkIndex(Vector2 worldXZ, WorldRenderSnapshotV2 snapshot)
    {
        float u = Mathf.Clamp((worldXZ.X - snapshot.WorldMinX) / (snapshot.WorldMaxX - snapshot.WorldMinX), 0f, 0.9999f);
        float v = Mathf.Clamp((worldXZ.Y - snapshot.WorldMinZ) / (snapshot.WorldMaxZ - snapshot.WorldMinZ), 0f, 0.9999f);
        int cx = Math.Clamp((int)(u * ChunksX), 0, ChunksX - 1);
        int cz = Math.Clamp((int)(v * ChunksZ), 0, ChunksZ - 1);
        return (cz * ChunksX) + cx;
    }

    private static void EmitChunks(
        Node3D root,
        string prefix,
        Mesh mesh,
        List<Transform3D>[] chunks,
        bool castShadows,
        float visEnd)
    {
        for (int c = 0; c < chunks.Length; c++)
        {
            List<Transform3D> list = chunks[c];
            if (list.Count == 0) continue;

            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = mesh,
                InstanceCount = list.Count,
            };
            for (int i = 0; i < list.Count; i++) mm.SetInstanceTransform(i, list[i]);

            root.AddChild(new MultiMeshInstance3D
            {
                Name = $"{prefix}_C{c}",
                Multimesh = mm,
                LodBias = 0.50f,
                VisibilityRangeEnd = visEnd,
                VisibilityRangeEndMargin = 8.0f,
                CastShadow = castShadows
                    ? GeometryInstance3D.ShadowCastingSetting.On
                    : GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }
}
