"""The trailers' music, synthesized from nothing (no samples, nothing to license).

    python Tools/trailer/music.py <out_dir>

Writes party.wav (trailer 1: 128 BPM party electro, ~62 s) and cinematic.wav (trailer 2: 90 BPM, dark to epic, ~62 s).
The edit (edit.py) cuts on these tracks' beat grids, so the tempos and section times here are the ones it uses.
"""
import sys
import wave
from pathlib import Path

import numpy as np
from scipy import signal

SR = 48000
rng = np.random.default_rng(7)


# ================= Building blocks =================

def t_of(seconds):
    return np.arange(int(seconds * SR)) / SR


def note_hz(n):
    """MIDI note number to Hz."""
    return 440.0 * 2 ** ((n - 69) / 12)


def env_adsr(n, a=0.005, d=0.1, s=0.7, r=0.1, length=None):
    length = n if length is None else length
    e = np.zeros(n)
    ai, di, ri = int(a * SR), int(d * SR), int(r * SR)
    hold = max(0, min(n, length) - ai - di)
    seg = np.concatenate([
        np.linspace(0, 1, max(ai, 1), endpoint=False),
        np.linspace(1, s, max(di, 1), endpoint=False),
        np.full(hold, s),
    ])[:n]
    e[:len(seg)] = seg
    last = seg[-1] if len(seg) else 0
    start = len(seg)
    tail = np.linspace(last, 0, max(ri, 1))
    e[start:start + len(tail)] = tail[:max(0, n - start)]
    return e


def saw(freq, t, phase=0.0):
    x = (freq * t + phase) % 1.0
    return 2 * x - 1


def poly_saw(freq, n):
    """Band-limited-ish saw (polyBLEP) for a constant frequency."""
    t = np.arange(n) / SR
    dt = freq / SR
    p = (freq * t + rng.random()) % 1.0
    y = 2 * p - 1
    m = p < dt
    pm = p[m] / dt
    y[m] -= pm + pm - pm * pm - 1
    m = p > 1 - dt
    pm = (p[m] - 1) / dt
    y[m] -= pm * pm + pm + pm + 1
    return y


def supersaw(freq, n, voices=7, detune=0.18):
    out = np.zeros(n)
    for i in range(voices):
        cents = (i - (voices - 1) / 2) / ((voices - 1) / 2) * detune * 100
        out += poly_saw(freq * 2 ** (cents / 1200), n)
    return out / voices


def lowpass(x, cutoff, order=2):
    b, a = signal.butter(order, min(cutoff, SR * 0.45) / (SR / 2), "low")
    return signal.lfilter(b, a, x)


def highpass(x, cutoff, order=2):
    b, a = signal.butter(order, cutoff / (SR / 2), "high")
    return signal.lfilter(b, a, x)


def bandpass(x, lo, hi, order=2):
    b, a = signal.butter(order, [lo / (SR / 2), min(hi, SR * 0.45) / (SR / 2)], "band")
    return signal.lfilter(b, a, x)


def sweep_lowpass(x, cut_from, cut_to, block=512):
    """A lowpass whose cutoff glides (log) from cut_from to cut_to across x - a filter sweep."""
    out = np.zeros_like(x)
    zi = None
    n = len(x)
    for s in range(0, n, block):
        frac = s / max(1, n - 1)
        cut = cut_from * (cut_to / cut_from) ** frac
        b, a = signal.butter(2, min(cut, SR * 0.45) / (SR / 2), "low")
        if zi is None:
            zi = signal.lfilter_zi(b, a) * 0
        out[s:s + block], zi = signal.lfilter(b, a, x[s:s + block], zi=zi)
    return out


def reverb_ir(seconds=2.2, decay=3.0, seed=1):
    r = np.random.default_rng(seed)
    t = t_of(seconds)
    env = np.exp(-decay * t / seconds * 2.3)
    left = r.standard_normal(len(t)) * env
    right = r.standard_normal(len(t)) * env
    left = lowpass(left, 7000)
    right = lowpass(right, 7000)
    left[:int(0.012 * SR)] *= np.linspace(0, 1, int(0.012 * SR))
    right[:int(0.017 * SR)] *= np.linspace(0, 1, int(0.017 * SR))
    norm = np.sqrt(np.sum(left ** 2))
    return left / norm, right / norm


