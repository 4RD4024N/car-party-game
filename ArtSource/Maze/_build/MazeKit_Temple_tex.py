# Procedural texture sets for the Labyrinth temple kit (TPL). Imported by MazeKit_Temple.py; numpy only.
# Every sheet is built from a height field in metres: the normal map, the baked occlusion and the wear all come from it.
# Image rows run bottom to top (row 0 is v = 0).
import math, os, struct, zlib
import numpy as np

F32 = np.float32
M = 7.0            # metres across the wall and floor sheets
COURSE = 0.875     # ashlar course height


# ----------------------------------------------------------------------------- basics
def srgb_to_lin(c):
    c = np.asarray(c, dtype=F32)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4).astype(F32)


def lin_to_srgb(c):
    c = np.clip(c, 0.0, 1.0)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055).astype(F32)


def rgb8(r, g, b):
    return srgb_to_lin(np.array([r, g, b], dtype=F32) / 255.0)


def smooth(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def write_png(path, img):
    """img: H x W x (3|4) floats 0..1 in file space, row 0 at the bottom."""
    a = np.clip(img[::-1] * 255.0 + 0.5, 0, 255).astype(np.uint8)
    h, w, c = a.shape
    raw = np.empty((h, w * c + 1), dtype=np.uint8)
    raw[:, 0] = 0
    raw[:, 1:] = a.reshape(h, w * c)

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6 if c == 4 else 2, 0, 0, 0)))
        f.write(chunk(b"IDAT", zlib.compress(raw.tobytes(), 6)))
        f.write(chunk(b"IEND", b""))


def noise(h, w, seed, lam_max, lam_min, size_m, beta=2.0, stretch=(1.0, 1.0)):
    """Periodic spectral noise, zero mean and unit deviation. Wavelengths in metres; size_m is the sheet's width."""
    rng = np.random.default_rng(seed)
    ppm = w / size_m
    fy = np.fft.fftfreq(h)[:, None] * ppm * stretch[0]      # cycles per metre
    fx = np.fft.rfftfreq(w)[None, :] * ppm * stretch[1]
    f = np.sqrt(fy * fy + fx * fx)
    f[0, 0] = 1.0
    amp = f ** (-beta / 2.0)
    amp[(f < 1.0 / lam_max) | (f > 1.0 / lam_min)] = 0.0
    amp[0, 0] = 0.0
    spec = amp * np.exp(1j * rng.random(f.shape) * 2 * np.pi)
    n = np.fft.irfft2(spec, s=(h, w))
    return (n / (n.std() + 1e-9)).astype(F32)


def blur(a, sigma):
    h, w = a.shape
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.rfftfreq(w)[None, :]
    g = np.exp(-2 * np.pi ** 2 * sigma ** 2 * (fx * fx + fy * fy))
    return np.fft.irfft2(np.fft.rfft2(a) * g, s=(h, w)).astype(F32)


def normal_map(h, ppm, k=1.0):
    """OpenGL tangent normals from a height field in metres (periodic)."""
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * ppm * k
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * ppm * k
    inv = 1.0 / np.sqrt(dx * dx + dy * dy + 1.0)
    return np.stack([-dx * inv * 0.5 + 0.5, -dy * inv * 0.5 + 0.5, inv * 0.5 + 0.5], axis=2).astype(F32), dy * inv


def cavity(h, ppm, radii=(0.012, 0.045, 0.16), gains=(26.0, 13.0, 5.0)):
    """Occlusion (0..1, 1 = open) and convexity (0..1) from the height field."""
    occ = np.zeros_like(h)
    cvx = np.zeros_like(h)
    for r, g in zip(radii, gains):
        b = blur(h, r * ppm)
        occ += np.clip((b - h) * g / (r * 10), 0, 1) / len(radii)
        cvx += np.clip((h - b) * g / (r * 10), 0, 1) / len(radii)
    return 1.0 - np.clip(occ * 1.6, 0, 1), np.clip(cvx * 1.6, 0, 1)


# ----------------------------------------------------------------------------- 2D shapes (metres)
class Canvas:
    """A height field over a rectangle in metres. Shapes are layered: a new shape covers what is under it and cuts a shadow line round itself."""

    def __init__(self, w_m, h_m, ppm, x0=0.0, y0=0.0):
        self.ppm = ppm
        self.W = int(round(w_m * ppm))
        self.H = int(round(h_m * ppm))
        self.w_m, self.h_m = w_m, h_m
        self.X = ((np.arange(self.W, dtype=F32) + 0.5) / ppm + x0)[None, :]
        self.Y = ((np.arange(self.H, dtype=F32) + 0.5) / ppm + y0)[:, None]
        self.x0, self.y0 = x0, y0
        self.h = np.zeros((self.H, self.W), dtype=F32)
        self.paint = np.zeros((self.H, self.W), dtype=np.int16)      # pigment index per pixel, 0 = bare stone

    def win(self, xa, xb, ya, yb, pad=0.03):
        ia = max(0, int((xa - pad - self.x0) * self.ppm))
        ib = min(self.W, int(math.ceil((xb + pad - self.x0) * self.ppm)))
        ja = max(0, int((ya - pad - self.y0) * self.ppm))
        jb = min(self.H, int(math.ceil((yb + pad - self.y0) * self.ppm)))
        return slice(ja, jb), slice(ia, ib)

    def put(self, sl, sdf, top, r=0.012, base=None, groove=0.006, gw=0.008, paint=0, flat=False):
        """Raise the shape (sdf < 0) to `top` with a rounded shoulder of radius r; outside it, cut a line `groove` deep and gw wide."""
        hh = self.h[sl]
        inside = sdf < 0
        t = np.clip(-sdf / r, 0, 1)
        prof = t if flat else np.sqrt(np.clip(1 - (1 - t) ** 2, 0, 1))
        lo = (top - r * 0.9) if base is None else base
        new = lo + (top - lo) * prof
        hh[...] = np.where(inside, new, hh)
        if groove > 0:
            g = (sdf >= 0) & (sdf < gw)
            hh[...] = np.where(g, np.minimum(hh, lo - groove * (1 - sdf / gw)), hh)
        if paint:
            self.paint[sl] = np.where(inside, paint, self.paint[sl])

    def grid(self, sl):
        return self.X[:, sl[1]], self.Y[sl[0], :]


def sd_circle(X, Y, cx, cy, r):
    return np.hypot(X - cx, Y - cy) - r


def sd_box(X, Y, cx, cy, hx, hy, round_=0.0):
    qx = np.abs(X - cx) - hx + round_
    qy = np.abs(Y - cy) - hy + round_
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - round_


def sd_seg(X, Y, ax, ay, bx, by):
    px, py = X - ax, Y - ay
    bax, bay = bx - ax, by - ay
    t = np.clip((px * bax + py * bay) / (bax * bax + bay * bay + 1e-12), 0, 1)
    return np.hypot(px - bax * t, py - bay * t)


def sd_lens(X, Y, x0, y0, x1, y1, width):
    L = math.hypot(x1 - x0, y1 - y0)
    ux, uy = (x1 - x0) / L, (y1 - y0) / L
    s = (X - x0) * ux + (Y - y0) * uy - L / 2
    t = -(X - x0) * uy + (Y - y0) * ux
    hw, a = width / 2, L / 2
    R = (a * a + hw * hw) / (2 * hw)
    d = R - hw
    return np.maximum(np.hypot(s, t - d) - R, np.hypot(s, t + d) - R)


