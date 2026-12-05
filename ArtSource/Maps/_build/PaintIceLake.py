# Buz Gölü (PAINT WAR): a small frozen mountain lake, the modelled scene of PaintMode's arena 5 (Map_Paint_IceLake)
# whole-scene model PaintIceLake.fbx, root ARENA_PaintIceLake at the floor centre; Blender (x, y, z) is Unity (-x, z, -y)
# play floor: the lake's own outline inside the 120 x 120 m paint square (40 x 40 cells of 3 m), top at z = 0; the shore is the edge: COL_ shore stands on the
#   shoreline and lids the land, the snow and rock bank rises straight off the ice; an island with the fire at the middle;
#   the village and its pier (+y), the cliff and its frozen fall (+x), the lookout's headland, the forest and the ski lift (-x), a snow meadow (-y)
# prefixes (PrototypeBuilder.SetupPrefixedObjects + PrototypeBuilder.PaintIceLake.cs): COL_ collider only, DECO_ look only, MK_ markers,
#   PAINT_Layer the see-through paint layer (planar UVs over the floor, 2 cm up);
#   name parts: _ice_ the lake's sheen, _glow_ emissive, _gloss_ wet ice, _terrain no shadow, _gondola_ riding the lift's loop (MK_LIFT_ corners)
# also writes Assets/_Game/Resources/PaintMaps/PaintIceLakeMask.txt (40 lines: '.' paint, '#' solid, 'b' paint but no bombs) from the shoreline and the obstacles' footprints
# usage: blender -b --factory-startup -t 6 --python ArtSource/Maps/_build/PaintIceLake.py
import sys, os, math, random, json, bisect
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy, bmesh
from mathutils import Vector, Matrix
from mathutils.geometry import delaunay_2d_cdt
import arena_lib as L
from arena_lib import MB, mk

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "PaintIceLake.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "PaintIceLake.blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "PaintIceLake_report.json")
OUT_MASK = os.path.join(BASE, "Assets", "_Game", "Resources", "PaintMaps", "PaintIceLakeMask.txt")

# existing palette cells only: the shared city palette is full and stays untouched
_orig_cell_of = L.cell_of
def _strict_cell_of(hexstr):
    c = _orig_cell_of(hexstr)
    if L._P["new"]:
        raise RuntimeError("colour %s is not a palette cell" % hexstr)
    return c
L.cell_of = _strict_cell_of

UP, DOWN = (0, 0, 1), (0, 0, -1)
PI = math.pi
N_ = "PaintIceLake"

H = 60.0          # half the play square
CELLS, CELL = 40, 3.0
SPAWN_R = 37.2    # PaintStudioArena.SpawnPose: half * 0.62
LAKE_Z = 0.0
SUN_EL, SUN_AZ = math.radians(33.0), math.radians(50.0)  # the light travels toward +x +y and down (PrototypeBuilder.PaintIceLake.cs: 33, 230)

# the ice is the canvas: pale grey-blue, nothing as light as a player's white paint over any width
ICE_A, ICE_B, ICE_C, ICE_DK, ICE_WET = "C9CDD2", "B7C2CF", "C9CCCF", "B6BDC4", "A6ADB8"
FROST, CRACK, CRACK_LT, BUBBLE, HOLE, HOLE_RIM = "E6E6EA", "5F8FAE", "8FB4D9", "D2FCFF", "24608F", "8FB4D9"
SNOW = ["F2F2ED", "EDEDEB", "EFEFEA"]
SNOW_SH = "E6E6EA"
ROCK = ["7A7F86", "8A8D92", "7C828A", "62666C", "9AA0A8"]
ROCK_DK = ["5A5F66", "4A4F57", "62666C"]
PINE = ["2F4A2B", "3B5A35", "266B33", "1A5C28", "2F3A27"]
PINE_FAR = ["2F4A2B", "3B5A35", "35402F", "2F3A27", "3F4D33"]
TRUNK, TRUNK_DK = "5E3419", "4B3524"
LOG_A, LOG_B, LOG_C, LOG_D = "8A4A24", "6A3A1C", "A65C2A", "8A4A22"
PLANK = ["B07A45", "C48D55", "A65C2A"]
WOOD_DK, WOOD_XDK = "4B3524", "382B20"
STONE = ["8D8478", "7D746A", "6F6A5C"]
STONE_DK = "5B5146"
WARM, WARM2 = "FFE9A8", "FFE27A"
FIRE = ["FF8A1F", "FFD933", "FF591A"]
ROPE = "B8A56A"
IRON = "2B2D33"
ICICLE = ["BFEAFA", "D2FCFF", "9FF3FF", "79C3E8", "A9C9E8", "8CBFE6"]
BULBS = ["FFE9A8", "E63C32", "FFE27A", "4CF26A", "FFE9A8", "4D99FF", "FFE27A", "FFD933"]
RED, RED_DK, YEL, YEL_DK, TEAL, TEAL_DK, BLUE, BLUE_DK = "D62828", "A82A22", "F2C230", "D9AD33", "4AA58E", "5F7A6B", "3380BF", "24608F"

# ---------------------------------------------------------------- helpers

class X:
    """A mesh builder seen through a transform: the same face() as MB, in the part's own space."""
    def __init__(self, mb, M):
        self.mb, self.M, self.R = mb, M, M.to_3x3()
    def face(self, pts, col, hint=None, away=None):
        P = [self.M @ Vector(p) for p in pts]
        return self.mb.face(P, col, hint=tuple(self.R @ Vector(hint)) if hint is not None else None,
                            away=tuple(self.M @ Vector(away)) if away is not None else None)
    def at(self, p):
        return tuple(self.M @ Vector(p))

def place(x, y, z, rot_deg=0.0):
    return Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(rot_deg), 4, "Z")

def circle(n, r, cx=0.0, cy=0.0, a0=0.0):
    return [(cx + r * math.cos(a0 + 2 * PI * i / n), cy + r * math.sin(a0 + 2 * PI * i / n)) for i in range(n)]

def rect_poly(cx, cy, w, d, rot_deg=0.0):
    ca, sa = math.cos(math.radians(rot_deg)), math.sin(math.radians(rot_deg))
    return [(cx + ca * px - sa * py, cy + sa * px + ca * py) for px, py in ((-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2))]

def area2(poly):
    return sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly)))

def ccw(poly):
    return list(poly) if area2(poly) > 0 else list(reversed(poly))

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

def prism(mb, poly, z0, z1, col, top=None, bottom=None):
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(b[1] - a[1], -(b[0] - a[0]), 0))
    if top:
        mb.face([(x, y, z1) for x, y in poly], top, hint=UP)
    if bottom:
        mb.face([(x, y, z0) for x, y in poly], bottom, hint=DOWN)

def cylinder(mb, cx, cy, r, z0, z1, n, col, top=None, bottom=None, a0=None):
    prism(mb, circle(n, r, cx, cy, PI / n if a0 is None else a0), z0, z1, col, top=top, bottom=bottom)

def lathe(mb, prof, n, cols, cx=0.0, cy=0.0, cap0=None, cap1=None, inward=False, a0=None):
    """Surface of revolution about the vertical through (cx, cy): prof is [(r, z)] bottom to top, cols one per band."""
    a0 = PI / n if a0 is None else a0
    rings = [[(cx + r * math.cos(a0 + 2 * PI * i / n), cy + r * math.sin(a0 + 2 * PI * i / n), z) for i in range(n)] for r, z in prof]
    for k in range(len(rings) - 1):
        col = cols[k % len(cols)]
        for i in range(n):
            j = (i + 1) % n
            q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
            m = ((q[0][0] + q[1][0] + q[2][0] + q[3][0]) / 4 - cx, (q[0][1] + q[1][1] + q[2][1] + q[3][1]) / 4 - cy)
            dz = prof[k + 1][1] - prof[k][1]
            dr = prof[k + 1][0] - prof[k][0]
            l = math.hypot(m[0], m[1]) or 1.0
            nx, ny, nz = m[0] / l * dz, m[1] / l * dz, -dr
            if inward:
                nx, ny, nz = -nx, -ny, -nz
            mb.face(q, col, hint=(nx, ny, nz))
    if cap0:
        mb.face(rings[0], cap0, hint=DOWN if not inward else UP)
    if cap1:
        mb.face(rings[-1], cap1, hint=UP if not inward else DOWN)

def beam(mb, p0, p1, t, col, caps=(True, True), tw=None):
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

def tube(mb, pts, r, n, col, caps=(True, True), rs=None, cols=None):
    """Round pipe along a polyline (n sides), mitred at the bends."""
    P = [Vector(p) for p in pts]
    m = len(P)
    T = []
    for i in range(m):
        if i == 0:
            t = P[1] - P[0]
        elif i == m - 1:
            t = P[-1] - P[-2]
        else:
            t = (P[i + 1] - P[i]).normalized() + (P[i] - P[i - 1]).normalized()
            if t.length < 1e-6:
                t = P[i + 1] - P[i]
        T.append(t.normalized())
    ref = Vector((0, 0, 1)) if abs(T[0].z) < 0.9 else Vector((1, 0, 0))
    u = T[0].cross(ref).normalized()
    rings = []
    for i in range(m):
        u = (u - T[i] * u.dot(T[i]))
        u = u.normalized() if u.length > 1e-6 else T[i].cross(Vector((1, 0, 0))).normalized()
        v = T[i].cross(u).normalized()
        ri = rs[i] if rs else r
        rings.append([P[i] + (u * math.cos(2 * PI * k / n) + v * math.sin(2 * PI * k / n)) * ri for k in range(n)])
    for i in range(m - 1):
        c = (P[i] + P[i + 1]) / 2
        cc = cols[i % len(cols)] if cols else col
        for k in range(n):
            j = (k + 1) % n
            mb.face([rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]], cc, away=c)
    if caps[0]:
        mb.face(rings[0], col, hint=tuple(-T[0]))
    if caps[1]:
        mb.face(rings[-1], col, hint=tuple(T[-1]))

def loft(mb, rings, cols, cap0=None, cap1=None):
    """Skin over closed rings of equal count; faces look away from the rings' middles."""
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        n = len(r0)
        c = sum((Vector(p) for p in r0 + r1), Vector()) / (2 * n)
        col = cols[k % len(cols)]
        for i in range(n):
            j = (i + 1) % n
            mb.face([r0[i], r0[j], r1[j], r1[i]], col, away=c)
    if cap0:
        c = sum((Vector(p) for p in rings[0]), Vector()) / len(rings[0])
        c2 = sum((Vector(p) for p in rings[1]), Vector()) / len(rings[1])
        mb.face(rings[0], cap0, hint=tuple(c - c2))
    if cap1:
        c = sum((Vector(p) for p in rings[-1]), Vector()) / len(rings[-1])
        c2 = sum((Vector(p) for p in rings[-2]), Vector()) / len(rings[-2])
        mb.face(rings[-1], cap1, hint=tuple(c - c2))

def pbox(mb, P, s0, s1, o0, o1, z0, z1, col, top=None):
    """A box standing off a wall: P(s, o, z) with o out from the wall's face; no back."""
    c = P((s0 + s1) / 2, (o0 + o1) / 2, (z0 + z1) / 2)
    f = lambda pts, cc=col: mb.face(pts, cc, away=c)
    f([P(s0, o0, z1), P(s1, o0, z1), P(s1, o1, z1), P(s0, o1, z1)], top or col)
    f([P(s0, o0, z0), P(s1, o0, z0), P(s1, o1, z0), P(s0, o1, z0)])
    f([P(s0, o1, z0), P(s1, o1, z0), P(s1, o1, z1), P(s0, o1, z1)])
    f([P(s0, o0, z0), P(s0, o1, z0), P(s0, o1, z1), P(s0, o0, z1)])
    f([P(s1, o0, z0), P(s1, o1, z0), P(s1, o1, z1), P(s1, o0, z1)])

def ball(mb, c, r, cols, n=8, m=5, squash=1.0):
    """A low-poly sphere about c."""
    prof = [(max(r * math.sin(PI * k / m), r * 0.02), c[2] - r * squash * math.cos(PI * k / m)) for k in range(m + 1)]
    lathe(mb, prof, n, cols, cx=c[0], cy=c[1], cap0=cols[0], cap1=cols[(m - 1) % len(cols)])

def icicle(mb, p, length, r, col):
    p = Vector(p)
    base = [p + Vector((r * math.cos(a), r * math.sin(a), 0)) for a in (0.3, 0.3 + 2 * PI / 3, 0.3 + 4 * PI / 3)]
    tip = p - Vector((0, 0, length))
    for i in range(3):
        mb.face([base[i], base[(i + 1) % 3], tip], col, away=tuple(p - Vector((0, 0, length * 0.3))))

def h2(i, j, seed=0):
    n = (i * 374761393 + j * 668265263 + seed * 982451653) & 0xffffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff
    return ((n ^ (n >> 16)) & 0xffff) / 65535.0

def vnoise(x, y, seed=0):
    xi, yi = math.floor(x), math.floor(y)
    fx, fy = x - xi, y - yi
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a, b, c, d = h2(xi, yi, seed), h2(xi + 1, yi, seed), h2(xi, yi + 1, seed), h2(xi + 1, yi + 1, seed)
    return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy

def fbm(x, y, seed=0):
    """Three octaves, about -1..1."""
    return (vnoise(x, y, seed) + 0.5 * vnoise(x * 2.03, y * 2.03, seed + 1) + 0.25 * vnoise(x * 4.1, y * 4.1, seed + 2)) / 0.875 - 1.0

def sstep(a, b, v):
    t = max(0.0, min(1.0, (v - a) / (b - a)))
    return t * t * (3 - 2 * t)

def blob_fn(rnd, lobes=5, rough=0.22):
    """Star-shaped outline factor: f(angle) about 1."""
    ks = [(k, rnd.uniform(0, 2 * PI), rnd.uniform(0.3, 1.0) * rough / (1 + 0.5 * i)) for i, k in enumerate(rnd.sample(range(2, 9), lobes))]
    def f(a):
        return 1.0 + sum(amp * math.cos(k * a + ph) for k, ph, amp in ks)
    return f

def blob_poly(cx, cy, r, rnd, n=14, sx=1.0, sy=1.0, rot=0.0, rough=0.22):
    f = blob_fn(rnd, rough=rough)
    ca, sa = math.cos(rot), math.sin(rot)
    out = []
    for i in range(n):
        t = 2 * PI * i / n
        px, py = r * f(t) * math.cos(t) * sx, r * f(t) * math.sin(t) * sy
        out.append((cx + ca * px - sa * py, cy + sa * px + ca * py))
    return out

# obstacles standing on the play floor: each is a collider prism and a footprint for the mask, the same outline
FOOT = []
COLB = None

def in_poly(x, y, poly):
    ins = False
    n = len(poly)
    for i in range(n):
        x0, y0 = poly[i]
        x1, y1 = poly[(i + 1) % n]
        if (y0 > y) != (y1 > y) and x < x0 + (y - y0) * (x1 - x0) / (y1 - y0):
            ins = not ins
    return ins

