using Civitas.Client.V2.World;
using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal static class EarthNatureScatterV2Builder
{
    private const int ChunksX = 2;
    private const int ChunksZ = 2;
    private const int TotalChunks = ChunksX * ChunksZ;

    public static void BuildEarthFoliage(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        BuildChunkedEarthTrees(root, snapshot, ref rng);
        BuildChunkedEarthGroundCover(root, snapshot, ref rng);
    }

    public static void BuildEarthCliffsAndRocks(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ShaderMaterial cliffMat = BuildTriplanarCliffMaterial();

        ArrayMesh? rock1 = GlbAssetLoaderV2.LoadMegaKitMesh(
            "res://assets/megakit/Rock_Medium_1.gltf",
            new MegaKitLoadOptionsV2(TargetHeight: 1.0f, GenerateLods: true, OverrideMaterial: cliffMat));
        ArrayMesh? rock2 = GlbAssetLoaderV2.LoadMegaKitMesh(
            "res://assets/megakit/Rock_Medium_2.gltf",
            new MegaKitLoadOptionsV2(TargetHeight: 1.0f, GenerateLods: true, OverrideMaterial: cliffMat));

        ArrayMesh[] rockMeshes = [.. new[] { rock1, rock2 }.Where(m => m is not null).Select(m => m!)];
        if (rockMeshes.Length == 0)
        {
            return;
        }

        List<Transform3D>[][] chunkBuckets = CreateChunkBuckets(rockMeshes.Length);
        Vector2 startXZ = snapshot.HexToWorldXZ(snapshot.SettlerUnitHex);

        for (int row = 0; row < snapshot.GridHeight; row++)
        {
            for (int col = 0; col < snapshot.GridWidth; col++)
            {
                TerrainKind tk = snapshot.GetTerrainAtOffset(col, row);
                if (tk is not (TerrainKind.Mountain or TerrainKind.Volcano or TerrainKind.Hills))
                {
                    continue;
                }

                Vector2 center = snapshot.OffsetToWorldXZ(col, row);
                if ((center - startXZ).Length() < 4.5f)
                {
                    continue;
                }

                int count = tk == TerrainKind.Hills ? 1 : 2;
                int chunkIdx = ResolveChunkIndex(center, snapshot);
                for (int k = 0; k < count; k++)
                {
                    float angle = rng.Range(0f, MathF.Tau);
                    float dist = rng.Range(0.2f, snapshot.HexRadius * 0.72f);
                    Vector2 p = center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * dist);
                    float h = snapshot.SampleHeight(p.X, p.Y);
                    if (h < snapshot.WaterLevel + 0.4f)
                    {
                        continue;
                    }

                    bool isMtn = tk is TerrainKind.Mountain or TerrainKind.Volcano;
                    float sx = isMtn ? rng.Range(2.4f, 3.8f) : rng.Range(1.25f, 2.05f);
                    float sy = isMtn ? rng.Range(2.2f, 3.6f) : rng.Range(0.95f, 1.55f);
                    float sz = isMtn ? rng.Range(2.1f, 3.4f) : rng.Range(1.15f, 1.85f);

                    Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.08f, 0.08f), rng.Range(0f, MathF.Tau), rng.Range(-0.08f, 0.08f)))
                        .Scaled(new Vector3(sx, sy, sz));
                    int mIdx = (int)(rng.NextUInt() % (uint)rockMeshes.Length);
                    chunkBuckets[mIdx][chunkIdx].Add(new Transform3D(b, new Vector3(p.X, h - (sy * 0.24f), p.Y)));
                }
            }
        }

        EmitChunkedMultiMeshes(root, "EarthCliffRock", rockMeshes, chunkBuckets, castShadows: true, visEnd: 110.0f);
    }

    private static void BuildChunkedEarthTrees(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ArrayMesh? pine1 = GlbAssetLoaderV2.LoadMegaKitMesh("res://assets/megakit/Pine_1.gltf", new MegaKitLoadOptionsV2(TargetHeight: 3.6f, GenerateLods: true));
        ArrayMesh? pine2 = GlbAssetLoaderV2.LoadMegaKitMesh("res://assets/megakit/Pine_2.gltf", new MegaKitLoadOptionsV2(TargetHeight: 3.8f, GenerateLods: true));
        ArrayMesh? broadleaf = GlbAssetLoaderV2.LoadMegaKitMesh("res://assets/megakit/CommonTree_1.gltf", new MegaKitLoadOptionsV2(TargetHeight: 3.4f, GenerateLods: true));
        ArrayMesh? birch = GlbAssetLoaderV2.LoadMegaKitMesh("res://assets/megakit/CommonTree_2.gltf", new MegaKitLoadOptionsV2(TargetHeight: 3.5f, WhiteBarkBirch: true, GenerateLods: true));

        var meshes = new List<ArrayMesh>(4);
        var names = new List<string>(4);
        if (pine1 is not null) { meshes.Add(pine1); names.Add("EarthPineA"); }
        if (pine2 is not null) { meshes.Add(pine2); names.Add("EarthPineB"); }
        if (broadleaf is not null) { meshes.Add(broadleaf); names.Add("EarthBroadleaf"); }
        if (birch is not null) { meshes.Add(birch); names.Add("EarthBirch"); }

        if (meshes.Count == 0)
        {
            return;
        }

        List<Transform3D>[][] chunkBuckets = CreateChunkBuckets(meshes.Count);
        Vector2 startXZ = snapshot.HexToWorldXZ(snapshot.SettlerUnitHex);

        for (int row = 0; row < snapshot.GridHeight; row++)
        {
            for (int col = 0; col < snapshot.GridWidth; col++)
            {
                TerrainKind tk = snapshot.GetTerrainAtOffset(col, row);
                bool hasResource = snapshot.GetResourceDepositAtOffset(col, row).HasValue;
                int treeCount = tk switch
                {
                    TerrainKind.Forest => hasResource ? 1 : 3,
                    TerrainKind.Jungle => hasResource ? 1 : 3,
                    TerrainKind.Tundra => hasResource ? 0 : 1,
                    TerrainKind.Grassland => !hasResource && rng.NextFloat() < 0.20f ? 1 : 0,
                    TerrainKind.Hills => !hasResource && rng.NextFloat() < 0.22f ? 1 : 0,
                    _ => 0,
                };

                if (treeCount == 0)
                {
                    continue;
                }

                Vector2 center = snapshot.OffsetToWorldXZ(col, row);
                int chunkIdx = ResolveChunkIndex(center, snapshot);

                for (int k = 0; k < treeCount; k++)
                {
                    float angle = rng.Range(0f, MathF.Tau);
                    float dist = rng.Range(0.25f, snapshot.HexRadius * 0.78f);
                    Vector2 p = center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * dist);

                    // Keep the player's starting clearing & Hero/Mid camera sightline wide open
                    if ((p - startXZ).Length() < 7.8f ||
                        (MathF.Abs(p.X - startXZ.X) < 6.5f && p.Y > startXZ.Y - 0.5f && p.Y < startXZ.Y + 11.5f))
                    {
                        continue;
                    }

                    float h = snapshot.SampleHeight(p.X, p.Y);
                    if (h < snapshot.WaterLevel + 0.35f || h > 5.4f)
                    {
                        continue;
                    }

                    Vector3 n = snapshot.SampleNormal(p.X, p.Y);
                    if (n.Y < 0.76f)
                    {
                        continue;
                    }

                    int mIdx = PickTreeMeshIndex(tk, meshes.Count, ref rng);
                    float s = rng.Range(0.76f, 1.18f);
                    Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.04f, 0.04f), rng.Range(0f, MathF.Tau), rng.Range(-0.04f, 0.04f)))
                        .Scaled(new Vector3(s, s * rng.Range(0.92f, 1.16f), s));
                    chunkBuckets[mIdx][chunkIdx].Add(new Transform3D(b, new Vector3(p.X, h - 0.14f, p.Y)));
                }
            }
        }

        for (int m = 0; m < meshes.Count; m++)
        {
            EmitSingleMeshChunks(root, names[m], meshes[m], chunkBuckets[m], castShadows: true, visEnd: 92.0f);
        }
    }

    private static void BuildChunkedEarthGroundCover(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        (string name, string path, float height, bool alpha, float visEnd, int perTile)[] specs =
        [
            ("EarthGrass",  "res://assets/megakit/Grass_Common_Short.gltf", 0.32f, true,  32.0f, 3),
            ("EarthFlower", "res://assets/megakit/Flower_3_Group.gltf",     0.30f, true,  28.0f, 1),
            ("EarthBush",   "res://assets/megakit/Bush_Common.gltf",        0.82f, true,  38.0f, 1),
            ("EarthFern",   "res://assets/megakit/Fern_1.gltf",             0.40f, true,  30.0f, 1),
            ("EarthPebble", "res://assets/megakit/Pebble_Round_2.gltf",     0.15f, false, 26.0f, 1),
        ];

        Vector2 startXZ = snapshot.HexToWorldXZ(snapshot.SettlerUnitHex);

        foreach ((string name, string path, float height, bool alpha, float visEnd, int perTile) in specs)
        {
            ArrayMesh? mesh = GlbAssetLoaderV2.LoadMegaKitMesh(
                path,
                new MegaKitLoadOptionsV2(TargetHeight: height, ForceAlphaScissor: alpha, GenerateLods: false));
            if (mesh is null)
            {
                continue;
            }

            var chunks = new List<Transform3D>[TotalChunks];
            for (int c = 0; c < TotalChunks; c++)
            {
                chunks[c] = [];
            }

            for (int row = 0; row < snapshot.GridHeight; row++)
            {
                for (int col = 0; col < snapshot.GridWidth; col++)
                {
                    TerrainKind tk = snapshot.GetTerrainAtOffset(col, row);
                    bool eligible = name switch
                    {
                        "EarthGrass" => tk is TerrainKind.Grassland or TerrainKind.Plains or TerrainKind.Forest,
                        "EarthFlower" => tk is TerrainKind.Grassland or TerrainKind.Plains && rng.NextFloat() < 0.55f,
                        "EarthBush" => tk is TerrainKind.Grassland or TerrainKind.Forest or TerrainKind.Jungle && rng.NextFloat() < 0.35f,
                        "EarthFern" => tk is TerrainKind.Forest or TerrainKind.Jungle or TerrainKind.Marsh && rng.NextFloat() < 0.55f,
                        "EarthPebble" => tk is TerrainKind.Hills or TerrainKind.Plains or TerrainKind.Grassland && rng.NextFloat() < 0.35f,
                        _ => false,
                    };

                    if (!eligible)
                    {
                        continue;
                    }

                    Vector2 center = snapshot.OffsetToWorldXZ(col, row);
                    int chunkIdx = ResolveChunkIndex(center, snapshot);

                    for (int k = 0; k < perTile; k++)
                    {
                        float angle = rng.Range(0f, MathF.Tau);
                        float dist = rng.Range(0.25f, snapshot.HexRadius * 0.85f);
                        Vector2 p = center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * dist);

                        if ((p - startXZ).Length() < 2.6f)
                        {
                            continue;
                        }

                        float h = snapshot.SampleHeight(p.X, p.Y);
                        if (h < snapshot.WaterLevel + 0.16f || h > 4.2f)
                        {
                            continue;
                        }

                        Vector3 n = snapshot.SampleNormal(p.X, p.Y);
                        if (n.Y < 0.82f)
                        {
                            continue;
                        }

                        float s = rng.Range(0.76f, 1.28f);
                        Basis b = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f))
                            .Scaled(new Vector3(s, s * rng.Range(0.85f, 1.15f), s));
                        chunks[chunkIdx].Add(new Transform3D(b, new Vector3(p.X, h - 0.02f, p.Y)));
                    }
                }
            }

            EmitSingleMeshChunks(root, name, mesh, chunks, castShadows: false, visEnd: visEnd);
        }
    }

    private static int PickTreeMeshIndex(TerrainKind tk, int meshCount, ref DeterministicRngV2 rng)
    {
        if (meshCount <= 2)
        {
            return (int)(rng.NextUInt() % (uint)meshCount);
        }

        // Pines dominate Taiga/Tundra/Hills; broadleaf + birch mix in temperate Forest/Grassland/Jungle
        if (tk is TerrainKind.Tundra or TerrainKind.Hills)
        {
            return rng.NextFloat() < 0.82f ? (int)(rng.NextUInt() % 2u) : meshCount - 1;
        }

        if (tk == TerrainKind.Jungle)
        {
            return 2; // broadleaf
        }

        float roll = rng.NextFloat();
        if (roll < 0.45f) return 0;
        if (roll < 0.72f) return 1;
        if (roll < 0.88f) return 2;
        return meshCount - 1;
    }

    private static int ResolveChunkIndex(Vector2 worldXZ, WorldRenderSnapshotV2 snapshot)
    {
        float u = Mathf.Clamp((worldXZ.X - snapshot.WorldMinX) / (snapshot.WorldMaxX - snapshot.WorldMinX), 0f, 0.9999f);
        float v = Mathf.Clamp((worldXZ.Y - snapshot.WorldMinZ) / (snapshot.WorldMaxZ - snapshot.WorldMinZ), 0f, 0.9999f);
        int cx = Math.Clamp((int)(u * ChunksX), 0, ChunksX - 1);
        int cz = Math.Clamp((int)(v * ChunksZ), 0, ChunksZ - 1);
        return (cz * ChunksX) + cx;
    }

    private static List<Transform3D>[][] CreateChunkBuckets(int meshCount)
    {
        var buckets = new List<Transform3D>[meshCount][];
        for (int m = 0; m < meshCount; m++)
        {
            buckets[m] = new List<Transform3D>[TotalChunks];
            for (int c = 0; c < TotalChunks; c++)
            {
                buckets[m][c] = [];
            }
        }

        return buckets;
    }

    private static void EmitChunkedMultiMeshes(
        Node3D root,
        string prefix,
        ArrayMesh[] meshes,
        List<Transform3D>[][] chunkBuckets,
        bool castShadows,
        float visEnd)
    {
        for (int m = 0; m < meshes.Length; m++)
        {
            EmitSingleMeshChunks(root, $"{prefix}_{m + 1}", meshes[m], chunkBuckets[m], castShadows, visEnd);
        }
    }

    private static void EmitSingleMeshChunks(
        Node3D root,
        string prefix,
        ArrayMesh mesh,
        List<Transform3D>[] chunks,
        bool castShadows,
        float visEnd)
    {
        for (int c = 0; c < chunks.Length; c++)
        {
            List<Transform3D> list = chunks[c];
            if (list.Count == 0)
            {
                continue;
            }

            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = mesh,
                InstanceCount = list.Count,
            };
            for (int i = 0; i < list.Count; i++)
            {
                mm.SetInstanceTransform(i, list[i]);
            }

            var inst = new MultiMeshInstance3D
            {
                Name = $"{prefix}_C{c}",
                Multimesh = mm,
                LodBias = 0.50f,
                CastShadow = castShadows
                    ? GeometryInstance3D.ShadowCastingSetting.On
                    : GeometryInstance3D.ShadowCastingSetting.Off,
            };

            if (visEnd > 0.0f)
            {
                inst.VisibilityRangeEnd = visEnd;
                inst.VisibilityRangeEndMargin = 6.0f;
            }

            root.AddChild(inst);
        }
    }

    private static ShaderMaterial BuildTriplanarCliffMaterial()
    {
        var shader = GD.Load<Shader>("res://Shaders/cliff_triplanar_b2.gdshader");
        var mat = new ShaderMaterial { Shader = shader };

        ImageTexture? cliffAlbedo = GlbAssetLoaderV2.LoadTexture2D("res://assets/textures_b2/b2_cliff_albedo.png");
        ImageTexture? cliffNormal = GlbAssetLoaderV2.LoadTexture2D("res://assets/textures_b2/b2_cliff_normal.png");
        ImageTexture? grassAlbedo = GlbAssetLoaderV2.LoadTexture2D("res://assets/textures_b2/b2_grass_albedo.png");

        if (cliffAlbedo is not null) mat.SetShaderParameter("cliff_albedo", cliffAlbedo);
        if (cliffNormal is not null) mat.SetShaderParameter("cliff_normal", cliffNormal);
        if (grassAlbedo is not null) mat.SetShaderParameter("grass_albedo", grassAlbedo);

        return mat;
    }
}
