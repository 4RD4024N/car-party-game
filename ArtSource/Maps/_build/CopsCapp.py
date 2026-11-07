# -*- coding: utf-8 -*-
# CopsCapp.py - HIRSIZ POLIS "Kapadokya": twisting valleys between fairy chimneys at sunrise, hot-air balloons in the sky.
# One whole-scene model (prefixes as the city: ROAD_/SOLID_ collide and show, COL_ collide only, DECO_ show only, BRK_ props,
# MK_ markers), read by PrototypeBuilder.CopsCapp.cs into Map_Cops_Capp.
#   blender -b --factory-startup --python ArtSource/Maps/_build/CopsCapp.py
# Out: Assets/_Game/Art/Arenas/CopsCapp.fbx, ArtSource/Maps/_build/CopsCapp_report.json (with the layout's checks).
#
# Blender (x, y, z) lands in Unity as (-x, z, -y); an empty's -Y is Unity's forward. Floors are all at z >= 0 (the mode's
# fallHeight is -5). Layout (Blender coordinates):
#   police post SW (-114,-80), cave church = hideout NE (112,86), escapes: balloon field NW (-105,82), caravanserai SE (110,-86),
#   dovecotes S (5,-91). Eleven valleys join them round a central basin with the great chimney island at (0,0). Gold in the niches
#   of 16 chimneys. The tunnel runs along X at y=-24 from x=66 to x=99, through the rock between the SE valley and the E valley:
#   inside 3.6 m wide (a car is 2.2 m, two do not fit), against ~150 m round by the caravanserai.
# All car containment is one COL_ wall: the zero contour of the "open" field, a vertical ribbon 32 m tall, with a ceiling on top.
# Parts (object names carry the plan's keys): CopsCappChimneyA/B/C, CopsCappCaveHouse, CopsCappBalloon, CopsCappTunnel.
import bpy, math, os, sys, json, random
import numpy as np
from collections import deque

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402  (palette snapping to existing cells)
A = F.A

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "CopsCapp.fbx")
OUT_REPORT = os.path.join(HERE, "CopsCapp_report.json")

rnd = random.Random(1071)
INFO = {"parts": {}}

# ---------------------------------------------------------------- palette (real cells only)
ROCK_LOW = ["ebddbe", "d9c79e", "d8d1be"]
ROCK_MID = ["d8d1be", "b5ad98", "d9c79e", "b5ad98"]
ROCK_ROSE = ["c46a45", "c66a3d", "9c4f32"]
ROCK_TOP = ["9e9c94", "b5ad98", "8d8478"]
HAT = ["5b5146", "6b5f48", "47494f"]
FLOOR = ["e6d3a8", "e6d3a8", "b5a784", "d9c79e"]
FLOOR_WORN = ["b5a784", "8c7f6b"]
FLOOR_EDGE = ["e6d3a8", "d9c79e"]
WOOD, WOOD_D, WOOD_L = "734c2e", "4b3524", "b07a45"
DARK = "221e19"
LAMP, WINDOW = "fff2bf", "ffe27a"
GOLD, GOLD2 = "f5cc1a", "e0b030"
CLOTH = ["d62828", "2a5fa8", "f28c26", "963028", "3e8a48", "fad940", "e63326", "2f5e9e"]
BALLOONS = [("d62828", "fad940"), ("2a5fa8", "f2f2ed"), ("f28c26", "963028"), ("3e8a48", "fad940"), ("e63326", "f2f2ed"),
            ("7a4fc9", "f28c26"), ("3a66c8", "fad940"), ("963028", "e8e4d4"), ("4aa58e", "f4ecd8"), ("d64c6b", "f2f2ed"),
            ("f28c26", "2f5e9e"), ("fad940", "c8403a")]
SKY = [(-4, "f3e3a0"), (3, "f6c9a8"), (7, "f6c9a8"), (11, "f0b8c0"), (16, "cdb7e6"), (22, "a8d0ff"), (31, "8cbfe6"), (44, "8cbfe6"),
       (60, "4f7fb0"), (90, "4f7fb0")]


