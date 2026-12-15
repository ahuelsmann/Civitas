using System.Buffers.Binary;
using Civitas.Application.Audio;
using Civitas.Application.Settings;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Godot 4.7.2 audio backend managing <c>Master</c>, <c>Music</c>, <c>Ambience</c>, and <c>Sfx</c>
/// buses, dual-layer (+ retiring fade slot) ambience crossfading, dedicated music looping,
/// and pooled zero-allocation SFX playback.
/// </summary>
internal sealed partial class GodotAudioService : Node, IAudioService
{
    private const int AmbienceSlotCount = 4;
    private const int SfxPoolSize = 8;
    private const float MinVolumeDb = -80.0f;
    private const float AmbienceBaseDb = -4.0f;
    private const float MusicBaseDb = -7.0f;
    private const double UiClickDebounceSeconds = 0.035;

    private static readonly (AmbienceKind Kind, string ResourcePath)[] AmbienceManifest =
    [
        (AmbienceKind.GalaxySpace, "res://assets/audio/ambience_galaxy_space.wav"),
        (AmbienceKind.StarSystemDrone, "res://assets/audio/ambience_star_system.wav"),
        (AmbienceKind.PlanetOcean, "res://assets/audio/ambience_ocean_waves.wav"),
        (AmbienceKind.PlanetForest, "res://assets/audio/ambience_forest_breeze.wav"),
        (AmbienceKind.PlanetDesert, "res://assets/audio/ambience_desert_wind.wav"),
        (AmbienceKind.PlanetArctic, "res://assets/audio/ambience_arctic_wind.wav"),
        (AmbienceKind.PlanetLava, "res://assets/audio/ambience_volcanic_lava.wav"),
        (AmbienceKind.PlanetCrystal, "res://assets/audio/ambience_crystal_chimes.wav"),
        (AmbienceKind.PlanetBioAlien, "res://assets/audio/ambience_bio_alien.wav"),
        (AmbienceKind.PlanetMoonSilence, "res://assets/audio/ambience_moon_silence.wav"),
        (AmbienceKind.CitySettlement, "res://assets/audio/ambience_city_settlement.wav"),
    ];

    private static readonly (AudioCue Cue, string ResourcePath, float VolumeDb)[] SfxManifest =
    [
        (AudioCue.UiClick, "res://assets/audio/sfx_ui_click.wav", -6.0f),
        (AudioCue.ScaleTransition, "res://assets/audio/sfx_scale_transition.wav", -4.0f),
        (AudioCue.UnitSelect, "res://assets/audio/sfx_unit_select.wav", -4.0f),
        (AudioCue.UnitMove, "res://assets/audio/sfx_unit_move.wav", -3.0f),
        (AudioCue.Settle, "res://assets/audio/sfx_settle_chime.wav", -2.0f),
        (AudioCue.EndTurn, "res://assets/audio/sfx_end_turn.wav", -2.5f),
        (AudioCue.Build, "res://assets/audio/sfx_build_chime.wav", -3.0f),
        (AudioCue.TechUnlock, "res://assets/audio/sfx_settle_chime.wav", -3.0f),
    ];

    private const string MusicResourcePath = "res://assets/audio/music_civitas_theme.wav";

    private sealed class AmbienceSlot(AudioStreamPlayer player)
    {
        public AudioStreamPlayer Player { get; } = player;

        public AmbienceKind Kind { get; set; }

        public float CurrentWeight { get; set; }

        public float TargetWeight { get; set; }
    }

    private readonly AudioStream?[] _ambienceStreams = new AudioStream?[12];
    private readonly AudioStream?[] _sfxStreams = new AudioStream?[8];
    private readonly float[] _sfxVolumeDb = new float[8];
    private readonly AmbienceSlot[] _ambienceSlots = new AmbienceSlot[AmbienceSlotCount];
    private readonly AudioStreamPlayer[] _sfxPool = new AudioStreamPlayer[SfxPoolSize];

    private AudioStreamPlayer _musicPlayer = null!;
    private AudioStream? _musicStream;
    private UserSettings _latestSettings = UserSettings.Default;
    private AmbienceProfileState _pendingState;
    private float _crossfadeSeconds = AmbienceProfile.DefaultCrossfadeSeconds;
    private double _lastUiClickTimeSeconds = -1.0;
    private int _sfxPoolCursor;
    private bool _isReady;
    private bool _isMuted;

