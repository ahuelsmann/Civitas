using Civitas.Application.Presentation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Manages per-planet ambient <see cref="GpuParticles3D"/> emitters (bioluminescent spores,
/// prismatic crystal motes, volcanic embers/ash, aurora frost crystals, desert dust haze,
/// turquoise sea mist, and gas-giant storm sparks) plus undulating polar Aurora curtains.
/// Scoped strictly to <see cref="MapScale.Planet"/> in 3D mode and disposed cleanly on teardown.
/// </summary>
internal sealed class AlienPlanetAtmosphereController : IDisposable
{
    private const string AuroraShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_add, depth_draw_never;

        uniform float wrap_period_x = 277.128129;
        uniform vec3 color_primary : source_color = vec3(0.27, 1.0, 0.88);
        uniform vec3 color_secondary : source_color = vec3(0.82, 0.41, 1.0);
        uniform float intensity = 0.65;

        varying vec3 v_world_pos;
        varying vec2 v_uv;

        float hash21(vec2 p)
        {
            p = fract(p * vec2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return fract(p.x * p.y);
        }

        float noise2d(vec2 p)
        {
            vec2 i = floor(p);
            vec2 f = fract(p);
            vec2 u = f * f * (3.0 - 2.0 * f);
            return mix(
                mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x),
                mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x),
                u.y);
        }

        void vertex()
        {
            float t = mod(TIME, 3600.0);
            float period = max(wrap_period_x, 1.0);
            float world_x = (MODEL_MATRIX * vec4(VERTEX, 1.0)).x;
            float angle = world_x * (6.2831853 / period);
            float wave = sin(angle * 6.0 + t * 0.42) * 1.15 + cos(angle * 11.0 - t * 0.28) * 0.55;
            VERTEX.z += wave;
            v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            v_uv = UV;
        }

        void fragment()
        {
            float t = mod(TIME, 3600.0);
            float period = max(wrap_period_x, 1.0);
            float phase_x = v_world_pos.x * (6.2831853 / period);
            float curtain_a = noise2d(vec2(sin(phase_x) * 4.5 + cos(phase_x) * 4.5 + t * 0.08, v_uv.y * 1.6));
            float curtain_b = noise2d(vec2(cos(phase_x * 2.0) * 6.0 - t * 0.11, v_uv.y * 2.4 + 3.7));
            float streak = pow(clamp(curtain_a * 0.60 + curtain_b * 0.55, 0.0, 1.0), 1.65);

            float vert_fade = smoothstep(0.0, 0.24, v_uv.y) * (1.0 - smoothstep(0.55, 1.0, v_uv.y));
            float end_fade = smoothstep(0.0, 0.08, v_uv.x) * (1.0 - smoothstep(0.92, 1.0, v_uv.x));
            vec3 col = mix(color_primary, color_secondary, smoothstep(0.22, 0.78, v_uv.y + (curtain_b - 0.5) * 0.35));

            ALBEDO = col * intensity;
            EMISSION = col * intensity * 1.45;
            ALPHA = clamp(streak * vert_fade * end_fade * 0.58, 0.0, 0.65);
        }
        """;

    private readonly GradientTexture2D _softGlowTexture;
    private readonly QuadMesh _particleQuadMesh;
    private readonly Dictionary<AlienParticleKind, StandardMaterial3D> _particleMaterials = [];
    private Shader? _auroraShader;

    private Node3D? _activeAtmosphereRoot;
    private GpuParticles3D? _activeParticles;
    private AlienParticleSystemProfile? _activeParticleProfile;
    private float? _lastEmitterX;
    private bool _disposed;

    public AlienPlanetAtmosphereController()
    {
        var grad = new Gradient();
        grad.SetColor(0, new Color(1.0f, 1.0f, 1.0f, 1.0f));
        grad.SetColor(1, new Color(1.0f, 1.0f, 1.0f, 0.0f));
        grad.AddPoint(0.32f, new Color(1.0f, 1.0f, 1.0f, 0.88f));
        grad.AddPoint(0.70f, new Color(1.0f, 1.0f, 1.0f, 0.28f));

        _softGlowTexture = new GradientTexture2D
        {
            Gradient = grad,
            Width = 64,
            Height = 64,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0.0f),
        };

        _particleQuadMesh = new QuadMesh
        {
            Size = new Vector2(0.42f, 0.42f),
        };
    }

    public Node3D BuildPlanetAtmosphereRoot(
        PlanetVisualTheme theme,
        HexMapDimensions dimensions,
        float hexRadius,
        float wrapPeriodX)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(dimensions);

        var root = new Node3D { Name = "PlanetAlienAtmosphere" };
        AlienPlanetVisualProfile? profile = theme.ApplicationProfile;
        if (profile is null)
        {
            _activeAtmosphereRoot = root;
            _activeParticles = null;
            _activeParticleProfile = null;
            return root;
        }

        GpuParticles3D? particles = null;
        if (profile.Particles.Kind != AlienParticleKind.None && profile.Particles.ParticleCount > 0)
        {
            particles = CreateAmbientParticlesNode(profile.Particles);
            root.AddChild(particles);
        }

        if (profile.Atmosphere.HasAuroraSkyMood)
        {
            AttachAuroraCurtains(root, profile.Atmosphere, dimensions, hexRadius, wrapPeriodX);
        }

        _activeAtmosphereRoot = root;
        _activeParticles = particles;
        _activeParticleProfile = profile.Particles;
        _lastEmitterX = null;
        return root;
    }

    public void RestoreAtmosphereRoot(Node3D? root, PlanetVisualTheme? theme)
    {
        if (_disposed)
        {
            return;
        }

        _activeAtmosphereRoot = root;
        _activeParticleProfile = theme?.ApplicationProfile?.Particles;
        _activeParticles = root is not null && GodotObject.IsInstanceValid(root)
            ? root.GetNodeOrNull<GpuParticles3D>("AlienAmbientParticles")
            : null;
        _lastEmitterX = null;
    }

    public void Update(
        MapScale activeScale,
        bool isSymbolic2DMode,
        Vector3? cameraTargetPos,
        float orthoSize,
        float worldCenterX = 0.0f,
        float wrapPeriodX = 0.0f)
    {
        if (_disposed || _activeAtmosphereRoot is null || !GodotObject.IsInstanceValid(_activeAtmosphereRoot))
        {
            return;
        }

        bool show = activeScale == MapScale.Planet && !isSymbolic2DMode;
        _activeAtmosphereRoot.Visible = show;

        if (_activeParticles is not null && GodotObject.IsInstanceValid(_activeParticles))
        {
            bool wasEmitting = _activeParticles.Emitting;
            bool shouldEmit = show && _activeParticleProfile is { Kind: not AlienParticleKind.None };

            if (shouldEmit && cameraTargetPos is { } target)
            {
                AtmosphereEmitterPlacement placement = AlienPlanetAtmosphereWrapCalculator.ComputeEmitterPlacement(
                    target.X,
                    target.Z,
                    worldCenterX,
                    wrapPeriodX,
                    orthoSize,
                    wasEmitting ? _lastEmitterX : null);
                _activeParticles.Position = new Vector3(placement.X, placement.Y, placement.Z);
                if (!wasEmitting)
                {
                    _activeParticles.Emitting = true;
                    _activeParticles.Restart();
                }
                else if (placement.ShouldRestartEmitter)
                {
                    _activeParticles.Restart();
                }

                _lastEmitterX = placement.X;
            }
            else
            {
                if (wasEmitting != shouldEmit)
                {
                    _activeParticles.Emitting = shouldEmit;
                }

                if (!shouldEmit)
                {
                    _lastEmitterX = null;
                }
            }
        }
    }

    private GpuParticles3D CreateAmbientParticlesNode(AlienParticleSystemProfile spec)
    {
        StandardMaterial3D drawMat = GetOrCreateParticleMaterial(spec);

        var colorGrad = new Gradient();
        colorGrad.SetColor(0, spec.PrimaryColor.ToGodotColor(0.0f));
        colorGrad.SetColor(1, spec.SecondaryColor.ToGodotColor(0.0f));
        colorGrad.AddPoint(0.18f, spec.PrimaryColor.ToGodotColor(0.92f));
        colorGrad.AddPoint(0.55f, spec.PrimaryColor.Lerp(spec.SecondaryColor, 0.5f).ToGodotColor(0.88f));
        colorGrad.AddPoint(0.84f, spec.SecondaryColor.ToGodotColor(0.58f));

        var colorRamp = new GradientTexture1D
        {
            Gradient = colorGrad,
            Width = 64,
        };

        var processMat = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(spec.EmissionBoxHalfX, spec.EmissionBoxHalfY, spec.EmissionBoxHalfZ),
            Direction = new Vector3(spec.GravityX, spec.GravityY, spec.GravityZ).Normalized(),
            Spread = 110.0f,
            InitialVelocityMin = spec.MinSpeed,
            InitialVelocityMax = spec.MaxSpeed,
            Gravity = new Vector3(spec.GravityX, spec.GravityY, spec.GravityZ),
            ScaleMin = spec.MinScale,
            ScaleMax = spec.MaxScale,
            ColorRamp = colorRamp,
            TurbulenceEnabled = spec.TurbulenceStrength > 0.01f,
            TurbulenceNoiseStrength = spec.TurbulenceStrength,
            TurbulenceNoiseScale = 1.6f,
        };

        float boundExtent = MathF.Max(spec.EmissionBoxHalfX, spec.EmissionBoxHalfZ) + 12.0f;
        return new GpuParticles3D
        {
            Name = "AlienAmbientParticles",
            Amount = spec.ParticleCount,
            Lifetime = spec.LifetimeSeconds,
            Preprocess = 2.0f,
            Emitting = true,
            ProcessMaterial = processMat,
            DrawPass1 = _particleQuadMesh,
            MaterialOverride = drawMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Aabb(
                new Vector3(-boundExtent, -14.0f, -boundExtent),
                new Vector3(boundExtent * 2.0f, 28.0f, boundExtent * 2.0f)),
        };
    }

    private StandardMaterial3D GetOrCreateParticleMaterial(AlienParticleSystemProfile spec)
    {
        if (_particleMaterials.TryGetValue(spec.Kind, out StandardMaterial3D? existing))
        {
            return existing;
        }

        bool additive = spec.Kind is AlienParticleKind.BioluminescentSpores
            or AlienParticleKind.CrystalPrismMotes
            or AlienParticleKind.VolcanicAshAndEmbers
            or AlienParticleKind.GasStormSparks
            or AlienParticleKind.OceanSeaMist;

        var mat = new StandardMaterial3D
        {
            AlbedoTexture = _softGlowTexture,
            AlbedoColor = Colors.White,
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = additive ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            BillboardKeepScale = true,
            NoDepthTest = false,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            EmissionEnabled = spec.EmissionEnergy > 0.01f,
            Emission = spec.PrimaryColor.ToGodotColor(),
            EmissionEnergyMultiplier = spec.EmissionEnergy,
        };

        _particleMaterials[spec.Kind] = mat;
        return mat;
    }

    private void AttachAuroraCurtains(
        Node3D root,
        AlienAtmosphereMoodProfile mood,
        HexMapDimensions dimensions,
        float hexRadius,
        float wrapPeriodX)
    {
        _auroraShader ??= new Shader { Code = AuroraShaderSource };
        var mat = new ShaderMaterial { Shader = _auroraShader };
        mat.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX);
        mat.SetShaderParameter("color_primary", mood.AuroraPrimaryColor.ToGodotColor());
        mat.SetShaderParameter("color_secondary", mood.AuroraSecondaryColor.ToGodotColor());
        mat.SetShaderParameter("intensity", 0.72f);

        float colSpacing = MathF.Sqrt(3.0f) * hexRadius;
        float rowSpacing = 1.5f * hexRadius;
        float width = wrapPeriodX > 0.5f ? wrapPeriodX : dimensions.Width * colSpacing;
        float maxZ = (dimensions.Height - 1) * rowSpacing;

        ReadOnlySpan<(string Name, float ZFrac, float BaseY, float Height)> bands =
        [
            ("AuroraCurtainNorth", 0.14f, 6.2f, 5.4f),
            ("AuroraCurtainNorthMid", 0.24f, 7.1f, 4.6f),
            ("AuroraCurtainSouth", 0.86f, 6.2f, 5.4f),
        ];

        foreach ((string name, float zFrac, float baseY, float height) in bands)
        {
            using var surf = new SurfaceTool();
            surf.Begin(Mesh.PrimitiveType.Triangles);

            const int segs = 48;
            float zPos = maxZ * zFrac;
            for (int i = 0; i < segs; i++)
            {
                float u0 = i / (float)segs;
                float u1 = (i + 1) / (float)segs;
                float x0 = u0 * width;
                float x1 = u1 * width;

                var b0 = new Vector3(x0, baseY, zPos);
                var b1 = new Vector3(x1, baseY, zPos);
                var t1 = new Vector3(x1, baseY + height, zPos);
                var t0 = new Vector3(x0, baseY + height, zPos);

                EmitUvQuad(surf, b0, b1, t1, t0, u0, u1);
            }

            var meshNode = new MeshInstance3D
            {
                Name = name,
                Mesh = surf.Commit(),
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            root.AddChild(meshNode);
        }
    }

    private static void EmitUvQuad(SurfaceTool surf, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u0, float u1)
    {
        surf.SetNormal(Vector3.Back);
        surf.SetColor(Colors.White);
        surf.SetUV(new Vector2(u0, 0.0f));
        surf.AddVertex(p0);

        surf.SetNormal(Vector3.Back);
        surf.SetColor(Colors.White);
        surf.SetUV(new Vector2(u1, 0.0f));
        surf.AddVertex(p1);

        surf.SetNormal(Vector3.Back);
        surf.SetColor(Colors.White);
        surf.SetUV(new Vector2(u1, 1.0f));
        surf.AddVertex(p2);

        surf.SetNormal(Vector3.Back);
        surf.SetColor(Colors.White);
        surf.SetUV(new Vector2(u0, 0.0f));
        surf.AddVertex(p0);

        surf.SetNormal(Vector3.Back);
        surf.SetColor(Colors.White);
        surf.SetUV(new Vector2(u1, 1.0f));
        surf.AddVertex(p2);

        surf.SetNormal(Vector3.Back);
        surf.SetColor(Colors.White);
        surf.SetUV(new Vector2(u0, 1.0f));
        surf.AddVertex(p3);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _activeAtmosphereRoot = null;
        _activeParticles = null;
        _activeParticleProfile = null;

        foreach (StandardMaterial3D mat in _particleMaterials.Values)
        {
            mat.Dispose();
        }

        _particleMaterials.Clear();
        _particleQuadMesh.Dispose();
        _softGlowTexture.Dispose();
        _auroraShader?.Dispose();
        _auroraShader = null;
    }
}
