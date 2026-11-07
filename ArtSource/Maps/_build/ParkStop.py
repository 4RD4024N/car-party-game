# Otoyol Dinlenme Tesisi (PARK USTASI, 4th map): a highway rest stop at dusk. Open air, full perimeter wall, fuel islands
# under a canopy, a chrome diner with neon, parked trucks. Trucks drive through the lot on one fixed lane (Blender x + to
# x -, from underpass to underpass, timed in Unity by ParkStopRig on the server clock).
#
# Exports (all with the prefix rules PrototypeBuilder.SetupPrefixedObjects understands):
#   Assets/_Game/Art/Arenas/ParkStop.fbx        the whole scene: floor, walls, canopy, diner, world, markers
#   Assets/_Game/Art/Arenas/ParkStopTruck.fbx   ParkStopTruck 3 x 16 x 4 (box trailer), nose at Unity +Z (Blender -Y)
#   Assets/_Game/Art/Arenas/ParkStopTanker.fbx  the same tractor with a tank, 3 x 16 x 4
#
# Blender (x, y, z) is Unity (-x, z, -y) about the model's origin; the origin is the lot's middle at floor height.
# Everything Unity must know is a marker, so no code repeats the numbers:
#   MK_BAY_nnn      a bay's middle on the floor, local -Y (Unity forward) pointing into it
#   MK_SPAWN_nn     a start, local -Y its heading
#   MK_LANE_IN/OUT  the truck's middle where it starts / ends its run (inside the underpasses)
#   MK_GATE_E/W     the lane's gaps in the wall
#   MK_PARKED_n     parked trucks; MK_PARKEDT_n parked tankers
#   MK_LAMP_n (warm masts), MK_CANOPY_n (cold), MK_NEON_n (pink), MK_WARN_E/W (red, on while a truck is due)
#
# usage: blender -b --factory-startup --python ArtSource/Maps/_build/ParkStop.py
import sys, os, math, random, json

BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy
from mathutils import Vector
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

ART = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "ParkStop_report.json")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "ParkStop.blend")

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
RND = random.Random(2121)

# ---------------------------------------------------------------- layout (metres; floor top z = 0)
XW, YW, CH = 84.0, 54.0, 12.0       # the wall's inner face and its corner chamfer
WALL_H, WALL_T = 3.0, 0.7
LANE_Y, LANE_HALF = 8.0, 3.5        # the truck lane's middle and half width (painted band)
LANE_LO, LANE_HI = LANE_Y - LANE_HALF, LANE_Y + LANE_HALF
TRUCK_RUN = 142.0                   # the truck's middle runs x +142 -> -142 (tail/nose in the underpass at each end)
PORTAL_X, TUNNEL_END = 118.0, 150.0
BAY_W, BAY_D = 3.2, 6.0             # ParkingMode.BayWidth / BayDepth
LINE_Z, DECAL2_Z = 0.02, 0.03

POLY = [(-XW, -YW + CH), (-XW + CH, -YW), (XW - CH, -YW), (XW, -YW + CH), (XW, LANE_LO), (XW, LANE_HI), (XW, YW - CH),
        (XW - CH, YW), (-XW + CH, YW), (-XW, YW - CH), (-XW, LANE_HI), (-XW, LANE_LO)]
GAP_EDGES = {4, 10}                 # (XW, lo)-(XW, hi) and (-XW, hi)-(-XW, lo): the truck's gates

C_ASPHALT = ["2B2B30", "2D2B29", "33333B", "29292E"]
C_LANE, C_FORE_A, C_FORE_B = "3D3D45", "8E8D86", "9A9A94"
WHITE, YELLOW, RED, BLUE = "F2F2ED", "F5CC1A", "CC1F1A", "24579A"
STEEL, STEEL_LT, STEEL_DK, DARK = "8F979F", "C9CDD2", "5A5F66", "1F1F24"
CONC, CONC_D, PANEL_A, PANEL_B = "9A9A94", "6B6B70", "62666C", "8A8D92"
GLASS, GRASS, CURB = "3B4F60", "4A7838", "B0AFA8"
WARM, WARM2, COLD, MAGENTA, CYAN, PINK, ORANGE = "FFE27A", "FFF2BF", "A8D0FF", "FF2BD6", "22E6FF", "F2268C", "FF591A"

# ---------------------------------------------------------------- geometry helpers
def lnorm(a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    l = math.hypot(dx, dy)
    return (-dy / l, dx / l)

def offset_loop(P, d):
    """CCW loop: d > 0 inward."""
    n, out = len(P), []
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
    if "+z" not in skip: mb.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col, away=c)
    if "-z" not in skip: mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], col, away=c)
    if "+x" not in skip: mb.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], col, away=c)
    if "-x" not in skip: mb.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], col, away=c)
    if "+y" not in skip: mb.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], col, away=c)
    if "-y" not in skip: mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], col, away=c)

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
    """Upright prism over a CCW polygon."""
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(b[1] - a[1], -(b[0] - a[0]), 0))
    if top: mb.face([(x, y, z1) for x, y in poly], top, hint=UP)
    if bottom: mb.face([(x, y, z0) for x, y in poly], bottom, hint=DOWN)

def cylinder(mb, cx, cy, r, z0, z1, n, col, top=None, bottom=None):
    prism(mb, circle(n, r, cx, cy, math.pi / n), z0, z1, col, top=top, bottom=bottom)

def beam(mb, p0, p1, t, col):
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
    mb.face(A, col, hint=tuple(-d))
    mb.face(B, col, hint=tuple(d))

def strip(mb, a, b, w, z, col):
    """A flat painted strip from a to b on the ground."""
    nx, ny = lnorm(a, b)
    h = w / 2
    mb.face([(a[0] + nx * h, a[1] + ny * h, z), (b[0] + nx * h, b[1] + ny * h, z), (b[0] - nx * h, b[1] - ny * h, z), (a[0] - nx * h, a[1] - ny * h, z)], col, hint=UP)

def clip_rect(poly, x0, x1, y0, y1):
    def clip(pts, inside, cut):
        out = []
        for i in range(len(pts)):
            p, q = pts[i], pts[(i + 1) % len(pts)]
            if inside(p): out.append(p)
            if inside(p) != inside(q): out.append(cut(p, q))
        return out
    def cx(v):
        return lambda p, q: (v, p[1] + (q[1] - p[1]) * (v - p[0]) / (q[0] - p[0]))
    def cy(v):
        return lambda p, q: (p[0] + (q[0] - p[0]) * (v - p[1]) / (q[1] - p[1]), v)
    pts = list(poly)
    for ins, cut in ((lambda p: p[0] >= x0, cx(x0)), (lambda p: p[0] <= x1, cx(x1)), (lambda p: p[1] >= y0, cy(y0)), (lambda p: p[1] <= y1, cy(y1))):
        if not pts: return []
        pts = clip(pts, ins, cut)
    return pts

def point_in_convex(p, poly, margin=0.0):
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        n = lnorm(a, b)
        if (p[0] - a[0]) * n[0] + (p[1] - a[1]) * n[1] < margin:
            return False
    return True

# ---------------------------------------------------------------- a 5 x 7 block font (flat quads)
FONT = {
    "A": ["01110", "10001", "10001", "11111", "10001", "10001", "10001"], "C": ["01111", "10000", "10000", "10000", "10000", "10000", "01111"],
    "Ç": ["01111", "10000", "10000", "10000", "01111", "00100", "01000"], "D": ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
    "E": ["11111", "10000", "10000", "11110", "10000", "10000", "11111"], "H": ["10001", "10001", "10001", "11111", "10001", "10001", "10001"],
    "I": ["11111", "00100", "00100", "00100", "00100", "00100", "11111"], "İ": ["00100", "00000", "01110", "00100", "00100", "00100", "01110"],
    "K": ["10001", "10010", "10100", "11000", "10100", "10010", "10001"], "L": ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
    "M": ["10001", "11011", "10101", "10101", "10001", "10001", "10001"], "N": ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
    "O": ["01110", "10001", "10001", "10001", "10001", "10001", "01110"], "P": ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
    "R": ["11110", "10001", "10001", "11110", "10100", "10010", "10001"], "S": ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
    "T": ["11111", "00100", "00100", "00100", "00100", "00100", "00100"], "U": ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
    "Y": ["10001", "10001", "01010", "00100", "00100", "00100", "00100"], "2": ["01110", "10001", "00001", "00110", "01000", "10000", "11111"],
    "4": ["00010", "00110", "01010", "10010", "11111", "00010", "00010"], "0": ["01110", "10011", "10101", "10101", "11001", "10001", "01110"],
    "9": ["01110", "10001", "10001", "01111", "00001", "00001", "01110"],
    "5": ["11111", "10000", "11110", "00001", "00001", "10001", "01110"], ",": ["00000", "00000", "00000", "00000", "00000", "00100", "01000"],
    " ": ["00000"] * 7,
}

def text_w(s, px):
    return (6 * len(s) - 1) * px

def text(mb, s, origin, u, v, px, normal, col):
    """Runs of pixels as flat quads; origin = bottom-left of the first letter; u = reading direction, v = up."""
    o, u, v = Vector(origin), Vector(u), Vector(v)
    for li, ch in enumerate(s):
        rows = FONT[ch]
        for r, row in enumerate(rows):
            c = 0
            while c < 5:
                if row[c] != "1":
                    c += 1
                    continue
                e = c
                while e < 5 and row[e] == "1": e += 1
                x0, x1 = (li * 6 + c) * px, (li * 6 + e) * px
                y0, y1 = (6 - r) * px, (7 - r) * px
                mb.face([o + u * x0 + v * y0, o + u * x1 + v * y0, o + u * x1 + v * y1, o + u * x0 + v * y1], col, hint=normal)
                c = e

# ---------------------------------------------------------------- bays, starts
BAYS = []   # (x, y, ix, iy)

def add_row(x0, y0, dx, dy, n, into):
    l = math.hypot(*into)
    ix, iy = into[0] / l, into[1] / l
    for k in range(n):
        BAYS.append((x0 + dx * k, y0 + dy * k, ix, iy))

def plan_bays():
    BAYS.clear()
    # The south wall: 41 bays nose to the wall.
    add_row(-64.0, -49.5, BAY_W, 0, 41, (0, -1))
    # The double row, back to back on y = -26.
    add_row(-50.0, -29.0, BAY_W, 0, 18, (0, 1))
    add_row(-50.0, -23.0, BAY_W, 0, 18, (0, -1))
    # The west and east walls, south of the lane.
    add_row(-80.0, -36.0, 0, BAY_W, 12, (-1, 0))
    add_row(80.0, -36.0, 0, BAY_W, 12, (1, 0))
    # The diner's front.
    add_row(-19.2, 31.0, BAY_W, 0, 13, (0, 1))
    # North-east: herringbone rows at 45 degrees, leaning opposite ways.
    add_row(34.0, 24.0, BAY_W / math.sin(math.radians(45)), 0, 9, (1, 1))
    add_row(30.0, 43.0, BAY_W / math.sin(math.radians(45)), 0, 9, (-1, 1))

