# -*- coding: utf-8 -*-
# COKEN ZEMIN map "Cam Sera": a Victorian glass greenhouse on a bright day. Parts for the code-built arena
# (SpleefMode.SpleefGreenhouse.cs): the floor cell, the central planter and its iron pedestal, the dome ribs, the palm,
# the hanging fern, the garden far below and the hills outside.
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefGreenhouse.py
# Out: Assets/_Game/Art/Resources/Party/SpleefGreenhouse*.fbx, ArtSource/Maps/SpleefGreenhouse.blend,
#      ArtSource/Maps/_build/SpleefGreenhouse_report.json
# dims (X, Y, Z) = Unity (x, z, y). Colours are palette cells (see models brief); nothing lies coplanar on anything.
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl = F.b2, F.cyl

# ---- palette cells
IRON_G = "337342"    # green-painted iron: the floor's frames
IRON_D = "2a3a47"    # dark iron: undersides, hoops, chains
WHITE = "f2f2f7"     # the white-painted dome
GOLD = "e0b030"      # finials
GLASS = "b5dfb5"     # green-tinted pane
GLASS_D = "9db08a"   # a leaf's shade on the pane
GLINT = "d2fcff"     # a glint on the pane
STONE = "b5ad98"     # curb
STONE_L = "d8d1be"   # flagstones
TILE_A, TILE_B = "c46a45", "9c4f32"  # terracotta
SOIL, SOIL_L = "403326", "5c452e"
BARK, BARK_D = "6a4a28", "211f14"
FROND, FROND_L, FROND_D = "4f8f45", "6fae59", "2f6a32"
FERN, FERN_L = "5c9e4d", "78b35e"
MOSS = "4a8442"
GRAVEL = "8c806b"
WATER = "79c3e8"
LAWN, LAWN_L = "579940", "6ead4d"
HEDGE = "2f6a32"
BRICK = "8f4230"
FLOWERS = ("e63326", "f0b8c0", "fad940", "f2f2ed", "7a4fc9", "f28c26")
HILL_A, HILL_B, HILL_C = "4c7a38", "6fa84a", "3f7a3a"


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def ring(mb, r0, z0, r1, z1, n, colfn, rot=0.0):
    """One band of a solid of revolution, its faces turned away from the axis (up where it is flat)."""
    dr, dz = r1 - r0, z1 - z0
    for i in range(n):
        t0, t1 = rot + 2 * math.pi * i / n, rot + 2 * math.pi * (i + 1) / n
        tm = (t0 + t1) / 2
        pts = [(r0 * math.cos(t0), r0 * math.sin(t0), z0), (r0 * math.cos(t1), r0 * math.sin(t1), z0),
               (r1 * math.cos(t1), r1 * math.sin(t1), z1), (r1 * math.cos(t0), r1 * math.sin(t0), z1)]
        if r1 < 1e-6:
            pts = pts[:3]
        elif r0 < 1e-6:
            pts = [pts[0], pts[2], pts[3]]
        col = colfn(i) if callable(colfn) else colfn
        # away from the solid: outwards along the band's normal
        nx, nz = dz, -dr
        if nx == 0 and nz < 0:
            nz = -nz
        mb.face(pts, col, hint=(math.cos(tm) * nx, math.sin(tm) * nx, nz))


