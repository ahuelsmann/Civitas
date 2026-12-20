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

        using var coreSurface = new SurfaceTool();
        coreSurface.Begin(Mesh.PrimitiveType.Triangles);
        (Color sunBright, Color sunMid, Color sunWarm, Color coronaInnerColor, Color coronaOuterColor, Color omniColor) =
            ResolveSunPalette(spectralClass, starColor);

        bool isSupergiant = spectralClass == SunSpectralClass.RedSupergiant;
        bool isHypergiant = spectralClass is SunSpectralClass.BlueHypergiant or SunSpectralClass.ClassO;
        float reliefMin = isSupergiant ? 0.92f : 0.96f;
        float reliefSpan = isSupergiant ? 0.17f : 0.08f;

        int idx = 0;
        foreach ((Vector3 a, Vector3 b, Vector3 c) in BuildIcosphereTriangles(isSupergiant ? 3 : 2))
        {
            uint h = NextHash(unchecked((uint)(seed ^ (idx * 2654435761u))));
            float s0 = reliefMin + ((h & 0x0F) / 15.0f * reliefSpan);
            float s1 = reliefMin + (((h >> 4) & 0x0F) / 15.0f * reliefSpan);
            float s2 = reliefMin + (((h >> 8) & 0x0F) / 15.0f * reliefSpan);
            float mix = ((h >> 12) & 0xFF) / 255.0f;
            Color col = mix < 0.35f ? sunWarm.Lerp(sunMid, mix / 0.35f) : sunMid.Lerp(sunBright, (mix - 0.35f) / 0.65f);
            AddFlatTriangle(coreSurface, a * (radius * s0), c * (radius * s2), b * (radius * s1), col);
            idx++;
        }

        var coreMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.30f,
            EmissionEnabled = true,
            Emission = sunMid,
            EmissionEnergyMultiplier = isSupergiant ? 2.65f : (isHypergiant ? 2.85f : 2.40f),
        };
        root.AddChild(new MeshInstance3D { Name = "SunCore", Mesh = coreSurface.Commit(), MaterialOverride = coreMat });

        // Multi-shell translucent solar corona for radiant glow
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
            var coronaMat = new StandardMaterial3D
            {
                AlbedoColor = cTint with { A = cAlpha },
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                EmissionEnabled = true,
                Emission = cTint,
                EmissionEnergyMultiplier = isSupergiant ? 1.95f : 1.65f,
            };
            root.AddChild(new MeshInstance3D
            {
                Name = coronaName,
                Mesh = new SphereMesh { Radius = radius * cScale, Height = radius * cScale * 2.0f, Rings = 14, RadialSegments = 20 },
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
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color oceanDeep = Color.FromHtml("#1D4ED8");
        Color oceanMid = Color.FromHtml("#2563EB");
        Color coastShelf = Color.FromHtml("#06B6D4");
        Color landLush = Color.FromHtml("#22C55E");
        Color landOlive = Color.FromHtml("#65A30D");
        Color landHigh = Color.FromHtml("#CA8A04");
        Color iceCap = Color.FromHtml("#F8FAFC");

        float seedPhase = (seed & 0xFF) * 0.04f;
        foreach ((Vector3 a, Vector3 b, Vector3 c) in BuildIcosphereTriangles(3))
        {
            Vector3 n = (a + b + c).Normalized();
            float polarThresh = 0.78f + (0.06f * MathF.Sin((n.X * 6.0f) + seedPhase));
            float continent = MathF.Sin((n.X * 3.1f) + seedPhase) * MathF.Cos((n.Z * 2.7f) - seedPhase)
                            + (0.52f * MathF.Sin((n.Y * 4.0f) - (n.X * 2.4f)))
                            + (0.32f * MathF.Cos((n.Z * 5.2f) + (n.Y * 3.6f)));

            Color facetColor;
            float rScale = 1.0f;
            if (MathF.Abs(n.Y) > polarThresh)
            {
                facetColor = iceCap;
                rScale = 1.015f;
            }
            else if (continent > 0.38f)
            {
                facetColor = landHigh;
                rScale = 1.032f;
            }
            else if (continent > 0.14f)
            {
                facetColor = continent > 0.25f ? landOlive : landLush;
                rScale = 1.020f;
            }
            else if (continent > 0.03f)
            {
                facetColor = coastShelf;
            }
            else
            {
                facetColor = continent > -0.25f ? oceanMid : oceanDeep;
            }

            AddFlatTriangle(surface, a * (radius * rScale), c * (radius * rScale), b * (radius * rScale), facetColor);
        }

        var globeMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.58f,
            EmissionEnabled = true,
            Emission = Color.FromHtml("#1E40AF"),
            EmissionEnergyMultiplier = 0.20f,
        };
        root.AddChild(new MeshInstance3D { Name = "EarthGlobe", Mesh = surface.Commit(), MaterialOverride = globeMat });

        // Drifting translucent white cloud shell (1.045x radius, rotating faster than globe)
        root.AddChild(new MeshInstance3D
        {
            Name = "EarthClouds",
            Mesh = new SphereMesh { Radius = radius * 1.045f, Height = radius * 2.09f, Rings = 16, RadialSegments = 24 },
            MaterialOverride = SpaceNebulaShaderFactory.CreateEarthCloudShellMaterial(),
        });

        // Soft cyan-blue Fresnel atmosphere rim shader matching 1a
        root.AddChild(new MeshInstance3D
        {
            Name = "EarthAtmosphere",
            Mesh = new SphereMesh { Radius = radius * 1.13f, Height = radius * 2.26f, Rings = 16, RadialSegments = 24 },
            MaterialOverride = SpaceNebulaShaderFactory.CreateEarthAtmosphereMaterial(),
        });

        return root;
    }

    public static Node3D CreateDetailedMoonNode(string name, Vector3 position, float radius, int seed)
    {
        var root = new Node3D { Name = name, Position = position };
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        // Deterministic crater centers distributed around the lunar sphere
        Vector3[] craterDirs =
        [
            new Vector3(0.45f, 0.55f, 0.70f).Normalized(),
            new Vector3(-0.62f, 0.35f, 0.70f).Normalized(),
            new Vector3(0.20f, -0.42f, 0.88f).Normalized(),
            new Vector3(-0.35f, -0.50f, -0.79f).Normalized(),
            new Vector3(0.75f, -0.25f, -0.61f).Normalized(),
            new Vector3(-0.78f, 0.45f, -0.43f).Normalized(),
            new Vector3(0.05f, 0.88f, -0.47f).Normalized(),
        ];

        Color lunarLight = Color.FromHtml("#DDE4EE");
        Color lunarMid = Color.FromHtml("#9CA6B5");
        Color lunarCrater = Color.FromHtml("#5B6575");

        static float EvaluateMoonDisplacement(Vector3 unitP, ReadOnlySpan<Vector3> dirs)
        {
            float d = 0.0f;
            for (int i = 0; i < dirs.Length; i++)
            {
                float angDist = MathF.Acos(Math.Clamp(unitP.Dot(dirs[i]), -1.0f, 1.0f));
                float bowlR = 0.24f + ((i % 3) * 0.08f);
                if (angDist < bowlR)
                {
                    d += -0.10f * (1.0f - (angDist / bowlR));
                }
                else if (angDist < bowlR * 1.32f)
                {
                    d += 0.045f;
                }
            }

            return 1.0f + d;
        }

        _ = seed;
        foreach ((Vector3 a, Vector3 b, Vector3 c) in BuildIcosphereTriangles(3))
        {
            float da = EvaluateMoonDisplacement(a, craterDirs);
            float db = EvaluateMoonDisplacement(b, craterDirs);
            float dc = EvaluateMoonDisplacement(c, craterDirs);
            float avgD = (da + db + dc) / 3.0f;
            Color col = avgD < 0.965f ? lunarCrater : (avgD > 1.015f ? lunarLight : lunarMid);
            AddFlatTriangle(surface, a * (radius * da), c * (radius * dc), b * (radius * db), col);
        }

        var moonMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.88f,
            EmissionEnabled = true,
            Emission = lunarMid,
            EmissionEnergyMultiplier = 0.14f,
        };
        root.AddChild(new MeshInstance3D { Name = "MoonMesh", Mesh = surface.Commit(), MaterialOverride = moonMat });
        return root;
    }

    public static Node3D CreateDetailedOuterPlanetNode(
        string name,
        Vector3 position,
        float radius,
        int variant,
        bool? hasRingsOverride = null)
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
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        (Color bandA, Color bandB, Color bandC, bool defaultRings) = archetype switch
        {
            0 => (Color.FromHtml("#FEF3C7"), Color.FromHtml("#D97706"), Color.FromHtml("#9A3412"), true),
            1 => (Color.FromHtml("#EA6A3B"), Color.FromHtml("#B43F22"), Color.FromHtml("#F8FAFC"), false),
            2 => (Color.FromHtml("#CFFAFE"), Color.FromHtml("#67E8F9"), Color.FromHtml("#0891B2"), false),
            3 => (Color.FromHtml("#CBD5E1"), Color.FromHtml("#64748B"), Color.FromHtml("#334155"), false),
            4 => (Color.FromHtml("#FDE68A"), Color.FromHtml("#F59E0B"), Color.FromHtml("#B45309"), false),
            _ => (Color.FromHtml("#93C5FD"), Color.FromHtml("#2563EB"), Color.FromHtml("#1E3A8A"), false),
        };
        bool hasRings = hasRingsOverride ?? (archetype == 0 && defaultRings);

        foreach ((Vector3 a, Vector3 b, Vector3 c) in BuildIcosphereTriangles(3))
        {
            Vector3 n = (a + b + c).Normalized();
            Color col;
            if (archetype == 1)
            {
                if (MathF.Abs(n.Y) > 0.81f)
                {
                    col = bandC;
                }
                else
                {
                    float patch = 0.5f + (0.5f * MathF.Sin((n.X * 6.5f) + (n.Z * 5.2f)) * MathF.Cos(n.Y * 4.2f));
                    col = bandA.Lerp(bandB, patch);
                }
            }
            else if (archetype == 0)
            {
                float band = 0.5f + (0.5f * MathF.Sin(n.Y * 14.0f));
                col = band < 0.32f ? bandC.Lerp(bandB, band / 0.32f) : bandB.Lerp(bandA, (band - 0.32f) / 0.68f);
            }
            else if (archetype == 3)
            {
                float crater = 0.5f + (0.5f * MathF.Sin((n.X * 8.0f) + (n.Z * 7.0f)) * MathF.Cos(n.Y * 6.5f));
                col = crater < 0.35f ? bandC.Lerp(bandB, crater / 0.35f) : bandB.Lerp(bandA, (crater - 0.35f) / 0.65f);
            }
            else if (archetype == 4)
            {
                float swirl = 0.5f + (0.5f * MathF.Sin((n.Y * 8.0f) + (0.65f * MathF.Sin(n.X * 5.0f + n.Z * 4.0f))));
                col = swirl < 0.36f ? bandC.Lerp(bandB, swirl / 0.36f) : bandB.Lerp(bandA, (swirl - 0.36f) / 0.64f);
            }
            else
            {
                float iceBand = 0.5f + (0.5f * MathF.Sin((n.Y * 9.0f) + (0.4f * MathF.Cos(n.X * 4.0f))));
                col = MathF.Abs(n.Y) > 0.78f ? bandA : bandB.Lerp(bandC, iceBand * 0.68f);
            }

            AddFlatTriangle(surface, a * radius, c * radius, b * radius, col);
        }

        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = archetype is 1 or 3 ? 0.84f : 0.58f,
            EmissionEnabled = true,
            Emission = bandB,
            EmissionEnergyMultiplier = archetype == 3 ? 0.08f : 0.18f,
        };
        root.AddChild(new MeshInstance3D { Name = "PlanetBody", Mesh = surface.Commit(), MaterialOverride = mat });

        if (archetype is 2 or 4 or 5)
        {
            ShaderMaterial rimMat = SpaceNebulaShaderFactory.CreateEarthAtmosphereMaterial();
            Color rimColor = archetype switch
            {
                4 => Color.FromHtml("#FBBF24"),
                5 => Color.FromHtml("#3B82F6"),
                _ => Color.FromHtml("#A5F3FC"),
            };
            rimMat.SetShaderParameter("rim_color", rimColor);
            rimMat.SetShaderParameter("rim_intensity", archetype == 4 ? 0.85f : 0.92f);
            root.AddChild(new MeshInstance3D
            {
                Name = "PlanetAtmosphere",
                Mesh = new SphereMesh { Radius = radius * 1.10f, Height = radius * 2.20f, Rings = 12, RadialSegments = 18 },
                MaterialOverride = rimMat,
            });
        }

        if (hasRings)
        {
            using var ringSurf = new SurfaceTool();
            ringSurf.Begin(Mesh.PrimitiveType.Triangles);
            AddFlatRing(ringSurf, Vector3.Zero, radius * 1.24f, radius * 1.42f, 0.0f, 36, bandC with { A = 0.36f });
            AddFlatRing(ringSurf, Vector3.Zero, radius * 1.46f, radius * 1.88f, 0.0f, 40, bandA with { A = 0.76f });
            AddFlatRing(ringSurf, Vector3.Zero, radius * 1.94f, radius * 2.24f, 0.0f, 40, bandB with { A = 0.52f });
            var ringMat = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                VertexColorIsSrgb = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                Roughness = 0.52f,
                EmissionEnabled = true,
                Emission = bandA,
                EmissionEnergyMultiplier = 0.16f,
            };
            root.AddChild(new MeshInstance3D
            {
                Name = "PlanetaryRings",
                Mesh = ringSurf.Commit(),
                MaterialOverride = ringMat,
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
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2.0f, Rings = 20, RadialSegments = 28 },
            MaterialOverride = ExoticPlanetSphereShaderFactory.CreatePlanetSphereMaterial(theme, seed),
        });

        if (theme.HasClouds)
        {
            ShaderMaterial cloudMat = SpaceNebulaShaderFactory.CreateEarthCloudShellMaterial();
            cloudMat.SetShaderParameter("cloud_lit_color", theme.CloudColor);
            cloudMat.SetShaderParameter("cloud_shadow_color", theme.CloudColor.Darkened(0.32f));
            root.AddChild(new MeshInstance3D
            {
                Name = "PlanetClouds",
                Mesh = new SphereMesh { Radius = radius * 1.045f, Height = radius * 2.09f, Rings = 14, RadialSegments = 22 },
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
                Mesh = new SphereMesh { Radius = radius * 1.11f, Height = radius * 2.22f, Rings = 14, RadialSegments = 20 },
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
            AddFlatRing(ringSurf, Vector3.Zero, innerR, outerR, 0.0f, 48, Colors.White);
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