def right_of(ix, iy):
    return (iy, -ix)

SPAWNS = []
def plan_spawns():
    SPAWNS.clear()
    for i, x in enumerate((-44.0, -34.0, -24.0, -14.0, -4.0, 6.0)):
        SPAWNS.append((x, -11.0, 1.0, 0.0))
        SPAWNS.append((x + 5.0, -4.0, -1.0, 0.0))

# ---------------------------------------------------------------- solids in the lot, checked against bays / starts / the lane
FUEL_ISLANDS = [(44.0, -34.0), (44.0, -22.0), (44.0, -10.0)]   # middles; 16 x 2.4
FUEL_HL, FUEL_HW = 8.0, 1.2
CANOPY = (27.0, 61.0, -41.0, -3.0, 6.0, 7.0)                   # x0, x1, y0, y1, z0, z1 (above car height, no collider)
CANOPY_POSTS = [(x + dx, y) for x, y in FUEL_ISLANDS for dx in (-5.5, 5.5)]
ISLES = [(-61.0, -53.0, -32.0, -20.0), (6.6, 14.6, -32.0, -20.0)]
DINER = (-22.0, 22.0, 38.0, 53.7)
WALK = (-23.0, 23.0, 34.4, 38.0)
PARKED = [(-72.0, 33.0, "T"), (-58.0, 33.0, "A"), (-44.0, 33.0, "T"), (-30.0, 33.0, "A")]
PARK_DIR = (0.34, -0.94)
MASTS = [(-38.8, -26.0), (-19.6, -26.0), (-3.6, -26.0), (42.0, 29.2), (64.0, 29.2), (-50.0, 47.0), (-65.0, 47.0), (-20.5, 35.6), (20.5, 35.6)]
PRICE_SIGN = (20.0, -2.5)

def solid_rects():
    r = [(x - FUEL_HL, x + FUEL_HL, y - FUEL_HW, y + FUEL_HW, "fuel") for x, y in FUEL_ISLANDS]
    r += [(a, b, c, d, "isle") for a, b, c, d in ISLES]
    r.append((DINER[0], DINER[1], DINER[2], DINER[3], "diner"))
    r.append((WALK[0], WALK[1], WALK[2], WALK[3], "walk"))
    r += [(x - 0.25, x + 0.25, y - 0.25, y + 0.25, "mast") for x, y in MASTS]
    r.append((PRICE_SIGN[0] - 0.8, PRICE_SIGN[0] + 0.8, PRICE_SIGN[1] - 0.4, PRICE_SIGN[1] + 0.4, "price"))
    for x, y, _ in PARKED:
        n = 24
        for i in range(n + 1):
            t = -8 + 16 * i / n
            px, py = x + PARK_DIR[0] * t, y + PARK_DIR[1] * t
            r.append((px - 1.6, px + 1.6, py - 1.6, py + 1.6, "truck"))
    return r

def verify_plan():
    """The layout's promises, from the numbers. Any failure stops the build."""
    errors = []
    solids = solid_rects()
    def hits(x, y, m=0.0):
        return [s[4] for s in solids if s[0] - m <= x <= s[1] + m and s[2] - m <= y <= s[3] + m]
    def bay_corners(b, grow=0.0):
        x, y, ix, iy = b
        rx, ry = right_of(ix, iy)
        out = []
        for a, c in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
            out.append((x + ix * a * (BAY_D / 2 + grow) + rx * c * (BAY_W / 2 + grow), y + iy * a * (BAY_D / 2 + grow) + ry * c * (BAY_W / 2 + grow)))
        return out
    for i, b in enumerate(BAYS):
        pts = bay_corners(b)
        for p in pts:
            if not point_in_convex(p, POLY, 0.3): errors.append("bay %d outside the wall %s" % (i + 1, p))
            if LANE_LO - 1.5 <= p[1] <= LANE_HI + 1.5: errors.append("bay %d on the lane %s" % (i + 1, p))
        # its body (the sampled rectangle, a little inset) free of anything solid
        for a in (-0.9, -0.45, 0, 0.45, 0.9):
            for c in (-0.8, -0.4, 0, 0.4, 0.8):
                x = b[0] + b[2] * a * BAY_D / 2 + right_of(b[2], b[3])[0] * c * BAY_W / 2
                y = b[1] + b[3] * a * BAY_D / 2 + right_of(b[2], b[3])[1] * c * BAY_W / 2
                h = hits(x, y)
                if h: errors.append("bay %d hits %s" % (i + 1, h))
        ax, ay = b[0] - b[2] * 8, b[1] - b[3] * 8     # the aisle point bots go for
        if not point_in_convex((ax, ay), POLY, 1.5): errors.append("bay %d aisle outside" % (i + 1))
        if hits(ax, ay, 1.0): errors.append("bay %d aisle blocked %s" % (i + 1, hits(ax, ay, 1.0)))
        if LANE_LO - 1.0 <= ay <= LANE_HI + 1.0: errors.append("bay %d aisle on the lane" % (i + 1))
    for i in range(len(BAYS)):
        for j in range(i + 1, len(BAYS)):
            a, b = BAYS[i], BAYS[j]
            if math.hypot(a[0] - b[0], a[1] - b[1]) < 3.19: errors.append("bays %d %d overlap" % (i + 1, j + 1))
    for i, s in enumerate(SPAWNS):
        if not point_in_convex(s[:2], POLY, 4.0): errors.append("spawn %d outside" % i)
        if LANE_LO - 4.0 <= s[1] <= LANE_HI + 4.0: errors.append("spawn %d on the lane" % i)
        if hits(s[0], s[1], 3.0): errors.append("spawn %d near %s" % (i, hits(s[0], s[1], 3.0)))
        for b in BAYS:
            if abs((s[0] - b[0]) * b[2] + (s[1] - b[1]) * b[3]) < BAY_D / 2 + 1 and abs((s[0] - b[0]) * b[3] - (s[1] - b[1]) * b[2]) < BAY_W / 2 + 1:
                errors.append("spawn %d in a bay" % i)
        for t in SPAWNS[i + 1:]:
            if math.hypot(s[0] - t[0], s[1] - t[1]) < 6.5: errors.append("spawns too close %s %s" % (s, t))
    # the truck's sweep and a car's width beside it
    for s in solids:
        if s[3] >= LANE_LO - 1.0 and s[2] <= LANE_HI + 1.0 and s[1] >= -XW and s[0] <= XW:
            errors.append("solid %s on the lane" % (s,))
    if errors:
        raise RuntimeError("layout: " + "; ".join(errors[:12]) + " (%d)" % len(errors))
    return dict(bays=len(BAYS), spawns=len(SPAWNS))

# ---------------------------------------------------------------- floor and paint
def build_floor(root):
    mb = MB()
    outer = offset_loop(POLY, -1.0)
    xs = [-90.0, -64.0, -40.0, -16.0, 8.0, 24.0, 44.0, 64.0, 90.0]
    ys = [-60.0, -42.0, -2.0, LANE_LO, LANE_HI, 34.0, 60.0]
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            cell = clip_rect(outer, xs[i], xs[i + 1], ys[j], ys[j + 1])
            if len(cell) < 3: continue
            if ys[j] == LANE_LO: col = C_LANE
            elif xs[i] >= 24.0 and xs[i + 1] <= 64.0 and ys[j] == -42.0: col = (C_FORE_A, C_FORE_B)[i % 2]
            else: col = RND.choice(C_ASPHALT)
            mb.face([(x, y, 0.0) for x, y in cell], col, hint=UP)
    # the outer edge, down to the ground outside
    n = len(outer)
    for i in range(n):
        a, b = outer[i], outer[(i + 1) % n]
        nx, ny = lnorm(a, b)
        mb.face([(a[0], a[1], -0.3), (b[0], b[1], -0.3), (b[0], b[1], 0.0), (a[0], a[1], 0.0)], CONC_D, hint=(-nx, -ny, 0))
    return mb.build("ROAD_ParkStop_floor", parent=root)

def build_paint(root):
    mb = MB()
    Z = LINE_Z
    # bay lines: per straight line the union of what the bays on it want (a herringbone's neighbours share lines, staggered)
    lines = {}
    for x, y, ix, iy in BAYS:
        rx, ry = right_of(ix, iy)
        for side in (1, -1):
            c = (x * rx + y * ry) + side * BAY_W / 2
            t = x * ix + y * iy
            key = (round(ix, 3), round(iy, 3), round(c, 2))
            lines.setdefault(key, []).append((t - BAY_D / 2, t + BAY_D / 2 - 0.1))
    for (ix, iy, c), spans in lines.items():
        rx, ry = right_of(ix, iy)
        spans.sort()
        cur = list(spans[0])
        out = []
        for a, b in spans[1:]:
            if a <= cur[1] + 0.01:
                cur[1] = max(cur[1], b)
            else:
                out.append(tuple(cur))
                cur = [a, b]
        out.append(tuple(cur))
        for a, b in out:
            strip(mb, (rx * c + ix * a, ry * c + iy * a), (rx * c + ix * b, ry * c + iy * b), 0.12, Z, WHITE)
    # the double row's middle line
    strip(mb, (-51.6, -26.0), (5.6, -26.0), 0.14, Z, YELLOW)
    # the lane's edges and chevrons (pointing where the trucks go: -x), two zebra crossings over it
    for y in (LANE_LO + 0.12, LANE_HI - 0.12):
        strip(mb, (-XW, y), (XW, y), 0.2, Z, YELLOW)
    ZEBRAS = (-20.0, 20.0)
    x = -76.0
    while x <= 76.0:
        if all(abs(x - z) > 6.0 for z in ZEBRAS):
            for side in (1, -1):
                mb.face([(x, LANE_Y, Z), (x + 3.0, LANE_Y + side * 2.6, Z), (x + 4.0, LANE_Y + side * 2.6, Z), (x + 1.0, LANE_Y, Z)], YELLOW, hint=UP)
        x += 12.0
    for zx in ZEBRAS:
        for k in range(5):
            y0 = LANE_LO + 0.5 + k * 1.3
            mb.face([(zx - 2.0, y0, Z), (zx + 2.0, y0, Z), (zx + 2.0, y0 + 0.7, Z), (zx - 2.0, y0 + 0.7, Z)], WHITE, hint=UP)
    # the warning painted on the asphalt south of the lane, and P marks
    px = 0.34
    s = "DİKKAT TIR"
    text(mb, s, (-text_w(s, px) / 2, 0.6, Z), (1, 0, 0), (0, 1, 0), px, UP, YELLOW)
    # the parked trucks' stands
    for x0, y0, _ in PARKED:
        for side in (1, -1):
            sx, sy = PARK_DIR[1] * side * 2.2, -PARK_DIR[0] * side * 2.2
            strip(mb, (x0 + sx - PARK_DIR[0] * 8.5, y0 + sy - PARK_DIR[1] * 8.5), (x0 + sx + PARK_DIR[0] * 8.5, y0 + sy + PARK_DIR[1] * 8.5), 0.16, Z, WHITE)
    # fuel forecourt: arrows between the islands
    for ax in (32.0, 56.0):
        for ay in (-28.0, -16.0):
            strip(mb, (ax - 2.0, ay), (ax + 1.0, ay), 0.3, Z, WHITE)
            mb.face([(ax + 1.0, ay - 0.7, Z), (ax + 2.6, ay, Z), (ax + 1.0, ay + 0.7, Z)], WHITE, hint=UP)
    return mb.build("DECO_ParkStop_paint", parent=root)