def lotus(cv, cx, base, height, petals=7, spread=62.0, paint=(0, 0, 0), top=0.02, stem=True):
    """Open lotus: a fan of petals over a calyx. paint: (outer petals, inner petals, calyx)."""
    sl = cv.win(cx - height * 0.62, cx + height * 0.62, base, base + height)
    X, Y = cv.grid(sl)
    cy = base + height * 0.30
    if stem:
        cv.put(sl, sd_seg(X, Y, cx, base, cx, cy) - 0.022, top * 0.7, r=0.012, paint=paint[2])
    order = sorted(range(petals), key=lambda i: -abs(i - (petals - 1) / 2))
    for i in order:
        f = (i - (petals - 1) / 2) / ((petals - 1) / 2)
        th = math.radians(spread * f)
        ln = (height - (cy - base)) * (0.74 + 0.26 * math.cos(th * 1.25))
        ex, ey = cx + ln * math.sin(th), cy + ln * math.cos(th)
        sd = sd_lens(X, Y, cx, cy - 0.01, ex, ey, ln * 0.27)
        lvl = top * (0.72 + 0.28 * (1 - abs(f)))
        cv.put(sl, sd, lvl, r=0.016, paint=paint[0] if (i % 2 == 0) else paint[1])
    # calyx: two sepals and a cup
    for s in (-1, 1):
        sd = sd_lens(X, Y, cx, cy - 0.03, cx + s * height * 0.2, cy + height * 0.2, height * 0.09)
        cv.put(sl, sd, top * 1.05, r=0.012, paint=paint[2])
    cv.put(sl, sd_circle(X, Y, cx, cy - 0.01, height * 0.075), top * 1.15, r=0.02, paint=paint[2])


def bud(cv, cx, base, height, paint=(0, 0), top=0.018):
    sl = cv.win(cx - height * 0.25, cx + height * 0.25, base, base + height)
    X, Y = cv.grid(sl)
    cy = base + height * 0.42
    cv.put(sl, sd_seg(X, Y, cx, base, cx, cy) - 0.018, top * 0.7, r=0.01, paint=paint[1])
    cv.put(sl, sd_lens(X, Y, cx, cy, cx, base + height, height * 0.2), top, r=0.018, paint=paint[0])
    for s in (-1, 1):
        cv.put(sl, sd_lens(X, Y, cx, cy - 0.02, cx + s * height * 0.09, cy + height * 0.26, height * 0.07), top * 1.1, r=0.01, paint=paint[1])


def papyrus(cv, cx, base, height, paint=(0, 0), top=0.02):
    """Papyrus umbel: a ribbed fan on a tall stem."""
    r = height * 0.36
    cy = base + height - r
    sl = cv.win(cx - r * 1.05, cx + r * 1.05, base, base + height)
    X, Y = cv.grid(sl)
    cv.put(sl, sd_seg(X, Y, cx, base, cx, cy) - 0.02, top * 0.7, r=0.012, paint=paint[1])
    dx, dy = X - cx, Y - cy
    dist = np.hypot(dx, dy)
    ang = np.arctan2(dx, dy)
    lim = math.radians(58)
    sd = np.maximum(dist - r, (np.abs(ang) - lim) * np.maximum(dist, 1e-4))
    cv.put(sl, sd, top, r=0.018, paint=paint[0])
    ribs = np.abs(((ang / lim) * 4.5 + 0.5) % 1.0 - 0.5) * 2          # 0 at a rib line
    hh = cv.h[sl]
    hh[...] = np.where((sd < -0.012) & (dist > r * 0.22), hh - 0.006 * (1 - smooth(ribs * 3.0)), hh)
    cv.put(sl, sd_circle(X, Y, cx, cy + 0.01, r * 0.2), top * 1.15, r=0.018, paint=paint[1])


def sun_disc(cv, cx, cy, r, wing=0.0, paint=(0, 0, 0), top=0.024):
    """Sun disc with a rim; wing > 0 adds a pair of feathered wings reaching cx +- wing."""
    span = max(r * 1.2, wing)
    sl = cv.win(cx - span, cx + span, cy - r * 1.45, cy + r * 1.2)
    X, Y = cv.grid(sl)
    if wing > 0:
        ax = np.abs(X - cx)
        t = np.clip((ax - r * 0.6) / (wing - r * 0.6), 0, 1)
        upper = cy + r * 0.80 - r * 0.16 * t
        scallop = 0.05 * r * np.abs(np.sin((ax - r) / (r * 0.3) * np.pi))
        lower = cy - r * 0.86 + r * 1.22 * t ** 1.5 - scallop
        sd = np.maximum(np.maximum(Y - upper, lower - Y), ax - wing)
        cv.put(sl, sd, top * 0.62, r=0.014, paint=paint[1])
        hh = cv.h[sl]
        feather = np.abs(((ax - r) / (r * 0.3)) % 1.0 - 0.5) * 2
        band = (Y - lower) / np.maximum(upper - lower, 1e-3)
        rows = np.abs((band * 2.0) % 1.0 - 0.5) * 2
        cut = np.maximum(1 - smooth(feather * 3.5), (1 - smooth(rows * 4.0)) * 0.8)
        hh[...] = np.where((sd < -0.012) & (ax > r * 0.9), hh - 0.007 * cut, hh)
        pp = cv.paint[sl]
        stripe = (((ax - r) / (r * 0.3)).astype(np.int32) % 2) == 0
        pp[...] = np.where((sd < 0) & stripe & (paint[2] > 0), paint[2], pp)
    cv.put(sl, sd_circle(X, Y, cx, cy, r), top, r=r * 0.55, base=top * 0.35, paint=paint[0])
    ring = np.abs(np.hypot(X - cx, Y - cy) - r * 0.78) - r * 0.035
    hh = cv.h[sl]
    hh[...] = np.where(ring < 0, hh - 0.004, hh)


def meander(cv, y0, y1, period, x_a=None, x_b=None, top=0.014, thick=0.22, paint=0):
    """Running key: a rail with squared hooks. Periodic over `period` along X."""
    xa = cv.x0 if x_a is None else x_a
    xb = cv.x0 + cv.w_m if x_b is None else x_b
    sl = cv.win(xa, xb, y0, y1, pad=0.0)
    X, Y = cv.grid(sl)
    hgt = y1 - y0
    u = ((X - xa) % period) / period * 6.0
    v = (Y - y0) / hgt * 5.0
    pts = [(0, 0.6), (0, 4.4), (4.2, 4.4), (4.2, 1.6), (2.1, 1.6), (2.1, 3.0)]
    d = np.full(np.broadcast(u, v).shape, 9.0, dtype=F32)
    for off in (-6.0, 0.0, 6.0):
        for (ax, ay), (bx, by) in zip(pts[:-1], pts[1:]):
            d = np.minimum(d, sd_seg(u, v, ax + off, ay, bx + off, by))
        d = np.minimum(d, sd_seg(u, v, off, 0.6, off + 6.0, 0.6))
    scale = min(period / 6.0, hgt / 5.0)
    cv.put(sl, (d - thick * 2.2) * scale, top, r=0.009, groove=0.004, paint=paint)


def zigzag(cv, y0, y1, period, lines=2, x_a=None, x_b=None, top=0.012, paint=0):
    xa = cv.x0 if x_a is None else x_a
    xb = cv.x0 + cv.w_m if x_b is None else x_b
    sl = cv.win(xa, xb, y0, y1, pad=0.0)
    X, Y = cv.grid(sl)
    hgt = y1 - y0
    amp = hgt / (lines + 1.4) * 0.5
    tri = np.abs(((X - xa) / period) % 1.0 - 0.5) * 4 - 1            # -1..1
    slope = 4 * amp / period
    d = np.full(np.broadcast(X, Y).shape, 9.0, dtype=F32)
    for i in range(lines):
        yc = y0 + hgt * (i + 1) / (lines + 1)
        d = np.minimum(d, np.abs(Y - (yc + tri * amp)) / math.sqrt(1 + slope * slope))
    cv.put(sl, d - hgt / (lines + 1) * 0.2, top, r=0.008, groove=0.003, paint=paint)


def squares(cv, y0, y1, period, fill=0.62, x_a=None, x_b=None, top=0.012, paint=0):
    xa = cv.x0 if x_a is None else x_a
    xb = cv.x0 + cv.w_m if x_b is None else x_b
    sl = cv.win(xa, xb, y0, y1, pad=0.0)
    X, Y = cv.grid(sl)
    u = ((X - xa) % period) - period / 2
    sd = sd_box(u, Y, 0.0, (y0 + y1) / 2, period * fill / 2, (y1 - y0) * 0.36, round_=0.006)
    cv.put(sl, sd, top, r=0.008, groove=0.003, paint=paint)


