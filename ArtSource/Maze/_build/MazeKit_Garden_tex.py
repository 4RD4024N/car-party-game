# Procedural textures of the hedge-garden maze kit (GDN). Pure numpy, so it runs in Blender's Python and in a plain one.
#   python MazeKit_Garden_tex.py <out dir> [Hedge HedgeCut Stone Gravel Trim Glow]
# Layout numbers (bands, atlas cells) are shared with MazeKit_Garden.py through the constants below.
import math
import os
import struct
import sys
import zlib

import numpy as np

S = 2048
PPM = S / 7.0  # the 2048 tiling sets span 7 m

# hedge: the bottom 1.75 m of the sheet is the base band (hollows, stems), the 5.25 m above it repeats on itself
HEDGE_BASE_M = 1.75
HEDGE_REPEAT_M = 5.25
# stone trim sheet, metres up the sheet: plinth course, dressed stone, ashlar courses that repeat on themselves
STONE_PLINTH = (0.0, 0.5)
STONE_DRESS = (0.5, 1.0)
STONE_ASHLAR = (1.0, 7.0)
STONE_COURSE = 0.5

# cut atlas cells in pixels: x, y, w, h (y up)
CUT = {"grass": (0, 0, 2048, 160)}
for _i in range(8):
    CUT["tuft%d" % _i] = (_i * 256, 176, 256, 256)
for _i in range(4):
    CUT["ivy%d" % _i] = (_i * 256, 432, 256, 256)
    CUT["rose%d" % _i] = (1024 + _i * 256, 432, 256, 256)
CUT["litterA"] = (0, 688, 512, 512)
CUT["litterB"] = (512, 688, 512, 512)
CUT["branchA"] = (1024, 688, 1024, 256)
CUT["branchB"] = (1024, 944, 1024, 256)
CUT["soil"] = (0, 1200, 1024, 256)
CUT["bark"] = (1024, 1200, 1024, 128)
CUT["moss"] = (1024, 1328, 1024, 128)
for _i in range(4):
    CUT["big%d" % _i] = (_i * 512, 1456, 512, 512)

# trim atlas quadrants (1024): x, y, w, h
TRIM = {"iron": (0, 0, 512, 512), "wood": (512, 0, 512, 512), "brass": (0, 512, 512, 512), "water": (512, 512, 512, 512)}


def save_png(path, arr):
    """arr: H x W x C in 0..1 (or uint8), row 0 at the bottom."""
    a = arr
    if a.dtype != np.uint8:
        a = (np.clip(a, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8)
    a = a[::-1]
    h, w, c = a.shape
    raw = np.zeros((h, w * c + 1), np.uint8)
    raw[:, 1:] = a.reshape(h, w * c)

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, {1: 0, 3: 2, 4: 6}[c], 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(raw.tobytes(), 6)) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def fbm(shape, beta=2.0, seed=0, wl_max=None, wl_min=2.0, sx=1.0, sy=1.0):
    """Tileable noise in 0..1; wavelengths in pixels; sx, sy > 1 squeeze the variation along that axis."""
    rng = np.random.default_rng(seed)
    h, w = shape
    fy = np.fft.fftfreq(h)[:, None] * sy
    fx = np.fft.rfftfreq(w)[None, :] * sx
    f = np.sqrt(fx * fx + fy * fy)
    wl_max = wl_max or max(h, w)
    m = (f >= 1.0 / wl_max) & (f <= 1.0 / wl_min)
    amp = np.zeros_like(f)
    amp[m] = f[m] ** (-beta / 2.0)
    spec = amp * np.exp(2j * np.pi * rng.random(f.shape))
    n = np.fft.irfft2(spec, s=shape)
    n = 0.5 + (n - n.mean()) / (n.std() * 5.0 + 1e-9)
    return np.clip(n, 0.0, 1.0).astype(np.float32)


def blur(img, sigma):
    h, w = img.shape[:2]
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.rfftfreq(w)[None, :]
    k = np.exp(-2.0 * (math.pi * sigma) ** 2 * (fx * fx + fy * fy))
    if img.ndim == 2:
        return np.fft.irfft2(np.fft.rfft2(img) * k, s=(h, w)).astype(np.float32)
    return np.stack([blur(img[..., i], sigma) for i in range(img.shape[2])], axis=-1)


def normal_map(height, k, wrap_y=True):
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5
    if wrap_y:
        dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5
    else:
        dy = np.gradient(height, axis=0)
    nx, ny = -dx * k, -dy * k
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + 1.0)
    return np.stack([nx * inv * 0.5 + 0.5, ny * inv * 0.5 + 0.5, inv * 0.5 + 0.5], axis=-1).astype(np.float32)


def lerp(a, b, t):
    return a + (b - a) * t


def ramp(t, stops):
    """Piecewise-linear colour ramp; stops: [(t, (r, g, b)), ...]."""
    t = float(t)
    for (t0, c0), (t1, c1) in zip(stops, stops[1:]):
        if t <= t1:
            f = 0.0 if t1 == t0 else min(max((t - t0) / (t1 - t0), 0.0), 1.0)
            return np.array([c0[i] + (c1[i] - c0[i]) * f for i in range(3)], np.float32)
    return np.array(stops[-1][1], np.float32)


# ---------------------------------------------------------------- sprites

def leaf_sprite(kind, length, width, ang):
    r = int(math.ceil(length * 0.5 + 2))
    yy, xx = np.mgrid[-r:r + 1, -r:r + 1].astype(np.float32)
    c, s = math.cos(ang), math.sin(ang)
    u = (xx * c + yy * s) / (length * 0.5)
    v = (-xx * s + yy * c) / (width * 0.5)
    hw = width * 0.5
    inside = np.clip(1.0 - u * u, 0.0, 1.0)
    if kind == "box":
        d = (inside ** 0.6 - np.abs(v)) * hw
        shade = 0.84 + 0.26 * np.exp(-(v * hw / 1.2) ** 2) + 0.10 * v - 0.14 * u * u
        hgt = np.clip(1.0 - v * v, 0, 1) * (1.0 - 0.5 * u * u)
    elif kind == "blade":
        d = (inside ** 0.8 - np.abs(v)) * hw
        shade = 0.82 + 0.3 * (u * 0.5 + 0.5)
        hgt = np.clip(1.0 - v * v, 0, 1)
    elif kind == "rose":
        d = (inside ** 0.5 * (0.8 + 0.2 * (0.5 - 0.5 * u)) * (1.0 + 0.09 * np.sin(u * 16.0)) - np.abs(v)) * hw
        vein = np.abs(np.sin((u * 5.0 - np.abs(v) * 1.6) * math.pi))
        shade = 0.86 + 0.3 * np.exp(-(v * hw / 1.1) ** 2) - 0.1 * (vein > 0.93) + 0.08 * v
        hgt = np.clip(1.0 - v * v, 0, 1) * (1.0 - 0.4 * u * u)
    elif kind == "beech":
        d = (inside ** 0.7 * (1.0 - 0.28 * u) - np.abs(v)) * hw
        vein = np.abs(np.sin((u * 4.0 - np.abs(v) * 1.4) * math.pi))
        shade = 0.95 - 0.28 * np.exp(-(v * hw / 1.0) ** 2) - 0.14 * (vein > 0.9) + 0.1 * v
        hgt = np.clip(1.0 - v * v, 0, 1)
    elif kind == "ivy":
        # five lobes about the leaf centre, the long one along +u
        uu, vv = u + 0.12, v * (width / length)
        rho = np.sqrt(uu * uu + vv * vv)
        th = np.arctan2(vv, uu)
        edge = np.full_like(rho, 0.3)
        vein = np.zeros_like(rho)
        for th_k, len_k in ((0.0, 1.08), (1.02, 0.86), (-1.02, 0.86), (2.05, 0.62), (-2.05, 0.62)):
            dth = np.arctan2(np.sin(th - th_k), np.cos(th - th_k))
            lobe = len_k * np.clip(np.cos(np.clip(dth * 1.55, -1.57, 1.57)), 0.0, 1.0) ** 0.75
            edge = np.maximum(edge, lobe)
            dist = rho * np.abs(np.sin(dth)) * length * 0.5
            vein = np.maximum(vein, np.exp(-(dist / 1.0) ** 2) * (np.cos(dth) > 0.2) * (rho < len_k * 0.92))
        d = (edge - rho) * length * 0.5
        shade = 0.84 + 0.75 * vein - 0.12 * rho
        hgt = np.clip(1.0 - rho, 0, 1)
    elif kind == "disc":
        rho = np.sqrt(u * u + v * v)
        d = (1.0 - rho) * hw
        shade = 0.86 + 0.14 * (1.0 - rho * rho) - 0.2 * smooth(0.72, 1.0, rho)
        hgt = np.clip(1.0 - rho * rho, 0, 1)
    else:
        raise ValueError(kind)
    alpha = np.clip(d + 0.5, 0.0, 1.0) * (np.abs(u) <= 1.0 if kind != "ivy" else 1.0)
    return alpha.astype(np.float32), shade.astype(np.float32), hgt.astype(np.float32)


