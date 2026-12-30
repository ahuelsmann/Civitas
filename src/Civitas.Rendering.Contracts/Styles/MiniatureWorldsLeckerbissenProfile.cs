namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Signature "Living Miniature Worlds" profile: warm -26 deg golden afternoon sun,
/// cool indigo shadows, rich emerald/ochre/graphite contrast, caustics, and drifting cloud shadows.
/// </summary>
public sealed class MiniatureWorldsLeckerbissenProfile : IGraphicStyleProfile
{
    public static MiniatureWorldsLeckerbissenProfile Instance { get; } = new();

    public string Id => "miniature-worlds-leckerbissen";

    public string DisplayName => "Miniature Worlds Leckerbissen";

    public string Description =>
        "Warm -26 degree golden afternoon sun, cool indigo shadow fill, rich emerald/ochre/graphite palette, drifting cloud shadows, caustics, and organic coastline blending.";

    public LightingProfile Lighting { get; } = new(
        SunElevationDegrees: -26.0f,
        SunAzimuthDegrees: 142.0f,
        SunColor: new ColorRgba(1.0f, 0.91f, 0.74f),
        SunIntensity: 1.45f,
        ShadowColor: new ColorRgba(0.18f, 0.24f, 0.42f),
        AmbientColor: new ColorRgba(0.42f, 0.52f, 0.68f),
        AmbientIntensity: 0.48f,
        Exposure: 1.08f,
        WarmthBias: 0.16f);

    public WaterStyleProfile Water { get; } = new(
        ShallowColor: new ColorRgba(0.15f, 0.64f, 0.66f),
        DeepColor: new ColorRgba(0.06f, 0.22f, 0.36f),
        FoamColor: new ColorRgba(0.95f, 0.97f, 0.98f, 0.85f),
        EnableCaustics: true,
        CausticsIntensity: 0.55f,
        WaveAmplitude: 0.14f,
        Clarity: 0.82f,
        OrganicCoastlineBlend: 0.88f);

    public AtmosphereProfile Atmosphere { get; } = new(
        HorizonFogColor: new ColorRgba(0.84f, 0.88f, 0.92f),
        FogDensity: 0.012f,
        EnableDriftingCloudShadows: true,
        CloudShadowOpacity: 0.28f,
        CloudDriftSpeed: 0.35f,
        BloomIntensity: 0.18f,
        SaturationBoost: 1.12f);
}
