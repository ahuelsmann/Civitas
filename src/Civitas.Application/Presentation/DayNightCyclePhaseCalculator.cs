using Civitas.Application.Settings;

namespace Civitas.Application.Presentation;

/// <summary>
/// Ordered phases of the Civitas planetary Day/Night cycle.
/// </summary>
public enum DayNightPhase
{
    Day = 0,
    Dusk = 1,
    Night = 2,
    Dawn = 3,
}

/// <summary>
/// Configurable phase durations (in seconds) for a full Day -> Dusk -> Night -> Dawn cycle.
/// </summary>
public readonly record struct DayNightCycleDurations(
    float DaySeconds,
    float DuskSeconds,
    float NightSeconds,
    float DawnSeconds)
{
    /// <summary>Gets the canonical default cycle durations (60s Day / 5s Dusk / 15s Night / 5s Dawn = 85s).</summary>
    public static DayNightCycleDurations Default { get; } = new(
        UserSettings.DefaultDayDurationSeconds,
        UserSettings.DefaultDuskDurationSeconds,
        UserSettings.DefaultNightDurationSeconds,
        UserSettings.DefaultDawnDurationSeconds);

    /// <summary>Gets the total duration of one complete Day -> Dusk -> Night -> Dawn cycle in seconds.</summary>
    public double TotalSeconds
    {
        get
        {
            DayNightCycleDurations safe = Normalize();
            return (((double)safe.DaySeconds + safe.DuskSeconds) + safe.NightSeconds) + safe.DawnSeconds;
        }
    }

    /// <summary>Returns a copy whose durations are clamped to safe, finite settings bounds.</summary>
    public DayNightCycleDurations Normalize() =>
        new(
            UserSettings.ClampDayDurationSeconds(DaySeconds),
            UserSettings.ClampDuskDurationSeconds(DuskSeconds),
            UserSettings.ClampNightDurationSeconds(NightSeconds),
            UserSettings.ClampDawnDurationSeconds(DawnSeconds));

    /// <summary>Creates normalized <see cref="DayNightCycleDurations"/> from <paramref name="settings"/>.</summary>
    public static DayNightCycleDurations FromSettings(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.GetDayNightCycleDurations();
    }
}

/// <summary>
/// Pure, deterministic Day/Night lighting and atmosphere state computed by <see cref="DayNightCyclePhaseCalculator"/>.
/// </summary>
public readonly record struct DayNightCycleState(
    DayNightPhase ActivePhase,
    float PhaseProgress,
    float CycleProgress,
    double ElapsedCycleSeconds,
    double TotalCycleSeconds,
    float SunElevation,
    float SolarTime,
    float DayWeight,
    float DuskWeight,
    float NightWeight,
    float DawnWeight,
    float WarmTintFactor,
    float NightIntensity,
    float CloudSunTintFactor);

/// <summary>
/// Pure, engine-free calculator mapping elapsed cycle seconds and configurable 4-phase durations
/// (<c>Day -> Dusk -> Night -> Dawn</c>) into smooth, snap-free lighting, twilight, night-glow, and cloud-tint factors.
/// </summary>
public static class DayNightCyclePhaseCalculator
{
    /// <summary>
    /// Evaluates the deterministic Day/Night state for <paramref name="elapsedSeconds"/> using <paramref name="settings"/>.
    /// </summary>
    public static DayNightCycleState Evaluate(double elapsedSeconds, UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Evaluate(elapsedSeconds, settings.GetDayNightCycleDurations());
    }

    /// <summary>
    /// Evaluates the deterministic Day/Night state for <paramref name="elapsedSeconds"/> and explicit phase durations.
    /// </summary>
    public static DayNightCycleState Evaluate(
        double elapsedSeconds,
        float daySeconds,
        float duskSeconds,
        float nightSeconds,
        float dawnSeconds) =>
        Evaluate(elapsedSeconds, new DayNightCycleDurations(daySeconds, duskSeconds, nightSeconds, dawnSeconds));

