"""Synthesizes the original sound effects used by the slot game (pure numpy, no samples).

Every sound is generated from oscillators, filtered noise and envelopes so the
project ships with no third-party audio. Output is 44.1 kHz / 16-bit mono WAV.

Usage:  python Tools/generate_audio.py
"""
from __future__ import annotations

import os
import wave

import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Sounds")
os.makedirs(OUT, exist_ok=True)
SR = 44100
rng = np.random.default_rng(97531)


# --------------------------------------------------------------------------- helpers
def t_axis(duration: float) -> np.ndarray:
    return np.arange(int(SR * duration), dtype=np.float32) / SR


def write_wav(name: str, samples: np.ndarray, peak: float = 0.85) -> None:
    samples = np.asarray(samples, dtype=np.float64)
    m = np.max(np.abs(samples))
    if m > 0:
        samples = samples / m * peak
    # soft clip for safety, then 16-bit PCM
    samples = np.tanh(samples * 1.05) * 0.97
    pcm = (np.clip(samples, -1, 1) * 32767).astype(np.int16)
    path = os.path.join(OUT, name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())
    print("wrote", os.path.relpath(path, ROOT), f"{len(samples) / SR:.2f}s")


def adsr(n: int, a: float, d: float, s: float, r: float, sustain: float = 0.6) -> np.ndarray:
    """Attack / decay / sustain / release envelope over n samples (times in seconds)."""
    env = np.zeros(n, dtype=np.float64)
    i_a, i_d, i_r = int(a * SR), int(d * SR), int(r * SR)
    i_s = max(n - i_a - i_d - i_r, 0)
    idx = 0
    if i_a:
        k = min(i_a, n - idx)
        env[idx:idx + k] = np.linspace(0, 1, k, endpoint=False)
        idx += k
    if i_d and idx < n:
        k = min(i_d, n - idx)
        env[idx:idx + k] = np.linspace(1, sustain, k, endpoint=False)
        idx += k
    if i_s and idx < n:
        k = min(i_s, n - idx)
        env[idx:idx + k] = sustain
        idx += k
    if i_r and idx < n:
        k = n - idx
        env[idx:] = np.linspace(sustain, 0, k) ** 1.6
    return env


def bell(freq: float, duration: float, decay: float = 6.0, bright: float = 0.5, detune: float = 0.0) -> np.ndarray:
    """Additive metallic tone: fundamental + inharmonic partials with exponential decay."""
    t = t_axis(duration)
    f = freq * (1.0 + detune)
    partials = [(1.0, 1.0, 1.0), (2.0, 0.42 * bright + 0.1, 0.75), (3.01, 0.24 * bright, 0.55),
                (4.2, 0.16 * bright, 0.42), (5.43, 0.1 * bright, 0.3)]
    out = np.zeros_like(t)
    for mult, amp, d in partials:
        if f * mult > SR * 0.45:
            continue
        out += amp * np.sin(2 * np.pi * f * mult * t + rng.uniform(0, 0.4)) * np.exp(-decay * d * t)
    attack = np.minimum(t / 0.004, 1.0)
    return out * attack


def noise(duration: float) -> np.ndarray:
    return rng.standard_normal(int(SR * duration)).astype(np.float64)


def lowpass(x: np.ndarray, cutoff: float, order: int = 2) -> np.ndarray:
    """Simple one-pole low-pass applied 'order' times (cheap, stable, loop-friendly)."""
    k = np.float64(1.0 - np.exp(-2.0 * np.pi * cutoff / SR))
    y = x
    for _ in range(order):
        acc = 0.0
        out = np.empty_like(y)
        # vectorised single-pole: use lfilter-style recursion compiled via numpy's stride trick
        # (loop is fast enough for short effects, these files are tiny)
        for i in range(len(y)):
            acc += k * (y[i] - acc)
            out[i] = acc
        y = out
    return y


def highpass(x: np.ndarray, cutoff: float, order: int = 1) -> np.ndarray:
    return x - lowpass(x, cutoff, order)


def seq(parts: list[tuple[float, np.ndarray]], total: float | None = None) -> np.ndarray:
    """Mixes (start_seconds, samples) pairs onto a timeline."""
    if total is None:
        total = max(s + len(p) / SR for s, p in parts)
    out = np.zeros(int(SR * total) + 1, dtype=np.float64)
    for s, p in parts:
        i = int(s * SR)
        out[i:i + len(p)] += p
    return out


# --------------------------------------------------------------------------- 1. reel loop
def reel_loop() -> None:
    dur = 0.5
    n = int(SR * dur)
    t = np.arange(n) / SR
    # band-limited rumble with a periodic (loop-safe) flutter so the loop point is seamless
    rumble = lowpass(noise(dur + 0.2), 420, 2)[:n]
    hum = 0.35 * np.sin(2 * np.pi * 62 * t) + 0.18 * np.sin(2 * np.pi * 124 * t + 0.7)
    flutter = 0.5 + 0.5 * np.sin(2 * np.pi * 28 * t)
    tone = 0.12 * np.sin(2 * np.pi * 830 * t) * flutter
    # crossfade the ends so looping is click-free
    xf = int(0.03 * SR)
    x = rumble * (0.55 + 0.25 * flutter) + hum * 0.5 + tone
    ramp = np.linspace(0, 1, xf)
    x[:xf] = x[:xf] * ramp + x[-xf:][::-1] * 0  # keep simple: fade in
    x[-xf:] *= np.linspace(1, 0, xf)
    write_wav("reel_loop.wav", x, peak=0.5)