def build_bay_parts(root):
    """Wheel stops and poles (one mesh), one lamp object per bay (ParkingHallView shows each bay's state on it)."""
    mb = MB()
    for i, (x, y, ix, iy) in enumerate(BAYS):
        rx, ry = right_of(ix, iy)
        ang = math.atan2(ry, rx)
        sx, sy = x + ix * (BAY_D / 2 - 0.5), y + iy * (BAY_D / 2 - 0.5)
        obox(mb, sx, sy, ang, 0.9, 0.12, 0.0, 0.12, "B0AFA8", skip=("-z",))
        px, py = x + ix * 2.85 + rx * 1.35, y + iy * 2.85 + ry * 1.35
        obox(mb, px, py, ang, 0.04, 0.04, 0.0, 2.1, STEEL_DK, skip=("-z", "+z"))
        obox(mb, px, py, ang, 0.2, 0.2, 2.1, 2.14, DARK)
        obox(mb, px, py, ang, 0.21, 0.21, 2.44, 2.48, DARK)
        lamp = MB()
        obox(lamp, 0, 0, ang, 0.16, 0.16, 0.0, 0.3, WHITE, skip=("-z", "+z"))
        lamp.build("DECO_ParkStopBayLamp_%03d" % (i + 1), loc=(px, py, 2.14), parent=root)
    return mb.build("DECO_ParkStop_bayparts", parent=root)

# ---------------------------------------------------------------- the perimeter wall with its truck gates
def build_walls(root):
    mb = MB()
    outer = offset_loop(POLY, -WALL_T)
    n = len(POLY)
    cnt = 0
    for i in range(n):
        if i in GAP_EDGES: continue
        j = (i + 1) % n
        a, b, oa, ob = POLY[i], POLY[j], outer[i], outer[j]
        ln = math.hypot(b[0] - a[0], b[1] - a[1])
        m = max(1, int(round(ln / 6.0)))
        nx, ny = lnorm(a, b)  # inward
        for s in range(m):
            t0, t1 = s / m, (s + 1) / m
            p0 = (a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0)
            p1 = (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)
            q0 = (oa[0] + (ob[0] - oa[0]) * t0, oa[1] + (ob[1] - oa[1]) * t0)
            q1 = (oa[0] + (ob[0] - oa[0]) * t1, oa[1] + (ob[1] - oa[1]) * t1)
            hint_in, hint_out = (nx, ny, 0), (-nx, -ny, 0)
            # inner face: a concrete foot, a painted steel noise panel over it
            mb.face([(p0[0], p0[1], 0), (p1[0], p1[1], 0), (p1[0], p1[1], 1.0), (p0[0], p0[1], 1.0)], (CONC, "8E8D86")[cnt % 2], hint=hint_in)
            mb.face([(p0[0], p0[1], 1.0), (p1[0], p1[1], 1.0), (p1[0], p1[1], WALL_H), (p0[0], p0[1], WALL_H)], (PANEL_A, PANEL_B)[cnt % 2], hint=hint_in)
            mb.face([(q0[0], q0[1], 0), (q1[0], q1[1], 0), (q1[0], q1[1], WALL_H), (q0[0], q0[1], WALL_H)], PANEL_A, hint=hint_out)
            mb.face([(p0[0], p0[1], WALL_H), (p1[0], p1[1], WALL_H), (q1[0], q1[1], WALL_H), (q0[0], q0[1], WALL_H)], STEEL_DK, hint=UP)
            # the post at the joint
            if s > 0:
                ang = math.atan2(b[1] - a[1], b[0] - a[0])
                cx, cy = p0[0] + nx * 0.05, p0[1] + ny * 0.05
                obox(mb, cx, cy, ang, 0.1, 0.05, 1.0, WALL_H + 0.1, STEEL_DK, skip=("-z",))
            cnt += 1
    return mb.build("SOLID_ParkStop_walls", parent=root)

def build_gates(root):
    solid, deco, glow = MB(), MB(), MB()
    for sign, tag in ((1, "E"), (-1, "W")):
        x = sign * XW
        for y0, y1 in ((LANE_LO - 0.8, LANE_LO + 0.1), (LANE_HI - 0.1, LANE_HI + 0.8)):
            x0, x1 = sorted((x - sign * 0.4, x + sign * 0.8))
            box(solid, x0, x1, y0, y1, 0.0, 6.2, "F5CC1A", skip=("-z",))
            # black chevrons up the post's lot side, 2 cm proud
            fx = x - sign * 0.42
            for k in range(3):
                z = 0.3 + k * 1.4
                deco.face([(fx, y0, z), (fx, y1, z), (fx, y1, z + 0.6), (fx, y0, z + 0.6)], DARK, hint=(-sign, 0, 0))
        # the gantry over the lane
        x0, x1 = sorted((x - sign * 0.3, x + sign * 0.7))
        box(deco, x0, x1, LANE_LO + 0.1, LANE_HI - 0.1, 5.3, 6.2, DARK, skip=())
        # its sign, facing into the lot, and the red warning lamps over it (blink in Unity)
        fx = x - sign * 0.32
        s = "TIR YOLU"
        px = 0.085
        w = text_w(s, px)
        if sign > 0:   # faces -x: reading direction (viewer looks +x): -y ... right hand of a viewer looking +x is -y
            text(glow, s, (fx, LANE_Y + w / 2, 5.45), (0, -1, 0), (0, 0, 1), px, (-1, 0, 0), WARM)
        else:          # faces +x
            text(glow, s, (fx, LANE_Y - w / 2, 5.45), (0, 1, 0), (0, 0, 1), px, (1, 0, 0), WARM)
        # the boom's housing, on the lane's low side
        box(solid, x - 0.3, x + 0.3, LANE_LO - 1.6, LANE_LO - 0.85, 0.0, 1.2, RED, top=STEEL_DK, skip=("-z",))
        # the boom: local +y out from the pivot, red and white
        boom = MB()
        seg = (LANE_HI - LANE_LO - 0.2) / 6
        for k in range(6):
            box(boom, -0.06, 0.06, k * seg, (k + 1) * seg, -0.06, 0.06, (RED, WHITE)[k % 2], skip=() if k in (0, 5) else ())
        boom.build("DECO_ParkStop_boom_%s" % tag, loc=(x - sign * 0.1, LANE_LO + 0.1, 1.1), parent=root)
        mk("MK_GATE_%s" % tag, (x, LANE_Y, 0.0), parent=root)
        mk("MK_WARN_%s" % tag, (x - sign * 1.5, LANE_Y, 5.0), parent=root)
    return solid.build("SOLID_ParkStop_gates", parent=root), deco.build("DECO_ParkStop_gates", parent=root), glow.build("DECO_ParkStop_glow_gatesign", parent=root)

def build_warn_lamps(root):
    """Studs down both edges of the lane (dark housing) and what blinks on them while a truck is due."""
    base, glow = MB(), MB()
    x = -78.0
    while x <= 78.0:
        for y in (LANE_LO - 0.3, LANE_HI + 0.3):
            box(base, x - 0.16, x + 0.16, y - 0.16, y + 0.16, 0.0, 0.05, DARK, skip=("-z",))
            box(glow, x - 0.1, x + 0.1, y - 0.1, y + 0.1, 0.05, 0.13, ORANGE, skip=("-z",))
        x += 12.0
    for sign in (1, -1):
        x = sign * XW - sign * 0.34
        for dy in (-1.6, 1.6):
            for z in (5.0,):
                cx, cy = x, LANE_Y + dy
                box(base, cx - 0.04, cx + 0.04, cy - 0.04, cy + 0.04, z + 0.15, 5.3, DARK, skip=("+z",))
                box(glow, cx - 0.18, cx + 0.18, cy - 0.18, cy + 0.18, z - 0.2, z + 0.15, "F23333")
    return base.build("DECO_ParkStop_lanestuds", parent=root), glow.build("DECO_ParkStop_glow_warn", parent=root)

