# Askeri Poligon (SAVAŞ YARIŞI 1): a dusty steppe military proving ground at hard noon.
# Whole-scene track model in the race tracks' prefix convention (ROAD_/COL_/DECO_/MK_), exported to
# Assets/_Game/Art/Arenas/CombatPoligon.fbx; centre line to ArtSource/Tracks/CombatPoligon.path.json (the same format as the
# race tracks', read by PrototypeBuilder.LoadTrackPath). Unity side: PrototypeBuilder.CombatPoligon.cs, CombatPoligonShow.cs.
#
# Layout (Blender x east, y north, z up; everything flat at z = 0): a winding 4.7 km circuit (v2; v1 was a 2.64 km rectangle),
# 21 filleted corners (CORNERS), no straight over ~410 m, the tightest bend the NE hairpin (radius 35). In driving order:
#   START STRAIGHT (y -190, +x, 408 m): grid and start, the target dummies sliding across the road on three rails, the firing
#     range's berm on the outside (paper targets, flags), the firing line, trucks and range tower on the infield
#   fast kinks right (r 250) and left (r 300) down to y -357, the long SE sweeper (r 160, 90 deg) onto the east leg
#   S-bend (r 60 right, r 80 left), the ammunition-store straight north (312 m; igloos outside, the tumbleweeds blow across)
#   the NE HAIRPIN (180 deg, r 35), a short drop south, right (r 110) onto
#   the HANGAR STRAIGHT (y 190, -x): the HANGAR SPLIT - straight on through the hangar (15 m lane, S-bend, dark, no boxes,
#     51 m shorter) or round it on the wide bypass (18 m, two 45-degree S-bends, where the pickup rows and the bots go),
#     then the TANK CHICANE: three barricades of two tank hulls each, alternate sides, road widened to 31 m, 14 m free
#   right out of it (r 60), the NW sweeper (r 150, 90 deg), down the west side into the ESSES (left r 70, right r 50, left r 70),
#   the tank-park straight south (191 m), two lefts (r 70, r 40) round the SW back up onto the start straight.
# Gates (MK_GATE_): ~265 m apart (make_gates), none on either branch of the split (that one gap is 455 m).
#
# Road 18 m (lane 15 m). All road faces share z = 0 and never overlap: the route is one closed strip; the lane butts on it by
# two fan-triangulated wedges that use the strip's own edge vertices.
# Rails 1.4 m (visible), COL_ ribbons to z = 5 m. The terrain has no collider: a car thrown out falls to MK_FALL_Y (-10) and
# the race puts it back at its last gate.
#
# usage: blender -b --factory-startup --python CombatPoligon.py
import sys, os, math, json, random
BASE = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))  # any machine
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy
import numpy as np
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "CombatPoligon.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "CombatPoligon.blend")
OUT_REP = os.path.join(BASE, "ArtSource", "Maps", "_build", "CombatPoligon_report.json")
OUT_PATH = os.path.join(BASE, "ArtSource", "Tracks", "CombatPoligon.path.json")

# ---------------------------------------------------------------- palette: existing cells only
# The palette's real cells (Art/City/city_palette.png, surfaces per Art/Surfaces/surfaces.json) for the colours used below.
REMAP = {
    "8c8c8c": "858585", "808080": "7a7f86", "6e7074": "6b6e66", "33333b": "333339",   # concrete, asphalt
    "1a1a1c": "2e2c2a", "2b261f": "2a2826", "5c452e": "5b5146", "66543d": "5b5146", "665c52": "5b5146",   # rubber, scorched earth, rock
    "30475c": "2f4468", "337342": "56603a", "9e2e24": "a82a22",   # drums
    "4a4e54": "4a4f57", "8e949b": "8f979f", "e6e6e6": "e6e6ea", "cc1f1a": "d62828", "e63326": "e63c32",   # steel, signs
    "59401f": "5f3e22", "734c2e": "734d29", "7a5a3a": "9c4f32",   # wood, rust
    "8a6a44": "8c7f6b", "8a6e48": "8c7f6b", "b08a5a": "8c7f6b", "a8845a": "8d8770", "b89868": "b5a784", "be9c70": "b5a784", "b89966": "b5a784",   # the dust: Sand, never the Hay cell (map revision)
    "6b5c33": "6a6640", "8a8458": "8d8770", "4c4729": "4d5c2b",   # dry tufts
    "b0afa8": "b9b8b0", "b8b5ad": "b8b8b2",   # pale concrete
}

def _strict_cell_of(h):
    h2 = h.lower().lstrip("#")
    h2 = REMAP.get(h2, h2)
    c = L._P["cache"].get(h2)
    if c:
        return c
    rgb = tuple(int(h2[i:i + 2], 16) for i in (0, 2, 4)) + (255,)
    for cy in range(16):
        for cx in range(16):
            if L._cellpx(cx, cy) == rgb:
                L._P["cache"][h2] = (cx, cy)
                return (cx, cy)
    raise RuntimeError("colour not in the palette: " + h2)
L.cell_of = _strict_cell_of

# Map revision (ART_BIBLE §3): the circuit on the AsphaltWorn cell, a step darker than the dust round it, so the road
# reads from the ground (it was the same pale concrete grey as the steppe).
ROADC = ["55555e", "55555e", "5a5a60", "55555e"]
ROADPATCH = "4a4d55"
LANEC = ["2b2b30", "2d2b29", "29292e"]
PAINT = "eae6dc"
YEL = "e8c547"
BLK = "1f1f24"
CONC = ["b0afa8", "9a9a94", "8e8d86", "b8b5ad"]
CONCD = ["6b6e66", "62626a", "7a7c74"]
OLIVE = ["56603a", "4e5e48", "5e6b3c", "4c5a3a"]
OLIVED = "3f4d33"
RUST = ["8a4a24", "69391c", "a65c2a", "7a5a3a"]
SOOT = ["2a2a2e", "1f1f24", "2d2b29"]
STEEL = ["62666c", "8a8d92", "5c6068", "4a4e54"]
DUST = ["b89868", "be9c70", "b08a5a", "a8845a"]
DUSTDRY = ["b8a56a", "8e7f4c", "b89966"]
ROCK = ["8d8478", "7d746a", "9e9c94", "665c52"]
TUFT = ["8e7f4c", "6b5c33", "8a8458", "4c4729"]
SAND = ["c8b88c", "b5a784", "d8c68a", "8a8458"]
WOOD = ["6b4a2e", "734c2e", "7a5a3c", "5a4332"]
RED = "cc1f1a"
WHITE = "e6e6e6"
RUB = "1a1a1c"
GLASS = "3b4f60"
LAMP = "ffe27a"
GLOWRED = "ff591a"

# ---------------------------------------------------------------- helpers
class XF:
    """Everything a prop draws, moved and turned (about z) into place. Boxes skip bottoms by default (props on the ground)."""
    def __init__(self, mb, x=0.0, y=0.0, z=0.0, yaw=0.0):
        self.mb, self.x, self.y, self.z = mb, x, y, z
        self.c, self.s = math.cos(yaw), math.sin(yaw)

    def p(self, q):
        return (self.x + q[0] * self.c - q[1] * self.s, self.y + q[0] * self.s + q[1] * self.c, self.z + q[2])

    def v(self, q):
        return (q[0] * self.c - q[1] * self.s, q[0] * self.s + q[1] * self.c, q[2])

    def sub(self, x=0.0, y=0.0, z=0.0, yaw=0.0):
        o = self.p((x, y, z))
        return XF(self.mb, o[0], o[1], o[2], math.atan2(self.s, self.c) + yaw)

    def face(self, pts, color, hint=None, away=None):
        return self.mb.face([self.p(q) for q in pts], color, hint=self.v(hint) if hint is not None else None,
                            away=self.p(away) if away is not None else None)

    def box(self, x0, x1, y0, y1, z0, z1, col, top=None, skip=("-z",)):
        c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
        if "+z" not in skip: self.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col, away=c)
        if "-z" not in skip: self.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], col, away=c)
        if "+x" not in skip: self.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], col, away=c)
        if "-x" not in skip: self.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], col, away=c)
        if "+y" not in skip: self.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], col, away=c)
        if "-y" not in skip: self.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], col, away=c)

    def cyl(self, cx, cy, z0, z1, r, n, col, top=None, r2=None, cap=True):
        r2 = r if r2 is None else r2
        ring = [(math.cos(2 * math.pi * k / n), math.sin(2 * math.pi * k / n)) for k in range(n)]
        for k in range(n):
            a, b = ring[k], ring[(k + 1) % n]
            self.face([(cx + a[0] * r, cy + a[1] * r, z0), (cx + b[0] * r, cy + b[1] * r, z0),
                       (cx + b[0] * r2, cy + b[1] * r2, z1), (cx + a[0] * r2, cy + a[1] * r2, z1)], col, away=(cx, cy, (z0 + z1) / 2))
        if cap and r2 > 1e-4:
            self.face([(cx + a[0] * r2, cy + a[1] * r2, z1) for a in ring], top or col, hint=(0, 0, 1))

    def beam(self, a, b, r, col, n=4, caps=True):
        A, B = np.array(a, float), np.array(b, float)
        d = B - A
        L_ = float(np.linalg.norm(d))
        if L_ < 1e-6:
            return
        d /= L_
        u = np.cross(d, (0, 0, 1))
        if np.linalg.norm(u) < 1e-3:
            u = np.cross(d, (1, 0, 0))
        u /= np.linalg.norm(u)
        w = np.cross(d, u)
        ang = [(2 * math.pi * (k + 0.5) / n) for k in range(n)]
        ra = [A + (u * math.cos(t) + w * math.sin(t)) * r for t in ang]
        rb = [B + (u * math.cos(t) + w * math.sin(t)) * r for t in ang]
        mid = tuple((A + B) / 2)
        for k in range(n):
            j = (k + 1) % n
            self.face([tuple(ra[k]), tuple(ra[j]), tuple(rb[j]), tuple(rb[k])], col, away=mid)
        if caps:
            self.face([tuple(p) for p in ra], col, hint=tuple(-d))
            self.face([tuple(p) for p in rb], col, hint=tuple(d))

def W(mb):
    return XF(mb)

def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)

# ---------------------------------------------------------------- the route
ROAD_HW = 9.0
LANE_HW = 7.5
CHIC_HW = 15.5
NORTH = 190.0      # the hangar / chicane straight (driven -x)
SOUTH = -190.0     # the start straight past the firing range (driven +x)
# the split: a straight line through the hangar, the bypass out to y 265
XB = (290.0, 215.0, 75.0, 0.0)
BYP_Y = 265.0
HANGAR_X = 145.0
HANGAR_HL = 40.0   # half length (along the road)
HANGAR_HW = 20.0
CHIC_X = (-130.0, -190.0, -250.0)
CHIC_SIDE = (-1, 1, -1)   # the side (y) of the road's middle the barricade closes
START_X = -440.0
S1_X0 = -505.0     # where the start straight begins (corner 0's arc ends)

# The circuit's corner polygon (x, y, fillet radius), driven in this order; the route is its fillet: arcs joined by straights.
CORNERS = [
    (-560.0, SOUTH, 55.0),                  # 0  SW: left onto the start straight
    (-30.0, SOUTH, 250.0),                  # 1  fast kink right, out of the firing range
    (260.0, -357.0, 300.0),                 # 2  fast kink left
    (690.0, -357.0, 160.0),                 # 3  the long SE sweeper, left, onto the east leg
    (690.0, -130.0, 60.0),                  # 4  S-bend: right ...
    (790.0, -30.0, 80.0),                   # 5  ... and left, onto the ammunition-store straight
    (790.0, 350.0, 35.0),                   # 6  the NE HAIRPIN, left 90 ...
    (720.0, 350.0, 35.0),                   # 7  ... left 90 (one 180-degree turn of radius 35)
    (720.0, NORTH, 110.0),                  # 8  right, onto the hangar straight
    (XB[0], NORTH, 70.0), (XB[1], BYP_Y, 60.0), (XB[2], BYP_Y, 60.0), (XB[3], NORTH, 70.0),   # 9-12 the bypass round the hangar
    (-430.0, NORTH, 60.0),                  # 13 right, out of the chicane straight
    (-560.0, 320.0, 150.0),                 # 14 the NW sweeper, left
    (-760.0, 120.0, 120.0),                 # 15 left, down the west side
    (-760.0, -20.0, 70.0),                  # 16 the ESSES: left ...
    (-690.0, -90.0, 50.0),                  # 17 ... right ...
    (-760.0, -160.0, 70.0),                 # 18 ... left, onto the tank-park straight
    (-760.0, -450.0, 70.0),                 # 19 left (SW)
    (-560.0, -450.0, 40.0),                 # 20 left, up to the start
]

def fillet_route(corners, ds=8.0):
    n = len(corners)
    pts = []
    for i in range(n):
        p0 = np.array(corners[i - 1][:2]); p1 = np.array(corners[i][:2]); p2 = np.array(corners[(i + 1) % n][:2])
        r = corners[i][2]
        d0 = (p1 - p0) / np.linalg.norm(p1 - p0); d1 = (p2 - p1) / np.linalg.norm(p2 - p1)
        turn = math.acos(max(-1, min(1, float(d0 @ d1))))
        t = r * math.tan(turn / 2)
        a = p1 - d0 * t; b = p1 + d1 * t
        sign = 1.0 if d0[0] * d1[1] - d0[1] * d1[0] > 0 else -1.0   # + left turn
        nrm = np.array((-d0[1], d0[0])) * sign
        c = a + nrm * r
        arcsteps = max(3, int(math.ceil(r * turn / 5.0)))
        arc = []
        for k in range(arcsteps + 1):
            th = sign * turn * k / arcsteps
            v = a - c
            arc.append((c[0] + v[0] * math.cos(th) - v[1] * math.sin(th), c[1] + v[0] * math.sin(th) + v[1] * math.cos(th)))
        # the straight from the previous arc's end to this arc's start is added below
        pts.append(arc)
    out = []
    for i in range(n):
        arc = pts[i]
        out.extend(arc)
        e = np.array(arc[-1]); s = np.array(pts[(i + 1) % n][0])
        L_ = float(np.linalg.norm(s - e))
        steps = max(1, int(round(L_ / ds)))
        for k in range(1, steps):
            q = e + (s - e) * k / steps
            out.append((float(q[0]), float(q[1])))
    return np.array(out, float)


