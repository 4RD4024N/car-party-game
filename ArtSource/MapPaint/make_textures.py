# stylized tiling detail maps for CarParty/Map Painted, one per kind of surface
# R: tone (0.5 keeps the paint), G: cavity and height (1 the top face, lower in seams; the shader also bends the
# normal by it, so seams are drawn as rounded shoulders, not thin dark lines), B: smoothness shift (0.5 none)
# and MapPaint_<kind>_N, the same height as a normal map
# clean on purpose (docs/ART_DIRECTION.md): bold forms and joints, no cracks, stains or grime
# usage: python make_textures.py <out folder>
import os
import sys

import numpy as np
from PIL import Image

N = 1024
y, x = np.mgrid[0:N, 0:N] / N  # 0..1, x across (u), y down (v)


def noise(scale, seed):
    # tiling noise: white noise filtered in the frequency domain (periodic by construction); scale in cycles per tile
    r = np.random.default_rng(seed)
    f = np.fft.fft2(r.standard_normal((N, N)))
    ky = np.fft.fftfreq(N)[:, None] * N
    kx = np.fft.fftfreq(N)[None, :] * N
    k = np.sqrt(kx * kx + ky * ky)
    band = np.exp(-((k / scale) ** 2))
    n = np.real(np.fft.ifft2(f * band))
    return n / (np.abs(n).max() + 1e-9)


def fbm(scales, seed):
    total = np.zeros((N, N))
    amp = 1.0
    for i, s in enumerate(scales):
        total += noise(s, seed + i) * amp
        amp *= 0.5
    return total / (np.abs(total).max() + 1e-9)


def stretched(scale, seed, sx, sy):
    # noise squeezed sx times across and sy times along (grain, brushing, trowel strokes)
    n = noise(scale, seed)
    gx = (x * N * sx).astype(int) % N
    gy = (y * N * sy).astype(int) % N
    return n[gy, gx]


def wrapdist(a, period):
    a = np.mod(a, period)
    return np.minimum(a, period - a)


