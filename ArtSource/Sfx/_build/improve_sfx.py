"""Second pass over the clips in Resources/Sfx, plus a few built from scratch.
Run: python ArtSource/Sfx/_build/improve_sfx.py <folder with the clips as cut_sfx.py left them> Assets/_Game/Resources/Sfx
Read the clips from an untouched copy (git: before 2026-12-28), not from the folder written to: a second pass would add everything twice.

Mended: starts late (cut to the sound), all below 200 Hz (overtones and debris added, a laptop plays nothing under that),
all hiss (top turned down, body added), louder or quieter than the other takes, peaks over full scale."""
import os, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
import numpy as np
from scipy.ndimage import maximum_filter1d, uniform_filter1d
from scipy.signal import butter, resample, sosfilt, sosfiltfilt

SR = 44100
SRC, DST = sys.argv[1], sys.argv[2]


def load(name):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", os.path.join(SRC, name), "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).astype(np.float64)


def band(x, lo=None, hi=None, order=2):
    if lo: x = sosfiltfilt(butter(order, lo, "hp", fs=SR, output="sos"), x)
    if hi: x = sosfiltfilt(butter(order, hi, "lp", fs=SR, output="sos"), x)
    return x


def loud(x):
    """loudest 0.1 s, roughly K weighted"""
    k = sosfilt(butter(2, 60, "hp", fs=SR, output="sos"), x) + 0.58 * sosfilt(butter(1, 1500, "hp", fs=SR, output="sos"), x)
    w = int(0.1 * SR)
    c = np.cumsum(np.r_[0, k * k])
    return np.sqrt((c[w:] - c[:-w]).max() / w) if len(x) > w else np.sqrt((k * k).sum() / w)


def limit(x, peak=0.86):
    n = int(0.004 * SR)
    over = np.maximum(maximum_filter1d(np.abs(x), 2 * n + 1) / peak, 1.0)
    return np.clip(x / uniform_filter1d(over, n), -peak, peak)


def match(x, level):
    """the loudness asked for, held under full scale (twice: the limiter takes a little)"""
    for _ in range(2):
        x = limit(x * level / loud(x))
    return x


def env(x, ms=8):
    return np.sqrt(np.maximum(uniform_filter1d(x * x, int(ms * SR / 1000)), 0))


def noise(n, seed, lo, hi):
    return band(np.random.default_rng(seed).standard_normal(n), lo, hi)


def norm(x):
    return x / np.abs(x).max()


def fades(x, fin=0.003, fout=0.02):
    x = x.copy()
    a, b = int(fin * SR), int(fout * SR)
    x[:a] *= np.linspace(0, 1, a)
    x[-b:] *= np.linspace(1, 0, b)
    return x


def early(x, lead=0.012):
    """drops the quiet before the sound; lead: how much of its swell stays"""
    on = int(np.argmax(np.abs(x) > 0.1 * np.abs(x).max()))
    return fades(x[max(0, on - int(lead * SR)):], min(0.6 * lead, 0.03))


def fuller(x, grit=0.7, debris=0.35, seed=1):
    """overtones of the bass (what lets a small speaker suggest it) and broken stuff in the middle, both following the blow"""
    low = band(x, 35, 220)
    over = band(np.tanh(6 * low / np.abs(low).max()), 200, 1400)
    e = env(x)
    d = noise(len(x), seed, 350, 3800) * np.convolve(e, np.ones(200) / 200, "same") ** 1.3
    rms = lambda q: np.sqrt((q * q).mean())
    return band(x, 32) * 0.75 + over * e / e.max() * grit * rms(x) / rms(over * e / e.max()) + d * debris * rms(x) / rms(d)


def warmer(x, cut=0.4, corner=4200, body=0.6, drop=0.5, roar=0.0, seed=2):
    """top turned down to `cut`; body: the same sound an octave (drop) lower under it; roar: low noise following it"""
    top = band(x, corner)
    y = x - (1 - cut) * top
    rms = lambda q: np.sqrt((q * q).mean())
    if body:
        low = resample(x, int(len(x) / drop))[:len(x)]
        low = band(low, 90, 1800) * np.clip(env(x, 30) / (env(low, 30) + 1e-3), 0, 3)
        y = y + low * body * rms(y) / rms(low)
    if roar:
        r = noise(len(x), seed, 90, 700) * env(x, 40)
        y = y + r * roar * rms(y) / rms(r)
    return y


def thump(n, f0, f1, length, at=0.0):
    t = np.arange(n) / SR - at
    f = f1 + (f0 - f1) * np.exp(-np.maximum(t, 0) / (length * 0.35))
    return np.where(t >= 0, np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-np.maximum(t, 0) / length), 0)


def save(name, x):
    x = np.clip(x, -0.89, 0.89).astype(np.float32)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ac", "1", "-ar", str(SR), "-i", "-", "-map_metadata", "-1", "-c:a", "libvorbis",
                    "-q:a", "6", os.path.join(DST, name + ".ogg")], input=x.tobytes(), check=True)


