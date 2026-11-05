"""Cuts the trailers from the filmed clips (Recordings/Trailer/raw) and the music (music.py).

    python Tools/trailer/edit.py party|cinematic [--preview]

A trailer is a timeline (timelines.py): shots (a clip, where in it, how long, a speed) laid end to end on the music's
beat grid, and over them text (titles, mode tags, cards) and effects (flashes, punch-ins, shakes, dips to black).
Every frame is put together here with numpy and Pillow and piped to ffmpeg with the music.
"""
import math
import subprocess
import sys
from dataclasses import dataclass, field
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
RAW = ROOT / "Recordings/Trailer/raw"
OUT = ROOT / "Recordings/Trailer"
FONTS = ROOT / "Assets/_Game/UI/Fonts"
W, H, FPS = 1920, 1080, 60


def font(name, size):
    return ImageFont.truetype(str(FONTS / name), size)


HEAVY = "BarlowCondensed-ExtraBoldItalic.ttf"
BOLD = "BarlowCondensed-Bold.ttf"
SEMI = "Barlow-SemiBold.ttf"

# The CAR PARTY sign's letters: one colour each.
LOGO_COLOURS = [(232, 50, 46), (255, 194, 26), (46, 123, 239), None, (61, 190, 75), (255, 122, 26), (155, 77, 224),
                (0, 190, 220), (255, 194, 26)]
YELLOW = (255, 196, 0)
NAVY = (16, 22, 48)


# ================= Timeline =================

@dataclass
class Shot:
    clip: str
    start: float = 0.0  # seconds into the clip
    length: float = 1.0  # seconds on screen
    speed: float = 1.0
    punch: bool = False  # a zoom punch-in at the cut
    flash: float = 0.0  # a white flash at the cut (strength)
    zoom: float = 1.0  # a slow push in over the shot (end scale)
    black: bool = False  # no clip: black (a card's ground)
    fadein: bool = False  # up from black over its first second and a half
    dim: float = 0.0  # darkened by this share (a logo's ground)
    blur: bool = False  # out of focus (a logo's ground)


@dataclass
class Text:
    at: float
    length: float
    kind: str  # title, tag, card, small, logo
    lines: list
    pos: str = "center"
    accent: tuple = YELLOW


@dataclass
class Effect:
    at: float
    length: float
    kind: str  # shake, dip (to black), white
    amount: float = 1.0


@dataclass
class Timeline:
    name: str
    music: str
    shots: list
    texts: list = field(default_factory=list)
    effects: list = field(default_factory=list)
    letterbox: float = 0.0  # bar height as a share of the frame height
    grade: str = "party"
    tail: float = 0.0  # seconds after the last shot (the logo over black)

    @property
    def length(self):
        return sum(s.length for s in self.shots) + self.tail


# ================= Clips =================

class ClipReader:
    """Frames of a clip from a time on, at a speed (frames skipped or held)."""

    def __init__(self, clip, start, speed):
        self.speed = speed
        folder, _, name = clip.rpartition(":")
        path = (RAW.parent / folder / name) if folder else RAW / name
        if not path.exists() and folder:
            path = RAW / name  # the re-filmed take not there (yet): the first one
        if not path.exists():
            raise FileNotFoundError(path)
        self.proc = subprocess.Popen(
            ["ffmpeg", "-loglevel", "error", "-threads", "2", "-ss", f"{start:.3f}", "-i", str(path), "-f", "rawvideo",
             "-pix_fmt", "rgb24", "-"], stdout=subprocess.PIPE)
        self.read_index = -1
        self.frame = np.zeros((H, W, 3), np.uint8)
        self.pos = 0.0

    def next(self):
        want = int(self.pos)
        while self.read_index < want:
            data = self.proc.stdout.read(W * H * 3)
            if len(data) < W * H * 3:
                break  # the clip ran out: hold its last frame
            self.frame = np.frombuffer(data, np.uint8).reshape(H, W, 3)
            self.read_index += 1
        self.pos += self.speed
        return self.frame

    def close(self):
        self.proc.stdout.close()
        self.proc.kill()