class Bank:
    def __init__(self, kind, sizes, n_ang=24):
        self.n_ang = n_ang
        self.rows = [[leaf_sprite(kind, ln, wd, 2.0 * math.pi * i / n_ang) for i in range(n_ang)] for ln, wd in sizes]
        self.sizes = sizes

    def get(self, size, ang):
        return self.rows[size][int(round(ang / (2.0 * math.pi) * self.n_ang)) % self.n_ang]


class Canvas:
    def __init__(self, h, w, bg, wrap_x=True):
        self.h, self.w = h, w
        self.rgb = np.empty((h, w, 3), np.float32)
        self.rgb[:] = bg
        self.a = np.zeros((h, w), np.float32)
        self.hgt = np.zeros((h, w), np.float32)
        self.clip = (0, 0, w, h)
        self.wrap_x = wrap_x

    def blit(self, spr, x0, y0, col, hb, hs):
        a, sh, hg = spr
        h, w = a.shape
        cx0, cy0, cx1, cy1 = self.clip
        xa, ya, xb, yb = max(x0, cx0), max(y0, cy0), min(x0 + w, cx1), min(y0 + h, cy1)
        if xa >= xb or ya >= yb:
            return
        sa = a[ya - y0:yb - y0, xa - x0:xb - x0]
        inv = 1.0 - sa
        reg = self.rgb[ya:yb, xa:xb]
        reg *= inv[..., None]
        reg += (sa * sh[ya - y0:yb - y0, xa - x0:xb - x0])[..., None] * col
        hr = self.hgt[ya:yb, xa:xb]
        hr *= inv
        hr += sa * (hb + hs * hg[ya - y0:yb - y0, xa - x0:xb - x0])
        ar = self.a[ya:yb, xa:xb]
        np.maximum(ar, sa, out=ar)

    def stamp(self, spr, cx, cy, col, hb, hs=0.15):
        h, w = spr[0].shape
        x0, y0 = int(round(cx)) - w // 2, int(round(cy)) - h // 2
        self.blit(spr, x0, y0, col, hb, hs)
        if self.wrap_x:
            if x0 < 0:
                self.blit(spr, x0 + self.w, y0, col, hb, hs)
            if x0 + w > self.w:
                self.blit(spr, x0 - self.w, y0, col, hb, hs)

    def stroke(self, pts, r0, r1, col, hb, hs=0.2, streak=None):
        """A tapering round stroke along a polyline (stems, twigs), shaded like a cylinder seen head-on."""
        n = len(pts) - 1
        for i in range(n):
            (xa, ya), (xb, yb) = pts[i], pts[i + 1]
            ra, rb = lerp(r0, r1, i / n), lerp(r0, r1, (i + 1) / n)
            rm = max(ra, rb) + 1.5
            x0, x1 = int(math.floor(min(xa, xb) - rm)), int(math.ceil(max(xa, xb) + rm)) + 1
            y0, y1 = int(math.floor(min(ya, yb) - rm)), int(math.ceil(max(ya, yb) + rm)) + 1
            yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
            dx, dy = xb - xa, yb - ya
            ln2 = dx * dx + dy * dy + 1e-6
            t = np.clip(((xx - xa) * dx + (yy - ya) * dy) / ln2, 0.0, 1.0)
            px, py = xx - (xa + t * dx), yy - (ya + t * dy)
            dist = np.sqrt(px * px + py * py)
            rad = ra + (rb - ra) * t
            alpha = np.clip(rad - dist + 0.5, 0.0, 1.0)
            prof = np.sqrt(np.clip(1.0 - (dist / np.maximum(rad, 0.5)) ** 2, 0.0, 1.0))
            shade = 0.5 + 0.5 * prof
            if streak is not None:
                side = (px * -dy + py * dx) / math.sqrt(ln2)
                shade = shade * (0.85 + 0.3 * np.sin(side * streak + t * 3.0 + i) ** 2)
            spr = (alpha.astype(np.float32), shade.astype(np.float32), prof.astype(np.float32))
            self.blit(spr, x0, y0, col, hb, hs)
            if self.wrap_x:
                if x0 < 0:
                    self.blit(spr, x0 + self.w, y0, col, hb, hs)
                if x1 > self.w:
                    self.blit(spr, x0 - self.w, y0, col, hb, hs)


def jit(rng, col, amount=0.1):
    c = np.asarray(col, np.float32) * (1.0 + rng.uniform(-amount, amount))
    c = c * np.array([1.0 + rng.uniform(-amount, amount), 1.0, 1.0 + rng.uniform(-amount, amount)], np.float32)
    return c.astype(np.float32)


HEDGE_RAMP = [(0.0, (0.035, 0.065, 0.035)), (0.35, (0.085, 0.16, 0.08)), (0.7, (0.165, 0.285, 0.14)), (1.0, (0.245, 0.385, 0.185))]
HEDGE_TIP = (0.36, 0.5, 0.22)
HEDGE_MEAN = (0.16, 0.27, 0.14)