    /// <summary>
    /// Evaluates the deterministic Day/Night state for <paramref name="elapsedSeconds"/> and <paramref name="durations"/>.
    /// </summary>
    public static DayNightCycleState Evaluate(double elapsedSeconds, DayNightCycleDurations durations)
    {
        DayNightCycleDurations safe = durations.Normalize();
        (
            double day,
            double dusk,
            double night,
            double dawn,
            double duskStart,
            double nightStart,
            double dawnStart,
            double total) = GetPhaseBoundaries(safe);

        double wrapped = WrapElapsedSeconds(elapsedSeconds, total);

        DayNightPhase activePhase;
        float phaseProgress;
        float dayWeight;
        float duskWeight;
        float nightWeight;
        float dawnWeight;
        float sunElevation;
        float solarTime;

        if (wrapped < duskStart)
        {
            activePhase = DayNightPhase.Day;
            phaseProgress = ComputePhaseProgress(wrapped, 0.0, day);
            dayWeight = 1.0f;
            duskWeight = 0.0f;
            nightWeight = 0.0f;
            dawnWeight = 0.0f;
            sunElevation = 0.5f + (0.5f * MathF.Sin(phaseProgress * MathF.PI));
            solarTime = 0.25f + (0.50f * phaseProgress);
        }
        else if (wrapped < nightStart)
        {
            activePhase = DayNightPhase.Dusk;
            phaseProgress = ComputePhaseProgress(wrapped, duskStart, dusk);
            (dayWeight, duskWeight, nightWeight) = EvaluateTransitionWeights(phaseProgress);
            dawnWeight = 0.0f;
            sunElevation = 0.5f * (1.0f - SmoothStep(phaseProgress));
            solarTime = 0.75f + (0.10f * phaseProgress);
        }
        else if (wrapped < dawnStart)
        {
            activePhase = DayNightPhase.Night;
            phaseProgress = ComputePhaseProgress(wrapped, nightStart, night);
            dayWeight = 0.0f;
            duskWeight = 0.0f;
            nightWeight = 1.0f;
            dawnWeight = 0.0f;
            sunElevation = 0.0f;
            solarTime = (0.85f + (0.30f * phaseProgress)) % 1.0f;
        }
        else
        {
            activePhase = DayNightPhase.Dawn;
            phaseProgress = ComputePhaseProgress(wrapped, dawnStart, dawn);
            (nightWeight, dawnWeight, dayWeight) = EvaluateTransitionWeights(phaseProgress);
            duskWeight = 0.0f;
            sunElevation = 0.5f * SmoothStep(phaseProgress);
            solarTime = 0.15f + (0.10f * phaseProgress);
        }

        float warmTint = Math.Clamp(duskWeight + dawnWeight, 0.0f, 1.0f);
        float nightIntensity = Math.Clamp((duskWeight * 0.55f) + nightWeight + (dawnWeight * 0.25f), 0.0f, 1.0f);
        float cloudSunTint = Math.Clamp(dayWeight + (dawnWeight * 0.85f) + (duskWeight * 0.80f), 0.0f, 1.0f);
        float cycleProgress = Math.Clamp((float)(wrapped / total), 0.0f, 1.0f);

        return new DayNightCycleState(
            ActivePhase: activePhase,
            PhaseProgress: phaseProgress,
            CycleProgress: cycleProgress,
            ElapsedCycleSeconds: wrapped,
            TotalCycleSeconds: total,
            SunElevation: Math.Clamp(sunElevation, 0.0f, 1.0f),
            SolarTime: Math.Clamp(solarTime, 0.0f, 1.0f),
            DayWeight: dayWeight,
            DuskWeight: duskWeight,
            NightWeight: nightWeight,
            DawnWeight: dawnWeight,
            WarmTintFactor: warmTint,
            NightIntensity: nightIntensity,
            CloudSunTintFactor: cloudSunTint);
    }

