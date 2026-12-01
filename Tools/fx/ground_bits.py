"""Draws the ground debris atlas: 4x4 cells, near-white (the particle colour tints it).
Row 0 pebbles, row 1 grass blades, row 2 earth clods, row 3 sand grains. Usage: ground_bits.py out.png [preview.png]"""
import sys
import numpy as np
from PIL import Image

CELL = 128
SS = 4                      # supersampling
N = CELL * SS
L = np.array([-0.45, -0.55, 0.7]); L = L / np.linalg.norm(L)
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)


def noise(rng, scale, octaves=4):
    """Smooth value noise in 0..1 at the cell's resolution."""
    out = np.zeros((N, N), np.float32)
    amp, total = 1.0, 0.0
    for o in range(octaves):
        g = max(2, int(N / scale * (2 ** o)))
        grid = rng.random((g + 1, g + 1)).astype(np.float32)
        img = Image.fromarray((grid * 255).astype(np.uint8)).resize((N, N), Image.BICUBIC)
        out += np.asarray(img, np.float32) / 255 * amp
        total += amp
        amp *= 0.5
    return out / total


def shade(height, albedo, alpha, light=1.0, ambient=0.3):
    gy, gx = np.gradient(height)
    n = np.dstack([-gx, -gy, np.ones_like(height)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    lam = np.clip(n @ L, 0, 1)
    col = albedo * (ambient + (1 - ambient) * lam * light)
    return col, alpha


def blob(cx, cy, radius, harmonics, rng, lump=0.0, flat=1.0, rough=0.0):
    """A lumpy dome: inside mask (soft), height field, normalised distance t."""
    th = np.arctan2(yy - cy, xx - cx)
    d = np.hypot(xx - cx, yy - cy)
    r = np.full_like(d, radius)
    for k, a in harmonics:
        r += radius * a * np.sin(k * th + rng.random() * 6.28)
    if lump:
        r += radius * lump * (noise(rng, 60, 2) - 0.5)
    t = d / np.maximum(r, 1)
    inside = np.clip((1 - t) * radius * 0.5, 0, 1)
    h = np.sqrt(np.clip(1 - t ** 2, 0, 1)) ** 0.7 * radius * 0.55 * flat
    if rough:
        h += noise(rng, 18, 3) * radius * rough * (t < 1)
    return inside, h * (t < 1), t


def chip(cx, cy, R, sides, rng, soft, stretch=1.0, angle=0.0):
    """A rounded convex stone: soft max of half-planes (log-sum-exp), height a flat-topped dome on the depth."""
    angs = np.linspace(0, 6.2832, sides, endpoint=False) + rng.uniform(0, 6.28) + rng.uniform(-0.35, 0.35, sides)
    ca, sa = np.cos(angle), np.sin(angle)
    px, py = xx - cx, yy - cy
    qx, qy = (px * ca + py * sa) / stretch, (-px * sa + py * ca)
    terms = []
    for a in angs:
        dist = R * rng.uniform(0.82, 1.0)
        terms.append(qx * np.cos(a) + qy * np.sin(a) - dist)
    terms = np.array(terms)
    k = soft / R
    sdf = np.log(np.exp(terms * k).sum(axis=0)) / k
    depth = -sdf
    inside = np.clip(depth * 0.5, 0, 1)
    q = np.clip(depth / (R * 0.55), 0, 1)
    h = np.sqrt(np.clip(q * (2 - q), 0, 1)) * R * 0.45
    t = 1 - np.clip(depth / R, 0, 1)
    return inside, h, t


def pebble(rng, kind):
    cx, cy = N / 2 + rng.uniform(-20, 20), N / 2 + rng.uniform(-20, 20)
    R = N * 0.33
    if kind == 0:   # rounded oval stone
        harm = [(2, 0.16), (3, 0.05)]
        inside, h, t = blob(cx, cy, R, harm, rng, flat=0.9)
    elif kind == 1:  # angular chip: flat broken faces, worn corners
        inside, h, t = chip(cx, cy, R * 0.85, 6, rng, soft=10.0, stretch=1.2, angle=rng.uniform(0, 3))
    elif kind == 2:  # long flat stone
        harm = [(2, 0.32), (4, 0.05)]
        inside, h, t = blob(cx, cy, R, harm, rng, flat=0.55)
    else:            # a rounder chip, well worn
        inside, h, t = chip(cx, cy, R * 0.82, 5, rng, soft=5.0, stretch=1.1, angle=rng.uniform(0, 3))
    speck = noise(rng, 6, 2)
    albedo = 0.8 + 0.14 * noise(rng, 60, 3) - 0.14 * np.clip((speck - 0.66) * 8, 0, 1) + 0.06 * (speck < 0.3)
    if kind == 3:  # a pale vein across it
        vein = np.abs((xx - cx) * 0.6 + (yy - cy) * 0.8 + rng.uniform(-30, 30)) < 9
        albedo = np.where(vein, albedo + 0.15, albedo)
    h = h + noise(rng, 24, 2) * 2.5
    rim = 0.75 + 0.25 * np.clip((1 - t) / 0.15, 0, 1)
    col, a = shade(h, albedo * rim, inside)
    return np.dstack([col] * 3), a


def blade_mask(points, width_at, taper_tip=True):
    """Distance to a polyline: across coordinate u (-1..1) and along s (0..1) where inside."""
    pts = np.array(points, np.float32)
    seg = np.diff(pts, axis=0)
    lens = np.linalg.norm(seg, axis=1)
    cum = np.concatenate([[0], np.cumsum(lens)]) / lens.sum()
    best = np.full((N, N), 1e9, np.float32)
    s_at = np.zeros((N, N), np.float32)
    side = np.zeros((N, N), np.float32)
    for i, (p, v, ln) in enumerate(zip(pts[:-1], seg, lens)):
        rx, ry = xx - p[0], yy - p[1]
        tt = np.clip((rx * v[0] + ry * v[1]) / (ln * ln), 0, 1)
        dx, dy = rx - tt * v[0], ry - tt * v[1]
        dist = np.hypot(dx, dy)
        closer = dist < best
        best = np.where(closer, dist, best)
        s_at = np.where(closer, cum[i] + tt * (cum[i + 1] - cum[i]), s_at)
        side = np.where(closer, np.sign(v[0] * ry - v[1] * rx), side)
    w = width_at(s_at)
    u = side * best / np.maximum(w, 1e-3)
    inside = np.clip((w - best) * 0.6, 0, 1)
    return inside, u, s_at


def bezier(p0, p1, p2, n=40):
    t = np.linspace(0, 1, n)[:, None]
    return (1 - t) ** 2 * np.array(p0) + 2 * (1 - t) * t * np.array(p1) + t ** 2 * np.array(p2)


def one_blade(rng, base, tip, bend, width, jag=False):
    mid = ((base[0] + tip[0]) / 2 + bend, (base[1] + tip[1]) / 2)
    pts = bezier(base, mid, tip)
    def wfun(s):
        w = width * (1 - np.clip(s, 0, 1)) ** 0.75 * np.clip(s * 12, 0.35, 1)
        return w
    inside, u, s = blade_mask(pts, wfun)
    if jag:  # a torn base
        tear = (s < 0.12) & (np.abs(u) > 0.2 + 0.5 * noise(rng, 8, 1))
        inside = np.where(tear, 0, inside)
    fold = np.where(u > 0, 1.0, 0.72) - 0.18 * np.abs(u) ** 2
    rib = 1 + 0.25 * np.exp(-(u / 0.12) ** 2)
    veins = 1 - 0.06 * (np.sin(u * np.pi * 4) ** 2)
    along = 0.75 + 0.25 * s
    lum = fold * rib * veins * along
    # A little yellowing at the tip, a touch darker at the base.
    r = lum * (1 + 0.12 * s ** 2)
    g = lum * (1 + 0.04 * s ** 2)
    b = lum * (1 - 0.3 * s ** 2)
    return np.dstack([r, g, b]) * 0.92, inside


def over(dst_rgb, dst_a, rgb, a):
    a3 = a[..., None]
    out_a = a + dst_a * (1 - a)
    out = (rgb * a3 + dst_rgb * dst_a[..., None] * (1 - a3)) / np.maximum(out_a[..., None], 1e-4)
    return out, out_a


def grass(rng, kind):
    rgb = np.zeros((N, N, 3), np.float32); a = np.zeros((N, N), np.float32)
    if kind == 0:
        blades = [((N * 0.42, N * 0.92), (N * 0.6, N * 0.06), N * 0.16, N * 0.07, False)]
    elif kind == 1:
        blades = [((N * 0.35, N * 0.9), (N * 0.62, N * 0.1), N * 0.12, N * 0.06, False),
                  ((N * 0.58, N * 0.9), (N * 0.3, N * 0.18), -N * 0.1, N * 0.055, False)]
    elif kind == 2:
        blades = [((N * 0.5, N * 0.85), (N * 0.55, N * 0.2), N * 0.08, N * 0.11, True)]
    else:
        blades = [((N * 0.5, N * 0.9), (N * 0.25, N * 0.2), -N * 0.08, N * 0.05, False),
                  ((N * 0.5, N * 0.9), (N * 0.52, N * 0.05), N * 0.05, N * 0.055, False),
                  ((N * 0.5, N * 0.9), (N * 0.78, N * 0.22), N * 0.1, N * 0.05, False)]
    for base, tip, bend, width, jag in blades:
        c, m = one_blade(rng, base, tip, bend, width, jag)
        rgb, a = over(rgb, a, c, m)
    return rgb, a


def clod(rng, kind):
    cx, cy = N / 2 + rng.uniform(-15, 15), N / 2 + rng.uniform(-15, 15)
    R = N * (0.3 if kind != 3 else 0.24)
    inside, h, t = blob(cx, cy, R, [(3, 0.1), (5, 0.07), (2, 0.12)], rng, lump=0.35, flat=0.8, rough=0.35)
    albedo = 0.62 + 0.3 * noise(rng, 14, 3)
    grit = noise(rng, 5, 1)
    albedo = albedo + 0.25 * (grit > 0.78) - 0.2 * (grit < 0.18)
    rim = 0.7 + 0.3 * np.clip((1 - t) / 0.2, 0, 1)
    col, a = shade(h, albedo * rim, inside, ambient=0.35)
    rgb, alpha = np.dstack([col] * 3), a
    # Crumbs that came off with it.
    for _ in range(rng.integers(2, 5)):
        ang = rng.uniform(0, 6.28); dist = R * rng.uniform(1.15, 1.5)
        ci, ch, ct = blob(cx + np.cos(ang) * dist, cy + np.sin(ang) * dist, R * rng.uniform(0.1, 0.18),
                          [(3, 0.15)], rng, flat=0.8)
        cc, ca = shade(ch, 0.6 + 0.2 * rng.random() + 0 * ch, ci, ambient=0.35)
        rgb, alpha = over(rgb, alpha, np.dstack([cc] * 3), ca)
    return rgb, alpha


def grains(rng, kind):
    rgb = np.zeros((N, N, 3), np.float32); a = np.zeros((N, N), np.float32)
    count = [5, 8, 3, 12][kind]
    spread = [0.18, 0.24, 0.12, 0.28][kind]
    size = [0.09, 0.07, 0.12, 0.055][kind]
    for _ in range(count):
        cx = N / 2 + rng.normal(0, N * spread * 0.6)
        cy = N / 2 + rng.normal(0, N * spread * 0.6)
        r = N * size * rng.uniform(0.6, 1.3)
        cx = float(np.clip(cx, r * 1.4 + 8, N - r * 1.4 - 8)); cy = float(np.clip(cy, r * 1.4 + 8, N - r * 1.4 - 8))
        gi, gh, gt = blob(cx, cy, r, [(2, 0.15), (3, 0.08)], rng, flat=0.9)
        tone = rng.uniform(0.72, 1.0)
        col, ga = shade(gh, tone * (0.8 + 0.2 * np.clip((1 - gt) / 0.3, 0, 1)), gi)
        rgb, a = over(rgb, a, np.dstack([col] * 3), ga)
    return rgb, a


def main():
    out = sys.argv[1]
    rng = np.random.default_rng(20261201)
    atlas = np.zeros((CELL * 4, CELL * 4, 4), np.float32)
    makers = [pebble, grass, clod, grains]
    for row, make in enumerate(makers):
        for col in range(4):
            rgb, a = make(rng, col)
            rgb = np.clip(np.nan_to_num(rgb), 0, 1); a = np.clip(np.nan_to_num(a), 0, 1)
            img = Image.fromarray((np.dstack([rgb, a]) * 255).astype(np.uint8), "RGBA").resize((CELL, CELL), Image.LANCZOS)
            arr = np.asarray(img, np.float32) / 255
            # Bleed colour into the transparent edge so mipmaps don't darken the outline.
            atlas[row * CELL:(row + 1) * CELL, col * CELL:(col + 1) * CELL] = arr
    rgb = atlas[..., :3]; a = atlas[..., 3:]
    mean = (rgb * a).sum(axis=(0, 1)) / max(a.sum(), 1)
    atlas[..., :3] = np.where(a > 0.02, rgb / np.maximum(a, 1e-3) * a + rgb * 0, mean)
    atlas[..., :3] = np.where(a > 0.02, rgb, mean)
    Image.fromarray((np.clip(atlas, 0, 1) * 255).astype(np.uint8), "RGBA").save(out)
    if len(sys.argv) > 2:
        # Preview: tinted as the game would (gravel grey, grass green, earth brown, sand) on a mid background.
        tints = [(0.56, 0.54, 0.5), (0.3, 0.55, 0.18), (0.45, 0.34, 0.22), (0.84, 0.74, 0.55)]
        bg = np.full((CELL * 4, CELL * 4, 3), 0.35, np.float32)
        for row, tint in enumerate(tints):
            sl = slice(row * CELL, (row + 1) * CELL)
            c = atlas[sl, :, :3] * np.array(tint); al = atlas[sl, :, 3:]
            bg[sl] = c * al + bg[sl] * (1 - al)
        Image.fromarray((bg * 255).astype(np.uint8)).resize((CELL * 8, CELL * 8), Image.NEAREST).save(sys.argv[2])


main()