def sprig(cv, bank, rng, cx, cy, depth, n=None, size=None, tip=False, fan=None, hs=0.15):
    """A rosette (or fan) of box leaves about one shoot tip."""
    n = n or int(rng.integers(5, 9))
    col0 = ramp(depth, HEDGE_RAMP)
    if tip:
        col0 = lerp(col0, np.array(HEDGE_TIP, np.float32), 0.75)
    a0 = rng.uniform(0, 2 * math.pi)
    for k in range(n):
        if fan is None:
            ang = a0 + k * 2 * math.pi / n + rng.uniform(-0.35, 0.35)
        else:
            ang = fan[0] + rng.uniform(-fan[1], fan[1])
        sz = int(rng.integers(0, len(bank.sizes))) if size is None else size
        ln = bank.sizes[sz][0]
        dist = ln * rng.uniform(0.3, 0.62)
        cv.stamp(bank.get(sz, ang), cx + math.cos(ang) * dist, cy + math.sin(ang) * dist, jit(rng, col0, 0.12),
                 depth + rng.uniform(-0.03, 0.03), hs)


# ---------------------------------------------------------------- hedge (opaque core)

def make_hedge(out, seed=11):
    rng = np.random.default_rng(seed)
    base = int(round(HEDGE_BASE_M * PPM))  # 512
    period = S - base  # 1536
    cv = Canvas(S, S, (0.028, 0.042, 0.028))
    xs = np.arange(S)
    # hollows near the base: where the leaves stop, per column (metres)
    n1 = fbm((4, S), beta=2.4, seed=seed + 1, wl_max=420, wl_min=120)[0]
    hollow = 0.36 + 0.85 * np.clip((n1 - 0.38) * 2.2, 0.0, 1.0) ** 1.4
    # dark earth and the stems behind the leaves
    rows = np.arange(S)[:, None] / PPM
    soil = smooth(0.75, 0.0, rows) * np.ones((1, S), np.float32)
    grain = fbm((S, S), beta=1.6, seed=seed + 2, wl_max=40, wl_min=2)
    cv.rgb[:] = lerp(cv.rgb, np.array((0.085, 0.066, 0.05), np.float32) * (0.7 + 0.6 * grain[..., None]), soil[..., None] * 0.8)
    for _ in range(46):
        x = rng.uniform(0, S)
        top = rng.uniform(0.9, 1.7) * PPM
        pts, y = [], 0.0
        while y < top:
            pts.append((x, y))
            y += rng.uniform(18, 34)
            x += rng.uniform(-9, 9)
        r0 = rng.uniform(3.5, 8.5)
        bark = jit(rng, (0.3, 0.235, 0.17), 0.14)
        cv.stroke(pts, r0, r0 * 0.5, bark, 0.05, 0.25, streak=1.6)
        for _b in range(int(rng.integers(1, 4))):
            k = int(rng.integers(1, max(2, len(pts) - 1)))
            bx, by = pts[k]
            sgn = rng.choice((-1.0, 1.0))
            ln = rng.uniform(50, 130)
            bp = [(bx + sgn * ln * t * 0.7 + rng.uniform(-3, 3), by + ln * t * 0.75) for t in np.linspace(0, 1, 5)]
            cv.stroke(bp, r0 * 0.5, 1.5, bark * 0.95, 0.04, 0.2, streak=1.6)
    # leaves: shoot tips sorted back to front; depth follows a clump field that repeats over the upper band
    clump = fbm((period, S), beta=2.3, seed=seed + 3, wl_max=230, wl_min=50)
    clump2 = fbm((period, S), beta=2.0, seed=seed + 4, wl_max=60, wl_min=18)
    bank = Bank("box", [(15, 8.5), (17, 9.5), (19, 10.5), (21, 11)])
    n = 15000
    px = rng.uniform(0, S, n)
    py = rng.uniform(base, S, n)
    field = 0.7 * clump[(py - base).astype(int) % period, px.astype(int) % S] + 0.3 * clump2[(py - base).astype(int) % period, px.astype(int) % S]
    depth = np.clip(0.08 + 0.95 * (0.72 * (field - 0.5) * 1.9 + 0.5) * 0.62 + 0.38 * rng.random(n), 0.0, 1.0)
    order = np.argsort(depth)
    coin = rng.random(n)
    tips = rng.random(n)
    for i in order:
        x, y, d = px[i], py[i], float(depth[i])
        tip = d > 0.72 and tips[i] < 0.1
        st = rng.bit_generator.state
        sprig(cv, bank, rng, x, y, d, tip=tip)
        for yy in (y - period, y + period):
            if yy < -30 or yy > S + 30:
                continue
            if yy < base:
                z = yy / PPM
                zb = hollow[int(x) % S]
                p = float(smooth(zb - 0.06, zb + 0.32, z))
                if d < 0.4:
                    p = max(p, 0.55 * float(smooth(0.22, 0.5, z)))
                if coin[i] > p:
                    continue
            rng.bit_generator.state = st  # the copy is the same sprig
            sprig(cv, bank, rng, x, yy, d, tip=tip)
    rgb = cv.rgb
    # contact darkening up the base band; the bottom rows (behind the plinth) go back to plain leaf colour
    z = rows
    ao = 0.5 + 0.5 * smooth(0.28, 1.55, z)
    ao = lerp(1.0, ao, smooth(0.04, 0.2, z))
    rgb *= ao[..., None]
    plain = np.array(HEDGE_MEAN, np.float32)
    rgb[:] = lerp(plain, rgb, smooth(0.02, 0.16, z)[..., None])
    hgt = blur(cv.hgt, 0.9)
    nrm = normal_map(hgt, 3.2, wrap_y=False)
    save_png(os.path.join(out, "T_MZ_GDN_Hedge_BaseColor.png"), rgb)
    save_png(os.path.join(out, "T_MZ_GDN_Hedge_Normal.png"), nrm)
    return rgb


# ---------------------------------------------------------------- cut atlas

def cell_canvas(cv, name, bg):
    x, y, w, h = CUT[name]
    cv.rgb[y:y + h, x:x + w] = bg
    cv.clip = (x + 3, y + 3, x + w - 3, y + h - 3)
    return x, y, w, h


def tuft(cv, bank, rng, cx, cy, rx, ry, count, tip_rate=0.08, deep=0.25):
    """A clipped-hedge tuft: shoot tips in a ragged blob, darker and deeper at the rim."""
    pts = []
    for _ in range(count):
        a, r = rng.uniform(0, 2 * math.pi), math.sqrt(rng.random())
        pts.append((cx + math.cos(a) * r * rx, cy + math.sin(a) * r * ry, r))
    depths = [float(np.clip(1.0 - (1.0 - deep) * r ** 2.2 * 0.75 - rng.uniform(0, 0.42), 0.05, 1.0)) for _, _, r in pts]
    for i in np.argsort(depths):
        x, y, r = pts[i]
        d = depths[i]
        sprig(cv, bank, rng, x, y, d, tip=(d > 0.7 and rng.random() < tip_rate * 2.5), hs=0.2)