def arc_slab(mb, r0, r1, t0, t1, seg, z0, z1, col, top=None):
    """A curved slab between two radii and two angles (a flower bed, a stone band). No bottom face."""
    top = top or col
    for i in range(seg):
        a0, a1 = t0 + (t1 - t0) * i / seg, t0 + (t1 - t0) * (i + 1) / seg
        c0, s0, c1, s1 = math.cos(a0), math.sin(a0), math.cos(a1), math.sin(a1)
        am = (a0 + a1) / 2
        mb.face([(r0 * c0, r0 * s0, z1), (r1 * c0, r1 * s0, z1), (r1 * c1, r1 * s1, z1), (r0 * c1, r0 * s1, z1)], top, hint=(0, 0, 1))
        mb.face([(r1 * c0, r1 * s0, z0), (r1 * c1, r1 * s1, z0), (r1 * c1, r1 * s1, z1), (r1 * c0, r1 * s0, z1)], col,
                hint=(math.cos(am), math.sin(am), 0))
        mb.face([(r0 * c0, r0 * s0, z0), (r0 * c1, r0 * s1, z0), (r0 * c1, r0 * s1, z1), (r0 * c0, r0 * s0, z1)], col,
                hint=(-math.cos(am), -math.sin(am), 0))
    for t, sgn in ((t0, -1), (t1, 1)):
        c, s = math.cos(t), math.sin(t)
        mb.face([(r0 * c, r0 * s, z0), (r1 * c, r1 * s, z0), (r1 * c, r1 * s, z1), (r0 * c, r0 * s, z1)], col,
                hint=(-s * sgn, c * sgn, 0))


# ================= The floor cell, 8 x 8 x 1: four panes of green glass in a green iron frame =================

def cell(mb):
    z_g, z_t = 0.93, 1.0  # the glass, 7 cm under the frame's top
    o, m = 3.6, 0.2       # frame border inner edge; half a mullion
    # The body below the glass: its top is the panes and the bars cover the rest.
    b2(mb, -4, 4, -4, 4, 0, z_g, IRON_D, skip=("+z",))
    # The panes (each the glass top of the body).
    for x0, x1 in ((-o, -m), (m, o)):
        for y0, y1 in ((-o, -m), (m, o)):
            mb.face([(x0, y0, z_g), (x1, y0, z_g), (x1, y1, z_g), (x0, y1, z_g)], GLASS, hint=(0, 0, 1))
    # The bars: the two long sides, then the short pieces between them (nothing overlaps), no bottoms.
    b2(mb, -4, -o, -4, 4, z_g, z_t, IRON_G, skip=("-z",))
    b2(mb, o, 4, -4, 4, z_g, z_t, IRON_G, skip=("-z",))
    b2(mb, -m, m, -o, o, z_g, z_t, IRON_G, skip=("-z",))
    for x0, x1 in ((-o, -m), (m, o)):
        b2(mb, x0, x1, o, 4, z_g, z_t, IRON_G, skip=("-z",))
        b2(mb, x0, x1, -4, -o, z_g, z_t, IRON_G, skip=("-z",))
        b2(mb, x0, x1, -m, m, z_g, z_t, IRON_G, skip=("-z",))
    # A glint across two panes, a palm leaf's shade on another: 4 and 8 mm over the glass, never overlapping.
    gz = z_g + 0.004
    for cx, cy in ((-1.9, 1.9), (1.9, -1.9)):
        pts = [(cx - 1.2, cy - 1.45), (cx - 0.5, cy - 1.45), (cx + 1.2, cy + 1.45), (cx + 0.5, cy + 1.45)]
        mb.face([(p[0], p[1], gz) for p in pts], GLINT, hint=(0, 0, 1))
    lz = z_g + 0.004
    cx, cy = 1.9, 1.9
    for k in range(5):
        a = 0.5 + k * 0.42
        c, s = math.cos(a), math.sin(a)
        pts = [(cx - 1.0 + 0.1 * -s, cy - 1.0 + 0.1 * c), (cx - 1.0 + 2.2 * c, cy - 1.0 + 2.2 * s), (cx - 1.0 - 0.1 * -s, cy - 1.0 - 0.1 * c)]
        pts = [(min(max(p[0], m + 0.05), o - 0.05), min(max(p[1], m + 0.05), o - 0.05)) for p in pts]
        mb.face([(p[0], p[1], lz + k * 0.004) for p in pts], GLASS_D, hint=(0, 0, 1))


# ================= The planter: 14 across, 1.5 high: a stone curb, a tiled bump, a mound of earth =================
# The profile is the collider's (SpleefMode.SpleefGreenhouse.cs, PlanterProfile): r 7 at 0, r 5 at 0.7, r 2 at 1.5.

