# SAVAŞ YARIŞI map 2: "Pamukkale Travertenleri" (Map_Combat_Travertine) - white travertine terraces with turquoise pools
# on a golden afternoon. One closed lap of about 4.6 km (TRACK below: straights and arcs, no straight over 440 m):
#   bottom straight (flat, y -260, 440 m, start/finish at x -120, pools on the right) -> right kink R100 / left sweeper
#   R120 out along the lowest terraces (y -310) -> ess R90 -> the east hairpin (left, R40, x 680) -> sweepers R120 back
#   west, climbing -> esses R60 along the terrace (y -180..-195) -> kink -> the west hairpin (right, R35, x -150) ->
#   contour sweepers R110 east at y -120..-133 (dipping under the split's pools) -> left R60 up the east flank (x 533,
#   kink R70) -> left R45 onto the top (y 225, z 51, ess R80) -> left R50 south off the top (kink R70) -> right R50 onto
#   leg 3 at y -50 with the split (the wide main road bows north round a pool, the 14 m causeway runs straight through
#   water, no rails) -> crest under the ancient arch -> the long cliff descent (370 m straight, 105 m radius half circle,
#   white cliff on the inside, a 50 m drop to the lake on the outside) -> back on the bottom straight.
# Side pools stand on straights (GROUPS: element, side, u range), 10 groups; the terraces are built within 110 m of the
# road on a hill blended from the road's own heights. Gates every ~240 m, one either side of the split, none inside it.
# Road 16 m everywhere (causeway 14 m, the risk route). Rails 1.4 m + invisible walls 8 m (layer Ignore Raycast, set in
# the builder). Where a rail is left out the road edge drops into a shallow pool; the pool's outer rim has the rail.
# The pools are Soaked zones (CombatTravertineShow puts a car back at its last gate), MK_POOL_gg_kk mark their outlines.
# Terraces, cliff and land have no colliders: nothing can reach them, and anything that did is caught by the show's
# off-route check, the race's fall check (MK_FALL_Y, 10 m under the lowest road) and the KillVolume.
# Usage: blender -b --factory-startup --python CombatTravertine.py
# Out: Assets/_Game/Art/Arenas/CombatTravertine.fbx, ArtSource/Tracks/CombatTravertine.path.json,
#      ArtSource/Maps/CombatTravertine.blend, ArtSource/Maps/_build/CombatTravertine_report.json
import sys, os, math, json, random
import numpy as np
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "CombatTravertine.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "CombatTravertine.blend")
OUT_REPORT = os.path.join(HERE, "CombatTravertine_report.json")
OUT_PATH = os.path.join(BASE, "ArtSource", "Tracks", "CombatTravertine.path.json")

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
random.seed(2024)

UP = (0, 0, 1)
PFX = "CombatTravertine"
W = 8.0                     # road half width
CW_N, CW_S = -43.0, -57.0   # the causeway's edges on leg 3
YR = (-260.0, -50.0)        # the bottom straight's and leg 3's lines (the start, the split, the arch, the cliff)
R_CLIFF = 105.0
CX_CLIFF, CY_CLIFF = -460.0, -155.0
F0, F1 = 130.0, -90.0       # the split: x where it leaves and rejoins
BOW = 42.0                  # how far north the main road bows
Z_FORK = 48.0
RAIL_H = 1.4
WALL_H = 8.0

# colours
ROADC, ROADC2, SHOULDER, LINE = "8c8578", "8a8270", "b5ad98", "f0ece0"
WHITE, CREAM, CREAM2, OCHRE, STONE, STONE2 = "f4ecd8", "f0ece0", "ebddbe", "d9c79e", "d8d1be", "bdb5a2"
WATERS = ("58a6b8", "58a6b8", "4aa58e", "79c3e8")
CURTAINS = ("f4ecd8", "f0ece0", "ebddbe", "f0e6d0", "d9c79e", "f4ecd8")

INFO = {"objects": {}}


def build(mb, name, loc=(0, 0, 0)):
    ob = mb.build(name, loc=loc)
    INFO["objects"][name] = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    return ob


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def noise2(x, y):
    return 0.5 * (np.sin(x / 13.0 + 1.3 * np.sin(y / 29.0)) + np.sin(y / 9.0 + x / 37.0))


# ================================================================ the route: straights and arcs from the cliff's foot
# ('S', length) or ('A', radius, degrees, + left). It starts at (CX_CLIFF, YR[0]) heading east; the one 'free' straight
# is solved so the last arc ends on leg 3's line heading west; leg 3 (split, arch) and the cliff's half circle follow.
TRACK = [
    ('S', 440.0),          # 0  the bottom straight, start/finish at x -120
    ('A', 100.0, -25.0),   # 1  right kink off it
    ('S', 70.0),           # 2
    ('A', 120.0, 25.0),    # 3  left sweeper back east along the lowest terraces
    ('S', 230.0),          # 4
    ('A', 90.0, 25.0),     # 5  ess
    ('A', 90.0, -25.0),    # 6
    ('S', 200.0),          # 7
    ('A', 40.0, 180.0),    # 8  the east hairpin (left), back west and up
    ('A', 120.0, -25.0),   # 9  right sweeper
    ('S', 30.0),           # 10
    ('A', 120.0, 25.0),    # 11 left sweeper
    ('S', 215.0),          # 12
    ('A', 60.0, 30.0),     # 13 esses along the terrace
    ('A', 60.0, -30.0),    # 14
    ('S', 205.0),          # 15
    ('A', 60.0, -15.0),    # 16 kink
    ('A', 60.0, 15.0),     # 17
    ('S', 120.0),          # 18
    ('A', 35.0, -180.0),   # 19 the west hairpin (right), up and back east
    ('S', 120.0),          # 20
    ('A', 110.0, -20.0),   # 21 contour sweepers (dipping under the split's pools)
    ('A', 110.0, 20.0),    # 22
    ('S', 100.0),          # 23
    ('A', 110.0, 20.0),    # 24
    ('A', 110.0, -20.0),   # 25
    ('S', 220.0),          # 26
    ('A', 60.0, 90.0),     # 27 left, north up the east flank
    ('S', 130.0),          # 28
    ('A', 70.0, -30.0),    # 29 kink
    ('A', 70.0, 30.0),     # 30
    ('S', 40.0),           # 31
    ('A', 45.0, 90.0),     # 32 left, west along the top
    ('S', 80.0),           # 33
    ('A', 80.0, 25.0),     # 34 ess over the top
    ('A', 80.0, -25.0),    # 35
    ('S', 60.0),           # 36
    ('A', 50.0, 90.0),     # 37 left, south off the top
    ('S', 80.0),           # 38
    ('A', 70.0, -25.0),    # 39 kink
    ('A', 70.0, 25.0),     # 40
    ('S', 'free'),         # 41
    ('A', 50.0, -90.0),    # 42 right, west onto leg 3
]

# ================================================================ the side pools, on straights
# TRACK element, side (+1 left of travel, -1 right), u0, u1 along the straight, pools in the group, depth.
GROUPS = [
    (0, -1, 360.0, 430.0, 3, 15.0),
    (4, -1, 40.0, 190.0, 4, 17.0),
    (7, +1, 30.0, 160.0, 3, 15.0),
    (12, +1, 25.0, 185.0, 4, 18.0),
    (15, -1, 25.0, 175.0, 4, 15.0),
    (18, +1, 20.0, 90.0, 2, 15.0),
    (20, -1, 45.0, 110.0, 3, 15.0),
    (26, +1, 30.0, 190.0, 4, 15.0),
    (28, -1, 20.0, 110.0, 3, 17.0),
    (33, -1, 10.0, 70.0, 2, 15.0),
]
RIM = 0.9                   # rim wall thickness
LOBE = 2.2                  # how far the scallops of a pool's outer edge reach
BREAK = 0.45                # a rail ends this far into the rim wall


# ================================================================ centre line
def _turtle(free):
    """Points of TRACK from the cliff's foot; per element (kind, first point index, last point index, origin, heading)."""
    x, y, h = CX_CLIFF, YR[0], 0.0
    pts = [(x, y)]
    elems = []
    for k, e in enumerate(TRACK):
        first = len(pts) - 1
        d = (math.cos(math.radians(h)), math.sin(math.radians(h)))
        if e[0] == 'S':
            L_ = free if e[1] == 'free' else e[1]
            br = {0.0, L_}
            for g in GROUPS:
                if g[0] == k:
                    br.add(g[2] - BREAK)
                    br.add(g[3] + BREAK)
            us = sorted(br)
            for p, q in zip(us, us[1:]):
                n = max(1, int(round((q - p) / 4.0)))
                for i in range(1, n + 1):
                    u = p + (q - p) * i / n
                    pts.append((x + d[0] * u, y + d[1] * u))
            elems.append(('S', first, len(pts) - 1, (x, y), d, L_))
            x, y = pts[-1]
        else:
            R, a = e[1], e[2]
            s = 1.0 if a > 0 else -1.0
            cx, cy = x - s * R * math.sin(math.radians(h)), y + s * R * math.cos(math.radians(h))
            n = max(4, int(round(abs(math.radians(a)) * R / 4.0)))
            for i in range(1, n + 1):
                hh = h + a * i / n
                pts.append((cx + s * R * math.sin(math.radians(hh)), cy - s * R * math.cos(math.radians(hh))))
            elems.append(('A', first, len(pts) - 1, (cx, cy), R, a))
            h += a
            x, y = pts[-1]
    return pts, elems, h


def _solve_free():
    y0 = _turtle(0.0)[0][-1][1]
    lo, hi = 0.0, 800.0
    for _ in range(80):
        m = (lo + hi) / 2
        y = _turtle(m)[0][-1][1]
        if (y - YR[1]) * (y0 - YR[1]) > 0:
            lo = m
        else:
            hi = m
    return (lo + hi) / 2


FREE = _solve_free()
ELEMS = None


