# -*- coding: utf-8 -*-
# FootballIce.py - FUTBOL "Buz Fiyordu": a hockey-style rink on a frozen fjord at the blue hour of an arctic morning.
# One whole-scene model (prefixes as the other football pitches: ROAD_/SOLID_ collide and show, COL_ collide only,
# DECO_/WATER_ show only, MK_ markers), read by PrototypeBuilder.FootballIce.cs into Map_Football_Fjord.
#   blender -b --factory-startup --python ArtSource/Maps/_build/FootballIce.py [-- render]
# Out: Assets/_Game/Art/Arenas/FootballIce.fbx, ArtSource/Maps/FootballIce.blend, ArtSource/Maps/_build/FootballIce_report.json,
#      ArtSource/Renders/FootballIce_<view>.png (with "render")
#
# Blender X = the rink's long axis (Unity: the pitch frame's X, toward Mavi's goal at +X), Y = across, Z = up; ice top z = 0.
# Rink: 120 x 70 rounded rectangle (corner radius 18), a banked kick ramp round its foot (1.4 m wide, 0.55 m up), boards to
# 1.2 m, glass to 4 m, an invisible wall to 16 m and a ceiling there. Goals stand 10 m in from the ends (goal line x = +-50),
# mouth 14 x 6 m (the mode's), 3.5 m deep, shut at the sides, back and top so play goes round behind them.
# Parts (object names carry the plan's keys): FootballIceRink, FootballIceBank, FootballIceBoards, FootballIceGlass,
# FootballIceGoal_*, FootballIceShip, FootballIceHut(s), FootballIcePenguin_*.
import bpy, math, os, sys, json, random
from mathutils import Vector, noise
from mathutils.geometry import delaunay_2d_cdt
import mathutils.geometry as MG

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402  (palette snapping to existing cells, helpers)
A = F.A
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import crowd_lib as CL  # noqa: E402  (the shared spectator)

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "FootballIce.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "FootballIce.blend")
OUT_REPORT = os.path.join(HERE, "FootballIce_report.json")
OUT_REN = os.path.join(BASE, "ArtSource", "Renders")
PARTY = os.path.join(BASE, "Assets", "_Game", "Art", "Resources", "Party")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

# ---------------------------------------------------------------- measures
HX, HY, R = 60.0, 35.0, 18.0        # rink half length / half width / corner radius (board face)
BW, BH = 1.4, 0.55                  # bank width, bank height
BOARD, GLASS = 1.2, 4.0             # board top, glass top
BT = 0.30                           # board thickness
CEIL = 16.0
GL, GD, MHW, GH = 50.0, 3.5, 7.0, 6.0   # goal line, goal depth, mouth half width, mouth height
FJ = -0.6                           # the fjord's ice top round the rink
SEA = -0.9                          # open water level
NE, NL, NC = 6, 16, 10              # loop pieces: each end, each long side, each corner

RED, BLUE = "d91f1f", "1f47b8"
C = {
    "ice": "bfeafa", "ice2": "8cbfe6", "ice3": "5cc7f2", "crease": "8cbfe6", "line_red": "d62828", "line_blue": "1f47b8",
    "snow": "f4ecd8", "snow2": "f0ece0", "snowb": "d2fcff", "white": "f2f2f7", "kick": "f5cc1a", "board": "e6e6ea",
    "cap": "172438", "board_out": "30475c", "post": "8e949b", "glass": "a8d0ff", "rope": "2a2a2e",
    "rock1": "585c54", "rock2": "45454a", "rock3": "7c7f76", "rock4": "8d8478", "rock5": "9e9c94",
    "hull": "a82a22", "hull2": "9e2e24", "hull_low": "1f1f24", "super": "e6e6ea", "super_top": "b6bdc4", "deck": "5a5f66",
    "funnel_band": "f5cc1a", "black": "1f1f24", "steel": "8f979f", "steel_d": "4a4f57", "yellow": "f5cc1a",
    "orange": "f28c26", "glassd": "3b4f60", "lamp": "fff2bf", "window": "ffe27a",
    "wood": "b07a45", "wood_d": "5a4332", "wood_l": "c48d55", "plinth": "7c7f76",
    "fish": "8c7f6b", "skin": "fadbbd",
}
HUT_WALLS = ["9e402e", "9e402e", "eae6dc", "f3e3a0", "2f4468", "5f7a6b", "9e402e", "c66a3d"]
JACKETS = ["d62828", "264cb2", "f5cc1a", "337342", "f28c26", "e6e6ea", "2a5fa8", "963028", "7a4fc9", "18181a", "4aa58e"]
HATS = ["d62828", "f2f2ed", "f5cc1a", "264cb2", "f28c26", "3e8a48"]

rnd = random.Random(1907)
INFO = {"parts": {}}


def ss(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- a mesh builder in a local frame
class TMB:
    """Faces drawn in a local frame (rotated about Z by rot degrees, scaled, moved to o) into mb."""

    def __init__(self, mb, o=(0, 0, 0), rot=0.0, scale=(1, 1, 1)):
        self.mb, self.o, self.s = mb, Vector(o), Vector(scale)
        self.c, self.sn = math.cos(math.radians(rot)), math.sin(math.radians(rot))

    def p(self, q):
        x, y, z = q[0] * self.s.x, q[1] * self.s.y, q[2] * self.s.z
        return (self.o.x + x * self.c - y * self.sn, self.o.y + x * self.sn + y * self.c, self.o.z + z)

    def v(self, d):
        x, y, z = d[0] / self.s.x, d[1] / self.s.y, d[2] / self.s.z
        return (x * self.c - y * self.sn, x * self.sn + y * self.c, z)

    def face(self, pts, color, hint=None, away=None):
        return self.mb.face([self.p(q) for q in pts], color, hint=self.v(hint) if hint is not None else None,
                            away=self.p(away) if away is not None else None)


b2, cyl, beam, revolve, pprism = F.b2, F.cyl, F.beam, F.revolve, F.pprism


def built(mb, name, loc=(0, 0, 0), parent=None):
    ob = mb.build(name, loc=loc, parent=parent)
    INFO["parts"][name] = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    return ob


# ---------------------------------------------------------------- the rink's loop
def rr(off):
    """The rink's rounded rectangle moved outward by -off (off > 0: inward), counter-clockwise from (hx, -sy)."""
    hx, hy, r = HX - off, HY - off, R - off
    sx, sy = HX - R, HY - R
    pts = []
    for k in range(NE):
        pts.append((hx, -sy + 2 * sy * k / NE))
    for j in range(NC):
        a = math.pi / 2 * j / NC
        pts.append((sx + r * math.cos(a), sy + r * math.sin(a)))
    for k in range(NL):
        pts.append((sx - 2 * sx * k / NL, hy))
    for j in range(NC):
        a = math.pi / 2 + math.pi / 2 * j / NC
        pts.append((-sx + r * math.cos(a), sy + r * math.sin(a)))
    for k in range(NE):
        pts.append((-hx, sy - 2 * sy * k / NE))
    for j in range(NC):
        a = math.pi + math.pi / 2 * j / NC
        pts.append((-sx + r * math.cos(a), -sy + r * math.sin(a)))
    for k in range(NL):
        pts.append((-sx + 2 * sx * k / NL, -hy))
    for j in range(NC):
        a = 1.5 * math.pi + math.pi / 2 * j / NC
        pts.append((sx + r * math.cos(a), -sy + r * math.sin(a)))
    return pts


def inside_rr(x, y, off):
    hx, hy, r = HX - off, HY - off, R - off
    ax, ay = abs(x), abs(y)
    if ax > hx or ay > hy:
        return False
    cx, cy = HX - R, HY - R
    if ax > cx and ay > cy:
        return math.hypot(ax - cx, ay - cy) <= r
    return True


def seg_side(i, n):
    """Which run the loop piece i belongs to: 'end', 'corner' or 'long'."""
    b = [NE, NE + NC, NE + NC + NL, NE + 2 * NC + NL, 2 * NE + 2 * NC + NL, 2 * NE + 3 * NC + NL, 2 * NE + 3 * NC + 2 * NL, n]
    kinds = ["end", "corner", "long", "corner", "end", "corner", "long", "corner"]
    for lim, k in zip(b, kinds):
        if i < lim:
            return k
    return "corner"


def pip(px, py, poly):
    inside = False
    n = len(poly)
    for i in range(n):
        x0, y0 = poly[i][0], poly[i][1]
        x1, y1 = poly[(i + 1) % n][0], poly[(i + 1) % n][1]
        if (y0 > py) != (y1 > py) and px < (x1 - x0) * (py - y0) / (y1 - y0) + x0:
            inside = not inside
    return inside


def circle(cx, cy, r, n=48):
    return [(cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n)) for i in range(n)]


# ================================================================ the ice: one sheet, the markings cut into it
def marking(x, y):
    ax, ay = abs(x), abs(y)
    d0 = math.hypot(x, y)
    if d0 < 0.6 or 8.85 < d0 < 9.15:
        return C["line_blue"]
    if ax < 0.4:
        return C["line_red"]
    if 16.7 < ax < 17.3:
        return C["line_blue"]
    dc = math.hypot(ax - GL, y)
    if ax < GL - 0.15 and 7.85 < dc < 8.15:
        return C["line_red"]
    if ax < GL - 0.15 and dc <= 7.85:
        return C["crease"]
    if GL - 0.15 < ax < GL + 0.15:
        return C["line_red"]
    for fy in (-15.0, 15.0):
        df = math.hypot(ax - 35.0, y - fy)
        if 5.85 < df < 6.15 or df < 0.7:
            return C["line_red"]
        if math.hypot(ax - 12.0, y - fy) < 0.5:
            return C["line_red"]
    # the centre emblem: a six-armed snowflake in the circle (pale blue on the ice)
    if d0 < 7.6 and d0 > 1.2:
        a = math.atan2(y, x) % (math.pi / 3)
        a = min(a, math.pi / 3 - a)
        px, py = d0 * math.cos(a), d0 * math.sin(a)
        if py < 0.45 or py < 1.6 - abs(px - 5.0):
            return C["ice2"]
    return C["ice"]