def reverb(stereo, wet=0.25, seconds=2.2, seed=1):
    il, ir = reverb_ir(seconds, seed=seed)
    mono = stereo.mean(axis=1)
    wl = signal.fftconvolve(mono, il)[:len(mono)]
    wr = signal.fftconvolve(mono, ir)[:len(mono)]
    out = stereo.copy()
    out[:, 0] += wl * wet
    out[:, 1] += wr * wet
    return out


def delay(stereo, seconds, feedback=0.35, mix=0.3, pingpong=True):
    d = int(seconds * SR)
    out = stereo.copy()
    tap = stereo.copy()
    for k in range(1, 6):
        tap = np.roll(tap, d, axis=0)
        tap[:d] = 0
        tap *= feedback if k > 1 else 1.0
        g = mix * (feedback ** (k - 1))
        if pingpong:
            ch = k % 2
            out[:, ch] += tap[:, ch] * g * 1.4
        else:
            out += tap * g
    return out


def pan(mono, p):
    """p -1 left .. 1 right (constant power)."""
    a = (p + 1) * np.pi / 4
    return np.stack([mono * np.cos(a), mono * np.sin(a)], axis=1)


def soft_clip(x, drive=1.0):
    return np.tanh(x * drive) / np.tanh(drive)


class Track:
    def __init__(self, seconds):
        self.n = int(seconds * SR)
        self.buses = {}

    def bus(self, name):
        if name not in self.buses:
            self.buses[name] = np.zeros((self.n, 2))
        return self.buses[name]

    def add(self, name, at, sound, gain=1.0):
        if sound.ndim == 1:
            sound = np.stack([sound, sound], axis=1)
        s = int(at * SR)
        if s >= self.n:
            return
        e = min(self.n, s + len(sound))
        self.bus(name)[s:e] += sound[:e - s] * gain


# ================= Instruments =================

def kick(length=0.45, punch=1.0, low=42.0):
    t = t_of(length)
    f = low + (150 - low) * np.exp(-t * 28)
    ph = 2 * np.pi * np.cumsum(f) / SR
    body = np.sin(ph) * np.exp(-t * (6.5 / length * 0.45))
    click = highpass(rng.standard_normal(len(t)), 1500) * np.exp(-t * 300) * 0.35
    return soft_clip((body + click) * punch, 1.6)


def clap(length=0.35):
    t = t_of(length)
    noise = bandpass(rng.standard_normal(len(t)), 900, 6000)
    env = np.zeros(len(t))
    for k, off in enumerate([0.0, 0.011, 0.022]):
        s = int(off * SR)
        env[s:] += np.exp(-(t[:len(t) - s]) * (90 if k < 2 else 16))
    return noise * env * 0.7


def snare(length=0.3):
    t = t_of(length)
    tone = np.sin(2 * np.pi * 190 * t) * np.exp(-t * 30)
    noise = highpass(rng.standard_normal(len(t)), 1200) * np.exp(-t * 18)
    return (tone * 0.6 + noise * 0.7)


def hat(length=0.05, open_=False):
    length = 0.28 if open_ else length
    t = t_of(length)
    noise = highpass(rng.standard_normal(len(t)), 7000, 4)
    return noise * np.exp(-t * (14 if open_ else 90)) * 0.35


def tom(freq=90, length=0.9):
    t = t_of(length)
    f = freq * (1 + 0.6 * np.exp(-t * 18))
    ph = 2 * np.pi * np.cumsum(f) / SR
    body = np.sin(ph) * np.exp(-t * 4.5)
    skin = lowpass(rng.standard_normal(len(t)), 1800) * np.exp(-t * 25) * 0.4
    return soft_clip((body + skin) * 1.2, 1.4)


def boom(length=4.0):
    """A cinematic hit: a sub drop, a body and a noise crash."""
    t = t_of(length)
    f = 30 + 60 * np.exp(-t * 6)
    sub = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 0.9)
    crash = lowpass(rng.standard_normal(len(t)), 5000) * np.exp(-t * 2.2) * 0.35
    thud = lowpass(rng.standard_normal(len(t)), 300) * np.exp(-t * 9) * 1.2
    return soft_clip(sub * 1.3 + crash + thud, 1.3)