def centre_line():
    global ELEMS
    pts, ELEMS, h = _turtle(FREE)
    assert abs(pts[-1][1] - YR[1]) < 1e-6 and abs((h - 180.0) % 360.0) < 1e-6, (pts[-1], h)
    P = []

    def add(ps):
        for p in ps:
            if not P or math.hypot(p[0] - P[-1][0], p[1] - P[-1][1]) > 1e-6:
                P.append(p)

    def arc(cx, cy, r, a0, a1):
        k = max(4, int(round(abs(math.radians(a1 - a0)) * r / 4.0)))
        add([(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / k)), cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / k)))
             for i in range(k + 1)])

    add(pts)
    xe = pts[-1][0]
    assert xe > F0 + 20.0, xe
    # leg 3: the rail ends either side of the split are stations too
    k = max(1, int(round((xe - F0 - BREAK) / 4.0)))
    add([(xe + (F0 + BREAK - xe) * i / k, YR[1]) for i in range(k + 1)] + [(F0, YR[1])])
    n = 56
    add([(F0 + (F1 - F0) * i / n, YR[1] + BOW * math.sin(math.pi * i / n) ** 2) for i in range(n + 1)])
    add([(F1 - BREAK, YR[1])])
    k = int(round((F1 - BREAK - CX_CLIFF) / 4.0))
    add([(F1 - BREAK + (CX_CLIFF - F1 + BREAK) * i / k, YR[1]) for i in range(k + 1)])
    arc(CX_CLIFF, CY_CLIFF, R_CLIFF, 90.0, 270.0)
    if math.hypot(P[-1][0] - P[0][0], P[-1][1] - P[0][1]) < 1e-3:
        P.pop()
    return np.array(P), xe


C, XE = centre_line()
N = len(C)
NX = np.roll(C, -1, axis=0)
SEG = np.hypot(*(NX - C).T)
S = np.concatenate(([0.0], np.cumsum(SEG)[:-1]))
LAP = float(SEG.sum())
T = np.roll(C, -1, axis=0) - np.roll(C, 1, axis=0)
T /= np.hypot(*T.T)[:, None]
# Straights keep their exact direction to the last station (the pools' rims meet the rails square).
for e in ELEMS:
    if e[0] == 'S':
        T[e[1]:e[2] + 1] = e[4]
# The road is square across where the split leaves and rejoins: what comes before F0 and after F1 stops exactly on the
# causeway's ends (never two faces in one plane).
for _x in (F0, F1):
    T[int(np.argmin(np.hypot(C[:, 0] - _x, C[:, 1] - YR[1])))] = (-1.0, 0.0)
NL = np.stack((-T[:, 1], T[:, 0]), axis=1)   # left of travel


def find_s(x, y):
    i = int(np.argmin(np.hypot(C[:, 0] - x, C[:, 1] - y)))
    return float(S[i]), i


def s_end(k):
    """s at the last station of TRACK element k."""
    return float(S[ELEMS[k][2]])


# ---- the height along the lap
s_fa = find_s(152, YR[1])[0]         # flat from here ...
s_fb = find_s(-112, YR[1])[0]        # ... to here (the smoothing below stays outside the split)
s_top = find_s(-170, YR[1])[0]
s_flat = find_s(-300, YR[0])[0]      # the descent has run out
Z_TOP = 54.0
slope_down = Z_TOP / (LAP - s_top + s_flat)
keys = [(0.0, slope_down * s_flat), (s_flat, 0.0), (s_end(3), 0.0), (s_end(7), 5.0), (s_end(8), 7.5), (s_end(12), 12.0),
        (s_end(15), 17.5), (s_end(18), 20.5), (s_end(19), 24.0), (s_end(26), 32.0), (s_end(27), 35.0), (s_end(31), 47.0),
        (s_end(36), 51.0), (s_end(40), 49.5), (s_fa, Z_FORK), (s_fb, Z_FORK), (s_top, Z_TOP), (LAP, slope_down * s_flat)]
assert all(b[0] > a[0] for a, b in zip(keys, keys[1:])), keys
Zraw = np.interp(S, [k[0] for k in keys], [k[1] for k in keys])
fine_s = np.arange(0.0, LAP, 1.0)
fine = np.interp(fine_s, [k[0] for k in keys], [k[1] for k in keys])
HALF = 18
win = np.hanning(2 * HALF + 1)
win /= win.sum()
fine = np.convolve(np.concatenate((fine[-HALF:], fine, fine[:HALF])), win, mode="valid")
Z = np.interp(S, fine_s, fine)
Z = np.round(Z, 4)
# flat exactly where it must be
Z[(S >= s_flat + HALF + 2) & (S <= s_end(3) - HALF - 2)] = 0.0
Z[(S >= s_fa + HALF + 2) & (S <= s_fb - HALF - 2)] = Z_FORK
assert abs(float(np.interp(find_s(F0, YR[1])[0], S, Z)) - Z_FORK) < 1e-3 and abs(float(np.interp(find_s(F1, YR[1] + 0.0)[0], S, Z)) - Z_FORK) < 1e-3

i_f0 = find_s(F0, YR[1])[1]
i_f1 = find_s(F1, YR[1])[1]
assert abs(C[i_f0, 0] - F0) < 1e-6 and abs(C[i_f1, 0] - F1) < 1e-6 and i_f0 < i_f1


class Frame:
    """A straight's own axes: u along travel from its first station, v to the left."""

    def __init__(self, k):
        e = ELEMS[k]
        assert e[0] == 'S', k
        self.k, self.i0, self.i1 = k, e[1], e[2]
        self.o, self.d, self.length = e[3], e[4], e[5]
        self.s0 = float(S[self.i0])

    def w(self, u, v):
        return (self.o[0] + self.d[0] * u - self.d[1] * v, self.o[1] + self.d[1] * u + self.d[0] * v)

    def z(self, u):
        return float(np.interp(self.s0 + u, S, Z))

    def segs(self, u0, u1):
        """Segment indices (i -> i+1) of this straight whose middle lies between u0 and u1."""
        out = []
        for i in range(self.i0, self.i1):
            m = (S[i] + S[i + 1]) / 2 - self.s0
            if u0 < m < u1:
                out.append(i)
        return out


# ================================================================ which sides have rails
OPEN = {+1: np.zeros(N, bool), -1: np.zeros(N, bool)}   # OPEN[side][i]: segment i -> i+1 has no rail (side +1: left)
for k, side, u0, u1, n, d in GROUPS:
    for i in Frame(k).segs(u0 - BREAK, u1 + BREAK):
        OPEN[side][i] = True
# The split: the south side of the main road (left, heading west) is open all along it.
OPEN[+1][i_f0 - 1:i_f1 + 1] = True


# ================================================================ the hill: heights spread out from the road
def core_z(X, Y, step=2):
    """Inverse-distance blend of the road's heights (east of the massif): the hill the road was laid on."""
    X = np.asarray(X, float)
    Y = np.asarray(Y, float)
    num = np.zeros_like(X)
    den = np.zeros_like(X)
    for i in range(0, N, step):
        w = 1.0 / ((X - C[i, 0]) ** 2 + (Y - C[i, 1]) ** 2 + 36.0) ** 1.5
        num += w * Z[i]
        den += w
    return num / den


def road_dist(X, Y, step=2):
    X = np.asarray(X, float)
    Y = np.asarray(Y, float)
    d = np.full(X.shape, 1e18)
    for i in range(0, N, step):
        d = np.minimum(d, (X - C[i, 0]) ** 2 + (Y - C[i, 1]) ** 2)
    return np.sqrt(d)


# clamps for the terrain: (x, y, z limit, radius)
CLAMPS = []
for i in range(N):
    CLAMPS.append((C[i, 0], C[i, 1], Z[i] - 1.2, 14.0))

# ================================================================ road
ROAD_CHUNK = 40


def road():
    stops = [(-W, -7.5, SHOULDER), (-7.5, -7.25, LINE), (-7.25, -0.15, ROADC), (-0.15, 0.15, None), (0.15, 7.25, ROADC),
             (7.25, 7.5, LINE), (7.5, W, SHOULDER)]
    ci = 0
    for start in range(0, N, ROAD_CHUNK):
        mb = MB()
        for i in range(start, min(start + ROAD_CHUNK, N)):
            j = (i + 1) % N
            in_split = i_f0 <= i < i_f1
            for a, b, col in stops:
                # dashes along the middle
                c = col or (LINE if int(S[i] / 12.0) % 2 == 0 else ROADC)
                q = [(C[i, 0] + NL[i, 0] * a, C[i, 1] + NL[i, 1] * a), (C[j, 0] + NL[j, 0] * a, C[j, 1] + NL[j, 1] * a),
                     (C[j, 0] + NL[j, 0] * b, C[j, 1] + NL[j, 1] * b), (C[i, 0] + NL[i, 0] * b, C[i, 1] + NL[i, 1] * b)]
                if in_split:
                    # the causeway owns everything south of its north edge
                    q = L.clip_poly(q, 1, CW_N, True)
                    if len(q) < 3:
                        continue
                    mb.face([(p[0], p[1], Z_FORK) for p in q], c, hint=UP)
                else:
                    zi, zj = float(Z[i]), float(Z[j])
                    mb.face([(q[0][0], q[0][1], zi), (q[1][0], q[1][1], zj), (q[2][0], q[2][1], zj), (q[3][0], q[3][1], zi)], c, hint=UP)
        build(mb, "ROAD_%sRoad_%03d" % (PFX, ci))
        ci += 1


def causeway_south(x):
    t = min(max((F0 - x) / 15.0, 0.0), max((x - F1) / 15.0, 0.0), 1.0)
    return YR[1] - W + (CW_S - (YR[1] - W)) * t


def causeway():
    mb = MB()
    n = 44
    xs = [F0 + (F1 - F0) * i / n for i in range(n + 1)]
    for a, b in zip(xs, xs[1:]):
        ya, yb = causeway_south(a), causeway_south(b)
        cuts = [(ya, yb, ya + 0.5, yb + 0.5, LINE), (ya + 0.5, yb + 0.5, CW_N - 0.5, CW_N - 0.5, STONE), (CW_N - 0.5, CW_N - 0.5, CW_N, CW_N, LINE)]
        for y0a, y0b, y1a, y1b, col in cuts:
            mb.face([(a, y0a, Z_FORK), (b, y0b, Z_FORK), (b, y1b, Z_FORK), (a, y1a, Z_FORK)], col, hint=UP)
    build(mb, "ROAD_%sCauseway" % PFX)
    for x in xs:
        CLAMPS.append((x, YR[1], Z_FORK - 2.0, 14.0))


