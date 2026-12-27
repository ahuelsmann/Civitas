using Civitas.Client.V2.World;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal sealed class GalaxyV2Builder
{
    private readonly record struct StarNodeInfo(string Name, Vector3 Position, Color StarColor, float Scale, bool IsHome);

    private readonly List<StarNodeInfo> _stars = [];
    private MeshInstance3D? _accretionDisc;
    private MeshInstance3D? _solRingOuter;

    public Node3D BuildGalaxy(MultiScaleCampaignSession campaign)
    {
        _stars.Clear();
        var root = new Node3D { Name = "GalaxyV2" };
        var rng = new DeterministicRngV2((uint)(campaign.WorldSeed.Value ^ 0x4741_4C03UL));

        SolarSystemV2Builder.BuildStarfieldBackdrop(root, ref rng, count: 520, minRadius: 120f, maxRadius: 210f);
        BuildSpiralNebulaDisc(root);
        BuildSupermassiveBlackHole(root);
        BuildStarSystemsAndHyperlanes(root, campaign, ref rng);

        return root;
    }

    public void UpdateAnimation(double delta)
    {
        float dt = (float)delta;
        if (_accretionDisc is not null && GodotObject.IsInstanceValid(_accretionDisc))
        {
            _accretionDisc.RotateY(dt * 0.42f);
        }

        if (_solRingOuter is not null && GodotObject.IsInstanceValid(_solRingOuter))
        {
            _solRingOuter.RotateY(-dt * 0.65f);
        }
    }

    public bool TryPickStarSystem(Vector3 rayOrigin, Vector3 rayDir, out string systemName) =>
        TryPickStarSystemWithPosition(rayOrigin, rayDir, out systemName, out _);

    public bool TryPickStarSystemWithPosition(Vector3 rayOrigin, Vector3 rayDir, out string systemName, out Vector3 worldPos)
    {
        systemName = string.Empty;
        worldPos = Vector3.Zero;
        float bestT = float.MaxValue;
        bool found = false;

        foreach (StarNodeInfo star in _stars)
        {
            Vector3 oc = star.Position - rayOrigin;
            float t = oc.Dot(rayDir);
            if (t < 0f) continue;

            Vector3 closest = rayOrigin + (rayDir * t);
            float dist = (closest - star.Position).Length();
            float pickR = star.IsHome ? 3.2f : 2.4f;
            if (dist <= pickR && t < bestT)
            {
                bestT = t;
                systemName = star.Name;
                worldPos = star.Position;
                found = true;
            }
        }

        return found;
    }

    private static void BuildSpiralNebulaDisc(Node3D root)
    {
        var shader = GD.Load<Shader>("res://Shaders/galaxy_nebula_v2.gdshader");
        var mat = new ShaderMaterial { Shader = shader };

        root.AddChild(new MeshInstance3D
        {
            Name = "SpiralNebulaDiscV2",
            Mesh = new PlaneMesh { Size = new Vector2(118f, 118f) },
            MaterialOverride = mat,
            Position = new Vector3(0f, -0.35f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private void BuildSupermassiveBlackHole(Node3D root)
    {
        var coreRoot = new Node3D { Name = "GalacticCoreBlackHoleV2" };
        root.AddChild(coreRoot);

        // Pitch-black event horizon
        var horizonMat = new StandardMaterial3D
        {
            AlbedoColor = Colors.Black,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        coreRoot.AddChild(new MeshInstance3D
        {
            Name = "EventHorizonV2",
            Mesh = new SphereMesh { Radius = 2.45f, Height = 4.90f, RadialSegments = 28, Rings = 18 },
            MaterialOverride = horizonMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        // Glowing golden-orange relativistic accretion disc
        var discMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.78f, 0.36f, 0.88f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.68f, 0.24f),
            EmissionEnergyMultiplier = 2.6f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        _accretionDisc = new MeshInstance3D
        {
            Name = "AccretionDiscV2",
            Mesh = new TorusMesh { InnerRadius = 3.1f, OuterRadius = 5.4f, Rings = 40, RingSegments = 10 },
            MaterialOverride = discMat,
            Scale = new Vector3(1.0f, 0.18f, 1.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        coreRoot.AddChild(_accretionDisc);

        // Tilted Einstein photon ring
        var photonMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.92f, 0.68f, 0.72f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.86f, 0.52f),
            EmissionEnergyMultiplier = 2.2f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        coreRoot.AddChild(new MeshInstance3D
        {
            Name = "PhotonRingV2",
            Mesh = new TorusMesh { InnerRadius = 2.75f, OuterRadius = 3.05f, Rings = 32, RingSegments = 8 },
            MaterialOverride = photonMat,
            RotationDegrees = new Vector3(72f, 18f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        coreRoot.AddChild(SolarSystemV2Builder.CreateSpaceLabel(
            "Sagittarius A*",
            new Vector3(0f, 4.4f, 0f),
            new Color(1.0f, 0.86f, 0.56f),
            34));
    }

    private void BuildStarSystemsAndHyperlanes(Node3D root, MultiScaleCampaignSession campaign, ref DeterministicRngV2 rng)
    {
        IReadOnlyList<StarSystem> systems = campaign.Universe.StarSystems;
        var dims = campaign.Universe.GalaxyMap.Dimensions;
        (int homeCol, int homeRow) = campaign.Universe.GalaxyMap.HomeSystemCoord.ToOffset();

        // Map real Civitas.Core StarSystems onto the spiral disc (offsetting Sol onto a scenic golden spiral arm!)
        foreach (StarSystem sys in systems)
        {
            (int col, int row) = sys.Coord.ToOffset();
            float nx = (col - ((dims.Width - 1) * 0.5f)) / MathF.Max(dims.Width * 0.5f, 1f);
            float nz = (row - ((dims.Height - 1) * 0.5f)) / MathF.Max(dims.Height * 0.5f, 1f);

            Vector3 pos;
            if (sys.IsHomeSystem)
            {
                // Place Sol prominently on a bright inner-mid spiral arm
                pos = new Vector3(13.5f, 0.4f, 10.5f);
            }
            else
            {
                float x = nx * 42.0f + rng.Range(-2.4f, 2.4f);
                float z = nz * 34.0f + rng.Range(-2.4f, 2.4f);
                float r = MathF.Sqrt((x * x) + (z * z));
                // Keep clear of the central Black Hole (radius < 9.5m) and Sol
                if (r < 10.5f)
                {
                    float angle = MathF.Atan2(z, x) + ((col - homeCol) * 0.45f) + ((row - homeRow) * 0.7f);
                    x = MathF.Cos(angle) * 14.5f;
                    z = MathF.Sin(angle) * 14.5f;
                }

                pos = new Vector3(x, rng.Range(-1.4f, 1.4f), z);
            }

            Color colRgb = ResolveSpectralColor(sys.PrimarySun.SpectralClass);
            float scale = sys.IsHomeSystem
                ? 1.45f
                : sys.PrimarySun.Size switch
                {
                    StarSize.Supergiant => 1.55f,
                    StarSize.Large => 1.15f,
                    _ => 0.85f,
                };

            _stars.Add(new StarNodeInfo(sys.Name, pos, colRgb, scale, sys.IsHomeSystem));
        }

        // Batched star core spheres (1 draw call)
        var coreMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = Colors.White,
            EmissionEnergyMultiplier = 1.65f,
        };
        var coreMesh = new SphereMesh { Radius = 0.72f, Height = 1.44f, RadialSegments = 16, Rings = 12, Material = coreMat };
        var coreMm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = coreMesh,
            InstanceCount = _stars.Count,
        };

        // Batched soft radial additive glow billboards around each star (1 draw call)
        var glowShader = GD.Load<Shader>("res://Shaders/star_glow_v2.gdshader");
        var haloMat = new ShaderMaterial { Shader = glowShader };
        haloMat.SetShaderParameter("intensity", 1.45f);
        haloMat.SetShaderParameter("use_instance_color", true);
        var haloMesh = new QuadMesh { Size = new Vector2(5.8f, 5.8f), Material = haloMat };
        var haloMm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = haloMesh,
            InstanceCount = _stars.Count,
        };

        for (int i = 0; i < _stars.Count; i++)
        {
            StarNodeInfo s = _stars[i];
            coreMm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(new Vector3(s.Scale, s.Scale, s.Scale)), s.Position));
            coreMm.SetInstanceColor(i, s.StarColor);

            float hs = s.Scale * 1.15f;
            haloMm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(new Vector3(hs, hs, hs)), s.Position));
            haloMm.SetInstanceColor(i, s.StarColor);

            if (s.IsHome)
            {
                BuildSolHighlightBadge(root, s.Position);
            }
            else if (i < 12)
            {
                root.AddChild(SolarSystemV2Builder.CreateSpaceLabel(
                    s.Name,
                    s.Position + new Vector3(0f, (s.Scale * 1.1f) + 1.0f, 0f),
                    new Color(0.84f, 0.90f, 0.98f, 0.88f),
                    28));
            }
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "GalaxyStarCoresV2",
            Multimesh = coreMm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        root.AddChild(new MultiMeshInstance3D
        {
            Name = "GalaxyStarHalosV2",
            Multimesh = haloMm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        BuildHyperlaneNetwork(root);
    }

    private void BuildSolHighlightBadge(Node3D root, Vector3 solPos)
    {
        var goldMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.86f, 0.36f, 0.92f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.82f, 0.28f),
            EmissionEnergyMultiplier = 2.2f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };

        root.AddChild(new MeshInstance3D
        {
            Name = "SolHomeInnerRingV2",
            Mesh = new TorusMesh { InnerRadius = 1.95f, OuterRadius = 2.18f, Rings = 32, RingSegments = 8 },
            MaterialOverride = goldMat,
            Position = solPos,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        _solRingOuter = new MeshInstance3D
        {
            Name = "SolHomeOuterRingV2",
            Mesh = new TorusMesh { InnerRadius = 2.65f, OuterRadius = 2.82f, Rings = 32, RingSegments = 8 },
            MaterialOverride = goldMat,
            Position = solPos,
            RotationDegrees = new Vector3(22f, 0f, -15f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        root.AddChild(_solRingOuter);

        root.AddChild(SolarSystemV2Builder.CreateSpaceLabel(
            "★ SOL (Heimat)",
            solPos + new Vector3(0f, 3.2f, 0f),
            new Color(1.0f, 0.92f, 0.50f),
            44));
    }

    private void BuildHyperlaneNetwork(Node3D root)
    {
        if (_stars.Count < 2) return;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var edges = new HashSet<(int, int)>();
        for (int i = 0; i < _stars.Count; i++)
        {
            // Connect each star to its 2 nearest neighbors within reasonable sector range
            int best1 = -1, best2 = -1;
            float d1 = float.MaxValue, d2 = float.MaxValue;
            for (int j = 0; j < _stars.Count; j++)
            {
                if (i == j) continue;
                float d = (_stars[i].Position - _stars[j].Position).LengthSquared();
                if (d < d1)
                {
                    d2 = d1; best2 = best1;
                    d1 = d; best1 = j;
                }
                else if (d < d2)
                {
                    d2 = d; best2 = j;
                }
            }

            if (best1 >= 0 && d1 < 780f) edges.Add((Math.Min(i, best1), Math.Max(i, best1)));
            if (best2 >= 0 && d2 < 520f) edges.Add((Math.Min(i, best2), Math.Max(i, best2)));
        }

        const float halfW = 0.14f;
        foreach ((int aIdx, int bIdx) in edges)
        {
            Vector3 a = _stars[aIdx].Position;
            Vector3 b = _stars[bIdx].Position;
            bool touchesSol = _stars[aIdx].IsHome || _stars[bIdx].IsHome;
            Color col = touchesSol
                ? new Color(1.0f, 0.86f, 0.44f, 0.56f)
                : new Color(0.36f, 0.80f, 0.96f, 0.34f);

            Vector3 dir = (b - a).Normalized();
            Vector3 perp = dir.Cross(Vector3.Up);
            if (perp.LengthSquared() < 0.001f) perp = Vector3.Right;
            perp = perp.Normalized() * halfW;

            st.SetNormal(Vector3.Up);
            st.SetColor(col); st.AddVertex(a - perp);
            st.SetColor(col); st.AddVertex(a + perp);
            st.SetColor(col); st.AddVertex(b - perp);

            st.SetColor(col); st.AddVertex(a + perp);
            st.SetColor(col); st.AddVertex(b + perp);
            st.SetColor(col); st.AddVertex(b - perp);
        }

        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };

        root.AddChild(new MeshInstance3D
        {
            Name = "GalaxyHyperlanesV2",
            Mesh = st.Commit(),
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static Color ResolveSpectralColor(SunSpectralClass spectral) => spectral.GetStarColor() switch
    {
        StarColor.Blue => new Color(0.46f, 0.76f, 1.0f),
        StarColor.White => new Color(0.95f, 0.97f, 1.0f),
        StarColor.Yellow => new Color(1.0f, 0.92f, 0.52f),
        StarColor.Orange => new Color(1.0f, 0.66f, 0.30f),
        StarColor.Red => new Color(1.0f, 0.38f, 0.28f),
        StarColor.Cyan => new Color(0.36f, 0.96f, 1.0f),
        _ => new Color(1.0f, 0.92f, 0.68f),
    };
}
