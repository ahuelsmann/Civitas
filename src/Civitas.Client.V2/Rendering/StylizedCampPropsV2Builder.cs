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

        var plankMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.58f, 0.41f, 0.26f),
            Roughness = 0.86f,
            Metallic = 0.0f,
        };
        var supportMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.42f, 0.30f, 0.19f),
            Roughness = 0.90f,
        };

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

    public static void BuildNordicRuneStones(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        var runeRoot = new Node3D { Name = "NordicRuneStonesV2" };
        root.AddChild(runeRoot);

        ArrayMesh runeStoneMesh = CreateMossyRuneStoneMesh();
        var runeStoneMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.86f,
            Metallic = 0.0f,
            DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
        };
        var carvingMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.24f, 0.30f, 0.34f),
            Roughness = 0.92f,
        };

        (Vector2 xz, float yawDeg, float heightScale, float leanDeg)[] stones =
        [
            (new(-3.25f, 1.05f), 28f, 0.84f, 4.0f),
            (new(-0.95f, 3.15f), 14f, 0.78f, -3.5f),
            (new(2.25f, 2.95f), -26f, 0.90f, 3.0f),
            (new(3.25f, 0.95f), -58f, 0.82f, -4.0f),
            (new(2.45f, -0.95f), -32f, 0.94f, 2.5f),
        ];

        var stoneMm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = runeStoneMesh,
            InstanceCount = stones.Length,
        };
        var carvingTransforms = new List<Transform3D>(stones.Length * 3);

        for (int i = 0; i < stones.Length; i++)
        {
            (Vector2 xz, float yawDeg, float hScale, float leanDeg) = stones[i];
            float y = snapshot.SampleHeight(xz.X, xz.Y) - 0.08f;

            Basis rotBasis = Basis.FromEuler(new Vector3(Mathf.DegToRad(leanDeg), Mathf.DegToRad(yawDeg), Mathf.DegToRad(leanDeg * 0.5f)));
            var stoneXform = new Transform3D(rotBasis, new Vector3(xz.X, y, xz.Y));
            stoneMm.SetInstanceTransform(i, new Transform3D(rotBasis.Scaled(new Vector3(0.95f, hScale, 0.88f)), new Vector3(xz.X, y, xz.Y)));

            // Batch 3 crisp carved Nordic rune bars (Ansuz/Algiz motif) flush on the front face
            carvingTransforms.Add(stoneXform * new Transform3D(Basis.Identity.Scaled(new Vector3(0.048f, 0.58f * hScale, 0.028f)), new Vector3(0f, 0.80f * hScale, 0.162f)));
            carvingTransforms.Add(stoneXform * new Transform3D(Basis.FromEuler(new Vector3(0f, 0f, Mathf.DegToRad(-42f))).Scaled(new Vector3(0.042f, 0.28f * hScale, 0.028f)), new Vector3(0.10f, 0.94f * hScale, 0.160f)));
            carvingTransforms.Add(stoneXform * new Transform3D(Basis.FromEuler(new Vector3(0f, 0f, Mathf.DegToRad(42f))).Scaled(new Vector3(0.042f, 0.28f * hScale, 0.028f)), new Vector3(-0.10f, 0.94f * hScale, 0.160f)));
        }

        runeRoot.AddChild(new MultiMeshInstance3D
        {
            Name = "RuneStonesMultiMeshV2",
            Multimesh = stoneMm,
            MaterialOverride = runeStoneMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });

        var carvingMm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new BoxMesh { Size = Vector3.One, Material = carvingMat },
            InstanceCount = carvingTransforms.Count,
        };
        for (int i = 0; i < carvingTransforms.Count; i++)
        {
            carvingMm.SetInstanceTransform(i, carvingTransforms[i]);
        }

        runeRoot.AddChild(new MultiMeshInstance3D
        {
            Name = "RuneCarvingsMultiMeshV2",
            Multimesh = carvingMm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    public static void BuildCampProps(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        var props = new Node3D { Name = "NordicCampPropsV2" };
        root.AddChild(props);

        var timberLight = new StandardMaterial3D { AlbedoColor = new Color(0.66f, 0.48f, 0.30f), Roughness = 0.84f };
        var timberDark = new StandardMaterial3D { AlbedoColor = new Color(0.41f, 0.29f, 0.19f), Roughness = 0.90f };
        var hideMat = new StandardMaterial3D { AlbedoColor = new Color(0.76f, 0.63f, 0.46f), Roughness = 0.88f };
        var fishMat = new StandardMaterial3D { AlbedoColor = new Color(0.60f, 0.72f, 0.80f), Roughness = 0.45f, Metallic = 0.15f };
        var basketMat = new StandardMaterial3D { AlbedoColor = new Color(0.72f, 0.54f, 0.32f), Roughness = 0.88f };
        var basketRimMat = new StandardMaterial3D { AlbedoColor = new Color(0.48f, 0.34f, 0.19f), Roughness = 0.90f };

        Vector2 fire = snapshot.CampfireXZ;
        BuildSplitLogBench(props, snapshot, fire + new Vector2(1.05f, -0.78f), yawDeg: 36f, timberLight, timberDark);
        BuildSplitLogBench(props, snapshot, fire + new Vector2(1.48f, 0.25f), yawDeg: 92f, timberLight, timberDark);
        BuildSplitLogBench(props, snapshot, fire + new Vector2(0.72f, 1.25f), yawDeg: 146f, timberLight, timberDark);

        BuildFishDryingRack(props, snapshot, fire + new Vector2(0.42f, -1.65f), yawDeg: -14f, timberDark, fishMat);
        BuildHideStretchingFrame(props, snapshot, snapshot.SettlementCenterXZ + new Vector2(-1.45f, 2.35f), yawDeg: 32f, timberDark, hideMat);

        BuildWovenBasket(props, snapshot, snapshot.SettlementCenterXZ + new Vector2(-0.42f, 1.45f), 0.24f, basketMat, basketRimMat);
        BuildWovenBasket(props, snapshot, snapshot.SettlementCenterXZ + new Vector2(-0.04f, 1.62f), 0.20f, basketMat, basketRimMat);
        BuildWovenBasket(props, snapshot, snapshot.SettlementCenterXZ + new Vector2(1.18f, 0.72f), 0.19f, basketMat, basketRimMat);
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

    private static void BuildFishDryingRack(
        Node3D parent,
        WorldRenderSnapshotV2 snapshot,
        Vector2 xz,
        float yawDeg,
        Material woodMat,
        Material fishMat)
    {
        float y = snapshot.SampleHeight(xz.X, xz.Y);
        var rack = new Node3D
        {
            Name = "FishDryingRack",
            Position = new Vector3(xz.X, y, xz.Y),
            RotationDegrees = new Vector3(0f, yawDeg, 0f),
        };
        parent.AddChild(rack);

        var postMesh = new CylinderMesh { TopRadius = 0.036f, BottomRadius = 0.044f, Height = 1.24f, RadialSegments = 6, Material = woodMat };
        var barMesh = new CylinderMesh { TopRadius = 0.032f, BottomRadius = 0.032f, Height = 1.38f, RadialSegments = 6, Material = woodMat };

        foreach (float px in new[] { -0.56f, 0.56f })
        {
            rack.AddChild(new MeshInstance3D
            {
                Mesh = postMesh,
                Position = new Vector3(px, 0.58f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });
        }

        rack.AddChild(new MeshInstance3D
        {
            Mesh = barMesh,
            Position = new Vector3(0f, 1.08f, 0f),
            Rotation = new Vector3(0f, 0f, MathF.PI * 0.5f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });

        var fishBody = new SphereMesh { Radius = 0.075f, Height = 0.38f, RadialSegments = 7, Rings = 5, Material = fishMat };
        foreach (float fx in new[] { -0.28f, 0.0f, 0.28f })
        {
            rack.AddChild(new MeshInstance3D
            {
                Mesh = fishBody,
                Position = new Vector3(fx, 0.80f, 0f),
                Scale = new Vector3(0.55f, 1.0f, 0.95f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    private static void BuildHideStretchingFrame(
        Node3D parent,
        WorldRenderSnapshotV2 snapshot,
        Vector2 xz,
        float yawDeg,
        Material woodMat,
        Material hideMat)
    {
        float y = snapshot.SampleHeight(xz.X, xz.Y);
        var frame = new Node3D
        {
            Name = "HideStretchingFrame",
            Position = new Vector3(xz.X, y, xz.Y),
            RotationDegrees = new Vector3(0f, yawDeg, 0f),
        };
        parent.AddChild(frame);

        var poleMesh = new CylinderMesh { TopRadius = 0.032f, BottomRadius = 0.040f, Height = 1.12f, RadialSegments = 6, Material = woodMat };
        var barMesh = new CylinderMesh { TopRadius = 0.028f, BottomRadius = 0.028f, Height = 1.24f, RadialSegments = 6, Material = woodMat };

        foreach (float px in new[] { -0.52f, 0.52f })
        {
            frame.AddChild(new MeshInstance3D
            {
                Mesh = poleMesh,
                Position = new Vector3(px, 0.50f, -0.14f),
                RotationDegrees = new Vector3(16f, 0f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });
            frame.AddChild(new MeshInstance3D
            {
                Mesh = poleMesh,
                Position = new Vector3(px, 0.50f, 0.14f),
                RotationDegrees = new Vector3(-16f, 0f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });
        }

        frame.AddChild(new MeshInstance3D
        {
            Mesh = barMesh,
            Position = new Vector3(0f, 0.94f, 0f),
            Rotation = new Vector3(0f, 0f, MathF.PI * 0.5f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });

        frame.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.76f, 0.64f, 0.035f), Material = hideMat },
            Position = new Vector3(0f, 0.58f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void BuildWovenBasket(
        Node3D parent,
        WorldRenderSnapshotV2 snapshot,
        Vector2 xz,
        float radius,
        Material bodyMat,
        Material rimMat)
    {
        float y = snapshot.SampleHeight(xz.X, xz.Y);
        var basket = new Node3D
        {
            Name = "WovenBasket",
            Position = new Vector3(xz.X, y, xz.Y),
        };
        parent.AddChild(basket);

        float height = radius * 1.45f;
        basket.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = radius,
                BottomRadius = radius * 0.74f,
                Height = height,
                RadialSegments = 9,
                Material = bodyMat,
            },
            Position = new Vector3(0f, height * 0.5f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });

        basket.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = radius * 1.06f,
                BottomRadius = radius * 1.02f,
                Height = 0.05f,
                RadialSegments = 9,
                Material = rimMat,
            },
            Position = new Vector3(0f, height, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static ArrayMesh CreateMossyRuneStoneMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(uint.MaxValue);

        var mossBase = new Color(0.35f, 0.49f, 0.22f);
        var stoneMid = new Color(0.51f, 0.55f, 0.57f);
        var stoneTop = new Color(0.62f, 0.65f, 0.67f);

        Vector2[] profile =
        [
            new(-0.34f, 0.18f),
            new(0.34f, 0.18f),
            new(0.42f, 0.00f),
            new(0.32f, -0.18f),
            new(-0.32f, -0.18f),
            new(-0.42f, 0.00f),
        ];

        var b = new Vector3[6];
        var m = new Vector3[6];
        var t = new Vector3[6];

        for (int i = 0; i < 6; i++)
        {
            b[i] = new Vector3(profile[i].X * 1.05f, 0.0f, profile[i].Y * 1.15f);
            m[i] = new Vector3(profile[i].X * 0.96f, 0.65f, profile[i].Y * 1.00f);
            t[i] = new Vector3(profile[i].X * 0.72f, 1.48f, profile[i].Y * 0.78f);
        }

        Vector3 crown = new(0.03f, 1.66f, 0.0f);

        for (int i = 0; i < 6; i++)
        {
            int next = (i + 1) % 6;
            StylizedCliffsAndPropsV2Builder.AddFlatQuad(st, b[next], b[i], m[i], m[next], mossBase, mossBase, stoneMid, stoneMid);
            StylizedCliffsAndPropsV2Builder.AddFlatQuad(st, m[next], m[i], t[i], t[next], stoneMid, stoneMid, stoneTop, stoneTop);
            StylizedCliffsAndPropsV2Builder.AddFlatTri(st, crown, t[next], t[i], stoneTop, stoneTop, stoneTop);
        }

        st.GenerateNormals();
        return st.Commit();
    }
}
