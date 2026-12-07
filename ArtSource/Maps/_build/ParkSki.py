# Kayak Merkezi (PARK USTASI): a ski resort's car park on a clear cold day.
# Two terraces (lower z 0, upper z 2.4) joined by one ramp; ploughed snow banks all round; black ice in the aisles (ParkSki_Ice drive surface in Unity).
# Exports:
#   Assets/_Game/Art/Arenas/ParkSki.fbx       the whole scene: floors, ice, banks, lodge, lift, world, markers
#   Assets/_Game/Art/Arenas/ParkSkiChair.fbx  one lift chair, grip at the origin, facing Unity +Z (Blender -Y)
#
# Blender (x, y, z) is Unity (-x, z, -y) about the origin (lower lot's middle line, lower floor height)
# Prefixes: ROAD_ floor and ice (collider), COL_ collider only, DECO_ looks only; *_snow_* snow shader, *_glow_* lit, *_ice_* ice
# Unity reads everything from markers:
#   MK_BAY_nnn    a bay's middle on its floor, local -Y (Unity forward) pointing into it
#   MK_SPAWN_nn   a start, local -Y its heading
#   MK_LIFT_nn    the chairs' loop along the cables (up the right-hand cable, back down the other)
#   MK_SMOKE_n    chimney tops; MK_LAMP_n warm porch lights
#
# usage: blender -b --factory-startup --python ArtSource/Maps/_build/ParkSki.py
import sys, os, math, random, json

BASE = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy
from mathutils import Vector
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

ART = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "ParkSki_report.json")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "ParkSki.blend")

# Existing palette cells only: a colour snaps to the nearest cell of the city palette, which stays untouched.
_snap = {}
def _snap_cell_of(hexstr):
    h = hexstr.lower().lstrip("#")
    c = _snap.get(h)
    if c is None:
        rgb = tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
        best, bd = None, 1e18
        for cy in range(16):
            for cx in range(16):
                p = L._cellpx(cx, cy)
                d = sum((p[i] - rgb[i]) ** 2 for i in range(3))
                if d < bd:
                    best, bd = (cx, cy), d
        c = _snap[h] = best
    return c
L.cell_of = _snap_cell_of

UP, DOWN = (0, 0, 1), (0, 0, -1)
RND = random.Random(4207)

XL, XU = 68.0, 60.0                 # half widths: lower lot, upper lot
Y0, YS, Y1 = -50.0, 2.0, 52.0       # south edge, the step, north edge
H = 2.4                             # upper terrace height
RW = 8.0                            # ramp half width; it is cut into the upper terrace
RAMP = [(2.0, 0.0), (4.0, 0.2), (14.0, 2.2), (16.0, 2.4)]
RAMP_END = RAMP[-1][0]
BERM = 1.2                          # snow ridge along the step and the ramp cut
GATE = 7.0                          # half width of the closed entrance in the south bank
BAY_W, BAY_D = 3.2, 6.0
LINE_Z, ICE_Z, FROST_Z = 0.02, 0.03, 0.045
WALL_H = 4.2

C_WET = ["1C1C1E", "18181A", "1F1F24"]
C_BAY = ["2B2B30", "29292E", "2D2B29"]
C_SLUSH = ["3A3C41", "34363C", "3A3D44"]
SNOW = ["F2F2ED", "EDEDEB", "EFEFEA", "E6E6EA"]
SNOW_SH = ["D9D9D3", "C9CDD2", "D0CFC8"]
ICE = ["A8D0FF", "BFEAFA", "8CBFE6", "A9C9E8"]
WHITE, YELLOW, RED, BLUE, ORANGE = "F2F2ED", "F5CC1A", "CC1F1A", "24579A", "FF591A"
LOG_A, LOG_B, TIMBER_D, TIMBER_L, PLANK = "8A4A22", "734D29", "4B3524", "B07A45", "C48D55"
STONE_A, STONE_B, STONE_C = "6B6E66", "7A7C74", "8D8478"
STEEL, STEEL_LT, STEEL_DK, DARK = "8F979F", "C9CDD2", "5A5F66", "1F1F24"
ROCK = ["4A4F57", "5C6068", "3A444F"]
PINE = ["1A5C28", "266B33", "2F4A2B"]
PINE_FAR = ["2F4A2B", "35402F", "3B5A35"]
TRUNK = "4D3B2C"
WARM, WARM2, FROSTED = "FFE27A", "FFE9A8", "C9CDD2"

def lnorm(a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    l = math.hypot(dx, dy)
    return (-dy / l, dx / l)

def circle(n, r, cx=0.0, cy=0.0, a0=0.0):
    return [(cx + r * math.cos(a0 + 2 * math.pi * i / n), cy + r * math.sin(a0 + 2 * math.pi * i / n)) for i in range(n)]

def box(mb, x0, x1, y0, y1, z0, z1, col, top=None, skip=()):
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    if "+z" not in skip: mb.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col, away=c)
    if "-z" not in skip: mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], col, away=c)
    if "+x" not in skip: mb.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], col, away=c)
    if "-x" not in skip: mb.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], col, away=c)
    if "+y" not in skip: mb.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], col, away=c)
    if "-y" not in skip: mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], col, away=c)

def cbox(mb, x0, x1, y0, y1, z0, z1, col, top=None, bevel=0.04):
    # chamfered edges, no bottom
    mb.box(x0, x1, y0, y1, z0, z1, col, top=top, bottom=False, bevel=bevel)

def obox(mb, cx, cy, ang, hl, hw, z0, z1, col, top=None, skip=()):
    ca, sa = math.cos(ang), math.sin(ang)
    def P(sx, sy, z):
        return (cx + ca * sx * hl - sa * sy * hw, cy + sa * sx * hl + ca * sy * hw, z)
    c = (cx, cy, (z0 + z1) / 2)
    if "+z" not in skip: mb.face([P(-1, -1, z1), P(1, -1, z1), P(1, 1, z1), P(-1, 1, z1)], top or col, away=c)
    if "-z" not in skip: mb.face([P(-1, -1, z0), P(1, -1, z0), P(1, 1, z0), P(-1, 1, z0)], col, away=c)
    for a, b in (((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1)), ((-1, -1), (1, -1))):
        mb.face([P(a[0], a[1], z0), P(b[0], b[1], z0), P(b[0], b[1], z1), P(a[0], a[1], z1)], col, away=c)

def prism(mb, poly, z0, z1, col, top=None, bottom=None):
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(b[1] - a[1], -(b[0] - a[0]), 0))
    if top: mb.face([(x, y, z1) for x, y in poly], top, hint=UP)
    if bottom: mb.face([(x, y, z0) for x, y in poly], bottom, hint=DOWN)

def taper(mb, cx, cy, r0, r1, z0, z1, n, col, top=None):
    a = circle(n, r0, cx, cy, math.pi / n)
    b = circle(n, r1, cx, cy, math.pi / n)
    for i in range(n):
        j = (i + 1) % n
        mb.face([(a[i][0], a[i][1], z0), (a[j][0], a[j][1], z0), (b[j][0], b[j][1], z1), (b[i][0], b[i][1], z1)], col, away=(cx, cy, (z0 + z1) / 2))
    if top: mb.face([(x, y, z1) for x, y in b], top, hint=UP)

def beam(mb, p0, p1, t, col, caps=True):
    p0, p1 = Vector(p0), Vector(p1)
    d = (p1 - p0).normalized()
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((1, 0, 0))
    u = d.cross(ref).normalized()
    v = d.cross(u).normalized()
    h = t / 2
    cs = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    A = [p0 + u * (a * h) + v * (b * h) for a, b in cs]
    B = [p1 + u * (a * h) + v * (b * h) for a, b in cs]
    mid = (p0 + p1) / 2
    for i in range(4):
        j = (i + 1) % 4
        mb.face([A[i], A[j], B[j], B[i]], col, away=mid)
    if caps:
        mb.face(A, col, hint=tuple(-d))
        mb.face(B, col, hint=tuple(d))

def strip(mb, a, b, w, z, col):
    nx, ny = lnorm(a, b)
    h = w / 2
    mb.face([(a[0] + nx * h, a[1] + ny * h, z), (b[0] + nx * h, b[1] + ny * h, z), (b[0] - nx * h, b[1] - ny * h, z), (a[0] - nx * h, a[1] - ny * h, z)], col, hint=UP)

def smooth(ob, deg=40.0):
    # soft normals for the snow, creases kept
    me = ob.data
    for p in me.polygons: p.use_smooth = True
    me.set_sharp_from_angle(angle=math.radians(deg))
    me.update()
    return ob

def smooth01(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)

def _hash(ix, iy):
    n = (ix * 374761393 + iy * 668265263) & 0xffffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff
    return ((n ^ (n >> 16)) & 0xffff) / 65535.0

def vnoise(x, y):
    ix, iy = math.floor(x), math.floor(y)
    fx, fy = x - ix, y - iy
    ux, uy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a, b = _hash(ix, iy), _hash(ix + 1, iy)
    c, d = _hash(ix, iy + 1), _hash(ix + 1, iy + 1)
    return (a + (b - a) * ux) * (1 - uy) + (c + (d - c) * ux) * uy

def ramp_z(y):
    if y <= RAMP[0][0]: return RAMP[0][1]
    for (ya, za), (yb, zb) in zip(RAMP, RAMP[1:]):
        if y <= yb: return za + (zb - za) * (y - ya) / (yb - ya)
    return RAMP[-1][1]

def lot_inside(x, y, m=0.0):
    return (abs(x) <= XL + m and Y0 - m <= y <= YS + m) or (abs(x) <= XU + m and YS - m <= y <= Y1 + m)

LIFT_C, LIFT_R, LIFT_H = (400.0, 150.0), 260.0, 110.0

def terrain_h(x, y):
    if lot_inside(x, y, 1e-6): return -0.8
    base = 0.045 * min(max(y + 50.0, 0.0), 110.0)
    d = math.hypot(max(abs(x) - XL, 0.0), max(Y0 - y, y - Y1, 0.0))
    far = smooth01((d - 15.0) / 220.0)
    # the access road's corridor stays plain
    road = smooth01((abs(x) - 8.0) / 40.0) if y < Y0 else 1.0
    hills = (vnoise(x / 140.0 + 3.1, y / 140.0 + 7.7) * 26.0 + vnoise(x / 60.0 + 9.0, y / 60.0 + 4.0) * 9.0) * far * road
    north = smooth01((y - 60.0) / 500.0) * 55.0
    valley = -smooth01((-y - 150.0) / 400.0) * 18.0
    lift = LIFT_H * smooth01(1.0 - math.hypot(x - LIFT_C[0], y - LIFT_C[1]) / LIFT_R)
    return base + hills + north + valley + lift

# ---------------------------------------------------------------- plan

BAYS = []       # x, y, z, into x, into y
BAY_ROWS = {}

def add_row(name, x0, y0, z, dx, dy, n, into):
    l = math.hypot(*into)
    ix, iy = into[0] / l, into[1] / l
    for k in range(n):
        BAYS.append((x0 + dx * k, y0 + dy * k, z, ix, iy))
    BAY_ROWS[name] = BAY_ROWS.get(name, 0) + n

HB = BAY_W / math.sin(math.radians(45))

def plan_bays():
    BAYS.clear(); BAY_ROWS.clear()
    # lower: nose to the south bank, the entrance left open
    for k in range(39):
        x = -60.8 + BAY_W * k
        if abs(x) > GATE + 1.5: add_row("south", x, -46.5, 0.0, 0, 0, 1, (0, -1))
    # lower: the double row, back to back on y = -30, a cross aisle through its middle
    for s in (-1, 1):
        add_row("double", s * 12.8, -33.0, 0.0, s * BAY_W, 0, 14, (0, 1))
        add_row("double", s * 12.8, -27.0, 0.0, s * BAY_W, 0, 14, (0, -1))
        # lower: nose to the retaining wall
        add_row("wall", s * 14.4, -1.5, 0.0, s * BAY_W, 0, 10, (0, 1))
        # upper: nose to the step's snow ridge
        add_row("ridge", s * 13.6, 6.7, H, s * BAY_W, 0, 11, (0, -1))
        # upper: herringbone, each side leaning away from the middle
        add_row("herringbone", s * 33.0, 22.0, H, s * HB, 0, 6, (s, 1))
        # upper: nose to the north bank, either side of the lodge
        add_row("north", s * 27.2, 48.5, H, s * BAY_W, 0, 8, (0, 1))