def bar(cv, xa, xb, ya, yb, top, r=0.012, paint=0, groove=0.004):
    sl = cv.win(xa, xb, ya, yb)
    X, Y = cv.grid(sl)
    cv.put(sl, sd_box(X, Y, (xa + xb) / 2, (ya + yb) / 2, (xb - xa) / 2, (yb - ya) / 2), top, r=r, paint=paint, groove=groove)


# ----------------------------------------------------------------------------- stone shading
STONE = [rgb8(196, 170, 134), rgb8(184, 150, 116), rgb8(212, 192, 160), rgb8(168, 142, 112), rgb8(192, 162, 130)]
SAND = rgb8(224, 204, 166)
DIRT = rgb8(92, 68, 48)
PIGMENT = {1: rgb8(190, 146, 70),     # ochre
           2: rgb8(46, 74, 140),      # lapis
           3: rgb8(146, 68, 46),      # red ochre
           4: rgb8(214, 202, 176),    # chalk white
           5: rgb8(70, 118, 104),     # malachite
           6: rgb8(214, 170, 78)}     # gold ochre


def shade_stone(h, ppm, seed, size_m, tint=None, value=1.0, sand=0.55, paint=None, paint_wear=0.55, k=1.5, grain=1.0,
                base_dark=None, mottle=1.0, sky=0.0, strata=None, ao=1.0):
    """BaseColor (sRGB) and normal map for a sandstone height field (metres).
    tint: per-pixel linear colour, or None for the palette mix. sky: wall faces, the undersides of relief go darker.
    strata: optional bedding field (unit deviation) in place of the sheet's own."""
    H, W = h.shape
    n_big = noise(H, W, seed + 1, 4.0, 0.8, size_m, beta=2.4)
    n_mid = noise(H, W, seed + 2, 0.4, 0.05, size_m, beta=1.8)
    n_str = strata if strata is not None else noise(H, W, seed + 3, 2.5, 0.012, size_m, beta=1.5, stretch=(1.0, 0.05))
    n_fine = noise(H, W, seed + 4, 0.02, 0.003, size_m, beta=0.3)
    pits = noise(H, W, seed + 5, 0.045, 0.008, size_m, beta=0.8)

    # micro relief: bedding, grain, pits
    hm = h + 0.0005 * n_mid * mottle + 0.0007 * n_str * mottle + 0.00012 * n_fine * grain
    pit = np.clip(pits - 2.2, 0, 1.5)
    hm = hm - 0.003 * pit * grain
    nrm, up = normal_map(hm, ppm, k)
    occ, cvx = cavity(h + 0.0008 * n_str * mottle, ppm)

    if tint is None:
        t = smooth(n_big * 0.3 + 0.5)[..., None]
        col = STONE[0] * (1 - t) + STONE[2] * t
    else:
        col = tint.copy()
    col = col * (1.0 + 0.07 * n_big * mottle + 0.02 * n_mid * mottle)[..., None]
    band = (smooth(n_str * 0.45 + 0.25) * 0.34 * mottle)[..., None]
    col = col * (1 - band) + (STONE[1] * 0.86) * band                  # iron-rich bedding streaks
    pale = (smooth(-n_str * 0.5 - 0.3) * 0.2 * mottle)[..., None]
    col = col * (1 - pale) + STONE[2] * pale
    col = col * (1.0 + 0.018 * n_fine * grain - 0.12 * np.clip(pit, 0, 1) * grain)[..., None]

    if paint is not None:
        wear = noise(H, W, seed + 9, 2.0, 0.03, size_m, beta=2.0)
        fleck = noise(H, W, seed + 10, 0.08, 0.006, size_m, beta=0.8)
        keep = smooth((wear * 0.9 + fleck * 0.35 + (0.5 - paint_wear) * 2.4 - cvx * 2.5 + (1 - occ) * 1.5) * 1.6 + 0.5)
        for idx, pc in PIGMENT.items():
            m = ((paint == idx) * keep * 0.9)[..., None]
            if m.max() > 0:
                faded = pc * 0.8 + col * 0.2
                col = col * (1 - m) + faded * m

    # sand settles where the surface faces up and in hollows
    lodge = np.clip(up * 2.2 - 0.25, 0, 1) * 0.8 + np.clip((1 - occ) * 1.4 - 0.3, 0, 1) * 0.45
    lodge = (np.clip(lodge, 0, 1) * sand)[..., None]
    col = col * (1 - lodge) + SAND * lodge
    col = col * (1.0 + 0.22 * cvx - 0.03)[..., None]                    # worn, lighter edges
    shade = (1 - ao) + ao * (0.3 + 0.7 * occ ** 1.25)
    if sky > 0:
        shade = shade * (1.0 - sky * np.clip(-up * 2.0, 0, 0.6))        # undersides of relief
    col = col * shade[..., None] * value
    if base_dark is not None:
        col = col * base_dark[..., None]
    return lin_to_srgb(col), nrm


def flat_alpha(rgb):
    return np.concatenate([rgb, np.ones(rgb.shape[:2] + (1,), dtype=F32)], axis=2)


# ----------------------------------------------------------------------------- MZ_TPL_Stone: tiling ashlar, 8 courses
# Perpend joints (metres, 0.5..6.5) per course. No two courses share a joint, so courses can be stacked in any order.
STONE_ROWS = [[0.5] + [0.5 + 0.2 * k for k in ks] + [6.5] for ks in
              ((7, 15, 23), (11, 21), (9, 19), (13, 24), (6, 14, 22), (10, 20), (12, 18), (8, 17))]


def crack_field(H, W, ppm, paths):
    """Distance (m) to a set of polylines given in metres; windows only."""
    d = np.full((H, W), 9.0, dtype=F32)
    for pts in paths:
        for (ax, ay), (bx, by) in zip(pts[:-1], pts[1:]):
            ia, ib = int(max(0, (min(ax, bx) - 0.04) * ppm)), int(min(W, (max(ax, bx) + 0.04) * ppm + 1))
            ja, jb = int(max(0, (min(ay, by) - 0.04) * ppm)), int(min(H, (max(ay, by) + 0.04) * ppm + 1))
            if ib <= ia or jb <= ja:
                continue
            X = ((np.arange(ia, ib, dtype=F32) + 0.5) / ppm)[None, :]
            Y = ((np.arange(ja, jb, dtype=F32) + 0.5) / ppm)[:, None]
            d[ja:jb, ia:ib] = np.minimum(d[ja:jb, ia:ib], sd_seg(X, Y, ax, ay, bx, by))
    return d


def wander(rng, x, y, ang, length, step=0.07, turn=0.5, box=None):
    pts = [(x, y)]
    n = int(length / step)
    for _ in range(n):
        ang += rng.normal(0, turn)
        x += math.cos(ang) * step
        y += math.sin(ang) * step
        if box and not (box[0] < x < box[1] and box[2] < y < box[3]):
            break
        pts.append((x, y))
    return pts


