# textures of the football maps, made with numpy: python football_textures.py [names...] -> Assets/_Game/Art/Arenas/FootballTex
# pitch maps cover x -50..50 m, y -32..32 m (HX + 9, HY + 4: football_kit.PITCH_UV; smoothness in alpha); the rest tile.
import os, sys, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.spatial import cKDTree

OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", "Assets", "_Game", "Art", "Arenas", "FootballTex"))
HX, HY, MH, W = 41.0, 28.0, 7.0, 0.2   # football_shell.py's
PW, PH, SX, SY = 4096, 2048, 2 * (HX + 9.0), 2 * (HY + 4.0)
YC = HY - 2.8   # the centre line's half length (the shell's cove foot)


def noise(w, h, beta=2.0, seed=0, sx=1.0, sy=1.0, lo=0.0, hi=1e9):
    """Periodic noise, power 1/k^beta between lo and hi cycles (per sx, sy units)."""
    rng = np.random.default_rng(seed)
    f = np.fft.rfft2(rng.standard_normal((h, w)))
    k = np.sqrt((np.fft.rfftfreq(w)[None, :] * w / sx) ** 2 + (np.fft.fftfreq(h)[:, None] * h / sy) ** 2)
    k[0, 0] = 1.0
    amp = k ** (-beta / 2.0) * (k >= lo) * (k <= hi)
    amp[0, 0] = 0.0
    n = np.fft.irfft2(f * amp, s=(h, w))
    lo_, hi_ = np.percentile(n, 0.5), np.percentile(n, 99.5)
    return np.clip((n - lo_) / (hi_ - lo_), 0, 1).astype(np.float32)


def worley(w, h, n, seed, sx=1.0, sy=1.0):
    """Periodic cell noise: (f1, f2 - f1, cell id) with n points; distances in sx, sy units."""
    rng = np.random.default_rng(seed)
    p = rng.random((n, 2)) * (sx, sy)
    tiles = np.concatenate([p + (i * sx, j * sy) for i in (-1, 0, 1) for j in (-1, 0, 1)])
    ys, xs = np.mgrid[0:h, 0:w]
    q = np.stack([(xs.ravel() + 0.5) * sx / w, (ys.ravel() + 0.5) * sy / h], 1)
    d, i = cKDTree(tiles).query(q, k=2)
    return (d[:, 0].reshape(h, w).astype(np.float32), (d[:, 1] - d[:, 0]).reshape(h, w).astype(np.float32),
            (i[:, 0] % n).reshape(h, w))


def normal(hgt, strength):
    dx = (np.roll(hgt, -1, 1) - np.roll(hgt, 1, 1)) * strength
    dy = (np.roll(hgt, 1, 0) - np.roll(hgt, -1, 0)) * strength
    l = np.sqrt(dx * dx + dy * dy + 1.0)
    return np.stack([-dx / l * 0.5 + 0.5, -dy / l * 0.5 + 0.5, 1.0 / l * 0.5 + 0.5], -1)


def save(name, a):
    """RGBA as png; RGB as jpg (normals, details and the big pitch colours stay small that way)."""
    a = np.clip(a, 0, 1)
    if a.ndim == 2:
        a = np.stack([a, a, a], -1)
    os.makedirs(OUT, exist_ok=True)
    im = Image.fromarray((a[::-1] * 255 + 0.5).astype(np.uint8))
    if a.shape[2] == 4:
        im.save(os.path.join(OUT, name + ".png"))
    else:
        im.save(os.path.join(OUT, name + ".jpg"), quality=93, subsampling=0)
    print("wrote", name, a.shape)