    /// <summary>
    /// Computes the elapsed cycle seconds corresponding to (<paramref name="phase"/>, <paramref name="phaseProgress"/>).
    /// </summary>
    public static double GetElapsedSecondsForPhase(
        DayNightCycleDurations durations,
        DayNightPhase phase,
        float phaseProgress = 0.5f)
    {
        DayNightCycleDurations safe = durations.Normalize();
        (
            double day,
            double dusk,
            double night,
            double dawn,
            double duskStart,
            double nightStart,
            double dawnStart,
            _) = GetPhaseBoundaries(safe);
        double clampedProgress = float.IsFinite(phaseProgress) ? Math.Clamp((double)phaseProgress, 0.0, 1.0) : 0.5;

        return phase switch
        {
            DayNightPhase.Day => clampedProgress * day,
            DayNightPhase.Dusk => duskStart + (clampedProgress * dusk),
            DayNightPhase.Night => nightStart + (clampedProgress * night),
            DayNightPhase.Dawn => dawnStart + (clampedProgress * dawn),
            _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, "Unsupported day/night phase."),
        };
    }

    /// <summary>
    /// Remaps <paramref name="elapsedSeconds"/> from <paramref name="fromDurations"/> into
    /// <paramref name="toDurations"/> preserving the active phase and double-precision phase progress
    /// without overflowing past the active phase's exclusive upper bound.
    /// </summary>
    public static double RemapElapsedSeconds(
        double elapsedSeconds,
        DayNightCycleDurations fromDurations,
        DayNightCycleDurations toDurations)
    {
        DayNightCycleDurations safeFrom = fromDurations.Normalize();
        DayNightCycleDurations safeTo = toDurations.Normalize();
        (
            double fromDay,
            double fromDusk,
            double fromNight,
            double fromDawn,
            double fromDuskStart,
            double fromNightStart,
            double fromDawnStart,
            double fromTotal) = GetPhaseBoundaries(safeFrom);

        double wrapped = WrapElapsedSeconds(elapsedSeconds, fromTotal);
        DayNightPhase activePhase;
        double phaseStart;
        double phaseDuration;

        if (wrapped < fromDuskStart)
        {
            activePhase = DayNightPhase.Day;
            phaseStart = 0.0;
            phaseDuration = fromDay;
        }
        else if (wrapped < fromNightStart)
        {
            activePhase = DayNightPhase.Dusk;
            phaseStart = fromDuskStart;
            phaseDuration = fromDusk;
        }
        else if (wrapped < fromDawnStart)
        {
            activePhase = DayNightPhase.Night;
            phaseStart = fromNightStart;
            phaseDuration = fromNight;
        }
        else
        {
            activePhase = DayNightPhase.Dawn;
            phaseStart = fromDawnStart;
            phaseDuration = fromDawn;
        }

        double progress = Math.Clamp((wrapped - phaseStart) / phaseDuration, 0.0, 1.0 - 1e-12);
        (
            double toDay,
            double toDusk,
            double toNight,
            double toDawn,
            double toDuskStart,
            double toNightStart,
            double toDawnStart,
            _) = GetPhaseBoundaries(safeTo);

        return activePhase switch
        {
            DayNightPhase.Day => progress * toDay,
            DayNightPhase.Dusk => toDuskStart + (progress * toDusk),
            DayNightPhase.Night => toNightStart + (progress * toNight),
            DayNightPhase.Dawn => toDawnStart + (progress * toDawn),
            _ => 0.0,
        };
    }

    /// <summary>
    /// Converts <paramref name="elapsedSeconds"/> into a continuous normalized phase-space coordinate in <c>[0, 4)</c>
    /// (<c>Day=[0,1), Dusk=[1,2), Night=[2,3), Dawn=[3,4)</c>) for duration-invariant mode transitions.
    /// </summary>
    public static double GetPhaseCoordinate(double elapsedSeconds, DayNightCycleDurations durations)
    {
        DayNightCycleDurations safe = durations.Normalize();
        (
            double day,
            double dusk,
            double night,
            double dawn,
            double duskStart,
            double nightStart,
            double dawnStart,
            double total) = GetPhaseBoundaries(safe);

        double wrapped = WrapElapsedSeconds(elapsedSeconds, total);
        if (wrapped < duskStart)
        {
            return wrapped / day;
        }

        if (wrapped < nightStart)
        {
            return 1.0 + ((wrapped - duskStart) / dusk);
        }

        if (wrapped < dawnStart)
        {
            return 2.0 + ((wrapped - nightStart) / night);
        }

        return 3.0 + ((wrapped - dawnStart) / dawn);
    }

    /// <summary>
    /// Converts a continuous phase-space coordinate (wrapped into <c>[0, 4)</c>) back to elapsed seconds in <paramref name="durations"/>.
    /// </summary>
    public static double FromPhaseCoordinate(double phaseCoordinate, DayNightCycleDurations durations)
    {
        DayNightCycleDurations safe = durations.Normalize();
        double wrappedCoord = WrapElapsedSeconds(phaseCoordinate, 4.0);
        int phaseIndex = Math.Clamp((int)Math.Floor(wrappedCoord), 0, 3);
        double progress = Math.Clamp(wrappedCoord - phaseIndex, 0.0, 1.0 - 1e-12);
        (
            double day,
            double dusk,
            double night,
            double dawn,
            double duskStart,
            double nightStart,
            double dawnStart,
            _) = GetPhaseBoundaries(safe);

        return (DayNightPhase)phaseIndex switch
        {
            DayNightPhase.Day => progress * day,
            DayNightPhase.Dusk => duskStart + (progress * dusk),
            DayNightPhase.Night => nightStart + (progress * night),
            DayNightPhase.Dawn => dawnStart + (progress * dawn),
            _ => 0.0,
        };
    }

    private static (
        double Day,
        double Dusk,
        double Night,
        double Dawn,
        double DuskStart,
        double NightStart,
        double DawnStart,
        double Total) GetPhaseBoundaries(DayNightCycleDurations safe)
    {
        double day = safe.DaySeconds;
        double dusk = safe.DuskSeconds;
        double night = safe.NightSeconds;
        double dawn = safe.DawnSeconds;
        double duskStart = day;
        double nightStart = duskStart + dusk;
        double dawnStart = nightStart + night;
        double total = dawnStart + dawn;
        return (day, dusk, night, dawn, duskStart, nightStart, dawnStart, total);
    }

    /// <summary>
    /// Wraps <paramref name="elapsedSeconds"/> into <c>[0, totalCycleSeconds)</c>, returning <c>0</c> on non-finite input.
    /// </summary>
    public static double WrapElapsedSeconds(double elapsedSeconds, double totalCycleSeconds)
    {
        if (!double.IsFinite(elapsedSeconds) || !double.IsFinite(totalCycleSeconds) || totalCycleSeconds <= 0.0)
        {
            return 0.0;
        }

        double wrapped = elapsedSeconds % totalCycleSeconds;
        if (wrapped < 0.0)
        {
            wrapped += totalCycleSeconds;
        }

        return wrapped >= totalCycleSeconds ? 0.0 : wrapped;
    }

    private static float ComputePhaseProgress(double wrappedElapsed, double phaseStart, double phaseDuration) =>
        Math.Clamp((float)((wrappedElapsed - phaseStart) / phaseDuration), 0.0f, 1.0f);

    private static (float EntryWeight, float PeakWeight, float ExitWeight) EvaluateTransitionWeights(float progress)
    {
        if (progress < 0.5f)
        {
            float blend = SmoothStep(progress * 2.0f);
            return (1.0f - blend, blend, 0.0f);
        }

        float exitBlend = SmoothStep((progress - 0.5f) * 2.0f);
        return (0.0f, 1.0f - exitBlend, exitBlend);
    }

    private static float SmoothStep(float t)
    {
        float x = Math.Clamp(t, 0.0f, 1.0f);
        return x * x * (3.0f - (2.0f * x));
    }
}
