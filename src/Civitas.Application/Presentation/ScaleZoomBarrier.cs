namespace Civitas.Application.Presentation;

/// <summary>
/// Result of evaluating a mouse-wheel zoom step against the scale-boundary detent barrier.
/// </summary>
public readonly record struct ScaleZoomStepResult(
    float NextTargetOrthoSize,
    bool ArmedBarrier,
    bool BrokeBarrier);

/// <summary>
/// Tactile scale-boundary scroll detent ensuring users stop cleanly at a scale's inner or outer
/// zoom boundary and must perform one deliberate extra scroll notch within <see cref="IdleTimeoutSeconds"/>
/// to cross into the adjacent map scale.
/// </summary>
public sealed class ScaleZoomBarrier
{
    public const double DefaultIdleTimeoutSeconds = 1.5;
    public const double DefaultMinimumArmSeconds = 0.14;
    private const float BoundaryEpsilon = 1e-4f;

    private readonly double _idleTimeoutSeconds;
    private readonly double _minimumArmSeconds;

    public ScaleZoomBarrier(
        double idleTimeoutSeconds = DefaultIdleTimeoutSeconds,
        double minimumArmSeconds = DefaultMinimumArmSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idleTimeoutSeconds);
        ArgumentOutOfRangeException.ThrowIfNegative(minimumArmSeconds);
        if (minimumArmSeconds >= idleTimeoutSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minimumArmSeconds),
                minimumArmSeconds,
                "Minimum arm hold duration must be strictly less than IdleTimeoutSeconds.");
        }

        _idleTimeoutSeconds = idleTimeoutSeconds;
        _minimumArmSeconds = minimumArmSeconds;
    }

    public double IdleTimeoutSeconds => _idleTimeoutSeconds;

    public double MinimumArmSeconds => _minimumArmSeconds;

    /// <summary>
    /// Gets the currently armed boundary direction: <c>-1</c> (zoom-in), <c>+1</c> (zoom-out), or <c>0</c> (idle).
    /// </summary>
    public int PendingDirection { get; private set; }

    public double ElapsedArmedSeconds { get; private set; }

    public void Reset()
    {
        PendingDirection = 0;
        ElapsedArmedSeconds = 0.0;
    }

    public void AdvanceTime(double deltaSeconds)
    {
        if (PendingDirection == 0 || deltaSeconds <= 0.0)
        {
            return;
        }

        ElapsedArmedSeconds += deltaSeconds;
        if (ElapsedArmedSeconds >= _idleTimeoutSeconds)
        {
            Reset();
        }
    }

    public ScaleZoomStepResult EvaluateScrollStep(
        float currentTargetOrtho,
        float zoomFactor,
        float comfortableMinOrtho,
        float comfortableMaxOrtho,
        float? drillDownBreakOrtho,
        float? exitUpBreakOrtho)
    {
        if (!float.IsFinite(zoomFactor) || zoomFactor <= 0.0f)
        {
            return new ScaleZoomStepResult(currentTargetOrtho, ArmedBarrier: false, BrokeBarrier: false);
        }

        float proposed = currentTargetOrtho * zoomFactor;

        if (zoomFactor < 1.0f)
        {
            if (!drillDownBreakOrtho.HasValue)
            {
                Reset();
                return new ScaleZoomStepResult(Math.Max(comfortableMinOrtho, proposed), ArmedBarrier: false, BrokeBarrier: false);
            }

            if (currentTargetOrtho < comfortableMinOrtho - BoundaryEpsilon)
            {
                return new ScaleZoomStepResult(drillDownBreakOrtho.Value, ArmedBarrier: false, BrokeBarrier: false);
            }

            if (proposed > comfortableMinOrtho + BoundaryEpsilon &&
                currentTargetOrtho > comfortableMinOrtho + BoundaryEpsilon)
            {
                Reset();
                return new ScaleZoomStepResult(proposed, ArmedBarrier: false, BrokeBarrier: false);
            }

            if (PendingDirection == -1 && currentTargetOrtho <= comfortableMinOrtho + BoundaryEpsilon)
            {
                if (ElapsedArmedSeconds >= _minimumArmSeconds)
                {
                    Reset();
                    return new ScaleZoomStepResult(drillDownBreakOrtho.Value, ArmedBarrier: false, BrokeBarrier: true);
                }

                ElapsedArmedSeconds = 0.0;
                return new ScaleZoomStepResult(comfortableMinOrtho, ArmedBarrier: true, BrokeBarrier: false);
            }

            PendingDirection = -1;
            ElapsedArmedSeconds = 0.0;
            return new ScaleZoomStepResult(comfortableMinOrtho, ArmedBarrier: true, BrokeBarrier: false);
        }

        if (zoomFactor > 1.0f)
        {
            if (!exitUpBreakOrtho.HasValue)
            {
                Reset();
                return new ScaleZoomStepResult(Math.Min(comfortableMaxOrtho, proposed), ArmedBarrier: false, BrokeBarrier: false);
            }

            if (currentTargetOrtho > comfortableMaxOrtho + BoundaryEpsilon)
            {
                return new ScaleZoomStepResult(exitUpBreakOrtho.Value, ArmedBarrier: false, BrokeBarrier: false);
            }

            if (proposed < comfortableMaxOrtho - BoundaryEpsilon &&
                currentTargetOrtho < comfortableMaxOrtho - BoundaryEpsilon)
            {
                Reset();
                return new ScaleZoomStepResult(proposed, ArmedBarrier: false, BrokeBarrier: false);
            }

            if (PendingDirection == 1 && currentTargetOrtho >= comfortableMaxOrtho - BoundaryEpsilon)
            {
                if (ElapsedArmedSeconds >= _minimumArmSeconds)
                {
                    Reset();
                    return new ScaleZoomStepResult(exitUpBreakOrtho.Value, ArmedBarrier: false, BrokeBarrier: true);
                }

                ElapsedArmedSeconds = 0.0;
                return new ScaleZoomStepResult(comfortableMaxOrtho, ArmedBarrier: true, BrokeBarrier: false);
            }

            PendingDirection = 1;
            ElapsedArmedSeconds = 0.0;
            return new ScaleZoomStepResult(comfortableMaxOrtho, ArmedBarrier: true, BrokeBarrier: false);
        }

        return new ScaleZoomStepResult(currentTargetOrtho, ArmedBarrier: false, BrokeBarrier: false);
    }
}