def save_pitch(name, rgb, smooth):
    """Colour at full size, metallic (0) and smoothness (alpha) at a quarter."""
    save(name, rgb)
    m = np.asarray(Image.fromarray((np.clip(smooth, 0, 1) * 255).astype(np.uint8)).resize((PW // 4, PH // 4), Image.BILINEAR), np.float32) / 255.0
    save(name + "_M", np.dstack([np.zeros_like(m), np.zeros_like(m), np.zeros_like(m), m]))


def mix(a, b, t):
    t = t[..., None] if np.ndim(t) == 2 else t
    return a * (1 - t) + b * t


def col(r, g, b):
    return np.array([r, g, b], np.float32)


def pitch_grid():
    x = ((np.arange(PW) + 0.5) / PW - 0.5) * SX
    y = ((np.arange(PH) + 0.5) / PH - 0.5) * SY
    return np.meshgrid(x.astype(np.float32), y.astype(np.float32))


def aa(d):
    return np.clip(0.5 - d / 0.03, 0, 1)


def markings(X, Y):
    """(lines, spots, circles) coverage, the shell's own layout."""
    ax, ay = np.abs(X), np.abs(Y)
    box = lambda x0, x1, y0, y1: np.maximum(np.maximum(x0 - ax, ax - x1), np.maximum(y0 - ay, ay - y1))
    r0 = np.hypot(X, Y)
    lines = aa(box(0, W / 2, 0, YC))
    circ = aa(np.abs(r0 - 6.0) - W / 2)
    spots = aa(r0 - 0.5)
    for depth, half in ((13.0, 13.0), (5.0, 9.5)):
        lines = np.maximum(lines, aa(box(HX - depth - W / 2, HX - depth + W / 2, 0, half + W / 2)))
        lines = np.maximum(lines, aa(box(HX - depth, HX, half - W / 2, half + W / 2)))
    lines = np.maximum(lines, aa(box(HX - W, HX, 0, MH)))
    rs = np.hypot(ax - (HX - 9.0), Y)
    spots = np.maximum(spots, aa(rs - 0.35))
    circ = np.maximum(circ, aa(np.abs(rs - 6.0) - W / 2) * (ax < HX - 13.0 - W / 2))
    return lines, spots, circ


def blob(X, Y, cx, cy, rx, ry):
    return np.exp(-(((X - cx) / rx) ** 2 + ((Y - cy) / ry) ** 2))


def wear_mask(X, Y, seed):
    m = blob(X, Y, 0, 0, 5, 5) * 0.7
    for s in (-1, 1):
        m = m + blob(X, Y, s * (HX - 2.0), 0, 4.5, 6.5) + blob(X, Y, s * (HX - 9.0), 0, 2.0, 2.0) * 0.6
    n = noise(PW, PH, 2.4, seed, SX, SY, lo=0.1)
    return np.clip(m * (0.35 + 1.1 * n) - 0.12, 0, 1)


def strokes(n, seed, length, width=1, curved=False):
    rng = np.random.default_rng(seed)
    im = Image.new("L", (PW, PH), 0)
    d = ImageDraw.Draw(im)
    for _ in range(n):
        x, y, a = rng.random() * PW, rng.random() * PH, rng.random() * math.tau
        l = length * (0.3 + rng.random())
        if curved:
            r = l * (0.6 + rng.random())
            d.arc([x - r, y - r, x + r, y + r], math.degrees(a), math.degrees(a) + 40 + 80 * rng.random(), fill=int(90 + 120 * rng.random()), width=width)
        else:
            d.line([x, y, x + l * math.cos(a), y + l * math.sin(a)], fill=int(60 + 190 * rng.random()), width=width)
    return np.asarray(im, np.float32) / 255.0


def pitch_stadium():
    X, Y = pitch_grid()
    lines, spots, circ = markings(X, Y)
    stripe = np.floor(X / 4.0) % 2
    cross = np.floor((Y + SY / 2) / 4.0) % 2
    tone = stripe * 0.75 + (cross - 0.5) * 0.3
    n1, n2 = noise(PW, PH, 2.6, 1, SX, SY, lo=0.08), noise(PW, PH, 1.2, 2, SX, SY, lo=2.0)
    rgb = mix(col(0.085, 0.24, 0.05), col(0.15, 0.36, 0.075), tone)
    rgb = rgb * (0.86 + 0.2 * n1[..., None]) * (0.9 + 0.2 * n2[..., None])
    wear = wear_mask(X, Y, 3)
    rgb = mix(rgb, col(0.3, 0.27, 0.12) * (0.8 + 0.4 * n2[..., None]), wear * 0.75)
    paint = np.maximum(np.maximum(lines, spots), circ) * (0.72 + 0.28 * noise(PW, PH, 1.0, 4, SX, SY, lo=1.0)) * (1 - 0.55 * wear)
    rgb = mix(rgb, col(0.9, 0.9, 0.86), paint)
    smooth = 0.2 + 0.14 * stripe - 0.12 * wear + 0.12 * paint
    save_pitch("Pitch_Stadium", rgb, smooth)


def pitch_street():
    X, Y = pitch_grid()
    lines, spots, circ = markings(X, Y)
    n1, n2 = noise(PW, PH, 2.4, 11, SX, SY, lo=0.06), noise(PW, PH, 0.6, 12, SX, SY, lo=4.0)
    rgb = col(0.085, 0.088, 0.1) * (0.75 + 0.5 * n1[..., None]) * (0.8 + 0.4 * n2[..., None])
    ax, ay = np.abs(X), np.abs(Y)
    key = aa(np.maximum(HX - 13.0 - ax, ay - 13.0))
    chip = np.clip((noise(PW, PH, 1.4, 13, SX, SY, lo=0.6) - 0.3) * 5.0, 0, 1)
    rgb = mix(rgb, np.where((X < 0)[..., None], col(0.42, 0.1, 0.085), col(0.07, 0.17, 0.42)) * (0.8 + 0.3 * n1[..., None]), key * (0.35 + 0.5 * chip))
    rgb = mix(rgb, col(0.1, 0.3, 0.3), aa(np.hypot(X, Y) - 6.0) * 0.6 * chip)
    f1, edge, cid = worley(PW, PH, 260, 14, SX, SY)
    crack = np.clip(1 - edge / 0.05, 0, 1) * (noise(PW, PH, 2.0, 15, SX, SY, lo=0.1) > 0.55)
    rgb = rgb * (1 - 0.7 * crack[..., None])
    rgb = rgb * (1 - 0.45 * strokes(26, 16, 900, 14, True)[..., None])
    paint = np.maximum(np.maximum(lines, spots), circ) * (0.35 + 0.65 * chip)
    rgb = mix(rgb, col(0.95, 0.72, 0.1), paint)
    puddle = np.clip((noise(PW, PH, 2.8, 17, SX, SY, lo=0.05, hi=0.5) - 0.66) * 9.0, 0, 1)
    rgb = rgb * (1 - 0.2 * puddle[..., None])
    smooth = 0.45 + 0.2 * n1 + 0.4 * puddle - 0.2 * crack
    save_pitch("Pitch_Street", rgb, smooth)


def pitch_beach():
    X, Y = pitch_grid()
    lines, spots, circ = markings(X, Y)
    n1, n2 = noise(PW, PH, 2.6, 21, SX, SY, lo=0.05), noise(PW, PH, 0.8, 22, SX, SY, lo=3.0)
    rake = 0.5 + 0.5 * np.sin((Y + 1.5 * n1) * math.tau / 0.42)
    rgb = mix(col(0.62, 0.47, 0.27), col(0.8, 0.66, 0.42), n1) * (0.88 + 0.2 * n2[..., None]) * (0.93 + 0.1 * rake[..., None])
    ruts = strokes(34, 23, 1100, 26, True)
    wear = np.clip(wear_mask(X, Y, 24) + 0.5 * ruts, 0, 1)
    rgb = mix(rgb, col(0.5, 0.37, 0.2), wear * 0.55)
    paint = np.maximum(np.maximum(lines, spots), circ) * (0.8 + 0.2 * n2) * (1 - 0.5 * wear)
    rgb = mix(rgb, col(0.06, 0.25, 0.62), paint)
    save_pitch("Pitch_Beach", rgb, 0.12 + 0.3 * paint + 0.1 * wear)


def pitch_volcano():
    X, Y = pitch_grid()
    lines, spots, circ = markings(X, Y)
    f1, edge, cid = worley(PW, PH, 520, 31, SX, SY)
    rng = np.random.default_rng(32)
    tone = rng.random(520).astype(np.float32)[cid]
    n1, n2 = noise(PW, PH, 2.4, 33, SX, SY, lo=0.05), noise(PW, PH, 1.0, 34, SX, SY, lo=3.0)
    rgb = mix(col(0.05, 0.047, 0.05), col(0.14, 0.125, 0.12), tone * 0.7 + n1 * 0.3) * (0.8 + 0.4 * n2[..., None])
    crack = np.clip(1 - edge / 0.07, 0, 1)
    rgb = rgb * (1 - 0.8 * crack[..., None])
    heat = np.clip((noise(PW, PH, 2.6, 35, SX, SY, lo=0.04, hi=0.35) - 0.5) * 6.0, 0, 1)
    glow = np.clip(1 - edge / 0.035, 0, 1) ** 2 * heat
    halo = np.clip(1 - edge / 0.3, 0, 1) ** 2 * heat
    paint = np.maximum(np.maximum(lines, spots), circ) * (0.75 + 0.25 * n2)
    rgb = mix(rgb, col(0.95, 0.8, 0.55), paint)
    save_pitch("Pitch_Volcano", rgb, 0.3 + 0.3 * tone * (1 - crack) + 0.1 * paint)
    e = glow[..., None] * col(1.0, 0.42, 0.06) + halo[..., None] * col(0.35, 0.05, 0.0) + paint[..., None] * col(0.5, 0.26, 0.08)
    save("Pitch_Volcano_E", np.asarray(Image.fromarray((np.clip(e, 0, 1) * 255).astype(np.uint8)).resize((2048, 1024), Image.LANCZOS), np.float32) / 255.0)


def pitch_fjord():
    X, Y = pitch_grid()
    lines, spots, circ = markings(X, Y)
    n1, n2 = noise(PW, PH, 2.8, 41, SX, SY, lo=0.04), noise(PW, PH, 1.0, 42, SX, SY, lo=2.0)
    deep = np.clip((n1 - 0.3) * 1.6, 0, 1) * 0.7
    rgb = mix(col(0.56, 0.72, 0.82), col(0.2, 0.42, 0.6), deep) * (0.94 + 0.12 * n2[..., None])
    under = lines[..., None] * col(0.05, 0.16, 0.5) + circ[..., None] * col(0.05, 0.16, 0.5) + spots[..., None] * col(0.6, 0.05, 0.07)
    cover = np.maximum(np.maximum(lines, spots), circ)
    centre = aa(np.abs(X) - W / 2 - 0.05) * (np.abs(Y) < YC)
    under = np.where(centre[..., None] > 0.5, col(0.6, 0.05, 0.07), under)
    rgb = mix(rgb, under / np.maximum(cover, 1e-3)[..., None], cover * 0.9)
    f1, edge, cid = worley(PW, PH, 150, 43, SX, SY)
    crack = np.clip(1 - edge / 0.045, 0, 1) * (noise(PW, PH, 2.0, 44, SX, SY, lo=0.08) > 0.5)
    scratch = np.clip(strokes(2600, 45, 260, 2) + 0.7 * strokes(60, 46, 1000, 5, True), 0, 1)
    snow = np.clip((noise(PW, PH, 2.2, 47, SX, SY, lo=0.1) - 0.7) * 5.0, 0, 1) * 0.55
    snow = np.clip(snow + np.clip((np.abs(Y) - (HY - 4.0)) / 3.0, 0, 1) * 0.6, 0, 1) * (1 - 0.8 * cover)
    rgb = mix(rgb, col(0.9, 0.95, 1.0), np.clip(crack * 0.8 + scratch * 0.35, 0, 1))
    rgb = mix(rgb, col(0.86, 0.9, 0.96), snow)
    save_pitch("Pitch_Fjord", rgb, 0.93 - 0.3 * scratch - 0.55 * snow - 0.2 * crack)


def details():
    n = 512
    for name, hgt, strength, amount in (
            ("Grass", noise(n, n, 0.2, 51, lo=30, hi=250) * 0.6 + noise(n, n, 1.0, 52, lo=6, hi=40) * 0.4, 5.0, 0.3),
            ("Asphalt", noise(n, n, 0.0, 53, lo=50, hi=250) * 0.7 + noise(n, n, 1.5, 54, lo=4) * 0.3, 3.0, 0.22),
            ("Rock", noise(n, n, 2.0, 57, lo=2), 14.0, 0.25),
            ("Ice", noise(n, n, 2.4, 58, lo=2) * 0.8 + noise(n, n, 0.0, 59, lo=120) * 0.2, 2.5, 0.08)):
        save("Detail_%s_N" % name, normal(hgt, strength))
        save("Detail_%s" % name, 0.5 + (hgt - hgt.mean()) * amount * 2.0)
    y, x = np.mgrid[0:n, 0:n] / n
    warp = noise(n, n, 2.5, 55, lo=1, hi=8)
    rip = 0.5 + 0.5 * np.sin((y * 14 + warp * 2.2) * math.tau)
    hgt = rip * 0.75 + noise(n, n, 0.0, 56, lo=80) * 0.25
    save("Detail_Sand_N", normal(hgt, 4.0))
    save("Detail_Sand", 0.5 + (hgt - hgt.mean()) * 0.16)


def grounds():
    n = 1024
    y, x = np.mgrid[0:n, 0:n] / n
    # sand, 4 m a tile
    a, b = noise(n, n, 2.4, 61, lo=1), noise(n, n, 0.3, 62, lo=60)
    rip = 0.5 + 0.5 * np.sin((y * 9 + noise(n, n, 2.5, 63, lo=1, hi=6) * 2.5) * math.tau)
    rgb = mix(col(0.66, 0.5, 0.3), col(0.84, 0.7, 0.46), a) * (0.9 + 0.16 * b[..., None]) * (0.95 + 0.08 * rip[..., None])
    save("Ground_Sand", np.dstack([rgb, 0.1 + 0.08 * b]))
    save("Ground_Sand_N", normal(rip * 0.7 + b * 0.3, 5.0))
    # snow, 5 m a tile: soft drifts, sparkle in the smoothness
    a, b = noise(n, n, 2.8, 64, lo=1), noise(n, n, 0.0, 65, lo=150)
    rgb = mix(col(0.62, 0.72, 0.9), col(0.9, 0.93, 0.98), np.clip(a * 1.4, 0, 1))
    spark = (np.random.default_rng(66).random((n, n)) > 0.985).astype(np.float32)
    save("Ground_Snow", np.dstack([rgb, 0.3 + 0.65 * spark]))
    save("Ground_Snow_N", normal(a * 0.9 + b * 0.1, 9.0))
    # basalt, 5 m a tile: cracked slabs, some cracks glowing
    f1, edge, cid = worley(n, n, 60, 67)
    tone = np.random.default_rng(68).random(60).astype(np.float32)[cid]
    a, b = noise(n, n, 2.2, 69, lo=1), noise(n, n, 0.6, 70, lo=30)
    crack = np.clip(1 - edge / 0.018, 0, 1)
    rgb = mix(col(0.05, 0.045, 0.05), col(0.15, 0.13, 0.125), tone * 0.6 + a * 0.4) * (0.75 + 0.5 * b[..., None]) * (1 - 0.8 * crack[..., None])
    save("Ground_Basalt", np.dstack([rgb, 0.25 + 0.3 * tone * (1 - crack)]))
    save("Ground_Basalt_N", normal(a * 0.5 + (1 - crack) * 0.35 + b * 0.15, 10.0))
    heat = np.clip((noise(n, n, 2.6, 71, lo=1, hi=4) - 0.5) * 6.0, 0, 1)
    e = (np.clip(1 - edge / 0.008, 0, 1) ** 2 * heat)[..., None] * col(1.0, 0.4, 0.05) + (np.clip(1 - edge / 0.06, 0, 1) ** 2 * heat)[..., None] * col(0.3, 0.04, 0.0)
    save("Ground_Basalt_E", e)
    # lawn, 4 m a tile
    a, b = noise(n, n, 2.4, 72, lo=1), noise(n, n, 0.3, 73, lo=50)
    rgb = mix(col(0.07, 0.17, 0.04), col(0.16, 0.3, 0.07), a) * (0.8 + 0.4 * b[..., None])
    save("Ground_Lawn", np.dstack([rgb, 0.12 + 0.1 * b]))
    save("Ground_Lawn_N", normal(b, 4.0))
    # paving, 4 m a tile: 0.5 m slabs
    gx, gy = (x * 8) % 1, ((y * 8) + np.floor(x * 8) % 2 * 0.0) % 1
    joint = np.clip(1 - np.minimum(np.minimum(gx, 1 - gx), np.minimum(gy, 1 - gy)) / 0.03, 0, 1)
    tone = np.random.default_rng(74).random((8, 8)).astype(np.float32)[(np.floor(y * 8) % 8).astype(int), (np.floor(x * 8) % 8).astype(int)]
    a, b = noise(n, n, 2.2, 75, lo=1), noise(n, n, 0.4, 76, lo=40)
    rgb = (col(0.3, 0.3, 0.31) * (0.8 + 0.25 * tone[..., None]) * (0.8 + 0.3 * a[..., None]) * (0.9 + 0.2 * b[..., None])) * (1 - 0.6 * joint[..., None])
    save("Ground_Paving", np.dstack([rgb, 0.3 + 0.25 * a - 0.2 * joint]))
    save("Ground_Paving_N", normal((1 - joint) * 0.7 + b * 0.3, 5.0))


def fx():
    n = 1024
    f1, edge, cid = worley(n, n, 46, 81)
    crust = np.clip(edge / 0.07, 0, 1) ** 0.6
    save("Lava", np.dstack([crust, noise(n, n, 1.6, 82, lo=4), noise(n, n, 2.6, 83, lo=1, hi=10)]))
    m = 512
    h = noise(m, m, 1.6, 84, lo=3, hi=40) * 0.7 + noise(m, m, 0.5, 85, lo=30) * 0.3
    save("Water_N", normal(h, 7.0))
    save("Water_Foam", np.clip((noise(m, m, 1.8, 86, lo=4) - 0.35) * 2.2, 0, 1))
    # chain link, 0.5 m a tile
    c = 256
    y, x = np.mgrid[0:c, 0:c] / c * 2
    d = np.minimum(np.abs(((x + y) % 1) - 0.5), np.abs(((x - y) % 1) - 0.5))
    wire = np.clip((0.07 - d) / 0.02, 0, 1)
    save_rgba("Fence", np.dstack([np.full((c, c, 3), 0.42, np.float32) * (0.7 + 0.5 * wire[..., None]), wire]))
    # soft beam of a floodlight: bright at the lamp (v = 1), fading down and to the sides
    v, u = np.mgrid[0:256, 0:64]
    save("Beam", (np.sin(u / 63.0 * math.pi) ** 2 * (v / 255.0) ** 2.2).astype(np.float32))
    v, u = np.mgrid[0:128, 0:128]
    save("Pool", (np.clip(1 - np.hypot(u - 63.5, v - 63.5) / 63.5, 0, 1) ** 2).astype(np.float32))


def save_rgba(name, a):
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray((np.clip(a[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, name + ".png"))
    print("wrote", name, a.shape)


BRANDS = ("ZONKO", "NOVAFIZZ", "TURBOLT", "KIVIPOP", "MEGAWOBBLE", "SNORKIE", "BLORP", "VROOMIX", "NITRO NUTS", "WOBBLE TYRES", "YUMBO BURGER",
          "HONKO", "SKIDZ", "PUFFO", "MOTO MILK", "GRIPPO", "ZOOMALOO", "TOKO TACO", "BANANA FUEL", "GLOOP", "BONK!", "CRASHY CHIPS", "FLOOF",
          "DRIFTO", "QUACK COLA", "BOING", "WHEELIO", "GOALOO", "ZAPZAP", "MUNCHO", "TURBO TOFU", "PARTY PISTON")


def font(size):
    for f in ("impact.ttf", "arialbd.ttf", "arial.ttf"):
        try:
            return ImageFont.truetype(os.path.join("C:/Windows/Fonts", f), size)
        except OSError:
            pass
    return ImageFont.load_default()


def ads():
    """2 x 16 boards of 1024 x 128 (8 m x 1 m), invented brands."""
    rng = np.random.default_rng(91)
    im = Image.new("RGB", (2048, 2048), (0, 0, 0))
    pal = [(225, 40, 45), (20, 70, 200), (245, 190, 20), (20, 150, 90), (240, 240, 235), (25, 25, 30), (240, 110, 20), (130, 50, 190), (20, 170, 200), (235, 60, 140)]
    f = font(92)
    for k, name in enumerate(BRANDS):
        bg = pal[k % len(pal)]
        fg = (20, 20, 24) if sum(bg) > 420 else (245, 245, 240)
        ac = pal[(k * 3 + 4) % len(pal)]
        if ac == bg:
            ac = fg
        t = Image.new("RGB", (1024, 128), bg)
        d = ImageDraw.Draw(t)
        kind = k % 4
        if kind == 0:
            d.ellipse([24, 14, 124, 114], fill=ac)
            d.ellipse([52, 42, 96, 86], fill=bg)
        elif kind == 1:
            d.polygon([(20, 114), (74, 14), (128, 114)], fill=ac)
        elif kind == 2:
            for j in range(4):
                d.polygon([(20 + j * 30, 114), (50 + j * 30, 14), (66 + j * 30, 14), (36 + j * 30, 114)], fill=ac)
        else:
            d.rectangle([24, 22, 120, 106], fill=ac)
            d.rectangle([44, 42, 100, 86], fill=bg)
        d.rectangle([0, 0, 1023, 5], fill=ac)
        d.rectangle([0, 122, 1023, 127], fill=ac)
        w = d.textlength(name, font=f)
        d.text((170 + (830 - w) / 2, 8), name, font=f, fill=fg)
        im.paste(t, ((k % 2) * 1024, (k // 2) * 128))
    im.save(os.path.join(OUT, "Ads.png"))
    print("wrote Ads")


def city():
    """Facade tile (16 x 16 windows, 3 m a floor), its lit windows, and a far skyline strip."""
    n = 1024
    rng = np.random.default_rng(95)
    y, x = np.mgrid[0:n, 0:n]
    cx, cy = (x % 64) / 64.0, (y % 64) / 64.0
    glass = ((cx > 0.14) & (cx < 0.86) & (cy > 0.22) & (cy < 0.8)).astype(np.float32)
    grime = noise(n, n, 2.0, 96, lo=1)
    rgb = mix(col(0.2, 0.2, 0.22) * (0.75 + 0.5 * grime[..., None]), col(0.03, 0.045, 0.07), glass)
    save("Facade", np.dstack([rgb, 0.2 + 0.6 * glass]))
    lit = rng.random((16, 16))
    warm = rng.random((16, 16))
    L, Wm = lit[(y // 64) % 16, (x // 64) % 16], warm[(y // 64) % 16, (x // 64) % 16]
    on = (L > 0.62).astype(np.float32) * glass * (0.45 + 0.55 * ((L * 37) % 1))
    blind = np.clip(1.2 - cy * 0.5, 0, 1)
    e = on[..., None] * np.where((Wm > 0.3)[..., None], col(1.0, 0.72, 0.36), col(0.6, 0.8, 1.0)) * blind[..., None]
    save("Facade_E", e)
    w, h = 2048, 256
    a = np.zeros((h, w, 4), np.float32)
    xpos = 0
    while xpos < w:
        bw = int(rng.integers(26, 90))
        for layer, shade in ((0, 0.55), (1, 1.0)):
            bh = int(rng.integers(40, 150) * (1.0 if layer else 1.35))
            bh = min(bh, h - 8)
            x0, x1 = xpos + layer * int(bw * 0.3), min(w, xpos + bw + layer * int(bw * 0.3))
            if x1 <= x0:
                continue
            base = col(0.1, 0.12, 0.18) * shade
            a[:bh, x0:x1, :3] = base
            a[:bh, x0:x1, 3] = 1.0
            for wy in range(6, bh - 4, 7):
                for wx in range(x0 + 3, x1 - 3, 6):
                    if rng.random() > 0.6:
                        a[wy:wy + 3, wx:wx + 3, :3] = (col(1.0, 0.75, 0.4) if rng.random() > 0.3 else col(0.65, 0.85, 1.0)) * (0.5 + 0.5 * rng.random())
        xpos += bw + int(rng.integers(0, 14))
    save_rgba("Skyline", a)


def foliage():
    """Palm frond (512 x 256, rib along u) and a pine card (256 x 512)."""
    S = 4
    im = Image.new("RGBA", (512 * S, 256 * S), (60, 110, 40, 0))
    d = ImageDraw.Draw(im)
    rng = np.random.default_rng(97)
    mid = 128 * S
    for i in range(46):
        t = i / 45.0
        x = (20 + 470 * t) * S
        half = (118 * math.sin(math.pi * min(1.0, t * 1.15 + 0.08)) ** 0.7 + 6) * S
        lean = (26 + 40 * t) * S
        wdt = 9 * S
        for sgn in (-1, 1):
            g = int(95 + 70 * rng.random())
            c = (int(g * 0.42), g, int(g * 0.3), 255)
            d.polygon([(x - wdt, mid), (x + wdt, mid), (x + lean + rng.normal() * 6 * S, mid + sgn * half * (0.85 + 0.25 * rng.random()))], fill=c)
    d.line([(8 * S, mid), (500 * S, mid)], fill=(120, 130, 60, 255), width=5 * S)
    im.resize((512, 256), Image.LANCZOS).save(os.path.join(OUT, "Frond.png"))
    im = Image.new("RGBA", (256 * S, 512 * S), (30, 70, 45, 0))
    d = ImageDraw.Draw(im)
    cx = 128 * S
    d.rectangle([cx - 7 * S, 440 * S, cx + 7 * S, 511 * S], fill=(70, 48, 30, 255))
    for i in range(9):
        t = i / 8.0
        top, bot = (10 + 46 * i) * S, (10 + 46 * i + 92) * S
        half = (26 + 92 * t) * S
        for j in range(7):
            u = j / 6.0 * 2 - 1
            g = int(60 + 60 * rng.random())
            d.polygon([(cx + u * half * 0.25, top), (cx + u * half - 12 * S, bot), (cx + u * half + 12 * S, bot + 8 * S * rng.random())], fill=(int(g * 0.35), g, int(g * 0.55), 255))
        d.polygon([(cx, top - 4 * S), (cx - half * 0.3, top + 30 * S), (cx + half * 0.3, top + 30 * S)], fill=(210, 225, 235, 255))
    im.resize((256, 512), Image.LANCZOS).save(os.path.join(OUT, "Pine.png"))
    print("wrote Frond, Pine")


ALL = {"stadium": pitch_stadium, "street": pitch_street, "beach": pitch_beach, "volcano": pitch_volcano, "fjord": pitch_fjord,
       "details": details, "grounds": grounds, "fx": fx, "ads": ads, "city": city, "foliage": foliage}

if __name__ == "__main__":
    for k in (sys.argv[1:] or ALL):
        ALL[k]()
