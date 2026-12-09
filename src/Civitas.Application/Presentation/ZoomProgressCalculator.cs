using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Pure, engine-free logarithmic zoom progress calculator mapping camera ortho size
/// across the 4 aligned scale segments ([0.00..0.25] City, [0.25..0.50] Planet,
/// [0.50..0.75] StarSystem, [0.75..1.00] Galaxy).
/// </summary>
public static class ZoomProgressCalculator
{
    /// <summary>
    /// Total number of spatial map scales represented on the zoom progress bar.
    /// </summary>
    public const int ScaleCount = 4;

    /// <summary>
    /// Normalized width of each map scale segment in global zoom progress space.
    /// </summary>
    public const float SegmentWidth = 1.0f / ScaleCount;

    /// <summary>
    /// Returns the ordered [0..3] segment index for the supplied <see cref="MapScale"/>
    /// from deepest (<see cref="MapScale.City"/> = 0) to widest (<see cref="MapScale.Galaxy"/> = 3).
    /// </summary>
    public static int GetSegmentIndex(MapScale scale) => scale switch
    {
        MapScale.City => 0,
        MapScale.Planet => 1,
        MapScale.StarSystem => 2,
        MapScale.Galaxy => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(scale), scale, "Unsupported map scale."),
    };

    /// <summary>
    /// Computes logarithmically normalized zoom progress in [0.0, 1.0] within a single scale's
    /// [<paramref name="minOrthoSize"/>, <paramref name="maxOrthoSize"/>] range.
    /// </summary>
    public static float ComputeNormalizedScaleProgress(
        float currentOrthoSize,
        float minOrthoSize,
        float maxOrthoSize)
    {
        if (!float.IsFinite(minOrthoSize) || minOrthoSize <= 0.0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minOrthoSize),
                minOrthoSize,
                "Minimum ortho size must be finite and greater than zero.");
        }

        if (!float.IsFinite(maxOrthoSize) || maxOrthoSize <= minOrthoSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxOrthoSize),
                maxOrthoSize,
                "Maximum ortho size must be finite and greater than minimum ortho size.");
        }

        if (float.IsNaN(currentOrthoSize) || currentOrthoSize <= minOrthoSize)
        {
            return 0.0f;
        }

        if (currentOrthoSize >= maxOrthoSize)
        {
            return 1.0f;
        }

        double minLog = Math.Log(minOrthoSize);
        double maxLog = Math.Log(maxOrthoSize);
        double currentLog = Math.Log(currentOrthoSize);
        double normalized = (currentLog - minLog) / (maxLog - minLog);
        return (float)Math.Clamp(normalized, 0.0, 1.0);
    }

    /// <summary>
    /// Computes global zoom progress in [0.0, 1.0] across all 4 ordered scale segments,
    /// maintaining exact boundary continuity at 0.25, 0.50, and 0.75.
    /// </summary>
    public static float ComputeGlobalZoomProgress(
        MapScale scale,
        float currentOrthoSize,
        float minOrthoSize,
        float maxOrthoSize)
    {
        int segmentIndex = GetSegmentIndex(scale);
        float localProgress = ComputeNormalizedScaleProgress(currentOrthoSize, minOrthoSize, maxOrthoSize);
        return Math.Clamp((segmentIndex + localProgress) * SegmentWidth, 0.0f, 1.0f);
    }
}
