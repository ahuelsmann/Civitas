using Godot;

namespace Civitas.Client.V2.Rendering;

internal enum AtmosphereModeV2
{
    NordicDay,
    NordicSunset,
    NordicDusk,
    NordicNight,
    MarsSunlit,
    LunarCosmic,
    ExoplanetBiolum,
    DeepSpace,
}

internal sealed record AtmospherePresetV2(
    string DisplayName,
    float SunPitchDegrees,
    float SunYawDegrees,
    Color SunColor,
    float SunEnergy,
    float ShadowOpacity,
    Color SkyTopColor,
    Color SkyHorizonColor,
    Color GroundBottomColor,
    Color GroundHorizonColor,
    Color AmbientColor,
    float AmbientEnergy,
    Color FogColor,
    float FogDepthBegin,
    float FogDepthEnd,
    float FogHeight,
    float FogHeightDensity,
    float Exposure,
    float Contrast,
    float Saturation,
    bool FogEnabled = true)
{
    public static readonly AtmospherePresetV2 NordicDay = new(
        DisplayName: "Sunlit Morning",
        SunPitchDegrees: -34.0f,
        SunYawDegrees: -48.0f,
        SunColor: new Color(1.0f, 0.945f, 0.839f),
        SunEnergy: 1.85f,
        ShadowOpacity: 0.64f,
        SkyTopColor: new Color(0.333f, 0.596f, 0.847f),
        SkyHorizonColor: new Color(0.839f, 0.918f, 0.973f),
        GroundBottomColor: new Color(0.34f, 0.45f, 0.36f),
        GroundHorizonColor: new Color(0.76f, 0.85f, 0.92f),
        AmbientColor: new Color(0.553f, 0.737f, 0.902f),
        AmbientEnergy: 0.62f,
        FogColor: new Color(0.796f, 0.878f, 0.941f),
        FogDepthBegin: 28.0f,
        FogDepthEnd: 92.0f,
        FogHeight: 0.0f,
        FogHeightDensity: 0.0f,
        Exposure: 1.02f,
        Contrast: 1.04f,
        Saturation: 1.06f);

    public static readonly AtmospherePresetV2 NordicSunset = new(
        DisplayName: "Golden Sunset",
        SunPitchDegrees: -16.0f,
        SunYawDegrees: -68.0f,
        SunColor: new Color(1.0f, 0.72f, 0.42f),
        SunEnergy: 1.65f,
        ShadowOpacity: 0.72f,
        SkyTopColor: new Color(0.18f, 0.32f, 0.56f),
        SkyHorizonColor: new Color(0.96f, 0.68f, 0.48f),
        GroundBottomColor: new Color(0.18f, 0.22f, 0.24f),
        GroundHorizonColor: new Color(0.72f, 0.54f, 0.44f),
        AmbientColor: new Color(0.46f, 0.54f, 0.74f),
        AmbientEnergy: 0.48f,
        FogColor: new Color(0.84f, 0.68f, 0.58f),
        FogDepthBegin: 24.0f,
        FogDepthEnd: 88.0f,
        FogHeight: 0.0f,
        FogHeightDensity: 0.0f,
        Exposure: 0.98f,
        Contrast: 1.06f,
        Saturation: 1.10f);

    public static readonly AtmospherePresetV2 NordicDusk = new(
        DisplayName: "Blue Dusk",
        SunPitchDegrees: -9.0f,
        SunYawDegrees: -82.0f,
        SunColor: new Color(0.82f, 0.66f, 0.76f),
        SunEnergy: 1.05f,
        ShadowOpacity: 0.58f,
        SkyTopColor: new Color(0.09f, 0.16f, 0.34f),
        SkyHorizonColor: new Color(0.54f, 0.46f, 0.62f),
        GroundBottomColor: new Color(0.10f, 0.13f, 0.18f),
        GroundHorizonColor: new Color(0.36f, 0.34f, 0.46f),
        AmbientColor: new Color(0.34f, 0.44f, 0.68f),
        AmbientEnergy: 0.44f,
        FogColor: new Color(0.46f, 0.48f, 0.64f),
        FogDepthBegin: 22.0f,
        FogDepthEnd: 84.0f,
        FogHeight: 0.0f,
        FogHeightDensity: 0.0f,
        Exposure: 0.95f,
        Contrast: 1.05f,
        Saturation: 1.04f);

    public static readonly AtmospherePresetV2 NordicNight = new(
        DisplayName: "Starry Night",
        SunPitchDegrees: -38.0f,
        SunYawDegrees: 32.0f,
        SunColor: new Color(0.56f, 0.72f, 0.96f),
        SunEnergy: 0.62f,
        ShadowOpacity: 0.45f,
        SkyTopColor: new Color(0.03f, 0.05f, 0.13f),
        SkyHorizonColor: new Color(0.08f, 0.14f, 0.26f),
        GroundBottomColor: new Color(0.04f, 0.06f, 0.10f),
        GroundHorizonColor: new Color(0.08f, 0.12f, 0.20f),
        AmbientColor: new Color(0.24f, 0.34f, 0.56f),
        AmbientEnergy: 0.46f,
        FogColor: new Color(0.10f, 0.15f, 0.26f),
        FogDepthBegin: 26.0f,
        FogDepthEnd: 94.0f,
        FogHeight: 0.0f,
        FogHeightDensity: 0.0f,
        Exposure: 0.94f,
        Contrast: 1.06f,
        Saturation: 0.96f);

    public static readonly AtmospherePresetV2 MarsSunlit = new(
        DisplayName: "Mars Apricot Sun",
        SunPitchDegrees: -32.0f,
        SunYawDegrees: -42.0f,
        SunColor: new Color(1.0f, 0.88f, 0.74f),
        SunEnergy: 1.92f,
        ShadowOpacity: 0.66f,
        SkyTopColor: new Color(0.78f, 0.48f, 0.34f),
        SkyHorizonColor: new Color(0.95f, 0.76f, 0.58f),
        GroundBottomColor: new Color(0.45f, 0.22f, 0.14f),
        GroundHorizonColor: new Color(0.86f, 0.62f, 0.46f),
        AmbientColor: new Color(0.88f, 0.66f, 0.52f),
        AmbientEnergy: 0.58f,
        FogColor: new Color(0.92f, 0.71f, 0.55f),
        FogDepthBegin: 38.0f,
        FogDepthEnd: 155.0f,
        FogHeight: 0.0f,
        FogHeightDensity: 0.0f,
        Exposure: 1.03f,
        Contrast: 1.06f,
        Saturation: 1.08f);

    public static readonly AtmospherePresetV2 LunarCosmic = new(
        DisplayName: "Lunar High-Contrast",
        SunPitchDegrees: -26.0f,
        SunYawDegrees: -52.0f,
        SunColor: new Color(1.0f, 0.99f, 0.96f),
        SunEnergy: 2.05f,
        ShadowOpacity: 0.78f,
        SkyTopColor: new Color(0.03f, 0.05f, 0.11f),
        SkyHorizonColor: new Color(0.10f, 0.15f, 0.25f),
        GroundBottomColor: new Color(0.16f, 0.17f, 0.20f),
        GroundHorizonColor: new Color(0.24f, 0.26f, 0.30f),
        AmbientColor: new Color(0.42f, 0.48f, 0.62f),
        AmbientEnergy: 0.38f,
        FogColor: new Color(0.14f, 0.18f, 0.28f),
        FogDepthBegin: 70.0f,
        FogDepthEnd: 240.0f,
        FogHeight: 0.0f,
        FogHeightDensity: 0.0f,
        Exposure: 1.02f,
        Contrast: 1.08f,
        Saturation: 0.96f,
        FogEnabled: false);

    public static readonly AtmospherePresetV2 ExoplanetBiolum = new(
        DisplayName: "Bioluminescent Twilight",
        SunPitchDegrees: -30.0f,
        SunYawDegrees: -46.0f,
        SunColor: new Color(0.76f, 0.96f, 1.0f),
        SunEnergy: 1.55f,
        ShadowOpacity: 0.56f,
        SkyTopColor: new Color(0.11f, 0.18f, 0.38f),
        SkyHorizonColor: new Color(0.28f, 0.74f, 0.76f),
        GroundBottomColor: new Color(0.08f, 0.18f, 0.24f),
        GroundHorizonColor: new Color(0.22f, 0.56f, 0.64f),
        AmbientColor: new Color(0.34f, 0.72f, 0.84f),
        AmbientEnergy: 0.68f,
        FogColor: new Color(0.26f, 0.64f, 0.72f),
        FogDepthBegin: 38.0f,
        FogDepthEnd: 160.0f,
        FogHeight: 0.0f,
        FogHeightDensity: 0.0f,
        Exposure: 1.05f,
        Contrast: 1.05f,
        Saturation: 1.14f);

    public static readonly AtmospherePresetV2 DeepSpace = new(
        DisplayName: "Cosmic Space B2",
        SunPitchDegrees: -32.0f,
        SunYawDegrees: -40.0f,
        SunColor: new Color(1.0f, 0.96f, 0.88f),
        SunEnergy: 0.95f,
        ShadowOpacity: 0.0f,
        SkyTopColor: new Color(0.018f, 0.028f, 0.068f),
        SkyHorizonColor: new Color(0.045f, 0.068f, 0.145f),
        GroundBottomColor: new Color(0.015f, 0.022f, 0.055f),
        GroundHorizonColor: new Color(0.040f, 0.060f, 0.130f),
        AmbientColor: new Color(0.28f, 0.36f, 0.56f),
        AmbientEnergy: 0.48f,
        FogColor: new Color(0.03f, 0.04f, 0.10f),
        FogDepthBegin: 120.0f,
        FogDepthEnd: 400.0f,
        FogHeight: 0.0f,
        FogHeightDensity: 0.0f,
        Exposure: 1.06f,
        Contrast: 1.08f,
        Saturation: 1.16f,
        FogEnabled: false);
}