    public int LoadedAmbienceCount { get; private set; }

    public static int TotalAmbienceCount => AmbienceManifest.Length;

    public int LoadedSfxCount { get; private set; }

    public static int TotalSfxCount => SfxManifest.Length;

    public bool HasMusicStream => _musicStream is not null;

    public bool IsMuted => _isMuted;

    public static void EnsureAudioBuses()
    {
        EnsureAudioBus("Music");
        EnsureAudioBus("Ambience");
        EnsureAudioBus("Sfx");
    }

    public override void _Ready()
    {
        EnsureAudioBuses();
        PreloadStreams();
        BuildPlayerNodes();
        _isReady = true;

        ApplySettings(_latestSettings);
        if (_musicStream is not null)
        {
            _musicPlayer.Stream = _musicStream;
            _musicPlayer.VolumeDb = MusicBaseDb;
            _musicPlayer.Play();
        }

        if (_pendingState.Primary != AmbienceKind.None)
        {
            UpdateAmbienceState(in _pendingState);
        }

        GD.Print(
            $"GodotAudioService: Loaded {LoadedAmbienceCount}/{TotalAmbienceCount} ambience loops, " +
            $"music={(HasMusicStream ? "ok" : "missing")}, {LoadedSfxCount}/{TotalSfxCount} SFX cues; " +
            "buses=[Master, Music, Ambience, Sfx].");
    }

    public override void _Process(double delta)
    {
        if (!_isReady || delta <= 0.0)
        {
            return;
        }

        float dt = (float)delta;
        float tau = MathF.Max(0.05f, _crossfadeSeconds * 0.35f);
        float blend = 1.0f - MathF.Exp(-dt / tau);

        for (int i = 0; i < _ambienceSlots.Length; i++)
        {
            AmbienceSlot slot = _ambienceSlots[i];
            if (slot.Kind == AmbienceKind.None && slot.TargetWeight <= 0.0001f)
            {
                continue;
            }

            float nextWeight = slot.CurrentWeight + ((slot.TargetWeight - slot.CurrentWeight) * blend);
            if (MathF.Abs(slot.TargetWeight - nextWeight) <= 0.0005f)
            {
                nextWeight = slot.TargetWeight;
            }

            slot.CurrentWeight = nextWeight;
            if (slot.CurrentWeight <= 0.0005f && slot.TargetWeight <= 0.0005f)
            {
                slot.CurrentWeight = 0.0f;
                slot.Kind = AmbienceKind.None;
                if (slot.Player.Playing)
                {
                    slot.Player.Stop();
                }

                slot.Player.VolumeDb = MinVolumeDb;
                continue;
            }

            if (slot.Player.Stream is not null && !slot.Player.Playing)
            {
                slot.Player.Play();
            }

            slot.Player.VolumeDb = AmbienceBaseDb + Mathf.LinearToDb(MathF.Max(0.0001f, slot.CurrentWeight));
        }
    }

    public void PlayCue(AudioCue cue)
    {
        if (!_isReady || _isMuted)
        {
            return;
        }

        int index = (int)cue;
        if ((uint)index >= (uint)_sfxStreams.Length)
        {
            return;
        }

        if (cue == AudioCue.UiClick)
        {
            double nowSeconds = Time.GetTicksMsec() * 0.001;
            if (_lastUiClickTimeSeconds >= 0.0 && (nowSeconds - _lastUiClickTimeSeconds) < UiClickDebounceSeconds)
            {
                return;
            }

            _lastUiClickTimeSeconds = nowSeconds;
        }

        AudioStream? stream = _sfxStreams[index];
        if (stream is null)
        {
            return;
        }

        AudioStreamPlayer player = AcquireSfxPlayer();
        player.Stream = stream;
        player.VolumeDb = _sfxVolumeDb[index];
        player.Play();
    }

    public void UpdateAmbience(AmbienceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        UpdateAmbienceState(profile.ToState());
    }

