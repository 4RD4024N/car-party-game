# Lale Bahçesi (PAINT WAR): a spring tulip farm in the polder, the modelled scene of PaintMode's arena Map_Paint_Tulip
# whole-scene model PaintTulip.fbx, root ARENA_PaintTulip at the floor centre; Blender (x, y, z) is Unity (-x, z, -y)
# play floor: a mown meadow with packed-earth tracks, its own outline inside the 120 x 120 m paint square (40 x 40 cells of 3 m), top at z = 0;
#   the edge is a brick kerb with the tulip beds climbing the dyke behind it (east, south, west) and a timber quay on the canal (north, on the cell line y = 48);
#   COL_ shore stands on the outline and lids everything outside it; beyond the canal the mill, the barn and the fields to the horizon
# prefixes (PrototypeBuilder.SetupPrefixedObjects + the paint arenas' builders): COL_ collider only, DECO_ look only, WATER_ the canal's sheet (CarParty/Map Water),
#   BRK_<kind>_nn loose props a car knocks over (box collider, body), MK_ markers, PAINT_Layer the see-through paint layer (planar UVs over the square, 2 cm up);
#   name parts: _floor the meadow's sheet (its picture PaintTulip_Floor.png in the paint layer's UVs), _glow_ emissive, _spinY_ turning about the model's y (the mill's sails),
#   _terrain no shadow, clouds no shadow
# also writes Assets/_Game/Art/Arenas/PaintTulip_Floor.png and Assets/_Game/Resources/PaintMaps/PaintTulipMask.txt
#   (40 lines: '.' paint, '#' solid, 'b' paint but no bombs) from the outline and the obstacles' footprints
# usage: blender -b --factory-startup -t 4 --python ArtSource/Maps/_build/PaintTulip.py
import sys, os, math, random, json, zlib, struct
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy, bmesh
from mathutils import Vector, Matrix
from mathutils.geometry import delaunay_2d_cdt
import arena_lib as L
from arena_lib import MB, mk

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "PaintTulip.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "PaintTulip.blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "PaintTulip_report.json")
OUT_MASK = os.path.join(BASE, "Assets", "_Game", "Resources", "PaintMaps", "PaintTulipMask.txt")
OUT_FLOOR = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "PaintTulip_Floor.png")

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
N_ = "PaintTulip"

H = 60.0          # half the play square
CELLS, CELL = 40, 3.0
SPAWN_R = 37.2    # PaintMode.SpawnPose: half * 0.62
SUN_EL, SUN_AZ = math.radians(47.0), math.radians(38.0)  # the light travels toward +x +y and down (Unity: a sun at euler 47, 218, 0)
FLAT = 0.2        # the polder's level outside the dyke
WATER_Z, BED_Z = -0.05, -1.0
QUAY_Y = 48.0     # the field's north edge: a cell line, so no paintable cell reaches over the water
CANAL_Y0, CANAL_Y1 = 48.5, 57.5
BRANCH_X0, BRANCH_X1 = 7.0, 13.0
QUAY_TOP = 0.28
KERB_TOP, KERB_W = 0.5, 0.45
CORE = 112.0      # the modelled land's square; the fields' patchwork takes over outside it
HC = 4.6          # the dyke's crown

GRASS = ["6FAE59", "78B35E", "6EAD4D", "5E9B4F", "6B9E5C", "5C9E4D"]
GRASS_DK = ["4F8F45", "579940", "4A8442", "3F7A3A"]
LEAF = ["3F7A3A", "4A8442", "38853D", "4F8F45"]
SOIL = ["5F3E22", "6B4A2E", "5E4A38", "6E5640", "735233"]
ROAD = ["E6D3A8", "E2CFA3", "D9C79E"]
BRICK = ["9C4F32", "8F4230", "AD5233", "A6402F", "B5553C"]
BRICK_DK = "7A3E30"
STONE = ["B9B8B0", "D0CFC8", "B8B8B2"]
WOOD = ["B07A45", "C48D55", "A65C2A"]
WOOD_DK, WOOD_XDK, WOOD_MD = "4B3524", "382B20", "6B4A2E"
WHITE = ["EDEDEB", "F2F2ED", "EFEFEA"]
CREAM = ["F4ECD8", "F0ECE0", "EAE6DC"]
THATCH = ["6E5640", "5E4A38", "5A4332", "7A5A3C"]
CAP = ["3D3A37", "45423D", "2E2C2A"]
BARN = ["A82A22", "9E402E", "A6402F"]
BARN_DK = "7A2024"
TILE = ["C46A45", "C66A3D", "B5553C", "AD5233"]
SLATE = ["4A4F57", "5A5F66", "3A3D44"]
DITCH = ["4F7FB0", "5F8FAE"]
BED = ["35402F", "2F3A27"]
IRON = "2B2D33"
GLASS = ["A9C9E8", "8FB4D9", "BFEAFA"]
WARM, WARM2 = "FFE9A8", "FFE27A"
POPLAR = ["4E7343", "557A48", "4F7A44", "3B5A35", "4F8F45"]
POPLAR_FAR = ["4E7343", "557A48", "3F4D33", "4C5A3A", "4E5E48"]
WILLOW = ["8FC35A", "6EAD4D", "78B35E", "5E9B4F"]
TRUNK = ["5E3419", "6A3A1C", "4B3524"]
HAY = ["E8C547", "D9AD33", "D9A441", "F3E3A0"]
STEEL = ["B6BDC4", "9A9EA2", "C9CDD2"]
TERRA = ["C46A45", "B5553C", "C66A3D"]
CLOUD = ["F2F2ED", "EDEDEB", "EFEFEA", "E6E6EA"]
CLOUD_SH = ["D9D9D3", "C9CDD2"]
# tulips: main, second, light
TULIPS = {
    "red": ("D62828", "E61A1A", "E63C32"),
    "orange": ("FF8A1F", "F2801A", "FF591A"),
    "yellow": ("FFD933", "F5CC1A", "FFE27A"),
    "pink": ("FF73B3", "F2268C", "F0B8C0"),
    "magenta": ("F2268C", "FF73B3", "F2268C"),
    "purple": ("7A3CFF", "7A4FC9", "B859FF"),
    "lilac": ("CDB7E6", "9A7FD6", "E0C2FF"),
    "white": ("F2F2ED", "EDEDEB", "F4ECD8"),
    "wine": ("A82A22", "7A2024", "D9453A"),
    "cream": ("FFE9A8", "F3E3A0", "FFE27A"),
}
SEQ = ["red", "yellow", "pink", "white", "purple", "orange", "magenta", "cream", "lilac", "wine"]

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

def lathe(mb, prof, n, cols, cx=0.0, cy=0.0, cap0=None, cap1=None, a0=None, sx=1.0, sy=1.0):
    """Surface of revolution about the vertical through (cx, cy): prof is [(r, z)] bottom to top, cols one per band; sx, sy stretch it."""
    a0 = PI / n if a0 is None else a0
    rings = [[(cx + sx * r * math.cos(a0 + 2 * PI * i / n), cy + sy * r * math.sin(a0 + 2 * PI * i / n), z) for i in range(n)] for r, z in prof]
    for k in range(len(rings) - 1):
        col = cols[k % len(cols)]
        zc = (prof[k][1] + prof[k + 1][1]) / 2
        for i in range(n):
            j = (i + 1) % n
            q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
            m = ((q[0][0] + q[1][0] + q[2][0] + q[3][0]) / 4 - cx, (q[0][1] + q[1][1] + q[2][1] + q[3][1]) / 4 - cy)
            dz = prof[k + 1][1] - prof[k][1]
            dr = prof[k + 1][0] - prof[k][0]
            l = math.hypot(m[0], m[1]) or 1.0
            mb.face(q, col, hint=(m[0] / l * dz, m[1] / l * dz, -dr))
    if cap0:
        mb.face(rings[0], cap0, hint=DOWN)
    if cap1:
        mb.face(rings[-1], cap1, hint=UP)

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

def ball(mb, c, r, cols, n=8, m=5, squash=1.0, sx=1.0, sy=1.0):
    """A low-poly sphere about c."""
    prof = [(max(r * math.sin(PI * k / m), r * 0.02), c[2] - r * squash * math.cos(PI * k / m)) for k in range(m + 1)]
    lathe(mb, prof, n, cols, cx=c[0], cy=c[1], cap0=cols[0], cap1=cols[(m - 1) % len(cols)], sx=sx, sy=sy)

def gable_roof(x, w, d, z0, rise, over, col_a, col_b, edge=None, th=0.14):
    """A pitched roof over a w x d plan (ridge along y), in an X's space: two slabs with an edge."""
    hw, hd = w / 2 + over, d / 2 + over
    for s, col in ((1, col_a), (-1, col_b)):
        ze = z0 - rise * over / (w / 2)
        x.face([(s * hw, -hd, ze), (s * hw, hd, ze), (0, hd, z0 + rise), (0, -hd, z0 + rise)], col, hint=(s, 0, 1))
        x.face([(s * hw, -hd, ze - th), (s * hw, hd, ze - th), (0, hd, z0 + rise - th), (0, -hd, z0 + rise - th)], edge or col, hint=(-s, 0, -1))
        x.face([(s * hw, -hd, ze), (s * hw, hd, ze), (s * hw, hd, ze - th), (s * hw, -hd, ze - th)], edge or col, hint=(s, 0, 0))
        for e in (-1, 1):
            x.face([(s * hw, e * hd, ze), (0, e * hd, z0 + rise), (0, e * hd, z0 + rise - th), (s * hw, e * hd, ze - th)], edge or col, hint=(0, e, 0))

def h2(i, j, seed=0):
    n = (i * 374761393 + j * 668265263 + seed * 982451653) & 0xffffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff
    return ((n ^ (n >> 16)) & 0xffff) / 65535.0

def pick(cols, i, j=0, seed=0):
    return cols[int(h2(i, j, seed) * (len(cols) - 1e-6))]

def sstep(a, b, v):
    t = max(0.0, min(1.0, (v - a) / (b - a)))
    return t * t * (3 - 2 * t)

def blob_fn(rnd, lobes=5, rough=0.22):
    ks = [(k, rnd.uniform(0, 2 * PI), rnd.uniform(0.3, 1.0) * rough / (1 + 0.5 * i)) for i, k in enumerate(rnd.sample(range(2, 9), lobes))]
    def f(a):
        return 1.0 + sum(amp * math.cos(k * a + ph) for k, ph, amp in ks)
    return f

def clip3(poly, axis, val, keep_greater):
    """Sutherland-Hodgman against one axis line, carrying z."""
    out = []
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        ina = (a[axis] >= val - 1e-9) if keep_greater else (a[axis] <= val + 1e-9)
        inb = (b[axis] >= val - 1e-9) if keep_greater else (b[axis] <= val + 1e-9)
        if ina:
            out.append(a)
        if ina != inb:
            d = b[axis] - a[axis]
            if abs(d) > 1e-12:
                t = (val - a[axis]) / d
                out.append(tuple(a[k] + t * (b[k] - a[k]) for k in range(3)))
    res = []
    for p in out:
        if not res or max(abs(p[k] - res[-1][k]) for k in range(3)) > 1e-6:
            res.append(p)
    if len(res) > 1 and max(abs(res[0][k] - res[-1][k]) for k in range(3)) <= 1e-6:
        res.pop()
    return res

# ---------------------------------------------------------------- the field's outline: a soft-cornered oval, cut straight by the quay, two beds reaching into it

OUT_A, OUT_B, OUT_P = 55.0, 55.0, 2.8
HEADS = [
    # bearing (degrees from +x toward +y), how far into the field, half width in degrees
    (207.0, 6.5, 6.0),
    (338.0, 5.0, 6.0),
]
SHORE_N = 240
SHORE_MAX = 57.4            # no outline beyond this in x or y: the kerb stays inside the paint square
PATHS = [8.0, 47.0, 134.0, 168.0, 190.0, 228.0, 262.0, 296.0, 322.0]     # grass paths up through the beds, bearings

def _raw_r(t):
    c, s = abs(math.cos(t)), abs(math.sin(t))
    r = (c ** OUT_P / OUT_A ** OUT_P + s ** OUT_P / OUT_B ** OUT_P) ** (-1.0 / OUT_P)
    r *= 1.0 + 0.018 * math.sin(3 * t + 0.6) + 0.012 * math.sin(5 * t + 2.3) + 0.008 * math.sin(8 * t + 1.0)
    for at, depth, wide in HEADS:
        dt = (t - math.radians(at) + PI) % (2 * PI) - PI
        r -= depth * math.exp(-(dt / math.radians(wide)) ** 2)
    if math.sin(t) > 1e-6:
        r = min(r, QUAY_Y / math.sin(t))
    return min(r, SHORE_MAX / max(c, s))

TH = [2 * PI * i / SHORE_N for i in range(SHORE_N)]
UNIT = [(math.cos(t), math.sin(t)) for t in TH]
SR = [_raw_r(t) for t in TH]
SHORE = [(SR[i] * UNIT[i][0], SR[i] * UNIT[i][1]) for i in range(SHORE_N)]
_SA = np.array(SHORE)
_SD = np.roll(_SA, -1, axis=0) - _SA
_SL2 = (_SD ** 2).sum(axis=1)
ON_QUAY = [SHORE[i][1] > QUAY_Y - 1e-6 for i in range(SHORE_N)]
QUAY_X0, QUAY_X1 = min(SHORE[i][0] for i in range(SHORE_N) if ON_QUAY[i]), max(SHORE[i][0] for i in range(SHORE_N) if ON_QUAY[i])
PATH_I = [int(round(a / 360.0 * SHORE_N)) for a in PATHS]       # a path takes the two steps from its index
ON_PATH = [any((i - p) % SHORE_N < 2 for p in PATH_I) for i in range(SHORE_N)]

def shore_r(t):
    """The outline's distance from the middle on a bearing: the polygon's own."""
    u = (t % (2 * PI)) / (2 * PI) * SHORE_N
    i = int(u) % SHORE_N
    a, b = SHORE[i], SHORE[(i + 1) % SHORE_N]
    dx, dy = math.cos(t), math.sin(t)
    ex, ey = b[0] - a[0], b[1] - a[1]
    den = dx * ey - dy * ex
    return (a[0] * ey - a[1] * ex) / den if abs(den) > 1e-12 else math.hypot(*a)

def shore_at(deg, out=0.0):
    t = math.radians(deg)
    r = shore_r(t) + out
    return r * math.cos(t), r * math.sin(t)

def ring_pt(i, d):
    i %= SHORE_N
    return (SR[i] + d) * UNIT[i][0], (SR[i] + d) * UNIT[i][1]

def rd(x, y):
    """How far outside the outline, along the bearing (negative on the field)."""
    return math.hypot(x, y) - shore_r(math.atan2(y, x))

def field_sd(x, y):
    """Distance to the outline: negative on the field."""
    px, py = x - _SA[:, 0], y - _SA[:, 1]
    t = np.clip((px * _SD[:, 0] + py * _SD[:, 1]) / _SL2, 0.0, 1.0)
    d = math.sqrt(float(np.min((px - _SD[:, 0] * t) ** 2 + (py - _SD[:, 1] * t) ** 2)))
    return -d if math.hypot(x, y) < shore_r(math.atan2(y, x)) else d

HOUSE = (98.0, -8.0)        # the farmhouse's mound on the east dyke
MILL = (-16.0, 78.0)
MILL_S = 1.3          # the mill is drawn at 1 and scaled about its foot
BARN_AT = (42.5, 82.0, -8.0)
BARN_S = 1.25

def dyke(d):
    if d < 27.6:
        return 0.42 + (HC - 0.42) * sstep(0.25, 27.6, d)
    if d < 37.5:
        return HC
    return FLAT + (HC - FLAT) * (1.0 - sstep(37.5, 50.0, d))

def height(x, y):
    """The land outside the outline and south of the canal: the dyke round the field, fading to the polder's level at the water."""
    d = rd(x, y)
    z = FLAT + (dyke(d) - FLAT) * sstep(47.5, 24.0, y)
    z = max(z, FLAT + (HC + 0.1 - FLAT) * (1.0 - sstep(8.0, 14.0, math.hypot(x - HOUSE[0], y - HOUSE[1]))))
    return z

# obstacles standing on the play floor: each is a collider prism and a footprint for the mask, the same outline
FOOT = []
COLB = None
LOOSE = []      # the loose props' footprints: (name, poly, height)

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

def poly_dist(x, y, poly):
    if in_poly(x, y, poly):
        return 0.0
    return min(seg_dist(x, y, poly[i], poly[(i + 1) % len(poly)]) for i in range(len(poly)))

def foot_dist(x, y):
    """Distance from a point on the field to its edge or the nearest standing obstacle (0 outside the field or inside one)."""
    d = field_sd(x, y)
    if d >= 0.0:
        return 0.0
    best = -d
    for poly in FOOT:
        best = min(best, poly_dist(x, y, poly))
        if best == 0.0:
            return 0.0
    return best

def obstacle(poly, height_=3.0):
    poly = ccw([tuple(p[:2]) for p in poly])
    prism(COLB, poly, -0.4, height_, GRASS[0], top=GRASS[0])
    FOOT.append(poly)
    return poly

# ---------------------------------------------------------------- what stands on the field (Blender metres about its middle)

ROUNDEL_R = 4.6
ISLES = [
    # x, y, half length, half width, turn, what stands in it
    (17.0, 17.0, 5.0, 3.1, 32.0, "willow"),
    (-16.5, -20.0, 4.4, 3.2, -24.0, "sign"),
]
STALL = (-20.5, 14.0, 24.0)
WAGON = (21.0, -15.5, -28.0)
# kind, x, y, turn, colour
LOOSE_AT = [
    ("pot", 7.2, 0.0, 0, "yellow"), ("pot", -7.2, 0.0, 0, "red"), ("pot", 0.0, 7.2, 0, "pink"), ("pot", 0.0, -7.2, 0, "purple"),
    ("crate", -15.6, 11.6, 14, "red"), ("crate", -16.2, 17.6, -30, "yellow"), ("crate", -24.6, 9.2, 50, "pink"), ("pot", -25.2, 18.4, 0, "orange"),
    ("churn", -17.4, 8.6, 0, ""), ("churn", -18.4, 8.0, 0, ""), ("cart", -12.5, 20.5, -62, "white"),
    ("bale", 16.4, -12.4, 20, ""), ("bale", 17.2, -19.6, -35, ""), ("bale", 23.6, -19.6, 70, ""), ("barrow", 25.6, -10.6, 115, "orange"),
    ("churn", 15.6, -16.2, 0, ""), ("crate", 22.4, -22.6, 8, "purple"),
    ("cart", 9.6, 13.8, 28, "pink"), ("fence", 23.5, 13.2, 80, ""), ("fence", 11.4, 22.4, 32, ""), ("crate", 21.6, 10.6, -18, "white"),
    ("cart", -9.6, -16.4, 150, "yellow"), ("bike", -22.4, -13.6, 70, "red"), ("fence", -10.2, -25.2, -24, ""), ("pot", -21.5, -23.0, 0, "white"),
    ("crate", -10.9, -22.3, 40, "orange"),
    ("cart", -13.5, 44.6, 4, "red"), ("crate", 19.5, 45.4, 0, "yellow"), ("crate", 21.0, 45.2, 12, "pink"), ("bike", 29.6, 44.6, 86, "wine"),
    ("churn", -24.5, 45.6, 0, ""), ("churn", -25.4, 45.2, 0, ""), ("bale", -39.0, -33.5, 40, ""), ("bale", -37.2, -35.4, 44, ""),
    ("fence", 47.5, 7.5, 92, ""), ("fence", 47.2, 11.0, 84, ""), ("pot", 46.0, -9.0, 0, "magenta"), ("barrow", -47.0, 4.0, -80, "pink"),
    ("crate", -46.4, -1.6, 22, "lilac"), ("fence", -30.5, 36.5, -40, ""), ("pot", 33.0, -36.0, 0, "yellow"), ("bike", 3.0, -47.5, 10, "white"),
    ("bale", 36.0, 33.0, -50, ""), ("crate", -4.5, -46.5, -12, "red"), ("churn", 44.0, -22.0, 0, ""), ("fence", -2.0, 44.9, 0, ""),
]

