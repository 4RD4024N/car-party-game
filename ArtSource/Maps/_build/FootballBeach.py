# FUTBOL - "Plaj Kupası" (the Beach Cup), a new layout (docs/MapPlan.md 3.1 #2).
# A tropical beach at noon: a sand pitch 10% wider and shorter than the stadium's, palm-log boards, four sand-dune
# quarter-pipe banks in the corners (8 x 8 x 3.5) with a 3.5 m wall and a net to +12 m behind each, a lifeguard tower
# behind each goal, a beach-bar stand with bleachers on one long side, the turquoise sea beyond the other (+Y here =
# Unity -Z). Animated in Unity (FootballBeachAmbience / DriftWave): palms sway, gulls circle, beach balls bob in the
# sea, and in the last minute the tide comes in (sea, foam line and wet sand creep toward the pitch).
#
# usage: blender -b --factory-startup --python FootballBeach.py -- build [scratch_dir]
#        blender -b --factory-startup --python FootballBeach.py -- render [scratch_dir]
# out:   Assets/_Game/Art/Arenas/FootballBeach.fbx            (the whole scene, prefix rules ROAD_/SOLID_/COL_/DECO_/WATER_/MK_)
#        Assets/_Game/Art/Arenas/FootballBeachDune.fbx        (part, placed by the builder at MK_DUNE_1..4)
#        Assets/_Game/Art/Arenas/FootballBeachLifeguard.fbx   (part, at MK_LIFEGUARD_1..2)
#        Assets/_Game/Art/Arenas/FootballBeachGull.fbx        (part, instanced by the builder, wings DECO_gull_wing_L/R)
#        ArtSource/Maps/FootballBeach.blend (scene with the parts placed, for renders), ArtSource/Maps/_build/FootballBeach_report.json
#        <scratch>/FootballBeach_combined.fbx (scene + placed parts, for the z-fight scan)
# The pitch keeps the mode's mouth (14 x 6 m) and box (6.5 m deep); its goal line is 31.5 m (the stadium's 35 x 0.9):
# the builder scales the pitch frame's X by 31.5 / the mode's goal line so FootballMode's goal checks land here.
import sys, os, math, random, json
import bpy
from mathutils import Vector, Matrix
from mathutils.geometry import delaunay_2d_cdt
import mathutils.geometry as MG

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as L
import crowd_lib as CL
from arena_lib import MB, mk, face_dir_deg, offset_path

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
MODE = ARGS[0] if ARGS else "build"
SCRATCH = ARGS[1] if len(ARGS) > 1 else os.path.join(BASE, "ArtSource", "Maps", "_build", "_tmp")
ART = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "FootballBeach.blend")
REPORT = os.path.join(HERE, "FootballBeach_report.json")
REN = os.path.join(BASE, "ArtSource", "Renders", "Maps")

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

# ---- measures (metres; Blender X along the pitch, Y across, Z up)
HX, HY = 31.5, 26.4          # half length (goal line) / half width: stadium 35 x 24 -> 0.9 x, 1.1 x
RC = 8.0                     # corner arc radius = the dune's reach
DUNE_H = 3.5
MH, GT, GH, GD = 7.0, 0.6, 6.0, 6.5
M = MH + GT
X7 = HX + GD + GT
G = -0.05                    # the beach's sand top outside the boards
WT = 1.0                     # wall thickness
BOARD, DUNEW, NETTOP, CEIL = 2.4, 3.5, 12.0, 18.0
NS = 18                      # segments per corner arc (5 degrees)
NR = 12                      # dune rings
W = 0.25                     # rope line width
SEA0, RISE, GRADE = -0.85, 0.65, 0.05   # sea level, tide rise in the last minute, shore grade
SHORE_Y = 30.0               # the dry flat beach ends here; the shore slopes into the sea beyond
YW0 = SHORE_Y + (G - SEA0) / GRADE      # the waterline at low tide (46)

RED, BLUE = "cc1f1a", "264cb2"
SAND = "e6d3a8"
ROPE = "2a5fa8"
WOOD_A, WOOD_B, WOOD_DK, WOOD_TOP = "b07a45", "9e7a4c", "6b4a2e", "7a5a3c"
BARK_A, BARK_B, CUT = "8a6a38", "7a5a30", "c48d55"
WHITE = "f2f2ed"
LEAF_A, LEAF_B, LEAF_U = "4f8f45", "5c9e4d", "3a7a3a"
THATCH_A, THATCH_B = "b8a56a", "8e7f4c"
SHIRTS = ["d62828", "2a5fa8", "fad940", "3e8a48", "f28c26", "f2f2ed", "3a66c8", "e0b030", "5a4a7a", "f0b8c0", "58a6b8", "ff731a"]
SKIN = ["fadbbd", "c66a3d", "9a5a3c", "734c2e"]

INFO = {"parts": {}}
rnd = random.Random(31)