def takes(name, count):
    return ["%s_%d" % (name, i + 1) for i in range(count)]


def db(x):
    return 10 ** (x / 20)


# ---- mended -------------------------------------------------------------------------------------------------------
JOBS = {}


def job(names, fn, level=None):
    """level: dB asked for; None keeps the clip as loud as it was (the volumes in the code were set by it)"""
    for i, n in enumerate([names] if isinstance(names, str) else names):
        def run(n=n, i=i):
            x = load(n + ".ogg")
            save(n, match(fn(x, i), db(level) if level is not None else loud(x)))
        JOBS[n] = run


same = lambda x, i: x
job(["EmpFire_1", "FakeBoxDrop_1", "JumpLand_1", "BoostSteal_1", "Firework_1"], lambda x, i: early(x))
job(["OilSpin_1", "OilSpin_2"], lambda x, i: early(x, 0.03))
job(["GhostOn_2", "GhostOn_3"], lambda x, i: early(x, 0.05))
job(["Crunch_1", "Firework_2", "Firework_3", "GoBoom", "Celebrate_1"], same)

job(takes("Explosion", 4), lambda x, i: fuller(x, 0.8, 0.5, 10 + i))
job(takes("LeaderBlast", 2), lambda x, i: fuller(x, 0.8, 0.45, 20 + i))
job(takes("BombBlast", 2), lambda x, i: fuller(x, 0.7, 0.45, 30 + i))
job(takes("RocketBlast", 3), lambda x, i: fuller(x, 0.6, 0.35, 40 + i))
job("LeaderLaunch_1", lambda x, i: fuller(x, 0.6, 0.45, 50))
job(takes("ShieldBlock", 3), lambda x, i: fuller(x, 0.6, 0.15, 60 + i))
job(takes("GhostOff", 2), lambda x, i: fuller(early(x, 0.04), 0.9, 0.12, 70 + i))

job(takes("MirrorOn", 3), lambda x, i: warmer(x, 0.22, 3800, 0.8))
job(takes("Nitro", 2), lambda x, i: warmer(x, 0.35, 4000, 0.4, roar=0.8, seed=80 + i))
job(takes("HookCatch", 2), lambda x, i: warmer(x, 0.4, 4500, 0.6))
job("HookMiss_1", lambda x, i: warmer(x, 0.25, 4000, 0.7))
job(takes("Teleport", 2), lambda x, i: warmer(x, 0.4, 4500, 0.5))
job(takes("Zap", 3), lambda x, i: warmer(x, 0.5, 5000, 0.4))
JOBS.pop("BoostSteal_1")
job("BoostSteal_1", lambda x, i: warmer(early(x), 0.4, 4500, 0.5))


def shot(x, i):
    n = len(x)
    kick = thump(n, 210, 70, 0.035, 0.001) + 0.5 * thump(n, 420, 160, 0.015, 0.001)
    return x + 0.55 * np.abs(x).max() * kick


job(takes("GunShot", 4), shot)
job("MineArm_3", same, -13)
job("Gust_3", same, -11)
job("EmpFire_4", same, -9)
job("EmpFire_2", same, -9)
job("Shockwave_2", same, -8.5)


# ---- new ----------------------------------------------------------------------------------------------------------
def ringing(n, seed, freqs, length, at):
    rng = np.random.default_rng(seed)
    t = np.arange(n) / SR - at
    return sum(rng.uniform(0.5, 1) * np.where(t >= 0, np.sin(2 * np.pi * f * rng.uniform(0.98, 1.02) * t) * np.exp(-np.maximum(t, 0) / (length * rng.uniform(0.6, 1.2))), 0)
               for f in freqs)


def put(y, x, at, gain):
    i = int(at * SR)
    m = min(len(x), len(y) - i)
    y[i:i + m] += gain * x[:m]


def note(f, length, dur=0.9):
    t = np.arange(int(dur * SR)) / SR
    return (np.sin(2 * np.pi * f * t) + 0.25 * np.sin(4 * np.pi * f * t) * np.exp(-t / 0.08)) * np.exp(-t / length) * np.minimum(t / 0.006, 1)


def repair(k):
    """an air wrench on three nuts, the lid clapping shut, two soft notes: done. Timed to CombatKit's pose (0.12, 0.30, 0.48 and 0.9 s)"""
    y = np.zeros(int(1.55 * SR))
    clank = norm(load("Clank_%d.wav" % (1 + k)))
    for j, at in enumerate((0.12, 0.30, 0.48)):
        m = int(0.15 * SR)
        burst = 0.5 * noise(m, 100 + 10 * k + j, 700, 4200) / 2 * np.minimum(np.arange(m) / (0.01 * SR), 1)
        for h in range(6):  # hammer blows, 42 a second
            a = 0.004 + h / 42
            burst += ringing(m, 200 + j * 7 + h, (640, 1130, 1870, 2650), 0.012, a) * 0.32 + 0.8 * thump(m, 260, 110, 0.012, a)
        t = np.arange(m) / SR
        whine = np.sin(2 * np.pi * np.cumsum(260 + 420 * np.minimum(t / 0.05, 1) + 25 * j) / SR)
        put(y, fades(burst + 0.35 * np.tanh(3 * whine), 0.004, 0.03), at, 0.42)
        put(y, clank, at + 0.13, 0.16)
    put(y, clank, 0.9, 0.55)
    put(y, thump(int(0.3 * SR), 170, 75, 0.06), 0.9, 0.6)
    for f, at in ((392.0, 0.66), (587.3, 0.80)):
        put(y, note(f * (1 + 0.0 * k), 0.22, 0.7), at, 0.3)
    return match(fades(y, 0.002, 0.06), db(-10))