def rink():
    outline = rr(BW)
    verts, edges = [Vector(p) for p in outline], []
    faces = [list(range(len(outline)))]

    def loop(pts):
        base = len(verts)
        verts.extend(Vector(p) for p in pts)
        for i in range(len(pts)):
            edges.append((base + i, base + (i + 1) % len(pts)))

    def line(x):
        edges.append((len(verts), len(verts) + 1))
        verts.extend([Vector((x, -HY - 2)), Vector((x, HY + 2))])
    for x in (-0.4, 0.4, -16.7, -17.3, 16.7, 17.3, -GL - 0.15, -GL + 0.15, GL - 0.15, GL + 0.15):
        line(x)
    for r in (0.6, 8.85, 9.15):
        loop(circle(0, 0, r, 64 if r > 1 else 16))
    for s in (-1, 1):
        for r in (7.85, 8.15):
            loop(circle(s * GL, 0, r, 48))
        for fy in (-15, 15):
            for r in (5.85, 6.15):
                loop(circle(s * 35, fy, r, 40))
            loop(circle(s * 35, fy, 0.7, 12))
            loop(circle(s * 12, fy, 0.5, 10))
    # the emblem's arms: radial edges and rings so its triangles fall inside or outside it
    for k in range(6):
        a = k * math.pi / 3
        ca, sa = math.cos(a), math.sin(a)
        for w in (-0.45, 0.45):
            p0 = (1.2 * ca - w * sa, 1.2 * sa + w * ca)
            p1 = (7.6 * ca - w * sa, 7.6 * sa + w * ca)
            edges.append((len(verts), len(verts) + 1))
            verts.extend([Vector(p0), Vector(p1)])
        for side in (-1, 1):
            pts = [(3.4, 0.0), (5.0, 1.6), (6.6, 0.0)]
            q = [(px * ca - side * py * sa, px * sa + side * py * ca) for (px, py) in pts]
            for i in range(2):
                edges.append((len(verts), len(verts) + 1))
                verts.extend([Vector(q[i]), Vector(q[i + 1])])
    loop(circle(0, 0, 1.2, 24))
    loop(circle(0, 0, 7.6, 64))
    vc, ed, fc, ov, oe, of = delaunay_2d_cdt(verts, edges, faces, 5, 1e-5)
    mb = A.MB()
    for f, orig in zip(fc, of):
        if 0 not in orig:
            continue
        pts = [vc[i] for i in f]
        tris = MG.tessellate_polygon([[Vector((p.x, p.y, 0.0)) for p in pts]])
        t0 = tris[0]
        rx = sum(pts[k].x for k in t0) / 3.0
        ry = sum(pts[k].y for k in t0) / 3.0
        mb.face([(p.x, p.y, 0.0) for p in pts], marking(rx, ry), hint=(0, 0, 1))
    built(mb, "ROAD_FootballIceRink")

    # The bank: the rink's foot curls up 0.55 m to the boards over 1.4 m (a soft kick for car and ball).
    foot, mid, top = rr(BW), rr(BW * 0.45), rr(0.0)
    mb = A.MB()
    n = len(foot)
    for i in range(n):
        j = (i + 1) % n
        mb.face([(foot[i][0], foot[i][1], 0.0), (foot[j][0], foot[j][1], 0.0), (mid[j][0], mid[j][1], BH * 0.3), (mid[i][0], mid[i][1], BH * 0.3)],
                C["ice"], hint=(0, 0, 1))
        mb.face([(mid[i][0], mid[i][1], BH * 0.3), (mid[j][0], mid[j][1], BH * 0.3), (top[j][0], top[j][1], BH), (top[i][0], top[i][1], BH)],
                C["ice2"], hint=(0, 0, 1))
    built(mb, "ROAD_FootballIceBank")


# ================================================================ boards, glass, the invisible wall and the ceiling
ADS = ["d62828", "264cb2", "f28c26", "337342", "e6e6ea", "7a4fc9", "f5cc1a", "e6e6ea"]


def boards():
    P, Po = rr(0.0), rr(-BT)
    n = len(P)
    mb = A.MB()
    for i in range(n):
        j = (i + 1) % n
        a, b, ao, bo = P[i], P[j], Po[i], Po[j]
        mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        inw = (-mx, -my)
        kind = seg_side(i, n)
        ad = ADS[i % len(ADS)] if kind == "long" else C["board"]
        # inner face: the kick plate over the bank, the white board (adverts along the long sides) - one band each
        for (za, zb, col) in ((BH, 0.82, C["kick"]), (0.82, 1.12, ad), (1.12, BOARD, C["board"])):
            mb.face([(a[0], a[1], za), (b[0], b[1], za), (b[0], b[1], zb), (a[0], a[1], zb)], col, hint=(inw[0], inw[1], 0))
        mb.face([(a[0], a[1], BOARD), (b[0], b[1], BOARD), (bo[0], bo[1], BOARD), (ao[0], ao[1], BOARD)], C["cap"], hint=(0, 0, 1))
        mb.face([(ao[0], ao[1], FJ - 0.06), (bo[0], bo[1], FJ - 0.06), (bo[0], bo[1], BOARD), (ao[0], ao[1], BOARD)], C["board_out"],
                hint=(-inw[0], -inw[1], 0))
    built(mb, "SOLID_FootballIceBoards")

    # The glass: one pane per piece, 1.2 - 4 m, between aluminium stanchions at every joint (no pane touches another).
    G0, G1 = rr(-0.10), rr(-0.16)
    gm, pm = A.MB(), A.MB()
    for i in range(n):
        j = (i + 1) % n
        a0, b0, a1, b1 = Vector(G0[i]), Vector(G0[j]), Vector(G1[i]), Vector(G1[j])
        d = (b0 - a0)
        L = d.length
        u = d.normalized()
        e = 0.05
        p = [a0 + u * e, b0 - u * e, b1 - u * e, a1 + u * e]
        mx, my = (a0.x + b0.x) / 2, (a0.y + b0.y) / 2
        z0, z1 = BOARD, GLASS
        gm.face([(p[0].x, p[0].y, z0), (p[1].x, p[1].y, z0), (p[1].x, p[1].y, z1), (p[0].x, p[0].y, z1)], C["glass"], hint=(-mx, -my, 0))
        gm.face([(p[3].x, p[3].y, z0), (p[2].x, p[2].y, z0), (p[2].x, p[2].y, z1), (p[3].x, p[3].y, z1)], C["glass"], hint=(mx, my, 0))
        gm.face([(p[0].x, p[0].y, z1), (p[1].x, p[1].y, z1), (p[2].x, p[2].y, z1), (p[3].x, p[3].y, z1)], C["glass"], hint=(0, 0, 1))
        # the stanchion at the start of this piece (a square post round the joint, past the pane ends)
        c = (Vector(P[i]) + Vector(Po[i])) / 2
        q = Vector((c.x, c.y, 0))
        nn = Vector(P[i]) - Vector(Po[i])
        nn.normalize()
        t = Vector((-nn.y, nn.x))
        w = 0.09
        quad = [(q.x + nn.x * w + t.x * w, q.y + nn.y * w + t.y * w), (q.x - nn.x * w + t.x * w, q.y - nn.y * w + t.y * w),
                (q.x - nn.x * w - t.x * w, q.y - nn.y * w - t.y * w), (q.x + nn.x * w - t.x * w, q.y + nn.y * w - t.y * w)]
        pprism(pm, quad, BOARD - 0.01, GLASS + 0.08, C["post"], bottom=False)
    built(gm, "SOLID_FootballIceGlass")
    built(pm, "DECO_FootballIceGlassPosts")

    # The invisible wall behind the glass from the board top to the ceiling (its face inside the glass's thickness, never on a pane).
    I, O = rr(-0.13), rr(-1.0)
    mb = A.MB()
    for i in range(n):
        j = (i + 1) % n
        mb.face([(I[i][0], I[i][1], BOARD - 0.05), (I[j][0], I[j][1], BOARD - 0.05), (I[j][0], I[j][1], CEIL + 0.5), (I[i][0], I[i][1], CEIL + 0.5)],
                "4d4d52", hint=(-I[i][0], -I[i][1], 0))
        mb.face([(O[i][0], O[i][1], BOARD - 0.05), (O[j][0], O[j][1], BOARD - 0.05), (O[j][0], O[j][1], CEIL + 0.5), (O[i][0], O[i][1], CEIL + 0.5)],
                "4d4d52", hint=(O[i][0], O[i][1], 0))
        mb.face([(I[i][0], I[i][1], BOARD - 0.05), (I[j][0], I[j][1], BOARD - 0.05), (O[j][0], O[j][1], BOARD - 0.05), (O[i][0], O[i][1], BOARD - 0.05)],
                "4d4d52", hint=(0, 0, -1))
    built(mb, "COL_FootballIceWall")
    mb = A.MB()
    mb.box(-HX - 2, HX + 2, -HY - 2, HY + 2, CEIL, CEIL + 1, "4d4d52")
    built(mb, "COL_FootballIceCeiling")


# ================================================================ the goals
def net_quad(mb, P00, P10, P01, P11, nu, nv, w, col, col2, N):
    """A net over a (planar) quad: strands along both ways, knots and strand pieces never overlapping."""
    P00, P10, P01, P11 = Vector(P00), Vector(P10), Vector(P01), Vector(P11)
    lu = (P10 - P00).length
    lv = (P01 - P00).length

    def pt(u, v):
        a = P00.lerp(P10, u / lu)
        b = P01.lerp(P11, u / lu)
        return tuple(a.lerp(b, v / lv))
    us = [(max(lu * i / nu - w / 2, 0.0), min(lu * i / nu + w / 2, lu)) for i in range(nu + 1)]
    vs = [(max(lv * j / nv - w / 2, 0.0), min(lv * j / nv + w / 2, lv)) for j in range(nv + 1)]

    def q(ua, ub, va, vb, c):
        if ub - ua > 1e-4 and vb - va > 1e-4:
            mb.face([pt(ua, va), pt(ub, va), pt(ub, vb), pt(ua, vb)], c, hint=N)
    for j in range(nv + 1):
        cj = col2 if j <= 1 else col
        for i in range(nu + 1):
            q(us[i][0], us[i][1], vs[j][0], vs[j][1], C["white"])
            if i < nu:
                q(us[i][1], us[i + 1][0], vs[j][0], vs[j][1], cj)
            if j < nv:
                q(us[i][0], us[i][1], vs[j][1], vs[j + 1][0], col2 if j == 0 else col)


