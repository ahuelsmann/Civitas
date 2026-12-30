namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Directional sun, shadow tint, ambient fill, and tonemapping exposure settings.
/// </summary>
public sealed record LightingProfile(
    float SunElevationDegrees,
    float SunAzimuthDegrees,
    ColorRgba SunColor,
    float SunIntensity,
    ColorRgba ShadowColor,
    ColorRgba AmbientColor,
    float AmbientIntensity,
    float Exposure,
    float WarmthBias);