def ring_noise(n, seed, shape):
    """noise with no seam: drawn as a spectrum, so its end runs on into its start"""
    rng = np.random.default_rng(seed)
    f = np.fft.rfftfreq(n, 1 / SR)
    x = np.fft.irfft(shape(np.maximum(f, 1)) * np.exp(2j * np.pi * rng.random(len(f))), n)
    return x / x.std()


def hump(lo, hi, slope=1.0):
    return lambda f: (f / lo) ** 2 / (1 + (f / lo) ** 2) / (1 + (f / hi) ** 2) * f ** (-0.5 * slope)


def fly(seconds, seed, lo, hi, hiss, flutter, whistle):
    n = int(seconds * SR)
    t = np.arange(n) / SR
    y = ring_noise(n, seed, hump(lo, hi)) + hiss * ring_noise(n, seed + 1, hump(1500, 4200, 0))
    y *= 1 + 0.28 * np.clip(ring_noise(n, seed + 2, lambda f: (f > 8) * (f < flutter)), -2, 2)
    for f, g in whistle:  # whole turns in the loop, or it clicks
        k = round(f * seconds)
        y += g * np.sin(2 * np.pi * k * t / seconds + 2.5 * np.sin(2 * np.pi * round(3 * seconds) * t / seconds))
    y = np.tanh(0.5 * y)
    return y * db(-13) / loud(y)


def guide_beep():
    """two short calls, 1 to 2 kHz with a breath of noise over them: ears place a wide, sharp-edged sound, not a hum"""
    y = np.zeros(int(0.34 * SR))
    for at, f in ((0.0, 880.0), (0.13, 1174.7)):
        m = int(0.095 * SR)
        t = np.arange(m) / SR
        ph = 2 * np.pi * f * t
        tone = np.sin(ph) + 0.45 * np.sin(2 * ph) + 0.25 * np.sin(3 * ph) + 0.12 * np.sin(5 * ph)
        put(y, fades(tone + 0.5 * noise(m, int(f), 900, 6000) * np.exp(-t / 0.03), 0.0015, 0.03), at, 0.4)
    return match(y, db(-10))


def gate_pass():
    n = int(0.62 * SR)
    t = np.arange(n) / SR
    air = noise(n, 300, 250, 2600) * np.minimum(t / 0.03, 1) * np.exp(-t / 0.09)
    y = 0.25 * norm(air) + 0.35 * thump(n, 180, 90, 0.05)
    for f, at in ((440.0, 0.0), (659.3, 0.075)):
        put(y, note(f, 0.16, 0.5), at, 0.4)
    return match(fades(y, 0.002, 0.08), db(-12))


def boost_pad(k):
    n = int(0.95 * SR)
    t = np.arange(n) / SR
    rush = sum(noise(n, 400 + 10 * k + j, c * 0.7, c * 1.5) * np.exp(-((t - 0.05 - 0.09 * j) / 0.13) ** 2) for j, c in enumerate((220, 420, 800, 1400)))
    tail = noise(n, 450 + k, 120, 900) * np.minimum(t / 0.1, 1) * np.exp(-t / 0.3)
    whirr = np.tanh(2 * np.sin(2 * np.pi * np.cumsum(110 + 240 * (1 - np.exp(-t / 0.16)) + 12 * k) / SR)) * np.exp(-t / 0.22)
    y = 0.5 * norm(rush) + 0.4 * norm(tail) + 0.22 * whirr + 0.8 * thump(n, 150, 52, 0.12)
    return match(fades(y, 0.002, 0.12), db(-9))


NEW = {
    "Repair_1": lambda: repair(0), "Repair_2": lambda: repair(1),
    "RocketFly": lambda: fly(2.0, 500, 160, 1100, 0.16, 38, ()),
    "LeaderFly": lambda: fly(3.0, 520, 75, 800, 0.10, 26, ((311, 0.22), (467, 0.12))),
    "GuideBeep": guide_beep, "GatePass": gate_pass, "BoostPad_1": lambda: boost_pad(0), "BoostPad_2": lambda: boost_pad(1),
}
for name, make in NEW.items():
    JOBS[name] = lambda name=name, make=make: save(name, make())

with ThreadPoolExecutor(8) as pool:
    for done in [pool.submit(f) for f in JOBS.values()]:
        done.result()
print(len(JOBS), "clips written")