# ================= Look =================

def make_grade(kind):
    x = np.arange(256) / 255.0
    if kind == "party":
        # Bright and punchy: a gentle S-curve, a little lift in the blacks.
        curve = 1 / (1 + np.exp(-(x - 0.5) * 6.0))
        curve = (curve - curve[0]) / (curve[-1] - curve[0])
        curve = 0.75 * curve + 0.25 * x
        lut = np.stack([curve, curve, curve], 1)
        sat = 1.18
    else:
        # Film: deeper contrast, teal in the shadows, warm highlights.
        s = 1 / (1 + np.exp(-(x - 0.48) * 7.5))
        s = (s - s[0]) / (s[-1] - s[0])
        base = 0.7 * s + 0.3 * x
        r = np.clip(base + 0.035 * (x - 0.35), 0, 1)
        g = base
        b = np.clip(base + 0.05 * (0.45 - x), 0, 1)
        lut = np.stack([r, g, b], 1)
        sat = 0.98
    return (np.clip(lut, 0, 1) * 255).astype(np.uint8), sat


def vignette(strength):
    yy, xx = np.mgrid[0:H, 0:W]
    d = np.sqrt(((xx - W / 2) / (W / 2)) ** 2 + ((yy - H / 2) / (H / 2)) ** 2) / math.sqrt(2)
    return (1 - strength * np.clip(d - 0.35, 0, 1) ** 1.6).astype(np.float32)[..., None]


def apply_look(frame, lut, sat, vig):
    f = lut[frame, np.arange(3)]  # per channel LUT
    f = f.astype(np.float32)
    if sat != 1.0:
        grey = f.mean(axis=2, keepdims=True)
        f = grey + (f - grey) * sat
    f *= vig
    return f


def transform(frame, scale, dx=0.0, dy=0.0):
    if scale == 1.0 and dx == 0 and dy == 0:
        return frame
    img = Image.fromarray(frame)
    w, h = W / scale, H / scale
    cx, cy = W / 2 - dx / scale, H / 2 - dy / scale
    box = (cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2)
    return np.asarray(img.resize((W, H), Image.BILINEAR, box=box))


# ================= Text =================

def ease_out(u):
    return 1 - (1 - u) ** 3


