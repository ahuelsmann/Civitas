using Godot;

namespace Civitas.Client.V2.Rendering;

internal enum AtmosphereModeV2
{
    NordicDay,
    NordicDusk,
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
    float Saturation)
{
    // B2 Civ VI Sunlit Morning Nordic Atmosphere
    public static readonly AtmospherePresetV2 NordicDay = new(
        DisplayName: "Sunlit Morning",
        SunPitchDegrees: -34.0f,
        SunYawDegrees: -48.0f,
        SunColor: new Color(1.0f, 0.945f, 0.839f),          // #fff1d6 golden morning sun
        SunEnergy: 1.85f,
        ShadowOpacity: 0.64f,
        SkyTopColor: new Color(0.333f, 0.596f, 0.847f),     // #5598d8 crisp alpine zenith
        SkyHorizonColor: new Color(0.839f, 0.918f, 0.973f), // #d6eaf8 sunlit horizon
        GroundBottomColor: new Color(0.34f, 0.45f, 0.36f),
        GroundHorizonColor: new Color(0.76f, 0.85f, 0.92f),
        AmbientColor: new Color(0.553f, 0.737f, 0.902f),    // #8dbce6 cool sky-blue shadow fill
        AmbientEnergy: 0.62f,
        FogColor: new Color(0.796f, 0.878f, 0.941f),        // #cbe0f0 luminous alpine haze
        FogDepthBegin: 28.0f,
        FogDepthEnd: 92.0f,
        FogHeight: 0.0f,
        FogHeightDensity: 0.0f,
        Exposure: 1.02f,
        Contrast: 1.04f,
        Saturation: 1.06f);

    // F8 Toggle: Warm Golden-Hour Sunset
    public static readonly AtmospherePresetV2 NordicDusk = new(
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
}

internal sealed class AtmosphereRigV2
{
    private readonly WorldEnvironment _worldEnvironment;
    private readonly Godot.Environment _environment;
    private readonly ProceduralSkyMaterial _skyMaterial;
    private readonly DirectionalLight3D _sunLight;
    private bool _isRealEarth;

    public AtmosphereModeV2 CurrentMode { get; private set; } = AtmosphereModeV2.NordicDay;

    public string CurrentPresetName => CurrentMode == AtmosphereModeV2.NordicDay
        ? AtmospherePresetV2.NordicDay.DisplayName
        : AtmospherePresetV2.NordicDusk.DisplayName;

    public void ConfigureForWorld(bool isRealEarth)
    {
        _isRealEarth = isRealEarth;
        _sunLight.DirectionalShadowMaxDistance = isRealEarth ? 68.0f : 48.0f;
        ApplyMode(CurrentMode);
    }

    public AtmosphereRigV2(Node3D parent)
    {
        _skyMaterial = new ProceduralSkyMaterial
        {
            SunAngleMax = 28.0f,
            SunCurve = 0.09f,
            SkyCurve = 0.16f,
            GroundCurve = 0.05f,
        };

        var sky = new Sky
        {
            SkyMaterial = _skyMaterial,
        };

        // Radeon 860M 60-FPS Standard Profile:
        // AgX tonemapping, light SSAO, clean alpine depth haze,
        // ZERO VolumetricFog, ZERO SSIL, ZERO SDFGI.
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
            GlowIntensity = 0.24f,
            GlowStrength = 0.52f,
            GlowBloom = 0.06f,
            GlowHdrThreshold = 1.55f,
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

    public void ToggleMode()
    {
        ApplyMode(CurrentMode == AtmosphereModeV2.NordicDay
            ? AtmosphereModeV2.NordicDusk
            : AtmosphereModeV2.NordicDay);
    }

    public void ApplyMode(AtmosphereModeV2 mode)
    {
        CurrentMode = mode;
        AtmospherePresetV2 p = mode == AtmosphereModeV2.NordicDay
            ? AtmospherePresetV2.NordicDay
            : AtmospherePresetV2.NordicDusk;

        _sunLight.RotationDegrees = new Vector3(p.SunPitchDegrees, p.SunYawDegrees, 0f);
        _sunLight.LightColor = p.SunColor;
        _sunLight.LightEnergy = p.SunEnergy;
        _sunLight.ShadowOpacity = p.ShadowOpacity;

        _skyMaterial.SkyTopColor = p.SkyTopColor;
        _skyMaterial.SkyHorizonColor = p.SkyHorizonColor;
        _skyMaterial.GroundBottomColor = p.GroundBottomColor;
        _skyMaterial.GroundHorizonColor = p.GroundHorizonColor;

        _environment.AmbientLightColor = p.AmbientColor;
        _environment.AmbientLightEnergy = p.AmbientEnergy;
        _environment.FogLightColor = p.FogColor;
        _environment.FogDepthBegin = _isRealEarth ? p.FogDepthBegin + 24.0f : p.FogDepthBegin;
        _environment.FogDepthEnd = _isRealEarth ? p.FogDepthEnd + 110.0f : p.FogDepthEnd;
        _environment.FogHeight = p.FogHeight;
        _environment.FogHeightDensity = p.FogHeightDensity;
        _environment.TonemapExposure = p.Exposure;
        _environment.AdjustmentContrast = p.Contrast;
        _environment.AdjustmentSaturation = p.Saturation;
    }
}
