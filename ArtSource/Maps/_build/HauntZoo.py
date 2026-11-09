# -*- coding: utf-8 -*-
# GECE AVI map "Gece Hayvanat Bahcesi" (docs/MapPlan.md 3.18.2): a zoo after closing. Parts for the code-built arena
# (Assets/_Game/Scripts/Runtime/Modes/Party/HauntZooArena.cs): an octagon 300 m across, a ring path round a shallow lake
# with an island, and the houses as cover.
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/HauntZoo.py
# Out: Assets/_Game/Art/Resources/Party/HauntZoo*.fbx, ArtSource/Maps/HauntZoo.blend, ArtSource/Maps/_build/HauntZoo_report.json
# dims (X, Y, Z) = Unity (x, z, y). Blender +X = Unity +X and Blender +Y = Unity +Z once ArenaKit.Dress has turned the
# model: a front on +Y faces the box's +Z. Every base is at z = 0. Colours are palette cells; nothing lies coplanar.
import bpy, math, os, sys, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, beam, pprism = F.b2, F.cyl, F.beam, F.pprism

# ---- palette cells
LAWN_A, LAWN_B, LAWN_C = "2f3a27", "35402f", "3f4d33"
DRY_A, DRY_B = "8a6e48", "a8845a"
PATH, PATH_B, KERB = "8a8270", "8c8578", "7c7f76"
PATH_SPOKE = "8c806b"
MUD, MUD_D, MUD_L = "2b261f", "403326", "5c452e"
WATER_D, WATER, WATER_L, WATER_M = "172438", "1a2e4d", "2f4468", "6f7f95"
CONC, CONC_D, CONC_L = "8e8d86", "3a3a40", "b0afa8"
ROOF = "2c2e33"
BLUE_D, BLUE, BLUE_L, TEAL = "24579a", "3380bf", "8cbfe6", "58a6b8"
SAND = "e6d3a8"
BRICK, BRICK_D = "7a3e30", "8f4230"
IRON, IRON_D = "2a3a47", "1f1f24"
RUST = "8c3d24"
STONE, STONE_D, STONE_L = "8a8a85", "585c54", "b5ad98"
WOOD, WOOD_D, WOOD_L = "5e4a36", "38261a", "8a6a2e"
BARK, BARK_L = "6a4a28", "7a5a30"
LEAF_D, LEAF, LEAF_L = "2f4a2b", "3b5a35", "4c5a3a"
LAMP, LAMP_W = "ffe27a", "fff2bf"
GREEN_G, GREEN_D, GREEN_L = "4aa58e", "2e5c29", "5e9b4f"
RED, CREAM, GOLD = "b83a3a", "e8e4d4", "e0b030"
ELE, ELE_D, ELE_L = "7c828a", "5c6068", "9aa0a8"
LION, LION_D, MANE = "be9c70", "a8845a", "59401f"
BEAR, BEAR_D = "4b3524", "38261a"
HAY, HAY_D = "b89966", "8e7f4c"
PINK, PINK_D = "f0b8c0", "d64c6b"
ORANGE, WHITE, BLACK = "f28c26", "f2f2ed", "121214"
SHARK, SHARK_L = "6f8496", "c9cdd2"
GIR, GIR_D = "dbb85c", "6e4a2a"
CROC, CROC_D = "4c5a3a", "3f4d33"
OWL, OWL_L = "734c2e", "d8c68a"

# ---- the ground's rings (the arena's collider mesh in HauntZooArena.cs is built from the same numbers)
SECTORS = 64
OUT_APOTHEM = 152.0
BED, ISLE = -0.35, 1.0
WATER_Z = -0.06


def height_at(r):
    if r <= 7.0:
        return ISLE
    if r <= 11.0:
        return ISLE + (BED - ISLE) * (r - 7.0) / 4.0
    if r <= 30.0:
        return BED
    if r <= 40.0:
        return BED * (40.0 - r) / 10.0
    return 0.0


def pol(r, a, z=0.0):
    return (r * math.cos(a), r * math.sin(a), z)


def out_r(a):
    d = math.degrees(a)
    w = ((d + 22.5) % 45.0) - 22.5
    return OUT_APOTHEM / math.cos(math.radians(w))


