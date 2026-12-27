using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal sealed class SceneryV2Builder
{
    private OmniLight3D? _campfireLight;
    private float _campfireTime;

    public Node3D BuildScenery(WorldRenderSnapshotV2 snapshot)
    {
        var root = new Node3D { Name = "SceneryV2" };
        var rng = new DeterministicRngV2(2026105u);

        BuildGroundDecals(root, snapshot);
        BuildSteppingStones(root, snapshot, ref rng);
        BuildCampfire(root, snapshot);
        BuildHeroSettlementAndFamily(root, snapshot);
        BuildWorldFeatures(root, snapshot);
        BuildInstancedPines(root, snapshot, ref rng);
        BuildInstancedBoulders(root, snapshot, ref rng);
        BuildInstancedGrassTufts(root, snapshot, ref rng);

        return root;
    }

    public void UpdateAnimation(double delta)
    {
        if (_campfireLight is null)
        {
            return;
        }

        _campfireTime += (float)delta;
        float flicker = (MathF.Sin(_campfireTime * 11.3f) * 0.14f)
            + (MathF.Sin(_campfireTime * 23.7f) * 0.08f);
        _campfireLight.LightEnergy = 3.85f + flicker;
    }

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
            var mi = new MeshInstance3D
            {
                Name = $"{feature.Kind}_{idx++}",
                Mesh = mesh,
                Position = new Vector3(feature.WorldXZ.X, y, feature.WorldXZ.Y),
                Rotation = new Vector3(0f, feature.YawRadians, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            };
            group.AddChild(mi);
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
        var mi = new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            Position = new Vector3(xz.X, y, xz.Y),
            RotationDegrees = new Vector3(0f, yawDeg, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
        parent.AddChild(mi);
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

        var transforms = new List<Transform3D>(180);
        for (int attempt = 0; attempt < 900 && transforms.Count < 155; attempt++)
        {
            float x = rng.Range(snapshot.WorldMinX + 2.2f, snapshot.WorldMaxX - 2.2f);
            float z = rng.Range(snapshot.WorldMinZ + 2.2f, snapshot.WorldMaxZ - 2.2f);

            // Keep sightline & clearing open around the camp, megalith, and river
            if ((new Vector2(x, z) - snapshot.CampfireXZ).Length() < 5.8f ||
                (new Vector2(x, z) - snapshot.SettlementCenterXZ).Length() < 5.0f ||
                (new Vector2(x, z) - snapshot.MegalithXZ).Length() < 4.2f)
            {
                continue;
            }

            // Keep front-south camera sightline to camp clear
            if (z > 2.0f && z < 11.5f && x > -3.5f && x < 4.5f)
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel + 0.45f || h > 6.4f)
            {
                continue;
            }

            Vector3 normal = snapshot.SampleNormal(x, z);
            if (normal.Y < 0.72f)
            {
                continue;
            }

            float scale = rng.Range(0.76f, 1.38f);
            float yaw = rng.Range(0f, MathF.Tau);
            float tiltX = rng.Range(-0.045f, 0.045f);
            float tiltZ = rng.Range(-0.045f, 0.045f);
            Basis basis = Basis.FromEuler(new Vector3(tiltX, yaw, tiltZ)).Scaled(new Vector3(scale, scale, scale));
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

        var transforms = new List<Transform3D>(110);
        for (int attempt = 0; attempt < 650 && transforms.Count < 96; attempt++)
        {
            float x = rng.Range(snapshot.WorldMinX + 2.0f, snapshot.WorldMaxX - 2.0f);
            float z = rng.Range(snapshot.WorldMinZ + 2.0f, snapshot.WorldMaxZ - 2.0f);

            if ((new Vector2(x, z) - snapshot.CampfireXZ).Length() < 5.6f ||
                (new Vector2(x, z) - snapshot.SettlementCenterXZ).Length() < 5.2f ||
                (new Vector2(x, z) - snapshot.MegalithXZ).Length() < 4.5f)
            {
                continue;
            }

            // Keep front-south camera sightline to camp completely clear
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
            float yaw = rng.Range(0f, MathF.Tau);
            Basis basis = Basis.FromEuler(new Vector3(rng.Range(-0.18f, 0.18f), yaw, rng.Range(-0.18f, 0.18f)))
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
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void BuildInstancedGrassTufts(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ArrayMesh tuftMesh = BuildGrassTuftMesh();
        var grassShader = GD.Load<Shader>("res://Shaders/grass_v2.gdshader");
        var grassMat = new ShaderMaterial { Shader = grassShader };

        var transforms = new List<Transform3D>(720);
        for (int attempt = 0; attempt < 2200 && transforms.Count < 700; attempt++)
        {
            float x = rng.Range(-20.0f, 20.0f);
            float z = rng.Range(-18.0f, 18.0f);

            // Keep directly under the campfire ash ring clear
            if ((new Vector2(x, z) - snapshot.CampfireXZ).Length() < 1.35f)
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel + 0.12f || h > 4.8f)
            {
                continue;
            }

            Vector3 normal = snapshot.SampleNormal(x, z);
            if (normal.Y < 0.78f)
            {
                continue;
            }

            float scale = rng.Range(0.75f, 1.45f);
            Basis basis = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f))
                .Scaled(new Vector3(scale, scale * rng.Range(0.85f, 1.35f), scale));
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
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static ArrayMesh BuildGrassTuftMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // 5 crossed tapered blades per tuft for lush 3D volume at minimal vertex cost
        for (int b = 0; b < 5; b++)
        {
            float angle = (b * MathF.Tau / 5f) + 0.25f;
            float cos = MathF.Cos(angle);
            float sin = MathF.Sin(angle);
            Vector3 right = new(cos, 0f, sin);
            Vector3 lean = new(-sin * 0.12f, 0f, cos * 0.12f);
            Vector3 offset = new(cos * 0.08f, 0f, sin * 0.08f);

            const float halfW = 0.042f;
            float height = 0.34f + ((b % 2) * 0.09f);

            Vector3 v0 = offset - (right * halfW);
            Vector3 v1 = offset + (right * halfW);
            Vector3 v2 = offset + lean + new Vector3(0f, height, 0f);

            st.SetNormal(Vector3.Up);
            st.SetUV(new Vector2(0f, 0f));
            st.AddVertex(v0);

            st.SetNormal(Vector3.Up);
            st.SetUV(new Vector2(1f, 0f));
            st.AddVertex(v1);

            st.SetNormal(Vector3.Up);
            st.SetUV(new Vector2(0.5f, 1f));
            st.AddVertex(v2);
        }

        return st.Commit();
    }

    private static void BuildGroundDecals(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        // Charred ash & ember pit decal directly beneath the campfire
        AddDrapedGroundDisc(root, snapshot, "CampfireAshDecalV2", snapshot.CampfireXZ, 1.15f,
            new Color(0.06f, 0.05f, 0.045f, 0.90f), roughness: 0.96f, yOffset: 0.025f);

        // Trodden warm earth clearing beneath the Nordic hut & family camp
        AddDrapedGroundDisc(root, snapshot, "HutTroddenEarthDecalV2", snapshot.SettlementCenterXZ, 2.75f,
            new Color(0.18f, 0.14f, 0.10f, 0.58f), roughness: 0.94f, yOffset: 0.018f);

        // Moss-rimmed sacred earth beneath the megalith circle
        AddDrapedGroundDisc(root, snapshot, "MegalithEarthDecalV2", snapshot.MegalithXZ, 2.35f,
            new Color(0.15f, 0.15f, 0.12f, 0.50f), roughness: 0.92f, yOffset: 0.018f);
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
            AlbedoColor = new Color(0.36f, 0.37f, 0.36f),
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

    private void BuildCampfire(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        Vector2 xz = snapshot.CampfireXZ;
        float y = snapshot.SampleHeight(xz.X, xz.Y);

        var fireRoot = new Node3D
        {
            Name = "NordicCampfireV2",
            Position = new Vector3(xz.X, y, xz.Y),
        };
        root.AddChild(fireRoot);

        // Ring of 10 hearth stones
        var stoneMat = new StandardMaterial3D { AlbedoColor = new Color(0.28f, 0.28f, 0.27f), Roughness = 0.92f };
        var stoneMesh = new SphereMesh { Radius = 0.13f, Height = 0.16f, RadialSegments = 8, Rings = 5, Material = stoneMat };
        for (int i = 0; i < 10; i++)
        {
            float a = i * MathF.Tau / 10f;
            fireRoot.AddChild(new MeshInstance3D
            {
                Mesh = stoneMesh,
                Position = new Vector3(MathF.Cos(a) * 0.52f, 0.05f, MathF.Sin(a) * 0.52f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        // Crossed firewood logs
        var logMat = new StandardMaterial3D { AlbedoColor = new Color(0.18f, 0.11f, 0.07f), Roughness = 0.92f };
        var logMesh = new CylinderMesh { TopRadius = 0.055f, BottomRadius = 0.065f, Height = 0.72f, RadialSegments = 7, Material = logMat };
        for (int i = 0; i < 4; i++)
        {
            float yaw = i * (MathF.PI / 4f);
            fireRoot.AddChild(new MeshInstance3D
            {
                Mesh = logMesh,
                Position = new Vector3(0f, 0.16f, 0f),
                Rotation = new Vector3(0.95f, yaw, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        // Layered warm glowing ember & flame core
        var flameMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.68f, 0.16f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.45f, 0.06f),
            EmissionEnergyMultiplier = 3.6f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        fireRoot.AddChild(new MeshInstance3D
        {
            Name = "CampfireFlameCore",
            Mesh = new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.20f, Height = 0.56f, RadialSegments = 8, Material = flameMat },
            Position = new Vector3(0f, 0.34f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        fireRoot.AddChild(new MeshInstance3D
        {
            Name = "CampfireFlameTongue",
            Mesh = new CylinderMesh { TopRadius = 0.01f, BottomRadius = 0.13f, Height = 0.42f, RadialSegments = 7, Material = flameMat },
            Position = new Vector3(0.08f, 0.28f, -0.05f),
            Rotation = new Vector3(0.14f, 0.4f, -0.18f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        // Shadowless warm OmniLight3D (zero 6-face shadow cost on Radeon 860M!)
        _campfireLight = new OmniLight3D
        {
            Name = "CampfireWarmLightV2",
            Position = new Vector3(0f, 0.85f, 0f),
            LightColor = new Color(1.0f, 0.58f, 0.24f),
            LightEnergy = 3.85f,
            OmniRange = 9.8f,
            OmniAttenuation = 1.6f,
            ShadowEnabled = false,
        };
        fireRoot.AddChild(_campfireLight);

        // Soft radial smoke texture so particles blend organically instead of flat squares
        var smokeGrad = new Gradient();
        smokeGrad.SetColor(0, new Color(0.84f, 0.87f, 0.90f, 0.26f));
        smokeGrad.SetColor(1, new Color(0.84f, 0.87f, 0.90f, 0.0f));
        var smokeTex = new GradientTexture2D
        {
            Gradient = smokeGrad,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0.0f),
            Width = 64,
            Height = 64,
        };

        var smokeProc = new ParticleProcessMaterial
        {
            Direction = new Vector3(0.12f, 1.0f, -0.08f),
            Spread = 16.0f,
            InitialVelocityMin = 0.55f,
            InitialVelocityMax = 1.05f,
            Gravity = new Vector3(0.14f, 0.22f, 0f),
            ScaleMin = 0.35f,
            ScaleMax = 0.95f,
        };
        var smokeMat = new StandardMaterial3D
        {
            AlbedoTexture = smokeTex,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };
        fireRoot.AddChild(new GpuParticles3D
        {
            Name = "CampfireSmokeV2",
            Position = new Vector3(0f, 0.62f, 0f),
            Amount = 18,
            Lifetime = 3.2f,
            ProcessMaterial = smokeProc,
            DrawPass1 = new QuadMesh { Size = new Vector2(0.9f, 0.9f), Material = smokeMat },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }
}
