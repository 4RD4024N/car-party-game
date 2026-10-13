
# Football arena (v2: bigger pitch, bigger goals, z-fight free).
# Usage: blender --background --python build_football.py
import sys, math, random, json
import bpy
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
import mathutils.geometry as MG
BUILD = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\_build"
sys.path.insert(0, BUILD)
import arena_lib as L
from arena_lib import MB, offset_path, arc, wall_strip, mk, face_dir_deg

L.new_scene()
RED, BLUE = "d91f1f", "1f47b8"
WHITE, GR_L, GR_D, CONC, GRAY1, GRAY2 = "f2f2ed", "6ead4d", "579940", "9e9c94", "4d4d52", "8b8f93"

# ---- main dimensions (metres)
HX, HY, R, NS = 35.0, 24.0, 10.0, 10       # pitch half sizes, corner radius, arc segments
MH, GT, GH, GD = 7.0, 0.6, 6.0, 6.5        # goal mouth half width, post thickness, mouth height, depth
M = MH + GT                                # straight wall piece starts here (outer edge of the post)
G = -0.05                                  # ground slab level (5 cm below the pitch)
W = 0.2                                    # pitch line width
STRIPE = 4.0
CEIL = 18.0

A = [(HX, M), (HX, HY - R)] + arc(HX - R, HY - R, R, 0, 90, NS)[1:] + [(0.0, HY)] + arc(-(HX - R), HY - R, R, 90, 180, NS) + [(-HX, M)]
B = [(-x, -y) for (x, y) in A]
FA, FB = offset_path(A, 1.0), offset_path(B, 1.0)   # ramp feet (1 m inside the wall)

def team(x):
    return RED if x < 0 else BLUE

def bx(mb, x0, x1, y0, y1, z0, z1, color, top=None, skip=()):
    """box with optional skipped faces: top bottom xp xm yp ym"""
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

INFO = {}

# ---- ROAD_pitch: one planar mesh, grass stripes + white lines are faces of the same surface (CDT)
outline = ccw(FA + [(-HX, M), (-HX, -M)] + FB + [(HX, -M), (HX, M)])
yc = HY - 1.0
shapes = []          # white polygons (convex) -> used for classification
loops = []           # closed constraint loops (edges only, no CDT faces -> no island/hole trouble)
shapes.append([(-W / 2, -yc), (W / 2, -yc), (W / 2, yc), (-W / 2, yc)])                       # centre line
loops.append(shapes[-1])
RC, NR = 6.0, 72
ri, ro = RC - W / 2, RC + W / 2
loops.append([(ri * math.cos(2 * math.pi * i / NR), ri * math.sin(2 * math.pi * i / NR)) for i in range(NR)])   # centre circle (two loops)
loops.append([(ro * math.cos(2 * math.pi * i / NR), ro * math.sin(2 * math.pi * i / NR)) for i in range(NR)])
for i in range(NR):
    a0, a1 = 2 * math.pi * i / NR, 2 * math.pi * (i + 1) / NR
    shapes.append([(ri * math.cos(a0), ri * math.sin(a0)), (ro * math.cos(a0), ro * math.sin(a0)),
                   (ro * math.cos(a1), ro * math.sin(a1)), (ri * math.cos(a1), ri * math.sin(a1))])
shapes.append([(0.5 * math.cos(2 * math.pi * i / 20), 0.5 * math.sin(2 * math.pi * i / 20)) for i in range(20)])  # centre spot
loops.append(shapes[-1])
PX, PY = 15.0, 13.5                                                                          # penalty box: line at |x|=15, |y|=13.5
XF = HX - 1.0                                                                                # foot of the end ramp
def add_shape(p):
    shapes.append(p)
    loops.append(p)