def tube(mb, p0, p1, w, col):
    """A four-sided strut with no end caps."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    if d.length < 1e-6:
        return
    dn = d.normalized()
    ref = Vector((0, 0, 1)) if abs(dn.z) < 0.9 else Vector((1, 0, 0))
    a = dn.cross(ref).normalized() * (w / 2)
    b = dn.cross(a).normalized() * (w / 2)
    c = (p0 + p1) / 2
    q0 = [p0 + a + b, p0 - a + b, p0 - a - b, p0 + a - b]
    q1 = [p1 + a + b, p1 - a + b, p1 - a - b, p1 + a - b]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([q0[i], q0[j], q1[j], q1[i]], col, away=c)


def rib(mb, pts, side, w, col):
    """A four-sided strut along a polyline in one plane (side: the plane's normal), mitred: no overlap at the joints."""
    pts = [Vector(p) for p in pts]
    side = Vector(side).normalized()
    secs = []
    for i in range(len(pts)):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        u = side.cross(t).normalized()
        s, v = side * (w / 2), u * (w / 2)
        secs.append([pts[i] + s + v, pts[i] - s + v, pts[i] - s - v, pts[i] + s - v])
    for i in range(len(pts) - 1):
        c = (pts[i] + pts[i + 1]) / 2
        for k in range(4):
            j = (k + 1) % 4
            mb.face([secs[i][k], secs[i][j], secs[i + 1][j], secs[i + 1][k]], col, away=c)


def hoop(mb, r, z, w, n, col):
    """A closed horizontal ring of square section, mitred."""
    h = w / 2
    for i in range(n):
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        am = (a + b) / 2
        mb.face([pol(r - h, a, z + h), pol(r + h, a, z + h), pol(r + h, b, z + h), pol(r - h, b, z + h)], col, hint=(0, 0, 1))
        mb.face([pol(r - h, a, z - h), pol(r + h, a, z - h), pol(r + h, b, z - h), pol(r - h, b, z - h)], col, hint=(0, 0, -1))
        mb.face([pol(r + h, a, z - h), pol(r + h, b, z - h), pol(r + h, b, z + h), pol(r + h, a, z + h)], col, hint=(math.cos(am), math.sin(am), 0))
        mb.face([pol(r - h, a, z - h), pol(r - h, b, z - h), pol(r - h, b, z + h), pol(r - h, a, z + h)], col, hint=(-math.cos(am), -math.sin(am), 0))


def loft(mb, st, col, n=8, cap0=True, cap1=True, colfn=None):
    """Ellipse sections along X: stations (x, cy, cz, ry, rz). col, or colfn(section, side)."""
    rings = []
    for (x, cy, cz, ry, rz) in st:
        rings.append([(x, cy + ry * math.cos(2 * math.pi * i / n), cz + rz * math.sin(2 * math.pi * i / n)) for i in range(n)])
    for s in range(len(st) - 1):
        c = ((st[s][0] + st[s + 1][0]) / 2, (st[s][1] + st[s + 1][1]) / 2, (st[s][2] + st[s + 1][2]) / 2)
        for i in range(n):
            j = (i + 1) % n
            mb.face([rings[s][i], rings[s][j], rings[s + 1][j], rings[s + 1][i]], colfn(s, i) if colfn else col, away=c)
    if cap0:
        mb.face(rings[0], col, hint=(-1, 0, 0))
    if cap1:
        mb.face(rings[-1], col, hint=(1, 0, 0))


def blob(mb, cx, cy, cz, rx, ry, rz, col, n=7, lat=3, seed=0, rough=0.0):
    """A low-poly ball: latitude rings of n sides, with a little roughness on the rings."""
    r = random.Random(seed)
    rows = []
    for k in range(1, lat + 1):
        t = -math.pi / 2 + math.pi * k / (lat + 1)
        rows.append([(cx + rx * math.cos(t) * math.cos(2 * math.pi * i / n + k * 0.4) * (1 + r.uniform(-rough, rough)),
                      cy + ry * math.cos(t) * math.sin(2 * math.pi * i / n + k * 0.4) * (1 + r.uniform(-rough, rough)),
                      cz + rz * math.sin(t)) for i in range(n)])
    c = (cx, cy, cz)
    bot, top = (cx, cy, cz - rz), (cx, cy, cz + rz)
    for i in range(n):
        j = (i + 1) % n
        mb.face([bot, rows[0][j], rows[0][i]], col, away=c)
        mb.face([top, rows[-1][i], rows[-1][j]], col, away=c)
        for s in range(lat - 1):
            mb.face([rows[s][i], rows[s][j], rows[s + 1][j], rows[s + 1][i]], col, away=c)


def box_at(mb, cx, cy, z0, z1, sx, sy, col, **kw):
    b2(mb, cx - sx / 2, cx + sx / 2, cy - sy / 2, cy + sy / 2, z0, z1, col, **kw)


# ================================================================ THE GROUND
def ground(mb):
    rings = [0.0, 7.0, 11.0, 30.0, 38.0, 40.0, 46.0, 52.0, 52.6, 65.4, 66.0, 80.0, 95.0, 110.0, 125.0, 140.0]
    n = SECTORS
    ang = [2 * math.pi * i / n for i in range(n + 1)]

    def col(s, i):
        rm = (rings[s] + (rings[s + 1] if s + 1 < len(rings) else 150.0)) / 2
        if rm < 7.0:
            return LAWN_C
        if rm < 11.0:
            return MUD_D
        if rm < 30.0:
            return MUD
        if rm < 38.0:
            return MUD_L
        if rm < 40.0:
            return MUD_D
        if rm < 52.0:
            return LAWN_A if (i // 2 + s) % 2 else LAWN_B
        if rm < 52.6 or 65.4 < rm < 66.0:
            return KERB
        if rm < 65.4:
            return PATH if i % 2 else PATH_B
        deg = math.degrees((ang[i] + ang[i + 1]) / 2)
        if 182.0 < deg < 268.0:  # the savanna's quarter (south-west): dry earth
            return DRY_A if (i // 3 + s) % 2 else DRY_B
        return LAWN_A if (i // 3 + s) % 3 == 0 else LAWN_B if (i // 3 + s) % 3 == 1 else LAWN_C

    for s in range(len(rings)):
        for i in range(n):
            a, b = ang[i], ang[i + 1]
            r0 = rings[s]
            ra1 = rings[s + 1] if s + 1 < len(rings) else out_r(a)
            rb1 = rings[s + 1] if s + 1 < len(rings) else out_r(b)
            z0 = height_at(r0)
            z1 = height_at(ra1)
            if r0 < 1e-6:
                mb.face([pol(0, a, z0), pol(ra1, a, z1), pol(rb1, b, z1)], col(s, i), hint=(0, 0, 1))
            else:
                mb.face([pol(r0, a, z0), pol(ra1, a, z1), pol(rb1, b, z1), pol(r0, b, z0)], col(s, i), hint=(0, 0, 1))
    # The skirt under the wall.
    for i in range(n):
        a, b = ang[i], ang[i + 1]
        am = (a + b) / 2
        mb.face([pol(out_r(a), a, 0.0), pol(out_r(b), b, 0.0), pol(out_r(b), b, -1.5), pol(out_r(a), a, -1.5)], STONE_D,
                hint=(math.cos(am), math.sin(am), 0))

    # The spokes from the ring to the houses: gravel strips 3 cm over the lawn, ends on the ring's kerb.
    def strip(p, q, w):
        p, q = Vector((p[0], p[1], 0.03)), Vector((q[0], q[1], 0.03))
        d = (q - p).normalized()
        s = Vector((-d.y, d.x, 0)) * (w / 2)
        mb.face([p + s, p - s, q - s, q + s], PATH_SPOKE, hint=(0, 0, 1))

    strip((0, 65.0), (0, 104.0), 11.0)       # to the keepers' office
    strip((65.0, 0), (93.0, 0), 9.0)         # to the aquarium's tunnel
    strip((123.0, 0), (146.0, 0), 9.0)       # out behind it
    strip((-65.0, 0), (-92.0, 0), 9.0)       # to the aviary
    strip((0, -65.0), (0, -146.0), 12.0)     # to the main gate
    strip((47.0, -47.0), (68.0, -68.0), 7.0)  # to the reptiles
    strip((-47.0, 47.0), (-66.0, 66.0), 7.0)  # to the elephants
    strip((-47.0, -47.0), (-66.0, -66.0), 7.0)  # to the savanna
    strip((47.0, 47.0), (70.0, 70.0), 7.0)   # to the cages


# ================================================================ THE LAKE (its z = 0 is the water)
def lake(mb):
    n = 64
    rr = [10.0, 14.0, 19.0, 24.0, 29.0, 34.0, 38.6]
    for s in range(len(rr) - 1):
        for i in range(n):
            a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            deg = math.degrees((a + b) / 2)
            base = WATER if (s + i // 3) % 2 else WATER_D
            # The moon's path on the water, widening towards the moon's side (south-west).
            if abs(deg - 215.0) < 4.0 + s * 1.2:
                base = WATER_M if (s + i) % 2 else WATER_L
            elif abs(deg - 215.0) < 8.0 + s * 1.8:
                base = WATER_L
            mb.face([pol(rr[s], a), pol(rr[s + 1], a), pol(rr[s + 1], b), pol(rr[s], b)], base, hint=(0, 0, 1))
    r = random.Random(77)
    # Lily pads and their flowers, 3 cm over the water.
    for k in range(34):
        a, d = r.uniform(0, 2 * math.pi), r.uniform(15.0, 36.0)
        if abs(math.degrees(a) - 215.0) < 18.0:
            continue
        cx, cy = d * math.cos(a), d * math.sin(a)
        rad = r.uniform(0.5, 1.1)
        mb.face([(cx + rad * math.cos(2 * math.pi * i / 7), cy + rad * math.sin(2 * math.pi * i / 7), 0.03 + 0.002 * (k % 5)) for i in range(7)],
                "2e5c29" if k % 2 else "335c29", hint=(0, 0, 1))
        if k % 3 == 0:
            cyl(mb, cx, cy, 0.05 + 0.002 * (k % 5), 0.25, 0.2, 0.05, 5, PINK, bottom=False)
    # Reeds in clumps near the banks and round the island.
    for k in range(20):
        a = r.uniform(0, 2 * math.pi)
        d = r.choice((r.uniform(35.0, 37.8), r.uniform(10.6, 12.0)))
        if abs(math.degrees(a) - 215.0) < 18.0:
            continue
        cx, cy = d * math.cos(a), d * math.sin(a)
        for j in range(5):
            x, y = cx + r.uniform(-0.8, 0.8), cy + r.uniform(-0.8, 0.8)
            h = r.uniform(1.0, 1.8)
            tube(mb, (x, y, 0.0), (x + r.uniform(-0.2, 0.2), y + r.uniform(-0.2, 0.2), h), 0.07, "4c5a3a" if j % 2 else "557a48")
    # Bound it: one reed standing 1.8 m, at the south of the island's shore, so the box stays fixed.
    tube(mb, (0, -11.0, 0.0), (0.05, -11.1, 1.8), 0.07, "557a48")


# ================================================================ THE AQUARIUM (30 x 20 x 8; the tunnel runs along X)
def aquarium(mb):
    HT, TH = 4.5, 5.2     # tunnel half width, height
    r = random.Random(5)
    for sy in (1, -1):
        y0, y1 = (9.2, 9.7) if sy > 0 else (-9.7, -9.2)
        b2(mb, -14.8, 14.8, y0, y1, 0, 7.6, CONC, skip=("-z", "+z"))
        # The tank's lit back wall, 10 cm proud of the wall, and its sand.
        yb0, yb1 = (9.1, 9.2) if sy > 0 else (-9.2, -9.1)
        b2(mb, -14.1, 14.1, yb0, yb1, 0.5, 7.5, BLUE, skip=("+y" if sy > 0 else "-y", "-z"))
        ys0, ys1 = (4.62, 9.1) if sy > 0 else (-9.1, -4.62)
        b2(mb, -14.15, 14.15, ys0, ys1, 0, 0.6, SAND, skip=("-z", "-y" if sy > 0 else "+y", "+x", "-x"))
        # Rocks, coral and weed on the sand.
        for k in range(9):
            x = -13 + k * 3.25 + r.uniform(-0.6, 0.6)
            y = sy * r.uniform(6.2, 8.4)
            cyl(mb, x, y, 0.55, r.uniform(1.0, 1.8), r.uniform(0.6, 1.0), 0.15, 5, r.choice((STONE_D, PINK_D, ORANGE, "9e2e24")), bottom=False, rot=k * 0.7)
        for k in range(10):
            x = -13.5 + k * 3.0 + r.uniform(-0.4, 0.4)
            y = sy * r.uniform(5.2, 6.0)
            h = r.uniform(1.8, 3.6)
            tube(mb, (x, y, 0.55), (x + 0.3, y, 0.55 + h * 0.5), 0.14, GREEN_L)
            tube(mb, (x + 0.3, y, 0.55 + h * 0.5), (x - 0.1, y, 0.55 + h), 0.09, GREEN_L)
        # The long face: pilasters, a plinth and the window plates (the arena lays its glow panes 8 cm in front).
        wy = 9.72 if sy > 0 else -9.72
        for k in range(6):
            xa, xb = -14.2 + k * 4.8 + 0.45, -14.2 + (k + 1) * 4.8 - 0.45
            mb.face([(xa, wy, 1.3), (xb, wy, 1.3), (xb, wy, 6.5), (xa, wy, 6.5)], TEAL, hint=(0, sy, 0))
        for k in range(7):
            x = -14.4 + k * 4.8
            y0, y1 = (9.7, 10.0) if sy > 0 else (-10.0, -9.7)
            b2(mb, x - 0.3, x + 0.3, y0, y1, 0, 7.6, CONC_L, skip=("-z", "+z", "-y" if sy > 0 else "+y"))
        yp0, yp1 = (9.7, 9.88) if sy > 0 else (-9.88, -9.7)
        b2(mb, -14.8, 14.8, yp0, yp1, 0, 0.9, CONC_D, skip=("-z", "-y" if sy > 0 else "+y", "+x", "-x"))
        # The ends of the tank room, and the tunnel's portals.
        for sx in (1, -1):
            x0, x1 = (14.15, 14.8) if sx > 0 else (-14.8, -14.15)
            yy0, yy1 = (HT, 9.2) if sy > 0 else (-9.2, -HT)
            b2(mb, x0, x1, yy0, yy1, 0, 7.6, CONC, skip=("-z", "+z", "+y" if sy > 0 else "-y"))
            xp0, xp1 = (14.8, 15.0) if sx > 0 else (-15.0, -14.8)
            yt0, yt1 = (HT, HT + 0.8) if sy > 0 else (-HT - 0.8, -HT)
            b2(mb, xp0, xp1, yt0, yt1, 0, TH, BLUE_D, skip=("-z", "+z", "-x" if sx > 0 else "+x"))
    for sx in (1, -1):
        x0, x1 = (14.15, 14.8) if sx > 0 else (-14.8, -14.15)
        b2(mb, x0, x1, -HT, HT, TH, 7.6, CONC, skip=("+z", "-y", "+y"))
        xp0, xp1 = (14.8, 15.0) if sx > 0 else (-15.0, -14.8)
        b2(mb, xp0, xp1, -HT - 0.8, HT + 0.8, TH, TH + 0.6, BLUE_D, skip=("-x" if sx > 0 else "+x",))
        # A big fish over the portal, 4 cm proud of the end wall.
        xf = 14.84 * sx
        pts = [(xf, -2.4, 6.55), (xf, -1.3, 7.1), (xf, 0.6, 7.2), (xf, 1.8, 6.6), (xf, 2.7, 7.2), (xf, 2.7, 6.1), (xf, 1.8, 6.45), (xf, 0.6, 5.95), (xf, -1.3, 6.0)]
        mb.face(pts, ORANGE, hint=(sx, 0, 0))
    # The ribs of the tunnel (they stand through the glass), the roof over the tank and a skylight drum.
    for k in range(5):
        x = -12 + k * 6.0
        for sy in (1, -1):
            y0, y1 = (4.52, 4.78) if sy > 0 else (-4.78, -4.52)
            b2(mb, x - 0.14, x + 0.14, y0, y1, 0.0, TH + 0.02, IRON, skip=("-z",))
        b2(mb, x - 0.14, x + 0.14, -4.78, 4.78, TH + 0.02, TH + 0.28, IRON)
    b2(mb, -14.8, 14.8, -9.7, 9.7, 7.6, 7.85, ROOF, top=ROOF)
    cyl(mb, 0, 0, 7.85, 8.0, 4.2, 3.6, 12, BLUE_D, top=BLUE_L, bottom=False)
    # The tunnel's road, 4 cm over the ground, a light lane down its middle.
    mb.face([(-15.0, -HT, 0.04), (15.0, -HT, 0.04), (15.0, -0.3, 0.04), (-15.0, -0.3, 0.04)], WATER_L, hint=(0, 0, 1))
    mb.face([(-15.0, 0.3, 0.04), (15.0, 0.3, 0.04), (15.0, HT, 0.04), (-15.0, HT, 0.04)], WATER_L, hint=(0, 0, 1))
    mb.face([(-15.0, -0.3, 0.05), (15.0, -0.3, 0.05), (15.0, 0.3, 0.05), (-15.0, 0.3, 0.05)], BLUE_L, hint=(0, 0, 1))


def fish(mb):
    # Nose on +X. 1.4 long.
    loft(mb, [(-0.35, 0, 0.35, 0.03, 0.05), (-0.1, 0, 0.35, 0.13, 0.26), (0.35, 0, 0.35, 0.17, 0.33), (0.7, 0, 0.35, 0.03, 0.06)], ORANGE, n=6,
         colfn=lambda s, i: WHITE if s == 1 else ORANGE)
    pts = [(-0.35, 0, 0.35), (-0.7, 0, 0.7), (-0.6, 0, 0.35), (-0.7, 0, 0.0)]
    mb.face(pts, ORANGE, hint=(0, 1, 0))
    mb.face([(p[0], p[1] - 0.001, p[2]) for p in pts], ORANGE, hint=(0, -1, 0))


def shark(mb):
    # Nose on +X. 6 long.
    loft(mb, [(-1.9, 0, 0.8, 0.06, 0.1), (-0.8, 0, 0.8, 0.32, 0.38), (0.8, 0, 0.8, 0.56, 0.62), (2.0, 0, 0.85, 0.42, 0.42), (3.0, 0, 0.92, 0.05, 0.06)],
         SHARK, n=8, colfn=lambda s, i: SHARK_L if 4 < i < 8 else SHARK)
    for (pts, hint) in (([(-1.9, 0, 0.8), (-3.0, 0, 1.6), (-2.5, 0, 0.8), (-2.9, 0, 0.1)], (0, 1, 0)),
                        ([(0.3, 0, 1.3), (-0.5, 0, 1.3), (-0.6, 0, 2.0)], (0, 1, 0))):
        mb.face(pts, SHARK, hint=hint)
        mb.face([(p[0], p[1] - 0.001, p[2]) for p in pts], SHARK, hint=(0, -1, 0))
    for sy in (1, -1):
        mb.face([(1.0, sy * 0.5, 0.65), (0.2, sy * 0.5, 0.65), (0.1, sy * 1.4, 0.3)], SHARK, hint=(0, 0, -1))
        mb.face([(1.0, sy * 0.5, 0.651), (0.2, sy * 0.5, 0.651), (0.1, sy * 1.4, 0.301)], SHARK, hint=(0, 0, 1))
    # bounds: the height of 2 m is the dorsal fin; the belly reaches z = 0 at one point
    mb.face([(0.5, 0.05, 0.0), (0.2, -0.05, 0.0), (0.5, 0, 0.3)], SHARK, hint=(0, 1, 0))


# ================================================================ THE AVIARY (24 across, 16 high; doors E and W)
def aviary(mb):
    R, H = 12.0, 16.0
    N = 24
    ang = lambda i: 2 * math.pi * i / N
    is_door = lambda i: (i % N) in (22, 23, 0, 1, 10, 11, 12, 13)
    P = lambda t, a, off=0.0: ((R * math.cos(t) + off) * math.cos(a), (R * math.cos(t) + off) * math.sin(a), H * math.sin(t))
    # The low brick wall (not over the doors).
    for i in range(N):
        if is_door(i):
            continue
        a, b = ang(i), ang(i + 1)
        am = (a + b) / 2
        mb.face([pol(R - 0.22, a, 0), pol(R - 0.22, b, 0), pol(R - 0.22, b, 1.1), pol(R - 0.22, a, 1.1)], BRICK_D, hint=(math.cos(am), math.sin(am), 0))
        mb.face([pol(R - 0.6, a, 0), pol(R - 0.6, b, 0), pol(R - 0.6, b, 1.1), pol(R - 0.6, a, 1.1)], BRICK, hint=(-math.cos(am), -math.sin(am), 0))
        mb.face([pol(R - 0.6, a, 1.1), pol(R - 0.22, a, 1.1), pol(R - 0.22, b, 1.1), pol(R - 0.6, b, 1.1)], STONE_L, hint=(0, 0, 1))
    # The ribs (every second meridian), the rings: the rings stand a little out of the ribs, never in one plane.
    door_t = math.asin(4.8 / H)
    ts = [math.radians(v) for v in (0, 15, 30, 45, 60, 72, 82)]
    for i in range(0, N, 2):
        a = ang(i)
        tt = [t for t in ts if not (is_door(i) and t < door_t)]
        if is_door(i):
            tt = [door_t] + tt
        rib(mb, [P(t, a) for t in tt] + [(0.12 * math.cos(a), 0.12 * math.sin(a), H - 0.5)], (-math.sin(a), math.cos(a), 0), 0.16, IRON)
    for t in ts[2:]:
        hoop(mb, R * math.cos(t) + 0.13, H * math.sin(t), 0.08, N, IRON_D)
    # The ring over the doors and their jambs.
    hoop(mb, R * math.cos(door_t) + 0.16, H * math.sin(door_t), 0.14, N, RUST)
    for c in (0.0, math.pi):
        for sa in (-1, 1):
            a = c + sa * ang(2)
            tube(mb, (R * 0.985 * math.cos(a), R * 0.985 * math.sin(a), 0.0), P(door_t, a, 0.01), 0.3, RUST)
    # Bands of mesh: the dome reads solid from afar (thin slats between the first rings, 20 cm wide).
    for i in range(N):
        if is_door(i):
            continue
        for s in range(2):
            am = (i + 0.25 + 0.5 * s) * 2 * math.pi / N
            tube(mb, P(ts[0] + 0.09, am, -0.03), P(ts[2], am, -0.03), 0.05, IRON_D)
    # Door sills at the two doors (the bounds in X match the bounds in Y).
    for sx in (1, -1):
        x0, x1 = (11.8, 12.08) if sx > 0 else (-12.08, -11.8)
        b2(mb, x0, x1, -0.3, 0.3, 0.0, 0.06, STONE_L, skip=("-z",))
    # The finial, the crown at the top (bounds z = 16).
    cyl(mb, 0, 0, H - 0.9, H - 0.25, 0.7, 0.25, 8, RUST, bottom=True)
    cyl(mb, 0, 0, H - 0.25, H, 0.22, 0.0, 6, GOLD, bottom=False)
    # Inside: the perch tree (a dead trunk and branches with an owl), bushes, nest boxes on posts, a stone basin.
    cyl(mb, 0, 0, 0, 5.5, 0.8, 0.42, 7, BARK, bottom=False)
    r = random.Random(12)
    for k in range(6):
        a = k * 1.05 + 0.3
        z = 2.8 + k * 0.7
        p1 = (2.8 * math.cos(a), 2.8 * math.sin(a), z + 1.0)
        tube(mb, (0.2 * math.cos(a), 0.2 * math.sin(a), z), p1, 0.2, BARK)
        p2 = (5.2 * math.cos(a + 0.3), 5.2 * math.sin(a + 0.3), z + 1.6)
        tube(mb, p1, p2, 0.11, BARK_L)
    tube(mb, (0, 0, 5.5), (0.5, 0.2, 8.5), 0.3, BARK)
    # The owl on the top branch, a sleeping ball with a face.
    blob(mb, 0.5, 0.2, 9.0, 0.45, 0.42, 0.62, OWL, n=7, lat=3)
    blob(mb, 0.5, 0.55, 9.2, 0.2, 0.08, 0.2, OWL_L, n=6, lat=2)
    for k in range(5):
        a = k * 1.25 + 0.6
        d = r.uniform(6.8, 9.0)
        blob(mb, d * math.cos(a), d * math.sin(a), 0.9, 1.5, 1.3, 0.9, LEAF, n=6, lat=2, seed=k, rough=0.1)
    for (x, y) in ((6.0, 6.0), (-6.0, 6.0), (-6.0, -6.0), (6.0, -6.0)):
        cyl(mb, x, y, 0, 3.0, 0.1, 0.1, 5, WOOD, bottom=False)
        box_at(mb, x, y, 3.0, 3.8, 0.8, 0.8, WOOD_L, top=WOOD_D)


def bird(mb):
    # A pale bird, nose on +X, 1 m long, wings out along Y (the rig flaps them by squeezing Y).
    loft(mb, [(-0.5, 0, 0.3, 0.03, 0.03), (-0.2, 0, 0.3, 0.14, 0.13), (0.2, 0, 0.32, 0.14, 0.15), (0.5, 0, 0.36, 0.03, 0.03)], WHITE, n=6)
    for sy in (1, -1):
        mb.face([(0.18, sy * 0.1, 0.34), (-0.2, sy * 0.1, 0.34), (-0.1, sy * 0.8, 0.5), (0.1, sy * 0.8, 0.5)], CREAM, hint=(0, 0, 1))
        mb.face([(0.18, sy * 0.1, 0.33), (-0.2, sy * 0.1, 0.33), (-0.1, sy * 0.8, 0.49), (0.1, sy * 0.8, 0.49)], "b0afa8", hint=(0, 0, -1))
    mb.face([(-0.5, 0.0, 0.3), (-0.4, 0.04, 0.0), (-0.4, -0.04, 0.0)], CREAM, hint=(0, 1, 0))
    mb.face([(-0.42, 0.0, 0.3), (-0.3, 0.04, 0.55), (-0.3, -0.04, 0.55)], CREAM, hint=(0, 1, 0))


# ================================================================ CAGES (9 x 7 x 5; the barred front on +Y)
def cage(mb, animal):
    HX, HY = 4.5, 3.5
    Z = 5.0
    b2(mb, -HX, HX, -HY, HY, 0, 0.4, CONC_D, top=CONC, skip=("-z",))
    b2(mb, -HX, HX, -HY, HY, 4.6, Z, ROOF)
    # The back wall (on -Y) in brick, a door to the den, and the corner posts.
    b2(mb, -4.25, 4.25, -HY + 0.05, -HY + 0.45, 0.4, 4.6, BRICK, skip=("-z", "+z"))
    b2(mb, -1.0, 1.0, -HY + 0.45, -HY + 0.5, 0.4, 2.4, BLACK, skip=("-y", "-z"))
    for sx in (1, -1):
        for sy in (1, -1):
            x0, x1 = (HX - 0.25, HX) if sx > 0 else (-HX, -HX + 0.25)
            y0, y1 = (HY - 0.25, HY) if sy > 0 else (-HY, -HY + 0.25)
            b2(mb, x0, x1, y0, y1, 0.4, 4.6, IRON, skip=("-z", "+z"))
    # Bars on the two sides and the front; the rails at the top and low.
    for k in range(17):
        x = -3.95 + k * 0.49375
        tube(mb, (x, HY - 0.12, 0.4), (x, HY - 0.12, 4.6), 0.07, IRON_D)
    for k in range(11):
        y = -2.9 + k * 0.58
        for sx in (1, -1):
            tube(mb, (sx * (HX - 0.12), y, 0.4), (sx * (HX - 0.12), y, 4.6), 0.07, IRON_D)
    for z in (1.2, 4.3):
        b2(mb, -4.25, 4.25, HY - 0.19, HY - 0.05, z - 0.06, z + 0.06, IRON, skip=("+x", "-x"))
        for sx in (1, -1):
            x0, x1 = (HX - 0.19, HX - 0.05) if sx > 0 else (-HX + 0.05, -HX + 0.19)
            b2(mb, x0, x1, -HY + 0.25, HY - 0.25, z - 0.06, z + 0.06, IRON, skip=("+y", "-y"))
    # Straw and a water trough.
    pprism(mb, [(-3.8, -2.4), (-0.2, -2.7), (2.8, -2.2), (3.6, -0.2), (2.0, 2.0), (-2.2, 2.2), (-3.9, 0.3)], 0.39, 0.46, HAY, bottom=False)
    box_at(mb, 3.3, 2.4, 0.4, 0.75, 1.5, 0.7, WOOD_D, top=WATER_L)
    # The sleeper, curled up.
    a, ad, dark = (LION, LION_D, MANE) if animal == "lion" else (BEAR, BEAR_D, "2a231f")
    z0 = 0.44
    loft(mb, [(-1.9, -0.2, z0 + 0.4, 0.28, 0.32), (-1.4, -0.3, z0 + 0.55, 0.6, 0.55), (-0.2, -0.3, z0 + 0.6, 0.72, 0.62), (0.7, -0.15, z0 + 0.55, 0.6, 0.52), (1.3, 0, z0 + 0.45, 0.4, 0.4)], a, n=7,
         colfn=lambda s, i: ad if i in (4, 5) else a)
    # The head lying on the paws, turned to the bars.
    blob(mb, 1.65, 0.5, z0 + 0.36, 0.42, 0.42, 0.36, a, n=7, lat=2)
    if animal == "lion":
        blob(mb, 1.35, 0.35, z0 + 0.5, 0.58, 0.62, 0.62, dark, n=7, lat=2, seed=3, rough=0.1)
    else:
        blob(mb, 2.02, 0.62, z0 + 0.24, 0.18, 0.16, 0.14, "221e19", n=5, lat=2)
    for sy in (1, -1):
        blob(mb, 1.45, 0.5 + sy * 0.34, z0 + 0.74, 0.1, 0.1, 0.12, dark, n=5, lat=2)
    # Paws and the tail.
    box_at(mb, 1.8, 0.95, z0 - 0.02, z0 + 0.14, 0.7, 0.26, ad, skip=("-z",))
    box_at(mb, 1.5, -0.5, z0 - 0.02, z0 + 0.14, 0.7, 0.26, ad, skip=("-z",))
    tube(mb, (-1.9, -0.2, z0 + 0.3), (-2.5, 0.2, z0 + 0.08), 0.1, ad)
    tube(mb, (-2.5, 0.2, z0 + 0.08), (-2.2, 0.9, z0 + 0.06), 0.08, ad)
    blob(mb, -2.15, 1.0, z0 + 0.1, 0.14, 0.14, 0.09, dark, n=5, lat=2)
    # A sign on the front (a plate over the bars).
    b2(mb, -1.1, 1.1, HY - 0.04, HY, 4.15, 4.52, CREAM, skip=("-y",))


# ================================================================ THE MAIN GATE (24 x 3 x 9)
def gate(mb):
    for sx in (1, -1):
        cx = sx * 10.0
        # Pylons in stone: plinth, shaft, cap, a lantern on top (the bounds' top at 9 m).
        box_at(mb, cx, 0, 0, 0.8, 4.0, 3.0, STONE_D, skip=("-z",))
        box_at(mb, cx, 0, 0.8, 6.0, 3.4, 2.5, STONE_L, skip=("-z", "+z"))
        box_at(mb, cx, 0, 6.0, 6.5, 3.8, 2.9, STONE_D)
        cyl(mb, cx, 0, 6.5, 7.0, 1.2, 0.7, 8, STONE_D, bottom=False)
        cyl(mb, cx, 0, 7.0, 8.2, 0.45, 0.5, 8, LAMP, bottom=False)
        cyl(mb, cx, 0, 8.2, 9.0, 0.7, 0.0, 8, RUST, bottom=False)
        # A ticket window on each face, sunk 3 cm proud of the shaft.
        for sy in (1, -1):
            yf = sy * 1.28
            mb.face([(cx - 0.95, yf, 2.0), (cx + 0.95, yf, 2.0), (cx + 0.95, yf, 3.6), (cx - 0.95, yf, 3.6)], LAMP_W, hint=(0, sy, 0))
            y0, y1 = (1.25, 1.42) if sy > 0 else (-1.42, -1.25)
            b2(mb, cx - 1.15, cx + 1.15, y0, y1, 1.75, 2.0, WOOD_L, skip=("-y" if sy > 0 else "+y",))
            b2(mb, cx - 1.15, cx + 1.15, y0, y1, 3.6, 3.8, RED, skip=("-y" if sy > 0 else "+y",))
    # The double door: iron bars, closed for the night, a chain at the lock.
    for k in range(29):
        x = -7.7 + k * 0.55
        tube(mb, (x, 0, 0.0), (x, 0, 5.0 + 0.8 * math.cos((x / 7.7) * math.pi / 2)), 0.1, IRON_D)
    for z, w in ((0.4, 0.14), (2.4, 0.18), (4.8, 0.14)):
        b2(mb, -8.3, 8.3, -w / 2, w / 2, z, z + 0.14, IRON, skip=("+x", "-x"))
    b2(mb, -0.08, 0.08, -0.14, 0.14, 0.2, 5.0, RUST, skip=("-z",))
    box_at(mb, 0, -0.2, 2.2, 2.8, 0.5, 0.2, GOLD)
    # The arch: a stepped curved band over the door, with a name board (the arena lays its letters on it).
    arc = []
    for k in range(13):
        t = k / 12.0
        x = -8.3 + 16.6 * t
        arc.append((x, 5.7 + 0.9 * math.sin(math.pi * t)))
    for k in range(12):
        (xa, za), (xb, zb) = arc[k], arc[k + 1]
        c = ((xa + xb) / 2, 0, (za + zb) / 2 + 0.2)
        for y in (-0.42, 0.42):
            mb.face([(xa, y, za), (xb, y, zb), (xb, y, zb + 1.2), (xa, y, za + 1.2)], IRON, hint=(0, y, 0))
        mb.face([(xa, -0.42, za + 1.2), (xb, -0.42, zb + 1.2), (xb, 0.42, zb + 1.2), (xa, 0.42, za + 1.2)], GOLD, hint=(0, 0, 1))
        mb.face([(xa, -0.42, za), (xb, -0.42, zb), (xb, 0.42, zb), (xa, 0.42, za)], RUST, hint=(0, 0, -1))
    # An elephant silhouette in iron on the top of the arch.
    cyl(mb, 0, 0, 7.75, 8.15, 0.5, 0.3, 6, GOLD, bottom=False)


# ================================================================ THE SLEEPING ELEPHANT (9 x 5 x 3.4)
def elephant(mb):
    # Lying on her right side: the body along X, trunk and head to +X.
    pprism(mb, [(-4.5, -1.8), (-1.5, -2.5), (2.0, -2.3), (4.2, -1.0), (4.5, 1.2), (2.0, 2.5), (-1.8, 2.4), (-4.2, 1.2)], 0.0, 0.08, HAY, bottom=False)
    z = 0.06
    loft(mb, [(-3.3, -0.1, z + 0.75, 0.3, 0.45), (-2.7, -0.1, z + 1.45, 1.15, 1.3), (-1.2, -0.1, z + 1.65, 1.6, 1.62), (0.4, -0.1, z + 1.65, 1.62, 1.66), (1.6, -0.05, z + 1.4, 1.2, 1.32), (2.1, 0, z + 1.2, 0.6, 0.8)],
         ELE, n=10, colfn=lambda s, i: ELE_L if i in (2, 3) else ELE_D if i in (6, 7, 8) else ELE)
    # The head: low on the straw.
    blob(mb, 2.55, 0.25, z + 1.0, 1.0, 0.82, 0.95, ELE, n=8, lat=3)
    # Ears: flat and hanging, grey out, pink in.
    for sy in (1, -1):
        pts = [(2.3, 0.25 + sy * 0.7, z + 1.65), (1.7, 0.25 + sy * 1.3, z + 1.35), (1.45, 0.25 + sy * 1.5, z + 0.6), (1.85, 0.25 + sy * 1.25, z + 0.25), (2.3, 0.25 + sy * 0.9, z + 0.55)]
        mb.face(pts, ELE_D, hint=(-0.3, sy, 0))
        mb.face([(p[0] + 0.03, p[1] - sy * 0.03, p[2]) for p in pts], PINK, hint=(0.3, -sy, 0))
    # The trunk resting in a curl on the straw, tusks, a shut eye.
    pts = [(3.3, 0.25, z + 0.85), (3.85, 0.3, z + 0.5), (4.25, 0.4, z + 0.27), (4.4, 0.85, z + 0.2), (4.05, 1.25, z + 0.17), (3.55, 1.2, z + 0.15)]
    ws = [0.46, 0.38, 0.32, 0.26, 0.22, 0.18]
    for k in range(5):
        tube(mb, pts[k], pts[k + 1], (ws[k] + ws[k + 1]) / 2, ELE)
    for sy in (1, -1):
        tube(mb, (3.2, 0.25 + sy * 0.38, z + 0.75), (3.9, 0.25 + sy * 0.48, z + 0.34), 0.13, CREAM)
        box_at(mb, 3.1, 0.25 + sy * 0.78, z + 1.2, z + 1.26, 0.28, 0.06, BLACK)
    # Legs folded along the side, toenails.
    for (x, w) in ((-1.9, 0.7), (1.2, 0.68)):
        for sy in (1, -1):
            loft(mb, [(x - 0.6, sy * 1.6, 0.42, 0.34, 0.34), (x + 0.5, sy * 1.65, 0.38, w * 0.48, 0.3), (x + 1.0, sy * 1.65, 0.33, w * 0.42, 0.25)], ELE_D, n=6)
    tube(mb, (-3.2, -0.1, z + 0.85), (-4.0, -0.4, z + 0.25), 0.1, ELE_D)
    blob(mb, -4.05, -0.45, z + 0.18, 0.12, 0.12, 0.12, "2a2a2e", n=5, lat=2)
    # z top 3.4
    b2(mb, -0.08, 0.08, -0.14, -0.06, z + 3.26, 3.4, ELE_L)


# ================================================================ THE KIOSK (5 x 5 x 4.5; the counter on +Y)
def kiosk(mb):
    b2(mb, -1.9, 1.9, -1.6, 1.6, 0, 2.7, CREAM, skip=("-z", "+z"))
    b2(mb, -2.0, 2.0, 1.6, 1.86, 0.0, 1.05, RED, top=WOOD_L, skip=("-z", "-y"))
    mb.face([(-1.5, 1.62, 1.2), (1.5, 1.62, 1.2), (1.5, 1.62, 2.4), (-1.5, 1.62, 2.4)], LAMP, hint=(0, 1, 0))
    # Awning, stripes running down; it overhangs to the 5 m box.
    n = 16
    for i in range(n):
        a, b = math.pi / 4 + 2 * math.pi * i / n, math.pi / 4 + 2 * math.pi * (i + 1) / n
        ra, rb = 2.5 * 1.414 / max(abs(math.cos(a)) * 1.414, abs(math.sin(a)) * 1.414), 2.5 * 1.414 / max(abs(math.cos(b)) * 1.414, abs(math.sin(b)) * 1.414)
        col = RED if i % 2 else CREAM
        am = (a + b) / 2
        mb.face([(ra * math.cos(a), ra * math.sin(a), 2.5), (rb * math.cos(b), rb * math.sin(b), 2.5), (0.0, 0.0, 4.15)], col, hint=(math.cos(am), math.sin(am), 0.8))
        mb.face([(ra * math.cos(a), ra * math.sin(a), 2.5), (rb * math.cos(b), rb * math.sin(b), 2.5), (0.0, 0.0, 2.72)], ROOF, hint=(0, 0, -1))
    cyl(mb, 0, 0, 4.05, 4.2, 0.2, 0.1, 6, GOLD, bottom=False)
    blob(mb, 0, 0, 4.3, 0.2, 0.2, 0.2, GOLD, n=6, lat=2)
    # A giant ice cream on the side, and a shuttered board.
    cyl(mb, 2.22, 0.0, 0.0, 1.5, 0.05, 0.28, 6, WOOD_L, bottom=False)
    blob(mb, 2.22, 0.0, 1.7, 0.27, 0.27, 0.27, PINK, n=6, lat=2)
    b2(mb, -1.3, 1.3, -1.66, -1.6, 0.7, 2.2, WOOD_D, skip=("+y",))


# ================================================================ THE REPTILE HOUSE (24 x 14 x 6; the door on +Y)
def reptile(mb):
    HX, HY = 11.8, 6.8
    b2(mb, -HX, HX, -HY, HY, 0, 2.4, BRICK, skip=("-z", "+z"))
    # The glass storey: green plates between iron posts (the arena's glow panes lie in front, along +Y and -Y).
    b2(mb, -HX + 0.1, HX - 0.1, -HY + 0.1, HY - 0.1, 2.4, 4.2, GREEN_D, skip=("-z", "+z"))
    for sy in (1, -1):
        y0, y1 = (HY - 0.12, HY) if sy > 0 else (-HY, -HY + 0.12)
        for k in range(13):
            x = -11.4 + k * 1.9
            b2(mb, x - 0.08, x + 0.08, y0, y1, 2.4, 4.2, IRON, skip=("-z", "+z", "-y" if sy > 0 else "+y"))
    for sx in (1, -1):
        x0, x1 = (HX - 0.12, HX) if sx > 0 else (-HX, -HX + 0.12)
        for k in range(7):
            y = -6.0 + k * 2.0
            b2(mb, x0, x1, y - 0.08, y + 0.08, 2.4, 4.2, IRON, skip=("-z", "+z", "-x" if sx > 0 else "+x"))
    # The stone band and the long lantern roof over it.
    b2(mb, -HX - 0.2, HX + 0.2, -HY - 0.2, HY + 0.2, 4.2, 4.4, STONE_L)
    b2(mb, -HX - 0.2, HX + 0.2, -HY - 0.2, HY + 0.2, 2.25, 2.4, STONE_D, skip=("+z",))
    ridge = 6.0
    for sy in (1, -1):
        mb.face([(-HX, sy * HY, 4.4), (HX, sy * HY, 4.4), (HX - 3.0, 0, ridge), (-HX + 3.0, 0, ridge)], GREEN_G, hint=(0, sy, 1))
    for sx in (1, -1):
        mb.face([(sx * HX, -HY, 4.4), (sx * HX, HY, 4.4), (sx * (HX - 3.0), 0, ridge)], GREEN_G, hint=(sx, 0, 1))
    for k in range(9):
        x = -8.8 + k * 2.2
        for sy in (1, -1):
            tube(mb, (x, sy * (HY - 0.1), 4.45), (x * 0.92, sy * 0.08, ridge - 0.03), 0.1, IRON)
    tube(mb, (-HX + 3.0, 0, ridge - 0.02), (HX - 3.0, 0, ridge - 0.02), 0.14, IRON)
    # Bounds: the door's porch on +Y to the 14 m box; its roof, a snake coiled round a post at the east.
    b2(mb, -2.6, 2.6, HY, HY + 0.24, 0, 3.1, WOOD_D, skip=("-z", "-y"))
    mb.face([(-1.6, HY + 0.26, 0.0), (1.6, HY + 0.26, 0.0), (1.6, HY + 0.26, 2.7), (-1.6, HY + 0.26, 2.7)], BLACK, hint=(0, 1, 0))
    b2(mb, -12.0, 12.0, -7.0, -6.96, 1.0, 1.04, BRICK_D, skip=("+y",))
    x0 = 9.0
    cyl(mb, x0, HY + 0.1, 0, 2.6, 0.13, 0.1, 6, WOOD, bottom=False)
    pts = []
    for k in range(25):
        t = k / 24.0
        a = t * 6 * math.pi
        rr = 0.42 - 0.2 * t
        pts.append((x0 + rr * math.cos(a), HY + 0.1 + rr * math.sin(a) * 0.2, 0.3 + 2.2 * t))
    for k in range(24):
        tube(mb, pts[k], pts[k + 1], 0.11, GREEN_L if k % 3 else GOLD)
    blob(mb, pts[-1][0], pts[-1][1], pts[-1][2] + 0.06, 0.17, 0.1, 0.09, GREEN_L, n=5, lat=2)


def croc(mb):
    # Snout on +X: 5.5 long, asleep on the bank, tail curled.
    loft(mb, [(-2.75, 0.5, 0.1, 0.03, 0.04), (-1.8, 0.2, 0.2, 0.2, 0.15), (-0.8, 0, 0.34, 0.42, 0.28), (0.5, 0, 0.4, 0.55, 0.36), (1.2, 0, 0.3, 0.32, 0.25), (2.1, 0, 0.2, 0.22, 0.15), (2.75, 0, 0.17, 0.14, 0.08)],
         CROC, n=7, colfn=lambda s, i: CROC_D if i in (1, 2) else CROC)
    for k in range(12):
        x = -2.2 + k * 0.33
        w = 0.05 + 0.03 * min(k, 11 - k)
        cyl(mb, x, 0.12 if x < -1 else 0.0, 0.3 + 0.03 * min(k, 7), 0.5 + 0.06 * min(k, 5), w * 2, 0.02, 4, CROC_D, bottom=False)
    for sx, sy in ((0.5, 1), (0.5, -1), (-0.8, 1), (-0.8, -1)):
        loft(mb, [(sx - 0.2, sy * 0.6, 0.14, 0.12, 0.14), (sx + 0.4, sy * 0.72, 0.1, 0.12, 0.1)], CROC_D, n=5)
    for sy in (1, -1):
        blob(mb, 1.55, sy * 0.2, 0.46, 0.08, 0.07, 0.07, "4d5c2b", n=5, lat=2)
    # bounds top
    cyl(mb, 0.5, 0, 0.72, 0.8, 0.05, 0.0, 4, CROC_D, bottom=False)


# ================================================================ THE KEEPERS' OFFICE (22 x 16 x 6.5; the door on -Y)
def office(mb):
    HX, HY, H = 10.8, 7.8, 5.3
    DOOR = 5.0
    # Walls 0.5 thick, the south one with a door 10 m wide and 4 high.
    for sx in (1, -1):
        x0, x1 = (HX - 0.5, HX) if sx > 0 else (-HX, -HX + 0.5)
        b2(mb, x0, x1, -HY, HY, 0, H, CONC_L, skip=("-z", "+z"))
    b2(mb, -HX + 0.5, HX - 0.5, HY - 0.5, HY, 0, H, CONC_L, skip=("-z", "+z", "+x", "-x"))
    for sx in (1, -1):
        x0, x1 = (DOOR, HX - 0.5) if sx > 0 else (-HX + 0.5, -DOOR)
        b2(mb, x0, x1, -HY, -HY + 0.5, 0, H, CONC_L, skip=("-z", "+z", "+x" if sx > 0 else "-x"))
    b2(mb, -DOOR, DOOR, -HY, -HY + 0.5, 4.0, H, CONC_L, skip=("+z", "+x", "-x"))
    # Inside: the floor, 4 cm up, a desk, lockers on the back wall, a key board.
    mb.face([(-HX + 0.5, -HY + 0.5, 0.04), (HX - 0.5, -HY + 0.5, 0.04), (HX - 0.5, HY - 0.5, 0.04), (-HX + 0.5, HY - 0.5, 0.04)], CONC_D, hint=(0, 0, 1))
    for k in range(10):
        x = -9.0 + k * 2.0
        b2(mb, x - 0.45, x + 0.45, HY - 1.2, HY - 0.5, 0.04, 2.4, "4a5866" if k % 2 else "6b7380", skip=("-z", "+y"))
    b2(mb, -7.5, -3.5, 5.6, 6.3, 0.04, 1.1, WOOD, top=WOOD_L, skip=("-z",))
    b2(mb, -6.4, -5.4, 5.7, 6.2, 1.1, 1.75, IRON_D, skip=("-z",))
    b2(mb, 3.0, 7.0, HY - 0.54, HY - 0.5, 2.6, 4.0, WOOD_L, skip=("+y",))
    # Outside: the lit windows on the south front (the arena's glow panes lie on them), a band, corner pilasters.
    for sx in (1, -1):
        mb.face([(sx * 6.0, -HY - 0.02, 1.2), (sx * 9.7, -HY - 0.02, 1.2), (sx * 9.7, -HY - 0.02, 3.4), (sx * 6.0, -HY - 0.02, 3.4)], LAMP, hint=(0, -1, 0))
        for y0, y1 in ((-8.0, -7.8), (7.8, 8.0)):
            b2(mb, sx * HX - 0.2 if sx > 0 else -11.0, 11.0 if sx > 0 else -HX + 0.2, y0, y1, 0, H, BRICK_D, skip=("-z", "+z", "+y" if y0 < 0 else "-y"))
    for z0, z1 in ((0.0, 0.9),):
        b2(mb, -HX - 0.1, -DOOR - 0.0, -HY - 0.12, -HY, z0, z1, BRICK, skip=("-z", "+y"))
        b2(mb, DOOR + 0.0, HX + 0.1, -HY - 0.12, -HY, z0, z1, BRICK, skip=("-z", "+y"))
    # The roof: a slab and a low hip; a searchlight mast (a rusty stub) on the ridge.
    b2(mb, -11.0, 11.0, -8.0, 8.0, H, H + 0.25, STONE_D, top=ROOF)
    for sy in (1, -1):
        mb.face([(-10.6, sy * 7.6, H + 0.26), (10.6, sy * 7.6, H + 0.26), (6.0, 0, 6.2), (-6.0, 0, 6.2)], ROOF, hint=(0, sy, 1))
    for sx in (1, -1):
        mb.face([(sx * 10.6, -7.6, H + 0.26), (sx * 10.6, 7.6, H + 0.26), (sx * 6.0, 0, 6.2)], "2b2b30", hint=(sx, 0, 1))
    b2(mb, 3.0, 3.3, -0.15, 0.15, 6.1, 6.5, RUST, skip=("-z",))
    # A notice board and a brass plate over the door.
    b2(mb, -2.6, 2.6, -HY - 0.08, -HY, 4.2, 5.1, CREAM, skip=("+y",))


# ================================================================ THE PERIMETER, FENCES, PROPS
WALL_LEN = 124.8


def wall(mb):
    # One side of the octagon, along Y: brick below, iron above, posts every 6.24 m. Ends open.
    L = WALL_LEN / 2
    b2(mb, -0.42, 0.42, -L, L, 0, 1.7, BRICK, skip=("-z", "+y", "-y", "+z"))
    b2(mb, -0.5, 0.5, -L, L, 1.7, 1.86, STONE_L, skip=("-y", "+y", "-z"))
    b2(mb, -0.5, 0.5, -L, L, 0.0, 0.3, STONE_D, skip=("-y", "+y", "-z", "+z"))
    n = 20
    pitch = WALL_LEN / n
    for k in range(n + 1):
        y = -L + k * pitch
        y0, y1 = max(-L, y - 0.3), min(L, y + 0.3)
        b2(mb, -0.6, 0.6, y0, y1, 0.0, 2.2, STONE_D, skip=("-z", "+y" if k == n else "", "-y" if k == 0 else ""))
        cyl(mb, 0, y, 2.2, 2.6, 0.32, 0.22, 4, STONE_L, bottom=False, rot=math.pi / 4)
        cyl(mb, 0, y, 2.6, 3.0, 0.18, 0.0, 4, IRON, bottom=False, rot=math.pi / 4)
        if k < n:
            for j in range(1, 8):
                yy = y + j * pitch / 8
                tube(mb, (0, yy, 1.86), (0, yy, 2.8), 0.05, IRON_D)
                cyl(mb, 0, yy, 2.8, 2.92, 0.05, 0.0, 4, RUST, bottom=False)
            b2(mb, -0.04, 0.04, y + 0.3, y + pitch - 0.3, 2.4, 2.47, IRON, skip=("+y", "-y"))


def fence(mb):
    # A paddock rail 12 m long along Y: posts every 3 m and two rails. Ends open.
    for k in range(4):
        y = -4.5 + k * 3.0
        b2(mb, -0.15, 0.15, y - 0.13, y + 0.13, 0, 1.6, WOOD_D, skip=("-z",))
    # Bounds on the two ends: rails run the full 12 m.
    for z0, z1 in ((0.5, 0.68), (1.15, 1.33)):
        b2(mb, -0.07, 0.07, -6.0, 6.0, z0, z1, WOOD, skip=("+y", "-y"))


def tree(mb):
    cyl(mb, 0, 0, 0, 3.2, 0.42, 0.26, 6, BARK, bottom=False)
    blob(mb, 0.1, 0.0, 3.9, 2.4, 2.5, 1.7, LEAF, n=8, lat=3, seed=1, rough=0.08)
    blob(mb, 0.6, 0.5, 5.3, 1.7, 1.8, 1.3, LEAF_L, n=7, lat=3, seed=2, rough=0.08)
    blob(mb, -0.5, -0.4, 6.3, 1.1, 1.2, 1.2, LEAF_D, n=7, lat=2, seed=3, rough=0.08)


def baobab(mb):
    cyl(mb, 0, 0, 0, 2.2, 1.9, 1.75, 9, BARK, bottom=False)
    cyl(mb, 0, 0, 2.2, 4.2, 1.75, 1.2, 9, BARK_L, bottom=False)
    for k in range(7):
        a = k * 2 * math.pi / 7 + 0.3
        p1 = (2.6 * math.cos(a), 2.6 * math.sin(a), 6.0 + 0.2 * (k % 2))
        tube(mb, (0.7 * math.cos(a), 0.7 * math.sin(a), 4.1), p1, 0.5, BARK_L)
        p2 = (3.6 * math.cos(a + 0.3), 3.6 * math.sin(a + 0.3), 6.9)
        tube(mb, p1, p2, 0.25, BARK)
        blob(mb, p2[0], p2[1], 7.6, 0.4 + 0.15 * (k % 3) + 0.25, 0.4 + 0.1 * (k % 2) + 0.25, 0.6, LEAF_L, n=6, lat=2, seed=k, rough=0.1)
    blob(mb, 0, 0, 7.9, 3.0, 3.1, 1.1, LEAF, n=9, lat=2, seed=9, rough=0.05)
    cyl(mb, 4.0, 0, 7.4, 7.8, 0.05, 0.01, 4, BARK, bottom=False)
    cyl(mb, -4.0, 0, 7.4, 7.8, 0.05, 0.01, 4, BARK, bottom=False)
    cyl(mb, 0, 4.0, 7.4, 7.8, 0.05, 0.01, 4, BARK, bottom=False)
    cyl(mb, 0, -4.0, 7.4, 7.8, 0.05, 0.01, 4, BARK, bottom=False)
    cyl(mb, 0, 0, 8.95, 9.0, 0.3, 0.0, 5, LEAF, bottom=False)


def willow(mb):
    # A weeping willow for the island: a thick crooked trunk, a crown and curtains of hanging strands to the box's edge.
    cyl(mb, 0, 0, 0, 2.8, 0.7, 0.42, 7, BARK, bottom=False)
    tube(mb, (0, 0, 2.7), (0.8, 0.3, 4.6), 0.5, BARK)
    tube(mb, (0, 0, 2.7), (-0.9, -0.4, 4.3), 0.42, BARK_L)
    blob(mb, 0.1, 0.0, 6.2, 3.3, 3.3, 2.2, LEAF, n=9, lat=3, seed=6, rough=0.06)
    blob(mb, 0.2, 0.3, 7.8, 2.2, 2.2, 1.2, LEAF_L, n=8, lat=2, seed=7, rough=0.06)
    n = 28
    r = random.Random(4)
    for k in range(n):
        a = 2 * math.pi * k / n
        z0 = 5.6 + r.uniform(-0.3, 0.6)
        pts = [(3.0, z0), (4.3, z0 - 1.4), (4.85, z0 - 3.0), (5.0, r.uniform(0.9, 1.8))]
        for j in range(3):
            tube(mb, (pts[j][0] * math.cos(a), pts[j][0] * math.sin(a), pts[j][1]), (pts[j + 1][0] * math.cos(a), pts[j + 1][0] * math.sin(a), pts[j + 1][1]),
                 0.34 - 0.08 * j, LEAF if k % 2 else "4f7a44")


def giraffe(mb):
    # Standing asleep, head on the shoulder-side: body along X, neck to +X. 3.6 long, 5.5 high.
    def col(s, i):
        return GIR_D if (s + i) % 3 == 0 else GIR
    loft(mb, [(-1.1, 0, 2.55, 0.22, 0.28), (-0.7, 0, 2.6, 0.38, 0.46), (0.4, 0, 2.85, 0.42, 0.55), (0.9, 0, 3.0, 0.3, 0.42)], GIR, n=8, colfn=col)
    legs = ((-0.85, 0.24), (-0.85, -0.24), (0.55, 0.26), (0.55, -0.26))
    for lx, ly in legs:
        tube(mb, (lx, ly, 0.0), (lx, ly, 2.6), 0.16, GIR)
        cyl(mb, lx, ly, 0.0, 0.1, 0.13, 0.13, 5, BLACK, bottom=False)
    # The neck rises and bends down to +X, the head low by the knees: asleep.
    pts = [(0.8, 0, 3.0), (1.2, 0, 3.9), (1.45, 0, 4.7), (1.7, 0, 5.2), (1.95, 0, 5.0)]
    for k in range(len(pts) - 1):
        tube(mb, pts[k], pts[k + 1], 0.32 - 0.05 * k, GIR if k % 2 else GIR_D)
    loft(mb, [(1.75, 0, 5.08, 0.13, 0.18), (2.15, 0, 4.72, 0.11, 0.14), (2.55, 0, 4.38, 0.08, 0.1)], GIR, n=6)
    cyl(mb, 1.75, 0.08, 5.15, 5.5, 0.03, 0.02, 4, BLACK, bottom=False)
    cyl(mb, 1.75, -0.08, 5.15, 5.5, 0.03, 0.02, 4, BLACK, bottom=False)
    tube(mb, (-1.1, 0, 2.6), (-1.05, 0, 1.5), 0.05, GIR_D)
    b2(mb, -1.05, -1.0, -0.42, -0.4, 1.4, 1.5, GIR_D)
    b2(mb, -1.05, -1.0, 0.4, 0.42, 1.4, 1.5, GIR_D)


def flamingo(mb):
    # Asleep on one leg, the head under a wing. Body along X.
    tube(mb, (0, 0, 0), (0, 0, 1.0), 0.035, PINK_D)
    loft(mb, [(-0.34, 0, 1.15, 0.03, 0.05), (-0.12, 0, 1.15, 0.13, 0.14), (0.18, 0, 1.18, 0.14, 0.15), (0.38, 0, 1.25, 0.05, 0.06)], PINK, n=6)
    pts = [(0.38, 0, 1.25), (0.48, 0, 1.45), (0.36, 0, 1.6), (0.22, 0.06, 1.42)]
    for k in range(3):
        tube(mb, pts[k], pts[k + 1], 0.07 - 0.015 * k, PINK)
    blob(mb, 0.18, 0.08, 1.38, 0.08, 0.07, 0.06, PINK_D, n=5, lat=2)
    # bounds (0.84 x 0.5 x 1.7): a wing's tips and a crest
    for sy in (1, -1):
        mb.face([(0.18, sy * 0.12, 1.2), (-0.15, sy * 0.13, 1.22), (-0.4, sy * 0.25, 1.05), (0.05, sy * 0.22, 1.02)], PINK_D, hint=(0, sy, 0))
    tube(mb, (-0.4, 0, 1.12), (-0.42, 0, 1.7), 0.01, PINK_D)


def rock(mb):
    # A pile of savanna rock (a kopje).
    pprism(mb, [(-3.0, -1.0), (-1.8, -2.5), (1.2, -2.2), (3.0, -0.6), (2.2, 1.8), (-0.8, 2.5), (-2.7, 1.3)], 0, 1.3, "8d8478", top="7d746a", bottom=False)
    pprism(mb, [(-1.8, -0.6), (-0.8, -1.7), (1.0, -1.3), (1.9, 0.0), (1.0, 1.4), (-1.2, 1.5)], 1.3, 2.4, "7d746a", top="665c52", bottom=False)
    pprism(mb, [(-0.8, -0.4), (0.3, -0.9), (0.9, 0.2), (-0.2, 0.9)], 2.4, 3.2, "665c52", top="5b5146", bottom=False)


def hedge(mb):
    # A clipped hedge on a stone kerb: cover, 10 m long along X.
    b2(mb, -5.0, 5.0, -0.9, 0.9, 0, 0.35, STONE_D, skip=("-z", "+z"))
    b2(mb, -4.85, 4.85, -0.8, 0.8, 0.35, 1.9, LEAF, top=LEAF_L, skip=("-z",))
    for k in range(9):
        cyl(mb, -4.0 + k, 0.0, 1.9, 2.2, 0.7, 0.45, 6, LEAF_L, top=LEAF, bottom=False)


def lamp(mb):
    cyl(mb, 0, 0, 0, 0.5, 0.26, 0.2, 8, IRON_D, bottom=False)
    cyl(mb, 0, 0, 0.5, 3.9, 0.08, 0.06, 6, IRON_D, top=IRON_D, bottom=False)
    for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        tube(mb, (sx * 0.05, sy * 0.05, 3.72), (sx * 0.5, sy * 0.5, 4.0), 0.05, IRON_D)
        blob(mb, sx * 0.5, sy * 0.5, 4.2, 0.2, 0.2, 0.2, LAMP, n=6, lat=2)
    blob(mb, 0, 0, 4.4, 0.22, 0.22, 0.2, LAMP_W, n=6, lat=2)
    cyl(mb, 0, 0, 4.58, 4.6, 0.05, 0.0, 4, IRON_D, bottom=False)


PARTS = [
    ("HauntZooGround", ground, (304, 304, 2.5), 9000),
    ("HauntZooLake", lake, (77.2, 77.2, 1.815), 4000),
    ("HauntZooAquarium", aquarium, (30, 20, 8), 3500),
    ("HauntZooFish", fish, (1.4, 0.34, 0.7), 200),
    ("HauntZooShark", shark, (6, 2.8, 2), 400),
    ("HauntZooAviary", aviary, (24.16, 24.16, 16), 4500),
    ("HauntZooBird", bird, (1, 1.6, 0.55), 200),
    ("HauntZooCage", lambda mb: cage(mb, "lion"), (9, 7, 5), 2200),
    ("HauntZooCageBear", lambda mb: cage(mb, "bear"), (9, 7, 5), 2200),
    ("HauntZooGate", gate, (24, 3, 9), 1800),
    ("HauntZooElephantSleep", elephant, (9.04, 5, 3.4), 1500),
    ("HauntZooKiosk", kiosk, (5, 5, 4.5), 900),
    ("HauntZooReptile", reptile, (24, 14.06, 6.05), 2000),
    ("HauntZooCroc", croc, (5.5, 1.66, 0.8), 800),
    ("HauntZooOffice", office, (22, 16, 6.5), 1500),
    ("HauntZooWall", wall, (1.2, 125.25, 3), 3500),
    ("HauntZooFence", fence, (0.3, 12, 1.6), 200),
    ("HauntZooTree", tree, (4.87, 4.7, 7.5), 600),
    ("HauntZooBaobab", baobab, (8.17, 8.29, 9), 900),
    ("HauntZooWillow", willow, (10.18, 10.18, 9), 1000),
    ("HauntZooGiraffe", giraffe, (3.68, 0.84, 5.5), 500),
    ("HauntZooFlamingo", flamingo, (0.93, 0.5, 1.7), 150),
    ("HauntZooRock", rock, (6, 5, 3.2), 120),
    ("HauntZooHedge", hedge, (10, 1.8, 2.2), 300),
    ("HauntZooLamp", lamp, (1.34, 1.34, 4.6), 300),
]
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "HauntZoo.blend")
OUT_REPORT = os.path.join(HERE, "HauntZoo_report.json")


def main():
    A.new_scene()
    objs = []
    for key, fn, dims, _ in PARTS:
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
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    limits = {p[0]: p[3] for p in PARTS}
    bad = 0
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        off = max(abs(raw[i] - dims[i]) / dims[i] for i in range(3))
        flag = "" if off <= 0.03 and tris <= limits[key] and uv_ok else " <<<"
        bad += 1 if flag else 0
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "center": [round(v, 3) for v in rc], "tris": tris,
                    "tris_ok": tris <= limits[key], "uv_in_cells": uv_ok})
        print("PART", key, "raw", [round(v, 2) for v in raw], "dims", dims, "tris", tris, flag, flush=True)
    print("PARTS_FLAGGED", bad, flush=True)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)


if __name__ == "__main__":
    main()
