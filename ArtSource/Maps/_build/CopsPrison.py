# HIRSIZ POLİS map 4: "Hapishane Adası" (MapPlan 3.20.4) - a whole-scene model, exported to
# Assets/_Game/Art/Arenas/CopsPrison.fbx and assembled into Map_Cops_Prison by PrototypeBuilder.CopsPrison.cs.
#
# A prison island in a foggy bay on a grey morning. Land top is z = 0 everywhere, the sea z = -1.4, so the mode's fall
# height (-5) is right as it stands. The walled prison (cops' yard) in the middle of the island, a ring road round it,
# the old boathouse (robbers' hideout, a slip running into the sea) on the south coast, a timber wharf (escape zone A) on
# the north coast, a dog-legged causeway with parapets to a mainland strip under a cliff, and on that strip's south end
# the second wharf (escape zone B). A seawall with an invisible top closes every coast but the gaps of the docks, slip and
# causeway; invisible fences on the water round each dock stop the bots' straight lines across the sea.
#
# Prefixes (PrototypeBuilder.SetupPrefixedObjects): ROAD_/SOLID_ mesh colliders, COL_ invisible colliders, DECO_ and
# WATER_ static looks, MOV_/GLOW_ no collider (CopsPrisonRig moves them), MK_ empties.
# All objects are top level (no hierarchy): the builder finds them by name.
#
# Blender X = model x, Y = model z; marker local -Y is the Unity forward; the code uses only marker positions.
#
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/CopsPrison.py
import sys, os, math, random, json
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg
import sumo_lib as S

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "CopsPrison.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "CopsPrison.blend")
REPORT = os.path.join(HERE, "CopsPrison_report.json")

# ---- palette: the nearest cell there is, never a new one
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
rnd = random.Random(8320)

# ---- colours (palette cells by surface, see the brief)
STONE = ["7c7f76", "8a8a85", "8c8578"]
STONE_DARK, STONE_PALE = "585c54", "b5ad98"
CONC = ["8e8d86", "7a7c74", "6b6e66"]
CONC_PALE, CONC_DARK = "b0afa8", "55555b"
BRICK = ["7a3e30", "8f4230"]
ROCK = ["5b5146", "665c52", "7d746a", "8d8478"]
GRASS = ["3f4d33", "4d5c2b", "35402f", "2f3a27"]
GRAVEL, DIRT = "8c806b", "66543d"
ASPH, ASPH2, ASPH_LINE = "3b3b40", "33373d", "d9d9d3"
WOOD = ["5e4a36", "4b3524", "6b4a2e", "38261a", "5a4332"]
WOOD_DARK, WOOD_PALE = "2a231f", "7a5a3c"
STEEL, STEEL_DARK, RUST = "5a5f66", "2a2a2e", "8a4a24"
ROOF, ROOF2 = "62666c", "424c5c"
GLASS, LAMP = "3b4f60", "ffe27a"
TAN, CREAM, TEAL, NAVY = "b5a784", "cfc8b6", "5f7a6b", "1a2e4d"
RED, ORANGE, YELLOW, WHITE = "cc1f1a", "d9731a", "e8c547", "e6e6ea"
SEA_A, SEA_B, FOAM = "6f7f95", "5f7a6b", "cfc8b6"
HEDGE = ["2f4a2b", "3b5a35", "4c5a3a", "335c29"]

SEA_Z = -1.4
SKIRT_Z = -3.0

# ---- layout (metres)
ISLAND = [(-90, 20), (-90, -24), (-82, -50), (-66, -74), (-26, -74), (30, -72), (66, -56), (90, -24), (94, 14), (84, 46),
          (58, 72), (8, 72), (-36, 68), (-72, 46)]
STRIP = [(-262, 112), (-262, -112), (-255, -120), (-210, -120), (-204, -112), (-204, 112), (-210, 120), (-255, 120)]
WALL_X, WALL_Y = 44.0, 32.0        # the prison wall's outer half sizes (2 m thick: inner 42, 30 on the 6 m floor grid)
WALL_T, WALL_H = 2.0, 8.0
TOWER_HALF = 3.5
SOUTH_GATE, NORTH_GATE = 8.0, 7.0  # half widths
BREACH = (-20.0, -10.0)            # the hole in the west wall
RING = (60.0, 46.0, 12.0, 6.0)     # centreline half sizes, chamfer, half width
BOATHOUSE = (-56.0, -36.0, -74.0, -56.0)
SLIP = (-52.0, -40.0, -86.0)       # x0, x1, sea end
DOOR = (-51.5, -40.5)
WHARF_A = (16.0, 50.0, 71.0, 92.0)   # x0, x1, land y, sea y
WHARF_B = (-245.0, -213.0, -119.0, -140.0)
SEA_GAPS = {                       # openings in the seawall: axis, the line's coordinate, from, to
    "island": [("x", -90.0, -6.4, 6.4), ("y", 72.0, WHARF_A[0], WHARF_A[1]), ("y", -74.0, SLIP[0], SLIP[1])],
    "strip": [("x", -204.0, -6.4, 6.4), ("y", -120.0, WHARF_B[0], WHARF_B[1])],
}
CAUSEWAY = [(-88.9, 0.0), (-96.0, 0.0), (-128.0, 10.0), (-168.0, -8.0), (-196.0, 0.0), (-205.1, 0.0)]
CAUSE_W = 5.5
DECK_Z = 0.04

COP_SPAWNS = [(-9, -14), (-3, -14), (3, -14), (9, -14), (-6, -22), (6, -22)]
ROBBER_SPAWNS = [(-50, -59), (-46, -59), (-42, -59), (-50, -66), (-46, -66), (-42, -66)]
HIDEOUT = (-46.0, -63.0, 13.0)
ESCAPES = [("MK_ESCAPE_A", 33.0, 81.5, 9.0), ("MK_ESCAPE_B", -229.0, -129.5, 9.0)]
LOOT = [(26, -18), (-24, 22), (-70, -24), (-40, 58), (62, 56), (78, 14), (52, -55), (0, -62), (-148, 1), (-232, 45),
        (-235, 100), (-232, -95), (-218, -28), (0, 24), (20, 60)]
# x, y, facing dx, dy
RESPAWNS = [(60, 0, 0, 1), (60, 34, -1, 1), (48, 46, -1, 0), (0, 46, -1, 0), (-48, 46, -1, -1), (-60, 34, 0, -1),
            (-60, 0, 0, -1), (-60, -34, 1, -1), (-48, -46, 1, 0), (0, -46, 1, 0), (48, -46, 1, 1), (60, -34, 0, 1),
            (0, -38, 0, -1), (0, 38, 0, 1), (-50, -15, 0, -1), (-36, -15, 1, 0), (20, -20, -1, 0), (0, -26, 0, 1),
            (-24, 22, 1, 0), (24, 22, -1, 0), (38, -3, 0, 1), (38, 18, 0, -1), (-38, 10, 0, -1), (33, 62, 0, -1), (33, 76, 0, -1),
            (-46, -54, 0, 1), (-78, 0, 1, 0), (-96, 0, 1, 0), (-128, 10, 1, -0.3), (-168, -8, 1, 0.45), (-196, 0, -1, 0),
            (-215, 0, -1, 0), (-232, 0, 0, 1), (-232, 40, 0, 1), (-232, 80, 0, 1), (-232, 112, 0, -1), (-232, -40, 0, -1),
            (-232, -80, 0, -1), (-232, -112, 0, 1), (-229, -122, 0, 1)]
PATROL = (150.0, 0.0, 45.0, 130.0)  # the patrol boat's ellipse east of the island (no collider, past every dock)

# What the bot-route check below reads: every collider a car-high sweep can hit (2D segments), and every drivable area.
SOLIDS = []   # (x0, y0, x1, y1)
LAND_RECTS = []
INFO = {}


def solid_rect(x0, x1, y0, y1):
    SOLIDS.extend([(x0, y0, x1, y0), (x1, y0, x1, y1), (x1, y1, x0, y1), (x0, y1, x0, y0)])


def solid_seg(a, b):
    SOLIDS.append((a[0], a[1], b[0], b[1]))


# =====================================================================================================================
# Mesh helpers
# =====================================================================================================================
def box(mb, x0, x1, y0, y1, z0, z1, col, top=None, skip=("-z",)):
    x0, x1 = min(x0, x1), max(x0, x1)
    y0, y1 = min(y0, y1), max(y0, y1)
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    if "+z" not in skip:
        mb.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col, away=c)
    if "-z" not in skip:
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], col, away=c)
    if "+x" not in skip:
        mb.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], col, away=c)
    if "-x" not in skip:
        mb.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], col, away=c)
    if "+y" not in skip:
        mb.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], col, away=c)
    if "-y" not in skip:
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], col, away=c)


def cyl(mb, cx, cy, r, z0, z1, n, col, top=None, r1=None, cap=True):
    r1 = r if r1 is None else r1
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        mb.face([(cx + r * math.cos(a0), cy + r * math.sin(a0), z0), (cx + r * math.cos(a1), cy + r * math.sin(a1), z0),
                 (cx + r1 * math.cos(a1), cy + r1 * math.sin(a1), z1), (cx + r1 * math.cos(a0), cy + r1 * math.sin(a0), z1)],
                col, away=(cx, cy, (z0 + z1) / 2))
    if cap and r1 > 1e-4:
        mb.face([(cx + r1 * math.cos(2 * math.pi * i / n), cy + r1 * math.sin(2 * math.pi * i / n), z1) for i in range(n)],
                top or col, hint=UP)


def rock(mb, x, y, z, rx, ry, h, cols, n=6):
    a0 = rnd.uniform(0, 3)
    low = []
    mid = []
    for i in range(n):
        a = a0 + 2 * math.pi * i / n
        j = rnd.uniform(0.82, 1.15)
        low.append((x + rx * j * math.cos(a), y + ry * j * math.sin(a), z))
        mid.append((x + rx * 0.72 * j * math.cos(a), y + ry * 0.72 * j * math.sin(a), z + h * rnd.uniform(0.55, 0.75)))
    apex = (x + rx * 0.12, y - ry * 0.1, z + h)
    for i in range(n):
        j = (i + 1) % n
        mb.face([low[i], low[j], mid[j], mid[i]], cols[i % len(cols)], away=(x, y, z + h * 0.3))
        mb.face([mid[i], mid[j], apex], cols[(i + 1) % len(cols)], away=(x, y, z + h * 0.3))


def clip_half(poly, a, b):
    """Keeps the left of a->b (the inside of a counter-clockwise polygon)."""
    out = []
    n = len(poly)
    for i in range(n):
        p, q = poly[i], poly[(i + 1) % n]
        sp = (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0])
        sq = (b[0] - a[0]) * (q[1] - a[1]) - (b[1] - a[1]) * (q[0] - a[0])
        if sp >= -1e-9:
            out.append(p)
        if (sp > 1e-9 and sq < -1e-9) or (sp < -1e-9 and sq > 1e-9):
            t = sp / (sp - sq)
            out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
    return L.dedupe(out, 1e-5)


def ccw(P):
    area = sum(P[i][0] * P[(i + 1) % len(P)][1] - P[(i + 1) % len(P)][0] * P[i][1] for i in range(len(P)))
    return P if area > 0 else list(reversed(P))


def inside(P, x, y, m=0.0):
    Q = ccw(P)
    for i in range(len(Q)):
        a, b = Q[i], Q[(i + 1) % len(Q)]
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        if ((b[0] - a[0]) * (y - a[1]) - (b[1] - a[1]) * (x - a[0])) / l < m:
            return False
    return True


def inset_loop(P, d):
    """A convex counter-clockwise loop moved inward by d (mitred)."""
    n = len(P)
    out = []
    for i in range(n):
        a, b, c = P[i - 1], P[i], P[(i + 1) % n]
        la, lc = math.hypot(b[0] - a[0], b[1] - a[1]), math.hypot(c[0] - b[0], c[1] - b[1])
        n1 = (-(b[1] - a[1]) / la, (b[0] - a[0]) / la)
        n2 = (-(c[1] - b[1]) / lc, (c[0] - b[0]) / lc)
        s = 1 + n1[0] * n2[0] + n1[1] * n2[1]
        out.append((b[0] + (n1[0] + n2[0]) / s * d, b[1] + (n1[1] + n2[1]) / s * d))
    return out


def hsh(x, y, k=0):
    v = math.sin(x * 12.9898 + y * 78.233 + k * 37.719) * 43758.5453
    return v - math.floor(v)


# =====================================================================================================================
# Land, seawall, sea
# =====================================================================================================================
def ground_colour(x, y, poly):
    if abs(x) < 42 and abs(y) < 30:   # the yard: concrete slabs
        return CONC[int(hsh(x, y) * 3)]
    coast = inside(poly, x, y, 7.0)
    if not coast:
        return ROCK[int(hsh(x, y, 2) * 3)] if hsh(x, y, 3) < 0.6 else STONE_DARK
    t = hsh(x, y, 1)
    if t < 0.56:
        return GRASS[int(hsh(x, y, 4) * 4)]
    if t < 0.82:
        return GRAVEL
    if t < 0.93:
        return DIRT
    return STONE_DARK


def build_land(name, poly, step=6.0):
    P = ccw(poly)
    mb = MB()
    xs = [p[0] for p in P]
    ys = [p[1] for p in P]
    gx0, gy0 = math.floor(min(xs) / step) * step, math.floor(min(ys) / step) * step
    x = gx0
    while x < max(xs):
        y = gy0
        while y < max(ys):
            cell = [(x, y), (x + step, y), (x + step, y + step), (x, y + step)]
            for i in range(len(P)):
                cell = clip_half(cell, P[i], P[(i + 1) % len(P)])
                if len(cell) < 3:
                    break
            if len(cell) >= 3:
                c = (x + step / 2, y + step / 2)
                mb.face([(p[0], p[1], 0.0) for p in cell], ground_colour(c[0], c[1], P), hint=UP)
            y += step
        x += step
    # the skirt into the sea (the seawall stands on its top edge)
    for i in range(len(P)):
        a, b = P[i], P[(i + 1) % len(P)]
        for seg in pieces(a, b, []):
            A = lerp2(a, b, seg[0])
            B = lerp2(a, b, seg[1])
            mb.face([(A[0], A[1], 0.0), (B[0], B[1], 0.0), (B[0], B[1], SKIRT_Z), (A[0], A[1], SKIRT_Z)], ROCK[i % 3],
                    away=(sum(xs) / len(xs), sum(ys) / len(ys), 0))
    return mb.build(name)


