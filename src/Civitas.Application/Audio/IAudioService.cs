using Civitas.Application.Settings;

namespace Civitas.Application.Audio;

/// <summary>
/// Engine-agnostic audio playback and mixing contract for UI/gameplay SFX cues,
/// scale- and biome-aware ambience crossfading, and live user volume settings.
/// </summary>
public interface IAudioService
{
    /// <summary>Gets whether all audio output is currently muted.</summary>
    bool IsMuted { get; }

    /// <summary>Plays a one-shot UI or gameplay sound effect cue.</summary>
    void PlayCue(AudioCue cue);

    /// <summary>Updates the target ambience profile for smooth crossfading.</summary>
    void UpdateAmbience(AmbienceProfile profile);

    /// <summary>Applies user volume settings immediately to the audio mixer.</summary>
    void ApplySettings(UserSettings settings);

    /// <summary>Mutes or unmutes audio output.</summary>
    void SetMuted(bool muted);
}

/// <summary>
/// No-op <see cref="IAudioService"/> implementation for headless tests and non-audio hosts.
/// </summary>
public sealed class NullAudioService : IAudioService
{
    /// <summary>Gets the shared singleton instance.</summary>
    public static NullAudioService Instance { get; } = new();

    private NullAudioService()
    {
    }

    /// <inheritdoc />
    public bool IsMuted { get; private set; }

    /// <inheritdoc />
    public void PlayCue(AudioCue cue)
    {
    }

    /// <inheritdoc />
    public void UpdateAmbience(AmbienceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
    }

    /// <inheritdoc />
    public void ApplySettings(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
    }

    /// <inheritdoc />
    public void SetMuted(bool muted)
    {
        IsMuted = muted;
    }
}