# ================================================================ helpers
def bx(mb, x0, x1, y0, y1, z0, z1, color, top=None, skip=(), sides=None):
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    f = mb.face
    s = sides or color
    if "top" not in skip: f([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or color, away=c)
    if "bottom" not in skip: f([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], color, away=c)
    if "xp" not in skip: f([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], s, away=c)
    if "xm" not in skip: f([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], s, away=c)
    if "yp" not in skip: f([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], s, away=c)
    if "ym" not in skip: f([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], s, away=c)


def cylz(mb, cx, cy, z0, z1, r0, r1, n, col, top=None, rot=0.0, bottom=False, bcol=None):
    ra = [(cx + r0 * math.cos(rot + 2 * math.pi * i / n), cy + r0 * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]
    rb = [(cx + r1 * math.cos(rot + 2 * math.pi * i / n), cy + r1 * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        mb.face([(ra[i][0], ra[i][1], z0), (ra[j][0], ra[j][1], z0), (rb[j][0], rb[j][1], z1), (rb[i][0], rb[i][1], z1)], col, away=(cx, cy, (z0 + z1) / 2))
    if r1 > 1e-4:
        mb.face([(p[0], p[1], z1) for p in rb], top or col, hint=(0, 0, 1))
    if bottom and r0 > 1e-4:
        mb.face([(p[0], p[1], z0) for p in ra], bcol or col, hint=(0, 0, -1))


def beam(mb, p0, p1, w, col, n=4, rot=0.0):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    if d.length < 1e-6:
        return
    dn = d.normalized()
    ref = Vector((0, 0, 1)) if abs(dn.z) < 0.9 else Vector((1, 0, 0))
    a = dn.cross(ref).normalized()
    b = dn.cross(a).normalized()
    r = w / 2 / math.cos(math.pi / n) if n == 4 else w / 2
    ring = [a * math.cos(rot + math.pi / n + 2 * math.pi * i / n) * r + b * math.sin(rot + math.pi / n + 2 * math.pi * i / n) * r for i in range(n)]
    c = (p0 + p1) / 2
    for i in range(n):
        j = (i + 1) % n
        mb.face([p0 + ring[i], p0 + ring[j], p1 + ring[j], p1 + ring[i]], col, away=c)
    mb.face([p1 + v for v in ring], col, away=c)
    mb.face([p0 + v for v in ring], col, away=c)


def tube(mb, pts, radii, cols, n=6, cap=True, rot=0.0):
    """A bent tube through pts (palm trunk, gull body): rings perpendicular to the path."""
    pts = [Vector(p) for p in pts]
    rings = []
    for i, p in enumerate(pts):
        if i == 0:
            t = pts[1] - pts[0]
        elif i == len(pts) - 1:
            t = pts[-1] - pts[-2]
        else:
            t = pts[i + 1] - pts[i - 1]
        t.normalize()
        ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
        a = t.cross(ref).normalized()
        b = t.cross(a).normalized()
        r = radii[i]
        rings.append([p + (a * math.cos(rot + 2 * math.pi * k / n) + b * math.sin(rot + 2 * math.pi * k / n)) * r for k in range(n)])
    for i in range(len(pts) - 1):
        c = (pts[i] + pts[i + 1]) / 2
        for k in range(n):
            j = (k + 1) % n
            mb.face([rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]], cols[i % len(cols)], away=c)
    if cap:
        if radii[-1] > 1e-4:
            mb.face(rings[-1], cols[-1], hint=tuple(pts[-1] - pts[-2]))
        if radii[0] > 1e-4:
            mb.face(rings[0], cols[0], hint=tuple(pts[0] - pts[1]))


def ellipsoid(mb, c, rx, ry, rz, col, nu=8, nv=5, cols=None):
    c = Vector(c)
    P = []
    for j in range(nv + 1):
        v = math.pi * j / nv - math.pi / 2
        P.append([c + Vector((rx * math.cos(v) * math.cos(2 * math.pi * i / nu), ry * math.cos(v) * math.sin(2 * math.pi * i / nu), rz * math.sin(v))) for i in range(nu)])
    for j in range(nv):
        for i in range(nu):
            k = (i + 1) % nu
            q = [P[j][i], P[j][k], P[j + 1][k], P[j + 1][i]]
            cc = cols(i, j) if cols else col
            mb.face(q, cc, away=c)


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


def person(mb, x, y, z, face=None, shirt=None, look_at=None, sit=False, lod=1, pose=None):
    """One of the beach crowd (the shared spectator, crowd_lib): summer shirts, a sun hat for some, turned to the
    pitch unless told where to look."""
    look = CL.look(rnd, shirts=([shirt] if shirt else SHIRTS), skins=SKIN, pants=("2a5fa8", "e8e4d4", "3e8a48", "16223a", "f28c26"),
                   hairs=("1c1c1e", "5e3419", "2a231f", "e0b030"), shoes=("f2f2ed", "d62828", "2a2a2e"),
                   hat=(["e8e4d4", "fad940", "d62828"] if rnd.random() < 0.35 else None))
    CL.spectator(mb, x, y, z, rnd=rnd, look_at=look_at or (x * 0.5, 0.0), lod=lod, look=look, sit=sit,
                 pose=pose or rnd.choice(("stand", "cheer", "clap", "wave", "stand")))


def smooth(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def pip(px, py, poly):
    inside = False
    n = len(poly)
    for i in range(n):
        x0, y0 = poly[i]
        x1, y1 = poly[(i + 1) % n]
        if (y0 > py) != (y1 > py) and px < (x1 - x0) * (py - y0) / (y1 - y0) + x0:
            inside = not inside
    return inside


def palm(mb, ox, oy, oz, h, lean, seed, fronds=8, coconuts=True, scale=1.0):
    """A palm with its foot at (ox, oy, oz): a curved banded trunk, drooping two-layer fronds, coconuts."""
    pr = random.Random(seed)
    lean = Vector((lean[0], lean[1], 0))
    segs = 7
    base = Vector((ox, oy, oz - 0.3))
    pts, radii = [], []
    for s in range(segs + 1):
        t = s / segs
        pts.append(base + lean * (t * t) + Vector((0, 0, (h + 0.3) * t)))
        radii.append((0.36 - 0.16 * t) * scale)
    tube(mb, pts, radii, [BARK_A, BARK_B], n=6, cap=True, rot=pr.uniform(0, 1))
    top = pts[-1]
    # the crown: a little cone of old frond stubs
    cylz(mb, top.x, top.y, top.z - 0.35 * scale, top.z + 0.25 * scale, 0.32 * scale, 0.05 * scale, 6, "6a4a28", rot=pr.uniform(0, 1))
    for f in range(fronds):
        a = 2 * math.pi * f / fronds + pr.uniform(-0.2, 0.2) + seed
        d = Vector((math.cos(a), math.sin(a), 0))
        side = d.cross(Vector((0, 0, 1)))
        L_ = pr.uniform(4.0, 4.8) * scale
        droop = pr.uniform(1.0, 1.9) * scale
        spine = [top + Vector((0, 0, 0.15 * scale)),
                 top + d * (L_ * 0.35) + Vector((0, 0, 0.75 * scale)),
                 top + d * (L_ * 0.7) + Vector((0, 0, 0.35 * scale)),
                 top + d * L_ - Vector((0, 0, droop))]
        wid = [0.12, 0.85, 0.65, 0.0]
        col = LEAF_A if f % 2 else LEAF_B
        for i in range(3):
            s0, s1 = spine[i], spine[i + 1]
            for sg in (1, -1):
                e0 = s0 + side * (wid[i] * sg * scale) - Vector((0, 0, 0.18 * wid[i] * scale))
                e1 = s1 + side * (wid[i + 1] * sg * scale) - Vector((0, 0, 0.18 * wid[i + 1] * scale))
                up = Vector((0, 0, 0.04 * scale))
                # upper side, and the underside 4 cm below it (a thin leaf, no back-to-back faces)
                if i < 2:
                    mb.face([s0, s1, e1, e0], col, hint=(0, 0, 1))
                    mb.face([s0 - up, s1 - up, e1 - up, e0 - up], LEAF_U, hint=(0, 0, -1))
                else:
                    mb.face([s0, s1, e0], col, hint=(0, 0, 1))
                    mb.face([s0 - up, s1 - up, e0 - up], LEAF_U, hint=(0, 0, -1))
    if coconuts:
        for c in range(3):
            a = c * 2.1 + seed
            cx, cy = top.x + math.cos(a) * 0.3 * scale, top.y + math.sin(a) * 0.3 * scale
            ellipsoid(mb, (cx, cy, top.z - 0.45 * scale), 0.2 * scale, 0.2 * scale, 0.22 * scale, "5a4332", nu=6, nv=3)


# ================================================================ PART: gull (0.8 x 0.6 x 0.2), beak toward -Y
def build_gull():
    mb = MB()
    GW, GB, GD_, YEL = "f2f2ed", "b6bdc4", "1f1f24", "f5cc1a"
    # body: a tapered tube along Y, head at -Y
    tube(mb, [(0, -0.2, 0.0), (0, -0.12, -0.01), (0, 0.02, -0.005), (0, 0.16, 0.005), (0, 0.26, 0.02)],
         [0.035, 0.062, 0.07, 0.045, 0.01], [GW, GW, GW, GW, GW], n=6, cap=True)
    ellipsoid(mb, (0, -0.225, 0.035), 0.045, 0.055, 0.045, GW, nu=6, nv=4)
    # beak and eyes
    beam(mb, (0, -0.27, 0.03), (0, -0.33, 0.022), 0.022, YEL)
    for sx in (-1, 1):
        bx(mb, sx * 0.036, sx * 0.046, -0.245, -0.23, 0.045, 0.06, GD_)
    # tail fan
    mb.face([(0, 0.2, 0.02), (-0.07, 0.3, 0.02), (0.07, 0.3, 0.02)], GB, hint=(0, 0, 1))
    mb.face([(0, 0.2, 0.0), (-0.07, 0.3, 0.0), (0.07, 0.3, 0.0)], GB, hint=(0, 0, -1))
    # little feet tucked under
    for sx in (-1, 1):
        beam(mb, (sx * 0.02, 0.08, -0.05), (sx * 0.02, 0.15, -0.06), 0.012, "f28c26")
    body = mb.build("DECO_gull_body")
    wings = [body]
    for nm, sx in (("DECO_gull_wing_L", -1), ("DECO_gull_wing_R", 1)):
        mb = MB()
        # verts relative to the hinge (the object's origin) at (sx*0.05, -0.04, 0.02)
        th = 0.012
        inner = [(0, -0.06), (0, 0.08)]
        mid = [(sx * 0.17, -0.09), (sx * 0.17, 0.07)]
        tip = [(sx * 0.3, -0.03), (sx * 0.3, 0.05)]
        z_in, z_mid, z_tip = 0.0, 0.05, 0.03
        for (pa, pb, za, zb, col) in ((inner, mid, z_in, z_mid, GB), (mid, tip, z_mid, z_tip, GB)):
            top_q = [(pa[0][0], pa[0][1], za + th), (pb[0][0], pb[0][1], zb + th), (pb[1][0], pb[1][1], zb + th), (pa[1][0], pa[1][1], za + th)]
            bot_q = [(p[0], p[1], p[2] - th * 2) for p in top_q]
            mb.face(top_q, col, hint=(0, 0, 1))
            mb.face(bot_q, GW, hint=(0, 0, -1))
            mb.face([top_q[0], top_q[1], bot_q[1], bot_q[0]], GW, hint=(0, -1, 0))
            mb.face([top_q[3], top_q[2], bot_q[2], bot_q[3]], GW, hint=(0, 1, 0))
        # black tip
        tq = [(tip[0][0], tip[0][1], z_tip + th), (sx * 0.35, 0.0, z_tip + th * 0.5), (tip[1][0], tip[1][1], z_tip + th)]
        mb.face(tq, GD_, hint=(0, 0, 1))
        mb.face([(p[0], p[1], p[2] - th * 2) for p in tq], GD_, hint=(0, 0, -1))
        wings.append(mb.build(nm, loc=(sx * 0.05, -0.04, 0.02)))
    return wings


# ================================================================ PART: lifeguard tower (3 x 3 x 6), front toward -Y
def build_lifeguard():
    mb = MB()
    LEG = "f2f2ed"
    for sx in (-1, 1):
        for sy in (-1, 1):
            beam(mb, (sx * 1.38, sy * 1.38, -0.3), (sx * 1.02, sy * 1.02, 3.0), 0.2, LEG)
    # cross braces on the sides and back (the front keeps the ladder)
    for (p0, p1, q0, q1) in (((-1.3, 1.3), (1.3, 1.3), (-1.12, 1.12), (1.12, 1.12)), ((-1.3, -1.3), (-1.3, 1.3), (-1.12, -1.12), (-1.12, 1.12)),
                             ((1.3, -1.3), (1.3, 1.3), (1.12, -1.12), (1.12, 1.12))):
        # the two bars of an X cross in different planes (10 cm apart), no shared faces
        nx, ny = (0.0, 1.0) if abs(p0[1] - p1[1]) < 1e-6 else (1.0, 0.0)
        sgn = 1.0 if (p0[0] * nx + p0[1] * ny) > 0 else -1.0
        o = 0.1 * sgn
        beam(mb, (p0[0], p0[1], 0.3), (q1[0], q1[1], 2.6), 0.08, "d9d9d3", n=6, rot=0.2)
        beam(mb, (p1[0] + nx * o, p1[1] + ny * o, 0.3), (q0[0] + nx * o, q0[1] + ny * o, 2.6), 0.08, "d9d9d3", n=6, rot=0.5)
    # deck
    bx(mb, -1.45, 1.45, -1.45, 1.45, 3.0, 3.16, "b07a45", sides="8a6a2e")
    # railing round the deck (gap at the front middle for the ladder)
    for (x, y) in [(-1.38, -1.38), (1.38, -1.38), (-1.38, 1.38), (1.38, 1.38), (-0.45, -1.38), (0.45, -1.38), (-1.38, 0), (1.38, 0)]:
        cylz(mb, x, y, 3.16, 3.9, 0.04, 0.04, 6, LEG)
    # top rails (round, each its own height so their ends never share a plane)
    beam(mb, (-1.38, -1.38, 3.93), (-0.45, -1.38, 3.93), 0.07, "e63326", n=6, rot=0.1)
    beam(mb, (0.45, -1.38, 3.93), (1.38, -1.38, 3.93), 0.07, "e63326", n=6, rot=0.1)
    beam(mb, (-1.38, -1.38, 3.97), (-1.38, 1.38, 3.97), 0.07, "e63326", n=6, rot=0.3)
    beam(mb, (1.38, -1.38, 3.97), (1.38, 1.38, 3.97), 0.07, "e63326", n=6, rot=0.3)
    beam(mb, (-1.38, 1.38, 3.95), (1.38, 1.38, 3.95), 0.07, "e63326", n=6, rot=0.5)
    # the hut: striped walls, an open front window band, the lifeguard inside
    hx0, hx1, hy0, hy1, hz0, hz1 = -1.0, 1.0, -0.55, 1.25, 3.16, 5.15
    t = 0.08
    stripe = ["e63326", "f2f2ed"]

    def striped(x0, x1, y0, y1, z0, z1, skip=()):
        n = max(1, int(round((z1 - z0) / 0.33)))
        for k in range(n):
            za, zb = z0 + (z1 - z0) * k / n, z0 + (z1 - z0) * (k + 1) / n
            sk = tuple(skip) + ("top", "bottom")
            bx(mb, x0, x1, y0, y1, za, zb, stripe[k % 2], skip=sk)
    # back wall (full width), side walls (between front and back), front low wall + header
    striped(hx0, hx1, hy1 - t, hy1, hz0, hz1)
    striped(hx0, hx0 + t, hy0, hy1 - t, hz0, hz1, skip=("yp",))
    striped(hx1 - t, hx1, hy0, hy1 - t, hz0, hz1, skip=("yp",))
    striped(hx0 + t, hx1 - t, hy0, hy0 + t, hz0, 4.0, skip=("xp", "xm"))
    bx(mb, hx0 + t, hx1 - t, hy0, hy0 + t, 4.0, 4.02, "f2f2ed", skip=("xp", "xm", "bottom"))
    striped(hx0 + t, hx1 - t, hy0, hy0 + t, 4.85, hz1, skip=("xp", "xm"))
    bx(mb, hx0 + t, hx1 - t, hy0, hy0 + t, 4.83, 4.85, "f2f2ed", skip=("xp", "xm", "top"))
    # a sign board on the header: red cross on white
    bx(mb, -0.3, 0.3, hy0 - 0.06, hy0 - 0.01, 4.88, 5.1, "f2f2ed", skip=())
    bx(mb, -0.04, 0.04, hy0 - 0.085, hy0 - 0.065, 4.92, 5.06, "e63326", skip=("yp",))
    bx(mb, -0.1, -0.04, hy0 - 0.085, hy0 - 0.065, 4.96, 5.02, "e63326", skip=("yp", "xp"))
    bx(mb, 0.04, 0.1, hy0 - 0.085, hy0 - 0.065, 4.96, 5.02, "e63326", skip=("yp", "xm"))
    # the lifeguard on a stool, binoculars
    bx(mb, -0.2, 0.2, 0.1, 0.5, 3.16, 3.6, "4a4034", skip=("bottom",))
    bx(mb, -0.25, 0.25, -0.05, 0.35, 3.6, 4.25, "e63326", skip=("bottom",))
    bx(mb, -0.15, 0.15, -0.02, 0.28, 4.27, 4.6, "c66a3d", skip=("bottom",))
    bx(mb, -0.16, 0.16, -0.06, 0.29, 4.6, 4.66, "fad940", skip=("bottom",))
    bx(mb, -0.12, 0.12, -0.12, -0.03, 4.42, 4.52, "1f1f24")
    # roof: a red hip roof with a white rim, overhanging; its underside covers the hut (no hut top faces)
    rz0, rz1 = hz1 + 0.02, 5.98
    rx0, rx1, ry0, ry1 = -1.3, 1.3, -0.9, 1.5
    bx(mb, rx0, rx1, ry0, ry1, rz0, rz0 + 0.12, "f2f2ed", skip=("top",))
    apex = (0.0, (ry0 + ry1) / 2, rz1)
    corners = [(rx0, ry0), (rx1, ry0), (rx1, ry1), (rx0, ry1)]
    for i in range(4):
        a, b = corners[i], corners[(i + 1) % 4]
        mb.face([(a[0], a[1], rz0 + 0.12), (b[0], b[1], rz0 + 0.12), apex], "cc1f1a", away=(0, apex[1], rz0))
    # ladder up the front
    for sx in (-0.32, 0.32):
        beam(mb, (sx, -1.62, -0.2), (sx, -1.4, 3.1), 0.08, "b07a45")
    for k in range(8):
        z = 0.3 + k * 0.38
        y = -1.62 + (z + 0.2) / 3.3 * 0.22
        beam(mb, (-0.32, y, z), (0.32, y, z), 0.05, "8a6a2e")
    # rescue ring on the side rail, rescue tube, a board leaning on a leg
    n = 10
    rc, rr = (1.42, 0.7, 3.55), 0.28
    ring = [(rc[0], rc[1] + rr * math.cos(2 * math.pi * i / n), rc[2] + rr * math.sin(2 * math.pi * i / n)) for i in range(n + 1)]
    tube(mb, ring, [0.05] * (n + 1), ["ff731a", "f2f2ed"], n=5, cap=False)
    tube(mb, [(-1.52, -0.7, 3.72), (-1.52, -0.6, 3.75), (-1.52, 0.6, 3.75), (-1.52, 0.7, 3.72)], [0.04, 0.09, 0.09, 0.04], ["e63326"], n=6)
    tube(mb, [(1.1, -1.3, -0.05), (1.2, -1.42, 1.1), (1.28, -1.48, 2.2)], [0.05, 0.22, 0.04], ["fad940", "fad940", "fad940"], n=6)
    beam(mb, (1.18, -1.47, 0.6), (1.24, -1.52, 1.7), 0.06, "e63326")
    return [mb.build("DECO_lifeguard")]


# ================================================================ PART: dune (8 x 8 x 3.5), the (+X,+Y) corner; origin at the arc's centre
def dune_h(r, th):
    u = r / RC
    w = smooth(th / (math.pi / 6)) * smooth((math.pi / 2 - th) / (math.pi / 6))
    rip = 0.03 * math.sin(r * 3.1 + th * 3.0) * u
    return (DUNE_H * u ** 2.2 + rip) * w


def dune_rings():
    return [RC * (k / NR) ** 0.75 for k in range(NR + 1)]


def build_dune():
    mb = MB()
    rr = dune_rings()
    ths = [math.radians(90.0 * j / NS) for j in range(NS + 1)]

    def P(k, j):
        r, th = rr[k], ths[j]
        return (r * math.cos(th), r * math.sin(th), dune_h(r, th))
    for k in range(NR):
        for j in range(NS):
            if k == 0:
                mb.face([P(0, 0), P(1, j), P(1, j + 1)], SAND, hint=(0, 0, 1))
            else:
                mb.face([P(k, j), P(k + 1, j), P(k + 1, j + 1), P(k, j + 1)], SAND, hint=(0, 0, 1))
    dune = mb.build("ROAD_dune")
    # marram grass tufts high on the bank, a starfish and shells lower down (no colliders)
    mb = MB()
    dr = random.Random(5)
    for k in range(11):
        r = dr.uniform(5.2, 7.6)
        th = math.radians(dr.uniform(24, 66))
        cx, cy = r * math.cos(th), r * math.sin(th)
        z = dune_h(r, th) - 0.06
        for b in range(5):
            a = dr.uniform(0, 2 * math.pi)
            hgt = dr.uniform(0.35, 0.6)
            lx, ly = math.cos(a) * 0.18, math.sin(a) * 0.18
            col = dr.choice(["8fc35a", "c8d88a", "6fae59"])
            bxp, byp = cx + math.cos(a) * 0.06, cy + math.sin(a) * 0.06
            tri = [(bxp + 0.045 * math.cos(a + q * 2.1), byp + 0.045 * math.sin(a + q * 2.1), z) for q in range(3)]
            tip = (bxp + lx, byp + ly, z + 0.06 + hgt)
            for q in range(3):
                mb.face([tri[q], tri[(q + 1) % 3], tip], col, away=(bxp, byp, z + hgt * 0.4))
    # starfish on the gentle foot of the bank
    r, th = 3.0, math.radians(45)
    sx_, sy_ = r * math.cos(th), r * math.sin(th)
    z = dune_h(r, th)
    star = []
    for i in range(10):
        a = math.pi * i / 5
        rad = 0.32 if i % 2 == 0 else 0.13
        star.append((sx_ + rad * math.cos(a), sy_ + rad * math.sin(a)))
    zt = z + 0.05
    for i in range(10):
        a, b = star[i], star[(i + 1) % 10]
        mb.face([(sx_, sy_, zt + 0.02), (a[0], a[1], zt), (b[0], b[1], zt)], "ff731a", hint=(0, 0, 1))
    for i in range(10):
        a, b = star[i], star[(i + 1) % 10]
        mb.face([(a[0], a[1], z - 0.05), (b[0], b[1], z - 0.05), (b[0], b[1], zt), (a[0], a[1], zt)], "f28c26", away=(sx_, sy_, z))
    for (r, thd, col) in ((4.2, 35, "fadbbd"), (2.4, 58, "f0b8c0")):
        th = math.radians(thd)
        cx, cy = r * math.cos(th), r * math.sin(th)
        z = dune_h(r, th)
        cylz(mb, cx, cy, z - 0.04, z + 0.1, 0.16, 0.02, 7, col)
    deco = mb.build("DECO_dune_bits")
    return [dune, deco]


# ================================================================ SCENE
def half_path():
    pts = [(HX, M), (HX, HY - RC)]
    kinds = ["board"]
    for p in L.arc(HX - RC, HY - RC, RC, 0, 90, NS)[1:]:
        pts.append(p)
        kinds.append("dune")
    pts.append((0.0, HY))
    kinds.append("board")
    pts.append((-(HX - RC), HY))
    kinds.append("board")
    for p in L.arc(-(HX - RC), HY - RC, RC, 90, 180, NS)[1:]:
        pts.append(p)
        kinds.append("dune")
    pts.append((-HX, M))
    kinds.append("board")
    return pts, kinds


A_PTS, A_K = half_path()
B_PTS = [(-x, -y) for (x, y) in A_PTS]
B_K = list(A_K)
WALL_H = {"board": BOARD, "dune": DUNEW}


def wall_run(mb, pts, kinds, logs):
    Po = offset_path(pts, -WT)
    n = len(pts) - 1
    gi = 0
    for k in range(n):
        a, b = Vector((*pts[k], 0)), Vector((*pts[k + 1], 0))
        ao, bo = Vector((*Po[k], 0)), Vector((*Po[k + 1], 0))
        h = WALL_H[kinds[k]]
        d = b - a
        Ln = d.length
        inw = (-d.y, d.x, 0)
        mx = (a.x + b.x) / 2
        team = RED if mx < 0 else BLUE
        nst = max(1, int(round(Ln / 0.6)))
        hb = h - 0.45
        for s in range(nst):
            p0, p1 = a + d * (s / nst), a + d * ((s + 1) / nst)
            mb.face([(p0.x, p0.y, 0), (p1.x, p1.y, 0), (p1.x, p1.y, hb), (p0.x, p0.y, hb)], WOOD_A if gi % 2 == 0 else WOOD_B, hint=inw)
            gi += 1
        mb.face([(a.x, a.y, hb), (b.x, b.y, hb), (b.x, b.y, h), (a.x, a.y, h)], team, hint=inw)
        mb.face([(ao.x, ao.y, G), (bo.x, bo.y, G), (bo.x, bo.y, h), (ao.x, ao.y, h)], WOOD_DK, hint=(-inw[0], -inw[1], 0))
        mb.face([(a.x, a.y, h), (b.x, b.y, h), (bo.x, bo.y, h), (ao.x, ao.y, h)], WOOD_TOP, hint=(0, 0, 1))
        # the palisade of palm logs along the outside
        dn = d.normalized()
        out = Vector((-inw[0], -inw[1], 0)).normalized()
        nl = max(1, int(round(Ln / 0.44)))
        for s in range(nl):
            p = ao + (bo - ao) * ((s + 0.5) / nl) + out * 0.1
            wall_run.n = getattr(wall_run, "n", 0) + 1
            top = h + 0.08 + 0.3 * ((wall_run.n * 0.6180339) % 1.0)
            rot = rnd.uniform(0, 1.0)
            cylz(logs, p.x, p.y, G - 0.3, top, 0.22, 0.22, 6, BARK_A if s % 2 else BARK_B, top=CUT, rot=rot)
    for k in range(1, n):
        h0, h1 = WALL_H[kinds[k - 1]], WALL_H[kinds[k]]
        if h0 == h1:
            continue
        lo, hi = min(h0, h1), max(h0, h1)
        v, vo = pts[k], Po[k]
        t = Vector((pts[k + 1][0] - pts[k - 1][0], pts[k + 1][1] - pts[k - 1][1], 0)).normalized()
        hint = -t if h0 < h1 else t
        mb.face([(v[0], v[1], lo), (vo[0], vo[1], lo), (vo[0], vo[1], hi), (v[0], v[1], hi)], WOOD_DK, hint=tuple(hint))


def hole_polygon():
    Ao, Bo = offset_path(A_PTS, -WT), offset_path(B_PTS, -WT)
    return Ao + [(-X7, M), (-X7, -M)] + Bo + [(X7, -M), (X7, M)]


def ground_d(x, y):
    """How far into the sea (m): the straight shore at +Y, the coasts at the ends, the island's far edges."""
    ax = abs(x)
    return max(y - SHORE_Y, ax - 66.0 - max(0.0, -50.0 - y) * 1.5, ax - 132.0, -172.0 - y)


def ground_h(x, y):
    ax = abs(x)
    d = ground_d(x, y)
    if d > 0:
        return G - GRADE * min(d, 30.0) - 0.25 * max(0.0, d - 30.0)
    h = G
    # jungle hills behind the beach bar (-Y), peaking about y = -115 and falling back to the sea behind
    if y < -46:
        t = smooth((-46 - y) / 50.0) * smooth((y + 170) / 40.0) * smooth((126.0 - ax) / 40.0)
        n = 0.5 + 0.5 * math.sin(x * 0.045 + 1.3) * math.cos(x * 0.021 - y * 0.03)
        h += t * (16 + 22 * n)
    return max(h, -9.0)


def build_scene():
    objs = {}
    # ---------------------------------------------------------- the pitch: sand with blue rope lines cut into it
    outline = []
    rr = dune_rings()
    C = (HX - RC, HY - RC)
    # cross-shaped floor (the corners are the dunes'); the dunes' ring points along their straight edges
    def corner_edge(sx, sy):
        # from (sx*HX, sy*(HY-RC)) in to the corner centre and out to (sx*(HX-RC), sy*HY)
        cx, cy = sx * C[0], sy * C[1]
        e1 = [(cx + sx * r, cy) for r in reversed(rr)]
        e2 = [(cx, cy + sy * r) for r in rr[1:]]
        return e1 + e2
    pts = []
    pts += corner_edge(1, 1)
    e = corner_edge(-1, 1)
    pts += list(reversed(e))
    pts += corner_edge(-1, -1)
    e = corner_edge(1, -1)
    pts += list(reversed(e))
    # make it counter-clockwise and drop duplicates
    out = []
    for p in pts:
        if not out or (abs(p[0] - out[-1][0]) > 1e-6 or abs(p[1] - out[-1][1]) > 1e-6):
            out.append(p)
    a2 = 0.5 * sum(out[i][0] * out[(i + 1) % len(out)][1] - out[(i + 1) % len(out)][0] * out[i][1] for i in range(len(out)))
    outline = out if a2 > 0 else list(reversed(out))

    shapes, loops = [], []

    def add_shape(p):
        shapes.append(p)
        loops.append(p)

    def rect(x0, x1, y0, y1):
        add_shape([(x0, y0), (x1, y0), (x1, y1), (x0, y1)])

    def disc(cx, cy, r, n=20):
        add_shape([(cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n)) for i in range(n)])
    rect(-W / 2, W / 2, -(HY - 0.7), HY - 0.7)
    RCC, NRC = 6.0, 72
    ri, ro = RCC - W / 2, RCC + W / 2
    loops.append([(ri * math.cos(2 * math.pi * i / NRC), ri * math.sin(2 * math.pi * i / NRC)) for i in range(NRC)])
    loops.append([(ro * math.cos(2 * math.pi * i / NRC), ro * math.sin(2 * math.pi * i / NRC)) for i in range(NRC)])
    for i in range(NRC):
        a0, a1 = 2 * math.pi * i / NRC, 2 * math.pi * (i + 1) / NRC
        shapes.append([(ri * math.cos(a0), ri * math.sin(a0)), (ro * math.cos(a0), ro * math.sin(a0)),
                       (ro * math.cos(a1), ro * math.sin(a1)), (ri * math.cos(a1), ri * math.sin(a1))])
    disc(0, 0, 0.45)
    PXL, PY = HX - 15.0, 12.5
    GXL, GY = HX - 5.5, 9.5
    for s in (-1, 1):
        rect(*sorted((s * (PXL - W / 2), s * (PXL + W / 2))), -PY - W / 2, PY + W / 2)
        for sy in (-1, 1):
            rect(*sorted((s * (PXL + W / 2), s * (HX - W))), sy * PY - W / 2, sy * PY + W / 2)
        rect(*sorted((s * (GXL - W / 2), s * (GXL + W / 2))), -GY - W / 2, GY + W / 2)
        for sy in (-1, 1):
            rect(*sorted((s * (GXL + W / 2), s * (HX - W))), sy * GY - W / 2, sy * GY + W / 2)
        rect(*sorted((s * (HX - W), s * HX)), -PY - W / 2, PY + W / 2)
        disc(s * (HX - 11.0), 0, 0.3, 12)

    verts, faces, edges = [], [], []
    faces.append(list(range(len(outline))))
    verts.extend(Vector(q) for q in outline)
    for i in range(len(outline)):
        edges.append((i, (i + 1) % len(outline)))
    for lp in loops:
        base = len(verts)
        verts.extend(Vector(q) for q in lp)
        for i in range(len(lp)):
            edges.append((base + i, base + (i + 1) % len(lp)))
    vc, ed, fc, ov, oe, of = delaunay_2d_cdt(verts, edges, faces, 5, 1e-5)
    mb = MB()
    for f, orig in zip(fc, of):
        if 0 not in orig:
            continue
        pts_ = [vc[i] for i in f]
        tris = MG.tessellate_polygon([[Vector((p.x, p.y, 0.0)) for p in pts_]])
        t0 = tris[0]
        rx = sum(pts_[k].x for k in t0) / 3.0
        ry = sum(pts_[k].y for k in t0) / 3.0
        line = any(pip(rx, ry, sh) for sh in shapes)
        mb.face([(p.x, p.y, 0.0) for p in pts_], ROPE if line else SAND, hint=(0, 0, 1))
    objs["pitch"] = mb.build("ROAD_pitch")

    for nm, s, col in (("ROAD_goal_red", -1, "f0b8c0"), ("ROAD_goal_blue", 1, "8fb4d9")):
        mb = MB()
        x0, x1 = sorted((s * HX, s * (HX + GD)))
        mb.face([(x0, -MH, 0), (x1, -MH, 0), (x1, MH, 0), (x0, MH, 0)], col, hint=(0, 0, 1))
        mb.build(nm)

    # ---------------------------------------------------------- palm-log boards (2.4 m), 3.5 m behind the dunes
    mb, logs = MB(), MB()
    wall_run(mb, A_PTS, A_K, logs)
    wall_run(mb, B_PTS, B_K, logs)
    mb.build("SOLID_walls")
    logs.build("DECO_logs")

    # ---------------------------------------------------------- invisible: walls to the ceiling, the ceiling
    loop = A_PTS + B_PTS + [A_PTS[0]]
    lk = A_K + ["goal"] + B_K + ["goal"]
    z0s = {"board": BOARD, "dune": DUNEW, "goal": GH}
    Po = offset_path(loop, -WT)
    mb = MB()
    for k in range(len(loop) - 1):
        a, b, ao, bo = loop[k], loop[k + 1], Po[k], Po[k + 1]
        z0, z1 = z0s[lk[k]], CEIL + 0.5
        inw = (-(b[1] - a[1]), b[0] - a[0], 0)
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], "4d4d52", hint=inw)
        mb.face([(ao[0], ao[1], z0), (bo[0], bo[1], z0), (bo[0], bo[1], z1), (ao[0], ao[1], z1)], "4d4d52", hint=(-inw[0], -inw[1], 0))
    mb.build("COL_high_walls")
    mb = MB()
    mb.box(-(X7 + 1.5), X7 + 1.5, -(HY + 1.5), HY + 1.5, CEIL, CEIL + 1, "4d4d52")
    mb.build("COL_ceiling")

    # ---------------------------------------------------------- goals (the stadium's, team coloured, white nets)
    for nm, s, col, lite in (("red", -1, RED, "f0b8c0"), ("blue", 1, BLUE, "8fb4d9")):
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
        mb.face([(xo, -M, G), (xo, M, G), (xo, M, GH + GT), (xo, -M, GH + GT)], WOOD_DK, hint=(s, 0, 0))
        for sy in (-1, 1):
            mb.face([(xg, sy * M, G), (xo, sy * M, G), (xo, sy * M, GH + GT), (xg, sy * M, GH + GT)], WOOD_DK, hint=(0, sy, 0))
            mb.face([(xg, sy * MH, 0), (xi, sy * MH, 0), (xi, sy * MH, GH), (xg, sy * MH, GH)], lite, hint=(0, -sy, 0))
        mb.face([(xg, -M, GH + GT), (xo, -M, GH + GT), (xo, M, GH + GT), (xg, M, GH + GT)], THATCH_A, hint=(0, 0, 1))
        mb.face([(xg, -MH, GH), (xi, -MH, GH), (xi, MH, GH), (xg, MH, GH)], lite, hint=(0, 0, -1))
        mb.face([(xi, -MH, 0), (xi, MH, 0), (xi, MH, GH), (xi, -MH, GH)], lite, hint=(-s, 0, 0))
        mb.build("SOLID_goal_%s_box" % nm)
        mb = MB()
        o = 0.05
        net_panel(mb, (xi - s * o, -(MH - o), 0), (0, 1, 0), 2 * (MH - o), (0, 0, 1), GH - o, 18, 8, 0.1, (-s, 0, 0), "efefea")
        net_panel(mb, (xg, MH - o, 0), (s, 0, 0), GD - o, (0, 0, 1), GH - o, 9, 8, 0.1, (0, -1, 0), "efefea")
        net_panel(mb, (xg, -(MH - o), 0), (s, 0, 0), GD - o, (0, 0, 1), GH - o, 9, 8, 0.1, (0, 1, 0), "efefea")
        net_panel(mb, (xg, -(MH - o), GH - o), (s, 0, 0), GD - o, (0, 1, 0), 2 * (MH - o), 9, 18, 0.1, (0, 0, -1), "efefea")
        mb.build("DECO_net_%s" % nm)
        # a thatch fringe along the goal box roof edge, shells strung on it
        mb = MB()
        for sy in (-1, 1):
            y = sy * (M + 0.04)
            k = 0
            xa, xb = sorted((xg, xo))
            nfr = int((xb - xa) / 0.5)
            for i in range(nfr):
                u0, u1 = xa + (xb - xa) * i / nfr, xa + (xb - xa) * (i + 1) / nfr
                mb.face([(u0, y, GH + GT + 0.02), (u1, y, GH + GT + 0.02), ((u0 + u1) / 2, y, GH + GT - 0.45)], THATCH_B, hint=(0, sy, 0))
        y0, y1 = -M - 0.04, M + 0.04
        xb_ = xo + s * 0.04
        nfr = int((y1 - y0) / 0.5)
        for i in range(nfr):
            u0, u1 = y0 + (y1 - y0) * i / nfr, y0 + (y1 - y0) * (i + 1) / nfr
            mb.face([(xb_, u0, GH + GT + 0.02), (xb_, u1, GH + GT + 0.02), (xb_, (u0 + u1) / 2, GH + GT - 0.45)], THATCH_B, hint=(s, 0, 0))
        mb.build("DECO_goal_%s_fringe" % nm)

    # ---------------------------------------------------------- nets behind the dunes (3.5 -> 12 m), posts, corner flags
    mb, posts = MB(), MB()
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * C[0], sy * C[1]
            a0 = {(1, 1): 0, (-1, 1): 90, (-1, -1): 180, (1, -1): 270}[(sx, sy)]
            coarse = L.arc(cx, cy, RC + 0.3, a0, a0 + 90, 6)
            for i in range(len(coarse) - 1):
                p, q = coarse[i], coarse[i + 1]
                U = Vector((q[0] - p[0], q[1] - p[1], 0))
                Ln = U.length
                U.normalize()
                inn = Vector((cx - (p[0] + q[0]) / 2, cy - (p[1] + q[1]) / 2, 0)).normalized()
                net_panel(mb, (p[0], p[1], DUNEW), tuple(U), Ln, (0, 0, 1), NETTOP - DUNEW, 2, 9, 0.05, tuple(inn), "e8e4d4")
                o = -inn * 0.025
                net_panel(mb, (p[0] + o.x, p[1] + o.y, DUNEW), tuple(U), Ln, (0, 0, 1), NETTOP - DUNEW, 2, 9, 0.05, tuple(-inn), "e8e4d4")
            for i, p in enumerate(coarse):
                d = Vector((p[0] - cx, p[1] - cy, 0)).normalized() * 0.3
                px, py = p[0] + d.x, p[1] + d.y
                cylz(posts, px, py, DUNEW, NETTOP + 0.3, 0.09, 0.07, 6, CUT if i % 2 else "a06a3a", top="6b4a2e")
            for i in range(len(coarse) - 1):
                p, q = coarse[i], coarse[i + 1]
                zr = NETTOP + 0.05 + 0.03 * (i % 2)
                beam(posts, (p[0], p[1], zr), (q[0], q[1], zr), 0.06, "e8e4d4", n=6, rot=0.15 * i)
            # the corner flag on the wall top at the arc's middle
            am = math.radians(a0 + 45)
            fx, fy = cx + (RC + 0.55) * math.cos(am), cy + (RC + 0.55) * math.sin(am)
            cylz(posts, fx, fy, DUNEW, DUNEW + 3.0, 0.05, 0.05, 6, WHITE)
            team = RED if sx < 0 else BLUE
            tang = Vector((-math.sin(am), math.cos(am), 0))
            p0 = Vector((fx, fy, DUNEW + 2.95))
            mb_f = [p0 + tang * 0.06, p0 + tang * 0.06 + Vector((0, 0, -0.75)), p0 + tang * 1.05 + Vector((0, 0, -0.36))]
            posts.face(mb_f, team, hint=tuple(Vector((math.cos(am), math.sin(am), 0))))
            posts.face([v - Vector((math.cos(am), math.sin(am), 0)) * 0.02 for v in mb_f], team, hint=tuple(-Vector((math.cos(am), math.sin(am), 0))))
    mb.build("DECO_dune_nets")
    posts.build("DECO_dune_posts")

    # ---------------------------------------------------------- the beach round it (a terrain with the arena cut out)
    hole = hole_polygon()
    verts, edges = [], []

    def near_hole(x, y, m):
        if pip(x, y, hole):
            return True
        for i in range(len(hole)):
            ax_, ay_ = hole[i]
            bx_, by_ = hole[(i + 1) % len(hole)]
            dx, dy = bx_ - ax_, by_ - ay_
            l2 = dx * dx + dy * dy
            t = max(0.0, min(1.0, ((x - ax_) * dx + (y - ay_) * dy) / l2)) if l2 > 0 else 0.0
            if math.hypot(x - (ax_ + t * dx), y - (ay_ + t * dy)) < m:
                return True
        return False
    grid = {}
    xs = list(range(-150, 151, 6))
    ys = list(range(-186, 133, 6))
    for x in xs:
        for y in ys:
            if near_hole(x, y, 1.2):
                continue
            grid[(x, y)] = len(verts)
            verts.append(Vector((x, y)))
    for (yl,) in ((SHORE_Y,), (SHORE_Y + 30,)):
        row = [grid[(x, int(yl))] for x in xs if (x, int(yl)) in grid]
        for i in range(len(row) - 1):
            edges.append((row[i], row[i + 1]))
    hb = len(verts)
    for p in hole:
        verts.append(Vector(p))
    for i in range(len(hole)):
        edges.append((hb + i, hb + (i + 1) % len(hole)))
    vc, ed, fc, ov, oe, of = delaunay_2d_cdt(verts, edges, [], 0, 1e-5)
    mb = MB()
    H = [ground_h(v.x, v.y) for v in vc]
    for f in fc:
        cxm = sum(vc[i].x for i in f) / len(f)
        cym = sum(vc[i].y for i in f) / len(f)
        if pip(cxm, cym, hole):
            continue
        hc = sum(H[i] for i in f) / len(f)
        dd = ground_d(cxm, cym)
        if hc > 1.6:
            n = math.sin(cxm * 0.11 + cym * 0.07)
            col = "4a7838" if n > 0.3 else ("3f7a3a" if n > -0.4 else "5b9040")
        elif hc < SEA0 - 0.12:
            col = "b5ad98"
        else:
            col = SAND
        mb.face([(vc[i].x, vc[i].y, H[i]) for i in f], col, hint=(0, 0, 1))
    mb.build("DECO_ground")

    # ---------------------------------------------------------- the sea (moves up with the tide), foam line, wet sand
    mb = MB()
    SH = (-260.0, 260.0, -1000.0, 170.0)
    mb.face([(SH[0], SH[2], 0), (SH[1], SH[2], 0), (SH[1], SH[3], 0), (SH[0], SH[3], 0)], "79c3e8", hint=(0, 0, 1))
    D = 1600.0
    for q in ([(-D, SH[3]), (D, SH[3]), (D, D), (-D, D)], [(-D, -D), (SH[0], -D), (SH[0], SH[3]), (-D, SH[3])],
              [(SH[1], -D), (D, -D), (D, SH[3]), (SH[1], SH[3])], [(SH[0], -D), (SH[1], -D), (SH[1], SH[2]), (SH[0], SH[2])]):
        mb.face([(p[0], p[1], 0) for p in q], "4d99ff", hint=(0, 0, 1))
    wr = random.Random(9)
    for k in range(16):
        cx, cy = wr.uniform(-200, 200), wr.uniform(62, 160)
        ln = wr.uniform(14, 38)
        segs = 6
        pts_ = [(cx - ln / 2 + ln * i / segs, cy + math.sin(i * 1.3 + k) * 0.8) for i in range(segs + 1)]
        for i in range(segs):
            w0 = 0.35 * math.sin(math.pi * i / segs) + 0.05
            w1 = 0.35 * math.sin(math.pi * (i + 1) / segs) + 0.05
            (x0, y0), (x1, y1) = pts_[i], pts_[i + 1]
            mb.face([(x0, y0 - w0, 0.04), (x1, y1 - w1, 0.04), (x1, y1 + w1, 0.04), (x0, y0 + w0, 0.04)], "f2f2ed", hint=(0, 0, 1))
    objs["sea"] = mb.build("WATER_sea", loc=(0, 0, SEA0))
    # foam: a scalloped white line on the water at the waterline (origin at the waterline)
    mb = MB()
    n = 62
    for i in range(n):
        x0, x1 = -62 + 124 * i / n, -62 + 124 * (i + 1) / n
        ya0 = -0.3 + 0.25 * math.sin(i * 1.7)
        ya1 = -0.3 + 0.25 * math.sin((i + 1) * 1.7)
        yb0 = 1.0 + 0.35 * math.sin(i * 0.9 + 1)
        yb1 = 1.0 + 0.35 * math.sin((i + 1) * 0.9 + 1)
        mb.face([(x0, ya0, 0), (x1, ya1, 0), (x1, yb1, 0), (x0, yb0, 0)], "f2f2ed", hint=(0, 0, 1))
        if i % 3 == 0:  # a second, broken line further out
            mb.face([(x0, 3.0 + ya0, 0), (x1, 3.0 + ya1, 0), (x1, 3.4 + ya1, 0), (x0, 3.4 + ya0, 0)], "e8e4d4", hint=(0, 0, 1))
    objs["foam"] = mb.build("DECO_tide_foam", loc=(0, YW0, SEA0 + 0.08))
    # wet sand: a darker band lying 2 cm over the shore slope, inland of the waterline (rides the slope with the tide)
    mb = MB()
    n = 31
    for i in range(n):
        x0, x1 = -60 + 120 * i / n, -60 + 120 * (i + 1) / n
        yi0 = -2.4 - 0.4 * math.sin(i * 1.3)
        yi1 = -2.4 - 0.4 * math.sin((i + 1) * 1.3)
        ye = 0.8
        mb.face([(x0, yi0, -GRADE * yi0), (x1, yi1, -GRADE * yi1), (x1, ye, -GRADE * ye), (x0, ye, -GRADE * ye)], "b89868", hint=(0, 0, 1))
    objs["wet"] = mb.build("DECO_tide_wet", loc=(0, YW0, SEA0 + 0.02))

    # beach balls bobbing in the sea (origin at the ball's centre)
    cols6 = ["d62828", "fad940", "2a5fa8", "f2f2ed", "3e8a48", "ff731a"]
    for k, (bx_, by_) in enumerate([(-24, 56), (-6, 62), (14, 54), (33, 66), (-42, 70)]):
        mb = MB()
        ellipsoid(mb, (0, 0, 0), 0.6, 0.6, 0.6, WHITE, nu=12, nv=6,
                  cols=lambda i, j: (WHITE if j in (0, 5) else cols6[(i // 2) % 6]))
        mb.build("DECO_beachball_%d" % (k + 1), loc=(bx_, by_, SEA0 + 0.25))
    # a line of swim-zone buoys (rides the tide)
    mb = MB()
    for i in range(16):
        x = -60 + i * 8
        ellipsoid(mb, (x, 0, 0.1), 0.42, 0.42, 0.36, "ff731a" if i % 2 else "fad940", nu=8, nv=4)
        if i < 15:
            beam(mb, (x + 0.4, 0, 0.12), (x + 7.6, 0, 0.12), 0.05, "f2f2ed")
    mb.build("DECO_buoys", loc=(0, 96, SEA0))
    # a sailboat out on the bay (rides the tide)
    mb = MB()
    hull = [(-1.2, -4.2), (1.2, -4.2), (1.5, 0), (1.0, 3.6), (0, 4.6), (-1.0, 3.6), (-1.5, 0)]
    hz0, hz1 = -0.5, 1.0
    for i in range(len(hull)):
        a, b = hull[i], hull[(i + 1) % len(hull)]
        mb.face([(a[0] * 0.8, a[1] * 0.9, hz0), (b[0] * 0.8, b[1] * 0.9, hz0), (b[0], b[1], hz1), (a[0], a[1], hz1)], "f2f2ed" if i % 2 else "2a5fa8", away=(0, 0, 0.2))
    mb.face([(p[0], p[1], hz1) for p in hull], "b07a45", hint=(0, 0, 1))
    cylz(mb, 0, 0.6, hz1, 13.0, 0.12, 0.08, 6, "efefea")
    mb.face([(0.05, 0.9, 2.0), (0.05, 0.9, 12.6), (0.05, -3.6, 2.2)], "f2f2ed", hint=(1, 0, 0))
    mb.face([(-0.05, 0.9, 2.0), (-0.05, 0.9, 12.6), (-0.05, -3.6, 2.2)], "f2f2ed", hint=(-1, 0, 0))
    mb.face([(0.05, 1.1, 2.0), (0.05, 1.1, 11.0), (0.05, 4.4, 1.8)], "e63326", hint=(1, 0, 0))
    mb.face([(-0.05, 1.1, 2.0), (-0.05, 1.1, 11.0), (-0.05, 4.4, 1.8)], "e63326", hint=(-1, 0, 0))
    mb.build("DECO_sailboat", loc=(-78, 150, SEA0))

    # ---------------------------------------------------------- islets on the horizon (static)
    mb = MB()
    for k, (ix, iy, r, hgt) in enumerate([(-170, 250, 26, 7), (150, 320, 34, 10), (40, 460, 22, 6), (-320, 420, 40, 14)]):
        rings = []
        for (rf, z) in ((1.0, -3.0), (0.86, SEA0 + 0.9), (0.62, 1.3), (0.35, hgt * 0.75), (0.12, hgt)):
            rings.append([(ix + r * rf * math.cos(2 * math.pi * i / 14) * (1 + 0.1 * math.sin(i * 2.3 + k)),
                           iy + r * rf * 0.7 * math.sin(2 * math.pi * i / 14) * (1 + 0.1 * math.cos(i * 1.7 + k)), z) for i in range(14)])
        cols_ = [SAND, SAND, "4a7838", "3f7a3a"]
        for j in range(len(rings) - 1):
            for i in range(14):
                q = [rings[j][i], rings[j][(i + 1) % 14], rings[j + 1][(i + 1) % 14], rings[j + 1][i]]
                mb.face(q, cols_[j], away=(ix, iy, -10))
        mb.face(rings[-1], "3f7a3a", hint=(0, 0, 1))
        for p in range(3 + k % 2):
            a = p * 2.2 + k
            palm(mb, ix + math.cos(a) * r * 0.45, iy + math.sin(a) * r * 0.3, 1.2, 9 + p, (math.cos(a) * 1.5, math.sin(a) * 1.5), 100 + k * 7 + p, fronds=6, coconuts=False)
    mb.build("DECO_islets")

    # ---------------------------------------------------------- clouds (no shadows: "cloud" in the name)
    mb = MB()
    cr = random.Random(4)
    for k in range(9):
        a = 2 * math.pi * k / 9 + cr.uniform(-0.2, 0.2)
        rad = cr.uniform(260, 420)
        cx, cy, cz = math.cos(a) * rad, math.sin(a) * rad, cr.uniform(70, 110)
        for b in range(4):
            ellipsoid(mb, (cx + cr.uniform(-18, 18), cy + cr.uniform(-8, 8), cz + cr.uniform(0, 5)), cr.uniform(10, 20), cr.uniform(7, 12), cr.uniform(5, 8), "f2f2f7", nu=8, nv=4)
    mb.build("DECO_clouds")

    # ---------------------------------------------------------- the beach-bar stand (-Y long side): bleachers, the bar
    SY0 = HY + 3.0
    mbs, mbc = MB(), MB()
    for (xa, xb) in ((-25.0, -8.5), (8.5, 25.0)):
        for k in range(3):
            h = 0.9 * (k + 1)
            y0, y1 = -(SY0 + 1.6 + 1.6 * k), -(SY0 + 1.6 * k)
            back = () if k == 2 else ("ym",)
            bx(mbs, xa, xb, y0, y1, G, h, WOOD_DK, top=WOOD_A, skip=("bottom",) + back)
            x = xa + 0.45
            while x <= xb - 0.45:
                if rnd.random() < 0.72:
                    person(mbc, x, -(SY0 + 0.8 + 1.6 * k), h, lod=1 if k < 2 else 2)
                x += 0.9
        # the striped canvas awning over them on bamboo poles
        for x in (xa + 0.3, (xa + xb) / 2, xb - 0.3):
            cylz(mbs, x, -(SY0 + 5.2), G, 5.0, 0.09, 0.09, 6, CUT)
            cylz(mbs, x, -(SY0 - 0.2), G, 4.0, 0.09, 0.09, 6, CUT)
        nstr = int((xb - xa) / 1.5)
        for i in range(nstr):
            u0, u1 = xa + (xb - xa) * i / nstr, xa + (xb - xa) * (i + 1) / nstr
            col = "f2f2ed" if i % 2 else ("d62828" if xa < 0 else "2a5fa8")
            q = [(u0, -(SY0 + 5.4), 5.1), (u1, -(SY0 + 5.4), 5.1), (u1, -(SY0 - 0.4), 4.1), (u0, -(SY0 - 0.4), 4.1)]
            mbs.face(q, col, hint=(0, 0, 1))
            mbs.face([(p[0], p[1], p[2] - 0.04) for p in q], col, hint=(0, 0, -1))
    # the bar: a raised deck, bamboo posts, a counter with stools, shelves of bottles, a thatched hip roof, a surfboard sign
    dy0, dy1 = -(SY0 + 0.4), -(SY0 + 9.0)
    bx(mbs, -6.4, 6.4, dy1, dy0, G, 0.35, WOOD_DK, top=WOOD_A, skip=("bottom",))
    for x in (-6.0, -2.0, 2.0, 6.0):
        for y in (dy0 - 0.35, dy1 + 0.35):
            cylz(mbs, x, y, 0.35, 3.35, 0.13, 0.11, 6, CUT if (x > 0) else "a06a3a")
    cy_ = dy0 - 2.0
    for i in range(18):
        x0, x1 = -4.5 + 9 * i / 18, -4.5 + 9 * (i + 1) / 18
        bx(mbs, x0, x1, cy_ - 0.5, cy_, 0.35, 1.35, CUT if i % 2 else "a06a3a", skip=("bottom", "top") + (("xm",) if i > 0 else ()) + (("xp",) if i < 17 else ()))
    bx(mbs, -4.7, 4.7, cy_ - 0.7, cy_ + 0.25, 1.35, 1.47, "6b4a2e")
    for i in range(7):
        x = -3.6 + i * 1.2
        cylz(mbs, x, cy_ + 0.75, 0.35, 0.95, 0.05, 0.05, 5, "8a8d92")
        cylz(mbs, x, cy_ + 0.75, 0.95, 1.03, 0.24, 0.24, 8, rnd.choice(["d62828", "fad940", "2a5fa8", "3e8a48"]))
        if rnd.random() < 0.6:
            person(mbc, x, cy_ + 0.75, 1.03, look_at=(x, cy_ - 6.0), sit=True, pose=rnd.choice(("stand", "clap", "wave")))
    bx(mbs, -4.2, 4.2, dy1 + 0.6, dy1 + 1.0, 0.35, 2.4, "5a4332", skip=("bottom",))
    for shelf in (1.4, 2.0):
        bx(mbs, -4.0, 4.0, dy1 + 1.01, dy1 + 1.35, shelf, shelf + 0.05, "8a6a2e")
        x = -3.8
        while x < 3.8:
            cylz(mbs, x, dy1 + 1.18, shelf + 0.05, shelf + rnd.uniform(0.3, 0.42), 0.06, 0.03, 5,
                 rnd.choice(["337342", "b58a20", "4d99ff", "9e2e24", "f2f2ed"]))
            x += rnd.uniform(0.25, 0.4)
    for i, x in enumerate((-2.6, 0.0, 2.6)):   # the barkeepers
        person(mbc, x, dy1 + 2.2, 0.35, shirt=["f28c26", "f2f2ed", "f28c26"][i], look_at=(x, dy0 + 8.0), pose="stand")
    # roof: hip roof, thatch, with a fringe
    rx0, rx1, ry0, ry1, rz0 = -7.2, 7.2, dy1 - 0.8, dy0 + 0.8, 3.35
    ridge = [(-3.2, (ry0 + ry1) / 2, 5.9), (3.2, (ry0 + ry1) / 2, 5.9)]
    rc_ = (0, (ry0 + ry1) / 2, rz0)
    bx(mbs, rx0, rx1, ry0, ry1, rz0 - 0.12, rz0, "6b4a2e", skip=("top",))
    mbs.face([(rx0, ry1, rz0), (rx1, ry1, rz0), ridge[1], ridge[0]], THATCH_A, away=rc_)
    mbs.face([(rx1, ry0, rz0), (rx0, ry0, rz0), ridge[0], ridge[1]], THATCH_A, away=rc_)
    mbs.face([(rx0, ry0, rz0), (rx0, ry1, rz0), ridge[0]], THATCH_B, away=rc_)
    mbs.face([(rx1, ry1, rz0), (rx1, ry0, rz0), ridge[1]], THATCH_B, away=rc_)
    for (pa, pb, nrm) in (((rx0, ry1), (rx1, ry1), (0, 1, 0)), ((rx1, ry0), (rx0, ry0), (0, -1, 0)), ((rx0, ry0), (rx0, ry1), (-1, 0, 0)), ((rx1, ry1), (rx1, ry0), (1, 0, 0))):
        Lf = math.hypot(pb[0] - pa[0], pb[1] - pa[1])
        nf = int(Lf / 0.6)
        off = Vector(nrm) * 0.03
        for i in range(nf):
            u0, u1 = i / nf, (i + 1) / nf
            p0 = Vector((pa[0] + (pb[0] - pa[0]) * u0, pa[1] + (pb[1] - pa[1]) * u0, rz0 - 0.12)) + off
            p1 = Vector((pa[0] + (pb[0] - pa[0]) * u1, pa[1] + (pb[1] - pa[1]) * u1, rz0 - 0.12)) + off
            mbs.face([p0, p1, (p0 + p1) / 2 - Vector((0, 0, 0.5))], THATCH_B, hint=nrm)
    # the surfboard sign on the ridge
    sb = [(-3.2, 0.0), (-2.6, 0.55), (2.6, 0.55), (3.2, 0.0), (2.6, -0.55), (-2.6, -0.55)]
    sy_ = (ry0 + ry1) / 2
    for side, col in ((1, "fad940"), (-1, "fad940")):
        mbs.face([(p[0], sy_ + side * 0.08, 6.9 + p[1]) for p in sb], col, hint=(0, side, 0))
    for i in range(len(sb)):
        a, b = sb[i], sb[(i + 1) % len(sb)]
        mbs.face([(a[0], sy_ - 0.08, 6.9 + a[1]), (b[0], sy_ - 0.08, 6.9 + b[1]), (b[0], sy_ + 0.08, 6.9 + b[1]), (a[0], sy_ + 0.08, 6.9 + a[1])], "e63326", away=(0, sy_, 6.9))
    for x in (-1.6, 1.6):
        beam(mbs, (x, sy_, 5.7), (x, sy_, 6.4), 0.1, "6b4a2e")
    mbs.build("DECO_beachbar")
    mbc.build("DECO_crowd")

    # ---------------------------------------------------------- beach life: umbrellas, towels, loungers, surfboards, a sandcastle,
    # tiki torches, a volleyball net, a kayak
    mb = MB()
    stripes = [("d62828", "f2f2ed"), ("2a5fa8", "fad940"), ("3e8a48", "f2f2ed"), ("ff731a", "2a5fa8"), ("f0b8c0", "f2f2ed")]
    spots = [(-48, -20), (-52, -6), (-49, 22), (-56, 14), (48, -22), (53, -6), (49, 20), (57, 10),
             (-34, -40), (-44, -36), (36, -40), (46, -34), (-18, -46), (20, -47)]
    for k, (ux, uy) in enumerate(spots):
        a_, b_ = stripes[k % len(stripes)]
        cylz(mb, ux, uy, G - 0.2, 2.6, 0.05, 0.05, 6, WHITE)
        n = 10
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            p0 = (ux + 2.2 * math.cos(t0), uy + 2.2 * math.sin(t0), 2.1)
            p1 = (ux + 2.2 * math.cos(t1), uy + 2.2 * math.sin(t1), 2.1)
            mb.face([(ux, uy, 2.9), p0, p1], a_ if i % 2 else b_, hint=(0, 0, 1))
            mb.face([(ux, uy, 2.86), (p1[0], p1[1], 2.06), (p0[0], p0[1], 2.06)], a_ if i % 2 else b_, hint=(0, 0, -1))
        tx, ty = ux + 2.0, uy + 0.4
        tcol = stripes[(k + 2) % len(stripes)]
        for i in range(4):
            bx(mb, tx - 0.7, tx + 0.7, ty - 1.0 + 0.5 * i, ty - 0.5 + 0.5 * i, G, G + 0.03, tcol[i % 2], skip=("bottom",) + (("ym",) if i > 0 else ()) + (("yp",) if i < 3 else ()))
        if k % 3 == 0:   # a lounger
            lx, ly = ux - 2.0, uy - 0.3
            bx(mb, lx - 0.35, lx + 0.35, ly - 0.9, ly + 0.5, 0.3, 0.38, "f2f2ed")
            for (sx_, sy2) in ((-0.3, -0.85), (0.3, -0.85), (-0.3, 0.45), (0.3, 0.45)):
                bx(mb, lx + sx_ - 0.03, lx + sx_ + 0.03, ly + sy2 - 0.03, ly + sy2 + 0.03, G, 0.3, "8a8d92", skip=("bottom", "top"))
            q = [(lx - 0.35, ly + 0.5, 0.38), (lx + 0.35, ly + 0.5, 0.38), (lx + 0.35, ly + 1.1, 0.95), (lx - 0.35, ly + 1.1, 0.95)]
            mb.face(q, "f2f2ed", hint=(0, -1, 1))
            mb.face([(p[0], p[1] + 0.03, p[2] - 0.03) for p in q], "8a8d92", hint=(0, 1, -1))
    # surfboards stuck in the sand
    for k, (sx_, sy2, rot) in enumerate([(-44, 6, 0.3), (-44.8, 7.4, -0.2), (44, -6, 0.1), (44.9, -7.2, 0.5), (-12, -40.5, 0.0), (-10.8, -40.8, 0.4), (11, -40.2, -0.3)]):
        col = ["ff731a", "2a5fa8", "fad940", "d62828", "3e8a48", "f0b8c0", "58a6b8"][k]
        prof = [(0, 0), (0.28, 0.4), (0.3, 1.2), (0.2, 2.0), (0, 2.35), (-0.2, 2.0), (-0.3, 1.2), (-0.28, 0.4)]
        cs, sn = math.cos(rot), math.sin(rot)
        P3 = lambda u, v, t: (sx_ + u * cs - t * sn, sy2 + u * sn + t * cs, G - 0.3 + v)
        mb.face([P3(u, v, 0.05) for (u, v) in prof], col, hint=(-sn, cs, 0))
        mb.face([P3(u, v, -0.05) for (u, v) in prof], "f2f2ed", hint=(sn, -cs, 0))
        for i in range(len(prof)):
            (u0, v0), (u1, v1) = prof[i], prof[(i + 1) % len(prof)]
            mb.face([P3(u0, v0, -0.05), P3(u1, v1, -0.05), P3(u1, v1, 0.05), P3(u0, v0, 0.05)], "f2f2ed", away=P3(0, 1.2, 0))
    # sandcastle
    ccx, ccy = -15.5, -50.0
    for (dx, dy) in ((-1.6, -1.6), (1.6, -1.6), (1.6, 1.6), (-1.6, 1.6)):
        cylz(mb, ccx + dx, ccy + dy, G - 0.1, 1.5, 0.6, 0.5, 8, "d8c68a", top="d8c68a")
        for c in range(4):
            a = c * math.pi / 2 + 0.4
            bx(mb, ccx + dx + math.cos(a) * 0.42 - 0.1, ccx + dx + math.cos(a) * 0.42 + 0.1, ccy + dy + math.sin(a) * 0.42 - 0.1, ccy + dy + math.sin(a) * 0.42 + 0.1, 1.5, 1.72, "d8c68a", skip=("bottom",))
    bx(mb, ccx - 1.3, ccx + 1.3, ccy - 1.3, ccy + 1.3, G - 0.1, 1.0, SAND, top="d8c68a", skip=("bottom",))
    cylz(mb, ccx, ccy, 1.0, 2.4, 0.7, 0.55, 8, "d8c68a")
    cylz(mb, ccx, ccy, 2.4, 3.1, 0.4, 0.02, 8, "d8c68a")
    cylz(mb, ccx, ccy, 3.05, 3.9, 0.03, 0.03, 4, "6b4a2e")
    mb.face([(ccx, ccy, 3.85), (ccx, ccy, 3.5), (ccx + 0.6, ccy, 3.68)], "d62828", hint=(0, -1, 0))
    mb.face([(ccx, ccy + 0.01, 3.85), (ccx + 0.6, ccy + 0.01, 3.68), (ccx, ccy + 0.01, 3.5)], "d62828", hint=(0, 1, 0))
    # bucket and spade
    cylz(mb, ccx + 3.0, ccy + 0.5, G - 0.02, 0.45, 0.22, 0.3, 8, "fad940")
    # tiki torches along the bar's front and the stand's ends (flames as orange prisms)
    for (tx, ty) in [(-7.4, -(SY0 + 0.2)), (7.4, -(SY0 + 0.2)), (-26.0, -(SY0 + 0.4)), (26.0, -(SY0 + 0.4)), (-7.4, -(SY0 + 9.4)), (7.4, -(SY0 + 9.4))]:
        cylz(mb, tx, ty, G - 0.2, 2.2, 0.06, 0.05, 5, "6a4a28")
        cylz(mb, tx, ty, 2.2, 2.6, 0.12, 0.15, 6, "5a4332")
        cylz(mb, tx, ty, 2.6, 3.15, 0.13, 0.0, 5, "ff591a")
        cylz(mb, tx + 0.02, ty, 2.62, 2.95, 0.07, 0.0, 5, "ffcc33")
    # string lights between the bar and the awnings
    for (p0, p1) in (((-6.0, -(SY0 + 0.05), 3.3), (-8.8, -(SY0 - 0.2), 3.9)), ((6.0, -(SY0 + 0.05), 3.3), (8.8, -(SY0 - 0.2), 3.9))):
        p0, p1 = Vector(p0), Vector(p1)
        for i in range(8):
            t = (i + 0.5) / 8
            p = p0 + (p1 - p0) * t - Vector((0, 0, 0.35 * math.sin(math.pi * t)))
            bx(mb, p.x - 0.07, p.x + 0.07, p.y - 0.07, p.y + 0.07, p.z - 0.16, p.z, ["ffe27a", "ff2bd6", "22e6ff", "ffcc33"][i % 4])
    # volleyball net at the +X end
    vx, vy = 58.0, -26.0
    for d in (-4.5, 4.5):
        cylz(mb, vx + d, vy, G - 0.2, 2.6, 0.07, 0.07, 6, "efefea")
    net_panel(mb, (vx - 4.5, vy, 1.6), (1, 0, 0), 9.0, (0, 0, 1), 0.9, 12, 3, 0.04, (0, 1, 0), "1f1f24")
    net_panel(mb, (vx - 4.5, vy - 0.02, 1.6), (1, 0, 0), 9.0, (0, 0, 1), 0.9, 12, 3, 0.04, (0, -1, 0), "1f1f24")
    ellipsoid(mb, (vx + 2.0, vy + 3.0, 0.16), 0.2, 0.2, 0.2, "fad940", nu=8, nv=4)
    # a kayak on the sand at the -X end
    kx, ky = -62.0, -14.0
    tube(mb, [(kx, ky - 2.4, 0.15), (kx, ky - 1.2, 0.2), (kx, ky, 0.22), (kx, ky + 1.2, 0.2), (kx, ky + 2.4, 0.15)],
         [0.02, 0.32, 0.38, 0.32, 0.02], ["ff731a"], n=6)
    beam(mb, (kx - 1.0, ky + 0.6, 0.65), (kx + 1.0, ky - 0.6, 0.5), 0.05, "1f1f24")
    mb.build("DECO_beach_things")

    # ---------------------------------------------------------- swaying palms, each its own object with its origin at its foot
    palms = [(-30, -38), (-22, -45), (-6, -48), (5, -47), (24, -44), (32, -36), (-40, -31), (40, -30),
             (-46, -14), (-51, 13), (-60, -2), (48, 17), (55, -14), (61, 4),
             (-37, 30), (-45, 28), (39, 31), (47, 28)]
    for k, (px, py) in enumerate(palms):
        mb = MB()
        lean = Vector((px * 0.4, py, 0)).normalized() * rnd.uniform(1.6, 2.8)
        palm(mb, 0, 0, G, 9.0 + (k % 4) * 1.4, (lean.x, lean.y), k * 13 + 1)
        mb.build("DECO_palm_%02d" % (k + 1), loc=(px, py, G))
    # the jungle on the hills behind (static)
    mb = MB()
    jr = random.Random(77)
    k = 0
    while k < 46:
        x, y = jr.uniform(-145, 145), jr.uniform(-160, -56)
        h = ground_h(x, y)
        if h < 1.0:
            continue
        palm(mb, x, y, h, jr.uniform(8, 13), (jr.uniform(-1.5, 1.5), jr.uniform(-1.5, 1.5)), 500 + k, fronds=6, coconuts=False)
        k += 1
    for k in range(40):
        x, y = jr.uniform(-145, 145), jr.uniform(-150, -52)
        h = ground_h(x, y)
        if h < 0.4:
            continue
        ellipsoid(mb, (x, y, h + 0.6), jr.uniform(2.0, 4.0), jr.uniform(2.0, 4.0), jr.uniform(1.4, 2.4), jr.choice(["3a7a3a", "4f8f45", "2f6a32"]), nu=7, nv=3)
    mb.build("DECO_jungle")

    # ---------------------------------------------------------- the sealed cavity under the centre spot (the second ball waits there)
    mb = MB()
    c0, c1 = -33.0, -27.0
    for (q, nrm) in (([(-3, -3, c0), (3, -3, c0), (3, 3, c0), (-3, 3, c0)], (0, 0, 1)), ([(-3, -3, c1), (3, -3, c1), (3, 3, c1), (-3, 3, c1)], (0, 0, -1)),
                     ([(-3, -3, c0), (3, -3, c0), (3, -3, c1), (-3, -3, c1)], (0, 1, 0)), ([(-3, 3, c0), (3, 3, c0), (3, 3, c1), (-3, 3, c1)], (0, -1, 0)),
                     ([(-3, -3, c0), (-3, 3, c0), (-3, 3, c1), (-3, -3, c1)], (1, 0, 0)), ([(3, -3, c0), (3, 3, c0), (3, 3, c1), (3, -3, c1)], (-1, 0, 0))):
        mb.face(q, "665c52", hint=nrm)
    mb.build("DECO_cavity")

    # ---------------------------------------------------------- markers
    mk("MK_FIELD_CENTER", (0, 0, 0))
    mk("MK_GOAL_RED", (-HX, 0, 0), 90.0, (2 * MH, 1, GH))
    mk("MK_GOAL_BLUE", (HX, 0, 0), -90.0, (2 * MH, 1, GH))
    mk("MK_BALL_SPAWN", (0, 0, 2.5))
    SPX, SPY = 17.0, 8.0
    for name, (x, y) in (("MK_SPAWN_1", (-SPX, -SPY)), ("MK_SPAWN_2", (SPX, -SPY)), ("MK_SPAWN_3", (-SPX, SPY)), ("MK_SPAWN_4", (SPX, SPY))):
        mk(name, (x, y, 0.3), face_dir_deg(-x, -y))
    for i, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        mk("MK_DUNE_%d" % (i + 1), (sx * C[0], sy * C[1], 0.0), {(1, 1): 0, (-1, 1): 90, (-1, -1): 180, (1, -1): 270}[(sx, sy)])
    mk("MK_LIFEGUARD_1", (-(X7 + 5.5), 10.5, G), face_dir_deg(1, -0.35))
    mk("MK_LIFEGUARD_2", (X7 + 5.5, -10.5, G), face_dir_deg(-1, 0.35))
    return objs


# ================================================================ export / scan
def export(path, objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = [o for o in objs if o.type == "MESH"][0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')


def tris(objs):
    return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs if o.type == "MESH")


def bounds(objs):
    lo, hi = [1e9] * 3, [-1e9] * 3
    for o in objs:
        if o.type != "MESH":
            continue
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            for i in range(3):
                lo[i], hi[i] = min(lo[i], w[i]), max(hi[i], w[i])
    return [round(hi[i] - lo[i], 3) for i in range(3)]


PARTS = [("FootballBeachGull", build_gull, (0.8, 0.6, 0.2)), ("FootballBeachLifeguard", build_lifeguard, (3, 3, 6)),
         ("FootballBeachDune", build_dune, (8, 8, 3.5))]


def place_parts():
    """The parts where the builder puts them in Unity (for the combined scan and the renders)."""
    placed = []
    bpy.context.view_layer.update()
    for key, fn, dims in PARTS:
        if key == "FootballBeachGull":
            spots = [(-10, 30, 13, 0.4), (14, 40, 16, 2.2), (30, 52, 11, 4.0), (-28, 46, 15, 1.1), (4, 6, 16, 3.0), (-18, -6, 12, 5.2)]
            for (x, y, z, a) in spots:
                ob = fn()
                bpy.context.view_layer.update()
                M_ = Matrix.Translation((x, y, z)) @ Matrix.Rotation(a, 4, 'Z') @ Matrix.Scale(2.2, 4)
                for o in ob:
                    o.matrix_world = M_ @ o.matrix_world
                placed += ob
            continue
        prefix = "MK_DUNE_" if key == "FootballBeachDune" else "MK_LIFEGUARD_"
        for m in sorted([o for o in bpy.data.objects if o.name.startswith(prefix)], key=lambda o: o.name):
            ob = fn()
            bpy.context.view_layer.update()
            for o in ob:
                o.matrix_world = m.matrix_world.normalized() @ o.matrix_world
            placed += ob
    return placed


def build():
    os.makedirs(SCRATCH, exist_ok=True)
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    for key, fn, dims in PARTS:
        L.new_scene()
        obs = fn()
        path = os.path.join(ART, key + ".fbx")
        export(path, obs)
        INFO["parts"][key] = {"dims": dims, "raw": bounds(obs), "tris": tris(obs), "objects": [o.name for o in obs]}
        print("PART", key, INFO["parts"][key])
    L.new_scene()
    build_scene()
    scene_objs = list(bpy.data.objects)
    export(os.path.join(ART, "FootballBeach.fbx"), scene_objs)
    per, total = L.stats()
    INFO["scene"] = {"tris": total, "objects": per}
    placed = place_parts()
    export(os.path.join(SCRATCH, "FootballBeach_combined.fbx"), scene_objs + placed)
    INFO["new_palette_cells"] = L.finish(OUT_BLEND)
    INFO["snapped"] = {k: v for k, v in _snap.items() if k != v}
    with open(REPORT, "w", encoding="utf-8") as fh:
        json.dump(INFO, fh, indent=1)
    print("BUILD_DONE scene tris", total)


# ================================================================ renders
def render():
    bpy.ops.wm.open_mainfile(filepath=OUT_BLEND)
    os.makedirs(REN, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 14
    try:
        sc.cycles.use_denoising = True
    except Exception:
        pass
    sc.render.resolution_x, sc.render.resolution_y = 512, 288
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("Sky")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.55, 0.78, 1.0, 1.0)
    bg.inputs[1].default_value = 0.9
    sc.world = w
    ld = bpy.data.lights.new("Sun", "SUN")
    ld.energy = 4.0
    ld.angle = 0.03
    sun = bpy.data.objects.new("Sun", ld)
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(28), math.radians(8), math.radians(150))
    for o in bpy.data.objects:
        if o.name.startswith("COL_"):
            o.hide_render = True
    cd = bpy.data.cameras.new("Cam")
    cd.clip_end = 3000
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam

    def shot(name, loc, target, lens=24, ortho=None):
        cam.location = loc
        cd.type = "ORTHO" if ortho else "PERSP"
        if ortho:
            cd.ortho_scale = ortho
        cd.lens = lens
        cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(REN, "FootballBeach_%s.png" % name)
        bpy.ops.render.render(write_still=True)
        print("RENDER", name, flush=True)
    only = ARGS[2].split(",") if len(ARGS) > 2 else None
    views = [
        ("overview_sea", (55, 88, 42), (0, -4, 0), 22),
        ("overview_bar", (-62, -82, 38), (2, 6, 0), 22),
        ("pitch_level", (-26, -9, 2.2), (20, 4, 1.8), 24),
        ("dune", (HX - 21, HY - 16, 2.6), (HX - 3, HY - 3, 1.6), 24),
        ("lifeguard", (-X7 + 4, 24, 6.5), (-X7 - 5.5, 10.5, 3.2), 30),
        ("gull", (-10.9, 27.4, 13.9), (-10, 30, 13), 40),
        ("beachbar", (0, -10, 3.2), (0, -34, 2.6), 24),
        ("sea_low", (0, 16, 10.0), (0, 48, 0), 26),
    ]
    for (nm, loc, tgt, lens) in views:
        if only and nm not in only:
            continue
        shot(nm, loc, tgt, lens)
    if not only or "top" in only:
        shot("top", (0, 0, 160), (0, 0.001, 0), ortho=150)
    if not only or "tide" in only:
        # the last minute: the tide in
        bpy.data.objects["WATER_sea"].location.z += RISE
        for nm in ("DECO_tide_foam", "DECO_tide_wet"):
            bpy.data.objects[nm].location.z += RISE
            bpy.data.objects[nm].location.y -= RISE / GRADE
        shot("tide", (0, 16, 10.0), (0, 48, 0), 26)


if MODE == "render":
    render()
else:
    build()
