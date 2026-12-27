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
        SunPitchDegrees: -28.0f,
        SunYawDegrees: 38.0f,
        SunColor: new Color(0.78f, 0.85f, 0.94f),
        SunEnergy: 1.72f,
        ShadowOpacity: 0.68f,
        SkyTopColor: new Color(0.14f, 0.21f, 0.30f),
        SkyHorizonColor: new Color(0.427f, 0.502f, 0.573f),
        GroundBottomColor: new Color(0.07f, 0.10f, 0.13f),
        GroundHorizonColor: new Color(0.28f, 0.34f, 0.40f),
        AmbientColor: new Color(0.36f, 0.46f, 0.58f),
        AmbientEnergy: 0.48f,
        FogColor: new Color(0.427f, 0.502f, 0.573f),
        FogDepthBegin: 15.0f,
        FogDepthEnd: 70.0f,
        FogHeight: 2.1f,
        FogHeightDensity: 0.085f,
        Exposure: 1.04f,
        Contrast: 1.15f,
        Saturation: 1.02f);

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
            SsaoRadius = 0.90f,
            SsaoIntensity = 1.50f,
            SsaoPower = 1.45f,
            SsaoDetail = 0.4f,
            SsilEnabled = false,
            SdfgiEnabled = false,
            VolumetricFogEnabled = false,
            FogEnabled = true,
            FogMode = Godot.Environment.FogModeEnum.Depth,
            FogDepthCurve = 1.20f,
            FogAerialPerspective = 0.42f,
            FogSkyAffect = 0.50f,
            GlowEnabled = true,
            GlowIntensity = 0.32f,
            GlowStrength = 0.60f,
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
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            DirectionalShadowSplit1 = 0.24f,
            DirectionalShadowBlendSplits = true,
            DirectionalShadowMaxDistance = 60.0f,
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