def _dedupe(P):
    """drops points within half a metre of the one before (a zero-length straight leaves one twice)"""
    keep = [0]
    for i in range(1, len(P)):
        if np.linalg.norm(P[i] - P[keep[-1]]) > 0.5:
            keep.append(i)
    if np.linalg.norm(P[keep[-1]] - P[0]) <= 0.5:
        keep.pop()
    return P[keep]

R = _dedupe(fillet_route(CORNERS))
N = len(R)

def tangents(P):
    t = np.roll(P, -1, axis=0) - np.roll(P, 1, axis=0)
    return t / np.linalg.norm(t, axis=1)[:, None]

T = tangents(R)
LN = np.stack([-T[:, 1], T[:, 0]], axis=1)   # left of travel

def road_hw(x, y):
    if abs(y - NORTH) < 0.01 and -310.0 < x < -70.0:
        return ROAD_HW + (CHIC_HW - ROAD_HW) * smooth(-82.0, -112.0, x) * (1 - smooth(-268.0, -298.0, x))
    return ROAD_HW

HW = np.array([road_hw(p[0], p[1]) for p in R])
LE = R + LN * HW[:, None]
RE = R - LN * HW[:, None]

# the fork's indices on the route
north_ids = [i for i in range(N) if R[i, 1] > NORTH + 0.01 and T[i, 0] < 0.2 and R[i, 0] < XB[0] + 40 and R[i, 0] > XB[3] - 40]
i_d = min(north_ids)            # first point off the straight
i_m = max(north_ids)            # last
j1 = next(i for i in range(i_d, i_m) if LE[i, 1] >= NORTH + LANE_HW)
j2 = next(i for i in range(i_m, i_d, -1) if LE[i, 1] >= NORTH + LANE_HW)
LANE_S0 = NORTH - ROAD_HW
XL1, XL2 = float(LE[j1, 0]), float(LE[j2, 0])
XDIV1, XDIV2 = float(LE[i_d - 1, 0]), float(LE[i_m + 1, 0])

def lane_shift(x):
    """the S-bend inside the hangar"""
    u = (HANGAR_X + HANGAR_HL - x)
    if u <= 2 or u >= 78:
        return 0.0
    if u < 22:
        return 4.0 * smooth(2, 22, u)
    if u < 58:
        return 4.0 - 8.0 * smooth(22, 58, u)
    return -4.0 + 4.0 * smooth(58, 78, u)

LX = [XL1]
x_ = XL1 - 7.0
for x_ in np.arange(XL1 - 7.0, XL2 + 3.0, -6.0):
    LX.append(float(x_))
LX.append(XL2)
LANE_S, LANE_N = [], []
for x_ in LX:
    sh = lane_shift(x_)
    s_ = NORTH - LANE_HW + sh
    taper = min(smooth(0.0, 18.0, XL1 - x_), smooth(0.0, 18.0, x_ - XL2))
    LANE_S.append(LANE_S0 + (s_ - LANE_S0) * taper)
    LANE_N.append(NORTH + LANE_HW + sh)
LANE_N[0] = float(LE[j1, 1])
LANE_N[-1] = float(LE[j2, 1])
LANE_S = np.array(LANE_S); LANE_N = np.array(LANE_N); LX = np.array(LX)
F1 = (XL1, LANE_S0)
F2 = (XL2, LANE_S0)

# ---- the three rings of rail (each with the road on the given side of its travel)
right_ring = [tuple(p) for p in RE]                                 # road on its left
ids = [(i_m + 1 + k) % N for k in range((i_d - 1 - (i_m + 1)) % N + 1)]
left_ring = [tuple(LE[i]) for i in ids] + [(float(x), float(y)) for x, y in zip(LX, LANE_S)]    # road on its right
island_ring = [tuple(LE[i]) for i in range(j1, j2 + 1)] + [(float(x), float(y)) for x, y in zip(LX[-2:0:-1], LANE_N[-2:0:-1])]  # road on its right
RINGS = [(np.array(right_ring), -1), (np.array(left_ring), 1), (np.array(island_ring), 1)]

def seg_dist(px, py, poly):
    """distance from each (px, py) to the closed polyline poly"""
    px = np.atleast_1d(np.asarray(px, float)); py = np.atleast_1d(np.asarray(py, float))
    a = poly; b = np.roll(poly, -1, axis=0)
    ab = b - a
    l2 = np.maximum(ab[:, 0] ** 2 + ab[:, 1] ** 2, 1e-9)
    best = np.empty(px.shape)
    for c0 in range(0, len(px), 256):   # points x segments, in chunks
        wx = px[c0:c0 + 256, None] - a[None, :, 0]; wy = py[c0:c0 + 256, None] - a[None, :, 1]
        t = np.clip((wx * ab[None, :, 0] + wy * ab[None, :, 1]) / l2[None, :], 0, 1)
        dx = wx - t * ab[None, :, 0]; dy = wy - t * ab[None, :, 1]
        best[c0:c0 + 256] = (dx * dx + dy * dy).min(axis=1)
    return np.sqrt(best)

# ---------------------------------------------------------------- the bots' line
def bot_path():
    pts = []
    for p in R:
        x, y = p
        if abs(y - NORTH) < 0.01 and -320 < x < -60:
            # the slalom through the barricades: the free half of the road at each
            off = 0.0
            xs = [-98.0] + list(CHIC_X) + [-282.0]
            ys = [0.0] + [-s * 8.2 for s in CHIC_SIDE] + [0.0]
            for k in range(len(xs) - 1):
                if xs[k + 1] <= x <= xs[k]:
                    u = (xs[k] - x) / (xs[k] - xs[k + 1])
                    u = u * u * (3 - 2 * u)
                    off = ys[k] + (ys[k + 1] - ys[k]) * u
            y = y + off
        pts.append((x, y))
    pts = np.array(pts)
    # resampled every 8 m
    seg = np.linalg.norm(np.roll(pts, -1, axis=0) - pts, axis=1)
    S = np.concatenate([[0], np.cumsum(seg)])
    total = S[-1]
    m = int(round(total / 8.0))
    out = []
    for k in range(m):
        s = total * k / m
        i = int(np.searchsorted(S, s, side="right") - 1)
        i = min(i, len(pts) - 1)
        u = (s - S[i]) / max(seg[i], 1e-9)
        q = pts[i] + (pts[(i + 1) % len(pts)] - pts[i]) * u
        out.append((float(q[0]), float(q[1])))
    return np.array(out), total

PATH, PATH_LEN = bot_path()

GATE_MAX = 280.0   # the longest gap between gates, but the one across the split (no gate may stand on either branch)