# ---------------------------------------------------------------- the beds' plan: rows of tulips ringing the field, in bands of a colour, each stretch between two paths its own

ROW_D = [0.95 + 1.42 * k for k in range(19)]
ROW_W = 1.0

def plan_beds():
    rnd = random.Random(2026)
    ps = sorted(PATH_I)
    out = []
    for k, p in enumerate(ps):
        i0, i1 = p + 2, ps[(k + 1) % len(ps)] + (SHORE_N if k == len(ps) - 1 else 0)
        order = SEQ[:]
        rnd.shuffle(order)
        if out and order[0] == out[-1][2][0]:
            order.append(order.pop(0))
        cols = []
        b = 0
        while len(cols) < len(ROW_D):
            cols += [order[b % len(order)]] * rnd.choice((2, 2, 3, 3, 4))
            b += 1
        out.append((i0, i1, cols[:len(ROW_D)]))
    return out

BEDS = plan_beds()

def bed_colour_at(i, row=0):
    for i0, i1, cols in BEDS:
        if i0 <= i <= i1 or i0 <= i + SHORE_N <= i1:
            return cols[row]
    return None

# ---------------------------------------------------------------- the meadow: one painted picture on a plain sheet, nothing overlaid, so nothing z-fights
# under the paint layer. It is the canvas: mown grass, packed earth where wheels have worn it, the quay's clinker; nothing as light as a player's white paint.

FLOOR_N = 2048
FPX = 2 * H / FLOOR_N

def nhash(i, j, seed):
    n = (i * 374761393 + j * 668265263 + seed * 982451653) & 0xffffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff
    return ((n ^ (n >> 16)) & 0xffff).astype(np.float32) / 65535.0

def nnoise(x, y, seed=0):
    xf, yf = np.floor(x), np.floor(y)
    fx, fy = x - xf, y - yf
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    xi, yi = xf.astype(np.int64), yf.astype(np.int64)
    a, b, c, d = nhash(xi, yi, seed), nhash(xi + 1, yi, seed), nhash(xi, yi + 1, seed), nhash(xi + 1, yi + 1, seed)
    return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy

