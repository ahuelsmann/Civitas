namespace Civitas.Application.Presentation;

/// <summary>
/// Resolved world-space position and wrap-seam restart signal for the planetary ambient particle emitter.
/// </summary>
public readonly record struct AtmosphereEmitterPlacement(
    float X,
    float Y,
    float Z,
    bool ShouldRestartEmitter);

/// <summary>
/// Pure, engine-free calculator keeping the planetary ambient particle emitter aligned with the
/// wrapped camera render target across cylindrical East-West planet boundaries.
/// </summary>
public static class AlienPlanetAtmosphereWrapCalculator
{
    /// <summary>
    /// Wraps <paramref name="value"/> periodically into <c>[minValue, minValue + period)</c>.
    /// </summary>
    public static float WrapPeriodicCoordinate(float value, float minValue, float period)
    {
        if (!float.IsFinite(period) || period <= 0.0f)
        {
            return value;
        }

        float offset = (value - minValue) % period;
        if (offset < 0.0f)
        {
            offset += period;
        }

        float wrapped = minValue + offset;
        return wrapped >= minValue + period ? minValue : wrapped;
    }

    /// <summary>
    /// Wraps a raw camera target X coordinate into the canonical render period centered on
    /// <paramref name="worldCenterX"/> when <paramref name="wrapPeriodX"/> is positive.
    /// </summary>
    public static float ComputeWrappedRenderTargetX(
        float rawTargetX,
        float worldCenterX,
        float wrapPeriodX)
    {
        if (!float.IsFinite(wrapPeriodX) || wrapPeriodX <= 0.0f)
        {
            return rawTargetX;
        }

        float minX = worldCenterX - (wrapPeriodX * 0.5f);
        return WrapPeriodicCoordinate(rawTargetX, minX, wrapPeriodX);
    }

    /// <summary>
    /// Computes the wrapped emitter world position and signals an emitter restart whenever the
    /// wrapped X coordinate jumps across the East-West seam.
    /// </summary>
    public static AtmosphereEmitterPlacement ComputeEmitterPlacement(
        float rawTargetX,
        float targetZ,
        float worldCenterX,
        float wrapPeriodX,
        float orthoSize,
        float? previousEmitterX)
    {
        float wrappedX = ComputeWrappedRenderTargetX(rawTargetX, worldCenterX, wrapPeriodX);
        float zoomLift = Math.Clamp((orthoSize - AlienPlanetFogCalculator.DefaultPlanetOrthoSize) * 0.08f, 0.0f, 5.0f);
        float y = 4.2f + zoomLift;
        bool shouldRestart = previousEmitterX.HasValue &&
            float.IsFinite(wrapPeriodX) &&
            wrapPeriodX > 0.0f &&
            MathF.Abs(wrappedX - previousEmitterX.Value) > (wrapPeriodX * 0.4f);

        return new AtmosphereEmitterPlacement(wrappedX, y, targetZ, shouldRestart);
    }
}
