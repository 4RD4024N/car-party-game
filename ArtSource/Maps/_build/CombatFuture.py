# SAVAS YARISI map 4: "Gelecek Sehri" (Map_Combat_Future) - a clean white and teal future city on a bright day.
# Whole-scene track model in the race tracks' prefix convention (ROAD_/SOLID_/COL_/DECO_/MOV_/MK_).
# Layout (Blender x east, y north, z up), a figure-8 of about 5.4 km round the bypass, laid as corners (CORNERS: x, y,
# radius) joined by straights and turned on fillet arcs, so it stays tangent-smooth; no straight over 440 m, no
# centre-line radius under 32 m. Driven in this order from the start:
#   START STRAIGHT (+x, y -300, the grid behind the line) -> the S-BENDS between the south towers (r 90, 60, 60, 70:
#   left, right, left, left) -> a right-hand r 130 onto the climb (heading 30 degrees) over the crossing at (0,0), z 12.4
#   -> the ELEVATED RING (240 degrees, radius 160, z 20) round the park and its spire -> the descent under the crossing
#   (heading 150 degrees, flat 25 m before it) -> a right-hander (r 70) and a kinked right (r 45) north into DOWNTOWN ->
#   the downtown CHICANE (four r 32 flicks round a block) -> the HAIRPIN (two r 40 lefts) -> two long SWEEPERS back west
#   (r 140 left, r 160 right) -> a left (r 70) and a right (r 60) down onto the tube line heading west -> THE SPLIT ->
#   the far west SWEEPER (left in three: r 90, 110, 70) -> start straight.
# The split (x -320 to -760): straight on through the GLASS TUBE (14 m diameter full tube, x -420 to -660, square-to-round
# mouths 30 m long either end; a StuntSurface in Unity so a fast car rides the wall; a magnetic pull, no boxes, nowhere
# to dodge) or round it on the 16 m wide GARDEN ROAD under pergolas (longer; the bots' line and so the pickup rows).
# Maglev trains circle the west infield (x -792 to -188) on a viaduct, behind a glass gallery alongside the tube.
# Gates (gate_plan): one 100 m either side of each pass of the crossing (none nearer; each leg holds one pass), one 40 m
# before the fork and after the rejoin (none on either way between), the rest spread about 240 m apart; checks() writes
# gate gaps, gate-to-crossing distances, the radii and road gaps into the report and prints TRACK PROBLEMS if one is off.
# Road 16 m (tube floor arc 15.6 m). Rails 1.5 m + invisible walls to 6.5 m (layer Ignore Raycast, set in the builder).
# The land has no collider: anything that ever got out falls to MK_FALL_Y (10 m under the lowest road) and the race puts
# it back at its last gate; a KillVolume sits below that.
# Usage: blender -b --factory-startup --python CombatFuture.py
# Out: Assets/_Game/Art/Arenas/CombatFuture.fbx, ArtSource/Tracks/CombatFuture.path.json,
#      ArtSource/Maps/CombatFuture.blend, ArtSource/Maps/_build/CombatFuture_report.json
import sys, os, math, json, random
import numpy as np
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "CombatFuture.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "CombatFuture.blend")
OUT_REPORT = os.path.join(HERE, "CombatFuture_report.json")
OUT_PATH = os.path.join(BASE, "ArtSource", "Tracks", "CombatFuture.path.json")

# ---- palette: the nearest cell there is (never a new one)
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
random.seed(4242)
INFO = {"objects": {}}

# ---- numbers
STEP = 8.0
HW = 8.0                # road half width (the rail's inner face)
ROAD_O = 8.2            # the road surface runs on under the rail
RAIL_O = 8.6            # the rail's outer face
RING_R, RING_C = 160.0, (320.0, 0.0)
RING_Z = 20.0
CLIMB_L = 660.0         # the climb's ramp, ending where the ring starts: about 12.4 m up over the crossing
DESC_FLAT = 25.0        # the descent is down this far before the crossing
NY = 140.0              # the tube line's y
FORK0, FORK1 = -320.0, -760.0
BOW, BOW_L = 70.0, 150.0
MA0, MA1 = -390.0, -420.0   # east mouth: starts (square), ends (round)
MB1, MB0 = -660.0, -690.0   # west mouth: starts (round), ends (square)
TR = 7.0                # tube radius
TN = 48                 # tube sides
TA = 3.75               # half a side, degrees (a flat side at the very bottom)
TZC = TR * math.cos(math.radians(TA))
TROAD = 63.75           # the opaque road reaches this angle either side of the bottom
WALL_TOP = 6.5
LOW = -0.35             # the plaza
SPX0, SPX1 = -680.0, -300.0   # the maglev's straights
SPY = 112.0
SPZ = 6.0
START = (-780.0, -300.0)      # the start line, on the straight out of the far west sweeper

# The plan: corners (x, y, centre-line radius) in driving order from the rejoin round to the fork, each turned with a
# fillet arc; the first and last are the straight's ends on the tube line. The ring's 240 degrees are two 120 degree
# fillets about the same centre; the crossing legs run through (0, 0) at 30 and 150 degrees.
_C30, _S30 = math.cos(math.radians(30.0)), math.sin(math.radians(30.0))
RV1 = (RING_C[0] + 2.0 * RING_R * math.cos(math.radians(60.0)), 2.0 * RING_R * math.sin(math.radians(60.0)))
RV2 = (RV1[0], -RV1[1])
CORNERS = [
    (FORK1, NY, 0.0),
    (-900.0, NY, 90.0),          # far west: a long left sweeper in three radii
    (-1040.0, 0.0, 110.0),
    (-1010.0, -300.0, 70.0),
    (-680.0, -300.0, 90.0),      # the start straight, then the S-bends between the south towers
    (-560.0, -190.0, 60.0),
    (-430.0, -390.0, 60.0),
    (-260.0, -330.0, 70.0),
    (-210.0 * _C30, -210.0 * _S30, 130.0),   # onto the climb, over the crossing
    (RV1[0], RV1[1], RING_R),    # the elevated ring
    (RV2[0], RV2[1], RING_R),
    (-130.0 * _C30, 130.0 * _S30, 70.0),     # down under the crossing, then north into downtown
    (-70.0, 320.0, 45.0),
    (50.0, 320.0, 32.0),         # the downtown chicane
    (100.0, 352.0, 32.0),
    (170.0, 352.0, 32.0),
    (220.0, 320.0, 32.0),
    (370.0, 320.0, 40.0),        # the hairpin
    (370.0, 420.0, 40.0),
    (200.0, 460.0, 140.0),       # sweepers back west
    (-20.0, 410.0, 160.0),
    (-205.0, 445.0, 70.0),
    (-200.0, NY, 60.0),          # and down onto the tube line
    (FORK0, NY, 0.0),
]
IC_CLIMB, IC_R1, IC_R2 = 8, 9, 10


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


def build(mb, name, loc=(0, 0, 0)):
    ob = mb.build(name, loc)
    INFO["objects"][name] = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    return ob


# ---- plan helpers
def line(a, b, end=False):
    n = max(1, int(round(math.hypot(b[0] - a[0], b[1] - a[1]) / STEP)))
    return [(a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n) for k in range(n + (1 if end else 0))]


def arc(c, r, a0, a1, end=False):
    n = max(1, int(round(abs(math.radians(a1 - a0)) * r / STEP)))
    return [(c[0] + r * math.cos(math.radians(a0 + (a1 - a0) * k / n)), c[1] + r * math.sin(math.radians(a0 + (a1 - a0) * k / n)))
            for k in range(n + (1 if end else 0))]


def fillet_plan(corners):
    """The centre line through the corners, each turned on its radius: points from the first corner up to (not on) the last,
    the sample range of every corner's arc, and per corner its turn (degrees), radius and the straight before it."""
    V = [np.array(c[:2], float) for c in corners]
    n = len(V)
    tin, tout, cen, turn, tl = list(V), list(V), [None] * n, [0.0] * n, [0.0] * n
    for i in range(1, n - 1):
        d0 = (V[i] - V[i - 1]) / np.linalg.norm(V[i] - V[i - 1])
        d1 = (V[i + 1] - V[i]) / np.linalg.norm(V[i + 1] - V[i])
        th = math.atan2(d0[0] * d1[1] - d0[1] * d1[0], float(d0 @ d1))
        r = corners[i][2]
        tl[i] = r * math.tan(abs(th) / 2.0)
        tin[i], tout[i] = V[i] - d0 * tl[i], V[i] + d1 * tl[i]
        cen[i] = tin[i] + np.array((-d0[1], d0[0])) * r * (1.0 if th > 0 else -1.0)
        turn[i] = th
    pts, arcs, table = [], {}, []
    for i in range(n - 1):
        a, b = tout[i], tin[i + 1]
        L = float(np.linalg.norm(V[i + 1] - V[i])) - tl[i] - tl[i + 1]
        if L < -0.01:
            raise RuntimeError("corners %d and %d overlap (%.1f m)" % (i, i + 1, L))
        k = int(round(L / STEP)) if L > 0.5 else 0
        for m in range(k):
            pts.append(tuple(a + (b - a) * m / k))
        if i + 1 < n - 1:
            c, r, th = cen[i + 1], corners[i + 1][2], turn[i + 1]
            a0 = math.atan2(tin[i + 1][1] - c[1], tin[i + 1][0] - c[0])
            k = max(2, int(round(abs(th) * r / STEP)))
            i0 = len(pts)
            for m in range(k):
                pts.append((c[0] + r * math.cos(a0 + th * m / k), c[1] + r * math.sin(a0 + th * m / k)))
            arcs[i + 1] = (i0, len(pts))
            table.append({"corner": i + 1, "turn": round(math.degrees(th), 1), "r": r, "straight_before": round(L, 1)})
        else:
            table.append({"straight_to_fork": round(L, 1)})
    return pts, arcs, table