def seg_dist(x, y, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    l2 = dx * dx + dy * dy
    t = 0.0 if l2 < 1e-12 else max(0.0, min(1.0, ((x - a[0]) * dx + (y - a[1]) * dy) / l2))
    return math.hypot(x - a[0] - dx * t, y - a[1] - dy * t)

def foot_dist(x, y):
    """Distance from a point on the ice to the shore or the nearest obstacle (0 on land or inside one)."""
    d = lake_sd(x, y)
    if d >= 0.0:
        return 0.0
    best = -d
    for poly in FOOT:
        if in_poly(x, y, poly):
            return 0.0
        best = min(best, min(seg_dist(x, y, poly[i], poly[(i + 1) % len(poly)]) for i in range(len(poly))))
    return best

def obstacle(poly, height=3.0):
    poly = ccw([tuple(p[:2]) for p in poly])
    prism(COLB, poly, -0.4, height, ICE_A, top=ICE_A)
    FOOT.append(poly)
    return poly

# ---------------------------------------------------------------- the land: lake, shores, hills and peaks as one height function

# the shoreline: an oval lying north-west to south-east inside the paint square, bulged where the square leaves room (the south-east bay, the village's shore,
# the west shore), with a wobble and three headlands
LAKE_A, LAKE_B, LAKE_AXIS = 63.0, 53.0, math.radians(135.0)
HEADS = [
    # bearing (degrees from +x toward +y), how far out into the lake, half width in degrees
    (168.0, 15.0, 6.5),     # the lookout's headland
    (289.0, 14.5, 7.0),     # the igloo's, on the south shore
    (50.0, 6.0, 7.0),       # a rocky point between the village and the cliff
]
SHORE_N = 240
SHORE_MAX = 58.7            # no shore beyond this in x or y: the bank's foot stays inside the paint square
ISLE = (0.4, -0.3, 6.4, 1.3, 20.0)     # the island at the middle: x, y, radius, stretch along its long axis, that axis's bearing
ISLE_TOP = 1.0

def shore_r(t):
    """The shoreline's distance from the middle on a bearing (radians from +x toward +y)."""
    f = t - LAKE_AXIS
    r = LAKE_A * LAKE_B / math.hypot(LAKE_B * math.cos(f), LAKE_A * math.sin(f))
    r *= 1.0 + 0.02 * math.cos(f) + 0.05 * math.sin(3 * t + 3.927) + 0.025 * math.sin(5 * t + 2.3) + 0.012 * math.sin(9 * t + 1.0)
    for at, depth, wide in HEADS:
        dt = (t - math.radians(at) + PI) % (2 * PI) - PI
        r -= depth * math.exp(-(dt / math.radians(wide)) ** 2)
    return min(r, SHORE_MAX / max(abs(math.cos(t)), abs(math.sin(t))))

def shore_at(deg, out=0.0):
    """The shore on a bearing, and `out` metres further from the middle."""
    t = math.radians(deg)
    r = shore_r(t) + out
    return r * math.cos(t), r * math.sin(t)

SHORE = [shore_at(360.0 * i / SHORE_N) for i in range(SHORE_N)]
_SA = np.array(SHORE)
_SD = np.roll(_SA, -1, axis=0) - _SA
_SL2 = (_SD ** 2).sum(axis=1)

PEAKS = [
    # x, y, height, radius, sharpness, phase
    (-95.0, 470.0, 150.0, 300.0, 1.3, 0.4), (200.0, 545.0, 205.0, 340.0, 1.4, 1.9), (-340.0, 410.0, 135.0, 270.0, 1.3, 3.1),
    (430.0, 120.0, 150.0, 290.0, 1.35, 2.2), (385.0, -230.0, 125.0, 270.0, 1.3, 5.0),
    (-405.0, 95.0, 140.0, 300.0, 1.25, 0.9), (-430.0, -290.0, 130.0, 290.0, 1.35, 4.1),
    (-150.0, -700.0, 175.0, 330.0, 1.4, 1.2), (235.0, -660.0, 150.0, 310.0, 1.35, 2.9), (560.0, -480.0, 160.0, 320.0, 1.4, 0.2),
    (-600.0, -560.0, 170.0, 330.0, 1.4, 3.6), (590.0, 470.0, 180.0, 340.0, 1.4, 4.6), (-610.0, 520.0, 170.0, 340.0, 1.4, 2.6),
]
KNOLL = shore_at(168.0, 21.5)
LIFT_B, LIFT_T = (-110.0, 40.0), (-272.0, 70.0)
CABINS = [
    # x, y, turn, width, depth, wall height, shutters, door
    (-12.0, 76.5, 4.0, 13.5, 10.5, 4.0, "A82A22", "6E2330"),
    (22.0, 68.5, -14.0, 9.6, 8.4, 3.6, "3B5A35", "4B3524"),
    (43.0, 51.0, -38.0, 10.8, 9.0, 3.7, "24608F", "6A3A1C"),
    (-54.0, 66.5, 32.0, 9.6, 8.4, 3.6, "D9AD33", "4B3524"),
]
PIER_X = (-6.5, -3.5)       # out from the lodge, where the shore runs square to it
PIER_Y0 = 45.0

def lake_sd(x, y):
    """Distance to the shoreline: negative on the ice."""
    px, py = x - _SA[:, 0], y - _SA[:, 1]
    t = np.clip((px * _SD[:, 0] + py * _SD[:, 1]) / _SL2, 0.0, 1.0)
    d = math.sqrt(float(np.min((px - _SD[:, 0] * t) ** 2 + (py - _SD[:, 1] * t) ** 2)))
    return -d if math.hypot(x, y) < shore_r(math.atan2(y, x)) else d

def land(x, y):
    """(distance in from the shore, on the island): positive on land. The island is its own piece (build_on_ice), so never here."""
    return lake_sd(x, y), False

def mountains(x, y):
    best, total = 0.0, 0.0
    for px, py, hh, R, p, ph in PEAKS:
        dx, dy = x - px, y - py
        r = math.hypot(dx, dy)
        if r > R * 1.5:
            continue
        a = math.atan2(dy, dx)
        t = max(0.0, 1.0 - r * (1.0 + 0.2 * math.sin(3 * a + ph) + 0.1 * math.sin(7 * a + 2.3 * ph)) / R)
        v = hh * t ** p
        best = max(best, v)
        total += v
    return best + 0.3 * (total - best)

def pt_seg(x, y, a, b):
    return seg_dist(x, y, a, b)

def lift_side():
    dx, dy = LIFT_T[0] - LIFT_B[0], LIFT_T[1] - LIFT_B[1]
    l = math.hypot(dx, dy)
    return (-dy / l, dx / l)

def piste(x, y):
    """On the ski run or under the lift: no forest."""
    n = lift_side()
    a = (LIFT_B[0] - n[0] * 24.0 + 12.0, LIFT_B[1] - n[1] * 24.0)
    b = (LIFT_T[0] - n[0] * 24.0 - 40.0, LIFT_T[1] - n[1] * 24.0 + 10.0)
    return seg_dist(x, y, LIFT_B, LIFT_T) < 7.5 or seg_dist(x, y, a, b) < 13.0 + 3.0 * fbm(x / 20.0, y / 20.0, 14)

LIP = [(0.0, -0.06), (0.45, 0.62), (1.3, 1.0)]

def lip(d):
    """The bank's foot: straight up off the ice, so the paint layer 2 cm over the floor shows nowhere on the land."""
    for (d0, z0), (d1, z1) in zip(LIP[:-1], LIP[1:]):
        if d < d1:
            return z0 + (z1 - z0) * (d - d0) / (d1 - d0)
    return LIP[-1][1]

def height(x, y):
    d, _ = land(x, y)
    if d <= 0.0:
        return LIP[0][1]
    wN = sstep(18.0, 48.0, y)
    wS = sstep(-18.0, -48.0, y)
    wM = (1.0 - wN) * (1.0 - wS)
    wE = wM * sstep(-15.0, 15.0, x)
    wW = wM - wE
    back = max(0.0, d - 48.0)
    fN = 1.5 * sstep(0.5, 7.0, d) + 0.30 * back * back / (back + 14.0)
    fE = 0.6 * sstep(0.5, 4.0, d) + 21.0 * sstep(4.0, 13.0, d) + 0.10 * max(0.0, d - 9.0)
    fW = 1.0 * sstep(0.5, 6.0, d) + 0.24 * max(0.0, d - 6.0)
    fS = 0.8 * sstep(0.5, 6.0, d) + 0.09 * max(0.0, d - 6.0)
    z = lip(d) + wN * fN + wE * fE + wW * fW + wS * fS
    z += 5.5 * math.exp(-((x - KNOLL[0]) ** 2 + (y - KNOLL[1]) ** 2) / (2 * 13.0 ** 2)) * sstep(0.0, 6.0, d)
    z += mountains(x, y) * sstep(80.0, 260.0, d)
    calm = 1.0 - 0.75 * wN * (1.0 - sstep(42.0, 62.0, d))
    z += (fbm(x / 60.0, y / 60.0, 31) + 0.25) * min(22.0, 0.13 * d) * calm + fbm(x / 16.0, y / 16.0, 32) * min(2.2, 0.05 * d) * calm
    return z

def slope_at(x, y):
    e = 1.5
    return math.hypot(height(x + e, y) - height(x - e, y), height(x, y + e) - height(x, y - e)) / (2 * e)

def grid_lines(lo, hi):
    def half(limit):
        out, v, step = [0.0], 0.0, 5.0
        while v < 130.0:
            v += 5.0
            out.append(64.5 if abs(v - 65.0) < 1e-6 else v)
        while v < limit:
            step *= 1.22
            v += step
            out.append(v)
        return out
    return sorted({-v for v in half(-lo)} | set(half(hi)))

TERRAIN = {}
APRON = {}

def build_terrain(root):
    mb = MB()
    xs, ys = grid_lines(-820.0, 820.0), grid_lines(-880.0, 820.0)
    hz = [[height(x, y) for x in xs] for y in ys]
    TERRAIN.update(xs=xs, ys=ys, hz=hz)
    n_tri = 0
    for j in range(len(ys) - 1):
        for i in range(len(xs) - 1):
            x0, x1, y0, y1 = xs[i], xs[i + 1], ys[j], ys[j + 1]
            if max(abs(x0), abs(x1)) <= 64.5 + 1e-6 and max(abs(y0), abs(y1)) <= 64.5 + 1e-6:
                continue
            q = [Vector((x0, y0, hz[j][i])), Vector((x1, y0, hz[j][i + 1])), Vector((x1, y1, hz[j + 1][i + 1])), Vector((x0, y1, hz[j + 1][i]))]
            tris = ((q[0], q[1], q[2]), (q[0], q[2], q[3])) if (i + j) % 2 == 0 else ((q[0], q[1], q[3]), (q[1], q[2], q[3]))
            # one kind of ground to a cell (snow, rock, forest), so the two triangles' different tilt draws no saw teeth; the tone goes by triangle
            nq = sum(((t[1] - t[0]).cross(t[2] - t[0]).normalized() for t in tris), Vector()).normalized()
            if nq.z < 0:
                nq = -nq
            kind = terrain_kind((q[0] + q[1] + q[2] + q[3]) / 4, nq, i, j)
            for k, t in enumerate(tris):
                mb.face(t, terrain_colour(kind, i * 2 + k, j), hint=UP)
                n_tri += 1
    return mb.build("DECO_%s_terrain" % N_, parent=root), n_tri

def ground(x, y):
    """The terrain mesh's own height at a point (its triangles, not the smooth function they sample)."""
    if max(abs(x), abs(y)) < 64.5:
        for a, b, c in APRON.get((int(x // 4.0), int(y // 4.0)), ()):
            det = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y)
            if abs(det) < 1e-9:
                continue
            u = ((b.y - c.y) * (x - c.x) + (c.x - b.x) * (y - c.y)) / det
            v = ((c.y - a.y) * (x - c.x) + (a.x - c.x) * (y - c.y)) / det
            if u >= -1e-6 and v >= -1e-6 and u + v <= 1.0 + 1e-6:
                return u * a.z + v * b.z + (1.0 - u - v) * c.z
        return 0.0 if lake_sd(x, y) < 0.0 else height(x, y)
    xs, ys, hz = TERRAIN["xs"], TERRAIN["ys"], TERRAIN["hz"]
    i = max(0, min(len(xs) - 2, bisect.bisect_right(xs, x) - 1))
    j = max(0, min(len(ys) - 2, bisect.bisect_right(ys, y) - 1))
    u, v = (x - xs[i]) / (xs[i + 1] - xs[i]), (y - ys[j]) / (ys[j + 1] - ys[j])
    z0, z1, z2, z3 = hz[j][i], hz[j][i + 1], hz[j + 1][i + 1], hz[j + 1][i]
    if (i + j) % 2 == 0:
        return z0 + u * (z1 - z0) + v * (z2 - z1) if v <= u else z0 + u * (z2 - z3) + v * (z3 - z0)
    return z0 + u * (z1 - z0) + v * (z3 - z0) if u + v <= 1.0 else z2 + (1.0 - u) * (z3 - z2) + (1.0 - v) * (z1 - z2)

def ground_slope(x, y, e=2.0):
    return math.hypot(ground(x + e, y) - ground(x - e, y), ground(x, y + e) - ground(x, y - e)) / (2 * e)

def terrain_kind(c, n, i, j):
    d, isle = land(c.x, c.y)
    if d <= 0.0:
        return "snow"
    bare = 0.62 + 0.1 * fbm(c.x / 70.0, c.y / 70.0, 15)
    if n.z < bare - 0.17:
        return "crag"
    if n.z < bare:
        return "rock"
    far = math.hypot(c.x, c.y)
    if far > 150.0 and not isle and 3.0 < c.z < 78.0 + 20.0 * fbm(c.x / 80.0, c.y / 80.0, 9) and not piste(c.x, c.y):
        if far > 300.0:     # the mountainsides: one unbroken belt under the tree line (cells there are long, so gaps read as stripes)
            if vnoise(c.x / 140.0, c.y / 140.0, 12) > 0.1:
                return "forest"
        elif vnoise(c.x / 48.0, c.y / 48.0, 12) > 0.24 and h2(i, j, 8) > 0.12:
            return "forest"
    return "snow"

def terrain_colour(kind, i, j):
    r = h2(i, j, 3)
    if kind == "crag":
        return (ROCK_DK + ROCK[:2])[int(r * 4.999)]
    if kind == "rock":
        return ROCK[int(r * 4.999)]
    if kind == "forest":
        return PINE_FAR[int(r * 4.999)]
    return SNOW[int(r * 2.999)]

def build_shore(root):
    """The bank from the shoreline out to the land's coarse grid: the same height function drawn finer. It starts a hand under the ice and rises straight off it."""
    rnd = random.Random(29)
    xs, ys, hz = TERRAIN["xs"], TERRAIN["ys"], TERRAIN["hz"]
    E = 64.5
    ix = [i for i, v in enumerate(xs) if abs(v) <= E + 1e-6]
    iy = [j for j, v in enumerate(ys) if abs(v) <= E + 1e-6]
    outer = [(xs[i], ys[iy[0]], hz[iy[0]][i]) for i in ix] + [(xs[ix[-1]], ys[j], hz[j][ix[-1]]) for j in iy[1:]] \
        + [(xs[i], ys[iy[-1]], hz[iy[-1]][i]) for i in reversed(ix[:-1])] + [(xs[ix[0]], ys[j], hz[j][ix[0]]) for j in reversed(iy[1:-1])]
    inner = [(x, y, LIP[0][1]) for x, y in SHORE]
    free = []
    for i, (x, y) in enumerate(SHORE):
        (ax, ay), (bx, by) = SHORE[i - 1], SHORE[(i + 1) % SHORE_N]
        l = math.hypot(bx - ax, by - ay)
        nx, ny = (by - ay) / l, -(bx - ax) / l
        for off in (LIP[1][0], LIP[2][0]):
            if off < 1.0 or i % 2 == 0:
                px, py = x + nx * off, y + ny * off
                if lake_sd(px, py) > off * 0.8:
                    free.append((px, py, height(px, py)))
    n = 40
    for j in range(1, n):
        for i in range(1, n):
            px, py = -E + 2 * E * (i + rnd.uniform(-0.3, 0.3)) / n, -E + 2 * E * (j + rnd.uniform(-0.3, 0.3)) / n
            if lake_sd(px, py) > 2.4 and max(abs(px), abs(py)) < E - 1.7:
                free.append((px, py, height(px, py)))
    pts = outer + inner + free
    faces = [list(range(len(outer))), list(range(len(outer), len(outer) + len(inner)))]
    out_v, _, out_f, orig_v, _, orig_f = delaunay_2d_cdt([Vector(q[:2]) for q in pts], [], faces, 1, 1e-4)
    zs = [pts[o[0]][2] if o else height(v.x, v.y) for v, o in zip(out_v, orig_v)]
    mb = MB()
    n_tri = 0
    for f, o in zip(out_f, orig_f):
        if 0 not in o or 1 in o:
            continue
        tri = [Vector((out_v[i].x, out_v[i].y, zs[i])) for i in f]
        nrm = (tri[1] - tri[0]).cross(tri[2] - tri[0])
        if nrm.length < 1e-9:
            continue
        nrm.normalize()
        if nrm.z < 0:
            nrm = -nrm
        c = (tri[0] + tri[1] + tri[2]) / 3
        ki, kj = int(c.x * 7.3) + 900, int(c.y * 7.3) + 900
        kind = terrain_kind(c, nrm, ki, kj)
        if lake_sd(c.x, c.y) < 1.7:
            # the foot is steep everywhere; it is rock under the cliff and at the headlands' tips, drifted snow elsewhere
            rocky = (c.x > 38.0 and abs(c.y) < 34.0) or any(math.hypot(c.x - hx, c.y - hy) < 6.0 for hx, hy in (shore_at(a) for a, _, _ in HEADS))
            kind = "rock" if rocky and vnoise(c.x / 3.5, c.y / 3.5, 6) > 0.38 else "snow"
        if mb.face(tri, terrain_colour(kind, ki, kj), hint=UP):
            n_tri += 1
            for gx in range(int(min(v.x for v in tri) // 4.0), int(max(v.x for v in tri) // 4.0) + 1):
                for gy in range(int(min(v.y for v in tri) // 4.0), int(max(v.y for v in tri) // 4.0) + 1):
                    APRON.setdefault((gx, gy), []).append(tri)
    return mb.build("DECO_%s_terrain_shore" % N_, parent=root), n_tri

# ---------------------------------------------------------------- the ice: one flat triangulation of every mark (nothing overlaid, so nothing z-fights under the paint layer)

HUTS = [
    # x, y, turn, body, trim, smoke
    (22.5, 13.5, 8.0, RED, RED_DK, True),
    (-19.5, 19.5, -7.0, YEL, YEL_DK, False),
    (-7.5, -25.5, 5.0, TEAL, TEAL_DK, False),
]
SNOWMEN = [(13.5, -19.5), (-28.5, -7.5)]
IGLOO = shore_at(289.0, 9.5) + (3.5,)       # on the south headland, its tunnel looking at the lake
BOAT = (1.4, 53.0, 74.0)

def hole_at(hx, hy, turn):
    a = math.radians(turn - 90.0)
    return hx + 3.4 * math.cos(a) + 0.9 * math.sin(a), hy + 3.4 * math.sin(a) - 0.9 * math.cos(a)

def stroke(shapes, pts, widths, col):
    """A line of some width as a chain of quads sharing their ends."""
    n = len(pts)
    left, right = [], []
    for i in range(n):
        a, b = pts[max(0, i - 1)], pts[min(n - 1, i + 1)]
        tx, ty = b[0] - a[0], b[1] - a[1]
        l = math.hypot(tx, ty) or 1.0
        nx, ny, w = -ty / l, tx / l, widths[i] / 2
        left.append((pts[i][0] + nx * w, pts[i][1] + ny * w))
        right.append((pts[i][0] - nx * w, pts[i][1] - ny * w))
    for i in range(n - 1):
        q = [right[i], right[i + 1], left[i + 1], left[i]]
        if widths[i] < 1e-4:
            q = [pts[i], right[i + 1], left[i + 1]]
        elif widths[i + 1] < 1e-4:
            q = [right[i], pts[i + 1], left[i]]
        if abs(area2(q)) > 1e-5:
            shapes.append((ccw(q), col))

def ice_shapes():
    rnd = random.Random(404)
    # the ice runs a little under the bank's foot
    S = [([shore_at(360.0 * i / SHORE_N, 1.4) for i in range(SHORE_N)], ICE_A)]
    # clearer and cloudier plates
    for k in range(20):
        cx, cy, r = rnd.uniform(-56, 56), rnd.uniform(-56, 56), rnd.uniform(4.0, 9.0)
        S.append((blob_poly(cx, cy, r, rnd, 16, rnd.uniform(1.0, 1.7), 1.0, rnd.uniform(0, PI)), ICE_C))
        if k % 3 == 0:
            S.append((blob_poly(cx + rnd.uniform(-1, 1), cy + rnd.uniform(-1, 1), r * 0.5, rnd, 10, 1.3, 1.0, rnd.uniform(0, PI)), ICE_B))
    # darker, wetter ice round the island
    S.append((blob_poly(ISLE[0], ISLE[1], ISLE[2] + 4.2, rnd, 18, ISLE[3], 1.0, math.radians(ISLE[4]), rough=0.12), ICE_DK))
    S.append((blob_poly(ISLE[0], ISLE[1], ISLE[2] + 2.4, rnd, 16, ISLE[3], 1.0, math.radians(ISLE[4]), rough=0.1), ICE_WET))
    # wind-blown frost: long thin lenses lying one way, and a few swirls
    wind = math.radians(24.0)
    for _ in range(84):
        cx, cy = rnd.uniform(-57, 57), rnd.uniform(-57, 57)
        ln, wd, bow = rnd.uniform(4.0, 13.0), rnd.uniform(0.35, 0.95), rnd.uniform(-0.9, 0.9)
        a = wind + rnd.uniform(-0.22, 0.22)
        ca, sa = math.cos(a), math.sin(a)
        pts, ws = [], []
        for i in range(7):
            t = i / 6.0
            u, v = (t - 0.5) * ln, bow * math.sin(PI * t)
            pts.append((cx + ca * u - sa * v, cy + sa * u + ca * v))
            ws.append(wd * math.sin(PI * t) ** 0.7)
        stroke(S, pts, ws, FROST)
    for _ in range(9):
        cx, cy = rnd.uniform(-50, 50), rnd.uniform(-50, 50)
        r0, turns, a0, sgn = rnd.uniform(1.2, 2.2), rnd.uniform(0.9, 1.5), rnd.uniform(0, 2 * PI), rnd.choice((-1, 1))
        m = int(16 * turns)
        pts = [(cx + r0 * (1 + 1.6 * i / m) * math.cos(a0 + sgn * 2 * PI * turns * i / m), cy + r0 * (1 + 1.6 * i / m) * math.sin(a0 + sgn * 2 * PI * turns * i / m)) for i in range(m + 1)]
        stroke(S, pts, [0.3 * math.sin(PI * i / m) ** 0.6 for i in range(m + 1)], FROST)
    # cracks: a pale bruise under a blue line, branching
    def crack(x, y, a, steps, w, depth=0):
        pts = [(x, y)]
        for _ in range(steps):
            a += rnd.uniform(-0.42, 0.42)
            ln = rnd.uniform(1.6, 3.6)
            x, y = x + ln * math.cos(a), y + ln * math.sin(a)
            pts.append((x, y))
            if max(abs(x), abs(y)) > H + 2:
                break
        m = len(pts) - 1
        ws = [w * (1.0 - 0.75 * i / m) if 0 < i < m else (w * 0.5 if i == 0 and depth == 0 else 0.0) for i in range(m + 1)]
        if depth == 0:
            stroke(S, pts, [v * 2.8 + 0.1 for v in ws[:-1]] + [0.0], FROST)
        later.append((pts, ws, CRACK if depth == 0 else CRACK_LT))
        for i in range(2, m, 2):
            if rnd.random() < (0.62 if depth == 0 else 0.25) and depth < 2:
                crack(pts[i][0], pts[i][1], a + rnd.choice((-1, 1)) * rnd.uniform(0.6, 1.2), rnd.randint(2, 5), w * 0.62, depth + 1)
    later = []
    for x, y, a, steps in ((-52, -18, 0.3, 14), (40, -46, 2.2, 13), (10, 44, -1.9, 12), (-38, 40, -0.6, 10), (48, 12, 3.3, 9),
                           (-12, -50, 1.2, 9), (55, 40, 3.9, 7), (-56, 8, 0.9, 7), (20, -8, 0.5, 6)):
        crack(x, y, a + rnd.uniform(-0.2, 0.2), steps, 0.26)
    for pts, ws, col in later:
        stroke(S, pts, ws, col)
    # air caught in the ice: patches of pale dots
    for _ in range(15):
        cx, cy = rnd.uniform(-54, 54), rnd.uniform(-54, 54)
        for _ in range(rnd.randint(12, 24)):
            a, d = rnd.uniform(0, 2 * PI), abs(rnd.gauss(0, 1.2))
            S.append((circle(6, rnd.choice((0.08, 0.1, 0.13, 0.16, 0.21)), cx + d * math.cos(a), cy + d * math.sin(a), rnd.uniform(0, 1)), rnd.choice((BUBBLE, FROST, FROST))))
    # skate marks: a figure of eight, long curves in pairs, a tight circle
    def thin(pts, w=0.09):
        stroke(S, pts, [w] * len(pts), FROST)
    for cx, cy, a, sz in ((-34.0, -30.0, 0.5, 5.5), (30.0, 34.0, 2.0, 4.5)):
        ca, sa = math.cos(a), math.sin(a)
        thin([(cx + ca * u - sa * v, cy + sa * u + ca * v) for u, v in ((sz * math.sin(t), sz * 0.5 * math.sin(2 * t)) for t in (2 * PI * i / 40 for i in range(41)))])
    for cx, cy, a, ln in ((28.0, -30.0, 2.4, 30.0), (-30.0, 36.0, 0.2, 26.0), (-44.0, -4.0, 1.4, 22.0), (8.0, 20.0, -0.5, 24.0)):
        ca, sa = math.cos(a), math.sin(a)
        ph = rnd.uniform(0, PI)
        for off in (-0.45, 0.45):
            thin([(cx + ca * u - sa * v, cy + sa * u + ca * v) for u, v in (((i / 24.0 - 0.5) * ln, off + 1.6 * math.sin(i / 24.0 * 5.0 + ph)) for i in range(25))])
    thin(circle(20, 2.6, 36.0, -6.0) + [circle(20, 2.6, 36.0, -6.0)[0]])
    # fishing holes by the huts: slush, a pale rim, dark water frozen over
    for hx, hy, turn, _, _, _ in HUTS:
        px, py = hole_at(hx, hy, turn)
        S.append((blob_poly(px, py, 1.0, rnd, 10, rough=0.16), FROST))
        S.append((circle(10, 0.62, px, py), HOLE_RIM))
        S.append((circle(10, 0.44, px, py), HOLE))
    # snow blown in off the bank and lying round whatever stands on the ice
    k = 0.0
    while k < SHORE_N:
        r = rnd.uniform(0.8, 2.3)
        x, y = SHORE[int(k) % SHORE_N]
        S.append((blob_poly(x * 0.985, y * 0.985, r, rnd, 9, 1.6, 1.0, math.atan2(y, x) + PI / 2, rough=0.2), SNOW[1]))
        k += r * rnd.uniform(1.3, 2.8) / 1.45
    S.append((blob_poly(ISLE[0], ISLE[1], ISLE[2] + 1.3, rnd, 16, ISLE[3], 1.0, math.radians(ISLE[4]), rough=0.1), SNOW[1]))
    for hx, hy, turn, _, _, _ in HUTS:
        S.append((blob_poly(hx, hy, 2.9, rnd, 12, rough=0.15), SNOW[1]))
    for sx, sy in SNOWMEN:
        S.append((blob_poly(sx, sy, 1.7, rnd, 10, rough=0.15), SNOW[1]))
    S.append((blob_poly(BOAT[0], BOAT[1], 2.4, rnd, 12, 1.5, 1.0, math.radians(BOAT[2]), rough=0.14), SNOW[1]))
    S.append((blob_poly((PIER_X[0] + PIER_X[1]) / 2, PIER_Y0 + 6.0, 3.2, rnd, 12, 1.0, 2.6, rough=0.1), SNOW[1]))
    return S

def build_ice(root):
    S = ice_shapes()
    verts, faces = [], []
    for poly, _ in S:
        poly = ccw(poly)
        faces.append(list(range(len(verts), len(verts) + len(poly))))
        verts += [Vector(p) for p in poly]
    out_v, _, out_f, _, _, orig = delaunay_2d_cdt(verts, [], faces, 1, 1e-4)
    mb = MB()
    n = 0
    for f, o in zip(out_f, orig):
        if 0 not in o:
            continue
        P = [(out_v[i].x, out_v[i].y, 0.0) for i in f]
        if mb.face(P, S[max(o)][1], hint=UP):
            n += 1
    # a plain sheet a hand down, so a hairline between two triangles shows ice
    under = [(x, y, -0.06) for x, y in S[0][0]]
    for i in range(len(under)):
        mb.face([(0.0, 0.0, -0.06), under[i], under[(i + 1) % len(under)]], ICE_A, hint=UP)
    return mb.build("DECO_%s_ice_floor" % N_, parent=root), n

def build_colliders(root):
    """The slab the cars drive on, and the shore: a wall standing on the shoreline and a lid over the land (the bank itself is look only)."""
    mb = MB()
    box(mb, -H - 6, H + 6, -H - 6, H + 6, -3.0, 0.0, ICE_A)
    floor = mb.build("COL_%s_floor" % N_, parent=root)
    mb = MB()
    top, E = 16.0, H + 6.0
    for i in range(SHORE_N):
        a, b = SHORE[i], SHORE[(i + 1) % SHORE_N]
        mb.face([(a[0], a[1], -1.0), (b[0], b[1], -1.0), (b[0], b[1], top), (a[0], a[1], top)], ICE_A, away=((a[0] + b[0]) * 0.55, (a[1] + b[1]) * 0.55, 5.0))
    pts = [(-E, -E), (E, -E), (E, E), (-E, E)] + SHORE
    out_v, _, out_f, _, _, orig = delaunay_2d_cdt([Vector(q) for q in pts], [], [[0, 1, 2, 3], list(range(4, 4 + SHORE_N))], 1, 1e-4)
    for f, o in zip(out_f, orig):
        if 0 in o and 1 not in o:
            mb.face([(out_v[i].x, out_v[i].y, top) for i in f], ICE_A, hint=UP)
    for a, b in (((-E, -E), (E, -E)), ((E, -E), (E, E)), ((E, E), (-E, E)), ((-E, E), (-E, -E))):
        mb.face([(a[0], a[1], -1.0), (b[0], b[1], -1.0), (b[0], b[1], top), (a[0], a[1], top)], ICE_A, away=(0.0, 0.0, 5.0))
    shore = mb.build("COL_%s_shore" % N_, parent=root)
    return [floor, shore]

def build_paint_layer(root):
    """The floor's top over the play square, 2 cm up: UV (0, 0) at Unity (-60, -60) = Blender (+60, +60), (1, 1) at Unity (+60, +60)."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 8
    vs = [[bm.verts.new((-H + 2 * H * i / n, -H + 2 * H * j / n, 0.02)) for i in range(n + 1)] for j in range(n + 1)]
    for j in range(n):
        for i in range(n):
            f = bm.faces.new((vs[j][i], vs[j][i + 1], vs[j + 1][i + 1], vs[j + 1][i]))
            for l in f.loops:
                l[uvl].uv = ((H - l.vert.co.x) / (2 * H), (H - l.vert.co.y) / (2 * H))
    bm.normal_update()
    assert all(f.normal.z > 0.99 for f in bm.faces)
    me = bpy.data.meshes.new("PAINT_Layer_%s" % N_)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(L.get_material())
    ob = bpy.data.objects.new("PAINT_Layer_%s" % N_, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = root
    return ob

# ---------------------------------------------------------------- the village's rope fence along its shore, lantern poles and strings of lights; reeds in the bays

def build_fence(root):
    fence, glow = MB(), MB()

    def lantern(at, toward):
        """A lantern hanging from a bracket at `at`, the bracket reaching `toward` (unit)."""
        tip = Vector(at) + Vector((toward[0], toward[1], 0)) * 0.95
        beam(fence, at, tip, 0.1, IRON)
        beam(fence, tip, tip - Vector((0, 0, 0.3)), 0.04, IRON, caps=(False, False))
        c = tip - Vector((0, 0, 0.3))
        lathe(fence, [(0.3, c.z - 0.1), (0.05, c.z + 0.08)], 4, [IRON], cx=c.x, cy=c.y, cap0=IRON, a0=PI / 4)
        box(glow, c.x - 0.17, c.x + 0.17, c.y - 0.17, c.y + 0.17, c.z - 0.56, c.z - 0.1, WARM, top=WARM2)
        box(fence, c.x - 0.21, c.x + 0.21, c.y - 0.21, c.y + 0.21, c.z - 0.64, c.z - 0.56, IRON)
        for sx in (-1, 1):
            for sy in (-1, 1):
                beam(fence, (c.x + sx * 0.19, c.y + sy * 0.19, c.z - 0.56), (c.x + sx * 0.19, c.y + sy * 0.19, c.z - 0.1), 0.035, IRON, caps=(False, False))

    def post(q, tall, seed):
        g = ground(q[0], q[1])
        top = g + (4.1 if tall else 1.3 + 0.12 * fbm(seed * 0.7, 3.0, 47))
        t = 0.26 if tall else 0.2
        beam(fence, (q[0], q[1], g - 0.5), (q[0], q[1], top), t, LOG_B if tall else LOG_A, caps=(False, True))
        box(fence, q[0] - t * 0.62, q[0] + t * 0.62, q[1] - t * 0.62, q[1] + t * 0.62, top, top + 0.12, SNOW[0], skip=("-z",))
        if tall:
            l = math.hypot(q[0], q[1])
            lantern((q[0], q[1], top - 0.45), (-q[0] / l, -q[1] / l))
        return (q[0], q[1], top, g + 1.3)

    def run(a0, a1):
        """Posts every 6 m or so on the bank from one bearing to another, every fourth a lantern pole; ropes and lights between."""
        posts, a, k = [], a0, 0
        while a <= a1 + 1e-6:
            posts.append(post(shore_at(a, 3.2), k % 4 == 0, k + int(a0)) + (k % 4 == 0,))
            a += math.degrees(6.0 / shore_r(math.radians(a)))
            k += 1
        for p, q in zip(posts[:-1], posts[1:]):
            for drop in (0.3, 0.95):
                pa, pb = Vector((p[0], p[1], p[3] - drop)), Vector((q[0], q[1], q[3] - drop))
                pts = [pa, pa.lerp(pb, 0.33) - Vector((0, 0, 0.16)), pa.lerp(pb, 0.67) - Vector((0, 0, 0.16)), pb]
                for u, v in zip(pts[:-1], pts[1:]):
                    beam(fence, u, v, 0.07, ROPE, caps=(False, False))
        talls = [(p[0], p[1], p[2] - 0.12) for p in posts if p[4]]
        for i in range(len(talls) - 1):
            a, b = Vector(talls[i]), Vector(talls[i + 1])
            seg = 12
            pts = [a.lerp(b, t) - Vector((0, 0, 1.25 * 4 * t * (1 - t))) for t in (j / seg for j in range(seg + 1))]
            for u, v in zip(pts[:-1], pts[1:]):
                beam(fence, u, v, 0.035, IRON, caps=(False, False))
            for j in range(1, seg):
                c, r = pts[j] - Vector((0, 0, 0.2)), 0.15
                col = BULBS[(i * 3 + j) % len(BULBS)]
                ring = [c + Vector((r * math.cos(t), r * math.sin(t), 0)) for t in (PI / 4, 3 * PI / 4, 5 * PI / 4, 7 * PI / 4)]
                for q in range(4):
                    glow.face([ring[q], ring[(q + 1) % 4], c + Vector((0, 0, 0.2))], col, away=tuple(c))
                    glow.face([ring[q], ring[(q + 1) % 4], c - Vector((0, 0, 0.22))], col, away=tuple(c))

    pier = math.degrees(math.atan2(PIER_Y0 + 14.0, (PIER_X[0] + PIER_X[1]) / 2))
    run(62.0, pier - 4.5)
    run(pier + 4.5, 143.0)
    # a lantern on each headland
    for at, _, wide in HEADS:
        post(shore_at(at + 0.5 * wide, 2.6), True, int(at))

    # reeds standing through the ice in the quiet corners: thin, at the bank's foot
    reeds = MB()
    rnd = random.Random(73)
    tones = [ROPE, PLANK[1], STONE[0], "A65C2A"]
    for a0, a1, every in ((182.0, 214.0, 2.6), (226.0, 272.0, 2.2), (303.0, 338.0, 2.4), (72.0, 86.0, 3.0), (126.0, 146.0, 3.2)):
        a = a0
        while a < a1:
            for _ in range(rnd.randint(4, 9)):
                x, y = shore_at(a + rnd.uniform(-0.8, 0.8), rnd.uniform(-1.0, 0.5))
                hgt, lean = rnd.uniform(0.7, 1.7), rnd.uniform(0, 2 * PI)
                tip = (x + 0.22 * hgt * math.cos(lean), y + 0.22 * hgt * math.sin(lean), hgt)
                beam(reeds, (x, y, -0.05), tip, 0.045, rnd.choice(tones), caps=(False, True))
                if rnd.random() < 0.4:
                    beam(reeds, (tip[0], tip[1], tip[2] - 0.22), (tip[0] + 0.02 * math.cos(lean), tip[1] + 0.02 * math.sin(lean), tip[2] + 0.06), 0.1, WOOD_DK)
            a += every * rnd.uniform(0.7, 1.5)
    return [fence.build("DECO_%s_fence" % N_, parent=root), glow.build("DECO_%s_glow_lights" % N_, parent=root), reeds.build("DECO_%s_reeds" % N_, parent=root)]

# ---------------------------------------------------------------- the pier out from the village, and the boats frozen in beside it

def rowboat(mb, M, upturned, hull, hull2, snow=True):
    x = X(mb, M)
    half, wide, deep = 2.6, 0.95, 0.82
    rings = []
    for i in range(9):
        t = -1.0 + 2.0 * i / 8
        w = max(0.07, wide * (1.0 - abs(t) ** 2.6) ** 0.55)
        hg = deep * (1.0 - 0.3 * t * t)
        y = t * half
        if upturned:
            rings.append([(-w, y, -0.05), (-0.78 * w, y, 0.55 * hg), (0.0, y, hg), (0.78 * w, y, 0.55 * hg), (w, y, -0.05)])
        else:
            hg = deep * (0.8 + 0.3 * t * t)
            rings.append([(-w, y, hg), (-0.8 * w, y, 0.3 * hg), (0.0, y, 0.0), (0.8 * w, y, 0.3 * hg), (w, y, hg), (0.86 * w, y, hg * 0.84), (-0.86 * w, y, hg * 0.84)])
    for k in range(8):
        a, b = rings[k], rings[k + 1]
        c = sum((Vector(p) for p in a + b), Vector()) / (2 * len(a))
        for i in range(len(a) - (1 if upturned else 0)):
            j = (i + 1) % len(a)
            if upturned:
                col = SNOW[(k + i) % 3] if snow and i in (1, 2) and 1 <= k <= 6 else (hull, hull2)[i in (1, 2)]
            else:
                col = SNOW[(k + i) % 3] if i == 5 else WOOD_DK if i in (4, 6) else (hull, hull2)[i in (1, 2)]
            x.face([a[i], a[j], b[j], b[i]], col, away=tuple(c))
    x.face(rings[0], hull, hint=(0, -1, 0))
    x.face(rings[-1], hull, hint=(0, 1, 0))
    if upturned:
        beam(x, (0, -half * 0.86, deep * 0.8), (0, half * 0.86, deep * 0.8), 0.1, WOOD_DK, tw=0.22)
        beam(x, (0, -half * 0.5, deep * 0.99), (0, half * 0.5, deep * 0.99), 0.1, WOOD_DK, tw=0.16)
    return [tuple((M @ Vector((p[0] * 1.04, p[1] * 1.02, 0.0)))[:2]) for p in [r[0] for r in rings] + [r[4] for r in reversed(rings)]]

def build_pier(root):
    mb, glow = MB(), MB()
    rnd = random.Random(61)
    x0, x1 = PIER_X
    xc, zc = (x0 + x1) / 2, 1.15
    y = PIER_Y0
    while land(xc, y)[0] < 3.0:
        y += 0.5
    y1 = y
    n = int(round((y1 - PIER_Y0) / 0.6))
    for k in range(n):
        ya, yb = PIER_Y0 + (y1 - PIER_Y0) * k / n, PIER_Y0 + (y1 - PIER_Y0) * (k + 1) / n
        skip = tuple(f for f, on in (("-y", k > 0), ("+y", k < n - 1)) if on)
        box(mb, x0, x1, ya, yb, zc - 0.14, zc, PLANK[int(h2(k, 3, 60) * 2.999)], skip=skip)
    for sx in (x0 + 0.55, x1 - 0.55):
        box(mb, sx - 0.1, sx + 0.1, PIER_Y0 + 0.05, y1, zc - 0.44, zc - 0.14, WOOD_DK, skip=("+z",))
    rows = []
    yy = PIER_Y0 + 0.35
    while yy < y1 - 1.0:
        rows.append(yy)
        yy += 5.2
    tops = {x0 + 0.2: [], x1 - 0.2: []}
    for r, yy in enumerate(rows):
        base = min(ground(xc, yy), 0.0) - 0.4
        tall = r == 0
        for px in tops:
            top = zc + (3.1 if tall else 0.95)
            cylinder(mb, px, yy, 0.2, base, top, 6, LOG_B if tall else LOG_A)
            cylinder(mb, px, yy, 0.25, top, top + 0.11, 6, SNOW[0], top=SNOW[0])
            tops[px].append((px, yy, zc + 0.8))
            if land(px, yy)[0] < -0.4:
                # the ice has heaved up round the pile
                lathe(mb, [(0.62, -0.03), (0.42, 0.16), (0.2, 0.22)], 6, [SNOW[1], SNOW[2]], cx=px, cy=yy)
        beam(mb, (x0 + 0.2, yy, zc - 0.55), (x1 - 0.2, yy, zc - 0.55), 0.16, WOOD_DK, caps=(False, False))
        if r == 0:
            for px, sgn in ((x0 + 0.2, -1), (x1 - 0.2, 1)):
                at = (px, yy, zc + 2.75)
                tip = Vector(at) + Vector((0, -0.8, 0))
                beam(mb, at, tip, 0.09, IRON)
                c = tip - Vector((0, 0, 0.25))
                beam(mb, tip, c, 0.04, IRON, caps=(False, False))
                box(glow, c.x - 0.17, c.x + 0.17, c.y - 0.17, c.y + 0.17, c.z - 0.5, c.z - 0.06, WARM, top=WARM2)
                box(mb, c.x - 0.21, c.x + 0.21, c.y - 0.21, c.y + 0.21, c.z - 0.58, c.z - 0.5, IRON)
                lathe(mb, [(0.3, c.z - 0.06), (0.05, c.z + 0.1)], 4, [IRON], cx=c.x, cy=c.y, cap0=IRON, a0=PI / 4)
    for px, row in tops.items():
        for a, b in zip(row[:-1], row[1:]):
            pa, pb = Vector(a), Vector(b)
            pts = [pa, pa.lerp(pb, 0.5) - Vector((0, 0, 0.18)), pb]
            for u, v in zip(pts[:-1], pts[1:]):
                beam(mb, u, v, 0.07, ROPE, caps=(False, False))
    # snow lying on the boards, and what was left out on them
    for _ in range(9):
        cy = rnd.uniform(PIER_Y0 + 1.0, y1 - 1.0)
        sx = rnd.choice((x0, x1))
        w, l = rnd.uniform(0.5, 1.3), rnd.uniform(1.2, 3.2)
        xa, xb = sorted((sx, sx + (w if sx == x0 else -w)))
        box(mb, xa + 0.02, xb, cy - l / 2, cy + l / 2, zc - 0.02, zc + 0.07, SNOW[1], skip=("-z",))
    for cx, cy, s in ((x0 + 0.75, PIER_Y0 + 7.4, 0.8), (x0 + 0.8, PIER_Y0 + 8.5, 0.62), (x1 - 0.7, PIER_Y0 + 11.6, 0.7)):
        box(mb, cx - s / 2, cx + s / 2, cy - s / 2, cy + s / 2, zc, zc + s, PLANK[1], top=SNOW[0], skip=("-z",))
        for dz in (0.12, s - 0.2):
            box(mb, cx - s / 2 - 0.03, cx + s / 2 + 0.03, cy - s / 2 - 0.03, cy + s / 2 + 0.03, zc + dz, zc + dz + 0.08, WOOD_DK, skip=("-z", "+z"))
    lathe(mb, [(0.34, zc), (0.42, zc + 0.45), (0.34, zc + 0.9), (0.3, zc + 0.9)], 8, [LOG_A, LOG_D, IRON], cx=x1 - 0.75, cy=PIER_Y0 + 4.6, cap1=SNOW[0])
    obstacle([(x0, PIER_Y0), (x1, PIER_Y0), (x1, y1), (x0, y1)], 1.6)

    foot = rowboat(mb, place(BOAT[0], BOAT[1], -0.12, BOAT[2]), True, TEAL_DK, "4E5E48")
    obstacle(foot, 1.4)
    bx, by = x0 - 6.5, y1 + 1.5
    rowboat(mb, place(bx, by, ground(bx, by) + 0.12, 68.0) @ Matrix.Rotation(math.radians(8.0), 4, "Y"), False, RED_DK, "8F4230")
    return [mb.build("DECO_%s_pier" % N_, parent=root), glow.build("DECO_%s_glow_pier" % N_, parent=root)], y1

# ---------------------------------------------------------------- on the ice: fishing huts, snowmen, the island with the fire ring; the igloo on the south bank

def fish_hut(mb, glow, gloss, M, body, trim, rnd, smoke=None, w=2.7, d=2.8, hf=2.5, hb=2.05):
    x, xg, xi = X(mb, M), X(glow, M), X(gloss, M)
    for s in (-1, 1):
        box(x, s * (w / 2 - 0.3) - 0.11, s * (w / 2 - 0.3) + 0.11, -d / 2 - 0.4, d / 2 + 0.4, -0.03, 0.2, WOOD_DK, skip=("-z",))
    z0 = 0.2
    zt = lambda y: hf + (hb - hf) * (y + d / 2) / d
    n = 6
    for i in range(n):
        xa, xb = -w / 2 + w * i / n, -w / 2 + w * (i + 1) / n
        col = trim if i % 3 == 1 else body
        x.face([(xa, -d / 2, z0), (xb, -d / 2, z0), (xb, -d / 2, hf), (xa, -d / 2, hf)], col, hint=(0, -1, 0))
        x.face([(xa, d / 2, z0), (xb, d / 2, z0), (xb, d / 2, hb), (xa, d / 2, hb)], col, hint=(0, 1, 0))
        ya, yb = -d / 2 + d * i / n, -d / 2 + d * (i + 1) / n
        for sx in (-1, 1):
            x.face([(sx * w / 2, ya, z0), (sx * w / 2, yb, z0), (sx * w / 2, yb, zt(yb)), (sx * w / 2, ya, zt(ya))], col, hint=(sx, 0, 0))
    x.face([(-w / 2, -d / 2, z0), (w / 2, -d / 2, z0), (w / 2, d / 2, z0), (-w / 2, d / 2, z0)], WOOD_DK, hint=DOWN)
    for sx in (-1, 1):
        for sy, top in ((-1, hf), (1, hb)):
            cx, cy = sx * w / 2, sy * d / 2
            box(x, cx - 0.07, cx + 0.07, cy - 0.07, cy + 0.07, z0, top, SNOW[2], skip=("-z", "+z"))
    we, yf, yb_ = w / 2 + 0.28, -d / 2 - 0.4, d / 2 + 0.3
    zf, zb = zt(yf) + 0.02, zt(yb_) + 0.02
    ring = lambda yy, zz, a, b, e=0.0: [(-we - e, yy, zz + a), (we + e, yy, zz + a), (we + e, yy, zz + b), (-we - e, yy, zz + b)]
    loft(x, [ring(yf, zf, 0.0, 0.1), ring(yb_, zb, 0.0, 0.1)], [IRON], cap0=IRON, cap1=IRON)
    loft(x, [ring(yf - 0.06, zf, 0.1, 0.36, 0.06), ring(yb_ + 0.06, zb, 0.1, 0.34, 0.06)], [SNOW[0]], cap0=SNOW[1], cap1=SNOW[1])
    for k in range(7):
        if rnd.random() < 0.75:
            icicle(xi, (-we + 0.2 + (2 * we - 0.4) * k / 6, yb_ + 0.02, zb + 0.08), rnd.uniform(0.2, 0.6), 0.06, ICICLE[k % 3])
    P = lambda s, o, z: (s, -d / 2 - o, z)
    pbox(x, P, -0.47, 0.47, 0.0, 0.07, z0, z0 + 1.9, WOOD_DK)
    xg.face([P(-0.24, 0.09, z0 + 1.2), P(0.24, 0.09, z0 + 1.2), P(0.24, 0.09, z0 + 1.62), P(-0.24, 0.09, z0 + 1.62)], WARM, hint=(0, -1, 0))
    pbox(x, P, 0.3, 0.38, 0.07, 0.13, z0 + 0.85, z0 + 1.0, YEL_DK)
    Q = lambda s, o, z: (w / 2 + o, s, z)
    xg.face([Q(-0.4, 0.04, 1.25), Q(0.4, 0.04, 1.25), Q(0.4, 0.04, 1.85), Q(-0.4, 0.04, 1.85)], WARM2, hint=(1, 0, 0))
    for s0, s1, za, zb2 in ((-0.48, 0.48, 1.17, 1.25), (-0.48, 0.48, 1.85, 1.93), (-0.48, -0.4, 1.25, 1.85), (0.4, 0.48, 1.25, 1.85), (-0.03, 0.03, 1.25, 1.85)):
        pbox(x, Q, s0, s1, 0.0, 0.08, za, zb2, SNOW[2])
    px, py = w * 0.22, d * 0.18
    tube(x, [(px, py, zt(py)), (px, py, hf + 0.75)], 0.11, 6, IRON)
    lathe(x, [(0.24, hf + 0.75), (0.04, hf + 0.95)], 6, [IRON], cx=px, cy=py, cap0=IRON)
    if smoke:
        mk(smoke, x.at((px, py, hf + 1.0)), parent=smoke_root[0])
    # a pail and a stool by the door
    lathe(x, [(0.17, 0.0), (0.22, 0.36), (0.19, 0.36)], 6, ["8F979F", "5A5F66"], cx=0.95, cy=-d / 2 - 0.5, cap1="5F8FAE")
    box(x, -1.2, -0.75, -d / 2 - 0.72, -d / 2 - 0.3, 0.32, 0.4, PLANK[0])
    for sx, sy in ((-1.15, -0.67), (-0.8, -0.67), (-1.15, -0.35), (-0.8, -0.35)):
        box(x, sx - 0.03, sx + 0.03, -d / 2 + sy + 0.0 - 0.03, -d / 2 + sy + 0.03, 0.0, 0.32, WOOD_DK, skip=("-z", "+z"))

smoke_root = [None]

def snowman(mb, x, y, turn, scarf, hat):
    X_ = X(mb, place(x, y, 0.0, turn))
    ball(X_, (0, 0, 0.78), 0.95, [SNOW[1], SNOW[0], SNOW[2]], squash=0.86)
    ball(X_, (0, 0, 1.98), 0.68, [SNOW[2], SNOW[0], SNOW[1]], squash=0.9)
    ball(X_, (0, 0, 2.88), 0.46, [SNOW[0], SNOW[2]], squash=0.95)
    tube(X_, [(0, -0.4, 2.88), (0, -0.98, 2.84)], 0.09, 5, FIRE[0], rs=[0.1, 0.012])
    for sx in (-0.17, 0.17):
        box(X_, sx - 0.05, sx + 0.05, -0.46, -0.37, 2.98, 3.08, IRON)
    for z, yy in ((1.72, -0.66), (2.0, -0.7), (2.28, -0.63)):
        box(X_, -0.06, 0.06, yy - 0.03, yy + 0.06, z - 0.06, z + 0.06, IRON)
    for s in (-1, 1):
        beam(X_, (s * 0.55, 0, 2.1), (s * 1.5, -0.2, 2.62), 0.07, TRUNK)
        beam(X_, (s * 1.2, -0.14, 2.46), (s * 1.42, -0.5, 2.72), 0.05, TRUNK)
    lathe(X_, [(0.44, 2.44), (0.52, 2.52), (0.44, 2.62)], 8, [scarf], cap0=scarf, cap1=scarf)
    box(X_, 0.2, 0.4, -0.56, -0.44, 1.95, 2.5, scarf)
    if hat == "pail":
        lathe(X_, [(0.4, 3.22), (0.33, 3.74)], 8, ["8F979F"], cap0="5A5F66", cap1="5A5F66")
    else:
        lathe(X_, [(0.47, 3.16), (0.47, 3.32), (0.4, 3.34), (0.12, 3.86)], 8, [SNOW[2], hat, hat], cap1=hat)
        ball(X_, (0, 0, 3.92), 0.13, [SNOW[0]], n=6, m=3)
    obstacle(circle(10, 1.0, x, y), 3.6)

def build_on_ice(root):
    mb, glow, gloss = MB(), MB(), MB()
    rnd = random.Random(88)
    for k, (hx, hy, turn, body, trim, smoke) in enumerate(HUTS):
        fish_hut(mb, glow, gloss, place(hx, hy, 0.0, turn), body, trim, rnd, smoke="MK_SMOKE_hut_%d" % (k + 1) if smoke else None)
        a = math.radians(turn - 90.0)
        obstacle(rect_poly(hx + 0.28 * math.cos(a), hy + 0.28 * math.sin(a), 3.3, 3.75, turn), 3.0)
    snowman(mb, SNOWMEN[0][0], SNOWMEN[0][1], 150.0, RED, "pail")
    snowman(mb, SNOWMEN[1][0], SNOWMEN[1][1], -110.0, "3FAF5B", BLUE)

    # the island at the middle: a low snowy rock, two pines, the fire ring on its top
    ix, iy, ir, stretch, turn = ISLE
    f = blob_fn(random.Random(5), lobes=4, rough=0.1)
    ca, sa = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    m = 22
    def isle(s, z):
        out = []
        for i in range(m):
            t = 2 * PI * i / m
            u, v = ir * stretch * f(t) * s * math.cos(t), ir * f(t) * s * math.sin(t)
            out.append((ix + ca * u - sa * v, iy + sa * u + ca * v, z))
        return out
    rings = [isle(1.0, -0.06), isle(0.95, 0.5), isle(0.85, 0.9), isle(0.62, ISLE_TOP), isle(0.25, ISLE_TOP + 0.03)]
    for k in range(len(rings) - 1):
        a, b = rings[k], rings[k + 1]
        for i in range(m):
            j = (i + 1) % m
            r = h2(i, k, 91)
            col = ROCK[int(r * 4.999)] if k == 0 and h2(i // 2, 3, 92) > 0.45 else SNOW[int(r * 2.999)]
            mb.face([a[i], a[j], b[j], b[i]], col, away=(ix, iy, -3.0))
    mb.face(rings[-1], SNOW[0], hint=UP)
    obstacle([q[:2] for q in rings[0]], 3.0)
    for s, hgt in ((0.7, 6.8), (-0.72, 5.4)):
        u = ir * stretch * s
        pine(mb, ix + ca * u, iy + sa * u, 0.85, hgt, rnd, True)
    for k in range(5):
        t = 2 * PI * (k + 0.3) / 5
        rock(mb, ix + ca * ir * stretch * 0.93 * math.cos(t) - sa * ir * 0.93 * math.sin(t), iy + sa * ir * stretch * 0.93 * math.cos(t) + ca * ir * 0.93 * math.sin(t), 0.1,
             rnd.uniform(0.5, 0.95), rnd)
    # the fire ring: stones, a stack burning, log benches round it (built about the island's top)
    ice_mb, ice_glow = mb, glow
    mb, glow = X(ice_mb, place(ix, iy, ISLE_TOP)), X(ice_glow, place(ix, iy, ISLE_TOP))
    for k in range(10):
        a = 2 * PI * k / 10
        rock(mb, 1.3 * math.cos(a), 1.3 * math.sin(a), 0.14, 0.3 + 0.1 * h2(k, 1, 70), rnd, snow=False)
    glow.face([(x, y, 0.1) for x, y in circle(8, 1.0)], FIRE[2], hint=UP)
    for k in range(6):
        a = 2 * PI * k / 6 + 0.3
        beam(mb, (0.85 * math.cos(a), 0.85 * math.sin(a), 0.08), (-0.12 * math.cos(a), -0.12 * math.sin(a), 1.45), 0.2, (TRUNK, TRUNK_DK, IRON)[k % 3])
    # flames: a ring of tongues leaning in, a taller one in the middle
    def tongue(bx, by, r, zt, col, tipc, lean):
        base = [(bx + r * math.cos(t), by + r * math.sin(t), 0.3) for t in (PI / 4 + PI / 2 * i for i in range(4))]
        mid = [(bx * (1 - lean * 0.4) + r * 1.15 * math.cos(t), by * (1 - lean * 0.4) + r * 1.15 * math.sin(t), 0.3 + (zt - 0.3) * 0.38) for t in (PI / 2 * i for i in range(4))]
        tip = (bx * (1 - lean) + 0.12 * math.cos(zt * 7), by * (1 - lean) + 0.12 * math.sin(zt * 7), zt)
        for i in range(4):
            j = (i + 1) % 4
            glow.face([base[i], base[j], mid[i]], col, away=(bx, by, 0.6))
            glow.face([base[j], mid[j], mid[i]], col, away=(bx, by, 0.6))
            glow.face([mid[i], mid[j], tip], tipc, away=(bx, by, 0.6))
    for k in range(5):
        a = 2 * PI * k / 5 + 0.4
        tongue(0.5 * math.cos(a), 0.5 * math.sin(a), 0.3, 1.35 + 0.5 * h2(k, 1, 71), FIRE[0], FIRE[2], 0.7)
    for k in range(3):
        a = 2 * PI * k / 3 + 1.2
        tongue(0.2 * math.cos(a), 0.2 * math.sin(a), 0.24, 1.9 + 0.45 * h2(k, 2, 71), FIRE[1], FIRE[0], 0.5)
    tongue(0.0, 0.0, 0.2, 2.6, FIRE[1], FIRE[1], 0.0)
    for k in range(5):
        a = 2 * PI * (k + 0.2) / 5.6 + 0.5
        Xb = X(mb, place(2.95 * math.cos(a), 2.95 * math.sin(a), 0.0, math.degrees(a) + 90.0))
        tube(Xb, [(-1.15, 0, 0.5), (1.15, 0, 0.5)], 0.27, 6, (LOG_A, LOG_D)[k % 2])
        for sx in (-0.75, 0.75):
            tube(Xb, [(sx, -0.3, 0.14), (sx, 0.3, 0.14)], 0.2, 6, LOG_B)
        if k % 2 == 0:
            box(Xb, -0.9 + 0.5 * k / 4, 0.2 + 0.5 * k / 4, -0.26, 0.26, 0.74, 0.84, SNOW[0], skip=("-z",))
        if k == 3:
            box(Xb, -0.2, 0.75, -0.3, 0.3, 0.76, 0.86, RED, skip=("-z",))
    Xw = X(mb, place(-1.9, -2.3, 0.0, 35.0))
    for i in range(4):
        for j in range(3 - (i > 2)):
            tube(Xw, [(-0.55, -0.42 + 0.3 * j + 0.15 * (i % 2), 0.16 + 0.27 * i), (0.55, -0.42 + 0.3 * j + 0.15 * (i % 2), 0.16 + 0.27 * i)], 0.14, 5, (LOG_C, LOG_A, LOG_D)[(i + j) % 3])
    mb, glow = ice_mb, ice_glow
    mk("MK_FIRE", (ix, iy, ISLE_TOP + 0.9), parent=root)
    mk("MK_SMOKE_fire", (ix, iy, ISLE_TOP + 3.0), parent=root)

    # the igloo on the south headland, its tunnel looking at the lake
    ix, iy, ir = IGLOO
    iz = min(ground(ix + dx, iy + dy) for dx in (-2.5, 0.0, 2.5) for dy in (-2.5, 0.0, 2.5)) - 0.05
    look = math.degrees(math.atan2(-ix, iy))
    courses = [(ir * math.cos(math.radians(a)), ir * 0.9 * math.sin(math.radians(a))) for a in (0, 17, 34, 51, 68, 82)]
    n = 14
    tones = [SNOW_SH, SNOW[1], "D9D9D3", SNOW[2], ICE_A]
    for k in range(len(courses) - 1):
        (r0, z0), (r1, z1) = courses[k], courses[k + 1]
        for i in range(n):
            a0, a1 = 2 * PI * (i + 0.5 * (k % 2)) / n, 2 * PI * (i + 1 + 0.5 * (k % 2)) / n
            q = [(ix + r0 * math.cos(a0), iy + r0 * math.sin(a0), iz + z0 - (0.6 if k == 0 else 0)), (ix + r0 * math.cos(a1), iy + r0 * math.sin(a1), iz + z0 - (0.6 if k == 0 else 0)),
                 (ix + r1 * math.cos(a1), iy + r1 * math.sin(a1), iz + z1), (ix + r1 * math.cos(a0), iy + r1 * math.sin(a0), iz + z1)]
            mb.face(q, tones[int(h2(i, k, 77) * 4.999)], away=(ix, iy, iz + 0.5))
    mb.face([(ix + courses[-1][0] * math.cos(2 * PI * (i + 0.5) / n), iy + courses[-1][0] * math.sin(2 * PI * (i + 0.5) / n), iz + courses[-1][1]) for i in range(n)], SNOW[0], hint=UP)
    Xi = X(mb, place(ix, iy, iz, look))
    arch = [(-1.2, -0.6), (-1.2, 0.75), (-0.85, 1.4), (0.0, 1.68), (0.85, 1.4), (1.2, 0.75), (1.2, -0.6)]
    ya, yb = -ir - 1.35, -ir + 0.9
    for i in range(len(arch) - 1):
        (xa, za), (xb, zb) = arch[i], arch[i + 1]
        Xi.face([(xa, ya, za), (xb, ya, zb), (xb, yb, zb), (xa, yb, za)], tones[(i * 2) % 5], away=(0, (ya + yb) / 2, 0.5))
    Xi.face([(px, ya, pz) for px, pz in arch], SNOW[2], hint=(0, -1, 0))
    Xi.face([(px * 0.7, ya - 0.05, max(-0.5, pz * 0.72)) for px, pz in arch], "2A3A47", hint=(0, -1, 0))
    # pines on the headlands
    for at, _, wide in HEADS[:2]:
        for da, out in ((-0.5 * wide, 6.5), (0.45 * wide, 8.0)):
            x, y = shore_at(at + da, out)
            if land(x, y)[0] > 2.2 and math.hypot(x - IGLOO[0], y - IGLOO[1]) > 6.5 and math.hypot(x - KNOLL[0], y - KNOLL[1]) > 7.0:
                pine(mb, x, y, ground(x, y) - 0.2, rnd.uniform(7.5, 10.5), rnd, True)
    return [mb.build("DECO_%s_onice" % N_, parent=root), glow.build("DECO_%s_glow_onice" % N_, parent=root), gloss.build("DECO_%s_gloss_onice" % N_, parent=root)]

# ---------------------------------------------------------------- the village: log cabins with snow on the roofs, lit windows, smoking chimneys

def cabin(mb, glow, gloss, M, w, d, hw, rnd, shut, door, smoke, logs=(LOG_A, LOG_B), pitch=40.0):
    x, xg, xi = X(mb, M), X(glow, M), X(gloss, M)
    fz = 0.45
    tp = math.tan(math.radians(pitch))
    hr = hw + w / 2 * tp
    box(x, -w / 2 - 0.2, w / 2 + 0.2, -d / 2 - 0.2, d / 2 + 0.2, -3.0, fz, STONE[1], top=STONE[0], skip=("-z",))
    nc = max(4, int(round((hw - fz) / 0.46)))
    ch = (hw - fz) / nc
    e = 0.36
    for k in range(nc):
        z0, z1 = fz + k * ch, fz + (k + 1) * ch
        col = logs[k % 2]
        for (ax, ay, bx, by, nr) in ((-w / 2, -d / 2, w / 2, -d / 2, (0, -1, 0)), (w / 2, -d / 2, w / 2, d / 2, (1, 0, 0)),
                                     (w / 2, d / 2, -w / 2, d / 2, (0, 1, 0)), (-w / 2, d / 2, -w / 2, -d / 2, (-1, 0, 0))):
            x.face([(ax, ay, z0), (bx, by, z0), (bx, by, z1), (ax, ay, z1)], col, hint=nr)
        for sx in (-1, 1):
            for sy in (-1, 1):
                if k % 2 == 0:
                    xa, xb = sorted((sx * w / 2, sx * (w / 2 + e)))
                    ya, yb = sorted((sy * (d / 2 - 0.02), sy * (d / 2 - 0.4)))
                else:
                    xa, xb = sorted((sx * (w / 2 - 0.02), sx * (w / 2 - 0.4)))
                    ya, yb = sorted((sy * d / 2, sy * (d / 2 + e)))
                box(x, xa, xb, ya, yb, z0 + 0.03, z1 - 0.03, logs[0], top=logs[1])
    roof_z = lambda xx: hw + (w / 2 - abs(xx)) * tp
    ns = max(4, int(round(w / 0.75 / 2)) * 2)
    for s in (-1, 1):
        for i in range(ns):
            xa, xb = -w / 2 + w * i / ns, -w / 2 + w * (i + 1) / ns
            x.face([(xa, s * d / 2, hw), (xb, s * d / 2, hw), (xb, s * d / 2, roof_z(xb)), (xa, s * d / 2, roof_z(xa))], (PLANK[2], PLANK[0])[i % 2], hint=(0, s, 0))
    # the roof: boards, then a thick slab of snow rolled over the eaves
    ov, ovf, ovb = 0.85, 1.9, 0.7
    ex, ze = w / 2 + ov, hw - ov * tp
    y0, y1 = -d / 2 - ovf, d / 2 + ovb
    for s in (-1, 1):
        board = [(0.0, hr - 0.08), (s * ex, ze - 0.08), (s * ex, ze + 0.12), (0.0, hr + 0.12)]
        loft(x, [[(px, y0, pz) for px, pz in board], [(px, y1, pz) for px, pz in board]], [WOOD_DK], cap0=WOOD_XDK, cap1=WOOD_XDK)
        snow = [(0.0, hr + 0.12), (s * ex, ze + 0.12), (s * (ex + 0.16), ze + 0.36), (s * (ex - 0.02), ze + 0.66), (0.0, hr + 0.72)]
        loft(x, [[(px, y0 - 0.14, pz) for px, pz in snow], [(px, y1 + 0.14, pz) for px, pz in snow]], [SNOW[1], SNOW[2], SNOW[1], SNOW[0], SNOW[0]], cap0=SNOW[2], cap1=SNOW[2])
        yy = y0 + 0.2
        while yy < y1:
            if rnd.random() < 0.8:
                icicle(xi, (s * (ex + 0.06), yy, ze + 0.16), rnd.uniform(0.25, 1.0), 0.07, ICICLE[int(rnd.random() * 2.999)])
            yy += rnd.uniform(0.3, 0.6)
    # the front: door, a window, the porch under the roof's overhang
    F = lambda s, o, z: (s, -d / 2 - o, z)
    def window(P, nr, sc, zc, ww, wh):
        for i in range(2):
            for j in range(2):
                sa, za = sc - ww / 2 + ww / 2 * i, zc - wh / 2 + wh / 2 * j
                xg.face([P(sa, 0.05, za), P(sa + ww / 2, 0.05, za), P(sa + ww / 2, 0.05, za + wh / 2), P(sa, 0.05, za + wh / 2)], (WARM, WARM2)[(i + j) % 2], hint=nr)
        t = 0.11
        pbox(x, P, sc - ww / 2 - t, sc + ww / 2 + t, 0.0, 0.12, zc + wh / 2, zc + wh / 2 + t, WOOD_XDK)
        pbox(x, P, sc - ww / 2 - t, sc + ww / 2 + t, 0.0, 0.12, zc - wh / 2 - t, zc - wh / 2, WOOD_XDK)
        pbox(x, P, sc - ww / 2 - t, sc - ww / 2, 0.0, 0.12, zc - wh / 2, zc + wh / 2, WOOD_XDK)
        pbox(x, P, sc + ww / 2, sc + ww / 2 + t, 0.0, 0.12, zc - wh / 2, zc + wh / 2, WOOD_XDK)
        pbox(x, P, sc - 0.035, sc + 0.035, 0.05, 0.1, zc - wh / 2, zc + wh / 2, WOOD_XDK)
        pbox(x, P, sc - ww / 2, sc + ww / 2, 0.05, 0.1, zc - 0.035, zc + 0.035, WOOD_XDK)
        pbox(x, P, sc - ww / 2 - 0.3, sc + ww / 2 + 0.3, 0.0, 0.3, zc - wh / 2 - t - 0.1, zc - wh / 2 - t, PLANK[0], top=SNOW[0])
        pbox(x, P, sc - ww / 2 - 0.26, sc + ww / 2 + 0.26, 0.02, 0.3, zc - wh / 2 - t, zc - wh / 2 - t + 0.1, SNOW[0])
        for sgn in (-1, 1):
            sa, sb = sorted((sc + sgn * (ww / 2 + t + 0.03), sc + sgn * (ww / 2 + t + 0.5)))
            pbox(x, P, sa, sb, 0.0, 0.07, zc - wh / 2 - 0.05, zc + wh / 2 + 0.05, shut)
    dx = -w * 0.2
    pbox(x, F, dx - 0.6, dx + 0.6, 0.0, 0.09, fz, fz + 2.2, door)
    pbox(x, F, dx - 0.75, dx - 0.6, 0.0, 0.14, fz, fz + 2.35, WOOD_XDK)
    pbox(x, F, dx + 0.6, dx + 0.75, 0.0, 0.14, fz, fz + 2.35, WOOD_XDK)
    pbox(x, F, dx - 0.75, dx + 0.75, 0.0, 0.14, fz + 2.2, fz + 2.35, WOOD_XDK)
    pbox(x, F, dx + 0.36, dx + 0.46, 0.09, 0.17, fz + 1.0, fz + 1.12, "D9A441")
    xg.face([F(dx - 0.3, 0.11, fz + 1.5), F(dx + 0.3, 0.11, fz + 1.5), F(dx + 0.3, 0.11, fz + 1.95), F(dx - 0.3, 0.11, fz + 1.95)], WARM, hint=(0, -1, 0))
    window(F, (0, -1, 0), w * 0.22, fz + 1.55, 1.5, 1.2)
    xg.face([F(-0.45, 0.04, hw + 0.75), F(0.45, 0.04, hw + 0.75), F(0.45, 0.04, hw + 1.55), F(-0.45, 0.04, hw + 1.55)], WARM2, hint=(0, -1, 0))
    for s0, s1, za, zb in ((-0.57, 0.57, hw + 0.63, hw + 0.75), (-0.57, 0.57, hw + 1.55, hw + 1.67), (-0.57, -0.45, hw + 0.75, hw + 1.55), (0.45, 0.57, hw + 0.75, hw + 1.55), (-0.04, 0.04, hw + 0.75, hw + 1.55)):
        pbox(x, F, s0, s1, 0.0, 0.1, za, zb, WOOD_XDK)
    for sgn, P in ((1, lambda s, o, z: (w / 2 + o, s, z)), (-1, lambda s, o, z: (-w / 2 - o, s, z))):
        for sc in ((-d * 0.2, d * 0.24) if d > 7.5 else (0.0,)):
            window(P, (sgn, 0, 0), sc, fz + 1.55, 1.3, 1.15)
    pd = ovf - 0.25
    for k in range(int(w / 0.5)):
        xa = -w / 2 + k * 0.5
        box(x, xa, min(w / 2, xa + 0.5), -d / 2 - pd, -d / 2, fz - 0.22, fz, PLANK[k % 3], skip=("-x", "+x") if 0 < k < int(w / 0.5) - 1 else ())
    box(x, -w / 2, w / 2, -d / 2 - pd, -d / 2 - pd + 0.25, -3.0, fz - 0.22, STONE[2], skip=("+z", "-z", "+y"))
    for sx in (-1, 1):
        px, py = sx * (w / 2 - 0.2), -d / 2 - pd + 0.2
        beam(x, (px, py, fz), (px, py, roof_z(px) - 0.1), 0.24, logs[1], caps=(False, False))
        beam(x, (px, py, fz + 1.0), (px, -d / 2, fz + 1.0), 0.12, logs[0])
        beam(x, (px, py, fz + 0.5), (px, -d / 2, fz + 0.5), 0.09, logs[0])
        box(x, px - 0.4, px + 0.4, py - 0.5, py + 0.4, fz, fz + 0.1, SNOW[0], skip=("-z",))
    for k in range(3):
        box(x, dx - 1.0, dx + 1.0, -d / 2 - pd - 0.45 * (k + 1), -d / 2 - pd - 0.45 * k, -3.0, fz - 0.24 * (k + 1), STONE[k % 3], top=SNOW[1] if k else STONE[0], skip=("-z", "+y"))
    # chimney
    cx, cy = w * 0.24, d * 0.12
    zc0, zc1 = roof_z(cx) - 0.4, hr + 1.15
    nb = 4
    for k in range(nb):
        box(x, cx - 0.6, cx + 0.6, cy - 0.6, cy + 0.6, zc0 + (zc1 - zc0) * k / nb, zc0 + (zc1 - zc0) * (k + 1) / nb, STONE[k % 3], skip=("-z", "+z"))
    box(x, cx - 0.72, cx + 0.72, cy - 0.72, cy + 0.72, zc1, zc1 + 0.2, STONE_DK)
    box(x, cx - 0.76, cx + 0.76, cy - 0.76, cy + 0.76, zc1 + 0.2, zc1 + 0.38, SNOW[0], skip=("-z",))
    box(x, cx - 0.32, cx + 0.32, cy - 0.32, cy + 0.32, zc1 + 0.38, zc1 + 0.42, IRON, skip=("-z",))
    mk(smoke, x.at((cx, cy, zc1 + 0.6)), parent=smoke_root[0])
    # the woodpile under the eaves
    xa, xb = -w / 2 - 0.85, -w / 2 - 0.06
    for i in range(4):
        for j in range(6):
            yy = -d / 2 + 0.9 + j * 0.42 + (0.2 if i % 2 else 0.0)
            tube(x, [(xb, yy, fz - 0.2 + 0.19 + 0.36 * i), (xa, yy, fz - 0.2 + 0.19 + 0.36 * i)], 0.19, 5, (LOG_C, LOG_A, LOG_D, LOG_B)[(i * 3 + j) % 4])
    box(x, xa - 0.05, xb, -d / 2 + 0.6, -d / 2 + 3.5, fz - 0.2 + 1.44, fz - 0.2 + 1.62, SNOW[0], skip=("-z",))
    box(x, xa, xb, -d / 2 + 0.6, -d / 2 + 3.5, -3.0, fz - 0.2, STONE[2], skip=("-z",))

def build_village(root):
    mb, glow, gloss = MB(), MB(), MB()
    rnd = random.Random(33)
    for k, (cx, cy, turn, w, d, hw, shut, door) in enumerate(CABINS):
        M = place(cx, cy, 0.0, turn)
        base = max(ground(*(M @ Vector((sx * w / 2, sy * (d / 2 + 1.0), 0)))[:2]) for sx in (-1, 1) for sy in (-1, 1))
        cabin(mb, glow, gloss, place(cx, cy, base - 0.25, turn), w, d, hw, rnd, shut, door, "MK_SMOKE_cabin_%d" % (k + 1),
              logs=((LOG_A, LOG_B), (LOG_D, "69391C"), (LOG_A, "5F3E22"), (LOG_D, LOG_B))[k])
    # skis and poles stuck in the snow by the lodge, a sledge by the next one
    cx, cy = CABINS[0][0] + 7.8, CABINS[0][1] - 7.5
    g = ground(cx, cy)
    for i, col in enumerate((RED, BLUE, YEL, "3FAF5B")):
        beam(mb, (cx + i * 0.35, cy, g - 0.2), (cx + i * 0.35 + 0.08, cy + 0.25, g + 1.9), 0.04, col, tw=0.13)
    Xs = X(mb, place(CABINS[1][0] - 5.6, CABINS[1][1] - 6.0, ground(CABINS[1][0] - 5.6, CABINS[1][1] - 6.0) + 0.05, 30.0))
    for rx in (-0.3, 0.3):
        box(Xs, rx - 0.03, rx + 0.03, -0.8, 0.8, 0.0, 0.08, IRON)
        for ry in (-0.5, 0.5):
            box(Xs, rx - 0.03, rx + 0.03, ry - 0.03, ry + 0.03, 0.08, 0.32, RED_DK, skip=("-z", "+z"))
    for k in range(4):
        box(Xs, -0.38 + 0.2 * k, -0.22 + 0.2 * k, -0.75, 0.68, 0.32, 0.37, PLANK[k % 2])
    return [mb.build("DECO_%s_village" % N_, parent=root), glow.build("DECO_%s_glow_village" % N_, parent=root), gloss.build("DECO_%s_gloss_village" % N_, parent=root)]

# ---------------------------------------------------------------- pines with snow on their tiers, rocks along the shores

def pine(mb, x, y, z, hgt, rnd, detail):
    n, tiers = (7, 4) if detail else (5, 3)
    a0 = rnd.uniform(0, 2 * PI)
    r0 = hgt * rnd.uniform(0.19, 0.25)
    th = hgt * 0.13
    g1, g2 = rnd.choice(PINE[:4]), rnd.choice(PINE)
    heavy = rnd.random() < 0.28
    prism(mb, circle(5, hgt * 0.028 + 0.1, x, y, a0), z - 1.5, z + th + hgt * 0.12, TRUNK if rnd.random() < 0.6 else TRUNK_DK)
    span = hgt - th
    for k in range(tiers):
        zb = z + th + span * 0.8 * k / tiers
        zt = zb + span * (0.2 + 1.05 / tiers) if k < tiers - 1 else z + hgt
        rb = r0 * (1.0 - 0.68 * k / (tiers - 1))
        f = 0.36 if heavy else 0.56
        ang = [a0 + 0.4 * k + 2 * PI * i / n for i in range(n)]
        skirt = [(x + rb * (1.0 + 0.1 * (i % 2)) * math.cos(a), y + rb * (1.0 + 0.1 * (i % 2)) * math.sin(a), zb + (0.1 * (zt - zb) if i % 2 else 0.0)) for i, a in enumerate(ang)]
        rm, zm = rb * (1.0 - f * 0.82), zb + (zt - zb) * f
        mid = [(x + rm * (1.0 + 0.16 * ((i + 1) % 2)) * math.cos(a), y + rm * (1.0 + 0.16 * ((i + 1) % 2)) * math.sin(a), zm + (0.07 * (zt - zb) if i % 2 == 0 else -0.03 * (zt - zb))) for i, a in enumerate(ang)]
        mb.face(skirt, PINE[4], hint=DOWN)
        last = k == tiers - 1
        top = None if last else [(x + rb * 0.15 * math.cos(a), y + rb * 0.15 * math.sin(a), zt) for a in ang]
        for i in range(n):
            j = (i + 1) % n
            am = (ang[i] + ang[i] + 2 * PI / n) / 2
            out = (math.cos(am), math.sin(am), 0.6)
            mb.face([skirt[i], skirt[j], mid[j], mid[i]], g1 if (i + k) % 2 else g2, hint=out)
            if last:
                mb.face([mid[i], mid[j], (x, y, zt)], SNOW[(i + k) % 3], hint=out)
            else:
                mb.face([mid[i], mid[j], top[j], top[i]], SNOW[(i + k) % 3], hint=out)

def rock(mb, x, y, z, s, rnd, snow=True):
    n = 6
    a0 = rnd.uniform(0, 2 * PI)
    sq = rnd.uniform(0.7, 1.3)
    def ring(r, zz, jit):
        return [(x + r * sq * (1 + rnd.uniform(-jit, jit)) * math.cos(a0 + 2 * PI * i / n), y + r / sq * (1 + rnd.uniform(-jit, jit)) * math.sin(a0 + 2 * PI * i / n), zz + rnd.uniform(-jit, jit) * s * 0.4) for i in range(n)]
    rings = [ring(s * 0.95, z - 0.5 * s, 0.1), ring(s * 1.08, z + 0.25 * s, 0.2), ring(s * 0.74, z + 0.72 * s, 0.2), ring(s * 0.3, z + 0.95 * s, 0.1)]
    c1, c2 = rnd.choice(ROCK), rnd.choice(ROCK_DK)
    loft(mb, rings, [c2, c1, SNOW[rnd.randrange(3)] if snow else c1], cap1=SNOW[0] if snow else c1)

def near_cabin(x, y):
    for cx, cy, turn, w, d, _, _, _ in CABINS:
        if math.hypot(x - cx, y - cy) < max(w, d) * 0.5 + 5.0:
            return True
        if abs(x - cx) < w * 0.5 + 2.0 and cy - 34.0 < y < cy:
            return True  # the view of it from the ice
    return False

def build_forest(root, pier_end):
    near, far, rocks = MB(), MB(), MB()
    rnd = random.Random(17)
    spots, grid = [], {}
    tries = 0
    while len(spots) < 760 and tries < 120000:
        tries += 1
        x, y = rnd.uniform(-225.0, 225.0), rnd.uniform(-260.0, 225.0)
        r0 = math.hypot(x, y)
        if r0 > 235.0:
            continue
        d, isle = land(x, y)
        if d < 4.5:
            continue
        # between the low sun and the ice the trees stand back, so their shadows stay off the floor
        if 128.0 < math.degrees(math.atan2(y, x)) % 360.0 < 300.0 and d < 16.0:
            continue
        village = y > 48.0 and d < 46.0
        meadow = y < -40.0 and d < 60.0 and abs(x) < 110.0
        if near_cabin(x, y) or piste(x, y) or math.hypot(x - KNOLL[0], y - KNOLL[1]) < 6.5 or (abs(x - (PIER_X[0] + PIER_X[1]) / 2) < 6.0 and y < pier_end + 12.0) or math.hypot(x - IGLOO[0], y - IGLOO[1]) < 8.5:
            continue
        if math.hypot(x - LIFT_B[0], y - LIFT_B[1]) < 13.0 or (abs(y - 6.0) < 9.0 and x > 45.0):
            continue
        if ground_slope(x, y) > 0.85:
            continue
        keep = 0.3 if village else 0.22 if meadow else 0.4 if r0 > 150.0 else 1.0
        if rnd.random() > keep:
            continue
        gap = 5.2 if r0 < 130.0 else 6.5
        gx, gy = int(x // 7.0), int(y // 7.0)
        if any(math.hypot(x - px, y - py) < gap for i in (-1, 0, 1) for j in (-1, 0, 1) for px, py in grid.get((gx + i, gy + j), ())):
            continue
        grid.setdefault((gx, gy), []).append((x, y))
        spots.append((x, y, r0))
    n_near = 0
    for x, y, r0 in spots:
        detail = r0 < 128.0
        hgt = rnd.uniform(9.0, 17.0) if detail else rnd.uniform(12.0, 21.0)
        if y > 48.0 and land(x, y)[0] < 46.0:
            hgt *= 0.8
        elif 128.0 < math.degrees(math.atan2(y, x)) % 360.0 < 300.0 and land(x, y)[0] < 34.0:
            hgt *= 0.72
        pine(near if detail else far, x, y, ground(x, y), hgt, rnd, detail)
        n_near += detail
    # rocks along the shores and at the cliff's foot
    placed = 0
    tries = 0
    while placed < 78 and tries < 30000:
        tries += 1
        x, y = rnd.uniform(-80.0, 80.0), rnd.uniform(-80.0, 80.0)
        d, _ = land(x, y)
        cliff = x > 38.0 and abs(y) < 40.0
        s = rnd.uniform(0.7, 2.2) * (1.4 if cliff else 1.0)
        # behind the shore's wall: nothing leans out over the ice
        if not (0.4 + 0.6 * s < d < 7.0) or (abs(x - (PIER_X[0] + PIER_X[1]) / 2) < 6.0 and y > 0) or near_cabin(x, y) or (abs(y - 6.0) < 8.0 and x > 45.0):
            continue
        if math.hypot(x - IGLOO[0], y - IGLOO[1]) < 7.0 or rnd.random() < (0.2 if cliff else 0.5):
            continue
        rock(rocks, x, y, ground(x, y) - 0.1, s, rnd)
        placed += 1
    return [near.build("DECO_%s_pines" % N_, parent=root), far.build("DECO_%s_pines_far" % N_, parent=root), rocks.build("DECO_%s_rocks" % N_, parent=root)], len(spots), n_near

# ---------------------------------------------------------------- the lookout on its knoll, the ski lift up the mountain behind it

def build_tower(root):
    mb = MB()
    cx, cy = KNOLL
    z0 = ground(cx, cy) - 0.8
    zp = z0 + 12.3
    b, t = 2.8, 1.95
    half = lambda z: b + (t - b) * (z - z0) / (zp - z0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            beam(mb, (cx + sx * b, cy + sy * b, z0), (cx + sx * t, cy + sy * t, zp), 0.36, LOG_B, caps=(False, False))
    levels = [z0 + 1.2, z0 + 4.8, z0 + 8.4, zp - 0.3]
    for (ux, uy, vx, vy) in ((1, 0, 0, 1), (0, 1, 1, 0), (-1, 0, 0, 1), (0, -1, 1, 0)):
        for l in range(3):
            za, zb = levels[l], levels[l + 1]
            ha, hb = half(za), half(zb)
            A = lambda h, s, z: (cx + ux * h + vx * s * h, cy + uy * h + vy * s * h, z)
            beam(mb, A(ha, -1, za), A(hb, 1, zb), 0.16, LOG_A, caps=(False, False))
            beam(mb, A(ha, 1, za), A(hb, -1, zb), 0.16, LOG_A, caps=(False, False))
            beam(mb, A(hb, -1, zb), A(hb, 1, zb), 0.2, LOG_B, caps=(False, False))
    box(mb, cx - 3.0, cx + 3.0, cy - 3.0, cy + 3.0, zp, zp + 0.22, PLANK[0], top=SNOW[1])
    for sx in (-1, 1):
        for sy in (-1, 1):
            beam(mb, (cx + sx * 2.85, cy + sy * 2.85, zp + 0.2), (cx + sx * 2.85, cy + sy * 2.85, zp + 3.2), 0.24, LOG_B, caps=(False, False))
    for (ux, uy) in ((1, 0), (0, 1), (-1, 0), (0, -1)):
        vx, vy = -uy, ux
        for z in (zp + 0.75, zp + 1.25):
            beam(mb, (cx + ux * 2.85 - vx * 2.85, cy + uy * 2.85 - vy * 2.85, z), (cx + ux * 2.85 + vx * 2.85, cy + uy * 2.85 + vy * 2.85, z), 0.13, LOG_A, caps=(False, False))
        beam(mb, (cx + ux * 2.85, cy + uy * 2.85, zp + 0.2), (cx + ux * 2.85, cy + uy * 2.85, zp + 1.25), 0.12, LOG_A, caps=(False, False))
    lathe(mb, [(4.1, zp + 3.05), (0.2, zp + 5.3)], 4, [WOOD_DK], cx=cx, cy=cy, cap0=WOOD_XDK, a0=PI / 4)
    lathe(mb, [(4.25, zp + 3.12), (4.2, zp + 3.5), (2.2, zp + 4.7), (0.25, zp + 5.75)], 4, [SNOW[1], SNOW[0], SNOW[2]], cx=cx, cy=cy, a0=PI / 4)
    # the ladder up the lake side, a pennant on the roof
    for off in (-0.3, 0.3):
        beam(mb, (cx + b + 0.5, cy + off, z0 + 0.3), (cx + 3.05, cy + off, zp + 0.2), 0.1, LOG_A)
    for k in range(1, 26):
        f = k / 26.0
        px, pz = cx + b + 0.5 + (3.05 - b - 0.5) * f, z0 + 0.3 + (zp - 0.1 - z0) * f
        beam(mb, (px, cy - 0.3, pz), (px, cy + 0.3, pz), 0.07, LOG_C, caps=(False, False))
    beam(mb, (cx, cy, zp + 5.6), (cx, cy, zp + 8.6), 0.09, IRON)
    mb.face([(cx, cy, zp + 8.5), (cx, cy, zp + 7.6), (cx + 1.6, cy + 1.3, zp + 8.05)], RED, hint=(0.6, -0.8, 0))
    mb.face([(cx, cy, zp + 8.5), (cx, cy, zp + 7.6), (cx + 1.6, cy + 1.3, zp + 8.05)], RED_DK, hint=(-0.6, 0.8, 0))
    return [mb.build("DECO_%s_tower" % N_, parent=root)]

def build_lift(root):
    mb, glow = MB(), MB()
    n = lift_side()
    zb, zt = ground(*LIFT_B) + 8.5, ground(*LIFT_T) + 8.5
    B, T = Vector((LIFT_B[0], LIFT_B[1], zb)), Vector((LIFT_T[0], LIFT_T[1], zt))
    side = Vector((n[0], n[1], 0.0)) * 3.4
    along = (T - B).normalized()
    flat = Vector((along.x, along.y, 0.0)).normalized()
    loop = [B + side, T + side, T - side, B - side]
    for a, b in ((loop[0], loop[1]), (loop[2], loop[3])):
        beam(mb, a, b, 0.16, IRON, caps=(False, False))
    heights = []
    for t in (0.13, 0.3, 0.47, 0.64, 0.81):
        c = B.lerp(T, t)
        g = ground(c.x, c.y)
        heights.append(round(c.z - g, 1))
        beam(mb, (c.x, c.y, g - 2.0), (c.x, c.y, c.z + 1.0), 0.8, "8F979F", caps=(False, True))
        beam(mb, c - side * 1.2 + Vector((0, 0, 0.75)), c + side * 1.2 + Vector((0, 0, 0.75)), 0.5, "5A5F66")
        beam(mb, c - side * 1.2 + Vector((0, 0, 1.06)), c + side * 1.2 + Vector((0, 0, 1.06)), 0.14, SNOW[0], tw=0.54)
        for s in (-1, 1):
            p = c + side * s
            beam(mb, p - flat * 1.3 + Vector((0, 0, 0.3)), p + flat * 1.3 + Vector((0, 0, 0.3)), 0.3, IRON)
    for c, sgn, name in ((B, -1, "low"), (T, 1, "high")):
        g = ground(c.x, c.y)
        # the wheel the rope turns round, and the shed that drives it
        cylinder(mb, c.x, c.y, 3.4, c.z - 0.2, c.z + 0.2, 12, "8F979F", top="5A5F66", bottom="5A5F66")
        beam(mb, (c.x, c.y, g - 2.0), (c.x, c.y, c.z + 0.9), 1.0, "5A5F66", caps=(False, True))
        Xh = X(mb, place(c.x + flat.x * sgn * 6.5, c.y + flat.y * sgn * 6.5, min(g, ground(c.x + flat.x * sgn * 6.5, c.y + flat.y * sgn * 6.5)) - 1.5, math.degrees(math.atan2(flat.y, flat.x))))
        box(Xh, -3.2, 3.2, -3.6, 3.6, 0.0, 6.2, RED_DK, skip=("-z", "+z"))
        box(Xh, -3.3, 3.3, -3.7, 3.7, 1.5, 1.9, SNOW[2], skip=("-z", "+z"))
        for s in (-1, 1):
            Xh.face([(-3.2, s * 3.6, 6.2), (3.2, s * 3.6, 6.2), (0.0, s * 3.6, 8.2)], RED_DK, hint=(0, s, 0))
            Xh.face([(s * 3.9, -4.2, 5.75), (s * 3.9, 4.2, 5.75), (0.0, 4.2, 8.25), (0.0, -4.2, 8.25)], WOOD_DK, hint=(s, 0, 1))
            Xh.face([(s * 4.0, -4.3, 6.05), (s * 4.0, 4.3, 6.05), (0.0, 4.3, 8.75), (0.0, -4.3, 8.75)], SNOW[0], hint=(s, 0, 1))
            Xh.face([(s * 4.0, -4.3, 6.05), (s * 4.0, 4.3, 6.05), (s * 3.9, 4.2, 5.75), (s * 3.9, -4.2, 5.75)], SNOW[1], hint=(s, 0, 0))
            Xh.face([(s * 4.0, 4.3, 6.05), (0.0, 4.3, 8.75), (0.0, 4.2, 8.25), (s * 3.9, 4.2, 5.75)], SNOW[2], hint=(0, 1, 0))
            Xh.face([(s * 4.0, -4.3, 6.05), (0.0, -4.3, 8.75), (0.0, -4.2, 8.25), (s * 3.9, -4.2, 5.75)], SNOW[2], hint=(0, -1, 0))
        Xg = X(glow, Xh.M)
        for s in (-1, 1):
            Xg.face([(-1.2, s * 3.64, 3.0), (1.2, s * 3.64, 3.0), (1.2, s * 3.64, 4.6), (-1.2, s * 3.64, 4.6)], WARM, hint=(0, s, 0))
    lens = [(loop[(i + 1) % 4] - loop[i]).length for i in range(4)]
    total = sum(lens)
    cabins = []
    count = 14
    for k in range(count):
        d = total * k / count
        i = 0
        while d > lens[i]:
            d -= lens[i]
            i += 1
        a, b = loop[i], loop[(i + 1) % 4]
        hx, hy = (b - a).x, (b - a).y
        gb = MB()
        body, dark = ((RED, RED_DK), (YEL, YEL_DK), (BLUE, BLUE_DK))[k % 3]
        beam(gb, (0, 0, 0.12), (0, 0, -1.7), 0.16, IRON, caps=(True, False))
        box(gb, -0.3, 0.3, -0.5, 0.5, -0.08, 0.26, IRON)
        box(gb, -1.3, 1.3, -1.6, 1.6, -4.7, -3.7, body, skip=("+z",))
        box(gb, -1.32, 1.32, -1.62, 1.62, -3.7, -2.7, "2F4468", skip=("+z", "-z"))
        box(gb, -1.3, 1.3, -1.6, 1.6, -2.7, -1.9, body, skip=("-z",))
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(gb, sx * 1.34 - 0.08, sx * 1.34 + 0.08, sy * 1.64 - 0.08, sy * 1.64 + 0.08, -3.7, -2.7, dark, skip=("+z", "-z"))
        box(gb, -1.4, 1.4, -1.7, 1.7, -1.9, -1.7, SNOW[0], skip=("-z",))
        ob = gb.build("DECO_%s_gondola_%02d" % (N_, k + 1), loc=tuple(a.lerp(b, d / lens[i])), parent=root)
        ob.rotation_euler = (0.0, 0.0, math.atan2(hx, -hy))
        cabins.append(ob)
    marks = [mk("MK_LIFT_%d" % (i + 1), tuple(p), parent=root) for i, p in enumerate(loop)]
    return [mb.build("DECO_%s_lift" % N_, parent=root), glow.build("DECO_%s_glow_lift" % N_, parent=root)] + cabins, marks, heights

# ---------------------------------------------------------------- the frozen fall down the cliff, huts far out on the lake

def build_fall(root):
    gloss = MB()
    rnd = random.Random(9)
    yc = 6.0
    xs = 40.0
    while land(xs, yc)[0] < 0.0:
        xs += 0.25
    def proud(x, y, lift):
        e = 1.0
        nx, ny = -(ground(x + e, y) - ground(x - e, y)) / (2 * e), -(ground(x, y + e) - ground(x, y - e)) / (2 * e)
        n = Vector((nx, ny, 1.0)).normalized()
        return Vector((x, y, ground(x, y))) + n * lift
    for j in range(10):
        yy = yc - 5.4 + 1.2 * j + rnd.uniform(-0.3, 0.3)
        pts, rs = [], []
        m = 15
        for k in range(m + 1):
            xx = xs + 0.5 + k * 1.2
            pts.append(proud(xx, yy + 0.35 * math.sin(k * 0.9 + j), 0.25 + 0.2 * math.sin(k * 1.7 + j * 2.0)))
            rs.append((1.0 - 0.45 * k / m) * rnd.uniform(0.75, 1.05) * (0.55 if k == 0 else 1.0))
        tube(gloss, pts, 0.8, 5, ICICLE[0], rs=rs, cols=[ICICLE[(j + k) % len(ICICLE)] for k in range(3)] if j % 2 else [ICICLE[(j * 2 + k) % 4] for k in range(2)])
    f = blob_fn(rnd, rough=0.14)
    def mound(r, z):
        return [(xs - 1.5 + r * f(t) * math.cos(t) * 0.8, yc + r * f(t) * math.sin(t) * 1.25, z) for t in (2 * PI * i / 12 for i in range(12))]
    loft(gloss, [mound(4.6, -0.05), mound(3.6, 0.6), mound(2.2, 1.25), mound(0.9, 1.55)], [ICICLE[1], ICICLE[0], ICICLE[4]], cap1=ICICLE[1])
    # the heap of ice at its foot stands on the lake: part of the shore for the cars
    obstacle([q[:2] for q in mound(4.4, 0.0)], 1.8)
    # the stream above, frozen in its bed
    x0 = xs + 0.5 + 15 * 1.2 - 1.0
    for k in range(14):
        xa, xb = x0 + k * 4.0, x0 + (k + 1) * 4.0
        ya, yb = yc + 4.0 * math.sin(k * 0.55), yc + 4.0 * math.sin((k + 1) * 0.55)
        wa, wb = 3.6 - 0.14 * k, 3.6 - 0.14 * (k + 1)
        q = [proud(xa, ya - wa, 0.3), proud(xb, yb - wb, 0.3), proud(xb, yb + wb, 0.3), proud(xa, ya + wa, 0.3)]
        gloss.face(q[:3], ICICLE[k % 3], hint=UP)
        gloss.face([q[0], q[2], q[3]], ICICLE[(k + 1) % 3], hint=UP)
    return [gloss.build("DECO_%s_gloss_fall" % N_, parent=root)]

# ---------------------------------------------------------------- the mask, the checks, the export

def write_mask():
    """40 lines, line = cell z (first: most negative Unity z = Blender +y), character = cell x (first: most negative Unity x = Blender +x)."""
    rows, solid, soft = [], 0, 0
    for cz in range(CELLS):
        row = ""
        for cx in range(CELLS):
            bx, by = H - CELL * (cx + 0.5), H - CELL * (cz + 0.5)
            cov = sum(1 for i in range(6) for j in range(6) if foot_dist(bx - 1.25 + 0.5 * i, by - 1.25 + 0.5 * j) == 0.0) / 36.0
            if cov >= 0.5:
                row += "#"
                solid += 1
            elif cov > 0.0 or foot_dist(bx, by) < 3.6:
                row += "b"
                soft += 1
            else:
                row += "."
        rows.append(row)
    assert len(rows) == CELLS and all(len(r) == CELLS for r in rows)
    os.makedirs(os.path.dirname(OUT_MASK), exist_ok=True)
    with open(OUT_MASK, "w", newline="\n") as f:
        f.write("\n".join(rows))
    return rows, solid, soft

def mask_checks(rows):
    """(paintable cells, cells no car can reach from a start, cells in no 4 x 4 block of open cells: narrower than 12 m both ways)."""
    open_ = {(cx, cz) for cz in range(CELLS) for cx in range(CELLS) if rows[cz][cx] != "#"}
    start = (int((H - SPAWN_R) // CELL), CELLS // 2)
    assert start in open_, "a start on a solid cell"
    seen, todo = {start}, [start]
    while todo:
        cx, cz = todo.pop()
        for q in ((cx + 1, cz), (cx - 1, cz), (cx, cz + 1), (cx, cz - 1)):
            if q in open_ and q not in seen:
                seen.add(q)
                todo.append(q)
    wide = set()
    for cz in range(CELLS - 3):
        for cx in range(CELLS - 3):
            blk = [(cx + i, cz + j) for i in range(4) for j in range(4)]
            if all(q in open_ for q in blk):
                wide.update(blk)
    return len(open_), sorted(open_ - seen), sorted(open_ - wide)

def spawn_clearance():
    """The least room round PaintStudioArena.SpawnPose's ring (any angle: its own obstacles can turn a start on)."""
    return min(foot_dist(SPAWN_R * math.sin(math.radians(a)), SPAWN_R * math.cos(math.radians(a))) for a in range(0, 360, 2))

def export_fbx(path):
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')

def main():
    global COLB
    L.new_scene()
    root = mk("ARENA_%s" % N_, (0, 0, 0), display="PLAIN_AXES", size=3.0)
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    smoke_root[0] = root
    COLB = MB()
    # the whole shoreline inside the paint square, and well outside the ring the cars start on
    assert all(max(abs(x), abs(y)) <= SHORE_MAX + 1e-6 for x, y in SHORE), "the shore leaves the paint square"
    assert min(math.hypot(x, y) for x, y in SHORE) > SPAWN_R + 7.0, "the shore comes too near the starts"
    objs = []
    terrain, n_terrain = build_terrain(root)
    objs.append(terrain)
    shore, n_shore = build_shore(root)
    objs.append(shore)
    floor, n_ice = build_ice(root)
    objs.append(floor)
    objs += build_colliders(root)
    objs.append(build_paint_layer(root))
    o, pier_end = build_pier(root)
    objs += o
    objs += build_fence(root)
    objs += build_on_ice(root)
    objs += build_village(root)
    o, n_trees, n_near = build_forest(root, pier_end)
    objs += o
    objs += build_tower(root)
    o, lift, pylons = build_lift(root)
    objs += o
    objs += build_fall(root)
    objs.append(COLB.build("COL_%s_obstacles" % N_, parent=root))
    assert not L._P["new"], "palette untouched"

    rows, solid, soft = write_mask()
    room = spawn_clearance()
    assert room > 4.0, "an obstacle on the spawn ring (%.1f m)" % room
    n_open, cut_off, narrow = mask_checks(rows)
    assert not cut_off, "cells no car can reach: %s" % cut_off
    lake_area = 0.5 * sum(SHORE[i][0] * SHORE[(i + 1) % SHORE_N][1] - SHORE[(i + 1) % SHORE_N][0] * SHORE[i][1] for i in range(SHORE_N))

    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    per, total = L.stats()
    export_fbx(OUT_FBX)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
    rep = dict(fbx=OUT_FBX, tris_total=total, per_object=per, ice_tris=n_ice, terrain_tris=n_terrain, trees=n_trees, trees_near=n_near, lift_pylons=pylons,
               pier_end=round(pier_end, 1), mask=dict(path=OUT_MASK, solid=solid, no_bomb=soft, rows=rows, paintable=n_open, paintable_share=round(n_open / (CELLS * CELLS), 3), unreachable=len(cut_off), narrow=narrow),
               lake=dict(area=round(lake_area), share_of_square=round(lake_area / (4 * H * H), 3), nearest_shore=round(min(math.hypot(x, y) for x, y in SHORE), 1), shore_tris=n_shore),
               spawn_ring_clearance=round(room, 2),
               huts=[h[:3] for h in HUTS], objects=[x.name for x in objs], markers=[o.name for o in bpy.data.objects if o.name.startswith("MK_")])
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("TRIS", total, "ICE", n_ice, "TERRAIN", n_terrain, "TREES", n_trees, n_near, "PYLONS", pylons, "MASK solid", solid, "no-bomb", soft, "SPAWN ROOM %.1f" % room,
          "PAINTABLE", n_open, "%.1f%%" % (100.0 * n_open / (CELLS * CELLS)), "UNREACHABLE", len(cut_off), "NARROW", len(narrow), narrow[:12], "LAKE %.0f m2" % lake_area, "SHORE TRIS", n_shore)
    for r in rows:
        print("MASK", r)
    print("REPORT", OUT_REPORT)

main()
