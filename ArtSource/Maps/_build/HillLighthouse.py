# TAÇ KAPMA map 4: "Deniz Feneri Kayası" (MapPlan 3.3.4) - a whole-scene model, one ARENA_ root in the SumoArenaSet
# format (MK_ARENA_CENTER, MK_HILL scaled to the ring radius, MK_SPAWN_1..8), exported to
# Assets/_Game/Art/Arenas/HillLighthouse.fbx and assembled into Map_Hill_04 by PrototypeBuilder.HillLighthouse.cs.
#
# A rocky islet 70 x 32 m on a calm sunny morning: a red-and-white lighthouse (solid) at the west end with the keeper's
# hut, the ring on a grassy rock plateau 2 m up in the middle, reached by two paved causeway ramps (west and east), low
# wet rock shelves with tide pools all round it, a sand beach running into the sea at the east end. Moving parts (driven
# in code by HillLighthouseTide.cs, every machine from the server clock): the wave strip that washes across the shelves
# every 18 s, two rolling mooring buoys it carries, the turning lamp, two flocks of gulls, a sailboat bobbing offshore.
#
# Object prefixes (PrototypeBuilder.SetupPrefixedObjects): ROAD_/SOLID_ mesh colliders, DECO_/BLD_/WATER_ static looks,
# MOV_ nothing (the builder sets them up), MK_ empties.
#
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/HillLighthouse.py
import sys, os, math, random, json
import bpy
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg
import sumo_lib as S

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "HillLighthouse.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "HillLighthouse.blend")
REPORT = os.path.join(HERE, "HillLighthouse_report.json")

# ---- palette: the nearest cell there is (never a new one: other builds share the palette)
_orig = L.cell_of
_snap, _pal = {}, []


def near(h):
    h = h.lower().lstrip("#")
    if h in _snap:
        return _snap[h]
    if not _pal:
        for cy in range(16):
            for cx in range(16):
                r, g, b, a = L._cellpx(cx, cy)
                _pal.append(("%02x%02x%02x" % (r, g, b), (r, g, b)))
    rgb = tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
    best = min(_pal, key=lambda e: sum((e[1][k] - rgb[k]) ** 2 for k in range(3)))
    _snap[h] = best[0]
    return best[0]


L.cell_of = lambda h: _orig(near(h))
L.new_scene()
UP = (0, 0, 1)
DOWN = (0, 0, -1)

# ---- colours (cells that are on the palette now, chosen by their surface in Art/Surfaces/surfaces.json)
ROCK = ["7d746a", "8d8478", "5b5146"]          # RockCliff
ROCK_DARK, ROCK_LIGHT = "5b5146", "9e9c94"
WET, ALGAE, ALGAE2 = "585c54", "3f4d33", "2f3a27"   # Stone (dark, wet), Grass (weed)
LICHEN = "b5ad98"
SAND, SAND_WET, PEBBLE = "e6d3a8", "d9c79e", "8c7f6b"
GRASS = ["579940", "3f7a3a", "6ead4d"]
PAVE = ["b5ad98", "9e9e98", "d8d1be"]           # Stone
PATH = "8a8a85"
RAMP_A, RAMP_B, RAMP_SIDE, RAMP_SIDE2 = "9e9e98", "8a8a85", "7c7f76", "585c54"
WHITE, RED = "f4ecd8", "d62828"
PAINT_WHITE = "f2f2ed"
TRIM_WHITE = "f0ece0"
DARK, DARK2 = "2a2a2e", "1f1f24"
GLASS, LAMP, LENS = "3b4f60", "ffe27a", "ffe9a8"
WOOD, WOOD_DARK, ROOF = "6e4330", "4b3524", "a6402f"
DOOR_BLUE = "4f7fb0"
SEA_SHALLOW, SEA_MID, SEA_DEEP = "58a6b8", "3380bf", "2f4468"
POOL_WATER = "4aa58e"
FOAM = "f0ece0"
GOLD = "d9ad33"
BUOY_RED, BUOY_WHITE = "e63c32", "f2f2ed"
THRIFT = "f0b8c0"

# ---- layout (metres; Blender X = the islet's long axis, Unity x; Blender Y = Unity z)
LX, LY = 35.0, 16.0                 # islet half length / half width
PRX, PRY, PH = 10.0, 9.6, 2.0       # plateau half sizes and height
RHW = 3.6                           # causeway half width
RX0, RX1 = 10.0, 19.0               # causeway from the plateau edge to its foot
GAP = RHW + 0.25                    # straight plateau edge each side of the causeway
TOWER = (-29.0, 0.0)
SEA = -1.0
HILL_R = 6.0
BEACH_X0 = 25.0
LANES = (-21.5, 22.0)               # where the buoys roll across (all low shelf)
POOLS = [(-13.0, 12.3, 2.2), (13.0, -12.3, 2.2), (-8.0, 13.3, 1.3), (8.0, -13.3, 1.3)]
BOULDERS = [(-14.5, -12.5, 1.3), (14.5, 12.5, 1.3), (-9.0, -14.0, 1.1), (9.0, 14.0, 1.1), (-25.5, 9.5, 1.3), (28.5, 10.2, 1.2)]
HUT = (-31.0, -27.0, -10.5, -7.0)
SPAWNS = [(-16.0, 8.5), (16.0, -8.5), (-16.0, -8.5), (16.0, 8.5), (-2.0, 12.8), (2.0, -12.8), (2.0, 12.8), (-2.0, -12.8)]

rnd = random.Random(4041)
ROOT = mk("ARENA_04_lighthouse", (0, 0, 0))
INFO = {"objects": {}}


def hsh(x, y, k=0):
    v = math.sin(x * 12.9898 + y * 78.233 + k * 37.719) * 43758.5453
    return v - math.floor(v)


def smooth_noise(x, y):
    return 0.5 + 0.25 * math.sin(x * 0.55 + y * 0.31) * math.cos(y * 0.47 - x * 0.21) + 0.25 * math.sin(x * 1.3 - y * 1.7)