# ---------------------------------------------------------------- road sides and rails
def road_sides():
    # The pilasters stand proud of the balustrade's face: looks only (DECO_), so a car slides along the rail instead
    # of being stopped dead on one.
    pilasters = MB()
    """Banks below the road edges, rails and invisible walls along every side that is not open."""
    for k, start in enumerate(range(0, N, ROAD_CHUNK)):
        solid, wall = MB(), MB()
        for i in range(start, min(start + ROAD_CHUNK, N)):
            j = (i + 1) % N
            for side in (+1, -1):
                na, nb = NL[i] * side, NL[j] * side
                pa, pb = C[i], C[j]
                za, zb = float(Z[i]), float(Z[j])
                hout = (float(NL[i, 0] + NL[j, 0]) * side, float(NL[i, 1] + NL[j, 1]) * side, 0.0)
                hin = (-hout[0], -hout[1], 0.0)

                def at(o, p, n, z):
                    return (float(p[0] + n[0] * o), float(p[1] + n[1] * o), z)

                # bank (not along the split's open side where the causeway has taken the road's place)
                bank = True
                if side == +1 and i_f0 <= i < i_f1:
                    bank = at(W, pa, na, 0)[1] > CW_N + 1e-3 and at(W, pb, nb, 0)[1] > CW_N + 1e-3
                if bank:
                    solid.face([at(W, pa, na, za), at(W, pb, nb, zb), at(W, pb, nb, zb - 6.0), at(W, pa, na, za - 6.0)], CREAM2, hint=hout)
                if OPEN[side][i]:
                    continue
                oi, oo = W - 0.05, W + 0.6
                mid = 0.6
                top = RAIL_H
                solid.face([at(oi, pa, na, za - 0.25), at(oi, pb, nb, zb - 0.25), at(oi, pb, nb, zb + mid), at(oi, pa, na, za + mid)], STONE, hint=hin)
                solid.face([at(oi, pa, na, za + mid), at(oi, pb, nb, zb + mid), at(oi, pb, nb, zb + top), at(oi, pa, na, za + top)], CREAM, hint=hin)
                solid.face([at(oi, pa, na, za + top), at(oi, pb, nb, zb + top), at(oo, pb, nb, zb + top), at(oo, pa, na, za + top)], WHITE, hint=UP)
                solid.face([at(oo, pa, na, za - 0.8), at(oo, pb, nb, zb - 0.8), at(oo, pb, nb, zb + top), at(oo, pa, na, za + top)], CREAM2, hint=hout)
                # the ends of a run
                ih = (i - 1) % N
                if OPEN[side][ih]:
                    d = (float(-T[i, 0]), float(-T[i, 1]), 0.0)
                    solid.face([at(oi, pa, na, za - 0.8), at(oo, pa, na, za - 0.8), at(oo, pa, na, za + top), at(oi, pa, na, za + top)], WHITE, hint=d)
                if OPEN[side][j]:
                    d = (float(T[j, 0]), float(T[j, 1]), 0.0)
                    solid.face([at(oi, pb, nb, zb - 0.8), at(oo, pb, nb, zb - 0.8), at(oo, pb, nb, zb + top), at(oi, pb, nb, zb + top)], WHITE, hint=d)
                # a pilaster now and then
                if i % 6 == 0:
                    c = (pa + pb) / 2
                    tv = T[i]
                    nn = na
                    zc = (za + zb) / 2
                    hw = 0.45
                    corners = [(W - 0.15, -hw), (W + 0.72, -hw), (W + 0.72, hw), (W - 0.15, hw)]
                    pts = [(float(c[0] + nn[0] * o + tv[0] * a), float(c[1] + nn[1] * o + tv[1] * a)) for o, a in corners]
                    zt = zc + top + 0.32
                    zbot = zc + top - 0.3
                    pilasters.face([(p[0], p[1], zt) for p in pts], WHITE, hint=UP)
                    for m in range(4):
                        a, b = pts[m], pts[(m + 1) % 4]
                        mx, my = (a[0] + b[0]) / 2 - c[0], (a[1] + b[1]) / 2 - c[1]
                        ctr = (float(c[0] + nn[0] * (W + 0.285)), float(c[1] + nn[1] * (W + 0.285)))
                        pilasters.face([(a[0], a[1], zbot), (b[0], b[1], zbot), (b[0], b[1], zt), (a[0], a[1], zt)], STONE,
                                   hint=((a[0] + b[0]) / 2 - ctr[0], (a[1] + b[1]) / 2 - ctr[1], 0.0))
                # the invisible wall
                wi, wo = W + 0.75, W + 1.15
                zl, zh = -1.0, WALL_H
                wall.face([at(wi, pa, na, za + zl), at(wi, pb, nb, zb + zl), at(wi, pb, nb, zb + zh), at(wi, pa, na, za + zh)], STONE, hint=hin)
                wall.face([at(wo, pa, na, za + zl), at(wo, pb, nb, zb + zl), at(wo, pb, nb, zb + zh), at(wo, pa, na, za + zh)], STONE, hint=hout)
                wall.face([at(wi, pa, na, za + zh), at(wi, pb, nb, zb + zh), at(wo, pb, nb, zb + zh), at(wo, pa, na, za + zh)], STONE, hint=UP)
        build(solid, "SOLID_%sRoadSide_%03d" % (PFX, k))
        build(wall, "COL_%sWall_%03d" % (PFX, k))
    build(pilasters, "DECO_%sPilasters" % PFX)


# ================================================================ pools
POOLS = []     # outlines for the Soaked check: (z of the water, [(x, y) ...])
STEAM = []     # (x, y, z)
GLINTS = []
pool_water, pool_bed, pool_rim, pool_wall = MB(), MB(), MB(), MB()


def scallop(x, seed):
    return LOBE * abs(math.sin(math.pi * (x + seed) / 11.0))


def rim_run(pts, ztops, zbed, zdrop, curtain_seed=0):
    """A rim wall along an open polyline whose outside is to its left: its inner face is on the polyline.
    ztops[j] is segment j's top."""
    out = L.offset_path(pts, RIM)
    m = len(pts)
    for j in range(m - 1):
        a, b, oa, ob = pts[j], pts[j + 1], out[j], out[j + 1]
        zt = ztops[j]
        dx, dy = b[0] - a[0], b[1] - a[1]
        l = math.hypot(dx, dy) or 1.0
        nx, ny = -dy / l, dx / l      # left: out of the water
        pool_rim.face([(a[0], a[1], zbed), (b[0], b[1], zbed), (b[0], b[1], zt), (a[0], a[1], zt)], CREAM, hint=(-nx, -ny, 0))
        pool_rim.face([(a[0], a[1], zt), (b[0], b[1], zt), (ob[0], ob[1], zt), (oa[0], oa[1], zt)], WHITE, hint=UP)
        col = CURTAINS[(j * 7 + curtain_seed) % len(CURTAINS)]
        pool_rim.face([(oa[0], oa[1], zdrop), (ob[0], ob[1], zdrop), (ob[0], ob[1], zt), (oa[0], oa[1], zt)], col, hint=(nx, ny, 0))
        if j > 0 and abs(ztops[j - 1] - zt) > 1e-6:
            lo, hi = sorted((ztops[j - 1], zt))
            # the step between a low dam and a tall rim, facing along the low one
            pa = pts[j - 1] if ztops[j - 1] < zt else pts[j + 1]
            pool_rim.face([(a[0], a[1], lo), (oa[0], oa[1], lo), (oa[0], oa[1], hi), (a[0], a[1], hi)], CREAM,
                          hint=(pa[0] - a[0], pa[1] - a[1], 0))
    # the ends
    for j, n_ in ((0, 1), (m - 1, m - 2)):
        a, oa, b = pts[j], out[j], pts[n_]
        zt = ztops[0] if j == 0 else ztops[-1]
        pool_rim.face([(a[0], a[1], zdrop), (oa[0], oa[1], zdrop), (oa[0], oa[1], zt), (a[0], a[1], zt)], CREAM2,
                      hint=(a[0] - b[0], a[1] - b[1], 0))


def strip(xs, yin, yout, zw, zbed):
    for a, b in zip(xs, xs[1:]):
        pool_water.face([(a, yin(a), zw), (b, yin(b), zw), (b, yout(b), zw), (a, yout(a), zw)], WATERS[0], hint=UP)
        pool_bed.face([(a, yin(a), zbed), (b, yin(b), zbed), (b, yout(b), zbed), (a, yout(a), zbed)], STONE, hint=UP)


def walled(pts, zlo, zhi):
    """The invisible wall round a pool group, along an open polyline."""
    out = L.offset_path(pts, 0.4)
    for j in range(len(pts) - 1):
        a, b, oa, ob = pts[j], pts[j + 1], out[j], out[j + 1]
        dx, dy = b[0] - a[0], b[1] - a[1]
        l = math.hypot(dx, dy) or 1.0
        nx, ny = -dy / l, dx / l
        pool_wall.face([(a[0], a[1], zlo), (b[0], b[1], zlo), (b[0], b[1], zhi), (a[0], a[1], zhi)], STONE, hint=(-nx, -ny, 0))
        pool_wall.face([(oa[0], oa[1], zlo), (ob[0], ob[1], zlo), (ob[0], ob[1], zhi), (oa[0], oa[1], zhi)], STONE, hint=(nx, ny, 0))
        pool_wall.face([(a[0], a[1], zhi), (b[0], b[1], zhi), (ob[0], ob[1], zhi), (oa[0], oa[1], zhi)], STONE, hint=UP)