for s in (-1, 1):
    add_shape([(s * PX - W / 2, -PY - W / 2), (s * PX + W / 2, -PY - W / 2), (s * PX + W / 2, PY + W / 2), (s * PX - W / 2, PY + W / 2)])
    for sy in (-1, 1):
        xa, xb = sorted((s * (PX - W / 2), s * XF))
        add_shape([(xa, sy * PY - W / 2), (xb, sy * PY - W / 2), (xb, sy * PY + W / 2), (xa, sy * PY + W / 2)])
    xa, xb = sorted((s * (HX - W), s * HX))
    add_shape([(xa, -MH), (xb, -MH), (xb, MH), (xa, MH)])                                    # goal line between the posts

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
area_sum, nface, nwhite, nfail, ndup = 0.0, 0, 0, 0, 0
for f, orig in zip(fc, of):
    if 0 not in orig:
        continue
    pts = [vc[i] for i in f]
    if len(set(f)) != len(f):
        ndup += 1
    tris = MG.tessellate_polygon([[Vector((p.x, p.y, 0.0)) for p in pts]])
    t0 = tris[0]
    rx = sum(pts[k].x for k in t0) / 3.0
    ry = sum(pts[k].y for k in t0) / 3.0
    white = any(pip(rx, ry, sh) for sh in shapes)
    cx = rx
    col = WHITE if white else (GR_L if int(math.floor(cx / STRIPE)) % 2 == 0 else GR_D)
    r = mb.face([(p.x, p.y, 0.0) for p in pts], col, hint=(0, 0, 1))
    if r is None:
        nfail += 1
        INFO.setdefault("failed_faces", []).append({"n": len(pts), "area": round(abs(area2([(p.x, p.y) for p in pts])), 3), "orig": list(orig),
                                                    "pts": [[round(p.x, 3), round(p.y, 3)] for p in pts][:40]})
    else:
        nface += 1
        nwhite += 1 if white else 0
        area_sum += abs(area2([(p.x, p.y) for p in pts]))
mb.build("ROAD_pitch")
INFO["pitch"] = {"polys": nface, "white_polys": nwhite, "failed": nfail, "faces_with_repeated_verts": ndup, "area": round(area_sum, 3), "outline_area": round(abs(area2(outline)), 3)}

# ---- goal floors
for nm, s, col in (("ROAD_goal_red", -1, "f0b8c0"), ("ROAD_goal_blue", 1, "a9c9e8")):
    mb = MB()
    x0, x1 = sorted((s * HX, s * (HX + GD)))
    mb.face([(x0, -MH, 0), (x1, -MH, 0), (x1, MH, 0), (x0, MH, 0)], col, hint=(0, 0, 1))
    mb.build(nm)

# ---- base curve ramps (1 m, 45 deg), closed at both ends
mb = MB()
CAPS = []   # vertical triangles that close the ramp wedge at both ends (kept out of ROAD_ so the ramp stays 45 deg only)
for P, foot in ((A, FA), (B, FB)):
    for i in range(len(P) - 1):
        mx = (P[i][0] + P[i + 1][0]) / 2
        col = "a6402f" if mx < 0 else "4f7fb0"
        mb.face([(foot[i][0], foot[i][1], 0), (foot[i + 1][0], foot[i + 1][1], 0), (P[i + 1][0], P[i + 1][1], 1), (P[i][0], P[i][1], 1)], col, hint=(0, 0, 1))
    for idx, sg in ((0, -1), (len(P) - 1, 1)):
        d = (P[1][0] - P[0][0], P[1][1] - P[0][1]) if idx == 0 else (P[-1][0] - P[-2][0], P[-1][1] - P[-2][1])
        col = "a6402f" if P[idx][0] < 0 else "4f7fb0"
        CAPS.append(([(foot[idx][0], foot[idx][1], 0), (P[idx][0], P[idx][1], 1), (P[idx][0], P[idx][1], 0)], col, (sg * d[0], sg * d[1], 0)))
mb.build("ROAD_wall_ramp")

# ---- walls
mb = MB()
for pts_, col_, hint_ in CAPS:
    mb.face(pts_, col_, hint=hint_)
ib = [(0, 1, lambda x, y: CONC), (1, 2, lambda x, y: team(x)), (2, 3, lambda x, y: WHITE)]
ob_ = [(G, 3, lambda x, y: GRAY2)]
for P in (A, B):
    wall_strip(mb, P, 1.0, ib, ob_, lambda x, y: WHITE, lambda x, y: GRAY2)
mb.build("SOLID_walls")