def lerp2(a, b, t):
    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)


def pieces(a, b, gaps, step=9.0):
    """The edge a->b cut into stretches of parameter (t0, t1), the gaps taken out and each stretch at most step long."""
    length = math.hypot(b[0] - a[0], b[1] - a[1])
    cuts = [(0.0, 1.0)]
    for axis, line, g0, g1 in gaps:
        k = 0 if axis == "x" else 1      # the edge lies on x = line (or y = line)
        if abs(a[k] - line) > 1e-6 or abs(b[k] - line) > 1e-6:
            continue
        o = 1 - k
        t0, t1 = (g0 - a[o]) / (b[o] - a[o]), (g1 - a[o]) / (b[o] - a[o])
        t0, t1 = min(t0, t1), max(t0, t1)
        new = []
        for c0, c1 in cuts:
            if t1 <= c0 or t0 >= c1:
                new.append((c0, c1))
                continue
            if t0 > c0:
                new.append((c0, t0))
            if t1 < c1:
                new.append((t1, c1))
        cuts = new
    out = []
    for c0, c1 in cuts:
        n = max(1, int(round((c1 - c0) * length / step)))
        for i in range(n):
            out.append((c0 + (c1 - c0) * i / n, c0 + (c1 - c0) * (i + 1) / n))
    return out


def build_seawall(tag, poly, gaps, skip_edge=None):
    P = ccw(poly)
    Q = inset_loop(P, 0.9)
    mb, col = MB(), MB()
    H, HI = 1.1, 2.6
    for i in range(len(P)):
        a, b = P[i], P[(i + 1) % len(P)]
        ai, bi = Q[i], Q[(i + 1) % len(P)]
        if skip_edge and skip_edge(a, b):
            continue
        for k, (t0, t1) in enumerate(pieces(a, b, gaps)):
            A, B = lerp2(a, b, t0), lerp2(a, b, t1)
            Ai, Bi = lerp2(ai, bi, t0), lerp2(ai, bi, t1)
            shade = STONE[(i + k) % 3]
            mb.face([(A[0], A[1], 0), (B[0], B[1], 0), (B[0], B[1], H), (A[0], A[1], H)], shade, away=(Ai[0], Ai[1], 0.5))
            mb.face([(Ai[0], Ai[1], 0), (Bi[0], Bi[1], 0), (Bi[0], Bi[1], H), (Ai[0], Ai[1], H)], shade, away=(A[0], A[1], 0.5))
            mb.face([(A[0], A[1], H), (B[0], B[1], H), (Bi[0], Bi[1], H), (Ai[0], Ai[1], H)], STONE_PALE, hint=UP)
            # the invisible top
            col.face([(A[0], A[1], H), (B[0], B[1], H), (B[0], B[1], HI), (A[0], A[1], HI)], STEEL, away=(Ai[0], Ai[1], 1.8))
            col.face([(Ai[0], Ai[1], H), (Bi[0], Bi[1], H), (Bi[0], Bi[1], HI), (Ai[0], Ai[1], HI)], STEEL, away=(A[0], A[1], 1.8))
            col.face([(A[0], A[1], HI), (B[0], B[1], HI), (Bi[0], Bi[1], HI), (Ai[0], Ai[1], HI)], STEEL, hint=UP)
            solid_seg(A, B)
            solid_seg(Ai, Bi)
            # stretch ends beside a gap: closed
            for tt, T, Ti, other in ((t0, A, Ai, B), (t1, B, Bi, A)):
                if not any(abs(tt - x) < 1e-6 for x in (0.0, 1.0)) and is_gap_end(a, b, tt, gaps):
                    c = ((T[0] + Ti[0] + other[0]) / 3, (T[1] + Ti[1] + other[1]) / 3, 0.5)
                    mb.face([(T[0], T[1], 0), (Ti[0], Ti[1], 0), (Ti[0], Ti[1], H), (T[0], T[1], H)], STONE_DARK, away=c)
                    col.face([(T[0], T[1], H), (Ti[0], Ti[1], H), (Ti[0], Ti[1], HI), (T[0], T[1], HI)], STEEL, away=c)
                    solid_seg(T, Ti)
    mb.build("SOLID_CopsPrisonSeawall_" + tag)
    col.build("COL_CopsPrisonSeawall_" + tag)


def is_gap_end(a, b, t, gaps):
    for axis, line, g0, g1 in gaps:
        k = 0 if axis == "x" else 1
        if abs(a[k] - line) > 1e-6 or abs(b[k] - line) > 1e-6:
            continue
        o = 1 - k
        v = a[o] + (b[o] - a[o]) * t
        if abs(v - g0) < 1e-4 or abs(v - g1) < 1e-4:
            return True
    return False


def build_riprap():
    mb = MB()
    for poly, name in ((ISLAND, "i"), (STRIP, "s")):
        P = ccw(poly)
        cx, cy = sum(p[0] for p in P) / len(P), sum(p[1] for p in P) / len(P)
        for i in range(len(P)):
            a, b = P[i], P[(i + 1) % len(P)]
            if abs(a[0] + 262) < 1e-6 and abs(b[0] + 262) < 1e-6:
                continue
            l = math.hypot(b[0] - a[0], b[1] - a[1])
            nx, ny = (b[1] - a[1]) / l, -(b[0] - a[0]) / l
            for k in range(int(l / 4)):
                t = (k + rnd.uniform(0.2, 0.8)) / int(l / 4)
                x, y = lerp2(a, b, t)
                if near_gap(x, y):
                    continue
                o = rnd.uniform(0.6, 2.6)
                r = rnd.uniform(0.7, 1.7)
                rock(mb, x + nx * o, y + ny * o, SEA_Z - 1.0, r, r * rnd.uniform(0.7, 1.1), rnd.uniform(1.0, 1.9), ROCK)
    mb.build("DECO_CopsPrisonRipRap")


def near_gap(x, y):
    if x < -86 and x > -210 and abs(y) < 12:
        return True
    if WHARF_A[0] - 3 < x < WHARF_A[1] + 3 and y > 60:
        return True
    if SLIP[0] - 3 < x < SLIP[1] + 3 and y < -60:
        return True
    if WHARF_B[0] - 3 < x < WHARF_B[1] + 3 and y < -100:
        return True
    return False


def build_sea():
    mb = MB()
    step = 80.0
    x = -1040.0
    while x < 1000:
        y = -960.0
        while y < 960:
            mb.face([(x, y, SEA_Z), (x + step, y, SEA_Z), (x + step, y + step, SEA_Z), (x, y + step, SEA_Z)],
                    SEA_A if hsh(x, y) < 0.72 else SEA_B, hint=UP)
            y += step
        x += step
    mb.build("WATER_CopsPrisonSea")


def build_foam():
    mb = MB()
    for poly in (ISLAND, STRIP):
        P = ccw(poly)
        A = inset_loop(P, -0.3)
        B = inset_loop(P, -1.5)
        for i in range(len(P)):
            a0, a1, b0, b1 = A[i], A[(i + 1) % len(P)], B[i], B[(i + 1) % len(P)]
            n = max(1, int(math.hypot(a1[0] - a0[0], a1[1] - a0[1]) / 3))
            for k in range(n):
                if k % 2 == 1 or abs(a0[0] + 262.3) < 0.5 and abs(a1[0] + 262.3) < 0.5:
                    continue
                t0, t1 = k / n, (k + 1) / n
                pa, pb = lerp2(a0, a1, t0), lerp2(a0, a1, t1)
                qa, qb = lerp2(b0, b1, t1), lerp2(b0, b1, t0)
                mb.face([(pa[0], pa[1], 0), (pb[0], pb[1], 0), (qa[0], qa[1], 0), (qb[0], qb[1], 0)], FOAM, hint=UP)
    mb.build("MOV_CopsPrisonFoam", loc=(0, 0, SEA_Z + 0.09))


# =====================================================================================================================
# Roads and paint (flat, on the ladder: road +0.03, paint +0.05; branches butt against the ring, none overlap)
# =====================================================================================================================
def strip_rect(mb, x0, x1, y0, y1, z, cols, along="y", step=6.0):
    if along == "y":
        n = max(1, int(round((y1 - y0) / step)))
        for i in range(n):
            a, b = y0 + (y1 - y0) * i / n, y0 + (y1 - y0) * (i + 1) / n
            mb.face([(x0, a, z), (x1, a, z), (x1, b, z), (x0, b, z)], cols[i % len(cols)], hint=UP)
    else:
        n = max(1, int(round((x1 - x0) / step)))
        for i in range(n):
            a, b = x0 + (x1 - x0) * i / n, x0 + (x1 - x0) * (i + 1) / n
            mb.face([(a, y0, z), (b, y0, z), (b, y1, z), (a, y1, z)], cols[i % len(cols)], hint=UP)


def ring_loop(hx, hy, ch):
    return [(hx - ch, -hy), (hx, -hy + ch), (hx, hy - ch), (hx - ch, hy), (-hx + ch, hy), (-hx, hy - ch), (-hx, -hy + ch), (-hx + ch, -hy)]


def build_roads():
    mb = MB()
    Z = 0.03
    hx, hy, ch, hw = RING
    # the chamfers keep their width: outer and inner loops are the centre loop offset along the mitres
    centre = ring_loop(hx, hy, ch)
    outer = inset_loop(centre, -hw)
    inner = inset_loop(centre, hw)
    cols = [ASPH, ASPH2]
    for i in range(8):
        o0, o1, n0, n1 = outer[i], outer[(i + 1) % 8], inner[i], inner[(i + 1) % 8]
        l = math.hypot(centre[(i + 1) % 8][0] - centre[i][0], centre[(i + 1) % 8][1] - centre[i][1])
        n = max(1, int(l / 8))
        for j in range(n):
            t0, t1 = j / n, (j + 1) / n
            a, b, c, d = lerp2(o0, o1, t0), lerp2(o0, o1, t1), lerp2(n0, n1, t1), lerp2(n0, n1, t0)
            mb.face([(a[0], a[1], Z), (b[0], b[1], Z), (c[0], c[1], Z), (d[0], d[1], Z)], cols[j % 2], hint=UP)
    # centre dashes (paint rung)
    for i in range(8):
        a, b = centre[i], centre[(i + 1) % 8]
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        n = int(l / 8)
        ux, uy = (b[0] - a[0]) / l, (b[1] - a[1]) / l
        for j in range(n):
            s = (j + 0.5) * l / n
            cx, cy = a[0] + ux * s, a[1] + uy * s
            S.obox(mb, cx, cy, math.atan2(uy, ux), 1.5, 0.1, 0.05, 0.05 + 1e-4, ASPH_LINE, skip=("bottom", "+x", "-x", "+y", "-y"))
    # branches, butted to the ring's edges
    ox, oy = hx + hw, hy + hw
    ix, iy = hx - hw, hy - hw
    strip_rect(mb, -88.9, -ox, -5.5, 5.5, Z, cols, along="x")          # causeway to ring
    strip_rect(mb, -14.0, 14.0, -iy, -WALL_Y, Z, ["33373d"], along="y")
    strip_rect(mb, -12.0, 12.0, WALL_Y, iy, Z, ["33373d"], along="y")
    strip_rect(mb, 27.0, 39.0, oy, 71.0, Z, cols, along="y")           # to wharf A
    strip_rect(mb, DOOR[0], DOOR[1], -56.0, -oy, Z, [DIRT, GRAVEL], along="y")  # boathouse door to the ring
    strip_rect(mb, -ix, -WALL_X, BREACH[0], BREACH[1], Z, [GRAVEL, DIRT], along="x")  # the breach track
    # the mainland road and its spur
    strip_rect(mb, -238.0, -226.0, -120.0, 120.0, Z, cols, along="y", step=8.0)
    strip_rect(mb, -226.0, -205.1, -5.5, 5.5, Z, cols, along="x")
    for y in range(-116, 118, 8):
        box(mb, -232.1, -231.9, y - 1.5, y + 1.5, 0.05, 0.05 + 1e-4, ASPH_LINE, skip=("-z", "+x", "-x", "+y", "-y"))
    # the boathouse floor: planks
    for i in range(10):
        x0 = BOATHOUSE[0] + 2.0 * i
        box(mb, x0, x0 + 2.0, -73.1, -56.0, Z, Z + 1e-4, WOOD[i % 5], skip=("-z", "+x", "-x", "+y", "-y"))
    # yard paint: the exercise court, cop bays
    Zp = 0.02
    def line(x0, x1, y0, y1, col=ASPH_LINE):
        mb.face([(x0, y0, Zp), (x1, y0, Zp), (x1, y1, Zp), (x0, y1, Zp)], col, hint=UP)
    line(14.0, 38.0, -27.0, -26.8)
    line(14.0, 38.0, -9.2, -9.0)
    line(14.0, 14.2, -26.8, -9.2)
    line(37.8, 38.0, -26.8, -9.2)
    line(25.9, 26.1, -26.8, -21.0)
    line(25.9, 26.1, -15.0, -9.2)
    for x in (-13.0, -7.0, -1.0, 5.0, 11.0):
        line(x - 0.1, x + 0.1, -18.0, -10.0, YELLOW)
    line(-13.1, 11.1, -18.2, -18.0, YELLOW)
    for i in range(-6, 7):
        if i % 2 == 0:
            line(i * 1.2 - 0.6, i * 1.2 + 0.6, -29.6, -27.8, YELLOW)
    mb.build("DECO_CopsPrisonRoads")


