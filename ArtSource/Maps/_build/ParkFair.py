# Lunapark (PARK USTASI): a fairground's car park at night, bays in rings round a kiosk.
# A fairground train laps a round track between the rings (Blender counter-clockwise), timed in Unity by ParkFairRig
# Exports:
#   Assets/_Game/Art/Arenas/ParkFair.fbx        the whole scene: field, fence, kiosk, booths, track, rides, skyline, markers
#   Assets/_Game/Art/Arenas/ParkFairLoco.fbx    the engine, 2.2 x 4.6 x 3.3, nose at Unity +Z (Blender -Y)
#   Assets/_Game/Art/Arenas/ParkFairWagon.fbx   an open carriage under a striped canopy, 2.2 x 4.6 x 2.9
#
# Blender (x, y, z) is Unity (-x, z, -y) about the origin (lot middle, floor height)
# Unity reads everything from markers and names:
#   MK_BAY_nnn        a bay's middle on the floor, local -Y (Unity forward) pointing into it
#   MK_SPAWN_nn       a start, local -Y its heading
#   MK_TRACK_C/A/B    the track's middle, and the rail line's points at 0 and a quarter lap on (the train runs A to B)
#   MK_CROSS_n        where a spoke road crosses the track; MK_WARN_n its red light
#   MK_WHEEL          the big wheel's hub, local -Y its axle; MK_CAROUSEL the carousel's middle
#   MK_LAMP_n (lanterns), MK_STRING_n (under the outer bulb strings), MK_FENCE_n (fence globes), MK_PINK_n, MK_CYAN_n, MK_GOLD_n (ride and booth light)
#   ROAD_ParkFair_floor                 the field (CarParty/ParkFair Ground)
#   DECO_ParkFair_bulbs_*               chasing bulbs (CarParty/ParkFair Bulbs), DECO_ParkFair_glow_* steady light
#   DECO_ParkFair_cloth_*               tent cloth (CarParty/ParkFair Cloth)
#   DECO_ParkFair_wheel*, _gondola_nn   turn about MK_WHEEL; DECO_ParkFair_*carousel* about MK_CAROUSEL
#
# usage: blender -b --factory-startup --python ArtSource/Maps/_build/ParkFair.py
import sys, os, math, random, json

BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy
from mathutils import Vector
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

ART = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "ParkFair_report.json")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "ParkFair.blend")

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

def snapped_rgb(hexstr):
    return L._cellpx(*_snap_cell_of(hexstr))[:3]

UP, DOWN = (0, 0, 1), (0, 0, -1)
RND = random.Random(4747)
PI = math.pi

# rings from the middle out: kiosk island, bays, roundabout, bays, track, bays, ring road, bays, verge
R_ISLAND = 6.0
RINGS = [6.0, 12.6, 20.6, 26.6, 33.0, 39.0, 47.0, 53.0, 56.0]
BAND = ["grass", "gravel", "grass", "ballast", "grass", "gravel", "grass", "verge"]
SPOKES = [0.0, 90.0, 180.0, 270.0]        # roads from the roundabout to the fence, 8 m wide
SPOKE_HALF = 4.0
NQ = 16
TRACK_R, GAUGE = 29.8, 1.2
TRAIN_HALF_W, CAR_LEN, CAR_GAP = 1.1, 4.6, 0.6
FENCE_N, FENCE_R, FENCE_H, FENCE_T = 32, 54.2, 2.8, 0.25
BAY_W, BAY_D = 3.2, 6.0
LINE_Z, EDGE_Z = 0.02, 0.03
MAST_TOP = 12.5
POLE_R, POLE_H = 27.2, 7.8
WHEEL_HUB, WHEEL_R, WHEEL_HALF = (0.0, 88.0, 26.0), 21.0, 1.2
CAROUSEL, CAROUSEL_R = (72.0, 0.0, 1.5), 8.0

GRASS = ["3F7A3A", "4A8442"]
GRAVEL = ["8E8D86", "9A9A94"]
BALLAST = ["5A5F66", "6B6B70"]
VERGE = ["4C4729", "5E4A36"]
WHITE, CREAM, RED, RED_D, BLUE, NAVY = "F2F2ED", "F0E6C8", "CC1F1A", "A82A22", "24579A", "172438"
YELLOW, GOLD, TEAL, GREEN_P = "F5CC1A", "D9B226", "2A8C8C", "337342"
WOOD, WOOD_D, WOOD_L, STONE = "6E4A2A", "5E3419", "8E7F4C", "B0AFA8"
STEEL, STEEL_LT, STEEL_DK, DARK = "8F979F", "C9CDD2", "5A5F66", "1F1F24"
WARM, WARM2, PINK, CYAN, ORANGE, LAMP_RED, SKYBLUE, MAGENTA = "FFE27A", "FFF2BF", "F2268C", "22E6FF", "FF591A", "F23333", "4D99FF", "FF2BD6"
BULBS = [WARM, PINK, CYAN, WARM2, ORANGE, SKYBLUE]
TREES = ["2E5C29", "335C29", "2F6A32"]

def pol(r, deg, z=None):
    a = math.radians(deg)
    return (r * math.cos(a), r * math.sin(a)) if z is None else (r * math.cos(a), r * math.sin(a), z)

def lnorm(a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    l = math.hypot(dx, dy)
    return (-dy / l, dx / l)

def circle(n, r, cx=0.0, cy=0.0, a0=0.0):
    return [(cx + r * math.cos(a0 + 2 * PI * i / n), cy + r * math.sin(a0 + 2 * PI * i / n)) for i in range(n)]

class Frame:
    """An MB seen from a turned, moved frame: local (a, b, z), a along the given angle. Takes every helper below and MB.box (chamfered)."""
    def __init__(self, mb, cx=0.0, cy=0.0, deg=0.0, cz=0.0):
        self.mb, self.cx, self.cy, self.cz = mb, cx, cy, cz
        self.ca, self.sa = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    def T(self, p):
        return (self.cx + self.ca * p[0] - self.sa * p[1], self.cy + self.sa * p[0] + self.ca * p[1], self.cz + p[2])
    def D(self, v):
        return (self.ca * v[0] - self.sa * v[1], self.sa * v[0] + self.ca * v[1], v[2])
    def face(self, pts, color, hint=None, away=None):
        return self.mb.face([self.T(p) for p in pts], color, hint=None if hint is None else self.D(hint), away=None if away is None else self.T(away))
    def box(self, *a, **k):
        return MB.box(self, *a, **k)
    _chamfered_box = MB._chamfered_box

def box(mb, x0, x1, y0, y1, z0, z1, col, top=None, skip=()):
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    if "+z" not in skip: mb.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col, away=c)
    if "-z" not in skip: mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], col, away=c)
    if "+x" not in skip: mb.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], col, away=c)
    if "-x" not in skip: mb.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], col, away=c)
    if "+y" not in skip: mb.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], col, away=c)
    if "-y" not in skip: mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], col, away=c)

def prism(mb, poly, z0, z1, col, top=None, bottom=None, cols=None):
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], cols[i % len(cols)] if cols else col, hint=(b[1] - a[1], -(b[0] - a[0]), 0))
    if top: mb.face([(x, y, z1) for x, y in poly], top, hint=UP)
    if bottom: mb.face([(x, y, z0) for x, y in poly], bottom, hint=DOWN)

def cylinder(mb, cx, cy, r, z0, z1, n, col, top=None, bottom=None, cols=None):
    prism(mb, circle(n, r, cx, cy, PI / n), z0, z1, col, top=top, bottom=bottom, cols=cols)

def frustum(mb, cx, cy, r0, r1, z0, z1, n, col, top=None, cols=None):
    A, B = circle(n, r0, cx, cy, PI / n), circle(n, r1, cx, cy, PI / n)
    for i in range(n):
        j = (i + 1) % n
        mb.face([(A[i][0], A[i][1], z0), (A[j][0], A[j][1], z0), (B[j][0], B[j][1], z1), (B[i][0], B[i][1], z1)], cols[i % len(cols)] if cols else col, away=(cx, cy, (z0 + z1) / 2))
    if top: mb.face([(x, y, z1) for x, y in B], top, hint=UP)

def rod(mb, p0, p1, t, col, n=4, caps=False):
    p0, p1 = Vector(p0), Vector(p1)
    d = (p1 - p0).normalized()
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((1, 0, 0))
    u = d.cross(ref).normalized()
    v = d.cross(u).normalized()
    r = t / 2
    ring = [(math.cos(2 * PI * (k + 0.5) / n), math.sin(2 * PI * (k + 0.5) / n)) for k in range(n)]
    A = [p0 + (u * a + v * b) * r for a, b in ring]
    B = [p1 + (u * a + v * b) * r for a, b in ring]
    mid = (p0 + p1) / 2
    for i in range(n):
        j = (i + 1) % n
        mb.face([tuple(A[i]), tuple(A[j]), tuple(B[j]), tuple(B[i])], col, away=tuple(mid))
    if caps:
        mb.face([tuple(p) for p in A], col, hint=tuple(-d))
        mb.face([tuple(p) for p in B], col, hint=tuple(d))

def strip(mb, a, b, w, z, col):
    nx, ny = lnorm(a, b)
    h = w / 2
    mb.face([(a[0] + nx * h, a[1] + ny * h, z), (b[0] + nx * h, b[1] + ny * h, z), (b[0] - nx * h, b[1] - ny * h, z), (a[0] - nx * h, a[1] - ny * h, z)], col, hint=UP)

def bulb(mb, c, r, h, col):
    ring = [(c[0] + r * math.cos(a), c[1] + r * math.sin(a), c[2]) for a in (0, PI / 2, PI, 3 * PI / 2)]
    top, bot = (c[0], c[1], c[2] + h * 0.4), (c[0], c[1], c[2] - h * 0.6)
    for i in range(4):
        j = (i + 1) % 4
        mb.face([ring[i], ring[j], top], col, away=c)
        mb.face([ring[i], ring[j], bot], col, away=c)

def tent_roof(mb, cx, cy, r, z0, z1, n, cols, drop=0.0, a0=0.0, valance=None):
    """A striped cone, panels in turn; drop: scallops hanging from the eave."""
    E = circle(n, r, cx, cy, a0)
    for i in range(n):
        j = (i + 1) % n
        a, b = (E[i][0], E[i][1], z0), (E[j][0], E[j][1], z0)
        mb.face([a, b, (cx, cy, z1)], cols[i % len(cols)], away=(cx, cy, z0 - 1.0))
        if drop > 0:
            m = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
            q0 = (a[0] + (m[0] - a[0]) * 0.5, a[1] + (m[1] - a[1]) * 0.5, z0 - drop * 0.8)
            q1 = (b[0] + (m[0] - b[0]) * 0.5, b[1] + (m[1] - b[1]) * 0.5, z0 - drop * 0.8)
            vc = (valance or cols)[(i + 1) % len(valance or cols)]
            mb.face([a, b, q1, (m[0], m[1], z0 - drop), q0], vc, hint=(m[0] - cx, m[1] - cy, 0))

def pennant(mb, x, y, z, deg, col, l=1.3, h=0.6):
    a = math.radians(deg)
    for s in (1, -1):
        mb.face([(x, y, z), (x, y, z - h), (x + l * math.cos(a), y + l * math.sin(a), z - h / 2)], col, hint=(-s * math.sin(a), s * math.cos(a), 0))

