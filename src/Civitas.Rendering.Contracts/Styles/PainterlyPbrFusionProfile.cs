namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Lush volumetric painterly + 2K PBR fusion profile with soft golden bounce and deep foliage richness.
/// </summary>
public sealed class PainterlyPbrFusionProfile : IGraphicStyleProfile
{
    public static PainterlyPbrFusionProfile Instance { get; } = new();

    public string Id => "painterly-pbr-fusion";

    public string DisplayName => "Painterly PBR Fusion";

    public string Description =>
        "Lush volumetric painterly shading fused with 2K physically based surface response, rich foliage contrast, and gentle bloom.";

    public LightingProfile Lighting { get; } = new(
        SunElevationDegrees: -32.0f,
        SunAzimuthDegrees: 155.0f,
        SunColor: new ColorRgba(1.0f, 0.93f, 0.80f),
        SunIntensity: 1.38f,
        ShadowColor: new ColorRgba(0.20f, 0.25f, 0.39f),
        AmbientColor: new ColorRgba(0.48f, 0.58f, 0.66f),
        AmbientIntensity: 0.54f,
        Exposure: 1.06f,
        WarmthBias: 0.12f);

    public WaterStyleProfile Water { get; } = new(
        ShallowColor: new ColorRgba(0.18f, 0.60f, 0.62f),
        DeepColor: new ColorRgba(0.07f, 0.20f, 0.34f),
        FoamColor: new ColorRgba(0.96f, 0.96f, 0.94f, 0.88f),
        EnableCaustics: true,
        CausticsIntensity: 0.48f,
        WaveAmplitude: 0.16f,
        Clarity: 0.76f,
        OrganicCoastlineBlend: 0.94f);

    public AtmosphereProfile Atmosphere { get; } = new(
        HorizonFogColor: new ColorRgba(0.86f, 0.85f, 0.88f),
        FogDensity: 0.015f,
        EnableDriftingCloudShadows: true,
        CloudShadowOpacity: 0.22f,
        CloudDriftSpeed: 0.24f,
        BloomIntensity: 0.24f,
        SaturationBoost: 1.18f);
}
