namespace Civitas.Application.Presentation;

/// <summary>
/// Pure, engine-free calculator computing a clamped Godot <c>ContentScaleFactor</c> from
/// Windows/OS DPI display scaling and current physical window resolution.
/// </summary>
public static class UiScaleCalculator
{
    public const float MinScale = 1.0f;
    public const float MaxScale = 2.25f;
    public const float ReferenceWidth = 1920.0f;
    public const float ReferenceHeight = 1080.0f;
    public const float MinLogicalWidth = 1280.0f;
    public const float MinLogicalHeight = 720.0f;
    public const float StandardDpi = 96.0f;
    private const float ResolutionGainWeight = 0.75f;
    private const float ScaleStepQuantization = 20.0f; // 0.05 increments

    /// <summary>
    /// Computes a crisp, clamped UI <c>ContentScaleFactor</c> in [<see cref="MinScale"/>, <see cref="MaxScale"/>]
    /// from the OS display scale / DPI and the current physical window dimensions.
    /// </summary>
    public static float CalculateContentScaleFactor(
        float screenScale,
        int screenDpi,
        float windowWidth,
        float windowHeight)
    {
        if (!float.IsFinite(windowWidth) || !float.IsFinite(windowHeight) ||
            windowWidth <= 0.0f || windowHeight <= 0.0f)
        {
            return MinScale;
        }

        float osScale = ResolveOsScaleFactor(screenScale, screenDpi);
        float aspectFitRatio = MathF.Min(windowWidth / ReferenceWidth, windowHeight / ReferenceHeight);
        float resolutionScale = aspectFitRatio > 1.0f
            ? 1.0f + ((aspectFitRatio - 1.0f) * ResolutionGainWeight)
            : 1.0f;

        float desiredScale = MathF.Max(osScale, resolutionScale);

        float maxSafeViewportScale = MathF.Max(
            MinScale,
            MathF.Min(windowWidth / MinLogicalWidth, windowHeight / MinLogicalHeight));
        float capped = Math.Clamp(MathF.Min(desiredScale, maxSafeViewportScale), MinScale, MaxScale);

        // Floor to 0.05 increments so quantized scale never exceeds the safe viewport cap.
        float quantized = MathF.Floor((capped * ScaleStepQuantization) + 1e-4f) / ScaleStepQuantization;
        return Math.Clamp(quantized, MinScale, MaxScale);
    }

    private static float ResolveOsScaleFactor(float screenScale, int screenDpi)
    {
        float validScale = float.IsFinite(screenScale) && screenScale > 0.0f ? screenScale : 0.0f;
        float validDpiScale = screenDpi > 0 ? screenDpi / StandardDpi : 0.0f;
        float resolved = MathF.Max(validScale, validDpiScale);
        return resolved > 0.0f ? resolved : MinScale;
    }
}
