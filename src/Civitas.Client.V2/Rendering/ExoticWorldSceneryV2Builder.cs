using Civitas.Client.V2.World;
using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal static class ExoticWorldSceneryV2Builder
{
    private const int ChunksX = 2;
    private const int ChunksZ = 2;
    private const int TotalChunks = ChunksX * ChunksZ;

    public static void BuildExoticWorldScenery(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        Vector2 baseXZ = snapshot.HexToWorldXZ(snapshot.SettlerUnitHex);

        BuildColonyOutpostDomes(root, snapshot, baseXZ);

        switch (snapshot.Theme)
        {
            case WorldThemeV2.Mars:
                BuildTintedBoulders(root, snapshot, baseXZ, new Color(1.18f, 0.68f, 0.48f), ref rng);
                break;

            case WorldThemeV2.Moon:
                BuildTintedBoulders(root, snapshot, baseXZ, new Color(0.86f, 0.88f, 0.94f), ref rng);
                break;

            case WorldThemeV2.Exoplanet:
                BuildExoplanetSporeForests(root, snapshot, baseXZ, ref rng);
                BuildExoplanetCrystalSpires(root, snapshot, baseXZ, ref rng);
                BuildTintedBoulders(root, snapshot, baseXZ, new Color(0.62f, 0.56f, 0.90f), ref rng);
                break;
        }
    }

    private static void BuildColonyOutpostDomes(Node3D root, WorldRenderSnapshotV2 snapshot, Vector2 baseXZ)
    {
        ArrayMesh? domeMain = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_mars_dome_lod0.glb",
            GlbAssetLoaderV2.ColonyDomeB2 with { TargetHeight = 3.65f });
        ArrayMesh? domeSide = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_mars_dome_lod0.glb",
            GlbAssetLoaderV2.ColonyDomeB2 with { TargetHeight = 2.45f });

        if (domeMain is null)
        {
            return;
        }

        var outpost = new Node3D { Name = "ColonyOutpostDomesV2" };
        root.AddChild(outpost);

        PlaceDome(outpost, snapshot, "PrimaryHabitatDome", domeMain, baseXZ + new Vector2(-0.85f, -0.55f), yawDeg: 28f);
        if (domeSide is not null)
        {
            PlaceDome(outpost, snapshot, "HydroponicsDome", domeSide, baseXZ + new Vector2(2.85f, 0.55f), yawDeg: -38f);
            PlaceDome(outpost, snapshot, "ResearchDome", domeSide, baseXZ + new Vector2(-3.35f, 1.45f), yawDeg: 64f);
        }

        // Shadowless warm outpost beacon light (amber on Mars/Moon, cyan-teal on Exoplanet)
        Color beaconColor = snapshot.Theme == WorldThemeV2.Exoplanet
            ? new Color(0.32f, 0.96f, 0.94f)
            : new Color(1.0f, 0.78f, 0.46f);
        outpost.AddChild(new OmniLight3D
        {
            Name = "OutpostBeaconLightV2",
            Position = new Vector3(baseXZ.X, snapshot.SampleHeight(baseXZ.X, baseXZ.Y) + 2.8f, baseXZ.Y),
            LightColor = beaconColor,
            LightEnergy = 2.6f,
            OmniRange = 14.0f,
            OmniAttenuation = 1.4f,
            ShadowEnabled = false,
        });
    }

    private static void BuildExoplanetSporeForests(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        Vector2 baseXZ,
        ref DeterministicRngV2 rng)
    {
        ArrayMesh? sporeMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_exo_spore_tree_lod0.glb",
            GlbAssetLoaderV2.ExoBiolumB2 with { TargetHeight = 3.85f });
        if (sporeMesh is null)
        {
            return;
        }

        var chunks = CreateChunks();

        // Curated glowing spore trees framing the Exoplanet expedition base
        Vector2[] curated =
        [
            baseXZ + new Vector2(-6.2f, -3.2f),
            baseXZ + new Vector2(-4.8f, -5.8f),
            baseXZ + new Vector2(5.6f, -4.4f),
            baseXZ + new Vector2(6.8f, -1.2f),
            baseXZ + new Vector2(-7.4f, 1.8f),
            baseXZ + new Vector2(5.2f, 3.8f),
        ];
        foreach (Vector2 p in curated)
        {
            float h = snapshot.SampleHeight(p.X, p.Y);
            if (h < snapshot.WaterLevel + 0.12f) continue;
            float s = rng.Range(0.88f, 1.24f);
            Basis b = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f)).Scaled(new Vector3(s, s * rng.Range(0.95f, 1.18f), s));
            chunks[ResolveChunkIndex(p, snapshot)].Add(new Transform3D(b, new Vector3(p.X, h - 0.10f, p.Y)));
        }

        for (int row = 0; row < snapshot.GridHeight; row++)
        {
            for (int col = 0; col < snapshot.GridWidth; col++)
            {
                TerrainKind tk = snapshot.GetTerrainAtOffset(col, row);
                int count = tk switch
                {
                    TerrainKind.Forest or TerrainKind.Jungle => 2,
                    TerrainKind.Grassland or TerrainKind.Plains => rng.NextFloat() < 0.42f ? 1 : 0,
                    _ => 0,
                };
                if (count == 0) continue;

                Vector2 center = snapshot.OffsetToWorldXZ(col, row);
                int cIdx = ResolveChunkIndex(center, snapshot);
                for (int k = 0; k < count; k++)
                {
                    float a = rng.Range(0f, MathF.Tau);
                    float d = rng.Range(0.25f, snapshot.HexRadius * 0.78f);
                    Vector2 p = center + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * d);
                    if (IsInBaseSightline(p, baseXZ)) continue;

                    float h = snapshot.SampleHeight(p.X, p.Y);
                    if (h < snapshot.WaterLevel + 0.22f || h > 5.0f) continue;

                    float s = rng.Range(0.75f, 1.32f);
                    Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.05f, 0.05f), rng.Range(0f, MathF.Tau), rng.Range(-0.05f, 0.05f)))
                        .Scaled(new Vector3(s, s * rng.Range(0.92f, 1.22f), s));
                    chunks[cIdx].Add(new Transform3D(b, new Vector3(p.X, h - 0.12f, p.Y)));
                }
            }
        }

        EmitChunks(root, "ExoSporeTree", sporeMesh, chunks, castShadows: true, visEnd: 95.0f);
    }

    private static void BuildExoplanetCrystalSpires(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        Vector2 baseXZ,
        ref DeterministicRngV2 rng)
    {
        ArrayMesh? crystalMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_exo_crystal_lod0.glb",
            GlbAssetLoaderV2.ExoBiolumB2 with { TargetHeight = 2.65f, BrightnessLift = 1.32f });
        if (crystalMesh is null)
        {
            return;
        }

        var chunks = CreateChunks();

        // Curated glowing turquoise/amethyst crystal clusters near the expedition outpost
        Vector2[] curated =
        [
            baseXZ + new Vector2(4.6f, -1.6f),
            baseXZ + new Vector2(-5.2f, -1.2f),
            baseXZ + new Vector2(1.4f, -4.6f),
            baseXZ + new Vector2(-2.2f, -5.2f),
            baseXZ + new Vector2(4.2f, 2.8f),
        ];
        foreach (Vector2 p in curated)
        {
            float h = snapshot.SampleHeight(p.X, p.Y);
            if (h < snapshot.WaterLevel + 0.08f) continue;
            float s = rng.Range(0.85f, 1.35f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.08f, 0.08f), rng.Range(0f, MathF.Tau), rng.Range(-0.08f, 0.08f)))
                .Scaled(new Vector3(s, s * rng.Range(0.95f, 1.28f), s));
            chunks[ResolveChunkIndex(p, snapshot)].Add(new Transform3D(b, new Vector3(p.X, h - 0.08f, p.Y)));
        }

        for (int row = 0; row < snapshot.GridHeight; row++)
        {
            for (int col = 0; col < snapshot.GridWidth; col++)
            {
                TerrainKind tk = snapshot.GetTerrainAtOffset(col, row);
                bool spawn = tk is TerrainKind.Hills or TerrainKind.Mountain or TerrainKind.Volcano ||
                             (tk is TerrainKind.Grassland or TerrainKind.Plains && rng.NextFloat() < 0.24f);
                if (!spawn) continue;

                Vector2 center = snapshot.OffsetToWorldXZ(col, row);
                if (IsInBaseSightline(center, baseXZ)) continue;

                float a = rng.Range(0f, MathF.Tau);
                Vector2 p = center + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * rng.Range(0.2f, snapshot.HexRadius * 0.7f));
                float h = snapshot.SampleHeight(p.X, p.Y);
                if (h < snapshot.WaterLevel + 0.14f) continue;

                float s = tk is TerrainKind.Mountain or TerrainKind.Volcano
                    ? rng.Range(1.15f, 1.75f)
                    : rng.Range(0.68f, 1.25f);
                Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.10f, 0.10f), rng.Range(0f, MathF.Tau), rng.Range(-0.10f, 0.10f)))
                    .Scaled(new Vector3(s, s * rng.Range(0.95f, 1.35f), s));
                chunks[ResolveChunkIndex(p, snapshot)].Add(new Transform3D(b, new Vector3(p.X, h - 0.10f, p.Y)));
            }
        }

        EmitChunks(root, "ExoCrystalSpire", crystalMesh, chunks, castShadows: true, visEnd: 105.0f);
    }

    private static void BuildTintedBoulders(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        Vector2 baseXZ,
        Color rockTint,
        ref DeterministicRngV2 rng)
    {
        var rockMat = new StandardMaterial3D
        {
            AlbedoColor = rockTint,
            AlbedoTexture = GlbAssetLoaderV2.LoadTexture2D("res://assets/textures_b2/b2_cliff_albedo.png", maxSize: 512),
            NormalEnabled = true,
            NormalTexture = GlbAssetLoaderV2.LoadTexture2D("res://assets/textures_b2/b2_cliff_normal.png", maxSize: 512),
            Roughness = 0.86f,
            Metallic = 0.0f,
            DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
        };

        ArrayMesh? rock1 = GlbAssetLoaderV2.LoadMegaKitMesh(
            "res://assets/megakit/Rock_Medium_1.gltf",
            new MegaKitLoadOptionsV2(TargetHeight: 1.0f, GenerateLods: true, OverrideMaterial: rockMat));
        if (rock1 is null) return;

        var chunks = CreateChunks();

        // Curated hero-framing boulders near the colony outpost
        Vector2[] curated =
        [
            baseXZ + new Vector2(-5.4f, -3.4f),
            baseXZ + new Vector2(5.2f, -3.0f),
            baseXZ + new Vector2(6.4f, 1.8f),
            baseXZ + new Vector2(-6.2f, 2.4f),
        ];
        foreach (Vector2 p in curated)
        {
            float h = snapshot.SampleHeight(p.X, p.Y);
            if (snapshot.Theme == WorldThemeV2.Exoplanet && h < snapshot.WaterLevel + 0.15f) continue;
            float s = rng.Range(1.2f, 2.2f);
            Basis b = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f)).Scaled(new Vector3(s * 1.25f, s * 0.85f, s));
            chunks[ResolveChunkIndex(p, snapshot)].Add(new Transform3D(b, new Vector3(p.X, h - 0.25f, p.Y)));
        }

        for (int row = 0; row < snapshot.GridHeight; row++)
        {
            for (int col = 0; col < snapshot.GridWidth; col++)
            {
                TerrainKind tk = snapshot.GetTerrainAtOffset(col, row);
                bool spawn = tk is TerrainKind.Mountain or TerrainKind.Hills or TerrainKind.Volcano ||
                             (snapshot.Theme is WorldThemeV2.Mars or WorldThemeV2.Moon && rng.NextFloat() < 0.28f);
                if (!spawn) continue;

                Vector2 center = snapshot.OffsetToWorldXZ(col, row);
                if (IsInBaseSightline(center, baseXZ)) continue;

                float h = snapshot.SampleHeight(center.X, center.Y);
                if (snapshot.Theme == WorldThemeV2.Exoplanet && h < snapshot.WaterLevel + 0.25f) continue;

                bool isMtn = tk is TerrainKind.Mountain or TerrainKind.Volcano;
                float sx = isMtn ? rng.Range(2.4f, 3.8f) : rng.Range(1.1f, 2.1f);
                float sy = isMtn ? rng.Range(2.0f, 3.4f) : rng.Range(0.75f, 1.45f);
                float sz = isMtn ? rng.Range(2.1f, 3.3f) : rng.Range(1.0f, 1.9f);
                Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.08f, 0.08f), rng.Range(0f, MathF.Tau), rng.Range(-0.08f, 0.08f)))
                    .Scaled(new Vector3(sx, sy, sz));
                chunks[ResolveChunkIndex(center, snapshot)].Add(new Transform3D(b, new Vector3(center.X, h - (sy * 0.24f), center.Y)));
            }
        }

        EmitChunks(root, "ExoticBoulder", rock1, chunks, castShadows: true, visEnd: 110.0f);
    }

    private static void PlaceDome(Node3D parent, WorldRenderSnapshotV2 snapshot, string name, ArrayMesh mesh, Vector2 xz, float yawDeg)
    {
        float y = snapshot.SampleHeight(xz.X, xz.Y) - 0.08f;
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            Position = new Vector3(xz.X, y, xz.Y),
            RotationDegrees = new Vector3(0f, yawDeg, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static bool IsInBaseSightline(Vector2 p, Vector2 baseXZ) =>
        (p - baseXZ).Length() < 5.2f ||
        (MathF.Abs(p.X - baseXZ.X) < 5.2f && p.Y > baseXZ.Y - 0.5f && p.Y < baseXZ.Y + 9.5f);

    private static List<Transform3D>[] CreateChunks()
    {
        var chunks = new List<Transform3D>[TotalChunks];
        for (int i = 0; i < TotalChunks; i++) chunks[i] = [];
        return chunks;
    }

    private static int ResolveChunkIndex(Vector2 xz, WorldRenderSnapshotV2 snapshot)
    {
        float u = Mathf.Clamp((xz.X - snapshot.WorldMinX) / (snapshot.WorldMaxX - snapshot.WorldMinX), 0f, 0.9999f);
        float v = Mathf.Clamp((xz.Y - snapshot.WorldMinZ) / (snapshot.WorldMaxZ - snapshot.WorldMinZ), 0f, 0.9999f);
        int cx = Math.Clamp((int)(u * ChunksX), 0, ChunksX - 1);
        int cz = Math.Clamp((int)(v * ChunksZ), 0, ChunksZ - 1);
        return (cz * ChunksX) + cx;
    }

    private static void EmitChunks(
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
                LodBias = 0.55f,
                VisibilityRangeEnd = visEnd,
                VisibilityRangeEndMargin = 8.0f,
                CastShadow = castShadows
                    ? GeometryInstance3D.ShadowCastingSetting.On
                    : GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }
}