# ---- invisible collision
mb = MB()
cb = [(3, CEIL, lambda x, y: GRAY2)]
for P in (A, B):
    wall_strip(mb, P, 1.0, cb, cb, lambda x, y: GRAY2, lambda x, y: GRAY2)
mo = [(GH, CEIL, lambda x, y: GRAY2)]
wall_strip(mb, [(HX, -M), (HX, M)], 1.0, mo, mo, lambda x, y: GRAY2, lambda x, y: GRAY2)
wall_strip(mb, [(-HX, M), (-HX, -M)], 1.0, mo, mo, lambda x, y: GRAY2, lambda x, y: GRAY2)
mb.build("COL_high_walls")
mb = MB()
mb.box(-(HX + GD + 1.5), HX + GD + 1.5, -(HY + 1.5), HY + 1.5, CEIL, CEIL + 1, GRAY2)
mb.build("COL_ceiling")

# ---- goals
def net_panel(mb, O, U, lu, V, lv, nu, nv, w, N):
    """single non-overlapping grid: node squares + bar segments tile the panel (no crossing strips)."""
    def pt(u, v):
        return tuple(O[i] + U[i] * u + V[i] * v for i in range(3))
    us = [(max(lu * i / nu - w / 2, 0.0), min(lu * i / nu + w / 2, lu)) for i in range(nu + 1)]
    vs = [(max(lv * j / nv - w / 2, 0.0), min(lv * j / nv + w / 2, lv)) for j in range(nv + 1)]
    def quad(ua, ub, va, vb):
        mb.face([pt(ua, va), pt(ub, va), pt(ub, vb), pt(ua, vb)], WHITE, hint=N)
    for j in range(nv + 1):
        for i in range(nu + 1):
            quad(us[i][0], us[i][1], vs[j][0], vs[j][1])
            if i < nu:
                quad(us[i][1], us[i + 1][0], vs[j][0], vs[j][1])
            if j < nv:
                quad(us[i][0], us[i][1], vs[j][1], vs[j + 1][0])

for nm, s, col in (("red", -1, RED), ("blue", 1, BLUE)):
    xg = s * HX                     # goal line
    xi = s * (HX + GD)              # inner face of the back wall
    xo = s * (HX + GD + GT)         # outer face of the back wall
    # frame: U profile (two posts + crossbar), GT thick, GT deep, sticking GT into the field
    mb = MB()
    xf = s * (HX - GT)
    prof = [(-M, G), (-MH, G), (-MH, GH), (MH, GH), (MH, G), (M, G), (M, GH + GT), (-M, GH + GT)]
    n = len(prof)
    mb.face([(xf, y, z) for (y, z) in prof], col, hint=(-s, 0, 0))                    # field-facing cap (back cap touches the box -> omitted)
    for i in range(n):
        (ya, za), (yb, zb) = prof[i], prof[(i + 1) % n]
        if za == G and zb == G:
            continue                                                                  # grounded: no bottom faces
        mb.face([(xf, ya, za), (xg, ya, za), (xg, yb, zb), (xf, yb, zb)], col, hint=(0, zb - za, -(yb - ya)))   # outward normal of a CCW (y,z) profile
    mb.build("SOLID_goal_%s_frame" % nm)
    # box: one shell (outer faces + cavity faces), open to the field
    mb = MB()
    cen = ((xg + xo) / 2, 0, 3.0)
    mb.face([(xo, -M, G), (xo, M, G), (xo, M, GH + GT), (xo, -M, GH + GT)], col, hint=(s, 0, 0))                    # outer back
    for sy in (-1, 1):
        mb.face([(xg, sy * M, G), (xo, sy * M, G), (xo, sy * M, GH + GT), (xg, sy * M, GH + GT)], col, hint=(0, sy, 0))   # outer sides
        mb.face([(xg, sy * MH, 0), (xi, sy * MH, 0), (xi, sy * MH, GH), (xg, sy * MH, GH)], col, hint=(0, -sy, 0))       # cavity sides
    mb.face([(xg, -M, GH + GT), (xo, -M, GH + GT), (xo, M, GH + GT), (xg, M, GH + GT)], col, hint=(0, 0, 1))        # roof top
    mb.face([(xg, -MH, GH), (xi, -MH, GH), (xi, MH, GH), (xg, MH, GH)], col, hint=(0, 0, -1))                       # cavity ceiling
    mb.face([(xi, -MH, 0), (xi, MH, 0), (xi, MH, GH), (xi, -MH, GH)], col, hint=(-s, 0, 0))                         # cavity back
    mb.build("SOLID_goal_%s_box" % nm)
    # net: 4 non-intersecting grids, 5 cm inside the cavity
    mb = MB()
    o = 0.05
    net_panel(mb, (xi - s * o, -(MH - o), 0), (0, 1, 0), 2 * (MH - o), (0, 0, 1), GH - o, 18, 8, 0.1, (-s, 0, 0))
    net_panel(mb, (xg, MH - o, 0), (s, 0, 0), GD - o, (0, 0, 1), GH - o, 9, 8, 0.1, (0, -1, 0))
    net_panel(mb, (xg, -(MH - o), 0), (s, 0, 0), GD - o, (0, 0, 1), GH - o, 9, 8, 0.1, (0, 1, 0))
    net_panel(mb, (xg, -(MH - o), GH - o), (s, 0, 0), GD - o, (0, 1, 0), 2 * (MH - o), 9, 18, 0.1, (0, 0, -1))
    mb.build("DECO_net_%s" % nm)