    public void UpdateAmbienceState(in AmbienceProfileState state)
    {
        _pendingState = state;
        if (!_isReady)
        {
            return;
        }

        _crossfadeSeconds = MathF.Max(0.05f, state.CrossfadeSeconds);
        for (int i = 0; i < _ambienceSlots.Length; i++)
        {
            _ambienceSlots[i].TargetWeight = 0.0f;
        }

        AmbienceKind primaryKind = state.Primary;
        AmbienceKind? secondaryKind = state.Secondary;
        bool hasPrimary = primaryKind != AmbienceKind.None && state.PrimaryWeight > 0.0001f;
        bool hasSecondary = secondaryKind is { } sec &&
                            sec != AmbienceKind.None &&
                            sec != primaryKind &&
                            state.SecondaryWeight > 0.0001f;

        // Reserve already-playing slots for both incoming layers before evicting anything.
        AmbienceSlot? primarySlot = hasPrimary ? FindExistingAmbienceSlot(primaryKind, excludedSlot: null) : null;
        AmbienceSlot? secondarySlot = hasSecondary ? FindExistingAmbienceSlot(secondaryKind!.Value, excludedSlot: primarySlot) : null;

        if (hasPrimary)
        {
            primarySlot ??= AllocateAmbienceSlot(primaryKind, excludedA: secondarySlot, excludedB: null);
            if (primarySlot is not null)
            {
                primarySlot.TargetWeight = state.PrimaryWeight * state.TargetGain;
            }
        }

        if (hasSecondary)
        {
            secondarySlot ??= AllocateAmbienceSlot(secondaryKind!.Value, excludedA: primarySlot, excludedB: null);
            if (secondarySlot is not null)
            {
                secondarySlot.TargetWeight = state.SecondaryWeight * state.TargetGain;
            }
        }
    }

    public void ApplySettings(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _latestSettings = settings.Normalize();
        if (!IsInsideTree() && AudioServer.BusCount == 0)
        {
            return;
        }

        EnsureAudioBuses();
        ApplyAudioBusVolume("Master", _isMuted ? 0.0f : _latestSettings.MasterVolume);
        ApplyAudioBusVolume("Music", _latestSettings.MusicVolume);
        ApplyAudioBusVolume("Ambience", _latestSettings.SfxVolume);
        ApplyAudioBusVolume("Sfx", _latestSettings.SfxVolume);
    }

    public void SetMuted(bool muted)
    {
        _isMuted = muted;
        ApplySettings(_latestSettings);
    }

