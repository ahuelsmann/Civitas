namespace Civitas.Application.Audio;

/// <summary>
/// Allocation-free value representation of a resolved ambience mix state.
/// </summary>
public readonly record struct AmbienceProfileState(
    AmbienceKind Primary,
    float PrimaryWeight,
    AmbienceKind? Secondary,
    float SecondaryWeight,
    float TargetGain,
    float CrossfadeSeconds);

/// <summary>
/// Immutable target ambience state specifying primary/secondary looping channels,
/// normalized crossfade weights, target gain, and transition duration.
/// </summary>
public sealed record AmbienceProfile
{
    public const float DefaultCrossfadeSeconds = 0.85f;

    /// <summary>Gets a silent ambience profile with zero gain.</summary>
    public static AmbienceProfile Silent { get; } = new(
        AmbienceKind.None,
        primaryWeight: 0.0f,
        secondary: null,
        secondaryWeight: 0.0f,
        targetGain: 0.0f,
        crossfadeSeconds: DefaultCrossfadeSeconds);

    private AmbienceProfile(
        AmbienceKind primary,
        float primaryWeight,
        AmbienceKind? secondary,
        float secondaryWeight,
        float targetGain,
        float crossfadeSeconds)
    {
        Primary = primary;
        PrimaryWeight = primaryWeight;
        Secondary = secondary;
        SecondaryWeight = secondaryWeight;
        TargetGain = targetGain;
        CrossfadeSeconds = crossfadeSeconds;
    }

    /// <summary>Gets the primary looping ambience channel.</summary>
    public AmbienceKind Primary { get; }

    /// <summary>Gets the normalized linear weight of <see cref="Primary"/> in [0, 1].</summary>
    public float PrimaryWeight { get; }

    /// <summary>Gets the optional secondary blended ambience channel.</summary>
    public AmbienceKind? Secondary { get; }

    /// <summary>Gets the normalized linear weight of <see cref="Secondary"/> in [0, 1].</summary>
    public float SecondaryWeight { get; }

    /// <summary>Gets the overall zoom-modulated ambience gain multiplier in [0, 1].</summary>
    public float TargetGain { get; }

    /// <summary>Gets the smooth crossfade duration in seconds.</summary>
    public float CrossfadeSeconds { get; }

    /// <summary>Converts this profile to its value-type <see cref="AmbienceProfileState"/> representation.</summary>
    public AmbienceProfileState ToState() =>
        new(Primary, PrimaryWeight, Secondary, SecondaryWeight, TargetGain, CrossfadeSeconds);

    /// <summary>Creates a normalized <see cref="AmbienceProfileState"/> without heap allocation.</summary>
    public static AmbienceProfileState CreateState(
        AmbienceKind primary,
        float primaryWeight = 1.0f,
        AmbienceKind? secondary = null,
        float secondaryWeight = 0.0f,
        float targetGain = 1.0f,
        float crossfadeSeconds = DefaultCrossfadeSeconds)
    {
        float safePrimaryWeight = ClampUnit(primaryWeight, fallback: 1.0f);
        float safeSecondaryWeight = ClampUnit(secondaryWeight, fallback: 0.0f);
        float safeTargetGain = ClampUnit(targetGain, fallback: 1.0f);
        float safeCrossfade = float.IsFinite(crossfadeSeconds) ? Math.Clamp(crossfadeSeconds, 0.0f, 10.0f) : DefaultCrossfadeSeconds;

        if (primary == AmbienceKind.None || safePrimaryWeight <= 0.0f)
        {
            if (secondary is { } sec && sec != AmbienceKind.None && safeSecondaryWeight > 0.0f)
            {
                return new AmbienceProfileState(sec, safeSecondaryWeight, null, 0.0f, safeTargetGain, safeCrossfade);
            }

            return new AmbienceProfileState(AmbienceKind.None, 0.0f, null, 0.0f, 0.0f, safeCrossfade);
        }

        if (secondary is null ||
            secondary.Value == AmbienceKind.None ||
            secondary.Value == primary ||
            safeSecondaryWeight <= 0.0001f)
        {
            return new AmbienceProfileState(primary, safePrimaryWeight, null, 0.0f, safeTargetGain, safeCrossfade);
        }

        return new AmbienceProfileState(primary, safePrimaryWeight, secondary.Value, safeSecondaryWeight, safeTargetGain, safeCrossfade);
    }

    /// <summary>
    /// Creates a normalized <see cref="AmbienceProfile"/> with clamped finite weights and deduplicated channels.
    /// </summary>
    public static AmbienceProfile Create(
        AmbienceKind primary,
        float primaryWeight = 1.0f,
        AmbienceKind? secondary = null,
        float secondaryWeight = 0.0f,
        float targetGain = 1.0f,
        float crossfadeSeconds = DefaultCrossfadeSeconds)
    {
        AmbienceProfileState state = CreateState(
            primary,
            primaryWeight,
            secondary,
            secondaryWeight,
            targetGain,
            crossfadeSeconds);
        return new AmbienceProfile(
            state.Primary,
            state.PrimaryWeight,
            state.Secondary,
            state.SecondaryWeight,
            state.TargetGain,
            state.CrossfadeSeconds);
    }

    private static float ClampUnit(float value, float fallback) =>
        float.IsFinite(value) ? Math.Clamp(value, 0.0f, 1.0f) : fallback;
}
