# -*- coding: utf-8 -*-
# DerbySkate.py - DEMOLITION DERBY: "Kaykay Parki" (parts and layout for DerbyMode.DerbySkate.cs).
# A seaside concrete skate park on a sunny Californian afternoon: a big central bowl (-3 m), two kidney bowls in opposite
# corners, a spine ramp between each kidney and the big bowl, rails and palm planters on the open deck.
#
# Run:  blender -b --factory-startup --python ArtSource/Maps/_build/DerbySkate.py
# Out:  Assets/_Game/Art/Resources/Party/DerbySkate<Part>.fbx, ArtSource/Maps/DerbySkate.blend,
#       ArtSource/Maps/_build/DerbySkate_report.json,
#       Assets/_Game/Scripts/Runtime/Modes/Party/DerbySkateLayout.cs (GENERATED: the ground collider, the placements)
#
# The ground collider is the very same rings and grids the models are made of, written out by this script, so the
# wheels are on what is drawn. Conventions: Blender (x, y, z) = Unity local (x, z, y); a Unity yaw turns local +Z toward
# +X: world x = x cos + z sin, world z = -x sin + z cos.
import bpy, math, os, sys, json, random
from mathutils.geometry import delaunay_2d_cdt
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "DerbySkate.blend")
OUT_REPORT = os.path.join(HERE, "DerbySkate_report.json")
OUT_CS = os.path.join(BASE, "Assets", "_Game", "Scripts", "Runtime", "Modes", "Party", "DerbySkateLayout.cs")

# ---------------------------------------------------------------- the layout (metres, local to the arena's centre)
HX, HZ, CHAMFER = 78.0, 54.0, 16.0          # the wall's inner face: a chamfered rectangle
DECK_X, DECK_Z = 80.0, 56.0                 # the deck reaches under the wall
BIG_A, BIG_B, BIG_D, BIG_FLOOR = 28.0, 25.0, 3.0, 0.53   # big bowl: rim semi-axes, depth, floor's scale of the rim
KID_RC, KID_R, KID_L, KID_D, KID_ANG = 26.0, 11.0, 7.0, 1.8, math.radians(28.0)  # kidney: centre-line arc, half width, slope run, depth
KID_POS = (58.0, 30.0)                      # first kidney (the other is its point mirror)
KID_YAW = math.degrees(math.atan2(KID_POS[0], KID_POS[1]))  # its local +Z pointing away from the bowl
SPINE_R = 39.0                              # spine's distance from the centre along the line to the kidney
SPINE_H, SPINE_LEN, SPINE_HIP = 1.93, 20.0, 4.0
SPINE_PLATEAU, SPINE_CREST_R, SPINE_TOE_R, SPINE_THETA = 0.5, 4.0, 3.0, math.radians(31.0)
SINK = 0.01                                 # parts standing on the deck sink this far into it
COPING = 0.12

SPAWNS = [(-30, 40), (30, -40), (-60, 20), (60, -20), (0, 40), (0, -40), (-45, 30), (45, -30),
          (-66, -2), (66, 2), (-16, 45), (16, -45)]
# Rails: x, z, yaw (they run along their local Z). Planters: x, z. Both point-mirrored.
# Each start's straight line to the middle stays clear of them (check_layout).
RAILS = [(-30, 28, -47.0), (-50, 40, 115.0), (-54, 10, 15.0), (-6, 47, 90.0)]
PLANTERS = [(-38, 18.4), (-68, 34), (-36, 46), (-68, 6)]

# ---------------------------------------------------------------- palette cells
CON = ["#C8C7C0", "#D0CFC8", "#C0C0C0", "#B9B8B0"]
CON_L = "#D9D9D3"
CON_D = "#9A9A94"
JOINT = "#7A7C74"
TILE = "#3380BF"
TILE_L = "#58A6B8"
STEEL = "#C9CDD2"
STEEL_D = "#8E949B"
ORANGE = "#FF731A"
PINK = "#D64C6B"
YELLOW = "#FAD940"
TEAL = "#4AA58E"
PURPLE = "#7A4FC9"
SAND = "#E6D3A8"
BARK = ["#7A5A30", "#8A6A38"]
FROND = ["#4F8F45", "#5C9E4D", "#3A7A3A"]
NUT = "#6A4A28"
SOIL = "#403326"
CREAM = "#F0E6D0"
BUTTER = "#F3E3A0"
SKY = "#8CBFE6"
ROOF = "#C46A45"
GLASS = "#3B4F60"
WOOD = ["#B07A45", "#C48D55", "#9E7A4C"]
PILE = "#5A4332"
WHITE = "#F2F2ED"
RED = "#E63326"
BLUE = "#2A5FA8"
W_RED = "#CC1F1A"
W_YEL = "#F5CC1A"
W_BLU = "#264CB2"
W_WHT = "#E6E6EA"
DARK = "#333338"
GULL = "#EFEFEA"

FONT = {"S": "111100111001111", "K": "101101110101101", "8": "111101111101111", "A": "111101111101101",
        "Y": "101101111010010", "P": "111101111100100", "R": "111101110101101", "I": "111010010010111"}


def yaw_xf(p, yaw, at):
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    return (at[0] + p[0] * c + p[1] * s, at[1] - p[0] * s + p[1] * c)


# ---------------------------------------------------------------- the shapes: rings of (x, y, z), rim first
def cos_drop(u, depth):
    return -depth * (1.0 - math.cos(math.pi * max(0.0, min(1.0, u)))) / 2.0


BIG_N = 48
BIG_US = [0.0, 0.08, 0.17, 0.28, 0.4, 0.52, 0.64, 0.76, 0.88, 1.0]


def big_ring(scale, z):
    return [(BIG_A * scale * math.cos(2 * math.pi * i / BIG_N), BIG_B * scale * math.sin(2 * math.pi * i / BIG_N), z) for i in range(BIG_N)]


def big_rings():
    """The collider's rings. The last is the floor's middle (collapsed to a point)."""
    rings = [big_ring(1.0 - (1.0 - BIG_FLOOR) * u, cos_drop(u, BIG_D)) for u in BIG_US]
    for s in (0.36, 0.2, 0.0):
        rings.append(big_ring(s, -BIG_D))
    return rings


KID_N1, KID_N2 = 18, 8