def ss(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def ssf(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- layout: valley centre lines (x, y, half width)
VALLEYS = {
    "A": [(-114, -70, 11), (-130, -46, 9), (-104, -22, 9), (-128, 10, 9), (-112, 42, 9.5), (-104, 68, 11)],
    "B": [(-96, -82, 10), (-72, -84, 9), (-52, -56, 9), (-24, -34, 9.5), (0, 0, 12)],
    "C": [(-84, 84, 10), (-62, 84, 9), (-46, 54, 9), (-24, 28, 9.5), (0, 0, 12)],
    "D": [(0, 0, 12), (24, 30, 9.5), (50, 24, 9), (66, 54, 9), (92, 62, 10)],
    "E": [(0, 0, 12), (30, -12, 9.5), (56, -14, 10), (56, -36, 10), (64, -58, 9), (88, -72, 10), (100, -84, 11)],
    "F": [(116, -70, 11), (130, -50, 9), (108, -24, 9), (128, 8, 9), (106, 36, 9.5), (112, 54, 11)],
    "G": [(-84, 84, 10), (-58, 98, 9), (-24, 102, 9), (8, 88, 10), (44, 100, 9), (70, 92, 9), (88, 66, 10)],
    "H": [(-72, -84, 9), (-40, -102, 9), (-12, -94, 10), (5, -91, 12), (32, -78, 9), (60, -100, 9), (84, -104, 9), (100, -94, 10)],
    "I": [(-104, -22, 9), (-70, -6, 9), (-30, -4, 10), (0, 0, 12)],
}
# Plazas and forecourts (x0, x1, y0, y1): their walls are straight.
PLAZA_P = (-138, -90, -100, -60)     # police post: its building behind the wall at y = -100
PLAZA_E1 = (-140, -88, 64, 104)      # balloon field
PLAZA_H = (92, 132, 48, 78)          # the church's forecourt: the facade at y = 78
PLAZA_E2 = (92, 130, -104, -68)      # caravanserai: its gate behind the wall at y = -104
FORE_W = (46, 66, -36, -12)          # the tunnel's west forecourt: the portal at x = 66
FORE_E = (99, 116, -36, -12)         # the tunnel's east forecourt: the portal at x = 99
BOXES = [PLAZA_P, PLAZA_E1, PLAZA_H, PLAZA_E2, FORE_W, FORE_E]
CIRCLES = [(0, 0, 34), (5, -91, 19)]  # central basin, dovecote square
# Terrain-only notches: flat ground behind the wall for a building to stand on.
NOTCHES = [(-136, -106, -117, -100), (96, 126, -119, -104)]
# Free-standing chimneys in valleys: (x, y, R, widen radius)
ISLANDS = [(-104, -22, 4.0, 18), (-52, -56, 3.5, 16), (-46, 54, 3.5, 16), (-24, 102, 3.5, 16), (50, 24, 3.5, 16), (64, -58, 3.5, 16),
           (128, 8, 3.5, 16), (-40, -102, 3.5, 16), (-128, 10, 4.0, 16)]
# Gold chimneys in bays: (valley, fraction along it, side: +1 left of the way it runs, -1 right)
BAYS = [("A", 0.17, 1), ("A", 0.62, 1), ("B", 0.42, -1), ("B", 0.80, -1), ("C", 0.42, 1), ("G", 0.28, 1), ("G", 0.68, 1), ("D", 0.30, 1),
        ("E", 0.20, -1), ("E", 0.73, 1), ("F", 0.17, -1), ("F", 0.74, -1), ("H", 0.30, -1), ("H", 0.72, -1)]
NICHE_R = 6.5
BAY_R = 10.0
# Tunnel
TY, TX0, TX1 = -24.0, 66.0, 99.0
THW = 1.8
TF0, TF1 = 70.0, 95.0                # the throats narrow from THF at the portals to THW here
THF = 5.0
# Church
ROOM = (99, 125, 82, 106)
DOOR = (106, 118, 72, 88)   # overlaps the forecourt and the nave, so the opening has no seam in the field
CX = 112.0


def poly_pt(pts, frac):
    ls = [math.hypot(pts[i + 1][0] - pts[i][0], pts[i + 1][1] - pts[i][1]) for i in range(len(pts) - 1)]
    s = frac * sum(ls)
    for i, l in enumerate(ls):
        if s <= l or i == len(ls) - 1:
            t = s / l
            a, b = pts[i], pts[i + 1]
            d = ((b[0] - a[0]) / l, (b[1] - a[1]) / l)
            return (a[0] + t * (b[0] - a[0]), a[1] + t * (b[1] - a[1])), d, a[2] + t * (b[2] - a[2])
        s -= l


def bay_list():
    out = []
    for (v, frac, side) in BAYS:
        p, d, hw = poly_pt(VALLEYS[v], frac)
        n = (-d[1] * side, d[0] * side)
        b = (p[0] + n[0] * (hw + 3), p[1] + n[1] * (hw + 3))
        c = (b[0] + n[0] * 6, b[1] + n[1] * 6)
        out.append({"v": v, "b": b, "c": c, "dir": (-n[0], -n[1])})
    return out


BAY = bay_list()


def f_poly(X, Y, pts):
    out = np.full(X.shape, 1e9)
    for (ax, ay, ah), (bx, by, bh) in zip(pts[:-1], pts[1:]):
        dx, dy = bx - ax, by - ay
        t = np.clip(((X - ax) * dx + (Y - ay) * dy) / (dx * dx + dy * dy), 0, 1)
        out = np.minimum(out, np.hypot(X - ax - t * dx, Y - ay - t * dy) - (ah + t * (bh - ah)))
    return out


def f_box(X, Y, b):
    dx = np.maximum(b[0] - X, X - b[1])
    dy = np.maximum(b[2] - Y, Y - b[3])
    return np.minimum(np.maximum(dx, dy), 0) + np.hypot(np.maximum(dx, 0), np.maximum(dy, 0))


def f_valleys(X, Y):
    """Valleys alone, with an organic wiggle that dies out near the portals, the church and the plazas (straight walls there)."""
    f = np.full(X.shape, 1e9)
    for pts in VALLEYS.values():
        f = np.minimum(f, f_poly(X, Y, pts))
    keep = np.ones(X.shape)
    for b in BOXES:
        keep = np.minimum(keep, ss(4, 18, f_box(X, Y, b)))
    wiggle = 1.5 * np.sin(X * 0.13 + 1.4 * np.sin(Y * 0.09)) + 1.0 * np.sin(Y * 0.17 + 0.8 * np.cos(X * 0.07) + 2.0)
    return f + wiggle * keep


def f_open(X, Y):
    """Where the terrain is floor (not counting the tunnel and the church's inside)."""
    f = f_valleys(X, Y)
    for b in BOXES:
        f = np.minimum(f, f_box(X, Y, b))
    for (x, y, r) in CIRCLES:
        f = np.minimum(f, np.hypot(X - x, Y - y) - r)
    for (x, y, _r, w) in ISLANDS:
        f = np.minimum(f, np.hypot(X - x, Y - y) - w)
    for b in BAY:
        f = np.minimum(f, np.hypot(X - b["b"][0], Y - b["b"][1]) - BAY_R)
    return f


def f_tunnel(X, Y):
    hw = np.where(X < TF0, THF + (THW - THF) * np.clip((X - TX0) / (TF0 - TX0), 0, 1),
                  np.where(X > TF1, THW + (THF - THW) * np.clip((X - TF1) / (TX1 - TF1), 0, 1), THW))
    return np.maximum(np.abs(Y - TY) - hw, np.maximum((TX0 - 4) - X, X - (TX1 + 4)))


def f_walls(X, Y):
    """Where a car can be: the contour of this is the wall."""
    f = np.minimum(f_open(X, Y), f_tunnel(X, Y))
    return np.minimum(np.minimum(f, f_box(X, Y, ROOM)), f_box(X, Y, DOOR))


# ---------------------------------------------------------------- terrain height
GX = np.arange(-180.0, 180.1, 3.0)
GY = np.arange(-141.0, 141.1, 3.0)
FLATS = [(60, -24, 14, 26), (105, -24, 14, 26), (-114, -80, 26, 40), (-112, 84, 30, 44), (112, 64, 26, 40), (110, -86, 24, 36), (5, -91, 18, 28)]


def floor_height(X, Y):
    u = 0.9 * (0.5 + 0.5 * np.sin(X * 0.045 + 0.7) * np.cos(Y * 0.038 - 0.4))
    u = u + 1.6 * ss(60, 92, Y) * (1 - ss(40, 75, np.abs(X - 10)))
    u = u + 1.0 * ss(70, 100, -Y) * (1 - ss(30, 60, np.abs(X + 25)))
    flat = np.zeros(X.shape)
    for (x, y, r0, r1) in FLATS:
        flat = np.maximum(flat, 1 - ss(r0, r1, np.hypot(X - x, Y - y)))
    return u * (1 - flat)


GMX, GMY = np.meshgrid(GX, GY, indexing="ij")
FH = f_open(GMX, GMY)
for b in NOTCHES:
    FH = np.minimum(FH, f_box(GMX, GMY, b))
_jit = np.random.RandomState(7).uniform(-0.55, 0.55, FH.shape)
_top = 11 + 3.6 * np.sin(GMX * 0.07 + 1.1 * np.sin(GMY * 0.05)) + 2.6 * np.sin(GMY * 0.11 + GMX * 0.03) + 7 * ss(8, 34, FH) + 6 * ss(30, 90, FH)
GF = floor_height(GMX, GMY)
# The rock starts a metre behind the wall line, so no slope (which a 3 m grid smears) reaches where a car can be.
GH = GF + _top * ss(1.0, 6.0, FH) + _jit * ss(1.2, 3.2, FH)
# Rock over the tunnel: never lower than 6 m (the tube's roof is at 3.75), and under the portals' tops at the portals.
_mask = (GMX >= 69) & (GMX <= 96) & (np.abs(GMY - TY) <= 9)   # columns 66 and 99 are the walls' feet: floor
GH[_mask] = np.maximum(GH[_mask], 6.0)
_mask2 = ((GMX >= 69) & (GMX <= 75) | (GMX >= 90) & (GMX <= 96)) & (np.abs(GMY - TY) <= 8.5)
GH[_mask2] = np.minimum(GH[_mask2], 8.8)
# Rock over the church: above its vault; level under the facade block's top.
_mask = (GMX >= 96) & (GMX <= 128) & (GMY >= 81) & (GMY <= 118)
GH[_mask] = np.maximum(GH[_mask], 12.5)
_mask = (GMX >= 96) & (GMX <= 128) & (GMY >= 81) & (GMY <= 90)
GH[_mask] = 12.5
# The grid's outer edge stands above the far skirt.
_edge = (np.abs(GMX) > 170) | (np.abs(GMY) > 131)
GH[_edge] = np.maximum(GH[_edge], 8.0)
# Terrain removed where a portal's hole goes (hidden under the portals' tops): cells (x0, x1, y0, y1), all on grid lines.
HOLES = [(63, 75, -30, -18), (90, 102, -30, -18), (102, 123, 75, 84)]


def ground(x, y):
    """Terrain height (bilinear; on floors, where it is smooth, within millimetres of the mesh)."""
    i = int(np.clip((x - GX[0]) // 3, 0, len(GX) - 2))
    j = int(np.clip((y - GY[0]) // 3, 0, len(GY) - 2))
    s, t = (x - GX[i]) / 3, (y - GY[j]) / 3
    return float((GH[i, j] * (1 - s) + GH[i + 1, j] * s) * (1 - t) + (GH[i, j + 1] * (1 - s) + GH[i + 1, j + 1] * s) * t)


def fw(x, y):
    return float(f_walls(np.array([[x]], float), np.array([[y]], float))[0, 0])


def in_hole(x, y):
    return any(h[0] <= x <= h[1] and h[2] <= y <= h[3] for h in HOLES)


def rock_col(z, n):
    z2 = z + (n - 0.5) * 3.0
    band = math.sin(z2 * 0.85 + 1.2)
    if 3.0 < z2 < 24 and band > 0.72:
        return ROCK_ROSE[int(n * 37) % 3]
    if z2 < 5:
        return ROCK_LOW[int(n * 31) % 3]
    if z2 < 15:
        return ROCK_MID[int(n * 41) % 4]
    return ROCK_TOP[int(n * 29) % 3]


def terrain():
    road, rock, edge = A.MB(), A.MB(), A.MB()
    for i in range(len(GX) - 1):
        for j in range(len(GY) - 1):
            x0, x1, y0, y1 = GX[i], GX[i + 1], GY[j], GY[j + 1]
            cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
            if in_hole(cx, cy):
                continue
            p = [(x0, y0, GH[i, j]), (x1, y0, GH[i + 1, j]), (x1, y1, GH[i + 1, j + 1]), (x0, y1, GH[i, j + 1])]
            fmax = float(max(FH[i, j], FH[i + 1, j], FH[i + 1, j + 1], FH[i, j + 1]))
            fmin = float(min(FH[i, j], FH[i + 1, j], FH[i + 1, j + 1], FH[i, j + 1]))
            fc = float((FH[i, j] + FH[i + 1, j] + FH[i + 1, j + 1] + FH[i, j + 1]) / 4)
            if fmax > 1.0 and fmin <= 1.5:
                # the wall's foot: shown as rock, driven on as plain floor (1.5 cm under, nothing shows it)
                edge.face([(x0, y0, GF[i, j] - 0.015), (x1, y0, GF[i + 1, j] - 0.015), (x1, y1, GF[i + 1, j + 1] - 0.015), (x0, y1, GF[i, j + 1] - 0.015)], "8e8e88", hint=(0, 0, 1))
            tris = [(p[0], p[1], p[2]), (p[0], p[2], p[3])] if (i + j) % 2 else [(p[0], p[1], p[3]), (p[1], p[2], p[3])]
            for t in tris:
                n = rnd.random()
                z = (t[0][2] + t[1][2] + t[2][2]) / 3
                if fmax <= 1.0:
                    if fc < -5.5:
                        col = FLOOR_WORN[0] if n < 0.45 else (FLOOR_WORN[1] if n < 0.75 else FLOOR[int(n * 40) % 4])
                    elif fc > -1.5:
                        col = FLOOR_EDGE[int(n * 19) % 2]
                    else:
                        col = FLOOR[int(n * 43) % 4]
                    road.face(t, col, hint=(0, 0, 1))
                else:
                    rock.face(t, rock_col(z, n), hint=(0, 0, 1))
    built(edge, "COL_CopsCappGroundEdge")
    built(road, "ROAD_CopsCappFloor")
    built(rock, "DECO_CopsCappRock")


def built(mb, name, loc=(0, 0, 0)):
    ob = mb.build(name, loc=loc)
    INFO["parts"][name] = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    return ob


# ---------------------------------------------------------------- the wall: the contour of f_walls, simplified
def contour():
    xs = np.arange(-179.5, 180.0, 1.0)
    ys = np.arange(-140.5, 141.0, 1.0)
    X, Y = np.meshgrid(xs, ys, indexing="ij")
    f = f_walls(X, Y)
    inside = f <= 0
    nb = {}
    pos = {}

    def edge_h(i, j):
        k = ("h", i, j)
        if k not in pos:
            a, b = f[i, j], f[i + 1, j]
            pos[k] = (xs[i] + (a / (a - b)), ys[j])
        return k

    def edge_v(i, j):
        k = ("v", i, j)
        if k not in pos:
            a, b = f[i, j], f[i, j + 1]
            pos[k] = (xs[i], ys[j] + (a / (a - b)))
        return k

    def link(p, q):
        nb.setdefault(p, []).append(q)
        nb.setdefault(q, []).append(p)

    c = inside[:-1, :-1].astype(int) + inside[1:, :-1] + inside[1:, 1:] + inside[:-1, 1:]
    for i, j in zip(*np.nonzero((c > 0) & (c < 4))):
        a, b, cc, d = inside[i, j], inside[i + 1, j], inside[i + 1, j + 1], inside[i, j + 1]
        es = []
        if a != b:
            es.append(edge_h(i, j))
        if b != cc:
            es.append(edge_v(i + 1, j))
        if cc != d:
            es.append(edge_h(i, j + 1))
        if d != a:
            es.append(edge_v(i, j))
        if len(es) == 2:
            link(es[0], es[1])
        else:
            # a saddle: the middle's sign decides
            mid = (f[i, j] + f[i + 1, j] + f[i + 1, j + 1] + f[i, j + 1]) / 4 <= 0
            if mid == bool(a):
                link(es[0], es[1])
                link(es[2], es[3])
            else:
                link(es[0], es[3])
                link(es[1], es[2])
    loops = []
    seen = set()
    for start in nb:
        if start in seen:
            continue
        loop = [start]
        seen.add(start)
        prev, cur = None, start
        while True:
            nxt = [q for q in nb[cur] if q != prev]
            nxt = [q for q in nxt if q not in seen] or (nb[cur] if len(loop) > 2 and start in nb[cur] else [])
            if not nxt or nxt[0] == start:
                break
            prev, cur = cur, nxt[0]
            seen.add(cur)
            loop.append(cur)
        loops.append([pos[k] for k in loop])
    return [simplify_closed(l, 0.08) for l in loops if len(l) >= 3]


def dp(pts, tol):
    if len(pts) < 3:
        return pts
    a, b = pts[0], pts[-1]
    dx, dy = b[0] - a[0], b[1] - a[1]
    l = math.hypot(dx, dy) or 1e-9
    best, bi = -1, -1
    for i in range(1, len(pts) - 1):
        d = abs((pts[i][0] - a[0]) * dy - (pts[i][1] - a[1]) * dx) / l
        if d > best:
            best, bi = d, i
    if best <= tol:
        return [a, b]
    return dp(pts[:bi + 1], tol)[:-1] + dp(pts[bi:], tol)


def simplify_closed(pts, tol):
    n = len(pts)
    h = n // 2
    return dp(pts[:h + 1], tol)[:-1] + dp(pts[h:] + [pts[0]], tol)[:-1]


def walls(loops):
    mb = A.MB()
    n = 0
    for l in loops:
        for k in range(len(l)):
            a, b = l[k], l[(k + 1) % len(l)]
            mb.face([(a[0], a[1], -2), (b[0], b[1], -2), (b[0], b[1], 30), (a[0], a[1], 30)], "8c8c8c")
            n += 1
    INFO["wall_loops"], INFO["wall_quads"] = len(loops), n
    built(mb, "COL_CopsCappWalls")
    mb = A.MB()
    mb.face([(-185, -145, 30), (185, -145, 30), (185, 145, 30), (-185, 145, 30)], "8c8c8c", hint=(0, 0, -1))
    built(mb, "COL_CopsCappCeiling")


# ---------------------------------------------------------------- helpers
class T:
    """Faces drawn in a local frame: rotated about Z by rot degrees, moved to o."""

    def __init__(self, mb, o=(0, 0, 0), rot=0.0, s=1.0):
        self.mb, self.o, self.sc = mb, o, s
        self.c, self.sn = math.cos(math.radians(rot)), math.sin(math.radians(rot))

    def p(self, q):
        x, y, z = q[0] * self.sc, q[1] * self.sc, q[2] * self.sc
        return (self.o[0] + x * self.c - y * self.sn, self.o[1] + x * self.sn + y * self.c, self.o[2] + z)

    def v(self, d):
        return (d[0] * self.c - d[1] * self.sn, d[0] * self.sn + d[1] * self.c, d[2])

    def face(self, pts, color, hint=None, away=None):
        return self.mb.face([self.p(q) for q in pts], color, hint=self.v(hint) if hint is not None else None,
                            away=self.p(away) if away is not None else None)


def box(m, x0, x1, y0, y1, z0, z1, col, top=None, skip=("-z",)):
    """A closed box in frame m, without the faces named in skip."""
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    if "+z" not in skip:
        m.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col, away=c)
    if "-z" not in skip:
        m.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], col, away=c)
    if "+x" not in skip:
        m.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], col, away=c)
    if "-x" not in skip:
        m.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], col, away=c)
    if "+y" not in skip:
        m.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], col, away=c)
    if "-y" not in skip:
        m.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], col, away=c)


def rings_loft(m, rings, colfn, cx=0.0, cy=0.0):
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        n = len(r0)
        for i in range(n):
            j = (i + 1) % n
            zc = (r0[i][2] + r1[i][2]) / 2
            m.face([r0[i], r0[j], r1[j], r1[i]], colfn(k, i, zc), away=(cx, cy, zc))


def ring(cx, cy, z, r, n, rot=0.0, jit=0.0, rng=None, sq=1.0):
    out = []
    for i in range(n):
        a = rot + 2 * math.pi * i / n
        rr = r * (1 + (rng.uniform(-jit, jit) if rng else 0))
        out.append((cx + rr * math.cos(a), cy + rr * sq * math.sin(a), z))
    return out


def revolve_z(m, cx, cy, prof, n, colfn, rot=0.0, cap=None, bottom=None):
    rs = [ring(cx, cy, z, r, n, rot) for (z, r) in prof]
    rings_loft(m, rs, colfn, cx, cy)
    if cap:
        m.face(rs[-1], cap, hint=(0, 0, 1))
    if bottom:
        m.face(rs[0], bottom, hint=(0, 0, -1))