def right_of(ix, iy):
    return (iy, -ix)

SPAWNS = []
def plan_spawns():
    # a grid in front of the ramp, nose to it
    SPAWNS.clear()
    for y in (-21.0, -14.4, -7.8):
        for x in (-10.5, -3.5, 3.5, 10.5):
            SPAWNS.append((x, y, 0.0, 0.0, 1.0))

# black ice: middle, radii, level (0 lower, 1 upper)
ICE_SPOTS = [(-40.0, -40.0, 9.0, 4.6, 0), (30.0, -39.6, 11.0, 4.8, 0), (-36.0, -20.5, 8.0, 5.0, 0), (36.0, -7.6, 10.0, 4.5, 0),
             (-24.0, -7.6, 6.0, 4.5, 0), (62.2, -16.0, 4.2, 7.0, 0), (-62.6, -38.0, 4.0, 6.5, 0),
             (-30.0, 12.6, 10.0, 4.5, 1), (40.0, 29.6, 9.0, 4.3, 1), (-40.0, 42.4, 8.0, 4.6, 1), (53.5, 10.5, 4.4, 6.0, 1)]
ICE_POLYS = []

def convex_hull(pts):
    pts = sorted(set(pts))
    def cross(o, a, b): return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo, hi = [], []
    for p in pts:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], p) <= 0: lo.pop()
        lo.append(p)
    for p in reversed(pts):
        while len(hi) >= 2 and cross(hi[-2], hi[-1], p) <= 0: hi.pop()
        hi.append(p)
    return lo[:-1] + hi[:-1]    # counter-clockwise

def plan_ice():
    ICE_POLYS.clear()
    r = random.Random(77)
    for cx, cy, rx, ry, lvl in ICE_SPOTS:
        n = 12
        pts = []
        for i in range(n):
            a = 2 * math.pi * (i + r.uniform(-0.25, 0.25)) / n
            k = r.uniform(0.78, 1.0)
            pts.append((round(cx + rx * k * math.cos(a), 3), round(cy + ry * k * math.sin(a), 3)))
        ICE_POLYS.append((convex_hull(pts), lvl))

def in_convex(p, poly, margin=0.0):
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        n = lnorm(a, b)
        if (p[0] - a[0]) * n[0] + (p[1] - a[1]) * n[1] < margin: return False
    return True

def seg_in_convex(a, b, poly):
    # the part of a..b inside a counter-clockwise convex polygon, as (t0, t1), or None
    t0, t1 = 0.0, 1.0
    dx, dy = b[0] - a[0], b[1] - a[1]
    for i in range(len(poly)):
        p, q = poly[i], poly[(i + 1) % len(poly)]
        n = lnorm(p, q)
        num = (a[0] - p[0]) * n[0] + (a[1] - p[1]) * n[1]
        den = dx * n[0] + dy * n[1]
        if abs(den) < 1e-12:
            if num < 0: return None
            continue
        t = -num / den
        if den > 0: t0 = max(t0, t)
        else: t1 = min(t1, t)
        if t0 >= t1: return None
    return (t0, t1)

# what stands in the lot: x0, x1, y0, y1, name, level
LODGE = (-20.5, 20.5, 36.9, 50.3)
PORCH = (-5.8, 5.8, 35.9, 36.9)
WALK = (-23.0, 23.0, 34.2, 36.9)
ISLES = [(9.7, 11.1, -35.4, -24.6, 0), (-11.1, -9.7, -35.4, -24.6, 0), (56.1, 57.5, -35.4, -24.6, 0), (-57.5, -56.1, -35.4, -24.6, 0),
         (-57.0, -53.0, -10.8, -6.7, 0), (47.0, 53.0, -16.2, -11.8, 0),
         (22.6, 25.4, 17.3, 25.2, 1), (-25.4, -22.6, 17.3, 25.2, 1)]
HEAPS = [(-56.0, -1.6, 5.0, 3.0, 0), (56.0, -1.6, 5.0, 3.0, 0), (-56.2, 48.4, 3.0, 3.0, 1), (56.2, 48.4, 3.0, 3.0, 1)]   # ploughed heaps: middle, radii, level
MASTS = [(10.4, -30.0, 0), (-10.4, -30.0, 0), (56.8, -30.0, 0), (-56.8, -30.0, 0), (50.0, -14.0, 0), (-24.0, 21.4, 1), (22.2, 35.6, 1), (-22.2, 35.6, 1)]
LOT_PINES = [(48.4, -14.0, 0, 6.4), (51.8, -13.6, 0, 5.0), (-24.0, 19.0, 1, 6.8), (-24.0, 23.6, 1, 5.2), (24.0, 23.4, 1, 5.6)]

# the lift's line: station, towers in and by the lot, towers on the slope, top
LIFT_A, LIFT_SLOPE = (-88.0, -20.0), 60.0 / 176.0
def lift_y(x): return LIFT_A[1] + LIFT_SLOPE * (x - LIFT_A[0])
LIFT_DIR = (176.0 / math.hypot(176.0, 60.0), 60.0 / math.hypot(176.0, 60.0))
LIFT_ANG = math.atan2(LIFT_DIR[1], LIFT_DIR[0])
LIFT_SIDE = (LIFT_DIR[1], -LIFT_DIR[0])
LIFT_HALF = 2.4
TOWERS = [(-55.0, 10.6, 0.16), (-21.7, 12.2, H), (24.0, 13.8, H + 0.16), (63.6, 15.6, None), (150.0, None, None), (240.0, None, None)]   # x, cable z, foot z (None: the land)
LIFT_TOP_X = 330.0

def lift_points():
    pts = [(LIFT_A[0], LIFT_A[1], 9.0)]
    for x, cz, _ in TOWERS:
        y = lift_y(x)
        pts.append((x, y, cz if cz is not None else terrain_h(x, y) + 11.0))
    y = lift_y(LIFT_TOP_X)
    pts.append((LIFT_TOP_X, y, terrain_h(LIFT_TOP_X, y) + 6.0))
    return pts

def solid_rects():
    r = [(LODGE[0], LODGE[1], LODGE[2], LODGE[3], "lodge", 1), (PORCH[0], PORCH[1], PORCH[2], PORCH[3], "porch", 1), (WALK[0], WALK[1], WALK[2], WALK[3], "walk", 1)]
    r += [(a, b, c, d, "isle", l) for a, b, c, d, l in ISLES]
    r += [(x - rx, x + rx, y - ry, y + ry, "heap", l) for x, y, rx, ry, l in HEAPS]
    r += [(x - 0.3, x + 0.3, y - 0.3, y + 0.3, "mast", l) for x, y, l in MASTS]
    r.append((-RW - BERM, RW + BERM, YS, RAMP_END, "ramp", 1))
    r.append((-XU, XU, YS, YS + BERM, "ridge", 1))
    return r

def bay_corners(b, grow=0.0):
    x, y, z, ix, iy = b
    rx, ry = right_of(ix, iy)
    return [(x + ix * a * (BAY_D / 2 + grow) + rx * c * (BAY_W / 2 + grow), y + iy * a * (BAY_D / 2 + grow) + ry * c * (BAY_W / 2 + grow))
            for a, c in ((1, 1), (1, -1), (-1, -1), (-1, 1))]

def boxes_overlap(a, b):
    # two bays as rectangles, shrunk a little: separating axes
    A, B = bay_corners(a, -0.02), bay_corners(b, -0.02)
    for P in (A, B):
        for i in range(2):
            ex, ey = P[i + 1][0] - P[i][0], P[i + 1][1] - P[i][1]
            l = math.hypot(ex, ey)
            ax, ay = ex / l, ey / l
            pa = [p[0] * ax + p[1] * ay for p in A]
            pb = [p[0] * ax + p[1] * ay for p in B]
            if max(pa) <= min(pb) or max(pb) <= min(pa): return False
    return True

def verify_plan():
    errors = []
    solids = solid_rects()
    def hits(x, y, lvl, m=0.0):
        return [s[4] for s in solids if s[5] == lvl and s[0] - m <= x <= s[1] + m and s[2] - m <= y <= s[3] + m]
    def on_floor(x, y, lvl, m):
        if lvl == 0: return abs(x) <= XL - m and Y0 + m <= y <= YS - m
        return abs(x) <= XU - m and YS + BERM + m <= y <= Y1 - m and not (abs(x) < RW + BERM + m and y < RAMP_END)
    for i, b in enumerate(BAYS):
        lvl = 1 if b[2] > 0 else 0
        rx, ry = right_of(b[3], b[4])
        for p in bay_corners(b):
            if not on_floor(p[0], p[1], lvl, 0.3): errors.append("bay %d off its floor %s" % (i + 1, p))
        for a in (-0.9, -0.45, 0, 0.45, 0.9):
            for c in (-0.8, -0.4, 0, 0.4, 0.8):
                x = b[0] + b[3] * a * BAY_D / 2 + rx * c * BAY_W / 2
                y = b[1] + b[4] * a * BAY_D / 2 + ry * c * BAY_W / 2
                if hits(x, y, lvl): errors.append("bay %d hits %s" % (i + 1, hits(x, y, lvl)))
        ax, ay = b[0] - b[3] * 8, b[1] - b[4] * 8
        if not on_floor(ax, ay, lvl, 1.5): errors.append("bay %d aisle off the floor" % (i + 1))
        if hits(ax, ay, lvl, 1.0): errors.append("bay %d aisle blocked %s" % (i + 1, hits(ax, ay, lvl, 1.0)))
    overlapping = 0
    for i in range(len(BAYS)):
        for j in range(i + 1, len(BAYS)):
            a, b = BAYS[i], BAYS[j]
            if a[2] != b[2] or math.hypot(a[0] - b[0], a[1] - b[1]) > 7.0: continue
            if boxes_overlap(a, b):
                overlapping += 1
                errors.append("bays %d %d overlap" % (i + 1, j + 1))
    gap = 1e9
    for i, s in enumerate(SPAWNS):
        if not on_floor(s[0], s[1], 0, 4.0): errors.append("spawn %d off the floor" % i)
        if hits(s[0], s[1], 0, 3.0): errors.append("spawn %d near %s" % (i, hits(s[0], s[1], 0, 3.0)))
        for b in BAYS:
            if b[2] > 0: continue
            if abs((s[0] - b[0]) * b[3] + (s[1] - b[1]) * b[4]) < BAY_D / 2 + 1 and abs((s[0] - b[0]) * b[4] - (s[1] - b[1]) * b[3]) < BAY_W / 2 + 1:
                errors.append("spawn %d in a bay" % i)
        for poly, lvl in ICE_POLYS:
            if lvl == 0 and in_convex(s[:2], poly, -3.0): errors.append("spawn %d on ice" % i)
        for t in SPAWNS[i + 1:]:
            gap = min(gap, math.hypot(s[0] - t[0], s[1] - t[1]))
    if gap < 6.5: errors.append("starts %.2f m apart" % gap)
    area, iced = 0.0, set()
    for k, (poly, lvl) in enumerate(ICE_POLYS):
        for p in poly:
            if not on_floor(p[0], p[1], lvl, 0.5): errors.append("ice %d off its floor %s" % (k, p))
            if hits(p[0], p[1], lvl, 0.3): errors.append("ice %d on %s" % (k, hits(p[0], p[1], lvl, 0.3)))
        for s in solids:
            if s[5] != lvl: continue
            for c in ((s[0], s[2]), (s[1], s[2]), (s[1], s[3]), (s[0], s[3]), ((s[0] + s[1]) / 2, (s[2] + s[3]) / 2)):
                if in_convex(c, poly, -0.3): errors.append("ice %d over %s" % (k, s[4]))
        for poly2, lvl2 in ICE_POLYS[k + 1:]:
            if lvl2 == lvl and (any(in_convex(p, poly2, -0.5) for p in poly) or any(in_convex(p, poly, -0.5) for p in poly2)):
                errors.append("ice %d overlaps another" % k)
        area += abs(sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly)))) / 2
        for i, b in enumerate(BAYS):
            if (1 if b[2] > 0 else 0) == lvl and any(in_convex(c, poly) for c in bay_corners(b) + [(b[0] - b[3] * 2, b[1] - b[4] * 2)]): iced.add(i)
    for x, y, l in MASTS:
        for i, b in enumerate(BAYS):
            if (1 if b[2] > 0 else 0) == l and in_convex((x, y), bay_corners(b, -0.05)[::-1]): errors.append("mast in bay %d" % (i + 1))
    if errors:
        raise RuntimeError("layout: " + "; ".join(errors[:12]) + " (%d)" % len(errors))
    return dict(bays=len(BAYS), bays_lower=sum(1 for b in BAYS if b[2] == 0), bays_upper=sum(1 for b in BAYS if b[2] > 0), by_row=dict(BAY_ROWS),
                overlapping_pairs=overlapping, spawns=len(SPAWNS), spawn_min_gap=round(gap, 2), ice_patches=len(ICE_POLYS), ice_area_m2=round(area, 1),
                bays_with_ice=len(iced), solids_checked=len(solids))