# ---------------------------------------------------------------- fuel: islands, canopy, price sign
def build_fuel(root):
    glow = MB()
    for i, (cx, cy) in enumerate(FUEL_ISLANDS):
        mb = MB()
        # the raised island, a yellow curb course and a concrete top
        box(mb, cx - FUEL_HL, cx + FUEL_HL, cy - FUEL_HW, cy + FUEL_HW, 0.0, 0.22, YELLOW, top="B9B8B0", skip=("-z",))
        for px in (cx - 5.5 + 2.75, cx, cx + 5.5 - 2.75):
            if abs(px - cx) < 0.01: px = cx
            # a pump: plinth, body, head, a red band, hose loops on both sides
            box(mb, px - 0.55, px + 0.55, cy - 0.42, cy + 0.42, 0.22, 0.38, CONC_D, skip=("-z",))
            box(mb, px - 0.45, px + 0.45, cy - 0.32, cy + 0.32, 0.38, 2.0, "E6E6EA", skip=("-z", "+z"))
            box(mb, px - 0.5, px + 0.5, cy - 0.36, cy + 0.36, 2.0, 2.45, RED, top=STEEL_LT, skip=("-z",))
            for side in (1, -1):
                fy = cy + side * 0.34
                mb.face([(px - 0.3, fy, 1.15), (px + 0.3, fy, 1.15), (px + 0.3, fy, 1.75), (px - 0.3, fy, 1.75)], DARK, hint=(0, side, 0))
                g = cy + side * 0.36
                glow.face([(px - 0.24, g, 1.3), (px + 0.24, g, 1.3), (px + 0.24, g, 1.68), (px - 0.24, g, 1.68)], "4D99FF", hint=(0, side, 0))
                g2 = cy + side * 0.38
                glow.face([(px - 0.35, g2, 2.12), (px + 0.35, g2, 2.12), (px + 0.35, g2, 2.32), (px - 0.35, g2, 2.32)], WARM2, hint=(0, side, 0))
                beam(mb, (px + 0.46, cy + side * 0.2, 1.8), (px + 0.62, cy + side * 0.5, 0.9), 0.04, DARK)
                beam(mb, (px + 0.62, cy + side * 0.5, 0.9), (px + 0.5, cy + side * 0.34, 0.5), 0.04, DARK)
                box(mb, px + 0.46, px + 0.52, cy + side * 0.2 - 0.05, cy + side * 0.2 + 0.05, 1.4, 1.62, YELLOW)
        # bollards at the ends, a bin, a squeegee bucket
        for bx in (cx - FUEL_HL + 0.4, cx + FUEL_HL - 0.4):
            for by in (cy - 0.7, cy + 0.7):
                cylinder(mb, bx, by, 0.1, 0.22, 1.1, 8, YELLOW, top=DARK)
        cylinder(mb, cx - 6.9, cy, 0.24, 0.22, 0.95, 10, "337342", top=DARK)
        mb.build("SOLID_ParkStopFuelIsland_%d" % (i + 1), parent=root)
    # the canopy's posts stand on the islands
    posts = MB()
    for x, y in CANOPY_POSTS:
        cylinder(posts, x, y, 0.28, 0.22, CANOPY[4], 12, STEEL_LT)
        cylinder(posts, x, y, 0.36, 0.22, 0.9, 12, RED, top=RED)
    p = posts.build("SOLID_ParkStopCanopy_posts", parent=root)

    x0, x1, y0, y1, z0, z1 = CANOPY
    roof = MB()
    box(roof, x0, x1, y0, y1, z0, z1 - 0.5, "E6E6EA", skip=("+x", "-x", "+y", "-y", "+z"))
    # a red and white fascia all round, 12 cm proud, bands not overlapping
    F = 0.12
    box(roof, x0 - F, x1 + F, y0 - F, y1 + F, z1 - 0.5, z1, RED, top="8E949B")
    box(roof, x0 - F, x1 + F, y0 - F, y1 + F, z0 - 0.05, z0, STEEL_LT, top=None, skip=("+z",))
    for fx, a, b in ((x0 - F * 0.5, y0, y1), (x1 + F * 0.5, y0, y1)):
        roof.face([(fx, a, z0), (fx, b, z0), (fx, b, z1 - 0.5), (fx, a, z1 - 0.5)], WHITE, hint=(-1 if fx < x0 else 1, 0, 0))
    for fy in (y0 - F * 0.5, y1 + F * 0.5):
        roof.face([(x0, fy, z0), (x1, fy, z0), (x1, fy, z1 - 0.5), (x0, fy, z1 - 0.5)], WHITE, hint=(0, -1 if fy < y0 else 1, 0))
    # roof gear
    for rx in (35.0, 53.0):
        box(roof, rx - 1.2, rx + 1.2, -24.0, -20.0, z1, z1 + 0.5, STEEL, skip=("-z",))
    # the lit soffit panels, the name on the long sides
    sign_roof = roof
    gl2 = MB()
    gx = [31.0, 44.0, 57.0]
    for x in gx:
        for y in (-37.0, -28.0, -16.0, -7.0):
            gl2.face([(x - 3.0, y - 0.7, z0 - 0.08), (x + 3.0, y - 0.7, z0 - 0.08), (x + 3.0, y + 0.7, z0 - 0.08), (x - 3.0, y + 0.7, z0 - 0.08)], COLD, hint=DOWN)
    # the name on a panel on the roof, each long side
    s = "YAKIT"
    px = 0.2
    w = text_w(s, px)
    mid = (x0 + x1) / 2
    for fy0, fy1, side, ux in ((y0, y0 + 0.3, -1, 1), (y1 - 0.3, y1, 1, -1)):
        box(sign_roof, mid - 3.6, mid + 3.6, fy0, fy1, z1, z1 + 1.7, RED, top=STEEL_DK, skip=("-z",))
        fy = (fy0 if side < 0 else fy1) + side * 0.03
        text(gl2, s, (mid - ux * w / 2, fy, z1 + 0.15), (ux, 0, 0), (0, 0, 1), px, (0, side, 0), WARM2)
    c = roof.build("DECO_ParkStopCanopy", parent=root)
    g2 = gl2.build("DECO_ParkStop_glow_canopy", parent=root)

    # the price totem
    tot = MB()
    sx, sy = PRICE_SIGN
    box(tot, sx - 0.8, sx + 0.8, sy - 0.4, sy + 0.4, 0.0, 7.2, BLUE, top=STEEL_DK, skip=("-z",))
    t = tot.build("SOLID_ParkStopPriceSign", parent=root)
    for i, (label, cz) in enumerate((("95", 5.4), ("92", 3.9), ("20", 2.4))):
        for side, ux in ((-1, 1), (1, -1)):
            fy = sy + side * 0.42
            glow.face([(sx - 0.65, fy, cz - 0.55), (sx + 0.65, fy, cz - 0.55), (sx + 0.65, fy, cz + 0.55), (sx - 0.65, fy, cz + 0.55)], DARK, hint=(0, side, 0))
            fy2 = sy + side * 0.45
            pxl = 0.09
            w = text_w(label, pxl)
            text(glow, label, (sx - ux * w / 2, fy2, cz - 0.32), (ux, 0, 0), (0, 0, 1), pxl, (0, side, 0), ("F23333", "FFA81F", "22E6FF")[i])
    g = glow.build("DECO_ParkStop_glow_pumps", parent=root)
    k = 1
    for x in (31.0, 57.0):
        for y in (-32.0, -14.0):
            mk("MK_CANOPY_%d" % k, (x, y, 5.6), parent=root)
            k += 1
    return p, c, g2, t, g

# ---------------------------------------------------------------- the diner (ParkStopDiner)
def diner_outline():
    x0, x1, y0, y1 = DINER
    ym, r = (y0 + y1) / 2, (y1 - y0) / 2
    pts = []
    n = 6
    for i in range(n + 1):   # the east end, a half round
        a = -math.pi / 2 + math.pi * i / n
        pts.append((x1 - r + r * math.cos(a), ym + r * math.sin(a)))
    for i in range(n + 1):   # the west end
        a = math.pi / 2 + math.pi * i / n
        pts.append((x0 + r + r * math.cos(a), ym + r * math.sin(a)))
    return pts

