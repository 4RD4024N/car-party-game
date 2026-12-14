# -*- coding: utf-8 -*-
# garage_tex.py: the menu garage's generated textures (numpy, written as PNGs next to the FBX). No text, logos or brands.
# Arrays are [row, column] with row 0 at v = 0 (the bottom), colours in sRGB 0..1. T_*_N are tangent-space normal maps
# (OpenGL, +Y up); T_GarageFloor carries smoothness in its alpha.
import bpy, math, os, struct, zlib
import numpy as np
from MenuGarage import ROOM_X, ROOM_Z0, ROOM_Z1

OUT = None
TEXTURE_FILES = []


# ---------------------------------------------------------------- helpers
def vnoise(h, w, cy, cx, seed, tile=False):
    r = np.random.default_rng(seed)
    cy, cx = max(1, int(cy)), max(1, int(cx))
    g = r.random((cy, cx)) if tile else r.random((cy + 2, cx + 2))
    ys = np.linspace(0, cy, h, endpoint=False)
    xs = np.linspace(0, cx, w, endpoint=False)
    y0, x0 = ys.astype(int), xs.astype(int)
    fy, fx = ys - y0, xs - x0
    fy, fx = (fy * fy * (3 - 2 * fy))[:, None], (fx * fx * (3 - 2 * fx))[None, :]
    y1, x1 = ((y0 + 1) % cy, (x0 + 1) % cx) if tile else (y0 + 1, x0 + 1)
    a, b = g[y0][:, x0], g[y0][:, x1]
    c, d = g[y1][:, x0], g[y1][:, x1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fbm(h, w, cells, octaves, seed, tile=False):
    out, amp, tot = np.zeros((h, w)), 1.0, 0.0
    for i in range(octaves):
        c = cells * (2 ** i)
        out += amp * vnoise(h, w, max(1, int(round(c * h / w))), c, seed + i, tile)
        tot += amp
        amp *= 0.5
    return out / tot


def hexc(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)])


def blend(img, mask, col):
    m = np.clip(mask, 0, 1)[..., None]
    img[:] = img * (1 - m) + np.asarray(col)[None, None, :] * m