internal sealed class AtmosphereRigV2
{
    private readonly WorldEnvironment _worldEnvironment;
    private readonly Godot.Environment _environment;
    private readonly ProceduralSkyMaterial _skyMaterial;
    private readonly DirectionalLight3D _sunLight;
    private bool _isLargePlanet;
    private WeatherModeV2 _weatherMode = WeatherModeV2.Clear;

    public AtmosphereModeV2 CurrentMode { get; private set; } = AtmosphereModeV2.NordicDay;

    public string CurrentPresetName => ResolvePreset(CurrentMode).DisplayName;

    public AtmosphereRigV2(Node3D parent)
    {
        _skyMaterial = new ProceduralSkyMaterial
        {
            SunAngleMax = 28.0f,
            SunCurve = 0.09f,
            SkyCurve = 0.16f,
            GroundCurve = 0.05f,
        };

        var sky = new Sky { SkyMaterial = _skyMaterial };

        // Radeon 860M 60-FPS Standard Profile:
        // AgX tonemapping, ZERO VolumetricFog, ZERO SSIL, ZERO SDFGI.
        _environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.68f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapWhite = 6.0f,
            SsaoEnabled = false,
            SsilEnabled = false,
            SdfgiEnabled = false,
            VolumetricFogEnabled = false,
            FogEnabled = true,
            FogMode = Godot.Environment.FogModeEnum.Depth,
            FogDepthCurve = 1.15f,
            FogAerialPerspective = 0.45f,
            FogSkyAffect = 0.32f,
            GlowEnabled = true,
            GlowIntensity = 0.28f,
            GlowStrength = 0.56f,
            GlowBloom = 0.08f,
            GlowHdrThreshold = 1.35f,
            AdjustmentEnabled = true,
        };

