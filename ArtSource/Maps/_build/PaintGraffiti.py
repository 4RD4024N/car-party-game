# Grafiti Parkı (PAINT WAR): a sunny concrete skate plaza covered in graffiti, the modelled scene of a PaintMode arena (Map_Paint_Graffiti)
# whole-scene model PaintGraffiti.fbx, root ARENA_PaintGraffiti at the floor centre; Blender (x, y, z) is Unity (-x, z, -y)
# play floor: the sunken street course, 120 x 120 m (40 x 40 cells of 3 m) with its corners rounded off (12 m), top at z = 0; cars are held in by COL_ walls on
#   its edge (the pit wall, 1.2 m, is the visible edge). Round it, look only: a terrace at street level with quarter pipes, banks, mural walls and stairs up to
#   decks (bowl corners where the quarter pipe sweeps round), a pool, a half pipe, stacked containers, a chain-link fence, floodlights, the street, the city
# prefixes (PrototypeBuilder.SetupPrefixedObjects): COL_ collider only, DECO_ look only, BRK_ loose props (a body and a network id each), MK_ markers,
#   PAINT_Layer the see-through paint layer (planar UVs over the floor, 2 cm up);
#   name parts: _shell_ no shadows (far city), _glow_ emissive, _gloss_ wet paint / pool tiles, _spinZ_ turning, _sway_ swaying,
#   _floor the floor's sheet (its picture PaintGraffiti_Floor.png in the paint layer's UVs), _murals every sprayed surface (its picture PaintGraffiti_Murals.png, own UVs)
# also writes Assets/_Game/Art/Arenas/PaintGraffiti_Floor.png, PaintGraffiti_Murals.png
# and Assets/_Game/Resources/PaintMaps/PaintGraffitiMask.txt (40 lines: '.' paint, '#' solid, 'b' paint but no bombs) from the corners and the obstacles' footprints
# usage: blender -b --factory-startup -t 4 --python ArtSource/Maps/_build/PaintGraffiti.py [-- preview=<dir>]   (preview: small copies of the two pictures)
import sys, os, math, random, json, zlib, struct
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy, bmesh
from mathutils import Vector, Matrix
import arena_lib as L
from arena_lib import MB, mk

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "PaintGraffiti.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "PaintGraffiti.blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "PaintGraffiti_report.json")
OUT_MASK = os.path.join(BASE, "Assets", "_Game", "Resources", "PaintMaps", "PaintGraffitiMask.txt")
OUT_FLOOR = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "PaintGraffiti_Floor.png")
OUT_MURALS = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "PaintGraffiti_Murals.png")
PREVIEW_DIR = next((a[8:] for a in ARGS if a.startswith("preview=")), None)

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
N_ = "PaintGraffiti"

H = 60.0          # half the play square
CELLS, CELL = 40, 3.0
SPAWN_R = 37.2    # PaintMode.SpawnPose: half * 0.62
RC = 12.0         # the play floor's corners are rounded off by this
SL = 2 * (H - RC) # a side's straight run
Z1 = 1.2          # street level: the pit wall's top, the terrace
T1 = 2.2          # the terrace's width in front of the ramps
RQ = 4.0          # quarter pipe radius
Z2 = Z1 + RQ      # deck level
DOUT = 10.0       # the park's outer edge (the fence), out from the pit wall
FENCE_TOP = Z2 + 2.4
SUN_EL, SUN_AZ = math.radians(52.0), math.radians(25.0)  # the light travels toward +x +y and down (Unity: a sun turned 52, 205)

# palette cells
CONC_A, CONC_B, CONC_C, CONC_DK, CONC_LT, CONC_XLT, JOINT = "9E9E98", "9A9A94", "9E9C94", "8E8E88", "B8B8B2", "D0CFC8", "7A7C74"
PAVE_A, PAVE_B, PAVE_C = "B9B8B0", "B8B8B2", "C9CCCF"
KERB = "D9D9D3"
STEEL, STEEL_LT, STEEL_DK, STEEL_XDK = "8F979F", "B6BDC4", "5A5F66", "2B2D33"
GALV, GALV_DK = "9AA0A8", "7A7F86"
PLY, PLY_B, PLY_DK, PLY_LT = "C48D55", "B07A45", "8A6A2E", "D9C79E"
BRICK = ["9C4F32", "8F4230", "A6402F", "AD5233"]
BRICK_DK = "7A3E30"
PLASTER = ["D8D1BE", "EBDDBE", "E2CFA3", "D9C79E", "F0ECE0", "C8B88C"]
ASPH_A, ASPH_B, ASPH_DK = "3A3C41", "34363C", "2B2D33"
ROAD_LINE, ROAD_Y = "D9D9D3", "F2C230"
GREEN = ["2F4A2B", "266B33", "3F7A3A", "4A8442", "5E9B4F", "6EAD4D"]
PINE_GREEN = ["2F3A27", "2F4A2B", "3B5A35"]   # firs and spruces: shade, mid, lit
GRASS = ["579940", "6FAE59", "4F8F45"]
TRUNK, TRUNK_DK = "5E3419", "4B3524"
SOIL = "4B3524"
GLASS = ["5F8FAE", "4F7FB0", "46657D", "3B4F60", "79C3E8", "2A3A47"]
FAR = ["8FB4D9", "A9C9E8", "B7C2CF", "9AA0A8", "8CBFE6", "A6ADB8", "C9CDD2", "6F7F95", "7A8FA0"]
FAR_WIN = ["A8D0FF", "BFEAFA", "8FB4D9", "6F8496", "C9CDD2"]
WARM, WARM2 = "FFE9A8", "FFE27A"
POOL = ["3380BF", "5CC8F2", "BFEAFA", "D2FCFF"]
# container and prop paints: main, dark
PAINTS = {
    "red": ("D62828", "A82A22"), "blue": ("2878F0", "1F47B8"), "yellow": ("F2C230", "D9AD33"), "green": ("3FAF5B", "1A8C40"),
    "orange": ("FF8A1F", "C9661A"), "teal": ("4AA58E", "5F7A6B"), "purple": ("7A3CFF", "40335A"), "magenta": ("F2268C", "6E2330"),
    "cyan": ("5CC8F2", "3380BF"), "white": ("EDEDEB", "C9CCCF"),
}
CONE, CONE_DK, CONE_W = "FF591A", "C9661A", "F2F2ED"

# helpers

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
    c = (sum(p[0] for p in poly) / n, sum(p[1] for p in poly) / n, (z0 + z1) / 2)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, away=c)
    if top:
        mb.face([(x, y, z1) for x, y in poly], top, hint=UP)
    if bottom:
        mb.face([(x, y, z0) for x, y in poly], bottom, hint=DOWN)

def cylinder(mb, cx, cy, r, z0, z1, n, col, top=None, bottom=None, a0=None):
    prism(mb, circle(n, r, cx, cy, PI / n if a0 is None else a0), z0, z1, col, top=top, bottom=bottom)

def lathe(mb, prof, n, cols, cx=0.0, cy=0.0, cap0=None, cap1=None, inward=False, a0=None):
    """Surface of revolution about the vertical through (cx, cy): prof is [(r, z)] bottom to top, cols one per band (a list: one per column)."""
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
            mb.face(q, col[i % len(col)] if isinstance(col, (list, tuple)) else col, hint=(nx, ny, nz))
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
            mb.face([r0[i], r0[j], r1[j], r1[i]], col[i % len(col)] if isinstance(col, (list, tuple)) else col, away=c)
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

def blob_fn(rnd, lobes=5, rough=0.22):
    """Star-shaped outline factor: f(angle) about 1."""
    ks = [(k, rnd.uniform(0, 2 * PI), rnd.uniform(0.3, 1.0) * rough / (1 + 0.5 * i)) for i, k in enumerate(rnd.sample(range(2, 9), lobes))]
    def f(a):
        return 1.0 + sum(amp * math.cos(k * a + ph) for k, ph, amp in ks)
    return f

# obstacles standing on the play floor (and the rounded-off corners): the mask's footprints
FOOT = []  # ("c", cx, cy, r) | ("p", [(x, y)...])
COLB = None  # their colliders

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

def obstacle(poly, height=3.0, collide=True):
    """Something standing on the play floor: its footprint for the mask and a plain prism for the cars."""
    poly = [tuple(p[:2]) for p in poly]
    if collide:
        prism(COLB, poly, -0.4, height, CONC_B, top=CONC_B)
    FOOT.append(("p", poly))

def obstacle_round(cx, cy, r, height=3.0):
    prism(COLB, circle(16, r / math.cos(PI / 16), cx, cy), -0.4, height, CONC_B, top=CONC_B)
    FOOT.append(("c", cx, cy, r))

def rim_sd(x, y):
    """Signed distance to the play floor's edge, the rounded square (inside negative)."""
    qx, qy = abs(x) - (H - RC), abs(y) - (H - RC)
    return math.hypot(max(qx, 0.0), max(qy, 0.0)) + min(max(qx, qy), 0.0) - RC

# pictures: numpy helpers

