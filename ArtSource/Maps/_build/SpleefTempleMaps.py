# -*- coding: utf-8 -*-
# SpleefTempleMaps.py - what is cut into the Ancient Temple's floor stones, as maps instead of triangles (CarParty/Spleef Temple Stone).
# Every stone is drawn as a height field in metres; its slopes, hollows and roughness go to two pictures, a stone each side by side:
#   SpleefTempleStoneShape: r, g slope, b roughness, a light reaching it      SpleefTempleStoneKinds: r cut-down ground, g gold, b jade, a pale stone
# Two tiles side by side: plain stone, and the carved round one. A tile is TILE metres across, the stone in its middle; the shader lays the stones and rolls their edges.
# Run: python3 ArtSource/Maps/_build/SpleefTempleMaps.py
import math, os
import numpy as np
from PIL import Image

N, TILE, TAU = 1024, 7.2, 2 * math.pi
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "Assets", "_Game", "Art", "Resources", "Party")
PX = TILE / N
axis = (np.arange(N) + 0.5) * PX - TILE / 2
X, Y = np.meshgrid(axis, axis)                     # row 0 is the bottom (v = 0)
RAD, ANG = np.hypot(X, Y), np.arctan2(Y, X)


def step(a, b, t):
    t = np.clip((t - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def blur(h, metres):
    f = np.fft.fftfreq(N, PX)
    g = np.exp(-2 * (math.pi * metres) ** 2 * (f[:, None] ** 2 + f[None, :] ** 2))
    return np.fft.ifft2(np.fft.fft2(h) * g).real


def cloud(seed, metres):
    """Soft noise of about this size, -1..1"""
    n = blur(np.random.default_rng(seed).standard_normal((N, N)), metres)
    return np.clip(n / (2.2 * n.std()), -1, 1)


def band(d, a, b, soft):
    """1 between a and b, walls this wide"""
    return step(a - soft / 2, a + soft / 2, d) * (1 - step(b - soft / 2, b + soft / 2, d))


def polygon(pts, soft):
    """1 inside a convex polygon given against the clock"""
    d = np.full((N, N), 1e9)
    for (ax, ay), (bx, by) in zip(pts, pts[1:] + pts[:1]):
        l = math.hypot(bx - ax, by - ay)
        d = np.minimum(d, ((bx - ax) * (Y - ay) - (by - ay) * (X - ax)) / l)
    return step(-soft / 2, soft / 2, d)


CUT = 0.055


def finish(h, cut, gold, jade, pale, seed, calm=1.0):
    """The stone's own skin over the carving, then the two pictures"""
    stone = np.clip(1 - cut - gold - jade, 0, 1)
    # chisel hollows, a grain, small round pits in patches
    h = h + calm * stone * (0.012 * cloud(seed + 1, 0.42) + 0.0035 * cloud(seed + 2, 0.075) + 0.0009 * cloud(seed + 3, 0.012))
    h = h + cut * (0.01 * cloud(seed + 4, 0.06) + 0.004 * cloud(seed + 5, 0.022))
    rnd, pits = np.random.default_rng(seed + 6), np.zeros((N, N))
    patch = cloud(seed + 7, 0.5)
    for _ in range(int(420 * calm * calm)):
        x, y, r = rnd.uniform(-3.3, 3.3), rnd.uniform(-3.3, 3.3), rnd.uniform(0.012, 0.045)
        i, j, w = int((y + TILE / 2) / PX), int((x + TILE / 2) / PX), int(r * 2.2 / PX) + 2
        if patch[i, j] < 0.05:
            continue
        s = np.s_[max(0, i - w):i + w, max(0, j - w):j + w]
        d = np.hypot(X[s] - x, (Y[s] - y) * rnd.uniform(0.8, 1.3)) / r
        pits[s] = np.maximum(pits[s], (1 - step(0.45, 1.05, d)))
    pits *= stone
    h = h - 0.011 * pits
    gy, gx = np.gradient(h, PX)
    slope = np.hypot(gx, gy)
    keep = np.minimum(1, 1.5 / np.maximum(slope, 1e-6))
    gx, gy = gx * keep, gy * keep
    nz = 1 / np.sqrt(1 + gx * gx + gy * gy)
    hollow = 0.6 * (blur(h, 0.05) - h) / 0.03 + 0.75 * (blur(h, 0.16) - h) / 0.05
    light = np.clip(1 - np.clip(hollow, 0, 1) * 0.75 - 0.3 * cut - 0.35 * pits, 0.12, 1)
    rough = 0.8 + 0.07 * cloud(seed + 8, 0.03) + 0.08 * cloud(seed + 9, 0.3) 
    rough = rough * (1 - gold) + gold * (0.4 + 0.12 * cloud(seed + 10, 0.05))
    rough = rough * (1 - jade) + jade * (0.17 + 0.05 * cloud(seed + 11, 0.12))
    rough = np.clip(np.maximum(rough, 0.95 * cut), 0.05, 1)
    rough = np.maximum(rough, 0.92 * pits)
    q = lambda a: np.clip(np.round(a * 255), 0, 255).astype(np.uint8)
    shape = np.dstack([q(-gx * nz * 0.5 + 0.5), q(-gy * nz * 0.5 + 0.5), q(rough), q(light)])
    return shape, np.dstack([q(blur(m, 0.011)) for m in (cut, gold, jade, pale)])      # soft enough to stay a straight line up close


Z = np.zeros((N, N))


def slab():
    """Plain stone: the small pieces and the stone's own edge are pattern enough"""
    return finish(Z, Z, Z, Z, Z, 10, calm=0.4)


def court():
    return 1 - step(2.43, 2.47, RAD + 0.01 * cloud(5, 0.12))


def raised(ground, parts):
    """parts: (mask, 'gold' | 'jade' | 'pale'); they stand on the cut-down ground, worn round at the top"""
    kinds = {"gold": Z, "jade": Z, "pale": Z}
    top = Z
    for mask, kind in parts:
        top = np.maximum(top, mask)
        kinds[kind] = np.maximum(kinds[kind], mask)
    cut = ground * (1 - top)
    h = -CUT * cut
    h = 0.45 * h + 0.55 * blur(h, 0.022)
    return h, cut, kinds


def sun():
    parts = [(band(RAD, 1.02, 1.42, 0.03), "gold"), (1 - step(0.6, 0.64, RAD), "jade")]
    for k in range(12):
        a, far = TAU * k / 12, 2.26 if k % 2 == 0 else 1.98
        o, t = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        pts = [(o[0] * d + t[0] * w, o[1] * d + t[1] * w) for d, w in ((1.56, -0.27), (far, -0.07), (far, 0.07), (1.56, 0.27))]
        parts.append((polygon(pts, 0.03), "pale"))
    h, cut, k = raised(court(), parts)
    # the ring is round, a line of beads runs in it; the jade is a dome
    h = h - k["gold"] * 0.03 * np.clip(np.abs(RAD - 1.22) / 0.2, 0, 1) ** 2
    bead = np.hypot(RAD - 1.22, 1.22 * (np.mod(ANG * 24 / TAU, 1) - 0.5) * TAU / 24)
    h = h + 0.022 * np.sqrt(np.clip(1 - (bead / 0.1) ** 2, 0, 1)) - k["jade"] * 0.09 * np.clip(RAD / 0.62, 0, 1) ** 2 + k["jade"] * 0.03
    return finish(h, cut, k["gold"], k["jade"], k["pale"], 70)


if __name__ == "__main__":
    tiles = [slab(), sun()]
    for which, name in enumerate(("SpleefTempleStoneShape", "SpleefTempleStoneKinds")):
        whole = Image.fromarray(np.concatenate([t[which] for t in tiles], axis=1)[::-1], "RGBA")
        # powers of two, or Unity leaves a picture with mipmaps uncompressed; channel by channel, alpha is no transparency here
        size = (2048, 1024)
        Image.merge("RGBA", [c.resize(size, Image.LANCZOS) for c in whole.split()]).save(os.path.join(OUT, name + ".png"), optimize=True)
        print(name, size)