def tree_crown(mb, cx, cy, z, h, r, cols, n=6):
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

# ---------------------------------------------------------------- plan

BAYS = []          # x, y, into x, into y
BAY_RING = []

def plan_bays():
    BAYS.clear(); BAY_RING.clear()
    def add(r_mid, deg, inward, ring):
        x, y = pol(r_mid, deg)
        ux, uy = math.cos(math.radians(deg)), math.sin(math.radians(deg))
        s = -1.0 if inward else 1.0
        BAYS.append((x, y, s * ux, s * uy))
        BAY_RING.append(ring)
    # round the kiosk, nose to it
    for k in range(12):
        add(9.6, 15.0 + 30.0 * k, True, 1)
    for q in range(4):
        c = 45.0 + 90.0 * q
        # off the roundabout, nose to the track
        for i in range(7): add(23.6, c + (i - 3) * 9.0, False, 2)
        # off the ring road, nose to the track
        for i in range(13): add(36.0, c + (i - 6) * 5.7, True, 3)
        # off the ring road, nose to the fence
        for i in range(19): add(50.0, c + (i - 9) * 4.0, False, 4)

def right_of(ix, iy):
    return (iy, -ix)

SPAWNS = []
def plan_spawns():
    SPAWNS.clear()
    # eight on the roundabout, opposite pairs first, then four on the ring road's junctions
    for k in (0, 4, 2, 6, 1, 5, 3, 7):
        deg = 22.5 + 45.0 * k
        x, y = pol(16.6, deg)
        SPAWNS.append((x, y, -math.sin(math.radians(deg)), math.cos(math.radians(deg))))
    for deg in SPOKES:
        x, y = pol(43.0, deg)
        SPAWNS.append((x, y, -math.sin(math.radians(deg)), math.cos(math.radians(deg))))

POLE_DEGS = [45.0 + 90.0 * q + d for q in range(4) for d in (-27.0, 0.0, 27.0)]
CROSS_POSTS = []   # axis, along, lateral, facing sign along the axis
for _s in SPOKES:
    CROSS_POSTS.append((_s, 26.9, -4.6, -1))
    CROSS_POSTS.append((_s, 32.2, 4.5, 1))
BOOTH = (49.2, 52.6, 2.2)            # along from, to, half width: at the east and west stubs' ends
CART_AT, CART_R = 50.6, 1.5          # the south stub's candy cart
TOWER = (52.3, 54.1, 4.3, 6.1)       # the north gate's towers: along from, to, lateral from, to

def spoke_pt(deg, along, lat):
    a = math.radians(deg)
    return (along * math.cos(a) - lat * math.sin(a), along * math.sin(a) + lat * math.cos(a))

def solids():
    """Circles standing in for everything a car cannot drive through: x, y, r, name."""
    out = [(0.0, 0.0, R_ISLAND, "island")]
    for d in POLE_DEGS:
        x, y = pol(POLE_R, d)
        out.append((x, y, 0.25, "pole"))
    for s, al, lat, _ in CROSS_POSTS:
        x, y = spoke_pt(s, al, lat)
        out.append((x, y, 0.2, "crosspost"))
    def rect(s, a0, a1, b0, b1, name):
        n, m = max(2, int((a1 - a0) / 0.8) + 1), max(2, int((b1 - b0) / 0.8) + 1)
        for i in range(n):
            for j in range(m):
                x, y = spoke_pt(s, a0 + (a1 - a0) * i / (n - 1), b0 + (b1 - b0) * j / (m - 1))
                out.append((x, y, 0.45, name))
    rect(0.0, BOOTH[0], BOOTH[1], -BOOTH[2], BOOTH[2], "booth")
    rect(180.0, BOOTH[0], BOOTH[1], -BOOTH[2], BOOTH[2], "booth")
    x, y = spoke_pt(270.0, CART_AT, 0.0)
    out.append((x, y, CART_R, "cart"))
    for sgn in (1, -1):
        b0, b1 = sorted((sgn * TOWER[2], sgn * TOWER[3]))
        rect(90.0, TOWER[0], TOWER[1], b0, b1, "tower")
    return out

def bay_corners(b, grow=0.0):
    x, y, ix, iy = b
    rx, ry = right_of(ix, iy)
    return [(x + ix * a * (BAY_D / 2 + grow) + rx * c * (BAY_W / 2 + grow), y + iy * a * (BAY_D / 2 + grow) + ry * c * (BAY_W / 2 + grow))
            for a, c in ((1, 1), (1, -1), (-1, -1), (-1, 1))]

def rects_overlap(A, B):
    for P in (A, B):
        for i in range(4):
            nx, ny = lnorm(P[i], P[(i + 1) % 4])
            a = [p[0] * nx + p[1] * ny for p in A]
            b = [p[0] * nx + p[1] * ny for p in B]
            if max(a) <= min(b) + 1e-9 or max(b) <= min(a) + 1e-9:
                return False
    return True

def verify_plan():
    errors = []
    S = solids()
    wall_in = FENCE_R * math.cos(PI / FENCE_N)
    track_lo, track_hi = TRACK_R - TRAIN_HALF_W - 0.5, math.hypot(TRACK_R + TRAIN_HALF_W, CAR_LEN / 2) + 0.5
    min_solid, min_track, min_wall, min_pair = 1e9, 1e9, 1e9, 1e9
    corners = [bay_corners(b) for b in BAYS]
    shrunk = [bay_corners(b, -0.01) for b in BAYS]
    for i, b in enumerate(BAYS):
        rx, ry = right_of(b[2], b[3])
        pts = []
        for a in (-1, -0.5, 0, 0.5, 1):
            for c in (-1, -0.5, 0, 0.5, 1):
                pts.append((b[0] + b[2] * a * BAY_D / 2 + rx * c * BAY_W / 2, b[1] + b[3] * a * BAY_D / 2 + ry * c * BAY_W / 2))
        for p in pts:
            r = math.hypot(*p)
            min_wall = min(min_wall, wall_in - r)
            if r > wall_in - 0.3: errors.append("bay %d outside the fence" % (i + 1))
            d = min(abs(r - track_lo), abs(r - track_hi)) if not (track_lo < r < track_hi) else -1.0
            min_track = min(min_track, d)
            if d < 0: errors.append("bay %d on the track" % (i + 1))
            for sx, sy, sr, name in S:
                d = math.hypot(p[0] - sx, p[1] - sy) - sr
                min_solid = min(min_solid, d)
                if d < 0.05: errors.append("bay %d hits %s" % (i + 1, name))
        ax, ay = b[0] - b[2] * 8, b[1] - b[3] * 8
        ar = math.hypot(ax, ay)
        if not (RINGS[1] + 1.0 <= ar <= RINGS[2] - 1.0 or RINGS[5] + 1.0 <= ar <= RINGS[6] - 1.0): errors.append("bay %d aisle not on a road (%.1f)" % (i + 1, ar))
        for sx, sy, sr, name in S:
            if math.hypot(ax - sx, ay - sy) < sr + 1.0: errors.append("bay %d aisle blocked by %s" % (i + 1, name))
    for i in range(len(BAYS)):
        for j in range(i + 1, len(BAYS)):
            if math.hypot(BAYS[i][0] - BAYS[j][0], BAYS[i][1] - BAYS[j][1]) > 8.0: continue
            if rects_overlap(shrunk[i], shrunk[j]): errors.append("bays %d %d overlap" % (i + 1, j + 1))
            min_pair = min(min_pair, min(math.hypot(p[0] - q[0], p[1] - q[1]) for p in corners[i] for q in corners[j]))
    spawn_bay, spawn_solid = 1e9, 1e9
    for i, s in enumerate(SPAWNS):
        r = math.hypot(s[0], s[1])
        if r > wall_in - 4.0: errors.append("spawn %d outside" % i)
        if track_lo - 3.0 < r < track_hi + 3.0: errors.append("spawn %d by the track" % i)
        for sx, sy, sr, name in S:
            d = math.hypot(s[0] - sx, s[1] - sy) - sr
            spawn_solid = min(spawn_solid, d)
            if d < 3.0: errors.append("spawn %d near %s" % (i, name))
        for b in BAYS:
            al, ac = abs((s[0] - b[0]) * b[2] + (s[1] - b[1]) * b[3]), abs((s[0] - b[0]) * b[3] - (s[1] - b[1]) * b[2])
            spawn_bay = min(spawn_bay, max(al - BAY_D / 2, ac - BAY_W / 2))
            if al < BAY_D / 2 + 1 and ac < BAY_W / 2 + 1: errors.append("spawn %d in a bay" % i)
        for t in SPAWNS[i + 1:]:
            if math.hypot(s[0] - t[0], s[1] - t[1]) < 6.5: errors.append("spawns too close %s %s" % (s, t))
    solid_track = 1e9
    for sx, sy, sr, name in S:
        r = math.hypot(sx, sy)
        if name == "island": continue
        d = min(abs(r - (TRACK_R - TRAIN_HALF_W)), abs(r - math.hypot(TRACK_R + TRAIN_HALF_W, CAR_LEN / 2))) - sr
        if TRACK_R - TRAIN_HALF_W < r < math.hypot(TRACK_R + TRAIN_HALF_W, CAR_LEN / 2): d = -1.0
        solid_track = min(solid_track, d)
        if d < 0.3: errors.append("%s in the train's way (%.2f)" % (name, d))
    if errors:
        raise RuntimeError("layout: " + "; ".join(errors[:12]) + " (%d)" % len(errors))
    per_ring = {str(k): BAY_RING.count(k) for k in (1, 2, 3, 4)}
    return dict(bays=len(BAYS), bays_per_ring=per_ring, spawns=len(SPAWNS), bay_to_solid_min=round(min_solid, 3), bay_to_train_min=round(min_track + 0.5, 3),
                bay_to_fence_min=round(min_wall, 3), bay_to_bay_min=round(min_pair, 3), spawn_to_bay_min=round(spawn_bay, 3),
                spawn_to_solid_min=round(spawn_solid, 3), solid_to_train_min=round(solid_track, 3))

# ---------------------------------------------------------------- the field

def ring_degs(r, q):
    h = math.degrees(math.asin(SPOKE_HALF / r))
    a0, a1 = 90.0 * q + h, 90.0 * (q + 1) - h
    return [a0 + (a1 - a0) * i / NQ for i in range(NQ + 1)]

def ring_pts(r, q):
    return [pol(r, a) for a in ring_degs(r, q)]