def goal(s, col):
    # plan polygon of the net (u: depth from the goal line, y), open at the mouth
    poly = [(0.0, -MHW - 0.5), (2.3, -MHW - 0.5), (GD, -MHW + 1.5), (GD, MHW - 1.5), (2.3, MHW + 0.5), (0.0, MHW + 0.5)]

    def top(u):
        return GH + 0.3 - 0.55 * u

    def X(u):
        return s * (GL + u)
    nm = "red" if s < 0 else "blue"
    net = A.MB()
    shell = A.MB()
    frame = A.MB()
    for k in range(len(poly) - 1):
        (ua, ya), (ub, yb) = poly[k], poly[k + 1]
        a, b = Vector((X(ua), ya, 0)), Vector((X(ub), yb, 0))
        d = b - a
        L = d.length
        out = Vector((d.y, -d.x, 0)).normalized()
        # outward: away from the goal's middle
        mid = Vector((X(GD * 0.5), 0, 0))
        if out.dot((a + b) / 2 - mid) < 0:
            out = -out
        nu = max(2, int(round(L / 0.75)))
        for side, off in ((1, 0.0), (-1, 0.025)):
            o = out * off
            # inner copy faces in, outer copy (2.5 cm out) faces out: seen from inside the goal and from behind it
            N = tuple(-out) if side > 0 else tuple(out)
            net_quad(net, a + o, b + o, Vector((a.x, a.y, top(ua) - 0.05)) + o, Vector((b.x, b.y, top(ub) - 0.05)) + o,
                     nu, 7, 0.07, C["white"], C["snowb"], N)
        # the shell (invisible): a slab 0.12-0.2 out from the net, from under the ice to over the net's top
        i0, i1, o0, o1 = a + out * 0.12, b + out * 0.12, a + out * 0.20, b + out * 0.20
        ta, tb = top(ua) + 0.16, top(ub) + 0.16
        pts = [(i0.x, i0.y), (i1.x, i1.y), (o1.x, o1.y), (o0.x, o0.y)]
        zs = [ta, tb, tb, ta]
        z0 = -0.05
        # sides
        cen = (sum(p[0] for p in pts) / 4, sum(p[1] for p in pts) / 4, (ta + tb) / 4)
        for m in range(4):
            p, q_ = pts[m], pts[(m + 1) % 4]
            shell.face([(p[0], p[1], z0), (q_[0], q_[1], z0), (q_[0], q_[1], zs[(m + 1) % 4]), (p[0], p[1], zs[m])], "4d4d52", away=cen)
        shell.face([(p[0], p[1], zz) for p, zz in zip(pts, zs)], "4d4d52", hint=(0, 0, 1))
        shell.face([(p[0], p[1], z0) for p in pts], "4d4d52", hint=(0, 0, -1))
    # the net's roof (sloping back), both ways
    rpoly = [(X(u), y, top(u) - 0.05) for (u, y) in poly]
    for side, dz in ((1, 0.0), (-1, 0.025)):
        Nr = (0, 0, -1) if side > 0 else (0, 0, 1)
        o = Vector((0, 0, dz))
        # the roof as two quads (front rectangle to u=2.3, back trapezoid)
        p = [Vector(v) + o for v in rpoly]
        net_quad(net, p[0], p[5], p[1], p[4], 20, 3, 0.07, C["white"], C["white"], Nr)
        net_quad(net, p[1], p[4], p[2], p[3], 15, 2, 0.07, C["white"], C["white"], Nr)
    # the shell's lid, sloping with the roof, over the walls' tops
    lid = [(u, y) for (u, y) in [(-0.02, -MHW - 0.72), (2.4, -MHW - 0.72), (GD + 0.22, -MHW + 1.42), (GD + 0.22, MHW - 1.42), (2.4, MHW + 0.72), (-0.02, MHW + 0.72)]]
    lo = [(X(u), y, top(u) + 0.12) for (u, y) in lid]
    hi = [(X(u), y, top(u) + 0.22) for (u, y) in lid]
    shell.face(hi, "4d4d52", hint=(0, 0, 1))
    shell.face(lo, "4d4d52", hint=(0, 0, -1))
    for m in range(len(lid)):
        k = (m + 1) % len(lid)
        shell.face([lo[m], lo[k], hi[k], hi[m]], "4d4d52", away=(X(GD / 2), 0, top(GD / 2) + 0.17))
    # the header over the mouth: nothing gets in above the crossbar
    b2(shell, *sorted((X(-0.05), X(0.1))), -MHW - 0.66, MHW + 0.66, GH, top(0) + 0.15, "4d4d52")
    built(shell, "COL_FootballIceGoalShell_%s" % nm)
    built(net, "DECO_FootballIceGoalNet_%s" % nm)

    # the frame: a crossbar over the mouth, rails along the roof's edges, a base tube on the ice round the net's foot
    T = TMB(frame)
    yb = MHW + 0.5
    xa = X(0.0)
    # crossbar (an octagonal tube along Y) and the two top rails back from its ends
    ring = [(0.24 * math.cos(2 * math.pi * k / 8), 0.24 * math.sin(2 * math.pi * k / 8)) for k in range(8)]
    zc = top(0) + 0.02
    for k in range(8):
        m = (k + 1) % 8
        frame.face([(xa + ring[k][0], -yb - 0.24, zc + ring[k][1]), (xa + ring[m][0], -yb - 0.24, zc + ring[m][1]),
                    (xa + ring[m][0], yb + 0.24, zc + ring[m][1]), (xa + ring[k][0], yb + 0.24, zc + ring[k][1])], col, away=(xa, 0, zc))
    for sy in (-1, 1):
        frame.face([(xa + p[0], sy * (yb + 0.24), zc + p[1]) for p in ring], col, hint=(0, sy, 0))
    for k in range(len(poly) - 1):
        (ua, ya), (ub, yb_) = poly[k], poly[k + 1]
        if k in (0, 4):
            beam(frame, (X(ua) + (s * 0.24 if k == 0 else 0), ya, top(ua) - 0.02), (X(ub), yb_, top(ub) - 0.02), 0.16, col)
        zt = 0.10 + 0.012 * (k % 2)
        beam(frame, (X(ua), ya, zt), (X(ub), yb_, zt), 0.2, col if k != 2 else C["white"], h=0.24)
    # the back corners' uprights
    for (u, y) in poly[1:5]:
        beam(frame, (X(u), y, -0.05), (X(u), y, top(u) - 0.02), 0.12, C["white"])
    # frost: icicles under the crossbar and rime heaped at the net's foot
    fr = random.Random(11 if s < 0 else 13)
    y = -yb + 0.3
    while y < yb - 0.3:
        L = fr.uniform(0.15, 0.55)
        w = fr.uniform(0.07, 0.13)
        zt = zc - 0.20
        cx = xa + fr.uniform(-0.08, 0.08)
        frame.face([(cx - w, y - w, zt), (cx + w, y - w, zt), (cx, y, zt - L)], C["ice"], away=(cx, y, zt - L / 3 + 0.01))
        frame.face([(cx + w, y - w, zt), (cx + w, y + w, zt), (cx, y, zt - L)], C["ice"], away=(cx, y, zt - L / 3 + 0.01))
        frame.face([(cx + w, y + w, zt), (cx - w, y + w, zt), (cx, y, zt - L)], C["ice"], away=(cx, y, zt - L / 3 + 0.01))
        frame.face([(cx - w, y + w, zt), (cx - w, y - w, zt), (cx, y, zt - L)], C["ice"], away=(cx, y, zt - L / 3 + 0.01))
        y += fr.uniform(0.35, 0.8)
    for (u, y) in poly[1:5]:
        cx, cy = X(u) + s * 0.25, y + (0.25 if y < 0 else -0.25) * 0
        cyl(frame, cx, cy, -0.02, 0.35, 0.55, 0.15, 6, C["snowb"], bottom=False, rot=fr.uniform(0, 1))
    built(frame, "DECO_FootballIceGoalFrame_%s" % nm)


# ================================================================ the fjord: ice sheet, open lead, sea, cliffs
def shore(x, side):
    if side > 0:
        s = 100 + 8 * math.sin(x / 70) + 5 * math.sin(x / 23 + 1.0)
    else:
        s = 124 + 9 * math.sin(x / 60 + 2.0) + 4 * math.sin(x / 19)
    if x > 330:
        s *= max(0.0, (560 - x) / 230)
    if x < -420:
        s += (-420 - x) * 0.55
    return s


def H(x, y):
    side = 1 if y >= 0 else -1
    d = abs(y) - shore(x, side)
    if d <= 0:
        return -3.0
    shelf = 34.0 if side > 0 else 14.0
    if x > 330:
        shelf *= max(0.2, (560 - x) / 230)
    z = -3.0 + 4.5 * ss(0, 7, d)
    top = 95 + 35 * math.sin(x / 130 + side) + 22 * math.sin(x / 41 + 2 * side) + 14 * noise.noise(Vector((x / 60, y / 60, 3.0)))
    if x < -420:
        top *= max(0.18, 1 - (-420 - x) / 380)
    if x > 380:
        top += (x - 380) * 0.3
    rise = ss(shelf, shelf + 45, d) ** 1.25
    rough = noise.noise(Vector((x / 25, y / 25, 1.0))) * 9 + noise.noise(Vector((x / 9, y / 9, 5.0))) * 3
    z += top * rise + rough * rise
    z += 60 * ss(shelf + 90, shelf + 220, d)
    return z


LEAD = (-820.0, 46.0, -112.0, -80.0)   # the icebreaker's channel: x0, x1 (its round end), y0, y1


def lead_outline():
    x0, x1, y0, y1 = LEAD
    r = (y1 - y0) / 2
    cy = (y0 + y1) / 2
    pts = [(x0, y1), (x1 - r, y1)]
    for k in range(1, 12):
        a = math.pi / 2 - math.pi * k / 12
        pts.append((x1 - r + r * math.cos(a), cy + r * math.sin(a)))
    pts += [(x1 - r, y0), (x0, y0)]
    return pts


