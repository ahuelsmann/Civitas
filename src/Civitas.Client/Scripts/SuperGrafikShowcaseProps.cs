using Godot;

namespace Civitas.Client;

/// <summary>
/// Loads and composes all 100% CC0 1.0 PolyHaven photogrammetry props, Quaternius rigged characters/animals,
/// Nordic boreal pine forests, Megalithic Stone Circle, A-frame hide hut, and flickering campfire hearth.
/// Re-shades low-poly character/animal materials with real PolyHaven 1K hide/wool PBR normal &amp; roughness maps.
/// </summary>
internal static partial class SuperGrafikShowcaseProps
{
    public readonly record struct ShowcaseHandles(
        OmniLight3D CampfireLight,
        OmniLight3D TorchLight,
        Node3D FlameRoot);

    public static ShowcaseHandles PopulateValley(
        Node3D root,
        ShaderMaterial mossyGraniteMat,
        ShaderMaterial flameMat,
        Texture2D hideAlbedo,
        Texture2D hideNormal,
        Texture2D hideArm,
        Texture2D woolNormal,
        Texture2D woolArm,
        Texture2D mossNormal)
    {
        uint rng = 47204U;

        // 1. Hero Megalithic Mossy Stone Circle & Stepping Stone Path (upper-right knoll)
        BuildMegalithicStoneCircle(root, mossyGraniteMat, new Vector3(5.6f, 0.0f, -4.6f));
        BuildSteppingStonePath(root, mossyGraniteMat, new Vector2(0.8f, -0.3f), new Vector2(4.9f, -3.9f));

        // 2. Hero A-Frame Hide-and-Timber Hut (left-center facing campfire)
        BuildHideAFrameHut(root, hideAlbedo, hideNormal, hideArm, new Vector3(-3.8f, 0.0f, -1.1f), 0.52f);

        // 3. Hero Blazing Hearth Campfire (center)
        (OmniLight3D fireLight, Node3D flameRoot) = BuildCampfireHearth(root, mossyGraniteMat, flameMat, new Vector3(0.0f, 0.0f, 0.35f));

        // 4. Camp Props (logs pile, hide drying rack, roasting spit, clay vessels)
        PlaceGlbProp(root, "res://assets/models/showcase/prop_logs_pile.glb", "LogsPile",
            new Vector3(-5.5f, 0.0f, 0.45f), 0.35f, 0.72f, hideNormal, hideArm, new Color(0.55f, 0.44f, 0.34f));
        BuildCampDetails(root, hideAlbedo, hideNormal, hideArm);

        // 5. Settler-Family & Livestock (Quaternius CC0 GLBs upgraded with PolyHaven wool/hide PBR!)
        Node3D? father = PlaceGlbProp(root, "res://assets/models/showcase/settler_hunter.glb", "SettlerFather",
            new Vector3(1.65f, 0.0f, -0.55f), -1.15f, 1.82f, woolNormal, woolArm, new Color(0.58f, 0.50f, 0.43f));
        OmniLight3D torchLight = AttachSpearAndCampWarmth(root, new Vector3(1.22f, 0.0f, -0.35f));
        if (father is not null) PlayIdleAnimationIfPresent(father, 0.35);

        Node3D? mother = PlaceGlbProp(root, "res://assets/models/showcase/settler_woman.glb", "SettlerMother",
            new Vector3(2.35f, 0.0f, 0.95f), -1.95f, 1.66f, woolNormal, woolArm, new Color(0.54f, 0.46f, 0.39f));
        if (mother is not null) PlayIdleAnimationIfPresent(mother, 0.72);

        Node3D? child = PlaceGlbProp(root, "res://assets/models/showcase/settler_man.glb", "SettlerChild",
            new Vector3(1.72f, 0.0f, 1.25f), -2.25f, 1.05f, woolNormal, woolArm, new Color(0.62f, 0.52f, 0.42f));
        if (child is not null) PlayIdleAnimationIfPresent(child, 0.15);

        Node3D? donkey = PlaceGlbProp(root, "res://assets/models/showcase/animal_donkey.glb", "PackDonkey",
            new Vector3(-3.95f, 0.0f, 2.25f), 0.78f, 1.32f, hideNormal, hideArm, new Color(0.58f, 0.52f, 0.47f));
        if (donkey is not null) PlayIdleAnimationIfPresent(donkey, 0.45);

        // Loyal Nordic Camp Hound (Quaternius CC0 Husky, organic rigged!)
        Node3D? hound = PlaceGlbProp(root, "res://assets/models/showcase/animal_husky.glb", "NordicCampHound",
            new Vector3(-2.35f, 0.0f, 3.25f), 0.92f, 0.84f, woolNormal, woolArm, new Color(0.68f, 0.64f, 0.58f));
        if (hound is not null) PlayIdleAnimationIfPresent(hound, 0.25);

        // Majestic Stag standing clearly visible at the misty treeline overlooking the boreal river!
        Node3D? stag = PlaceGlbProp(root, "res://assets/models/showcase/wildlife_stag.glb", "ForestEdgeStag",
            new Vector3(6.6f, 0.0f, 3.9f), -1.65f, 2.02f, hideNormal, hideArm, new Color(0.66f, 0.54f, 0.42f));
        if (stag is not null) PlayIdleAnimationIfPresent(stag, 0.55);

        // 6-9. Photogrammetry Boulders, Stumps, Ferns & Dense Boreal Spruce Forest
        PopulateMossyBoulders(root, ref rng);
        PopulateTreeStumps(root, ref rng);
        PopulateForestFerns(root, ref rng);
        PopulateBorealPineForest(root, mossNormal, ref rng);

        return new ShowcaseHandles(fireLight, torchLight, flameRoot);
    }