def kid_ring(r, z):
    """A loop at distance r from the kidney's centre-line arc (its centre at (0, -RC)): r = 0 is the arc itself."""
    a = KID_ANG
    pts = []

    def P(rad, ang):
        return (rad * math.sin(ang), -KID_RC + rad * math.cos(ang), z)

    for i in range(KID_N1 + 1):
        pts.append(P(KID_RC + r, -a + 2 * a * i / KID_N1))
    for j in range(1, KID_N2):  # the cap at +a: from the outer side round to the inner
        ph = math.pi * j / KID_N2
        c = P(KID_RC, a)
        rad = (math.sin(a), math.cos(a))
        tan = (math.cos(a), -math.sin(a))
        pts.append((c[0] + r * (rad[0] * math.cos(ph) + tan[0] * math.sin(ph)),
                    c[1] + r * (rad[1] * math.cos(ph) + tan[1] * math.sin(ph)), z))
    for i in range(KID_N1, -1, -1):
        pts.append(P(KID_RC - r, -a + 2 * a * i / KID_N1))
    for j in range(1, KID_N2):  # the cap at -a: from the inner side round to the outer
        ph = math.pi * j / KID_N2
        c = P(KID_RC, -a)
        rad = (math.sin(-a), math.cos(-a))
        tan = (-math.cos(a), -math.sin(a))
        pts.append((c[0] + r * (-rad[0] * math.cos(ph) + tan[0] * math.sin(ph)),
                    c[1] + r * (-rad[1] * math.cos(ph) + tan[1] * math.sin(ph)), z))
    return pts


KID_US = [0.0, 0.1, 0.22, 0.36, 0.5, 0.64, 0.78, 0.9, 1.0]


def kid_rings():
    rings = [kid_ring(KID_R - KID_L * u, cos_drop(u, KID_D)) for u in KID_US]
    for r in (2.0, 0.0):
        rings.append(kid_ring(r, -KID_D))
    return rings


def spine_profile(x):
    """Height (0 .. 1 of SPINE_H in effect, in metres at H = SPINE_H) at x metres from the crest line."""
    x = abs(x)
    th = SPINE_THETA
    crest_run, crest_drop = SPINE_CREST_R * math.sin(th), SPINE_CREST_R * (1 - math.cos(th))
    toe_run, toe_drop = SPINE_TOE_R * math.sin(th), SPINE_TOE_R * (1 - math.cos(th))
    line_drop = SPINE_H - crest_drop - toe_drop
    line_run = line_drop / math.tan(th)
    p0 = SPINE_PLATEAU
    if x <= p0:
        return SPINE_H
    d = x - p0
    if d <= crest_run:
        return SPINE_H - (SPINE_CREST_R - math.sqrt(max(0.0, SPINE_CREST_R ** 2 - d * d)))
    d -= crest_run
    if d <= line_run:
        return SPINE_H - crest_drop - d * math.tan(th)
    d -= line_run
    if d <= toe_run:
        e = toe_run - d
        return SPINE_TOE_R - math.sqrt(max(0.0, SPINE_TOE_R ** 2 - e * e))
    return 0.0


def spine_half_width():
    th = SPINE_THETA
    crest_run, crest_drop = SPINE_CREST_R * math.sin(th), SPINE_CREST_R * (1 - math.cos(th))
    toe_run, toe_drop = SPINE_TOE_R * math.sin(th), SPINE_TOE_R * (1 - math.cos(th))
    return SPINE_PLATEAU + crest_run + (SPINE_H - crest_drop - toe_drop) / math.tan(th) + toe_run


SPINE_W = spine_half_width()
SPINE_XS = [-SPINE_W, -0.84 * SPINE_W, -0.68 * SPINE_W, -0.52 * SPINE_W, -0.36 * SPINE_W, -0.2 * SPINE_W, -SPINE_PLATEAU,
            SPINE_PLATEAU, 0.2 * SPINE_W, 0.36 * SPINE_W, 0.52 * SPINE_W, 0.68 * SPINE_W, 0.84 * SPINE_W, SPINE_W]
SPINE_YS = [-10.0, -9.0, -8.0, -7.0, -6.0, -3.0, 0.0, 3.0, 6.0, 7.0, 8.0, 9.0, 10.0]


def spine_grid():
    """Rows along the spine's length, each across it, heights tapered at both hipped ends."""
    half = SPINE_LEN / 2
    rows = []
    for y in SPINE_YS:
        t = min(1.0, (half - abs(y)) / SPINE_HIP)
        f = t * t * (3 - 2 * t)
        rows.append([(x, y, spine_profile(x) * f - SINK) for x in SPINE_XS])
    return rows


def point_in_poly(x, y, poly):
    inside = False
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        if (a[1] > y) != (b[1] > y) and x < (b[0] - a[0]) * (y - a[1]) / (b[1] - a[1]) + a[0]:
            inside = not inside
    return inside


def holes():
    """The rims in arena coordinates: big bowl, kidney, its mirror."""
    big = [(p[0], p[1]) for p in big_ring(1.0, 0.0)]
    k = [yaw_xf(p, KID_YAW, KID_POS) for p in kid_ring(KID_R, 0.0)]
    return [big, k, [(-x, -y) for x, y in k]]


def cdt(extra_loops, grid_lines):
    """The deck's triangles: its rectangle minus the rims, with constraint loops and lines. Returns (verts, tris)."""
    verts = [(-DECK_X, -DECK_Z), (DECK_X, -DECK_Z), (DECK_X, DECK_Z), (-DECK_X, DECK_Z)]
    edges = [(0, 1), (1, 2), (2, 3), (3, 0)]
    for loop in holes() + extra_loops:
        s = len(verts)
        verts += list(loop)
        edges += [(s + i, s + (i + 1) % len(loop)) for i in range(len(loop))]
    for a, b in grid_lines:
        s = len(verts)
        verts += [a, b]
        edges.append((s, s + 1))
    res = delaunay_2d_cdt([Vector(v) for v in verts], edges, [], 0, 1e-5, False)
    out_v, tris = [tuple(v) for v in res[0]], [tuple(f) for f in res[2]]
    hs = holes()
    keep = []
    for f in tris:
        cx = sum(out_v[i][0] for i in f) / 3
        cy = sum(out_v[i][1] for i in f) / 3
        if not any(point_in_poly(cx, cy, h) for h in hs):
            keep.append(f)
    return out_v, keep


# ---------------------------------------------------------------- models
def ring_strip(mb, r0, r1, colour):
    n = len(r0)
    for i in range(n):
        j = (i + 1) % n
        mb.face([r0[i], r0[j], r1[j], r1[i]], colour(i), hint=(0, 0, 1))


