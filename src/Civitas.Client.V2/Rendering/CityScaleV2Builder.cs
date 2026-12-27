using System.Collections.Immutable;
using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal enum CityBuildingKindV2
{
    None,
    UrHut,
    GatheringHall,
    SheepPasture,
}

internal sealed class CityScaleV2Builder
{
    private sealed record PlacedCityStructure(string Title, string Description, Vector2 WorldXZ, float Radius);

    private const int HeightRes = 128;
    private const float WorldHalf = 28.0f;

    private static readonly ImmutableArray<Vector2> TrampelpfadPoints =
    [
        new(-19.0f, 13.5f),
        new(-12.2f, 8.4f),
        new(-6.4f, 3.8f),
        new(-1.8f, 1.2f),
        new(1.8f, 0.4f),
        new(6.2f, -2.2f),
        new(11.8f, -6.2f),
        new(18.5f, -11.5f),
    ];

    private readonly CampfireV2Builder _campfire = new();
    private readonly LivingAnimationV2 _livingAnim = new();
    private readonly AmbientCrittersV2Builder _critters = new();
    private readonly BiomeBirdsV2Builder _birds = new();
    private readonly List<PlacedCityStructure> _structures = [];

    private Node3D? _placedRoot;
    private WorldRenderSnapshotV2? _citySnapshot;
    private ArrayMesh? _hutMesh;
    private ArrayMesh? _hallMesh;
    private ArrayMesh? _sheepMesh;

    public WorldRenderSnapshotV2 BuildCitySnapshot()
    {
        var heights = new float[HeightRes * HeightRes];
        var weights = new Color[HeightRes * HeightRes];

        Vector2 campfireXZ = new(0.2f, 0.8f);
        Vector2 hutXZ = new(-5.2f, -0.9f);
        Vector2 hallXZ = new(6.4f, -3.6f);

        for (int gz = 0; gz < HeightRes; gz++)
        {
            float v = gz / (float)(HeightRes - 1);
            float z = Mathf.Lerp(-WorldHalf, WorldHalf, v);
            for (int gx = 0; gx < HeightRes; gx++)
            {
                float u = gx / (float)(HeightRes - 1);
                float x = Mathf.Lerp(-WorldHalf, WorldHalf, u);
                var p = new Vector2(x, z);

                // Wide, airy sunlit clearing bowl framed by soft rolling meadow hills
                float distCenter = p.Length();
                float bowlRise = Smoothstep(13.5f, 27.0f, distCenter) * 2.6f;
                float northRidge = Smoothstep(-6.0f, -25.0f, z) * 2.4f;
                float undulation = (MathF.Sin(x * 0.18f) * MathF.Cos(z * 0.20f) * 0.26f)
                    + (MathF.Sin((x + z) * 0.42f) * 0.08f);

                float pathDist = WorldRenderSnapshotV2.DistanceToPolyline(p, TrampelpfadPoints);
                float pathFactor = 1.0f - Smoothstep(0.75f, 2.15f, pathDist);
                float plazaFactor = 1.0f - Smoothstep(3.0f, 5.8f, (p - campfireXZ).Length());
                float hallCourt = 1.0f - Smoothstep(2.6f, 5.0f, (p - (hallXZ + new Vector2(-1.2f, 1.4f))).Length());
                float dirtW = MathF.Max(pathFactor * 0.85f, MathF.Max(plazaFactor * 0.62f, hallCourt * 0.55f));

                float flatClearing = 1.0f - Smoothstep(7.5f, 15.5f, distCenter);
                float h = 1.15f + ((bowlRise + northRidge + undulation) * (1.0f - (flatClearing * 0.86f)));

                float forestW = Smoothstep(14.0f, 21.0f, distCenter) * (1.0f - dirtW);
                float grassW = MathF.Max(0.05f, 1.0f - dirtW - forestW);

                int idx = (gz * HeightRes) + gx;
                heights[idx] = h;
                weights[idx] = new Color(grassW, forestW, dirtW, 0.0f);
            }
        }

        _citySnapshot = new WorldRenderSnapshotV2(
            GridWidth: 12,
            GridHeight: 12,
            HexRadius: 1.65f,
            WorldMinX: -WorldHalf,
            WorldMaxX: WorldHalf,
            WorldMinZ: -WorldHalf,
            WorldMaxZ: WorldHalf,
            WaterLevel: -2.0f,
            HeightmapWidth: HeightRes,
            HeightmapHeight: HeightRes,
            Heights: heights,
            BiomeWeights: weights,
            BiomeWeightsExtra: null,
            SettlementHex: new HexCoordV2(6, 6),
            SettlementCenterXZ: hutXZ,
            CampfireXZ: campfireXZ,
            FordCenterXZ: new Vector2(9999f, 9999f),
            RiffleCenterXZ: new Vector2(9999f, 9999f),
            DirtPathPoints: TrampelpfadPoints,
            RiverCenterPoints: [],
            SettlerUnitHex: new HexCoordV2(6, 6),
            ReachableHexes: [],
            PlannedPathHexes: [],
            Features: [],
            IsRealEarth: false,
            Theme: WorldThemeV2.Earth,
            WorldName: "Ur-Siedlung (0 Stadt)");

        return _citySnapshot;
    }