def make_cut(out, seed=23):
    rng = np.random.default_rng(seed)
    green = np.array(HEDGE_MEAN, np.float32)
    cv = Canvas(S, S, green, wrap_x=False)

    # --- grass fringe, seen from above: thick against the wall (v = 0), breaking up outward
    x0, y0, w, h = cell_canvas(cv, "grass", (0.27, 0.36, 0.15))
    cv.clip = (0, 0, S, h - 2)
    cv.wrap_x = True
    blades = Bank("blade", [(16, 5.0), (22, 5.5), (28, 6.0)])
    moss_bank = Bank("disc", [(20, 20), (30, 30)], n_ang=1)
    for _ in range(900):
        x, v = rng.uniform(0, S), rng.random() ** 1.6 * 0.5
        cv.stamp(moss_bank.get(int(rng.integers(0, 2)), 0), x, v * h, jit(rng, (0.2, 0.27, 0.11), 0.15), 0.1, 0.1)
    edge = fbm((4, S), beta=2.0, seed=seed + 5, wl_max=300, wl_min=40)[0]
    tufts = []
    for _ in range(2600):
        x, v = rng.uniform(0, S), rng.random()
        reach = 0.38 + 0.6 * edge[int(x)]
        if v > reach * (0.55 + 0.45 * rng.random()):
            continue
        tufts.append((x, v))
    tufts.sort(key=lambda t: -t[1])
    for x, v in tufts:
        col = jit(rng, lerp(np.array((0.26, 0.38, 0.14)), np.array((0.4, 0.5, 0.2)), rng.random()), 0.12)
        nb = int(rng.integers(6, 11))
        a0 = rng.uniform(0, 6.28)
        for k in range(nb):
            ang = a0 + k * 6.28 / nb + rng.uniform(-0.3, 0.3)
            sz = int(rng.integers(0, 3))
            dist = blades.sizes[sz][0] * 0.42
            cv.stamp(blades.get(sz, ang), x + math.cos(ang) * dist, v * h + math.sin(ang) * dist, col * rng.uniform(0.85, 1.15), 0.3 + 0.3 * rng.random(), 0.2)
    cv.wrap_x = False

    # --- hedge tufts
    box = Bank("box", [(30, 16), (34, 18), (38, 20)])
    for i in range(8):
        x0, y0, w, h = cell_canvas(cv, "tuft%d" % i, green)
        cx, cy = x0 + w / 2, y0 + h / 2
        if i % 4 == 0:
            tuft(cv, box, rng, cx, cy, 84, 84, 42)
        elif i % 4 == 1:
            tuft(cv, box, rng, cx - 24, cy - 14, 58, 62, 24)
            tuft(cv, box, rng, cx + 28, cy + 16, 54, 58, 22)
        elif i % 4 == 2:
            tuft(cv, box, rng, cx, cy - 4, 86, 70, 36)
        else:
            tuft(cv, box, rng, cx - 4, cy + 2, 70, 84, 36, tip_rate=0.2)
    box_big = Bank("box", [(28, 15), (32, 17), (36, 19)])
    for i in range(4):
        x0, y0, w, h = cell_canvas(cv, "big%d" % i, green)
        cx, cy = x0 + w / 2, y0 + h / 2
        blobs = [(0, 0, 190, 190)] + [(rng.uniform(-90, 90), rng.uniform(-90, 90), rng.uniform(110, 140), rng.uniform(110, 140)) for _ in range(3)]
        for bx, by, rx, ry in blobs:
            rx, ry = min(rx, 236 - abs(bx)), min(ry, 236 - abs(by))
            tuft(cv, box_big, rng, cx + bx, cy + by, rx - 30, ry - 30, int(rx * ry / 190), tip_rate=0.06 + 0.05 * i)

    # --- ivy
    ivy = Bank("ivy", [(44, 40), (54, 50), (64, 58)])
    for i in range(4):
        x0, y0, w, h = cell_canvas(cv, "ivy%d" % i, (0.13, 0.22, 0.11))
        vines = 3 if i == 0 else 2 if i == 3 else 1
        leaves = []
        for vn in range(vines):
            if i == 1:
                p0, p1 = (x0 + 128, y0 + 236), (x0 + 128 + rng.uniform(-30, 30), y0 + 30)
            elif i == 2:
                p0, p1 = (x0 + 34, y0 + 222), (x0 + 222, y0 + 40)
            else:
                a = rng.uniform(0, 6.28)
                p0 = (x0 + 128 + math.cos(a) * 80, y0 + 128 + math.sin(a) * 80)
                p1 = (x0 + 128 - math.cos(a + rng.uniform(-0.8, 0.8)) * 80, y0 + 128 - math.sin(a) * 80)
            pts = []
            for t in np.linspace(0, 1, 9):
                wob = math.sin(t * 7 + vn * 2 + i) * 14
                dx, dy = p1[0] - p0[0], p1[1] - p0[1]
                ln = math.hypot(dx, dy)
                pts.append((lerp(p0[0], p1[0], t) - dy / ln * wob, lerp(p0[1], p1[1], t) + dx / ln * wob))
            cv.stroke(pts, 2.6, 1.6, np.array((0.2, 0.15, 0.1), np.float32), 0.1, 0.1)
            for k, (px, py) in enumerate(pts):
                for side in (-1, 1):
                    if rng.random() < 0.12:
                        continue
                    off = rng.uniform(14, 34) * side
                    leaves.append((px + off * 0.7 + rng.uniform(-8, 8), py + abs(off) * 0.3 * rng.uniform(-1, 1) + rng.uniform(-10, 10), rng.random()))
        if i in (0, 3):
            for _ in range(10 if i == 0 else 4):
                leaves.append((x0 + rng.uniform(48, 208), y0 + rng.uniform(48, 208), rng.random()))
        leaves.sort(key=lambda t: t[2])
        for lx, ly, d in leaves:
            lx = min(max(lx, x0 + 38), x0 + w - 38)
            ly = min(max(ly, y0 + 38), y0 + h - 38)
            col = ramp(d, [(0.0, (0.07, 0.14, 0.07)), (0.6, (0.13, 0.25, 0.115)), (1.0, (0.19, 0.33, 0.14))])
            if rng.random() < 0.1:
                col = np.array((0.3, 0.42, 0.16), np.float32)
            cv.stamp(ivy.get(int(rng.integers(0, 3)), rng.uniform(-2.4, -0.7)), lx, ly, jit(rng, col, 0.1), 0.3 + 0.6 * d, 0.25)

    # --- white rose sprays
    leaflet = Bank("rose", [(30, 17), (36, 20)])
    petal = Bank("disc", [(19, 19), (24, 24), (30, 30), (11, 11)], n_ang=1)

    def blossom(cx, cy, rad, hb):
        white = np.array((0.95, 0.94, 0.885), np.float32)
        for ring, (cnt, dist, sz, tone) in enumerate(((6, 0.6, 2, 0.9), (5, 0.36, 1, 0.97), (4, 0.16, 0, 1.03))):
            a0 = rng.uniform(0, 6.28)
            for k in range(cnt):
                a = a0 + k * 6.28 / cnt + rng.uniform(-0.15, 0.15)
                spr = petal.get(sz, 0)
                cv.stamp(spr, cx + math.cos(a) * dist * rad, cy + math.sin(a) * dist * rad, white * tone * rng.uniform(0.96, 1.0), hb + ring * 0.08, 0.2)
        cv.stamp(petal.get(3, 0), cx, cy, np.array((0.93, 0.83, 0.5), np.float32), hb + 0.3, 0.2)

    def rose_leaf(cx, cy, ang, d):
        col = ramp(d, [(0.0, (0.1, 0.19, 0.08)), (0.6, (0.19, 0.33, 0.13)), (1.0, (0.27, 0.42, 0.17))])
        ux, uy = math.cos(ang), math.sin(ang)
        cv.stroke([(cx, cy), (cx + ux * 52, cy + uy * 52)], 1.8, 1.2, np.array((0.2, 0.26, 0.1), np.float32), 0.2 + 0.4 * d, 0.05)
        for t, side in ((0.35, 1), (0.35, -1), (0.68, 1), (0.68, -1), (1.05, 0)):
            la = ang + side * 0.9
            off = 15 if side else 6
            cv.stamp(leaflet.get(0 if side else 1, la), cx + ux * 52 * t + math.cos(la) * off, cy + uy * 52 * t + math.sin(la) * off,
                     jit(rng, col, 0.1), 0.25 + 0.5 * d, 0.2)

    for i in range(4):
        x0, y0, w, h = cell_canvas(cv, "rose%d" % i, (0.17, 0.29, 0.12))
        cx, cy = x0 + 128, y0 + 128
        nleaf = (7, 8, 5, 10)[i]
        for k in range(nleaf):
            a = rng.uniform(0, 6.28)
            r = rng.uniform(0, 52)
            rose_leaf(cx + math.cos(a) * r - math.cos(a) * 20, cy + math.sin(a) * r - math.sin(a) * 20, a + rng.uniform(-0.5, 0.5), rng.random())
        spots = ([(-40, 34), (44, -30)], [(8, 6), (-52, -40)], [(-44, -26), (42, -34), (0, 46)], [(30, 30)])[i]
        for bx, by in spots:
            blossom(cx + bx + rng.uniform(-6, 6), cy + by + rng.uniform(-6, 6), rng.uniform(32, 38), 0.9)
        if i == 1:  # a bud
            cv.stamp(petal.get(0, 0), cx + 70, cy + 52, np.array((0.9, 0.9, 0.82), np.float32), 0.9, 0.2)

    # --- litter, seen from above. A: torn hedge leaves and twigs. B: autumn leaves.
    small = Bank("box", [(13, 7.5), (16, 9)])
    x0, y0, w, h = cell_canvas(cv, "litterA", green)
    for _ in range(9):
        a = rng.uniform(0, 3.14)
        px, py = x0 + rng.uniform(70, 440), y0 + rng.uniform(70, 440)
        ln = rng.uniform(40, 120)
        pts = [(px + math.cos(a) * ln * t + rng.uniform(-4, 4), py + math.sin(a) * ln * t + rng.uniform(-4, 4)) for t in np.linspace(-0.5, 0.5, 5)]
        cv.stroke(pts, 2.6, 1.4, jit(rng, (0.3, 0.23, 0.16), 0.15), 0.2, 0.2)
    for _ in range(26):
        gx, gy = x0 + rng.uniform(50, 462), y0 + rng.uniform(50, 462)
        for _k in range(int(rng.integers(3, 16))):
            lx, ly = gx + rng.normal(0, 22), gy + rng.normal(0, 22)
            lx, ly = min(max(lx, x0 + 14), x0 + w - 14), min(max(ly, y0 + 14), y0 + h - 14)
            col = ramp(rng.random(), HEDGE_RAMP[1:]) * 1.08
            cv.stamp(small.get(int(rng.integers(0, 2)), rng.uniform(0, 6.28)), lx, ly, jit(rng, col, 0.14), 0.4, 0.2)
    beech = Bank("beech", [(30, 17), (38, 21), (44, 24)])
    x0, y0, w, h = cell_canvas(cv, "litterB", (0.45, 0.35, 0.16))
    autumn = [(0.62, 0.45, 0.17), (0.54, 0.3, 0.12), (0.4, 0.27, 0.15), (0.5, 0.47, 0.2), (0.66, 0.53, 0.22), (0.3, 0.36, 0.15)]
    for _ in range(30):
        lx, ly = x0 + rng.uniform(32, 480), y0 + rng.uniform(32, 480)
        cv.stamp(beech.get(int(rng.integers(0, 3)), rng.uniform(0, 6.28)), lx, ly, jit(rng, autumn[int(rng.integers(0, len(autumn)))], 0.1), 0.4, 0.25)

    # --- snapped branches
    branch_leaf = Bank("box", [(26, 14), (30, 16)])
    for i, name in enumerate(("branchA", "branchB")):
        x0, y0, w, h = cell_canvas(cv, name, (0.2, 0.2, 0.12))
        mid = y0 + h / 2
        main = [(x0 + 26 + t * (w - 80), mid + math.sin(t * 3.0 + i) * 26 - 10 * i) for t in np.linspace(0, 1, 12)]
        bark = np.array((0.31, 0.24, 0.17), np.float32)
        twigs = []
        for k in range(2, 11):
            px, py = main[k]
            sgn = 1 if k % 2 else -1
            ln = rng.uniform(55, 100)
            a = sgn * rng.uniform(0.5, 0.95)
            tw = [(px + math.cos(a) * ln * t, min(max(py + math.sin(a) * ln * t, y0 + 22), y0 + h - 22)) for t in np.linspace(0, 1, 4)]
            twigs.append(tw)
            cv.stroke(tw, 3.4, 1.6, bark * 0.95, 0.3, 0.2, streak=1.2)
        cv.stroke(main, 9.5 - 2 * i, 3.0, bark, 0.4, 0.3, streak=0.9)
        # torn pale end
        for _k in range(5):
            ex, ey = main[0]
            cv.stroke([(ex - 16 + rng.uniform(-4, 4), ey + rng.uniform(-7, 7)), (ex + rng.uniform(4, 16), ey + rng.uniform(-6, 6))], 2.2, 1.0,
                      np.array((0.74, 0.62, 0.42), np.float32), 0.6, 0.1)
        for tw in twigs:
            if i == 1 and rng.random() < 0.45:
                continue
            for t in (0.55, 1.0):
                px = lerp(tw[0][0], tw[-1][0], t)
                py = lerp(tw[0][1], tw[-1][1], t)
                px, py = min(max(px, x0 + 34), x0 + w - 34), min(max(py, y0 + 34), y0 + h - 34)
                sprig(cv, branch_leaf, rng, px, py, rng.uniform(0.45, 1.0), hs=0.2)

    # --- bare soil where the hedge stood
    x0, y0, w, h = cell_canvas(cv, "soil", (0.15, 0.115, 0.085))
    cv.clip = (x0, y0, x0 + w, y0 + h)
    n_a = fbm((h, w), beta=2.2, seed=seed + 7, wl_max=160, wl_min=6)
    n_b = fbm((h, w), beta=1.4, seed=seed + 8, wl_max=30, wl_min=2)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    edge = np.minimum(np.minimum(xx, w - 1 - xx) / 60.0, np.minimum(yy, h - 1 - yy) / 70.0)
    alpha = smooth(0.25, 0.6, edge + (n_a - 0.5) * 1.3)
    soil = np.array((0.17, 0.125, 0.09), np.float32) * (0.55 + 0.9 * n_b[..., None]) * (0.8 + 0.4 * n_a[..., None])
    cv.rgb[y0:y0 + h, x0:x0 + w] = soil
    cv.a[y0:y0 + h, x0:x0 + w] = alpha
    cv.hgt[y0:y0 + h, x0:x0 + w] = n_b * 0.5 + n_a * 0.3
    cv.clip = (x0 + 30, y0 + 30, x0 + w - 30, y0 + h - 30)
    for _ in range(26):  # roots and torn stumps along the old line
        px, py = x0 + rng.uniform(60, w - 60), y0 + h / 2 + rng.normal(0, 26)
        a = rng.uniform(0, 6.28)
        ln = rng.uniform(20, 70)
        cv.stroke([(px, py), (px + math.cos(a) * ln * 0.5, py + math.sin(a) * ln * 0.3), (px + math.cos(a) * ln, py + math.sin(a) * ln * 0.8)],
                  rng.uniform(2.5, 5), 1.2, jit(rng, (0.33, 0.25, 0.17), 0.15), 0.8, 0.2)
    for _ in range(40):
        lx, ly = x0 + rng.uniform(50, w - 50), y0 + rng.uniform(50, h - 50)
        cv.stamp(small.get(int(rng.integers(0, 2)), rng.uniform(0, 6.28)), lx, ly, jit(rng, ramp(rng.random(), HEDGE_RAMP[1:]), 0.14), 0.9, 0.2)

    # --- bark (opaque, tiles both ways; fissures run along x) and moss (opaque, soft)
    x0, y0, w, h = CUT["bark"]
    n_a = fbm((h, w), beta=1.8, seed=seed + 9, wl_max=128, wl_min=2, sx=5.0)
    n_b = fbm((h, w), beta=1.2, seed=seed + 10, wl_max=16, wl_min=2)
    fiss = smooth(0.38, 0.62, n_a)
    cv.rgb[y0:y0 + h, x0:x0 + w] = lerp(np.array((0.15, 0.115, 0.085), np.float32), np.array((0.36, 0.29, 0.21), np.float32), fiss[..., None]) * (0.85 + 0.3 * n_b[..., None])
    cv.a[y0:y0 + h, x0:x0 + w] = 1.0
    cv.hgt[y0:y0 + h, x0:x0 + w] = fiss * 0.8 + n_b * 0.2
    x0, y0, w, h = CUT["moss"]
    n_a = fbm((h, w), beta=1.6, seed=seed + 11, wl_max=64, wl_min=2)
    n_b = fbm((h, w), beta=2.2, seed=seed + 12, wl_max=128, wl_min=12)
    moss = lerp(np.array((0.1, 0.14, 0.055), np.float32), np.array((0.22, 0.29, 0.11), np.float32), n_a[..., None]) * (0.8 + 0.4 * n_b[..., None])
    damp = np.array((0.3, 0.29, 0.25), np.float32) * (0.75 + 0.5 * n_a[..., None])  # dark wet stone showing through
    cv.rgb[y0:y0 + h, x0:x0 + w] = lerp(moss, damp, smooth(0.52, 0.66, n_b)[..., None])
    cv.a[y0:y0 + h, x0:x0 + w] = 1.0
    cv.hgt[y0:y0 + h, x0:x0 + w] = n_a

    alpha = np.clip(cv.a, 0, 1)
    rgba = np.concatenate([cv.rgb, alpha[..., None]], axis=-1)
    nrm = normal_map(blur(cv.hgt, 1.0), 3.0, wrap_y=False)
    nrm = lerp(np.array((0.5, 0.5, 1.0), np.float32), nrm, smooth(0.05, 0.5, blur(alpha, 1.5))[..., None])
    save_png(os.path.join(out, "T_MZ_GDN_HedgeCut_BaseColor.png"), rgba)
    save_png(os.path.join(out, "T_MZ_GDN_HedgeCut_Normal.png"), nrm)
    return rgba


