# Seamless ground for the generated maps' land (Race Terrain, Race Ground Strip; RaceGround.hlsl reads them): turf, dune sand,
# cliff rock, bedded sandstone, gravel and paving. Same kind of set as the roads' (make_road_textures.py): T_Ground_<Set>_Albedo
# (rgb sRGB, smoothness in A) + T_Ground_<Set>_Normal. The shader divides by the set's mean, so the map keeps its own colours.
# usage: python3 make_ground_textures.py <out dir> [set ...]     writes grounds.json with each set's mean, smoothness and tile (m)
import json, os
import numpy as np
import make_road_textures as road
from make_road_textures import N, OUT, ONLY, U, V, noise, normal, save, smooth, srgb, stones

means_path = os.path.join(OUT, "grounds.json")
means = json.load(open(means_path)) if os.path.exists(means_path) else {}


def write(name, tile, rgb, gloss, height, tilt=None):
    """tilt: slopes along u and v on top of the height's own (faces that lean without a step where they meet)."""
    save(np.dstack([srgb(rgb), np.clip(gloss, 0, 1)]), f"T_Ground_{name}_Albedo")
    n = normal(height, tile)
    if tilt is not None:
        n = n / n[..., 2:]
        n[..., 0] -= tilt[0]
        n[..., 1] -= tilt[1]
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
    save(n * 0.5 + 0.5, f"T_Ground_{name}_Normal")
    means[name] = {"tile": tile, "mean": float(rgb.mean()), "smooth": float(np.clip(gloss, 0, 1).mean()),
                   "contrast": float(rgb.mean(-1).std() / rgb.mean())}
    print(name, means[name], flush=True)


