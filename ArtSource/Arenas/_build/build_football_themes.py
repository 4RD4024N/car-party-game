# Football arenas, themed: the same pitch, walls, goals, collision and markers as build_football.py (so FootballMode's
# goal line 35 m, mouth 14 x 6 m hold), dressed as
#   beach  - a sand pitch on a sandbar in a lagoon at sunset: wooden walls, palms, umbrellas, a lifeguard tower, bleachers
#   street - a rooftop cage at night: an asphalt court, chain-link fence on the walls, neon, the city's towers all round
# Usage: blender -b --factory-startup --python build_football_themes.py -- <beach|street>
# Out: Assets/_Game/Art/Arenas/FootballField_<Theme>.fbx, ArtSource/Arenas/FootballField_<Theme>.blend
# Colours snap to the nearest cell already on the city palette (the palette is never added to); the big surfaces use
# cells whose surface fits (Art/Surfaces/surfaces.json: Sand, Asphalt, WoodPlanks...).
import sys, os, math, random, json
import bpy
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
import mathutils.geometry as MG

BUILD = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, BUILD)
import arena_lib as L
from arena_lib import MB, offset_path, arc, wall_strip, mk, face_dir_deg

THEME = (sys.argv[sys.argv.index("--") + 1:] + ["beach"])[0] if "--" in sys.argv else "beach"
BASE = os.path.abspath(os.path.join(BUILD, "..", "..", ".."))
OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "FootballField_%s.fbx" % THEME.capitalize())
OUT_BLEND = os.path.join(BASE, "ArtSource", "Arenas", "FootballField_%s.blend" % THEME.capitalize())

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

RED, BLUE = "d91f1f", "1f47b8"
T = {
    # (cells on the palette whose surface fits: Sand e6d3a8, WoodPlanks b07a45 / 6b4a2e, Asphalt 333339 / 2d2b29)
    "beach": dict(pitch_a="e6d3a8", pitch_b="e2cfa3", line="1f66d9", wall_low="b07a45", wall_top="efefea", wall_out="6b4a2e",
                  ramp_red="a6402f", ramp_blue="4f7fb0", goal_red="f0b8c0", goal_blue="a9c9e8", net="efefea"),
    "street": dict(pitch_a="333339", pitch_b="2d2b29", line="f2c230", wall_low="7a7c74", wall_top="f2c230", wall_out="4a4a4a",
                   ramp_red="a6402f", ramp_blue="4f7fb0", goal_red="f0b8c0", goal_blue="a9c9e8", net="aeaeae"),
}[THEME]

# ---- main dimensions (metres): build_football.py's
HX, HY, R, NS = 35.0, 24.0, 10.0, 10
MH, GT, GH, GD = 7.0, 0.6, 6.0, 6.5
M = MH + GT
G = -0.05
W = 0.2
STRIPE = 4.0
CEIL = 18.0

A = [(HX, M), (HX, HY - R)] + arc(HX - R, HY - R, R, 0, 90, NS)[1:] + [(0.0, HY)] + arc(-(HX - R), HY - R, R, 90, 180, NS) + [(-HX, M)]
B = [(-x, -y) for (x, y) in A]
FA, FB = offset_path(A, 1.0), offset_path(B, 1.0)


def team(x):
    return RED if x < 0 else BLUE


def bx(mb, x0, x1, y0, y1, z0, z1, color, top=None, skip=()):
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    f = mb.face
    if "top" not in skip: f([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or color, away=c)
    if "bottom" not in skip: f([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], color, away=c)
    if "xp" not in skip: f([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], color, away=c)
    if "xm" not in skip: f([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], color, away=c)
    if "yp" not in skip: f([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], color, away=c)
    if "ym" not in skip: f([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], color, away=c)


def area2(p):
    return 0.5 * sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in range(len(p)))


def ccw(p):
    return list(p) if area2(p) > 0 else list(reversed(p))