def bow_y(x):
    return NY + BOW * smooth((FORK0 - x) / BOW_L) * smooth((x - FORK1) / BOW_L)


class Strip:
    def __init__(self, pts):
        self.P = np.array(pts, float)
        self.n = len(pts)
        T = np.zeros_like(self.P)
        T[1:-1] = self.P[2:] - self.P[:-2]
        T[0] = self.P[1] - self.P[0]
        T[-1] = self.P[-1] - self.P[-2]
        T /= np.maximum(np.hypot(*T.T)[:, None], 1e-9)
        self.T = T
        self.NL = np.stack((-T[:, 1], T[:, 0]), axis=1)  # left of travel
        seg = np.hypot(*(self.P[1:] - self.P[:-1]).T)
        self.S = np.concatenate(([0.0], np.cumsum(seg)))
        self.Z = np.zeros(self.n)

    def at(self, i, o, dz=0.0):
        p = self.P[i] + self.NL[i] * o
        return (float(p[0]), float(p[1]), float(self.Z[i] + dz))

    def nearest(self, x, y):
        return int(np.argmin(np.hypot(self.P[:, 0] - x, self.P[:, 1] - y)))


def bend_nose(east):
    """Where the garden road's inner edge leaves the main road's edge: the edge point's x, and the centre line's x there."""
    xs = np.arange(FORK0, -535.0, -0.25) if east else np.arange(FORK1, -535.0, 0.25)
    for x in xs:
        d = 0.5
        dy = (bow_y(x - d) - bow_y(x + d)) / (2.0 * d)   # y gained per metre driven west
        l = math.hypot(1.0, dy)
        # tangent (-1, dy) / l, left of it (-dy, -1) / l
        ey = bow_y(x) - HW / l
        if ey >= NY + HW:
            return float(x - dy / l * HW), float(x)
    raise RuntimeError("no nose")


NOSE_A, NOSE_A_B = bend_nose(True)
NOSE_B, NOSE_B_B = bend_nose(False)

# M: the road outside the fork, from the tube's west mouth on round to its east mouth, an open strip.
pieces = []
pieces += line((MB0, NY), (NOSE_B, NY))
pieces += line((NOSE_B, NY), (FORK1, NY))
i_fork1 = len(pieces)
_loop, _arcs, CORNER_TABLE = fillet_plan(CORNERS)
pieces += _loop
i_fork0 = len(pieces)
pieces += line((FORK0, NY), (NOSE_A, NY))
pieces += line((NOSE_A, NY), (MA0, NY), end=True)
M = Strip(pieces)
i_t1 = i_fork1 + _arcs[IC_R1][0]               # the ring starts (angle 120)
i_desc = i_fork1 + sum(_arcs[IC_R2]) // 2      # angle -60: the descent starts
i_t2 = i_fork1 + _arcs[IC_R2][1]               # the ring ends (angle -120)
_leg = 2.0 * RING_R * math.sin(math.radians(60.0))   # each crossing leg's straight from the ring to (0, 0)
S_X1 = M.S[i_t1] - _leg                        # over the crossing
S_X2 = M.S[i_t2] + _leg                        # under it
sc0, sc1 = M.S[i_t1] - CLIMB_L, M.S[i_t1]
sd0, sd1 = M.S[i_desc], S_X2 - DESC_FLAT
M.Z = np.array([round(0.0 if s < sc0 else RING_Z * smooth((s - sc0) / (sc1 - sc0)) if s < sc1 else
                      (RING_Z if s < sd0 else RING_Z * (1.0 - smooth((s - sd0) / (sd1 - sd0)))), 4) for s in M.S])

# B: the garden road, flat like the road it leaves.
xs = [FORK0]
while xs[-1] > FORK1 + 1e-6:
    d = 0.5
    dy = (bow_y(xs[-1] - d) - bow_y(xs[-1] + d)) / (2.0 * d)
    xs.append(max(FORK1, xs[-1] - STEP / math.hypot(1.0, dy)))
B = Strip([(x, bow_y(x)) for x in xs])
# It leaves and rejoins along the main road: its ends square across, so its rails butt onto the main road's.
for _i in (0, -1):
    B.T[_i] = (-1.0, 0.0)
    B.NL[_i] = (0.0, -1.0)

# The route the bots drive and the rows sit on: M past the fork, the garden road, back on M (closed).
route, route_z = [], []
for i in range(i_fork1, i_fork0):
    route.append(tuple(M.P[i]))
    route_z.append(float(M.Z[i]))
for i in range(B.n - 1):
    route.append(tuple(B.P[i]))
    route_z.append(0.0)
RT = Strip(route)
RT.Z = np.array(route_z)
RT_LAP = float(RT.S[-1] + np.hypot(*(RT.P[0] - RT.P[-1])))

# Everything a tree or a tower must stay off.
_tube = np.array([(x, NY) for x in np.arange(MA0, MB0, -STEP)])
_all = np.concatenate((M.P, B.P, _tube))


def road_clear(x, y):
    return float(np.min(np.hypot(_all[:, 0] - x, _all[:, 1] - y)))


# ---- the maglev's line
sp = []
sp += line((SPX0, -SPY), (SPX1, -SPY))
sp += arc((SPX1, 0.0), SPY, -90.0, 90.0)
sp += line((SPX1, SPY), (SPX0, SPY))
sp += arc((SPX0, 0.0), SPY, 90.0, 270.0)
SP = np.array(sp)


def rail_clear(x, y):
    return float(np.min(np.hypot(SP[:, 0] - x, SP[:, 1] - y)))


# ---- colours
ASPH, ASPH2 = "3d3d45", "33333b"
WHITE, WHITE2, WHITE3 = "f2f2f7", "e6e6eb", "ededeb"
TEAL, TEAL2, TEAL3 = "58a6b8", "4aa58e", "3380bf"
SKYG, SKYG2 = "8cbfe6", "bff3ff"
NEON = "22e6ff"
GRASS, GRASS2, GRASS3 = "6ead4d", "579940", "8fc35a"
LEAF = ("4f8f45", "5c9e4d", "6fae59", "78b35e")
METAL = "9aa0a8"
WINDOW = "3b4f60"


def q(mb, a, b, c, d, col, hint=None, away=None):
    return mb.face([a, b, c, d], col, hint=hint, away=away)


def bx(mb, x0, x1, y0, y1, z0, z1, col, top=None, skip=()):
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


def cyl(mb, cx, cy, sects, sides, col_fn, cap=None, rot=0.0, ex=1.0, ey=1.0):
    """A loft of rings (z, r) round (cx, cy); no bottom. col_fn(k) for the k-th band."""
    rings_ = []
    for z, r in sects:
        rings_.append([(cx + r * ex * math.cos(rot + 2 * math.pi * i / sides), cy + r * ey * math.sin(rot + 2 * math.pi * i / sides), z) for i in range(sides)])
    for k in range(len(rings_) - 1):
        z0, z1 = sects[k][0], sects[k + 1][0]
        for i in range(sides):
            j = (i + 1) % sides
            mb.face([rings_[k][i], rings_[k][j], rings_[k + 1][j], rings_[k + 1][i]], col_fn(k), away=(cx, cy, (z0 + z1) / 2))
    if cap and sects[-1][1] > 1e-6:
        mb.face(rings_[-1], cap, hint=(0, 0, 1))


# ================================================================ the road
PAINT = 0.02


