using Civitas.Application.Presentation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests.Presentation;

[TestFixture]
internal sealed class PlanetWrapCoverageCalculatorTests
{
    private const float PlanetHexRadius = 1.0f;
    private const float PlanetMinOrtho = 3.0f;
    private const float PlanetBaseMaxOrtho = 192.0f;
    private const float PlanetBaseExitOrtho = 208.0f;
    private const float PlanetBaseLandingOrtho = 172.0f;
    private const float IsometricPitchDegrees = 32.0f;
    private const float TopDownPitchDegrees = 90.0f;

    [Test]
    public void HorizontalVisibleHalfSpanReachesExactWorstCaseNear47DegreesOn16By9Isometric()
    {
        float pitchRad = DegreesToRadians(IsometricPitchDegrees);
        const float aspect16By9 = 16.0f / 9.0f;
        const float issue55Ortho = 158.0f;

        float yaw0HalfSpan = PlanetWrapCoverageCalculator.ComputeHorizontalVisibleHalfSpan(
            issue55Ortho,
            aspect16By9,
            0.0f,
            pitchRad);
        float yaw45HalfSpan = PlanetWrapCoverageCalculator.ComputeHorizontalVisibleHalfSpan(
            issue55Ortho,
            aspect16By9,
            DegreesToRadians(45.0f),
            pitchRad);
        float yaw47HalfSpan = PlanetWrapCoverageCalculator.ComputeHorizontalVisibleHalfSpan(
            issue55Ortho,
            aspect16By9,
            DegreesToRadians(47.0f),
            pitchRad);
        float worstCaseHalfSpan = PlanetWrapCoverageCalculator.ComputeWorstCaseHorizontalVisibleHalfSpan(
            issue55Ortho,
            aspect16By9,
            pitchRad);

        // Matches issue #55 observation: at 158 ortho and ~47° yaw on 16:9, horizontal half-span is ~204.8 units.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(yaw0HalfSpan, Is.EqualTo(issue55Ortho * aspect16By9 * 0.5f).Within(1e-3f));
            Assert.That(yaw45HalfSpan, Is.GreaterThan(yaw0HalfSpan));
            Assert.That(yaw47HalfSpan, Is.InRange(204.5f, 205.0f));
            Assert.That(worstCaseHalfSpan, Is.GreaterThanOrEqualTo(yaw47HalfSpan - 1e-4f));
            Assert.That(worstCaseHalfSpan, Is.EqualTo(204.815f).Within(0.05f));
        }

        // Full 360° yaw sweep at 0.5° resolution must never exceed analytical worst-case half-span.
        float maxSampled = 0.0f;
        for (int halfDeg = 0; halfDeg <= 720; halfDeg++)
        {
            float yawRad = DegreesToRadians(halfDeg * 0.5f);
            float span = PlanetWrapCoverageCalculator.ComputeHorizontalVisibleHalfSpan(
                PlanetBaseMaxOrtho,
                aspect16By9,
                yawRad,
                pitchRad);
            maxSampled = MathF.Max(maxSampled, span);
        }