def bowl_big(mb):
    rings = big_rings()
    # The coping: a steel lip over the rim, then the rim's own ring just inside it.
    e = COPING / min(BIG_A, BIG_B)
    outer = big_ring(1.0 + e, 0.0)
    top = big_ring(1.0, 0.05)
    inner = big_ring(1.0 - e, cos_drop(e / (1.0 - BIG_FLOOR), BIG_D))
    ring_strip(mb, outer, top, lambda i: STEEL)
    ring_strip(mb, top, inner, lambda i: STEEL_D)
    first = BIG_US[1]
    ring_strip(mb, inner, rings[1], lambda i: TILE if i % 2 == 0 else TILE_L)

    def paint(k, i):
        # Graffiti sweeps across the slope, plain concrete between them, a pale floor with a sun in the middle.
        sector = (i * 8) // BIG_N
        if k < 2:
            return CON_L
        if k < len(BIG_US) - 1:
            if sector in (1, 5) and (k + i // 2) % 2 == 0:
                return ORANGE if sector == 1 else PINK
            if sector in (3, 7) and 3 <= k <= 6 and i % 3:
                return TEAL if sector == 3 else YELLOW
            return CON[(k + i // 6) % 3]
        if k == len(BIG_US) - 1:
            return CON_L
        if k == len(BIG_US):
            return ORANGE if i % 4 < 2 else YELLOW
        return YELLOW if k == len(BIG_US) + 1 else ORANGE

    for k in range(1, len(rings) - 1):
        ring_strip(mb, rings[k], rings[k + 1], lambda i, k=k: paint(k, i))
    _ = first


def bowl_kidney(mb):
    rings = kid_rings()
    outer = kid_ring(KID_R + COPING, 0.0)
    top = kid_ring(KID_R, 0.05)
    inner = kid_ring(KID_R - COPING, cos_drop(COPING / KID_L, KID_D))
    ring_strip(mb, outer, top, lambda i: STEEL)
    ring_strip(mb, top, inner, lambda i: STEEL_D)
    ring_strip(mb, inner, rings[1], lambda i: TEAL if i % 2 == 0 else TILE_L)

    def paint(k, i):
        band = i // 7
        if k < 2:
            return CON_L
        if k < len(KID_US) - 1:
            if band % 3 == 0 and 2 <= k <= 5 and i % 2 == 0:
                return PURPLE if band % 2 else ORANGE
            return CON[(k + band) % 3]
        if k == len(KID_US) - 1:
            return TILE_L
        return CON_L if i % 3 else CON[3]

    for k in range(1, len(rings) - 1):
        ring_strip(mb, rings[k], rings[k + 1], lambda i, k=k: paint(k, i))


def spine(mb):
    rows = spine_grid()
    nx = len(SPINE_XS)
    for r in range(len(rows) - 1):
        for c in range(nx - 1):
            mid = abs(SPINE_XS[c] + SPINE_XS[c + 1]) / 2
            if mid < SPINE_PLATEAU:
                col = STEEL_D
            elif mid < 0.3 * SPINE_W:
                col = ORANGE if (r % 2 == 0) else YELLOW
            elif mid < 0.6 * SPINE_W:
                col = TEAL if (r + c) % 4 == 0 else CON[r % 3]
            else:
                col = CON[(r + c) % 3]
            mb.face([rows[r][c], rows[r][c + 1], rows[r + 1][c + 1], rows[r + 1][c]], col, hint=(0, 0, 1))
    # The steel coping along the crest, on two stubs of a saddle.
    F.beam(mb, (0, -6.0, SPINE_H + 0.02), (0, 6.0, SPINE_H + 0.02), 0.12, STEEL, h=0.1)


def rail(mb):
    # A flat-bar grind rail: 8 m along Y, on three posts with base plates.
    F.b2(mb, -0.06, 0.06, -4.0, 4.0, 0.74, 0.85, STEEL, bot=STEEL_D)
    for y in (-3.4, 0.0, 3.4):
        F.b2(mb, -0.05, 0.05, y - 0.05, y + 0.05, 0.03, 0.74, ORANGE, skip=("+z", "-z"))
        F.b2(mb, -0.25, 0.25, y - 0.25, y + 0.25, 0.0, 0.03, STEEL_D, skip=("-z",))
    # The kerbs under it keep the box full width, looks like the ledge it is.
    F.b2(mb, -0.25, -0.17, -4.0, -3.7, 0.0, 0.2, DARK, skip=("-z",))
    F.b2(mb, 0.17, 0.25, 3.7, 4.0, 0.0, 0.2, DARK, skip=("-z",))


def wall(mb):
    # 1.2 x 10 x 3.5, no end caps (pieces butt end to end): a painted concrete wall, a dark foot, a cap, "SK8" and a wave.
    W, H = 0.6, 5.0
    foot, cap = 0.3, 3.2
    cols, rows = 20, 7
    dy, dz = 2 * H / cols, (cap - foot) / rows
    word = "SK8"

    def cell(c, r):  # c left to right as read, r from the bottom
        for n, ch in enumerate(word):
            c0 = 3 + n * 5
            if c0 <= c < c0 + 3 and 1 <= r <= 5:
                return (ORANGE if n != 1 else YELLOW) if FONT[ch][(5 - r) * 3 + (c - c0)] == "1" else None
        return None

    for side in (1, -1):
        x = side * W
        for c in range(cols):
            for r in range(rows):
                y0 = -H + c * dy
                z0 = foot + r * dz
                # Reading direction: on the +X face toward +Y, on the -X face toward -Y.
                read = c if side > 0 else cols - 1 - c
                wave = int(1.5 + 1.5 * math.sin(read * 0.55))
                col = cell(read, r) or (TEAL if r == wave and read > 17 else CON[2] if (read // 5) % 2 else CON[1])
                mb.face([(x, y0, z0), (x, y0 + dy, z0), (x, y0 + dy, z0 + dz), (x, y0, z0 + dz)], col, hint=(side, 0, 0))
        mb.face([(x, -H, 0), (x, H, 0), (x, H, foot), (x, -H, foot)], JOINT, hint=(side, 0, 0))
    # The cap: wider than the wall, its ends open as the wall's are.
    F.b2(mb, -0.68, 0.68, -H, H, cap, 3.5, CON_D, top=CON_L, skip=("+y", "-y"))


def palm(mb):
    # 10 m: a leaning ringed trunk with a crown of nine arching fronds.
    j = random.Random(551)
    lean = 0.6
    n = 8
    top = (0.0, 0.0, 0.0)
    for i in range(n):
        t0, t1 = i / n, (i + 1) / n
        z0, z1 = 8.6 * t0, 8.6 * t1
        c0, c1 = lean * t0 * t0, lean * t1 * t1
        r0, r1 = 0.34 - 0.16 * t0, 0.34 - 0.16 * t1
        ra = [(c0 + r0 * math.cos(2 * math.pi * k / 6), r0 * math.sin(2 * math.pi * k / 6), z0) for k in range(6)]
        rb = [(c1 + r1 * math.cos(2 * math.pi * k / 6), r1 * math.sin(2 * math.pi * k / 6), z1) for k in range(6)]
        mid = (0.5 * (c0 + c1), 0, 0.5 * (z0 + z1))
        for k in range(6):
            m = (k + 1) % 6
            mb.face([ra[k], ra[m], rb[m], rb[k]], BARK[i % 2], away=mid)
        top = (c1, 0, z1)
    # The crown's boss.
    F.cyl(mb, top[0], 0, top[2] - 0.1, top[2] + 0.35, 0.3, 0.14, 6, BARK[1], bottom=False)
    for k in range(9):
        a = 2 * math.pi * k / 9 + j.uniform(-0.12, 0.12)
        L = j.uniform(3.2, 3.6)
        rise = j.uniform(0.7, 1.0)
        dx, dy = math.cos(a), math.sin(a)
        ox, oy = -dy, dx
        segs = 5
        col = FROND[k % 3]
        prev = None
        for s in range(segs + 1):
            t = s / segs
            d = 0.15 + L * t
            z = top[2] + 0.25 + rise * math.sin(t * 2.2) - 1.6 * t * t
            w = 0.48 * math.sin(math.pi * min(1.0, t * 0.92 + 0.06))
            ct = (top[0] + dx * d, dy * d, z)
            ring = [(ct[0] + ox * w, ct[1] + oy * w, z - 0.14), (ct[0], ct[1], z + 0.05),
                    (ct[0] - ox * w, ct[1] - oy * w, z - 0.14), (ct[0], ct[1], z - 0.08)]
            if prev:
                c = ((ct[0] + prev[1][0]) / 2, (ct[1] + prev[1][1]) / 2, z - 0.05)
                for q in range(4):
                    r = (q + 1) % 4
                    mb.face([prev[q], prev[r], ring[r], ring[q]], col, away=c)
            prev = ring
    for k in range(3):
        a = 2.1 * k
        F.cyl(mb, top[0] + 0.3 * math.cos(a), 0.3 * math.sin(a), top[2] - 0.25, top[2] + 0.02, 0.15, 0.15, 5, NUT, bottom=True)


def planter(mb):
    # 4 x 4 x 1: a concrete box with a soil top, a pale cap and a tile band.
    F.b2(mb, -2.0, 2.0, -2.0, 2.0, 0.0, 0.6, CON[2], skip=("-z", "+z"))
    F.b2(mb, -2.0, 2.0, -2.0, 2.0, 0.6, 0.8, TILE_L, skip=("-z", "+z"))
    # The cap round the soil, four boards, its ends meeting without overlap.
    F.b2(mb, -2.0, 2.0, 1.6, 2.0, 0.8, 1.0, CON_L, skip=("-z",))
    F.b2(mb, -2.0, 2.0, -2.0, -1.6, 0.8, 1.0, CON_L, skip=("-z",))
    F.b2(mb, 1.6, 2.0, -1.6, 1.6, 0.8, 1.0, CON_L, skip=("-z", "+y", "-y"))
    F.b2(mb, -2.0, -1.6, -1.6, 1.6, 0.8, 1.0, CON_L, skip=("-z", "+y", "-y"))
    mb.face([(-1.6, -1.6, 0.86), (1.6, -1.6, 0.86), (1.6, 1.6, 0.86), (-1.6, 1.6, 0.86)], SOIL, hint=(0, 0, 1))


def lifeguard(mb):
    # A California lifeguard tower: a blue-and-white hut on stilts, a ramp to the sand, a red rescue float.
    for x in (-1.7, 1.7):
        for y in (-1.5, 1.5):
            F.beam(mb, (x * 1.15, y * 1.15, 0), (x, y, 3.0), 0.22, WHITE)
    F.b2(mb, -2.6, 2.6, -2.3, 2.3, 3.0, 3.2, WOOD[0], top=WOOD[1])
    F.b2(mb, -2.1, 2.1, -1.8, 1.75, 3.2, 5.6, SKY, skip=("-z", "+y", "+z"))
    # The front (+Y): window band over a white board.
    F.b2(mb, -2.1, 2.1, 1.75, 1.8, 3.2, 4.2, WHITE, skip=("-z", "+z"))
    F.b2(mb, -1.9, 1.9, 1.75, 1.8, 4.2, 5.3, GLASS, skip=("-z", "+z", "+x", "-x"))
    F.b2(mb, -2.1, -1.9, 1.75, 1.8, 4.2, 5.6, WHITE, skip=("-z", "+z"))
    F.b2(mb, 1.9, 2.1, 1.75, 1.8, 4.2, 5.6, WHITE, skip=("-z", "+z"))
    F.b2(mb, -1.9, 1.9, 1.75, 1.8, 5.3, 5.6, WHITE, skip=("-z", "+z", "+x", "-x"))
    mb.face([(-2.5, -2.3, 5.6), (2.5, -2.3, 5.6), (0.0, -0.2, 6.5)], WHITE, away=(0, 0, 5))
    mb.face([(-2.5, 2.3, 5.6), (2.5, 2.3, 5.6), (0.0, -0.2, 6.5)], BLUE, away=(0, 0, 5))
    mb.face([(-2.5, -2.3, 5.6), (-2.5, 2.3, 5.6), (0.0, -0.2, 6.5)], WHITE, away=(0, 0, 5))
    mb.face([(2.5, -2.3, 5.6), (2.5, 2.3, 5.6), (0.0, -0.2, 6.5)], BLUE, away=(0, 0, 5))
    mb.face([(-2.5, -2.3, 5.6), (2.5, -2.3, 5.6), (2.5, 2.3, 5.6), (-2.5, 2.3, 5.6)], WHITE, hint=(0, 0, -1))
    # The ramp to the sand, the mast and its flag.
    F.beam(mb, (0.0, 2.2, 3.1), (0.0, 7.2, 0.06), 1.1, WOOD[2], h=0.1)
    F.b2(mb, 2.2, 2.3, 2.0, 2.1, 3.2, 7.6, STEEL_D, skip=("-z",))
    F.b2(mb, 2.27, 3.5, 2.03, 2.07, 6.9, 7.5, RED)
    F.b2(mb, 2.65, 3.15, 2.5, 2.7, 3.2, 3.5, RED)


def shop(mb):
    # A surf shop on the boardwalk (18 x 8): pastel stucco, striped awning, a tiled roof.
    j = random.Random(83)
    F.b2(mb, -9.0, 9.0, -4.0, 4.0, 0.0, 6.5, CREAM, skip=("-z", "+z"))
    # The roof: a low hip.
    r = [(-9.5, -4.5), (9.5, -4.5), (9.5, 4.5), (-9.5, 4.5)]
    ridge = [(-6.0, 0.0, 8.6), (6.0, 0.0, 8.6)]
    c = (0, 0, 6.5)
    mb.face([(r[0][0], r[0][1], 6.5), (r[1][0], r[1][1], 6.5), ridge[1], ridge[0]], ROOF, away=c)
    mb.face([(r[3][0], r[3][1], 6.5), (r[2][0], r[2][1], 6.5), ridge[1], ridge[0]], ROOF, away=c)
    mb.face([(r[0][0], r[0][1], 6.5), (r[3][0], r[3][1], 6.5), ridge[0]], ROOF, away=c)
    mb.face([(r[1][0], r[1][1], 6.5), (r[2][0], r[2][1], 6.5), ridge[1]], ROOF, away=c)
    mb.face([(r[0][0], r[0][1], 6.5), (r[1][0], r[1][1], 6.5), (r[2][0], r[2][1], 6.5), (r[3][0], r[3][1], 6.5)], JOINT, hint=(0, 0, -1))
    # The shop front on +Y: windows and a door proud of the wall, the awning over them, surfboards by the door.
    for i in range(4):
        x = -7.0 + i * 4.6
        F.b2(mb, x - 1.7, x + 1.7, 4.0, 4.08, 1.0, 3.4, GLASS, skip=("-z", "-y"))
        F.b2(mb, x - 1.9, x + 1.9, 4.0, 4.12, 0.75, 1.0, WHITE, skip=("-z", "-y"))
        for s in range(6):
            x0 = x - 2.1 + s * 0.7
            F.beam(mb, (x0 + 0.35, 4.1, 4.3), (x0 + 0.35, 5.5, 3.5), 0.7, RED if s % 2 else WHITE, h=0.06)
    for i in range(3):
        x = -8.6 + j.uniform(0, 0.1) + i * 0.55
        col = [ORANGE, TEAL, PINK][i]
        F.b2(mb, x - 0.2, x + 0.2, 4.2, 4.3, 0.0, 2.6, col, skip=("-z",))
    # Second floor windows.
    for i in range(5):
        x = -7.2 + i * 3.6
        F.b2(mb, x - 0.8, x + 0.8, 4.0, 4.06, 4.6, 5.9, SKY, skip=("-z", "-y"))
    for i in range(2):
        y = -2.4 + i * 4.8
        F.b2(mb, -9.06, -9.0, y - 0.9, y + 0.9, 3.0, 5.4, GLASS, skip=("-z", "+x"))
        F.b2(mb, 9.0, 9.06, y - 0.9, y + 0.9, 3.0, 5.4, GLASS, skip=("-z", "-x"))


def wheel(mb):
    # A pier's big wheel, 28 m across, turning about Y: twin hoops, spokes, twelve gondolas.
    R = 13.0
    n = 24
    h = 0.14
    for y in (-0.9, 0.9):
        # The hoop as one closed band (separate beams would overlap at each joint, in the same plane).
        for i in range(n):
            a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            mid = (R * math.cos((a + b) / 2), y, R * math.sin((a + b) / 2))
            corners = [(R + h, y + h), (R - h, y + h), (R - h, y - h), (R + h, y - h)]
            for k in range(4):
                (r0, y0), (r1, y1) = corners[k], corners[(k + 1) % 4]
                mb.face([(r0 * math.cos(a), y0, r0 * math.sin(a)), (r1 * math.cos(a), y1, r1 * math.sin(a)),
                         (r1 * math.cos(b), y1, r1 * math.sin(b)), (r0 * math.cos(b), y0, r0 * math.sin(b))], W_WHT, away=mid)
        for i in range(12):
            a = 2 * math.pi * i / 12
            # From inside the hub, not its middle: there they would all overlap.
            F.beam(mb, (0.5 * math.cos(a), y * 0.3, 0.5 * math.sin(a)), (R * math.cos(a), y, R * math.sin(a)), 0.14, W_YEL if i % 2 else W_WHT)
    for i in range(12):
        a = 2 * math.pi * i / 12 + 0.13
        x, z = R * math.cos(a), R * math.sin(a)
        F.beam(mb, (x, -0.9, z), (x, 0.9, z), 0.14, STEEL_D)
        col = [W_RED, W_YEL, W_BLU][i % 3]
        F.b2(mb, x - 0.8, x + 0.8, -0.75, 0.75, z - 0.95, z - 0.0, col, top=W_WHT)
    F.cylY(mb, 0.0, 0.0, -1.1, 1.1, 0.7, 12, W_RED, cap=W_WHT)


def wheel_stand(mb):
    # The wheel's A-frames (legs from the deck to the hub 14 m up) and a pay booth.
    for y in (-1.5, 1.5):
        F.beam(mb, (-6.5, y * 1.5, 0), (0, y, 15.0), 0.5, STEEL_D)
        F.beam(mb, (6.5, y * 1.5, 0), (0, y, 15.0), 0.44, STEEL_D)
        F.beam(mb, (-3.5, y * 1.25, 7.0), (3.5, y * 1.25, 7.0), 0.3, STEEL)
    F.b2(mb, -3.0, 3.0, -1.2, 1.2, 0.0, 2.6, W_RED, top=W_WHT, skip=("-z",))


def pier(mb):
    # A wooden pier, 14 x 80: a planked deck on piles (6 m tall: the deck's top is the model's top), railings.
    z1 = 5.5
    for k in range(40):
        y0 = -40 + k * 2
        F.b2(mb, -7.0, 7.0, y0 + 0.02, y0 + 2.0 - 0.02, z1 - 0.2, z1, WOOD[k % 3], skip=())
    for k in range(9):
        y = -36 + k * 9
        for x in (-6.2, 0.0, 6.2):
            F.cyl(mb, x, y, 0.0, z1 - 0.21, 0.28, 0.28, 6, PILE, bottom=False)
        F.beam(mb, (-6.5, y, z1 - 0.4), (6.5, y, z1 - 0.4), 0.3, PILE)
    for x in (-6.9, 6.9):
        F.b2(mb, x - 0.05, x + 0.05, -40, 40, z1 + 0.9, z1 + 1.0, WHITE)
        for k in range(21):
            y = -40 + k * 4
            F.b2(mb, x - 0.05, x + 0.05, y - 0.05, y + 0.05, z1, z1 + 0.9, WHITE, skip=("-z", "+z"))


def parasol(mb):
    # A striped beach umbrella, 3.6 m across, and a towel-coloured chair.
    F.cyl(mb, 0, 0, 0.0, 2.3, 0.04, 0.04, 6, WHITE, bottom=False)
    n = 8
    apex = (0, 0, 2.7)
    for i in range(n):
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        pa = (1.8 * math.cos(a), 1.8 * math.sin(a), 2.05)
        pb = (1.8 * math.cos(b), 1.8 * math.sin(b), 2.05)
        col = RED if i % 2 else WHITE
        mb.face([pa, pb, apex], col, away=(0, 0, 1.0))
        mb.face([pa, pb, (0, 0, 2.2)], DARK, away=(0, 0, 3.0))
    F.beam(mb, (0.9, -0.3, 0.12), (1.5, 0.9, 0.34), 0.7, YELLOW, h=0.06)


def gull(mb):
    # 1.8 m of wing: a white gull, two bent wings over a small body, its nose to +Y.
    F.beam(mb, (0, -0.3, 0), (0, 0.35, 0.03), 0.12, GULL)
    for side in (1, -1):
        tip = (side * 0.9, -0.1, 0.24)
        elbow = (side * 0.42, 0.05, 0.14)
        root_f, root_b = (side * 0.05, 0.18, 0.02), (side * 0.05, -0.12, 0.02)
        mb.face([root_f, root_b, (elbow[0], -0.1, elbow[2]), elbow], GULL, hint=(0, 0, 1))
        mb.face([root_f, root_b, (elbow[0], -0.1, elbow[2] - 0.02), (elbow[0], elbow[1], elbow[2] - 0.02)], STEEL, hint=(0, 0, -1))
        mb.face([elbow, (elbow[0], -0.1, elbow[2]), tip], GULL if side > 0 else GULL, hint=(0, 0, 1))
        mb.face([(elbow[0], elbow[1], elbow[2] - 0.02), (elbow[0], -0.1, elbow[2] - 0.02), (tip[0], tip[1], tip[2] - 0.02)], DARK, hint=(0, 0, -1))


def sign(mb):
    # "KAYKAY PARKI" in blocks on a steel frame, 46 x 1 x 8, read from the arena (the viewer on +Y; his right is -X).
    word = "KAYKAY PARKI"
    cell = 0.62
    step = 4 * cell
    width = (len(word) - 1) * step + 3 * cell
    z0 = 3.9
    left = width / 2
    colors = [ORANGE, TEAL, YELLOW, PINK, TILE_L]
    for n, ch in enumerate(word):
        if ch == " ":
            continue
        col = colors[n % len(colors)]
        for r in range(5):
            for c in range(3):
                if FONT[ch][r * 3 + c] == "1":
                    x1 = left - n * step - c * cell
                    z1 = z0 + (4 - r) * cell
                    F.b2(mb, x1 - cell + 0.01, x1 - 0.01, 0.0, 0.3, z1 + 0.01, z1 + cell - 0.01, col)
    # A dark board behind the letters holds them up and makes them read; posts run up through it, rails on their backs.
    F.b2(mb, -width / 2 - 0.2, width / 2 + 0.2, -0.06, -0.01, 3.7, 7.25, BLUE)
    for x in (-18.0, -9.0, 0.0, 9.0, 18.0):
        F.b2(mb, x - 0.14, x + 0.14, -0.3, -0.03, 0.0, 7.3, STEEL_D, skip=("-z",))
    for z in (3.6, 7.2):
        F.b2(mb, -width / 2 - 0.3, width / 2 + 0.3, -0.34, -0.08, z, z + 0.18, STEEL)


DECK_STRIPE = 0.5


def deck(mb):
    # The deck: slabs with dark joints every 10 m, an orange warning stripe round every bowl, a skirt under its edge.
    def stripes(r0, r1):
        k0, k1 = (BIG_A + r0) / BIG_A, (BIG_A + r1) / BIG_A
        out = [[(p[0], p[1]) for p in big_ring(k0, 0.0)], [(p[0], p[1]) for p in big_ring(k1, 0.0)]]
        for sign_ in (1, -1):
            for rr in (r0, r1):
                loop = [yaw_xf(p, KID_YAW, KID_POS) for p in kid_ring(KID_R + rr, 0.0)]
                out.append([(sign_ * x, sign_ * y) for x, y in loop])
        return out

    S0, S1 = 1.0, 1.0 + DECK_STRIPE
    loops = stripes(S0, S1)
    lines = []
    j = 0.05
    x = -70.0
    while x <= 70.0:
        lines += [((x - j, -DECK_Z), (x - j, DECK_Z)), ((x + j, -DECK_Z), (x + j, DECK_Z))]
        x += 10.0
    z = -50.0
    while z <= 50.0:
        lines += [((-DECK_X, z - j), (DECK_X, z - j)), ((-DECK_X, z + j), (DECK_X, z + j))]
        z += 10.0
    verts, tris = cdt(loops, lines)
    bands = [(loops[1], loops[0]), (loops[3], loops[2]), (loops[5], loops[4])]
    for f in tris:
        pts = [(verts[i][0], verts[i][1], 0.0) for i in f]
        cx = sum(p[0] for p in pts) / 3
        cy = sum(p[1] for p in pts) / 3
        col = None
        for o, i2 in bands:
            if point_in_poly(cx, cy, o) and not point_in_poly(cx, cy, i2):
                col = ORANGE
        if col is None:
            jx = abs(cx - round(cx / 10.0) * 10.0) < j
            jy = abs(cy - round(cy / 10.0) * 10.0) < j
            if jx or jy:
                col = JOINT
            else:
                col = CON[(int(math.floor(cx / 10.0)) * 3 + int(math.floor(cy / 10.0)) * 5) % 4]
        mb.face(pts, col, hint=(0, 0, 1))
    # The skirt under the deck's edge (seen from nowhere but the corners over the wall).
    c = [(-DECK_X, -DECK_Z), (DECK_X, -DECK_Z), (DECK_X, DECK_Z), (-DECK_X, DECK_Z)]
    for i in range(4):
        a, b = c[i], c[(i + 1) % 4]
        mb.face([(a[0], a[1], 0.0), (b[0], b[1], 0.0), (b[0], b[1], -0.3), (a[0], a[1], -0.3)], CON_D, away=(0, 0, 0))


PARTS = [
    ("DerbySkateDeck", deck, 9000),
    ("DerbySkateBowlBig", bowl_big, 3000),
    ("DerbySkateBowlKidney", bowl_kidney, 3000),
    ("DerbySkateSpine", spine, 1500),
    ("DerbySkateRail", rail, 400),
    ("DerbySkatePalm", palm, 1500),
    ("DerbySkateWall", wall, 2500),
    ("DerbySkatePlanter", planter, 400),
    ("DerbySkateLifeguard", lifeguard, 1200),
    ("DerbySkateShop", shop, 2000),
    ("DerbySkateWheel", wheel, 2500),
    ("DerbySkateWheelStand", wheel_stand, 400),
    ("DerbySkatePier", pier, 3500),
    ("DerbySkateParasol", parasol, 200),
    ("DerbySkateGull", gull, 60),
    ("DerbySkateSign", sign, 1500),
]


# ---------------------------------------------------------------- the collider, the placements, the checks
def ground_mesh():
    verts, index, tris = [], {}, []

    def vid(p):
        k = (round(p[0], 3), round(p[1], 3), round(p[2], 3))  # x, z, y in Unity
        if k not in index:
            index[k] = len(verts)
            verts.append(k)
        return index[k]

    def tri(a, b, c):
        i, j, k = vid(a), vid(b), vid(c)
        if i == j or j == k or i == k:
            return
        va, vb, vc = verts[i], verts[j], verts[k]
        ux, uy, uz = vb[0] - va[0], vb[2] - va[2], vb[1] - va[1]
        wx, wy, wz = vc[0] - va[0], vc[2] - va[2], vc[1] - va[1]
        ny = uz * wx - ux * wz
        if abs(ny) < 1e-9:
            return
        # Unity's face normal is Cross(b-a, c-a): keep it up.
        tris.extend((i, j, k) if ny > 0 else (i, k, j))

    # The bowls, rim to floor (world (x, z) in the tuple's first two).
    for rings, xf in ((big_rings(), lambda p: (p[0], p[1])),
                      (kid_rings(), lambda p: yaw_xf(p, KID_YAW, KID_POS)),
                      (kid_rings(), lambda p: tuple(-v for v in yaw_xf(p, KID_YAW, KID_POS)))):
        for k in range(len(rings) - 1):
            r0, r1 = rings[k], rings[k + 1]
            n = len(r0)
            for i in range(n):
                m = (i + 1) % n
                q = [(*xf(p), p[2]) for p in (r0[i], r0[m], r1[m], r1[i])]
                tri(q[0], q[1], q[2])
                tri(q[0], q[2], q[3])
    # The deck.
    vs, fs = cdt([], [])
    for f in fs:
        tri(*[(vs[i][0], vs[i][1], 0.0) for i in f])
    # The spines: the model's grid.
    rows = spine_grid()
    for sign_ in (1, -1):
        at = spine_at(sign_)
        for r in range(len(rows) - 1):
            for c in range(len(SPINE_XS) - 1):
                q = [rows[r][c], rows[r][c + 1], rows[r + 1][c + 1], rows[r + 1][c]]
                q = [(*yaw_xf(p, spine_yaw(), at), p[2]) for p in q]
                tri(q[0], q[1], q[2])
                tri(q[0], q[2], q[3])
    return verts, tris


def radial():
    d = math.hypot(*KID_POS)
    return (KID_POS[0] / d, KID_POS[1] / d)


def spine_at(sign_=1):
    r = radial()
    return (sign_ * SPINE_R * r[0], sign_ * SPINE_R * r[1])


def spine_yaw():
    # Its length (local +Z) across the line from the bowl to the kidney.
    r = radial()
    return math.degrees(math.atan2(-r[1], r[0]))


def seg_dist(p, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    t = max(0.0, min(1.0, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / max(1e-9, dx * dx + dy * dy)))
    return math.hypot(p[0] - a[0] - t * dx, p[1] - a[1] - t * dy)


def poly_dist(p, poly):
    return min(seg_dist(p, poly[i], poly[(i + 1) % len(poly)]) for i in range(len(poly)))


def wall_dist(p):
    x, z = abs(p[0]), abs(p[1])
    return min(HX - x, HZ - z, (HX + HZ - CHAMFER - x - z) / math.sqrt(2))


def rail_ends(r):
    a = yaw_xf((0, 4.0), r[2], (r[0], r[1]))
    b = yaw_xf((0, -4.0), r[2], (r[0], r[1]))
    return a, b


def obstacles():
    """Capsules a car must not be put into: (ax, az, bx, bz, r)."""
    out = []
    for r in RAILS + [(-a, -b, y) for a, b, y in RAILS]:
        a, b = rail_ends(r)
        out.append((a[0], a[1], b[0], b[1], 2.6))
    for p in PLANTERS + [(-a, -b) for a, b in PLANTERS]:
        out.append((p[0], p[1], p[0], p[1], 4.5))
    for sign_ in (1, -1):
        a = yaw_xf((0, 10.0), spine_yaw(), spine_at(sign_))
        b = yaw_xf((0, -10.0), spine_yaw(), spine_at(sign_))
        out.append((a[0], a[1], b[0], b[1], SPINE_W + 1.0))
    return out


def check_layout():
    hs = holes()
    report = {}
    errors = []
    report["spine_half_width"] = round(SPINE_W, 2)
    # Bowls to walls, each to each.
    for name, h in (("big", hs[0]), ("kidney", hs[1])):
        d = min(wall_dist(p) for p in h)
        report["wall_clear_" + name] = round(d, 2)
        if d < 3.0:
            errors.append(f"{name} {d:.1f} m from the wall")
    d = min(poly_dist(p, hs[1]) for p in hs[0])
    report["big_to_kidney"] = round(d, 2)
    # The spine's footprint to the rims (a lane each side for a car 2 m wide).
    a = yaw_xf((0, 10.0), spine_yaw(), spine_at())
    b = yaw_xf((0, -10.0), spine_yaw(), spine_at())
    gap_big = min(seg_dist(p, a, b) for p in hs[0]) - SPINE_W
    gap_kid = min(seg_dist(p, a, b) for p in hs[1]) - SPINE_W
    report["spine_gap_big"], report["spine_gap_kidney"] = round(gap_big, 2), round(gap_kid, 2)
    if gap_big < 5.0 or gap_kid < 3.0:  # (toward the kidney: measured from the crest's ends, where the hips are already down)
        errors.append("spine too close to a bowl")
    # Spawns: on flat deck, clear of everything, apart from each other.
    obs = obstacles()
    for i, s in enumerate(SPAWNS):
        rim = min(poly_dist(s, h) for h in hs)
        inside = any(point_in_poly(s[0], s[1], h) for h in hs)
        ob = min(seg_dist(s, (o[0], o[1]), (o[2], o[3])) - o[4] for o in obs)
        wd = wall_dist(s)
        others = min(math.hypot(s[0] - t[0], s[1] - t[1]) for j, t in enumerate(SPAWNS) if j != i)
        if inside or rim < 4.0 or ob < 1.0 or wd < 5.0 or others < 8.0:
            errors.append(f"spawn {i} {s}: rim {rim:.1f} inside {inside} obstacle {ob:.1f} wall {wd:.1f} next {others:.1f}")
    # Each start's straight line to the middle, clear of rails and planters (a car is 2 m wide).
    lane_obs = [o for o in obs if o[4] < SPINE_W]
    for s in SPAWNS:
        for o in lane_obs:
            hw = 0.3 if o[4] < 3.0 else 2.8
            d = min(seg_dist((s[0] * t / 40.0, s[1] * t / 40.0), (o[0], o[1]), (o[2], o[3])) for t in range(41)) - hw
            if d < 1.2:
                errors.append(f"start {s}: {d:.1f} m from the obstacle at {o[:2]}")
    # Rails and planters: on the deck, leaving a lane to everything round them.
    for r in RAILS:
        ae, be = rail_ends(r)
        for p in (ae, be, (r[0], r[1])):
            rim = min(poly_dist(p, h) for h in hs)
            if rim < 3.0 or wall_dist(p) < 4.0 or any(point_in_poly(p[0], p[1], h) for h in hs):
                errors.append(f"rail {r}: rim {rim:.1f} wall {wall_dist(p):.1f}")
        sd = seg_dist(ae, a, b)
        if sd - SPINE_W < 3.0:
            errors.append(f"rail {r} near the spine")
    for p in PLANTERS:
        rim = min(poly_dist(p, h) for h in hs)
        if rim < 5.0 or wall_dist(p) < 6.0:
            errors.append(f"planter {p}: rim {rim:.1f} wall {wall_dist(p):.1f}")
        for r in RAILS:
            ae, be = rail_ends(r)
            if seg_dist(p, ae, be) < 6.0:
                errors.append(f"planter {p} by rail {r}")
    # Steepest ground, for the bots' grid (a step of 1.1 m in 2.5 m cells) and for a car from a standstill.
    report["big_slope_max"] = round(BIG_D * math.pi / 2 / (BIG_B * (1 - BIG_FLOOR)), 3)
    report["kidney_slope_max"] = round(KID_D * math.pi / 2 / KID_L, 3)
    report["spine_slope_max"] = round(math.tan(SPINE_THETA), 3)
    if BIG_B * BIG_FLOOR < 10.0:
        errors.append("big bowl's floor too small for the kits")
    report["big_floor_semi"] = (round(BIG_A * BIG_FLOOR, 2), round(BIG_B * BIG_FLOOR, 2))
    report["errors"] = errors
    return report


def write_layout(sizes):
    v, t = ground_mesh()
    L = []
    w = L.append
    w("// GENERATED by ArtSource/Maps/_build/DerbySkate.py: do not edit by hand, run the script.")
    w("using UnityEngine;")
    w("")
    w("namespace CarParty.Modes")
    w("{")
    w("    /// <summary>Kaykay Parkı's numbers: the ground collider (the models' own rings and grids), every placement.</summary>")
    w("    static class DerbySkateLayout")
    w("    {")
    w(f"        public const float HalfX = {HX}f, HalfZ = {HZ}f, Chamfer = {CHAMFER}f, BigBowlDepth = {BIG_D}f;")
    wc = CENTRES["DerbySkateWheel"]
    w("        /// <summary>The wheel model's box centre from its hub (the gondolas hang, so they differ).</summary>")
    w(f"        public static readonly Vector3 WheelBoxFromHub = new({wc[0]:.3f}f, {wc[2]:.3f}f, {wc[1]:.3f}f);")
    for key, size in sizes.items():
        n = key.replace("DerbySkate", "")
        w(f"        public static readonly Vector3 {n}Size = new({size[0]:.3f}f, {size[2]:.3f}f, {size[1]:.3f}f);")
    w("")
    w("        // Where the terrain pieces go: the box centre's offset from the arena's centre, its size (the model's) and yaw.")
    w("        public static readonly (string key, Vector3 at, Vector3 size, float yaw)[] Terrain =")
    w("        {")
    for key, at, size, yaw in terrain_parts(sizes):
        w(f"            (\"{key}\", new Vector3({at[0]:.3f}f, {at[1]:.3f}f, {at[2]:.3f}f), new Vector3({size[0]:.3f}f, {size[2]:.3f}f, {size[1]:.3f}f), {yaw:.3f}f),")
    w("        };")
    w("")
    w("        public static readonly Vector2[] Spawns = { " + ", ".join(f"new({a}f, {b}f)" for a, b in SPAWNS) + " };")
    rails = RAILS + [(-a, -b, y) for a, b, y in RAILS]
    w("        public static readonly Vector3[] Rails = { " + ", ".join(f"new({a}f, {b}f, {y}f)" for a, b, y in rails) + " }; // x, z, yaw")
    planters = PLANTERS + [(-a, -b) for a, b in PLANTERS]
    w("        public static readonly Vector2[] Planters = { " + ", ".join(f"new({a}f, {b}f)" for a, b in planters) + " };")
    w("")
    w("        // Capsules no car is put back into: end a (x, z), end b (x, z), radius.")
    w("        public static readonly (Vector2 a, Vector2 b, float radius)[] KeepOut =")
    w("        {")
    for o in obstacles():
        w(f"            (new Vector2({o[0]:.2f}f, {o[1]:.2f}f), new Vector2({o[2]:.2f}f, {o[3]:.2f}f), {o[4]:.2f}f),")
    w("        };")
    w("")
    w(f"        // The ground: {len(v)} vertices (x, y, z, local to the centre), {len(t) // 3} triangles (faces up).")
    w("        public static readonly float[] GroundVertices =")
    w("        {")
    for i in range(0, len(v), 8):
        w("            " + " ".join(f"{p[0]:g}f,{p[2]:g}f,{p[1]:g}f," for p in v[i:i + 8]))
    w("        };")
    w("        public static readonly int[] GroundTriangles =")
    w("        {")
    for i in range(0, len(t), 30):
        w("            " + ",".join(str(k) for k in t[i:i + 30]) + ",")
    w("        };")
    w("    }")
    w("}")
    os.makedirs(os.path.dirname(OUT_CS), exist_ok=True)
    with open(OUT_CS, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(L) + "\n")
    return len(v), len(t) // 3


CENTRES = {}


def terrain_parts(sizes):
    """(key, box centre, size, yaw). CENTRES holds each model's bounding-box centre in its own coordinates (fit moved it)."""
    out = []

    def add(key, at, yaw):
        c = CENTRES[key]
        p = yaw_xf((c[0], c[1]), yaw, at)
        out.append((key, (p[0], c[2], p[1]), sizes[key], yaw))

    add("DerbySkateDeck", (0.0, 0.0), 0.0)
    add("DerbySkateBowlBig", (0.0, 0.0), 0.0)
    add("DerbySkateBowlKidney", KID_POS, KID_YAW)
    add("DerbySkateBowlKidney", (-KID_POS[0], -KID_POS[1]), KID_YAW + 180.0)
    add("DerbySkateSpine", spine_at(1), spine_yaw())
    add("DerbySkateSpine", spine_at(-1), spine_yaw())
    return out


def main():
    rep_layout = check_layout()
    print("SKATE_LAYOUT", json.dumps(rep_layout))
    A.new_scene()
    objs = []
    sizes = {}
    for key, fn, budget in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        co = [v.co for v in ob.data.vertices]
        mn = [min(c[i] for c in co) for i in range(3)]
        mx = [max(c[i] for c in co) for i in range(3)]
        dims = tuple(round(mx[i] - mn[i], 4) for i in range(3))
        CENTRES[key] = tuple((mx[i] + mn[i]) / 2 for i in range(3))
        raw, rc = F.fit(ob, dims)
        sizes[key] = dims
        objs.append((key, ob, dims, raw, rc))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    A.finish(OUT_BLEND)
    F.export_all(objs)
    counts = write_layout(sizes)
    rep = []
    budgets = {k: b for k, _, b in PARTS}
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "dims": list(dims), "tris": tris, "tris_ok": tris <= budgets[key], "uv_in_cells": uv_ok})
        print("SKATE_PART", key, list(dims), tris, tris <= budgets[key], uv_ok)
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump({"layout": rep_layout, "ground": counts, "parts": rep, "new_palette": sorted(A._P["new"].keys())}, fh, indent=1)
    print("SKATE_GROUND", counts, "NEW_PALETTE", sorted(A._P["new"].keys()))


if __name__ == "__main__":
    main()
