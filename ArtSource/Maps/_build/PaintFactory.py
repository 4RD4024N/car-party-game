# Boya Fabrikası (PAINT WAR): a paint factory hall, the modelled scene of PaintMode's arena 4 (Map_Paint_Factory)
# whole-scene model PaintFactory.fbx, root ARENA_PaintFactory at the floor centre; Blender (x, y, z) is Unity (-x, z, -y)
# play floor: 120 x 120 m (40 x 40 cells of 3 m), top at z = 0, cars held in by COL_ walls on its edge; the docks round it carry the show
# prefixes (PrototypeBuilder.SetupPrefixedObjects + PrototypeBuilder.PaintFactory.cs): SOLID_ collider, COL_ collider only, DECO_ look only,
#   BRK_ loose props, MK_ markers, PAINT_Layer the see-through paint layer (planar UVs over the floor, 2 cm up);
#   name parts: _shell_ no shadows, _glow_ emissive, _gloss_ wet paint, _spinX/Y/Z_ turning, _rays vertex-alpha light shafts
# also writes the floor's picture Assets/_Game/Art/Arenas/PaintFactory_Floor.png (the sheet DECO_PaintFactory_floor carries it, in the paint layer's UVs)
# and Assets/_Game/Resources/PaintMaps/PaintFactoryMask.txt (40 lines: '.' paint, '#' solid, 'b' paint but no bombs) from the obstacles' footprints
# usage: blender -b --factory-startup --python ArtSource/Maps/_build/PaintFactory.py
import sys, os, math, random, json, zlib, struct
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy, bmesh
from mathutils import Vector, Matrix
import arena_lib as L
from arena_lib import MB, mk

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "PaintFactory.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "PaintFactory.blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "PaintFactory_report.json")
OUT_MASK = os.path.join(BASE, "Assets", "_Game", "Resources", "PaintMaps", "PaintFactoryMask.txt")
OUT_FLOOR = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "PaintFactory_Floor.png")

# existing palette cells only: the shared city palette is full and stays untouched
_orig_cell_of = L.cell_of
def _strict_cell_of(hexstr):
    c = _orig_cell_of(hexstr)
    if L._P["new"]:
        raise RuntimeError("colour %s is not a palette cell" % hexstr)
    return c
L.cell_of = _strict_cell_of

UP, DOWN = (0, 0, 1), (0, 0, -1)
RND = random.Random(4104)
PI = math.pi
N_ = "PaintFactory"

H = 60.0          # half the play square
CELLS, CELL = 40, 3.0
WALL = 78.0       # the hall's inner wall faces
DOCK_Z = 1.4      # dock top
EAVE, RIDGE = 30.0, 38.0
TOOTH = 26.0      # sawtooth span (6 teeth along y)
TEETH = [-WALL + TOOTH * k for k in range(6)]
SUN_EL = math.radians(55.0)  # light through the sawtooth glazing travels +y and down
SPAWN_R = 37.2    # PaintStudioArena.SpawnPose: half * 0.62

CONC_A, CONC_B, CONC_C, CONC_DK, CONC_LT, JOINT = "9E9E98", "9A9A94", "9E9C94", "8E8E88", "B8B8B2", "7A7C74"
LINE_Y, LINE_W = "D8C68A", "D9D9D3"
DOCK_A, DOCK_B, DOCK_FACE, WALK = "8E8D86", "8A8A85", "7A7C74", "5F7A6B"
HAZ_Y, HAZ_K = "D9AD33", "3A3D44"
BRICK_A, BRICK_B, BRICK_C, BRICK_DK = "9C4F32", "8F4230", "A6402F", "7A3E30"
DADO, CREAM = "4A5560", "D0CFC8"
STEEL, STEEL_LT, STEEL_DK, STEEL_XDK = "8F979F", "B6BDC4", "5A5F66", "2B2D33"
TEAL, TEAL_DK = "5F7A6B", "4E5E48"
CRANE_Y, SAFE_Y = "F2C230", "E8C547"
TIN, TIN_LT, TIN_DK = "C9CDD2", "E6E6EA", "8F979F"
ROOF_A, ROOF_B, ROOF_TOP = "5E4A38", "5A4332", "62666C"
WOOD, WOOD_DK = "B07A45", "8A6A2E"
WARM, WARM2 = "FFE9A8", "FFE27A"
SKY_PANES = ["D2FCFF", "BFEAFA", "BFF3FF", "D2FCFF", "BFEAFA", "A9C9E8"]
SUN_PANES = ["F4ECD8", "F2F2ED", "EFEFEA", "F4ECD8"]
# paint: main, light, dark
PAINTS = {
    "magenta": ("F2268C", "FF73B3", "6E2330"),
    "yellow": ("FFD933", "FFE27A", "D9AD33"),
    "cyan": ("22E6FF", "9FF3FF", "58A6B8"),
    "green": ("3FAF5B", "59FF73", "1A8C40"),
    "orange": ("FF8A1F", "F6C9A8", "C9661A"),
    "blue": ("2878F0", "4D99FF", "1F47B8"),
    "purple": ("7A3CFF", "B859FF", "40335A"),
    "red": ("E61A1A", "E63C32", "A82A22"),
    "white": ("EDEDEB", "F2F2ED", "C9CCCF"),
}
RAINBOW = ["red", "orange", "yellow", "green", "cyan", "blue", "purple", "magenta"]
# the colour chart's hues round the wheel: tint, paint, shade
SWATCHES = [("F0B8C0", "E61A1A", "A82A22"), ("F6C9A8", "FF591A", "9E402E"), ("F6C9A8", "FF8A1F", "C9661A"), ("FFE9A8", "F2C230", "C99A12"),
            ("FFE27A", "FFD933", "D9AD33"), ("C8D88A", "8FC35A", "5E6B3C"), ("A8FFB8", "59FF73", "2E9E45"), ("78B35E", "3FAF5B", "1A5C28"),
            ("9FF3FF", "4AA58E", "5F7A6B"), ("D2FCFF", "33F2FF", "58A6B8"), ("BFEAFA", "5CC8F2", "3380BF"), ("A8D0FF", "4D99FF", "1C56AA"),
            ("8FB4D9", "2878F0", "1F47B8"), ("CDB7E6", "7A3CFF", "40335A"), ("E0C2FF", "B859FF", "7A4FC9"), ("FF73B3", "F2268C", "6E2330")]

# ---------------------------------------------------------------- layout (Blender metres about the floor's middle)
# on the play floor: four mixing tubs inside the spawn ring and four frozen spills in the corners; everything else stands on the docks or hangs
TUB_R = 4.0
TUBS = [(19.5, 19.5, "orange"), (19.5, -19.5, "red"), (-19.5, 19.5, "blue"), (-19.5, -19.5, "purple")]
CORNERS = [(1, 1, "magenta"), (-1, 1, "cyan"), (-1, -1, "yellow"), (1, -1, "green")]
POOL_C, POOL_R = 55.4, 8.4
HATCHES = [(-59.25, -55.25, s - 4.0, s + 4.0) for s in (-19.5, 19.5)]
SPATTER = [(x, y, TUB_R, p) for x, y, p in TUBS] + [(sx * POOL_C, sy * POOL_C, POOL_R, p) for sx, sy, p in CORNERS]
RAIL_N = [(-50.0, 50.0)]
RAIL_S = [(-50.0, 50.0)]
RAIL_E = [(-50.0, 50.0)]
RAIL_W = [(-39.5, -25.5), (-13.5, 13.5), (25.5, 39.5)]
TANKS = [(39.0, "yellow"), (26.0, "orange"), (13.0, "red"), (-13.0, "purple"), (-26.0, "blue"), (-39.0, "green")]
TANK_Y, TANK_R = 70.6, 3.6
PIPE_Z = 28.6
BELT_Y, BELT_Z, BELT_X = (-66.4, -70.6), 2.9, 43.0
CRANE_AT = (6.0, -8.0)

# ---------------------------------------------------------------- helpers

class X:
    """A mesh builder seen through a transform: the same face() as MB, in the part's own space."""
    def __init__(self, mb, M):
        self.mb, self.M, self.R = mb, M, M.to_3x3()
    def face(self, pts, col, hint=None, away=None):
        P = [self.M @ Vector(p) for p in pts]
        return self.mb.face(P, col, hint=tuple(self.R @ Vector(hint)) if hint is not None else None,
                            away=tuple(self.M @ Vector(away)) if away is not None else None)

def circle(n, r, cx=0.0, cy=0.0, a0=0.0):
    return [(cx + r * math.cos(a0 + 2 * PI * i / n), cy + r * math.sin(a0 + 2 * PI * i / n)) for i in range(n)]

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
            # the band's normal: the profile's tangent (dr, dz) turned a quarter, so a profile drawn bottom to top faces out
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

def bend(pts, rad, seg=3):
    """Rounds a polyline's corners with small arcs (rad from the corner)."""
    P = [Vector(p) for p in pts]
    out = [P[0]]
    for i in range(1, len(P) - 1):
        a, b, c = P[i - 1], P[i], P[i + 1]
        r = min(rad, (b - a).length * 0.45, (c - b).length * 0.45)
        p0, p1 = b + (a - b).normalized() * r, b + (c - b).normalized() * r
        for k in range(seg + 1):
            t = k / seg
            out.append((1 - t) * (1 - t) * p0 + 2 * t * (1 - t) * b + t * t * p1)
    out.append(P[-1])
    return out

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

def blob_fn(rnd, lobes=5, rough=0.22):
    """Star-shaped outline factor: f(angle) about 1."""
    ks = [(k, rnd.uniform(0, 2 * PI), rnd.uniform(0.3, 1.0) * rough / (1 + 0.5 * i)) for i, k in enumerate(rnd.sample(range(2, 9), lobes))]
    def f(a):
        return 1.0 + sum(amp * math.cos(k * a + ph) for k, ph, amp in ks)
    return f

# obstacles standing on the play floor: the mask's footprints
FOOT = []  # ("c", cx, cy, r) | ("p", [(x, y)...])

def foot_circle(cx, cy, r):
    FOOT.append(("c", cx, cy, r))

def foot_poly(poly):
    FOOT.append(("p", [tuple(p[:2]) for p in poly]))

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
    """Distance from a point to the nearest obstacle (0 inside one)."""
    best = 1e9
    for f in FOOT:
        if f[0] == "c":
            d = max(0.0, math.hypot(x - f[1], y - f[2]) - f[3])
        else:
            poly = f[1]
            if in_poly(x, y, poly):
                d = 0.0
            else:
                d = min(seg_dist(x, y, poly[i], poly[(i + 1) % len(poly)]) for i in range(len(poly)))
        best = min(best, d)
    return best

# ---------------------------------------------------------------- the floor: one painted picture on a plain sheet, nothing overlaid, so nothing z-fights
# under the paint layer. Every stain, line and joint is laid by its distance to a pixel's middle, so its edge is soft at any range
# (as an in-plane raster of 0.25 m rectangles in palette cells, the old splatters and the worn lines showed their steps).

FLOOR_N = 2048
FPX = 2 * H / FLOOR_N

