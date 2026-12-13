"""Car-sized hits mixed from recorded metal and wood knocks ("100 CC0 metal and wood SFX", rubberduck, CC0).
Run: python mix_cc0_impacts.py ArtSource/Sfx/cc0_wood_metal Assets/_Game/Resources/Sfx

The recordings are of small things: each is lowered (a bigger one rings lower and longer) and laid over a heavy thump.
Every layer is cut to its blow, so all of them land together. Each clip is as loud (first 0.12 s) as its family was."""
import glob, os, subprocess, sys
import numpy as np

SR = 44100
SRC, DST = sys.argv[1], sys.argv[2]

# clip: [(recording, speed, gain, delay s)], longest length s
MIX = {
    # car against car: the main blow, the panel over it, the wreck
    "Bump_3": ([("metal_slam_01", 0.85, 1.0, 0), ("metal_sheet_05", 0.6, 0.45, 0), ("wood_slam_01", 0.7, 0.4, 0)], 0.6),
    "Bump_4": ([("misc_06", 0.8, 1.0, 0), ("metal_sheet_01", 0.55, 0.4, 0), ("metal_slam_01", 1.0, 0.5, 0.004)], 0.6),
    "Clank_2": ([("metal_sheet_01", 0.7, 1.0, 0), ("metal_sheet_05", 0.8, 0.4, 0)], 0.6),
    "Clank_3": ([("metal_sheet_02", 0.65, 1.0, 0)], 0.6),
    "Clank_4": ([("metal_sheet_03", 0.75, 1.0, 0), ("metal_hit_03", 0.7, 0.4, 0)], 0.7),
    "Crunch_3": ([("metal_slam_01", 0.7, 1.0, 0), ("metal_sheet_06", 0.6, 0.8, 0.005), ("wood_breaking_01", 0.5, 0.35, 0.02),
                  ("metal_falling_01", 0.7, 0.16, 0.18)], 1.1),
    "Crunch_4": ([("misc_06", 0.65, 1.0, 0), ("metal_sheet_03", 0.55, 0.85, 0), ("metal_sheet_02", 0.5, 0.45, 0.07),
                  ("metal_falling_01", 0.8, 0.14, 0.25)], 1.1),
    # guardrail, container, pole
    "Impact_Metal0": ([("metal_sheet_03", 0.62, 1.0, 0), ("metal_slam_01", 0.8, 0.7, 0)], 0.9),
    "Impact_Metal1": ([("metal_sheet_01", 0.6, 1.0, 0), ("misc_06", 0.9, 0.7, 0)], 0.8),
    "Impact_Metal2": ([("metal_sheet_06", 0.7, 1.0, 0), ("metal_slam_01", 0.9, 0.7, 0)], 0.9),
    # crate, fence, pallet
    "Impact_Wood0": ([("wood_slam_01", 0.85, 1.0, 0), ("wood_hit_09", 0.9, 0.5, 0)], 0.45),
    "Impact_Wood1": ([("wood_slam_02", 0.8, 1.0, 0), ("wood_hit_08", 0.8, 0.5, 0)], 0.5),
    "Impact_Wood2": ([("wood_slam_03", 0.85, 1.0, 0), ("wood_hit_09", 0.8, 0.4, 0)], 0.5),
    # cone, bollard, barrel: a hollow tok with a little slap
    "Impact_Plastic0": ([("wood_hit_07", 0.75, 1.0, 0), ("wood_hit_04", 0.8, 0.35, 0)], 0.35),
    "Impact_Plastic1": ([("wood_misc_08", 0.6, 1.0, 0), ("wood_hit_04", 0.7, 0.4, 0)], 0.35),
    "Impact_Plastic2": ([("wood_hit_05", 0.95, 1.0, 0), ("wood_hit_07", 0.65, 0.5, 0), ("wood_hit_06", 0.7, 0.12, 0)], 0.35),
    # wall, kerb, rock: a dead heavy knock with a hard edge, no ring
    "Impact_Concrete0": ([("wood_slam_04", 0.65, 1.0, 0), ("wood_slam_03", 0.5, 0.5, 0), ("hammer_04", 0.4, 0.2, 0)], 0.5),
    "Impact_Concrete1": ([("wood_slam_01", 0.55, 1.0, 0), ("hammer_04", 0.35, 0.22, 0)], 0.5),
    "Impact_Concrete2": ([("wood_slam_03", 0.6, 1.0, 0), ("misc_06", 0.75, 0.5, 0), ("hammer_04", 0.45, 0.16, 0)], 0.5),
}
# family: the clips it is made as loud as
SET = {"Metal": 0.2, "Wood": 0.22, "Plastic": 0.18, "Concrete": 0.25}  # the materials: the old takes were mostly bass, heard as less
LIKE = {"Bump": ["Bump_1", "Bump_2"], "Clank": ["Clank_1"], "Crunch": ["Crunch_1", "Crunch_2"]}


def load(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).astype(np.float64)


def clip(name):
    hits = [p for e in (".wav", ".ogg") for p in glob.glob(os.path.join(DST, name + e))]
    return hits[0] if hits else None


def slower(y, speed):
    n = int(len(y) / speed)
    return np.interp(np.arange(n) * speed, np.arange(len(y)), y)


def at_blow(x):
    n = 88
    e = np.sqrt((x[:len(x) // n * n].reshape(-1, n) ** 2).mean(1) + 1e-12)
    start = max(0, int(np.argmax(e > e.max() * 0.4)) * n - n)
    y = x[start:].copy()
    y[:44] *= np.linspace(0, 1, 44)
    return y


def loudness(y):
    n = int(0.12 * SR)
    return np.sqrt((y[:n] ** 2).sum() / n)


def save(y, name):
    out = os.path.join(DST, name)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-", "-c:a", "pcm_s16le",
                    out + ".wav"], input=np.clip(y, -1, 1).astype(np.float32).tobytes(), check=True)
    if os.path.exists(out + ".ogg"): os.remove(out + ".ogg")
    if os.path.exists(out + ".ogg.meta"): os.replace(out + ".ogg.meta", out + ".wav.meta")


target = {k: np.mean([loudness(load(clip(n))) for n in names]) for k, names in LIKE.items()}
for name, (layers, length) in MIX.items():
    n = int(length * SR)
    y = np.zeros(n)
    for source, speed, gain, delay in layers:
        x = slower(at_blow(load(os.path.join(SRC, source + ".ogg"))), speed)
        x /= np.abs(x).max()
        i = int(delay * SR)
        m = min(len(x), n - i)
        y[i:i + m] += x[:m] * gain
    y -= y.mean()
    y = np.tanh(1.3 * y / np.abs(y).max())      # glued, the very peak rounded
    tail = int(min(0.25, length * 0.4) * SR)
    y[-tail:] *= np.linspace(1, 0, tail) ** 1.5
    want = target.get(name.split("_")[0]) or SET[name.split("_")[1][:-1]]
    y *= min(want / loudness(y), 10 ** (-1 / 20) / np.abs(y).max())
    save(y, name)
    print(f"{name:18s} {length:.2f} s  loudness {loudness(y):.3f} (wanted {want:.3f})  peak {np.abs(y).max():.2f}")
