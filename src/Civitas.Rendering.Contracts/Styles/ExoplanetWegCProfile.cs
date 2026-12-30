namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Distinct alien-painterly Weg C style profile for the lush exoplanet Kepler-442b:
/// warm twin-dawn peach-amber sun, luminous teal-indigo alien oceans, amethyst/violet &amp; jade exotic canopies,
/// glowing ice-cyan crystalline peaks, and warm ochre-rose dunes.
/// </summary>
public sealed class ExoplanetWegCProfile : IGraphicStyleProfile
{
    public static ExoplanetWegCProfile Instance { get; } = new();

    public string Id => "exoplanet-wegc";

    public string DisplayName => "Kepler-442b Exoplanet (Weg C)";

    public string Description =>
        "Alien-painterly Weg C palette for Kepler-442b: warm twin-dawn peach-amber sunlight, soft cyan-lavender shadow bounce, luminous teal-indigo alien oceans, amethyst & jade canopies, glowing ice-cyan peaks, and ochre-rose dunes.";

    public LightingProfile Lighting { get; } = new(
        SunElevationDegrees: -29.0f,
        SunAzimuthDegrees: 146.0f,
        SunColor: new ColorRgba(1.0f, 0.87f, 0.78f),
        SunIntensity: 1.58f,
        ShadowColor: new ColorRgba(0.42f, 0.56f, 0.92f),
        AmbientColor: new ColorRgba(0.46f, 0.64f, 0.90f),
        AmbientIntensity: 0.40f,
        Exposure: 0.97f,
        WarmthBias: 0.08f);

    public WaterStyleProfile Water { get; } = new(
        ShallowColor: new ColorRgba(0.16f, 0.78f, 0.84f),
        DeepColor: new ColorRgba(0.08f, 0.22f, 0.54f),
        FoamColor: new ColorRgba(0.84f, 0.98f, 1.00f, 0.92f),
        EnableCaustics: true,
        CausticsIntensity: 0.52f,
        WaveAmplitude: 0.06f,
        Clarity: 0.90f,
        OrganicCoastlineBlend: 0.94f);

    public AtmosphereProfile Atmosphere { get; } = new(
        HorizonFogColor: new ColorRgba(0.68f, 0.80f, 0.94f),
        FogDensity: 0.009f,
        EnableDriftingCloudShadows: true,
        CloudShadowOpacity: 0.14f,
        CloudDriftSpeed: 0.26f,
        BloomIntensity: 0.20f,
        SaturationBoost: 1.18f);
}