def nstep(a, b, v):
    t = np.clip((v - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)

def hexrgb(hexstr):
    return np.array([int(hexstr[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], np.float32)

def paint_floor():
    """The picture: a row a line of y from -H (the picture's top, v = 1), a column a line of x from +H (u = 0): the paint layer's UVs."""
    rnd = random.Random(77)
    c = (np.arange(FLOOR_N, dtype=np.float32) + 0.5) * FPX
    X, Y = np.meshgrid(H - c, -H + c)
    theta = np.arctan2(Y, X) % (2 * PI)
    edge = np.hypot(X, Y) - np.interp(theta, TH + [2 * PI], SR + [SR[0]]).astype(np.float32)      # how far outside the outline
    v3 = lambda r, g, b: np.array([r, g, b], np.float32)
    lay = lambda col, a: img.__iadd__((col - img) * a[..., None])

    # mown grass: the mower's stripes, drier and lusher patches, a grain
    a = math.radians(17.0)
    stripe = nstep(-0.35, 0.35, np.sin((X * math.cos(a) + Y * math.sin(a)) * PI / 4.5))
    img = v3(0.46, 0.63, 0.31) + (v3(0.52, 0.68, 0.35) - v3(0.46, 0.63, 0.31)) * stripe[..., None]
    lay(v3(0.62, 0.69, 0.37), nstep(0.55, 0.85, nnoise(X / 13.0, Y / 13.0, 3)) * 0.4)
    lay(v3(0.36, 0.56, 0.27), nstep(0.6, 0.9, nnoise(X / 9.0 + 30.0, Y / 9.0, 4)) * 0.35)
    lay(v3(0.36, 0.55, 0.26), nstep(-2.2, -0.2, edge) * 0.55)                      # lusher along the kerb, where the mower does not reach

    # packed earth: the lap the wheels have worn inside the kerb, tracks from the middle, the ground round whatever stands on the field
    wob = 2.6 * (nnoise(X / 7.0, Y / 7.0, 7) - 0.5)
    lap = 1.0 - nstep(1.5, 2.9, np.abs(edge + 6.2 + wob))
    earth = lap * (0.7 + 0.3 * nnoise(X / 3.0, Y / 3.0, 8))
    r = np.hypot(X, Y)
    for deg in (90.0, 8.0, 190.0, 296.0):
        t = math.radians(deg)
        along, across = X * math.cos(t) + Y * math.sin(t), -X * math.sin(t) + Y * math.cos(t)
        across = across + 1.6 * (nnoise(along / 9.0, r / 9.0, int(deg)) - 0.5)
        earth = np.maximum(earth, (1.0 - nstep(1.0, 2.1, np.abs(across))) * (along > 0) * nstep(-3.0, -7.0, edge) * 0.92)
    earth = np.maximum(earth, 1.0 - nstep(ROUNDEL_R + 2.2, ROUNDEL_R + 3.6, r + 0.9 * (nnoise(X / 2.5, Y / 2.5, 9) - 0.5)))
    def near_rect(cx, cy, w, d, turn, reach):
        ca, sa = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        u, v = (X - cx) * ca + (Y - cy) * sa, -(X - cx) * sa + (Y - cy) * ca
        dist = np.hypot(np.maximum(np.abs(u) - w / 2, 0.0), np.maximum(np.abs(v) - d / 2, 0.0))
        return 1.0 - nstep(reach * 0.5, reach, dist + 0.8 * (nnoise(X / 2.2, Y / 2.2, 10) - 0.5))
    for ix, iy, la, lb, turn, _ in ISLES:
        ca, sa = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        u, v = (X - ix) * ca + (Y - iy) * sa, -(X - ix) * sa + (Y - iy) * ca
        k = np.hypot(u / (la + 2.4), v / (lb + 2.4)) + 0.12 * (nnoise(X / 2.4, Y / 2.4, 12) - 0.5)
        earth = np.maximum(earth, 1.0 - nstep(0.82, 1.02, k))
    earth = np.maximum(earth, near_rect(STALL[0], STALL[1], 5.0, 3.0, STALL[2], 3.2))
    earth = np.maximum(earth, near_rect(WAGON[0], WAGON[1], 5.6, 2.4, WAGON[2], 2.6))
    earth = np.clip(earth, 0.0, 1.0) * (edge < 0)
    tone = nnoise(X / 2.1, Y / 2.1, 14)
    dirt = v3(0.70, 0.60, 0.44) + (v3(0.62, 0.52, 0.38) - v3(0.70, 0.60, 0.44)) * tone[..., None]
    img += (dirt - img) * (earth * 0.94)[..., None]
    for off in (-0.8, 0.8):                                                        # the lap's ruts
        rut = (1.0 - nstep(0.1, 0.3, np.abs(edge + 6.2 + wob + off))) * lap
        lay(v3(0.52, 0.43, 0.31), rut * 0.5)
    lay(v3(0.78, 0.70, 0.55), (nnoise(X / 0.14, Y / 0.14, 15) > 0.86) * earth * 0.45)   # grit
    del lap, wob, tone, dirt, r

    # the quayside: clinker laid in running bond, moss creeping in from the grass
    bw, bh = 0.64, 0.32
    row = np.floor(Y / bh)
    col = np.floor((X + 0.5 * bw * (row % 2)) / bw)
    k = nhash(row.astype(np.int64), col.astype(np.int64), 21)
    brick = v3(0.60, 0.42, 0.34) + (v3(0.50, 0.37, 0.32) - v3(0.60, 0.42, 0.34)) * k[..., None]
    brick += (v3(0.66, 0.50, 0.40) - brick) * (k > 0.8)[..., None]
    fy, fx = Y / bh - row, (X + 0.5 * bw * (row % 2)) / bw - col
    joint = np.maximum(fy > 0.82, fx > 0.91)
    brick *= (1.0 - 0.2 * joint)[..., None]
    pave = nstep(44.4, 45.2, Y + 0.5 * (nnoise(X / 2.0, Y / 2.0, 22) - 0.5)) * (edge < 0.6)
    img += (brick - img) * pave[..., None]
    lay(v3(0.42, 0.56, 0.30), pave * nstep(0.72, 0.9, nnoise(X / 1.6, Y / 1.6, 23)) * 0.5)
    del row, col, k, brick, fy, fx, joint

    img *= (1.0 + 0.07 * (nnoise(X / 0.33, Y / 0.33, 5) - 0.5) + 0.05 * (nnoise(X / 1.4, Y / 1.4, 6) - 0.5))[..., None]

    # daisies and clover in the grass, petals blown off the beds along the kerb
    def dot(x, y, rr, colour, alpha=0.9):
        i0, i1 = int((H - x - rr) / FPX) - 1, int((H - x + rr) / FPX) + 2
        j0, j1 = int((y - rr + H) / FPX) - 1, int((y + rr + H) / FPX) + 2
        if i0 < 0 or j0 < 0 or i1 > FLOOR_N or j1 > FLOOR_N:
            return
        dd = np.hypot(X[j0:j1, i0:i1] - x, Y[j0:j1, i0:i1] - y) - rr
        cov = np.clip(0.5 - dd / (FPX * 1.2), 0.0, 1.0) * alpha
        img[j0:j1, i0:i1] += (colour - img[j0:j1, i0:i1]) * cov[..., None]
    for _ in range(90):
        cx, cy = rnd.uniform(-54, 54), rnd.uniform(-54, 46)
        tint = rnd.choice((v3(0.86, 0.85, 0.74), v3(0.86, 0.85, 0.74), v3(0.88, 0.80, 0.42), v3(0.80, 0.70, 0.82)))
        for _ in range(rnd.randint(14, 34)):
            aa, dd = rnd.uniform(0, 2 * PI), abs(rnd.gauss(0, 1.5))
            dot(cx + dd * math.cos(aa), cy + dd * math.sin(aa), rnd.choice((0.06, 0.07, 0.09)), tint, 0.8)
    for i in range(SHORE_N):
        fam = bed_colour_at(i)
        if fam is None or ON_QUAY[i]:
            continue
        for _ in range(11):
            f, inn = rnd.random(), abs(rnd.gauss(0.0, 1.3)) + 0.15
            x0, y0 = ring_pt(i, -inn)
            x1, y1 = ring_pt(i + 1, -inn)
            dot(x0 + (x1 - x0) * f, y0 + (y1 - y0) * f, rnd.choice((0.06, 0.08, 0.1)), hexrgb(rnd.choice(TULIPS[fam])) * 0.92, 0.85)
    return np.minimum(img, 0.84)

def write_png(path, img):
    a = (np.clip(img, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8)
    n = a.shape[0]
    rows = a.reshape(n, -1).astype(np.int16)
    rows[1:] -= a.reshape(n, -1)[:-1]                                           # the "up" filter: a row as its difference from the one above
    raw = np.concatenate([np.full((n, 1), 2, np.uint8), (rows & 255).astype(np.uint8)], axis=1).tobytes()
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xffffffff)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", a.shape[1], n, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b""))

def planar_sheet(name, z, pts, material, root, y_top=H):
    """A flat sheet with the paint layer's UVs: (0, 0) at Unity (-60, -60) = Blender (+60, +60), (1, 1) at Unity (+60, +60). pts: an outline (a fan from the middle) or None (the whole square)."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    if pts is None:
        n = 8
        vs = [[bm.verts.new((-H + 2 * H * i / n, -H + (y_top + H) * j / n, z)) for i in range(n + 1)] for j in range(n + 1)]
        for j in range(n):
            for i in range(n):
                bm.faces.new((vs[j][i], vs[j][i + 1], vs[j + 1][i + 1], vs[j + 1][i]))
    else:
        mid = bm.verts.new((0.0, 0.0, z))
        ring = [bm.verts.new((x, y, z)) for x, y in pts]
        for i in range(len(ring)):
            bm.faces.new((mid, ring[i], ring[(i + 1) % len(ring)]))
    for f in bm.faces:
        for l in f.loops:
            l[uvl].uv = ((H - l.vert.co.x) / (2 * H), (H - l.vert.co.y) / (2 * H))
    bm.normal_update()
    assert all(f.normal.z > 0.99 for f in bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = root
    return ob

def build_floor(root):
    """The meadow's sheet at z = 0 out to under the kerb, with the paint layer's UVs, and its picture beside the model (the scene's builder gives the sheet its material)."""
    write_png(OUT_FLOOR, paint_floor())
    m = bpy.data.materials.new("M_PaintTulipFloor")
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    tex = m.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(OUT_FLOOR)
    tex.extension = "EXTEND"
    m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.9
    return planar_sheet("DECO_%s_floor" % N_, 0.0, [ring_pt(i, 0.3) for i in range(SHORE_N)], m, root)

def build_paint_layer(root):
    """The paint layer over the play square, 2 cm up: the square's full width, and north only as far as the quay's timber (the canal beyond lies lower than the layer,
    and no cell there is paintable); its UVs are the whole square's all the same."""
    return planar_sheet("PAINT_Layer_%s" % N_, 0.02, None, L.get_material(), root, y_top=QUAY_Y + 0.2)

def build_colliders(root):
    """The slab the cars drive on, and the edge: a wall standing on the outline and a lid over everything outside it (kerb, beds and quay are look only)."""
    mb = MB()
    box(mb, -H - 6, H + 6, -H - 6, H + 6, -3.0, 0.0, GRASS[0])
    floor = mb.build("COL_%s_floor" % N_, parent=root)
    mb = MB()
    top, E = 16.0, H + 6.0
    for i in range(SHORE_N):
        a, b = SHORE[i], SHORE[(i + 1) % SHORE_N]
        mb.face([(a[0], a[1], -1.0), (b[0], b[1], -1.0), (b[0], b[1], top), (a[0], a[1], top)], GRASS[0], away=((a[0] + b[0]) * 0.55, (a[1] + b[1]) * 0.55, 5.0))
    pts = [(-E, -E), (E, -E), (E, E), (-E, E)] + SHORE
    out_v, _, out_f, _, _, orig = delaunay_2d_cdt([Vector(q) for q in pts], [], [[0, 1, 2, 3], list(range(4, 4 + SHORE_N))], 1, 1e-4)
    for f, o in zip(out_f, orig):
        if 0 in o and 1 not in o:
            mb.face([(out_v[i].x, out_v[i].y, top) for i in f], GRASS[0], hint=UP)
    for a, b in (((-E, -E), (E, -E)), ((E, -E), (E, E)), ((E, E), (-E, E)), ((-E, E), (-E, -E))):
        mb.face([(a[0], a[1], -1.0), (b[0], b[1], -1.0), (b[0], b[1], top), (a[0], a[1], top)], GRASS[0], away=(0.0, 0.0, 5.0))
    shore = mb.build("COL_%s_shore" % N_, parent=root)
    return [floor, shore]

# ---------------------------------------------------------------- the land round the field: rings out from the outline (kerb, beds' soil, the dyke's crown and its road, the far slope)

D_RINGS = [0.25, 1.7, 3.1, 4.5, 6.0, 8.0, 10.0, 12.5, 15.0, 17.5, 20.0, 22.5, 25.0, 27.6, 29.6, 34.6, 37.5, 40.5, 44.0, 47.0, 50.0, 62.0, 130.0]
ROAD_D = (29.6, 34.6)

def build_terrain(root):
    mb = MB()
    P = [[ring_pt(i, d) + (height(*ring_pt(i, d)),) for i in range(SHORE_N)] for d in D_RINGS]
    n = 0
    for j in range(len(D_RINGS) - 1):
        dm = (D_RINGS[j] + D_RINGS[j + 1]) / 2
        for i in range(SHORE_N):
            k = (i + 1) % SHORE_N
            q = [P[j][i], P[j][k], P[j + 1][k], P[j + 1][i]]
            for axis, val, keep in ((1, CANAL_Y0, False), (1, -CORE, True), (0, -CORE, True), (0, CORE, False)):
                q = clip3(q, axis, val, keep)
                if len(q) < 3:
                    break
            if len(q) < 3:
                continue
            if dm < 27.6:
                col = pick(GRASS, i, j, 5) if ON_PATH[i] else pick(SOIL, i, j, 6)
            elif ROAD_D[0] < dm < ROAD_D[1]:
                col = pick(ROAD, i // 2, j, 7)
            elif dm < 37.5:
                col = pick(GRASS[:3], i // 2, j, 8)
            else:
                col = pick(GRASS[2:], i // 3, j, 9)
            if len(q) == 4:
                tris = ((q[0], q[1], q[2]), (q[0], q[2], q[3])) if (i + j) % 2 == 0 else ((q[0], q[1], q[3]), (q[1], q[2], q[3]))
            else:
                tris = [(q[0], q[a], q[a + 1]) for a in range(1, len(q) - 1)]
            for t in tris:
                if mb.face(t, col, hint=UP):
                    n += 1
    return mb.build("DECO_%s_terrain" % N_, parent=root), n

def build_kerb(root):
    """The brick kerb the beds stand behind: straight up off the meadow, so the paint layer 2 cm over the floor shows nowhere on the land."""
    mb = MB()
    for i in range(SHORE_N):
        k = (i + 1) % SHORE_N
        if ON_QUAY[i] and ON_QUAY[k]:
            continue
        a, b, ao, bo = ring_pt(i, 0.0), ring_pt(k, 0.0), ring_pt(i, KERB_W), ring_pt(k, KERB_W)
        inn = (-(a[0] + b[0]), -(a[1] + b[1]), 0)
        col = pick(BRICK, i, 0, 31)
        mb.face([(a[0], a[1], -0.06), (b[0], b[1], -0.06), (b[0], b[1], KERB_TOP - 0.08), (a[0], a[1], KERB_TOP - 0.08)], col, hint=inn)
        mb.face([(a[0], a[1], KERB_TOP - 0.08), (b[0], b[1], KERB_TOP - 0.08), (b[0], b[1], KERB_TOP), (a[0], a[1], KERB_TOP)], STONE[i % 2], hint=inn)
        mb.face([(a[0], a[1], KERB_TOP), (b[0], b[1], KERB_TOP), (bo[0], bo[1], KERB_TOP), (ao[0], ao[1], KERB_TOP)], STONE[i % 2], hint=UP)
        mb.face([(ao[0], ao[1], 0.0), (bo[0], bo[1], 0.0), (bo[0], bo[1], KERB_TOP), (ao[0], ao[1], KERB_TOP)], col, hint=(-inn[0], -inn[1], 0))
    # a stone post where the kerb meets the quay, and at each path's mouth
    at = [(QUAY_X0 - 0.15, QUAY_Y + 0.25), (QUAY_X1 + 0.15, QUAY_Y + 0.25)] + [ring_pt(p + s, 0.24) for p in PATH_I for s in (0, 2)]
    for x, y in at:
        box(mb, x - 0.3, x + 0.3, y - 0.3, y + 0.3, -0.06, 0.95, STONE[2], skip=("-z",))
        lathe(mb, [(0.38, 0.95), (0.38, 1.03), (0.05, 1.32)], 4, [STONE[1], STONE[0]], cx=x, cy=y, a0=PI / 4)
    return mb.build("DECO_%s_kerb" % N_, parent=root)

def bloom(mb, x, y, z, s, fam, rnd):
    """A tulip's head: a three-sided cup on its point."""
    cols = TULIPS[fam]
    a0 = rnd.uniform(0, 2 * PI)
    r1, r2 = 0.09 * s, 0.065 * s
    lo = [(x + r1 * math.cos(a0 + 2 * PI * i / 3), y + r1 * math.sin(a0 + 2 * PI * i / 3), z + 0.14 * s) for i in range(3)]
    hi = [(x + r2 * math.cos(a0 + 2 * PI * i / 3), y + r2 * math.sin(a0 + 2 * PI * i / 3), z + 0.31 * s) for i in range(3)]
    c = (x, y, z + 0.16 * s)
    col = cols[0] if rnd.random() < 0.7 else cols[2]
    for i in range(3):
        j = (i + 1) % 3
        mb.face([(x, y, z), lo[i], lo[j]], cols[1], away=c)
        mb.face([lo[i], lo[j], hi[j], hi[i]], col if i else cols[1], away=c)
    mb.face(hi, cols[2], hint=UP)

def tulip(mb, x, y, z, hgt, fam, rnd, s=1.0):
    """A tulip standing by itself: stem, a leaf, the head."""
    lean, a = rnd.uniform(0.0, 0.12) * hgt, rnd.uniform(0, 2 * PI)
    tx, ty = x + lean * math.cos(a), y + lean * math.sin(a)
    beam(mb, (x, y, z), (tx, ty, z + hgt), 0.035 * s, LEAF[rnd.randrange(4)], caps=(False, False))
    b = a + rnd.uniform(1.5, 4.5)
    lx, ly = math.cos(b), math.sin(b)
    w = 0.07 * s
    mb.face([(x - ly * w, y + lx * w, z), (x + ly * w, y - lx * w, z), (x + lx * 0.2 * s, y + ly * 0.2 * s, z + hgt * 0.75)], LEAF[rnd.randrange(4)], hint=(-lx, -ly, 0.4))
    mb.face([(x - ly * w, y + lx * w, z), (x + ly * w, y - lx * w, z), (x + lx * 0.2 * s, y + ly * 0.2 * s, z + hgt * 0.75)], LEAF[rnd.randrange(4)], hint=(lx, ly, -0.4))
    bloom(mb, tx, ty, z + hgt - 0.04, s, fam, rnd)

def build_rows(root):
    """The beds: every row a ribbon, leaves below and the colour on top, climbing the dyke behind the kerb; heads standing out of the two rows nearest the cars."""
    near, far, heads = MB(), MB(), MB()
    rnd = random.Random(808)
    n_rows = n_heads = 0
    for i0, i1, fams in BEDS:
        for k, d in enumerate(ROW_D):
            cols = TULIPS[fams[k]]
            mb = near if k < 7 else far
            prev = None
            for i in range(i0, i1 + 1):
                ux, uy = UNIT[i % SHORE_N]
                R = SR[i % SHORE_N] + d
                ok = (R + ROW_W / 2 + 0.2) * uy < CANAL_Y0 - 1.0
                if not ok:
                    if prev:
                        mb.face(prev, LEAF[0], hint=(-uy, ux, 0))
                    prev = None
                    continue
                zc = height(R * ux, R * uy)
                zi, zo = height((R - 0.5) * ux, (R - 0.5) * uy), height((R + 0.5) * ux, (R + 0.5) * uy)
                top = zc + 0.47 + rnd.uniform(-0.05, 0.05)
                pr = [((R - 0.5) * ux, (R - 0.5) * uy, zi - 0.15), ((R - 0.5) * ux, (R - 0.5) * uy, zi + 0.25),
                      ((R - 0.34) * ux, (R - 0.34) * uy, top), ((R + 0.34) * ux, (R + 0.34) * uy, top + (zo - zi) * 0.5),
                      ((R + 0.5) * ux, (R + 0.5) * uy, zo + 0.25), ((R + 0.5) * ux, (R + 0.5) * uy, zo - 0.15)]
                if prev is None:
                    mb.face(pr, LEAF[0], hint=(uy, -ux, 0))
                else:
                    cm = sum((Vector(p) for p in prev + pr), Vector()) / 12 - Vector((0, 0, 0.3))
                    g = LEAF[rnd.randrange(4)]
                    t = rnd.random()
                    c = cols[0] if t < 0.6 else cols[1] if t < 0.85 else cols[2]
                    c2 = cols[0] if rnd.random() < 0.6 else cols[1]
                    mb.face([prev[0], pr[0], pr[1], prev[1]], g, away=cm)
                    mb.face([prev[4], pr[4], pr[5], prev[5]], g, away=cm)
                    if k < 7:
                        mb.face([prev[1], pr[1], pr[2], prev[2]], c2, away=cm)
                        mb.face([prev[2], pr[2], pr[3], prev[3]], c, away=cm)
                        mb.face([prev[3], pr[3], pr[4], prev[4]], c2, away=cm)
                    else:
                        mb.face([prev[1], pr[1], pr[3], prev[3]], c, away=cm)
                        mb.face([prev[3], pr[3], pr[4], prev[4]], c2, away=cm)
                    n_rows += 1
                    if k < 2:
                        # heads along this stretch, two lines on the first row and one on the second
                        a, b = Vector(prev[2]).lerp(Vector(prev[3]), 0.5), Vector(pr[2]).lerp(Vector(pr[3]), 0.5)
                        m = max(1, int((b - a).length / 0.44))
                        for s in range(m):
                            for off in ((-0.19, 0.19) if k == 0 else (0.0,)):
                                p = a.lerp(b, (s + rnd.uniform(0.2, 0.8)) / m)
                                jit = off + rnd.uniform(-0.07, 0.07)
                                bloom(heads, p.x + ux * jit, p.y + uy * jit, p.z - 0.05 + rnd.uniform(0.0, 0.12), rnd.uniform(1.0, 1.3), fams[k], rnd)
                                n_heads += 1
                prev = pr
            if prev:
                ux, uy = UNIT[i1 % SHORE_N]
                mb.face(prev, LEAF[0], hint=(-uy, ux, 0))
    return [near.build("DECO_%s_beds" % N_, parent=root), far.build("DECO_%s_beds_far" % N_, parent=root), heads.build("DECO_%s_tulips" % N_, parent=root)], n_rows, n_heads

# ---------------------------------------------------------------- the canal: its bed and banks, the quay along the field, the water's sheet

def build_canal(root):
    mb, quay, glow = MB(), MB(), MB()
    far = 840.0
    xs = sorted({-far, -420.0, -200.0, -CORE, BRANCH_X0, BRANCH_X1, CORE, 200.0, 420.0, far} | {float(v) for v in range(-108, 109, 6)})
    for a, b in zip(xs[:-1], xs[1:]):
        near = abs(a + b) / 2 < 110.0
        k = int(a // 6)
        mb.face([(a, CANAL_Y0, BED_Z), (b, CANAL_Y0, BED_Z), (b, CANAL_Y1, BED_Z), (a, CANAL_Y1, BED_Z)], BED[k % 2], hint=UP)
        mb.face([(a, CANAL_Y0, BED_Z), (b, CANAL_Y0, BED_Z), (b, CANAL_Y0, FLAT), (a, CANAL_Y0, FLAT)], (WOOD_DK if k % 2 else WOOD_MD) if near else GRASS_DK[2], hint=(0, 1, 0))
        if not (a >= BRANCH_X0 - 1e-6 and b <= BRANCH_X1 + 1e-6):
            mb.face([(a, CANAL_Y1, BED_Z), (b, CANAL_Y1, BED_Z), (b, CANAL_Y1, FLAT), (a, CANAL_Y1, FLAT)], (WOOD_MD if k % 2 else WOOD_DK) if near else GRASS_DK[2], hint=(0, -1, 0))
    ys = [CANAL_Y1, 75.0, 100.0, 140.0, 200.0, 320.0, 520.0, far]
    for a, b in zip(ys[:-1], ys[1:]):
        mb.face([(BRANCH_X0, a, BED_Z), (BRANCH_X1, a, BED_Z), (BRANCH_X1, b, BED_Z), (BRANCH_X0, b, BED_Z)], BED[0], hint=UP)
        mb.face([(BRANCH_X0, a, BED_Z), (BRANCH_X0, b, BED_Z), (BRANCH_X0, b, FLAT), (BRANCH_X0, a, FLAT)], WOOD_DK if a < 110 else GRASS_DK[2], hint=(1, 0, 0))
        mb.face([(BRANCH_X1, a, BED_Z), (BRANCH_X1, b, BED_Z), (BRANCH_X1, b, FLAT), (BRANCH_X1, a, FLAT)], WOOD_MD if a < 110 else GRASS_DK[2], hint=(-1, 0, 0))

    # the quay: planks over the piling from the field's edge to the water, white posts and rails, bollards, lanterns
    x0, x1 = QUAY_X0 - 0.3, QUAY_X1 + 0.3
    m = int(round((x1 - x0) / 1.5))
    for k in range(m):
        a, b = x0 + (x1 - x0) * k / m, x0 + (x1 - x0) * (k + 1) / m
        box(quay, a, b, QUAY_Y, CANAL_Y0 + 0.06, -0.06, QUAY_TOP, WOOD_DK if k % 2 else WOOD_MD, top=WOOD[k % 3], skip=("-z",) + (("-x",) if k else ()) + (("+x",) if k < m - 1 else ()))
    posts = int(round((x1 - x0 - 1.0) / 3.0))
    rbox = random.Random(77)
    marks = []
    for k in range(posts + 1):
        px = x0 + 0.5 + (x1 - x0 - 1.0) * k / posts
        lamp = k % 6 == 3
        if lamp:
            beam(quay, (px, 48.28, QUAY_TOP), (px, 48.28, 3.5), 0.13, IRON, caps=(False, True))
            box(quay, px - 0.16, px + 0.16, 48.12, 48.44, QUAY_TOP, QUAY_TOP + 0.5, IRON, skip=("-z",))
            box(glow, px - 0.17, px + 0.17, 48.11, 48.45, 3.5, 3.95, WARM, top=WARM2)
            lathe(quay, [(0.34, 3.95), (0.08, 4.25)], 4, [IRON], cx=px, cy=48.28, cap0=IRON, a0=PI / 4)
            marks.append((px, 48.28, 3.7))
        else:
            box(quay, px - 0.08, px + 0.08, 48.2, 48.36, QUAY_TOP, 1.2, WHITE[0], top=WHITE[1], skip=("-z",))
        if k < posts:
            nx = x0 + 0.5 + (x1 - x0 - 1.0) * (k + 1) / posts
            for z in (0.72, 1.1):
                beam(quay, (px, 48.28, z), (nx, 48.28, z), 0.07, WHITE[2], caps=(False, False))
            if k % 6:
                # a flower box hung on the rail's field side (behind the edge's wall: nothing a car can touch)
                fam = SEQ[(k * 3) % len(SEQ)]
                a, b = px + 0.45, nx - 0.45
                box(quay, a, b, 48.03, 48.24, 0.74, 1.0, WOOD[k % 3], top=SOIL[0], skip=())
                box(quay, a + 0.06, b - 0.06, 48.05, 48.22, 1.0, 1.16, LEAF[k % 4], top=LEAF[(k + 1) % 4], skip=("-z",))
                nb = 7
                for q in range(nb):
                    bloom(quay, a + 0.15 + (b - a - 0.3) * (q + rbox.uniform(0.25, 0.75)) / nb, 48.135 + rbox.uniform(-0.04, 0.04), 1.1 + rbox.uniform(0.0, 0.1), 1.45, fam, rbox)
        if k % 6 == 0:
            cylinder(quay, px + 1.5, 48.3, 0.17, QUAY_TOP, 0.92, 6, WOOD_XDK, top=WHITE[0])
    # reeds along the far bank and in the corners, lily pads
    rnd = random.Random(52)
    reeds = MB()
    spans = [(-108.0, QUAY_X0 - 2.0, CANAL_Y0 + 0.25, 2.2), (QUAY_X1 + 2.0, 108.0, CANAL_Y0 + 0.25, 2.2), (-108.0, BRANCH_X0 - 1.0, CANAL_Y1 - 0.3, 3.6), (BRANCH_X1 + 1.0, 108.0, CANAL_Y1 - 0.3, 3.6)]
    for xa, xb, y, every in spans:
        x = xa
        while x < xb:
            if rnd.random() < 0.6:
                for _ in range(rnd.randint(3, 6)):
                    rx, ry = x + rnd.uniform(-0.6, 0.6), y + rnd.uniform(-0.3, 0.3)
                    hgt, lean = rnd.uniform(0.8, 1.7), rnd.uniform(0, 2 * PI)
                    tip = (rx + 0.2 * hgt * math.cos(lean), ry + 0.2 * hgt * math.sin(lean), WATER_Z + hgt)
                    beam(reeds, (rx, ry, WATER_Z - 0.1), tip, 0.07, rnd.choice(LEAF + [GRASS[1], "8FC35A"]), caps=(False, True))
                    if rnd.random() < 0.35:
                        beam(reeds, (tip[0], tip[1], tip[2] - 0.25), (tip[0], tip[1], tip[2] + 0.05), 0.1, WOOD_DK)
            x += every * rnd.uniform(0.7, 1.6)
    for _ in range(46):
        x, y = rnd.uniform(-100, 100), rnd.choice((rnd.uniform(CANAL_Y0 + 0.5, CANAL_Y0 + 1.8), rnd.uniform(CANAL_Y1 - 2.2, CANAL_Y1 - 0.5)))
        if BRANCH_X0 - 2 < x < BRANCH_X1 + 2 and y > 55:
            continue
        r, a = rnd.uniform(0.22, 0.4), rnd.uniform(0, 2 * PI)
        pad = [(x + r * math.cos(a + 2 * PI * i / 7 * 0.9), y + r * math.sin(a + 2 * PI * i / 7 * 0.9), WATER_Z + 0.02) for i in range(7)]
        reeds.face([(x, y, WATER_Z + 0.02)] + pad, rnd.choice(GRASS_DK + ["8FC35A"]), hint=UP)
        if rnd.random() < 0.3:
            lathe(reeds, [(0.02, WATER_Z + 0.03), (0.09, WATER_Z + 0.09), (0.04, WATER_Z + 0.16)], 4, [rnd.choice(("F2F2ED", "FF73B3", "F0B8C0"))], cx=x, cy=y, cap1="FFD933")

    w = MB()
    xs = [-far, -420.0, -200.0] + [float(v) for v in range(-112, 113, 16)] + [200.0, 420.0, far]
    for a, b in zip(xs[:-1], xs[1:]):
        w.face([(a, CANAL_Y0, WATER_Z), (b, CANAL_Y0, WATER_Z), (b, CANAL_Y1, WATER_Z), (a, CANAL_Y1, WATER_Z)], DITCH[0], hint=UP)
    for a, b in zip(ys[:-1], ys[1:]):
        w.face([(BRANCH_X0, a, WATER_Z), (BRANCH_X1, a, WATER_Z), (BRANCH_X1, b, WATER_Z), (BRANCH_X0, b, WATER_Z)], DITCH[0], hint=UP)
    water = w.build("WATER_%s_canal" % N_, parent=root)
    col = water.data.color_attributes.new(name="Col", type="BYTE_COLOR", domain="CORNER")     # CarParty/Map Water: red foam, green flow, blue swell: still water
    for c in col.data:
        c.color = (0.0, 0.0, 0.0, 1.0)
    lamps = [mk("MK_LAMP_%d" % (i + 1), p, parent=root) for i, p in enumerate(marks)]
    return [mb.build("DECO_%s_canal" % N_, parent=root), quay.build("DECO_%s_quay" % N_, parent=root), glow.build("DECO_%s_glow_lamps" % N_, parent=root),
            reeds.build("DECO_%s_reeds" % N_, parent=root), water], lamps

# ---------------------------------------------------------------- the polder beyond: fields in stripes to the horizon, on one level

def crown_cross(sign):
    """Where the dyke's road meets the canal, east (+1) or west (-1)."""
    best = None
    for i in range(SHORE_N):
        x, y = ring_pt(i, (ROAD_D[0] + ROAD_D[1]) / 2)
        if x * sign > 0 and y > 0 and (best is None or abs(y - CANAL_Y0) < abs(best[1] - CANAL_Y0)):
            best = (x, y)
    return round(best[0], 1)

ROAD_XE, ROAD_XW = crown_cross(1), crown_cross(-1)
FAR = 840.0
YARD_Y = 98.0
MILL_YARD, BARN_YARD = (-56.0, BRANCH_X0), (24.0, 60.0)

def ribbon(mb, a, b, z, fam, rnd, w=ROW_W):
    """A straight row of tulips from a to b on level ground."""
    a, b = Vector((a[0], a[1], z)), Vector((b[0], b[1], z))
    d = (b - a).normalized()
    n = Vector((-d.y, d.x, 0.0))
    cols = TULIPS[fam]
    m = max(1, int((b - a).length / 9.0))
    prev = None
    for s in range(m + 1):
        c = a.lerp(b, s / m)
        top = 0.47 + rnd.uniform(-0.05, 0.05)
        pr = [c - n * w / 2, c - n * w / 2 + Vector((0, 0, 0.25)), c - n * (w / 2 - 0.16) + Vector((0, 0, top)), c + n * (w / 2 - 0.16) + Vector((0, 0, top)),
              c + n * w / 2 + Vector((0, 0, 0.25)), c + n * w / 2]
        if prev is None:
            mb.face(pr, LEAF[0], hint=tuple(-d))
        else:
            cm = sum(prev + pr, Vector()) / 12 - Vector((0, 0, 0.3))
            g = LEAF[rnd.randrange(4)]
            mb.face([prev[0], pr[0], pr[1], prev[1]], g, away=cm)
            mb.face([prev[4], pr[4], pr[5], prev[5]], g, away=cm)
            mb.face([prev[1], pr[1], pr[2], prev[2]], cols[1], away=cm)
            mb.face([prev[2], pr[2], pr[3], prev[3]], cols[0] if rnd.random() < 0.7 else cols[2], away=cm)
            mb.face([prev[3], pr[3], pr[4], prev[4]], cols[1], away=cm)
        prev = pr
    mb.face(prev, LEAF[0], hint=tuple(d))

def build_far(root):
    mb, rows = MB(), MB()
    rnd = random.Random(31)
    def lines(special):
        out = set(special)
        for sgn in (-1, 1):
            v, step = CORE, 44.0
            while v < FAR - 60.0:
                step *= rnd.uniform(1.1, 1.32)
                v += step
                out.add(sgn * min(v, FAR))
            out.add(sgn * FAR)
        return sorted(out)
    xs = lines([-CORE, ROAD_XW, -56.0, MILL_YARD[0], BRANCH_X0, BRANCH_X1, BARN_YARD[0], BARN_YARD[1], ROAD_XE, CORE])
    ys = lines([-CORE, -38.0, 6.0, CANAL_Y0, CANAL_Y1, YARD_Y])
    def skipped(i, j):
        if not (0 <= i < len(xs) - 1 and 0 <= j < len(ys) - 1):
            return False
        x0, x1, y0, y1 = xs[i], xs[i + 1], ys[j], ys[j + 1]
        return (x0 >= -CORE - 1e-6 and x1 <= CORE + 1e-6 and y0 >= -CORE - 1e-6 and y1 <= CANAL_Y0 + 1e-6) or (y0 >= CANAL_Y0 - 1e-6 and y1 <= CANAL_Y1 + 1e-6) \
            or (x0 >= BRANCH_X0 - 1e-6 and x1 <= BRANCH_X1 + 1e-6 and y0 >= CANAL_Y1 - 1e-6)
    roads_x = {ROAD_XE, ROAD_XW}
    low = FLAT - 0.35
    n_par = n_str = 0
    yards = []
    for j in range(len(ys) - 1):
        for i in range(len(xs) - 1):
            if skipped(i, j):
                continue
            x0, x1, y0, y1 = xs[i], xs[i + 1], ys[j], ys[j + 1]
            gap = lambda v, other, road: 0.0 if other else (3.6 if road else 1.5)
            x0 += gap(x0, skipped(i - 1, j), xs[i] in roads_x and y0 >= CANAL_Y1 - 1e-6)
            x1 -= gap(x1, skipped(i + 1, j), xs[i + 1] in roads_x and y0 >= CANAL_Y1 - 1e-6)
            y0 += gap(y0, skipped(i, j - 1), False)
            y1 -= gap(y1, skipped(i, j + 1), False)
            cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
            dist = math.hypot(cx, cy)
            yard = ys[j] == CANAL_Y1 and (xs[i], xs[i + 1]) in (MILL_YARD, BARN_YARD)
            t = rnd.random()
            kind = "grass" if yard else "tulip" if t < (0.8 if dist < 300 else 0.6) else "grass" if t < 0.9 else "soil"
            first = ys[j] == CANAL_Y1 and not yard and abs(cx) < CORE                 # the fields right behind the canal: real rows
            if dist < 420.0:
                for a, b, hint in (((x0, y0), (x1, y0), (0, -1, 0)), ((x1, y0), (x1, y1), (1, 0, 0)), ((x1, y1), (x0, y1), (0, 1, 0)), ((x0, y1), (x0, y0), (-1, 0, 0))):
                    mb.face([(a[0], a[1], low), (b[0], b[1], low), (b[0], b[1], FLAT), (a[0], a[1], FLAT)], GRASS_DK[0], hint=hint)
            n_par += 1
            if kind != "tulip" or first:
                col = pick(GRASS, i, j, 41) if kind == "grass" else pick(SOIL, i, j, 42)
                mb.face([(x0, y0, FLAT), (x1, y0, FLAT), (x1, y1, FLAT), (x0, y1, FLAT)], col, hint=UP)
                if yard:
                    yards.append((x0, x1, y0, y1))
                if first:
                    x = x0 + 0.9
                    fam, left = rnd.choice(SEQ), 0
                    while x < x1 - 0.6:
                        if left == 0:
                            fam, left = rnd.choice([f for f in SEQ if f != fam]), rnd.choice((2, 3, 3, 4, 5))
                        ribbon(rows, (x, y0 + 1.6), (x, y1 - 0.8), FLAT - 0.02, fam, rnd)
                        left -= 1
                        x += 1.42
                        n_str += 1
                continue
            along_x = (x1 - x0) > (y1 - y0) * rnd.uniform(0.7, 1.5)
            lo, hi = (y0, y1) if along_x else (x0, x1)
            v, fam = lo, None
            while v < hi - 1e-6:
                w = rnd.uniform(4.0, 9.0) if dist < 330 else rnd.uniform(9.0, 22.0) if dist < 600 else rnd.uniform(18.0, 40.0)
                e = hi if hi - (v + w) < w * 0.5 else v + w
                fam = rnd.choice([f for f in SEQ if f != fam])
                col = TULIPS[fam][0] if rnd.random() < 0.85 else rnd.choice(GRASS_DK)
                q = [(x0, v, FLAT), (x1, v, FLAT), (x1, e, FLAT), (x0, e, FLAT)] if along_x else [(v, y0, FLAT), (e, y0, FLAT), (e, y1, FLAT), (v, y1, FLAT)]
                mb.face(q, col, hint=UP)
                n_str += 1
                v = e
    # the roads north from the bridges, the level under everything (what shows between the fields: ditches and verges), the land out to the haze
    for rx in (ROAD_XE, ROAD_XW):
        ysr = [CANAL_Y1] + [y for y in ys if y > CANAL_Y1] 
        for a, b in zip(ysr[:-1], ysr[1:]):
            box(mb, rx - 2.4, rx + 2.4, a, b, low, FLAT, ROAD[int(a) % 3], skip=("-z", "-y", "+y"))
    for x0, x1, y0, y1 in ((-FAR, FAR, -FAR, CANAL_Y0), (-FAR, BRANCH_X0, CANAL_Y1, FAR), (BRANCH_X1, FAR, CANAL_Y1, FAR)):
        mb.face([(x0, y0, low), (x1, y0, low), (x1, y1, low), (x0, y1, low)], GRASS_DK[1], hint=UP)
    E = 2600.0
    ring = [(-FAR, -FAR), (FAR, -FAR), (FAR, FAR), (-FAR, FAR)]
    outer = [(-E, -E), (E, -E), (E, E), (-E, E)]
    for k in range(4):
        a, b, c, d = ring[k], ring[(k + 1) % 4], outer[(k + 1) % 4], outer[k]
        mb.face([(a[0], a[1], low), (b[0], b[1], low), (c[0], c[1], low), (d[0], d[1], low)], GRASS[3 + k % 2], hint=UP)
    return [mb.build("DECO_%s_terrain_far" % N_, parent=root), rows.build("DECO_%s_beds_north" % N_, parent=root)], n_par, n_str, yards, (xs, ys)

# ---------------------------------------------------------------- trees

def poplar(mb, x, y, z, s, rnd, far=False):
    n = 5 if far else 6
    cols = POPLAR_FAR if far else POPLAR
    cylinder(mb, x, y, 0.3 * s, z - 0.3, z + 3.0 * s, 4 if far else 5, TRUNK[rnd.randrange(3)])
    k = rnd.randrange(5)
    prof = [(0.7, 2.2), (1.75, 5.2), (2.0, 9.0), (1.6, 13.0), (0.9, 16.2), (0.12, 18.4)] if not far else [(0.8, 2.2), (2.0, 7.0), (1.5, 13.5), (0.15, 18.4)]
    lathe(mb, [(r * s * rnd.uniform(0.9, 1.1), z + h * s) for r, h in prof], n, [cols[(k + q) % 5] for q in range(5)], cx=x, cy=y, cap0=cols[3], a0=rnd.uniform(0, PI))

def willow(mb, x, y, z, s, rnd):
    """A pollard willow: a stubby trunk with a knob, a head of shoots."""
    lathe(mb, [(0.5 * s, z - 0.2), (0.38 * s, z + 1.2 * s), (0.42 * s, z + 2.0 * s), (0.66 * s, z + 2.4 * s), (0.5 * s, z + 2.8 * s)], 6, [TRUNK[0], TRUNK[1], TRUNK[2], TRUNK[1]], cx=x, cy=y, cap1=TRUNK[2])
    k = rnd.randrange(4)
    ball(mb, (x, y, z + 4.1 * s), 1.9 * s, [WILLOW[(k + q) % 4] for q in range(4)], n=7, m=4, squash=0.8)
    for q in range(7):
        a = 2 * PI * q / 7 + rnd.uniform(-0.3, 0.3)
        tip = (x + 2.3 * s * math.cos(a), y + 2.3 * s * math.sin(a), z + (4.6 + rnd.uniform(-0.3, 1.5)) * s)
        beam(mb, (x + 0.3 * s * math.cos(a), y + 0.3 * s * math.sin(a), z + 2.7 * s), tip, 0.09 * s, WILLOW[(k + q) % 4], caps=(False, True))

def bush(mb, x, y, z, r, rnd):
    k = rnd.randrange(4)
    ball(mb, (x, y, z + r * 0.55), r, [GRASS_DK[(k + q) % 4] for q in range(3)], n=6, m=3, squash=0.75)

def bicycle(x, frame, rnd, basket=None):
    """A Dutch bicycle in an X's space: along x, standing on z = 0."""
    for wx in (-0.56, 0.56):
        ring = [(wx + 0.34 * math.cos(2 * PI * i / 8), 0.0, 0.34 + 0.34 * math.sin(2 * PI * i / 8)) for i in range(8)]
        for i in range(8):
            beam(x, ring[i], ring[(i + 1) % 8], 0.05, IRON, caps=(False, False))
        beam(x, (wx, -0.05, 0.34), (wx, 0.05, 0.34), 0.08, STEEL[1])
        beam(x, (wx - 0.3, 0, 0.34), (wx + 0.3, 0, 0.34), 0.02, STEEL[0], caps=(False, False))
        beam(x, (wx, 0, 0.04), (wx, 0, 0.64), 0.02, STEEL[0], caps=(False, False))
    seat, head, crank = (-0.3, 0, 0.92), (0.42, 0, 0.98), (-0.1, 0, 0.36)
    for a, b in ((crank, seat), (crank, head), ((-0.25, 0, 0.84), (0.42, 0, 0.84)), ((-0.56, 0, 0.34), crank), ((-0.56, 0, 0.34), (-0.27, 0, 0.84)), ((0.56, 0, 0.34), (0.4, 0, 1.08))):
        beam(x, a, b, 0.05, frame, caps=(False, False))
    box(x, -0.44, -0.16, -0.09, 0.09, 0.92, 0.99, WOOD_XDK)
    beam(x, (0.4, -0.3, 1.1), (0.4, 0.3, 1.1), 0.04, IRON)
    box(x, -0.86, -0.36, -0.07, 0.07, 0.7, 0.73, IRON)
    if basket:
        box(x, 0.5, 0.86, -0.2, 0.2, 0.82, 1.06, WOOD[1], top=LEAF[1])
        for _ in range(4):
            bloom(x, rnd.uniform(0.56, 0.8), rnd.uniform(-0.13, 0.13), 1.04, 1.0, basket, rnd)

def build_dyke(root):
    """The crown of the dyke: a white fence over the beds, the poplars behind the road, lamps, bicycles against the rails."""
    fence, trees, glow = MB(), MB(), MB()
    rnd = random.Random(64)
    n_pop = 0
    posts = []
    for i in range(0, SHORE_N, 2):
        x, y = ring_pt(i, 28.6)
        if y > 42.0 or ON_PATH[i] or ON_PATH[(i - 1) % SHORE_N]:
            posts.append(None)
            continue
        z = height(x, y)
        box(fence, x - 0.07, x + 0.07, y - 0.07, y + 0.07, z - 0.2, z + 1.15, WHITE[0], top=WHITE[1], skip=("-z",))
        posts.append((x, y, z))
    for a, b in zip(posts, posts[1:] + posts[:1]):
        if a and b and math.hypot(a[0] - b[0], a[1] - b[1]) < 7.0:
            for h in (0.55, 0.98):
                beam(fence, (a[0], a[1], a[2] + h), (b[0], b[1], b[2] + h), 0.08, WHITE[2], caps=(False, False), tw=0.05)
    for i in range(1, SHORE_N, 3):
        x, y = ring_pt(i, 36.4)
        if y > 44.0 or math.hypot(x - HOUSE[0], y - HOUSE[1]) < 15.0:
            continue
        poplar(trees, x, y, height(x, y), rnd.uniform(0.85, 1.15), rnd)
        n_pop += 1
        if i % 2 == 0:
            bx, by = ring_pt(i + 1, 36.0 + rnd.uniform(-0.5, 0.8))
            bush(trees, bx, by, height(bx, by), rnd.uniform(0.9, 1.5), rnd)
    # lanterns on the fence line by each path
    marks = []
    for p in PATH_I:
        x, y = ring_pt(p + 3, 28.6)
        if y > 42.0:
            continue
        z = height(x, y)
        beam(fence, (x, y, z), (x, y, z + 3.4), 0.12, IRON, caps=(False, True))
        box(glow, x - 0.17, x + 0.17, y - 0.17, y + 0.17, z + 3.4, z + 3.85, WARM, top=WARM2)
        lathe(fence, [(0.34, z + 3.85), (0.08, z + 4.15)], 4, [IRON], cx=x, cy=y, cap0=IRON, a0=PI / 4)
    # bicycles leaning on the rails
    for deg, col, fam in ((20.0, "24608F", "yellow"), (150.0, "A82A22", None), (212.0, "2B2D33", "pink"), (245.0, "1A5C28", "red"), (285.0, "E8C547", None), (340.0, "2B2D33", "white")):
        x, y = shore_at(deg, 29.25)
        bicycle(X(fence, place(x, y, height(x, y), deg + 90.0) @ Matrix.Rotation(math.radians(-9.0), 4, "X")), col, rnd, basket=fam)
    return [fence.build("DECO_%s_fence" % N_, parent=root), trees.build("DECO_%s_trees" % N_, parent=root), glow.build("DECO_%s_glow_dyke" % N_, parent=root)], n_pop

# ---------------------------------------------------------------- the windmill on the far bank: brick foot, a stage, thatched tower, its sails turning (their own object, about the model's y)

def build_mill(root):
    mb, sails = MB(), MB()
    mx, my = MILL
    z0 = FLAT
    a8 = PI / 8
    lathe(mb, [(12.5, z0 - 0.06), (10.0, z0 + 0.9), (7.6, z0 + 1.3)], 16, [GRASS[3], GRASS[1]], cx=mx, cy=my, cap1=ROAD[1])
    zb = z0 + 1.3
    lathe(mb, [(6.0, zb - 0.1), (6.0, zb + 0.45)], 8, [STONE[0]], cx=mx, cy=my, a0=a8, cap1=STONE[1])
    lathe(mb, [(5.75, zb + 0.45), (5.6, zb + 1.8), (5.45, zb + 3.1), (5.3, zb + 4.4)], 8, [BRICK[0], BRICK[1], BRICK[3]], cx=mx, cy=my, a0=a8)
    zs = zb + 4.4
    # the stage: a deck round the tower on struts, a rail
    inn, out = circle(8, 5.2, mx, my, a8), circle(8, 8.0, mx, my, a8)
    for i in range(8):
        j = (i + 1) % 8
        mb.face([(inn[i][0], inn[i][1], zs + 0.2), (inn[j][0], inn[j][1], zs + 0.2), (out[j][0], out[j][1], zs + 0.2), (out[i][0], out[i][1], zs + 0.2)], WOOD[i % 3], hint=UP)
        mb.face([(inn[i][0], inn[i][1], zs), (inn[j][0], inn[j][1], zs), (out[j][0], out[j][1], zs), (out[i][0], out[i][1], zs)], WOOD_DK, hint=DOWN)
        mb.face([(out[i][0], out[i][1], zs), (out[j][0], out[j][1], zs), (out[j][0], out[j][1], zs + 0.2), (out[i][0], out[i][1], zs + 0.2)], WOOD_MD, hint=(out[i][0] + out[j][0] - 2 * mx, out[i][1] + out[j][1] - 2 * my, 0))
        for k in range(2):
            f = k / 2.0
            px, py = out[i][0] + (out[j][0] - out[i][0]) * f, out[i][1] + (out[j][1] - out[i][1]) * f
            ux, uy = (px - mx) / math.hypot(px - mx, py - my), (py - my) / math.hypot(px - mx, py - my)
            beam(mb, (mx + ux * 5.5, my + uy * 5.5, zs - 3.0), (px - ux * 0.5, py - uy * 0.5, zs), 0.22, WOOD_DK, caps=(False, False))
            box(mb, px - ux * 0.15 - 0.07, px - ux * 0.15 + 0.07, py - uy * 0.15 - 0.07, py - uy * 0.15 + 0.07, zs + 0.2, zs + 1.3, WHITE[0], skip=("-z",))
        for h in (0.75, 1.25):
            beam(mb, (out[i][0] * 0.985 + mx * 0.015, out[i][1] * 0.985 + my * 0.015, zs + h), (out[j][0] * 0.985 + mx * 0.015, out[j][1] * 0.985 + my * 0.015, zs + h), 0.09, WHITE[2], caps=(False, False))
    body = [(4.95, zs), (4.4, zs + 2.9), (3.9, zs + 5.8), (3.45, zs + 8.7), (3.05, zs + 11.2)]
    lathe(mb, body, 8, [THATCH[0], THATCH[1], THATCH[3], THATCH[2]], cx=mx, cy=my, a0=a8)
    zt = zs + 11.2
    lathe(mb, [(3.2, zt), (3.2, zt + 0.5)], 8, [WHITE[0]], cx=mx, cy=my, a0=a8, cap0=WHITE[2])
    def rad(z):
        prof = [(5.75, zb + 0.45), (5.3, zs)] if z < zs else body
        for (r0, h0), (r1, h1) in zip(prof[:-1], prof[1:]):
            if z <= h1:
                return r0 + (r1 - r0) * (z - h0) / (h1 - h0)
        return prof[-1][0]
    def opening(face_deg, zc, w, h, pane, frame=WHITE[0]):
        """A window or a door on one of the eight flat faces."""
        Xf = X(mb, place(mx, my, 0, face_deg))
        o = rad(zc) * math.cos(a8)
        box(Xf, o - 0.3, o + 0.1, -w / 2 - 0.14, w / 2 + 0.14, zc - h / 2 - 0.14, zc + h / 2 + 0.14, frame, skip=("-x",))
        box(Xf, o - 0.3, o + 0.16, -w / 2, w / 2, zc - h / 2, zc + h / 2, pane, skip=("-x",))
    opening(270.0, zb + 2.0, 2.3, 3.0, "1A5C28")
    opening(270.0, zs + 1.35, 1.2, 2.1, "1A5C28")
    for deg in (0.0, 180.0, 225.0, 315.0):
        opening(deg, zb + 2.6, 0.9, 1.3, "2F4468")
    for deg, zc in ((270.0, zs + 5.8), (0.0, zs + 3.6), (180.0, zs + 3.6), (270.0, zs + 9.2), (225.0, zs + 7.2), (315.0, zs + 7.2)):
        opening(deg, zc, 0.8, 1.1, "2F4468")
    # the cap: a boat upside down, its ridge front to back, and the tail down to the stage
    cap = []
    for rx, ry, z, dy in ((3.35, 3.9, zt + 0.5, 0.0), (3.3, 4.1, zt + 1.5, -0.2), (2.4, 3.3, zt + 2.6, -0.2), (0.9, 1.9, zt + 3.3, -0.1)):
        cap.append([(mx + rx * math.cos(a8 + 2 * PI * i / 8), my + dy + ry * math.sin(a8 + 2 * PI * i / 8), z) for i in range(8)])
    loft(mb, cap, [CAP[0], CAP[1], CAP[0]], cap1=CAP[2])
    beam(mb, (mx, my - 0.1, zt + 3.3), (mx, my - 0.1, zt + 4.5), 0.12, IRON)
    zh = zt + 1.55
    hub = (mx, my - 5.0, zh)
    beam(mb, (mx, my + 1.0, zh + 0.25), (mx, my - 5.0, zh), 0.62, WOOD_XDK)
    box(mb, mx - 1.0, mx + 1.0, my - 4.25, my - 3.7, zh - 0.9, zh + 1.0, WHITE[0])
    for s in (-1, 1):
        beam(mb, (mx + s * 1.3, my + 3.6, zt + 1.3), (mx + s * 0.7, my + 9.4, zs + 1.3), 0.2, WHITE[2])
        beam(mb, (mx + s * 2.6, my + 1.0, zt + 1.0), (mx + s * 0.7, my + 9.2, zs + 1.6), 0.14, WOOD_XDK, caps=(False, False))
    beam(mb, (mx, my + 3.0, zt + 2.3), (mx, my + 9.6, zs + 1.0), 0.26, WOOD_XDK)
    beam(mb, (mx - 1.0, my + 9.4, zs + 1.3), (mx + 1.0, my + 9.4, zs + 1.3), 0.2, WHITE[0])
    lathe(mb, [(0.5, zs + 0.5), (0.5, zs + 0.75)], 8, [WOOD_DK], cx=mx, cy=my + 9.4, cap0=WOOD_DK, cap1=WOOD[0])
    # the sails: four arms about the hub in the plane across the shaft
    for q in range(4):
        phi = math.radians(28.0 + 90.0 * q)
        u, v = Vector((math.cos(phi), 0.0, math.sin(phi))), Vector((-math.sin(phi), 0.0, math.cos(phi)))
        beam(sails, u * -0.2, u * 11.8, 0.34, WOOD_XDK, tw=0.3)
        for off in (0.75, 1.5, 2.2):
            beam(sails, u * 2.6 + v * off, u * 11.5 + v * off, 0.07, "D9D9D3", caps=(False, False))
        for k in range(11):
            r = 2.6 + 0.89 * k
            beam(sails, u * r - v * 0.55, u * r + v * 2.2, 0.07, "D9D9D3", caps=(False, False))
        f = lambda r, o, y: tuple(u * r + v * o + Vector((0, y, 0)))
        sails.face([f(2.6, -0.6, -0.1), f(11.5, -0.6, -0.1), f(11.5, 0.0, -0.1), f(2.6, 0.0, -0.1)], WOOD[0], hint=(0, -1, 0))
        sails.face([f(2.6, -0.6, -0.09), f(11.5, -0.6, -0.09), f(11.5, 0.0, -0.09), f(2.6, 0.0, -0.09)], WOOD_MD, hint=(0, 1, 0))
        r1 = 11.3 if q % 2 == 0 else 6.4       # two sails spread, two half reefed
        sails.face([f(2.8, 0.1, -0.08), f(r1, 0.1, -0.08), f(r1, 2.12, -0.08), f(2.8, 2.12, -0.08)], CREAM[0] if q % 2 == 0 else CREAM[2], hint=(0, -1, 0))
        sails.face([f(2.8, 0.1, -0.07), f(r1, 0.1, -0.07), f(r1, 2.12, -0.07), f(2.8, 2.12, -0.07)], CREAM[2], hint=(0, 1, 0))
        if q % 2:
            beam(sails, u * 6.4 + v * 0.2, u * 6.4 + v * 2.1, 0.22, CREAM[1])
    beam(sails, (0, 0.15, 0), (0, -0.55, 0), 0.85, WHITE[0])
    beam(sails, (0, -0.55, 0), (0, -0.8, 0), 0.42, "D62828")
    base = Vector((mx, my, z0))
    hub = tuple(base + MILL_S * (Vector(hub) - base))
    ob = sails.build("DECO_%s_spinY_sails" % N_, loc=(0, 0, 0), parent=root)
    ob.data.transform(Matrix.Scale(MILL_S, 4))
    ob.location = hub
    body = mb.build("DECO_%s_mill" % N_, parent=root)
    body.data.transform(Matrix.Translation(base) @ Matrix.Scale(MILL_S, 4) @ Matrix.Translation(-base))
    marks = [mk("MK_MILL_HUB", hub, parent=root)]
    return [body, ob], marks

# ---------------------------------------------------------------- the red barn and its yard, the farmhouse on the dyke

def framed(x, o, s0, s1, z0, z1, pane, frame=None, axis="y", sign=-1, t=0.14, cross=False):
    """An opening on a wall in an X's space: the wall's face at `o` on the axis, looking along sign; s across."""
    frame = frame or WHITE[0]
    def bx(sa, sb, za, zb, proud, col):
        if axis == "y":
            box(x, sa, sb, min(o, o + sign * proud), max(o, o + sign * proud), za, zb, col, skip=("+y" if sign < 0 else "-y",))
        else:
            box(x, min(o, o + sign * proud), max(o, o + sign * proud), sa, sb, za, zb, col, skip=("+x" if sign < 0 else "-x",))
    bx(s0, s1, z0, z1, 0.06, pane)
    for sa, sb, za, zb in ((s0 - t, s0, z0 - t, z1 + t), (s1, s1 + t, z0 - t, z1 + t), (s0, s1, z1, z1 + t), (s0, s1, z0 - t, z0)):
        bx(sa, sb, za, zb, 0.12, frame)
    if cross:
        bx((s0 + s1) / 2 - 0.04, (s0 + s1) / 2 + 0.04, z0, z1, 0.1, frame)
        bx(s0, s1, (z0 + z1) / 2 - 0.04, (z0 + z1) / 2 + 0.04, 0.1, frame)

def hay_bale(x, cx, cy, z, turn=0.0, k=0):
    Xb = X(x.mb, x.M @ place(cx, cy, z, turn)) if isinstance(x, X) else X(x, place(cx, cy, z, turn))
    box(Xb, -0.65, 0.65, -0.36, 0.36, 0.0, 0.7, HAY[k % 2], top=HAY[3 - k % 2])
    for s in (-0.3, 0.3):
        box(Xb, s - 0.03, s + 0.03, -0.37, 0.37, -0.0, 0.71, WOOD_MD, skip=("-z",))

def cow(mb, cx, cy, z, turn, rnd):
    x = X(mb, place(cx, cy, z, turn))
    box(x, -1.0, 0.9, -0.38, 0.38, 0.75, 1.5, WHITE[0], top=IRON if rnd.random() < 0.5 else WHITE[1])
    box(x, -0.5, 0.2, -0.4, 0.4, 0.95, 1.52, IRON, skip=("-z",))
    grazing = rnd.random() < 0.6
    hz = 0.55 if grazing else 1.45
    box(x, 0.85, 1.5, -0.2, 0.2, hz, hz + 0.42, IRON if rnd.random() < 0.5 else WHITE[0])
    box(x, 1.4, 1.62, -0.16, 0.16, hz, hz + 0.26, "F0B8C0")
    beam(x, (0.9, 0, 1.3), (1.1, 0, hz + 0.4), 0.36, WHITE[0], caps=(False, False))
    for lx in (-0.8, 0.7):
        for ly in (-0.26, 0.26):
            box(x, lx - 0.1, lx + 0.1, ly - 0.09, ly + 0.09, 0.0, 0.76, WHITE[2] if lx > 0 else IRON, skip=("+z",))
    box(x, -0.4, 0.2, -0.2, 0.2, 0.6, 0.76, "F0B8C0", skip=("+z",))
    beam(x, (-1.0, 0, 1.4), (-1.12, 0, 0.7), 0.06, IRON)

def build_barn(root):
    mb, glow = MB(), MB()
    rnd = random.Random(19)
    bx_, by_, turn = BARN_AT
    x = X(mb, place(bx_, by_, FLAT, turn) @ Matrix.Scale(BARN_S, 4))
    W, D, hw = 5.6, 8.5, 4.7           # half width, half depth, wall height
    box(x, -W - 0.12, W + 0.12, -D - 0.12, D + 0.12, -0.1, 0.5, STONE[0], skip=("-z",))
    # plank walls in strips, the gambrel gables
    m = 12
    for s in (-1, 1):
        for k in range(m):
            a, b = -D + 2 * D * k / m, -D + 2 * D * (k + 1) / m
            x.face([(s * W, a, 0.5), (s * W, b, 0.5), (s * W, b, hw), (s * W, a, hw)], BARN[(k + (s > 0)) % 2 * 0 + (0 if k % 3 else 1)], hint=(s, 0, 0))
        prof = [(-W, 0.5), (-W, hw), (-3.3, 7.7), (0.0, 9.5), (3.3, 7.7), (W, hw), (W, 0.5)]
        x.face([(px, s * D, pz) for px, pz in prof], BARN[0], hint=(0, s, 0))
        for (ax, az), (bx2, bz) in zip(prof[1:-2], prof[2:-1]):
            beam(x, (ax, s * (D + 0.62), az + 0.12), (bx2, s * (D + 0.62), bz + 0.12), 0.2, WHITE[0], tw=0.1)
        for cx in (-W, W):
            box(x, cx - 0.14, cx + 0.14, s * D - 0.14, s * D + 0.14, 0.5, hw, WHITE[0], skip=("-z", "+z"))
    over, th = 0.62, 0.16
    segs = [((-W - 0.5, hw - 0.42), (-3.3, 7.7)), ((-3.3, 7.7), (0.0, 9.5)), ((0.0, 9.5), (3.3, 7.7)), ((3.3, 7.7), (W + 0.5, hw - 0.42))]
    for k, ((ax, az), (bx2, bz)) in enumerate(segs):
        nrm = (-(bz - az), 0, bx2 - ax)
        x.face([(ax, -D - over, az + th), (bx2, -D - over, bz + th), (bx2, D + over, bz + th), (ax, D + over, az + th)], SLATE[k % 2], hint=nrm)
        x.face([(ax, -D - over, az), (bx2, -D - over, bz), (bx2, D + over, bz), (ax, D + over, az)], SLATE[2], hint=(-nrm[0], 0, -nrm[2]))
        for e in (-1, 1):
            x.face([(ax, e * (D + over), az), (bx2, e * (D + over), bz), (bx2, e * (D + over), bz + th), (ax, e * (D + over), az + th)], WHITE[1], hint=(0, e, 0))
    for s in (-1, 1):
        x.face([(s * (W + 0.5), -D - over, hw - 0.42), (s * (W + 0.5), D + over, hw - 0.42), (s * (W + 0.5), D + over, hw - 0.42 + th), (s * (W + 0.5), -D - over, hw - 0.42 + th)], WHITE[1], hint=(s, 0, 0))
    # the great doors on the gable to the field, braced white; the hay door and its hoist over them
    box(x, -2.2, 2.2, -D - 0.1, -D, 0.5, 4.3, BARN_DK, skip=("+y",))
    for sa, sb, za, zb in ((-2.4, -2.2, 0.5, 4.5), (2.2, 2.4, 0.5, 4.5), (-2.4, 2.4, 4.3, 4.5), (-0.1, 0.1, 0.5, 4.3)):
        box(x, sa, sb, -D - 0.16, -D, za, zb, WHITE[0], skip=("+y",))
    for s in (-1, 1):
        beam(x, (s * 0.1, -D - 0.13, 0.55), (s * 2.2, -D - 0.13, 4.25), 0.18, WHITE[2], tw=0.06, caps=(False, False))
        beam(x, (s * 2.2, -D - 0.13, 0.55), (s * 0.1, -D - 0.13, 4.25), 0.18, WHITE[2], tw=0.06, caps=(False, False))
    framed(x, -D, -0.85, 0.85, 5.5, 7.2, WOOD_XDK, t=0.18)
    box(x, -0.8, 0.8, -D - 0.05, -D + 0.3, 5.5, 6.3, HAY[0], skip=("+y",))
    beam(x, (0, -D + 0.5, 8.75), (0, -D - 1.7, 8.75), 0.22, WOOD_XDK)
    beam(x, (0, -D - 1.5, 8.7), (0, -D - 1.5, 7.6), 0.05, IRON, caps=(False, False))
    framed(x, D, -0.8, 0.8, 5.6, 7.0, "2F4468", sign=1, cross=True)
    for s in (-1, 1):
        for cy in (-5.2, 0.0, 5.2):
            framed(x, s * W, cy - 0.7, cy + 0.7, 2.2, 3.5, "2F4468", axis="x", sign=s, cross=True)
    # a cupola with a vane, a lean-to, the silo
    box(x, -0.8, 0.8, -0.8, 0.8, 9.1, 10.3, WHITE[0], skip=("-z",))
    for s in (-1, 1):
        box(x, -0.5, 0.5, s * 0.8 - 0.03, s * 0.8 + 0.03, 9.5, 10.1, SLATE[2])
        box(x, s * 0.8 - 0.03, s * 0.8 + 0.03, -0.5, 0.5, 9.5, 10.1, SLATE[2])
    lathe(x, [(1.25, 10.3), (0.1, 11.4)], 4, [SLATE[0]], a0=PI / 4, cap0=WHITE[1])
    beam(x, (0, 0, 11.3), (0, 0, 12.6), 0.06, IRON)
    beam(x, (-0.6, 0, 12.3), (0.7, 0, 12.3), 0.05, IRON)
    x.face([(0.7, 0, 12.3), (0.4, 0, 12.55), (0.4, 0, 12.05)], IRON, hint=(0, 1, 0))
    x.face([(0.7, 0, 12.3), (0.4, 0, 12.55), (0.4, 0, 12.05)], IRON, hint=(0, -1, 0))
    box(x, W, W + 4.2, -6.0, 5.0, 0.0, 3.0, BARN[1], skip=("-z", "+z", "-x"))
    x.face([(W, -6.4, 4.1), (W + 4.7, -6.4, 2.85), (W + 4.7, 5.4, 2.85), (W, 5.4, 4.1)], SLATE[1], hint=(0.3, 0, 1))
    for e in (-6.0, 5.0):
        x.face([(W, e, 3.0), (W + 4.2, e, 3.0), (W, e, 4.0)], BARN[1], hint=(0, e, 0))
    box(x, W + 4.2, W + 4.26, -4.8, -2.2, 0.0, 2.5, WOOD_XDK, skip=("-x",))
    sx, sy = -W - 4.2, 5.0
    lathe(x, [(2.5, 0.0), (2.5, 8.4), (2.3, 8.9), (1.4, 9.8), (0.25, 10.2)], 10, [STEEL[0], STEEL[1], STEEL[2], STEEL[1]], cx=sx, cy=sy, cap1=STEEL[0])
    for z in (2.8, 5.6):
        lathe(x, [(2.56, z), (2.56, z + 0.18)], 10, [STEEL[1]], cx=sx, cy=sy)
    # the yard: bales stacked by the door, a paddock's white rails, cows in the meadow by the mill
    for k, (cx, cy, z, t) in enumerate(((-4.2, -11.5, 0, 6), (-2.8, -11.4, 0, -4), (-3.5, -11.5, 0.7, 2), (-5.6, -11.3, 0, 12), (-4.4, -12.4, 0, 84), (4.4, -11.0, 0, 20))):
        hay_bale(x, cx, cy, z, t, k)
    return [mb.build("DECO_%s_barn" % N_, parent=root)]

def build_house(root):
    mb = MB()
    hx, hy = HOUSE
    z0 = HC + 0.08
    x = X(mb, place(hx, hy, z0, -90.0))
    W, D, hw, rise = 4.2, 5.6, 3.4, 4.4
    box(x, -W, W, -D, D, -0.6, hw, BRICK[0], skip=("-z", "+z"))
    box(x, -W - 0.06, W + 0.06, -D - 0.06, D + 0.06, -0.6, 0.35, BRICK_DK, skip=("-z", "+z"))
    for s in (-1, 1):
        # stepped gables, stone on every step
        pts, caps = [(-W - 0.2, hw)], []
        steps = 5
        for k in range(steps):
            xa, xb = -W - 0.2 + (W + 0.2 - 0.55) * k / steps, -W - 0.2 + (W + 0.2 - 0.55) * (k + 1) / steps
            zt = hw + 0.5 + (rise - 0.2) * (k + 1) / steps
            pts += [(xa, zt), (xb, zt)]
            caps.append((xa, xb, zt))
        top = hw + 0.5 + rise + 0.35
        pts += [(-0.55, top), (0.55, top)]
        caps.append((-0.55, 0.55, top))
        full = [(-W, 0.0), (-W - 0.2, 0.0)] + pts + [(-p[0], p[1]) for p in reversed(pts[:-2])] + [(W + 0.2, 0.0), (W, 0.0)]
        outline = pts + [(-p[0], p[1]) for p in reversed(pts[:-2])]
        for off, hint in ((s * D + s * 0.04, (0, s, 0)), (s * D - s * 0.3, (0, -s, 0))):
            x.face([(px, off, pz) for px, pz in outline], BRICK[1] if hint[1] == s else BRICK[2], hint=hint)
        for (ax, az), (bx2, bz) in zip(outline[:-1], outline[1:]):
            if abs(ax - bx2) < 1e-6:
                x.face([(ax, s * D + s * 0.04, az), (bx2, s * D + s * 0.04, bz), (bx2, s * D - s * 0.3, bz), (ax, s * D - s * 0.3, az)], BRICK[3], hint=(ax, 0, 0))
        for xa, xb, zt in caps + [(-b, -a, z) for a, b, z in caps[:-1]]:
            box(x, xa - 0.06, xb + 0.06, s * D - (0.36 if s > 0 else -0.1), s * D + (0.1 if s > 0 else -0.36), zt, zt + 0.14, STONE[1])
        framed(x, s * D + s * 0.04, -0.55, 0.55, hw + 1.2, hw + 2.7, "2F4468", sign=s, cross=True)
        for cx in (-2.2, 2.2) if s < 0 else (-2.2,):
            framed(x, s * D + s * 0.04, cx - 0.6, cx + 0.6, 1.1, 2.7, "2F4468", sign=s, cross=True)
            for e in (-1, 1):
                box(x, cx + e * 0.74 - 0.3 * (e < 0), cx + e * 0.74 + 0.3 * (e > 0), s * D + s * 0.04 - 0.05, s * D + s * 0.04 + 0.05, 1.1, 2.7, "1A5C28")
        if s < 0:
            framed(x, s * D + s * 0.04, -0.55, 0.55, 0.0, 2.3, "1A5C28", sign=s)
    gable_roof(x, 2 * W, 2 * D - 0.7, hw, rise, 0.35, TILE[0], TILE[1], edge=TILE[3])
    for s in (-1, 1):
        for cy in (-3.2, 0.0, 3.2):
            framed(x, s * W, cy - 0.55, cy + 0.55, 1.1, 2.6, "2F4468", axis="x", sign=s, cross=True)
    box(x, 1.4, 2.2, 2.4, 3.2, hw + 1.6, hw + rise + 1.3, BRICK_DK, top=STONE[2], skip=("-z",))
    box(x, 1.5, 2.1, 2.5, 3.1, hw + rise + 1.3, hw + rise + 1.55, IRON, skip=("-z",))
    smoke = mk("MK_SMOKE_house", x.at((1.8, 2.8, hw + rise + 1.7)), parent=root)
    # a shed behind, a hedge, a white gate to the dyke's road
    box(x, -W - 3.4, -W, 1.0, D, -0.6, 2.4, WOOD[2], skip=("-z", "+z"))
    x.face([(-W - 3.8, 0.7, 2.3), (-W, 0.7, 3.3), (-W, D + 0.3, 3.3), (-W - 3.8, D + 0.3, 2.3)], TILE[2], hint=(-0.3, 0, 1))
    rnd = random.Random(5)
    for k in range(9):
        bush(mb, hx - 9.5 + rnd.uniform(-0.3, 0.3), hy - 9.0 + 2.2 * k, height(hx - 9.5, hy - 9.0 + 2.2 * k), 1.3, rnd)
    willow(mb, hx + 4.0, hy - 10.5, height(hx + 4.0, hy - 10.5), 1.2, rnd)
    poplar(mb, hx + 7.5, hy + 8.5, height(hx + 7.5, hy + 8.5), 1.0, rnd)
    poplar(mb, hx - 3.0, hy + 12.0, height(hx - 3.0, hy + 12.0), 0.9, rnd)
    return [mb.build("DECO_%s_house" % N_, parent=root)], [smoke]

# ---------------------------------------------------------------- bridges: a timber footbridge and a brick hump by the field's corners, planks over the side canal, drawbridges on the road

FOOT_XE = round(CANAL_Y0 / math.tan(math.radians(PATHS[1])) + 1.0, 1)
FOOT_XW = round(CANAL_Y0 / math.tan(math.radians(PATHS[2])) - 1.0, 1)

def build_bridges(root):
    mb = MB()
    yc, half = (CANAL_Y0 + CANAL_Y1) / 2, (CANAL_Y1 - CANAL_Y0) / 2 + 1.4
    # the footbridge: an arch of planks between white rails
    cx, w, n = FOOT_XE, 1.3, 12
    zf = lambda y: FLAT + 0.05 + 1.5 * (1.0 - ((y - yc) / half) ** 2)
    ys = [yc - half + 2 * half * k / n for k in range(n + 1)]
    for k in range(n):
        a, b = ys[k], ys[k + 1]
        za, zb = zf(a), zf(b)
        mb.face([(cx - w, a, za), (cx + w, a, za), (cx + w, b, zb), (cx - w, b, zb)], WOOD[k % 3], hint=UP)
        mb.face([(cx - w, a, za - 0.3), (cx + w, a, za - 0.3), (cx + w, b, zb - 0.3), (cx - w, b, zb - 0.3)], WOOD_DK, hint=DOWN)
        for s in (-1, 1):
            mb.face([(cx + s * w, a, za - 0.3), (cx + s * w, b, zb - 0.3), (cx + s * w, b, zb + 0.02), (cx + s * w, a, za + 0.02)], WOOD_MD, hint=(s, 0, 0))
            beam(mb, (cx + s * (w - 0.08), a, za + 1.05), (cx + s * (w - 0.08), b, zb + 1.05), 0.1, WHITE[0], caps=(k == 0, k == n - 1))
            beam(mb, (cx + s * (w - 0.08), a, za + 0.55), (cx + s * (w - 0.08), b, zb + 0.55), 0.06, WHITE[2], caps=(False, False))
            if k % 2 == 0:
                box(mb, cx + s * (w - 0.08) - 0.07, cx + s * (w - 0.08) + 0.07, a - 0.07, a + 0.07, za - 0.1, za + 1.15, WHITE[1], skip=("-z",))
    for s in (-1, 1):
        box(mb, cx + s * (w - 0.08) - 0.07, cx + s * (w - 0.08) + 0.07, ys[-1] - 0.07, ys[-1] + 0.07, zf(ys[-1]) - 0.1, zf(ys[-1]) + 1.15, WHITE[1], skip=("-z",))
        for y in (CANAL_Y0 + 0.3, CANAL_Y1 - 0.3):
            beam(mb, (cx + s * (w - 0.2), y, BED_Z), (cx + s * (w - 0.2), y, zf(y) - 0.1), 0.24, WOOD_XDK, caps=(False, False))

    # the brick hump: one arch, a parapet with a stone coping
    cx, w, n = FOOT_XW, 1.7, 14
    half = (CANAL_Y1 - CANAL_Y0) / 2 + 2.6
    zd = lambda y: FLAT + 0.02 + 1.45 * (1.0 - ((y - yc) / half) ** 2)
    def zi(y):
        t = (y - yc) / 3.7
        return BED_Z if abs(t) >= 1.0 else WATER_Z - 0.3 + 1.55 * math.sqrt(1.0 - t * t)
    ys = sorted({yc - half + 2 * half * k / n for k in range(n + 1)} | {yc - 3.7, yc + 3.7})
    for k in range(len(ys) - 1):
        a, b = ys[k], ys[k + 1]
        za, zb = zd(a), zd(b)
        mb.face([(cx - w, a, za), (cx + w, a, za), (cx + w, b, zb), (cx - w, b, zb)], STONE[k % 3], hint=UP)
        if abs((a + b) / 2 - yc) < 3.7:
            mb.face([(cx - w - 0.3, a, zi(a)), (cx + w + 0.3, a, zi(a)), (cx + w + 0.3, b, zi(b)), (cx - w - 0.3, b, zi(b))], BRICK_DK, hint=DOWN)
        for s in (-1, 1):
            xo = cx + s * (w + 0.3)
            mb.face([(xo, a, zi(a)), (xo, b, zi(b)), (xo, b, zb + 0.75), (xo, a, za + 0.75)], BRICK[k % 4], hint=(s, 0, 0))
            mb.face([(cx + s * w, a, za), (cx + s * w, b, zb), (cx + s * w, b, zb + 0.75), (cx + s * w, a, za + 0.75)], BRICK[(k + 2) % 4], hint=(-s, 0, 0))
            mb.face([(cx + s * w, a, za + 0.75), (cx + s * w, b, zb + 0.75), (xo, b, zb + 0.75), (xo, a, za + 0.75)], STONE[1], hint=UP)
    for y in (ys[0], ys[-1]):
        for s in (-1, 1):
            box(mb, cx + s * (w + 0.15) - 0.3, cx + s * (w + 0.15) + 0.3, y - 0.3, y + 0.3, FLAT - 0.2, zd(y) + 1.1, BRICK[0], top=STONE[1], skip=("-z",))

    # planks over the side canal, behind the mill
    by0, by1, zp = 68.0, 70.2, FLAT + 0.55
    xs = [BRANCH_X0 - 2.6, BRANCH_X0 - 0.4, BRANCH_X1 + 0.4, BRANCH_X1 + 2.6]
    zs = [FLAT, zp, zp, FLAT]
    for k in range(3):
        mb.face([(xs[k], by0, zs[k]), (xs[k + 1], by0, zs[k + 1]), (xs[k + 1], by1, zs[k + 1]), (xs[k], by1, zs[k])], WOOD[k], hint=UP)
        for y, s in ((by0, -1), (by1, 1)):
            mb.face([(xs[k], y, zs[k] - 0.25), (xs[k + 1], y, zs[k + 1] - 0.25), (xs[k + 1], y, zs[k + 1]), (xs[k], y, zs[k])], WOOD_DK, hint=(0, s, 0))
            beam(mb, (xs[k], y, zs[k] + 1.0), (xs[k + 1], y, zs[k + 1] + 1.0), 0.09, WHITE[0])
    mb.face([(xs[1], by0, zp - 0.25), (xs[2], by0, zp - 0.25), (xs[2], by1, zp - 0.25), (xs[1], by1, zp - 0.25)], WOOD_DK, hint=DOWN)
    for k in range(4):
        for y in (by0, by1):
            box(mb, xs[k] - 0.07, xs[k] + 0.07, y - 0.07, y + 0.07, zs[k] - (1.2 if k in (1, 2) else 0.1), zs[k] + 1.1, WHITE[1], skip=("-z",))

    # the drawbridges: a white portal, balance beams with their weight, chains to the deck's far end
    for cx in (ROAD_XE, ROAD_XW):
        w = 2.5
        zdk = FLAT + 0.12
        box(mb, cx - w, cx + w, CANAL_Y0 - 0.6, CANAL_Y1 + 0.6, zdk - 0.3, zdk, WOOD_DK, top=WOOD[0])
        m = 9
        for k in range(m):
            a = CANAL_Y0 - 0.6 + (CANAL_Y1 - CANAL_Y0 + 1.2) * k / m
            if k % 2:
                mb.face([(cx - w + 0.3, a, zdk + 0.01), (cx + w - 0.3, a, zdk + 0.01), (cx + w - 0.3, a + 1.13, zdk + 0.01), (cx - w + 0.3, a + 1.13, zdk + 0.01)], WOOD[1], hint=UP)
        py = CANAL_Y0 + 0.9
        for s in (-1, 1):
            beam(mb, (cx + s * (w + 0.1), py, zdk - 0.3), (cx + s * (w + 0.1), py, 6.6), 0.32, WHITE[0])
            beam(mb, (cx + s * (w + 0.1), py - 2.6, zdk - 0.2), (cx + s * (w + 0.1), py, 4.0), 0.2, WHITE[2], caps=(False, False))
            beam(mb, (cx + s * (w + 0.1), py - 3.3, 6.05), (cx + s * (w + 0.1), py + 6.6, 7.35), 0.3, WHITE[1], tw=0.22)
            beam(mb, (cx + s * (w + 0.1), py + 6.5, 7.3), (cx + s * (w - 0.1), CANAL_Y1 - 0.9, zdk + 0.05), 0.06, IRON, caps=(False, False))
            for a, b in ((CANAL_Y0 - 0.5, CANAL_Y1 + 0.5),):
                beam(mb, (cx + s * (w - 0.1), a, zdk + 0.95), (cx + s * (w - 0.1), b, zdk + 0.95), 0.09, WHITE[0])
                for y in (a, (a + b) / 2 + 2.0, b):
                    beam(mb, (cx + s * (w - 0.1), y, zdk), (cx + s * (w - 0.1), y, zdk + 0.95), 0.09, WHITE[2], caps=(False, False))
        beam(mb, (cx - w - 0.1, py, 6.45), (cx + w + 0.1, py, 6.45), 0.26, WHITE[0])
        box(mb, cx - w - 0.3, cx + w + 0.3, py - 3.9, py - 2.9, 5.55, 6.35, SLATE[2])
    return [mb.build("DECO_%s_bridges" % N_, parent=root)]

def rowboat(mb, M, hull, hull2, inside):
    x = X(mb, M)
    half, wide, deep = 2.5, 0.92, 0.7
    rings = []
    for i in range(9):
        t = -1.0 + 2.0 * i / 8
        w = max(0.07, wide * (1.0 - abs(t) ** 2.6) ** 0.55)
        hg = deep * (0.8 + 0.3 * t * t)
        y = t * half
        rings.append([(-w, y, hg), (-0.8 * w, y, 0.3 * hg), (0.0, y, 0.0), (0.8 * w, y, 0.3 * hg), (w, y, hg), (0.86 * w, y, hg * 0.8), (-0.86 * w, y, hg * 0.8)])
    for k in range(8):
        a, b = rings[k], rings[k + 1]
        c = sum((Vector(p) for p in a + b), Vector()) / (2 * len(a))
        for i in range(len(a)):
            j = (i + 1) % len(a)
            col = inside if i == 5 else WHITE[0] if i in (4, 6) else (hull, hull2)[i in (1, 2)]
            x.face([a[i], a[j], b[j], b[i]], col, away=tuple(c))
    x.face(rings[0], hull, hint=(0, -1, 0))
    x.face(rings[-1], hull, hint=(0, 1, 0))
    return x

def build_boats(root):
    mb = MB()
    rnd = random.Random(88)
    z = WATER_Z - 0.22
    # the flower boat at the quay, loaded to the gunwales
    x = rowboat(mb, place(-7.0, 50.3, z, 86.0), "1A5C28", "266B33", SOIL[0])
    fams = ["red", "yellow", "pink", "white", "orange", "purple"]
    for k in range(6):
        y0 = -1.9 + 0.64 * k
        w = 0.62 if 0 < k < 5 else 0.42
        box(x, -w, w, y0, y0 + 0.6, 0.45, 0.8, LEAF[k % 4], top=TULIPS[fams[k]][0], skip=("-z",))
        for _ in range(7):
            bloom(x, rnd.uniform(-w + 0.1, w - 0.1), rnd.uniform(y0 + 0.08, y0 + 0.52), 0.78, 1.15, fams[k], rnd)
    beam(mb, (-7.0, 50.3 - 0.6, z + 0.75), (-6.0, 48.4, QUAY_TOP + 0.5), 0.04, CREAM[2], caps=(False, False))
    x = rowboat(mb, place(-33.5, 56.4, z, 97.0), "A82A22", "9E402E", WOOD[1])
    box(x, -0.7, 0.7, -0.5, -0.2, 0.42, 0.48, WOOD[0])
    box(x, -0.6, 0.6, 0.9, 1.2, 0.42, 0.48, WOOD[0])
    beam(x, (-0.2, -1.4, 0.56), (0.9, 1.7, 0.62), 0.06, WOOD[2])
    x = rowboat(mb, place(11.6, 78.0, z, 4.0), "24608F", "3380BF", WOOD[1])
    box(x, -0.7, 0.7, -0.2, 0.1, 0.42, 0.48, WOOD[0])
    # ducks
    for dx, dy, turn in ((14.0, 52.6, 20), (15.2, 53.1, 35), (16.0, 52.2, 10), (-22.0, 54.4, 190), (30.5, 55.2, 160), (10.2, 62.0, 80), (-52.0, 53.0, 200), (-53.0, 53.8, 215)):
        d = X(mb, place(dx, dy, WATER_Z, turn))
        col = rnd.choice((WHITE[0], "6B4A2E", "8C7F6B"))
        ball(d, (0, 0, 0.1), 0.26, [col, col, WHITE[2]], n=5, m=3, squash=0.6, sx=1.5)
        box(d, 0.26, 0.44, -0.08, 0.08, 0.22, 0.42, "1A5C28" if col != WHITE[0] else col)
        box(d, 0.44, 0.56, -0.04, 0.04, 0.26, 0.32, "FF8A1F")
    return [mb.build("DECO_%s_boats" % N_, parent=root)]

def build_meadow(root, yards):
    """The banks beyond the canal: willows along the water, poplars up the roads, a paddock and cows by the mill."""
    mb = MB()
    rnd = random.Random(404)
    n = 0
    x = -104.0
    while x < 108.0:
        clear = abs(x - MILL[0]) < 12.5 * MILL_S + 2.0 or BRANCH_X0 - 4 < x < BRANCH_X1 + 4 or abs(x - FOOT_XE) < 4 or abs(x - FOOT_XW) < 4 or abs(x - ROAD_XE) < 6 or abs(x - ROAD_XW) < 6 or abs(x - BARN_AT[0]) < 9
        if not clear:
            willow(mb, x, CANAL_Y1 + 2.2 + rnd.uniform(-0.4, 0.6), FLAT, rnd.uniform(0.85, 1.15), rnd)
            n += 1
        x += rnd.uniform(11.0, 17.0)
    for y in (76.0, 88.0, 104.0, 120.0):
        willow(mb, BRANCH_X1 + 2.4, y + rnd.uniform(-1.5, 1.5), FLAT, rnd.uniform(0.85, 1.1), rnd)
    for rx, side in ((ROAD_XE, 1), (ROAD_XW, -1)):
        y = CANAL_Y1 + 7.0
        while y < 330.0:
            poplar(mb, rx + side * 4.4, y, FLAT - 0.3, rnd.uniform(0.9, 1.15), rnd, far=y > 150)
            y += 9.5
    for k in range(7):
        poplar(mb, BARN_AT[0] - 13.0 + 5.2 * k, YARD_Y - 2.5, FLAT, rnd.uniform(0.9, 1.1), rnd)
    # the paddock: white rails round the mill's meadow, cows
    x0, x1, y0, y1 = MILL_YARD[0] + 1.5, MILL[0] - 12.5 * MILL_S - 1.5, CANAL_Y1 + 6.0, YARD_Y - 4.0
    pts = [(x0, y0), (x1, y0), (x1, y1), (x0, y1), (x0, y0)]
    for (ax, ay), (bx, by) in zip(pts[:-1], pts[1:]):
        m = max(1, int(math.hypot(bx - ax, by - ay) / 3.0))
        for k in range(m):
            px, py = ax + (bx - ax) * k / m, ay + (by - ay) * k / m
            qx, qy = ax + (bx - ax) * (k + 1) / m, ay + (by - ay) * (k + 1) / m
            box(mb, px - 0.07, px + 0.07, py - 0.07, py + 0.07, FLAT - 0.1, FLAT + 1.2, WHITE[0], skip=("-z",))
            for h in (0.55, 1.0):
                beam(mb, (px, py, FLAT + h), (qx, qy, FLAT + h), 0.08, WHITE[2], caps=(False, False), tw=0.05)
    cows = MB()
    for _ in range(5):
        cow(cows, rnd.uniform(x0 + 2, x1 - 2), rnd.uniform(y0 + 2, y1 - 2), FLAT, rnd.uniform(0, 360), rnd)
    for cx, cy in ((54.0, 64.5), (56.5, 69.0), (56.0, 92.0)):
        cow(cows, cx, cy, FLAT, rnd.uniform(0, 360), rnd)
    return [mb.build("DECO_%s_meadow" % N_, parent=root), cows.build("DECO_%s_cows" % N_, parent=root)], n

# ---------------------------------------------------------------- what stands on the field: the roundel and its giant tulip, two island beds, the flower stall, the loaded wagon

def ring_bed(mb, heads, cx, cy, la, lb, turn, fams, rnd, z=0.42):
    """An oval bed inside a brick kerb: rings of tulips, one colour each, and their heads. Returns its outline."""
    M = place(cx, cy, 0.0, turn)
    n = 20
    oval = lambda k: [tuple((M @ Vector((la * k * math.cos(2 * PI * i / n), lb * k * math.sin(2 * PI * i / n), 0)))[:2]) for i in range(n)]
    out = [tuple((M @ Vector(((la + 0.4) * math.cos(2 * PI * i / n), (lb + 0.4) * math.sin(2 * PI * i / n), 0)))[:2]) for i in range(n)]
    inn = oval(1.0)
    for i in range(n):
        j = (i + 1) % n
        col = pick(BRICK, i, 3, int(cx))
        mb.face([(out[i][0], out[i][1], -0.05), (out[j][0], out[j][1], -0.05), (out[j][0], out[j][1], KERB_TOP), (out[i][0], out[i][1], KERB_TOP)], col, hint=(out[i][0] - cx, out[i][1] - cy, 0))
        mb.face([(out[i][0], out[i][1], KERB_TOP), (out[j][0], out[j][1], KERB_TOP), (inn[j][0], inn[j][1], KERB_TOP), (inn[i][0], inn[i][1], KERB_TOP)], STONE[i % 2], hint=UP)
    m = len(fams)
    for b, fam in enumerate(fams):
        k0, k1 = 1.0 - b / m, 1.0 - (b + 1) / m
        a, c = oval(k0), oval(max(k1, 0.0))
        za = z + 0.5 + 0.22 * b
        cols = TULIPS[fam]
        for i in range(n):
            j = (i + 1) % n
            mb.face([(a[i][0], a[i][1], z - 0.1), (a[j][0], a[j][1], z - 0.1), (a[j][0], a[j][1], za - 0.2), (a[i][0], a[i][1], za - 0.2)], LEAF[(i + b) % 4], hint=(a[i][0] - cx, a[i][1] - cy, 0))
            mb.face([(a[i][0], a[i][1], za - 0.2), (a[j][0], a[j][1], za - 0.2), (a[j][0], a[j][1], za), (a[i][0], a[i][1], za)], cols[1], hint=(a[i][0] - cx, a[i][1] - cy, 0))
            top = cols[0] if (i + b) % 3 else cols[2]
            if k1 > 1e-6:
                mb.face([(a[i][0], a[i][1], za), (a[j][0], a[j][1], za), (c[j][0], c[j][1], za), (c[i][0], c[i][1], za)], top, hint=UP)
            else:
                mb.face([(a[i][0], a[i][1], za), (a[j][0], a[j][1], za), (cx, cy, za + 0.12)], top, hint=UP)
            if b < 2:
                f = 0.5 if k1 > 1e-6 else 0.3
                pa, pb = Vector(a[i]).lerp(Vector(c[i]), f), Vector(a[j]).lerp(Vector(c[j]), f)
                cnt = max(1, int((pb - pa).length / 0.42))
                for q in range(cnt):
                    p = pa.lerp(pb, (q + rnd.uniform(0.2, 0.8)) / cnt)
                    bloom(heads, p.x + rnd.uniform(-0.12, 0.12), p.y + rnd.uniform(-0.12, 0.12), za - 0.04 + rnd.uniform(0, 0.1), rnd.uniform(1.0, 1.3), fam, rnd)
    return out

def tulip_mass(x, x0, x1, y0, y1, z0, z1, fam, rnd, heads=0):
    """A boxful of tulips: leaves, the colour on top, a few heads standing out of it."""
    box(x, x0, x1, y0, y1, z0, z1 - 0.1, LEAF[rnd.randrange(4)], skip=("-z", "+z"))
    box(x, x0, x1, y0, y1, z1 - 0.1, z1, TULIPS[fam][1], top=TULIPS[fam][0], skip=("-z",))
    for _ in range(heads):
        bloom(x, rnd.uniform(x0 + 0.08, x1 - 0.08), rnd.uniform(y0 + 0.08, y1 - 0.08), z1 - 0.04, 1.15, fam, rnd)

def crate(x, x0, x1, y0, y1, z0, h, k=0):
    box(x, x0, x1, y0, y1, z0, z0 + h, WOOD[k % 3], top=SOIL[0])
    for z in (z0 + h * 0.3, z0 + h * 0.7):
        box(x, x0 - 0.015, x1 + 0.015, y0 - 0.015, y1 + 0.015, z - 0.035, z + 0.035, WOOD_MD, skip=("+z", "-z"))

def wheel(x, cx, cy, cz, r, rim=IRON, spokes=WOOD[0], n=10, w=0.09):
    """A spoked cart wheel in an X's space, its axle along y."""
    ring = [(cx + r * math.cos(2 * PI * i / n), cz + r * math.sin(2 * PI * i / n)) for i in range(n)]
    for i in range(n):
        (ax, az), (bx, bz) = ring[i], ring[(i + 1) % n]
        beam(x, (ax, cy, az), (bx, cy, bz), 0.1, rim, caps=(False, False), tw=w)
    for i in range(0, n, 2):
        beam(x, (cx, cy, cz), (ring[i][0], cy, ring[i][1]), 0.06, spokes, caps=(False, False))
    beam(x, (cx, cy - w * 0.9, cz), (cx, cy + w * 0.9, cz), 0.2, rim)

def build_on_field(root):
    mb, heads, glow = MB(), MB(), MB()
    rnd = random.Random(1634)
    # the roundel: rings of tulips and a tulip as tall as a house
    out = ring_bed(mb, heads, 0.0, 0.0, ROUNDEL_R, ROUNDEL_R, 0.0, ["red", "yellow", "white", "pink"], rnd)
    obstacle(out)
    stem = [(0.0, 0.0, 1.0), (0.12, 0.05, 2.6), (0.3, 0.1, 4.2), (0.36, 0.12, 5.4)]
    tube(mb, stem, 0.2, 6, LEAF[1], rs=[0.26, 0.22, 0.19, 0.17], cols=[LEAF[0], LEAF[1], LEAF[3]], caps=(False, False))
    cx, cy, zb = 0.36, 0.12, 5.3
    prof = [(0.12, 0.0), (0.7, 0.35), (1.05, 1.0), (1.08, 1.75), (0.86, 2.45)]
    cols = [("FFD933", "F5CC1A"), ("FF8A1F", "F2801A"), ("E63C32", "D62828"), ("D62828", "E61A1A")]
    rings = [[(cx + r * math.cos(PI / 6 + 2 * PI * i / 6), cy + r * math.sin(PI / 6 + 2 * PI * i / 6), zb + z) for i in range(6)] for r, z in prof]
    for k in range(4):
        for i in range(6):
            j = (i + 1) % 6
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], cols[k][i % 2], away=(cx, cy, zb + 1.2))
    for i in range(6):                                              # the petals' tips, and the cup's dark inside
        j = (i + 1) % 6
        a, b = Vector(rings[4][i]), Vector(rings[4][j])
        tip = (a + b) / 2 - Vector(((a.x + b.x) / 2 - cx, (a.y + b.y) / 2 - cy, 0)).normalized() * 0.12 + Vector((0, 0, 0.7))
        mb.face([a, b, tip], "E63C32" if i % 2 else "D62828", away=(cx, cy, zb + 1.2))
        mb.face([a, b, tip - Vector((0, 0, 0.02))], "A82A22", hint=(cx - tip.x, cy - tip.y, 0.3))
        mb.face([a, b, (cx, cy, zb + 1.6)], "7A2024", hint=UP)
    for a, ln, lean in ((0.6, 3.9, 0.9), (3.5, 3.4, 1.1), (2.1, 2.6, 0.8)):          # leaves: long blades folding outward
        ca, sa = math.cos(a), math.sin(a)
        spine = [(0.15 * ca, 0.15 * sa, 1.0), (0.5 * lean * ca, 0.5 * lean * sa, 1.0 + ln * 0.55), (1.5 * lean * ca, 1.5 * lean * sa, 1.0 + ln * 0.95), (2.3 * lean * ca, 2.3 * lean * sa, 1.0 + ln * 0.8)]
        wd = [0.34, 0.5, 0.3, 0.02]
        for k in range(3):
            p0, p1 = Vector(spine[k]), Vector(spine[k + 1])
            s0, s1 = Vector((-sa, ca, 0)) * wd[k], Vector((-sa, ca, 0)) * wd[k + 1]
            fold = Vector((ca, sa, 0.3)) * 0.12
            for sgn in (-1, 1):
                q = [p0, p1, p1 + s1 * sgn + fold, p0 + s0 * sgn + fold]
                mb.face(q, LEAF[(k + (sgn > 0)) % 4], hint=(-ca, -sa, 0.6))
                mb.face([v + Vector((ca, sa, -0.2)) * 0.04 for v in q], LEAF[(k + 2) % 4], hint=(ca, sa, -0.6))

    # the island beds
    marks = []
    for k, (ix, iy, la, lb, turn, what) in enumerate(ISLES):
        out = ring_bed(mb, heads, ix, iy, la, lb, turn, (["purple", "white", "yellow"], ["orange", "pink", "wine"])[k], rnd)
        obstacle(out)
        if what == "willow":
            willow(mb, ix, iy, 0.9, 1.15, rnd)
        else:
            # a signpost: arms pointing the ways out, a lantern on top
            beam(mb, (ix, iy, 0.9), (ix, iy, 4.3), 0.16, WHITE[0], caps=(False, True))
            for q, (a, z) in enumerate(((0.3, 3.5), (2.2, 3.1), (4.0, 2.7))):
                arm = X(mb, place(ix, iy, z, math.degrees(a)))
                col = [WHITE[1], "FFD933", "D62828"][q]
                box(arm, 0.1, 1.5, -0.035, 0.035, -0.15, 0.15, col)
                arm.face([(1.5, -0.035, -0.22), (1.5, -0.035, 0.22), (1.85, -0.035, 0.0)], col, hint=(0, -1, 0))
                arm.face([(1.5, 0.035, -0.22), (1.5, 0.035, 0.22), (1.85, 0.035, 0.0)], col, hint=(0, 1, 0))
            box(glow, ix - 0.17, ix + 0.17, iy - 0.17, iy + 0.17, 4.3, 4.72, WARM, top=WARM2)
            lathe(mb, [(0.34, 4.72), (0.08, 5.0)], 4, [IRON], cx=ix, cy=iy, cap0=IRON, a0=PI / 4)
            marks.append(mk("MK_LAMP_sign", (ix, iy, 4.5), parent=root))

    # the flower stall: a striped awning over tiers of buckets
    sx, sy, st = STALL
    x = X(mb, place(sx, sy, 0.0, st))
    obstacle([x.at(p)[:2] for p in ((-2.5, -1.5, 0), (2.5, -1.5, 0), (2.5, 1.5, 0), (-2.5, 1.5, 0))])
    for px in (-2.3, 2.3):
        for py, top in ((-1.3, 2.5), (1.3, 3.1)):
            beam(x, (px, py, 0.0), (px, py, top), 0.12, WHITE[0], caps=(False, True))
    stripes = 10
    for k in range(stripes):
        a, b = -2.6 + 5.2 * k / stripes, -2.6 + 5.2 * (k + 1) / stripes
        col = "D62828" if k % 2 else WHITE[0]
        x.face([(a, -1.75, 2.42), (b, -1.75, 2.42), (b, 1.5, 3.18), (a, 1.5, 3.18)], col, hint=(0, -0.3, 1))
        x.face([(a, -1.75, 2.38), (b, -1.75, 2.38), (b, 1.5, 3.14), (a, 1.5, 3.14)], "A82A22" if k % 2 else CREAM[2], hint=(0, 0.3, -1))
        x.face([(a, -1.75, 2.42), (b, -1.75, 2.42), ((a + b) / 2, -1.75, 2.02)], col, hint=(0, -1, 0))
        x.face([(a, -1.74, 2.42), (b, -1.74, 2.42), ((a + b) / 2, -1.74, 2.02)], col, hint=(0, 1, 0))
    box(x, -2.3, 2.3, 0.2, 1.3, 0.0, 1.5, WOOD[0], top=WOOD[1], skip=("-z",))
    box(x, -2.3, 2.3, -0.5, 0.2, 0.0, 1.05, WOOD[2], top=WOOD[1], skip=("-z", "+y"))
    box(x, -2.3, 2.3, -1.2, -0.5, 0.0, 0.6, WOOD[0], top=WOOD[1], skip=("-z", "+y"))
    fl = ["red", "yellow", "pink", "white", "purple", "orange", "magenta", "cream", "lilac", "wine"]
    for tier, (py, pz) in enumerate(((0.75, 1.5), (-0.15, 1.05), (-0.85, 0.6))):
        for k in range(7):
            px = -1.95 + 0.65 * k
            fam = fl[(k + tier * 3) % len(fl)]
            lathe(x, [(0.17, pz), (0.24, pz + 0.38)], 6, [STEEL[(k + tier) % 3]], cx=px, cy=py, cap1=LEAF[k % 4])
            ball(x, (px, py, pz + 0.55), 0.26, [LEAF[k % 4], LEAF[(k + 1) % 4], TULIPS[fam][0]], n=5, m=3, squash=0.8)
            for _ in range(4):
                a = rnd.uniform(0, 2 * PI)
                bloom(x, px + 0.14 * math.cos(a), py + 0.14 * math.sin(a), pz + 0.62, 1.1, fam, rnd)

    # the wagon: a farm cart on four spoked wheels, crates of tulips forward, hay aft
    wx, wy, wt = WAGON
    x = X(mb, place(wx, wy, 0.0, wt))
    obstacle([x.at(p)[:2] for p in ((-2.8, -1.25, 0), (2.8, -1.25, 0), (2.8, 1.25, 0), (-2.8, 1.25, 0))])
    box(x, -2.6, 2.6, -0.95, 0.95, 1.0, 1.16, WOOD[2], top=WOOD[0])
    for ax in (-1.7, 1.7):
        beam(x, (ax, -1.1, 0.62), (ax, 1.1, 0.62), 0.12, IRON)
        box(x, ax - 0.12, ax + 0.12, -0.7, 0.7, 0.62, 1.0, WOOD_DK, skip=("+z",))
        for s in (-1, 1):
            wheel(x, ax, s * 1.1, 0.62, 0.62)
    for s in (-1, 1):
        for px in (-2.5, -1.25, 0.0, 1.25, 2.5):
            beam(x, (px, s * 0.95, 1.1), (px, s * 1.05, 2.0), 0.09, WOOD_DK, caps=(False, True))
        for z, off in ((1.5, 1.0), (1.95, 1.05)):
            beam(x, (-2.55, s * off, z), (2.55, s * off, z), 0.1, WOOD[1], tw=0.05)
    beam(x, (2.5, 0, 1.0), (2.75, 0, 2.35), 0.1, WOOD_DK)
    beam(x, (2.75, -0.5, 2.3), (2.75, 0.5, 2.3), 0.08, WOOD_DK)
    fams = ["pink", "yellow", "red", "white", "purple", "orange"]
    for k in range(6):
        cx_, cy_ = 0.45 + 0.75 * (k // 2), -0.45 + 0.9 * (k % 2)
        crate(x, cx_ - 0.34, cx_ + 0.34, cy_ - 0.4, cy_ + 0.4, 1.16, 0.38, k)
        tulip_mass(x, cx_ - 0.3, cx_ + 0.3, cy_ - 0.36, cy_ + 0.36, 1.5, 1.86, fams[k], rnd, heads=6)
    for k, (cx_, cy_, z, t) in enumerate(((-1.9, -0.45, 1.16, 90), (-1.9, 0.45, 1.16, 90), (-0.9, -0.45, 1.16, 90), (-0.9, 0.45, 1.16, 90), (-1.4, 0.0, 1.86, 0), (-1.4, 0.0, 2.56, 90))):
        hay_bale(x, cx_, cy_, z, t, k)
    return [mb.build("DECO_%s_onfield" % N_, parent=root), heads.build("DECO_%s_tulips_field" % N_, parent=root), glow.build("DECO_%s_glow_field" % N_, parent=root)], marks

# ---------------------------------------------------------------- loose props (BRK_<kind>_nn): each its own object standing on the meadow, taller than half a metre so its box reads as an obstacle

def loose_mesh(kind, fam, rnd):
    mb = MB()
    x = X(mb, Matrix.Identity(4))
    if kind == "crate":
        crate(x, -0.45, 0.45, -0.32, 0.32, 0.0, 0.42, rnd.randrange(3))
        tulip_mass(x, -0.4, 0.4, -0.27, 0.27, 0.4, 0.72, fam, rnd, heads=8)
    elif kind == "pot":
        lathe(mb, [(0.3, 0.0), (0.44, 0.52), (0.5, 0.56), (0.5, 0.64), (0.42, 0.64)], 8, [TERRA[0], TERRA[1], TERRA[2], TERRA[1]], cap0=TERRA[1], cap1=SOIL[0])
        ball(mb, (0, 0, 0.84), 0.4, [LEAF[0], LEAF[1], LEAF[2]], n=6, m=3, squash=0.7)
        for k in range(7):
            a = 2 * PI * k / 7
            tulip(mb, 0.24 * math.cos(a) * (k % 2 + 1) / 2, 0.24 * math.sin(a) * (k % 2 + 1) / 2, 0.95, rnd.uniform(0.28, 0.45), fam, rnd, s=1.15)
    elif kind == "bale":
        hay_bale(x, 0.0, 0.0, 0.0)
    elif kind == "churn":
        lathe(mb, [(0.27, 0.0), (0.28, 0.56), (0.18, 0.7), (0.18, 0.8), (0.22, 0.82), (0.22, 0.88)], 8, [STEEL[0], STEEL[1], STEEL[2], STEEL[1], STEEL[0]], cap0=STEEL[1], cap1=STEEL[2])
        for s in (-1, 1):
            box(mb, s * 0.27 - 0.03, s * 0.27 + 0.03, -0.07, 0.07, 0.42, 0.56, STEEL[1])
    elif kind == "fence":
        for px in (-1.0, 1.0):
            box(mb, px - 0.06, px + 0.06, -0.06, 0.06, 0.0, 1.08, WHITE[0], top=WHITE[1])
            box(mb, px - 0.05, px + 0.05, -0.32, 0.32, 0.0, 0.1, WHITE[2])
        for z in (0.34, 0.66, 0.96):
            box(mb, -1.12, 1.12, -0.035, 0.035, z - 0.06, z + 0.06, WHITE[1])
        beam(mb, (-0.95, 0.05, 0.3), (0.95, 0.05, 0.95), 0.1, WHITE[2], tw=0.03, caps=(False, False))
    elif kind == "barrow":
        loft(mb, [[(-0.35, -0.25, 0.38), (0.45, -0.3, 0.38), (0.45, 0.3, 0.38), (-0.35, 0.25, 0.38)], [(-0.55, -0.36, 0.72), (0.7, -0.4, 0.72), (0.7, 0.4, 0.72), (-0.55, 0.36, 0.72)]], ["3FAF5B"], cap0="1A8C40")
        tulip_mass(x, -0.45, 0.6, -0.3, 0.3, 0.62, 0.86, fam, rnd, heads=9)
        wheel(x, 0.82, 0.0, 0.24, 0.24, n=8, w=0.08)
        for s in (-1, 1):
            beam(mb, (0.82, s * 0.1, 0.24), (-1.15, s * 0.34, 0.62), 0.05, WOOD_DK)
            beam(mb, (-0.4, s * 0.28, 0.42), (-0.48, s * 0.3, 0.03), 0.05, IRON)
    elif kind == "cart":
        box(mb, -1.0, 1.0, -0.55, 0.55, 0.62, 0.72, WOOD[2], top=WOOD[0])
        for s in (-1, 1):
            wheel(x, 0.1, s * 0.66, 0.5, 0.5)
            box(mb, -1.0, 1.0, s * 0.55 - 0.03, s * 0.55 + 0.03, 0.72, 0.94, WOOD[1])
            beam(mb, (-1.0, s * 0.45, 0.68), (-1.85, s * 0.45, 0.9), 0.06, WOOD_DK)
        beam(mb, (0.1, -0.66, 0.5), (0.1, 0.66, 0.5), 0.08, IRON)
        beam(mb, (-1.85, -0.5, 0.9), (-1.85, 0.5, 0.9), 0.06, WOOD_DK)
        beam(mb, (-0.85, 0, 0.62), (-0.95, 0, 0.04), 0.07, WOOD_DK)
        beam(mb, (0.9, 0, 0.62), (0.95, 0, 0.04), 0.07, WOOD_DK)
        for k, f2 in enumerate((fam, rnd.choice(SEQ), rnd.choice(SEQ))):
            tulip_mass(x, -0.92 + 0.63 * k, -0.37 + 0.63 * k, -0.48, 0.48, 0.72, 1.12 + 0.06 * (k % 2), f2, rnd, heads=9)
    elif kind == "bike":
        bicycle(x, TULIPS[fam][0] if fam not in ("white", "cream", "lilac") else "24608F", rnd, basket=fam)
        beam(mb, (-0.2, 0.0, 0.3), (-0.3, 0.28, 0.03), 0.04, IRON)
    return mb

def build_loose(root):
    rnd = random.Random(909)
    out, counts = [], {}
    for kind, px, py, turn, fam in LOOSE_AT:
        if kind in ("pot", "churn"):
            turn = rnd.uniform(0, 360)
        counts[kind] = counts.get(kind, 0) + 1
        mb = loose_mesh(kind, fam or "red", rnd)
        ob = mb.build("BRK_%s_%02d" % (kind, counts[kind]), loc=(px, py, 0.0), parent=root)
        ob.rotation_euler = (0.0, 0.0, math.radians(turn))
        ob.data.transform(Matrix.Translation((0.0, 0.0, -min(v.co.z for v in ob.data.vertices))))      # standing on the meadow, nothing under it
        vs = [v.co for v in ob.data.vertices]
        x0, x1, y0, y1, z1 = min(v.x for v in vs), max(v.x for v in vs), min(v.y for v in vs), max(v.y for v in vs), max(v.z for v in vs)
        assert z1 > 0.55, "%s is only %.2f tall" % (ob.name, z1)
        M = place(px, py, 0.0, turn)
        LOOSE.append((ob.name, [tuple((M @ Vector(p))[:2]) for p in ((x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0))], round(z1, 2)))
        out.append(ob)
    return out, counts

# ---------------------------------------------------------------- far off: poplars along the lanes, farms, mills and a village with its church; clouds

def build_distance(root, grid):
    mb, clouds = MB(), MB()
    rnd = random.Random(2718)
    xs, ys = grid
    n = 0
    def clear(x, y):
        return not (abs(x) < CORE + 6 and -CORE - 6 < y < YARD_Y + 30) and not (BRANCH_X0 - 6 < x < BRANCH_X1 + 6 and y > 0) and abs(y - (CANAL_Y0 + CANAL_Y1) / 2) > 10
    # poplars along some of the lanes between the fields
    for k, lx in enumerate(xs[1:-1]):
        if abs(lx) > 500 or k % 2 or lx in (ROAD_XE, ROAD_XW):
            continue
        y = -470.0 + rnd.uniform(0, 30)
        while y < 500.0:
            if clear(lx, y) and rnd.random() < 0.8:
                poplar(mb, lx, y, FLAT - 0.3, rnd.uniform(0.9, 1.25), rnd, far=True)
                n += 1
            y += rnd.uniform(20.0, 28.0)
    for k, ly in enumerate(ys[1:-1]):
        if abs(ly) > 500 or k % 2 == 0 or abs(ly) < CORE + 1:
            continue
        x = -470.0 + rnd.uniform(0, 30)
        while x < 500.0:
            if clear(x, ly) and rnd.random() < 0.8:
                poplar(mb, x, ly, FLAT - 0.3, rnd.uniform(0.9, 1.25), rnd, far=True)
                n += 1
            x += rnd.uniform(20.0, 28.0)
    def farm(cx, cy, turn, s=1.0):
        x = X(mb, place(cx, cy, FLAT, turn))
        box(x, -5 * s, 5 * s, -4 * s, 4 * s, -0.4, 3.6 * s, rnd.choice((BRICK[0], CREAM[1], BRICK[1])), skip=("-z", "+z"))
        for e in (-1, 1):
            x.face([(-5 * s, e * 4 * s, 3.6 * s), (5 * s, e * 4 * s, 3.6 * s), (0, e * 4 * s, 7.6 * s)], BRICK[2], hint=(0, e, 0))
        gable_roof(x, 10 * s, 8 * s, 3.6 * s, 4.0 * s, 0.4, rnd.choice(TILE), TILE[1], th=0.2)
        x2 = X(mb, place(cx, cy, FLAT, turn) @ Matrix.Translation((11.5 * s, 0, 0)) @ Matrix.Rotation(PI / 2, 4, "Z"))
        box(x2, -5 * s, 5 * s, -4.5 * s, 4.5 * s, -0.4, 4.2 * s, rnd.choice((BARN[0], WOOD[2], "1A5C28")), skip=("-z", "+z"))
        for e in (-1, 1):
            x2.face([(-5 * s, e * 4.5 * s, 4.2 * s), (5 * s, e * 4.5 * s, 4.2 * s), (0, e * 4.5 * s, 8.4 * s)], BARN[1], hint=(0, e, 0))
        gable_roof(x2, 10 * s, 9 * s, 4.2 * s, 4.2 * s, 0.4, SLATE[0], SLATE[1], th=0.2)
        for _ in range(4):
            a = rnd.uniform(0, 2 * PI)
            poplar(mb, cx + 19 * math.cos(a), cy + 19 * math.sin(a), FLAT - 0.3, rnd.uniform(0.8, 1.1), rnd, far=True)
    def far_mill(cx, cy, s, turn):
        x = X(mb, place(cx, cy, FLAT, turn))
        lathe(x, [(4.6 * s, -0.3), (2.6 * s, 13.0 * s)], 6, [rnd.choice((THATCH[0], CREAM[1], BRICK[1]))], a0=PI / 6)
        lathe(x, [(2.9 * s, 13.0 * s), (2.4 * s, 14.6 * s), (0.6 * s, 15.8 * s)], 6, [CAP[0], CAP[1]], a0=PI / 6)
        for q in range(4):
            phi = math.radians(20.0 + 90.0 * q)
            u, v = Vector((math.cos(phi), 0, math.sin(phi))), Vector((-math.sin(phi), 0, math.cos(phi)))
            h = Vector((0, -3.3 * s, 14.2 * s))
            for sgn in (-1, 1):
                x.face([h + u * 1.0 * s, h + u * 10.5 * s, h + u * 10.5 * s + v * 1.9 * s, h + u * 1.0 * s + v * 1.9 * s], CREAM[2] if sgn < 0 else WOOD_MD, hint=(0, sgn, 0))
    for cx, cy, t in ((-215.0, 150.0, 20), (190.0, 215.0, -30), (255.0, -60.0, 80), (-240.0, -110.0, 10), (60.0, -235.0, 0), (-90.0, 290.0, 40), (330.0, 330.0, 0), (-400.0, 60.0, 60),
                      (120.0, 420.0, 15), (-330.0, 380.0, 0), (420.0, 120.0, 30), (-150.0, -330.0, 0), (300.0, -300.0, 45)):
        farm(cx, cy, t, rnd.uniform(0.9, 1.2))
    for cx, cy, s, t in ((-150.0, 205.0, 1.25, 15), (150.0, 300.0, 1.4, -25), (-330.0, -40.0, 1.5, 70), (240.0, 75.0, 1.2, -60), (-60.0, 520.0, 1.9, 0), (360.0, 520.0, 1.9, -20), (-470.0, 300.0, 1.8, 30)):
        far_mill(cx, cy, s, t)
    # the village: roofs in a huddle about a church
    vx, vy = 40.0, 400.0
    for _ in range(26):
        a, d = rnd.uniform(0, 2 * PI), rnd.uniform(14, 70)
        x = X(mb, place(vx + d * math.cos(a) * 1.5, vy + d * math.sin(a) * 0.7, FLAT, rnd.choice((0, 90, 15, 75))))
        w, dp, hh = rnd.uniform(6, 9), rnd.uniform(8, 13), rnd.uniform(4, 7)
        box(x, -w / 2, w / 2, -dp / 2, dp / 2, -0.4, hh, rnd.choice((BRICK[0], BRICK[1], CREAM[0], CREAM[2], BRICK[4])), skip=("-z", "+z"))
        for e in (-1, 1):
            x.face([(-w / 2, e * dp / 2, hh), (w / 2, e * dp / 2, hh), (0, e * dp / 2, hh + w * 0.55)], BRICK[2], hint=(0, e, 0))
        gable_roof(x, w, dp, hh, w * 0.55, 0.3, rnd.choice(TILE + SLATE[:1]), TILE[1], th=0.2)
    x = X(mb, place(vx, vy, FLAT, 0))
    box(x, -7, 7, -14, 14, -0.4, 11, CREAM[2], skip=("-z", "+z"))
    for e in (-1, 1):
        x.face([(-7, e * 14, 11), (7, e * 14, 11), (0, e * 14, 19)], CREAM[1], hint=(0, e, 0))
    gable_roof(x, 14, 28, 11, 8, 0.4, SLATE[0], SLATE[1], th=0.3)
    box(x, -4.5, 4.5, -23, -14, -0.4, 28, CREAM[1], skip=("-z",))
    lathe(x, [(6.2, 28.0), (2.2, 34.0), (0.2, 56.0)], 4, [SLATE[0], SLATE[2]], cx=0, cy=-18.5, a0=PI / 4)

    # clouds: flat-footed heaps, far out and high
    n_cl = 0
    for k in range(17):
        a = 2 * PI * k / 17 + rnd.uniform(-0.12, 0.12)
        d, z, s = rnd.uniform(520, 900), rnd.uniform(120, 260), rnd.uniform(34, 70)
        cx, cy = d * math.cos(a), d * math.sin(a)
        tx, ty = -math.sin(a), math.cos(a)
        for q in range(rnd.randint(4, 6)):
            off, r = (q - 2.2) * s * 0.62 + rnd.uniform(-0.1, 0.1) * s, s * rnd.uniform(0.55, 1.0) * (1.0 - 0.13 * abs(q - 2.2))
            px, py = cx + tx * off, cy + ty * off
            lathe(clouds, [(r * 0.86, z), (r, z + r * 0.16), (r * 0.82, z + r * 0.5), (r * 0.42, z + r * 0.74)], 7, [CLOUD_SH[0], CLOUD[q % 4], CLOUD[(q + 1) % 4]],
                  cx=px, cy=py, cap0=CLOUD_SH[1], cap1=CLOUD[1], a0=rnd.uniform(0, PI), sx=1.0 + 0.3 * abs(tx), sy=1.0 + 0.3 * abs(ty))
        n_cl += 1
    return [mb.build("DECO_%s_distance" % N_, parent=root), clouds.build("DECO_%s_clouds" % N_, parent=root)], n, n_cl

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
    """The least room round PaintMode.SpawnPose's ring (any angle: its own obstacles can turn a start on), from standing things and from loose ones."""
    ring = [(SPAWN_R * math.sin(math.radians(a)), SPAWN_R * math.cos(math.radians(a))) for a in range(0, 360, 2)]
    return min(foot_dist(x, y) for x, y in ring), min(poly_dist(x, y, poly) for x, y in ring for _, poly, _ in LOOSE)

def loose_checks(rows):
    """The builders' mask check, for the loose props: none off the field, in a solid cell or in something standing; no open cell more than 23 / 36 under them."""
    worst, bad = 0, []
    for name, poly, _ in LOOSE:
        for x, y in poly + [(sum(p[0] for p in poly) / 4, sum(p[1] for p in poly) / 4)]:
            if field_sd(x, y) > -0.6 or any(poly_dist(x, y, f) < 0.3 for f in FOOT):
                bad.append(name)
                break
    for cz in range(CELLS):
        for cx in range(CELLS):
            bx, by = H - CELL * (cx + 0.5), H - CELL * (cz + 0.5)
            cnt = sum(1 for i in range(6) for j in range(6) if any(in_poly(bx - 1.25 + 0.5 * i, by - 1.25 + 0.5 * j, poly) for _, poly, _ in LOOSE))
            if cnt and rows[cz][cx] == "#":
                bad.append("cell %d,%d" % (cx, cz))
            worst = max(worst, cnt)
    return worst, sorted(set(bad))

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
    COLB = MB()
    # the whole outline inside the paint square, and well outside the ring the cars start on
    assert all(max(abs(x), abs(y)) <= SHORE_MAX + 1e-6 and y <= QUAY_Y + 1e-6 for x, y in SHORE), "the outline leaves the paint square or crosses the quay"
    assert min(math.hypot(x, y) for x, y in SHORE) > SPAWN_R + 7.0, "the edge comes too near the starts"
    objs = []
    objs.append(build_floor(root))
    objs += build_colliders(root)
    objs.append(build_paint_layer(root))
    terrain, n_terrain = build_terrain(root)
    objs.append(terrain)
    objs.append(build_kerb(root))
    o, n_rows, n_heads = build_rows(root)
    objs += o
    o, lamps = build_canal(root)
    objs += o
    o, n_parcels, n_stripes, yards, grid = build_far(root)
    objs += o
    o, n_poplars = build_dyke(root)
    objs += o
    o, mill_marks = build_mill(root)
    objs += o
    objs += build_barn(root)
    o, smoke = build_house(root)
    objs += o
    objs += build_bridges(root)
    objs += build_boats(root)
    o, n_willows = build_meadow(root, yards)
    objs += o
    o, field_marks = build_on_field(root)
    objs += o
    loose, loose_counts = build_loose(root)
    objs += loose
    o, n_far_trees, n_clouds = build_distance(root, grid)
    objs += o
    objs.append(COLB.build("COL_%s_obstacles" % N_, parent=root))
    assert not L._P["new"], "palette untouched"

    rows, solid, soft = write_mask()
    room, loose_room = spawn_clearance()
    assert room > 4.0, "an obstacle on the spawn ring (%.1f m)" % room
    ring = [(SPAWN_R * math.sin(math.radians(a)), SPAWN_R * math.cos(math.radians(a))) for a in range(0, 360, 2)]
    near = [(n, round(min(poly_dist(x, y, poly) for x, y in ring), 1)) for n, poly, _ in LOOSE if min(poly_dist(x, y, poly) for x, y in ring) <= 4.5]
    assert not near, "loose props too near the spawn ring: %s" % near
    n_open, cut_off, narrow = mask_checks(rows)
    assert not cut_off, "cells no car can reach: %s" % cut_off
    worst, bad = loose_checks(rows)
    print("LOOSE CHECK", worst, bad)
    assert not bad, "loose props badly placed: %s" % bad
    assert worst <= 23, "a cell is %d / 36 under loose props" % worst
    assert all(rows[cz][cx] == "#" for cz in range(CELLS) for cx in range(CELLS) if H - CELL * (cz + 1) >= QUAY_Y - 1e-6), "a paintable cell over the water"
    area = 0.5 * sum(SHORE[i][0] * SHORE[(i + 1) % SHORE_N][1] - SHORE[(i + 1) % SHORE_N][0] * SHORE[i][1] for i in range(SHORE_N))

    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    per, total = L.stats()
    export_fbx(OUT_FBX)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
    rep = dict(fbx=OUT_FBX, tris_total=total, per_object=per, floor_picture=dict(path=OUT_FLOOR, pixels=FLOOR_N), paint_layer=dict(name="PAINT_Layer_%s" % N_, z=0.02, x=[-H, H], y=[-H, QUAY_Y + 0.2]),
               mask=dict(path=OUT_MASK, solid=solid, no_bomb=soft, rows=rows, paintable=n_open, paintable_share=round(n_open / (CELLS * CELLS), 3), unreachable=len(cut_off), narrow=narrow),
               field=dict(area=round(area), share_of_square=round(area / (4 * H * H), 3), nearest_edge=round(min(math.hypot(x, y) for x, y in SHORE), 1), quay_x=[round(QUAY_X0, 2), round(QUAY_X1, 2)], quay_y=QUAY_Y),
               spawn_ring_clearance=round(room, 2), spawn_ring_clearance_loose=round(loose_room, 2),
               loose=dict(counts=loose_counts, most_of_a_cell=worst, props=[(n, [[round(v, 2) for v in p] for p in poly], h) for n, poly, h in LOOSE]),
               sun=dict(elevation=47.0, blender_azimuth=38.0, unity_euler=[47.0, 218.0, 0.0]), water=dict(z=WATER_Z, bed=BED_Z, canal_y=[CANAL_Y0, CANAL_Y1], branch_x=[BRANCH_X0, BRANCH_X1]),
               counts=dict(terrain_tris=n_terrain, row_segments=n_rows, tulip_heads=n_heads, parcels=n_parcels, stripes=n_stripes, poplars=n_poplars, willows=n_willows, far_trees=n_far_trees, clouds=n_clouds),
               bridges=dict(foot_east=FOOT_XE, hump_west=FOOT_XW, draw=[ROAD_XE, ROAD_XW]), mill=dict(at=MILL, scale=MILL_S, hub=[round(v, 2) for v in mill_marks[0].location]),
               objects=[x.name for x in objs], markers=[o.name for o in bpy.data.objects if o.name.startswith("MK_")])
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("TRIS", total, "TERRAIN", n_terrain, "ROWS", n_rows, "HEADS", n_heads, "PARCELS", n_parcels, n_stripes, "POPLARS", n_poplars, "WILLOWS", n_willows, "FAR TREES", n_far_trees,
          "MASK solid", solid, "no-bomb", soft, "SPAWN ROOM %.1f / %.1f" % (room, loose_room), "PAINTABLE", n_open, "%.1f%%" % (100.0 * n_open / (CELLS * CELLS)),
          "UNREACHABLE", len(cut_off), "NARROW", len(narrow), narrow[:12], "FIELD %.0f m2" % area, "LOOSE", loose_counts, "MOST OF A CELL", worst)
    for k, v in sorted(per.items(), key=lambda kv: -kv[1])[:26]:
        print("  %-36s %d" % (k, v))
    for r in rows:
        print("MASK", r)
    print("REPORT", OUT_REPORT)

main()