def riser(length, lo=300, hi=9000):
    n = int(length * SR)
    noise = rng.standard_normal(n)
    out = np.zeros(n)
    block = 1024
    zi = None
    for s in range(0, n, block):
        frac = s / n
        c = lo * (hi / lo) ** (frac ** 1.4)
        b, a = signal.butter(2, [c * 0.7 / (SR / 2), min(c * 1.4, SR * 0.45) / (SR / 2)], "band")
        if zi is None:
            zi = np.zeros(max(len(a), len(b)) - 1)
        out[s:s + block], zi = signal.lfilter(b, a, noise[s:s + block], zi=zi)
    env = np.linspace(0, 1, n) ** 2.2
    # A rising tone under it.
    t = np.arange(n) / SR
    f = 110 * (8 ** (t / length) )
    tone = np.sin(2 * np.pi * np.cumsum(f) / SR) * 0.15
    return (out * 1.8 + tone) * env


def downlifter(length=2.0):
    n = int(length * SR)
    t = np.arange(n) / SR
    noise = sweep_lowpass(rng.standard_normal(n), 8000, 200)
    return noise * np.exp(-t * 1.8) * 0.6


def braam(root, length=3.0):
    """A low brass-ish blast: detuned saws through a lowpass that opens and closes."""
    n = int(length * SR)
    t = np.arange(n) / SR
    x = sum(supersaw(note_hz(root + iv), n, 5, 0.12) for iv in (0, 7, 12)) / 3
    x += 0.6 * np.sin(2 * np.pi * note_hz(root - 12) * t)
    out = np.zeros(n)
    block = 512
    zi = None
    for s in range(0, n, block):
        tt = s / SR
        c = 180 + 2600 * np.exp(-((tt - 0.25) ** 2) / 0.12) + 500 * np.exp(-tt)
        b, a = signal.butter(2, c / (SR / 2), "low")
        if zi is None:
            zi = np.zeros(2)
        out[s:s + block], zi = signal.lfilter(b, a, x[s:s + block], zi=zi)
    env = env_adsr(n, 0.04, 0.6, 0.6, 1.0, n - int(1.0 * SR))
    return soft_clip(out * env * 1.6, 1.5)


def pad(notes, length, cutoff=1800, detune=0.22):
    n = int(length * SR)
    x = sum(supersaw(note_hz(m), n, 5, detune) for m in notes) / len(notes)
    x = lowpass(x, cutoff)
    return x * env_adsr(n, 0.6, 0.5, 0.85, 1.2, n - int(1.2 * SR))


def stab(notes, length=0.22, cutoff=4200):
    n = int(length * SR)
    x = sum(supersaw(note_hz(m), n, 7, 0.2) for m in notes) / len(notes)
    t = np.arange(n) / SR
    x = lowpass(x, cutoff) * np.exp(-t * 9)
    return x


def pluck(m, length=0.3, bright=6000):
    n = int(length * SR)
    t = np.arange(n) / SR
    x = poly_saw(note_hz(m), n) * 0.6 + np.sign(np.sin(2 * np.pi * note_hz(m) * t)) * 0.4
    x = lowpass(x, bright) * np.exp(-t * 7)
    return x


def bass_note(m, length, cutoff=900, sub=0.6):
    n = int(length * SR)
    t = np.arange(n) / SR
    x = poly_saw(note_hz(m), n) * 0.7 + np.sin(2 * np.pi * note_hz(m) * t) * sub
    x = lowpass(x, cutoff, 2)
    return soft_clip(x * env_adsr(n, 0.004, 0.08, 0.8, 0.03), 1.4)


def sidechain(bus, beats, beat_len, depth=0.75, release=0.22):
    """Ducks the bus on every kick (at the times in beats)."""
    n = len(bus)
    g = np.ones(n)
    rel = int(release * SR)
    curve = 1 - depth * (1 - np.linspace(0, 1, rel)) ** 2
    for b in beats:
        s = int(b * SR)
        if s >= n:
            continue
        e = min(n, s + rel)
        g[s:e] = np.minimum(g[s:e], curve[:e - s])
    return bus * g[:, None]


def master(track, gains, limit=0.93):
    mix = np.zeros((track.n, 2))
    for name, g in gains.items():
        if name in track.buses:
            mix += track.buses[name] * g
    # Glue: gentle saturation then a peak normalise.
    mix = soft_clip(mix * 0.9, 1.15)
    peak = np.max(np.abs(mix))
    return mix / peak * limit


def write_wav(path, stereo):
    data = (np.clip(stereo, -1, 1) * 32767).astype(np.int16)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