def sstep(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def write_png(path, arr):
    a = (np.clip(arr[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w, ch = a.shape
    flat = a.reshape(h, w * ch)
    raw = np.empty((h, w * ch + 1), np.uint8)
    raw[:, 0] = 2                      # filter "up"
    raw[0, 1:] = flat[0]
    raw[1:, 1:] = flat[1:] - flat[:-1]

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xffffffff)
    png = (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6 if ch == 4 else 2, 0, 0, 0))
           + chunk(b"IDAT", zlib.compress(raw.tobytes(), 7)) + chunk(b"IEND", b""))
    with open(path, "wb") as fh:
        fh.write(png)


def save_png(name, arr, alpha=None, srgb=True):
    if alpha is not None:
        arr = np.concatenate([arr, np.clip(alpha, 0, 1)[..., None]], axis=2)
    path = os.path.join(OUT, name + ".png")
    write_png(path, arr)
    img = bpy.data.images.load(path)
    img.name = name
    if not srgb:
        img.colorspace_settings.name = "Non-Color"
    if alpha is not None:
        img.alpha_mode = "CHANNEL_PACKED"
    TEXTURE_FILES.append(name + ".png")
    return img


def normal_map(height, px_u, px_v, gain=1.0, tile=True):
    """height in metres, px_u / px_v the size of a pixel in metres; gain exaggerates the relief."""
    if tile:
        du = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / (2 * px_u)
        dv = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / (2 * px_v)
    else:
        dv, du = np.gradient(height)
        du, dv = du / px_u, dv / px_v
    n = np.stack([-du * gain, -dv * gain, np.ones_like(height)], axis=2)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


def walk(mask, x, y, ang, steps, rs, wobble=0.25, width=1.0):
    """A wandering hairline stamped into mask (pixels)."""
    h, w = mask.shape
    for _ in range(steps):
        ang += rs.normal(0, wobble)
        x += math.cos(ang)
        y += math.sin(ang)
        ix, iy = int(x), int(y)
        if ix < 2 or iy < 2 or ix >= w - 2 or iy >= h - 2:
            break
        mask[iy, ix] = max(mask[iy, ix], width)
        mask[iy + 1, ix] = max(mask[iy + 1, ix], 0.45 * width)
        mask[iy, ix + 1] = max(mask[iy, ix + 1], 0.45 * width)
        if rs.random() < 0.004:
            walk(mask, x, y, ang + rs.choice((-1, 1)) * rs.uniform(0.5, 1.1), steps // 3, rs, wobble, width * 0.7)


# ---------------------------------------------------------------- floor
def tex_floor():
    W = H = 2048
    px, pz = 2 * ROOM_X / W, (ROOM_Z1 - ROOM_Z0) / H
    X = (-ROOM_X + (np.arange(W) + 0.5) * px)[None, :]
    Z = (ROOM_Z0 + (np.arange(H) + 0.5) * pz)[:, None]
    n1 = fbm(H, W, 5, 5, 11)
    n2 = fbm(H, W, 36, 3, 23)
    n3 = fbm(H, W, 150, 2, 29)
    img = np.empty((H, W, 3))
    img[:] = hexc("#8A857E")[None, None, :] * (0.80 + 0.30 * n1 + 0.08 * (n2 - 0.5) + 0.06 * (n3 - 0.5))[..., None]
    warm = fbm(H, W, 3, 3, 51) - 0.5
    img[..., 0] *= 1 + 0.05 * warm
    img[..., 2] *= 1 - 0.07 * warm
    smooth = 0.42 + 0.22 * (n1 - 0.5) + 0.12 * (n2 - 0.5)          # a sealed slab: a soft sheen, patchy
    height = (n2 - 0.5) * 0.0007 + (n3 - 0.5) * 0.0005
    # pitting: sparse small holes
    pit = np.clip((fbm(H, W, 260, 2, 61) - 0.79) * 9, 0, 1)
    img *= (1 - 0.16 * pit)[..., None]
    height -= 0.0012 * pit
    # the lanes the tyres and feet polish dull, door to lift
    lane = np.exp(-((np.abs(X) - 0.83) / 0.3) ** 2) * np.clip((Z + 3.2) / 1.0, 0, 1)
    smooth -= 0.17 * lane * (0.6 + 0.8 * n2)
    img *= (1 - 0.06 * lane)[..., None]
    # grime along the walls
    d = np.minimum(np.minimum(X + ROOM_X, ROOM_X - X), np.minimum(Z - ROOM_Z0, ROOM_Z1 - Z))
    g = np.exp(-d / 0.5) * (0.55 + 0.45 * n1)
    img *= (1 - 0.4 * g)[..., None]
    smooth -= 0.22 * g
    # saw-cut joints
    joint = np.zeros((H, W))
    for xj in (-3.5, 3.5):
        joint = np.maximum(joint, np.clip(1 - np.abs(X - xj) / 0.011, 0, 1) * np.ones_like(Z))
    for zj in (-1.6, 3.9):
        joint = np.maximum(joint, np.clip(1 - np.abs(Z - zj) / 0.011, 0, 1) * np.ones_like(X))
    img *= (1 - 0.6 * joint)[..., None]
    height -= 0.005 * joint
    smooth -= 0.25 * joint
    # hairline cracks
    crack = np.zeros((H, W))
    rs = np.random.default_rng(77)
    for (x, y, a, n) in ((1480, 230, 2.2, 700), (300, 1500, -0.4, 520), (1750, 1250, 1.9, 420), (880, 640, 0.3, 260)):
        walk(crack, x, y, a, n, rs)
    crack = np.maximum(crack, 0.5 * (np.roll(crack, 1, 0) + np.roll(crack, 1, 1)) * 0.6)
    img *= (1 - 0.55 * np.clip(crack, 0, 1))[..., None]
    height -= 0.003 * np.clip(crack, 0, 1)
    # ---- paint, worn
    wear = np.clip((fbm(H, W, 30, 3, 31) - 0.3) * 4.0, 0, 1) * (1 - 0.5 * lane)
    yel = hexc("#C99A1C")
    paint = np.zeros((H, W))
    bx, bz0, bz1, lw = 2.6, -3.3, 3.5, 0.1
    inside_o = (np.abs(X) <= bx) & (Z >= bz0) & (Z <= bz1)
    inside_i = (np.abs(X) <= bx - lw) & (Z >= bz0 + lw) & (Z <= bz1 - lw)
    ring = (inside_o & ~inside_i).astype(float)
    tyre = np.exp(-((np.abs(X) - 0.83) / 0.16) ** 2) * (Z > 2.0)
    m = ring * wear * (1 - 0.6 * tyre) * 0.92
    blend(img, m, yel)
    paint = np.maximum(paint, m)
    # door line
    m = ((np.abs(Z - 5.55) < 0.05) & (np.abs(X) < 1.6)).astype(float) * wear * 0.8
    blend(img, m, hexc("#D9D2C0"))
    paint = np.maximum(paint, m)
    # hatching round the lift's control column
    hatch = (np.abs(X + 2.415) < 0.42) & (np.abs(Z) < 0.45)
    stripe = (np.mod((X * np.sign(X) + Z) / 0.14, 1.0) < 0.5)
    m = (hatch & stripe).astype(float) * wear * 0.9
    blend(img, m, yel)
    paint = np.maximum(paint, m)
    m = (hatch & ~stripe).astype(float) * wear * 0.85
    blend(img, m, hexc("#1F1E1C"))
    paint = np.maximum(paint, m)
    # a walkway along the right wall to the exit: two thin green lines
    for xw in (5.05, 6.35):
        m = ((np.abs(X - xw) < 0.035) & (Z > -2.6) & (Z < 5.2)).astype(float) * wear * 0.7
        blend(img, m, hexc("#3E7A55"))
        paint = np.maximum(paint, m)
    smooth += 0.16 * paint
    height += 0.0004 * paint
    # ---- rubber: the tracks in from the door, and an old arc where something was swung round
    rub = hexc("#252220")
    tread = 0.75 + 0.25 * np.sin(X * 2 * math.pi / 0.035)
    m = tyre * np.clip((Z - 2.0) / 1.5, 0, 1) * (0.12 + 0.3 * n2) * (np.abs(X) < 1.3) * tread
    blend(img, m, rub)
    smooth -= 0.25 * m
    for (cx, cz, R, a) in ((3.9, 5.2, 2.15, 0.34), (3.9, 5.2, 3.65, 0.26)):
        rr = np.sqrt((X - cx) ** 2 + (Z - cz) ** 2)
        ang = np.arctan2(Z - cz, X - cx)
        win = sstep((ang + 3.05) / 0.5) * sstep((-1.75 - ang) / 0.4) * (ang < 0)
        m = np.exp(-((rr - R) / 0.085) ** 2) * win * a * (0.5 + 0.9 * n2)
        blend(img, m, rub)
        smooth -= 0.3 * m
    # ---- oil: old soaked stains, a cleaned-up patch round the worst one, fresh drips
    oil = hexc("#16130F")
    nn = fbm(H, W, 18, 3, 41)
    dd = np.sqrt((X - 0.15) ** 2 + (Z - 1.5) ** 2) / 0.95 + (nn - 0.5) * 0.7
    litter = np.clip(1 - dd, 0, 1) ** 0.7 * 0.3
    blend(img, litter, hexc("#A39D92"))
    smooth -= 0.25 * litter
    for x, z, r, s in ((0.15, 1.55, 0.42, 0.75), (-0.3, 1.2, 0.22, 0.6), (0.4, -1.55, 0.3, 0.55), (-0.2, -2.0, 0.14, 0.5),
                       (-6.2, 0.4, 0.35, 0.45), (0.9, 4.75, 0.3, 0.4), (3.0, -3.9, 0.25, 0.35), (2.75, 2.6, 0.45, 0.5),
                       (-4.6, -3.6, 0.5, 0.35), (5.6, 2.2, 0.28, 0.3), (-3.1, -4.3, 0.4, 0.5), (-2.4, 0.6, 0.2, 0.45),
                       (1.25, -3.5, 0.3, 0.45), (-5.9, -1.0, 0.25, 0.3)):
        dd = np.sqrt((X - x) ** 2 + (Z - z) ** 2) / r + (nn - 0.5) * 0.9
        a = np.clip(1 - dd, 0, 1) ** 0.5 * s
        rim = np.exp(-((dd - 0.95) / 0.06) ** 2) * s * 0.35
        blend(img, a + rim, oil)
        smooth += 0.5 * a
    for k in range(14):
        x, z = 0.15 + 0.05 * math.sin(k), 1.55 + 0.17 * k
        dd = np.sqrt((X - x) ** 2 + (Z - z) ** 2) / (0.035 + 0.01 * (k % 3))
        a = np.clip(1 - dd, 0, 1) * 0.6
        blend(img, a, oil)
        smooth += 0.6 * a
    return (save_png("T_GarageFloor", img, alpha=np.clip(smooth, 0.06, 0.95)),
            save_png("T_GarageFloor_N", normal_map(height, px, pz, 2.0, tile=False), srgb=False))


# ---------------------------------------------------------------- walls: painted blockwork, 5.6 x 5.4 m, tiles sideways
WALL_TW, WALL_TH = 5.6, 5.4


def tex_wall():
    W = H = 2048
    px, py = WALL_TW / W, WALL_TH / H
    X = ((np.arange(W) + 0.5) * px)[None, :]
    Y = ((np.arange(H) + 0.5) * py)[:, None]
    course = np.floor(Y / 0.2)
    yy = Y - course * 0.2
    xo = X + np.mod(course, 2) * 0.2
    xx = np.mod(xo, 0.4)
    rs = np.random.default_rng(5)
    table = rs.random((27, 14))
    tone = table[np.clip(course.astype(int), 0, 26), np.mod(np.floor(xo / 0.4).astype(int), 14)]
    dj = np.minimum(np.minimum(yy, 0.2 - yy), np.minimum(xx, 0.4 - xx))
    jm = sstep(1 - dj / 0.009)
    n1 = fbm(H, W, 6, 4, 3, tile=True)
    n2 = fbm(H, W, 60, 3, 9, tile=True)
    n3 = fbm(H, W, 220, 2, 15, tile=True)
    height = -0.0035 * jm + (n3 - 0.5) * 0.0012 + (n2 - 0.5) * 0.0006
    lower, stripe, upper = hexc("#2F4746"), hexc("#B4602A"), hexc("#C4B9A6")
    img = np.empty((H, W, 3))
    img[:] = upper
    img[(Y < 1.18)[:, 0]] = stripe
    img[(Y < 1.1)[:, 0]] = lower
    shade = (0.93 + 0.08 * tone) * (0.92 + 0.14 * n1) * (0.97 + 0.06 * (n3 - 0.5)) * (1 - 0.2 * jm)
    # roller marks: faint vertical lap lines
    shade *= 0.985 + 0.03 * vnoise(H, W, 3, 70, 21, tile=True)
    img *= shade[..., None]
    # drips under the stripe
    for k in range(26):
        x0, ln = rs.uniform(0, WALL_TW), rs.uniform(0.015, 0.09)
        m = np.exp(-((X - x0) / 0.0035) ** 2) * ((Y < 1.1) & (Y > 1.1 - ln))
        blend(img, m * 0.9, stripe * 0.95)
    # chips at block edges showing the grey block
    chip = (np.clip((fbm(H, W, 90, 2, 33, tile=True) - 0.74) * 9, 0, 1) * (dj < 0.03) * (Y < 2.2))
    blend(img, chip * 0.6, hexc("#8D8982"))
    height -= 0.0007 * chip
    # scuffs and rubber marks at bumper height
    sc = np.clip((vnoise(H, W, 300, 9, 41, tile=True) - 0.8) * 7, 0, 1) * np.exp(-((Y - 0.62) / 0.3) ** 2)
    blend(img, sc * 0.55, hexc("#1B1B1C"))
    # dirt rising from the floor, splashes
    g = np.exp(-Y / 0.32) * (0.55 + 0.6 * n1) + np.clip((n2 - 0.62) * 5, 0, 1) * np.exp(-Y / 0.5) * 0.5
    blend(img, np.clip(g, 0, 1) * 0.6, hexc("#3B352D"))
    # soot and water marks towards the roof
    streak = vnoise(H, W, 2, 120, 55, tile=True)
    top = np.clip((Y - 3.3) / 1.6, 0, 1)
    img *= (1 - top * (0.1 + 0.16 * streak * n1))[..., None]
    return (save_png("T_GarageWall", img), save_png("T_GarageWall_N", normal_map(height, px, py, 1.6)[::2, ::2], srgb=False))


# ---------------------------------------------------------------- corrugated sheet: 1.2 m (6 ribs) x 4.9 m
SHEET_TW, SHEET_TH = 1.2, 4.9


def tex_corrugated():
    W, H = 512, 1024
    px, py = SHEET_TW / W, SHEET_TH / H
    X = ((np.arange(W) + 0.5) * px)[None, :]
    Y = ((np.arange(H) + 0.5) * py)[:, None]
    t = np.mod(X, 0.2)
    rib = np.clip((0.0375 - np.abs(t - 0.1)) / 0.02, 0, 1)        # 35 mm crown, 20 mm flanks, the rest pan
    height = 0.03 * rib * np.ones_like(Y)
    # fixings on every crown, in rows
    screws = np.zeros((H, W))
    for ys in (0.2, 1.4, 2.6, 3.8, 4.75):
        dd = np.sqrt((t - 0.1) ** 2 + (Y - ys) ** 2)
        screws = np.maximum(screws, np.clip(1 - dd / 0.009, 0, 1))
    height += 0.004 * sstep(screws)
    nrm = save_png("T_Corrugated_N", normal_map(height, px, py, 0.7), srgb=False)
    n1 = fbm(H, W, 3, 4, 7, tile=True)
    fine = fbm(H, W, 60, 2, 13, tile=True)
    runs = vnoise(H, W, 1, 64, 19, tile=True) * np.ones_like(Y)
    under = np.zeros((H, W))                                        # dirt hanging under each row of fixings
    for ys in (0.2, 1.4, 2.6, 3.8, 4.75):
        under = np.maximum(under, np.exp(-np.clip(ys - Y, 0, 9) / 0.45) * (Y < ys) * np.clip(1 - np.abs(t - 0.1) / 0.02, 0, 1))
    ao = 0.86 + 0.14 * rib
    out = {}
    for name, base, dirt, rust_amt in (("T_Cladding", "#5E7876", 0.55, 0.5), ("T_RoofSheet", "#4B4F55", 0.5, 0.8),
                                       ("T_RoofUnderside", "#878D93", 0.15, 0.0)):
        img = np.empty((H, W, 3))
        img[:] = hexc(base)[None, None, :] * (ao * (0.9 + 0.16 * n1) * (0.96 + 0.08 * fine))[..., None]
        streak = np.clip((runs - 0.45) * 2.2, 0, 1) * (0.35 + 0.65 * n1)
        blend(img, np.clip(streak * 0.45 + under * 0.5, 0, 1) * dirt, hexc("#2B2A27"))
        if rust_amt:
            low = np.exp(-Y / 0.35)
            rust = np.clip((fbm(H, W, 24, 3, 37, tile=True) - 0.52) * 4, 0, 1) * np.clip(low + 0.8 * under + 0.15, 0, 1)
            blend(img, rust * rust_amt, hexc("#7A4A2A"))
        else:
            img *= (0.94 + 0.12 * fbm(H, W, 40, 2, 71, tile=True))[..., None]     # spangle
        blend(img, sstep(screws) * 0.8, hexc("#3A3C40"))
        out[name] = save_png(name, img)
    out["T_Corrugated_N"] = nrm
    return out


# ---------------------------------------------------------------- pegboard: 1 m, holes every 25 mm
def tex_pegboard():
    N = 512
    px = 1.0 / N
    n1 = fbm(N, N, 8, 3, 17, tile=True)
    img = np.empty((N, N, 3))
    img[:] = hexc("#8C6844")[None, None, :] * (0.9 + 0.14 * n1 + 0.05 * (fbm(N, N, 120, 2, 5, tile=True) - 0.5))[..., None]
    yy, xx = np.mgrid[0:N, 0:N]
    s = N / 40.0
    dx = np.mod(xx + 0.5, s) - s / 2
    dy = np.mod(yy + 0.5, s) - s / 2
    d = np.sqrt(dx * dx + dy * dy)
    hole = np.clip(2.6 + 0.5 - d, 0, 1)
    blend(img, hole * 0.94, hexc("#17110B"))
    blend(img, np.clip(1 - np.abs(d - 3.6), 0, 1) * 0.28, hexc("#5C432B"))
    # hand grime, heavier low down
    v = (yy / N)
    blend(img, np.clip((n1 - 0.45) * 2, 0, 1) * (0.25 - 0.15 * v), hexc("#3A2A1C"))
    height = -0.003 * hole + (fbm(N, N, 150, 2, 23, tile=True) - 0.5) * 0.0003
    return save_png("T_Pegboard", img), save_png("T_Pegboard_N", normal_map(height, px, px, 1.2), srgb=False)


# ---------------------------------------------------------------- wood: 1.2 m, six boards along u
def tex_wood():
    N = 1024
    v = ((np.arange(N) + 0.5) / N)[:, None]
    u = ((np.arange(N) + 0.5) / N)[None, :]
    board = np.floor(v * 6)
    rs = np.random.default_rng(3)
    shift = rs.random(6)[np.clip(board.astype(int), 0, 5)]
    tone = rs.random(6)[np.clip(board.astype(int), 0, 5)]
    grain = vnoise(N, N, 220, 5, 8, tile=True)
    wave = fbm(N, N, 4, 3, 12, tile=True)
    rings = 0.5 + 0.5 * np.sin((v * 6 - board) * 34 + wave * 9 + shift * 20 + u * 2 * math.pi)
    k = np.clip(0.55 * grain + 0.45 * rings, 0, 1)
    vl = v * 6 - board
    gap = np.clip(1 - np.minimum(vl, 1 - vl) / 0.018, 0, 1)
    butt = np.clip(1 - np.abs(np.mod(u - shift, 1.0) - 0.5) / 0.0025, 0, 1)
    stain = np.clip((fbm(N, N, 7, 3, 44, tile=True) - 0.55) * 3.2, 0, 1)
    scuff = np.clip((vnoise(N, N, 160, 9, 31, tile=True) - 0.8) * 6, 0, 1)
    out = []
    for name, dark, light, st in (("T_WoodPlanks", "#7A4E2B", "#AE7A45", 0.22), ("T_WoodDark", "#33211A", "#553727", 0.15)):
        img = np.empty((N, N, 3))
        img[:] = hexc(dark)[None, None, :] * (1 - k)[..., None] + hexc(light)[None, None, :] * k[..., None]
        img *= (0.9 + 0.18 * tone)[..., None]
        blend(img, stain * st, hexc("#1E1712"))
        blend(img, scuff * (0.14 if name == "T_WoodPlanks" else 0.05), hexc("#C9A679"))
        img *= (1 - 0.75 * np.maximum(gap, butt * 0.8))[..., None]
        out.append(save_png(name, img))
    return out


# ---------------------------------------------------------------- rug: 2:1, woven bands and diamonds
def tex_rug():
    W, H = 512, 256
    yy, xx = np.mgrid[0:H, 0:W]
    u, v = (xx + 0.5) / W, (yy + 0.5) / H
    img = np.empty((H, W, 3))
    img[:] = hexc("#7C3A2C")
    e = np.minimum(np.minimum(u, 1 - u) * 2, np.minimum(v, 1 - v))      # distance to the edge, in rug heights
    blend(img, ((e > 0.045) & (e < 0.075)).astype(float), hexc("#D8C7A0"))
    blend(img, ((e > 0.085) & (e < 0.125)).astype(float), hexc("#2F5E5C"))
    blend(img, ((e > 0.135) & (e < 0.15)).astype(float), hexc("#D8C7A0"))
    inner = e > 0.17
    a, b = u * 2 / 0.22, v / 0.22
    dia = np.abs(np.mod(a, 1.0) - 0.5) + np.abs(np.mod(b, 1.0) - 0.5)
    blend(img, ((dia < 0.16) & inner).astype(float), hexc("#D8C7A0"))
    blend(img, ((dia > 0.3) & (dia < 0.36) & inner).astype(float), hexc("#C98A2E"))
    blend(img, ((np.abs(np.mod(a + 0.5, 1.0) - 0.5) + np.abs(np.mod(b + 0.5, 1.0) - 0.5) < 0.07) & inner).astype(float), hexc("#2F5E5C"))
    weave = 0.93 + 0.07 * ((xx + yy) % 2) + 0.05 * (np.sin(yy * math.pi / 1.5) > 0)
    img *= (weave * (0.86 + 0.2 * fbm(H, W, 6, 3, 2)))[..., None]
    blend(img, np.clip((fbm(H, W, 5, 3, 14) - 0.6) * 3, 0, 1) * 0.3, hexc("#4A3A30"))   # trodden patches
    return save_png("T_Rug", img)


# ---------------------------------------------------------------- small normal-only tiles
def tex_treadplate():
    N = 256
    size = 0.16
    px = size / N
    c = ((np.arange(N) + 0.5) * px)
    X, Y = c[None, :], c[:, None]
    cell = 0.04
    height = np.zeros((N, N))
    for ox, oy, sgn in ((0.0, 0.0, 1), (cell / 2, cell / 2, -1)):
        lx = np.mod(X - ox + cell / 2, cell) - cell / 2
        ly = np.mod(Y - oy + cell / 2, cell) - cell / 2
        a = (lx + sgn * ly) / math.sqrt(2)
        b = (lx - sgn * ly) / math.sqrt(2)
        height = np.maximum(height, np.sqrt(np.clip(1 - (a / 0.014) ** 2 - (b / 0.004) ** 2, 0, 1)) * 0.0016)
    return save_png("T_TreadPlate_N", normal_map(height, px, px, 2.2), srgb=False)


def tex_tyre():
    W, H = 256, 128                   # u: one tread pitch round the tyre, v: shoulder to shoulder
    u = ((np.arange(W) + 0.5) / W)[None, :]
    v = ((np.arange(H) + 0.5) / H)[:, None]
    lean = np.abs(v - 0.5) * 0.9
    lug = np.mod(u + lean, 0.5) / 0.5
    groove = sstep((0.2 - np.abs(lug - 0.5) * 0 - np.minimum(lug, 1 - lug)) / 0.08)
    sipe = sstep(1 - np.abs(np.mod(u * 4 + lean * 4, 1.0) - 0.5) / 0.06) * 0.35
    height = -0.004 * np.maximum(groove, sipe) * np.ones_like(v)
    pu, pv = 0.07 / W, 0.2 / H
    return save_png("T_TyreTread_N", normal_map(height, pu, pv, 1.0), srgb=False)


# ---------------------------------------------------------------- whiteboard and posters (drawn shapes only)
def stamp_line(img, pts, rad, col, alpha=1.0):
    H, W, _ = img.shape
    col = np.asarray(col)
    r = int(math.ceil(rad)) + 1
    yy, xx = np.mgrid[-r:r + 1, -r:r + 1]
    for (x, y) in pts:
        ix, iy = int(x), int(y)
        if ix - r < 0 or iy - r < 0 or ix + r >= W or iy + r >= H:
            continue
        d = np.sqrt((xx - (x - ix)) ** 2 + (yy - (y - iy)) ** 2)
        a = np.clip(rad + 0.5 - d, 0, 1)[..., None] * alpha
        win = img[iy - r:iy + r + 1, ix - r:ix + r + 1]
        win[:] = win * (1 - a) + col[None, None, :] * a


def loop_pts(cx, cy, R, sx, harm, n=2400):
    out = []
    for i in range(n + 1):
        t = 2 * math.pi * i / n
        r = R * (1 + sum(a * math.sin(k * t + p) for k, a, p in harm))
        out.append((cx + r * math.cos(t) * sx, cy + r * math.sin(t)))
    return out


def disc(img, cx, cy, r, col, alpha=1.0):
    H, W, _ = img.shape
    yy, xx = np.mgrid[0:H, 0:W]
    a = np.clip(r + 0.5 - np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2), 0, 1) * alpha
    blend(img, a, col)


def rect(img, x0, y0, x1, y1, col, alpha=1.0):
    img[int(y0):int(y1), int(x0):int(x1)] = img[int(y0):int(y1), int(x0):int(x1)] * (1 - alpha) + np.asarray(col) * alpha


def tex_board():
    W, H = 1024, 640
    img = np.empty((H, W, 3))
    img[:] = hexc("#ECEDEA")[None, None, :] * (0.97 + 0.05 * fbm(H, W, 5, 4, 3))[..., None]
    # ghosts of wiped tracks and the eraser's smears
    stamp_line(img, loop_pts(560, 300, 150, 1.5, [(2, 0.2, 0.4), (3, 0.12, 1.0)], 1500), 4, hexc("#C9CBCB"), 0.5)
    smear = np.clip((vnoise(H, W, 5, 3, 9) - 0.5) * 2, 0, 1) * np.clip((fbm(H, W, 30, 2, 4) - 0.35) * 2, 0, 1)
    blend(img, smear * 0.2, hexc("#B9BEC4"))
    tracks = [
        (180, 420, 95, 1.25, [(2, 0.22, 0.3), (3, 0.14, 1.7), (5, 0.06, 0.2)], "#1F4FB8"),
        (510, 430, 100, 1.4, [(2, 0.18, 2.1), (3, 0.2, 0.5), (4, 0.07, 1.1)], "#C0261E"),
        (840, 420, 92, 1.2, [(2, 0.25, 1.2), (3, 0.1, 2.6), (5, 0.08, 0.9)], "#1C1C20"),
    ]
    for cx, cy, R, sx, harm, c in tracks:
        pts = loop_pts(cx, cy, R, sx, harm)
        stamp_line(img, pts, 3.2, hexc(c))
        # start line: short bar across the track, and a chequer patch
        x, y = pts[0]
        stamp_line(img, [(x - 14 + i * 0.5, y) for i in range(57)], 2.6, hexc(c))
        for i in range(4):
            for j in range(2):
                rect(img, x + 18 + i * 7, y - 7 + j * 7, x + 25 + i * 7, y + j * 7, hexc("#151515") if (i + j) % 2 == 0 else hexc("#F4F4F4"))
        for k in (300, 700, 1100, 1500, 1900):
            px, py = pts[k]
            disc(img, px + 12, py + 10, 5, hexc(c))
    # bar chart, lower left
    for i, hgt in enumerate((60, 95, 75, 130, 110, 150)):
        rect(img, 70 + i * 34, 70, 92 + i * 34, 70 + hgt, hexc(("#1F4FB8", "#2D7F3E", "#C0261E")[i % 3]), 0.85)
    stamp_line(img, [(60 + t, 66) for t in range(230)], 2, hexc("#1C1C20"))
    stamp_line(img, [(60, 66 + t) for t in range(170)], 2, hexc("#1C1C20"))
    # sticky notes and a photo, lower right
    for x0, y0, c in ((560, 40, "#F3DD6A"), (640, 70, "#9FD7F0"), (720, 36, "#F3A9B8")):
        rect(img, x0 + 4, y0 - 4, x0 + 74, y0 + 66, hexc("#BEBFBB"))
        rect(img, x0, y0, x0 + 70, y0 + 70, hexc(c))
        stamp_line(img, loop_pts(x0 + 35, y0 + 35, 20, 1.2, [(2, 0.2, x0 * 0.01)], 500), 1.6, hexc("#333338"))
    rect(img, 835, 50, 965, 170, hexc("#F7F7F5"))
    for yy in range(62, 150):
        t = (yy - 62) / 88.0
        rect(img, 845, yy, 955, yy + 1, hexc("#E79A4C") * (1 - t) + hexc("#5A6FA8") * t)
    rect(img, 870, 62, 930, 82, hexc("#26262A"))
    disc(img, 880, 64, 8, hexc("#111111"))
    disc(img, 920, 64, 8, hexc("#111111"))
    for (x, y, c) in ((300, 600, "#C0261E"), (500, 598, "#1F4FB8"), (700, 600, "#2D7F3E"), (898, 178, "#C0261E")):
        disc(img, x + 2, y - 2, 11, hexc("#9A9A98"))
        disc(img, x, y, 11, hexc(c))
        disc(img, x - 3, y + 3, 4, np.minimum(hexc(c) + 0.35, 1))
    return save_png("T_RaceBoard", img)


def tex_posters():
    W, H = 1023, 512
    img = np.ones((H, W, 3))
    pw = W // 3
    yy, xx = np.mgrid[0:H, 0:pw]
    # 1: sunset over a road
    p = np.empty((H, pw, 3))
    t = (yy / H)[..., None]
    p[:] = hexc("#F0873A") * (1 - t) + hexc("#47306E") * t
    sun = np.sqrt((xx - pw / 2) ** 2 + (yy - 250) ** 2) < 95
    cut = (np.mod(yy, 22) < 6) & (yy < 250)
    blend(p, (sun & ~cut).astype(float), hexc("#F9D45C"))
    road = (yy < 200) & (np.abs(xx - pw / 2) < (200 - yy) * 0.85 + 4)
    blend(p, road.astype(float), hexc("#22222A"))
    blend(p, (yy < 200).astype(float) * (~road) * 0.85, hexc("#2F2745"))
    dash = road & (np.abs(xx - pw / 2) < (200 - yy) * 0.03 + 1.5) & (np.mod(yy, 40) < 22)
    blend(p, dash.astype(float), hexc("#F2E6C0"))
    img[:, 0:pw] = p
    # 2: a plain car shape with speed lines
    p = np.empty((H, pw, 3))
    p[:] = hexc("#2A8C8C")
    for k in range(7):
        band = np.abs((yy - xx * 0.25) - (120 + k * 48)) < 6
        blend(p, band.astype(float) * 0.5, hexc("#7FD1C4"))
    body = (yy > 190) & (yy < 255) & (xx > 40) & (xx < pw - 40)
    roof = (yy >= 255) & (yy < 305) & (xx > 105 + (yy - 255) * 0.6) & (xx < pw - 95 - (yy - 255) * 0.9)
    blend(p, (body | roof).astype(float), hexc("#E8E1CF"))
    win = (yy >= 262) & (yy < 296) & (xx > 118 + (yy - 255) * 0.6) & (xx < pw - 110 - (yy - 255) * 0.9) & (np.abs(xx - pw * 0.52) > 4)
    blend(p, win.astype(float), hexc("#24343A"))
    for cx in (95, pw - 95):
        d = np.sqrt((xx - cx) ** 2 + (yy - 190) ** 2)
        blend(p, (d < 34).astype(float), hexc("#17171A"))
        blend(p, (d < 15).astype(float), hexc("#B9BDC0"))
    blend(p, ((yy > 150) & (yy < 156)).astype(float), hexc("#17171A"))
    img[:, pw:2 * pw] = p
    # 3: circle, band and chequer
    p = np.empty((H, pw, 3))
    p[:] = hexc("#E9DFC9")
    blend(p, (np.sqrt((xx - pw * 0.55) ** 2 + (yy - 320) ** 2) < 105).astype(float), hexc("#C8332A"))
    blend(p, (np.abs(yy - xx * 1.3 - 40) < 34).astype(float), hexc("#1E1E22"))
    cheq = (yy > 50) & (yy < 110) & (np.mod(xx // 20 + yy // 20, 2) == 0)
    blend(p, cheq.astype(float), hexc("#1E1E22"))
    img[:, 2 * pw:3 * pw] = p
    for i in range(3):  # white border
        x0 = i * pw
        img[:12, x0:x0 + pw] = img[-12:, x0:x0 + pw] = 0.95
        img[:, x0:x0 + 12] = img[:, x0 + pw - 12:x0 + pw] = 0.95
    img *= (0.94 + 0.08 * fbm(H, W, 8, 3, 9))[..., None]
    # paper: a fold across each and sun-faded edges
    fold = np.clip(1 - np.abs(np.mgrid[0:H, 0:W][0] - H * 0.5) / 2.0, 0, 1)
    img *= (1 - 0.12 * fold)[..., None]
    return save_png("T_Posters", img)


def make_textures(out_dir):
    global OUT
    OUT = out_dir
    del TEXTURE_FILES[:]
    images = {}
    images["T_GarageFloor"], images["T_GarageFloor_N"] = tex_floor()
    images["T_GarageWall"], images["T_GarageWall_N"] = tex_wall()
    images.update(tex_corrugated())
    images["T_Pegboard"], images["T_Pegboard_N"] = tex_pegboard()
    images["T_WoodPlanks"], images["T_WoodDark"] = tex_wood()
    images["T_Rug"] = tex_rug()
    images["T_TreadPlate_N"] = tex_treadplate()
    images["T_TyreTread_N"] = tex_tyre()
    images["T_RaceBoard"] = tex_board()
    images["T_Posters"] = tex_posters()
    return images
