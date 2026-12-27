using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Audio;

internal enum UiSfxKindV2
{
    Click,
    Confirm,
    Settle,
    Research,
    EndTurn,
    Undo,
    Error,
}

/// <summary>
/// Lightweight procedural audio service using Godot's AudioStreamGenerator.
/// Zero external audio files, zero copyright risk, safe in headless/capture runs.
/// </summary>
internal sealed partial class AudioV2Service : Node
{
    private const float SampleRate = 22050f;

    private AudioStreamPlayer? _ambientPlayer;
    private AudioStreamGeneratorPlayback? _ambientPlayback;
    private AudioStreamPlayer? _sfxPlayer;
    private AudioStreamGeneratorPlayback? _sfxPlayback;

    private float _volume = 0.55f;
    private bool _muted;
    private bool _isSpaceAmbience;
    private double _ambientPhase;
    private double _ambientPhase2;
    private uint _noiseState = 0x9E37_79B9u;
    private float _windFilter;

    private float _sfxFreqA;
    private float _sfxFreqB;
    private float _sfxDuration;
    private float _sfxElapsed;
    private double _sfxPhase;

    public float Volume => _volume;
    public bool IsMuted => _muted;

    public override void _Ready()
    {
        Name = "AudioV2Service";

        var ambStream = new AudioStreamGenerator
        {
            MixRate = SampleRate,
            BufferLength = 0.25f,
        };
        _ambientPlayer = new AudioStreamPlayer
        {
            Name = "AmbientGenPlayerV2",
            Stream = ambStream,
            VolumeDb = -16f,
        };
        AddChild(_ambientPlayer);
        _ambientPlayer.Play();
        _ambientPlayback = _ambientPlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;

        var sfxStream = new AudioStreamGenerator
        {
            MixRate = SampleRate,
            BufferLength = 0.18f,
        };
        _sfxPlayer = new AudioStreamPlayer
        {
            Name = "UiSfxGenPlayerV2",
            Stream = sfxStream,
            VolumeDb = -10f,
        };
        AddChild(_sfxPlayer);
        _sfxPlayer.Play();
        _sfxPlayback = _sfxPlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;

        ApplyVolume();
    }

    public void SetVolume(float volume01)
    {
        _volume = Mathf.Clamp(volume01, 0f, 1f);
        ApplyVolume();
    }

    public void SetMuted(bool muted)
    {
        _muted = muted;
        ApplyVolume();
    }

    public void SetAmbienceForScale(SceneScaleV2 scale)
    {
        _isSpaceAmbience = scale is SceneScaleV2.SolarSystem or SceneScaleV2.Galaxy;
    }

    public void PlayUiSfx(UiSfxKindV2 kind)
    {
        if (_muted || _volume <= 0.005f) return;

        (_sfxFreqA, _sfxFreqB, _sfxDuration) = kind switch
        {
            UiSfxKindV2.Confirm => (523.25f, 659.25f, 0.12f),
            UiSfxKindV2.Settle => (392.00f, 587.33f, 0.22f),
            UiSfxKindV2.Research => (440.00f, 880.00f, 0.24f),
            UiSfxKindV2.EndTurn => (349.23f, 440.00f, 0.16f),
            UiSfxKindV2.Undo => (480.00f, 360.00f, 0.11f),
            UiSfxKindV2.Error => (220.00f, 175.00f, 0.14f),
            _ => (620.00f, 700.00f, 0.06f),
        };
        _sfxElapsed = 0f;
        _sfxPhase = 0.0;
    }

    public override void _Process(double delta)
    {
        if (_muted || _volume <= 0.005f) return;

        FillAmbientBuffer();
        FillSfxBuffer();
    }

    private void ApplyVolume()
    {
        bool silent = _muted || _volume <= 0.005f;
        float ambDb = silent ? -80f : Mathf.LinearToDb(_volume * 0.14f);
        float sfxDb = silent ? -80f : Mathf.LinearToDb(_volume * 0.26f);

        if (_ambientPlayer is not null) _ambientPlayer.VolumeDb = ambDb;
        if (_sfxPlayer is not null) _sfxPlayer.VolumeDb = sfxDb;
    }

    private void FillAmbientBuffer()
    {
        if (_ambientPlayback is null) return;
        int frames = _ambientPlayback.GetFramesAvailable();
        if (frames <= 0) return;

        int toPush = Math.Min(frames, 1024);
        for (int i = 0; i < toPush; i++)
        {
            float sample;
            if (_isSpaceAmbience)
            {
                // Subtle cosmic harmonic hum (55 Hz + 82.4 Hz)
                _ambientPhase += 55.0 / SampleRate;
                _ambientPhase2 += 82.41 / SampleRate;
                if (_ambientPhase > 1.0) _ambientPhase -= 1.0;
                if (_ambientPhase2 > 1.0) _ambientPhase2 -= 1.0;
                float s1 = MathF.Sin((float)(_ambientPhase * Math.Tau));
                float s2 = MathF.Sin((float)(_ambientPhase2 * Math.Tau)) * 0.45f;
                sample = (s1 + s2) * 0.18f;
            }
            else
            {
                // Soft Nordic breeze (low-pass filtered noise) + occasional gentle hearth warmth
                float white = NextNoise();
                _windFilter = (_windFilter * 0.965f) + (white * 0.035f);
                _ambientPhase += 0.22 / SampleRate;
                if (_ambientPhase > 1.0) _ambientPhase -= 1.0;
                float gust = 0.65f + (0.35f * MathF.Sin((float)(_ambientPhase * Math.Tau)));
                sample = _windFilter * gust * 0.45f;
            }

            _ambientPlayback.PushFrame(new Vector2(sample, sample));
        }
    }

    private void FillSfxBuffer()
    {
        if (_sfxPlayback is null) return;
        int frames = _sfxPlayback.GetFramesAvailable();
        if (frames <= 0) return;

        int toPush = Math.Min(frames, 512);
        for (int i = 0; i < toPush; i++)
        {
            if (_sfxElapsed >= _sfxDuration)
            {
                _sfxPlayback.PushFrame(Vector2.Zero);
                continue;
            }

            float t = _sfxElapsed / MathF.Max(_sfxDuration, 0.001f);
            float freq = t < 0.45f ? _sfxFreqA : _sfxFreqB;
            float env = MathF.Sin(t * MathF.PI) * (1f - (t * 0.45f));
            _sfxPhase += freq / SampleRate;
            if (_sfxPhase > 1.0) _sfxPhase -= 1.0;

            float s = MathF.Sin((float)(_sfxPhase * Math.Tau)) * env * 0.42f;
            _sfxPlayback.PushFrame(new Vector2(s, s));
            _sfxElapsed += 1f / SampleRate;
        }
    }

    private float NextNoise()
    {
        uint x = _noiseState;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _noiseState = x;
        return ((x & 0xFFFFu) / 32768f) - 1f;
    }
}
