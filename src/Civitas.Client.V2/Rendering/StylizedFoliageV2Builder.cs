using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal static class StylizedFoliageV2Builder
{
    public static void BuildAllFoliage(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        BuildStylizedConifers(root, snapshot, ref rng);
        BuildWhiteBarkBirches(root, snapshot, ref rng);
        BuildMeadowGrassTufts(root, snapshot, ref rng);
        BuildWildflowerClusters(root, snapshot, ref rng);
    }

    private static void BuildStylizedConifers(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ArrayMesh pineMesh = CreateStylizedConiferMesh();
        var pineMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.86f,
            Metallic = 0.0f,
            DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
        };

        var transforms = new List<Transform3D>(200);

        // Curated foreground framing pines (lower-left & lower-right corners matching B2)
        Vector2[] curatedFraming =
        [
            new(-11.2f, 6.2f), new(-9.4f, 7.6f), new(-7.6f, 8.2f), new(-12.5f, 2.2f),
            new(-11.8f, -1.2f), new(-10.2f, -4.8f), new(-8.5f, -6.4f),
            new(6.8f, 6.6f), new(8.6f, 7.4f), new(10.2f, 5.4f),
            new(12.2f, -1.5f), new(14.5f, -2.2f), new(16.2f, 1.4f),
            new(-3.2f, -9.8f), new(-1.4f, -11.2f), new(0.2f, -10.5f),
            new(6.4f, -9.5f), new(8.4f, -8.8f), new(9.8f, -10.2f),
        ];

        foreach (Vector2 pos in curatedFraming)
        {
            float h = snapshot.SampleHeight(pos.X, pos.Y);
            if (h < snapshot.WaterLevel + 0.35f)
            {
                continue;
            }

            float s = rng.Range(0.88f, 1.18f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.03f, 0.03f), rng.Range(0f, MathF.Tau), rng.Range(-0.03f, 0.03f)))
                .Scaled(new Vector3(s, s * rng.Range(0.95f, 1.12f), s));
            transforms.Add(new Transform3D(b, new Vector3(pos.X, h - 0.14f, pos.Y)));
        }

        // Procedural valley-wide pine forest respecting path, camp, sheep meadow, river, and camera corridor
        for (int attempt = 0; attempt < 1500 && transforms.Count < 185; attempt++)
        {
            float x = rng.Range(-32.0f, 32.0f);
            float z = rng.Range(-32.0f, 16.0f);
            var p = new Vector2(x, z);

            if (IsInOpenValleyClearZone(p, snapshot))
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel + 0.42f || h > 7.4f)
            {
                continue;
            }

            Vector3 normal = snapshot.SampleNormal(x, z);
            if (normal.Y < 0.72f)
            {
                continue;
            }

            float scale = rng.Range(0.76f, 1.28f);
            float yaw = rng.Range(0f, MathF.Tau);
            Basis basis = Basis.FromEuler(new Vector3(rng.Range(-0.04f, 0.04f), yaw, rng.Range(-0.04f, 0.04f)))
                .Scaled(new Vector3(scale, scale * rng.Range(0.92f, 1.16f), scale));
            transforms.Add(new Transform3D(basis, new Vector3(x, h - 0.16f, z)));
        }

        root.AddChild(CreateMultiMeshNode("StylizedConifersV2", pineMesh, pineMat, transforms, castShadows: true));
    }

    private static void BuildWhiteBarkBirches(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ArrayMesh birchMesh = CreateWhiteBarkBirchMesh();
        var birchMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.84f,
            Metallic = 0.0f,
            DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
        };

        var transforms = new List<Transform3D>(46);

        // Curated B2 white-bark birches dotting the sunlit valley edges & foreground
        Vector2[] curatedBirches =
        [
            new(-10.6f, 1.0f), new(-8.8f, -2.0f), new(-6.6f, 6.4f),
            new(-3.8f, -11.4f), new(1.8f, -13.5f), new(7.5f, -9.2f),
            new(11.4f, -0.8f), new(14.0f, 0.8f), new(15.2f, -3.6f),
            new(-13.8f, -4.4f), new(9.5f, -6.2f), new(-12.2f, 4.4f),
        ];

        foreach (Vector2 p in curatedBirches)
        {
            float h = snapshot.SampleHeight(p.X, p.Y);
            if (h < snapshot.WaterLevel + 0.35f)
            {
                continue;
            }

            float s = rng.Range(0.86f, 1.15f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.04f, 0.04f), rng.Range(0f, MathF.Tau), rng.Range(-0.04f, 0.04f)))
                .Scaled(new Vector3(s, s * rng.Range(0.95f, 1.12f), s));
            transforms.Add(new Transform3D(b, new Vector3(p.X, h - 0.10f, p.Y)));
        }

        for (int attempt = 0; attempt < 420 && transforms.Count < 38; attempt++)
        {
            float x = rng.Range(-24.0f, 24.0f);
            float z = rng.Range(-24.0f, 10.0f);
            var p = new Vector2(x, z);

            if (IsInOpenValleyClearZone(p, snapshot))
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel + 0.40f || h > 4.6f)
            {
                continue;
            }

            Vector3 normal = snapshot.SampleNormal(x, z);
            if (normal.Y < 0.80f)
            {
                continue;
            }

            float s = rng.Range(0.78f, 1.18f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.05f, 0.05f), rng.Range(0f, MathF.Tau), rng.Range(-0.05f, 0.05f)))
                .Scaled(new Vector3(s, s * rng.Range(0.94f, 1.15f), s));
            transforms.Add(new Transform3D(b, new Vector3(x, h - 0.10f, z)));
        }

        root.AddChild(CreateMultiMeshNode("WhiteBarkBirchesV2", birchMesh, birchMat, transforms, castShadows: true));
    }

    private static void BuildMeadowGrassTufts(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ArrayMesh tuftMesh = BuildOrganicGrassClusterMesh();
        var grassShader = GD.Load<Shader>("res://Shaders/grass_v2.gdshader");
        var grassMat = new ShaderMaterial { Shader = grassShader };

        var transforms = new List<Transform3D>(820);
        for (int attempt = 0; attempt < 2800 && transforms.Count < 780; attempt++)
        {
            float x = rng.Range(-22.0f, 22.0f);
            float z = rng.Range(-20.0f, 14.0f);
            var p = new Vector2(x, z);

            // Keep trodden dirt path & campfire hearth clean
            if ((p - snapshot.CampfireXZ).Length() < 3.0f ||
                (p - snapshot.SettlementCenterXZ).Length() < 2.2f ||
                snapshot.DistanceToDirtPath(p) < 1.25f)
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel + 0.16f || h > 4.2f)
            {
                continue;
            }

            Vector3 normal = snapshot.SampleNormal(x, z);
            if (normal.Y < 0.80f)
            {
                continue;
            }

            float scale = rng.Range(0.70f, 1.30f);
            Basis basis = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f))
                .Scaled(new Vector3(scale * rng.Range(0.9f, 1.2f), scale * rng.Range(0.72f, 1.10f), scale));
            transforms.Add(new Transform3D(basis, new Vector3(x, h - 0.025f, z)));
        }

        MultiMeshInstance3D node = CreateMultiMeshNode("MeadowGrassTuftsV2", tuftMesh, grassMat, transforms, castShadows: false);
        node.VisibilityRangeEnd = 42.0f;
        node.VisibilityRangeEndMargin = 6.0f;
        root.AddChild(node);
    }

    private static void BuildWildflowerClusters(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        ArrayMesh yellowCluster = CreateWildflowerClusterMesh(
            new Color(0.98f, 0.80f, 0.12f),
            new Color(1.00f, 0.90f, 0.35f),
            scaleMult: 1.28f);
        ArrayMesh whiteCluster = CreateWildflowerClusterMesh(
            new Color(0.97f, 0.97f, 0.92f),
            new Color(0.98f, 0.86f, 0.28f),
            scaleMult: 1.05f);

        var flowerMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.82f,
            Metallic = 0.0f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };

        var yellowXforms = new List<Transform3D>(140);
        var whiteXforms = new List<Transform3D>(110);

        for (int attempt = 0; attempt < 900 && (yellowXforms.Count < 130 || whiteXforms.Count < 95); attempt++)
        {
            float x = rng.Range(-18.0f, 18.0f);
            float z = rng.Range(-14.0f, 11.0f);
            var p = new Vector2(x, z);

            if ((p - snapshot.CampfireXZ).Length() < 3.4f ||
                (p - snapshot.SettlementCenterXZ).Length() < 2.6f ||
                snapshot.DistanceToDirtPath(p) < 1.35f ||
                snapshot.DistanceToRiver(p) < 2.4f)
            {
                continue;
            }

            float h = snapshot.SampleHeight(x, z);
            if (h < snapshot.WaterLevel + 0.25f || h > 3.5f)
            {
                continue;
            }

            Vector3 normal = snapshot.SampleNormal(x, z);
            if (normal.Y < 0.84f)
            {
                continue;
            }

            float s = rng.Range(0.75f, 1.32f);
            Basis b = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f)).Scaled(new Vector3(s, s, s));
            var xf = new Transform3D(b, new Vector3(x, h - 0.01f, z));

            if (rng.NextFloat() < 0.58f && yellowXforms.Count < 130)
            {
                yellowXforms.Add(xf);
            }
            else if (whiteXforms.Count < 95)
            {
                whiteXforms.Add(xf);
            }
        }

        MultiMeshInstance3D yellowNode = CreateMultiMeshNode("YellowWildflowersV2", yellowCluster, flowerMat, yellowXforms, castShadows: false);
        yellowNode.VisibilityRangeEnd = 36.0f;
        root.AddChild(yellowNode);

        MultiMeshInstance3D whiteNode = CreateMultiMeshNode("WhiteWildflowersV2", whiteCluster, flowerMat, whiteXforms, castShadows: false);
        whiteNode.VisibilityRangeEnd = 36.0f;
        root.AddChild(whiteNode);
    }

    private static bool IsInOpenValleyClearZone(Vector2 p, WorldRenderSnapshotV2 snapshot)
    {
        if ((p - snapshot.CampfireXZ).Length() < 5.6f ||
            (p - snapshot.SettlementCenterXZ).Length() < 5.0f ||
            (p - snapshot.FordCenterXZ).Length() < 3.4f ||
            snapshot.DistanceToDirtPath(p) < 2.25f ||
            snapshot.DistanceToRiver(p) < 2.65f)
        {
            return true;
        }

        // Keep sheep grazing meadow & family path wide open
        if (p.X > -9.2f && p.X < -2.2f && p.Y > -5.5f && p.Y < 3.5f)
        {
            return true;
        }

        // Keep Mid/Hero camera sightline corridor to camp & ford unobstructed
        if (p.X > -5.5f && p.X < 6.2f && p.Y > 2.2f && p.Y < 13.5f)
        {
            return true;
        }

        return false;
    }

    private static ArrayMesh CreateStylizedConiferMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Warm stylized bark trunk
        var barkDark = new Color(0.35f, 0.24f, 0.16f);
        var barkWarm = new Color(0.47f, 0.34f, 0.22f);
        AddTaperedCylinder(st, 0.0f, 1.35f, 0.22f, 0.12f, 7, barkDark, barkWarm);

        // 5 overlapping scalloped/fluted Civ VI foliage tiers
        // Gradient from deep cool forest pine (#244d35) at base -> sunlit emerald/sage (#74a846) at upper tips
        var deepPine = new Color(0.141f, 0.302f, 0.208f);
        var midPine = new Color(0.245f, 0.455f, 0.235f);
        var sunlitTip = new Color(0.455f, 0.659f, 0.275f);
        var crownHighlight = new Color(0.545f, 0.730f, 0.305f);

        (float yBase, float height, float radius, int lobes, float rotOffset, float tierT)[] tiers =
        [
            (0.68f, 1.28f, 1.28f, 10, 0.00f, 0.00f),
            (1.38f, 1.20f, 1.08f, 9,  0.35f, 0.26f),
            (2.05f, 1.12f, 0.86f, 8,  0.70f, 0.52f),
            (2.68f, 1.02f, 0.64f, 7,  1.05f, 0.76f),
            (3.26f, 0.92f, 0.40f, 6,  1.40f, 1.00f),
        ];

        foreach ((float yBase, float height, float radius, int lobes, float rotOffset, float tierT) in tiers)
        {
            Color underCol = deepPine.Lerp(midPine, tierT * 0.55f);
            Color outerCol = midPine.Lerp(sunlitTip, 0.35f + (tierT * 0.65f));
            Color apexCol = sunlitTip.Lerp(crownHighlight, 0.35f + (tierT * 0.65f));
            AddScallopedConiferTier(st, yBase, height, radius, lobes, rotOffset, underCol, outerCol, apexCol);
        }

        st.GenerateNormals();
        return st.Commit();
    }

    private static void AddScallopedConiferTier(
        SurfaceTool st,
        float yBase,
        float height,
        float radius,
        int lobes,
        float rotOffset,
        Color underCol,
        Color outerCol,
        Color apexCol)
    {
        int ringVerts = lobes * 2;
        var rimPts = new Vector3[ringVerts];
        var rimCols = new Color[ringVerts];

        for (int i = 0; i < ringVerts; i++)
        {
            float angle = rotOffset + (i * MathF.Tau / ringVerts);
            bool isPeak = (i % 2) == 0;
            float r = isPeak ? radius : radius * 0.72f;
            float droop = isPeak ? -0.14f : 0.04f;
            rimPts[i] = new Vector3(MathF.Cos(angle) * r, yBase + droop, MathF.Sin(angle) * r);
            rimCols[i] = isPeak ? outerCol : underCol.Lerp(outerCol, 0.35f);
        }

        Vector3 apex = new(0f, yBase + height, 0f);
        Vector3 underCenter = new(0f, yBase + 0.18f, 0f);

        for (int i = 0; i < ringVerts; i++)
        {
            int next = (i + 1) % ringVerts;
            // Upper sunlit faceted slope (clockwise exterior winding in Godot)
            AddColoredTri(st, apex, rimPts[i], rimPts[next], apexCol, rimCols[i], rimCols[next]);
            // Subtle shaded underside cap so low angles never see hollow cones
            AddColoredTri(st, underCenter, rimPts[next], rimPts[i], underCol, underCol, underCol);
        }
    }

    private static ArrayMesh CreateWhiteBarkBirchMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Slender white birch trunk with alternating subtle dark bark rings
        var barkWhite = new Color(0.92f, 0.91f, 0.88f);
        var barkDash = new Color(0.32f, 0.31f, 0.29f);
        var barkBase = new Color(0.56f, 0.54f, 0.50f);

        AddTaperedCylinder(st, 0.00f, 0.55f, 0.12f, 0.10f, 6, barkBase, barkWhite);
        AddTaperedCylinder(st, 0.55f, 0.68f, 0.10f, 0.098f, 6, barkDash, barkDash);
        AddTaperedCylinder(st, 0.68f, 1.35f, 0.098f, 0.082f, 6, barkWhite, barkWhite);
        AddTaperedCylinder(st, 1.35f, 1.46f, 0.082f, 0.078f, 6, barkDash, barkDash);
        AddTaperedCylinder(st, 1.46f, 2.35f, 0.078f, 0.052f, 6, barkWhite, barkWhite);
        AddTaperedCylinder(st, 2.35f, 2.44f, 0.052f, 0.048f, 6, barkDash, barkDash);
        AddTaperedCylinder(st, 2.44f, 3.15f, 0.048f, 0.025f, 6, barkWhite, barkWhite);

        // Airy clustered sunlit yellow-green birch leaf crowns (#8ab848 / #5c8c38)
        var leafShadow = new Color(0.320f, 0.510f, 0.195f);
        var leafMid = new Color(0.515f, 0.695f, 0.255f);
        var leafSun = new Color(0.655f, 0.785f, 0.310f);

        (Vector3 offset, Vector3 radii)[] puffs =
        [
            (new(0.00f, 3.35f, 0.00f), new(0.62f, 0.58f, 0.62f)),
            (new(0.46f, 2.88f, 0.22f), new(0.52f, 0.46f, 0.50f)),
            (new(-0.44f, 2.94f, -0.20f), new(0.50f, 0.48f, 0.50f)),
            (new(0.20f, 2.48f, -0.44f), new(0.48f, 0.42f, 0.48f)),
            (new(-0.22f, 2.52f, 0.42f), new(0.46f, 0.42f, 0.46f)),
            (new(0.38f, 3.45f, -0.28f), new(0.42f, 0.40f, 0.42f)),
            (new(-0.34f, 3.50f, 0.26f), new(0.42f, 0.40f, 0.42f)),
            (new(0.04f, 3.92f, -0.04f), new(0.44f, 0.42f, 0.44f)),
        ];

        foreach ((Vector3 offset, Vector3 radii) in puffs)
        {
            AddStylizedLeafPuff(st, offset, radii, leafShadow, leafMid, leafSun);
        }

        st.GenerateNormals();
        return st.Commit();
    }

    private static void AddStylizedLeafPuff(
        SurfaceTool st,
        Vector3 center,
        Vector3 radii,
        Color shadowCol,
        Color midCol,
        Color sunCol)
    {
        const int segs = 7;
        const int rings = 4;

        for (int r = 0; r < rings; r++)
        {
            float phi0 = -MathF.PI * 0.5f + (r * MathF.PI / rings);
            float phi1 = -MathF.PI * 0.5f + ((r + 1) * MathF.PI / rings);

            for (int s = 0; s < segs; s++)
            {
                float th0 = s * MathF.Tau / segs;
                float th1 = (s + 1) * MathF.Tau / segs;

                Vector3 v00 = PuffPoint(center, radii, phi0, th0);
                Vector3 v10 = PuffPoint(center, radii, phi0, th1);
                Vector3 v01 = PuffPoint(center, radii, phi1, th0);
                Vector3 v11 = PuffPoint(center, radii, phi1, th1);

                Color c0 = PuffColor(phi0, shadowCol, midCol, sunCol);
                Color c1 = PuffColor(phi1, shadowCol, midCol, sunCol);

                if (r > 0)
                {
                    AddColoredTri(st, v00, v10, v01, c0, c0, c1);
                }

                if (r < rings - 1)
                {
                    AddColoredTri(st, v10, v11, v01, c0, c1, c1);
                }
            }
        }
    }

    private static Vector3 PuffPoint(Vector3 c, Vector3 r, float phi, float theta)
    {
        float cp = MathF.Cos(phi);
        float sp = MathF.Sin(phi);
        float wobble = 1.0f + (0.10f * MathF.Sin(theta * 3f + phi * 2f));
        return c + new Vector3(cp * MathF.Cos(theta) * r.X * wobble, sp * r.Y, cp * MathF.Sin(theta) * r.Z * wobble);
    }

    private static Color PuffColor(float phi, Color shadowCol, Color midCol, Color sunCol)
    {
        float t = Mathf.Clamp((MathF.Sin(phi) + 1f) * 0.5f, 0f, 1f);
        return t < 0.5f ? shadowCol.Lerp(midCol, t * 2f) : midCol.Lerp(sunCol, (t - 0.5f) * 2f);
    }

    private static ArrayMesh CreateWildflowerClusterMesh(Color petalColor, Color centerColor, float scaleMult)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var stemGreen = new Color(0.32f, 0.54f, 0.21f);
        (Vector2 offset, float height, float radius)[] blooms =
        [
            (new(0.00f, 0.00f), 0.14f, 0.075f * scaleMult),
            (new(0.14f, 0.08f), 0.11f, 0.062f * scaleMult),
            (new(-0.12f, 0.11f), 0.12f, 0.065f * scaleMult),
            (new(0.05f, -0.14f), 0.10f, 0.058f * scaleMult),
            (new(-0.15f, -0.07f), 0.13f, 0.068f * scaleMult),
        ];

        foreach ((Vector2 off, float h, float r) in blooms)
        {
            Vector3 c = new(off.X, h, off.Y);
            // Tiny green leaf base
            Vector3 b0 = new(off.X - r, 0.02f, off.Y);
            Vector3 b1 = new(off.X + r, 0.02f, off.Y);
            Vector3 b2 = new(off.X, h * 0.78f, off.Y);
            AddColoredTri(st, b0, b1, b2, stemGreen, stemGreen, stemGreen);

            // 5-petal star blossom facing slightly upward
            const int petals = 5;
            for (int p = 0; p < petals; p++)
            {
                float a0 = p * MathF.Tau / petals;
                float a1 = (p + 0.65f) * MathF.Tau / petals;
                Vector3 p0 = c + new Vector3(MathF.Cos(a0) * r, -0.015f, MathF.Sin(a0) * r);
                Vector3 p1 = c + new Vector3(MathF.Cos(a1) * r, -0.015f, MathF.Sin(a1) * r);
                AddColoredTri(st, c, p0, p1, centerColor, petalColor, petalColor);
            }
        }

        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh BuildOrganicGrassClusterMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int b = 0; b < 8; b++)
        {
            float angle = (b * MathF.Tau / 8f) + ((b % 2) * 0.22f);
            float cos = MathF.Cos(angle);
            float sin = MathF.Sin(angle);
            Vector3 radial = new(cos, 0f, sin);
            Vector3 right = new(-sin, 0f, cos);
            Vector3 basePos = radial * (0.04f + ((b % 3) * 0.028f));

            float halfW = 0.044f;
            float midH = 0.10f + ((b % 2) * 0.03f);
            float tipH = 0.17f + ((b % 3) * 0.04f);

            Vector3 bL = basePos - (right * halfW);
            Vector3 bR = basePos + (right * halfW);
            Vector3 mL = basePos + (radial * 0.08f) - (right * (halfW * 0.65f)) + new Vector3(0f, midH, 0f);
            Vector3 mR = basePos + (radial * 0.08f) + (right * (halfW * 0.65f)) + new Vector3(0f, midH, 0f);
            Vector3 tip = basePos + (radial * 0.18f) + new Vector3(0f, tipH, 0f);

            AddGrassVert(st, bL, 0f, 0f);
            AddGrassVert(st, bR, 1f, 0f);
            AddGrassVert(st, mL, 0f, 0.55f);

            AddGrassVert(st, bR, 1f, 0f);
            AddGrassVert(st, mR, 1f, 0.55f);
            AddGrassVert(st, mL, 0f, 0.55f);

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

    private static void AddTaperedCylinder(
        SurfaceTool st,
        float y0,
        float y1,
        float r0,
        float r1,
        int segs,
        Color bottomCol,
        Color topCol)
    {
        for (int i = 0; i < segs; i++)
        {
            float a0 = i * MathF.Tau / segs;
            float a1 = (i + 1) * MathF.Tau / segs;

            Vector3 b0 = new(MathF.Cos(a0) * r0, y0, MathF.Sin(a0) * r0);
            Vector3 b1 = new(MathF.Cos(a1) * r0, y0, MathF.Sin(a1) * r0);
            Vector3 t0 = new(MathF.Cos(a0) * r1, y1, MathF.Sin(a0) * r1);
            Vector3 t1 = new(MathF.Cos(a1) * r1, y1, MathF.Sin(a1) * r1);

            AddColoredTri(st, b0, b1, t0, bottomCol, bottomCol, topCol);
            AddColoredTri(st, b1, t1, t0, bottomCol, topCol, topCol);
        }
    }

    private static void AddColoredTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
    {
        st.SetColor(ca);
        st.AddVertex(a);
        st.SetColor(cb);
        st.AddVertex(b);
        st.SetColor(cc);
        st.AddVertex(c);
    }

    private static MultiMeshInstance3D CreateMultiMeshNode(
        string name,
        Mesh mesh,
        Material material,
        List<Transform3D> transforms,
        bool castShadows)
    {
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = mesh,
            InstanceCount = transforms.Count,
        };
        for (int i = 0; i < transforms.Count; i++)
        {
            mm.SetInstanceTransform(i, transforms[i]);
        }

        return new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = mm,
            MaterialOverride = material,
            CastShadow = castShadows
                ? GeometryInstance3D.ShadowCastingSetting.On
                : GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }
}
