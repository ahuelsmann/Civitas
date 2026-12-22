using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Per-scale 3D camera pitch bounds and default diorama angle (in degrees above the horizontal plane).
/// </summary>
public readonly record struct CameraPitchBounds(
    float MinPitchDegrees,
    float DefaultPitchDegrees,
    float MaxPitchDegrees);

/// <summary>
/// Pure pitch state pairing the active <see cref="ViewMode"/>, stored 3D tilt angle,
/// current damped pitch angle, and navigation lock state.
/// </summary>
public readonly record struct CameraPitchState(
    CameraViewMode ViewMode,
    float Target3DPitchDegrees,
    float CurrentPitchDegrees,
    bool IsNavigationLocked)
{
    public static CameraPitchState Default => new(
        CameraViewMode.Isometric25D,
        CameraOrientationMath.DefaultIsometricPitchDegrees,
        CameraOrientationMath.DefaultIsometricPitchDegrees,
        false);

    public CameraPitchState WithNavigationLocked(bool locked) =>
        this with { IsNavigationLocked = locked };

    public CameraPitchState ToggleViewMode() =>
        this with
        {
            ViewMode = ViewMode == CameraViewMode.TopDown2D
                ? CameraViewMode.Isometric25D
                : CameraViewMode.TopDown2D,
        };

    public CameraPitchState WithViewMode(CameraViewMode mode, MapScale scale, bool immediate) =>
        immediate
            ? this with
            {
                ViewMode = mode,
                CurrentPitchDegrees = CameraOrientationMath.ResolveTargetPitchDegrees(mode, scale, Target3DPitchDegrees),
            }
            : this with { ViewMode = mode };

    public CameraPitchState AdjustTargetPitch(MapScale scale, float deltaDegrees)
    {
        if (IsNavigationLocked || ViewMode != CameraViewMode.Isometric25D || !float.IsFinite(deltaDegrees))
        {
            return this;
        }

        return this with
        {
            Target3DPitchDegrees = CameraOrientationMath.ClampPitchDegrees(scale, Target3DPitchDegrees + deltaDegrees),
        };
    }

    public CameraPitchState WithDefaultTargetPitch(MapScale scale) =>
        this with
        {
            Target3DPitchDegrees = CameraOrientationMath.GetPitchBounds(scale).DefaultPitchDegrees,
        };

    public CameraPitchState ClampForScale(MapScale scale)
    {
        float clampedTarget = CameraOrientationMath.ClampPitchDegrees(scale, Target3DPitchDegrees);
        float nextCurrent = ViewMode == CameraViewMode.Isometric25D
            ? CameraOrientationMath.ClampPitchDegrees(scale, CurrentPitchDegrees)
            : CurrentPitchDegrees;
        return this with
        {
            Target3DPitchDegrees = clampedTarget,
            CurrentPitchDegrees = nextCurrent,
        };
    }

    public CameraPitchState Step(MapScale scale, float dampingRate, float deltaSeconds)
    {
        float targetPitch = CameraOrientationMath.ResolveTargetPitchDegrees(ViewMode, scale, Target3DPitchDegrees);
        float nextCurrent = CameraOrientationMath.StepExponentialDamped(
            CurrentPitchDegrees,
            targetPitch,
            dampingRate,
            deltaSeconds);
        return this with { CurrentPitchDegrees = nextCurrent };
    }
}

/// <summary>
/// Pure, engine-free camera orientation math covering per-scale pitch clamping,
/// shortest-arc yaw deltas, frame-rate-independent exponential damping, and HUD compass geometry.
/// </summary>
public static class CameraOrientationMath
{
    public const float TopDownPitchDegrees = 90.0f;
    public const float DefaultIsometricPitchDegrees = 32.0f;
    public const float NorthAlignmentToleranceDegrees = 0.5f;
    private const float SnapEpsilon = 1e-4f;
    private const float DegreesToRadiansFactor = MathF.PI / 180.0f;

    private static readonly CameraPitchBounds CityPitchBounds = new(20.0f, DefaultIsometricPitchDegrees, 86.0f);
    private static readonly CameraPitchBounds PlanetPitchBounds = new(22.0f, DefaultIsometricPitchDegrees, 86.0f);
    private static readonly CameraPitchBounds StarSystemPitchBounds = new(24.0f, DefaultIsometricPitchDegrees, 88.0f);
    private static readonly CameraPitchBounds GalaxyPitchBounds = new(26.0f, DefaultIsometricPitchDegrees, 88.0f);