# ---------------------------------------------------------------- floors

def floor_kind(x, y, upper):
    ax = abs(x)
    if not upper:
        if y < -43.5: return "bay" if GATE + 1.5 < ax < 62.4 else "wet"
        if -36.0 < y < -24.0: return "bay" if 11.2 < ax < 56.0 else "wet"
        if y > -4.5: return "bay" if 12.8 < ax < 46.4 else "wet"
        if y < -42.5 or -37.0 < y < -36.0 or -24.0 < y < -23.0 or -5.5 < y < -4.5: return "slush" if ax > 11.2 else "wet"
        return "wet"
    if y < 3.7: return "slush"
    if y < 9.7: return "bay" if 12.0 < ax < 47.2 else "wet"
    if 18.75 < y < 25.25: return "bay" if 29.75 < ax < 58.9 else "wet"
    if y > 45.5: return "bay" if 25.6 < ax < 51.2 else "slush"
    if 9.7 < y < 10.7 or 17.75 < y < 18.75 or 25.25 < y < 26.25: return "slush" if ax > 12.0 else "wet"
    return "wet"

def build_floor(root):
    mb = MB()
    cols = dict(wet=C_WET, bay=C_BAY, slush=C_SLUSH)
    xs = [-68.0, -62.4, -56.0, -46.4, -28.0, -12.8, -11.2, -8.0, 0.0, 8.0, 11.2, 12.8, 28.0, 46.4, 56.0, 62.4, 68.0]
    ys = [-50.0, -43.5, -42.5, -37.0, -36.0, -30.0, -24.0, -23.0, -14.0, -5.5, -4.5, 2.0]
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            k = floor_kind((xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2, False)
            mb.face([(xs[i], ys[j], 0.0), (xs[i + 1], ys[j], 0.0), (xs[i + 1], ys[j + 1], 0.0), (xs[i], ys[j + 1], 0.0)], RND.choice(cols[k]), hint=UP)
    xs = [-60.0, -58.9, -47.2, -29.75, -25.6, -12.0, -8.0, 0.0, 8.0, 12.0, 25.6, 29.75, 47.2, 58.9, 60.0]
    ys = [2.0, 3.7, 9.7, 10.7, 16.0, 17.75, 18.75, 25.25, 26.25, 34.0, 45.5, 52.0]
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            if -RW <= xs[i] and xs[i + 1] <= RW and ys[j + 1] <= RAMP_END: continue
            k = floor_kind((xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2, True)
            mb.face([(xs[i], ys[j], H), (xs[i + 1], ys[j], H), (xs[i + 1], ys[j + 1], H), (xs[i], ys[j + 1], H)], RND.choice(cols[k]), hint=UP)
    for (ya, za), (yb, zb) in zip(RAMP, RAMP[1:]):
        for xa, xb in ((-RW, 0.0), (0.0, RW)):
            mb.face([(xa, ya, za), (xb, ya, za), (xb, yb, zb), (xa, yb, zb)], RND.choice(C_WET), hint=UP)
    return mb.build("ROAD_ParkSki_asphalt", parent=root)

def paint_lines(mb, frost):
    lines = {}
    for x, y, z, ix, iy in BAYS:
        rx, ry = right_of(ix, iy)
        for side in (1, -1):
            c = (x * rx + y * ry) + side * BAY_W / 2
            t = x * ix + y * iy
            lines.setdefault((round(ix, 3), round(iy, 3), round(c, 2), z), []).append((t - BAY_D / 2, t + BAY_D / 2 - 0.1))
    count = 0
    for (ix, iy, c, z), spans in lines.items():
        rx, ry = right_of(ix, iy)
        spans.sort()
        cur, out = list(spans[0]), []
        for a, b in spans[1:]:
            if a <= cur[1] + 0.01: cur[1] = max(cur[1], b)
            else:
                out.append(tuple(cur))
                cur = [a, b]
        out.append(tuple(cur))
        for a, b in out:
            p, q = (rx * c + ix * a, ry * c + iy * a), (rx * c + ix * b, ry * c + iy * b)
            strip(mb, p, q, 0.12, z + LINE_Z, WHITE)
            count += 1
            # the same line showing through the ice, frosted
            for poly, lvl in ICE_POLYS:
                if lvl != (1 if z > 0 else 0): continue
                cut = seg_in_convex(p, q, poly)
                if cut and (cut[1] - cut[0]) * math.hypot(q[0] - p[0], q[1] - p[1]) > 0.15:
                    s0 = (p[0] + (q[0] - p[0]) * cut[0], p[1] + (q[1] - p[1]) * cut[0])
                    s1 = (p[0] + (q[0] - p[0]) * cut[1], p[1] + (q[1] - p[1]) * cut[1])
                    strip(frost, s0, s1, 0.12, z + FROST_Z, FROSTED)
    return count

def arrow(mb, x, y, z, d, col=WHITE):
    # straight-on arrow, d = +1 pointing +y
    mb.face([(x - 0.16, y - d * 1.6, z), (x + 0.16, y - d * 1.6, z), (x + 0.16, y + d * 0.4, z), (x - 0.16, y + d * 0.4, z)], col, hint=UP)
    mb.face([(x - 0.6, y + d * 0.4, z), (x + 0.6, y + d * 0.4, z), (x, y + d * 1.6, z)], col, hint=UP)

def build_paint(root):
    mb, frost = MB(), MB()
    n = paint_lines(mb, frost)
    Z = LINE_Z
    for s in (-1, 1):
        strip(mb, (s * 11.4, -30.0), (s * 55.8, -30.0), 0.14, Z, YELLOW)
        # the ramp's edges, following its slope
        for (ya, za), (yb, zb) in zip(RAMP, RAMP[1:]):
            x = s * (RW - 0.35)
            mb.face([(x - 0.09, ya, za + Z), (x + 0.09, ya, za + Z), (x + 0.09, yb, zb + Z), (x - 0.09, yb, zb + Z)], YELLOW, hint=UP)
        # keep-clear hatching beside the ramp's foot and at the closed entrance
        for k in range(3):
            x0 = s * (RW + 0.6 + k * 1.1)
            mb.face([(x0, 1.6, Z), (x0 + s * 0.45, 1.6, Z), (x0 + s * 0.45 + s * 1.2, -1.6, Z), (x0 + s * 1.2, -1.6, Z)], YELLOW, hint=UP)
    for k in range(7):
        x0 = -6.3 + k * 1.9
        mb.face([(x0, -49.4, Z), (x0 + 0.5, -49.4, Z), (x0 + 1.7, -45.2, Z), (x0 + 1.2, -45.2, Z)], YELLOW, hint=UP)
    strip(mb, (-GATE, -45.0), (GATE, -45.0), 0.16, Z, YELLOW)
    # arrows: up the ramp on the right, down on the left, and along the cross aisle
    arrow(mb, 4.0, -1.2, Z, 1); arrow(mb, -4.0, -1.2, Z, -1)
    arrow(mb, 4.0, 19.4, H + Z, 1); arrow(mb, -4.0, 19.4, H + Z, -1)
    arrow(mb, 4.0, -39.8, Z, 1); arrow(mb, -4.0, -39.8, Z, -1)
    # the crossing from the ramp's head to the lodge
    for k in range(6):
        y0 = 26.6 + k * 1.25
        mb.face([(-2.6, y0, H + Z), (2.6, y0, H + Z), (2.6, y0 + 0.65, H + Z), (-2.6, y0 + 0.65, H + Z)], WHITE, hint=UP)
    return mb.build("DECO_ParkSki_paint", parent=root), frost.build("DECO_ParkSki_icepaint", parent=root), n

def build_bay_parts(root):
    mb = MB()
    for i, (x, y, z, ix, iy) in enumerate(BAYS):
        rx, ry = right_of(ix, iy)
        ang = math.atan2(ry, rx)
        # a timber sleeper as the wheel stop
        sx, sy = x + ix * (BAY_D / 2 - 0.5), y + iy * (BAY_D / 2 - 0.5)
        obox(mb, sx, sy, ang, 0.9, 0.13, z, z + 0.14, (TIMBER_D, "5E3419")[i % 2], top="6B4A2E", skip=("-z",))
        px, py = x + ix * 2.85 + rx * 1.35, y + iy * 2.85 + ry * 1.35
        obox(mb, px, py, ang, 0.045, 0.045, z, z + 2.1, STEEL_DK, skip=("-z", "+z"))
        obox(mb, px, py, ang, 0.21, 0.21, z + 2.44, z + 2.5, DARK, top=SNOW[i % 4], skip=("-z",))
        lamp = MB()
        obox(lamp, 0, 0, ang, 0.16, 0.16, 0.0, 0.34, WHITE, skip=("+z",))
        lamp.build("DECO_ParkSkiBayLamp_%03d" % (i + 1), loc=(px, py, z + 2.1), parent=root)
    return mb.build("DECO_ParkSki_bayparts", parent=root)

def build_ice(root):
    obs = []
    for k, (poly, lvl) in enumerate(ICE_POLYS):
        mb = MB()
        z = (H if lvl else 0.0)
        cx = sum(p[0] for p in poly) / len(poly)
        cy = sum(p[1] for p in poly) / len(poly)
        mb.face([(p[0], p[1], z + ICE_Z) for p in poly], ICE[k % len(ICE)], hint=UP)
        # a feathered lip down to the asphalt, so the sheet has no edge to see under
        n = len(poly)
        lip = []
        for i in range(n):
            a, b, c = poly[i - 1], poly[i], poly[(i + 1) % n]
            n1, n2 = lnorm(a, b), lnorm(b, c)
            s = max(0.3, 1 + n1[0] * n2[0] + n1[1] * n2[1])
            lip.append((b[0] - (n1[0] + n2[0]) / s * 0.35, b[1] - (n1[1] + n2[1]) / s * 0.35))
        for i in range(n):
            j = (i + 1) % n
            mb.face([(poly[i][0], poly[i][1], z + ICE_Z), (poly[j][0], poly[j][1], z + ICE_Z), (lip[j][0], lip[j][1], z + 0.004), (lip[i][0], lip[i][1], z + 0.004)],
                    ICE[(k + 1) % len(ICE)], hint=UP)
        obs.append(mb.build("ROAD_ParkSki_ice_%02d" % (k + 1), parent=root))
    return obs

# ---------------------------------------------------------------- snow banks, the step, colliders

def subdivide(path, each):
    out = [path[0]]
    for a, b in zip(path, path[1:]):
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        m = max(1, int(round(l / each)))
        for s in range(1, m + 1):
            out.append((a[0] + (b[0] - a[0]) * s / m, a[1] + (b[1] - a[1]) * s / m))
    return out

BANK = [(-0.4, 0.012), (0.0, 0.2), (0.12, 1.5), (0.8, 2.7), (2.2, 3.5), (3.8, 2.9), (6.2, -1.2)]   # outward, up

def bank_strip(mb, path, base, taper_ends=(False, False)):
    P = subdivide(path, 4.6)
    P1 = L.offset_path(P, -1.0)
    n = len(P)
    rings = []
    for i in range(n):
        mx, my = P1[i][0] - P[i][0], P1[i][1] - P[i][1]
        lump = 0.82 + 0.36 * vnoise(i * 0.37 + base * 3.1 + P[0][0], 1.7) + RND.uniform(-0.06, 0.06)
        end = 1.0
        if taper_ends[0] and i == 0: end = 0.6
        if taper_ends[1] and i == n - 1: end = 0.6
        ring = []
        for k, (d, h) in enumerate(BANK):
            if 3 <= k <= 5:
                d += RND.uniform(-0.25, 0.25)
                h *= lump * end
            ring.append((P[i][0] + mx * d, P[i][1] + my * d, base + h))
        rings.append(ring)
    for i in range(n - 1):
        for k in range(len(BANK) - 1):
            col = RND.choice(SNOW_SH) if k == 1 else RND.choice(SNOW)
            a, b, c, d = rings[i][k], rings[i + 1][k], rings[i + 1][k + 1], rings[i][k + 1]
            mid = ((a[0] + c[0]) / 2, (a[1] + c[1]) / 2, -40.0)
            mb.face([a, b, c, d], col, away=mid)
    for ring, sgn, j in ((rings[0], -1, 1), (rings[-1], 1, n - 2)):
        dx, dy = P[j][0] - P[0 if sgn < 0 else n - 1][0], P[j][1] - P[0 if sgn < 0 else n - 1][1]
        mb.face(list(ring), RND.choice(SNOW_SH), hint=(-dx, -dy, 0))
    return n

BANK_PATHS = [([(-60.2, 2.0), (-68.0, 2.0), (-68.0, -50.0), (-GATE, -50.0)], 0.0), ([(GATE, -50.0), (68.0, -50.0), (68.0, 2.0), (60.2, 2.0)], 0.0),
              ([(60.0, 2.015), (60.0, 52.0), (-60.0, 52.0), (-60.0, 2.015)], H)]

def build_banks(root):
    mb = MB()
    stations = 0
    for path, base in BANK_PATHS:
        stations += bank_strip(mb, path, base, taper_ends=(base > 0, base > 0))
    return smooth(mb.build("DECO_ParkSki_snow_banks", parent=root), 50.0), stations

RIDGE = [(-0.62, 0.0), (-0.5, 0.8), (0.0, 1.25), (0.5, 0.8), (0.62, 0.0)]

def build_ridge(root):
    # snow pushed up along the step and round the ramp's cut
    mb = MB()
    for s in (-1, 1):
        path = [(s * 61.0, YS + 0.62), (s * (RW + 0.6), YS + 0.62), (s * (RW + 0.6), RAMP_END - 0.1)]
        P = subdivide(path, 3.4)
        P1 = L.offset_path(P, 1.0)
        n = len(P)
        rings = []
        for i in range(n):
            mx, my = P1[i][0] - P[i][0], P1[i][1] - P[i][1]
            lump = (0.8 + 0.4 * vnoise(i * 0.45 + s * 5.0, 9.3)) * (0.35 if i == n - 1 else 1.0)
            rings.append([(P[i][0] + mx * d, P[i][1] + my * d, H + (0.005 if h == 0.0 else h * lump)) for d, h in RIDGE])
        for i in range(n - 1):
            for k in range(len(RIDGE) - 1):
                a, b, c, d = rings[i][k], rings[i + 1][k], rings[i + 1][k + 1], rings[i][k + 1]
                mb.face([a, b, c, d], RND.choice(SNOW), away=((a[0] + c[0]) / 2, (a[1] + c[1]) / 2, -40.0))
        mb.face(list(rings[-1]), RND.choice(SNOW_SH), hint=(0, 1, 0))
    return smooth(mb.build("DECO_ParkSki_snow_ridge", parent=root), 55.0)

def build_retaining(root):
    # the step's wall: stone panels between timber posts under a cap beam, and the ramp's cut
    mb = MB()
    for s in (-1, 1):
        x = RW
        k = 0
        while x < 60.2 - 0.01:
            x1 = min(x + 4.0, 60.2)
            a, b = sorted((s * x, s * x1))
            for z0, z1, col in ((0.0, 0.8, (STONE_A, STONE_B)[k % 2]), (0.8, 1.6, (STONE_B, STONE_C)[k % 2]), (1.6, H, (STONE_C, STONE_A)[k % 2])):
                mb.face([(a, YS, z0), (b, YS, z0), (b, YS, z1), (a, YS, z1)], col, hint=(0, -1, 0))
            if k > 0:
                px = s * x
                box(mb, px - 0.16, px + 0.16, YS - 0.2, YS, 0.0, H + 0.12, TIMBER_D, top=SNOW[k % 4], skip=("-z", "+y"))
            x = x1
            k += 1
        a, b = sorted((s * RW, s * 60.2))
        box(mb, a, b, YS - 0.14, YS, H - 0.32, H - 0.06, LOG_A, top=SNOW[0], skip=("+y", "-x", "+x"))
        # the cut's side: the wall shows above the ramp
        xw = s * RW
        side = [(xw, y, z) for y, z in RAMP] + [(xw, RAMP[0][0], H)]
        mb.face(side, STONE_B, hint=(-s, 0, 0))
        x0, x1 = sorted((xw - s * 0.14, xw))
        box(mb, x0, x1, YS, RAMP_END - 0.3, H - 0.3, H - 0.06, LOG_A, top=SNOW[1], skip=("-y", "+x" if s > 0 else "-x"))
        for y in (5.5, 9.0, 12.5):
            px0, px1 = sorted((xw - s * 0.2, xw))
            box(mb, px0, px1, y - 0.16, y + 0.16, ramp_z(y) - 0.05, H + 0.12, TIMBER_D, top=SNOW[2], skip=("-z", "+x" if s > 0 else "-x"))
        # the wall's end post at the ramp's mouth
        cbox(mb, xw - 0.25, xw + 0.25, YS - 0.3, YS + 0.2, 0.0, H + 0.5, TIMBER_D, top=SNOW[3], bevel=0.05)
    return mb.build("DECO_ParkSki_retaining", parent=root)

def build_colliders(root):
    edge, inner = MB(), MB()
    T = 0.8
    # the lot's edge, the entrance included: plain walls behind the banks' cut faces
    for x0, x1, y0, y1, z0 in ((-XL - T, XL + T, Y0 - T, Y0, -0.5), (-XL - T, -XL, Y0, YS + T, -0.5), (XL, XL + T, Y0, YS + T, -0.5),
                               (-XL, -XU, YS + 0.03, YS + T, -0.5), (XU, XL, YS + 0.03, YS + T, -0.5),
                               (-XU - T, -XU, YS + T, Y1 + T, H - 0.5), (XU, XU + T, YS + T, Y1 + T, H - 0.5), (-XU, XU, Y1, Y1 + T, H - 0.5)):
        box(edge, x0, x1, y0, y1, z0, z0 + 0.5 + WALL_H, DARK)
    # the step with its ridge, the ramp's cut, and what stands in the lot
    for s in (-1, 1):
        a, b = sorted((s * (RW + 0.03), s * (XU - 0.03)))
        box(inner, a, b, YS + 0.03, YS + BERM, -0.5, H + 1.7, DARK)
        a, b = sorted((s * (RW + 0.03), s * (RW + BERM)))
        box(inner, a, b, YS + BERM - 0.03, RAMP_END, -0.5, H + 1.7, DARK)
    box(inner, LODGE[0], LODGE[1], LODGE[2] + 0.03, LODGE[3], H - 0.3, H + 6.0, DARK)
    box(inner, PORCH[0], PORCH[1], PORCH[2], PORCH[3] + 0.5, H - 0.3, H + 5.9, DARK)
    for x, y, rx, ry, lvl in HEAPS:
        z = H if lvl else 0.0
        prism(inner, [(x + rx * 0.82 * math.cos(a), y + ry * 0.82 * math.sin(a)) for a in [2 * math.pi * i / 8 for i in range(8)]], z - 0.3, z + 2.0, DARK, top=DARK, bottom=DARK)
    for x, y, lvl in MASTS:
        z = H if lvl else 0.0
        box(inner, x - 0.22, x + 0.22, y - 0.22, y + 0.22, z - 0.2, z + 5.0, DARK)
    for x, cz, foot in TOWERS[:3]:
        box(inner, x - 0.75, x + 0.75, lift_y(x) - 0.75, lift_y(x) + 0.75, foot - 0.4, foot + 5.0, DARK)
    for x, y, lvl, h in LOT_PINES:
        z = H if lvl else 0.0
        box(inner, x - 0.3, x + 0.3, y - 0.3, y + 0.3, z - 0.2, z + 3.0, DARK)
    # the boom across the closed entrance is behind the edge wall; nothing more to add
    return edge.build("COL_ParkSki_edge", parent=root), inner.build("COL_ParkSki_inner", parent=root)

# ---------------------------------------------------------------- islands, heaps, masts, racks

def mound(mb, cx, cy, rx, ry, z, h, n=9, seed=0.0):
    rim = [(cx + rx * (0.88 + 0.2 * vnoise(i * 0.9 + seed, 3.3)) * math.cos(2 * math.pi * i / n), cy + ry * (0.88 + 0.2 * vnoise(i * 0.9 + seed, 3.3)) * math.sin(2 * math.pi * i / n)) for i in range(n)]
    mid = [(cx + (x - cx) * 0.55, cy + (y - cy) * 0.55, z + h * (0.72 + 0.3 * vnoise(i * 1.3 + seed, 8.1))) for i, (x, y) in enumerate(rim)]
    top = (cx + rx * 0.08, cy - ry * 0.06, z + h)
    for i in range(n):
        j = (i + 1) % n
        mb.face([(rim[i][0], rim[i][1], z), (rim[j][0], rim[j][1], z), mid[j], mid[i]], RND.choice(SNOW_SH + SNOW), away=(cx, cy, z - 20))
        mb.face([mid[i], mid[j], top], RND.choice(SNOW), away=(cx, cy, z - 20))

def ski_rack(mb, cx, cy, z, along_x=True, n=7):
    # a timber rail on two posts with skis and boards leaning on it, no two the same
    cols = [RED, BLUE, YELLOW, "2E9E45", ORANGE, "E6E6EA", "7A3CFF", "22E6FF"]
    hl = n * 0.17 + 0.2
    def P(u, v): return (cx + u, cy + v) if along_x else (cx + v, cy + u)
    for u in (-hl, hl):
        x, y = P(u, 0.0)
        box(mb, x - 0.06, x + 0.06, y - 0.06, y + 0.06, z, z + 1.25, TIMBER_D, top=SNOW[0], skip=("-z",))
    a, b = P(-hl - 0.15, 0.0), P(hl + 0.15, 0.0)
    beam(mb, (a[0], a[1], z + 1.12), (b[0], b[1], z + 1.12), 0.09, LOG_A)
    for i in range(n):
        u = -hl + 0.3 + i * 0.34
        w, t, h = (0.13, 0.03, 1.75) if i % 3 else (0.3, 0.035, 1.5)
        f0, f1 = P(u, -0.42), P(u, -0.06)
        ex, ey = (w / 2, t / 2) if along_x else (t / 2, w / 2)
        base = [(f0[0] - ex, f0[1] - ey), (f0[0] + ex, f0[1] - ey), (f0[0] + ex, f0[1] + ey), (f0[0] - ex, f0[1] + ey)]
        head = [(f1[0] - ex, f1[1] - ey), (f1[0] + ex, f1[1] - ey), (f1[0] + ex, f1[1] + ey), (f1[0] - ex, f1[1] + ey)]
        col = cols[(i * 3 + int(abs(cx))) % len(cols)]
        mid = ((f0[0] + f1[0]) / 2, (f0[1] + f1[1]) / 2, z + h / 2)
        for k in range(4):
            j = (k + 1) % 4
            mb.face([(base[k][0], base[k][1], z + 0.02), (base[j][0], base[j][1], z + 0.02), (head[j][0], head[j][1], z + h), (head[k][0], head[k][1], z + h)], col, away=mid)
        mb.face([(p[0], p[1], z + h) for p in head], col, hint=UP)

def mast(mb, glow, snow, x, y, z, h=6.2, arms=((1, 0), (-1, 0))):
    # a timber post on a stone foot, steel arms with lanterns, snow on the lanterns
    cbox(mb, x - 0.3, x + 0.3, y - 0.3, y + 0.3, z, z + 0.55, STONE_A, top=STONE_B, bevel=0.06)
    cbox(mb, x - 0.13, x + 0.13, y - 0.13, y + 0.13, z + 0.55, z + h, LOG_B, bevel=0.03)
    for dx, dy in arms:
        beam(mb, (x + dx * 0.1, y + dy * 0.1, z + h - 0.5), (x + dx * 1.25, y + dy * 1.25, z + h - 0.2), 0.07, STEEL_DK, caps=False)
        cx, cy = x + dx * 1.3, y + dy * 1.3
        box(mb, cx - 0.2, cx + 0.2, cy - 0.2, cy + 0.2, z + h - 0.25, z + h - 0.17, DARK, skip=("-z",))
        box(glow, cx - 0.14, cx + 0.14, cy - 0.14, cy + 0.14, z + h - 0.62, z + h - 0.25, WARM, skip=("+z",))
        box(mb, cx - 0.17, cx + 0.17, cy - 0.17, cy + 0.17, z + h - 0.68, z + h - 0.62, DARK, skip=("+z",))
        taper(snow, cx, cy, 0.24, 0.07, z + h - 0.17, z + h + 0.02, 4, SNOW[1], top=SNOW[0])
    taper(snow, x, y, 0.19, 0.05, z + h, z + h + 0.16, 4, SNOW[2], top=SNOW[0])

def pine(mb, snow, x, y, z, h, r, n=6, tiers=3, cols=PINE, trunk=True):
    if trunk:
        taper(mb, x, y, r * 0.11, r * 0.07, z, z + h * 0.3, 5, TRUNK)
    for t in range(tiers):
        zb = z + h * (0.2 + 0.24 * t)
        zt = z + h * (0.58 + 0.21 * t) if t < tiers - 1 else z + h
        rr = r * (1.0 - 0.27 * t)
        ring = circle(n, rr, x, y, t * 0.5)
        for i in range(n):
            j = (i + 1) % n
            mb.face([(ring[i][0], ring[i][1], zb), (ring[j][0], ring[j][1], zb), (x, y, zt)], cols[(i + t) % len(cols)], away=(x, y, zb - 5))
        if snow is not None:
            # snow lying on the boughs: a cap over the upper part of each tier, a little proud
            k = 0.58
            cap = circle(n, rr * k + 0.05, x, y, t * 0.5)
            zc = zb + (zt - zb) * (1 - k) + 0.06
            for i in range(n):
                j = (i + 1) % n
                snow.face([(cap[i][0], cap[i][1], zc), (cap[j][0], cap[j][1], zc), (x, y, zt + 0.12)], SNOW[(i + t) % len(SNOW)], away=(x, y, zc - 5))

def build_islands(root):
    mb, snow, racks, glow = MB(), MB(), MB(), MB()
    for k, (x0, x1, y0, y1, lvl) in enumerate(ISLES):
        z = H if lvl else 0.0
        h, l = 0.16, 0.28
        o = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
        i = [(x0 + l, y0 + l), (x1 - l, y0 + l), (x1 - l, y1 - l), (x0 + l, y1 - l)]
        for a in range(4):
            b = (a + 1) % 4
            mb.face([(o[a][0], o[a][1], z), (o[b][0], o[b][1], z), (i[b][0], i[b][1], z + h), (i[a][0], i[a][1], z + h)], STONE_C, hint=UP)
        mb.face([(p[0], p[1], z + h) for p in i], SNOW_SH[k % 3], hint=UP)
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        w, d = (x1 - x0) / 2 - l, (y1 - y0) / 2 - l
        if d > w * 2:
            for my in (cy - d * 0.52, cy + d * 0.52):
                mound(snow, cx, my, w * 0.95, d * 0.4, z + h, 0.55, seed=k * 2.1 + my)
        else:
            mound(snow, cx - w * 0.45, cy, w * 0.5, d * 0.9, z + h, 0.7, seed=k * 3.7)
    for x, y, rx, ry, lvl in HEAPS:
        z = H if lvl else 0.0
        mound(snow, x, y, rx, ry, z + 0.01, 2.3 if rx > 4 else 1.9, n=11, seed=x * 0.31)
    for k, (x, y, lvl) in enumerate(MASTS):
        z = (H if lvl else 0.0) + (0.14 if abs(y - 35.6) < 0.1 else 0.16 if (x, y) != (50.0, -14.0) else 0.16)
        arms = ((0, -1),) if abs(y - 35.6) < 0.1 else ((0, 1), (0, -1)) if abs(abs(x) - 10.4) < 0.1 or abs(abs(x) - 56.8) < 0.1 else ((1, 0), (-1, 0))
        mast(mb, glow, snow, x, y, z, arms=arms)
    ski_rack(racks, 51.0, -15.2, 0.16, along_x=True, n=6)
    ski_rack(racks, -15.0, 35.3, H + 0.14, along_x=True, n=8)
    ski_rack(racks, 15.0, 35.3, H + 0.14, along_x=True, n=8)
    obs = [mb.build("ROAD_ParkSki_kerbs", parent=root), smooth(snow.build("DECO_ParkSki_snow_heaps", parent=root), 60.0),
           racks.build("DECO_ParkSki_racks", parent=root), glow.build("DECO_ParkSki_glow_lanterns", parent=root)]
    # the lot's own pines: trunks stay, crowns sway in Unity
    trunks, n = MB(), 0
    for x, y, lvl, h in LOT_PINES:
        z = (H if lvl else 0.0) + 0.16
        taper(trunks, x, y, 0.24, 0.15, z, z + h * 0.32, 6, TRUNK)
        n += 1
        c, s = MB(), MB()
        pine(c, s, 0.0, 0.0, 0.0, h, h * 0.33, n=7, trunk=False)
        crown = c.build("DECO_ParkSki_crown_%d" % n, loc=(x, y, z), parent=root)
        smooth(s.build("DECO_ParkSki_snow_crown_%d" % n, parent=crown), 70.0)
    obs.append(trunks.build("DECO_ParkSki_trunks", parent=root))
    return obs

def snow_patch(mb, cx, cy, z, rx, ry, seed):
    n = 7
    rim = [(cx + rx * (0.75 + 0.35 * vnoise(i * 1.1 + seed, 5.5)) * math.cos(2 * math.pi * i / n), cy + ry * (0.75 + 0.35 * vnoise(i * 1.1 + seed, 5.5)) * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        mb.face([(rim[i][0], rim[i][1], z + 0.012), (rim[j][0], rim[j][1], z + 0.012), (cx, cy, z + 0.09)], RND.choice(SNOW + SNOW_SH), hint=UP)

def build_snow_patches(root):
    # what the plough left: thin drifts at the banks' feet, at the rows' ends and along the double row's spine
    mb = MB()
    r = random.Random(915)
    spots = []
    for x in range(-64, 65, 9):
        spots.append((x + r.uniform(-2, 2), Y0 + 0.9, 0, 1.6, 0.7))
        if abs(x) > 62 or 48 < abs(x) < 51: spots.append((x, YS - 0.9, 0, 1.4, 0.7))
        if abs(x) < 56: spots.append((x + r.uniform(-2, 2), Y1 - 0.8, 1, 1.5, 0.6))
    for y in range(-46, 0, 8):
        for s in (-1, 1): spots.append((s * (XL - 0.9), y + r.uniform(-2, 2), 0, 0.7, 1.7))
    for y in range(8, 50, 9):
        for s in (-1, 1): spots.append((s * (XU - 0.9), y + r.uniform(-2, 2), 1, 0.7, 1.6))
    for s in (-1, 1):
        for x in (18.0, 31.0, 44.0): spots.append((s * x, -30.0, 0, 1.3, 0.45))
        spots.append((s * 58.6, -24.0, 0, 1.2, 1.0)); spots.append((s * 8.6, -36.6, 0, 0.9, 0.9))
        spots.append((s * 49.5, 8.2, 1, 1.3, 1.0))
    kept = 0
    for x, y, lvl, rx, ry in spots:
        if any(l == lvl and in_convex((x, y), poly, -max(rx, ry) - 0.4) for poly, l in ICE_POLYS): continue
        if lvl == 1 and abs(x) < RW + BERM + rx + 0.3 and y < RAMP_END + ry: continue
        snow_patch(mb, x, y, H if lvl else 0.0, rx, ry, x * 0.7 + y * 0.3)
        kept += 1
    return smooth(mb.build("DECO_ParkSki_snow_patches", parent=root), 80.0), kept

# ---------------------------------------------------------------- the lodge

def build_lodge(root):
    mb, glow, snow = MB(), MB(), MB()
    Z = H
    bx0, bx1, by0, by1 = -20.0, 20.0, 39.5, 50.0
    ym, SL, WT = 44.75, 0.625, 4.4
    zr = Z + WT + (ym - by0) * SL
    def roof_z(y): return zr - abs(y - ym) * SL
    ye_f, ye_b, xg = 36.9, 51.4, 21.4

    # the paved walk in front (a kerb's ramp up to it) and the timber deck under the eave
    wx0, wx1, wy0, wy1 = WALK
    walk = MB()
    walk.face([(wx0, wy0 - 0.3, Z), (wx1, wy0 - 0.3, Z), (wx1, wy0, Z + 0.14), (wx0, wy0, Z + 0.14)], STONE_C, hint=UP)
    walk.face([(wx0, wy0, Z + 0.14), (wx1, wy0, Z + 0.14), (wx1, wy1, Z + 0.14), (wx0, wy1, Z + 0.14)], STONE_B, hint=UP)
    for x, s in ((wx0, -1), (wx1, 1)):
        walk.face([(x, wy0 - 0.3, Z), (x, wy0, Z + 0.14), (x, wy1 + 4.0, Z + 0.14), (x, wy1 + 4.0, Z)], STONE_A, hint=(s, 0, 0))
    for a, b in ((wx0, LODGE[0]), (LODGE[1], wx1)):
        walk.face([(a, wy1, Z + 0.14), (b, wy1, Z + 0.14), (b, wy1 + 4.0, Z + 0.14), (a, wy1 + 4.0, Z + 0.14)], SNOW_SH[0], hint=UP)
        walk.face([(a, wy1 + 4.0, Z), (b, wy1 + 4.0, Z), (b, wy1 + 4.0, Z + 0.14), (a, wy1 + 4.0, Z + 0.14)], STONE_A, hint=(0, 1, 0))
    walk_ob = walk.build("ROAD_ParkSki_walk", parent=root)
    for a, b in ((-20.3, -5.5), (5.5, 20.3)):
        box(mb, a, b, 36.9, by0 - 0.15, Z + 0.14, Z + 0.32, TIMBER_L, top=PLANK, skip=("-z", "+y", "+x" if a < 0 else "-x"))

    # stone plinth, log walls in courses, corner and bay posts
    box(mb, bx0 - 0.15, bx1 + 0.15, by0 - 0.15, by1 + 0.15, Z, Z + 0.9, STONE_A, top=STONE_B, skip=("-z",))
    for k in range(7):
        z0, z1 = Z + 0.9 + k * 0.5, Z + 0.9 + (k + 1) * 0.5
        box(mb, bx0, bx1, by0, by1, z0, z1, (LOG_A, LOG_B)[k % 2], skip=("+z", "-z"))
    for x in (bx0, -5.5, 5.5, bx1):
        for y in (by0, by1):
            if abs(x) < 6 and y == by0: continue
            cbox(mb, x - 0.24, x + 0.24, y - 0.24, y + 0.24, Z + 0.9, Z + WT, TIMBER_D, bevel=0.05)
    # gable ends in upright boards, a lit window in each
    for x, s in ((bx0, -1), (bx1, 1)):
        mb.face([(x, by0, Z + WT), (x, by1, Z + WT), (x, ym, zr)], "9A5A3C", hint=(s, 0, 0))
        fx = x + s * 0.04
        glow.face([(fx, ym - 1.0, Z + 5.0), (fx, ym + 1.0, Z + 5.0), (fx, ym + 1.0, Z + 6.4), (fx, ym - 1.0, Z + 6.4)], WARM, hint=(s, 0, 0))
        fx = x + s * 0.07
        for ya, yb, za, zb in ((ym - 1.14, ym + 1.14, Z + 4.86, Z + 5.0), (ym - 1.14, ym + 1.14, Z + 6.4, Z + 6.54), (ym - 1.14, ym - 1.0, Z + 5.0, Z + 6.4),
                               (ym + 1.0, ym + 1.14, Z + 5.0, Z + 6.4), (ym - 0.05, ym + 0.05, Z + 5.0, Z + 6.4)):
            mb.face([(fx, ya, za), (fx, yb, za), (fx, yb, zb), (fx, ya, zb)], TIMBER_D, hint=(s, 0, 0))
        # side windows on the ground floor
        for yc in (42.0, 47.4):
            fx = x + s * 0.04
            glow.face([(fx, yc - 1.1, Z + 1.6), (fx, yc + 1.1, Z + 1.6), (fx, yc + 1.1, Z + 3.2), (fx, yc - 1.1, Z + 3.2)], WARM2, hint=(s, 0, 0))
            fx = x + s * 0.07
            for ya, yb, za, zb in ((yc - 1.24, yc + 1.24, Z + 1.46, Z + 1.6), (yc - 1.24, yc + 1.24, Z + 3.2, Z + 3.34), (yc - 1.24, yc - 1.1, Z + 1.6, Z + 3.2),
                                   (yc + 1.1, yc + 1.24, Z + 1.6, Z + 3.2), (yc - 0.05, yc + 0.05, Z + 1.6, Z + 3.2)):
                mb.face([(fx, ya, za), (fx, yb, za), (fx, yb, zb), (fx, ya, zb)], TIMBER_D, hint=(s, 0, 0))

    # front windows under the eave: warm panes, frames, a cross, red shutters, a sill
    for xc in (-17.25, -12.75, -8.25, 8.25, 12.75, 17.25):
        w, z0, z1 = 1.35, Z + 1.5, Z + 3.3
        fy = by0 - 0.04
        glow.face([(xc - w, fy, z0), (xc + w, fy, z0), (xc + w, fy, z1), (xc - w, fy, z1)], WARM, hint=(0, -1, 0))
        fy = by0 - 0.07
        for xa, xb, za, zb in ((xc - w - 0.14, xc + w + 0.14, z0 - 0.14, z0), (xc - w - 0.14, xc + w + 0.14, z1, z1 + 0.14), (xc - w - 0.14, xc - w, z0, z1),
                               (xc + w, xc + w + 0.14, z0, z1), (xc - 0.05, xc + 0.05, z0, z1), (xc - w, xc - 0.05, (z0 + z1) / 2 + 0.25, (z0 + z1) / 2 + 0.33),
                               (xc + 0.05, xc + w, (z0 + z1) / 2 + 0.25, (z0 + z1) / 2 + 0.33)):
            mb.face([(xa, fy, za), (xb, fy, za), (xb, fy, zb), (xa, fy, zb)], TIMBER_D, hint=(0, -1, 0))
        for sx in (-1, 1):
            xa, xb = sorted((xc + sx * (w + 0.2), xc + sx * (w + 0.78)))
            mb.face([(xa, by0 - 0.05, z0 - 0.05), (xb, by0 - 0.05, z0 - 0.05), (xb, by0 - 0.05, z1 + 0.05), (xa, by0 - 0.05, z1 + 0.05)], "A82A22", hint=(0, -1, 0))
        box(mb, xc - w - 0.2, xc + w + 0.2, by0 - 0.24, by0, z0 - 0.26, z0 - 0.14, TIMBER_L, top=SNOW[1], skip=("+y",))

    # the roof: boards seen from below, fascias and bargeboards, a ridge beam, rafter tails; snow lies on top
    mb.face([(-xg, ye_f, roof_z(ye_f)), (xg, ye_f, roof_z(ye_f)), (xg, ym, zr), (-xg, ym, zr)], TIMBER_D, hint=(0, -SL, -1))
    mb.face([(-xg, ye_b, roof_z(ye_b)), (xg, ye_b, roof_z(ye_b)), (xg, ym, zr), (-xg, ym, zr)], TIMBER_D, hint=(0, SL, -1))
    for ye, s in ((ye_f, -1), (ye_b, 1)):
        z = roof_z(ye)
        mb.face([(-xg, ye, z - 0.3), (xg, ye, z - 0.3), (xg, ye, z + 0.04), (-xg, ye, z + 0.04)], LOG_B, hint=(0, s, 0))
    for x in (-xg, xg):
        for ye in (ye_f, ye_b):
            beam(mb, (x, ye, roof_z(ye) - 0.13), (x, ym, zr - 0.13), 0.3 if ye == ye_f else 0.29, LOG_A)
    beam(mb, (-xg - 0.25, ym, zr - 0.3), (xg + 0.25, ym, zr - 0.3), 0.34, TIMBER_D)
    x = -19.0
    while x <= 19.01:
        if abs(x) > 6.2:
            beam(mb, (x, by0 + 0.1, roof_z(by0 + 0.1) - 0.14), (x, ye_f + 0.05, roof_z(ye_f + 0.05) - 0.14), 0.17, LOG_B)
        x += 2.375
    # snow on the roof: a thick uneven blanket, its lip hanging a little over the eaves
    for ya, yb in ((ye_f - 0.22, ym), (ym, ye_b + 0.22)):
        xs = [-xg - 0.2, -11.0, 0.0, 11.0, xg + 0.2]
        ys = [ya, (ya + yb) / 2, yb]
        def top(x, y):
            t = 0.42 + 0.16 * vnoise(x * 0.21 + 4.0, y * 0.4)
            if y in (ye_f - 0.22, ye_b + 0.22): t -= 0.12
            return (x, y, roof_z(min(max(y, ye_f), ye_b)) + t)
        for i in range(len(xs) - 1):
            for j in range(len(ys) - 1):
                snow.face([top(xs[i], ys[j]), top(xs[i + 1], ys[j]), top(xs[i + 1], ys[j + 1]), top(xs[i], ys[j + 1])], RND.choice(SNOW), hint=UP)
        ye = ya if ya < ym else yb
        s = -1 if ya < ym else 1
        for i in range(len(xs) - 1):
            a, b = top(xs[i], ye), top(xs[i + 1], ye)
            snow.face([a, b, (b[0], ye - s * 0.1, roof_z(ye - s * 0.22) + 0.04), (a[0], ye - s * 0.1, roof_z(ye - s * 0.22) + 0.04)], SNOW_SH[i % 3], hint=(0, s, 0))
        for x, sx in ((xs[0], -1), (xs[-1], 1)):
            for j in range(len(ys) - 1):
                a, b = top(x, ys[j]), top(x, ys[j + 1])
                ca, cb = min(max(ys[j], ye_f), ye_b), min(max(ys[j + 1], ye_f), ye_b)
                snow.face([a, b, (x - sx * 0.1, ys[j + 1], roof_z(cb) + 0.04), (x - sx * 0.1, ys[j], roof_z(ca) + 0.04)], SNOW_SH[j % 3], hint=(sx, 0, 0))

    # porch posts on the deck carrying the eave beam, rails between them
    posts = [-19.6, -15.0, -10.4, -6.0, 6.0, 10.4, 15.0, 19.6]
    py = 37.25
    for x in posts:
        cbox(mb, x - 0.16, x + 0.16, py - 0.16, py + 0.16, Z + 0.3, roof_z(py) - 0.3, LOG_A, bevel=0.035)
    for a, b in ((-20.0, -5.8), (5.8, 20.0)):
        box(mb, a, b, py - 0.13, py + 0.13, roof_z(py) - 0.34, roof_z(py) - 0.1, TIMBER_D, skip=())
    for a, b in zip(posts, posts[1:]):
        if a < 0 < b: continue
        for z in (Z + 0.62, Z + 1.3):
            beam(mb, (a + 0.16, py, z), (b - 0.16, py, z), 0.09, LOG_B, caps=False)
        m = (a + b) / 2
        beam(mb, (m, py, Z + 0.62), (m, py, Z + 1.3), 0.07, LOG_B, caps=False)

    # the entrance: a glazed gable standing forward of the eave
    gx, gy, zc, SLc = 5.5, 36.2, Z + 7.3, (7.3 - 4.4) / 5.5
    def gable_z(x): return zc - abs(x) * SLc
    for s in (-1, 1):
        x = s * gx
        mb.face([(x, gy, Z), (x, by0, Z), (x, by0, Z + WT), (x, gy, Z + WT)], LOG_A, hint=(s, 0, 0))
        cbox(mb, x - 0.22, x + 0.22, gy - 0.22, gy + 0.22, Z, Z + WT + 0.1, TIMBER_D, bevel=0.05)
        cbox(mb, s * 1.8 - 0.16, s * 1.8 + 0.16, gy - 0.2, gy + 0.05, Z, gable_z(1.8) - 0.3, TIMBER_D, bevel=0.04)
        # its roof runs back into the main roof
        xo = s * (gx + 0.8)
        mb.face([(0, gy - 0.6, zc), (xo, gy - 0.6, gable_z(gx + 0.8)), (xo, ym, gable_z(gx + 0.8)), (0, ym, zc)], TIMBER_D, hint=(s * SLc, 0, -1))
        beam(mb, (0, gy - 0.6, zc - 0.14), (xo, gy - 0.6, gable_z(gx + 0.8) - 0.14), 0.3 if s < 0 else 0.29, LOG_A)
        def gtop(x, y, edge=False):
            return (x, y, gable_z(x) + (0.3 if edge else 0.44) + 0.1 * vnoise(x * 0.5 + 2.0, y * 0.6))
        xa, xb = (0.0, xo + s * 0.18)
        ysn = [gy - 0.8, 38.0, 41.5]
        for j in range(2):
            snow.face([gtop(xa, ysn[j], j == 0), gtop(xb, ysn[j], True), gtop(xb, ysn[j + 1], True), gtop(xa, ysn[j + 1])], RND.choice(SNOW), hint=UP)
            a, b = gtop(xb, ysn[j], True), gtop(xb, ysn[j + 1], True)
            snow.face([a, b, (xb - s * 0.1, ysn[j + 1], gable_z(xb) + 0.04), (xb - s * 0.1, ysn[j], gable_z(xb) + 0.04)], SNOW_SH[j], hint=(s, 0, 0))
        a, b = gtop(xa, ysn[0], True), gtop(xb, ysn[0], True)
        snow.face([a, b, (xb, ysn[0] + 0.1, gable_z(xb) + 0.04), (xa, ysn[0] + 0.1, gable_z(xa) + 0.04)], SNOW_SH[2], hint=(0, -1, 0))
        # glazing: tall side lights, lights over the door
        fy = gy - 0.03
        xa, xb = sorted((s * 2.0, s * 5.2))
        glow.face([(xa, fy, Z + 1.1), (xb, fy, Z + 1.1), (xb, fy, gable_z(xb) - 0.5), (xa, fy, gable_z(xa) - 0.5)] if s > 0 else
                  [(xa, fy, Z + 1.1), (xb, fy, Z + 1.1), (xb, fy, gable_z(xb) - 0.5), (xa, fy, gable_z(xa) - 0.5)], WARM, hint=(0, -1, 0))
        xa, xb = sorted((s * 0.06, s * 1.6))
        glow.face([(xa, fy, Z + 2.85), (xb, fy, Z + 2.85), (xb, fy, Z + 4.7), (xa, fy, Z + 4.7)], WARM2, hint=(0, -1, 0))
        # a door leaf with its own small light
        xa, xb = sorted((s * 0.04, s * 1.3))
        mb.face([(xa, fy, Z + 0.14), (xb, fy, Z + 0.14), (xb, fy, Z + 2.6), (xa, fy, Z + 2.6)], "5E3419", hint=(0, -1, 0))
        xa, xb = sorted((s * 0.3, s * 1.05))
        glow.face([(xa, fy - 0.02, Z + 1.5), (xb, fy - 0.02, Z + 1.5), (xb, fy - 0.02, Z + 2.3), (xa, fy - 0.02, Z + 2.3)], WARM, hint=(0, -1, 0))
    mb.face([(-gx, gy, Z), (gx, gy, Z), (gx, gy, Z + WT), (0, gy, zc), (-gx, gy, Z + WT)], LOG_B, hint=(0, -1, 0))
    box(mb, -gx, gx, gy - 0.18, gy, Z + 2.62, Z + 2.84, TIMBER_D, skip=("+y",))
    box(mb, -1.9, 1.9, gy - 0.16, gy, Z + 4.72, Z + 4.9, TIMBER_D, skip=("+y",))
    # the house sign in the gable's peak: a red shield with white peaks, no words
    fy = gy - 0.05
    mb.face([(-1.25, fy, Z + 5.15), (1.25, fy, Z + 5.15), (1.25, fy, Z + 6.0), (0, fy, Z + 6.55), (-1.25, fy, Z + 6.0)], "D62828", hint=(0, -1, 0))
    fy -= 0.02
    mb.face([(-1.0, fy, Z + 5.3), (-0.2, fy, Z + 5.3), (-0.6, fy, Z + 5.95)], WHITE, hint=(0, -1, 0))
    mb.face([(-0.2, fy, Z + 5.3), (1.0, fy, Z + 5.3), (0.4, fy, Z + 6.3)], WHITE, hint=(0, -1, 0))
    # door canopy step
    box(mb, -2.2, 2.2, gy - 0.9, gy, Z + 0.14, Z + 0.24, STONE_A, top=STONE_C, skip=("-z", "+y"))

    # stone chimneys with capstones, snow on them; firewood under a lean-to by the west wall
    k = 1
    for cx in (-12.0, 12.0):
        cy = 47.0
        cbox(mb, cx - 0.7, cx + 0.7, cy - 0.7, cy + 0.7, roof_z(cy) - 0.4, Z + 9.36, STONE_B, bevel=0.06)
        box(mb, cx - 0.9, cx + 0.9, cy - 0.9, cy + 0.9, Z + 9.3, Z + 9.5, STONE_A, top=DARK)
        taper(snow, cx, cy, 1.0, 0.45, Z + 9.5, Z + 9.72, 4, SNOW[2], top=SNOW[0])
        mk("MK_SMOKE_%d" % k, (cx, cy, Z + 9.8), parent=root)
        k += 1
    box(mb, bx0 - 1.5, bx0 - 0.02, 41.0, 46.0, Z, Z + 1.45, "6B4A2E", top=SNOW[3], skip=("-z", "+x"))
    for i in range(8):
        for j in range(3):
            y, z = 41.3 + i * 0.6, Z + 0.3 + j * 0.42
            mb.face([(bx0 - 1.52, y - 0.17, z - 0.15), (bx0 - 1.52, y + 0.17, z - 0.15), (bx0 - 1.52, y + 0.17, z + 0.15), (bx0 - 1.52, y - 0.17, z + 0.15)],
                    (PLANK, TIMBER_L, "9A5A3C")[(i + j) % 3], hint=(-1, 0, 0))
    for i, x in enumerate((-12.75, 0.0, 12.75)):
        mk("MK_LAMP_%d" % (i + 1), (x, 37.6 if x else 35.6, Z + 2.5), parent=root)
    return (walk_ob, mb.build("DECO_ParkSki_lodge", parent=root), glow.build("DECO_ParkSki_glow_windows", parent=root),
            smooth(snow.build("DECO_ParkSki_snow_roof", parent=root), 45.0))

# ---------------------------------------------------------------- the chairlift

def build_lift(root):
    mb, snow = MB(), MB()
    pts = lift_points()
    ang = LIFT_ANG
    ca, sa = math.cos(ang), math.sin(ang)
    def W(lx, ly, o=LIFT_A): return (o[0] + ca * lx - sa * ly, o[1] + sa * lx + ca * ly)
    # the valley station: concrete foot, a timber deck house on steel legs, the bullwheel under its roof
    gz = terrain_h(LIFT_A[0], LIFT_A[1])
    c = W(-3.0, 0.0)
    obox(mb, c[0], c[1], ang, 7.5, 4.6, gz - 1.0, gz + 0.5, STONE_A, top=STONE_C, skip=("-z",))
    for lx in (-9.0, 2.5):
        for ly in (-3.6, 3.6):
            p = W(lx, ly)
            obox(mb, p[0], p[1], ang, 0.25, 0.25, gz + 0.5, 10.4, STEEL_DK, skip=("-z", "+z"))
    c = W(-3.3, 0.0)
    obox(mb, c[0], c[1], ang, 6.6, 4.2, 10.4, 10.7, LOG_B, top=TIMBER_D)
    obox(snow, c[0], c[1], ang, 6.8, 4.4, 10.7, 11.15, SNOW[0], top=SNOW[1], skip=("-z",))
    c = W(-7.6, 0.0)
    obox(mb, c[0], c[1], ang, 2.2, 4.0, 6.6, 10.4, LOG_A, skip=("+z",))
    f = W(-5.38, 0.0)
    c = W(1.0, 0.0)
    wheel = [(c[0] + 2.4 * math.cos(2 * math.pi * i / 12), c[1] + 2.4 * math.sin(2 * math.pi * i / 12)) for i in range(12)]
    prism(mb, wheel, 8.86, 9.1, "D62828", top=STEEL_DK, bottom=STEEL_DK)
    obox(mb, c[0], c[1], ang, 0.22, 0.22, 9.1, 10.4, STEEL_DK, skip=("-z", "+z"))
    # the operator's hut beside it
    c = W(-2.0, -7.6)
    obox(mb, c[0], c[1], ang, 2.2, 1.8, gz - 0.5, gz + 3.0, LOG_A, top=TIMBER_D, skip=("-z",))
    obox(snow, c[0], c[1], ang, 2.5, 2.1, gz + 3.0, gz + 3.4, SNOW[2], top=SNOW[0], skip=("-z",))
    glow = MB()
    g = W(0.22, -7.6)
    side = (-sa, ca)
    glow.face([(g[0] + side[0] * a, g[1] + side[1] * a, z) for a, z in ((-1.0, gz + 1.4), (1.0, gz + 1.4), (1.0, gz + 2.4), (-1.0, gz + 2.4))], WARM, hint=(ca, sa, 0))

    # towers: a tapered tube on a footing, a crossarm with a sheave train each side
    for i, (x, cz, foot) in enumerate(TOWERS):
        y = lift_y(x)
        cz = pts[i + 1][2]
        if foot is None: foot = terrain_h(x, y) - 1.0
        if i < 4: cbox(mb, x - 0.7, x + 0.7, y - 0.7, y + 0.7, foot, foot + 0.45, STONE_B, top=STONE_C, bevel=0.07)
        n = 8 if i < 4 else 5
        taper(mb, x, y, 0.42, 0.26, foot + (0.45 if i < 4 else 0.0), cz + 0.5, n, (STEEL_LT, "B6BDC4")[i % 2], top=STEEL_DK)
        if i < 4:
            taper(mb, x, y, 0.47, 0.45, foot + 0.45, foot + 2.2, n, YELLOW)
        obox(mb, x, y, ang + math.pi / 2, LIFT_HALF + 0.5, 0.16, cz + 0.22, cz + 0.52, STEEL_DK)
        obox(snow, x, y, ang + math.pi / 2, LIFT_HALF + 0.45, 0.2, cz + 0.52, cz + 0.66, SNOW[i % 4], top=SNOW[0], skip=("-z",))
        for s in (-1, 1):
            p = (x + LIFT_SIDE[0] * s * LIFT_HALF, y + LIFT_SIDE[1] * s * LIFT_HALF)
            obox(mb, p[0], p[1], ang, 1.3, 0.09, cz + 0.02, cz + 0.2, "D62828")
            if i < 4:
                for k in (-1, 1):
                    q = (p[0] + ca * k * 0.8, p[1] + sa * k * 0.8)
                    obox(mb, q[0], q[1], ang, 0.24, 0.05, cz - 0.2, cz + 0.06, DARK, skip=("+z",))
    # the top station: a hut on the slope
    tx, ty, tz = pts[-1]
    obox(mb, tx + ca * 4, ty + sa * 4, ang, 6.0, 5.0, tz - 9.0, tz + 1.6, LOG_A, top=TIMBER_D, skip=("-z",))
    obox(snow, tx + ca * 4, ty + sa * 4, ang, 6.5, 5.5, tz + 1.6, tz + 2.3, SNOW[0], top=SNOW[1], skip=("-z",))
    # cables, and the loop the chairs ride: up the right-hand one, down the other
    cab = MB()
    loop = []
    for s in (1, -1):
        line = [(p[0] + LIFT_SIDE[0] * s * LIFT_HALF, p[1] + LIFT_SIDE[1] * s * LIFT_HALF, p[2]) for p in pts]
        for k, (a, b) in enumerate(zip(line, line[1:])):
            beam(cab, a, b, (0.07 if a[0] < 70 else 0.16) - 0.006 * (k % 2), DARK, caps=False)
        loop += line if s > 0 else line[::-1]
    for i, p in enumerate(loop):
        mk("MK_LIFT_%02d" % (i + 1), p, parent=root)
    return (mb.build("DECO_ParkSki_lift", parent=root), smooth(snow.build("DECO_ParkSki_snow_lift", parent=root), 30.0),
            cab.build("DECO_ParkSki_cables", parent=root), glow.build("DECO_ParkSki_glow_hut", parent=root), len(loop))

# ---------------------------------------------------------------- the world round it

def build_gate(root):
    # the closed entrance: striped boom between two posts, a keeper's box outside, the ploughed road going down the valley
    mb, snow = MB(), MB()
    for s in (-1, 1):
        cbox(mb, s * GATE - 0.28, s * GATE + 0.28, Y0 - 0.9, Y0 - 0.34, 0.0, 1.5, STONE_A, top=STONE_C, bevel=0.05)
        taper(snow, s * GATE, Y0 - 0.62, 0.36, 0.1, 1.5, 1.72, 4, SNOW[0], top=SNOW[1])
    seg = (2 * GATE - 0.4) / 8
    for k in range(8):
        x0 = -GATE + 0.2 + k * seg
        box(mb, x0, x0 + seg, Y0 - 0.68, Y0 - 0.56, 0.98, 1.12, (RED, WHITE)[k % 2], skip=("-x", "+x"))
    box(mb, -GATE - 3.4, -GATE - 0.9, Y0 - 4.6, Y0 - 2.4, -0.5, 2.6, LOG_A, top=TIMBER_D, skip=("-z",))
    box(snow, -GATE - 3.6, -GATE - 0.7, Y0 - 4.8, Y0 - 2.2, 2.6, 2.95, SNOW[0], top=SNOW[1], skip=("-z",))
    road = MB()
    ys = [Y0, -52.4] + [y for y in TERRAIN_YS if y < -52.4][::-1]
    zs = [0.0] + [terrain_h(0.0, y) + 0.06 for y in ys[1:]]
    for (ya, za), (yb, zb) in zip(zip(ys, zs), zip(ys[1:], zs[1:])):
        if yb < -620: break
        road.face([(-6.0, ya, za), (6.0, ya, za), (6.0, yb, zb), (-6.0, yb, zb)], RND.choice(C_WET), hint=UP)
        # orange snow poles along the verge
        if yb > -240:
            for s in (-1, 1):
                box(mb, s * 6.6 - 0.04, s * 6.6 + 0.04, yb - 0.04, yb + 0.04, zb - 0.3, zb + 2.2, ORANGE, top=DARK, skip=("-z",))
    return mb.build("DECO_ParkSki_gate", parent=root), smooth(snow.build("DECO_ParkSki_snow_gate", parent=root), 30.0), road.build("DECO_ParkSki_env_road", parent=root)

TERRAIN_XS = sorted(set([-1100.0, -800.0, -600.0, -450.0, -340.0, -260.0, -200.0, -150.0, -115.0, -90.0, -70.4, -68.0, -62.4, -60.0, -8.0, 0.0]
                        + [-x for x in (-1100.0, -800.0, -600.0, -450.0, -340.0, -260.0, -200.0, -150.0, -115.0, -90.0, -70.4, -68.0, -62.4, -60.0, -8.0)]))
TERRAIN_YS = sorted([-1100.0, -800.0, -600.0, -450.0, -340.0, -260.0, -200.0, -150.0, -110.0, -80.0, -52.4, -50.0, -24.0, 2.0, 4.4, 28.0, 52.0, 54.4,
                     75.0, 100.0, 140.0, 190.0, 250.0, 330.0, 440.0, 600.0, 800.0, 1100.0])

def build_terrain(root):
    snow, rock = MB(), MB()
    xs, ys = TERRAIN_XS, TERRAIN_YS
    hid = 0
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            cs = [(xs[i], ys[j]), (xs[i + 1], ys[j]), (xs[i + 1], ys[j + 1]), (xs[i], ys[j + 1])]
            if all(lot_inside(x, y, 1e-6) for x, y in cs):
                hid += 1
                continue
            P = [(x, y, terrain_h(x, y)) for x, y in cs]
            for tri in ((P[0], P[1], P[2]), (P[0], P[2], P[3])):
                a, b, c = (Vector(p) for p in tri)
                n = (b - a).cross(c - a)
                steep = math.degrees(math.acos(min(1.0, abs(n.z) / max(n.length, 1e-9))))
                far = math.hypot(*(a.xy + b.xy + c.xy) / 3) > 180
                if steep > 33.0 and far: rock.face(tri, RND.choice(ROCK), hint=UP)
                else: snow.face(tri, RND.choice(SNOW), hint=UP)
    return smooth(snow.build("DECO_ParkSki_snow_terrain", parent=root), 60.0), rock.build("DECO_ParkSki_env_rock", parent=root), hid

PEAKS = [(420, 560, 300, 330), (640, 330, 270, 285), (230, 740, 290, 300), (700, 600, 300, 350), (-80, 800, 300, 265), (-400, 660, 290, 305),
         (-660, 340, 270, 245), (-790, 20, 280, 220), (-640, -300, 250, 185), (790, 60, 270, 235), (660, -270, 230, 170),
         (-440, -700, 270, 150), (400, -730, 280, 140), (-900, 520, 260, 330), (930, 420, 250, 300)]

def build_peaks(root):
    snow, rock = MB(), MB()
    for k, (cx, cy, r, h) in enumerate(PEAKS):
        n = 9
        rr = random.Random(k * 13 + 5)
        z0 = min(terrain_h(cx, cy), 20.0) - 30.0
        rings = []
        for t, f in ((0.0, 1.0), (0.42, 0.56), (0.76, 0.24)):
            ring = []
            for i in range(n):
                a = 2 * math.pi * i / n + rr.uniform(-0.12, 0.12) + t
                q = r * f * rr.uniform(0.82, 1.15)
                ring.append((cx + q * math.cos(a), cy + q * math.sin(a), z0 + (h + 30.0) * t + (rr.uniform(-0.06, 0.06) * h if t > 0 else 0.0)))
            rings.append(ring)
        top = (cx + rr.uniform(-0.05, 0.05) * r, cy + rr.uniform(-0.05, 0.05) * r, z0 + h + 30.0)
        mid = (cx, cy, z0)
        for li in range(2):
            a, b = rings[li], rings[li + 1]
            for i in range(n):
                j = (i + 1) % n
                # rock shows on the lower slopes and on some faces higher up
                bare = (li == 0 and rr.random() < 0.72) or (li == 1 and rr.random() < 0.28)
                (rock if bare else snow).face([a[i], a[j], b[j], b[i]], RND.choice(ROCK) if bare else RND.choice(SNOW + ["BFEAFA"]), away=mid)
        for i in range(n):
            j = (i + 1) % n
            snow.face([rings[2][i], rings[2][j], top], RND.choice(SNOW), away=mid)
    return smooth(snow.build("DECO_ParkSki_snow_peaks", parent=root), 28.0), rock.build("DECO_ParkSki_env_crags", parent=root)

def near_lift(x, y, m):
    t = (x - LIFT_A[0]) * LIFT_DIR[0] + (y - LIFT_A[1]) * LIFT_DIR[1]
    d = abs((x - LIFT_A[0]) * LIFT_SIDE[0] + (y - LIFT_A[1]) * LIFT_SIDE[1])
    return -16 < t and d < m

def build_forest(root):
    near, cap, far = MB(), MB(), MB()
    r = random.Random(31)
    placed = []
    tries = 0
    while len(placed) < 46 and tries < 4000:
        tries += 1
        x, y = r.uniform(-118, 118), r.uniform(-74, 104)
        if lot_inside(x, y, 9.0) or near_lift(x, y, 9.0) or (abs(x) < 12 and y < Y0): continue
        if any(math.hypot(x - p[0], y - p[1]) < 5.5 for p in placed): continue
        placed.append((x, y))
        h = r.uniform(7.0, 12.5)
        pine(near, cap, x, y, terrain_h(x, y) - 0.4, h, h * r.uniform(0.27, 0.34), n=6)
    count = 0
    tries = 0
    while count < 150 and tries < 8000:
        tries += 1
        a, d = r.uniform(0, 2 * math.pi), r.uniform(130, 520)
        x, y = d * math.cos(a), d * math.sin(a) + 10
        if near_lift(x, y, 16.0) or (abs(x) < 26 and y < Y0): continue
        # stands on the lower slopes, thinning with height
        z = terrain_h(x, y)
        if z > 70 or vnoise(x / 90.0 + 1.3, y / 90.0 + 8.8) < 0.42: continue
        count += 1
        h = r.uniform(11.0, 19.0)
        pine(far, None, x, y, z - 0.6, h, h * 0.3, n=4, tiers=2, cols=PINE_FAR, trunk=False)
    return (near.build("DECO_ParkSki_pines", parent=root), smooth(cap.build("DECO_ParkSki_snow_pines", parent=root), 70.0),
            far.build("DECO_ParkSki_env_pines", parent=root), len(placed), count)

def build_markers(root):
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    for i, (x, y, z, ix, iy) in enumerate(BAYS):
        mk("MK_BAY_%03d" % (i + 1), (x, y, z), rotz_deg=face_dir_deg(ix, iy), parent=root)
    for i, (x, y, z, dx, dy) in enumerate(SPAWNS):
        mk("MK_SPAWN_%02d" % (i + 1), (x, y, z + 0.6), rotz_deg=face_dir_deg(dx, dy), parent=root)

# ---------------------------------------------------------------- the chair

def build_chair():
    L.new_scene()
    root = mk("ParkSkiChair_root", (0, 0, 0), display="PLAIN_AXES", size=1.0)
    mb, snow = MB(), MB()
    # grip on the cable, a hanger cranked back over the seat, a bench for four with a slatted back, the bar up, a footrest
    box(mb, -0.09, 0.09, -0.3, 0.3, -0.1, 0.1, "D62828")
    beam(mb, (0, 0, -0.1), (0, 0.42, -0.75), 0.09, STEEL_DK, caps=False)
    beam(mb, (0, 0.42, -0.75), (0, 0.42, -2.0), 0.082, STEEL_DK, caps=False)
    beam(mb, (-1.12, 0.42, -2.0), (1.12, 0.42, -2.0), 0.066, STEEL_DK)
    for s in (-1, 1):
        beam(mb, (s * 1.12, 0.42, -2.0), (s * 1.12, 0.36, -2.95), 0.07, STEEL_DK, caps=False)
        beam(mb, (s * 1.12, 0.36, -2.95), (s * 1.12, -0.3, -2.98), 0.062, STEEL_DK)
        # arm rest
        beam(mb, (s * 1.12, 0.34, -2.62), (s * 1.12, -0.26, -2.62), 0.06, DARK)
    box(mb, -1.1, 1.1, -0.3, 0.34, -3.0, -2.9, "24579A", top="2F5E9E")
    for k in range(3):
        z = -2.78 + k * 0.24
        box(mb, -1.1, 1.1, 0.32 + k * 0.03, 0.38 + k * 0.03, z, z + 0.17, ("24579A", "2F5E9E")[k % 2])
    # the bar, swung up, and the footrest under the seat's front
    for s in (-1, 1):
        beam(mb, (s * 1.0, 0.4, -2.05), (s * 1.0, -0.42, -1.72), 0.05, STEEL_LT, caps=False)
        beam(mb, (s * 0.55, -0.3, -3.0), (s * 0.55, -0.62, -3.5), 0.05, STEEL_LT, caps=False)
    beam(mb, (-1.0, -0.42, -1.72), (1.0, -0.42, -1.72), 0.05, STEEL_LT)
    beam(mb, (-0.85, -0.62, -3.5), (0.85, -0.62, -3.5), 0.06, STEEL_LT)
    box(snow, -0.11, 0.11, -0.32, 0.32, 0.1, 0.17, SNOW[0], top=SNOW[1], skip=("-z",))
    mb.build("DECO_ParkSkiChair_body", parent=root)
    smooth(snow.build("DECO_ParkSkiChair_snow_cap", parent=root), 30.0)
    return root

# ---------------------------------------------------------------- export

def export_fbx(path):
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')

def bbox(prefixes=None):
    lo = [1e9] * 3
    hi = [-1e9] * 3
    for o in bpy.data.objects:
        if o.type != "MESH" or (prefixes and not o.name.startswith(prefixes)): continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            for i in range(3):
                lo[i], hi[i] = min(lo[i], w[i]), max(hi[i], w[i])
    return [round(hi[i] - lo[i], 3) for i in range(3)], [round(v, 3) for v in lo], [round(v, 3) for v in hi]

# registry keywords (DriveSurfaceRegistry) no collider's name may contain by accident
SURFACE_WORDS = ["gravel", "pebble", "shingle", "scree", "sand", "dirt", "mud", "soil", "earth", "grass", "lawn", "turf", "meadow",
                 "concrete", "paving", "paver", "circuitkerb", "trackcurb", "trackkerb", "racekerb", "rumble"]

def build_scene():
    L.new_scene()
    root = mk("ARENA_ParkSki", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    rep = {}
    build_floor(root)
    _, _, rep["bay_lines"] = build_paint(root)
    build_bay_parts(root)
    build_ice(root)
    _, rep["bank_stations"] = build_banks(root)
    build_ridge(root); build_retaining(root); build_colliders(root)
    build_islands(root)
    _, rep["snow_drifts"] = build_snow_patches(root)
    build_lodge(root)
    rep["lift_loop_points"] = build_lift(root)[4]
    build_gate(root)
    rep["terrain_cells_under_lot"] = build_terrain(root)[2]
    build_peaks(root)
    f = build_forest(root)
    rep["pines_near"], rep["pines_far"] = f[3], f[4]
    build_markers(root)
    assert not L._P["new"], "palette untouched"
    bpy.context.view_layer.update()
    for o in bpy.data.objects:
        if o.type == "MESH" and o.name.startswith(("ROAD_", "COL_", "SOLID_")):
            low = o.name.lower()
            assert not any(w in low for w in SURFACE_WORDS), "collider %s names a drive surface" % o.name
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    per, total = L.stats()
    hidden = sum(v for k, v in per.items() if k.startswith("COL_"))
    rep["tris"] = total
    rep["tris_drawn"] = total - hidden
    rep["tris_by_object"] = {k: v for k, v in sorted(per.items(), key=lambda kv: -kv[1]) if v >= 300 and "BayLamp" not in k}
    rep["bay_lamps_tris"] = sum(v for k, v in per.items() if "BayLamp" in k)
    rep["objects"] = len(per)
    size, lo, hi = bbox(("ROAD_ParkSki_asphalt",))
    rep["floor"] = dict(size=size, lo=lo, hi=hi)
    size, lo, hi = bbox(("COL_ParkSki_edge",))
    rep["edge_wall"] = dict(size=size, lo=lo, hi=hi, height_over_each_floor=WALL_H, thickness=0.8)
    size, lo, hi = bbox(("DECO_ParkSki_lodge", "DECO_ParkSki_snow_roof"))
    rep["lodge"] = dict(size=size, lo=lo, hi=hi)
    rep["lift_cable_z"] = [round(p[2], 2) for p in lift_points()]
    rep["ramp"] = dict(width=RW * 2, run=RAMP_END - RAMP[0][0], rise=H, steepest_deg=round(max(math.degrees(math.atan2(b[1] - a[1], b[0] - a[0])) for a, b in zip(RAMP, RAMP[1:])), 2))
    export_fbx(os.path.join(ART, "ParkSki.fbx"))
    return rep

def main():
    plan_bays(); plan_spawns(); plan_ice()
    rep = dict(plan=verify_plan())
    rep["scene"] = build_scene()
    build_chair()
    assert not L._P["new"], "palette untouched"
    bpy.context.view_layer.update()
    size, lo, hi = bbox()
    per, total = L.stats()
    rep["chair"] = dict(size=size, lo=lo, hi=hi, tris=total)
    export_fbx(os.path.join(ART, "ParkSkiChair.fbx"))
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("PARKSKI", json.dumps(rep))

main()