def side_pools():
    for g, (k, side, ua, ub, count, depth) in enumerate(GROUPS):
        fr = Frame(k)
        W2 = fr.w
        vedge = side * W
        vcore = vedge + side * depth
        gap = 2.0
        wid = (ub - ua - gap * (count - 1)) / count
        # uphill beside the road: a short curtain under the rim (the hill hides the rest); downhill a tall one
        um = (ua + ub) / 2
        mx, my = W2(um, vcore + side * 8.0)
        uphill = float(core_z(np.array([mx]), np.array([my]))[0]) > fr.z(um) + 3.0
        zmin = 1e9
        zmax = -1e9
        for p in range(count):
            u0 = ua + p * (wid + gap)
            u1 = u0 + wid
            za, zb = fr.z(u0), fr.z(u1)
            lo, hi = min(za, zb), max(za, zb)
            zw = round(lo - 0.3, 3)
            zbed = zw - 0.45
            zdrop = zbed - 8.0 if uphill else zbed - 24.0
            zmin, zmax = min(zmin, zbed), max(zmax, hi)
            ztall = zw + 0.3 + (hi - lo) + RAIL_H + 0.04   # a hair over the rail that ends in it
            zlow = zw + 0.35
            n = max(4, int(round(wid / 3.0)))
            us = [u0 + (u1 - u0) * i / n for i in range(n + 1)]
            seed = 3.0 * p + g

            def vout(u, vc=vcore, sd=seed, ws=side, a0=u0, a1=u1):
                # the lobes fade at the ends, where the rim's corners stand
                f = min(1.0, (u - a0) / 3.0, (a1 - u) / 3.0)
                return vc + ws * scallop(u, sd) * max(f, 0.0)

            for a, b in zip(us, us[1:]):
                q = [W2(a, vedge), W2(b, vedge), W2(b, vout(b)), W2(a, vout(a))]
                if side < 0:
                    q = q[::-1]
                pool_water.face([(x, y, zw) for x, y in q], WATERS[0], hint=UP)
                pool_bed.face([(x, y, zbed) for x, y in q], STONE, hint=UP)
            vfar = vcore + side * (LOBE + 0.2)
            POOLS.append((zw, [W2(u0, vedge), W2(u1, vedge), W2(u1, vfar), W2(u0, vfar)]))
            # the rim: outside to the left of its own direction
            outer = [(u, vout(u)) for u in us]
            if side > 0:
                lpts = [(u0, vedge + 0.02)] + outer + [(u1, vedge + 0.02)]
            else:
                lpts = [(u1, vedge - 0.02)] + list(reversed(outer)) + [(u0, vedge - 0.02)]
            first_end = (p == 0) if side > 0 else (p == count - 1)
            last_end = (p == count - 1) if side > 0 else (p == 0)
            ztops = [ztall] * (len(lpts) - 1)
            ztops[0] = ztall if first_end else zlow
            ztops[-1] = ztall if last_end else zlow
            rim_run([W2(u, v) for u, v in lpts], ztops, zbed - 0.1, zdrop, seed_int(g, p))
            cx, cy = W2((u0 + u1) / 2, (vedge + vcore) / 2)
            STEAM.append((cx, cy, zw + 0.5))
            gx, gy = W2((u0 + u1) / 2 - wid * 0.25, (vedge + vcore) / 2 + side * 3.0)
            GLINTS.append((gx, gy, zw + 0.04))
            gx, gy = W2((u0 + u1) / 2 + wid * 0.2, (vedge + vcore) / 2 - side * 2.0)
            GLINTS.append((gx, gy, zw + 0.04))
            for su in np.linspace(u0, u1, 4):
                for sv in np.linspace(vedge, vcore + side * LOBE, 4):
                    sx, sy = W2(float(su), float(sv))
                    CLAMPS.append((sx, sy, zdrop - 2.0 if uphill else zbed - 3.0, 9.0))
        # the invisible wall round the group
        vbey = vcore + side * (LOBE + RIM + 0.3)
        m = BREAK + 0.85
        if side > 0:
            lpts = [(ua - m, vedge + 0.02), (ua - m, vbey), (ub + m, vbey), (ub + m, vedge + 0.02)]
        else:
            lpts = [(ub + m, vedge - 0.02), (ub + m, vbey), (ua - m, vbey), (ua - m, vedge - 0.02)]
        walled([W2(u, v) for u, v in lpts], zmin - 1.0, zmax + WALL_H + 0.5)
        INFO.setdefault("groups", []).append({"element": k, "side": side, "uphill": bool(uphill), "z": round(fr.z(um), 2)})


def seed_int(g, p):
    return g * 3 + p * 5


def split_pools():
    """The lens inside the main road's bow, and the long pool south of the causeway."""
    zw = Z_FORK - 0.3
    zbed = zw - 0.45
    # south of the causeway
    n = 76
    xs = [F0 + (F1 - F0) * i / n for i in range(n + 1)]
    ycore = -74.0

    def yout(x):
        f = min(1.0, (F0 - x) / 3.0, (x - F1) / 3.0)
        return ycore - scallop(x, 2.0) * max(f, 0.0)

    strip(xs, causeway_south, yout, zw, zbed)
    # heading west along the south edge the outside (south) is on the left
    pts = [(F0, causeway_south(F0) - 0.02)] + [(x, yout(x)) for x in xs] + [(F1, causeway_south(F1) - 0.02)]
    ztall = zw + 0.3 + RAIL_H + 0.04
    rim_run(pts, [ztall] * (len(pts) - 1), zbed - 0.1, zbed - 10.0, 11)
    POOLS.append((zw, [(F0, causeway_south(F0)), (F0 - 15, CW_S), (F1 + 15, CW_S), (F1, causeway_south(F1)), (F1, ycore - LOBE - 0.2), (F0, ycore - LOBE - 0.2)]))
    # banks along the causeway, both edges
    bank = pool_rim
    for a, b in zip(xs, xs[1:]):
        bank.face([(a, causeway_south(a), Z_FORK), (b, causeway_south(b), Z_FORK), (b, causeway_south(b), zbed - 0.5), (a, causeway_south(a), zbed - 0.5)], CREAM2, hint=(0, -1, 0))
        bank.face([(a, CW_N, Z_FORK), (b, CW_N, Z_FORK), (b, CW_N, zbed - 0.5), (a, CW_N, zbed - 0.5)], CREAM2, hint=(0, 1, 0))
    m = BREAK + 0.85
    ybey = ycore - LOBE - RIM - 0.3
    walled([(F0 + m, YR[1] - W - 0.02), (F0 + m, ybey), (F1 - m, ybey), (F1 - m, YR[1] - W - 0.02)], zbed - 1.0, Z_FORK + WALL_H + 0.5)
    for x in np.linspace(F0, F1, 24):
        for y in np.linspace(-58.0, ycore - LOBE, 5):
            CLAMPS.append((float(x), float(y), zbed - 13.0, 9.0))

    # the lens: between the causeway's north edge and the bow's south edge
    edge = []
    for i in range(i_f0, i_f1 + 1):
        edge.append((float(C[i, 0] + NL[i, 0] * W), float(C[i, 1] + NL[i, 1] * W)))
    lens = []
    for a, b in zip(edge, edge[1:]):
        if a[1] < CW_N <= b[1]:
            t = (CW_N - a[1]) / (b[1] - a[1])
            lens.append((a[0] + (b[0] - a[0]) * t, CW_N))
        if b[1] >= CW_N and (a[1] >= CW_N or lens):
            lens.append(b)
        if a[1] >= CW_N > b[1]:
            t = (CW_N - a[1]) / (b[1] - a[1])
            lens[-1] = (a[0] + (b[0] - a[0]) * t, CW_N)
    lens = [p for p in lens if p[1] >= CW_N - 1e-6]
    for a, b in zip(lens, lens[1:]):
        for z, mb, col in ((zw, pool_water, WATERS[0]), (zbed, pool_bed, STONE)):
            q = [(a[0], CW_N, z), (b[0], CW_N, z), (b[0], b[1], z), (a[0], a[1], z)]
            mb.face(q, col, hint=UP)
    POOLS.append((zw, [lens[0]] + lens[2:-2:3] + [lens[-1]]))
    for p in lens[::4]:
        CLAMPS.append((p[0], (p[1] + CW_N) / 2, zbed - 2.0, 18.0))
    INFO["lens"] = {"points": len(lens), "x": [round(lens[0][0], 1), round(lens[-1][0], 1)], "north": round(max(p[1] for p in lens), 1)}

    # steam, glints
    for x in np.linspace(F0 - 25, F1 + 25, 6):
        STEAM.append((float(x), -66.0, zw + 0.5))
    # in the lens, clear of the bow's road (its south edge is north of y -34 between these) and of the island
    for x in (55.0, 40.0, -5.0, -30.0):
        STEAM.append((x, -37.0, zw + 0.5))
    for x in np.linspace(F0 - 18, F1 + 18, 10):
        GLINTS.append((float(x), -63.0 - 4.0 * math.sin(float(x)), zw + 0.04))
    for x in np.linspace(60.0, -35.0, 7):
        GLINTS.append((float(x), -39.5 + 2.0 * math.sin(float(x) * 0.7), zw + 0.04))
    return zw, zbed


# ================================================================ terraces: flat steps with white rims and pools
# Height bands of a continuous field: each triangle is cut along the field's iso lines. A band's downhill part is the
# raised white rim, the rest holds water or lies dry; vertical curtains between the bands.
def clip_iso(poly, idx, val, keep_greater):
    out = []
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        ina = a[idx] >= val if keep_greater else a[idx] <= val
        inb = b[idx] >= val if keep_greater else b[idx] <= val
        if ina:
            out.append(a)
        if ina != inb:
            t = (val - a[idx]) / (b[idx] - a[idx])
            out.append(tuple(a[k] + (b[k] - a[k]) * t for k in range(len(a))))
    return out


def iso_segment(tri, val):
    pts = []
    for i in range(3):
        a, b = tri[i], tri[(i + 1) % 3]
        if (a[2] - val) * (b[2] - val) < 0:
            t = (val - a[2]) / (b[2] - a[2])
            pts.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return pts if len(pts) == 2 else None


def tri_gradient(tri):
    (x0, y0, h0), (x1, y1, h1), (x2, y2, h2) = [t[:3] for t in tri]
    d = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
    if abs(d) < 1e-9:
        return (0.0, 0.0)
    return (((h1 - h0) * (y2 - y0) - (h2 - h0) * (y1 - y0)) / d, ((h2 - h0) * (x1 - x0) - (h1 - h0) * (x2 - x0)) / d)


