namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Distinct Jovian Ice World Weg C style profile for the landable 12x12 Europa surface:
/// deep starry Jovian sky with banded Jupiter glowing on the horizon, gleaming pale-cyan fractured ice crust
/// etched with reddish-brown tectonic lineae, turquoise cryogeyser vents, zero Earth weather, and zero Earth flora.
/// </summary>
public sealed class EuropaWegCProfile : IGraphicStyleProfile
{
    public static EuropaWegCProfile Instance { get; } = new();

    public string Id => "europa-wegc";

    public string DisplayName => "Europa — Eismond (Weg C)";

    public string Description =>
        "Crisp Jovian ice-moon Weg C palette: starry deep-space sky with banded Jupiter on the horizon, gleaming pale-cyan fractured ice crust, reddish-brown tectonic lineae ridges, cryogeyser frost vents, zero Earth weather, and zero Earth flora.";

    public LightingProfile Lighting { get; } = new(
        SunElevationDegrees: -24.0f,
        SunAzimuthDegrees: 136.0f,
        SunColor: new ColorRgba(0.86f, 0.94f, 1.00f),
        SunIntensity: 1.92f,
        ShadowColor: new ColorRgba(0.14f, 0.24f, 0.44f),
        AmbientColor: new ColorRgba(0.24f, 0.36f, 0.56f),
        AmbientIntensity: 0.32f,
        Exposure: 0.98f,
        WarmthBias: -0.14f);

    public WaterStyleProfile Water { get; } = new(
        ShallowColor: new ColorRgba(0.28f, 0.56f, 0.72f),
        DeepColor: new ColorRgba(0.08f, 0.18f, 0.34f),
        FoamColor: new ColorRgba(0.84f, 0.96f, 1.00f, 0.0f),
        EnableCaustics: false,
        CausticsIntensity: 0.0f,
        WaveAmplitude: 0.0f,
        Clarity: 0.0f,
        OrganicCoastlineBlend: 0.0f);

    public AtmosphereProfile Atmosphere { get; } = new(
        HorizonFogColor: new ColorRgba(0.02f, 0.04f, 0.09f),
        FogDensity: 0.0f,
        EnableDriftingCloudShadows: false,
        CloudShadowOpacity: 0.0f,
        CloudDriftSpeed: 0.0f,
        BloomIntensity: 0.22f,
        SaturationBoost: 1.10f);
}