        float worst192 = PlanetWrapCoverageCalculator.ComputeWorstCaseHorizontalVisibleHalfSpan(
            PlanetBaseMaxOrtho,
            aspect16By9,
            pitchRad);
        Assert.That(maxSampled, Is.LessThanOrEqualTo(worst192 + 1e-4f));
        Assert.That(maxSampled, Is.EqualTo(worst192).Within(0.02f));
    }

    [Test]
    public void EffectiveWrapMarginColsAnd16By9EarthMaxOrthoPreserveFull192Overview()
    {
        var earth256x128 = new HexMapDimensions(256, 128, wrapsEastWest: true);
        var earth160x128 = new HexMapDimensions(160, 128, wrapsEastWest: true);
        var earth160x96 = new HexMapDimensions(160, 96, wrapsEastWest: true);
        var compact48x32 = new HexMapDimensions(48, 32, wrapsEastWest: true);
        var flatCity = new HexMapDimensions(32, 24, wrapsEastWest: false);

        int margin256 = PlanetWrapCoverageCalculator.ComputeEffectiveWrapMarginCols(earth256x128);
        int margin160 = PlanetWrapCoverageCalculator.ComputeEffectiveWrapMarginCols(earth160x128);
        int margin96 = PlanetWrapCoverageCalculator.ComputeEffectiveWrapMarginCols(earth160x96);
        int margin48 = PlanetWrapCoverageCalculator.ComputeEffectiveWrapMarginCols(compact48x32);
        int marginFlat = PlanetWrapCoverageCalculator.ComputeEffectiveWrapMarginCols(flatCity);

        float pitchRad = DegreesToRadians(IsometricPitchDegrees);
        float maxOrtho16By9 = PlanetWrapCoverageCalculator.ComputeMaxSafePlanetOrthoSize(
            earth256x128,
            PlanetHexRadius,
            margin256,
            16.0f / 9.0f,
            pitchRad,
            PlanetBaseMaxOrtho,
            PlanetMinOrtho);

        float exitOrtho16By9 = PlanetWrapCoverageCalculator.ComputePlanetToStarSystemExitOrthoSize(
            maxOrtho16By9,
            PlanetBaseMaxOrtho,
            PlanetBaseExitOrtho);
        float landingOrtho16By9 = PlanetWrapCoverageCalculator.ComputeStarSystemToPlanetLandingOrthoSize(
            maxOrtho16By9,
            PlanetBaseMaxOrtho,
            PlanetBaseLandingOrtho,
            PlanetMinOrtho);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(margin256, Is.EqualTo(256));
            Assert.That(margin160, Is.EqualTo(160));
            Assert.That(margin96, Is.EqualTo(160));
            Assert.That(margin48, Is.EqualTo(48));
            Assert.That(marginFlat, Is.Zero);
            Assert.That(maxOrtho16By9, Is.EqualTo(PlanetBaseMaxOrtho));
            Assert.That(exitOrtho16By9, Is.EqualTo(PlanetBaseExitOrtho).Within(1e-3f));
            Assert.That(landingOrtho16By9, Is.EqualTo(PlanetBaseLandingOrtho).Within(1e-3f));
        }
    }

    [Test]
    public void MaxZoomOutAndAllYawAnglesNeverLeaveWrapSeamGapAcrossCompactFullAndUltrawideScreens()
    {
        HexMapDimensions[] planets =
        [
            new(24, 16, wrapsEastWest: true),
            new(48, 32, wrapsEastWest: true),
            new(48, 33, wrapsEastWest: true),
            new(96, 48, wrapsEastWest: true),
            new(160, 96, wrapsEastWest: true),
            new(160, 128, wrapsEastWest: true),
            new(256, 128, wrapsEastWest: true),
            new(320, 160, wrapsEastWest: true),
        ];

        float[] aspectRatios =
        [
            16.0f / 10.0f,
            16.0f / 9.0f,
            21.0f / 9.0f,
            3440.0f / 1440.0f,
            32.0f / 9.0f,
        ];

        float isoPitchRad = DegreesToRadians(IsometricPitchDegrees);
        float topDownPitchRad = DegreesToRadians(TopDownPitchDegrees);

        foreach (HexMapDimensions dims in planets)
        {
            int wrapMarginCols = PlanetWrapCoverageCalculator.ComputeEffectiveWrapMarginCols(dims);
            float guaranteedCoverage = PlanetWrapCoverageCalculator.ComputeGuaranteedHorizontalWrapCoverage(
                dims,
                PlanetHexRadius,
                wrapMarginCols);

            float colSpacing = MathF.Sqrt(3.0f) * PlanetHexRadius;
            (float centerX, _) = ScaleFocusCalculator.GetMapCenterXZ(dims, PlanetHexRadius);
            float periodX = dims.Width * colSpacing;
            float minTargetX = centerX - (0.5f * periodX);
            float maxTargetX = centerX + (0.5f * periodX);
            float renderedMinX = -wrapMarginCols * colSpacing;
            float renderedMaxX = (dims.Width + wrapMarginCols - 0.5f) * colSpacing;

            foreach (float aspect in aspectRatios)
            {
                float maxSafeOrtho = PlanetWrapCoverageCalculator.ComputeMaxSafePlanetOrthoSize(
                    dims,
                    PlanetHexRadius,
                    wrapMarginCols,
                    aspect,
                    isoPitchRad,
                    PlanetBaseMaxOrtho,
                    PlanetMinOrtho);

                float worstIsoSpan = PlanetWrapCoverageCalculator.ComputeWorstCaseHorizontalVisibleHalfSpan(
                    maxSafeOrtho,
                    aspect,
                    isoPitchRad);
                float worst2DSpan = PlanetWrapCoverageCalculator.ComputeWorstCaseHorizontalVisibleHalfSpan(
                    maxSafeOrtho,
                    aspect,
                    topDownPitchRad);

                float landingOrtho = PlanetWrapCoverageCalculator.ComputeStarSystemToPlanetLandingOrthoSize(
                    maxSafeOrtho,
                    PlanetBaseMaxOrtho,
                    PlanetBaseLandingOrtho,
                    PlanetMinOrtho);
                float exitOrtho = PlanetWrapCoverageCalculator.ComputePlanetToStarSystemExitOrthoSize(
                    maxSafeOrtho,
                    PlanetBaseMaxOrtho,
                    PlanetBaseExitOrtho);

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(
                        guaranteedCoverage,
                        Is.GreaterThanOrEqualTo(worstIsoSpan + PlanetWrapCoverageCalculator.DefaultSafetyMarginUnits),
                        $"Dims {dims.Width}x{dims.Height}, aspect {aspect:F3}");
                    Assert.That(
                        guaranteedCoverage,
                        Is.GreaterThanOrEqualTo(worst2DSpan + PlanetWrapCoverageCalculator.DefaultSafetyMarginUnits),
                        $"2D pitch Dims {dims.Width}x{dims.Height}, aspect {aspect:F3}");
                    Assert.That(landingOrtho, Is.LessThan(maxSafeOrtho));
                    Assert.That(exitOrtho, Is.GreaterThan(maxSafeOrtho));

                    // Verify ZoomProgressCalculator continuity at Planet max zoom-out boundary.
                    float progressAtMax = ZoomProgressCalculator.ComputeGlobalZoomProgress(
                        MapScale.Planet,
                        maxSafeOrtho,
                        2.9f,
                        maxSafeOrtho);
                    Assert.That(progressAtMax, Is.EqualTo(0.50f).Within(1e-5f));
                }

                // Sweep yaw 0°..360° including 45° and 47° at both West and East wrap seam boundaries.
                for (int deg = 0; deg <= 360; deg += 5)
                {
                    float yawRad = DegreesToRadians(deg);
                    float span = PlanetWrapCoverageCalculator.ComputeHorizontalVisibleHalfSpan(
                        maxSafeOrtho,
                        aspect,
                        yawRad,
                        isoPitchRad);

                    Assert.That(
                        minTargetX - span - PlanetWrapCoverageCalculator.DefaultSafetyMarginUnits,
                        Is.GreaterThanOrEqualTo(renderedMinX - 1e-3f),
                        $"West seam gap on {dims.Width}x{dims.Height} aspect {aspect:F3} yaw {deg}°");
                    Assert.That(
                        maxTargetX + span + PlanetWrapCoverageCalculator.DefaultSafetyMarginUnits,
                        Is.LessThanOrEqualTo(renderedMaxX + 1e-3f),
                        $"East seam gap on {dims.Width}x{dims.Height} aspect {aspect:F3} yaw {deg}°");
                }

                foreach (float criticalDeg in new[] { 45.0f, 47.0f, 133.0f, 227.0f, 313.0f })
                {
                    float span = PlanetWrapCoverageCalculator.ComputeHorizontalVisibleHalfSpan(
                        maxSafeOrtho,
                        aspect,
                        DegreesToRadians(criticalDeg),
                        isoPitchRad);
                    Assert.That(
                        span + PlanetWrapCoverageCalculator.DefaultSafetyMarginUnits,
                        Is.LessThanOrEqualTo(guaranteedCoverage + 1e-3f),
                        $"Critical yaw {criticalDeg}° on {dims.Width}x{dims.Height} aspect {aspect:F3}");
                }
            }
        }
    }

    [Test]
    public void NonWrappingMapAndInvalidArgumentsAreHandledCleanly()
    {
        var nonWrapping = new HexMapDimensions(48, 32, wrapsEastWest: false);
        float pitchRad = DegreesToRadians(IsometricPitchDegrees);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(PlanetWrapCoverageCalculator.ComputeEffectiveWrapMarginCols(nonWrapping), Is.Zero);
            Assert.That(PlanetWrapCoverageCalculator.ComputeGuaranteedHorizontalWrapCoverage(nonWrapping, 1.0f, 10), Is.Zero);
            Assert.That(
                PlanetWrapCoverageCalculator.ComputeMaxSafePlanetOrthoSize(
                    nonWrapping,
                    1.0f,
                    0,
                    16.0f / 9.0f,
                    pitchRad,
                    192.0f,
                    3.0f),
                Is.EqualTo(192.0f));

            Assert.Throws<ArgumentNullException>(() => PlanetWrapCoverageCalculator.ComputeEffectiveWrapMarginCols(null!));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PlanetWrapCoverageCalculator.ComputeHorizontalVisibleHalfSpan(0.0f, 1.77f, 0.0f, pitchRad));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PlanetWrapCoverageCalculator.ComputeHorizontalVisibleHalfSpan(100.0f, -1.0f, 0.0f, pitchRad));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PlanetWrapCoverageCalculator.ComputeHorizontalVisibleHalfSpan(100.0f, 1.77f, float.NaN, pitchRad));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PlanetWrapCoverageCalculator.ComputeHorizontalVisibleHalfSpan(100.0f, 1.77f, 0.0f, 0.0f));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PlanetWrapCoverageCalculator.ComputeWorstCaseHorizontalVisibleHalfSpan(100.0f, 1.77f, float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PlanetWrapCoverageCalculator.ComputeMaxSafePlanetOrthoSize(
                    nonWrapping,
                    1.0f,
                    0,
                    1.77f,
                    pitchRad,
                    10.0f,
                    20.0f));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PlanetWrapCoverageCalculator.ComputePlanetToStarSystemExitOrthoSize(100.0f, 192.0f, 192.0f));
        }
    }

    private static float DegreesToRadians(float degrees) => degrees * (MathF.PI / 180.0f);
}
