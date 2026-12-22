using Civitas.Application.Presentation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests.Presentation;

[TestFixture]
internal sealed class CameraOrientationMathTests
{
    [TestCase(MapScale.City, 20.0f, 32.0f, 86.0f)]
    [TestCase(MapScale.Planet, 22.0f, 32.0f, 86.0f)]
    [TestCase(MapScale.StarSystem, 24.0f, 32.0f, 88.0f)]
    [TestCase(MapScale.Galaxy, 26.0f, 32.0f, 88.0f)]
    public void GetPitchBoundsReturnsSafeNonClippingBoundsForAllFourScales(
        MapScale scale,
        float expectedMin,
        float expectedDefault,
        float expectedMax)
    {
        CameraPitchBounds bounds = CameraOrientationMath.GetPitchBounds(scale);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(bounds.MinPitchDegrees, Is.EqualTo(expectedMin));
            Assert.That(bounds.DefaultPitchDegrees, Is.EqualTo(expectedDefault));
            Assert.That(bounds.MaxPitchDegrees, Is.EqualTo(expectedMax));
            Assert.That(bounds.MinPitchDegrees, Is.GreaterThan(0.0f));
            Assert.That(bounds.MaxPitchDegrees, Is.LessThan(CameraOrientationMath.TopDownPitchDegrees));
            Assert.That(bounds.DefaultPitchDegrees, Is.InRange(bounds.MinPitchDegrees, bounds.MaxPitchDegrees));
        }
    }

    [Test]
    public void GetPitchBoundsThrowsOnUndefinedScale()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraOrientationMath.GetPitchBounds((MapScale)999));
    }

    [TestCase(MapScale.City)]
    [TestCase(MapScale.Planet)]
    [TestCase(MapScale.StarSystem)]
    [TestCase(MapScale.Galaxy)]
    public void ClampPitchDegreesEnforcesPerScaleLimitsAndHandlesNonFiniteInputs(MapScale scale)
    {
        CameraPitchBounds bounds = CameraOrientationMath.GetPitchBounds(scale);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CameraOrientationMath.ClampPitchDegrees(scale, -45.0f), Is.EqualTo(bounds.MinPitchDegrees));
            Assert.That(CameraOrientationMath.ClampPitchDegrees(scale, 5.0f), Is.EqualTo(bounds.MinPitchDegrees));
            Assert.That(CameraOrientationMath.ClampPitchDegrees(scale, 48.5f), Is.EqualTo(48.5f));
            Assert.That(CameraOrientationMath.ClampPitchDegrees(scale, 90.0f), Is.EqualTo(bounds.MaxPitchDegrees));
            Assert.That(CameraOrientationMath.ClampPitchDegrees(scale, 180.0f), Is.EqualTo(bounds.MaxPitchDegrees));
            Assert.That(CameraOrientationMath.ClampPitchDegrees(scale, float.NaN), Is.EqualTo(bounds.DefaultPitchDegrees));
            Assert.That(CameraOrientationMath.ClampPitchDegrees(scale, float.PositiveInfinity), Is.EqualTo(bounds.DefaultPitchDegrees));
            Assert.That(CameraOrientationMath.ClampPitchDegrees(scale, float.NegativeInfinity), Is.EqualTo(bounds.DefaultPitchDegrees));
        }
    }

    [Test]
    public void NormalizeAnglesWrapCleanlyAndEliminateNegativeZero()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(CameraOrientationMath.NormalizeDegrees(0.0f), Is.Zero);
            Assert.That(float.IsNegative(CameraOrientationMath.NormalizeDegrees(-0.0f)), Is.False);
            Assert.That(CameraOrientationMath.NormalizeDegrees(360.0f), Is.Zero);
            Assert.That(CameraOrientationMath.NormalizeDegrees(-45.0f), Is.EqualTo(315.0f));
            Assert.That(CameraOrientationMath.NormalizeDegrees(725.0f), Is.EqualTo(5.0f));
            Assert.That(CameraOrientationMath.NormalizeDegrees(-725.0f), Is.EqualTo(355.0f));
            Assert.That(CameraOrientationMath.NormalizeDegrees(float.NaN), Is.Zero);
            Assert.That(CameraOrientationMath.NormalizeDegrees(float.PositiveInfinity), Is.Zero);

            Assert.That(CameraOrientationMath.NormalizeSignedDegrees(0.0f), Is.Zero);
            Assert.That(CameraOrientationMath.NormalizeSignedDegrees(180.0f), Is.EqualTo(-180.0f));
            Assert.That(CameraOrientationMath.NormalizeSignedDegrees(-180.0f), Is.EqualTo(-180.0f));
            Assert.That(CameraOrientationMath.NormalizeSignedDegrees(270.0f), Is.EqualTo(-90.0f));
            Assert.That(CameraOrientationMath.NormalizeSignedDegrees(359.5f), Is.EqualTo(-0.5f));
            Assert.That(CameraOrientationMath.NormalizeSignedDegrees(-360.0f), Is.Zero);
        }
    }

    [Test]
    public void ComputeShortestAngleDeltaAlwaysTakesShortestCircularArc()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(CameraOrientationMath.ComputeShortestAngleDeltaDegrees(350.0f, 10.0f), Is.EqualTo(20.0f));
            Assert.That(CameraOrientationMath.ComputeShortestAngleDeltaDegrees(10.0f, 350.0f), Is.EqualTo(-20.0f));
            Assert.That(CameraOrientationMath.ComputeShortestAngleDeltaDegrees(179.0f, -179.0f), Is.EqualTo(2.0f));
            Assert.That(CameraOrientationMath.ComputeShortestAngleDeltaDegrees(-179.0f, 179.0f), Is.EqualTo(-2.0f));
            Assert.That(CameraOrientationMath.ComputeShortestAngleDeltaDegrees(725.0f, 0.0f), Is.EqualTo(-5.0f));
            Assert.That(CameraOrientationMath.ComputeShortestAngleDeltaDegrees(-365.0f, 0.0f), Is.EqualTo(5.0f));
            Assert.That(CameraOrientationMath.ComputeShortestAngleDeltaDegrees(float.NaN, 0.0f), Is.Zero);
            Assert.That(CameraOrientationMath.ComputeShortestAngleDeltaDegrees(0.0f, float.PositiveInfinity), Is.Zero);
        }
    }

    [Test]
    public void ExponentialDampingIsFrameRateIndependentAndSnapsNearTarget()
    {
        const float dampingRate = 10.0f;
        float singleStep = CameraOrientationMath.StepExponentialDamped(20.0f, 60.0f, dampingRate, 0.1f);

        float twoHalfSteps = CameraOrientationMath.StepExponentialDamped(20.0f, 60.0f, dampingRate, 0.05f);
        twoHalfSteps = CameraOrientationMath.StepExponentialDamped(twoHalfSteps, 60.0f, dampingRate, 0.05f);

        float snapped = CameraOrientationMath.StepExponentialDamped(59.99995f, 60.0f, dampingRate, 0.016f);
        float zeroDelta = CameraOrientationMath.StepExponentialDamped(20.0f, 60.0f, dampingRate, 0.0f);
        float nonFiniteTarget = CameraOrientationMath.StepExponentialDamped(25.0f, float.NaN, dampingRate, 0.016f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(singleStep, Is.EqualTo(twoHalfSteps).Within(1e-4f));
            Assert.That(singleStep, Is.InRange(20.0f, 60.0f));
            Assert.That(snapped, Is.EqualTo(60.0f));
            Assert.That(zeroDelta, Is.EqualTo(20.0f));
            Assert.That(nonFiniteTarget, Is.EqualTo(25.0f));
        }
    }

    [Test]
    public void StepExponentialDampedShortestYawCrossesZeroBoundarySmoothly()
    {
        float yaw = 350.0f;
        for (int i = 0; i < 60; i++)
        {
            float next = CameraOrientationMath.StepExponentialDampedShortestYaw(yaw, 10.0f, 10.0f, 1.0f / 60.0f);
            float remaining = MathF.Abs(CameraOrientationMath.ComputeShortestAngleDeltaDegrees(next, 10.0f));
            float prevRemaining = MathF.Abs(CameraOrientationMath.ComputeShortestAngleDeltaDegrees(yaw, 10.0f));
            Assert.That(remaining, Is.LessThanOrEqualTo(prevRemaining + 1e-5f));
            yaw = next;
        }

        Assert.That(CameraOrientationMath.ComputeShortestAngleDeltaDegrees(yaw, 10.0f), Is.Zero.Within(0.05f));
    }

    [Test]
    public void CompassNeedleRadiansAndNorthVectorMatchCameraYawAcrossAllQuadrants()
    {
        (float x0, float y0) = CameraOrientationMath.ComputeCompassNorthVector2D(0.0f);
        (float x90, float y90) = CameraOrientationMath.ComputeCompassNorthVector2D(90.0f);
        (float x180, float y180) = CameraOrientationMath.ComputeCompassNorthVector2D(180.0f);
        (float x270, float y270) = CameraOrientationMath.ComputeCompassNorthVector2D(270.0f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CameraOrientationMath.ComputeCompassNeedleRadians(0.0f), Is.Zero);
            Assert.That(x0, Is.Zero.Within(1e-6f));
            Assert.That(y0, Is.EqualTo(-1.0f).Within(1e-6f));

            Assert.That(CameraOrientationMath.ComputeCompassNeedleRadians(90.0f), Is.EqualTo(MathF.PI * 0.5f).Within(1e-6f));
            Assert.That(x90, Is.EqualTo(1.0f).Within(1e-6f));
            Assert.That(y90, Is.Zero.Within(1e-6f));

            Assert.That(x180, Is.Zero.Within(1e-6f));
            Assert.That(y180, Is.EqualTo(1.0f).Within(1e-6f));

            Assert.That(CameraOrientationMath.ComputeCompassNeedleRadians(270.0f), Is.EqualTo(-MathF.PI * 0.5f).Within(1e-6f));
            Assert.That(x270, Is.EqualTo(-1.0f).Within(1e-6f));
            Assert.That(y270, Is.Zero.Within(1e-6f));
        }

        for (int deg = 0; deg < 360; deg += 15)
        {
            (float nx, float ny) = CameraOrientationMath.ComputeCompassNorthVector2D(deg);
            float length = MathF.Sqrt((nx * nx) + (ny * ny));
            Assert.That(length, Is.EqualTo(1.0f).Within(1e-5f));
        }
    }

    [Test]
    public void AlignmentAndRoundingHelpersHandleWrapBoundaryAndNaN()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(CameraOrientationMath.IsAlignedToNorth(0.0f), Is.True);
            Assert.That(CameraOrientationMath.IsAlignedToNorth(359.7f), Is.True);
            Assert.That(CameraOrientationMath.IsAlignedToNorth(-0.4f), Is.True);
            Assert.That(CameraOrientationMath.IsAlignedToNorth(1.2f), Is.False);
            Assert.That(CameraOrientationMath.IsAlignedToNorth(180.0f), Is.False);
            Assert.That(CameraOrientationMath.IsAlignedToNorth(float.NaN), Is.False);

            Assert.That(CameraOrientationMath.RoundCompassHeadingDegrees(359.8f), Is.Zero);
            Assert.That(CameraOrientationMath.RoundCompassHeadingDegrees(-0.2f), Is.Zero);
            Assert.That(CameraOrientationMath.RoundCompassHeadingDegrees(0.2f), Is.Zero);
            Assert.That(CameraOrientationMath.RoundCompassHeadingDegrees(90.0f), Is.EqualTo(270));
            Assert.That(CameraOrientationMath.RoundCompassHeadingDegrees(-90.0f), Is.EqualTo(90));
            Assert.That(CameraOrientationMath.RoundCompassHeadingDegrees(180.0f), Is.EqualTo(180));
            Assert.That(CameraOrientationMath.RoundCompassHeadingDegrees(184.6f), Is.EqualTo(175));
            Assert.That(CameraOrientationMath.RoundCompassHeadingDegrees(float.NaN), Is.Zero);

            Assert.That(CameraOrientationMath.RoundPitchDegrees(32.4f), Is.EqualTo(32));
            Assert.That(CameraOrientationMath.RoundPitchDegrees(95.0f), Is.EqualTo(90));
            Assert.That(CameraOrientationMath.RoundPitchDegrees(-5.0f), Is.Zero);
            Assert.That(CameraOrientationMath.RoundPitchDegrees(float.NaN), Is.EqualTo(32));
        }
    }

    [Test]
    public void SwitchingFrom2DTo3DWhileNavigationIsLockedPreservesIntendedTargetPitch()
    {
        const float blendSpeed = 10.0f;
        const float dt = 1.0f / 60.0f;

        // Start in 3D with a non-default tilt, then switch to 2D top-down (90°).
        CameraPitchState state = CameraPitchState.Default
            .AdjustTargetPitch(MapScale.Planet, 10.0f)
            .WithViewMode(CameraViewMode.TopDown2D, MapScale.Planet, immediate: true);

        Assert.That(state.Target3DPitchDegrees, Is.EqualTo(42.0f));
        Assert.That(state.CurrentPitchDegrees, Is.EqualTo(CameraOrientationMath.TopDownPitchDegrees));

        // Open pause menu (locks navigation), then change setting from 2D -> 3D (immediate: false).
        state = state.WithNavigationLocked(true)
            .WithViewMode(CameraViewMode.Isometric25D, MapScale.Planet, immediate: false);

        for (int i = 0; i < 10; i++)
        {
            state = state.Step(MapScale.Planet, blendSpeed, dt);
        }

        // Stored target pitch must NOT be overwritten by the near-top-down pitch while locked.
        Assert.That(state.Target3DPitchDegrees, Is.EqualTo(42.0f));
        Assert.That(state.CurrentPitchDegrees, Is.LessThan(CameraOrientationMath.GetPitchBounds(MapScale.Planet).MaxPitchDegrees));

        // Unlock navigation and let the transition settle to the intended 3D pitch.
        state = state.WithNavigationLocked(false);
        for (int i = 0; i < 120; i++)
        {
            state = state.Step(MapScale.Planet, blendSpeed, dt);
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(state.Target3DPitchDegrees, Is.EqualTo(42.0f));
            Assert.That(state.CurrentPitchDegrees, Is.EqualTo(42.0f).Within(0.05f));
        }
    }

    [Test]
    public void LockingNavigationDuringInProgress2DTo3DTransitionDoesNotFreezePitchMidway()
    {
        const float blendSpeed = 10.0f;
        const float dt = 1.0f / 60.0f;

        CameraPitchState state = CameraPitchState.Default
            .WithViewMode(CameraViewMode.TopDown2D, MapScale.Planet, immediate: true)
            .ToggleViewMode();

        // Advance only partially through the 90° -> 32° transition.
        for (int i = 0; i < 3; i++)
        {
            state = state.Step(MapScale.Planet, blendSpeed, dt);
        }

        float midTransitionPitch = state.CurrentPitchDegrees;
        Assert.That(midTransitionPitch, Is.InRange(45.0f, 85.0f));

        // Enter navigation lock mid-transition (e.g. opening ledger or pause menu) and ignore locked tilt input.
        state = state.WithNavigationLocked(true)
            .AdjustTargetPitch(MapScale.Planet, 25.0f);

        for (int i = 0; i < 15; i++)
        {
            state = state.Step(MapScale.Planet, blendSpeed, dt);
        }

        Assert.That(state.Target3DPitchDegrees, Is.EqualTo(CameraOrientationMath.DefaultIsometricPitchDegrees));
        Assert.That(state.CurrentPitchDegrees, Is.LessThan(midTransitionPitch));

        state = state.WithNavigationLocked(false);
        for (int i = 0; i < 120; i++)
        {
            state = state.Step(MapScale.Planet, blendSpeed, dt);
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(state.Target3DPitchDegrees, Is.EqualTo(CameraOrientationMath.DefaultIsometricPitchDegrees));
            Assert.That(state.CurrentPitchDegrees, Is.EqualTo(CameraOrientationMath.DefaultIsometricPitchDegrees).Within(0.05f));
        }
    }
}