def planter(mb):
    n = 24
    ring(mb, 7.0, 0.0, 6.7, 0.28, n, STONE)
    ring(mb, 6.7, 0.28, 5.15, 0.646, n, lambda i: TILE_A if i % 2 == 0 else TILE_B)
    ring(mb, 5.15, 0.646, 4.85, 0.74, n, IRON_G)
    ring(mb, 4.85, 0.74, 3.4, 1.127, n, lambda i: SOIL if i % 3 else SOIL_L)
    ring(mb, 3.4, 1.127, 2.0, 1.5, n, lambda i: SOIL_L if i % 3 else SOIL)
    ring(mb, 2.0, 1.5, 0.0, 1.5, n, SOIL)
    j = J(5)
    # Moss tufts in the earth (their feet in it), brass studs along the tiles.
    for k in range(18):
        a = k * 2 * math.pi / 18 + j(-0.1, 0.1)
        r = j(3.0, 4.5)
        z = 0.74 + (4.85 - r) * 0.267  # the slope here
        x, y = r * math.cos(a), r * math.sin(a)
        cyl(mb, x, y, z - 0.08, min(z + j(0.22, 0.34), 1.46), j(0.3, 0.42), 0.0, 5, MOSS, bottom=False, rot=j(0, 1))
    for k in range(12):
        a = (k + 0.5) * 2 * math.pi / 12
        r = 6.0
        z = 0.28 + (6.7 - r) * 0.2361
        x, y = r * math.cos(a), r * math.sin(a)
        cyl(mb, x, y, z - 0.05, z + 0.09, 0.2, 0.1, 6, GOLD, bottom=False)


# ================= The pedestal: 28 high, the iron column that holds the planter over the garden =================

def pedestal(mb):
    n = 16
    prof = [(3.4, 0.0, STONE), (3.4, 1.0, STONE), (2.6, 1.4, IRON_G), (2.0, 2.2, IRON_D), (1.8, 21.0, IRON_G), (2.15, 21.6, GOLD),
            (2.5, 22.2, IRON_D), (6.9, 28.0, IRON_G)]
    for k in range(len(prof) - 1):
        r0, z0, _ = prof[k]
        r1, z1, c1 = prof[k + 1]
        ring(mb, r0, z0, r1, z1, n, c1)
    # Flutes up the column, four-sided ribs standing a hand's width proud of it.
    for k in range(8):
        a = (k + 0.5) * 2 * math.pi / 8
        for z0, z1 in ((3.0, 11.0), (12.0, 20.0)):
            x, y = 1.82 * math.cos(a), 1.82 * math.sin(a)
            cyl(mb, x, y, z0, z1, 0.2, 0.16, 4, IRON_D, rot=a, bottom=False)
    # Scrolled brackets under the bowl.
    for k in range(8):
        a = k * 2 * math.pi / 8
        c, s = math.cos(a), math.sin(a)
        F.beam(mb, (2.3 * c, 2.3 * s, 19.0), (5.4 * c, 5.4 * s, 26.4), 0.34, WHITE)


# ================= The dome ribs: 270 across, 100 high, no collider =================
# Foot at z 0 (the garden), wall to the eave at z 36, an ellipse from there to the lantern ring (r 14) at z 92.
DOME_R, EAVE_Z, CROWN_Z = 135.0, 36.0, 92.0


def dome_z(r):
    return EAVE_Z + (CROWN_Z - EAVE_Z) * math.sqrt(max(0.0, 1.0 - (r / DOME_R) ** 2)) / math.sqrt(1.0 - (14.0 / DOME_R) ** 2)


def sweep(mb, rings, col, closed=False):
    """A tube through rings of equally many points (no end caps: the ends sit inside something else)."""
    m = len(rings)
    last = m if closed else m - 1
    for i in range(last):
        a, b = rings[i], rings[(i + 1) % m]
        k = len(a)
        cen = tuple((sum(p[q] for p in a) + sum(p[q] for p in b)) / (2 * k) for q in range(3))
        for e in range(k):
            f = (e + 1) % k
            mb.face([a[e], a[f], b[f], b[e]], col, away=cen)