def fjord():
    # The ice sheet: a big rectangle with the lead cut into its south side and the rink cut out of its middle.
    XA, XB, YA, YB = -820.0, 560.0, -165.0, 150.0
    lead = lead_outline()
    # walk: south-west corner, east, north, west, then down the west edge into the lead's mouth and round it
    outline = [(XA, YA), (XB, YA), (XB, YB), (XA, YB)] + [lead[0]] + lead[1:-1] + [lead[-1]]
    outline = F.ccw(outline)
    rink_hole = rr(-BT)
    verts = [Vector(p) for p in outline]
    faces = [list(range(len(outline)))]
    edges = []
    base = len(verts)
    verts.extend(Vector(p) for p in rink_hole)
    for i in range(len(rink_hole)):
        edges.append((base + i, base + (i + 1) % len(rink_hole)))
    fr = random.Random(5)
    zmap = {}
    count = 0
    while count < 900:
        x, y = fr.uniform(XA + 5, XB - 5), fr.uniform(YA + 5, YB - 5)
        if inside_rr(x, y, -BT - 22):
            continue
        if pip(x, y, lead) or (LEAD[2] - 5 < y < LEAD[3] + 5 and x < LEAD[1] + 5):
            continue
        verts.append(Vector((x, y)))
        count += 1
    vc, ed, fc, ov, oe, of = delaunay_2d_cdt(verts, edges, faces, 5, 1e-5)

    def z_of(p):
        x, y = p.x, p.y
        if inside_rr(x, y, -BT - 20) or abs(x - XA) < 0.1 or abs(x - XB) < 0.1 or abs(y - YA) < 0.1 or abs(y - YB) < 0.1:
            return FJ
        if any((p - Vector(q)).length < 0.05 for q in lead):
            return FJ
        # snow drifts: a little up, never down
        return FJ + max(0.0, noise.noise(Vector((x / 40, y / 40, 7.0)))) * 0.5
    mb = A.MB()
    for f, orig in zip(fc, of):
        if 0 not in orig:
            continue
        pts = [vc[i] for i in f]
        cx = sum(p.x for p in pts) / len(pts)
        cy = sum(p.y for p in pts) / len(pts)
        if inside_rr(cx, cy, -BT):
            continue
        n1 = noise.noise(Vector((cx / 55, cy / 55, 2.0)))
        n2 = noise.noise(Vector((cx / 13, cy / 13, 4.0)))
        col = C["snow"] if n1 > 0.05 else (C["snow2"] if n1 > -0.2 else (C["snowb"] if n2 > -0.1 else C["ice"]))
        tri = [(p.x, p.y, z_of(p)) for p in pts]
        if len(tri) == 3:
            mb.face(tri, col, hint=(0, 0, 1))
        else:
            for t in MG.tessellate_polygon([[Vector(q) for q in tri]]):
                mb.face([tri[k] for k in t], col, hint=(0, 0, 1))
    # the sheet's edges: a skirt down under the water along the outline (the lead, the open sea west and the shores)
    o = outline
    for i in range(len(o)):
        a, b = o[i], o[(i + 1) % len(o)]
        mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        # outward normal of a ccw outline is to the right of travel
        nx, ny = (b[1] - a[1]), -(b[0] - a[0])
        mb.face([(a[0], a[1], FJ), (b[0], b[1], FJ), (b[0], b[1], -1.6), (a[0], a[1], -1.6)], C["ice2"], hint=(nx, ny, 0))
    built(mb, "DECO_FootballIceFjord")

    # The sea: one plane well under everything, out to the horizon.
    mb = A.MB()
    mb.face([(-3000, -3000, SEA), (3000, -3000, SEA), (3000, 3000, SEA), (-3000, 3000, SEA)], "1a2e4d", hint=(0, 0, 1))
    built(mb, "WATER_FootballIceSea")

    # Broken floes in the lead, tilted a little, their bottoms under the water.
    mb = A.MB()
    placed = []
    for k in range(70):
        x = fr.uniform(-700, 30)
        y = fr.uniform(LEAD[2] + 2, LEAD[3] - 2)
        if -50 < x < 45 and -106 < y < -86:
            continue  # the ship lies there
        r = fr.uniform(1.0, 4.5)
        if any(math.hypot(x - px, y - py) < r + pr + 0.5 for (px, py, pr) in placed):
            continue
        placed.append((x, y, r))
        n = fr.randint(5, 7)
        pts = [(x + r * fr.uniform(0.6, 1.0) * math.cos(2 * math.pi * i / n + k), y + r * fr.uniform(0.6, 1.0) * math.sin(2 * math.pi * i / n + k))
               for i in range(n)]
        pprism(mb, pts, SEA - 0.3, SEA + fr.uniform(0.12, 0.3), C["ice2"], top=fr.choice([C["snow"], C["ice"], C["snowb"]]), bottom=False)
    built(mb, "DECO_FootballIceFloes")

    # The cliffs and mountains on both sides and the fjord's head: one terrain, snow on the flat, rock on the steep.
    xs = [-900 + 20 * i for i in range(91)]
    ys = sorted(set([-360 + 18 * k for k in range(11)] + [-170 + 3.5 * k for k in range(19)] + [-105 + 19 * k for k in range(10)]
                    + [85 + 3.5 * k for k in range(23)] + [165 + 18 * k for k in range(12)]))
    ys = [y for y in ys if -360 <= y <= 363]
    Z = [[H(x, y) for x in xs] for y in ys]
    mb = A.MB()
    for j in range(len(ys) - 1):
        for i in range(len(xs) - 1):
            zz = (Z[j][i], Z[j][i + 1], Z[j + 1][i + 1], Z[j + 1][i])
            if max(zz) < FJ - 0.4:
                continue
            p = [(xs[i], ys[j], zz[0]), (xs[i + 1], ys[j], zz[1]), (xs[i + 1], ys[j + 1], zz[2]), (xs[i], ys[j + 1], zz[3])]
            for t in ((0, 1, 2), (0, 2, 3)):
                q = [Vector(p[k]) for k in t]
                nrm = (q[1] - q[0]).cross(q[2] - q[0])
                if nrm.length < 1e-9:
                    continue
                nrm.normalize()
                zc = sum(v.z for v in q) / 3
                xc = sum(v.x for v in q) / 3
                yc = sum(v.y for v in q) / 3
                nz = abs(nrm.z)
                rn = noise.noise(Vector((xc / 30, yc / 30, zc / 30)))
                if zc < -0.2:
                    col = C["rock4"]
                elif xc > 470 and zc < 70 and nz > 0.5:
                    col = C["ice"] if rn > -0.1 else C["ice2"]      # the glacier at the fjord's head
                elif nz > 0.62 or zc > 165:
                    col = C["snow"] if rn > -0.25 else C["snowb"]
                elif nz > 0.45:
                    col = C["snow2"] if rn > -0.15 else C["rock3"]
                else:
                    streak = noise.noise(Vector((xc / 14, yc / 14, zc / 6)))
                    col = C["snowb"] if streak > 0.35 else [C["rock1"], C["rock2"], C["rock3"]][int((rn + 1) * 1.5) % 3]
                mb.face([tuple(v) for v in q], col, hint=(0, 0, 1))
    built(mb, "DECO_FootballIceCliffs")

    # Pressure ridges: jumbled slabs pushed up across the ice, and long snow drifts.
    mb = A.MB()
    for (x0, y0, x1, y1) in ((-260, -70, -235, 70), (300, -60, 280, 75), (-470, -120, -455, 40), (170, 70, 210, 95)):
        n = 26
        for k in range(n):
            t = k / (n - 1)
            x, y = x0 + (x1 - x0) * t + fr.uniform(-2, 2), y0 + (y1 - y0) * t + fr.uniform(-2, 2)
            if LEAD[2] - 3 < y < LEAD[3] + 3 and x < LEAD[1] + 3:
                continue
            w, l, h = fr.uniform(0.8, 2.0), fr.uniform(2, 5), fr.uniform(1.0, 3.2)
            T = TMB(mb, (x, y, FJ - 0.3), fr.uniform(0, 180))
            # a slab leaning over: its top edge pushed sideways
            lean = fr.uniform(-0.8, 0.8)
            bot = [(-l / 2, -w / 2), (l / 2, -w / 2), (l / 2, w / 2), (-l / 2, w / 2)]
            topp = [(px * 0.85, py * 0.6 + lean) for (px, py) in bot]
            for m in range(4):
                a, b_ = bot[m], bot[(m + 1) % 4]
                c_, d_ = topp[(m + 1) % 4], topp[m]
                T.face([(a[0], a[1], 0), (b_[0], b_[1], 0), (c_[0], c_[1], h), (d_[0], d_[1], h)],
                       C["ice2"] if m % 2 else C["ice3"] if fr.random() < 0.25 else C["ice"], away=(0, lean / 2, h / 2))
            T.face([(p[0], p[1], h) for p in topp], C["snow"], hint=(0, 0, 1))
    built(mb, "DECO_FootballIceRidges")


# ================================================================ the icebreaker (80 x 18 x 25 over the water)
SHIP_O = (-6.0, -96.0, SEA)