# ================= Trailer 1: party =================

def party(out):
    bpm = 128
    beat = 60 / bpm
    bar = beat * 4
    total = 33 * bar + 3.0  # 32 bars and the logo's tail
    tr = Track(total)
    # C G Am F, twice per 8 bars (2 bars each? no: one bar each, a four bar loop).
    prog = [(48, [60, 64, 67, 72]), (43, [59, 62, 67, 71]), (45, [60, 64, 69, 72]), (41, [60, 65, 69, 72])]

    def section(b):
        if b < 4: return "intro"
        if b < 12: return "groove"
        if b < 20: return "drop"
        if b < 22: return "break"
        if b < 30: return "drop2"
        if b < 32: return "outro"
        return "end"

    kicks = []
    lead_line = [72, 74, 76, 79, 76, 74, 72, 67, 69, 72, 74, 76, 74, 72, 69, 67]
    for b in range(33):
        s = section(b)
        t0 = b * bar
        root, chord = prog[b % 4]
        # Chords
        if s == "intro":
            p = pad(chord, bar + 0.4, cutoff=500 + b * 350)
            tr.add("pad", t0, pan(p, 0), 0.5)
        elif s in ("groove", "drop", "drop2", "break"):
            if s == "break":
                tr.add("pad", t0, pan(pad(chord, bar + 0.5, cutoff=1400), 0), 0.55)
            else:
                for k in range(8):
                    if k in (0, 3, 6) or (s != "groove" and k in (2, 5, 7)):
                        st = stab(chord, 0.2, 3000 if s == "groove" else 5200)
                        tr.add("chords", t0 + k * beat / 2, pan(st, -0.3 if k % 2 else 0.3), 0.5)
                tr.add("pad", t0, pan(pad(chord, bar + 0.3, cutoff=2200), 0), 0.25)
        # Drums
        if s in ("groove", "drop", "drop2") or (s == "outro" and b == 30):
            for k in range(4):
                tr.add("kick", t0 + k * beat, kick(), 1.0)
                kicks.append(t0 + k * beat)
            for k in (1, 3):
                tr.add("clap", t0 + k * beat, clap(), 0.8)
            for k in range(8):
                tr.add("hats", t0 + k * beat / 2 + (beat / 4 if True else 0), hat(open_=(k % 2 == 0) and s != "groove"), 0.5)
                tr.add("hats", t0 + k * beat / 2, hat(), 0.35)
            if s != "groove":
                for k in range(16):
                    if k % 4 == 2:
                        tr.add("hats", t0 + k * beat / 4, hat(), 0.25)
        if s == "intro" and b >= 2:
            for k in range(8):
                tr.add("hats", t0 + k * beat / 2, hat(), 0.25)
        # Bass: octave pumping eighths
        if s in ("groove", "drop", "drop2"):
            for k in range(8):
                m = root - 12 + (12 if k % 2 else 0)
                tr.add("bass", t0 + k * beat / 2, bass_note(m, beat / 2 * 0.92, 700 if s == "groove" else 1300), 0.55)
        # Lead in the drops
        if s in ("drop", "drop2"):
            phrase = (b - (12 if s == "drop" else 22)) % 4
            for k in range(4):
                m = lead_line[(phrase * 4 + k) % len(lead_line)]
                tr.add("lead", t0 + k * beat, pan(pluck(m, beat * 0.9, 7000), 0.15), 0.45)
                if k in (1, 3):
                    tr.add("lead", t0 + k * beat + beat / 2, pan(pluck(m + 12 if k == 3 else m, beat * 0.45, 8000), -0.15), 0.25)
        # Fills, risers and hits
        if b == 3:
            tr.add("fx", t0, pan(riser(bar), 0), 0.6)
        if b in (10, 11, 20, 21, 28, 29):
            if b in (11, 21, 29):
                for k in range(16):
                    tr.add("snare", t0 + k * beat / 4, snare(), 0.18 + 0.5 * k / 16)
            if b in (10, 20, 28):
                tr.add("fx", t0, pan(riser(bar * 2), 0), 0.55)
        if b in (12, 22, 30, 4):
            tr.add("fx", t0, boom(3.0) * (0.7 if b == 4 else 1.0), 0.65)
            tr.add("fx", t0, pan(downlifter(2.5), 0), 0.35)
        if b == 20:
            tr.add("fx", t0, pan(downlifter(3.0), 0), 0.5)
        if b == 31:
            # The breath before the logo: the chords held, a swell and a roll into the last hit.
            tr.add("pad", t0, pan(pad([48, 55, 60, 64, 67], bar + 0.2, cutoff=1200), 0), 0.5)
            tr.add("fx", t0, pan(riser(bar, 500, 12000), 0), 0.7)
            for k in range(8):
                tr.add("snare", t0 + bar / 2 + k * beat / 4, snare(), 0.2 + 0.5 * k / 8)
        if b == 32:
            tr.add("fx", t0, boom(4.0), 1.0)
            tr.add("pad", t0, pan(pad([48, 55, 60, 64, 67, 72], 4.0, cutoff=2500), 0), 0.6)
            tr.add("chords", t0, pan(stab([60, 64, 67, 72], 0.6, 6000), 0), 0.8)
            tr.add("kick", t0, kick(0.8, 1.2), 1.0)
            kicks.append(t0)

    for name in ("pad", "chords", "bass", "lead"):
        if name in tr.buses:
            tr.buses[name] = sidechain(tr.buses[name], kicks, beat, 0.8 if name != "lead" else 0.35)
    tr.buses["chords"] = reverb(tr.buses["chords"], 0.3)
    tr.buses["lead"] = reverb(delay(tr.buses["lead"], beat * 0.75, 0.35, 0.3), 0.25)
    tr.buses["pad"] = reverb(tr.buses["pad"], 0.4, 3.0)
    tr.buses["clap"] = reverb(tr.buses["clap"], 0.25, 1.2, seed=3)
    tr.buses["fx"] = reverb(tr.buses["fx"], 0.3, 3.0, seed=4)
    mix = master(tr, {"kick": 0.95, "clap": 0.6, "snare": 0.5, "hats": 0.35, "bass": 0.75, "chords": 0.55,
                      "pad": 0.45, "lead": 0.55, "fx": 0.6})
    write_wav(out / "party.wav", mix)


