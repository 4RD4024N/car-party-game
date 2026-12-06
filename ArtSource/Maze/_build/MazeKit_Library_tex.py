# Procedural texture sets for the Labyrinth night library kit (LIB). Imported by MazeKit_Library.py; numpy only.
#   python ArtSource/Maze/_build/MazeKit_Library_tex.py <out_dir> [Wood,Books,...]      (stand-alone, for a quick look)
# Sheets are built from height fields in metres: normal map, baked occlusion and wear all come from them.
# Image rows run bottom to top (row 0 is v = 0).
import math, os, struct, sys, zlib
import numpy as np

F32 = np.float32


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


def lerp(a, b, t):
    return a + (b - a) * t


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
    """Periodic spectral noise, zero mean, unit deviation. Wavelengths in metres; size_m is the sheet's width. stretch (y, x) > 1 draws features out along that axis."""
    rng = np.random.default_rng(seed)
    ppm = w / size_m
    fy = np.fft.fftfreq(h)[:, None] * ppm * stretch[0]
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


def normal_map(h, ppm, k=1.0, wrap=True):
    """OpenGL tangent normals from a height field in metres."""
    if wrap:
        dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * ppm * k
        dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * ppm * k
    else:
        dy, dx = np.gradient(h)
        dx, dy = dx * ppm * k, dy * ppm * k
    inv = 1.0 / np.sqrt(dx * dx + dy * dy + 1.0)
    return np.stack([-dx * inv * 0.5 + 0.5, -dy * inv * 0.5 + 0.5, inv * 0.5 + 0.5], axis=2).astype(F32)


def cavity(h, ppm, radii=(0.005, 0.016, 0.05), gains=(40.0, 22.0, 10.0)):
    """Occlusion (1 = open) and convexity (0..1) of a height field."""
    occ = np.zeros_like(h)
    cvx = np.zeros_like(h)
    for r, g in zip(radii, gains):
        b = blur(h, r * ppm)
        occ += np.clip((b - h) * g / (r * 10), 0, 1) / len(radii)
        cvx += np.clip((h - b) * g / (r * 10), 0, 1) / len(radii)
    return 1.0 - np.clip(occ * 1.7, 0, 1), np.clip(cvx * 1.7, 0, 1)


def ms_map(metal, smooth_):
    z = np.zeros_like(metal)
    return np.stack([metal, z, z, smooth_], axis=2).astype(F32)


def sd_box(X, Y, cx, cy, hx, hy, r=0.0):
    dx = np.abs(X - cx) - (hx - r)
    dy = np.abs(Y - cy) - (hy - r)
    return np.sqrt(np.maximum(dx, 0) ** 2 + np.maximum(dy, 0) ** 2) + np.minimum(np.maximum(dx, dy), 0) - r


def sd_circle(X, Y, cx, cy, r):
    return np.sqrt((X - cx) ** 2 + (Y - cy) ** 2) - r


def sd_seg(X, Y, ax, ay, bx, by):
    px, py = X - ax, Y - ay
    vx, vy = bx - ax, by - ay
    t = np.clip((px * vx + py * vy) / (vx * vx + vy * vy + 1e-12), 0, 1)
    return np.sqrt((px - vx * t) ** 2 + (py - vy * t) ** 2)


def ramp(sdf, r):
    """0 outside, 1 at depth r inside, round shoulder."""
    t = np.clip(-sdf / r, 0, 1)
    return np.sqrt(np.clip(1 - (1 - t) ** 2, 0, 1))


class Sheet:
    """A square sheet of N px over size_m metres with a height field (m) and a few masks."""

    def __init__(self, N, size_m):
        self.N, self.size, self.ppm = N, size_m, N / size_m
        self.h = np.zeros((N, N), dtype=F32)

    def win(self, x0, y0, x1, y1):
        p = self.ppm
        ia, ib = max(0, int(round(x0 * p))), min(self.N, int(round(x1 * p)))
        ja, jb = max(0, int(round(y0 * p))), min(self.N, int(round(y1 * p)))
        X = ((np.arange(ia, ib, dtype=F32) + 0.5) / p)[None, :]
        Y = ((np.arange(ja, jb, dtype=F32) + 0.5) / p)[:, None]
        return (slice(ja, jb), slice(ia, ib)), X, Y


# ----------------------------------------------------------------------------- wood trim sheet: 3.5 m x 3.5 m, tiles in U
WM = 3.5
# horizontal bands, (v0, v1) in metres up the sheet; all of them tile in U every 3.5 m
R_PANEL = (0.00, 1.10)     # the pier's carved face lying on its side: u runs up the pier (z 0.26 -> 3.66), v across it (centre at 0.55)
R_GRAIN = (1.10, 1.55)     # plain polished walnut, grain along U
R_CROWN = (1.55, 1.95)     # cornice profile unrolled, v = 1.57 + arc length
R_PLINTH = (1.95, 2.25)    # kickboard profile unrolled, v = 1.97 + arc length
R_EDGE = (2.25, 2.33)      # shelf board's front edge, v = 2.265 .. 2.315
R_TOP = (2.33, 2.70)       # shelf board's top, v = 2.345 at the front edge, deeper = darker
R_BACK = (2.70, 3.10)      # a bay's back panel and inside faces, occluded; v 2.72 (bay floor) .. 3.08 (under the shelf above)
R_MISC = (3.10, 3.50)
# small parts in the misc band, (u0, v0, u1, v1) metres
M_BRFRONT = (0.00, 3.10, 0.20, 3.50)   # scroll bracket, front
M_BRSIDE = (0.20, 3.10, 0.45, 3.50)    # scroll bracket, side (volute)
M_RAW = (0.50, 3.10, 1.50, 3.50)       # splintered pale wood
M_PLATE = (1.50, 3.10, 1.90, 3.23)     # brass shelf plate (blank label holder)
M_BRASS = (1.50, 3.23, 1.90, 3.36)     # plain brass
M_KNOB = (1.50, 3.36, 1.64, 3.50)      # brass knob / boss
M_ROSETTE = (1.90, 3.10, 2.30, 3.50)   # carved rosette
M_DARK = (2.30, 3.10, 2.50, 3.50)      # deep shadow
M_BORDER = (2.50, 3.10, 3.50, 3.22)    # floor border plank with a brass line (1 m long, repeats)
M_INLAY = (2.50, 3.22, 3.50, 3.50)     # marquetry band (1 m long, repeats every 0.25 m)

# the pier face the panel band is drawn for (MazeKit_Library.py builds the same openings)
PIER_Z0, PIER_Z1 = 0.26, 3.66
PIER_OPEN = ((0.40, 1.08), (1.24, 3.42))    # lower and upper panel openings, z
PIER_OPEN_T = 0.38                          # half width of an opening
PANEL_VC = 0.55                             # v of the face's centre line

CROWN_LEN = (0.10, 0.019, 0.025, 0.0505, 0.0463, 0.105)   # arc lengths of the cornice profile's six faces
PLINTH_LEN = (0.20, 0.0277, 0.0234)

WOOD_DARK, WOOD_MID, WOOD_LIGHT = rgb8(38, 21, 14), rgb8(78, 44, 27), rgb8(118, 72, 42)
BRASS = rgb8(214, 170, 86)
DUST = rgb8(128, 118, 104)


def wood_tone(N, size_m, seed, elong=14.0, yfreq=40.0):
    X = ((np.arange(N, dtype=F32) + 0.5) / N * size_m)[None, :]
    Y = ((np.arange(N, dtype=F32) + 0.5) / N * size_m)[:, None]
    a = noise(N, N, seed, 0.30, 0.0035, size_m, beta=1.5, stretch=(1.0, elong))
    b = noise(N, N, seed + 1, 0.6, 0.03, size_m, beta=2.0, stretch=(1.0, 11.0))
    c = noise(N, N, seed + 2, 0.5, 0.02, size_m, beta=2.0, stretch=(1.0, 9.0))
    k = round(yfreq * size_m / (2 * math.pi)) * 2 * math.pi / size_m          # whole rings up the sheet
    rings = np.sin(Y * k + b * 3.4 + c * 1.2)
    pores = np.clip((noise(N, N, seed + 3, 0.012, 0.003, size_m, beta=0.4, stretch=(1.0, 12.0)) - 1.1) / 0.9, 0, 1)
    g = 0.5 + 0.12 * a + 0.09 * b + 0.15 * rings * (0.6 + 0.4 * np.tanh(c))
    return np.clip(g, 0, 1), a, pores