def build_diner(root):
    mb, glow, word, under = MB(), MB(), MB(), MB()
    P = diner_outline()
    # bands round the whole building: red skirt, chrome, dark windows, chrome top with a neon line above
    prism(mb, P, 0.0, 0.8, "A82A22")
    prism(mb, P, 0.8, 3.1, "3B4F60")
    prism(mb, P, 3.1, 4.3, STEEL_LT)
    ins = offset_loop(P, -0.35)
    prism(mb, ins, 4.3, 4.65, RED, top="55555B", bottom=STEEL_DK)
    x0, x1, y0, y1 = DINER
    # the front's window frames (posts proud of the glass) and warm lit panes between them
    xs = [x0 + 8.0 + i * 3.5 for i in range(9)]
    door = len(xs) // 2
    for i, x in enumerate(xs):
        box(mb, x - 0.1, x + 0.1, y0 - 0.06, y0 + 0.01, 0.8, 3.1, STEEL_LT, skip=("+y", "+z", "-z"))
    fy = y0 - 0.03
    for i in range(len(xs) - 1):
        a, b = xs[i] + 0.15, xs[i + 1] - 0.15
        if i == door - 1:   # the door bay: a double door instead
            continue
        glow.face([(a, fy, 1.0), (b, fy, 1.0), (b, fy, 2.95), (a, fy, 2.95)], WARM, hint=(0, -1, 0))
        # people's silhouettes / booths inside: dark blocks on the pane, a little proud
        bx = a + (b - a) * 0.5
        mb.face([(bx - 0.75, fy - 0.01, 1.0), (bx + 0.75, fy - 0.01, 1.0), (bx + 0.75, fy - 0.01, 1.45), (bx - 0.75, fy - 0.01, 1.45)], "5E3419", hint=(0, -1, 0))
    a, b = xs[door - 1] + 0.15, xs[door] - 0.15
    m = (a + b) / 2
    for u, v in ((a, m - 0.04), (m + 0.04, b)):
        glow.face([(u, fy, 0.05), (v, fy, 0.05), (v, fy, 2.9), (u, fy, 2.9)], WARM2, hint=(0, -1, 0))
    # the entrance's little marquee on two thin columns
    mz = (m - 2.4, m + 2.4, y0 - 3.0, y0 - 0.02, 3.2, 3.5)
    box(mb, mz[0], mz[1], mz[2], mz[3], mz[4], mz[5], RED, top=STEEL_DK)
    for cx in (mz[0] + 0.2, mz[1] - 0.2):
        cylinder(mb, cx, mz[2] + 0.2, 0.08, 0.14, mz[4], 8, STEEL_LT)
    glow.face([(m - 2.1, y0 - 2.8, 3.18), (m + 2.1, y0 - 2.8, 3.18), (m + 2.1, y0 - 0.3, 3.18), (m - 2.1, y0 - 0.3, 3.18)], WARM2, hint=DOWN)
    mk("MK_NEON_1", (m, y0 - 1.5, 2.8), parent=root)
    # a pink neon line round the chrome (front half only, off the wall)
    nz0, nz1 = 3.58, 3.72
    ny = y0 - 0.05
    under.face([(x0 + 8.0, ny, nz0), (x1 - 8.0, ny, nz0), (x1 - 8.0, ny, nz1), (x0 + 8.0, ny, nz1)], MAGENTA, hint=(0, -1, 0))
    # the roof sign: a steel frame, LOKANTA in neon, its cyan frame tube, 24 SAAT under it
    fx0, fx1, fy0 = -13.0, 13.0, 41.4
    for x in (fx0 + 0.6, 0.0, fx1 - 0.6):
        box(mb, x - 0.15, x + 0.15, fy0 + 0.1, fy0 + 0.4, 4.65, 8.9, STEEL_DK, skip=("-z", "+z"))
    box(mb, fx0, fx1, fy0, fy0 + 0.1, 5.0, 9.0, "26262E", top=STEEL_DK, skip=("-z",))
    s = "LOKANTA"
    px = 0.42
    w = text_w(s, px)
    fz = fy0 - 0.03
    text(word, s, (-w / 2, fz, 6.2), (1, 0, 0), (0, 0, 1), px, (0, -1, 0), MAGENTA)
    s2 = "24 SAAT"
    px2 = 0.13
    w2 = text_w(s2, px2)
    text(under, s2, (-w2 / 2, fz, 5.2), (1, 0, 0), (0, 0, 1), px2, (0, -1, 0), WARM)
    t, zb, zt = 0.09, 5.1, 8.9
    ax0, ax1 = fx0 + 0.25, fx1 - 0.25
    fz2 = fz - 0.005
    under.face([(ax0, fz2, zb), (ax1, fz2, zb), (ax1, fz2, zb + t), (ax0, fz2, zb + t)], CYAN, hint=(0, -1, 0))
    under.face([(ax0, fz2, zt - t), (ax1, fz2, zt - t), (ax1, fz2, zt), (ax0, fz2, zt)], CYAN, hint=(0, -1, 0))
    under.face([(ax0, fz2, zb + t), (ax0 + t, fz2, zb + t), (ax0 + t, fz2, zt - t), (ax0, fz2, zt - t)], CYAN, hint=(0, -1, 0))
    under.face([(ax1 - t, fz2, zb + t), (ax1, fz2, zb + t), (ax1, fz2, zt - t), (ax1 - t, fz2, zt - t)], CYAN, hint=(0, -1, 0))
    # roof gear: fans and a chimney
    for x in (-17.0, 17.0):
        box(mb, x - 1.2, x + 1.2, 44.0, 47.0, 4.65, 5.5, STEEL, top=STEEL_DK, skip=("-z",))
    cylinder(mb, 0.0, 47.0, 0.4, 4.65, 7.0, 10, STEEL_DK, top=DARK)
    d = mb.build("SOLID_ParkStopDiner", parent=root)
    w_ = word.build("DECO_ParkStop_glow_neonword", parent=root)
    u_ = under.build("DECO_ParkStop_glow_neonsteady", parent=root)
    g_ = glow.build("DECO_ParkStop_glow_windows", parent=root)

    # the sidewalk with its sloped lip, benches, planters; an arrow that chases towards the door on a post
    wk = MB()
    wx0, wx1, wy0, wy1 = WALK
    h, lip = 0.14, 0.3
    wk.face([(wx0, wy0 - lip, 0.0), (wx1, wy0 - lip, 0.0), (wx1, wy0, h), (wx0, wy0, h)], CURB, hint=UP)
    wk.face([(wx0, wy0, h), (wx1, wy0, h), (wx1, wy1, h), (wx0, wy1, h)], "C8C7C0", hint=UP)
    for x in (wx0, wx1):
        s_ = -1 if x == wx0 else 1
        wk.face([(x, wy0 - lip, 0), (x, wy0, h), (x, wy1, h), (x, wy1, 0)], CONC_D, hint=(s_, 0, 0))
    s_ = wk.build("SOLID_ParkStop_sidewalk", parent=root)
    deco = MB()
    for x in (-18.0, -13.0, 13.0, 18.0):
        box(deco, x - 0.9, x + 0.9, 36.5, 36.9, 0.14, 0.55, "6E4A2A", skip=("-z",))
        box(deco, x - 0.9, x + 0.9, 36.9, 37.0, 0.55, 0.95, "6E4A2A", skip=("-z",))
    for x in (-15.5, 15.5):
        box(deco, x - 0.6, x + 0.6, 36.3, 37.3, 0.14, 0.6, CONC_D, top="3A7A3A", skip=("-z",))
        cylinder(deco, x, 36.8, 0.42, 0.6, 1.4, 8, "3A7A3A", top="4A8A42")
    dd = deco.build("DECO_ParkStop_dinerdeco", parent=root)
    # three chevrons on a post east of the door side: chase in Unity
    for k in range(3):
        a = MB()
        ax = 25.2 + 0.0
        az = 4.2 - k * 1.05
        fy = 36.36
        a.face([(ax - 0.5, fy, az + 0.5), (ax, fy, az), (ax + 0.5, fy, az + 0.5), (ax + 0.5, fy, az + 0.8), (ax, fy, az + 0.3), (ax - 0.5, fy, az + 0.8)], "FF591A", hint=(0, -1, 0))
        a.build("DECO_ParkStop_glow_arrow_%d" % (k + 1), parent=root)
    ap = MB()
    box(ap, 25.1, 25.3, 36.45, 36.65, 0.0, 5.3, STEEL_DK, skip=("-z",))
    box(ap, 24.4, 26.0, 36.38, 36.44, 1.0, 5.2, "26262E")
    a2 = ap.build("DECO_ParkStop_arrowpost", parent=root)
    return d, w_, u_, g_, s_, dd, a2

# ---------------------------------------------------------------- lamp masts (inside: solid; on the wall's outside: arm over it)
def mast_top(mb, glow, x, y, h, dirs):
    for dx, dy in dirs:
        beam(mb, (x + dx * 0.1, y + dy * 0.1, h - 0.15), (x + dx * 1.8, y + dy * 1.8, h), 0.1, STEEL_DK)
        cx, cy = x + dx * 2.1, y + dy * 2.1
        box(mb, cx - 0.42, cx + 0.42, cy - 0.22, cy + 0.22, h - 0.04, h + 0.1, STEEL_DK)
        glow.face([(cx - 0.34, cy - 0.16, h - 0.06), (cx + 0.34, cy - 0.16, h - 0.06), (cx + 0.34, cy + 0.16, h - 0.06), (cx - 0.34, cy + 0.16, h - 0.06)], WARM, hint=DOWN)

def build_masts(root):
    inner, outer, glow = MB(), MB(), MB()
    k = 1
    for x, y in MASTS:
        h = 8.5 if abs(y - 35.6) > 1 else 5.5
        z0 = 0.0 if abs(y - 35.6) > 1 else 0.14
        cylinder(inner, x, y, 0.2, z0, h, 8, STEEL_DK, top=STEEL_DK)
        dirs = ((1, 0), (-1, 0)) if y < 0 else ((0, -1),)
        mast_top(inner, glow, x, y, h, dirs)
        mk("MK_LAMP_%d" % k, (x, y, h - 0.7), parent=root)
        k += 1
    # outside the wall, arm reaching in: a lamp every 28 m along the long walls, 20 along the short
    def out_mast(x, y, dx, dy):
        nonlocal k
        cylinder(outer, x, y, 0.2, -0.25, 9.0, 8, STEEL_DK, top=STEEL_DK)
        mast_top(outer, glow, x, y, 9.0, ((dx, dy),))
        mk("MK_LAMP_%d" % k, (x + dx * 2.1, y + dy * 2.1, 8.4), parent=root)
        k += 1
    for x in (-56.0, -28.0, 0.0, 28.0, 56.0):
        out_mast(x, -YW - 1.3, 0, 1)
    for x in (-60.0, 44.0, 66.0):
        out_mast(x, YW + 1.3, 0, -1)
    for y in (-26.0, -6.0, 26.0):
        out_mast(XW + 1.3, y, -1, 0)
        out_mast(-XW - 1.3, y, 1, 0)
    return inner.build("SOLID_ParkStop_masts", parent=root), outer.build("DECO_ParkStop_outmasts", parent=root), glow.build("DECO_ParkStop_glow_masts", parent=root)

# ---------------------------------------------------------------- planted islands and trees
def tree_crown(mb, cx, cy, z, h, r, cols):
    n = 8
    rings = [(z, r * 0.55), (z + h * 0.28, r), (z + h * 0.6, r * 0.75)]
    for i, (zz, rr) in enumerate(rings):
        pts = circle(n, rr, cx, cy, i * 0.3)
        nxt = rings[i + 1] if i + 1 < len(rings) else None
        ptn = circle(n, nxt[1], cx, cy, (i + 1) * 0.3) if nxt else None
        for k in range(n):
            j = (k + 1) % n
            if ptn:
                mb.face([(pts[k][0], pts[k][1], zz), (pts[j][0], pts[j][1], zz), (ptn[j][0], ptn[j][1], nxt[0]), (ptn[k][0], ptn[k][1], nxt[0])], cols[(k + i) % len(cols)], away=(cx, cy, zz + h * 0.1))
            else:
                mb.face([(pts[k][0], pts[k][1], zz), (pts[j][0], pts[j][1], zz), (cx, cy, z + h)], cols[(k + i) % len(cols)], away=(cx, cy, zz))
    mb.face([(x, y, z) for x, y in circle(n, r * 0.55, cx, cy, 0.0)], cols[0], hint=DOWN)

def build_islands(root):
    mb = MB()
    trunks = MB()
    idx = 1
    for x0, x1, y0, y1 in ISLES:
        h, l = 0.14, 0.35
        o = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
        i = [(x0 + l, y0 + l), (x1 - l, y0 + l), (x1 - l, y1 - l), (x0 + l, y1 - l)]
        for a in range(4):
            b = (a + 1) % 4
            mb.face([(o[a][0], o[a][1], 0), (o[b][0], o[b][1], 0), (i[b][0], i[b][1], h), (i[a][0], i[a][1], h)], CURB, hint=UP)
        mb.face([(p[0], p[1], h) for p in i], GRASS, hint=UP)
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        for ty in (cy - 3.2, cy + 3.2):
            cylinder(trunks, cx, ty, 0.2, h, 2.4, 6, "5E4A36")
            c = MB()
            tree_crown(c, 0, 0, 0, 5.0, 2.1, ("4A8442", "3A7A3A", "2F6A32"))
            c.build("DECO_ParkStop_crown_%d" % idx, loc=(cx, ty, 2.2), parent=root)
            idx += 1
    return mb.build("SOLID_ParkStop_islands", parent=root), trunks.build("SOLID_ParkStop_trunks", parent=root)

# ---------------------------------------------------------------- the world outside
def build_lane_road(root):
    mb = MB()
    for sign in (1, -1):
        a, b = sorted((sign * (XW + 1.0), sign * TUNNEL_END))
        mb.face([(a, LANE_LO, 0), (b, LANE_LO, 0), (b, LANE_HI, 0), (a, LANE_HI, 0)], C_LANE, hint=UP)
        for y, s_ in ((LANE_LO, -1), (LANE_HI, 1)):
            mb.face([(a, y, -0.25), (b, y, -0.25), (b, y, 0), (a, y, 0)], CONC_D, hint=(0, s_, 0))
    paint = MB()
    for sign in (1, -1):
        a, b = sorted((sign * (XW + 1.0), sign * PORTAL_X))
        for y in (LANE_LO + 0.2, LANE_HI - 0.2):
            strip(paint, (a, y), (b, y), 0.18, LINE_Z, YELLOW)
    return mb.build("DECO_ParkStop_laneroad", parent=root), paint.build("DECO_ParkStop_lanepaint", parent=root)