# =====================================================================================================================
# The prison: walls, gates, towers, blocks, guard post
# =====================================================================================================================
def wall_run_x(mb, y_outer, y_inner, x0, x1, H=WALL_H):
    """A wall along x; y_outer on the sea side. Bands, panels, buttresses every 8 m on both faces."""
    ym, yM = min(y_outer, y_inner), max(y_outer, y_inner)
    n = max(1, int(round((x1 - x0) / 4.0)))
    for i in range(n):
        a, b = x0 + (x1 - x0) * i / n, x0 + (x1 - x0) * (i + 1) / n
        shade = STONE[i % 3]
        for yy, s in ((ym, -1), (yM, 1)):
            for z0, z1, c in ((0.0, 1.3, STONE_DARK), (1.3, H - 0.7, shade)):
                mb.face([(a, yy, z0), (b, yy, z0), (b, yy, z1), (a, yy, z1)], c, hint=(0, s, 0))
        mb.face([(a, ym, H - 0.7), (b, ym, H - 0.7), (b, yM, H - 0.7), (a, yM, H - 0.7)], STONE_DARK, hint=UP)
        # the coping, 12 cm over each face
        box(mb, a, b, ym - 0.12, yM + 0.12, H - 0.7, H, STONE_PALE, skip=("+x", "-x"))
        if i % 2 == 0:
            xc = (a + b) / 2
            for yy, s in ((ym, -1), (yM, 1)):
                box(mb, xc - 0.4, xc + 0.4, yy, yy + s * 0.35, 0.0, H - 1.0, STONE_DARK, skip=("-z", "-y" if s > 0 else "+y"))
    solid_rect(x0, x1, ym, yM)


def wall_run_y(mb, x_outer, x_inner, y0, y1, H=WALL_H):
    xm, xM = min(x_outer, x_inner), max(x_outer, x_inner)
    n = max(1, int(round((y1 - y0) / 4.0)))
    for i in range(n):
        a, b = y0 + (y1 - y0) * i / n, y0 + (y1 - y0) * (i + 1) / n
        shade = STONE[i % 3]
        for xx, s in ((xm, -1), (xM, 1)):
            for z0, z1, c in ((0.0, 1.3, STONE_DARK), (1.3, H - 0.7, shade)):
                mb.face([(xx, a, z0), (xx, b, z0), (xx, b, z1), (xx, a, z1)], c, hint=(s, 0, 0))
        mb.face([(xm, a, H - 0.7), (xM, a, H - 0.7), (xM, b, H - 0.7), (xm, b, H - 0.7)], STONE_DARK, hint=UP)
        box(mb, xm - 0.12, xM + 0.12, a, b, H - 0.7, H, STONE_PALE, skip=("+y", "-y"))
        if i % 2 == 0:
            yc = (a + b) / 2
            for xx, s in ((xm, -1), (xM, 1)):
                box(mb, xx, xx + s * 0.35, yc - 0.4, yc + 0.4, 0.0, H - 1.0, STONE_DARK, skip=("-z", "-x" if s > 0 else "+x"))
    solid_rect(xm, xM, y0, y1)


def end_cap_x(mb, x, ym, yM, H, s, col):
    mb.face([(x, ym, 0), (x, yM, 0), (x, yM, H), (x, ym, H)], col, hint=(s, 0, 0))


def end_cap_y(mb, y, xm, xM, H, s, col):
    mb.face([(xm, y, 0), (xM, y, 0), (xM, y, H), (xm, y, H)], col, hint=(0, s, 0))


def wire_x(mb, x0, x1, y, z):
    """Razor wire along x: a zigzag on brackets over the coping."""
    n = max(1, int((x1 - x0) / 0.8))
    for i in range(n):
        a, b = x0 + (x1 - x0) * i / n, x0 + (x1 - x0) * (i + 1) / n
        zz = z + 0.34 if i % 2 == 0 else z
        zb = z if i % 2 == 0 else z + 0.34
        mb.face([(a, y, zz), (b, y, zb), (b, y, zb + 0.05), (a, y, zz + 0.05)], STEEL, hint=(0, 1, 0))
        mb.face([(a, y - 0.01, zz), (b, y - 0.01, zb), (b, y - 0.01, zb + 0.05), (a, y - 0.01, zz + 0.05)], STEEL, hint=(0, -1, 0))


def wire_y(mb, y0, y1, x, z):
    n = max(1, int((y1 - y0) / 0.8))
    for i in range(n):
        a, b = y0 + (y1 - y0) * i / n, y0 + (y1 - y0) * (i + 1) / n
        zz = z + 0.34 if i % 2 == 0 else z
        zb = z if i % 2 == 0 else z + 0.34
        mb.face([(x, a, zz), (x, b, zb), (x, b, zb + 0.05), (x, a, zz + 0.05)], STEEL, hint=(1, 0, 0))
        mb.face([(x - 0.01, a, zz), (x - 0.01, b, zb), (x - 0.01, b, zb + 0.05), (x - 0.01, a, zz + 0.05)], STEEL, hint=(-1, 0, 0))


def build_walls():
    T = TOWER_HALF
    X, Y = WALL_X, WALL_Y
    xi, yi = X - WALL_T, Y - WALL_T
    twx, twy = X - 1.0 - T, Y - 1.0 - T  # the tower's inner faces (towers centred on the wall's line: x = 43, y = 31)
    # south wall, either side of the gate's pylons
    s = MB()
    GP = 2.5
    for x0, x1 in ((-twx, -SOUTH_GATE - GP), (SOUTH_GATE + GP, twx)):
        wall_run_x(s, -Y, -yi, x0, x1)
    wire_x(s, -twx, -SOUTH_GATE - GP, -Y + 1.0, WALL_H + 0.02)
    wire_x(s, SOUTH_GATE + GP, twx, -Y + 1.0, WALL_H + 0.02)
    s.build("SOLID_CopsPrisonWall_S")
    n = MB()
    for x0, x1 in ((-twx, -NORTH_GATE - GP), (NORTH_GATE + GP, twx)):
        wall_run_x(n, Y, yi, x0, x1)
    wire_x(n, -twx, -NORTH_GATE - GP, Y - 1.0, WALL_H + 0.02)
    wire_x(n, NORTH_GATE + GP, twx, Y - 1.0, WALL_H + 0.02)
    n.build("SOLID_CopsPrisonWall_N")
    e = MB()
    wall_run_y(e, X, xi, -twy, twy)
    wire_y(e, -twy, twy, X - 1.0, WALL_H + 0.02)
    e.build("SOLID_CopsPrisonWall_E")
    # the west wall has the breach: its ends step down towards it, the brick core showing
    w = MB()
    b0, b1 = BREACH
    wall_run_y(w, -X, -xi, -twy, b0 - 3.0)
    wall_run_y(w, -X, -xi, b1 + 3.0, twy)
    wire_y(w, -twy, b0 - 3.0, -X + 1.0, WALL_H + 0.02)
    wire_y(w, b1 + 3.0, twy, -X + 1.0, WALL_H + 0.02)
    for (y0, y1, h) in ((b0 - 3.0, b0 - 1.5, 6.2), (b0 - 1.5, b0, 4.0), (b1, b1 + 1.5, 3.4), (b1 + 1.5, b1 + 3.0, 5.6)):
        box(w, -X, -xi, y0, y1, 0.0, h, BRICK[0], top=BRICK[1], skip=("-z",))
    solid_rect(-X, -xi, b0 - 3.0, b0)
    solid_rect(-X, -xi, b1, b1 + 3.0)
    w.build("SOLID_CopsPrisonWall_W")
    # gatehouses
    for name, yo, half, s_ in (("S", -Y, SOUTH_GATE, -1), ("N", Y, NORTH_GATE, 1)):
        g = MB()
        ya, yb = min(yo, yo - s_ * WALL_T), max(yo, yo - s_ * WALL_T)
        for sign in (-1, 1):
            xa, xb = sorted((sign * half, sign * (half + GP)))
            box(g, xa, xb, ya - 0.8, yb + 0.8, 0.0, 10.0, CONC[1], top=STONE_PALE)
            box(g, xa - 0.15, xb + 0.15, ya - 0.95, yb + 0.95, 8.6, 9.2, CONC_DARK, skip=())
            solid_rect(xa, xb, ya - 0.8, yb + 0.8)
        # the lintel with a wide hazard band
        box(g, -half, half, ya - 0.5, yb + 0.5, 6.2, 9.0, CONC[0], top=STONE_PALE, skip=("+x", "-x"))
        n_stripe = int(half * 2 / 1.6)
        for k in range(n_stripe):
            x0 = -half + 2 * half * k / n_stripe
            x1 = -half + 2 * half * (k + 1) / n_stripe
            yf = (ya - 0.5) if s_ < 0 else (yb + 0.5)
            yy = yf + s_ * 0.03
            g.face([(x0, yy, 7.0), (x1, yy, 7.0), (x1, yy, 7.7), (x0, yy, 7.7)], YELLOW if k % 2 == 0 else STEEL_DARK, hint=(0, s_, 0))
        # the raised portcullis
        for k in range(int(half * 2 / 1.2) + 1):
            x = -half + 0.3 + k * 1.2
            if x > half - 0.1:
                break
            box(g, x - 0.06, x + 0.06, (ya + yb) / 2 - 0.06, (ya + yb) / 2 + 0.06, 5.5, 6.2, STEEL_DARK, skip=("+z",))
        box(g, -half + 0.02, half - 0.02, (ya + yb) / 2 - 0.09, (ya + yb) / 2 + 0.09, 5.35, 5.5, STEEL_DARK, skip=("+x", "-x"))
        g.build("SOLID_CopsPrisonGate_" + name)
    # wall lamps
    r = MB()
    for k, (x, y) in enumerate(((-24, -Y - 0.2), (24, -Y - 0.2), (-24, Y + 0.2), (24, Y + 0.2))):
        s_ = 1 if y > 0 else -1
        box(r, x - 0.5, x + 0.5, y, y + s_ * 0.5, 6.1, 6.35, STEEL_DARK, skip=())
        mk("MK_LAMP_W%d" % k, (x, y + s_ * 0.8, 5.8))
    r.build("DECO_CopsPrisonWallLamps")


def build_tower(i, cx, cy):
    mb = MB()
    H = 13.0
    h = TOWER_HALF
    # the shaft: base band, body, band
    box(mb, cx - h, cx + h, cy - h, cy + h, 0.0, 1.6, STONE_DARK, skip=("-z", "+z"))
    box(mb, cx - h, cx + h, cy - h, cy + h, 1.6, H - 1.4, STONE[i % 3], skip=("-z", "+z"))
    box(mb, cx - h, cx + h, cy - h, cy + h, H - 1.4, H - 0.4, CONC[0], skip=("-z", "+z"))
    # corbel out to the cabin
    c = 1.2
    A = [(cx - h, cy - h), (cx + h, cy - h), (cx + h, cy + h), (cx - h, cy + h)]
    B = [(cx - h - c, cy - h - c), (cx + h + c, cy - h - c), (cx + h + c, cy + h + c), (cx - h - c, cy + h + c)]
    for k in range(4):
        j = (k + 1) % 4
        mb.face([(A[k][0], A[k][1], H - 0.4), (A[j][0], A[j][1], H - 0.4), (B[j][0], B[j][1], H + 0.4), (B[k][0], B[k][1], H + 0.4)],
                CONC_DARK, away=(cx, cy, H - 1.0))
    # the cabin
    H1 = H + 0.4
    z0, z1, z2 = H1, H1 + 1.1, H1 + 2.9
    w = h + c
    box(mb, cx - w, cx + w, cy - w, cy + w, z0, z1, CONC[1], skip=("-z", "+z"))
    # window band: dark glass, posts in front of it
    box(mb, cx - w, cx + w, cy - w, cy + w, z1, z2, GLASS, skip=("-z", "+z"))
    for sx in (-1, 1):
        for k in range(-2, 3):
            v = k * w / 2.5
            box(mb, cx + sx * w, cx + sx * (w + 0.08), cy + v - 0.1, cy + v + 0.1, z1, z2, STEEL_DARK, skip=("-z", "+z", "-x" if sx > 0 else "+x"))
            box(mb, cx + v - 0.1, cx + v + 0.1, cy + sx * w, cy + sx * (w + 0.08), z1, z2, STEEL_DARK, skip=("-z", "+z", "-y" if sx > 0 else "+y"))
    # the eaves and a hipped roof
    e = w + 0.5
    box(mb, cx - e, cx + e, cy - e, cy + e, z2, z2 + 0.22, STEEL_DARK, skip=())
    R = [(cx - e, cy - e), (cx + e, cy - e), (cx + e, cy + e), (cx - e, cy + e)]
    for k in range(4):
        j = (k + 1) % 4
        mb.face([(R[k][0], R[k][1], z2 + 0.22), (R[j][0], R[j][1], z2 + 0.22), (cx, cy, z2 + 1.7)], ROOF2, away=(cx, cy, z2))
    # a ladder up the yard side
    sx = -1 if cx > 0 else 1
    sy = -1 if cy > 0 else 1
    xx = cx + sx * (h + 0.1)
    for side in (-0.35, 0.35):
        box(mb, xx - 0.03, xx + 0.03, cy + side - 0.03, cy + side + 0.03, 0.02, H - 0.4, STEEL_DARK, skip=("-z",))
    for z in range(1, 13):
        box(mb, xx - 0.025, xx + 0.025, cy - 0.32, cy + 0.32, z - 0.025, z + 0.025, STEEL, skip=("+y", "-y"))
    mb.build("SOLID_CopsPrisonTower_%d" % i)
    solid_rect(cx - h, cx + h, cy - h, cy + h)

    # the searchlight on a stalk at the roof's top: turned about its origin, with its beam
    top = z2 + 1.7
    head = MB()
    cyl(head, 0, 0, 0.18, -0.05, 0.5, 6, STEEL_DARK, cap=False)
    box(head, -0.45, 0.45, -0.42, 0.42, 0.5, 1.2, STEEL_DARK, skip=())
    box(head, 0.45, 0.6, -0.34, 0.34, 0.58, 1.12, LAMP, skip=("-x",))
    head.build("MOV_CopsPrisonSearch_%d" % i, loc=(cx, cy, top))
    beam = MB()
    L0, R0, R1, tilt = 56.0, 0.3, 7.0, math.radians(17.0)
    n = 10
    ex, ez = L0 * math.cos(tilt), -L0 * math.sin(tilt)
    z_h = 0.85
    for k in range(n):
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        def p(r, a, x, z):
            return (x + r * math.sin(a) * math.sin(tilt), r * math.cos(a), z + r * math.sin(a) * math.cos(tilt))
        beam.face([p(R0, a0, 0.65, z_h), p(R0, a1, 0.65, z_h), p(R1, a1, ex, z_h + ez), p(R1, a0, ex, z_h + ez)], "fff2bf", away=(ex * 0.5, 0, z_h + ez * 0.5))
    beam.build("MOV_CopsPrisonBeam_%d" % i, loc=(cx, cy, top))
    mk("MK_SEARCHAIM_%d" % i, (cx + ex, cy, top + z_h + ez))


