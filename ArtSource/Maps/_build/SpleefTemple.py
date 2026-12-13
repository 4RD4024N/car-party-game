# -*- coding: utf-8 -*-
# spleef map "Antik Tapınak" (parts for the code-built arena, SpleefMode.Map.Temple.cs): jungle temple court over a misty gorge
# run: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefTemple.py
# out: Assets/_Game/Art/Resources/Party/SpleefTemple<Part>.fbx, ArtSource/Maps/SpleefTemple.blend, SpleefTemple_report.json
# dims = (X, Y, Z) in Blender = (Unity x, z, height); in Unity (ArenaKit.Dress) Blender +Y is the shape's local +Z, so fronts build towards +Y
import bpy, bmesh, math, os, sys, json, random
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SpleefTemple.blend")
OUT_REPORT = os.path.join(HERE, "SpleefTemple_report.json")

STONE = ["#8C7F6B", "#8D8478", "#7D746A", "#8D8770"]
STONE_L = ["#B5AD98", "#B5A784", "#9E9C94"]
STONE_D = ["#6F6A5C", "#6B5F48"]
STONE_DD = ["#575246", "#5B5146"]
SEAM = "#2B2620"
PIT = "#3B322C"
MOSS = ["#4F7A44", "#4E7343", "#5E6B3C", "#56603A"]
MOSS_D = "#3F4D33"
LEAF = ["#266B33", "#3F7A3A", "#4A8442", "#3B5A35", "#579940"]
LEAF_D = "#2F4A2B"
BUSH = ["#2F4A2B", "#3B5A35", "#266B33", "#3F7A3A", "#4A8442"]
OCHRE = "#B8A56A"
OCHRE_D = "#8E7F4C"
GOLD = "#D9AD33"
JADE = "#4AA58E"
EYE = "#1F1D1C"
ROCK = ["#6B5F48", "#6F6A5C", "#7D746A", "#575246", "#8C7F6B", "#5B5146"]
ROCK_WET = "#4A4540"
WATER = ["#79C3E8", "#8CBFE6", "#A9C9E8", "#BFEAFA"]
FOAM = "#F2F2ED"
CLOUD = ["#D8D1BE", "#EBDDBE", "#F0ECE0", "#F4ECD8"]

DECK = 0.9          # flagstones lie from here to the cell's top
FLOOR_Z = {"SpleefTemplePyramid": 45.0, "SpleefTempleCliff": 110.0, "SpleefTempleCliffFalls": 110.0, "SpleefTempleGate": 62.0}
NOTES = {}


def prism(mb, pts, z0, z1, top, side, skip=()):
    """Upright prism on a convex outline: top and sides, no bottom; skip = edges left open."""
    n = len(pts)
    c = (sum(p[0] for p in pts) / n, sum(p[1] for p in pts) / n, (z0 + z1) / 2)
    for i in range(n):
        if i in skip:
            continue
        a, b = pts[i], pts[(i + 1) % n]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], side, away=c)
    mb.face([(p[0], p[1], z1) for p in pts], top, hint=(0, 0, 1))


def strand(mb, r, x, y, z, length, out, s=1.0):
    """A vine hanging from (x, y, z); out = unit (dx, dy) away from the face it hangs on."""
    tx, ty = -out[1], out[0]
    p = (x + out[0] * 0.12 * s, y + out[1] * 0.12 * s, z)
    done = 0.0
    while length - done > 0.4 * s:
        step = min(r.uniform(1.3, 2.0) * s, length - done)
        w = r.uniform(-0.3, 0.3) * s
        q = (p[0] + tx * w, p[1] + ty * w, p[2] - step)
        F.beam(mb, p, q, 0.13 * s, LEAF_D)
        side = 1 if r.random() < 0.5 else -1
        tip = (q[0] + tx * side * 0.6 * s + out[0] * 0.25 * s, q[1] + ty * side * 0.6 * s + out[1] * 0.25 * s, q[2] - 0.35 * s)
        F.beam(mb, q, tip, 0.42 * s, r.choice(LEAF), h=0.05 * s)
        p = q
        done += step


