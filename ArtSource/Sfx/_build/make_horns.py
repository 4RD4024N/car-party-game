"""Builds the garage horns into Assets/_Game/Resources/Sfx/Horn_<Kind>.wav (SoundBank.HornOf loads them before its synth).

Truck, Train and Tune are the CC0 car horn recording (Horn_Large / Horn_Medium) pitched and layered. The rest are modelled
on the real thing instead of plain square waves: a struck bell's partials, a reed through a horn's resonances, a voice
through formants, all with wobble and breath so no two cycles are the same.

python ArtSource/Sfx/_build/make_horns.py
"""
import os
import uuid

import numpy as np
from scipy import signal
from scipy.io import wavfile

SR = 44100
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
SFX = os.path.join(ROOT, "Assets", "_Game", "Resources", "Sfx")
rng = np.random.default_rng(2026)

META = """fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 6
  defaultSettings:
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 0
    quality: 1
    conversionMode: 0
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  preloadAudioData: 1
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def load(name):
    sr, x = wavfile.read(os.path.join(SFX, name + ".wav"))
    assert sr == SR
    return x.astype(np.float64) / 32768.0


def write(name, x, loop=False, level=0.36):
    """level: RMS of the loudest 50 ms, so every horn sits about where the car's own (0.32) does; Unity does not
    normalise these on import."""
    x = np.asarray(x, dtype=np.float64)
    if not loop:
        # cut the silent tail, then a tiny fade so it never ends on a click
        alive = np.nonzero(np.abs(x) > 0.002)[0]
        x = x[: alive[-1] + int(0.02 * SR)] if len(alive) else x
        x[-256:] *= np.linspace(1, 0, 256)
    w = int(0.05 * SR)
    loudest = max(np.sqrt(np.mean(x[i : i + w] ** 2)) for i in range(0, len(x) - w, w // 2))
    x = x * level / loudest
    x = np.where(np.abs(x) > 0.8, np.sign(x) * (0.8 + 0.15 * np.tanh((np.abs(x) - 0.8) / 0.15)), x)
    path = os.path.join(SFX, name + ".wav")
    wavfile.write(path, SR, (x * 32767).astype(np.int16))
    if not os.path.exists(path + ".meta"):
        with open(path + ".meta", "w", newline="\n") as f:
            f.write(META.format(guid=uuid.uuid4().hex))
    print(name, f"{len(x) / SR:.2f}s", "loop" if loop else "")


def drift(n, rate_hz, depth, seed=None):
    """Slow random wander around 1, like a hand or a breath that is never quite steady."""
    r = np.random.default_rng(seed) if seed is not None else rng
    knots = max(4, int(n / SR * rate_hz) + 3)
    pts = r.uniform(-1, 1, knots)
    return 1 + depth * np.interp(np.linspace(0, knots - 1, n), np.arange(knots), pts)


def read_loop(src, step):
    """Plays a seamless loop at a varying speed (step per output sample), wrapping around."""
    pos = np.cumsum(step) % len(src)
    i = pos.astype(int)
    frac = pos - i
    return src[i] * (1 - frac) + src[(i + 1) % len(src)] * frac


def seamless(x, seconds, fade=0.12):
    """Folds the tail over the head so the clip loops without a seam."""
    n, f = int(seconds * SR), int(fade * SR)
    assert len(x) >= n + f
    out = x[:n].copy()
    w = np.linspace(0, 1, f)
    out[:f] = x[:f] * w + x[n : n + f] * (1 - w)
    return out


def peak(x, hz, q, gain=1.0):
    b, a = signal.iirpeak(hz, q, SR)
    return signal.lfilter(b, a, x) * gain


def lowpass(x, hz, order=2):
    return signal.sosfilt(signal.butter(order, hz, "low", fs=SR, output="sos"), x)


def highpass(x, hz, order=2):
    return signal.sosfilt(signal.butter(order, hz, "high", fs=SR, output="sos"), x)


def bandpass(x, lo, hi, order=2):
    return signal.sosfilt(signal.butter(order, [lo, hi], "band", fs=SR, output="sos"), x)


def env(n, attack, release, total=None):
    t = np.arange(n) / SR
    total = total if total is not None else n / SR
    return np.clip(t / attack, 0, 1) * np.clip((total - t) / release, 0, 1)


def voice(f0, harmonics_tilt, jitter=0.0, shimmer=0.0, seed=None):
    """A buzzing source (reed, vocal folds) with per-cycle unsteadiness, band-limited so it never sounds digital."""
    n = len(f0)
    r = np.random.default_rng(seed) if seed is not None else rng
    f = f0 * (1 + jitter * lowpass(r.standard_normal(n), 60) * 6)
    phase = 2 * np.pi * np.cumsum(f) / SR
    out = np.zeros(n)
    for k in range(1, 60):
        if np.min(f) * k > 11000:
            break
        a = 1 / k**harmonics_tilt
        out += a * np.sin(k * phase + r.uniform(0, 2 * np.pi)) * (f * k < 11000)
    if shimmer:
        out *= 1 + shimmer * lowpass(r.standard_normal(n), 80) * 6
    return out


def room(x, delays=(0.031, 0.047, 0.071), gains=(0.22, 0.15, 0.09)):
    """A few early reflections: outdoors, off the road and a wall, not a reverb plate."""
    out = x.copy()
    for d, g in zip(delays, gains):
        k = int(d * SR)
        out[k:] += lowpass(x, 3000)[:-k] * g
    return out


large = load("Horn_Large")  # two discs: 323 and 405 Hz
medium = load("Horn_Medium")  # 403 and 507 Hz
LARGE_LOW = 323.0
MEDIUM_LOW = 403.0


def truck():
    # a pair of air horn trumpets a little apart, from the recording taken down, pushed hard into the bell
    n = int(2.0 * SR)
    a = read_loop(large, np.full(n, 150 / LARGE_LOW) * drift(n, 3, 0.004))
    b = read_loop(np.roll(large, 9000), np.full(n, 178 / LARGE_LOW) * drift(n, 3, 0.004))
    x = np.tanh((a + 0.8 * b) * 1.8)
    x = peak(x, 520, 1.5, 0.7) + lowpass(x, 3800)
    return seamless(room(x), 1.6)


def train():
    # five-chime horn chord, the recording taken a long way down, each chime with its own slight waver
    n = int(2.4 * SR)
    notes = [(155.6, 1.0), (185.0, 0.85), (233.1, 0.7), (277.2, 0.45)]
    x = np.zeros(n)
    for i, (hz, g) in enumerate(notes):
        x += g * read_loop(np.roll(large, 5000 * i), np.full(n, hz / LARGE_LOW) * drift(n, 2, 0.003, seed=40 + i))
    x = np.tanh(x * 0.9)
    x = lowpass(x, 2600) + 0.3 * peak(x, 300, 1.2)
    x = room(x, (0.06, 0.11, 0.19), (0.3, 0.2, 0.12))
    return seamless(x, 2.0, 0.2)


def tune():
    # La Cucaracha (traditional) on the car's own horn, the way the novelty horns play it: each note a short blast
    beat = 0.125
    phrase = [(0, 1), (0, 1), (0, 1), (5, 2.5), (9, 3)]
    notes = phrase + [(None, 1)] + phrase
    root = 262.0
    out = []
    for semis, beats in notes:
        n = int(beat * beats * SR)
        if semis is None:
            out.append(np.zeros(n))
            continue
        hz = root * 2 ** (semis / 12)
        t = np.arange(n) / SR
        scoop = 1 - 0.035 * np.exp(-t / 0.018)  # air horns start a touch flat as the reed catches
        x = read_loop(np.roll(medium, rng.integers(len(medium))), hz / MEDIUM_LOW * scoop * drift(n, 6, 0.003))
        gap = int(0.022 * SR)
        x *= env(n, 0.006, 0.03, (n - gap) / SR)
        out.append(x)
    x = np.concatenate(out + [np.zeros(int(0.25 * SR))])
    return room(np.tanh(x * 1.4))


def bicycle():
    # a thumb-flicked dome bell, struck twice: a pair of close partials beats, the high ones die first
    n = int(1.6 * SR)
    t = np.arange(n) / SR
    modes = [  # Hz, level, decay s
        (2960, 1.0, 0.9),
        (2975, 0.7, 0.8),
        (5420, 0.45, 0.45),
        (5460, 0.3, 0.4),
        (7840, 0.25, 0.22),
        (1480, 0.12, 0.35),
        (10350, 0.1, 0.12),
    ]
    x = np.zeros(n)
    for start, force in ((0.0, 1.0), (0.19, 0.8)):
        k = int(start * SR)
        tt = t[: n - k]
        for hz, lvl, dec in modes:
            dec *= rng.uniform(0.9, 1.1)
            x[k:] += force * lvl * np.sin(2 * np.pi * hz * rng.uniform(0.998, 1.002) * tt + rng.uniform(0, 6.3)) * np.exp(-tt / dec)
        click = highpass(rng.standard_normal(int(0.004 * SR)), 2500) * np.linspace(1, 0, int(0.004 * SR)) * 0.6 * force
        x[k : k + len(click)] += click
    x *= np.clip(t / 0.0015, 0, 1)
    return x


def clown():
    # a rubber bulb horn: a reed squawk through a short brass flare, then the bulb sucking air back in
    n = int(0.42 * SR)
    t = np.arange(n) / SR
    f0 = 330 + 40 * np.clip(t / 0.05, 0, 1) - 50 * np.clip((t - 0.25) / 0.17, 0, 1)
    src = voice(f0, 0.7, jitter=0.004, shimmer=0.05, seed=11)
    x = peak(src, 1050, 3, 1.4) + peak(src, 2100, 5, 1.0) + peak(src, 3300, 6, 0.5) + 0.25 * src
    x = np.tanh(x * 1.6) * env(n, 0.012, 0.05)
    x += bandpass(rng.standard_normal(n), 1800, 6000) * 0.04 * env(n, 0.01, 0.05)
    m = int(0.2 * SR)
    tm = np.arange(m) / SR
    squeak = voice(1150 + 500 * tm / 0.2, 1.6, jitter=0.01, seed=12) * 0.12
    squeak += bandpass(rng.standard_normal(m), 1500, 5000) * 0.06
    squeak *= env(m, 0.04, 0.08)
    return np.concatenate([x, np.zeros(int(0.03 * SR)), squeak])


def goat():
    # a bleat: "meh-eh-eh", the voice pulsing as the throat flutters, an open "eh", breath in it, falling away
    n = int(0.95 * SR)
    t = np.arange(n) / SR
    flutter = np.sin(2 * np.pi * 8.5 * t + 0.6 * np.sin(2 * np.pi * 1.3 * t))
    f0 = (410 + 25 * np.clip(t / 0.15, 0, 1) - 120 * np.clip((t - 0.6) / 0.35, 0, 1)) * (1 + 0.045 * flutter)
    src = voice(f0, 1.1, jitter=0.012, shimmer=0.12, seed=21)
    src *= 0.55 + 0.45 * (0.5 + 0.5 * flutter) ** 1.5
    open_ = np.clip((t - 0.03) / 0.08, 0, 1)
    x = (
        peak(src, 300, 3, 0.8) * (1 - open_)  # the closed "m"
        + (peak(src, 620, 3, 1.3) + peak(src, 1850, 6, 1.0) + peak(src, 2650, 8, 0.6)) * open_
    )
    x += bandpass(rng.standard_normal(n), 900, 4000) * 0.05 * (0.6 + 0.4 * flutter)
    x = np.tanh(x * 1.3) * env(n, 0.025, 0.2)
    return room(x, (0.05, 0.09), (0.12, 0.07))


def duck():
    # two quacks: a rough, nasal buzz with a hard start that sags in pitch, the second a bit shorter and lower
    parts = []
    for i, (length, hz, gap) in enumerate(((0.19, 245, 0.07), (0.16, 228, 0.0))):
        n = int(length * SR)
        t = np.arange(n) / SR
        f0 = hz * (1.08 - 0.2 * t / length)
        src = voice(f0, 0.5, jitter=0.03, shimmer=0.25, seed=31 + i)
        # every other cycle a little weaker: the rattle that makes it a quack and not a buzzer
        src *= 1 - 0.35 * (np.sin(np.pi * np.cumsum(f0) / SR) ** 2)
        x = peak(src, 1150, 7, 1.6) + peak(src, 2450, 9, 1.0) + peak(src, 3600, 9, 0.35) + 0.12 * src
        x += bandpass(rng.standard_normal(n), 1000, 3500) * 0.08
        x = np.tanh(x * 2.2) * env(n, 0.006, 0.07) * (1 - 0.35 * t / length)
        parts += [x, np.zeros(int(gap * SR))]
    return room(np.concatenate(parts + [np.zeros(int(0.1 * SR))]), (0.04, 0.07), (0.1, 0.06))


def laser():
    # a toy ray gun: two "pew"s, each a falling chirp with a spring rattling behind it
    out = []
    for i in range(2):
        n = int(0.3 * SR)
        t = np.arange(n) / SR
        f = 260 + 2300 * np.exp(-t / 0.045)
        ph = 2 * np.pi * np.cumsum(f) / SR
        x = np.sin(ph + 1.8 * np.sin(ph * 0.5)) * np.exp(-t / 0.09) * np.clip(t / 0.002, 0, 1)
        out += [x * (1 - 0.15 * i), np.zeros(int(0.05 * SR))]
    x = np.concatenate(out + [np.zeros(int(0.25 * SR))])
    spring = np.zeros_like(x)
    k = int(0.033 * SR)
    for j in range(1, 6):
        spring[k * j :] += x[: -k * j] * 0.38**j
    x = np.tanh((x + bandpass(spring, 400, 4000)) * 1.3)
    return lowpass(x, 7000)


if __name__ == "__main__":
    write("Horn_Truck", truck(), loop=True)
    write("Horn_Train", train(), loop=True)
    write("Horn_Tune", tune())
    write("Horn_Bicycle", bicycle(), level=0.3)
    write("Horn_Clown", clown())
    write("Horn_Goat", goat())
    write("Horn_Duck", duck())
    write("Horn_Laser", laser())
