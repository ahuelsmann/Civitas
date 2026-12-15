#!/usr/bin/env python3
"""
Procedural DSP Audio Asset Generator for Civitas (#48).

Generates warm, musical, seamless-looping WAV ambience tracks, an atmospheric
strategy theme music loop, and crisp UI/gameplay SFX into
src/Civitas.Client/assets/audio/ using pure Python + numpy.
"""

from __future__ import annotations

import math
import wave
from pathlib import Path
import numpy as np

REPO_ROOT = Path(__file__).resolve().parents[2]
OUTPUT_DIR = REPO_ROOT / "src" / "Civitas.Client" / "assets" / "audio"

SR = 22050


def quantize_loop_freq(freq_hz: float, duration_s: float) -> float:
    """Snap frequency to an integer cycle count over duration_s for seamless phase-locked looping."""
    cycles = max(1, round(freq_hz * duration_s))
    return cycles / duration_s


def pink_noise(rng: np.random.Generator, n_samples: int) -> np.ndarray:
    """Generate smooth 1/f pink noise via Voss-McCartney / spectral shaping."""
    white = rng.standard_normal(n_samples)
    spectrum = np.fft.rfft(white)
    freqs = np.fft.rfftfreq(n_samples, d=1.0 / SR)
    # 1 / sqrt(f) amplitude shaping with gentle sub-20Hz roll-off
    scale = 1.0 / np.sqrt(np.maximum(freqs, 18.0))
    scale[0] = 0.0
    pink = np.fft.irfft(spectrum * scale, n=n_samples)
    std = np.std(pink)
    return pink / (std if std > 1e-8 else 1.0)


def fft_bandpass(x: np.ndarray, low_hz: float | None, high_hz: float | None, order: float = 2.0) -> np.ndarray:
    """Smooth zero-phase Butterworth-like frequency-domain filter."""
    n = len(x)
    freqs = np.fft.rfftfreq(n, d=1.0 / SR)
    gain = np.ones_like(freqs)
    if low_hz is not None and low_hz > 0.0:
        gain *= 1.0 / np.sqrt(1.0 + (low_hz / np.maximum(freqs, 1e-3)) ** (2.0 * order))
        gain[0] = 0.0
    if high_hz is not None and high_hz > 0.0:
        gain *= 1.0 / np.sqrt(1.0 + (freqs / high_hz) ** (2.0 * order))
    return np.fft.irfft(np.fft.rfft(x) * gain, n=n)


def loop_crossfade(signal_with_tail: np.ndarray, target_samples: int, fade_samples: int) -> np.ndarray:
    """Fold tail overlap into head using equal-power raised-cosine crossfade for seamless noise loops."""
    if len(signal_with_tail) < target_samples + fade_samples:
        raise ValueError("Signal buffer too short for requested loop crossfade.")
    body = signal_with_tail[:target_samples].copy()
    tail = signal_with_tail[target_samples : target_samples + fade_samples]
    theta = np.linspace(0.0, math.pi * 0.5, fade_samples, endpoint=False)
    fade_in = np.sin(theta)
    fade_out = np.cos(theta)
    body[:fade_samples] = body[:fade_samples] * fade_in + tail * fade_out
    return body


def soft_clip_and_normalize(x: np.ndarray, peak_db: float = -8.0, drive: float = 1.2) -> np.ndarray:
    """Remove DC offset, apply gentle tape-style soft clipping, and normalize to target peak dBFS."""
    y = x - np.mean(x)
    if drive > 0.0:
        y = np.tanh(y * drive) / math.tanh(drive)
    peak = float(np.max(np.abs(y)))
    if peak > 1e-8:
        target_amp = 10.0 ** (peak_db / 20.0)
        y = y * (target_amp / peak)
    return y