        _worldEnvironment = new WorldEnvironment
        {
            Name = "WorldEnvironmentV2",
            Environment = _environment,
        };
        parent.AddChild(_worldEnvironment);

        _sunLight = new DirectionalLight3D
        {
            Name = "SunLightV2",
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal,
            DirectionalShadowMaxDistance = 48.0f,
            ShadowBias = 0.035f,
            ShadowNormalBias = 1.25f,
            ShadowBlur = 1.0f,
            LightAngularDistance = 0.5f,
        };
        parent.AddChild(_sunLight);

        ApplyMode(AtmosphereModeV2.NordicDay);
    }

    public void ConfigureForWorld(bool isLargePlanet)
    {
        _isLargePlanet = isLargePlanet;
        _sunLight.DirectionalShadowMaxDistance = isLargePlanet ? 68.0f : 48.0f;
        ApplyMode(CurrentMode);
    }

    public void ToggleMode()
    {
        AtmosphereModeV2 next = CurrentMode switch
        {
            AtmosphereModeV2.NordicDay => AtmosphereModeV2.NordicSunset,
            AtmosphereModeV2.NordicSunset => AtmosphereModeV2.NordicDusk,
            AtmosphereModeV2.NordicDusk => AtmosphereModeV2.NordicNight,
            _ => AtmosphereModeV2.NordicDay,
        };
        ApplyMode(next);
    }

    public void SetWeatherMode(WeatherModeV2 weather)
    {
        _weatherMode = weather;
        ApplyMode(CurrentMode);
    }

    public void ApplyMode(AtmosphereModeV2 mode)
    {
        CurrentMode = mode;
        AtmospherePresetV2 p = ResolvePreset(mode);
        bool isNordic = mode is AtmosphereModeV2.NordicDay or AtmosphereModeV2.NordicSunset
            or AtmosphereModeV2.NordicDusk or AtmosphereModeV2.NordicNight;

        _sunLight.RotationDegrees = new Vector3(p.SunPitchDegrees, p.SunYawDegrees, 0f);
        _sunLight.LightColor = p.SunColor;
        _sunLight.LightEnergy = isNordic && _weatherMode == WeatherModeV2.LightRain
            ? p.SunEnergy * 0.82f
            : p.SunEnergy;
        _sunLight.ShadowOpacity = p.ShadowOpacity;

        _skyMaterial.SkyTopColor = p.SkyTopColor;
        _skyMaterial.SkyHorizonColor = p.SkyHorizonColor;
        _skyMaterial.GroundBottomColor = p.GroundBottomColor;
        _skyMaterial.GroundHorizonColor = p.GroundHorizonColor;

        _environment.AmbientLightColor = p.AmbientColor;
        _environment.AmbientLightEnergy = p.AmbientEnergy;
        _environment.FogEnabled = p.FogEnabled;
        _environment.FogLightColor = p.FogColor;

        float fogBegin = _isLargePlanet && isNordic ? p.FogDepthBegin + 24.0f : p.FogDepthBegin;
        float fogEnd = _isLargePlanet && isNordic ? p.FogDepthEnd + 110.0f : p.FogDepthEnd;
        if (isNordic && _weatherMode == WeatherModeV2.NordicFog)
        {
            fogBegin = MathF.Max(10.0f, fogBegin * 0.42f);
            fogEnd = MathF.Max(42.0f, fogEnd * 0.48f);
        }
        else if (isNordic && _weatherMode is WeatherModeV2.LightRain or WeatherModeV2.Snowfall)
        {
            fogBegin *= 0.72f;
            fogEnd *= 0.78f;
        }

        _environment.FogDepthBegin = fogBegin;
        _environment.FogDepthEnd = fogEnd;
        _environment.FogHeight = p.FogHeight;
        _environment.FogHeightDensity = p.FogHeightDensity;
        _environment.TonemapExposure = p.Exposure;
        _environment.AdjustmentContrast = p.Contrast;
        _environment.AdjustmentSaturation = p.Saturation;
    }

    private static AtmospherePresetV2 ResolvePreset(AtmosphereModeV2 mode) => mode switch
    {
        AtmosphereModeV2.NordicSunset => AtmospherePresetV2.NordicSunset,
        AtmosphereModeV2.NordicDusk => AtmospherePresetV2.NordicDusk,
        AtmosphereModeV2.NordicNight => AtmospherePresetV2.NordicNight,
        AtmosphereModeV2.MarsSunlit => AtmospherePresetV2.MarsSunlit,
        AtmosphereModeV2.LunarCosmic => AtmospherePresetV2.LunarCosmic,
        AtmosphereModeV2.ExoplanetBiolum => AtmospherePresetV2.ExoplanetBiolum,
        AtmosphereModeV2.DeepSpace => AtmospherePresetV2.DeepSpace,
        _ => AtmospherePresetV2.NordicDay,
    };
}