def pip(x, y, P):
    c = False
    n = len(P)
    j = n - 1
    for i in range(n):
        xi, yi = P[i]
        xj, yj = P[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            c = not c
        j = i
    return c


def seg_dist(px, py, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    l2 = dx * dx + dy * dy
    t = 0.0 if l2 < 1e-12 else max(0.0, min(1.0, ((px - a[0]) * dx + (py - a[1]) * dy) / l2))
    return math.hypot(px - a[0] - t * dx, py - a[1] - t * dy)


def loop_dist(x, y, P):
    return min(seg_dist(x, y, P[i], P[(i + 1) % len(P)]) for i in range(len(P)))


def build(mb, name, loc=(0, 0, 0)):
    ob = mb.build(name, loc=loc, parent=ROOT)
    return ob


# =====================================================================================================================
# Outlines
# =====================================================================================================================
def islet_outline(n=120):
    """Counter-clockwise, n points evenly spaced along it (offsets of it stay clean), a little ragged on the rock."""
    dense = []
    for i in range(2400):
        t = 2 * math.pi * i / 2400
        c, s = math.cos(t), math.sin(t)
        dense.append((LX * math.copysign(abs(c) ** 0.5, c), LY * math.copysign(abs(s) ** 0.5, s)))
    acc = [0.0]
    for i in range(1, len(dense) + 1):
        a, b = dense[i - 1], dense[i % len(dense)]
        acc.append(acc[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    total = acc[-1]
    P = []
    k = 0
    for i in range(n):
        target = total * i / n
        while acc[k + 1] < target:
            k += 1
        a, b = dense[k], dense[(k + 1) % len(dense)]
        f = (target - acc[k]) / max(1e-9, acc[k + 1] - acc[k])
        x, y = a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f
        u = 2 * math.pi * i / n
        rag = 0.0 if x > BEACH_X0 - 2 else 0.35 * (math.sin(5 * u + 0.4) + 0.6 * math.sin(11 * u + 1.3) + 0.4 * math.sin(23 * u))
        r = math.hypot(x, y)
        P.append((x + x / r * rag, y + y / r * rag))
    return P


def plateau_outline():
    """Counter-clockwise; straight edges at x = +-PRX between y = +-GAP where the causeways come up."""
    north, south = [], []
    n = 44
    for i in range(n):
        t = 2 * math.pi * (i + 0.5) / n
        c, s_ = math.cos(t), math.sin(t)
        j = 1.0 + 0.02 * math.sin(7 * t + 0.8) + 0.015 * math.sin(13 * t)
        x = max(-PRX, min(PRX, PRX * math.copysign(abs(c) ** 0.667, c) * j))
        y = PRY * math.copysign(abs(s_) ** 0.667, s_) * j
        if y > GAP + 0.15:
            north.append((x, y))
        elif y < -GAP - 0.15:
            south.append((x, y))
    north.sort(key=lambda p: math.atan2(p[1], p[0]))
    south.sort(key=lambda p: math.atan2(p[1], p[0]) % (2 * math.pi))
    return [(PRX, GAP)] + north + [(-PRX, GAP), (-PRX, -GAP)] + south + [(PRX, -GAP)]


ISLE = islet_outline()
PLAT = plateau_outline()


def pool_loop(cx, cy, r, n=14):
    return [(cx + r * (1 + 0.12 * math.sin(3 * k + cx)) * math.cos(2 * math.pi * k / n),
             cy + r * (0.85 + 0.1 * math.cos(2 * k + cy)) * math.sin(2 * math.pi * k / n)) for k in range(n)]


POOL_LOOPS = [pool_loop(*p) for p in POOLS]


def in_ramp(x, y, m=0.0):
    return RX0 - m <= abs(x) <= RX1 + m and abs(y) <= RHW + m


def calm(x, y):
    """Places the floor stays exactly level (under or beside built things, the buoys' lanes)."""
    if in_ramp(x, y, 1.2):
        return True
    if (x / (PRX + 1.6)) ** 2 + (y / (PRY + 1.6)) ** 2 < 1.0:
        return True
    if math.hypot(x - TOWER[0], y - TOWER[1]) < 5.6:
        return True
    if HUT[0] - 1.2 < x < HUT[1] + 1.2 and HUT[2] - 1.2 < y < HUT[3] + 1.2:
        return True
    if any(abs(x - l) < 2.0 for l in LANES):
        return True
    if any(math.hypot(x - px, y - py) < r + 1.0 for px, py, r in POOLS):
        return True
    if any(math.hypot(x - sx, y - sy) < 3.0 for sx, sy in SPAWNS):
        return True
    return False


def beach_edge(y):
    return BEACH_X0 + 0.9 * math.sin(y * 0.45 + 0.6)


def height(x, y):
    if x > BEACH_X0:
        return -(x - BEACH_X0) / 10.0 * 1.6
    if calm(x, y):
        return 0.0
    return 0.05 * math.sin(x * 1.3 + y * 0.7) * math.cos(y * 1.1 - x * 0.4)


# =====================================================================================================================
# The islet: shelves, beach, skirt
# =====================================================================================================================
def cdt_fill(loops, points):
    verts, edges = [], []
    for lp in loops:
        b = len(verts)
        for p in lp:
            verts.append(Vector((p[0], p[1])))
        for i in range(len(lp)):
            edges.append((b + i, b + (i + 1) % len(lp)))
    for p in points:
        verts.append(Vector((p[0], p[1])))
    vc, ed, fc, ov, oe, of = delaunay_2d_cdt(verts, edges, [], 0, 1e-5)
    return vc, fc


def build_isle():
    pts = []
    sp = 2.0
    for i in range(-40, 41):
        for j in range(-20, 21):
            x = i * sp + (hsh(i, j) - 0.5) * 0.9
            y = j * sp + (hsh(i, j, 1) - 0.5) * 0.9
            if not pip(x, y, ISLE) or loop_dist(x, y, ISLE) < 0.9:
                continue
            if pip(x, y, PLAT) or loop_dist(x, y, PLAT) < 0.7:
                continue
            if any(math.hypot(x - px, y - py) < r * 1.15 + 0.6 for px, py, r in POOLS):
                continue
            pts.append((x, y))
    # The beach's edge, the causeways' feet and sides, so colour changes and level patches follow clean lines.
    for k in range(-15, 16):
        y = k * 1.0
        x = beach_edge(y)
        if pip(x, y, ISLE) and loop_dist(x, y, ISLE) > 0.6:
            pts.append((x, y))
    vc, fc = cdt_fill([ISLE, PLAT] + POOL_LOOPS, pts)
    mb = MB()
    ntri = 0
    for f in fc:
        P = [vc[i] for i in f]
        cx = sum(p.x for p in P) / len(P)
        cy = sum(p.y for p in P) / len(P)
        if not pip(cx, cy, ISLE) or pip(cx, cy, PLAT) or any(pip(cx, cy, lp) for lp in POOL_LOOPS):
            continue
        Z = [height(p.x, p.y) for p in P]
        zc = sum(Z) / len(Z)
        dl = loop_dist(cx, cy, ISLE)
        if cx > beach_edge(cy):
            col = SAND_WET if zc < -0.75 else (PEBBLE if cx < beach_edge(cy) + 1.2 and hsh(cx, cy, 3) < 0.5 else SAND)
        else:
            n = smooth_noise(cx, cy)
            if dl < 1.4:
                col = WET if hsh(cx, cy, 5) < 0.55 else ALGAE
            elif dl < 2.6:
                col = ROCK_DARK if hsh(cx, cy, 6) < 0.7 else ALGAE
            else:
                col = ROCK[min(2, int(n * 3))]
                if hsh(cx, cy, 7) < 0.07:
                    col = LICHEN
        mb.face([(p.x, p.y, z) for p, z in zip(P, Z)], col, hint=UP)
        ntri += 1
    INFO["isle_tris"] = ntri
    build(mb, "ROAD_HillLighthouseIsle")

    # Skirt: from the lip down past the sea, out a little (a wet rim) then in under (nothing to land on below).
    n = len(ISLE)
    r0 = [(x, y, height(x, y)) for x, y in ISLE]
    o1 = S.offset_loop(ISLE, -0.55)
    o2 = S.offset_loop(ISLE, 2.4)
    o3 = S.offset_loop(ISLE, 6.0)
    r1 = [(o1[i][0], o1[i][1], r0[i][2] - 1.35) for i in range(n)]
    r2 = [(o2[i][0], o2[i][1], min(-6.0, r0[i][2] - 5.0)) for i in range(n)]
    r3 = [(o3[i][0], o3[i][1], -11.0) for i in range(n)]
    mb = MB()
    for k, (ra, rb) in enumerate(((r0, r1), (r1, r2), (r2, r3))):
        for i in range(n):
            j = (i + 1) % n
            if k == 0:
                col = WET if hsh(i, 0, 9) < 0.5 else ROCK_DARK
                if ra[i][0] > BEACH_X0 + 1:
                    col = SAND_WET
            elif k == 1:
                col = ALGAE if hsh(i, 1, 9) < 0.6 else ALGAE2
            else:
                col = ALGAE2
            q = [ra[i], ra[j], rb[j], rb[i]]
            # outward: away from the islet's middle line
            mx = sum(p[0] for p in q) / 4
            my = sum(p[1] for p in q) / 4
            mb.face(q, col, away=(max(-LX + 8, min(LX - 8, mx)) * 0.8, 0.0, sum(p[2] for p in q) / 4 + 0.0))
    build(mb, "SOLID_HillLighthouseIsleSkirt")


# =====================================================================================================================
# Plateau (the ring's rock) and the causeways
# =====================================================================================================================
def build_plateau():
    circ = S.circle(40, 6.9)
    inner = S.circle(14, 3.6, a0=0.2)
    pts = [(0.0, 0.0)] + inner
    for i in range(-6, 7):
        for j in range(-6, 7):
            x = i * 1.8 + (hsh(i, j, 11) - 0.5) * 0.6
            y = j * 1.8 + (hsh(i, j, 12) - 0.5) * 0.6
            if math.hypot(x, y) < 7.6 or not pip(x, y, PLAT) or loop_dist(x, y, PLAT) < 0.6:
                continue
            pts.append((x, y))
    vc, fc = cdt_fill([PLAT, circ], pts)
    mb = MB()
    for f in fc:
        P = [vc[i] for i in f]
        cx = sum(p.x for p in P) / len(P)
        cy = sum(p.y for p in P) / len(P)
        if not pip(cx, cy, PLAT):
            continue
        r = math.hypot(cx, cy)
        if r < 6.9:
            col = PAVE[int(hsh(cx, cy, 13) * 3)]
        elif abs(cy) < RHW and abs(cx) > 6.5:
            col = PATH
        elif loop_dist(cx, cy, PLAT) < 0.9:
            col = ROCK[1] if hsh(cx, cy, 14) < 0.6 else ROCK_LIGHT
        else:
            col = GRASS[int(hsh(cx, cy, 15) * 3)]
        mb.face([(p.x, p.y, PH) for p in P], col, hint=UP)
    build(mb, "ROAD_HillLighthousePlateau")

    # The cliff round it: strata stepping out a little, rough.
    n = len(PLAT)
    rings = [[(x, y, PH) for x, y in PLAT]]
    for k, (d, z) in enumerate(((-0.14, 1.45), (-0.3, 0.75), (-0.48, -0.3))):
        o = S.offset_loop(PLAT, d)
        ring = []
        for i, (x, y) in enumerate(o):
            straight = abs(PLAT[i][0]) >= PRX - 1e-6 and abs(PLAT[i][1]) <= GAP + 1e-6
            jx = 0.0 if straight else (hsh(i, k, 16) - 0.5) * 0.22
            jy = 0.0 if straight else (hsh(i, k, 17) - 0.5) * 0.22
            ring.append((x + jx, y + jy, z))
        rings.append(ring)
    mb = MB()
    strata = [(ROCK[1], ROCK_LIGHT), (ROCK[0], ROCK[2]), (ROCK_DARK, ROCK[0])]
    for k in range(3):
        ra, rb = rings[k], rings[k + 1]
        for i in range(n):
            j = (i + 1) % n
            col = strata[k][0] if hsh(i, k, 18) < 0.65 else strata[k][1]
            mb.face([ra[i], ra[j], rb[j], rb[i]], col, away=(0, 0, (ra[i][2] + rb[i][2]) / 2))
    build(mb, "SOLID_HillLighthousePlateauCliff")

    # Ring paint (+0.015 rung) and the crown in the middle (+0.03), on the paved disc.
    mb = MB()
    N = 48
    for i in range(N):
        a0, a1 = 2 * math.pi * i / N, 2 * math.pi * (i + 1) / N
        col = PAINT_WHITE if (i // 2) % 2 == 0 else RED
        z = PH + 0.015
        q = [(HILL_R - 0.22) * math.cos(a0), (HILL_R - 0.22) * math.sin(a0)]
        mb.face([(q[0], q[1], z), ((HILL_R + 0.22) * math.cos(a0), (HILL_R + 0.22) * math.sin(a0), z),
                 ((HILL_R + 0.22) * math.cos(a1), (HILL_R + 0.22) * math.sin(a1), z),
                 ((HILL_R - 0.22) * math.cos(a1), (HILL_R - 0.22) * math.sin(a1), z)], col, hint=UP)
    S.crown(mb, 0, 0, PH + 0.03, s=1.4, color=GOLD)
    # a compass rose round the crown (lighthouse keepers' brass), +0.03 rung, clear of the crown
    for k in range(8):
        a = math.radians(45 * k)
        ln = 3.0 if k % 2 == 0 else 2.2
        ca, sa = math.cos(a), math.sin(a)
        w = 0.28
        mb.face([(2.3 * ca - w * sa, 2.3 * sa + w * ca, PH + 0.03), ((ln + 0.3) * ca, (ln + 0.3) * sa, PH + 0.03),
                 (2.3 * ca + w * sa, 2.3 * sa - w * ca, PH + 0.03)], GOLD if k % 2 == 0 else DARK, hint=UP)
    build(mb, "DECO_HillLighthouseRingPaint")

    # Sea thrift and grass tufts along the plateau's grassy rim (no bottoms, sunk into the top).
    mb = MB()
    for i in range(0, len(PLAT), 2):
        x, y = PLAT[i]
        if abs(y) < GAP + 1.0:
            continue
        L_ = math.hypot(x, y)
        fx, fy = x - x / L_ * 1.3, y - y / L_ * 1.3
        h = 0.25 + 0.2 * hsh(i, 0, 19)
        col = THRIFT if hsh(i, 1, 19) < 0.45 else GRASS[2]
        base = S.circle(5, 0.32, fx, fy, a0=hsh(i, 2, 19))
        for k in range(5):
            a, b = base[k], base[(k + 1) % 5]
            mb.face([(a[0], a[1], PH - 0.05), (b[0], b[1], PH - 0.05), (fx, fy, PH + h)], col if k % 2 else GRASS[0], away=(fx, fy, PH))
    build(mb, "DECO_HillLighthouseTufts")


def build_causeways():
    for side, tag in ((1, "E"), (-1, "W")):
        mb = MB()
        N = 9

        def z_at(x):
            return PH * (1.0 - (abs(x) - RX0) / (RX1 - RX0))
        for s in range(N):
            xa = side * (RX0 + (RX1 - RX0) * s / N)
            xb = side * (RX0 + (RX1 - RX0) * (s + 1) / N)
            col = RAMP_A if s % 2 == 0 else RAMP_B
            mb.face([(xa, -RHW, z_at(xa)), (xb, -RHW, z_at(xb)), (xb, RHW, z_at(xb)), (xa, RHW, z_at(xa))], col, hint=UP)
            for yy, sg in ((RHW, 1), (-RHW, -1)):
                col = RAMP_SIDE if (s + (sg > 0)) % 2 == 0 else RAMP_SIDE2
                mb.face([(xa, yy, -0.15), (xb, yy, -0.15), (xb, yy, z_at(xb)), (xa, yy, z_at(xa))], col, hint=(0, sg, 0))
        build(mb, "ROAD_HillLighthouseRamp_" + tag)

        # Curbs along both sides (on the slope, no bottoms), stopping short of the plateau.
        mb = MB()
        for sg in (1, -1):
            y0, y1 = sg * (RHW - 0.38), sg * (RHW - 0.03)
            xa, xb = side * (RX0 + 0.6), side * (RX1 - 0.15)
            za, zb = z_at(xa), z_at(xb)
            H = 0.3
            c = ((xa + xb) / 2, (y0 + y1) / 2, (za + zb) / 2 + H / 2)
            pts = {
                "a0": (xa, y0, za), "a1": (xa, y1, za), "b0": (xb, y0, zb), "b1": (xb, y1, zb),
            }
            A0, A1, B0, B1 = pts["a0"], pts["a1"], pts["b0"], pts["b1"]
            T = lambda p: (p[0], p[1], p[2] + H)
            mb.face([T(A0), T(B0), T(B1), T(A1)], PAINT_WHITE, away=(c[0], c[1], c[2] - 5))
            mb.face([A0, B0, T(B0), T(A0)], RAMP_SIDE, away=c)
            mb.face([A1, B1, T(B1), T(A1)], RAMP_SIDE, away=c)
            mb.face([A0, A1, T(A1), T(A0)], RAMP_SIDE, away=c)
            mb.face([B0, B1, T(B1), T(B0)], RAMP_SIDE, away=c)
        build(mb, "SOLID_HillLighthouseCurbs_" + tag)

    # Lifebuoy stands beside the causeways' feet.
    mb = MB()
    for sx in (1, -1):
        for sy in (1, -1):
            x, y = sx * 19.9, sy * (RHW + 1.0)
            mb.box(x - 0.09, x + 0.09, y - 0.09, y + 0.09, -0.05, 1.7, PAINT_WHITE, bottom=False)
            # ring: an octagon band facing along x (towards the causeway foot), hung on the post's side
            cx, cz = x - sx * 0.12, 1.15
            ro, ri = 0.42, 0.26
            for k in range(8):
                a0, a1 = 2 * math.pi * k / 8, 2 * math.pi * (k + 1) / 8
                col = "f2801a" if k % 2 == 0 else PAINT_WHITE
                P = [(cx, y + ro * math.cos(a0), cz + ro * math.sin(a0)), (cx, y + ro * math.cos(a1), cz + ro * math.sin(a1)),
                     (cx, y + ri * math.cos(a1), cz + ri * math.sin(a1)), (cx, y + ri * math.cos(a0), cz + ri * math.sin(a0))]
                mb.face(P, col, hint=(-sx, 0, 0))
                P2 = [(p[0] + sx * 0.06, p[1], p[2]) for p in P]
                mb.face(P2, col, hint=(sx, 0, 0))
    build(mb, "SOLID_HillLighthouseStands")


# =====================================================================================================================
# The lighthouse
# =====================================================================================================================
def build_tower():
    tx, ty = TOWER
    mb = MB()
    n = 20
    # plinth: granite drum r 4.0 to z 1.3 with a chamfer, block courses
    pl = [(4.0, -0.15), (4.0, 0.45), (4.0, 0.9), (3.86, 1.3)]
    rings = [S.ringz(S.circle(n, r, tx, ty, a0=0.08), z) for r, z in pl]
    for k in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            col = PAVE[(i + k) % 2] if k < 2 else PAVE[2]
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], col, away=(tx, ty, (rings[k][i][2] + rings[k + 1][i][2]) / 2))
    mb.face(rings[-1], PAVE[2], hint=UP)
    # body: 6 bands red / white, tapering 3.5 -> 2.75
    zc = [1.3, 4.25, 7.2, 10.15, 13.1, 16.05, 18.6]
    rr = lambda z: 3.5 - (z - 1.3) / (18.6 - 1.3) * 0.75
    body = [S.ringz(S.circle(n, rr(z), tx, ty), z) for z in zc]
    cols = [WHITE, RED, WHITE, RED, WHITE, RED]
    for k in range(len(body) - 1):
        for i in range(n):
            j = (i + 1) % n
            mb.face([body[k][i], body[k][j], body[k + 1][j], body[k + 1][i]], cols[k], away=(tx, ty, zc[k]))
    # corbel out to the gallery, the gallery deck (dark iron)
    top = [S.ringz(S.circle(n, rr(18.6), tx, ty), 18.6), S.ringz(S.circle(n, 3.65, tx, ty), 19.2),
           S.ringz(S.circle(n, 3.65, tx, ty), 19.5)]
    for k, col in enumerate((TRIM_WHITE, DARK)):
        for i in range(n):
            j = (i + 1) % n
            mb.face([top[k][i], top[k][j], top[k + 1][j], top[k + 1][i]], col, away=(tx, ty, 18.0 if k == 0 else 19.35))
    mb.face(top[-1], DARK, hint=UP)
    # gallery railing: posts and a top rail (open ribbon: outer band, inner band, top)
    for k in range(16):
        a = 2 * math.pi * k / 16 + 0.1
        px, py = tx + 3.45 * math.cos(a), ty + 3.45 * math.sin(a)
        S.obox(mb, px, py, a, 0.05, 0.05, 19.5, 20.42, DARK2, skip=("bottom", "top"))
    ro_, ri_ = S.circle(32, 3.52, tx, ty), S.circle(32, 3.38, tx, ty)
    for i in range(32):
        j = (i + 1) % 32
        mb.face([(ro_[i][0], ro_[i][1], 20.42), (ro_[j][0], ro_[j][1], 20.42), (ro_[j][0], ro_[j][1], 20.56), (ro_[i][0], ro_[i][1], 20.56)], DARK2, away=(tx, ty, 20.5))
        mb.face([(ri_[i][0], ri_[i][1], 20.42), (ri_[j][0], ri_[j][1], 20.42), (ri_[j][0], ri_[j][1], 20.56), (ri_[i][0], ri_[i][1], 20.56)], DARK2, hint=(tx - ri_[i][0], ty - ri_[i][1], 0))
        mb.face([(ri_[i][0], ri_[i][1], 20.56), (ri_[j][0], ri_[j][1], 20.56), (ro_[j][0], ro_[j][1], 20.56), (ro_[i][0], ro_[i][1], 20.56)], DARK2, hint=UP)
        mb.face([(ri_[i][0], ri_[i][1], 20.42), (ri_[j][0], ri_[j][1], 20.42), (ro_[j][0], ro_[j][1], 20.42), (ro_[i][0], ro_[i][1], 20.42)], DARK2, hint=DOWN)
    # watch room (red drum) to 20.6, the glazing's frame, the cap ring, the roof cone, ventilator, rod
    wr = [S.ringz(S.circle(16, 2.3, tx, ty), 19.5), S.ringz(S.circle(16, 2.3, tx, ty), 20.6)]
    for i in range(16):
        j = (i + 1) % 16
        mb.face([wr[0][i], wr[0][j], wr[1][j], wr[1][i]], RED, away=(tx, ty, 20.0))
    mb.face(wr[1], DARK, hint=UP)
    for k in range(8):
        a = 2 * math.pi * k / 8
        S.obox(mb, tx + 2.13 * math.cos(a), ty + 2.13 * math.sin(a), a, 0.07, 0.07, 20.6, 23.0, DARK2, skip=("bottom", "top"))
    cap = [S.ringz(S.circle(16, 2.3, tx, ty), 23.0), S.ringz(S.circle(16, 2.3, tx, ty), 23.25),
           S.ringz(S.circle(16, 2.5, tx, ty), 23.25), S.ringz(S.circle(16, 0.32, tx, ty), 25.0)]
    for i in range(16):
        j = (i + 1) % 16
        mb.face([cap[0][i], cap[0][j], cap[1][j], cap[1][i]], DARK, away=(tx, ty, 23.1))
        mb.face([cap[2][i], cap[2][j], cap[3][j], cap[3][i]], RED, away=(tx, ty, 23.0))
    # underside of the roof's eave (open ring between r 2.3 and 2.5) and its bottom over the glass
    for i in range(16):
        j = (i + 1) % 16
        mb.face([cap[1][i], cap[1][j], cap[2][j], cap[2][i]], DARK, hint=DOWN)
    mb.face(S.ringz(S.circle(16, 2.3, tx, ty), 23.0), DARK, hint=DOWN)
    vb = [(0.0, 24.95), (0.3, 25.08), (0.36, 25.3), (0.24, 25.52), (0.0, 25.6)]
    vr = [S.ringz(S.circle(8, max(r, 0.001), tx, ty), z) for r, z in vb]
    for k in range(len(vr) - 1):
        for i in range(8):
            j = (i + 1) % 8
            mb.face([vr[k][i], vr[k][j], vr[k + 1][j], vr[k + 1][i]], DARK, away=(tx, ty, 25.3))
    S.obox(mb, tx, ty, 0.0, 0.03, 0.03, 25.6, 26.0, DARK2, skip=("bottom",))
    # door (east, facing the plateau) with its steps, windows climbing round the tower
    S.obox(mb, tx + 3.42, ty, 0.0, 0.14, 0.62, 1.3, 3.35, WOOD, skip=("bottom",))
    S.obox(mb, tx + 3.46, ty, 0.0, 0.14, 0.78, 3.37, 3.6, PAINT_WHITE)
    for k, (dx, hw, z1) in enumerate(((5.6, 1.15, 0.42), (5.05, 1.05, 0.85), (4.5, 0.95, 1.28))):
        x0 = tx + 3.7
        c = ((x0 + tx + dx) / 2, ty, 0)
        mb.face([(x0, ty - hw, z1), (tx + dx, ty - hw, z1), (tx + dx, ty + hw, z1), (x0, ty + hw, z1)], PAVE[k % 2], hint=UP)
        mb.face([(tx + dx, ty - hw, -0.1), (tx + dx, ty + hw, -0.1), (tx + dx, ty + hw, z1), (tx + dx, ty - hw, z1)], PAVE[2], hint=(1, 0, 0))
        for sg in (1, -1):
            mb.face([(x0, ty + sg * hw, -0.1), (tx + dx, ty + sg * hw, -0.1), (tx + dx, ty + sg * hw, z1), (x0, ty + sg * hw, z1)], PAVE[2], hint=(0, sg, 0))
    for k, z in enumerate((5.2, 8.6, 12.0, 15.2)):
        a = math.radians(70 + 95 * k)
        r = rr(z + 0.5)
        S.obox(mb, tx + (r - 0.1) * math.cos(a), ty + (r - 0.1) * math.sin(a), a, 0.2, 0.33, z, z + 1.0, GLASS)
        S.obox(mb, tx + (r - 0.02) * math.cos(a), ty + (r - 0.02) * math.sin(a), a, 0.14, 0.42, z - 0.16, z - 0.03, PAINT_WHITE)
    ob = build(mb, "SOLID_HillLighthouseTower")

    # glazing (the builder gives it a see-through glass material)
    mb = MB()
    g = S.circle(8, 2.1, tx, ty)
    for i in range(8):
        j = (i + 1) % 8
        mb.face([(g[i][0], g[i][1], 20.6), (g[j][0], g[j][1], 20.6), (g[j][0], g[j][1], 23.0), (g[i][0], g[i][1], 23.0)], GLASS, away=(tx, ty, 21.8))
    build(mb, "DECO_HillLighthouseGlass")

    # the lamp: a lens drum with two beam panels, pivot on the tower's axis (turned in code)
    mb = MB()
    lr = [S.ringz(S.circle(10, 0.55), 0.0), S.ringz(S.circle(10, 0.62), 0.5), S.ringz(S.circle(10, 0.62), 1.3), S.ringz(S.circle(10, 0.4), 1.75)]
    for k in range(len(lr) - 1):
        for i in range(10):
            j = (i + 1) % 10
            mb.face([lr[k][i], lr[k][j], lr[k + 1][j], lr[k + 1][i]], LENS if k == 1 else DARK, away=(0, 0, 0.9))
    mb.face(lr[-1], DARK, hint=UP)
    for sg in (1, -1):
        S.obox(mb, sg * 0.95, 0.0, 0.0, 0.32, 0.42, 0.45, 1.35, LAMP)
    build(mb, "MOV_HillLighthouseLamp", loc=(tx, ty, 20.62))


def build_hut():
    x0, x1, y0, y1 = HUT
    zt, zr = 2.6, 3.95
    ym = (y0 + y1) / 2
    mb = MB()
    c = ((x0 + x1) / 2, ym, 1.5)
    for x, sg in ((x0, -1), (x1, 1)):
        mb.face([(x, y0, -0.1), (x, y1, -0.1), (x, y1, zt), (x, ym, zr), (x, y0, zt)], WHITE, hint=(sg, 0, 0))
    for y, sg in ((y0, -1), (y1, 1)):
        mb.face([(x0, y, -0.1), (x1, y, -0.1), (x1, y, zt), (x0, y, zt)], WHITE, hint=(0, sg, 0))
    # roof: two slabs 0.14 thick with eaves, ridge cap
    ox = 0.35
    for ye, sg in ((y0 - 0.4, -1), (y1 + 0.4, 1)):
        t = (ye - ym) / ((y0 if sg < 0 else y1) - ym)
        ze = zr + (zt - zr) * t
        A = [(x0 - ox, ym, zr), (x1 + ox, ym, zr), (x1 + ox, ye, ze), (x0 - ox, ye, ze)]
        B = [(p[0], p[1], p[2] + 0.16) for p in A]
        mb.face(B, ROOF, away=(c[0], ym, 0.0))
        mb.face(A, WOOD_DARK, away=(c[0], ym, 10.0))
        mb.face([A[2], A[3], B[3], B[2]], WOOD_DARK, hint=(0, sg, 0))
        for xa, k in ((x0 - ox, -1), (x1 + ox, 1)):
            idx = (0, 3) if k < 0 else (1, 2)
            mb.face([A[idx[0]], A[idx[1]], B[idx[1]], B[idx[0]]], WOOD_DARK, hint=(k, 0, 0))
    S.obox(mb, (x0 + x1) / 2, ym, 0.0, (x1 - x0) / 2 + ox + 0.05, 0.16, zr + 0.06, zr + 0.3, DARK)
    # chimney through the north slope
    S.obox(mb, x0 + 1.0, ym + 0.8, 0.0, 0.38, 0.38, 3.0, 4.75, PAVE[0], skip=("bottom", "top"))
    S.obox(mb, x0 + 1.0, ym + 0.8, 0.0, 0.46, 0.46, 4.75, 4.95, DARK)
    # door (east), windows (north, south), a lamp over the door
    S.obox(mb, x1 + 0.04, ym, 0.0, 0.08, 0.5, 0.0, 1.95, DOOR_BLUE, skip=("bottom",))
    for y, sg in ((y1, 1), (y0, -1)):
        for xx in (x0 + 1.1, x1 - 1.1):
            S.obox(mb, xx, y + sg * 0.03, 0.0, 0.5, 0.06, 0.95, 1.95, DOOR_BLUE)
            S.obox(mb, xx, y + sg * 0.07, 0.0, 0.38, 0.06, 1.05, 1.85, GLASS)
    S.obox(mb, x0 - 0.03, ym, 0.0, 0.06, 0.5, 0.95, 1.95, DOOR_BLUE)
    S.obox(mb, x0 - 0.07, ym, 0.0, 0.06, 0.38, 1.05, 1.85, GLASS)
    build(mb, "SOLID_HillLighthouseHut")

    # lobster pots and a flag mast by the hut
    mb = MB()
    for k, (px, py, z0) in enumerate(((-26.0, -11.3, -0.05), (-25.2, -11.0, -0.05), (-25.65, -11.17, 0.56))):
        S.obox(mb, px, py, 0.15 * k, 0.34, 0.26, z0, z0 + 0.6 - 0.02 * k, WOOD if k != 1 else "7a5a3c", skip=("bottom",))
        S.obox(mb, px, py, 0.15 * k, 0.37, 0.29, z0 + 0.12 + 0.01 * k, z0 + 0.2 + 0.01 * k, "3b5a35")
    S.obox(mb, -33.0, -5.5, 0.0, 0.07, 0.07, -0.05, 7.0, PAINT_WHITE, skip=("bottom",))
    mb.face([(-33.0, -5.5, 6.95), (-33.0, -3.4, 6.55), (-33.0, -5.5, 6.15)], "1f47b8", hint=(1, 0, 0))
    mb.face([(-33.03, -5.5, 6.95), (-33.03, -3.4, 6.55), (-33.03, -5.5, 6.15)], "1f47b8", hint=(-1, 0, 0))
    build(mb, "SOLID_HillLighthouseYard")


# =====================================================================================================================
# Shelf dressing: boulders, tide pools, beach things
# =====================================================================================================================
def rock_blob(mb, cx, cy, cz, r, seed, squash=1.0, sink=0.35):
    R = random.Random(seed)
    nu, nv = 8, 5
    pts = []
    for v in range(nv + 1):
        phi = math.pi * v / nv
        row = []
        for u in range(nu):
            th = 2 * math.pi * u / nu + (0.3 if v % 2 else 0.0)
            k = 1.0 + R.uniform(-0.16, 0.16) if 0 < v < nv else 1.0
            x = cx + r * k * math.sin(phi) * math.cos(th)
            y = cy + r * k * math.sin(phi) * math.sin(th) * 0.85
            z = cz - sink + r * squash * (1 + math.cos(phi)) * 0.62
            row.append((x, y, z))
        pts.append(row)
    for v in range(nv):
        for u in range(nu):
            w = (u + 1) % nu
            a, b, c, d = pts[v][u], pts[v][w], pts[v + 1][w], pts[v + 1][u]
            zc = (a[2] + c[2]) / 2
            if zc < cz + 0.15:
                col = WET if R.random() < 0.6 else ALGAE
            else:
                col = ROCK_LIGHT if R.random() < 0.3 else (LICHEN if R.random() < 0.15 else ROCK[1 + (u + v) % 2])
            mb.face([a, b, c, d], col, away=(cx, cy, cz))


def build_dressing():
    mb = MB()
    for k, (x, y, r) in enumerate(BOULDERS):
        rock_blob(mb, x, y, height(x, y), r, 100 + k)
    build(mb, "SOLID_HillLighthouseBoulders")

    # tide pool basins (drivable, 0.4 deep), their water (see-through in game), the life in them
    mb = MB()
    mw = MB()
    ml = MB()
    for (cx, cy, r), lp in zip(POOLS, POOL_LOOPS):
        n = len(lp)
        inner = [(cx + (x - cx) * 0.8, cy + (y - cy) * 0.8) for x, y in lp]
        for i in range(n):
            j = (i + 1) % n
            mb.face([(lp[i][0], lp[i][1], 0.0), (lp[j][0], lp[j][1], 0.0), (inner[j][0], inner[j][1], -0.4), (inner[i][0], inner[i][1], -0.4)],
                    WET if i % 3 else ALGAE, hint=(cx - lp[i][0], cy - lp[i][1], 0.6))
            mb.face([(cx, cy, -0.4), (inner[i][0], inner[i][1], -0.4), (inner[j][0], inner[j][1], -0.4)], "5a4332" if i % 2 else "6e5640", hint=UP)
        wl = [(cx + (x - cx) * 0.96, cy + (y - cy) * 0.96, -0.14) for x, y in lp]
        for i in range(n):
            j = (i + 1) % n
            mw.face([(cx, cy, -0.14), wl[i], wl[j]], POOL_WATER, hint=UP)
        R = random.Random(int(cx * 10 + cy))
        # starfish
        for s in range(2):
            sx, sy = cx + R.uniform(-0.5, 0.5) * r * 0.6, cy + R.uniform(-0.5, 0.5) * r * 0.6
            a0 = R.uniform(0, 6.28)
            star = []
            for k in range(10):
                rr = 0.42 if k % 2 == 0 else 0.15
                star.append((sx + rr * math.cos(a0 + k * math.pi / 5), sy + rr * math.sin(a0 + k * math.pi / 5), -0.37 + 0.01 * s))
            for k in range(10):
                ml.face([(sx, sy, -0.37 + 0.01 * s), star[k], star[(k + 1) % 10]], "f2801a" if s == 0 else "e63c32", hint=UP)
        # anemones and weed
        for s in range(4):
            a = R.uniform(0, 6.28)
            ax, ay = cx + math.cos(a) * r * 0.5, cy + math.sin(a) * r * 0.5
            base = S.circle(5, 0.14, ax, ay)
            for k in range(5):
                p, q = base[k], base[(k + 1) % 5]
                ml.face([(p[0], p[1], -0.42), (q[0], q[1], -0.42), (ax, ay, -0.24)], "d9453a" if s % 2 else "38853d", away=(ax, ay, -0.5))
    build(mb, "ROAD_HillLighthousePools")
    build(mw, "WATER_HillLighthousePoolWater")
    build(ml, "DECO_HillLighthousePoolLife")

    # beach: a rowboat pulled up, driftwood, a couple of rocks
    mb = MB()
    bx, by, ang = 29.0, -9.5, math.radians(-25)
    ca, sa = math.cos(ang), math.sin(ang)
    zb = height(bx, by)
    prof = [(-2.0, 0.0, 0.55), (-1.6, 0.55, 0.6), (0.0, 0.75, 0.6), (1.4, 0.55, 0.62), (2.1, 0.0, 0.8)]
    gnd = zb - 0.15
    top_l, top_r, bot_l, bot_r = [], [], [], []
    for u, hw, h in prof:
        top_l.append((u, hw, gnd + h + 0.15))
        top_r.append((u, -hw, gnd + h + 0.15))
        bot_l.append((u, hw * 0.55, gnd))
        bot_r.append((u, -hw * 0.55, gnd))
    T = lambda p: (bx + ca * p[0] - sa * p[1], by + sa * p[0] + ca * p[1], p[2])
    for i in range(len(prof) - 1):
        for side in (top_l, top_r):
            bot = bot_l if side is top_l else bot_r
            mb.face([T(side[i]), T(side[i + 1]), T(bot[i + 1]), T(bot[i])], "f2f2ed" if side is top_l else "1f47b8", away=(bx, by, gnd + 0.4))
        mb.face([T(bot_l[i]), T(bot_l[i + 1]), T(bot_r[i + 1]), T(bot_r[i])], WOOD_DARK, hint=DOWN)
    # its open inside: a deck of planks just under the gunwale and two thwarts
    deck = [T((u, hw * 0.92, gnd + h * 0.55)) for u, hw, h in prof] + [T((u, -hw * 0.92, gnd + h * 0.55)) for u, hw, h in reversed(prof)]
    mb.face(deck, "9a5a3c", hint=UP)
    for u in (-0.7, 0.6):
        S.obox(mb, *T((u, 0, 0))[:2], ang + math.pi / 2, 0.66, 0.12, gnd + 0.5, gnd + 0.6, "c48d55")
    # driftwood logs
    for k, (x, y, a, ln) in enumerate(((31.0, 4.0, 0.4, 2.6), (27.5, 12.0, -0.7, 1.8), (33.0, -3.0, 1.2, 1.5))):
        z = height(x, y)
        S.obox(mb, x, y, a, ln / 2, 0.16, z - 0.1, z + 0.2, "735233" if k % 2 else "8a6a2e", skip=("bottom",))
    build(mb, "SOLID_HillLighthouseBeach")

    # A foam line where the beach meets the sea, and a ring of foam round the rocky lip.
    mb = MB()
    xw = BEACH_X0 + 0.97 / 1.6 * 10.0
    ylim = 12.0
    for k in range(-12, 12):
        y0, y1 = k * 1.0, (k + 1) * 1.0
        if abs(y0) > ylim or abs(y1) > ylim:
            continue
        w0 = 0.6 + 0.4 * hsh(k, 0, 21)
        w1 = 0.6 + 0.4 * hsh(k + 1, 0, 21)
        mb.face([(xw + 0.05, y0, SEA + 0.03), (xw + 0.05, y1, SEA + 0.03), (xw + w1, y1, SEA + 0.03), (xw + w0, y0, SEA + 0.03)], FOAM, hint=UP)
    # per rock-lip segment a dash of foam along its own outward normal, trimmed at the ends (no overlap at bends),
    # neighbours alternately 5 mm apart in height so no two ever share a plane
    n = len(ISLE)
    for i in range(n):
        j = (i + 1) % n
        if ISLE[i][0] > BEACH_X0 + 1.5 or ISLE[j][0] > BEACH_X0 + 1.5:
            continue
        if hsh(i, 0, 22) < 0.22:
            continue
        ax, ay = ISLE[i]
        bx, by = ISLE[j]
        dx, dy = bx - ax, by - ay
        ln = math.hypot(dx, dy)
        nx, ny = dy / ln, -dx / ln            # outward for a counter-clockwise loop
        t0, t1 = 0.1, 0.9
        w0, w1 = 0.45, 0.45 + 0.5 + 0.6 * hsh(i, 1, 22)
        z = SEA + (0.03 if i % 2 == 0 else 0.035)
        P0 = (ax + dx * t0, ay + dy * t0)
        P1 = (ax + dx * t1, ay + dy * t1)
        mb.face([(P0[0] + nx * w0, P0[1] + ny * w0, z), (P1[0] + nx * w0, P1[1] + ny * w0, z),
                 (P1[0] + nx * w1 * 0.8, P1[1] + ny * w1 * 0.8, z), (P0[0] + nx * w1, P0[1] + ny * w1, z)], FOAM, hint=UP)
    build(mb, "DECO_HillLighthouseFoam")


# =====================================================================================================================
# Sea and the world round it
# =====================================================================================================================
def build_sea():
    n = 120
    inner = list(ISLE)                        # the lip's line (under the skirt from there in: hidden)
    shallow = S.offset_loop(ISLE, -8.0)

    # the outer rings on the same bearings as the shallow ring's points (so no quad folds over its neighbour)
    def on_ellipse(p, ax, ay):
        phi = math.atan2(p[1], p[0])
        c, s_ = math.cos(phi), math.sin(phi)
        r = 1.0 / math.sqrt((c / ax) ** 2 + (s_ / ay) ** 2)
        if ax < 100:
            r *= 1.0 + 0.09 * math.sin(5 * phi + 0.7) + 0.05 * math.sin(11 * phi + 2.0)
        return (r * c, r * s_)
    mid = [on_ellipse(p, 70.0, 46.0) for p in shallow]
    far = [on_ellipse(p, 520.0, 520.0) for p in shallow]
    mb = MB()
    loops = [(inner, shallow, SEA_SHALLOW), (shallow, mid, SEA_MID), (mid, far, SEA_DEEP)]
    for A, B, col in loops:
        for i in range(n):
            j = (i + 1) % n
            mb.face([(A[i][0], A[i][1], SEA), (A[j][0], A[j][1], SEA), (B[j][0], B[j][1], SEA), (B[i][0], B[i][1], SEA)], col, hint=UP)
    c = [(x * 0.3, y * 0.3) for x, y in inner]
    for i in range(n):
        j = (i + 1) % n
        mb.face([(c[i][0], c[i][1], SEA), (c[j][0], c[j][1], SEA), (inner[j][0], inner[j][1], SEA), (inner[i][0], inner[i][1], SEA)], SEA_SHALLOW, hint=UP)
        mb.face([(0, 0, SEA), (c[i][0], c[i][1], SEA), (c[j][0], c[j][1], SEA)], SEA_SHALLOW, hint=UP)
    build(mb, "WATER_HillLighthouseSea")

    # sea stacks with white-topped heads
    mb = MB()
    for k, (x, y, r, h) in enumerate(((-78.0, -52.0, 5.0, 14.0), (-104.0, 26.0, 7.0, 9.0), (92.0, -66.0, 6.0, 18.0), (120.0, 30.0, 4.5, 11.0), (-60.0, 70.0, 3.5, 7.0))):
        R = random.Random(300 + k)
        rings = []
        for z, rf in ((-4.0, 1.25), (SEA + 0.6, 1.1), (h * 0.5, 0.92), (h * 0.85, 0.75), (h, 0.5)):
            rings.append([(x + r * rf * (1 + R.uniform(-0.12, 0.12)) * math.cos(2 * math.pi * i / 9), y + r * rf * (1 + R.uniform(-0.12, 0.12)) * math.sin(2 * math.pi * i / 9), z) for i in range(9)])
        for q in range(len(rings) - 1):
            for i in range(9):
                j = (i + 1) % 9
                col = [ALGAE2, ROCK[0], ROCK[1], ROCK[2]][q]
                if q == 3 and R.random() < 0.4:
                    col = "d8d1be"
                mb.face([rings[q][i], rings[q][j], rings[q + 1][j], rings[q + 1][i]], col, away=(x, y, (rings[q][i][2] + rings[q + 1][i][2]) / 2))
        mb.face(rings[-1], "d8d1be", hint=UP)
    build(mb, "DECO_HillLighthouseStacks")

    # the far coast to the north: cliffs, downs, a white village with red roofs, a church tower
    mb = MB()
    xs = [-420 + 20 * i for i in range(43)]
    R = random.Random(77)
    front = [(x, 330 + 22 * math.sin(x * 0.011) + R.uniform(-5, 5)) for x in xs]
    tops = [15 + 6 * math.sin(x * 0.009 + 1.0) + R.uniform(-2.5, 2.5) for x in xs]
    back = [(x, y + 60) for x, y in front]
    for i in range(len(xs) - 1):
        a, b = front[i], front[i + 1]
        za, zb = tops[i], tops[i + 1]
        mb.face([(a[0], a[1], -2.0), (b[0], b[1], -2.0), (b[0], b[1] + 3, zb * 0.55), (a[0], a[1] + 3, za * 0.55)], ROCK[R.randrange(3)] if R.random() < 0.7 else ROCK_LIGHT, hint=(0, -1, 0.1))
        mb.face([(a[0], a[1] + 3, za * 0.55), (b[0], b[1] + 3, zb * 0.55), (b[0], b[1] + 6, zb), (a[0], a[1] + 6, za)], (ROCK_LIGHT, ROCK[1], PAVE[2])[R.randrange(3)], hint=(0, -1, 0.2))
        mb.face([(a[0], a[1] + 6, za), (b[0], b[1] + 6, zb), (back[i + 1][0], back[i + 1][1], zb + 14), (back[i][0], back[i][1], za + 14)], GRASS[i % 3], hint=UP)
    build(mb, "BLD_HillLighthouseCoast")
    mb = MB()
    for k in range(14):
        x = 40 + k * 9.5 + R.uniform(-2, 2)
        i = int((x + 420) / 20)
        t = (x - xs[i]) / 20.0
        y0 = front[i][1] + (front[i + 1][1] - front[i][1]) * t + 14 + R.uniform(0, 14)
        zt = tops[i] + (tops[i + 1] - tops[i]) * t
        z0 = zt + (y0 - (front[i][1] + 6)) / 60 * 14 - 0.5
        w, d, h = R.uniform(4, 6.5), R.uniform(4, 5.5), R.uniform(3.5, 5)
        mb.box(x - w / 2, x + w / 2, y0 - d / 2, y0 + d / 2, z0, z0 + h, WHITE, bottom=False)
        mb.face([(x - w / 2 - 0.3, y0 - d / 2 - 0.3, z0 + h + 0.02), (x + w / 2 + 0.3, y0 - d / 2 - 0.3, z0 + h + 0.02), (x + w / 2 + 0.3, y0, z0 + h + 2.2), (x - w / 2 - 0.3, y0, z0 + h + 2.2)], ROOF, hint=(0, -1, 1))
        mb.face([(x - w / 2 - 0.3, y0 + d / 2 + 0.3, z0 + h + 0.02), (x + w / 2 + 0.3, y0 + d / 2 + 0.3, z0 + h + 0.02), (x + w / 2 + 0.3, y0, z0 + h + 2.2), (x - w / 2 - 0.3, y0, z0 + h + 2.2)], ROOF, hint=(0, 1, 1))
        if k == 7:
            mb.box(x + 6, x + 9, y0 - 1.5, y0 + 1.5, z0, z0 + 15, PAVE[0], bottom=False)
            mb.face([(x + 5.8, y0 - 1.7, z0 + 15.02), (x + 9.2, y0 - 1.7, z0 + 15.02), (x + 7.5, y0, z0 + 20)], DARK, hint=(0, -1, 0.3))
            mb.face([(x + 9.2, y0 - 1.7, z0 + 15.02), (x + 9.2, y0 + 1.7, z0 + 15.02), (x + 7.5, y0, z0 + 20)], DARK, hint=(1, 0, 0.3))
            mb.face([(x + 9.2, y0 + 1.7, z0 + 15.02), (x + 5.8, y0 + 1.7, z0 + 15.02), (x + 7.5, y0, z0 + 20)], DARK, hint=(0, 1, 0.3))
            mb.face([(x + 5.8, y0 + 1.7, z0 + 15.02), (x + 5.8, y0 - 1.7, z0 + 15.02), (x + 7.5, y0, z0 + 20)], DARK, hint=(-1, 0, 0.3))
    build(mb, "BLD_HillLighthouseVillage")

    mb = MB()
    for k in range(10):
        a = math.radians(36 * k + 10 + rnd.uniform(-8, 8))
        rr = rnd.uniform(140, 260)
        S.cloud(mb, rnd, rr * math.cos(a), rr * math.sin(a), rnd.uniform(48, 70), rnd.uniform(9, 15), ["f2f2ed", "ededeb"])
    build(mb, "DECO_HillLighthouseClouds")


# =====================================================================================================================
# Moving parts (MOV_: set up by the builder, moved by HillLighthouseTide)
# =====================================================================================================================
def build_buoy(name, loc):
    mb = MB()
    r = 1.25
    nu, nv = 14, 9
    rings = []
    for v in range(nv + 1):
        phi = math.pi * v / nv
        rings.append([(r * math.sin(phi) * math.cos(2 * math.pi * u / nu), r * math.sin(phi) * math.sin(2 * math.pi * u / nu), r * math.cos(phi)) for u in range(nu)])
    for v in range(nv):
        for u in range(nu):
            w = (u + 1) % nu
            col = BUOY_WHITE if v in (4,) else BUOY_RED
            if v == 0:
                col = DARK
            if v == 5 and u % 2 == 0:
                col = "ffd933"
            mb.face([rings[v][u], rings[v][w], rings[v + 1][w], rings[v + 1][u]], col, away=(0, 0, 0))
    # the lifting eye on top (a flat ring standing up) and a small flag stub, so the roll reads
    for k in range(8):
        a0, a1 = 2 * math.pi * k / 8, 2 * math.pi * (k + 1) / 8
        for dy, sg in ((0.06, 1), (-0.06, -1)):
            mb.face([(0.38 * math.cos(a0), dy, 1.55 + 0.38 * math.sin(a0)), (0.38 * math.cos(a1), dy, 1.55 + 0.38 * math.sin(a1)),
                     (0.24 * math.cos(a1), dy, 1.55 + 0.24 * math.sin(a1)), (0.24 * math.cos(a0), dy, 1.55 + 0.24 * math.sin(a0))], DARK, hint=(0, sg, 0))
    S.obox(mb, 0.0, 0.0, 0.0, 0.1, 0.1, 1.15, 1.3, DARK, skip=("bottom",))
    return build(mb, name, loc=loc)


def build_wave(name, loc):
    mb = MB()
    prof = [(-4.2, -0.35), (-2.6, 0.35), (-1.2, 1.0), (-0.1, 1.45), (0.55, 1.5), (1.05, 1.15), (1.15, 0.55), (0.95, -0.35)]
    cols = ["8cbfe6", "8cbfe6", "a8d0ff", PAINT_WHITE, PAINT_WHITE, "e6e6ea", "79c3e8"]
    x0, x1, seg = -31.0, 31.0, 31
    def scale_at(x):
        e = min(1.0, (x - x0) / 5.0, (x1 - x) / 5.0)
        return 0.2 + 0.8 * max(0.0, e)
    rows = []
    for s in range(seg + 1):
        x = x0 + (x1 - x0) * s / seg
        k = scale_at(x) * (1.0 + 0.12 * math.sin(x * 0.45) + 0.06 * math.sin(x * 1.3))
        rows.append([(x, y * (0.6 + 0.4 * scale_at(x)), z * k) for y, z in prof])
    for s in range(seg):
        for i in range(len(prof) - 1):
            a, b, c, d = rows[s][i], rows[s][i + 1], rows[s + 1][i + 1], rows[s + 1][i]
            # outward of the profile: the cross product of its tangent with +X
            ty, tz = prof[i + 1][0] - prof[i][0], prof[i + 1][1] - prof[i][1]
            mb.face([a, b, c, d], cols[i], hint=(0, -tz, ty))
    # foam flecks running ahead of the crest (lifted off the crest so nothing lies in its faces)
    for k in range(18):
        x = x0 + 3 + (x1 - x0 - 6) * k / 17 + rnd.uniform(-0.8, 0.8)
        y = 1.55 + rnd.uniform(0, 0.8)
        z = 0.15 + rnd.uniform(0, 0.4)
        mb.face([(x - 0.5, y, z), (x + 0.5, y + 0.1, z + 0.02), (x, y + 0.6, z + 0.04)], PAINT_WHITE, hint=UP)
    return build(mb, name, loc=loc)


def build_boat(name, loc):
    mb = MB()
    # hull: sections along X (length 11 m), deck at 1.2 above the waterline
    secs = [(-5.0, 0.0, 1.1, 0.4), (-4.6, 1.2, 1.15, -0.3), (-2.0, 1.75, 1.2, -0.8), (1.0, 1.7, 1.25, -0.8), (3.6, 1.1, 1.35, -0.4), (5.6, 0.0, 1.6, 0.6)]
    L_, R_, K = [], [], []
    for x, hw, zd, zk in secs:
        L_.append((x, hw, zd))
        R_.append((x, -hw, zd))
        K.append((x, 0.0, zk))
    for i in range(len(secs) - 1):
        for side, sg in ((L_, 1), (R_, -1)):
            mid = ((side[i][0] + side[i + 1][0]) / 2, side[i][1] * 0.5, side[i][2] - 0.6)
            up_ = [side[i], side[i + 1], (side[i + 1][0], side[i + 1][1] * 0.92, 0.25), (side[i][0], side[i][1] * 0.92, 0.25)]
            mb.face(up_, PAINT_WHITE, hint=(0, sg, 0.1))
            lo = [(side[i][0], side[i][1] * 0.92, 0.25), (side[i + 1][0], side[i + 1][1] * 0.92, 0.25), K[i + 1], K[i]]
            mb.face(lo, "1f47b8", hint=(0, sg, -0.4))
        mb.face([L_[i], L_[i + 1], R_[i + 1], R_[i]], "c48d55", hint=UP)
    mb.face([L_[0], R_[0], (R_[0][0], R_[0][1] * 0.92, 0.25), (L_[0][0], L_[0][1] * 0.92, 0.25)], PAINT_WHITE, hint=(-1, 0, 0))
    # cabin, mast, boom, sails (given 4 cm thickness so their sides never share a plane)
    S.obox(mb, -0.6, 0.0, 0.0, 1.6, 1.0, 1.15, 2.0, PAINT_WHITE, skip=("bottom",))
    S.obox(mb, -0.6, 0.0, 0.0, 1.45, 1.03, 1.45, 1.75, GLASS, skip=("bottom", "top"))
    S.obox(mb, 0.9, 0.0, 0.0, 0.08, 0.08, 1.2, 14.0, "c9cdd2", skip=("bottom",))
    S.obox(mb, -2.0, 0.0, 0.0, 2.9, 0.06, 2.6, 2.75, "c9cdd2")
    for dy in (0.04, -0.04):
        mb.face([(0.75, dy, 2.8), (0.75, dy, 13.6), (-4.7, dy, 2.8)], "efefea", hint=(0, dy, 0))
        mb.face([(1.05, dy, 2.3), (1.05, dy, 12.6), (5.3, dy, 1.75)], "efefea", hint=(0, dy, 0))
    mb.face([(0.75, 0.04, 13.6), (0.75, -0.04, 13.6), (-4.7, -0.04, 2.8), (-4.7, 0.04, 2.8)], "efefea", hint=(-1, 0, 1))
    mb.face([(1.05, 0.04, 12.6), (1.05, -0.04, 12.6), (5.3, -0.04, 1.75), (5.3, 0.04, 1.75)], "efefea", hint=(1, 0, 1))
    # a red stripe along the mainsail's foot
    for dy in (0.05, -0.05):
        mb.face([(0.75, dy, 2.85), (0.75, dy, 3.35), (-3.0, dy, 2.85)], "e63c32", hint=(0, dy, 0))
    S.obox(mb, 0.9, 0.0, 0.0, 0.3, 0.02, 14.0, 14.6, "e63c32", skip=("bottom",))
    return build(mb, name, loc=loc)


def gull(mb, x, y, z, heading, flap, s=1.0):
    ca, sa = math.cos(heading), math.sin(heading)
    P = lambda u, v, w: (x + (ca * u - sa * v) * s, y + (sa * u + ca * v) * s, z + w * s)
    S.obox(mb, x, y, heading, 0.42 * s, 0.1 * s, z - 0.09 * s, z + 0.09 * s, "f2f2ed")
    S.obox(mb, x + ca * 0.5 * s, y + sa * 0.5 * s, heading, 0.1 * s, 0.03 * s, z - 0.02 * s, z + 0.02 * s, "ff8a1f")
    for sg in (1, -1):
        root_a, root_b = P(0.18, sg * 0.1, 0.0), P(-0.2, sg * 0.1, 0.0)
        elbow_a, elbow_b = P(0.12, sg * 0.75, 0.22 + flap), P(-0.22, sg * 0.75, 0.22 + flap)
        tip = P(-0.38, sg * 1.35, 0.05 + flap * 0.4)
        for dz, hz in ((0.0, 1), (-0.025, -1)):
            d = lambda p: (p[0], p[1], p[2] + dz * s)
            mb.face([d(root_a), d(elbow_a), d(elbow_b), d(root_b)], "e6e6ea", hint=(0, 0, hz))
            mb.face([d(elbow_a), d(tip), d(elbow_b)], "29292e", hint=(0, 0, hz))
    mb.face([P(-0.42, 0.0, 0.0), P(-0.72, 0.16, 0.0), P(-0.72, -0.16, 0.0)], "e6e6ea", hint=UP)
    mb.face([P(-0.42, 0.0, -0.025), P(-0.72, 0.16, -0.025), P(-0.72, -0.16, -0.025)], "e6e6ea", hint=DOWN)


def build_gulls(name, loc, n, radius, s, seed):
    R = random.Random(seed)
    mb = MB()
    for k in range(n):
        a = 2 * math.pi * k / n + R.uniform(-0.3, 0.3)
        rr = radius * R.uniform(0.75, 1.15)
        gull(mb, rr * math.cos(a), rr * math.sin(a), R.uniform(-1.5, 1.5) + 0.05 * k, a + math.pi / 2, R.uniform(-0.15, 0.25), s)
    return build(mb, name, loc=loc)


def markers():
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=ROOT)
    mk("MK_HILL", (0, 0, PH), 0.0, (HILL_R, 1, 1), parent=ROOT)
    for i, (x, y) in enumerate(SPAWNS, 1):
        tx = -21.0 if x < 0 else 21.0
        mk("MK_SPAWN_%d" % i, (x, y, 0.3), face_dir_deg(tx - x, -y), parent=ROOT)
    mk("MK_TIDE_W", (-37.0, 0, 0), parent=ROOT)
    mk("MK_TIDE_E", (37.0, 0, 0), parent=ROOT)
    mk("MK_TIDE_N", (0, 24.0, 0), parent=ROOT)
    for k, x in enumerate(LANES, 1):
        mk("MK_LANE_%d" % k, (x, 0, 0), parent=ROOT)
        ys = []
        for i in range(len(ISLE)):
            a, b = ISLE[i], ISLE[(i + 1) % len(ISLE)]
            if (a[0] - x) * (b[0] - x) <= 0 and abs(b[0] - a[0]) > 1e-9:
                ys.append(a[1] + (b[1] - a[1]) * (x - a[0]) / (b[0] - a[0]))
        mk("MK_LANE_%d_N" % k, (x, max(ys), 0), parent=ROOT)
        mk("MK_LANE_%d_S" % k, (x, min(ys), 0), parent=ROOT)
        INFO.setdefault("lanes", []).append([x, min(ys), max(ys)])


def main():
    build_isle()
    build_plateau()
    build_causeways()
    build_tower()
    build_hut()
    build_dressing()
    build_sea()
    build_buoy("MOV_HillLighthouseBuoy_1", (LANES[0], -25.0, SEA + 0.55))
    build_buoy("MOV_HillLighthouseBuoy_2", (LANES[1], -25.0, SEA + 0.55))
    build_wave("MOV_HillLighthouseWave", (4.0, -27.0, SEA))
    build_boat("MOV_HillLighthouseBoat", (70.0, 92.0, SEA))
    build_gulls("MOV_HillLighthouseGulls_1", (-22.0, 2.0, 19.0), 5, 11.0, 1.3, 1)
    build_gulls("MOV_HillLighthouseGulls_2", (16.0, -6.0, 13.0), 3, 8.0, 1.2, 2)
    markers()

    new = L.finish(OUT_BLEND)
    per, total = L.stats()
    INFO["new_palette_cells"] = new
    INFO["tris"] = total
    INFO["per_object"] = per
    INFO["snapped"] = {k: v for k, v in _snap.items() if k != v}
    dims = {}
    for o in bpy.data.objects:
        if o.type == "MESH":
            co = [o.matrix_world @ v.co for v in o.data.vertices]
            mn = [min(c[k] for c in co) for k in range(3)]
            mx = [max(c[k] for c in co) for k in range(3)]
            dims[o.name] = [round(mx[k] - mn[k], 2) for k in range(3)]
    INFO["dims"] = dims
    bad = []
    for o in bpy.data.objects:
        if o.type == "MESH":
            me = o.data
            if any(p.area < 1e-7 for p in me.polygons):
                bad.append(o.name)
    INFO["degenerate"] = bad

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
    with open(REPORT, "w", encoding="utf-8") as f:
        json.dump(INFO, f, indent=1)
    print("BUILD_INFO tris=%d new=%s snapped=%s" % (total, new, INFO["snapped"]))
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))


main()