    public Node3D BuildCityScene(WorldRenderSnapshotV2 snapshot)
    {
        _citySnapshot = snapshot;
        _structures.Clear();
        _livingAnim.Clear();

        var root = new Node3D { Name = "CityScaleV2" };
        var rng = new DeterministicRngV2(2026205u);

        _hutMesh = GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_hut_lod0.glb", GlbAssetLoaderV2.HeroB2Default with { TargetHeight = 2.65f });
        _hallMesh = GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_gathering_hall_lod0.glb", GlbAssetLoaderV2.GatheringHallB2 with { TargetHeight = 3.55f });
        _sheepMesh = GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_sheep_lod0.glb", GlbAssetLoaderV2.BrightWoolB2 with { TargetHeight = 0.84f });

        ArrayMesh? fatherMesh = GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_father_lod0.glb", GlbAssetLoaderV2.HeroB2Default with { TargetHeight = 1.56f });
        ArrayMesh? motherMesh = GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_mother_lod0.glb", GlbAssetLoaderV2.HeroB2Default with { TargetHeight = 1.46f });
        ArrayMesh? childMesh = GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_child_lod0.glb", GlbAssetLoaderV2.HeroChildB2 with { TargetHeight = 1.04f });
        ArrayMesh? donkeyMesh = GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_donkey_lod0.glb", GlbAssetLoaderV2.HeroB2Default with { TargetHeight = 1.32f });
        ArrayMesh? runeMesh = GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_runestone_lod0.glb", GlbAssetLoaderV2.SunlitStoneB2 with { TargetHeight = 1.50f });

        // 1. Centerpiece campfire + wide-spaced split-log benches + dignified ceremonial Rune Stone ring
        root.AddChild(_campfire.BuildCampfireAt(snapshot, snapshot.CampfireXZ));
        StylizedCampPropsV2Builder.BuildCampPropsAt(root, snapshot, snapshot.CampfireXZ);
        BuildRuneRing(root, snapshot, runeMesh);

        // 2. Hero buildings with generous breathing room along the curved golden-ochre Trampelpfad
        Vector2 hutXZ = new(-5.25f, -0.95f);
        PlaceMesh(root, snapshot, "CityUrHut", _hutMesh, hutXZ, yawDeg: 46f, sink: 0.04f);
        _structures.Add(new PlacedCityStructure("Ur-Hütte", "Wohnhütte der Gründerfamilie (+1 Bevölkerung, +1 Nahrung)", hutXZ, 2.4f));

        Vector2 hallXZ = new(6.45f, -3.65f);
        PlaceMesh(root, snapshot, "CityGatheringHall", _hallMesh, hallXZ, yawDeg: -34f, sink: 0.05f);
        _structures.Add(new PlacedCityStructure("Versammlungsplatz", "Herz der Ur-Siedlung (+2 Kultur, +1 Zufriedenheit)", hallXZ, 3.1f));

        // 3. Settler family with relaxed personal space around the hearth; donkey cleanly outside the hut
        RegisterCityActor(root, snapshot, "CityFather", fatherMesh, new Vector2(-1.65f, -0.55f), -22f, 0.02f, LivingMotionKindV2.HumanIdle, 0.3f);
        RegisterCityActor(root, snapshot, "CityMother", motherMesh, new Vector2(-2.95f, 1.55f), 58f, 0.02f, LivingMotionKindV2.HumanIdle, 1.5f);
        RegisterCityActor(root, snapshot, "CityChild", childMesh, new Vector2(-1.45f, 1.95f), -134f, 0.02f, LivingMotionKindV2.HumanIdle, 2.7f);
        RegisterCityActor(root, snapshot, "CityDonkey", donkeyMesh, new Vector2(-7.85f, 1.65f), 34f, 0.03f, LivingMotionKindV2.DonkeyIdle, 1.1f);

        Vector2 pastureXZ = new(-9.4f, -4.8f);
        SpawnSheepCluster(root, snapshot, pastureXZ, ref rng);
        _structures.Add(new PlacedCityStructure("Schafweide", "Sonnige Weide (+2 Nahrung, +1 Wolle/Runde)", pastureXZ, 3.0f));

        // 4. Organic framing woodland ring + hopping Hüppelhasen, Frösche, Igel, Libellen & Singvögel
        BuildCityWoodlandRing(root, snapshot, ref rng);
        root.AddChild(_critters.BuildCritters(snapshot, ref rng, densityMultiplier: 1.0f));
        root.AddChild(_birds.BuildBiomeBirds(snapshot, ref rng, densityMultiplier: 1.0f));

        _placedRoot = new Node3D { Name = "CityPlayerPlacedV2" };
        root.AddChild(_placedRoot);

        return root;
    }

