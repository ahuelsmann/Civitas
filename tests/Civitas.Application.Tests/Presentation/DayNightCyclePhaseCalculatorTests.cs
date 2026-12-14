using Civitas.Application.Presentation;
using Civitas.Application.Settings;
using NUnit.Framework;

namespace Civitas.Application.Tests.Presentation;

[TestFixture]
internal sealed class DayNightCyclePhaseCalculatorTests
{
    [Test]
    public void DefaultCycleDurationsSumTo85SecondsAndMapExactPhaseBoundaries()
    {
        DayNightCycleDurations defaults = DayNightCycleDurations.Default;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(defaults.DaySeconds, Is.EqualTo(60.0f));
            Assert.That(defaults.DuskSeconds, Is.EqualTo(5.0f));
            Assert.That(defaults.NightSeconds, Is.EqualTo(15.0f));
            Assert.That(defaults.DawnSeconds, Is.EqualTo(5.0f));
            Assert.That(defaults.TotalSeconds, Is.EqualTo(85.0f));
        }

        DayNightCycleState dayStart = DayNightCyclePhaseCalculator.Evaluate(0.0, defaults);
        DayNightCycleState dayMid = DayNightCyclePhaseCalculator.Evaluate(30.0, defaults);
        DayNightCycleState dayEnd = DayNightCyclePhaseCalculator.Evaluate(59.99, defaults);
        DayNightCycleState duskStart = DayNightCyclePhaseCalculator.Evaluate(60.0, defaults);
        DayNightCycleState duskMid = DayNightCyclePhaseCalculator.Evaluate(62.5, defaults);
        DayNightCycleState nightStart = DayNightCyclePhaseCalculator.Evaluate(65.0, defaults);
        DayNightCycleState nightMid = DayNightCyclePhaseCalculator.Evaluate(72.5, defaults);
        DayNightCycleState dawnStart = DayNightCyclePhaseCalculator.Evaluate(80.0, defaults);
        DayNightCycleState dawnMid = DayNightCyclePhaseCalculator.Evaluate(82.5, defaults);
        DayNightCycleState wrappedDay = DayNightCyclePhaseCalculator.Evaluate(85.0, defaults);
        DayNightCycleState negativeWrap = DayNightCyclePhaseCalculator.Evaluate(-5.0, defaults);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(dayStart.ActivePhase, Is.EqualTo(DayNightPhase.Day));
            Assert.That(dayStart.PhaseProgress, Is.EqualTo(0.0f).Within(1e-5f));
            Assert.That(dayMid.ActivePhase, Is.EqualTo(DayNightPhase.Day));
            Assert.That(dayMid.PhaseProgress, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(dayMid.SunElevation, Is.EqualTo(1.0f).Within(1e-5f));
            Assert.That(dayMid.SolarTime, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(dayMid.NightIntensity, Is.EqualTo(0.0f));
            Assert.That(dayMid.CloudSunTintFactor, Is.EqualTo(1.0f));
            Assert.That(dayEnd.ActivePhase, Is.EqualTo(DayNightPhase.Day));

            Assert.That(duskStart.ActivePhase, Is.EqualTo(DayNightPhase.Dusk));
            Assert.That(duskStart.PhaseProgress, Is.EqualTo(0.0f).Within(1e-5f));
            Assert.That(duskMid.ActivePhase, Is.EqualTo(DayNightPhase.Dusk));
            Assert.That(duskMid.DuskWeight, Is.EqualTo(1.0f).Within(1e-5f));
            Assert.That(duskMid.WarmTintFactor, Is.EqualTo(1.0f).Within(1e-5f));

            Assert.That(nightStart.ActivePhase, Is.EqualTo(DayNightPhase.Night));
            Assert.That(nightStart.PhaseProgress, Is.EqualTo(0.0f).Within(1e-5f));
            Assert.That(nightMid.ActivePhase, Is.EqualTo(DayNightPhase.Night));
            Assert.That(nightMid.NightWeight, Is.EqualTo(1.0f));
            Assert.That(nightMid.NightIntensity, Is.EqualTo(1.0f));
            Assert.That(nightMid.SunElevation, Is.EqualTo(0.0f));
            Assert.That(nightMid.CloudSunTintFactor, Is.EqualTo(0.0f));
            Assert.That(nightMid.SolarTime, Is.EqualTo(0.0f).Within(1e-5f));

            Assert.That(dawnStart.ActivePhase, Is.EqualTo(DayNightPhase.Dawn));
            Assert.That(dawnStart.PhaseProgress, Is.EqualTo(0.0f).Within(1e-5f));
            Assert.That(dawnMid.ActivePhase, Is.EqualTo(DayNightPhase.Dawn));
            Assert.That(dawnMid.DawnWeight, Is.EqualTo(1.0f).Within(1e-5f));
            Assert.That(dawnMid.WarmTintFactor, Is.EqualTo(1.0f).Within(1e-5f));

            Assert.That(wrappedDay.ActivePhase, Is.EqualTo(DayNightPhase.Day));
            Assert.That(wrappedDay.ElapsedCycleSeconds, Is.EqualTo(0.0f).Within(1e-5f));
            Assert.That(negativeWrap.ActivePhase, Is.EqualTo(DayNightPhase.Dawn));
            Assert.That(negativeWrap.ElapsedCycleSeconds, Is.EqualTo(80.0f).Within(1e-4f));
        }
    }

