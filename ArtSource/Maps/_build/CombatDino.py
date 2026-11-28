# SAVAŞ YARIŞI map 3: "Dinozor Vadisi" (Map_Combat_Dino) - a prehistoric jungle river valley in humid morning haze, no volcano.
# One closed anticlockwise lap of about 4.8 km (seen from above, Blender x east, y north), the river down its middle, the
# road south of it eastbound and north of it westbound; no straight over ~260 m, corners r 35..100 on the centre line:
#   the start straight east (y -110, gate 0 at x -230) -> a fast right into the south jungle, a left-left sweep up to the
#   south crest (z 7) and esses back along the riverbank -> the south hairpin (r 35, the dip, z 1.5) -> up the jungle and a
#   kink left into the cliff: the tunnel behind the waterfall (x 425, z 3) -> north along the escarpment with two fast kinks
#   (r 100) -> the NE hairpin (r 40 + r 35, z 12) -> down its return leg onto the Brachio straight west (y 110, flat z 5,
#   x 280..68: the long-neck walks across it, CombatDinoRig) -> a long right up the north jungle, esses, the climb to the
#   crest along the valley's north side (z 18) -> down and west, the far-west loop (x -780) and its kink -> the right onto the
#   west leg: the split, two log bridges (main 16 m, bowing west, the bots' line; the short one 11 m, straight, with an
#   island and a raptor between them) -> left onto the start straight.
# Set pieces along the way: the fossil inside the south loop, raptor statues at the corners, sway ferns along the straights.
# Road 16 m. Rails 1.4 m + invisible walls 8 m (COL_, layer Ignore Raycast in the builder). The Brachio's two crossings are
# gaps in the rails, kerbed 0.25 m, the invisible wall still closing them (a kinematic body goes through it, a car does not).
# Land, cliff and jungle have no colliders: nothing can reach them; the race's fall check (MK_FALL_Y, 10 m under the lowest
# road) and the KillVolume catch anything that ever did.
# Usage: blender -b --factory-startup --python CombatDino.py
# Out: Assets/_Game/Art/Arenas/CombatDino.fbx, ArtSource/Tracks/CombatDino.path.json, ArtSource/Maps/CombatDino.blend,
#      ArtSource/Maps/_build/CombatDino_report.json
import sys, os, math, json, random
import numpy as np
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "CombatDino.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "CombatDino.blend")
OUT_REPORT = os.path.join(HERE, "CombatDino_report.json")
OUT_PATH = os.path.join(BASE, "ArtSource", "Tracks", "CombatDino.path.json")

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
random.seed(65)

UP = (0, 0, 1)
PFX = "CombatDino"
W = 8.0
RAIL_H, WALL_H = 1.4, 8.0
# corners of the lap, in driving order: x, y, fillet radius (each straight between two must hold both tangent lengths)
CORNERS = [
    (-400.0, -110.0, 60.0),     # the west leg onto the start straight
    (-120.0, -110.0, 70.0),     # fast right into the south jungle
    (-60.0, -290.0, 50.0),      # left
    (60.0, -280.0, 60.0),       # left, up to the south crest
    (100.0, -170.0, 45.0),      # right: the esses along the riverbank
    (210.0, -150.0, 50.0),      # right, down the jungle
    (250.0, -360.0, 35.0),      # the south hairpin: left ...
    (330.0, -360.0, 35.0),      # ... left
    (340.0, -170.0, 50.0),      # right
    (425.0, -100.0, 40.0),      # kink left into the tunnel (x 425)
    (425.0, 170.0, 100.0),      # fast kink left along the escarpment
    (395.0, 330.0, 100.0),      # fast kink right
    (395.0, 440.0, 40.0),       # the NE hairpin: left ...
    (320.0, 440.0, 35.0),       # ... left
    (320.0, 110.0, 40.0),       # right onto the Brachio straight (y 110)
    (0.0, 110.0, 55.0),         # long right up the north jungle
    (40.0, 300.0, 60.0),        # right
    (200.0, 330.0, 50.0),       # left
    (190.0, 530.0, 45.0),       # left, up to the crest
    (-100.0, 560.0, 70.0),      # left, the crest along the valley's north side
    (-250.0, 470.0, 50.0),      # kink right
    (-420.0, 470.0, 60.0),      # left, down
    (-450.0, 330.0, 70.0),      # right: the far-west loop
    (-760.0, 310.0, 60.0),      # left
    (-780.0, 180.0, 55.0),      # left
    (-600.0, 145.0, 90.0),      # kink left
    (-400.0, 180.0, 50.0),      # right onto the west leg (x -400): the split
]
F0, F1, BOW = 105.0, -45.0, 30.0        # the split on the west leg: y where it leaves / rejoins, how far west the main bridge bows
Z_FORK = 4.0
BX0, BX1 = -403.0, -392.0               # the short bridge's edges
DECK = (82.0, -2.0)                     # y of the log decks
TUN0, TUN1 = -55.0, 50.0                # the cliff block's south and north faces
TUN_Z = 3.0
BLOCK_X0, BLOCK_X1, BLOCK_TOP = 405.0, 470.0, 44.0
ROOF = TUN_Z + 9.0
CURT = (-48.0, 8.0)                     # the main fall's y span
WATER_Z, BED_Z = -5.0, -7.0
NS_Y, NS_Z = 110.0, 5.0                 # the Brachio straight
XC, RC, WALK = 170.0, 18.0, 55.0        # the walk: middle x, half the distance between its crossings, reach either side of the road
GAP = 7.0                               # half the rail gap at a crossing
BOARD = 85.0                            # the warning boards: this far before / after the crossings (on the straight)
FOSSIL = (150.0, -130.0)                # the giant's bones: between the riverbank esses and the water

# colours
ROADC, ROADC2, SHOULDER, LINE = "4a3a2c", "3a2e22", "8a6a44", "d9c79e"
WOOD, WOOD2, WOOD3, WOOD4 = "6b4a2e", "5a4332", "7a5a3c", "45331f"
ROCK, ROCK2, ROCK3 = "5b5146", "665c52", "7d746a"
MOSS, MOSS2 = "4e7343", "3b5a35"
LEAF = ("2f6a32", "335c29", "3a7a3a", "2e5c29", "4a8442", "4f8f45")
BONE, BONE2 = "e2cfa3", "c8b88c"
HAZ, HAZ2 = "e8c547", "18181a"
WATER, FOAM = "4aa58e", "f2f2ed"
INFO = {"objects": {}}


def build(mb, name, loc=(0, 0, 0)):
    ob = mb.build(name, loc=loc)
    INFO["objects"][name] = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    return ob


