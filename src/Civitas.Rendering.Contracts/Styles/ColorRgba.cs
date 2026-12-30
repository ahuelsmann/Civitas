namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Engine-agnostic linear/sRGB RGBA color tuple in [0, 1] range.
/// </summary>
public readonly record struct ColorRgba(float R, float G, float B, float A = 1.0f);
