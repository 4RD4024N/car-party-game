"""The football crowd, from CC0 recordings (ArtSource/Sfx/crowd) thickened with many sung voices.
   python ArtSource/Sfx/_build/make_crowd.py   (from the project's root) -> Resources/Sfx/Crowd*.ogg"""
import numpy as np, soundfile as sf
from scipy.signal import butter, sosfilt, resample_poly, fftconvolve
R = 44100
SRC, OUT = 'ArtSource/Sfx/crowd/', 'Assets/_Game/Resources/Sfx/'
rng = np.random.default_rng(11)

def load(name):
    x, r = sf.read(SRC + name)
    x = x.mean(1) if x.ndim > 1 else x
    if r != R: x = resample_poly(x, R, r)
    return x / np.sqrt((x ** 2).mean())

def band(x, lo, hi): return sosfilt(butter(2, [lo, hi], 'band', fs=R, output='sos'), x)
def low(x, f): return sosfilt(butter(2, f, 'low', fs=R, output='sos'), x)
def pitched(x, k): return np.interp(np.arange(0, len(x) - 1, k), np.arange(len(x)), x)
def env(n, *points): return np.interp(np.arange(n) / R, [p[0] for p in points], [p[1] for p in points])

def hall(x, seconds=1.1, wet=0.45):
    """a bowl of concrete round them"""
    n = int(seconds * R)
    tail = rng.normal(size=n) * np.exp(-np.arange(n) / R * 5.0)
    tail = low(tail, 3200)
    tail /= np.sqrt((tail ** 2).sum())
    y = fftconvolve(x, tail)[:len(x)]
    return x * (1 - wet) + y * wet

FORMANTS = {'a': [(760, 110, 1.0), (1220, 120, 0.55), (2600, 200, 0.22)], 'o': [(430, 90, 1.0), (850, 100, 0.5), (2400, 200, 0.08)], 'e': [(520, 90, 1.0), (1850, 140, 0.45), (2550, 200, 0.25)]}

def voices(seconds, count, vowel, pitch, spread=0.09):
    """many throats on one vowel; pitch: points (s, share of each one's own note)"""
    n = int(seconds * R); out = np.zeros(n); t = np.arange(n) / R
    for _ in range(count):
        high = rng.random() < 0.35
        f0 = rng.uniform(210, 330) if high else rng.uniform(118, 205)
        late = rng.exponential(spread)
        bend = np.interp(t - late, [p[0] for p in pitch], [p[1] for p in pitch])
        wander = 1 + 0.012 * np.interp(t, np.arange(0, seconds + 0.2, 0.09), rng.normal(size=len(np.arange(0, seconds + 0.2, 0.09))))
        phase = np.cumsum(f0 * bend * wander) / R
        buzz = 2 * (phase % 1) - 1
        buzz = low(buzz, 2600) + rng.normal(size=n) * 0.16
        throat = np.zeros(n)
        k = rng.uniform(0.92, 1.08) * (1.13 if high else 1)
        for f, w, g in FORMANTS[vowel]:
            sos = butter(1, [(f - w) * k, (f + w) * k], 'band', fs=R, output='sos')
            throat += sosfilt(sos, buzz) * g
        life = rng.uniform(0.75, 1.15)
        throat *= np.interp((t - late) / life, [0, 0.12, 0.5, 1.2, 2.2], [0, 1, 0.95, 0.5, 0], left=0, right=0) if seconds < 4 else 1
        out += throat * rng.uniform(0.3, 1.0) / count ** 0.5
    return out / np.sqrt((out ** 2).mean() + 1e-9)

