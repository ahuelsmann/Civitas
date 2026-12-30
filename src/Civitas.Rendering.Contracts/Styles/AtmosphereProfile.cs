namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Atmospheric perspective, drifting cloud shadows, and post-processing color grading settings.
/// </summary>
public sealed record AtmosphereProfile(
    ColorRgba HorizonFogColor,
    float FogDensity,
    bool EnableDriftingCloudShadows,
    float CloudShadowOpacity,
    float CloudDriftSpeed,
    float BloomIntensity,
    float SaturationBoost);
