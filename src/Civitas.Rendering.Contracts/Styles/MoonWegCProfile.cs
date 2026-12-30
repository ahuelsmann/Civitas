namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Distinct lunar Weg C style profile for the landable 12x12 Earth Moon surface:
/// pitch-black starry lunar sky with glowing blue-white Earthrise above the horizon,
/// crisp sunlit silver-grey regolith highlights, deep ink-indigo shadows, smooth lunar maria,
/// wide sunken impact craters, zero water, zero foliage, and zero weather.
/// </summary>
public sealed class MoonWegCProfile : IGraphicStyleProfile
{
    public static MoonWegCProfile Instance { get; } = new();

    public string Id => "moon-wegc";

    public string DisplayName => "Mond — Erdtrabant (Weg C)";

    public string Description =>
        "Crisp airless lunar Weg C palette: pitch-black starry sky with glowing blue-white Earthrise, sunlit silver-grey regolith plains, deep ink-indigo crater shadows, smooth dark basalt maria, sunken impact craters, zero water, zero foliage, and zero weather.";

    public LightingProfile Lighting { get; } = new(
        SunElevationDegrees: -22.0f,
        SunAzimuthDegrees: 132.0f,
        SunColor: new ColorRgba(0.97f, 0.98f, 1.00f),
        SunIntensity: 2.05f,
        ShadowColor: new ColorRgba(0.14f, 0.18f, 0.34f),
        AmbientColor: new ColorRgba(0.18f, 0.22f, 0.38f),
        AmbientIntensity: 0.24f,
        Exposure: 0.98f,
        WarmthBias: -0.06f);

    public WaterStyleProfile Water { get; } = new(
        ShallowColor: new ColorRgba(0.18f, 0.20f, 0.24f),
        DeepColor: new ColorRgba(0.08f, 0.09f, 0.12f),
        FoamColor: new ColorRgba(0.75f, 0.78f, 0.84f, 0.0f),
        EnableCaustics: false,
        CausticsIntensity: 0.0f,
        WaveAmplitude: 0.0f,
        Clarity: 0.0f,
        OrganicCoastlineBlend: 0.0f);

    public AtmosphereProfile Atmosphere { get; } = new(
        HorizonFogColor: new ColorRgba(0.01f, 0.015f, 0.03f),
        FogDensity: 0.0f,
        EnableDriftingCloudShadows: false,
        CloudShadowOpacity: 0.0f,
        CloudDriftSpeed: 0.0f,
        BloomIntensity: 0.20f,
        SaturationBoost: 1.04f);
}