def road():
    k = 0
    i = 0
    while i < M.n - 1:
        mb = MB()
        j = min(i + 6, M.n - 1)
        for a in range(i, j):
            col = ASPH if (a // 3) % 2 == 0 else ASPH2
            q(mb, M.at(a, ROAD_O), M.at(a, -ROAD_O), M.at(a + 1, -ROAD_O), M.at(a + 1, ROAD_O), col, hint=(0, 0, 1))
        build(mb, "ROAD_CombatFutureRoad_%03d" % k)
        k += 1
        i = j


def clip_above(poly, y):
    out = []
    for n in range(len(poly)):
        p, r = poly[n], poly[(n + 1) % len(poly)]
        ip, ir = p[1] >= y, r[1] >= y
        if ip:
            out.append(p)
        if ip != ir:
            t = (y - p[1]) / (r[1] - p[1])
            out.append((p[0] + (r[0] - p[0]) * t, y, p[2] + (r[2] - p[2]) * t))
    return out


def garden_road():
    """Cut along the main road's edge, so no two road surfaces ever overlap."""
    edge = NY + ROAD_O
    k = 0
    i = 0
    while i < B.n - 1:
        mb = MB()
        j = min(i + 6, B.n - 1)
        for a in range(i, j):
            poly = clip_above([B.at(a, ROAD_O), B.at(a, -ROAD_O), B.at(a + 1, -ROAD_O), B.at(a + 1, ROAD_O)], edge)
            if len(poly) >= 3:
                mb.face(poly, "55555b", hint=(0, 0, 1))
        build(mb, "ROAD_CombatFutureGardenRoad_%03d" % k)
        k += 1
        i = j


def rail_run(S, i0, i1, side, mbr, mbw, mbg, mbn):
    """The rail on one side of samples i0..i1: face, neon strip, top, fascia, handrail and posts; glass over it; the
    invisible wall behind its face."""
    s = side
    for a in range(i0, i1):
        b = a + 1

        def Ia(o, dz, a=a):
            return S.at(a, s * o, dz)

        def Ib(o, dz, b=b):
            return S.at(b, s * o, dz)

        out = (float(S.NL[a][0] * s), float(S.NL[a][1] * s), 0.0)
        inn = (-out[0], -out[1], 0.0)
        q(mbr, Ia(HW, -0.25), Ib(HW, -0.25), Ib(HW, 0.72), Ia(HW, 0.72), WHITE, hint=inn)
        q(mbr, Ia(HW, 0.72), Ib(HW, 0.72), Ib(HW + 0.12, 0.82), Ia(HW + 0.12, 0.82), WHITE2, hint=(inn[0], inn[1], 0.7))
        q(mbr, Ia(HW + 0.12, 0.82), Ib(HW + 0.12, 0.82), Ib(RAIL_O, 0.82), Ia(RAIL_O, 0.82), WHITE2, hint=(0, 0, 1))
        # the fascia, down to the deck's underside
        q(mbr, Ia(RAIL_O, 0.82), Ib(RAIL_O, 0.82), Ib(RAIL_O, 0.1), Ia(RAIL_O, 0.1), WHITE, hint=out)
        q(mbr, Ia(RAIL_O, 0.1), Ib(RAIL_O, 0.1), Ib(RAIL_O, -0.5), Ia(RAIL_O, -0.5), TEAL, hint=out)
        q(mbr, Ia(RAIL_O, -0.5), Ib(RAIL_O, -0.5), Ib(RAIL_O, -1.2), Ia(RAIL_O, -1.2), WHITE, hint=out)
        # handrail
        q(mbr, Ia(8.24, 1.5), Ib(8.24, 1.5), Ib(8.36, 1.5), Ia(8.36, 1.5), METAL, hint=(0, 0, 1))
        q(mbr, Ia(8.24, 1.42), Ib(8.24, 1.42), Ib(8.24, 1.5), Ia(8.24, 1.5), METAL, hint=inn)
        q(mbr, Ia(8.36, 1.42), Ib(8.36, 1.42), Ib(8.36, 1.5), Ia(8.36, 1.5), METAL, hint=out)
        q(mbg, Ia(8.3, 0.82), Ib(8.3, 0.82), Ib(8.3, 1.42), Ia(8.3, 1.42), SKYG, hint=out)
        q(mbn, Ia(HW - 0.012, 0.42), Ib(HW - 0.012, 0.42), Ib(HW - 0.012, 0.56), Ia(HW - 0.012, 0.56), NEON, hint=inn)
        # the invisible wall, 15 cm thick just behind the rail's face
        q(mbw, Ia(8.05, 0.3), Ib(8.05, 0.3), Ib(8.05, WALL_TOP), Ia(8.05, WALL_TOP), WHITE, hint=inn)
        q(mbw, Ia(8.2, 0.3), Ib(8.2, 0.3), Ib(8.2, WALL_TOP), Ia(8.2, WALL_TOP), WHITE, hint=out)
        q(mbw, Ia(8.05, WALL_TOP), Ib(8.05, WALL_TOP), Ib(8.2, WALL_TOP), Ia(8.2, WALL_TOP), WHITE, hint=(0, 0, 1))
        # a post every other sample
        if a % 2 == 0:
            c0 = np.array(S.at(a, s * 8.26, 0.0))
            c1 = np.array(S.at(a, s * 8.34, 0.0))
            d_ = np.array((S.T[a][0], S.T[a][1], 0.0)) * 0.06
            A = [c0 - d_, c0 + d_, c1 + d_, c1 - d_]
            mid = (c0 + c1) / 2
            for u in range(4):
                v = (u + 1) % 4
                mbr.face([tuple(A[u] + (0, 0, 0.82)), tuple(A[v] + (0, 0, 0.82)), tuple(A[v] + (0, 0, 1.42)), tuple(A[u] + (0, 0, 1.42))], METAL,
                         away=tuple(mid + (0, 0, 1.12)))


_rail_k = [0]


def rails(S, i0, i1, side):
    i = i0
    while i < i1:
        j = min(i + 10, i1)
        mbr, mbw, mbg, mbn = MB(), MB(), MB(), MB()
        rail_run(S, i, j, side, mbr, mbw, mbg, mbn)
        k = _rail_k[0]
        _rail_k[0] += 1
        build(mbr, "SOLID_CombatFutureRail_%03d" % k)
        build(mbw, "COL_CombatFutureWall_%03d" % k)
        build(mbg, "DECO_CombatFutureRailGlass_%03d" % k)
        build(mbn, "DECO_CombatFutureGlowRail_%03d" % k)
        i = j


B_INNER = []


def all_rails():
    # M runs west out of the tube, round the half circle, along the south, up, round the ring, down, the east fork, into
    # the tube. Left of travel is the fork's south side and the half circle's inside.
    i_nb = M.nearest(NOSE_B, NY)
    i_na = M.nearest(NOSE_A, NY)
    rails(M, 0, M.n - 1, +1)
    rails(M, 0, i_nb, -1)          # right: west mouth to the nose
    rails(M, i_fork1, i_fork0, -1)  # right: all the way round to the fork
    rails(M, i_na, M.n - 1, -1)    # right: east nose to the east mouth
    # the garden road: its outer rail all along, its inner one between the noses
    rails(B, 0, B.n - 1, -1)
    # (from where its outer face is clear of the main road's rail; a plug closes the sliver back to the nose)
    clear = [i for i in range(B.n) if B.at(i, 8.7)[1] >= NY + RAIL_O + 0.1]
    B_INNER.extend((clear[0], clear[-1]))
    rails(B, clear[0], clear[-1], +1)


def noses():
    mb = MB()
    for x in (NOSE_A, NOSE_B):
        cyl(mb, x, NY + HW + 0.9, [(-0.4, 1.7), (1.0, 1.7), (1.3, 1.5), (2.2, 1.2), (2.4, 0.6)], 8, lambda k: (WHITE, WHITE2, TEAL, WHITE)[k], cap=WHITE)
    for i in B_INNER:
        c = B.at(i, 8.3)
        cyl(mb, c[0], c[1], [(-0.4, 1.0), (1.2, 1.0), (1.5, 0.7), (1.6, 0.3)], 8, lambda k: (WHITE, WHITE2, TEAL)[k], cap=WHITE)
    build(mb, "SOLID_CombatFutureNose")


def under_decks():
    mb = MB()
    for a in range(M.n - 1):
        if M.Z[a] > 0.8 or M.Z[a + 1] > 0.8:
            q(mb, M.at(a, RAIL_O, -1.2), M.at(a + 1, RAIL_O, -1.2), M.at(a + 1, -RAIL_O, -1.2), M.at(a, -RAIL_O, -1.2), WHITE2, hint=(0, 0, -1))
    build(mb, "DECO_CombatFutureDeck")


def paint():
    mb, gl = MB(), MB()
    e0, e1 = 7.2, 7.5
    i_nb = M.nearest(NOSE_B, NY)
    i_na = M.nearest(NOSE_A, NY)
    for a in range(M.n - 1):
        if a % 2 == 0:
            q(mb, M.at(a, 0.15, PAINT), M.at(a + 1, 0.15, PAINT), M.at(a + 1, -0.15, PAINT), M.at(a, -0.15, PAINT), WHITE, hint=(0, 0, 1))
        q(gl, M.at(a, e0, PAINT), M.at(a + 1, e0, PAINT), M.at(a + 1, e1, PAINT), M.at(a, e1, PAINT), NEON, hint=(0, 0, 1))
        # the right one stops where the garden road takes over
        if not (i_nb <= a < i_fork1 or i_fork0 <= a < i_na):
            q(gl, M.at(a, -e0, PAINT), M.at(a + 1, -e0, PAINT), M.at(a + 1, -e1, PAINT), M.at(a, -e1, PAINT), NEON, hint=(0, 0, 1))
    edge = NY + ROAD_O + 0.05
    for a in range(B.n - 1):
        for o0, o1 in ((e0, e1), (-e0, -e1)):
            poly = clip_above([B.at(a, o0, PAINT), B.at(a + 1, o0, PAINT), B.at(a + 1, o1, PAINT), B.at(a, o1, PAINT)], edge)
            if len(poly) >= 3:
                gl.face(poly, "5c9e4d", hint=(0, 0, 1))
        if a % 2 == 0:
            poly = clip_above([B.at(a, 0.15, PAINT), B.at(a + 1, 0.15, PAINT), B.at(a + 1, -0.15, PAINT), B.at(a, -0.15, PAINT)], edge)
            if len(poly) >= 3:
                mb.face(poly, WHITE, hint=(0, 0, 1))
    # the start: a chequer across the start straight at the first gate (over the dashes and edge lines)
    i0 = RT.nearest(*START)
    o, t, nl = RT.P[i0], RT.T[i0], RT.NL[i0]

    def cp(u, v):
        p = o + t * u + nl * v
        return (float(p[0]), float(p[1]), 0.035)

    for r in range(2):
        for c in range(16):
            v0 = -8.0 + c
            col = WHITE if (r + c) % 2 == 0 else "121214"
            q(mb, cp(r, v0), cp(r + 1, v0), cp(r + 1, v0 + 1), cp(r, v0 + 1), col, hint=(0, 0, 1))
    build(mb, "DECO_CombatFuturePaint")
    build(gl, "DECO_CombatFutureGlowLines")


# ================================================================ the tube
def section(k, pad):
    """Ring of TN points (lateral, height): k 0 a 16 x 14 m rectangle, k 1 the circle; pad outward."""
    pts = []
    k = smooth(k)
    for i in range(TN):
        th = -180.0 + TA + 2 * TA * i
        r = math.radians(th)
        cx, cz = (TR + pad) * math.sin(r), TZC - (TR + pad) * math.cos(r)
        a = abs(th)
        if a <= TROAD + 1e-6:
            fx, fz = (HW + pad) * th / TROAD, -pad
        else:
            sgn = 1.0 if th > 0 else -1.0
            fx, fz = sgn * (HW + pad), -pad + (14.0 + 2 * pad) * (a - TROAD) / (180.0 - TROAD)
        pts.append((fx + (cx - fx) * k, fz + (cz - fz) * k))
    return pts


def tube_rings():
    """x and k of every ring, in driving order (-x): east mouth, 20 m pieces, west mouth."""
    out = []
    for n in range(7):
        out.append((MA0 + (MA1 - MA0) * n / 6.0, n / 6.0))
    x = MA1 - 20.0
    while x > MB1 + 1.0:
        out.append((x, 1.0))
        x -= 20.0
    for n in range(7):
        out.append((MB1 + (MB0 - MB1) * n / 6.0, 1.0 - n / 6.0))
    return out


def tube():
    R = tube_rings()
    chunk = 0
    i = 0
    while i < len(R) - 1:
        # a mouth in one piece, the tube in 20 m pieces
        j = i + 6 if (R[i][1] < 1.0 or R[i + 1][1] < 1.0) else i + 1
        j = min(j, len(R) - 1)
        road_, col_, gls, shell, gl = MB(), MB(), MB(), MB(), MB()
        for a in range(i, j):
            x0, k0 = R[a]
            x1, k1 = R[a + 1]
            s0, s1 = section(k0, 0.0), section(k1, 0.0)
            g0, g1 = section(k0, 0.05), section(k1, 0.05)
            o0, o1 = section(k0, 0.38), section(k1, 0.38)
            n0, n1 = section(k0, -0.02), section(k1, -0.02)

            def quad(p0_, p1_, f, u):
                return [(x0, NY + p0_[f][0], p0_[f][1]), (x1, NY + p1_[f][0], p1_[f][1]), (x1, NY + p1_[u][0], p1_[u][1]), (x0, NY + p0_[u][0], p0_[u][1])]

            for f in range(TN):
                u = (f + 1) % TN
                mid = -180.0 + 2 * TA * (f + 1)
                inner = (0.0, -(s0[f][0] + s0[u][0]) * 0.5, TZC - (s0[f][1] + s0[u][1]) * 0.5)
                outer = (0.0, -inner[1], -inner[2])
                if abs(mid) <= TROAD:
                    c = ASPH if abs(mid) <= 30 else ("55555b" if abs(mid) <= 45 else (TEAL if abs(mid) <= 53 else WHITE))
                    road_.face(quad(s0, s1, f, u), c, hint=inner)
                    shell.face(quad(o0, o1, f, u), WHITE, hint=outer)
                else:
                    col_.face(quad(s0, s1, f, u), WHITE, hint=inner)
                    gls.face(quad(g0, g1, f, u), SKYG, hint=outer)
                if abs(abs(mid) - 45.0) < 1e-3:
                    gl.face(quad(n0, n1, f, u), NEON, hint=inner)
            # the sills: from the road's top edge out to the shell, closing the gap between them
            for th_sign in (-1, 1):
                f = int((th_sign * TROAD + 180.0 - TA) / (2 * TA) + 0.5)
                shell.face([(x0, NY + s0[f][0], s0[f][1]), (x1, NY + s1[f][0], s1[f][1]), (x1, NY + o1[f][0], o1[f][1]), (x0, NY + o0[f][0], o0[f][1])],
                           WHITE2, hint=(0.0, th_sign * -0.3, 1.0))
            # dashes down the middle, every 8 m
            xa = x0 - 1.0
            while xa - 4.0 >= x1 - 1e-6:
                gl.face([(xa, NY - 0.35, 0.02), (xa, NY + 0.35, 0.02), (xa - 4.0, NY + 0.35, 0.02), (xa - 4.0, NY - 0.35, 0.02)], NEON, hint=(0, 0, 1))
                xa -= 8.0
        build(road_, "ROAD_CombatFutureTube_%02d" % chunk)
        build(col_, "COL_CombatFutureTubeGlass_%02d" % chunk)
        build(gls, "DECO_CombatFutureTubeGlass_%02d" % chunk)
        build(shell, "DECO_CombatFutureTubeShell_%02d" % chunk)
        build(gl, "DECO_CombatFutureGlowTube_%02d" % chunk)
        chunk += 1
        i = j
    # ribs on every piece's joint
    ribs = MB()
    x = MA1
    while x >= MB1 - 0.1:
        sides = 24
        for s in range(sides):
            a0, a1 = 2 * math.pi * s / sides, 2 * math.pi * (s + 1) / sides
            am = (a0 + a1) / 2
            nout = (0.0, math.sin(am), -math.cos(am))
            for r0, sg in ((7.75, 1.0), (7.2, -1.0)):
                pts = [(x - 0.4, NY + r0 * math.sin(a0), TZC - r0 * math.cos(a0)), (x + 0.4, NY + r0 * math.sin(a0), TZC - r0 * math.cos(a0)),
                       (x + 0.4, NY + r0 * math.sin(a1), TZC - r0 * math.cos(a1)), (x - 0.4, NY + r0 * math.sin(a1), TZC - r0 * math.cos(a1))]
                ribs.face(pts, WHITE if sg > 0 else TEAL, hint=(0.0, sg * nout[1], sg * nout[2]))
            for xx, nx in ((x - 0.4, -1), (x + 0.4, 1)):
                ribs.face([(xx, NY + 7.2 * math.sin(a0), TZC - 7.2 * math.cos(a0)), (xx, NY + 7.75 * math.sin(a0), TZC - 7.75 * math.cos(a0)),
                           (xx, NY + 7.75 * math.sin(a1), TZC - 7.75 * math.cos(a1)), (xx, NY + 7.2 * math.sin(a1), TZC - 7.2 * math.cos(a1))], WHITE2, hint=(nx, 0, 0))
        x -= 20.0
    build(ribs, "DECO_CombatFutureTubeRibs")
    # the portals, and the neon round their openings
    frame, ng = MB(), MB()
    for xc in (MA0, MB0):
        for sy in (-1, 1):
            y0, y1 = sorted((NY + sy * 8.5, NY + sy * 11.5))
            bx(frame, xc - 3.0, xc + 3.0, y0, y1, -0.6, 18.0, WHITE, skip=("-z",))
        bx(frame, xc - 3.0, xc + 3.0, NY - 8.5, NY + 8.5, 14.5, 18.0, WHITE2, skip=("+y", "-y"))
        for fx, nrm in ((xc - 3.03, (-1, 0, 0)), (xc + 3.03, (1, 0, 0))):
            for y0, y1, z0, z1 in ((NY - 8.9, NY - 8.55, 0.1, 14.9), (NY + 8.55, NY + 8.9, 0.1, 14.9), (NY - 8.55, NY + 8.55, 14.55, 14.9)):
                ng.face([(fx, y0, z0), (fx, y1, z0), (fx, y1, z1), (fx, y0, z1)], NEON, hint=nrm)
    build(frame, "DECO_CombatFuturePortal")
    build(ng, "DECO_CombatFutureGlowPortal")
    # light hoops running down the tube, moved by the rig
    for h in range(3):
        mb = MB()
        sides = 40
        for s in range(sides):
            a0, a1 = 2 * math.pi * s / sides, 2 * math.pi * (s + 1) / sides
            am = (a0 + a1) / 2
            for r, sg in ((6.86, -1.0), (6.94, 1.0)):
                pts = [(-0.18, r * math.sin(a0), -r * math.cos(a0)), (0.18, r * math.sin(a0), -r * math.cos(a0)),
                       (0.18, r * math.sin(a1), -r * math.cos(a1)), (-0.18, r * math.sin(a1), -r * math.cos(a1))]
                mb.face(pts, NEON, hint=(0.0, sg * math.sin(am), -sg * math.cos(am)))
        build(mb, "MOV_CombatFutureGlowHoop_%d" % h, (MA1 - 80.0 * h, NY, TZC))


# ================================================================ the maglev
def maglev_line():
    deck, gl = MB(), MB()
    n = len(SP)
    T = np.roll(SP, -1, axis=0) - np.roll(SP, 1, axis=0)
    T /= np.hypot(*T.T)[:, None]
    NLm = np.stack((-T[:, 1], T[:, 0]), axis=1)

    def P(i, o, z):
        return (float(SP[i][0] + NLm[i][0] * o), float(SP[i][1] + NLm[i][1] * o), z)

    for a in range(n):
        b = (a + 1) % n
        q(deck, P(a, 4.6, SPZ), P(b, 4.6, SPZ), P(b, -4.6, SPZ), P(a, -4.6, SPZ), WHITE2, hint=(0, 0, 1))
        q(deck, P(a, 4.6, SPZ - 0.9), P(b, 4.6, SPZ - 0.9), P(b, -4.6, SPZ - 0.9), P(a, -4.6, SPZ - 0.9), WHITE, hint=(0, 0, -1))
        for s in (1, -1):
            nrm = (float(NLm[a][0] * s), float(NLm[a][1] * s), 0.0)
            q(deck, P(a, s * 4.6, SPZ), P(b, s * 4.6, SPZ), P(b, s * 4.6, SPZ - 0.9), P(a, s * 4.6, SPZ - 0.9), WHITE, hint=nrm)
            # the guideway's sides
            q(deck, P(a, s * 0.6, SPZ + 0.4), P(b, s * 0.6, SPZ + 0.4), P(b, s * 0.6, SPZ - 0.05), P(a, s * 0.6, SPZ - 0.05), TEAL, hint=nrm)
            q(gl, P(a, s * 4.61, SPZ - 0.3), P(b, s * 4.61, SPZ - 0.3), P(b, s * 4.61, SPZ - 0.18), P(a, s * 4.61, SPZ - 0.18), NEON, hint=nrm)
        q(deck, P(a, 0.6, SPZ + 0.4), P(b, 0.6, SPZ + 0.4), P(b, -0.6, SPZ + 0.4), P(a, -0.6, SPZ + 0.4), METAL, hint=(0, 0, 1))
    build(deck, "DECO_CombatFutureMaglevLine")
    build(gl, "DECO_CombatFutureGlowMaglevLine")
    mb = MB()
    for a in range(0, n, 5):
        x, y = SP[a]
        cyl(mb, float(x), float(y), [(-0.6, 1.3), (SPZ - 2.2, 1.1), (SPZ - 1.2, 2.8), (SPZ - 0.8, 3.0)], 8, lambda k: (WHITE, WHITE2, WHITE)[k])
    build(mb, "DECO_CombatFutureMaglevPiers")
    # the glass gallery along the tube
    arch = [(4.4, SPZ - 0.1), (4.4, SPZ + 3.4), (3.4, SPZ + 5.0), (1.6, SPZ + 5.9), (-1.6, SPZ + 5.9), (-3.4, SPZ + 5.0), (-4.4, SPZ + 3.4), (-4.4, SPZ - 0.1)]
    gg, rb = MB(), MB()
    x = -300.0
    while x > -660.0:
        for i in range(len(arch) - 1):
            a, c = arch[i], arch[i + 1]
            gg.face([(x, SPY + a[0], a[1]), (x - 20.0, SPY + a[0], a[1]), (x - 20.0, SPY + c[0], c[1]), (x, SPY + c[0], c[1])], SKYG, hint=(0.0, c[1] - a[1], a[0] - c[0]))
        x -= 20.0
    x = -300.0
    while x >= -660.0:
        for i in range(len(arch) - 1):
            a, c = arch[i], arch[i + 1]
            ny, nz = c[1] - a[1], a[0] - c[0]
            l = math.hypot(ny, nz)
            ox, oz = ny / l * 0.15, nz / l * 0.15
            for sg, col in ((1.0, WHITE), (-1.0, TEAL)):
                rb.face([(x - 0.3, SPY + a[0] + sg * ox, a[1] + sg * oz), (x + 0.3, SPY + a[0] + sg * ox, a[1] + sg * oz),
                         (x + 0.3, SPY + c[0] + sg * ox, c[1] + sg * oz), (x - 0.3, SPY + c[0] + sg * ox, c[1] + sg * oz)], col, hint=(0.0, sg * ny, sg * nz))
        x -= 20.0
    build(gg, "DECO_CombatFutureGalleryGlass")
    build(rb, "DECO_CombatFutureGalleryRibs")


def train_car(name, at):
    """A 20 m carriage about its own origin, along local y."""
    mb = MB()
    sec = [(-1.0, -1.0), (1.0, -1.0), (1.05, -0.2), (1.05, 0.35), (0.8, 0.9), (-0.8, 0.9), (-1.05, 0.35), (-1.05, -0.2)]
    cols = [TEAL3, WHITE, WINDOW, WHITE2, WHITE, WHITE2, WINDOW, WHITE]
    stations = [(-9.7, 0.45, -0.25), (-8.3, 0.82, -0.08), (-6.6, 1.0, 0.0), (6.6, 1.0, 0.0), (8.3, 0.82, -0.08), (9.7, 0.45, -0.25)]
    rings_ = [[(p[0] * 1.8 * s, y, p[1] * 1.7 * s + dz * 1.7) for p in sec] for y, s, dz in stations]
    for k in range(len(rings_) - 1):
        for i in range(len(sec)):
            j = (i + 1) % len(sec)
            c = cols[i] if k == 2 else (TEAL if i == 0 else (WINDOW if i in (2, 6) else WHITE))
            mb.face([rings_[k][i], rings_[k][j], rings_[k + 1][j], rings_[k + 1][i]], c, away=(0.0, 0.0, 0.0))
    mb.face(rings_[0], WHITE2, hint=(0, -1, 0))
    mb.face(rings_[-1], WHITE2, hint=(0, 1, 0))
    # a teal stripe, proud of the sides
    for s in (1, -1):
        x = s * (1.05 * 1.8 + 0.012)
        mb.face([(x, -6.6, -0.32), (x, 6.6, -0.32), (x, 6.6, -0.1), (x, -6.6, -0.1)], TEAL2, hint=(s, 0, 0))
    build(mb, name, at)


def trains():
    for t in range(2):
        for c in range(3):
            train_car("MOV_CombatFutureMaglev_%d_%d" % (t, c), (SPX0 + 300.0 * t + 21.0 * c, -SPY, SPZ + 0.6 + 1.7))


# ================================================================ the city
def tree(mb, x, y, z, s=1.0, cols=LEAF):
    cyl(mb, x, y, [(z - 0.2, 0.35 * s), (z + 2.6 * s, 0.25 * s)], 5, lambda k: "7a5a30")
    c = random.choice(cols)
    c2 = random.choice(cols)
    rot = random.random() * 6.28
    cyl(mb, x, y, [(z + 1.8 * s, 0.6 * s), (z + 3.0 * s, 2.5 * s), (z + 4.6 * s, 2.2 * s), (z + 6.2 * s, 0.5 * s)], 6, lambda k: c if k != 1 else c2, cap=c2, rot=rot)


def tower(mb, cx, cy, r, h, sides=8, twist=0.0, ex=1.0, ey=1.0, floor=9.0, cols=(WHITE, SKYG), gardens=(), crown=True):
    """White slabs and glass bands turning up the tower; garden shelves at the fractions in gardens."""
    z = -0.6
    sects = []
    bands = []
    while z < h:
        t = z / h
        rr = r * (1.0 - 0.28 * t * t)
        z2 = z + floor * 0.24
        z4 = z + floor
        sects += [(z, rr), (z2, rr), (z2 + 0.02, rr * 0.93), (z4 - 0.02, rr * 0.93)]
        bands += [cols[0], cols[0], cols[1], cols[0]]
        z = z4
    rings_ = []
    for zz, rr in sects:
        rot = twist * zz / h
        rings_.append([(cx + rr * ex * math.cos(rot + 2 * math.pi * i / sides), cy + rr * ey * math.sin(rot + 2 * math.pi * i / sides), zz) for i in range(sides)])
    for k in range(len(rings_) - 1):
        zm = (sects[k][0] + sects[k + 1][0]) / 2
        for i in range(sides):
            j = (i + 1) % sides
            mb.face([rings_[k][i], rings_[k][j], rings_[k + 1][j], rings_[k + 1][i]], bands[k], away=(cx, cy, zm))
    mb.face(rings_[-1], WHITE2, hint=(0, 0, 1))
    zt, rt = sects[-1]
    if crown:
        cyl(mb, cx, cy, [(zt - 0.5, rt * 0.55), (zt + h * 0.05, rt * 0.4), (zt + h * 0.12, 0.25)], max(sides, 6), lambda k: (TEAL, WHITE)[k], cap=WHITE, ex=ex, ey=ey)
    for f in gardens:
        zg = h * f + 0.37
        t = zg / h
        rr = r * (1.0 - 0.28 * t * t)
        rout = rr * 1.32
        cyl(mb, cx, cy, [(zg - 0.9, rr * 0.9), (zg - 0.2, rout), (zg + 0.9, rout)], sides, lambda k: (WHITE2, WHITE)[k], cap=GRASS, ex=ex, ey=ey)
        for s in range(sides):
            a = 2 * math.pi * (s + 0.5) / sides
            tree(mb, cx + rr * 1.14 * ex * math.cos(a), cy + rr * 1.14 * ey * math.sin(a), zg + 0.9, 0.75)


def city():
    mbs = [MB(), MB(), MB(), MB()]
    placed = []

    def ok(x, y, r, margin=18.0):
        if road_clear(x, y) < r + margin or rail_clear(x, y) < r + 8.0:
            return False
        if math.hypot(x - RING_C[0], y) < 100.0:
            return False
        for (px, py, pr) in placed:
            if math.hypot(x - px, y - py) < r + pr + 8.0:
                return False
        return True

    designs = [
        dict(sides=8, twist=0.9, floor=9.0, cols=(WHITE, SKYG), gardens=(0.45, 0.8)),
        dict(sides=6, twist=1.4, floor=7.0, cols=(WHITE, TEAL), gardens=(0.6,)),
        dict(sides=10, twist=0.0, floor=10.0, cols=(WHITE2, TEAL2), gardens=(0.35, 0.7)),
        dict(sides=8, twist=0.0, floor=6.0, cols=(WHITE, SKYG2), gardens=(0.5,), ey=0.62),
        dict(sides=5, twist=0.6, floor=12.0, cols=(WHITE3, TEAL), gardens=()),
    ]
    # by hand: the ones that frame the corners (the first two carry the sky bridge); any that would crowd a road drop out
    hand = [(-470.0, 268.0, 22.0, 120.0), (-345.0, 262.0, 18.0, 84.0), (-610.0, 280.0, 20.0, 96.0), (-740.0, 255.0, 18.0, 110.0),
            # far west, round the sweeper, and the start straight
            (-1110.0, 170.0, 20.0, 120.0), (-920.0, -120.0, 22.0, 104.0), (-1100.0, -260.0, 18.0, 96.0), (-860.0, -372.0, 18.0, 112.0),
            (-760.0, -232.0, 20.0, 90.0),
            # the S-bends: a tower in each bend's lap, more along the outside
            (-572.0, -282.0, 18.0, 120.0), (-405.0, -318.0, 16.0, 96.0), (-500.0, -460.0, 22.0, 140.0), (-640.0, -160.0, 18.0, 84.0),
            (-330.0, -440.0, 18.0, 100.0), (-470.0, -170.0, 16.0, 70.0), (-250.0, -240.0, 18.0, 100.0),
            # the crossing and the ring
            (-55.0, -175.0, 18.0, 84.0), (130.0, -220.0, 20.0, 96.0), (65.0, 0.0, 13.0, 60.0), (525.0, 150.0, 24.0, 120.0), (560.0, -120.0, 22.0, 150.0),
            (380.0, -250.0, 22.0, 112.0), (150.0, 215.0, 24.0, 134.0),
            # downtown: both sides of the chicane, the hairpin's lap and beyond it, the sweepers
            (135.0, 282.0, 16.0, 110.0), (290.0, 382.0, 16.0, 130.0), (40.0, 385.0, 18.0, 150.0), (-135.0, 250.0, 18.0, 100.0),
            (230.0, 525.0, 22.0, 140.0), (-100.0, 505.0, 20.0, 120.0), (465.0, 400.0, 20.0, 110.0), (300.0, 250.0, 18.0, 88.0),
            (-280.0, 400.0, 20.0, 96.0),
            # the maglev's infield
            (-470.0, 0.0, 18.0, 72.0), (-370.0, 30.0, 14.0, 52.0), (-590.0, -30.0, 16.0, 58.0)]
    n = 0
    bridge_ends = []
    for k, (x, y, r, h) in enumerate(hand):
        if not ok(x, y, r):
            continue
        tower(mbs[n % 4], x, y, r, h, **designs[n % len(designs)])
        placed.append((x, y, r))
        if k < 2:
            bridge_ends.append(k)
        n += 1
    # a few more, wherever they fit a street back from the road
    for _ in range(240):
        if n >= 42:
            break
        x, y = random.uniform(-1150.0, 760.0), random.uniform(-520.0, 520.0)
        r, h = random.uniform(12.0, 24.0), random.uniform(50.0, 140.0)
        if not ok(x, y, r, 40.0):
            continue
        tower(mbs[n % 4], x, y, r, h, **designs[random.randrange(len(designs))])
        placed.append((x, y, r))
        n += 1
    for k, mb in enumerate(mbs):
        build(mb, "DECO_CombatFutureTower_%d" % k)
    # a sky bridge with a garden on it, between the two towers north of the garden road
    if len(bridge_ends) == 2:
        br = MB()
        bx(br, -456.0, -356.0, 261.0, 269.0, 48.0, 50.0, WHITE, top=GRASS)
        for x in range(-445, -360, 14):
            tree(br, float(x), 265.0, 50.0, 0.9)
        build(br, "DECO_CombatFutureSkyBridge")

    # the far skyline: pale blocks past the plaza, inside the sky
    far = MB()
    for k in range(64):
        a = random.random() * 2 * math.pi
        rad = random.uniform(1080.0, 1300.0)
        x, y = -225.0 + rad * math.cos(a), rad * math.sin(a) * 0.82
        r = random.uniform(22.0, 44.0)
        h = random.uniform(70.0, 240.0)
        c = random.choice((WHITE2, SKYG, "c8c7c0", "a6adb8"))
        cyl(far, x, y, [(-3.5, r), (h * 0.6, r * 0.9), (h * 0.62, r * 0.7), (h, r * 0.62)], random.choice((4, 6, 8)), lambda q_, c=c: c, cap=WHITE2, rot=random.random())
    build(far, "DECO_CombatFutureSkyline")
    INFO["towers"] = n


def ground():
    mb = MB()
    tile = 100.0
    x = -1200.0
    i = 0
    while x < 800.0:
        y = -600.0
        j = 0
        while y < 600.0:
            c = "e6e6eb" if (i + j) % 2 == 0 else "d9d9d3"
            q(mb, (x, y, LOW), (x + tile, y, LOW), (x + tile, y + tile, LOW), (x, y + tile, LOW), c, hint=(0, 0, 1))
            y += tile
            j += 1
        x += tile
        i += 1
    build(mb, "DECO_CombatFutureGround")
    skirt = MB()
    skirt.face([(-225.0 + 1450.0 * math.cos(2 * math.pi * k / 16), 1450.0 * math.sin(2 * math.pi * k / 16), -3.0) for k in range(16)], "c8c7c0", hint=(0, 0, 1))
    build(skirt, "DECO_CombatFutureSkirt")


def disc(mb, cx, cy, r, z, col, sides=32):
    mb.face([(cx + r * math.cos(2 * math.pi * k / sides), cy + r * math.sin(2 * math.pi * k / sides), z) for k in range(sides)], col, hint=(0, 0, 1))


def park():
    """The park under the ring: lawn, paths, the lake with the spire on its island, trees; lawns in the other infields."""
    mb = MB()
    Z1, Z2, Z3 = LOW + 0.03, LOW + 0.06, LOW + 0.09
    cx, cy = RING_C
    disc(mb, cx, cy, 215.0, Z1, GRASS)
    sides = 48
    for k in range(sides):
        a0, a1 = 2 * math.pi * k / sides, 2 * math.pi * (k + 1) / sides
        r0, r1 = 116.0, 122.0
        q(mb, (cx + r0 * math.cos(a0), cy + r0 * math.sin(a0), Z2), (cx + r1 * math.cos(a0), cy + r1 * math.sin(a0), Z2),
          (cx + r1 * math.cos(a1), cy + r1 * math.sin(a1), Z2), (cx + r0 * math.cos(a1), cy + r0 * math.sin(a1), Z2), "f0ece0", hint=(0, 0, 1))
    for k in range(6):
        a = 2 * math.pi * k / 6 + 0.26
        ux, uy = math.cos(a), math.sin(a)
        vx, vy = -uy, ux
        for r0, r1 in ((75.0, 115.0), (123.0, 205.0)):
            q(mb, (cx + ux * r0 + vx * 2.0, cy + uy * r0 + vy * 2.0, Z2), (cx + ux * r1 + vx * 2.0, cy + uy * r1 + vy * 2.0, Z2),
              (cx + ux * r1 - vx * 2.0, cy + uy * r1 - vy * 2.0, Z2), (cx + ux * r0 - vx * 2.0, cy + uy * r0 - vy * 2.0, Z2), "f0ece0", hint=(0, 0, 1))
    build(mb, "DECO_CombatFuturePark")
    water = MB()
    disc(water, cx, cy, 70.5, Z3, "79c3e8", 28)
    build(water, "WATER_CombatFutureLake")
    rim = MB()
    zz = Z3 + 0.25
    for k in range(28):
        a0, a1 = 2 * math.pi * k / 28, 2 * math.pi * (k + 1) / 28
        am = (a0 + a1) / 2
        r0, r1 = 70.0, 73.0
        q(rim, (cx + r0 * math.cos(a0), cy + r0 * math.sin(a0), zz), (cx + r1 * math.cos(a0), cy + r1 * math.sin(a0), zz),
          (cx + r1 * math.cos(a1), cy + r1 * math.sin(a1), zz), (cx + r0 * math.cos(a1), cy + r0 * math.sin(a1), zz), WHITE, hint=(0, 0, 1))
        q(rim, (cx + r0 * math.cos(a0), cy + r0 * math.sin(a0), Z3 - 0.1), (cx + r0 * math.cos(a1), cy + r0 * math.sin(a1), Z3 - 0.1),
          (cx + r0 * math.cos(a1), cy + r0 * math.sin(a1), zz), (cx + r0 * math.cos(a0), cy + r0 * math.sin(a0), zz), WHITE2, hint=(-math.cos(am), -math.sin(am), 0))
        q(rim, (cx + r1 * math.cos(a0), cy + r1 * math.sin(a0), Z1 - 0.1), (cx + r1 * math.cos(a1), cy + r1 * math.sin(a1), Z1 - 0.1),
          (cx + r1 * math.cos(a1), cy + r1 * math.sin(a1), zz), (cx + r1 * math.cos(a0), cy + r1 * math.sin(a0), zz), WHITE2, hint=(math.cos(am), math.sin(am), 0))
    build(rim, "DECO_CombatFutureLakeRim")

    # the spire: the signature everyone sees from the ring
    sp_ = MB()
    cyl(sp_, cx, cy, [(LOW - 0.2, 26.0), (2.0, 26.0), (2.4, 24.0), (3.0, 18.0)], 16, lambda k: (WHITE, WHITE2, GRASS)[k], cap=GRASS)
    cyl(sp_, cx, cy, [(2.5, 14.0), (40.0, 10.0), (60.0, 8.6), (60.5, 15.0), (66.0, 16.0), (72.0, 15.0), (72.5, 8.0), (118.0, 6.0), (118.5, 18.0), (127.0, 20.0), (137.0, 17.0),
                      (137.5, 5.0), (190.0, 2.0), (232.0, 0.4)],
        12, lambda k: (WHITE, WHITE2, TEAL, SKYG, SKYG2, WHITE, WHITE, TEAL, SKYG, SKYG2, WHITE, WHITE, WHITE3)[k], cap=WHITE)
    for k in range(10):
        a = 2 * math.pi * k / 10
        tree(sp_, cx + 21.0 * math.cos(a), cy + 21.0 * math.sin(a), 3.0, 1.0)
    build(sp_, "DECO_CombatFutureSpire")
    # the halo over it, turned by the rig
    halo = MB()
    sides = 24
    ring4 = [(34.0, -0.9), (35.4, 0.0), (34.0, 0.9), (32.6, 0.0)]
    for k in range(sides):
        a0, a1 = 2 * math.pi * k / sides, 2 * math.pi * (k + 1) / sides
        am = (a0 + a1) / 2
        for m in range(4):
            p, r = ring4[m], ring4[(m + 1) % 4]
            nr = ((p[0] + r[0]) / 2 - 34.0)
            nz = (p[1] + r[1]) / 2
            halo.face([(p[0] * math.cos(a0), p[0] * math.sin(a0), p[1]), (r[0] * math.cos(a0), r[0] * math.sin(a0), r[1]),
                       (r[0] * math.cos(a1), r[0] * math.sin(a1), r[1]), (p[0] * math.cos(a1), p[0] * math.sin(a1), p[1])],
                      TEAL if m == 1 else WHITE, hint=(nr * math.cos(am), nr * math.sin(am), nz))
    # three spokes tie it to the spire
    for k in range(3):
        a = 2 * math.pi * k / 3
        u = (math.cos(a), math.sin(a))
        v = (-u[1], u[0])
        for s in (1, -1):
            halo.face([(u[0] * 3.0 + v[0] * s * 0.4, u[1] * 3.0 + v[1] * s * 0.4, -0.4), (u[0] * 33.0 + v[0] * s * 0.4, u[1] * 33.0 + v[1] * s * 0.4, -0.4),
                       (u[0] * 33.0 + v[0] * s * 0.4, u[1] * 33.0 + v[1] * s * 0.4, 0.4), (u[0] * 3.0 + v[0] * s * 0.4, u[1] * 3.0 + v[1] * s * 0.4, 0.4)],
                      WHITE2, hint=(v[0] * s, v[1] * s, 0))
    build(halo, "MOV_CombatFutureHalo", (cx, cy, 160.0))

    # lawns in the west infield (inside the maglev), a round lawn in the teardrop
    lw = MB()

    def lawn_stadium(x0, x1, r, z, col):
        pts = [(x1 + r * math.cos(math.radians(a)), r * math.sin(math.radians(a)), z) for a in range(-90, 91, 12)]
        pts += [(x0 + r * math.cos(math.radians(a)), r * math.sin(math.radians(a)), z) for a in range(90, 271, 12)]
        lw.face(pts, col, hint=(0, 0, 1))

    lawn_stadium(SPX0, SPX1, 96.0, Z1, GRASS2)
    lawn_stadium(SPX0 + 20.0, SPX1 - 20.0, 64.0, Z2, GRASS)
    lawn_stadium(SPX0 + 40.0, SPX1 - 40.0, 34.0, Z3, GRASS3)
    disc(lw, 58.0, 0.0, 40.0, Z1, GRASS2, 20)
    # a green strip north of the garden road and south of the south straight, a lawn between the tube and the garden road
    q(lw, (-860.0, 225.0, Z1), (-250.0, 225.0, Z1), (-250.0, 246.0, Z1), (-860.0, 246.0, Z1), GRASS2, hint=(0, 0, 1))
    q(lw, (-800.0, -176.0, Z1), (-250.0, -176.0, Z1), (-250.0, -158.0, Z1), (-800.0, -158.0, Z1), GRASS2, hint=(0, 0, 1))
    q(lw, (-690.0, 155.0, Z1), (-385.0, 155.0, Z1), (-385.0, 190.0, Z1), (-690.0, 190.0, Z1), GRASS, hint=(0, 0, 1))
    build(lw, "DECO_CombatFutureLawns")

    tr = [MB(), MB()]
    placed = 0
    for _ in range(600):
        if placed >= 150:
            break
        z0 = random.random()
        if z0 < 0.42:
            a = random.random() * 2 * math.pi
            r = random.uniform(80.0, 205.0)
            x, y = cx + r * math.cos(a), r * math.sin(a)
            if abs(r - 119.0) < 7.0:
                continue
        elif z0 < 0.72:
            x, y = random.uniform(SPX0, SPX1), random.uniform(-88.0, 88.0)
        elif z0 < 0.86:
            x, y = random.uniform(-860.0, -250.0), random.uniform(228.0, 244.0)
        elif z0 < 0.94:
            x, y = random.uniform(-800.0, -250.0), random.uniform(-174.0, -160.0)
        else:
            x, y = random.uniform(-690.0, -385.0), random.uniform(157.0, 170.0)
        if road_clear(x, y) < 13.0 or rail_clear(x, y) < 8.0:
            continue
        tree(tr[placed % 2], x, y, LOW, random.uniform(1.0, 1.6))
        placed += 1
    build(tr[0], "DECO_CombatFutureTrees_0")
    build(tr[1], "DECO_CombatFutureTrees_1")
    INFO["trees"] = placed


def piers():
    mb = MB()
    n = 0
    for a in range(0, M.n, 4):
        z = float(M.Z[a])
        if z < 3.0:
            continue
        x, y = M.P[a]
        # never on the other road
        dd = np.hypot(M.P[:, 0] - x, M.P[:, 1] - y)
        idx = np.where(np.abs(np.arange(M.n) - a) > 8)[0]
        if float(np.min(dd[idx])) < 14.0:
            continue
        cyl(mb, float(x), float(y), [(LOW - 0.25, 2.0), (z - 3.4, 1.5), (z - 1.9, 4.6), (z - 1.15, 6.4)], 8, lambda k: (WHITE, WHITE2, WHITE)[k])
        n += 1
    build(mb, "DECO_CombatFuturePiers")
    INFO["piers"] = n


def planters():
    """Hanging gardens on the ring's fascia, every few metres of the raised road."""
    mb = MB()
    for a in range(i_t1, i_desc, 3):
        b = a + 1
        for s in (1, -1):
            def Ia(o, dz):
                return M.at(a, s * o, dz)

            def Ib(o, dz):
                return M.at(b, s * o, dz)

            out = (float(M.NL[a][0] * s), float(M.NL[a][1] * s), 0.0)
            o0, o1 = 8.63, 9.7
            q(mb, Ia(o1, -1.1), Ib(o1, -1.1), Ib(o1, 0.3), Ia(o1, 0.3), WHITE2, hint=out)
            q(mb, Ia(o0, -1.1), Ib(o0, -1.1), Ib(o1, -1.1), Ia(o1, -1.1), WHITE, hint=(0, 0, -1))
            q(mb, Ia(o0, 0.3), Ib(o0, 0.3), Ib(o1, 0.3), Ia(o1, 0.3), GRASS, hint=(0, 0, 1))
            q(mb, Ia(o0, -1.1), Ia(o1, -1.1), Ia(o1, 0.3), Ia(o0, 0.3), WHITE, hint=(-float(M.T[a][0]), -float(M.T[a][1]), 0))
            q(mb, Ib(o0, -1.1), Ib(o1, -1.1), Ib(o1, 0.3), Ib(o0, 0.3), WHITE, hint=(float(M.T[a][0]), float(M.T[a][1]), 0))
            c = (np.array(M.at(a, s * 9.15, 0.3)) + np.array(M.at(b, s * 9.15, 0.3))) * 0.5
            cyl(mb, float(c[0]), float(c[1]), [(float(c[2]) - 0.05, 0.45), (float(c[2]) + 0.45, 0.8), (float(c[2]) + 1.0, 0.25)], 5, lambda k: LEAF[(a + k) % 4], cap=LEAF[a % 4])
            q(mb, Ia(o1 + 0.02, -2.4), Ib(o1 + 0.02, -2.4), Ib(o1 + 0.02, -0.4), Ia(o1 + 0.02, -0.4), LEAF[a % 4], hint=out)
    build(mb, "DECO_CombatFutureGarden")


def pergolas():
    """Green arches down the garden road: its own character against the glass."""
    mb = MB()
    x = -460.0
    k = 0
    while x > -611.0:
        y = bow_y(x)
        for sy in (-1, 1):
            yy = y + sy * 9.5
            bx(mb, x - 0.35, x + 0.35, yy - 0.35, yy + 0.35, LOW - 0.1, 8.3, WHITE, skip=("-z", "+z"))
            bx(mb, x - 1.6, x + 1.6, yy - 0.7, yy + 0.7, LOW - 0.05, 0.9, WHITE2, top=GRASS, skip=("-z",))
        bx(mb, x - 0.35, x + 0.35, y - 10.5, y + 10.5, 8.3, 8.9, WHITE)
        bx(mb, x - 2.2, x + 2.2, y - 10.0, y + 10.0, 8.92, 9.8, LEAF[k % 4], top=LEAF[(k + 1) % 4])
        x -= 30.0
        k += 1
    build(mb, "DECO_CombatFutureGardenArches")


def sky():
    """A soft dome, zenith to pale horizon, drawn from inside; some flat clouds."""
    mb = MB()
    cx, cy = -225.0, 0.0
    bands = [(0.0, "d2fcff"), (4.0, "bff3ff"), (11.0, "a8d0ff"), (28.0, "8cbfe6"), (62.0, "4f7fb0")]
    R = 1380.0
    sides = 20
    rr = [(R * math.cos(math.radians(e)), R * math.sin(math.radians(e)), c) for e, c in bands]
    for k in range(len(rr) - 1):
        r0, z0, c = rr[k]
        r1, z1, _ = rr[k + 1]
        for s in range(sides):
            a0, a1 = 2 * math.pi * s / sides, 2 * math.pi * (s + 1) / sides
            am = (a0 + a1) / 2
            mb.face([(cx + r0 * math.cos(a0), cy + r0 * math.sin(a0), z0 - 4.0), (cx + r0 * math.cos(a1), cy + r0 * math.sin(a1), z0 - 4.0),
                     (cx + r1 * math.cos(a1), cy + r1 * math.sin(a1), z1 - 4.0), (cx + r1 * math.cos(a0), cy + r1 * math.sin(a0), z1 - 4.0)], c,
                    hint=(-math.cos(am), -math.sin(am), -0.2))
    r_, z_, _ = rr[-1]
    mb.face([(cx + r_ * math.cos(2 * math.pi * s / sides), cy + r_ * math.sin(2 * math.pi * s / sides), z_ - 4.0) for s in range(sides)], "4f7fb0", hint=(0, 0, -1))
    build(mb, "DECO_CombatFutureSky")
    cl = MB()
    for k in range(16):
        a = random.random() * 2 * math.pi
        rad = random.uniform(300.0, 1000.0)
        x, y, z = cx + rad * math.cos(a), rad * math.sin(a), random.uniform(330.0, 460.0)
        for b in range(3):
            r = random.uniform(40.0, 90.0)
            ox, oy = random.uniform(-70, 70), random.uniform(-40, 40)
            cyl(cl, x + ox, y + oy, [(z - 8.0 + b * 0.5, r * 0.7), (z + b * 0.5, r), (z + 10.0 + b, r * 0.55)], 7, lambda q_: "f2f2f7", cap="f2f2f7", rot=b)
    build(cl, "DECO_CombatFutureClouds")


def pods():
    """Air taxis, turned round the city by the rig; about their own origin, along local y."""
    for k in range(6):
        mb = MB()
        c = (TEAL, WHITE, TEAL2, WHITE, TEAL3, WHITE)[k]
        sec = [(0.0, -0.75), (0.9, -0.4), (0.9, 0.3), (0.0, 0.8), (-0.9, 0.3), (-0.9, -0.4)]
        st = [(-2.4, 0.25), (-1.4, 0.9), (1.2, 1.0), (2.4, 0.4)]
        rr = [[(p[0] * s, y, p[1] * s) for p in sec] for y, s in st]
        for m in range(len(rr) - 1):
            for i in range(6):
                j = (i + 1) % 6
                mb.face([rr[m][i], rr[m][j], rr[m + 1][j], rr[m + 1][i]], WINDOW if (m == 1 and i in (2, 3)) else c, away=(0, 0, 0))
        mb.face(rr[0], WHITE, hint=(0, -1, 0))
        mb.face(rr[-1], WHITE, hint=(0, 1, 0))
        build(mb, "MOV_CombatFuturePod_%d" % k, (RING_C[0] + 200.0 + 30.0 * k, 0.0, 172.0 + 8.0 * k))  # over the towers


# ================================================================ markers and the route
GATE_CLEAR = 100.0     # route metres either side of each pass of the crossing: a gate there, none nearer
GATE_FORK = 40.0       # gates this far before the fork and after the rejoin, none between (both ways count)
GATE_STEP = 240.0      # the spacing aimed at between those


def gate_plan():
    """Route distances of the gates, gate 0 the start: fixed ones round the crossing and the fork, the rest spread evenly
    between them. Each leg between two gates then holds at most one pass of the crossing."""
    lap = RT_LAP
    s_start = float(RT.S[RT.nearest(*START)])
    x1, x2 = S_X1 - M.S[i_fork1], S_X2 - M.S[i_fork1]
    s_fork0 = float(RT.S[i_fork0 - i_fork1])
    fixed = [x1 - GATE_CLEAR, x1 + GATE_CLEAR, x2 - GATE_CLEAR, x2 + GATE_CLEAR, s_fork0 - GATE_FORK, GATE_FORK]
    rel = sorted(((s - s_start) % lap) for s in fixed)
    rel = [0.0] + rel + [lap]
    out = []
    for a, b in zip(rel[:-1], rel[1:]):
        out.append(a)
        if abs(((a + s_start) % lap) - (s_fork0 - GATE_FORK)) < 1.0:
            continue   # over the fork: no gate on either way
        if abs(a - (x1 - GATE_CLEAR - s_start) % lap) < 1.0 or abs(a - (x2 - GATE_CLEAR - s_start) % lap) < 1.0:
            continue   # the leg over (or under) the crossing
        n = max(1, int(math.ceil((b - a) / GATE_STEP - 0.25)))
        out.extend(a + (b - a) * k / n for k in range(1, n))
    return [(s + s_start) % lap for s in out]


def route_at(s):
    """The route sample nearest route distance s."""
    return int(np.argmin(np.abs(RT.S - (s % RT_LAP))))


def markers():
    pts = []
    out = []
    for k, s in enumerate(gate_plan()):
        i = route_at(s)
        px, py, pz = float(RT.P[i, 0]), float(RT.P[i, 1]), float(RT.Z[i])
        mk("MK_GATE_%02d" % k, (px, py, pz), face_dir_deg(float(RT.T[i, 0]), float(RT.T[i, 1])))
        pts.extend((round(px, 3), round(py, 3), round(pz, 3)))
        out.append((round(px, 1), round(py, 1), round(pz, 2)))
    # the grid: two by two behind the start line, along the start straight
    spawns = []
    s0 = float(RT.S[RT.nearest(*START)])
    for k in range(8):
        i = route_at(s0 - 12.0 - 7.0 * k)
        p = RT.P[i] + RT.NL[i] * (3.5 if k % 2 == 0 else -3.5)
        x, y = round(float(p[0]), 2), round(float(p[1]), 2)
        mk("MK_SPAWN_%02d" % (k + 1), (x, y, float(RT.Z[i]) + 0.05), face_dir_deg(float(RT.T[i, 0]), float(RT.T[i, 1])))
        spawns.append((x, y))
    mk("MK_FALL_Y", (0.0, 0.0, -10.0))
    mk("MK_TUBE_A", (MA0, NY, 0.0))
    mk("MK_TUBE_B", (MB0, NY, 0.0))
    for k, (x, y) in enumerate(SP):
        mk("MK_MAGLEV_%03d" % k, (float(x), float(y), SPZ + 0.6 + 1.7))
    mk("MK_PODS_CENTRE", (-225.0, 0.0, 0.0))
    path = [round(float(c), 3) for i in range(RT.n) for c in (RT.P[i, 0], RT.P[i, 1], RT.Z[i])]
    json.dump({"gates": pts, "path": path}, open(OUT_PATH, "w", encoding="utf-8"))
    return out, spawns


# ================================================================ build
road()
garden_road()
all_rails()
noses()
under_decks()
paint()
tube()
maglev_line()
trains()
ground()
park()
city()
piers()
planters()
pergolas()
sky()
pods()
gate_list, spawns = markers()

slopes = np.abs(np.diff(M.Z)) / np.maximum(np.hypot(*(M.P[1:] - M.P[:-1]).T), 1e-6)
cand = np.where(np.hypot(M.P[:, 0], M.P[:, 1]) < 8.0)[0]

def checks():
    """Numbers to read after a build: the lap, the corners, the gates and how far each stays off the crossing."""
    gs = gate_plan()
    gaps = [round((gs[(k + 1) % len(gs)] - gs[k]) % RT_LAP, 1) for k in range(len(gs))]
    gate_x = [round(math.hypot(RT.P[route_at(s), 0], RT.P[route_at(s), 1]), 1) for s in gs]
    # each leg between gates: how many passes of the crossing it holds
    x1, x2 = S_X1 - M.S[i_fork1], S_X2 - M.S[i_fork1]
    passes = [sum(1 for x in (x1, x2) if (x - gs[k]) % RT_LAP < gaps[k]) for k in range(len(gs))]
    # the smallest turning radius along the route, from each sample and its neighbours
    P = RT.P
    rmin = 1e9
    for i in range(RT.n):
        a, b, c = P[i - 1], P[i], P[(i + 1) % RT.n]
        ab, bc, ca = np.linalg.norm(b - a), np.linalg.norm(c - b), np.linalg.norm(a - c)
        cr = abs((b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]))
        if cr > 1e-6:
            rmin = min(rmin, ab * bc * ca / (2.0 * cr))
    # no two bits of road nearer than this, but for the crossing and neighbouring samples
    D = np.hypot(P[:, None, 0] - P[None, :, 0], P[:, None, 1] - P[None, :, 1])
    dS = np.abs(RT.S[:, None] - RT.S[None, :])
    dS = np.minimum(dS, RT_LAP - dS)
    D[dS < 80.0] = 1e9
    nx = np.hypot(P[:, 0], P[:, 1]) < 60.0
    D[nx[:, None] & nx[None, :]] = 1e9
    tube_pts = np.array([(x, NY) for x in np.arange(FORK1, FORK0, 4.0)])
    off_fork = np.where(np.minimum(RT.S, RT_LAP - RT.S) > 60.0)[0]
    off_fork = off_fork[(off_fork < i_fork0 - i_fork1 - 8)]
    tube_gap = float(np.min(np.hypot(P[off_fork, None, 0] - tube_pts[None, :, 0], P[off_fork, None, 1] - tube_pts[None, :, 1])))
    lines = [e["straight_before"] for e in CORNER_TABLE if "straight_before" in e] + [CORNER_TABLE[-1]["straight_to_fork"]]
    bad = []
    if min(gate_x) < 90.0:
        bad.append("a gate within 90 m of the crossing")
    if max(passes) > 1:
        bad.append("a leg holds both passes of the crossing")
    if rmin < 25.0:
        bad.append("a corner under 25 m")
    if float(D.min()) < 30.0:
        bad.append("two roads within 30 m")
    if tube_gap < 30.0:
        bad.append("the route comes within 30 m of the tube line")
    return {"gate_gaps": gaps, "gate_to_crossing": gate_x, "crossing_passes_per_leg": passes, "min_radius": round(rmin, 1),
            "min_road_gap": round(float(D.min()), 1), "tube_line_gap": round(tube_gap, 1), "longest_straight": max(lines),
            "corners": CORNER_TABLE, "problems": bad}