def smooth(a, b, x):
    t = np.clip((np.asarray(x, dtype=float) - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def noise2(x, y):
    return 0.5 * (np.sin(x / 13.0 + 1.3 * np.sin(y / 29.0)) + np.sin(y / 9.0 + x / 37.0))


# ================================================================ centre line
def centre_line():
    n = len(CORNERS)
    arcs = []
    for k in range(n):
        px, py, _ = CORNERS[k - 1]
        cx, cy, r = CORNERS[k]
        qx, qy, _ = CORNERS[(k + 1) % n]
        ax, ay = px - cx, py - cy
        bx, by = qx - cx, qy - cy
        la, lb = math.hypot(ax, ay), math.hypot(bx, by)
        ax, ay, bx, by = ax / la, ay / la, bx / lb, by / lb
        half = math.acos(max(-1.0, min(1.0, ax * bx + ay * by))) / 2.0
        d = r / math.tan(half)
        t0, t1 = (cx + ax * d, cy + ay * d), (cx + bx * d, cy + by * d)
        mx, my = ax + bx, ay + by
        m = math.hypot(mx, my)
        o = (cx + mx / m * r / math.sin(half), cy + my / m * r / math.sin(half))
        arcs.append((t0, t1, o, r))
    for k in range(n):      # no fillet may run past the next one's start
        t1, nx = arcs[k][1], arcs[(k + 1) % n][0]
        cx, cy, _ = CORNERS[k]
        qx, qy, _ = CORNERS[(k + 1) % n]
        assert (nx[0] - t1[0]) * (qx - cx) + (nx[1] - t1[1]) * (qy - cy) >= -1e-6, "corners %d and %d overlap" % (k, k + 1)
    P = []

    def add(p):
        if not P or math.hypot(p[0] - P[-1][0], p[1] - P[-1][1]) > 1e-6:
            P.append(p)

    for k in range(n):
        t0, t1, o, r = arcs[k]
        a0, a1 = math.atan2(t0[1] - o[1], t0[0] - o[0]), math.atan2(t1[1] - o[1], t1[0] - o[0])
        d = a1 - a0
        while d > math.pi:
            d -= 2 * math.pi
        while d < -math.pi:
            d += 2 * math.pi
        steps = max(4, int(round(abs(d) * r / 4.0)))
        for i in range(steps + 1):
            a = a0 + d * i / steps
            add((o[0] + r * math.cos(a), o[1] + r * math.sin(a)))
        nx = arcs[(k + 1) % n][0]
        l = math.hypot(nx[0] - t1[0], nx[1] - t1[1])
        steps = max(1, int(round(l / 4.0)))
        for i in range(1, steps + 1):
            add((t1[0] + (nx[0] - t1[0]) * i / steps, t1[1] + (nx[1] - t1[1]) * i / steps))
    if math.hypot(P[-1][0] - P[0][0], P[-1][1] - P[0][1]) < 1e-3:
        P.pop()
    # the main bridge's bow on the west leg, with F0 and F1 on stations
    out = []
    for p in P:
        if abs(p[0] + 400.0) < 1e-6 and F1 < p[1] < F0:
            continue
        out.append(p)
        if abs(p[0] + 400.0) < 1e-6 and abs(p[1] - (F0 + round((p[1] - F0) / 4.0) * 0)) < 1e-6:
            pass
    # first point of the west leg south of F0 goes: insert the bow after the last point north of it
    i = next(k for k, p in enumerate(out) if abs(p[0] + 400.0) < 1e-6 and p[1] > F0 and (abs(out[(k + 1) % len(out)][0] + 400.0) > 1e-6 or out[(k + 1) % len(out)][1] <= F1))
    k = 40
    bow = [(-400.0 - BOW * math.sin(math.pi * m / k) ** 2, F0 + (F1 - F0) * m / k) for m in range(k + 1)]
    out[i + 1:i + 1] = bow
    # the lap starts on the straight, where the first bend ends
    s = min(range(len(out)), key=lambda q: math.hypot(out[q][0] + 340.0, out[q][1] + 110.0))
    out = out[s:] + out[:s]
    return np.array(out)


C = centre_line()
N = len(C)
NX = np.roll(C, -1, axis=0)
SEG = np.hypot(*(NX - C).T)
S = np.concatenate(([0.0], np.cumsum(SEG)[:-1]))
LAP = float(SEG.sum())
T = np.roll(C, -1, axis=0) - np.roll(C, 1, axis=0)
T /= np.hypot(*T.T)[:, None]
NL = np.stack((-T[:, 1], T[:, 0]), axis=1)   # left of travel: into the loop


def find_i(x, y):
    return int(np.argmin(np.hypot(C[:, 0] - x, C[:, 1] - y)))


def find_s(x, y):
    return float(S[find_i(x, y)])


# ---- the height along the lap
s_e0 = find_s(-170, -110)                       # the start straight's flat ends
s_t0, s_t1 = find_s(425, -64), find_s(425, 60)
s_n0, s_n1 = find_s(280, NS_Y), find_s(68, NS_Y)
s_c0, s_c1 = find_s(-100, 560), find_s(-250, 470)
s_f0, s_f1 = find_s(-400, 135), find_s(-396.0, -66.0)
keys = [(0.0, 0.0), (s_e0, 0.0), (find_s(-60, -290), 4.0), (find_s(60, -280), 7.0), (find_s(100, -170), 7.0), (find_s(210, -150), 5.0),
        (find_s(290, -360), 1.5), (find_s(340, -170), 2.0), (s_t0, TUN_Z), (s_t1, TUN_Z), (find_s(395, 330), 10.0), (find_s(357, 440), 12.0),
        (s_n0, NS_Z), (s_n1, NS_Z), (find_s(40, 300), 8.0), (find_s(200, 330), 11.0), (find_s(190, 530), 15.0), (s_c0, 18.0), (s_c1, 18.0),
        (find_s(-420, 470), 14.0), (find_s(-450, 330), 11.0), (find_s(-760, 310), 8.0), (find_s(-780, 180), 6.0), (find_s(-600, 145), 5.0),
        (s_f0, Z_FORK), (s_f1, Z_FORK), (LAP, 0.0)]
assert all(a[0] < b[0] for a, b in zip(keys, keys[1:])), "height keys out of driving order"
fine_s = np.arange(0.0, LAP, 1.0)
fine = np.interp(fine_s, [k[0] for k in keys], [k[1] for k in keys])
HALF = 18
win = np.hanning(2 * HALF + 1)
win /= win.sum()
fine = np.convolve(np.concatenate((fine[-HALF:], fine, fine[:HALF])), win, mode="valid")
Z = np.round(np.interp(S, fine_s, fine), 4)
for a, b, v in ((20.0, s_e0 - HALF - 2, 0.0), (s_t0 + HALF + 2, s_t1 - HALF - 2, TUN_Z), (s_n0 + HALF + 2, s_n1 - HALF - 2, NS_Z), (s_f0 + HALF + 2, s_f1 - HALF - 2, Z_FORK)):
    Z[(S >= a) & (S <= b)] = v

i_f0 = next(i for i in range(N) if abs(C[i, 1] - F0) < 1e-6 and abs(C[i, 0] + 400.0) < 1e-6)
i_f1 = next(i for i in range(N) if abs(C[i, 1] - F1) < 1e-6 and abs(C[i, 0] + 400.0) < 1e-6)
# the bow leaves and rejoins the leg dead straight: its ends lie square across the road, along the short bridge's ends
T[i_f0] = T[i_f1] = (0.0, -1.0)
NL[i_f0] = NL[i_f1] = (1.0, 0.0)
assert i_f0 < i_f1 and abs(Z[i_f0] - Z_FORK) < 1e-3 and abs(Z[i_f1] - Z_FORK) < 1e-3
assert all(abs(Z[i] - NS_Z) < 1e-3 for i in range(N) if abs(C[i, 1] - NS_Y) < 1e-6 and XC - RC - 40 < C[i, 0] < XC + RC + 40)
# ---- where the lens between the bridges opens: the main road's left edge west of the short bridge
EDGE_L = C + NL * W
lens_idx = [i for i in range(i_f0, i_f1 + 1) if EDGE_L[i, 0] < BX0 - 0.2]
L0, L1 = lens_idx[0], lens_idx[-1]
in_lens = lambda i: L0 <= i < L1

KIND = {+1: np.zeros(N, int), -1: np.zeros(N, int)}     # 0 rail, 1 kerb (a Brachio crossing), 2 none
for i in range(N):
    j = (i + 1) % N
    if i_f0 <= i < i_f1 and not in_lens(i):
        KIND[+1][i] = 2
    mx = (C[i, 0] + C[j, 0]) / 2
    if abs(C[i, 1] - NS_Y) < 1e-6 and abs(C[j, 1] - NS_Y) < 1e-6:
        if abs(mx - (XC + RC)) < GAP or abs(mx - (XC - RC)) < GAP:
            KIND[+1][i] = KIND[-1][i] = 1


# ================================================================ river
def river_c(x):
    x = np.asarray(x, dtype=float)
    y = -50.0 + 30.0 * smooth(280.0, 340.0, x) + 90.0 * smooth(-150.0, -330.0, x)
    return y + 14.0 * np.sin((x + 520.0) / 90.0) * smooth(-520.0, -640.0, x)


def river_h(x):
    x = np.asarray(x, dtype=float)
    return 38.0 - 8.0 * smooth(280.0, 340.0, x) - 10.0 * smooth(-150.0, -330.0, x) + 34.0 * smooth(-480.0, -1000.0, x)


def river():
    mb = MB()
    xs = list(np.arange(408.0, -1300.0, -14.0))
    for a, b in zip(xs, xs[1:]):
        ya, yb, ha, hb = float(river_c(a)), float(river_c(b)), float(river_h(a)) + 3.0, float(river_h(b)) + 3.0
        mb.face([(a, ya - ha, WATER_Z), (b, yb - hb, WATER_Z), (b, yb + hb, WATER_Z), (a, ya + ha, WATER_Z)], WATER, hint=UP)
    build(mb, "WATER_%sRiver" % PFX)
    # glints and foam lines, 3 cm over the water
    fx = MB()
    rng = random.Random(4)
    for k in range(70):
        x = rng.uniform(-900.0, 395.0)
        y = float(river_c(x)) + rng.uniform(-0.75, 0.75) * float(river_h(x))
        l, w = rng.uniform(4.0, 11.0), rng.uniform(0.2, 0.55)
        fx.face([(x - l, y, WATER_Z + 0.03), (x, y - w, WATER_Z + 0.03), (x + l, y, WATER_Z + 0.03), (x, y + w, WATER_Z + 0.03)], "bfeafa" if k % 3 else FOAM, hint=UP)
    build(fx, "DECO_%sRiverGlints" % PFX)
    # the channel on the plateau, feeding the fall
    top = MB()
    y0, y1 = CURT
    xs = [404.4] + list(np.arange(470.0, 760.0, 30.0))
    for a, b in zip(xs, xs[1:]):
        wob = lambda x: 0.0 if x < 480.0 else 9.0 * math.sin(x / 41.0)
        top.face([(a, y0 + wob(a), BLOCK_TOP + 0.4), (b, y0 + wob(b), BLOCK_TOP + 0.4), (b, y1 + wob(b), BLOCK_TOP + 0.4), (a, y1 + wob(a), BLOCK_TOP + 0.4)], WATER, hint=UP)
    build(top, "WATER_%sChannel" % PFX)


# ================================================================ road
def strip_q(i, j, a, b):
    return [(C[i, 0] + NL[i, 0] * a, C[i, 1] + NL[i, 1] * a), (C[j, 0] + NL[j, 0] * a, C[j, 1] + NL[j, 1] * a),
            (C[j, 0] + NL[j, 0] * b, C[j, 1] + NL[j, 1] * b), (C[i, 0] + NL[i, 0] * b, C[i, 1] + NL[i, 1] * b)]


def on_deck(y):
    return DECK[1] < y < DECK[0]


def road():
    stops = [(-W, -7.2, SHOULDER), (-7.2, -6.95, LINE), (-6.95, -0.15, ROADC), (-0.15, 0.15, None), (0.15, 6.95, ROADC2), (6.95, 7.2, LINE), (7.2, W, SHOULDER)]
    under = MB()
    ci = 0
    for start in range(0, N, 40):
        mb = MB()
        for i in range(start, min(start + 40, N)):
            j = (i + 1) % N
            split = i_f0 <= i < i_f1
            ym = (C[i, 1] + C[j, 1]) / 2
            if split and on_deck(ym):
                # logs across, four to a station
                for m in range(4):
                    q = []
                    p0, p1 = C[i] + (C[j] - C[i]) * m / 4, C[i] + (C[j] - C[i]) * (m + 1) / 4
                    n0, n1 = NL[i] + (NL[j] - NL[i]) * m / 4, NL[i] + (NL[j] - NL[i]) * (m + 1) / 4
                    q = [tuple(p0 - n0 * W), tuple(p1 - n1 * W), tuple(p1 + n1 * W), tuple(p0 + n0 * W)]
                    q = L.clip_poly(q, 0, BX0, False)
                    if len(q) >= 3:
                        mb.face([(a[0], a[1], Z_FORK) for a in q], (WOOD, WOOD2, WOOD3, WOOD2)[(i * 4 + m) % 4], hint=UP)
                        under.face([(a[0], a[1], Z_FORK - 1.2) for a in q], WOOD4, hint=(0, 0, -1))
                continue
            for a, b, col in stops:
                c = col or (LINE if int(S[i] / 12.0) % 2 == 0 else ROADC)
                q = strip_q(i, j, a, b)
                if split:
                    q = L.clip_poly(q, 0, BX0, False)
                    if len(q) >= 3:
                        mb.face([(p[0], p[1], Z_FORK) for p in q], c, hint=UP)
                else:
                    zi, zj = float(Z[i]), float(Z[j])
                    mb.face([(q[0][0], q[0][1], zi), (q[1][0], q[1][1], zj), (q[2][0], q[2][1], zj), (q[3][0], q[3][1], zi)], c, hint=UP)
        build(mb, "ROAD_%sRoad_%03d" % (PFX, ci))
        ci += 1
    build(under, "BLD_%sDeckUnder" % PFX)


def short_bridge():
    """The short way: straight, 11 m, its own logs over the river and packed earth either side."""
    mb, under = MB(), MB()
    y = F0
    k = 0
    while y > F1 + 1e-6:
        y2 = max(F1, y - 1.0)
        ym = (y + y2) / 2
        col = (WOOD2, WOOD3, WOOD, WOOD3)[k % 4] if on_deck(ym) else (SHOULDER if k % 8 < 7 else "8a6e48")
        mb.face([(BX0, y, Z_FORK), (BX1, y, Z_FORK), (BX1, y2, Z_FORK), (BX0, y2, Z_FORK)], col, hint=UP)
        if on_deck(ym):
            under.face([(BX0, y, Z_FORK - 1.2), (BX1, y, Z_FORK - 1.2), (BX1, y2, Z_FORK - 1.2), (BX0, y2, Z_FORK - 1.2)], WOOD4, hint=(0, 0, -1))
        y = y2
        k += 1
    build(mb, "ROAD_%sLogBridgeB" % PFX)
    build(under, "BLD_%sLogBridgeBUnder" % PFX)


# ---------------------------------------------------------------- rails
# The rail posts stand proud of the rail's face: looks only (DECO_), so a car slides along the rail instead of
# being stopped dead on a post.
POSTS = None


def rail(solid, wall, pa, pb, na, nb, za, zb, ta, tb, top=RAIL_H, cap0=False, cap1=False, post=False, drop=6.0, colours=(WOOD2, WOOD, WOOD3, WOOD4), do_wall=True):
    """A rail along the road's edge pa -> pb; na, nb point out of the road. Its foot goes under the road, an invisible wall behind it."""
    hout = (float(na[0] + nb[0]), float(na[1] + nb[1]), 0.0)
    hin = (-hout[0], -hout[1], 0.0)

    def at(o, p, n, z):
        return (float(p[0] + n[0] * o), float(p[1] + n[1] * o), z)

    solid.face([at(0, pa, na, za), at(0, pb, nb, zb), at(0, pb, nb, zb - drop), at(0, pa, na, za - drop)], colours[3], hint=hout)
    oi, oo = -0.05, 0.6
    mid = min(0.6, top)
    solid.face([at(oi, pa, na, za - 0.25), at(oi, pb, nb, zb - 0.25), at(oi, pb, nb, zb + mid), at(oi, pa, na, za + mid)], colours[0], hint=hin)
    if top > mid:
        solid.face([at(oi, pa, na, za + mid), at(oi, pb, nb, zb + mid), at(oi, pb, nb, zb + top), at(oi, pa, na, za + top)], colours[1], hint=hin)
    solid.face([at(oi, pa, na, za + top), at(oi, pb, nb, zb + top), at(oo, pb, nb, zb + top), at(oo, pa, na, za + top)], colours[2], hint=UP)
    solid.face([at(oo, pa, na, za - 0.8), at(oo, pb, nb, zb - 0.8), at(oo, pb, nb, zb + top), at(oo, pa, na, za + top)], colours[3], hint=hout)
    if cap0:
        solid.face([at(oi, pa, na, za - 0.8), at(oo, pa, na, za - 0.8), at(oo, pa, na, za + top), at(oi, pa, na, za + top)], colours[2], hint=(-float(ta[0]), -float(ta[1]), 0.0))
    if cap1:
        solid.face([at(oi, pb, nb, zb - 0.8), at(oo, pb, nb, zb - 0.8), at(oo, pb, nb, zb + top), at(oi, pb, nb, zb + top)], colours[2], hint=(float(tb[0]), float(tb[1]), 0.0))
    if post:
        c = ((pa[0] + pb[0]) / 2, (pa[1] + pb[1]) / 2)
        zc = (za + zb) / 2
        o = 0.26
        cx, cy = float(c[0] + na[0] * o), float(c[1] + na[1] * o)
        prism(POSTS, circle(cx, cy, 0.52, 8, 0.2), zc + top - 0.5, zc + top + 0.45, WOOD4, top=WOOD3)
    if do_wall:
        wi, wo = 0.75, 1.15
        zl, zh = -1.0, WALL_H
        wall.face([at(wi, pa, na, za + zl), at(wi, pb, nb, zb + zl), at(wi, pb, nb, zb + zh), at(wi, pa, na, za + zh)], ROCK, hint=hin)
        wall.face([at(wo, pa, na, za + zl), at(wo, pb, nb, zb + zl), at(wo, pb, nb, zb + zh), at(wo, pa, na, za + zh)], ROCK, hint=hout)
        wall.face([at(wi, pa, na, za + zh), at(wi, pb, nb, zb + zh), at(wo, pb, nb, zb + zh), at(wo, pa, na, za + zh)], ROCK, hint=UP)


def road_sides():
    global POSTS
    POSTS = MB()
    for k, start in enumerate(range(0, N, 40)):
        solid, wall = MB(), MB()
        for i in range(start, min(start + 40, N)):
            j = (i + 1) % N
            for side in (+1, -1):
                kind = KIND[side][i]
                if kind == 2:
                    continue
                pa, pb = C[i] + NL[i] * W * side, C[j] + NL[j] * W * side
                na, nb = NL[i] * side, NL[j] * side
                ym = (C[i, 1] + C[j, 1]) / 2
                deck = i_f0 <= i < i_f1 and on_deck(ym)
                if kind == 1:
                    rail(solid, wall, pa, pb, na, nb, float(Z[i]), float(Z[j]), T[i], T[j], top=0.25, colours=(HAZ if i % 2 else HAZ2, HAZ, HAZ if i % 2 else HAZ2, WOOD4))
                else:
                    rail(solid, wall, pa, pb, na, nb, float(Z[i]), float(Z[j]), T[i], T[j], cap0=KIND[side][(i - 1) % N] != 0, cap1=KIND[side][j] != 0, post=i % 6 == 0,
                         drop=1.2 if deck else 6.0)
        build(solid, "SOLID_%sRoadSide_%03d" % (PFX, k))
        build(wall, "COL_%sWall_%03d" % (PFX, k))

    # the short bridge: its east rail the whole way, its west rail along the lens
    solid, wall = MB(), MB()
    ys = list(np.arange(F0, F1 - 0.01, -6.0))
    if abs(ys[-1] - F1) > 1e-6:
        ys.append(F1)
    east, west = np.array((1.0, 0.0)), np.array((-1.0, 0.0))
    t = np.array((0.0, -1.0))
    ya, yb = float(EDGE_L[L0, 1]), float(EDGE_L[L1, 1])
    for a, b in zip(ys, ys[1:]):
        deck = on_deck((a + b) / 2)
        rail(solid, wall, np.array((BX1, a)), np.array((BX1, b)), east, east, Z_FORK, Z_FORK, t, t, post=True, drop=1.2 if deck else 6.0)
    # short of the noses, where it would run into the main road's rail: the log piles close that
    wa, wb = ya - 4.5, yb + 4.5
    wys = [wa] + [y for y in ys if wb < y < wa] + [wb]
    for a, b in zip(wys, wys[1:]):
        deck = on_deck((a + b) / 2)
        rail(solid, wall, np.array((BX0, a)), np.array((BX0, b)), west, west, Z_FORK, Z_FORK, t, t, post=True, drop=1.2 if deck else 6.0)
    # the noses where the bridges part and meet: a pile of logs each, hazard-striped
    for y, x, inward in ((ya, float(EDGE_L[L0, 0]), -2.0), (yb, float(EDGE_L[L1, 0]), 2.0)):
        cx, cy = (x + BX0) / 2 - 0.4, y + inward
        prism(solid, circle(cx, cy, 3.0, 10, 0.1), Z_FORK - 6.0, Z_FORK + 0.9, WOOD4, top=WOOD3)
        prism(solid, circle(cx, cy, 2.0, 10, 0.3), Z_FORK + 0.88, Z_FORK + 1.5, HAZ, top=HAZ2)
        prism(wall, circle(cx, cy, 2.8, 8, 0.05), Z_FORK - 1.0, Z_FORK + WALL_H + 0.4, ROCK)
    build(solid, "SOLID_%sLogBridgeRails" % PFX)
    build(wall, "COL_%sLogBridgeWall" % PFX)
    build(POSTS, "DECO_%sRailPosts" % PFX)
    INFO["lens"] = {"north_y": round(ya, 1), "south_y": round(yb, 1)}


# ================================================================ shapes
def circle(cx, cy, r, n=10, phase=0.0):
    return [(cx + r * math.cos(phase + 2 * math.pi * i / n), cy + r * math.sin(phase + 2 * math.pi * i / n)) for i in range(n)]


def prism(mb, pts, z0, z1, col, top=None, bottom=False):
    c = (sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts))
    n = len(pts)
    for i in range(n):
        a, b = pts[i], pts[(i + 1) % n]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=((a[0] + b[0]) / 2 - c[0], (a[1] + b[1]) / 2 - c[1], 0))
    mb.face([(p[0], p[1], z1) for p in pts], top or col, hint=UP)
    if bottom:
        mb.face([(p[0], p[1], z0) for p in pts], col, hint=(0, 0, -1))


