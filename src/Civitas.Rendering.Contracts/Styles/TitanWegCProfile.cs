namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Distinct Saturnian Golden Amber Weg C style profile for the landable 12x12 Titan surface:
/// luminous honey-amber nitrogen-methane haze sky with ringed Saturn glowing softly on the horizon,
/// glossy dark-amber liquid methane lakes, ochre hydrocarbon dunes, jagged water-ice crags,
/// zero Earth weather, and zero Earth flora.
/// </summary>
public sealed class TitanWegCProfile : IGraphicStyleProfile
{
    public static TitanWegCProfile Instance { get; } = new();

    public string Id => "titan-wegc";

    public string DisplayName => "Titan — Goldener Saturnmond (Weg C)";

    public string Description =>
        "Atmospheric golden-amber Weg C palette for Saturn's moon Titan: honey-orange nitrogen-methane sky with ringed Saturn glowing through the haze, glossy dark-amber liquid methane lakes, ochre hydrocarbon dunes, jagged water-ice crags, zero Earth weather, and zero Earth flora.";

    public LightingProfile Lighting { get; } = new(
        SunElevationDegrees: -26.0f,
        SunAzimuthDegrees: 144.0f,
        SunColor: new ColorRgba(1.00f, 0.78f, 0.42f),
        SunIntensity: 1.72f,
        ShadowColor: new ColorRgba(0.32f, 0.18f, 0.12f),
        AmbientColor: new ColorRgba(0.76f, 0.50f, 0.22f),
        AmbientIntensity: 0.48f,
        Exposure: 0.96f,
        WarmthBias: 0.34f);

    public WaterStyleProfile Water { get; } = new(
        ShallowColor: new ColorRgba(0.64f, 0.38f, 0.12f),
        DeepColor: new ColorRgba(0.22f, 0.11f, 0.04f),
        FoamColor: new ColorRgba(0.92f, 0.72f, 0.38f, 0.75f),
        EnableCaustics: false,
        CausticsIntensity: 0.12f,
        WaveAmplitude: 0.045f,
        Clarity: 0.42f,
        OrganicCoastlineBlend: 0.85f);

    public AtmosphereProfile Atmosphere { get; } = new(
        HorizonFogColor: new ColorRgba(0.86f, 0.56f, 0.22f),
        FogDensity: 0.0045f,
        EnableDriftingCloudShadows: true,
        CloudShadowOpacity: 0.10f,
        CloudDriftSpeed: 0.18f,
        BloomIntensity: 0.20f,
        SaturationBoost: 1.14f);
}