def ship(lamps):
    mb = A.MB()
    T = TMB(mb, SHIP_O)
    L = TMB(lamps, SHIP_O)
    st = [(-40, 7.0, 7.6, -1.2), (-38.5, 8.3, 7.4, -4.4), (-31, 9.0, 7.1, -5.5), (-12, 9.0, 7.0, -5.5), (10, 9.0, 7.2, -5.5),
          (22, 8.6, 7.6, -5.2), (29, 7.2, 8.2, -4.2), (34, 5.0, 8.8, -2.4), (37.5, 2.6, 9.3, 0.4), (40, 0.35, 9.6, 3.6)]

    def ring(x, b, zd, zk):
        prof = [(-b, zd), (-b, zd - 0.7), (-b * 0.995, 2.6), (-b * 0.96, -1.1), (-b * 0.72, zk * 0.85), (0.0, zk)]
        prof = [(y, max(z, zk)) for (y, z) in prof]
        right = [(-y, z) for (y, z) in reversed(prof[:-1])]
        return [(x, y, z) for (y, z) in prof + right]
    cols = [C["white"], C["hull"], C["hull2"], C["hull_low"], C["hull_low"], C["hull_low"], C["hull_low"], C["hull2"], C["hull"], C["white"]]
    rings = [ring(*s) for s in st]
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(len(r0) - 1):
            # the white sheer strake turns red at the bow's ice knife: a stripe of white run diagonally up the bow
            col = cols[i]
            if k >= 6 and i in (1, 8):
                col = C["white"]
            T.face([r0[i], r0[i + 1], r1[i + 1], r1[i]], col, away=(st[k][0], 0, 1.0))
    T.face(rings[0], C["hull"], hint=(-1, 0, 0))
    T.face(rings[-1], C["hull"], hint=(1, 0, 0))
    # the deck between the deck edges
    for k in range(len(st) - 1):
        (xa, ba, za, _), (xb, bb, zb, _) = st[k], st[k + 1]
        T.face([(xa, -ba, za), (xb, -bb, zb), (xb, bb, zb), (xa, ba, za)], C["deck"], hint=(0, 0, 1))
    # rails along the deck edges
    for k in range(len(st) - 1):
        (xa, ba, za, _), (xb, bb, zb, _) = st[k], st[k + 1]
        for sy in (-1, 1):
            beam(T, (xa, sy * (ba - 0.15), za + 1.0), (xb, sy * (bb - 0.15), zb + 1.0), 0.09, C["white"])
            if k % 1 == 0:
                beam(T, (xa, sy * (ba - 0.15), za - 0.02), (xa, sy * (ba - 0.15), za + 1.0), 0.07, C["white"])
    # superstructure: three white decks, the bridge with wings on top
    b2(T, -12, 12, -7.6, 7.6, 6.6, 10.0, C["super"], top=C["super_top"], skip=("-z",))
    b2(T, -8, 11, -6.8, 6.8, 10.0, 13.0, C["super"], top=C["super_top"], skip=("-z",))
    b2(T, 1, 10.5, -6.2, 6.2, 13.0, 16.0, C["super"], top=C["super_top"], skip=("-z",))
    b2(T, 6.2, 9.6, -9.4, 9.4, 14.0, 15.4, C["super"], top=C["super_top"])
    # dark glass all round the bridge, windows down the decks (some lit)
    wr = random.Random(3)
    for (x0, x1, yb, z0, z1, step) in ((-11.4, 11.4, 7.6, 8.2, 9.2, 1.6), (-7.4, 10.4, 6.8, 11.2, 12.2, 1.6)):
        x = x0
        while x + 0.9 < x1:
            for sy in (-1, 1):
                lit = wr.random() < 0.55
                tgt = L if lit else T
                y = sy * (yb + 0.03)
                tgt.face([(x, y, z0), (x + 0.9, y, z0), (x + 0.9, y, z1), (x, y, z1)], C["window"] if lit else C["glassd"], hint=(0, sy, 0))
            x += step
    for sy in (-1, 1):
        T.face([(1.4, sy * 6.23, 14.3), (10.2, sy * 6.23, 14.3), (10.2, sy * 6.23, 15.5), (1.4, sy * 6.23, 15.5)], C["glassd"], hint=(0, sy, 0))
    T.face([(10.53, -6.0, 14.2), (10.53, 6.0, 14.2), (10.53, 6.0, 15.6), (10.53, -6.0, 15.6)], C["glassd"], hint=(1, 0, 0))
    L.face([(11.03, -6.6, 11.6), (11.03, 6.6, 11.6), (11.03, 6.6, 12.4), (11.03, -6.6, 12.4)], C["window"], hint=(1, 0, 0))
    # navigation lights on the wing ends: red to port (+Y here is port: the bow points +X), green to starboard
    b2(L, 7.6, 8.2, 9.42, 9.6, 14.6, 15.0, "e63326")
    b2(L, 7.6, 8.2, -9.6, -9.42, 14.6, 15.0, "3e8a48")
    # the funnel: an oval stack, red with a yellow band and a black top, hollow at the top
    FT = TMB(mb, (SHIP_O[0] - 4.0, SHIP_O[1], SHIP_O[2]), 0, (1.35, 1.0, 1.0))
    prof = [(2.1, 12.9), (2.1, 19.4), (2.05, 20.8), (2.0, 21.6), (1.95, 24.0), (1.75, 24.0), (1.75, 23.4)]
    revolve(FT, prof, 14, [C["hull"], C["funnel_band"], C["white"], C["black"], C["black"], C["black"]])
    ring_ = [(1.75 * math.cos(2 * math.pi * i / 14), 1.75 * math.sin(2 * math.pi * i / 14), 23.4) for i in range(14)]
    FT.face(ring_, "121214", hint=(0, 0, 1))
    # the mast: a tripod on the bridge roof, a yard, the radar platform
    for (dx, dy) in ((0.9, 0), (-0.6, 1.0), (-0.6, -1.0)):
        beam(T, (6.0 + dx, dy, 15.98), (6.0, 0, 23.5), 0.22, C["super"])
    beam(T, (6.0, -2.6, 21.6), (6.0, 2.6, 21.6), 0.14, C["super"])
    b2(T, 5.0, 7.0, -1.0, 1.0, 19.0, 19.2, C["steel"])
    b2(L, 5.85, 6.15, -0.15, 0.15, 23.5, 23.8, C["lamp"])
    # cranes: one forward, one aft, yellow
    for (cx, dirx) in ((22.0, 1), (-17.0, -1)):
        zdeck = 7.6 if cx > 0 else 7.1
        cyl(T, cx, 0, zdeck - 0.2, zdeck + 2.6, 0.8, 0.7, 10, C["yellow"])
        b2(T, cx - 1.0, cx + 1.0, -1.0, 1.0, zdeck + 2.6, zdeck + 4.2, C["yellow"], top=C["white"])
        beam(T, (cx + dirx * 0.6, 0.6, zdeck + 3.4), (cx + dirx * 10.5, 3.2, zdeck + 9.0), 0.45, C["yellow"])
        beam(T, (cx + dirx * 10.5, 3.2, zdeck + 9.0), (cx + dirx * 10.5, 3.2, zdeck + 5.6), 0.05, C["black"])
        b2(T, cx + dirx * 10.5 - 0.3, cx + dirx * 10.5 + 0.3, 2.9, 3.5, zdeck + 5.1, zdeck + 5.6, C["black"])
    # the helideck over the stern: a platform on legs, H in a yellow ring
    hz = 10.2
    b2(T, -39.5, -25.0, -8.4, 8.4, hz, hz + 0.3, C["steel_d"], top="3a444f")
    for (x, y) in ((-38.5, -7.4), (-38.5, 7.4), (-26.0, -7.4), (-26.0, 7.4)):
        b2(T, x - 0.2, x + 0.2, y - 0.2, y + 0.2, 7.2, hz, C["steel_d"], skip=("-z", "+z"))
    hx0, hy0 = -32.2, 0.0
    for (x0, x1, y0, y1) in ((-34.2, -33.4, -2.4, 2.4), (-31.0, -30.2, -2.4, 2.4), (-33.4, -31.0, -0.4, 0.4)):
        b2(T, x0, x1, y0, y1, hz + 0.3, hz + 0.33, C["white"], skip=("-z",))
    for i in range(24):
        a0, a1 = 2 * math.pi * i / 24, 2 * math.pi * (i + 1) / 24
        p = [(hx0 + r * math.cos(a), hy0 + r * math.sin(a), hz + 0.33) for (r, a) in ((5.4, a0), (5.4, a1), (5.9, a1), (5.9, a0))]
        T.face(p, C["yellow"], hint=(0, 0, 1))
    # lifeboats: orange covered boats in davits on each side of the first deck
    for sy in (-1, 1):
        y = sy * 8.6
        for x0 in (-10.5, -4.0):
            revolve(TMB(mb, T.p((x0 + 2.6, y, 10.6)), 0, (2.6, 1.0, 1.0)), [(0.0, 0.0), (0.9, 0.2), (1.0, 0.9), (0.6, 1.5), (0.0, 1.6)], 8,
                    [C["orange"], C["orange"], C["white"], C["white"]])
            for dx in (0.4, 4.8):
                beam(T, (x0 + dx, sy * 7.5, 10.0), (x0 + dx, y, 12.6), 0.14, C["steel"])
    # the gangway down to the ice (toward the rink) and mooring lines to bollards on the ice
    beam(T, (-1.0, 9.2, 7.0), (-7.0, 17.6, 0.62), 0.9, C["steel"], h=0.12)
    lines = [((33.0, 6.0, 8.6), (42.0, 18.5)), ((24.0, 8.4, 7.8), (24.0, 19.0)), ((-34.0, 8.0, 7.6), (-42.0, 18.5)), ((-26.0, 8.8, 7.2), (-24.0, 19.0))]
    for (p0, (bx_, by_)) in lines:
        beam(T, p0, (bx_, by_, FJ - SEA + 0.7), 0.1, "c8b88c")
        cyl(T, bx_, by_, FJ - SEA - 0.02, FJ - SEA + 0.75, 0.32, 0.26, 8, C["black"], bottom=False)
        cyl(T, bx_, by_, FJ - SEA + 0.75, FJ - SEA + 0.85, 0.42, 0.42, 8, C["black"])
    built(mb, "DECO_FootballIceShip")

    # The radar bar (turns) and the searchlight (sweeps the rink), each its own object turning about its own origin.
    rp = T.p((6.0, 0.0, 19.2))
    rb = A.MB()
    b2(rb, -0.25, 0.25, -0.25, 0.25, 0.0, 0.5, C["steel"], skip=("-z",))
    b2(rb, -0.3, 0.3, -2.4, 2.4, 0.5, 0.8, C["white"], top=C["steel"])
    built(rb, "DECO_FootballIceRadar", loc=rp)
    sp = T.p((9.6, 0.0, 16.0))
    sb = A.MB()
    cyl(sb, 0, 0, 0.0, 0.7, 0.38, 0.32, 10, C["steel_d"], bottom=False)
    # the yoke: a plate each side of the drum
    b2(sb, 0.6, 0.7, -0.12, 0.12, 0.6, 1.6, C["steel_d"])
    b2(sb, -0.7, -0.6, -0.12, 0.12, 0.6, 1.6, C["steel_d"])
    # the drum along +Y (toward the rink) with its lens at the front
    n = 12
    yb0, yb1 = -0.55, 0.6
    rr_ = 0.55
    for k in range(n):
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        sb.face([(rr_ * math.cos(a0), yb0, 1.25 + rr_ * math.sin(a0)), (rr_ * math.cos(a1), yb0, 1.25 + rr_ * math.sin(a1)),
                 (rr_ * math.cos(a1), yb1, 1.25 + rr_ * math.sin(a1)), (rr_ * math.cos(a0), yb1, 1.25 + rr_ * math.sin(a0))], C["steel"],
                away=(0, (yb0 + yb1) / 2, 1.25))
    sb.face([(rr_ * math.cos(2 * math.pi * k / n), yb0, 1.25 + rr_ * math.sin(2 * math.pi * k / n)) for k in range(n)], C["steel_d"], hint=(0, -1, 0))
    sl = built(sb, "DECO_FootballIceSearchlight", loc=sp)
    lb = A.MB()
    lb.face([(0.47 * math.cos(2 * math.pi * k / n), yb1 + 0.02, 1.25 + 0.47 * math.sin(2 * math.pi * k / n)) for k in range(n)], C["lamp"], hint=(0, 1, 0))
    built(lb, "DECO_FootballIceSearchlightLens", parent=sl)
    A.mk("MK_SHIP_SMOKE", FT.p((0, 0, 24.2)))
    INFO["ship"] = {"origin": SHIP_O, "radar": list(rp), "searchlight": list(sp)}


# ================================================================ the fishing village, huts on the ice
def hut(mb, win, o, rot, wall, stilts=0.0, scale=(1, 1, 1)):
    """A rorbu: 4 x 4 m, walls to 2.6 m, a gable roof to 4 m under snow, a chimney, lit windows (into win).
    Scaled up it is a sea house (warehouse) on the waterline."""
    T, W = TMB(mb, o, rot, scale), TMB(win, o, rot, scale)
    stilts /= scale[2]
    trim = "f0e6d0" if wall != "f0e6d0" else "9e402e"
    # plinth / stilts down to the ground
    if stilts > 0:
        for (x, y) in ((-1.7, -1.7), (1.7, -1.7), (-1.7, 1.7), (1.7, 1.7), (0, -1.7), (0, 1.7)):
            b2(T, x - 0.12, x + 0.12, y - 0.12, y + 0.12, -stilts, 0.02, C["wood_d"], skip=("-z", "+z"))
        b2(T, -1.95, 1.95, -1.95, 1.95, -0.18, 0.02, C["wood_d"], skip=())
    else:
        b2(T, -1.95, 1.95, -1.95, 1.95, -1.6, 0.02, C["plinth"], skip=("-z",))
    # walls (the box), the gables
    b2(T, -1.8, 1.8, -1.8, 1.8, 0.02, 2.6, wall, skip=("-z", "+z"))
    for sx in (-1, 1):
        T.face([(sx * 1.8, -1.8, 2.6), (sx * 1.8, 1.8, 2.6), (sx * 1.8, 0, 3.75)], wall, hint=(sx, 0, 0))
    # corner boards (trim) proud of the walls
    for (x, y) in ((-1.8, -1.8), (1.8, -1.8), (-1.8, 1.8), (1.8, 1.8)):
        b2(T, x - 0.09, x + 0.09, y - 0.09, y + 0.09, 0.02, 2.62, trim, skip=("-z",))
    # roof: two slabs from the ridge to past the eaves, snow on top, dark under
    for sy in (-1, 1):
        a = (-2.15, 0.0, 3.95)
        p = [(-2.15, 0.0, 3.95), (2.15, 0.0, 3.95), (2.15, sy * 2.25, 2.35), (-2.15, sy * 2.25, 2.35)]
        q = [(x, y, z - 0.22) for (x, y, z) in p]
        T.face(p, C["snow"], hint=(0, sy, 1))
        T.face(q, "38261a", hint=(0, -sy, -1))
        T.face([p[2], p[3], q[3], q[2]], trim, hint=(0, sy, -0.2))
        for m in (0, 1):
            pa, pb = (p[0], p[3]) if m == 0 else (p[1], p[2])
            qa, qb = (q[0], q[3]) if m == 0 else (q[1], q[2])
            T.face([pa, pb, qb, qa], trim, hint=(-1 if m == 0 else 1, 0, 0))
    # icicles along the eaves
    for sy in (-1, 1):
        x = -1.9
        while x < 1.9:
            L = 0.15 + 0.3 * abs(math.sin(x * 7.3 + sy))
            T.face([(x, sy * 2.2, 2.2), (x + 0.16, sy * 2.2, 2.2), (x + 0.08, sy * 2.15, 2.2 - L)], C["ice"], hint=(0, sy, 0))
            x += 0.38
    # chimney, snow-capped
    b2(T, 0.8, 1.3, 0.5, 1.0, 2.9, 4.55, "8f4230", skip=("-z",))
    b2(T, 0.74, 1.36, 0.44, 1.06, 4.55, 4.7, C["snow"])
    chimney = T.p((1.05, 0.75, 4.75))
    # door and windows on the front (-Y), windows on the sides
    b2(T, -0.45, 0.45, -1.86, -1.8, 0.02, 2.0, "38261a", skip=("+y",))
    W.face([(0.8, -1.83, 1.1), (1.5, -1.83, 1.1), (1.5, -1.83, 1.9), (0.8, -1.83, 1.9)], C["window"], hint=(0, -1, 0))
    W.face([(-1.5, -1.83, 1.1), (-0.8, -1.83, 1.1), (-0.8, -1.83, 1.9), (-1.5, -1.83, 1.9)], C["window"], hint=(0, -1, 0))
    for sx in (-1, 1):
        W.face([(sx * 1.83, -0.5, 1.1), (sx * 1.83, 0.5, 1.1), (sx * 1.83, 0.5, 1.9), (sx * 1.83, -0.5, 1.9)], C["window"], hint=(sx, 0, 0))
    # window frames (white, proud of the wall, behind the glass)
    for (x0, x1) in ((0.72, 1.58), (-1.58, -0.72)):
        b2(T, x0, x1, -1.82, -1.81, 1.02, 1.98, trim, skip=("+y",))
    # the step and a snow drift at the door
    b2(T, -0.7, 0.7, -2.4, -1.8, 0.02, 0.22, C["wood_l"], skip=("-z", "+y"))
    return chimney