def build_portals(root):
    mb = MB()
    TOP, FR_H = 9.0, 6.0
    y0, y1 = LANE_LO - 0.6, LANE_HI + 0.6
    SIDE_LEN = 100.0
    for sign in (1, -1):
        p, e = sign * PORTAL_X, sign * (TUNNEL_END + 26.0)
        # the embankment: blocks either side of the mouth and over it, the crest falling away to the ground behind
        for ya, yb, z0 in ((y0 - SIDE_LEN, y0, -0.25), (y1, y1 + SIDE_LEN, -0.25), (y0, y1, FR_H)):
            mb.face([(p, ya, z0), (p, yb, z0), (p, yb, TOP), (p, ya, TOP)], "4C7A38", hint=(-sign, 0, 0))
            mb.face([(p, ya, TOP), (p, yb, TOP), (e, yb, -0.25), (e, ya, -0.25)], "3F7A3A", hint=UP)
        for ya, sn in ((y0 - SIDE_LEN, -1), (y1 + SIDE_LEN, 1)):
            mb.face([(p, ya, -0.25), (p, ya, TOP), (e, ya, -0.25)], "3F7A3A", hint=(0, sn, 0))
        # the concrete frame, 40 cm proud
        fx0, fx1 = sorted((p, p - sign * 0.4))
        box(mb, fx0, fx1, y0 - 0.7, y0, -0.25, FR_H + 0.7, CONC, skip=("-z", "+x" if sign < 0 else "-x"))
        box(mb, fx0, fx1, y1, y1 + 0.7, -0.25, FR_H + 0.7, CONC, skip=("-z", "+x" if sign < 0 else "-x"))
        box(mb, fx0, fx1, y0, y1, FR_H, FR_H + 0.7, CONC, top=CONC_D, skip=("+x" if sign < 0 else "-x",))
        # inside: dark walls, roof and back, seen from the lot
        a, b = sorted((p, sign * TUNNEL_END))
        mb.face([(a, y0, 0), (b, y0, 0), (b, y0, FR_H), (a, y0, FR_H)], DARK, hint=(0, 1, 0))
        mb.face([(a, y1, 0), (b, y1, 0), (b, y1, FR_H), (a, y1, FR_H)], DARK, hint=(0, -1, 0))
        mb.face([(a, y0, FR_H), (b, y0, FR_H), (b, y1, FR_H), (a, y1, FR_H)], DARK, hint=DOWN)
        be = sign * TUNNEL_END
        mb.face([(be, y0, 0), (be, y1, 0), (be, y1, FR_H), (be, y0, FR_H)], DARK, hint=(-sign, 0, 0))
    return mb.build("DECO_ParkStop_portals", parent=root)

def build_terrain(root):
    mb = MB()
    mb.face([(x, y, -0.25) for x, y in circle(64, 1100.0)], "3F4D33", hint=UP)
    return mb.build("DECO_ParkStop_env_terrain", parent=root)

def build_outside(root):
    """Hedges, poplars, a field fence and telegraph poles round the wall."""
    mb = MB()
    # poplars along the south and north
    for i in range(34):
        x = -170.0 + i * 10.3 + RND.uniform(-1.5, 1.5)
        for y, keep in ((-66.0 + RND.uniform(-3, 3), True), (69.0 + RND.uniform(-3, 3), abs(x) > 8)):
            if not keep or (abs(x) > PORTAL_X - 8): continue
            h = RND.uniform(8.0, 13.0)
            cylinder(mb, x, y, 0.25, -0.25, 2.5, 6, "5E4A36")
            tree_crown(mb, x, y, 2.0, h, RND.uniform(1.6, 2.3), ("2E5C29", "3A7A3A", "335C29"))
    # hedge blocks just outside the long walls
    x = -80.0
    while x < 80.0:
        l = RND.uniform(5.0, 9.0)
        h = RND.uniform(1.6, 2.6)
        box(mb, x, x + l - 0.4, -60.5, -57.5, -0.25, h, "2F4A2B", top="3B5A35", skip=("-z",))
        if abs(x - 44) > 7:
            box(mb, x, x + l - 0.4, 57.5, 60.5, -0.25, h, "2F4A2B", top="3B5A35", skip=("-z",))
        x += l
    # telegraph poles on the far south field
    for i in range(14):
        x = -300.0 + i * 46.0
        beam(mb, (x, -130.0, -0.25), (x, -130.0, 9.0), 0.22, "5E4A36")
        beam(mb, (x - 1.0, -130.0, 8.4), (x + 1.0, -130.0, 8.4), 0.12, "5E4A36")
        if i < 13:
            beam(mb, (x, -130.0, 8.5), (x + 46.0, -130.0, 8.5), 0.03, DARK)
    # fields: long coloured strips on the ground, 5 cm over the terrain, kept apart
    for i, (x0, x1, y0, y1, c) in enumerate(((-420, -180, -300, -160, "4C4729"), (-160, 60, -300, -160, "8E7F4C"), (80, 340, -300, -160, "3F7A3A"),
                                             (-420, -200, 180, 340, "8E7F4C"), (220, 460, 180, 340, "4C4729"))):
        mb.face([(x0, y0, -0.2), (x1, y0, -0.2), (x1, y1, -0.2), (x0, y1, -0.2)], c, hint=UP)
    return mb.build("DECO_ParkStop_outside", parent=root)

HW_Y0, HW_Y1, HW_Z = 118.0, 134.0, 4.5

def build_highway(root):
    """The motorway the stop serves, along the north: an embankment, guard rails, light masts, cars going by (each its own object)."""
    mb, glow = MB(), MB()
    X = 1000.0
    a, b = HW_Y0, HW_Y1
    mb.face([(-X, a, HW_Z), (X, a, HW_Z), (X, b, HW_Z), (-X, b, HW_Z)], "33333B", hint=UP)
    mb.face([(-X, a - 7.0, -0.25), (X, a - 7.0, -0.25), (X, a, HW_Z), (-X, a, HW_Z)], "4C7A38", hint=UP)
    mb.face([(-X, b, HW_Z), (X, b, HW_Z), (X, b + 7.0, -0.25), (-X, b + 7.0, -0.25)], "4C7A38", hint=UP)
    # the median and rails
    box(mb, -X, X, (a + b) / 2 - 0.3, (a + b) / 2 + 0.3, HW_Z, HW_Z + 0.8, CONC, skip=("-z", "+x", "-x"))
    box(mb, -X, X, a - 0.1, a + 0.1, HW_Z + 0.5, HW_Z + 0.8, STEEL, skip=("+x", "-x"))
    x = -480.0
    while x <= 480.0:
        y = (a + b) / 2
        cylinder(mb, x, y, 0.2, HW_Z + 0.8, HW_Z + 10.0, 6, STEEL_DK, top=STEEL_DK)
        for side in (1, -1):
            box(glow, x - 0.5, x + 0.5, y + side * 2.0 - 0.2, y + side * 2.0 + 0.2, HW_Z + 9.9, HW_Z + 10.1, WARM)
            beam(mb, (x, y, HW_Z + 10.0), (x, y + side * 2.0, HW_Z + 10.0), 0.1, STEEL_DK)
        x += 60.0
    o = mb.build("DECO_ParkStop_highway", parent=root)
    g = glow.build("DECO_ParkStop_glow_highway", parent=root)
    # the cars and trucks: body plus lamps (the glow material leaves dark colours dark)
    cols = ["7A8FA0", "CC1F1A", "E6E6EA", "24579A", "2A2A2E", "D9B226"]
    n = 0
    for lane, (y, d) in enumerate(((a + 3.0, -1), (a + 6.4, -1), (b - 6.4, 1), (b - 3.0, 1))):
        for k in range(4):
            n += 1
            c = MB()
            big = (n % 5 == 0)
            L_, W_, H_ = (14.0, 2.6, 3.8) if big else (4.4, 1.9, 1.5)
            col = cols[n % len(cols)]
            box(c, -L_ / 2, L_ / 2, -W_ / 2, W_ / 2, 0.3, H_, col, top=col)
            fx = d * (L_ / 2 + 0.03)
            rx = -d * (L_ / 2 + 0.03)
            for s_ in (1, -1):
                c.face([(fx, s_ * W_ * 0.35 - 0.18, 0.6), (fx, s_ * W_ * 0.35 + 0.18, 0.6), (fx, s_ * W_ * 0.35 + 0.18, 0.9), (fx, s_ * W_ * 0.35 - 0.18, 0.9)], WARM2, hint=(d, 0, 0))
                c.face([(rx, s_ * W_ * 0.35 - 0.18, 0.6), (rx, s_ * W_ * 0.35 + 0.18, 0.6), (rx, s_ * W_ * 0.35 + 0.18, 0.9), (rx, s_ * W_ * 0.35 - 0.18, 0.9)], "F23333", hint=(-d, 0, 0))
            x0 = -800.0 + (k * 400.0) + lane * 130.0
            c.build("DECO_ParkStop_glow_hw%s_%d" % ("P" if d > 0 else "N", n), loc=(x0, y, HW_Z), parent=root)
    return o, g

def build_pylon(root):
    """The tall sign just outside the north wall: DİNLENME TESİSİ, a spinning P on top."""
    mb, glow = MB(), MB()
    x, y = 44.0, 62.0
    for dx in (-4.5, 4.5):
        box(mb, x + dx - 0.35, x + dx + 0.35, y - 0.35, y + 0.35, -0.25, 22.0, BLUE, top=STEEL_DK, skip=("-z",))
    box(mb, x - 8.0, x + 8.0, y - 0.25, y + 0.25, 16.0, 21.5, "172438", top=STEEL_DK)
    px = 0.2
    s1, s2 = "DİNLENME", "TESİSİ"
    fy = y - 0.28
    for s, z in ((s1, 19.0), (s2, 17.0)):
        w = text_w(s, px)
        text(glow, s, (x - w / 2, fy, z), (1, 0, 0), (0, 0, 1), px, (0, -1, 0), WARM2)
    box(mb, x - 8.0, x + 8.0, y - 0.25, y + 0.25, 12.0, 15.2, "172438", top=STEEL_DK)
    s = "LOKANTA"
    w = text_w(s, 0.14)
    text(glow, s, (x - w / 2, fy, 13.0), (1, 0, 0), (0, 0, 1), 0.14, (0, -1, 0), MAGENTA)
    o = mb.build("DECO_ParkStop_pylon", parent=root)
    g = glow.build("DECO_ParkStop_glow_pylon", parent=root)
    # the spinning box, its own object, turned about its origin
    sp = MB()
    box(sp, -1.8, 1.8, -1.8, 1.8, 0.0, 3.6, "1F47B8", top=STEEL_DK, skip=())
    for k, (nx, ny, u) in enumerate(((0, -1, (1, 0, 0)), (1, 0, (0, 1, 0)), (0, 1, (-1, 0, 0)), (-1, 0, (0, -1, 0)))):
        f = 1.83
        o_ = (nx * f - u[0] * 1.2, ny * f - u[1] * 1.2, 0.5)
        text(sp, "P", o_, u, (0, 0, 1), 0.4, (nx, ny, 0), WARM)
    sp.build("DECO_ParkStop_glow_spin", loc=(x, y, 22.0), parent=root)
    return o, g

