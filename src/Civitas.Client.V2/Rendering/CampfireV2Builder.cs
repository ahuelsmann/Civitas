using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal sealed class CampfireV2Builder
{
    private OmniLight3D? _campfireLight;
    private float _campfireTime;

    public Node3D BuildCampfire(WorldRenderSnapshotV2 snapshot)
    {
        Vector2 xz = snapshot.CampfireXZ;
        float y = snapshot.SampleHeight(xz.X, xz.Y);

        var fireRoot = new Node3D
        {
            Name = "NordicCampfireV2",
            Position = new Vector3(xz.X, y, xz.Y),
        };

        BuildStoneRingAndLogs(fireRoot);
        BuildEmberCoalBed(fireRoot);
        BuildAnimatedFlameRibbons(fireRoot);
        BuildEmberSparksAndSmoke(fireRoot);

        // Shadowless warm amber OmniLight3D (#ff8b2c) — emotional focal point against cool Nordic mist
        _campfireLight = new OmniLight3D
        {
            Name = "CampfireWarmLightV2",
            Position = new Vector3(0f, 0.92f, 0f),
            LightColor = new Color(1.0f, 0.545f, 0.173f),
            LightEnergy = 5.4f,
            OmniRange = 11.5f,
            OmniAttenuation = 1.45f,
            ShadowEnabled = false,
        };
        fireRoot.AddChild(_campfireLight);

        return fireRoot;
    }

    public void UpdateAnimation(double delta)
    {
        if (_campfireLight is null)
        {
            return;
        }

        _campfireTime += (float)delta;
        float flicker = (MathF.Sin(_campfireTime * 11.3f) * 0.22f)
            + (MathF.Sin(_campfireTime * 23.7f) * 0.12f);
        _campfireLight.LightEnergy = 5.4f + flicker;
    }

    private static void BuildStoneRingAndLogs(Node3D fireRoot)
    {
        var stoneMat = new StandardMaterial3D { AlbedoColor = new Color(0.24f, 0.26f, 0.27f), Roughness = 0.92f };
        var stoneMesh = new SphereMesh { Radius = 0.13f, Height = 0.15f, RadialSegments = 8, Rings = 5, Material = stoneMat };
        for (int i = 0; i < 11; i++)
        {
            float a = i * MathF.Tau / 11f;
            float r = 0.52f + ((i % 2) * 0.04f);
            fireRoot.AddChild(new MeshInstance3D
            {
                Mesh = stoneMesh,
                Position = new Vector3(MathF.Cos(a) * r, 0.04f, MathF.Sin(a) * r),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        var logMat = new StandardMaterial3D { AlbedoColor = new Color(0.14f, 0.09f, 0.06f), Roughness = 0.94f };
        var logMesh = new CylinderMesh { TopRadius = 0.052f, BottomRadius = 0.064f, Height = 0.74f, RadialSegments = 7, Material = logMat };
        for (int i = 0; i < 5; i++)
        {
            float yaw = i * (MathF.Tau / 5f);
            fireRoot.AddChild(new MeshInstance3D
            {
                Mesh = logMesh,
                Position = new Vector3(MathF.Cos(yaw) * 0.06f, 0.15f, MathF.Sin(yaw) * 0.06f),
                Rotation = new Vector3(0.98f, yaw, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    private static void BuildEmberCoalBed(Node3D fireRoot)
    {
        var grad = new Gradient();
        grad.SetColor(0, new Color(1.0f, 0.52f, 0.10f, 1.0f));
        grad.AddPoint(0.45f, new Color(0.85f, 0.22f, 0.04f, 1.0f));
        grad.SetColor(1, new Color(0.08f, 0.05f, 0.04f, 0.0f));
        var emberTex = new GradientTexture2D
        {
            Gradient = grad,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0.0f),
            Width = 64,
            Height = 64,
        };

        var emberMat = new StandardMaterial3D
        {
            AlbedoTexture = emberTex,
            EmissionEnabled = true,
            EmissionTexture = emberTex,
            Emission = new Color(1.0f, 0.45f, 0.08f),
            EmissionEnergyMultiplier = 2.6f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };

        fireRoot.AddChild(new MeshInstance3D
        {
            Name = "CampfireEmberBedV2",
            Mesh = new PlaneMesh { Size = new Vector2(0.92f, 0.92f), Material = emberMat },
            Position = new Vector3(0f, 0.05f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static void BuildAnimatedFlameRibbons(Node3D fireRoot)
    {
        var flameShader = GD.Load<Shader>("res://Shaders/campfire_flame_v2.gdshader");
        var flameQuad = new QuadMesh { Size = new Vector2(0.68f, 0.92f), SubdivideWidth = 2, SubdivideDepth = 6 };

        for (int i = 0; i < 3; i++)
        {
            var mat = new ShaderMaterial { Shader = flameShader };
            mat.SetShaderParameter("phase_offset", i * 2.1f);
            mat.SetShaderParameter("flame_speed", 2.9f + (i * 0.35f));

            float scale = i == 0 ? 1.0f : 0.84f;
            fireRoot.AddChild(new MeshInstance3D
            {
                Name = $"CampfireFlameRibbon_{i}",
                Mesh = flameQuad,
                MaterialOverride = mat,
                Position = new Vector3(0f, 0.46f * scale, 0f),
                RotationDegrees = new Vector3(0f, i * 60.0f, 0f),
                Scale = new Vector3(scale, scale, scale),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    private static void BuildEmberSparksAndSmoke(Node3D fireRoot)
    {
        // Soft radial smoke plume
        var smokeGrad = new Gradient();
        smokeGrad.SetColor(0, new Color(0.76f, 0.81f, 0.86f, 0.24f));
        smokeGrad.SetColor(1, new Color(0.76f, 0.81f, 0.86f, 0.0f));
        var smokeTex = new GradientTexture2D
        {
            Gradient = smokeGrad,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0.0f),
            Width = 64,
            Height = 64,
        };

        var smokeProc = new ParticleProcessMaterial
        {
            Direction = new Vector3(0.14f, 1.0f, -0.10f),
            Spread = 16.0f,
            InitialVelocityMin = 0.55f,
            InitialVelocityMax = 1.05f,
            Gravity = new Vector3(0.16f, 0.22f, 0f),
            ScaleMin = 0.42f,
            ScaleMax = 1.15f,
        };
        var smokeMat = new StandardMaterial3D
        {
            AlbedoTexture = smokeTex,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };
        fireRoot.AddChild(new GpuParticles3D
        {
            Name = "CampfireSmokeV2",
            Position = new Vector3(0f, 0.72f, 0f),
            Amount = 16,
            Lifetime = 3.4f,
            ProcessMaterial = smokeProc,
            DrawPass1 = new QuadMesh { Size = new Vector2(0.95f, 0.95f), Material = smokeMat },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        // Subtle rising glowing ember sparks
        var sparkProc = new ParticleProcessMaterial
        {
            Direction = new Vector3(0.10f, 1.0f, -0.05f),
            Spread = 28.0f,
            InitialVelocityMin = 0.9f,
            InitialVelocityMax = 1.8f,
            Gravity = new Vector3(0.18f, -0.15f, 0.05f),
            ScaleMin = 0.5f,
            ScaleMax = 1.1f,
        };
        var sparkMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.72f, 0.22f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.56f, 0.10f),
            EmissionEnergyMultiplier = 3.4f,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        fireRoot.AddChild(new GpuParticles3D
        {
            Name = "CampfireSparksV2",
            Position = new Vector3(0f, 0.42f, 0f),
            Amount = 16,
            Lifetime = 1.8f,
            ProcessMaterial = sparkProc,
            DrawPass1 = new QuadMesh { Size = new Vector2(0.045f, 0.045f), Material = sparkMat },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }
}