def build_block(name, x0, x1, y0, y1, tag_col):
    mb = MB()
    H = 12.0
    box(mb, x0, x1, y0, y1, 0.0, 1.0, STONE_DARK, skip=("-z", "+z"))
    for f, (z0, z1) in enumerate(((1.0, 4.4), (4.4, 7.8), (7.8, H))):
        box(mb, x0, x1, y0, y1, z0, z1, CONC[f % 2] if f < 2 else CONC[2], skip=("-z", "+z"))
    # the parapet round a lower roof
    t = 0.45
    for a, b, c, d in ((x0, x1, y0, y0 + t), (x0, x1, y1 - t, y1), (x0, x0 + t, y0 + t, y1 - t), (x1 - t, x1, y0 + t, y1 - t)):
        box(mb, a, b, c, d, H, H + 0.8, CONC_PALE, skip=("-z",))
    mb.face([(x0 + t, y0 + t, H + 0.2), (x1 - t, y0 + t, H + 0.2), (x1 - t, y1 - t, H + 0.2), (x0 + t, y1 - t, H + 0.2)], ROOF2, hint=UP)
    # coloured bands between the floors, proud of the wall
    for z in (4.2, 7.6):
        for yy, s in ((y0, -1), (y1, 1)):
            box(mb, x0, x1, yy, yy + s * 0.07, z, z + 0.32, tag_col, skip=("-y" if s > 0 else "+y",))
    # barred windows on the long faces, three floors
    nx = int((x1 - x0) / 3.2)
    for yy, s in ((y0, -1), (y1, 1)):
        for k in range(nx):
            xc = x0 + (k + 0.5) * (x1 - x0) / nx
            for floor in range(3):
                z = 1.9 + floor * 3.4
                glow = hsh(xc, z, yy) < 0.28
                box(mb, xc - 0.7, xc + 0.7, yy, yy + s * 0.05, z, z + 1.5, LAMP if glow else GLASS, skip=("-y" if s > 0 else "+y",))
                box(mb, xc - 0.85, xc + 0.85, yy, yy + s * 0.09, z - 0.14, z, CONC_PALE, skip=("-y" if s > 0 else "+y", "-z"))
                for b in (-0.35, 0.0, 0.35):
                    box(mb, xc + b - 0.03, xc + b + 0.03, yy + s * 0.05, yy + s * 0.1, z, z + 1.5, STEEL_DARK, skip=("-y" if s > 0 else "+y", "-z", "+z"))
    # end doors and a fire stair
    for xx, s in ((x0, -1), (x1, 1)):
        yc = (y0 + y1) / 2
        box(mb, xx, xx + s * 0.08, yc - 1.4, yc + 1.4, 0.0, 3.0, STEEL, skip=("-z", "-x" if s > 0 else "+x"))
        box(mb, xx, xx + s * 0.5, yc - 1.8, yc + 1.8, 3.0, 3.25, CONC_DARK, skip=("-x" if s > 0 else "+x",))
    # roof life
    for k in range(3):
        xc = x0 + (x1 - x0) * (k + 0.5) / 3
        box(mb, xc - 1.2, xc + 1.2, (y0 + y1) / 2 - 1.0, (y0 + y1) / 2 + 1.0, H + 0.2, H + 1.3, STEEL, skip=("-z",))
        cyl(mb, xc + 2.4, (y0 + y1) / 2 + 2.6, 0.3, H + 0.2, H + 2.2, 6, STEEL_DARK)
    mb.build(name)
    solid_rect(x0, x1, y0, y1)


def build_guard_post():
    mb = MB()
    cx, cy = 0.0, 12.0
    cyl(mb, cx, cy, 4.0, 0.0, 2.6, 10, STONE_DARK, cap=False)
    cyl(mb, cx, cy, 4.0, 2.6, 2.9, 10, CONC_PALE, cap=True)
    cyl(mb, cx, cy, 2.3, 2.9, 11.0, 8, CONC[0], cap=False)
    cyl(mb, cx, cy, 2.3, 11.0, 11.9, 8, CONC_DARK, r1=4.0, cap=False)
    cyl(mb, cx, cy, 4.0, 11.9, 12.6, 10, CONC[1], cap=False)
    cyl(mb, cx, cy, 4.0, 12.6, 14.2, 10, GLASS, cap=False)
    cyl(mb, cx, cy, 4.5, 14.2, 14.45, 10, STEEL_DARK, cap=False)
    # eaves' underside and the roof cone
    cyl(mb, cx, cy, 4.5, 14.45, 16.6, 10, ROOF2, r1=0.25, cap=False)
    cyl(mb, cx, cy, 0.07, 16.6, 21.0, 5, STEEL_DARK, cap=False)
    mb.build("SOLID_CopsPrisonGuardPost")
    solid_rect(cx - 4, cx + 4, cy - 4, cy + 4)
    flag = MB()
    for k in range(4):
        x0, x1 = k * 0.55, (k + 1) * 0.55
        for s, dy in ((1, 0.01), (-1, -0.01)):
            flag.face([(x0, dy, 0), (x1, dy, 0), (x1, dy, 1.1), (x0, dy, 1.1)], RED if k < 2 else WHITE, hint=(0, s, 0))
    flag.build("MOV_CopsPrisonFlag", loc=(cx + 0.08, cy, 19.8))


def build_yard_props():
    mb = MB()
    # jersey barriers round the court, leaving the spawns and the gate clear
    for (x, y, along) in ((-18, -22, "y"), (-24, -12, "x"), (18, -3, "x"), (-20, -4, "x")):
        hl = 2.0
        xa, xb, ya, yb = (x - 0.35, x + 0.35, y - hl, y + hl) if along == "y" else (x - hl, x + hl, y - 0.35, y + 0.35)
        box(mb, xa, xb, ya, yb, 0.0, 0.3, CONC_DARK, skip=("-z", "+z"))
        if along == "y":
            box(mb, xa + 0.15, xb - 0.15, ya, yb, 0.3, 1.0, CONC_PALE, skip=("-z",))
        else:
            box(mb, xa, xb, ya + 0.15, yb - 0.15, 0.3, 1.0, CONC_PALE, skip=("-z",))
        solid_rect(xa, xb, ya, yb)
    # basketball hoop at the court's east end
    box(mb, 38.2, 38.5, -18.3, -17.7, 0.0, 3.6, STEEL_DARK)
    box(mb, 37.7, 38.2, -18.8, -17.2, 3.0, 4.0, WHITE, skip=())
    solid_rect(38.2, 38.5, -18.3, -17.7)
    # the prison bus, parked in the south-west corner of the court
    bus(mb, -34.0, -24.5)
    # the mess shed at the north lane
    box(mb, -40.5, -34.0, 18.0, 28.0, 0.0, 3.4, BRICK[0], top=ROOF)
    solid_rect(-40.5, -34.0, 18.0, 28.0)
    mb.build("SOLID_CopsPrisonYardProps")


def bus(mb, cx, cy, hx=1.4, hy=5.0):
    x0, x1, y0, y1 = cx - hx, cx + hx, cy - hy, cy + hy
    box(mb, x0, x1, y0, y1, 0.45, 1.4, NAVY, skip=())
    box(mb, x0, x1, y0, y1, 1.4, 2.4, GLASS, skip=("-z", "+z"))
    for k in range(9):
        v = y0 + (k + 0.5) * (y1 - y0) / 9
        for sx in (-1, 1):
            xx = cx + sx * hx
            box(mb, xx, xx + sx * 0.05, v - 0.08, v + 0.08, 1.4, 2.4, STEEL_DARK, skip=("-z", "+z", "-x" if sx > 0 else "+x"))
    box(mb, x0 - 0.04, x1 + 0.04, y0 - 0.04, y1 + 0.04, 2.4, 2.8, WHITE, top=CONC_PALE, skip=())
    for wy in (y0 + 1.6, y1 - 1.6):
        for sx in (-1, 1):
            box(mb, cx + sx * hx - 0.18 if sx > 0 else cx - hx - 0.02, cx + hx + 0.02 if sx > 0 else cx - hx + 0.18, wy - 0.5, wy + 0.5, 0.0, 0.9, "1a1a1c", skip=("-z",))
    solid_rect(x0, x1, y0, y1)


# =====================================================================================================================
# The rest of the island
# =====================================================================================================================
def gable(mb, x0, x1, y0, y1, z0, ridge, col, axis="y", over=0.35, gable_col=None):
    """A pitched roof with its ridge along axis, two slopes and two gable ends."""
    gable_col = gable_col or col
    if axis == "y":
        xc = (x0 + x1) / 2
        mb.face([(x0 - over, y0 - over, z0), (xc, y0 - over, ridge), (xc, y1 + over, ridge), (x0 - over, y1 + over, z0)], col, away=(x1, (y0 + y1) / 2, z0))
        mb.face([(x1 + over, y0 - over, z0), (xc, y0 - over, ridge), (xc, y1 + over, ridge), (x1 + over, y1 + over, z0)], col, away=(x0, (y0 + y1) / 2, z0))
        mb.face([(x0, y0, z0), (x1, y0, z0), (xc, y0, ridge - 0.1)], gable_col, hint=(0, -1, 0))
        mb.face([(x0, y1, z0), (x1, y1, z0), (xc, y1, ridge - 0.1)], gable_col, hint=(0, 1, 0))
    else:
        yc = (y0 + y1) / 2
        mb.face([(x0 - over, y0 - over, z0), (x0 - over, yc, ridge), (x1 + over, yc, ridge), (x1 + over, y0 - over, z0)], col, away=((x0 + x1) / 2, y1, z0))
        mb.face([(x0 - over, y1 + over, z0), (x0 - over, yc, ridge), (x1 + over, yc, ridge), (x1 + over, y1 + over, z0)], col, away=((x0 + x1) / 2, y0, z0))
        mb.face([(x0, y0, z0), (x0, y1, z0), (x0, yc, ridge - 0.1)], gable_col, hint=(-1, 0, 0))
        mb.face([(x1, y0, z0), (x1, y1, z0), (x1, yc, ridge - 0.1)], gable_col, hint=(1, 0, 0))


def windows_x(mb, x0, x1, yy, s, z, h, n, col=GLASS, frame=CREAM):
    for k in range(n):
        xc = x0 + (k + 0.5) * (x1 - x0) / n
        box(mb, xc - 0.7, xc + 0.7, yy, yy + s * 0.05, z, z + h, col, skip=("-y" if s > 0 else "+y",))
        box(mb, xc - 0.85, xc + 0.85, yy, yy + s * 0.09, z - 0.12, z, frame, skip=("-y" if s > 0 else "+y", "-z"))


def windows_y(mb, y0, y1, xx, s, z, h, n, col=GLASS, frame=CREAM):
    for k in range(n):
        yc = y0 + (k + 0.5) * (y1 - y0) / n
        box(mb, xx, xx + s * 0.05, yc - 0.7, yc + 0.7, z, z + h, col, skip=("-x" if s > 0 else "+x",))
        box(mb, xx, xx + s * 0.09, yc - 0.85, yc + 0.85, z - 0.12, z, frame, skip=("-x" if s > 0 else "+x", "-z"))


def build_warden():
    mb = MB()
    x0, x1, y0, y1 = 68.0, 80.0, -14.0, 2.0
    box(mb, x0, x1, y0, y1, 0.0, 0.7, STONE_DARK, skip=("-z", "+z"))
    box(mb, x0, x1, y0, y1, 0.7, 5.6, CREAM, skip=("-z", "+z"))
    windows_y(mb, y0, y1, x0, -1, 1.5, 1.6, 4)
    windows_y(mb, y0, y1, x1, 1, 1.5, 1.6, 4, col=LAMP)
    windows_x(mb, x0, x1, y1, 1, 1.5, 1.6, 3)
    windows_x(mb, x0, x1, y0, -1, 1.5, 1.6, 3)
    gable(mb, x0, x1, y0, y1, 5.6, 9.4, "6e2330", axis="y", gable_col=CREAM)
    # a porch facing the ring road
    box(mb, x0 - 2.0, x0, -9.0, -3.0, 0.0, 0.35, CONC[0], skip=("-z", "+x"))
    for y in (-8.7, -3.3):
        box(mb, x0 - 1.9, x0 - 1.7, y - 0.1, y + 0.1, 0.35, 3.0, CREAM, skip=("-z",))
    box(mb, x0 - 2.2, x0, -9.2, -2.8, 3.0, 3.2, "6e2330", skip=("+x",))
    cyl(mb, 76.0, -3.0, 0.5, 9.0 - 2.0, 10.0, 6, BRICK[0], cap=True)
    mb.build("SOLID_CopsPrisonWarden")
    solid_rect(x0, x1, y0, y1)
    solid_rect(x0 - 2.0, x0, -9.0, -3.0)


def build_water_tower():
    mb = MB()
    cx, cy = 84.0, 28.0
    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        x, y = cx + sx * 2.2, cy + sy * 2.2
        mb_leg(mb, x, y, cx + sx * 1.3, cy + sy * 1.3)
        solid_rect(x - 0.2, x + 0.2, y - 0.2, y + 0.2)
    for z in (3.5, 7.0):
        f = 1 - z / 22
        for a, b in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
            S.obox(mb, cx + (a[0] + b[0]) * 1.1 * f, cy + (a[1] + b[1]) * 1.1 * f, math.atan2(b[1] - a[1], b[0] - a[0]), 2.2 * f - 0.07, 0.05, z, z + 0.1, STEEL_DARK)
    cyl(mb, cx, cy, 2.9, 10.0, 13.6, 10, RUST, cap=False)
    cyl(mb, cx, cy, 2.9, 9.6, 10.0, 10, STEEL_DARK, r1=2.9, cap=False)
    cyl(mb, cx, cy, 2.9, 13.6, 15.2, 10, STEEL, r1=0.2, cap=False)
    mb.build("SOLID_CopsPrisonWaterTower")