def build_floor(root):
    mb = MB()
    cols = dict(grass=GRASS, gravel=GRAVEL, ballast=BALLAST, verge=VERGE)
    for k in range(len(RINGS) - 1):
        r0, r1 = RINGS[k], RINGS[k + 1]
        for q in range(4):
            P, Q = ring_pts(r0, q), ring_pts(r1, q)
            for i in range(NQ):
                c = cols[BAND[k]][i % 2]
                mb.face([(P[i][0], P[i][1], 0), (P[i + 1][0], P[i + 1][1], 0), (Q[i + 1][0], Q[i + 1][1], 0), (Q[i][0], Q[i][1], 0)], c, hint=UP)
            # the road through this band (the innermost ring of bays goes all round, no road)
            Pp, Qp = ring_pts(r0, (q - 1) % 4), ring_pts(r1, (q - 1) % 4)
            kind = "grass" if k == 0 else "ballast" if BAND[k] == "ballast" else "gravel"
            mb.face([(Pp[NQ][0], Pp[NQ][1], 0), (P[0][0], P[0][1], 0), (Q[0][0], Q[0][1], 0), (Qp[NQ][0], Qp[NQ][1], 0)], cols[kind][(q + k) % 2], hint=UP)
    loop = [p for q in range(4) for p in ring_pts(RINGS[0], q)]
    mb.face([(x, y, 0) for x, y in loop], GRASS[0], hint=UP)
    rim = [p for q in range(4) for p in ring_pts(RINGS[-1], q)]
    for i in range(len(rim)):
        a, b = rim[i], rim[(i + 1) % len(rim)]
        mb.face([(a[0], a[1], -0.3), (b[0], b[1], -0.3), (b[0], b[1], 0), (a[0], a[1], 0)], VERGE[1], hint=(a[0] + b[0], a[1] + b[1], 0))
    return mb.build("ROAD_ParkFair_floor", parent=root)

def build_paint(root):
    mb, edge = MB(), MB()
    for x, y, ix, iy in BAYS:
        rx, ry = right_of(ix, iy)
        for side in (1, -1):
            ox, oy = x + rx * side * BAY_W / 2, y + ry * side * BAY_W / 2
            strip(mb, (ox - ix * (BAY_D / 2 - 0.25), oy - iy * (BAY_D / 2 - 0.25)), (ox + ix * (BAY_D / 2 - 0.1), oy + iy * (BAY_D / 2 - 0.1)), 0.12, LINE_Z, WHITE)
    # the roundabout's way round: chalk chevrons
    for k in range(8):
        deg = 45.0 * k
        f = Frame(mb, *pol(16.6, deg), deg + 90.0)
        f.face([(-0.9, -0.5, LINE_Z), (-0.3, -0.5, LINE_Z), (0.6, 0.0, LINE_Z), (-0.3, 0.5, LINE_Z), (-0.9, 0.5, LINE_Z), (0.0, 0.0, LINE_Z)], WHITE, hint=UP)
    # stone edging where grass meets gravel
    def arc(r, degs):
        for i in range(len(degs) - 1):
            a, b = degs[i], degs[i + 1]
            edge.face([pol(r - 0.09, a, EDGE_Z), pol(r + 0.09, a, EDGE_Z), pol(r + 0.09, b, EDGE_Z), pol(r - 0.09, b, EDGE_Z)], STONE, hint=UP)
    arc(RINGS[1], [360.0 * i / 64 for i in range(65)])
    for q in range(4):
        for r in (RINGS[2], RINGS[5], RINGS[6]):
            arc(r, ring_degs(r, q))
    for s in SPOKES:
        for r0, r1 in ((RINGS[2], RINGS[3]), (RINGS[4], RINGS[5]), (RINGS[6], RINGS[7])):
            for lat in (SPOKE_HALF, -SPOKE_HALF):
                a0, a1 = math.sqrt(r0 * r0 - 16.0) + 0.12, math.sqrt(r1 * r1 - 16.0) - 0.12
                strip(edge, spoke_pt(s, a0, lat), spoke_pt(s, a1, lat), 0.18, EDGE_Z, STONE)
    return mb.build("DECO_ParkFair_paint", parent=root), edge.build("DECO_ParkFair_edging", parent=root)

def build_bay_parts(root):
    mb = MB()
    for i, (x, y, ix, iy) in enumerate(BAYS):
        deg = math.degrees(math.atan2(iy, ix))
        f = Frame(mb, x, y, deg)
        # a timber wheel stop, a stake at the head's right with a little roof over its lantern
        box(f, 2.38, 2.62, -0.9, 0.9, 0.0, 0.14, (WOOD, WOOD_D)[i % 2], top=WOOD_L, skip=("-z",))
        box(f, 2.81, 2.89, -1.39, -1.31, 0.0, 1.5, WOOD_D, skip=("-z", "+z"))
        cap = [(2.6, -1.6, 1.86), (3.1, -1.6, 1.86), (3.1, -1.1, 1.86), (2.6, -1.1, 1.86)]
        for k in range(4):
            f.face([cap[k], cap[(k + 1) % 4], (2.85, -1.35, 2.08)], RED_D, away=(2.85, -1.35, 1.5))
        lamp = MB()
        lf = Frame(lamp, 0, 0, deg)
        box(lf, -0.13, 0.13, -0.13, 0.13, 0.0, 0.36, WHITE, skip=("-z", "+z"))
        px, py, _ = f.T((2.85, -1.35, 0))
        lamp.build("DECO_ParkFairBayLamp_%03d" % (i + 1), loc=(px, py, 1.5), parent=root)
    return mb.build("DECO_ParkFair_bayparts", parent=root)

def fence_vertex(k, r=FENCE_R):
    return pol(r, (k + 0.5) * 360.0 / FENCE_N)

GATE_EDGE = 7      # the edge across the north spoke

