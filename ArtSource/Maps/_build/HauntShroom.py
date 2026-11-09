# -*- coding: utf-8 -*-
# HauntShroom.py - GECE AVI: "Dev Mantar Ormani" (parts for the code-built arena, HauntShroomArena.cs).
# A fantasy forest at night: giant glowing mushrooms, twisty trails between thickets, two cap plateaus on spiral ramps.
#
# Run:  blender -b --factory-startup --python ArtSource/Maps/_build/HauntShroom.py
# Out:  Assets/_Game/Art/Resources/Party/HauntShroom<Part>.fbx, ArtSource/Maps/HauntShroom.blend,
#       ArtSource/Maps/_build/HauntShroom_report.json
#
# Conventions: dims = (X, Y, Z) in Blender = (Unity x, z, height). In Unity (ArenaKit.Dress) Blender +Y is the shape's
# local +Z and +X its +X, so a top view of the part is the same in both, angles included.
# Trails and thickets come from the LAYOUT block of HauntShroomLayout.cs. The ramp's numbers must match the collider
# built in HauntShroomArena.Ramp (radii, turns, RampRise).
# *Glow parts hold only what shines; in code they get a glowing material. Each has tiny anchor triangles at its box's
# corners, so it fits the same box as the part it belongs to.
import bpy, math, os, sys, json, random, re

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "HauntShroom.blend")
OUT_REPORT = os.path.join(HERE, "HauntShroom_report.json")
LAYOUT = os.path.join(BASE, "Assets", "_Game", "Scripts", "Runtime", "Modes", "Party", "HauntShroomLayout.cs")

# Palette cells.
MOSS = ["#2F3A27", "#35402F", "#3F4D33"]
MOSS_V = ["#40335A", "#24204F"]
TRAIL = ["#403326", "#4A3A2C"]
TRAIL_EDGE = "#3A2E22"
BARK = ["#38261A", "#2A231F", "#45331F", "#221E19"]
BARK_L = "#5A4332"
STEM = ["#CFC8B6", "#D9C79E", "#B5A784"]
STEM_D = "#8D8770"
GILL = "#F3E3A0"
VIOLET = ["#5A4A7A", "#7A4FC9", "#9A7FD6"]
TEAL = ["#2F4468", "#4AA58E", "#58A6B8"]
PINK = ["#6E2330", "#D64C6B", "#E0C2FF"]
MOUND = ["#2F4A2B", "#3B5A35", "#2E5C29", "#4C5A3A"]
DECK = ["#4B3524", "#5A4332", "#45331F"]
RAIL = "#6B4A2E"
PUFF = ["#9DB08A", "#B5DFB5", "#CDB7E6"]
GLOW = "#22E6FF"
WHITE = "#D2FCFF"
ANCHOR = 0.02


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def anchors(mb, x, y, z0, z1, col=GLOW):
    """Tiny triangles at the box's opposite corners: the part's bounds become this box exactly."""
    a = ANCHOR
    mb.face([(-x, -y, z0), (-x + a, -y, z0), (-x, -y + a, z0)], col, hint=(0, 0, 1))
    mb.face([(x, y, z1), (x - a, y, z1), (x, y - a, z1)], col, hint=(0, 0, 1))


def disc(mb, r, z, n, col, hint=1, cx=0.0, cy=0.0, rot=0.0):
    pts = [(cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n), z) for i in range(n)]
    mb.face(pts, col, hint=(0, 0, hint))


def octa(mb, x, y, z, r, col, h=None):
    """A small diamond (a bead of light)."""
    h = h or r
    c = (x, y, z)
    ring = [(x + r, y, z), (x, y + r, z), (x - r, y, z), (x, y - r, z)]
    for i in range(4):
        a, b = ring[i], ring[(i + 1) % 4]
        mb.face([a, b, (x, y, z + h)], col, away=c)
        mb.face([a, b, (x, y, z - h)], col, away=c)


