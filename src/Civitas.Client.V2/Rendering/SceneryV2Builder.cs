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
        BuildSheepFlock(root, snapshot);
        BuildWorldFeatures(root, snapshot);
        StylizedCliffsAndPropsV2Builder.BuildAllCliffsAndProps(root, snapshot, ref rng);
        StylizedFoliageV2Builder.BuildAllFoliage(root, snapshot, ref rng);

        return root;
    }

    public void UpdateAnimation(double delta) => _campfire.UpdateAnimation(delta);

    private static void BuildHeroSettlementAndFamily(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        var heroes = new Node3D { Name = "NordicHeroesV2" };
        root.AddChild(heroes);

        // Ur-Siedlung: Nordic A-Frame Hide Hut facing the campfire clearing
        PlaceHeroGlb(heroes, snapshot, "NordicHut", "res://assets/models/trellis_nordic_hut.glb",
            snapshot.SettlementCenterXZ, targetHeight: 2.65f, yawDeg: 40f, sink: 0.05f);

        // Settler Family + Pack Donkey arriving along the sunlit left dirt path (B2 composition)
        PlaceHeroGlb(heroes, snapshot, "SettlerFather", "res://assets/models/trellis_nordic_father.glb",
            new Vector2(-6.15f, 1.55f), targetHeight: 1.52f, yawDeg: 54f, sink: 0.02f);

        PlaceHeroGlb(heroes, snapshot, "SettlerMother", "res://assets/models/trellis_nordic_mother.glb",
            new Vector2(-5.25f, 1.25f), targetHeight: 1.38f, yawDeg: 68f, sink: 0.02f);

        PlaceHeroGlb(heroes, snapshot, "SettlerChild", "res://assets/models/trellis_nordic_child.glb",
            new Vector2(-4.72f, 1.82f), targetHeight: 0.92f, yawDeg: 44f, sink: 0.02f);

        PlaceHeroGlb(heroes, snapshot, "SettlerDonkey", "res://assets/models/trellis_nordic_donkey.glb",
            new Vector2(-3.65f, 0.35f), targetHeight: 1.28f, yawDeg: 62f, sink: 0.03f);
    }

    private static void BuildSheepFlock(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        ArrayMesh? sheepMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models/trellis_nordic_sheep.glb",
            GlbAssetLoaderV2.BrightWoolCalibration with { TargetHeight = 0.78f });
        if (sheepMesh is null)
        {
            return;
        }

        // Cozy flock of 6 sheep grazing on the sunny meadow behind the family (B2 composition)
        (Vector2 xz, float yawDeg, float scale)[] flock =
        [
            (new(-6.85f, -1.65f), 28f,  1.02f),
            (new(-5.95f, -2.35f), 82f,  0.96f),
            (new(-5.15f, -1.75f), -42f, 1.04f),
            (new(-6.20f, -0.95f), 115f, 0.94f),
            (new(-4.55f, -2.50f), 14f,  0.98f),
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
            Name = "GrazingSheepFlockV2",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void BuildWorldFeatures(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        var group = new Node3D { Name = "WorldFeaturesV2" };
        root.AddChild(group);

        int idx = 0;
        foreach (WorldFeatureV2 feature in snapshot.Features)
        {
            string path = feature.Kind switch
            {
                PropKindV2.IronOre => "res://assets/models/trellis_nordic_iron_ore.glb",
                PropKindV2.Wheat => "res://assets/models/trellis_nordic_wheat.glb",
                PropKindV2.Stag => "res://assets/models/trellis_nordic_stag.glb",
                PropKindV2.Wolf => "res://assets/models/trellis_nordic_wolf.glb",
                _ => "res://assets/models/trellis_nordic_stag.glb",
            };

            GlbCalibrationV2 cal = GlbAssetLoaderV2.OrganicDefault with { TargetHeight = feature.TargetHeight };
            ArrayMesh? mesh = GlbAssetLoaderV2.LoadCalibratedMesh(path, cal);
            if (mesh is null)
            {
                continue;
            }

            float y = snapshot.SampleHeight(feature.WorldXZ.X, feature.WorldXZ.Y) - 0.04f;
            group.AddChild(new MeshInstance3D
            {
                Name = $"{feature.Kind}_{idx++}",
                Mesh = mesh,
                Position = new Vector3(feature.WorldXZ.X, y, feature.WorldXZ.Y),
                Rotation = new Vector3(0f, feature.YawRadians, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });
        }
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
        GlbCalibrationV2 cal = GlbAssetLoaderV2.OrganicDefault with { TargetHeight = targetHeight };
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
