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

        BuildGroundDecals(root, snapshot);
        BuildSteppingStones(root, snapshot, ref rng);
        root.AddChild(_campfire.BuildCampfire(snapshot));
        BuildHeroSettlementAndFamily(root, snapshot);
        BuildWorldFeatures(root, snapshot);
        BuildInstancedPines(root, snapshot, ref rng);
        BuildInstancedBoulders(root, snapshot, ref rng);
        BuildInstancedGrassTufts(root, snapshot, ref rng);
        BuildInstancedPebbles(root, snapshot, ref rng);

        return root;
    }

    public void UpdateAnimation(double delta) => _campfire.UpdateAnimation(delta);

    private static void BuildHeroSettlementAndFamily(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        var heroes = new Node3D { Name = "NordicHeroesV2" };
        root.AddChild(heroes);

        // Ur-Siedlung: Nordic Hut + Megalith Stone Circle
        PlaceHeroGlb(heroes, snapshot, "NordicHut", "res://assets/models/trellis_nordic_hut.glb",
            snapshot.SettlementCenterXZ, targetHeight: 2.55f, yawDeg: 32f, sink: 0.06f);

        PlaceHeroGlb(heroes, snapshot, "NordicMegalith", "res://assets/models/trellis_nordic_megalith.glb",
            snapshot.MegalithXZ, targetHeight: 2.85f, yawDeg: -22f, sink: 0.08f);

        // Settler-Family gathered warmly around the campfire (mirroring Style 4 composition)
        Vector2 fire = snapshot.CampfireXZ;
        PlaceHeroGlb(heroes, snapshot, "SettlerFather", "res://assets/models/trellis_nordic_father.glb",
            fire + new Vector2(1.05f, -0.55f), targetHeight: 1.48f, yawDeg: -132f, sink: 0.02f);

        PlaceHeroGlb(heroes, snapshot, "SettlerMother", "res://assets/models/trellis_nordic_mother.glb",
            fire + new Vector2(1.42f, 0.55f), targetHeight: 1.32f, yawDeg: -102f, sink: 0.02f);

        PlaceHeroGlb(heroes, snapshot, "SettlerChild", "res://assets/models/trellis_nordic_child.glb",
            fire + new Vector2(0.88f, 0.72f), targetHeight: 0.88f, yawDeg: -80f, sink: 0.02f);

        PlaceHeroGlb(heroes, snapshot, "SettlerDonkey", "res://assets/models/trellis_nordic_donkey.glb",
            fire + new Vector2(-1.68f, 0.78f), targetHeight: 1.18f, yawDeg: 62f, sink: 0.03f);

        PlaceHeroGlb(heroes, snapshot, "SettlerSheep", "res://assets/models/trellis_nordic_sheep.glb",
            fire + new Vector2(-1.05f, 1.45f), targetHeight: 0.72f, yawDeg: 35f, sink: 0.02f);
    }

    private static void BuildWorldFeatures(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        var group = new Node3D { Name = "WorldFeaturesV2" };
        root.AddChild(group);

        int idx = 0;
        foreach (WorldFeatureV2 feature in snapshot.Features)
        {
            (string path, GlbCalibrationV2 cal) = feature.Kind switch
            {
                PropKindV2.IronOre => ("res://assets/models/trellis_nordic_iron_ore.glb",
                    GlbAssetLoaderV2.IronOreCalibration with { TargetHeight = feature.TargetHeight }),
                PropKindV2.Wheat => ("res://assets/models/trellis_nordic_wheat.glb",
                    GlbAssetLoaderV2.OrganicDefault with { TargetHeight = feature.TargetHeight }),
                PropKindV2.Stag => ("res://assets/models/trellis_nordic_stag.glb",
                    GlbAssetLoaderV2.OrganicDefault with { TargetHeight = feature.TargetHeight }),
                PropKindV2.Wolf => ("res://assets/models/trellis_nordic_wolf.glb",
                    GlbAssetLoaderV2.OrganicDefault with { TargetHeight = feature.TargetHeight }),
                _ => ("res://assets/models/trellis_nordic_wheat.glb",
                    GlbAssetLoaderV2.OrganicDefault with { TargetHeight = feature.TargetHeight }),
            };

            ArrayMesh? mesh = GlbAssetLoaderV2.LoadCalibratedMesh(path, cal);
            if (mesh is null)
            {
                continue;
            }

            float y = snapshot.SampleHeight(feature.WorldXZ.X, feature.WorldXZ.Y) - 0.05f;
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

    private static void BuildInstancedPines(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ArrayMesh? pineMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models/cc0_style4_nordic_pine.glb",
            GlbAssetLoaderV2.OrganicDefault with { TargetHeight = 4.2f });
        if (pineMesh is null)
        {
            return;
        }

        var transforms = new List<Transform3D>(150);
        for (int attempt = 0; attempt < 950 && transforms.Count < 138; attempt++)
        {
            float x = rng.Range(-28.0f, 28.0f);
            float z = rng.Range(-26.0f, 26.0f);

            if ((new Vector2(x, z) - snapshot.CampfireXZ).Length() < 6.0f ||
                (new Vector2(x, z) - snapshot.SettlementCenterXZ).Length() < 5.2f ||
                (new Vector2(x, z) - snapshot.MegalithXZ).Length() < 4.4f)
            {
                continue;
            }

            if (z > 1.8f && z < 12.0f && x > -4.0f && x < 4.8f)
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel + 0.45f || h > 6.8f)
            {
                continue;
            }

            Vector3 normal = snapshot.SampleNormal(x, z);
            if (normal.Y < 0.74f)
            {
                continue;
            }

            float scale = rng.Range(0.78f, 1.38f);
            float yaw = rng.Range(0f, MathF.Tau);
            Basis basis = Basis.FromEuler(new Vector3(rng.Range(-0.04f, 0.04f), yaw, rng.Range(-0.04f, 0.04f)))
                .Scaled(new Vector3(scale, scale, scale));
            transforms.Add(new Transform3D(basis, new Vector3(x, h - 0.16f, z)));
        }

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = pineMesh,
            InstanceCount = transforms.Count,
        };
        for (int i = 0; i < transforms.Count; i++)
        {
            mm.SetInstanceTransform(i, transforms[i]);
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "NordicPinesMultiMeshV2",
            Multimesh = mm,
            LodBias = 0.72f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void BuildInstancedBoulders(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ArrayMesh? boulderMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models/cc0_style4_mossy_boulder.glb",
            GlbAssetLoaderV2.OrganicDefault with { TargetHeight = 1.25f });
        if (boulderMesh is null)
        {
            return;
        }

        var transforms = new List<Transform3D>(100);
        for (int attempt = 0; attempt < 650 && transforms.Count < 88; attempt++)
        {
            float x = rng.Range(-26.0f, 26.0f);
            float z = rng.Range(-24.0f, 24.0f);

            if ((new Vector2(x, z) - snapshot.CampfireXZ).Length() < 5.6f ||
                (new Vector2(x, z) - snapshot.SettlementCenterXZ).Length() < 5.2f ||
                (new Vector2(x, z) - snapshot.MegalithXZ).Length() < 4.5f)
            {
                continue;
            }

            if (z > 1.0f && z < 12.5f && x > -5.0f && x < 5.5f)
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel - 0.10f)
            {
                continue;
            }

            float scale = rng.Range(0.45f, 1.12f);
            Basis basis = Basis.FromEuler(new Vector3(rng.Range(-0.18f, 0.18f), rng.Range(0f, MathF.Tau), rng.Range(-0.18f, 0.18f)))
                .Scaled(new Vector3(scale * rng.Range(0.85f, 1.25f), scale * rng.Range(0.7f, 1.1f), scale));
            transforms.Add(new Transform3D(basis, new Vector3(x, h - (0.24f * scale), z)));
        }

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = boulderMesh,
            InstanceCount = transforms.Count,
        };
        for (int i = 0; i < transforms.Count; i++)
        {
            mm.SetInstanceTransform(i, transforms[i]);
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "MossyBouldersMultiMeshV2",
            Multimesh = mm,
            LodBias = 0.78f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void BuildInstancedGrassTufts(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ArrayMesh tuftMesh = BuildOrganicGrassClusterMesh();
        var grassShader = GD.Load<Shader>("res://Shaders/grass_v2.gdshader");
        var grassMat = new ShaderMaterial { Shader = grassShader };

        var transforms = new List<Transform3D>(920);
        for (int attempt = 0; attempt < 3000 && transforms.Count < 880; attempt++)
        {
            float x = rng.Range(-21.0f, 21.0f);
            float z = rng.Range(-19.0f, 19.0f);

            // Keep damp bare trodden earth clear immediately around the campfire hearth
            if ((new Vector2(x, z) - snapshot.CampfireXZ).Length() < 2.25f)
            {
                continue;
            }

            // Keep directly inside the hut footprint clear
            if ((new Vector2(x, z) - snapshot.SettlementCenterXZ).Length() < 1.55f)
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel + 0.14f || h > 4.6f)
            {
                continue;
            }

            Vector3 normal = snapshot.SampleNormal(x, z);
            if (normal.Y < 0.78f)
            {
                continue;
            }

            float scale = rng.Range(0.72f, 1.38f);
            Basis basis = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f))
                .Scaled(new Vector3(scale * rng.Range(0.9f, 1.25f), scale * rng.Range(0.75f, 1.15f), scale));
            transforms.Add(new Transform3D(basis, new Vector3(x, h - 0.03f, z)));
        }

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = tuftMesh,
            InstanceCount = transforms.Count,
        };
        for (int i = 0; i < transforms.Count; i++)
        {
            mm.SetInstanceTransform(i, transforms[i]);
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "NordicGrassTuftsMultiMeshV2",
            Multimesh = mm,
            MaterialOverride = grassMat,
            VisibilityRangeEnd = 42.0f,
            VisibilityRangeEndMargin = 6.0f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static ArrayMesh BuildOrganicGrassClusterMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // 8 lower-profile, curved Nordic moss/fern/grass blades fanning outward in a lush rosette
        for (int b = 0; b < 8; b++)
        {
            float angle = (b * MathF.Tau / 8f) + ((b % 2) * 0.22f);
            float cos = MathF.Cos(angle);
            float sin = MathF.Sin(angle);
            Vector3 radial = new(cos, 0f, sin);
            Vector3 right = new(-sin, 0f, cos);
            Vector3 basePos = radial * (0.04f + ((b % 3) * 0.03f));

            float halfW = 0.048f;
            float midH = 0.11f + ((b % 2) * 0.035f);
            float tipH = 0.19f + ((b % 3) * 0.045f);

            Vector3 bL = basePos - (right * halfW);
            Vector3 bR = basePos + (right * halfW);
            Vector3 mL = basePos + (radial * 0.09f) - (right * (halfW * 0.65f)) + new Vector3(0f, midH, 0f);
            Vector3 mR = basePos + (radial * 0.09f) + (right * (halfW * 0.65f)) + new Vector3(0f, midH, 0f);
            Vector3 tip = basePos + (radial * 0.21f) + new Vector3(0f, tipH, 0f);

            // Lower quad segment
            AddGrassVert(st, bL, 0f, 0f);
            AddGrassVert(st, bR, 1f, 0f);
            AddGrassVert(st, mL, 0f, 0.55f);

            AddGrassVert(st, bR, 1f, 0f);
            AddGrassVert(st, mR, 1f, 0.55f);
            AddGrassVert(st, mL, 0f, 0.55f);

            // Curved overhanging tip triangle
            AddGrassVert(st, mL, 0f, 0.55f);
            AddGrassVert(st, mR, 1f, 0.55f);
            AddGrassVert(st, tip, 0.5f, 1.0f);
        }

        return st.Commit();
    }

    private static void AddGrassVert(SurfaceTool st, Vector3 pos, float u, float v)
    {
        st.SetNormal(Vector3.Up);
        st.SetUV(new Vector2(u, v));
        st.AddVertex(pos);
    }

    private static void BuildInstancedPebbles(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        var pebbleMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.28f, 0.31f, 0.30f),
            Roughness = 0.90f,
            Metallic = 0f,
        };
        var pebbleMesh = new SphereMesh
        {
            Radius = 0.11f,
            Height = 0.10f,
            RadialSegments = 6,
            Rings = 4,
            Material = pebbleMat,
        };

        var transforms = new List<Transform3D>(170);
        for (int attempt = 0; attempt < 600 && transforms.Count < 160; attempt++)
        {
            float x = rng.Range(-16.0f, 16.0f);
            float z = rng.Range(-14.0f, 14.0f);
            if ((new Vector2(x, z) - snapshot.CampfireXZ).Length() < 1.15f)
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel + 0.05f || h > 4.8f)
            {
                continue;
            }

            float s = rng.Range(0.55f, 1.55f);
            Basis basis = Basis.FromEuler(new Vector3(rng.Range(-0.2f, 0.2f), rng.Range(0f, MathF.Tau), rng.Range(-0.2f, 0.2f)))
                .Scaled(new Vector3(s * rng.Range(0.8f, 1.3f), s * rng.Range(0.55f, 0.85f), s));
            transforms.Add(new Transform3D(basis, new Vector3(x, h - 0.02f, z)));
        }

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = pebbleMesh,
            InstanceCount = transforms.Count,
        };
        for (int i = 0; i < transforms.Count; i++)
        {
            mm.SetInstanceTransform(i, transforms[i]);
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "MossyPebblesMultiMeshV2",
            Multimesh = mm,
            VisibilityRangeEnd = 36.0f,
            VisibilityRangeEndMargin = 5.0f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static void BuildGroundDecals(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        AddDrapedGroundDisc(root, snapshot, "CampfireAshDecalV2", snapshot.CampfireXZ, 1.18f,
            new Color(0.05f, 0.05f, 0.05f, 0.88f), roughness: 0.96f, yOffset: 0.024f);

        AddDrapedGroundDisc(root, snapshot, "HutTroddenEarthDecalV2", snapshot.SettlementCenterXZ, 2.75f,
            new Color(0.14f, 0.13f, 0.11f, 0.50f), roughness: 0.94f, yOffset: 0.018f);

        AddDrapedGroundDisc(root, snapshot, "MegalithEarthDecalV2", snapshot.MegalithXZ, 2.35f,
            new Color(0.13f, 0.14f, 0.12f, 0.48f), roughness: 0.92f, yOffset: 0.018f);
    }

    private static void AddDrapedGroundDisc(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        string name,
        Vector2 centerXZ,
        float radius,
        Color color,
        float roughness,
        float yOffset)
    {
        const int segments = 24;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        float centerY = snapshot.SampleHeight(centerXZ.X, centerXZ.Y) + yOffset;
        Vector3 centerPos = new(centerXZ.X, centerY, centerXZ.Y);

        for (int i = 0; i < segments; i++)
        {
            float a0 = i * MathF.Tau / segments;
            float a1 = (i + 1) * MathF.Tau / segments;

            Vector2 p0 = centerXZ + (new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius);
            Vector2 p1 = centerXZ + (new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius);

            Vector3 v0 = new(p0.X, snapshot.SampleHeight(p0.X, p0.Y) + yOffset, p0.Y);
            Vector3 v1 = new(p1.X, snapshot.SampleHeight(p1.X, p1.Y) + yOffset, p1.Y);

            st.SetColor(color);
            st.SetNormal(Vector3.Up);
            st.AddVertex(centerPos);

            Color edgeCol = new(color.R, color.G, color.B, 0f);
            st.SetColor(edgeCol);
            st.SetNormal(Vector3.Up);
            st.AddVertex(v0);

            st.SetColor(edgeCol);
            st.SetNormal(Vector3.Up);
            st.AddVertex(v1);
        }

        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = roughness,
            Metallic = 0f,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };

        root.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = st.Commit(),
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static void BuildSteppingStones(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        var stoneMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.32f, 0.35f, 0.36f),
            Roughness = 0.90f,
            Metallic = 0f,
        };
        var stoneMesh = new CylinderMesh
        {
            TopRadius = 0.24f,
            BottomRadius = 0.28f,
            Height = 0.12f,
            RadialSegments = 7,
            Material = stoneMat,
        };

        const int count = 11;
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = stoneMesh,
            InstanceCount = count,
        };

        for (int i = 0; i < count; i++)
        {
            float t = (i + 1) / (float)(count + 1);
            Vector2 p = snapshot.CampfireXZ.Lerp(snapshot.MegalithXZ, t);
            p += new Vector2(rng.Range(-0.22f, 0.22f), rng.Range(-0.22f, 0.22f));
            float y = snapshot.SampleHeight(p.X, p.Y) - 0.01f;
            float sx = rng.Range(0.75f, 1.35f);
            float sz = rng.Range(0.70f, 1.25f);
            Basis basis = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f))
                .Scaled(new Vector3(sx, 1f, sz));
            mm.SetInstanceTransform(i, new Transform3D(basis, new Vector3(p.X, y, p.Y)));
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "MegalithSteppingStonesV2",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }
}