def rgb(hexstr):
    return np.array([int(hexstr[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], np.float32)

def nhash(i, j, seed):
    n = (i * 374761393 + j * 668265263 + seed * 982451653) & 0xffffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff
    return ((n ^ (n >> 16)) & 0xffff).astype(np.float32) / 65535.0

def nnoise(x, y, seed=0):
    """vnoise over arrays."""
    xf, yf = np.floor(x), np.floor(y)
    fx, fy = x - xf, y - yf
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    xi, yi = xf.astype(np.int64), yf.astype(np.int64)
    a, b, c, d = nhash(xi, yi, seed), nhash(xi + 1, yi, seed), nhash(xi, yi + 1, seed), nhash(xi + 1, yi + 1, seed)
    return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy

def nstep(a, b, v):
    t = np.clip((v - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)

class Floor:
    """The floor's picture: a row a line of y from -H (the picture's top, v = 1), a column a line of x from +H (u = 0): the paint layer's UVs."""
    def __init__(self):
        c = (np.arange(FLOOR_N, dtype=np.float32) + 0.5) * FPX
        self.x, self.y = H - c, -H + c
        self.img = np.zeros((FLOOR_N, FLOOR_N, 3), np.float32)

    def win(self, x0, x1, y0, y1, room=0.5):
        i0, i1 = max(0, int(math.floor((H - x1 - room) / FPX))), min(FLOOR_N, int(math.ceil((H - x0 + room) / FPX)))
        j0, j1 = max(0, int(math.floor((y0 - room + H) / FPX))), min(FLOOR_N, int(math.ceil((y1 + room + H) / FPX)))
        if i1 <= i0 or j1 <= j0:
            return None
        X, Y = np.meshgrid(self.x[i0:i1], self.y[j0:j1])
        return (slice(j0, j1), slice(i0, i1)), X, Y

    def lay(self, sl, col, alpha):
        part = self.img[sl]
        part += (rgb(col) - part) * alpha[..., None]

    @staticmethod
    def cover(d, soft=0.0):
        """How much of a pixel a shape covers, from its signed distance in metres (inside negative): a pixel of blur, and `soft` metres of bleed."""
        w = FPX * 0.75 + soft
        t = np.clip(0.5 - d / (2 * w), 0.0, 1.0)
        return t * t * (3 - 2 * t)

    def fill(self, x0, x1, y0, y1, col):
        w = self.win(x0, x1, y0, y1, 0.0)
        if w:
            self.img[w[0]] = rgb(col)

    def rect(self, x0, x1, y0, y1, col, k=1.0, wear=None, soft=0.0):
        w = self.win(x0, x1, y0, y1)
        if not w:
            return
        sl, X, Y = w
        d = np.maximum(np.abs(X - (x0 + x1) / 2) - (x1 - x0) / 2, np.abs(Y - (y0 + y1) / 2) - (y1 - y0) / 2)
        a = self.cover(d, soft) * k
        self.lay(sl, col, a * wear(X, Y) if wear else a)

    def ring(self, cx, cy, r0, r1, col, k=1.0, wear=None, soft=0.0):
        """A ring between two radii (r0 = 0: a disc)."""
        w = self.win(cx - r1, cx + r1, cy - r1, cy + r1)
        if not w:
            return
        sl, X, Y = w
        r = np.hypot(X - cx, Y - cy)
        d = np.maximum(r - r1, r0 - r) if r0 > 0 else r - r1
        a = self.cover(d, soft) * k
        self.lay(sl, col, a * wear(X, Y) if wear else a)

    def splat(self, cx, cy, r, col, rnd, drops=5, reach=2.4, k=1.0, soft=0.0, rim=0.0):
        """A splash: a lobed blot and the drops it threw. Dried (rim > 0): thin and uneven in the middle, a shade darker along its edge."""
        ks = [(n, rnd.uniform(0, 2 * PI), rnd.uniform(0.3, 1.0) * 0.22 / (1 + 0.5 * i)) for i, n in enumerate(rnd.sample(range(2, 9), 5))]
        thrown = []
        for _ in range(drops):
            a, d = rnd.uniform(0, 2 * PI), r * rnd.uniform(1.15, reach)
            thrown.append((cx + d * math.cos(a), cy + d * math.sin(a), rnd.choice((0.2, 0.3, 0.3, 0.45, 0.6)) * 0.8))
        m = r * reach + 1.0
        w = self.win(cx - m, cx + m, cy - m, cy + m)
        if not w:
            return
        sl, X, Y = w
        dx, dy = X - cx, Y - cy
        ang = np.arctan2(dy, dx)
        d = np.hypot(dx, dy) - r * (1.0 + sum(amp * np.cos(n * ang + ph) for n, ph, amp in ks))
        for px, py, pr in thrown:
            d = np.minimum(d, np.hypot(X - px, Y - py) - pr)
        a = self.cover(d, soft) * k
        if rim:
            a = a * (0.72 + 0.28 * nnoise(X * 1.1 + 3.0, Y * 1.1, 21))
        self.lay(sl, col, a)
        if rim:
            self.img[sl] *= (1.0 - rim * np.exp(-((d + 0.03) / (soft + 0.05)) ** 2) * (d < 0.04))[..., None]

def paint_floor():
    F = Floor()
    rnd = random.Random(77)
    tones = [CONC_A, CONC_A, CONC_B, CONC_B, CONC_C]
    slab = 12.0
    for sy in range(10):
        for sx in range(10):
            F.fill(-H + sx * slab, -H + (sx + 1) * slab, -H + sy * slab, -H + (sy + 1) * slab, rnd.choice(tones))
    # wear: darker damp patches and lighter scrubbed ones, their outlines wandering, fading out at their edges
    sl, X, Y = F.win(-H, H, -H, H, 0.0)
    wx, wy = X + 2.4 * (nnoise(X / 4.6, Y / 4.6, 31) - 0.5), Y + 2.4 * (nnoise(X / 4.6 + 9.0, Y / 4.6, 32) - 0.5)
    F.lay(sl, CONC_DK, nstep(0.6, 0.84, nnoise(wx / 6.5, wy / 6.5, 3)) * 0.42)
    F.lay(sl, CONC_LT, nstep(0.32, 0.08, nnoise(wx / 8.0 + 40, wy / 8.0, 9)) * 0.3)
    F.img *= (1.0 + 0.035 * (nnoise(X / 3.1, Y / 3.1, 5) - 0.5) + 0.02 * (nnoise(X / 0.8, Y / 0.8, 6) - 0.5))[..., None]
    del X, Y, wx, wy

    # old dried splatters: greys and chalky tints near the middle, washed-out colour toward the docks, all of them thin
    # (nothing as light as a player's white paint, and nothing loud: the floor is the canvas)
    greys = ["B8B8B2", "B9B8B0", "8A8A85", "8E8D86", "C9CCCF"]
    pastels = ["F0B8C0", "A9C9E8", "F6C9A8", "C8D88A", "E0C2FF", "FFE9A8", "BFEAFA"]
    for _ in range(56):
        x, y = rnd.uniform(-57, 57), rnd.uniform(-57, 57)
        edge = H - max(abs(x), abs(y))
        tint = edge < 12 and rnd.random() < 0.6
        col = rnd.choice(pastels) if tint else rnd.choice(greys)
        F.splat(x, y, rnd.uniform(0.6, 2.3 if edge < 20 else 1.5), col, rnd, drops=rnd.randint(2, 7), k=0.4 if tint else 0.58, soft=0.07, rim=0.06)

    # expansion joints
    for k in range(1, 10):
        v = -H + k * slab
        F.rect(v - 0.2, v - 0.06, -H, H, JOINT, k=0.85)
        F.rect(-H, H, v - 0.2, v - 0.06, JOINT, k=0.85)

    # slot drains
    for y in (-30.0, 30.0):
        F.rect(-45.5, 45.5, y - 0.5, y + 0.5, "62666C")
        for i in range(180):
            x = -45.0 + 0.5 * i
            F.rect(x, x + 0.5, y - 0.25, y + 0.25, STEEL_XDK if int(math.floor(x * 2 + 1e-6)) % 2 == 0 else STEEL_DK)

    # faded safety lines: a lane round the floor, a ring at the middle, keep-clear rings at the tubs; worn through in patches, thin everywhere
    def worn(level, seed):
        return lambda X, Y: nstep(level - 0.13, level + 0.13, nnoise(X / 1.7, Y / 1.7, seed)) * (0.7 + 0.3 * nnoise(X * 1.9, Y * 1.9, seed + 50))
    thin = 0.8
    lane = 54.0
    for s in (-1, 1):
        F.rect(-lane, lane, s * lane - 0.25, s * lane + 0.25, LINE_Y, thin, worn(0.3, 11))
        F.rect(s * lane - 0.25, s * lane + 0.25, -lane, lane, LINE_Y, thin, worn(0.3, 12))
    F.ring(0, 0, 11.5, 12.0, LINE_W, thin, worn(0.38, 13))
    for a in range(4):
        ca, sa = round(math.cos(a * PI / 2)), round(math.sin(a * PI / 2))
        F.rect(min(ca * 10.5, ca * 13.5) - 0.25 * abs(sa), max(ca * 10.5, ca * 13.5) + 0.25 * abs(sa),
               min(sa * 10.5, sa * 13.5) - 0.25 * abs(ca), max(sa * 10.5, sa * 13.5) + 0.25 * abs(ca), LINE_W, thin, worn(0.3, 14))
    for tx, ty, name in TUBS:
        F.ring(tx, ty, 6.25, 6.75, LINE_Y, thin, worn(0.33, 15))
    # hatched keep-clear boxes in front of the dispatch doors and the vats
    for x0, x1, y0, y1 in HATCHES:
        for yy in (y0, y1 - 0.25):
            F.rect(x0, x1, yy, yy + 0.25, LINE_Y, thin, worn(0.35, 16))
        for xx in (x0, x1 - 0.25):
            F.rect(xx, xx + 0.25, y0, y1, LINE_Y, thin, worn(0.35, 16))
        horizontal = (x1 - x0) > (y1 - y0)
        v = (x0 if horizontal else y0) + 1.5
        while v < (x1 if horizontal else y1) - 1.0:
            if horizontal:
                F.rect(v, v + 0.5, y0 + 0.75, y1 - 0.75, LINE_Y, thin, worn(0.45, 17))
            else:
                F.rect(x0 + 0.75, x1 - 0.75, v, v + 0.5, LINE_Y, thin, worn(0.45, 17))
            v += 2.0

    # fresh spatter round every spill and tub, in its paint
    for cx, cy, r, paint in SPATTER:
        col = PAINTS[paint][0]
        for _ in range(int(9 + r * 2)):
            a, d = rnd.uniform(0, 2 * PI), r * rnd.uniform(1.05, 1.75)
            x, y = cx + d * math.cos(a), cy + d * math.sin(a)
            if max(abs(x), abs(y)) > H - 0.5:
                continue
            if rnd.random() < 0.25:
                F.splat(x, y, rnd.uniform(0.35, 0.8), col, rnd, drops=3, reach=2.0, k=0.92, soft=0.01)
            else:
                F.ring(x, y, 0.0, rnd.choice((0.2, 0.3, 0.3, 0.45)), col, k=0.92, soft=0.01)
    return F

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

def build_floor(root, F):
    """The floor's sheet at z = 0 with the paint layer's UVs, and its picture beside the model (PrototypeBuilder.PaintFactory.cs gives the sheet its material)."""
    write_png(OUT_FLOOR, F.img)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 8
    vs = [[bm.verts.new((-H + 2 * H * i / n, -H + 2 * H * j / n, 0.0)) for i in range(n + 1)] for j in range(n + 1)]
    for j in range(n):
        for i in range(n):
            f = bm.faces.new((vs[j][i], vs[j][i + 1], vs[j + 1][i + 1], vs[j + 1][i]))
            for l in f.loops:
                l[uvl].uv = ((H - l.vert.co.x) / (2 * H), (H - l.vert.co.y) / (2 * H))
    bm.normal_update()
    assert all(f.normal.z > 0.99 for f in bm.faces)
    me = bpy.data.meshes.new("DECO_%s_floor" % N_)
    bm.to_mesh(me)
    bm.free()
    m = bpy.data.materials.new("M_PaintFactoryFloor")
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    tex = m.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(OUT_FLOOR)
    if bsdf:
        m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    me.materials.append(m)
    ob = bpy.data.objects.new("DECO_%s_floor" % N_, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = root
    return ob

def build_colliders(root):
    """The floor slab the cars drive on and the walls on the square's edge (the docks behind them are look only)."""
    mb = MB()
    box(mb, -H - 6, H + 6, -H - 6, H + 6, -3.0, 0.0, CONC_B)
    floor = mb.build("COL_%s_floor" % N_, parent=root)
    mb = MB()
    t, top = 5.0, 16.0
    box(mb, -H - t, H + t, H, H + t, -1.0, top, CONC_B)
    box(mb, -H - t, H + t, -H - t, -H, -1.0, top, CONC_B)
    box(mb, H, H + t, -H, H, -1.0, top, CONC_B)
    box(mb, -H - t, -H, -H, H, -1.0, top, CONC_B)
    walls = mb.build("COL_%s_walls" % N_, parent=root)
    return [floor, walls]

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

# ---------------------------------------------------------------- docks

def chevrons(mb, P, L_, z0, z1, hint, w=1.2):
    """Slanted hazard stripes along a vertical band: P(s, z) gives the point at s along the band."""
    h = z1 - z0
    s, k = -h, 0
    while s < L_:
        poly = [(s, z0), (s + w, z0), (s + w + h, z1), (s + h, z1)]
        poly = L.clip_poly(poly, 0, 0.0, True)
        poly = L.clip_poly(poly, 0, L_, False) if len(poly) >= 3 else poly
        if len(poly) >= 3:
            mb.face([P(a, b) for a, b in poly], HAZ_Y if k % 2 == 0 else HAZ_K, hint=hint)
        s += w
        k += 1

def build_docks(root):
    mb = MB()
    D0, D1 = H, WALL
    bands = [(D0, D0 + 0.5, HAZ_Y), (D0 + 0.5, D0 + 2.5, None), (D0 + 2.5, D0 + 4.5, WALK), (D0 + 4.5, D1, None)]
    def side(P, length, nrm):
        # P(s, d, z): s along the dock, d out from the play square's edge line
        s0 = -length / 2
        nseg = int(round(length / 6.5))
        for k in range(nseg):
            a, b = s0 + length * k / nseg, s0 + length * (k + 1) / nseg
            for d0, d1, col in bands:
                c = col or (DOCK_A, DOCK_B)[(k + (1 if d0 > D0 + 3 else 0)) % 2]
                mb.face([P(a, d0, DOCK_Z), P(b, d0, DOCK_Z), P(b, d1, DOCK_Z), P(a, d1, DOCK_Z)], c, hint=UP)
            mb.face([P(a, D0, 0), P(b, D0, 0), P(b, D0, 0.85), P(a, D0, 0.85)], (DOCK_FACE, "7C7F76")[k % 2], hint=nrm)
        chevrons(mb, lambda s, z: P(s0 + s, D0, z), length, 0.85, DOCK_Z, nrm)
    side(lambda s, d, z: (s, d, z), 2 * WALL, (0, -1, 0))
    side(lambda s, d, z: (-s, -d, z), 2 * WALL, (0, 1, 0))
    side(lambda s, d, z: (d, -s, z), 2 * H, (-1, 0, 0))
    side(lambda s, d, z: (-d, s, z), 2 * H, (1, 0, 0))
    dock = mb.build("DECO_%s_dock" % N_, parent=root)

    # handrails where nothing pours over the edge
    rb = MB()
    def rail(P, spans):
        for a, b in spans:
            n = max(1, int(round((b - a) / 3.0)))
            for k in range(n + 1):
                s = a + (b - a) * k / n
                beam(rb, P(s, 0.9, DOCK_Z), P(s, 0.9, DOCK_Z + 1.15), 0.12, SAFE_Y, caps=(False, True))
            for z in (DOCK_Z + 0.6, DOCK_Z + 1.15):
                beam(rb, P(a, 0.9, z), P(b, 0.9, z), 0.1, SAFE_Y)
    rail(lambda s, d, z: (s, H + d, z), RAIL_N)
    rail(lambda s, d, z: (s, -H - d, z), RAIL_S)
    rail(lambda s, d, z: (H + d, s, z), RAIL_E)
    rail(lambda s, d, z: (-H - d, s, z), RAIL_W)
    rails = rb.build("DECO_%s_rails" % N_, parent=root)
    return [dock, rails]

# ---------------------------------------------------------------- the hall: brick walls, windows, sawtooth roof

BAY = 13.0
COURSE0, COURSE = 5.4, 1.23
def course_z(k):
    return COURSE0 + COURSE * k

WALLS = {
    # P(s, d, z): s the world coordinate along the wall, d in from its face; inward normal; spin axis letter
    "N": (lambda s, d, z: (s, WALL - d, z), (0, -1, 0), "Y"),
    "S": (lambda s, d, z: (s, -WALL + d, z), (0, 1, 0), "Y"),
    "E": (lambda s, d, z: (WALL - d, s, z), (-1, 0, 0), "X"),
    "W": (lambda s, d, z: (-WALL + d, s, z), (1, 0, 0), "X"),
}
WALL_BAYS = {
    "N": ["blank", "win", "win", "win", "win", "win", "win", "win", "win", "win", "win", "blank"],
    "S": ["blank", "clere", "clere", "clere", "clere", "clere", "clere", "clere", "clere", "clere", "clere", "blank"],
    "E": ["blank", "win", "fan", "win", "win", "fan", "fan", "win", "win", "fan", "win", "blank"],
    "W": ["blank", "win", "door", "win", "door", "win", "win", "door", "win", "door", "win", "blank"],
}

def pbox(mb, P, n, s0, s1, d0, d1, z0, z1, col, top=True, bottom=False, front=True, col_side=None):
    """A box standing off a wall: front, two cheeks, top (and bottom)."""
    es = Vector(P(1, 0, 0)) - Vector(P(0, 0, 0))
    if front:
        mb.face([P(s0, d1, z0), P(s1, d1, z0), P(s1, d1, z1), P(s0, d1, z1)], col, hint=n)
    mb.face([P(s0, d0, z0), P(s0, d1, z0), P(s0, d1, z1), P(s0, d0, z1)], col_side or col, hint=tuple(-es))
    mb.face([P(s1, d0, z0), P(s1, d1, z0), P(s1, d1, z1), P(s1, d0, z1)], col_side or col, hint=tuple(es))
    if top:
        mb.face([P(s0, d0, z1), P(s1, d0, z1), P(s1, d1, z1), P(s0, d1, z1)], col_side or col, hint=UP)
    if bottom:
        mb.face([P(s0, d0, z0), P(s1, d0, z0), P(s1, d1, z0), P(s0, d1, z0)], col_side or col, hint=DOWN)

def window(mb, glow, P, n, sa, sb, za, zb, panes, rnd):
    cols, rows = max(2, int(round((sb - sa) / 1.5))), max(2, int(round((zb - za) / 1.7)))
    for r in range(rows):
        for c in range(cols):
            s0, s1 = sa + (sb - sa) * c / cols, sa + (sb - sa) * (c + 1) / cols
            z0, z1 = za + (zb - za) * r / rows, za + (zb - za) * (r + 1) / rows
            col = rnd.choice(panes) if rnd.random() > 0.05 else "6F8496"
            glow.face([P(s0, 0, z0), P(s1, 0, z0), P(s1, 0, z1), P(s0, 0, z1)], col, hint=n)
    fr = 0.35
    pbox(mb, P, n, sa - fr, sb + fr, 0, 0.3, za - fr, za, STEEL_XDK, bottom=True)
    pbox(mb, P, n, sa - fr, sb + fr, 0, 0.3, zb, zb + fr, STEEL_XDK, bottom=True)
    pbox(mb, P, n, sa - fr, sa, 0, 0.3, za, zb, STEEL_XDK, top=False)
    pbox(mb, P, n, sb, sb + fr, 0, 0.3, za, zb, STEEL_XDK, top=False)
    for c in range(1, cols):
        s = sa + (sb - sa) * c / cols
        w = 0.14 if c * 2 != cols else 0.24
        pbox(mb, P, n, s - w / 2, s + w / 2, 0, 0.14, za, zb, STEEL_XDK, top=False)
    for r in range(1, rows):
        z = za + (zb - za) * r / rows
        mb.face([P(sa, 0.15, z - 0.07), P(sb, 0.15, z - 0.07), P(sb, 0.15, z + 0.07), P(sa, 0.15, z + 0.07)], STEEL_XDK, hint=n)

def build_walls(root):
    mb, glow = MB(), MB()
    rnd = random.Random(21)
    fans = []
    for side, (P, n, axis) in WALLS.items():
        top = EAVE
        kinds = WALL_BAYS[side]
        for i in (range(13) if side in "NS" else range(1, 12)):  # the corners' piers come with the north and south walls
            s = -WALL + BAY * i
            a, b = max(-WALL, s - 0.8), min(WALL, s + 0.8)
            pbox(mb, P, n, a, b, 0, 0.9, DOCK_Z, top, BRICK_DK)
            pbox(mb, P, n, a - 0.15, b + 0.15, 0, 1.05, DOCK_Z, DOCK_Z + 1.2, CREAM)
            if side in "EW":  # crane runway corbel
                pbox(mb, P, n, a, b, 0.9, 2.3, 24.6, 25.6, CREAM, bottom=True)
        for i, kind in enumerate(kinds):
            s0, s1 = -WALL + BAY * i + 0.8, -WALL + BAY * (i + 1) - 0.8
            sc = (s0 + s1) / 2
            holes = []
            if kind == "win":
                holes.append((sc - 4.5, sc + 4.5, course_z(4), course_z(15)))
            elif kind == "clere":
                holes.append((sc - 4.5, sc + 4.5, course_z(11), course_z(17)))
            elif kind == "door":
                holes.append((sc - 4.2, sc + 4.2, DOCK_Z, course_z(3)))
                holes.append((sc - 4.5, sc + 4.5, course_z(7), course_z(15)))
            zb = [(DOCK_Z, COURSE0 - 0.4, [DADO]), (COURSE0 - 0.4, COURSE0, [CREAM])]
            k = 0
            while course_z(k) < top - 0.01:
                zb.append((course_z(k), min(top, course_z(k + 1)), None))
                k += 1
            for bi, (z0, z1, fixed) in enumerate(zb):
                cuts = sorted((ha, hb) for ha, hb, hz0, hz1 in holes if hz0 <= z0 + 1e-6 and hz1 >= z1 - 1e-6)
                spans, at = [], s0
                for ha, hb in cuts:
                    spans.append((at, ha))
                    at = hb
                spans.append((at, s1))
                for sa, sb in spans:
                    if sb - sa < 1e-6:
                        continue
                    col = fixed[0] if fixed else (BRICK_C if rnd.random() < 0.07 else (BRICK_A, BRICK_B)[bi % 2])
                    mb.face([P(sa, 0, z0), P(sb, 0, z0), P(sb, 0, z1), P(sa, 0, z1)], col, hint=n)
            for hi, (ha, hb, hz0, hz1) in enumerate(holes):
                if kind == "door" and hi == 0:
                    m = int(round((hz1 - hz0) / 0.77))
                    for r in range(m):
                        z0, z1 = hz0 + (hz1 - hz0) * r / m, hz0 + (hz1 - hz0) * (r + 1) / m
                        mb.face([P(ha, 0, z0), P(hb, 0, z0), P(hb, 0, z1), P(ha, 0, z1)], ("6F8496", "7A8FA0")[r % 2], hint=n)
                    pbox(mb, P, n, ha - 0.5, ha, 0, 0.45, hz0, hz1 + 0.5, HAZ_Y)
                    pbox(mb, P, n, hb, hb + 0.5, 0, 0.45, hz0, hz1 + 0.5, HAZ_Y)
                    pbox(mb, P, n, ha, hb, 0, 0.6, hz1, hz1 + 0.9, STEEL_DK, bottom=True)
                else:
                    window(mb, glow, P, n, ha, hb, hz0, hz1, SKY_PANES, rnd)
            if kind == "fan":
                zc, hw = 17.0, 3.6
                pbox(mb, P, n, sc - hw, sc + hw, 0, 1.3, zc - hw, zc + hw, STEEL_DK, bottom=True, front=False)
                e = 0.55
                for (a0, a1, b0, b1) in ((sc - hw, sc + hw, zc - hw, zc - hw + e), (sc - hw, sc + hw, zc + hw - e, zc + hw),
                                         (sc - hw, sc - hw + e, zc - hw + e, zc + hw - e), (sc + hw - e, sc + hw, zc - hw + e, zc + hw - e)):
                    mb.face([P(a0, 1.3, b0), P(a1, 1.3, b0), P(a1, 1.3, b1), P(a0, 1.3, b1)], STEEL, hint=n)
                i0, i1 = sc - hw + e, sc + hw - e
                mb.face([P(i0, 0.25, zc - hw + e), P(i1, 0.25, zc - hw + e), P(i1, 0.25, zc + hw - e), P(i0, 0.25, zc + hw - e)], "18181A", hint=n)
                es = Vector(P(1, 0, 0)) - Vector(P(0, 0, 0))
                for sgn, sv in ((-1, i0), (1, i1)):
                    mb.face([P(sv, 0.25, zc - hw + e), P(sv, 1.3, zc - hw + e), P(sv, 1.3, zc + hw - e), P(sv, 0.25, zc + hw - e)], STEEL_XDK, hint=tuple(-es * sgn))
                for zv, hz in ((zc - hw + e, UP), (zc + hw - e, DOWN)):
                    mb.face([P(i0, 0.25, zv), P(i1, 0.25, zv), P(i1, 1.3, zv), P(i0, 1.3, zv)], STEEL_XDK, hint=hz)
                for t in (-1.6, 0.0, 1.6):
                    mb.face([P(i0, 1.28, zc + t - 0.06), P(i1, 1.28, zc + t - 0.06), P(i1, 1.28, zc + t + 0.06), P(i0, 1.28, zc + t + 0.06)], STEEL, hint=n)
                    mb.face([P(sc + t - 0.06, 1.28, zc - hw + e), P(sc + t + 0.06, 1.28, zc - hw + e), P(sc + t + 0.06, 1.28, zc + hw - e), P(sc + t - 0.06, 1.28, zc + hw - e)], STEEL, hint=n)
                fans.append((side, axis, P(sc, 0.75, zc), n))
        # gables under the sawtooth (E / W), outer skin
        if side in "EW":
            for y0 in TEETH:
                mb.face([P(y0, 0, EAVE), P(y0 + TOOTH, 0, EAVE), P(y0, 0, RIDGE)], BRICK_B, hint=n)
                mb.face([P(y0, 2.5 - 5.0, EAVE), P(y0 + TOOTH, -2.5, EAVE), P(y0, -2.5, RIDGE)], BRICK_DK, hint=tuple(-Vector(n)))
        # the colour chart along the south wall: a card to a bay, two hues each, tint over paint over shade
        if side == "S":
            for i in range(2, 10):
                sc = -WALL + BAY * i + BAY / 2
                pbox(mb, P, n, sc - 4.9, sc + 4.9, 0, 0.22, 7.2, 17.0, "EAE6DC", bottom=True, col_side="B5AD98")
                for c in range(2):
                    hue = SWATCHES[(i - 2) * 2 + c]
                    s0 = sc - 4.5 + 4.6 * c
                    for r in range(3):
                        z0 = 13.9 - 3.1 * r
                        pbox(mb, P, n, s0, s0 + 4.4, 0.22, 0.34, z0, z0 + 2.7, hue[r], bottom=True)
        mb.face([P(-WALL - 2.5, -2.5, 0), P(WALL + 2.5, -2.5, 0), P(WALL + 2.5, -2.5, EAVE), P(-WALL - 2.5, -2.5, EAVE)], BRICK_DK, hint=tuple(-Vector(n)))
        mb.face([P(-WALL - 2.5, -2.5, EAVE), P(WALL + 2.5, -2.5, EAVE), P(WALL + 2.5, 0, EAVE), P(-WALL - 2.5, 0, EAVE)], CREAM, hint=UP)
    walls = mb.build("DECO_%s_shell_walls" % N_, parent=root)
    panes = glow.build("DECO_%s_glow_windows" % N_, parent=root)

    out = [walls, panes]
    for k, (side, axis, c, n) in enumerate(fans):
        fb = MB()
        nn = Vector(n)
        u = Vector((0, 0, 1)).cross(nn).normalized()
        w = Vector((0, 0, 1))
        def Q(a, r, off=0.0):
            return u * (r * math.cos(a)) + w * (r * math.sin(a)) + nn * off
        hub = [Q(2 * PI * i / 10, 0.55, 0.12) for i in range(10)]
        fb.face(hub, STEEL_DK, hint=n)
        for b in range(5):
            a = 2 * PI * b / 5
            fb.face([Q(a - 0.16, 0.45), Q(a + 0.34, 0.5, 0.1), Q(a + 0.5, 2.7, 0.14), Q(a - 0.08, 2.75, -0.06)], STEEL_LT, hint=n)
        out.append(fb.build("DECO_%s_spin%s_fan_%d" % (N_, axis, k + 1), loc=c, parent=root))
    return out

def zroof(y):
    k = max(0, min(5, int(math.floor((y + WALL) / TOOTH))))
    return RIDGE - (y - TEETH[k]) / TOOTH * (RIDGE - EAVE)

TRUSS_X = [-65.0, -39.0, -13.0, 13.0, 39.0, 65.0]

def build_roof(root):
    rb, glow, tb = MB(), MB(), MB()
    rnd = random.Random(5)
    for ti, y0 in enumerate(TEETH):
        y1 = y0 + TOOTH
        for k in range(12):
            x0, x1 = -WALL + BAY * k, -WALL + BAY * (k + 1)
            rb.face([(x0, y0, RIDGE), (x1, y0, RIDGE), (x1, y1, EAVE), (x0, y1, EAVE)], (ROOF_A, ROOF_B)[(k + ti) % 2], hint=DOWN)
        rb.face([(-WALL - 2.5, y0, RIDGE + 0.3), (WALL + 2.5, y0, RIDGE + 0.3), (WALL + 2.5, y1, EAVE + 0.3), (-WALL - 2.5, y1, EAVE + 0.3)], ROOF_TOP, hint=UP)
        # glazing faces the sun (-y); seen from inside it is the bright band of each tooth
        za, zb = EAVE + 0.7, RIDGE - 0.6
        tb.face([(-WALL, y0, EAVE), (WALL, y0, EAVE), (WALL, y0, za), (-WALL, y0, za)], TEAL_DK, hint=(0, 1, 0))
        tb.face([(-WALL, y0, zb), (WALL, y0, zb), (WALL, y0, RIDGE), (-WALL, y0, RIDGE)], TEAL_DK, hint=(0, 1, 0))
        rb.face([(-WALL - 2.5, y0 - 0.3, EAVE + 0.3), (WALL + 2.5, y0 - 0.3, EAVE + 0.3), (WALL + 2.5, y0 - 0.3, RIDGE + 0.3), (-WALL - 2.5, y0 - 0.3, RIDGE + 0.3)], "A9C9E8", hint=(0, -1, 0))
        n = 48
        for c in range(n):
            x0, x1 = -WALL + 2 * WALL * c / n, -WALL + 2 * WALL * (c + 1) / n
            for r in range(2):
                z0, z1 = za + (zb - za) * r / 2, za + (zb - za) * (r + 1) / 2
                glow.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], rnd.choice(SUN_PANES), hint=(0, 1, 0))
            if c % 2 == 0 and c > 0:
                tb.face([(x0 - 0.12, y0 + 0.12, za), (x0 + 0.12, y0 + 0.12, za), (x0 + 0.12, y0 + 0.12, zb), (x0 - 0.12, y0 + 0.12, zb)], STEEL_XDK, hint=(0, 1, 0))
        zm = (za + zb) / 2
        tb.face([(-WALL, y0 + 0.15, zm - 0.12), (WALL, y0 + 0.15, zm - 0.12), (WALL, y0 + 0.15, zm + 0.12), (-WALL, y0 + 0.15, zm + 0.12)], STEEL_XDK, hint=(0, 1, 0))
        # valley gutter and purlins
        box(tb, -WALL, WALL, y0 + 0.02, y0 + 1.0, EAVE - 0.7, EAVE, TEAL_DK, skip=("+z", "-x", "+x"))
        for f in (0.25, 0.5, 0.75):
            y = y0 + TOOTH * f
            z = zroof(y) - 0.02
            beam(tb, (-WALL, y, z - 0.2), (WALL, y, z - 0.2), 0.4, STEEL_DK, caps=(False, False))
        # truss frames
        for x in TRUSS_X:
            t = 0.5
            beam(tb, (x, y0 + 0.3, EAVE), (x, y0 + 0.3, RIDGE - 0.1), t, TEAL, caps=(False, False))
            beam(tb, (x, y0 + 0.3, RIDGE - 0.35), (x, y1, EAVE - 0.1), t, TEAL, caps=(False, False))
            ya, yb = y0 + TOOTH / 3, y0 + 2 * TOOTH / 3
            beam(tb, (x, ya, EAVE), (x, ya, zroof(ya) - 0.4), 0.36, TEAL, caps=(False, False))
            beam(tb, (x, yb, EAVE), (x, yb, zroof(yb) - 0.4), 0.36, TEAL, caps=(False, False))
            beam(tb, (x, ya, EAVE), (x, y0 + 0.5, EAVE + 4.6), 0.3, TEAL, caps=(False, False))
            beam(tb, (x, yb, EAVE), (x, ya, zroof(ya) - 0.5), 0.3, TEAL, caps=(False, False))
    for x in TRUSS_X:
        beam(tb, (x, -WALL, EAVE - 0.3), (x, WALL, EAVE - 0.3), 0.6, TEAL, caps=(False, False), tw=0.5)
    roof = rb.build("DECO_%s_shell_roof" % N_, parent=root)
    truss = tb.build("DECO_%s_shell_truss" % N_, parent=root)
    sky = glow.build("DECO_%s_glow_skylight" % N_, parent=root)
    return [roof, truss, sky]

# ---------------------------------------------------------------- light shafts (vertex alpha, drawn additive)

RAY_SPOTS = [(52.0, -36.0), (52.0, 0.0), (52.0, 36.0), (26.0, -58.0), (26.0, 58.0), (0.0, -19.5), (0.0, 19.5),
             (-26.0, -50.0), (-26.0, 48.0), (-52.0, -19.5), (-52.0, 19.5), (-52.0, 0.0)]

def build_rays(root):
    """A shaft per spot: sheets from a stretch of sawtooth glazing down the sun's way to the floor, bright in the middle, fading down."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    cl = bm.loops.layers.color.new("Col")
    d = Vector((0, math.cos(SUN_EL), -math.sin(SUN_EL)))
    marks = []
    def sheet(a0, a1, b0, b1, nu=4, nv=7, gain=1.0):
        # a0-a1 the top edge, b0-b1 the bottom edge
        grid = []
        for j in range(nv + 1):
            v = j / nv
            row = []
            for i in range(nu + 1):
                u = i / nu
                p = (a0 + (a1 - a0) * u) * (1 - v) + (b0 + (b1 - b0) * u) * v
                edge = math.sin(PI * u) ** 0.8
                along = min(1.0, v * 9.0) * (1.0 - 0.8 * v) ** 1.3
                row.append((bm.verts.new(p), max(0.0, min(1.0, edge * along * gain))))
            grid.append(row)
        for j in range(nv):
            for i in range(nu):
                q = [grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]]
                f = bm.faces.new([v for v, _ in q])
                for l, (_, a) in zip(f.loops, q):
                    l[cl] = (1.0, 1.0, 1.0, a)
                    l[uvl].uv = (0.5, 0.5)
    for k, (y0, xc) in enumerate(RAY_SPOTS):
        w = 5.5 if k % 3 else 7.0
        za, zb = EAVE + 1.2, RIDGE - 1.0
        def hit(x, z):
            t = z / math.sin(SUN_EL)
            return Vector((x, y0, z)) + d * t
        tl, tr = Vector((xc - w / 2, y0, zb)), Vector((xc + w / 2, y0, zb))
        bl, br = Vector((xc - w / 2, y0, za)), Vector((xc + w / 2, y0, za))
        sheet(tl, tr, hit(xc - w / 2, zb), hit(xc + w / 2, zb), gain=0.8)
        sheet(bl, br, hit(xc - w / 2, za), hit(xc + w / 2, za), gain=0.8)
        zm = (za + zb) / 2
        sheet(Vector((xc - w / 2, y0, zm)), Vector((xc + w / 2, y0, zm)), hit(xc - w / 2, zm), hit(xc + w / 2, zm), gain=1.0)
        for x in (xc - w * 0.3, xc, xc + w * 0.3):
            sheet(Vector((x, y0, zb)), Vector((x, y0, za)), hit(x, zb), hit(x, za), nu=3, gain=0.7)
        mid = Vector((xc, y0, zm)) + d * (zm / math.sin(SUN_EL) * 0.55)
        marks.append(mk("MK_DUST_%d" % (k + 1), tuple(mid), parent=root))
    me = bpy.data.meshes.new("DECO_%s_rays" % N_)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(L.get_material())
    ob = bpy.data.objects.new("DECO_%s_rays" % N_, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = root
    return ob, marks

# ---------------------------------------------------------------- more helpers

def frame(origin, ex, ey, ez):
    M = Matrix.Identity(4)
    for i, e in enumerate((Vector(ex), Vector(ey), Vector(ez))):
        M[0][i], M[1][i], M[2][i] = e.x, e.y, e.z
    M[0][3], M[1][3], M[2][3] = origin[0], origin[1], origin[2]
    return M

def skin(mb, rings, colfn):
    """Loft whose colour goes by column, so streaks run along it."""
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        n = len(r0)
        c = sum((Vector(p) for p in r0 + r1), Vector()) / (2 * n)
        for i in range(n):
            j = (i + 1) % n
            mb.face([r0[i], r0[j], r1[j], r1[i]], colfn(k, i), away=c)

def plate(mb, pts, th, col, edge=None):
    P = [Vector(p) for p in pts]
    n = (P[1] - P[0]).cross(P[2] - P[0]).normalized() * (th / 2)
    A, B = [p + n for p in P], [p - n for p in P]
    mb.face(A, col, hint=tuple(n))
    mb.face(B, col, hint=tuple(-n))
    c = sum(P, Vector()) / len(P)
    for i in range(len(P)):
        j = (i + 1) % len(P)
        mb.face([A[i], A[j], B[j], B[i]], edge or col, away=c)

def pipe(mb, pts, col, r=0.42, n=8, rad=1.3, flange=9.0):
    """A painted pipe with steel flanges along its long legs."""
    tube(mb, bend(pts, rad), r, n, col)
    for a, b in zip(pts[:-1], pts[1:]):
        a, b = Vector(a), Vector(b)
        l = (b - a).length
        if l < flange:
            continue
        d = (b - a) / l
        m = int(l // flange)
        for k in range(1, m + 1):
            c = a + d * (l * k / (m + 1))
            tube(mb, [c - d * 0.14, c + d * 0.14], r + 0.16, n, STEEL)

def face_with_holes(mb, P, n, s0, s1, z0, z1, holes, col, depth=0.8, inner="18181A"):
    """A wall face (P(s, d, z), d into the wall) with dark rectangular recesses."""
    ss = sorted({s0, s1} | {v for h in holes for v in h[:2]})
    zs = sorted({z0, z1} | {v for h in holes for v in h[2:]})
    for i in range(len(ss) - 1):
        for j in range(len(zs) - 1):
            a, b, c, e = ss[i], ss[i + 1], zs[j], zs[j + 1]
            ms, mz = (a + b) / 2, (c + e) / 2
            if any(h[0] < ms < h[1] and h[2] < mz < h[3] for h in holes):
                continue
            mb.face([P(a, 0, c), P(b, 0, c), P(b, 0, e), P(a, 0, e)], col, hint=n)
    for ha, hb, hc, hd in holes:
        mb.face([P(ha, depth, hc), P(hb, depth, hc), P(hb, depth, hd), P(ha, depth, hd)], inner, hint=n)
        centre = Vector(P((ha + hb) / 2, depth / 2, (hc + hd) / 2))
        for q in ([P(ha, 0, hc), P(ha, depth, hc), P(ha, depth, hd), P(ha, 0, hd)], [P(hb, 0, hc), P(hb, depth, hc), P(hb, depth, hd), P(hb, 0, hd)],
                  [P(ha, 0, hd), P(hb, 0, hd), P(hb, depth, hd), P(ha, depth, hd)], [P(ha, 0, hc), P(hb, 0, hc), P(hb, depth, hc), P(ha, depth, hc)]):
            mb.face(q, inner, hint=tuple(centre - sum((Vector(p) for p in q), Vector()) / 4))

def tin(mb, x, y, z, r, h, paint, n=8):
    main = PAINTS[paint][0]
    lathe(mb, [(r, z), (r, z + h * 0.3), (r, z + h * 0.8), (r, z + h), (r * 0.8, z + h)], n, [TIN_LT, main, TIN_LT, STEEL], cx=x, cy=y, cap1=TIN)

def rail_run(mb, a, b, col=None, h=1.1, step=2.4):
    """Handrail from a to b (posts, a knee rail and a top rail), sloping with them."""
    col = col or SAFE_Y
    a, b = Vector(a), Vector(b)
    n = max(1, int(round((b - a).length / step)))
    up = Vector((0, 0, 1))
    for k in range(n + 1):
        p = a.lerp(b, k / n)
        beam(mb, p, p + up * h, 0.1, col, caps=(False, True))
    for dz in (h * 0.5, h):
        beam(mb, a + up * dz, b + up * dz, 0.09, col)

# ---------------------------------------------------------------- corner spills: a giant tin tipped on a cradle, its paint frozen in mid pour onto the floor

def build_buckets(root):
    body, gloss, cradle, pools, col = MB(), MB(), MB(), MB(), MB()
    rnd = random.Random(31)
    al = math.radians(15.0)
    Hb, rb, rt = 11.0, 4.5, 5.6
    Z = Vector((0, 0, 1))
    def r_at(s):
        return rb + (rt - rb) * min(s, Hb) / Hb
    lands = []
    for sx, sy, paint in CORNERS:
        main, light, dark = PAINTS[paint]
        dirv = Vector((-sx, -sy, 0)).normalized()
        hv = Vector((-dirv.y, dirv.x, 0))
        a = dirv * math.cos(al) - Z * math.sin(al)       # the tin's axis, base to mouth: into the hall and a little down
        ndn = -dirv * math.sin(al) - Z * math.cos(al)    # across the axis, downward
        pivot = Vector((sx * 61.7, sy * 61.7, 13.0))
        base = pivot - a * (Hb * 0.5)
        M = frame(base, hv, a.cross(hv), a)
        xb, xg = X(body, M), X(gloss, M)
        n = 20
        prof = [(rb - 0.35, 0.0), (rb + 0.14, 0.0), (rb + 0.14, 0.5), (r_at(0.5), 0.5), (r_at(2.8), 2.8), (r_at(3.1), 3.1), (r_at(7.4), 7.4), (r_at(7.7), 7.7),
                (r_at(Hb - 0.75), Hb - 0.75), (rt + 0.24, Hb - 0.75), (rt + 0.24, Hb), (rt - 0.22, Hb)]
        lathe(xb, prof, n, [STEEL_DK, STEEL, STEEL_DK, TIN_LT, dark, main, dark, TIN_LT, STEEL_DK, STEEL_LT, STEEL], cap0=STEEL_DK)
        dfill = Hb - 2.6
        lathe(xb, [(r_at(dfill) - 0.22, dfill), (rt - 0.22, Hb)], n, [dark], inward=True)
        Rf = r_at(dfill) - 0.22
        lathe(xg, [(Rf, dfill), (Rf * 0.86, dfill + 0.3), (Rf * 0.3, dfill + 0.55)], n, [light, main], cap1=main)
        # ears and the bail, standing up off the tin
        up_l = Vector((0, 1, 0)) if (M.to_3x3() @ Vector((0, 1, 0))).z > 0 else Vector((0, -1, 0))
        for s in (-1, 1):
            box(xb, s * (rt + 0.15), s * (rt + 0.85), -0.5, 0.5, Hb - 2.2, Hb - 1.0, STEEL_DK)
        Rh, ph = rt + 0.5, math.radians(78.0)
        back = Vector((0, 0, -1)) * math.cos(ph) + up_l * math.sin(ph)
        cl = Vector((0, 0, Hb - 1.6))
        tube(xb, [cl + Vector((1, 0, 0)) * (Rh * math.cos(PI * k / 14)) + back * (Rh * math.sin(PI * k / 14)) for k in range(15)], 0.24, 6, STEEL_DK)
        apex = M @ (cl + back * Rh)
        # trunnions
        for s in (-1, 1):
            tube(xb, [(s * (r_at(Hb / 2) + 0.05), 0, Hb / 2), (s * 6.1, 0, Hb / 2)], 0.75, 10, STEEL_DK)

        # the pour: along the tin's lowest line, over the lip, then falling free
        def wall_pt(s, lift):
            return base + a * s + ndn * (r_at(s) - 0.22 - lift)
        p0, p1, p2 = wall_pt(dfill - 0.2, 0.5), wall_pt(Hb - 1.2, 0.5), wall_pt(Hb + 0.25, 0.75)
        v = (p2 - p1).normalized() * 4.2
        tl = (v.z + math.sqrt(v.z * v.z + 19.6 * (p2.z - 0.1))) / 9.8
        path = [p0, p1] + [p2 + v * t + Vector((0, 0, -4.9 * t * t)) for t in (tl * k / 7 for k in range(8))]
        wid = [3.6, 3.5, 3.4, 3.15, 2.9, 2.7, 2.55, 2.5, 2.7, 3.5]
        thk = [0.3, 0.45, 0.5, 0.5, 0.5, 0.5, 0.52, 0.56, 0.7, 1.0]
        rings = []
        for i, p in enumerate(path):
            T = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            Nn = hv.cross(T).normalized()
            rings.append([p + hv * (wid[i] * math.cos(2 * PI * (j + 0.5) / 12)) + Nn * (thk[i] * math.sin(2 * PI * (j + 0.5) / 12)) for j in range(12)])
        skin(gloss, rings, lambda k, j: light if j % 4 == 1 else main)
        gloss.face(rings[0], main, hint=tuple(path[0] - path[1]))
        for psi, ln in ((-0.95, 2.4), (-0.62, 1.3), (0.6, 1.8), (1.0, 2.9)):
            q = base + a * (Hb - 0.1) + (ndn * math.cos(psi) + hv * math.sin(psi)) * (rt + 0.12)
            tube(gloss, [q + Z * 0.35, q, q - Z * (ln * 0.65), q - Z * ln], 0.3, 6, main, rs=[0.36, 0.3, 0.13, 0.21])

        # the pool it froze into, hard against the docks' corner
        land = Vector((path[-1].x, path[-1].y, 0))
        c2 = land + dirv * 0.8
        f = blob_fn(rnd, lobes=5, rough=0.2)
        outline = [(c2.x + POOL_R * f(t) * math.cos(t), c2.y + POOL_R * f(t) * math.sin(t)) for t in (2 * PI * i / 40 for i in range(40))]
        lim = H - 0.02
        outline = L.clip_poly(outline, 0, sx * lim, sx < 0)
        outline = L.clip_poly(outline, 1, sy * lim, sy < 0)
        def ring(s, z):
            return [(c2.x + (x - c2.x) * s, c2.y + (y - c2.y) * s, z) for x, y in outline]
        loft(pools, [ring(1.0, -0.05), ring(1.0, 0.5), ring(0.975, 0.68), ring(0.92, 0.76)], [main, light, main], cap1=main)
        f2 = blob_fn(rnd, lobes=4, rough=0.1)
        def mound(r, z):
            return [(land.x + r * f2(t) * math.cos(t), land.y + r * f2(t) * math.sin(t), z) for t in (2 * PI * i / 16 for i in range(16))]
        loft(pools, [mound(3.5, 0.7), mound(3.1, 1.05), mound(2.1, 1.3)], [main, light], cap1=main)
        prism(col, [(c2.x + (x - c2.x) * 0.985, c2.y + (y - c2.y) * 0.985) for x, y in outline], -0.5, 6.0, CONC_B, top=CONC_B)
        foot_poly(outline)
        lands.append((c2.x, c2.y))

        # the cradle: a mast either side on the docks, braced back, and a chain hoist on the bail
        for s in (-1, 1):
            m = pivot + hv * (s * 6.75)
            box(cradle, m.x - 1.15, m.x + 1.15, m.y - 1.15, m.y + 1.15, DOCK_Z, DOCK_Z + 0.5, STEEL_DK, skip=("-z",))
            beam(cradle, (m.x, m.y, DOCK_Z + 0.5), (m.x, m.y, pivot.z + 1.3), 1.3, CRANE_Y)
            ft = m - dirv * 5.0
            beam(cradle, (ft.x, ft.y, DOCK_Z), (m.x, m.y, pivot.z - 3.2), 0.7, CRANE_Y)
            box(cradle, m.x - 0.95, m.x + 0.95, m.y - 0.95, m.y + 0.95, pivot.z - 1.0, pivot.z + 1.0, STEEL_DK)
            cylinder(cradle, m.x, m.y, 0.5, pivot.z + 1.3, pivot.z + 1.75, 8, "E63C32", top="E63C32")
        top = zroof(apex.y) - 0.5
        beam(cradle, apex + Z * 0.2, (apex.x, apex.y, top - 0.9), 0.16, STEEL_XDK, caps=(False, False))
        box(cradle, apex.x - 0.6, apex.x + 0.6, apex.y - 0.5, apex.y + 0.5, top - 0.9, top, CRANE_Y)
        beam(cradle, (apex.x - 6.0, apex.y, top + 0.15), (apex.x + 6.0, apex.y, top + 0.15), 0.3, TEAL)
    return [body.build("DECO_%s_buckets" % N_, parent=root), gloss.build("DECO_%s_gloss_pours" % N_, parent=root),
            pools.build("DECO_%s_gloss_pools" % N_, parent=root), col.build("COL_%s_pools" % N_, parent=root),
            cradle.build("DECO_%s_cradles" % N_, parent=root)], lands

# ---------------------------------------------------------------- mixing tubs on the floor

def build_tubs(root):
    mb, gloss = MB(), MB()
    out = []
    R = TUB_R
    for k, (tx, ty, paint) in enumerate(TUBS):
        main, light, dark = PAINTS[paint]
        n = 20
        lathe(mb, [(R, 0.0), (R, 0.4), (R - 0.22, 0.45), (R - 0.22, 0.9), (R - 0.22, 1.5), (R - 0.22, 1.95), (R + 0.06, 2.0), (R + 0.06, 2.2), (R - 0.5, 2.2)],
              n, [STEEL_DK, STEEL_DK, TIN_LT, main, TIN_LT, STEEL_DK, STEEL_LT, STEEL], cx=tx, cy=ty)
        ri = R - 0.5
        lathe(mb, [(ri, 1.8), (ri, 2.2)], n, [dark], cx=tx, cy=ty, inward=True)
        mb.face([(x, y, 1.8) for x, y in circle(n, ri, tx, ty, PI / n)], dark, hint=UP)  # under the paint: the tub is solid from above too
        rr = [ri * q for q in (0.0, 0.22, 0.45, 0.65, 0.84, 1.0)]
        a0 = PI / n
        for i in range(1, len(rr)):
            for j in range(n):
                t0, t1 = a0 + 2 * PI * j / n, a0 + 2 * PI * (j + 1) / n
                q = [(tx + rr[i - 1] * math.cos(t0), ty + rr[i - 1] * math.sin(t0), 1.85), (tx + rr[i] * math.cos(t0), ty + rr[i] * math.sin(t0), 1.85),
                     (tx + rr[i] * math.cos(t1), ty + rr[i] * math.sin(t1), 1.85), (tx + rr[i - 1] * math.cos(t1), ty + rr[i - 1] * math.sin(t1), 1.85)]
                gloss.face(q, light if (j + 2 * i) % 5 == 0 else main, hint=UP)
        # the stirrer's gantry: a post either side (north and south), a beam and its motor
        for s in (-1, 1):
            py = ty + s * (R + 0.55)
            box(mb, tx - 0.3, tx + 0.3, py - 0.3, py + 0.3, 0.0, 4.3, TEAL, skip=("-z", "+z"))
            box(mb, tx - 0.55, tx + 0.55, py - 0.55, py + 0.55, 0.0, 0.22, STEEL_DK, skip=("-z",))
            foot_poly([(tx - 0.55, py - 0.55), (tx + 0.55, py - 0.55), (tx + 0.55, py + 0.55), (tx - 0.55, py + 0.55)])
        box(mb, tx - 0.36, tx + 0.36, ty - R - 0.9, ty + R + 0.9, 4.3, 4.9, TEAL)
        box(mb, tx - 0.75, tx + 0.75, ty - 0.95, ty + 0.95, 4.92, 5.9, STEEL_DK)
        cylinder(mb, tx, ty, 0.5, 5.9, 6.35, 10, main, top=main)
        # paint slopped over the rim, so the tub's colour shows from a car
        for ang, ln in ((0.5 + k * 1.3, 1.5), (2.3 + k * 1.3, 0.9), (3.8 + k * 1.3, 1.25), (5.4 + k * 1.3, 0.7)):
            ca, sa = math.cos(ang), math.sin(ang)
            pt = lambda r, z: (tx + ca * r, ty + sa * r, z)
            tube(gloss, [pt(R - 0.75, 1.9), pt(R - 0.3, 2.3), pt(R + 0.16, 2.24), pt(R + 0.1, 2.0 - ln * 0.6), pt(R + 0.1, 2.0 - ln)], 0.3, 6, main,
                 rs=[0.34, 0.36, 0.34, 0.2, 0.27])
        foot_circle(tx, ty, R)
        sb = MB()
        cylinder(sb, 0, 0, 0.2, 1.4, 4.3, 8, STEEL)
        for b in range(3):
            ca, sa = math.cos(2 * PI * b / 3), math.sin(2 * PI * b / 3)
            def Q(r, w, z):
                return (ca * r - sa * w, sa * r + ca * w, z)
            plate(sb, [Q(0.15, -0.1, 1.5), Q(2.45, -0.36, 1.5), Q(2.45, 0.36, 2.12), Q(0.15, 0.1, 2.12)], 0.1, STEEL_LT)
        out.append(sb.build("DECO_%s_spinZ_stirrer_%d" % (N_, k + 1), loc=(tx, ty, 0), parent=root))
    return [mb.build("SOLID_%s_tubs" % N_, parent=root), gloss.build("DECO_%s_gloss_tubs" % N_, parent=root)] + out

# ---------------------------------------------------------------- the tank farm on the north dock and the colour-coded pipes

def build_tanks(root):
    mb, glow = MB(), MB()
    tops = {}
    r = TANK_R
    rnd = random.Random(8)
    for x, paint in TANKS:
        main, light, dark = PAINTS[paint]
        box(mb, x - 4.3, x + 4.3, TANK_Y - 4.3, TANK_Y + 4.3, DOCK_Z, DOCK_Z + 0.5, CONC_DK, skip=("-z",))
        z = DOCK_Z + 0.5
        prof, cols = [(r + 0.15, z), (r + 0.15, z + 1.0), (r, z + 1.0)], [STEEL_DK, STEEL_DK]
        z += 1.0
        for h, c in ((3.5, CREAM), (0.25, STEEL), (3.5, TIN_LT), (0.25, STEEL), (3.5, CREAM), (0.25, dark), (2.6, main), (0.25, dark), (2.2, TIN_LT)):
            z += h
            prof.append((r, z))
            cols.append(c)
        prof += [(r + 0.18, z), (r + 0.18, z + 0.3), (r * 0.42, z + 1.7)]
        cols += [STEEL_DK, STEEL_LT, TIN]
        lathe(mb, prof, 16, cols, cx=x, cy=TANK_Y, cap1=STEEL)
        tops[paint] = z + 1.7
        # level gauge down the front: lit, in the tank's paint
        y0, y1 = TANK_Y - r - 0.32, TANK_Y - r + 0.25
        zb, zt = DOCK_Z + 2.6, DOCK_Z + 12.2
        zf = zb + (zt - zb) * rnd.uniform(0.45, 0.85)
        box(mb, x - 0.55, x + 0.55, y0 + 0.1, y1, zb - 0.3, zt + 0.3, STEEL_XDK, skip=("+y",))
        box(glow, x - 0.32, x + 0.32, y0, y0 + 0.1, zb, zf, main, skip=("+y",))
        box(mb, x - 0.32, x + 0.32, y0, y0 + 0.1, zf, zt, "3A3D44", skip=("+y", "-z"))
    return [mb.build("DECO_%s_tanks" % N_, parent=root), glow.build("DECO_%s_glow_gauges" % N_, parent=root)], tops

def build_pipes(root, tops):
    mb, gloss = MB(), MB()
    feeds = [("orange", 26.0, 22.5, 19.5), ("red", 13.0, 16.5, -19.5), ("blue", -26.0, -22.5, 19.5), ("purple", -13.0, -16.5, -19.5)]
    for paint, xt, lane, ty in feeds:
        col = PAINTS[paint][0]
        pipe(mb, [(xt, TANK_Y, tops[paint] - 0.3), (xt, TANK_Y, PIPE_Z), (lane, TANK_Y, PIPE_Z), (lane, ty, PIPE_Z), (lane, ty, 5.2)], col)
        tube(mb, [(lane, ty, 5.25), (lane, ty, 4.5)], 0.5, 8, STEEL_DK, rs=[0.5, 0.68])
        cylinder(gloss, lane, ty, 0.2, 1.86, 4.5, 8, col)
        lathe(gloss, [(0.75, 1.86), (0.45, 2.0), (0.2, 2.05)], 8, [col], cx=lane, cy=ty)
        for y0 in TEETH:
            y = y0 + 0.5
            if ty + 2.0 < y < TANK_Y - 1.0:
                beam(mb, (lane, y, PIPE_Z + 0.3), (lane, y, EAVE - 0.65), 0.14, STEEL_XDK, caps=(False, False))
                box(mb, lane - 0.55, lane + 0.55, y - 0.12, y + 0.12, PIPE_Z - 0.56, PIPE_Z - 0.44, STEEL_XDK)
    # two more run round the walls to the filling machines on the south dock
    for paint, sgn in (("yellow", 1), ("green", -1)):
        col = PAINTS[paint][0]
        xw, zw = sgn * 76.1, 22.0
        pipe(mb, [(sgn * 39.0, TANK_Y, tops[paint] - 0.3), (sgn * 39.0, TANK_Y, zw), (xw, TANK_Y, zw), (xw, -68.5, zw), (sgn * 47.5, -68.5, zw), (sgn * 47.5, -68.5, 12.2)], col)
        tube(mb, [(sgn * 47.5, -68.5, 12.25), (sgn * 47.5, -68.5, 11.7)], 0.5, 8, STEEL_DK, rs=[0.5, 0.68])
        cylinder(gloss, sgn * 47.5, -68.5, 0.22, 10.85, 11.7, 8, col)
        for i in range(1, 12):
            y = -WALL + BAY * i
            if -70.0 < y < TANK_Y - 1.0:
                x0, x1 = sorted((sgn * 75.5, sgn * 77.1))
                box(mb, x0, x1, y - 0.2, y + 0.2, zw - 0.72, zw - 0.44, STEEL_DK)
    return [mb.build("DECO_%s_pipes" % N_, parent=root), gloss.build("DECO_%s_gloss_streams" % N_, parent=root)]

# ---------------------------------------------------------------- the canning line on the south dock: two belts between the filling machines, tins riding round

def build_conveyor(root):
    mb, glow, gloss = MB(), MB(), MB()
    hw = 1.3
    for ly in BELT_Y:
        box(mb, -BELT_X - 0.5, BELT_X + 0.5, ly - hw, ly + hw, BELT_Z - 0.7, BELT_Z, TEAL_DK, skip=("+z", "-x", "+x"))
        nb = 58
        for k in range(nb):
            a, b = -BELT_X - 0.5 + (2 * BELT_X + 1.0) * k / nb, -BELT_X - 0.5 + (2 * BELT_X + 1.0) * (k + 1) / nb
            mb.face([(a, ly - hw, BELT_Z), (b, ly - hw, BELT_Z), (b, ly + hw, BELT_Z), (a, ly + hw, BELT_Z)], ("2B2D33", "333339")[k % 2], hint=UP)
        for s in (-1, 1):
            ya, yb = sorted((ly + s * (hw + 0.03), ly + s * (hw + 0.2)))
            box(mb, -BELT_X, BELT_X, ya, yb, BELT_Z - 0.25, BELT_Z + 0.35, STEEL)
            for k in range(15):
                lx = -42.0 + 6.0 * k
                ya, yb = sorted((ly + s * (hw - 0.45), ly + s * (hw - 0.05)))
                box(mb, lx - 0.2, lx + 0.2, ya, yb, DOCK_Z, BELT_Z - 0.7, STEEL_DK, skip=("-z", "+z"))
    y0, y1, z0, z1, deep = -73.4, -63.6, DOCK_Z, DOCK_Z + 6.6, 9.0
    for sgn, paint in ((1, "yellow"), (-1, "green")):
        main, light, dark = PAINTS[paint]
        P = lambda s, d, z, sgn=sgn: (sgn * (BELT_X + d), s, z)
        holes = [(ly - hw - 0.3, ly + hw + 0.3, BELT_Z - 0.7, BELT_Z + 2.5) for ly in sorted(BELT_Y)]
        face_with_holes(mb, P, (-sgn, 0, 0), y0, y1, z0, z1, holes, TEAL, depth=1.0)
        xa, xb = sorted((sgn * BELT_X, sgn * (BELT_X + deep)))
        box(mb, xa, xb, y0, y1, z0, z1, TEAL, top=STEEL_DK, skip=("-z", "-x" if sgn > 0 else "+x"))
        box(mb, xa - 0.12, xb + 0.12, y0 - 0.12, y1 + 0.12, z1, z1 + 0.35, STEEL_DK)
        # lit panes and three lamps on the side the hall sees
        for k in range(4):
            a = xa + 0.9 + (deep - 1.8) * k / 4
            box(glow, a + 0.15, a + (deep - 1.8) / 4 - 0.15, y1, y1 + 0.08, z0 + 3.9, z0 + 5.4, WARM2, skip=("-y",))
        for k, c in enumerate(("59FF73", "FFD933", "E63C32")):
            a = xa + 1.2 + 0.9 * k
            box(glow, a, a + 0.5, y1, y1 + 0.1, z0 + 2.2, z0 + 2.7, c, skip=("-y",))
        box(mb, xa + 0.9, xa + 4.0, y1, y1 + 0.05, z0 + 1.9, z0 + 3.0, STEEL_XDK, skip=("-y",))
        # hopper
        hx, hy = sgn * 47.5, -68.5
        lathe(mb, [(0.7, z1 + 0.35), (2.7, z1 + 2.6), (2.7, z1 + 3.4), (2.45, z1 + 3.4)], 14, [STEEL_LT, main, STEEL], cx=hx, cy=hy)
        lathe(mb, [(2.45, z1 + 2.9), (2.45, z1 + 3.4)], 14, [dark], cx=hx, cy=hy, inward=True)
        lathe(gloss, [(2.45, z1 + 2.9), (1.2, z1 + 2.98)], 14, [main], cx=hx, cy=hy, cap1=light)
        cylinder(mb, sgn * 50.2, -71.6, 0.6, z1 + 0.35, z1 + 3.6, 8, STEEL_DK, top=STEEL_XDK)
    # tins: one object each, put round the loop here and driven round it in the game
    ya, yb = BELT_Y
    loop = [(46.5, ya), (-46.5, ya), (-46.5, yb), (46.5, yb)]
    lens = [math.dist(loop[i], loop[(i + 1) % 4]) for i in range(4)]
    total = sum(lens)
    cans = []
    ncan = 36
    for k in range(ncan):
        d = total * k / ncan
        i = 0
        while d > lens[i]:
            d -= lens[i]
            i += 1
        a, b = loop[i], loop[(i + 1) % 4]
        t = d / lens[i]
        cb = MB()
        r = 0.75
        main = PAINTS[RAINBOW[k % len(RAINBOW)]][0]
        lathe(cb, [(r, 0.0), (r, 0.42), (r, 1.12), (r, 1.5), (r * 0.8, 1.5)], 10, [TIN_LT, main, TIN_LT, STEEL_LT], cap1=main)
        cans.append(cb.build("DECO_%s_can_%02d" % (N_, k + 1), loc=(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, BELT_Z), parent=root))
    marks = [mk("MK_BELT_%d" % (i + 1), (x, y, BELT_Z), parent=root) for i, (x, y) in enumerate(loop)]
    return [mb.build("DECO_%s_line" % N_, parent=root), glow.build("DECO_%s_glow_line" % N_, parent=root),
            gloss.build("DECO_%s_gloss_hoppers" % N_, parent=root)] + cans, marks

# ---------------------------------------------------------------- stock on the docks: pallets of tins, wrapped cartons, drums; mixers along the east wall

def stack(mb, x, y, z, kind, layers, rnd):
    for l in range(layers):
        box(mb, x - 1.5, x + 1.5, y - 1.5, y + 1.5, z + 0.22, z + 0.36, WOOD)
        for dy in (-1.25, 0.0, 1.25):
            box(mb, x - 1.5, x + 1.5, y + dy - 0.2, y + dy + 0.2, z, z + 0.22, WOOD_DK, skip=("+z", "-z"))
        z += 0.36
        paint = rnd.choice(RAINBOW + ["white"])
        main = PAINTS[paint][0]
        if kind == "tins":
            for i in (-1, 0, 1):
                for j in (-1, 0, 1):
                    tin(mb, x + i * 0.98, y + j * 0.98, z, 0.46, 1.05, paint)
            z += 1.05
        elif kind == "cartons":
            sq = [(x - 1.4, y - 1.4), (x + 1.4, y - 1.4), (x + 1.4, y + 1.4), (x - 1.4, y + 1.4)]
            prism(mb, sq, z, z + 0.5, "EAE6DC")
            prism(mb, sq, z + 0.5, z + 0.85, main)
            prism(mb, sq, z + 0.85, z + 1.5, "EAE6DC", top="D8D1BE")
            z += 1.5
        else:
            for i in (-1, 1):
                for j in (-1, 1):
                    r = 0.64
                    lathe(mb, [(r, z), (r, z + 0.55), (r, z + 0.67), (r, z + 1.18), (r, z + 1.3), (r, z + 1.8), (r * 0.84, z + 1.8)], 8,
                          [main, STEEL_DK, main, STEEL_DK, main, STEEL], cx=x + i * 0.72, cy=y + j * 0.72, cap1=STEEL_DK)
            z += 1.8
    return z

def mixer(mb, x, y, paint):
    main = PAINTS[paint][0]
    z0 = DOCK_Z
    for dx, dy in ((-2.3, -2.3), (2.3, -2.3), (2.3, 2.3), (-2.3, 2.3)):
        beam(mb, (x + dx, y + dy, z0), (x + dx * 0.9, y + dy * 0.9, z0 + 6.3), 0.5, TEAL, caps=(False, False))
        box(mb, x + dx - 0.5, x + dx + 0.5, y + dy - 0.5, y + dy + 0.5, z0, z0 + 0.2, STEEL_DK, skip=("-z",))
    lathe(mb, [(0.6, z0 + 2.6), (0.6, z0 + 3.3), (3.2, z0 + 6.0), (3.2, z0 + 7.4), (3.2, z0 + 9.0), (3.2, z0 + 11.0), (3.38, z0 + 11.0), (3.38, z0 + 11.35), (1.4, z0 + 12.3)],
          16, [STEEL_DK, TIN, TIN_LT, main, TIN_LT, STEEL_DK, STEEL_LT, TIN], cx=x, cy=y, cap0=STEEL_DK, cap1=STEEL)
    cylinder(mb, x, y, 0.9, z0 + 12.3, z0 + 13.6, 10, STEEL_DK, top=STEEL_DK)
    cylinder(mb, x, y, 0.5, z0 + 13.6, z0 + 14.1, 8, main, top=main)
    cylinder(mb, x, y, 0.35, z0 + 1.4, z0 + 2.6, 8, STEEL)
    lathe(mb, [(0.85, z0 + 1.25), (0.85, z0 + 1.4), (0.35, z0 + 1.4)], 8, ["E63C32", "E63C32"], cx=x, cy=y, cap0="A82A22")

def build_stock(root):
    mb = MB()
    rnd = random.Random(12)
    kinds = ["tins", "tins", "tins", "cartons", "cartons", "drums"]
    # dispatch (west): two rows between the doors
    for ys in ((-37.0, -32.5, -28.0), (-11.0, -5.5, 0.0, 5.5, 11.0), (28.0, 32.5, 37.0)):
        for y in ys:
            for x, most in ((-67.6, 2), (-72.6, 3)):
                if rnd.random() < 0.14:
                    continue
                stack(mb, x + rnd.uniform(-0.25, 0.25), y + rnd.uniform(-0.2, 0.2), DOCK_Z, rnd.choice(kinds), rnd.randint(1, most), rnd)
    # mixing (east): three mixers, drums and tins between them
    for y, paint in ((-26.0, "magenta"), (0.0, "white"), (26.0, "cyan")):
        mixer(mb, 70.6, y, paint)
    for y in (-39.0, -13.0, 13.0, 39.0):
        for dx, dy in ((68.2, -1.9), (72.6, -1.9), (72.6, 1.9), (68.2, 1.9)):
            if rnd.random() < 0.3:
                continue
            stack(mb, dx, y + dy, DOCK_Z, rnd.choice(["drums", "drums", "tins"]), rnd.randint(1, 2), rnd)
    # a few by the canning line and under the catwalk
    for x, y in ((-36.0, -75.0), (-31.5, -75.0), (-27.0, -75.0), (30.0, -75.0), (34.5, -75.0), (-52.0, 71.5), (52.0, 71.5), (0.0, 71.0), (4.5, 71.0)):
        stack(mb, x, y, DOCK_Z, rnd.choice(kinds), rnd.randint(1, 3), rnd)
    return [mb.build("DECO_%s_stock" % N_, parent=root)]

# ---------------------------------------------------------------- the gantry crane (its load sways), the lamps and the north catwalk

def build_crane(root):
    mb, glow = MB(), MB()
    cx, cy = CRANE_AT
    for s in (-1, 1):
        xr = s * 76.4
        box(mb, xr - 0.5, xr + 0.5, -WALL + 1.0, WALL - 1.0, 25.62, 26.4, TEAL)
        box(mb, xr - 0.18, xr + 0.18, -WALL + 1.0, WALL - 1.0, 26.4, 26.6, STEEL_XDK, skip=("-z",))
        x0, x1 = sorted((xr - s * 1.1, xr + s * 0.7))
        box(mb, x0, x1, cy - 3.7, cy + 3.7, 26.62, 27.5, STEEL_DK)
    nseg = 14
    for dy in (-1.65, 1.65):
        for k in range(nseg):
            a, b = -75.5 + 151.0 * k / nseg, -75.5 + 151.0 * (k + 1) / nseg
            skip = tuple(f for f, on in (("-x", k > 0), ("+x", k < nseg - 1)) if on)
            box(mb, a, b, cy + dy - 0.45, cy + dy + 0.45, 25.7, 27.6, (CRANE_Y, "F2C726")[k % 2], skip=skip)
    for x in (-60.0, -30.0, 30.0, 60.0):
        box(mb, x - 0.3, x + 0.3, cy - 1.2, cy + 1.2, 26.2, 27.0, STEEL_DK)
    box(mb, cx - 2.6, cx + 2.6, cy - 2.5, cy + 2.5, 27.62, 28.45, STEEL_DK)
    box(mb, cx - 1.2, cx + 1.2, cy - 1.0, cy + 1.0, 28.45, 29.0, "E63C32")
    tube(mb, [(cx - 1.7, cy, 26.8), (cx + 1.7, cy, 26.8)], 0.75, 10, STEEL)
    # the driver's cab under the bridge
    box(mb, -62.0, -58.4, cy - 1.2, cy + 1.2, 22.6, 25.68, TEAL, top=STEEL_DK)
    box(glow, -61.7, -58.7, cy + 1.2, cy + 1.28, 23.6, 25.1, WARM, skip=("-y",))
    box(glow, -58.4, -58.32, cy - 0.9, cy + 0.9, 23.6, 25.1, WARM, skip=("-x",))

    lb = MB()
    for dx, dy in ((-0.5, -0.5), (0.5, -0.5), (0.5, 0.5), (-0.5, 0.5)):
        beam(lb, (dx, dy, 0.6), (dx * 0.7, dy * 0.7, -8.0), 0.09, STEEL_XDK, caps=(False, False))
    box(lb, -0.8, 0.8, -0.55, 0.55, -9.2, -8.0, CRANE_Y)
    tube(lb, [(0, 0, -9.2), (0, 0, -9.9), (0.5, 0, -10.4), (0, 0, -10.9), (-0.5, 0, -10.55)], 0.17, 6, STEEL_DK)
    Rh, Rt, Ht = 3.3, 3.0, 4.4
    zc = -10.75 - Rh
    tube(lb, [(Rh * math.cos(PI * k / 14), 0, zc + Rh * math.sin(PI * k / 14)) for k in range(15)], 0.15, 6, STEEL_DK)
    zt = zc + 0.5
    zb = zt - Ht
    n = 16
    ring = lambda r, z: [(r * math.cos(PI / n + 2 * PI * j / n), r * math.sin(PI / n + 2 * PI * j / n), z) for j in range(n)]
    levels = [(Rt, zb, None), (Rt, zb + 0.9, TIN_LT), (Rt, zb + 3.4, "rainbow"), (Rt, zt - 0.3, TIN_LT), (Rt + 0.14, zt - 0.3, STEEL_DK), (Rt + 0.14, zt, STEEL_LT), (Rt - 0.3, zt, STEEL)]
    for i in range(1, len(levels)):
        r0, z0, _ = levels[i - 1]
        r1, z1, c = levels[i]
        A, B = ring(r0, z0), ring(r1, z1)
        for j in range(n):
            k = (j + 1) % n
            col = PAINTS[RAINBOW[(j // 2) % 8]][0] if c == "rainbow" else c
            if r0 == r1:
                lb.face([A[j], A[k], B[k], B[j]], col, away=(0, 0, (z0 + z1) / 2))
            else:
                lb.face([A[j], A[k], B[k], B[j]], col, hint=DOWN if r1 > r0 else UP)
    lb.face(ring(Rt, zb), STEEL_DK, hint=DOWN)
    lb.face(ring(Rt - 0.3, zt), TIN, hint=UP)
    for s in (-1, 1):
        box(lb, s * (Rt + 0.1), s * (Rt + 0.5), -0.3, 0.3, zc - 0.35, zc + 0.35, STEEL_DK)
    load = lb.build("DECO_%s_sway_load" % N_, loc=(cx, cy, 26.3), parent=root)
    return [mb.build("DECO_%s_crane" % N_, parent=root), glow.build("DECO_%s_glow_cab" % N_, parent=root), load]

def build_lamps(root):
    mb, glow = MB(), MB()
    for x in TRUSS_X:
        for y in (-65.0, -39.0, -13.0, 13.0, 39.0, 65.0):
            beam(mb, (x, y, EAVE - 0.6), (x, y, 27.7), 0.12, STEEL_XDK, caps=(False, False))
            lathe(mb, [(1.35, 26.8), (0.35, 27.5), (0.3, 27.8)], 10, [TEAL_DK, STEEL_DK], cx=x, cy=y, cap1=STEEL_DK)
            lathe(glow, [(1.3, 26.82), (0.32, 27.48)], 10, [WARM], cx=x, cy=y, inward=True, cap1=WARM2)
    marks = [mk("MK_LAMP_%d" % (i + 1), (x, y, 20.0), parent=root)
             for i, (x, y) in enumerate(((-39.0, -39.0), (39.0, -39.0), (-39.0, 39.0), (39.0, 39.0), (0.0, -26.0), (0.0, 26.0)))]
    return [mb.build("DECO_%s_lamps" % N_, parent=root), glow.build("DECO_%s_glow_lamps" % N_, parent=root)], marks

def build_catwalk(root):
    mb = MB()
    y0, y1, z, x0, x1 = 62.7, 65.1, 8.4, -47.0, 47.0
    box(mb, x0, x1, y0, y1, z - 0.2, z, STEEL_DK, skip=("+z",))
    nseg = 47
    for k in range(nseg):
        a, b = x0 + (x1 - x0) * k / nseg, x0 + (x1 - x0) * (k + 1) / nseg
        mb.face([(a, y0, z), (b, y0, z), (b, y1, z), (a, y1, z)], ("62666C", "5A5F66")[k % 2], hint=UP)
    for yy in (y0 + 0.17, y1 - 0.17):
        box(mb, x0, x1, yy - 0.12, yy + 0.12, z - 0.64, z - 0.22, TEAL)
        for x in (-45.5, -32.5, -19.5, -6.5, 6.5, 19.5, 32.5, 45.5):
            beam(mb, (x, yy, DOCK_Z), (x, yy, z - 0.64), 0.34, TEAL, caps=(False, False))
    for x in (-45.5, -32.5, -19.5, -6.5, 6.5, 19.5, 32.5, 45.5):
        beam(mb, (x, y0 + 0.17, DOCK_Z + 0.4), (x, y1 - 0.17, z - 1.0), 0.13, TEAL_DK, caps=(False, False))
        beam(mb, (x + 0.15, y1 - 0.17, DOCK_Z + 0.4), (x + 0.15, y0 + 0.17, z - 1.0), 0.13, TEAL_DK, caps=(False, False))
    for yy in (y0 + 0.06, y1 - 0.06):
        rail_run(mb, (x0, yy, z), (x1, yy, z))
    for sgn in (-1, 1):
        xa, xb, steps = sgn * 47.0, sgn * 55.0, 14
        for k in range(steps - 1):
            xm, zk = xa + (xb - xa) * (k + 0.5) / steps, z - (z - DOCK_Z) * (k + 1) / steps
            box(mb, xm - 0.3, xm + 0.3, y0, y1, zk - 0.1, zk, "62666C")
        for yy in (y0 + 0.1, y1 - 0.1):
            beam(mb, (xa, yy, z - 0.35), (xb, yy, DOCK_Z + 0.05), 0.3, TEAL, tw=0.16)
            rail_run(mb, (xa, yy, z), (xb, yy, DOCK_Z), step=2.0)
    return [mb.build("DECO_%s_catwalk" % N_, parent=root)]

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
    L.new_scene()
    root = mk("ARENA_%s" % N_, (0, 0, 0), display="PLAIN_AXES", size=3.0)
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    objs = []
    o, lands = build_buckets(root)
    objs += o
    objs += build_tubs(root)
    objs.append(build_floor(root, paint_floor()))
    objs += build_colliders(root)
    objs.append(build_paint_layer(root))
    objs += build_docks(root)
    objs += build_walls(root)
    objs += build_roof(root)
    rays, dust = build_rays(root)
    objs.append(rays)
    o, tops = build_tanks(root)
    objs += o
    objs += build_pipes(root, tops)
    o, belt = build_conveyor(root)
    objs += o
    objs += build_stock(root)
    objs += build_crane(root)
    o, lamps = build_lamps(root)
    objs += o
    objs += build_catwalk(root)
    assert not L._P["new"], "palette untouched"

    rows, solid, soft = write_mask()
    room = spawn_clearance()
    assert room > 4.0, "an obstacle on the spawn ring (%.1f m)" % room

    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    per, total = L.stats()
    export_fbx(OUT_FBX)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
    rep = dict(fbx=OUT_FBX, tris_total=total, per_object=per, floor_picture=dict(path=OUT_FLOOR, pixels=FLOOR_N), mask=dict(path=OUT_MASK, solid=solid, no_bomb=soft, rows=rows),
               spawn_ring_clearance=round(room, 2), pools=[[round(v, 2) for v in p] for p in lands],
               tubs=TUBS, objects=[x.name for x in objs], markers=[o.name for o in bpy.data.objects if o.name.startswith("MK_")])
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("TRIS", total, "FLOOR PICTURE", FLOOR_N, "MASK solid", solid, "no-bomb", soft, "SPAWN ROOM %.1f" % room)
    for r in rows:
        print("MASK", r)
    print("REPORT", OUT_REPORT)

main()