# --------------------------------------------------------------------------- 2. reel stop thunk
def reel_stop() -> None:
    t = t_axis(0.22)
    thump = np.sin(2 * np.pi * (150 * np.exp(-9 * t) + 58) * t) * np.exp(-24 * t)
    click = highpass(noise(0.22), 1800, 1) * np.exp(-70 * t) * 0.5
    wood = np.sin(2 * np.pi * 420 * t) * np.exp(-42 * t) * 0.35
    write_wav("reel_stop.wav", thump + click + wood, peak=0.8)


# --------------------------------------------------------------------------- 3. reel tick
def reel_tick() -> None:
    t = t_axis(0.045)
    tick = np.sin(2 * np.pi * 1650 * t) * np.exp(-120 * t) + highpass(noise(0.045), 3000) * np.exp(-180 * t) * 0.6
    write_wav("reel_tick.wav", tick, peak=0.55)


# --------------------------------------------------------------------------- 4. lever pull
def lever() -> None:
    def clack(freq: float, dur: float) -> np.ndarray:
        t = t_axis(dur)
        return (np.sin(2 * np.pi * freq * t) * np.exp(-55 * t) + highpass(noise(dur), 1200, 1) * np.exp(-80 * t) * 0.7
                + 0.4 * np.sin(2 * np.pi * 320 * t) * np.exp(-40 * t))

    # ratchet: a rising series of small metallic clicks then a solid "ka-chunk"
    parts = [(i * 0.035, clack(700 + i * 90, 0.05) * (0.55 + 0.05 * i)) for i in range(5)]
    parts.append((0.19, clack(430, 0.22) * 1.0))
    write_wav("lever_pull.wav", seq(parts), peak=0.8)


# --------------------------------------------------------------------------- 5. button click
def button_click() -> None:
    t = t_axis(0.09)
    tone = np.sin(2 * np.pi * (920 - 2600 * t) * t) * np.exp(-60 * t)
    snap = highpass(noise(0.09), 2500) * np.exp(-150 * t) * 0.6
    write_wav("button_click.wav", tone + snap, peak=0.6)


# --------------------------------------------------------------------------- 6. small win
def win_small() -> None:
    parts = []
    for i, f in enumerate([1318.5, 1568.0, 1975.5, 2637.0]):
        parts.append((i * 0.065, bell(f, 0.6, decay=5.0, bright=0.55) * (0.9 - 0.12 * i)))
    # coin clinks
    for i in range(5):
        parts.append((0.05 + i * 0.055 + rng.uniform(0, 0.02),
                      bell(rng.uniform(3000, 4600), 0.18, decay=26, bright=0.2) * 0.25))
    write_wav("win_small.wav", seq(parts), peak=0.8)


# --------------------------------------------------------------------------- 7. big win
def win_big() -> None:
    parts = []
    melody = [(523.25, 0.0), (659.25, 0.11), (783.99, 0.22), (1046.5, 0.33), (1318.5, 0.46),
              (1568.0, 0.58), (2093.0, 0.72)]
    for f, s in melody:
        parts.append((s, bell(f, 1.1, decay=3.4, bright=0.6) * 0.85))
        parts.append((s, bell(f / 2, 1.1, decay=3.0, bright=0.25) * 0.35))
    # sparkle cascade
    for i in range(14):
        parts.append((0.25 + i * 0.045, bell(rng.uniform(2600, 5200), 0.25, decay=18, bright=0.3) * 0.16))
    # warm pad underneath
    t = t_axis(2.2)
    pad = (np.sin(2 * np.pi * 261.63 * t) + 0.6 * np.sin(2 * np.pi * 392.0 * t) + 0.5 * np.sin(2 * np.pi * 523.25 * t))
    pad *= np.clip(t / 0.25, 0, 1) * np.exp(-1.6 * t) * 0.22
    parts.append((0.0, pad))
    write_wav("win_big.wav", seq(parts), peak=0.86)