# ---------------------------------------------------------------- stone trim sheet

def make_stone(out, seed=37):
    rng = np.random.default_rng(seed)
    yy = (np.arange(S, dtype=np.float32)[:, None] + 0.5) / PPM  # metres up
    xx = (np.arange(S, dtype=np.float32)[None, :] + 0.5) / PPM
    wob = (fbm((S, S), beta=1.8, seed=seed + 1, wl_max=70, wl_min=4) - 0.5) * 0.022
    # courses: plinth (one), dressed (one, long stones), ashlar (twelve)
    edges = [0.0, 0.5, 1.0] + [1.0 + STONE_COURSE * (i + 1) for i in range(12)]
    dist_h = np.full((S, 1), 9.0, np.float32)
    for e in edges:
        dist_h = np.minimum(dist_h, np.abs(yy - e))
    dist_h = np.minimum(dist_h, np.abs(yy - 7.0))
    course = np.clip(np.searchsorted(np.array(edges), yy[:, 0], side="right") - 1, 0, len(edges) - 2)
    dist_v = np.full((S, S), 9.0, np.float32)
    block = np.zeros((S, S), np.float32)
    for ci in range(len(edges) - 1):
        rows = np.where(course == ci)[0]
        if not len(rows):
            continue
        if ci == 1:
            joints = np.arange(0.0, 7.0, 1.0)  # dressed band: a joint every metre, props sit between them
        else:
            joints, x = [], rng.uniform(0, 0.6)
            while x < 7.0 - 0.55:
                joints.append(x)
                x += rng.uniform(0.7, 1.35)
            joints = np.array(joints)
        dx = np.abs(xx[0][None, :] - joints[:, None])
        dx = np.minimum(dx, 7.0 - dx)
        dist_v[rows] = dx.min(axis=0)[None, :]
        ids = np.searchsorted(joints, xx[0], side="right") % len(joints)
        tones = rng.random(len(joints) + 1)
        block[rows] = tones[ids][None, :]
    d = np.minimum(dist_h + wob, dist_v + wob)
    joint = 1.0 - smooth(0.004, 0.011, d)  # mortar line
    arris = smooth(0.0, 0.035, d)  # worn, rounded stone edge
    n_lo = fbm((S, S), beta=2.6, seed=seed + 2, wl_max=900, wl_min=120)
    n_mid = fbm((S, S), beta=2.0, seed=seed + 3, wl_max=140, wl_min=10)
    n_fine = fbm((S, S), beta=1.0, seed=seed + 4, wl_max=8, wl_min=2)
    pits = smooth(0.8, 0.86, fbm((S, S), beta=0.6, seed=seed + 5, wl_max=7, wl_min=2.5))
    streak = fbm((S, S), beta=2.0, seed=seed + 6, wl_max=300, wl_min=6, sy=7.0)  # rain streaks run down
    stone = np.array((0.775, 0.735, 0.64), np.float32)
    warm = np.array((0.8, 0.72, 0.57), np.float32)
    cool = np.array((0.7, 0.7, 0.66), np.float32)
    rgb = lerp(cool, warm, n_lo[..., None]) * 0.35 + stone * 0.65
    rgb = rgb * (0.9 + 0.2 * n_mid[..., None]) * (0.93 + 0.14 * block[..., None]) * (0.96 + 0.08 * n_fine[..., None])
    rgb *= (1.0 - 0.1 * smooth(0.55, 0.8, streak))[..., None]
    rgb *= (1.0 - 0.35 * pits)[..., None]
    lichen = smooth(0.66, 0.74, fbm((S, S), beta=2.2, seed=seed + 7, wl_max=90, wl_min=8)) * smooth(0.4, 0.7, fbm((S, S), beta=2.0, seed=seed + 8, wl_max=500, wl_min=90))
    rgb = lerp(rgb, np.array((0.6, 0.62, 0.5), np.float32) * (0.85 + 0.3 * n_fine[..., None]), lichen[..., None] * 0.55)
    dark = smooth(0.7, 0.78, fbm((S, S), beta=2.2, seed=seed + 9, wl_max=60, wl_min=6)) * 0.3
    rgb *= (1.0 - dark * 0.45)[..., None]
    # moss: in the joints a little everywhere, heavy at the foot of the plinth and on its top ledge
    moss_n = fbm((S, S), beta=2.0, seed=seed + 10, wl_max=110, wl_min=5)
    moss_f = fbm((S, S), beta=1.2, seed=seed + 11, wl_max=10, wl_min=2)
    foot = smooth(0.17, 0.0, yy) * np.ones_like(xx)
    ledge = smooth(0.3, 0.38, yy) * smooth(0.5, 0.47, yy) * np.ones_like(xx)
    in_joint = (1.0 - smooth(0.0, 0.03, d)) * 0.34
    moss_amt = np.clip(np.maximum(np.maximum(foot, ledge * 0.85), in_joint) * (0.3 + 1.7 * moss_n) - 0.28 + 0.5 * smooth(0.8, 0.92, moss_n), 0.0, 1.0)
    moss_amt = smooth(0.0, 0.35, moss_amt) * (yy < 7.0)
    moss_col = lerp(np.array((0.16, 0.21, 0.08), np.float32), np.array((0.33, 0.4, 0.15), np.float32), moss_f[..., None])
    damp = smooth(0.34, 0.0, yy) * np.ones_like(xx) * (yy < 0.5)
    rgb *= (1.0 - 0.3 * damp)[..., None]
    rgb *= (1.0 - 0.28 * ledge)[..., None]  # the hedge sits on the ledge: shade under it
    rgb = lerp(rgb, moss_col, moss_amt[..., None] * 0.92)
    rgb = lerp(rgb, np.array((0.36, 0.34, 0.29), np.float32), (joint * (1.0 - moss_amt))[..., None] * 0.8)
    rgb *= (0.8 + 0.2 * arris)[..., None]
    rgb *= (1.0 - 0.3 * smooth(0.05, 0.0, yy) * (yy < 0.5))[..., None]  # contact with the ground
    hgt = arris * 0.7 - joint * 0.3 + n_mid * 0.12 + n_fine * 0.06 - pits * 0.12 + moss_amt * 0.12 * moss_f
    nrm = normal_map(blur(hgt, 0.7), 5.0)
    save_png(os.path.join(out, "T_MZ_GDN_Stone_BaseColor.png"), rgb)
    save_png(os.path.join(out, "T_MZ_GDN_Stone_Normal.png"), nrm)
    return rgb