def rib_ring(r, z, a, w, t, nr, nz):
    """A rib's cross-section at (r, z) on azimuth a: w across, t deep inwards along (nr, nz)."""
    c, s = math.cos(a), math.sin(a)
    tx, ty = -s * w / 2, c * w / 2
    ox, oy, oz = c * r, s * r, z
    ix, iy, iz = ox - c * nr * t, oy - s * nr * t, oz - nz * t
    return [(ox + tx, oy + ty, oz), (ox - tx, oy - ty, oz), (ix - tx, iy - ty, iz), (ix + tx, iy + ty, iz)]


def frame(mb):
    ribs = 24
    wide, deep = 0.9, 1.5
    # (r, z, outward normal in the r-z plane) down each rib: wall, then the ellipse
    path = [(DOME_R, 0.0, 1.0, 0.0), (DOME_R, 12.0, 1.0, 0.0), (DOME_R, 24.0, 1.0, 0.0), (DOME_R, EAVE_Z, 1.0, 0.0)]
    rs = [DOME_R - 2, 131, 126, 118, 108, 96, 82, 68, 54, 40, 27, 14]
    for r in rs:
        # the ellipse's normal points up and out: (dz/dr negated, 1)
        e = 1.0
        dz = dome_z(r - e) - dome_z(min(r + e, DOME_R))
        ln = math.hypot(dz, 2 * e)
        path.append((r, dome_z(r), dz / ln, 2 * e / ln))
    for k in range(ribs):
        a = k * 2 * math.pi / ribs
        sweep(mb, [rib_ring(r, z, a, wide, deep, nr, nz) for r, z, nr, nz in path], WHITE)
    # Purlins: rings round the dome, slimmer than the ribs and inside their depth, so no face meets a rib's in a plane.
    segs = 48
    for r, z, nr, nz, col in ((DOME_R, 13.0, 1.0, 0.0, WHITE), (DOME_R, 25.0, 1.0, 0.0, WHITE), (DOME_R, EAVE_Z - 0.4, 1.0, 0.0, IRON_G)):
        loop = []
        for i in range(segs):
            a = i * 2 * math.pi / segs
            loop.append(rib_ring(r - 0.3, z, a, 0.7, 0.8, nr, nz))
            # the section stands across the azimuth: re-lay it upright along z
            c, s = math.cos(a), math.sin(a)
            ro, ri = r - 0.3, r - 1.1
            loop[-1] = [(ro * c, ro * s, z + 0.35), (ri * c, ri * s, z + 0.35), (ri * c, ri * s, z - 0.35), (ro * c, ro * s, z - 0.35)]
        sweep(mb, loop, col, closed=True)
    for r in (118.0, 96.0, 68.0, 40.0):
        z = dome_z(r)
        loop = []
        for i in range(segs):
            a = i * 2 * math.pi / segs
            c, s = math.cos(a), math.sin(a)
            ro, ri = r - 0.2, r - 1.0
            loop.append([(ro * c, ro * s, z - 0.2), (ri * c, ri * s, z - 0.2), (ri * c, ri * s, z - 0.9), (ro * c, ro * s, z - 0.9)])
        sweep(mb, loop, IRON_G if r == 96.0 else WHITE, closed=True)
    # Gothic arches between the ribs under the eave.
    for k in range(ribs):
        a0 = k * 2 * math.pi / ribs
        a1 = (k + 1) * 2 * math.pi / ribs
        rings = []
        for i in range(7):
            t = i / 6
            a = a0 + (a1 - a0) * t
            z = EAVE_Z - 1.0 - 6.5 * (2 * abs(t - 0.5)) ** 2
            c, s = math.cos(a), math.sin(a)
            ro, ri = DOME_R - 0.5, DOME_R - 1.0
            rings.append([(ro * c, ro * s, z + 0.22), (ri * c, ri * s, z + 0.22), (ri * c, ri * s, z - 0.22), (ro * c, ro * s, z - 0.22)])
        sweep(mb, rings, WHITE)
    # The lantern on top: ring, little columns, a cap and a gold finial, top at z 100.
    zr = CROWN_Z
    ring(mb, 15.0, zr - 0.8, 15.0, zr + 0.6, 24, IRON_G)
    ring(mb, 15.0, zr + 0.6, 12.2, zr + 0.6, 24, WHITE)
    ring(mb, 12.2, zr + 0.6, 12.2, zr - 0.8, 24, IRON_G)
    for k in range(12):
        a = (k + 0.5) * 2 * math.pi / 12
        cyl(mb, 13.4 * math.cos(a), 13.4 * math.sin(a), zr + 0.5, zr + 4.1, 0.3, 0.3, 4, WHITE, bottom=False, rot=a)
    ring(mb, 14.6, zr + 4.0, 7.0, zr + 6.4, 24, lambda i: WHITE if i % 2 == 0 else IRON_G)
    ring(mb, 7.0, zr + 6.4, 1.0, zr + 7.2, 12, WHITE)
    ring(mb, 1.0, zr + 7.2, 0.0, zr + 8.0, 8, GOLD)