# ================================================================ layout (from the C#)
def read_layout():
    txt = open(LAYOUT, encoding="utf-8").read()
    blk = txt.split("// LAYOUT-BEGIN")[1].split("// LAYOUT-END")[0]
    roads = [[float(v) for v in m.split(",") if v.strip()] for m in re.findall(r"new float\[\] \{([^}]*)\}", blk)]
    closed_n = int(re.search(r"ClosedRoads = (\d+)", blk).group(1))
    d = [float(v) for v in re.search(r"Clearings =\s*\{([^}]*)\}", blk).group(1).replace("\n", " ").split(",") if v.strip()]
    discs = [tuple(d[i:i + 3]) for i in range(0, len(d), 3)]
    consts = {k: float(re.search(k + r" = ([\d.]+)f", txt).group(1)) for k in ("Half", "RoadHalf", "BlockPitch", "BlockRadius", "BlockClear")}

    def rnd(p, closed):
        r = []
        n = len(p) if closed else len(p) - 1
        if not closed:
            r.append(p[0])
        for i in range(n):
            a, b = p[i], p[(i + 1) % len(p)]
            r.append((a[0] + (b[0] - a[0]) * .25, a[1] + (b[1] - a[1]) * .25))
            r.append((a[0] + (b[0] - a[0]) * .75, a[1] + (b[1] - a[1]) * .75))
        if not closed:
            r.append(p[-1])
        return r
    lines = []
    for i, raw in enumerate(roads):
        p = [(raw[k], raw[k + 1]) for k in range(0, len(raw), 2)]
        c = i < closed_n
        p = rnd(rnd(p, c), c)
        if c:
            p.append(p[0])
        lines.append(p)
    return lines, discs, consts


LINES, DISCS, C = read_layout()


def seg(px, pz, a, b):
    ax, az = a
    bx, bz = b
    dx, dz = bx - ax, bz - az
    L = dx * dx + dz * dz
    t = 0 if L < 1e-9 else max(0, min(1, ((px - ax) * dx + (pz - az) * dz) / L))
    return math.hypot(px - ax - dx * t, pz - az - dz * t)


def open_dist(x, z):
    b = 1e9
    for l in LINES:
        for i in range(len(l) - 1):
            b = min(b, seg(x, z, l[i], l[i + 1]) - C["RoadHalf"])
    for c in DISCS:
        b = min(b, math.hypot(x - c[0], z - c[1]) - c[2])
    return b


