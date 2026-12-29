"""Exhaust pops: one soft, round pop a clip with at most two quiet stragglers, made of the recorded exhaust bangs without their crack and tail.
Run: python ArtSource/Sfx/_build/exhaust_crackle.py ArtSource/Sfx Assets/_Game/Resources/Sfx [preview.wav folder_of_older_clips]"""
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


def pop(level, decay):
    """one soft pop: a round thump of the pipe with the recording's breath over it, no crack"""
    x = TAKES[rng.integers(len(TAKES))]
    rate = rng.uniform(0.8, 1.05)
    y = np.interp(np.arange(0, len(x) - 1, rate), np.arange(len(x)), x)
    t = np.arange(len(y)) / SR
    y = y * np.clip(t / 0.002, 0, 1) * np.exp(-t / decay)
    y = lowpass(y, rng.uniform(1000, 1500), 2)
    y = y - lowpass(y, 90, 1)
    # the pipe's own note, sinking as the gas cools
    hz = rng.uniform(95, 130)
    note = np.sin(2 * np.pi * hz * (t - 1.2 * t ** 2)) * np.clip(t / 0.003, 0, 1) * np.exp(-t / (decay * 1.3))
    y = y / np.abs(y).max() + 0.5 * note
    y *= np.clip((t[-1] - t) / 0.02, 0, 1)
    return y / np.abs(y).max() * level


def burst(*after):
    """the pop, and quiet stragglers (s after it, level): the game itself strings bursts together, so a clip never patters"""
    out = np.zeros(int((0.17 + max([0] + [a for a, _ in after])) * SR))
    for start, level, decay in [(0, 1, rng.uniform(0.026, 0.036))] + [(a, l, 0.016) for a, l in after]:
        y = pop(level, decay)
        a = int(start * SR)
        n = min(len(y), len(out) - a)
        out[a:a + n] += y[:n]
    return np.tanh(out * 1.2)


def save(y, name):
    y = (y / np.abs(y).max() * 0.7).astype(np.float32)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-",
                    "-c:a", "libvorbis", "-q:a", "6", os.path.join(DST, name + ".ogg")], input=y.tobytes(), check=True)
    S = np.abs(np.fft.rfft(y)) ** 2
    f = np.fft.rfftfreq(len(y), 1 / SR)
    print(f"{name:18s} {len(y) / SR:.2f}s  centroid {(S * f).sum() / S.sum():.0f} Hz")
    return y


clips = [save(burst(*after), f"ExhaustCrackle_{k}") for k, after in
         enumerate([(), ((0.085, 0.35),), (), ((0.12, 0.4),), ((0.07, 0.3), (0.17, 0.22)), ()], 1)]

if len(sys.argv) > 3:
    # a lift-off as the game plays it: before, then after, twice each
    old = [decode(p) for p in sorted(glob.glob(os.path.join(sys.argv[4], "*.ogg")))]

    def lift(bank, volume, pitches):
        out, t, strength = np.zeros(int(1.9 * SR)), 0.1, 0.85
        for _ in range(4):
            x = bank[rng.integers(len(bank))]
            p = np.interp(strength, [0, 1], pitches)
            y = np.interp(np.arange(0, len(x) - 1, p), np.arange(len(x)), x) * np.interp(strength, [0, 1], volume)
            a = int(t * SR); n = min(len(y), len(out) - a)
            out[a:a + n] += y[:n]
            t += rng.uniform(0.09, 0.3); strength = max(0.22, strength * rng.uniform(0.6, 0.88))
        return out
    demo = np.concatenate([lift(old, (0.3, 0.6), (1.12, 0.92)), lift(old, (0.3, 0.6), (1.12, 0.92)),
                           lift(clips, (0.3, 0.6), (1.12, 0.92)), lift(clips, (0.3, 0.6), (1.12, 0.92))])
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-", sys.argv[3]],
                   input=np.clip(demo, -1, 1).astype(np.float32).tobytes(), check=True)
