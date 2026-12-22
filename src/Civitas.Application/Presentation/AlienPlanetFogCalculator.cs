namespace Civitas.Application.Presentation;

/// <summary>
/// Pure, engine-free calculator scaling exponential atmospheric fog density with orthographic
/// camera distance so zoomed-out alien planets preserve terrain contrast and readability.
/// </summary>
public static class AlienPlanetFogCalculator
{
    /// <summary>
    /// Base camera arm distance in world units matching <c>MultiScaleCameraRig.CameraDistance</c>.
    /// </summary>
    public const float DefaultCameraDistance = 60.0f;

    /// <summary>
    /// Multiplier converting camera orthographic size into arm distance when zoomed out.
    /// </summary>
    public const float OrthoArmDistanceMultiplier = 2.5f;

    /// <summary>
    /// Default planet orthographic size at which catalog <c>FogDensity</c> values are authored.
    /// </summary>
    public const float DefaultPlanetOrthoSize = 13.0f;

    /// <summary>
    /// Computes the effective camera arm distance in world units for <paramref name="orthoSize"/>:
    /// <c>max(baseCameraDistance, orthoSize * 2.5)</c>.
    /// </summary>
    public static float ComputeCameraArmDistance(
        float orthoSize,
        float baseCameraDistance = DefaultCameraDistance)
    {
        if (!float.IsFinite(orthoSize) || orthoSize <= 0.0f)
        {
            throw new ArgumentOutOfRangeException(nameof(orthoSize), orthoSize, "Ortho size must be finite and greater than zero.");
        }

        if (!float.IsFinite(baseCameraDistance) || baseCameraDistance <= 0.0f)
        {
            throw new ArgumentOutOfRangeException(nameof(baseCameraDistance), baseCameraDistance, "Base camera distance must be finite and greater than zero.");
        }

        return MathF.Max(baseCameraDistance, orthoSize * OrthoArmDistanceMultiplier);
    }

    /// <summary>
    /// Scales exponential fog density by <c>referenceArmDistance / currentArmDistance</c>
    /// so atmospheric fog optical depth remains constant across the full planet zoom range.
    /// </summary>
    public static float ComputeZoomScaledFogDensity(
        float baseFogDensity,
        float orthoSize,
        float referenceOrthoSize = DefaultPlanetOrthoSize,
        float baseCameraDistance = DefaultCameraDistance)
    {
        float currentArmDistance = ComputeCameraArmDistance(orthoSize, baseCameraDistance);
        float referenceArmDistance = ComputeCameraArmDistance(referenceOrthoSize, baseCameraDistance);

        if (!float.IsFinite(baseFogDensity) || baseFogDensity <= 0.0f)
        {
            return 0.0f;
        }

        return baseFogDensity * (referenceArmDistance / currentArmDistance);
    }

    /// <summary>
    /// Computes Beer-Lambert exponential fog transmittance <c>exp(-fogDensity * distance)</c> in <c>(0, 1]</c>.
    /// </summary>
    public static float ComputeExponentialFogTransmittance(float fogDensity, float distance)
    {
        if (!float.IsFinite(fogDensity) || fogDensity <= 0.0f ||
            !float.IsFinite(distance) || distance <= 0.0f)
        {
            return 1.0f;
        }

        return MathF.Exp(-fogDensity * distance);
    }

    /// <summary>
    /// Computes the resulting exponential fog transmittance at <paramref name="orthoSize"/>
    /// after applying zoom-scaled fog density.
    /// </summary>
    public static float ComputeZoomScaledFogTransmittance(
        float baseFogDensity,
        float orthoSize,
        float referenceOrthoSize = DefaultPlanetOrthoSize,
        float baseCameraDistance = DefaultCameraDistance)
    {
        float scaledDensity = ComputeZoomScaledFogDensity(
            baseFogDensity,
            orthoSize,
            referenceOrthoSize,
            baseCameraDistance);
        float currentArmDistance = ComputeCameraArmDistance(orthoSize, baseCameraDistance);
        return ComputeExponentialFogTransmittance(scaledDensity, currentArmDistance);
    }
}