def mb_leg(mb, x, y, x2, y2, z1=10.0, r=0.14):
    for k in range(4):
        a0, a1 = math.pi / 4 + k * math.pi / 2, math.pi / 4 + (k + 1) * math.pi / 2
        mb.face([(x + r * math.cos(a0), y + r * math.sin(a0), 0), (x + r * math.cos(a1), y + r * math.sin(a1), 0),
                 (x2 + r * math.cos(a1), y2 + r * math.sin(a1), z1), (x2 + r * math.cos(a0), y2 + r * math.sin(a0), z1)], STEEL_DARK,
                away=((x + x2) / 2, (y + y2) / 2, z1 / 2))


def build_workshop():
    mb = MB()
    x0, x1, y0, y1 = -28.0, -4.0, 56.0, 66.0
    box(mb, x0, x1, y0, y1, 0.0, 0.6, STONE_DARK, skip=("-z", "+z"))
    box(mb, x0, x1, y0, y1, 0.6, 4.6, BRICK[0], skip=("-z", "+z"))
    windows_x(mb, x0, x1, y0, -1, 1.4, 2.2, 7)
    # a saw-tooth roof
    n = 4
    for k in range(n):
        a, b = x0 + (x1 - x0) * k / n, x0 + (x1 - x0) * (k + 1) / n
        mb.face([(a, y0, 4.6), (a, y1, 4.6), (b, y1, 6.6), (b, y0, 6.6)], ROOF, away=(b, (y0 + y1) / 2, 4.0))
        mb.face([(b, y0, 4.6), (b, y1, 4.6), (b, y1, 6.6), (b, y0, 6.6)], GLASS, away=(a, (y0 + y1) / 2, 5.0))
        mb.face([(a, y0, 4.6), (b, y0, 4.6), (b, y0, 6.6)], BRICK[1], hint=(0, -1, 0))
        mb.face([(a, y1, 4.6), (b, y1, 4.6), (b, y1, 6.6)], BRICK[1], hint=(0, 1, 0))
    cyl(mb, -25.0, 62.0, 0.8, 4.6 + 2.0, 13.0, 8, BRICK[1], r1=0.6, cap=True)
    mb.build("SOLID_CopsPrisonWorkshop")
    solid_rect(x0, x1, y0, y1)


def build_outbuildings():
    mb = MB()
    # generator shed (north-west)
    box(mb, -76.0, -68.0, 22.0, 30.0, 0.0, 3.4, CONC[2], skip=("-z", "+z"))
    gable(mb, -76.0, -68.0, 22.0, 30.0, 3.4, 5.2, ROOF, axis="x", gable_col=CONC[2])
    solid_rect(-76.0, -68.0, 22.0, 30.0)
    # guard booth by the causeway's island end, its boom raised
    box(mb, -80.0, -76.0, 8.0, 12.0, 0.0, 1.1, CONC_PALE, skip=("-z", "+z"))
    box(mb, -80.0, -76.0, 8.0, 12.0, 1.1, 2.6, GLASS, skip=("-z", "+z"))
    box(mb, -80.3, -75.7, 7.7, 12.3, 2.6, 2.85, RED, skip=())
    solid_rect(-80.0, -76.0, 8.0, 12.0)
    box(mb, -83.0, -82.4, 6.4, 7.0, 0.0, 1.2, STEEL, skip=("-z",))
    solid_rect(-83.0, -82.4, 6.4, 7.0)
    for k in range(6):
        z0, z1 = 1.2 + k * 1.15, 1.2 + (k + 1) * 1.15
        box(mb, -82.8, -82.6, 6.6, 6.8, z0, z1, RED if k % 2 == 0 else WHITE, skip=("+z", "-z"))
    # the foghorn station: a concrete bunker on the east point, its twin horns pointing out to sea
    box(mb, 82.0, 88.0, -18.0, -12.0, 0.0, 3.0, CONC[2], top=CONC[0])
    solid_rect(82.0, 88.0, -18.0, -12.0)
    box(mb, 84.5, 85.5, -16.5, -13.5, 3.0, 4.0, STEEL_DARK, skip=("-z",))
    for y in (-16.0, -14.0):
        for k in range(5):
            r0, r1 = 0.2 + 0.1 * k, 0.28 + 0.1 * k + (0.18 if k == 4 else 0)
            x0, x1 = 85.5 + k * 0.75, 85.5 + (k + 1) * 0.75
            for a in range(8):
                t0, t1 = 2 * math.pi * a / 8, 2 * math.pi * (a + 1) / 8
                mb.face([(x0, y + r0 * math.cos(t0), 4.2 + r0 * math.sin(t0)), (x0, y + r0 * math.cos(t1), 4.2 + r0 * math.sin(t1)),
                         (x1, y + r1 * math.cos(t1), 4.2 + r1 * math.sin(t1)), (x1, y + r1 * math.cos(t0), 4.2 + r1 * math.sin(t0))], RED,
                        away=((x0 + x1) / 2, y, 4.2))
    # the graveyard behind its stone wall (no way in)
    gx0, gx1, gy0, gy1 = 10.0, 32.0, -68.0, -56.0
    t = 0.5
    for a, b, c, d in ((gx0, gx1, gy0, gy0 + t), (gx0, gx1, gy1 - t, gy1), (gx0, gx0 + t, gy0 + t, gy1 - t), (gx1 - t, gx1, gy0 + t, gy1 - t)):
        box(mb, a, b, c, d, 0.0, 1.2, STONE[1], top=STONE_PALE)
    solid_rect(gx0, gx1, gy0, gy1)
    for i in range(5):
        for j in range(2):
            x, y = gx0 + 2.5 + i * 4.0, gy0 + 3.2 + j * 5.0
            box(mb, x - 0.4, x + 0.4, y - 0.08, y + 0.08, 0.0, 0.8, STONE_PALE)
            box(mb, x - 0.08, x + 0.08, y - 0.1, y + 0.1, 0.8, 1.25, STONE_PALE, skip=("-z",))
    # lamp poles round the ring (outer edge), iron on concrete foots
    for x, y in ((66.8, 26), (66.8, -26), (28, 52.8), (-28, 52.8), (-66.8, 22), (-66.8, -22), (22, -52.8), (-22, -52.8)):
        box(mb, x - 0.2, x + 0.2, y - 0.2, y + 0.2, 0.0, 0.5, CONC_PALE)
        box(mb, x - 0.06, x + 0.06, y - 0.06, y + 0.06, 0.5, 5.2, STEEL_DARK, skip=("-z",))
        solid_rect(x - 0.2, x + 0.2, y - 0.2, y + 0.2)
    mb.build("SOLID_CopsPrisonOutbuildings")
    # the prison bus at the causeway stop
    b = MB()
    bus(b, -80.0, -13.0)
    b.build("SOLID_CopsPrisonBus")
    # wreck and rubble by the breach, rocks along the shores (solid, kept off the routes)
    r = MB()
    for (x, y, rx, ry, h) in ((-47.0, -24.0, 1.6, 1.1, 1.1), (-49.5, -21.6, 1.0, 0.9, 0.8), (-46.0, -6.0, 1.5, 1.2, 1.0),
                              (-48.0, -8.2, 0.9, 0.8, 0.7), (-40.0, -23.0, 1.1, 0.9, 0.8), (-40.0, -7.0, 1.2, 0.9, 0.8),
                              (-14.0, -66.0, 3.0, 2.2, 2.4), (-6.0, -68.0, 1.8, 1.5, 1.5), (44.0, -62.0, 2.4, 1.7, 1.8),
                              (82.0, 34.0, 2.0, 1.6, 1.4), (-62.0, 49.0, 2.2, 1.5, 1.6), (72.0, -40.0, 2.4, 2.0, 2.0),
                              (-74.0, -38.0, 2.6, 2.0, 2.2), (-82.0, 14.0, 1.6, 1.3, 1.2), (6.0, 66.0, 2.2, 1.5, 1.6)):
        rock(r, x, y, 0.0, rx, ry, h, ROCK if h > 1.2 else [BRICK[0], STONE[0], BRICK[1]])
        solid_rect(x - rx * 0.8, x + rx * 0.8, y - ry * 0.8, y + ry * 0.8)
    r.build("SOLID_CopsPrisonRocks")
    # dead scrub and grass tufts (no collider, knee high)
    d = MB()
    for k in range(64):
        for _ in range(30):
            x, y = rnd.uniform(-88, 92), rnd.uniform(-72, 70)
            if inside(ISLAND, x, y, 4.0) and not (abs(x) < WALL_X + 2 and abs(y) < WALL_Y + 2) and not on_road(x, y):
                break
        s = rnd.uniform(0.25, 0.5)
        cyl(d, x, y, s, 0.0, s * 1.2, 5, HEDGE[k % 4], r1=s * 0.25, cap=False)
    d.build("DECO_CopsPrisonScrub")


def on_road(x, y):
    hx, hy, ch, hw = RING
    if abs(x) < hx + hw + 1 and abs(y) < hy + hw + 1 and not (abs(x) < hx - hw - 1 and abs(y) < hy - hw - 1):
        return True
    if abs(y) < 7 and x < -60:
        return True
    if 25 < x < 41 and y > 50:
        return True
    return False


# =====================================================================================================================
# Boathouse (hideout)
# =====================================================================================================================
def plank_wall_x(mb, x0, x1, y, s, z0, z1, gaps=()):
    """Vertical boards along x, on the plane y (facing s), with door gaps."""
    n = int((x1 - x0) / 0.8)
    for k in range(n):
        a, b = x0 + (x1 - x0) * k / n, x0 + (x1 - x0) * (k + 1) / n
        if any(a < g1 - 1e-6 and b > g0 + 1e-6 for g0, g1 in gaps):
            continue
        top = z1 - (0.15 if k % 7 == 3 else 0.0)
        mb.face([(a, y, z0), (b, y, z0), (b, y, top), (a, y, top)], WOOD[(k * 3) % 5], hint=(0, s, 0))


def plank_wall_y(mb, y0, y1, x, s, z0, z1):
    n = int((y1 - y0) / 0.8)
    for k in range(n):
        a, b = y0 + (y1 - y0) * k / n, y0 + (y1 - y0) * (k + 1) / n
        top = z1 - (0.15 if k % 7 == 3 else 0.0)
        mb.face([(x, a, z0), (x, b, z0), (x, b, top), (x, a, top)], WOOD[(k * 3) % 5], hint=(s, 0, 0))


def build_boathouse():
    x0, x1, y0, y1 = BOATHOUSE
    yw = y0 + 0.9       # the walls end at the seawall's inner face
    t = 0.3
    H = 5.2
    w = MB()
    # the long walls, both faces
    plank_wall_y(w, yw, y1, x0, -1, 0.0, H)
    plank_wall_y(w, yw, y1, x0 + t, 1, 0.0, H)
    plank_wall_y(w, yw, y1, x1, 1, 0.0, H)
    plank_wall_y(w, yw, y1, x1 - t, -1, 0.0, H)
    for xa, xb in ((x0, x0 + t), (x1 - t, x1)):
        box(w, xa, xb, yw, y1, H - 0.12, H, WOOD_DARK, skip=("-z", "+y", "-y", "+x", "-x"))
    # the land wall with the door, both faces, a lintel over the door
    plank_wall_x(w, x0, x1, y1, 1, 0.0, H, gaps=(DOOR,))
    plank_wall_x(w, x0 + t, x1 - t, y1 - t, -1, 0.0, H, gaps=(DOOR,))
    box(w, -51.6, -40.4, y1 - t, y1, 4.1, H, WOOD_DARK, skip=("+z", "+x", "-x"))
    # the door's jambs: stout posts over the boards' cut ends
    for xa, xb in ((-52.35, -51.6), (-40.4, -39.65)):
        box(w, xa, xb, y1 - t - 0.05, y1 + 0.05, 0.0, H + 0.02, WOOD_DARK, skip=("-z",))
    solid_rect(x0, x0 + t, yw, y1)
    solid_rect(x1 - t, x1, yw, y1)
    solid_rect(x0, DOOR[0], y1 - t, y1)
    solid_rect(DOOR[1], x1, y1 - t, y1)
    # posts at the corners and along the walls
    for x in (x0 - 0.12, x1 + 0.12):
        for y in (yw + 0.3, (yw + y1) / 2, y1 - 0.3):
            box(w, x - 0.12, x + 0.12, y - 0.14, y + 0.14, 0.0, H + 0.02, WOOD_DARK, skip=("-z",))
    w.build("SOLID_CopsPrisonBoathouse")
    # the roof: rusty corrugated, an old patch, an underside to see from inside, the sea gable half-open, and a loft beam
    r = MB()
    xc = (x0 + x1) / 2
    ridge, over = 8.6, 0.5
    n = 9
    for side, xe in ((-1, x0 - over), (1, x1 + over)):
        for k in range(n):
            a, b = y0 - over + (y1 - y0 + 2 * over) * k / n, y0 - over + (y1 - y0 + 2 * over) * (k + 1) / n
            c = (ROOF, RUST, ROOF2, ROOF)[(k * 5 + (side > 0)) % 4]
            r.face([(xe, a, H), (xc, a, ridge), (xc, b, ridge), (xe, b, H)], c, hint=UP)
            r.face([(xe, a, H - 0.06), (xc, a, ridge - 0.06), (xc, b, ridge - 0.06), (xe, b, H - 0.06)], WOOD_DARK, hint=DOWN)
    # gables
    r.face([(x0, y1, H), (x1, y1, H), (xc, y1, ridge - 0.08)], WOOD[0], hint=(0, 1, 0))
    r.face([(x0, y1 - t, H), (x1, y1 - t, H), (xc, y1 - t, ridge - 0.08)], WOOD[1], hint=(0, -1, 0))
    r.face([(x0, y0, H), (x1, y0, H), (xc, y0, ridge - 0.08)], WOOD[2], hint=(0, -1, 0))
    r.face([(x0, y0 + t, H), (x1, y0 + t, H), (xc, y0 + t, ridge - 0.08)], WOOD[3], hint=(0, 1, 0))
    # beams
    for y in (-71.0, -65.0, -59.0):
        box(r, x0 + t, x1 - t, y - 0.12, y + 0.12, 5.2, 5.5, WOOD_DARK, skip=("+x", "-x"))
    # the old rowing boat hung in the rafters
    boat_mesh(r, xc, -64.0, 5.7, 5.2, 1.3, 0.75, WOOD[2], WOOD[1], None)
    r.build("DECO_CopsPrisonBoathouseRoof")
    # the slip: planks running down into the water, two rails, and the side ledges
    s = MB()
    sx0, sx1, sy = SLIP
    n = 12
    for k in range(n):
        a, b = y0 + (sy - y0) * k / n, y0 + (sy - y0) * (k + 1) / n
        za, zb = -2.2 * k / n, -2.2 * (k + 1) / n
        s.face([(sx0, a, za), (sx1, a, za), (sx1, b, zb), (sx0, b, zb)], WOOD[k % 5], hint=UP)
    s.build("ROAD_CopsPrisonSlip")
    d = MB()
    for x in (-49.0, -43.0):
        d.face([(x - 0.1, y0, 0.05), (x + 0.1, y0, 0.05), (x + 0.1, sy, -2.15), (x - 0.1, sy, -2.15)], STEEL_DARK, hint=UP)
    # tide posts along the slip
    for x in (sx0 - 0.5, sx1 + 0.5):
        for y in (-77.0, -81.0, -85.0):
            cyl(d, x, y, 0.2, SKIRT_Z, 1.4, 6, WOOD_DARK)
    # lanterns inside
    box(d, xc - 0.15, xc + 0.15, -57.5, -57.2, 4.0, 4.4, STEEL_DARK, skip=())
    d.build("DECO_CopsPrisonSlipDressing")
    mk("MK_LAMP_B0", (xc, -62.0, 4.4))
    # the inner barrels and rope store against the walls (solid: small and in the corners)
    c = MB()
    for x, y in ((-55.0, -58.0), (-55.0, -59.0), (-37.0, -58.0), (-37.0, -71.0), (-55.0, -71.0)):
        cyl(c, x, y, 0.42, 0.0, 1.0, 8, WOOD[1], top=WOOD_DARK)
        solid_rect(x - 0.4, x + 0.4, y - 0.4, y + 0.4)
    c.build("SOLID_CopsPrisonBoathouseStore")
    # the sign over the door: a bright fish on a board (readable as "old fishing place")
    g = MB()
    box(g, xc - 2.2, xc + 2.2, y1, y1 + 0.08, 4.2, 5.0, WOOD_PALE, skip=("-y",))
    box(g, xc - 1.4, xc + 1.0, y1 + 0.08, y1 + 0.12, 4.4, 4.8, ORANGE, skip=("-y",))
    g.build("DECO_CopsPrisonBoathouseSign")