# --------------------------------------------------------------------------- 8. jackpot fanfare
def jackpot() -> None:
    parts = []
    # triumphant fanfare: rhythmic brass-like saw notes + bell arpeggio + cymbal swell
    brass_notes = [(392.0, 0.0, 0.16), (392.0, 0.16, 0.16), (392.0, 0.32, 0.16), (523.25, 0.48, 0.5),
                   (659.25, 0.86, 0.22), (783.99, 1.06, 0.22), (1046.5, 1.26, 1.3)]

    def brass(freq: float, dur: float) -> np.ndarray:
        t = t_axis(dur)
        # filtered sawtooth approximation (sum of a few harmonics) with vibrato
        vib = 1.0 + 0.006 * np.sin(2 * np.pi * 5.5 * t) * np.clip(t / 0.12, 0, 1)
        phase = 2 * np.pi * freq * np.cumsum(vib) / SR
        x = sum(np.sin(h * phase) / h for h in range(1, 8))
        return x * adsr(len(t), 0.025, 0.08, 0.35, 0.25, sustain=0.72) * 0.42

    for f, s, d in brass_notes:
        parts.append((s, brass(f, d)))
        parts.append((s, brass(f / 2, d) * 0.55))
    # high celebratory bells running through the fanfare
    bells = [1046.5, 1318.5, 1568.0, 2093.0, 1568.0, 2093.0, 2637.0, 2093.0, 3136.0, 2637.0, 3136.0, 4186.0]
    for i, f in enumerate(bells):
        parts.append((0.48 + i * 0.105, bell(f, 0.9, decay=4.5, bright=0.5) * 0.42))
    # sparkle rain + crowd-like bright noise shimmer
    for i in range(40):
        parts.append((0.9 + rng.uniform(0, 1.5), bell(rng.uniform(2400, 6000), 0.3, decay=16, bright=0.3) * 0.1))
    shim_t = t_axis(2.8)
    shimmer = highpass(noise(2.8), 5200) * np.clip(shim_t / 0.3, 0, 1) * np.exp(-1.15 * shim_t) * 0.2
    parts.append((0.0, shimmer))
    # bass drum hits
    for s in (0.0, 0.48, 0.86, 1.06, 1.26):
        tt = t_axis(0.35)
        kick = np.sin(2 * np.pi * (95 * np.exp(-16 * tt) + 42) * tt) * np.exp(-13 * tt) * 0.75
        parts.append((s, kick))
    write_wav("jackpot.wav", seq(parts), peak=0.9)


# --------------------------------------------------------------------------- 9. free spins trigger
def free_spin() -> None:
    parts = []
    for i, (f, s) in enumerate([(880.0, 0.0), (1108.7, 0.08), (1318.5, 0.16), (1760.0, 0.24), (2217.5, 0.32), (2637.0, 0.42)]):
        parts.append((s, bell(f, 0.9, decay=4.0, bright=0.65)))
    # rising whoosh
    t = t_axis(0.55)
    f_sweep = 300 + 2400 * (t / 0.55) ** 1.7
    whoosh = np.sin(2 * np.pi * np.cumsum(f_sweep) / SR) * (t / 0.55) ** 1.3 * 0.28
    whoosh += highpass(noise(0.55), 2200) * (t / 0.55) ** 2.2 * 0.25
    parts.append((0.0, whoosh))
    for i in range(10):
        parts.append((0.35 + i * 0.05, bell(rng.uniform(3000, 5000), 0.3, decay=15, bright=0.25) * 0.18))
    write_wav("free_spin.wav", seq(parts), peak=0.85)


# --------------------------------------------------------------------------- 10. gamble win / lose
def gamble_win() -> None:
    parts = [(0.0, bell(1046.5, 0.5, decay=7, bright=0.6)), (0.09, bell(1568.0, 0.8, decay=4.5, bright=0.6)),
             (0.09, bell(2093.0, 0.8, decay=6, bright=0.4) * 0.5)]
    for i in range(6):
        parts.append((0.12 + i * 0.04, bell(rng.uniform(3200, 5200), 0.2, decay=22, bright=0.2) * 0.2))
    write_wav("gamble_win.wav", seq(parts), peak=0.8)


def gamble_lose() -> None:
    parts = []
    for i, (f, s) in enumerate([(392.0, 0.0), (349.2, 0.11), (311.1, 0.22), (233.1, 0.34)]):
        parts.append((s, bell(f, 0.55, decay=5.5, bright=0.3, detune=0.004 * i)))
            # descending "wah" using a low-passed square-ish tone
        t = t_axis(0.3)
        parts.append((s, np.sin(2 * np.pi * f * 0.5 * t) * adsr(len(t), 0.01, 0.1, 0.2, 0.08) * 0.3))
    write_wav("gamble_lose.wav", seq(parts), peak=0.72)


# --------------------------------------------------------------------------- 11. bailout + misc
def bailout() -> None:
    parts = [(0.0, bell(659.25, 0.5, decay=6, bright=0.5)), (0.12, bell(783.99, 0.55, decay=6, bright=0.5)),
             (0.24, bell(1046.5, 0.9, decay=4, bright=0.55))]
    write_wav("bailout.wav", seq(parts), peak=0.75)


def coin_tick() -> None:
    t = t_axis(0.035)
    write_wav("coin_tick.wav", np.sin(2 * np.pi * 2400 * t) * np.exp(-130 * t), peak=0.4)


def whoosh() -> None:
    dur = 0.4
    t = t_axis(dur)
    env = np.sin(np.pi * t / dur) ** 1.8
    x = lowpass(noise(dur), 1400, 2) * env
    write_wav("whoosh.wav", x, peak=0.55)


for fn in (reel_loop, reel_stop, reel_tick, lever, button_click, win_small, win_big, jackpot,
           free_spin, gamble_win, gamble_lose, bailout, coin_tick, whoosh):
    fn()
print("Audio generation complete.")