def ice_hut(mb, o, rot, wall):
    """A small ice-fishing shed on skids with its hole, a stool and a bucket."""
    T = TMB(mb, o, rot)
    for y in (-0.7, 0.7):
        b2(T, -1.3, 1.3, y - 0.08, y + 0.08, -0.01, 0.12, C["wood_d"], skip=("-z",))
    def under(y):
        return 2.1 - 0.2 * (y + 1.0) + 0.02
    corners = [(-1.15, -0.85), (1.15, -0.85), (1.15, 0.85), (-1.15, 0.85)]
    for m in range(4):
        (xa, ya), (xb, yb) = corners[m], corners[(m + 1) % 4]
        T.face([(xa, ya, 0.12), (xb, yb, 0.12), (xb, yb, under(yb)), (xa, ya, under(ya))], wall, away=(0, 0, 1.0))
    T.face([(-1.3, -1.0, 2.25), (1.3, -1.0, 2.25), (1.3, 1.0, 1.85), (-1.3, 1.0, 1.85)], C["snow"], hint=(0, 0.2, 1))
    T.face([(-1.3, -1.0, 2.1), (1.3, -1.0, 2.1), (1.3, 1.0, 1.7), (-1.3, 1.0, 1.7)], "38261a", hint=(0, -0.2, -1))
    for (p, q, h) in (((-1.3, -1.0), (1.3, -1.0), (0, -1, 0)), ((1.3, 1.0), (-1.3, 1.0), (0, 1, 0))):
        zt = 2.25 if p[1] < 0 else 1.85
        T.face([(p[0], p[1], zt - 0.15), (q[0], q[1], zt - 0.15), (q[0], q[1], zt), (p[0], p[1], zt)], "f0e6d0", hint=h)
    for sx in (-1, 1):
        T.face([(sx * 1.3, -1.0, 2.1), (sx * 1.3, 1.0, 1.7), (sx * 1.3, 1.0, 1.85), (sx * 1.3, -1.0, 2.25)], "f0e6d0", hint=(sx, 0, 0))
    b2(T, -0.35, 0.35, -0.9, -0.85, 0.15, 1.7, "38261a", skip=("+y",))
    # the hole in the ice (dark water, 3 cm up), a stool and a bucket beside it
    T.face([(1.9 + 0.45 * math.cos(2 * math.pi * k / 10), -1.5 + 0.45 * math.sin(2 * math.pi * k / 10), 0.03) for k in range(10)], "1a2e4d", hint=(0, 0, 1))
    cyl(T, 2.7, -0.7, -0.01, 0.45, 0.2, 0.2, 6, C["wood_l"], bottom=False)
    cyl(T, 1.2, -1.9, -0.01, 0.4, 0.2, 0.24, 8, "264cb2", bottom=False)


def person(mb, x, y, z, facing, lod=1):
    """A fan on the stand (the shared spectator, crowd_lib): a winter jacket, a bobble hat for most, the scarf in the
    colour of the end they back, turned to the rink."""
    look = CL.look(rnd, shirts=JACKETS, skins=(C["skin"], "c66a3d", "9c4f32"), pants=("16223a", "2a2a2e", "4a4d55"),
                   shoes=("2a2a2e", "38261a"), hat=(HATS if rnd.random() < 0.7 else None), scarf=(RED if x < 0 else BLUE))
    CL.spectator(mb, x, y, z, rnd=rnd, look_at=(x * 0.6, 0.0), lod=lod, look=look,
                 pose=rnd.choice(("stand", "stand", "clap", "cheer", "wave")))


def stands():
    mbs, mbc = A.MB(), A.MB()
    for sy in (1, -1):
        for k in range(3):
            y0, y1 = sorted((sy * (HY + BT + 1.9 + 1.5 * k), sy * (HY + BT + 3.4 + 1.5 * k)))
            top = FJ + 0.5 + 0.55 * k
            back = () if k == 2 else (("+y",) if sy > 0 else ("-y",))
            b2(mbs, -36, 36, y0, y1, FJ - 0.02, top, C["wood_d"], top=C["wood"], skip=("-z",) + back)
            x = -35.4
            while x <= 35.4:
                if abs(x) > 1.2 and rnd.random() < 0.62:
                    person(mbc, x + rnd.uniform(-0.1, 0.1), sy * (HY + BT + 2.6 + 1.5 * k), top, -sy, lod=1 if k == 0 else 2)
                x += 1.1
        # a roof of corrugated sheet over them on posts, snow along its top
        yb = sy * (HY + BT + 6.7)
        for x in range(-36, 37, 8):
            b2(mbs, x - 0.12, x + 0.12, yb - 0.32, yb - 0.08, FJ - 0.02, 5.2, C["steel_d"], skip=("-z",))
        yf = sy * (HY + BT + 1.6)
        p = [(-37, yf, 4.7), (37, yf, 4.7), (37, yb + sy * 0.4, 5.6), (-37, yb + sy * 0.4, 5.6)]
        mbs.face(p, C["snow"], hint=(0, 0, 1))
        mbs.face([(x, y, z - 0.12) for (x, y, z) in p], "424c5c", hint=(0, 0, -1))
        mbs.face([p[0], p[1], (37, yf, 4.58), (-37, yf, 4.58)], "424c5c", hint=(0, -sy, 0))
        mbs.face([p[3], p[2], (37, yb + sy * 0.4, 5.48), (-37, yb + sy * 0.4, 5.48)], "424c5c", hint=(0, sy, 0))
        for sx in (-1, 1):
            mbs.face([(sx * 37, yf, 4.58), (sx * 37, yf, 4.7), (sx * 37, yb + sy * 0.4, 5.6), (sx * 37, yb + sy * 0.4, 5.48)], "424c5c", hint=(sx, 0, 0))
        # the back wall of the stand (wind shelter)
        b2(mbs, -36, 36, *sorted((yb + sy * 0.05, yb + sy * 0.2)), FJ - 0.02, 5.4, "30475c", skip=("-z",))
    built(mbs, "DECO_FootballIceStands")
    built(mbc, "DECO_FootballIceCrowd")


def masts(lamps):
    mb = A.MB()
    pts = []
    for x in (-40.0, 0.0, 40.0):
        for sy in (-1, 1):
            y = sy * (HY + BT + 8.4)
            b2(mb, x - 0.35, x + 0.35, y - 0.35, y + 0.35, FJ - 0.02, 19.6, C["steel_d"], skip=("-z",))
            for z in range(1, 19, 3):
                b2(mb, x - 0.42, x + 0.42, y - 0.42, y + 0.42, z, z + 0.12, C["steel"])
            # the lamp head: a frame tilted toward the rink, six lamps
            b2(mb, x - 2.6, x + 2.6, y - 0.3, y + 0.3, 19.6, 21.8, C["steel_d"])
            for k in range(6):
                lx = x - 2.0 + 0.8 * k
                for lz in (20.15, 21.15):
                    lamps.face([(lx - 0.32, y - sy * 0.32, lz - 0.32), (lx + 0.32, y - sy * 0.32, lz - 0.32), (lx + 0.32, y - sy * 0.32, lz + 0.32),
                                (lx - 0.32, y - sy * 0.32, lz + 0.32)], C["lamp"], hint=(0, -sy, 0))
            pts.append((x, y - sy * 0.6, 20.7))
            # the ceiling net's cables run from this mast's top across to its partner
            if sy > 0:
                beam(mb, (x, -y, 17.3), (x, y, 17.3), 0.06, C["rope"])
    # the ceiling net: ropes along the rink between the cross cables, a sparse grid at 17.4 m
    for yy in (-28, -14, 0, 14, 28):
        beam(mb, (-HX + 4, yy, 17.42), (HX - 4, yy, 17.42), 0.05, C["rope"])
    for xx in (-56, -20, 20, 56):
        beam(mb, (xx, -HY + 3, 17.36), (xx, HY - 3, 17.36), 0.05, C["rope"])
    built(mb, "DECO_FootballIceMasts")
    return pts


def penguin(mb):
    """About 0.95 m tall, standing at the origin, its white front toward -Y."""
    n = 10
    prof = [(0.0, 0.03), (0.2, 0.06), (0.29, 0.22), (0.31, 0.42), (0.27, 0.6), (0.19, 0.72), (0.2, 0.8), (0.17, 0.9), (0.08, 0.96), (0.0, 0.97)]
    for k in range(len(prof) - 1):
        (ra, za), (rb, zb) = prof[k], prof[k + 1]
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n - math.pi / 2, 2 * math.pi * (i + 1) / n - math.pi / 2
            tm = (t0 + t1) / 2
            front = math.cos(tm - (-math.pi / 2)) > 0.45
            if front and zb <= 0.74:
                col = C["white"]
            elif front and k in (6,) and abs(math.cos(tm + math.pi / 2)) < 0.95:
                col = "f5cc1a"
            else:
                col = "18181a"
            pts = [(ra * math.cos(t0), ra * math.sin(t0) * 0.85, za), (ra * math.cos(t1), ra * math.sin(t1) * 0.85, za),
                   (rb * math.cos(t1), rb * math.sin(t1) * 0.85, zb), (rb * math.cos(t0), rb * math.sin(t0) * 0.85, zb)]
            mb.face(pts, col, hint=(math.cos(tm) * (zb - za), math.sin(tm) * (zb - za), -(rb - ra)))
    # beak, flippers, feet
    mb.face([(-0.05, -0.12, 0.86), (0.05, -0.12, 0.86), (0.0, -0.3, 0.82)], C["orange"], hint=(0, 0, 1))
    mb.face([(0.05, -0.12, 0.86), (-0.05, -0.12, 0.86), (0.0, -0.12, 0.8)], C["orange"], hint=(0, -1, 0))
    mb.face([(0.05, -0.12, 0.86), (0.0, -0.12, 0.8), (0.0, -0.3, 0.82)], C["orange"], hint=(1, 0, -0.3))
    mb.face([(-0.05, -0.12, 0.86), (0.0, -0.3, 0.82), (0.0, -0.12, 0.8)], C["orange"], hint=(-1, 0, -0.3))
    for sx in (-1, 1):
        beam(mb, (sx * 0.3, 0.0, 0.62), (sx * 0.42, 0.02, 0.28), 0.12, "18181a", h=0.04)
        b2(mb, sx * 0.13 - 0.07, sx * 0.13 + 0.07, -0.2, 0.02, 0.0, 0.04, C["orange"], skip=("-z",))