# =====================================================================================================================
# Boats and wharves
# =====================================================================================================================
def boat_mesh(mb, cx, cy, cz, length, beam, h, col, deck, cabin, stripe=None):
    """A hull with its bow towards -Y; the base of the hull at cz."""
    stations = [(-0.5, 0.06, 0.45), (-0.34, 0.46, 0.1), (0.0, 0.5, 0.0), (0.34, 0.46, 0.04), (0.5, 0.36, 0.08)]
    Lp = []
    Rp = []
    Lt = []
    Rt = []
    for s, hw, rise in stations:
        y = cy + s * length
        Lp.append((cx - hw * beam * 0.55, y, cz + rise * 0.3))
        Rp.append((cx + hw * beam * 0.55, y, cz + rise * 0.3))
        Lt.append((cx - hw * beam, y, cz + h + rise))
        Rt.append((cx + hw * beam, y, cz + h + rise))
    for k in range(len(stations) - 1):
        mb.face([Lp[k], Lp[k + 1], Lt[k + 1], Lt[k]], col, away=(cx, cy, cz + h))
        mb.face([Rp[k], Rp[k + 1], Rt[k + 1], Rt[k]], col, away=(cx, cy, cz + h))
    mb.face([Lp[-1], Rp[-1], Rt[-1], Lt[-1]], col, hint=(0, 1, 0))
    mb.face(Lp + list(reversed(Rp)), WOOD_DARK, hint=DOWN)
    deck_col = deck or WOOD_DARK
    mb.face(Lt + list(reversed(Rt)), deck_col, hint=UP)
    if stripe:
        o = 0.02
        for k in range(len(stations) - 1):
            for sgn, a, b in ((-1, Lt[k], Lt[k + 1]), (1, Rt[k], Rt[k + 1])):
                mb.face([(a[0] + sgn * o, a[1], a[2] - 0.08), (b[0] + sgn * o, b[1], b[2] - 0.08),
                         (b[0] + sgn * o, b[1], b[2] - 0.28), (a[0] + sgn * o, a[1], a[2] - 0.28)], stripe, hint=(sgn, 0, 0))
    if cabin:
        w, d, cz2 = beam * 0.34, length * 0.16, cz + h + 0.02
        cy2 = cy + length * 0.08
        box(mb, cx - w, cx + w, cy2 - d, cy2 + d, cz2, cz2 + 0.7, cabin, skip=("-z", "+z"))
        box(mb, cx - w, cx + w, cy2 - d, cy2 + d, cz2 + 0.7, cz2 + 1.25, GLASS, skip=("-z", "+z"))
        box(mb, cx - w - 0.1, cx + w + 0.1, cy2 - d - 0.1, cy2 + d + 0.1, cz2 + 1.25, cz2 + 1.42, cabin, skip=())


def build_boat(name, x, y, length, beam, h, col, cabin, stripe=None, deck=None, draft=0.28):
    mb = MB()
    boat_mesh(mb, 0, 0, -draft, length, beam, h, col, deck, cabin, stripe)
    return mb.build(name, loc=(x, y, SEA_Z))


def build_wharf(tag, x0, x1, yland, ysea):
    """A timber wharf from the coast out to sea, two finger piers, a low curb with bollards, piles, a derrick and cargo."""
    s = 1 if ysea > yland else -1
    w, d = MB(), MB()
    ya, yb = min(yland, ysea), max(yland, ysea)
    Z = DECK_Z
    # the deck: boards across
    n = int((x1 - x0) / 1.2)
    for k in range(n):
        a, b = x0 + (x1 - x0) * k / n, x0 + (x1 - x0) * (k + 1) / n
        w.face([(a, ya, Z), (b, ya, Z), (b, yb, Z), (a, yb, Z)], WOOD[(k * 7) % 5], hint=UP)
    # fingers
    fingers = (x0 + 6.0, x1 - 6.0)
    ye = ysea + s * 20.0
    for fx in fingers:
        ym, yM = min(ysea, ye), max(ysea, ye)
        m = 10
        for k in range(m):
            a, b = ym + (yM - ym) * k / m, ym + (yM - ym) * (k + 1) / m
            w.face([(fx - 2.5, a, Z), (fx + 2.5, a, Z), (fx + 2.5, b, Z), (fx - 2.5, b, Z)], WOOD[k % 5], hint=UP)
    # the deck's edge faces and underside hanging down (a beam)
    Zb = -0.45
    edge = []
    fxs = sorted(fingers)
    # sea edge between the fingers
    stops = [x0, fxs[0] - 2.5, fxs[0] + 2.5, fxs[1] - 2.5, fxs[1] + 2.5, x1]
    for i in (0, 2, 4):
        edge.append(((stops[i], ysea), (stops[i + 1], ysea)))
    edge.append(((x0, yland), (x0, ysea)))
    edge.append(((x1, yland), (x1, ysea)))
    for fx in fxs:
        edge.append(((fx - 2.5, ysea), (fx - 2.5, ye)))
        edge.append(((fx + 2.5, ysea), (fx + 2.5, ye)))
        edge.append(((fx - 2.5, ye), (fx + 2.5, ye)))
    cx = (x0 + x1) / 2
    cy = (yland + ysea) / 2
    for a, b in edge:
        mb_face_edge(w, a, b, Z, Zb, WOOD_DARK)
    mx = cx
    w.build("ROAD_CopsPrisonDock_" + tag)
    # piles and a curb: timber 22 cm tall, with mooring bollards every 6 m (cars can drop off between them: the sea is Soaked)
    for a, b in edge:
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        ux, uy = (b[0] - a[0]) / l, (b[1] - a[1]) / l
        m = max(1, int(l / 4.5))
        for k in range(m + 1):
            t = k * l / m
            x, y = a[0] + ux * t, a[1] + uy * t
            cyl(d, x, y, 0.22, SKIRT_Z, Zb - 0.02, 6, WOOD_DARK, cap=False)
    d.build("DECO_CopsPrisonDockPiles_" + tag)
    c = MB()
    for a, b in edge:
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        if l < 5.5:
            continue
        ux, uy = (b[0] - a[0]) / l, (b[1] - a[1]) / l
        px, py = -uy, ux
        # which side is the deck's? towards the wharf's middle (or the finger's)
        dot = (cx - a[0]) * px + (cy - a[1]) * py
        off = 0.14 if dot > 0 else -0.14
        ang = math.atan2(uy, ux)
        mm = max(1, int(l / 6.0))
        for k in range(mm):
            t = (k + 0.5) * l / mm
            x, y = a[0] + ux * t + px * off, a[1] + uy * t + py * off
            S.obox(c, x, y, ang, l / mm * 0.5 - 0.5, 0.12, Z, Z + 0.22, WOOD_PALE, skip=("bottom",))
            # the bollard at each end of this length of curb
            bx, by = a[0] + ux * (t + l / mm * 0.5) + px * off, a[1] + uy * (t + l / mm * 0.5) + py * off
            if t + l / mm * 0.5 < l - 0.1:
                cyl(c, bx, by, 0.2, Z, Z + 0.72, 6, STEEL_DARK, top=YELLOW)
                solid_rect(bx - 0.2, bx + 0.2, by - 0.2, by + 0.2)
    c.build("SOLID_CopsPrisonDockCurb_" + tag)
    # cargo in the corners, and a derrick
    g = MB()
    yn = yland + s * 2.0    # next to the land
    for (x, y, h) in ((x0 + 1.6, ysea - s * 2.0, 1.4), (x0 + 3.5, ysea - s * 1.6, 1.0), (x1 - 2.0, ysea - s * 2.0, 1.6)):
        box(g, x - 0.75, x + 0.75, y - 0.75, y + 0.75, Z, Z + h, WOOD[0], top=WOOD[2])
        box(g, x - 0.45, x + 0.45, y - 0.45, y + 0.45, Z + h, Z + h + 0.6, WOOD[2], top=WOOD[4], skip=("-z",)) if h > 1.3 else None
        solid_rect(x - 0.75, x + 0.75, y - 0.75, y + 0.75)
    for (x, y) in ((x1 - 1.2, yn), (x1 - 2.2, yn + s * 0.2), (x0 + 1.2, yn)):
        cyl(g, x, y, 0.42, Z, Z + 1.0, 8, ORANGE if x > cx else STEEL, top=STEEL_DARK)
        solid_rect(x - 0.4, x + 0.4, y - 0.4, y + 0.4)
    # the derrick: a mast at the corner, its jib out over the water
    mx, my = x1 - 2.2, ysea - s * 6.0
    cyl(g, mx, my, 0.3, Z, Z + 8.5, 6, STEEL)
    solid_rect(mx - 0.3, mx + 0.3, my - 0.3, my + 0.3)
    jx, jy = x1 + 6.0, my + s * 2.0
    g.face([(mx, my - 0.08, Z + 5.0), (mx, my + 0.08, Z + 5.0), (jx, jy + 0.08, Z + 8.0), (jx, jy - 0.08, Z + 8.0)], YELLOW, hint=UP)
    g.face([(mx, my - 0.08, Z + 4.9), (mx, my + 0.08, Z + 4.9), (jx, jy + 0.08, Z + 7.9), (jx, jy - 0.08, Z + 7.9)], STEEL_DARK, hint=DOWN)
    g.build("SOLID_CopsPrisonDockCargo_" + tag)
    # lamps
    lamps = MB()
    for fx in fxs:
        lx, ly = fx + 2.0, ye - s * 0.8
        box(lamps, lx - 0.06, lx + 0.06, ly - 0.06, ly + 0.06, Z, Z + 4.0, STEEL_DARK, skip=("-z",))
        box(lamps, lx - 0.2, lx + 0.2, ly - 0.2, ly + 0.2, Z + 4.0, Z + 4.35, LAMP, skip=())
    lamps.build("GLOW_CopsPrisonDockLamps_" + tag)
    mk("MK_LAMP_D%s" % tag, (cx, cy + 0.0, 4.6))
    # the routes' walkable area and solids
    LAND_RECTS.append((x0, x1, ya, yb))
    for fx in fxs:
        LAND_RECTS.append((fx - 2.5, fx + 2.5, min(ysea, ye), max(ysea, ye)))
    # moored boats beside the fingers
    return fxs, ye


def mb_face_edge(mb, a, b, z1, z0, col):
    mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, away=((a[0] + b[0]) / 2 + 0.0, (a[1] + b[1]) / 2 + 0.0, 99))


def fence(tag, x0, x1, y0, y1):
    """Invisible 12 m walls on the water, open toward the land: nobody flies off, no bot line crosses."""
    mb = MB()
    t = 0.25
    yl, ys = (y0, y1)
    ya, yb = min(yl, ys), max(yl, ys)
    box(mb, x0 - t, x0, ya, yb, -3.0, 12.0, STEEL, skip=())
    box(mb, x1, x1 + t, ya, yb, -3.0, 12.0, STEEL, skip=())
    far = ys
    fy0, fy1 = (far, far + t) if ys > yl else (far - t, far)
    box(mb, x0, x1, fy0, fy1, -3.0, 12.0, STEEL, skip=())
    mb.build("COL_CopsPrisonFence_" + tag)
    solid_rect(x0 - t, x0, ya, yb)
    solid_rect(x1, x1 + t, ya, yb)
    solid_rect(x0, x1, fy0, fy1)