    /// <summary>
    /// Returns the safe 3D pitch angle bounds and default angle for <paramref name="scale"/>.
    /// </summary>
    public static CameraPitchBounds GetPitchBounds(MapScale scale) => scale switch
    {
        MapScale.City => CityPitchBounds,
        MapScale.Planet => PlanetPitchBounds,
        MapScale.StarSystem => StarSystemPitchBounds,
        MapScale.Galaxy => GalaxyPitchBounds,
        _ => throw new ArgumentOutOfRangeException(nameof(scale), scale, "Unsupported map scale."),
    };

    /// <summary>
    /// Clamps <paramref name="pitchDegrees"/> to the safe 3D pitch interval for <paramref name="scale"/>,
    /// falling back to the scale's default pitch when <paramref name="pitchDegrees"/> is non-finite.
    /// </summary>
    public static float ClampPitchDegrees(MapScale scale, float pitchDegrees)
    {
        CameraPitchBounds bounds = GetPitchBounds(scale);
        if (!float.IsFinite(pitchDegrees))
        {
            return bounds.DefaultPitchDegrees;
        }

        return Math.Clamp(pitchDegrees, bounds.MinPitchDegrees, bounds.MaxPitchDegrees);
    }

    /// <summary>
    /// Resolves the effective pitch target in degrees for <paramref name="viewMode"/> and <paramref name="scale"/>,
    /// returning <see cref="TopDownPitchDegrees"/> in 2D and clamping <paramref name="target3DPitchDegrees"/> in 3D.
    /// </summary>
    public static float ResolveTargetPitchDegrees(
        CameraViewMode viewMode,
        MapScale scale,
        float target3DPitchDegrees) => viewMode == CameraViewMode.TopDown2D
        ? TopDownPitchDegrees
        : ClampPitchDegrees(scale, target3DPitchDegrees);

    /// <summary>
    /// Normalizes an angle in degrees to <c>[0, 360)</c>, returning <c>0</c> for non-finite inputs.
    /// </summary>
    public static float NormalizeDegrees(float degrees)
    {
        if (!float.IsFinite(degrees))
        {
            return 0.0f;
        }

        float wrapped = degrees % 360.0f;
        if (wrapped < 0.0f)
        {
            wrapped += 360.0f;
        }

        return wrapped >= 360.0f || wrapped == 0.0f ? 0.0f : wrapped;
    }

    /// <summary>
    /// Normalizes an angle in degrees to the signed shortest-arc interval <c>[-180, 180)</c>.
    /// </summary>
    public static float NormalizeSignedDegrees(float degrees)
    {
        float wrapped = NormalizeDegrees(degrees);
        float signed = wrapped >= 180.0f ? wrapped - 360.0f : wrapped;
        return signed == 0.0f ? 0.0f : signed;
    }

    /// <summary>
    /// Computes the signed shortest-arc delta in <c>[-180, 180)</c> from <paramref name="fromDegrees"/>
    /// to <paramref name="toDegrees"/>.
    /// </summary>
    public static float ComputeShortestAngleDeltaDegrees(float fromDegrees, float toDegrees)
    {
        if (!float.IsFinite(fromDegrees) || !float.IsFinite(toDegrees))
        {
            return 0.0f;
        }

        return NormalizeSignedDegrees(toDegrees - fromDegrees);
    }

    /// <summary>
    /// Advances <paramref name="currentValue"/> toward <paramref name="targetValue"/> using
    /// frame-rate-independent exponential damping and snaps when within <c>1e-4</c>.
    /// </summary>
    public static float StepExponentialDamped(
        float currentValue,
        float targetValue,
        float dampingRate,
        float deltaSeconds)
    {
        if (!float.IsFinite(targetValue))
        {
            return float.IsFinite(currentValue) ? currentValue : 0.0f;
        }

        if (!float.IsFinite(currentValue))
        {
            return targetValue;
        }

        if (!float.IsFinite(deltaSeconds) || deltaSeconds <= 0.0f ||
            !float.IsFinite(dampingRate) || dampingRate <= 0.0f)
        {
            return currentValue;
        }

        float delta = targetValue - currentValue;
        if (MathF.Abs(delta) <= SnapEpsilon)
        {
            return targetValue;
        }

        float alpha = 1.0f - MathF.Exp(-dampingRate * deltaSeconds);
        float next = currentValue + (delta * alpha);
        return MathF.Abs(targetValue - next) <= SnapEpsilon ? targetValue : next;
    }