def tex_stone(N=2048):
    ppm = N / M
    x = (np.arange(N, dtype=F32) + 0.5) / ppm
    rh = N // 8
    d = np.empty((N, N), dtype=F32)
    bid = np.empty((N, N), dtype=np.int32)
    rng = np.random.default_rng(7)
    cracks = []
    for r in range(8):
        P = np.array(STONE_ROWS[r], dtype=F32)
        yy = (np.arange(rh, dtype=F32) + 0.5) / ppm
        dy = np.minimum(yy, COURSE - yy)[:, None]
        dx = np.min(np.abs(((x[:, None] - P[None, :] + 3.5) % 7.0) - 3.5), axis=1)[None, :]
        d[r * rh:(r + 1) * rh] = np.minimum(dy, dx)
        bid[r * rh:(r + 1) * rh] = (r * 8 + (np.searchsorted(P, x) % len(P)))[None, :]
        # hairline cracks in a few blocks
        for a, b in zip(P[:-1], P[1:]):
            if rng.random() < 0.4:
                x0 = rng.uniform(a + 0.2, b - 0.2)
                top = rng.random() < 0.5
                y0 = r * COURSE + (COURSE - 0.02 if top else 0.02)
                cracks.append(wander(rng, x0, y0, (-1 if top else 1) * math.pi / 2 + rng.normal(0, 0.3), rng.uniform(0.3, 0.9),
                                     turn=0.35, box=(a + 0.03, b - 0.03, r * COURSE + 0.015, (r + 1) * COURSE - 0.015)))
    wob = noise(N, N, 11, 0.5, 0.03, M, beta=1.6)
    chip = noise(N, N, 12, 0.3, 0.04, M, beta=1.3)
    d2 = d + 0.006 * wob - 0.06 * np.clip(chip - 1.0, 0, 1.3) * smooth(1 - d / 0.11)
    jh, bev, depth = 0.009, 0.034, 0.03
    t = smooth((d2 - jh) / bev)
    h = -depth * (1 - t)
    joint = d2 < jh
    h = np.where(joint, -depth + 0.007, h)                          # sand fill
    cd = crack_field(N, N, ppm, cracks)
    cw = 0.004 + 0.003 * np.clip(wob, -1, 1)
    h -= 0.006 * (1 - smooth(cd / cw))
    nb = bid.max() + 1
    choice = rng.choice(len(STONE), nb, p=[0.56, 0.08, 0.1, 0.08, 0.18])
    val = rng.uniform(0.94, 1.05, nb)
    tint = np.stack([np.take(np.array([s[c] for s in STONE])[choice] * val, bid) for c in range(3)], axis=2).astype(F32)
    # each block was cut from its own bed: two bedding fields mixed per block
    sa = noise(N, N, 13, 2.5, 0.012, M, beta=1.5, stretch=(1.0, 0.05))
    sb = noise(N, N, 14, 2.5, 0.012, M, beta=1.5, stretch=(1.0, 0.08))
    wa = np.take(rng.uniform(0, 1, nb).astype(F32), bid)
    strata = (sa * wa + sb * (1 - wa)) / np.sqrt(wa * wa + (1 - wa) ** 2)
    yy = (np.arange(N, dtype=F32) + 0.5) / ppm
    zr = (yy % COURSE)[:, None]                                       # height within the course
    streak = noise(N, N, 15, 0.5, 0.02, M, beta=1.6, stretch=(0.12, 1.0))
    drip = smooth(streak * 0.8 - 0.35) * smooth((zr - 0.15) / 0.6) * 0.16
    foot = (1 - smooth(zr / 0.16)) * 0.1 * smooth(streak * 0.5 + 0.6)
    tint = tint * (1 - drip - foot)[..., None]
    base, nrm = shade_stone(h, ppm, 100, M, tint=tint, sky=0.6, strata=strata, value=0.88)
    jm = (smooth(1 - (d2 - jh) / 0.006) * 0.7)[..., None]            # sandy mortar line, in shadow
    base = base * (1 - jm) + lin_to_srgb(SAND * 0.34) * jm
    ck = (1 - smooth(cd / (cw * 0.8)))[..., None] * 0.55
    base = base * (1 - ck)
    return flat_alpha(base), nrm


# ----------------------------------------------------------------------------- MZ_TPL_Floor: 4 x 4 flagstones of 1.75 m
FLOOR_KIND = [0, 0, 1, 0,
              0, 2, 0, 0,
              1, 0, 0, 3,
              0, 0, 2, 0]          # 0 plain, 1 hairline crack, 2 split, 3 broken corner and sand