def terrace_patch(name, xs, ys, H, M, dz, F=None, chunk=90.0, rim_t=0.18, lit=True):
    """xs, ys: the grid; H[iy, ix] height / dz with the scallop noise; M water mask (>=0 water); F clip field (>=0 kept)."""
    RIMH, WATH = 0.22, 0.08
    land, water = {}, {}

    def bucket(store, cx, cy):
        key = (int(math.floor(cx / chunk)), int(math.floor(cy / chunk)))
        if key not in store:
            store[key] = MB()
        return store[key]

    F = F if F is not None else np.ones_like(H)
    for iy in range(len(ys) - 1):
        for ix in range(len(xs) - 1):
            fv = (F[iy, ix], F[iy, ix + 1], F[iy + 1, ix + 1], F[iy + 1, ix])
            if max(fv) < 0:
                continue
            v = lambda jy, jx: (xs[jx], ys[jy], float(H[jy, jx]), float(M[jy, jx]), float(F[jy, jx]))
            a, b, c, d = v(iy, ix), v(iy, ix + 1), v(iy + 1, ix + 1), v(iy + 1, ix)
            tris = [(a, b, c), (a, c, d)] if (ix + iy) % 2 == 0 else [(a, b, d), (b, c, d)]
            for tri in tris:
                poly0 = list(tri)
                if min(p[4] for p in poly0) < 0:
                    poly0 = clip_iso(poly0, 4, 0.0, True)
                    if len(poly0) < 3:
                        continue
                cx = sum(p[0] for p in poly0) / len(poly0)
                cy = sum(p[1] for p in poly0) / len(poly0)
                mb, wb = bucket(land, cx, cy), bucket(water, cx, cy)
                hs = [p[2] for p in poly0]
                L0, L1 = int(math.floor(min(hs))), int(math.floor(max(hs)))
                grad = tri_gradient(tri)
                gl = math.hypot(*grad)
                gdir = (grad[0] / gl, grad[1] / gl) if gl > 1e-9 else (0.0, 1.0)
                for band in range(L0, L1 + 1):
                    poly = clip_iso(poly0, 2, float(band), True)
                    if len(poly) >= 3:
                        poly = clip_iso(poly, 2, float(band + 1), False)
                    if len(poly) < 3:
                        continue
                    z_rim = band * dz + RIMH
                    z_wat = band * dz + WATH
                    rim = clip_iso(poly, 2, band + rim_t, False)
                    if len(rim) >= 3:
                        mb.face([(p[0], p[1], z_rim) for p in rim], WHITE, hint=UP)
                    pool = clip_iso(poly, 2, band + rim_t, True)
                    if len(pool) >= 3:
                        wet = clip_iso(pool, 3, 0.0, True)
                        dry = clip_iso(pool, 3, 0.0, False)
                        h = abs(band * 2654435761) >> 7
                        if len(wet) >= 3:
                            wb.face([(p[0], p[1], z_wat) for p in wet], WATERS[h % len(WATERS)], hint=UP)
                        if len(dry) >= 3:
                            mb.face([(p[0], p[1], z_wat) for p in dry], CURTAINS[h % len(CURTAINS)], hint=UP)
                    # the rim's inside, facing the water
                    seg = iso_segment(tri, band + rim_t)
                    if seg:
                        q = [(seg[0][0], seg[0][1], z_wat), (seg[1][0], seg[1][1], z_wat), (seg[1][0], seg[1][1], z_rim), (seg[0][0], seg[0][1], z_rim)]
                        if min(p[4] for p in tri) >= 0 or (F is not None and _inside(seg, tri)):
                            mb.face(q, CREAM, hint=(gdir[0], gdir[1], 0))
                    # the curtain up to the next band, facing downhill
                    seg = iso_segment(tri, band + 1.0)
                    if seg and min(hs) < band + 1.0 < max(hs):
                        if min(p[4] for p in tri) >= 0 or _inside(seg, tri):
                            z_top = (band + 1) * dz + RIMH
                            col = CURTAINS[int(abs(seg[0][0] * 0.37 + seg[0][1] * 0.21)) % len(CURTAINS)]
                            mb.face([(seg[0][0], seg[0][1], z_wat), (seg[1][0], seg[1][1], z_wat), (seg[1][0], seg[1][1], z_top), (seg[0][0], seg[0][1], z_top)],
                                    col, hint=(-gdir[0], -gdir[1], 0))
    k = 0
    for key in sorted(land):
        build(land[key], "BLD_%s%s_%02d" % (PFX, name, k))
        k += 1
    k = 0
    for key in sorted(water):
        if water[key].bm.faces:
            build(water[key], "WATER_%s%sWater_%02d" % (PFX, name, k))
            k += 1
        else:
            water[key].bm.free()


def _inside(seg, tri):
    """Both ends of a segment on the kept side of the clip field (F is linear in the triangle: test by barycentrics)."""
    (x0, y0), (x1, y1), (x2, y2) = [(t[0], t[1]) for t in tri]
    d = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
    if abs(d) < 1e-9:
        return False
    for p in seg:
        l0 = ((y1 - y2) * (p[0] - x2) + (x2 - x1) * (p[1] - y2)) / d
        l1 = ((y2 - y0) * (p[0] - x2) + (x0 - x2) * (p[1] - y2)) / d
        l2 = 1 - l0 - l1
        if l0 * tri[0][4] + l1 * tri[1][4] + l2 * tri[2][4] < 0:
            return False
    return True


def apply_clamps(X, Y, Z_, extra=0.0):
    for (cx, cy, zl, r) in CLAMPS:
        rr = r + extra
        ix0 = np.searchsorted(X[0, :], cx - rr)
        ix1 = np.searchsorted(X[0, :], cx + rr)
        iy0 = np.searchsorted(Y[:, 0], cy - rr)
        iy1 = np.searchsorted(Y[:, 0], cy + rr)
        if ix0 >= ix1 or iy0 >= iy1:
            continue
        sub = (X[iy0:iy1, ix0:ix1] - cx) ** 2 + (Y[iy0:iy1, ix0:ix1] - cy) ** 2 < rr * rr
        Z_[iy0:iy1, ix0:ix1] = np.where(sub, np.minimum(Z_[iy0:iy1, ix0:ix1], zl), Z_[iy0:iy1, ix0:ix1])


# ---------------------------------------------------------------- the hill's terraces, along the road east of the massif
CORE_X = (-225.0, 700.0)
CORE_Y = (-400.0, 270.0)
TERR_R = 110.0              # terraces this far from the road's middle; the land beyond


def core_clip(X, Y):
    """>= 0 where the terraces are: in the box, near the road, not south of the start (the meadow with the flags)."""
    X = np.asarray(X, float)
    Y = np.asarray(Y, float)
    rect = np.minimum(np.minimum(X - CORE_X[0], CORE_X[1] - X), np.minimum(Y - CORE_Y[0], CORE_Y[1] - Y))
    meadow = np.maximum(X + 40.0, Y + 266.0)
    return np.minimum(np.minimum(rect, meadow), TERR_R - road_dist(X, Y))


def core_terraces():
    dz = 2.4
    xs = np.arange(CORE_X[0], CORE_X[1] + 0.1, 6.0)
    ys = np.arange(CORE_Y[0], CORE_Y[1] + 0.1, 6.0)
    X, Y = np.meshgrid(xs, ys)
    Zc = core_z(X, Y)
    apply_clamps(X, Y, Zc)
    F = core_clip(X, Y)
    H = Zc / dz + 0.32 * noise2(X, Y) - 0.32
    M = np.sin(X / 31.0 + Y / 17.0) + np.sin(Y / 41.0 - X / 23.0) + 0.75
    terrace_patch("Terrace", [float(v) for v in xs], [float(v) for v in ys], H, M, dz, F=F)


# ---------------------------------------------------------------- the cliff massif inside the descent
MASSIF_E = -226.0


def massif_f(X, Y):
    """Signed distance to the wall behind the road's inner rail (>= 0: inside the massif)."""
    east = MASSIF_E - X
    rows = np.minimum(Y - (YR[0] + W + 1.6), (YR[1] - W - 1.6) - Y)
    rect = np.minimum(east, rows)
    d = np.hypot(X - CX_CLIFF, Y - CY_CLIFF)
    circle = (R_CLIFF - W - 1.6) - d
    return np.where(X >= CX_CLIFF, rect, circle)


def massif_z(X, Y):
    sel = [i for i in range(N) if S[i] >= s_top - 60 or S[i] <= s_flat + 90]
    px, py, pz = C[sel, 0], C[sel, 1], Z[sel]
    d = np.full(X.shape, 1e9)
    zn = np.zeros_like(X)
    for x, y, z in zip(px, py, pz):
        dd = (X - x) ** 2 + (Y - y) ** 2
        m = dd < d
        d = np.where(m, dd, d)
        zn = np.where(m, z, zn)
    d = np.sqrt(d)
    return np.minimum(68.0, zn + 8.0 + np.maximum(0.0, d - 9.6) * 1.15)


def massif():
    dz = 4.5
    xs = np.arange(-570.0, MASSIF_E + 10.1, 9.0)
    ys = np.arange(-262.0, -40.0, 9.0)
    X, Y = np.meshgrid(xs, ys)
    F = massif_f(X, Y)
    Zm = massif_z(X, Y)
    H = Zm / dz + 0.3 * noise2(X * 0.7, Y * 0.7)
    M = np.sin(X / 37.0 + Y / 21.0) + np.sin(Y / 47.0 - X / 29.0) - 0.15
    terrace_patch("Cliff", [float(v) for v in xs], [float(v) for v in ys], H, M, dz, F=F, rim_t=0.12)

    # the white wall behind the rail along the descent, fluted, its top ragged
    wall = MB()
    sel = [i for i in range(N) if S[i] >= find_s(-226.0, YR[1])[0] - 1 or S[i] <= find_s(-226.0, YR[0])[0] + 1]
    # in driving order, from the east end on leg 3 round to the east end on the bottom straight
    sel = [i for i in sel if S[i] >= s_top] + [i for i in sel if S[i] < s_top]
    rng = random.Random(7)
    prev = None
    for k, i in enumerate(sel):
        off = W + 0.95 + 0.6 * ((k * 5) % 3) / 2.0
        p = (float(C[i, 0] + NL[i, 0] * off), float(C[i, 1] + NL[i, 1] * off))
        zb = float(Z[i]) - 2.0
        zt = float(Z[i]) + 7.0 + rng.uniform(0.0, 3.5) + 2.5 * math.sin(k * 0.21)
        band = float(Z[i]) + 3.0 + rng.uniform(-0.5, 0.5)
        if prev:
            pp, pzb, pzt, pband = prev
            hint = (float(-NL[i, 0]), float(-NL[i, 1]), 0.0)
            col = CURTAINS[(k * 3) % len(CURTAINS)]
            wall.face([(pp[0], pp[1], pzb), (p[0], p[1], zb), (p[0], p[1], band), (pp[0], pp[1], pband)], STONE, hint=hint)
            wall.face([(pp[0], pp[1], pband), (p[0], p[1], band), (p[0], p[1], zt), (pp[0], pp[1], pzt)], col, hint=hint)
        prev = (p, zb, zt, band)
    build(wall, "BLD_%sCliffWall" % PFX)

    # the massif's east face, seen behind the west hairpin
    face = MB()
    ysf = np.arange(YR[0] + W + 1.6, YR[1] - W - 1.6, 8.0)
    Xf = np.full_like(ysf, MASSIF_E)
    zf = massif_z(Xf[None, :], ysf[None, :])[0]
    for k in range(len(ysf) - 1):
        col = CURTAINS[(k * 5) % len(CURTAINS)]
        xa = MASSIF_E + (0.8 if k % 2 else 0.0)
        xb = MASSIF_E + (0.0 if k % 2 else 0.8)
        za, zb = float(zf[k]) + 0.6, float(zf[k + 1]) + 0.6
        face.face([(xa, float(ysf[k]), -10.0), (xb, float(ysf[k + 1]), -10.0), (xb, float(ysf[k + 1]), zb), (xa, float(ysf[k]), za)], col, hint=(1, 0, 0))
    build(face, "BLD_%sCliffFace" % PFX)


# ---------------------------------------------------------------- the land round it all
RIDGE_Y = [-400.0, -260.0, -190.0, -120.0, -50.0, 60.0, 180.0, 400.0]
RIDGE_Z = [-5.0, -3.0, 6.0, 30.0, 48.0, 60.0, 42.0, -5.0]
CENTRE = (-170.0, -150.0)


