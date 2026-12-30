namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Surface tinting, caustics, wave motion, and organic shoreline blending parameters for water.
/// </summary>
public sealed record WaterStyleProfile(
    ColorRgba ShallowColor,
    ColorRgba DeepColor,
    ColorRgba FoamColor,
    bool EnableCaustics,
    float CausticsIntensity,
    float WaveAmplitude,
    float Clarity,
    float OrganicCoastlineBlend);