# ---------------------------------------------------------------- hills and the dusk sky (a dome, as Gökdelen Tepesi's)
SUN_EL, SUN_YAW = 9.0, -30.0        # Unity sun Euler (9, -30, 0)
SUN_DIR = (math.sin(math.radians(SUN_YAW)), math.cos(math.radians(SUN_YAW)))
SKY_R = 1150.0
GRAD = ["FFE9A8", "FFD933", "FF8A1F", "FF591A", "D9453A", "F0B8C0", "9A7FD6", "7A4FC9", "5A4A7A", "40335A", "24204F"]

def build_hills(root):
    mb = MB()
    for r, col, top, hmin, hmax in ((960.0, "5A4A7A", "5A4A7A", 60.0, 130.0), (720.0, "40335A", "40335A", 25.0, 70.0)):
        n = 72
        pts = circle(n, r)
        hs = []
        for i in range(n):
            a = 2 * math.pi * i / n
            hs.append(hmin + (hmax - hmin) * (0.5 + 0.3 * math.sin(a * 3 + r) + 0.2 * math.sin(a * 7 + r * 0.3)))
        for i in range(n):
            j = (i + 1) % n
            mb.face([(pts[i][0], pts[i][1], -0.25), (pts[j][0], pts[j][1], -0.25), (pts[j][0], pts[j][1], hs[j]), (pts[i][0], pts[i][1], hs[i])], col, hint=(-pts[i][0], -pts[i][1], 0))
    return mb.build("DECO_ParkStop_env_hills", parent=root)

def build_sky(root):
    mb = MB()
    na = 48
    bands = [(-20, -6, None), (-6, -2, None), (-2, 0, 3), (0, 2, 1), (2, 5, 2), (5, 9, 3), (9, 14, 4), (14, 20, 5), (20, 28, 6), (28, 38, 7), (38, 50, 8), (50, 65, 9), (65, 90, 10)]
    sun_az = math.atan2(SUN_DIR[1], SUN_DIR[0])
    def P(az, el):
        e = math.radians(el)
        return (SKY_R * math.cos(e) * math.cos(az), SKY_R * math.cos(e) * math.sin(az), SKY_R * math.sin(e))
    for e0, e1, base in bands:
        for i in range(na):
            a0, a1 = 2 * math.pi * i / na, 2 * math.pi * (i + 1) / na
            am = (a0 + a1) / 2
            shift = int(round(3.0 * (1.0 - math.cos(am - sun_az)) / 2.0))
            col = "40335A" if base is None else GRAD[min(len(GRAD) - 1, base + shift)]
            pts = [P(a0, e0), P(a1, e0), P(a1, e1), P(a0, e1)]
            if e1 == 90:
                pts = [P(a0, e0), P(a1, e0), (0, 0, SKY_R)]
            c = sum((Vector(p) for p in pts), Vector()) / len(pts)
            mb.face(pts, col, hint=tuple(-c))
    sky = mb.build("DECO_ParkStop_env_sky", parent=root)
    sun = MB()
    e = math.radians(SUN_EL)
    d = Vector((SUN_DIR[0] * math.cos(e), SUN_DIR[1] * math.cos(e), math.sin(e)))
    c = d * (SKY_R - 20.0)
    u = Vector((-SUN_DIR[1], SUN_DIR[0], 0)).normalized()
    w = d.cross(u).normalized()
    pts = [c + u * (50.0 * math.cos(2 * math.pi * i / 24)) + w * (50.0 * math.sin(2 * math.pi * i / 24)) for i in range(24)]
    sun.face(pts, "FFE9A8", hint=tuple(-d))
    return sky, sun.build("DECO_ParkStop_glow_sun", parent=root)

# ---------------------------------------------------------------- markers
def build_markers(root):
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    for i, (x, y, ix, iy) in enumerate(BAYS):
        mk("MK_BAY_%03d" % (i + 1), (x, y, 0.0), rotz_deg=face_dir_deg(ix, iy), parent=root)
    for i, (x, y, dx, dy) in enumerate(SPAWNS):
        mk("MK_SPAWN_%02d" % (i + 1), (x, y, 0.6), rotz_deg=face_dir_deg(dx, dy), parent=root)
    mk("MK_LANE_IN", (TRUCK_RUN, LANE_Y, 0.0), rotz_deg=face_dir_deg(-1, 0), parent=root)
    mk("MK_LANE_OUT", (-TRUCK_RUN, LANE_Y, 0.0), rotz_deg=face_dir_deg(-1, 0), parent=root)
    a, t = 1, 1
    for x, y, kind in PARKED:
        name = "MK_PARKED_%d" % a if kind == "T" else "MK_PARKEDT_%d" % t
        if kind == "T": a += 1
        else: t += 1
        mk(name, (x, y, 0.0), rotz_deg=face_dir_deg(PARK_DIR[0], PARK_DIR[1]), parent=root)
    k = 2
    for x in (-10.0, 10.0):
        mk("MK_NEON_%d" % k, (x, 35.4, 3.4), parent=root)
        k += 1

# ---------------------------------------------------------------- the truck: tractor + box trailer or tank (3 x 16 x 4)
WHEEL_R = 0.52

def build_wheels(root, name):
    for i, y in enumerate((-6.3, -2.8, 3.9, 5.2, 6.5)):
        w = MB()
        n = 12
        for side in (1, -1):
            xi, xo = (0.95, 1.42) if side > 0 else (-1.42, -0.95)
            ring = [(WHEEL_R * math.cos(2 * math.pi * k / n), WHEEL_R * math.sin(2 * math.pi * k / n)) for k in range(n)]
            hub = [(0.26 * math.cos(2 * math.pi * k / n), 0.26 * math.sin(2 * math.pi * k / n)) for k in range(n)]
            for k in range(n):
                j = (k + 1) % n
                a, b = ring[k], ring[j]
                w.face([(xi, a[0], a[1]), (xo, a[0], a[1]), (xo, b[0], b[1]), (xi, b[0], b[1])], "1A1A1C", away=(0.0 + (xi + xo) / 2, 0, 0))
            xf = xo if side > 0 else xi
            for k in range(n):
                j = (k + 1) % n
                w.face([(xf, ring[k][0], ring[k][1]), (xf, ring[j][0], ring[j][1]), (xf, hub[j][0], hub[j][1]), (xf, hub[k][0], hub[k][1])], "2A2A2E", hint=(side, 0, 0))
            xh = xf + side * 0.01
            w.face([(xh, h[0], h[1]) for h in hub], "9AA0A8", hint=(side, 0, 0))
            for b_ in range(4):
                a_ = b_ * math.pi / 2 + 0.3
                by, bz = 0.15 * math.cos(a_), 0.15 * math.sin(a_)
                box(w, *sorted((xh, xh + side * 0.02)), by - 0.03, by + 0.03, bz - 0.03, bz + 0.03, "2A2A2E", skip=("-x" if side > 0 else "+x",))
        w.build("DECO_%s_wheel_%d" % (name, i + 1), loc=(0, y, WHEEL_R), parent=root)

def build_tractor(mb, glow, paint, paint2):
    # frame rails from nose to tail (both sides), crossmembers
    for x in (-0.55, 0.55):
        box(mb, x - 0.08, x + 0.08, -7.7, 7.6, 0.72, 0.98, "2A2A2E")
    # cab: x +-1.28, y -7.85..-4.1, z 1.0..3.75, a raked windscreen
    cx = 1.28
    y0, y1, z0, zb, zt = -7.85, -4.1, 1.0, 2.35, 3.72
    rake = 0.35
    # sides
    for s in (1, -1):
        x = s * cx
        mb.face([(x, y0, z0), (x, y1, z0), (x, y1, zt), (x, y0 + rake, zt), (x, y0, zb)], paint, hint=(s, 0, 0))
    mb.face([(-cx, y1, z0), (cx, y1, z0), (cx, y1, zt), (-cx, y1, zt)], paint, hint=(0, 1, 0))
    mb.face([(-cx, y0, z0), (cx, y0, z0), (cx, y0, zb), (-cx, y0, zb)], paint, hint=(0, -1, 0))
    mb.face([(-cx, y0, zb), (cx, y0, zb), (cx, y0 + rake, zt), (-cx, y0 + rake, zt)], "3B4F60", hint=(0, -1, 0.3))
    mb.face([(-cx, y0 + rake, zt), (cx, y0 + rake, zt), (cx, y1, zt), (-cx, y1, zt)], paint2, hint=UP)
    mb.face([(-cx, y0, z0), (cx, y0, z0), (cx, y1, z0), (-cx, y1, z0)], DARK, hint=DOWN)
    # roof fairing up to z 3.97
    box(mb, -1.15, 1.15, y0 + 1.1, y1 - 0.2, zt, 3.97, paint2, top=paint2, skip=("-z",))
    # grille, slats, bumper, step, mirrors, sun visor
    fy = y0 - 0.02
    mb.face([(-0.9, fy, 1.2), (0.9, fy, 1.2), (0.9, fy, 2.2), (-0.9, fy, 2.2)], "2A2A2E", hint=(0, -1, 0))
    for z in (1.35, 1.6, 1.85, 2.1):
        fy2 = fy - 0.01
        mb.face([(-0.85, fy2, z), (0.85, fy2, z), (0.85, fy2, z + 0.06), (-0.85, fy2, z + 0.06)], STEEL_LT, hint=(0, -1, 0))
    box(mb, -1.3, 1.3, -8.0, y0 - 0.01, 0.55, 1.05, "3A3C41", top=STEEL_DK)
    for s in (1, -1):
        gx0, gx1 = sorted((s * 1.03, s * 0.65))
        glow.face([(gx0, y0 - 0.045, 1.25), (gx1, y0 - 0.045, 1.25), (gx1, y0 - 0.045, 1.55), (gx0, y0 - 0.045, 1.55)], WARM2, hint=(0, -1, 0))
        x = s * (cx + 0.01)
        mb.face([(x, -7.2, 2.4), (x, -5.6, 2.4), (x, -5.6, 3.3), (x, -7.0, 3.3)], "3B4F60", hint=(s, 0, 0))
        mb.face([(x, -5.3, 1.1), (x, -4.2, 1.1), (x, -4.2, 2.2), (x, -5.3, 2.2)], paint2, hint=(s, 0, 0))
        # the mirror's arm to x = +-1.5
        ax = s * 1.29
        beam(mb, (ax, -7.0, 3.2), (s * 1.44, -7.0, 3.1), 0.04, DARK)
        mx0, mx1 = sorted((s * 1.4, s * 1.5))
        box(mb, mx0, mx1, -7.1, -6.92, 2.65, 3.2, DARK)
        # fuel tank and side step
        tx0, tx1 = sorted((s * 0.7, s * 1.25))
        box(mb, tx0, tx1, -4.05, -3.2, 0.5, 1.1, STEEL_LT)
        # front fenders
        fx0, fx1 = sorted((s * 0.92, s * 1.45))
        box(mb, fx0, fx1, -6.95, -5.65, 1.1, 1.18, paint2, skip=())
    # sleeping cab's marker lights over the windscreen
    for x in (-0.7, -0.35, 0.0, 0.35, 0.7):
        box(glow, x - 0.08, x + 0.08, y0 + 0.28, y0 + 0.36, zt + 0.0, zt + 0.08, "FFA81F", skip=("-z",))
    # exhaust stacks behind the cab
    for s in (1, -1):
        cylinder(mb, s * 1.05, -3.95, 0.09, 1.0, 3.96, 8, STEEL_LT, top=DARK)
    # the fifth wheel and rear fenders
    box(mb, -0.7, 0.7, -3.3, -2.3, 0.98, 1.22, "3A3C41", skip=("-z",))
    for s in (1, -1):
        fx0, fx1 = sorted((s * 0.9, s * 1.45))
        box(mb, fx0, fx1, -3.45, -2.1, 1.12, 1.2, DARK)

