using Godot;

namespace Civitas.Client.V2.Rendering;

internal enum WeatherModeV2
{
    Clear = 0,
    NordicFog = 1,
    LightRain = 2,
    Snowfall = 3,
}

/// <summary>
/// Lightweight weather particles (single GPU draw call when Rain or Snow is active, zero VolumetricFog).
/// </summary>
internal sealed partial class WeatherRigV2 : Node3D
{
    private GpuParticles3D? _rainParticles;
    private GpuParticles3D? _snowParticles;
    private WeatherModeV2 _current = WeatherModeV2.Clear;

    public WeatherModeV2 CurrentWeather => _current;

    public override void _Ready()
    {
        Name = "WeatherRigV2";
        _rainParticles = BuildPrecipitationParticles(
            name: "LightRainParticlesV2",
            amount: 260,
            color: new Color(0.74f, 0.86f, 0.98f, 0.48f),
            meshSize: new Vector2(0.035f, 0.48f),
            gravityY: -16.5f,
            lifetime: 1.4f);
        AddChild(_rainParticles);

        _snowParticles = BuildPrecipitationParticles(
            name: "SnowfallParticlesV2",
            amount: 220,
            color: new Color(0.95f, 0.97f, 1.0f, 0.78f),
            meshSize: new Vector2(0.11f, 0.11f),
            gravityY: -2.4f,
            lifetime: 4.5f);
        AddChild(_snowParticles);

        ApplyWeather(WeatherModeV2.Clear);
    }

    public void ApplyWeather(WeatherModeV2 weather, bool suppressInSpace = false)
    {
        _current = weather;
        bool rain = !suppressInSpace && weather == WeatherModeV2.LightRain;
        bool snow = !suppressInSpace && weather == WeatherModeV2.Snowfall;

        if (_rainParticles is not null)
        {
            _rainParticles.Emitting = rain;
            _rainParticles.Visible = rain;
        }

        if (_snowParticles is not null)
        {
            _snowParticles.Emitting = snow;
            _snowParticles.Visible = snow;
        }
    }

    public void FollowTarget(Vector3 targetPos)
    {
        GlobalPosition = new Vector3(targetPos.X, targetPos.Y + 14.0f, targetPos.Z);
    }

    private static GpuParticles3D BuildPrecipitationParticles(
        string name,
        int amount,
        Color color,
        Vector2 meshSize,
        float gravityY,
        float lifetime)
    {
        var procMat = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(24f, 2f, 24f),
            Direction = new Vector3(0.12f, -1f, 0.05f),
            Spread = 8f,
            Gravity = new Vector3(0.4f, gravityY, 0.2f),
            InitialVelocityMin = 0.8f,
            InitialVelocityMax = 2.2f,
        };

        var mat = new StandardMaterial3D
        {
            AlbedoColor = color,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
        };

        var quad = new QuadMesh
        {
            Size = meshSize,
            Material = mat,
        };

        return new GpuParticles3D
        {
            Name = name,
            Amount = amount,
            Lifetime = lifetime,
            ProcessMaterial = procMat,
            DrawPass1 = quad,
            VisibilityAabb = new Aabb(new Vector3(-30f, -26f, -30f), new Vector3(60f, 34f, 60f)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Emitting = false,
            Visible = false,
        };
    }
}