def land_z(X, Y):
    n = 0.5 * (np.sin(X / 47.0 + np.sin(Y / 61.0)) + np.sin(Y / 53.0 + X / 83.0))
    meadow = -5.0 + 1.6 * n
    g1 = smooth(-300.0, -470.0, X)
    g2 = smooth(-230.0, -300.0, X) * smooth(-30.0, 40.0, Y)
    g = np.maximum(g1, g2)
    base = lerp(meadow, -34.0 + 3.0 * n, g)
    ridge = np.interp(Y, RIDGE_Y, RIDGE_Z)
    fade_e = 1.0 - smooth(600.0, 800.0, X)
    fade_w = smooth(-340.0, -225.0, X)
    hill = -5.0 + (ridge + 5.0) * fade_e * fade_w
    base = np.maximum(base, hill)
    # the far side rises to the hills
    r = np.hypot(X - CENTRE[0], Y - CENTRE[1])
    base = base + smooth(880.0, 1020.0, r) * (np.maximum(0.0, 22.0 - base) + 6.0 * n)
    return base


def land():
    xs = np.arange(-1200.0, 860.1, 20.0)
    ys = np.arange(-1180.0, 880.1, 20.0)
    X, Y = np.meshgrid(xs, ys)
    Zl = land_z(X, Y)
    # the road's fill: it stands on a shelf, the slope falling away from its edge
    near_d = np.full(X.shape, 1e9)
    near_z = np.zeros_like(X)
    for i in range(0, N, 2):
        dd = (X - C[i, 0]) ** 2 + (Y - C[i, 1]) ** 2
        m = dd < near_d
        near_d = np.where(m, dd, near_d)
        near_z = np.where(m, Z[i], near_z)
    near_d = np.sqrt(near_d)
    fill = near_z - 1.6 - np.maximum(0.0, near_d - 16.0) * 0.8
    Zl = np.where(near_d < 120.0, np.maximum(Zl, fill), Zl)
    # under the terraces: just under their edge, lower further in; outside them it eases back to the land in 100 m
    Fc = core_clip(X, Y)
    near_core = Fc > -100.0
    cz = np.where(near_core, core_z(np.where(near_core, X, 0.0), np.where(near_core, Y, 0.0)), 0.0)
    Zl = np.where(near_core, lerp(cz - 1.0 - 4.0 * smooth(0.0, 30.0, Fc), Zl, smooth(0.0, 100.0, -Fc)), Zl)
    # below the road wherever a triangle could reach under it
    Zl = np.where(near_d < 30.0, np.minimum(Zl, near_z - 1.6), Zl)
    # under the massif: lower still (out of sight)
    Zl = np.where(massif_f(X, Y) > 0.0, np.minimum(Zl, -12.0), Zl)
    apply_clamps(X, Y, Zl, extra=12.0)

    def colour(zc, x, y, steep):
        if zc < -24.5:
            return "e6d3a8"
        if steep > 0.55:
            return "9e9c94" if (int(x) // 40 + int(y) // 40) % 2 else "8d8478"
        if zc > 12.0:
            return ("cfc8b6", "d9c79e", "b5a784")[(int(x) // 60 + int(y) // 40) % 3]
        return ("8fc35a", "6fa84a", "c8d88a", "9db08a", "a38d3e")[(int(x) // 60 * 3 + int(y) // 60 * 7) % 5]

    chunks = {}
    for iy in range(len(ys) - 1):
        for ix in range(len(xs) - 1):
            xa, xb, ya, yb = float(xs[ix]), float(xs[ix + 1]), float(ys[iy]), float(ys[iy + 1])
            if min(Fc[iy, ix], Fc[iy, ix + 1], Fc[iy + 1, ix], Fc[iy + 1, ix + 1]) > 14.0:
                continue
            # cut the far corners (behind the far hills) to save triangles
            if math.hypot((xa + xb) / 2 - CENTRE[0], (ya + yb) / 2 - CENTRE[1]) > 1090.0:
                continue
            key = (int(math.floor(xa / 400.0)), int(math.floor(ya / 400.0)))
            mb = chunks.setdefault(key, MB())
            pts = [(xa, ya, float(Zl[iy, ix])), (xb, ya, float(Zl[iy, ix + 1])), (xb, yb, float(Zl[iy + 1, ix + 1])), (xa, yb, float(Zl[iy + 1, ix]))]
            tris = [(pts[0], pts[1], pts[2]), (pts[0], pts[2], pts[3])] if (ix + iy) % 2 == 0 else [(pts[0], pts[1], pts[3]), (pts[1], pts[2], pts[3])]
            for t in tris:
                zc = sum(p[2] for p in t) / 3
                e = max(abs(t[0][2] - t[1][2]), abs(t[1][2] - t[2][2]), abs(t[0][2] - t[2][2])) / 20.0
                mb.face(t, colour(zc, xa, ya, e), hint=UP)
    for k, key in enumerate(sorted(chunks)):
        build(chunks[key], "BLD_%sLand_%02d" % (PFX, k))

    # the lake in the gorge
    lake = MB()
    lake.face([(-1110.0, -1000.0, -26.0), (-250.0, -1000.0, -26.0), (-250.0, 700.0, -26.0), (-1110.0, 700.0, -26.0)], WATERS[0], hint=UP)
    build(lake, "WATER_%sLake" % PFX)

    # the far hills, a ring round everything
    far = MB()
    ring = 64
    rng = random.Random(3)
    peak = [rng.uniform(90.0, 190.0) + 50.0 * math.sin(i * 0.41) for i in range(ring)]
    rad = [(1040.0, lambda z: 18.0), (1110.0, lambda z: z * 0.55), (1190.0, lambda z: z), (1300.0, lambda z: z * 0.55)]
    cols = ("b5a784", "a38d3e", "8d8770", "5f7a6b")
    for i in range(ring):
        j = (i + 1) % ring
        for k in range(len(rad) - 1):
            ai, aj = 2 * math.pi * i / ring, 2 * math.pi * j / ring
            r0, f0 = rad[k]
            r1, f1 = rad[k + 1]
            q = [(CENTRE[0] + r0 * math.cos(ai), CENTRE[1] + r0 * math.sin(ai), f0(peak[i])),
                 (CENTRE[0] + r0 * math.cos(aj), CENTRE[1] + r0 * math.sin(aj), f0(peak[j])),
                 (CENTRE[0] + r1 * math.cos(aj), CENTRE[1] + r1 * math.sin(aj), f1(peak[j])),
                 (CENTRE[0] + r1 * math.cos(ai), CENTRE[1] + r1 * math.sin(ai), f1(peak[i]))]
            far.face(q, cols[k], away=(CENTRE[0], CENTRE[1], 3000.0) if False else None, hint=(-math.cos(ai), -math.sin(ai), 0.6) if k < 2 else UP)
    build(far, "BLD_%sFarHills" % PFX)
    return Zl, xs, ys


def land_height(Zl, xs, ys, x, y):
    ix = int(np.clip(np.searchsorted(xs, x) - 1, 0, len(xs) - 2))
    iy = int(np.clip(np.searchsorted(ys, y) - 1, 0, len(ys) - 2))
    tx, ty = (x - xs[ix]) / (xs[ix + 1] - xs[ix]), (y - ys[iy]) / (ys[iy + 1] - ys[iy])
    return float(lerp(lerp(Zl[iy, ix], Zl[iy, ix + 1], tx), lerp(Zl[iy + 1, ix], Zl[iy + 1, ix + 1], tx), ty))


# ================================================================ set pieces
def box_prism(mb, pts, z0, z1, col, top=None, skip_bottom=True):
    c = (sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts))
    n = len(pts)
    for i in range(n):
        a, b = pts[i], pts[(i + 1) % n]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col,
                hint=((a[0] + b[0]) / 2 - c[0], (a[1] + b[1]) / 2 - c[1], 0))
    mb.face([(p[0], p[1], z1) for p in pts], top or col, hint=UP)
    if not skip_bottom:
        mb.face([(p[0], p[1], z0) for p in pts], col, hint=(0, 0, -1))


def circle(cx, cy, r, n=10, phase=0.0):
    return [(cx + r * math.cos(phase + 2 * math.pi * i / n), cy + r * math.sin(phase + 2 * math.pi * i / n)) for i in range(n)]


def arch():
    """CombatTravertineArch: the ancient gate over the road at the crest: two round towers, one great arch."""
    ax = -132.0
    i = find_s(ax, YR[1])[1]
    z0 = float(Z[i])
    mb = MB()
    Yc = YR[1]
    half_x = 3.0                  # along the road
    r_in, r_out = 10.2, 12.2
    spring = z0 + 5.5
    top = spring + r_out + 2.0
    n = 16
    STN, STN2, STN3 = "d8d1be", "bdb5a2", "a89f8c"
    # piers (inside the invisible walls' clear span: the wall stands at 9.15 m)
    for s in (-1, +1):
        y0, y1 = Yc + s * r_in, Yc + s * r_out
        lo, hi = min(y0, y1), max(y0, y1)
        box_prism(mb, [(ax - half_x, lo), (ax + half_x, lo), (ax + half_x, hi), (ax - half_x, hi)], z0 - 8.0, spring, STN2, top=STN2)
        # plinth
        box_prism(mb, [(ax - half_x - 0.4, lo - 0.4), (ax + half_x + 0.4, lo - 0.4), (ax + half_x + 0.4, hi + 0.4), (ax - half_x - 0.4, hi + 0.4)], z0 - 8.0, z0 + 1.0, STN3, top=STN3)
    # the ring: voussoirs round the arch, front and back, its soffit, and the wall above it up to the frieze
    for k in range(n):
        a0, a1 = math.pi * k / n, math.pi * (k + 1) / n
        yi0, zi0 = Yc + r_in * math.cos(a0), spring + r_in * math.sin(a0)
        yi1, zi1 = Yc + r_in * math.cos(a1), spring + r_in * math.sin(a1)
        yo0, zo0 = Yc + r_out * math.cos(a0), spring + r_out * math.sin(a0)
        yo1, zo1 = Yc + r_out * math.cos(a1), spring + r_out * math.sin(a1)
        col = STN if k % 2 else STN2
        for x, hx in ((ax - half_x, -1), (ax + half_x, 1)):
            mb.face([(x, yi0, zi0), (x, yi1, zi1), (x, yo1, zo1), (x, yo0, zo0)], col, hint=(hx, 0, 0))
            mb.face([(x, yo0, zo0), (x, yo1, zo1), (x, yo1, top), (x, yo0, top)], STN, hint=(hx, 0, 0))
        mb.face([(ax - half_x, yi0, zi0), (ax + half_x, yi0, zi0), (ax + half_x, yi1, zi1), (ax - half_x, yi1, zi1)], STN3, hint=(0, Yc - (yi0 + yi1) / 2, spring - (zi0 + zi1) / 2))
    # the ends and the frieze on top
    for s in (-1, +1):
        y = Yc + s * r_out
        mb.face([(ax - half_x, y, spring), (ax + half_x, y, spring), (ax + half_x, y, top), (ax - half_x, y, top)], STN2, hint=(0, s, 0))
    lo, hi = Yc - r_out - 0.5, Yc + r_out + 0.5
    box_prism(mb, [(ax - half_x - 0.5, lo), (ax + half_x + 0.5, lo), (ax + half_x + 0.5, hi), (ax - half_x - 0.5, hi)], top - 0.02, top + 1.0, STN2, top=STN, skip_bottom=False)
    # towers
    for s in (-1, +1):
        cy = Yc + s * (r_out + 4.5)
        ct = circle(ax, cy, 4.2, 12)
        box_prism(mb, ct, z0 - 8.0, top + 3.0, STN2, top=STN3)
        box_prism(mb, circle(ax, cy, 4.6, 12, 0.13), top + 3.0, top + 3.8, STN, top=STN)
        box_prism(mb, circle(ax, cy, 3.1, 12, 0.26), top + 3.8, top + 5.0, STN3, top=STN3)
    build(mb, "BLD_%sArch" % PFX)
    INFO["arch"] = {"x": ax, "z0": round(z0, 2), "clear_half_span": r_in, "apex": round(spring + r_in - z0, 2)}


def island(zbed, zw):
    """A rock in the lens with three broken columns: the one nod to the ruins."""
    mb = MB()
    cx, cy = 20.0, -30.0
    box_prism(mb, circle(cx, cy, 7.0, 9, 0.2), zbed - 0.5, zw + 0.35, STONE2, top=CREAM2)
    box_prism(mb, circle(cx + 0.5, cy - 0.4, 4.6, 9, 0.5), zw + 0.33, zw + 1.0, STONE, top=CREAM)
    for dx, dy, h in ((-2.0, 0.8, 6.0), (1.6, 1.5, 3.2), (0.6, -1.9, 4.6)):
        x, y = cx + dx, cy + dy
        box_prism(mb, circle(x, y, 0.82, 8, 0.1), zw + 0.98, zw + 1.45, STONE2, top=STONE2)
        box_prism(mb, circle(x, y, 0.6, 8, 0.35), zw + 1.43, zw + 1.0 + h, STONE, top=STONE2)
    build(mb, "SOLID_%sIsland" % PFX)


def glider(k, col, col2, c):
    """A paraglider (flying along local -Y): the canopy arc, the lines, the pilot. Built at the origin, placed at c."""
    mb = MB()
    span, chord, rise = 5.0, 1.6, 2.2
    n = 7
    for i in range(n):
        a0, a1 = -1.0 + 2.0 * i / n, -1.0 + 2.0 * (i + 1) / n
        z0, z1 = 7.0 - rise * a0 * a0, 7.0 - rise * a1 * a1
        cc = col if i % 2 == 0 else col2
        q = [(a0 * span, -chord, z0), (a1 * span, -chord, z1), (a1 * span, chord, z1), (a0 * span, chord, z0)]
        mb.face(q, cc, hint=UP)
        mb.face(q, cc, hint=(0, 0, -1)) if False else None
        # underside as its own slightly lower sheet
        q2 = [(a0 * span, -chord, z0 - 0.3), (a1 * span, -chord, z1 - 0.3), (a1 * span, chord, z1 - 0.3), (a0 * span, chord, z0 - 0.3)]
        mb.face(q2, cc, hint=(0, 0, -1))
    # lines
    for s in (-1, +1):
        for yy in (-0.8, 0.8):
            mb.face([(s * 0.05, 0.0, 0.5), (s * (span * 0.75), yy, 7.0 - rise * 0.56), (s * (span * 0.75 + 0.05), yy, 7.0 - rise * 0.56)], "e6e6e6", hint=(0, -1, 0))
    box_prism(mb, [(-0.25, -0.5, ), (0.25, -0.5), (0.25, 0.5), (-0.25, 0.5)], -0.3, 0.5, "2a2a2a", top="c8403a", skip_bottom=False)
    build(mb, "DECO_%sGlider_%02d" % (PFX, k), loc=c)


def puff_mesh(mb, c, r, col):
    lat = 3
    lon = 6
    rings = []
    for i in range(1, lat):
        t = math.pi * i / lat
        rings.append([(c[0] + r * math.sin(t) * math.cos(2 * math.pi * j / lon), c[1] + r * math.sin(t) * math.sin(2 * math.pi * j / lon), c[2] + r * math.cos(t)) for j in range(lon)])
    top, bot = (c[0], c[1], c[2] + r), (c[0], c[1], c[2] - r)
    for j in range(lon):
        k = (j + 1) % lon
        mb.face([top, rings[0][j], rings[0][k]], col, away=c)
        mb.face([rings[0][j], rings[1][j], rings[1][k], rings[0][k]], col, away=c)
        mb.face([bot, rings[-1][j], rings[-1][k]], col, away=c)


def steam():
    for k, (x, y, z) in enumerate(STEAM):
        mb = MB()
        puff_mesh(mb, (0, 0, 0), 1.3, "f2f2ed")
        puff_mesh(mb, (0.85, 0.37, 0.62), 0.87, "eae6dc")
        build(mb, "DECO_%sSteam_%02d" % (PFX, k), loc=(x, y, z))
    # a few puffs kept for the splashes (parked: the show places them)
    for k in range(9):
        mb = MB()
        puff_mesh(mb, (0, 0, 0), 0.9, "f2f2ed")
        build(mb, "DECO_%sSplash_%02d" % (PFX, k), loc=(0, 0, -300.0))


def glints():
    for k, (x, y, z) in enumerate(GLINTS):
        mb = MB()
        r = 1.1
        mb.face([(-r, 0, 0), (0, -r * 0.35, 0), (r, 0, 0), (0, r * 0.35, 0)], "f2f2f7", hint=UP)
        build(mb, "DECO_%sGlint_%02d" % (PFX, k), loc=(x, y, z))


def clouds():
    rng = random.Random(11)
    mb = MB()
    for k in range(9):
        a = rng.uniform(0, 2 * math.pi)
        r = rng.uniform(300, 950)
        c = (CENTRE[0] + r * math.cos(a), CENTRE[1] + r * math.sin(a), rng.uniform(210, 320))
        for m in range(4):
            puff_mesh(mb, (c[0] + m * 42 - 60 + rng.uniform(-6, 6), c[1] + rng.uniform(-22, 22), c[2] + rng.uniform(-5, 5)), rng.uniform(24, 40), "f0e6d0")
    build(mb, "DECO_%s_cloud" % PFX)


def valley(Zl, xs, ys):
    """Trees, the village south of the bottom straight, parasols and flags at the start."""
    rng = random.Random(5)
    trees = MB()
    placed = 0
    tries = 0
    px, py = C[::2, 0], C[::2, 1]
    while placed < 170 and tries < 4000:
        tries += 1
        x = rng.uniform(-300.0, 760.0)
        y = rng.uniform(-760.0, -285.0) if rng.random() < 0.72 else rng.uniform(-285.0, 300.0)
        d = math.sqrt(float(np.min((px - x) ** 2 + (py - y) ** 2)))
        if d < 30.0:
            continue
        # not on the terraces (the land lies under them there)
        rect = min(x - CORE_X[0], CORE_X[1] - x, y - CORE_Y[0], CORE_Y[1] - y)
        if min(rect, max(x + 40.0, y + 266.0), TERR_R - d) > -6.0:
            continue
        z = land_height(Zl, xs, ys, x, y) - 0.15
        if rng.random() < 0.5:
            # cypress
            h = rng.uniform(8.0, 13.0)
            box_prism(trees, circle(x, y, 0.3, 4), z, z + 1.2, "6a4a28")
            ring = circle(x, y, 1.15, 6, 0.3)
            for i in range(6):
                a, b = ring[i], ring[(i + 1) % 6]
                trees.face([(a[0], a[1], z + 1.0), (b[0], b[1], z + 1.0), (x, y, z + h)], "2f6a32" if i % 2 else "335c29", away=(x, y, z + h * 0.3))
            trees.face([(p[0], p[1], z + 1.0) for p in ring], "2f4a2b", hint=(0, 0, -1))
        else:
            # olive
            s = rng.uniform(2.2, 3.4)
            box_prism(trees, circle(x, y, 0.32, 4), z, z + 1.8, "6a4a28")
            puff_mesh(trees, (x, y, z + 2.6), s, ("6b9e5c", "9db08a", "78b35e")[placed % 3])
        placed += 1
    build(trees, "DECO_%sTrees" % PFX)

    town = MB()
    for k in range(26):
        x = -220.0 + (k % 9) * 44.0 + rng.uniform(-8, 8)
        y = -470.0 - (k // 9) * 46.0 + rng.uniform(-8, 8)
        w, d, h = rng.uniform(9, 15), rng.uniform(8, 12), rng.uniform(5, 11)
        z = land_height(Zl, xs, ys, x, y) - 0.2
        box_prism(town, [(x - w, y - d), (x + w, y - d), (x + w, y + d), (x - w, y + d)], z, z + h, ("f4ecd8", "f0e6d0", "ebddbe")[k % 3], top="c66a3d")
        ridge = z + h + 3.0
        town.face([(x - w, y - d, z + h + 0.02), (x + w, y - d, z + h + 0.02), (x + w, y, ridge), (x - w, y, ridge)], "c66a3d", hint=(0, -1, 1))
        town.face([(x - w, y + d, z + h + 0.02), (x + w, y + d, z + h + 0.02), (x + w, y, ridge), (x - w, y, ridge)], "9c4f32", hint=(0, 1, 1))
        town.face([(x - w, y - d, z + h + 0.02), (x - w, y + d, z + h + 0.02), (x - w, y, ridge)], "f0e6d0", hint=(-1, 0, 0))
        town.face([(x + w, y - d, z + h + 0.02), (x + w, y + d, z + h + 0.02), (x + w, y, ridge)], "f0e6d0", hint=(1, 0, 0))
    # the minaret
    x, y = 30.0, -520.0
    z = land_height(Zl, xs, ys, x, y) - 0.2
    box_prism(town, circle(x, y, 2.2, 10), z, z + 30.03, "f0ece0", top="d8d1be")
    box_prism(town, circle(x, y, 3.0, 10, 0.1), z + 30.0, z + 31.0, "d8d1be", top="d8d1be", skip_bottom=False)
    box_prism(town, circle(x, y, 1.7, 10, 0.2), z + 30.98, z + 36.0, "f0ece0", top="f0ece0")
    tip = circle(x, y, 1.9, 10, 0.3)
    for i in range(10):
        a, b = tip[i], tip[(i + 1) % 10]
        town.face([(a[0], a[1], z + 36.03), (b[0], b[1], z + 36.03), (x, y, z + 42.0)], "4c73b2", away=(x, y, z + 37.0))
    town.face([(p[0], p[1], z + 36.03) for p in tip], "4c73b2", hint=(0, 0, -1))
    build(town, "BLD_%sTown" % PFX)

    # flags and parasols beside the start, behind the rails
    props = MB()
    for k, x in enumerate((-250.0, -205.0, -160.0, -115.0)):
        for s in (-1, +1):
            y = YR[0] + s * (W + 3.5)
            if s > 0 and False:
                continue
            z = float(land_height(Zl, xs, ys, x, y)) - 0.1
            box_prism(props, circle(x, y, 0.13, 6), z, 11.0, "e6e6e6", top="e8c547")
            props.face([(x, y, 10.8), (x + 3.4, y, 10.8), (x + 3.4, y, 8.8), (x, y, 8.8)], "cc1f1a", hint=(0, -1, 0))
            props.face([(x, y + 0.04, 10.8), (x + 3.4, y + 0.04, 10.8), (x + 3.4, y + 0.04, 8.8), (x, y + 0.04, 8.8)], "cc1f1a", hint=(0, 1, 0))
    for k in range(7):
        x, y = -250.0 + k * 12.0, YR[0] - 23.0 - (k % 2) * 7.0
        z = land_height(Zl, xs, ys, x, y) - 0.1
        box_prism(props, circle(x, y, 0.09, 5), z, z + 2.9, "e6e6e6")
        cols = ("e63326", "f28c26", "2a5fa8", "fad940")
        ring = circle(x, y, 2.5, 8)
        for i in range(8):
            a, b = ring[i], ring[(i + 1) % 8]
            props.face([(a[0], a[1], z + 2.5), (b[0], b[1], z + 2.5), (x, y, z + 3.3)], cols[(k + i) % 4] if i % 2 else "f2f2ed", away=(x, y, z + 1.0))
        props.face([(p[0], p[1], z + 2.5) for p in ring], "f2f2ed", hint=(0, 0, -1))
    build(props, "DECO_%sProps" % PFX)


# ================================================================ build
START_X = -120.0             # the start/finish gate on the bottom straight
GATE_STEP = 240.0           # about this far apart along the lap


def gate_stations():
    """Gate 0 on the start; one either side of the split (none inside it: the causeway's drivers must pass every gate),
    the rest evenly between them."""
    s0 = find_s(START_X, YR[0])[0]
    a, b = float(S[i_f0]) - 20.0, float(S[i_f1]) + 20.0
    out = []
    for p, q, last in ((s0, a, 1), (b, s0 + LAP, 0)):
        n = max(1, int(math.ceil((q - p) / GATE_STEP)))
        out.extend(p + (q - p) * k / n for k in range(n + last))
    return [int(np.argmin(np.abs(S - (s % LAP)))) for s in out]


def markers():
    """Gates in driving order, starts, fall height, outlines, the route's second branch."""
    gate_idx = gate_stations()
    gate_list = [(float(C[i, 0]), float(C[i, 1])) for i in gate_idx]
    pts = []
    for k, (x, y) in enumerate(gate_list):
        i = gate_idx[k]
        px, py, pz = float(C[i, 0]), float(C[i, 1]), float(Z[i])
        mk("MK_GATE_%02d" % k, (px, py, pz), face_dir_deg(float(T[i, 0]), float(T[i, 1])))
        pts.extend((round(px, 3), round(py, 3), round(pz, 3)))
    # the grid behind the start gate (heading +x, two staggered columns 7 m apart)
    x0 = gate_list[0][0]
    spawns = []
    for k in range(8):
        x = x0 - 10.0 - 7.0 * k
        y = YR[0] + (3.5 if k % 2 == 0 else -3.5)
        mk("MK_SPAWN_%02d" % (k + 1), (x, y, 0.05), face_dir_deg(1.0, 0.0))
        spawns.append((round(x, 1), y))
    mk("MK_FALL_Y", (0, 0, -10.0))
    for g, (zw, outline) in enumerate(POOLS):
        for k, (x, y) in enumerate(outline):
            mk("MK_POOL_%02d_%02d" % (g, k), (x, y, zw))
    for k, x in enumerate(np.linspace(F0, F1, 12)):
        mk("MK_ROUTE_%02d" % k, (float(x), YR[1], Z_FORK))
    path = [round(float(c), 3) for i in range(0, N, 2) for c in (C[i, 0], C[i, 1], Z[i])]
    json.dump({"gates": pts, "path": path}, open(OUT_PATH, "w", encoding="utf-8"))
    return gate_list, spawns


road()
causeway()
road_sides()
side_pools()
zw_split, zbed_split = split_pools()
build(pool_water, "WATER_%sPools" % PFX)
build(pool_bed, "COL_%sPoolBed" % PFX)
build(pool_rim, "SOLID_%sPool" % PFX)
build(pool_wall, "COL_%sPoolWall" % PFX)
core_terraces()
massif()
Zl, lxs, lys = land()
arch()
island(zbed_split, zw_split)
steam()
glints()
clouds()
valley(Zl, lxs, lys)
for k, (col, col2, ang, rad, alt) in enumerate([("f28c26", "fad940", 0.0, 240.0, 95.0), ("e63326", "f2f2ed", 1.3, 330.0, 120.0),
                                                 ("2a5fa8", "f2f2ed", 2.6, 200.0, 135.0), ("3e8a48", "fad940", 3.9, 410.0, 110.0),
                                                 ("f0b8c0", "9a7fd6", 5.1, 280.0, 150.0)]):
    glider(k, col, col2, (60.0 + rad * math.cos(ang), -80.0 + rad * math.sin(ang), alt))
gate_list, spawns = markers()

# numbers to check
slopes = np.abs(np.diff(Z)) / np.maximum(SEG[:-1], 1e-6)
turn = []
for i in range(N):
    a = C[(i + 1) % N] - C[i]
    b = C[(i + 2) % N] - C[(i + 1) % N]
    cross = a[0] * b[1] - a[1] * b[0]
    d = float(np.dot(a, b))
    ang = abs(math.atan2(cross, d))
    if ang > 1e-5:
        turn.append(float(np.hypot(*a)) / ang)
# the same over 8 m chords (the 0.45 m stations at rail ends make the one above read small)
_sx = np.concatenate((S - LAP, S, S + LAP))
_cx = np.concatenate((C[:, 0], C[:, 0], C[:, 0]))
_cy = np.concatenate((C[:, 1], C[:, 1], C[:, 1]))
chord_r = 1e9
for s in np.arange(0.0, LAP, 2.0):
    a, b, c = [np.array((np.interp(t, _sx, _cx), np.interp(t, _sx, _cy))) for t in (s - 8.0, s, s + 8.0)]
    cr = abs((b - a)[0] * (c - a)[1] - (b - a)[1] * (c - a)[0])
    if cr > 1e-9:
        chord_r = min(chord_r, float(np.linalg.norm(b - a) * np.linalg.norm(c - b) * np.linalg.norm(a - c) / (2 * cr)))
INFO["track"] = {"lap_m": round(LAP, 1), "samples": N, "z_min": float(Z.min()), "z_max": float(Z.max()), "max_slope": round(float(slopes.max()), 4),
                 "min_radius": round(min(turn), 1), "min_radius_8m": round(chord_r, 1), "gates": len(gate_list), "spawns": spawns, "pools": len(POOLS), "steam": len(STEAM), "glints": len(GLINTS),
                 "down_slope": round(slope_down, 4), "split_x": [F0, F1]}
gs = [find_s(*g)[0] for g in gate_list]
INFO["track"]["gate_s"] = [round(s, 0) for s in gs]
INFO["track"]["bow_len"] = round(float(S[i_f1] - S[i_f0]), 1)
gaps = [((gs[(k + 1) % len(gs)] - gs[k]) % LAP) for k in range(len(gs))]
INFO["track"]["gate_gaps"] = [round(g, 0) for g in gaps]
assert 150.0 <= min(gaps) and max(gaps) <= 300.0, gaps
# the longest straight (runs of stations with no turn)
run_len, longest = 0.0, 0.0
for i in range(N):
    a = C[(i + 1) % N] - C[i]
    b = C[(i + 2) % N] - C[(i + 1) % N]
    if abs(math.atan2(a[0] * b[1] - a[1] * b[0], float(np.dot(a, b)))) < 1e-4:
        run_len += float(np.hypot(*a))
        longest = max(longest, run_len)
    else:
        run_len = 0.0
INFO["track"]["longest_straight"] = round(longest + 4.0, 1)
# clearance between parts of the lap more than 90 m apart along it (road edge to road edge = this - 16 m)
clear = 1e9
for i in range(0, N, 2):
    d = np.hypot(C[:, 0] - C[i, 0], C[:, 1] - C[i, 1])
    ds = np.abs(S - S[i])
    ds = np.minimum(ds, LAP - ds)
    d = np.where(ds > 90.0, d, 1e9)
    clear = min(clear, float(d.min()))
INFO["track"]["min_clearance"] = round(clear, 1)
assert clear > 50.0, clear
# no pool reaches another part of the road
pool_clear = 1e9
for g, (k, side, ua, ub, count, depth) in enumerate(GROUPS):
    fr = Frame(k)
    mine = np.zeros(N, bool)
    mine[fr.i0:fr.i1 + 1] = True
    for u in np.linspace(ua, ub, 12):
        for v in np.linspace(W, W + depth + LOBE + RIM, 5):
            x, y = fr.w(float(u), side * float(v))
            d = np.hypot(C[:, 0] - x, C[:, 1] - y)
            pool_clear = min(pool_clear, float(np.where(mine, 1e9, d).min()))
INFO["track"]["pool_clearance"] = round(pool_clear, 1)
assert pool_clear > W + 2.0, pool_clear
INFO["track"]["free_straight"] = round(FREE, 1)
INFO["track"]["leg3_from_x"] = round(XE, 1)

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

# Export (as export_fbx.py does).
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.data.objects:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                         use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
json.dump(INFO, open(OUT_REPORT, "w"), indent=1)
print("BUILD_INFO " + json.dumps({k: v for k, v in INFO.items() if k not in ("objects", "snapped")}))
print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