# The same cells as HauntShroomArena.Thicket.
CELL_N = int((C["Half"] - C["BlockPitch"]) // C["BlockPitch"])
CELLS = {}
for _ix in range(-CELL_N, CELL_N + 1):
    for _iz in range(-CELL_N, CELL_N + 1):
        CELLS[(_ix, _iz)] = open_dist(_ix * C["BlockPitch"], _iz * C["BlockPitch"]) > C["BlockClear"]


def is_border(k):
    return CELLS[k] and any(not CELLS.get((k[0] + a, k[1] + b), True) for a in (-1, 0, 1) for b in (-1, 0, 1))


# ================================================================ the ground
def floor(mb):
    r = J(11)
    cell, n = 4.0, 61
    half = cell * n / 2
    vx = {}
    for i in range(n + 1):
        for j in range(n + 1):
            x, y = -half + i * cell, -half + j * cell
            if 0 < i < n and 0 < j < n:
                x += r(-1.1, 1.1)
                y += r(-1.1, 1.1)
            vx[(i, j)] = (x, y)
    for i in range(n):
        for j in range(n):
            q = [vx[(i, j)], vx[(i + 1, j)], vx[(i + 1, j + 1)], vx[(i, j + 1)]]
            cx, cy = sum(p[0] for p in q) / 4, sum(p[1] for p in q) / 4
            d = open_dist(cx, cy)
            if d <= -1.2:
                col = TRAIL[int(r(0, 2))]
            elif d <= 0.8:
                col = TRAIL_EDGE
            else:
                v = math.sin(cx * 0.09 + 1.3) * math.cos(cy * 0.075 - 0.6) + r(-0.25, 0.25)
                col = MOSS_V[int(r(0, 2))] if v > 0.55 else MOSS[int(r(0, 3))]
            mb.face([(p[0], p[1], 0) for p in q], col, hint=(0, 0, 1))
    for s in (-1, 1):
        mb.face([(s * half, -half, -1), (s * half, half, -1), (s * half, half, 0), (s * half, -half, 0)], BARK[3], hint=(s, 0, 0))
        mb.face([(-half, s * half, -1), (half, s * half, -1), (half, s * half, 0), (-half, s * half, 0)], BARK[3], hint=(0, s, 0))


def wall(mb):
    """Gnarled root wall, 20 m along Y. No end caps: pieces meet at exactly 20 m."""
    r = J(21)
    n = 10
    ys = [-10 + i * 2.0 for i in range(n + 1)]
    offs = [0.6 if i % 2 == 0 else 0.42 for i in range(n + 1)]
    tops = [5.0 if i % 2 == 0 else r(4.1, 4.7) for i in range(n + 1)]
    tops[0] = tops[n] = 4.6
    offs[0] = offs[n] = 0.5
    tops[4] = 5.0
    for i in range(n):
        for s in (-1, 1):
            a = (s * offs[i], ys[i])
            b = (s * offs[i + 1], ys[i + 1])
            mb.face([(a[0], a[1], 0), (b[0], b[1], 0), (b[0], b[1], tops[i + 1]), (a[0], a[1], tops[i])], BARK[i % 3], hint=(s, 0, 0))
        mb.face([(-offs[i], ys[i], tops[i]), (offs[i], ys[i], tops[i]), (offs[i + 1], ys[i + 1], tops[i + 1]), (-offs[i + 1], ys[i + 1], tops[i + 1])],
                MOUND[i % 4], hint=(0, 0, 1))
    # Shelf fungus on both faces, standing clear of them.
    for k in range(10):
        s = 1 if k % 2 == 0 else -1
        y = -8 + k * 1.75
        z = r(1.0, 3.6)
        x0 = s * 0.3
        x1 = s * 0.6
        col = VIOLET[k % 3]
        mb.face([(x0, y - 0.55, z), (x1, y - 0.3, z + 0.1), (x1, y + 0.3, z + 0.1), (x0, y + 0.55, z)], col, hint=(0, 0, 1))
        mb.face([(x0, y - 0.55, z - 0.12), (x1, y - 0.3, z + 0.02), (x1, y + 0.3, z + 0.02), (x0, y + 0.55, z - 0.12)], STEM_D, hint=(0, 0, -1))


# ================================================================ the mushrooms
GIANT_CAP_TOP = 14.0


def giant(mb, cols):
    n = 24
    F.revolve(mb, [(2.75, 0), (3.0, 0.5), (2.5, 1.6), (2.05, 3.5), (1.8, 7.0), (1.95, 10.0), (2.25, 10.5)], n,
              [STEM_D, STEM[2], STEM[2], STEM[0], STEM[1], STEM[1]])
    # The ring round the stem, and the skirt under it.
    F.revolve(mb, [(1.7, 7.45), (2.75, 6.75), (2.95, 6.9), (1.7, 7.85)], n, [STEM[2], STEM[0], STEM[0]], rot=0.1)
    # The cap: gilled under, a band, a flat top a car can stand on.
    F.revolve(mb, [(2.25, 10.5), (4.9, 12.5), (5.0, 12.75), (5.0, 13.35), (4.6, 14.0), (3.5, 14.0), (2.1, 14.0)], n,
              [GILL, cols[0], cols[1], cols[1], cols[0], cols[2]])
    disc(mb, 2.1, 14.0, n, cols[0])
    # Gills: thin blades under the cap.
    for i in range(30):
        t = 2 * math.pi * i / 30 + 0.05
        c, s = math.cos(t), math.sin(t)
        F.beam(mb, (2.4 * c, 2.4 * s, 10.5), (4.75 * c, 4.75 * s, 12.28), 0.09, F.shade(GILL, 0.8), h=0.32)
    # Knobbles on the bulb.
    r = J(31)
    for i in range(7):
        t = 2 * math.pi * i / 7 + r(-0.2, 0.2)
        F.cyl(mb, 2.45 * math.cos(t), 2.45 * math.sin(t), 0.0, r(0.8, 1.5), 0.7, 0.2, 6, STEM_D, bottom=False)


def giant_violet(mb):
    giant(mb, VIOLET)


def giant_teal(mb):
    giant(mb, TEAL)


def giant_glow(mb):
    n = 24
    # A glowing skirt just under the gills.
    F.revolve(mb, [(2.7, 10.6), (4.7, 12.12)], n, [GLOW])
    # A hanging bead under every eighth of the rim, a thin ring on the flat top, veins up the stem.
    for i in range(8):
        t = 2 * math.pi * i / 8
        octa(mb, 4.7 * math.cos(t), 4.7 * math.sin(t), 12.05, 0.16, GLOW, h=0.22)
    F.revolve(mb, [(3.72, 14.02), (3.5, 14.02)], n, [GLOW])
    for i in range(6):
        t = 2 * math.pi * i / 6 + 0.2
        c, s = math.cos(t), math.sin(t)
        for (r0, z0), (r1, z1) in (((2.56, 1.6), (2.11, 3.5)), ((2.11, 3.5), (1.86, 7.0))):
            mb.face([(r0 * c - 0.09 * s, r0 * s + 0.09 * c, z0), (r0 * c + 0.09 * s, r0 * s - 0.09 * c, z0),
                     (r1 * c + 0.07 * s, r1 * s - 0.07 * c, z1), (r1 * c - 0.07 * s, r1 * s + 0.07 * c, z1)], GLOW, hint=(c, s, 0))
    anchors(mb, 5.0, 5.0, 0.0, 14.02)


def small(mb):
    n = 12
    F.revolve(mb, [(0.62, 0), (0.7, 0.2), (0.45, 0.8), (0.36, 1.8), (0.42, 2.2)], n, [STEM_D, STEM[2], STEM[0], STEM[1]])
    prof = [(0.42, 2.2), (1.3, 2.3), (1.4, 2.5), (1.2, 2.9), (0.75, 3.25), (0.2, 3.4)]
    F.revolve(mb, prof, n, [GILL, PINK[1], PINK[1], PINK[1], PINK[2]])
    disc(mb, 0.2, 3.4, n, PINK[2])
    for i in range(16):
        t = 2 * math.pi * i / 16
        F.beam(mb, (0.5 * math.cos(t), 0.5 * math.sin(t), 2.18), (1.25 * math.cos(t), 1.25 * math.sin(t), 2.25), 0.04, F.shade(GILL, 0.8), h=0.1)
    # A smaller one at its foot, leaning out of the bbox's way.
    F.cyl(mb, 0.9, 0.35, 0.0, 0.9, 0.14, 0.11, 6, STEM[0], bottom=False)
    F.cyl(mb, 0.9, 0.35, 0.8, 1.15, 0.42, 0.1, 8, PINK[1], bcol=GILL)


def small_glow(mb):
    n = 10
    F.revolve(mb, [(0.55, 2.17), (1.25, 2.2)], n, [GLOW])
    for i in range(7):
        t = 2 * math.pi * i / 7
        octa(mb, 1.05 * math.cos(t), 1.05 * math.sin(t), 2.97, 0.08, GLOW)
    octa(mb, 0, 0, 3.42, 0.09, GLOW)
    octa(mb, 0.9, 0.35, 1.2, 0.07, GLOW)
    anchors(mb, 1.4, 1.4, 0.0, 3.51)


def ball(mb, cx, cy, r, z0, n, ring, col, col2):
    """A puffball, its foot sunk in the ground, a dark crater up top."""
    prof = []
    for k in range(ring + 1):
        a = -0.45 * math.pi + (0.85 * math.pi) * k / ring
        prof.append((r * math.cos(a), z0 + r + r * math.sin(a)))
    F.revolve(mb, prof, n, [col if k < ring - 1 else col2 for k in range(ring)], cx=cx, cy=cy)
    # The crater's lip closes it: a dark disc set down inside the top ring.
    rt, zt = prof[-1]
    pts = [(cx + rt * math.cos(2 * math.pi * i / n), cy + rt * math.sin(2 * math.pi * i / n), zt) for i in range(n)]
    mb.face(pts, BARK[3], hint=(0, 0, 1))


def spore(mb):
    # Three puffballs and a spill of moss, 5 x 5 x 2.5.
    ball(mb, -0.2, 0.1, 1.28, 0.0, 10, 5, PUFF[1], PUFF[0])
    ball(mb, 1.42, -1.02, 0.95, 0.0, 9, 4, PUFF[0], PUFF[2])
    ball(mb, -1.42, 1.5, 1.0, 0.0, 9, 4, PUFF[2], PUFF[0])
    F.cyl(mb, 1.5, 1.5, 0.0, 0.55, 1.0, 0.4, 8, MOUND[0], bottom=False)
    F.cyl(mb, -1.5, -1.5, 0.0, 0.5, 1.0, 0.35, 8, MOUND[1], bottom=False)


def puff(mb):
    """A lump of spore cloud, 2 x 2 x 2: a jittered icosahedron split once. Only ever shown see-through."""
    r = J(41)
    t = (1 + 5 ** 0.5) / 2
    vs = [(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)]
    fs = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
          (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]

    def nrm(p):
        L = math.sqrt(sum(c * c for c in p))
        return tuple(c / L for c in p)
    bump = {}

    def pt(p):
        k = tuple(round(c, 4) for c in p)
        if k not in bump:
            bump[k] = r(0.84, 1.0)
        return tuple(c * bump[k] for c in p)
    tris = []
    for a, b, c in fs:
        A1, B1, C1 = nrm(vs[a]), nrm(vs[b]), nrm(vs[c])
        ab = nrm(tuple((A1[i] + B1[i]) / 2 for i in range(3)))
        bc = nrm(tuple((B1[i] + C1[i]) / 2 for i in range(3)))
        ca = nrm(tuple((C1[i] + A1[i]) / 2 for i in range(3)))
        tris += [(A1, ab, ca), (ab, B1, bc), (ca, bc, C1), (ab, bc, ca)]
    for a, b, c in tris:
        mb.face([pt(a), pt(b), pt(c)], PUFF[1], away=(0, 0, 0))
    # Extremes pin the size.
    for p in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)):
        a = 0.02
        q = (p[0], p[1], p[2])
        o = (q[1] * a + q[2] * a, q[2] * a + q[0] * a, q[0] * a + q[1] * a)
        o2 = (q[1] * a - q[2] * a, q[2] * a - q[0] * a, q[0] * a - q[1] * a)
        mb.face([q, (q[0] * 0.99 + o[0], q[1] * 0.99 + o[1], q[2] * 0.99 + o[2]), (q[0] * 0.99 + o2[0], q[1] * 0.99 + o2[1], q[2] * 0.99 + o2[2])], PUFF[1], away=(0, 0, 0))