    private static void BuildMegalithicStoneCircle(Node3D root, ShaderMaterial stoneMat, Vector3 center)
    {
        var group = new Node3D { Name = "MegalithicStoneCircle" };
        root.AddChild(group);

        (float angleDeg, float radius, float height, float width, float thickness, float tiltX)[] stones =
        [
            (-98f, 2.35f, 3.15f, 0.92f, 0.62f, 0.03f),
            (-52f, 2.35f, 3.10f, 0.90f, 0.60f, -0.02f),
            (-12f, 2.45f, 2.05f, 0.72f, 0.52f, 0.06f),
            (32f, 2.55f, 2.55f, 0.82f, 0.56f, -0.05f),
            (76f, 2.50f, 2.30f, 0.78f, 0.54f, 0.04f),
            (132f, 2.40f, 2.45f, 0.80f, 0.58f, -0.04f),
            (172f, 2.35f, 1.95f, 0.68f, 0.50f, 0.05f),
        ];

        var pillarTops = new Vector3[2];
        for (int i = 0; i < stones.Length; i++)
        {
            var s = stones[i];
            float rad = Mathf.DegToRad(s.angleDeg);
            float wx = center.X + MathF.Cos(rad) * s.radius;
            float wz = center.Z + MathF.Sin(rad) * s.radius;
            float wy = SuperGrafikShowcaseTerrain.EvaluateHeight(wx, wz) - 0.18f;

            var mesh = BuildChiseledMonolithMesh(s.width, s.height, s.thickness, (uint)(i * 17 + 3));
            var mi = new MeshInstance3D
            {
                Name = $"Monolith_{i}",
                Mesh = mesh,
                MaterialOverride = stoneMat,
                Position = new Vector3(wx, wy, wz),
                Rotation = new Vector3(s.tiltX, -rad + MathF.PI * 0.5f, i % 2 == 0 ? 0.03f : -0.03f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            };
            group.AddChild(mi);

            if (i < 2) pillarTops[i] = new Vector3(wx, wy + s.height - 0.08f, wz);
        }

        Vector3 midTop = (pillarTops[0] + pillarTops[1]) * 0.5f;
        Vector3 span = pillarTops[1] - pillarTops[0];
        float lintelLen = span.Length() + 0.95f;
        float lintelYaw = MathF.Atan2(span.X, span.Z);

        var lintel = new MeshInstance3D
        {
            Name = "TrilithonLintel",
            Mesh = BuildChiseledMonolithMesh(0.82f, lintelLen, 0.62f, 99U),
            MaterialOverride = stoneMat,
            Position = midTop + new Vector3(0.0f, 0.28f, 0.0f),
            Rotation = new Vector3(MathF.PI * 0.5f, lintelYaw, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
        lintel.TranslateObjectLocal(new Vector3(0.0f, -lintelLen * 0.5f, 0.0f));
        group.AddChild(lintel);
    }

    private static ArrayMesh BuildChiseledMonolithMesh(float width, float height, float depth, uint seed)
    {
        uint rng = seed ^ 0x9E3779B9U;
        const int rings = 6;
        const int sides = 8;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var ringVerts = new Vector3[rings + 1][];
        for (int r = 0; r <= rings; r++)
        {
            ringVerts[r] = new Vector3[sides];
            float t = r / (float)rings;
            float taper = 1.0f - t * 0.26f;
            float y = t * height;
            for (int s = 0; s < sides; s++)
            {
                float a = (s / (float)sides) * MathF.Tau;
                float jitter = 0.88f + NextFloat(ref rng) * 0.24f;
                ringVerts[r][s] = new Vector3(
                    MathF.Cos(a) * width * 0.5f * taper * jitter,
                    y,
                    MathF.Sin(a) * depth * 0.5f * taper * jitter);
            }
        }

        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                st.AddVertex(ringVerts[r][s]);
                st.AddVertex(ringVerts[r + 1][next]);
                st.AddVertex(ringVerts[r][next]);
                st.AddVertex(ringVerts[r][s]);
                st.AddVertex(ringVerts[r + 1][s]);
                st.AddVertex(ringVerts[r + 1][next]);
            }
        }

        var topCenter = new Vector3(0.0f, height + 0.06f, 0.0f);
        for (int s = 0; s < sides; s++)
        {
            int next = (s + 1) % sides;
            st.AddVertex(ringVerts[rings][s]);
            st.AddVertex(topCenter);
            st.AddVertex(ringVerts[rings][next]);
        }

        st.GenerateNormals();
        return st.Commit();
    }

    private static void BuildSteppingStonePath(Node3D root, ShaderMaterial stoneMat, Vector2 start, Vector2 end)
    {
        uint rng = 1337U;
        const int count = 11;
        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.5f) / count;
            Vector2 p = start.Lerp(end, t);
            p.X += (NextFloat(ref rng) - 0.5f) * 0.42f;
            p.Y += (NextFloat(ref rng) - 0.5f) * 0.42f;
            float wy = SuperGrafikShowcaseTerrain.EvaluateHeight(p.X, p.Y) - 0.03f;

            root.AddChild(new MeshInstance3D
            {
                Name = $"SteppingStone_{i}",
                Mesh = new CylinderMesh
                {
                    TopRadius = 0.28f + NextFloat(ref rng) * 0.14f,
                    BottomRadius = 0.34f + NextFloat(ref rng) * 0.14f,
                    Height = 0.14f,
                    RadialSegments = 7,
                },
                MaterialOverride = stoneMat,
                Position = new Vector3(p.X, wy, p.Y),
                Rotation = new Vector3((NextFloat(ref rng) - 0.5f) * 0.08f, NextFloat(ref rng) * MathF.Tau, 0.0f),
                Scale = new Vector3(1.15f, 1.0f, 0.82f),
            });
        }
    }

    private static void BuildHideAFrameHut(
        Node3D root,
        Texture2D hideAlbedo,
        Texture2D hideNormal,
        Texture2D hideArm,
        Vector3 pos,
        float yaw)
    {
        float groundY = SuperGrafikShowcaseTerrain.EvaluateHeight(pos.X, pos.Z);
        var hut = new Node3D
        {
            Name = "NordicHideAFrameHut",
            Position = new Vector3(pos.X, groundY - 0.06f, pos.Z),
            Rotation = new Vector3(0.0f, yaw, 0.0f),
        };
        root.AddChild(hut);

        var hideMat = new StandardMaterial3D
        {
            AlbedoTexture = hideAlbedo,
            AlbedoColor = new Color(0.54f, 0.45f, 0.37f),
            NormalEnabled = true,
            NormalTexture = hideNormal,
            NormalScale = 1.45f,
            RoughnessTexture = hideArm,
            RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Green,
            Roughness = 0.94f,
            AOEnabled = true,
            AOTexture = hideArm,
            AOTextureChannel = BaseMaterial3D.TextureChannel.Red,
            Metallic = 0.0f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Uv1Scale = new Vector3(2.2f, 2.2f, 1.0f),
        };

        var timberMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.24f, 0.18f, 0.13f),
            NormalEnabled = true,
            NormalTexture = hideNormal,
            NormalScale = 1.2f,
            Roughness = 0.95f,
            Metallic = 0.0f,
        };

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float halfW = 1.58f;
        const float halfL = 1.92f;
        const float ridgeH = 2.52f;

        Vector3 fl = new(-halfW, 0.0f, halfL);
        Vector3 fr = new(halfW, 0.0f, halfL);
        Vector3 bl = new(-halfW, 0.0f, -halfL);
        Vector3 br = new(halfW, 0.0f, -halfL);
        Vector3 rf = new(0.0f, ridgeH, halfL * 0.92f);
        Vector3 rb = new(0.0f, ridgeH, -halfL * 0.92f);

        AddQuad(st, fl, bl, rb, rf);
        AddQuad(st, br, fr, rf, rb);
        st.SetUV(new Vector2(0, 1)); st.AddVertex(bl);
        st.SetUV(new Vector2(1, 1)); st.AddVertex(br);
        st.SetUV(new Vector2(0.5f, 0)); st.AddVertex(rb);

        Vector3 doorL = new(-0.56f, 0.0f, halfL);
        Vector3 doorLT = new(-0.46f, 1.52f, halfL * 0.96f);
        Vector3 doorR = new(0.56f, 0.0f, halfL);
        Vector3 doorRT = new(0.46f, 1.52f, halfL * 0.96f);
        AddQuad(st, fl, doorL, doorLT, rf);
        AddQuad(st, doorR, fr, rf, doorRT);
        st.SetUV(new Vector2(0.3f, 0.4f)); st.AddVertex(doorLT);
        st.SetUV(new Vector2(0.7f, 0.4f)); st.AddVertex(doorRT);
        st.SetUV(new Vector2(0.5f, 0.0f)); st.AddVertex(rf);

        st.GenerateNormals();
        st.GenerateTangents();
        hut.AddChild(new MeshInstance3D { Name = "HideCanopy", Mesh = st.Commit(), MaterialOverride = hideMat });

        var darkMat = new StandardMaterial3D { AlbedoColor = new Color(0.04f, 0.03f, 0.025f), Roughness = 1.0f };
        hut.AddChild(new MeshInstance3D
        {
            Name = "InteriorShadow",
            Mesh = new BoxMesh { Size = new Vector3(1.15f, 1.45f, 0.15f) },
            MaterialOverride = darkMat,
            Position = new Vector3(0.0f, 0.72f, halfL - 0.55f),
        });

        float[] zOffsets = [-1.75f, -0.60f, 0.60f, 1.78f];
        foreach (float zOff in zOffsets)
        {
            AddTimberPole(hut, timberMat, new Vector3(-halfW - 0.08f, 0.0f, zOff), new Vector3(0.28f, ridgeH + 0.42f, zOff), 0.065f);
            AddTimberPole(hut, timberMat, new Vector3(halfW + 0.08f, 0.0f, zOff), new Vector3(-0.28f, ridgeH + 0.42f, zOff), 0.065f);
        }

        AddTimberPole(hut, timberMat, new Vector3(0.0f, ridgeH + 0.05f, -halfL - 0.25f), new Vector3(0.0f, ridgeH + 0.05f, halfL + 0.25f), 0.075f);
        hut.AddChild(CreateSmokeParticles("HutChimneySmoke", new Vector3(0.0f, ridgeH + 0.1f, -0.25f), 0.42f, 22));
    }

    private static (OmniLight3D FireLight, Node3D FlameRoot) BuildCampfireHearth(
        Node3D root,
        ShaderMaterial stoneMat,
        ShaderMaterial flameMat,
        Vector3 pos)
    {
        float wy = SuperGrafikShowcaseTerrain.EvaluateHeight(pos.X, pos.Z);
        var hearth = new Node3D { Name = "CampfireHearth", Position = new Vector3(pos.X, wy, pos.Z) };
        root.AddChild(hearth);

        for (int i = 0; i < 12; i++)
        {
            float a = (i / 12.0f) * MathF.Tau;
            hearth.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.20f, Height = 0.28f, RadialSegments = 8, Rings = 5 },
                MaterialOverride = stoneMat,
                Position = new Vector3(MathF.Cos(a) * 0.88f, 0.06f, MathF.Sin(a) * 0.88f),
                Scale = new Vector3(1.1f + (i % 3) * 0.12f, 0.72f, 0.92f),
                Rotation = new Vector3(0.0f, a, 0.0f),
            });
        }

        PlaceGlbProp(hearth, "res://assets/models/showcase/prop_bonfire.glb", "BonfireLogs",
            Vector3.Zero, 0.4f, 0.78f, null, null, new Color(0.32f, 0.22f, 0.14f), useLocalPos: true);

        var emberMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.18f, 0.06f, 0.02f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.34f, 0.05f),
            EmissionEnergyMultiplier = 4.2f,
            Roughness = 0.9f,
        };
        hearth.AddChild(new MeshInstance3D
        {
            Name = "EmberBed",
            Mesh = new CylinderMesh { TopRadius = 0.56f, BottomRadius = 0.66f, Height = 0.10f, RadialSegments = 12 },
            MaterialOverride = emberMat,
            Position = new Vector3(0.0f, 0.05f, 0.0f),
        });

        var flameRoot = new Node3D { Name = "FlameRoot", Position = new Vector3(0.0f, 0.12f, 0.0f) };
        hearth.AddChild(flameRoot);
        for (int i = 0; i < 4; i++)
        {
            flameRoot.AddChild(new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = new Vector2(1.15f, 1.55f), CenterOffset = new Vector3(0.0f, 0.72f, 0.0f) },
                MaterialOverride = flameMat,
                Rotation = new Vector3(0.0f, i * (MathF.PI * 0.25f), 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        var fireLight = new OmniLight3D
        {
            Name = "CampfireOmniLight",
            Position = new Vector3(0.0f, 1.15f, 0.0f),
            LightColor = new Color(1.0f, 0.56f, 0.20f),
            LightEnergy = 9.2f,
            LightIndirectEnergy = 2.0f,
            LightVolumetricFogEnergy = 1.85f,
            OmniRange = 15.5f,
            OmniAttenuation = 1.55f,
            ShadowEnabled = true,
            ShadowBias = 0.03f,
            ShadowBlur = 2.0f,
        };
        hearth.AddChild(fireLight);

        hearth.AddChild(CreateSmokeParticles("CampfireSmoke", new Vector3(0.0f, 1.25f, 0.0f), 0.50f, 22));
        hearth.AddChild(CreateEmberSparks("CampfireSparks", new Vector3(0.0f, 0.55f, 0.0f)));
        return (fireLight, flameRoot);
    }

    private static OmniLight3D AttachSpearAndCampWarmth(Node3D root, Vector3 pos)
    {
        float wy = SuperGrafikShowcaseTerrain.EvaluateHeight(pos.X, pos.Z);
        var holder = new Node3D { Name = "NordicSpear", Position = new Vector3(pos.X, wy, pos.Z) };
        root.AddChild(holder);

        var woodMat = new StandardMaterial3D { AlbedoColor = new Color(0.26f, 0.18f, 0.11f), Roughness = 0.92f };
        var flintMat = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.48f, 0.52f), Roughness = 0.55f, Metallic = 0.15f };
        AddTimberPole(holder, woodMat, Vector3.Zero, new Vector3(-0.08f, 2.20f, 0.05f), 0.024f);
        holder.AddChild(new MeshInstance3D
        {
            Mesh = new PrismMesh { Size = new Vector3(0.09f, 0.28f, 0.03f) },
            MaterialOverride = flintMat,
            Position = new Vector3(-0.08f, 2.34f, 0.05f),
        });

        // Subtle warm ground bounce fill near the hut doorway (no floating streetlamp pole!)
        var bounceLight = new OmniLight3D
        {
            Name = "HutDoorwayWarmBounce",
            Position = new Vector3(-2.45f, SuperGrafikShowcaseTerrain.EvaluateHeight(-2.45f, -0.35f) + 0.85f, -0.35f),
            LightColor = new Color(1.0f, 0.55f, 0.22f),
            LightEnergy = 1.6f,
            LightVolumetricFogEnergy = 0.45f,
            OmniRange = 5.5f,
            OmniAttenuation = 1.8f,
            ShadowEnabled = false,
        };
        root.AddChild(bounceLight);
        return bounceLight;
    }

    private static void BuildCampDetails(Node3D root, Texture2D hideAlbedo, Texture2D hideNormal, Texture2D hideArm)
    {
        var woodMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.27f, 0.20f, 0.14f),
            NormalEnabled = true,
            NormalTexture = hideNormal,
            Roughness = 0.94f,
        };
        var hideMat = new StandardMaterial3D
        {
            AlbedoTexture = hideAlbedo,
            AlbedoColor = new Color(0.58f, 0.46f, 0.35f),
            NormalEnabled = true,
            NormalTexture = hideNormal,
            RoughnessTexture = hideArm,
            RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Green,
            Roughness = 0.92f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        var clayMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.42f, 0.27f, 0.19f),
            NormalEnabled = true,
            NormalTexture = hideNormal,
            NormalScale = 0.7f,
            Roughness = 0.85f,
        };

        Vector3 rackPos = new(-1.25f, SuperGrafikShowcaseTerrain.EvaluateHeight(-1.25f, 2.65f), 2.65f);
        var rack = new Node3D { Name = "HideDryingRack", Position = rackPos, Rotation = new Vector3(0.0f, 0.35f, 0.0f) };
        root.AddChild(rack);
        AddTimberPole(rack, woodMat, new Vector3(-0.75f, 0.0f, -0.25f), new Vector3(-0.68f, 1.25f, 0.0f), 0.032f);
        AddTimberPole(rack, woodMat, new Vector3(-0.75f, 0.0f, 0.25f), new Vector3(-0.68f, 1.25f, 0.0f), 0.032f);
        AddTimberPole(rack, woodMat, new Vector3(0.75f, 0.0f, -0.25f), new Vector3(0.68f, 1.25f, 0.0f), 0.032f);
        AddTimberPole(rack, woodMat, new Vector3(0.75f, 0.0f, 0.25f), new Vector3(0.68f, 1.25f, 0.0f), 0.032f);
        AddTimberPole(rack, woodMat, new Vector3(-0.88f, 1.16f, 0.0f), new Vector3(0.88f, 1.16f, 0.0f), 0.034f);
        rack.AddChild(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(0.82f, 0.88f) },
            MaterialOverride = hideMat,
            Position = new Vector3(0.0f, 0.72f, 0.0f),
        });

        Vector2[] potCoords = [new(-1.85f, -0.55f), new(-1.52f, -0.78f), new(2.55f, 1.82f), new(2.85f, 1.65f)];
        for (int i = 0; i < potCoords.Length; i++)
        {
            Vector2 p = potCoords[i];
            float wy = SuperGrafikShowcaseTerrain.EvaluateHeight(p.X, p.Y);
            root.AddChild(new MeshInstance3D
            {
                Name = $"ClayPot_{i}",
                Mesh = new CylinderMesh
                {
                    TopRadius = 0.14f,
                    BottomRadius = 0.19f,
                    Height = 0.36f + (i % 2) * 0.08f,
                    RadialSegments = 10,
                },
                MaterialOverride = clayMat,
                Position = new Vector3(p.X, wy + 0.16f, p.Y),
            });
        }
    }
}