# ================= The palm: 12 across, 15 high =================

def frond(mb, x, y, z, a, L, rise, droop, w, cols):
    c, s = math.cos(a), math.sin(a)
    px, py = -s, c
    stations = [(0.0, 0.14, 0.0), (0.3, 1.0, rise), (0.62, 0.8, rise * 0.75), (0.85, 0.45, rise * 0.15 - droop * 0.55), (1.0, 0.0, -droop)]
    for i in range(len(stations) - 1):
        (t0, w0, h0), (t1, w1, h1) = stations[i], stations[i + 1]
        a0 = (x + c * L * t0, y + s * L * t0, z + h0)
        a1 = (x + c * L * t1, y + s * L * t1, z + h1)
        for side in (1, -1):
            # each half of the blade hangs from the midrib, its edge a little lower: a fold, not one flat sheet
            e0 = (a0[0] + px * w * w0 * side, a0[1] + py * w * w0 * side, a0[2] - 0.22 * w0)
            e1 = (a1[0] + px * w * w1 * side, a1[1] + py * w * w1 * side, a1[2] - 0.22 * w1)
            col = cols[(i + (side > 0)) % len(cols)]
            quad = [a0, a1, e1, e0] if w1 > 0 else [a0, a1, e0]
            mb.face(quad, col, hint=(0, 0, 1))
            mb.face(list(reversed(quad)), F.shade(col, 0.8), hint=(0, 0, -1))