def tex_floor(N=2048):
    ppm = N / M
    S = 1.75
    x = (np.arange(N, dtype=F32) + 0.5) / ppm
    lx = (x % S)
    dedge = np.minimum(lx, S - lx)
    d = np.minimum(dedge[None, :], dedge[:, None])
    sid = (np.floor(x / S).astype(np.int32)[None, :] + 4 * np.floor(x / S).astype(np.int32)[:, None])
    rng = np.random.default_rng(23)
    fade = smooth((d - 0.004) / 0.03)                                # everything varies less toward the cell line: stones can be shuffled
    wob = noise(N, N, 31, 0.6, 0.04, M, beta=1.7)
    chip = noise(N, N, 32, 0.4, 0.06, M, beta=1.2)
    d2 = d + (0.006 * wob - 0.05 * np.clip(chip - 1.3, 0, 1.2) * smooth(1 - d / 0.1)) * fade
    hair, split = [], []
    sandy = np.zeros((N, N), dtype=F32)
    for s in range(16):
        cx, cy = (s % 4) * S, (s // 4) * S
        k = FLOOR_KIND[s]
        box = (cx + 0.05, cx + S - 0.05, cy + 0.05, cy + S - 0.05)
        if k == 1:
            hair.append(wander(rng, cx + rng.uniform(0.4, 1.3), cy + 0.03, math.pi / 2 + rng.normal(0, 0.3), 1.2, turn=0.3, box=box))
        elif k == 2:
            p = wander(rng, cx + 0.03, cy + rng.uniform(0.5, 1.2), rng.normal(0, 0.25), 2.4, turn=0.22, box=(cx + 0.02, cx + S - 0.02, cy + 0.2, cy + S - 0.2))
            split.append(p)
        elif k == 3:
            a = (cx + S - rng.uniform(0.5, 0.75), cy + S - 0.03)
            b = (cx + S - 0.03, cy + S - rng.uniform(0.45, 0.7))
            mid = ((a[0] + b[0]) / 2 - 0.05, (a[1] + b[1]) / 2 - 0.04)
            split.append([a, mid, b])
            hair.append(wander(rng, mid[0], mid[1], -2.2, 0.8, turn=0.3, box=box))
    hd = crack_field(N, N, ppm, hair)
    sd = crack_field(N, N, ppm, split)
    jh, bev, depth = 0.013, 0.04, 0.02
    t = smooth((d2 - jh) / bev)
    h = -depth * (1 - t)
    h = np.where(d2 < jh, -depth + 0.008, h)
    ts = smooth((sd - 0.006) / 0.018)
    h = np.minimum(h, -0.014 * (1 - ts))
    h -= 0.004 * (1 - smooth(hd / 0.006))
    worn = noise(N, N, 33, 1.6, 0.25, M)
    h += 0.0025 * worn * fade
    val = rng.uniform(0.95, 1.05, 16)
    pal = [rgb8(208, 194, 170), rgb8(200, 186, 162), rgb8(214, 200, 178), rgb8(204, 188, 160)]
    pick = rng.integers(0, len(pal), 16)
    tint = np.stack([np.take(np.array([p[c] for p in pal])[pick] * val, sid) for c in range(3)], axis=2).astype(F32)
    base, nrm = shade_stone(h, ppm, 300, M, tint=tint, sand=0.5, k=1.3, grain=0.7, mottle=0.6)
    # drifted sand: soft, pale, along a couple of stones
    drift = smooth(noise(N, N, 34, 2.5, 0.3, M) * 0.9 - 0.75) * fade
    sand_srgb = lin_to_srgb(SAND * 0.92)
    w = (drift * 0.55)[..., None]
    base = base * (1 - w) + sand_srgb * w
    jm = (smooth(1 - (np.minimum(d2 - jh, sd - 0.006)) / 0.008) * 0.8)[..., None]
    g = noise(N, N, 35, 0.02, 0.004, M, beta=0.3)[..., None]
    base = base * (1 - jm) + (lin_to_srgb(SAND * 0.52) * (1 + 0.03 * g)) * jm
    base = base * (1 - (1 - smooth(hd / 0.004))[..., None] * 0.4)
    return flat_alpha(base), nrm


# ----------------------------------------------------------------------------- MZ_TPL_Carve: friezes, bands, panels (atlas, U period 7 m)
# Regions in metres (u0, v0, u1, v1) of the 7 x 7 sheet
R_FRIEZE = (0.0, 0.0, 7.0, 1.75)
R_BAND = (0.0, 1.75, 7.0, 2.625)
R_PLINTH = (0.0, 2.625, 7.0, 3.5)
R_PANEL = (0.0, 3.5, 3.5, 7.0)
R_MONO = (3.5, 3.5, 5.25, 7.0)
R_TALL = (5.25, 3.5, 6.35, 7.0)
R_SAND = (6.35, 3.5, 7.0, 7.0)
# The frieze strip: borders and the field between them (v inside the strip)
FRIEZE_LO, FRIEZE_HI = 0.30, 1.45


def carve_frieze(ppm):
    cv = Canvas(7.0, 1.75, ppm)
    # borders stand 4 cm proud in the model; here only their own carving
    zigzag(cv, 0.035, 0.265, 0.25, lines=2, top=0.012)
    meander(cv, 1.485, 1.715, 0.35, top=0.012)
    base = FRIEZE_LO + 0.05
    # ground line with linked arcs under the plants
    bar(cv, 0.0, 7.0, base - 0.03, base + 0.012, 0.012, r=0.01)
    hgt = FRIEZE_HI - FRIEZE_LO - 0.11
    # pier field (wraps round u = 0): a plain sun disc
    for u in (0.0, 7.0):
        sun_disc(cv, u, FRIEZE_LO + 0.60, 0.33, top=0.03)
    # wall field, mirrored about the segment's middle
    for s in (-1, 1):
        c = 3.5
        bud(cv, c + s * 2.65, base, hgt * 0.74)
        lotus(cv, c + s * 2.15, base, hgt * 0.98)
        bud(cv, c + s * 1.65, base, hgt * 0.74)
        lotus(cv, c + s * 1.15, base, hgt * 0.80, petals=5, spread=50)
    sun_disc(cv, 3.5, FRIEZE_LO + 0.66, 0.27, wing=0.92, top=0.03)
    for u in (0.62, 6.38):                                           # stops beside the pier
        bar(cv, u - 0.035, u + 0.035, base, FRIEZE_HI - 0.06, 0.012, r=0.01)
    return cv


def carve_band(ppm):
    cv = Canvas(7.0, COURSE, ppm)
    meander(cv, 0.14, 0.735, 0.5, top=0.016, thick=0.2)
    return cv


def carve_plinth(ppm):
    cv = Canvas(7.0, COURSE, ppm)
    x = cv.X
    P = np.array([0.5, 2.0, 3.5, 5.0, 6.5], dtype=F32)
    dx = np.min(np.abs(((x[..., None] - P + 3.5) % 7.0) - 3.5), axis=2)
    wob = noise(cv.H, cv.W, 51, 0.5, 0.03, 7.0, beta=1.6)
    d = dx + 0.004 * wob
    cv.h[...] = -0.02 * (1 - smooth((d - 0.008) / 0.024))
    return cv


def carve_panel(ppm):
    """Painted relief panel, 3.5 x 3.5 m: winged sun over a lotus and papyrus thicket over water."""
    cv = Canvas(3.5, 3.5, ppm)
    fr = 0.16
    cv.paint[...] = 1                                                 # ochre ground
    c = 1.75
    # frame
    for (xa, xb, ya, yb) in ((0, 3.5, 0, fr), (0, 3.5, 3.5 - fr, 3.5), (0, fr, 0, 3.5), (3.5 - fr, 3.5, 0, 3.5)):
        bar(cv, xa, xb, ya, yb, 0.03, r=0.02, paint=3, groove=0.0)
    squares(cv, 0.035, fr - 0.035, 0.175, x_a=0.0, x_b=3.5, top=0.036, paint=2)
    squares(cv, 3.5 - fr + 0.035, 3.5 - 0.035, 0.175, x_a=0.0, x_b=3.5, top=0.036, paint=2)
    # registers
    y_w0, y_w1 = fr + 0.05, 0.72
    y_p0, y_p1 = 0.80, 2.38
    y_s0 = 2.46
    zigzag(cv, y_w0, y_w1, 0.3, lines=3, x_a=fr, x_b=3.5 - fr, top=0.014, paint=2)
    bar(cv, fr, 3.5 - fr, y_w1 + 0.01, y_p0 - 0.01, 0.016, r=0.012, paint=3)
    bar(cv, fr, 3.5 - fr, y_p1 + 0.01, y_s0 - 0.01, 0.016, r=0.012, paint=3)
    hgt = y_p1 - y_p0 - 0.04
    for i, u in enumerate((-1.2, -0.6, 0.6, 1.2)):
        if i in (0, 3):
            papyrus(cv, c + u, y_p0, hgt * 0.92, paint=(5, 5), top=0.024)
        else:
            bud(cv, c + u, y_p0, hgt * 0.62, paint=(2, 5), top=0.022)
    for u in (-0.9, 0.9):
        lotus(cv, c + u, y_p0, hgt * 0.78, petals=5, spread=52, paint=(2, 4, 5), top=0.024)
    lotus(cv, c, y_p0, hgt, petals=7, paint=(2, 4, 5), top=0.028)
    sun_disc(cv, c, y_s0 + 0.44, 0.31, wing=1.42, paint=(3, 2, 6), top=0.032)
    return cv


def carve_tall(ppm):
    """Tall carved panel, 1.1 x 3.5 m: a bound lotus column under a winged sun."""
    Wd = 1.1
    cv = Canvas(Wd, 3.5, ppm)
    fr = 0.09
    c = Wd / 2
    for (xa, xb, ya, yb) in ((0, Wd, 0, fr), (0, Wd, 3.5 - fr, 3.5), (0, fr, 0, 3.5), (Wd - fr, Wd, 0, 3.5)):
        bar(cv, xa, xb, ya, yb, 0.026, r=0.02, groove=0.0)
    zigzag(cv, fr + 0.04, 0.44, 0.23, lines=2, x_a=fr, x_b=Wd - fr, top=0.014)
    bar(cv, fr, Wd - fr, 0.47, 0.53, 0.016, r=0.012)
    sl = cv.win(c - 0.3, c + 0.3, 0.53, 2.2)
    X, Y = cv.grid(sl)
    for u in (-0.085, 0.0, 0.085):
        cv.put(sl, sd_seg(X, Y, c + u, 0.55, c + u * 0.6, 2.1) - 0.034, 0.02, r=0.018)
    for yb in (0.95, 1.5, 1.98):
        bar(cv, c - 0.16, c + 0.16, yb - 0.035, yb + 0.035, 0.028, r=0.014)
    for s_ in (-1, 1):
        bud(cv, c + s_ * 0.33, 0.53, 1.3, top=0.02)
    lotus(cv, c, 1.98, 0.8, petals=7, spread=56, top=0.03, stem=False)
    bar(cv, fr, Wd - fr, 2.84, 2.89, 0.016, r=0.012)
    sun_disc(cv, c, 3.5 - fr - 0.27, 0.155, wing=0.43, top=0.028)
    return cv


def carve_sand(ppm):
    """Drifted sand, 0.65 x 3.5 m, periodic along its length (v). u = 0 lies against the wall."""
    w, hgt = int(round(0.65 * ppm)), int(round(3.5 * ppm))
    rip = noise(hgt, w, 81, 0.5, 0.03, 0.65, beta=1.8, stretch=(1.0, 0.35))
    fine = noise(hgt, w, 82, 0.04, 0.005, 0.65, beta=0.6)
    peb = noise(hgt, w, 83, 0.06, 0.012, 0.65, beta=1.0)
    return (0.004 * rip + 0.0006 * fine + 0.006 * np.clip(peb - 1.9, 0, 1)).astype(F32), np.clip(peb - 1.9, 0, 1)


def tex_carve(N=2048):
    ppm = N / M
    H = np.zeros((N, N), dtype=F32)
    paint = np.zeros((N, N), dtype=np.int16)
    dark = np.ones((N, N), dtype=F32)

    def place(cv, region):
        j, i = int(round(region[1] * ppm)), int(round(region[0] * ppm))
        H[j:j + cv.H, i:i + cv.W] = cv.h
        paint[j:j + cv.H, i:i + cv.W] = cv.paint
        return j, i

    place(carve_frieze(ppm), R_FRIEZE)
    place(carve_band(ppm), R_BAND)
    cvp = carve_plinth(ppm)
    j, i = place(cvp, R_PLINTH)
    # contact darkening and grime rising from the floor
    yy = cvp.Y
    grime = noise(cvp.H, cvp.W, 61, 1.2, 0.05, 7.0, beta=1.5)
    dark[j:j + cvp.H, i:i + cvp.W] = 0.5 + 0.5 * smooth((yy + 0.06 * grime) / 0.5)
    place(carve_panel(ppm), R_PANEL)
    place(carve_tall(ppm), R_TALL)
    # monolith region: periodic on its own so it can be stacked
    mh, mw = int(round(3.5 * ppm)), int(round(1.75 * ppm))
    tool = noise(mh, mw, 71, 0.4, 0.01, 1.75, beta=1.2, stretch=(0.08, 1.0))        # long vertical drag marks
    und = noise(mh, mw, 72, 1.7, 0.3, 1.75)
    jm, im = int(round(R_MONO[1] * ppm)), int(round(R_MONO[0] * ppm))
    H[jm:jm + mh, im:im + mw] = 0.0005 * tool + 0.001 * und

    tint = None
    hs, peb = carve_sand(ppm)
    js, is_ = int(round(R_SAND[1] * ppm)), int(round(R_SAND[0] * ppm))
    H[js:js + hs.shape[0], is_:is_ + hs.shape[1]] = hs

    pale = np.empty((N, N, 3), dtype=F32)
    pale[...] = STONE[0] * 0.45 + STONE[2] * 0.55
    base, nrm = shade_stone(H, ppm, 500, M, tint=pale, paint=paint, paint_wear=0.36, base_dark=dark, sand=0.75, sky=0.9, k=2.0)
    # the monolith is a darker, greyer stone
    grey = base[jm:jm + mh, im:im + mw]
    lum = grey.mean(axis=2, keepdims=True)
    base[jm:jm + mh, im:im + mw] = (grey * 0.25 + lum * 0.75) * np.array([0.60, 0.61, 0.66], dtype=F32)
    # the sand strip: pale against the wall, toward the floor's colour at its outer edge
    sd = base[js:js + hs.shape[0], is_:is_ + hs.shape[1]]
    u = (np.arange(hs.shape[1], dtype=F32) + 0.5) / hs.shape[1]
    g = noise(hs.shape[0], hs.shape[1], 84, 0.02, 0.004, 0.65, beta=0.3)
    tone = lin_to_srgb(SAND * 0.9)[None, None, :] * (1 + 0.035 * g[..., None]) * (0.62 + 0.38 * smooth(u / 0.16))[None, :, None]
    tone = tone * (1 - 0.3 * peb[..., None])
    sd[...] = sd * 0.25 + tone * 0.75
    return flat_alpha(base), nrm


# ----------------------------------------------------------------------------- MZ_TPL_Metal: four swatches of 1 m (bronze, gold / lapis, amber)
def ms_map(metal, smooth_):
    z = np.zeros_like(metal)
    return np.stack([metal, z, z, smooth_], axis=2).astype(F32)


def tex_metal(N=1024):
    n = N // 2
    ppm = float(n)
    col = np.zeros((N, N, 3), dtype=F32)
    hgt = np.zeros((N, N), dtype=F32)
    met = np.zeros((N, N), dtype=F32)
    smo = np.zeros((N, N), dtype=F32)

    def sw(ix, iy):
        return slice(iy * n, (iy + 1) * n), slice(ix * n, (ix + 1) * n)

    # bronze: hammered, verdigris in the hollows
    a = noise(n, n, 201, 0.07, 0.018, 1.0, beta=1.4)
    b = noise(n, n, 202, 0.6, 0.05, 1.0, beta=1.9)
    c = noise(n, n, 203, 0.02, 0.004, 1.0, beta=0.5)
    h = 0.0009 * a + 0.0006 * b
    pat = smooth((b * 1.0 - a * 0.3 - 0.75) * 1.5)
    br = rgb8(150, 104, 60)[None, None, :] * (1 + 0.05 * a + 0.03 * c)[..., None]
    ver = rgb8(88, 138, 120)[None, None, :] * (1 + 0.1 * c)[..., None]
    k = (pat * 0.7)[..., None]
    col[sw(0, 0)] = br * (1 - k) + ver * k
    hgt[sw(0, 0)] = h
    met[sw(0, 0)] = 0.75 - 0.6 * pat
    smo[sw(0, 0)] = 0.6 - 0.38 * pat + 0.04 * a
    # gold: soft hammered sheet, a little tarnish
    a = noise(n, n, 211, 0.09, 0.02, 1.0, beta=1.5)
    b = noise(n, n, 212, 0.7, 0.08, 1.0, beta=2.0)
    c = noise(n, n, 213, 0.3, 0.004, 1.0, beta=0.8, stretch=(1.0, 0.1))
    tar = smooth(b * 0.7 - 0.7)
    g = rgb8(240, 190, 84)[None, None, :] * (1 + 0.06 * a + 0.03 * c)[..., None]
    k = (tar * 0.4)[..., None]
    col[sw(1, 0)] = g * (1 - k) + rgb8(170, 118, 50)[None, None, :] * k
    hgt[sw(1, 0)] = 0.001 * a + 0.0003 * c
    met[sw(1, 0)] = 0.65
    smo[sw(1, 0)] = 0.7 - 0.2 * tar + 0.03 * c
    # lapis: deep blue, calcite veins, pyrite flecks
    a = noise(n, n, 221, 0.8, 0.06, 1.0, beta=2.0)
    b = noise(n, n, 222, 0.5, 0.03, 1.0, beta=1.7)
    c = noise(n, n, 223, 0.02, 0.004, 1.0, beta=0.4)
    t = smooth(a * 0.3 + 0.5)[..., None]
    lap = rgb8(24, 44, 124)[None, None, :] * (1 - t) + rgb8(46, 82, 172)[None, None, :] * t
    vein = (1 - smooth(np.abs(b) / 0.05)) * smooth(a * 0.8 + 0.2)
    lap = lap * (1 - vein[..., None] * 0.55) + rgb8(196, 204, 220)[None, None, :] * vein[..., None] * 0.55
    fl = np.clip(c - 2.4, 0, 1) > 0
    lap = np.where(fl[..., None], rgb8(232, 196, 110)[None, None, :], lap)
    col[sw(0, 1)] = lap
    hgt[sw(0, 1)] = 0.0002 * b
    met[sw(0, 1)] = fl * 1.0
    smo[sw(0, 1)] = 0.74 + 0.03 * a
    # carnelian: banded orange-red
    a = noise(n, n, 231, 0.9, 0.05, 1.0, beta=1.9, stretch=(1.0, 0.3))
    b = noise(n, n, 232, 0.03, 0.005, 1.0, beta=0.5)
    t = smooth(a * 0.35 + 0.5)[..., None]
    col[sw(1, 1)] = (rgb8(206, 84, 26)[None, None, :] * (1 - t) + rgb8(238, 134, 38)[None, None, :] * t) * (1 + 0.03 * b)[..., None]
    hgt[sw(1, 1)] = 0.0002 * a
    met[sw(1, 1)] = 0.0
    smo[sw(1, 1)] = 0.78
    nrm, _ = normal_map(hgt, ppm, 0.6)
    occ, cvx = cavity(hgt, ppm, radii=(0.01, 0.03), gains=(60.0, 30.0))
    col = col * (0.86 + 0.14 * occ)[..., None]
    return flat_alpha(lin_to_srgb(col)), nrm, ms_map(met, np.clip(smo, 0, 1))


# ----------------------------------------------------------------------------- MZ_TPL_Props: painted clay, wood, coins, pool tiles, lily pads, coals, gems
# Regions as (u0, v0, u1, v1) of the sheet
P_CLAY = (0.0, 0.5, 0.5, 1.0)
P_WOOD = (0.5, 0.75, 1.0, 1.0)
P_COIN = (0.5, 0.5, 1.0, 0.75)
P_TILE = (0.5, 0.0, 1.0, 0.5)
P_PAD = (0.0, 0.25, 0.25, 0.5)
P_FLOWER = (0.25, 0.25, 0.5, 0.5)
P_COAL = (0.0, 0.0, 0.25, 0.25)
P_GEM = (0.25, 0.0, 0.5, 0.25)


def tex_props(N=2048):
    ppm = 512.0                       # the sheet is 4 x 4 nominal metres
    col = np.zeros((N, N, 3), dtype=F32)
    hgt = np.zeros((N, N), dtype=F32)
    met = np.zeros((N, N), dtype=F32)
    smo = np.full((N, N), 0.25, dtype=F32)
    aoa = np.ones((N, N), dtype=F32)

    def sl(R):
        return slice(int(R[1] * N), int(R[3] * N)), slice(int(R[0] * N), int(R[2] * N))

    # --- painted clay (the urn's wall unrolled: u round it, v up its profile)
    cv = Canvas(2.0, 2.0, ppm)
    bar(cv, 0, 2.0, 0.2, 0.25, 0.0, r=0.001, paint=7, groove=0)
    x_t = np.abs((cv.X / 0.25) % 1.0 - 0.5) * 2
    tri = (cv.Y > 0.27) & (cv.Y < 0.27 + 0.26 * (1 - x_t * 1.6)) & (cv.Y < 0.55)
    cv.paint[tri] = 7
    bar(cv, 0, 2.0, 0.56, 0.62, 0.0, r=0.001, paint=7, groove=0)
    for i in range(4):
        lotus(cv, 0.25 + 0.5 * i, 0.66, 0.44, petals=5, spread=54, paint=(4, 2, 7), top=0.0025)
        bud(cv, 0.5 * i, 0.66, 0.3, paint=(2, 7), top=0.002)
        bud(cv, 2.0, 0.66, 0.3, paint=(2, 7), top=0.002)
    bar(cv, 0, 2.0, 1.15, 1.21, 0.0, r=0.001, paint=7, groove=0)
    meander(cv, 1.25, 1.43, 0.25, top=0.0, paint=7, thick=0.14)
    bar(cv, 0, 2.0, 1.47, 1.53, 0.0, r=0.001, paint=7, groove=0)
    bar(cv, 0, 2.0, 1.62, 1.68, 0.0, r=0.001, paint=7, groove=0)
    bar(cv, 0, 2.0, 1.72, 1.76, 0.0, r=0.001, paint=4, groove=0)
    bar(cv, 0, 2.0, 1.86, 2.0, 0.0, r=0.001, paint=7, groove=0)
    n1 = noise(cv.H, cv.W, 301, 0.8, 0.05, 2.0, beta=1.8)
    n2 = noise(cv.H, cv.W, 302, 1.0, 0.004, 2.0, beta=1.0, stretch=(0.06, 1.0))      # throwing rings
    n3 = noise(cv.H, cv.W, 303, 0.02, 0.004, 2.0, beta=0.4)
    clay = rgb8(192, 112, 72)[None, None, :] * (1 + 0.07 * n1 + 0.05 * n2 + 0.03 * n3)[..., None]
    pig = {7: rgb8(70, 44, 36), 4: rgb8(226, 208, 176), 2: rgb8(40, 66, 136)}
    wear = smooth(noise(cv.H, cv.W, 304, 0.8, 0.06, 2.0, beta=2.0) * 0.9 + 1.5)
    c2 = clay.copy()
    for idx, pc in pig.items():
        m = ((cv.paint == idx) * wear * 0.92)[..., None]
        c2 = c2 * (1 - m) + pc[None, None, :] * (1 + 0.05 * n3)[..., None] * m
    col[sl(P_CLAY)] = c2
    hgt[sl(P_CLAY)] = blur(cv.h, 1.0) + 0.0006 * n2 + 0.0002 * n3
    smo[sl(P_CLAY)] = 0.3 + 0.2 * (cv.paint > 0)

    # --- wood: five planks along u
    hW, wW = N // 4, N // 2
    yy = (np.arange(hW, dtype=F32) + 0.5) / ppm
    plank = np.floor(yy / 0.2).astype(np.int32)
    edge = np.minimum(yy % 0.2, 0.2 - yy % 0.2)[:, None]
    g1 = noise(hW, wW, 311, 2.0, 0.006, 2.0, beta=1.3, stretch=(1.0, 0.04))
    g2 = noise(hW, wW, 312, 0.5, 0.05, 2.0, beta=1.8)
    tone = np.array([1.0, 0.86, 1.08, 0.92, 1.0], dtype=F32)[plank][:, None]
    wood = rgb8(104, 68, 42)[None, None, :] * (tone * (1 + 0.16 * g1 + 0.06 * g2))[..., None]
    gap = smooth(edge / 0.008)
    col[sl(P_WOOD)] = wood * (0.25 + 0.75 * gap)[..., None]
    hgt[sl(P_WOOD)] = 0.0012 * g1 - 0.004 * (1 - gap)
    smo[sl(P_WOOD)] = 0.28

    # --- coins: a heap seen from above
    cv = Canvas(2.0, 1.0, ppm)
    rng = np.random.default_rng(55)
    cv.h[...] = -0.01
    tonemap = np.full((cv.H, cv.W), 0.55, dtype=F32)
    for i in range(520):
        r = rng.uniform(0.042, 0.06)
        cx, cy = rng.uniform(0, 2.0), rng.uniform(0, 1.0)
        top = 0.004 + 0.012 * i / 520
        tone_i = rng.uniform(0.82, 1.1)
        for ox in (-2.0, 0.0, 2.0):
            for oy in (-1.0, 0.0, 1.0):
                if not (-r < cx + ox < 2.0 + r and -r < cy + oy < 1.0 + r):
                    continue
                w = cv.win(cx + ox - r, cx + ox + r, cy + oy - r, cy + oy + r, pad=0.012)
                X, Y = cv.grid(w)
                sd = sd_circle(X, Y, cx + ox, cy + oy, r)
                cv.put(w, sd, top, r=0.006, groove=0.006, gw=0.008, flat=True)
                hh = cv.h[w]
                ring = np.abs(sd + r * 0.22) < 0.003
                dot = sd_circle(X, Y, cx + ox, cy + oy, r * 0.3) < 0
                hh[...] = np.where(ring, hh - 0.0015, hh)
                hh[...] = np.where(dot, hh + 0.001, hh)
                tm = tonemap[w]
                tm[...] = np.where(sd < 0, tone_i, tm)
    n1 = noise(cv.H, cv.W, 321, 0.02, 0.004, 2.0, beta=0.5)
    occ, cvx = cavity(cv.h, ppm, radii=(0.008, 0.03), gains=(40.0, 20.0))
    gold = rgb8(242, 192, 84)[None, None, :] * (tonemap * (1 + 0.04 * n1))[..., None]
    col[sl(P_COIN)] = gold * (0.35 + 0.65 * occ)[..., None] * (1 + 0.2 * cvx)[..., None]
    hgt[sl(P_COIN)] = cv.h
    met[sl(P_COIN)] = 0.65
    smo[sl(P_COIN)] = 0.72 * (0.7 + 0.3 * occ)

    # --- pool bed: glazed tiles, 8 x 8
    n = N // 2
    xx = (np.arange(n, dtype=F32) + 0.5) / n * 8
    ed = np.minimum(xx % 1.0, 1 - xx % 1.0)
    d = np.minimum(ed[None, :], ed[:, None])
    tid = np.floor(xx).astype(np.int32)[None, :] + 8 * np.floor(xx).astype(np.int32)[:, None]
    rng = np.random.default_rng(66)
    pal = np.array([rgb8(40, 142, 146), rgb8(30, 116, 138), rgb8(66, 164, 156), rgb8(36, 128, 150), rgb8(28, 70, 140), rgb8(214, 186, 120)])
    pick = rng.choice(6, 64, p=[0.3, 0.25, 0.2, 0.17, 0.05, 0.03])
    val = rng.uniform(0.9, 1.08, 64)
    tile = (pal[pick] * val[:, None])[tid]
    n1 = noise(n, n, 331, 0.5, 0.02, 2.0, beta=1.6)
    grout = smooth((d - 0.035) / 0.05)
    col[sl(P_TILE)] = tile * (1 + 0.05 * n1)[..., None] * grout[..., None] + rgb8(52, 58, 56)[None, None, :] * (1 - grout)[..., None]
    hgt[sl(P_TILE)] = 0.004 * grout + 0.0004 * n1
    smo[sl(P_TILE)] = 0.2 + 0.55 * grout

    # --- lily pad and lotus flower, from above
    n = N // 4
    cvp = Canvas(1.0, 1.0, ppm)
    X, Y = cvp.X - 0.5, cvp.Y - 0.5
    rr = np.hypot(X, Y)
    ang = np.arctan2(Y, X)
    veins = np.abs(((ang / (2 * np.pi)) * 16) % 1.0 - 0.5) * 2
    n1 = noise(n, n, 341, 0.3, 0.01, 1.0, beta=1.5)
    pad = rgb8(64, 112, 62)[None, None, :] * (1 + 0.08 * n1 - 0.25 * smooth(1 - rr / 0.5) * 0)[..., None]
    v = ((1 - smooth(veins * 5.0)) * smooth(rr / 0.08) * 0.35)[..., None]
    pad = pad * (1 - v) + rgb8(128, 164, 96)[None, None, :] * v
    pad = pad * (0.82 + 0.18 * smooth((0.5 - rr) / 0.06))[..., None]
    col[sl(P_PAD)] = pad
    hgt[sl(P_PAD)] = -0.002 * (1 - smooth(veins * 5.0)) * smooth(rr / 0.08)
    smo[sl(P_PAD)] = 0.5
    cvf = Canvas(1.0, 1.0, ppm)
    cvf.paint[...] = 0
    tone = np.zeros((n, n), dtype=F32)
    for ring_i, (cnt, ln, wd, off) in enumerate(((12, 0.47, 0.17, 0.0), (10, 0.36, 0.15, 0.3), (8, 0.24, 0.12, 0.1))):
        for i in range(cnt):
            a = 2 * np.pi * (i + off) / cnt
            w = cvf.win(0, 1, 0, 1, pad=0)
            Xf, Yf = cvf.grid(w)
            sd = sd_lens(Xf, Yf, 0.5 + 0.04 * np.cos(a), 0.5 + 0.04 * np.sin(a), 0.5 + ln * np.cos(a), 0.5 + ln * np.sin(a), wd)
            cvf.put(w, sd, 0.004 + 0.004 * ring_i, r=0.02, groove=0.003, gw=0.006)
            tone = np.where(sd < 0, 0.72 + 0.14 * ring_i + 0.25 * smooth(-sd / 0.05), tone)
    rf = np.hypot(cvf.X - 0.5, cvf.Y - 0.5)
    pet = rgb8(238, 198, 206)[None, None, :] * tone[..., None]
    pet = np.where((tone == 0)[..., None], rgb8(64, 112, 62)[None, None, :], pet)
    pet = np.where((rf < 0.07)[..., None], rgb8(236, 190, 70)[None, None, :], pet)
    col[sl(P_FLOWER)] = pet
    hgt[sl(P_FLOWER)] = cvf.h
    smo[sl(P_FLOWER)] = 0.35

    # --- coals: dark lumps, embers in the cracks
    a = noise(n, n, 351, 0.16, 0.03, 1.0, beta=1.6)
    b = noise(n, n, 352, 0.03, 0.005, 1.0, beta=0.8)
    lump = np.abs(a)
    h = 0.02 * smooth(lump * 0.9) + 0.001 * b
    ember = (1 - smooth(lump / 0.32))[..., None]
    coal = rgb8(40, 34, 32)[None, None, :] * (1 + 0.2 * b)[..., None]
    col[sl(P_COAL)] = coal * (1 - ember) + rgb8(255, 120, 30)[None, None, :] * ember
    hgt[sl(P_COAL)] = h
    smo[sl(P_COAL)] = 0.15

    # --- gems: ruby, emerald / pearl, turquoise
    g = np.zeros((n, n, 3), dtype=F32)
    hn = n // 2
    g[:hn, :hn] = rgb8(176, 22, 44)
    g[:hn, hn:] = rgb8(24, 140, 84)
    g[hn:, :hn] = rgb8(232, 226, 210)
    g[hn:, hn:] = rgb8(40, 170, 172)
    col[sl(P_GEM)] = g * (1 + 0.05 * noise(n, n, 361, 0.2, 0.02, 1.0))[..., None]
    smo[sl(P_GEM)] = 0.88

    nrm, _ = normal_map(hgt, ppm, 1.6)
    return flat_alpha(lin_to_srgb(col)), nrm, ms_map(met, np.clip(smo, 0, 1))


# ----------------------------------------------------------------------------- glows
G_FLOOR = (0.0, 0.25, 0.75, 1.0)       # the exit mark's panel (chevrons point +v)
G_FLAME = (0.80, 0.0, 1.0, 1.0)        # flame gradient, v up the flame


def tex_exit_glow(N=1024):
    col = np.zeros((N, N, 3), dtype=F32)
    n = int(N * 0.75)
    cv = Canvas(1.0, 1.0, float(n))
    X, Y = cv.X, cv.Y
    lum = np.full((n, n), 0.42, dtype=F32)
    edge = np.minimum(np.minimum(X, 1 - X), np.minimum(Y, 1 - Y))
    lum = np.where(edge < 0.035, 1.0, lum)                                   # bright rim
    lum = np.where((edge > 0.06) & (edge < 0.075), 0.9, lum)
    for i in range(4):                                                      # chevrons marching out of the maze
        yc = 0.2 + 0.19 * i
        d = np.abs(Y - (yc + 0.16 - np.abs(X - 0.5) * 0.55))
        m = (d < 0.035) & (np.abs(X - 0.5) < 0.3)
        lum = np.where(m, 1.0, lum)
    soft = blur(lum, 2.5)
    lum = np.maximum(lum, soft)
    g = noise(n, n, 401, 0.3, 0.01, 1.0, beta=1.5)
    lum = lum * (1 + 0.05 * g)
    green = np.array([0.42, 1.0, 0.5], dtype=F32)
    col[int(N * 0.25):, :n] = lum[..., None] * green[None, None, :]
    w = N - int(N * 0.8)
    v = ((np.arange(N, dtype=F32) + 0.5) / N)[:, None]
    f = noise(N, w, 402, 0.6, 0.03, 0.2, beta=1.6, stretch=(0.2, 1.0))
    core = np.clip(1.25 - v * 0.75 + 0.08 * f, 0, 1.3)
    fl = np.stack([0.55 + 0.45 * (1 - v) + 0 * f, np.ones_like(core), 0.6 + 0.3 * (1 - v) + 0 * f], axis=2) * core[..., None]
    col[:, int(N * 0.8):] = fl
    return flat_alpha(np.clip(col, 0, 1)), None, None


def tex_fire_glow(N=256):
    v = ((np.arange(N, dtype=F32) + 0.5) / N)[:, None]
    f = noise(N, N, 411, 0.5, 0.02, 1.0, beta=1.6, stretch=(0.25, 1.0))
    t = np.clip(v + 0.1 * f, 0, 1)
    stops = [(0.0, (1.0, 0.95, 0.62)), (0.3, (1.0, 0.78, 0.3)), (0.62, (1.0, 0.5, 0.14)), (1.0, (0.86, 0.2, 0.06))]
    col = np.zeros((N, N, 3), dtype=F32)
    for (t0, c0), (t1, c1) in zip(stops[:-1], stops[1:]):
        k = np.clip((t - t0) / (t1 - t0), 0, 1)
        m = (t >= t0)
        for c in range(3):
            col[..., c] = np.where(m, c0[c] + (c1[c] - c0[c]) * k, col[..., c])
    return flat_alpha(col), None, None


# ----------------------------------------------------------------------------- build
EXTRA_SETS = {}


def build(out_dir, only=None, log=print):
    sets = {"Stone": tex_stone, "Floor": tex_floor, "Carve": tex_carve}
    sets.update(EXTRA_SETS)
    done = {}
    for name, fn in sets.items():
        if only and name not in only:
            continue
        res = fn()
        names = ("BaseColor", "Normal", "MS")
        for img, suffix in zip(res, names):
            if img is None:
                continue
            p = os.path.join(out_dir, "T_MZ_TPL_%s_%s.png" % (name, suffix))
            write_png(p, img if suffix != "Normal" else img)
            done.setdefault(name, []).append(p)
        log("texture", name, res[0].shape)
    return done


EXTRA_SETS.update({"Metal": tex_metal, "Props": tex_props, "Exit_Glow": tex_exit_glow, "Fire_Glow": tex_fire_glow})