INFO["track"] = {
    "route_m": round(RT_LAP, 1), "route_samples": RT.n, "z_max": float(M.Z.max()), "max_slope": round(float(slopes.max()), 4),
    "z_at_crossing": [float(M.Z[i]) for i in cand], "gates": gate_list, "spawns": spawns, "nose_a": NOSE_A, "nose_b": NOSE_B, "nose_a_b": NOSE_A_B, "nose_b_b": NOSE_B_B,
    "bypass_m": round(float(B.S[-1]), 1), "tube_line_m": abs(FORK1 - FORK0), "max_route_gap": round(float(np.max(np.hypot(*(np.roll(RT.P, -1, axis=0) - RT.P).T))), 2),
    "checks": checks(),
}
if INFO["track"]["checks"]["problems"]:
    print("TRACK PROBLEMS", INFO["track"]["checks"]["problems"])

new = L.finish(OUT_BLEND)
per, total = L.stats()
INFO["tris"] = total
INFO["new_palette_cells"] = new
INFO["snapped"] = {k: v for k, v in _snap.items() if k != v}
uv_bad = []
for o in bpy.data.objects:
    if o.type != "MESH":
        continue
    uvl = o.data.uv_layers.active.data
    for p in o.data.polygons:
        cells = {(int(uvl[li].uv[0] * 16), int(uvl[li].uv[1] * 16)) for li in p.loop_indices}
        if len(cells) != 1:
            uv_bad.append(o.name)
            break
INFO["uv_bad"] = uv_bad

meshes = [o for o in bpy.data.objects if o.type == "MESH"]
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.data.objects:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                         use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
json.dump(INFO, open(OUT_REPORT, "w"), indent=1)
print("BUILD_INFO " + json.dumps({k: v for k, v in INFO.items() if k not in ("objects", "snapped", "track")}))
print("TRACK " + json.dumps(INFO["track"]))
print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