def text_image(lines, kind, accent):
    """The text drawn once (RGBA), its animation done per frame."""
    if kind == "logo":
        return logo_image(lines[0] if lines else "CAR PARTY", lines[1:] if len(lines) > 1 else [])
    if kind == "tag":
        f = font(HEAVY, 64)
        label = lines[0]
        box = f.getbbox(label)
        tw, th = box[2] - box[0], box[3] - box[1]
        pad = 26
        img = Image.new("RGBA", (tw + pad * 2 + 30, th + pad * 2 + 10), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        # A slanted yellow plate, like the game's own mode plates.
        w_, h_ = img.size
        d.polygon([(18, 0), (w_, 0), (w_ - 18, h_ - 10), (0, h_ - 10)], fill=accent + (255,))
        d.text((pad + 12 - box[0], pad - box[1]), label, font=f, fill=NAVY + (255,))
        if len(lines) > 1:
            f2 = font(SEMI, 30)
            b2 = f2.getbbox(lines[1])
            sub = Image.new("RGBA", (max(w_, b2[2] + 40), h_ + 56), (0, 0, 0, 0))
            sub.alpha_composite(img, (0, 0))
            ds = ImageDraw.Draw(sub)
            ds.text((24, h_ + 4), lines[1], font=f2, fill=(255, 255, 255, 255), stroke_width=3, stroke_fill=(0, 0, 0, 160))
            img = sub
        return img
    if kind == "small":
        # A lower third: the words big, the second line smaller, a short accent bar between.
        f1, f2 = font(HEAVY, 96), font(SEMI, 40)
        b1 = f1.getbbox(lines[0])
        b2 = f2.getbbox(lines[1]) if len(lines) > 1 else (0, 0, 0, 0)
        tw = max(b1[2] - b1[0], b2[2] - b2[0]) + 80
        h1 = f1.getbbox("ÇĞİÖŞÜgy")[3]
        img = Image.new("RGBA", (tw, h1 + 110), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        x1 = (tw - (b1[2] - b1[0])) / 2 - b1[0]
        d.text((x1 + 5, 12), lines[0], font=f1, fill=(0, 0, 0, 120))
        d.text((x1, 6), lines[0], font=f1, fill=(255, 255, 255, 255), stroke_width=3, stroke_fill=(10, 12, 30, 200))
        d.rectangle([tw / 2 - 70, h1 + 16, tw / 2 + 70, h1 + 23], fill=accent + (255,))
        if len(lines) > 1:
            x2 = (tw - (b2[2] - b2[0])) / 2 - b2[0]
            d.text((x2, h1 + 36), lines[1], font=f2, fill=(255, 255, 255, 255), stroke_width=3, stroke_fill=(0, 0, 0, 170))
        return img
    # title / card: big words, line by line, the first line the biggest.
    sizes = [190, 96, 70] if kind == "title" else [150, 76, 60]
    rows = []
    for i, l in enumerate(lines):
        f = font(HEAVY if i == 0 else BOLD, sizes[min(i, len(sizes) - 1)])
        rows.append((l, f))
    widths = [r[1].getbbox(r[0])[2] - r[1].getbbox(r[0])[0] for r in rows]
    heights = [r[1].getbbox("ÇĞİÖŞÜgy")[3] for r in rows]
    tw = max(widths) + 80
    th = sum(heights) + 30 * len(rows) + 40
    img = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    y = 20
    for (l, f), w_, h_ in zip(rows, widths, heights):
        x = (tw - w_) / 2 - f.getbbox(l)[0]
        fill = (255, 255, 255, 255)
        d.text((x + 6, y + 8), l, font=f, fill=(0, 0, 0, 110))
        d.text((x, y), l, font=f, fill=fill, stroke_width=3, stroke_fill=(10, 12, 30, 200))
        y += h_ + 30
    # An accent bar under the first line.
    if kind == "title":
        bw = min(widths[0], 420)
        d.rectangle([(tw - bw) / 2, 20 + heights[0] + 8, (tw + bw) / 2, 20 + heights[0] + 18], fill=accent + (255,))
    return img


def logo_image(word, subs):
    f = font(HEAVY, 260)
    letters = list(word)
    widths = [f.getbbox(c)[2] - f.getbbox(c)[0] if c != " " else 80 for c in letters]
    spacing = 6
    tw = sum(widths) + spacing * len(letters) + 120
    asc = f.getbbox("CARPTY")[3]
    th = asc + 120 + (90 * len(subs))
    img = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    x = 60
    for i, c in enumerate(letters):
        if c == " ":
            x += widths[i] + spacing
            continue
        colour = LOGO_COLOURS[i % len(LOGO_COLOURS)] or YELLOW
        ox = x - f.getbbox(c)[0]
        # A chunky extrude, then the face with a navy outline.
        for k in range(14, 0, -2):
            d.text((ox + k * 0.6, 20 + k), c, font=f, fill=NAVY + (255,), stroke_width=10, stroke_fill=NAVY + (255,))
        d.text((ox, 20), c, font=f, fill=colour + (255,), stroke_width=10, stroke_fill=NAVY + (255,))
        x += widths[i] + spacing
    y = asc + 70
    for s in subs:
        fs = font(BOLD, 56)
        b = fs.getbbox(s)
        d.text(((tw - (b[2] - b[0])) / 2 - b[0], y), s, font=fs, fill=(255, 255, 255, 255), stroke_width=4,
               stroke_fill=(0, 0, 0, 190))
        y += 90
    return img


class TextLayer:
    def __init__(self, text):
        self.t = text
        self.img = text_image(text.lines, text.kind, text.accent)

    def draw(self, canvas, now):
        u = now - self.t.at
        if u < 0 or u > self.t.length:
            return
        fade_in = 0.12 if self.t.kind == "tag" else 0.22
        fade_out = 0.18
        a = min(1.0, u / fade_in, (self.t.length - u) / fade_out)
        a = max(0.0, a)
        img = self.img
        scale = 1.0
        dx = 0.0
        kind = self.t.kind
        if kind == "title":
            scale = 1.0 + 0.18 * (1 - ease_out(min(1, u / 0.35))) + 0.03 * (u / self.t.length)
        elif kind == "card":
            scale = 1.0 + 0.05 * (u / self.t.length)
        elif kind == "logo":
            scale = 0.92 + 0.08 * ease_out(min(1, u / 0.5)) + 0.02 * u / self.t.length
            if u < 0.08:
                a = 1.0
        elif kind == "tag":
            dx = -260 * (1 - ease_out(min(1, u / 0.25)))
        if scale != 1.0:
            img = img.resize((max(1, int(img.width * scale)), max(1, int(img.height * scale))), Image.BICUBIC)
        if a < 1:
            alpha = img.getchannel("A").point(lambda v: int(v * a))
            img = img.copy()
            img.putalpha(alpha)
        if self.t.pos == "center":
            x, y = (W - img.width) // 2, (H - img.height) // 2
        elif self.t.pos == "lower":
            x, y = (W - img.width) // 2, int(H * 0.70) - img.height // 2
        elif self.t.pos == "upper":
            x, y = (W - img.width) // 2, int(H * 0.22) - img.height // 2
        elif self.t.pos == "tag":
            x, y = 90, H - img.height - 120
        else:  # "low-left"
            x, y = 90, H - img.height - 90
        canvas.alpha_composite(img, (int(x + dx), int(y)))


# ================= Render =================

def shot_ranges(tl):
    ranges = []
    t = 0.0
    for s in tl.shots:
        ranges.append((int(round(t * FPS)), int(round((t + s.length) * FPS)), s))
        t += s.length
    return ranges


def chunks(tl, count):
    """Frame ranges cut at shot boundaries, about even in length (the last one takes the tail)."""
    total = int(round(tl.length * FPS))
    bounds = [r[0] for r in shot_ranges(tl)][1:]
    cuts = [0]
    for k in range(1, count):
        want = total * k / count
        best = min(bounds, key=lambda b: abs(b - want)) if bounds else None
        if best and best > cuts[-1]:
            cuts.append(best)
    cuts.append(total)
    return list(zip(cuts[:-1], cuts[1:]))


def render_chunk(job):
    which, preview, first, last, path = job
    sys.path.insert(0, str(Path(__file__).parent))
    import timelines
    tl = timelines.build(which)
    lut, sat = make_grade(tl.grade)
    vig = vignette(0.45 if tl.grade == "cinematic" else 0.28)
    layers = [TextLayer(t) for t in tl.texts]
    enc = subprocess.Popen(
        ["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS),
         "-i", "-", "-c:v", "libx264", "-threads", "4", "-preset", "veryfast" if preview else "medium", "-crf", "24" if preview else "15",
         "-pix_fmt", "yuv420p", str(path)], stdin=subprocess.PIPE)
    total = last
    # Each shot's frame range.
    ranges = shot_ranges(tl)
    black = np.zeros((H, W, 3), np.uint8)
    bar = int(H * tl.letterbox)
    shot_i = 0
    reader = None
    current = None
    for n in range(first, total):
        now = n / FPS
        rng = np.random.default_rng(n)
        while shot_i < len(ranges) and n >= ranges[shot_i][1]:
            shot_i += 1
        if shot_i < len(ranges):
            a, b, s = ranges[shot_i]
            if current is not s:
                if reader:
                    reader.close()
                reader = None if s.black else ClipReader(s.clip, s.start, s.speed)
                current = s
            u = (n - a) / max(1, b - a)
            frame = black if s.black else reader.next()
            scale = 1.0 + (s.zoom - 1.0) * u
            if s.punch:
                k = (n - a) / FPS
                scale *= 1.0 + 0.08 * math.exp(-k * 9)
            dx = dy = 0.0
            for e in tl.effects:
                if e.kind == "shake" and e.at <= now < e.at + e.length:
                    k = 1 - (now - e.at) / e.length
                    dx += rng.uniform(-1, 1) * 18 * e.amount * k
                    dy += rng.uniform(-1, 1) * 12 * e.amount * k
            if dx or dy:
                scale = max(scale, 1.04)
            frame = transform(frame, scale, dx, dy)
            if s.blur:
                small = Image.fromarray(frame).resize((W // 6, H // 6), Image.BILINEAR).filter(ImageFilter.GaussianBlur(3))
                frame = np.asarray(small.resize((W, H), Image.BILINEAR))
            f = apply_look(frame, lut, sat, vig) if not s.black else frame.astype(np.float32)
            if s.dim:
                f *= 1 - s.dim
            if s.fadein:
                f *= min(1.0, (n - a) / (1.5 * FPS)) ** 1.5
            flash = 0.0
            if s.flash:
                k = (n - a) / FPS
                flash = s.flash * math.exp(-k * 10)
        else:
            f = black.astype(np.float32)
            flash = 0.0
        for e in tl.effects:
            if e.at <= now < e.at + e.length:
                k = (now - e.at) / e.length
                if e.kind == "dip":
                    # Down to black and back up, the middle black.
                    f *= abs(1 - 2 * k) ** 1.5
                elif e.kind == "white":
                    flash = max(flash, e.amount * (1 - k))
                elif e.kind == "fadeout":
                    f *= 1 - k
                elif e.kind == "fadein":
                    f *= k
        if flash > 0:
            f = f + (255 - f) * min(1.0, flash)
        if bar:
            f[:bar] = 0
            f[H - bar:] = 0
        frame8 = np.clip(f, 0, 255).astype(np.uint8)
        live = [l for l in layers if l.t.at <= now <= l.t.at + l.t.length]
        if live:
            canvas = Image.fromarray(frame8).convert("RGBA")
            for l in live:
                l.draw(canvas, now)
            frame8 = np.asarray(canvas.convert("RGB"))
        enc.stdin.write(frame8.tobytes())
    if reader:
        reader.close()
    enc.stdin.close()
    enc.wait()
    return path


def render(which, preview=False, workers=5):
    sys.path.insert(0, str(Path(__file__).parent))
    import timelines
    from multiprocessing import Pool
    tl = timelines.build(which)
    work = OUT / "parts"
    work.mkdir(exist_ok=True)
    jobs = [(which, preview, a, b, work / f"{tl.name}_{i:02}.mp4") for i, (a, b) in enumerate(chunks(tl, workers * 2))]
    with Pool(workers) as pool:
        for done in pool.imap_unordered(render_chunk, jobs):
            print("  part", Path(done).name, flush=True)
    listing = work / f"{tl.name}.txt"
    listing.write_text("".join(f"file '{j[4].as_posix()}'\n" for j in jobs), encoding="utf-8")
    out = OUT / (f"{tl.name}_preview.mp4" if preview else f"{tl.name}.mp4")
    subprocess.run(
        ["ffmpeg", "-y", "-loglevel", "error", "-f", "concat", "-safe", "0", "-i", str(listing),
         "-i", str(OUT / "music" / tl.music), "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-c:a", "aac", "-b:a", "320k",
         "-af", f"afade=t=out:st={tl.length - 1.5:.2f}:d=1.5", "-t", f"{tl.length:.3f}", "-movflags", "+faststart",
         str(out)], check=True)
    print("written", out)
    return out


if __name__ == "__main__":

    which = sys.argv[1] if len(sys.argv) > 1 else "party"
    render(which, "--preview" in sys.argv)