def tex_wood(N=2048):
    S = Sheet(N, WM)
    ppm = S.ppm
    g, fine, pores = wood_tone(N, WM, 11)
    h = S.h
    ao = np.ones((N, N), dtype=F32)        # extra, drawn occlusion
    dust = np.zeros((N, N), dtype=F32)
    brass = np.zeros((N, N), dtype=F32)
    raw = np.zeros((N, N), dtype=F32)
    tint = np.ones((N, N), dtype=F32)

    # --- pier panel band: u = (z - 0.26) * 3.5 / 3.4, v = t + 0.55
    sl, X, Y = S.win(0, R_PANEL[0], WM, R_PANEL[1])
    Z = X * ((PIER_Z1 - PIER_Z0) / WM) + PIER_Z0
    T = Y - PANEL_VC
    hp = np.zeros(np.broadcast(Z, T).shape, dtype=F32)
    for k, (za, zb) in enumerate(PIER_OPEN):
        zc, hz = (za + zb) / 2, (zb - za) / 2
        # ogee round the opening, then the raised field
        d_open = sd_box(Z, T, zc, 0.0, hz, PIER_OPEN_T)
        hp += 0.006 * np.exp(-((d_open + 0.035) / 0.009) ** 2)
        d_field = sd_box(Z, T, zc, 0.0, hz - 0.075, PIER_OPEN_T - 0.075, 0.004)
        hp += 0.012 * np.clip(-d_field / 0.035, 0, 1)
        d_in = sd_box(Z, T, zc, 0.0, hz - 0.13, PIER_OPEN_T - 0.13)
        hp -= 0.0015 * np.exp(-(d_in / 0.004) ** 2)
        if k == 0:
            # diamond-point lozenge with a boss
            loz = np.abs(Z - zc) / (hz - 0.17) + np.abs(T) / (PIER_OPEN_T - 0.17) - 1.0
            hp += 0.022 * np.clip(-loz, 0, 1) ** 0.8
            hp += 0.010 * ramp(sd_circle(Z, T, zc, 0.0, 0.04), 0.035)
        else:
            # reeded flutes with a rosette at each end
            f0, f1 = za + 0.48, zb - 0.48
            for t0 in (-0.16, -0.08, 0.0, 0.08, 0.16):
                d = sd_seg(Z, T, f0, t0, f1, t0) - 0.027
                hp -= 0.012 * ramp(d, 0.022)
            for zc2 in (za + 0.27, zb - 0.27):
                rr = np.sqrt((Z - zc2) ** 2 + T ** 2)
                th = np.arctan2(T, Z - zc2)
                petal = 0.55 + 0.45 * np.abs(np.cos(th * 4.0))
                r_out = 0.125 * (0.72 + 0.28 * np.abs(np.cos(th * 4.0)))
                hp += np.where(rr < r_out, 0.016 * np.sqrt(np.clip(1 - (rr / r_out) ** 2, 0, 1)) * petal, 0)
                hp += 0.005 * ramp(rr - 0.03, 0.025)
                hp -= 0.002 * np.exp(-((rr - 0.145) / 0.005) ** 2)
    # a bead along both stiles
    for t0 in (-0.455, 0.455):
        hp -= 0.002 * np.exp(-((T - t0) / 0.005) ** 2)
    h[sl] = hp

    # --- crown: dentils, pearls, egg and dart
    sl, X, Y = S.win(0, R_CROWN[0], WM, R_CROWN[1])
    s = Y - (R_CROWN[0] + 0.02)
    hc = np.zeros(np.broadcast(X, s).shape, dtype=F32)
    per = WM / 40
    u = (X / per) % 1.0
    dent = (np.abs(u - 0.5) < 0.31) & (s > 0.028) & (s < 0.088)
    chan = (s > 0.02) & (s < 0.096)
    hc += np.where(chan, -0.010, 0.0) + np.where(dent, 0.010, 0.0)
    hc = blur(hc, 0.9)
    per = WM / 100
    u = ((X / per) % 1.0 - 0.5) * per
    c0 = 0.119 + 0.0125
    rr = np.sqrt(u * u + (s - c0) ** 2)
    hc += 0.008 * np.sqrt(np.clip(1 - (rr / 0.0115) ** 2, 0, 1))
    per = WM / 40
    u = ((X / per) % 1.0 - 0.5) * per
    ce = 0.144 + 0.048
    egg = (u / 0.028) ** 2 + ((s - ce) / 0.040) ** 2
    hc += 0.009 * np.sqrt(np.clip(1 - egg, 0, 1))
    hc -= 0.003 * np.exp(-((np.sqrt(egg) - 1.22) / 0.10) ** 2) * ((s > 0.146) & (s < 0.238))
    u2 = np.abs(((X / per + 0.5) % 1.0 - 0.5) * per)
    dart = (u2 < 0.008 * np.clip((0.236 - s) / 0.08, 0, 1)) & (s > 0.15)
    hc += np.where(dart, 0.006, 0.0)
    hc -= 0.002 * np.exp(-((s - 0.262) / 0.004) ** 2)
    hc -= 0.0015 * np.exp(-((s - 0.012) / 0.004) ** 2)
    h[sl] = hc
    ao[sl] *= np.broadcast_to(0.72 + 0.28 * smooth(s / 0.12), hc.shape)        # the frieze sits under the cornice

    # --- plinth: scuffed kickboard with a bead on its top moulding
    sl, X, Y = S.win(0, R_PLINTH[0], WM, R_PLINTH[1])
    s = Y - (R_PLINTH[0] + 0.02)
    hk = np.zeros(np.broadcast(X, s).shape, dtype=F32)
    hk += 0.004 * np.exp(-((s - 0.213) / 0.007) ** 2)
    hk -= 0.002 * np.exp(-((s - 0.196) / 0.004) ** 2)
    h[sl] = hk
    ao[sl] *= np.broadcast_to(0.38 + 0.62 * smooth((s + 0.01) / 0.10), hk.shape)   # contact shade at the floor
    sc = noise(sl[0].stop - sl[0].start, N, 21, 0.4, 0.004, WM, beta=1.2, stretch=(1.0, 22.0))
    scuff = np.clip((sc - 1.5) / 1.2, 0, 1) * ((s > 0.03) & (s < 0.19))
    tint[sl] *= 1.0 + 0.75 * scuff
    dust[sl] = np.maximum(dust[sl], 0.55 * np.broadcast_to(np.clip(1 - s / 0.035, 0, 1), hk.shape))

    # --- shelf edge: two reeds, worn arris
    sl, X, Y = S.win(0, R_EDGE[0], WM, R_EDGE[1])
    s = Y - (R_EDGE[0] + 0.015)
    he = np.zeros(np.broadcast(X, s).shape, dtype=F32)
    for s0 in (0.014, 0.036):
        he -= 0.0022 * np.exp(-((s - s0) / 0.0035) ** 2)
    h[sl] = he
    wear = np.clip(noise(sl[0].stop - sl[0].start, N, 23, 0.6, 0.02, WM, beta=1.5, stretch=(1.0, 8.0)) * 0.5 + 0.2, 0, 1)
    tint[sl] *= 1.0 + 0.55 * wear * np.clip((s - 0.036) / 0.012, 0, 1) * (s < 0.052)

    # --- shelf top: dusty, shaded toward the back
    sl, X, Y = S.win(0, R_TOP[0], WM, R_TOP[1])
    dp = Y - (R_TOP[0] + 0.015)
    shp = np.broadcast(X, dp).shape
    ao[sl] *= np.broadcast_to(0.30 + 0.70 * smooth(1.0 - dp / 0.16), shp)
    dn = noise(sl[0].stop - sl[0].start, N, 25, 0.5, 0.01, WM, beta=1.6)
    dust[sl] = np.clip(0.55 + 0.25 * dn, 0, 1) * np.broadcast_to(smooth(dp / 0.03), shp)

    # --- bay back: boards, deep shade
    sl, X, Y = S.win(0, R_BACK[0], WM, R_BACK[1])
    vb = (Y - (R_BACK[0] + 0.02)) / 0.36
    shp = np.broadcast(X, vb).shape
    per = WM / 20
    u = ((X / per) % 1.0 - 0.5) * per
    h[sl] = np.broadcast_to(-0.003 * np.exp(-(u / 0.004) ** 2), shp)
    ao[sl] *= np.broadcast_to(0.50 - 0.26 * smooth(vb) + 0.10 * np.exp(-((vb - 0.35) / 0.25) ** 2), shp)

    # --- misc parts
    def part(R):
        return S.win(R[0], R[1], R[2], R[3])

    # bracket front: three channels and a bead, rolled leaf at the top
    sl, X, Y = part(M_BRFRONT)
    x, y = X - M_BRFRONT[0] - 0.10, Y - M_BRFRONT[1]
    hb = np.zeros(np.broadcast(x, y).shape, dtype=F32)
    for x0 in (-0.045, 0.0, 0.045):
        hb -= 0.006 * ramp(sd_seg(x, y, x0, 0.07, x0, 0.25) - 0.016, 0.012)
    for k in range(5):
        yy = 0.275 + k * 0.022
        hb += 0.005 * np.exp(-((y - yy) / 0.007) ** 2) * (np.abs(x) < 0.085)
    hb += 0.006 * ramp(sd_circle(x, y, 0.0, 0.035, 0.022), 0.02)
    hb -= 0.002 * np.exp(-((np.abs(x) - 0.085) / 0.004) ** 2)
    h[sl] = hb
    # bracket side: volute
    sl, X, Y = part(M_BRSIDE)
    x, y = X - M_BRSIDE[0], Y - M_BRSIDE[1]
    hv = np.zeros(np.broadcast(x, y).shape, dtype=F32)
    for cx, cy, r0 in ((0.14, 0.30, 0.075), (0.09, 0.09, 0.05)):
        rr = np.sqrt((x - cx) ** 2 + (y - cy) ** 2)
        th = np.arctan2(y - cy, x - cx)
        ph = (rr / r0 * 2.5 - th / (2 * math.pi)) % 1.0
        hv += np.where(rr < r0 * 1.15, 0.004 * np.cos(ph * 2 * math.pi) * np.clip(rr / (r0 * 0.25), 0, 1), 0.0)
        hv += 0.004 * ramp(rr - r0 * 0.2, r0 * 0.15)
    h[sl] = hv
    # splintered raw wood
    sl, X, Y = part(M_RAW)
    shp = np.broadcast(X, Y).shape
    fib = noise(shp[0], shp[1], 31, 0.2, 0.004, 1.0, beta=1.0, stretch=(1.0, 30.0))
    h[sl] = 0.004 * fib
    raw[sl] = 1.0
    # brass plate: a blank label holder with two screws
    sl, X, Y = part(M_PLATE)
    x, y = X - (M_PLATE[0] + 0.20), Y - (M_PLATE[1] + 0.065)
    d = sd_box(x, y, 0, 0, 0.185, 0.052, 0.012)
    hpl = 0.004 * ramp(d, 0.008)
    d2 = sd_box(x, y, 0, 0, 0.115, 0.034, 0.004)
    hpl -= 0.002 * ramp(d2, 0.004)
    paper = d2 < -0.004
    for sx in (-0.152, 0.152):
        hpl += 0.002 * ramp(sd_circle(x, y, sx, 0, 0.012), 0.008)
    h[sl] = hpl
    brass[sl] = np.where(paper, 0.0, 1.0)
    plate_paper = (sl, paper)
    # plain brass
    sl, X, Y = part(M_BRASS)
    brass[sl] = 1.0
    # knob
    sl, X, Y = part(M_KNOB)
    x, y = X - (M_KNOB[0] + 0.07), Y - (M_KNOB[1] + 0.07)
    rr = np.sqrt(x * x + y * y)
    h[sl] = 0.02 * np.sqrt(np.clip(1 - (rr / 0.06) ** 2, 0, 1)) + 0.003 * ramp(rr - 0.065, 0.004)
    brass[sl] = 1.0
    # rosette
    sl, X, Y = part(M_ROSETTE)
    x, y = X - (M_ROSETTE[0] + 0.20), Y - (M_ROSETTE[1] + 0.20)
    rr = np.sqrt(x * x + y * y)
    th = np.arctan2(y, x)
    r_out = 0.165 * (0.74 + 0.26 * np.abs(np.cos(th * 4.0)))
    hr = np.where(rr < r_out, 0.012 * np.sqrt(np.clip(1 - (rr / r_out) ** 2, 0, 1)) * (0.5 + 0.5 * np.abs(np.cos(th * 4.0))), 0)
    hr += 0.007 * ramp(rr - 0.04, 0.03)
    hr -= 0.003 * np.exp(-((np.maximum(np.abs(x), np.abs(y)) - 0.185) / 0.005) ** 2)
    h[sl] = hr
    # deep shadow
    sl, X, Y = part(M_DARK)
    ao[sl] *= 0.16
    # floor border plank with a brass line
    sl, X, Y = part(M_BORDER)
    y = Y - M_BORDER[1]
    shp = np.broadcast(X, y).shape
    line = np.broadcast_to(np.abs(y - 0.085) < 0.006, shp)
    brass[sl] = np.where(line, 1.0, 0.0)
    ao[sl] *= np.broadcast_to(0.45 + 0.55 * smooth(y / 0.09), shp)
    tint[sl] *= 0.8
    # marquetry band: brass lines, diamonds of pale wood
    sl, X, Y = part(M_INLAY)
    x, y = X - M_INLAY[0], Y - M_INLAY[1]
    shp = np.broadcast(x, y).shape
    lines = (np.abs(y - 0.035) < 0.006) | (np.abs(y - 0.245) < 0.006)
    xd = ((x / 0.25) % 1.0 - 0.5) * 0.25
    dia = (np.abs(xd) / 0.085 + np.abs(y - 0.14) / 0.06) < 1.0
    dia_in = (np.abs(xd) / 0.085 + np.abs(y - 0.14) / 0.06) < 0.62
    brass[sl] = np.where(np.broadcast_to(lines, shp) | (dia & ~dia_in), 1.0, 0.0)
    tint[sl] *= np.where(dia_in, 1.9, 0.85)

    # --- colour
    h += 0.00025 * fine - 0.0005 * pores
    occ, cvx = cavity(h, ppm)
    t = g[..., None]
    col = np.where(t < 0.5, lerp(WOOD_DARK, WOOD_MID, t * 2), lerp(WOOD_MID, WOOD_LIGHT, t * 2 - 1))
    col = col * (1.0 - 0.35 * pores[..., None]) * tint[..., None]
    rawc = lerp(rgb8(176, 132, 84), rgb8(226, 190, 136), np.clip(0.5 + 0.3 * fine, 0, 1)[..., None])
    col = lerp(col, rawc, raw[..., None])
    col = lerp(col, col * 1.6 + 0.012, (cvx * 0.6)[..., None])           # worn arrises catch the light
    col = lerp(col, DUST, (dust * 0.5)[..., None])
    bn = noise(N, N, 41, 0.3, 0.003, WM, beta=1.0, stretch=(1.0, 20.0))
    bcol = BRASS * (0.86 + 0.07 * bn[..., None])
    col = lerp(col, bcol, brass[..., None])
    sl, paper = plate_paper
    col[sl] = np.where(paper[..., None], rgb8(196, 182, 150), col[sl])
    col *= ((0.18 + 0.82 * occ) * ao)[..., None]
    smooth_ = np.clip(0.46 + 0.05 * fine - 0.3 * pores - 0.34 * dust - 0.2 * raw, 0.05, 1)
    smooth_ = lerp(smooth_, 0.74 + 0.04 * bn, brass)
    sl, paper = plate_paper
    smooth_[sl] = np.where(paper, 0.15, smooth_[sl])
    return lin_to_srgb(col), normal_map(h, ppm, 1.0), ms_map(brass, smooth_)