# ---- stands + crowd (shifted outwards)
SX = HX + 9.0                   # side stands run |x| <= SX ; end stands start at |x| = SX
SY0 = HY + 3.0                  # side stands start at |y| = SY0
rnd = random.Random(7)
SHIRTS = ["d91f1f", "1f47b8", "f5cc1a", "1a8c40", "f2801a", "f2f2ed", "1f66d9", "d9ad33", "5a4a7a", "f0b8c0", "58a6b8"]
SKIN = ["f6c9a8", "c66a3d", "9a5a3c", "734d29"]
mbs, mbc = MB(), MB()
def person(x, y, z):
    sc, sk = rnd.choice(SHIRTS), rnd.choice(SKIN)
    bx(mbc, x - 0.28, x + 0.28, y - 0.22, y + 0.22, z, z + 0.7, sc, skip=("bottom",))
    bx(mbc, x - 0.17, x + 0.17, y - 0.17, y + 0.17, z + 0.7, z + 1.05, sk, skip=("bottom",))
for sy in (1, -1):
    for k in range(3):
        h = 1.4 * (k + 1)
        y0, y1 = sorted((sy * (SY0 + 2 * k), sy * (SY0 + 2 + 2 * k)))
        bx(mbs, -SX, SX, y0, y1, G, h, GRAY1, top=CONC, skip=("bottom",))
        x = -SX + 0.4
        while x <= SX - 0.39:
            person(x, sy * (SY0 + 1 + 2 * k), h)
            x += 0.8
for sx in (1, -1):
    for k in range(3):
        h = 1.4 * (k + 1)
        x0, x1 = sorted((sx * (SX + 2 * k), sx * (SX + 2 + 2 * k)))
        bx(mbs, x0, x1, -HY, HY, G, h, GRAY1, top=CONC, skip=("bottom",))
        y = -HY + 0.4
        while y <= HY - 0.39:
            person(sx * (SX + 1 + 2 * k), y, h)
            y += 0.8
mbs.build("DECO_stands")
mbc.build("DECO_crowd")
SOUT = SX + 6.0                 # outer x of the end stands
SYOUT = SY0 + 6.0               # outer y of the side stands

# ---- flags (behind the goals)
mb = MB()
FXP = HX + GD + GT + 1.3
for sx, col in ((-1, RED), (1, BLUE)):
    for sy in (-1, 1):
        px, py = sx * FXP, sy * (M + 4.4)
        bx(mb, px - 0.1, px + 0.1, py - 0.1, py + 0.1, G, 10, GRAY2, skip=("bottom",))
        ya, yb = (py - 2.8, py - 0.1) if sy > 0 else (py + 0.1, py + 2.8)
        bx(mb, px - 0.03, px + 0.03, ya, yb, 7.6, 9.8, col)
mb.build("DECO_flags")