def make_gates():
    """gate 0 on the start line; a gate just before the split, one between the split's end and the chicane, one after the
    chicane; the rest spread evenly so no gap passes GATE_MAX. None on the fork (a car through the hangar must pass them
    all), the hangar's mouths or the chicane's widened stretch. (x, y, tx, ty, route index)"""
    seg = np.linalg.norm(np.roll(R, -1, axis=0) - R, axis=1)
    total = float(seg.sum())
    g0 = int(np.argmin(np.linalg.norm(R - np.array((START_X, SOUTH)), axis=1)))
    order = [(g0 + k) % N for k in range(N)]
    S = np.concatenate([[0.0], np.cumsum([seg[i] for i in order])])[:-1]
    pos = {i: q for q, i in enumerate(order)}
    bad = np.zeros(N, bool)
    for k in range((i_m + 1 + 2 - (i_d - 1 - 2)) % N + 1):   # the fork, two points either side
        bad[(i_d - 1 - 2 + k) % N] = True
    chic = [i for i in range(N) if HW[i] > ROAD_HW + 0.01]
    for i in chic:
        for d in range(-2, 3):
            bad[(i + d) % N] = True
    qa = max(q for q in range(pos[(i_d - 1) % N]) if not bad[order[q]])           # before the split
    qb = next(q for q in range(pos[(i_m + 1) % N], N) if not bad[order[q]])      # after it
    qc = next(q for q in range(max(pos[i] for i in chic), N) if not bad[order[q]])   # after the chicane
    qs = [0, qa, qb, qc]
    if qc - qb > 1:   # between the split and the chicane: in the middle of the free stretch there
        free = [q for q in range(qb, qc) if not bad[order[q]]]
        qs[2] = free[len(free) // 2] if S[qc] - S[free[len(free) // 2]] <= GATE_MAX else qb
    picks = []
    for k in range(len(qs)):
        q0 = qs[k]; q1 = qs[(k + 1) % len(qs)]
        s0 = S[q0]; s1 = S[q1] if q1 > q0 else total
        picks.append(q0)
        if k == 1:
            continue   # across the split
        m = int(math.ceil((s1 - s0) / GATE_MAX)) - 1
        for j in range(1, m + 1):
            want = s0 + (s1 - s0) * j / (m + 1)
            q = min((q for q in range(N) if not bad[order[q]]), key=lambda q: abs(S[q] - want))
            picks.append(q)
    out = []
    for q in sorted(set(picks)):
        i = order[q]
        if q == 0:
            out.append((START_X, SOUTH, 1.0, 0.0, g0))
        else:
            out.append((round(float(R[i, 0]), 2), round(float(R[i, 1]), 2), float(T[i, 0]), float(T[i, 1]), i))
    return out, S, order

GATES_FULL, _GATE_S, _GATE_ORDER = make_gates()
GATES = [g[:4] for g in GATES_FULL]

def gate_gaps():
    """the gaps between consecutive gates along the route (the last back to the start)"""
    pos = {i: q for q, i in enumerate(_GATE_ORDER)}
    s = [float(_GATE_S[pos[g[4]]]) for g in GATES_FULL]
    total = float(np.linalg.norm(np.roll(R, -1, axis=0) - R, axis=1).sum())
    return [round((s[(k + 1) % len(s)] - s[k]) % total, 1) for k in range(len(s))]

def rows_check():
    """where CombatRaceMode.PlacePickups puts its rows (start + 90, then every 170, not within 90 of the finish)"""
    n = len(PATH)
    g0 = int(np.argmin(np.linalg.norm(PATH - np.array((START_X, SOUTH)), axis=1)))
    out, trav, nxt = [], 0.0, 90.0
    for st in range(n):
        i = (g0 + st) % n
        a, b = PATH[i], PATH[(i + 1) % n]
        seg = float(np.linalg.norm(b - a))
        while nxt <= trav + seg and nxt < PATH_LEN - 90.0:
            c = a + (b - a) * (nxt - trav) / max(seg, 1e-6)
            along = (b - a) / max(seg, 1e-6)
            ac = np.array((-along[1], along[0]))
            out.append((round(float(c[0]), 1), round(float(c[1]), 1),
                        [(round(float((c + ac * k * 4.5)[0]), 1), round(float((c + ac * k * 4.5)[1]), 1)) for k in (-1, 0, 1)]))
            nxt += 170.0
        trav += seg
    return out

def barricade_boxes():
    """(x0, x1, y0, y1) of what closes the road at each barricade"""
    out = []
    for x, s in zip(CHIC_X, CHIC_SIDE):
        if s < 0:
            out.append((x - 2.6, x + 2.6, NORTH - CHIC_HW - 0.5, NORTH + 1.3))
        else:
            out.append((x - 2.6, x + 2.6, NORTH - 1.3, NORTH + CHIC_HW + 0.5))
    return out

# ---------------------------------------------------------------- road, paint, rails
def build_road():
    road = MB()
    rnd = random.Random(11)
    for i in range(N):
        j = (i + 1) % N
        patch = rnd.random() < 0.08
        for side, (A, B) in enumerate(((LE[i], LE[j]), (RE[i], RE[j]))):
            col = ROADPATCH if patch and side == (i % 2) else ROADC[(i * 3 + side * 5 + int(rnd.random() * 1.3)) % len(ROADC)]
            road.face([(A[0], A[1], 0.0), (R[i, 0], R[i, 1], 0.0), (R[j, 0], R[j, 1], 0.0), (B[0], B[1], 0.0)], col, hint=(0, 0, 1))
    ro = road.build("ROAD_CombatPoligon_route")
    # the lane: the wedges on the route's left edge, then the strip into, through and out of the hangar
    lane = MB()
    for k in range(i_d - 1, j1):
        lane.face([(F1[0], F1[1], 0.0), (LE[k, 0], LE[k, 1], 0.0), (LE[k + 1, 0], LE[k + 1, 1], 0.0)], ROADC[k % 3], hint=(0, 0, 1))
    for k in range(j2, i_m + 1):
        lane.face([(F2[0], F2[1], 0.0), (LE[k, 0], LE[k, 1], 0.0), (LE[k + 1, 0], LE[k + 1, 1], 0.0)], ROADC[k % 3], hint=(0, 0, 1))
    hx0, hx1 = HANGAR_X - HANGAR_HL, HANGAR_X + HANGAR_HL
    for k in range(len(LX) - 1):
        xa, xb = LX[k], LX[k + 1]
        ya, yb = (LANE_S[k] + LANE_N[k]) / 2, (LANE_S[k + 1] + LANE_N[k + 1]) / 2
        inside = hx0 < (xa + xb) / 2 < hx1
        col0 = LANEC[k % 3] if inside else ROADC[k % 3]
        col1 = LANEC[(k + 1) % 3] if inside else ROADC[(k + 2) % 3]
        lane.face([(xa, LANE_S[k], 0.0), (xb, LANE_S[k + 1], 0.0), (xb, yb, 0.0), (xa, ya, 0.0)], col0, hint=(0, 0, 1))
        lane.face([(xa, ya, 0.0), (xb, yb, 0.0), (xb, LANE_N[k + 1], 0.0), (xa, LANE_N[k], 0.0)], col1, hint=(0, 0, 1))
    lane.build("ROAD_CombatPoligon_lane")
    return ro

def strip(mb, A, B, off0, off1, nA, nB, z, col):
    """a flat band on a road piece from A to B, off0..off1 along its left normal"""
    mb.face([(A[0] + nA[0] * off0, A[1] + nA[1] * off0, z), (B[0] + nB[0] * off0, B[1] + nB[1] * off0, z),
             (B[0] + nB[0] * off1, B[1] + nB[1] * off1, z), (A[0] + nA[0] * off1, A[1] + nA[1] * off1, z)], col, hint=(0, 0, 1))

def build_paint():
    Z = 0.015
    pm = MB()
    Zd = 0.03
    dm = MB()
    for i in range(N):
        j = (i + 1) % N
        A, B, nA, nB = R[i], R[j], LN[i], LN[j]
        # right edge line: everywhere
        strip(pm, A, B, -HW[i] + 0.35, -HW[i] + 0.6, nA, nB, Z, PAINT)
        # left edge line: not across the hangar's mouths
        if not (i_d - 1 <= i < j1 or j2 <= i <= i_m):
            strip(pm, A, B, HW[i] - 0.6, HW[i] - 0.35, nA, nB, Z, PAINT)
        # centre dashes (not through the chicane's slalom)
        if i % 2 == 0 and HW[i] <= ROAD_HW + 0.01 and HW[j] <= ROAD_HW + 0.01:
            u = 0.55
            Bm = A + (B - A) * u
            strip(pm, A, Bm, -0.15, 0.15, nA, nA, Z, PAINT)
    # the lane: yellow lines both sides
    for k in range(1, len(LX) - 2):
        xa, xb = LX[k], LX[k + 1]
        pm.face([(xa, LANE_S[k] + 0.3, Z), (xb, LANE_S[k + 1] + 0.3, Z), (xb, LANE_S[k + 1] + 0.55, Z), (xa, LANE_S[k] + 0.55, Z)], YEL, hint=(0, 0, 1))
        pm.face([(xa, LANE_N[k] - 0.55, Z), (xb, LANE_N[k + 1] - 0.55, Z), (xb, LANE_N[k + 1] - 0.3, Z), (xa, LANE_N[k] - 0.3, Z)], YEL, hint=(0, 0, 1))
        if k % 2 == 0:
            ym = (LANE_S[k] + LANE_N[k]) / 2
            ym2 = (LANE_S[k + 1] + LANE_N[k + 1]) / 2
            xc = xa + (xb - xa) * 0.6
            pm.face([(xa, ym - 0.12, Z), (xc, ym + (ym2 - ym) * 0.6 - 0.12, Z), (xc, ym + (ym2 - ym) * 0.6 + 0.12, Z), (xa, ym + 0.12, Z)], YEL, hint=(0, 0, 1))
    # the start line: two rows of checks
    cell = 1.5
    w = ROAD_HW - 0.7
    for c in range(int(2 * w / cell)):
        y0 = SOUTH - w + c * cell
        for r_ in range(2):
            if (c + r_) % 2 == 0:
                x0 = START_X + r_ * cell
                dm.face([(x0, y0, Zd), (x0 + cell, y0, Zd), (x0 + cell, y0 + cell, Zd), (x0, y0 + cell, Zd)], BLK, hint=(0, 0, 1))
            else:
                x0 = START_X + r_ * cell
                dm.face([(x0, y0, Zd), (x0 + cell, y0, Zd), (x0 + cell, y0 + cell, Zd), (x0, y0 + cell, Zd)], WHITE, hint=(0, 0, 1))
    # grid boxes behind it
    for k, (back, lat) in enumerate(GRID):
        x = START_X - back; y = SOUTH + lat
        for (a0, a1, b0, b1) in ((x - 3.2, x + 3.0, y - 1.7, y - 1.5), (x - 3.2, x + 3.0, y + 1.5, y + 1.7), (x + 2.8, x + 3.0, y - 1.5, y + 1.5)):
            dm.face([(a0, b0, Zd), (a1, b0, Zd), (a1, b1, Zd), (a0, b1, Zd)], YEL, hint=(0, 0, 1))
    # skid marks: each on a road piece of its own, so none overlaps another
    rnd = random.Random(44)
    for i in range(N):
        if rnd.random() > 0.2:
            continue
        j = (i + 1) % N
        if HW[i] > ROAD_HW + 0.01 or HW[j] > ROAD_HW + 0.01:
            continue
        x, y = R[i]
        if abs(y - SOUTH) < 1 and START_X - 50 < x < START_X + 12:
            continue
        if abs(y - SOUTH) < 1 and RAIL_X[0] - 8 < x < RAIL_X[-1] + 8:
            continue
        lat = rnd.uniform(-5.5, 5.5)
        strip(dm, R[i], R[j], lat - 0.13, lat + 0.13, LN[i], LN[j], Zd, "33333b")
        strip(dm, R[i], R[j], lat + 1.5, lat + 1.76, LN[i], LN[j], Zd, "33333b")
    # chevrons on the road before the chicane's first barricade
    for k in range(4):
        x = -90.0 - k * 5.0
        for s in (-1, 1):
            dm.face([(x, NORTH + s * 2.0, Zd), (x - 2.2, NORTH + s * 0.2, Zd), (x - 3.2, NORTH + s * 0.2, Zd), (x - 1.0, NORTH + s * 2.0, Zd)], YEL, hint=(0, 0, 1))
    pm.build("DECO_CombatPoligon_paint")
    dm.build("DECO_CombatPoligon_marks")

def ring_offsets(P, side, d, limit=2.4):
    """the closed polyline P moved d to its side (+1 left, -1 right), mitred"""
    A = np.roll(P, 1, axis=0); B = np.roll(P, -1, axis=0)
    d0 = P - A; d1 = B - P
    d0 /= np.maximum(np.linalg.norm(d0, axis=1), 1e-9)[:, None]; d1 /= np.maximum(np.linalg.norm(d1, axis=1), 1e-9)[:, None]
    n0 = np.stack([-d0[:, 1], d0[:, 0]], 1); n1 = np.stack([-d1[:, 1], d1[:, 0]], 1)
    m = n0 + n1
    m /= np.maximum(np.linalg.norm(m, axis=1), 1e-9)[:, None]
    k = np.minimum(1.0 / np.maximum((m * n1).sum(1), 1e-3), limit)
    return P + m * (k * d * side)[:, None]

def build_rails():
    vis = MB()
    col = MB()
    prof = [(0.0, -0.5), (0.0, 0.3), (0.16, 0.75), (0.22, 1.4), (0.42, 1.4), (0.62, 0.3), (0.62, -0.5)]   # (out from the road, z): its foot below the terrain's -0.35
    rnd = random.Random(7)
    for rn, (P, side) in enumerate(RINGS):
        # side: which side of travel the road is on (+1 right here means the rail grows left)
        grow = side   # +1 rail grows left, -1 rail grows right
        rings = [ring_offsets(P, grow, o) for o, _ in prof]
        n = len(P)
        run = 0.0
        for i in range(n):
            j = (i + 1) % n
            mid = (P[i] + P[j]) / 2
            seglen = float(np.linalg.norm(P[j] - P[i]))
            run += seglen
            hz = int(run / 24.0) % 2 == 0
            inside = HANGAR_X - HANGAR_HL < mid[0] < HANGAR_X + HANGAR_HL and abs(mid[1] - NORTH) < 15
            for s in range(len(prof) - 1):
                c = CONC[(i // 3 + s) % 2]
                if s == 3:   # the top
                    c = (YEL if hz else BLK) if inside or run % 96 < 12 else "d0cfc8"
                elif s == 1 or s == 2:
                    if inside:
                        c = YEL if hz else BLK
                    elif int(run / 8.0) % 12 == 0:
                        c = RED if int(run / 4.0) % 2 == 0 else "eae6dc"
                a0, b0 = rings[s][i], rings[s][j]
                a1, b1 = rings[s + 1][i], rings[s + 1][j]
                z0, z1 = prof[s][1], prof[s + 1][1]
                out = (mid[0], mid[1], 0.5)
                nrm = None
                vis.face([(a0[0], a0[1], z0), (b0[0], b0[1], z0), (b1[0], b1[1], z1), (a1[0], a1[1], z1)], c,
                         hint=_hint(prof, s, P, i, j, grow))
        # the invisible wall: 3 cm proud of the rail on both sides, up to 5 m
        ca = ring_offsets(P, grow, -0.03)
        cb = ring_offsets(P, grow, 0.65)
        for i in range(n):
            j = (i + 1) % n
            d = P[j] - P[i]
            nrm = np.array((-d[1], d[0])) * grow   # towards the rail's growth (away from the road)
            col.face([(ca[i, 0], ca[i, 1], -2.0), (ca[j, 0], ca[j, 1], -2.0), (ca[j, 0], ca[j, 1], 5.0), (ca[i, 0], ca[i, 1], 5.0)], "808080", hint=(-nrm[0], -nrm[1], 0))
            col.face([(cb[i, 0], cb[i, 1], -2.0), (cb[j, 0], cb[j, 1], -2.0), (cb[j, 0], cb[j, 1], 5.0), (cb[i, 0], cb[i, 1], 5.0)], "808080", hint=(nrm[0], nrm[1], 0))
            col.face([(ca[i, 0], ca[i, 1], 5.0), (ca[j, 0], ca[j, 1], 5.0), (cb[j, 0], cb[j, 1], 5.0), (cb[i, 0], cb[i, 1], 5.0)], "808080", hint=(0, 0, 1))
    vis.build("DECO_CombatPoligon_rails")
    col.build("COL_CombatPoligon_rails")

def _hint(prof, s, P, i, j, grow):
    """the outward normal of a rail band: towards the road for the inner bands, away for the back, up for the top"""
    d = P[j] - P[i]
    away = np.array((-d[1], d[0])) * grow / max(float(np.linalg.norm(d)), 1e-9)
    dy = prof[s + 1][0] - prof[s][0]; dz = prof[s + 1][1] - prof[s][1]
    # going up the profile on the road's side, outward = towards the road and up; down the back: away and up
    ny = -dz; nz = dy
    return (away[0] * ny, away[1] * ny, nz)

# ---------------------------------------------------------------- terrain
# fine (30 m) over the whole circuit and its dressing, so no coarse cell can lift the ground through the road; coarse out to the hills
GX = np.array(sorted(set(list(np.arange(-2600, -1500, 200.0)) + list(np.arange(-1500, -930, 60.0)) + list(np.arange(-930, 961, 30.0)) +
                         list(np.arange(1020, 1560, 60.0)) + list(np.arange(1560, 2601, 200.0)))))
GY = np.array(sorted(set(list(np.arange(-1900, -1240, 200.0)) + list(np.arange(-1240, -630, 60.0)) + list(np.arange(-630, 541, 30.0)) +
                         list(np.arange(600, 1140, 60.0)) + list(np.arange(1140, 1801, 200.0)))))
MID = (15.0, -50.0)          # the circuit's middle
HILLS = (1250.0, 800.0)      # the ring of hills starts 1.05 x this ellipse out from MID
TERR_Z0 = -0.35
_grid = None

def fbm(x, y):
    return (np.sin(x * 0.0071 + 1.3) * np.cos(y * 0.0093 + 0.7) + 0.5 * np.sin(x * 0.0183 + y * 0.011 + 2.1) +
            0.3 * np.cos(x * 0.041 - y * 0.037 + 0.4) + 0.2 * np.sin(x * 0.083 + y * 0.071))

def terrain_grid():
    gx, gy = np.meshgrid(GX, GY, indexing="ij")
    px, py = gx.ravel(), gy.ravel()
    d = np.minimum(seg_dist(px, py, RINGS[0][0]), seg_dist(px, py, RINGS[1][0]))
    d = np.minimum(d, seg_dist(px, py, RINGS[2][0]))
    t = np.clip((d - 60.0) / 180.0, 0, 1); t = t * t * (3 - 2 * t)
    rr = np.sqrt(((px - MID[0]) / HILLS[0]) ** 2 + ((py - MID[1]) / HILLS[1]) ** 2)
    far = np.clip((rr - 1.05) / 0.75, 0, 1); far = far * far * (3 - 2 * far)
    z = TERR_Z0 + t * (1.0 + 1.2 * fbm(px, py)) * 1.0
    z = np.maximum(z, TERR_Z0)
    z += far * (38.0 + 22.0 * fbm(px * 2.3, py * 2.3))
    return z.reshape(gx.shape)

def gz(x, y):
    i = int(np.clip(np.searchsorted(GX, x) - 1, 0, len(GX) - 2))
    j = int(np.clip(np.searchsorted(GY, y) - 1, 0, len(GY) - 2))
    u = (x - GX[i]) / (GX[i + 1] - GX[i]); v = (y - GY[j]) / (GY[j + 1] - GY[j])
    Z = _grid
    return float(Z[i, j] * (1 - u) * (1 - v) + Z[i + 1, j] * u * (1 - v) + Z[i, j + 1] * (1 - u) * v + Z[i + 1, j + 1] * u * v)

def build_terrain():
    mb = MB()
    Z = _grid
    rnd = random.Random(5)
    for i in range(len(GX) - 1):
        for j in range(len(GY) - 1):
            x0, x1, y0, y1 = GX[i], GX[i + 1], GY[j], GY[j + 1]
            n = fbm((x0 + x1) * 0.5, (y0 + y1) * 0.5)
            h = (Z[i, j] + Z[i + 1, j] + Z[i, j + 1] + Z[i + 1, j + 1]) / 4
            if h > 18:
                c = ROCK[(i + j) % 3]
            elif n > 0.75:
                c = DUSTDRY[(i * 3 + j) % 3]
            elif n < -0.7:
                c = "a8845a"
            else:
                c = DUST[(i * 5 + j * 3 + int(rnd.random() * 2)) % 4]
            mb.face([(x0, y0, Z[i, j]), (x1, y0, Z[i + 1, j]), (x1, y1, Z[i + 1, j + 1]), (x0, y1, Z[i, j + 1])], c, hint=(0, 0, 1))
    mb.build("DECO_CombatPoligon_terrain")

def road_clear(x, y, margin):
    px, py = np.array([x], float), np.array([y], float)
    return (seg_dist(px, py, RINGS[0][0])[0] > margin and seg_dist(px, py, RINGS[1][0])[0] > margin and seg_dist(px, py, RINGS[2][0])[0] > margin)

def outside_or_infield_ok(x, y):
    return True

# ---------------------------------------------------------------- the plan's parts
def tank(x, wrecked=False, turret_yaw=0.0, rnd=None):
    """CombatPoligonTank 4 x 8 x 3: long axis y, gun towards +y, origin on the ground in the middle."""
    body = RUST[0] if wrecked else OLIVE[0]
    body2 = RUST[1] if wrecked else OLIVE[1]
    body3 = RUST[3] if wrecked else OLIVE[2]
    dark = SOOT[1] if wrecked else OLIVED
    tr = SOOT[0] if wrecked else RUB
    for s in (-1, 1):
        x0, x1 = (1.22, 1.94) if s > 0 else (-1.94, -1.22)
        prof = [(-4.0, 0.85), (-3.3, 0.0), (3.3, 0.0), (4.0, 0.85), (3.55, 1.22), (-3.55, 1.22)]
        x.face([(x1 if s > 0 else x0, a, b) for a, b in prof], tr, hint=(s, 0, 0))
        x.face([(x0 if s > 0 else x1, a, b) for a, b in prof], tr, hint=(-s, 0, 0))
        for k in range(len(prof)):
            a, b = prof[k], prof[(k + 1) % len(prof)]
            if k == 1:
                continue  # no bottom
            x.face([(x0, a[0], a[1]), (x1, a[0], a[1]), (x1, b[0], b[1]), (x0, b[0], b[1])], tr, away=((x0 + x1) / 2, 0, 0.6))
        # road wheels: discs just proud of the track, up to the model's full 4 m
        for w in range(6):
            wy = -2.75 + w * 1.1
            n = 8
            pts_o, pts_i = [], []
            xo = s * 2.0
            xi = s * 1.94
            for k in range(n):
                t = 2 * math.pi * k / n
                pts_o.append((xo, wy + math.cos(t) * 0.46, 0.5 + math.sin(t) * 0.46))
                pts_i.append((xi, wy + math.cos(t) * 0.46, 0.5 + math.sin(t) * 0.46))
            x.face(pts_o, "4a4e54" if not wrecked else RUST[2], hint=(s, 0, 0))
            for k in range(n):
                j = (k + 1) % n
                x.face([pts_o[k], pts_o[j], pts_i[j], pts_i[k]], SOOT[0], away=(s * 1.97, wy, 0.5))
        # fender
        x.box(1.2 * s if s > 0 else -1.97, 1.97 if s > 0 else -1.2, -3.62, 3.62, 1.22, 1.32, body2, skip=("-z",))
    # hull
    prof = [(-3.7, 1.0), (3.86, 1.0), (2.55, 1.86), (-3.05, 1.86)]
    for s in (-1, 1):
        x.face([(s * 1.24, a, b) for a, b in prof], body, hint=(s, 0, 0))
    for k in range(len(prof)):
        a, b = prof[k], prof[(k + 1) % len(prof)]
        if k == 0:
            continue
        c = body3 if k == 2 else body
        x.face([(-1.24, a[0], a[1]), (1.24, a[0], a[1]), (1.24, b[0], b[1]), (-1.24, b[0], b[1])], c, away=(0, 0, 1.2))
    # engine deck louvres, driver's hatch, tow hooks
    for k in range(3):
        x.box(-0.9, 0.9, -2.9 + k * 0.55, -2.55 + k * 0.55, 1.86, 1.93, dark)
    x.cyl(-0.6, 2.05, 1.5, 1.98, 0.32, 6, dark, top=body2)
    # white stripe and number block on the hull's flank, a hair off it
    for s in (-1, 1):
        x.face([(s * 1.26, -1.0, 1.25), (s * 1.26, 0.6, 1.25), (s * 1.26, 0.6, 1.62), (s * 1.26, -1.0, 1.62)], SOOT[2] if wrecked else "d0cfc8", hint=(s, 0, 0))
    # turret
    t = x.sub(0, -0.25, 0, turret_yaw)
    t.cyl(0, 0, 1.86, 2.62, 1.24, 8, body2, top=body, r2=0.92)
    t.box(-0.72, 0.72, -1.9, -0.7, 1.95, 2.5, body3, skip=("-z",))
    t.cyl(0.42, -0.2, 2.62, 2.84, 0.36, 6, body3, top=dark)
    t.cyl(0.42, -0.2, 2.84, 3.0, 0.22, 6, dark)
    t.cyl(-0.45, -0.3, 2.62, 2.74, 0.28, 6, dark)
    t.beam((0, 0.82, 2.26), (0, 3.1, 2.3), 0.13, dark, n=6)
    t.beam((0, 3.1, 2.3), (0, 4.0 - 0.05 + 0.25 * 0, 2.31), 0.09, dark, n=6)
    t.beam((-0.42, -0.1, 2.72), (-0.42, 0.8, 2.86), 0.03, SOOT[1], n=3)
    if wrecked:
        for k in range(5):
            a = 0.9 + k
            x.box(-1.22 + k * 0.3, -0.95 + k * 0.3, a - 3.0, a - 2.6, 1.86, 1.9 + k * 0.012, SOOT[1])

def bunker(x):
    """CombatPoligonBunker 10 x 8 x 3.5: a concrete pillbox with a slit on +y, sandbags before it, an aerial."""
    rings = [[(-5, -4, 0), (5, -4, 0), (5, 4, 0), (-5, 4, 0)], [(-4.5, -3.5, 2.7), (4.5, -3.5, 2.7), (4.5, 3.5, 2.7), (-4.5, 3.5, 2.7)]]
    for k in range(4):
        j = (k + 1) % 4
        x.face([rings[0][k], rings[0][j], rings[1][j], rings[1][k]], CONC[k % 2], away=(0, 0, 1.2))
    x.box(-4.8, 4.8, -3.8, 3.8, 2.7, 3.2, CONC[2], top=CONC[3], skip=("-z",))
    # the roof slab: a low hip on the box's top, its foot on the top's plane with no bottom of its own
    low = [(-4.3, -3.3, 3.2), (4.3, -3.3, 3.2), (4.3, 3.3, 3.2), (-4.3, 3.3, 3.2)]
    high = [(-3.7, -2.8, 3.5), (3.7, -2.8, 3.5), (3.7, 2.8, 3.5), (-3.7, 2.8, 3.5)]
    for k in range(4):
        j = (k + 1) % 4
        x.face([low[k], low[j], high[j], high[k]], CONCD[k % 3], away=(0, 0, 3.0))
    x.face(high, CONCD[0], hint=(0, 0, 1))
    # the slit: a black band a hair off the sloped front (the front runs y 4 -> 3.5 over z 0 -> 2.7)
    def fy(z):
        return 4.0 - 0.5 * z / 2.7 + 0.015
    x.face([(-3.2, fy(1.5), 1.5), (3.2, fy(1.5), 1.5), (3.2, fy(2.0), 2.0), (-3.2, fy(2.0), 2.0)], BLK, hint=(0, 1, 0.18))
    # a steel door at the back
    def by(z):
        return -4.0 + 0.5 * z / 2.7 - 0.015
    x.face([(-0.7, by(0.05), 0.05), (0.7, by(0.05), 0.05), (0.7, by(2.1), 2.1), (-0.7, by(2.1), 2.1)], STEEL[3], hint=(0, -1, 0.18))
    # sandbags
    for row, (yy, hh) in enumerate(((5.2, 0.5), (5.26, 1.0), (5.32, 1.5))):
        for k in range(-3, 4):
            if row == 2 and abs(k) == 3:
                continue
            xc = k * 1.25 + (0.3 if row % 2 else 0.0)
            x.box(xc - 0.58, xc + 0.58, yy - 0.42 - row * 0.01, yy + 0.42 - row * 0.02, hh - 0.5, hh - (k + 3) * 0.004, SAND[(k + row) % 3], skip=("-z",))
    # aerial
    x.beam((3.0, -2.0, 3.3), (3.1, -2.0, 7.4), 0.035, STEEL[3], n=3)

def target_trolley(x):
    """CombatPoligonTarget's trolley: runs across the road on its rail (along local y). Origin on the road."""
    x.box(-0.3, 0.3, -0.5, 0.5, 0.1, 0.34, STEEL[2], top=YEL, skip=("-z",))
    for s in (-1, 1):
        for k in (-1, 1):
            x.cyl(0.0 + s * 0.12, k * 0.36, 0.0, 0.1, 0.1, 5, RUB, top=STEEL[3])

def target_board(x):
    """The dummy itself (hinged at its foot, z = 0 is 0.34 m over the road): a person's outline with a bullseye, facing along the road."""
    x.box(-0.05, 0.05, -0.05, 0.05, 0.0, 0.7, STEEL[3], skip=("-z",))
    outline = [(-0.42, 0.65), (0.42, 0.65), (0.46, 1.5), (0.26, 1.72), (-0.26, 1.72), (-0.46, 1.5)]
    head = [(0.18 * math.cos(2 * math.pi * k / 8), 2.0 + 0.24 * math.sin(2 * math.pi * k / 8)) for k in range(8)]
    for sx in (-1, 1):
        off = sx * 0.04
        x.face([(off, a, b) for a, b in outline], "b8a56a", hint=(sx, 0, 0))
        x.face([(off, a, b) for a, b in head], "b8a56a", hint=(sx, 0, 0))
        rings_ = ((0.34, "e6e6e6"), (0.24, "cc1f1a"), (0.13, "e6e6e6"), (0.06, "cc1f1a"))
        for r_i, (rad, col) in enumerate(rings_):
            o2 = sx * (0.05 + r_i * 0.008)
            x.face([(o2, rad * math.cos(2 * math.pi * k / 10), 1.15 + rad * math.sin(2 * math.pi * k / 10)) for k in range(10)], col, hint=(sx, 0, 0))
    # edges of the board
    for pts in (outline, head):
        for k in range(len(pts)):
            a, b = pts[k], pts[(k + 1) % len(pts)]
            x.face([(-0.04, a[0], a[1]), (0.04, a[0], a[1]), (0.04, b[0], b[1]), (-0.04, b[0], b[1])], "8e7f4c", away=(0, 0, 1.3 if pts is outline else 2.0))

def hangar(x, y_dummy=None):
    """CombatPoligonHangar 40 x 80 x 14, its length along local y, origin on the ground in the middle. The door is 18 x 9 at each end."""
    glow = HANGAR_GLOW
    HL, HW_ = HANGAR_HL, HANGAR_HW
    arch = [(-20, 0), (-20, 6), (-16.5, 10), (-9, 13.1), (0, 14), (9, 13.1), (16.5, 10), (20, 6), (20, 0)]
    def inset(p, d):
        # towards the arch's inside, roughly
        cx, cz = 0.0, 3.0
        vx, vz = p[0] - cx, p[1] - cz
        ln = math.hypot(vx, vz)
        return (p[0] - vx / ln * d, p[1] - vz / ln * d)
    # skin: 10 m bays, camouflage on some
    bays = 8
    rnd = random.Random(21)
    for b in range(bays):
        y0 = -HL + b * 10.0; y1 = y0 + 10.0
        for k in range(len(arch) - 1):
            a, c = arch[k], arch[k + 1]
            col = STEEL[(b + k) % 2]
            if rnd.random() < 0.35:
                col = OLIVE[rnd.randrange(4)]
            if k in (3, 4) and b in (3, 4):
                col = "e6e6e6" if k == 3 else RED
            mid = ((a[0] + c[0]) / 2, (y0 + y1) / 2, (a[1] + c[1]) / 2)
            x.face([(a[0], y0, a[1]), (c[0], y0, c[1]), (c[0], y1, c[1]), (a[0], y1, a[1])], col, away=(0, (y0 + y1) / 2, 3.0))
            # inside: dark, 25 cm in
            ai, ci = inset(a, 0.25), inset(c, 0.25)
            x.face([(ai[0], y0, ai[1]), (ci[0], y0, ci[1]), (ci[0], y1, ci[1]), (ai[0], y1, ai[1])], "2a2a2e" if k not in (3, 4) else "1f1f24",
                   hint=(0 - mid[0], 0, 3.0 - mid[2]))
    # ribs outside, 12 cm proud
    for b in range(bays + 1):
        yy = -HL + b * 10.0 + (0.0 if b else 0.18) - (0.18 if b == bays else 0.0)
        for k in range(len(arch) - 1):
            a, c = arch[k], arch[k + 1]
            ao = inset(a, -0.12); co = inset(c, -0.12)
            ao2 = inset(a, -0.02); co2 = inset(c, -0.02)
            x.face([(ao[0], yy - 0.18, ao[1]), (co[0], yy - 0.18, co[1]), (co[0], yy + 0.18, co[1]), (ao[0], yy + 0.18, ao[1])], STEEL[3], away=(0, yy, 3.0))
            for sgn in (-1, 1):
                x.face([(ao2[0], yy + sgn * 0.18, ao2[1]), (co2[0], yy + sgn * 0.18, co2[1]), (co[0], yy + sgn * 0.18, co[1]), (ao[0], yy + sgn * 0.18, ao[1])], STEEL[3], hint=(0, sgn, 0))
    # the two end walls, each with its door opening (18 wide, 9 tall)
    for s in (-1, 1):
        yo = s * HL
        yi = s * (HL - 0.4)
        for yw, hint_, base in ((yo, s, CONCD[0]), (yi, -s, "2a2a2e")):
            for sx in (-1, 1):
                pts = [(sx * 20, 0), (sx * 9, 0), (sx * 9, 13.1), (sx * 16.5, 10), (sx * 20, 6)]
                x.face([(a, yw, b) for a, b in pts], base, hint=(0, hint_, 0))
            x.face([(-9, yw, 9), (9, yw, 9), (9, yw, 13.1), (0, yw, 14), (-9, yw, 13.1)], base if hint_ != s else STEEL[1], hint=(0, hint_, 0))
        # door reveals
        for sx in (-1, 1):
            x.face([(sx * 9, yo, 0), (sx * 9, yi, 0), (sx * 9, yi, 9), (sx * 9, yo, 9)], BLK, hint=(-sx, 0, 0))
        x.face([(-9, yo, 9), (9, yo, 9), (9, yi, 9), (-9, yi, 9)], BLK, hint=(0, 0, -1))
        # hazard frame round the opening, 8-14 cm proud of the wall
        ny = 7
        back = "-y" if s > 0 else "+y"   # no face on the wall itself
        for k in range(ny):
            z0 = k * 9.0 / ny; z1 = (k + 1) * 9.0 / ny
            c = YEL if k % 2 == 0 else BLK
            for sx in (-1, 1):
                x.box(min(sx * 9.05, sx * 9.65), max(sx * 9.05, sx * 9.65), min(yo, yo + s * 0.1), max(yo, yo + s * 0.1), z0, z1, c,
                      skip=("-z", "+z", back))
        nx = 11
        for k in range(nx):
            x0 = -9.65 + k * 19.3 / nx; x1 = x0 + 19.3 / nx
            x.box(x0, x1, min(yo, yo + s * 0.14), max(yo, yo + s * 0.14), 9.0, 9.7, YEL if k % 2 == 0 else BLK, skip=("-z", back) if k == 0 else ("-z", "-x", back))
        # the big sliding doors, parked open against the wall, 20-34 cm out
        for sx in (-1, 1):
            x.box(min(sx * 10.0, sx * 18.4), max(sx * 10.0, sx * 18.4), min(yo + s * 0.2, yo + s * 0.34), max(yo + s * 0.2, yo + s * 0.34), 0.0, 8.6, STEEL[1], top=STEEL[3])
            for z_ in (1.2, 3.4, 5.6, 7.8):
                x.box(min(sx * 10.2, sx * 18.2), max(sx * 10.2, sx * 18.2), min(yo + s * 0.34, yo + s * 0.4), max(yo + s * 0.34, yo + s * 0.4), z_, z_ + 0.25, STEEL[3], skip=("-z", "-y" if s > 0 else "+y"))
    # the floor beside the lane (the lane's road is over it)
    x.box(-19.7, 19.7, -HL + 0.42, HL - 0.42, -0.5, -0.05, "33333b", skip=("-z", "+x", "-x", "+y", "-y"))
    # roof trusses (dark), lamps under them
    for b in range(1, bays):
        yy = -HL + b * 10.0
        x.box(-19.5, 19.5, yy - 0.2 + 0.002 * b, yy + 0.2, 9.4, 9.8, SOOT[0], skip=())
        for xx in (-9.0, 9.0):
            x.beam((xx, yy, 9.8), (xx, yy, 12.0), 0.12, SOOT[1], n=4, caps=False)
    return arch

HANGAR_GLOW = None

def jet(x, col=None):
    """a parked fighter, nose towards +y, on the ground (about 11 x 15 x 4.6)"""
    c0 = col or "5a5f66"
    c1 = "4a4e54"
    secs = [(-7.2, 0.45, 1.8), (-5.0, 0.8, 2.0), (-1.5, 0.95, 2.1), (2.5, 0.8, 2.15), (5.5, 0.45, 2.0), (7.6, 0.06, 1.95)]
    n = 6
    rings_ = []
    for y, r, z in secs:
        rings_.append([(r * math.cos(2 * math.pi * k / n), y, z + r * 0.8 * math.sin(2 * math.pi * k / n)) for k in range(n)])
    for a in range(len(rings_) - 1):
        for k in range(n):
            j = (k + 1) % n
            x.face([rings_[a][k], rings_[a][j], rings_[a + 1][j], rings_[a + 1][k]], c0 if a % 2 else c1, away=(0, secs[a][0], secs[a][2]))
    x.face(rings_[0], BLK, hint=(0, -1, 0))
    for s in (-1, 1):
        x.face([(s * 0.6, 2.0, 2.0), (s * 5.4, -3.4, 1.85), (s * 5.4, -4.6, 1.85), (s * 0.6, -4.0, 2.0)], c0, hint=(0, 0, 1))
        x.face([(s * 0.6, 2.0, 1.98), (s * 5.4, -3.4, 1.83), (s * 5.4, -4.6, 1.83), (s * 0.6, -4.0, 1.98)], c1, hint=(0, 0, -1))
        x.face([(s * 0.4, -5.2, 2.2), (s * 2.6, -7.3, 2.1), (s * 2.6, -7.9, 2.1), (s * 0.4, -7.2, 2.2)], c0, hint=(0, 0, 1))
        x.beam((s * 1.6, -1.2, 1.5), (s * 1.6, -1.2, 0.5), 0.08, SOOT[1], n=4)
        x.cyl(s * 1.6, -1.2, 0.0, 0.55, 0.3, 6, RUB)
        x.beam((s * 3.8, -1.0, 1.72), (s * 3.8, -3.0, 1.72), 0.09, "e6e6e6", n=4)
    x.face([(0.0, -5.2, 2.6), (0.0, -7.4, 4.6), (0.0, -8.0, 4.6), (0.0, -7.2, 2.6)], c1, hint=(1, 0, 0))
    x.beam((0, 4.6, 0.6), (0, 4.6, 1.8), 0.06, SOOT[1], n=4)
    x.cyl(0, 4.6, 0.0, 0.42, 0.22, 6, RUB)
    x.face([(0.42, 2.1, 2.72), (0.42, 4.2, 2.48), (-0.42, 4.2, 2.48), (-0.42, 2.1, 2.72)], GLASS, hint=(0, 0.3, 1))
    x.face([(0.42, 2.1, 2.72), (0.42, 0.9, 2.72), (-0.42, 0.9, 2.72), (-0.42, 2.1, 2.72)], GLASS, hint=(0, 0, 1))

def crate_stack(x, rnd, n=4):
    for k in range(n):
        ox, oy = (k % 2) * 1.5 + rnd.uniform(-0.05, 0.05), (k // 2) * 1.3 + rnd.uniform(-0.05, 0.05)
        w = rnd.uniform(0.55, 0.68)
        hh = rnd.uniform(0.9, 1.15)
        c = WOOD[rnd.randrange(4)] if rnd.random() < 0.6 else OLIVE[rnd.randrange(4)]
        x.box(ox - w, ox + w, oy - w * 0.9, oy + w * 0.9, 0.0, hh, c, top=WOOD[0])
        if rnd.random() < 0.5:
            w2 = w * 0.7
            x.box(ox - w2 + 0.04, ox + w2 + 0.03, oy - w2 + 0.02, oy + w2, hh, hh + 0.72 + k * 0.01, WOOD[2], top=WOOD[3])

def drums(x, rnd, n=5):
    for k in range(n):
        a = k * 2.4
        rr = 0.3 + k * 0.32
        x.cyl(rr * math.cos(a), rr * math.sin(a), 0.0, 1.0 + k * 0.012, 0.32, 7, ["9e2e24", "30475c", "337342", "4a4e54"][k % 4], top=STEEL[3])

def hedgehog(x, rnd):
    h = 1.8
    for a, b in (((-1.1, -1.1, 0.0), (1.1, 1.1, h)), ((1.1, -1.1, 0.0), (-1.1, 1.1, h)), ((-1.1, 1.1 - 0.15, h * 0.0), (1.1, -1.1 - 0.15, h)) ):
        x.beam(a, b, 0.11, RUST[rnd.randrange(3)], n=4)

def tooth(x, col):
    x.cyl(0, 0, 0.0, 1.5, 1.05, 4, col, r2=0.38, top=col)

def tower(x, rnd):
    """a wooden watchtower 12 m tall"""
    S = 1.9
    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        x.beam((sx * S, sy * S, 0.0), (sx * 1.25, sy * 1.25, 8.2), 0.12, WOOD[0], n=4)
    for z_, k in ((2.4, 0), (5.0, 1)):
        q = S - (S - 1.25) * z_ / 8.2
        for a, b in (((-q, -q), (q, q)), ((q, -q), (-q, q))):
            x.beam((a[0], -q - 0.0 + 0.0 if False else a[1], z_), (b[0], b[1], z_ + 0.6), 0.05, WOOD[2], n=3)
    x.box(-1.9, 1.9, -1.9, 1.9, 8.2, 8.42, WOOD[3], top=WOOD[1], skip=())
    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        x.beam((sx * 1.75, sy * 1.75, 8.42), (sx * 1.75, sy * 1.75, 10.6), 0.06, WOOD[0], n=3)
    x.box(-1.84, 1.84, -1.84, -1.76, 8.42, 9.4, WOOD[2], skip=("-z",))
    x.box(-1.84, 1.84, 1.76, 1.84, 8.42, 9.4, WOOD[1], skip=("-z",))
    x.box(-1.84, -1.76, -1.7, 1.7, 8.42, 9.4, WOOD[3], skip=("-z",))
    x.box(1.76, 1.84, -1.7, 1.7, 8.42, 9.4, WOOD[1], skip=("-z",))
    x.face([(-2.2, -2.2, 10.6), (2.2, -2.2, 10.6), (0, 0, 11.8)], OLIVE[1], hint=(0, -1, 1))
    x.face([(2.2, -2.2, 10.6), (2.2, 2.2, 10.6), (0, 0, 11.8)], OLIVE[3], hint=(1, 0, 1))
    x.face([(2.2, 2.2, 10.6), (-2.2, 2.2, 10.6), (0, 0, 11.8)], OLIVE[1], hint=(0, 1, 1))
    x.face([(-2.2, 2.2, 10.6), (-2.2, -2.2, 10.6), (0, 0, 11.8)], OLIVE[3], hint=(-1, 0, 1))

def truck(x, rnd, col=None):
    """a parked army truck, 2.5 x 7 x 3.1, nose +y"""
    c0 = col or OLIVE[rnd.randrange(4)]
    x.box(-1.1, 1.1, -3.4, 3.3, 0.55, 0.85, SOOT[1], skip=("-z",))
    x.box(-1.2, 1.2, 1.5, 3.4, 0.85, 2.5, c0, top=OLIVE[2], skip=("-z",))
    x.face([(-1.05, 3.41, 1.65), (1.05, 3.41, 1.65), (1.05, 3.41, 2.35), (-1.05, 3.41, 2.35)], GLASS, hint=(0, 1, 0))
    x.box(-1.25, 1.25, -3.5, 1.3, 0.85, 1.35, c0, top=WOOD[0], skip=("-z",))
    # canvas top
    for k in range(6):
        t0 = math.pi * k / 6; t1 = math.pi * (k + 1) / 6
        a = (1.2 * math.cos(t0), 1.35 + 1.75 * math.sin(t0)); b = (1.2 * math.cos(t1), 1.35 + 1.75 * math.sin(t1))
        x.face([(a[0], -3.45, a[1]), (b[0], -3.45, b[1]), (b[0], 1.25, b[1]), (a[0], 1.25, a[1])], "8a8458" if k % 2 else "56603a", away=(0, -1, 1.35))
    x.face([(1.2 * math.cos(math.pi * k / 6), -3.45, 1.35 + 1.75 * math.sin(math.pi * k / 6)) for k in range(7)], "4e5e48", hint=(0, -1, 0))
    x.face([(1.2 * math.cos(math.pi * k / 6), 1.25, 1.35 + 1.75 * math.sin(math.pi * k / 6)) for k in range(7)], "4e5e48", hint=(0, 1, 0))
    for yy in (-2.5, -1.2, 2.3):
        for s in (-1, 1):
            n = 8
            ro_ = [(s * 1.32, yy + math.cos(2 * math.pi * k / n) * 0.52, 0.52 + math.sin(2 * math.pi * k / n) * 0.52) for k in range(n)]
            ri_ = [(s * 0.9, yy + math.cos(2 * math.pi * k / n) * 0.52, 0.52 + math.sin(2 * math.pi * k / n) * 0.52) for k in range(n)]
            x.face(ro_, "4a4e54", hint=(s, 0, 0))
            for k in range(n):
                j = (k + 1) % n
                x.face([ro_[k], ro_[j], ri_[j], ri_[k]], RUB, away=(s * 1.1, yy, 0.52))

def fuel_tank(x, rnd):
    x.cyl(0, 0, 0.0, 5.0, 3.6, 12, "b6bdc4", top="9aa0a8", r2=3.6)
    for k in range(4):
        a = k * math.pi / 2 + 0.4
        x.box(3.55 * math.cos(a) - 0.15, 3.55 * math.cos(a) + 0.15, 3.55 * math.sin(a) - 0.15, 3.55 * math.sin(a) + 0.15, 0.0, 5.4 + k * 0.01, STEEL[3], skip=("-z",))
    x.cyl(0, 0, 5.0, 5.3, 3.8, 12, RED, r2=3.8, top="9aa0a8")

def igloo(x, rnd):
    """an earth-covered ammunition store, door on -y, 12 x 18 x 5"""
    n = 8
    for k in range(n):
        t0 = math.pi * k / n; t1 = math.pi * (k + 1) / n
        a = (6 * math.cos(t0), 5 * math.sin(t0)); b = (6 * math.cos(t1), 5 * math.sin(t1))
        x.face([(a[0], -9, a[1]), (b[0], -9, b[1]), (b[0], 7, b[1]), (a[0], 7, a[1])], DUST[k % 4] if k % 2 else "6b5c33", away=(0, 0, 0))
        x.face([(a[0], 7, a[1]), (b[0], 7, b[1]), (0, 9, 0.0)], DUST[(k + 1) % 4], away=(0, 0, 0))
    x.face([(6 * math.cos(math.pi * k / n), -9, 5 * math.sin(math.pi * k / n)) for k in range(n + 1)], CONCD[0], hint=(0, -1, 0))
    x.face([(-2.2, -9.03, 0.0), (2.2, -9.03, 0.0), (2.2, -9.03, 2.9), (-2.2, -9.03, 2.9)], STEEL[0], hint=(0, -1, 0))
    x.face([(-0.09, -9.05, 0.0), (0.09, -9.05, 0.0), (0.09, -9.05, 2.9), (-0.09, -9.05, 2.9)], BLK, hint=(0, -1, 0))

def lattice(x, h, base=2.2):
    """a lattice mast of height h"""
    n = int(h / 5)
    for k in range(n):
        z0 = k * 5.0; z1 = z0 + 5.0
        q0 = base * (1 - z0 / (h * 1.15)); q1 = base * (1 - z1 / (h * 1.15))
        for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            x.beam((sx * q0, sy * q0, z0), (sx * q1, sy * q1, z1), 0.09, RED if k % 4 >= 2 else "e6e6e6", n=3, caps=False)
        x.beam((-q0, -q0, z0), (q1, -q1, z1), 0.04, STEEL[3], n=3, caps=False)
        x.beam((q0, q0, z0), (-q1, q1, z1), 0.04, STEEL[3], n=3, caps=False)

def water_tower(x):
    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        x.beam((sx * 3.2, sy * 3.2, 0.0), (sx * 2.2, sy * 2.2, 12.2), 0.16, STEEL[3], n=4)
    x.cyl(0, 0, 12.0, 15.8, 3.6, 10, "8e949b", r2=3.6, cap=False)
    x.cyl(0, 0, 15.8, 17.2, 3.6, 10, RUST[0], r2=0.3, top=RUST[1])
    x.cyl(0, 0, 11.2, 12.0, 1.8, 10, RUST[1], r2=3.6, cap=False)

def crater(x, rnd):
    r0 = rnd.uniform(3.0, 5.6)
    n = 9
    h = 0.55
    rim = [(r0 * math.cos(2 * math.pi * k / n), r0 * math.sin(2 * math.pi * k / n)) for k in range(n)]
    for k in range(n):
        a, b = rim[k], rim[(k + 1) % n]
        ha, hb = h * (1 + 0.3 * math.sin(k * 2.3)), h * (1 + 0.3 * math.sin((k + 1) * 2.3))
        x.face([(a[0] * 1.5, a[1] * 1.5, 0.0), (b[0] * 1.5, b[1] * 1.5, 0.0), (b[0], b[1], hb), (a[0], a[1], ha)], "8a6e48", away=(0, 0, -8))
        x.face([(a[0], a[1], ha), (b[0], b[1], hb), (b[0] * 0.45, b[1] * 0.45, 0.04), (a[0] * 0.45, a[1] * 0.45, 0.04)], "5c452e", hint=(0, 0, 1))
    x.face([(rim[k][0] * 0.45, rim[k][1] * 0.45, 0.04) for k in range(n)], "2b261f", hint=(0, 0, 1))

def tuft(x, rnd):
    h = rnd.uniform(0.4, 1.0); r = rnd.uniform(0.3, 0.7)
    c = TUFT[rnd.randrange(4)]
    a0 = rnd.uniform(0, 6.28)
    for k in range(3):
        a = a0 + k * 2.094
        x.face([(math.cos(a) * r, math.sin(a) * r, 0.0), (math.cos(a + 2.094) * r, math.sin(a + 2.094) * r, 0.0), (0, 0, h)], c, away=(0, 0, 0.0))

def rock(x, rnd):
    r = rnd.uniform(0.6, 2.2); h = r * rnd.uniform(0.5, 0.9)
    x.cyl(0, 0, 0.0, h, r, 5, ROCK[rnd.randrange(4)], r2=r * rnd.uniform(0.25, 0.55), top=ROCK[rnd.randrange(4)])

def sandbag_wall(x, rnd, length, rows=3):
    for r_ in range(rows):
        count = int(length / 1.2)
        for k in range(count):
            xc = -length / 2 + (k + 0.5) * 1.2 + (0.5 if r_ % 2 else 0.0)
            x.box(xc - 0.56, xc + 0.56, -0.4 + r_ * 0.01, 0.4 - r_ * 0.01, r_ * 0.33, (r_ + 1) * 0.33 + k * 0.0035, SAND[(k + r_ * 2) % 4], skip=("-z",))

def fence(mb, poly, step=24.0, off=6.0, rnd=None):
    P = ring_offsets(poly, -1, off)   # outward on the right ring
    x = W(mb)
    run = 0.0
    last = None
    for i in range(len(P)):
        q = P[i]
        if last is None or np.linalg.norm(q - last) >= step:
            z = TERR_Z0 + 0.0
            x.box(q[0] - 0.09, q[0] + 0.09, q[1] - 0.09, q[1] + 0.09, z, 2.3 + (i % 7) * 0.003, WOOD[0], skip=("-z",))
            if last is not None:
                for zz in (1.1, 2.0):
                    x.face([(last[0], last[1], zz), (q[0], q[1], zz), (q[0], q[1], zz + 0.04), (last[0], last[1], zz + 0.04)], STEEL[3], hint=(-(q[1] - last[1]), q[0] - last[0], 0))
            last = q.copy()

def berm(mb, rnd, x0, x1, yfoot, ytop0, ytop1, yback):
    """the firing range's earth bank, along x"""
    step = 20.0
    n = int((x1 - x0) / step)
    prev = None
    for k in range(n + 1):
        x = x0 + k * step
        env = smooth(x0, x0 + 60, x) * (1 - smooth(x1 - 60, x1, x))
        h = (8.2 + 1.3 * math.sin(k * 0.9) + 0.6 * math.sin(k * 2.1)) * env
        ring = [(x, yfoot, TERR_Z0 - 0.4), (x, yfoot - 4.0, TERR_Z0 + 0.35 * h), (x, ytop0, TERR_Z0 + h), (x, ytop1, TERR_Z0 + h + 0.3 * env), (x, yback, TERR_Z0 - 0.4)]
        if prev is not None:
            for s in range(len(ring) - 1):
                col = ["8a6e48", "a8845a", "b08a5a", "8a6e48"][s] if (k + s) % 3 else ["66543d", "8a6a44", "8e7f4c", "66543d"][s]
                mb.face([prev[s], ring[s], ring[s + 1], prev[s + 1]], col, hint=(0, 0, 1))
        prev = ring
    return lambda x: (8.2 + 1.3 * math.sin((x - x0) / step * 0.9) + 0.6 * math.sin((x - x0) / step * 2.1)) * smooth(x0, x0 + 60, x) * (1 - smooth(x1 - 60, x1, x))

def heli_body(x):
    """a patrol helicopter, nose towards local -y (Unity +z), origin at the rotor's mast"""
    secs = [(-4.2, 0.9, -1.1), (-2.4, 1.15, -1.2), (0.0, 1.15, -1.1), (2.5, 0.65, -0.85), (6.6, 0.16, -0.5)]
    n = 6
    rings_ = [[(r * math.cos(2 * math.pi * k / n) * 0.85, y, z + r * math.sin(2 * math.pi * k / n)) for k in range(n)] for y, r, z in secs]
    for a in range(len(rings_) - 1):
        for k in range(n):
            j = (k + 1) % n
            x.face([rings_[a][k], rings_[a][j], rings_[a + 1][j], rings_[a + 1][k]], OLIVE[a % 3], away=(0, secs[a][0], secs[a][2]))
    x.face(rings_[0], GLASS, hint=(0, -1, 0))
    x.face([(0, 5.8, -0.3), (0, 7.0, 1.1), (0, 7.5, 1.1), (0, 6.8, -0.3)], OLIVED, hint=(1, 0, 0))
    x.cyl(0, 0, 0.0, 0.5, 0.3, 6, SOOT[1], r2=0.14)
    for s in (-1, 1):
        x.beam((s * 1.3, -2.5, -2.45), (s * 1.3, 2.0, -2.45), 0.05, SOOT[1], n=3)
        x.beam((s * 0.8, -1.2, -1.9), (s * 1.3, -1.2, -2.45), 0.04, SOOT[1], n=3)
        x.beam((s * 0.8, 1.0, -1.9), (s * 1.3, 1.0, -2.45), 0.04, SOOT[1], n=3)

def heli_rotor(x):
    for a, zb in ((0.3, 0.0), (1.87, 0.03)):   # one blade over the other: they cross at the hub
        c, s = math.cos(a), math.sin(a)
        r = 5.6
        w = 0.2
        x.face([(-r * c - w * s, -r * s + w * c, zb), (r * c - w * s, r * s + w * c, zb), (r * c + w * s, r * s - w * c, zb), (-r * c + w * s, -r * s - w * c, zb)],
               SOOT[1], hint=(0, 0, 1))
    # the underside (2 cm below, so the disc reads from below too)
    for a in (0.3, 1.87):
        c, s = math.cos(a), math.sin(a)
        r = 5.6
        w = 0.2
        x.face([(-r * c - w * s, -r * s + w * c, -0.02 - a * 0.01), (r * c - w * s, r * s + w * c, -0.02 - a * 0.01), (r * c + w * s, r * s - w * c, -0.02 - a * 0.01), (-r * c + w * s, -r * s - w * c, -0.02 - a * 0.01)],
               SOOT[1], hint=(0, 0, -1))

# ---------------------------------------------------------------- grid
GRID = [(14.0 + 9.0 * r_, lat) for r_ in range(4) for lat in (-4.5, 4.5)]
WEEDS_X, WEEDS_Y = 790.0, 280.0
RAIL_X = (START_X + 120.0, START_X + 150.0, START_X + 180.0)   # the target dummies' rails, between the first two box rows
BERM_X = (-470.0, -110.0)    # the firing range's bank along the start straight's outside
PLACED = []                  # hand-placed props (name, x, y, clearance): checks() makes sure each stands clear of the rails

# ---------------------------------------------------------------- assembling
def build_hangar_set(rep):
    mb = MB()
    # local y along the road: world x = HANGAR_X + (-local y?) -> turned 90 degrees
    x = XF(mb, HANGAR_X, NORTH, 0.0, math.pi / 2)
    hangar(x)
    # interior lamps' fittings
    lamp = MB()
    xg = XF(lamp, HANGAR_X, NORTH, 0.0, math.pi / 2)
    lamps = []
    for yy in (-30.0, -15.0, 0.0, 15.0, 30.0):
        wsh = lane_shift(HANGAR_X - yy)   # local y -> world x = HANGAR_X - y under the 90-degree turn
        # local x -> world y: +x -> +y
        xg.box(-0.5 + wsh, 0.5 + wsh, yy - 2.6, yy + 2.6, 9.0, 9.14, LAMP, skip=())
        x.box(-0.7 + wsh, 0.7 + wsh, yy - 2.8, yy + 2.8, 9.14, 9.3, SOOT[1], skip=("-z",))
        for s in (-1, 1):
            x.beam((wsh + s * 0.55, yy, 9.3), (wsh + s * 0.55, yy, 9.42), 0.03, SOOT[1], n=3, caps=False)
        lamps.append(xg.p((wsh, yy, 8.6)))
    # the amber spinner over each door (a separate object turns it)
    # what stands in the bays, behind the lane's rails
    rnd = random.Random(31)
    # north bay (local +x -> world y+... see above): the jet nose towards the door
    jet(XF(mb, HANGAR_X + 6.0, NORTH + 13.2, 0.0, math.pi * 0.5))
    jet(XF(mb, HANGAR_X - 19.0, NORTH - 13.4, 0.0, -math.pi * 0.5), col="4a5866")
    for (ox, oy) in ((HANGAR_X + 24.0, NORTH - 13.0), (HANGAR_X + 9.0, NORTH - 14.5), (HANGAR_X - 22.0, NORTH + 15.0)):
        crate_stack(XF(mb, ox, oy, -0.05, rnd.uniform(-0.2, 0.2)), rnd, 6)
    drums(XF(mb, HANGAR_X + 31.0, NORTH + 13.0, -0.05), rnd, 6)
    drums(XF(mb, HANGAR_X - 31.0, NORTH - 14.0, -0.05), rnd, 5)
    mb.build("DECO_CombatPoligonHangar", loc=(0, 0, 0))
    lamp.build("DECO_CombatPoligon_glow_lamps", loc=(0, 0, 0))
    # outer walls (rockets stop here, a car over the rails stays in): no roof
    col = MB()
    cx = XF(col, HANGAR_X, NORTH, 0.0, math.pi / 2)
    in_x = HANGAR_HW - 0.1
    for s in (-1, 1):
        cx.box(s * in_x - 0.2, s * in_x + 0.2 - 0.002, -HANGAR_HL - 0.02, HANGAR_HL + 0.02, -1.0, 7.0, "808080", skip=())
        for sx in (-1, 1):
            a, b = sorted((sx * 9.2, sx * (HANGAR_HW - 0.35)))
            cx.box(a, b, s * (HANGAR_HL - 0.2) - 0.1, s * (HANGAR_HL - 0.2) + 0.1, -1.0, 7.0, "808080", skip=())
    col.build("COL_CombatPoligon_hangar")
    # the markers the show uses
    for i, q in enumerate(lamps):
        mk("MK_LAMP_%d" % (i + 1), q)
    mk("MK_HANGAR_A", (HANGAR_X - HANGAR_HL, NORTH - HANGAR_HW, 0.0))
    mk("MK_HANGAR_B", (HANGAR_X + HANGAR_HL, NORTH + HANGAR_HW, 14.0))
    # the island round the hangar: apron, parked jets, radar, fuel, tower
    isl = MB()
    ix = W(isl)
    ix.box(HANGAR_X - 58.0, HANGAR_X + 58.0, NORTH + HANGAR_HW + 0.01, NORTH + 48.0, -0.3, -0.14, "8e8d86", top="9a9a94", skip=("-z", ))
    for (ox, oy, a) in ((HANGAR_X - 30.0, NORTH + 34.0, -0.3), (HANGAR_X + 30.0, NORTH + 34.0, 0.3)):
        jet(XF(isl, ox, oy, -0.14, a), col="5a5f66")
    fuel_tank(XF(isl, HANGAR_X + 2.0, NORTH + 38.0, -0.14), rnd)
    fuel_tank(XF(isl, HANGAR_X - 10.0, NORTH + 39.0, -0.14), rnd)
    isl.build("DECO_CombatPoligon_island")
    return lamps

def place_trolley_rails():
    mb = MB()
    Zr = 0.04
    targets = []
    tmb = []
    for r_, xr in enumerate(RAIL_X):
        half = ROAD_HW - 0.25
        for dx in (-0.22, 0.22):
            mb.face([(xr + dx - 0.05, SOUTH - half, Zr), (xr + dx + 0.05, SOUTH - half, Zr), (xr + dx + 0.05, SOUTH + half, Zr), (xr + dx - 0.05, SOUTH + half, Zr)], "b6bdc4", hint=(0, 0, 1))
        # sleepers under them (the paint's 3 cm rung is left to the marks: none of those near here)
        for k in range(14):
            yy = SOUTH - half + 0.5 + k * (2 * half - 1.0) / 13
            mb.face([(xr - 0.42, yy - 0.09, 0.03), (xr + 0.42, yy - 0.09, 0.03), (xr + 0.42, yy + 0.09, 0.03), (xr - 0.42, yy + 0.09, 0.03)], "45331f", hint=(0, 0, 1))
        # buffers at the road's edge: low, yellow, no collider
        for s in (-1, 1):
            X = W(mb)
            X.box(xr - 0.42, xr + 0.42, SOUTH + s * (half - 0.05) - 0.12, SOUTH + s * (half - 0.05) + 0.12, 0.0, 0.42 + 0.01 * r_, YEL, top=RED, skip=("-z",))
        mk("MK_TARGET_RAIL_%d_A" % (r_ + 1), (xr, SOUTH - half + 1.0, 0.04))
        mk("MK_TARGET_RAIL_%d_B" % (r_ + 1), (xr, SOUTH + half - 1.0, 0.04))
        # one dummy on the first rail, two on the others (they never collide: they keep half a run apart)
        for d in range(1 if r_ == 0 else 2):
            name = "%d_%d" % (r_ + 1, d + 1)
            t = MB()
            target_trolley(XF(t))
            t.build("DECO_CombatPoligonTarget_%s" % name, loc=(xr, SOUTH - half + 1.0, 0.04))
            b = MB()
            target_board(XF(b))
            b.build("DECO_CombatPoligonTargetBoard_%s" % name, loc=(xr, SOUTH - half + 1.0, 0.04 + 0.34))
            targets.append(name)
    mb.build("DECO_CombatPoligon_target_rails")
    return targets

def place_tanks(rep):
    names = []
    col = MB()
    for b, (x0, s) in enumerate(zip(CHIC_X, CHIC_SIDE)):
        # two hulls end to end across the road, from the rail to just past the middle
        y_rail = NORTH + s * CHIC_HW
        y_a = y_rail - s * 4.35        # the hull by the rail
        y_b = y_a - s * 8.25           # the hull reaching the middle
        for k, yc in enumerate((y_a, y_b)):
            yaw = (0.05 if k else -0.04) * s
            flip = math.pi if (k + b) % 2 else 0.0
            # local y (the hull's length) across the road: world y
            xf_x = x0 + (0.5 if k else -0.5)
            mb = MB()
            X = XF(mb, 0, 0, 0, yaw + flip)
            tank(X, wrecked=False, turret_yaw=(0.9 - 1.8 * ((b + k) % 2)))
            name = "DECO_CombatPoligonTank_%d_%d" % (b + 1, k + 1)
            mb.build(name, loc=(xf_x, yc, -0.01))
            names.append(name)
            c = XF(col, xf_x, yc, 0.0, yaw)
            c.box(-2.02, 2.02, -4.03, 4.03, -1.0, 2.2, "808080", skip=())
    col.build("COL_CombatPoligon_tanks")
    # hazard blocks at the rail so nothing reads as a gap
    return names

def place_props(rep):
    rnd = random.Random(77)
    p = MB()
    # ---- bunkers
    bun = []
    for k, (x, y, a) in enumerate(((-250.0, -60.0, 0.3), (-120.0, 70.0, 2.9), (205.0, 62.0, 3.3), (420.0, -170.0, -0.5), (-40.0, -70.0, 1.5),
                                   (560.0, 60.0, 1.9), (-620.0, 40.0, 0.8))):
        PLACED.append(("bunker %d" % (k + 1), x, y, 12.0))
        mb = MB()
        bunker(XF(mb, 0, 0, 0, a))
        name = "DECO_CombatPoligonBunker_%d" % (k + 1)
        mb.build(name, loc=(x, y, gz(x, y) - 0.08))
        bun.append(name)
    rep["bunkers"] = bun
    # ---- wrecks out on the range
    for k, (x, y, a, ty) in enumerate(((-205.0, 28.0, 0.8, 0.7), (58.0, -28.0, 2.2, -1.1), (312.0, 96.0, -0.9, 0.3), (-360.0, -20.0, 1.3, 1.8), (150.0, 120.0, 0.2, -0.8),
                                       (480.0, -60.0, 1.1, 0.4), (600.0, -230.0, -0.4, 1.2), (-640.0, 180.0, 2.6, -0.6), (-620.0, -300.0, 0.5, 0.9))):
        PLACED.append(("wreck %d" % (k + 1), x, y, 10.0))
        PLACED.append(("wreck %d crater" % (k + 1), x + 11.0, y - 8.0, 11.0))
        tank(XF(p, x, y, gz(x, y) - 0.06, a), wrecked=True, turret_yaw=ty)
        crater(XF(p, x + 11.0, y - 8.0, gz(x + 11.0, y - 8.0) - 0.02), rnd)
    # ---- shell craters
    for k in range(34):
        x, y = rnd.uniform(-720, 720), rnd.uniform(-400, 300)
        if not road_clear(x, y, 14.0):
            continue
        crater(XF(p, x, y, gz(x, y) - 0.03), rnd)
    # ---- the line of dragon's teeth across the range
    for k in range(26):
        y = -110.0 + k * 8.4
        for c_ in (0, 1):
            x = -8.0 + c_ * 3.4 + (0.0 if k % 2 else 1.7)
            tooth(XF(p, x, y, gz(x, y) - 0.1, 0.785), CONC[(k + c_) % 3])
    # ---- hedgehogs along the rails, on the infield and outside
    for k in range(64):
        i = rnd.randrange(N)
        s = rnd.choice((-1, 1))
        d = rnd.uniform(8.0, 26.0)
        q = R[i] + LN[i] * s * (HW[i] + d)
        if road_clear(q[0], q[1], 4.0) and not (HANGAR_X - 70 < q[0] < HANGAR_X + 70 and q[1] > NORTH - 30) and not (BERM_X[0] - 20 < q[0] < BERM_X[1] + 20 and SOUTH - 60 < q[1] < SOUTH - 5):
            hedgehog(XF(p, q[0], q[1], gz(q[0], q[1]) - 0.1, rnd.uniform(0, 3)), rnd)
    # ---- watch towers
    for (x, y) in ((712.0, -380.0), (735.0, 175.0), (-575.0, 338.0), (-785.0, -475.0), (-110.0, -150.0), (-545.0, -150.0), (845.0, -60.0)):
        PLACED.append(("tower", x, y, 10.0))
        tower(XF(p, x, y, gz(x, y) - 0.15, rnd.uniform(0, 1.5)), rnd)
    # ---- the firing line on the infield, facing the berm over the road
    for k in range(9):
        x = BERM_X[0] + 50.0 + k * 34.0
        y = SOUTH + 42.0
        sandbag_wall(XF(p, x, y, gz(x, y) - 0.04), rnd, 10.0, 3)
        crate_stack(XF(p, x + 3.0, y + 5.0, gz(x + 3.0, y + 5.0) - 0.04), rnd, 3)
    for k in range(3):
        x = BERM_X[0] + 80.0 + k * 90.0; y = SOUTH + 62.0
        truck(XF(p, x, y, gz(x, y) - 0.05, 0.7 - k * 0.2), rnd)
    # the range control tower, on legs, with a red-white roof
    x, y = (BERM_X[0] + BERM_X[1]) / 2, SOUTH + 74.0
    zz = gz(x, y) - 0.1
    ct = XF(p, x, y, zz)
    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        ct.beam((sx * 3.4, sy * 2.4, 0.0), (sx * 3.0, sy * 2.1, 6.2), 0.17, STEEL[3], n=4)
    ct.box(-3.6, 3.6, -2.7, 2.7, 6.2, 6.5, CONCD[0], skip=())
    ct.box(-3.3, 3.3, -2.4, 2.4, 6.5, 7.5, "b0afa8", skip=("-z",))
    ct.face([(-3.31, -2.41, 7.5), (3.31, -2.41, 7.5), (3.31, -2.41, 8.7), (-3.31, -2.41, 8.7)], GLASS, hint=(0, -1, 0))
    ct.face([(3.31, -2.41, 7.5), (3.31, 2.41, 7.5), (3.31, 2.41, 8.7), (3.31, -2.41, 8.7)], GLASS, hint=(1, 0, 0))
    ct.face([(-3.31, 2.41, 7.5), (3.31, 2.41, 7.5), (3.31, 2.41, 8.7), (-3.31, 2.41, 8.7)], GLASS, hint=(0, 1, 0))
    ct.face([(-3.31, -2.41, 7.5), (-3.31, 2.41, 7.5), (-3.31, 2.41, 8.7), (-3.31, -2.41, 8.7)], GLASS, hint=(-1, 0, 0))
    ct.box(-3.8, 3.8, -2.9, 2.9, 8.7, 9.1, RED, top="e6e6e6", skip=())
    # ---- the ammunition stores in a row, outside the north-going east straight
    for k in range(5):
        x, y = 858.0, -20.0 + k * 58.0
        PLACED.append(("igloo %d" % (k + 1), x, y, 14.0))
        igloo(XF(p, x, y, gz(x, y) - 0.12, -math.pi / 2), rnd)
    # ---- and a tank park outside the west side's last straight
    for k in range(5):
        x, y = -810.0, -390.0 + k * 42.0
        PLACED.append(("park tank %d" % (k + 1), x, y, 6.0))
        PLACED.append(("park truck %d" % (k + 1), x - 16.0, y + 10.0, 6.0))
        tank(XF(p, x, y, gz(x, y) - 0.03, 1.57 + 0.04 * k), wrecked=False, turret_yaw=0.0)
        truck(XF(p, x - 16.0, y + 10.0, gz(x - 16.0, y + 10.0) - 0.05, 1.5), rnd)
    # ---- water tower, comms mast
    x, y = -345.0, 112.0
    PLACED.append(("water tower", x, y, 10.0))
    water_tower(XF(p, x, y, gz(x, y) - 0.1))
    x, y = 40.0, 110.0
    PLACED.append(("mast", x, y, 10.0))
    lattice(XF(p, x, y, gz(x, y) - 0.2), 45.0)
    mk("MK_MAST_LIGHT", (x, y, gz(x, y) + 45.0))
    # ---- steppe: dry tufts and rocks everywhere off the road
    for k in range(1150):
        x = rnd.uniform(-1050, 1050); y = rnd.uniform(-720, 620)
        if not road_clear(x, y, 2.5) or (HANGAR_X - 62 < x < HANGAR_X + 62 and NORTH - 25 < y < NORTH + 50):
            continue
        tuft(XF(p, x, y, gz(x, y) - 0.05), rnd)
    for k in range(240):
        x = rnd.uniform(-1400, 1400); y = rnd.uniform(-1000, 900)
        if not road_clear(x, y, 5.0) or (HANGAR_X - 62 < x < HANGAR_X + 62 and NORTH - 25 < y < NORTH + 50):
            continue
        rock(XF(p, x, y, gz(x, y) - 0.2, rnd.uniform(0, 3)), rnd)
    p.build("DECO_CombatPoligon_props")
    # ---- the outer fence
    f = MB()
    fence(f, RINGS[0][0])
    f.build("DECO_CombatPoligon_fence")
    # ---- the berm and what is on it
    bm = MB()
    bx0, bx1 = BERM_X
    hb = berm(bm, rnd, bx0, bx1, SOUTH - ROAD_HW - 3.0, SOUTH - 26.0, SOUTH - 32.0, SOUTH - 52.0)
    bm.build("DECO_CombatPoligon_berm")
    # paper targets standing on the bank's road-side slope, sandbags along its crest
    bo = MB()
    for k in range(9):
        x = bx0 + 80.0 + k * 24.0
        h = hb(x)
        yy = SOUTH - 22.0
        zb = TERR_Z0 + h * 0.62
        bx = XF(bo, x, yy, zb)
        bx.box(-0.08, 0.08, -0.08, 0.08, -0.6, 2.2, WOOD[1], skip=("-z",))
        bx.box(-0.95, 0.95, 0.09, 0.13, 0.4, 2.6, "e6e6e6" if k % 2 else "b8a56a", skip=("-z", "+z"))
        for r_i, (rad, c_) in enumerate(((0.8, RED), (0.52, "e6e6e6"), (0.25, RED))):
            bx.face([(rad * math.cos(2 * math.pi * q / 8), 0.14 + r_i * 0.012, 1.5 + rad * math.sin(2 * math.pi * q / 8)) for q in range(8)], c_, hint=(0, 1, 0))
    for k in range(6):
        x = bx0 + 70.0 + k * 45.0
        h = hb(x)
        sandbag_wall(XF(bo, x, SOUTH - 28.5, TERR_Z0 + h + 0.02), rnd, 8.0, 2)
    bo.build("DECO_CombatPoligon_berm_props")
    # ---- things that move
    flags = []
    for k, x in enumerate((bx0 + 80.0, bx0 + 180.0, bx0 + 280.0)):
        h = hb(x)
        base = (x, SOUTH - 29.0, TERR_Z0 + h)
        pole = MB()
        XF(pole, base[0], base[1], base[2]).beam((0, 0, -0.5), (0, 0, 8.5), 0.07, "e6e6e6", n=5)
        pole.build("DECO_CombatPoligon_flagpole_%d" % (k + 1))
        fl = MB()
        for s in (0, 1):
            fl.face([(0.08, 0.0 - s * 0.0, 0.0), (3.2, 0.0, 0.12), (3.2, 0.0, 1.5), (0.08, 0.0, 1.9)], RED, hint=(0, 1 if s == 0 else -1, 0)) if s == 0 else None
        # thin: both sides, 2 cm apart
        fl.face([(0.08, -0.02, 0.0), (3.2, -0.02, 0.12), (3.2, -0.02, 1.5), (0.08, -0.02, 1.9)], "e63326", hint=(0, -1, 0))
        o = fl.build("DECO_CombatPoligonFlag_%d" % (k + 1), loc=(base[0], base[1], base[2] + 6.5))
        flags.append(o.name)
    rep["flags"] = flags
    # the radar on the island: mast, then the dish that turns
    rx, ry = HANGAR_X - 40.0, NORTH + 36.0
    mast = MB()
    lattice(XF(mast, rx, ry, -0.14), 15.0, base=1.6)
    mast.build("DECO_CombatPoligon_radarmast")
    dish = MB()
    d = XF(dish)
    d.cyl(0, 0, 0.0, 0.7, 0.5, 6, SOOT[1], top=STEEL[3])
    # a curved rectangular reflector facing -y
    cols = ["b6bdc4", "9aa0a8", "c9cdd2"]
    for i in range(6):
        for j in range(3):
            x0 = -3.6 + i * 1.2; x1 = x0 + 1.2
            z0 = 0.7 + j * 1.0; z1 = z0 + 1.0
            def yy(xv, zv):
                return 0.08 * (xv * xv) + 0.12 * (zv - 2.2) ** 2
            q = [(x0, yy(x0, z0), z0), (x1, yy(x1, z0), z0), (x1, yy(x1, z1), z1), (x0, yy(x0, z1), z1)]
            dish.face(q, cols[(i + j) % 3], hint=(0, -1, 0))
            dish.face([(a, b + 0.08, c) for a, b, c in q], "4a4e54", hint=(0, 1, 0))
    dish.build("DECO_CombatPoligonRadar", loc=(rx, ry, 15.0 - 0.3))
    # the windsock on the island
    # hazard beacons over the hangar's doors (spun)
    beacons = []
    for k, xb in enumerate((HANGAR_X + HANGAR_HL + 0.2, HANGAR_X - HANGAR_HL - 0.2)):
        b = MB()
        X = XF(b)
        X.cyl(0, 0, 0.0, 0.2, 0.34, 7, SOOT[1], top=STEEL[3])
        X.box(-0.32, 0.32, -0.09, 0.09, 0.2, 0.62, GLOWRED, skip=("-z",))
        name = "DECO_CombatPoligonBeacon_%d" % (k + 1)
        b.build(name, loc=(xb, NORTH + 11.5, 9.95))
        beacons.append(name)
    # the helicopter, parked high over the middle (the show flies it)
    hb_ = MB()
    heli_body(XF(hb_))
    hb_.build("DECO_CombatPoligonHeli", loc=(MID[0], MID[1], 46.0))
    hr = MB()
    heli_rotor(XF(hr))
    hr.build("DECO_CombatPoligonHeliRotor", loc=(MID[0], MID[1], 46.55))
    mk("MK_HELI_CENTER", (MID[0], MID[1], 46.0))
    # tumbleweeds (DriftTumbleweeds takes them as a group's children)
    for k in range(8):
        w = MB()
        X = XF(w)
        X.cyl(0, 0, -0.45, 0.0, 0.2, 6, "8e7f4c", r2=0.5, cap=False)
        X.cyl(0, 0, 0.0, 0.45, 0.5, 6, "6b5c33", r2=0.2, top="8e7f4c")
        for a in range(4):
            X.beam((0.3 * math.cos(a * 1.57), 0.3 * math.sin(a * 1.57), -0.2), (-0.35 * math.sin(a * 1.57), 0.35 * math.cos(a * 1.57), 0.33), 0.04, "59401f", n=3, caps=False)
        w.build("DECO_CombatPoligonWeed_%d" % (k + 1), loc=(-150.0 + k * 3.0, -10.0, 0.5))

def build_markers():
    for i, (x, y, tx, ty) in enumerate(GATES):
        mk("MK_GATE_%02d" % i, (x, y, 0.0), face_dir_deg(tx, ty))
    for k, (back, lat) in enumerate(GRID):
        mk("MK_SPAWN_%d" % (k + 1), (START_X - back, SOUTH + lat, 0.3), face_dir_deg(1, 0))
    mk("MK_FALL_Y", (0, 0, -10.0))
    mk("MK_TRACK_CENTER", (0, 0, 0))
    mk("MK_WEEDS", (WEEDS_X, WEEDS_Y, 0.05))   # on the north-going east straight: the weeds blow along x, across it

def export():
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')

def write_path():
    gates = [v for (x, y, _, _) in GATES for v in (x, y, 0.0)]
    path = [round(float(v), 3) for q in PATH for v in (q[0], q[1], 0.0)]
    with open(OUT_PATH, "w", encoding="utf-8") as f:
        json.dump({"gates": gates, "path": path}, f)

def corner_table():
    """the straights' lengths (after each corner) and each corner's turn (+ left) and radius"""
    n = len(CORNERS)
    ends, out = [], []
    for i in range(n):
        p0 = np.array(CORNERS[i - 1][:2]); p1 = np.array(CORNERS[i][:2]); p2 = np.array(CORNERS[(i + 1) % n][:2])
        r = CORNERS[i][2]
        d0 = (p1 - p0) / np.linalg.norm(p1 - p0); d1 = (p2 - p1) / np.linalg.norm(p2 - p1)
        turn = math.acos(max(-1, min(1, float(d0 @ d1))))
        sign = 1.0 if d0[0] * d1[1] - d0[1] * d1[0] > 0 else -1.0
        t = r * math.tan(turn / 2)
        ends.append((p1 - d0 * t, p1 + d1 * t))
        out.append({"at": [CORNERS[i][0], CORNERS[i][1]], "turn_deg": round(math.degrees(turn) * sign), "radius_m": r})
    st = [round(float(np.linalg.norm(ends[(i + 1) % n][0] - ends[i][1])), 1) for i in range(n)]
    return st, out

def checks(rep):
    """the numbers: path length, road width, rows against barricades, grid on the road, gates off the fork and the chicane"""
    bad = []
    rows = rows_check()
    rep["path_length"] = round(float(PATH_LEN), 1)
    rep["path_points"] = len(PATH)
    rep["rows"] = [(r_[0], r_[1]) for r_ in rows]
    boxes = barricade_boxes()
    px = np.array([q[0] for r_ in rows for q in r_[2]]); py = np.array([q[1] for r_ in rows for q in r_[2]])
    for x, y in zip(px, py):
        for (a, b, c, d) in boxes:
            if a - 3.5 < x < b + 3.5 and c - 2.0 < y < d + 2.0:
                bad.append("row spot %.1f,%.1f in a barricade" % (x, y))
        if abs(y - NORTH) < 12 and HANGAR_X - HANGAR_HL - 10 < x < HANGAR_X + HANGAR_HL + 10:
            bad.append("row spot %.1f,%.1f at the hangar" % (x, y))
        if abs(y - SOUTH) < 12 and RAIL_X[0] - 3 < x < RAIL_X[-1] + 3:
            bad.append("row spot %.1f,%.1f on the target rails" % (x, y))
        # at least 3 m from every rail: every box stands on the road with room
        d_ = min(seg_dist(np.array([x]), np.array([y]), RINGS[k][0])[0] for k in range(3))
        if d_ < 2.5:
            bad.append("row spot %.1f,%.1f only %.1f m from a rail" % (x, y, d_))
    # the bots' line stays 3 m clear of every rail and barricade
    pxs, pys = PATH[:, 0], PATH[:, 1]
    d0 = np.minimum(np.minimum(seg_dist(pxs, pys, RINGS[0][0]), seg_dist(pxs, pys, RINGS[1][0])), seg_dist(pxs, pys, RINGS[2][0]))
    rep["path_min_rail_dist"] = round(float(d0.min()), 2)
    if d0.min() < 3.0:
        bad.append("path %.2f m from a rail" % d0.min())
    for x, y in PATH:
        for (a, b, c, d) in boxes:
            if a - 1.5 < x < b + 1.5 and c - 1.5 < y < d + 1.5:
                bad.append("path %.1f,%.1f hits a barricade" % (x, y))
    # free width at each barricade
    rep["barricade_free_m"] = [round(float((NORTH + CHIC_HW) - (NORTH + 1.3)), 2)] * 3
    # straights
    st, corners = corner_table()
    rep["straights_m"] = st
    rep["corners"] = corners
    if max(st) > 455.0:
        bad.append("a straight of %.0f m" % max(st))
    # the circuit: closed, its length, its tightest radius (the bots' line), far parts of the road kept apart
    seg_r = np.linalg.norm(np.roll(R, -1, axis=0) - R, axis=1)
    rep["route_length"] = round(float(seg_r.sum()), 1)
    rep["route_closing_gap_m"] = round(float(seg_r[-1]), 2)
    if seg_r.max() > 9.0 or seg_r.min() < 0.5:
        bad.append("route spacing %.2f..%.2f m" % (seg_r.min(), seg_r.max()))
    a_, b_, c_ = np.roll(PATH, 1, axis=0), PATH, np.roll(PATH, -1, axis=0)
    ab_ = np.linalg.norm(b_ - a_, axis=1); bc_ = np.linalg.norm(c_ - b_, axis=1); ca_ = np.linalg.norm(a_ - c_, axis=1)
    cr = np.abs((b_ - a_)[:, 0] * (c_ - a_)[:, 1] - (b_ - a_)[:, 1] * (c_ - a_)[:, 0])
    rad = ab_ * bc_ * ca_ / np.maximum(2 * cr, 1e-9)
    rep["path_min_radius_m"] = round(float(rad.min()), 1)
    if rad.min() < 25.0:
        bad.append("path radius %.1f m at %s" % (rad.min(), PATH[int(np.argmin(rad))].round(1)))
    Sr = np.concatenate([[0.0], np.cumsum(seg_r)])[:-1]
    far_min = 1e9
    for i in range(0, N, 2):
        dd = np.linalg.norm(R - R[i], axis=1)
        along = np.abs(Sr - Sr[i]); along = np.minimum(along, Sr[-1] + seg_r[-1] - along)
        dd = np.where(along > 150.0, dd, 1e9)
        far_min = min(far_min, float(dd.min()))
    rep["route_far_parts_min_m"] = round(far_min, 1)
    if far_min < 2 * ROAD_HW + 30.0:
        bad.append("two far parts of the road only %.1f m apart" % far_min)
    # gates: count and spacing
    gaps = gate_gaps()
    rep["gates"] = len(GATES)
    rep["gate_gaps_m"] = gaps
    split_gap = max(gaps)   # the one across the split
    if min(gaps) < 150.0 or sorted(gaps)[-2] > 300.0 or split_gap > 480.0:
        bad.append("gate gaps %.0f..%.0f m" % (min(gaps), max(gaps)))
    # hand-placed props clear of the rails
    for name, x, y, clear in PLACED:
        d_ = min(seg_dist(np.array([x]), np.array([y]), RINGS[k][0])[0] for k in range(3))
        if d_ < clear:
            bad.append("%s at %.0f,%.0f only %.1f m from a rail" % (name, x, y, d_))
    rep["road_width_m"] = {"route": 2 * ROAD_HW, "lane": 2 * LANE_HW, "chicane": 2 * CHIC_HW}
    # the split's lengths
    seg = np.linalg.norm(np.diff(R[i_d - 1:i_m + 2], axis=0), axis=1).sum()
    rep["split_m"] = {"round": round(float(seg), 1), "through": round(float(R[i_d - 1, 0] - R[i_m + 1, 0]), 1)}
    # grid spots on the road
    for back, lat in GRID:
        x = START_X - back
        if x - 3.2 < S1_X0 or abs(lat) > ROAD_HW - 2:
            bad.append("grid spot off the straight")
    # every gate on the road, off the wide stretches
    for (x, y, _, _) in GATES:
        d_ = min(seg_dist(np.array([x]), np.array([y], float), RINGS[k][0])[0] for k in range(3))
        if d_ < 8.5 or d_ > 9.5:
            bad.append("gate %.0f,%.0f is %.1f m from a rail" % (x, y, d_))
    rep["problems"] = bad

def main():
    global _grid, HANGAR_GLOW
    L.new_scene()
    rep = {}
    _grid = terrain_grid()
    build_road()
    build_paint()
    build_rails()
    build_terrain()
    lamps = build_hangar_set(rep)
    targets = place_trolley_rails()
    tanks = place_tanks(rep)
    place_props(rep)
    build_markers()
    rep["targets"] = targets
    rep["tanks"] = tanks
    checks(rep)
    write_path()
    per, total = L.stats()
    rep["tris_total"] = total
    rep["per_object"] = per
    def dims(name):
        o = bpy.data.objects[name]
        v = np.array([o.matrix_world @ c.co for c in o.data.vertices]) if False else np.array([list(c.co) for c in o.data.vertices])
        return [round(float(a), 3) for a in (v.max(0) - v.min(0))]
    rep["dims"] = {k: dims(k) for k in ("DECO_CombatPoligonTank_1_1", "DECO_CombatPoligonBunker_1", "DECO_CombatPoligonTarget_1_1", "DECO_CombatPoligonTargetBoard_1_1")}
    L.finish(OUT_BLEND)
    export()
    with open(OUT_REP, "w", encoding="utf-8") as f:
        json.dump(rep, f, indent=1)
    print("POLIGON tris", total, "path", rep["path_length"], "problems", len(rep["problems"]))
    for b in rep["problems"][:12]:
        print(" -", b)

if __name__ == "__main__":
    main()
