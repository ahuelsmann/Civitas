using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal static class StylizedCampPropsV2Builder
{
    public static void BuildWoodenPlankFord(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        var fordRoot = new Node3D { Name = "WoodenPlankFordV2" };
        root.AddChild(fordRoot);

        Vector2 start = new(4.55f, -2.05f);
        Vector2 end = new(8.05f, -1.75f);
        Vector2 dir = (end - start).Normalized();
        float yaw = MathF.Atan2(dir.X, dir.Y);
        float yWater = snapshot.WaterLevel + 0.08f;

        StandardMaterial3D plankMat = CreatePaintedWoodMaterial(new Color(0.96f, 0.84f, 0.68f), roughness: 0.85f);
        StandardMaterial3D supportMat = CreatePaintedWoodMaterial(new Color(0.74f, 0.62f, 0.50f), roughness: 0.88f);

        float totalLen = (end - start).Length();
        Vector2 mid = (start + end) * 0.5f;
        Vector2 perp = new(-dir.Y, dir.X);

        var runnerMesh = new CylinderMesh
        {
            TopRadius = 0.075f,
            BottomRadius = 0.085f,
            Height = totalLen + 0.35f,
            RadialSegments = 8,
            Material = supportMat,
        };
        foreach (float offset in new[] { -0.34f, 0.34f })
        {
            Vector2 p = mid + (perp * offset);
            fordRoot.AddChild(new MeshInstance3D
            {
                Mesh = runnerMesh,
                Position = new Vector3(p.X, yWater - 0.05f, p.Y),
                Rotation = new Vector3(MathF.PI * 0.5f, yaw, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });
        }

        var plankMesh = new BoxMesh
        {
            Size = new Vector3(1.18f, 0.09f, 0.32f),
            Material = plankMat,
        };
        const int plankCount = 7;
        var plankMm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = plankMesh,
            InstanceCount = plankCount,
        };
        for (int i = 0; i < plankCount; i++)
        {
            float t = i / (float)(plankCount - 1);
            Vector2 pos = start.Lerp(end, t);
            float arch = MathF.Sin(t * MathF.PI) * 0.06f;
            float slightTilt = ((i % 2) == 0 ? 1f : -1f) * 0.025f;
            Basis b = Basis.FromEuler(new Vector3(slightTilt, yaw + (((i % 3) - 1) * 0.03f), 0f));
            plankMm.SetInstanceTransform(i, new Transform3D(b, new Vector3(pos.X, yWater + 0.04f + arch, pos.Y)));
        }

        fordRoot.AddChild(new MultiMeshInstance3D
        {
            Name = "FordPlanksMultiMeshV2",
            Multimesh = plankMm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    public static void BuildCampProps(Node3D root, WorldRenderSnapshotV2 snapshot) =>
        BuildCampPropsAt(root, snapshot, snapshot.CampfireXZ);

    public static void BuildCampPropsAt(Node3D root, WorldRenderSnapshotV2 snapshot, Vector2 fireXZ)
    {
        var props = new Node3D { Name = "NordicCampPropsV2" };
        root.AddChild(props);

        StandardMaterial3D timberLight = CreatePaintedWoodMaterial(new Color(1.02f, 0.90f, 0.74f), roughness: 0.84f);
        StandardMaterial3D timberDark = CreatePaintedWoodMaterial(new Color(0.76f, 0.64f, 0.52f), roughness: 0.88f);

        BuildSplitLogBench(props, snapshot, fireXZ + new Vector2(1.05f, -0.78f), yawDeg: 36f, timberLight, timberDark);
        BuildSplitLogBench(props, snapshot, fireXZ + new Vector2(1.48f, 0.25f), yawDeg: 92f, timberLight, timberDark);
        BuildSplitLogBench(props, snapshot, fireXZ + new Vector2(0.72f, 1.25f), yawDeg: 146f, timberLight, timberDark);
    }

    internal static StandardMaterial3D CreatePaintedWoodMaterial(Color tint, float roughness)
    {
        ImageTexture? barkAlbedo = GlbAssetLoaderV2.LoadTexture2D("res://assets/megakit/Bark_NormalTree.png");
        ImageTexture? barkNormal = GlbAssetLoaderV2.LoadTexture2D("res://assets/megakit/Bark_NormalTree_Normal.png");

        var mat = new StandardMaterial3D
        {
            AlbedoColor = tint,
            AlbedoTexture = barkAlbedo,
            NormalEnabled = barkNormal is not null,
            NormalTexture = barkNormal,
            NormalScale = 0.75f,
            Roughness = roughness,
            Metallic = 0.0f,
            DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            Uv1Scale = new Vector3(1.5f, 1.5f, 1.5f),
        };
        return mat;
    }

    private static void BuildSplitLogBench(
        Node3D parent,
        WorldRenderSnapshotV2 snapshot,
        Vector2 xz,
        float yawDeg,
        Material topMat,
        Material legMat)
    {
        float y = snapshot.SampleHeight(xz.X, xz.Y);
        var bench = new Node3D
        {
            Name = "SplitLogBench",
            Position = new Vector3(xz.X, y, xz.Y),
            RotationDegrees = new Vector3(0f, yawDeg, 0f),
        };
        parent.AddChild(bench);

        bench.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(1.12f, 0.11f, 0.34f), Material = topMat },
            Position = new Vector3(0f, 0.32f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });

        var legMesh = new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.10f, Height = 0.28f, RadialSegments = 7, Material = legMat };
        foreach (float lx in new[] { -0.36f, 0.36f })
        {
            bench.AddChild(new MeshInstance3D
            {
                Mesh = legMesh,
                Position = new Vector3(lx, 0.14f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });
        }
    }
}