def rgb(hexstr):
    return np.array([int(hexstr[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], np.float32)

def nhash(i, j, seed):
    n = (i * 374761393 + j * 668265263 + seed * 982451653) & 0xffffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff
    return ((n ^ (n >> 16)) & 0xffff).astype(np.float32) / 65535.0

def nnoise(x, y, seed=0):
    """Value noise over arrays."""
    xf, yf = np.floor(x), np.floor(y)
    fx, fy = x - xf, y - yf
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    xi, yi = xf.astype(np.int64), yf.astype(np.int64)
    a, b, c, d = nhash(xi, yi, seed), nhash(xi + 1, yi, seed), nhash(xi, yi + 1, seed), nhash(xi + 1, yi + 1, seed)
    return (a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy).astype(np.float32)

def nstep(a, b, v):
    t = np.clip((v - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)

def write_png(path, img, flip=False):
    a = (np.clip(img, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8)
    if flip:
        a = a[::-1]
    n = a.shape[0]
    rows = a.reshape(n, -1).astype(np.int16)
    rows[1:] -= a.reshape(n, -1)[:-1]                                           # the "up" filter: a row as its difference from the one above
    raw = np.concatenate([np.full((n, 1), 2, np.uint8), (rows & 255).astype(np.uint8)], axis=1).tobytes()
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xffffffff)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", a.shape[1], n, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b""))

def shrink(img, k):
    n, m = img.shape[0] // k, img.shape[1] // k
    return img[:n * k, :m * k].reshape(n, k, m, k, 3).mean(axis=(1, 3))

def sd_segs(X, Y, segs):
    """Distance to the nearest of some line segments."""
    d = np.full(X.shape, 1e9, np.float32)
    for (ax, ay), (bx, by) in segs:
        dx, dy = bx - ax, by - ay
        l2 = dx * dx + dy * dy
        if l2 < 1e-10:
            d = np.minimum(d, np.hypot(X - ax, Y - ay))
        else:
            t = np.clip(((X - ax) * dx + (Y - ay) * dy) / l2, 0.0, 1.0)
            d = np.minimum(d, np.hypot(X - ax - dx * t, Y - ay - dy * t))
    return d

def sd_poly(X, Y, poly):
    """Signed distance to a polygon (inside negative)."""
    n = len(poly)
    d = sd_segs(X, Y, [(poly[i], poly[(i + 1) % n]) for i in range(n)])
    ins = np.zeros(X.shape, bool)
    for i in range(n):
        x0, y0 = poly[i]
        x1, y1 = poly[(i + 1) % n]
        if abs(y1 - y0) < 1e-12:
            continue
        ins ^= ((y0 > Y) != (y1 > Y)) & (X < x0 + (Y - y0) * (x1 - x0) / (y1 - y0))
    return np.where(ins, -d, d)

def ramp(cols, t):
    """A colour ramp over t in 0..1 through some colours."""
    t = np.clip(t, 0.0, 1.0) * (len(cols) - 1)
    out = np.zeros(t.shape + (3,), np.float32)
    for i in range(len(cols) - 1):
        w = np.clip(t - i, 0.0, 1.0)
        w = np.where((t >= i) & ((t < i + 1) | (i == len(cols) - 2)), w, np.where(t >= i + 1, 1.0, 0.0))
        if i == 0:
            out[:] = rgb(cols[0])
        out += (rgb(cols[i + 1]) - rgb(cols[i])) * w[..., None]
    return out

def tf(poly, x, y, s, rot=0.0, sx=1.0):
    ca, sa = math.cos(rot), math.sin(rot)
    return [(x + (ca * px * sx - sa * py) * s, y + (sa * px * sx + ca * py) * s) for px, py in poly]

def darker(hexstr, k=0.6):
    return "%02X%02X%02X" % tuple(int(int(hexstr[i:i + 2], 16) * k) for i in (0, 2, 4))

def lighter(hexstr, k=0.5):
    return "%02X%02X%02X" % tuple(int(int(hexstr[i:i + 2], 16) + (255 - int(hexstr[i:i + 2], 16)) * k) for i in (0, 2, 4))

# the murals' picture: every sprayed surface has its own patch (a Canvas, in metres) of one big sheet

ATLAS_N = 4096

class Atlas:
    def __init__(self):
        self.img = np.full((ATLAS_N, ATLAS_N, 3), 0.55, np.float32)   # rows run up (v), flipped when written
        self.shelves = []                                             # [y0, height, x cursor, x end]
        self.top = 0
        self.used = 0

    def split(self, heights):
        """Turns what is left of the last shelf into shelves of its own, one over the other, for lower patches."""
        y0, hh, x, x1 = self.shelves[-1]
        self.shelves[-1][3] = x
        for h in heights:
            assert h <= hh
            self.shelves.append([y0, h, x, x1])
            y0, hh = y0 + h, hh - h

    def alloc(self, wm, hm, ppm):
        pad = 3
        w, h = int(math.ceil(wm * ppm)), int(math.ceil(hm * ppm))
        W, Hh = w + 2 * pad, h + 2 * pad
        assert W <= ATLAS_N, "a patch %.1f m long does not fit the sheet" % wm
        fits = [q for q in self.shelves if Hh <= q[1] and q[2] + W <= q[3]]
        sh = min(fits, key=lambda q: q[1]) if fits else None
        if sh is None or sh[1] > Hh * 1.12:
            if self.top + Hh <= ATLAS_N:
                sh = [self.top, Hh, 0, ATLAS_N]
                self.top += Hh
                self.shelves.append(sh)
            else:
                assert sh is not None, "the murals' sheet is full: %d rows used, %d more wanted, shelves %s" % (self.top, Hh, [(x[1], x[3] - x[2]) for x in self.shelves])
        c = Canvas(self, sh[2] + pad, sh[0] + pad, w, h, wm, hm, pad)
        sh[2] += W
        self.used += W * Hh
        return c

class Canvas:
    """A patch of the sheet, drawn in metres: x along, y up."""
    def __init__(self, atlas, x0, y0, w, h, wm, hm, pad):
        self.A, self.x0, self.y0, self.w, self.h, self.W, self.Hm, self.pad = atlas, x0, y0, w, h, wm, hm, pad
        self.sx, self.sy = w / wm, h / hm
        self.px = 1.0 / min(self.sx, self.sy)

    def uv(self, x, y):
        return ((self.x0 + x * self.sx) / ATLAS_N, (self.y0 + y * self.sy) / ATLAS_N)

    def win(self, x0, x1, y0, y1):
        m = 2.5 * self.px
        i0, i1 = max(-self.pad, int(math.floor((x0 - m) * self.sx))), min(self.w + self.pad, int(math.ceil((x1 + m) * self.sx)))
        j0, j1 = max(-self.pad, int(math.floor((y0 - m) * self.sy))), min(self.h + self.pad, int(math.ceil((y1 + m) * self.sy)))
        if i1 <= i0 or j1 <= j0:
            return None
        Xg, Yg = np.meshgrid((np.arange(i0, i1, dtype=np.float32) + 0.5) / self.sx, (np.arange(j0, j1, dtype=np.float32) + 0.5) / self.sy)
        return (slice(self.y0 + j0, self.y0 + j1), slice(self.x0 + i0, self.x0 + i1)), Xg, Yg

    def all(self):
        return self.win(-1.0, self.W + 1.0, -1.0, self.Hm + 1.0)

    def lay(self, sl, col, a):
        part = self.A.img[sl]
        c = rgb(col) if isinstance(col, str) else col
        part += (c - part) * a[..., None]

    def cov(self, d, soft=0.0):
        w = self.px * 0.75 + soft
        t = np.clip(0.5 - d / (2 * w), 0.0, 1.0)
        return t * t * (3 - 2 * t)

    def draw(self, box_, fn, col, k=1.0, soft=0.0, out=None, ow=0.05, grow=0.0):
        """A shape by its signed distance fn(X, Y), with an outline round it if asked."""
        w = self.win(box_[0] - grow - ow - soft * 2, box_[1] + grow + ow + soft * 2, box_[2] - grow - ow - soft * 2, box_[3] + grow + ow + soft * 2)
        if not w:
            return
        sl, Xg, Yg = w
        d = fn(Xg, Yg) - grow
        if out:
            self.lay(sl, out, self.cov(d - ow, soft) * k)
        self.lay(sl, col(Xg, Yg) if callable(col) else col, self.cov(d, soft) * k)

    def poly(self, poly, col, out=None, ow=0.05, grow=0.0, k=1.0, soft=0.0):
        xs, ys = [p[0] for p in poly], [p[1] for p in poly]
        self.draw((min(xs), max(xs), min(ys), max(ys)), lambda Xg, Yg: sd_poly(Xg, Yg, poly), col, k=k, soft=soft, out=out, ow=ow, grow=grow)

    def disc(self, x, y, r, col, out=None, ow=0.05, k=1.0, soft=0.0):
        self.draw((x - r, x + r, y - r, y + r), lambda Xg, Yg: np.hypot(Xg - x, Yg - y) - r, col, k=k, soft=soft, out=out, ow=ow)

    def rect(self, x0, x1, y0, y1, col, k=1.0, soft=0.0, out=None, ow=0.05, rad=0.0):
        cx, cy, hx, hy = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2 - rad, (y1 - y0) / 2 - rad
        def fn(Xg, Yg):
            qx, qy = np.abs(Xg - cx) - hx, np.abs(Yg - cy) - hy
            return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - rad
        self.draw((x0, x1, y0, y1), fn, col, k=k, soft=soft, out=out, ow=ow)

    def stroke(self, pts, r, col, k=1.0, soft=0.0, out=None, ow=0.04):
        xs, ys = [p[0] for p in pts], [p[1] for p in pts]
        segs = list(zip(pts[:-1], pts[1:])) if len(pts) > 1 else [(pts[0], pts[0])]
        self.draw((min(xs) - r, max(xs) + r, min(ys) - r, max(ys) + r), lambda Xg, Yg: sd_segs(Xg, Yg, segs) - r, col, k=k, soft=soft, out=out, ow=ow)

def arc_pts(cx, cy, rx, ry, a0, a1, n):
    return [(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * k / n)), cy + ry * math.sin(math.radians(a0 + (a1 - a0) * k / n))) for k in range(n + 1)]

# the letters' skeletons (width, strokes) in a box one high: thick round strokes on them make bubble letters
FONT = {
    "A": (0.66, [[(0, 0), (0.33, 1), (0.66, 0)], [(0.14, 0.34), (0.52, 0.34)]]),
    "B": (0.58, [[(0, 0), (0, 1)], [(0, 1)] + arc_pts(0.3, 0.76, 0.26, 0.24, 90, -90, 6) + [(0, 0.52)], [(0, 0.52)] + arc_pts(0.3, 0.26, 0.3, 0.26, 90, -90, 6) + [(0, 0)]]),
    "C": (0.6, [arc_pts(0.34, 0.5, 0.34, 0.5, 50, 310, 10)]),
    "D": (0.62, [[(0, 0), (0, 1)], [(0, 1)] + arc_pts(0.22, 0.5, 0.4, 0.5, 90, -90, 8) + [(0, 0)]]),
    "E": (0.52, [[(0.52, 1), (0, 1), (0, 0), (0.52, 0)], [(0, 0.5), (0.4, 0.5)]]),
    "F": (0.52, [[(0.52, 1), (0, 1), (0, 0)], [(0, 0.5), (0.4, 0.5)]]),
    "G": (0.66, [arc_pts(0.34, 0.5, 0.34, 0.5, 55, 325, 10) + [(0.66, 0.44), (0.38, 0.44)]]),
    "H": (0.62, [[(0, 0), (0, 1)], [(0.62, 0), (0.62, 1)], [(0, 0.5), (0.62, 0.5)]]),
    "I": (0.0, [[(0, 0), (0, 1)]]),
    "İ": (0.0, [[(0, 0), (0, 0.8)], [(0, 1.16), (0, 1.17)]]),
    "K": (0.6, [[(0, 0), (0, 1)], [(0.58, 1), (0, 0.42)], [(0.2, 0.6), (0.6, 0)]]),
    "L": (0.5, [[(0, 1), (0, 0), (0.5, 0)]]),
    "M": (0.8, [[(0, 0), (0, 1), (0.4, 0.42), (0.8, 1), (0.8, 0)]]),
    "N": (0.64, [[(0, 0), (0, 1), (0.64, 0), (0.64, 1)]]),
    "O": (0.66, [arc_pts(0.33, 0.5, 0.33, 0.5, 0, 360, 12)]),
    "P": (0.58, [[(0, 0), (0, 1)], [(0, 1)] + arc_pts(0.3, 0.73, 0.28, 0.27, 90, -90, 6) + [(0, 0.46)]]),
    "R": (0.6, [[(0, 0), (0, 1)], [(0, 1)] + arc_pts(0.3, 0.73, 0.28, 0.27, 90, -90, 6) + [(0, 0.46)], [(0.26, 0.46), (0.6, 0)]]),
    "S": (0.58, [arc_pts(0.29, 0.75, 0.27, 0.25, 30, 270, 7) + arc_pts(0.29, 0.25, 0.29, 0.25, 90, -150, 7)[1:]]),
    "T": (0.64, [[(0, 1), (0.64, 1)], [(0.32, 1), (0.32, 0)]]),
    "U": (0.62, [[(0, 1), (0, 0.32)] + arc_pts(0.31, 0.32, 0.31, 0.32, 180, 360, 7) + [(0.62, 1)]]),
    "V": (0.64, [[(0, 1), (0.32, 0), (0.64, 1)]]),
    "Y": (0.64, [[(0, 1), (0.32, 0.48), (0.64, 1)], [(0.32, 0.48), (0.32, 0)]]),
    "Z": (0.6, [[(0, 1), (0.6, 1), (0, 0), (0.6, 0)]]),
    "!": (0.0, [[(0, 1), (0, 0.4)], [(0, 0.0), (0, 0.01)]]),
    "3": (0.56, [arc_pts(0.28, 0.75, 0.28, 0.25, 150, -90, 7), arc_pts(0.28, 0.26, 0.3, 0.26, 90, -150, 7)]),
    "4": (0.62, [[(0.46, 0), (0.46, 1), (0, 0.32), (0.62, 0.32)]]),
    " ": (0.12, []),
}

# a piece's paints: the fill bottom to top, its outline, the halo round that, the block shadow, the cloud behind
STYLES = [
    dict(fill=["FF6A00", "FFC81F", "FFF48A"], out="15120F", outer="FFFFFF", shadow="6B1FA8", cloud="1CC4F0"),
    dict(fill=["2636D8", "1CB4FF", "C4F6FF"], out="0E1026", outer="FFFFFF", shadow="E81F8C", cloud="FFD21F"),
    dict(fill=["1A9438", "98E62A", "F6FF96"], out="0E160E", outer="FFFFFF", shadow="2330A8", cloud="B03CF0"),
    dict(fill=["DA1474", "FF6FB5", "FFD8EA"], out="26081A", outer="FFF27A", shadow="2636D8", cloud="2AD2BC"),
    dict(fill=["8794A4", "E6ECF2", "FFFFFF"], out="0E0E10", outer="E8261F", shadow="101014", cloud="F03A2A"),
    dict(fill=["C01212", "FF581F", "FFC41F"], out="180808", outer="FFFFFF", shadow="14141E", cloud="2ADC9C"),
    dict(fill=["6418CC", "BE4EFF", "FFBEFF"], out="120626", outer="B8FF3C", shadow="0E7888", cloud="FF8A1F"),
    dict(fill=["0C8484", "2ADEC6", "E4FFF6"], out="061E1C", outer="FFFFFF", shadow="E44E1C", cloud="FFE23C"),
]
SPRAY = ["F03A2A", "FF8A1F", "FFD21F", "98E62A", "1A9438", "2ADEC6", "1CB4FF", "2636D8", "BE4EFF", "FF6FB5", "FFFFFF", "15120F"]
WORDS = ["BOYA", "GAZ!", "DRIFT", "TURBO", "PARK", "VRUM", "RENK", "KAOS", "HIZ", "FREN", "PATEN", "ASFALT", "LASTİK", "SPREY", "34", "YANLA", "TAM GAZ", "PARTİ", "NİTRO", "KRAL"]
TAGS = ["GAZ", "BOYA", "KAOS", "34", "VRUM", "HIZ", "RENK", "ZAP", "KRAL", "TOZ"]

def glyph_segs(ch, ox, oy, s, rot):
    w, strokes = FONT[ch]
    ca, sa = math.cos(rot), math.sin(rot)
    segs = []
    for st in strokes:
        P = []
        for x, y in st:
            x, y = (x - w / 2) * s, (y - 0.5) * s
            P.append((ox + ca * x - sa * y, oy + sa * x + ca * y))
        segs += list(zip(P[:-1], P[1:]))
    return segs

def seg_box(segs, m):
    xs = [p[0] for s in segs for p in s]
    ys = [p[1] for s in segs for p in s]
    return (min(xs) - m, max(xs) + m, min(ys) - m, max(ys) + m)

def piece(c, word, x0, x1, y0, y1, st, rnd, shadow=True, cloud=True, sparkle=True, drips=True, thick=0.15, bounce=1.0):
    """A bubble-letter piece fitted into a box: cloud, block shadow, then each letter over the last with halo, outline, fill and shine."""
    adv = [FONT[ch][0] + 2 * thick - 0.04 for ch in word]
    total = sum(adv)
    s = min((y1 - y0) / (1 + 2 * thick + 0.14), (x1 - x0) / total)
    r = thick * s
    xs = (x0 + x1) / 2 - total * s / 2
    cy = (y0 + y1) / 2
    letters = []
    for i, ch in enumerate(word):
        gx = xs + adv[i] * s / 2
        xs += adv[i] * s
        if not FONT[ch][1]:
            continue
        gy = cy + (0.05 if i % 2 else -0.05) * s * rnd.uniform(0.3, 1.0) * bounce
        letters.append(glyph_segs(ch, gx, gy, s * rnd.uniform(0.95, 1.05), rnd.uniform(-0.1, 0.1) * bounce))
    every = [sg for segs in letters for sg in segs]
    bx = seg_box(every, r)
    if cloud and st.get("cloud"):
        discs = []
        for segs in letters:
            b = seg_box(segs, 0.0)
            discs.append(((b[0] + b[1]) / 2 + rnd.uniform(-0.1, 0.1) * s, (b[2] + b[3]) / 2 + rnd.uniform(-0.12, 0.12) * s, (0.5 * s + r) * rnd.uniform(1.12, 1.4)))
        def fn(Xg, Yg, discs=discs):
            d = np.full(Xg.shape, 1e9, np.float32)
            for px, py, pr in discs:
                d = np.minimum(d, np.hypot(Xg - px, Yg - py) - pr)
            return d
        m = 0.95 * s
        cb = (bx[0] - m, bx[1] + m, bx[2] - m, bx[3] + m)
        c.draw(cb, fn, st["cloud"], out=darker(st["cloud"], 0.45), ow=0.045 * s)
        c.draw(cb, lambda Xg, Yg: fn(Xg + 0.06 * s, Yg - 0.06 * s) + 0.16 * s, lighter(st["cloud"], 0.35))
    if shadow and st.get("shadow"):
        steps, dd = 5, 0.032 * s
        def fn2(Xg, Yg):
            d = np.full(Xg.shape, 1e9, np.float32)
            for k in range(1, steps + 1):
                d = np.minimum(d, sd_segs(Xg - k * dd, Yg + k * dd, every))
            return d - r - 0.045 * s
        c.draw((bx[0], bx[1] + steps * dd, bx[2] - steps * dd, bx[3]), fn2, st["shadow"], out=st["out"], ow=0.02 * s)
    lo, hi = cy - 0.5 * s - r, cy + 0.5 * s + r
    wob = rnd.uniform(0, 6.0)
    for segs in letters:
        b = seg_box(segs, r)
        if st.get("outer"):
            c.draw(b, lambda Xg, Yg: sd_segs(Xg, Yg, segs) - r, st["outer"], grow=0.1 * s)
        def fill(Xg, Yg):
            return ramp(st["fill"], (Yg - lo) / (hi - lo) + 0.07 * np.sin(Xg * 5.0 / s + wob))
        c.draw(b, lambda Xg, Yg: sd_segs(Xg, Yg, segs) - r, fill, out=st["out"], ow=0.05 * s)
        w = c.win(*b)
        if w:
            sl, Xg, Yg = w
            m, sh = 0.3 * r, 0.2 * r
            d0 = sd_segs(Xg, Yg, segs) - r
            d1 = sd_segs(Xg - sh, Yg + sh, segs) - r
            c.lay(sl, "FFFFFF", c.cov(d0 + m) * (1.0 - c.cov(d1 + m)) * 0.92)
    if drips:
        lowest = sorted((p for sg in every for p in sg), key=lambda p: p[1])[:max(2, len(every) // 3)]
        for px, py in rnd.sample(lowest, min(len(lowest), rnd.randint(2, 4))):
            ln = rnd.uniform(0.25, 0.9) * s * 0.5
            wd = rnd.uniform(0.018, 0.03) * s
            c.stroke([(px, py), (px, py - r - ln)], wd, st["fill"][0])
            c.disc(px, py - r - ln, wd * 1.5, st["fill"][0])
    if sparkle:
        for _ in range(rnd.randint(2, 4)):
            px, py = rnd.uniform(bx[0], bx[1]), rnd.uniform(cy + 0.25 * s, bx[3] + 0.1 * s)
            star4(c, px, py, rnd.uniform(0.12, 0.22) * s, "FFFFFF")
    return bx

def star4(c, x, y, R, col):
    c.poly([(x + (R if k % 2 == 0 else R * 0.2) * math.cos(k * PI / 4), y + (R if k % 2 == 0 else R * 0.2) * math.sin(k * PI / 4)) for k in range(8)], col)

def st_star(c, x, y, R, col, rnd, out="15120F"):
    rot = rnd.uniform(0, 1.2)
    c.poly([(x + (R if k % 2 == 0 else R * 0.46) * math.cos(rot + k * PI / 5), y + (R if k % 2 == 0 else R * 0.46) * math.sin(rot + k * PI / 5)) for k in range(10)],
           col, out=out, ow=R * 0.1, grow=R * 0.05)

def st_heart(c, x, y, R, col, rnd, out="15120F"):
    P = []
    for k in range(28):
        t = 2 * PI * k / 28
        P.append((16 * math.sin(t) ** 3 / 17.0, (13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)) / 17.0 + 0.15))
    P = tf(P, x, y, R, rnd.uniform(-0.25, 0.25))
    c.poly(P, col, out=out, ow=R * 0.1)
    c.stroke(tf([(-0.55, 0.45), (-0.35, 0.68)], x, y, R), R * 0.07, "FFFFFF")

def st_bolt(c, x, y, R, col, rnd, out="15120F"):
    P = [(0.35, 1.0), (0.78, 1.0), (0.55, 0.58), (0.86, 0.58), (0.28, -0.05), (0.42, 0.42), (0.14, 0.42)]
    c.poly(tf([(px - 0.5, py - 0.5) for px, py in P], x, y, R * 2.0, rnd.uniform(-0.3, 0.3)), col, out=out, ow=R * 0.1, grow=R * 0.03)

def st_crown(c, x, y, R, col, rnd, out="15120F"):
    rot = rnd.uniform(-0.2, 0.2)
    P = [(-0.5, -0.35), (0.5, -0.35), (0.62, 0.4), (0.27, 0.02), (0.0, 0.5), (-0.27, 0.02), (-0.62, 0.4)]
    c.poly(tf(P, x, y, R * 1.6, rot), col, out=out, ow=R * 0.1, grow=R * 0.04)
    for px, py in tf([(0.62, 0.4), (0.0, 0.5), (-0.62, 0.4)], x, y, R * 1.6, rot):
        c.disc(px, py, R * 0.15, "FFFFFF", out=out, ow=R * 0.07)

def st_arrow(c, x, y, R, col, rnd, out="15120F", rot=None):
    P = [(-1.0, -0.2), (0.15, -0.2), (0.15, -0.5), (1.0, 0.0), (0.15, 0.5), (0.15, 0.2), (-1.0, 0.2)]
    c.poly(tf(P, x, y, R, rnd.uniform(-0.5, 0.5) if rot is None else rot), col, out=out, ow=R * 0.1, grow=R * 0.08)

def st_can(c, x, y, R, col, rnd, out="15120F"):
    """A spray can with a face, a puff of paint from its cap."""
    rot = rnd.uniform(-0.3, 0.3)
    ca, sa = math.cos(rot), math.sin(rot)
    def at(px, py):
        return (x + (ca * px - sa * py) * R, y + (sa * px + ca * py) * R)
    puff = rnd.choice([s for s in SPRAY[:10] if s != col])
    for k in range(7):
        px, py = at(-0.75 - 0.22 * k + rnd.uniform(-0.1, 0.1), 1.28 + rnd.uniform(-0.12, 0.12) * (k + 1))
        c.disc(px, py, R * (0.16 + 0.07 * k), puff, soft=R * 0.04, k=0.9 - 0.07 * k)
    c.poly([at(-0.5, -1.0), at(0.5, -1.0), at(0.5, 0.75), at(-0.5, 0.75)], col, out=out, ow=R * 0.1, grow=R * 0.06)
    c.poly([at(-0.5, -0.55), at(0.5, -0.55), at(0.5, -0.25), at(-0.5, -0.25)], "FFFFFF")
    c.poly([at(-0.42, 0.75), at(0.42, 0.75), at(0.3, 1.0), at(-0.3, 1.0)], "D8DCE0", out=out, ow=R * 0.08)
    c.poly([at(-0.2, 1.0), at(0.2, 1.0), at(0.2, 1.3), at(-0.2, 1.3)], "FFFFFF", out=out, ow=R * 0.08)
    for sx_ in (-0.2, 0.2):
        px, py = at(sx_, 0.3)
        c.disc(px, py, R * 0.17, "FFFFFF", out=out, ow=R * 0.05)
        qx, qy = at(sx_ + 0.04, 0.27)
        c.disc(qx, qy, R * 0.08, out)
    c.stroke([at(-0.2, -0.02), at(-0.08, -0.12), at(0.08, -0.12), at(0.2, -0.02)], R * 0.045, out)
    c.stroke([at(-0.36, -0.9), at(-0.36, 0.6)], R * 0.05, "FFFFFF", k=0.6)

def st_monster(c, x, y, R, col, rnd, out="15120F"):
    """A blob with eyes and teeth."""
    f = blob_fn(rnd, lobes=4, rough=0.16)
    c.poly([(x + R * f(t) * math.cos(t), y + R * 0.9 * f(t) * math.sin(t)) for t in (2 * PI * i / 36 for i in range(36))], col, out=out, ow=R * 0.09)
    eyes = rnd.choice([1, 2, 2, 3])
    for k in range(eyes):
        ex = x + (k - (eyes - 1) / 2) * R * 0.55
        ey = y + R * rnd.uniform(0.22, 0.4)
        er = R * (0.3 if eyes == 1 else 0.2)
        c.disc(ex, ey, er, "FFFFFF", out=out, ow=R * 0.05)
        c.disc(ex + er * 0.25, ey - er * 0.15, er * 0.48, out)
        c.disc(ex + er * 0.1, ey + er * 0.05, er * 0.15, "FFFFFF")
    mw = R * 0.55
    my = y - R * 0.3
    c.poly([(x - mw, my), (x + mw, my)] + [(x + mw * math.cos(t), my - R * 0.38 * math.sin(t)) for t in (PI * i / 10 for i in range(1, 10))], out)
    for k in range(4):
        tx = x - mw + (k + 0.5) * mw / 2
        c.poly([(tx - mw * 0.2, my), (tx + mw * 0.2, my), (tx, my - R * 0.17)], "FFFFFF")

STICKERS = [st_star, st_heart, st_bolt, st_crown, st_arrow, st_can, st_monster]

def tag(c, x, y, w, h, col, rnd, r=None):
    """A quick scribbled tag: a looping line and a flick under it."""
    r = r or max(0.016, h * 0.045)
    f1, f2, p1, p2 = rnd.uniform(2.5, 4.5), rnd.uniform(5.0, 9.0), rnd.uniform(0, 6), rnd.uniform(0, 6)
    n = 46
    P = []
    for k in range(n + 1):
        t = k / n
        P.append((x + w * (t + 0.07 * math.sin(2 * PI * f2 * t + p2)), y + h * (0.55 + 0.4 * math.sin(2 * PI * f1 * t + p1) * (0.6 + 0.4 * math.cos(2 * PI * t)))))
    c.stroke(P, r, col)
    c.stroke([(x - 0.05 * w, y + 0.12 * h), (x + 0.5 * w, y + 0.02 * h), (x + 1.08 * w, y + 0.2 * h)], r * 0.9, col)
    if rnd.random() < 0.5:
        star4(c, x + w * 1.08, y + h * 0.85, h * 0.16, col)

def field(c, x0, x1, y0, y1, a, b, rnd, pattern=None):
    """A sprayed backdrop: a lobed patch of colour, plain or with stripes, a burst, dots or a fade, feathered at its edge."""
    cx, cy, rx, ry = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2, (y1 - y0) / 2
    f = blob_fn(rnd, lobes=5, rough=0.1)
    pattern = pattern or rnd.choice(["plain", "stripes", "burst", "dots", "fade", "fade"])
    w = c.win(x0 - 0.5, x1 + 0.5, y0 - 0.5, y1 + 0.5)
    if not w:
        return
    sl, Xg, Yg = w
    dx, dy = (Xg - cx) / rx, (Yg - cy) / ry
    ang = np.arctan2(dy, dx)
    lob = 1.0 + sum(amp * np.cos(k * ang + ph) for k, ph, amp in ((3, rnd.uniform(0, 6), 0.05), (5, rnd.uniform(0, 6), 0.04), (8, rnd.uniform(0, 6), 0.025)))
    # a squarish patch (the 4-norm), so it fills its slot
    d = ((np.abs(dx) ** 4 + np.abs(dy) ** 4) ** 0.25 - 0.96 * lob) * min(rx, ry)
    if pattern == "stripes":
        t = nstep(-0.04, 0.04, np.sin((Xg + Yg * 0.8) * 2 * PI / rnd.uniform(0.9, 1.5)))
    elif pattern == "burst":
        t = nstep(-0.08, 0.08, np.sin(np.arctan2(Yg - (cy - ry * 0.6), Xg - cx) * rnd.choice([12, 16, 20])))
    elif pattern == "dots":
        p = rnd.uniform(0.4, 0.6)
        gx, gy = (Xg / p) % 1.0 - 0.5, (Yg / p + 0.5 * np.floor(Xg / p)) % 1.0 - 0.5
        t = nstep(0.02, -0.02, np.hypot(gx, gy) - (0.16 + 0.22 * np.clip((Yg - y0) / (y1 - y0), 0, 1)))
    elif pattern == "fade":
        t = np.clip((Yg - y0) / (y1 - y0) + 0.12 * np.sin(Xg * 1.3), 0, 1)
    else:
        t = np.zeros(Xg.shape, np.float32)
    col = rgb(a) + (rgb(b) - rgb(a)) * t[..., None]
    c.lay(sl, col, c.cov(d, soft=0.07) * 0.96)

def throwup(c, x0, x1, y0, y1, rnd):
    """Two or three fat letters in one colour, quick."""
    col = rnd.choice(["FFFFFF", "E6ECF2", "FFD21F", "FF6FB5", "1CB4FF", "98E62A", "FF8A1F"])
    st = dict(fill=[col, col, lighter(col, 0.5)], out="15120F", outer=None, shadow="15120F", cloud=None)
    piece(c, rnd.choice(TAGS)[:3], x0, x1, y0, y1, st, rnd, cloud=False, sparkle=False, drips=rnd.random() < 0.5, thick=0.19)

# what each kind of surface gets

CONC_PAINT = ["A9A69E", "A3A199", "ADA9A0"]

def concrete(c, g0, tone=0, forms=2.4, grime=True):
    """Cast concrete, seamless along the park's edge (g0: where the patch starts along it): formwork joints, tie holes, streaks from the top."""
    sl, Xg, Yg = c.all()
    G = Xg + g0
    n = nnoise(G / 2.3, Yg / 2.3, 41) * 0.5 + nnoise(G / 0.55, Yg / 0.55, 42) * 0.3 + nnoise(G / 0.13, Yg / 0.13, 43) * 0.2
    img = rgb(CONC_PAINT[tone % 3]) * (0.9 + 0.2 * n)[..., None]
    streak = nstep(0.55, 0.9, nnoise(G / 0.35, Yg / 6.0, 44)) * nstep(0.0, 0.5, nnoise(G / 3.0, Yg / 3.0, 45))
    img *= (1.0 - 0.16 * streak)[..., None]
    if forms:
        jd = np.abs((G / forms) % 1.0 - 0.5) * forms
        img *= (1.0 - 0.2 * nstep(forms / 2 - 0.035, forms / 2 - 0.01, jd))[..., None]
    if grime:
        img *= (1.0 - 0.22 * nstep(0.45, 0.0, Yg) * (0.6 + 0.4 * nnoise(G / 0.8, Yg / 0.3, 46)))[..., None]
    c.A.img[sl] = img

def weather(c, g0, k=1.0):
    """Paint on a rough wall: it thins over the pores and fades in patches."""
    sl, Xg, Yg = c.all()
    G = Xg + g0
    part = c.A.img[sl]
    part *= (1.0 - 0.07 * k * nnoise(G / 0.09, Yg / 0.09, 51) - 0.06 * k * nnoise(G / 1.7, Yg / 1.7, 52))[..., None]
    part += 0.02

def scatter(c, x0, x1, y0, y1, rnd, n, big=0.5):
    """Tags, small stickers and spatter in the gaps."""
    for _ in range(n):
        x, y = rnd.uniform(x0, x1), rnd.uniform(y0, y1)
        kind = rnd.random()
        col = rnd.choice(SPRAY)
        if kind < 0.5:
            h = rnd.uniform(0.3, 0.7) * big * 2
            tag(c, x, y, h * rnd.uniform(1.6, 2.6), h, col, rnd)
        elif kind < 0.8:
            rnd.choice(STICKERS[:5])(c, x, y, rnd.uniform(0.18, 0.4) * big * 2, rnd.choice(SPRAY[:10]), rnd)
        else:
            for _ in range(rnd.randint(4, 9)):
                c.disc(x + rnd.gauss(0, 0.25), y + rnd.gauss(0, 0.25), rnd.uniform(0.02, 0.07), col, soft=0.01)

def paint_face(c, g0, rnd, words, styles, lo=0.12, hi=0.95):
    """A ramp's face or a wall: pieces side by side on sprayed backdrops, characters between them, tags in the gaps."""
    concrete(c, g0, tone=rnd.randint(0, 2))
    Lc, Hc = c.W, c.Hm
    n = max(1, int(round(Lc / rnd.uniform(10.0, 13.5))))
    y0, y1 = Hc * lo, Hc * hi
    scatter(c, 0.3, Lc - 1.5, y0, y1 - 0.5, rnd, int(Lc / 2.2), big=0.5)
    for i in range(n):
        a, b = Lc * i / n + 0.35, Lc * (i + 1) / n - 0.35
        st = styles.pop(0)
        styles.append(st)
        word = words.pop(0)
        words.append(word)
        if rnd.random() < 0.8:
            field(c, a + 0.1, b - 0.1, y0 + 0.15, y1 - 0.1, rnd.choice(SPRAY[:10]) if rnd.random() < 0.4 else st["cloud"], rnd.choice(SPRAY[:10]), rnd)
        ch = rnd.random() < 0.55 and b - a > 7.0
        wa, wb = (a + 2.6, b) if ch and i % 2 == 0 else (a, b - 2.6) if ch else (a, b)
        piece(c, word, wa + 0.5, wb - 0.5, y0 + 0.55, y1 - 0.35, st, rnd, cloud=rnd.random() < 0.6)
        if ch:
            sx_ = a + 1.4 if i % 2 == 0 else b - 1.4
            rnd.choice(STICKERS[2:])(c, sx_, (y0 + y1) / 2 + rnd.uniform(-0.3, 0.3), min(1.15, (y1 - y0) * 0.26), rnd.choice(SPRAY[:10]), rnd)
    scatter(c, 0.3, Lc - 1.5, y0 * 0.6, y0 + 0.6, rnd, int(Lc / 4), big=0.32)
    weather(c, g0)

def paint_pit(c, g0, rnd):
    """The pit wall: a low band of throw-ups, tags, stickers and buffed patches."""
    concrete(c, g0, tone=1, forms=3.0)
    Lc, Hc = c.W, c.Hm
    x = 0.3
    while x < Lc - 1.2:
        kind = rnd.random()
        if kind < 0.3:
            w = min(rnd.uniform(1.8, 3.0), Lc - x - 0.2)
            throwup(c, x, x + w, 0.14, Hc - 0.06, rnd)
        elif kind < 0.55:
            w = min(rnd.uniform(1.2, 2.2), Lc - x - 0.3)
            tag(c, x, rnd.uniform(0.25, 0.4), w, rnd.uniform(0.45, 0.65), rnd.choice(SPRAY), rnd)
        elif kind < 0.72:
            w = 0.9
            rnd.choice(STICKERS)(c, x + 0.45, Hc * 0.52, rnd.uniform(0.26, 0.36), rnd.choice(SPRAY[:10]), rnd)
        elif kind < 0.84:
            w = min(rnd.uniform(1.5, 3.0), Lc - x - 0.2)
            c.rect(x, x + w, 0.1, Hc - rnd.uniform(0.05, 0.3), rnd.choice(["B4B0A6", "9C9A94", "C2B8A2", "A8B0B4", "B8A8A0"]), k=0.9, soft=0.02)
            if rnd.random() < 0.7:
                tag(c, x + 0.15, 0.3, w - 0.4, 0.5, rnd.choice(SPRAY), rnd)
        else:
            w = min(rnd.uniform(1.6, 2.6), Lc - x - 0.2)
            a, b = rnd.sample(SPRAY[:10], 2)
            n = max(3, int(w / 0.3))
            for k in range(n):
                for j in range(2):
                    c.rect(x + w * k / n, x + w * (k + 1) / n, 0.34 + 0.26 * j, 0.6 + 0.26 * j, a if (k + j) % 2 else b, k=0.95)
        x += w + rnd.uniform(0.15, 0.9)
    weather(c, g0)

def paint_container(c, col, rnd, word, st, door=False):
    """A container's side: its paint over the corrugations, rust along the bottom, a piece across it."""
    sl, Xg, Yg = c.all()
    rib = np.abs((Xg / 0.3) % 1.0 - 0.5)
    shade = 0.88 + 0.16 * nstep(0.1, 0.22, rib) + 0.05 * (nnoise(Xg / 1.9, Yg / 1.9, 61) - 0.5)
    img = rgb(col) * shade[..., None]
    rust = nstep(0.5, 0.85, nnoise(Xg / 0.5, Yg / 1.6, 62)) * nstep(0.9, 0.0, Yg) * 0.7
    img += (rgb("6E3A1C") - img) * rust[..., None]
    c.A.img[sl] = img
    c.rect(-1, c.W + 1, c.Hm - 0.14, c.Hm + 1, darker(col, 0.72))
    c.rect(-1, c.W + 1, -1, 0.14, darker(col, 0.6))
    if word:
        if rnd.random() < 0.55:
            field(c, 0.5, c.W - 0.5, 0.25, c.Hm - 0.25, st["cloud"], rnd.choice(SPRAY[:10]), rnd)
        piece(c, word, 0.5, c.W - 0.5, 0.28, c.Hm - 0.2, st, rnd, cloud=False)
        scatter(c, 0.2, c.W - 1.0, 0.2, c.Hm - 0.6, rnd, int(c.W / 3), big=0.3)
    else:
        scatter(c, 0.2, c.W - 1.0, 0.3, c.Hm - 0.6, rnd, int(c.W / 1.2) + 1, big=0.42)
    weather(c, 0.0, k=0.6)

def paint_brick(c, rnd, a="A4573A", b="8E4630"):
    sl, Xg, Yg = c.all()
    row = np.floor(Yg / 0.16)
    bx = (Xg / 0.46 + 0.5 * (row % 2))
    tone = nhash(np.floor(bx).astype(np.int64), row.astype(np.int64), 71)
    img = rgb(a) + (rgb(b) - rgb(a)) * tone[..., None]
    mortar = np.maximum(nstep(0.44, 0.49, np.abs(bx % 1.0 - 0.5)), nstep(0.42, 0.49, np.abs((Yg / 0.16) % 1.0 - 0.5)))
    img += (rgb("B8AC9C") - img) * (mortar * 0.8)[..., None]
    c.A.img[sl] = img * (0.94 + 0.12 * nnoise(Xg / 2.5, Yg / 2.5, 72))[..., None]

def paint_big_sun(c, rnd):
    """A building's end wall: a sunburst over a skyline, the park's word across it, a can beside."""
    Wc, Hc = c.W, c.Hm
    sl, Xg, Yg = c.all()
    sky = ramp(["FF7A3C", "FFC83C", "3CC8E0", "2A6EE0"], Yg / Hc)
    ray = nstep(-0.1, 0.1, np.sin(np.arctan2(Yg - Hc * 0.2, Xg - Wc * 0.5) * 18))
    c.A.img[sl] = sky * (1.0 + 0.1 * ray)[..., None]
    c.disc(Wc * 0.5, Hc * 0.2, Hc * 0.24, "FFF27A", out="FFFFFF", ow=0.12)
    x = -0.5
    while x < Wc + 0.5:
        w, h = rnd.uniform(0.9, 1.8), rnd.uniform(0.1, 0.2) * Hc
        c.rect(x, x + w, -1, h, "2A1848")
        for k in range(int(h / 0.5)):
            if rnd.random() < 0.5:
                c.rect(x + 0.25, x + w - 0.25, 0.25 + 0.5 * k, 0.45 + 0.5 * k, "FFD21F")
        x += w
    piece(c, "BOYA", 0.8, Wc - 0.8, Hc * 0.36, Hc * 0.82, STYLES[0], rnd, cloud=False, bounce=1.2)
    st_can(c, Wc * 0.8, Hc * 0.22, Hc * 0.1, "F03A2A", rnd)
    st_monster(c, Wc * 0.17, Hc * 0.2, Hc * 0.1, "98E62A", rnd)
    for _ in range(9):
        star4(c, rnd.uniform(0.5, Wc - 0.5), rnd.uniform(Hc * 0.8, Hc - 0.4), rnd.uniform(0.2, 0.45), "FFFFFF")
    weather(c, 0.0, k=0.5)

def paint_big_rainbow(c, rnd):
    """A building's end wall: rainbow arcs out of a corner, clouds, a monster and a shout."""
    Wc, Hc = c.W, c.Hm
    sl, Xg, Yg = c.all()
    c.A.img[sl] = ramp(["8ADCF4", "38A8F0", "2A5ED8"], Yg / Hc)
    bands = ["F03A2A", "FF8A1F", "FFD21F", "98E62A", "1CB4FF", "BE4EFF"]
    R0, wd = Hc * 0.92, Hc * 0.085
    for k, col in enumerate(bands):
        r1, r0 = R0 - wd * k, R0 - wd * (k + 1)
        c.draw((-1, Wc + 1, -1, Hc + 1), lambda Xg, Yg, r0=r0, r1=r1: np.maximum(np.hypot(Xg + 0.0, Yg + Hc * 0.1) - r1, r0 - np.hypot(Xg, Yg + Hc * 0.1)), col)
    for cx, cy, s in ((Wc * 0.7, Hc * 0.86, 1.0), (Wc * 0.3, Hc * 0.93, 0.7), (Wc * 0.92, Hc * 0.6, 0.6)):
        for k in range(5):
            c.disc(cx + (k - 2) * 0.8 * s, cy + (0.35 if k % 2 else 0.0) * s, (0.8 if k % 2 else 0.62) * s, "FFFFFF")
    piece(c, "GAZ!", Wc * 0.3, Wc - 0.6, Hc * 0.3, Hc * 0.68, STYLES[3], rnd, bounce=1.3)
    st_monster(c, Wc * 0.72, Hc * 0.15, Hc * 0.11, "BE4EFF", rnd)
    st_bolt(c, Wc * 0.9, Hc * 0.33, Hc * 0.07, "FFD21F", rnd)
    weather(c, 0.0, k=0.5)

def paint_sign(c, rnd):
    """The gate's board."""
    sl, Xg, Yg = c.all()
    c.A.img[sl] = ramp(["1A1E3A", "2A3470"], Yg / c.Hm)
    for _ in range(40):
        c.disc(rnd.uniform(0, c.W), rnd.uniform(0, c.Hm), rnd.uniform(0.02, 0.06), rnd.choice(SPRAY[:11]), k=0.8)
    piece(c, "GRAFİTİ PARKI", 0.3, c.W - 0.3, 0.1, c.Hm - 0.22, STYLES[0], rnd, cloud=False, drips=False, bounce=0.6)

# layout (Blender metres about the floor's middle)
# on the play floor: the giant spray can at the middle, two containers and two tree planters inside the starts' ring,
# two flat rails, two ledges and four pairs of road barriers outside it; loose props (BRK_) between them
CAN_R = 3.4
CONT_L, CONT_S, CONT_W, CONT_H = 12.2, 6.06, 2.5, 2.6
BOXES = [(20.0, -20.0, 45.0, "blue", "yellow"), (-20.0, 20.0, 45.0, "red", None)]   # x, y, turn, paint, the one stacked on it
PLANTERS = [(20.0, 20.0), (-20.0, -20.0)]
PLANTER_R = 3.0
RAILS = [(0.0, -49.0, 0.0, "yellow"), (0.0, 49.0, 0.0, "magenta")]                  # x, y, turn, paint: 9 m flat rails
LEDGES = [(-49.0, 0.0, 90.0), (49.0, 0.0, 90.0)]                                    # 8 x 1.3 m
BARRIERS = []
for _sx, _sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
    _c = (_sx * 32.5, _sy * 32.5)
    _t = (-_sx * 0.7071, _sy * 0.7071)
    _a = math.degrees(math.atan2(_t[1], _t[0]))
    BARRIERS += [(_c[0] + _t[0] * 2.15, _c[1] + _t[1] * 2.15, _a + 12.0 * _sx * _sy), (_c[0] - _t[0] * 2.15, _c[1] - _t[1] * 2.15, _a - 12.0 * _sx * _sy)]

# round the edge, counter-clockwise from the south side's west end: each side's stretch of terrace, by what stands behind it
SIDE_PLAN = [
    [("qp", 0, 12), ("bank", 12, 26), ("stairs", 26, 36), ("flat", 36, 60), ("stairs", 60, 70), ("bank", 70, 84), ("qp", 84, 96)],     # south: the gate
    [("qp", 0, 16), ("wall", 16, 38), ("flat", 38, 62), ("bank", 62, 76), ("qp", 76, 96)],                                             # east: the pool
    [("qp", 0, 16), ("flat", 16, 40), ("qp", 40, 64), ("wall", 64, 82), ("qp", 82, 96)],                                               # north: the containers
    [("qp", 0, 14), ("bank", 14, 30), ("flat", 30, 62), ("wall", 62, 80), ("qp", 80, 96)],                                             # west: the half pipe
]
SIDE_OUT = ((0, -1, 0), (1, 0, 0), (0, 1, 0), (-1, 0, 0))
WALL_TOP = Z2 + 0.5
GATE = (44.0, 52.0)      # the gap in the south fence
PPM_FACE, PPM_PIT, PPM_BOX, PPM_BIG = 46.0, 60.0, 48.0, 44.0

def side_pt(k, u, d, z):
    """A point by a side: u along it (counter-clockwise, 0..SL), d out from the pit wall."""
    a = u - SL / 2
    return ((a, -H - d, z), (H + d, a, z), (-a, H + d, z), (-H - d, -a, z))[k]

def corner_pt(k, phi, d, z):
    """A point by the corner after side k: phi 0..pi/2 round it."""
    cx, cy = ((H - RC, -(H - RC)), (H - RC, H - RC), (-(H - RC), H - RC), (-(H - RC), -(H - RC)))[k]
    a = -PI / 2 + k * PI / 2 + phi
    return (cx + (RC + d) * math.cos(a), cy + (RC + d) * math.sin(a), z)

class Span:
    """A stretch of the edge of one kind: a straight run of a side, or a whole corner."""
    def __init__(self, kind, k, u0=0.0, u1=0.0, corner=False):
        self.kind, self.k, self.corner, self.u0, self.u1 = kind, k, corner, float(u0), float(u1)
        self.n = 8 if corner else 1
        self.len0 = RC * PI / 2 if corner else self.u1 - self.u0
    def pt(self, t, d, z):
        return corner_pt(self.k, t * PI / 2, d, z) if self.corner else side_pt(self.k, self.u0 + (self.u1 - self.u0) * t, d, z)
    def out(self, t):
        if self.corner:
            a = -PI / 2 + self.k * PI / 2 + t * PI / 2
            return Vector((math.cos(a), math.sin(a), 0.0))
        return Vector(SIDE_OUT[self.k])
    def tan(self, t):
        o = self.out(t)
        return Vector((-o.y, o.x, 0.0))
    def length(self, d):
        return (RC + d) * PI / 2 if self.corner else self.u1 - self.u0

def make_spans():
    spans = []
    for k in range(4):
        spans += [Span(kind, k, a, b) for kind, a, b in SIDE_PLAN[k]]
        spans.append(Span("qp", k, corner=True))
    s = 0.0
    for sp in spans:
        sp.s0 = s
        s += sp.len0
    return spans, s

def qp_arc(n=7):
    return [(T1 + RQ * math.sin(PI / 2 * i / n), Z1 + RQ * (1 - math.cos(PI / 2 * i / n))) for i in range(n + 1)]

DECK = "B8B8B2"

def rim_parts(kind):
    """A stretch's cross-section behind the terrace: (the sprayed face's line, the plain parts as (line, colour)); lines are (d, z), going outward."""
    deck0 = T1 + RQ
    back = ([(DOUT, Z2), (DOUT, Z1)], CONC_DK)
    if kind == "qp":
        cop = [(deck0 - 0.07, Z2 - 0.07), (deck0 - 0.07, Z2 + 0.06), (deck0 + 0.13, Z2 + 0.06), (deck0 + 0.13, Z2)]
        return qp_arc(), [(cop, STEEL_LT), ([(deck0 + 0.13, Z2), (DOUT, Z2)], DECK), back]
    if kind == "bank":
        return [(T1, Z1), (deck0, Z2)], [([(deck0, Z2), (deck0 + 0.16, Z2)], STEEL_LT), ([(deck0 + 0.16, Z2), (DOUT, Z2)], DECK), back]
    if kind == "wall":
        return [(T1, Z1), (T1, WALL_TOP)], [([(T1, WALL_TOP), (T1 + 0.4, WALL_TOP)], CONC_XLT), ([(T1 + 0.4, WALL_TOP), (T1 + 0.4, Z2)], CONC_DK),
                                             ([(T1 + 0.4, Z2), (DOUT, Z2)], DECK), back]
    if kind == "stairs":
        parts = []
        n = int(round(RQ / 0.5))
        for i in range(n):
            parts.append(([(T1 + 0.5 * i, Z1 + 0.5 * i), (T1 + 0.5 * i, Z1 + 0.5 * (i + 1))], (CONC_DK, CONC_B)[i % 2]))
            parts.append(([(T1 + 0.5 * i, Z1 + 0.5 * (i + 1)), (T1 + 0.5 * (i + 1), Z1 + 0.5 * (i + 1))], CONC_XLT if i < n - 1 else DECK))
        return None, parts + [([(deck0, Z2), (DOUT, Z2)], DECK), back]
    return None, [([(T1, Z1), (DOUT, Z1)], PAVE_A)]

def silhouette(kind):
    """The cross-section's top line from the terrace to the fence (what an end wall is cut to)."""
    face, parts = rim_parts(kind)
    if kind == "flat":
        return []
    line = list(face or [])
    for poly, col in parts[:-1]:
        for p in poly:
            if not line or (abs(p[0] - line[-1][0]) > 1e-6 or abs(p[1] - line[-1][1]) > 1e-6):
                line.append(p)
    return line

def line_len(poly):
    return sum(math.dist(a, b) for a, b in zip(poly[:-1], poly[1:]))

def strip(mb, sp, poly, col, flip=False):
    """A cross-section line swept along a stretch, facing up / toward the plaza (flip: the other way)."""
    for k in range(sp.n):
        t0, t1 = k / sp.n, (k + 1) / sp.n
        o = sp.out((t0 + t1) / 2)
        for (d0, z0), (d1, z1) in zip(poly[:-1], poly[1:]):
            hint = o * -(z1 - z0) + Vector((0, 0, d1 - d0))
            mb.face([sp.pt(t0, d0, z0), sp.pt(t1, d0, z0), sp.pt(t1, d1, z1), sp.pt(t0, d1, z1)], col[k % len(col)] if isinstance(col, (list, tuple)) else col,
                    hint=tuple(-hint if flip else hint))

class Mural:
    """The sprayed surfaces' mesh: faces with their own UVs into the murals' picture."""
    def __init__(self):
        self.bm = bmesh.new()
        self.uvl = self.bm.loops.layers.uv.new("UVMap")
        self.tris = 0
    def face(self, pts, uvs, hint):
        P = [Vector(p) for p in pts]
        n = Vector((0, 0, 0))
        for i in range(len(P)):
            a, b = P[i], P[(i + 1) % len(P)]
            n += Vector(((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y)))
        if n.length < 1e-9:
            return
        if n.dot(Vector(hint)) < 0:
            P, uvs = P[::-1], list(uvs)[::-1]
        f = self.bm.faces.new([self.bm.verts.new(p) for p in P])
        for l, uv in zip(f.loops, uvs):
            l[self.uvl].uv = uv
        self.tris += len(P) - 2
    def strip(self, sp, poly, c):
        """A cross-section line swept along a stretch, the canvas along it (reading left to right from the plaza) and up the line."""
        vs = [0.0]
        for a, b in zip(poly[:-1], poly[1:]):
            vs.append(vs[-1] + math.dist(a, b))
        for k in range(sp.n):
            t0, t1 = k / sp.n, (k + 1) / sp.n
            o = sp.out((t0 + t1) / 2)
            for i in range(len(poly) - 1):
                (d0, z0), (d1, z1) = poly[i], poly[i + 1]
                hint = o * -(z1 - z0) + Vector((0, 0, d1 - d0))
                self.face([sp.pt(t0, d0, z0), sp.pt(t1, d0, z0), sp.pt(t1, d1, z1), sp.pt(t0, d1, z1)],
                          [c.uv((1 - t0) * c.W, vs[i]), c.uv((1 - t1) * c.W, vs[i]), c.uv((1 - t1) * c.W, vs[i + 1]), c.uv((1 - t0) * c.W, vs[i + 1])], hint)
    def panel(self, a, b, height, c, x0=0.0, x1=None, up=(0, 0, 1)):
        """An upright panel from a to b (its bottom edge, left to right as it is read), the canvas across it."""
        a, b, upv = Vector(a), Vector(b), Vector(up) * height
        x1 = c.W if x1 is None else x1
        n = (b - a).cross(upv)
        self.face([a, b, b + upv, a + upv], [c.uv(x0, 0), c.uv(x1, 0), c.uv(x1, c.Hm), c.uv(x0, c.Hm)], n)
    def build(self, root, image_path):
        me = bpy.data.meshes.new("DECO_%s_murals" % N_)
        self.bm.normal_update()
        self.bm.to_mesh(me)
        self.bm.free()
        m = bpy.data.materials.new("M_PaintGraffitiMurals")
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        tex = m.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(image_path)
        if bsdf:
            m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
            bsdf.inputs["Roughness"].default_value = 0.8
        me.materials.append(m)
        ob = bpy.data.objects.new("DECO_%s_murals" % N_, me)
        bpy.context.scene.collection.objects.link(ob)
        ob.parent = root
        return ob

# the floor: one painted picture on a plain sheet, nothing overlaid, so nothing z-fights
# under the paint layer. Smooth plaza concrete in big slabs, a ring at the middle, paver bands to the sides and round the edge, wheel and tyre marks,
# cracks, and the overspray at the foot of the sprayed walls: all of it quiet, nothing as light as a player's white paint.

FLOOR_N = 2048
FPX = 2 * H / FLOOR_N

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
        Xg, Yg = np.meshgrid(self.x[i0:i1], self.y[j0:j1])
        return (slice(j0, j1), slice(i0, i1)), Xg, Yg

    def lay(self, sl, col, alpha):
        part = self.img[sl]
        part += ((rgb(col) if isinstance(col, str) else col) - part) * alpha[..., None]

    @staticmethod
    def cover(d, soft=0.0):
        w = FPX * 0.75 + soft
        t = np.clip(0.5 - d / (2 * w), 0.0, 1.0)
        return t * t * (3 - 2 * t)

    def shape(self, box_, fn, col, k=1.0, soft=0.0, wear=None):
        w = self.win(box_[0], box_[1], box_[2], box_[3], 0.5 + soft * 2)
        if not w:
            return
        sl, Xg, Yg = w
        a = self.cover(fn(Xg, Yg), soft) * k
        self.lay(sl, col, a * wear(Xg, Yg) if wear else a)

    def rect(self, x0, x1, y0, y1, col, k=1.0, soft=0.0, wear=None):
        self.shape((x0, x1, y0, y1), lambda Xg, Yg: np.maximum(np.abs(Xg - (x0 + x1) / 2) - (x1 - x0) / 2, np.abs(Yg - (y0 + y1) / 2) - (y1 - y0) / 2), col, k, soft, wear)

    def ring(self, cx, cy, r0, r1, col, k=1.0, soft=0.0, wear=None):
        def fn(Xg, Yg):
            r = np.hypot(Xg - cx, Yg - cy)
            return np.maximum(r - r1, r0 - r) if r0 > 0 else r - r1
        self.shape((cx - r1, cx + r1, cy - r1, cy + r1), fn, col, k, soft, wear)

    def line(self, pts, r, col, k=1.0, soft=0.0, wear=None):
        segs = list(zip(pts[:-1], pts[1:]))
        xs, ys = [p[0] for p in pts], [p[1] for p in pts]
        self.shape((min(xs) - r, max(xs) + r, min(ys) - r, max(ys) + r), lambda Xg, Yg: sd_segs(Xg, Yg, segs) - r, col, k, soft, wear)

    def splat(self, cx, cy, r, col, rnd, drops=5, reach=2.4, k=1.0, soft=0.0):
        ks = [(n, rnd.uniform(0, 2 * PI), rnd.uniform(0.3, 1.0) * 0.22 / (1 + 0.5 * i)) for i, n in enumerate(rnd.sample(range(2, 9), 5))]
        thrown = []
        for _ in range(drops):
            a, d = rnd.uniform(0, 2 * PI), r * rnd.uniform(1.15, reach)
            thrown.append((cx + d * math.cos(a), cy + d * math.sin(a), rnd.choice((0.2, 0.3, 0.3, 0.45, 0.6)) * 0.6))
        def fn(Xg, Yg):
            dx, dy = Xg - cx, Yg - cy
            ang = np.arctan2(dy, dx)
            d = np.hypot(dx, dy) - r * (1.0 + sum(amp * np.cos(n * ang + ph) for n, ph, amp in ks))
            for px, py, pr in thrown:
                d = np.minimum(d, np.hypot(Xg - px, Yg - py) - pr)
            return d
        m = r * reach + 1.0
        self.shape((cx - m, cx + m, cy - m, cy + m), fn, col, k, soft)

def arc_line(cx, cy, r, a0, a1, n=None):
    n = n or max(4, int(abs(a1 - a0) * r / 0.8))
    return [(cx + r * math.cos(a0 + (a1 - a0) * i / n), cy + r * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]

def paint_floor():
    F = Floor()
    rnd = random.Random(77)
    sl, Xg, Yg = F.win(-H, H, -H, H, 0.0)
    R = np.hypot(Xg, Yg)
    qx, qy = np.abs(Xg) - (H - RC), np.abs(Yg) - (H - RC)
    E = -(np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - RC)     # metres in from the pit wall
    slab = 6.0
    tone = nhash(np.floor((Xg + H) / slab).astype(np.int64), np.floor((Yg + H) / slab).astype(np.int64), 5)
    img = rgb("A19E96") * (0.95 + 0.075 * tone)[..., None]
    def lay(col, a):
        img[:] = img + (rgb(col) - img) * a[..., None]
    cov = Floor.cover
    # saw cuts between the slabs
    jx, jy = np.abs((Xg + H) / slab % 1.0 - 0.5) * slab, np.abs((Yg + H) / slab % 1.0 - 0.5) * slab
    lay("77746E", np.maximum(cov(slab / 2 - 0.035 - jx), cov(slab / 2 - 0.035 - jy)) * 0.6)
    # the pavers: a band round the edge, a cross to the sides' middles, both a shade darker, their courses just showing
    pav = np.maximum(cov(np.abs(E - 6.5) - 1.5), cov(np.maximum(np.minimum(np.abs(Xg), np.abs(Yg)) - 2.0, 6.5 - E)))
    pav_tone = 0.93 + 0.1 * nhash(np.floor(Xg / 0.6).astype(np.int64), np.floor(Yg / 0.3 + 0.5 * np.floor(Xg / 0.6)).astype(np.int64), 6)
    pcol = rgb("86837C")[None, None, :] * pav_tone[..., None]
    img[:] = img + (pcol - img) * (pav * 0.92)[..., None]
    edge = np.minimum(np.abs(np.abs(E - 6.5) - 1.5), np.where(E > 8.0, np.abs(np.minimum(np.abs(Xg), np.abs(Yg)) - 2.0), 9.0))
    lay("B5B1A7", cov(edge - 0.09) * 0.8)
    # the middle: a smooth round of lighter concrete with a dark kerb ring and spokes
    lay("ACA89E", cov(R - 13.0))
    lay("74716B", cov(np.abs(R - 13.45) - 0.45) * 0.95)
    lay("8D8A83", cov(np.abs(R - 6.6) - 0.22) * 0.8)
    ang = np.arctan2(Yg, Xg)
    spoke = np.abs((ang / (PI / 6) + 0.5) % 1.0 - 0.5) * (PI / 6) * R
    lay("8D8A83", cov(spoke - 0.06) * cov(np.maximum(6.9 - R, R - 12.9)) * 0.7)
    # old court paint: each quarter between the paver cross a faint wash of its own colour with a line round it, worn patchy; a dashed track line round the middle
    worn = 0.45 + 0.55 * nstep(0.22, 0.62, nnoise(Xg / 2.6, Yg / 2.6, 21)) * (0.75 + 0.25 * nnoise(Xg / 0.35, Yg / 0.35, 22))
    dq = np.maximum(np.maximum(3.4 - np.minimum(np.abs(Xg), np.abs(Yg)), 9.6 - E), 15.4 - R)
    for sx_, sy_, col in ((1, 1, "38C8B4"), (-1, 1, "FF7E5A"), (-1, -1, "FFC830"), (1, -1, "A884F0")):
        quarter = (Xg * sx_ > 0) & (Yg * sy_ > 0)
        lay(col, cov(dq) * quarter * worn * 0.2)
    lay("C6C1B2", cov(np.abs(dq + 1.1) - 0.09) * worn * 0.6)
    dash = nstep(0.02, 0.05, np.abs((ang * 30.0 / 4.0) % 1.0 - 0.5) - 0.17)
    lay("D8B240", cov(np.abs(R - 30.0) - 0.13) * dash * worn * 0.62 * (np.minimum(np.abs(Xg), np.abs(Yg)) > 2.0))
    del worn, dq, dash
    # wear: darker damp patches, lighter scrubbed ones, fine grain
    wx, wy = Xg + 2.4 * (nnoise(Xg / 4.6, Yg / 4.6, 31) - 0.5), Yg + 2.4 * (nnoise(Xg / 4.6 + 9.0, Yg / 4.6, 32) - 0.5)
    lay("8A8780", nstep(0.6, 0.86, nnoise(wx / 6.5, wy / 6.5, 3)) * 0.38)
    lay("B4B1A8", nstep(0.34, 0.08, nnoise(wx / 8.0 + 40, wy / 8.0, 9)) * 0.3)
    img *= (1.0 + 0.04 * (nnoise(Xg / 3.1, Yg / 3.1, 5) - 0.5) + 0.03 * (nnoise(Xg / 0.5, Yg / 0.5, 6) - 0.5))[..., None]
    # dirt along the foot of the pit wall
    img *= (1.0 - 0.14 * nstep(1.6, 0.0, E) * (0.5 + 0.5 * nnoise(Xg / 1.3, Yg / 1.3, 7)))[..., None]
    F.img[:] = img
    del img, R, E, ang, spoke, pav, pcol, wx, wy, jx, jy, qx, qy, edge, tone, pav_tone

    # overspray at the foot of the sprayed walls: soft colour drifted onto the floor, and drops
    cols = SPRAY[:10]
    for k in range(120):
        t = (k + rnd.random()) / 120.0 * 4.0
        side, f = int(t) % 4, t % 1.0
        a = (f - 0.5) * 2 * (H - 2.0)
        d = rnd.uniform(0.2, 1.5)
        x, y = ((a, -H + d), (H - d, a), (-a, H - d), (-H + d, -a))[side]
        if rim_sd(x, y) > -0.2:
            continue
        col = rnd.choice(cols)
        F.ring(x, y, 0.0, rnd.uniform(0.5, 1.6), col, k=rnd.uniform(0.16, 0.34), soft=rnd.uniform(0.35, 0.8))
        for _ in range(rnd.randint(0, 5)):
            F.ring(x + rnd.gauss(0, 0.8), y + rnd.gauss(0, 0.8), 0.0, rnd.choice((0.06, 0.09, 0.14)), col, k=0.75, soft=0.01)
    # paint thrown round the can at the middle, and under the two painted containers
    for k in range(46):
        a, d = rnd.uniform(0, 2 * PI), rnd.uniform(CAN_R + 0.3, CAN_R + 4.2)
        col = rnd.choice(["DA1474", "FF6FB5", "FFD21F", "1CB4FF", "DA1474"])
        if rnd.random() < 0.3:
            F.splat(d * math.cos(a), d * math.sin(a), rnd.uniform(0.3, 0.75), col, rnd, drops=4, reach=2.2, k=0.9, soft=0.01)
        else:
            F.ring(d * math.cos(a), d * math.sin(a), 0.0, rnd.choice((0.1, 0.16, 0.24, 0.34)), col, k=0.9, soft=0.01)
    F.ring(0, 0, 0.0, CAN_R + 0.9, "DA1474", k=0.3, soft=0.7)
    for bx, by, turn, paint, top in BOXES:
        for _ in range(16):
            px, py = rect_poly(bx, by, CONT_L + 2.5, CONT_W + 3.0, turn)[0]
            u, v = rnd.uniform(0, 1), rnd.uniform(0, 1)
            P = rect_poly(bx, by, CONT_L + 2.5, CONT_W + 3.0, turn)
            x = P[0][0] + (P[1][0] - P[0][0]) * u + (P[3][0] - P[0][0]) * v
            y = P[0][1] + (P[1][1] - P[0][1]) * u + (P[3][1] - P[0][1]) * v
            F.ring(x, y, 0.0, rnd.uniform(0.3, 1.0), rnd.choice(cols), k=rnd.uniform(0.2, 0.4), soft=rnd.uniform(0.2, 0.5))
    # wheel marks: thin grey arcs everywhere, thick round the rails and the ledges; a few tyre marks in pairs
    spots = [(x, y, 7.0) for x, y, _, _ in RAILS] + [(x, y, 7.0) for x, y, _ in LEDGES] + [(x, y, 5.0) for x, y, _ in BARRIERS] + [(0.0, 0.0, 18.0)] * 3
    for k in range(230):
        if k < 110:
            sx_, sy_, sr = rnd.choice(spots)
            cx, cy = sx_ + rnd.gauss(0, sr), sy_ + rnd.gauss(0, sr)
        else:
            cx, cy = rnd.uniform(-56, 56), rnd.uniform(-56, 56)
        r = rnd.uniform(2.5, 11.0)
        a0 = rnd.uniform(0, 2 * PI)
        F.line(arc_line(cx, cy, r, a0, a0 + rnd.uniform(0.5, 2.0)), rnd.uniform(0.02, 0.045), rnd.choice(["5E5C57", "6A6862", "55534E"]), k=rnd.uniform(0.18, 0.4), soft=0.02)
    for k in range(9):
        cx, cy, r = rnd.uniform(-40, 40), rnd.uniform(-40, 40), rnd.uniform(6.0, 14.0)
        a0, da = rnd.uniform(0, 2 * PI), rnd.uniform(0.6, 1.5)
        for off in (-0.8, 0.8):
            F.line(arc_line(cx, cy, r + off, a0, a0 + da), 0.13, "3E3D3A", k=0.34, soft=0.05,
                   wear=lambda Xg, Yg: 0.5 + 0.5 * nnoise(Xg / 0.9, Yg / 0.9, 81))
    # cracks
    for k in range(11):
        x, y, a = rnd.uniform(-52, 52), rnd.uniform(-52, 52), rnd.uniform(0, 2 * PI)
        P = [(x, y)]
        for _ in range(rnd.randint(10, 26)):
            a += rnd.gauss(0, 0.45)
            x, y = x + math.cos(a) * 0.8, y + math.sin(a) * 0.8
            P.append((x, y))
        F.line(P, 0.02, "55534E", k=0.6, soft=0.01)
    # manholes and the drains at the pit wall's foot
    for x, y in ((-27.0, 9.0), (31.0, -6.0), (8.0, 33.0)):
        F.ring(x, y, 0.0, 0.62, "5A5852", k=0.95)
        F.ring(x, y, 0.0, 0.5, "6B6964", k=0.95)
        F.ring(x, y, 0.2, 0.26, "55534E", k=0.9)
    for side in range(4):
        for a in (-36.0, -12.0, 12.0, 36.0):
            x, y = ((a, -H + 0.6), (H - 0.6, a), (-a, H - 0.6), (-H + 0.6, -a))[side]
            w, d = (0.7, 0.28) if side % 2 == 0 else (0.28, 0.7)
            F.rect(x - w, x + w, y - d, y + d, "4A4946", k=0.95)
            for i in range(5):
                o = (i - 2) * 0.28
                if side % 2 == 0:
                    F.rect(x + o - 0.05, x + o + 0.05, y - d, y + d, "7A7873", k=0.9)
                else:
                    F.rect(x - w, x + w, y + o - 0.05, y + o + 0.05, "7A7873", k=0.9)
    return F

def build_floor(root, F):
    """The floor's sheet at z = 0 with the paint layer's UVs, and its picture beside the model (the scene's builder gives the sheet its material)."""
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
    m = bpy.data.materials.new("M_PaintGraffitiFloor")
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    tex = m.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(OUT_FLOOR)
    if bsdf:
        m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.8
    me.materials.append(m)
    ob = bpy.data.objects.new("DECO_%s_floor" % N_, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = root
    return ob

def rim_outline(n=8):
    """The play floor's edge, counter-clockwise."""
    P = []
    for k in range(4):
        P.append(side_pt(k, 0.0, 0.0, 0.0)[:2])
        P += [corner_pt(k, PI / 2 * i / n, 0.0, 0.0)[:2] for i in range(n)]
    return P

def build_colliders(root):
    """The slab the cars drive on, and the pit wall: a wall standing on the floor's rounded edge and a lid over what lies behind it (the ramps are look only)."""
    mb = MB()
    box(mb, -H - 6, H + 6, -H - 6, H + 6, -3.0, 0.0, CONC_B)
    floor = mb.build("COL_%s_floor" % N_, parent=root)
    mb = MB()
    top, E = 16.0, H + 6.0
    P = rim_outline(8)
    for i in range(len(P)):
        a, b = P[i], P[(i + 1) % len(P)]
        mb.face([(a[0], a[1], -1.0), (b[0], b[1], -1.0), (b[0], b[1], top), (a[0], a[1], top)], CONC_B, hint=(-(a[0] + b[0]), -(a[1] + b[1]), 0.0))
    for k in range(4):
        a, b = side_pt(k, 0.0, 0.0, top), side_pt(k, SL, 0.0, top)
        mb.face([a, b, side_pt(k, SL, 6.0, top), side_pt(k, 0.0, 6.0, top)], CONC_B, hint=UP)
        arc = [corner_pt(k, PI / 2 * i / 8, 0.0, top) for i in range(9)]
        cx, cy = ((1, -1), (1, 1), (-1, 1), (-1, -1))[k]
        far = (cx * E, cy * E, top)
        for i in range(8):
            mb.face([arc[i], arc[i + 1], far], CONC_B, hint=UP)
        mb.face([arc[0], far, side_pt(k, SL, 6.0, top)], CONC_B, hint=UP)
        mb.face([arc[8], side_pt((k + 1) % 4, 0.0, 6.0, top), far], CONC_B, hint=UP)
    for a, b in (((-E, -E), (E, -E)), ((E, -E), (E, E)), ((E, E), (-E, E)), ((-E, E), (-E, -E))):
        mb.face([(a[0], a[1], -1.0), (b[0], b[1], -1.0), (b[0], b[1], top), (a[0], a[1], top)], CONC_B, away=(0.0, 0.0, 5.0))
    walls = mb.build("COL_%s_walls" % N_, parent=root)
    # the corners behind the rounded edge take no paint
    for k in range(4):
        cx, cy = ((1, -1), (1, 1), (-1, 1), (-1, -1))[k]
        FOOT.append(("p", [corner_pt(k, PI / 2 * i / 8, 0.0, 0.0)[:2] for i in range(9)] + [(cx * H, cy * H)]))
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

# the edge: pit wall, terrace, and behind it quarter pipes, banks, mural walls and stairs up to the decks

def paint_cheek(c, g0, rnd, words, styles, x0, x1):
    """A deck's end wall, seen along the terrace: one piece where the wall is tall."""
    concrete(c, g0, tone=rnd.randint(0, 2), forms=0.0)
    st = styles.pop(0)
    styles.append(st)
    word = min(words[:6], key=len)
    words.remove(word)
    words.append(word)
    field(c, x0 - 0.2, x1 + 0.2, 0.2, c.Hm - 0.25, st["cloud"], rnd.choice(SPRAY[:10]), rnd)
    piece(c, word, x0, x1, 0.45, c.Hm - 0.4, st, rnd, cloud=False)
    scatter(c, 0.3, c.W - 1.2, 0.2, c.Hm - 0.8, rnd, 4, big=0.4)
    weather(c, g0)

def build_rim(root, atlas, mu, spans, s_total):
    mb, rb = MB(), MB()
    rnd = random.Random(11)
    words, styles = list(WORDS), list(STYLES)
    rnd.shuffle(words)
    rnd.shuffle(styles)
    for i, sp in enumerate(spans):
        prev, nxt = spans[i - 1], spans[(i + 1) % len(spans)]
        g0 = s_total - (sp.s0 + sp.len0)
        c = atlas.alloc(sp.len0, Z1, PPM_PIT)
        paint_pit(c, g0, rnd)
        mu.strip(sp, [(0.0, 0.0), (0.0, Z1)], c)
        strip(mb, sp, [(0.0, Z1), (0.16, Z1)], STEEL_LT)
        strip(mb, sp, [(0.16, Z1), (T1, Z1)], PAVE_A)
        face, parts = rim_parts(sp.kind)
        if face:
            c = atlas.alloc(sp.length(T1 + (RQ / 2 if sp.kind != "wall" else 0.0)), line_len(face), PPM_FACE)
            paint_face(c, g0, rnd, words, styles, lo=0.15 if sp.kind == "qp" else 0.05)
            mu.strip(sp, face, c)
        for poly, col in parts:
            strip(mb, sp, poly, col)
        # the end walls where the next stretch is another kind: each stretch closes its own section down to the terrace
        sil = silhouette(sp.kind)
        for other, t, sgn in ((prev, 0.0, -1), (nxt, 1.0, 1)):
            if not sil or other.kind == sp.kind:
                continue
            big = other.kind == "flat"
            if big:
                c = atlas.alloc(DOUT - T1, max(z for d, z in sil) - Z1, PPM_FACE)
                paint_cheek(c, g0, rnd, words, styles, *((0.3, DOUT - T1 - 2.5) if sgn > 0 else (2.5, DOUT - T1 - 0.3)))
            hint = sp.tan(t) * sgn
            for (d0, z0), (d1, z1) in zip(sil[:-1], sil[1:]):
                if d1 - d0 < 1e-6:
                    continue
                pts = [sp.pt(t, d0, Z1), sp.pt(t, d1, Z1), sp.pt(t, d1, z1), sp.pt(t, d0, z0)]
                if big:
                    fx = (lambda d: DOUT - d) if sgn > 0 else (lambda d: d - T1)
                    mu.face(pts, [c.uv(fx(d0), 0.0), c.uv(fx(d1), 0.0), c.uv(fx(d1), z1 - Z1), c.uv(fx(d0), z0 - Z1)], hint)
                else:
                    mb.face(pts, CONC_DK, hint=tuple(hint))
        # handrails down the stairs, a guard rail along the pit's edge where the terrace is open
        if sp.kind == "stairs":
            for f in (0.25, 0.5, 0.75):
                a, b = Vector(sp.pt(f, T1 + 0.25, Z1 + 0.5)), Vector(sp.pt(f, T1 + RQ - 0.25, Z2))
                up = Vector((0, 0, 0.95))
                tube(rb, [a + up - (b - a).normalized() * 0.35, a + up, b + up, b + up + Vector(sp.out(f)) * 0.5], 0.07, 5, PAINTS["yellow"][0])
                for p in (a, a.lerp(b, 0.5), b):
                    beam(rb, p, p + up, 0.09, PAINTS["yellow"][1], caps=(False, False))
        if sp.kind == "flat":
            n = max(1, int(round(sp.len0 / 2.4)))
            for k in range(n + 1):
                p = Vector(sp.pt(k / n, 0.4, Z1))
                beam(rb, p, p + Vector((0, 0, 1.1)), 0.09, GALV_DK, caps=(False, True))
            for dz in (0.55, 1.1):
                beam(rb, sp.pt(0, 0.4, Z1 + dz), sp.pt(1, 0.4, Z1 + dz), 0.07, GALV)
    return [mb.build("DECO_%s_rim" % N_, parent=root), rb.build("DECO_%s_rails" % N_, parent=root)]

def fence_run(mb, P, out, a, b, z0, z1, pitch=0.62, w=0.07):
    """Chain link from a to b metres along P(s, dd, z): posts, rails, and the mesh as two sets of slanting strips (seen from both sides)."""
    hgt = z1 - z0
    n = max(1, int(round((b - a) / 3.2)))
    posts = [a + (b - a) * k / n for k in range(n + 1)]
    for s in posts:
        beam(mb, P(s, 0.0, z0), P(s, 0.0, z1 + 0.12), 0.13, GALV_DK, caps=(False, True))
    for s0, s1 in zip(posts[:-1], posts[1:]):
        for z in [z0 + 0.06, z1] + ([z0 + hgt / 2] if hgt > 3.5 else []):
            beam(mb, P(s0, 0.0, z), P(s1, 0.0, z), 0.07, GALV_DK, caps=(False, False))
    for dirn, dd in ((1, 0.0), (-1, -0.02)):
        k = -int(hgt / pitch) - 1 if dirn > 0 else 0
        while True:
            s0 = a + k * pitch
            k += 1
            if dirn > 0:
                lo, hi = max(0.0, a - s0), min(hgt, b - w - s0)
                if s0 > b:
                    break
            else:
                lo, hi = max(0.0, s0 - (b - w)), min(hgt, s0 - a)
                if s0 - hgt > b:
                    break
            if hi - lo < 0.05:
                continue
            sa, sb = s0 + dirn * lo, s0 + dirn * hi
            o = Vector(out((sa + sb) / 2))
            mb.face([P(sa, dd, z0 + lo), P(sa + w, dd, z0 + lo), P(sb + w, dd, z0 + hi), P(sb, dd, z0 + hi)], GALV, hint=tuple(-o))
            mb.face([P(sa, dd + 0.012, z0 + lo), P(sa + w, dd + 0.012, z0 + lo), P(sb + w, dd + 0.012, z0 + hi), P(sb, dd + 0.012, z0 + hi)], GALV_DK, hint=tuple(o))

def build_fence(root, spans):
    mb = MB()
    d0 = DOUT - 0.14
    for sp in spans:
        zb = Z1 if sp.kind == "flat" else Z2
        ln = sp.length(d0)
        runs = [(0.0, ln)]
        if sp.kind == "flat" and sp.k == 0:
            runs = [(0.0, GATE[0] - sp.u0), (GATE[1] - sp.u0, ln)]
        for a, b in runs:
            fence_run(mb, lambda s, dd, z, sp=sp, ln=ln: sp.pt(s / ln, d0 + dd, z), lambda s, sp=sp, ln=ln: sp.out(s / ln), a, b, zb, FENCE_TOP)
    return [mb.build("DECO_%s_fence" % N_, parent=root)]

def build_masts(root):
    """A floodlight mast behind each corner."""
    mb, glow = MB(), MB()
    marks = []
    for k in range(4):
        base = Vector(corner_pt(k, PI / 4, DOUT + 1.3, Z1))
        o = Vector((math.cos(-PI / 4 + k * PI / 2), math.sin(-PI / 4 + k * PI / 2), 0.0))
        side = Vector((-o.y, o.x, 0.0))
        top = base + Vector((0, 0, 17.0))
        box(mb, base.x - 0.6, base.x + 0.6, base.y - 0.6, base.y + 0.6, Z1, Z1 + 0.5, CONC_B, skip=("-z",))
        tube(mb, [base + Vector((0, 0, 0.5)), base + Vector((0, 0, 8.0)), top], 0.3, 6, GALV, rs=[0.34, 0.26, 0.17])
        head = top + Vector((0, 0, 0.3)) - o * 0.5
        M = frame(head, side, Vector((0, 0, 1)) * math.cos(0.5) - o * math.sin(0.5), -o * math.cos(0.5) - Vector((0, 0, 1)) * math.sin(0.5))
        xb, xg = X(mb, M), X(glow, M)
        box(xb, -1.9, 1.9, -1.0, 1.0, -0.3, 0.0, STEEL_DK)
        for i in range(3):
            for j in range(2):
                cx_, cy_ = (i - 1) * 1.2, (j - 0.5) * 0.95
                box(xb, cx_ - 0.5, cx_ + 0.5, cy_ - 0.4, cy_ + 0.4, 0.0, 0.22, STEEL_XDK, skip=("+z", "-z"))
                xg.face([(cx_ - 0.46, cy_ - 0.36, 0.2), (cx_ + 0.46, cy_ - 0.36, 0.2), (cx_ + 0.46, cy_ + 0.36, 0.2), (cx_ - 0.46, cy_ + 0.36, 0.2)], WARM, hint=(0, 0, 1))
        beam(mb, top - Vector((0, 0, 0.6)), head, 0.2, GALV_DK)
        marks.append(mk("MK_LAMP_%d" % (k + 1), tuple(head - o * 0.6), parent=root))
    return [mb.build("DECO_%s_masts" % N_, parent=root), glow.build("DECO_%s_glow_masts" % N_, parent=root)], marks

def frame(origin, ex, ey, ez):
    M = Matrix.Identity(4)
    for i, e in enumerate((Vector(ex), Vector(ey), Vector(ez))):
        M[0][i], M[1][i], M[2][i] = e.x, e.y, e.z
    M[0][3], M[1][3], M[2][3] = origin[0], origin[1], origin[2]
    return M

# trees, planters, containers: used on the floor, on the terrace and along the street

SUN_TO = Vector((-math.cos(SUN_EL) * math.sin(SUN_AZ), -math.cos(SUN_EL) * math.cos(SUN_AZ), math.sin(SUN_EL)))  # toward the sun

def canopy(mb, c, r, rnd, n=7, m=4, squash=0.8, greens=GREEN):
    """A clump of leaves: a rough ball, each face its green by how it faces the sun."""
    c = Vector(c)
    a_off = rnd.uniform(0, PI)
    rings = []
    for j in range(1, m):
        ph = PI * j / m
        rings.append([c + Vector((math.sin(ph) * math.cos(a_off + 2 * PI * i / n), math.sin(ph) * math.sin(a_off + 2 * PI * i / n), squash * math.cos(ph))) * (r * rnd.uniform(0.84, 1.12))
                      for i in range(n)])
    top, bot = c + Vector((0, 0, r * squash)), c - Vector((0, 0, r * squash * 0.75))
    def put(pts):
        mid = sum(pts, Vector()) / len(pts)
        nrm = (mid - c).normalized()
        lum = nrm.dot(SUN_TO) * 0.5 + 0.5
        idx = max(0, min(len(greens) - 1, int(lum * len(greens) + rnd.uniform(-0.7, 0.7))))
        mb.face(pts, greens[idx], away=tuple(c))
    for i in range(n):
        j = (i + 1) % n
        put([top, rings[0][i], rings[0][j]])
        for k in range(len(rings) - 1):
            put([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]])
        put([bot, rings[-1][j], rings[-1][i]])

class _NoMesh:
    def face(self, *a, **k):
        pass

def conifer_crown(mb, x, y, zb, zt, R, rnd, greens, tiers=3, n=7):
    """Stacked sharp cones from zb up to the tip at zt, the lowest R wide; each face its green by how it faces the sun."""
    span = zt - zb
    a0 = rnd.uniform(0, 2 * PI)
    for t in range(tiers):
        f = t / tiers
        z0 = zb + span * 0.78 * f
        z1 = zt if t == tiers - 1 else z0 + span * (0.52 - 0.08 * f)
        rr = R * (1.0 - 0.72 * f) * rnd.uniform(0.92, 1.06)
        a = a0 + t * 0.45
        ring = [Vector((x + rr * math.cos(a + 2 * PI * i / n), y + rr * math.sin(a + 2 * PI * i / n), z0 + rnd.uniform(-0.04, 0.04) * span)) for i in range(n)]
        tip = Vector((x, y, z1))
        for i in range(n):
            p, q = ring[i], ring[(i + 1) % n]
            nrm = (q - p).cross(tip - p)
            if nrm.z < 0:
                nrm = -nrm
            lum = nrm.normalized().dot(SUN_TO) * 0.5 + 0.5
            mb.face([p, q, tip], greens[max(0, min(len(greens) - 1, int(lum * len(greens))))], hint=tuple(nrm))
        mb.face(ring, greens[0], hint=(0, 0, -1))

def tree(mb, x, y, z, h, r, rnd, clumps=3, greens=PINE_GREEN):
    """A conifer (docs/ART_DIRECTION.md: no round trees), as tall and wide as the round tree it replaced.
    It takes from rnd exactly what the round tree did, so everything drawn after it stays where it was."""
    own = random.Random()
    own.setstate(rnd.getstate())
    lean = Vector((rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), 0.0))
    top = Vector((x, y, z + h)) + lean
    tube(mb, [(x, y, z), Vector((x, y, z + h * 0.55)) + lean * 0.4, top], 0.25, 5, TRUNK, rs=[0.09 * r + 0.1, 0.07 * r + 0.08, 0.05 * r + 0.06], cols=[TRUNK_DK, TRUNK], caps=(False, False))
    conifer_crown(mb, top.x, top.y, top.z - r * 0.3, top.z + r * 1.5, r * 1.15, own, greens, tiers=4 if clumps > 3 else 3)
    mb = _NoMesh()
    canopy(mb, top + Vector((0, 0, r * 0.45)), r, rnd, greens=greens)
    for k in range(clumps - 1):
        a = rnd.uniform(0, 2 * PI) if clumps > 2 else PI * k
        a = 2 * PI * k / max(1, clumps - 1) + rnd.uniform(-0.5, 0.5)
        canopy(mb, top + Vector((math.cos(a) * r * 0.75, math.sin(a) * r * 0.75, r * rnd.uniform(-0.1, 0.25))), r * rnd.uniform(0.62, 0.8), rnd, n=6, m=3, greens=greens)

def planter_box(mb, x, y, z, s=2.2, h=0.55, col=CONC_LT):
    box(mb, x - s / 2, x + s / 2, y - s / 2, y + s / 2, z, z + h, col, top=CONC_XLT, skip=("-z",))
    box(mb, x - s / 2 + 0.18, x + s / 2 - 0.18, y - s / 2 + 0.18, y + s / 2 - 0.18, z + h, z + h + 0.03, SOIL, skip=("-z",))

def bench(mb, M, col=PLY):
    xb = X(mb, M)
    for sx_ in (-0.85, 0.85):
        box(xb, sx_ - 0.07, sx_ + 0.07, -0.25, 0.25, 0.0, 0.42, STEEL_DK, skip=("-z",))
    box(xb, -1.1, 1.1, -0.28, 0.28, 0.42, 0.52, col)
    box(xb, -1.1, 1.1, 0.22, 0.3, 0.52, 1.0, col)

def container(mb, mu, atlas, M, length, paint, rnd, word, st, back_word=None, twin=False):
    """A shipping container about the middle of its base: palette ends, frame and roof, its long sides sprayed."""
    main, dark = PAINTS[paint]
    xb = X(mb, M)
    hl, hw, hh, e = length / 2, CONT_W / 2, CONT_H, 0.035
    xb.face([(-hl, -hw, hh), (hl, -hw, hh), (hl, hw, hh), (-hl, hw, hh)], dark, hint=UP)
    for s in (-1, 1):
        xb.face([(s * hl, -hw, 0), (s * hl, hw, 0), (s * hl, hw, hh), (s * hl, -hw, hh)], main, hint=(s, 0, 0))
        for sy in (-1, 1):
            xa, xc = sorted((s * (hl - 0.16), s * (hl + 0.03)))
            ya, yb = sorted((sy * (hw - 0.14), sy * (hw + e)))
            box(xb, xa, xc, ya, yb, 0.0, hh + 0.03, dark)
    for sy in (-1, 1):
        ya, yb = sorted((sy * (hw - 0.1), sy * (hw + e)))
        box(xb, -hl + 0.16, hl - 0.16, ya, yb, hh - 0.14, hh + 0.03, dark, skip=("-x", "+x"))
        box(xb, -hl + 0.16, hl - 0.16, ya, yb, 0.0, 0.16, dark, skip=("-x", "+x", "-z"))
    # the doors' end: lock rods, the gap between the leaves, handles
    for y in (-0.8, -0.32, 0.32, 0.8):
        box(xb, hl, hl + 0.06, y - 0.035, y + 0.035, 0.1, hh - 0.1, STEEL_LT, skip=("-x",))
        box(xb, hl, hl + 0.1, y - 0.11, y + 0.11, 1.0, 1.12, STEEL_DK, skip=("-x",))
    box(xb, hl, hl + 0.03, -0.03, 0.03, 0.08, hh - 0.08, dark, skip=("-x",))
    for y in (-0.9, -0.45, 0.0, 0.45, 0.9):
        box(xb, -hl - 0.045, -hl, y - 0.1, y + 0.1, 0.18, hh - 0.18, dark, skip=("+x",))
    hexcol = main
    c1 = atlas.alloc(length, CONT_H, PPM_BOX)
    paint_container(c1, hexcol, rnd, word, st)
    c2 = c1
    if not twin:
        c2 = atlas.alloc(length, CONT_H, PPM_BOX)
        paint_container(c2, hexcol, rnd, back_word, STYLES[rnd.randrange(len(STYLES))])
    mu.panel(xb.at((-hl, -hw, 0)), xb.at((hl, -hw, 0)), CONT_H, c1)
    mu.panel(xb.at((hl, hw, 0)), xb.at((-hl, hw, 0)), CONT_H, c2)

# on the play floor

def build_can(root):
    """The giant spray can leaning on its plinth at the middle."""
    mb, gloss = MB(), MB()
    n = 20
    stripes = [PAINTS["magenta"][0], PAINTS["magenta"][0], "EDEDEB", "EDEDEB"]
    lathe(mb, [(CAN_R, 0.0), (CAN_R, 0.62), (CAN_R - 0.14, 0.76), (2.55, 0.76), (2.55, 1.1), (2.42, 1.2), (0.0, 1.2)], n,
          [stripes, CONC_XLT, CONC_LT, [PAINTS["cyan"][0], PAINTS["cyan"][0], PAINTS["yellow"][0], PAINTS["yellow"][0]], CONC_XLT, CONC_LT])
    M = Matrix.Translation((-0.55, 0.2, 1.2)) @ Matrix.Rotation(math.radians(24.0), 4, "Z") @ Matrix.Rotation(math.radians(11.0), 4, "Y")
    xb, xg = X(mb, M), X(gloss, M)
    mg, mgd = PAINTS["magenta"]
    r = 1.5
    band = [mg] * 4 + [PAINTS["yellow"][0]] * 2 + [mg] * 4 + [PAINTS["cyan"][0]] * 2 + [mg] * 4 + [PAINTS["yellow"][0]] * 2
    lathe(xb, [(r - 0.1, 0.0), (r, 0.1), (r, 0.42), (r, 1.7), (r, 2.0), (r, 3.3), (r, 3.6), (r, 4.9), (r + 0.03, 4.95), (r + 0.03, 5.1), (r - 0.14, 5.36), (0.98, 5.62), (0.62, 5.74),
               (0.62, 5.88), (0.47, 5.88), (0.47, 6.55), (0.4, 6.66), (0.0, 6.66)], n,
          [STEEL_DK, STEEL_LT, mg, "EDEDEB", band, "EDEDEB", mg, STEEL_DK, STEEL_LT, STEEL_LT, "C9CDD2", STEEL_LT, STEEL, STEEL_DK, "F2F2ED", "EDEDEB", "F2F2ED"], cap0=STEEL_DK)
    # the nozzle and the paint it left
    box(xb, 0.3, 0.56, -0.12, 0.12, 6.2, 6.4, STEEL_DK)
    noz = Vector(xb.at((0.6, 0.0, 6.3)))
    tube(gloss, [noz, noz + Vector((0.25, 0.1, -0.5)), noz + Vector((0.3, 0.12, -1.3)), noz + Vector((0.3, 0.12, -1.9))], 0.12, 6, mg, rs=[0.1, 0.13, 0.07, 0.12])
    f = blob_fn(random.Random(4), lobes=4, rough=0.2)
    gloss.face([(1.75 + 0.8 * f(t) * math.cos(t), 0.9 + 0.62 * f(t) * math.sin(t), 1.215) for t in (2 * PI * i / 14 for i in range(14))], mg, hint=UP)
    obstacle_round(0.0, 0.0, CAN_R, height=8.0)
    mark = mk("MK_SPRAY", tuple(noz), parent=root)
    return [mb.build("DECO_%s_can" % N_, parent=root), gloss.build("DECO_%s_gloss_can" % N_, parent=root)], [mark]

def rail_mesh(mb, M, paint):
    xb = X(mb, M)
    main, dark = PAINTS[paint]
    tube(xb, [(-4.5, 0, 0.1), (-4.5, 0, 0.85), (4.5, 0, 0.85), (4.5, 0, 0.1)], 0.1, 6, main, cols=[dark, main, dark])
    for x in (-2.25, 0.0, 2.25):
        box(xb, x - 0.07, x + 0.07, -0.07, 0.07, 0.0, 0.78, dark, skip=("-z", "+z"))
    for x in (-4.5, -2.25, 0.0, 2.25, 4.5):
        box(xb, x - 0.28, x + 0.28, -0.24, 0.24, 0.0, 0.06, STEEL_DK, skip=("-z",))

def ledge_mesh(mb, M, rnd):
    xb = X(mb, M)
    hl, hw, hh = 4.0, 0.65, 0.8
    cols = rnd.sample(["red", "blue", "yellow", "green", "orange", "purple", "magenta", "cyan"], 4)
    for k in range(4):
        x0, x1 = -hl + 2 * hl * k / 4, -hl + 2 * hl * (k + 1) / 4
        for sy in (-1, 1):
            xb.face([(x0, sy * hw, 0), (x1, sy * hw, 0), (x1, sy * hw, hh - 0.2), (x0, sy * hw, hh - 0.2)], PAINTS[cols[(k + (sy > 0)) % 4]][0], hint=(0, sy, 0))
            xb.face([(x0, sy * hw, hh - 0.2), (x1, sy * hw, hh - 0.2), (x1, sy * hw, hh), (x0, sy * hw, hh)], CONC_LT, hint=(0, sy, 0))
    for s in (-1, 1):
        xb.face([(s * hl, -hw, 0), (s * hl, hw, 0), (s * hl, hw, hh), (s * hl, -hw, hh)], CONC_B, hint=(s, 0, 0))
    xb.face([(-hl, -hw + 0.1, hh), (hl, -hw + 0.1, hh), (hl, hw - 0.1, hh), (-hl, hw - 0.1, hh)], CONC_XLT, hint=UP)
    for sy in (-1, 1):
        ya, yb = sorted((sy * (hw - 0.1), sy * (hw + 0.02)))
        box(xb, -hl - 0.012, hl + 0.012, ya, yb, hh - 0.08, hh + 0.02, STEEL_LT, skip=("-z",))

def barrier_mesh(mb, M, cols):
    """A concrete road barrier, painted in three lengths."""
    xb = X(mb, M)
    prof = [(-0.35, 0.0), (-0.35, 0.18), (-0.16, 0.45), (-0.11, 1.0), (0.11, 1.0), (0.16, 0.45), (0.35, 0.18), (0.35, 0.0)]
    for k in range(3):
        x0, x1 = -1.8 + 1.2 * k, -0.6 + 1.2 * k
        for (y0, z0), (y1, z1) in zip(prof[:-1], prof[1:]):
            xb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z1), (x0, y1, z1)], cols[k % len(cols)] if abs(y0) > 0.12 or z0 < 0.9 else CONC_XLT, away=((x0 + x1) / 2, 0, 0.3))
    for s in (-1, 1):
        xb.face([(s * 1.8, y, z) for y, z in prof], CONC_LT, hint=(s, 0, 0))