def apply_oneshot_envelope(x: np.ndarray, attack_s: float = 0.005, release_s: float = 0.04) -> np.ndarray:
    """Apply smooth raised-cosine attack and release fades to guarantee click-free one-shot SFX."""
    y = x.copy()
    n = len(y)
    a = min(n // 3, max(1, int(attack_s * SR)))
    r = min(n // 2, max(1, int(release_s * SR)))
    y[:a] *= 0.5 * (1.0 - np.cos(np.linspace(0.0, math.pi, a, endpoint=False)))
    y[-r:] *= 0.5 * (1.0 + np.cos(np.linspace(0.0, math.pi, r, endpoint=True)))
    return y


def write_wav_mono(path: Path, samples: np.ndarray) -> None:
    if not np.all(np.isfinite(samples)):
        raise ValueError(f"Non-finite samples detected for {path.name}")
    clipped = np.clip(samples, -0.999, 0.999)
    pcm = (clipped * 32767.0).astype("<i2")
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())


def write_wav_stereo(path: Path, left: np.ndarray, right: np.ndarray) -> None:
    if not np.all(np.isfinite(left)) or not np.all(np.isfinite(right)):
        raise ValueError(f"Non-finite stereo samples detected for {path.name}")
    interleaved = np.empty(len(left) * 2, dtype="<i2")
    interleaved[0::2] = (np.clip(left, -0.999, 0.999) * 32767.0).astype("<i2")
    interleaved[1::2] = (np.clip(right, -0.999, 0.999) * 32767.0).astype("<i2")
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(interleaved.tobytes())


def warm_pad_voice(t: np.ndarray, duration_s: float, base_hz: float, lfo_cycles: int, detune: float = 0.004) -> np.ndarray:
    """Generate a lush, phase-locked warm analog pad voice with subtle slow chorus shimmer."""
    f1 = quantize_loop_freq(base_hz, duration_s)
    f2 = quantize_loop_freq(base_hz * (1.0 + detune), duration_s)
    f3 = quantize_loop_freq(base_hz * (1.0 - detune), duration_s)
    f_oct = quantize_loop_freq(base_hz * 2.0, duration_s)
    lfo = 0.72 + 0.28 * np.sin(2.0 * math.pi * (lfo_cycles / duration_s) * t)
    voice = (
        0.48 * np.sin(2.0 * math.pi * f1 * t)
        + 0.24 * np.sin(2.0 * math.pi * f2 * t + 0.7)
        + 0.24 * np.sin(2.0 * math.pi * f3 * t + 1.9)
        + 0.14 * lfo * np.sin(2.0 * math.pi * f_oct * t + 0.4)
    )
    return voice * lfo


def synth_galaxy_space(rng: np.random.Generator) -> np.ndarray:
    duration_s = 12.0
    n = int(duration_s * SR)
    t = np.arange(n, dtype=np.float64) / SR
    # D2, A2, F3, C4, E4 lush deep-space Dm9 pad
    notes = [(73.42, 1, 1.0), (110.00, 2, 0.75), (174.61, 1, 0.55), (261.63, 3, 0.35), (329.63, 2, 0.24)]
    pad = np.zeros(n, dtype=np.float64)
    for idx, (freq, lfo_cyc, amp) in enumerate(notes):
        pad += amp * warm_pad_voice(t, duration_s, freq, lfo_cyc + idx % 2, detune=0.0035)
    # Soft cosmic air bed
    fade = int(2.0 * SR)
    air = fft_bandpass(pink_noise(rng, n + fade), low_hz=90.0, high_hz=680.0, order=2.0)
    air_loop = loop_crossfade(air, n, fade) * 0.08
    return soft_clip_and_normalize(pad * 0.35 + air_loop, peak_db=-10.0, drive=1.15)


def synth_star_system(rng: np.random.Generator) -> np.ndarray:
    duration_s = 12.0
    n = int(duration_s * SR)
    t = np.arange(n, dtype=np.float64) / SR
    # A2, E3, G3, B3, D4 luminous orbital Am11 pad
    notes = [(110.00, 1, 0.9), (164.81, 2, 0.7), (196.00, 3, 0.5), (246.94, 2, 0.38), (293.66, 4, 0.22)]
    pad = np.zeros(n, dtype=np.float64)
    for freq, lfo_cyc, amp in notes:
        pad += amp * warm_pad_voice(t, duration_s, freq, lfo_cyc, detune=0.0045)
    # Subtle solar-wind shimmer
    fade = int(2.0 * SR)
    shimmer = fft_bandpass(pink_noise(rng, n + fade), low_hz=260.0, high_hz=1450.0, order=2.0)
    shimmer_loop = loop_crossfade(shimmer, n, fade) * 0.07
    return soft_clip_and_normalize(pad * 0.34 + shimmer_loop, peak_db=-10.0, drive=1.15)


def synth_ocean_waves(rng: np.random.Generator) -> np.ndarray:
    duration_s = 10.0
    n = int(duration_s * SR)
    fade = int(2.0 * SR)
    total = n + fade
    t_total = np.arange(total, dtype=np.float64) / SR

    raw = pink_noise(rng, total)
    deep_swell = fft_bandpass(raw, low_hz=45.0, high_hz=420.0, order=2.0)
    foam = fft_bandpass(pink_noise(rng, total), low_hz=450.0, high_hz=2400.0, order=1.5)

    # Two overlapping wave cycles (2 cycles and 3 cycles in 10s -> periodic with duration_s!)
    w1 = 0.5 + 0.5 * np.sin(2.0 * math.pi * (2.0 / duration_s) * t_total)
    w2 = 0.5 + 0.5 * np.sin(2.0 * math.pi * (3.0 / duration_s) * t_total + 1.7)
    swell_env = 0.35 + 0.45 * (w1 ** 1.6) + 0.25 * (w2 ** 2.0)
    foam_env = 0.12 + 0.45 * (w1 ** 3.0) + 0.25 * (w2 ** 3.2)

    combined = deep_swell * swell_env * 0.75 + foam * foam_env * 0.22
    looped = loop_crossfade(combined, n, fade)
    return soft_clip_and_normalize(looped, peak_db=-10.0, drive=1.1)


def synth_forest_breeze(rng: np.random.Generator) -> np.ndarray:
    duration_s = 10.0
    n = int(duration_s * SR)
    fade = int(2.0 * SR)
    total = n + fade
    t_total = np.arange(total, dtype=np.float64) / SR

    breeze_raw = pink_noise(rng, total)
    canopy = fft_bandpass(breeze_raw, low_hz=180.0, high_hz=1350.0, order=1.8)
    gust_lfo = 0.58 + 0.28 * np.sin(2.0 * math.pi * (2.0 / duration_s) * t_total + 0.4) + 0.14 * np.sin(2.0 * math.pi * (5.0 / duration_s) * t_total)
    looped = loop_crossfade(canopy * gust_lfo, n, fade) * 0.55

    # Soft, warm distant birdsong phrases placed safely inside [1.0s, 8.5s] so loop boundaries stay clean
    birds = np.zeros(n, dtype=np.float64)
    chirp_specs = [
        (1.4, 1760.0, 2093.0, 0.09, 0.14),
        (1.56, 2093.0, 2349.0, 0.08, 0.11),
        (3.8, 1568.0, 1975.0, 0.11, 0.12),
        (4.02, 1975.0, 1760.0, 0.12, 0.10),
        (6.4, 2217.0, 2637.0, 0.08, 0.11),
        (6.55, 2489.0, 2217.0, 0.10, 0.10),
        (8.1, 1661.0, 2093.0, 0.10, 0.12),
    ]
    for start_s, f_start, f_end, dur_s, amp in chirp_specs:
        i0 = int(start_s * SR)
        m = int(dur_s * SR)
        if i0 + m >= n:
            continue
        lt = np.arange(m, dtype=np.float64) / SR
        u = lt / dur_s
        inst_freq = f_start + (f_end - f_start) * (0.5 - 0.5 * np.cos(math.pi * u))
        phase = 2.0 * math.pi * np.cumsum(inst_freq) / SR
        env = np.sin(math.pi * u) ** 1.4
        birds[i0 : i0 + m] += amp * env * (0.85 * np.sin(phase) + 0.15 * np.sin(2.0 * phase))

    return soft_clip_and_normalize(looped + birds * 0.45, peak_db=-10.5, drive=1.1)


def synth_desert_wind(rng: np.random.Generator) -> np.ndarray:
    duration_s = 10.0
    n = int(duration_s * SR)
    fade = int(2.0 * SR)
    total = n + fade
    t_total = np.arange(total, dtype=np.float64) / SR

    raw = pink_noise(rng, total)
    warm_bed = fft_bandpass(raw, low_hz=120.0, high_hz=620.0, order=2.0)
    sand_sweep = fft_bandpass(pink_noise(rng, total), low_hz=500.0, high_hz=1750.0, order=2.2)

    gust1 = 0.45 + 0.45 * np.sin(2.0 * math.pi * (1.0 / duration_s) * t_total + 0.3)
    gust2 = 0.35 + 0.45 * np.sin(2.0 * math.pi * (3.0 / duration_s) * t_total + 2.1)
    combined = warm_bed * (0.55 + 0.45 * gust1) + sand_sweep * (0.12 + 0.26 * (gust2 ** 2))
    looped = loop_crossfade(combined, n, fade)
    return soft_clip_and_normalize(looped, peak_db=-10.5, drive=1.15)


def synth_arctic_wind(rng: np.random.Generator) -> np.ndarray:
    duration_s = 10.0
    n = int(duration_s * SR)
    fade = int(2.0 * SR)
    total = n + fade
    t_total = np.arange(total, dtype=np.float64) / SR

    wind_low = fft_bandpass(pink_noise(rng, total), low_hz=160.0, high_hz=900.0, order=2.0)
    wind_crisp = fft_bandpass(pink_noise(rng, total), low_hz=900.0, high_hz=3200.0, order=1.8)
    gust = np.maximum(
        0.05,
        0.46
        + 0.32 * np.sin(2.0 * math.pi * (2.0 / duration_s) * t_total)
        + 0.18 * np.sin(2.0 * math.pi * (3.0 / duration_s) * t_total + 1.1),
    )
    wind_loop = loop_crossfade(wind_low * gust * 0.65 + wind_crisp * (gust ** 1.5) * 0.25, n, fade)

    # Subtle icy harmonic frost shimmer
    t = np.arange(n, dtype=np.float64) / SR
    shimmer = (
        0.045 * warm_pad_voice(t, duration_s, 587.33, 2, detune=0.002)
        + 0.030 * warm_pad_voice(t, duration_s, 880.00, 3, detune=0.002)
    )
    return soft_clip_and_normalize(wind_loop + shimmer, peak_db=-10.5, drive=1.1)


def synth_volcanic_lava(rng: np.random.Generator) -> np.ndarray:
    duration_s = 10.0
    n = int(duration_s * SR)
    fade = int(2.0 * SR)
    total = n + fade
    t_total = np.arange(total, dtype=np.float64) / SR

    rumble = fft_bandpass(pink_noise(rng, total), low_hz=28.0, high_hz=165.0, order=2.5)
    magma_hiss = fft_bandpass(pink_noise(rng, total), low_hz=180.0, high_hz=720.0, order=2.0)
    pulse = 0.60 + 0.40 * np.sin(2.0 * math.pi * (2.0 / duration_s) * t_total + 0.8)
    looped = loop_crossfade(rumble * pulse * 0.90 + magma_hiss * 0.16, n, fade)

    # Subtle sub-harmonic geothermal drone
    t = np.arange(n, dtype=np.float64) / SR
    sub = 0.22 * warm_pad_voice(t, duration_s, 55.0, 1, detune=0.006)
    return soft_clip_and_normalize(looped + sub, peak_db=-9.5, drive=1.25)


def synth_crystal_chimes(rng: np.random.Generator) -> np.ndarray:
    duration_s = 12.0
    n = int(duration_s * SR)
    t = np.arange(n, dtype=np.float64) / SR

    # Ethereal Lydian glass pad
    bed = (
        0.35 * warm_pad_voice(t, duration_s, 220.0, 1, detune=0.0025)
        + 0.28 * warm_pad_voice(t, duration_s, 329.63, 2, detune=0.0025)
        + 0.20 * warm_pad_voice(t, duration_s, 493.88, 3, detune=0.0025)
    )

    # Gentle crystal bell chimes wrapped modulo n so tails loop seamlessly!
    chimes = np.zeros(n, dtype=np.float64)
    events = [
        (0.6, 659.25, 0.22),
        (2.1, 987.77, 0.18),
        (3.7, 739.99, 0.20),
        (5.4, 1174.66, 0.15),
        (7.2, 880.00, 0.21),
        (8.9, 1318.51, 0.14),
        (10.3, 987.77, 0.17),
    ]
    bell_len = int(3.2 * SR)
    bt = np.arange(bell_len, dtype=np.float64) / SR
    attack = np.minimum(1.0, bt / 0.012)
    for start_s, freq, amp in events:
        bell = amp * attack * (
            0.70 * np.sin(2.0 * math.pi * freq * bt) * np.exp(-bt * 1.4)
            + 0.25 * np.sin(2.0 * math.pi * freq * 2.0 * bt) * np.exp(-bt * 2.3)
            + 0.08 * np.sin(2.0 * math.pi * freq * 3.01 * bt) * np.exp(-bt * 3.6)
        )
        i0 = int(start_s * SR)
        idx = (np.arange(bell_len) + i0) % n
        chimes[idx] += bell

    fade = int(2.0 * SR)
    air = loop_crossfade(fft_bandpass(pink_noise(rng, n + fade), 400.0, 2200.0, 1.8), n, fade) * 0.05
    return soft_clip_and_normalize(bed * 0.35 + chimes * 0.55 + air, peak_db=-10.0, drive=1.1)


def synth_bio_alien(rng: np.random.Generator) -> np.ndarray:
    duration_s = 12.0
    n = int(duration_s * SR)
    t = np.arange(n, dtype=np.float64) / SR

    # Bioluminescent pulsing whole-tone / Lydian-dominant pad
    pulse1 = 0.55 + 0.45 * np.sin(2.0 * math.pi * (3.0 / duration_s) * t)
    pulse2 = 0.55 + 0.45 * np.sin(2.0 * math.pi * (4.0 / duration_s) * t + 1.2)
    pad = (
        0.42 * pulse1 * warm_pad_voice(t, duration_s, 130.81, 2, detune=0.005)
        + 0.30 * pulse2 * warm_pad_voice(t, duration_s, 185.00, 3, detune=0.005)
        + 0.24 * pulse1 * warm_pad_voice(t, duration_s, 293.66, 4, detune=0.004)
    )

    # Organic resonant spore droplets (wrapped modulo n)
    drops = np.zeros(n, dtype=np.float64)
    drop_len = int(0.45 * SR)
    dt = np.arange(drop_len, dtype=np.float64) / SR
    for start_s, f0 in [(1.2, 420.0), (2.9, 560.0), (4.8, 370.0), (6.7, 630.0), (8.5, 490.0), (10.4, 530.0)]:
        freq_sweep = f0 * (1.0 + 0.35 * (dt / 0.45))
        phase = 2.0 * math.pi * np.cumsum(freq_sweep) / SR
        env = np.minimum(1.0, dt / 0.008) * np.exp(-dt * 9.0)
        sig = 0.16 * env * np.sin(phase)
        idx = (np.arange(drop_len) + int(start_s * SR)) % n
        drops[idx] += sig

    fade = int(2.0 * SR)
    mist = loop_crossfade(fft_bandpass(pink_noise(rng, n + fade), 140.0, 950.0, 2.0), n, fade) * 0.07
    return soft_clip_and_normalize(pad * 0.38 + drops + mist, peak_db=-10.0, drive=1.15)


def synth_moon_silence(rng: np.random.Generator) -> np.ndarray:
    duration_s = 10.0
    n = int(duration_s * SR)
    t = np.arange(n, dtype=np.float64) / SR
    # Hushed, gentle lunar cosmic stillness
    hum = 0.50 * warm_pad_voice(t, duration_s, 65.41, 1, detune=0.002) + 0.25 * warm_pad_voice(t, duration_s, 130.81, 2, detune=0.002)
    fade = int(2.0 * SR)
    dust = loop_crossfade(fft_bandpass(pink_noise(rng, n + fade), 60.0, 280.0, 2.2), n, fade) * 0.06
    return soft_clip_and_normalize(hum * 0.30 + dust, peak_db=-16.0, drive=1.05)


def synth_city_settlement(rng: np.random.Generator) -> np.ndarray:
    duration_s = 10.0
    n = int(duration_s * SR)
    fade = int(2.0 * SR)
    total = n + fade
    t_total = np.arange(total, dtype=np.float64) / SR

    # Warm hearth / gentle acoustic town murmur
    murmur_low = fft_bandpass(pink_noise(rng, total), low_hz=110.0, high_hz=480.0, order=2.0)
    murmur_mid = fft_bandpass(pink_noise(rng, total), low_hz=350.0, high_hz=1100.0, order=1.8)
    swell = 0.72 + 0.28 * np.sin(2.0 * math.pi * (2.0 / duration_s) * t_total + 0.5)
    bed = loop_crossfade(murmur_low * 0.55 + murmur_mid * swell * 0.25, n, fade)

    t = np.arange(n, dtype=np.float64) / SR
    hearth = (
        0.22 * warm_pad_voice(t, duration_s, 146.83, 1, detune=0.003)
        + 0.16 * warm_pad_voice(t, duration_s, 220.00, 2, detune=0.003)
    )
    return soft_clip_and_normalize(bed * 0.45 + hearth * 0.32, peak_db=-11.5, drive=1.1)


def synth_music_theme() -> tuple[np.ndarray, np.ndarray]:
    """
    Calm, pleasant atmospheric 4X strategy theme (D Dorian / Fmaj7 -> Cadd9 -> Dm9 -> Asus4/A)
    at 60 BPM (16 beats = 16s or 32 beats = 32s; we use 24.0s = 6 four-beat bars at 60 BPM).
    Exact periodic 24s seamless stereo loop!
    """
    duration_s = 24.0
    n = int(duration_s * SR)
    t = np.arange(n, dtype=np.float64) / SR

    # 6 bars x 4s each = 24s (slow, spacious 60 BPM)
    chords = [
        (0.0, 4.0, [146.83, 220.00, 261.63, 329.63]),   # Dm9
        (4.0, 4.0, [174.61, 220.00, 261.63, 329.63]),   # Fmaj7
        (8.0, 4.0, [130.81, 196.00, 261.63, 293.66]),   # Cadd9
        (12.0, 4.0, [110.00, 164.81, 220.00, 293.66]),  # Asus4 -> A
        (16.0, 4.0, [155.56, 233.08, 293.66, 349.23]),  # Bbmaj9-ish lift -> actually G/B -> Gm7/Bb? Use Gm9: 98.0, 174.61, 233.08, 293.66
        (20.0, 4.0, [110.00, 164.81, 220.00, 261.63]),  # Am7 resolving softly back to Dm9
    ]
    chords[4] = (16.0, 4.0, [196.00, 233.08, 293.66, 349.23])  # Gm7

    pad_l = np.zeros(n, dtype=np.float64)
    pad_r = np.zeros(n, dtype=np.float64)

    for start_s, chord_dur, freqs in chords:
        i0 = int(start_s * SR)
        seg_len = int((chord_dur + 1.2) * SR)
        lt = np.arange(seg_len, dtype=np.float64) / SR
        # Smooth bell-shaped chord envelope overlapping neighboring bars
        env = np.sin(math.pi * np.minimum(1.0, lt / (chord_dur + 1.2))) ** 1.25
        idx = (np.arange(seg_len) + i0) % n
        for voice_i, f in enumerate(freqs):
            det_l = 1.0 + (0.0018 if voice_i % 2 == 0 else -0.0015)
            det_r = 1.0 - (0.0018 if voice_i % 2 == 0 else -0.0015)
            wave_l = np.sin(2.0 * math.pi * f * det_l * lt) + 0.16 * np.sin(4.0 * math.pi * f * det_l * lt)
            wave_r = np.sin(2.0 * math.pi * f * det_r * lt + 0.35) + 0.16 * np.sin(4.0 * math.pi * f * det_r * lt + 0.35)
            gain = 0.22 if voice_i == 0 else 0.15
            pad_l[idx] += gain * env * wave_l
            pad_r[idx] += gain * env * wave_r

    # Gentle felt-piano / celesta arpeggio notes across the 24s progression
    arp_notes = [
        (0.5, 440.00, -0.25), (1.5, 523.25, 0.20), (2.5, 659.25, -0.15), (3.5, 587.33, 0.25),
        (4.5, 440.00, -0.20), (5.5, 523.25, 0.15), (6.5, 659.25, -0.20), (7.5, 698.46, 0.20),
        (8.5, 523.25, -0.15), (9.5, 587.33, 0.20), (10.5, 659.25, -0.25), (11.5, 587.33, 0.15),
        (12.5, 440.00, -0.20), (13.5, 523.25, 0.20), (14.5, 587.33, -0.15), (15.5, 523.25, 0.25),
        (16.5, 466.16, -0.20), (17.5, 587.33, 0.20), (18.5, 698.46, -0.15), (19.5, 659.25, 0.20),
        (20.5, 440.00, -0.20), (21.5, 523.25, 0.15), (22.5, 659.25, -0.20), (23.5, 523.25, 0.15),
    ]
    note_len = int(2.6 * SR)
    nt = np.arange(note_len, dtype=np.float64) / SR
    note_attack = np.minimum(1.0, nt / 0.018)
    for start_s, freq, pan in arp_notes:
        env = note_attack * np.exp(-nt * 1.45)
        tone = 0.14 * env * (
            0.82 * np.sin(2.0 * math.pi * freq * nt)
            + 0.14 * np.sin(4.0 * math.pi * freq * nt) * np.exp(-nt * 2.5)
            + 0.04 * np.sin(6.0 * math.pi * freq * nt) * np.exp(-nt * 4.0)
        )
        i0 = int(start_s * SR)
        idx = (np.arange(note_len) + i0) % n
        gl = math.sqrt(0.5 * (1.0 - pan))
        gr = math.sqrt(0.5 * (1.0 + pan))
        pad_l[idx] += tone * gl
        pad_r[idx] += tone * gr

    # Warm sub-bass root pulse
    bass_roots = [(0.0, 4.0, 73.42), (4.0, 4.0, 87.31), (8.0, 4.0, 65.41), (12.0, 4.0, 55.00), (16.0, 4.0, 98.00), (20.0, 4.0, 55.00)]
    for start_s, chord_dur, root_hz in bass_roots:
        seg_len = int(chord_dur * SR)
        bt = np.arange(seg_len, dtype=np.float64) / SR
        b_env = np.sin(math.pi * bt / chord_dur) ** 0.7
        b_wave = 0.16 * b_env * np.sin(2.0 * math.pi * root_hz * bt)
        i0 = int(start_s * SR)
        idx = (np.arange(seg_len) + i0) % n
        pad_l[idx] += b_wave
        pad_r[idx] += b_wave

    left = soft_clip_and_normalize(pad_l, peak_db=-9.5, drive=1.15)
    right = soft_clip_and_normalize(pad_r, peak_db=-9.5, drive=1.15)
    return left, right


def synth_sfx_ui_click() -> np.ndarray:
    dur = 0.045
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    sig = (
        0.65 * np.sin(2.0 * math.pi * 1120.0 * t) * np.exp(-t * 95.0)
        + 0.35 * np.sin(2.0 * math.pi * 2240.0 * t) * np.exp(-t * 150.0)
    )
    return soft_clip_and_normalize(apply_oneshot_envelope(sig, 0.002, 0.012), peak_db=-7.0, drive=1.1)


def synth_sfx_scale_transition(rng: np.random.Generator) -> np.ndarray:
    dur = 0.48
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    whoosh = fft_bandpass(pink_noise(rng, n), low_hz=220.0, high_hz=1200.0, order=1.8)
    env = np.sin(math.pi * (t / dur)) ** 1.4
    tone = 0.30 * np.sin(2.0 * math.pi * (220.0 + 110.0 * (t / dur)) * t) * env
    sig = whoosh * env * 0.45 + tone
    return soft_clip_and_normalize(apply_oneshot_envelope(sig, 0.02, 0.08), peak_db=-8.0, drive=1.1)


def synth_sfx_unit_select() -> np.ndarray:
    dur = 0.15
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    freq = np.where(t < 0.045, 587.33, 880.00)
    phase = 2.0 * math.pi * np.cumsum(freq) / SR
    sig = (0.75 * np.sin(phase) + 0.25 * np.sin(2.0 * phase)) * np.exp(-t * 22.0)
    return soft_clip_and_normalize(apply_oneshot_envelope(sig, 0.004, 0.025), peak_db=-7.5, drive=1.1)


def synth_sfx_unit_move(rng: np.random.Generator) -> np.ndarray:
    dur = 0.16
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    thud = np.sin(2.0 * math.pi * (160.0 * np.exp(-t * 14.0) + 65.0) * t) * np.exp(-t * 26.0)
    brush = fft_bandpass(pink_noise(rng, n), 300.0, 1400.0, 1.8) * np.exp(-t * 32.0) * 0.35
    sig = thud * 0.8 + brush
    return soft_clip_and_normalize(apply_oneshot_envelope(sig, 0.004, 0.03), peak_db=-7.0, drive=1.15)


def synth_sfx_settle_chime() -> np.ndarray:
    dur = 1.15
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    notes = [(0.00, 392.00), (0.10, 493.88), (0.20, 587.33), (0.30, 783.99)]
    sig = np.zeros(n, dtype=np.float64)
    for start_s, freq in notes:
        mask = t >= start_s
        lt = np.where(mask, t - start_s, 0.0)
        env = np.where(mask, np.minimum(1.0, lt / 0.012) * np.exp(-lt * 2.8), 0.0)
        sig += env * (0.72 * np.sin(2.0 * math.pi * freq * lt) + 0.22 * np.sin(4.0 * math.pi * freq * lt) * np.exp(-lt * 3.0))
    return soft_clip_and_normalize(apply_oneshot_envelope(sig, 0.005, 0.15), peak_db=-6.5, drive=1.1)


def synth_sfx_end_turn() -> np.ndarray:
    dur = 0.85
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    notes = [(0.00, 440.00), (0.14, 587.33)]
    sig = np.zeros(n, dtype=np.float64)
    for start_s, freq in notes:
        mask = t >= start_s
        lt = np.where(mask, t - start_s, 0.0)
        env = np.where(mask, np.minimum(1.0, lt / 0.010) * np.exp(-lt * 3.6), 0.0)
        sig += env * (0.78 * np.sin(2.0 * math.pi * freq * lt) + 0.18 * np.sin(4.0 * math.pi * freq * lt) * np.exp(-lt * 4.0))
    return soft_clip_and_normalize(apply_oneshot_envelope(sig, 0.005, 0.12), peak_db=-7.0, drive=1.1)


def synth_sfx_build_chime() -> np.ndarray:
    dur = 0.48
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    notes = [(0.00, 329.63), (0.08, 493.88)]
    sig = np.zeros(n, dtype=np.float64)
    for start_s, freq in notes:
        mask = t >= start_s
        lt = np.where(mask, t - start_s, 0.0)
        env = np.where(mask, np.minimum(1.0, lt / 0.006) * np.exp(-lt * 6.5), 0.0)
        sig += env * (0.75 * np.sin(2.0 * math.pi * freq * lt) + 0.25 * np.sin(4.0 * math.pi * freq * lt))
    return soft_clip_and_normalize(apply_oneshot_envelope(sig, 0.004, 0.08), peak_db=-7.5, drive=1.1)


def main() -> None:
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(20260048)

    mono_assets: dict[str, np.ndarray] = {
        "ambience_galaxy_space.wav": synth_galaxy_space(rng),
        "ambience_star_system.wav": synth_star_system(rng),
        "ambience_ocean_waves.wav": synth_ocean_waves(rng),
        "ambience_forest_breeze.wav": synth_forest_breeze(rng),
        "ambience_desert_wind.wav": synth_desert_wind(rng),
        "ambience_arctic_wind.wav": synth_arctic_wind(rng),
        "ambience_volcanic_lava.wav": synth_volcanic_lava(rng),
        "ambience_crystal_chimes.wav": synth_crystal_chimes(rng),
        "ambience_bio_alien.wav": synth_bio_alien(rng),
        "ambience_moon_silence.wav": synth_moon_silence(rng),
        "ambience_city_settlement.wav": synth_city_settlement(rng),
        "sfx_ui_click.wav": synth_sfx_ui_click(),
        "sfx_scale_transition.wav": synth_sfx_scale_transition(rng),
        "sfx_unit_select.wav": synth_sfx_unit_select(),
        "sfx_unit_move.wav": synth_sfx_unit_move(rng),
        "sfx_settle_chime.wav": synth_sfx_settle_chime(),
        "sfx_end_turn.wav": synth_sfx_end_turn(),
        "sfx_build_chime.wav": synth_sfx_build_chime(),
    }

    total_bytes = 0
    for filename, samples in mono_assets.items():
        peak = float(np.max(np.abs(samples)))
        rms = float(np.sqrt(np.mean(samples * samples)))
        if peak <= 1e-4 or rms <= 1e-5:
            raise ValueError(f"Silent output detected for {filename}")
        out_path = OUTPUT_DIR / filename
        write_wav_mono(out_path, samples)
        total_bytes += out_path.stat().st_size

    music_l, music_r = synth_music_theme()
    music_path = OUTPUT_DIR / "music_civitas_theme.wav"
    write_wav_stereo(music_path, music_l, music_r)
    total_bytes += music_path.stat().st_size

    print(f"Generated {len(mono_assets) + 1} audio files in {OUTPUT_DIR} ({total_bytes / (1024 * 1024):.2f} MB total).")


if __name__ == "__main__":
    main()
