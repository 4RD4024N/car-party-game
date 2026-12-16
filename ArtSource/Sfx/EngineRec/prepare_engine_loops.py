"""Engine recordings -> seamless loops for EngineSynth's recorded layer (Assets/_Game/Resources/EngineRec/<folder>/).

  python prepare_engine_loops.py "<folder holding the engine folders>" [folder ...]

Every engine folder that holds <name>_idle_exhaust_t1.wav is done (or only the ones named). The pack is recorded to
the engine recording sheet (engine-sim, exhaust only, 48 kHz mono, one fixed gain per engine); its not.txt gives the
rpm of each take ("Devirler: load_1..5 = ... | off_1..3 = ..."), the redline ("Kirmizi cizgi: 6600 rpm") and the
cylinders ("Silindir: 8"; the first six packs predate that line and are listed below). The folder keeps its name in
the game: a car plays EngineRec/<CarTuning.engineRecording>.

Take t1 of idle, load_1..5 and off_1..3; cut each to a whole number of engine cycles (two turns) so the loop point
falls on the same spot of the cycle, then crossfade the take's continuation into the head. Each loop is levelled on
its own: the takes' raw levels jump between rpm points (idle sits ~45 dB under full load), so loudness is shaped in
the game by load and revs (EngineRecording), not carried in the files. Files are named <kind>_<rpm>.wav, and
engine.txt carries the redline and cylinders. Idle rpm is measured from the take (autocorrelation), not written in
the notes.
"""
import os, re, sys, uuid
import numpy as np
import soundfile as sf

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "Assets", "_Game", "Resources", "EngineRec"))

# packs recorded before not.txt carried the cylinder count
CYLINDERS = {"v8": 8, "diesel": 4, "standard": 4, "buzzy": 4, "sport": 6, "v10": 12}
LOOP_SECONDS = 2.5
FADE_SECONDS = 0.06
SKIP_SECONDS = 2.0      # settle after the take starts
TARGET_RMS = 0.2
PEAK_LIMIT = 0.95

META = """fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 0
    quality: 1
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def loop(x, sr, rpm):
    cycle = 120.0 / rpm
    n = int(round(round(LOOP_SECONDS / cycle) * cycle * sr))
    fade = int(FADE_SECONDS * sr)
    start = int(SKIP_SECONDS * sr)
    seg = x[start:start + n + fade]
    if len(seg) < n + fade:
        raise SystemExit("take too short for a %d rpm loop" % rpm)
    out = seg[:n].copy()
    t = np.linspace(0.0, 1.0, fade, endpoint=False)
    a, b = np.sin(t * np.pi / 2), np.cos(t * np.pi / 2)
    # head and continuation are the same engine at the same point of its cycle: an equal-power fade swells up to +3 dB
    # there, so it is taken down by how alike the two are (EngineRecording.FlattenSeam does the same to older loops)
    head, tail = seg[:fade], seg[n:n + fade]
    alike = float(np.clip(np.dot(head, tail) / (np.sqrt(np.dot(head, head) * np.dot(tail, tail)) + 1e-12), 0.0, 1.0))
    out[:fade] = (head * a + tail * b) / np.sqrt(1.0 + 2.0 * alike * a * b)
    return out - out.mean()


def write(path, data, sr):
    sf.write(path, data, sr, subtype="PCM_16")
    meta = path + ".meta"
    guid = None
    if os.path.exists(meta):
        for line in open(meta, encoding="utf-8"):
            if line.startswith("guid:"): guid = line.split()[1]
    open(meta, "w", encoding="utf-8", newline="\n").write(META.format(guid=guid or uuid.uuid4().hex))


def notes(folder, name):
    text = open(os.path.join(folder, "not.txt"), encoding="utf-8", errors="replace").read()
    rpms = lambda key: [int(v) for v in re.search(key + r"_1\.\.\d+\s*=\s*([\d,\s]+)", text).group(1).replace(",", " ").split()]
    redline = int(re.search(r"K[iı]rm[iı]z[iı] [cç]izgi:\s*(\d+)", text).group(1))
    found = re.search(r"Silindir:\s*(\d+)", text)
    cylinders = int(found.group(1)) if found else CYLINDERS.get(name)
    if not cylinders:
        raise SystemExit("%s: not.txt needs a 'Silindir: N' line" % name)
    return rpms("load"), rpms("off"), redline, cylinders


def idle_rpm(x, sr, cylinders, redline):
    """Full engine cycle from the idle take. The autocorrelation peaks at every firing: take the first strong one as
    the firing period, then refine at cylinders x that. Idle is looked for at 10-35% of the redline, which keeps a
    twin (whose two cylinders differ) from reading as half its revs and a formula engine's ~5000 rpm idle in range."""
    x = x[int(SKIP_SECONDS * sr):int((SKIP_SECONDS + 6) * sr)]
    x = x - x.mean()
    n = len(x)
    f = np.fft.rfft(x, 2 * n)
    ac = np.fft.irfft(f * np.conj(f))[:n]
    ac /= ac[0]
    lo, hi = int(sr * 120 / (0.35 * redline * cylinders)), int(sr * 120 / (0.1 * redline * cylinders))
    seg = ac[lo:hi]
    peaks = [i for i in range(1, len(seg) - 1) if seg[i] >= seg[i - 1] and seg[i] >= seg[i + 1]]
    best = max(seg[i] for i in peaks)
    firing = next(i for i in peaks if seg[i] > 0.7 * best) + lo
    w = max(2, firing // 4)
    cycle = firing * cylinders
    cycle = cycle - w + int(np.argmax(ac[cycle - w:cycle + w + 1]))
    return int(round(120.0 * sr / cycle))


def main(src, only):
    names = only or sorted(d for d in os.listdir(src) if os.path.exists(os.path.join(src, d, "%s_idle_exhaust_t1.wav" % d)))
    for name in names:
        folder_in = os.path.join(src, name)
        loads, offs, redline, cylinders = notes(folder_in, name)
        take = lambda t: sf.read(os.path.join(folder_in, "%s_%s_exhaust_t1.wav" % (name, t)))
        x, sr = take("idle")
        idle = idle_rpm(x, sr, cylinders, redline)
        loops = [("idle_%d.wav" % idle, loop(x, sr, idle), sr)]
        for kind, rpms in (("load", loads), ("off", offs)):
            for i, rpm in enumerate(rpms):
                x, sr = take("%s_%d" % (kind, i + 1))
                loops.append(("%s_%d.wav" % (kind, rpm), loop(x, sr, rpm), sr))
        folder = os.path.join(OUT, name)
        os.makedirs(folder, exist_ok=True)
        for f in os.listdir(folder):
            if f.endswith(".wav") and f not in [l[0] for l in loops]:
                os.remove(os.path.join(folder, f))
                if os.path.exists(os.path.join(folder, f + ".meta")): os.remove(os.path.join(folder, f + ".meta"))
        open(os.path.join(folder, "engine.txt"), "w", encoding="utf-8", newline="\n").write(
            "redline %d\ncylinders %d\nseam 1\n" % (redline, cylinders))
        report = []
        for f, d, sr in loops:
            gain = min(TARGET_RMS / np.sqrt(np.mean(d ** 2)), PEAK_LIMIT / np.abs(d).max())
            write(os.path.join(folder, f), d * gain, sr)
            report.append("%s %+.0f dB" % (f, 20 * np.log10(gain)))
        print("%s (%d cyl, redline %d): %s" % (name, cylinders, redline, ", ".join(report)))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2:])