    public void UpdateAnimation(double delta)
    {
        _campfire.UpdateAnimation(delta);
        _livingAnim.Update(delta);
        _critters.UpdateAnimation(delta);
        _birds.UpdateAnimation(delta);
    }

    private void RegisterCityActor(
        Node3D parent,
        WorldRenderSnapshotV2 snapshot,
        string name,
        ArrayMesh? mesh,
        Vector2 xz,
        float yawDeg,
        float sink,
        LivingMotionKindV2 motion,
        float phase)
    {
        if (mesh is null) return;
        float y = snapshot.SampleHeight(xz.X, xz.Y) - sink;
        var mi = new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            Position = new Vector3(xz.X, y, xz.Y),
            RotationDegrees = new Vector3(0f, yawDeg, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
        parent.AddChild(mi);
        _livingAnim.Register(mi, motion, phase);
    }

    public bool TryPlaceBuilding(CityBuildingKindV2 kind, Vector2 worldXZ, out string placedMessage)
    {
        placedMessage = string.Empty;
        if (kind == CityBuildingKindV2.None || _placedRoot is null || _citySnapshot is null)
        {
            return false;
        }

        if (worldXZ.Length() > 14.5f)
        {
            placedMessage = "Zu weit außerhalb der Lichtung — bitte näher am Dorf platzieren.";
            return false;
        }

        var rng = new DeterministicRngV2((uint)(Math.Abs(worldXZ.X * 100f) + Math.Abs(worldXZ.Y * 313f) + 77u));
        switch (kind)
        {
            case CityBuildingKindV2.UrHut:
                PlaceMesh(_placedRoot, _citySnapshot, "PlacedUrHut", _hutMesh, worldXZ, yawDeg: rng.Range(-65f, 65f), sink: 0.04f);
                _structures.Add(new PlacedCityStructure("Neue Ur-Hütte", "Organisch platzierte Wohnhütte (+1 Bevölkerung)", worldXZ, 2.2f));
                placedMessage = "Ur-Hütte organisch in der Lichtung errichtet!";
                return true;

            case CityBuildingKindV2.GatheringHall:
                PlaceMesh(_placedRoot, _citySnapshot, "PlacedGatheringHall", _hallMesh, worldXZ, yawDeg: rng.Range(-45f, 45f), sink: 0.05f);
                _structures.Add(new PlacedCityStructure("Versammlungsplatz", "Dorfhalle für Rat & Gemeinschaft (+2 Kultur)", worldXZ, 2.8f));
                placedMessage = "Versammlungsplatz organisch errichtet!";
                return true;

            case CityBuildingKindV2.SheepPasture:
                SpawnSheepCluster(_placedRoot, _citySnapshot, worldXZ, ref rng);
                _structures.Add(new PlacedCityStructure("Schafweide", "Neue Weidefläche (+2 Nahrung/Runde)", worldXZ, 2.4f));
                placedMessage = "Schafweide angelegt!";
                return true;

            default:
                return false;
        }
    }

    public bool TryInspectAt(Vector2 worldXZ, out string info)
    {
        foreach (PlacedCityStructure s in _structures)
        {
            if ((worldXZ - s.WorldXZ).Length() <= s.Radius)
            {
                info = $"{s.Title}: {s.Description}";
                return true;
            }
        }

        info = string.Empty;
        return false;
    }

    private static void BuildRuneRing(Node3D root, WorldRenderSnapshotV2 snapshot, ArrayMesh? runeMesh)
    {
        if (runeMesh is null) return;

        (Vector2 xz, float yawDeg, float scale)[] stones =
        [
            (new(-5.85f,  4.45f),  20f, 0.94f),
            (new(-1.35f,  6.55f), -14f, 0.98f),
            (new( 5.45f,  4.85f), -54f, 0.96f),
            (new( 0.65f, -6.45f),  82f, 1.04f),
        ];

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = runeMesh,
            InstanceCount = stones.Length,
        };
        for (int i = 0; i < stones.Length; i++)
        {
            (Vector2 xz, float yawDeg, float s) = stones[i];
            float y = snapshot.SampleHeight(xz.X, xz.Y) - 0.06f;
            Basis b = Basis.FromEuler(new Vector3(0f, Mathf.DegToRad(yawDeg), 0f)).Scaled(new Vector3(s, s, s));
            mm.SetInstanceTransform(i, new Transform3D(b, new Vector3(xz.X, y, xz.Y)));
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "CityRuneStonesV2",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private void SpawnSheepCluster(Node3D parent, WorldRenderSnapshotV2 snapshot, Vector2 center, ref DeterministicRngV2 rng)
    {
        if (_sheepMesh is null) return;

        Vector2[] offsets = [new(-2.2f, 0.6f), new(-0.4f, -1.2f), new(1.4f, 0.4f), new(0.6f, 1.9f), new(-1.6f, -1.6f), new(2.1f, -0.9f)];
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = _sheepMesh,
            InstanceCount = offsets.Length,
        };
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector2 p = center + offsets[i];
            float y = snapshot.SampleHeight(p.X, p.Y) - 0.02f;
            float s = rng.Range(0.92f, 1.06f);
            Basis b = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f)).Scaled(new Vector3(s, s, s));
            mm.SetInstanceTransform(i, new Transform3D(b, new Vector3(p.X, y, p.Y)));
        }

        parent.AddChild(new MultiMeshInstance3D
        {
            Name = "CitySheepClusterV2",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void BuildCityWoodlandRing(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        (string name, string path, float height, bool birch)[] treeSpecs =
        [
            ("CityPineA",  "res://assets/megakit/Pine_1.gltf",       4.4f, false),
            ("CityPineB",  "res://assets/megakit/Pine_2.gltf",       4.6f, false),
            ("CityBirch",  "res://assets/megakit/CommonTree_2.gltf", 4.1f, true),
            ("CityOak",    "res://assets/megakit/CommonTree_1.gltf", 4.0f, false),
        ];

        foreach ((string name, string path, float height, bool birch) in treeSpecs)
        {
            ArrayMesh? mesh = GlbAssetLoaderV2.LoadMegaKitMesh(
                path,
                new MegaKitLoadOptionsV2(TargetHeight: height, WhiteBarkBirch: birch, GenerateLods: true));
            if (mesh is null) continue;

            var xforms = new List<Transform3D>(18);
            for (int attempt = 0; attempt < 120 && xforms.Count < 14; attempt++)
            {
                float angle = rng.Range(0f, MathF.Tau);
                float radius = rng.Range(14.5f, 24.8f);
                Vector2 p = new(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);

                // Keep south camera sightline wide open
                if (p.Y > 4.5f && MathF.Abs(p.X) < 11.0f) continue;
                if (snapshot.DistanceToDirtPath(p) < 3.0f) continue;

                float y = snapshot.SampleHeight(p.X, p.Y) - 0.14f;
                float s = rng.Range(0.84f, 1.24f);
                Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.03f, 0.03f), rng.Range(0f, MathF.Tau), rng.Range(-0.03f, 0.03f)))
                    .Scaled(new Vector3(s, s * rng.Range(0.94f, 1.15f), s));
                xforms.Add(new Transform3D(b, new Vector3(p.X, y, p.Y)));
            }

            EmitSimpleMultiMesh(root, name, mesh, xforms, castShadows: true);
        }

        // Lush meadow ground cover around clearing perimeter
        (string name, string path, float height, int count)[] cover =
        [
            ("CityGrass",  "res://assets/megakit/Grass_Common_Short.gltf", 0.34f, 110),
            ("CityFlower", "res://assets/megakit/Flower_3_Group.gltf",     0.32f, 44),
            ("CityBush",   "res://assets/megakit/Bush_Common_Flowers.gltf", 0.88f, 16),
            ("CityFern",   "res://assets/megakit/Fern_1.gltf",             0.42f, 36),
        ];

        foreach ((string name, string path, float height, int count) in cover)
        {
            ArrayMesh? mesh = GlbAssetLoaderV2.LoadMegaKitMesh(
                path,
                new MegaKitLoadOptionsV2(TargetHeight: height, ForceAlphaScissor: true, GenerateLods: false));
            if (mesh is null) continue;

            var xforms = new List<Transform3D>(count);
            for (int attempt = 0; attempt < count * 4 && xforms.Count < count; attempt++)
            {
                float x = rng.Range(-21.5f, 21.5f);
                float z = rng.Range(-21.5f, 16.0f);
                var p = new Vector2(x, z);
                if (p.Length() < 7.2f || snapshot.DistanceToDirtPath(p) < 2.2f) continue;
                if ((p - new Vector2(-5.25f, -0.95f)).Length() < 3.8f) continue;
                if ((p - new Vector2(6.45f, -3.65f)).Length() < 4.6f) continue;

                float y = snapshot.SampleHeight(x, z) - 0.02f;
                float s = rng.Range(0.76f, 1.28f);
                Basis b = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f)).Scaled(new Vector3(s, s, s));
                xforms.Add(new Transform3D(b, new Vector3(x, y, z)));
            }

            EmitSimpleMultiMesh(root, name, mesh, xforms, castShadows: false);
        }
    }

    private static void PlaceMesh(Node3D parent, WorldRenderSnapshotV2 snapshot, string name, ArrayMesh? mesh, Vector2 xz, float yawDeg, float sink)
    {
        if (mesh is null) return;
        float y = snapshot.SampleHeight(xz.X, xz.Y) - sink;
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            Position = new Vector3(xz.X, y, xz.Y),
            RotationDegrees = new Vector3(0f, yawDeg, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void EmitSimpleMultiMesh(Node3D root, string name, ArrayMesh mesh, List<Transform3D> xforms, bool castShadows)
    {
        if (xforms.Count == 0) return;
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = mesh,
            InstanceCount = xforms.Count,
        };
        for (int i = 0; i < xforms.Count; i++) mm.SetInstanceTransform(i, xforms[i]);
        root.AddChild(new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = mm,
            LodBias = 0.55f,
            CastShadow = castShadows
                ? GeometryInstance3D.ShadowCastingSetting.On
                : GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static float Smoothstep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - (2f * t));
    }
}
