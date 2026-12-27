using Civitas.Client.V2.World;
using Civitas.Core.Generation;
using Civitas.Core.Space;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal sealed class SolarSystemV2Builder
{
    private sealed class OrbitingBody
    {
        public required Node3D Pivot { get; init; }
        public required MeshInstance3D Sphere { get; init; }
        public required float OrbitRadius { get; init; }
        public required float OrbitSpeed { get; init; }
        public required float SpinSpeed { get; init; }
        public required float PickRadius { get; init; }
        public required WorldThemeV2 TargetTheme { get; init; }
        public required string DisplayName { get; init; }
        public float Angle { get; set; }
        public OrbitingBody? ParentBody { get; init; }
    }

    private readonly List<OrbitingBody> _bodies = [];
    private Node3D? _asteroidBeltNode;
    private MeshInstance3D? _sunNode;

    public Node3D BuildSolarSystem(MultiScaleCampaignSession campaign)
    {
        _bodies.Clear();
        var root = new Node3D { Name = "SolarSystemV2" };
        var rng = new DeterministicRngV2((uint)(campaign.WorldSeed.Value ^ 0x534F_4C02UL));

        StarSystemMap map = campaign.HomeStarSystemSession.Map;

        BuildStarfieldBackdrop(root, ref rng, count: 420, minRadius: 115f, maxRadius: 190f);
        BuildSunAndCorona(root);

        var orbitRadii = new List<float>();
        var planetShader = GD.Load<Shader>("res://Shaders/planet_space_v2.gdshader");
        OrbitingBody? earthBody = null;

        // Read real Civitas.Core Sol planets and map each to its iconic stylized orbit & palette
        foreach (PlanetDescriptor planet in map.Planets)
        {
            (float orbitR, float radius, float baseAngleDeg, float orbitSpeed, WorldThemeV2 theme, string nameDe) = ResolveSolPlanetLayout(planet.Name);
            orbitRadii.Add(orbitR);

            // Blend deterministic Core angle with clean iconic framing so all planets read clearly
            (int col, int row) = planet.SystemCoord.ToOffset();
            (int sunCol, int sunRow) = map.SunCoord.ToOffset();
            float coreAngle = MathF.Atan2(row - sunRow, col - sunCol);
            float startAngle = Mathf.LerpAngle(Mathf.DegToRad(baseAngleDeg), coreAngle, 0.28f);

            OrbitingBody body = CreatePlanetBody(
                root,
                planetShader,
                planet.Name,
                nameDe,
                orbitR,
                radius,
                startAngle,
                orbitSpeed,
                theme,
                planet.Id);
            _bodies.Add(body);

            if (string.Equals(planet.Name, "Earth", StringComparison.OrdinalIgnoreCase))
            {
                earthBody = body;
            }
        }

        // Earth's orbiting Moon (Luna)
        if (earthBody is not null)
        {
            OrbitingBody moon = CreateMoonBody(earthBody, planetShader);
            _bodies.Add(moon);
        }

        BuildOrbitRibbons(root, orbitRadii);
        _asteroidBeltNode = BuildAsteroidBelt(root, innerRadius: 24.8f, outerRadius: 28.4f, count: 220, ref rng);

        return root;
    }

    public void UpdateAnimation(double delta)
    {
        float dt = (float)delta;
        if (_sunNode is not null && GodotObject.IsInstanceValid(_sunNode))
        {
            _sunNode.RotateY(dt * 0.14f);
        }

        if (_asteroidBeltNode is not null && GodotObject.IsInstanceValid(_asteroidBeltNode))
        {
            _asteroidBeltNode.RotateY(dt * 0.032f);
        }

        foreach (OrbitingBody body in _bodies)
        {
            if (!GodotObject.IsInstanceValid(body.Pivot)) continue;

            body.Angle += dt * body.OrbitSpeed;
            Vector3 center = body.ParentBody is not null && GodotObject.IsInstanceValid(body.ParentBody.Pivot)
                ? body.ParentBody.Pivot.Position
                : Vector3.Zero;
            body.Pivot.Position = center + new Vector3(
                MathF.Cos(body.Angle) * body.OrbitRadius,
                0f,
                MathF.Sin(body.Angle) * body.OrbitRadius);

            if (GodotObject.IsInstanceValid(body.Sphere))
            {
                body.Sphere.RotateY(dt * body.SpinSpeed);
            }
        }
    }

    public bool TryPickPlanet(Vector3 rayOrigin, Vector3 rayDir, out WorldThemeV2 targetTheme, out string planetName) =>
        TryPickPlanetWithPosition(rayOrigin, rayDir, out targetTheme, out planetName, out _);

    public bool TryPickPlanetWithPosition(
        Vector3 rayOrigin,
        Vector3 rayDir,
        out WorldThemeV2 targetTheme,
        out string planetName,
        out Vector3 worldPos)
    {
        targetTheme = WorldThemeV2.Earth;
        planetName = string.Empty;
        worldPos = Vector3.Zero;
        float bestDist = float.MaxValue;
        bool found = false;

        foreach (OrbitingBody body in _bodies)
        {
            if (!GodotObject.IsInstanceValid(body.Pivot)) continue;
            Vector3 pos = body.Pivot.GlobalPosition;
            Vector3 oc = pos - rayOrigin;
            float t = oc.Dot(rayDir);
            if (t < 0f) continue;

            Vector3 closest = rayOrigin + (rayDir * t);
            float distToCenter = (closest - pos).Length();
            if (distToCenter <= body.PickRadius && t < bestDist)
            {
                bestDist = t;
                targetTheme = body.TargetTheme;
                planetName = body.DisplayName;
                worldPos = pos;
                found = true;
            }
        }

        return found;
    }

    private void BuildSunAndCorona(Node3D root)
    {
        var sunShader = GD.Load<Shader>("res://Shaders/sun_corona_v2.gdshader");
        var sunMat = new ShaderMaterial { Shader = sunShader };

        _sunNode = new MeshInstance3D
        {
            Name = "SolSunV2",
            Mesh = new SphereMesh { Radius = 3.85f, Height = 7.70f, RadialSegments = 36, Rings = 24 },
            MaterialOverride = sunMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        root.AddChild(_sunNode);

        // Soft radial additive corona glow billboard (zero hard circular rim)
        var glowShader = GD.Load<Shader>("res://Shaders/star_glow_v2.gdshader");
        var haloMat = new ShaderMaterial { Shader = glowShader };
        haloMat.SetShaderParameter("glow_tint", new Color(1.0f, 0.76f, 0.28f));
        haloMat.SetShaderParameter("intensity", 1.55f);
        haloMat.SetShaderParameter("use_instance_color", false);
        root.AddChild(new MeshInstance3D
        {
            Name = "SolCoronaHaloV2",
            Mesh = new QuadMesh { Size = new Vector2(15.5f, 15.5f) },
            MaterialOverride = haloMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        root.AddChild(new OmniLight3D
        {
            Name = "SolSunLightV2",
            Position = Vector3.Zero,
            LightColor = new Color(1.0f, 0.93f, 0.78f),
            LightEnergy = 4.2f,
            OmniRange = 140.0f,
            OmniAttenuation = 0.45f,
            ShadowEnabled = false,
        });

        root.AddChild(CreateSpaceLabel("Sol", new Vector3(0f, 5.2f, 0f), new Color(1.0f, 0.90f, 0.58f), 42));
    }

    private static OrbitingBody CreatePlanetBody(
        Node3D root,
        Shader planetShader,
        string coreName,
        string nameDe,
        float orbitRadius,
        float planetRadius,
        float startAngle,
        float orbitSpeed,
        WorldThemeV2 targetTheme,
        int id)
    {
        var pivot = new Node3D
        {
            Name = $"SolPlanet_{coreName}",
            Position = new Vector3(MathF.Cos(startAngle) * orbitRadius, 0f, MathF.Sin(startAngle) * orbitRadius),
        };
        root.AddChild(pivot);

        var mat = CreatePlanetMaterial(planetShader, coreName, id);
        var sphere = new MeshInstance3D
        {
            Name = $"{coreName}Sphere",
            Mesh = new SphereMesh { Radius = planetRadius, Height = planetRadius * 2f, RadialSegments = 32, Rings = 20 },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        pivot.AddChild(sphere);

        if (string.Equals(coreName, "Saturn", StringComparison.OrdinalIgnoreCase))
        {
            AddSaturnRings(pivot, planetRadius);
        }
        else if (string.Equals(coreName, "Earth", StringComparison.OrdinalIgnoreCase))
        {
            // Subtle golden homeworld selection ring around Earth
            var ringMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.45f, 0.92f, 1.0f, 0.58f),
                EmissionEnabled = true,
                Emission = new Color(0.35f, 0.85f, 1.0f),
                EmissionEnergyMultiplier = 1.4f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            };
            pivot.AddChild(new MeshInstance3D
            {
                Name = "EarthHomeRing",
                Mesh = new TorusMesh { InnerRadius = planetRadius * 1.45f, OuterRadius = planetRadius * 1.56f, Rings = 32, RingSegments = 8 },
                MaterialOverride = ringMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        Color labelCol = coreName switch
        {
            "Earth" => new Color(0.62f, 0.94f, 1.0f),
            "Mars" => new Color(1.0f, 0.72f, 0.54f),
            _ => new Color(0.86f, 0.90f, 0.96f),
        };
        pivot.AddChild(CreateSpaceLabel(nameDe, new Vector3(0f, planetRadius + 1.15f, 0f), labelCol, 34));

        return new OrbitingBody
        {
            Pivot = pivot,
            Sphere = sphere,
            OrbitRadius = orbitRadius,
            OrbitSpeed = orbitSpeed,
            SpinSpeed = 0.25f + ((id % 3) * 0.08f),
            PickRadius = MathF.Max(planetRadius * 1.85f, 2.2f),
            TargetTheme = targetTheme,
            DisplayName = nameDe,
            Angle = startAngle,
        };
    }

    private static OrbitingBody CreateMoonBody(OrbitingBody earthBody, Shader planetShader)
    {
        var parent = earthBody.Pivot.GetParent<Node3D>();
        const float moonOrbit = 3.1f;
        const float moonAngle = 0.85f;
        var pivot = new Node3D
        {
            Name = "SolMoon_Luna",
            Position = earthBody.Pivot.Position + new Vector3(MathF.Cos(moonAngle) * moonOrbit, 0f, MathF.Sin(moonAngle) * moonOrbit),
        };
        parent.AddChild(pivot);

        var mat = CreatePlanetMaterial(planetShader, "Moon", 99);
        var sphere = new MeshInstance3D
        {
            Name = "LunaSphere",
            Mesh = new SphereMesh { Radius = 0.48f, Height = 0.96f, RadialSegments = 20, Rings = 14 },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        pivot.AddChild(sphere);
        pivot.AddChild(CreateSpaceLabel("Mond", new Vector3(0f, 1.0f, 0f), new Color(0.84f, 0.87f, 0.94f), 26));

        return new OrbitingBody
        {
            Pivot = pivot,
            Sphere = sphere,
            OrbitRadius = moonOrbit,
            OrbitSpeed = 0.42f,
            SpinSpeed = 0.15f,
            PickRadius = 1.45f,
            TargetTheme = WorldThemeV2.Moon,
            DisplayName = "Mond (Luna)",
            Angle = moonAngle,
            ParentBody = earthBody,
        };
    }

    private static void AddSaturnRings(Node3D saturnPivot, float planetRadius)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        const int segs = 48;
        float innerR = planetRadius * 1.38f;
        float outerR = planetRadius * 2.42f;
        var colInner = new Color(0.92f, 0.82f, 0.62f, 0.82f);
        var colOuter = new Color(0.76f, 0.66f, 0.50f, 0.48f);

        for (int i = 0; i < segs; i++)
        {
            float a0 = i * MathF.Tau / segs;
            float a1 = (i + 1) * MathF.Tau / segs;
            Vector3 p0In = new(MathF.Cos(a0) * innerR, 0f, MathF.Sin(a0) * innerR);
            Vector3 p0Out = new(MathF.Cos(a0) * outerR, 0f, MathF.Sin(a0) * outerR);
            Vector3 p1In = new(MathF.Cos(a1) * innerR, 0f, MathF.Sin(a1) * innerR);
            Vector3 p1Out = new(MathF.Cos(a1) * outerR, 0f, MathF.Sin(a1) * outerR);

            EmitQuad(st, p0In, p0Out, p1In, p1Out, colInner, colOuter);
        }

        var ringMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(0.42f, 0.36f, 0.24f),
            EmissionEnergyMultiplier = 0.55f,
            Roughness = 0.72f,
        };

        saturnPivot.AddChild(new MeshInstance3D
        {
            Name = "SaturnRingsV2",
            Mesh = st.Commit(),
            MaterialOverride = ringMat,
            RotationDegrees = new Vector3(24f, 0f, 14f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static ShaderMaterial CreatePlanetMaterial(Shader shader, string name, int seed)
    {
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("seed_offset", seed * 1.37f);

        switch (name.ToUpperInvariant())
        {
            case "MERCURY":
                mat.SetShaderParameter("primary_color", new Color(0.56f, 0.52f, 0.48f));
                mat.SetShaderParameter("secondary_color", new Color(0.76f, 0.72f, 0.67f));
                mat.SetShaderParameter("atmosphere_color", new Color(0.78f, 0.74f, 0.68f));
                mat.SetShaderParameter("atmosphere_strength", 0.22f);
                mat.SetShaderParameter("band_strength", 0.0f);
                mat.SetShaderParameter("polar_cap", 0.0f);
                break;

            case "VENUS":
                mat.SetShaderParameter("primary_color", new Color(0.88f, 0.68f, 0.38f));
                mat.SetShaderParameter("secondary_color", new Color(0.98f, 0.86f, 0.60f));
                mat.SetShaderParameter("atmosphere_color", new Color(1.0f, 0.84f, 0.52f));
                mat.SetShaderParameter("atmosphere_strength", 0.78f);
                mat.SetShaderParameter("band_strength", 0.55f);
                mat.SetShaderParameter("polar_cap", 0.0f);
                break;

            case "EARTH":
                mat.SetShaderParameter("primary_color", new Color(0.14f, 0.48f, 0.78f));
                mat.SetShaderParameter("secondary_color", new Color(0.32f, 0.70f, 0.36f));
                mat.SetShaderParameter("atmosphere_color", new Color(0.42f, 0.82f, 1.0f));
                mat.SetShaderParameter("atmosphere_strength", 0.88f);
                mat.SetShaderParameter("band_strength", 0.0f);
                mat.SetShaderParameter("polar_cap", 0.24f);
                break;

            case "MARS":
                mat.SetShaderParameter("primary_color", new Color(0.84f, 0.44f, 0.26f));
                mat.SetShaderParameter("secondary_color", new Color(0.46f, 0.26f, 0.20f));
                mat.SetShaderParameter("atmosphere_color", new Color(0.98f, 0.64f, 0.42f));
                mat.SetShaderParameter("atmosphere_strength", 0.48f);
                mat.SetShaderParameter("band_strength", 0.0f);
                mat.SetShaderParameter("polar_cap", 0.20f);
                break;

            case "JUPITER":
                mat.SetShaderParameter("primary_color", new Color(0.86f, 0.64f, 0.44f));
                mat.SetShaderParameter("secondary_color", new Color(0.95f, 0.88f, 0.76f));
                mat.SetShaderParameter("atmosphere_color", new Color(0.96f, 0.78f, 0.58f));
                mat.SetShaderParameter("atmosphere_strength", 0.55f);
                mat.SetShaderParameter("band_strength", 0.85f);
                mat.SetShaderParameter("polar_cap", 0.0f);
                break;

            case "SATURN":
                mat.SetShaderParameter("primary_color", new Color(0.88f, 0.76f, 0.52f));
                mat.SetShaderParameter("secondary_color", new Color(0.96f, 0.88f, 0.68f));
                mat.SetShaderParameter("atmosphere_color", new Color(0.96f, 0.86f, 0.64f));
                mat.SetShaderParameter("atmosphere_strength", 0.52f);
                mat.SetShaderParameter("band_strength", 0.78f);
                mat.SetShaderParameter("polar_cap", 0.0f);
                break;

            case "URANUS":
                mat.SetShaderParameter("primary_color", new Color(0.46f, 0.82f, 0.88f));
                mat.SetShaderParameter("secondary_color", new Color(0.68f, 0.92f, 0.96f));
                mat.SetShaderParameter("atmosphere_color", new Color(0.58f, 0.92f, 1.0f));
                mat.SetShaderParameter("atmosphere_strength", 0.72f);
                mat.SetShaderParameter("band_strength", 0.35f);
                mat.SetShaderParameter("polar_cap", 0.0f);
                break;

            case "NEPTUNE":
                mat.SetShaderParameter("primary_color", new Color(0.20f, 0.42f, 0.88f));
                mat.SetShaderParameter("secondary_color", new Color(0.36f, 0.62f, 0.98f));
                mat.SetShaderParameter("atmosphere_color", new Color(0.38f, 0.68f, 1.0f));
                mat.SetShaderParameter("atmosphere_strength", 0.82f);
                mat.SetShaderParameter("band_strength", 0.45f);
                mat.SetShaderParameter("polar_cap", 0.0f);
                break;

            default:
                // Moon / Lunar
                mat.SetShaderParameter("primary_color", new Color(0.76f, 0.78f, 0.82f));
                mat.SetShaderParameter("secondary_color", new Color(0.46f, 0.49f, 0.54f));
                mat.SetShaderParameter("atmosphere_color", new Color(0.78f, 0.84f, 0.92f));
                mat.SetShaderParameter("atmosphere_strength", 0.16f);
                mat.SetShaderParameter("band_strength", 0.0f);
                mat.SetShaderParameter("polar_cap", 0.0f);
                break;
        }

        return mat;
    }

    private static void BuildOrbitRibbons(Node3D root, List<float> radii)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        const int segs = 80;
        const float halfW = 0.065f;
        var col = new Color(0.52f, 0.74f, 0.96f, 0.32f);

        foreach (float r in radii)
        {
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * MathF.Tau / segs;
                float a1 = (i + 1) * MathF.Tau / segs;
                Vector3 p0In = new(MathF.Cos(a0) * (r - halfW), 0f, MathF.Sin(a0) * (r - halfW));
                Vector3 p0Out = new(MathF.Cos(a0) * (r + halfW), 0f, MathF.Sin(a0) * (r + halfW));
                Vector3 p1In = new(MathF.Cos(a1) * (r - halfW), 0f, MathF.Sin(a1) * (r - halfW));
                Vector3 p1Out = new(MathF.Cos(a1) * (r + halfW), 0f, MathF.Sin(a1) * (r + halfW));
                EmitQuad(st, p0In, p0Out, p1In, p1Out, col, col);
            }
        }

        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };

        root.AddChild(new MeshInstance3D
        {
            Name = "SolOrbitLinesV2",
            Mesh = st.Commit(),
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static Node3D BuildAsteroidBelt(Node3D root, float innerRadius, float outerRadius, int count, ref DeterministicRngV2 rng)
    {
        var beltRoot = new Node3D { Name = "SolAsteroidBeltV2" };
        root.AddChild(beltRoot);

        var rockMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.68f, 0.62f, 0.56f),
            Roughness = 0.88f,
            Metallic = 0.08f,
        };

        Mesh rockMesh = GlbAssetLoaderV2.LoadMegaKitMesh(
            "res://assets/megakit/Rock_Medium_1.gltf",
            new MegaKitLoadOptionsV2(TargetHeight: 0.55f, GenerateLods: false, OverrideMaterial: rockMat))
            ?? (Mesh)new SphereMesh { Radius = 0.25f, Height = 0.5f, RadialSegments = 8, Rings = 6, Material = rockMat };

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = rockMesh,
            InstanceCount = count,
        };

        for (int i = 0; i < count; i++)
        {
            float a = rng.Range(0f, MathF.Tau);
            float r = rng.Range(innerRadius, outerRadius);
            float y = rng.Range(-0.65f, 0.65f);
            float s = rng.Range(0.45f, 1.35f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(0f, MathF.Tau), rng.Range(0f, MathF.Tau), rng.Range(0f, MathF.Tau)))
                .Scaled(new Vector3(s * rng.Range(0.8f, 1.3f), s * rng.Range(0.6f, 1.1f), s));
            mm.SetInstanceTransform(i, new Transform3D(b, new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r)));
        }

        beltRoot.AddChild(new MultiMeshInstance3D
        {
            Name = "AsteroidBeltInstancesV2",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        return beltRoot;
    }

    internal static void BuildStarfieldBackdrop(Node3D root, ref DeterministicRngV2 rng, int count, float minRadius, float maxRadius)
    {
        var starMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = Colors.White,
            EmissionEnergyMultiplier = 1.2f,
        };

        var starMesh = new SphereMesh
        {
            Radius = 0.24f,
            Height = 0.48f,
            RadialSegments = 6,
            Rings = 4,
            Material = starMat,
        };

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = starMesh,
            InstanceCount = count,
        };

        Color[] palette =
        [
            new(0.88f, 0.94f, 1.0f),
            new(1.0f, 0.95f, 0.84f),
            new(0.76f, 0.88f, 1.0f),
            new(1.0f, 0.84f, 0.68f),
        ];

        for (int i = 0; i < count; i++)
        {
            float theta = rng.Range(0f, MathF.Tau);
            float phi = MathF.Acos(rng.Range(-0.92f, 0.92f));
            float r = rng.Range(minRadius, maxRadius);
            Vector3 pos = new(
                r * MathF.Sin(phi) * MathF.Cos(theta),
                r * MathF.Cos(phi),
                r * MathF.Sin(phi) * MathF.Sin(theta));
            float s = rng.Range(0.45f, 1.55f);
            mm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(new Vector3(s, s, s)), pos));
            mm.SetInstanceColor(i, palette[rng.NextUInt() % (uint)palette.Length]);
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "StarfieldBackdropV2",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    internal static Label3D CreateSpaceLabel(string text, Vector3 localPos, Color tint, int fontSize) => new()
    {
        Text = text,
        Position = localPos,
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        NoDepthTest = true,
        Modulate = tint,
        OutlineModulate = new Color(0.04f, 0.06f, 0.12f, 0.92f),
        OutlineSize = 8,
        FontSize = fontSize,
        PixelSize = 0.032f,
    };

    private static (float OrbitR, float Radius, float BaseAngleDeg, float Speed, WorldThemeV2 Theme, string NameDe) ResolveSolPlanetLayout(string coreName) =>
        coreName.ToUpperInvariant() switch
        {
            "MERCURY" => (7.8f,  0.72f,  35f, 0.16f, WorldThemeV2.Moon, "Merkur"),
            "VENUS"   => (11.6f, 1.08f, 145f, 0.12f, WorldThemeV2.Mars, "Venus"),
            "EARTH"   => (16.2f, 1.38f,  22f, 0.085f, WorldThemeV2.Earth, "Erde"),
            "MARS"    => (21.2f, 1.05f, -38f, 0.068f, WorldThemeV2.Mars, "Mars"),
            "JUPITER" => (32.2f, 2.70f, 206f, 0.042f, WorldThemeV2.Exoplanet, "Jupiter"),
            "SATURN"  => (39.5f, 2.25f, -92f, 0.032f, WorldThemeV2.Exoplanet, "Saturn"),
            "URANUS"  => (45.4f, 1.55f,  28f, 0.024f, WorldThemeV2.Exoplanet, "Uranus"),
            "NEPTUNE" => (50.8f, 1.50f, 148f, 0.018f, WorldThemeV2.Exoplanet, "Neptun"),
            _         => (28.0f, 1.20f,  60f, 0.050f, WorldThemeV2.Exoplanet, coreName),
        };

    private static void EmitQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colA, Color colB)
    {
        st.SetNormal(Vector3.Up);
        st.SetColor(colA); st.AddVertex(a);
        st.SetColor(colB); st.AddVertex(b);
        st.SetColor(colA); st.AddVertex(c);

        st.SetColor(colB); st.AddVertex(b);
        st.SetColor(colB); st.AddVertex(d);
        st.SetColor(colA); st.AddVertex(c);
    }
}
