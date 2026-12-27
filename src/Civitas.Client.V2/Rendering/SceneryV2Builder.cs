using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal sealed class SceneryV2Builder
{
    private readonly CampfireV2Builder _campfire = new();

    public Node3D BuildScenery(WorldRenderSnapshotV2 snapshot)
    {
        var root = new Node3D { Name = "SceneryV2" };
        var rng = new DeterministicRngV2(2026105u);

        BuildCampfireAshDisc(root, snapshot);
        root.AddChild(_campfire.BuildCampfire(snapshot));
        BuildHeroSettlementAndFamily(root, snapshot);
        BuildRuneStoneRing(root, snapshot);
        BuildSheepFlock(root, snapshot);
        StylizedCliffsAndPropsV2Builder.BuildAllCliffsAndProps(root, snapshot, ref rng);
        StylizedFoliageV2Builder.BuildAllFoliage(root, snapshot, ref rng);

        // Release temporary glTF import buffers/textures immediately
        GC.Collect();
        GC.WaitForPendingFinalizers();

        return root;
    }

    public void UpdateAnimation(double delta) => _campfire.UpdateAnimation(delta);

    private static void BuildHeroSettlementAndFamily(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        var heroes = new Node3D { Name = "B2HeroesV2" };
        root.AddChild(heroes);

        // Hero camp centerpiece: sunlit B2 A-frame hide-and-timber hut facing the campfire clearing
        PlaceHeroGlb(heroes, snapshot, "B2NordicHut", "res://assets/models_b2/b2_hut_lod0.glb",
            snapshot.SettlementCenterXZ, targetHeight: 2.65f, yawDeg: 50f, sink: 0.04f);

        // Warm settler couple + pack donkey standing along the winding sunlit dirt path
        PlaceHeroGlb(heroes, snapshot, "B2SettlerFather", "res://assets/models_b2/b2_father_lod0.glb",
            new Vector2(-5.75f, 1.55f), targetHeight: 1.58f, yawDeg: 58f, sink: 0.02f);

        PlaceHeroGlb(heroes, snapshot, "B2SettlerMother", "res://assets/models_b2/b2_mother_lod0.glb",
            new Vector2(-4.75f, 1.25f), targetHeight: 1.48f, yawDeg: 68f, sink: 0.02f);

        PlaceHeroGlb(heroes, snapshot, "B2PackDonkey", "res://assets/models_b2/b2_donkey_lod0.glb",
            new Vector2(-3.80f, 0.65f), targetHeight: 1.32f, yawDeg: 42f, sink: 0.03f);
    }

    private static void BuildRuneStoneRing(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        ArrayMesh? runeMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_runestone_lod0.glb",
            GlbAssetLoaderV2.SunlitStoneB2 with { TargetHeight = 1.62f });
        if (runeMesh is null)
        {
            return;
        }

        // 5 varied-scale/yaw carved mossy rune stones framing the sunlit hearth clearing
        (Vector2 xz, float yawDeg, float scale, float leanDeg)[] stones =
        [
            (new(-2.90f, 1.45f),  28f, 0.92f,  3.0f),
            (new(-0.90f, 3.15f),  14f, 0.88f, -2.5f),
            (new(2.25f,  2.95f), -26f, 0.96f,  2.5f),
            (new(3.25f,  0.90f), -58f, 0.90f, -3.0f),
            (new(2.40f, -0.95f), -32f, 1.02f,  2.0f),
        ];

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = runeMesh,
            InstanceCount = stones.Length,
        };

        for (int i = 0; i < stones.Length; i++)
        {
            (Vector2 xz, float yawDeg, float s, float leanDeg) = stones[i];
            float y = snapshot.SampleHeight(xz.X, xz.Y) - 0.06f;
            Basis b = Basis.FromEuler(new Vector3(Mathf.DegToRad(leanDeg), Mathf.DegToRad(yawDeg), Mathf.DegToRad(leanDeg * 0.4f)))
                .Scaled(new Vector3(s, s, s));
            mm.SetInstanceTransform(i, new Transform3D(b, new Vector3(xz.X, y, xz.Y)));
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "B2RuneStonesMultiMeshV2",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void BuildSheepFlock(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        ArrayMesh? sheepMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_sheep_lod0.glb",
            GlbAssetLoaderV2.BrightWoolB2 with { TargetHeight = 0.84f });
        if (sheepMesh is null)
        {
            return;
        }

        // Flock of 6 fluffy white B2 sheep grazing on the sunlit meadow above the family
        (Vector2 xz, float yawDeg, float scale)[] flock =
        [
            (new(-6.85f, -1.65f),  28f, 1.02f),
            (new(-5.95f, -2.35f),  82f, 0.96f),
            (new(-5.15f, -1.75f), -42f, 1.04f),
            (new(-6.20f, -0.95f), 115f, 0.94f),
            (new(-4.55f, -2.50f),  14f, 0.98f),
            (new(-5.30f, -3.15f), -75f, 1.00f),
        ];

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = sheepMesh,
            InstanceCount = flock.Length,
        };

        for (int i = 0; i < flock.Length; i++)
        {
            (Vector2 xz, float yawDeg, float s) = flock[i];
            float y = snapshot.SampleHeight(xz.X, xz.Y) - 0.02f;
            Basis b = Basis.FromEuler(new Vector3(0f, Mathf.DegToRad(yawDeg), 0f)).Scaled(new Vector3(s, s, s));
            mm.SetInstanceTransform(i, new Transform3D(b, new Vector3(xz.X, y, xz.Y)));
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "B2GrazingSheepFlockV2",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void PlaceHeroGlb(
        Node3D parent,
        WorldRenderSnapshotV2 snapshot,
        string name,
        string resPath,
        Vector2 xz,
        float targetHeight,
        float yawDeg,
        float sink)
    {
        GlbCalibrationV2 cal = GlbAssetLoaderV2.HeroB2Default with { TargetHeight = targetHeight };
        ArrayMesh? mesh = GlbAssetLoaderV2.LoadCalibratedMesh(resPath, cal);
        if (mesh is null)
        {
            return;
        }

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

    private static void BuildCampfireAshDisc(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        const int segments = 20;
        const float radius = 0.88f;
        const float yOffset = 0.022f;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        Vector2 centerXZ = snapshot.CampfireXZ;
        Vector3 centerPos = new(centerXZ.X, snapshot.SampleHeight(centerXZ.X, centerXZ.Y) + yOffset, centerXZ.Y);
        var ashCenter = new Color(0.16f, 0.13f, 0.11f, 0.85f);
        var ashEdge = new Color(0.16f, 0.13f, 0.11f, 0.0f);

        for (int i = 0; i < segments; i++)
        {
            float a0 = i * MathF.Tau / segments;
            float a1 = (i + 1) * MathF.Tau / segments;
            Vector2 p0 = centerXZ + (new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius);
            Vector2 p1 = centerXZ + (new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius);

            st.SetColor(ashCenter);
            st.SetNormal(Vector3.Up);
            st.AddVertex(centerPos);

            st.SetColor(ashEdge);
            st.SetNormal(Vector3.Up);
            st.AddVertex(new Vector3(p0.X, snapshot.SampleHeight(p0.X, p0.Y) + yOffset, p0.Y));

            st.SetColor(ashEdge);
            st.SetNormal(Vector3.Up);
            st.AddVertex(new Vector3(p1.X, snapshot.SampleHeight(p1.X, p1.Y) + yOffset, p1.Y));
        }

        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.95f,
            Metallic = 0f,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };

        root.AddChild(new MeshInstance3D
        {
            Name = "CampfireAshDecalV2",
            Mesh = st.Commit(),
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }
}
