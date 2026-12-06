# Procedural textures of the corn-field maze kit (CRN). Pure numpy, so it runs in Blender's Python and in a plain one.
#   python MazeKit_Corn_tex.py <out dir> [Corn Corn_Cut Dirt Props Exit_Glow]
# Layout numbers (bands, atlas cells) are shared with MazeKit_Corn.py through the constants below.
import math
import os
import struct
import sys
import zlib

import numpy as np

S = 2048
PPM = S / 7.0  # the 2048 tiling sets span 7 m

# corn core sheet: the bottom 1.75 m is the wall's foot (dry leaves, contact shade), the 5.25 m above it repeats on itself
CORN_BASE_M = 1.75
CORN_REPEAT_M = 5.25
BASE_PX = 512
TILE_PX = S - BASE_PX

# cut atlas cells in pixels: x, y, w, h (y up)
CUT = {"skirt": (0, 0, 2048, 192), "stalk": (0, 704, 2048, 64), "stalkDry": (0, 768, 2048, 64)}
for _i in range(8):
    CUT["leaf%d" % _i] = ((_i % 2) * 1024, 192 + (_i // 2) * 128, 1024, 128)
for _i in range(4):
    CUT["big%d" % _i] = (_i * 512, 832, 512, 512)
for _i, _n in enumerate(("tassel0", "tassel1", "husk0", "husk1", "cob", "kernel", "tuft0", "tuft1")):
    CUT[_n] = (_i * 256, 1344, 256, 256)
for _i in range(4):
    CUT["litter%d" % _i] = (_i * 512, 1600, 512, 448)

# props trim sheet: full-width strips tile along U; the cells do not tile
PROPS = {"planks": (0, 0, 2048, 384), "post": (0, 384, 2048, 128), "hay": (0, 512, 2048, 384), "flat": (0, 896, 2048, 384),
         "rope": (0, 1280, 2048, 64), "baleEnd": (0, 1344, 512, 512)}
for _i, _n in enumerate(("kernel", "husk", "burlap", "hat", "check", "denim")):
    PROPS[_n] = (512 + _i * 256, 1344, 256, 256)
for _i, _n in enumerate(("feather", "iron", "patch", "checkBlue", "endgrain", "beak")):
    PROPS[_n] = (512 + _i * 256, 1600, 256, 256)
PROPS["face"] = (0, 1856, 512, 192)

PLANK_ROWS = 4  # planks across the planks strip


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


def blur(img, sigma, wrap=True):
    if not wrap:
        p = int(sigma * 3) + 1
        pad = np.pad(img, ((p, p), (p, p)) + ((0, 0),) * (img.ndim - 2), mode="edge")
        return blur(pad, sigma)[p:-p, p:-p]
    h, w = img.shape[:2]
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.rfftfreq(w)[None, :]
    k = np.exp(-2.0 * (math.pi * sigma) ** 2 * (fx * fx + fy * fy))
    if img.ndim == 2:
        return np.fft.irfft2(np.fft.rfft2(img) * k, s=(h, w)).astype(np.float32)
    return np.stack([blur(img[..., i], sigma) for i in range(img.shape[2])], axis=-1)


def normal_map(height, k, wrap_x=True, wrap_y=True):
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 if wrap_x else np.gradient(height, axis=1)
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5 if wrap_y else np.gradient(height, axis=0)
    nx, ny = -dx * k, -dy * k
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + 1.0)
    return np.stack([nx * inv * 0.5 + 0.5, ny * inv * 0.5 + 0.5, inv * 0.5 + 0.5], axis=-1).astype(np.float32)


def C(*v):
    return np.array(v, np.float32)


def mixc(a, b, t):
    return a + (b - a) * t


NOISE = fbm((512, 512), beta=1.6, seed=901, wl_max=64)
NOISE_F = fbm((512, 512), beta=0.8, seed=902, wl_max=10)

# ---------------------------------------------------------------- palette (sRGB)

G_DEEP = C(0.13, 0.22, 0.06)
G_ROOT = C(0.21, 0.34, 0.09)
G_MID = C(0.31, 0.45, 0.12)
G_TIP = C(0.44, 0.56, 0.17)
G_LITE = C(0.55, 0.64, 0.24)
RIB = C(0.66, 0.73, 0.38)
Y_LEAF = C(0.74, 0.66, 0.27)
DRY_A = C(0.78, 0.68, 0.40)
DRY_B = C(0.62, 0.49, 0.25)
DRY_C = C(0.46, 0.34, 0.17)
STALK = C(0.37, 0.47, 0.21)
SHEATH = C(0.45, 0.54, 0.27)
STRAW = C(0.85, 0.74, 0.44)
STRAW_D = C(0.66, 0.53, 0.27)
SOIL = C(0.27, 0.20, 0.13)
DIRT = C(0.585, 0.465, 0.315)
KERNEL = C(0.95, 0.71, 0.15)
WOOD = C(0.47, 0.37, 0.27)


# ---------------------------------------------------------------- stroke painter

class Cv:
    """RGB + coverage + height canvas; strokes are drawn 'over' it, wrapping where asked."""

    def __init__(self, w, h, wrap=(False, False), bg=None, alpha=0.0):
        self.w, self.h, self.wrap = w, h, wrap
        self.rgb = np.zeros((h, w, 3), np.float32)
        if bg is not None:
            self.rgb[:] = bg
        self.a = np.full((h, w), alpha, np.float32)
        self.z = np.zeros((h, w), np.float32)
        self.level = 0.0
        self.clip = None  # x0, y0, x1, y1

    def stroke(self, pts, hw, paint, ao=0.0, ao_reach=1.7, step=0.6):
        pts = np.asarray(pts, np.float32)
        hw = np.broadcast_to(np.asarray(hw, np.float32), (len(pts),))
        wmax = float(hw.max())
        pad = wmax * (ao_reach if ao else 1.0) + 2.0
        x0, x1 = int(math.floor(pts[:, 0].min() - pad)), int(math.ceil(pts[:, 0].max() + pad)) + 1
        y0, y1 = int(math.floor(pts[:, 1].min() - pad)), int(math.ceil(pts[:, 1].max() + pad)) + 1
        cx0, cy0, cx1, cy1 = self.clip or (None, None, None, None)
        if not self.wrap[0]:
            x0, x1 = max(x0, 0), min(x1, self.w)
        if not self.wrap[1]:
            y0, y1 = max(y0, 0), min(y1, self.h)
        if self.clip:
            x0, x1, y0, y1 = max(x0, cx0), min(x1, cx1), max(y0, cy0), min(y1, cy1)
        if x1 <= x0 or y1 <= y0:
            return
        xs, ys = np.arange(x0, x1), np.arange(y0, y1)
        X, Y = np.meshgrid(xs.astype(np.float32) + 0.5, ys.astype(np.float32) + 0.5)
        seg = pts[1:] - pts[:-1]
        ln = np.sqrt((seg * seg).sum(1))
        total = max(float(ln.sum()), 1e-6)
        cum = np.concatenate([[0.0], np.cumsum(ln)])
        best = np.full(X.shape, 1e9, np.float32)
        s = np.zeros(X.shape, np.float32)
        q = np.zeros(X.shape, np.float32)
        wv = np.ones(X.shape, np.float32)
        for i in range(len(pts) - 1):
            if ln[i] < 1e-6:
                continue
            ax, ay = pts[i]
            bx, by = seg[i]
            t = np.clip(((X - ax) * bx + (Y - ay) * by) / (ln[i] * ln[i]), 0.0, 1.0)
            dx, dy = X - (ax + t * bx), Y - (ay + t * by)
            d = np.sqrt(dx * dx + dy * dy)
            w = np.maximum(hw[i] + (hw[i + 1] - hw[i]) * t, 0.35)
            r = d / w
            m = r < best
            if not m.any():
                continue
            side = np.where(bx * (Y - ay) - by * (X - ax) >= 0.0, 1.0, -1.0)
            best = np.where(m, r, best)
            s = np.where(m, (cum[i] + t * ln[i]) / total, s)
            q = np.where(m, side * np.minimum(r, 1.0), q)
            wv = np.where(m, w, wv)
        cov = np.clip((1.0 - best) * wv + 0.5, 0.0, 1.0)
        if cov.max() <= 0.0 and not ao:
            return
        col, hgt = paint(s, q, X, Y)
        ix = np.ix_(ys % self.h, xs % self.w)
        rgb, a, z = self.rgb[ix], self.a[ix], self.z[ix]
        if ao:
            sh = 1.0 - ao * np.clip((ao_reach - best) / (ao_reach - 1.0), 0.0, 1.0) ** 1.5
            rgb = rgb * sh[..., None]
        c3 = cov[..., None]
        self.rgb[ix] = rgb * (1.0 - c3) + col * c3
        self.a[ix] = a + cov * (1.0 - a)
        self.z[ix] = z * (1.0 - cov) + (self.level + hgt) * cov
        self.level += step

    def blob(self, cx, cy, rx, ry, ang, paint, ao=0.0):
        """An ellipse, drawn as a short fat stroke."""
        d = max(rx - ry, 0.01)
        ca, sa = math.cos(ang), math.sin(ang)
        self.stroke([(cx - ca * d, cy - sa * d), (cx + ca * d, cy + sa * d)], ry, paint, ao=ao)


def noise_at(X, Y, field=None, scale=1.0):
    f = NOISE if field is None else field
    return f[(Y * scale).astype(np.int32) % f.shape[0], (X * scale).astype(np.int32) % f.shape[1]]


def leaf_paint(c0, c1, rib=RIB, fold=0.14, veins=7, vein_amt=0.07, edge=0.2, dry_edge=None, spots=0.0, rib_w=0.1, gain=1.0, hk=5.0):
    """Colour and height of a corn blade: s runs root to tip, q across (-1..1)."""

    def paint(s, q, X, Y):
        t = (s ** 1.25)[..., None]
        col = c0 * (1.0 - t) + c1 * t
        aq = np.abs(q)
        sh = (1.0 + fold * q) * (1.0 + vein_amt * np.cos(q * math.pi * veins)) * (1.0 - edge * smooth(0.6, 1.0, aq))
        n = noise_at(X, Y)
        sh = sh * (0.86 + 0.28 * n) * gain
        col = col * sh[..., None]
        if dry_edge is not None:
            k = np.clip(smooth(0.35, 1.0, aq) * 0.7 + smooth(0.55, 1.0, s) * 0.8 + (n - 0.5) * 0.6, 0.0, 1.0) * dry_edge[1]
            col = col + (dry_edge[0] * (0.85 + 0.3 * n[..., None]) - col) * k[..., None]
        if spots > 0.0:
            sp = smooth(0.66, 0.8, noise_at(X, Y, NOISE_F, 0.7)) * spots
            col = col + (DRY_C - col) * sp[..., None]
        m = np.exp(-(q / rib_w) ** 2) * (1.0 - 0.7 * s)
        col = col + (rib * gain - col) * (m * 0.8)[..., None]
        hgt = (1.0 - aq) * hk + m * 2.0 + 0.6 * np.cos(q * math.pi * veins)
        return col, hgt

    return paint


def flat_paint(c0, c1=None, edge=0.3, tex=0.2, hk=3.0, streak=0.0):
    c1 = c0 if c1 is None else c1

    def paint(s, q, X, Y):
        col = c0 + (c1 - c0) * s[..., None]
        sh = (1.0 - edge * np.abs(q) ** 2) * (1.0 - tex * 0.5 + tex * noise_at(X, Y))
        if streak:
            sh = sh * (1.0 + streak * np.cos(q * 9.0 + s * 3.0))
        return col * sh[..., None], (1.0 - q * q) * hk

    return paint


def blade_pts(x, y, ang, length, width, bend=0.0, n=14, wave=0.0, rng=None, base=0.3, tip_pow=1.35):
    """Centreline and half-widths of a blade: starts at (x, y) heading 'ang', curving by 'bend' radians over its length."""
    pts, hw = [], []
    px, py = x, y
    for i in range(n + 1):
        u = i / n
        pts.append((px, py))
        prof = min(1.0, base + (1.0 - base) * u / 0.2) * max(1.0 - u ** tip_pow, 0.0) ** 0.85
        if wave and rng is not None and 0 < i < n:
            prof *= 1.0 + wave * rng.uniform(-1.0, 1.0)
        hw.append(width * 0.5 * prof)
        a = ang + bend * (u + 0.5 / n)
        px += math.cos(a) * length / n
        py += math.sin(a) * length / n
    return pts, hw


def bleed(rgb, a, passes=(2.0, 6.0, 20.0)):
    """Fill the colour under zero coverage from the nearest painted pixels, so mips do not fringe dark."""
    out = rgb.copy()
    cover = (a > 0.5).astype(np.float32)
    known = cover.copy()
    for sg in passes:
        num = blur(out * known[..., None], sg, wrap=True)
        den = blur(known, sg, wrap=True)
        fill = num / np.maximum(den, 1e-4)[..., None]
        m = (known < 0.5) & (den > 0.02)
        out[m] = fill[m]
        known = np.maximum(known, m.astype(np.float32))
    m = known < 0.5
    if m.any() and (~m).any():
        out[m] = out[~m].mean(0)
    return out


def rnd(seed):
    return np.random.default_rng(seed)


# ---------------------------------------------------------------- leaf kinds

def leaf_kind(kind, rng, gain=1.0):
    j = lambda c, k=0.07: c * (1.0 + rng.uniform(-k, k, 3).astype(np.float32))
    if kind == "fresh":
        return leaf_paint(j(G_ROOT), j(G_TIP), gain=gain)
    if kind == "deep":
        return leaf_paint(j(G_DEEP), j(G_MID), gain=gain, rib=RIB * 0.85)
    if kind == "lite":
        return leaf_paint(j(G_MID), j(G_LITE), gain=gain, fold=0.2)
    if kind == "tipdry":
        return leaf_paint(j(G_ROOT), j(G_TIP), dry_edge=(Y_LEAF, 0.85), gain=gain)
    if kind == "yellow":
        return leaf_paint(j(G_LITE), j(Y_LEAF), dry_edge=(DRY_A, 0.6), spots=0.25, gain=gain, rib=C(0.84, 0.8, 0.5))
    if kind == "dry":
        return leaf_paint(j(DRY_A), j(DRY_A) * 1.05, dry_edge=(DRY_B, 0.6), spots=0.4, gain=gain, rib=C(0.9, 0.83, 0.58), vein_amt=0.11)
    if kind == "brown":
        return leaf_paint(j(DRY_B), j(DRY_A) * 0.9, dry_edge=(DRY_C, 0.8), spots=0.5, gain=gain, rib=C(0.76, 0.66, 0.42), vein_amt=0.12)
    raise KeyError(kind)


def stalk_paint(c_stalk, c_sheath, node_px, phase, gain=1.0, horizontal=False):
    """A stalk running along the stroke: round shading, fibres, node rings every node_px with a pale leaf sheath below each."""

    def paint(s, q, X, Y):
        along = X if horizontal else Y
        u = ((along + phase) % node_px) / node_px
        ring = np.exp(-((u - 0.5) / 0.014) ** 2)
        sheath = smooth(0.5, 0.53, u) * (1.0 - smooth(0.62, 1.0, u))
        col = c_stalk + (c_sheath - c_stalk) * (sheath * 0.45)[..., None]
        col = col + (C(0.3, 0.33, 0.15) - col) * (ring * 0.16)[..., None]
        sh = (1.0 - 0.5 * q * q) * (1.0 + 0.1 * q) * (0.9 + 0.2 * noise_at(X * (1 if horizontal else 6), Y * (6 if horizontal else 1)))
        col = col * (sh * gain)[..., None]
        return col, np.sqrt(np.maximum(1.0 - q * q, 0.0)) * 6.0 + ring * 2.0

    return paint


# ---------------------------------------------------------------- corn core sheet

def make_corn(out, seed=11):
    rng = rnd(seed)
    W, Ht = S, TILE_PX
    n1 = fbm((Ht, W), beta=2.2, seed=seed + 1, wl_max=500)
    cv = Cv(W, Ht, wrap=(True, True), bg=C(0.03, 0.045, 0.02), alpha=1.0)
    cv.rgb *= (0.6 + 0.8 * n1)[..., None]
    node_px = Ht / 5.0
    layers = 4
    for layer in range(layers):
        gain = (0.2, 0.3, 0.42, 0.58)[layer]
        # stalks of this depth
        xs = [(k + rng.uniform(0.15, 0.85)) * W / 9 for k in range(9)]
        stalks = []
        for x in xs:
            amp, k, ph = rng.uniform(3, 12), int(rng.integers(1, 3)), rng.uniform(0, 6.28)
            hw = rng.uniform(9, 15) + layer * 1.2
            pts = [(x + amp * math.sin(2 * math.pi * k * y / Ht + ph), y) for y in np.linspace(-40, Ht + 40, 28)]
            cv.stroke(pts, hw, stalk_paint(STALK * rng.uniform(0.85, 1.1), SHEATH, node_px, rng.uniform(0, node_px), gain=gain), ao=0.4)
            stalks.append((x, amp, k, ph))
        # leaves of this depth, drawn low to high so upper blades overlap lower ones
        n = 120 + 25 * layer
        roots = sorted(((rng.uniform(0, Ht), int(rng.integers(0, len(stalks)))) for _ in range(n)))
        for y, si in roots:
            x, amp, k, ph = stalks[si]
            x = x + amp * math.sin(2 * math.pi * k * y / Ht + ph)
            side = 1 if rng.random() < 0.5 else -1
            up = math.radians(rng.uniform(40, 72))
            ang = math.pi / 2 - side * (math.pi / 2 - up)
            length = rng.uniform(380, 680)
            bend = -side * math.radians(rng.uniform(70, 150))
            width = rng.uniform(34, 52)
            r = rng.random()
            kind = "deep" if r < 0.3 else "fresh" if r < 0.72 else "lite" if r < 0.82 else "tipdry" if r < 0.93 else "yellow"
            pts, hw = blade_pts(x, y, ang, length, width, bend, n=12, wave=0.08, rng=rng)
            cv.stroke(pts, hw, leaf_kind(kind, rng, gain=gain * rng.uniform(0.85, 1.12)), ao=0.42)
    tile, tz = cv.rgb, cv.z
    # contact shade between overlapping layers: darken where the height field is locally low
    low = np.clip((blur(tz, 14.0) - tz) / 40.0, 0.0, 1.0)
    tile = tile * (1.0 - 0.45 * low)[..., None]

    sheet = np.zeros((S, S, 3), np.float32)
    zs = np.zeros((S, S), np.float32)
    sheet[BASE_PX:], zs[BASE_PX:] = tile, tz
    # the foot: what the repeat shows just below its first row, dried out and shaded toward the ground
    base = Cv(W, BASE_PX, wrap=(True, False), alpha=1.0)
    base.rgb[:] = tile[Ht - BASE_PX:]
    base.z[:] = tz[Ht - BASE_PX:]
    base.level = cv.level
    yy = (np.arange(BASE_PX, dtype=np.float32) + 0.5)[:, None] / PPM  # metres above the ground
    dry = (1.0 - smooth(0.3, 1.55, yy)) * (0.55 + 0.6 * fbm((BASE_PX, W), beta=2.0, seed=seed + 5, wl_max=300))
    lum = base.rgb.mean(-1, keepdims=True)
    dried = lum * C(2.3, 1.85, 0.95)
    base.rgb = base.rgb + (dried - base.rgb) * np.clip(dry, 0.0, 0.9)[..., None]
    base.clip = (-10 ** 6, 0, 10 ** 6, BASE_PX - 12)
    for _ in range(150):
        x, y = rng.uniform(0, W), rng.uniform(40, BASE_PX - 60) ** 1.0
        side = 1 if rng.random() < 0.5 else -1
        ang = math.pi / 2 - side * math.radians(rng.uniform(50, 110))
        length = min(rng.uniform(260, 520), 60 + y * 2.2)
        bend = -side * math.radians(rng.uniform(70, 140))
        kind = ("dry", "brown", "yellow", "brown", "dry", "tipdry")[int(rng.integers(0, 6))]
        pts, hw = blade_pts(x, y, ang, length, rng.uniform(32, 48), bend, n=12, wave=0.12, rng=rng)
        base.stroke(pts, hw, leaf_kind(kind, rng, gain=rng.uniform(0.45, 0.8) * (0.55 + 0.45 * min(y / 300.0, 1.0))), ao=0.45)
    shade = 0.3 + 0.7 * smooth(0.0, 0.75, yy) ** 0.8
    base.rgb = base.rgb * shade[..., None]
    dust = (1.0 - smooth(0.0, 0.3, yy)) * 0.5
    base.rgb = base.rgb + (SOIL * 0.75 - base.rgb) * dust[..., None]
    sheet[:BASE_PX], zs[:BASE_PX] = base.rgb, base.z
    save_png(os.path.join(out, "T_MZ_CRN_Corn_BaseColor.png"), sheet)
    zs = blur(zs, 0.8)
    save_png(os.path.join(out, "T_MZ_CRN_Corn_Normal.png"), normal_map(zs, 0.55, wrap_y=False))


# ---------------------------------------------------------------- cut atlas

def cell_view(cv, name, inset=3):
    x, y, w, h = CUT[name]
    cv.clip = (x + inset, y + inset, x + w - inset, y + h - inset)
    return x, y, w, h


def draw_plant_section(cv, rng, x, y, w, h, kinds, dark=1.0, n_leaves=7, stalk=True, dense=False):
    """A length of stalk with its blades arching out both ways, filling a square cell."""
    cx = x + w * 0.5
    if stalk:
        pts = [(cx + rng.uniform(-6, 6), y - 10), (cx + rng.uniform(-8, 8), y + h * 0.5), (cx + rng.uniform(-6, 6), y + h + 10)]
        cv.stroke(pts, 10, stalk_paint(STALK, SHEATH, h / 2.4, rng.uniform(0, 200), gain=dark), ao=0.0)
    for i in range(n_leaves):
        side = 1 if i % 2 == 0 else -1
        ry = y + h * (0.04 + 0.6 * (i + rng.uniform(0.1, 0.9)) / n_leaves)
        up = math.radians(rng.uniform(48, 74))
        ang = math.pi / 2 - side * (math.pi / 2 - up)
        length = rng.uniform(0.75, 1.0) * w * 0.7
        bend = -side * math.radians(rng.uniform(95, 150))
        pts, hw = blade_pts(cx + side * 6, ry, ang, length, rng.uniform(40, 56), bend, n=14, wave=0.1, rng=rng)
        cv.stroke(pts, hw, leaf_kind(kinds[int(rng.integers(0, len(kinds)))], rng, gain=dark * rng.uniform(0.9, 1.1)), ao=0.35)


def make_cut(out, seed=23):
    rng = rnd(seed)
    cv = Cv(S, S)

    # skirt: soil ridge against the wall foot (v = 0), breaking up toward the track, with fallen leaves; tiles along U
    x, y, w, h = CUT["skirt"]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    n_big = fbm((h, w), beta=2.0, seed=seed + 1, wl_max=220, sy=float(w) / h * 0.25)
    n_fine = fbm((h, w), beta=1.2, seed=seed + 2, wl_max=24)
    n_edge = fbm((h, w), beta=1.6, seed=seed + 3, wl_max=90)
    v = yy / h
    soil = SOIL * (0.75 + 0.6 * n_big[..., None]) * (0.8 + 0.4 * n_fine[..., None])
    soil = soil + (DIRT * 0.82 - soil) * (smooth(0.25, 0.95, v) * (0.5 + 0.5 * n_big))[..., None]
    soil = soil * (0.45 + 0.55 * smooth(0.0, 0.35, v))[..., None]  # contact shade under the corn
    cover = smooth(0.0, 0.16, (1.0 - v) * 1.15 - 0.42 * n_edge - 0.25 * n_fine + 0.12)
    cv.rgb[y:y + h, x:x + w] = soil
    cv.a[y:y + h, x:x + w] = cover
    cv.z[y:y + h, x:x + w] = n_fine * 8.0 + n_big * 10.0 + (1.0 - v) * 6.0
    sk = Cv(w, h, wrap=(True, False))
    sk.rgb[:], sk.a[:], sk.z[:] = cv.rgb[y:y + h, x:x + w], cv.a[y:y + h, x:x + w], cv.z[y:y + h, x:x + w]
    sk.level = 20.0
    sk.clip = (-10 ** 6, 3, 10 ** 6, h - 4)
    for _ in range(64):
        px, py = rng.uniform(0, w), rng.uniform(14, h - 30) * rng.uniform(0.5, 1.0)
        ang = rng.uniform(0, 6.28)
        kind = ("dry", "brown", "dry", "yellow", "brown")[int(rng.integers(0, 5))]
        pts, hw = blade_pts(px, py, ang, rng.uniform(70, 170), rng.uniform(20, 34), rng.uniform(-1.2, 1.2), n=10, wave=0.12, rng=rng)
        sk.stroke(pts, hw, leaf_kind(kind, rng, gain=rng.uniform(0.75, 1.0) * (0.6 + 0.4 * min(py / 70.0, 1.0))), ao=0.4)
    for _ in range(170):
        px, py = rng.uniform(0, w), rng.uniform(8, h - 12)
        ang = rng.uniform(0, 6.28)
        ln = rng.uniform(14, 46)
        sk.stroke([(px, py), (px + math.cos(ang) * ln, py + math.sin(ang) * ln)], rng.uniform(1.2, 2.2),
                  flat_paint(STRAW * rng.uniform(0.7, 1.0)), ao=0.25)
    cv.rgb[y:y + h, x:x + w], cv.a[y:y + h, x:x + w], cv.z[y:y + h, x:x + w] = sk.rgb, sk.a, sk.z

    # blades: root at the left, tip at the right
    kinds = ("fresh", "fresh", "deep", "lite", "tipdry", "yellow", "dry", "brown")
    for i, kind in enumerate(kinds):
        x, y, w, h = cell_view(cv, "leaf%d" % i, inset=4)
        cy = y + h * 0.5
        n = 40
        pts, hw = [], []
        ph, amp = rng.uniform(0, 6.28), rng.uniform(1.5, 4.0)
        for k in range(n + 1):
            u = k / n
            pts.append((x + 8 + u * (w - 16), cy + amp * math.sin(u * 5.0 + ph) * u))
            prof = min(1.0, 0.34 + 0.66 * u / 0.14) * max(1.0 - u ** 1.5, 0.0) ** 0.9
            ripple = 1.0 + 0.07 * math.sin(u * 46.0 + ph * 3.0) + 0.05 * math.sin(u * 23.0 + ph)
            hw.append((h * 0.5 - 9) * prof * (ripple if 0 < k < n else 1.0))
        cv.level = 0.0
        cv.stroke(pts, hw, leaf_kind(kind, rng), ao=0.0)
        if kind == "brown":  # torn: bite pieces out of the margins
            for _ in range(7):
                bx = x + rng.uniform(0.25, 0.9) * w
                side = 1 if rng.random() < 0.5 else -1
                r = rng.uniform(8, 18)
                Y0, Y1, X0, X1 = int(cy - 64), int(cy + 64), int(bx - 40), int(bx + 40)
                gy, gx = np.mgrid[Y0:Y1, X0:X1].astype(np.float32)
                d = np.sqrt(((gx - bx) / 1.8) ** 2 + (gy - (cy + side * (h * 0.5 - 12))) ** 2)
                cv.a[Y0:Y1, X0:X1] *= smooth(r - 1.5, r + 1.5, d)

    # stalk strips (tile along U): green and dried
    for name, cs, csh in (("stalk", STALK, SHEATH), ("stalkDry", C(0.6, 0.55, 0.3), C(0.7, 0.65, 0.4))):
        x, y, w, h = CUT[name]
        cv.clip = (x, y, x + w, y + h)
        st = Cv(w, h)
        st.stroke([(-200, h * 0.5), (w + 200, h * 0.5)], h * 0.5 + 2, stalk_paint(cs, csh, w / 7.0, 60.0, horizontal=True))
        # stain and streak it
        nn = fbm((h, w), beta=1.8, seed=seed + 31 + len(name), wl_max=300, sx=0.15)
        st.rgb *= (0.84 + 0.32 * nn)[..., None]
        cv.rgb[y:y + h, x:x + w], cv.a[y:y + h, x:x + w], cv.z[y:y + h, x:x + w] = st.rgb, 1.0, st.z

    # plant sections: two fresh, one sun-yellowed, one dark undergrowth tangle
    for i in range(4):
        x, y, w, h = cell_view(cv, "big%d" % i, inset=4)
        cv.level = 0.0
        if i < 2:
            draw_plant_section(cv, rng, x, y, w, h, ("fresh", "fresh", "deep", "lite", "tipdry"), n_leaves=9)
        elif i == 2:
            draw_plant_section(cv, rng, x, y, w, h, ("tipdry", "yellow", "fresh", "dry", "lite"), n_leaves=9)
        else:
            for k in range(26):
                px, py = x + rng.uniform(0.12, 0.88) * w, y + rng.uniform(0.02, 0.5) * h
                ang = math.radians(rng.uniform(25, 155))
                bend = rng.uniform(-1.6, 1.6)
                kind = ("deep", "brown", "dry", "deep", "fresh", "brown")[int(rng.integers(0, 6))]
                pts, hw = blade_pts(px, py, ang, rng.uniform(0.3, 0.62) * h, rng.uniform(40, 64), bend, n=12, wave=0.12, rng=rng)
                cv.stroke(pts, hw, leaf_kind(kind, rng, gain=rng.uniform(0.45, 0.8)), ao=0.4)

    # tassels: a spray of thin golden spikes from the bottom centre
    for i in range(2):
        x, y, w, h = cell_view(cv, "tassel%d" % i, inset=3)
        cv.level = 0.0
        cx = x + w * 0.5
        cv.stroke([(cx, y), (cx + rng.uniform(-6, 6), y + h * 0.5)], 6, flat_paint(C(0.6, 0.6, 0.28), C(0.72, 0.64, 0.32)))
        for k in range(13):
            a = math.radians(90 + (k - 6) * rng.uniform(10, 13) + rng.uniform(-5, 5))
            y0 = y + h * rng.uniform(0.1, 0.45)
            ln = h * rng.uniform(0.5, 0.62) * (1.0 - 0.3 * abs(k - 6) / 6)
            bend = -math.copysign(rng.uniform(0.2, 0.8), k - 6 + 0.01)
            pts, hw = blade_pts(cx, y0, a, ln, 12.0, bend, n=8, base=0.8, tip_pow=3.0)
            cv.stroke(pts, hw, flat_paint(C(0.74, 0.62, 0.3) * rng.uniform(0.85, 1.1), C(0.9, 0.8, 0.48), tex=0.5, edge=0.4), ao=0.2)
            # spikelets
            for m in range(2, 8):
                px, py = pts[m]
                cv.blob(px, py, 9.0, 4.5, a + rng.uniform(0.5, 1.2) * (1 if m % 2 else -1), flat_paint(C(0.84, 0.74, 0.42) * rng.uniform(0.85, 1.1)))

    # husk leaves: short pale blades, root at the bottom centre
    for i in range(2):
        x, y, w, h = cell_view(cv, "husk%d" % i, inset=3)
        cv.level = 0.0
        for k in range(3 if i == 0 else 4):
            a = math.radians(90 + (k - (1 if i == 0 else 1.5)) * 26 + rng.uniform(-6, 6))
            c0 = mixc(C(0.56, 0.66, 0.3), DRY_A, 0.25 + 0.6 * i)
            pts, hw = blade_pts(x + w * 0.5, y + 6, a, h * rng.uniform(0.74, 0.9), rng.uniform(62, 84), rng.uniform(-0.5, 0.5), n=12, base=0.55, tip_pow=2.6)
            cv.stroke(pts, hw, leaf_paint(c0 * rng.uniform(0.9, 1.05), mixc(c0, DRY_A, 0.5), rib=C(0.8, 0.8, 0.55), veins=11, vein_amt=0.1, fold=0.1, rib_w=0.05), ao=0.3)

    # cob wrap (opaque): U around, V from stem (bottom) to tip; the husk opens over the top 45 %
    x, y, w, h = CUT["cob"]
    gy, gx = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = gx / w, gy / h
    rows, cols = 16, 14
    ku, kv = (u * cols) % 1.0, (v * rows + 0.5 * np.floor(u * cols)) % 1.0
    bump = np.clip(1.0 - ((ku - 0.5) ** 2 + (kv - 0.5) ** 2) * 4.2, 0.0, 1.0)
    kn = fbm((h, w), beta=1.0, seed=seed + 50, wl_max=30)
    kern = KERNEL * (0.55 + 0.6 * bump[..., None]) * (0.85 + 0.3 * kn[..., None])
    hn = blur(fbm((h, w), beta=2.2, seed=seed + 51, wl_max=200, sy=5.0), 1.5)
    husk = mixc(C(0.5, 0.62, 0.27), C(0.74, 0.76, 0.46), hn[..., None]) * (0.86 + 0.2 * np.cos(u * math.pi * 2 * 24 + hn * 9)[..., None])
    open_v = 0.56 + 0.18 * np.cos(u * math.pi * 2 * 3 + 1.0) + 0.06 * np.cos(u * math.pi * 2 * 7)
    is_husk = 1.0 - smooth(-0.02, 0.02, v - open_v)
    silk = smooth(0.9, 1.0, v)
    col = kern + (husk - kern) * is_husk[..., None]
    col = col * (1.0 - 0.35 * smooth(-0.06, 0.0, v - open_v) * (1.0 - is_husk))[..., None]
    col = col + (C(0.42, 0.22, 0.09) - col) * silk[..., None]
    cv.rgb[y:y + h, x:x + w], cv.a[y:y + h, x:x + w] = col, 1.0
    cv.z[y:y + h, x:x + w] = bump * 7.0 * (1.0 - is_husk) + is_husk * (10.0 + 2.0 * np.cos(u * math.pi * 2 * 24 + hn * 9))

    # bare kernels (opaque, tiles both ways)
    x, y, w, h = CUT["kernel"]
    ku, kv = (u * 12) % 1.0, (v * 12 + 0.5 * np.floor(u * 12)) % 1.0
    bump = np.clip(1.0 - ((ku - 0.5) ** 2 + (kv - 0.5) ** 2) * 4.2, 0.0, 1.0)
    cv.rgb[y:y + h, x:x + w] = KERNEL * (0.5 + 0.65 * bump[..., None]) * (0.85 + 0.3 * kn[..., None])
    cv.a[y:y + h, x:x + w] = 1.0
    cv.z[y:y + h, x:x + w] = bump * 8.0

    # straw tufts: a fan of straws from the bottom centre
    for i in range(2):
        x, y, w, h = cell_view(cv, "tuft%d" % i, inset=3)
        cv.level = 0.0
        for k in range(46):
            a = math.radians(90 + rng.uniform(-62, 62) * (1.0 if i == 0 else 0.7))
            ln = h * rng.uniform(0.45, 0.93)
            pts, hw = blade_pts(x + w * 0.5 + rng.uniform(-22, 22), y + 4, a, ln, rng.uniform(4.5, 8.0), rng.uniform(-0.5, 0.5), n=6, base=0.9, tip_pow=4.0)
            cv.stroke(pts, hw, flat_paint(mixc(STRAW_D, STRAW, rng.uniform(0, 1)) * rng.uniform(0.8, 1.1), STRAW * 1.05, tex=0.3, edge=0.5), ao=0.3)

    # litter decals: fallen leaves, straw scatter, trampled stalks, husks and cobs
    for i in range(4):
        x, y, w, h = cell_view(cv, "litter%d" % i, inset=4)
        cv.level = 0.0
        cx, cy = x + w * 0.5, y + h * 0.5
        if i == 0:
            for k in range(13):
                r, a = rng.uniform(0, 0.32) * w, rng.uniform(0, 6.28)
                kind = ("dry", "brown", "yellow", "dry", "tipdry")[int(rng.integers(0, 5))]
                pts, hw = blade_pts(cx + r * math.cos(a), cy + r * math.sin(a) * 0.85, rng.uniform(0, 6.28), rng.uniform(110, 190), rng.uniform(30, 46), rng.uniform(-1.4, 1.4), n=12, wave=0.12, rng=rng)
                pts = [(min(max(px, x + 28), x + w - 28), min(max(py, y + 28), y + h - 28)) for px, py in pts]
                cv.stroke(pts, hw, leaf_kind(kind, rng, gain=rng.uniform(0.85, 1.05)), ao=0.35)
        elif i == 1:
            for k in range(150):
                r, a = abs(rng.normal(0, 0.2)) * w, rng.uniform(0, 6.28)
                px, py = cx + r * math.cos(a), cy + r * math.sin(a) * 0.85
                ang, ln = rng.uniform(0, 6.28), rng.uniform(26, 90)
                p1 = (min(max(px + math.cos(ang) * ln, x + 10), x + w - 10), min(max(py + math.sin(ang) * ln, y + 10), y + h - 10))
                cv.stroke([(min(max(px, x + 10), x + w - 10), min(max(py, y + 10), y + h - 10)), p1], rng.uniform(1.8, 3.4),
                          flat_paint(mixc(STRAW_D, STRAW, rng.uniform(0, 1)) * rng.uniform(0.85, 1.1)), ao=0.3)
        elif i == 2:
            for k in range(11):  # flattened stalks, roughly one way
                px, py = x + rng.uniform(0.08, 0.3) * w, y + rng.uniform(0.12, 0.88) * h
                ang = rng.uniform(-0.3, 0.3)
                ln = rng.uniform(0.45, 0.62) * w
                dry = rng.random() < 0.5
                cv.stroke([(px, py), (px + math.cos(ang) * ln * 0.5, py + math.sin(ang) * ln * 0.5 + rng.uniform(-8, 8)), (px + math.cos(ang) * ln, py + math.sin(ang) * ln)],
                          rng.uniform(8, 12), stalk_paint(C(0.66, 0.58, 0.32) if dry else STALK, C(0.8, 0.72, 0.46) if dry else SHEATH, 150, rng.uniform(0, 150), horizontal=True), ao=0.35)
                for m in range(3):
                    t = rng.uniform(0.15, 0.85)
                    lx, ly = px + math.cos(ang) * ln * t, py + math.sin(ang) * ln * t
                    kind = ("dry", "tipdry", "fresh", "brown", "yellow")[int(rng.integers(0, 5))]
                    pts, hw = blade_pts(lx, ly, ang + rng.uniform(-0.9, 0.9), rng.uniform(90, 170), rng.uniform(28, 40), rng.uniform(-1.0, 1.0), n=10, wave=0.1, rng=rng)
                    pts = [(min(max(qx, x + 24), x + w - 24), min(max(qy, y + 24), y + h - 24)) for qx, qy in pts]
                    cv.stroke(pts, hw, leaf_kind(kind, rng, gain=rng.uniform(0.8, 1.0)), ao=0.35)
        else:
            for k in range(8):  # husk scraps
                r, a = rng.uniform(0, 0.3) * w, rng.uniform(0, 6.28)
                pts, hw = blade_pts(cx + r * math.cos(a), cy + r * math.sin(a) * 0.8, rng.uniform(0, 6.28), rng.uniform(70, 120), rng.uniform(34, 50), rng.uniform(-0.8, 0.8), n=10, base=0.6, tip_pow=2.6)
                pts = [(min(max(px, x + 26), x + w - 26), min(max(py, y + 26), y + h - 26)) for px, py in pts]
                cv.stroke(pts, hw, leaf_paint(mixc(C(0.6, 0.68, 0.32), DRY_A, rng.uniform(0.2, 1.0)), DRY_A, rib=C(0.85, 0.82, 0.58), veins=11, vein_amt=0.1, rib_w=0.05), ao=0.35)
            for k in range(26):  # loose kernels and bits
                r, a = abs(rng.normal(0, 0.18)) * w, rng.uniform(0, 6.28)
                px, py = min(max(cx + r * math.cos(a), x + 12), x + w - 12), min(max(cy + r * math.sin(a), y + 12), y + h - 12)
                cv.blob(px, py, rng.uniform(4, 6), rng.uniform(3, 4.5), rng.uniform(0, 3.14), flat_paint(KERNEL * rng.uniform(0.8, 1.05), hk=5.0), ao=0.35)

    cv.clip = None
    rgb = bleed(cv.rgb, cv.a)
    save_png(os.path.join(out, "T_MZ_CRN_Corn_Cut_BaseColor.png"), np.concatenate([rgb, cv.a[..., None]], axis=-1))
    z = blur(cv.z * (cv.a > 0.3), 0.7)
    nm = normal_map(z, 0.5)
    flat = (cv.a < 0.3)
    nm[flat] = (0.5, 0.5, 1.0)
    save_png(os.path.join(out, "T_MZ_CRN_Corn_Cut_Normal.png"), nm)


# ---------------------------------------------------------------- dirt track

def make_dirt(out, seed=41):
    rng = rnd(seed)
    n_l = fbm((S, S), beta=2.6, seed=seed + 1, wl_max=1024, wl_min=140)
    n_l2 = fbm((S, S), beta=2.4, seed=seed + 2, wl_max=700, wl_min=90)
    n_m = fbm((S, S), beta=2.0, seed=seed + 3, wl_max=150, wl_min=10)
    n_f = fbm((S, S), beta=1.0, seed=seed + 4, wl_max=12)
    n_g = fbm((S, S), beta=0.3, seed=seed + 5, wl_max=4)
    dusty, damp = C(0.69, 0.57, 0.4), C(0.47, 0.36, 0.24)
    col = DIRT + (dusty - DIRT) * smooth(0.45, 0.8, n_l)[..., None] * 0.55
    col = col + (damp - col) * smooth(0.52, 0.85, n_l2)[..., None] * 0.4
    col = col * (0.9 + 0.12 * (n_m[..., None] - 0.5) * 2 + 0.08 * (n_f[..., None] - 0.5) * 2 + 0.07 * (n_g[..., None] - 0.5) * 2)
    z = n_m * 14.0 + n_f * 4.0 + n_g * 1.5

    # dried-mud cracks: thin, sparse, only in the dusty patches
    n_c = fbm((S, S), beta=2.2, seed=seed + 6, wl_max=260, wl_min=30)
    n_c2 = fbm((S, S), beta=2.2, seed=seed + 7, wl_max=260, wl_min=30)
    crack = np.maximum(1.0 - smooth(0.0, 0.006, np.abs(n_c - 0.5)), 1.0 - smooth(0.0, 0.005, np.abs(n_c2 - 0.47)))
    crack *= smooth(0.5, 0.72, fbm((S, S), beta=2.4, seed=seed + 8, wl_max=600, wl_min=120))
    col = col * (1.0 - 0.3 * crack)[..., None]
    z -= crack * 6.0

    # faint wheel ruts, a pair each way so the tile has no direction; broken up so they never read as a line
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    for axis in (0, 1):
        along, across = (yy, xx) if axis == 0 else (xx, yy)
        brk = fbm((S, S), beta=2.4, seed=seed + 10 + axis, wl_max=900, wl_min=160, sx=1.0 if axis else 3.0, sy=3.0 if axis else 1.0)
        for k, off in enumerate((-0.82, 0.82)):
            ph = rng.uniform(0, 6.28)
            centre = S * 0.5 + off * PPM + 34.0 * np.sin(2 * math.pi * along / S + ph) + 14.0 * np.sin(4 * math.pi * along / S + ph * 2.1)
            d = (across - centre) / 44.0
            m = np.exp(-d * d) * smooth(0.42, 0.66, brk)
            rim = np.exp(-((np.abs(d) - 1.5) / 0.5) ** 2) * smooth(0.42, 0.66, brk)
            tread = 0.5 + 0.5 * np.cos((along + np.abs(across - centre) * 0.8) * 2 * math.pi / 26.0)
            col = col * (1.0 - m * (0.11 + 0.05 * tread))[..., None] * (1.0 + 0.05 * rim)[..., None]
            z = z - m * (5.0 + 2.0 * tread) + rim * 2.0

    cv = Cv(S, S, wrap=(True, True), alpha=1.0)
    cv.rgb, cv.z = col.astype(np.float32), z.astype(np.float32)
    cv.level = 0.0
    stone_cols = (C(0.62, 0.55, 0.45), C(0.52, 0.45, 0.36), C(0.7, 0.63, 0.52), C(0.45, 0.4, 0.34))
    for _ in range(620):  # pebbles
        px, py = rng.uniform(0, S), rng.uniform(0, S)
        r = rng.uniform(2.5, 6.5) * (2.2 if rng.random() < 0.06 else 1.0)
        c = stone_cols[int(rng.integers(0, 4))] * rng.uniform(0.85, 1.1)
        cv.blob(px, py, r * rng.uniform(1.0, 1.5), r, rng.uniform(0, 3.14), flat_paint(c, edge=0.45, tex=0.3, hk=r * 1.2), ao=0.3)
        cv.level = 0.0
    for _ in range(900):  # straw bits
        px, py = rng.uniform(0, S), rng.uniform(0, S)
        ang, ln = rng.uniform(0, 6.28), rng.uniform(14, 62)
        mid = (px + math.cos(ang) * ln * 0.5 + rng.uniform(-3, 3), py + math.sin(ang) * ln * 0.5 + rng.uniform(-3, 3))
        cv.stroke([(px, py), mid, (px + math.cos(ang) * ln, py + math.sin(ang) * ln)], rng.uniform(1.1, 2.3),
                  flat_paint(mixc(STRAW_D, STRAW, rng.uniform(0.2, 1.0)) * rng.uniform(0.82, 1.0), hk=2.5), ao=0.22)
        cv.level = 0.0
    for _ in range(26):  # a few dry leaf scraps trodden into the dirt
        px, py = rng.uniform(0, S), rng.uniform(0, S)
        pts, hw = blade_pts(px, py, rng.uniform(0, 6.28), rng.uniform(50, 110), rng.uniform(14, 24), rng.uniform(-1.2, 1.2), n=8, wave=0.15, rng=rng)
        cv.stroke(pts, hw, leaf_kind("brown" if rng.random() < 0.6 else "dry", rng, gain=rng.uniform(0.8, 0.95)), ao=0.25)
        cv.level = 0.0
    save_png(os.path.join(out, "T_MZ_CRN_Dirt_BaseColor.png"), cv.rgb)
    save_png(os.path.join(out, "T_MZ_CRN_Dirt_Normal.png"), normal_map(blur(cv.z, 0.6), 0.45))


# ---------------------------------------------------------------- props trim sheet

def grain(shape, seed, stretch=14.0, beta=1.6, wl_max=400):
    """Wood / fibre grain running along U."""
    return fbm(shape, beta=beta, seed=seed, wl_max=wl_max, sx=stretch)


def make_props(out, seed=67):
    rng = rnd(seed)
    rgb = np.zeros((S, S, 3), np.float32)
    rgb[:] = WOOD * 0.6
    z = np.zeros((S, S), np.float32)
    metal = np.zeros((S, S), np.float32)
    sm = np.full((S, S), 0.12, np.float32)

    def put(name, col, hgt=None, m=0.0, s=0.12):
        x, y, w, h = PROPS[name]
        rgb[y:y + h, x:x + w] = col
        z[y:y + h, x:x + w] = 0.0 if hgt is None else hgt
        metal[y:y + h, x:x + w] = m
        sm[y:y + h, x:x + w] = s

    def grid(name):
        x, y, w, h = PROPS[name]
        gy, gx = np.mgrid[0:h, 0:w].astype(np.float32)
        return w, h, gx, gy, gx / w, gy / h

    # weathered barn planks, four across, grain along U
    w, h, gx, gy, u, v = grid("planks")
    ph = h // PLANK_ROWS
    col = np.zeros((h, w, 3), np.float32)
    hg = np.zeros((h, w), np.float32)
    tones = (C(0.5, 0.4, 0.29), C(0.44, 0.36, 0.28), C(0.55, 0.45, 0.32), C(0.4, 0.33, 0.26))
    for r in range(PLANK_ROWS):
        g1 = grain((ph, w), seed + 10 + r, stretch=18.0, beta=1.4, wl_max=300)
        g2 = grain((ph, w), seed + 20 + r, stretch=40.0, beta=1.0, wl_max=40)
        gbig = fbm((ph, w), beta=2.2, seed=seed + 30 + r, wl_max=800, wl_min=100)
        t = tones[r] * (0.72 + 0.38 * g1[..., None]) * (0.86 + 0.28 * g2[..., None])
        t = t + (C(0.6, 0.58, 0.54) - t) * (smooth(0.45, 0.9, gbig) * 0.22)[..., None]  # silvered patches
        vv = (np.arange(ph, dtype=np.float32)[:, None] + 0.5) / ph
        edge = 1.0 - smooth(0.0, 0.05, np.minimum(vv, 1.0 - vv))
        t = t * (1.0 - 0.7 * edge)[..., None]
        hh = g1 * 5.0 + g2 * 3.0 - edge * 14.0
        for _ in range(3):  # knots
            kx, ky, kr = rng.uniform(0, w), rng.uniform(0.25, 0.75) * ph, rng.uniform(7, 15)
            lx = (np.arange(w, dtype=np.float32)[None, :] - kx + w * 0.5) % w - w * 0.5
            d = np.sqrt((lx / 1.7) ** 2 + (np.arange(ph, dtype=np.float32)[:, None] - ky) ** 2) / kr
            k = np.exp(-d * d)
            ringk = 0.5 + 0.5 * np.cos(d * 9.0)
            t = t * (1.0 - 0.55 * k * (0.6 + 0.4 * ringk))[..., None]
            hh -= k * 4.0
        col[r * ph:(r + 1) * ph], hg[r * ph:(r + 1) * ph] = t, hh
    put("planks", col, hg, s=0.14)

    # round timber: darker, deeper checks
    w, h, gx, gy, u, v = grid("post")
    g1 = grain((h, w), seed + 41, stretch=22.0, beta=1.5, wl_max=300)
    g2 = grain((h, w), seed + 42, stretch=60.0, beta=0.9, wl_max=30)
    chk = smooth(0.7, 0.8, grain((h, w), seed + 43, stretch=30.0, beta=2.0, wl_max=120))
    col = C(0.4, 0.31, 0.22) * (0.7 + 0.42 * g1[..., None]) * (0.86 + 0.28 * g2[..., None]) * (1.0 - 0.55 * chk[..., None])
    put("post", col, g1 * 5.0 + g2 * 3.0 - chk * 8.0, s=0.12)

    # hay: straw wound along U
    x0, y0, w, h = PROPS["hay"]
    cvh = Cv(w, h, wrap=(True, True), alpha=1.0)
    g1 = grain((h, w), seed + 51, stretch=10.0, beta=1.2, wl_max=120)
    cvh.rgb[:] = STRAW_D * 0.62 * (0.6 + 0.8 * g1[..., None])
    for k in range(3400):
        px, py = rng.uniform(0, w), rng.uniform(0, h)
        ang = rng.normal(0.0, 0.16) + (math.pi if rng.random() < 0.5 else 0.0)
        ln = rng.uniform(40, 190)
        c = mixc(STRAW_D, STRAW, rng.uniform(0.0, 1.0) ** 0.7) * rng.uniform(0.82, 1.12)
        if rng.random() < 0.06:
            c = mixc(c, C(0.5, 0.56, 0.25), 0.6)
        mid = (px + math.cos(ang) * ln * 0.5, py + math.sin(ang) * ln * 0.5 + rng.uniform(-4, 4))
        cvh.stroke([(px, py), mid, (px + math.cos(ang) * ln, py + math.sin(ang) * ln)], rng.uniform(1.3, 3.0), flat_paint(c, hk=3.0, edge=0.45), ao=0.3, step=0.15)
    put("hay", cvh.rgb, cvh.z, s=0.1)

    # flattened corn (crop circles): stalks and blades laid along U; the strip's two edges thin out to bare dirt
    x0, y0, w, h = PROPS["flat"]
    cvf = Cv(w, h, wrap=(True, False), alpha=1.0)
    nb = fbm((h, w), beta=2.0, seed=seed + 61, wl_max=300)
    cvf.rgb[:] = mixc(DRY_B * 0.55, DRY_A * 0.6, nb[..., None])
    items = []
    for k in range(520):
        items.append(("leaf", rng.uniform(0, w), rng.uniform(0, h)))
    for k in range(34):
        items.append(("stalk", rng.uniform(0, w), rng.uniform(18, h - 18)))
    order = rng.permutation(len(items))
    for oi in order:
        kind, px, py = items[oi]
        edge_k = min(py, h - py) / (h * 0.5)  # 0 at the strip's edges
        if kind == "stalk":
            ang = rng.normal(0.0, 0.07)
            ln = rng.uniform(320, 700)
            dry = rng.random() < 0.6
            cvf.stroke([(px, py), (px + math.cos(ang) * ln * 0.5, py + math.sin(ang) * ln * 0.5 + rng.uniform(-6, 6)), (px + math.cos(ang) * ln, py + math.sin(ang) * ln)],
                       rng.uniform(8, 12), stalk_paint(C(0.7, 0.62, 0.36) if dry else C(0.5, 0.56, 0.24), C(0.82, 0.75, 0.5) if dry else SHEATH, 290, rng.uniform(0, 290), horizontal=True, gain=0.95),
                       ao=0.4, step=0.3)
        else:
            ang = rng.normal(0.0, 0.3)
            kinds = ("dry", "dry", "yellow", "tipdry", "brown", "fresh", "lite")
            kd = kinds[int(rng.integers(0, len(kinds)))]
            pts, hw = blade_pts(px, py, ang, rng.uniform(160, 420), rng.uniform(22, 38), rng.uniform(-0.5, 0.5), n=10, wave=0.12, rng=rng)
            cvf.stroke(pts, hw, leaf_kind(kd, rng, gain=rng.uniform(0.72, 1.0) * (0.72 + 0.28 * edge_k)), ao=0.4, step=0.3)
    vv = (np.arange(h, dtype=np.float32)[:, None] + 0.5) / h
    ne = fbm((h, w), beta=1.6, seed=seed + 62, wl_max=120)
    fade = 1.0 - smooth(0.0, 0.2, np.minimum(vv, 1.0 - vv) * 1.6 - 0.2 * ne + 0.03)
    dirt_n = fbm((h, w), beta=1.4, seed=seed + 63, wl_max=60)
    dirt = DIRT * 0.9 * (0.88 + 0.24 * dirt_n[..., None])
    cvf.rgb = cvf.rgb + (dirt - cvf.rgb) * fade[..., None]
    put("flat", cvf.rgb, cvf.z * (1.0 - fade), s=0.1)

    # rope: three-strand twist along U
    w, h, gx, gy, u, v = grid("rope")
    lay = (gx / 26.0 + v * 1.0) % 1.0
    strand = np.sin(lay * math.pi)
    fib = fbm((h, w), beta=0.8, seed=seed + 71, wl_max=8)
    round_ = np.sqrt(np.maximum(1.0 - (2.0 * v - 1.0) ** 2, 0.0))
    col = C(0.74, 0.62, 0.4) * (0.5 + 0.55 * strand[..., None]) * (0.85 + 0.3 * fib[..., None]) * (0.55 + 0.45 * round_[..., None])
    put("rope", col, strand * 8.0 + round_ * 6.0, s=0.1)

    # bale end: straw spiralling round the core
    w, h, gx, gy, u, v = grid("baleEnd")
    dx, dy = gx - w * 0.5, gy - h * 0.5
    r = np.sqrt(dx * dx + dy * dy)
    th = np.arctan2(dy, dx)
    pol = fbm((512, 2048), beta=1.3, seed=seed + 81, wl_max=200, sx=9.0)
    pol2 = fbm((512, 2048), beta=0.8, seed=seed + 82, wl_max=24, sx=5.0)
    ti = ((th / (2 * math.pi) + 0.5) * 2048).astype(np.int32) % 2048
    ri = np.clip(r * 2.0, 0, 511).astype(np.int32)
    spiral = 0.5 + 0.5 * np.cos((r + th / (2 * math.pi) * 22.0) * 2 * math.pi / 22.0)
    col = mixc(STRAW_D * 0.8, STRAW, pol[ri, ti][..., None]) * (0.75 + 0.35 * pol2[ri, ti][..., None]) * (0.82 + 0.22 * spiral[..., None])
    col = col * (0.72 + 0.28 * smooth(0.0, 40.0, r))[..., None] * (1.0 - 0.3 * smooth(225.0, 256.0, r))[..., None]
    put("baleEnd", col, pol[ri, ti] * 8.0 + spiral * 4.0, s=0.1)

    # heap of cobs seen from above (the crate's fill under the modelled cobs)
    x0, y0, w, h = PROPS["kernel"]
    cvk = Cv(w, h, wrap=(True, True), alpha=1.0)
    cvk.rgb[:] = C(0.2, 0.14, 0.06)
    for k in range(60):
        px, py, ang = rng.uniform(0, w), rng.uniform(0, h), rng.uniform(0, 6.28)
        ln = rng.uniform(48, 64)

        def cob(s, q, X, Y, ang=ang):
            a = (X * math.cos(ang) + Y * math.sin(ang)) / 5.5
            b = (-X * math.sin(ang) + Y * math.cos(ang)) / 5.5
            bump = np.clip(1.0 - (((a % 1.0) - 0.5) ** 2 + (((b + 0.5 * np.floor(a)) % 1.0) - 0.5) ** 2) * 4.0, 0.0, 1.0)
            sh = (0.5 + 0.6 * bump) * (1.0 - 0.55 * q * q)
            return KERNEL * sh[..., None], np.sqrt(np.maximum(1.0 - q * q, 0.0)) * 12.0 + bump * 3.0

        pts, hw = blade_pts(px, py, ang, ln, 26.0, 0.0, n=6, base=0.7, tip_pow=3.0)
        cvk.stroke(pts, hw, cob, ao=0.5, step=0.4)
    put("kernel", cvk.rgb, cvk.z, s=0.35)

    # husk: pale fibres along V
    w, h, gx, gy, u, v = grid("husk")
    hn = blur(fbm((h, w), beta=2.0, seed=seed + 91, wl_max=128, sy=6.0), 1.0)
    col = mixc(C(0.56, 0.64, 0.3), C(0.82, 0.78, 0.5), hn[..., None]) * (0.86 + 0.16 * np.cos(u * math.pi * 2 * 20 + hn * 8)[..., None])
    put("husk", col, hn * 6.0 + 2.0 * np.cos(u * math.pi * 2 * 20 + hn * 8), s=0.15)

    def weave(w, h, gx, gy, pitch, seed2, contrast=0.35):
        a = np.sin(gx * math.pi / pitch) * np.sin(gy * math.pi / pitch)
        over = np.where(((np.floor(gx / pitch) + np.floor(gy / pitch)) % 2) > 0, 1.0, -1.0)
        t = np.abs(a) * over
        n = fbm((h, w), beta=1.0, seed=seed2, wl_max=16)
        return (1.0 - contrast * 0.5 + contrast * 0.5 * t) * (0.86 + 0.28 * n), t * 3.0 + n * 2.0

    # burlap sack
    w, h, gx, gy, u, v = grid("burlap")
    wv, hz = weave(w, h, gx, gy, 5.0, seed + 101, 0.5)
    stain = fbm((h, w), beta=2.2, seed=seed + 102, wl_max=256, wl_min=30)
    put("burlap", C(0.68, 0.56, 0.37) * wv[..., None] * (0.82 + 0.3 * stain[..., None]), hz, s=0.06)

    # straw hat: plaited rows along U
    w, h, gx, gy, u, v = grid("hat")
    row = (gy / 16.0) % 1.0
    plait = np.abs(np.sin((gx + np.floor(gy / 16.0) * 8.0) * math.pi / 16.0 + row * math.pi))
    n = fbm((h, w), beta=1.0, seed=seed + 111, wl_max=20)
    col = mixc(STRAW_D, STRAW * 1.05, (0.35 + 0.65 * plait)[..., None]) * (1.0 - 0.4 * (1.0 - smooth(0.0, 0.12, np.minimum(row, 1.0 - row))))[..., None] * (0.86 + 0.28 * n[..., None])
    put("hat", col, plait * 5.0 + np.sin(row * math.pi) * 5.0, s=0.12)

    def check(base_a, base_b, sq, seed2):
        w, h, gx, gy, u, v = grid("check")
        a = (np.floor(gx / sq) % 2)
        b = (np.floor(gy / sq) % 2)
        t = (a + b) * 0.5  # 0 light, 0.5 mid, 1 dark
        wv, hz = weave(w, h, gx, gy, 2.0, seed2, 0.25)
        fade = fbm((h, w), beta=2.2, seed=seed2 + 1, wl_max=256, wl_min=30)
        col = mixc(base_a, base_b, t[..., None]) * wv[..., None] * (0.8 + 0.3 * fade[..., None])
        return col, hz

    col, hz = check(C(0.86, 0.8, 0.7), C(0.6, 0.11, 0.09), 32.0, seed + 121)
    put("check", col, hz, s=0.08)
    col, hz = check(C(0.84, 0.84, 0.8), C(0.16, 0.3, 0.55), 32.0, seed + 125)
    put("checkBlue", col, hz, s=0.08)

    # denim: twill
    w, h, gx, gy, u, v = grid("denim")
    tw = 0.5 + 0.5 * np.sin((gx + gy) * math.pi / 2.5)
    n = fbm((h, w), beta=1.2, seed=seed + 131, wl_max=24)
    wear = fbm((h, w), beta=2.4, seed=seed + 132, wl_max=256, wl_min=40)
    col = C(0.17, 0.27, 0.46) * (0.8 + 0.3 * tw[..., None]) * (0.85 + 0.3 * n[..., None])
    col = col + (C(0.42, 0.52, 0.68) - col) * (smooth(0.5, 0.95, wear) * 0.28)[..., None]
    put("denim", col, tw * 2.0 + n * 2.0, s=0.08)

    # crow feathers: overlapping vanes, shafts catching a blue sheen; V runs along the feathers
    x0, y0, w, h = PROPS["feather"]
    cvr = Cv(w, h, wrap=(True, True), alpha=1.0)
    cvr.rgb[:] = C(0.035, 0.037, 0.05)
    for row in range(9):
        for k in range(7):
            px = (k + 0.5 * (row % 2) + rng.uniform(-0.1, 0.1)) * w / 7
            py = h - row * h / 8.0 + rng.uniform(-4, 4)

            def vane(s, q, X, Y):
                barb = 0.5 + 0.5 * np.cos((np.abs(q) * 14.0 + s * 30.0))
                sheen = np.exp(-(q / 0.12) ** 2)
                base = C(0.045, 0.048, 0.066) * (0.75 + 0.5 * barb[..., None]) * (1.0 - 0.4 * np.abs(q)[..., None])
                colv = base + (C(0.2, 0.24, 0.38) - base) * (sheen * 0.55)[..., None]
                colv = colv + (C(0.11, 0.1, 0.2) - colv) * (smooth(0.5, 1.0, s) * 0.3)[..., None]
                return colv, (1.0 - np.abs(q)) * 4.0 + sheen * 2.0

            pts, hw = blade_pts(px, py, -math.pi / 2 + rng.uniform(-0.08, 0.08), h / 8.0 * 2.3, w / 7 * 1.25, 0.0, n=8, base=0.5, tip_pow=3.5)
            cvr.stroke(pts, hw, vane, ao=0.5, step=1.0)
    put("feather", cvr.rgb, cvr.z, s=0.62)

    # wrought iron
    w, h, gx, gy, u, v = grid("iron")
    n = fbm((h, w), beta=1.6, seed=seed + 141, wl_max=64)
    rust = smooth(0.62, 0.8, fbm((h, w), beta=2.0, seed=seed + 142, wl_max=120))
    col = C(0.115, 0.115, 0.125) * (0.8 + 0.4 * n[..., None])
    col = col + (C(0.33, 0.17, 0.09) - col) * (rust * 0.6)[..., None]
    x, y, ww, hh = PROPS["iron"]
    put("iron", col, n * 4.0, m=0.0, s=0.4)
    metal[y:y + hh, x:x + ww] = 0.85 * (1.0 - rust * 0.8)
    sm[y:y + hh, x:x + ww] = 0.45 * (1.0 - rust * 0.6)

    # a sewn-on patch: ochre cloth with a stitched hem
    w, h, gx, gy, u, v = grid("patch")
    wv, hz = weave(w, h, gx, gy, 3.0, seed + 151, 0.35)
    col = C(0.62, 0.42, 0.18) * wv[..., None] * (0.82 + 0.3 * fbm((h, w), beta=2.2, seed=seed + 152, wl_max=200)[..., None])
    e = np.minimum(np.minimum(gx, w - gx), np.minimum(gy, h - gy))
    hem = np.exp(-((e - 20.0) / 3.5) ** 2)
    along = np.where(np.minimum(gx, w - gx) < np.minimum(gy, h - gy), gy, gx)
    dash = (np.floor(along / 14.0) % 2)
    col = col + (C(0.9, 0.86, 0.74) - col) * (hem * dash)[..., None]
    col = col * (1.0 - 0.45 * smooth(8.0, 0.0, e))[..., None]
    put("patch", col, hz + hem * dash * 4.0, s=0.08)

    # end grain
    w, h, gx, gy, u, v = grid("endgrain")
    dx, dy = gx - w * 0.47, gy - h * 0.53
    r = np.sqrt(dx * dx + dy * dy) + fbm((h, w), beta=2.2, seed=seed + 161, wl_max=128) * 22.0
    rings = 0.5 + 0.5 * np.cos(r * 2 * math.pi / 9.0)
    th = np.arctan2(dy, dx)
    chk = np.exp(-((np.sin(th * 2.5 + 0.7)) / 0.03) ** 2) * smooth(20.0, 110.0, r)
    col = C(0.5, 0.39, 0.27) * (0.72 + 0.34 * rings[..., None]) * (1.0 - 0.5 * chk[..., None]) * (0.9 + 0.2 * fbm((h, w), beta=1.0, seed=seed + 162, wl_max=10)[..., None])
    put("endgrain", col, rings * 3.0 - chk * 6.0, s=0.1)

    # beak and claws: dark horn, lighter toward V = 1
    w, h, gx, gy, u, v = grid("beak")
    n = fbm((h, w), beta=1.6, seed=seed + 171, wl_max=64)
    col = mixc(C(0.07, 0.07, 0.075), C(0.2, 0.19, 0.18), v[..., None]) * (0.85 + 0.3 * n[..., None])
    put("beak", col, n * 2.0, s=0.55)

    # the scarecrow's face on burlap: U round the head (the face sits in the middle), V up
    w, h, gx, gy, u, v = grid("face")
    wv, hz = weave(w, h, gx, gy, 5.0, seed + 181, 0.5)
    stain = fbm((h, w), beta=2.2, seed=seed + 182, wl_max=256, wl_min=30)
    col = C(0.7, 0.58, 0.38) * wv[..., None] * (0.82 + 0.3 * stain[..., None])
    cvx = Cv(w, h, alpha=1.0)
    cvx.rgb, cvx.z = col.astype(np.float32), hz.astype(np.float32)
    dark = flat_paint(C(0.07, 0.06, 0.05), hk=4.0, tex=0.1)
    thread = flat_paint(C(0.16, 0.11, 0.08), hk=3.0, tex=0.1)
    for sx in (-1, 1):  # button eyes with a cross stitch
        ex, ey = w * 0.5 + sx * 48, h * 0.62
        cvx.blob(ex, ey, 19, 19, 0.0, flat_paint(C(0.09, 0.08, 0.08), C(0.09, 0.08, 0.08), edge=0.5, hk=8.0), ao=0.4)
        cvx.stroke([(ex - 8, ey - 8), (ex + 8, ey + 8)], 2.2, flat_paint(C(0.75, 0.7, 0.58)))
        cvx.stroke([(ex - 8, ey + 8), (ex + 8, ey - 8)], 2.2, flat_paint(C(0.75, 0.7, 0.58)))
    mx = [w * 0.5 + (k - 5) * 13 for k in range(11)]
    my = [h * 0.26 + 16 * ((k - 5) / 5.0) ** 2 for k in range(11)]
    cvx.stroke(list(zip(mx, my)), 2.6, thread, ao=0.2)
    for k in range(1, 10):
        cvx.stroke([(mx[k], my[k] - 9), (mx[k] + 2, my[k] + 9)], 2.0, thread)
    cvx.stroke([(w * 0.5 - 11, h * 0.4), (w * 0.5, h * 0.5), (w * 0.5 + 11, h * 0.4), (w * 0.5 - 11, h * 0.4)], 2.4, dark)
    # a sewn seam down the back of the head (U = 0 / 1)
    for k in range(9):
        yk = 14 + k * 20
        cvx.stroke([(2, yk), (14, yk + 8)], 2.0, thread)
        cvx.stroke([(w - 14, yk), (w - 2, yk + 8)], 2.0, thread)
    put("face", cvx.rgb, cvx.z, s=0.06)

    save_png(os.path.join(out, "T_MZ_CRN_Props_BaseColor.png"), rgb)
    save_png(os.path.join(out, "T_MZ_CRN_Props_Normal.png"), normal_map(blur(z, 0.6), 0.5))
    ms = np.zeros((S, S, 4), np.float32)
    ms[..., 0] = metal
    ms[..., 3] = sm
    save_png(os.path.join(out, "T_MZ_CRN_Props_MS.png"), ms)


# ---------------------------------------------------------------- exit glow

def make_glow(out, seed=83):
    n = 1024
    gy, gx = np.mgrid[0:n, 0:n].astype(np.float32)
    u, v = (gx + 0.5) / n, (gy + 0.5) / n
    e = np.minimum(np.minimum(u, 1.0 - u), np.minimum(v, 1.0 - v))
    lum = 0.42 + 0.2 * smooth(0.0, 0.5, e)
    lum = lum + 0.5 * np.exp(-((e - 0.06) / 0.012) ** 2)  # a bright line just inside the frame
    # three chevrons pointing +V (out of the maze)
    for k in range(3):
        c = 0.3 + k * 0.17
        d = np.abs((v - c) + np.abs(u - 0.5) * 0.62)
        lum = lum + 0.55 * (1.0 - smooth(0.02, 0.034, d)) * (1.0 - smooth(0.24, 0.26, np.abs(u - 0.5)))
    nz = fbm((n, n), beta=2.0, seed=seed, wl_max=300, wl_min=20)
    lum = np.clip(lum * (0.9 + 0.2 * nz), 0.0, 1.0)
    col = np.stack([0.55 + 0.45 * lum ** 2, np.ones_like(lum), 0.6 + 0.4 * lum ** 2], axis=-1) * lum[..., None]
    save_png(os.path.join(out, "T_MZ_CRN_Exit_Glow_BaseColor.png"), col)


MAKERS = {"Corn": make_corn, "Corn_Cut": make_cut, "Dirt": make_dirt, "Props": make_props, "Exit_Glow": make_glow}
FILES = {"Corn": ["BaseColor", "Normal"], "Corn_Cut": ["BaseColor", "Normal"], "Dirt": ["BaseColor", "Normal"],
         "Props": ["BaseColor", "Normal", "MS"], "Exit_Glow": ["BaseColor"]}


def build(out, names=None, force=False):
    os.makedirs(out, exist_ok=True)
    for name in names or MAKERS:
        paths = [os.path.join(out, "T_MZ_CRN_%s_%s.png" % (name, m)) for m in FILES[name]]
        if not force and all(os.path.exists(p) for p in paths):
            continue
        print("texture", name, flush=True)
        MAKERS[name](out)


if __name__ == "__main__":
    build(sys.argv[1], sys.argv[2:] or None, force=True)