# ---------------------------------------------------------------- gravel

def cells(size, count, seed, spread=0.35):
    """Tileable weighted cell noise on a jittered grid: nearest distance, gap to the second nearest, a hash per cell."""
    rng = np.random.default_rng(seed)
    jx, jy = rng.random((count, count)).astype(np.float32), rng.random((count, count)).astype(np.float32)
    scale = (1.0 + rng.uniform(-spread, spread, (count, count))).astype(np.float32)
    tone = rng.random((count, count)).astype(np.float32)
    p = (np.arange(size, dtype=np.float32) + 0.5) * count / size
    g = np.floor(p).astype(np.int64)
    f = p - g
    f1 = np.full((size, size), 99.0, np.float32)
    f2 = np.full((size, size), 99.0, np.float32)
    ident = np.zeros((size, size), np.float32)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            cx, cy = (g + dx) % count, (g + dy) % count
            ox = dx + jx[cy[:, None], cx[None, :]] - f[None, :]
            oy = dy + jy[cy[:, None], cx[None, :]] - f[:, None]
            dd = np.sqrt(ox * ox + oy * oy) / scale[cy[:, None], cx[None, :]]
            closer = dd < f1
            f2 = np.where(closer, f1, np.minimum(f2, dd))
            ident = np.where(closer, tone[cy[:, None], cx[None, :]], ident)
            f1 = np.where(closer, dd, f1)
    return f1, f2 - f1, ident