def puff(mb, c, r, col, flat=0.8):
    lat, lon = 3, 6
    rings = []
    for i in range(1, lat):
        t = math.pi * i / lat
        rings.append([(c[0] + r * math.sin(t) * math.cos(2 * math.pi * j / lon), c[1] + r * math.sin(t) * math.sin(2 * math.pi * j / lon), c[2] + r * flat * math.cos(t)) for j in range(lon)])
    top, bot = (c[0], c[1], c[2] + r * flat), (c[0], c[1], c[2] - r * flat)
    for j in range(lon):
        k = (j + 1) % lon
        mb.face([top, rings[0][j], rings[0][k]], col, away=c)
        mb.face([rings[0][j], rings[1][j], rings[1][k], rings[0][k]], col, away=c)
        mb.face([bot, rings[-1][j], rings[-1][k]], col, away=c)


def xf(p, loc, yaw, s):
    c, n = math.cos(yaw), math.sin(yaw)
    x, y, z = p[0] * s, p[1] * s, p[2] * s
    return (loc[0] + x * c - y * n, loc[1] + x * n + y * c, loc[2] + z)


def ring_y(y, z, rx, rz, x=0.0, n=6, phase=0.5):
    """A ring across the Y axis (a body's cross-section)."""
    return [(x + rx * math.cos(phase + 2 * math.pi * i / n), y, z + rz * math.sin(phase + 2 * math.pi * i / n)) for i in range(n)]


