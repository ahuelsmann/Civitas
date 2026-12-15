using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Pure, engine-free calculator computing orthographic camera horizontal ground-plane footprints,
/// guaranteed cylindrical East-West wrap coverage, and safe maximum planet zoom-out bounds so
/// rotated or ultrawide cameras never expose an empty gap or fog leak near the wrap seam.
/// </summary>
public static class PlanetWrapCoverageCalculator
{
    /// <summary>
    /// Default world-unit safety margin reserved for 3D terrain elevation/cloud-deck parallax
    /// (<c>Δy · cot(pitch)</c>) and hex-corner boundary rounding near the wrap seam.
    /// </summary>
    public const float DefaultSafetyMarginUnits = 5.0f;

    private const double Sqrt3 = 1.7320508075688772;
    private const double MinSinPitch = 1e-4;

    /// <summary>
    /// Returns the shared East-West wrap column margin on each side of canonical map columns
    /// (one full wrap period when <see cref="HexMapDimensions.WrapsEastWest"/> is enabled, <c>0</c> otherwise).
    /// </summary>
    public static int ComputeEffectiveWrapMarginCols(HexMapDimensions dimensions)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        return dimensions.WrapsEastWest ? dimensions.Width : 0;
    }

    /// <summary>
    /// Computes the exact horizontal (world X) half-span visible on the target XZ plane
    /// for an orthographic camera with vertical <paramref name="orthoSize"/>, viewport
    /// <paramref name="aspectRatio"/>, <paramref name="yawRadians"/>, and <paramref name="pitchRadians"/>.
    /// </summary>
    public static float ComputeHorizontalVisibleHalfSpan(
        float orthoSize,
        float aspectRatio,
        float yawRadians,
        float pitchRadians)
    {
        ValidateFinitePositive(orthoSize, nameof(orthoSize), "Ortho size must be finite and greater than zero.");
        ValidateFinitePositive(aspectRatio, nameof(aspectRatio), "Aspect ratio must be finite and greater than zero.");
        if (!float.IsFinite(yawRadians))
        {
            throw new ArgumentOutOfRangeException(nameof(yawRadians), yawRadians, "Yaw angle must be finite.");
        }

        double sinPitch = ValidateAndGetAbsSinPitch(pitchRadians);
        double halfWidth = 0.5 * orthoSize * aspectRatio;
        double halfProjectedDepth = (0.5 * orthoSize) / sinPitch;
        double halfSpan = (halfWidth * Math.Abs(Math.Cos(yawRadians))) +
                          (halfProjectedDepth * Math.Abs(Math.Sin(yawRadians)));
        return (float)halfSpan;
    }

    /// <summary>
    /// Computes the exact worst-case horizontal (world X) visible half-span across all yaw angles
    /// <c>[0, 2π)</c>: <c>(orthoSize / 2) * sqrt(aspectRatio² + 1 / sin²(pitchRadians))</c>.
    /// </summary>
    public static float ComputeWorstCaseHorizontalVisibleHalfSpan(
        float orthoSize,
        float aspectRatio,
        float pitchRadians)
    {
        ValidateFinitePositive(orthoSize, nameof(orthoSize), "Ortho size must be finite and greater than zero.");
        ValidateFinitePositive(aspectRatio, nameof(aspectRatio), "Aspect ratio must be finite and greater than zero.");
        double sinPitch = ValidateAndGetAbsSinPitch(pitchRadians);
        double factor = ComputeWorstCaseHalfSpanPerOrtho(aspectRatio, sinPitch);
        return (float)(orthoSize * factor);
    }

    /// <summary>
    /// Computes the guaranteed horizontal world-space coverage radius available on both the West
    /// and East sides of any wrapped planet camera target in <c>[minTargetX, maxTargetX)</c>.
    /// </summary>
    public static float ComputeGuaranteedHorizontalWrapCoverage(
        HexMapDimensions dimensions,
        float hexRadius,
        int wrapMarginCols)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ValidateFinitePositive(hexRadius, nameof(hexRadius), "Hex radius must be finite and greater than zero.");
        ArgumentOutOfRangeException.ThrowIfNegative(wrapMarginCols);

        if (!dimensions.WrapsEastWest || wrapMarginCols == 0)
        {
            return 0.0f;
        }

        int effectiveMargin = Math.Min(dimensions.Width, wrapMarginCols);
        double colSpacing = Sqrt3 * hexRadius;
        double lastRowParityShift = ((dimensions.Height - 1) & 1) == 1 ? 0.5 : 0.0;
        double centerX = 0.5 * (dimensions.Width - 1 + lastRowParityShift) * colSpacing;
        double periodX = dimensions.Width * colSpacing;

        double minTargetX = centerX - (0.5 * periodX);
        double maxTargetX = centerX + (0.5 * periodX);
        double renderedMinX = -effectiveMargin * colSpacing;
        double renderedMaxX = (dimensions.Width + effectiveMargin - 0.5) * colSpacing;

        double westCoverage = minTargetX - renderedMinX;
        double eastCoverage = renderedMaxX - maxTargetX;
        return (float)Math.Max(0.0, Math.Min(westCoverage, eastCoverage));
    }

    /// <summary>
    /// Computes the maximum safe planet orthographic size bounded by <paramref name="requestedMaxOrthoSize"/>
    /// such that <c>wrapCoverage &gt;= worstCaseVisibleHalfSpan + safetyMarginUnits</c> holds for all
    /// yaw angles at <paramref name="aspectRatio"/> and <paramref name="worstCasePitchRadians"/>.
    /// </summary>
    public static float ComputeMaxSafePlanetOrthoSize(
        HexMapDimensions dimensions,
        float hexRadius,
        int wrapMarginCols,
        float aspectRatio,
        float worstCasePitchRadians,
        float requestedMaxOrthoSize,
        float minOrthoSize,
        float safetyMarginUnits = DefaultSafetyMarginUnits)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ValidateFinitePositive(hexRadius, nameof(hexRadius), "Hex radius must be finite and greater than zero.");
        ArgumentOutOfRangeException.ThrowIfNegative(wrapMarginCols);
        ValidateFinitePositive(aspectRatio, nameof(aspectRatio), "Aspect ratio must be finite and greater than zero.");
        ValidateFinitePositive(requestedMaxOrthoSize, nameof(requestedMaxOrthoSize), "Requested max ortho size must be finite and greater than zero.");
        ValidateFinitePositive(minOrthoSize, nameof(minOrthoSize), "Minimum ortho size must be finite and greater than zero.");
        if (minOrthoSize > requestedMaxOrthoSize)
        {
            throw new ArgumentOutOfRangeException(nameof(minOrthoSize), minOrthoSize, "Minimum ortho size cannot exceed requested max ortho size.");
        }

        if (!float.IsFinite(safetyMarginUnits) || safetyMarginUnits < 0.0f)
        {
            throw new ArgumentOutOfRangeException(nameof(safetyMarginUnits), safetyMarginUnits, "Safety margin must be finite and non-negative.");
        }

        double sinPitch = ValidateAndGetAbsSinPitch(worstCasePitchRadians);
        if (!dimensions.WrapsEastWest)
        {
            return requestedMaxOrthoSize;
        }

        double wrapCoverage = ComputeGuaranteedHorizontalWrapCoverage(dimensions, hexRadius, wrapMarginCols);
        double availableCoverage = Math.Max(0.0, wrapCoverage - safetyMarginUnits);
        double halfSpanPerOrtho = ComputeWorstCaseHalfSpanPerOrtho(aspectRatio, sinPitch);
        double rawMaxOrtho = availableCoverage / halfSpanPerOrtho;

        // Round down conservatively to 0.001 units so float arithmetic never exceeds availableCoverage.
        float safeMaxOrtho = MathF.Floor((float)(rawMaxOrtho * 1000.0)) * 0.001f;
        return Math.Clamp(Math.Min(requestedMaxOrthoSize, safeMaxOrtho), minOrthoSize, requestedMaxOrthoSize);
    }

    /// <summary>
    /// Computes the planet-to-star-system scroll-out break target ortho size proportional to
    /// <paramref name="effectiveMaxOrthoSize"/> so zooming out from any planet transitions smoothly.
    /// </summary>
    public static float ComputePlanetToStarSystemExitOrthoSize(
        float effectiveMaxOrthoSize,
        float baseMaxOrthoSize,
        float baseExitMaxOrthoSize)
    {
        ValidateFinitePositive(effectiveMaxOrthoSize, nameof(effectiveMaxOrthoSize), "Effective max ortho size must be finite and positive.");
        ValidateFinitePositive(baseMaxOrthoSize, nameof(baseMaxOrthoSize), "Base max ortho size must be finite and positive.");
        ValidateFinitePositive(baseExitMaxOrthoSize, nameof(baseExitMaxOrthoSize), "Base exit ortho size must be finite and positive.");

        if (baseExitMaxOrthoSize <= baseMaxOrthoSize)
        {
            throw new ArgumentOutOfRangeException(nameof(baseExitMaxOrthoSize), baseExitMaxOrthoSize, "Exit ortho size must exceed base max ortho size.");
        }

        float ratio = baseExitMaxOrthoSize / baseMaxOrthoSize;
        return effectiveMaxOrthoSize * ratio;
    }

    /// <summary>
    /// Computes the star-system-to-planet landing ortho size guaranteed to remain strictly below
    /// <paramref name="effectiveMaxOrthoSize"/> so zooming into compact planets never bounces back out.
    /// </summary>
    public static float ComputeStarSystemToPlanetLandingOrthoSize(
        float effectiveMaxOrthoSize,
        float baseMaxOrthoSize,
        float baseLandingOrthoSize,
        float minOrthoSize)
    {
        ValidateFinitePositive(effectiveMaxOrthoSize, nameof(effectiveMaxOrthoSize), "Effective max ortho size must be finite and positive.");
        ValidateFinitePositive(baseMaxOrthoSize, nameof(baseMaxOrthoSize), "Base max ortho size must be finite and positive.");
        ValidateFinitePositive(baseLandingOrthoSize, nameof(baseLandingOrthoSize), "Base landing ortho size must be finite and positive.");
        ValidateFinitePositive(minOrthoSize, nameof(minOrthoSize), "Minimum ortho size must be finite and positive.");

        float ratio = Math.Clamp(baseLandingOrthoSize / baseMaxOrthoSize, 0.1f, 0.95f);
        float scaledLanding = effectiveMaxOrthoSize * ratio;
        return Math.Clamp(MathF.Min(baseLandingOrthoSize, scaledLanding), minOrthoSize, effectiveMaxOrthoSize);
    }

    private static double ComputeWorstCaseHalfSpanPerOrtho(float aspectRatio, double sinPitch) =>
        0.5 * Math.Sqrt(((double)aspectRatio * aspectRatio) + (1.0 / (sinPitch * sinPitch)));

    private static double ValidateAndGetAbsSinPitch(float pitchRadians)
    {
        if (!float.IsFinite(pitchRadians))
        {
            throw new ArgumentOutOfRangeException(nameof(pitchRadians), pitchRadians, "Pitch angle must be finite.");
        }

        double sinPitch = Math.Abs(Math.Sin(pitchRadians));
        if (sinPitch < MinSinPitch)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pitchRadians),
                pitchRadians,
                "Pitch angle cannot be parallel to the ground plane.");
        }

        return sinPitch;
    }

    private static void ValidateFinitePositive(float value, string paramName, string message)
    {
        if (!float.IsFinite(value) || value <= 0.0f)
        {
            throw new ArgumentOutOfRangeException(paramName, value, message);
        }
    }
}