def palm(mb):
    j = J(19)
    segs = 11
    H = 11.4
    lean = 0.45
    pts = [(lean * math.sin(math.pi * i / segs), 0.0, H * i / segs) for i in range(segs + 1)]  # S-bow; foot and crown on the axis
    n = 8
    for i in range(segs):
        (x0, y0, z0), (x1, y1, z1) = pts[i], pts[i + 1]
        r0 = 0.62 - 0.26 * i / segs + (0.34 * (1 - i / 2) if i < 2 else 0.0)
        r1 = 0.62 - 0.26 * (i + 1) / segs + (0.34 * (1 - (i + 1) / 2) if i + 1 < 2 else 0.0)
        r1b = r1 * 1.14
        col = BARK if i % 2 == 0 else BARK_D
        for k in range(n):
            m = (k + 1) % n
            t0, t1 = 2 * math.pi * k / n, 2 * math.pi * m / n
            mb.face([(x0 + r0 * math.cos(t0), y0 + r0 * math.sin(t0), z0), (x0 + r0 * math.cos(t1), y0 + r0 * math.sin(t1), z0),
                     (x1 + r1b * math.cos(t1), y1 + r1b * math.sin(t1), z1), (x1 + r1b * math.cos(t0), y1 + r1b * math.sin(t0), z1)], col,
                    away=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    tx, ty, tz = pts[-1]
    cyl(mb, tx, ty, tz - 0.25, tz + 0.5, 0.5, 0.18, 8, FROND_D)
    # Two tiers of big fronds: each starts on its own point of the crown, at its own height, so no two share a plane.
    fronds = 15
    for k in range(fronds):
        a = 2 * math.pi * k / fronds + j(-0.1, 0.1)
        tier = k % 2
        bx, by = tx + 0.22 * math.cos(a), ty + 0.22 * math.sin(a)
        L = (5.4 if tier else 4.6) + j(-0.2, 0.2)
        cols = (FROND, FROND_L) if k % 3 else (FROND_D, FROND)
        frond(mb, bx, by, tz + 0.18 + 0.03 * k, a, L, 1.5 + 0.9 * (1 - tier) + j(0, 0.3), 2.2 + 1.5 * tier + j(0, 0.4), 0.75, cols)
    for k in range(5):
        a = 2 * math.pi * k / 5 + 0.3
        cyl(mb, tx + 0.42 * math.cos(a), ty + 0.42 * math.sin(a), tz - 0.85, tz - 0.25, 0.1, 0.2, 6, "c99a12")


# ================= The fern: 4 across, 2.6 high: a wire basket of moss with fronds spilling out =================

def fern(mb):
    j = J(23)
    # The basket: a bowl of moss, iron hoops round it a hair proud.
    ring(mb, 0.15, 0.0, 0.0, 0.0, 8, MOSS)
    ring(mb, 0.15, 0.0, 0.6, 0.35, 10, MOSS)
    ring(mb, 0.6, 0.35, 0.85, 0.85, 10, MOSS)
    ring(mb, 0.85, 0.85, 0.0, 0.92, 10, SOIL_L)
    for z, r in ((0.3, 0.6), (0.72, 0.84)):
        rr = r + 0.01
        ring(mb, rr + 0.02, z - 0.03, rr + 0.02, z + 0.03, 10, IRON_D)
        ring(mb, rr + 0.02, z + 0.03, rr - 0.06, z + 0.03, 10, IRON_D)
    # Fronds: long ones arching out and drooping past the rim, short upright ones in the middle.
    n = 13
    for k in range(n):
        a = 2 * math.pi * k / n + j(-0.12, 0.12)
        long_one = k % 3 != 0
        L = j(1.2, 1.3) if long_one else j(0.55, 0.75)
        rise = j(0.65, 1.0) if long_one else j(1.1, 1.3)
        droop = j(0.5, 0.75) if long_one else -0.5
        x, y = 0.18 * math.cos(a), 0.18 * math.sin(a)
        frond(mb, x, y, 0.94 + 0.012 * k, a, L, rise, droop, 0.26, (FERN, FERN_L))


# ================= The garden far below: 272 across, 16 high =================
# Its gravel floor at z 6 (y -28 in the game), the skirt under it reaching down through the lawn outside.
FLOOR_Z = 6.0


def garden(mb):
    n = 48
    Rg = 136.0  # the plinth under the ribs (r 133.5-135), hiding their feet
    # Skirt and brick plinth at the rim (the dome's ribs stand on it), gravel inside.
    ring(mb, Rg, 0.0, Rg, FLOOR_Z + 2.5, n, BRICK)
    ring(mb, Rg, FLOOR_Z + 2.5, Rg - 2.6, FLOOR_Z + 3.0, n, WHITE)
    ring(mb, Rg - 2.6, FLOOR_Z + 3.0, Rg - 2.6, FLOOR_Z - 0.3, n, BRICK)
    ring(mb, Rg - 2.6, FLOOR_Z, 0.0, FLOOR_Z, n, GRAVEL)
    j = J(31)
    # The lily pond round the column: stone rim, water sunk under the rim, pads on it.
    arc_slab(mb, 24.0, 27.5, 0.0, 2 * math.pi, 28, FLOOR_Z - 0.1, FLOOR_Z + 0.9, STONE, top=STONE_L)
    ring(mb, 24.0, FLOOR_Z + 0.42, 0.0, FLOOR_Z + 0.42, 28, WATER)
    for k in range(16):
        a, r = j(0, 2 * math.pi), j(7.0, 21.0)
        x, y = r * math.cos(a), r * math.sin(a)
        d = j(1.0, 1.9)
        # no two pads at one height: they may overlap
        cyl(mb, x, y, FLOOR_Z + 0.42 - 0.02, FLOOR_Z + 0.48 + k * 0.004, d, d, 7, HEDGE if k % 2 else LAWN, bottom=False, rot=j(0, 1))
        if k % 3 == 0:
            cyl(mb, x, y, FLOOR_Z + 0.46 + k * 0.004, FLOOR_Z + 0.95, 0.5, 0.15, 5, FLOWERS[1], bottom=False, rot=j(0, 1))
    # A flagstone ring, then 8 raised beds, a path ring, 12 raised beds.
    arc_slab(mb, 27.5, 36.0, 0.0, 2 * math.pi, 28, FLOOR_Z - 0.1, FLOOR_Z + 0.25, STONE, top=STONE_L)
    arc_slab(mb, 70.0, 78.0, 0.0, 2 * math.pi, 32, FLOOR_Z - 0.1, FLOOR_Z + 0.25, STONE, top=STONE_L)

    def bed(r0, r1, t0, t1, seg, seed):
        arc_slab(mb, r0, r1, t0, t1, seg, FLOOR_Z - 0.1, FLOOR_Z + 1.3, BRICK, top=LAWN if seed % 2 else LAWN_L)
        q = J(seed)
        rm = (r0 + r1) / 2
        # A clipped hedge along the bed's outer curve (standing proud, its feet in the bed).
        arc_slab(mb, r1 - 3.4, r1 - 1.0, t0 + 0.02, t1 - 0.02, seg, FLOOR_Z + 1.2, FLOOR_Z + 3.3, HEDGE, top=FROND)
        # Flower clusters and round shrubs in the rest.
        for _ in range(int((r1 - r0) * (t1 - t0) * rm / 170) + 5):
            t = q(t0 + 0.04, t1 - 0.04)
            r = q(r0 + 1.6, r1 - 4.6)
            x, y = r * math.cos(t), r * math.sin(t)
            d = q(0.9, 1.7)
            col = FLOWERS[int(q(0, len(FLOWERS) - 0.001))]
            cyl(mb, x, y, FLOOR_Z + 1.2, FLOOR_Z + 1.3 + q(0.5, 1.2), d, d * 0.55, 5, col, bottom=False, rot=q(0, 1))
        for _ in range(2):
            t = q(t0 + 0.06, t1 - 0.06)
            r = q(r0 + 2.4, r1 - 5.5)
            x, y = r * math.cos(t), r * math.sin(t)
            h = q(3.5, 7.0)
            cyl(mb, x, y, FLOOR_Z + 1.2, FLOOR_Z + 1.2 + h * 0.5, q(1.4, 2.0), q(2.4, 3.0), 7, FROND_D, bottom=False)
            cyl(mb, x, y, FLOOR_Z + 1.2 + h * 0.5, FLOOR_Z + 1.2 + h, q(2.4, 3.0), 0.0, 7, FROND, bottom=False)

    for k in range(8):
        t0 = k * 2 * math.pi / 8 + 0.06
        t1 = (k + 1) * 2 * math.pi / 8 - 0.06
        bed(38.0, 68.0, t0, t1, 5, 100 + k)
    for k in range(12):
        t0 = k * 2 * math.pi / 12 + 0.045
        t1 = (k + 1) * 2 * math.pi / 12 - 0.045
        bed(80.0, 128.0, t0, t1, 5, 200 + k)
    # A tall finial so the piece fills its 16 m: urns on the plinth at each rib.
    for k in range(12):
        a = (k + 0.5) * 2 * math.pi / 12
        x, y = 129.0 * math.cos(a), 129.0 * math.sin(a)
        cyl(mb, x, y, FLOOR_Z - 0.1, FLOOR_Z + 2.4, 1.0, 0.6, 8, STONE, bottom=False)
        cyl(mb, x, y, FLOOR_Z + 2.4, FLOOR_Z + 4.0, 0.6, 1.5, 8, TILE_A, top=SOIL)
        cyl(mb, x, y, FLOOR_Z + 3.9, FLOOR_Z + 10.0, 1.3, 0.0, 6, FROND, bottom=False, rot=a)


# ================= The hills outside: a ring 1100 across, 60 high, nothing inside r 430 =================

def hills(mb):
    j = J(47)
    n = 18
    for k in range(n):
        a = k * 2 * math.pi / n + j(-0.05, 0.05)
        r = j(470.0, 500.0)
        cx, cy = r * math.cos(a), r * math.sin(a)
        w = j(46.0, 50.0)
        h = 60.0 if k == 4 else j(30.0, 56.0)
        col = HILL_A if k % 2 else HILL_C
        prof = [(w, -2.0), (w * 0.72, h * 0.42), (w * 0.34, h * 0.86)]
        for i in range(len(prof) - 1):
            r0, z0 = prof[i]
            r1, z1 = prof[i + 1]
            for e in range(8):
                t0, t1 = 2 * math.pi * e / 8 + k, 2 * math.pi * (e + 1) / 8 + k
                tm = (t0 + t1) / 2
                pts = [(cx + r0 * math.cos(t0), cy + r0 * math.sin(t0), z0), (cx + r0 * math.cos(t1), cy + r0 * math.sin(t1), z0),
                       (cx + r1 * math.cos(t1), cy + r1 * math.sin(t1), z1), (cx + r1 * math.cos(t0), cy + r1 * math.sin(t0), z1)]
                mb.face(pts, col if e % 2 else HILL_B, hint=(math.cos(tm), math.sin(tm), 0.6))
        cyl(mb, cx, cy, h * 0.86, h, w * 0.34, w * 0.05, 8, HILL_B, rot=k, bottom=False)
        # A few dark trees on the slopes.
        for t in range(3):
            ta, tr = j(0, 2 * math.pi), j(w * 0.8, w * 1.05)
            tx, ty = cx + tr * math.cos(ta), cy + tr * math.sin(ta)
            cyl(mb, tx, ty, -2.0, j(12.0, 22.0), j(4.5, 7.0), 0.0, 5, HEDGE, bottom=False, rot=j(0, 1))


PARTS = [
    ("SpleefGreenhouseCell", cell, (8, 8, 1), 700),
    ("SpleefGreenhousePlanter", planter, (14, 14, 1.5), 1500),
    ("SpleefGreenhousePedestal", pedestal, (13.8, 13.8, 28), 1500),
    ("SpleefGreenhouseFrame", frame, (270, 270, 100), 9000),
    ("SpleefGreenhousePalm", palm, (11, 11, 14.6), 1500),
    ("SpleefGreenhouseFern", fern, (2.8, 2.8, 2.3), 1500),
    ("SpleefGreenhouseGarden", garden, (272, 272, 16), 9000),
    ("SpleefGreenhouseHills", hills, (1070, 1065, 62), 3000),
]
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SpleefGreenhouse.blend")
OUT_REPORT = os.path.join(HERE, "SpleefGreenhouse_report.json")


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
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 2) for v in raw], "tris": tris,
                    "tris_ok": tris <= limits[key], "uv_in_cells": uv_ok})
        print("PART", key, "raw", [round(v, 2) for v in raw], "dims", dims, "tris", tris, "uv", uv_ok, flush=True)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)


if __name__ == "__main__":
    main()
