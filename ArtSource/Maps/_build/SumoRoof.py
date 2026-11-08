# Gökdelen Tepesi (SUMO, retheme of ARENA_03_cross): a skyscraper's crown at sunset, the city lights coming on far below.
#
# One whole-scene model, Assets/_Game/Art/Arenas/SumoRoof.fbx, root ARENA_03_roof, using the prefix rules
# (ROAD_/SOLID_/ROT_/BRK_/DECO_/MK_) that PrototypeBuilder.SetupPrefixedObjects understands. The play shape is the
# old cross exactly (centre 11, arms 6.5 wide to 22, flared to 8.5 at 28, floor at z 0, rim 0.6 x 0.3, the same
# 8 starts, rmax = hypot(28, 8.5)), so SumoArenaSet / SumoMode keep working unchanged.
#
#   ROAD_SumoRoof_floor            roof pavers (centre), teak balcony decking (arms), glass sky-deck (flares)
#   SOLID_SumoRoof_rim             low steel coping on every edge but the arm ends
#   SOLID_SumoRoof_balustrade      SumoRoofBalustrade: 0.4 m glass balustrade lips at the four arm ends
#   SOLID_SumoRoofAntenna_base     SumoRoofAntenna below 3 m (the only collider part, 2 m octagon)
#   DECO_SumoRoofAntenna_mast      SumoRoofAntenna above 3 m (lattice mast, dishes, red/white bands) - no collider
#   ROT_35_SumoRoofCrane           SumoRoofCrane 28 x 2 x 6: the window-washer BMU, boom overhead, two gondola cradles
#                                  sweeping the centre at car height (reach 8.8 m, as the old sweeper)
#   BRK_ac_n / BRK_tank_n / BRK_cone_n   SumoRoofAC 2.4x2.4x1.8, SumoRoofTank 3 dia x 3, workers' cones (their box
#                                  colliders kept clear of the rim's 0.6 m footprint)
#   DECO_SumoRoof_tower            the skyscraper falling away under the deck, setbacks, mullions
#   DECO_SumoRoofCityBackdrop_*    SumoRoofCityBackdrop: the city 235 m below, a 600 m ring of skyline cards
#   DECO_SumoRoof_env_*            sunset sky dome, clouds, neighbour supertalls
#   DECO_SumoRoof_glow_*           everything that shines (the Unity builder gives them an emissive palette material)
#   DECO_SumoRoof_heli (+ rotor children)  the circling helicopter (animated in Unity)
#   MK_ARENA_CENTER, MK_SPAWN_1..8, MK_ROOF_BEACON, MK_ROOF_LAMP_1..4, MK_ROOF_HELI
#
# usage: blender -b --factory-startup --python ArtSource/Maps/_build/SumoRoof.py [-- norender]
import sys, os, math, random, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy
from mathutils import Vector, Matrix
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "SumoRoof.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SumoRoof.blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "SumoRoof_report.json")
OUT_REN = os.path.join(BASE, "ArtSource", "Renders")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

# ---------------------------------------------------------------- palette: existing cells only
# arena_lib.cell_of would paint an unknown colour into a free cell of the shared city palette; this map must not
# touch the shared palette, so an unknown colour is an error here.
_orig_cell_of = L.cell_of
def _strict_cell_of(hexstr):
    c = _orig_cell_of(hexstr)
    if L._P["new"]:
        raise RuntimeError("colour %s is not a palette cell" % hexstr)
    return c
L.cell_of = _strict_cell_of

UP = (0, 0, 1)
DOWN = (0, 0, -1)
RND = random.Random(303)

# ---------------------------------------------------------------- geometry helpers
def rot2(p, k):
    x, y = p
    for _ in range(k % 4):
        x, y = -y, x
    return (x, y)

def lnorm(a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    l = math.hypot(dx, dy)
    return (-dy / l, dx / l)

def offset_loop(P, d):
    n = len(P)
    out = []
    for i in range(n):
        a, b, c = P[i - 1], P[i], P[(i + 1) % n]
        n1, n2 = lnorm(a, b), lnorm(b, c)
        s = max(1e-3, 1 + n1[0] * n2[0] + n1[1] * n2[1])
        out.append((b[0] + (n1[0] + n2[0]) / s * d, b[1] + (n1[1] + n2[1]) / s * d))
    return out

def circle(n, r, cx=0.0, cy=0.0, a0=0.0):
    return [(cx + r * math.cos(a0 + 2 * math.pi * i / n), cy + r * math.sin(a0 + 2 * math.pi * i / n)) for i in range(n)]

def box(mb, x0, x1, y0, y1, z0, z1, col, top=None, skip=()):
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

def obox(mb, cx, cy, ang, hl, hw, z0, z1, col, top=None, skip=()):
    ca, sa = math.cos(ang), math.sin(ang)
    def P(sx, sy, z):
        return (cx + ca * sx * hl - sa * sy * hw, cy + sa * sx * hl + ca * sy * hw, z)
    c = (cx, cy, (z0 + z1) / 2)
    if "+z" not in skip:
        mb.face([P(-1, -1, z1), P(1, -1, z1), P(1, 1, z1), P(-1, 1, z1)], top or col, away=c)
    if "-z" not in skip:
        mb.face([P(-1, -1, z0), P(1, -1, z0), P(1, 1, z0), P(-1, 1, z0)], col, away=c)
    for tag, (a, b) in (("+x", ((1, -1), (1, 1))), ("+y", ((1, 1), (-1, 1))), ("-x", ((-1, 1), (-1, -1))), ("-y", ((-1, -1), (1, -1)))):
        if tag in skip:
            continue
        mb.face([P(a[0], a[1], z0), P(b[0], b[1], z0), P(b[0], b[1], z1), P(a[0], a[1], z1)], col, away=c)

def prism(mb, poly, z0, z1, col, top=None, bottom=None, side_cols=None):
    """Upright prism over a CCW polygon (convex or not): sides by edge normal, optional top / bottom caps."""
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        nx, ny = b[1] - a[1], -(b[0] - a[0])
        c = side_cols[i % len(side_cols)] if side_cols else col
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], c, hint=(nx, ny, 0))
    if top:
        mb.face([(x, y, z1) for x, y in poly], top, hint=UP)
    if bottom:
        mb.face([(x, y, z0) for x, y in poly], bottom, hint=DOWN)

def cylinder(mb, cx, cy, r, z0, z1, n, col, top=None, bottom=None, a0=None):
    a0 = math.pi / n if a0 is None else a0
    prism(mb, circle(n, r, cx, cy, a0), z0, z1, col, top=top, bottom=bottom)

def ring_prism(mb, n, rin, rout, z0, z1, col, top=None, bottom=None, a0=None, cx=0.0, cy=0.0):
    a0 = math.pi / n if a0 is None else a0
    po, pi_ = circle(n, rout, cx, cy, a0), circle(n, rin, cx, cy, a0)
    for i in range(n):
        j = (i + 1) % n
        mb.face([(po[i][0], po[i][1], z0), (po[j][0], po[j][1], z0), (po[j][0], po[j][1], z1), (po[i][0], po[i][1], z1)], col, away=(cx, cy, (z0 + z1) / 2))
        mid = ((pi_[i][0] + pi_[j][0]) / 2, (pi_[i][1] + pi_[j][1]) / 2)
        mb.face([(pi_[i][0], pi_[i][1], z0), (pi_[j][0], pi_[j][1], z0), (pi_[j][0], pi_[j][1], z1), (pi_[i][0], pi_[i][1], z1)], col,
                hint=(cx - mid[0], cy - mid[1], 0))
        if top:
            mb.face([(pi_[i][0], pi_[i][1], z1), (po[i][0], po[i][1], z1), (po[j][0], po[j][1], z1), (pi_[j][0], pi_[j][1], z1)], top, hint=UP)
        if bottom:
            mb.face([(pi_[i][0], pi_[i][1], z0), (po[i][0], po[i][1], z0), (po[j][0], po[j][1], z0), (pi_[j][0], pi_[j][1], z0)], bottom, hint=DOWN)

def beam(mb, p0, p1, t, col, caps=(True, True), tw=None):
    """Square-section bar from p0 to p1 (width t, depth tw); a bar in a vertical plane keeps its sides parallel to it."""
    p0, p1 = Vector(p0), Vector(p1)
    d = (p1 - p0).normalized()
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((1, 0, 0))
    u = d.cross(ref).normalized()
    v = d.cross(u).normalized()
    hu, hv = t / 2, (tw or t) / 2
    cs = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    A = [p0 + u * (a * hu) + v * (b * hv) for a, b in cs]
    B = [p1 + u * (a * hu) + v * (b * hv) for a, b in cs]
    mid = (p0 + p1) / 2
    for i in range(4):
        j = (i + 1) % 4
        mb.face([A[i], A[j], B[j], B[i]], col, away=mid)
    if caps[0]:
        mb.face(A, col, hint=tuple(-d))
    if caps[1]:
        mb.face(B, col, hint=tuple(d))

def quad_v(mb, a, b, z0, z1, col, toward):
    """Vertical quad over the segment a-b, facing the side of point `toward`."""
    mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col,
            hint=(toward[0] - (a[0] + b[0]) / 2, toward[1] - (a[1] + b[1]) / 2, 0))