    [Test]
    public void EvaluateSupportsCustomDurationsAndClampsInvalidInputsSafely()
    {
        var custom = new DayNightCycleDurations(10.0f, 4.0f, 20.0f, 6.0f);

        DayNightCycleState inDusk = DayNightCyclePhaseCalculator.Evaluate(12.0, custom);
        DayNightCycleState inNight = DayNightCyclePhaseCalculator.Evaluate(24.0, custom);
        DayNightCycleState inDawn = DayNightCyclePhaseCalculator.Evaluate(37.0, custom);
        DayNightCycleState multiCycleWrap = DayNightCyclePhaseCalculator.Evaluate(92.0, custom);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(inDusk.TotalCycleSeconds, Is.EqualTo(40.0f));
            Assert.That(inDusk.ActivePhase, Is.EqualTo(DayNightPhase.Dusk));
            Assert.That(inDusk.PhaseProgress, Is.EqualTo(0.5f).Within(1e-5f));

            Assert.That(inNight.ActivePhase, Is.EqualTo(DayNightPhase.Night));
            Assert.That(inNight.PhaseProgress, Is.EqualTo(0.5f).Within(1e-5f));

            Assert.That(inDawn.ActivePhase, Is.EqualTo(DayNightPhase.Dawn));
            Assert.That(inDawn.PhaseProgress, Is.EqualTo(0.5f).Within(1e-5f));

            Assert.That(multiCycleWrap.ActivePhase, Is.EqualTo(DayNightPhase.Dusk));
            Assert.That(multiCycleWrap.ElapsedCycleSeconds, Is.EqualTo(12.0f).Within(1e-4f));
        }