def build_fence(root):
    mb, glow, bunting = MB(), MB(), MB()
    ro = FENCE_R + FENCE_T / math.cos(PI / FENCE_N)
    stripes = (CREAM, RED)
    for k in range(FENCE_N):
        a, b = fence_vertex(k), fence_vertex(k + 1)
        oa, ob = fence_vertex(k, ro), fence_vertex(k + 1, ro)
        nx, ny = lnorm(a, b)
        if (a[0] + b[0]) * nx + (a[1] + b[1]) * ny > 0: nx, ny = -nx, -ny
        hin, hout = (nx, ny, 0), (-nx, -ny, 0)
        gate = k == GATE_EDGE
        h = 1.1 if gate else FENCE_H
        m = 6
        for s in range(m):
            p0 = (a[0] + (b[0] - a[0]) * s / m, a[1] + (b[1] - a[1]) * s / m)
            p1 = (a[0] + (b[0] - a[0]) * (s + 1) / m, a[1] + (b[1] - a[1]) * (s + 1) / m)
            mb.face([(p0[0], p0[1], 0), (p1[0], p1[1], 0), (p1[0], p1[1], 0.45), (p0[0], p0[1], 0.45)], WOOD_D, hint=hin)
            mb.face([(p0[0], p0[1], 0.45), (p1[0], p1[1], 0.45), (p1[0], p1[1], h), (p0[0], p0[1], h)], NAVY if gate else stripes[(s + k) % 2], hint=hin)
        mb.face([(oa[0], oa[1], -0.3), (ob[0], ob[1], -0.3), (ob[0], ob[1], h), (oa[0], oa[1], h)], WOOD_D, hint=hout)
        mb.face([(a[0], a[1], h), (b[0], b[1], h), (ob[0], ob[1], h), (oa[0], oa[1], h)], WOOD, hint=UP)
        # a post at the corner, a globe on it
        deg = (k + 0.5) * 360.0 / FENCE_N
        f = Frame(mb, *pol(FENCE_R - 0.06, deg), deg)
        box(f, -0.17, 0.17, -0.17, 0.17, 0.0, 3.25, WOOD, skip=("-z", "+z"))
        top = [(-0.24, -0.24, 3.25), (0.24, -0.24, 3.25), (0.24, 0.24, 3.25), (-0.24, 0.24, 3.25)]
        for i in range(4):
            f.face([top[i], top[(i + 1) % 4], (0, 0, 3.55)], RED_D, away=(0, 0, 3.0))
        f.face(top, WOOD_D, hint=DOWN)
        gx, gy = pol(FENCE_R - 0.06, deg)
        bulb(glow, (gx, gy, 3.78), 0.26, 0.5, BULBS[k % len(BULBS)])
        if gate: continue
        # bunting between the posts, sagging; a globe in the middle of the run
        ia, ib = pol(FENCE_R - 0.3, deg), pol(FENCE_R - 0.3, deg + 360.0 / FENCE_N)
        n = 8
        for s in range(n):
            t0, t1 = s / n, (s + 1) / n
            def P(t):
                return (ia[0] + (ib[0] - ia[0]) * t, ia[1] + (ib[1] - ia[1]) * t, 3.15 - 0.5 * 4 * t * (1 - t))
            p0, p1 = P(t0 + 0.012), P(t1 - 0.012)
            bunting.face([p0, p1, ((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2, min(p0[2], p1[2]) - 0.62)], (RED, YELLOW, BLUE, CREAM, TEAL)[(s + k) % 5], hint=hin)
        mx, my = (ia[0] + ib[0]) / 2, (ia[1] + ib[1]) / 2
        bulb(glow, (mx, my, 2.5), 0.2, 0.42, BULBS[(k + 3) % len(BULBS)])
    return (mb.build("SOLID_ParkFair_fence", parent=root), glow.build("DECO_ParkFair_bulbs_fence", parent=root),
            bunting.build("DECO_ParkFair_bunting", parent=root))

def build_gate(root):
    solid, deco, cloth, bulbs, glow = MB(), MB(), MB(), MB(), MB()
    for sgn in (1, -1):
        f = Frame(solid, 0, 0, 90.0)
        b0, b1 = sorted((sgn * TOWER[2], sgn * TOWER[3]))
        # a striped tower: five drums one on another, the next a hand narrower so no faces share a plane
        for i in range(5):
            g = 0.0 if i % 2 == 0 else 0.05
            box(f, TOWER[0] + g, TOWER[1] - g, b0 + g, b1 - g, i * 1.5, i * 1.5 + 1.5, (CREAM, RED)[i % 2], skip=("-z", "+z") if i == 4 else ("-z",))
        f.box(TOWER[0] - 0.15, TOWER[1] + 0.15, b0 - 0.15, b1 + 0.15, 7.5, 7.8, GOLD, bottom=False, bevel=0.06)
        ca, cb = (TOWER[0] + TOWER[1]) / 2, (b0 + b1) / 2
        cx, cy, _ = f.T((ca, cb, 0))
        tent_roof(cloth, cx, cy, 1.55, 7.8, 10.6, 8, (RED, CREAM), drop=0.45, a0=PI / 8)
        rod(deco, (cx, cy, 10.5), (cx, cy, 12.4), 0.08, STEEL_LT)
        pennant(deco, cx, cy, 12.4, 200.0 if sgn > 0 else 340.0, YELLOW, 1.6, 0.7)
        bulb(bulbs, (cx, cy, 10.85), 0.3, 0.6, WARM)
        # lit slots up the tower's lot face
        for z in (2.0, 3.5, 5.0, 6.5):
            fg = Frame(glow, 0, 0, 90.0)
            fg.face([(TOWER[0] - 0.02, cb - 0.3, z - 0.45), (TOWER[0] - 0.02, cb + 0.3, z - 0.45), (TOWER[0] - 0.02, cb + 0.3, z + 0.45), (TOWER[0] - 0.02, cb - 0.3, z + 0.45)], WARM, hint=(-1, 0, 0))
    # the board between the towers: a navy band under a round-topped crest, a gold star, bulbs round its edge
    fd, fb, fg = Frame(deco, 0, 0, 90.0), Frame(bulbs, 0, 0, 90.0), Frame(glow, 0, 0, 90.0)
    a0, a1, w = 52.9, 53.5, TOWER[2]
    box(fd, a0, a1, -w, w, 5.2, 6.9, NAVY, skip=("+y", "-y"))
    n = 10
    arc = [(-w + 2 * w * i / n, 6.9 + 1.7 * math.sin(PI * i / n)) for i in range(n + 1)]
    g = 0.04
    for i in range(n):
        (y0, z0), (y1, z1) = arc[i], arc[i + 1]
        fd.face([(a0 + g, y0, 6.9), (a0 + g, y1, 6.9), (a0 + g, y1, z1), (a0 + g, y0, z0)], BLUE, hint=(-1, 0, 0))
        fd.face([(a1 - g, y0, 6.9), (a1 - g, y1, 6.9), (a1 - g, y1, z1), (a1 - g, y0, z0)], BLUE, hint=(1, 0, 0))
        fd.face([(a0 + g, y0, z0), (a0 + g, y1, z1), (a1 - g, y1, z1), (a1 - g, y0, z0)], GOLD, hint=(0, 0, 1))
        if 0 < i:
            fb.face([(a0 - 0.05, y0 - 0.16, z0 + 0.1), (a0 - 0.05, y0 + 0.16, z0 + 0.1), (a0 - 0.05, y0 + 0.16, z0 + 0.42), (a0 - 0.05, y0 - 0.16, z0 + 0.42)], BULBS[i % len(BULBS)], hint=(-1, 0, 0))
    for i in range(13):
        y = -w + 0.35 + (2 * w - 0.7) * i / 12
        for z in (5.3, 6.6):
            fb.face([(a0 - 0.03, y - 0.13, z - 0.02), (a0 - 0.03, y + 0.13, z - 0.02), (a0 - 0.03, y + 0.13, z + 0.24), (a0 - 0.03, y - 0.13, z + 0.24)], BULBS[i % len(BULBS)], hint=(-1, 0, 0))
    star = [(0.0 + (0.62 if i % 2 == 0 else 0.26) * math.sin(PI * i / 5), 6.05 + (0.62 if i % 2 == 0 else 0.26) * math.cos(PI * i / 5)) for i in range(10)]
    for i in range(10):
        (y0, z0), (y1, z1) = star[i], star[(i + 1) % 10]
        fg.face([(a0 - 0.05, 0.0, 6.05), (a0 - 0.05, y0, z0), (a0 - 0.05, y1, z1)], YELLOW, hint=(-1, 0, 0))
    # iron bars over the gate's low panel, a rail on top
    wall_in = FENCE_R * math.cos(PI / FENCE_N)
    for i in range(17):
        y = -4.0 + 8.0 * i / 16
        rod(fd, (wall_in + 0.12, y, 1.1), (wall_in + 0.12, y, 3.0 + 0.5 * math.cos(PI * y / 8.0)), 0.07, DARK)
    for sgn in (1, -1):
        for i in range(4):
            y0, y1 = sgn * i, sgn * (i + 1)
            rod(fd, (wall_in + 0.12, y0, 2.86 + 0.5 * math.cos(PI * y0 / 8.0)), (wall_in + 0.12, y1, 2.86 + 0.5 * math.cos(PI * y1 / 8.0)), 0.09, DARK)
    mk("MK_PINK_1", pol(50.5, 90.0, 4.6), parent=root)
    return (solid.build("SOLID_ParkFair_towers", parent=root), deco.build("DECO_ParkFair_gate", parent=root),
            cloth.build("DECO_ParkFair_cloth_gate", parent=root), bulbs.build("DECO_ParkFair_bulbs_gate", parent=root),
            glow.build("DECO_ParkFair_glow_gate", parent=root))

def build_island(root):
    solid, cloth, glow = MB(), MB(), MB()
    n = 24
    O, I = circle(n, R_ISLAND), circle(n, R_ISLAND - 0.32)
    for i in range(n):
        j = (i + 1) % n
        solid.face([(O[i][0], O[i][1], 0), (O[j][0], O[j][1], 0), (I[j][0], I[j][1], 0.16), (I[i][0], I[i][1], 0.16)], STONE, hint=UP)
    solid.face([(x, y, 0.16) for x, y in I], GRASS[1], hint=UP)
    # a low white railing round the lawn
    P = circle(16, 5.0)
    for i in range(16):
        j = (i + 1) % 16
        box(Frame(solid, P[i][0], P[i][1], 360.0 * i / 16), -0.05, 0.05, -0.05, 0.05, 0.16, 0.95, WHITE, skip=("-z",))
        rod(solid, (P[i][0], P[i][1], 0.82), (P[j][0], P[j][1], 0.82), 0.07, WHITE)
        rod(solid, (P[i][0], P[i][1], 0.5), (P[j][0], P[j][1], 0.5), 0.05, WHITE, n=3)
    # the kiosk: eight striped sides on a plinth, lit windows on four, a tent roof, the mast the bulb strings hang from
    cylinder(solid, 0, 0, 2.55, 0.16, 0.5, 8, WOOD_D, top=WOOD)
    cylinder(solid, 0, 0, 2.3, 0.5, 2.9, 8, CREAM, cols=(CREAM, RED))
    cylinder(solid, 0, 0, 2.42, 2.9, 3.05, 8, GOLD, top=GOLD, bottom=GOLD)
    W = circle(8, 2.3, 0, 0, PI / 8)
    for i in range(0, 8, 2):
        a, b = W[i], W[(i + 1) % 8]
        nx, ny = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        l = math.hypot(nx, ny)
        ox, oy = nx / l * 0.02, ny / l * 0.02
        def Q(t, z):
            return (a[0] + (b[0] - a[0]) * t + ox, a[1] + (b[1] - a[1]) * t + oy, z)
        glow.face([Q(0.16, 1.25), Q(0.84, 1.25), Q(0.84, 2.3), Q(0.16, 2.3)], WARM, hint=(nx, ny, 0))
        sx, sy = nx / l, ny / l
        f = Frame(solid, nx, ny, math.degrees(math.atan2(sy, sx)))
        box(f, 0.0, 0.34, -0.72, 0.72, 1.08, 1.2, WOOD, skip=("-x",))
    tent_roof(cloth, 0, 0, 3.4, 3.05, 5.2, 16, (RED, CREAM), drop=0.5, a0=PI / 16)
    cylinder(solid, 0, 0, 0.13, 5.0, MAST_TOP + 0.3, 6, STEEL_LT)
    cylinder(solid, 0, 0, 0.3, MAST_TOP - 0.25, MAST_TOP + 0.05, 8, GOLD, top=GOLD, bottom=GOLD)
    for i in range(10):
        r0, r1 = (0.85 if i % 2 == 0 else 0.36), (0.85 if (i + 1) % 2 == 0 else 0.36)
        a0, a1 = PI * i / 5, PI * (i + 1) / 5
        for y, h in ((-0.06, -1), (0.06, 1)):
            glow.face([(0, y, MAST_TOP + 1.1), (r0 * math.sin(a0), y, MAST_TOP + 1.1 + r0 * math.cos(a0)), (r1 * math.sin(a1), y, MAST_TOP + 1.1 + r1 * math.cos(a1))], YELLOW, hint=(0, h, 0))
    mk("MK_GOLD_1", (0.0, 0.0, 6.5), parent=root)
    return (solid.build("SOLID_ParkFair_island", parent=root), cloth.build("DECO_ParkFair_cloth_kiosk", parent=root),
            glow.build("DECO_ParkFair_glow_kiosk", parent=root))

def catenary(p0, p1, sag, n):
    return [(p0[0] + (p1[0] - p0[0]) * t, p0[1] + (p1[1] - p0[1]) * t, p0[2] + (p1[2] - p0[2]) * t - sag * 4 * t * (1 - t)) for t in (i / n for i in range(n + 1))]

def build_strings(root):
    poles, outer, wires, bulbs, lanterns = MB(), MB(), MB(), MB(), MB()
    n_lamp = 1
    c = 0
    for k, deg in enumerate(POLE_DEGS):
        px, py = pol(POLE_R, deg)
        ox, oy = pol(FENCE_R + 1.2, deg)
        cylinder(poles, px, py, 0.13, 0.0, POLE_H, 6, WOOD)
        frustum(poles, px, py, 0.26, 0.15, 0.0, 0.7, 6, RED, cols=(RED, CREAM))
        cylinder(poles, px, py, 0.22, POLE_H, POLE_H + 0.12, 6, GOLD, top=GOLD, bottom=GOLD)
        # its lantern on an arm toward the roundabout: the light pool comes from here
        ax, ay = pol(POLE_R - 1.1, deg)
        rod(poles, (px, py, 6.6), (ax, ay, 6.9), 0.07, STEEL_DK)
        f = Frame(poles, ax, ay, deg)
        box(f, -0.24, 0.24, -0.24, 0.24, 6.86, 6.94, DARK)
        fl = Frame(lanterns, ax, ay, deg)
        box(fl, -0.17, 0.17, -0.17, 0.17, 6.44, 6.86, WARM, skip=("+z",))
        mk("MK_LAMP_%d" % n_lamp, (ax, ay, 6.2), parent=root)
        n_lamp += 1
        cylinder(outer, ox, oy, 0.13, -0.3, 6.9, 6, WOOD, top=GOLD)
        # the outer span's bulbs light the ring road under them
        mk("MK_STRING_%d" % (k + 1), ((px + ox) / 2, (py + oy) / 2, 5.2), parent=root)
        spans = ((0.0, 0.0, MAST_TOP), (px, py, POLE_H - 0.1), 1.5), ((px, py, POLE_H - 0.1), (ox, oy, 6.8), 1.7)
        for p0, p1, sag in spans:
            C = catenary(p0, p1, sag, 6)
            for i in range(6):
                rod(wires, C[i], C[i + 1], 0.045, DARK, n=3)
            nb = 10
            for i in range(nb):
                t = (i + 0.75) / (nb + 0.5)
                x = p0[0] + (p1[0] - p0[0]) * t
                y = p0[1] + (p1[1] - p0[1]) * t
                z = p0[2] + (p1[2] - p0[2]) * t - sag * 4 * t * (1 - t)
                bulb(bulbs, (x, y, z - 0.16), 0.13, 0.32, BULBS[c % len(BULBS)])
                c += 1
    return (poles.build("SOLID_ParkFair_poles", parent=root), outer.build("DECO_ParkFair_outpoles", parent=root),
            wires.build("DECO_ParkFair_wires", parent=root), bulbs.build("DECO_ParkFair_bulbs_strings", parent=root),
            lanterns.build("DECO_ParkFair_glow_lanterns", parent=root))

def cross_half_deg(r, lat=SPOKE_HALF + 0.3):
    return math.degrees(math.asin(lat / r))

def build_track(root):
    mb, planks = MB(), MB()
    n = 72
    for r in (TRACK_R - GAUGE / 2, TRACK_R + GAUGE / 2):
        for i in range(n):
            a, b = 360.0 * i / n, 360.0 * (i + 1) / n
            mb.face([pol(r - 0.05, a, 0.07), pol(r + 0.05, a, 0.07), pol(r + 0.05, b, 0.07), pol(r - 0.05, b, 0.07)], STEEL_LT, hint=UP)
            mb.face([pol(r - 0.05, a, 0.0), pol(r - 0.05, b, 0.0), pol(r - 0.05, b, 0.07), pol(r - 0.05, a, 0.07)], STEEL_DK, hint=(-math.cos(math.radians(a)), -math.sin(math.radians(a)), 0))
            mb.face([pol(r + 0.05, a, 0.0), pol(r + 0.05, b, 0.0), pol(r + 0.05, b, 0.07), pol(r + 0.05, a, 0.07)], STEEL_DK, hint=(math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
    half = cross_half_deg(TRACK_R)
    ns = 120
    for i in range(ns):
        deg = 360.0 * (i + 0.5) / ns
        if any(abs((deg - s + 180.0) % 360.0 - 180.0) < half + 0.6 for s in SPOKES): continue
        f = Frame(mb, *pol(TRACK_R, deg), deg)
        f.face([(-0.95, -0.12, EDGE_Z), (0.95, -0.12, EDGE_Z), (0.95, 0.12, EDGE_Z), (-0.95, 0.12, EDGE_Z)], (WOOD_D, WOOD)[i % 2], hint=UP)
    # the crossings: boards between and beside the rails, level with the road
    for s in SPOKES:
        for r0, r1 in ((TRACK_R - 1.5, TRACK_R - GAUGE / 2 - 0.1), (TRACK_R - GAUGE / 2 + 0.1, TRACK_R + GAUGE / 2 - 0.1), (TRACK_R + GAUGE / 2 + 0.1, TRACK_R + 1.5)):
            m = 6
            for i in range(m):
                a, b = s - half + 2 * half * i / m, s - half + 2 * half * (i + 1) / m
                col = (WOOD, WOOD_L)[i % 2]
                planks.face([pol(r0, a, 0.05), pol(r1, a, 0.05), pol(r1, b, 0.05), pol(r0, b, 0.05)], col, hint=UP)
                planks.face([pol(r0, a, 0.0), pol(r0, b, 0.0), pol(r0, b, 0.05), pol(r0, a, 0.05)], WOOD_D, hint=(-math.cos(math.radians(s)), -math.sin(math.radians(s)), 0))
                planks.face([pol(r1, a, 0.0), pol(r1, b, 0.0), pol(r1, b, 0.05), pol(r1, a, 0.05)], WOOD_D, hint=(math.cos(math.radians(s)), math.sin(math.radians(s)), 0))
            for a, sg in ((s - half, -1), (s + half, 1)):
                planks.face([pol(r0, a, 0.0), pol(r1, a, 0.0), pol(r1, a, 0.05), pol(r0, a, 0.05)], WOOD_D, hint=(-sg * math.sin(math.radians(s)), sg * math.cos(math.radians(s)), 0))
    return mb.build("DECO_ParkFair_track", parent=root), planks.build("DECO_ParkFair_crossings", parent=root)

def build_cross_posts(root):
    mb = MB()
    lamps = {}
    for s, al, lat, face in CROSS_POSTS:
        k = SPOKES.index(s) + 1
        g = lamps.setdefault(k, MB())
        x, y = spoke_pt(s, al, lat)
        deg = s if face > 0 else s + 180.0      # local +a looks at the driver coming to the track
        f, fg = Frame(mb, x, y, deg), Frame(g, x, y, deg)
        box(f, -0.07, 0.07, -0.07, 0.07, 0.0, 3.5, WHITE, skip=("-z",))
        box(f, -0.12, 0.12, -0.12, 0.12, 0.0, 0.9, RED, skip=("-z", "+z"))
        # the cross: two boards, red tipped, one a finger in front of the other
        for sg, off in ((1, 0.10), (-1, 0.15)):
            for t0, t1, col in ((-0.85, -0.55, RED), (-0.55, 0.55, WHITE), (0.55, 0.85, RED)):
                pts = []
                for t, w in ((t0, -0.09), (t1, -0.09), (t1, 0.09), (t0, 0.09)):
                    pts.append((off, t * 0.72 - sg * w * 0.69, 3.0 + sg * t * 0.69 + w * 0.72))
                f.face(pts, col, hint=(1, 0, 0))
                f.face([(p[0] - 0.03, p[1], p[2]) for p in pts], STEEL_DK, hint=(-1, 0, 0))
        box(f, 0.07, 0.11, -0.5, 0.5, 1.95, 2.4, DARK, skip=("-x",))
        for b in (-0.27, 0.27):
            box(fg, 0.11, 0.17, b - 0.15, b + 0.15, 2.03, 2.33, LAMP_RED, skip=("-x",))
    out = [mb.build("SOLID_ParkFair_crossposts", parent=root)]
    for k, g in lamps.items():
        out.append(g.build("DECO_ParkFair_glow_warn_%d" % k, parent=root))
    for k, s in enumerate(SPOKES):
        mk("MK_CROSS_%d" % (k + 1), pol(TRACK_R, s, 0.0), parent=root)
        mk("MK_WARN_%d" % (k + 1), pol(TRACK_R, s, 3.2), parent=root)
    return out

def build_booths(root):
    solid, cloth, glow, deco = MB(), MB(), MB(), MB()
    for n, (s, body, trim, lightname) in enumerate(((0.0, TEAL, YELLOW, "MK_CYAN_1"), (180.0, BLUE, GOLD, "MK_PINK_2"))):
        f, fc, fg = Frame(solid, 0, 0, s), Frame(cloth, 0, 0, s), Frame(glow, 0, 0, s)
        a0, a1, w = BOOTH
        f.box(a0 - 0.1, a1 + 0.1, -w - 0.1, w + 0.1, 0.0, 0.4, WOOD_D, bottom=False, bevel=0.05)
        f.box(a0, a1, -w, w, 0.4, 2.8, body, bottom=False, bevel=0.05)
        f.box(a0 - 0.08, a1 + 0.08, -w - 0.08, w + 0.08, 2.8, 2.98, trim, bottom=False, bevel=0.04)
        # the counter and its lit hatch, a striped awning over it
        f.box(a0 - 0.45, a0 + 0.02, -1.5, 1.5, 1.05, 1.17, WOOD, bevel=0.0)
        fg.face([(a0 - 0.02, -1.35, 1.3), (a0 - 0.02, 1.35, 1.3), (a0 - 0.02, 1.35, 2.35), (a0 - 0.02, -1.35, 2.35)], WARM, hint=(-1, 0, 0))
        for b in (-0.45, 0.45):
            f.face([(a0 - 0.035, b - 0.03, 1.3), (a0 - 0.035, b + 0.03, 1.3), (a0 - 0.035, b + 0.03, 2.35), (a0 - 0.035, b - 0.03, 2.35)], trim, hint=(-1, 0, 0))
        m = 6
        for i in range(m):
            b0, b1 = -1.8 + 3.6 * i / m, -1.8 + 3.6 * (i + 1) / m
            col = (RED, CREAM)[i % 2]
            fc.face([(a0 - 0.01, b0, 2.75), (a0 - 0.01, b1, 2.75), (a0 - 1.3, b1, 2.25), (a0 - 1.3, b0, 2.25)], col, hint=(-0.4, 0, 1))
            fc.face([(a0 - 1.3, b0, 2.25), (a0 - 1.3, b1, 2.25), (a0 - 1.3, (b0 + b1) / 2, 1.95)], (CREAM, RED)[i % 2], hint=(-1, 0, 0))
        # a hipped tent roof in stripes, scallops under its eave, a pennant
        E = []
        ea0, ea1, ew, ez, az = a0 - 0.35, a1 + 0.35, w + 0.4, 2.98, 4.5
        for i in range(4): E.append((ea0 + (ea1 - ea0) * i / 4, -ew))
        for i in range(6): E.append((ea1, -ew + 2 * ew * i / 6))
        for i in range(4): E.append((ea1 - (ea1 - ea0) * i / 4, ew))
        for i in range(6): E.append((ea0, ew - 2 * ew * i / 6))
        apex = ((ea0 + ea1) / 2, 0.0, az)
        for i in range(len(E)):
            p, q = E[i], E[(i + 1) % len(E)]
            fc.face([(p[0], p[1], ez), (q[0], q[1], ez), apex], (RED, CREAM)[i % 2], away=(apex[0], 0.0, ez - 1.0))
            mx, my = (p[0] + q[0]) / 2, (p[1] + q[1]) / 2
            fc.face([(p[0], p[1], ez), (q[0], q[1], ez), (mx, my, ez - 0.4)], (CREAM, RED)[i % 2], hint=(mx - apex[0], my, 0))
        fd = Frame(deco, 0, 0, s)
        rod(fd, (apex[0], 0, az - 0.1), (apex[0], 0, az + 1.5), 0.07, STEEL_LT)
        px, py, _ = fd.T((apex[0], 0, 0))
        pennant(deco, px, py, az + 1.5, s + 200.0, trim, 1.2, 0.55)
        x, y, _ = f.T((a0 - 2.2, 0, 0))
        mk(lightname, (x, y, 2.7), parent=root)
    # the south stub: a candy cart under a round striped umbrella
    s = 270.0
    cx, cy = spoke_pt(s, CART_AT, 0.0)
    f = Frame(solid, cx, cy, s)
    f.box(-0.8, 0.8, -1.25, 1.25, 0.55, 1.5, PINK, bottom=True, bevel=0.05)
    f.box(-0.88, 0.88, -1.33, 1.33, 1.5, 1.6, WHITE, bottom=False, bevel=0.03)
    for b in (-0.8, 0.8):
        for sg in (1, -1):
            cyl = circle(10, 0.55)
            f.face([(sg * 0.86, b + p[0], 0.55 + p[1]) for p in cyl], DARK, hint=(sg, 0, 0))
            f.face([(sg * 0.87, b + p[0] * 0.5, 0.55 + p[1] * 0.5) for p in cyl], CREAM, hint=(sg, 0, 0))
    box(f, -0.8, 0.8, -0.86, -0.74, 0.0, 0.55, DARK, skip=("-z", "+z"))
    box(f, -0.8, 0.8, 0.74, 0.86, 0.0, 0.55, DARK, skip=("-z", "+z"))
    fg = Frame(glow, cx, cy, s)
    box(fg, -0.6, 0.6, -1.0, 1.0, 1.6, 2.2, WARM2, skip=("-z",))
    cylinder(solid, cx, cy, 0.07, 2.2, 3.4, 6, STEEL_LT)
    tent_roof(cloth, cx, cy, 2.7, 3.2, 4.4, 12, (PINK, CREAM), drop=0.45, a0=PI / 12)
    x, y = spoke_pt(s, CART_AT - 2.6, 0.0)
    mk("MK_GOLD_2", (x, y, 2.6), parent=root)
    return (solid.build("SOLID_ParkFair_booths", parent=root), cloth.build("DECO_ParkFair_cloth_booths", parent=root),
            glow.build("DECO_ParkFair_glow_booths", parent=root), deco.build("DECO_ParkFair_boothflags", parent=root))

# ---------------------------------------------------------------- beyond the fence

def build_wheel(root):
    hx, hy, hz = WHEEL_HUB
    R, W = WHEEL_R, WHEEL_HALF
    mb, bulbs, frame = MB(), MB(), MB()
    n = 24
    def rim(r, y, a):
        return (r * math.cos(a), y, r * math.sin(a))
    for y in (-W, W):
        for i in range(n):
            a, b = 2 * PI * i / n, 2 * PI * (i + 1) / n
            rod(mb, rim(R, y, a), rim(R, y, b), 0.34, WHITE)
        for i in range(12):
            a, b = 2 * PI * i / 12, 2 * PI * (i + 1) / 12
            rod(mb, rim(R * 0.56, y, a), rim(R * 0.56, y, b), 0.15, STEEL_LT)
            rod(mb, rim(1.0, y, a), rim(R - 0.1, y, a), 0.22, (RED, WHITE)[i % 2])
    for i in range(12):
        a = 2 * PI * i / 12
        rod(mb, rim(R, -W, a), rim(R, W, a), 0.16, STEEL_DK)
    # the hub: a drum on the axle, a gold boss toward the lot
    hub = [(1.35 * math.cos(2 * PI * i / 12), 1.35 * math.sin(2 * PI * i / 12)) for i in range(12)]
    for i in range(12):
        j = (i + 1) % 12
        mb.face([(hub[i][0], -W - 0.3, hub[i][1]), (hub[j][0], -W - 0.3, hub[j][1]), (hub[j][0], W + 0.3, hub[j][1]), (hub[i][0], W + 0.3, hub[i][1])], (RED, RED_D)[i % 2], away=(0, 0, 0))
        mb.face([(hub[i][0], -W - 0.3, hub[i][1]), (hub[j][0], -W - 0.3, hub[j][1]), (0, -W - 0.75, 0)], GOLD, away=(0, 0, 0))
    mb.face([(p[0], W + 0.3, p[1]) for p in hub], RED_D, hint=(0, 1, 0))
    # bulbs on the lot's side: round the rim, out along the spokes
    fy = -W - 0.2
    def lamp(a, r, s, col):
        cx, cz = r * math.cos(a), r * math.sin(a)
        bulbs.face([(cx - s, fy, cz), (cx, fy, cz - s), (cx + s, fy, cz), (cx, fy, cz + s)], col, hint=(0, -1, 0))
    for i in range(48):
        lamp(2 * PI * (i + 0.5) / 48, R, 0.36, BULBS[i % 3])
    for i in range(12):
        for k in range(1, 7):
            lamp(2 * PI * i / 12, R * k / 7.0, 0.3, BULBS[(i % 2) * 3 + k % 3])
    w = mb.build("DECO_ParkFair_wheel", loc=WHEEL_HUB, parent=root)
    b = bulbs.build("DECO_ParkFair_bulbs_wheel", loc=WHEEL_HUB, parent=root)
    cols = (RED, YELLOW, TEAL, CREAM, BLUE, PINK)
    gondolas = []
    for i in range(12):
        a = 2 * PI * i / 12
        g = MB()
        col = cols[i % len(cols)]
        box(g, -0.95, 0.95, -1.0, 1.0, -2.75, -1.75, col, top=DARK)
        box(g, -1.0, 1.0, -1.05, 1.05, -1.75, -1.63, CREAM, skip=("-z",))
        roof = [(-1.15, -1.2, -0.75), (1.15, -1.2, -0.75), (1.15, 1.2, -0.75), (-1.15, 1.2, -0.75)]
        for k in range(4):
            g.face([roof[k], roof[(k + 1) % 4], (0, 0, -0.3)], (col, CREAM)[k % 2], away=(0, 0, -1.2))
        g.face(roof, DARK, hint=DOWN)
        for y in (-0.95, 0.95):
            rod(g, (0, y, 0.0), (0, y, -1.7), 0.09, STEEL_DK)
        gondolas.append(g.build("DECO_ParkFair_gondola_%02d" % (i + 1), loc=(hx + R * math.cos(a), hy, hz + R * math.sin(a)), parent=root))
    # what it stands on: an A frame each side, a deck with steps and a hut
    for y in (hy - W - 1.2, hy + W + 1.2):
        for sx in (1, -1):
            rod(frame, (hx, y, hz), (hx + sx * 13.0, y, -0.3), 0.7, WHITE)
            rod(frame, (hx + sx * 6.5, y + sx * 0.2, hz / 2), (hx - sx * 3.0, y + sx * 0.2, hz * 0.2), 0.3, STEEL_LT)
        rod(frame, (hx - 10.4, y, 5.0), (hx + 10.4, y, 5.0), 0.4, RED)
    rod(frame, (hx, hy - W - 1.5, hz), (hx, hy + W + 1.5, hz), 0.9, STEEL_DK, n=8, caps=True)
    frame.box(hx - 9.0, hx + 9.0, hy - 4.5, hy + 4.5, -0.3, 1.3, STEEL_DK, top=WOOD, bottom=False, bevel=0.08)
    frame.box(hx + 10.0, hx + 13.0, hy - 4.0, hy - 1.0, -0.3, 3.2, TEAL, top=YELLOW, bottom=False, bevel=0.06)
    f = frame.build("DECO_ParkFair_wheelframe", parent=root)
    mk("MK_WHEEL", WHEEL_HUB, rotz_deg=face_dir_deg(0, -1), parent=root)
    return [w, b, f] + gondolas

def horse(f, col, mane, z):
    box(f, -0.75, 0.75, -0.22, 0.22, z, z + 0.5, col)
    # neck and head lean forward
    f.face([(0.45, -0.17, z + 0.45), (0.75, -0.17, z + 0.45), (1.05, -0.17, z + 1.1), (0.75, -0.17, z + 1.15)], col, hint=(0, -1, 0))
    f.face([(0.45, 0.17, z + 0.45), (0.75, 0.17, z + 0.45), (1.05, 0.17, z + 1.1), (0.75, 0.17, z + 1.15)], col, hint=(0, 1, 0))
    f.face([(0.75, -0.17, z + 0.45), (0.75, 0.17, z + 0.45), (1.05, 0.17, z + 1.1), (1.05, -0.17, z + 1.1)], col, hint=(1, 0, 0.3))
    f.face([(0.45, -0.17, z + 0.45), (0.45, 0.17, z + 0.45), (0.75, 0.17, z + 1.15), (0.75, -0.17, z + 1.15)], mane, hint=(-1, 0, 0.3))
    f.face([(0.75, -0.17, z + 1.15), (0.75, 0.17, z + 1.15), (1.05, 0.17, z + 1.1), (1.05, -0.17, z + 1.1)], mane, hint=UP)
    box(f, 0.95, 1.4, -0.13, 0.13, z + 0.82, z + 1.08, col)
    for a, lean in ((-0.6, -0.12), (0.55, 0.14)):
        for b in (-0.15, 0.15):
            f.face([(a - 0.07, b, z + 0.02), (a + 0.07, b, z + 0.02), (a + 0.07 + lean, b, z - 0.6), (a - 0.07 + lean, b, z - 0.6)], col, hint=(0, 1 if b > 0 else -1, 0))
            f.face([(a - 0.07, b - 0.001, z + 0.02), (a + 0.07, b - 0.001, z + 0.02), (a + 0.07 + lean, b - 0.001, z - 0.6), (a - 0.07 + lean, b - 0.001, z - 0.6)], col, hint=(0, -1 if b > 0 else 1, 0))
    f.face([(-0.75, 0.0, z + 0.45), (-1.1, 0.0, z + 0.2), (-0.95, 0.0, z - 0.15), (-0.75, 0.0, z + 0.3)], mane, hint=(0, 1, 0))
    f.face([(-0.75, -0.002, z + 0.45), (-1.1, -0.002, z + 0.2), (-0.95, -0.002, z - 0.15), (-0.75, -0.002, z + 0.3)], mane, hint=(0, -1, 0))
    box(f, -0.25, 0.2, -0.24, 0.24, z + 0.5, z + 0.58, RED)

def build_carousel(root):
    cx, cy, cz = CAROUSEL
    R = CAROUSEL_R
    base, spin, cloth, bulbs = MB(), MB(), MB(), MB()
    cylinder(base, cx, cy, R + 0.9, -0.3, cz - 0.55, 16, WOOD_D, top=WOOD)
    cylinder(base, cx, cy, R + 0.45, cz - 0.55, cz - 0.04, 16, RED, top=WOOD, cols=(RED, CREAM))
    # the turning part, about the origin: deck, a mirrored drum, poles with horses going up and down the ring
    cylinder(spin, 0, 0, R, 0.0, 0.14, 16, GOLD, top=WOOD_L)
    cylinder(spin, 0, 0, 1.7, 0.14, 5.3, 8, CREAM, cols=(CREAM, GOLD))
    cylinder(spin, 0, 0, 2.0, 4.3, 4.9, 8, RED, top=RED, bottom=RED)
    horses = ((WHITE, GOLD), (WOOD_L, DARK), (CREAM, RED), ("3A3C41", WHITE))
    for i in range(8):
        deg = 45.0 * i
        px, py = pol(5.9, deg)
        rod(spin, (px, py, 0.14), (px, py, 5.3), 0.09, GOLD)
        col, mane = horses[i % 4]
        horse(Frame(spin, px, py, deg + 90.0), col, mane, 1.25 if i % 2 == 0 else 1.9)
    for i in range(4):
        deg = 22.5 + 90.0 * i
        px, py = pol(3.6, deg)
        rod(spin, (px, py, 0.14), (px, py, 5.3), 0.09, GOLD)
        col, mane = horses[(i + 2) % 4]
        horse(Frame(spin, px, py, deg + 90.0), col, mane, 1.55)
    cylinder(spin, 0, 0, R + 0.75, 5.3, 5.62, 16, GOLD, top=GOLD, bottom=CREAM)
    cylinder(spin, 0, 0, 0.3, 8.6, 9.3, 6, GOLD, top=GOLD)
    tent_roof(cloth, 0, 0, R + 0.95, 5.62, 8.8, 16, (RED, CREAM), drop=0.6, a0=PI / 16)
    for i in range(32):
        x, y = pol(R + 0.84, 360.0 * (i + 0.5) / 32)
        bulb(bulbs, (x, y, 5.12), 0.2, 0.36, BULBS[i % len(BULBS)])
    for i in range(8):
        x, y = pol(1.78, 45.0 * i + 22.5)
        for z in (1.6, 2.6, 3.6):
            bulb(bulbs, (x, y, z), 0.16, 0.3, WARM)
    out = [base.build("DECO_ParkFair_carouselbase", parent=root), spin.build("DECO_ParkFair_carousel", loc=CAROUSEL, parent=root),
           cloth.build("DECO_ParkFair_cloth_carousel", loc=CAROUSEL, parent=root), bulbs.build("DECO_ParkFair_bulbs_carousel", loc=CAROUSEL, parent=root)]
    mk("MK_CAROUSEL", CAROUSEL, parent=root)
    mk("MK_GOLD_3", (cx - 12.5, cy, 5.5), parent=root)
    return out

TENTS = [(-80.0, 6.0, 12.0, 5.5, 14.5, (RED, CREAM)), (-70.0, -30.0, 7.5, 4.0, 9.5, (BLUE, CREAM)), (-66.0, 38.0, 6.5, 3.8, 8.6, (YELLOW, RED)),
         (46.0, 70.0, 8.0, 4.2, 10.4, (TEAL, CREAM)), (-40.0, 72.0, 7.0, 4.0, 9.2, (PINK, CREAM)), (60.0, -44.0, 7.0, 4.0, 9.4, (RED, YELLOW))]
STALLS = [(66.0, 34.0, 205.0, TEAL), (72.0, 22.0, 190.0, RED), (24.0, 68.0, 255.0, BLUE), (-22.0, 70.0, 285.0, YELLOW), (62.0, -22.0, 165.0, PINK), (-62.0, -52.0, 40.0, TEAL)]

def build_tents(root):
    cloth, deco, glow = MB(), MB(), MB()
    for i, (x, y, r, ze, za, cols) in enumerate(TENTS):
        n = 16
        E = circle(n, r, x, y, PI / n)
        for k in range(n):
            j = (k + 1) % n
            cloth.face([(E[k][0], E[k][1], -0.3), (E[j][0], E[j][1], -0.3), (E[j][0], E[j][1], ze), (E[k][0], E[k][1], ze)], cols[(k + 1) % 2], away=(x, y, 1.0))
        tent_roof(cloth, x, y, r + 0.5, ze, ze + (za - ze) * 0.62, n, cols, drop=0.7, a0=PI / n)
        # the crown: a steeper cap where the king poles come through
        tent_roof(cloth, x, y, r * 0.42, ze + (za - ze) * 0.55, za, n, cols, a0=PI / n)
        rod(deco, (x, y, za - 0.2), (x, y, za + 2.4), 0.12, STEEL_LT)
        pennant(deco, x, y, za + 2.4, 200.0 + 40.0 * i, (YELLOW, RED, CREAM)[i % 3], 2.2, 0.9)
        # a lit doorway toward the lot
        l = math.hypot(x, y)
        ux, uy = -x / l, -y / l
        dx, dy = x + ux * (r + 0.06), y + uy * (r + 0.06)
        glow.face([(dx - uy * 1.3, dy + ux * 1.3, -0.3), (dx + uy * 1.3, dy - ux * 1.3, -0.3), (dx + uy * 1.3, dy - ux * 1.3, 2.6), (dx, dy, 3.4), (dx - uy * 1.3, dy + ux * 1.3, 2.6)], WARM, hint=(ux, uy, 0))
    for x, y, deg, col in STALLS:
        f, fc, fg = Frame(deco, x, y, deg), Frame(cloth, x, y, deg), Frame(glow, x, y, deg)
        f.box(-1.6, 1.6, -2.6, 2.6, -0.3, 3.0, col, bottom=False, bevel=0.06)
        fg.face([(1.62, -2.2, 1.2), (1.62, 2.2, 1.2), (1.62, 2.2, 2.6), (1.62, -2.2, 2.6)], WARM, hint=(1, 0, 0))
        for i in range(6):
            b0, b1 = -2.7 + 5.4 * i / 6, -2.7 + 5.4 * (i + 1) / 6
            fc.face([(1.4, b0, 3.3), (1.4, b1, 3.3), (3.0, b1, 2.7), (3.0, b0, 2.7)], (RED, CREAM)[i % 2], hint=(0.3, 0, 1))
            fc.face([(-1.8, b0, 3.02), (-1.8, b1, 3.02), (1.4, b1, 3.3), (1.4, b0, 3.3)], (CREAM, RED)[i % 2], hint=UP)
    return (cloth.build("DECO_ParkFair_cloth_tents", parent=root), deco.build("DECO_ParkFair_stalls", parent=root),
            glow.build("DECO_ParkFair_glow_stalls", parent=root))

def build_coaster(root):
    """A wooden coaster's hills on the south-west skyline, bulbs along its top rail."""
    mb, bulbs = MB(), MB()
    n = 30
    P = []
    for i in range(n + 1):
        deg = 196.0 + 74.0 * i / n
        t = i / n
        h = 9.0 + 13.0 * abs(math.sin(PI * t * 2.5)) * (1.0 - 0.35 * t)
        P.append(pol(100.0 + 6.0 * math.sin(t * 7.0), deg, h))
    for i in range(n):
        rod(mb, P[i], P[i + 1], 0.7, (WHITE, CREAM)[i % 2])
        m = ((P[i][0] + P[i + 1][0]) / 2, (P[i][1] + P[i + 1][1]) / 2, (P[i][2] + P[i + 1][2]) / 2 + 0.55)
        bulb(bulbs, m, 0.3, 0.5, BULBS[i % len(BULBS)])
    for i in range(0, n + 1, 2):
        x, y, z = P[i]
        rod(mb, (x, y, -0.3), (x, y, z), 0.4, WHITE)
        if i + 2 <= n:
            rod(mb, (x, y, -0.3), (P[i + 2][0], P[i + 2][1], min(z, P[i + 2][2]) * 0.8), 0.22, STEEL_LT)
    return mb.build("DECO_ParkFair_coaster", parent=root), bulbs.build("DECO_ParkFair_bulbs_coaster", parent=root)

def build_outside(root):
    mb = MB()
    # trees round the field, thinned where a ride or tent stands
    keep_off = [(WHEEL_HUB[0], WHEEL_HUB[1], 26.0), (CAROUSEL[0], CAROUSEL[1], 14.0)] + [(t[0], t[1], t[2] + 5.0) for t in TENTS] + [(s[0], s[1], 6.0) for s in STALLS]
    count = 0
    for i in range(46):
        deg = 360.0 * i / 46 + RND.uniform(-2.5, 2.5)
        r = RND.uniform(64.0, 84.0) if i % 2 else RND.uniform(88.0, 118.0)
        x, y = pol(r, deg)
        if any(math.hypot(x - kx, y - ky) < kr for kx, ky, kr in keep_off): continue
        h = RND.uniform(8.0, 13.0)
        cylinder(mb, x, y, 0.28, -0.3, 2.6, 5, WOOD_D)
        tree_crown(mb, x, y, 2.0, h, RND.uniform(2.2, 3.2), TREES)
        count += 1
    # a hedge outside the fence, in runs
    for k in range(FENCE_N):
        if k == GATE_EDGE: continue
        deg = (k + 1) * 360.0 / FENCE_N
        f = Frame(mb, *pol(FENCE_R + 2.6, deg), deg)
        h = 2.0 + 0.5 * ((k * 7) % 3)
        box(f, -0.9, 0.9, -4.6, 4.6, -0.3, h, "2F4A2B", top="3B5A35", skip=("-z",))
    terrain = MB()
    terrain.face([(x, y, -0.3) for x, y in circle(64, 700.0)], "2F4A2B", hint=UP)
    hills = MB()
    for r, col, hmin, hmax in ((560.0, "24204F", 40.0, 95.0), (420.0, "172438", 18.0, 48.0)):
        n = 60
        pts = circle(n, r)
        hs = [hmin + (hmax - hmin) * (0.5 + 0.3 * math.sin(2 * PI * i / n * 3 + r) + 0.2 * math.sin(2 * PI * i / n * 7 + r * 0.3)) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            hills.face([(pts[i][0], pts[i][1], -0.3), (pts[j][0], pts[j][1], -0.3), (pts[j][0], pts[j][1], hs[j]), (pts[i][0], pts[i][1], hs[i])], col, hint=(-pts[i][0], -pts[i][1], 0))
    return (mb.build("DECO_ParkFair_outside", parent=root), terrain.build("DECO_ParkFair_env_terrain", parent=root),
            hills.build("DECO_ParkFair_env_hills", parent=root)), count

def build_markers(root):
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    for i, (x, y, ix, iy) in enumerate(BAYS):
        mk("MK_BAY_%03d" % (i + 1), (x, y, 0.0), rotz_deg=face_dir_deg(ix, iy), parent=root)
    for i, (x, y, dx, dy) in enumerate(SPAWNS):
        mk("MK_SPAWN_%02d" % (i + 1), (x, y, 0.6), rotz_deg=face_dir_deg(dx, dy), parent=root)
    mk("MK_TRACK_C", (0, 0, 0), parent=root)
    mk("MK_TRACK_A", pol(TRACK_R, 0.0, 0.0), parent=root)
    mk("MK_TRACK_B", pol(TRACK_R, 90.0, 0.0), parent=root)
    # the fence's globes light the outer bays' heads: every fourth corner
    for n, k in enumerate(range(0, FENCE_N, 4)):
        x, y = pol(FENCE_R - 2.0, (k + 0.5) * 360.0 / FENCE_N)
        mk("MK_FENCE_%d" % (n + 1), (x, y, 4.2), parent=root)

# ---------------------------------------------------------------- the train

WHEEL_RAD = 0.45

def train_axles(root, name, ys):
    for i, y in enumerate(ys):
        w = MB()
        n = 12
        for side in (1, -1):
            xi, xo = (0.5, 0.7) if side > 0 else (-0.7, -0.5)
            ring = [(WHEEL_RAD * math.cos(2 * PI * k / n), WHEEL_RAD * math.sin(2 * PI * k / n)) for k in range(n)]
            hub = [(0.17 * math.cos(2 * PI * k / n), 0.17 * math.sin(2 * PI * k / n)) for k in range(n)]
            for k in range(n):
                j = (k + 1) % n
                w.face([(xi, ring[k][0], ring[k][1]), (xo, ring[k][0], ring[k][1]), (xo, ring[j][0], ring[j][1]), (xi, ring[j][0], ring[j][1])], STEEL_DK, away=((xi + xo) / 2, 0, 0))
                xf = xo if side > 0 else xi
                w.face([(xf, ring[k][0], ring[k][1]), (xf, ring[j][0], ring[j][1]), (xf, hub[j][0], hub[j][1]), (xf, hub[k][0], hub[k][1])], (RED, RED_D)[k % 2], hint=(side, 0, 0))
            w.face([(xf + side * 0.01, h[0], h[1]) for h in hub], GOLD, hint=(side, 0, 0))
            xb = xi if side > 0 else xo
            w.face([(xb, p[0], p[1]) for p in ring], DARK, hint=(-side, 0, 0))
        rod(w, (-0.5, 0, 0), (0.5, 0, 0), 0.12, DARK)
        w.build("DECO_%s_wheel_%d" % (name, i + 1), loc=(0, y, WHEEL_RAD), parent=root)

def train_chassis(mb, glow, tail):
    mb.box(-0.95, 0.95, -2.2, 2.2, 0.5, 0.82, DARK, bevel=0.04)
    for x in (-0.82, 0.82):
        box(mb, x - 0.06, x + 0.06, -2.05, 2.05, 0.3, 0.5, STEEL_DK, skip=("+z",))
    # couplings fore and aft
    box(mb, -0.12, 0.12, -2.3, -2.2, 0.55, 0.75, STEEL_DK, skip=("+y",))
    box(mb, -0.12, 0.12, 2.2, 2.3, 0.55, 0.75, STEEL_DK, skip=("-y",))
    if tail:
        for x in (-0.7, 0.7):
            glow.face([(x - 0.12, 2.21, 0.56), (x + 0.12, 2.21, 0.56), (x + 0.12, 2.21, 0.76), (x - 0.12, 2.21, 0.76)], LAMP_RED, hint=(0, 1, 0))

def build_loco():
    L.new_scene()
    root = mk("ParkFairLoco_root", (0, 0, 0), display="PLAIN_AXES", size=1.0)
    mb, glow = MB(), MB()
    train_chassis(mb, glow, False)
    # the boiler along y, gold bands, a dark smokebox door
    n = 12
    cz, rr = 1.6, 0.74
    ring = [(rr * math.cos(2 * PI * (k + 0.5) / n), cz + rr * math.sin(2 * PI * (k + 0.5) / n)) for k in range(n)]
    y0, y1 = -1.95, 0.45
    for k in range(n):
        j = (k + 1) % n
        mb.face([(ring[k][0], y0, ring[k][1]), (ring[j][0], y0, ring[j][1]), (ring[j][0], y1, ring[j][1]), (ring[k][0], y1, ring[k][1])], (RED, RED_D)[k % 2], away=(0, -0.7, cz))
        mb.face([(ring[k][0], y0, ring[k][1]), (ring[j][0], y0, ring[j][1]), (0, y0 - 0.18, cz)], DARK, away=(0, 0, cz))
    for y in (-1.5, -0.6, 0.2):
        band = [(x * 1.03, cz + (z - cz) * 1.03) for x, z in ring]
        for k in range(n):
            j = (k + 1) % n
            mb.face([(band[k][0], y, band[k][1]), (band[j][0], y, band[j][1]), (band[j][0], y + 0.1, band[j][1]), (band[k][0], y + 0.1, band[k][1])], GOLD, away=(0, y + 0.05, cz))
    box(mb, -0.6, 0.6, -1.9, 0.4, 0.82, 1.0, DARK, skip=("-z", "+z"))
    # the funnel flares at its mouth, a gold dome behind it
    frustum(mb, 0, -1.45, 0.2, 0.2, 2.25, 2.85, 8, DARK)
    frustum(mb, 0, -1.45, 0.2, 0.36, 2.85, 3.25, 8, DARK, top=DARK)
    frustum(mb, 0, -1.45, 0.28, 0.2, 2.2, 2.3, 8, GOLD)
    frustum(mb, 0, -0.45, 0.3, 0.3, 2.25, 2.45, 8, GOLD)
    frustum(mb, 0, -0.45, 0.3, 0.12, 2.45, 2.65, 8, GOLD, top=GOLD)
    # the head lamp and a cow catcher
    box(mb, -0.2, 0.2, -2.05, -1.8, 2.3, 2.66, DARK, skip=("-y",))
    glow.face([(-0.17, -2.06, 2.33), (0.17, -2.06, 2.33), (0.17, -2.06, 2.63), (-0.17, -2.06, 2.63)], WARM2, hint=(0, -1, 0))
    for sx in (1, -1):
        mb.face([(0, -2.3, 0.2), (sx * 0.95, -2.02, 0.2), (sx * 0.95, -2.02, 0.82), (0, -2.12, 0.82)], (RED, GOLD)[0], hint=(sx * 0.3, -1, 0))
    # the cab: lit windows, a roof wider than its walls
    mb.box(-1.02, 1.02, 0.45, 2.15, 0.82, 2.72, GREEN_P, bottom=False, bevel=0.05)
    mb.box(-1.1, 1.1, 0.3, 2.25, 2.72, 2.88, RED_D, top=RED, bottom=False, bevel=0.06)
    for sx in (1, -1):
        x = sx * 1.03
        glow.face([(x, 0.75, 1.75), (x, 1.85, 1.75), (x, 1.85, 2.45), (x, 0.75, 2.45)], WARM, hint=(sx, 0, 0))
        mb.face([(sx * 1.035, 0.6, 1.2), (sx * 1.035, 2.0, 1.2), (sx * 1.035, 2.0, 1.34), (sx * 1.035, 0.6, 1.34)], GOLD, hint=(sx, 0, 0))
        glow.face([(sx * 0.55 - 0.22, 0.44, 1.95), (sx * 0.55 + 0.22, 0.44, 1.95), (sx * 0.55 + 0.22, 0.44, 2.45), (sx * 0.55 - 0.22, 0.44, 2.45)], WARM, hint=(0, -1, 0))
    mb.build("DECO_ParkFairLoco_body", parent=root)
    glow.build("DECO_ParkFairLoco_glow", parent=root)
    train_axles(root, "ParkFairLoco", (-1.25, 0.0, 1.3))
    return root

def build_wagon():
    L.new_scene()
    root = mk("ParkFairWagon_root", (0, 0, 0), display="PLAIN_AXES", size=1.0)
    mb, glow, cloth = MB(), MB(), MB()
    train_chassis(mb, glow, True)
    # an open tub with benches, a gold rail round it
    box(mb, -1.05, 1.05, -2.15, 2.15, 0.82, 1.0, TEAL, top=WOOD_D, skip=("-z",))
    for x0, x1, y0, y1 in ((-1.05, -0.93, -2.15, 2.15), (0.93, 1.05, -2.15, 2.15), (-0.93, 0.93, -2.15, -2.03), (-0.93, 0.93, 2.03, 2.15)):
        box(mb, x0, x1, y0, y1, 1.0, 1.6, TEAL, top=GOLD, skip=("-z",))
    for y in (-1.3, 0.0, 1.3):
        box(mb, -0.8, 0.8, y - 0.3, y + 0.3, 1.0, 1.32, RED, top=RED_D, skip=("-z",))
        box(mb, -0.8, 0.8, y + 0.2, y + 0.3, 1.32, 1.85, RED, skip=("-z",))
    for sx in (1, -1):
        mb.face([(sx * 1.06, -1.9, 1.1), (sx * 1.06, 1.9, 1.1), (sx * 1.06, 1.9, 1.38), (sx * 1.06, -1.9, 1.38)], YELLOW, hint=(sx, 0, 0))
        for y in (-2.09, 2.09):
            box(mb, sx * 0.99 - 0.04, sx * 0.99 + 0.04, y - 0.04, y + 0.04, 1.6, 2.5, GOLD, skip=("-z", "+z"))
    # the canopy: stripes across, scallops along both sides
    m = 8
    for i in range(m):
        y0, y1 = -2.3 + 4.6 * i / m, -2.3 + 4.6 * (i + 1) / m
        col = (RED, CREAM)[i % 2]
        for sx in (1, -1):
            cloth.face([(0, y0, 2.9), (0, y1, 2.9), (sx * 1.1, y1, 2.5), (sx * 1.1, y0, 2.5)], col, hint=(sx * 0.3, 0, 1))
            cloth.face([(sx * 1.1, y0, 2.5), (sx * 1.1, y1, 2.5), (sx * 1.1, (y0 + y1) / 2, 2.22)], (CREAM, RED)[i % 2], hint=(sx, 0, 0))
    for y, h in ((-2.3, -1), (2.3, 1)):
        cloth.face([(-1.1, y, 2.5), (1.1, y, 2.5), (0, y, 2.9)], RED, hint=(0, h, 0))
    cloth.face([(-1.1, -2.3, 2.5), (1.1, -2.3, 2.5), (1.1, 2.3, 2.5), (-1.1, 2.3, 2.5)], DARK, hint=DOWN)
    glow.face([(-0.5, -1.8, 2.49), (0.5, -1.8, 2.49), (0.5, 1.8, 2.49), (-0.5, 1.8, 2.49)], WARM, hint=DOWN)
    mb.build("DECO_ParkFairWagon_body", parent=root)
    glow.build("DECO_ParkFairWagon_glow", parent=root)
    cloth.build("DECO_ParkFairWagon_cloth", parent=root)
    train_axles(root, "ParkFairWagon", (-1.3, 1.3))
    return root

# ---------------------------------------------------------------- out

def export_fbx(path):
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')

def bbox(names=None):
    lo = [1e9] * 3
    hi = [-1e9] * 3
    for o in bpy.data.objects:
        if o.type != "MESH" or (names and not any(o.name.startswith(n) for n in names)): continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            for i in range(3):
                lo[i], hi[i] = min(lo[i], w[i]), max(hi[i], w[i])
    return [round(hi[i] - lo[i], 3) for i in range(3)], [round(v, 3) for v in lo], [round(v, 3) for v in hi]

def check_meshes():
    """Loose ends a build can leave: empty meshes, zero-area faces."""
    bad = []
    for o in bpy.data.objects:
        if o.type != "MESH": continue
        if not o.data.polygons: bad.append("%s empty" % o.name)
        thin = sum(1 for p in o.data.polygons if p.area < 1e-7)
        if thin: bad.append("%s: %d zero faces" % (o.name, thin))
    return bad

def build_scene():
    L.new_scene()
    root = mk("ARENA_ParkFair", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    build_floor(root); build_paint(root); build_bay_parts(root)
    build_fence(root); build_gate(root); build_island(root); build_strings(root)
    build_track(root); build_cross_posts(root); build_booths(root)
    build_wheel(root); build_carousel(root); build_tents(root); build_coaster(root)
    _, trees = build_outside(root)
    build_markers(root)
    assert not L._P["new"], "palette untouched"
    bpy.context.view_layer.update()
    bad = check_meshes()
    assert not bad, bad
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    per, total = L.stats()
    lamps = sum(v for k, v in per.items() if k.startswith("DECO_ParkFairBayLamp_"))
    groups = {k: v for k, v in per.items() if not k.startswith("DECO_ParkFairBayLamp_") and not k.startswith("DECO_ParkFair_gondola_")}
    groups["DECO_ParkFairBayLamp_* (%d)" % len(BAYS)] = lamps
    groups["DECO_ParkFair_gondola_* (12)"] = sum(v for k, v in per.items() if k.startswith("DECO_ParkFair_gondola_"))
    lot, lo, hi = bbox(["ROAD_ParkFair_floor", "SOLID_ParkFair_fence"])
    export_fbx(os.path.join(ART, "ParkFair.fbx"))
    markers = sorted(o.name for o in bpy.data.objects if o.type == "EMPTY" and not o.name.startswith(("MK_BAY_", "MK_SPAWN_")))
    return dict(tris=total, objects=dict(sorted(groups.items(), key=lambda kv: -kv[1])), lot_size=lot, trees=trees, markers=markers,
                fence_inner_radius=round(FENCE_R * math.cos(PI / FENCE_N), 3), fence_height=FENCE_H, track_radius=TRACK_R)

def main():
    plan_bays()
    plan_spawns()
    rep = dict(plan=verify_plan())
    L.new_scene()
    # the ground shader tells grass from gravel by the cell's colour: green over red and blue by a tenth
    kinds = {}
    for name, cols in (("grass", GRASS), ("gravel", GRAVEL), ("ballast", BALLAST), ("verge", VERGE)):
        for c in cols:
            r, g, b = snapped_rgb(c)
            green = g > max(r, b) * 1.1
            assert green == (name == "grass"), "%s %s snaps to %s" % (name, c, (r, g, b))
            kinds.setdefault(name, []).append("%02X%02X%02X" % (r, g, b))
    rep["ground_cells"] = kinds
    rep["scene"] = build_scene()
    for name, fn, file, want in (("loco", build_loco, "ParkFairLoco.fbx", [2.2, 4.6, 3.25]), ("wagon", build_wagon, "ParkFairWagon.fbx", [2.2, 4.6, 2.9])):
        fn()
        assert not L._P["new"], "palette untouched"
        bpy.context.view_layer.update()
        bad = check_meshes()
        assert not bad, bad
        size, lo, hi = bbox()
        per, total = L.stats()
        rep[name] = dict(raw=size, want=want, lo=lo, hi=hi, tris=total)
        export_fbx(os.path.join(ART, file))
    rep["train"] = dict(cars=4, length=round(4 * CAR_LEN + 3 * CAR_GAP, 2), pitch=CAR_LEN + CAR_GAP, half_width=TRAIN_HALF_W)
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("PARKFAIR", json.dumps(rep))

main()
