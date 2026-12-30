namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// High-readability late-morning cartographic profile optimized for strategic map clarity.
/// </summary>
public sealed class SunlitCartographicProfile : IGraphicStyleProfile
{
    public static SunlitCartographicProfile Instance { get; } = new();

    public string Id => "sunlit-cartographic";

    public string DisplayName => "Sunlit Cartographic";

    public string Description =>
        "Crisp late-morning sunlight with balanced shadow contrast, high terrain readability, and clean coastal edges.";

    public LightingProfile Lighting { get; } = new(
        SunElevationDegrees: -48.0f,
        SunAzimuthDegrees: 125.0f,
        SunColor: new ColorRgba(0.99f, 0.97f, 0.92f),
        SunIntensity: 1.32f,
        ShadowColor: new ColorRgba(0.27f, 0.33f, 0.44f),
        AmbientColor: new ColorRgba(0.62f, 0.70f, 0.80f),
        AmbientIntensity: 0.60f,
        Exposure: 1.02f,
        WarmthBias: 0.04f);

    public WaterStyleProfile Water { get; } = new(
        ShallowColor: new ColorRgba(0.22f, 0.66f, 0.76f),
        DeepColor: new ColorRgba(0.09f, 0.29f, 0.47f),
        FoamColor: new ColorRgba(0.97f, 0.98f, 1.0f, 0.78f),
        EnableCaustics: true,
        CausticsIntensity: 0.32f,
        WaveAmplitude: 0.09f,
        Clarity: 0.90f,
        OrganicCoastlineBlend: 0.65f);

    public AtmosphereProfile Atmosphere { get; } = new(
        HorizonFogColor: new ColorRgba(0.88f, 0.92f, 0.96f),
        FogDensity: 0.007f,
        EnableDriftingCloudShadows: false,
        CloudShadowOpacity: 0.0f,
        CloudDriftSpeed: 0.0f,
        BloomIntensity: 0.10f,
        SaturationBoost: 1.04f);
}