        DayNightCycleState nonFiniteElapsed = DayNightCyclePhaseCalculator.Evaluate(double.NaN, custom);
        DayNightCycleState infElapsed = DayNightCyclePhaseCalculator.Evaluate(double.PositiveInfinity, custom);
        DayNightCycleState clampedDurations = DayNightCyclePhaseCalculator.Evaluate(
            6.0,
            daySeconds: -10.0f,
            duskSeconds: float.NaN,
            nightSeconds: 2000.0f,
            dawnSeconds: 0.0f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(nonFiniteElapsed.ElapsedCycleSeconds, Is.EqualTo(0.0f));
            Assert.That(infElapsed.ElapsedCycleSeconds, Is.EqualTo(0.0f));
            // Clamped: Day=5, Dusk=5 (NaN fallback), Night=600, Dawn=1 => total = 611s, 6.0s is in Dusk.
            Assert.That(clampedDurations.TotalCycleSeconds, Is.EqualTo(611.0f).Within(1e-4f));
            Assert.That(clampedDurations.ActivePhase, Is.EqualTo(DayNightPhase.Dusk));
        }
    }

    [TestCase(60.0f, 5.0f, 15.0f, 5.0f)]
    [TestCase(5.0f, 1.0f, 5.0f, 1.0f)]
    [TestCase(120.0f, 30.0f, 90.0f, 20.0f)]
    public void EvaluateMaintainsContinuousSmoothTransitionsAndUnitWeightSumAcrossAllBoundaries(
        float day,
        float dusk,
        float night,
        float dawn)
    {
        var durations = new DayNightCycleDurations(day, dusk, night, dawn);
        double[] boundaries =
        [
            day,
            day + dusk,
            day + dusk + night,
            day + dusk + night + dawn,
        ];

        const double epsilon = 0.002;
        foreach (double boundary in boundaries)
        {
            DayNightCycleState before = DayNightCyclePhaseCalculator.Evaluate(boundary - epsilon, durations);
            DayNightCycleState after = DayNightCyclePhaseCalculator.Evaluate(boundary + epsilon, durations);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(MathF.Abs(before.SunElevation - after.SunElevation), Is.LessThan(0.02f));
                Assert.That(MathF.Abs(before.DayWeight - after.DayWeight), Is.LessThan(0.02f));
                Assert.That(MathF.Abs(before.DuskWeight - after.DuskWeight), Is.LessThan(0.02f));
                Assert.That(MathF.Abs(before.NightWeight - after.NightWeight), Is.LessThan(0.02f));
                Assert.That(MathF.Abs(before.DawnWeight - after.DawnWeight), Is.LessThan(0.02f));
                Assert.That(MathF.Abs(before.WarmTintFactor - after.WarmTintFactor), Is.LessThan(0.02f));
                Assert.That(MathF.Abs(before.NightIntensity - after.NightIntensity), Is.LessThan(0.02f));
                Assert.That(MathF.Abs(before.CloudSunTintFactor - after.CloudSunTintFactor), Is.LessThan(0.02f));
            }
        }

        double total = durations.TotalSeconds;
        for (int i = 0; i <= 200; i++)
        {
            double t = total * i / 200.0;
            DayNightCycleState state = DayNightCyclePhaseCalculator.Evaluate(t, durations);
            float weightSum = state.DayWeight + state.DuskWeight + state.NightWeight + state.DawnWeight;

            Assert.That(weightSum, Is.EqualTo(1.0f).Within(1e-5f));
            Assert.That(state.NightIntensity, Is.InRange(0.0f, 1.0f));
            Assert.That(state.WarmTintFactor, Is.InRange(0.0f, 1.0f));
            Assert.That(state.SunElevation, Is.InRange(0.0f, 1.0f));
            Assert.That(state.CloudSunTintFactor, Is.InRange(0.0f, 1.0f));
        }
    }

    [Test]
    public void DuskAndDawnTransitionNightIntensityMonotonicallyAndRoundTripPhaseLookup()
    {
        DayNightCycleDurations durations = DayNightCycleDurations.Default;

        float previousDuskNight = -1.0f;
        for (int i = 0; i <= 20; i++)
        {
            double t = durations.DaySeconds + (durations.DuskSeconds * i / 20.0);
            float nightIntensity = DayNightCyclePhaseCalculator.Evaluate(t, durations).NightIntensity;
            Assert.That(nightIntensity, Is.GreaterThanOrEqualTo(previousDuskNight - 1e-6f));
            previousDuskNight = nightIntensity;
        }

        float previousDawnNight = 2.0f;
        double dawnStart = durations.DaySeconds + durations.DuskSeconds + durations.NightSeconds;
        for (int i = 0; i <= 20; i++)
        {
            double t = dawnStart + (durations.DawnSeconds * i / 20.0);
            float nightIntensity = DayNightCyclePhaseCalculator.Evaluate(t, durations).NightIntensity;
            Assert.That(nightIntensity, Is.LessThanOrEqualTo(previousDawnNight + 1e-6f));
            previousDawnNight = nightIntensity;
        }

        foreach (DayNightPhase phase in Enum.GetValues<DayNightPhase>())
        {
            double elapsed = DayNightCyclePhaseCalculator.GetElapsedSecondsForPhase(durations, phase, 0.4f);
            DayNightCycleState evaluated = DayNightCyclePhaseCalculator.Evaluate(elapsed, durations);
            Assert.That(evaluated.ActivePhase, Is.EqualTo(phase));
            Assert.That(evaluated.PhaseProgress, Is.EqualTo(0.4f).Within(1e-4f));
        }

        // Verify fractional durations agree bit-for-bit at exact phase starts and TotalSeconds wrap.
        var fractional = new DayNightCycleDurations(600.0f, 1.1f, 5.1f, 1.1f);
        foreach (DayNightPhase phase in Enum.GetValues<DayNightPhase>())
        {
            double phaseStart = DayNightCyclePhaseCalculator.GetElapsedSecondsForPhase(fractional, phase, 0.0f);
            DayNightCycleState atStart = DayNightCyclePhaseCalculator.Evaluate(phaseStart, fractional);
            Assert.That(atStart.ActivePhase, Is.EqualTo(phase));
            Assert.That(atStart.PhaseProgress, Is.EqualTo(0.0f).Within(1e-6f));
        }

        DayNightCycleState atFractionalTotal = DayNightCyclePhaseCalculator.Evaluate(fractional.TotalSeconds, fractional);
        DayNightCycleState atStateTotal = DayNightCyclePhaseCalculator.Evaluate(atFractionalTotal.TotalCycleSeconds, fractional);
        Assert.That(atFractionalTotal.ActivePhase, Is.EqualTo(DayNightPhase.Day));
        Assert.That(atFractionalTotal.ElapsedCycleSeconds, Is.EqualTo(0.0));
        Assert.That(atStateTotal.ActivePhase, Is.EqualTo(DayNightPhase.Day));
        Assert.That(atStateTotal.ElapsedCycleSeconds, Is.EqualTo(0.0));

        // Verify RemapElapsedSeconds preserves the active phase even right below the exclusive upper bound.
        var expanded = new DayNightCycleDurations(600.0f, 5.0f, 15.0f, 5.0f);
        double remappedNearBoundary = DayNightCyclePhaseCalculator.RemapElapsedSeconds(59.999999, durations, expanded);
        DayNightCycleState remappedState = DayNightCyclePhaseCalculator.Evaluate(remappedNearBoundary, expanded);
        Assert.That(remappedState.ActivePhase, Is.EqualTo(DayNightPhase.Day));
        Assert.That(remappedNearBoundary, Is.LessThan(600.0));

        // Verify phase-coordinate transitions traverse Dawn smoothly even with asymmetric durations.
        double startCoord = DayNightCyclePhaseCalculator.GetPhaseCoordinate(
            DayNightCyclePhaseCalculator.GetElapsedSecondsForPhase(fractional, DayNightPhase.Night, 0.5f),
            fractional);
        Assert.That(startCoord, Is.EqualTo(2.5).Within(1e-6));
        double midTransitionElapsed = DayNightCyclePhaseCalculator.FromPhaseCoordinate(3.5, fractional);
        DayNightCycleState midTransitionState = DayNightCyclePhaseCalculator.Evaluate(midTransitionElapsed, fractional);
        Assert.That(midTransitionState.ActivePhase, Is.EqualTo(DayNightPhase.Dawn));
        Assert.That(midTransitionState.DawnWeight, Is.EqualTo(1.0f).Within(1e-5f));

        // Verify un-normalized durations report normalized TotalSeconds matching Evaluate.
        var unnormalized = new DayNightCycleDurations(-10.0f, float.NaN, 2000.0f, 0.0f);
        Assert.That(unnormalized.TotalSeconds, Is.EqualTo(DayNightCyclePhaseCalculator.Evaluate(0.0, unnormalized).TotalCycleSeconds));

        var settings = new UserSettings
        {
            DayDurationSeconds = 20.0f,
            DuskDurationSeconds = 8.0f,
            NightDurationSeconds = 12.0f,
            DawnDurationSeconds = 10.0f,
        };
        DayNightCycleState fromSettings = DayNightCyclePhaseCalculator.Evaluate(24.0, settings);
        Assert.That(fromSettings.ActivePhase, Is.EqualTo(DayNightPhase.Dusk));
        Assert.That(fromSettings.PhaseProgress, Is.EqualTo(0.5f).Within(1e-5f));
    }
}