# ================================================================ the spiral ramp (see HauntShroomArena.Ramp)
R_IN, R_OUT = 6.0, 13.4
R_LAND = 4.5            # the landing runs in under the cap's flat top
RISE = 13.95            # 5 cm under the collider's height: the cap's top (14.0) never shares a plane with the landing
LAND_DEG = 100.0
ARCH_FROM = 300.0       # over this bearing the turn stands clear of the ground: the way in passes under it
STEP = 5.0
RAIL_H = 1.25
RAMP_H = 15.6           # the part's box
COLUMNS = (302.0, 356.0)
COLUMN_R = 12.9


def rise(deg, H=RISE):
    t = max(0.0, min(1.0, deg / 360.0))
    return H * (t - 0.3 * math.sin(2 * math.pi * t) / (2 * math.pi))


def polar(r, deg):
    a = math.radians(deg)
    return (r * math.cos(a), r * math.sin(a))


def ramp(mb):
    r = J(51)
    k = 0
    steps = int(360 / STEP)
    for i in range(steps):
        d0, d1 = i * STEP, (i + 1) * STEP
        h0, h1 = rise(d0), rise(d1)
        k += 1
        # The deck: two bands across its width, planks every other step.
        rm = (R_IN + R_OUT) / 2
        for (ra, rb, shift) in ((R_IN, rm, 0), (rm, R_OUT, 1)):
            col = DECK[(k + shift) % 3]
            mb.face([polar(ra, d0) + (h0,), polar(rb, d0) + (h0,), polar(rb, d1) + (h1,), polar(ra, d1) + (h1,)], col, hint=(0, 0, 1))
        # Outer wall to the ground up to the arch, then a fascia with a soffit under it.
        q0, q1 = polar(R_OUT, d0), polar(R_OUT, d1)
        mid = math.radians((d0 + d1) / 2)
        out = (math.cos(mid), math.sin(mid), 0)
        if d0 < ARCH_FROM:
            if h1 > 0.05:
                mb.face([q0 + (0.0,), q1 + (0.0,), q1 + (h1,), q0 + (h0,)], BARK[i % 3], hint=out)
        else:
            mb.face([q0 + (h0 - 0.5,), q1 + (h1 - 0.5,), q1 + (h1,), q0 + (h0,)], BARK[i % 3], hint=out)
            mb.face([q0 + (h0 - 0.5,), q1 + (h1 - 0.5,), polar(R_IN, d1) + (h1 - 0.5,), polar(R_IN, d0) + (h0 - 0.5,)], BARK[2], hint=(0, 0, -1))
        # Inner wall, the whole way down.
        a0, a1 = polar(R_IN, d0), polar(R_IN, d1)
        inward = (-math.cos(mid), -math.sin(mid), 0)
        if h1 > 0.05:
            mb.face([a0 + (0.0,), a1 + (0.0,), a1 + (h1,), a0 + (h0,)], BARK[(i + 1) % 3], hint=inward)
            if d0 >= ARCH_FROM:
                # Seen from the way in, under the arch.
                mb.face([a0 + (0.0,), a1 + (0.0,), a1 + (h1,), a0 + (h0,)], BARK[(i + 1) % 3], hint=out)
    # Roots buttress the outer wall: a ridge on a chord, inside the part's radius.
    w, inset = 0.7, 0.15
    for d in range(20, int(ARCH_FROM) - 5, 28):
        h = rise(d) - 0.1
        if h < 0.6:
            continue
        a = math.radians(d)
        c, s = math.cos(a), math.sin(a)
        q0 = ((R_OUT - inset) * c - w * s, (R_OUT - inset) * s + w * c)
        q1 = ((R_OUT - inset) * c + w * s, (R_OUT - inset) * s - w * c)
        rd = (R_OUT * c, R_OUT * s)
        mb.face([q0 + (0.0,), rd + (0.0,), rd + (h,), q0 + (h,)], BARK_L, away=(0, 0, h / 2))
        mb.face([rd + (0.0,), q1 + (0.0,), q1 + (h,), rd + (h,)], BARK_L, away=(0, 0, h / 2))
    # Two root columns carry the arch's corners (solid in code, HauntShroomArena.Ramp).
    for d in COLUMNS:
        x, y = polar(COLUMN_R, d)
        F.cyl(mb, x, y, 0.0, rise(d) - 0.55, 0.42, 0.34, 8, BARK[0], bottom=False)

    # The landing: flat over the first part of the turn, running in under the cap's flat top.
    z = RISE
    lsteps = int(LAND_DEG / STEP)
    for i in range(lsteps):
        d0, d1 = i * STEP, (i + 1) * STEP
        mid = math.radians((d0 + d1) / 2)
        out = (math.cos(mid), math.sin(mid), 0)
        mb.face([polar(R_LAND, d0) + (z,), polar(R_IN, d0) + (z,), polar(R_IN, d1) + (z,), polar(R_LAND, d1) + (z,)], DECK[(i + 2) % 3], hint=(0, 0, 1))
        rm = (R_IN + R_OUT) / 2
        for (ra, rb, sh) in ((R_IN, rm, 0), (rm, R_OUT, 1)):
            mb.face([polar(ra, d0) + (z,), polar(rb, d0) + (z,), polar(rb, d1) + (z,), polar(ra, d1) + (z,)], DECK[(i + sh) % 3], hint=(0, 0, 1))
        mb.face([polar(R_OUT, d0) + (z - 0.5,), polar(R_OUT, d1) + (z - 0.5,), polar(R_OUT, d1) + (z,), polar(R_OUT, d0) + (z,)], BARK[i % 3], hint=out)
        mb.face([polar(R_OUT, d0) + (z - 0.5,), polar(R_OUT, d1) + (z - 0.5,), polar(R_LAND, d1) + (z - 0.5,), polar(R_LAND, d0) + (z - 0.5,)], BARK[2], hint=(0, 0, -1))
    # The landing's far edge.
    e0, e1 = polar(R_LAND, LAND_DEG), polar(R_OUT, LAND_DEG)
    a = math.radians(LAND_DEG + 90)
    mb.face([e0 + (z - 0.5,), e1 + (z - 0.5,), e1 + (z,), e0 + (z,)], BARK[0], hint=(math.cos(a), math.sin(a), 0))
    # A root pillar under the landing's far corner.
    x, y = polar(R_OUT - 0.32, LAND_DEG - 3)
    F.cyl(mb, x, y, rise(LAND_DEG - 3) - 0.1, z - 0.45, 0.28, 0.24, 8, BARK[0], bottom=False)

    # Rails, low to look at (the invisible 3.5 m wall is in code).
    def rail(rc, d_from, d_to, height_fn, col, post=15.0, wid=0.14):
        d = d_from
        n = 0
        while d < d_to - 0.01:
            d2 = min(d + STEP, d_to)
            # Every other piece 6 mm higher: where level pieces cross at an elbow their faces never share a plane.
            lift = 0.006 * (n % 2)
            n += 1
            h0, h1 = height_fn(d), height_fn(d2)
            F.beam(mb, polar(rc, d) + (h0 + RAIL_H + lift,), polar(rc, d2) + (h1 + RAIL_H + lift,), wid, col)
            d = d2
        d = d_from
        while d <= d_to + 0.01:
            x, y = polar(rc, d)
            hb = height_fn(d)
            F.cyl(mb, x, y, hb - 0.08, hb + RAIL_H, 0.13, 0.09, 5, RAIL, bottom=False)
            d += post

    rail(R_OUT - 0.14, 8.0, 360.0, rise, RAIL)
    rail(R_IN + 0.14, 8.0, 360.0, rise, RAIL)
    rail(R_OUT - 0.14, 0.0, LAND_DEG, lambda d: z, RAIL)
    # Round the cap's rim, on posts from the shoulder.
    rail(5.15, LAND_DEG, 360.0, lambda d: z, RAIL, post=20.0)
    # The landing's far edge.
    for i in range(5):
        t0, t1 = i / 5.0, (i + 1) / 5.0
        ra, rb = R_LAND + 0.7 + (R_OUT - R_LAND - 0.7) * t0, R_LAND + 0.7 + (R_OUT - R_LAND - 0.7) * t1
        F.beam(mb, polar(ra, LAND_DEG - 0.8) + (z + RAIL_H + 0.014,), polar(rb, LAND_DEG - 0.8) + (z + RAIL_H + 0.014,), 0.14, RAIL)
        if i > 0:  # the first post would stand in the cap rail's
            x, y = polar(ra, LAND_DEG - 0.8)
            F.cyl(mb, x, y, z - 0.08, z + RAIL_H, 0.13, 0.09, 5, RAIL, bottom=False)
    anchors(mb, R_OUT, R_OUT, 0.0, RAMP_H)