def make_gravel(out, seed=53):
    f1, gap, ident = cells(S, 380, seed)
    f1b, gapb, identb = cells(S, 150, seed + 1, spread=0.45)
    big = (identb > 0.8) & (f1b < 0.42)  # a scatter of larger stones pressed into the gravel
    dome = np.clip(1.0 - (f1 / 0.62) ** 2, 0.0, 1.0)
    dome = np.where(big, np.clip(1.0 - (f1b / 0.42) ** 2, 0.0, 1.0) * 1.25, dome)
    tone = np.where(big, (identb - 0.8) * 5.0, ident)
    crev = np.where(big, smooth(0.0, 0.1, 0.42 - f1b), smooth(0.0, 0.22, gap))
    pale = np.array((0.765, 0.72, 0.61), np.float32)
    gold = np.array((0.79, 0.7, 0.5), np.float32)
    grey = np.array((0.68, 0.68, 0.655), np.float32)
    brown = np.array((0.56, 0.49, 0.4), np.float32)
    t = tone[..., None]
    rgb = np.where(t < 0.5, lerp(pale, gold, t * 2.0), np.where(t < 0.82, lerp(pale, grey, (t - 0.5) / 0.32), lerp(pale, brown, (t - 0.82) / 0.18)))
    rgb = rgb * (0.9 + 0.2 * ((ident * 7.13) % 1.0))[..., None]
    rgb = rgb * (0.66 + 0.34 * crev)[..., None] * (0.9 + 0.1 * dome)[..., None]
    # rake lines: shallow furrows along Y with a hand-pulled wobble; 56 across the 7 m sheet
    wobble = fbm((S, S), beta=2.4, seed=seed + 2, wl_max=1000, wl_min=200, sx=0.4)
    xs = (np.arange(S, dtype=np.float32)[None, :] + 0.5) / S
    furrow = 0.5 + 0.5 * np.sin(2.0 * math.pi * (xs * 56.0 + (wobble - 0.5) * 1.6))
    scuff = smooth(0.35, 0.65, fbm((S, S), beta=2.2, seed=seed + 3, wl_max=700, wl_min=120))  # where the lines are worn away
    furrow = lerp(0.5, furrow, 0.35 + 0.65 * scuff)
    rgb *= (0.955 + 0.09 * furrow)[..., None]
    patch = fbm((S, S), beta=2.4, seed=seed + 4, wl_max=1200, wl_min=250)
    rgb *= (0.965 + 0.07 * patch)[..., None]
    mean = rgb.reshape(-1, 3).mean(axis=0)
    rgb = lerp(mean, rgb, 0.8)  # calm: cars, the exit glow and the HUD arrows read on it
    rgb *= np.array((0.722, 0.678, 0.584), np.float32) / rgb.reshape(-1, 3).mean(axis=0)
    hgt = dome * crev * 0.5 + furrow * 1.1
    nrm = normal_map(blur(hgt, 0.8), 2.4)
    save_png(os.path.join(out, "T_MZ_GDN_Gravel_BaseColor.png"), rgb)
    save_png(os.path.join(out, "T_MZ_GDN_Gravel_Normal.png"), nrm)
    return rgb