def turf(tile=3.0, count=90000, seed=5):
    """Blades laid over one another, combed clump by clump: broad and few, so they still read as grass and not as grain."""
    r = np.random.default_rng(seed)
    comb = np.arctan2(noise(5, seed + 1), noise(5, seed + 2))
    thick = noise(9, seed + 3)
    px = r.random((count, 2)) * N
    i, j = px[:, 1].astype(int), px[:, 0].astype(int)
    angle = comb[i, j] + r.normal(0, 0.75, count)
    length = r.uniform(0.07, 0.15, count) * (1 + 0.18 * np.clip(thick[i, j], -1.5, 1.5)) / tile * N
    width = r.uniform(0.006, 0.011, count) / tile * N
    curl = r.normal(0, 0.7, count)
    lift = r.random(count) * 0.6 + 0.4 * np.clip(0.5 + 0.3 * thick[i, j], 0, 1)
    shade = r.random(count)
    straw = r.random(count) < 0.05
    height = np.zeros(N * N, np.float32)
    grey = np.full(N * N, 0.10, np.float32) * (1 + 0.15 * noise(300, seed + 4).ravel().astype(np.float32))
    hue = np.zeros(N * N, np.float32)
    order = np.argsort(lift)
    steps, across = 130, 11
    t = np.linspace(0, 1, steps)
    s = np.linspace(-0.5, 0.5, across)
    for part in np.array_split(order, count // 1500):
        a = angle[part, None] + curl[part, None] * t[None]
        step = length[part, None] / steps
        x = px[part, 0, None] + np.cumsum(np.cos(a) * step, 1)
        y = px[part, 1, None] + np.cumsum(np.sin(a) * step, 1)
        w = width[part, None] * np.minimum(1, 0.55 + t * 1.6) * np.sqrt(np.clip(1 - t ** 2.2, 0, 1))
        X = x[..., None] - np.sin(a)[..., None] * w[..., None] * s
        Y = y[..., None] + np.cos(a)[..., None] * w[..., None] * s
        k = ((Y.astype(int) % N) * N + X.astype(int) % N)
        arch = np.sin(np.pi * np.clip(t * 0.8 + 0.1, 0, 1))
        h = lift[part, None, None] * (0.35 + 0.65 * arch[None, :, None]) + 0.10 * (1 - (2 * np.abs(s)) ** 2)[None, None]
        g = (0.13 + 0.13 * shade[part, None, None]) * (0.62 + 0.55 * t[None, :, None]) * (0.70 + 0.42 * lift[part, None, None])
        g = g * (1 - 0.16 * (np.abs(s) < 0.06))[None, None]   # the fold down the middle
        c = np.where(straw[part], 1.0, (shade[part] - 0.5) * 0.45)[:, None, None]
        h, g, c = (np.broadcast_to(v, k.shape).ravel().astype(np.float32) for v in (h, g, c))
        k = k.ravel()
        o = np.argsort(h, kind="stable")
        k, h, g, c = k[o], h[o], g[o], c[o]
        last = np.zeros(N * N, np.int64)
        last[k] = np.arange(len(k)) + 1
        at = np.nonzero(last)[0]
        q = last[at] - 1
        up = h[q] > height[at] - 0.06
        at, q = at[up], q[up]
        height[at], grey[at], hue[at] = h[q], g[q], c[q]
    height, grey, hue = (v.reshape(N, N) for v in (height, grey, hue))
    # deep in the sward it is dark
    grey = grey * (0.55 + 0.45 * smooth(0.0, 0.55, height))
    rgb = grey[..., None] * (1 + hue[..., None] * np.array([0.35, 0.04, -0.25]))
    write("Turf", tile, rgb, 0.10 + 0.12 * smooth(0.3, 0.9, height), height * 0.022)


def dune(tile=4.0, seed=71):
    """Loose sand under the wind: low ripples that run together and die out, grain, a rare pebble."""
    road.TILE = tile
    bend = noise(1.6, seed) * 0.020 + noise(6, seed + 1) * 0.0035
    phase = (V + bend) * 26
    f = phase % 1.0
    ridge = np.where(f < 0.68, f / 0.68, (1 - f) / 0.32)       # long windward side, short lee
    ridge = ridge * ridge * (3 - 2 * ridge)
    here = smooth(-1.3, 0.5, noise(3, seed + 3))
    grit, fine = noise(620, seed + 4), noise(200, seed + 5, lo=60)
    soft = noise(12, seed + 6)
    e, r = stones(0.05, seed + 7, 0.2)
    peb = np.clip((e - 0.012) / 0.012, 0, 1) * (r[..., 2] < 0.035)
    dome = np.sqrt(1 - (1 - peb) ** 2)
    grey = 0.30 * (1 + 0.15 * (ridge - 0.5) * here + 0.045 * grit + 0.03 * fine + 0.05 * soft)
    k = smooth(0.1, 0.5, dome)
    grey = grey * (1 - k) + 0.30 * (0.6 + 0.6 * r[..., 0]) * k
    rgb = grey[..., None] * (1 + (ridge * here - 0.4)[..., None] * 0.05 * np.array([1, 0, -1]) * (1 - k[..., None]))
    height = ridge * here * 0.011 + 0.010 * soft + 0.00035 * grit + 0.0007 * fine + dome * 0.012
    write("Dune", tile, rgb, 0.10 + 0.10 * k + 0.02 * grit, height)


def cliff(tile=6.0, seed=83):
    """Broken rock: flat faces leaning every way, straight breaks between, some of them split up small."""
    road.TILE = tile
    e1, r1 = stones(0.95, seed, 0.10)
    e2, r2 = stones(0.32, seed + 20, 0.12)
    e3, r3 = stones(0.11, seed + 30, 0.15)
    grit, crumb = noise(700, seed + 40), noise(130, seed + 41, lo=25)
    cloud = noise(5, seed + 42)
    broken = (r1[..., 1] > 0.45) * smooth(0.0, 0.05, e1)
    small = broken * (r2[..., 1] > 0.7) * smooth(0.0, 0.02, e2)
    crack1 = smooth(0.030, 0.0, e1 - 0.010 * crumb) * smooth(-1.1, 0.2, noise(7, seed + 43))
    crack2 = smooth(0.011, 0.0, e2 - 0.004 * crumb) * broken
    crack = np.maximum(crack1, crack2 * 0.6)
    edge = smooth(0.075, 0.035, e1) * (1 - crack1) + 0.6 * smooth(0.032, 0.012, e2) * broken * (1 - crack2)
    du = (r1[..., 0] - 0.5) * 0.75 + (r2[..., 0] - 0.5) * 0.55 * broken + (r3[..., 0] - 0.5) * 0.5 * small
    dv = (r1[..., 2] - 0.5) * 0.75 + (r2[..., 2] - 0.5) * 0.55 * broken + (r3[..., 2] - 0.5) * 0.5 * small
    grey = 0.26 * (1 + 0.20 * (r1[..., 0] - 0.5) + 0.16 * (r2[..., 0] - 0.5) * broken + 0.05 * grit + 0.06 * crumb + 0.06 * cloud)
    grey *= (1 + 0.14 * edge) * (1 - 0.5 * crack)
    rgb = grey[..., None] * (1 + ((r1[..., 2] - 0.5) * 0.06 + 0.03 * cloud)[..., None] * np.array([1, 0.1, -1]))
    height = 0.0028 * crumb + 0.0007 * grit - 0.030 * crack1 - 0.008 * crack2
    write("Cliff", tile, rgb, 0.20 + 0.08 * r1[..., 1] - 0.10 * crack + 0.02 * grit, height, (du, dv))


def bedded(tile=6.0, seed=97):
    """Sandstone: beds along u of uneven thickness, some undercut, broken by upright joints."""
    road.TILE = tile
    r = np.random.default_rng(seed)
    cuts = np.sort((np.arange(17) + 0.75 * r.random(17)) / 17)
    y = (V + 0.006 * noise(3, seed + 1) + 0.0022 * noise(14, seed + 2)) % 1.0
    k = np.searchsorted(cuts, y.ravel()).reshape(N, N) % 17
    lo, hi = cuts[(k - 1) % 17], cuts[k]
    thick = (hi - lo) % 1.0
    d = ((y - lo) % 1.0) / thick
    edge = np.minimum(d, 1 - d) * thick * tile
    proud, tone = r.random(17)[k], r.random(17)[k]
    # joints: cells tall and wide, a fresh row for every bed
    n = 2 + (r.random(17) * 3).astype(int)[k]
    x = (U + r.random(17)[k] + 0.01 * noise(8, seed + 3)) * n
    j = np.abs((x + 0.5) % 1.0 - 0.5) / n * tile
    block = np.sin((np.floor(x) % n + k * 7.3) * 12.9898) * 43758.5453 % 1.0
    grit, crumb = noise(700, seed + 5), noise(120, seed + 6, lo=20)
    lam = noise(150, seed + 7, 0.06)                            # fine lamination within a bed
    seam = smooth(0.035, 0.0, edge - 0.008 * crumb)
    joint = smooth(0.022, 0.0, j - 0.006 * crumb) * (tone > 0.3)
    lip = smooth(0.09, 0.035, edge) * (1 - seam) * (d > 0.5)
    grey = 0.26 * (1 + 0.26 * (tone - 0.5) + 0.12 * (block - 0.5) + 0.07 * lam + 0.05 * grit + 0.06 * crumb)
    grey *= (1 + 0.14 * lip) * (1 - 0.45 * seam) * (1 - 0.4 * joint)
    rgb = grey[..., None] * (1 + ((tone - 0.5) * 0.14)[..., None] * np.array([1, 0, -1]))
    height = 0.05 * proud + 0.014 * block + 0.004 * lam + 0.003 * crumb + 0.0008 * grit - 0.03 * seam - 0.015 * joint
    write("Beds", tile, rgb, 0.16 - 0.08 * seam + 0.02 * grit, height)


def gravel(tile=2.0, seed=109):
    """River gravel poured deep: round stones over smaller ones, dark between."""
    road.TILE = tile
    height = np.zeros((N, N))
    grey = np.full((N, N), 0.09)
    tint = np.zeros((N, N))
    for size, base, share, s in ((0.017, 0.10, 1.0, 0), (0.030, 0.30, 0.62, 20), (0.044, 0.45, 0.34, 40)):
        e, r = stones(size, seed + s, 0.15)
        t = np.clip(e / (size * 0.36), 0, 1) * (r[..., 2] < share)
        dome = np.sqrt(1 - (1 - t) ** 2)
        h = (base + 0.12 * r[..., 1]) * (t > 0) + dome * size * 9
        up = (h > height) & (t > 0.02)
        shade = (0.17 + 0.24 * r[..., 0]) * (0.55 + 0.45 * smooth(0, 0.6, dome))
        grey, tint, height = np.where(up, shade, grey), np.where(up, r[..., 1] - 0.5, tint), np.where(up, h, height)
    grit = noise(600, seed + 60)
    grey *= 1 + 0.05 * grit
    rgb = grey[..., None] * (1 + tint[..., None] * np.array([0.22, 0.02, -0.22]))
    write("Gravel", tile, rgb, 0.16 + 0.10 * smooth(0.3, 0.8, height) + 0.02 * grit, height * 0.022)


def paving(tile=4.0, seed=127):
    """One metre slabs, half a slab over from row to row: each its own shade, sand in the joints."""
    road.TILE = tile
    r = np.random.default_rng(seed)
    row = np.floor(V * 4).astype(int) % 4
    x = U * 4 + 0.5 * (row % 2)
    col = np.floor(x).astype(int) % 4
    dice = r.random((4, 4, 3))[row, col]
    d = np.minimum(np.abs((x + 0.5) % 1 - 0.5), np.abs((V * 4 + 0.5) % 1 - 0.5))
    grit, fine, cloud = noise(700, seed + 1), noise(160, seed + 2, lo=50), noise(8, seed + 3)
    joint = smooth(0.007, 0.004, d + 0.0006 * fine)
    worn = smooth(0.05, 0.008, d + 0.008 * cloud) * (1 - joint)
    pit = smooth(1.7, 2.2, noise(260, seed + 4))
    grey = 0.30 * (1 + 0.16 * (dice[..., 0] - 0.5) + 0.035 * grit + 0.03 * fine + 0.05 * cloud - 0.07 * worn)
    grey *= (1 - 0.25 * pit) * (1 - 0.42 * joint)
    rgb = grey[..., None] * (1 + ((dice[..., 1] - 0.5) * 0.05)[..., None] * np.array([1, 0, -1]))
    height = 0.006 * (1 - joint) * smooth(0.004, 0.012, d) + 0.0016 * (dice[..., 2] - 0.5) + 0.0002 * grit + 0.0004 * fine - 0.001 * pit
    write("Paving", tile, rgb, 0.24 + 0.10 * (dice[..., 1] - 0.5) - 0.12 * joint - 0.06 * worn + 0.02 * grit, height)


def concrete(tile=4.0, seed=151):
    """Poured concrete worn down to its stones: grit, pores, small chips, a few hairline cracks. No joints: a map lays its own."""
    road.TILE = tile
    grit, fine, cloud, patch = noise(700, seed + 1), noise(170, seed + 2, lo=45), noise(6, seed + 3), noise(26, seed + 4, lo=7)
    pore = smooth(1.8, 2.4, noise(210, seed + 6))
    chip, dice = stones(0.035, seed + 7, 0.2)
    worn = smooth(-0.4, 1.0, noise(8, seed + 8) + 0.5 * patch)
    shown = smooth(0.003, 0.007, chip) * (dice[..., 2] < 0.30) * worn
    far, _ = stones(1.3, seed + 9, 0.06)
    hair = smooth(0.0045, 0.0008, far + 0.0022 * fine + 0.0015 * patch) * smooth(0.4, 0.9, noise(3, seed + 10))
    grey = 0.30 * (1 + 0.06 * grit + 0.055 * fine + 0.025 * cloud + 0.05 * patch + 0.45 * (dice[..., 0] - 0.45) * shown)
    grey *= (1 - 0.35 * pore) * (1 - 0.45 * hair)
    rgb = grey[..., None] * (1 + ((dice[..., 1] - 0.5) * 0.12 * shown)[..., None] * np.array([1, 0, -1]))
    height = 0.0004 * grit + 0.0009 * fine + 0.0006 * patch + 0.0009 * shown - 0.0020 * pore - 0.003 * hair
    write("Concrete", tile, rgb, 0.22 + 0.08 * shown - 0.12 * pore + 0.02 * grit, height)


SETS = {"Concrete": concrete, "Turf": turf, "Dune": dune, "Cliff": cliff, "Beds": bedded, "Gravel": gravel, "Paving": paving}
if __name__ == "__main__":
    for key, make in SETS.items():
        if not ONLY or key in ONLY:
            make()
    json.dump(means, open(means_path, "w"), indent=1)