def save(name, x, peak, fade=0.25):
    if fade: x = x * np.minimum(1, np.minimum(np.arange(len(x)) / (0.012 * R), (len(x) - np.arange(len(x))) / (fade * R)))
    x = x / np.abs(x).max() * peak
    with sf.SoundFile(OUT + name + '.ogg', 'w', R, 1, format='OGG', subtype='VORBIS') as f:   # in pieces: the encoder's stack is small
        for i in range(0, len(x), 4096): f.write(x[i:i + 4096].astype(np.float32))
    print(name, round(len(x) / R, 2), 's rms', round(float(np.sqrt((x ** 2).mean())), 3))

shout, ooh, clap = load('shouting_cc0.ogg'), load('ooh_cc0.ogg'), load('applause_cc0.ogg')

def murmur(n):
    """the same minute of talk laid over itself, each time lower and elsewhere: nobody is heard by himself"""
    y = np.zeros(n)
    for k in range(7):
        p = pitched(shout, rng.uniform(0.78, 1.04))
        y += np.resize(np.roll(p, rng.integers(len(p))), n) * rng.uniform(0.6, 1)
    return y / np.sqrt((y ** 2).mean())

# the bed: a loop, its end faded into its start
n, over = 22 * R, 2 * R
bed = hall(band(murmur(n + over), 130, 2400), 1.3, 0.6)
bed += 0.12 * np.resize(low(clap[R:-3 * R], 3000), n + over) * env(n + over, (0, 0), (5, 0), (7, 1), (11, 0), (24, 0))
ramp = np.sqrt(np.linspace(0, 1, over))
loop = bed[over:].copy()
loop[-over:] = loop[-over:] * ramp[::-1] + bed[:over] * ramp
save('CrowdBed', loop, 0.6, 0)

def oohs(n, lows):
    y = np.zeros(n)
    for _ in range(9):
        p = pitched(ooh, rng.uniform(*lows)); at = rng.integers(0, int(0.16 * R)); m = min(len(p), n - at)
        y[at:at + m] += p[:m]
    return y / np.sqrt((y ** 2).mean())

for i in (1, 2, 3):     # a hard hit: up they come, and down again
    n = int(2.5 * R)
    x = 0.75 * voices(2.5, 46, 'e' if i == 2 else 'o', [(0, 0.86), (0.35, 1.22), (1.0, 1.16), (2, 0.95)]) + 0.55 * oohs(n, (0.9, 1.25)) + 0.7 * band(murmur(n), 250, 4200)
    save(f'CrowdRise_{i}', hall(x) * env(n, (0, 0), (0.09, 0.55), (0.4, 1), (1.0, 0.7), (2.5, 0)), 0.85)
for i in (1, 2, 3):     # off the woodwork: aaaah, sinking
    n = int(2.9 * R)
    x = 1.25 * voices(2.9, 70, 'a', [(0, 1.0), (0.18, 1.2), (0.6, 1.1), (1.5, 0.8), (2.6, 0.64)], 0.07) + 0.3 * oohs(n, (0.72, 0.95)) + 0.3 * band(murmur(n), 250, 3000)
    save(f'CrowdAah_{i}', hall(x) * env(n, (0, 0), (0.05, 0.6), (0.25, 1), (1.1, 0.8), (2.0, 0.3), (2.9, 0)), 0.9)
for i in (1, 2):        # a goal: a roar that stays up, then clapping
    n = int(6.2 * R)
    x = 1.0 * voices(6.2, 90, 'e', [(0, 0.95), (0.3, 1.35), (2.5, 1.25), (6, 1.0)], 0.16) + 1.0 * band(murmur(n), 250, 5200) + 0.3 * voices(6.2, 40, 'a', [(0, 1), (0.5, 1.45), (4, 1.2)], 0.2)
    x = x * env(n, (0, 0), (0.12, 0.7), (0.5, 1), (2.6, 0.85), (5, 0.35), (6.2, 0)) + 0.75 * clap[3 * R:3 * R + n] * env(n, (0, 0), (1.2, 0.2), (3, 0.9), (5, 0.7), (6.2, 0))
    save(f'CrowdGoal_{i}', hall(x), 0.92, 0.8)
