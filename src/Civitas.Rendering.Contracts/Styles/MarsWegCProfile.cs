namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Distinct Martian painterly Weg C style profile for the 24x24 Mars surface:
/// butterscotch-salmon daylight sky, warm dusty-ochre sunlight, cool dusty-violet shadow bounce,
/// stratified terracotta canyons (Valles Marineris), Olympus Mons shield volcanoes, polar CO2 ice caps,
/// and zero ocean water.
/// </summary>
public sealed class MarsWegCProfile : IGraphicStyleProfile
{
    public static MarsWegCProfile Instance { get; } = new();

    public string Id => "mars-wegc";

    public string DisplayName => "Mars — Roter Planet (Weg C)";

    public string Description =>
        "Painterly Weg C palette for Mars: butterscotch-salmon atmosphere, dusty-ochre sunlit canyons, cool dusty-violet shadow bounce, Olympus Mons shield volcanoes, Valles Marineris rift cliffs, polar CO2 ice caps, and blue-tinted Martian sunsets.";

    public LightingProfile Lighting { get; } = new(
        SunElevationDegrees: -25.0f,
        SunAzimuthDegrees: 138.0f,
        SunColor: new ColorRgba(1.00f, 0.84f, 0.68f),
        SunIntensity: 1.68f,
        ShadowColor: new ColorRgba(0.46f, 0.38f, 0.56f),
        AmbientColor: new ColorRgba(0.68f, 0.50f, 0.44f),
        AmbientIntensity: 0.42f,
        Exposure: 0.96f,
        WarmthBias: 0.16f);

    public WaterStyleProfile Water { get; } = new(
        ShallowColor: new ColorRgba(0.46f, 0.24f, 0.14f),
        DeepColor: new ColorRgba(0.28f, 0.13f, 0.08f),
        FoamColor: new ColorRgba(0.84f, 0.62f, 0.48f, 0.0f),
        EnableCaustics: false,
        CausticsIntensity: 0.0f,
        WaveAmplitude: 0.0f,
        Clarity: 0.0f,
        OrganicCoastlineBlend: 0.0f);

    public AtmosphereProfile Atmosphere { get; } = new(
        HorizonFogColor: new ColorRgba(0.82f, 0.58f, 0.44f),
        FogDensity: 0.011f,
        EnableDriftingCloudShadows: true,
        CloudShadowOpacity: 0.12f,
        CloudDriftSpeed: 0.32f,
        BloomIntensity: 0.16f,
        SaturationBoost: 1.12f);
}