def loft_y(mb, rings, cols, loc=(0, 0, 0), yaw=0.0, s=1.0, tips=True):
    R = [[xf(p, loc, yaw, s) for p in r] for r in rings]
    for k in range(len(R) - 1):
        a, b = R[k], R[k + 1]
        n = len(a)
        centre = tuple(sum(p[d] for p in a + b) / (2 * n) for d in range(3))
        col = cols[k % len(cols)]
        for i in range(n):
            j = (i + 1) % n
            mb.face([a[i], a[j], b[j], b[i]], col, away=centre)
    if tips:
        for r, other in ((R[0], R[1]), (R[-1], R[-2])):
            c = tuple(sum(p[d] for p in other) / len(other) for d in range(3))
            mb.face(r, cols[0], away=c)


# ================================================================ the set pieces
def raptor(mb, loc, yaw, s=2.0, col="7c7f76", col2=MOSS, plinth=True):
    """CombatDinoRaptorStatue: a stone raptor mid-stride on a mossy plinth, about 5 m long x s."""
    z0 = loc[2]
    if plinth:
        prism(mb, circle(loc[0], loc[1], 2.4 * s, 7, yaw), z0 - 1.0, z0 + 0.45 * s, "7d746a", top="665c52")
        prism(mb, circle(loc[0], loc[1], 1.9 * s, 7, yaw + 0.3), z0 + 0.43 * s, z0 + 0.8 * s, MOSS2, top=MOSS)
        base = (loc[0], loc[1], z0 + 0.78 * s)
    else:
        base = loc
    spine = [ring_y(-3.0, 1.35, 0.06, 0.05), ring_y(-1.6, 1.42, 0.22, 0.2), ring_y(-0.4, 1.45, 0.42, 0.4), ring_y(0.7, 1.62, 0.48, 0.48),
             ring_y(1.15, 2.1, 0.26, 0.28), ring_y(1.5, 2.55, 0.28, 0.27), ring_y(2.0, 2.52, 0.2, 0.16), ring_y(2.45, 2.46, 0.07, 0.06)]
    loft_y(mb, spine, (col, col2, col, col, col, col, col), base, yaw, s)
    for sx, y0, y1, z in ((-0.34, 0.05, 0.55, 0.0), (0.34, -0.25, -0.75, 0.0)):
        leg = [(sx - 0.14, y0 - 0.1, 1.35), (sx + 0.14, y0 - 0.1, 1.35), (sx + 0.14, y0 + 0.35, 1.35), (sx - 0.14, y0 + 0.35, 1.35)]
        foot = [(sx - 0.12, y1, 0.06), (sx + 0.12, y1, 0.06), (sx + 0.12, y1 + 0.52, 0.06), (sx - 0.12, y1 + 0.52, 0.06)]
        A, B = [xf(p, base, yaw, s) for p in leg], [xf(p, base, yaw, s) for p in foot]
        ct = tuple((sum(p[d] for p in A + B)) / 8 for d in range(3))
        for i in range(4):
            k = (i + 1) % 4
            mb.face([A[i], A[k], B[k], B[i]], col, away=ct)
        mb.face(B, col2, hint=UP)
    # the raised sickle arms and a row of plates down the back
    for sx in (-0.38, 0.38):
        a = [xf(p, base, yaw, s) for p in ((sx, 0.85, 1.85), (sx, 1.0, 1.4), (sx * 1.25, 1.6, 1.62))]
        mb.face(a, col2, hint=(sx, 0, 0))
    for y, h in ((-1.4, 0.2), (-0.7, 0.28), (0.0, 0.3), (0.6, 0.26)):
        a = [xf(p, base, yaw, s) for p in ((0, y - 0.25, 1.75 + (0.1 if y > -0.1 else -0.1)), (0, y + 0.25, 1.8 + (0.1 if y > -0.1 else -0.1)), (0, y, 1.9 + h))]
        mb.face(a, "8c3d24", hint=(1, 0, 0))


def brachio():
    """CombatDinoBrachio (6 x 22 x 14): the animatronic long-neck, head along +Y, parked on the crossing's north end. Body, neck, tail and legs
    are separate pieces round their joints (the rig swings them); steel collars and orange service panels say machine, not animal."""
    SKIN, SKIN2, BELLY, STEEL, PANEL = "5f7a6b", "4f7a44", "9db08a", "4a4e54", "d9731a"
    base = (XC + RC, NS_Y + WALK, NS_Z)
    # body
    mb = MB()
    rings = [ring_y(-3.7, 6.5, 1.5, 1.2, n=8), ring_y(-2.0, 6.65, 2.35, 1.75, n=8), ring_y(0.3, 6.75, 2.65, 2.0, n=8), ring_y(2.6, 6.95, 2.3, 1.85, n=8), ring_y(4.0, 7.35, 1.3, 1.15, n=8)]
    loft_y(mb, rings, (SKIN, SKIN2, SKIN, SKIN))
    for y, rx in ((-1.6, 2.47), (0.6, 2.68), (2.2, 2.4)):     # bolted panels along the flanks, proud of the skin
        for s in (-1, 1):
            x = s * rx
            mb.face([(x, y - 0.5, 6.3), (x, y + 0.5, 6.3), (x, y + 0.5, 7.2), (x, y - 0.5, 7.2)], PANEL, hint=(s, 0, 0))
    build(mb, "DECO_%sBrachioBody" % PFX, loc=base)
    # the neck, from its joint in the shoulders
    mb = MB()
    nz = lambda y: 0.15 * y + 0.3 * y * y
    n = [ring_y(y, nz(y), r, r * 0.92, n=6) for y, r in ((-0.4, 1.05), (1.2, 0.8), (2.4, 0.62), (3.4, 0.5), (4.15, 0.42))]
    loft_y(mb, n, (STEEL, SKIN, SKIN2, SKIN))
    zh = nz(4.15)
    head = [ring_y(4.0, zh + 0.12, 0.42, 0.42), ring_y(4.8, zh + 0.28, 0.6, 0.5), ring_y(6.0, zh + 0.15, 0.48, 0.36), ring_y(7.0, zh + 0.02, 0.26, 0.18)]
    loft_y(mb, head, (SKIN, SKIN2, SKIN))
    for s in (-1, 1):
        puff(mb, (s * 0.52, 5.0, zh + 0.48), 0.14, "ffe27a")
    build(mb, "DECO_%sBrachioNeck" % PFX, loc=(base[0], base[1] + 4.0, base[2] + 7.45))
    INFO["brachio_top"] = round(7.45 + zh + 0.28 + 0.5, 2)
    # the tail, from its joint at the rump
    mb = MB()
    t = [ring_y(-d, -0.09 * d + 0.006 * d * d, r, r, n=6) for d, r in ((-0.4, 1.25), (1.7, 0.95), (3.4, 0.65), (5.2, 0.38), (7.3, 0.08))]
    loft_y(mb, t, (STEEL, SKIN, SKIN2, SKIN))
    build(mb, "DECO_%sBrachioTail" % PFX, loc=(base[0], base[1] - 3.7, base[2] + 6.5))
    # four legs, hung from the hips
    hip = 5.25
    for name, x, y in (("LegFL", -2.05, 3.0), ("LegFR", 2.05, 3.0), ("LegBL", -2.05, -2.4), ("LegBR", 2.05, -2.4)):
        mb = MB()
        prism(mb, circle(0, 0, 0.78, 8), -hip, -hip + 0.32, STEEL, top=STEEL)         # the foot pad
        prism(mb, circle(0, 0, 0.62, 8, 0.2), -hip + 0.3, -1.3, SKIN, top=SKIN)       # shin
        prism(mb, circle(0, 0, 0.72, 8, 0.1), -1.32, -0.95, STEEL, top=STEEL)          # the knee collar
        prism(mb, circle(0, 0, 0.82, 8, 0.2), -0.97, 0.5, SKIN2, top=SKIN2)            # thigh
        build(mb, "DECO_%sBrachio%s" % (PFX, name), loc=(base[0] + x, base[1] + y, base[2] + hip))
    mk("MK_BRACHIO_BASE", base)
    mk("MK_BRACHIO_HEAD", (base[0], base[1] + 10.0, base[2]))


def ptero(k, loc):
    """A pterosaur: a long crested head, two wings; it orbits overhead (DriftOrbit)."""
    mb = MB()
    B, W2, C2 = "8c3d24", "a65c2a", "e8c547"
    for s in (-1, 1):
        mb.face([(0, 0.8, 0.0), (0, -0.7, 0.0), (s * 2.2, -0.4, 0.5), (s * 2.4, 0.5, 0.45)], W2, hint=UP)
        mb.face([(s * 2.4, 0.5, 0.45), (s * 2.2, -0.4, 0.5), (s * 5.2, -0.9, -0.25)], B, hint=UP)
    loft_y(mb, [ring_y(-1.2, 0, 0.06, 0.06, n=4), ring_y(0.0, 0, 0.3, 0.26, n=4), ring_y(1.1, 0.05, 0.16, 0.16, n=4), ring_y(2.5, 0.05, 0.05, 0.05, n=4)], (B, B, C2))
    mb.face([(0, 1.2, 0.2), (0, 0.6, 0.2), (0, 0.1, 0.95)], C2, hint=(1, 0, 0))
    build(mb, "DECO_%sPtero_%d" % (PFX, k), loc=loc)


