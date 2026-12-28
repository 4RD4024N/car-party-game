"""kurgu.py <take folder> <out.mp4> [--seconds 44] [--game <clips>, as in .../surus] [--music <track.ogg>] [--at <its bar, s>]: speeds a take up,
the telling moments less than the rest, between a glimpse of the game and the car driving at the end."""
import subprocess, sys, os, argparse
import numpy as np
A = argparse.ArgumentParser(); A.add_argument("take"); A.add_argument("out"); A.add_argument("--seconds", type=float, default=44); A.add_argument("--game"); A.add_argument("--music"); A.add_argument("--at", type=float, default=13.67); A = A.parse_args()
O, OUT, TOTAL, BAR = A.take, A.out, A.seconds, A.at; GAME = A.game or O + "/surus"
MUSIC = A.music or os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../../Assets/_Game/Resources/Music/Music_Race_3.ogg")
def length(f): return float(subprocess.check_output(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", f]))
ham = O + "/ham.mp4"; marks = [l.split() for l in open(O + "/izler.txt")]; t = [float(m[0]) for m in marks]; shift = max(0, length(ham) - .3 - t[-1]) if length(ham) > t[-1] else length(ham) - .3 - t[-1]
SLOW = {"start": .8, "blok_yan": .6, "blok_ust": .8, "blok_on": .7, "body": 1.2, "govde_oturt": .75, "body_panel_bonnet": .75, "body_panel_door_L": .8, "body_panel_grille": 1, "body_panel_headlamp_L": .8, "body_panel_headlamp_L_glass": .8,
        "don_tampon": .55, "don_kaput": .55, "don_camurluk": .6, "wheel": 1, "wheel_kopya": .8, "malzeme": .6}
seg = [("start", .3, t[0])] + [(marks[i][1], t[i], t[i + 1]) for i in range(len(t) - 1)]
seg = [(n, max(0, a + shift), b + shift, SLOW.get(n, 1.7)) for n, a, b in seg]
def gone(a, b):
    """from where to where the car is not in the view (Blender compiles its shaders when the material view comes on)"""
    w = subprocess.check_output(["ffmpeg", "-v", "error", "-ss", str(a), "-t", str(b - a), "-i", ham, "-vf", "crop=iw*.8:ih*.5:iw*.1:ih*.11,scale=70:76,format=gray,fps=60", "-f", "rawvideo", "-"])
    empty = np.flatnonzero((np.frombuffer(w, np.uint8).reshape(-1, 76 * 70) > 90).mean(1) < .035)
    return (a + empty[0] / 60 - .05, a + empty[-1] / 60 + .06) if len(empty) else None
if not os.path.exists(O + "/kes.txt"):
    hole = next((gone(a, min(b, a + 6)) for n, a, b, _ in seg if n == "malzeme"), None); open(O + "/kes.txt", "w").write("%.2f %.2f\n" % hole if hole else ""); print("left out:", hole)
if os.path.exists(O + "/kes.txt"):    # "from to" lines in ham.mp4 seconds: left out (the view goes empty while Blender compiles)
    for x, y in (map(float, l.split()) for l in open(O + "/kes.txt") if l.strip()): seg = [p for n, a, b, k in seg for p in ([(n, a, x, k), (n, y, b, k)] if a < x and y < b else [(n, a, b, k)])]
work = [s for s in seg if s[0] != "son"]
base = sum((b - a) / k for _, a, b, k in work) / TOTAL
def blur(sp): n = round(sp * .6); return f"tmix=frames={n}," if n > 1 else ""   # what moves while a frame is skipped leaves its trace, as on film
parts, labels, out = [], [], 0
for i, (n, a, b, k) in enumerate(seg):
    sp = base * k if n != "son" else 1.0; out += (b - a) / sp; print("%-28s %5.1f s  x%.1f" % (n, b - a, sp))
    parts.append(f"[0:v]trim={a:.3f}:{b:.3f},{blur(sp)}setpts=(PTS-STARTPTS)/{sp:.4f}[s{i}]"); labels.append(f"[s{i}]")
DRIVE = all(os.path.exists(GAME + e) for e in ("_chase.mp4", "_quarter.mp4", ".wav"))
if not DRIVE: print("no driving clips: the modelling alone")
HEAD, TAIL = (1.3, 3.6) if DRIVE else (0, 0); full = HEAD + out + TAIL
flt = ";".join(parts) + ";" + "".join(labels) + f"concat=n={len(seg)}:v=1,fps=60,scale=-2:1920:flags=lanczos,crop=1080:1920:0:0,unsharp=3:3:0.4,setsar=1,format=yuv420p[mid];" \
  f"[1:a]atrim={BAR}:{BAR + full},asetpts=PTS-STARTPTS,aresample=48000,aformat=channel_layouts=stereo,afade=t=out:st={full - 1:.2f}:d=1[m];"
if DRIVE: flt += f"[2:v]trim=1:{1 + HEAD},setpts=PTS-STARTPTS,fps=60,setsar=1,format=yuv420p[h];[3:v]trim=1:{1 + TAIL},setpts=PTS-STARTPTS,fps=60,setsar=1,format=yuv420p[e];[h][mid][e]concat=n=3:v=1[v];" \
  f"[4:a]atrim=1:{1 + TAIL},asetpts=PTS-STARTPTS,aresample=48000,aformat=channel_layouts=stereo,volume=.8,afade=t=in:d=0.15,afade=t=out:st={TAIL - .6}:d=0.6,adelay={int((HEAD + out) * 1000)}:all=1[g];[m][g]amix=2:duration=first:normalize=0[mix];"
flt += ("[mix]" if DRIVE else "[m]") + "loudnorm=I=-14:TP=-1.5:LRA=9,aresample=48000[a]"
clips = [x for e in ("_chase.mp4", "_quarter.mp4", ".wav") for x in ("-i", GAME + e)] if DRIVE else []
subprocess.check_call(["ffmpeg", "-v", "error", "-y", "-i", ham, "-i", MUSIC, *clips, "-filter_complex", flt, "-map", "[v]" if DRIVE else "[mid]", "-map", "[a]",
  "-c:v", "libx264", "-preset", "fast", "-crf", "17", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", "-t", f"{full:.2f}", OUT]); print("total %.1f s, base x%.1f" % (full, base))
