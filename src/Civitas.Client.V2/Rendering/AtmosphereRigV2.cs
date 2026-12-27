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
    public static readonly AtmospherePresetV2 NordicDay = new(
        DisplayName: "Nordic Day",
        SunPitchDegrees: -26.0f,
        SunYawDegrees: 38.0f,
        SunColor: new Color(1.0f, 0.93f, 0.82f),
        SunEnergy: 2.35f,
        ShadowOpacity: 0.72f,
        SkyTopColor: new Color(0.18f, 0.30f, 0.44f),
        SkyHorizonColor: new Color(0.54f, 0.64f, 0.72f),
        GroundBottomColor: new Color(0.08f, 0.11f, 0.14f),
        GroundHorizonColor: new Color(0.32f, 0.39f, 0.44f),
        AmbientColor: new Color(0.46f, 0.56f, 0.68f),
        AmbientEnergy: 0.42f,
        FogColor: new Color(0.48f, 0.58f, 0.68f),
        FogDepthBegin: 19.0f,
        FogDepthEnd: 92.0f,
        FogHeight: 1.4f,
        FogHeightDensity: 0.045f,
        Exposure: 1.02f,
        Contrast: 1.15f,
        Saturation: 1.06f);

    public static readonly AtmospherePresetV2 NordicDusk = new(
        DisplayName: "Nordic Dusk",
        SunPitchDegrees: -14.0f,
        SunYawDegrees: 56.0f,
        SunColor: new Color(1.0f, 0.70f, 0.44f),
        SunEnergy: 1.45f,
        ShadowOpacity: 0.76f,
        SkyTopColor: new Color(0.08f, 0.14f, 0.24f),
        SkyHorizonColor: new Color(0.42f, 0.36f, 0.42f),
        GroundBottomColor: new Color(0.05f, 0.07f, 0.10f),
        GroundHorizonColor: new Color(0.20f, 0.22f, 0.27f),
        AmbientColor: new Color(0.28f, 0.36f, 0.50f),
        AmbientEnergy: 0.36f,
        FogColor: new Color(0.24f, 0.31f, 0.42f),
        FogDepthBegin: 14.0f,
        FogDepthEnd: 74.0f,
        FogHeight: 1.6f,
        FogHeightDensity: 0.068f,
        Exposure: 0.96f,
        Contrast: 1.15f,
        Saturation: 1.08f);
}

internal sealed class AtmosphereRigV2
{
    private readonly WorldEnvironment _worldEnvironment;
    private readonly Godot.Environment _environment;
    private readonly ProceduralSkyMaterial _skyMaterial;
    private readonly DirectionalLight3D _sunLight;

    public AtmosphereModeV2 CurrentMode { get; private set; } = AtmosphereModeV2.NordicDay;

    public string CurrentPresetName => CurrentMode == AtmosphereModeV2.NordicDay
        ? AtmospherePresetV2.NordicDay.DisplayName
        : AtmospherePresetV2.NordicDusk.DisplayName;

    public AtmosphereRigV2(Node3D parent)
    {
        _skyMaterial = new ProceduralSkyMaterial
        {
            SunAngleMax = 24.0f,
            SunCurve = 0.08f,
            SkyCurve = 0.14f,
            GroundCurve = 0.04f,
        };

        var sky = new Sky
        {
            SkyMaterial = _skyMaterial,
        };

        // Radeon 860M 60-FPS Standard Profile:
        // AgX tonemapping, Half-Res SSAO, lightweight depth/height aerial mist,
        // ZERO VolumetricFog, ZERO SSIL, ZERO SDFGI.
        _environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.72f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapWhite = 6.0f,
            SsaoEnabled = true,
            SsaoRadius = 1.15f,
            SsaoIntensity = 1.55f,
            SsaoPower = 1.45f,
            SsaoDetail = 0.4f,
            SsilEnabled = false,
            SdfgiEnabled = false,
            VolumetricFogEnabled = false,
            FogEnabled = true,
            FogMode = Godot.Environment.FogModeEnum.Depth,
            FogDepthCurve = 1.25f,
            FogAerialPerspective = 0.35f,
            FogSkyAffect = 0.45f,
            GlowEnabled = false,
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
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            DirectionalShadowSplit1 = 0.24f,
            DirectionalShadowBlendSplits = true,
            DirectionalShadowMaxDistance = 68.0f,
            ShadowBias = 0.04f,
            ShadowNormalBias = 1.4f,
            ShadowBlur = 1.45f,
            LightAngularDistance = 0.55f,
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
        _environment.FogDepthBegin = p.FogDepthBegin;
        _environment.FogDepthEnd = p.FogDepthEnd;
        _environment.FogHeight = p.FogHeight;
        _environment.FogHeightDensity = p.FogHeightDensity;
        _environment.TonemapExposure = p.Exposure;
        _environment.AdjustmentContrast = p.Contrast;
        _environment.AdjustmentSaturation = p.Saturation;
    }
}