def beam3(m, p0, p1, w, col):
    """A thin square beam from p0 to p1 (ropes, poles leaning)."""
    d = (p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2])
    l = math.sqrt(d[0] ** 2 + d[1] ** 2 + d[2] ** 2) or 1e-6
    ax = (1, 0, 0) if abs(d[2]) / l > 0.7 else (0, 0, 1)
    u = (d[1] * ax[2] - d[2] * ax[1], d[2] * ax[0] - d[0] * ax[2], d[0] * ax[1] - d[1] * ax[0])
    ul = math.sqrt(sum(c * c for c in u))
    u = tuple(c / ul * w for c in u)
    v = (d[1] * u[2] - d[2] * u[1], d[2] * u[0] - d[0] * u[2], d[0] * u[1] - d[1] * u[0])
    v = tuple(c / l for c in v)
    c0 = [(p0[0] + a * u[0] + b * v[0], p0[1] + a * u[1] + b * v[1], p0[2] + a * u[2] + b * v[2]) for a, b in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
    c1 = [(p1[0] + a * u[0] + b * v[0], p1[1] + a * u[1] + b * v[1], p1[2] + a * u[2] + b * v[2]) for a, b in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
    mid = ((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2, (p0[2] + p1[2]) / 2)
    for i in range(4):
        j = (i + 1) % 4
        m.face([c0[i], c0[j], c1[j], c1[i]], col, away=mid)


# ---------------------------------------------------------------- fairy chimneys
def strata(rng):
    off = rng.uniform(0, 6)

    def col(k, i, z):
        n = rng.random()
        return rock_col(z + off, n)
    return col


def hat(m, cx, cy, z, r, n, rng):
    """The basalt cap a fairy chimney wears."""
    h = r * rng.uniform(0.55, 0.8)
    prof = [(z - 0.25, r * 0.55), (z, r * 1.32), (z + h * 0.35, r * 1.4), (z + h * 0.8, r * 0.95), (z + h, r * 0.42), (z + h * 1.28, r * 0.08)]
    rs = [ring(cx, cy, a, b, n, rng.uniform(0, 1) * 0.0, 0.05, rng) for (a, b) in prof]
    rings_loft(m, rs, lambda k, i, zc: HAT[(k + i) % 3], cx, cy)


def windows_on(m_dark, m_glow, rings, rng, cx, cy, count, zmin, zmax):
    """Little cave windows: an inset quad 4 cm proud of a ring face."""
    faces = []
    for k in range(len(rings) - 1):
        for i in range(len(rings[k])):
            z = (rings[k][i][2] + rings[k + 1][i][2]) / 2
            if zmin <= z <= zmax:
                faces.append((k, i))
    rng.shuffle(faces)
    for (k, i) in faces[:count]:
        n = len(rings[k])
        j = (i + 1) % n
        a, b, c, d = rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]
        mx, my, mz = [(a[q] + b[q] + c[q] + d[q]) / 4 for q in range(3)]
        out = (mx - cx, my - cy)
        l = math.hypot(*out) or 1
        ox, oy = out[0] / l * 0.05, out[1] / l * 0.05
        sx = min(0.42, 0.9 / max(0.1, math.hypot(a[0] - b[0], a[1] - b[1])))
        sz = min(0.42, 1.0 / max(0.1, abs(d[2] - a[2])))
        q = []
        for (u, v) in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            ex, ey = (b[0] - a[0]) / 2, (b[1] - a[1]) / 2
            q.append((mx + ox + u * ex * sx, my + oy + u * ey * sx, mz + v * (d[2] - a[2]) / 2 * sz))
        if rng.random() < 0.45:
            m_glow.face(q, LAMP if rng.random() < 0.3 else WINDOW, hint=(out[0], out[1], 0))
        else:
            m_dark.face(q, DARK, hint=(out[0], out[1], 0))


def chimney(m, cx, cy, z0, R, H, seed, m_dark=None, m_glow=None, n=None):
    """Kind A: a slender cone with its cap."""
    rng = random.Random(seed)
    n = n or rng.choice((8, 9, 10))
    prof = [(z0, R), (z0 + H * 0.12, R * 0.9), (z0 + H * 0.3, R * 0.72), (z0 + H * 0.55, R * 0.56), (z0 + H * 0.8, R * 0.44), (z0 + H, R * 0.34)]
    rs = [ring(cx, cy, a, b, n, 0.0, 0.07, rng) for (a, b) in prof]
    rings_loft(m, rs, strata(rng), cx, cy)
    hat(m, cx, cy, z0 + H, R * 0.34 * 1.15, n, rng)
    if m_dark is not None:
        windows_on(m_dark, m_glow, rs, rng, cx, cy, 2, z0 + 4, z0 + H * 0.7)


def chimney_b(m, cx, cy, z0, R, H, seed):
    """Kind B: a fat drum with three spires of different heights (the 'three graces')."""
    rng = random.Random(seed)
    n = 10
    drum = [(z0, R), (z0 + 3, R * 0.95), (z0 + H * 0.28, R * 0.82), (z0 + H * 0.38, R * 0.58)]
    rs = [ring(cx, cy, a, b, n, 0.0, 0.05, rng) for (a, b) in drum]
    rings_loft(m, rs, strata(rng), cx, cy)
    m.face(rs[-1], ROCK_TOP[0], hint=(0, 0, 1))
    for k in range(3):
        a = k * 2.094 + rng.uniform(-0.3, 0.3)
        sx, sy = cx + math.cos(a) * R * 0.3, cy + math.sin(a) * R * 0.3
        hh = H * (1.0 - 0.17 * k)
        r = R * 0.34
        sub = [(z0 + H * 0.25, r * 1.15), (z0 + hh * 0.55, r * 0.92), (z0 + hh * 0.82, r * 0.68), (z0 + hh, r * 0.5)]
        srs = [ring(sx, sy, p, q, 8, 0.15 * k, 0.05, rng) for (p, q) in sub]
        rings_loft(m, srs, strata(rng), sx, sy)
        hat(m, sx, sy, z0 + hh, r * 0.6, 8, rng)


def chimney_c(m, cx, cy, z0, seed, dirv, m_dark, m_glow, m_gold):
    """Kind C: the gold chimney. A fat cone with a niche big enough to nose a car into, its gold on the niche's floor, opening along dirv."""
    rng = random.Random(seed)
    R = NICHE_R
    n = 14
    rot = math.atan2(dirv[1], dirv[0])
    z1 = z0 + 5.0                                   # niche ceiling
    profile = [(z0, R), (z1, R * 0.97), (z1 + 3.2, R * 0.74), (z1 + 8, R * 0.56), (z1 + 14, R * 0.42), (z1 + 19, R * 0.34)]
    rs = [ring(cx, cy, a, b, n, rot, 0.0 if k < 2 else 0.04, rng) for k, (a, b) in enumerate(profile)]
    col = strata(rng)
    # the ring's vertices nearest +dirv are 0, +-1, +-2: the niche takes the sectors between -2 and +2
    gap = {n - 2, n - 1, 0, 1}
    for i in range(n):
        if i in gap:
            continue
        j = (i + 1) % n
        m.face([rs[0][i], rs[0][j], rs[1][j], rs[1][i]], col(0, i, (z0 + z1) / 2), away=(cx, cy, (z0 + z1) / 2))
    rings_loft(m, rs[1:], lambda k, i, zc: col(k, i, zc), cx, cy)
    hat(m, cx, cy, profile[-1][0], R * 0.34 * 1.15, n, rng)
    # the niche: side walls, back wall, ceiling (inside faces, seen from the bay)
    ux, uy = dirv
    vx, vy = -uy, ux
    BK, BW = 2.4, 2.8
    bL = (cx + ux * BK + vx * BW, cy + uy * BK + vy * BW)
    bR = (cx + ux * BK - vx * BW, cy + uy * BK - vy * BW)
    inner = (cx + ux * (R + 2), cy + uy * (R + 2), z0 + 2)
    gL0, gR0 = rs[0][2], rs[0][n - 2]
    gL1, gR1 = rs[1][2], rs[1][n - 2]
    wall = "b5ad98"
    m.face([gL0, (bL[0], bL[1], z0), (bL[0], bL[1], z1), gL1], wall, away=(cx, cy, z0 + 2) if False else None, hint=(-vx, -vy, 0))
    m.face([gR0, (bR[0], bR[1], z0), (bR[0], bR[1], z1), gR1], wall, hint=(vx, vy, 0))
    m.face([(bL[0], bL[1], z0), (bR[0], bR[1], z0), (bR[0], bR[1], z1), (bL[0], bL[1], z1)], "b5ad98", hint=(ux, uy, 0))
    ceil = [rs[1][2], rs[1][1], rs[1][0], rs[1][n - 1], rs[1][n - 2], (bR[0], bR[1], z1), (bL[0], bL[1], z1)]
    m.face(ceil, "9e9c94", hint=(0, 0, -1))
    _ = inner
    # a carved frame round the opening: stepped haunches under the lintel, 3 cm in from the mouth's ring
    for g, sign in ((rs[1][2], 1), (rs[1][n - 2], -1)):
        tx, ty = -vx * sign, -vy * sign
        for s, (w, dz) in enumerate(((2.0, 0.55), (1.2, 1.1), (0.55, 1.7))):
            gx, gy = g[0] - ux * (0.25 + 0.04 * s), g[1] - uy * (0.25 + 0.04 * s)
            m.face([(gx, gy, z1 - dz), (gx + tx * w, gy + ty * w, z1 - 0.01), (gx, gy, z1 - 0.01)], "d8d1be", hint=(ux, uy, 0))
    # the gold on the niche's floor, against the back wall; a lamp over it
    gx, gy = cx + ux * (BK + 0.75), cy + uy * (BK + 0.75)
    rngz = z0 + 0.42
    for k in range(5):
        a = rng.uniform(0, 6.28)
        d = rng.uniform(0.0, 1.6)
        px, py = gx + vx * d * math.cos(a), gy + vy * d * math.cos(a)
        px, py = px + ux * 0.4 * math.sin(a), py + uy * 0.4 * math.sin(a)
        r = rng.uniform(0.18, 0.34)
        revolve_z(m_gold, px, py, [(rngz, r), (rngz + r * 0.25, r), (rngz + r * 0.5, r * 0.6)], 6, lambda k_, i, z: GOLD if (i % 2) else GOLD2, rot=a, cap=GOLD)
    box(T(m_gold, (gx, gy, rngz), math.degrees(rot)), -0.6, 0.45, -0.75, 0.75, -0.1, 0.55, "8a4a22", top="e0b030", skip=("-z",))
    lx, ly = cx + ux * (BK + 0.04), cy + uy * (BK + 0.04)
    m_glow.face([(lx + vx * 0.3, ly + vy * 0.3, z0 + 3.4), (lx - vx * 0.3, ly - vy * 0.3, z0 + 3.4), (lx - vx * 0.3, ly - vy * 0.3, z0 + 4.1), (lx + vx * 0.3, ly + vy * 0.3, z0 + 4.1)], WINDOW, hint=(ux, uy, 0))
    windows_on(m_dark, m_glow, rs[2:], rng, cx, cy, 4, z0 + 8, z0 + 20)


def chimneys_all():
    """Niches, islands and the skyline. Returns the obstacles for the layout's check."""
    dark, glow, gold = A.MB(), A.MB(), A.MB()
    obstacles = []
    # the gold chimneys in their bays
    for k, b in enumerate(BAY):
        m = A.MB()
        cx, cy = b["c"]
        z0 = ground(b["b"][0], b["b"][1]) - 0.4
        chimney_c(m, cx, cy, z0, 100 + k, b["dir"], dark, glow, gold)
        built(m, "SOLID_CopsCappChimneyC_%02d" % (k + 1))
        obstacles.append(("niche", cx, cy, NICHE_R, b["dir"]))
    # the great island in the central basin: two gold chimneys back to back, the three graces between
    for k, (y, d) in enumerate(((12.5, (0, 1)), (-12.5, (0, -1)))):
        m = A.MB()
        chimney_c(m, 0, y, ground(0, y) - 0.4, 200 + k, d, dark, glow, gold)
        built(m, "SOLID_CopsCappChimneyC_%02d" % (len(BAY) + k + 1))
        obstacles.append(("niche", 0, y, NICHE_R, d))
        BAY.append({"v": "island", "b": (0, y + 8 * d[1]), "c": (0, y), "dir": d})
    m = A.MB()
    chimney_b(m, 0, 0, ground(0, 0) - 0.4, 7.5, 34, 300)
    built(m, "SOLID_CopsCappChimneyB_01")
    obstacles.append(("circle", 0, 0, 7.5, None))
    # free-standing chimneys in the valleys' wide spots
    for k, (x, y, R, _w) in enumerate(ISLANDS):
        m = A.MB()
        z0 = ground(x, y) - 0.4
        if k % 3 == 2:
            chimney_b(m, x, y, z0, R + 0.6, rnd.uniform(16, 22), 310 + k)
            built(m, "SOLID_CopsCappChimneyB_%02d" % (k + 2))
            obstacles.append(("circle", x, y, R + 0.6, None))
        else:
            chimney(m, x, y, z0, R, rnd.uniform(15, 24), 320 + k, dark, glow)
            built(m, "SOLID_CopsCappChimneyA_%02d" % (k + 1))
            obstacles.append(("circle", x, y, R, None))
    # the skyline: on the rock, all behind the wall
    sky = A.MB()
    tries, placed = 0, 0
    fgrid = FH
    while placed < 64 and tries < 4000:
        tries += 1
        x, y = rnd.uniform(-176, 176), rnd.uniform(-138, 138)
        i, j = int((x + 180) // 3), int((y + 141) // 3)
        if fgrid[i, j] < 5.5 or fw(x, y) < 5.5:
            continue
        if 92 < x < 132 and 74 < y < 96:
            continue
        z = ground(x, y) - 0.8
        R = rnd.uniform(2.2, 4.6)
        H = R * rnd.uniform(3.0, 5.0)
        if rnd.random() < 0.25:
            chimney_b(sky, x, y, z, R * 1.3, H * 1.1, 400 + placed)
        else:
            chimney(sky, x, y, z, R, H, 400 + placed, dark, glow, n=6)
        placed += 1
    INFO["skyline_chimneys"] = placed
    built(sky, "DECO_CopsCappChimneySky")
    return dark, glow, gold, obstacles


# ---------------------------------------------------------------- the tunnel
def arch_pts(hw, spring, crown, n=7):
    """From the left foot over the top to the right foot, in (across, z)."""
    pts = [(-hw, 0.0), (-hw, spring)]
    rise = crown - spring
    for k in range(1, n):
        a = math.pi - math.pi * k / n
        pts.append((hw * math.cos(a), spring + rise * math.sin(a)))
    pts += [(hw, spring), (hw, 0.0)]
    return pts


def portal_wall(m, plane, across, top, hw_outer, pts, col, normal, axis="x"):
    """A wall in a vertical plane with an arch cut out: strips from the arch up to z = top(a), and side panels."""
    def P(a, z):
        return (plane, across + a, z) if axis == "x" else (across + a, plane, z)
    for k in range(1, len(pts) - 2):
        a0, z0 = pts[k]
        a1, z1 = pts[k + 1]
        if abs(a1 - a0) < 1e-6:
            continue
        m.face([P(a0, z0), P(a1, z1), P(a1, top(a1)), P(a0, top(a0))], col, hint=normal)
    aL, aR = pts[0][0], pts[-1][0]
    if abs(aL + hw_outer) > 1e-6:
        steps = [(-hw_outer, aL)]
        for (u, w) in steps:
            m.face([P(u, 0 - 0.5), P(w, 0 - 0.5), P(w, top(w)), P(u, top(u))], col, hint=normal)
        steps = [(aR, hw_outer)]
        for (u, w) in steps:
            m.face([P(u, 0 - 0.5), P(w, 0 - 0.5), P(w, top(w)), P(u, top(u))], col, hint=normal)


def tunnel(glow):
    m, floor = A.MB(), A.MB()
    TOP = 10.0
    OUT = 8.0
    tube = arch_pts(THW + 0.05, 2.5, 3.75)
    mouth = arch_pts(THF + 0.05, 2.4, 6.2)
    assert len(tube) == len(mouth)

    def sect(pts, x):
        return [(x, TY + a, z) for (a, z) in pts]

    stone = ["b5ad98", "b5ad98", "9e9c94"]
    # (inside) the throats and the tube: inside faces, the middle of the tunnel as the side to face
    stations = [(TX0 - 0.1, mouth)]
    for t in (0.33, 0.66):
        x = TX0 - 0.1 + t * (TF0 - TX0 + 0.1)
        stations.append((x, [(a0 + t * (a1 - a0), z0 + t * (z1 - z0)) for (a0, z0), (a1, z1) in zip(mouth, tube)]))
    stations.append((TF0, tube))
    k = TF0 + 5
    while k < TF1:
        stations.append((k, tube))
        k += 5
    stations.append((TF1, tube))
    for t in (0.33, 0.66):
        x = TF1 + t * (TX1 + 0.1 - TF1)
        stations.append((x, [(a1 + t * (a0 - a1), z1 + t * (z0 - z1)) for (a0, z0), (a1, z1) in zip(mouth, tube)]))
    stations.append((TX1 + 0.1, mouth))
    for s in range(len(stations) - 1):
        xa, pa = stations[s]
        xb, pb = stations[s + 1]
        ra, rb = sect(pa, xa), sect(pb, xb)
        for i in range(len(ra) - 1):
            mx = (xa + xb) / 2
            mz = (ra[i][2] + ra[i + 1][2]) / 2
            col = stone[(s + i) % 3] if (s + i) % 5 else "8a8270"
            m.face([ra[i], ra[i + 1], rb[i + 1], rb[i]], col, away=(mx, TY + (ra[i][1] + rb[i][1] - 2 * TY) * 3, 0) if False else None,
                   hint=(0, -(ra[i][1] + ra[i + 1][1] - 2 * TY) or 0.0001, -(mz - 1.2)))
    # the portals: their fronts, sides, tops and backs (rock-coloured blocks the terrain runs into)
    for side, plane, x_back in ((-1, TX0 - 0.1, 76.0), (1, TX1 + 0.1, 89.0)):
        top = lambda a: TOP - 1.2 * (abs(a) / OUT) ** 2
        portal_wall(m, plane, TY, top, OUT, mouth, "d9c79e", (side, 0, 0))
        x0, x1 = min(plane, x_back), max(plane, x_back)
        m.face([(plane, TY - OUT, -0.5), (x_back, TY - OUT, -0.5), (x_back, TY - OUT, top(OUT) - 0.4), (plane, TY - OUT, top(OUT))], "d8d1be", hint=(0, -1, 0))
        m.face([(plane, TY + OUT, -0.5), (x_back, TY + OUT, -0.5), (x_back, TY + OUT, top(OUT) - 0.4), (plane, TY + OUT, top(OUT))], "d8d1be", hint=(0, 1, 0))
        # the top, in strips across, sinking towards the back
        cuts = [-OUT, -OUT * 0.6, -OUT * 0.2, OUT * 0.2, OUT * 0.6, OUT]
        for a, b in zip(cuts[:-1], cuts[1:]):
            m.face([(plane, TY + a, top(a)), (plane, TY + b, top(b)), (x_back, TY + b, top(b) - 0.4), (x_back, TY + a, top(a) - 0.4)], "b5ad98", hint=(0, 0, 1))
        m.face([(x_back, TY - OUT, -0.5), (x_back, TY + OUT, -0.5), (x_back, TY + OUT, top(OUT) - 0.4), (x_back, TY, TOP - 0.4), (x_back, TY - OUT, top(OUT) - 0.4)], "9e9c94", hint=(-side, 0, 0))
        _ = (x0, x1)
        # a frame round the mouth: voussoir blocks 25 cm proud, a keystone, and the warning band telling it is one car wide
        fr = T(m)
        pts = mouth
        for i in range(1, len(pts) - 2):
            a0, z0 = pts[i]
            a1, z1 = pts[i + 1]
            pad = 0.55
            def off(a, z):
                c = max(0.01, math.hypot(a, z - 2.4))
                return (a + a / c * pad, z + (z - 2.4) / c * pad)
            oa0, oz0 = off(a0, z0)
            oa1, oz1 = off(a1, z1)
            px = plane + side * 0.25
            q = [(px, TY + a0, z0), (px, TY + a1, z1), (px, TY + oa1, oz1), (px, TY + oa0, oz0)]
            fr.face(q, "8c7f6b" if i % 2 else "c46a45", hint=(side, 0, 0))
            # its inner and outer edges back to the wall
            fr.face([(plane, TY + oa0, oz0), (plane, TY + oa1, oz1), (px, TY + oa1, oz1), (px, TY + oa0, oz0)], "5c452e", hint=(0, 0, 1))
        # red and yellow boards each side: the shortcut's sign
        for s in (-1, 1):
            a = s * (THF + 1.15)
            box(T(m, (plane + side * 0.13, TY + a, 0)), -0.14, 0.14, -0.14, 0.14, -0.4, 2.7, "5e3419", top=WOOD_D)
            box(T(m, (plane + side * 0.3, TY + a, 0)), -0.05, 0.05, -0.65, 0.65, 1.7, 2.45, "e8c547", top="e8c547", skip=())
            for b in (-0.33, 0.33):
                m.face([(plane + side * 0.36, TY + a + b - 0.14, 1.78), (plane + side * 0.36, TY + a + b + 0.14, 1.78),
                        (plane + side * 0.36, TY + a + b + 0.14, 2.37), (plane + side * 0.36, TY + a + b - 0.14, 2.37)], "cc1f1a", hint=(side, 0, 0))
    # lamps along the crown: little lit panes just under the roof
    z = 3.68
    x = TF0 + 2.5
    n = 0
    while x < TF1:
        glow.face([(x - 0.5, TY - 0.2, z), (x + 0.5, TY - 0.2, z), (x + 0.5, TY + 0.2, z), (x - 0.5, TY + 0.2, z)], LAMP, hint=(0, 0, -1))
        if n % 2 == 0:
            A.mk("MK_LIGHT_TUNNEL_%d" % (n // 2 + 1), (x, TY, 3.2))
        x += 5
        n += 1
    built(m, "SOLID_CopsCappTunnel")
    # the floor: whole rectangles filling the terrain's holes, and the strip between them
    for (x0, x1) in ((63, 75), (90, 102)):
        floor.face([(x0, -30, 0), (x1, -30, 0), (x1, -18, 0), (x0, -18, 0)], "8c7f6b", hint=(0, 0, 1))
    floor.face([(75, TY - 3, 0), (90, TY - 3, 0), (90, TY + 3, 0), (75, TY + 3, 0)], "5c452e", hint=(0, 0, 1))
    built(floor, "ROAD_CopsCappTunnelFloor")


# ---------------------------------------------------------------- the cave church
def church(glow):
    m, nave, floor = A.MB(), A.MB(), A.MB()
    F_Y = 77.9        # the facade's front
    IN_Y = 81.6       # the inner face of the wall the door goes through
    TOP = 14.0
    X0, X1 = 98.6, 125.4
    Y1 = 106.4
    SPRING, CROWN = 8.0, 11.0
    door = arch_pts(6.05, 3.0, 9.0, n=9)
    # the facade block (collides: its front is the wall)
    portal_wall(m, F_Y, CX, lambda a: TOP - 0.8 * (abs(a) / 16) ** 2, 16.0, door, "d9c79e", (0, -1, 0), axis="y")
    # its sides and top
    for s in (-1, 1):
        x = CX + s * 16
        m.face([(x, F_Y, -0.5), (x, 92, -0.5), (x, 92, TOP - 0.8), (x, F_Y, TOP - 0.8)], "d8d1be", hint=(s, 0, 0))
    cuts = [-16, -9, -3, 3, 9, 16]
    for a, b in zip(cuts[:-1], cuts[1:]):
        za, zb = TOP - 0.8 * (abs(a) / 16) ** 2, TOP - 0.8 * (abs(b) / 16) ** 2
        m.face([(CX + a, F_Y, za), (CX + b, F_Y, zb), (CX + b, 92, zb), (CX + a, 92, za)], "b5ad98", hint=(0, 0, 1))
    # the door's passage through the wall
    for i in range(len(door) - 1):
        a0, z0 = door[i]
        a1, z1 = door[i + 1]
        mz = (z0 + z1) / 2
        m.face([(CX + a0, F_Y, z0), (CX + a1, F_Y, z1), (CX + a1, IN_Y, z1), (CX + a0, IN_Y, z0)], "b5ad98" if i % 2 else "b5ad98",
               hint=(-(a0 + a1) or 0.0001, 0, -(mz - 2)))
    # rock-cut columns and a pediment either side of the door, a horseshoe of voussoirs, a row of blind arcades above
    fr = T(m)
    for s in (-1, 1):
        for a in (7.6, 10.8, 14.0):
            xc = CX + s * a
            box(fr, xc - 0.55, xc + 0.55, F_Y - 0.5, F_Y - 0.02, 0.8, 9.2, "d8d1be", top="b5ad98", skip=("-z", "+y", "+z"))
            box(fr, xc - 0.8, xc + 0.8, F_Y - 0.72, F_Y - 0.02, 9.2, 9.8, "ebddbe", top="d8d1be", skip=("+y", "+z"))
            box(fr, xc - 0.8, xc + 0.8, F_Y - 0.72, F_Y - 0.02, -0.3, 0.8, "b5ad98", top="b5ad98", skip=("-z", "+y"))
    box(fr, CX - 15.7, CX + 15.7, F_Y - 0.9, F_Y - 0.02, 9.8, 10.5, "ebddbe", top="d8d1be", skip=("+y",))
    for i in range(1, len(door) - 2):
        a0, z0 = door[i]
        a1, z1 = door[i + 1]
        c0 = math.hypot(a0, z0 - 3.0) or 1
        c1 = math.hypot(a1, z1 - 3.0) or 1
        p = 0.7
        oa0, oz0 = a0 + a0 / c0 * p, z0 + (z0 - 3.0) / c0 * p
        oa1, oz1 = a1 + a1 / c1 * p, z1 + (z1 - 3.0) / c1 * p
        y = F_Y - 0.14
        fr.face([(CX + a0, y, z0), (CX + a1, y, z1), (CX + oa1, y, oz1), (CX + oa0, y, oz0)], "c46a45" if i % 2 else "ebddbe", hint=(0, -1, 0))
        fr.face([(CX + oa0, F_Y, oz0), (CX + oa1, F_Y, oz1), (CX + oa1, y, oz1), (CX + oa0, y, oz0)], "9c4f32", hint=(0, 0, 1) if i >= 0 else None)
    # the blind arcade over the cornice: dark pointed niches; a plain cross in the middle one
    for k in range(-3, 4):
        xc = CX + k * 3.9
        y = F_Y - 0.03
        pts = [(xc - 1.2, y, 10.9), (xc + 1.2, y, 10.9), (xc + 1.2, y, 12.2), (xc, y, 13.2), (xc - 1.2, y, 12.2)]
        fr.face(pts, "3a2e22" if k else "5a4332", hint=(0, -1, 0))
    y = F_Y - 0.06
    for q in ([(CX - 0.17, y, 11.05), (CX + 0.17, y, 11.05), (CX + 0.17, y, 12.95), (CX - 0.17, y, 12.95)],
              [(CX - 0.7, y, 12.0), (CX - 0.17, y, 12.0), (CX - 0.17, y, 12.34), (CX - 0.7, y, 12.34)],
              [(CX + 0.17, y, 12.0), (CX + 0.7, y, 12.0), (CX + 0.7, y, 12.34), (CX + 0.17, y, 12.34)]):
        fr.face(q, "e8c547", hint=(0, -1, 0))
    built(m, "SOLID_CopsCappChurchFacade")

    # ---- the nave: a barrel vault across X (inside faces), frescoes, an apse behind the wall the cars stop at
    def vault(a):
        h = (X1 - X0) / 2
        return SPRING + (CROWN - SPRING) * math.sqrt(max(0.0, 1 - (a / h) ** 2))

    cuts = [X0 + (X1 - X0) * i / 12 for i in range(13)]
    ys = [IN_Y + (Y1 - IN_Y) * i / 6 for i in range(7)]
    for i in range(len(cuts) - 1):
        for j in range(len(ys) - 1):
            za, zb = vault(cuts[i] - CX), vault(cuts[i + 1] - CX)
            col = "1f47b8" if (i in (5, 6) and j in (2, 3)) else ("3d5485" if (i + j) % 3 == 0 else ("4c73b2" if (i + j) % 3 == 1 else "2f4468"))
            nave.face([(cuts[i], ys[j], za), (cuts[i + 1], ys[j], zb), (cuts[i + 1], ys[j + 1], zb), (cuts[i], ys[j + 1], za)], col, hint=(0, 0, -1))
    for x, n in ((X0, 1), (X1, -1)):
        for j in range(len(ys) - 1):
            nave.face([(x, ys[j], -0.2), (x, ys[j + 1], -0.2), (x, ys[j + 1], SPRING), (x, ys[j], SPRING)], "d8d1be", hint=(n, 0, 0))
    # the inner door wall and the back wall, with the apse's opening
    portal_wall(nave, IN_Y, CX, lambda a: vault(a), (X1 - X0) / 2, door, "d8d1be", (0, 1, 0), axis="y")
    APSE_R = 7.0
    apse = arch_pts(APSE_R, 5.5, 9.4, n=9)
    portal_wall(nave, Y1, CX, lambda a: vault(a), (X1 - X0) / 2, apse, "d8d1be", (0, -1, 0), axis="y")
    # the apse: a half-round wall and a half dome, gold above
    n = 10
    prev = None
    for k in range(n + 1):
        a = math.pi * k / n
        px, py = CX + APSE_R * math.cos(a), Y1 + APSE_R * 0.9 * math.sin(a)
        if prev is not None:
            nave.face([(prev[0], prev[1], -0.2), (px, py, -0.2), (px, py, 5.6), (prev[0], prev[1], 5.6)], "1f47b8" if k % 2 else "3d5485", hint=(CX - px, Y1 - py, 0))
            for r0, r1, z0, z1, col in ((1.0, 0.72, 5.6, 8.2, "e8c547"), (0.72, 0.28, 8.2, 9.4, "d9b226")):
                q0 = (CX + (prev[0] - CX) * r0, Y1 + (prev[1] - Y1) * r0, z0)
                q1 = (CX + (px - CX) * r0, Y1 + (py - Y1) * r0, z0)
                q2 = (CX + (px - CX) * r1, Y1 + (py - Y1) * r1, z1)
                q3 = (CX + (prev[0] - CX) * r1, Y1 + (prev[1] - Y1) * r1, z1)
                nave.face([q0, q1, q2, q3], col, hint=(CX - px, Y1 - py, -1))
        prev = (px, py)
    # the half dome's top lid
    lid = [(CX + APSE_R * 0.28 * math.cos(math.pi * k / n), Y1 + APSE_R * 0.9 * 0.28 * math.sin(math.pi * k / n), 9.4) for k in range(n + 1)]
    nave.face(lid, "d9ad33", hint=(0, 0, -1))
    # frescoes on the side walls: panels of saints in a row (haloes in gold), bands of red and ochre, all 4 cm off the wall
    for x, n_ in ((X0, 1), (X1, -1)):
        px = x + n_ * 0.04
        nave.face([(px, IN_Y + 1.5, 1.2), (px, Y1 - 1.5, 1.2), (px, Y1 - 1.5, 1.5), (px, IN_Y + 1.5, 1.5)], "9e2e24", hint=(n_, 0, 0))
        nave.face([(px, IN_Y + 1.5, 6.4), (px, Y1 - 1.5, 6.4), (px, Y1 - 1.5, 6.7), (px, IN_Y + 1.5, 6.7)], "9e2e24", hint=(n_, 0, 0))
        for k in range(7):
            yc = IN_Y + 3.2 + k * ((Y1 - IN_Y - 6.4) / 6)
            nave.face([(px, yc - 1.2, 1.7), (px, yc + 1.2, 1.7), (px, yc + 1.2, 6.2), (px, yc - 1.2, 6.2)], "d9c79e" if k % 2 else "c46a45", hint=(n_, 0, 0))
            pp = x + n_ * 0.07
            nave.face([(pp, yc - 0.5, 1.9), (pp, yc + 0.5, 1.9), (pp, yc + 0.35, 4.5), (pp, yc - 0.35, 4.5)], CLOTH[k % 8] if k % 2 else "2f4468", hint=(n_, 0, 0))
            halo = [(pp, yc + 0.62 * math.cos(t * 0.785), 5.15 + 0.62 * math.sin(t * 0.785)) for t in range(8)]
            nave.face(halo, "e8c547", hint=(n_, 0, 0))
            ph = x + n_ * 0.1
            face_ = [(ph, yc + 0.32 * math.cos(t * 0.785), 5.1 + 0.36 * math.sin(t * 0.785)) for t in range(8)]
            nave.face(face_, "fadbbd", hint=(n_, 0, 0))
    # the altar and its candles in the apse
    at = T(nave, (CX, Y1 + 3.6, 0))
    box(at, -2.4, 2.4, -0.9, 0.9, -0.2, 1.3, "ebddbe", top="f0e6d0", skip=("-z",))
    built(nave, "DECO_CopsCappChurchNave")
    for k in range(9):
        a = -2.0 + k * 0.5
        y = Y1 + 3.6 + 0.35 * math.sin(k * 2.0)
        h = 0.4 + 0.25 * ((k * 7) % 3)
        cand = T(glow, (CX + a, y, 1.3))
        cand.face([(-0.05, -0.05, 0.01), (0.05, -0.05, 0.01), (0.05, -0.05, h), (-0.05, -0.05, h)], WINDOW, hint=(0, -1, 0))
        cand.face([(-0.05, 0.05, 0.01), (0.05, 0.05, 0.01), (0.05, 0.05, h), (-0.05, 0.05, h)], WINDOW, hint=(0, 1, 0))
        cand.face([(-0.05, -0.05, 0.01), (-0.05, 0.05, 0.01), (-0.05, 0.05, h), (-0.05, -0.05, h)], WINDOW, hint=(-1, 0, 0))
        cand.face([(0.05, -0.05, 0.01), (0.05, 0.05, 0.01), (0.05, 0.05, h), (0.05, -0.05, h)], WINDOW, hint=(1, 0, 0))
    A.mk("MK_LIGHT_CHURCH_1", (CX, Y1 + 3.4, 3.2))
    A.mk("MK_LIGHT_CHURCH_2", (CX, 92.0, 7.2))
    A.mk("MK_LIGHT_CHURCH_3", (CX, 79.5, 7.2))
    # pillars (they stand in the side aisles, the middle stays open for the robbers' starts and the way out)
    pil = A.MB()
    for (x, y) in ((102, 88), (122, 88), (102, 98), (122, 98)):
        revolve_z(pil, x, y, [(-0.2, 1.2), (0.7, 1.2), (0.9, 0.85), (6.3, 0.75), (7.0, 1.2), (7.4, 1.25)], 8, lambda k, i, z: "d8d1be" if k % 3 else "b5ad98")
        # a capital into the vault
        revolve_z(pil, x, y, [(7.4, 0.8), (vault(x - CX) + 0.3, 0.8)], 8, lambda k, i, z: "b5ad98")
    built(pil, "SOLID_CopsCappChurchPillars")
    # the floor: under the door, the nave, the bits beside the door
    floor.face([(102, 75, 0), (123, 75, 0), (123, 84, 0), (102, 84, 0)], "8a8270", hint=(0, 0, 1))
    floor.face([(X0, 84, 0), (X1, 84, 0), (X1, Y1 + 6.5, 0), (X0, Y1 + 6.5, 0)], "9e9c94", hint=(0, 0, 1))
    floor.face([(X0, IN_Y, 0), (102, IN_Y, 0), (102, 84, 0), (X0, 84, 0)], "9e9c94", hint=(0, 0, 1))
    floor.face([(123, IN_Y, 0), (X1, IN_Y, 0), (X1, 84, 0), (123, 84, 0)], "9e9c94", hint=(0, 0, 1))
    built(floor, "ROAD_CopsCappChurchFloor")


# ---------------------------------------------------------------- cave houses
def cave_house(m_, glow, o, rot, w, floors, seed, smoke=None, dovecote=False):
    """A rock front with arched doors and lit windows, balconies and ladders. Local: x along the front, -y out towards the valley, front plane y = 0."""
    rng = random.Random(seed)
    m = T(m_, o, rot)
    g = T(glow, o, rot)
    FH_ = 3.2
    H = floors * FH_ + 1.5
    n = 6
    xs = [-w / 2 + w * i / n for i in range(n + 1)]
    tops = [H + rng.uniform(-0.8, 1.2) for _ in xs]
    tops[0] *= 0.7
    tops[-1] *= 0.7
    for i in range(n):
        m.face([(xs[i], 0, -0.4), (xs[i + 1], 0, -0.4), (xs[i + 1], 0, tops[i + 1]), (xs[i], 0, tops[i])], ROCK_LOW[i % 3] if not dovecote else "eae6dc", hint=(0, -1, 0))
        m.face([(xs[i], 0, tops[i]), (xs[i + 1], 0, tops[i + 1]), (xs[i + 1], 3.0, tops[i + 1] + 1.4), (xs[i], 3.0, tops[i] + 1.4)], ROCK_MID[i % 4], hint=(0, -0.2, 1))
    for s, x in ((-1, xs[0]), (1, xs[-1])):
        ii = 0 if s < 0 else n
        m.face([(x, 0, -0.4), (x, 3.0, -0.4), (x, 3.0, tops[ii] + 1.4), (x, 0, tops[ii])], ROCK_MID[1], hint=(s, 0, 0))
    if dovecote:
        # rows of little pigeon holes and painted bands (the white front is the dovecotes' own)
        for f in range(floors * 2):
            z = 1.2 + f * 1.45
            for k in range(int(w / 1.5) - 1):
                x = -w / 2 + 1.5 + k * 1.5
                if z + 0.5 < min(tops) - 0.2:
                    m.face([(x - 0.24, -0.03, z), (x + 0.24, -0.03, z), (x + 0.24, -0.03, z + 0.4), (x, -0.03, z + 0.62), (x - 0.24, -0.03, z + 0.4)], DARK, hint=(0, -1, 0))
            m.face([(-w / 2 + 0.6, -0.02, z - 0.28), (w / 2 - 0.6, -0.02, z - 0.28), (w / 2 - 0.6, -0.02, z - 0.12), (-w / 2 + 0.6, -0.02, z - 0.12)], "c46a45", hint=(0, -1, 0))
        return
    bays = max(2, int(w / 3.2))
    for f in range(floors):
        z = 0.15 + f * FH_
        for b in range(bays):
            x = -w / 2 + (b + 0.5) * w / bays
            top_here = min(tops)
            if z + 2.3 > top_here - 0.3:
                continue
            if f == 0 and b % 2 == 0:
                # an arched door
                pts = [(x - 0.75, -0.03, 0.02), (x + 0.75, -0.03, 0.02), (x + 0.75, -0.03, 1.55), (x + 0.4, -0.03, 2.05), (x, -0.03, 2.2), (x - 0.4, -0.03, 2.05), (x - 0.75, -0.03, 1.55)]
                m.face(pts, WOOD_D, hint=(0, -1, 0))
                m.face([(x - 0.6, -0.07, 0.02), (x + 0.6, -0.07, 0.02), (x + 0.6, -0.07, 1.6), (x - 0.6, -0.07, 1.6)], WOOD, hint=(0, -1, 0))
            else:
                lit = rng.random() < 0.6
                pts = [(x - 0.5, -0.03, z + 0.9), (x + 0.5, -0.03, z + 0.9), (x + 0.5, -0.03, z + 1.9), (x, -0.03, z + 2.35), (x - 0.5, -0.03, z + 1.9)]
                if lit:
                    g.face(pts, WINDOW, hint=(0, -1, 0))
                else:
                    m.face(pts, DARK, hint=(0, -1, 0))
                m.face([(x - 0.68, -0.08, z + 0.78), (x + 0.68, -0.08, z + 0.78), (x + 0.68, -0.08, z + 0.9), (x - 0.68, -0.08, z + 0.9)], WOOD_L, hint=(0, -1, 0))
        if f > 0:
            # a wooden balcony on brackets, a rail, a hanging carpet or strings of red peppers
            bx = -w / 2 + rng.uniform(0.2, 0.4) * w
            bw = rng.uniform(2.0, 3.0)
            yo = -0.015 * f
            box(m, bx, bx + bw, -0.55 + yo, -0.02, z + 0.45, z + 0.62, WOOD, top=WOOD_L, skip=("+y",))
            for px in (bx + 0.1, bx + bw - 0.2):
                box(m, px, px + 0.1, -0.5 + yo, -0.45 + yo, z + 0.62, z + 1.5, WOOD_D, top=WOOD_D, skip=("-z", "+z"))
            box(m, bx + 0.05, bx + bw - 0.05, -0.51 + yo, -0.44 + yo, z + 1.5, z + 1.58, WOOD_L, top=WOOD_L, skip=("-z",))
            if rng.random() < 0.6:
                c = CLOTH[rng.randrange(8)]
                m.face([(bx + 0.3, -0.58 + yo, z + 1.55), (bx + 1.4, -0.58 + yo, z + 1.55), (bx + 1.4, -0.58 + yo, z - 0.4), (bx + 0.3, -0.58 + yo, z - 0.4)], c, hint=(0, -1, 0))
                m.face([(bx + 0.42, -0.6 + yo, z + 1.3), (bx + 1.28, -0.6 + yo, z + 1.3), (bx + 1.28, -0.6 + yo, z - 0.15), (bx + 0.42, -0.6 + yo, z - 0.15)], CLOTH[(rng.randrange(8))], hint=(0, -1, 0))
            else:
                for k in range(4):
                    px = bx + bw * 0.6 + k * 0.22
                    box(m, px, px + 0.09, -0.45, -0.36, z - 0.5 - k * 0.12, z + 0.45, "cc1f1a", top="cc1f1a", skip=())
            # a ladder from this floor down
            lx = bx - 0.9
            for s in (0.0, 0.5):
                box(m, lx + s, lx + s + 0.08, -0.32 + yo, -0.24 + yo, z - FH_ + 0.3 if f > 1 else -0.2, z + 0.9, WOOD_D, top=WOOD_D, skip=("-z",))
            rz = (z - FH_ + 0.7) if f > 1 else 0.3
            while rz < z + 0.8:
                box(m, lx + 0.02, lx + 0.56, -0.34 + yo, -0.22 + yo, rz, rz + 0.06, WOOD, top=WOOD, skip=())
                rz += 0.42
    if smoke:
        # a stone vent on the top, with the smoke's marker over it
        cx, cy = m.p((w * 0.15, 2.0, 0))[:2]
        h = ground(cx, cy)
        top = max(tops[3] + 1.0, h) + 1.3
        box(m, w * 0.15 - 0.4, w * 0.15 + 0.4, 1.6, 2.4, tops[3] - 0.5, top, "8a8270", top="5b5146", skip=("-z",))
        A.mk(smoke, m.p((w * 0.15, 2.0, top + 0.2)))


# Cave houses: (valley, fraction, side, width, floors)
HOUSES = [("A", 0.08, -1, 12, 3), ("A", 0.40, -1, 14, 2), ("A", 0.85, -1, 11, 3), ("B", 0.15, 1, 13, 2), ("B", 0.60, 1, 11, 3), ("C", 0.18, -1, 13, 3),
          ("C", 0.62, -1, 12, 2), ("D", 0.55, -1, 12, 3), ("D", 0.82, -1, 14, 2), ("E", 0.45, 1, 10, 2), ("E", 0.90, -1, 12, 3), ("F", 0.44, 1, 12, 2),
          ("F", 0.90, 1, 11, 3), ("G", 0.48, -1, 13, 2), ("G", 0.86, 1, 10, 3), ("H", 0.14, 1, 12, 2), ("H", 0.55, 1, 13, 3), ("I", 0.30, 1, 12, 2), ("I", 0.72, -1, 11, 3)]


def houses(glow):
    m = A.MB()
    made = 0
    for k, (v, frac, side, w, floors) in enumerate(HOUSES):
        p, d, hw = poly_pt(VALLEYS[v], frac)
        n = (-d[1] * side, d[0] * side)
        # along the normal, the first place far enough behind the wall; both ends of the front must be behind it too
        for off in np.arange(hw - 2, hw + 8, 0.5):
            cx, cy = p[0] + n[0] * off, p[1] + n[1] * off
            e1 = (cx + d[0] * w / 2, cy + d[1] * w / 2)
            e2 = (cx - d[0] * w / 2, cy - d[1] * w / 2)
            if fw(cx, cy) > 1.1 and fw(*e1) > 1.1 and fw(*e2) > 1.1:
                rot = math.degrees(math.atan2(-n[0], n[1]))
                cave_house(m, glow, (cx, cy, ground(cx, cy) if fw(cx, cy) < 0.5 else floor_at(cx, cy)), rot, w, floors, 500 + k, smoke="MK_SMOKE_%02d" % (made + 1))
                made += 1
                break
    # the dovecotes: a long white rock front behind the south of the square
    ox, oy = 5.0, -91.0 - 19 - 1.3
    cave_house(m, glow, (ox, oy, 0.0), 0.0, 20, 3, 590, dovecote=True)
    INFO["cave_houses"] = made
    built(m, "DECO_CopsCappCaveHouse")


def floor_at(x, y):
    return float(floor_height(np.array([[x]], float), np.array([[y]], float))[0, 0])


# ---------------------------------------------------------------- balloons
def balloon(m, cols, R=9.0, seed=0, stripes=12):
    """Basket at the origin's foot: the envelope above it. Local origin at the basket's floor."""
    rng = random.Random(seed)
    B0 = 5.2
    prof = [(B0, R * 0.2), (B0 + R * 0.35, R * 0.34), (B0 + R * 0.8, R * 0.72), (B0 + R * 1.25, R * 0.96), (B0 + R * 1.7, R), (B0 + R * 2.15, R * 0.86), (B0 + R * 2.5, R * 0.5), (B0 + R * 2.68, R * 0.12)]
    rs = [ring(0, 0, z, r, stripes) for (z, r) in prof]
    c0, c1 = cols
    band = 3 + (seed % 2)

    def col(k, i, z):
        if k == band:
            return c1 if i % 2 else c0
        return c0 if i % 2 else c1
    rings_loft(m, rs, col, 0, 0)
    m.face(rs[-1], c0, hint=(0, 0, 1))
    # the basket, ropes, the burner's frame
    box(T(m), -0.75, 0.75, -0.75, 0.75, 0.0, 1.1, "8a6a2e", top="6b4a2e", skip=())
    box(T(m), -0.82, 0.82, -0.82, 0.82, 1.0, 1.16, "b07a45", top="c48d55", skip=())
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        beam3(m, (sx * 0.7, sy * 0.7, 1.16), (sx * R * 0.14, sy * R * 0.14, B0 + 0.1), 0.03, "2a2a2a")
    box(T(m), -0.2, 0.2, -0.2, 0.2, 2.5, 2.9, "5a5f66", top="2a2a2e", skip=())
    _ = rng


def balloon_flame(m):
    """A burner's flame as its own small object (the flicker scales it): origin at its foot."""
    revolve_z(m, 0, 0, [(0.0, 0.14), (0.4, 0.34), (1.1, 0.24), (1.9, 0.02)], 6, lambda k, i, z: "ff591a" if k == 0 else WINDOW, bottom="ff591a")


# Sailing balloons: x, y, height. All well inside the far dome. Some over the valleys, more towards the sunrise.
FREE_BALLOONS = [(-60, 40, 58), (40, 60, 74), (150, 90, 66), (220, 20, 96), (190, 170, 120), (90, -120, 84), (-70, -130, 92), (-200, 40, 70), (20, -30, 110),
                 (260, 120, 76), (130, 230, 140), (-130, 150, 104)]


def balloons():
    for k, (x, y, z) in enumerate(FREE_BALLOONS):
        m = A.MB()
        balloon(m, BALLOONS[k % len(BALLOONS)], R=rnd.uniform(8.2, 10.5), seed=k)
        built(m, "DECO_CopsCappBalloon_%02d" % (k + 1), loc=(x, y, z))
        f = A.MB()
        balloon_flame(f)
        built(f, "DECO_CopsCappFlame_%02d" % (k + 1), loc=(x, y, z + 2.91))
    # the tethered one on the balloon field: its basket a small obstacle, its ropes to stakes
    tx, ty = -128.0, 94.0
    m = A.MB()
    balloon(m, ("d62828", "fad940"), R=8.5, seed=90)
    built(m, "DECO_CopsCappBalloonTether", loc=(tx, ty, 0.22))
    f = A.MB()
    balloon_flame(f)
    built(f, "DECO_CopsCappFlameTether", loc=(tx, ty, 0.22 + 2.91))
    solid = A.MB()
    box(T(solid), tx - 0.95, tx + 0.95, ty - 0.95, ty + 0.95, -0.2, 2.6, "8c8c8c", skip=())
    built(solid, "COL_CopsCappBasket")
    d = A.MB()
    for sx, sy in ((7, 2), (-2, 7), (-7, -3), (2, -7)):
        box(T(d), tx + sx - 0.12, tx + sx + 0.12, ty + sy - 0.12, ty + sy + 0.12, -0.1, 0.8, WOOD_D, top=WOOD)
        beam3(d, (tx + sx, ty + sy, 0.75), (tx + sx * 0.3, ty + sy * 0.3, 6.5), 0.03, "2a2a2a")
    built(d, "DECO_CopsCappBalloonRopes")
    return (tx, ty, 2.0)


# ---------------------------------------------------------------- places
def police_post(glow):
    m = A.MB()
    t = T(m)
    X0, X1, Y0, Y1 = -134.0, -108.0, -115.5, -100.4
    box(t, X0, X1, Y0, Y1, -0.3, 6.6, "d9d9d3", top="8e8d86", skip=("-z", "+z"))
    box(t, X0 - 0.3, X1 + 0.3, Y1 - 0.14, Y1 - 0.02, 3.1, 3.7, "264cb2", top="264cb2", skip=("-z", "+y"))
    box(t, X0 - 0.5, X1 + 0.5, Y0 - 0.5, Y1 + 0.02, 6.6, 7.0, "e6e6ea", top="b6bdc4", skip=())
    # doors and windows on the front (y = Y1 faces +y, the plaza)
    for x in (-130.0, -126.0, -116.0, -112.0):
        for z in (1.0, 4.2):
            glow.face([(x - 0.8, Y1 + 0.03, z), (x + 0.8, Y1 + 0.03, z), (x + 0.8, Y1 + 0.03, z + 1.5), (x - 0.8, Y1 + 0.03, z + 1.5)], WINDOW if (int(x) + int(z)) % 3 else LAMP, hint=(0, 1, 0))
    m.face([(-123.5, Y1 + 0.03, 0.02), (-118.5, Y1 + 0.03, 0.02), (-118.5, Y1 + 0.03, 2.8), (-123.5, Y1 + 0.03, 2.8)], "172438", hint=(0, 1, 0))
    box(t, -124.5, -117.5, Y1 + 0.02, Y1 + 0.34, 4.0, 5.3, "f2f2f7", top="e6e6e6", skip=("-y",))
    m.face([(-124.2, Y1 + 0.36, 4.2), (-117.8, Y1 + 0.36, 4.2), (-117.8, Y1 + 0.36, 5.1), (-124.2, Y1 + 0.36, 5.1)], "264cb2", hint=(0, 1, 0))
    # flag pole and a red flag; a radio mast
    box(t, -136.2, -136.0, -101.5, -101.3, -0.2, 11.0, "c9cdd2", top="c9cdd2")
    m.face([(-136.0, -101.4, 8.8), (-133.2, -101.4, 8.8), (-133.2, -101.4, 10.8), (-136.0, -101.4, 10.8)], "cc1f1a", hint=(0, 1, 0))
    m.face([(-136.0, -101.41, 8.8), (-133.2, -101.41, 8.8), (-133.2, -101.41, 10.8), (-136.0, -101.41, 10.8)], "cc1f1a", hint=(0, -1, 0))
    built(m, "DECO_CopsCappPolicePost")
    # the beacon on the roof turns
    b = A.MB()
    box(T(b), -0.55, 0.55, -0.2, 0.2, 0.0, 0.35, "264cb2", top="4d99ff", skip=())
    built(b, "DECO_CopsCappBeacon", loc=(-121.0, -104.0, 7.02))
    A.mk("MK_LIGHT_BEACON", (-121.0, -102.5, 7.6))


def caravanserai(glow):
    """A Seljuk gate on the south wall of the SE plaza: the pointed portal is only a front, its door shut."""
    m = A.MB()
    t = T(m)
    X0, X1, Yf = 97.0, 125.0, -105.2
    cx = (X0 + X1) / 2
    box(t, X0, X1, Yf - 14, Yf, -0.3, 8.0, "b5ad98", top="9e9c94", skip=("-z",))
    # crenels along the front's top
    x = X0 + 0.8
    while x < X1 - 1:
        box(t, x, x + 1.1, Yf - 0.9, Yf + 0.02, 8.0, 9.2, "b5ad98", top="9e9c94", skip=("-z",))
        x += 2.2
    box(t, cx - 6.5, cx + 6.5, Yf - 2, Yf + 0.5, -0.3, 13.5, "d8d1be", top="b5ad98", skip=("-z",))
    y = Yf + 0.53
    # the pointed recess and its bands
    m.face([(cx - 4, y, 0.02), (cx + 4, y, 0.02), (cx + 4, y, 7.0), (cx, y, 11.4), (cx - 4, y, 7.0)], "8c7f6b", hint=(0, 1, 0))
    y2 = y + 0.03
    m.face([(cx - 3, y2, 0.02), (cx + 3, y2, 0.02), (cx + 3, y2, 6.2), (cx, y2, 9.4), (cx - 3, y2, 6.2)], "45331f", hint=(0, 1, 0))
    y3 = y2 + 0.03
    m.face([(cx - 2.2, y3, 0.02), (cx + 2.2, y3, 0.02), (cx + 2.2, y3, 4.6), (cx - 2.2, y3, 4.6)], WOOD, hint=(0, 1, 0))
    for k in range(6):
        px = cx - 5.4 + k * 2.16
        m.face([(px - 0.8, y, 11.9), (px + 0.8, y, 11.9), (px + 0.8, y, 13.0), (px - 0.8, y, 13.0)], "4aa58e" if k % 2 else "3380bf", hint=(0, 1, 0))
    for s in (-1, 1):
        px = cx + s * 5.3
        box(t, px - 0.45, px + 0.45, Yf + 0.5, Yf + 0.9, -0.3, 11.5, "b5ad98", top="ebddbe", skip=("-z", "-y"))
    for k, x in enumerate((X0 + 3, X0 + 7, X1 - 7, X1 - 3)):
        glow.face([(x - 0.6, Yf + 0.03, 3.4), (x + 0.6, Yf + 0.03, 3.4), (x + 0.6, Yf + 0.03, 4.8), (x, Yf + 0.03, 5.6), (x - 0.6, Yf + 0.03, 4.8)], WINDOW, hint=(0, 1, 0))
    # carpets on lines each side of the gate: behind the wall line
    for k, x in enumerate((X0 + 1.5, X0 + 4.6, X1 - 6, X1 - 3)):
        m.face([(x, Yf + 0.02, 0.5), (x + 2.2, Yf + 0.02, 0.5), (x + 2.2, Yf + 0.02, 2.9), (x, Yf + 0.02, 2.9)], CLOTH[k], hint=(0, 1, 0))
        m.face([(x + 0.25, Yf + 0.04, 0.8), (x + 1.95, Yf + 0.04, 0.8), (x + 1.95, Yf + 0.04, 2.6), (x + 0.25, Yf + 0.04, 2.6)], CLOTH[(k + 3) % 8], hint=(0, 1, 0))
    built(m, "DECO_CopsCappCaravanserai")


def jar(m, r, h, col, band):
    prof = [(0.0, r * 0.45), (h * 0.2, r * 0.82), (h * 0.5, r), (h * 0.76, r * 0.74), (h * 0.9, r * 0.36), (h, r * 0.46)]
    revolve_z(m, 0, 0, prof, 8, lambda k, i, z: band if k == 2 else col, cap="3a2e22", bottom=col)


def props(glow):
    """Things a car can knock over (networked rigid props) and a few fixed stalls. Never in a tunnel, a niche or a spawn."""
    count = {"planter": 0, "crate": 0, "fence": 0}
    CLAY = ["c46a45", "9c4f32", "b5553c", "ad5233"]

    def jar_at(x, y):
        count["planter"] += 1
        m = A.MB()
        jar(m, rnd.uniform(0.42, 0.62), rnd.uniform(1.05, 1.5), CLAY[count["planter"] % 4], "ebddbe")
        built(m, "BRK_planter_%03d" % count["planter"], loc=(x, y, ground(x, y) + 0.03))

    def crate_at(x, y):
        count["crate"] += 1
        m = A.MB()
        box(T(m), -0.6, 0.6, -0.6, 0.6, 0, 1.1, "997040", top="c48d55", skip=())
        built(m, "BRK_crate_%03d" % count["crate"], loc=(x, y, ground(x, y) + 0.03))

    def fence_at(x, y, rot):
        count["fence"] += 1
        m = A.MB()
        t = T(m, (0, 0, 0), rot)
        box(t, -1.4, 1.4, -0.05, 0.05, 0.75, 0.87, WOOD_L, top=WOOD_L, skip=())
        box(t, -1.4, 1.4, -0.05, 0.05, 0.35, 0.47, WOOD, top=WOOD, skip=())
        for s in (-1.15, 1.15):
            box(t, s - 0.07, s + 0.07, -0.09, 0.09, 0.0, 1.0, WOOD_D, top=WOOD_D, skip=())
        built(m, "BRK_fence_%03d" % count["fence"], loc=(x, y, ground(x, y) + 0.03))

    # Avanos pots stacked along the SE plaza's sides
    for k in range(7):
        jar_at(127.5 - (k % 2) * 1.4, -100 + k * 3.2)
    for x in (98.5, 101.5, 120.0, 123.0):
        jar_at(x, -101.5)
    # by the dovecote square
    for a in (200, 215, 325, 340):
        jar_at(5 + 16.5 * math.cos(math.radians(a)), -91 + 16.5 * math.sin(math.radians(a)))
    # the balloon field's crates, its fence
    for (x, y) in ((-136, 76), (-136, 79), (-136, 82), (-133, 77)):
        crate_at(x, y)
    for k in range(5):
        fence_at(-92.0, 65 + k * 2.9, 90)
    # the police post's fence and crates; never across its way out
    for (x, y) in ((-136, -66), (-136, -63), (-132, -63)):
        crate_at(x, y)
    # along the church's forecourt
    for k in range(4):
        fence_at(98 + k * 2.9, 50.5, 0)
    for (x, y) in ((129, 52), (129, 55), (126, 51)):
        jar_at(x, y)

    # fixed: a carpet stall against the SE plaza's east side, a van and a burner trailer on the balloon field (they collide)
    s = A.MB()
    st = T(s, (128.2, -76.0, 0))
    box(st, -1.5, 1.5, -2.5, 2.5, 2.5, 2.7, "d62828", top="f2f2ed", skip=())
    for (x, y) in ((-1.3, -2.3), (1.3, -2.3), (-1.3, 2.3), (1.3, 2.3)):
        box(st, x - 0.09, x + 0.09, y - 0.09, y + 0.09, -0.1, 2.5, WOOD_D, top=WOOD_D, skip=("-z", "+z"))
    box(st, -1.2, 1.2, -2.2, 2.2, -0.1, 0.8, "6a3a1c", top="9e402e", skip=("-z",))
    van = T(s, (-133.5, 68.0, 0))
    box(van, -1.1, 1.1, -2.9, 2.9, 0.5, 2.5, "eae6dc", top="d9d9d3", skip=())
    box(van, -1.12, 1.12, -2.92, -1.2, 1.4, 2.15, "3b4f60", top="3b4f60", skip=("-z", "+z", "+y"))
    for (x, y) in ((-1.14, -1.9), (1.14, -1.9), (-1.14, 1.9), (1.14, 1.9)):
        box(van, x - 0.1, x + 0.1, y - 0.45, y + 0.45, -0.1, 0.8, "1a1a1c", top="1a1a1c", skip=("-z",))
    built(s, "SOLID_CopsCappStalls")
    INFO["props"] = dict(count)
    # the deflated envelope spread out on the ground ready for filling, in stripes (on the field's edge, drive over it)
    e = A.MB()
    z = 0.04
    for k in range(8):
        x0 = -124.0 + k * 1.8
        e.face([(x0, 96, z + 0.002 * k), (x0 + 1.8, 96, z + 0.002 * k), (x0 + 1.6, 103.5, z + 0.002 * k), (x0 + 0.2, 103.5, z + 0.002 * k)], "f28c26" if k % 2 else "2a5fa8", hint=(0, 0, 1))
    built(e, "DECO_CopsCappEnvelope")


def greenery():
    """Poplars, apricot trees, vines and scrub on the rock's foot behind the wall."""
    m = A.MB()
    n = 0
    tries = 0
    while n < 150 and tries < 8000:
        tries += 1
        x, y = rnd.uniform(-150, 150), rnd.uniform(-125, 125)
        f = fw(x, y)
        if not (0.5 < f < 3.2):
            continue
        z = ground(x, y) - 0.15
        kind = rnd.random()
        if kind < 0.3:
            # a poplar
            revolve_z(m, x, y, [(z, 0.25), (z + 1.8, 0.18)], 5, lambda k, i, zc: "6a4a28")
            hh = rnd.uniform(7.5, 11)
            revolve_z(m, x, y, [(z + 1.6, 0.5), (z + 3.2, 1.05), (z + hh * 0.7, 0.85), (z + hh, 0.08)], 6, lambda k, i, zc: ("5c9e4d", "78b35e", "6fae59")[(k + i) % 3] if y > 0 else ("c99a12", "dbb85c", "e6c35a")[(k + i) % 3])
        elif kind < 0.6:
            # an apricot tree
            revolve_z(m, x, y, [(z, 0.2), (z + 1.3, 0.16)], 5, lambda k, i, zc: "6a4a28")
            r = rnd.uniform(1.2, 1.9)
            revolve_z(m, x, y, [(z + 1.1, r * 0.4), (z + 1.7, r), (z + 2.9, r * 0.82), (z + 3.6, r * 0.14)], 7, lambda k, i, zc: ("4f8f45", "5e9b4f", "4a8442")[(k + i) % 3])
        else:
            # scrub
            r = rnd.uniform(0.45, 0.95)
            revolve_z(m, x, y, [(z, r * 0.7), (z + r * 0.7, r), (z + r * 1.3, r * 0.2)], 5, lambda k, i, zc: ("8e7f4c", "6b9e5c", "b8a56a", "4e7343")[(k + i) % 4])
        n += 1
    INFO["greenery"] = n
    built(m, "DECO_CopsCappGreenery")


def pigeons():
    """Flocks wheeling over the dovecotes and the church: each flock its own object, turning about its origin."""
    for k, (x, y, z, R, count) in enumerate(((5, -116, 24, 22, 16), (112, 112, 34, 28, 14), (-30, 20, 40, 34, 16))):
        m = A.MB()
        for i in range(count):
            a = 2 * math.pi * i / count + rnd.uniform(-0.1, 0.1)
            r = R * rnd.uniform(0.75, 1.15)
            t = T(m, (r * math.cos(a), r * math.sin(a), rnd.uniform(-2.5, 2.5)), math.degrees(a))
            # a bird flying tangentially: a thin wedge with raised wings
            b, w = "e8e4d4", "9aa1a9"
            t.face([(0, -0.5, 0), (0.1, 0.1, 0), (-0.1, 0.1, 0)], b, hint=(0, 0, 1))
            t.face([(0, -0.5, 0), (0.1, 0.1, 0), (0, 0.1, -0.12)], b, hint=(1, 0, -1))
            t.face([(0, -0.5, 0), (-0.1, 0.1, 0), (0, 0.1, -0.12)], b, hint=(-1, 0, -1))
            t.face([(0.1, 0.1, 0), (-0.1, 0.1, 0), (0, 0.1, -0.12)], b, hint=(0, 1, 0))
            t.face([(0.06, -0.15, 0.015), (0.75, 0.05, 0.22), (0.06, 0.1, 0.015)], w, hint=(0, 0, 1))
            t.face([(-0.06, -0.15, 0.015), (-0.75, 0.05, 0.22), (-0.06, 0.1, 0.015)], w, hint=(0, 0, 1))
        built(m, "DECO_CopsCappPigeons_%d" % (k + 1), loc=(x, y, z))


# ---------------------------------------------------------------- the far world
def far_world():
    m = A.MB()
    # a skirt from the grid's edge to the dome
    ins = [(-177, -138), (177, -138), (177, 138), (-177, 138)]
    N = 32
    outer = [(432 * math.cos(2 * math.pi * k / N), 432 * math.sin(2 * math.pi * k / N)) for k in range(N)]

    def on_rect(a):
        c, s = math.cos(a), math.sin(a)
        t = min(177 / abs(c) if abs(c) > 1e-6 else 1e9, 138 / abs(s) if abs(s) > 1e-6 else 1e9)
        return (t * c, t * s)
    for k in range(N):
        a0, a1 = 2 * math.pi * k / N, 2 * math.pi * (k + 1) / N
        i0, i1 = on_rect(a0), on_rect(a1)
        o0, o1 = outer[k], outer[(k + 1) % N]
        m.face([(i0[0], i0[1], 5), (i1[0], i1[1], 5), (o1[0], o1[1], 5), (o0[0], o0[1], 5)], "e6d3a8" if k % 2 else "d9c79e", hint=(0, 0, 1))
    _ = ins
    # the corners of the rectangle fall between the rays: the rock grid's edge stands over it, and the skirt's inner edge is inside it
    # mesas and castle rocks in a ring, hazy
    rng = random.Random(55)
    for k in range(46):
        a = rng.uniform(0, 6.283)
        d = rng.uniform(235, 400)
        x, y = d * math.cos(a), d * math.sin(a)
        R = rng.uniform(12, 34)
        H = rng.uniform(16, 58)
        n = rng.choice((7, 8, 9))
        rs = [ring(x, y, z, r, n, 0.0, 0.08, rng) for (z, r) in ((4.5, R), (4.5 + H * 0.55, R * 0.8), (4.5 + H * 0.9, R * 0.64), (4.5 + H, R * 0.34))]
        rings_loft(m, rs, lambda k2, i, z: rock_col(z * 0.5, rng.random()), x, y)
        m.face(rs[-1], ROCK_TOP[0], hint=(0, 0, 1))
    # Mount Erciyes, snow-capped, against the sun
    ex, ey = 230.0, 270.0
    rs = [ring(ex, ey, z, r, 14, 0.0, 0.03, rng) for (z, r) in ((4.5, 165), (34, 118), (66, 74), (92, 46), (116, 22), (132, 3))]

    def e_col(k, i, z):
        return ("8d8478", "7d746a", "9e9c94")[(k + i) % 3] if z < 74 else ("f4ecd8" if (i + k) % 3 else "f0ece0")
    rings_loft(m, rs, e_col, ex, ey)
    built(m, "DECO_CopsCappHorizon")

    # the sky: a dome from the horizon up, lit by nothing (the builder gives it an unlit material)
    s = A.MB()
    R = 430.0
    NN = 28
    for (e0, col), (e1, _c) in zip(SKY[:-1], SKY[1:]):
        for k in range(NN):
            a0, a1 = 2 * math.pi * k / NN, 2 * math.pi * (k + 1) / NN
            r0, r1 = R * math.cos(math.radians(e0)), R * math.cos(math.radians(e1))
            z0, z1 = R * math.sin(math.radians(e0)), R * math.sin(math.radians(e1))
            s.face([(r0 * math.cos(a0), r0 * math.sin(a0), z0), (r0 * math.cos(a1), r0 * math.sin(a1), z0), (r1 * math.cos(a1), r1 * math.sin(a1), z1), (r1 * math.cos(a0), r1 * math.sin(a0), z1)], col, away=(0, 0, 0) if False else None, hint=(-math.cos(a0), -math.sin(a0), -0.1))
    # the sun, just clear of the dome, in the mountain's direction
    az = math.atan2(ey, ex)
    el = math.radians(26)
    c = (418 * math.cos(el) * math.cos(az), 418 * math.cos(el) * math.sin(az), 418 * math.sin(el))
    ux, uy = -math.sin(az), math.cos(az)
    vx, vy, vz = -math.sin(el) * math.cos(az), -math.sin(el) * math.sin(az), math.cos(el)
    for rad, col, push in ((46, "f6c9a8", 0.0), (30, "f3e3a0", 2.0), (19, "fff2bf", 4.0)):
        pts = []
        for k in range(16):
            a = 2 * math.pi * k / 16
            px = rad * math.cos(a)
            py = rad * math.sin(a)
            pts.append((c[0] + ux * px + vx * py - math.cos(el) * math.cos(az) * push, c[1] + uy * px + vy * py - math.cos(el) * math.sin(az) * push, c[2] + vz * py - math.sin(el) * push))
        s.face(pts, col, hint=(-c[0], -c[1], -c[2]))
    # thin bands of pink cloud low over the horizon, each 3 m nearer than the dome's skin
    rng2 = random.Random(9)
    for k in range(18):
        a = rng2.uniform(0, 6.283)
        wid = rng2.uniform(0.12, 0.3)
        e = math.radians(rng2.uniform(5, 19))
        h = rng2.uniform(4, 11)
        rr = 412 - k * 0.6
        pts0, pts1 = [], []
        for q in range(5):
            aa = a + wid * q / 4
            hq = h * (0.3 + 0.7 * math.sin(math.pi * q / 4))
            z = rr * math.sin(e)
            pts0.append((rr * math.cos(e) * math.cos(aa), rr * math.cos(e) * math.sin(aa), z - hq * 0.3))
            pts1.append((rr * math.cos(e) * math.cos(aa), rr * math.cos(e) * math.sin(aa), z + hq))
        for q in range(4):
            s.face([pts0[q], pts0[q + 1], pts1[q + 1], pts1[q]], "f0b8c0" if k % 2 else "f4ecd8", hint=(-math.cos(a), -math.sin(a), 0))
    built(s, "DECO_CopsCappSky")


# ---------------------------------------------------------------- markers and the bots' graph, with the layout's checks
def nodes_and_markers(obstacles, tether):
    obs = list(obstacles) + [("circle", x, y, 1.3, None) for (x, y) in ((102, 88), (122, 88), (102, 98), (122, 98))]
    obs.append(("circle", tether[0], tether[1], 1.4, None))
    obs.append(("circle", 128.2, -76.0, 2.9, None))
    obs.append(("circle", -133.5, 68.0, 3.2, None))

    def blocked(x, y, c):
        for o in obs:
            rx, ry = x - o[1], y - o[2]
            d = math.hypot(rx, ry)
            if o[0] == "circle":
                if d < o[3] + c:
                    return True
            elif d < o[3] + c:
                ux, uy = o[4]
                al = rx * ux + ry * uy
                ac = abs(-rx * uy + ry * ux)
                # the niche (a wedge open to dirv)
                if not (al > 2.4 + c and ac < 2.8 + (al - 2.4) * 0.55 - c):
                    return True
        return False

    pts = []
    for name, v in VALLEYS.items():
        ls = sum(math.hypot(v[i + 1][0] - v[i][0], v[i + 1][1] - v[i][1]) for i in range(len(v) - 1))
        n = max(2, int(ls / 19))
        for k in range(n + 1):
            p, d, hw = poly_pt(v, k / n)
            x, y = p
            if blocked(x, y, 2.0) or fw(x, y) > -2.0:
                for off in (5, -5, 8, -8, 11, -11):
                    q = (x - d[1] * off, y + d[0] * off)
                    if not blocked(q[0], q[1], 2.0) and fw(*q) < -2.0:
                        x, y = q
                        break
                else:
                    continue
            if any(math.hypot(x - a[0], y - a[1]) < 9 for a in pts):
                continue
            pts.append((x, y, d))
    for (x, y, dx, dy) in ((55, -24, 1, 0), (110, -24, -1, 0), (112, 70, 0, 1), (112, 92, 0, -1), (112, 84, 0, -1), (92, 60, 1, 0), (-114, -74, 0, 1), (-100, 80, 1, 0), (108, -84, 0, 1),
                           (5, -82, 1, 0), (0, 24, 1, 0), (0, -24, 1, 0), (24, 0, 0, 1), (-24, 0, 0, 1), (18, 18, 0, 1), (-18, -18, 0, 1), (18, -18, 0, 1), (-18, 18, 0, 1), (116, 60, 0, -1)):
        if not any(math.hypot(x - a[0], y - a[1]) < 5 for a in pts):
            pts.append((x, y, (dx, dy)))
    for k, (x, y, d) in enumerate(pts):
        z = 0.0 if (x > 98 and y > 78) else max(0.0, ground(x, y))
        A.mk("MK_RESPAWN_%03d" % (k + 1), (x, y, z), A.face_dir_deg(d[0], d[1]))

    spawns = {
        "MK_SPAWN_COP_1": (-120, -82, 1, 0.3), "MK_SPAWN_COP_2": (-120, -74, 1, 0.3), "MK_SPAWN_COP_3": (-108, -84, 1, 0), "MK_SPAWN_COP_4": (-108, -74, 1, 0),
        "MK_SPAWN_ROBBER_1": (107, 90, 0, -1), "MK_SPAWN_ROBBER_2": (117, 90, 0, -1), "MK_SPAWN_ROBBER_3": (107, 97, 0, -1), "MK_SPAWN_ROBBER_4": (117, 97, 0, -1),
    }
    all_nodes = [(x, y) for (x, y, _d) in pts]
    for name, (x, y, dx, dy) in spawns.items():
        A.mk(name, (x, y, 0.0), A.face_dir_deg(dx, dy))
        all_nodes.append((x, y))
    # The hideout: radius = scale / 2 + 1 (CopsAndRobbersMode.DropRadius). Scale 26 -> 14 m, every robber's start inside.
    A.mk("MK_HIDEOUT", (CX, 86.0, 0.0), 0.0, (26, 26, 26))
    A.mk("MK_POLICE_STATION", (-121, -100, 0.0))
    # Escapes: scale 20 -> 11 m
    escapes = {"MK_ESCAPE_1": (-104.0, 84.0), "MK_ESCAPE_2": (110.0, -86.0), "MK_ESCAPE_3": (5.0, -91.0)}
    for name, (x, y) in escapes.items():
        A.mk(name, (x, y, 0.0), 0.0, (20, 20, 20))
        all_nodes.append((x, y))
    all_nodes.append((CX, 86.0))
    # Gold: in each niche, 1.9 m inside the mouth
    loot = []
    for k, b in enumerate(BAY):
        ux, uy = b["dir"]
        x, y = b["c"][0] + ux * (NICHE_R - 1.9), b["c"][1] + uy * (NICHE_R - 1.9)
        z = max(0.0, ground(b["c"][0] + ux * (NICHE_R + 1), b["c"][1] + uy * (NICHE_R + 1)))
        A.mk("MK_LOOT_%02d" % (k + 1), (x, y, z), A.face_dir_deg(ux, uy))
        loot.append((x, y))
        all_nodes.append((x, y))

    # ---- checks, from the numbers
    xs = np.arange(-179.5, 180.0, 1.0)
    ys = np.arange(-140.5, 141.0, 1.0)
    X, Y = np.meshgrid(xs, ys, indexing="ij")
    f = f_walls(X, Y)

    def f_at(x, y):
        i = int(np.clip(x + 179.5, 0, len(xs) - 2))
        j = int(np.clip(y + 140.5, 0, len(ys) - 2))
        s, t = x + 179.5 - i, y + 140.5 - j
        return (f[i, j] * (1 - s) + f[i + 1, j] * s) * (1 - t) + (f[i, j + 1] * (1 - s) + f[i + 1, j + 1] * s) * t

    # the bots' links: the mode's BotNavGraph sweep (radius 1.1 at 1.5 up, 75 m at most)
    N = len(all_nodes)
    links = [[] for _ in range(N)]
    for a in range(N):
        for b in range(a + 1, N):
            ax, ay = all_nodes[a]
            bx, by = all_nodes[b]
            d = math.hypot(bx - ax, by - ay)
            if d > 75:
                continue
            az, bz = ground(ax, ay), ground(bx, by)
            clear = True
            for q in range(1, int(d) + 1):
                t = q / (int(d) + 1)
                x, y = ax + (bx - ax) * t, ay + (by - ay) * t
                if f_at(x, y) > -1.1 or blocked(x, y, 1.1):
                    clear = False
                    break
                if f_at(x, y) < -2 and (x < 98 or y < 78) and ground(x, y) > az + t * (bz - az) + 0.4:
                    clear = False
                    break
            if clear:
                links[a].append(b)
                links[b].append(a)
    seen = {0}
    dq = deque([0])
    while dq:
        c = dq.popleft()
        for n in links[c]:
            if n not in seen:
                seen.add(n)
                dq.append(n)
    INFO["nav"] = {"nodes": N, "links": sum(len(l) for l in links) // 2, "reached": len(seen), "cut_off": [all_nodes[i] for i in range(N) if i not in seen][:12],
                   "isolated": sum(1 for l in links if not l)}

    # flood fills: which starts reach everything for a car of half-width c
    def flood(c, sx, sy):
        free = np.zeros(f.shape, bool)
        fine = f < -c
        idx = np.argwhere(fine)
        for (i, j) in idx:
            free[i, j] = not blocked(xs[i], ys[j], c)
        i0, j0 = int(sx + 179.5), int(sy + 140.5)
        vis = np.zeros(f.shape, bool)
        dq2 = deque([(i0, j0)])
        vis[i0, j0] = True
        while dq2:
            i, j = dq2.popleft()
            for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                p, q = i + a, j + b
                if 0 <= p < f.shape[0] and 0 <= q < f.shape[1] and free[p, q] and not vis[p, q]:
                    vis[p, q] = True
                    dq2.append((p, q))
        return vis

    def reached(vis, pts_):
        bad = []
        for (x, y) in pts_:
            i, j = int(round(x + 179.5)), int(round(y + 140.5))
            if not vis[max(0, i - 2):i + 3, max(0, j - 2):j + 3].any():
                bad.append((round(x, 1), round(y, 1)))
        return bad

    vis12 = flood(1.2, -114, -80)
    INFO["flood_car_1.2"] = {"unreached": reached(vis12, all_nodes), "tunnel_open": bool(vis12[int(82 + 179.5), int(-24 + 140.5)])}
    vis25 = flood(2.5, -114, -80)
    INFO["flood_two_cars_2.5"] = {"unreached_loot": reached(vis25, loot), "tunnel_open": bool(vis25[int(82 + 179.5), int(-24 + 140.5)]),
                                  "unreached_all": len(reached(vis25, [n for n in all_nodes]))}

    # distances (by flood) from the two ends of the tunnel with and without it
    def path_len(c, a, b, tunnel_open=True):
        free = np.zeros(f.shape, bool)
        for (i, j) in np.argwhere(f < -c):
            free[i, j] = not blocked(xs[i], ys[j], c)
        if not tunnel_open:
            free[int(72 + 179.5):int(93 + 179.5), :] &= (np.abs(ys - TY) > 4)
        i0, j0, i1, j1 = int(a[0] + 179.5), int(a[1] + 140.5), int(b[0] + 179.5), int(b[1] + 140.5)
        dist = {(i0, j0): 0}
        dq3 = deque([(i0, j0)])
        while dq3:
            i, j = dq3.popleft()
            if (i, j) == (i1, j1):
                return dist[(i, j)]
            for p, q in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)):
                if 0 <= p < f.shape[0] and 0 <= q < f.shape[1] and free[p, q] and (p, q) not in dist:
                    dist[(p, q)] = dist[(i, j)] + 1
                    dq3.append((p, q))
        return -1
    INFO["shortcut"] = {"through_tunnel_manhattan": path_len(1.2, (56, -24), (108, -24), True), "round_manhattan": path_len(1.2, (56, -24), (108, -24), False)}
    # thickness of the rock between a gold chimney's niche-back and any other valley; loot's own clearance
    INFO["loot_f_walls"] = [round(float(f_at(x, y)), 1) for (x, y) in loot]
    INFO["bay_rock_before_bay"] = []
    for b in BAY:
        vals = f_valleys(np.array([[b["c"][0]]]), np.array([[b["c"][1]]]))
        INFO["bay_rock_before_bay"].append(round(float(vals[0, 0]), 1))
    gy = [float(np.min(GH[(np.abs(GMX) < 150) & (np.abs(GMY) < 110)]))]
    INFO["lowest_terrain"] = round(gy[0], 3)
    INFO["markers"] = {"respawn": len(pts), "loot": len(loot)}
    INFO["spawn_f"] = {name: round(float(f_at(v[0], v[1])), 1) for name, v in spawns.items()}


# ---------------------------------------------------------------- main
def main():
    A.new_scene()
    terrain()
    print("terrain done")
    loops = contour()
    walls(loops)
    print("walls done", len(loops))
    dark, glow, gold, obstacles = chimneys_all()
    tunnel(glow)
    church(glow)
    houses(glow)
    police_post(glow)
    caravanserai(glow)
    tether = balloons()
    props(glow)
    greenery()
    pigeons()
    far_world()
    built(dark, "DECO_CopsCappChimneyWindows")
    built(gold, "DECO_CopsCappGold")
    built(glow, "DECO_CopsCappGlow")
    print("parts done")
    nodes_and_markers(obstacles, tether)
    per, total = A.stats()
    INFO["tris_total"] = total
    INFO["snapped"] = {k: v for k, v in F._SNAP.items() if k != v}
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
    INFO["uv_in_cells"] = all(F.check_mesh(o)[1] for o in meshes)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump(INFO, f, indent=1, default=str)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX), "tris", total)


if __name__ == "__main__":
    main()