# ================= Trailer 2: cinematic =================

def cinematic(out):
    bpm = 90
    beat = 60 / bpm
    bar = beat * 4  # 2.667 s
    total = 24 * bar  # 64 s
    tr = Track(total)
    # D minor: Dm Bb F C
    prog = [(38, [62, 65, 69]), (34, [58, 62, 65]), (41, [60, 65, 69]), (36, [60, 64, 67])]

    # Sections (bars): 0-3 dark, 4-9 pulse, 10-11 build, 12 silence-ish hit, 13-19 epic, 20-21 build, 22 hit/logo
    for b in range(24):
        t0 = b * bar
        root, chord = prog[b % 4]
        # Drone always (darker at first)
        if b < 22:
            tr.add("pad", t0, pan(pad([root, root + 7, root + 12] + ([chord[1]] if b >= 4 else []), bar + 0.8,
                                      cutoff=350 + min(b, 12) * 140), 0), 0.95 if b < 4 else 0.6)
        if b == 2:
            tr.add("fx", t0, boom(3.5), 0.5)
        # Ticking clock, the race about to start
        if b < 10:
            for k in range(8):
                tick = highpass(rng.standard_normal(int(0.02 * SR)), 4000) * np.exp(-t_of(0.02) * 200)
                tr.add("perc", t0 + k * beat / 2, pan(tick, 0.4 if k % 2 else -0.4), 0.25 if k % 2 else 0.4)
        # Sub pulses
        if 4 <= b < 12:
            for k in range(4):
                tr.add("kick", t0 + k * beat, kick(0.6, 0.8, 38), 0.55 if k % 2 else 0.8)
        # Ostinato 16ths from bar 4
        if 4 <= b < 22 and b != 12:
            pattern = [0, 12, 7, 12, 3, 12, 7, 12] if b % 4 != 1 else [0, 12, 5, 12, 2, 12, 5, 12]
            base = root + 24
            for k in range(16):
                m = base + pattern[k % 8] - (12 if pattern[k % 8] == 12 and b < 8 else 0)
                bright = 1800 + (b - 4) * 400
                tr.add("arp", t0 + k * beat / 4, pan(pluck(m, beat / 4 * 1.6, bright), 0.35 if k % 2 else -0.35),
                       0.22 + (0.1 if b >= 13 else 0))
        # Braams at section heads
        if b in (0, 4, 8):
            tr.add("brass", t0, pan(braam(root - 12 if b else 26, 3.5), 0), 0.7 if b else 0.9)
            tr.add("fx", t0, boom(4.0), 0.7)
        if b in (13, 17, 22):
            tr.add("brass", t0, pan(braam(root, 3.0), 0), 0.8)
        # Build: toms and a riser
        if b in (10, 11):
            for k in range(8 if b == 10 else 16):
                step = beat / 2 if b == 10 else beat / 4
                tr.add("toms", t0 + k * step, tom(85 + 10 * (k % 3), 0.7), 0.4 + 0.4 * (k / 16))
            if b == 10:
                tr.add("fx", t0, pan(riser(bar * 2, 200, 10000), 0), 0.6)
        if b in (20, 21):
            for k in range(16):
                tr.add("toms", t0 + k * beat / 4, tom(80 + 12 * (k % 4), 0.6), 0.45 + 0.4 * (k / 16) * (b - 19))
                tr.add("snare", t0 + k * beat / 4, snare(), 0.1 + 0.35 * (k / 16) * (b - 19))
            if b == 20:
                tr.add("fx", t0, pan(riser(bar * 2, 200, 11000), 0), 0.7)
        # The drop: epic drums
        if 13 <= b < 20:
            for k in range(4):
                tr.add("kick", t0 + k * beat, kick(0.5, 1.1, 40), 1.0)
            for k in (1, 3):
                tr.add("snare", t0 + k * beat, snare(0.4), 0.8)
                tr.add("clap", t0 + k * beat, clap(), 0.4)
            for k in (0, 1.5, 2.5, 3.5):
                tr.add("toms", t0 + k * beat, tom(70, 1.0), 0.6)
            for k in range(8):
                tr.add("hats", t0 + k * beat / 2, hat(open_=(k % 2 == 1)), 0.3)
            for k in range(8):
                tr.add("bass", t0 + k * beat / 2, bass_note(root - 12, beat / 2 * 0.9, 900), 0.6)
            tr.add("strings", t0, pan(pad(chord + [chord[0] + 12], bar + 0.5, cutoff=3200, detune=0.15), 0), 0.45)
        if b == 12:
            # The breath before the drop: a hit, then near silence and a reverse swell.
            tr.add("fx", t0, boom(3.0), 0.9)
            tr.add("fx", t0 + bar - 1.4, pan(riser(1.4, 800, 12000), 0), 0.7)
        if b == 13:
            tr.add("fx", t0, boom(4.0), 1.0)
        if b == 22:
            tr.add("fx", t0, boom(5.0), 1.1)
            tr.add("kick", t0, kick(1.0, 1.3, 36), 1.0)
            tr.add("strings", t0, pan(pad([38, 45, 50, 57, 62, 65, 69], 5.0, cutoff=2600), 0), 0.7)
            tr.add("toms", t0, tom(60, 2.0), 1.0)

    tr.buses["arp"] = reverb(delay(tr.buses["arp"], beat * 0.75, 0.3, 0.25), 0.3, 2.5)
    tr.buses["pad"] = reverb(tr.buses["pad"], 0.45, 3.5)
    tr.buses["brass"] = reverb(tr.buses["brass"], 0.4, 3.5, seed=5)
    tr.buses["strings"] = reverb(tr.buses["strings"], 0.4, 3.0, seed=6)
    tr.buses["toms"] = reverb(tr.buses["toms"], 0.35, 2.5, seed=7)
    tr.buses["snare"] = reverb(tr.buses["snare"], 0.3, 2.0, seed=8)
    tr.buses["fx"] = reverb(tr.buses["fx"], 0.35, 4.0, seed=9)
    mix = master(tr, {"pad": 0.55, "perc": 0.5, "kick": 0.9, "arp": 0.5, "brass": 0.7, "toms": 0.7, "snare": 0.5,
                      "clap": 0.35, "hats": 0.25, "bass": 0.6, "strings": 0.5, "fx": 0.7})
    write_wav(out / "cinematic.wav", mix)


if __name__ == "__main__":
    out = Path(sys.argv[1] if len(sys.argv) > 1 else ".")
    out.mkdir(parents=True, exist_ok=True)
    party(out)
    cinematic(out)
    print("written", out / "party.wav", out / "cinematic.wav")