def driftlog(k):
    mb = MB()
    loft_y(mb, [ring_y(-2.6, 0, 0.32, 0.3, n=6), ring_y(-0.8, 0, 0.42, 0.38, n=6), ring_y(1.0, 0, 0.38, 0.36, n=6), ring_y(2.8, 0, 0.26, 0.24, n=6)], (WOOD, WOOD2, WOOD))
    mb.face([(0.3, 0.5, 0.25), (1.1, 1.3, 0.32), (0.3, 1.0, 0.3)], MOSS, hint=UP)
    build(mb, "DECO_%sDriftLog_%d" % (PFX, k), loc=(0, 0, -200.0))


def fern_blades(mb, x, y, z, r, h, col, col2, yaw0=0.0, blades=6):
    """CombatDinoFern: long arching leaves from one foot, two triangles a blade plus a mid-rib bend."""
    for b in range(blades):
        a = yaw0 + 2 * math.pi * b / blades
        dx, dy = math.cos(a), math.sin(a)
        wx, wy = -dy * r * 0.17, dx * r * 0.17
        m = (x + dx * r * 0.55, y + dy * r * 0.55, z + h)
        tip = (x + dx * r, y + dy * r, z + h * 0.32)
        c = col if b % 2 else col2
        mb.face([(x, y, z), (m[0] + wx, m[1] + wy, m[2]), (m[0] - wx, m[1] - wy, m[2])], c, hint=UP)
        mb.face([(m[0] + wx, m[1] + wy, m[2]), tip, (m[0] - wx, m[1] - wy, m[2])], c, hint=UP)


def palm(mb, x, y, z, h, col, rng):
    """A cycad / tree-fern: a scaly trunk and a crown of drooping fronds."""
    lean = rng.uniform(-0.05, 0.05)
    n = 5
    prism(mb, circle(x, y, 0.55 * h / 10.0 + 0.25, n), z - 0.3, z + h * 0.5, "45331f", top="5a4332")
    prism(mb, circle(x + lean * h * 0.5, y, 0.4 * h / 10.0 + 0.18, n, 0.4), z + h * 0.48, z + h, "5a4332", top="4c5a3a")
    cx, cz = x + lean * h * 0.5, z + h
    fr = 2.4 + h * 0.34
    for b in range(9):
        a = 2 * math.pi * b / 9 + rng.uniform(-0.1, 0.1)
        dx, dy = math.cos(a), math.sin(a)
        wx, wy = -dy * fr * 0.13, dx * fr * 0.13
        m = (cx + dx * fr * 0.55, y + dy * fr * 0.55, cz + fr * 0.2)
        t = (cx + dx * fr, y + dy * fr, cz - fr * 0.3)
        c = col if b % 2 else LEAF[(b + 1) % len(LEAF)]
        mb.face([(cx, y, cz), (m[0] + wx, m[1] + wy, m[2]), (m[0] - wx, m[1] - wy, m[2])], c, hint=UP)
        mb.face([(m[0] + wx, m[1] + wy, m[2]), t, (m[0] - wx, m[1] - wy, m[2])], c, hint=UP)


def giant(mb, x, y, z, h, rng):
    """A jungle giant: a buttressed trunk, a canopy of three blobs."""
    r = 0.9 + h * 0.03
    prism(mb, circle(x, y, r * 1.6, 5, 0.3), z - 0.4, z + 2.2, "45331f", top="4b3524")
    prism(mb, circle(x, y, r, 6, 0.1), z + 2.0, z + h * 0.75, "4b3524", top="38261a")
    for c, s in (((0, 0, h * 0.78), h * 0.3), ((h * 0.2, h * 0.08, h * 0.68), h * 0.2), ((-h * 0.17, -h * 0.13, h * 0.72), h * 0.22)):
        puff(mb, (x + c[0], y + c[1], z + c[2]), s, LEAF[rng.randrange(len(LEAF))], flat=0.62)


# ================================================================ land
# Every road's middle: the lap, and the short bridge (the lap's centre line bows up to 38 m away from it).
ROAD_PTS = [(float(C[i, 0]), float(C[i, 1]), float(Z[i])) for i in range(0, N, 2)] + [(0.5 * (BX0 + BX1), float(y), Z_FORK) for y in np.arange(F1, F0 + 0.1, 5.0)]
ROAD_XY = np.array([(p[0], p[1]) for p in ROAD_PTS])


def road_dist(X, Y):
    d = np.full(X.shape, 1e9)
    z = np.zeros_like(X)
    for px, py, pz in ROAD_PTS:
        dd = (X - px) ** 2 + (Y - py) ** 2
        m = dd < d
        d = np.where(m, dd, d)
        z = np.where(m, pz, z)
    return np.sqrt(d), z


def in_meadow(X, Y):
    return (X > XC - RC - 27) & (X < XC + RC + 27) & (Y > NS_Y - WALK - RC - 15) & (Y < NS_Y + WALK + RC + 15)


def land_z(X, Y):
    n = noise2(X, Y)
    base = 2.0 + 1.8 * n
    # the valley's walls north and south, the west end open down the river
    wall = smooth(470.0, 970.0, np.abs(Y - 100.0)) * (70.0 + 12.0 * n) * (1.0 - 0.55 * smooth(-500.0, -1200.0, X))
    base = base + wall
    # the plateau the river falls from
    base = lerp(base, 47.0 + 2.2 * n + wall * 0.7, smooth(445.0, 470.0, X))
    base = base + smooth(760.0, 1300.0, X) * 60.0
    d, nz = road_dist(X, Y)
    z = lerp(nz - 1.6, base, smooth(18.0, 75.0, d))
    z = np.where(d < 30.0, np.minimum(z, nz - 1.6), z)
    # the river's bed and banks
    dr = np.abs(Y - river_c(X))
    h = river_h(X)
    wet = X < 412.0
    bank = lerp(BED_Z + 1.0, z, smooth(0.0, 24.0, dr - h))
    z = np.where(wet & (dr < h), BED_Z, np.where(wet & (dr < h + 24.0), np.minimum(z, bank), z))
    # the channel on the plateau
    ch = (X > 455.0) & (np.abs(Y - 0.5 * (CURT[0] + CURT[1]) - np.where(X > 480.0, 9.0 * np.sin(X / 41.0), 0.0)) < 36.0)
    z = np.where(ch, np.minimum(z, BLOCK_TOP - 0.6), z)
    # the walkers' meadow, flat, a quarter of a metre under the road
    z = np.where(in_meadow(X, Y), NS_Z - 0.25, z)
    return z