def shoulder(d, groove, width):
    # height from the distance to a joint (tile units): 0 in the groove, a rounded rise to 1 over `width`
    t = np.clip((d - groove) / width, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def dot(d, radius):
    return np.clip(1.0 - d / radius, 0.0, 1.0)


def cells(rows, cols, seed, stagger=0.5):
    # running bond: each row shifted by `stagger` of a cell; returns the cell index and the distance to its nearest joint
    ry = y * rows
    row = np.floor(ry).astype(int)
    bx = x * cols + stagger * (row % 2)
    col = np.floor(bx).astype(int) % cols
    d = np.minimum(wrapdist(ry, 1.0) / rows, wrapdist(bx, 1.0) / cols)
    per = np.random.default_rng(seed).uniform(-1, 1, (rows, cols))
    return per[row % rows, col], d, ry, bx


def save(name, tone, cavity, smooth, out):
    rgb = np.stack([np.clip(tone, 0, 1), np.clip(cavity, 0, 1), np.clip(smooth, 0, 1)], -1)
    Image.fromarray((rgb * 255 + 0.5).astype(np.uint8), "RGB").save(os.path.join(out, f"MapPaint_{name}.png"))
    normals(name, cavity, out)


# a joint as deep as this share of the tile's width, as the maps' materials have it (0.015 m over 2.5 m); the shaders scale the
# slope from here to the material's own joint depth and tile (Shaders/MapDetail.hlsl has the same number)
DEPTH = 0.006


def normals(name, height, out):
    # MapPaint_<name>_N: the height's slope as a tangent normal map, from the heights before they are rounded to 8 bits.
    # u right, v up; the image's rows go down
    h = np.clip(height, 0, 1)
    k = np.array([1, 2, 1]) / 4.0
    for axis in (0, 1):
        h = sum(w * np.roll(h, o, axis) for w, o in zip(k, (-1, 0, 1)))
    du = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * N / 2 * DEPTH
    dv = -(np.roll(h, -1, 0) - np.roll(h, 1, 0)) * N / 2 * DEPTH
    n = np.stack([-du, -dv, np.ones_like(du)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    Image.fromarray(((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8), "RGB").save(os.path.join(out, f"MapPaint_{name}_N.png"))


def paint(out):
    # rolled paint: a slow cloud of tone and a faint orange peel
    tone = 0.5 + 0.06 * fbm([3, 8], 1) + 0.02 * noise(90, 2)
    peel = noise(220, 3)
    cavity = 1.0 - 0.035 * np.clip(peel, 0, 1)
    smooth = 0.5 + 0.07 * noise(6, 4) - 0.04 * np.clip(peel, 0, 1)
    save("Paint", tone, cavity, smooth, out)


def concrete(out):
    # cast panels with chamfered joints, form tie dimples and faint pour lines
    joints = np.minimum(wrapdist(y, 0.5), wrapdist(x, 1.0))
    edge = shoulder(joints, 0.0015, 0.006)
    ties = np.hypot(wrapdist(x - 0.125, 0.25), wrapdist(y - 0.125, 0.25))
    dimple = dot(ties, 0.011) ** 1.5
    pores = np.clip(noise(200, 12) - 0.55, 0, 1) * 2.0
    pour = 0.02 * np.sin((y * 6 + 0.08 * noise(8, 14)) * 2 * np.pi)
    tone = 0.5 + 0.1 * fbm([4, 10, 30], 10) + 0.025 * noise(120, 11) + pour - 0.06 * (1 - edge)
    cavity = (0.4 + 0.6 * edge) * (1.0 - 0.45 * dimple) - 0.18 * pores
    smooth = 0.5 + 0.1 * fbm([5, 14], 13) - 0.1 * (1 - edge)
    save("Concrete", tone, cavity, smooth, out)


def brick(out):
    per, d, ry, bx = cells(10, 4, 20)
    edge = shoulder(d, 0.004, 0.007)
    mortar = 1.0 - shoulder(d, 0.0, 0.004)
    # each brick sits a little proud or back, and carries its own firing tone
    lift = np.random.default_rng(24).uniform(0.9, 1.0, 40)[(np.floor(ry).astype(int) * 4 + np.floor(bx).astype(int)) % 40]
    face = 0.04 * noise(70, 21) + 0.03 * fbm([6, 16], 22)
    tone = (0.5 + 0.11 * per + face) * (1 - mortar) + 0.6 * mortar
    cavity = (0.3 + 0.7 * edge) * lift
    smooth = 0.5 - 0.12 * mortar + 0.04 * noise(40, 23)
    save("Brick", tone, cavity, smooth, out)


def wood(out):
    planks = 8
    px = x * planks
    p = np.floor(px).astype(int) % planks
    r = np.random.default_rng(30)
    per = r.uniform(-1, 1, planks)
    ends = r.uniform(0, 1, planks)
    streak = stretched(50, 32, 6, 1 / 3)
    rings = np.sin((x * planks * 3 + 2.5 * stretched(6, 34, 2, 1 / 4)) * 2 * np.pi)
    side = shoulder(wrapdist(px, 1.0) / planks, 0.0012, 0.007)
    along = wrapdist(y - ends[p], 1.0)
    butt = shoulder(along, 0.0008, 0.004)
    # two nail heads near each butt joint
    across = np.mod(px, 1.0)
    nails = np.maximum(dot(np.hypot((across - 0.25) / planks, along - 0.012), 0.0035),
                       dot(np.hypot((across - 0.75) / planks, along - 0.012), 0.0035))
    knots = np.clip(noise(30, 33) - 0.82, 0, 1) * 5
    tone = 0.5 + 0.1 * per[p] + 0.08 * streak + 0.025 * rings - 0.12 * nails - 0.08 * knots
    cavity = (0.35 + 0.65 * side) * (0.4 + 0.6 * butt) - 0.25 * nails - 0.12 * knots
    smooth = 0.5 + 0.08 * streak + 0.1 * nails
    save("Wood", tone, cavity, smooth, out)


def metal(out):
    # bolted plates: rounded seams, domed rivets in a groove ring, brushed along
    seams = np.minimum(wrapdist(x, 0.5), wrapdist(y, 0.5))
    edge = shoulder(seams, 0.0012, 0.004)
    ra = np.hypot(wrapdist(x - 0.0125, 0.5), wrapdist(y, 0.0625))
    rb = np.hypot(wrapdist(y - 0.0125, 0.5), wrapdist(x, 0.0625))
    r = np.minimum(ra, rb)
    dome = dot(r, 0.006) ** 0.5
    ring = dot(np.abs(r - 0.0072), 0.0015)
    brushed = stretched(120, 40, 1 / 8, 1)
    tone = 0.5 + 0.05 * fbm([3, 9], 41) + 0.025 * brushed + 0.1 * dome - 0.05 * (1 - edge)
    cavity = 0.92 * (0.4 + 0.6 * edge) + 0.08 * dome - 0.3 * ring
    smooth = 0.5 + 0.1 * brushed + 0.07 * fbm([4], 42) + 0.08 * dome
    save("Metal", tone, cavity, smooth, out)


def corrugated(out):
    # the ribs are height now: the sun runs along their crests
    ribs = 14
    profile = np.cos(x * ribs * 2 * np.pi)
    sheet = shoulder(wrapdist(y, 1.0), 0.001, 0.004)
    screws = dot(np.hypot(wrapdist(x, 1.0 / ribs * 2), wrapdist(y - 0.25, 0.5)), 0.004)
    tone = 0.5 + 0.07 * profile + 0.045 * fbm([4, 12], 50) + 0.08 * screws
    cavity = (0.72 + 0.28 * profile) * (0.5 + 0.5 * sheet) - 0.2 * screws
    smooth = 0.5 + 0.1 * profile
    save("Corrugated", tone, cavity, smooth, out)


def fabric(out):
    weave = np.sin(x * 512 * np.pi / 2) * np.sin(y * 512 * np.pi / 2)
    tone = 0.5 + 0.035 * weave + 0.07 * fbm([3, 8], 60)
    seam = 1.0 - shoulder(wrapdist(x, 0.5), 0.0015, 0.006)
    stitch = dot(wrapdist(x - 0.008, 0.5), 0.0015) * (np.mod(y * 96, 1.0) < 0.55)
    cavity = 1.0 - 0.25 * seam - 0.3 * stitch - 0.05 * np.clip(weave, 0, 1)
    smooth = 0.5 - 0.05 * np.abs(weave)
    save("Fabric", tone, cavity, smooth, out)


def roof(out):
    rows, cols = 8, 6
    per, d, ry, bx = cells(rows, cols, 70)
    f = np.mod(ry, 1.0)  # 0 at a tile's top, 1 at its lower lip
    # each tile rises toward its lip, which overhangs the one below: a step down (and its shadow) under every row
    rise = 0.45 + 0.55 * f ** 0.8
    gap = shoulder(wrapdist(bx, 1.0) / cols, 0.002, 0.006)
    tone = 0.5 + 0.09 * per + 0.08 * (f - 0.5) + 0.035 * noise(60, 71)
    cavity = rise * (0.35 + 0.65 * gap)
    smooth = 0.5 + 0.05 * noise(30, 72)
    save("Roof", tone, cavity, smooth, out)


def stone(out):
    # cobbles: domed stones of their own tone in sunk joints
    count = 26
    r = np.random.default_rng(80)
    pts = r.uniform(0, 1, (count, 2))
    tones = r.uniform(-1, 1, count)
    lifts = r.uniform(0.88, 1.0, count)
    best = np.full((N, N), 9.0)
    second = np.full((N, N), 9.0)
    owner = np.zeros((N, N), int)
    for i, (px, py) in enumerate(pts):
        d = np.hypot(wrapdist(x - px, 1.0), wrapdist(y - py, 1.0))
        closer = d < best
        second = np.where(closer, best, np.minimum(second, d))
        owner = np.where(closer, i, owner)
        best = np.where(closer, d, best)
    edge = (second - best) * 0.5
    dome = shoulder(edge, 0.005, 0.045)
    joint = 1.0 - shoulder(edge, 0.0, 0.007)
    tone = (0.5 + 0.12 * tones[owner] + 0.06 * fbm([6, 18], 81)) * (1 - joint) + 0.4 * joint
    cavity = (0.25 + 0.75 * dome) * lifts[owner]
    smooth = 0.5 + 0.05 * noise(20, 82) - 0.12 * joint
    save("Stone", tone, cavity, smooth, out)


def tile(out):
    # glazed square tiles, narrow grout
    per, d, _, _ = cells(8, 8, 90, stagger=0.0)
    edge = shoulder(d, 0.0022, 0.003)
    grout = 1.0 - shoulder(d, 0.0, 0.0022)
    tone = (0.5 + 0.05 * per + 0.015 * noise(40, 91)) * (1 - grout) + 0.6 * grout
    cavity = 0.45 + 0.55 * edge
    smooth = 0.5 + 0.18 * (1 - grout) - 0.15 * grout
    save("Tile", tone, cavity, smooth, out)


def plaster(out):
    # trowelled render: broad soft strokes and shallow dents, no joints
    strokes = stretched(10, 100, 1 / 3, 1)
    dents = np.clip(noise(40, 101) - 0.35, 0, 1)
    tone = 0.5 + 0.08 * fbm([2, 5, 12], 102) + 0.04 * strokes
    cavity = 1.0 - 0.14 * dents - 0.04 * np.clip(noise(160, 103), 0, 1)
    smooth = 0.5 + 0.06 * strokes - 0.05 * dents
    save("Plaster", tone, cavity, smooth, out)


def paver(out):
    # running-bond block paving: chamfered blocks, each its own shade and set a touch high or low
    rows, cols = 12, 6
    per, d, ry, bx = cells(rows, cols, 110)
    edge = shoulder(d, 0.0015, 0.0055)
    lift = np.random.default_rng(111).uniform(0.9, 1.0, (rows, cols))[np.floor(ry).astype(int) % rows, np.floor(bx).astype(int) % cols]
    tone = 0.5 + 0.1 * per + 0.035 * fbm([8, 24], 112) - 0.08 * (1 - edge)
    cavity = (0.3 + 0.7 * edge) * lift
    smooth = 0.5 + 0.05 * noise(50, 113) - 0.1 * (1 - edge)
    save("Paver", tone, cavity, smooth, out)


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    os.makedirs(out, exist_ok=True)
    for make in (paint, concrete, brick, wood, metal, corrugated, fabric, roof, stone, tile, plaster, paver):
        make(out)
    print("done", out)