def ramp_glow(mb):
    # Beads along the rails' tops, and a line of them up the way in.
    for d in range(10, 360, 12):
        for rc in (R_OUT - 0.14, R_IN + 0.14):
            x, y = polar(rc, d)
            octa(mb, x, y, rise(d) + RAIL_H + 0.22, 0.13, GLOW)
    z = RISE
    for d in range(4, int(LAND_DEG), 10):
        x, y = polar(R_OUT - 0.14, d)
        octa(mb, x, y, z + RAIL_H + 0.22, 0.13, GLOW)
    for d in range(int(LAND_DEG) + 8, 360, 20):
        x, y = polar(5.15, d)
        octa(mb, x, y, z + RAIL_H + 0.22, 0.13, GLOW)
    # Studs on the deck's edge, marking the first stretch from the ground.
    for d in range(1, 48, 6):
        x, y = polar(R_OUT - 0.7, d)
        octa(mb, x, y, rise(d) + 0.12, 0.08, GLOW)
        x, y = polar(R_IN + 0.7, d)
        octa(mb, x, y, rise(d) + 0.12, 0.08, GLOW)
    anchors(mb, R_OUT, R_OUT, 0.0, RAMP_H)


# ================================================================ the fallen hollow stem (a car drives through)
def log(mb):
    """A fallen hollow stem along Y. Outer 8 x 5.6, the way through 5.6 wide and 4.4 tall: walls in code."""
    r = J(61)
    outer = [(-4.0, 0), (-4.0, 3.0), (-2.0, 5.6), (2.0, 5.6), (4.0, 3.0), (4.0, 0)]
    inner = [(-2.8, 0), (-2.8, 2.6), (-1.6, 4.4), (1.6, 4.4), (2.8, 2.6), (2.8, 0)]
    ys = [-9, -3, 3, 9]
    for j in range(len(ys) - 1):
        y0, y1 = ys[j], ys[j + 1]
        for i in range(len(outer) - 1):
            a, b = outer[i], outer[i + 1]
            mb.face([(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])], BARK[(i + j) % 3], away=(0, (y0 + y1) / 2, 2.0))
            a, b = inner[i], inner[i + 1]
            mid = ((a[0] + b[0]) / 2, (y0 + y1) / 2, (a[1] + b[1]) / 2)
            mb.face([(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])], STEM[2] if (i + j) % 2 == 0 else STEM_D,
                    hint=(-mid[0], 0, 2.0 - mid[2]))
    for y, sy in ((-9, -1), (9, 1)):
        for i in range(len(outer) - 1):
            a, b, c, d = outer[i], outer[i + 1], inner[i + 1], inner[i]
            mb.face([(a[0], y, a[1]), (b[0], y, b[1]), (c[0], y, c[1]), (d[0], y, d[1])], STEM[0], hint=(0, sy, 0))
    # Shelf fungus and moss on its back.
    for k in range(8):
        x = -2.9 if k % 2 == 0 else 2.9
        y = -7.5 + k * 2.1
        z = r(1.0, 2.6)
        s = 1 if x > 0 else -1
        mb.face([(s * 3.6, y - 0.8, z), (s * 3.98, y - 0.5, z + 0.1), (s * 3.98, y + 0.5, z + 0.1), (s * 3.6, y + 0.8, z)], VIOLET[k % 3], hint=(0, 0, 1))
    for k in range(5):
        y = -7 + k * 3.5
        F.cyl(mb, r(-1.0, 1.0), y, 5.5, 5.58, 0.9, 0.7, 7, MOUND[k % 4], bottom=False)


