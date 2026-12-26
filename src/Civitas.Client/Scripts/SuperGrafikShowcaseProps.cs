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

        // 1. Hero Megalithic Mossy Stone Circle & Stepping Stone Path (Microsoft TRELLIS MIT PBR GLB!)
        PlaceTrellisMegalith(root, new Vector3(5.6f, 0.0f, -4.6f), -0.52f);
        BuildSteppingStonePath(root, mossyGraniteMat, new Vector2(0.8f, -0.3f), new Vector2(4.9f, -3.9f));

        // 2. Hero Ur-Siedlung Nordic A-Frame Hut (Microsoft TRELLIS MIT PBR GLB, native baked textures!)
        PlaceTrellisNordicHut(root, new Vector3(-3.8f, 0.0f, -1.1f), 0.52f);

        // 3. Hero Blazing Hearth Campfire (center)
        (OmniLight3D fireLight, Node3D flameRoot) = BuildCampfireHearth(root, mossyGraniteMat, flameMat, new Vector3(0.0f, 0.0f, 0.35f));

        // 4. Camp Props (logs pile, hide drying rack, roasting spit, clay vessels)
        PlaceGlbProp(root, "res://assets/models/showcase/prop_logs_pile.glb", "LogsPile",
            new Vector3(-5.5f, 0.0f, 0.45f), 0.35f, 0.72f, hideNormal, hideArm, new Color(0.55f, 0.44f, 0.34f));
        BuildCampDetails(root, hideAlbedo, hideNormal, hideArm);

        // 5. Settler-Family & Livestock — 100% Microsoft TRELLIS MIT PBR GLBs (native baked textures!)
        Node3D? father = PlaceGlbProp(root, "res://assets/models/showcase/trellis_nordic_father.glb", "SettlerFather",
            new Vector3(1.65f, 0.0f, -0.55f), -1.15f, 1.85f, null, null, null);
        OmniLight3D torchLight = CreateHutDoorwayWarmBounce(root);
        if (father is not null) EnableShadowsRecursive(father);

        Node3D? mother = PlaceGlbProp(root, "res://assets/models/showcase/trellis_nordic_mother.glb", "SettlerMother",
            new Vector3(2.35f, 0.0f, 0.95f), -1.95f, 1.72f, null, null, null);
        if (mother is not null) EnableShadowsRecursive(mother);

        Node3D? child = PlaceGlbProp(root, "res://assets/models/showcase/trellis_nordic_child.glb", "SettlerChild",
            new Vector3(1.68f, 0.0f, 1.28f), -2.15f, 1.16f, null, null, null);
        if (child is not null) EnableShadowsRecursive(child);

        Node3D? donkey = PlaceGlbProp(root, "res://assets/models/showcase/trellis_nordic_donkey.glb", "PackDonkey",
            new Vector3(-3.85f, 0.0f, 2.25f), 0.78f, 1.38f, null, null, null);
        if (donkey is not null) EnableShadowsRecursive(donkey);

        Node3D? sheep = PlaceGlbProp(root, "res://assets/models/showcase/trellis_nordic_sheep.glb", "NordicSheep",
            new Vector3(-2.15f, 0.0f, 3.05f), 0.92f, 0.94f, null, null, null);
        if (sheep is not null) EnableShadowsRecursive(sheep);

        // Majestic Stag standing at the distant misty treeline overlooking the boreal river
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

    private static void PlaceTrellisMegalith(Node3D root, Vector3 pos, float yaw)
    {
        Node3D? megalith = PlaceGlbProp(
            root,
            "res://assets/models/showcase/trellis_nordic_megalith.glb",
            "MegalithicStoneCircle",
            pos,
            yaw,
            3.45f,
            detailNormal: null,
            detailArm: null,
            nordicTint: null);
        if (megalith is not null)
        {
            EnableShadowsRecursive(megalith);
        }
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

    private static void PlaceTrellisNordicHut(Node3D root, Vector3 pos, float yaw)
    {
        Node3D? hut = PlaceGlbProp(
            root,
            "res://assets/models/showcase/trellis_nordic_hut.glb",
            "NordicHideAFrameHut",
            pos,
            yaw,
            2.95f,
            detailNormal: null,
            detailArm: null,
            nordicTint: null);
        if (hut is not null)
        {
            EnableShadowsRecursive(hut);
            hut.AddChild(CreateSmokeParticles("HutChimneySmoke", new Vector3(0.0f, 2.80f, -0.20f), 0.42f, 22));
        }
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
            ShadowEnabled = false,
        };
        hearth.AddChild(fireLight);

        hearth.AddChild(CreateSmokeParticles("CampfireSmoke", new Vector3(0.0f, 1.25f, 0.0f), 0.50f, 22));
        hearth.AddChild(CreateEmberSparks("CampfireSparks", new Vector3(0.0f, 0.55f, 0.0f)));
        return (fireLight, flameRoot);
    }

    private static OmniLight3D CreateHutDoorwayWarmBounce(Node3D root)
    {
        // Subtle warm ground bounce fill near the hut doorway (TRELLIS SettlerFather carries his own sculpted spear!)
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
