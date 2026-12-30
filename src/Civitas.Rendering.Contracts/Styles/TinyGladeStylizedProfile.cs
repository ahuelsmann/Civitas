namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Maintainer-approved primary Civitas 3 art direction (Weg C — Tiny Glade / Bad North / Dorfromantik):
/// -32 deg warm ivory-gold morning sun, soft sky-blue/lavender ambient shadow bounce,
/// matte-velvet pastel-earthy palette, glassy pastel-turquoise SSR water with concentric white wave rings,
/// subtle Tilt-Shift DoF, and delicate warm bloom.
/// </summary>
public sealed class TinyGladeStylizedProfile : IGraphicStyleProfile
{
    public static TinyGladeStylizedProfile Instance { get; } = new();

    public string Id => "tinyglade-stylized";

    public string DisplayName => "Tiny Glade Stylized (Weg C)";

    public string Description =>
        "Warm -32 degree ivory-gold morning sun, soft sky-blue/lavender shadow bounce, matte-velvet pastel-earthy miniature palette, glassy pastel-turquoise SSR water with concentric white wave rings, subtle Tilt-Shift DoF, and delicate warm bloom.";

    public LightingProfile Lighting { get; } = new(
        SunElevationDegrees: -32.0f,
        SunAzimuthDegrees: 138.0f,
        SunColor: new ColorRgba(1.0f, 0.95f, 0.85f),
        SunIntensity: 1.62f,
        ShadowColor: new ColorRgba(0.56f, 0.68f, 0.96f),
        AmbientColor: new ColorRgba(0.62f, 0.72f, 0.94f),
        AmbientIntensity: 0.38f,
        Exposure: 0.96f,
        WarmthBias: 0.14f);

    public WaterStyleProfile Water { get; } = new(
        ShallowColor: new ColorRgba(0.28f, 0.80f, 0.76f),
        DeepColor: new ColorRgba(0.10f, 0.38f, 0.62f),
        FoamColor: new ColorRgba(0.97f, 0.99f, 1.00f, 0.92f),
        EnableCaustics: true,
        CausticsIntensity: 0.42f,
        WaveAmplitude: 0.06f,
        Clarity: 0.88f,
        OrganicCoastlineBlend: 0.92f);

    public AtmosphereProfile Atmosphere { get; } = new(
        HorizonFogColor: new ColorRgba(0.80f, 0.88f, 0.94f),
        FogDensity: 0.009f,
        EnableDriftingCloudShadows: true,
        CloudShadowOpacity: 0.14f,
        CloudDriftSpeed: 0.24f,
        BloomIntensity: 0.16f,
        SaturationBoost: 1.14f);
}