# ================================================================ thicket tiles: every wall of the forest, baked per tile
TILE = 80.0
TILE_M = 4.6        # a clump may reach this far out of its tile
TILE_H = 13.0


def tile_of(x, z):
    return (max(-1, min(1, int(math.floor((x + 120.0) / TILE)) - 1)), max(-1, min(1, int(math.floor((z + 120.0) / TILE)) - 1)))


def clump(mb, gl, x, y, r, big):
    cap = [VIOLET, TEAL, PINK, VIOLET, TEAL][int(r(0, 4.99))]
    if big:
        rad = C["BlockRadius"] + 0.35
        hm = r(1.5, 2.6)
        rot = r(0, 1)
        ms = MOUND[int(r(0, 3.99))]
        F.revolve(mb, [(rad, 0.0), (rad * 0.82, hm * 0.55), (rad * 0.42, hm)], 8, [ms, MOUND[int(r(0, 3.99))]], rot=rot, cx=x, cy=y)
        disc(mb, rad * 0.42, hm, 8, MOUND[int(r(0, 3.99))], cx=x, cy=y, rot=rot)
    count = int(r(2, 3.99)) if big else 1
    for i in range(count):
        a = r(0, 6.283)
        d = r(0.2, 1.7) if big else 0.0
        mx, my = x + d * math.cos(a), y + d * math.sin(a)
        h = r(3.2, 7.8) if big else r(5.5, 10.0)
        sr = r(0.28, 0.5)
        cr = r(1.1, 2.2) if big else r(2.4, 3.6)
        F.cyl(mb, mx, my, 0.0, h, sr * 1.25, sr, 6, STEM[int(r(0, 2.99))], bottom=False, rot=r(0, 1))
        rot = r(0, 1)
        F.revolve(mb, [(sr, h - 0.1), (cr, h + 0.2), (cr * 0.72, h + cr * 0.45), (cr * 0.2, h + cr * 0.62)], 7,
                  [F.shade(GILL, 0.8), cap[1], cap[2] if i % 2 else cap[0]], rot=rot, cx=mx, cy=my)
        disc(mb, cr * 0.2, h + cr * 0.62, 7, cap[2], cx=mx, cy=my, rot=rot)
        if r(0, 1) < 0.7:
            for k in range(3):
                t = rot + k * 2.09 + 0.4
                octa(gl, mx + cr * 0.7 * math.cos(t), my + cr * 0.7 * math.sin(t), h + 0.1, 0.09, GLOW, h=0.12)
            octa(gl, mx, my, h + cr * 0.68, 0.1, GLOW)
    if big and r(0, 1) < 0.5:
        a = r(0, 6.283)
        octa(gl, x + 2.6 * math.cos(a), y + 2.6 * math.sin(a), 0.5, 0.1, GLOW)