# ---------------------------------------------------------------- trim atlas (iron, wood, brass, water) and the glow

def make_trim(out, seed=71):
    n = 1024
    rgb = np.zeros((n, n, 3), np.float32)
    ms = np.zeros((n, n, 4), np.float32)
    hgt = np.zeros((n, n), np.float32)
    q = 512

    def put(name, col, metal, smoothness, height):
        x, y, w, h = TRIM[name]
        rgb[y:y + h, x:x + w] = col
        ms[y:y + h, x:x + w, 0] = metal
        ms[y:y + h, x:x + w, 3] = smoothness
        hgt[y:y + h, x:x + w] = height

    # wrought iron under old dark paint, rust in the pits
    a = fbm((q, q), beta=2.0, seed=seed, wl_max=200, wl_min=4)
    b = fbm((q, q), beta=1.0, seed=seed + 1, wl_max=10, wl_min=2)
    rust = smooth(0.74, 0.86, fbm((q, q), beta=2.0, seed=seed + 2, wl_max=60, wl_min=4))
    col = np.array((0.085, 0.1, 0.095), np.float32) * (0.75 + 0.5 * a[..., None]) * (0.9 + 0.2 * b[..., None])
    col = lerp(col, np.array((0.24, 0.14, 0.085), np.float32) * (0.7 + 0.6 * b[..., None]), rust[..., None] * 0.7)
    put("iron", col, 0.6 * (1.0 - rust * 0.8), 0.46 - 0.3 * rust + 0.08 * (a - 0.5), a * 0.4 + b * 0.25 - rust * 0.2)
    # weathered oak slats: four planks, grain along x
    g = fbm((q, q), beta=1.6, seed=seed + 3, wl_max=400, wl_min=2, sx=10.0)
    g2 = fbm((q, q), beta=2.2, seed=seed + 4, wl_max=500, wl_min=40)
    yy = np.arange(q, dtype=np.float32)[:, None] * np.ones((1, q), np.float32)
    plank = np.floor(yy / 128.0)
    gap = smooth(0.0, 5.0, np.minimum(yy % 128.0, 128.0 - yy % 128.0))
    tone = 0.88 + 0.24 * ((plank * 0.37 + 0.2) % 1.0)
    col = lerp(np.array((0.3, 0.22, 0.15), np.float32), np.array((0.52, 0.4, 0.27), np.float32), g[..., None]) * tone[..., None]
    col = lerp(col, np.array((0.5, 0.5, 0.46), np.float32), (g2 * 0.35)[..., None])  # silvered where the weather got in
    col *= (0.45 + 0.55 * gap)[..., None]
    put("wood", col, 0.0, 0.2 + 0.1 * g, g * 0.6 + gap * 0.6)
    # aged brass
    a = fbm((q, q), beta=2.2, seed=seed + 5, wl_max=260, wl_min=8)
    br = fbm((q, q), beta=1.0, seed=seed + 6, wl_max=40, wl_min=2, sy=12.0)
    pat = smooth(0.55, 0.8, a)
    col = lerp(np.array((0.78, 0.6, 0.26), np.float32), np.array((0.42, 0.36, 0.2), np.float32), pat[..., None]) * (0.9 + 0.2 * br[..., None])
    put("brass", col, 1.0 - 0.25 * pat, 0.68 - 0.3 * pat, br * 0.25)
    # still dark water
    a = fbm((q, q), beta=2.4, seed=seed + 7, wl_max=300, wl_min=20)
    b = fbm((q, q), beta=2.0, seed=seed + 8, wl_max=90, wl_min=10)
    col = lerp(np.array((0.06, 0.13, 0.12), np.float32), np.array((0.14, 0.25, 0.22), np.float32), a[..., None])
    put("water", col, 0.0, 0.93, b * 0.5)
    nrm = normal_map(blur(hgt, 0.8), 3.0)
    save_png(os.path.join(out, "T_MZ_GDN_Trim_BaseColor.png"), rgb)
    save_png(os.path.join(out, "T_MZ_GDN_Trim_Normal.png"), nrm)
    save_png(os.path.join(out, "T_MZ_GDN_Trim_MS.png"), ms)
    return rgb


def make_glow(out, seed=83):
    n = 1024
    c = (np.arange(n, dtype=np.float32) + 0.5) / n * 2.0 - 1.0
    x, y = c[None, :] * np.ones((n, 1), np.float32), c[:, None] * np.ones((1, n), np.float32)
    cheb = np.maximum(np.abs(x), np.abs(y))
    val = 0.62 + 0.2 * (1.0 - cheb)
    # a knot-garden figure: square bands, a diamond, and chevrons that point +Y (the way out)
    for r0, r1 in ((0.9, 0.96), (0.74, 0.78)):
        val += 0.3 * smooth(r0 - 0.012, r0, cheb) * smooth(r1 + 0.012, r1, cheb)
    dia = np.abs(x) + np.abs(y)
    val += 0.22 * smooth(0.5, 0.515, dia) * smooth(0.585, 0.57, dia)
    for k in range(3):
        yy = y - (-0.42 + 0.42 * k)
        chev = np.abs(yy + np.abs(x) * 0.8 - 0.14)
        val += 0.36 * smooth(0.055, 0.04, chev) * (np.abs(x) < 0.36) * (cheb < 0.7)
    val += 0.5 * smooth(0.12, 0.0, np.sqrt(x * x + y * y))  # the hot centre the lantern glass uses
    grain = fbm((n, n), beta=1.4, seed=seed, wl_max=60, wl_min=3)
    val *= 0.94 + 0.12 * grain
    val = np.clip(val, 0.0, 1.0)
    rgb = np.stack([0.42 * val + 0.2 * val ** 3, 0.3 + 0.7 * val, 0.46 * val + 0.16 * val ** 3], axis=-1)
    save_png(os.path.join(out, "T_MZ_GDN_Glow_BaseColor.png"), rgb)
    return rgb


MAKERS = {"Hedge": make_hedge, "HedgeCut": make_cut, "Stone": make_stone, "Gravel": make_gravel, "Trim": make_trim, "Glow": make_glow}
FILES = {"Hedge": ["BaseColor", "Normal"], "HedgeCut": ["BaseColor", "Normal"], "Stone": ["BaseColor", "Normal"], "Gravel": ["BaseColor", "Normal"],
         "Trim": ["BaseColor", "Normal", "MS"], "Glow": ["BaseColor"]}


def build(out, names=None, force=False):
    os.makedirs(out, exist_ok=True)
    for name in names or MAKERS:
        paths = [os.path.join(out, "T_MZ_GDN_%s_%s.png" % (name, m)) for m in FILES[name]]
        if not force and all(os.path.exists(p) for p in paths):
            continue
        print("texture", name, flush=True)
        MAKERS[name](out)


if __name__ == "__main__":
    build(sys.argv[1], sys.argv[2:] or None, force=True)