    public bool AreAllAssetsLoaded()
    {
        if (LoadedAmbienceCount != TotalAmbienceCount ||
            LoadedSfxCount != TotalSfxCount ||
            !HasMusicStream)
        {
            return false;
        }

        if (_musicStream is AudioStreamWav musicWav && !HasValidLoopBounds(musicWav, out _))
        {
            return false;
        }

        foreach ((AmbienceKind kind, _) in AmbienceManifest)
        {
            if (_ambienceStreams[(int)kind] is AudioStreamWav wav && !HasValidLoopBounds(wav, out _))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasValidLoopBounds(AudioStreamWav wav, out int maxFrameIndex)
    {
        int frameCount = wav.MixRate > 0 && wav.GetLength() > 0.0
            ? (int)Math.Round(wav.GetLength() * wav.MixRate)
            : 0;
        maxFrameIndex = frameCount - 1;
        return frameCount > 1 &&
               wav.LoopMode == AudioStreamWav.LoopModeEnum.Forward &&
               wav.LoopBegin >= 0 &&
               wav.LoopBegin < wav.LoopEnd &&
               wav.LoopEnd <= maxFrameIndex;
    }

    private AmbienceSlot? FindExistingAmbienceSlot(AmbienceKind kind, AmbienceSlot? excludedSlot)
    {
        for (int i = 0; i < _ambienceSlots.Length; i++)
        {
            AmbienceSlot candidate = _ambienceSlots[i];
            if (!ReferenceEquals(candidate, excludedSlot) && candidate.Kind == kind)
            {
                return candidate;
            }
        }

        return null;
    }

    private AmbienceSlot? AllocateAmbienceSlot(
        AmbienceKind kind,
        AmbienceSlot? excludedA,
        AmbienceSlot? excludedB)
    {
        AudioStream? stream = (uint)(int)kind < (uint)_ambienceStreams.Length
            ? _ambienceStreams[(int)kind]
            : null;
        if (stream is null)
        {
            return null;
        }

        AmbienceSlot? chosen = null;
        float lowestWeight = float.MaxValue;
        for (int i = 0; i < _ambienceSlots.Length; i++)
        {
            AmbienceSlot candidate = _ambienceSlots[i];
            if (ReferenceEquals(candidate, excludedA) || ReferenceEquals(candidate, excludedB))
            {
                continue;
            }

            if (candidate.Kind == AmbienceKind.None)
            {
                chosen = candidate;
                break;
            }

            if (candidate.CurrentWeight < lowestWeight)
            {
                lowestWeight = candidate.CurrentWeight;
                chosen = candidate;
            }
        }

        if (chosen is null)
        {
            return null;
        }

        chosen.Kind = kind;
        chosen.CurrentWeight = 0.0f;
        chosen.Player.Stream = stream;
        chosen.Player.VolumeDb = MinVolumeDb;
        chosen.Player.Play();
        return chosen;
    }

    private AudioStreamPlayer AcquireSfxPlayer()
    {
        for (int i = 0; i < _sfxPool.Length; i++)
        {
            int idx = (_sfxPoolCursor + i) % _sfxPool.Length;
            if (!_sfxPool[idx].Playing)
            {
                _sfxPoolCursor = (idx + 1) % _sfxPool.Length;
                return _sfxPool[idx];
            }
        }

        AudioStreamPlayer fallback = _sfxPool[_sfxPoolCursor];
        _sfxPoolCursor = (_sfxPoolCursor + 1) % _sfxPool.Length;
        return fallback;
    }

    private void PreloadStreams()
    {
        int loadedAmbience = 0;
        foreach ((AmbienceKind kind, string path) in AmbienceManifest)
        {
            AudioStream? stream = LoadWavStream(path, loop: true);
            _ambienceStreams[(int)kind] = stream;
            if (stream is not null)
            {
                loadedAmbience++;
            }
        }

        LoadedAmbienceCount = loadedAmbience;

        _musicStream = LoadWavStream(MusicResourcePath, loop: true);

        int loadedSfx = 0;
        foreach ((AudioCue cue, string path, float volumeDb) in SfxManifest)
        {
            AudioStream? stream = LoadWavStream(path, loop: false);
            int idx = (int)cue;
            _sfxStreams[idx] = stream;
            _sfxVolumeDb[idx] = volumeDb;
            if (stream is not null)
            {
                loadedSfx++;
            }
        }

        LoadedSfxCount = loadedSfx;
    }

    private void BuildPlayerNodes()
    {
        _musicPlayer = new AudioStreamPlayer
        {
            Name = "MusicPlayer",
            Bus = "Music",
            VolumeDb = MusicBaseDb,
        };
        AddChild(_musicPlayer);

        for (int i = 0; i < _ambienceSlots.Length; i++)
        {
            var player = new AudioStreamPlayer
            {
                Name = $"AmbiencePlayer_{i}",
                Bus = "Ambience",
                VolumeDb = MinVolumeDb,
            };
            AddChild(player);
            _ambienceSlots[i] = new AmbienceSlot(player);
        }

        for (int i = 0; i < _sfxPool.Length; i++)
        {
            var player = new AudioStreamPlayer
            {
                Name = $"SfxPlayer_{i}",
                Bus = "Sfx",
            };
            AddChild(player);
            _sfxPool[i] = player;
        }
    }

    private static AudioStream? LoadWavStream(string resourcePath, bool loop)
    {
        if (ResourceLoader.Exists(resourcePath))
        {
            AudioStream? imported = ResourceLoader.Load<AudioStream>(resourcePath);
            if (imported is AudioStreamWav importedWav)
            {
                if (loop && !HasValidLoopBounds(importedWav, out int maxFrameIndex))
                {
                    if (maxFrameIndex > 0 && importedWav.Duplicate() is AudioStreamWav cloned)
                    {
                        cloned.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                        cloned.LoopBegin = 0;
                        cloned.LoopEnd = maxFrameIndex;
                        return cloned;
                    }
                }

                return importedWav;
            }

            if (imported is not null)
            {
                return imported;
            }
        }

        byte[]? wavBytes = ReadResourceBytes(resourcePath);
        if (wavBytes is null)
        {
            GD.PushWarning($"GodotAudioService: Audio file not found at '{resourcePath}'.");
            return null;
        }

        if (!TryParsePcmWav(wavBytes, loop, out AudioStreamWav? wavStream, out string? error))
        {
            GD.PushWarning($"GodotAudioService: Failed to parse WAV '{resourcePath}': {error}");
            return null;
        }

        return wavStream;
    }

    private static byte[]? ReadResourceBytes(string resourcePath)
    {
        string globalPath = ProjectSettings.GlobalizePath(resourcePath);
        if (!string.IsNullOrWhiteSpace(globalPath) && File.Exists(globalPath))
        {
            return File.ReadAllBytes(globalPath);
        }

        if (Godot.FileAccess.FileExists(resourcePath))
        {
            return Godot.FileAccess.GetFileAsBytes(resourcePath);
        }

        return null;
    }

    private static bool TryParsePcmWav(
        byte[] bytes,
        bool loop,
        out AudioStreamWav? stream,
        out string? error)
    {
        stream = null;
        error = null;
        if (bytes.Length < 44)
        {
            error = "File shorter than 44-byte WAV header.";
            return false;
        }

        ReadOnlySpan<byte> span = bytes;
        if (BinaryPrimitives.ReadUInt32BigEndian(span[..4]) != 0x52494646u || // "RIFF"
            BinaryPrimitives.ReadUInt32BigEndian(span.Slice(8, 4)) != 0x57415645u) // "WAVE"
        {
            error = "Missing RIFF/WAVE header.";
            return false;
        }

        ushort audioFormat = 0;
        ushort channels = 0;
        uint sampleRate = 0;
        ushort bitsPerSample = 0;
        int dataOffset = -1;
        int dataLength = 0;

        int offset = 12;
        while (offset + 8 <= span.Length)
        {
            uint chunkId = BinaryPrimitives.ReadUInt32BigEndian(span.Slice(offset, 4));
            int chunkSize = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(offset + 4, 4));
            offset += 8;
            if (chunkSize < 0 || offset + chunkSize > span.Length)
            {
                error = "Corrupt WAV chunk length.";
                return false;
            }

            if (chunkId == 0x666D7420u && chunkSize >= 16) // "fmt "
            {
                audioFormat = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(offset, 2));
                channels = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(offset + 2, 2));
                sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(offset + 4, 4));
                bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(offset + 14, 2));
            }
            else if (chunkId == 0x64617461u) // "data"
            {
                dataOffset = offset;
                dataLength = chunkSize;
                break;
            }

            offset += chunkSize + (chunkSize & 1);
        }

        if (audioFormat != 1 || channels is < 1 or > 2 || bitsPerSample is not (8 or 16) || sampleRate == 0 || dataOffset < 0 || dataLength <= 0)
        {
            error = $"Unsupported WAV format (fmt={audioFormat}, ch={channels}, bits={bitsPerSample}, rate={sampleRate}).";
            return false;
        }

        byte[] pcmData = span.Slice(dataOffset, dataLength).ToArray();
        if (bitsPerSample == 8)
        {
            for (int i = 0; i < pcmData.Length; i++)
            {
                pcmData[i] ^= 0x80;
            }
        }

        int bytesPerFrame = channels * (bitsPerSample / 8);
        int frameCount = dataLength / bytesPerFrame;

        var wav = new AudioStreamWav
        {
            Format = bitsPerSample == 16 ? AudioStreamWav.FormatEnum.Format16Bits : AudioStreamWav.FormatEnum.Format8Bits,
            MixRate = (int)sampleRate,
            Stereo = channels == 2,
            Data = pcmData,
            LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled,
            LoopBegin = 0,
            LoopEnd = loop ? Math.Max(0, frameCount - 1) : 0,
        };

        stream = wav;
        return true;
    }

    private static void EnsureAudioBus(string busName)
    {
        if (AudioServer.GetBusIndex(busName) >= 0)
        {
            return;
        }

        int busIndex = AudioServer.BusCount;
        AudioServer.AddBus(busIndex);
        AudioServer.SetBusName(busIndex, busName);
        AudioServer.SetBusSend(busIndex, "Master");
    }

    private static void ApplyAudioBusVolume(string busName, float linearVolume)
    {
        int busIndex = AudioServer.GetBusIndex(busName);
        if (busIndex < 0)
        {
            return;
        }

        float clamped = Math.Clamp(linearVolume, UserSettings.MinVolume, UserSettings.MaxVolume);
        bool muted = clamped <= 0.0001f;
        AudioServer.SetBusMute(busIndex, muted);
        if (!muted)
        {
            AudioServer.SetBusVolumeDb(busIndex, Mathf.LinearToDb(clamped));
        }
    }
}