def finish_truck(root, mb, glow, name):
    mb.build("DECO_%s_body" % name, parent=root)
    glow.build("DECO_%s_glow" % name, parent=root)
    build_wheels(root, name)

def truck_tail(mb, glow, y):
    """Under-run bar, tail lamps."""
    box(mb, -1.3, 1.3, y - 0.12, y - 0.02, 0.5, 0.72, RED)
    for s in (1, -1):
        gx0, gx1 = sorted((s * 1.28, s * 0.75))
        glow.face([(gx0, y, 1.3), (gx1, y, 1.3), (gx1, y, 1.52), (gx0, y, 1.52)], "F23333", hint=(0, 1, 0))

def build_box_truck():
    L.new_scene()
    root = mk("ParkStopTruck_root", (0, 0, 0), display="PLAIN_AXES", size=1.0)
    mb, glow = MB(), MB()
    build_tractor(mb, glow, "CC1F1A", "A6402F")
    # the trailer: x +-1.49, y -3.0..7.97, z 1.25..4.0
    X, Y0, Y1, Z0, Z1 = 1.49, -3.0, 7.97, 1.25, 4.0
    box(mb, -X, X, Y0, Y1, Z0, Z1, "E6E6EA", top="CCCCD1")
    # side bands (1 cm proud), the words, side guards, rear doors
    for s in (1, -1):
        x = s * (X + 0.01)
        mb.face([(x, Y0 + 0.2, 1.5), (x, Y1 - 0.2, 1.5), (x, Y1 - 0.2, 1.85), (x, Y0 + 0.2, 1.85)], "CC1F1A", hint=(s, 0, 0))
        mb.face([(x, Y0 + 0.2, 3.5), (x, Y1 - 0.2, 3.5), (x, Y1 - 0.2, 3.72), (x, Y0 + 0.2, 3.72)], "24579A", hint=(s, 0, 0))
        xg0, xg1 = sorted((s * 1.3, s * 1.34))
        box(mb, xg0, xg1, 0.3, 3.2, 0.72, 1.25, STEEL_DK, skip=("+z",))
        xt = s * (X + 0.012)
        s_txt = "TIR"
        px = 0.2
        w = text_w(s_txt, px)
        # the reading direction seen from that side
        u = (0, s, 0)
        o = (xt, 2.5 - s * w / 2, 2.0)
        text(mb, s_txt, o, u, (0, 0, 1), px, (s, 0, 0), "24579A")
    fy = Y1 + 0.01
    mb.face([(-1.4, fy, 1.32), (-0.03, fy, 1.32), (-0.03, fy, 3.93), (-1.4, fy, 3.93)], "D9D9D3", hint=(0, 1, 0))
    mb.face([(0.03, fy, 1.32), (1.4, fy, 1.32), (1.4, fy, 3.93), (0.03, fy, 3.93)], "D0CFC8", hint=(0, 1, 0))
    truck_tail(mb, glow, Y1 + 0.03)
    # landing gear
    for s in (1, -1):
        box(mb, s * 1.0 - 0.06, s * 1.0 + 0.06, 0.9, 1.02, 0.25, 1.25, STEEL_DK, skip=("+z",))
    finish_truck(root, mb, glow, "ParkStopTruck")
    return root

def build_tanker():
    L.new_scene()
    root = mk("ParkStopTanker_root", (0, 0, 0), display="PLAIN_AXES", size=1.0)
    mb, glow = MB(), MB()
    build_tractor(mb, glow, "24579A", "2F4468")
    # the tank: elliptical section, dished ends, along y
    n = 16
    rx, rz, cz = 1.45, 1.22, 2.5
    Y0, Y1 = -2.7, 7.6
    ring = [(rx * math.cos(2 * math.pi * k / n + math.pi / n), cz + rz * math.sin(2 * math.pi * k / n + math.pi / n)) for k in range(n)]
    for k in range(n):
        j = (k + 1) % n
        mb.face([(ring[k][0], Y0, ring[k][1]), (ring[j][0], Y0, ring[j][1]), (ring[j][0], Y1, ring[j][1]), (ring[k][0], Y1, ring[k][1])],
                ("C9CDD2", "B6BDC4")[k % 2], away=(0, (Y0 + Y1) / 2, cz))
        mb.face([(ring[k][0], Y1, ring[k][1]), (ring[j][0], Y1, ring[j][1]), (0, Y1 + 0.35, cz)], "9AA0A8", away=(0, Y1 - 1, cz))
        mb.face([(ring[k][0], Y0, ring[k][1]), (ring[j][0], Y0, ring[j][1]), (0, Y0 - 0.25, cz)], "9AA0A8", away=(0, Y0 + 1, cz))
    # hoops, walkway and hatches up to z = 4
    for y in (-1.2, 1.5, 4.2, 6.6):
        rr = [(x * 1.012, cz + (z - cz) * 1.012) for x, z in ring]
        for k in range(n):
            j = (k + 1) % n
            mb.face([(rr[k][0], y, rr[k][1]), (rr[j][0], y, rr[j][1]), (rr[j][0], y + 0.1, rr[j][1]), (rr[k][0], y + 0.1, rr[k][1])], "24579A", away=(0, y + 0.05, cz))
    box(mb, -0.3, 0.3, Y0 + 0.5, Y1 - 0.5, 3.74, 3.8, STEEL_DK)
    for y in (0.0, 2.8, 5.6):
        cylinder(mb, 0, y, 0.32, 3.8, 3.97, 10, STEEL_LT, top=STEEL)
    for s in (1, -1):
        for y in (Y0 + 0.5, Y1 - 0.5):
            box(mb, s * 0.3 - 0.02, s * 0.3 + 0.02, y - 0.02, y + 0.02, 3.8, 4.0, STEEL_LT)
    # the saddle, cradle, hazard plate, under-run
    box(mb, -0.8, 0.8, 2.3, 7.6, 1.0, 1.32, "3A3C41", skip=("-z",))
    box(mb, -0.8, 0.8, -2.6, -1.8, 1.22, 1.45, "3A3C41", skip=("-z",))
    truck_tail(mb, glow, 7.97)
    box(mb, -1.3, 1.3, 7.6, 7.95, 1.0, 1.7, DARK)
    fy = 7.975
    mb.face([(-0.25, fy, 2.3), (0.25, fy, 2.3), (0.25, fy, 2.8), (-0.25, fy, 2.8)], "FFA81F", hint=(0, 1, 0))
    for s in (1, -1):
        box(mb, s * 1.0 - 0.06, s * 1.0 + 0.06, 0.9, 1.02, 0.25, 1.3, STEEL_DK, skip=("+z",))
    finish_truck(root, mb, glow, "ParkStopTanker")
    return root

# ---------------------------------------------------------------- export, checks
def export_fbx(path):
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')

def bbox():
    lo = [1e9] * 3
    hi = [-1e9] * 3
    for o in bpy.data.objects:
        if o.type != "MESH": continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            for i in range(3):
                lo[i], hi[i] = min(lo[i], w[i]), max(hi[i], w[i])
    return [round(hi[i] - lo[i], 3) for i in range(3)], [round(v, 3) for v in lo], [round(v, 3) for v in hi]

def build_scene():
    L.new_scene()
    root = mk("ARENA_ParkStop", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    build_floor(root); build_paint(root); build_bay_parts(root)
    build_walls(root); build_gates(root); build_warn_lamps(root)
    build_fuel(root); build_diner(root); build_masts(root); build_islands(root)
    build_lane_road(root); build_portals(root); build_terrain(root); build_outside(root)
    build_highway(root); build_pylon(root); build_hills(root); build_sky(root)
    build_markers(root)
    assert not L._P["new"], "palette untouched"
    bpy.context.view_layer.update()
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    per, total = L.stats()
    export_fbx(os.path.join(ART, "ParkStop.fbx"))
    big = {k: v for k, v in per.items() if v > 1500} if isinstance(per, dict) else {}
    return dict(tris=total, big_objects=big)

def main():
    plan_bays()
    plan_spawns()
    rep = dict(plan=verify_plan())
    rep["scene"] = build_scene()
    for name, fn, file in (("truck", build_box_truck, "ParkStopTruck.fbx"), ("tanker", build_tanker, "ParkStopTanker.fbx")):
        fn()
        assert not L._P["new"], "palette untouched"
        bpy.context.view_layer.update()
        size, lo, hi = bbox()
        per, total = L.stats()
        rep[name] = dict(raw=size, want=[3.0, 16.0, 4.0], lo=lo, hi=hi, tris=total)
        export_fbx(os.path.join(ART, file))
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("PARKSTOP", json.dumps(rep))

main()