def build_on_floor(root, atlas, mu):
    cont, plant, trees, furn = MB(), MB(), MB(), MB()
    rnd = random.Random(23)
    words = ["TURBO", "NİTRO", "KRAL", "VRUM", "RENK", "DRIFT"]
    for i, (x, y, turn, paint, top) in enumerate(BOXES):
        container(cont, mu, atlas, place(x, y, 0.0, turn), CONT_L, paint, rnd, words[2 * i], STYLES[(2 + 3 * i) % 8], back_word=words[2 * i + 1])
        obstacle(rect_poly(x, y, CONT_L + 0.1, CONT_W + 0.1, turn), height=CONT_H * (2 if top else 1) + 0.05)
        if top:
            container(cont, mu, atlas, place(x + 0.9, y + 0.9, CONT_H + 0.03, turn + 16.0), CONT_S, top, rnd, "34", STYLES[4], back_word="GAZ")
    for i, (x, y) in enumerate(PLANTERS):
        pa, pb = (("orange", "white"), ("green", "white"))[i]
        ring = [PAINTS[pa][0]] * 2 + [PAINTS[pb][0]] * 2
        lathe(plant, [(PLANTER_R, 0.0), (PLANTER_R, 0.8), (PLANTER_R - 0.1, 0.92), (PLANTER_R - 0.55, 0.92), (PLANTER_R - 0.55, 0.74), (0.0, 0.8)], 16,
              [ring, STEEL_LT, CONC_XLT, CONC_DK, GRASS[i % 2]], cx=x, cy=y)
        tree(trees, x, y, 0.75, 6.4, 3.3, rnd, clumps=4)   # tall: the leaves stay over the chase camera (4 m up)
        obstacle_round(x, y, PLANTER_R, height=4.5)
    for x, y, turn, paint in RAILS:
        rail_mesh(furn, place(x, y, 0.0, turn), paint)
        obstacle(rect_poly(x, y, 9.4, 0.5, turn), height=0.95)
    for x, y, turn in LEDGES:
        ledge_mesh(furn, place(x, y, 0.0, turn), rnd)
        obstacle(rect_poly(x, y, 8.0, 1.34, turn), height=0.82)
    schemes = [("E63C32", "F2F2ED"), ("F2C230", "2B2D33"), ("2878F0", "F2F2ED"), ("FF8A1F", "F2F2ED")]
    for i, (x, y, turn) in enumerate(BARRIERS):
        barrier_mesh(furn, place(x, y, 0.0, turn), schemes[(i // 2) % 4])
        obstacle(rect_poly(x, y, 3.6, 0.7, turn), height=1.0)
    return [cont.build("DECO_%s_containers" % N_, parent=root), plant.build("DECO_%s_planters" % N_, parent=root),
            furn.build("DECO_%s_furniture" % N_, parent=root)], trees

# loose things a car knocks about (BRK_: a body and a network id each in the scene)

def prop_mesh(kind, k):
    """A loose prop about its own foot (origin on the ground, middle of its base); every one stands taller than half a metre."""
    mb = MB()
    if kind == "cone":
        box(mb, -0.3, 0.3, -0.3, 0.3, 0.0, 0.07, CONE_DK)
        lathe(mb, [(0.23, 0.07), (0.17, 0.32), (0.13, 0.5), (0.06, 0.82)], 8, [CONE, CONE_W, CONE], cap1=CONE_DK)
    elif kind == "trash":
        main, dark = PAINTS[("blue", "red", "yellow", "green", "orange", "teal")[k % 6]]
        lathe(mb, [(0.4, 0.0), (0.44, 0.05), (0.44, 0.34), (0.47, 0.38), (0.44, 0.42), (0.44, 0.7), (0.47, 0.74), (0.44, 0.78), (0.44, 1.02), (0.4, 1.06)], 10,
              [STEEL_DK, main, dark, dark, "EDEDEB", dark, dark, main, STEEL_DK], cap0=STEEL_DK, cap1=STEEL)
    elif kind == "crate":
        s = 0.95
        body, lid = ((PLY, PLY_LT), (PLY_B, PLY), (PLY_LT, PLY))[k % 3]
        box(mb, -s / 2, s / 2, -s / 2, s / 2, 0.0, s, body, top=lid)
        for z in (0.12, 0.72):
            box(mb, -s / 2 - 0.03, s / 2 + 0.03, -s / 2 - 0.03, s / 2 + 0.03, z, z + 0.12, PLY_DK)
    elif kind == "barrier":
        cols = ("FF591A", "F2F2ED")
        for sx_ in (-0.8, 0.8):
            beam(mb, (sx_, -0.32, 0.0), (sx_, 0.0, 1.0), 0.09, STEEL_DK)
            beam(mb, (sx_, 0.32, 0.0), (sx_, 0.0, 1.0), 0.09, STEEL_DK)
        for z0 in (0.38, 0.78):
            for i in range(6):
                x0, x1 = -0.96 + 0.32 * i, -0.64 + 0.32 * i
                skip = tuple(f for f, on in (("-x", i > 0), ("+x", i < 5)) if on)
                box(mb, x0, x1, -0.045, 0.045, z0, z0 + 0.24, cols[i % 2], skip=skip)
    elif kind == "spraycan":
        main, dark = PAINTS[("cyan", "yellow", "green", "orange", "purple", "red")[k % 6]]
        r = 0.3
        lathe(mb, [(r - 0.03, 0.0), (r, 0.04), (r, 0.3), (r, 0.62), (r, 0.9), (r - 0.03, 0.97), (0.14, 1.05), (0.14, 1.1), (0.11, 1.1), (0.11, 1.26)], 10,
              [STEEL_DK, main, "EDEDEB", main, STEEL_LT, "C9CDD2", STEEL_DK, "F2F2ED", "EDEDEB"], cap0=STEEL_DK, cap1="F2F2ED")
    return mb

def prop_spots():
    rnd = random.Random(8)
    S = []
    # slaloms of cones along the paver cross, spray cans round the monument
    for a in range(4):
        ca, sa = round(math.cos(a * PI / 2)), round(math.sin(a * PI / 2))
        for i, r in enumerate((16.0, 21.0, 26.0)):
            off = 1.1 if i % 2 else -1.1
            S.append(("cone", ca * r - sa * off, sa * r + ca * off, 0.0))
    for k in range(4):
        a = math.radians(45 + 90 * k)
        S.append(("spraycan", 5.4 * math.cos(a), 5.4 * math.sin(a), rnd.uniform(0, 360)))
    # crates and drums by the containers, drums by the planters
    for x, y, turn, paint, top in BOXES:
        t = (math.cos(math.radians(turn)), math.sin(math.radians(turn)))
        n = (-t[1], t[0])
        inw = 1 if (x * n[0] + y * n[1]) < 0 else -1
        for dt, dn, kind in ((-3.6, 2.3, "crate"), (-1.9, 2.6, "crate"), (3.6, 2.2, "trash"), (4.7, 2.4, "trash"), (0.8, -2.3, "spraycan")):
            S.append((kind, x + t[0] * dt + n[0] * dn * inw, y + t[1] * dt + n[1] * dn * inw, rnd.uniform(0, 90)))
    for x, y in PLANTERS:
        S.append(("trash", x + (PLANTER_R + 0.9) * math.cos(math.radians(25.0)), y + (PLANTER_R + 0.9) * math.sin(math.radians(25.0)), 0.0))
        S.append(("spraycan", x + (PLANTER_R + 1.0) * math.cos(math.radians(115.0)), y + (PLANTER_R + 1.0) * math.sin(math.radians(115.0)), 30.0))
    # cones and a sawhorse by each rail and ledge
    for x, y, turn, paint in RAILS:
        s = 1 if y > 0 else -1
        S += [("cone", x - 6.0, y, 0.0), ("cone", x + 6.0, y, 0.0), ("barrier", x - 8.5 * s, y + 2.0 * s, 14.0)]
    for x, y, turn in LEDGES:
        s = 1 if x > 0 else -1
        S += [("cone", x, y - 5.4, 0.0), ("cone", x, y + 5.4, 0.0), ("crate", x + 2.4 * s, y + 7.4 * s, 15.0)]
    # a drum and a cone at each pair of road barriers
    for i in range(0, len(BARRIERS), 2):
        (x0, y0, _), (x1, y1, _) = BARRIERS[i], BARRIERS[i + 1]
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        l = math.hypot(cx, cy)
        S += [("trash", cx + cx / l * 1.8, cy + cy / l * 1.8, 0.0), ("cone", x0 + (x0 - cx) * 1.25, y0 + (y0 - cy) * 1.25, 0.0)]
    return S

PROP_R = {"cone": 0.43, "trash": 0.47, "crate": 0.72, "barrier": 1.02, "spraycan": 0.3}   # the round each one turns in

def build_props(root):
    objs, count, spots = [], {}, []
    for k, (kind, x, y, turn) in enumerate(prop_spots()):
        assert foot_dist(x, y) > 0.75, "a loose %s in something solid at %.1f, %.1f" % (kind, x, y)
        assert rim_sd(x, y) < -1.2, "a loose %s off the floor at %.1f, %.1f" % (kind, x, y)
        assert abs(math.hypot(x, y) - SPAWN_R) > 4.6, "a loose %s on the starts' ring at %.1f, %.1f" % (kind, x, y)
        assert all(math.hypot(x - px, y - py) > PROP_R[kind] + PROP_R[other] + 0.08 for other, px, py in spots), "two loose props touch at %.1f, %.1f" % (x, y)
        count[kind] = count.get(kind, 0) + 1
        ob = prop_mesh(kind, k).build("BRK_%s_%02d" % (kind, count[kind]), loc=(x, y, 0.03), parent=root)
        ob.rotation_euler = (0.0, 0.0, math.radians(turn))
        objs.append(ob)
        spots.append((kind, x, y))
    return objs, count

# on the terrace: the container yard (north), the pool (east), the half pipe (west), the gate (south)

def paint_ply(c, rnd, styles):
    """The half pipe's end: plywood sheets, a character under each deck, tags."""
    sl, Xg, Yg = c.all()
    sheet = nhash(np.floor(Xg / 2.44).astype(np.int64), np.floor(Yg / 1.22).astype(np.int64), 91)
    img = rgb("C0915C") * (0.9 + 0.14 * sheet + 0.06 * nnoise(Xg / 0.08, Yg / 1.4, 92))[..., None]
    seam = np.maximum(nstep(0.47, 0.495, np.abs((Xg / 2.44) % 1.0 - 0.5)), nstep(0.47, 0.495, np.abs((Yg / 1.22) % 1.0 - 0.5)))
    c.A.img[sl] = img * (1.0 - 0.3 * seam)[..., None]
    for x0, x1, kind in ((0.3, 4.4, 0), (c.W - 4.4, c.W - 0.3, 1)):
        st = styles.pop(0)
        styles.append(st)
        field(c, x0, x1, 0.25, c.Hm - 0.4, st["cloud"], rnd.choice(SPRAY[:10]), rnd)
        if kind == 0:
            st_monster(c, (x0 + x1) / 2, c.Hm * 0.5, 1.15, rnd.choice(SPRAY[:10]), rnd)
        else:
            st_can(c, (x0 + x1) / 2, c.Hm * 0.45, 0.95, rnd.choice(SPRAY[:10]), rnd)
    scatter(c, 0.3, c.W - 1.2, 0.2, c.Hm - 1.0, rnd, 8, big=0.4)
    weather(c, 0.0, k=0.6)

def build_terrace(root, atlas, mu, trees):
    mb, gloss = MB(), MB()
    rnd = random.Random(37)
    styles = list(STYLES)
    out = []

    # north: three containers, one stacked askew, a striped awning, a turning sign
    y0 = H + 6.2
    container(mb, mu, atlas, place(17.5, y0, Z1, 0.0), CONT_L, "teal", rnd, "ASFALT", STYLES[5], twin=True)
    container(mb, mu, atlas, place(15.4, y0 + 0.2, Z1 + CONT_H + 0.03, -9.0), CONT_S, "yellow", rnd, "34", STYLES[1], twin=True)
    container(mb, mu, atlas, place(27.4, H + 4.6, Z1, 0.0), CONT_S, "red", rnd, "GAZ", STYLES[4], twin=True)
    ya, yb = H + 4.6 - CONT_W / 2 - 1.5, H + 4.6 - CONT_W / 2 - 0.04
    for k in range(8):
        xa, xb_ = 24.4 + 0.75 * k, 24.4 + 0.75 * (k + 1)
        col = ("E63C32", "F2F2ED")[k % 2]
        mb.face([(xa, ya, Z1 + 2.05), (xb_, ya, Z1 + 2.05), (xb_, yb, Z1 + 2.5), (xa, yb, Z1 + 2.5)], col, hint=UP)
        mb.face([(xa, ya, Z1 + 2.04), (xb_, ya, Z1 + 2.04), (xb_, yb, Z1 + 2.49), (xa, yb, Z1 + 2.49)], col, hint=DOWN)
        mb.face([(xa, ya, Z1 + 1.8), (xb_, ya, Z1 + 1.8), (xb_, ya, Z1 + 2.05), (xa, ya, Z1 + 2.05)], col, hint=(0, -1, 0))
        mb.face([(xa, ya + 0.01, Z1 + 1.8), (xb_, ya + 0.01, Z1 + 1.8), (xb_, ya + 0.01, Z1 + 2.04), (xa, ya + 0.01, Z1 + 2.04)], col, hint=(0, 1, 0))
    for x in (24.5, 30.3):
        beam(mb, (x, ya + 0.06, Z1), (x, ya + 0.06, Z1 + 2.05), 0.07, STEEL_DK, caps=(False, False))
    for x, y in ((11.6, H + 3.4), (22.5, H + 3.0), (9.8, H + 8.2)):
        for i in range(rnd.randint(2, 4)):
            box(mb, x - 0.6, x + 0.6, y - 0.5, y + 0.5, Z1 + 0.16 * i, Z1 + 0.16 * i + 0.13, (PLY_B, PLY)[i % 2], skip=("-z",))
    sx_, sy_ = 31.0, H + 2.6
    cylinder(mb, sx_, sy_, 0.3, Z1, Z1 + 0.3, 8, STEEL_DK, top=STEEL_DK)
    cylinder(mb, sx_, sy_, 0.09, Z1 + 0.3, Z1 + 5.0, 6, GALV)
    sb = MB()
    tri = circle(3, 0.95, 0.0, 0.0, PI / 6)
    for i in range(3):
        a, b = tri[i], tri[(i + 1) % 3]
        sb.face([(a[0], a[1], 0.0), (b[0], b[1], 0.0), (b[0], b[1], 1.5), (a[0], a[1], 1.5)], PAINTS[("magenta", "yellow", "cyan")[i]][0], away=(0, 0, 0.75))
    sb.face([(x, y, 1.5) for x, y in tri], STEEL_DK, hint=UP)
    sb.face([(x, y, 0.0) for x, y in tri], STEEL_DK, hint=DOWN)
    out.append(sb.build("DECO_%s_spinZ_sign_1" % N_, loc=(sx_, sy_, Z1 + 5.0), parent=root))

    # east: the pool, a raised round bowl with a tiled inside, and the tall wall behind it
    cx, cy, Ro, Ri, top = H + 5.0, 2.0, 3.8, 3.3, Z1 + 1.7
    c = atlas.alloc(2 * PI * Ro, top - Z1, PPM_BOX)
    paint_face(c, 0.0, rnd, ["KAOS", "HIZ", "PARK"], styles, lo=0.05)
    n = 24
    for i in range(n):
        a0, a1 = 2 * PI * i / n, 2 * PI * (i + 1) / n
        p0, p1 = (cx + Ro * math.cos(a0), cy + Ro * math.sin(a0)), (cx + Ro * math.cos(a1), cy + Ro * math.sin(a1))
        mu.face([(p0[0], p0[1], Z1), (p1[0], p1[1], Z1), (p1[0], p1[1], top), (p0[0], p0[1], top)],
                [c.uv(c.W * i / n, 0), c.uv(c.W * (i + 1) / n, 0), c.uv(c.W * (i + 1) / n, c.Hm), c.uv(c.W * i / n, c.Hm)], (math.cos((a0 + a1) / 2), math.sin((a0 + a1) / 2), 0))
    lathe(mb, [(Ro, top - 0.02), (Ro + 0.1, top), (Ro + 0.1, top + 0.14), (Ri - 0.1, top + 0.14)], n, ["EDEDEB", "F2F2ED", "EDEDEB"], cx=cx, cy=cy, a0=0.0)
    lathe(mb, [(Ri - 0.1, top), (Ri - 0.1, top + 0.14)], n, ["D9D9D3"], cx=cx, cy=cy, inward=True, a0=0.0)
    zb = Z1 + 0.15
    tiles = [POOL[0], POOL[1], POOL[0], POOL[2]]
    lathe(gloss, [(0.0, zb), (1.5, zb), (2.4, zb + 0.28), (2.95, zb + 0.8), (Ri, zb + 1.2), (Ri, top + 0.02)], n, [POOL[3], POOL[3], POOL[2], POOL[3], tiles], cx=cx, cy=cy, inward=True, a0=0.0)
    wx, wh = H + DOUT - 0.75, 5.4
    c = atlas.alloc(10.0, wh, PPM_FACE)
    paint_face(c, 40.0, rnd, ["PATEN"], styles, lo=0.05)
    mu.panel((wx, cy + 5.0, Z1), (wx, cy - 5.0, Z1), wh, c)
    box(mb, wx, wx + 0.4, cy - 5.0, cy + 5.0, Z1, Z1 + wh, CONC_DK, top=CONC_XLT, skip=("-x", "-z"))
    for y in (cy - 7.6, cy + 7.6):
        planter_box(mb, H + 5.6, y, Z1)
        tree(trees, H + 5.6, y, Z1 + 0.5, 3.4, 2.3, rnd)

    # west: the half pipe, end on to the plaza
    yc, xa, xb_ = 2.0, -(H + 2.7), -(H + 8.9)
    flat, R, vert, deck = 2.4, 3.1, 0.3, 1.9
    zb = Z1 + 0.12
    zt = zb + R + vert
    half = flat + R + deck
    prof = [(-half, zt), (-(flat + R), zt), (-(flat + R), zt - vert)]
    prof += [(-flat + R * math.cos(math.radians(a)), zb + R + R * math.sin(math.radians(a))) for a in (195, 210, 225, 240, 255, 270)]
    prof += [(flat + R * math.cos(math.radians(a)), zb + R + R * math.sin(math.radians(a))) for a in (270, 285, 300, 315, 330, 345, 360)]
    prof += [(flat + R, zt), (half, zt)]
    for i, ((a0, z0), (a1, z1)) in enumerate(zip(prof[:-1], prof[1:])):
        col = PLY_LT if z0 == z1 == zt else (PLY, PLY_B)[i % 2]
        mb.face([(xa, yc + a0, z0), (xb_, yc + a0, z0), (xb_, yc + a1, z1), (xa, yc + a1, z1)], col, hint=(0, -(z1 - z0), a1 - a0))
    c = atlas.alloc(2 * half, zt - Z1, PPM_FACE)
    paint_ply(c, rnd, styles)
    for (a0, z0), (a1, z1) in zip(prof[:-1], prof[1:]):
        if a1 - a0 < 1e-6:
            continue
        mu.face([(xa, yc + a0, Z1), (xa, yc + a1, Z1), (xa, yc + a1, z1), (xa, yc + a0, z0)],
                [c.uv(a0 + half, 0), c.uv(a1 + half, 0), c.uv(a1 + half, z1 - Z1), c.uv(a0 + half, z0 - Z1)], (1, 0, 0))
        mb.face([(xb_, yc + a0, Z1), (xb_, yc + a1, Z1), (xb_, yc + a1, z1), (xb_, yc + a0, z0)], PLY_DK, hint=(-1, 0, 0))
    for s in (-1, 1):
        mb.face([(xa, yc + s * half, Z1), (xb_, yc + s * half, Z1), (xb_, yc + s * half, zt), (xa, yc + s * half, zt)], PLY_DK, hint=(0, s, 0))
        tube(mb, [(xa - 0.02, yc + s * (flat + R), zt), (xb_ + 0.02, yc + s * (flat + R), zt)], 0.075, 6, STEEL_LT)
        ye = yc + s * (half - 0.07)
        for x in (xa - 0.05, (xa + xb_) / 2, xb_ + 0.05):
            beam(mb, (x, ye, zt), (x, ye, zt + 1.05), 0.08, STEEL_DK, caps=(False, True))
        for dz in (0.55, 1.05):
            beam(mb, (xa - 0.05, ye, zt + dz), (xb_ + 0.05, ye, zt + dz), 0.06, STEEL_DK)
            beam(mb, (xb_ + 0.05, ye, zt + dz), (xb_ + 0.05, yc + s * (flat + R + 0.1), zt + dz), 0.06, STEEL_DK)

    # south: the gate, its board between two posts, trees and benches either side
    yg = -(H + DOUT - 0.5)
    z0, z1 = FENCE_TOP + 0.35, FENCE_TOP + 2.55
    for x in (-6.9, 6.9):
        box(mb, x - 0.28, x + 0.28, yg - 0.28, yg + 0.28, Z1, z1 + 0.25, STEEL_XDK, skip=("-z",))
        box(mb, x - 0.45, x + 0.45, yg - 0.45, yg + 0.45, Z1, Z1 + 0.6, CONC_B, skip=("-z",))
    box(mb, -6.62, 6.62, yg - 0.1, yg + 0.1, z0 - 0.08, z1 + 0.08, STEEL_XDK)
    c = atlas.alloc(13.0, z1 - z0, PPM_BOX)
    paint_sign(c, rnd)
    mu.panel((6.5, yg + 0.12, z0), (-6.5, yg + 0.12, z0), z1 - z0, c)
    mu.panel((-6.5, yg - 0.12, z0), (6.5, yg - 0.12, z0), z1 - z0, c)
    for x in (-9.2, 9.2):
        planter_box(mb, x, -(H + 6.0), Z1)
        tree(trees, x, -(H + 6.0), Z1 + 0.5, 3.6, 2.4, rnd)
        bench(mb, place(x * 0.62, -(H + 3.2), Z1, 180.0))
    return [mb.build("DECO_%s_terrace" % N_, parent=root), gloss.build("DECO_%s_gloss_pool" % N_, parent=root)] + out

# beyond the fence: the pavement and the street round the park, lamps and trees, the blocks, the far city

def facade(mb, P, nrm, width, z0, h, wall, rnd, fh=3.3, ground=4.0, shop=None, glass=GLASS):
    """A street front as bands (nothing overlaid): a ground floor, then floors of sill, windows between piers, and head."""
    def band(za, zb, col, s0=0.0, s1=None):
        s1 = width if s1 is None else s1
        mb.face([P(s0, za), P(s1, za), P(s1, zb), P(s0, zb)], col, hint=nrm)
    bays = max(2, int(width / 3.3))
    bw = width / bays
    if shop:
        band(z0, z0 + 0.5, CONC_DK)
        for b in range(bays):
            band(z0 + 0.5, z0 + 3.0, wall[0], b * bw, b * bw + 0.15 * bw)
            band(z0 + 0.5, z0 + 3.0, glass[(b * 3) % len(glass)], b * bw + 0.15 * bw, (b + 1) * bw - 0.15 * bw)
            band(z0 + 0.5, z0 + 3.0, wall[0], (b + 1) * bw - 0.15 * bw, (b + 1) * bw)
            band(z0 + 3.0, z0 + ground, shop[b % len(shop)], b * bw, (b + 1) * bw)
    else:
        band(z0, z0 + ground, wall[0])
    floors = max(0, int((h - ground - 0.6) / fh))
    for f in range(floors):
        zf = z0 + ground + f * fh
        band(zf, zf + 1.0, wall[1])
        pier = bw * 0.28
        for b in range(bays):
            band(zf + 1.0, zf + fh - 0.55, wall[0], b * bw, b * bw + pier)
            g = WARM if rnd.random() < 0.06 else "D8D1BE" if rnd.random() < 0.12 else glass[rnd.randrange(len(glass))]
            band(zf + 1.0, zf + fh - 0.55, g, b * bw + pier, (b + 1) * bw - pier)
            band(zf + 1.0, zf + fh - 0.55, wall[0], (b + 1) * bw - pier, (b + 1) * bw)
        band(zf + fh - 0.55, zf + fh, wall[0])
    band(z0 + ground + floors * fh, z0 + h, wall[1])

def water_tank(mb, x, y, z, rnd):
    for dx, dy in ((-0.9, -0.9), (0.9, -0.9), (0.9, 0.9), (-0.9, 0.9)):
        beam(mb, (x + dx, y + dy, z), (x + dx * 0.9, y + dy * 0.9, z + 2.2), 0.14, STEEL_DK, caps=(False, False))
    lathe(mb, [(1.35, z + 2.2), (1.4, z + 4.6), (0.0, z + 5.5)], 8, [(PLY_B, PLY_DK), STEEL_DK], cx=x, cy=y, cap0=PLY_DK)

def building(mb, x0, x1, y0, y1, h, wall, rnd, fronts, shop=None, tank=False, roof="7A7C74", z0=None):
    """A block: street fronts on the sides named in fronts (S, N, W, E), plain walls elsewhere, a flat roof with its clutter."""
    z0 = Z1 if z0 is None else z0
    top = z0 + h
    sides = {
        "S": (lambda s, z: (x0 + s, y0, z), (0, -1, 0), x1 - x0), "N": (lambda s, z: (x1 - s, y1, z), (0, 1, 0), x1 - x0),
        "W": (lambda s, z: (x0, y1 - s, z), (-1, 0, 0), y1 - y0), "E": (lambda s, z: (x1, y0 + s, z), (1, 0, 0), y1 - y0),
    }
    for key, (P, nrm, width) in sides.items():
        if key in fronts:
            facade(mb, P, nrm, width, z0, h, wall, rnd, shop=shop)
        else:
            mb.face([P(0, z0), P(width, z0), P(width, top), P(0, top)], wall[-1], hint=nrm)
    mb.face([(x0, y0, top - 0.5), (x1, y0, top - 0.5), (x1, y1, top - 0.5), (x0, y1, top - 0.5)], roof, hint=UP)
    cxm, cym = (x0 + x1) / 2, (y0 + y1) / 2
    box(mb, cxm - 2.0, cxm + 1.0, cym - 1.5, cym + 1.5, top - 0.5, top + 2.2, wall[-1], top=roof, skip=("-z",))
    if tank:
        water_tank(mb, x0 + (x1 - x0) * 0.28, y0 + (y1 - y0) * 0.6, top - 0.5, rnd)
    for _ in range(2):
        ax, ay = rnd.uniform(x0 + 2, x1 - 3.6), rnd.uniform(y0 + 2, y1 - 3.1)
        box(mb, ax, ax + 1.6, ay, ay + 1.1, top - 0.5, top + 0.5, GALV, top=GALV_DK, skip=("-z",))

def street_lamp(mb, glow, base, out):
    base, out = Vector(base), Vector(out)
    up = Vector((0, 0, 1))
    tube(mb, [base, base + up * 6.6, base + up * 7.5 + out * 0.5, base + up * 7.7 + out * 1.9], 0.1, 5, STEEL_DK, rs=[0.13, 0.09, 0.08, 0.07])
    hd = base + up * 7.62 + out * 2.2
    side = Vector((-out.y, out.x, 0.0)) * 0.24
    mb.face([hd - out * 0.55 - side + up * 0.1, hd + out * 0.55 - side + up * 0.1, hd + out * 0.55 + side + up * 0.1, hd - out * 0.55 + side + up * 0.1], STEEL_XDK, hint=UP)
    glow.face([hd - out * 0.5 - side * 0.85, hd + out * 0.5 - side * 0.85, hd + out * 0.5 + side * 0.85, hd - out * 0.5 + side * 0.85], WARM, hint=DOWN)

def build_city(root, atlas, mu, trees):
    st, bl, glow, far = MB(), MB(), MB(), MB()
    rnd = random.Random(61)
    zr = Z1 - 0.15
    D = DOUT
    # the pavement, the street and the far pavement as rings round the park; a zebra at the gate
    rings = []
    for k in range(4):
        runs = [(0, 42, 7, False), (42, 54, 20, True), (54, 96, 7, False)] if k == 0 else [(0, 96, 16, False)]
        for a, b, n, zebra in runs:
            sp = Span("street", k, a, b)
            sp.n, sp.zebra = n, zebra
            rings.append(sp)
        sp = Span("street", k, corner=True)
        sp.zebra = False
        rings.append(sp)
    for sp in rings:
        strip(st, sp, [(D, Z1), (D + 5.7, Z1)], PAVE_B)
        strip(st, sp, [(D + 5.7, Z1), (D + 6.0, Z1), (D + 6.0, zr)], KERB)
        if sp.zebra:
            strip(st, sp, [(D + 6.0, zr), (D + 7.0, zr)], ASPH_A)
            strip(st, sp, [(D + 7.0, zr), (D + 16.0, zr)], [ROAD_LINE if 2 <= j <= 17 and j % 2 == 0 else ASPH_A for j in range(sp.n)])
            strip(st, sp, [(D + 16.0, zr), (D + 17.0, zr)], ASPH_A)
        else:
            strip(st, sp, [(D + 6.0, zr), (D + 11.35, zr)], ASPH_A)
            strip(st, sp, [(D + 11.35, zr), (D + 11.65, zr)], [ROAD_Y, ASPH_A])
            strip(st, sp, [(D + 11.65, zr), (D + 17.0, zr)], ASPH_A)
        strip(st, sp, [(D + 17.0, zr), (D + 17.0, Z1), (D + 17.3, Z1)], KERB)
        strip(st, sp, [(D + 17.3, Z1), (D + 22.0, Z1)], PAVE_A)
    # lamps and trees in planters along the near pavement
    for k in range(4):
        sp = Span("street", k, 0, 96)
        for i in range(8):
            u = 6.0 + 12.0 * i
            if k == 0 and 36.0 < u < 60.0:
                continue
            if i in (1, 6):
                street_lamp(st, glow, sp.pt(u / 96.0, D + 5.0, Z1), SIDE_OUT[k])
            else:
                x, y, _ = sp.pt(u / 96.0, D + 3.2, Z1)
                planter_box(st, x, y, Z1)
                tree(trees, x, y, Z1 + 0.5, rnd.uniform(3.2, 4.0), rnd.uniform(2.1, 2.7), rnd)
        cs = Span("street", k, corner=True)
        for t in (0.2, 0.8):
            x, y, _ = cs.pt(t, D + 3.4, Z1)
            planter_box(st, x, y, Z1)
            tree(trees, x, y, Z1 + 0.5, rnd.uniform(3.2, 4.0), rnd.uniform(2.1, 2.7), rnd)
        street_lamp(st, glow, cs.pt(0.5, D + 18.0, Z1), -cs.out(0.5))

    # the blocks across the street: brick and plaster fronts, two of them with a painted end wall facing the park
    E0 = H + D + 22.0                                   # the building line (92 m out)
    def walls(i):
        if i % 3 == 0:
            return [BRICK[0], BRICK[1], BRICK_DK]
        if i % 3 == 1:
            p = PLASTER[i % len(PLASTER)]
            return [p, PLASTER[(i + 3) % len(PLASTER)], "C8B88C"]
        return [BRICK[2], BRICK[3], BRICK_DK]
    shops = [["E63C32", "F2F2ED"], ["1F47B8", "F2C230"], ["3FAF5B", "F2F2ED"], ["F2268C", "5CC8F2"], ["FF8A1F", "2B2D33"]]
    north = [(-84, -58, 21, False), (-56, -30, 27, True), (-28, -8, 17, False), (-6, 12, 23, True), (14, 32, 19.5, "mural"), (34, 60, 25, True), (62, 84, 16, False)]
    for i, (x0, x1, h, tank) in enumerate(north):
        if tank == "mural":
            c = atlas.big[0]
            paint_big_sun(c, rnd)
            w = walls(1)
            building(bl, x0, x1, E0, E0 + 18, h, w, rnd, "", tank=True)
            mu.panel((x0 + 1.0, E0 - 0.06, Z1 + 5.0), (x1 - 1.0, E0 - 0.06, Z1 + 5.0), 13.0, c)
            facade(bl, lambda s, z, x0=x0: (x0 + s, E0 - 0.3, z), (0, -1, 0), x1 - x0, Z1, 4.6, w, rnd, ground=4.6, shop=shops[i % 5])
            bl.face([(x0, E0 - 0.3, Z1 + 4.6), (x1, E0 - 0.3, Z1 + 4.6), (x1, E0, Z1 + 4.6), (x0, E0, Z1 + 4.6)], w[2], hint=UP)
        else:
            building(bl, x0, x1, E0 + rnd.uniform(0, 2), E0 + 18 + rnd.uniform(0, 6), h, walls(i), rnd, "SWE", shop=shops[i % 5], tank=tank)
    east = [(-84, -60, 18, False), (-58, -40, 24, True), (-38, -20, 19.5, "mural"), (-18, 10, 29, True), (12, 36, 17, False), (38, 62, 24, True), (64, 84, 20, False)]
    for i, (y0, y1, h, tank) in enumerate(east):
        if tank == "mural":
            c = atlas.big[1]
            paint_big_rainbow(c, rnd)
            w = walls(0)
            building(bl, E0, E0 + 18, y0, y1, h, w, rnd, "", tank=True)
            mu.panel((E0 - 0.06, y1 - 1.0, Z1 + 5.0), (E0 - 0.06, y0 + 1.0, Z1 + 5.0), 13.0, c)
            facade(bl, lambda s, z, y1=y1: (E0 - 0.3, y1 - s, z), (-1, 0, 0), y1 - y0, Z1, 4.6, w, rnd, ground=4.6, shop=shops[(i + 2) % 5])
            bl.face([(E0 - 0.3, y0, Z1 + 4.6), (E0 - 0.3, y1, Z1 + 4.6), (E0, y1, Z1 + 4.6), (E0, y0, Z1 + 4.6)], w[2], hint=UP)
        else:
            building(bl, E0 + rnd.uniform(0, 2), E0 + 18 + rnd.uniform(0, 6), y0, y1, h, walls(i + 1), rnd, "WSN", shop=shops[(i + 2) % 5], tank=tank)
    building(bl, E0 + 1, E0 + 26, E0 + 1, E0 + 26, 34, walls(2), rnd, "SW", shop=shops[0], tank=True)
    building(bl, -E0 - 24, -E0 - 1, E0 + 1, E0 + 24, 22, walls(1), rnd, "SE", shop=shops[1], tank=True)
    building(bl, E0 + 1, E0 + 24, -E0 - 22, -E0 - 1, 15, walls(3), rnd, "NW", shop=shops[3])
    # south: low shops either side of the gate's axis
    for i, (x0, x1, h) in enumerate([(-84, -60, 8.5), (-58, -36, 11.5), (-34, -12, 8.0), (12, 34, 11.0), (36, 58, 7.5), (60, 84, 12.0)]):
        building(bl, x0, x1, -E0 - 16 - rnd.uniform(0, 4), -E0 - rnd.uniform(0, 1.5), h, walls(i + 2), rnd, "NWE", shop=shops[(i + 1) % 5], tank=i in (1, 5))
    # west: a small park, a lawn a step up with bigger trees, blocks behind it
    lawn = (-E0 - 44.0, -E0 - 1.0, -70.0, 70.0)
    box(st, lawn[0], lawn[1], lawn[2], lawn[3], Z1, Z1 + 0.3, KERB, top=GRASS[0], skip=("-z",))
    for i in range(18):
        x, y = rnd.uniform(lawn[0] + 4, lawn[1] - 4), -64.0 + 128.0 * (i + rnd.uniform(0.1, 0.9)) / 18
        tree(trees, x, y, Z1 + 0.3, rnd.uniform(4.5, 6.5), rnd.uniform(3.2, 4.6), rnd, clumps=4)
    for i, (y0, y1, h) in enumerate([(-84, -52, 26), (-48, -14, 20), (-10, 24, 31), (28, 56, 23), (60, 84, 18)]):
        building(bl, lawn[0] - 22, lawn[0] - 2, y0, y1, h, walls(i), rnd, "ENS", shop=shops[i % 5], tank=i % 2 == 0)

    # the ground the city stands on, and the far city: plain towers in the haze, nearer and taller to the north and east
    gr = MB()
    for k in range(4):
        for corner in (False, True):
            g = Span("street", k, 0, 96, corner=corner)
            strip(gr, g, [(D + 22.0, Z1 - 0.02), (D + 480.0, Z1 - 0.02)], "8E8E88")
    def tower(x, y, w, d, h, col, win, band=7.0, crown=None):
        z = Z1
        nb = max(2, int(h / band))
        faces = []
        if abs(x) > w / 2:
            sx_ = -1 if x > 0 else 1
            faces.append((lambda s, zz: (x + sx_ * w / 2, y - d / 2 + s, zz), (sx_, 0, 0), d))
        if abs(y) > d / 2:
            sy_ = -1 if y > 0 else 1
            faces.append((lambda s, zz: (x - w / 2 + s, y + sy_ * d / 2, zz), (0, sy_, 0), w))
        for P, nrm, width in faces:
            for b in range(nb):
                za, zb = z + h * b / nb, z + h * (b + 1) / nb
                zm = za + (zb - za) * 0.4
                far.face([P(0, za), P(width, za), P(width, zm), P(0, zm)], col, hint=nrm)
                far.face([P(0, zm), P(width, zm), P(width, zb), P(0, zb)], win, hint=nrm)
        far.face([(x - w / 2, y - d / 2, z + h), (x + w / 2, y - d / 2, z + h), (x + w / 2, y + d / 2, z + h), (x - w / 2, y + d / 2, z + h)], col, hint=UP)
        if crown == "spire":
            beam(far, (x, y, z + h), (x, y, z + h + h * 0.22), 1.2, col, caps=(False, True))
        elif crown == "step":
            box(far, x - w * 0.3, x + w * 0.3, y - d * 0.3, y + d * 0.3, z + h, z + h + h * 0.12, col, skip=("-z",))
    nt = 58
    for i in range(nt):
        a = 2 * PI * (i + rnd.uniform(-0.3, 0.3)) / nt
        ne = 0.5 + 0.5 * math.cos(a - PI / 4)            # 1 toward the north-east, the backdrop of most views
        r = rnd.uniform(190.0, 250.0) + (i % 3) * rnd.uniform(30.0, 60.0)
        h = rnd.uniform(24.0, 44.0) + ne * rnd.uniform(4.0, 30.0) + (i % 3) * 9.0 + (22.0 if i % 7 == 3 else 0.0)
        w, d = rnd.uniform(18.0, 34.0), rnd.uniform(18.0, 34.0)
        ci = rnd.randrange(len(FAR))
        tower(r * math.cos(a), r * math.sin(a), w, d, h, FAR[ci], FAR_WIN[(ci + i) % len(FAR_WIN)], band=rnd.choice((5.0, 7.0, 9.0)), crown=rnd.choice((None, None, "spire", "step", "step")))
    return [st.build("DECO_%s_street" % N_, parent=root), glow.build("DECO_%s_glow_lamps" % N_, parent=root), bl.build("DECO_%s_blocks" % N_, parent=root),
            gr.build("DECO_%s_shell_ground" % N_, parent=root), far.build("DECO_%s_shell_skyline" % N_, parent=root)]

# the mask, the checks, the export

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
    """The least room round PaintMode.SpawnPose's ring (any angle: its own obstacles can turn a start on)."""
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
    COLB = MB()
    atlas, mu = Atlas(), Mural()
    atlas.big = [atlas.alloc(16.0, 13.0, PPM_BIG), atlas.alloc(16.0, 13.0, PPM_BIG)]   # the two end walls first: the ramps' faces fill the rest of their shelf
    atlas.split([int(math.ceil(line_len(qp_arc()) * PPM_FACE)) + 6, int(math.ceil(math.hypot(RQ, RQ) * PPM_FACE)) + 6])
    spans, s_total = make_spans()
    objs = []
    floor_picture = paint_floor()
    if PREVIEW_DIR:
        write_png(os.path.join(PREVIEW_DIR, "pg_floor.png"), shrink(floor_picture.img, 2))
    objs.append(build_floor(root, floor_picture))
    objs += build_colliders(root)
    objs.append(build_paint_layer(root))
    objs += build_rim(root, atlas, mu, spans, s_total)
    objs += build_fence(root, spans)
    o, lamps = build_masts(root)
    objs += o
    o, marks = build_can(root)
    objs += o
    o, trees = build_on_floor(root, atlas, mu)
    objs += o
    objs += build_terrace(root, atlas, mu, trees)
    objs += build_city(root, atlas, mu, trees)
    objs.append(trees.build("DECO_%s_trees" % N_, parent=root))
    objs.append(COLB.build("COL_%s_obstacles" % N_, parent=root))
    assert not L._P["new"], "palette untouched"

    rows, solid, soft = write_mask()
    room = spawn_clearance()
    assert room > 4.5, "an obstacle on the spawn ring (%.1f m)" % room
    n_open, cut_off, narrow = mask_checks(rows)
    assert not cut_off, "cells no car can reach: %s" % cut_off
    props, prop_count = build_props(root)
    objs += props

    write_png(OUT_MURALS, atlas.img, flip=True)
    if PREVIEW_DIR:
        write_png(os.path.join(PREVIEW_DIR, "pg_murals.png"), shrink(atlas.img[::-1], 4))
    objs.append(mu.build(root, OUT_MURALS))
    mural_tris = mu.tris

    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    per, total = L.stats()
    export_fbx(OUT_FBX)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
    by_prefix = {}
    for name, t in per.items():
        by_prefix[name.split("_")[0]] = by_prefix.get(name.split("_")[0], 0) + t
    rep = dict(fbx=OUT_FBX, tris_total=total, tris_by_prefix=by_prefix, per_object={k: v for k, v in per.items() if not k.startswith("BRK_")},
               floor_picture=dict(path=OUT_FLOOR, pixels=FLOOR_N), murals_picture=dict(path=OUT_MURALS, pixels=ATLAS_N, rows_used=atlas.top, filled=round(atlas.used / ATLAS_N ** 2, 3), tris=mural_tris),
               mask=dict(path=OUT_MASK, solid=solid, no_bomb=soft, rows=rows, paintable=n_open, paintable_share=round(n_open / (CELLS * CELLS), 3), unreachable=len(cut_off), narrow=narrow),
               spawn_ring_clearance=round(room, 2), sun=dict(elevation=52.0, unity_yaw=205.0),
               play=dict(half=H, corner_radius=RC, pit_wall=Z1, deck=Z2, fence_top=FENCE_TOP),
               loose_props=prop_count, objects=[x.name for x in objs if not x.name.startswith("BRK_")],
               markers=sorted(o.name for o in bpy.data.objects if o.name.startswith("MK_")))
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("TRIS", total, by_prefix, "MURALS rows", atlas.top, "of", ATLAS_N, "MASK solid", solid, "no-bomb", soft, "SPAWN ROOM %.1f" % room,
          "PAINTABLE", n_open, "%.1f%%" % (100.0 * n_open / (CELLS * CELLS)), "NARROW", len(narrow), "PROPS", prop_count)
    for r in rows:
        print("MASK", r)
    print("REPORT", OUT_REPORT)

if __name__ == "__main__":
    main()