# ----------------------------------------------------------------------------- books atlas (2048 px, laid out in pixels)
BN = 2048
SP_W, SP_H, SP_COLS, SP_ROWS = 64, 384, 32, 4          # spines: 128 cells in rows 0..3
PG_Y, PG_H = 1536, 128                                 # strip of page blocks, cover swatches, scroll ends
N_SWATCH, SW_W = 12, 96                                # cover swatches start at x = 512
CV_Y, CV_H = 1664, 384                                 # front covers, open spread, box, loose pages

PALETTE = [(98, 30, 30), (128, 40, 34), (30, 44, 84), (28, 68, 50), (166, 122, 52), (132, 86, 50),
           (64, 42, 30), (38, 36, 42), (198, 182, 148), (40, 86, 92), (78, 42, 70), (92, 94, 52)]
PAL_KIND = [0, 0, 0, 0, 1, 0, 0, 1, 2, 1, 0, 1]       # 0 leather, 1 cloth, 2 vellum
GOLD = rgb8(212, 170, 84)
LABELS = [(34, 30, 30), (132, 32, 28), (28, 62, 42), (150, 112, 62)]
PAPER = rgb8(214, 200, 168)


def px_rect(R):
    """(x, y, w, h) px -> uv rect (u0, v0, u1, v1)."""
    return (R[0] / BN, R[1] / BN, (R[0] + R[2]) / BN, (R[1] + R[3]) / BN)


