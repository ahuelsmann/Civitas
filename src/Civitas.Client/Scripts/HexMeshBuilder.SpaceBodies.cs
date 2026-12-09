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
        string nodeName = "Sun")
    {
        var root = new Node3D { Name = nodeName, Position = position };

        using var coreSurface = new SurfaceTool();
        coreSurface.Begin(Mesh.PrimitiveType.Triangles);
        (Color sunBright, Color sunMid, Color sunWarm, Color coronaInnerColor, Color coronaOuterColor, Color omniColor) = starColor switch
        {
            StarColor.Blue => (
                Color.FromHtml("#E0F2FE"),
                Color.FromHtml("#38BDF8"),
                Color.FromHtml("#0284C7"),
                Color.FromHtml("#7DD3FC"),
                Color.FromHtml("#3B82F6"),
                Color.FromHtml("#BAE6FD")),
            StarColor.Red => (
                Color.FromHtml("#FED7AA"),
                Color.FromHtml("#F97316"),
                Color.FromHtml("#DC2626"),
                Color.FromHtml("#FB923C"),
                Color.FromHtml("#EF4444"),
                Color.FromHtml("#FDBA74")),
            _ => (
                Color.FromHtml("#FEF08A"),
                Color.FromHtml("#FACC15"),
                Color.FromHtml("#F59E0B"),
                Color.FromHtml("#FDE047"),
                Color.FromHtml("#FB923C"),
                Color.FromHtml("#FFE7A8")),
        };

        int idx = 0;
        foreach ((Vector3 a, Vector3 b, Vector3 c) in BuildIcosphereTriangles(2))
        {
            uint h = NextHash(unchecked((uint)(seed ^ (idx * 2654435761u))));
            float s0 = 0.96f + ((h & 0x0F) / 15.0f * 0.08f);
            float s1 = 0.96f + (((h >> 4) & 0x0F) / 15.0f * 0.08f);
            float s2 = 0.96f + (((h >> 8) & 0x0F) / 15.0f * 0.08f);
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
            EmissionEnergyMultiplier = 2.40f,
        };
        root.AddChild(new MeshInstance3D { Name = "SunCore", Mesh = coreSurface.Commit(), MaterialOverride = coreMat });

        // Multi-shell translucent solar corona for radiant glow matching 1a
        ReadOnlySpan<(string NodeName, float Scale, Color Tint, float Alpha)> coronas =
        [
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
                EmissionEnergyMultiplier = 1.65f,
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
            LightEnergy = 2.35f,
            OmniRange = 20.0f,
            OmniAttenuation = 0.85f,
        };
        root.AddChild(omni);

        return root;
    }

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

    public static Node3D CreateDetailedOuterPlanetNode(string name, Vector3 position, float radius, int variant)
    {
        int archetype = variant % 3;
        float tiltZ = archetype switch
        {
            0 => -10.0f,
            1 => 14.0f,
            _ => -18.0f,
        };
        var root = new Node3D
        {
            Name = name,
            Position = position,
            RotationDegrees = new Vector3(0.0f, 0.0f, tiltZ),
        };
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        // 0 = banded amber/cream Gas Giant with Saturn rings, 1 = rusty red Mars with polar cap, 2 = pale cyan Ice Giant
        (Color bandA, Color bandB, Color bandC, bool hasRings) = archetype switch
        {
            0 => (Color.FromHtml("#FEF3C7"), Color.FromHtml("#D97706"), Color.FromHtml("#92400E"), true),
            1 => (Color.FromHtml("#EA6A3B"), Color.FromHtml("#B43F22"), Color.FromHtml("#F8FAFC"), false),
            _ => (Color.FromHtml("#CFFAFE"), Color.FromHtml("#38BDF8"), Color.FromHtml("#0369A1"), false),
        };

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
            Roughness = archetype == 1 ? 0.80f : 0.58f,
            EmissionEnabled = true,
            Emission = bandB,
            EmissionEnergyMultiplier = 0.18f,
        };
        root.AddChild(new MeshInstance3D { Name = "PlanetBody", Mesh = surface.Commit(), MaterialOverride = mat });

        if (archetype == 2)
        {
            ShaderMaterial iceRimMat = SpaceNebulaShaderFactory.CreateEarthAtmosphereMaterial();
            iceRimMat.SetShaderParameter("rim_color", Color.FromHtml("#A5F3FC"));
            iceRimMat.SetShaderParameter("rim_intensity", 0.90f);
            root.AddChild(new MeshInstance3D
            {
                Name = "IceAtmosphere",
                Mesh = new SphereMesh { Radius = radius * 1.10f, Height = radius * 2.20f, Rings = 12, RadialSegments = 18 },
                MaterialOverride = iceRimMat,
            });
        }

        if (hasRings)
        {
            using var ringSurf = new SurfaceTool();
            ringSurf.Begin(Mesh.PrimitiveType.Triangles);
            AddFlatRing(ringSurf, Vector3.Zero, radius * 1.32f, radius * 1.86f, 0.0f, 32, bandA with { A = 0.66f });
            AddFlatRing(ringSurf, Vector3.Zero, radius * 1.92f, radius * 2.18f, 0.0f, 32, bandB with { A = 0.44f });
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

    public static Node3D CreateAsteroidOutpostNode(string name, Vector3 position, int seed)
    {
        var root = new Node3D { Name = name, Position = position };
        using var baseRockSurf = new SurfaceTool();
        baseRockSurf.Begin(Mesh.PrimitiveType.Triangles);

        using var glowSurf = new SurfaceTool();
        glowSurf.Begin(Mesh.PrimitiveType.Triangles);

        Color rockLight = Color.FromHtml("#A8A29E");
        Color rockDark = Color.FromHtml("#57534E");
        Color metal = Color.FromHtml("#CBD5E1");
        Color metalDark = Color.FromHtml("#64748B");
        Color cyan = Color.FromHtml("#22E8FF");
        Color warmWindow = Color.FromHtml("#FEF08A");

        // Primary faceted asteroid body + illuminated orbital outpost dome & landing pad matching 1a top-left
        AddFacetedCloudSphere(baseRockSurf, new Vector3(0.0f, 0.04f, 0.0f), new Vector3(0.32f, 0.21f, 0.26f), subdivisions: 1, rockLight, rockDark);
        AddFlatRing(baseRockSurf, new Vector3(0.0f, 0.19f, 0.0f), 0.16f, 0.25f, 0.19f, 12, metalDark);
        AddBox(baseRockSurf, new Vector3(0.0f, 0.25f, 0.0f), new Vector3(0.20f, 0.14f, 0.20f), metal, metalDark);
        AddPrism(baseRockSurf, new Vector3(-0.04f, 0.32f, -0.02f), 0.08f, 0.13f, 6, metal, metalDark);
        AddBox(glowSurf, new Vector3(0.0f, 0.26f, 0.105f), new Vector3(0.11f, 0.032f, 0.012f), warmWindow, warmWindow);
        AddBox(glowSurf, new Vector3(0.105f, 0.26f, 0.0f), new Vector3(0.012f, 0.032f, 0.11f), warmWindow, warmWindow);

        root.AddChild(new MeshInstance3D
        {
            Name = "AsteroidOutpostBase",
            Mesh = baseRockSurf.Commit(),
            MaterialOverride = CreateVertexColorMaterial(roughness: 0.82f),
        });
        root.AddChild(new MeshInstance3D
        {
            Name = "AsteroidOutpostWindows",
            Mesh = glowSurf.Commit(),
            MaterialOverride = CreateVertexColorMaterial(unshaded: true, emissionEnergy: 1.95f),
        });

        var radarPivot = new Node3D { Name = "OutpostRadarPivot", Position = new Vector3(-0.04f, 0.46f, -0.02f) };
        using var radarSurf = new SurfaceTool();
        radarSurf.Begin(Mesh.PrimitiveType.Triangles);
        AddBox(radarSurf, Vector3.Zero, new Vector3(0.09f, 0.025f, 0.025f), cyan, cyan);
        AddBox(radarSurf, new Vector3(0.0f, 0.025f, 0.0f), new Vector3(0.035f, 0.035f, 0.035f), cyan, cyan);
        radarPivot.AddChild(new MeshInstance3D
        {
            Name = "RadarBeaconMesh",
            Mesh = radarSurf.Commit(),
            MaterialOverride = CreateVertexColorMaterial(unshaded: true, emissionEnergy: 2.15f),
        });
        root.AddChild(radarPivot);

        // Orbiting tumbling satellite asteroid rocks
        var cluster = new Node3D { Name = "AsteroidCluster" };
        uint h = unchecked((uint)seed);
        ReadOnlySpan<(float Dx, float Dy, float Dz, float S)> chunks =
        [
            (-0.46f, 0.05f, -0.24f, 0.145f),
            (0.44f, 0.03f, 0.26f, 0.125f),
            (-0.30f, -0.01f, 0.40f, 0.105f),
            (0.36f, 0.09f, -0.34f, 0.115f),
            (0.08f, 0.02f, -0.46f, 0.095f),
        ];
        Material rockMat = CreateVertexColorMaterial(roughness: 0.88f);
        for (int i = 0; i < chunks.Length; i++)
        {
            (float dx, float dy, float dz, float s) = chunks[i];
            float j = (((h >> (i * 3)) & 0x07) / 7.0f - 0.5f) * 0.08f;
            using var chunkSurf = new SurfaceTool();
            chunkSurf.Begin(Mesh.PrimitiveType.Triangles);
            AddFacetedCloudSphere(chunkSurf, Vector3.Zero, new Vector3(s, s * 0.78f, s * 0.90f), 1, rockLight, rockDark);
            cluster.AddChild(new MeshInstance3D
            {
                Name = $"AsteroidRock_{i}",
                Position = new Vector3(dx + j, dy, dz - j),
                Mesh = chunkSurf.Commit(),
                MaterialOverride = rockMat,
            });
        }

        root.AddChild(cluster);
        return root;
    }

}