def land_colour(z, x, y, steep):
    if z < -2.5:
        return "5c452e"
    if z < -0.8:
        return "66543d"
    if steep > 0.75:
        return ROCK if (int(x) // 30 + int(y) // 30) % 2 else ROCK2
    if abs(z - (NS_Z - 0.25)) < 1e-3:
        return ("579940", "6fa84a", "4f8f45", "5b9040")[(int(x) // 20 + int(y) // 20) % 4]
    if z > 60.0:
        return ("2f4a2b", "35402f", "3f4d33")[(int(x) // 80 + int(y) // 80) % 3]
    return ("266b33", "38853d", "3f7a3a", "4a7838", "2f6a32", "4c7a38")[(int(x) // 40 * 3 + int(y) // 40 * 5) % 6]


CORE_X, CORE_Y = (-900.0, 640.0), (-460.0, 680.0)


def land_grid(xs, ys, chunk, name, skip=None, drop=None):
    X, Y = np.meshgrid(xs, ys)
    Zl = land_z(X, Y)
    if drop is not None:
        Zl = Zl - drop(X, Y)
    step = float(xs[1] - xs[0])
    chunks = {}
    for iy in range(len(ys) - 1):
        for ix in range(len(xs) - 1):
            xa, xb, ya, yb = float(xs[ix]), float(xs[ix + 1]), float(ys[iy]), float(ys[iy + 1])
            if skip and skip(xa, xb, ya, yb):
                continue
            key = (int(math.floor(xa / chunk)), int(math.floor(ya / chunk)))
            mb = chunks.setdefault(key, MB())
            pts = [(xa, ya, float(Zl[iy, ix])), (xb, ya, float(Zl[iy, ix + 1])), (xb, yb, float(Zl[iy + 1, ix + 1])), (xa, yb, float(Zl[iy + 1, ix]))]
            tris = [(pts[0], pts[1], pts[2]), (pts[0], pts[2], pts[3])] if (ix + iy) % 2 == 0 else [(pts[0], pts[1], pts[3]), (pts[1], pts[2], pts[3])]
            for t in tris:
                zc = sum(p[2] for p in t) / 3
                e = max(abs(t[0][2] - t[1][2]), abs(t[1][2] - t[2][2]), abs(t[0][2] - t[2][2])) / step
                mb.face(t, land_colour(zc, xa, ya, e), hint=UP)
    for k, key in enumerate(sorted(chunks)):
        build(chunks[key], "BLD_%s%s_%02d" % (PFX, name, k))
    return Zl


def land():
    xs, ys = np.arange(CORE_X[0], CORE_X[1] + 0.1, 10.0), np.arange(CORE_Y[0], CORE_Y[1] + 0.1, 10.0)
    Zc = land_grid(xs, ys, 256.0, "Land")
    ox, oy = np.arange(-1560.0, 1721.0, 40.0), np.arange(-1180.0, 1341.0, 40.0)

    def skip(xa, xb, ya, yb):
        return xa >= CORE_X[0] + 40 and xb <= CORE_X[1] - 40 and ya >= CORE_Y[0] + 40 and yb <= CORE_Y[1] - 40

    def drop(X, Y):
        # the ring's inner edge sinks under the fine land instead of lying on it
        inside = (X >= CORE_X[0] - 1) & (X <= CORE_X[1] + 1) & (Y >= CORE_Y[0] - 1) & (Y <= CORE_Y[1] + 1)
        return np.where(inside, 3.0, 0.0)

    land_grid(ox, oy, 640.0, "LandFar", skip=skip, drop=drop)
    # the mountains closing the view
    far = MB()
    ring = 72
    rng = random.Random(3)
    peak = [rng.uniform(120.0, 240.0) + 60.0 * math.sin(i * 0.53) for i in range(ring)]
    rad = [(1420.0, lambda z: 30.0), (1520.0, lambda z: z * 0.6), (1640.0, lambda z: z), (1780.0, lambda z: z * 0.6)]
    cols = ("2f4a2b", "3f4d33", "525c4c", "5f7a6b")
    cx0, cy0 = 40.0, 80.0
    for i in range(ring):
        j = (i + 1) % ring
        ai, aj = 2 * math.pi * i / ring, 2 * math.pi * j / ring
        if -0.35 < math.atan2(math.sin(ai), math.cos(ai)) - math.pi < 0.35 or math.pi - 0.28 < ai < math.pi + 0.28:
            k0 = 1   # the river's gap in the west: lower there, far hills only
        else:
            k0 = 0
        for k in range(k0, len(rad) - 1):
            r0, f0 = rad[k]
            r1, f1 = rad[k + 1]
            q = [(cx0 + r0 * math.cos(ai), cy0 + r0 * math.sin(ai), f0(peak[i])), (cx0 + r0 * math.cos(aj), cy0 + r0 * math.sin(aj), f0(peak[j])),
                 (cx0 + r1 * math.cos(aj), cy0 + r1 * math.sin(aj), f1(peak[j])), (cx0 + r1 * math.cos(ai), cy0 + r1 * math.sin(ai), f1(peak[i]))]
            far.face(q, cols[k], hint=(-math.cos(ai), -math.sin(ai), 0.6) if k < 2 else UP)
    build(far, "BLD_%sFarHills" % PFX)
    return Zc, xs, ys


def land_height(Zl, xs, ys, x, y):
    ix = int(np.clip(np.searchsorted(xs, x) - 1, 0, len(xs) - 2))
    iy = int(np.clip(np.searchsorted(ys, y) - 1, 0, len(ys) - 2))
    tx, ty = (x - xs[ix]) / (xs[ix + 1] - xs[ix]), (y - ys[iy]) / (ys[iy + 1] - ys[iy])
    return float(lerp(lerp(Zl[iy, ix], Zl[iy, ix + 1], tx), lerp(Zl[iy + 1, ix], Zl[iy + 1, ix + 1], tx), ty))


# ================================================================ the cliff and the tunnel behind the fall
def cliff():
    rock, solid = MB(), MB()
    Y0, Y1 = TUN0, TUN1
    x0, xr, xe, x1 = BLOCK_X0, 416.4, 434.0, BLOCK_X1
    top, roof = BLOCK_TOP, ROOF
    ledge = TUN_Z - 0.7
    colr = lambda k: (ROCK, ROCK2, ROCK3)[k % 3]
    # the top, the roof over the road and the ledge, its west face above the arcade
    rock.face([(x0, Y0, top), (x1, Y0, top), (x1, Y1, top), (x0, Y1, top)], MOSS2, hint=UP)
    rock.face([(x0, Y0, roof), (xe, Y0, roof), (xe, Y1, roof), (x0, Y1, roof)], "45423d", hint=(0, 0, -1))
    n = 7
    ysv = [Y0 + (Y1 - Y0) * k / n for k in range(n + 1)]
    for k in range(n):
        rock.face([(x0, ysv[k], roof), (x0, ysv[k + 1], roof), (x0, ysv[k + 1], top), (x0, ysv[k], top)], colr(k), hint=(-1, 0, 0))
    # the west face under the roof, closed outside the fall's span
    for ya, yb in ((Y0, CURT[0]), (CURT[1], Y1)):
        rock.face([(x0, ya, ledge), (x0, yb, ledge), (x0, yb, roof), (x0, ya, roof)], ROCK2, hint=(-1, 0, 0))
    solid.face([(x0, Y0, WATER_Z - 3.0), (x0, Y1, WATER_Z - 3.0), (x0, Y1, ledge), (x0, Y0, ledge)], ROCK, hint=(-1, 0, 0))
    solid.face([(x0, Y0, ledge), (416.7, Y0, ledge), (416.7, Y1, ledge), (x0, Y1, ledge)], "45423d", hint=UP)
    # the road's east wall, rough
    for k in range(n):
        xa, xb = xe + (0.3 if k % 2 else 0.0), xe + (0.0 if k % 2 else 0.3)
        solid.face([(xa, ysv[k], TUN_Z - 1.5), (xb, ysv[k + 1], TUN_Z - 1.5), (xb, ysv[k + 1], roof + 0.02), (xa, ysv[k], roof + 0.02)], colr(k + 1), hint=(-1, 0, 0))
    # both portals: over the opening, and its flanks down into the land
    for y, s in ((Y0, -1), (Y1, 1)):
        rock.face([(xr, y, roof), (xe, y, roof), (xe, y, top), (xr, y, top)], ROCK2, hint=(0, s, 0))
        rock.face([(x0, y, WATER_Z - 3.0), (xr, y, WATER_Z - 3.0), (xr, y, top), (x0, y, top)], ROCK, hint=(0, s, 0))
        rock.face([(xe, y, WATER_Z - 3.0), (x1, y, WATER_Z - 3.0), (x1, y, top), (xe, y, top)], ROCK3, hint=(0, s, 0))
        # a rock lintel and two moss curtains to read as a portal from afar
        p = [(xr - 1.2, y - s * 0.1), (xe + 1.2, y - s * 0.1), (xe + 1.2, y + s * 1.2), (xr - 1.2, y + s * 1.2)]
        prism(rock, p, roof - 0.01, roof + 2.4, ROCK3, top=MOSS)
        rock.face([(xr - 1.2, y + s * 1.2, roof - 0.01), (xe + 1.2, y + s * 1.2, roof - 0.01), (xe + 1.2, y - s * 0.1, roof - 0.01), (xr - 1.2, y - s * 0.1, roof - 0.01)], "45423d", hint=(0, 0, -1))
    # the arcade behind the fall
    y = CURT[0] + 4.0
    while y < CURT[1] - 1.0:
        prism(solid, [(406.5, y - 1.6), (409.5, y - 1.6), (409.5, y + 1.6), (406.5, y + 1.6)], ledge - 0.05, roof + 0.05, ROCK3, top=ROCK3)
        y += 12.0
    # the lip the river goes over
    rock.face([(x0 - 0.5, CURT[0], top + 0.6), (x0 - 0.5, CURT[1], top + 0.6), (x0 - 0.5, CURT[1], top - 1.2), (x0 - 0.5, CURT[0], top - 1.2)], "9e9c94", hint=(-1, 0, 0))
    for yy in (CURT[0] - 2.2, CURT[1] + 2.2):   # a boulder either side of the lip
        puff(rock, (x0 + 1.5, yy, top + 0.8), 3.6, ROCK3, flat=0.7)
    rock.face([(x1, Y0, WATER_Z - 3.0), (x1, Y1, WATER_Z - 3.0), (x1, Y1, top), (x1, Y0, top)], ROCK2, hint=(1, 0, 0))
    build(rock, "BLD_%sCliff" % PFX)
    build(solid, "SOLID_%sTunnel" % PFX)
    # torches on the east wall, the roof a ceiling for anything launched in there
    col = MB()
    col.face([(xr, Y0, roof - 0.05), (xe, Y0, roof - 0.05), (xe, Y1, roof - 0.05), (xr, Y1, roof - 0.05)], ROCK, hint=(0, 0, -1))
    build(col, "COL_%sRoof" % PFX)
    tor = MB()
    for k, y in enumerate(np.arange(Y0 + 10.0, Y1, 21.0)):
        prism(tor, [(433.2, y - 0.14), (433.95, y - 0.14), (433.95, y + 0.14), (433.2, y + 0.14)], TUN_Z + 3.2, TUN_Z + 4.8, WOOD4, top=WOOD3)
        prism(tor, circle(433.45, float(y), 0.32, 6), TUN_Z + 4.78, TUN_Z + 5.4, "ffe27a", top="ffa81f")
        mk("MK_TORCH_%02d" % k, (432.4, float(y), TUN_Z + 5.4))
    build(tor, "DECO_%sTorches" % PFX)
    # the fall's sheets in the builder: top corner, bottom corner
    mk("MK_CURTAIN_0A", (404.4, CURT[0], BLOCK_TOP + 0.4))
    mk("MK_CURTAIN_0B", (404.4, CURT[1], WATER_Z - 0.2))
    # thin falls off the escarpment, north and south of the block
    for k, (ya, yb) in enumerate(((150.0, 172.0), (-195.0, -178.0)), start=1):
        side = MB()
        prism(side, [(446.0, ya - 6.0), (480.0, ya - 6.0), (480.0, yb + 6.0), (446.0, yb + 6.0)], -2.0, BLOCK_TOP + 3.5, ROCK2, top=MOSS2)
        foot = MB()
        for m, yy in enumerate(np.linspace(ya, yb, 4)):
            puff(foot, (441.5 + m % 2, float(yy), 3.0), 2.6 + m % 2, FOAM, flat=0.65)
        build(foot, "DECO_%sFallFoot_%d" % (PFX, k))
        build(side, "BLD_%sFallRock_%d" % (PFX, k))
        mk("MK_CURTAIN_%dA" % k, (445.4, ya, BLOCK_TOP + 3.5))
        mk("MK_CURTAIN_%dB" % k, (445.4, yb, -2.0))
    # spray at the main fall's foot
    for k, y in enumerate(np.linspace(CURT[0] + 2, CURT[1] - 2, 9)):
        mb = MB()
        puff(mb, (0, 0, 0), 4.2 + (k % 3), FOAM, flat=0.65)
        puff(mb, (2.4, 1.37, 0.83), 2.73, "eae6dc", flat=0.7)
        build(mb, "DECO_%sSpray_%d" % (PFX, k), loc=(398.0 - (k % 2) * 3.0, float(y), WATER_Z + 1.5))


def trestles():
    mb = MB()
    for y in (74.0, 61.0, 48.0, 35.0, 22.0, 9.0):
        i = min(range(i_f0, i_f1 + 1), key=lambda q: abs(C[q, 1] - y))
        for s in (-1, 1):
            p = C[i] + NL[i] * s * (W - 1.3)
            prism(mb, circle(float(p[0]), float(p[1]), 0.62, 8, 0.2), BED_Z - 1.0, Z_FORK - 1.5, WOOD4, top=WOOD)
        a, b = C[i] - NL[i] * (W - 0.6), C[i] + NL[i] * (W - 0.6)
        t = T[i] * 0.42
        q = [tuple(a - t), tuple(b - t), tuple(b + t), tuple(a + t)]
        prism(mb, q, Z_FORK - 2.1, Z_FORK - 1.22, WOOD2, top=WOOD3, bottom=True)
        for x in (BX0 + 1.1, BX1 - 1.1):
            prism(mb, circle(x, y, 0.55, 8, 0.1), BED_Z - 1.0, Z_FORK - 1.5, WOOD4, top=WOOD)
        prism(mb, [(BX0 + 0.5, y - 0.38), (BX1 - 0.5, y - 0.38), (BX1 - 0.5, y + 0.38), (BX0 + 0.5, y + 0.38)], Z_FORK - 2.05, Z_FORK - 1.22, WOOD2, top=WOOD3, bottom=True)
    build(mb, "BLD_%sLogBridge" % PFX)
    # the island between the bridges, its raptor over the river
    isl = MB()
    i = min(range(i_f0, i_f1 + 1), key=lambda q: abs(C[q, 1] - 40.0))
    x_mid = (float(EDGE_L[i, 0]) + BX0) / 2
    pts = [(x_mid + 7.0 * math.cos(a) * (1.0 + 0.1 * math.sin(3 * a)), 40.0 + 21.0 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 12, endpoint=False)]
    prism(isl, pts, BED_Z - 0.5, WATER_Z + 1.4, ROCK, top=MOSS2)
    raptor(isl, (x_mid, 40.0, WATER_Z + 1.3), math.radians(180.0), s=2.6)
    fern_blades(isl, x_mid + 3.0, 24.0, WATER_Z + 1.35, 2.8, 1.8, LEAF[0], LEAF[4])
    fern_blades(isl, x_mid - 2.6, 56.0, WATER_Z + 1.35, 2.5, 1.5, LEAF[2], LEAF[5])
    build(isl, "BLD_%sIsland" % PFX)


def crossing_signs():
    """The Brachio's crossings: hazard paint across the road 3 cm up, posts at the rail ends with their lamps, warning boards."""
    paint, posts = MB(), MB()
    k = 0
    for xc in (XC + RC, XC - RC):
        for edge in (xc - GAP + 0.2, xc + GAP - 1.5):
            cols = 8
            for c in range(cols):
                y0 = NS_Y - W + 2 * W * c / cols
                y1 = NS_Y - W + 2 * W * (c + 1) / cols
                paint.face([(edge, y0, NS_Z + 0.03), (edge + 1.3, y0, NS_Z + 0.03), (edge + 1.3, y1, NS_Z + 0.03), (edge, y1, NS_Z + 0.03)], HAZ if c % 2 else HAZ2, hint=UP)
        for sx in (-1, 1):
            for sy in (-1, 1):
                px, py = xc + sx * GAP, NS_Y + sy * (W + 0.3)
                prism(posts, circle(px, py, 0.26, 6), NS_Z - 1.0, NS_Z + 2.7, HAZ, top=HAZ2)
                prism(posts, circle(px, py, 0.32, 6, 0.3), NS_Z + 1.0, NS_Z + 1.45, HAZ2, top=HAZ2)
                mk("MK_BEACON_%02d" % k, (px, py, NS_Z + 2.95))
                k += 1
    build(paint, "DECO_%sCrossingPaint" % PFX)
    build(posts, "DECO_%sCrossingPosts" % PFX)
    # boards BOARD m before and after, a long-neck's silhouette in black on yellow
    bd = MB()
    for bx, s in ((XC + RC + BOARD, -1.0), (XC - RC - BOARD, 1.0)):
        for by in (NS_Y + W + 3.0, NS_Y - W - 3.0):
            z = NS_Z - 1.4
            prism(bd, circle(bx, by, 0.18, 6), z, z + 6.0, WOOD4, top=WOOD3)
            f = bx - s * 0.2  # the board faces the coming cars
            hint = (-s, 0, 0)
            hx = lambda y, zz: (f, by + y, z + zz)
            bd.face([hx(-2.2, 3.4), hx(2.2, 3.4), hx(0.0, 7.2)], HAZ, hint=hint)
            f -= s * 0.03
            bd.face([hx(-1.2, 4.0), hx(0.9, 4.0), hx(0.9, 4.75), hx(-1.2, 4.75)], HAZ2, hint=hint)
            bd.face([hx(0.5, 4.75), hx(0.9, 4.75), hx(0.72, 6.1), hx(0.4, 6.1)], HAZ2, hint=hint)
            f += s * 0.03
    build(bd, "DECO_%sCrossingBoards" % PFX)


def fossils(Zl, xs, ys):
    """A giant's bones by the river, inside the riverbank esses: ribs, a spine, a skull."""
    mb = MB()
    x0, y0 = FOSSIL
    for px, py in ((x0 - 13.0, y0), (x0 + 13.0, y0), (x0, y0 - 4.0), (x0, y0 + 4.0), (x0 + 22.0, y0 - 4.0)):
        assert road_near(px, py) > 14.0, "the fossil is on the road"
        assert abs(py - float(river_c(px))) > float(river_h(px)), "the fossil is in the river"
    z0 = land_height(Zl, xs, ys, x0, y0) - 0.2
    for k in range(9):
        x = x0 + (k - 4) * 3.0
        h = 7.0 - abs(k - 4) * 0.75
        for s in (-1, 1):
            a, b, c = (x, y0 + s * 3.0, z0), (x + 0.3, y0 + s * 2.6, z0 + h * 0.6), (x, y0 + s * 0.3, z0 + h)
            for p, q in ((a, b), (b, c)):
                mb.face([(p[0] - 0.28, p[1], p[2]), (p[0] + 0.28, p[1], p[2]), (q[0] + 0.28, q[1], q[2]), (q[0] - 0.28, q[1], q[2])], BONE if k % 2 else BONE2, hint=(0, s, 0.2))
                mb.face([(p[0] - 0.28, p[1], p[2]), (p[0] + 0.28, p[1], p[2]), (q[0] + 0.28, q[1], q[2]), (q[0] - 0.28, q[1], q[2])][::-1], BONE2, hint=(0, -s, -0.2)) if False else None
        puff(mb, (x, y0, z0 + h + 0.2), 0.75, BONE2)
    loft_y(mb, [ring_y(-1.8, 2.6, 1.0, 0.9), ring_y(0.0, 2.5, 1.5, 1.2), ring_y(2.4, 1.9, 0.8, 0.6), ring_y(3.4, 1.3, 0.3, 0.3)], (BONE, BONE2, BONE), (x0 + 19.0, y0 - 2.0, z0), math.radians(-70.0), 1.5)
    build(mb, "BLD_%sFossil" % PFX)
    INFO["fossil_z"] = round(z0, 2)


def beside(x, y, side, off):
    """The point off metres to one side (+1 left of travel, -1 right) of the lap's point nearest (x, y), and the yaw
    (degrees, 0 = +Y) that faces back to the road from there."""
    i = find_i(x, y)
    p = C[i] + NL[i] * side * off
    d = -NL[i] * side
    return float(p[0]), float(p[1]), math.degrees(math.atan2(float(d[1]), float(d[0]))) - 90.0


# the raptor statues: on the start straight, the outside of the big corners, either side of the split's mouth
STATUES = [(-262.0, -110.0, -1, 15.0), (-198.0, -110.0, -1, 15.0), (-60.0, -290.0, -1, 18.0), (290.0, -372.0, -1, 18.0), (425.0, -75.0, -1, 15.0),
           (357.0, 452.0, -1, 18.0), (20.0, 140.0, 1, 18.0), (-100.0, 560.0, -1, 18.0), (-420.0, 470.0, -1, 18.0), (-760.0, 310.0, -1, 18.0),
           (-400.0, 125.0, 1, 16.0), (-400.0, 125.0, -1, 16.0)]


def statues(Zl, xs, ys):
    mb = MB()
    spots = []
    for rx, ry, side, off in STATUES:
        x, y, a = beside(rx, ry, side, off)
        assert road_near(x, y) > 12.0 and abs(y - float(river_c(x))) > float(river_h(x)) + 4.0, "statue at %.0f, %.0f is on the road or in the river" % (x, y)
        spots.append((x, y, a))
    INFO["statues"] = [(round(x), round(y)) for x, y, _ in spots]
    for x, y, a in spots:
        z = land_height(Zl, xs, ys, x, y)
        raptor(mb, (x, y, z), math.radians(a), s=1.45, col=("7c7f76", "8a8a85", "585c54")[int(abs(x)) % 3])
    build(mb, "BLD_%sRaptorStatue" % PFX)


def road_near(x, y):
    return float(np.min((ROAD_XY[:, 0] - x) ** 2 + (ROAD_XY[:, 1] - y) ** 2)) ** 0.5


def jungle(Zl, xs, ys):
    """Trees and ferns in chunks: thick against the rails, thinner further out, never on the road, the meadow, the river or the block."""
    rng = random.Random(21)
    trees, ferns = {}, {}
    def chunk(store, x, y):
        return store.setdefault((int(x // 220), int(y // 220)), MB())
    def free(x, y, margin, road_clear):
        if abs(y - float(river_c(x))) < float(river_h(x)) + margin:
            return False
        if XC - RC - 30 < x < XC + RC + 30 and NS_Y - WALK - RC - 18 < y < NS_Y + WALK + RC + 18:
            return False
        if x > 392.0 and -110.0 < y < 110.0:
            return False
        if x > 448.0 and abs(y - 0.5 * (CURT[0] + CURT[1])) < 60.0:
            return False
        if math.hypot(x - FOSSIL[0] - 5.0, y - FOSSIL[1]) < 22.0:
            return False
        return road_near(x, y) > road_clear
    placed = {"giant": 0, "palm": 0, "fern": 0}
    for _ in range(1500):     # big trees everywhere
        x, y = rng.uniform(-890.0, 630.0), rng.uniform(-450.0, 670.0)
        if not free(x, y, 8.0, 22.0):
            continue
        z = land_height(Zl, xs, ys, x, y)
        if rng.random() < 0.42:
            giant(chunk(trees, x, y), x, y, z, rng.uniform(17.0, 30.0), rng)
            placed["giant"] += 1
        else:
            palm(chunk(trees, x, y), x, y, z, rng.uniform(7.0, 14.0), LEAF[rng.randrange(len(LEAF))], rng)
            placed["palm"] += 1
    for _ in range(820):      # a wall of palms along the road
        i = rng.randrange(N)
        s = rng.choice((-1, 1)) * rng.uniform(12.5, 26.0)
        x, y = float(C[i, 0] + NL[i, 0] * s), float(C[i, 1] + NL[i, 1] * s)
        if not free(x, y, 7.0, 12.0):
            continue
        z = land_height(Zl, xs, ys, x, y)
        palm(chunk(trees, x, y), x, y, z, rng.uniform(5.5, 11.0), LEAF[rng.randrange(len(LEAF))], rng)
        placed["palm"] += 1
    for _ in range(2800):     # ferns thick behind the rails and over the banks
        i = rng.randrange(N)
        s = rng.choice((-1, 1)) * rng.uniform(9.9, 22.0)
        x, y = float(C[i, 0] + NL[i, 0] * s), float(C[i, 1] + NL[i, 1] * s)
        if not free(x, y, 1.0, 9.9) or (x > 392.0 and -70.0 < y < 70.0):
            continue
        z = land_height(Zl, xs, ys, x, y) - 0.05
        fern_blades(chunk(ferns, x, y), x, y, z, rng.uniform(1.8, 4.2), rng.uniform(1.2, 2.6), LEAF[rng.randrange(len(LEAF))], LEAF[rng.randrange(len(LEAF))], rng.uniform(0, 3.0))
        placed["fern"] += 1
    for k, key in enumerate(sorted(trees)):
        build(trees[key], "DECO_%sJungle_%02d" % (PFX, k))
    for k, key in enumerate(sorted(ferns)):
        build(ferns[key], "DECO_%sFern_%02d" % (PFX, k))
    INFO["jungle"] = placed
    # big ferns that sway (the rig's neighbour, DriftWave), on the straights' sides
    # one every LAP / 18 m along the lap, alternating sides, slid on where that spot is taken (tunnel, split, meadow, river, statue)
    sway = []
    taken = [beside(*st)[:2] for st in STATUES]
    for k in range(18):
        side = 1 if k % 2 else -1
        i = int(np.searchsorted(S, (k + 0.3) * LAP / 18.0))
        for _ in range(40):
            i = i % N
            x, y = float(C[i, 0] + NL[i, 0] * side * 14.5), float(C[i, 1] + NL[i, 1] * side * 14.5)
            if (not (x > 380.0 and -120.0 < y < 120.0) and not (i_f0 - 10 <= i <= i_f1 + 10) and not in_meadow(np.array(x), np.array(y))
                    and abs(y - float(river_c(x))) > float(river_h(x)) + 6.0 and road_near(x, y) > 11.5 and all(math.hypot(x - a, y - b) > 10.0 for a, b in taken)):
                sway.append((x, y))
                taken.append((x, y))
                break
            i += 8
    sw = 0
    for x, y in sway:
        z = land_height(Zl, xs, ys, x, y)
        mb = MB()
        fern_blades(mb, 0, 0, 0, 5.2, 3.4, LEAF[sw % len(LEAF)], LEAF[(sw + 3) % len(LEAF)], blades=8)
        build(mb, "DECO_%sFernSway_%02d" % (PFX, sw), loc=(x, y, z - 0.1))
        sw += 1


def start_line():
    mb = MB()
    x0 = START[0]
    cols = 8
    for c in range(cols):
        for r in range(2):
            y0 = -110.0 - W + 2 * W * c / cols
            y1 = -110.0 - W + 2 * W * (c + 1) / cols
            xa, xb = x0 + r * 1.6, x0 + (r + 1) * 1.6
            mb.face([(xa, y0, 0.03), (xb, y0, 0.03), (xb, y1, 0.03), (xa, y1, 0.03)], FOAM if (c + r) % 2 else HAZ2, hint=UP)
    build(mb, "DECO_%sStart" % PFX)


# ================================================================ build
START = (-230.0, -110.0)                # gate 0, the start / finish line
GATE_STEP = 240.0                       # about this far between gates


def gate_stations():
    """Gate 0 on the start line, the rest evenly along the lap after it, each slid off the stretches that take no arch
    (the tunnel, the split, the Brachio's crossings) to the nearer end of that stretch."""
    i0 = find_i(*START)
    s0 = float(S[i0])
    keep_out = [(s_t0 - 12.0, s_t1 + 12.0), (float(S[i_f0]) - 15.0, float(S[i_f1]) + 15.0),
                (find_s(XC + RC + GAP + 25.0, NS_Y), find_s(XC - RC - GAP - 25.0, NS_Y))]
    n = int(round(LAP / GATE_STEP))
    out = [i0]
    for k in range(1, n):
        s = (s0 + k * LAP / n) % LAP
        for a, b in keep_out:
            if a <= s <= b:
                s = a if s - a < b - s else b
        out.append(int(np.argmin(np.abs(S - s))))
    gaps = [(float(S[out[(k + 1) % n]]) - float(S[out[k]])) % LAP for k in range(n)]
    assert all(140.0 <= g <= 320.0 for g in gaps), "gates %s m apart" % [round(g) for g in gaps]
    return out


def markers():
    pts = []
    picked = []
    for k, i in enumerate(gate_stations()):
        px, py, pz = float(C[i, 0]), float(C[i, 1]), float(Z[i])
        mk("MK_GATE_%02d" % k, (px, py, pz), face_dir_deg(float(T[i, 0]), float(T[i, 1])))
        pts.extend((round(px, 3), round(py, 3), round(pz, 3)))
        picked.append(i)
    spawns = []
    for k in range(8):
        x = START[0] - 10.0 - 7.0 * k
        y = -110.0 + (3.5 if k % 2 == 0 else -3.5)
        mk("MK_SPAWN_%02d" % (k + 1), (x, y, 0.05), face_dir_deg(1.0, 0.0))
        spawns.append((round(x, 1), y))
    mk("MK_FALL_Y", (0, 0, float(Z.min()) - 10.0))
    y0, y1 = NS_Y + WALK, NS_Y - WALK
    mk("MK_BRACHIO_A0", (XC + RC, y0, NS_Z))
    mk("MK_BRACHIO_A1", (XC + RC, y1, NS_Z))
    mk("MK_BRACHIO_B0", (XC - RC, y1, NS_Z))
    mk("MK_BRACHIO_B1", (XC - RC, y0, NS_Z))
    # the river's line (for the drifting logs), downstream
    for k, x in enumerate(np.arange(392.0, -1000.0, -50.0)):
        mk("MK_RIVER_%02d" % k, (float(x), float(river_c(x)), WATER_Z - 0.1))
    path = [round(float(c), 3) for i in range(0, N, 2) for c in (C[i, 0], C[i, 1], Z[i])]
    json.dump({"gates": pts, "path": path}, open(OUT_PATH, "w", encoding="utf-8"))
    return picked, spawns


river()
road()
short_bridge()
road_sides()
Zl, lxs, lys = land()
cliff()
trestles()
crossing_signs()
fossils(Zl, lxs, lys)
statues(Zl, lxs, lys)
jungle(Zl, lxs, lys)
start_line()
brachio()
for k, (x, y, z) in enumerate(((60.0, -40.0, 92.0), (-260.0, 150.0, 74.0), (280.0, 220.0, 110.0), (-120.0, -210.0, 85.0), (420.0, -160.0, 100.0), (-470.0, 40.0, 60.0))):
    ptero(k, (x, y, z))
for k in range(6):
    driftlog(k)
gate_idx, spawns = markers()

# numbers to check
slopes = np.abs(np.diff(Z)) / np.maximum(SEG[:-1], 1e-6)
turn = []
for i in range(N):
    a, b = C[(i + 1) % N] - C[i], C[(i + 2) % N] - C[(i + 1) % N]
    ang = abs(math.atan2(a[0] * b[1] - a[1] * b[0], float(np.dot(a, b))))
    if ang > 1e-5:
        turn.append(float(np.hypot(*a)) / ang)
straights = []
run = 0.0
for i in range(N):
    if abs(T[i, 0] * T[(i + 1) % N, 1] - T[i, 1] * T[(i + 1) % N, 0]) < 1e-4:
        run += SEG[i]
    else:
        if run > 60:
            straights.append(round(run))
        run = 0.0
# the nearest other part of the lap (more than 150 m away along it), centre to centre: two roads and their walls fit in 30 m
closest = 1e9
for i in range(0, N, 2):
    ds = np.abs(S - S[i])
    ds = np.minimum(ds, LAP - ds)
    d = np.hypot(C[:, 0] - C[i, 0], C[:, 1] - C[i, 1])
    closest = min(closest, float(np.min(np.where(ds > 150.0, d, 1e9))))
wet = [i for i in range(N) if C[i, 0] < 408.0 and not (-440.0 < C[i, 0] < -360.0 and F1 - 30.0 < C[i, 1] < F0 + 30.0)
       and abs(C[i, 1] - float(river_c(C[i, 0]))) < float(river_h(C[i, 0])) + 14.0]
assert closest > 30.0 and not wet and min(turn) > 25.0 and slopes.max() < 0.08, (closest, wet[:3], min(turn), slopes.max())
INFO["track"] = {"closest_other_part_m": round(closest, 1),"lap_m": round(LAP, 1), "samples": N, "z_min": float(Z.min()), "z_max": float(Z.max()), "max_slope": round(float(slopes.max()), 4), "min_radius": round(min(turn), 1),
                 "gates": len(gate_idx), "gate_s": [round(float(S[i])) for i in gate_idx], "spawns": spawns, "straights_m": straights,
                 "bow_len": round(float(S[i_f1] - S[i_f0]), 1), "short_len": F0 - F1, "river_at_bridges": [round(float(river_c(-400) - river_h(-400)), 1), round(float(river_c(-400) + river_h(-400)), 1)]}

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
print("BUILD_INFO " + json.dumps({k: v for k, v in INFO.items() if k not in ("objects", "snapped")}))
print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