def village(lamps):
    mb, win = A.MB(), A.MB()
    huts = []
    hr = random.Random(17)
    # rorbu along the north shore: a row on stilts at the water's edge, others up on the shelf
    # rorbu on stilts at the water, sea houses among them, more up on the shelf in two rows
    spots = []
    for k, x in enumerate([-128, -116, -104, -92, -79, -66, -53, -38, -22, -8, 6, 20, 33, 46, 58, 70]):
        if k % 4 == 2:
            spots.append((x, 2.0, (2.0, 1.4, 1.45), True))
        else:
            spots.append((x + hr.uniform(-2, 2), 1.0, (1, 1, 1), True))
        spots.append((x + 5 + hr.uniform(-2, 2), 14.0 + hr.uniform(-1, 3), (1, 1, 1), False))
        if k % 2 == 0:
            spots.append((x + hr.uniform(-2, 2), 24.0 + hr.uniform(-1, 3), (1.15, 1.1, 1.1), False))
    for k, (x, off, sc, on_stilts) in enumerate(spots):
        s = shore(x, 1)
        y = s + off
        hw, hd = 2.0 * sc[0] + 0.4, 2.0 * sc[1] + 0.4
        g = [H(x + dx, y + dy) for dx in (-hw, 0, hw) for dy in (-hd, 0, hd)]
        base = max(max(g), FJ) + (1.4 if on_stilts else 0.15)
        wall = HUT_WALLS[(k * 5) % len(HUT_WALLS)] if sc[0] < 1.5 else "9e402e"
        huts.append(hut(mb, win, (x, y, base), 180 + hr.uniform(-5, 5), wall,
                        stilts=(base - min(min(g), FJ) + 0.3) if on_stilts else 0.0, scale=sc))
    # a jetty out onto the ice from the middle of the row
    jx = -30.0
    s = shore(jx, 1)
    for k in range(9):
        y = s + 6 - k * 3.0
        for sx in (-1.4, 1.4):
            b2(mb, jx + sx - 0.15, jx + sx + 0.15, y - 0.15, y + 0.15, FJ - 0.4, 1.0, C["wood_d"], skip=("-z",))
    b2(mb, jx - 1.7, jx + 1.7, s - 21, s + 7, 1.0, 1.2, C["wood"], top=C["snow2"])
    # fish-drying racks (A-frames with cod hung on the poles) on the shelf
    for (x, off) in ((-82, 26), (-60, 30), (8, 27), (26, 31)):
        y = shore(x, 1) + off
        g = H(x, y)
        for dx in (-5, 0, 5):
            beam(mb, (x + dx, y - 1.4, g - 0.2), (x + dx, y, g + 3.4), 0.16, C["wood_d"])
            beam(mb, (x + dx, y + 1.4, g - 0.2), (x + dx, y, g + 3.4), 0.12, C["wood_d"], h=0.13)
        for zz in (2.2, 3.1):
            beam(mb, (x - 5.4, y - (3.4 - zz) * 0.41, g + zz), (x + 5.4, y - (3.4 - zz) * 0.41, g + zz), 0.1, C["wood_d"])
            fx = x - 5.0
            while fx < 5.0 + x:
                fy = y - (3.4 - zz) * 0.41 - 0.08
                mb.face([(fx, fy, g + zz - 0.05), (fx + 0.12, fy, g + zz - 0.6), (fx, fy, g + zz - 1.05), (fx - 0.12, fy, g + zz - 0.6)], C["fish"], hint=(0, -1, 0))
                mb.face([(fx, fy + 0.02, g + zz - 0.05), (fx - 0.12, fy + 0.02, g + zz - 0.6), (fx, fy + 0.02, g + zz - 1.05), (fx + 0.12, fy + 0.02, g + zz - 0.6)], C["fish"], hint=(0, 1, 0))
                fx += 0.45
    # upturned rowing boats on the shore, a few lamp posts with warm lamps
    for (x, off, rot) in ((-112, 9, 20), (-66, 8, -15), (-12, 9, 35), (44, 10, -25), (60, 9, 10)):
        y = shore(x, 1) + off
        g = H(x, y)
        revolve(TMB(mb, (x, y, g - 0.15), rot, (2.4, 0.75, 0.7)), [(0.85, 0.0), (1.0, 0.45), (0.9, 0.85), (0.0, 0.9)], 10,
                ["f0e6d0", "264cb2" if x < 0 else "9e402e", "264cb2" if x < 0 else "9e402e"])
    for x in (-112, -80, -46, -12, 22, 48):
        y = shore(x, 1) + 9.5
        g = H(x, y)
        b2(mb, x - 0.1, x + 0.1, y - 0.1, y + 0.1, g - 0.3, g + 4.2, C["black"], skip=("-z",))
        b2(mb, x - 0.1, x + 0.1, y - 0.1, y + 0.7, g + 4.2, g + 4.35, C["black"])
        b2(lamps, x - 0.22, x + 0.22, y + 0.3, y + 0.74, g + 3.75, g + 4.2, C["window"])
    # a little church with a steeple at the village's west end
    cx, cy = -140.0, shore(-140, 1) + 22
    g = max(H(cx + dx, cy + dy) for dx in (-4, 4) for dy in (-6, 6))
    T = TMB(mb, (cx, cy, g), 180)
    b2(T, -3.5, 3.5, -5.5, 5.5, -1.5, 4.5, "f0e6d0", skip=("-z", "+z"))
    for sx in (-1, 1):
        p = [(0, -5.9, 7.4), (0, 5.9, 7.4), (sx * 4.1, 5.9, 4.2), (sx * 4.1, -5.9, 4.2)]
        T.face(p, C["snow"], hint=(sx, 0, 1))
        T.face([(x, y, z - 0.2) for (x, y, z) in p], "5a1618", hint=(-sx, 0, -1))
        T.face([p[2], p[3], (sx * 4.1, -5.9, 4.0), (sx * 4.1, 5.9, 4.0)], "5a1618", hint=(sx, 0, -0.3))
    for sy in (-1, 1):
        T.face([(-3.5, sy * 5.5, 4.5), (3.5, sy * 5.5, 4.5), (0, sy * 5.5, 7.2)], "f0e6d0", hint=(0, sy, 0))
        for m in (0, 1):
            p0 = (0, sy * 5.9, 7.4)
            p1 = (-4.1 if m == 0 else 4.1, sy * 5.9, 4.2)
            T.face([p0, p1, (p1[0], p1[1], p1[2] - 0.2), (p0[0], p0[1], p0[2] - 0.2)], "5a1618", hint=(0, sy, 0))
    b2(T, -1.6, 1.6, -8.6, -5.5, -1.5, 9.5, "f0e6d0", skip=("-z", "+y"))
    pprism(T, [(-1.8, -8.8), (1.8, -8.8), (1.8, -5.3), (-1.8, -5.3)], 9.5, 9.7, "5a1618")
    cyl(T, 0, -7.05, 9.7, 15.5, 1.9, 0.05, 4, "5a1618", rot=math.pi / 4, bottom=False)
    for sx in (-1, 1):
        TW = TMB(win, (cx, cy, g), 180)
        for yy in (-3.0, 0.0, 3.0):
            TW.face([(sx * 3.53, yy - 0.5, 1.4), (sx * 3.53, yy + 0.5, 1.4), (sx * 3.53, yy + 0.5, 3.4), (sx * 3.53, yy - 0.5, 3.4)], C["window"], hint=(sx, 0, 0))
    built(mb, "DECO_FootballIceHuts")
    built(win, "DECO_FootballIceWindows")
    return huts


def rinkside(lamps):
    mb = A.MB()
    # ice-fishing sheds out on the fjord, both ends
    for (x, y, rot, wall) in ((-118, -38, 20, "9e402e"), (-126, -52, -10, "2f4468"), (-136, -30, 60, "f3e3a0"),
                              (128, 44, -30, "5f7a6b"), (140, 58, 15, "9e402e"), (150, 40, 80, "f0e6d0"), (-96, 58, 5, "c66a3d")):
        ice_hut(mb, (x, y, FJ), rot, wall)
    # snow heaps from the ice resurfacer by the corners (well clear of the penguins' path)
    for (x, y, r, h) in ((66, 30, 3.2, 2.0), (-66, -30, 3.6, 2.4), (-68, 27, 2.6, 1.6), (64, -32, 2.4, 1.4), (72, -8, 2.0, 1.2)):
        prof = [(r, FJ - 0.05), (r * 0.8, FJ + h * 0.45), (r * 0.45, FJ + h * 0.85), (0.0, FJ + h)]
        revolve(TMB(mb, (x, y, 0), 0, (1.0, 0.8, 1.0)), [(rr_, z) for (rr_, z) in prof], 9, [C["snow"], C["snow2"], C["snowb"]])
    # the ice resurfacer parked behind the blue end
    T = TMB(mb, (69.0, 12.0, FJ), 90)
    b2(T, -1.1, 1.1, -2.2, 2.2, 0.5, 1.9, C["white"], top="264cb2", skip=("-z",))
    b2(T, -1.15, 1.15, -2.25, -1.0, 1.9, 2.5, "264cb2")
    b2(T, -1.0, 1.0, 0.0, 1.8, 1.9, 3.2, C["glassd"])
    b2(T, -1.05, 1.05, -0.05, 1.85, 3.2, 3.3, C["white"])
    b2(T, -1.2, 1.2, 2.2, 2.9, 0.25, 1.0, C["steel"])
    for (wx, wy) in ((-1.1, -1.4), (1.1, -1.4), (-1.1, 1.4), (1.1, 1.4)):
        b2(T, wx - 0.24 if wx < 0 else wx + 0.03, wx - 0.03 if wx < 0 else wx + 0.24, wy - 0.5, wy + 0.5, -0.01, 0.9, "141417", skip=("-z",))
    # the scoreboard on a tower behind the red end: red and blue panels lit (into the lamps)
    sx, sy = -71.0, 0.0
    for dy in (-3.0, 3.0):
        b2(mb, sx - 0.3, sx + 0.3, dy - 0.3, dy + 0.3, FJ - 0.02, 9.0, C["steel_d"], skip=("-z",))
    b2(mb, sx - 0.8, sx + 0.3, -6.5, 6.5, 9.0, 13.5, C["black"])
    for (y0, y1, col) in ((-6.0, -0.4, RED), (0.4, 6.0, BLUE)):
        lamps.face([(sx + 0.33, y0, 9.6), (sx + 0.33, y1, 9.6), (sx + 0.33, y1, 12.9), (sx + 0.33, y0, 12.9)], col, hint=(1, 0, 0))
    b2(mb, sx - 0.9, sx + 0.4, -6.6, 6.6, 13.5, 13.75, C["snow"])
    # team flags on poles at the rink's ends
    for s, col in ((-1, RED), (1, BLUE)):
        for yy in (-24.0, 24.0):
            px = s * (HX + 4.5)
            b2(mb, px - 0.08, px + 0.08, yy - 0.08, yy + 0.08, FJ - 0.02, 10.0, C["white"], skip=("-z",))
            mb.face([(px + 0.09, yy + 0.09, 9.8), (px + 0.09, yy + 3.0, 9.4), (px + 0.09, yy + 3.0, 8.0), (px + 0.09, yy + 0.09, 8.4)], col, hint=(1, 0, 0))
            mb.face([(px + 0.07, yy + 0.09, 9.8), (px + 0.07, yy + 3.0, 9.4), (px + 0.07, yy + 3.0, 8.0), (px + 0.07, yy + 0.09, 8.4)], col, hint=(-1, 0, 0))
    built(mb, "DECO_FootballIceRinkside")