def build_docks():
    fa, ye = build_wharf("A", *WHARF_A)
    fence("A", 8.0, 60.0, 69.5, 122.0)
    build_boat("MOV_CopsPrisonBoat_1", fa[0] + 5.2, 104.0, 9.0, 2.8, 1.0, WHITE, CONC_PALE, stripe=RED)
    build_boat("MOV_CopsPrisonBoat_2", fa[1] - 5.2, 106.0, 7.0, 2.2, 0.8, "24579a", CREAM, stripe=YELLOW)
    fb, ye = build_wharf("B", *WHARF_B)
    fence("B", -252.0, -206.0, -119.0, -165.0)
    build_boat("MOV_CopsPrisonBoat_3", fb[0] + 5.2, -151.0, 9.0, 2.8, 1.0, "264cb2", CREAM, stripe=WHITE)
    build_boat("MOV_CopsPrisonBoat_4", fb[1] - 5.2, -150.0, 8.0, 2.5, 0.9, WOOD[2], WOOD[0])
    fence("S", -60.0, -32.0, -73.0, -95.0)
    build_boat("MOV_CopsPrisonBoat_5", -36.0 - 1.0, -84.0, 7.0, 2.1, 0.8, WOOD[0], None)
    # the patrol boat, its bow along its route; MK_PATROL_BOW says which way that is
    px, py, ax, ay = PATROL
    b = MB()
    boat_mesh(b, 0, 0, -0.3, 13.0, 3.8, 1.4, "e6e6ea", CONC_PALE, CONC_PALE, stripe="264cb2")
    box(b, -0.5, 0.5, 1.5, 2.5, 2.6, 2.75, "ffa81f", skip=())
    b.build("MOV_CopsPrisonPatrol", loc=(px + ax, py, SEA_Z))
    mk("MK_PATROL_BOW", (px + ax, py - 10.0, SEA_Z))
    mk("MK_PATROL_C", (px, py, SEA_Z))
    mk("MK_PATROL_A", (px + ax, py, SEA_Z))
    mk("MK_PATROL_B", (px, py + ay, SEA_Z))
    # marker buoys on the corners of the fences, bobbing
    for k, (x, y) in enumerate(((8, 118), (60, 118), (-252, -162), (-206, -162), (-60, -92), (-32, -92))):
        m = MB()
        cyl(m, 0, 0, 0.5, -0.4, 0.5, 8, RED, r1=0.42, cap=False)
        cyl(m, 0, 0, 0.42, 0.5, 1.5, 6, WHITE, r1=0.08, cap=False)
        cyl(m, 0, 0, 0.08, 1.5, 2.0, 4, LAMP)
        m.build("MOV_CopsPrisonBuoy_%d" % k, loc=(x, y, SEA_Z))


# =====================================================================================================================
# The causeway
# =====================================================================================================================
def build_causeway():
    P = CAUSEWAY
    W = CAUSE_W
    Lp, Rp = L.offset_path(P, W), L.offset_path(P, -W)
    Lo, Ro = L.offset_path(P, W + 0.8), L.offset_path(P, -W - 0.8)
    deck, rail, col, deco = MB(), MB(), MB(), MB()
    Z = DECK_Z
    ZB = -0.7
    Hp = 0.62   # the parapet (solid)
    HI = 2.55   # the invisible top
    Hr = 1.15   # the pipe rail
    for i in range(len(P) - 1):
        length = math.hypot(P[i + 1][0] - P[i][0], P[i + 1][1] - P[i][1])
        n = max(1, int(length / 8.0))
        for k in range(n):
            t0, t1 = k / n, (k + 1) / n
            a, b = lerp2(Lp[i], Lp[i + 1], t0), lerp2(Lp[i], Lp[i + 1], t1)
            c, d = lerp2(Rp[i], Rp[i + 1], t1), lerp2(Rp[i], Rp[i + 1], t0)
            cc = ASPH if k % 2 == 0 else ASPH2
            deck.face([(a[0], a[1], Z), (b[0], b[1], Z), (c[0], c[1], Z), (d[0], d[1], Z)], cc, hint=UP)
            for pa, pb, qa, qb in ((a, b, lerp2(Lo[i], Lo[i + 1], t0), lerp2(Lo[i], Lo[i + 1], t1)),
                                   (d, c, lerp2(Ro[i], Ro[i + 1], t0), lerp2(Ro[i], Ro[i + 1], t1))):
                shade = CONC[k % 3]
                mid = ((pa[0] + qb[0]) / 2, (pa[1] + qb[1]) / 2, Hp / 2)
                # the parapet's inner face, top, outer face down to the deck's underside
                rail.face([(pa[0], pa[1], Z), (pb[0], pb[1], Z), (pb[0], pb[1], Hp), (pa[0], pa[1], Hp)], shade, away=(qa[0], qa[1], Hp / 2))
                rail.face([(pa[0], pa[1], Hp), (pb[0], pb[1], Hp), (qb[0], qb[1], Hp), (qa[0], qa[1], Hp)], CONC_PALE, hint=UP)
                rail.face([(qa[0], qa[1], ZB), (qb[0], qb[1], ZB), (qb[0], qb[1], Hp), (qa[0], qa[1], Hp)], STONE_DARK, away=(pa[0], pa[1], Hp / 2))
                col.face([(pa[0], pa[1], Hp), (pb[0], pb[1], Hp), (pb[0], pb[1], HI), (pa[0], pa[1], HI)], STEEL, away=(qa[0], qa[1], 1.5))
                col.face([(qa[0], qa[1], Hp), (qb[0], qb[1], Hp), (qb[0], qb[1], HI), (qa[0], qa[1], HI)], STEEL, away=(pa[0], pa[1], 1.5))
                col.face([(pa[0], pa[1], HI), (pb[0], pb[1], HI), (qb[0], qb[1], HI), (qa[0], qa[1], HI)], STEEL, hint=UP)
                solid_seg(pa, pb)
                # posts and the pipe rail on the parapet, the rail's posts every 2.5 m
                seg = math.hypot(pb[0] - pa[0], pb[1] - pa[1])
                ux, uy = (pb[0] - pa[0]) / seg, (pb[1] - pa[1]) / seg
                mx, my = (pa[0] + qa[0]) / 2, (pa[1] + qa[1]) / 2
                ang = math.atan2(uy, ux)
                pz = 0.006 * ((i + k) % 2)   # neighbouring lengths of pipe never share a plane at the bends
                for m in range(int(seg / 2.5)):
                    s = m * 2.5 + 0.6
                    S.obox(deco, mx + ux * s, my + uy * s, ang, 0.05, 0.05, Hp, Hr, STEEL_DARK, skip=("bottom",))
                S.obox(deco, mx + ux * seg / 2, my + uy * seg / 2, ang, seg / 2 - 0.03, 0.06, Hr + pz, Hr + 0.08 + pz, STEEL, skip=())
                S.obox(deco, mx + ux * seg / 2, my + uy * seg / 2, ang, seg / 2 - 0.03, 0.04, Hp + 0.26 + pz, Hp + 0.3 + pz, STEEL, skip=())
            # the underside
            e, f = lerp2(Lo[i], Lo[i + 1], t0), lerp2(Lo[i], Lo[i + 1], t1)
            g, h = lerp2(Ro[i], Ro[i + 1], t1), lerp2(Ro[i], Ro[i + 1], t0)
            deck.face([(e[0], e[1], ZB), (f[0], f[1], ZB), (g[0], g[1], ZB), (h[0], h[1], ZB)], STONE_DARK, hint=DOWN)
        # centre line (paint rung) and lamps
        ux, uy = (P[i + 1][0] - P[i][0]) / length, (P[i + 1][1] - P[i][1]) / length
        ang = math.atan2(uy, ux)
        for k in range(int(length / 8)):
            s = (k + 0.5) * length / max(1, int(length / 8))
            S.obox(deco, P[i][0] + ux * s, P[i][1] + uy * s, ang, 1.4, 0.1, Z + 0.015, Z + 0.015 + 1e-4, ASPH_LINE, skip=("bottom", "+x", "-x", "+y", "-y"))
    # stone piers under the deck, arches between
    for i in range(len(P) - 1):
        length = math.hypot(P[i + 1][0] - P[i][0], P[i + 1][1] - P[i][1])
        ux, uy = (P[i + 1][0] - P[i][0]) / length, (P[i + 1][1] - P[i][1]) / length
        ang = math.atan2(uy, ux)
        n = int(length / 12.0)
        for k in range(1, n + 1):
            s = k * length / (n + 1)
            x, y = P[i][0] + ux * s, P[i][1] + uy * s
            S.obox(deco, x, y, ang, 1.2, W + 0.5, SKIRT_Z, ZB - 0.02, STONE[k % 3], skip=("top", "bottom"))
            S.obox(deco, x, y, ang, 1.7, W + 1.1, SEA_Z - 0.1, SEA_Z + 0.5, STONE_DARK, skip=("bottom",))
    deck.build("ROAD_CopsPrisonCauseway")
    rail.build("SOLID_CopsPrisonCausewayRail")
    col.build("COL_CopsPrisonCausewayRail")
    deco.build("DECO_CopsPrisonCausewayDressing")
    for x0, x1, y0, y1 in ((-96.0, -88.9, -5.5, 5.5),):
        LAND_RECTS.append((x0, x1, y0, y1))

    # lamps on the parapets, glass in glow
    pole, glow = MB(), MB()
    lamps = [(-112.0, 5.0), (-148.0, 1.0), (-182.0, -4.0)]
    for k, (x, y) in enumerate(lamps):
        sgn = 1 if k % 2 == 0 else -1
        # the road's axis at this point is close to the x direction: the post stands on the parapet's middle
        ax = 6.05 * sgn
        i = 1 if x > -128 else (2 if x > -168 else 3)
        d = (P[i + 1][0] - P[i][0], P[i + 1][1] - P[i][1])
        l = math.hypot(*d)
        nx, ny = -d[1] / l, d[0] / l
        cx, cy = x + nx * ax, y + ny * ax
        box(pole, cx - 0.08, cx + 0.08, cy - 0.08, cy + 0.08, Hp, 6.2, STEEL_DARK, skip=("-z",))
        box(pole, cx - 0.04, cx + 0.04, cy - 1.0, cy + 1.0, 6.2, 6.3, STEEL_DARK, skip=())
        box(glow, cx - 0.22, cx + 0.22, cy - 1.3, cy - 0.7, 5.95, 6.15, LAMP, skip=())
        box(glow, cx - 0.22, cx + 0.22, cy + 0.7, cy + 1.3, 5.95, 6.15, LAMP, skip=())
        mk("MK_LAMP_C%d" % k, (cx, cy, 5.5))
    pole.build("DECO_CopsPrisonCausewayLamps")
    glow.build("GLOW_CopsPrisonCausewayLamps")

    # the portal at the island end: pylons in the water, a lintel over the road, the raised gate's teeth
    g = MB()
    px0, px1 = -100.5, -97.5
    for s in (-1, 1):
        ya, yb = sorted((s * 6.55, s * 9.5))
        box(g, px0, px1, ya, yb, SKIRT_Z, 8.4, STONE[1], top=STONE_PALE, skip=())
        box(g, px0 - 0.2, px1 + 0.2, ya - 0.2, yb + 0.2, 5.8, 6.3, STONE_DARK, skip=())
    box(g, px0 + 0.3, px1 - 0.3, -6.55, 6.55, 6.1, 8.0, STONE[0], top=STONE_PALE, skip=("+y", "-y"))
    for k in range(9):
        y = -5.4 + k * 1.35
        box(g, (px0 + px1) / 2 - 0.08, (px0 + px1) / 2 + 0.08, y - 0.08, y + 0.08, 5.3, 6.1, STEEL_DARK, skip=("+z",))
    # a warning band facing the mainland
    for k in range(8):
        y0, y1 = -6.0 + k * 1.5, -6.0 + (k + 1) * 1.5
        xx = px0 + 0.3 - 0.03
        g.face([(xx, y0, 6.7), (xx, y1, 6.7), (xx, y1, 7.4), (xx, y0, 7.4)], YELLOW if k % 2 == 0 else STEEL_DARK, hint=(-1, 0, 0))
    g.build("SOLID_CopsPrisonCausewayGate")


