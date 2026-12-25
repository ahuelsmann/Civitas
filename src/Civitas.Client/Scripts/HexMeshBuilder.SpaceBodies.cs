using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class HexMeshBuilder
{
    public static Node3D CreateDetailedSunNode(
        Vector3 position,
        float radius,
        int seed,
        StarColor starColor = StarColor.Yellow,
        string nodeName = "Sun",
        SunSpectralClass spectralClass = SunSpectralClass.ClassG)
    {
        var root = new Node3D { Name = nodeName, Position = position };

        (Color sunBright, Color sunMid, Color sunWarm, Color coronaInnerColor, Color coronaOuterColor, Color omniColor) =
            ResolveSunPalette(spectralClass, starColor);

        bool isSupergiant = spectralClass == SunSpectralClass.RedSupergiant;
        bool isHypergiant = spectralClass is SunSpectralClass.BlueHypergiant or SunSpectralClass.ClassO;

        var coreMat = CelestialBodyPbrTextureFactory.CreateSunMaterial(
            sunWarm,
            sunMid,
            sunBright,
            isSupergiant ? 2.55f : (isHypergiant ? 2.75f : 2.30f),
            seed);
        root.AddChild(new MeshInstance3D
        {
            Name = "SunCore",
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2.0f, Rings = 32, RadialSegments = 64 },
            MaterialOverride = coreMat,
        });

        // Smooth concentric solar corona shells for radiant glow
        (string NodeName, float Scale, Color Tint, float Alpha)[] coronas = isSupergiant
            ? [
                ("SunCoronaInner", 1.24f, coronaInnerColor, 0.34f),
                ("SunCoronaOuter", 1.50f, coronaOuterColor, 0.16f),
                ("SunCoronaHalo", 1.78f, sunWarm, 0.08f),
            ]
            : isHypergiant
                ? [
                    ("SunCoronaInner", 1.26f, coronaInnerColor, 0.32f),
                    ("SunCoronaOuter", 1.54f, coronaOuterColor, 0.15f),
                ]
                : [
                    ("SunCoronaInner", 1.20f, coronaInnerColor, 0.28f),
                    ("SunCoronaOuter", 1.42f, coronaOuterColor, 0.12f),
                ];

        foreach ((string coronaName, float cScale, Color cTint, float cAlpha) in coronas)
        {
            ShaderMaterial coronaMat = SpaceNebulaShaderFactory.CreateSolarCoronaMaterial(
                cTint,
                Math.Clamp(cAlpha * 1.45f, 0.10f, 0.55f),
                isSupergiant ? 1.95f : 1.65f,
                falloffPower: 2.35f);
            root.AddChild(new MeshInstance3D
            {
                Name = coronaName,
                Mesh = new SphereMesh { Radius = radius * cScale, Height = radius * cScale * 2.0f, Rings = 32, RadialSegments = 64 },
                MaterialOverride = coronaMat,
            });
        }

        var omni = new OmniLight3D
        {
            Name = "SolarOmniLight",
            LightColor = omniColor,
            LightEnergy = isSupergiant ? 3.20f : (isHypergiant ? 2.90f : 2.35f),
            OmniRange = isSupergiant ? 32.0f : 20.0f,
            OmniAttenuation = 0.85f,
        };
        root.AddChild(omni);

        return root;
    }

    private static (Color Bright, Color Mid, Color Warm, Color CoronaInner, Color CoronaOuter, Color Omni) ResolveSunPalette(
        SunSpectralClass spectralClass,
        StarColor starColor) =>
        spectralClass switch
        {
            SunSpectralClass.RedSupergiant => (
                Color.FromHtml("#FEF08A"),
                Color.FromHtml("#EA580C"),
                Color.FromHtml("#991B1B"),
                Color.FromHtml("#FB923C"),
                Color.FromHtml("#DC2626"),
                Color.FromHtml("#FDBA74")),
            SunSpectralClass.BlueHypergiant or SunSpectralClass.ClassO => (
                Color.FromHtml("#F0F9FF"),
                Color.FromHtml("#38BDF8"),
                Color.FromHtml("#1D4ED8"),
                Color.FromHtml("#BAE6FD"),
                Color.FromHtml("#3B82F6"),
                Color.FromHtml("#E0F2FE")),
            SunSpectralClass.NeutronStar or SunSpectralClass.Pulsar => (
                Color.FromHtml("#ECFEFF"),
                Color.FromHtml("#22D3EE"),
                Color.FromHtml("#0E7490"),
                Color.FromHtml("#67E8F9"),
                Color.FromHtml("#06B6D4"),
                Color.FromHtml("#A5F3FC")),
            SunSpectralClass.WhiteDwarf or SunSpectralClass.ClassA => (
                Color.FromHtml("#FFFFFF"),
                Color.FromHtml("#E2E8F0"),
                Color.FromHtml("#94A3B8"),
                Color.FromHtml("#F8FAFC"),
                Color.FromHtml("#CBD5E1"),
                Color.FromHtml("#F1F5F9")),
            SunSpectralClass.OrangeDwarf or SunSpectralClass.ClassK => (
                Color.FromHtml("#FFEDD5"),
                Color.FromHtml("#F97316"),
                Color.FromHtml("#C2410C"),
                Color.FromHtml("#FDBA74"),
                Color.FromHtml("#EA580C"),
                Color.FromHtml("#FED7AA")),
            _ => starColor switch
            {
                StarColor.Blue => (
                    Color.FromHtml("#E0F2FE"),
                    Color.FromHtml("#38BDF8"),
                    Color.FromHtml("#0284C7"),
                    Color.FromHtml("#7DD3FC"),
                    Color.FromHtml("#3B82F6"),
                    Color.FromHtml("#BAE6FD")),
                StarColor.Red => (
                    Color.FromHtml("#FECACA"),
                    Color.FromHtml("#EF4444"),
                    Color.FromHtml("#991B1B"),
                    Color.FromHtml("#F87171"),
                    Color.FromHtml("#DC2626"),
                    Color.FromHtml("#FCA5A5")),
                StarColor.Orange => (
                    Color.FromHtml("#FFEDD5"),
                    Color.FromHtml("#F97316"),
                    Color.FromHtml("#C2410C"),
                    Color.FromHtml("#FDBA74"),
                    Color.FromHtml("#EA580C"),
                    Color.FromHtml("#FED7AA")),
                StarColor.White => (
                    Color.FromHtml("#FFFFFF"),
                    Color.FromHtml("#E2E8F0"),
                    Color.FromHtml("#94A3B8"),
                    Color.FromHtml("#F8FAFC"),
                    Color.FromHtml("#CBD5E1"),
                    Color.FromHtml("#F1F5F9")),
                StarColor.Cyan => (
                    Color.FromHtml("#ECFEFF"),
                    Color.FromHtml("#22D3EE"),
                    Color.FromHtml("#0E7490"),
                    Color.FromHtml("#67E8F9"),
                    Color.FromHtml("#06B6D4"),
                    Color.FromHtml("#A5F3FC")),
                _ => (
                    Color.FromHtml("#FEF08A"),
                    Color.FromHtml("#FACC15"),
                    Color.FromHtml("#F59E0B"),
                    Color.FromHtml("#FDE047"),
                    Color.FromHtml("#FB923C"),
                    Color.FromHtml("#FFE7A8")),
            },
        };

    public static Node3D CreateDetailedEarthNode(string name, Vector3 position, float radius, int seed)
    {
        var root = new Node3D { Name = name, Position = position };
        root.AddChild(new MeshInstance3D
        {
            Name = "EarthGlobe",
            Mesh = new SphereMesh
            {
                Radius = radius,
                Height = radius * 2.0f,
                Rings = 36,
                RadialSegments = 72,
            },
            MaterialOverride = CelestialBodyPbrTextureFactory.CreateEarthMaterial(seed),
        });

        // Drifting translucent white cloud shell (1.032x radius, rotating faster than globe)
        root.AddChild(new MeshInstance3D
        {
            Name = "EarthClouds",
            Mesh = new SphereMesh
            {
                Radius = radius * 1.032f,
                Height = radius * 2.064f,
                Rings = 32,
                RadialSegments = 64,
            },
            MaterialOverride = SpaceNebulaShaderFactory.CreateEarthCloudShellMaterial(),
        });

        // Soft cyan-blue Fresnel atmosphere rim shader hugging the limb
        root.AddChild(new MeshInstance3D
        {
            Name = "EarthAtmosphere",
            Mesh = new SphereMesh
            {
                Radius = radius * 1.058f,
                Height = radius * 2.116f,
                Rings = 32,
                RadialSegments = 64,
            },
            MaterialOverride = SpaceNebulaShaderFactory.CreateEarthAtmosphereMaterial(),
        });

        return root;
    }

    public static Node3D CreateDetailedMoonNode(string name, Vector3 position, float radius, int seed)
    {
        var root = new Node3D { Name = name, Position = position };
        root.AddChild(new MeshInstance3D
        {
            Name = "MoonMesh",
            Mesh = new SphereMesh
            {
                Radius = radius,
                Height = radius * 2.0f,
                Rings = 36,
                RadialSegments = 72,
            },
            MaterialOverride = CelestialBodyPbrTextureFactory.CreateMoonMaterial(seed),
        });
        return root;
    }

    public static Node3D CreateDetailedOuterPlanetNode(
        string name,
        Vector3 position,
        float radius,
        int variant,
        bool? hasRingsOverride = null,
        int seed = 0)
    {
        // Variant archetypes:
        // 0 = Banded amber/gold Gas Giant (Jupiter/Saturn; Saturn has rings)
        // 1 = Rusty red Mars with polar ice cap
        // 2 = Pale cyan Ice Giant (Uranus)
        // 3 = Cratered slate/bronze Barren rock (Mercury)
        // 4 = Dense warm amber Volcanic / Venusian cloud world (Venus)
        // 5 = Deep cobalt-blue Ice Giant (Neptune)
        int archetype = Math.Abs(variant) % 6;
        float tiltZ = archetype switch
        {
            0 => -10.0f,
            1 => 14.0f,
            2 => -24.0f,
            3 => 4.0f,
            4 => 6.0f,
            _ => -16.0f,
        };
        var root = new Node3D
        {
            Name = name,
            Position = position,
            RotationDegrees = new Vector3(0.0f, 0.0f, tiltZ),
        };

        (Color bandA, Color bandB, _, bool defaultRings) = archetype switch
        {
            0 => (Color.FromHtml("#FEF3C7"), Color.FromHtml("#D97706"), Color.FromHtml("#9A3412"), true),
            1 => (Color.FromHtml("#EA6A3B"), Color.FromHtml("#B43F22"), Color.FromHtml("#F8FAFC"), false),
            2 => (Color.FromHtml("#CFFAFE"), Color.FromHtml("#67E8F9"), Color.FromHtml("#0891B2"), false),
            3 => (Color.FromHtml("#CBD5E1"), Color.FromHtml("#64748B"), Color.FromHtml("#334155"), false),
            4 => (Color.FromHtml("#FDE68A"), Color.FromHtml("#F59E0B"), Color.FromHtml("#B45309"), false),
            _ => (Color.FromHtml("#93C5FD"), Color.FromHtml("#2563EB"), Color.FromHtml("#1E3A8A"), false),
        };
        bool hasRings = hasRingsOverride ?? (archetype == 0 && defaultRings);

        root.AddChild(new MeshInstance3D
        {
            Name = "PlanetBody",
            Mesh = new SphereMesh
            {
                Radius = radius,
                Height = radius * 2.0f,
                Rings = 36,
                RadialSegments = 72,
            },
            MaterialOverride = CelestialBodyPbrTextureFactory.CreateOuterPlanetMaterial(archetype, seed, hasRings),
        });

        if (archetype is 0 or 1 or 2 or 4 or 5)
        {
            ShaderMaterial rimMat = SpaceNebulaShaderFactory.CreateEarthAtmosphereMaterial();
            Color rimColor = archetype switch
            {
                0 => Color.FromHtml("#FDBA74"),
                1 => Color.FromHtml("#FDBA74"),
                4 => Color.FromHtml("#FBBF24"),
                5 => Color.FromHtml("#3B82F6"),
                _ => Color.FromHtml("#A5F3FC"),
            };
            rimMat.SetShaderParameter("rim_color", rimColor);
            rimMat.SetShaderParameter("rim_intensity", archetype == 1 ? 0.45f : (archetype == 0 ? 0.62f : (archetype == 4 ? 0.85f : 0.92f)));
            root.AddChild(new MeshInstance3D
            {
                Name = "PlanetAtmosphere",
                Mesh = new SphereMesh { Radius = radius * 1.052f, Height = radius * 2.104f, Rings = 32, RadialSegments = 64 },
                MaterialOverride = rimMat,
            });
        }

        if (hasRings)
        {
            float innerR = radius * 1.24f;
            float outerR = radius * 2.24f;
            using var ringSurf = new SurfaceTool();
            ringSurf.Begin(Mesh.PrimitiveType.Triangles);
            AddFlatRing(ringSurf, Vector3.Zero, innerR, outerR, 0.0f, 96, Colors.White);
            root.AddChild(new MeshInstance3D
            {
                Name = "PlanetaryRings",
                Mesh = ringSurf.Commit(),
                MaterialOverride = ExoticPlanetSphereShaderFactory.CreatePlanetaryRingMaterial(
                    bandA,
                    bandB,
                    innerR,
                    outerR),
                RotationDegrees = new Vector3(22.0f, 0.0f, -12.0f),
            });
        }

        return root;
    }

    public static Node3D CreateExoticPlanetNode(
        string name,
        Vector3 position,
        float radius,
        PlanetVisualTheme theme,
        int seed,
        bool? hasRingsOverride = null)
    {
        ArgumentNullException.ThrowIfNull(theme);
        var root = new Node3D
        {
            Name = name,
            Position = position,
            RotationDegrees = new Vector3(0.0f, 0.0f, theme.TiltDeg),
        };

        root.AddChild(new MeshInstance3D
        {
            Name = "PlanetBody",
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2.0f, Rings = 36, RadialSegments = 72 },
            MaterialOverride = CelestialBodyPbrTextureFactory.CreateExoticPlanetMaterial(theme, seed),
        });

        if (theme.HasClouds)
        {
            ShaderMaterial cloudMat = SpaceNebulaShaderFactory.CreateEarthCloudShellMaterial();
            cloudMat.SetShaderParameter("cloud_lit_color", theme.CloudColor);
            cloudMat.SetShaderParameter("cloud_shadow_color", theme.CloudColor.Darkened(0.32f));
            root.AddChild(new MeshInstance3D
            {
                Name = "PlanetClouds",
                Mesh = new SphereMesh { Radius = radius * 1.032f, Height = radius * 2.064f, Rings = 32, RadialSegments = 64 },
                MaterialOverride = cloudMat,
            });
        }

        if (theme.AtmosphereIntensity > 0.02f)
        {
            ShaderMaterial rimMat = SpaceNebulaShaderFactory.CreateEarthAtmosphereMaterial();
            rimMat.SetShaderParameter("rim_color", theme.AtmosphereRimColor);
            rimMat.SetShaderParameter("rim_intensity", theme.AtmosphereIntensity);
            root.AddChild(new MeshInstance3D
            {
                Name = "PlanetAtmosphere",
                Mesh = new SphereMesh { Radius = radius * 1.058f, Height = radius * 2.116f, Rings = 32, RadialSegments = 64 },
                MaterialOverride = rimMat,
            });
        }

        bool hasRings = hasRingsOverride ?? theme.HasRings;
        if (hasRings)
        {
            float innerR = radius * theme.RingInnerScale;
            float outerR = radius * theme.RingOuterScale;
            using var ringSurf = new SurfaceTool();
            ringSurf.Begin(Mesh.PrimitiveType.Triangles);
            AddFlatRing(ringSurf, Vector3.Zero, innerR, outerR, 0.0f, 96, Colors.White);
            root.AddChild(new MeshInstance3D
            {
                Name = "PlanetaryRings",
                Mesh = ringSurf.Commit(),
                MaterialOverride = ExoticPlanetSphereShaderFactory.CreatePlanetaryRingMaterial(
                    theme.RingColorA,
                    theme.RingColorB,
                    innerR,
                    outerR,
                    theme.RingOpacity),
                RotationDegrees = new Vector3(theme.RingTiltDeg, 0.0f, -12.0f),
            });
        }

        return root;
    }

    public static Node3D CreateSpaceJumpGateNode(string name, Vector3 position, float radius)
    {
        var root = new Node3D
        {
            Name = name,
            Position = position,
            RotationDegrees = new Vector3(22.0f, -26.0f, 10.0f),
        };

        var frameMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#334155"),
            Metallic = 0.68f,
            Roughness = 0.30f,
        };
        root.AddChild(new MeshInstance3D
        {
            Name = "JumpGateChassis",
            Mesh = new TorusMesh { InnerRadius = radius * 0.78f, OuterRadius = radius, Rings = 28, RingSegments = 10 },
            MaterialOverride = frameMat,
        });

        var plasmaMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#22E8FF"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = Color.FromHtml("#22E8FF"),
            EmissionEnergyMultiplier = 2.45f,
        };
        root.AddChild(new MeshInstance3D
        {
            Name = "JumpGatePlasmaRing",
            Mesh = new TorusMesh { InnerRadius = radius * 0.68f, OuterRadius = radius * 0.81f, Rings = 28, RingSegments = 8 },
            MaterialOverride = plasmaMat,
        });

        root.AddChild(new MeshInstance3D
        {
            Name = "JumpGatePortalDisc",
            Mesh = CreateUvDiscMesh(radius * 0.70f, 32),
            MaterialOverride = SpaceNebulaShaderFactory.CreateJumpGatePortalMaterial(),
        });

        return root;
    }

}
