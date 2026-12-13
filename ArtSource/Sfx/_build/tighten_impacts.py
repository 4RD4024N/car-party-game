"""Hits that land at once, scrape loops without a hum. Run after cut_sfx.py: python tighten_impacts.py <folder with the clips> <output folder>

A hit whose loudest moment comes 40-360 ms after it starts is heard after the crash is seen. Each clip is cut to just before
it first gets loud. Running it again changes nothing (clips already tight are skipped)."""
import glob, os, subprocess, sys
import numpy as np

SR = 44100
SRC, DST = sys.argv[1], sys.argv[2]
LATE = 0.012      # s from the start to loud (-8 dB): more than this is cut
PRE = 0.002       # s kept before it


def load(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).astype(np.float64)


def save(y, name):
    """WAV (Unity compresses it on import); takes the place of the clip's .ogg, whose import settings and id it keeps"""
    out = os.path.join(DST, name)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-", "-c:a", "pcm_s16le",
                    out + ".wav"], input=np.clip(y, -1, 1).astype(np.float32).tobytes(), check=True)
    if os.path.exists(out + ".ogg"): os.remove(out + ".ogg")
    if os.path.exists(out + ".ogg.meta"): os.replace(out + ".ogg.meta", out + ".wav.meta")


def clips(pattern):
    return sorted(p for e in (".ogg", ".wav") for p in glob.glob(os.path.join(SRC, pattern + e)))


def loud_at(x, below):
    n = 88  # 2 ms
    e = np.sqrt((x[:len(x) // n * n].reshape(-1, n) ** 2).mean(1) + 1e-12)
    return np.argmax(20 * np.log10(e / e.max()) > -below) * n / SR


def rms(x):
    return np.sqrt((x ** 2).mean())


for pattern in ("Tap_*", "Bump_*", "Clank_*", "Crunch_*", "Impact_*"):
    for path in clips(pattern):
        name = os.path.basename(path)[:-4]
        if name.startswith(("Impact_Soft", "Impact_Gravel", "Impact_WoodCrack")): continue  # a rustle and scattering bits may swell
        x = load(path)
        at = loud_at(x, 8)
        if at <= LATE: continue
        y = x[int((at - PRE) * SR):].copy()
        ramp = int(0.001 * SR)
        y[:ramp] *= np.linspace(0, 1, ramp)
        y *= 10 ** (-1 / 20) / np.abs(y).max()
        save(y, name)
        print(f"{name:20s} loud at {at * 1000:4.0f} ms -> {loud_at(y, 8) * 1000:3.0f} ms, {len(x) / SR:.2f} -> {len(y) / SR:.2f} s")

# a steady tone in a scrape reads as a hum: narrow peaks far over their surroundings are pressed down (circular, the loop stays seamless)
for name in ("Scrape_Metal_Fast", "Scrape_Metal_Slow"):
    path = clips(name)[0]
    if path.endswith(".wav"): continue  # done already
    x = load(path)
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    P = np.abs(X) ** 2
    hz = f[1]
    def smooth(width):
        n = max(3, int(width / hz) | 1)
        return np.convolve(np.pad(P, n // 2, mode="reflect"), np.ones(n) / n, "valid")[:len(P)]
    near, wide = smooth(25), smooth(600)
    over = near / (wide + 1e-12)
    gain = np.where((f > 150) & (over > 2.5), (2.5 / over) ** 0.5, 1.0)
    if gain.min() > 0.9: continue
    y = np.fft.irfft(X * gain, len(x))
    y *= min(rms(x) / rms(y), 0.8 / np.abs(y).max())
    save(y, name)
    print(f"{name:20s} tone pressed by up to {-20 * np.log10(gain.min()):.0f} dB")