# =====================================================================================================================
# The mainland strip
# =====================================================================================================================
def build_mainland():
    mb = MB()
    Z = 0.0
    # the fuel stop
    box(mb, -258.0, -250.0, 36.0, 50.0, 0.0, 3.2, CREAM, top=ROOF)
    windows_y(mb, 38.0, 48.0, -250.0, 1, 0.8, 1.8, 3, col=LAMP)
    box(mb, -258.3, -249.7, 35.7, 50.3, 3.2, 3.6, RED, skip=())
    solid_rect(-258.0, -250.0, 36.0, 50.0)
    for y in (37.0, 49.0):
        box(mb, -245.5, -244.9, y - 0.3, y + 0.3, 0.0, 4.5, CONC_PALE, skip=("-z",))
        solid_rect(-245.5, -244.9, y - 0.3, y + 0.3)
    box(mb, -249.0, -240.5, 34.5, 51.5, 4.5, 5.0, WHITE, top=CONC_PALE, skip=())
    box(mb, -249.08, -240.42, 34.42, 51.58, 4.95, 5.3, RED, top=WHITE, skip=())
    for y in (41.0, 45.0):
        box(mb, -245.8, -244.6, y - 0.4, y + 0.4, 0.0, 0.2, CONC_DARK)
        box(mb, -245.5, -244.9, y - 0.3, y + 0.3, 0.2, 1.9, RED, top=WHITE, skip=("-z",))
        solid_rect(-245.8, -244.6, y - 0.4, y + 0.4)
    # fishermen's shacks on the cliff side, a net shed
    for (x0, x1, y0, y1, c) in ((-259.0, -247.0, 72.0, 84.0, WOOD[0]), (-259.0, -247.0, 90.0, 102.0, WOOD[2]), (-259.0, -244.0, -40.0, -24.0, WOOD[4]),
                                (-218.0, -210.0, 60.0, 72.0, WOOD[1]), (-259.0, -248.0, -86.0, -74.0, CONC[2])):
        box(mb, x0, x1, y0, y1, 0.0, 3.2, c, skip=("-z", "+z"))
        gable(mb, x0, x1, y0, y1, 3.2, 5.4, ROOF if c != WOOD[2] else "8a4a24", axis="x" if (x1 - x0) > (y1 - y0) else "y", gable_col=c)
        solid_rect(x0, x1, y0, y1)
        yc = (y0 + y1) / 2
        if x1 < -220:
            windows_y(mb, y0, y1, x1, 1, 1.1, 1.3, 2, col=(LAMP if int(y0) % 3 == 0 else GLASS), frame=WOOD_PALE)
    # the boat on its trailer (solid), crates, drums
    boat_mesh(mb, -214.0, -40.0, 0.7, 8.0, 2.6, 1.0, "24579a", WOOD[1], None, stripe=WHITE)
    box(mb, -216.0, -212.0, -44.5, -35.5, 0.0, 0.7, STEEL_DARK)
    solid_rect(-216.0, -212.0, -44.5, -35.5)
    for (x, y) in ((-214.0, -70.0), (-212.0, -70.5), (-214.5, -73.0), (-214.0, 28.0), (-212.5, 26.0)):
        box(mb, x - 0.9, x + 0.9, y - 0.9, y + 0.9, 0.0, 1.6, WOOD[(int(abs(x + y))) % 5], top=WOOD[3])
        solid_rect(x - 0.9, x + 0.9, y - 0.9, y + 0.9)
    # the truck
    bus(mb, -250.0, -56.0, hx=1.2, hy=3.6)
    # telegraph poles along the road's west side
    for y in range(-104, 112, 26):
        if 34 <= y <= 52:
            continue
        box(mb, -240.2, -240.0, y - 0.1, y + 0.1, 0.0, 7.0, WOOD_DARK, skip=("-z",))
        box(mb, -240.9, -239.3, y - 0.06, y + 0.06, 6.5, 6.62, WOOD_DARK, skip=())
        solid_rect(-240.2, -240.0, y - 0.1, y + 0.1)
    mb.build("SOLID_CopsPrisonMainland")
    # the cliff behind it (solid; pines on top)
    c = MB()
    rows = [(-262.0, 5.6), (-264.0, 9.0), (-270.0, 14.5), (-280.0, 22.0), (-296.0, 15.0)]
    ys = list(range(-148, 149, 12))
    h = lambda x, y, base: base + 1.8 * math.sin(y * 0.09 + x * 0.04) + 1.2 * math.sin(y * 0.23 + 1.0)
    for j in range(len(ys) - 1):
        y0, y1 = ys[j], ys[j + 1]
        for r in range(len(rows) - 1):
            x0, b0 = rows[r]
            x1, b1 = rows[r + 1]
            cc = ROCK[(j + r) % 4]
            c.face([(x0, y0, h(x0, y0, b0)), (x0, y1, h(x0, y1, b0)), (x1, y1, h(x1, y1, b1)), (x1, y0, h(x1, y0, b1))], cc, hint=UP)
        x0, b0 = rows[0]
        c.face([(x0, y0, SKIRT_Z), (x0, y1, SKIRT_Z), (x0, y1, h(x0, y1, b0)), (x0, y0, h(x0, y0, b0))], ROCK[j % 3], hint=(1, 0, 0))
    c.build("SOLID_CopsPrisonCliff")
    solid_seg((-262.0, -148.0), (-262.0, 148.0))
    p = MB()
    for k in range(34):
        x, y = rnd.uniform(-292, -266), rnd.uniform(-140, 140)
        tall = rnd.uniform(5.5, 9.0)
        z = 0.0
        # height of the cliff under it: linear in the rows
        for r in range(len(rows) - 1):
            x0, b0 = rows[r]
            x1, b1 = rows[r + 1]
            if x1 <= x <= x0:
                t = (x0 - x) / (x0 - x1)
                z = h(x, y, b0 + (b1 - b0) * t)
                break
        cyl(p, x, y, 0.28, z - 0.3, z + 1.8, 5, WOOD_DARK, cap=False)
        cyl(p, x, y, 1.9, z + 1.6, z + tall * 0.6, 6, HEDGE[k % 4], r1=0.9, cap=False)
        cyl(p, x, y, 1.3, z + tall * 0.55, z + tall, 6, HEDGE[(k + 1) % 4], r1=0.05, cap=False)
    p.build("DECO_CopsPrisonPines")
    LAND_RECTS.append((-205.5, -196.0, -5.5, 5.5))


def build_shell():
    mb = MB()
    x0, x1, y0, y1 = -296.0, 128.0, -172.0, 172.0
    t = 1.0
    box(mb, x0 - t, x0, y0, y1, -3.0, 30.0, STEEL, skip=())
    box(mb, x1, x1 + t, y0, y1, -3.0, 30.0, STEEL, skip=())
    box(mb, x0, x1, y0 - t, y0, -3.0, 30.0, STEEL, skip=())
    box(mb, x0, x1, y1, y1 + t, -3.0, 30.0, STEEL, skip=())
    box(mb, x0, x1, y0, y1, 30.0, 31.0, STEEL, skip=("+x", "-x", "+y", "-y"))
    mb.build("COL_CopsPrisonShell")


def build_gulls():
    for i, (x, y, z, n, radius, s) in enumerate(((10.0, 10.0, 22.0, 5, 16.0, 1.3), (-150.0, 8.0, 12.0, 4, 11.0, 1.2), (40.0, 95.0, 13.0, 3, 8.0, 1.1))):
        mb = MB()
        for k in range(n):
            a = 2 * math.pi * k / n + rnd.uniform(-0.3, 0.3)
            rr = radius * rnd.uniform(0.75, 1.1)
            gx, gy, gz = rr * math.cos(a), rr * math.sin(a), rnd.uniform(-1.5, 1.5) + 0.04 * k
            h = a + math.pi / 2
            ca, sa = math.cos(h), math.sin(h)
            P = lambda u, v, w: (gx + (ca * u - sa * v) * s, gy + (sa * u + ca * v) * s, gz + w * s)
            S.obox(mb, gx, gy, h, 0.42 * s, 0.09 * s, gz - 0.08 * s, gz + 0.08 * s, "e6e6ea")
            for sg in (1, -1):
                for dz, hz in ((0.0, 1), (-0.025, -1)):
                    d = lambda p: (p[0], p[1], p[2] + dz * s)
                    mb.face([d(P(0.18, sg * 0.1, 0)), d(P(0.1, sg * 0.75, 0.2)), d(P(-0.22, sg * 0.75, 0.2)), d(P(-0.2, sg * 0.1, 0))], "e6e6ea", hint=(0, 0, hz))
                    mb.face([d(P(0.1, sg * 0.75, 0.2)), d(P(-0.38, sg * 1.35, 0.08)), d(P(-0.22, sg * 0.75, 0.2))], "29292e", hint=(0, 0, hz))
        mb.build("MOV_CopsPrisonGulls_%d" % i, loc=(x, y, z))


def build_horn_lamp():
    g = MB()
    box(g, 84.75, 85.25, -15.25, -14.75, 4.0, 4.5, RED, skip=())
    g.build("MOV_CopsPrisonHornLamp")
    mk("MK_FOGHORN", (86.0, -15.0, 4.2))


def markers():
    dir_of = lambda dx, dy: face_dir_deg(dx, dy)
    for i, (x, y) in enumerate(COP_SPAWNS, 1):
        mk("MK_SPAWN_COP_%02d" % i, (x, y, 0.05), dir_of(0, -1))
    for i, (x, y) in enumerate(ROBBER_SPAWNS, 1):
        mk("MK_SPAWN_ROBBER_%02d" % i, (x, y, 0.05), dir_of(0, 1))
    for i, (x, y) in enumerate(LOOT, 1):
        mk("MK_LOOT_%02d" % i, (x, y, 0.05))
    for i, (x, y, dx, dy) in enumerate(RESPAWNS, 1):
        mk("MK_RESPAWN_%02d" % i, (x, y, 0.05), dir_of(dx, dy))
    mk("MK_HIDEOUT", (HIDEOUT[0], HIDEOUT[1], 0.05))
    for name, x, y, r in ESCAPES:
        mk(name, (x, y, 0.05))
    mk("MK_MAP_CENTER", (-70.0, 0.0, 0.0))


# =====================================================================================================================
# The route check: bots drive straight wherever a car-wide sweep is clear (BotNavGraph); water has no collider.
# =====================================================================================================================
def seg_dist(a, b, c, d):
    def cross(p, q, r):
        return (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0])
    d1, d2, d3, d4 = cross(c, d, a), cross(c, d, b), cross(a, b, c), cross(a, b, d)
    if ((d1 > 0) != (d2 > 0)) and ((d3 > 0) != (d4 > 0)):
        return 0.0
    def pd(p, u, v):
        dx, dy = v[0] - u[0], v[1] - u[1]
        l2 = dx * dx + dy * dy
        t = 0.0 if l2 < 1e-12 else max(0.0, min(1.0, ((p[0] - u[0]) * dx + (p[1] - u[1]) * dy) / l2))
        return math.hypot(p[0] - u[0] - t * dx, p[1] - u[1] - t * dy)
    return min(pd(a, c, d), pd(b, c, d), pd(c, a, b), pd(d, a, b))


def clear(a, b):
    mnx, mxx = min(a[0], b[0]) - 1.2, max(a[0], b[0]) + 1.2
    mny, mxy = min(a[1], b[1]) - 1.2, max(a[1], b[1]) + 1.2
    for s in SOLIDS:
        if max(s[0], s[2]) < mnx or min(s[0], s[2]) > mxx or max(s[1], s[3]) < mny or min(s[1], s[3]) > mxy:
            continue
        if seg_dist(a, b, (s[0], s[1]), (s[2], s[3])) < 1.1:
            return False
    return True


def on_land(x, y):
    if inside(ISLAND, x, y) or inside(STRIP, x, y):
        return True
    for r in LAND_RECTS:
        if r[0] <= x <= r[1] and r[2] <= y <= r[3]:
            return True
    for i in range(len(CAUSEWAY) - 1):
        if seg_dist((x, y), (x, y), CAUSEWAY[i], CAUSEWAY[i + 1]) <= CAUSE_W:
            return True
    return SLIP[0] <= x <= SLIP[1] and SLIP[2] <= y <= -74.0


def wet(a, b):
    l = math.hypot(b[0] - a[0], b[1] - a[1])
    n = max(1, int(l / 1.0))
    for i in range(n + 1):
        t = i / n
        if not on_land(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t):
            return True
    return False


def route_check():
    nodes = {}
    for i, (x, y, dx, dy) in enumerate(RESPAWNS):
        nodes["R%02d" % (i + 1)] = (x, y)
    for i, p in enumerate(LOOT):
        nodes["L%02d" % (i + 1)] = p
    for i, p in enumerate(COP_SPAWNS):
        nodes["C%02d" % (i + 1)] = p
    for i, p in enumerate(ROBBER_SPAWNS):
        nodes["B%02d" % (i + 1)] = p
    nodes["HIDE"] = HIDEOUT[:2]
    for name, x, y, r in ESCAPES:
        nodes[name] = (x, y)
    names = list(nodes)
    links = {n: [] for n in names}
    wet_links = []
    for i, a in enumerate(names):
        for b in names[i + 1:]:
            if not clear(nodes[a], nodes[b]):
                continue
            if wet(nodes[a], nodes[b]):
                wet_links.append((a, b))
            if math.hypot(nodes[a][0] - nodes[b][0], nodes[a][1] - nodes[b][1]) <= 75.0:
                links[a].append(b)
                links[b].append(a)
    comp, stack = {names[0]}, [names[0]]
    while stack:
        for m in links[stack.pop()]:
            if m not in comp:
                comp.add(m)
                stack.append(m)
    inside_solid = []
    for n, p in nodes.items():
        best = min(seg_dist(p, p, (s[0], s[1]), (s[2], s[3])) for s in SOLIDS)
        if best < 2.2:
            inside_solid.append((n, round(best, 2)))
    off_land = [n for n, p in nodes.items() if not on_land(*p)]
    # random drives from anywhere on land to every node: does any straight, clear one cross water?
    R = random.Random(5)
    wet_drives = []
    tries = 0
    while tries < 1500:
        x, y = R.uniform(-262, 94), R.uniform(-122, 112)
        if not on_land(x, y):
            continue
        tries += 1
        n = names[tries % len(names)]
        if clear((x, y), nodes[n]) and wet((x, y), nodes[n]):
            wet_drives.append((round(x), round(y), n))
    return {
        "nodes": len(names), "unreached": [n for n in names if n not in comp], "isolated": [n for n in names if not links[n]],
        "wet_links": wet_links[:20], "wet_links_count": len(wet_links), "near_solid": inside_solid, "off_land": off_land,
        "wet_drives": wet_drives[:20], "wet_drives_count": len(wet_drives), "solids": len(SOLIDS),
    }


def check_convex(P):
    Q = ccw(P)
    return all((Q[(i + 1) % len(Q)][0] - Q[i][0]) * (Q[(i + 2) % len(Q)][1] - Q[(i + 1) % len(Q)][1])
               - (Q[(i + 1) % len(Q)][1] - Q[i][1]) * (Q[(i + 2) % len(Q)][0] - Q[(i + 1) % len(Q)][0]) > 0 for i in range(len(Q)))


def main():
    assert check_convex(ISLAND) and check_convex(STRIP)
    build_land("ROAD_CopsPrisonIsland", ISLAND)
    build_land("ROAD_CopsPrisonStrip", STRIP)
    build_seawall("Island", ISLAND, SEA_GAPS["island"])
    build_seawall("Strip", STRIP, SEA_GAPS["strip"], skip_edge=lambda a, b: abs(a[0] + 262) < 1e-6 and abs(b[0] + 262) < 1e-6)
    build_riprap()
    build_sea()
    build_foam()
    build_roads()
    build_walls()
    towers = [(WALL_X - 1.0, WALL_Y - 1.0), (-(WALL_X - 1.0), WALL_Y - 1.0), (-(WALL_X - 1.0), -(WALL_Y - 1.0)), (WALL_X - 1.0, -(WALL_Y - 1.0))]
    for i, (x, y) in enumerate(towers, 1):
        build_tower(i, x, y)
    build_block("SOLID_CopsPrisonBlock_A", -34.0, -12.0, 0.0, 14.0, "5f7a6b")
    build_block("SOLID_CopsPrisonBlock_B", 12.0, 34.0, 0.0, 14.0, "6e2330")
    build_guard_post()
    build_yard_props()
    build_warden()
    build_water_tower()
    build_workshop()
    build_outbuildings()
    build_boathouse()
    build_docks()
    build_causeway()
    build_mainland()
    build_shell()
    build_gulls()
    build_horn_lamp()
    markers()

    INFO["routes"] = route_check()
    new = L.finish(OUT_BLEND)
    per, total = L.stats()
    INFO["new_palette_cells"] = new
    INFO["tris"] = total
    INFO["per_object"] = per
    bad = [o.name for o in bpy.data.objects if o.type == "MESH" and any(p.area < 1e-7 for p in o.data.polygons)]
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
    print("BUILD_INFO tris=%d new=%s" % (total, new))
    print("ROUTES", json.dumps(INFO["routes"]))
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))


main()