def cylz(mb, cx, cy, z0, z1, r0, r1, n, col, top=None):
    ra = [(cx + r0 * math.cos(2 * math.pi * i / n), cy + r0 * math.sin(2 * math.pi * i / n)) for i in range(n)]
    rb = [(cx + r1 * math.cos(2 * math.pi * i / n), cy + r1 * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        mb.face([(ra[i][0], ra[i][1], z0), (ra[j][0], ra[j][1], z0), (rb[j][0], rb[j][1], z1), (rb[i][0], rb[i][1], z1)], col, away=(cx, cy, (z0 + z1) / 2))
    if r1 > 1e-4:
        mb.face([(p[0], p[1], z1) for p in rb], top or col, hint=(0, 0, 1))


def beam(mb, p0, p1, w, col):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    if d.length < 1e-6:
        return
    dn = d.normalized()
    ref = Vector((0, 0, 1)) if abs(dn.z) < 0.9 else Vector((1, 0, 0))
    a = dn.cross(ref).normalized() * (w / 2)
    b = dn.cross(a).normalized() * (w / 2)
    c = (p0 + p1) / 2
    q0 = [p0 + a + b, p0 - a + b, p0 - a - b, p0 + a - b]
    q1 = [p1 + a + b, p1 - a + b, p1 - a - b, p1 + a - b]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([q0[i], q0[j], q1[j], q1[i]], col, away=c)


INFO = {"theme": THEME}

# ================================================================ the pitch (as build_football.py, themed colours)
outline = ccw(FA + [(-HX, M), (-HX, -M)] + FB + [(HX, -M), (HX, M)])
yc = HY - 1.0
shapes, loops = [], []
shapes.append([(-W / 2, -yc), (W / 2, -yc), (W / 2, yc), (-W / 2, yc)])
loops.append(shapes[-1])
RC, NR = 6.0, 72
ri, ro = RC - W / 2, RC + W / 2
loops.append([(ri * math.cos(2 * math.pi * i / NR), ri * math.sin(2 * math.pi * i / NR)) for i in range(NR)])
loops.append([(ro * math.cos(2 * math.pi * i / NR), ro * math.sin(2 * math.pi * i / NR)) for i in range(NR)])
for i in range(NR):
    a0, a1 = 2 * math.pi * i / NR, 2 * math.pi * (i + 1) / NR
    shapes.append([(ri * math.cos(a0), ri * math.sin(a0)), (ro * math.cos(a0), ro * math.sin(a0)),
                   (ro * math.cos(a1), ro * math.sin(a1)), (ri * math.cos(a1), ri * math.sin(a1))])
shapes.append([(0.5 * math.cos(2 * math.pi * i / 20), 0.5 * math.sin(2 * math.pi * i / 20)) for i in range(20)])
loops.append(shapes[-1])
PX, PY = 15.0, 13.5
XF = HX - 1.0


def add_shape(p):
    shapes.append(p)
    loops.append(p)


for s in (-1, 1):
    add_shape([(s * PX - W / 2, -PY - W / 2), (s * PX + W / 2, -PY - W / 2), (s * PX + W / 2, PY + W / 2), (s * PX - W / 2, PY + W / 2)])
    for sy in (-1, 1):
        xa, xb = sorted((s * (PX - W / 2), s * XF))
        add_shape([(xa, sy * PY - W / 2), (xb, sy * PY - W / 2), (xb, sy * PY + W / 2), (xa, sy * PY + W / 2)])
    xa, xb = sorted((s * (HX - W), s * HX))
    add_shape([(xa, -MH), (xb, -MH), (xb, MH), (xa, MH)])


def pip(px, py, poly):
    inside = False
    n = len(poly)
    for i in range(n):
        x0, y0 = poly[i]
        x1, y1 = poly[(i + 1) % n]
        if (y0 > py) != (y1 > py) and px < (x1 - x0) * (py - y0) / (y1 - y0) + x0:
            inside = not inside
    return inside


verts, faces, edges = [], [], []
faces.append(list(range(len(outline))))
verts.extend(Vector(q) for q in outline)
for lp in loops:
    base = len(verts)
    verts.extend(Vector(q) for q in lp)
    for i in range(len(lp)):
        edges.append((base + i, base + (i + 1) % len(lp)))
for j in range(-9, 10):
    x = STRIPE * j
    edges.append((len(verts), len(verts) + 1))
    verts.extend([Vector((x, -HY - 2)), Vector((x, HY + 2))])
vc, ed, fc, ov, oe, of = delaunay_2d_cdt(verts, edges, faces, 5, 1e-5)
mb = MB()
for f, orig in zip(fc, of):
    if 0 not in orig:
        continue
    pts = [vc[i] for i in f]
    tris = MG.tessellate_polygon([[Vector((p.x, p.y, 0.0)) for p in pts]])
    t0 = tris[0]
    rx = sum(pts[k].x for k in t0) / 3.0
    ry = sum(pts[k].y for k in t0) / 3.0
    white = any(pip(rx, ry, sh) for sh in shapes)
    col = T["line"] if white else (T["pitch_a"] if int(math.floor(rx / STRIPE)) % 2 == 0 else T["pitch_b"])
    mb.face([(p.x, p.y, 0.0) for p in pts], col, hint=(0, 0, 1))
mb.build("ROAD_pitch")

for nm, s, col in (("ROAD_goal_red", -1, T["goal_red"]), ("ROAD_goal_blue", 1, T["goal_blue"])):
    mb = MB()
    x0, x1 = sorted((s * HX, s * (HX + GD)))
    mb.face([(x0, -MH, 0), (x1, -MH, 0), (x1, MH, 0), (x0, MH, 0)], col, hint=(0, 0, 1))
    mb.build(nm)

mb = MB()
CAPS = []
for P, foot in ((A, FA), (B, FB)):
    for i in range(len(P) - 1):
        mx = (P[i][0] + P[i + 1][0]) / 2
        col = T["ramp_red"] if mx < 0 else T["ramp_blue"]
        mb.face([(foot[i][0], foot[i][1], 0), (foot[i + 1][0], foot[i + 1][1], 0), (P[i + 1][0], P[i + 1][1], 1), (P[i][0], P[i][1], 1)], col, hint=(0, 0, 1))
    for idx, sg in ((0, -1), (len(P) - 1, 1)):
        d = (P[1][0] - P[0][0], P[1][1] - P[0][1]) if idx == 0 else (P[-1][0] - P[-2][0], P[-1][1] - P[-2][1])
        col = T["ramp_red"] if P[idx][0] < 0 else T["ramp_blue"]
        CAPS.append(([(foot[idx][0], foot[idx][1], 0), (P[idx][0], P[idx][1], 1), (P[idx][0], P[idx][1], 0)], col, (sg * d[0], sg * d[1], 0)))
mb.build("ROAD_wall_ramp")

mb = MB()
for pts_, col_, hint_ in CAPS:
    mb.face(pts_, col_, hint=hint_)
ib = [(0, 1, lambda x, y: T["wall_low"]), (1, 2, lambda x, y: team(x)), (2, 3, lambda x, y: T["wall_top"])]
ob_ = [(G, 3, lambda x, y: T["wall_out"])]
for P in (A, B):
    wall_strip(mb, P, 1.0, ib, ob_, lambda x, y: T["wall_top"], lambda x, y: T["wall_out"])
mb.build("SOLID_walls")

mb = MB()
cb = [(3, CEIL, lambda x, y: "4d4d52")]
for P in (A, B):
    wall_strip(mb, P, 1.0, cb, cb, lambda x, y: "4d4d52", lambda x, y: "4d4d52")
mo = [(GH, CEIL, lambda x, y: "4d4d52")]
wall_strip(mb, [(HX, -M), (HX, M)], 1.0, mo, mo, lambda x, y: "4d4d52", lambda x, y: "4d4d52")
wall_strip(mb, [(-HX, M), (-HX, -M)], 1.0, mo, mo, lambda x, y: "4d4d52", lambda x, y: "4d4d52")
mb.build("COL_high_walls")
mb = MB()
mb.box(-(HX + GD + 1.5), HX + GD + 1.5, -(HY + 1.5), HY + 1.5, CEIL, CEIL + 1, "4d4d52")
mb.build("COL_ceiling")


def net_panel(mb, O, U, lu, V, lv, nu, nv, w, N, col):
    def pt(u, v):
        return tuple(O[i] + U[i] * u + V[i] * v for i in range(3))
    us = [(max(lu * i / nu - w / 2, 0.0), min(lu * i / nu + w / 2, lu)) for i in range(nu + 1)]
    vs = [(max(lv * j / nv - w / 2, 0.0), min(lv * j / nv + w / 2, lv)) for j in range(nv + 1)]

    def quad(ua, ub, va, vb):
        mb.face([pt(ua, va), pt(ub, va), pt(ub, vb), pt(ua, vb)], col, hint=N)
    for j in range(nv + 1):
        for i in range(nu + 1):
            quad(us[i][0], us[i][1], vs[j][0], vs[j][1])
            if i < nu:
                quad(us[i][1], us[i + 1][0], vs[j][0], vs[j][1])
            if j < nv:
                quad(us[i][0], us[i][1], vs[j][1], vs[j + 1][0])


for nm, s, col in (("red", -1, RED), ("blue", 1, BLUE)):
    xg, xi, xo = s * HX, s * (HX + GD), s * (HX + GD + GT)
    mb = MB()
    xf = s * (HX - GT)
    prof = [(-M, G), (-MH, G), (-MH, GH), (MH, GH), (MH, G), (M, G), (M, GH + GT), (-M, GH + GT)]
    n = len(prof)
    mb.face([(xf, y, z) for (y, z) in prof], col, hint=(-s, 0, 0))
    for i in range(n):
        (ya, za), (yb, zb) = prof[i], prof[(i + 1) % n]
        if za == G and zb == G:
            continue
        mb.face([(xf, ya, za), (xg, ya, za), (xg, yb, zb), (xf, yb, zb)], col, hint=(0, zb - za, -(yb - ya)))
    mb.build("SOLID_goal_%s_frame" % nm)
    mb = MB()
    mb.face([(xo, -M, G), (xo, M, G), (xo, M, GH + GT), (xo, -M, GH + GT)], col, hint=(s, 0, 0))
    for sy in (-1, 1):
        mb.face([(xg, sy * M, G), (xo, sy * M, G), (xo, sy * M, GH + GT), (xg, sy * M, GH + GT)], col, hint=(0, sy, 0))
        mb.face([(xg, sy * MH, 0), (xi, sy * MH, 0), (xi, sy * MH, GH), (xg, sy * MH, GH)], col, hint=(0, -sy, 0))
    mb.face([(xg, -M, GH + GT), (xo, -M, GH + GT), (xo, M, GH + GT), (xg, M, GH + GT)], col, hint=(0, 0, 1))
    mb.face([(xg, -MH, GH), (xi, -MH, GH), (xi, MH, GH), (xg, MH, GH)], col, hint=(0, 0, -1))
    mb.face([(xi, -MH, 0), (xi, MH, 0), (xi, MH, GH), (xi, -MH, GH)], col, hint=(-s, 0, 0))
    mb.build("SOLID_goal_%s_box" % nm)
    mb = MB()
    o = 0.05
    net_panel(mb, (xi - s * o, -(MH - o), 0), (0, 1, 0), 2 * (MH - o), (0, 0, 1), GH - o, 18, 8, 0.1, (-s, 0, 0), T["net"])
    net_panel(mb, (xg, MH - o, 0), (s, 0, 0), GD - o, (0, 0, 1), GH - o, 9, 8, 0.1, (0, -1, 0), T["net"])
    net_panel(mb, (xg, -(MH - o), 0), (s, 0, 0), GD - o, (0, 0, 1), GH - o, 9, 8, 0.1, (0, 1, 0), T["net"])
    net_panel(mb, (xg, -(MH - o), GH - o), (s, 0, 0), GD - o, (0, 1, 0), 2 * (MH - o), 9, 18, 0.1, (0, 0, -1), T["net"])
    mb.build("DECO_net_%s" % nm)

rnd = random.Random(7)
SHIRTS = ["d91f1f", "1f47b8", "f5cc1a", "1a8c40", "f2801a", "f2f2ed", "1f66d9", "d9ad33", "5a4a7a", "f0b8c0", "58a6b8"]
SKIN = ["f6c9a8", "c66a3d", "9a5a3c", "734d29"]


def person(mb, x, y, z):
    sc, sk = rnd.choice(SHIRTS), rnd.choice(SKIN)
    bx(mb, x - 0.28, x + 0.28, y - 0.22, y + 0.22, z, z + 0.7, sc, skip=("bottom",))
    bx(mb, x - 0.17, x + 0.17, y - 0.17, y + 0.17, z + 0.7, z + 1.05, sk, skip=("bottom",))


SX, SY0 = HX + 9.0, HY + 3.0


# ================================================================ BEACH
def beach():
    # The sandbar: a flat island of sand, its shore shelving into a turquoise lagoon, a reef ring beyond.
    BX_, BY_ = HX + 24.0, HY + 22.0
    mb = MB()

    def ring(rx, ry, z, n=48):
        out = []
        for i in range(n):
            a = 2 * math.pi * i / n
            # a rounded rectangle (superellipse)
            c, s = math.cos(a), math.sin(a)
            out.append((rx * math.copysign(abs(c) ** 0.5, c), ry * math.copysign(abs(s) ** 0.5, s), z))
        return out
    mb.loft([ring(BX_, BY_, G), ring(BX_ + 4, BY_ + 4, -0.8), ring(BX_ + 12, BY_ + 12, -6), ring(BX_ - 10, BY_ - 10, -16), ring(16, 12, -24)],
            ["e6d3a8", "b5ad98", "7c7f76", "585c54"], cap_top="e6d3a8", cap_bottom="585c54")
    mb.build("DECO_stadium_base")
    # The lagoon: a flat ring of water round the island, foam at the shore, and the open sea beyond a reef.
    mb = MB()
    inner = ring(BX_ + 3.4, BY_ + 3.4, -0.55, 64)
    foam = ring(BX_ + 6, BY_ + 6, -0.55, 64)
    lagoon = ring(BX_ + 60, BY_ + 60, -0.55, 64)
    for i in range(64):
        j = (i + 1) % 64
        mb.face([inner[i], inner[j], foam[j], foam[i]], "e6e6e0", hint=(0, 0, 1))
        mb.face([foam[i], foam[j], lagoon[j], lagoon[i]], "1a7399", hint=(0, 0, 1))
    mb.build("WATER_lagoon")

    # Wooden bleachers along both long sides, people on them.
    mbs, mbc = MB(), MB()
    for sy in (1, -1):
        for k in range(3):
            h = 0.9 * (k + 1)
            y0, y1 = sorted((sy * (SY0 + 1.6 * k), sy * (SY0 + 1.6 + 1.6 * k)))
            # the row behind is taller and covers this row's back face: skip it (no hidden back-to-back pair)
            back = () if k == 2 else (("yp",) if sy > 0 else ("ym",))
            bx(mbs, -26, 26, y0, y1, G, h, "6b4a2e", top="b07a45", skip=("bottom",) + back)
            x = -25.6
            while x <= 25.6:
                if rnd.random() < 0.7:
                    person(mbc, x, sy * (SY0 + 0.8 + 1.6 * k), h)
                x += 0.9
        # the posts under the rows' fronts
        for x in range(-26, 27, 4):
            # (top 2 cm under the front row's seat so the two tops are not coplanar; the bottom sits on the sand, unseen)
            bx(mbs, x - 0.1, x + 0.1, sy * SY0 - 0.1, sy * SY0 + 0.1, G, 0.88, "4b3524", skip=("bottom",))
    mbs.build("DECO_stands")
    mbc.build("DECO_crowd")

    # Palms round the island, leaning out.
    mb = MB()
    palms = [(-50, -40), (-56, -10), (-52, 26), (-44, 44), (-20, 50), (12, 52), (40, 46), (54, 30), (58, -6), (52, -38), (24, -50), (-14, -52)]
    for k, (px, py) in enumerate(palms):
        lean = Vector((px, py, 0)).normalized() * 2.4
        h = 9 + (k % 4) * 1.6
        segs = 6
        prev = Vector((px, py, G))
        for sgi in range(1, segs + 1):
            t = sgi / segs
            cur = Vector((px, py, G)) + lean * (t * t) + Vector((0, 0, h * t))
            r = 0.38 - 0.16 * t
            beam(mb, prev, cur, r * 2, "806b4c" if sgi % 2 else "8a6a44")
            prev = cur
        top = prev
        for f in range(7):
            a = 2 * math.pi * f / 7 + k
            d = Vector((math.cos(a), math.sin(a), 0))
            tip = top + d * 4.2 + Vector((0, 0, -1.6))
            mid = top + d * 2.1 + Vector((0, 0, 0.5))
            side = d.cross(Vector((0, 0, 1))) * 0.7
            col = "3f7a3a" if f % 2 else "4f8f45"
            mb.face([tuple(top), tuple(mid + side), tuple(mid - side)], col, hint=(0, 0, 1))
            mb.face([tuple(mid + side), tuple(tip), tuple(mid - side)], col, hint=(0, 0, 1))
            mb.face([tuple(top), tuple(mid - side), tuple(mid + side)], col, hint=(0, 0, -1))
            mb.face([tuple(mid - side), tuple(tip), tuple(mid + side)], col, hint=(0, 0, -1))
        for c in range(3):
            a = c * 2.1
            cylz(mb, top.x + math.cos(a) * 0.35, top.y + math.sin(a) * 0.35, top.z - 0.7, top.z - 0.2, 0.22, 0.22, 6, "6a4a28")
    mb.build("DECO_palms")

    # Umbrellas and towels behind the goals, surfboards stuck in the sand.
    mb = MB()
    stripes = [("d91f1f", "efefea"), ("1f66d9", "f2c230"), ("1a8c40", "efefea"), ("f2801a", "1f66d9")]
    spots = [(-HX - 14, -20), (-HX - 18, -6), (-HX - 15, 10), (-HX - 19, 22), (HX + 15, -22), (HX + 19, -8), (HX + 15, 8), (HX + 19, 21)]
    for k, (ux, uy) in enumerate(spots):
        a_, b_ = stripes[k % 4]
        cylz(mb, ux, uy, G, 2.6, 0.06, 0.06, 6, "efefea")
        n = 10
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            p0 = (ux + 2.2 * math.cos(t0), uy + 2.2 * math.sin(t0), 2.1)
            p1 = (ux + 2.2 * math.cos(t1), uy + 2.2 * math.sin(t1), 2.1)
            mb.face([(ux, uy, 2.9), p0, p1], a_ if i % 2 else b_, hint=(0, 0, 1))
            mb.face([(ux, uy, 2.88), p1, p0], a_ if i % 2 else b_, hint=(0, 0, -1))
        tx, ty = ux + 2.4, uy + 0.8
        bx(mb, tx - 0.7, tx + 0.7, ty - 1.0, ty + 1.0, G, G + 0.03, stripes[(k + 1) % 4][0], skip=("bottom",))
    for k, (sx, sy) in enumerate([(-HX - 24, -14), (-HX - 24.8, -12.4), (HX + 24, 14), (HX + 24.8, 12.6), (-8, -HY - 13), (8, HY + 13)]):
        col = ["f2801a", "1f66d9", "f2c230", "d91f1f", "1a8c40", "58a6b8"][k]
        bx(mb, sx - 0.3, sx + 0.3, sy - 0.05, sy + 0.05, G, 2.2, col, top="efefea")
    mb.build("DECO_beach_things")

    # A lifeguard tower at one corner: four legs, a hut with a red roof, a flag.
    mb = MB()
    lx, ly = -HX - 10, HY + 12
    for sx_ in (-1, 1):
        for sy_ in (-1, 1):
            beam(mb, (lx + sx_ * 1.4, ly + sy_ * 1.4, G), (lx + sx_ * 0.9, ly + sy_ * 0.9, 4.0), 0.18, "efefea")
    bx(mb, lx - 1.3, lx + 1.3, ly - 1.3, ly + 1.3, 4.0, 4.15, "b07a45")
    bx(mb, lx - 1.1, lx + 1.1, ly - 1.1, ly + 1.1, 4.15, 6.0, "e63326", top="efefea")
    bx(mb, lx - 1.13, lx + 1.13, ly - 0.7, ly + 0.7, 4.9, 5.7, "2e3342")
    bx(mb, lx - 1.5, lx + 1.5, ly - 1.5, ly + 1.5, 6.0, 6.25, "d91f1f")
    cylz(mb, lx + 1.2, ly + 1.2, 6.25, 9.0, 0.05, 0.05, 5, "efefea")
    bx(mb, lx + 1.25, lx + 2.4, ly + 1.18, ly + 1.22, 8.2, 8.9, "f2c230")
    beam(mb, (lx, ly - 1.5, 4.0), (lx, ly - 4.4, G), 0.5, "b07a45")
    mb.build("DECO_lifeguard")

    # Flags of the two teams behind each goal, beach-style (tall poles).
    mb = MB()
    FXP = HX + GD + GT + 1.3
    for sx, col in ((-1, RED), (1, BLUE)):
        for sy in (-1, 1):
            px, py = sx * FXP, sy * (M + 4.4)
            bx(mb, px - 0.08, px + 0.08, py - 0.08, py + 0.08, G, 8, "efefea", skip=("bottom",))
            ya, yb = (py - 2.4, py - 0.08) if sy > 0 else (py + 0.08, py + 2.4)
            bx(mb, px - 0.03, px + 0.03, ya, yb, 6.0, 7.8, col)
    mb.build("DECO_flags")
    INFO["lights"] = []


# ================================================================ STREET
def street():
    # The rooftop: a building's top slab, its parapet, the building falling away below with rows of windows.
    BX_, BY_ = HX + 16.0, HY + 14.0
    mb = MB()
    mb.box(-BX_, BX_, -BY_, BY_, -0.6, G, "5a5a60", top="55555e")
    mb.build("DECO_roof")
    mb = MB()
    # the long strips run the full length; the end strips fit between them (no doubled corner faces), their ends
    # against the long strips' inner faces are hidden and skipped
    for (x0, x1, y0, y1, sk) in ((-BX_, BX_, BY_ - 0.4, BY_, ()), (-BX_, BX_, -BY_, -BY_ + 0.4, ()),
                                 (-BX_, -BX_ + 0.4, -BY_ + 0.4, BY_ - 0.4, ("yp", "ym")), (BX_ - 0.4, BX_, -BY_ + 0.4, BY_ - 0.4, ("yp", "ym"))):
        bx(mb, x0, x1, y0, y1, G, 1.1, "6b6b70", top="8c8c8c", skip=("bottom",) + sk)
    # the building's faces below the roof: storeys of windows, some lit
    wr = random.Random(11)
    for side in range(4):
        horizontal = side < 2
        sgn = 1 if side % 2 == 0 else -1
        span = BX_ if horizontal else BY_
        for storey in range(12):
            z0 = -1.0 - storey * 3.4
            for k in range(int(span * 2 / 3.0)):
                u0 = -span + 0.6 + k * 3.0
                u1 = u0 + 1.6
                lit = wr.random() < 0.38
                col = "ffe27a" if lit else "2e3342"
                if horizontal:
                    y = sgn * (BY_ + 0.02)
                    mb.face([(u0, y, z0 - 1.6), (u1, y, z0 - 1.6), (u1, y, z0), (u0, y, z0)], col, hint=(0, sgn, 0))
                else:
                    x = sgn * (BX_ + 0.02)
                    mb.face([(x, u0, z0 - 1.6), (x, u1, z0 - 1.6), (x, u1, z0), (x, u0, z0)], col, hint=(sgn, 0, 0))
    mb.loft([[(BX_, -BY_, -0.6), (BX_, BY_, -0.6), (-BX_, BY_, -0.6), (-BX_, -BY_, -0.6)],
             [(BX_, -BY_, -44), (BX_, BY_, -44), (-BX_, BY_, -44), (-BX_, -BY_, -44)]], ["45423d"], cap_bottom="2a2826")
    mb.build("DECO_building")

    # The cage: posts on the wall tops and chain-link (a fine grid) up to 9 m all round the long walls and the ends.
    mb = MB()
    fence_h0, fence_h1 = 3.0, 9.0
    for P in (A, B):
        Po = offset_path(P, -0.5)
        for i in range(len(P) - 1):
            a, b = Vector((Po[i][0], Po[i][1], 0)), Vector((Po[i + 1][0], Po[i + 1][1], 0))
            if i % 2 == 0:
                bx(mb, a.x - 0.08, a.x + 0.08, a.y - 0.08, a.y + 0.08, fence_h0, fence_h1 + 0.2, "4a4a4a", skip=("bottom",))
            d = b - a
            L_ = d.length
            n_ = max(1, int(L_ / 0.6))
            U = d.normalized()
            inw = Vector((-U.y, U.x, 0))
            net_panel(mb, (a.x, a.y, fence_h0), (U.x, U.y, 0), L_, (0, 0, 1), fence_h1 - fence_h0, n_, 10, 0.05, (inw.x, inw.y, 0), "8e8e8e")
            net_panel(mb, (a.x, a.y, fence_h0), (U.x, U.y, 0), L_, (0, 0, 1), fence_h1 - fence_h0, n_, 10, 0.05, (-inw.x, -inw.y, 0), "8e8e8e")
            # neighbouring rail boxes overlap at the joint: every other one is 5 mm fatter on every side so no face of
            # it is coplanar with a neighbour's
            e_ = 0.005 * (i % 2)
            bx(mb, min(a.x, b.x) - 0.05 - e_, max(a.x, b.x) + 0.05 + e_, min(a.y, b.y) - 0.05 - e_, max(a.y, b.y) + 0.05 + e_,
               fence_h1 - e_, fence_h1 + 0.1 + e_, "4a4a4a")
    # over the goal ends: fence above the goal boxes
    for s in (-1, 1):
        x = s * (HX + GD + GT + 0.1)
        net_panel(mb, (x, -M, GH + GT), (0, 1, 0), 2 * M, (0, 0, 1), fence_h1 - GH - GT, 24, 4, 0.05, (-s, 0, 0), "8e8e8e")
        net_panel(mb, (x, -M, GH + GT), (0, 1, 0), 2 * M, (0, 0, 1), fence_h1 - GH - GT, 24, 4, 0.05, (s, 0, 0), "8e8e8e")
    mb.build("DECO_cage")

    # Neon: bars along the top of the cage, pink one side, cyan the other; the team colours over the goals.
    mb = MB()
    for sy, col in ((1, "ff2bd6"), (-1, "22e6ff")):
        y0, y1 = sorted((sy * (HY + 0.7), sy * (HY + 0.85)))
        bx(mb, -24, 24, y0, y1, fence_h1 + 0.3, fence_h1 + 0.5, col)
        for x in (-20, -10, 0, 10, 20):
            bx(mb, x - 0.05, x + 0.05, y0, y1, fence_h1 + 0.1, fence_h1 + 0.3, "4a4a4a")
    for s, col in ((-1, "ff2614"), (1, "2e7dff")):
        x = s * (HX + GD + GT + 0.25)
        bx(mb, x - 0.08, x + 0.08, -M, M, GH + GT + 0.2, GH + GT + 0.45, col)
    mb.build("DECO_neon")

    # Rooftop clutter: a water tank on legs, air-conditioning units, vents, an antenna mast, benches with a few people.
    mb = MB()
    tx, ty = HX + 10, HY + 6
    for sx_ in (-1, 1):
        for sy_ in (-1, 1):
            beam(mb, (tx + sx_ * 2.0, ty + sy_ * 2.0, G), (tx + sx_ * 1.6, ty + sy_ * 1.6, 6), 0.25, "4a4034")
    cylz(mb, tx, ty, 6, 11, 2.6, 2.6, 14, "6b4a2e")
    cylz(mb, tx, ty, 11, 12.4, 2.7, 0.2, 14, "5a4332")
    for k in range(5):
        cylz(mb, tx, ty, 6.6 + k * 1.0, 6.75 + k * 1.0, 2.66, 2.66, 14, "3a3836")
    for k, (ax, ay) in enumerate([(-HX - 10, -HY - 4), (-HX - 6, -HY - 6), (HX + 4, -HY - 8), (HX + 8, -HY - 8), (-HX - 12, HY + 2)]):
        bx(mb, ax - 1.2, ax + 1.2, ay - 1.0, ay + 1.0, G, 1.6, "8b8f93", top="6b6b70")
        cylz(mb, ax, ay, 1.6, 1.64, 0.8, 0.8, 12, "3a3c41")
    for (vx, vy) in [(-20, HY + 9), (0, HY + 10), (22, -HY - 10), (-30, -HY - 9)]:
        cylz(mb, vx, vy, G, 1.6, 0.4, 0.4, 10, "9a9a94")
        cylz(mb, vx, vy, 1.6, 2.0, 0.6, 0.1, 10, "9a9a94")
    ax, ay = -HX - 12, -HY - 8
    beam(mb, (ax, ay, G), (ax, ay, 22), 0.3, "8e8e8e")
    for z in (8, 13, 18):
        beam(mb, (ax - 1.6, ay, z), (ax + 1.6, ay, z), 0.12, "8e8e8e")
    bx(mb, ax - 0.25, ax + 0.25, ay - 0.25, ay + 0.25, 22, 22.6, "ff2614")
    mb.build("DECO_rooftop")
    mbc = MB()
    for sy in (1, -1):
        for k in range(6):
            x = -24 + k * 9.5
            y = sy * (HY + 5.0)
            bx(mbc, x - 2.0, x + 2.0, y - 0.35, y + 0.35, G, 0.5, "6b4a2e", skip=("bottom",))
            for p in range(4):
                if rnd.random() < 0.65:
                    person(mbc, x - 1.5 + p, y, 0.5)
    mbc.build("DECO_crowd")

    # Graffiti on the outside of the walls: bright shapes, a few tags.
    mb = MB()
    gr = random.Random(5)
    cols = ["ff2bd6", "22e6ff", "3cff6e", "7a3cff", "ffb226", "f2268c"]
    for sy in (1, -1):
        x = -22.0
        while x < 22:
            w = gr.uniform(2.0, 4.5)
            h0, h1 = gr.uniform(0.2, 0.8), gr.uniform(1.6, 2.8)
            y = sy * (HY + 1.02)
            mb.face([(x, y, h0), (x + w, y, h0 + gr.uniform(-0.3, 0.3)), (x + w - 0.3, y, h1), (x + 0.4, y, h1 - 0.4)], gr.choice(cols), hint=(0, sy, 0))
            x += w + gr.uniform(0.5, 2.0)
    mb.build("DECO_graffiti")

    # The city round it: towers of every height, their windows lit here and there, a few with red lights on top.
    mb = MB()
    cr = random.Random(23)
    for k in range(46):
        a = 2 * math.pi * k / 46 + cr.uniform(-0.05, 0.05)
        r = cr.uniform(130, 260)
        cx, cy = math.cos(a) * r, math.sin(a) * r
        wx, wy = cr.uniform(14, 30), cr.uniform(14, 30)
        top = cr.uniform(-10, 70)
        body = cr.choice(["2e3342", "2a2826", "34363c", "3a3836"])
        bx(mb, cx - wx / 2, cx + wx / 2, cy - wy / 2, cy + wy / 2, -60, top, body, skip=("bottom",))
        for f, (nx, ny) in enumerate(((1, 0), (-1, 0), (0, 1), (0, -1))):
            span = wy if nx else wx
            for row in range(int((top + 56) / 4.0)):
                z0 = -56 + row * 4.0
                for c in range(int(span / 3.5)):
                    if cr.random() > 0.3:
                        continue
                    u0 = -span / 2 + 0.8 + c * 3.5
                    if nx:
                        x = cx + nx * (wx / 2 + 0.03)
                        mb.face([(x, cy + u0, z0), (x, cy + u0 + 1.8, z0), (x, cy + u0 + 1.8, z0 + 2.0), (x, cy + u0, z0 + 2.0)],
                                cr.choice(["ffe27a", "ffe9a8", "9ff3ff"]), hint=(nx, 0, 0))
                    else:
                        y = cy + ny * (wy / 2 + 0.03)
                        mb.face([(cx + u0, y, z0), (cx + u0 + 1.8, y, z0), (cx + u0 + 1.8, y, z0 + 2.0), (cx + u0, y, z0 + 2.0)],
                                cr.choice(["ffe27a", "ffe9a8", "9ff3ff"]), hint=(0, ny, 0))
        if top > 40 and cr.random() < 0.6:
            bx(mb, cx - 0.4, cx + 0.4, cy - 0.4, cy + 0.4, top, top + 3, "ff2614")
    mb.build("BLD_city")
    # Where the real lights go (Unity puts lamps there): floodlights at the cage corners, the neon's glow.
    INFO["lights"] = [[sx * (HX - 6), sy * (HY - 4), fence_h1 + 1.5] for sx in (-1, 1) for sy in (-1, 1)]


if THEME == "beach":
    beach()
else:
    street()

# ================================================================ markers
mk("MK_FIELD_CENTER", (0, 0, 0))
mk("MK_GOAL_RED", (-HX, 0, 0), 90.0, (2 * MH, 1, GH))
mk("MK_GOAL_BLUE", (HX, 0, 0), -90.0, (2 * MH, 1, GH))
mk("MK_BALL_SPAWN", (0, 0, 2.5))
SPX, SPY = 19.0, 8.0
for name, (x, y) in (("MK_SPAWN_1", (-SPX, -SPY)), ("MK_SPAWN_2", (SPX, -SPY)), ("MK_SPAWN_3", (-SPX, SPY)), ("MK_SPAWN_4", (SPX, SPY))):
    mk(name, (x, y, 0.3), face_dir_deg(-x, -y))
for i, p in enumerate(INFO.get("lights", [])):
    mk("MK_LIGHT_%d" % (i + 1), tuple(p))

new = L.finish(OUT_BLEND)
per, total = L.stats()
INFO["new_palette_cells"] = new
INFO["tris"] = total
INFO["snapped"] = {k: v for k, v in _snap.items() if k != v}

# Export (as export_fbx.py does).
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.data.objects:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                         use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
print("BUILD_INFO " + json.dumps(INFO))
print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