def thicket_tile(tx, tz):
    def build(mb, gl):
        r = J(1007 + (tx + 1) * 3 + (tz + 1) * 17)
        p = C["BlockPitch"]
        ox, oy = tx * TILE, tz * TILE
        for k, blocked in CELLS.items():
            if not blocked:
                continue
            x, y = k[0] * p, k[1] * p
            if tile_of(x, y) != (tx, tz):
                continue
            if is_border(k):
                clump(mb, gl, x - ox, y - oy, r, True)
            elif r(0, 1) < 0.16:
                clump(mb, gl, x - ox, y - oy, r, False)
        hx = TILE / 2 + TILE_M
        anchors(mb, hx, hx, 0.0, TILE_H)
        anchors(gl, hx, hx, 0.0, TILE_H)
    return build


# ================================================================ assembly
BASE_PARTS = [
    ("HauntShroomFloor", floor, (244, 244, 1), 9000),
    ("HauntShroomWall", wall, (1.2, 20, 5), 1500),
    ("HauntShroomGiant", giant_violet, (10, 10, 14), 2500),
    ("HauntShroomGiantTeal", giant_teal, (10, 10, 14), 2500),
    ("HauntShroomGiantGlow", giant_glow, (10, 10, 14.02), 800),
    ("HauntShroomSmall", small, (2.8, 2.8, 3.4), 1500),
    ("HauntShroomSmallGlow", small_glow, (2.8, 2.8, 3.51), 300),
    ("HauntShroomSpore", spore, (5, 5, 2.5), 1500),
    ("HauntShroomSporePuff", puff, (2, 2, 2), 200),
    ("HauntShroomRamp", ramp, (26.8, 26.8, RAMP_H), 7000),
    ("HauntShroomRampGlow", ramp_glow, (26.8, 26.8, RAMP_H), 1500),
    ("HauntShroomLog", log, (8, 18, 5.6), 1500),
]


def main():
    A.new_scene()
    objs, limits = [], {}
    for key, fn, dims, lim in BASE_PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
        limits[key] = lim
    n = 0
    for tz in (-1, 0, 1):
        for tx in (-1, 0, 1):
            mb, gl = A.MB(), A.MB()
            thicket_tile(tx, tz)(mb, gl)
            hx = (TILE + TILE_M * 2)
            dims = (hx, hx, TILE_H)
            for key, m, lim in (("HauntShroomThicket%d" % n, mb, 30000), ("HauntShroomThicketGlow%d" % n, gl, 8000)):
                ob = m.build(key)
                raw, rc = F.fit(ob, dims)
                objs.append((key, ob, dims, raw, rc))
                limits[key] = lim
            n += 1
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
        rep.append({"key": key, "dims": list(dims), "raw": [round(v, 3) for v in raw], "centre": [round(v, 3) for v in rc],
                    "dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)],
                    "tris": tris, "tris_ok": tris <= limits.get(key, 3000), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump({"parts": rep}, fh, indent=1)
    for r in rep:
        print("SHROOM_PART", r["key"], r["raw"], r["centre"], r["dev_pct"], r["tris"], r["tris_ok"], r["uv_in_cells"])


if __name__ == "__main__":
    main()