def aurora():
    """Fading curtains of the aurora: over the fjord's mouth to the west and over the northern cliffs."""
    bands = [(0.0, "b5dfb5"), (0.3, "4aa58e"), (0.65, "22e6ff"), (1.0, "7a3cff")]
    curtains = [((-430, -260), (-470, 240), 70, 230, 40), ((-200, 300), (380, 330), 170, 360, 46), ((330, -200), (520, 220), 150, 300, 36)]
    for ci, (p0, p1, zb, zt, n) in enumerate(curtains):
        mb = A.MB()
        p0, p1 = Vector(p0), Vector(p1)
        d = p1 - p0
        nrm = Vector((-d.y, d.x)).normalized()
        for i in range(n):
            t0, t1 = i / n, (i + 1) / n
            w0 = math.sin(t0 * 9.0) * 22 + math.sin(t0 * 23.0) * 7
            w1 = math.sin(t1 * 9.0) * 22 + math.sin(t1 * 23.0) * 7
            a = p0 + d * t0 + nrm * w0
            b = p0 + d * t1 + nrm * w1
            h0 = zb + 18 * math.sin(t0 * 13.0)
            h1 = zb + 18 * math.sin(t1 * 13.0)
            for k in range(len(bands) - 1):
                fa, ca = bands[k]
                fb, _ = bands[k + 1]
                za0, zb0 = h0 + (zt - zb) * fa, h0 + (zt - zb) * fb
                za1, zb1 = h1 + (zt - zb) * fa, h1 + (zt - zb) * fb
                mb.face([(a.x, a.y, za0), (b.x, b.y, za1), (b.x, b.y, zb1), (a.x, a.y, zb0)], ca, hint=(-nrm.x, -nrm.y, 0))
        # its UVs: along the curtain (repeating) and up it, for the game's gradient texture
        ob = built(mb, "DECO_FootballIceAurora_%d" % (ci + 1))
        me = ob.data
        uv = me.uv_layers.active.data
        dd = d.length_squared
        for poly in me.polygons:
            for li in poly.loop_indices:
                v = me.vertices[me.loops[li].vertex_index].co
                t = max(0.0, min(1.0, (Vector((v.x, v.y)) - p0).dot(d) / dd))
                h = zb + 18 * math.sin(t * 13.0)
                uv[li].uv = (t * 5.0, max(0.0, min(1.0, (v.z - h) / (zt - zb))))


# ================================================================ main
def main():
    A.new_scene()
    lamps = A.MB()
    rink()
    boards()
    goal(-1, RED)
    goal(1, BLUE)
    fjord()
    ship(lamps)
    stands()
    lights = masts(lamps)
    huts = village(lamps)
    rinkside(lamps)
    aurora()
    built(lamps, "DECO_FootballIceLamps")

    # the penguins: each its own object standing at its origin on the path round the boards
    pr = random.Random(23)
    hx, hy, r = HX + BT + 0.75, HY + BT + 0.75, R + BT + 0.75
    loop = rr(-(BT + 0.75))
    for k in range(8):
        i = (k * len(loop) // 8 + (k % 2) * 2) % len(loop)
        x, y = loop[i]
        mb = A.MB()
        penguin(mb)
        ob = built(mb, "DECO_FootballIcePenguin_%d" % (k + 1), loc=(x, y, FJ - 0.01))
        ob.rotation_euler = (0, 0, pr.uniform(0, 6.28))
    INFO["penguin_path"] = {"hx": hx, "hy": hy, "r": r, "z": FJ}

    # ---- markers
    A.mk("MK_FIELD_CENTER", (0, 0, 0))
    A.mk("MK_GOAL_RED", (-GL, 0, 0), 90.0, (2 * MHW, 1, GH))
    A.mk("MK_GOAL_BLUE", (GL, 0, 0), -90.0, (2 * MHW, 1, GH))
    A.mk("MK_BALL_SPAWN", (0, 0, 2.5))
    spawns = [(-22, -9), (22, -9), (-22, 9), (22, 9), (-32, 0), (32, 0)]
    for k, (x, y) in enumerate(spawns):
        A.mk("MK_SPAWN_%d" % (k + 1), (x, y, 0.3), A.face_dir_deg(-x, -y))
    for k, p in enumerate(lights):
        A.mk("MK_LIGHT_%d" % (k + 1), p)
    for k, c in enumerate(huts[1::3]):
        A.mk("MK_HUT_SMOKE_%d" % (k + 1), c)
    # reused backdrop pieces (the builder puts the King / Spleef models there): igloos, snowmen, pines, icebergs
    props = {
        "IGLOO": [(-92, 22, 30), (-98, -14, 200), (94, -22, 140), (-150, 34, 80), (-45, shore(-45, 1) + 24, 170)],
        "SNOWMAN": [(-72, 14, 0), (74, -18, 90), (-70, -26, 200), (-26, shore(-26, 1) + 14, 180), (30, shore(30, 1) + 20, 160)],
        "PINE": [(x, shore(x, 1) + off, 0) for (x, off) in ((-130, 34), (-115, 37), (-96, 33), (-48, 36), (-30, 33), (2, 35), (20, 38), (42, 34), (66, 30), (80, 36))],
        "BERG": [(-205, 45, 15), (185, -48, 70), (-330, -36, 130), (265, 70, 200), (-410, 80, 40), (420, -40, 100), (-150, -60, 250)],
    }
    for kind, lst in props.items():
        for k, (x, y, rot) in enumerate(lst):
            z = max(H(x, y), FJ) if kind != "BERG" else FJ - 1.5
            sc = 1.0 if kind != "BERG" else [1.3, 1.0, 1.6, 1.2, 1.8, 2.0, 0.9][k % 7]
            A.mk("MK_%s_%d" % (kind, k + 1), (x, y, z), rot, (sc, sc, sc))

    new = A.finish(OUT_BLEND)
    per, total = A.stats()
    INFO["tris_total"] = total
    INFO["snapped"] = {k: v for k, v in F._SNAP.items() if k != v}
    INFO["new_palette_cells"] = new

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
    uv_ok = all(F.check_mesh(o)[1] for o in meshes if "Aurora" not in o.name)
    INFO["uv_in_cells"] = uv_ok
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump(INFO, f, indent=1)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX), "tris", total)
    if "render" in ARGS:
        render()


# ================================================================ preview renders (small, few samples)
def import_party(key, marker):
    path = os.path.join(PARTY, key + ".fbx")
    if not os.path.exists(path):
        return
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    for o in set(bpy.data.objects) - before:
        if o.type != "MESH":
            continue
        o.data.materials.clear()
        o.data.materials.append(A.get_material())
        o.rotation_euler = (0, 0, marker.rotation_euler.z)
        o.scale = marker.scale
        bpy.context.view_layer.update()
        zmin = min((o.matrix_world @ v.co).z for v in o.data.vertices)
        o.location = (marker.location.x, marker.location.y, o.location.z + marker.location.z - zmin - 0.05)


def render():
    sc = bpy.context.scene
    for o in list(bpy.data.objects):
        if o.name.startswith("COL_"):
            o.hide_render = True
    for o in list(bpy.data.objects):
        for kind, key in (("MK_IGLOO", "KingIceIgloo"), ("MK_SNOWMAN", "KingIceSnowman"), ("MK_PINE", "KingIcePine"), ("MK_BERG", "SpleefIceberg")):
            if o.name.startswith(kind):
                import_party(key, o)
    # glass: see-through
    gm = bpy.data.materials.new("Glass")
    gm.use_nodes = True
    bs = gm.node_tree.nodes["Principled BSDF"]
    bs.inputs["Base Color"].default_value = (0.75, 0.9, 1.0, 1)
    bs.inputs["Alpha"].default_value = 0.18
    bpy.data.objects["SOLID_FootballIceGlass"].data.materials[0] = gm
    # glowing bits
    em = bpy.data.materials.new("Glow")
    em.use_nodes = True
    nt = em.node_tree
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = A._P["img"]
    tex.interpolation = "Closest"
    bsdf = nt.nodes["Principled BSDF"]
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 3.0
    for nm in ("DECO_FootballIceLamps", "DECO_FootballIceWindows", "DECO_FootballIceSearchlightLens"):
        bpy.data.objects[nm].data.materials[0] = em
    au = bpy.data.materials.new("Aurora")
    au.use_nodes = True
    nt = au.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    uvn = nt.nodes.new("ShaderNodeUVMap")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (0.2, 1.0, 0.45, 1)
    ramp.color_ramp.elements[1].color = (0.55, 0.25, 1.0, 1)
    aramp = nt.nodes.new("ShaderNodeValToRGB")
    aramp.color_ramp.elements[0].color = (0, 0, 0, 1)
    aramp.color_ramp.elements[1].color = (0, 0, 0, 1)
    e = aramp.color_ramp.elements.new(0.12)
    e.color = (0.8, 0.8, 0.8, 1)
    emi = nt.nodes.new("ShaderNodeEmission")
    emi.inputs[1].default_value = 2.0
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(uvn.outputs["UV"], sep.inputs[0])
    nt.links.new(sep.outputs["Y"], ramp.inputs["Fac"])
    nt.links.new(sep.outputs["Y"], aramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], emi.inputs["Color"])
    nt.links.new(aramp.outputs["Color"], mix.inputs["Fac"])
    nt.links.new(tr.outputs[0], mix.inputs[1])
    nt.links.new(emi.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])
    for o in bpy.data.objects:
        if o.name.startswith("DECO_FootballIceAurora"):
            o.data.materials[0] = au
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 12
    try:
        sc.cycles.use_denoising = True
    except Exception:
        pass
    sc.render.resolution_x = 512
    sc.render.resolution_y = 320
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("Blue hour")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.28, 0.38, 0.6, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    sc.world = w
    ld = bpy.data.lights.new("Sun", "SUN")
    ld.energy = 2.2
    ld.color = (0.75, 0.82, 1.0)
    sun = bpy.data.objects.new("Sun", ld)
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(62), 0, math.radians(-35))
    cd = bpy.data.cameras.new("Cam")
    cd.clip_end = 4000
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    views = {
        "overview": ((-95, -120, 70), (0, 0, 0), 26),
        "rink": ((-30, -24, 6.5), (40, 6, 1.5), 22),
        "goal": ((36, -12, 4.5), (52, 1, 2.5), 24),
        "behind": ((58.5, 26, 2.6), (52, -6, 2.5), 18),
        "ship": ((40, -40, 12), (-6, -96, 10), 26),
        "village": ((-40, 40, 14), (-50, 112, 4), 24),
        "far": ((10, -20, 30), (-400, 60, 60), 20),
        "penguins": ((66.5, -23.0, 1.0), (61.0, -17.0, -0.1), 30),
        "stern": ((-52, -66, 9), (-38, -96, 6), 26),
    }
    only = [a for a in ARGS if a in views]
    for name, (loc, tgt, lens) in views.items():
        if only and name not in only:
            continue
        cam.location = loc
        d = Vector(tgt) - Vector(loc)
        cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
        cd.lens = lens
        sc.render.filepath = os.path.join(OUT_REN, "FootballIce_%s.png" % name)
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)


if __name__ == "__main__":
    main()