def spine_cell(i):
    return (i % SP_COLS * SP_W, i // SP_COLS * SP_H, SP_W, SP_H)


SPINE_COLOUR = []      # palette index of each spine, filled by the layout below (and by tex_books the same way)


def _spine_plan():
    rng = np.random.default_rng(77)
    plan = []
    for i in range(SP_COLS * SP_ROWS):
        c = int(rng.choice(len(PALETTE), p=np.array([14, 10, 12, 12, 8, 10, 10, 6, 5, 5, 4, 4]) / 100.0))
        plan.append(c)
    return plan


SPINE_COLOUR = _spine_plan()
R_PAGES = [(4, PG_Y + 4, 248, PG_H - 8), (260, PG_Y + 4, 248, PG_H - 8)]      # plain block, gilt top
R_SWATCH = [(512 + k * SW_W + 3, PG_Y + 3, SW_W - 6, PG_H - 6) for k in range(N_SWATCH)]
R_SCROLL_END = (1664 + 3, PG_Y + 3, 122, 122)
R_SCROLL_BODY = (1792 + 3, PG_Y + 3, 122, 122)
R_PAPER_PLAIN = (1920 + 3, PG_Y + 3, 122, 122)
R_COVER = [(k * 256 + 3, CV_Y + 3, 250, CV_H - 6) for k in range(4)]
COVER_COLOUR = [0, 2, 3, 5]
R_SPREAD = (1024 + 3, CV_Y + 3, 506, CV_H - 6)
R_BOX = (1536 + 3, CV_Y + 3, 250, CV_H - 6)
R_SHEET = [(1792 + 3, CV_Y + 3, 122, CV_H - 6), (1920 + 3, CV_Y + 3, 122, CV_H - 6)]


def greek(col, rng, x0, y0, x1, y1, line=5, ink=(0.08, 0.07, 0.07), strength=0.75):
    """Rows of broken bars: the look of text with nothing to read."""
    y = y1 - line
    while y > y0:
        if rng.random() < 0.12:
            y -= line * 1.6
            continue
        x = x0
        end = x1 - (rng.random() < 0.3) * rng.integers(0, max(1, (x1 - x0) // 2))
        while x < end:
            w = int(rng.integers(3, 12))
            xe = min(end, x + w)
            col[int(y):int(y) + max(1, line // 3), int(x):int(xe)] = lerp(col[int(y):int(y) + max(1, line // 3), int(x):int(xe)], np.array(ink, dtype=F32), strength)
            x = xe + int(rng.integers(2, 4))
        y -= line


def leather(h, w, seed, base, kind):
    n1 = noise(h, w, seed, 0.03, 0.0015, w / 720.0, beta=1.4)
    n2 = noise(h, w, seed + 1, 0.2, 0.02, w / 720.0, beta=2.0)
    col = base[None, None, :] * (1.0 + 0.10 * n1[..., None] + 0.12 * n2[..., None])
    if kind == 1:        # cloth weave
        yy = np.arange(h)[:, None]
        xx = np.arange(w)[None, :]
        weave = 0.5 + 0.25 * np.sin(yy * math.pi) * np.sin(xx * math.pi) + 0.2 * np.sin(yy * 2.1) * 0.5
        col = col * (0.9 + 0.14 * weave[..., None])
        hgt = 0.0002 * n1 + 0.00025 * (weave - 0.5)
        sm = np.full((h, w), 0.14, dtype=F32)
    elif kind == 2:      # vellum
        col = col * (1.0 - 0.18 * np.clip(n2[..., None], 0, 2))
        hgt = 0.0002 * n1
        sm = np.full((h, w), 0.3, dtype=F32)
    else:
        hgt = 0.0004 * n1
        sm = 0.40 + 0.06 * n2
    return np.clip(col, 0, 1).astype(F32), hgt.astype(F32), sm.astype(F32)


def make_spine(i, pal):
    rng = np.random.default_rng(1000 + i)
    w, h = SP_W, SP_H
    kind = PAL_KIND[pal]
    base = rgb8(*PALETTE[pal]) * float(rng.uniform(0.8, 1.15))
    base = lerp(base, np.full(3, base.mean(), dtype=F32), 0.22) * 0.9
    col, hgt, sm = leather(h, w, 2000 + i * 3, base, kind)
    metal = np.zeros((h, w), dtype=F32)
    x = ((np.arange(w, dtype=F32) + 0.5) / w * 2 - 1)[None, :]
    y = ((np.arange(h, dtype=F32) + 0.5) / h)[:, None]
    XX = np.broadcast_to(x, (h, w))
    YY = np.broadcast_to(y, (h, w))
    gold = np.zeros((h, w), dtype=bool)
    style = rng.random()
    bands = []
    if kind == 0 and style < 0.8:
        nb = int(rng.choice([3, 4, 5, 5]))
        bands = [0.1 + (k + 0.5) * 0.82 / nb + 0.02 for k in range(nb)]
        gilt = rng.random() < 0.7
        for b in bands:
            hgt += 0.0045 * np.exp(-((YY - b) / 0.011) ** 2)
            if gilt:
                gold |= (np.abs(np.abs(YY - b) - 0.024) < 0.0032)
        # label in the second compartment from the top
        if len(bands) >= 3 and rng.random() < 0.85:
            ya, yb = bands[-2] + 0.035, bands[-1] - 0.035
            lab = (YY > ya) & (YY < yb) & (np.abs(XX) < 0.86)
            lc = rgb8(*LABELS[int(rng.integers(0, len(LABELS)))])
            col = np.where(lab[..., None], lc[None, None, :] * (0.9 + 0.2 * rng.random()), col)
            edge = lab & ~((YY > ya + 0.008) & (YY < yb - 0.008) & (np.abs(XX) < 0.78))
            gold |= edge
            hgt -= np.where(lab, 0.0006, 0.0)
            ny = int(rng.integers(1, 4))
            for k in range(ny):
                yc = ya + (k + 1) * (yb - ya) / (ny + 1)
                half = rng.uniform(0.25, 0.62)
                gold |= (np.abs(YY - yc) < 0.006) & (np.abs(XX) < half)
        # tooling in the other compartments
        orn = int(rng.integers(0, 4))
        comps = [(bands[k], bands[k + 1]) for k in range(len(bands) - 1)] + [(0.03, bands[0])]
        for k, (ya, yb) in enumerate(comps):
            if k == len(bands) - 2 or orn == 0:
                continue
            yc = (ya + yb) / 2
            ay = (YY - yc) * (SP_H / SP_W) * 2.0       # same scale as x
            if orn == 1:
                gold |= (np.abs(XX) + np.abs(ay)) < 0.42
                gold &= ~((np.abs(XX) + np.abs(ay)) < 0.24)
            elif orn == 2:
                gold |= (XX ** 2 + ay ** 2) < 0.07
                for dx, dy in ((0.45, 0), (-0.45, 0), (0, 0.45), (0, -0.45)):
                    gold |= ((XX - dx) ** 2 + (ay - dy) ** 2) < 0.016
            else:
                gold |= (np.abs(np.abs(XX) - 0.5) < 0.05) & (np.abs(ay) < 0.9 * (yb - ya) * (SP_H / SP_W))
    elif kind == 2:
        for b in (0.3, 0.7):
            hgt += 0.002 * np.exp(-((YY - b) / 0.008) ** 2)
            col = col * (1.0 - 0.25 * np.exp(-((YY - b) / 0.012) ** 2))[..., None]
        if rng.random() < 0.6:
            lab = (np.abs(YY - 0.84) < 0.05) & (np.abs(XX) < 0.7)
            col = np.where(lab[..., None], rgb8(60, 40, 30)[None, None, :], col)
    else:
        # cloth or plain leather: ruled lines at head and tail, a stamped device
        ink_gold = rng.random() < 0.65
        lines = np.zeros((h, w), dtype=bool)
        for b in (0.05, 0.075, 0.925, 0.95):
            lines |= np.abs(YY - b) < 0.0045
        yc = float(rng.uniform(0.45, 0.75))
        ay = (YY - yc) * (SP_H / SP_W) * 2.0
        dev = int(rng.integers(0, 3))
        if dev == 0:
            lines |= (np.abs(XX) + np.abs(ay) * 0.6) < 0.5
        elif dev == 1:
            lines |= (np.abs(np.sqrt(XX ** 2 + ay ** 2) - 0.45) < 0.09)
        else:
            lines |= (np.abs(ay) < 1.6) & (np.abs(np.abs(XX) - 0.35) < 0.07)
        if rng.random() < 0.5:
            ya, yb = 0.80, 0.90
            lab = (YY > ya) & (YY < yb) & (np.abs(XX) < 0.8)
            col = np.where(lab[..., None], PAPER[None, None, :] * 0.85, col)
            bars = lab & (np.abs(YY - 0.85) < 0.008) & (np.abs(XX) < 0.5)
            col = np.where(bars[..., None], rgb8(50, 44, 40)[None, None, :], col)
            lines &= ~lab
        if ink_gold:
            gold |= lines
        else:
            col = np.where(lines[..., None], col * 0.35, col)
    # wear at head and tail, fading
    wn = noise(h, w, 3000 + i, 0.05, 0.003, w / 720.0, beta=1.2)
    wear = np.clip((np.maximum((0.03 - YY) * 0.5, YY - 0.955) * 22 + wn * 0.35), 0, 1) * (kind != 2)
    col = lerp(col, col * 1.5 + 0.05, wear[..., None] * 0.7)
    gold &= wear < 0.5
    gold &= (noise(h, w, 4000 + i, 0.02, 0.002, w / 720.0, beta=0.8) < 1.45)        # rubbed gilt
    col = np.where(gold[..., None], GOLD[None, None, :] * (0.85 + 0.1 * wn[..., None]), col)
    metal[gold] = 1.0
    sm = np.where(gold, 0.72, sm - 0.2 * wear)
    hgt += np.where(gold, -0.0003, 0.0)
    # the round of the back, and its shade
    rnd = np.sqrt(np.clip(1 - (XX * 0.985) ** 2, 0, 1))
    hgt += 0.016 * rnd
    shade = (0.26 + 0.74 * np.clip(1 - XX ** 2, 0, 1) ** 0.6) * (0.5 + 0.5 * smooth(YY / 0.035)) * (0.84 + 0.16 * smooth((1.0 - YY) / 0.5))
    col = col * shade[..., None]
    nrm = normal_map(hgt, 720.0, 1.0, wrap=False)
    return np.clip(col, 0, 1), nrm, metal, np.clip(sm, 0.02, 1)


def tex_books(N=BN):
    col = np.zeros((N, N, 3), dtype=F32)
    nrm = np.zeros((N, N, 3), dtype=F32)
    nrm[...] = (0.5, 0.5, 1.0)
    metal = np.zeros((N, N), dtype=F32)
    sm = np.full((N, N), 0.2, dtype=F32)

    def put(R, c, n=None, m=None, s=None, pad=3):
        x, y, w, h = R[0] - pad, R[1] - pad, R[2] + 2 * pad, R[3] + 2 * pad
        col[y:y + h, x:x + w] = c
        if n is not None:
            nrm[y:y + h, x:x + w] = n
        if m is not None:
            metal[y:y + h, x:x + w] = m
        if s is not None:
            sm[y:y + h, x:x + w] = s

    for i in range(SP_COLS * SP_ROWS):
        c, n, m, s = make_spine(i, SPINE_COLOUR[i])
        put(spine_cell(i), c, n, m, s, pad=0)

    # page blocks: leaves run along v (front edge at v0), covers at both sides
    for k, R in enumerate(R_PAGES):
        w, h = R[2] + 6, R[3] + 6
        rng = np.random.default_rng(500 + k)
        leaves = np.repeat(rng.normal(0, 1, (1, w)).astype(F32), h, axis=0)
        n1 = noise(h, w, 510 + k, 0.2, 0.01, 1.0, beta=1.5, stretch=(4.0, 1.0)) if False else np.zeros((h, w), dtype=F32)
        base = PAPER if k == 0 else GOLD * 0.9
        c = base[None, None, :] * (0.86 + 0.07 * leaves[..., None] + 0.03 * n1[..., None])
        xx = (np.arange(w, dtype=F32) + 0.5)[None, :] / w
        yy = (np.arange(h, dtype=F32) + 0.5)[:, None] / h
        board = (xx < 0.07) | (xx > 0.93)
        c = np.where(np.broadcast_to(board, (h, w))[..., None], rgb8(52, 38, 30)[None, None, :], c)
        shade = (0.25 + 0.75 * smooth(1.0 - yy / 0.75)) * (0.75 + 0.25 * smooth(np.minimum(xx, 1 - xx) / 0.12))
        c = c * shade[..., None]
        hg = 0.0006 * leaves - np.where(np.broadcast_to(board, (h, w)), -0.002, 0.0)
        put(R, c, normal_map(hg, 700.0, 1.0, wrap=False), (0.0 if k == 0 else 1.0) * (~np.broadcast_to(board, (h, w))),
            np.where(np.broadcast_to(board, (h, w)), 0.3, 0.2 if k == 0 else 0.6))

    for k, R in enumerate(R_SWATCH):
        w, h = R[2] + 6, R[3] + 6
        c, hg, s = leather(h, w, 600 + k, rgb8(*PALETTE[k]), PAL_KIND[k])
        put(R, c * 0.8, normal_map(hg, 720.0, 1.0, wrap=False), 0.0, s)

    # scroll end (rolled parchment), scroll body, plain paper
    w = h = 128
    yy, xx = np.mgrid[0:h, 0:w].astype(F32)
    rr = np.sqrt((xx - 63.5) ** 2 + (yy - 63.5) ** 2) / 60.0
    th = np.arctan2(yy - 63.5, xx - 63.5)
    spiral = 0.5 + 0.5 * np.cos((rr * 5.0 - th / (2 * math.pi)) * 2 * math.pi)
    c = lerp(rgb8(92, 72, 46), rgb8(170, 150, 108), smooth(spiral * 1.2)[..., None]) * np.clip(0.35 + 0.65 * rr, 0, 1)[..., None]
    c = np.where((rr < 0.18)[..., None], rgb8(40, 28, 20)[None, None, :], c)
    put(R_SCROLL_END, c, pad=3)
    n2 = noise(h, w, 701, 0.3, 0.01, 1.0, beta=1.8)
    c = PAPER[None, None, :] * (0.82 + 0.06 * n2[..., None]) * rgb8(250, 232, 196)[None, None, :] / PAPER[None, None, :].max()
    band = (np.abs(xx - 64) < 7)
    c2 = np.where(band[..., None], rgb8(110, 30, 30)[None, None, :], c)
    put(R_SCROLL_BODY, c2 * (0.6 + 0.4 * np.sin(yy / 127.0 * math.pi))[..., None], pad=3)
    put(R_PAPER_PLAIN, PAPER[None, None, :] * (0.92 + 0.04 * n2[..., None]), pad=3)

    # front covers
    for k, R in enumerate(R_COVER):
        w, h = R[2] + 6, R[3] + 6
        pal = COVER_COLOUR[k]
        c, hg, s = leather(h, w, 800 + k, rgb8(*PALETTE[pal]), PAL_KIND[pal])
        xx = ((np.arange(w, dtype=F32) + 0.5) / w * 2 - 1)[None, :]
        yy = ((np.arange(h, dtype=F32) + 0.5) / h * 2 - 1)[:, None]
        XX, YY = np.broadcast_to(xx, (h, w)), np.broadcast_to(yy, (h, w))
        ax, ay = np.abs(XX) * w / 2, np.abs(YY) * h / 2          # px from the centre
        ex, ey = w / 2 - ax, h / 2 - ay                          # px from the edges
        e = np.minimum(ex, ey)
        gold = (np.abs(e - 16) < 1.6) | (np.abs(e - 22) < 0.9)
        if k % 2 == 0:
            gold |= (np.abs(ax / 46 + ay / 70 - 1.0) < 0.05) | ((ax / 46 + ay / 70) < 0.28)
        else:
            gold |= (np.abs(np.sqrt(ax ** 2 + ay ** 2) - 44) < 2.2) | (np.sqrt(ax ** 2 + ay ** 2) < 12)
        corner = (np.abs((ex - 34) ** 2 + (ey - 34) ** 2 - 90) < 40) & (e > 22)
        gold |= corner
        m = gold.astype(F32)
        c = np.where(gold[..., None], GOLD[None, None, :], c)
        hg = hg - np.where(gold, 0.0004, 0.0)
        c = c * (0.7 + 0.3 * smooth(e / 10.0))[..., None]
        put(R, c, normal_map(hg, 500.0, 1.0, wrap=False), m, np.where(gold, 0.7, s))

    # open spread: two pages, gutter, greeked text, an illuminated block and a figure
    R = R_SPREAD
    w, h = R[2] + 6, R[3] + 6
    rng = np.random.default_rng(900)
    n2 = noise(h, w, 901, 0.4, 0.01, 1.0, beta=1.8)
    c = np.broadcast_to(PAPER[None, None, :], (h, w, 3)) * (0.94 + 0.04 * n2[..., None])
    c = np.array(c, dtype=F32)
    xx = (np.arange(w, dtype=F32) + 0.5)[None, :]
    gut = np.exp(-((xx - w / 2) / 14.0) ** 2)
    c *= (1.0 - 0.55 * gut)[..., None] * (0.78 + 0.22 * smooth(np.minimum(xx, w - xx) / 12.0))[..., None]
    greek(c, rng, 26, 26, w // 2 - 22, h - 28, line=7)
    greek(c, rng, w // 2 + 22, 26, w - 26, h - 150, line=7)
    c[h - 60:h - 28, 26:58] = rgb8(124, 34, 30) * 0.9
    c[h - 54:h - 34, 32:52] = GOLD * 0.9
    yy = (np.arange(h, dtype=F32) + 0.5)[:, None]
    fig = np.abs(np.sqrt((xx - (w * 0.75)) ** 2 + (yy - (h - 90)) ** 2) - 44) < 1.6
    fig |= (np.abs(xx - w * 0.75) < 1.0) & (np.abs(yy - (h - 90)) < 50)
    fig |= (np.abs(yy - (h - 90)) < 1.0) & (np.abs(xx - w * 0.75) < 50)
    c = np.where(fig[..., None], rgb8(40, 52, 96)[None, None, :], c)
    hg = -0.004 * np.broadcast_to(gut, (h, w))
    put(R, c, normal_map(hg.astype(F32), 400.0, 1.0, wrap=False), 0.0, 0.2)

    # archive box front: marbled paper, cloth spine strip, brass label holder
    R = R_BOX
    w, h = R[2] + 6, R[3] + 6
    n1 = noise(h, w, 950, 0.3, 0.02, 1.0, beta=2.2)
    n2 = noise(h, w, 951, 0.3, 0.02, 1.0, beta=2.2)
    marb = np.sin((n1 * 3.0 + n2 * 2.0) * 3.0)
    c = lerp(rgb8(58, 62, 78), rgb8(128, 110, 86), smooth(marb * 0.5 + 0.5)[..., None])
    xx = (np.arange(w, dtype=F32) + 0.5)[None, :]
    yy = (np.arange(h, dtype=F32) + 0.5)[:, None]
    e = np.minimum(np.minimum(xx, w - xx), np.minimum(yy, h - yy))
    c = np.where((e < 22)[..., None], rgb8(64, 40, 30)[None, None, :], c)
    lab = (np.abs(xx - w / 2) < 62) & (np.abs(yy - h * 0.62) < 30)
    lab_in = (np.abs(xx - w / 2) < 52) & (np.abs(yy - h * 0.62) < 21)
    m = (lab & ~lab_in).astype(F32)
    c = np.where(lab[..., None], GOLD[None, None, :] * 0.9, c)
    c = np.where(lab_in[..., None], PAPER[None, None, :] * 0.88, c)
    ring = np.abs(np.sqrt((xx - w / 2) ** 2 + (yy - h * 0.30) ** 2) - 20) < 3.5
    c = np.where(ring[..., None], GOLD[None, None, :] * 0.85, c)
    m = np.maximum(m, ring.astype(F32))
    c = c * (0.62 + 0.38 * smooth(e / 9.0))[..., None]
    put(R, c, None, m, np.where(m > 0, 0.7, 0.25))

    # loose sheets
    for k, R in enumerate(R_SHEET):
        w, h = R[2] + 6, R[3] + 6
        rng = np.random.default_rng(970 + k)
        n2 = noise(h, w, 971 + k, 0.4, 0.02, 1.0, beta=1.8)
        c = np.array(np.broadcast_to(PAPER[None, None, :], (h, w, 3)) * (0.95 + 0.05 * n2[..., None]), dtype=F32)
        greek(c, rng, 14, 16, w - 14, h - (120 if k else 18), line=6, strength=0.6)
        if k:
            c[h - 110:h - 22, 18:w - 18] = lerp(c[h - 110:h - 22, 18:w - 18], rgb8(86, 100, 120), 0.5)
        put(R, c, None, 0.0, 0.15)
    return lin_to_srgb(col), nrm, ms_map(metal, sm)


# ----------------------------------------------------------------------------- parquet: 7 m sheet, herringbone at 45 degrees
FLOOR_M = 7.0
PLANK_W = 0.25 / math.sqrt(2.0)     # the pattern then repeats every 0.25 m along Y and 1.0 m along X
PLANK_N = 4


def tex_floor(N=2048):
    ppm = N / FLOOR_M
    x = ((np.arange(N, dtype=np.float64) + 0.5) / ppm)[None, :]
    y = ((np.arange(N, dtype=np.float64) + 0.5) / ppm)[:, None]
    r2 = math.sqrt(2.0)
    a = (x + y) / r2 / PLANK_W
    b = (y - x) / r2 / PLANK_W
    i, j = np.floor(a), np.floor(b)
    n = PLANK_N
    s = np.mod(i - j, 2 * n)
    horiz = s < n
    i0 = np.where(horiz, i - s, i)
    j0 = np.where(horiz, j, j - (2 * n - 1 - s))
    along = np.where(horiz, (a - i0) / n, (b - j0) / n)
    across = np.where(horiz, b - j, a - i)
    # plank centre in world metres, wrapped to the sheet, as its id
    ca = np.where(horiz, i0 + n / 2.0, i0 + 0.5) * PLANK_W
    cb = np.where(horiz, j0 + 0.5, j0 + n / 2.0) * PLANK_W
    cx = np.mod((ca - cb) / r2, FLOOR_M)
    cy = np.mod((ca + cb) / r2, FLOOR_M)
    qx = np.round(cx / (0.125 / 2)).astype(np.int64) % 112
    qy = np.round(cy / (0.125 / 2)).astype(np.int64) % 112
    pid = qx * 131 + qy * 7 + horiz * 7919
    hsh = np.sin(pid.astype(np.float64) * 12.9898 + 4.1) * 43758.5453
    r1 = (hsh - np.floor(hsh)).astype(F32)
    hsh2 = np.sin(pid.astype(np.float64) * 78.233 + 1.7) * 24634.6345
    r2n = (hsh2 - np.floor(hsh2)).astype(F32)
    along, across = along.astype(F32), across.astype(F32)

    # grain runs along each plank: two sheets of drawn-out noise, one for each direction, read through rotated coordinates is costly;
    # instead a grain that is isotropic at the small scale plus a streak function of the across coordinate
    ga = noise(N, N, 301, 0.5, 0.004, FLOOR_M, beta=1.6)
    gb = noise(N, N, 302, 2.5, 0.3, FLOOR_M, beta=2.2)
    streak = np.sin((across * 9.0 + r1 * 40.0) * 2.0 + np.sin(along * (5.0 + 6.0 * r2n) + r1 * 9.0) * 1.3)
    streak2 = np.sin(across * 37.0 + r2n * 50.0 + along * 3.0)
    tone = 0.5 + 0.20 * (r1 - 0.5) * 2.0 * 0.6 + 0.07 * streak + 0.035 * streak2 + 0.03 * ga + 0.05 * gb
    tone = np.where(r2n > 0.93, tone - 0.14, tone)
    tone = np.where(r2n < 0.06, tone + 0.10, tone)
    # joints: a fine V between planks
    e_ac = np.minimum(across, 1 - across) * PLANK_W
    e_al = np.minimum(along, 1 - along) * PLANK_W * n
    e = np.minimum(e_ac, e_al).astype(F32)
    joint = np.clip(1 - e / 0.0045, 0, 1)
    h = (-0.0016 * joint ** 1.5 + 0.00012 * ga + 0.0002 * (r1[...] - 0.5) + 0.00015 * streak2).astype(F32)
    c = lerp(rgb8(118, 76, 42), rgb8(176, 126, 74), np.clip(tone, 0, 1)[..., None])
    c = lerp(c, rgb8(150, 104, 62), 0.25)
    wearn = noise(N, N, 303, 3.0, 0.4, FLOOR_M, beta=2.4)
    c = c * (1.0 + 0.05 * wearn[..., None])
    c = c * (1.0 - 0.62 * joint[..., None] ** 1.2)
    scr = noise(N, N, 304, 0.6, 0.003, FLOOR_M, beta=0.9, stretch=(9.0, 1.0)) + noise(N, N, 305, 0.6, 0.003, FLOOR_M, beta=0.9, stretch=(1.0, 9.0))
    scratch = np.clip((scr - 2.6) / 1.2, 0, 1)
    c = lerp(c, c * 1.25 + 0.01, scratch[..., None] * 0.5)
    sm = np.clip(0.57 + 0.035 * wearn - 0.30 * joint - 0.22 * scratch + 0.03 * (r1 - 0.5), 0.05, 1).astype(F32)
    return lin_to_srgb(c.astype(F32)), normal_map(h, ppm, 1.0), ms_map(np.zeros((N, N), dtype=F32), sm)


# ----------------------------------------------------------------------------- brass: four 0.5 m swatches on a 1024 sheet
def brass_uv(sw, u, v):
    u = min(max(u, 0.02), 0.98)
    v = min(max(v, 0.02), 0.98)
    return ((sw % 2 + u) / 2.0, (sw // 2 + v) / 2.0)


BR_POLISHED, BR_AGED, BR_STUD, BR_IRON = 0, 1, 2, 3


def tex_brass(N=1024):
    Hh = N // 2
    col = np.zeros((N, N, 3), dtype=F32)
    h = np.zeros((N, N), dtype=F32)
    sm = np.zeros((N, N), dtype=F32)
    ppm = Hh / 0.5
    for sw in range(4):
        sl = (slice((sw // 2) * Hh, (sw // 2 + 1) * Hh), slice((sw % 2) * Hh, (sw % 2 + 1) * Hh))
        br = noise(Hh, Hh, 400 + sw, 0.3, 0.002, 0.5, beta=1.0, stretch=(1.0, 24.0))
        bl = noise(Hh, Hh, 410 + sw, 0.4, 0.03, 0.5, beta=2.2)
        hh = 0.00006 * br
        if sw == BR_POLISHED:
            c = BRASS[None, None, :] * (0.93 + 0.05 * br[..., None] + 0.04 * bl[..., None])
            s = 0.80 + 0.03 * br - 0.05 * np.clip(bl, 0, 2)
        elif sw == BR_AGED:
            pat = smooth(bl * 0.22 + 0.4)
            c = lerp(rgb8(156, 116, 58), rgb8(112, 88, 50), pat[..., None]) * (0.95 + 0.05 * br[..., None])
            s = 0.55 - 0.22 * pat
        elif sw == BR_STUD:
            yy, xx = np.mgrid[0:Hh, 0:Hh].astype(F32)
            xm, ym = (xx + 0.5) / ppm, (yy + 0.5) / ppm
            c = BRASS[None, None, :] * (0.9 + 0.05 * br[..., None] + 0.04 * bl[..., None])
            xs = ((xm / 0.0625) % 1.0 - 0.5) * 0.0625
            for y0 in (0.035, 0.465):
                rr = np.sqrt(xs ** 2 + (ym - y0) ** 2)
                hh = hh + 0.006 * np.sqrt(np.clip(1 - (rr / 0.014) ** 2, 0, 1))
            hh = hh - 0.0015 * np.exp(-((np.minimum(ym, 0.5 - ym) - 0.07) / 0.004) ** 2)
            s = 0.78 + 0.03 * br
        else:
            c = rgb8(34, 31, 30)[None, None, :] * (0.9 + 0.12 * bl[..., None] + 0.06 * br[..., None])
            s = 0.42 + 0.06 * bl
        col[sl] = c
        h[sl] = hh
        sm[sl] = s
    occ, _ = cavity(h, ppm)
    col *= (0.45 + 0.55 * occ)[..., None]
    return lin_to_srgb(col), normal_map(h, ppm, 1.0), ms_map(np.ones((N, N), dtype=F32), np.clip(sm, 0, 1))


# ----------------------------------------------------------------------------- props sheet (2048 px, laid out in pixels)
PN = 2048
P_RUG = (0, 0, 1024, 608)             # a quarter of the rug: (0, 0) is the rug's corner, (1024, 608) its centre
P_GLOBE = (1024, 0, 1024, 512)        # equirectangular
P_STRIP = (1024, 512, 1024, 96)       # unlit green lamp glass (left half), ebony (right half)
P_MEDAL = (0, 608, 512, 512)          # floor medallion
P_MARBLE = (512, 608, 512, 512)
P_LEATHER = (1024, 608, 1024, 512)    # desk top: green leather in a tooled gold border
P_GLASS = (0, 1120, 384, 928)         # a cabinet door's glass at night, books dim behind it
P_PARCH = (384, 1120, 256, 256)       # parchment
P_FELT = (640, 1120, 256, 256)        # dark felt / baize
RUG_M = (5.4, 3.2)


def p_rect(R, inset=2):
    return ((R[0] + inset) / PN, (R[1] + inset) / PN, (R[0] + R[2] - inset) / PN, (R[1] + R[3] - inset) / PN)


def tex_props(N=PN):
    col = np.zeros((N, N, 3), dtype=F32)
    col[...] = rgb8(60, 50, 44)
    h = np.zeros((N, N), dtype=F32)
    metal = np.zeros((N, N), dtype=F32)
    sm = np.full((N, N), 0.2, dtype=F32)

    def view(R):
        return (slice(R[1], R[1] + R[3]), slice(R[0], R[0] + R[2]))

    # --- rug quarter, metres from the rug's corner: x 0..2.7 (long side), y 0..1.6
    sl = view(P_RUG)
    w, hh = P_RUG[2], P_RUG[3]
    ppm = w / 2.7
    X = ((np.arange(w, dtype=F32) + 0.5) / ppm)[None, :]
    Y = ((np.arange(hh, dtype=F32) + 0.5) / ppm)[:, None]
    X, Y = np.broadcast_to(X, (hh, w)), np.broadcast_to(Y, (hh, w))
    RED, INDIGO, IVORY, OCHRE, NAVY, ROSE = rgb8(122, 30, 30), rgb8(34, 48, 92), rgb8(206, 188, 150), rgb8(176, 128, 56), rgb8(22, 26, 48), rgb8(160, 76, 64)
    c = np.empty((hh, w, 3), dtype=F32)
    c[...] = RED
    xe = X - 0.07           # past the fringe
    e = np.minimum(xe, Y)   # distance in from the woven edge
    # fringe at the short end
    fr = X < 0.07
    # borders: guard, main border, guard
    c = np.where((e < 0.05)[..., None], NAVY, c)
    c = np.where(((e >= 0.05) & (e < 0.10))[..., None], IVORY, c)
    c = np.where(((e >= 0.10) & (e < 0.14))[..., None], OCHRE, c)
    main = (e >= 0.14) & (e < 0.42)
    c = np.where(main[..., None], INDIGO, c)
    c = np.where(((e >= 0.42) & (e < 0.46))[..., None], OCHRE, c)
    c = np.where(((e >= 0.46) & (e < 0.50))[..., None], IVORY, c)
    # motifs along the main border: rosettes joined by a vine, every 0.3 m (the long side) and 0.275 m (the short side)
    ce = 0.28
    along_long = (xe - 0.28) / 0.3025          # 8 motifs from the corner to the centre
    along_short = (Y - 0.28) / 0.264           # 5 motifs
    for along, dist in ((along_long, Y), (along_short, xe)):
        on = main & (dist < 0.42) & (dist >= 0.14) & (along > -0.5)
        fx = (along + 0.5) % 1.0 - 0.5
        fy = (dist - ce) / 0.3025
        rr = np.sqrt(fx ** 2 + fy ** 2)
        th = np.arctan2(fy, fx)
        flower = rr < 0.30 * (0.7 + 0.3 * np.cos(th * 6.0))
        c = np.where((on & flower)[..., None], ROSE, c)
        c = np.where((on & (rr < 0.10))[..., None], IVORY, c)
        vine = (np.abs(fy - 0.22 * np.sin(along * 2 * math.pi)) < 0.035) & ~flower
        c = np.where((on & vine)[..., None], OCHRE, c)
        leaf = (np.abs(np.abs(fx) - 0.5) < 0.09) & (np.abs(fy) < 0.2) & ((np.abs(np.abs(fx) - 0.5) / 0.09 + np.abs(fy) / 0.2) < 1)
        c = np.where((on & leaf)[..., None], IVORY, c)
    # field: lattice of small diamonds, a big medallion at the centre, a spandrel in the corner
    field = e >= 0.50
    fx, fy = X - 2.7, Y - 1.6            # from the rug's centre
    lat_u = ((fx + fy) / 0.21 + 0.5) % 1.0 - 0.5
    lat_v = ((fx - fy) / 0.21 + 0.5) % 1.0 - 0.5
    dot = (np.abs(lat_u) + np.abs(lat_v)) < 0.22
    c = np.where((field & dot)[..., None], rgb8(150, 52, 44), c)
    dot2 = (np.abs(lat_u) + np.abs(lat_v)) < 0.09
    c = np.where((field & dot2)[..., None], OCHRE, c)
    md = np.abs(fx) / 1.25 + np.abs(fy) / 0.80
    c = np.where((field & (md < 1.0))[..., None], NAVY, c)
    c = np.where((field & (md < 0.93))[..., None], IVORY, c)
    c = np.where((field & (md < 0.88))[..., None], INDIGO, c)
    rr = np.sqrt((fx / 1.0) ** 2 + (fy / 0.72) ** 2)
    th = np.arctan2(fy / 0.72, fx / 1.0)
    star = rr < 0.62 * (0.68 + 0.32 * np.cos(th * 8.0))
    c = np.where((field & star)[..., None], RED, c)
    c = np.where((field & (rr < 0.40 * (0.75 + 0.25 * np.cos(th * 8.0 + math.pi))))[..., None], OCHRE, c)
    c = np.where((field & (rr < 0.20))[..., None], IVORY, c)
    c = np.where((field & (rr < 0.11))[..., None], NAVY, c)
    for kx in (0.55, 0.9):
        lob = np.sqrt(((np.abs(fx) - 1.25 * kx - 0.55) / 0.16) ** 2 + (fy / 0.10) ** 2) < 1.0
        c = np.where((field & lob & (md >= 1.0))[..., None], INDIGO, c)
    sp = np.sqrt(((xe - 0.5) / 0.80) ** 2 + ((Y - 0.5) / 0.55) ** 2) * (1.0 + 0.10 * np.cos(np.arctan2(Y - 0.5, xe - 0.5) * 12.0))
    c = np.where((field & (sp < 1.0))[..., None], INDIGO, c)
    c = np.where((field & (np.abs(sp - 1.0) < 0.05))[..., None], IVORY, c)
    c = np.where((field & (sp < 0.62))[..., None], ROSE, c)
    c = np.where((field & (sp < 0.40))[..., None], OCHRE, c)
    c = np.where((field & (sp < 0.22))[..., None], IVORY, c)
    # weave, wear and the fringe
    yy, xx = np.mgrid[0:hh, 0:w]
    knots = 0.5 + 0.5 * np.sin(xx * math.pi * 0.9) * np.sin(yy * math.pi * 0.9)
    wn = noise(hh, w, 601, 1.0, 0.004, w / ppm, beta=1.4)
    wl = noise(hh, w, 602, 2.0, 0.2, w / ppm, beta=2.2)
    c = c * (0.86 + 0.10 * knots[..., None] + 0.05 * wn[..., None]) * (1.0 + 0.10 * wl[..., None])
    c = lerp(c, rgb8(120, 100, 84), np.clip(wl * 0.12 + 0.06, 0, 0.3)[..., None])       # faded with age
    tass = 0.5 + 0.5 * np.sin(Y * 2 * math.pi / 0.022)
    frc = lerp(rgb8(96, 84, 66), rgb8(206, 192, 160), smooth(tass)[..., None]) * (0.75 + 0.25 * smooth(X / 0.05))[..., None]
    c = np.where(fr[..., None], frc, c)
    col[sl] = c
    h[sl] = 0.0012 * knots + 0.0006 * wn + np.where(fr, -0.002 + 0.0015 * tass, 0.0)
    sm[sl] = 0.08

    # --- globe: antique map
    sl = view(P_GLOBE)
    w, hh = P_GLOBE[2], P_GLOBE[3]
    lat = (((np.arange(hh, dtype=F32) + 0.5) / hh - 0.5) * math.pi)[:, None]
    lon = (((np.arange(w, dtype=F32) + 0.5) / w) * 2 * math.pi)[None, :]
    n1 = noise(hh, w, 611, 1.0, 0.05, 2.0, beta=2.6)
    n2 = noise(hh, w, 612, 0.2, 0.01, 2.0, beta=2.0)
    land_f = n1 + 0.25 * n2 - 0.35 + 0.5 * np.cos(lat * 2.0) * 0.0 - 1.6 * smooth((np.abs(lat) - 1.15) / 0.3) * 0.0
    land_f = np.where(np.abs(lat) > 1.32, 1.0, land_f)                 # polar caps
    land = land_f > 0.25
    coast = np.abs(land_f - 0.25) < 0.05
    sea = lerp(rgb8(70, 110, 108), rgb8(120, 150, 132), smooth(n1 * 0.3 + 0.5)[..., None])
    hill = smooth(land_f * 0.6)
    ld = lerp(rgb8(196, 170, 110), rgb8(132, 124, 70), hill[..., None])
    ld = lerp(ld, rgb8(150, 96, 60), np.clip(n2 * 0.25, 0, 0.4)[..., None])
    c = np.where(land[..., None], ld, sea)
    c = np.where(coast[..., None], rgb8(64, 48, 34), c)
    c = np.where((np.abs(lat) > 1.32)[..., None] & np.ones((hh, w, 1), dtype=bool), rgb8(208, 200, 176), c)
    grat = (np.abs(((lon / (math.pi / 12)) + 0.5) % 1.0 - 0.5) < 0.012 / np.maximum(np.cos(lat), 0.15)) | (np.abs(((lat / (math.pi / 12)) + 0.5) % 1.0 - 0.5) < 0.014)
    c = np.where(np.broadcast_to(grat, (hh, w))[..., None], c * 0.62, c)
    eq = (np.abs(lat) < 0.012) | (np.abs(np.abs(lat) - 0.409) < 0.006)
    c = np.where(np.broadcast_to(eq, (hh, w))[..., None], rgb8(120, 40, 34), c)
    age = noise(hh, w, 613, 1.5, 0.1, 2.0, beta=2.0)
    c = c * (0.9 + 0.08 * age[..., None]) * rgb8(250, 236, 200)
    col[sl] = c
    sm[sl] = 0.62
    h[sl] = np.where(land, 0.0003, 0.0)

    # --- strip: lamp glass unlit, ebony
    sl = view(P_STRIP)
    w, hh = P_STRIP[2], P_STRIP[3]
    c = np.empty((hh, w, 3), dtype=F32)
    c[:, :w // 2] = rgb8(20, 96, 58)
    c[:, w // 2:] = rgb8(26, 22, 22)
    col[sl] = c
    sm[sl] = 0.85

    # --- medallion: compass star in oak, walnut and brass, 2.4 m across
    sl = view(P_MEDAL)
    w = P_MEDAL[2]
    x = (((np.arange(w, dtype=F32) + 0.5) / w) * 2 - 1)[None, :]
    y = (((np.arange(w, dtype=F32) + 0.5) / w) * 2 - 1)[:, None]
    rr = np.sqrt(x * x + y * y)
    th = np.arctan2(y, x)
    gn = noise(w, w, 621, 0.3, 0.004, 2.4, beta=1.5, stretch=(1.0, 10.0))
    OAK, OAK_D, WAL, WAL_D = rgb8(170, 122, 72), rgb8(128, 86, 48), rgb8(74, 46, 30), rgb8(44, 27, 18)
    c = np.empty((w, w, 3), dtype=F32)
    c[...] = WAL
    met = np.zeros((w, w), dtype=F32)

    def star(n, r_out, r_in, rot):
        a = ((th - rot) / (2 * math.pi / n) + 0.5) % 1.0 - 0.5          # -0.5..0.5 within a point
        edge = r_out * r_in / (r_in + (r_out - r_in) * np.abs(a) * 2.0)   # straight-sided star in polar form (approx.)
        return rr < edge, a > 0

    ins, half = star(8, 0.60, 0.20, math.pi / 8)
    c = np.where(ins[..., None], np.where(half[..., None], OAK_D, OAK), c)
    ins, half = star(4, 0.86, 0.17, 0.0)
    c = np.where(ins[..., None], np.where(half[..., None], OAK, WAL_D), c)
    ringb = (np.abs(rr - 0.90) < 0.012) | (np.abs(rr - 0.985) < 0.012)
    c = np.where(((rr > 0.90) & (rr < 0.985))[..., None], np.where(((th / (math.pi / 16)) % 2.0 < 1.0)[..., None], OAK_D, WAL_D), c)
    c = np.where((rr < 0.07)[..., None], WAL_D, c)
    ringb |= np.abs(rr - 0.07) < 0.01
    c = c * (0.92 + 0.07 * gn[..., None])
    c = np.where(ringb[..., None], BRASS * 0.9, c)
    met[ringb] = 1.0
    col[sl] = c
    metal[sl] = met
    sm[sl] = np.where(ringb, 0.74, 0.55)

    # --- marble
    sl = view(P_MARBLE)
    w = P_MARBLE[2]
    n1 = noise(w, w, 631, 1.0, 0.03, 1.0, beta=2.4)
    n2 = noise(w, w, 632, 0.3, 0.004, 1.0, beta=1.8)
    vein = np.exp(-(np.abs(n1 + 0.3 * n2) / 0.08) ** 2)
    c = lerp(rgb8(168, 160, 146), rgb8(92, 90, 94), (vein * 0.6)[..., None]) * (0.95 + 0.04 * n2[..., None])
    col[sl] = c
    sm[sl] = 0.55

    # --- desk leather with a tooled border
    sl = view(P_LEATHER)
    w, hh = P_LEATHER[2], P_LEATHER[3]
    n1 = noise(hh, w, 641, 0.05, 0.003, 3.0, beta=1.3)
    n2 = noise(hh, w, 642, 1.0, 0.1, 3.0, beta=2.2)
    c = rgb8(26, 62, 44)[None, None, :] * (1.0 + 0.10 * n1[..., None] + 0.10 * n2[..., None])
    xx = (np.arange(w, dtype=F32) + 0.5)[None, :]
    yy = (np.arange(hh, dtype=F32) + 0.5)[:, None]
    e = np.minimum(np.minimum(xx, w - xx), np.minimum(yy, hh - yy))
    g1 = (np.abs(e - 30) < 2.5) | (np.abs(e - 40) < 1.2)
    ge = (np.abs(e - 52) < 5) & ((((xx + yy) / 14.0) % 1.0) < 0.5)
    gold = np.broadcast_to(g1 | ge, (hh, w))
    c = np.where(gold[..., None], GOLD * 0.9, c)
    col[sl] = c
    metal[sl] = gold
    sm[sl] = np.where(gold, 0.7, 0.38 + 0.05 * n2)
    h[sl] = 0.0004 * n1 - np.where(gold, 0.0005, 0.0)

    # --- cabinet glass at night: dim spines on three shelves, moonlit streaks
    sl = view(P_GLASS)
    w, hh = P_GLASS[2], P_GLASS[3]
    rng = np.random.default_rng(651)
    c = np.zeros((hh, w, 3), dtype=F32)
    c[...] = rgb8(10, 11, 16)
    # shelf boards at the wall's own heights: the pane runs from z = 1.09 to 2.99
    z0, z1 = 1.09, 2.99
    zpx = lambda z: int((z - z0) / (z1 - z0) * hh)
    for (za, zb) in ((1.03, 1.71), (1.76, 2.40), (2.45, 3.05)):
        x = 0
        while x < w:
            bw = int(rng.integers(22, 52))
            bh = (zb - za) * rng.uniform(0.6, 0.92)
            pal = rgb8(*PALETTE[int(rng.integers(0, len(PALETTE)))])
            ya, yb = max(0, zpx(za)), min(hh, zpx(za + bh))
            if rng.random() > 0.08 and yb > ya:
                xs = np.linspace(-1, 1, min(w, x + bw) - x, dtype=F32)[None, :]
                shade = (0.25 + 0.75 * np.sqrt(np.clip(1 - xs ** 2, 0, 1)))[..., None]
                c[ya:yb, x:x + bw] = pal * 0.34 * shade + rgb8(8, 9, 14)
                for k in range(int(rng.integers(0, 4))):
                    yk = ya + int((yb - ya) * rng.uniform(0.15, 0.9))
                    c[yk:yk + 3, x + 2:x + bw - 2] = GOLD * 0.30
            x += bw + 1
        ya, yb = max(0, zpx(zb)), min(hh, zpx(zb + 0.05))
        if yb > ya:
            c[ya:yb, :] = rgb8(34, 22, 15)
        ya, yb = max(0, zpx(za - 0.05)), min(hh, zpx(za))
        if yb > ya:
            c[ya:yb, :] = rgb8(34, 22, 15)
    xx = (np.arange(w, dtype=F32) + 0.5)[None, :] / w
    yy = (np.arange(hh, dtype=F32) + 0.5)[:, None] / hh
    d = xx * 1.0 - yy * 0.9
    streak = np.exp(-((d + 0.1) / 0.07) ** 2) * 0.5 + np.exp(-((d - 0.28) / 0.03) ** 2) * 0.35 + np.exp(-((d + 0.52) / 0.12) ** 2) * 0.3
    c = c * 0.8 + rgb8(96, 116, 160) * (0.05 + 0.16 * streak[..., None])
    col[sl] = c
    sm[sl] = 0.93

    # --- parchment, felt
    sl = view(P_PARCH)
    w = P_PARCH[2]
    n1 = noise(w, w, 661, 0.5, 0.01, 1.0, beta=2.0)
    col[sl] = rgb8(200, 178, 132)[None, None, :] * (0.9 + 0.08 * n1[..., None])
    sm[sl] = 0.2
    sl = view(P_FELT)
    n1 = noise(w, w, 662, 0.05, 0.003, 1.0, beta=1.0)
    col[sl] = rgb8(40, 26, 22)[None, None, :] * (0.9 + 0.1 * n1[..., None])
    sm[sl] = 0.1
    return lin_to_srgb(col), normal_map(h, 380.0, 1.0), ms_map(metal, sm)


# ----------------------------------------------------------------------------- glows
G_SHADE = (0.0, 0.0, 0.5, 0.5)       # lit emerald glass, hot along v = 0.25
G_BULB = (0.5, 0.0, 1.0, 0.5)        # warm bulb / lamp strip
G_MOON = (0.0, 0.5, 0.5, 1.0)        # leaded window with the moon behind it
G_WARM = (0.5, 0.5, 1.0, 1.0)        # soft warm gradient, bright at the top


def tex_lamp_glow(N=512):
    Hh = N // 2
    col = np.zeros((N, N, 3), dtype=F32)
    y = ((np.arange(Hh, dtype=F32) + 0.5) / Hh)[:, None]
    x = ((np.arange(Hh, dtype=F32) + 0.5) / Hh)[None, :]
    hot = np.exp(-((y - 0.5) / 0.28) ** 2) * (0.75 + 0.25 * np.exp(-((x - 0.5) / 0.35) ** 2))
    col[:Hh, :Hh] = lerp(np.array([0.008, 0.26, 0.085], dtype=F32), np.array([0.13, 0.96, 0.33], dtype=F32), hot[..., None])
    core = np.exp(-(((y - 0.5) / 0.35) ** 2 + ((x - 0.5) / 0.6) ** 2))
    col[:Hh, Hh:] = lerp(np.array([1.0, 0.62, 0.22], dtype=F32), np.array([1.0, 0.93, 0.70], dtype=F32), core[..., None])
    # moon window: diamond leading
    u = (x * 6.0 + y * 12.0) % 1.0
    v = (x * 6.0 - y * 12.0) % 1.0
    lead = (np.minimum(u, 1 - u) < 0.045) | (np.minimum(v, 1 - v) < 0.045)
    n1 = noise(Hh, Hh, 701, 0.5, 0.05, 1.0, beta=2.0)
    cell = np.floor(x * 6.0 + y * 12.0) * 7 + np.floor(x * 6.0 - y * 12.0) * 13
    tw = (np.sin(cell * 12.9898) * 43758.5453) % 1.0
    pane = lerp(np.array([0.10, 0.17, 0.36], dtype=F32), np.array([0.34, 0.48, 0.80], dtype=F32), np.clip(0.45 + 0.25 * n1 + 0.3 * (tw - 0.5), 0, 1)[..., None])
    glowc = np.exp(-(((x - 0.5) / 0.45) ** 2 + ((y - 0.62) / 0.5) ** 2))
    pane = pane * (0.30 + 0.42 * glowc[..., None])
    col[Hh:, :Hh] = np.where(lead[..., None], 0.004, pane)
    col[Hh:, Hh:] = lerp(np.array([0.5, 0.26, 0.08], dtype=F32), np.array([1.0, 0.86, 0.55], dtype=F32), smooth(y)[..., None] * np.ones((1, Hh, 1), dtype=F32))
    return lin_to_srgb(col), None, None


E_FLOOR = (0.0, 0.25, 0.75, 1.0)       # the exit mark's glass (chevrons point +v)
E_SHADE = (0.80, 0.0, 1.0, 1.0)        # lamp shade gradient, v up the shade


def tex_exit_glow(N=1024):
    col = np.zeros((N, N, 3), dtype=F32)
    P = int(N * 0.75)
    x = (((np.arange(P, dtype=F32) + 0.5) / P) * 2 - 1)[None, :]
    y = (((np.arange(P, dtype=F32) + 0.5) / P) * 2 - 1)[:, None]
    rr = np.sqrt(x * x + y * y)
    base = 0.50 + 0.30 * np.exp(-(rr / 0.8) ** 2)
    # three chevrons pointing +y, rings
    v = np.zeros((P, P), dtype=F32) + base
    for k in range(3):
        yc = -0.42 + k * 0.36
        d = np.abs((y - yc) + np.abs(x) * 0.62)
        on = (d < 0.075) & (np.abs(x) < 0.56)
        v = np.where(on, 1.0, v)
        v = np.where((d >= 0.075) & (d < 0.10) & (np.abs(x) < 0.58), v * 0.55, v)
    ring = np.abs(rr - 0.90) < 0.035
    v = np.where(ring, 1.0, v)
    v = np.where(np.abs(rr - 0.80) < 0.012, v * 0.6, v)
    v = np.where(rr > 0.96, 0.32, v)
    n1 = noise(P, P, 801, 0.4, 0.02, 1.0, beta=2.0)
    v = v * (0.94 + 0.05 * n1)
    c = np.stack([v * (0.45 + 0.35 * v), v, v * (0.5 + 0.3 * v)], axis=2)
    col[N - P:, :P] = c
    S = N - int(N * 0.8)
    yy = ((np.arange(N, dtype=F32) + 0.5) / N)[:, None]
    sh = 0.45 + 0.55 * np.exp(-((yy - 0.45) / 0.3) ** 2)
    col[:, N - S:] = np.repeat(np.stack([sh * (0.4 + 0.4 * sh), sh, sh * (0.45 + 0.35 * sh)], axis=2), S, axis=1)
    return lin_to_srgb(col), None, None


SETS = {"Wood": tex_wood, "Books": tex_books, "Floor": tex_floor, "Brass": tex_brass, "Props": tex_props,
        "Lamp_Glow": tex_lamp_glow, "Exit_Glow": tex_exit_glow}


def build(out_dir, only=None, log=print):
    done = {}
    for name, fn in SETS.items():
        if only and name not in only:
            continue
        res = fn()
        for img, suffix in zip(res, ("BaseColor", "Normal", "MS")):
            if img is None:
                continue
            p = os.path.join(out_dir, "T_MZ_LIB_%s_%s.png" % (name, suffix))
            write_png(p, img)
            done.setdefault(name, []).append(p)
        log("texture", name, res[0].shape)
    return done


if __name__ == "__main__":
    out = sys.argv[1]
    only = set(sys.argv[2].split(",")) if len(sys.argv) > 2 else None
    build(out, only)
