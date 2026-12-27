using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal static class StylizedCliffsAndPropsV2Builder
{
    public static void BuildAllCliffsAndProps(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        BuildGraniteCliffOutcrops(root, snapshot, ref rng);
        BuildRiverStonesAndBoulders(root, snapshot, ref rng);
        StylizedCampPropsV2Builder.BuildWoodenPlankFord(root, snapshot);
        StylizedCampPropsV2Builder.BuildNordicRuneStones(root, snapshot);
        StylizedCampPropsV2Builder.BuildCampProps(root, snapshot);
    }

    private static void BuildGraniteCliffOutcrops(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ArrayMesh cliffMesh = CreateFacetedGraniteCliffBlockMesh();
        var cliffMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.82f,
            Metallic = 0.0f,
            DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
        };

        var transforms = new List<Transform3D>(80);

        // Curated B2 terraced granite cliff walls framing left, back-center, and right valley slopes
        (Vector2 xz, float yawDeg, Vector3 scale)[] cliffPlacements =
        [
            (new(-16.5f, -3.5f), 22f, new(3.2f, 2.5f, 2.4f)),
            (new(-14.2f, -6.4f), 34f, new(3.6f, 2.8f, 2.5f)),
            (new(-11.8f, -9.2f), 42f, new(3.4f, 2.7f, 2.4f)),
            (new(-9.6f, -11.5f), 50f, new(3.1f, 2.4f, 2.2f)),
            (new(-19.5f, -7.8f), 18f, new(4.2f, 3.4f, 3.0f)),
            (new(-16.2f, -12.8f), 30f, new(4.5f, 3.8f, 3.2f)),

            (new(-6.8f, -17.5f), 8f, new(4.0f, 3.2f, 2.8f)),
            (new(-3.2f, -18.8f), -4f, new(4.4f, 3.6f, 2.8f)),
            (new(0.8f, -19.2f), -12f, new(4.2f, 3.4f, 2.9f)),
            (new(4.6f, -18.2f), -22f, new(3.8f, 3.0f, 2.6f)),
            (new(-9.5f, -15.8f), 24f, new(3.6f, 2.8f, 2.4f)),

            (new(14.5f, -10.5f), -44f, new(3.6f, 2.8f, 2.5f)),
            (new(16.8f, -7.2f), -35f, new(3.8f, 3.1f, 2.6f)),
            (new(18.6f, -3.4f), -24f, new(3.9f, 3.2f, 2.6f)),
            (new(19.8f, 0.8f), -18f, new(3.6f, 2.9f, 2.5f)),
            (new(21.2f, -11.5f), -38f, new(4.6f, 3.8f, 3.2f)),
            (new(23.5f, -6.0f), -28f, new(4.5f, 3.7f, 3.0f)),
        ];

        foreach ((Vector2 xz, float yawDeg, Vector3 scale) in cliffPlacements)
        {
            float h = snapshot.SampleHeight(xz.X, xz.Y);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.04f, 0.04f), Mathf.DegToRad(yawDeg), rng.Range(-0.04f, 0.04f)))
                .Scaled(scale);
            transforms.Add(new Transform3D(b, new Vector3(xz.X, h - 0.65f, xz.Y)));
        }

        for (int attempt = 0; attempt < 260 && transforms.Count < 48; attempt++)
        {
            float x = rng.Range(-30.0f, 30.0f);
            float z = rng.Range(-30.0f, 4.0f);
            float h = snapshot.SampleHeight(x, z);
            if (h < 3.4f || h > 8.6f)
            {
                continue;
            }

            Vector3 n = snapshot.SampleNormal(x, z);
            if (n.Y > 0.86f)
            {
                continue;
            }

            float sx = rng.Range(2.4f, 4.2f);
            float sy = rng.Range(1.8f, 3.4f);
            float sz = rng.Range(2.0f, 3.2f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.08f, 0.08f), rng.Range(0f, MathF.Tau), rng.Range(-0.08f, 0.08f)))
                .Scaled(new Vector3(sx, sy, sz));
            transforms.Add(new Transform3D(b, new Vector3(x, h - 0.55f, z)));
        }

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = cliffMesh,
            InstanceCount = transforms.Count,
        };
        for (int i = 0; i < transforms.Count; i++)
        {
            mm.SetInstanceTransform(i, transforms[i]);
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "GraniteCliffOutcropsV2",
            Multimesh = mm,
            MaterialOverride = cliffMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void BuildRiverStonesAndBoulders(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ArrayMesh rockMesh = CreateFacetedBoulderMesh();
        var rockMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.84f,
            Metallic = 0.0f,
            DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
        };

        var transforms = new List<Transform3D>(95);

        (Vector2 xz, float scale)[] riverAnchors =
        [
            (snapshot.FordCenterXZ + new Vector2(-1.45f, -0.75f), 0.72f),
            (snapshot.FordCenterXZ + new Vector2(-1.10f, 0.95f), 0.58f),
            (snapshot.FordCenterXZ + new Vector2(1.45f, -0.60f), 0.82f),
            (snapshot.FordCenterXZ + new Vector2(1.25f, 0.85f), 0.54f),
            (snapshot.RiffleCenterXZ + new Vector2(-1.55f, -0.45f), 0.95f),
            (snapshot.RiffleCenterXZ + new Vector2(1.35f, -0.65f), 0.88f),
            (snapshot.RiffleCenterXZ + new Vector2(-1.20f, 0.85f), 0.66f),
            (new Vector2(8.8f, -5.8f), 1.05f),
            (new Vector2(3.6f, -5.6f), 0.75f),
        ];

        foreach ((Vector2 xz, float s) in riverAnchors)
        {
            float h = MathF.Max(snapshot.SampleHeight(xz.X, xz.Y), snapshot.WaterLevel - 0.12f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.12f, 0.12f), rng.Range(0f, MathF.Tau), rng.Range(-0.12f, 0.12f)))
                .Scaled(new Vector3(s * 1.15f, s * 0.72f, s));
            transforms.Add(new Transform3D(b, new Vector3(xz.X, h - (0.14f * s), xz.Y)));
        }

        for (int attempt = 0; attempt < 550 && transforms.Count < 76; attempt++)
        {
            float x = rng.Range(-22.0f, 22.0f);
            float z = rng.Range(-20.0f, 14.0f);
            var p = new Vector2(x, z);

            if ((p - snapshot.CampfireXZ).Length() < 4.5f ||
                (p - snapshot.SettlementCenterXZ).Length() < 4.2f ||
                snapshot.DistanceToDirtPath(p) < 1.85f)
            {
                continue;
            }

            float riverDist = snapshot.DistanceToRiver(p);
            bool nearBank = riverDist > 1.25f && riverDist < 2.85f;
            float h = snapshot.SampleHeight(x, z);
            if (!nearBank && (h < snapshot.WaterLevel + 0.4f || h > 5.2f))
            {
                continue;
            }

            float s = nearBank ? rng.Range(0.36f, 0.84f) : rng.Range(0.45f, 1.05f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.18f, 0.18f), rng.Range(0f, MathF.Tau), rng.Range(-0.18f, 0.18f)))
                .Scaled(new Vector3(s * rng.Range(0.9f, 1.3f), s * rng.Range(0.58f, 0.85f), s));
            transforms.Add(new Transform3D(b, new Vector3(x, h - (0.18f * s), z)));
        }

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = rockMesh,
            InstanceCount = transforms.Count,
        };
        for (int i = 0; i < transforms.Count; i++)
        {
            mm.SetInstanceTransform(i, transforms[i]);
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "StylizedBouldersV2",
            Multimesh = mm,
            MaterialOverride = rockMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static ArrayMesh CreateFacetedGraniteCliffBlockMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(uint.MaxValue);

        var cliffBase = new Color(0.32f, 0.37f, 0.43f);
        var cliffMid = new Color(0.48f, 0.52f, 0.56f);
        var cliffTop = new Color(0.60f, 0.62f, 0.64f);
        var mossCap = new Color(0.42f, 0.59f, 0.23f);

        const int segs = 7;
        var bot = new Vector3[segs];
        var mid = new Vector3[segs];
        var top = new Vector3[segs];

        for (int i = 0; i < segs; i++)
        {
            float a = i * MathF.Tau / segs;
            float cr = 0.85f + (0.28f * MathF.Sin((i * 2.3f) + 0.5f));
            float mr = cr * (0.86f + (0.14f * MathF.Cos(i * 1.9f)));
            float tr = cr * (0.64f + (0.14f * MathF.Sin(i * 3.1f)));

            bot[i] = new Vector3(MathF.Cos(a) * cr, 0.0f, MathF.Sin(a) * cr);
            mid[i] = new Vector3(MathF.Cos(a + 0.08f) * mr, 0.72f + (0.12f * MathF.Sin(i * 2.1f)), MathF.Sin(a + 0.08f) * mr);
            top[i] = new Vector3(MathF.Cos(a + 0.14f) * tr, 1.28f + (0.16f * MathF.Cos(i * 1.7f)), MathF.Sin(a + 0.14f) * tr);
        }

        Vector3 capCenter = new(0f, 1.38f, 0f);

        for (int i = 0; i < segs; i++)
        {
            int next = (i + 1) % segs;
            AddFlatQuad(st, bot[i], bot[next], mid[next], mid[i], cliffBase, cliffBase, cliffMid, cliffMid);
            AddFlatQuad(st, mid[i], mid[next], top[next], top[i], cliffMid, cliffMid, cliffTop, cliffTop);
            AddFlatTri(st, capCenter, top[i], top[next], mossCap, cliffTop.Lerp(mossCap, 0.62f), cliffTop.Lerp(mossCap, 0.62f));
        }

        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh CreateFacetedBoulderMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(uint.MaxValue);

        var rockShadow = new Color(0.35f, 0.40f, 0.46f);
        var rockLight = new Color(0.58f, 0.61f, 0.64f);
        var mossHint = new Color(0.48f, 0.58f, 0.36f);

        const int segs = 6;
        var bot = new Vector3[segs];
        var mid = new Vector3[segs];

        for (int i = 0; i < segs; i++)
        {
            float a = i * MathF.Tau / segs;
            float r = 0.75f + (0.18f * MathF.Sin(i * 2.4f));
            bot[i] = new Vector3(MathF.Cos(a) * r, 0.0f, MathF.Sin(a) * r);
            mid[i] = new Vector3(MathF.Cos(a + 0.15f) * r * 0.76f, 0.56f + (0.09f * MathF.Cos(i * 1.8f)), MathF.Sin(a + 0.15f) * r * 0.76f);
        }

        Vector3 apex = new(0.05f, 0.86f, -0.04f);

        for (int i = 0; i < segs; i++)
        {
            int next = (i + 1) % segs;
            AddFlatQuad(st, bot[i], bot[next], mid[next], mid[i], rockShadow, rockShadow, rockLight, rockLight);
            AddFlatTri(st, apex, mid[i], mid[next], rockLight.Lerp(mossHint, 0.35f), rockLight, rockLight);
        }

        st.GenerateNormals();
        return st.Commit();
    }

    internal static void AddFlatQuad(
        SurfaceTool st,
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector3 d,
        Color ca,
        Color cb,
        Color cc,
        Color cd)
    {
        AddFlatTri(st, a, b, c, ca, cb, cc);
        AddFlatTri(st, a, c, d, ca, cc, cd);
    }

    internal static void AddFlatTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
    {
        st.SetColor(ca);
        st.AddVertex(a);
        st.SetColor(cb);
        st.AddVertex(b);
        st.SetColor(cc);
        st.AddVertex(c);
    }
}