def disc_v(mb, centre, normal, r, n, col, r_in=0.0):
    """A vertical disc (or annulus) at `centre` facing `normal` (horizontal)."""
    c = Vector(centre)
    nn = Vector(normal).normalized()
    u = Vector((-nn.y, nn.x, 0)).normalized()
    w = Vector((0, 0, 1))
    pts = [c + u * (r * math.cos(2 * math.pi * i / n)) + w * (r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    if r_in <= 0:
        mb.face(pts, col, hint=tuple(nn))
        return
    ins = [c + u * (r_in * math.cos(2 * math.pi * i / n)) + w * (r_in * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        mb.face([ins[i], pts[i], pts[j], ins[j]], col, hint=tuple(nn))

# ---------------------------------------------------------------- the play shape (= old 03 cross, unchanged)
C_, W_, S_, E_, F_ = 11.0, 6.5, 22.0, 28.0, 8.5
SW_R = 8.8                                          # the cradles' reach (old sweeper half length)
DO, DC, DA = 22.0, 7.6, 1.75                        # spawns: arm distance, centre corner (clear of the 8.8 m sweep and the cones), lateral stagger
RMAX = math.hypot(E_, F_)

def outline():
    base = [(C_, -W_), (S_, -W_), (E_, -F_), (E_, F_), (S_, W_), (C_, W_), (C_, C_)]
    out = []
    for k in range(4):
        out += [rot2(p, k) for p in base]
    return out

OUT = outline()
END_SEGS = {2 + 7 * k for k in range(4)}            # (e,-f)->(e,f) of each arm: glass balustrades

# palette picks (all existing cells)
PAVER_A, PAVER_B = "9A9A94", "8E8D86"
DECK_A, DECK_B = "B07A45", "C48D55"
GLASS_FLOOR_A, GLASS_FLOOR_B = "3B4F60", "2F4468"
STEEL, STEEL_LT, STEEL_DK, STEEL_XDK = "8F979F", "B6BDC4", "5A5F66", "2B2D33"
BMU_Y, BMU_Y2 = "F5CC1A", "E8C547"
WHITE_M, BLUE_M, RED_M = "E6E6EA", "1F47B8", "D91F1F"
GLASS_BAL = "8FB4D9"
WARM, WARM2, AMBER, RED_L, ORANGE_L = "FFE27A", "FFE9A8", "FFD933", "E61A1A", "FF591A"

# ---------------------------------------------------------------- floor, rim, balustrades, decals
def build_floor(root):
    mb = MB()
    gx = [-C_, -W_, -W_ / 2, 0.0, W_ / 2, W_, C_]
    for ix in range(6):
        for iy in range(6):
            x0, x1, y0, y1 = gx[ix], gx[ix + 1], gx[iy], gx[iy + 1]
            mb.face([(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], (PAVER_A, PAVER_B)[(ix + iy) % 2], hint=UP)
    ys = [-W_, -W_ / 2, 0.0, W_ / 2, W_]
    for k in range(4):
        for i in range(4):
            y0, y1 = ys[i], ys[i + 1]
            q = [rot2(p, k) for p in ((C_, y0), (S_, y0), (S_, y1), (C_, y1))]
            mb.face([(x, y, 0) for x, y in q], (DECK_A, DECK_B)[i % 2], hint=UP)
            # the glass sky-deck: each lane in two panels (x 22-25, 25-28), the lane widening with the flare
            def fy(x, y):
                return y * (W_ + (F_ - W_) * (x - S_) / (E_ - S_)) / W_
            for j, (xa, xb) in enumerate(((S_, 25.0), (25.0, E_))):
                q = [rot2(p, k) for p in ((xa, fy(xa, y0)), (xb, fy(xb, y0)), (xb, fy(xb, y1)), (xa, fy(xa, y1)))]
                mb.face([(x, y, 0) for x, y in q], (GLASS_FLOOR_A, GLASS_FLOOR_B)[(i + j) % 2], hint=UP)
    return mb.build("ROAD_SumoRoof_floor", parent=root)

def build_rim(root):
    mb = MB()
    P, Q = OUT, offset_loop(OUT, 0.6)
    n, h, cnt = len(P), 0.3, 0  # a raked kerb: it holds a car creeping to the edge, a real shove still goes over
    for i in range(n):
        if i in END_SEGS:
            continue
        j = (i + 1) % n
        a, b, qa, qb = P[i], P[j], Q[i], Q[j]
        ln = math.hypot(b[0] - a[0], b[1] - a[1])
        m = max(1, int(round(ln / 1.5)))
        nx, ny = lnorm(a, b)
        for s in range(m):
            t0, t1 = s / m, (s + 1) / m
            p0 = (a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0)
            p1 = (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)
            q0 = (qa[0] + (qb[0] - qa[0]) * t0, qa[1] + (qb[1] - qa[1]) * t0)
            q1 = (qa[0] + (qb[0] - qa[0]) * t1, qa[1] + (qb[1] - qa[1]) * t1)
            col = (STEEL, "9AA0A8")[cnt % 2]
            cnt += 1
            mb.face([(p0[0], p0[1], 0), (p1[0], p1[1], 0), (q1[0], q1[1], h), (q0[0], q0[1], h)], col, hint=UP)
            mb.face([(q0[0], q0[1], 0), (q1[0], q1[1], 0), (q1[0], q1[1], h), (q0[0], q0[1], h)], STEEL_DK, hint=(nx, ny, 0))
    return mb.build("SOLID_SumoRoof_rim", parent=root)

BAL_CURB = 0.12
def build_balustrades(root):
    """0.4 m glass balustrades on the arm ends: a steel curb over the rim's footprint, glass, posts, handrail."""
    mb = MB()
    glow = MB()
    Q = offset_loop(OUT, 0.6)
    for k in range(4):
        i = 2 + 7 * k
        P0, P1, Q0, Q1 = OUT[i], OUT[i + 1], Q[i], Q[i + 1]
        # curb: prism over P0-P1-Q1-Q0, no bottom (on the floor)
        poly = [P0, P1, Q1, Q0]
        cp = (sum(p[0] for p in poly) / 4, sum(p[1] for p in poly) / 4)
        for a, b in zip(poly, poly[1:] + poly[:1]):
            mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
            quad_v(mb, a, b, 0.0, BAL_CURB, STEEL_DK, toward=(2 * mid[0] - cp[0], 2 * mid[1] - cp[1]))
        mb.face([(x, y, BAL_CURB) for x, y in poly], STEEL, hint=UP)
        # the glass, posts and rail in the arm's own frame (x out along the arm)
        def R(x, y):
            return rot2((x, y), k)
        def kbox(x0, x1, y0, y1, z0, z1, col, skip=()):
            a, b = R(x0, y0), R(x1, y1)
            box(mb, min(a[0], b[0]), max(a[0], b[0]), min(a[1], b[1]), max(a[1], b[1]), z0, z1, col, skip=skip)
        yl = F_ - 0.75
        kbox(E_ - 0.32, E_ - 0.24, -yl, yl, BAL_CURB, 0.34, GLASS_BAL, skip=("+z", "-z"))
        npost = 11
        for p in range(npost):
            y = -yl + 2 * yl * p / (npost - 1)
            kbox(E_ - 0.36, E_ - 0.20, y - 0.08, y + 0.08, BAL_CURB, 0.34, STEEL_LT, skip=("+z", "-z"))
        kbox(E_ - 0.38, E_ - 0.18, -yl - 0.1, yl + 0.1, 0.34, 0.40, "C9CDD2")
        # warm LED strip along the curb's inner face, 2 cm proud of it
        a, b = Q0, Q1
        nx, ny = lnorm(P0, P1)                      # inward
        a2 = (a[0] + nx * 0.02, a[1] + ny * 0.02)
        b2 = (b[0] + nx * 0.02, b[1] + ny * 0.02)
        # shorten so the strip stays on the curb face (the curb's inner edge runs Q0-Q1)
        t = 0.04
        a3 = (a2[0] + (b2[0] - a2[0]) * t, a2[1] + (b2[1] - a2[1]) * t)
        b3 = (b2[0] + (a2[0] - b2[0]) * t, b2[1] + (a2[1] - b2[1]) * t)
        quad_v(glow, a3, b3, 0.04, 0.09, WARM, toward=(0, 0))
    o = mb.build("SOLID_SumoRoofBalustrade", parent=root)
    g = glow.build("DECO_SumoRoof_glow_balustrade", parent=root)
    return o, g

def build_decals(root):
    mb = MB()
    Z1, Z2 = 0.015, 0.03
    # glass sky-deck frames (+0.015): lane lines broken at the cross strips, cross strips whole
    def fy(x, y):
        return y * (W_ + (F_ - W_) * (x - S_) / (E_ - S_)) / W_
    hw = 0.06
    for k in range(4):
        for y in (-W_ / 2, 0.0, W_ / 2):
            for xa, xb in ((S_ + hw, 25.0 - hw), (25.0 + hw, E_ - 0.62)):
                q = [rot2(p, k) for p in ((xa, fy(xa, y) - hw), (xb, fy(xb, y) - hw), (xb, fy(xb, y) + hw), (xa, fy(xa, y) + hw))]
                mb.face([(x, yy, Z1) for x, yy in q], STEEL, hint=UP)
        for xc in (S_, 25.0):
            ya = fy(xc - hw, W_) - 0.62
            q = [rot2(p, k) for p in ((xc - hw, -ya), (xc + hw, -ya), (xc + hw, ya), (xc - hw, ya))]
            mb.face([(x, yy, Z1) for x, yy in q], STEEL, hint=UP)
    # the BMU's sweep limit: a hazard-dashed ring r 9.2-9.6 (+0.015)
    n = 64
    for i in range(n):
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        r0, r1 = SW_R + 0.4, SW_R + 0.8
        col = BMU_Y if i % 2 == 0 else "1F1F24"
        mb.face([(r0 * math.cos(a), r0 * math.sin(a), Z1), (r1 * math.cos(a), r1 * math.sin(a), Z1),
                 (r1 * math.cos(b), r1 * math.sin(b), Z1), (r0 * math.cos(b), r0 * math.sin(b), Z1)], col, hint=UP)
    # the slewing track round the antenna (+0.015)
    for i in range(32):
        a, b = 2 * math.pi * i / 32, 2 * math.pi * (i + 1) / 32
        r0, r1 = 2.05, 2.45
        mb.face([(r0 * math.cos(a), r0 * math.sin(a), Z1), (r1 * math.cos(a), r1 * math.sin(a), Z1),
                 (r1 * math.cos(b), r1 * math.sin(b), Z1), (r0 * math.cos(b), r0 * math.sin(b), Z1)], STEEL_XDK, hint=UP)
    # a white safety line inset 0.9-1.1 m round the edges (+0.03, above the frames it crosses)
    Pa, Pb = offset_loop(OUT, 0.9), offset_loop(OUT, 1.1)
    for i in range(len(OUT)):
        if i in END_SEGS:
            continue
        j = (i + 1) % len(OUT)
        a, b, qa, qb = Pa[i], Pa[j], Pb[i], Pb[j]
        ln = math.hypot(b[0] - a[0], b[1] - a[1])
        m = max(1, int(round(ln / 1.0)))
        for s in range(0, m, 2):
            t0, t1 = s / m, min(1.0, (s + 1) / m)
            p0 = (a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0)
            p1 = (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)
            q0 = (qa[0] + (qb[0] - qa[0]) * t0, qa[1] + (qb[1] - qa[1]) * t0)
            q1 = (qa[0] + (qb[0] - qa[0]) * t1, qa[1] + (qb[1] - qa[1]) * t1)
            mb.face([(p0[0], p0[1], Z2), (p1[0], p1[1], Z2), (q1[0], q1[1], Z2), (q0[0], q0[1], Z2)], BMU_Y, hint=UP)
    return mb.build("DECO_SumoRoof_decals", parent=root)

def build_deck_lights(root):
    """Little warm lights let into the decking (+0.03) and down-lights under the balconies."""
    mb = MB()
    for k in range(4):
        for y in (-W_ / 2, W_ / 2):
            x = 12.2
            while x < S_ - 0.5:
                q = [rot2(p, k) for p in ((x - 0.14, y - 0.14), (x + 0.14, y - 0.14), (x + 0.14, y + 0.14), (x - 0.14, y + 0.14))]
                mb.face([(a, b, 0.03) for a, b in q], WARM, hint=UP)
                x += 2.4
        # soffit down-lights, 3 cm under the balcony underside
        for x in (13.0, 16.0, 19.0, 22.0, 25.0):
            for y in (-4.0, 0.0, 4.0):
                q = [rot2(p, k) for p in ((x - 0.25, y - 0.25), (x + 0.25, y - 0.25), (x + 0.25, y + 0.25), (x - 0.25, y + 0.25))]
                mb.face([(a, b, -SLAB - 0.03) for a, b in q], WARM2, hint=DOWN)
    return mb.build("DECO_SumoRoof_glow_deck", parent=root)

# ---------------------------------------------------------------- slab edge, tower, brackets
SLAB = 0.9
def build_slab(root):
    mb = MB()
    n = len(OUT)
    for i in range(n):
        a, b = OUT[i], OUT[(i + 1) % n]
        nx, ny = lnorm(a, b)
        mb.face([(a[0], a[1], -SLAB), (b[0], b[1], -SLAB), (b[0], b[1], 0.0), (a[0], a[1], 0.0)], STEEL_DK, hint=(-nx, -ny, 0))
    for k in range(4):
        arm = [rot2(p, k) for p in ((C_, -W_), (S_, -W_), (E_, -F_), (E_, F_), (S_, W_), (C_, W_))]
        mb.face([(x, y, -SLAB) for x, y in arm], "9A9A94", hint=DOWN)
        # steel brackets from the tower face to the balcony's underside
        for y in (-4.6, -1.6, 1.6, 4.6):
            p0 = rot2((C_ - 0.2, y), k)
            p1 = rot2((19.5, y), k)
            beam(mb, (p0[0], p0[1], -9.0), (p1[0], p1[1], -SLAB + 0.12), 0.35, STEEL_DK)
    o = mb.build("DECO_SumoRoof_slab", parent=root)
    # the warm LED line round the deck edge, 3 cm proud of the fascia
    g = MB()
    Po = offset_loop(OUT, -0.03)
    for i in range(n):
        a, b = Po[i], Po[(i + 1) % n]
        nx, ny = lnorm(a, b)
        g.face([(a[0], a[1], -0.36), (b[0], b[1], -0.36), (b[0], b[1], -0.24), (a[0], a[1], -0.24)], WARM, hint=(-nx, -ny, 0))
    gg = g.build("DECO_SumoRoof_glow_fascia", parent=root)
    return o, gg

TOWER = [(11.0, -SLAB, -62.0), (14.5, -62.0, -128.0), (18.0, -128.0, -235.0)]
GROUND_Z = -235.0

def build_tower(root):
    mb = MB()
    lit = MB()
    for si, (h, zt, zb) in enumerate(TOWER):
        sq = [(h, -h), (h, h), (-h, h), (-h, -h)]
        prism(mb, sq, zb, zt, GLASS_FLOOR_B if si == 0 else ("3B4F60" if si == 1 else "4A5866"))
        if si > 0:
            ph = TOWER[si - 1][0]
            # the setback terrace round the narrower block above
            for k in range(4):
                q = [rot2(p, k) for p in ((ph, -ph), (h, -h), (h, h), (ph, ph))]
                mb.face([(x, y, zt) for x, y in q], "8E8E88", hint=UP)
                # a planter hedge strip on each terrace (lifted boxes, no bottom)
                a, b = rot2(((ph + h) / 2 - 0.6, -ph + 1.0), k), rot2(((ph + h) / 2 + 0.6, ph - 1.0), k)
                box(mb, min(a[0], b[0]), max(a[0], b[0]), min(a[1], b[1]), max(a[1], b[1]), zt, zt + 0.9, "4E7343", skip=("-z",))
        # mullion fins
        nf = int(round(2 * h / 2.75))
        ztop_f = zt - 0.05 if si == 0 else zt
        for k in range(4):
            for f in range(1, nf):
                y = -h + 2 * h * f / nf
                a, b = rot2((h, y - 0.09), k), rot2((h + 0.3, y + 0.09), k)
                box(mb, min(a[0], b[0]), max(a[0], b[0]), min(a[1], b[1]), max(a[1], b[1]), zb, ztop_f, STEEL,
                    skip=("-z",) + (("+z",) if si == 0 else ()) + ({0: "-x", 1: "-y", 2: "+x", 3: "+y"}[k],))
        # spandrel bands
        step = 4.0 if si < 2 else 6.0
        z = zt - (3.0 if si == 0 else 2.0)
        rows = []
        while z > zb + 1.0:
            rows.append(z)
            for k in range(4):
                a, b = rot2((h, -h), k), rot2((h + 0.12, h), k)
                box(mb, min(a[0], b[0]), max(a[0], b[0]), min(a[1], b[1]), max(a[1], b[1]), z - 0.5, z, "6F8496" if si == 0 else STEEL_DK,
                    skip=({0: "-x", 1: "-y", 2: "+x", 3: "+y"}[k],))
            z -= step
        # lit windows: the sky lounge under the deck all lit, the rest here and there
        for k in range(4):
            for f in range(nf):
                y0 = -h + 2 * h * f / nf + 0.2
                y1 = -h + 2 * h * (f + 1) / nf - 0.2
                bands = [zt - 0.05] + rows
                for r in range(len(bands) - 1):
                    top, bot = bands[r] - (0.55 if r else 0.3), bands[r + 1] + 0.05
                    if top - bot < 0.8:
                        continue
                    on = (si == 0 and r == 0) or RND.random() < (0.32 if si == 0 else 0.22)
                    if not on:
                        continue
                    col = RND.choice((WARM, WARM2, WARM, AMBER))
                    a, b = rot2((h + 0.05, y0), k), rot2((h + 0.05, y1), k)
                    quad_v(lit, a, b, bot + 0.3, top - 0.1, col, toward=rot2((h + 10, 0), k))
    t = mb.build("DECO_SumoRoof_tower", parent=root)
    l = lit.build("DECO_SumoRoof_glow_tower", parent=root)
    return t, l

# ---------------------------------------------------------------- antenna (SumoRoofAntenna 2 x 2 x 18)
def build_antenna(root):
    base = MB()
    oct_ = circle(8, 1.0, a0=math.pi / 8)
    prism(base, oct_, 0.0, 3.0, "9A9A94", top=STEEL_DK)
    # dark plinth band and a steel band near the top, 2 cm proud
    ring_prism(base, 8, 0.999, 1.02, 0.0, 0.42, "3A3C41", top="3A3C41", a0=math.pi / 8)
    ring_prism(base, 8, 0.999, 1.02, 2.62, 2.8, STEEL, top=STEEL, bottom=STEEL, a0=math.pi / 8)
    # a service door and a vent, proud
    box(base, 0.95, 1.0, -0.35, 0.35, 0.42, 2.1, STEEL_DK, skip=("-x",))
    box(base, -1.0, -0.95, -0.3, 0.3, 1.2, 1.8, "62666C", skip=("+x",))
    o = base.build("SOLID_SumoRoofAntenna_base", parent=root)

    mast = MB()
    glow = MB()
    z0, z1 = 2.95, 17.2
    w0, w1 = 0.7, 0.25
    def half(z):
        return w0 + (w1 - w0) * (z - z0) / (z1 - z0)
    secs = 9
    zs = [z0 + (z1 - z0) * i / secs for i in range(secs + 1)]
    for i in range(secs):
        za, zb = zs[i], zs[i + 1]
        col = RED_M if i % 2 == 0 else "F2F2ED"
        ha, hb = half(za), half(zb)
        for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
            beam(mast, (sx * ha, sy * ha, za), (sx * hb, sy * hb, zb), 0.12, col, caps=(i == 0, i == secs - 1))
        # one horizontal and one diagonal brace per face
        corners = [(1, 1), (-1, 1), (-1, -1), (1, -1)]
        for f in range(4):
            (ax, ay), (bx, by) = corners[f], corners[(f + 1) % 4]
            ins = 0.1 / (2 * hb)
            pa = (ax * hb + (bx - ax) * hb * ins, ay * hb + (by - ay) * hb * ins, zb)
            pb = (bx * hb - (bx - ax) * hb * ins, by * hb - (by - ay) * hb * ins, zb)
            beam(mast, pa, pb, 0.06, col)
            if i % 2 == 0:
                beam(mast, (ax * ha, ay * ha, za + 0.06), (bx * hb, by * hb, zb - 0.06), 0.05, col)
            else:
                beam(mast, (bx * ha, by * ha, za + 0.06), (ax * hb, ay * hb, zb - 0.06), 0.05, col)
    # microwave drums and sector panels
    for z, dirs in ((7.6, ((1, 0), (0, 1))), (10.8, ((-1, 0), (0, -1)))):
        hz = half(z)
        for dx, dy in dirs:
            c = (dx * (hz + 0.28), dy * (hz + 0.28), z)
            n = 12
            ax = Vector((dx, dy, 0))
            u = Vector((-dy, dx, 0))
            w = Vector((0, 0, 1))
            back = [Vector(c) - ax * 0.15 + u * (0.42 * math.cos(2 * math.pi * i / n)) + w * (0.42 * math.sin(2 * math.pi * i / n)) for i in range(n)]
            front = [p + ax * 0.32 for p in back]
            for i in range(n):
                j = (i + 1) % n
                mast.face([back[i], back[j], front[j], front[i]], WHITE_M, away=Vector(c) + ax * 0.01)
            mast.face(front, "3A3C41", hint=tuple(ax))
            mast.face(back, WHITE_M, hint=tuple(-ax))
    for k in range(3):
        a = math.radians(30 + 120 * k)
        hz = half(13.4)
        cx, cy = math.cos(a) * (hz + 0.2), math.sin(a) * (hz + 0.2)
        obox(mast, cx, cy, a, 0.08, 0.16, 12.8, 14.2, "D9D9D3")
    # spire
    box(mast, -0.05, 0.05, -0.05, 0.05, z1 - 0.1, 18.0, STEEL_LT)
    m = mast.build("DECO_SumoRoofAntenna_mast", parent=root)
    # the blinking red lights: the beacon on top, obstruction lights halfway
    box(glow, -0.17, 0.17, -0.17, 0.17, 17.62, 17.9, RED_L)
    for sx, sy in ((1, 1), (-1, -1)):
        hz = half(10.2)
        box(glow, sx * hz - 0.1, sx * hz + 0.1, sy * hz - 0.1, sy * hz + 0.1, 10.1, 10.35, RED_L)
    g = glow.build("DECO_SumoRoof_glow_beacon", parent=root)
    mk("MK_ROOF_BEACON", (0, 0, 17.8), parent=root)
    return o, m, g

# ---------------------------------------------------------------- the window-washer crane (SumoRoofCrane 28 x 2 x 6)
RING_FLAT = 1.9 * math.cos(math.pi / 8) + 0.002     # just outside the upper ring's flat face along the boom

def build_crane(root):
    mb = MB()
    tips = MB()
    a8 = math.pi / 8
    # lower slewing collar round the antenna plinth and the upper ring the boom hangs off (both clear the mast)
    ring_prism(mb, 8, 1.22, 1.9, 0.01, 1.1, BMU_Y, top=STEEL_XDK, a0=a8)
    ring_prism(mb, 8, 1.22, 1.9, 4.5, 5.4, BMU_Y, top=STEEL_XDK, bottom=BMU_Y, a0=a8)
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        obox(mb, 1.5 * math.cos(a), 1.5 * math.sin(a), a, 0.2, 0.2, 1.1, 4.5, STEEL_XDK, skip=("+z", "-z"))
    for s in (1, -1):
        def X(x):
            return s * x
        def sbox(x0, x1, y0, y1, z0, z1, col, top=None, skip=()):
            xa, xb = sorted((X(x0), X(x1)))
            sk = tuple({"+x": "-x", "-x": "+x"}.get(t, t) if s < 0 else t for t in skip)
            box(mb, xa, xb, y0, y1, z0, z1, col, top=top, skip=sk)
        # boom: chords, verticals, diagonals, cross members (x 1.7 -> 13.4, ends buried in ring / head)
        for y in (-0.45, 0.45):
            sbox(RING_FLAT, 13.4, y - 0.075, y + 0.075, 4.5, 4.65, BMU_Y, skip=("-x", "+x"))
            sbox(RING_FLAT, 13.4, y - 0.075, y + 0.075, 5.25, 5.4, BMU_Y, skip=("-x", "+x"))
        xs = [2.0 + 1.425 * i for i in range(9)]
        for i, x in enumerate(xs):
            for y in (-0.45, 0.45):
                sbox(x - 0.05, x + 0.05, y - 0.05, y + 0.05, 4.65, 5.25, BMU_Y2, skip=("+z", "-z"))
            sbox(x - 0.05, x + 0.05, -0.45, 0.45, 5.27, 5.38, BMU_Y2, skip=("+y", "-y"))
            sbox(x - 0.05, x + 0.05, -0.45, 0.45, 4.52, 4.63, BMU_Y2, skip=("+y", "-y"))
            if i < len(xs) - 1:
                for y in (-0.45, 0.45):
                    beam(mb, (X(x + 0.05), y, 4.66), (X(xs[i + 1] - 0.05), y, 5.24), 0.08, BMU_Y2)
        # winch house on the boom (y +-1: the crane's 2 m width), its roof a little bigger
        sbox(2.3, 4.7, -0.95, 0.95, 5.4, 5.9, BMU_Y, skip=("-z", "+z"))
        sbox(2.25, 4.75, -1.0, 1.0, 5.9, 6.0, STEEL_XDK)
        sbox(3.0, 4.0, 0.95, 0.97, 5.5, 5.8, "3B4F60", skip=("-y",))
        sbox(3.0, 4.0, -0.97, -0.95, 5.5, 5.8, "3B4F60", skip=("+y",))
        # boom head with its pulley
        sbox(13.3, 14.0, -0.6, 0.6, 4.3, 5.5, STEEL_XDK, top=BMU_Y)
        n = 10
        cx, cz = X(13.65), 4.25
        ring = [(cx + 0.32 * math.cos(2 * math.pi * i / n), cz + 0.32 * math.sin(2 * math.pi * i / n)) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            mb.face([(ring[i][0], -0.12, ring[i][1]), (ring[j][0], -0.12, ring[j][1]), (ring[j][0], 0.12, ring[j][1]), (ring[i][0], 0.12, ring[i][1])], STEEL, away=(cx, 0, cz))
        mb.face([(p[0], 0.12, p[1]) for p in ring], STEEL_LT, hint=(0, 1, 0))
        mb.face([(p[0], -0.12, p[1]) for p in ring], STEEL_LT, hint=(0, -1, 0))
        # orange tip lights (their own glowing child)
        xa, xb = sorted((X(13.5), X(13.8)))
        box(tips, xa, xb, -0.15, 0.15, 5.5, 5.7, ORANGE_L, skip=("-z",))
        # hanger from the collar to the cradle
        sbox(1.7, 2.05, -0.2, 0.2, 0.5, 0.8, STEEL_XDK, skip=("-x", "+x"))
        # the cradle (the sweeper): body, blue band, rails and posts, a worker
        sbox(2.0, SW_R, -0.6, 0.6, 0.3, 0.95, WHITE_M)
        sbox(2.1, SW_R - 0.1, 0.6, 0.62, 0.55, 0.72, BLUE_M, skip=("-y",))
        sbox(2.1, SW_R - 0.1, -0.62, -0.6, 0.55, 0.72, BLUE_M, skip=("+y",))
        sbox(SW_R, SW_R + 0.02, -0.5, 0.5, 0.55, 0.72, BLUE_M, skip=("-x",))
        for y0, y1 in ((0.5, 0.6), (-0.6, -0.5)):
            sbox(2.0, SW_R, y0, y1, 1.18, 1.3, STEEL_LT)
            for x in (2.05, 3.6, 5.2, 6.8, SW_R - 0.05):
                sbox(x - 0.04, x + 0.04, y0, y1, 0.95, 1.18, STEEL_LT, skip=("+z", "-z"))
        sbox(SW_R - 0.1, SW_R, -0.5, 0.5, 1.18, 1.3, STEEL_LT, skip=("+y", "-y"))
        sbox(2.0, 2.1, -0.5, 0.5, 1.18, 1.3, STEEL_LT, skip=("+y", "-y"))
        # cables from the boom's bottom chords to the rails
        for x in (2.9, 8.2):
            for y in (-0.5, 0.5):
                sbox(x - 0.02, x + 0.02, y - 0.02, y + 0.02, 1.3, 4.5, "2A2A2E", skip=("+z", "-z"))
        # the window washer, squeegee pole up
        wx = 5.9 if s > 0 else 4.4
        sbox(wx - 0.2, wx + 0.2, -0.18, 0.18, 0.95, 1.55, "FF8A1F", skip=("-z",))
        sbox(wx - 0.12, wx + 0.12, -0.12, 0.12, 1.55, 1.8, "F6C9A8", skip=("-z",))
        sbox(wx - 0.16, wx + 0.16, -0.16, 0.16, 1.8, 1.9, BMU_Y, skip=("-z",))
        sbox(wx + 0.2, wx + 0.26, 0.05, 0.11, 1.05, 2.3, STEEL_LT, skip=("-x",))
    ob = mb.build("ROT_35_SumoRoofCrane", parent=root)
    tl = tips.build("DECO_SumoRoof_glow_cranetips", parent=ob)
    # rest on the diagonal, between the arms
    R = Matrix.Rotation(math.radians(45.0), 4, "Z")
    for o in (ob, tl):
        o.data.transform(R)
        o.data.update()
    return ob, tl

# ---------------------------------------------------------------- breakables: AC units, water tanks, cones
_brk = {}
def brk_name(kind):
    _brk[kind] = _brk.get(kind, 0) + 1
    return "BRK_%s_%d" % (kind, _brk[kind])

def mb_ac_v2():
    mb = MB()
    for x in (-0.9, 0.9):
        box(mb, x - 0.1, x + 0.1, -1.2, 1.2, 0.0, 0.12, STEEL_XDK, skip=("-z",))
    box(mb, -1.15, 1.15, -1.15, 1.15, 0.12, 1.55, "C9CDD2", top="B6BDC4", skip=("-z",))
    for sx in (1, -1):
        for i in range(6):
            z = 0.32 + i * 0.19
            x0, x1 = (1.15, 1.19) if sx > 0 else (-1.19, -1.15)
            box(mb, x0, x1, -0.95, 0.95, z, z + 0.1, STEEL, skip=("-x",) if sx > 0 else ("+x",))
    for y in (-0.55, 0.55):
        ring_prism(mb, 12, 0.38, 0.5, 1.55, 1.8, STEEL_DK, top=STEEL_DK, cx=0.0, cy=y)
        cylinder(mb, 0.0, y, 0.38, 1.55, 1.72, 12, "2A2A2E", top="2A2A2E")
        cylinder(mb, 0.0, y, 0.09, 1.72, 1.77, 8, STEEL_LT, top=STEEL_LT)
        for k in range(3):
            a = k * 2 * math.pi / 3 + 0.3
            obox(mb, 0.24 * math.cos(a), y + 0.24 * math.sin(a), a, 0.13, 0.06, 1.72, 1.74, STEEL_LT, skip=("-z",))
    box(mb, 0.6, 0.72, -1.21, -1.15, 0.12, 1.3, "A65C2A", skip=("+y",))
    box(mb, -0.6, 0.1, -1.165, -1.15, 1.05, 1.35, BMU_Y, skip=("+y",))
    return mb

def mb_tank():
    """SumoRoofTank 3 dia x 3: a staved wooden water tank on a steel stand, hoops, conical roof, hatch."""
    mb = MB()
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        box(mb, 0.95 * math.cos(a) - 0.1, 0.95 * math.cos(a) + 0.1, 0.95 * math.sin(a) - 0.1, 0.95 * math.sin(a) + 0.1, 0.0, 0.42, STEEL_XDK, skip=("-z", "+z"))
    cylinder(mb, 0, 0, 1.25, 0.42, 0.5, 16, STEEL_DK, bottom=STEEL_DK)
    n = 16
    P = circle(n, 1.45, a0=math.pi / n)
    for i in range(n):
        j = (i + 1) % n
        col = ("9A5A3C", "8A6A2E")[i % 2]
        quad_v(mb, P[i], P[j], 0.5, 2.55, col, toward=(3 * (P[i][0] + P[j][0]), 3 * (P[i][1] + P[j][1])))
    mb.face([(x, y, 0.5) for x, y in P], "6E4330", hint=DOWN)
    for z in (0.75, 1.3, 1.85, 2.35):
        ring_prism(mb, n, 1.4499, 1.5, z, z + 0.08, "3A3C41", top="3A3C41", bottom="3A3C41")
    # conical roof with a little overhang and a finial
    Pr = circle(n, 1.5, a0=math.pi / n)
    apex = (0, 0, 3.0 - 0.12)
    for i in range(n):
        j = (i + 1) % n
        mb.face([(Pr[i][0], Pr[i][1], 2.55), (Pr[j][0], Pr[j][1], 2.55), apex], "5E3419", away=(0, 0, 2.0))
    ring = [(x, y, 2.55) for x, y in Pr]
    mb.face(ring, "6E4330", hint=DOWN)
    box(mb, -0.05, 0.05, -0.05, 0.05, 2.8, 3.0, STEEL_XDK)
    return mb

def mb_cone():
    mb = MB()
    mb.box(-0.35, 0.35, -0.35, 0.35, 0, 0.05, "1F1F24", bottom=False)
    rings = [[(x, y, z) for x, y in circle(8, r)] for r, z in ((0.26, 0.05), (0.19, 0.28), (0.15, 0.42), (0.06, 0.7))]
    cols = ["F2801A", "F2F2ED", "F2801A"]
    for k in range(3):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(8):
            j = (i + 1) % 8
            mb.face([r0[i], r0[j], r1[j], r1[i]], cols[k], away=(0, 0, (r0[0][2] + r1[0][2]) / 2))
    mb.face(rings[-1], "F2801A", hint=UP)
    return mb

def build_breakables(root):
    names = []
    for k in range(4):
        x, y = rot2((24.6, 5.0), k)
        names.append(mb_ac_v2().build(brk_name("ac"), loc=(x, y, 0.0), parent=root).name)
    for k in range(4):
        x, y = rot2((24.4, -4.6), k)
        names.append(mb_tank().build(brk_name("tank"), loc=(x, y, 0.0), parent=root).name)
    for x, y in ((9.3, 9.3), (-9.3, 9.3), (-9.3, -9.3), (9.3, -9.3)):
        names.append(mb_cone().build(brk_name("cone"), loc=(x, y, 0.0), parent=root).name)
    return names

# ---------------------------------------------------------------- the city below (SumoRoofCityBackdrop)
CITY_R = 470.0
CARD_R = 600.0
FACADES = ["6F7F95", "4A5866", "7A8FA0", "8F979F", "B5553C", "C46A45", "D9C79E", "62666C", "9A9A94", "2F4468", "B5AD98"]

def build_city(root):
    ground = MB()
    n = 64
    P = circle(n, 660.0)
    ground.face([(x, y, GROUND_Z) for x, y in P], "2B2B30", hint=UP)
    g = ground.build("DECO_SumoRoofCityBackdrop_ground", parent=root)

    streets = MB()
    blds = MB()
    lit = MB()
    reds = MB()
    pitch, sw = 44.0, 1.4
    lines = [pitch * i for i in range(-11, 12)]
    zl = GROUND_Z + 0.04
    lim = CITY_R + 20
    for x in lines:                       # north-south avenues, whole
        span = math.sqrt(max(0.0, lim * lim - x * x))
        if span < 10:
            continue
        streets.face([(x - sw / 2, -span, zl), (x + sw / 2, -span, zl), (x + sw / 2, span, zl), (x - sw / 2, span, zl)], AMBER, hint=UP)
    for y in lines:                       # cross streets, broken at the avenues
        span = math.sqrt(max(0.0, lim * lim - y * y))
        for i in range(len(lines) - 1):
            xa, xb = lines[i] + sw / 2 + 0.6, lines[i + 1] - sw / 2 - 0.6
            if xb < -span or xa > span:
                continue
            xa, xb = max(xa, -span), min(xb, span)
            streets.face([(xa, y - sw / 2 * 0.8, zl), (xb, y - sw / 2 * 0.8, zl), (xb, y + sw / 2 * 0.8, zl), (xa, y + sw / 2 * 0.8, zl)], WARM, hint=UP)
    # plaza round the tower: a lit ring
    for i in range(48):
        a, b = 2 * math.pi * i / 48, 2 * math.pi * (i + 1) / 48
        r0, r1, zr = 26.0, 27.2, zl + 0.03
        streets.face([(r0 * math.cos(a), r0 * math.sin(a), zr), (r1 * math.cos(a), r1 * math.sin(a), zr),
                      (r1 * math.cos(b), r1 * math.sin(b), zr), (r0 * math.cos(b), r0 * math.sin(b), zr)], WARM2, hint=UP)
    s = streets.build("DECO_SumoRoof_glow_streets", parent=root)

    nb = 0
    for i in range(len(lines) - 1):
        for j in range(len(lines) - 1):
            bx0, bx1 = lines[i] + 6.0, lines[i + 1] - 6.0
            by0, by1 = lines[j] + 6.0, lines[j + 1] - 6.0
            cx, cy = (bx0 + bx1) / 2, (by0 + by1) / 2
            r = math.hypot(cx, cy)
            if r > CITY_R or (abs(cx) < 50 and abs(cy) < 50):
                continue
            if any(math.hypot(cx - tx, cy - ty) < tr + 30 for tx, ty, tr in NEIGHBOUR_SPOTS):
                continue
            # 1, 2 or 4 buildings per block, 2+ m apart
            split = RND.choice((1, 2, 2, 4, 4))
            cells = []
            if split == 1:
                cells = [(bx0, bx1, by0, by1)]
            elif split == 2:
                xm = (bx0 + bx1) / 2 + RND.uniform(-4, 4)
                cells = [(bx0, xm - 1.2, by0, by1), (xm + 1.2, bx1, by0, by1)]
            else:
                xm, ym = (bx0 + bx1) / 2 + RND.uniform(-3, 3), (by0 + by1) / 2 + RND.uniform(-3, 3)
                cells = [(bx0, xm - 1.2, by0, ym - 1.2), (xm + 1.2, bx1, by0, ym - 1.2), (bx0, xm - 1.2, ym + 1.2, by1), (xm + 1.2, bx1, ym + 1.2, by1)]
            for (x0, x1, y0, y1) in cells:
                ins = RND.uniform(0.5, 2.5)
                x0, x1, y0, y1 = x0 + ins, x1 - ins, y0 + ins, y1 - ins
                near = max(0.0, 1.0 - r / CITY_R)
                # far below the crown: most roofs 150-210 m under the deck, a few taller ones
                h = RND.uniform(12, 42) + near * RND.uniform(8, 55)
                if RND.random() < 0.05 + 0.08 * near:
                    h += RND.uniform(20, 55)
                h = min(h, 135.0)
                zt = GROUND_Z + h
                col = RND.choice(FACADES)
                box(blds, x0, x1, y0, y1, GROUND_Z, zt, col, top=RND.choice(("47494F", "55555B", "3A3A40")), skip=("-z",))
                nb += 1
                if h > 50 and RND.random() < 0.6:
                    d = min(x1 - x0, y1 - y0) * 0.22
                    h2 = RND.uniform(6, 18)
                    box(blds, x0 + d, x1 - d, y0 + d, y1 - d, zt, zt + h2, col, top="3A3A40", skip=("-z",))
                    zt2 = zt + h2
                else:
                    zt2 = zt
                if h > 85:
                    cx2, cy2 = (x0 + x1) / 2, (y0 + y1) / 2
                    box(reds, cx2 - 0.8, cx2 + 0.8, cy2 - 0.8, cy2 + 0.8, zt2, zt2 + 1.2, RED_L, skip=("-z",))
                # lit windows, 8 cm proud
                cnt = 0
                for side in range(4):
                    if side == 0:
                        a, b, nrm = (x1, y0), (x1, y1), (1, 0)
                    elif side == 1:
                        a, b, nrm = (x1, y1), (x0, y1), (0, 1)
                    elif side == 2:
                        a, b, nrm = (x0, y1), (x0, y0), (-1, 0)
                    else:
                        a, b, nrm = (x0, y0), (x1, y0), (0, -1)
                    ln = math.hypot(b[0] - a[0], b[1] - a[1])
                    cols_ = max(1, int(ln / 4.0))
                    floors = max(1, int((h - 4) / 3.6))
                    p_on = 0.07 + 0.06 * near
                    for fz in range(floors):
                        for c in range(cols_):
                            if cnt >= 14 or RND.random() > p_on:
                                continue
                            t0, t1 = (c + 0.2) / cols_, (c + 0.8) / cols_
                            pa = (a[0] + (b[0] - a[0]) * t0 + nrm[0] * 0.08, a[1] + (b[1] - a[1]) * t0 + nrm[1] * 0.08)
                            pb = (a[0] + (b[0] - a[0]) * t1 + nrm[0] * 0.08, a[1] + (b[1] - a[1]) * t1 + nrm[1] * 0.08)
                            z0 = GROUND_Z + 4 + fz * 3.6
                            quad_v(lit, pa, pb, z0, z0 + 1.6, RND.choice((WARM, WARM, WARM2, AMBER)),
                                   toward=(pa[0] + nrm[0] * 5, pa[1] + nrm[1] * 5))
                            cnt += 1
    b = blds.build("DECO_SumoRoofCityBackdrop_blocks", parent=root)

    # the skyline cards: two rings of stepped silhouettes (strips side by side, never overlapping)
    cards = MB()
    for ring_r, cnt_, cols, hmin, hmax in ((CARD_R, 84, ("2F4468", "24608F", "40335A"), 70, 250), (CARD_R - 45, 70, ("4A5866", "46657D", "2F4468"), 50, 190)):
        for i in range(cnt_):
            a0, a1 = 2 * math.pi * i / cnt_, 2 * math.pi * (i + 1) / cnt_
            col = cols[i % len(cols)]
            strips = 3
            for sidx in range(strips):
                aa = a0 + (a1 - a0) * sidx / strips
                ab = a0 + (a1 - a0) * (sidx + 1) / strips
                h = RND.uniform(hmin, hmax) * (0.6 if RND.random() < 0.3 else 1.0)
                pa, pb = (ring_r * math.cos(aa), ring_r * math.sin(aa)), (ring_r * math.cos(ab), ring_r * math.sin(ab))
                quad_v(cards, pa, pb, GROUND_Z, GROUND_Z + h, col, toward=(0, 0))
                # windows on the card, 0.6 m in front of it
                slots = [(c, r) for c in range(4) for r in range(int((h - 14) / 9))]
                RND.shuffle(slots)
                for (cc, rw) in slots[:max(0, int(h / 30))]:
                    t = 0.2 + 0.2 * cc
                    am = aa + (ab - aa) * t
                    rr = ring_r - 0.6
                    da = 1.4 / rr
                    z0 = GROUND_Z + 8 + rw * 9
                    quad_v(lit, (rr * math.cos(am - da), rr * math.sin(am - da)), (rr * math.cos(am + da), rr * math.sin(am + da)), z0, z0 + 1.8,
                           RND.choice((WARM, WARM2, AMBER)), toward=(0, 0))
                if h > 200 and RND.random() < 0.5:
                    am = (aa + ab) / 2
                    rr = ring_r - 0.6
                    da = 1.0 / rr
                    quad_v(reds, (rr * math.cos(am - da), rr * math.sin(am - da)), (rr * math.cos(am + da), rr * math.sin(am + da)),
                           GROUND_Z + h - 2.5, GROUND_Z + h - 0.5, RED_L, toward=(0, 0))
    c = cards.build("DECO_SumoRoofCityBackdrop_cards", parent=root)
    l = lit.build("DECO_SumoRoof_glow_city", parent=root)
    rd = reds.build("DECO_SumoRoof_glow_aviation", parent=root)
    return [g, s, b, c, l, rd], nb

# ---------------------------------------------------------------- neighbour supertalls
# (x, y, footprint radius): kept clear of the sun's direction and of each other
NEIGHBOUR_SPOTS = []
def plan_neighbours():
    spots = [(20, 175, 16), (78, 255, 14), (205, 210, 15), (255, 330, 18), (322, 240, 13)]
    NEIGHBOUR_SPOTS.clear()
    for az, r, fr in spots:
        a = math.radians(az)
        NEIGHBOUR_SPOTS.append((r * math.cos(a), r * math.sin(a), fr))

def build_neighbours(root):
    mb = MB()
    lit = MB()
    red = MB()
    tops = [-28.0, 18.0, -8.0, 42.0, -55.0]
    for idx, ((cx, cy, fr), zt) in enumerate(zip(NEIGHBOUR_SPOTS, tops)):
        kind = idx
        facade = ("6F8496", "4A5866", "7A8FA0", "2F4468", "2F5E9E")[idx]
        zb = GROUND_Z
        rings_for_lights = []
        if kind == 0:      # chamfered octagon prism + spire
            poly = circle(8, fr, cx, cy, math.pi / 8)
            prism(mb, poly, zb, zt, facade, top="47494F")
            box(mb, cx - 0.4, cx + 0.4, cy - 0.4, cy + 0.4, zt, zt + 22, STEEL_LT, skip=("-z",))
            rings_for_lights.append((poly, zb, zt))
            beacon = (cx, cy, zt + 22)
        elif kind == 1:    # art deco setbacks with a crown
            z = zb
            w = fr
            for k, frac in enumerate((0.55, 0.8, 1.0)):
                z1 = zb + (zt - zb) * frac
                sq = [(cx + w, cy - w), (cx + w, cy + w), (cx - w, cy + w), (cx - w, cy - w)]
                prism(mb, sq, z, z1, facade, top="8E8D86")
                rings_for_lights.append((sq, z, z1))
                z = z1
                w *= 0.72
            for k in range(4):
                a = math.radians(45 + 90 * k)
                obox(mb, cx + w * 0.9 * math.cos(a), cy + w * 0.9 * math.sin(a), a, 0.4, 0.4, z, z + 9, "D9C79E", skip=("-z",))
            beacon = (cx, cy, z + 9)
            box(mb, cx - 0.5, cx + 0.5, cy - 0.5, cy + 0.5, z, z + 9, STEEL_LT, skip=("-z",))
        elif kind == 2:    # round tower with a ring top
            poly = circle(16, fr, cx, cy)
            prism(mb, poly, zb, zt, facade, top="47494F")
            ring_prism(mb, 16, fr - 2.0, fr + 0.6, zt, zt + 5.0, STEEL, top=STEEL, bottom=STEEL, cx=cx, cy=cy)
            rings_for_lights.append((poly, zb, zt))
            beacon = (cx, cy, zt + 5.0)
        elif kind == 3:    # tapered square supertall with an antenna
            rings = [(fr, zb), (fr * 0.8, zb + (zt - zb) * 0.6), (fr * 0.5, zt)]
            for (ra, za), (rb, zb2) in zip(rings, rings[1:]):
                A = [(cx + ra * math.cos(a), cy + ra * math.sin(a)) for a in (math.pi / 4 + k * math.pi / 2 for k in range(4))]
                B = [(cx + rb * math.cos(a), cy + rb * math.sin(a)) for a in (math.pi / 4 + k * math.pi / 2 for k in range(4))]
                for i in range(4):
                    j = (i + 1) % 4
                    mb.face([(A[i][0], A[i][1], za), (A[j][0], A[j][1], za), (B[j][0], B[j][1], zb2), (B[i][0], B[i][1], zb2)], facade, away=(cx, cy, (za + zb2) / 2))
            Bt = [(cx + fr * 0.5 * math.cos(a), cy + fr * 0.5 * math.sin(a)) for a in (math.pi / 4 + k * math.pi / 2 for k in range(4))]
            mb.face([(x, y, zt) for x, y in Bt], "3A3A40", hint=UP)
            box(mb, cx - 0.6, cx + 0.6, cy - 0.6, cy + 0.6, zt, zt + 30, "F2F2ED", skip=("-z",))
            beacon = (cx, cy, zt + 30)
            rings_for_lights.append(("taper", rings))
        else:              # slab tower with a helipad top
            sq = [(cx + fr * 1.6, cy - fr * 0.7), (cx + fr * 1.6, cy + fr * 0.7), (cx - fr * 1.6, cy + fr * 0.7), (cx - fr * 1.6, cy - fr * 0.7)]
            prism(mb, sq, zb, zt, facade, top="47494F")
            cylinder(mb, cx, cy, fr * 0.6, zt, zt + 1.2, 16, STEEL_DK, top="2B2B30")
            rings_for_lights.append((sq, zb, zt))
            beacon = (cx + fr * 1.4, cy, zt + 1.2)
            box(red, beacon[0] - 0.6, beacon[0] + 0.6, cy - 0.6, cy + 0.6, zt, zt + 1.0, RED_L, skip=("-z",))
            beacon = (cx - fr * 1.4, cy, zt)
        box(red, beacon[0] - 0.7, beacon[0] + 0.7, beacon[1] - 0.7, beacon[1] + 0.7, beacon[2], beacon[2] + 1.4, RED_L, skip=("-z",))
        # lit floor bands: horizontal strips 0.15 m proud, on some floors
        for item in rings_for_lights:
            if item[0] == "taper":
                continue
            poly, z0, z1 = item
            z = z0 + 6.0
            while z < z1 - 3.0:
                if RND.random() < 0.28:
                    m = len(poly)
                    pcx = sum(p[0] for p in poly) / m
                    pcy = sum(p[1] for p in poly) / m
                    for i in range(m):
                        a, b = poly[i], poly[(i + 1) % m]
                        if RND.random() < 0.45:
                            continue
                        nx, ny = b[1] - a[1], -(b[0] - a[0])
                        ln = math.hypot(nx, ny)
                        nx, ny = nx / ln * 0.15, ny / ln * 0.15
                        a2 = (a[0] + nx + (b[0] - a[0]) * 0.08, a[1] + ny + (b[1] - a[1]) * 0.08)
                        b2 = (b[0] + nx - (b[0] - a[0]) * 0.08, b[1] + ny - (b[1] - a[1]) * 0.08)
                        quad_v(lit, a2, b2, z, z + 1.5, RND.choice((WARM, WARM2)), toward=(a2[0] + nx * 50, a2[1] + ny * 50))
                z += 4.0
    t = mb.build("DECO_SumoRoof_env_towers", parent=root)
    l = lit.build("DECO_SumoRoof_glow_towers", parent=root)
    r = red.build("DECO_SumoRoof_glow_aviation2", parent=root)
    return [t, l, r]

# ---------------------------------------------------------------- sky dome, sun, clouds
# The sun: Unity DriftAtmosphere sunAngles (SUN_EL, SUN_YAW). Blender -> Unity is (x, y, z) -> (-x, z, -y), so the sun
# seen from the arena lies along Blender (sin yaw, cos yaw) at SUN_EL degrees up.
SUN_EL, SUN_YAW = 9.0, -60.0
SUN_DIR = (math.sin(math.radians(SUN_YAW)), math.cos(math.radians(SUN_YAW)))
SKY_R = 1150.0
GRAD = ["FFE9A8", "FFD933", "FF8A1F", "FF591A", "D9453A", "F0B8C0", "9A7FD6", "7A4FC9", "5A4A7A", "40335A", "24204F"]

def build_sky(root):
    mb = MB()
    na = 48
    bands = [(-90, -20, None), (-20, -6, None), (-6, -2, None), (-2, 0, 5), (0, 2, 1), (2, 5, 2), (5, 9, 3), (9, 14, 4),
             (14, 20, 5), (20, 28, 6), (28, 38, 7), (38, 50, 8), (50, 65, 9), (65, 90, 10)]
    sun_az = math.atan2(SUN_DIR[1], SUN_DIR[0])
    def P(az, el):
        e = math.radians(el)
        return (SKY_R * math.cos(e) * math.cos(az), SKY_R * math.cos(e) * math.sin(az), SKY_R * math.sin(e))
    for e0, e1, base in bands:
        for i in range(na):
            a0, a1 = 2 * math.pi * i / na, 2 * math.pi * (i + 1) / na
            am = (a0 + a1) / 2
            shift = int(round(3.0 * (1.0 - math.cos(am - sun_az)) / 2.0))
            if base is None:
                col = {-90: "14123A", -20: "24204F", -6: "40335A"}[e0]
            else:
                col = GRAD[min(len(GRAD) - 1, base + shift)]
            pts = [P(a0, e0), P(a1, e0), P(a1, e1), P(a0, e1)]
            if e1 == 90:
                pts = [P(a0, e0), P(a1, e0), (0, 0, SKY_R)]
            if e0 == -90:
                pts = [(0, 0, -SKY_R), P(a1, e1), P(a0, e1)]
            c = sum((Vector(p) for p in pts), Vector()) / len(pts)
            mb.face(pts, col, hint=tuple(-c))
    sky = mb.build("DECO_SumoRoof_env_sky", parent=root)

    sun = MB()
    e = math.radians(SUN_EL)
    d = Vector((SUN_DIR[0] * math.cos(e), SUN_DIR[1] * math.cos(e), math.sin(e)))
    # disc and halo face back toward the arena; the disc vertical-ish (tilted with the elevation)
    def disc(dist, r, r_in, col, n=32):
        c = d * dist
        nn = -d
        u = Vector((-d.y, d.x, 0)).normalized()
        w = nn.cross(u).normalized()
        pts = [c + u * (r * math.cos(2 * math.pi * i / n)) + w * (r * math.sin(2 * math.pi * i / n)) for i in range(n)]
        if r_in <= 0:
            sun.face(pts, col, hint=tuple(nn))
            return
        ins = [c + u * (r_in * math.cos(2 * math.pi * i / n)) + w * (r_in * math.sin(2 * math.pi * i / n)) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            sun.face([ins[i], pts[i], pts[j], ins[j]], col, hint=tuple(nn))
    disc(1080.0, 42.0, 0.0, "FFE9A8")
    disc(1090.0, 70.0, 41.0, "FFD933")
    disc(1100.0, 105.0, 69.0, "FF8A1F")
    s = sun.build("DECO_SumoRoof_glow_sun", parent=root)

    cl = MB()
    placed = 0
    tries = 0
    while placed < 30 and tries < 400:
        tries += 1
        az = RND.uniform(0, 2 * math.pi)
        if placed < 10:
            az = sun_az + RND.uniform(-0.7, 0.7)
        r = RND.uniform(650, 1000)
        z = RND.uniform(45, 230) if placed >= 10 else RND.uniform(60, 150)
        if z > math.sqrt(max(0.0, SKY_R * SKY_R - r * r)) - 40:
            continue
        cx, cy = r * math.cos(az), r * math.sin(az)
        L_, D_ = RND.uniform(90, 220), RND.uniform(30, 60)
        warm = math.cos(az - sun_az)
        col = ("F6C9A8" if warm > 0.6 else "F0B8C0") if RND.random() < 0.6 else ("FFD933" if warm > 0.7 else "CDB7E6")
        under = "FF8A1F" if warm > 0.5 else "FF73B3"
        ang = az + math.pi / 2
        obox(cl, cx, cy, ang, L_ / 2, D_ / 2, z, z + RND.uniform(7, 11), under, top=col)
        obox(cl, cx + math.cos(ang) * L_ * 0.15, cy + math.sin(ang) * L_ * 0.15, ang + 0.05, L_ * 0.3, D_ * 0.35,
             z + 4.1, z + 17.0 + RND.uniform(0, 4), col)
        obox(cl, cx - math.cos(ang) * L_ * 0.2, cy - math.sin(ang) * L_ * 0.2, ang - 0.04, L_ * 0.22, D_ * 0.3,
             z + 3.3, z + 13.0 + RND.uniform(0, 3), col)
        placed += 1
    # wisps far below the deck, over the city, a few
    for k in range(9):
        az = RND.uniform(0, 2 * math.pi)
        r = RND.uniform(230, 440)
        if any(math.hypot(r * math.cos(az) - tx, r * math.sin(az) - ty) < tr + 40 for tx, ty, tr in NEIGHBOUR_SPOTS):
            continue
        cx, cy = r * math.cos(az), r * math.sin(az)
        z = RND.uniform(-185, -150) + 0.13 * k
        for p in range(3):
            obox(cl, cx + RND.uniform(-25, 25), cy + RND.uniform(-25, 25), RND.uniform(0, math.pi), RND.uniform(18, 34), RND.uniform(10, 18),
                 z + p * 2.37, z + p * 2.37 + RND.uniform(7, 11), "F0ECE0", top="F6C9A8")
    c = cl.build("DECO_SumoRoof_env_clouds", parent=root)
    return [sky, s, c]

# ---------------------------------------------------------------- helicopter (circles in Unity)
def build_heli(root):
    body = MB()
    # fuselage along Blender -Y (Unity +Z forward): lofted rings
    prof = [(-3.2, 0.25, 0.25, 1.55), (-2.6, 0.75, 0.15, 1.95), (-1.6, 1.0, 0.0, 2.35), (0.4, 1.05, 0.0, 2.4), (1.6, 0.8, 0.25, 2.1), (2.4, 0.35, 0.9, 1.75)]
    rings = []
    for y, hw, zb, zt in prof:
        rings.append([(-hw, y, zb + 0.2), (hw, y, zb + 0.2), (hw * 1.0, y, (zb + zt) / 2 + 0.25), (hw * 0.7, y, zt), (-hw * 0.7, y, zt), (-hw, y, (zb + zt) / 2 + 0.25)])
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(6):
            j = (i + 1) % 6
            q = [r0[i], r0[j], r1[j], r1[i]]
            nose = k <= 1 and i in (2, 3, 4, 5)
            col = "3B4F60" if nose and i in (3, 4) or (k == 1 and i in (2, 5)) else (RED_M if i in (0,) else WHITE_M)
            c = (0, (prof[k][0] + prof[k + 1][0]) / 2, 1.2)
            body.face(q, col, away=c)
    body.face(rings[0], "3B4F60", hint=(0, -1, 0))
    body.face(rings[-1], WHITE_M, hint=(0, 1, 0))
    # red stripe along the sides (proud)
    for sx in (1, -1):
        x0, x1 = (1.03, 1.08) if sx > 0 else (-1.08, -1.03)
        box(body, x0, x1, -1.4, 1.2, 1.05, 1.3, RED_M, skip=("-x",) if sx > 0 else ("+x",))
    # tail boom and fins
    beam(body, (0, 2.3, 1.35), (0, 7.4, 1.75), 0.32, WHITE_M, tw=0.42)
    body.face([(0.02, 6.9, 1.6), (0.02, 7.7, 1.6), (0.02, 7.9, 3.0), (0.02, 7.4, 3.0)], RED_M, hint=(1, 0, 0))
    body.face([(-0.02, 6.9, 1.6), (-0.02, 7.7, 1.6), (-0.02, 7.9, 3.0), (-0.02, 7.4, 3.0)], RED_M, hint=(-1, 0, 0))
    box(body, -0.9, 0.9, 6.6, 7.0, 1.62, 1.7, WHITE_M)
    # rotor mast and skids
    cylinder(body, 0, -0.2, 0.18, 2.4, 2.75, 8, STEEL_DK, top=STEEL_DK)
    for sx in (1, -1):
        beam(body, (sx * 0.95, -2.2, 0.0), (sx * 0.95, 1.9, 0.0), 0.1, STEEL_XDK)
        for y in (-1.3, 0.9):
            beam(body, (sx * 0.95, y, 0.05), (sx * 0.7, y, 0.4), 0.08, STEEL_XDK)
    heli = body.build("DECO_SumoRoof_heli", loc=(0, 0, 30.0), parent=root)

    rot = MB()
    cylinder(rot, 0, 0, 0.3, 0.0, 0.18, 8, STEEL_XDK, top=STEEL_XDK, bottom=STEEL_XDK)
    for k in range(4):
        a = k * math.pi / 2
        obox(rot, 2.65 * math.cos(a), 2.65 * math.sin(a), a, 2.35, 0.16, 0.06, 0.12, "2A2A2E")
    rotor = rot.build("DECO_SumoRoof_heli_rotor", loc=(0, -0.2, 2.75), parent=heli)
    rotor.location = (0, -0.2, 2.75)

    tr = MB()
    for k in range(2):
        a = k * math.pi / 2 + math.pi / 4
        # tail rotor in the YZ plane, spinning about X
        ca, sa = math.cos(a), math.sin(a)
        for sgn in (1, -1):
            p0 = (0.0, 0.0, 0.0)
            tip = (0.0, sgn * ca * 0.75, sgn * sa * 0.75)
            beam(tr, (0.0, sgn * ca * 0.08, sgn * sa * 0.08), tip, 0.1, "2A2A2E", tw=0.04)
    cyl_hub = [(0.0, 0.08 * math.cos(2 * math.pi * i / 8), 0.08 * math.sin(2 * math.pi * i / 8)) for i in range(8)]
    tr.face([(0.03, p[1], p[2]) for p in cyl_hub], STEEL_XDK, hint=(1, 0, 0))
    tr.face([(-0.03, p[1], p[2]) for p in cyl_hub], STEEL_XDK, hint=(-1, 0, 0))
    tail = tr.build("DECO_SumoRoof_heli_tailrotor", loc=(0.3, 7.4, 2.0), parent=heli)
    tail.location = (0.3, 7.4, 2.0)

    nav = MB()
    box(nav, 1.0, 1.15, -0.4, -0.2, 1.7, 1.85, "E61A1A")
    box(nav, -1.15, -1.0, -0.4, -0.2, 1.7, 1.85, "2E9E45")
    box(nav, -0.1, 0.1, 7.85, 8.0, 2.95, 3.1, "FFE9A8")
    nl = nav.build("DECO_SumoRoof_glow_heli", parent=heli)
    return heli

# ---------------------------------------------------------------- markers
def build_markers(root):
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    outer = [rot2((DO, DA), k) for k in range(4)]
    inner = [rot2((DC, DC), k) for k in range(4)]  # not down the arms: two cars sharing a narrow arm rammed each other off inside 4 s
    order = [outer[0], outer[2], outer[1], outer[3], inner[1], inner[3], inner[2], inner[0]]
    spawns = [(x, y, 0.3) for x, y in order]
    for i, (x, y, z) in enumerate(spawns, 1):
        mk("MK_SPAWN_%d" % i, (x, y, z), face_dir_deg(-x, -y), parent=root)
    for k in range(4):
        x, y = rot2((26.6, 0.0), k)
        mk("MK_ROOF_LAMP_%d" % (k + 1), (x, y, 1.4), parent=root)
    mk("MK_ROOF_HELI", (0, 0, 30.0), parent=root)
    return spawns

# ---------------------------------------------------------------- export, renders, report
def export_fbx(path):
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')

def look_at(cam, pos, target):
    cam.location = pos
    d = Vector(target) - Vector(pos)
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()

def render_views(views, res=(512, 288)):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sh = sc.display.shading
    sh.light = "STUDIO"
    sh.color_type = "TEXTURE"
    sh.show_cavity = True
    sh.cavity_type = "WORLD"
    sh.show_shadows = False
    w = bpy.data.worlds.new("W")
    w.color = (0.95, 0.6, 0.4)
    sc.world = w
    cam_d = bpy.data.cameras.new("Cam")
    cam_d.clip_end = 3000
    cam_d.lens = 24
    cam = bpy.data.objects.new("Cam", cam_d)
    sc.collection.objects.link(cam)
    sc.camera = cam
    out = []
    for name, pos, tgt, lens, hide in views:
        cam_d.lens = lens
        look_at(cam, pos, tgt)
        for o in bpy.data.objects:
            o.hide_render = o.name.startswith("MK_") or any(o.name.startswith(h) for h in hide)
        p = os.path.join(OUT_REN, "sumoroof_%s.png" % name)
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        out.append(p)
    bpy.data.objects.remove(cam)
    return out

def main():
    L.new_scene()
    plan_neighbours()
    root = mk("ARENA_03_roof", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    meta = dict(road=[], solid=[], rot=[], brk=[], deco=[])
    meta["road"].append(build_floor(root).name)
    meta["solid"].append(build_rim(root).name)
    o, g = build_balustrades(root)
    meta["solid"].append(o.name); meta["deco"].append(g.name)
    meta["deco"].append(build_decals(root).name)
    o, g = build_slab(root)
    meta["deco"] += [o.name, g.name]
    meta["deco"].append(build_deck_lights(root).name)
    t, l = build_tower(root)
    meta["deco"] += [t.name, l.name]
    o, m, g = build_antenna(root)
    meta["solid"].append(o.name); meta["deco"] += [m.name, g.name]
    ob, tl = build_crane(root)
    meta["rot"].append(ob.name); meta["deco"].append(tl.name)
    meta["brk"] = build_breakables(root)
    objs, nb = build_city(root)
    meta["deco"] += [x.name for x in objs]
    meta["deco"] += [x.name for x in build_neighbours(root)]
    meta["deco"] += [x.name for x in build_sky(root)]
    heli = build_heli(root)
    meta["deco"].append(heli.name)
    spawns = build_markers(root)
    assert not L._P["new"], "palette untouched"

    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    per, total = L.stats()
    export_fbx(OUT_FBX)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))

    renders = []
    if "norender" not in ARGS:
        S = ("DECO_SumoRoof_env_sky",)
        views = [
            ("overview", (-38, -46, 30), (0, 0, -2), 24, ()),
            ("arm_low", (15, -2.5, 1.6), (27, 3, 0.4), 28, ()),
            ("crane", (-9, -12, 4.5), (0, 0, 3.2), 24, ()),
            ("props", (19.5, 9.5, 2.6), (25, 4.5, 0.6), 30, ()),
            ("down", (32, -6, 3.0), (60, -40, -230), 22, ()),
            ("horizon", (-20, 20, 3.0), (SUN_DIR[0] * 1000, SUN_DIR[1] * 1000, 120), 20, ()),
            ("tower", (90, -110, -60), (0, 0, -70), 22, S),
            ("antenna", (5, -6, 2.0), (0, 0, 9.0), 22, ()),
            ("heli", (6, -10, 31.5), (0, 0, 30.6), 35, S),
            ("tank", (20.6, -1.4, 2.2), (24.4, -4.6, 1.4), 30, ()),
            ("ac", (21.1, 1.4, 2.0), (24.6, 5.0, 0.9), 30, ()),
            ("bal", (24.0, -1.0, 1.2), (28.0, 2.0, 0.2), 30, ()),
        ]
        renders = render_views(views)

    rep = dict(fbx=OUT_FBX, tris_total=total, per_object=per, spawns=spawns, rmax=RMAX, city_buildings=nb, renders=renders, meta=meta)
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("TRIS", total)
    print("REPORT", OUT_REPORT)

main()