def blob(mb, cx, cy, cz, rx, ry, rz, cols, seed, sub=2):
    """A lumpy ball; cols run from its underside's colour to its top's."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    off = Vector((seed * 1.37, seed * 0.71, seed * 2.13))
    for v in bm.verts:
        n = v.co.normalized()
        d = 1.0 + 0.2 * noise.noise(n * 1.7 + off)
        v.co = Vector((cx + n.x * rx * d, cy + n.y * ry * d, cz + n.z * rz * d))
    bm.normal_update()
    for f in bm.faces:
        c = f.calc_center_median()
        up = f.normal.z * 0.5 + 0.5 + 0.18 * noise.noise(Vector((c.x, c.y, c.z)) * (2.0 / max(rx, ry)) + off)
        col = cols[max(0, min(len(cols) - 1, int(up * len(cols))))]
        mb.face([tuple(v.co) for v in f.verts], col, away=(cx, cy, cz))
    bm.free()


def courses(mb, r, cx, cy, half, z0, z1, lo, hi):
    """A pier of stacked blocks, a dark joint between each two."""
    z = z0
    first = True
    while z1 - z > 0.05:
        h = min(r.uniform(lo, hi), z1 - z)
        if z1 - z - h < lo * 0.5:
            h = z1 - z
        w = half + r.uniform(-0.12, 0.0)
        F.b2(mb, cx - w, cx + w, cy - w, cy + w, z, z + h - 0.14, r.choice(STONE), skip=() if first else ("-z",))
        F.b2(mb, cx - w + 0.16, cx + w - 0.16, cy - w + 0.16, cy + w - 0.16, z + h - 0.14, z + h, SEAM, skip=("+z", "-z"))
        z += h
        first = False


# CELLS 8 x 8 x 1: flagstones on a two-course block, seams a little below the top
def body(mb, deck, top):
    F.b2(mb, -4, 4, -4, 4, 0.0, 0.42, STONE_DD[0], skip=("+z",))
    F.b2(mb, -4, 4, -4, 4, 0.42, deck, STONE_D[0], top=top, skip=("-z",))


def cracked(mb, r, x0, x1, y0, y1, col):
    e = 0.04
    ya = y0 + (y1 - y0) * r.uniform(0.3, 0.7)
    yb = y0 + (y1 - y0) * r.uniform(0.3, 0.7)
    xm = x0 + (x1 - x0) * r.uniform(0.4, 0.6)
    ym = (ya + yb) / 2 + r.uniform(-0.3, 0.3)
    other = r.choice(STONE)
    side = STONE_DD[1]
    prism(mb, [(x0, y0), (xm, y0), (xm, ym - e), (x0, ya - e)], DECK, 1.0, col, side, skip=(1,))
    prism(mb, [(xm, y0), (x1, y0), (x1, yb - e), (xm, ym - e)], DECK, 1.0, col, side, skip=(3,))
    prism(mb, [(x0, ya + e), (xm, ym + e), (xm, y1), (x0, y1)], DECK, 1.0, other, side, skip=(1,))
    prism(mb, [(xm, ym + e), (x1, yb + e), (x1, y1), (xm, y1)], DECK, 1.0, other, side, skip=(3,))


def chipped(mb, r, x0, x1, y0, y1, col):
    """A flagstone with one corner broken off and moss grown in its place."""
    ring = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
    k = r.randrange(4)
    c = ring[k]
    p, n = ring[k - 1], ring[(k + 1) % 4]

    def toward(a, b, d):
        length = math.hypot(b[0] - a[0], b[1] - a[1])
        return (a[0] + (b[0] - a[0]) * d / length, a[1] + (b[1] - a[1]) * d / length)

    pa = toward(c, p, r.uniform(0.7, 1.3))
    pb = toward(c, n, r.uniform(0.7, 1.3))
    prism(mb, ring[:k] + [pa, pb] + ring[k + 1:], DECK, 1.0, col, STONE_DD[1])
    prism(mb, [pa, c, pb], DECK, 0.975, r.choice(MOSS), MOSS_D, skip=(2,))


def paving(mb, seed, moss, cracks, seams):
    r = random.Random(seed)
    g = 0.05
    ys = [-4.0, -1.4 + r.uniform(-0.4, 0.4), 1.4 + r.uniform(-0.4, 0.4), 4.0]
    counts = [2, 3, 2] if r.random() < 0.5 else [3, 2, 3]
    for b in range(3):
        if counts[b] == 2:
            xs = [-4.0, r.uniform(-1.2, 1.2), 4.0]
        else:
            xs = [-4.0, -1.4 + r.uniform(-0.45, 0.45), 1.4 + r.uniform(-0.45, 0.45), 4.0]
        y0 = ys[b] + (g if b else 0.0)
        y1 = ys[b + 1] - (g if b < 2 else 0.0)
        for a in range(len(xs) - 1):
            x0 = xs[a] + (g if a else 0.0)
            x1 = xs[a + 1] - (g if a < len(xs) - 2 else 0.0)
            col = r.choice(STONE)
            roll = r.random()
            if roll < cracks and x1 - x0 > 2.4:
                cracked(mb, r, x0, x1, y0, y1, col)
            elif roll < cracks + moss:
                chipped(mb, r, x0, x1, y0, y1, col)
            else:
                prism(mb, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], DECK, 1.0, col, STONE_DD[1])
            if a and r.random() < seams:
                mb.face([(xs[a] - g, y0, 0.96), (xs[a] + g, y0, 0.96), (xs[a] + g, y1, 0.96), (xs[a] - g, y1, 0.96)], r.choice(MOSS),
                        hint=(0, 0, 1))
        if b and r.random() < seams * 1.5:
            a0 = r.uniform(-4.0, -1.0)
            a1 = r.uniform(1.0, 4.0)
            mb.face([(a0, ys[b] - g, 0.96), (a1, ys[b] - g, 0.96), (a1, ys[b] + g, 0.96), (a0, ys[b] + g, 0.96)], r.choice(MOSS),
                    hint=(0, 0, 1))


def cell(mb):
    body(mb, DECK, SEAM)
    paving(mb, 1403, 0.12, 0.3, 0.0)


def cell_moss(mb):
    body(mb, DECK, MOSS_D)
    paving(mb, 2207, 0.5, 0.15, 0.7)


def ring(mb, r0, r1, z0, z1, col, side, notch=None, nw=0.5):
    """A square band between half-widths r0 and r1; notch 'x' or 'y' opens the two sides across that axis."""
    def bar(x0, x1, y0, y1):
        prism(mb, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], z0, z1, col, side)
    for s in (-1, 1):
        lo, hi = sorted((s * r0, s * r1))
        if notch == "y":
            bar(-r1, -nw, lo, hi)
            bar(nw, r1, lo, hi)
        else:
            bar(-r1, r1, lo, hi)
        if notch == "x":
            bar(lo, hi, -r0, -nw)
            bar(lo, hi, nw, r0)
        else:
            bar(lo, hi, -r0, r0)


def cell_cross(mb):
    """Relief: a stepped cross in a frame, a jade square at its heart."""
    low = 0.94
    body(mb, low, PIT)
    side = STONE_DD[1]
    ring(mb, 3.25, 4.0, low, 1.0, STONE[0], side)
    ring(mb, 0.7, 1.9, low, 1.0, STONE_L[0], side)
    for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        if sx:
            a, b = sorted((sx * 1.9, sx * 2.9))
            prism(mb, [(a, -0.95), (b, -0.95), (b, 0.95), (a, 0.95)], low, 1.0, STONE_L[0], side)
        else:
            a, b = sorted((sy * 1.9, sy * 2.9))
            prism(mb, [(-0.95, a), (0.95, a), (0.95, b), (-0.95, b)], low, 1.0, STONE_L[0], side)
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * 2.5, sy * 2.5
            prism(mb, [(cx - 0.42, cy - 0.42), (cx + 0.42, cy - 0.42), (cx + 0.42, cy + 0.42), (cx - 0.42, cy + 0.42)], low, 1.0,
                  STONE[2], side)
    mb.face([(-0.7, -0.7, 0.97), (0.7, -0.7, 0.97), (0.7, 0.7, 0.97), (-0.7, 0.7, 0.97)], JADE, hint=(0, 0, 1))


def cell_rings(mb):
    """Relief: square bands one inside another, each open on other sides, an ochre boss in the middle."""
    low = 0.94
    body(mb, low, PIT)
    side = STONE_DD[1]
    ring(mb, 3.25, 4.0, low, 1.0, STONE[3], side)
    ring(mb, 2.2, 2.85, low, 1.0, STONE_L[1], side, notch="y")
    ring(mb, 1.15, 1.8, low, 1.0, STONE[1], side, notch="x")
    prism(mb, [(-0.55, -0.55), (0.55, -0.55), (0.55, 0.55), (-0.55, 0.55)], low, 1.0, OCHRE, OCHRE_D)


# RUBBLE 2.2 x 1.55 x 0.42: broken blocks lying on a cell (no bottoms)
def rubble(mb):
    r = random.Random(77)
    spots = [(-0.75, -0.3), (-0.2, 0.35), (0.35, -0.25), (0.8, 0.3), (-0.55, 0.45), (0.1, -0.55), (0.6, -0.05)]
    for i, (cx, cy) in enumerate(spots):
        w = r.uniform(0.2, 0.36)
        d = r.uniform(0.15, 0.26)
        h = 0.42 if i == 2 else r.uniform(0.14, 0.34)
        a = r.uniform(0, math.pi)
        ca, sa = math.cos(a), math.sin(a)
        pts = [(cx + ca * u - sa * v, cy + sa * u + ca * v) for u, v in ((-w, -d), (w, -d), (w, d), (-w, d))]
        prism(mb, pts, 0.0, h, r.choice(MOSS) if i in (1, 5) else r.choice(STONE + STONE_L), STONE_D[i % 2])


# TUFT 1.6 x 1.6 x 0.37: a low fern on a cell
def tuft(mb):
    r = random.Random(53)
    n = 9
    for i in range(n):
        a = 2 * math.pi * (i + r.uniform(-0.25, 0.25)) / n
        c, s = math.cos(a), math.sin(a)
        reach = r.uniform(0.7, 0.85)
        top = r.uniform(0.28, 0.38)
        col = LEAF[i % len(LEAF)]
        F.beam(mb, (0, 0, 0.03), (c * reach * 0.5, s * reach * 0.5, top), 0.2, col, h=0.03)
        F.beam(mb, (c * reach * 0.5, s * reach * 0.5, top), (c * reach, s * reach, 0.06), 0.15, col, h=0.03)


# PIER 7.5 x 7.5 x 70 with its vines (the cap is 6 x 6): what the columns and guardians round the court stand on; its top is the court's level
def pier(mb):
    r = random.Random(11)
    courses(mb, r, 0.0, 0.0, 2.6, 0.0, 64.0, 3.0, 4.4)
    F.b2(mb, -2.8, 2.8, -2.8, 2.8, 64.0, 66.4, STONE_L[1], skip=("+z",))
    F.b2(mb, -3.0, 3.0, -3.0, 3.0, 66.4, 68.6, STONE[0], top=STONE_D[0])
    F.b2(mb, -2.7, 2.7, -2.7, 2.7, 68.6, 70.0, STONE_L[0], top=MOSS[2], skip=("-z",))
    for n, t in F.SIDES:
        for k in (-2, -1, 0, 1, 2):
            c = (n[0] * 3.0 + t[0] * k * 1.1, n[1] * 3.0 + t[1] * k * 1.1)
            lo = 67.0 + (0.5 if k % 2 else 0.0)
            F.bs(mb, c[0] - abs(t[0]) * 0.34, c[0] + abs(t[0]) * 0.34 + n[0] * 0.12, c[1] - abs(t[1]) * 0.34,
                 c[1] + abs(t[1]) * 0.34 + n[1] * 0.12, lo, lo + 0.75, OCHRE if k % 2 else STONE_L[2])
        for k in range(2):
            along = r.uniform(-2.1, 2.1)
            strand(mb, r, n[0] * 3.0 + t[0] * along, n[1] * 3.0 + t[1] * along, 68.4, r.uniform(7.0, 19.0), n, 1.3)


# COLUMN 3.7 x 3.7 x 14.25 whole, 3.2 x 3.3 x 8.2 broken (vines counted)
def column(mb, broken):
    r = random.Random(5 if broken else 4)
    n = 10
    F.b2(mb, -1.6, 1.6, -1.6, 1.6, 0.0, 0.7, STONE_D[0], top=STONE_L[1])
    F.cyl(mb, 0, 0, 0.7, 1.15, 1.45, 1.28, n, STONE_L[0], bottom=False)
    z = 1.15
    drums = 3 if broken else 6
    rad = 1.18
    for d in range(drums):
        F.cyl(mb, 0, 0, z, z + 1.78, rad, rad - 0.02, n, STONE[(d + (1 if broken else 0)) % len(STONE)], rot=d * 0.2, bottom=False)
        F.cyl(mb, 0, 0, z + 1.78, z + 1.9, rad - 0.1, rad - 0.1, n, SEAM, rot=d * 0.2, bottom=False)
        if d == 1:
            F.cyl(mb, 0, 0, z + 0.5, z + 1.2, rad + 0.05, rad + 0.05, n, OCHRE_D, top=STONE_L[1], rot=d * 0.2, bcol=STONE_D[1])
        z += 1.9
        rad -= 0.02
    if broken:
        ringp = [(rad * math.cos(2 * math.pi * i / n), rad * math.sin(2 * math.pi * i / n)) for i in range(n)]
        tops = [z + r.uniform(0.25, 1.35) for _ in range(n)]
        tops[3] = z + 1.35
        for i in range(n):
            j = (i + 1) % n
            mb.face([(ringp[i][0], ringp[i][1], z), (ringp[j][0], ringp[j][1], z), (ringp[j][0], ringp[j][1], tops[j]),
                     (ringp[i][0], ringp[i][1], tops[i])], STONE[2], away=(0, 0, z))
            mb.face([(ringp[i][0], ringp[i][1], tops[i]), (ringp[j][0], ringp[j][1], tops[j]), (0.1, -0.15, z + 0.45)],
                    MOSS[i % 4] if i % 3 == 0 else STONE_L[i % 3], hint=(0, 0, 1))
        strand(mb, r, 0.0, 1.2, z + 0.2, 4.5, (0, 1), 0.9)
    else:
        F.cyl(mb, 0, 0, z, z + 0.9, 1.12, 1.5, n, STONE_L[0], bottom=False)
        F.b2(mb, -1.6, 1.6, -1.6, 1.6, z + 0.9, z + 1.7, STONE[0], top=MOSS[1])
        strand(mb, r, 1.6, 0.4, z + 1.5, 6.0, (1, 0), 0.9)
        strand(mb, r, -0.5, -1.6, z + 1.5, 3.5, (0, -1), 0.9)


# STATUE 6 x 5 x 13, front +Y: a seated guardian; its eye sockets are at (+-0.8, 1.23, 9.8), lit from code
def statue(mb):
    S = STONE
    r = random.Random(9)
    F.b2(mb, -3.0, 3.0, -2.5, 2.5, 0.0, 1.0, STONE_D[0], top=STONE_L[1])
    F.b2(mb, -2.7, 2.7, -2.2, 2.2, 1.0, 1.7, S[0], top=MOSS[0], skip=("-z",))
    F.b2(mb, -2.5, 2.5, -1.5, 1.9, 1.7, 3.5, S[1], skip=("-z",))
    F.b2(mb, -1.8, 1.8, -1.3, 0.9, 3.5, 7.9, S[0], skip=("-z",))
    F.b2(mb, -1.88, 1.88, -1.38, 0.98, 4.3, 4.9, OCHRE_D)
    F.b2(mb, -1.0, 1.0, 0.9, 1.1, 5.7, 7.3, OCHRE, skip=("-y",))
    F.b2(mb, -0.35, 0.35, 1.1, 1.2, 6.15, 6.85, JADE, skip=("-y",))
    for s in (-1, 1):
        F.bs(mb, s * 1.2, s * 2.6, 1.9, 2.25, 1.7, 3.1, S[2], skip=("-z", "-y"))
        F.bs(mb, s * 1.8, s * 2.6, -0.9, 0.6, 4.5, 7.7, S[3])
        F.bs(mb, s * 1.75, s * 2.55, 0.6, 2.0, 3.5, 4.5, S[3], skip=("-z",))
        F.bs(mb, s * 1.7, s * 2.6, 2.0, 2.3, 3.5, 4.3, S[1], skip=("-z", "-y"))
        F.bs(mb, s * 1.8, s * 2.75, -1.0, 0.7, 7.7, 8.3, STONE_L[0], top=MOSS[3])
        F.bs(mb, s * 0.45, s * 1.15, 1.2, 1.26, 9.55, 10.05, EYE, skip=("-y",))
        F.bs(mb, s * 0.45, s * 0.7, 1.75, 1.85, 8.4, 8.85, STONE_L[2], skip=("-y",))
        F.bs(mb, s * 1.5, s * 2.1, -0.5, 0.5, 8.7, 9.9, OCHRE_D)
        F.bs(mb, s * 1.6, s * 2.0, 0.5, 0.6, 8.9, 9.7, JADE, skip=("-y",))
    F.b2(mb, -1.0, 1.0, -0.8, 0.6, 7.9, 8.3, STONE_D[1], skip=("-z", "+z"))
    F.b2(mb, -1.5, 1.5, -1.2, 1.2, 8.3, 10.7, S[1], skip=("-z",))
    F.b2(mb, -1.55, 1.55, 1.2, 1.5, 10.1, 10.5, S[2], skip=("-y",))
    F.b2(mb, -0.9, 0.9, 1.2, 1.75, 8.4, 9.45, S[0], skip=("-y",))
    F.b2(mb, -0.35, 0.35, 1.75, 1.9, 9.0, 9.45, STONE_D[0], skip=("-y",))
    F.b2(mb, -2.0, 2.0, -1.0, 1.3, 10.7, 11.5, STONE_L[1])
    F.b2(mb, -1.5, 1.5, -0.8, 1.0, 11.5, 12.3, S[3], top=MOSS[1], skip=("-z",))
    F.b2(mb, -0.9, 0.9, -0.6, 0.8, 12.3, 13.0, STONE_L[0], skip=("-z",))
    F.b2(mb, -0.3, 0.3, 1.3, 1.42, 10.85, 11.35, GOLD, skip=("-y",))
    # vines stay inside the plinth's outline: the eyes are placed by the box
    strand(mb, r, -2.0, 0.72, 7.9, 3.4, (0, 1), 0.8)
    strand(mb, r, 1.9, -1.02, 8.2, 4.4, (0, -1), 0.8)
    strand(mb, r, 0.6, -1.22, 10.6, 5.0, (0, -1), 0.8)


# PYRAMID 141.6 x 111.6 x 100, front +Y: three tiers stand in the gorge, the third's top (z 45) is the court's level,
# a stair climbs the three above it to the shrine
TIERS = [(0, 15, 70, 55), (15, 30, 62, 49), (30, 45, 54, 43), (45, 56, 44, 33), (56, 67, 37, 27), (67, 78, 30, 21)]


def pyramid(mb):
    r = random.Random(21)
    lip = 1.6
    for i, (z0, z1, hx, hy) in enumerate(TIERS):
        top = MOSS[i % 4] if i in (0, 1, 4) else STONE_L[i % 3]
        F.b2(mb, -hx, hx, -hy, hy, z0, z1 - lip, STONE[i % len(STONE)], skip=("-z", "+z") if i else ("+z",))
        F.b2(mb, -hx - 0.8, hx + 0.8, -hy - 0.8, hy + 0.8, z1 - lip, z1, STONE_L[(i + 1) % 3], top=top)
        za = z0 + (z1 - lip - z0) * 0.22
        zb = z0 + (z1 - lip - z0) * 0.8
        nx = int(hx / 7)
        for k in range(nx):
            x = -hx + 2 * hx * (k + 0.5) / nx
            for s in (-1, 1):
                if s > 0 and i >= 3 and abs(x) < 13.5:
                    continue
                F.bs(mb, x - 1.7, x + 1.7, s * hy, s * (hy + 0.25), za, zb, PIT, skip=("-y" if s > 0 else "+y",))
        ny = int(hy / 7)
        for k in range(ny):
            y = -hy + 2 * hy * (k + 0.5) / ny
            for s in (-1, 1):
                F.bs(mb, s * hx, s * (hx + 0.25), y - 1.7, y + 1.7, za, zb, PIT, skip=("-x" if s > 0 else "+x",))

    steps = 22
    rise = 33.0 / steps
    run = 0.78
    for s in range(steps):
        # the last tread a hair over the platform it meets
        top = 45.0 + rise * (s + 1) + (0.03 if s == steps - 1 else 0.0)
        F.b2(mb, -8.0, 8.0, 20.5, 21.0 + run * (steps - s), 45.0 + rise * s, top, STONE_L[s % 2], skip=("-z", "-y"))
    for c in range(6):
        za = 45.0 + 5.5 * c + (1.2 if c else 0.0)
        zb = 45.0 + 5.5 * (c + 1) + 1.2
        yf = 21.0 + run * steps * (1 - c / 6.0) + 0.7
        for s in (-1, 1):
            F.bs(mb, s * 8.0, s * 10.4, 20.5, yf, za, zb, STONE[(c + 1) % len(STONE)], top=STONE_L[2], skip=("-z", "-y"))

    # shrine
    F.b2(mb, -16, 16, -10, 10, 78, 91, STONE[1], skip=("-z", "+z"))
    F.b2(mb, -3.6, 3.6, 10, 10.3, 78, 87.5, EYE, skip=("-y", "-z"))
    for s in (-1, 1):
        F.bs(mb, s * 3.6, s * 5.0, 10, 10.6, 78, 88.6, STONE_L[0], skip=("-y", "-z"))
        F.bs(mb, s * 9.0, s * 11.0, 10, 10.25, 82, 87, PIT, skip=("-y",))
        F.bs(mb, s * 16, s * 16.25, -2.0, 2.0, 82, 87, PIT, skip=("-x" if s > 0 else "+x",))
    F.b2(mb, -5.6, 5.6, 10, 10.7, 87.5, 89.3, STONE_L[0], skip=("-y",))
    F.b2(mb, -16.4, 16.4, -10.4, 10.4, 91, 93, STONE_L[1])
    for k in range(13):
        x = -15.0 + 2.5 * k
        F.b2(mb, x - 0.7, x + 0.7, 10.4, 10.55, 91.4, 92.6, OCHRE if k % 2 else OCHRE_D, skip=("-y",))
    F.b2(mb, -17.5, 17.5, -11.5, 11.5, 93, 94.6, STONE_D[0], top=MOSS[2])
    F.b2(mb, -11, 11, -3, 3, 94.6, 97.6, STONE[0], skip=("-z",))
    F.b2(mb, -7, 7, -2.4, 2.4, 97.6, 99.2, STONE_L[2], skip=("-z",))
    F.b2(mb, -3, 3, -2, 2, 99.2, 100, GOLD, skip=("-z",))

    for i in (2, 3, 4, 5):
        z0, z1, hx, hy = TIERS[i]
        for k in range(5 if i > 2 else 8):
            x = r.uniform(-hx + 3, hx - 3)
            if i >= 3 and abs(x) < 12:
                continue
            strand(mb, r, x, hy + 0.8, z1 - lip, r.uniform(4.0, 9.5), (0, 1), 1.5)
        for s in (-1, 1):
            for k in range(3):
                strand(mb, r, s * (hx + 0.8), r.uniform(-hy + 3, hy - 3), z1 - lip, r.uniform(4.0, 9.5), (s, 0), 1.5)
    bushes = [(-48, 37, 45), (47, 36, 45), (-39, 29, 56), (40, 28, 56), (-33, -8, 67), (33, 6, 67), (-24, 15, 78), (25, -14, 78),
              (-57, 44, 30), (58, 45, 30), (-20, 39, 45), (21, 39, 45)]
    for k, (x, y, z) in enumerate(bushes):
        rr = r.uniform(2.6, 4.2)
        blob(mb, x, y, z + rr * 0.55, rr * 1.2, rr, rr * 0.8, BUSH, 40 + k, sub=1)


# CLIFF 160 x 45 x 166, front +Y: a gorge side with jungle on top; the court's level is z 110. falls: a waterfall down its middle
def cliff(mb, seed, falls, key):
    r = random.Random(seed)
    NX, NZ = 24, 16
    W, H = 80.0, 150.0
    back = -25.0
    row = [r.uniform(-2.2, 2.2) for _ in range(NZ + 1)]

    def at(i, k):
        x = -W + 2 * W * i / NX
        z = H * k / NZ
        n = noise.noise(Vector((x * 0.017 + seed * 3.3, z * 0.021, seed * 0.7)))
        n2 = noise.noise(Vector((x * 0.06, z * 0.055 + seed, 4.2)))
        y = 3.0 + (1 - z / H) * 13.0 + n * 8.0 + n2 * 2.5 + row[k]
        if falls and abs(x) < 15:
            y -= 7.0 * (1 - abs(x) / 15.0) ** 0.6
        return (x, y, z)

    for i in range(NX):
        for k in range(NZ):
            zc = (k + 0.5) / NZ
            m = noise.noise(Vector((i * 0.45 + seed, k * 0.5, 7.7)))
            bend = noise.noise(Vector((i * 0.22, k * 0.3 + seed, 1.9)))
            if falls and i in (NX // 2 - 1, NX // 2):
                col = ROCK_WET
            elif m > 0.5 - zc * 0.4:
                col = MOSS[(i + k) % 4] if m < 0.42 else MOSS_D
            else:
                # beds of rock, bent a little along the face
                col = ROCK[int(k * 0.8 + bend * 2.2 + 8) % len(ROCK)]
            mb.face([at(i, k), at(i + 1, k), at(i + 1, k + 1), at(i, k + 1)], col, hint=(0, 1, 0))
        a, b = at(i, NZ), at(i + 1, NZ)
        mb.face([a, b, (b[0], back, H), (a[0], back, H)], MOSS_D if i % 2 else LEAF_D, hint=(0, 0, 1))
    for k in range(NZ):
        for i, hx in ((0, -1), (NX, 1)):
            a, b = at(i, k), at(i, k + 1)
            mb.face([a, b, (b[0], back, b[2]), (a[0], back, a[2])], ROCK[(k + 3) % len(ROCK)], hint=(hx, 0, 0))

    if falls:
        mid = NX // 2
        xs = [-6.0, -3.6, -1.2, 1.2, 3.6, 6.0]
        yw = [max(at(mid - 1, k)[1], at(mid, k)[1], at(mid + 1, k)[1]) + 0.9 for k in range(NZ + 1)]
        yw[NZ] += 1.6   # the lip throws it clear
        for k in range(NZ):
            z0, z1 = H * k / NZ, H * (k + 1) / NZ + (0.4 if k == NZ - 1 else 0.0)
            for s in range(5):
                col = FOAM if (s * 3 + k * 2) % 7 == 0 else WATER[(s + k) % len(WATER)]
                bulge = 0.5 if s in (1, 3) else (0.8 if s == 2 else 0.0)
                mb.face([(xs[s], yw[k] + bulge, z0), (xs[s + 1], yw[k] + bulge, z0), (xs[s + 1], yw[k + 1] + bulge, z1),
                         (xs[s], yw[k + 1] + bulge, z1)], col, hint=(0, 1, 0))
            for sx, x in ((-1, xs[0]), (1, xs[-1])):
                mb.face([(x, yw[k], z0), (x, yw[k + 1], z1), (x, yw[k + 1] - 2.5, z1), (x, yw[k] - 2.5, z0)], WATER[0], hint=(sx, 0, 0))
        mb.face([(-6.0, yw[NZ] + 0.8, H + 0.4), (6.0, yw[NZ] + 0.8, H + 0.4), (6.0, back, H + 0.4), (-6.0, back, H + 0.4)], WATER[1],
                hint=(0, 0, 1))
        NOTES[key] = {"water_y": [round(v + 0.8, 3) for v in yw], "water_half_width": 6.0, "rows": NZ, "height": H}

    canopy = 13
    for j in range(canopy):
        x = -63 + 126 * (j + 0.5) / canopy + r.uniform(-3, 3)
        if falls and abs(x) < 14:
            continue
        rx, ry, rz = r.uniform(9, 13), r.uniform(7, 9.5), r.uniform(7, 10.5)
        blob(mb, max(-63, min(63, x)), r.uniform(-12, 3), H + 5.5, rx, ry, rz, BUSH, seed * 10 + j)
    for j in range(9):
        i = r.randrange(1, NX)
        if falls and abs(i - NX // 2) < 2:
            continue
        p = at(i, NZ)
        strand(mb, r, p[0], p[1] + 0.4, H - 0.5, r.uniform(16, 42), (0, 1), 3.2)


# GATE 30.2 x 6.2 x 90, front +Y (both faces alike): two piers out of the gorge and a lintel; the court's level is z 62
def gate(mb):
    r = random.Random(31)
    for s in (-1, 1):
        courses(mb, r, s * 12.0, 0.0, 2.3, 0.0, 74.5, 4.0, 5.5)
        F.bs(mb, s * 9.3, s * 14.8, -2.5, 2.5, 74.5, 78.0, STONE_L[1], top=STONE_D[0])
        strand(mb, r, s * 14.3, 0.6, 74.0, r.uniform(8, 15), (s, 0), 1.4)
        strand(mb, r, s * 12.5, 2.3, 74.0, r.uniform(6, 12), (0, 1), 1.4)
        strand(mb, r, s * 11.4, -2.3, 74.0, r.uniform(6, 12), (0, -1), 1.4)
    F.b2(mb, -15, 15, -2.35, 2.35, 78, 83, STONE[0], skip=())
    for k in range(12):
        x = -13.75 + 2.5 * k
        for s in (-1, 1):
            lo = 79.0 + (0.9 if k % 2 else 0.0)
            F.bs(mb, x - 0.85, x + 0.85, s * 2.35, s * 2.5, lo, lo + 2.0, OCHRE if k % 2 else STONE_L[2], skip=("-y" if s > 0 else "+y",))
    F.b2(mb, -11, 11, -2.1, 2.1, 83, 86.5, STONE[2], top=MOSS[0], skip=("-z",))
    F.b2(mb, -6, 6, -1.9, 1.9, 86.5, 89, STONE_L[0], skip=("-z",))
    F.b2(mb, -2.2, 2.2, -1.7, 1.7, 89, 90, GOLD, skip=("-z",))
    for k in range(9):
        x = -8.0 + 2.0 * k + r.uniform(-0.5, 0.5)
        s = 1 if k % 2 else -1
        strand(mb, r, x, s * 1.4, 78.0, r.uniform(3.5, 10.5), (0, s), 1.5)


# VINES 12 x 0.8 x 13.8, front +Y: a curtain hanging from a ledge
def vines(mb):
    r = random.Random(63)
    F.beam(mb, (-6.0, 0.1, 13.85), (6.0, 0.1, 13.85), 0.3, LEAF_D)
    for k in range(10):
        x = -5.3 + 10.6 * k / 9 + r.uniform(-0.3, 0.3)
        length = 13.5 if k == 4 else r.uniform(5.0, 12.5)
        strand(mb, r, x, 0.15, 13.8, length, (0, 1), 1.0)


# CLOUD 60 x 35 x 8.6: mist lying in the gorge
def cloud(mb):
    r = random.Random(88)
    spots = [(-18, -4, 11, 9), (-4, 5, 14, 11), (11, -3, 13, 10), (22, 6, 8, 7), (-25, 8, 6, 6), (2, -10, 9, 7), (-12, 12, 7, 6)]
    for k, (x, y, rx, ry) in enumerate(spots):
        blob(mb, x, y, 4.2 + r.uniform(-0.6, 0.6), rx, ry, 3.6, CLOUD, 70 + k)


PARTS = [
    ("SpleefTempleCell", cell, (8, 8, 1)),
    ("SpleefTempleCellMoss", cell_moss, (8, 8, 1)),
    ("SpleefTempleCellCross", cell_cross, (8, 8, 1)),
    ("SpleefTempleCellRings", cell_rings, (8, 8, 1)),
    ("SpleefTempleRubble", rubble, (2.2, 1.55, 0.42)),
    ("SpleefTempleTuft", tuft, (1.6, 1.6, 0.37)),
    ("SpleefTemplePier", pier, (7.5, 7.5, 70)),
    ("SpleefTempleColumn", lambda mb: column(mb, False), (3.7, 3.7, 14.25)),
    ("SpleefTempleColumnBroken", lambda mb: column(mb, True), (3.2, 3.3, 8.2)),
    ("SpleefTempleStatue", statue, (6, 5, 13)),
    ("SpleefTemplePyramid", pyramid, (141.6, 111.6, 100)),
    ("SpleefTempleCliff", lambda mb: cliff(mb, 3, False, "SpleefTempleCliff"), (160, 45, 166)),
    ("SpleefTempleCliffFalls", lambda mb: cliff(mb, 8, True, "SpleefTempleCliffFalls"), (160, 45, 166)),
    ("SpleefTempleGate", gate, (30.2, 6.2, 90)),
    ("SpleefTempleVines", vines, (12, 0.8, 13.8)),
    ("SpleefTempleCloud", cloud, (60, 35, 8.6)),
]
TRI_MAX = {"SpleefTempleCell": 400, "SpleefTempleCellMoss": 400, "SpleefTempleCellCross": 400, "SpleefTempleCellRings": 400,
           "SpleefTempleRubble": 120, "SpleefTempleTuft": 300, "SpleefTemplePier": 2500, "SpleefTempleColumn": 900,
           "SpleefTempleColumnBroken": 700, "SpleefTempleStatue": 900, "SpleefTemplePyramid": 9000, "SpleefTempleCliff": 6000,
           "SpleefTempleCliffFalls": 6000, "SpleefTempleGate": 4000, "SpleefTempleVines": 2500, "SpleefTempleCloud": 700}


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        e = {"key": key, "dims": list(dims), "raw": [round(v, 3) for v in raw], "raw_centre": [round(v, 3) for v in rc],
             "dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)],
             "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok}
        if key in FLOOR_Z:
            # the court's level as a share of the fitted box, from its bottom
            e["floor_level"] = round((FLOOR_Z[key] - (rc[2] - raw[2] / 2)) / raw[2], 4)
        if key in NOTES:
            n = NOTES[key]
            # the water's face along the fitted box's depth (-0.5 back .. 0.5 front), bottom row to top
            e["water_depth"] = [round((y - rc[1]) / raw[1], 4) for y in n["water_y"]]
            e["water_half_width"] = round(n["water_half_width"] / raw[0], 4)
            e["water_top"] = round((n["height"] - (rc[2] - raw[2] / 2)) / raw[2], 4)
        rep.append(e)
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump({"parts": rep}, fh, indent=1)
    for e in rep:
        print("TEMPLE_PART", e["key"], e["raw"], e["dev_pct"], e["tris"], e["tris_ok"], e["uv_in_cells"],
              {k: e[k] for k in ("floor_level", "water_depth", "water_half_width", "water_top") if k in e})


if __name__ == "__main__":
    main()
