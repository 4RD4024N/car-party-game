"""Exhaust burble on the overrun: small dull pops strewn unevenly, grains of the recorded exhaust bangs without their crack and tail.
Run: python ArtSource/Sfx/_build/exhaust_crackle.py ArtSource/Sfx Assets/_Game/Resources/Sfx [preview.wav]"""
import glob, os, subprocess, sys
import numpy as np

SR = 44100
SRC, DST = sys.argv[1], sys.argv[2]
rng = np.random.default_rng(12)


def decode(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype=np.float32).astype(np.float64)


def lowpass(y, hz, poles=4):
    S = np.fft.rfft(y, len(y) * 2)
    f = np.fft.rfftfreq(len(y) * 2, 1 / SR)
    return np.fft.irfft(S / np.sqrt(1 + (f / hz) ** (2 * poles)))[:len(y)]


def body(path):
    x = decode(path)
    n = int(0.002 * SR)
    e = np.convolve(x ** 2, np.ones(n) / n, "same")
    at = max(0, int(np.argmax(e > e.max() * 0.05)) - n)
    return x[at:at + int(0.12 * SR)]


TAKES = [body(sorted(glob.glob(os.path.join(SRC, f"Single_loud_car_exha_#{k}-*")))[0]) for k in (1, 2, 4)]


def grain(level):
    """one pop: a weak one is short and small, a strong one longer and deeper"""
    x = TAKES[rng.integers(len(TAKES))]
    rate = rng.uniform(1.0, 1.5) * (1.25 - 0.4 * level)
    y = np.interp(np.arange(0, len(x) - 1, rate), np.arange(len(x)), x)
    t = np.arange(len(y)) / SR
    y = y * np.clip(t / 0.0008, 0, 1) * np.exp(-t / (0.005 + 0.007 * level))
    # the patter is in the middle: no thud under it, no crack over it
    y = lowpass(y, rng.uniform(1800, 2800))
    y = y - lowpass(y, rng.uniform(260, 380), 1)
    # the pipe answers low
    hz = rng.uniform(95, 150)
    y = y / np.abs(y).max() + 0.22 * np.sin(2 * np.pi * hz * t) * np.clip(t / 0.002, 0, 1) * np.exp(-t / 0.018)
    return y / np.abs(y).max() * level


def cluster(count, spread, deep):
    out = np.zeros(int((spread + 0.12) * SR))
    # uneven: pairs and stragglers, never a beat
    gaps = rng.gamma(1.3, 1.0, count)
    at = np.concatenate([[0], np.cumsum(gaps)[:-1]])
    at = at / max(at[-1], 1e-6) * spread
    for i, start in enumerate(at):
        level = rng.uniform(0.25, 0.8) * (1 - 0.35 * i / count)
        if i == (0 if deep else rng.integers(count)): level = 0.95
        g = grain(level)
        a = int(start * SR)
        n = min(len(g), len(out) - a)
        out[a:a + n] += g[:n]
    b = int(0.03 * SR)
    out[-b:] *= np.linspace(1, 0, b)
    return np.tanh(out * 1.3)


def save(y, name):
    y = (y / np.abs(y).max() * 0.7).astype(np.float32)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-",
                    "-c:a", "libvorbis", "-q:a", "6", os.path.join(DST, name + ".ogg")], input=y.tobytes(), check=True)
    S = np.abs(np.fft.rfft(y)) ** 2
    f = np.fft.rfftfreq(len(y), 1 / SR)
    print(f"{name:18s} {len(y) / SR:.2f}s  centroid {(S * f).sum() / S.sum():.0f} Hz")
    return y


clips = [save(cluster(int(c), s, d), f"ExhaustCrackle_{k}") for k, (c, s, d) in
         enumerate([(6, 0.20, False), (7, 0.24, False), (5, 0.16, False), (8, 0.27, False), (6, 0.22, True), (7, 0.25, True)], 1)]

if len(sys.argv) > 3:
    # a lift-off as the game plays it: before, then after, twice each
    old = [decode(p) for p in sorted(glob.glob(os.path.join(DST, "Backfire_*.ogg")))]

    def lift(bank, volume, pitches):
        out, t, strength = np.zeros(int(1.9 * SR)), 0.1, 0.85
        for _ in range(4):
            x = bank[rng.integers(len(bank))]
            p = np.interp(strength, [0, 1], pitches)
            y = np.interp(np.arange(0, len(x) - 1, p), np.arange(len(x)), x) * np.interp(strength, [0, 1], volume)
            a = int(t * SR); n = min(len(y), len(out) - a)
            out[a:a + n] += y[:n]
            t += rng.uniform(0.07, 0.21); strength = max(0.22, strength * rng.uniform(0.6, 0.88))
        return out
    demo = np.concatenate([lift(old, (0.2, 0.6), (1.45, 1)), lift(old, (0.2, 0.6), (1.45, 1)),
                           lift(clips, (0.3, 0.6), (1.12, 0.92)), lift(clips, (0.3, 0.6), (1.12, 0.92))])
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-", sys.argv[3]],
                   input=np.clip(demo, -1, 1).astype(np.float32).tobytes(), check=True)
