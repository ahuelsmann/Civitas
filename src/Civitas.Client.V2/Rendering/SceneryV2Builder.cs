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

        // Warm storybook family conversation circle around the hut entrance & hearth clearing
        PlaceHeroGlb(heroes, snapshot, "B2SettlerFather", "res://assets/models_b2/b2_father_lod0.glb",
            new Vector2(0.25f, 0.45f), targetHeight: 1.56f, yawDeg: -28f, sink: 0.02f);

        PlaceHeroGlb(heroes, snapshot, "B2SettlerMother", "res://assets/models_b2/b2_mother_lod0.glb",
            new Vector2(-1.52f, 2.05f), targetHeight: 1.46f, yawDeg: 62f, sink: 0.02f);

        PlaceHeroGlb(heroes, snapshot, "B2SettlerChild", "res://assets/models_b2/b2_child_lod0.glb",
            new Vector2(-0.18f, 1.98f), targetHeight: 1.02f, yawDeg: 45f, sink: 0.02f);

        // Pack donkey resting casually beside the left side of the Ur-Huette along the winding dirt path
        PlaceHeroGlb(heroes, snapshot, "B2PackDonkey", "res://assets/models_b2/b2_donkey_lod0.glb",
            new Vector2(-3.95f, 0.45f), targetHeight: 1.32f, yawDeg: 36f, sink: 0.03f);
    }

    private static void BuildRuneStoneRing(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        ArrayMesh? runeMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_runestone_lod0.glb",
            GlbAssetLoaderV2.SunlitStoneB2 with { TargetHeight = 1.56f });
        if (runeMesh is null)
        {
            return;
        }

        // 4 varied-scale/proportion carved mossy granite rune stones framing the sunlit hearth clearing
        // Angled organically around the hearth while catching warm morning sunlight
        (Vector2 xz, float yawDeg, Vector3 scale, float leanX, float leanZ)[] stones =
        [
            (new(-2.95f,  1.50f),  16f, new(0.92f, 0.86f, 0.88f),  3.2f, -2.5f),
            (new(-1.85f,  3.65f), -18f, new(1.04f, 0.94f, 0.96f), -2.8f,  3.4f),
            (new( 2.35f,  2.75f), -56f, new(0.88f, 1.04f, 0.92f),  3.6f,  2.2f),
            (new( 2.65f, -0.85f), -78f, new(1.08f, 1.12f, 1.00f), -2.4f, -3.5f),
        ];

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = runeMesh,
            InstanceCount = stones.Length,
        };

        var stonePositions = new Vector2[stones.Length];
        for (int i = 0; i < stones.Length; i++)
        {
            (Vector2 xz, float yawDeg, Vector3 s, float leanX, float leanZ) = stones[i];
            stonePositions[i] = xz;
            float y = snapshot.SampleHeight(xz.X, xz.Y) - 0.08f;
            Basis b = Basis.FromEuler(new Vector3(Mathf.DegToRad(leanX), Mathf.DegToRad(yawDeg), Mathf.DegToRad(leanZ)))
                .Scaled(s);
            mm.SetInstanceTransform(i, new Transform3D(b, new Vector3(xz.X, y, xz.Y)));
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "B2RuneStonesMultiMeshV2",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });

        BuildRuneStoneBaseAccents(root, snapshot, stonePositions);
    }

    private static void BuildRuneStoneBaseAccents(Node3D root, WorldRenderSnapshotV2 snapshot, Vector2[] stonePositions)
    {
        ArrayMesh? pebbleMesh = GlbAssetLoaderV2.LoadMegaKitMesh(
            "res://assets/megakit/Pebble_Round_2.gltf",
            new MegaKitLoadOptionsV2(TargetHeight: 0.085f, GenerateLods: false));
        ArrayMesh? grassMesh = GlbAssetLoaderV2.LoadMegaKitMesh(
            "res://assets/megakit/Grass_Common_Short.gltf",
            new MegaKitLoadOptionsV2(TargetHeight: 0.28f, ForceAlphaScissor: true, GenerateLods: false));

        var pebbleXforms = new List<Transform3D>(stonePositions.Length * 3);
        var grassXforms = new List<Transform3D>(stonePositions.Length * 3);

        for (int i = 0; i < stonePositions.Length; i++)
        {
            Vector2 c = stonePositions[i];
            for (int k = 0; k < 3; k++)
            {
                float a = (i * 1.37f) + (k * 2.15f);
                Vector2 pPebble = c + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * (0.38f + (k * 0.06f)));
                float yP = snapshot.SampleHeight(pPebble.X, pPebble.Y) - 0.015f;
                float sP = 0.78f + ((k % 2) * 0.30f);
                Basis bP = Basis.FromEuler(new Vector3(0f, a, 0f)).Scaled(new Vector3(sP, sP * 0.85f, sP));
                pebbleXforms.Add(new Transform3D(bP, new Vector3(pPebble.X, yP, pPebble.Y)));

                float aG = a + 0.85f;
                Vector2 pGrass = c + (new Vector2(MathF.Cos(aG), MathF.Sin(aG)) * (0.44f + (k * 0.07f)));
                float yG = snapshot.SampleHeight(pGrass.X, pGrass.Y) - 0.02f;
                float sG = 0.80f + ((k % 3) * 0.15f);
                Basis bG = Basis.FromEuler(new Vector3(0f, aG, 0f)).Scaled(new Vector3(sG, sG, sG));
                grassXforms.Add(new Transform3D(bG, new Vector3(pGrass.X, yG, pGrass.Y)));
            }
        }

        if (pebbleMesh is not null)
        {
            var mmP = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = pebbleMesh, InstanceCount = pebbleXforms.Count };
            for (int i = 0; i < pebbleXforms.Count; i++)
            {
                mmP.SetInstanceTransform(i, pebbleXforms[i]);
            }

            root.AddChild(new MultiMeshInstance3D { Name = "RuneStoneBasePebblesV2", Multimesh = mmP, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }

        if (grassMesh is not null)
        {
            var mmG = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = grassMesh, InstanceCount = grassXforms.Count };
            for (int i = 0; i < grassXforms.Count; i++)
            {
                mmG.SetInstanceTransform(i, grassXforms[i]);
            }

            root.AddChild(new MultiMeshInstance3D { Name = "RuneStoneBaseGrassV2", Multimesh = mmG, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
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

        // Loose, natural grazing meadow cluster of 6 fluffy white B2 sheep on the sunlit grass
        (Vector2 xz, float yawDeg, float scale)[] flock =
        [
            (new(-8.20f, -1.40f),   22f, 1.02f),
            (new(-7.15f, -2.15f),   68f, 0.96f),
            (new(-5.65f, -3.45f), -115f, 1.04f),
            (new(-4.40f, -2.85f),  -48f, 0.94f),
            (new(-6.35f, -0.55f),  105f, 0.98f),
            (new(-7.45f, -3.35f),  -16f, 1.00f),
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