# ---- floodlights (corners outside the stands)
mb = MB()
LX, LY = SOUT - 2.0 + 0.0, SYOUT - 3.0
for sx in (-1, 1):
    for sy in (-1, 1):
        px, py = sx * LX, sy * LY
        bx(mb, px - 0.35, px + 0.35, py - 0.35, py + 0.35, G, 24, GRAY2, skip=("bottom", "top"))
        bx(mb, px - 3.0, px + 3.0, py - 0.6, py + 0.6, 24, 25.8, "f3e3a0")
mb.build("DECO_floodlights")

# ---- scoreboard (+X end, behind the end stands)
mb = MB()
SB = SOUT + 1.0
bx(mb, SB, SB + 1.0, -11, 11, 8, 15, "29292e")
bx(mb, SB - 0.06, SB, -10.1, 10.1, 8.9, 14.1, "050508", skip=("xp",))
bx(mb, SB + 0.2, SB + 0.8, -7.4, -6.6, G, 8, GRAY1, skip=("bottom", "top"))
bx(mb, SB + 0.2, SB + 0.8, 6.6, 7.4, G, 8, GRAY1, skip=("bottom", "top"))
mb.build("DECO_scoreboard")
# ^ the screen sits 6 cm in front of the board; its back face is omitted (it would touch the board)

# ---- ad boards (stand on the wall top, z=3, on the straight run of the long walls)
mb = MB()
ADS = ["f5cc1a", "1f66d9", "f2801a", "f2f2ed", "1a8c40", "d91f1f"]
NAD = int((2 * (HX - R) - 2.0) // 4)
for sy in (1, -1):
    for i in range(NAD):
        xa = -2.0 * NAD + 4 * i
        ya, yb = sorted((sy * (HY + 0.4), sy * (HY + 0.6)))
        bx(mb, xa, xa + 4, ya, yb, 3.0, 3.8, ADS[(i + (0 if sy > 0 else 3)) % 6], skip=("bottom",))
mb.build("DECO_ad_boards")

# ---- stadium base (slab + tapering island)
BX_, BY_ = SOUT + 3.0, SYOUT + 1.5
mb = MB()
def rect(sx, sy, z):
    return [(sx, -sy, z), (sx, sy, z), (-sx, sy, z), (-sx, -sy, z)]
mb.loft([rect(BX_, BY_, G), rect(BX_, BY_, -1.5), rect(HX + 2, HY + 1, -6.5), rect(12, 8, -10)],
        [GRAY1, "6f7f95", "4f7fb0"], cap_top=CONC, cap_bottom="29292e")
mb.build("DECO_stadium_base")
INFO["base_half"] = [BX_, BY_]

# ---- markers
mk("MK_FIELD_CENTER", (0, 0, 0))
mk("MK_GOAL_RED", (-HX, 0, 0), 90.0, (2 * MH, 1, GH))
mk("MK_GOAL_BLUE", (HX, 0, 0), -90.0, (2 * MH, 1, GH))
mk("MK_BALL_SPAWN", (0, 0, 2.5))
SPX, SPY = 19.0, 8.0
for name, (x, y) in (("MK_SPAWN_1", (-SPX, -SPY)), ("MK_SPAWN_2", (SPX, -SPY)), ("MK_SPAWN_3", (-SPX, SPY)), ("MK_SPAWN_4", (SPX, SPY))):
    mk(name, (x, y, 0.3), face_dir_deg(-x, -y))

# ---- footprint (visible geometry only) for the report
xs, ys = [], []
for o in bpy.data.objects:
    if o.type == "MESH" and not o.name.startswith("COL_"):
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            xs.append(w.x); ys.append(w.y)
INFO["footprint"] = {"x": [round(min(xs), 3), round(max(xs), 3)], "y": [round(min(ys), 3), round(max(ys), 3)],
                     "size_x": round(max(xs) - min(xs), 3), "size_y": round(max(ys) - min(ys), 3)}

new = L.finish(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\FootballField.blend")
per, total = L.stats()
INFO["new_palette_cells"] = new
INFO["tris"] = total
INFO["per"] = per
print("BUILD_INFO " + json.dumps(INFO))