    /// <summary>
    /// Advances <paramref name="currentDegrees"/> toward <paramref name="targetDegrees"/> along the
    /// shortest circular arc and normalizes the result to <c>[0, 360)</c>.
    /// </summary>
    public static float StepExponentialDampedShortestYaw(
        float currentDegrees,
        float targetDegrees,
        float dampingRate,
        float deltaSeconds)
    {
        if (!float.IsFinite(targetDegrees))
        {
            return NormalizeDegrees(currentDegrees);
        }

        float normalizedCurrent = NormalizeDegrees(currentDegrees);
        float normalizedTarget = NormalizeDegrees(targetDegrees);
        if (!float.IsFinite(deltaSeconds) || deltaSeconds <= 0.0f ||
            !float.IsFinite(dampingRate) || dampingRate <= 0.0f)
        {
            return normalizedCurrent;
        }

        float delta = ComputeShortestAngleDeltaDegrees(normalizedCurrent, normalizedTarget);
        if (MathF.Abs(delta) <= SnapEpsilon)
        {
            return normalizedTarget;
        }

        float alpha = 1.0f - MathF.Exp(-dampingRate * deltaSeconds);
        float next = normalizedCurrent + (delta * alpha);
        return MathF.Abs(ComputeShortestAngleDeltaDegrees(next, normalizedTarget)) <= SnapEpsilon
            ? normalizedTarget
            : NormalizeDegrees(next);
    }

    /// <summary>
    /// Computes the clockwise 2D UI needle angle in radians (<c>[-π, π)</c>) representing the plan-view
    /// azimuth of world North (<c>-Z</c>) relative to screen-up (camera forward XZ) for <paramref name="cameraYawDegrees"/>.
    /// </summary>
    public static float ComputeCompassNeedleRadians(float cameraYawDegrees)
    {
        float signedDegrees = NormalizeSignedDegrees(cameraYawDegrees);
        float radians = signedDegrees * DegreesToRadiansFactor;
        return radians == 0.0f ? 0.0f : radians;
    }

    /// <summary>
    /// Computes the unit 2D UI direction vector (<c>+X</c> right, <c>+Y</c> down) pointing toward
    /// world North (<c>-Z</c>) on screen.
    /// </summary>
    public static (float X, float Y) ComputeCompassNorthVector2D(float cameraYawDegrees)
    {
        float radians = ComputeCompassNeedleRadians(cameraYawDegrees);
        return (MathF.Sin(radians), -MathF.Cos(radians));
    }

    /// <summary>
    /// Returns whether <paramref name="cameraYawDegrees"/> is aligned with world North (<c>0°</c>)
    /// within <paramref name="toleranceDegrees"/>.
    /// </summary>
    public static bool IsAlignedToNorth(
        float cameraYawDegrees,
        float toleranceDegrees = NorthAlignmentToleranceDegrees)
    {
        if (!float.IsFinite(cameraYawDegrees) || !float.IsFinite(toleranceDegrees) || toleranceDegrees < 0.0f)
        {
            return false;
        }

        float delta = ComputeShortestAngleDeltaDegrees(cameraYawDegrees, 0.0f);
        return MathF.Abs(delta) <= toleranceDegrees;
    }

    /// <summary>
    /// Rounds the camera look bearing (<c>0° = North (-Z)</c>, <c>90° = East (+X)</c>,
    /// <c>180° = South (+Z)</c>, <c>270° = West (-X)</c>) to an integer display heading in <c>[0, 359]</c>.
    /// </summary>
    public static int RoundCompassHeadingDegrees(float cameraYawDegrees)
    {
        float bearing = NormalizeDegrees(-cameraYawDegrees);
        int rounded = (int)MathF.Round(bearing, MidpointRounding.AwayFromZero);
        return ((rounded % 360) + 360) % 360;
    }

    /// <summary>
    /// Rounds <paramref name="pitchDegrees"/> to a finite integer display angle in <c>[0, 90]</c>.
    /// </summary>
    public static int RoundPitchDegrees(float pitchDegrees)
    {
        if (!float.IsFinite(pitchDegrees))
        {
            return (int)DefaultIsometricPitchDegrees;
        }

        float clamped = Math.Clamp(pitchDegrees, 0.0f, TopDownPitchDegrees);
        return (int)MathF.Round(clamped, MidpointRounding.AwayFromZero);
    }
}
