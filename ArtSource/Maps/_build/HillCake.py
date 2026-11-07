# TAÇ KAPMA map 2: "Dev Doğum Günü Pastası" (Map_Hill_02) - a giant three-tier birthday cake on a party table, warm
# afternoon light through the window.
#   tier 1  r 24, top at 0   (frosting lip 0.3 m at the edge, then the cake side drops 7 m to the plate)
#   tier 2  r 16, top at +2.5 (six striped candles stand on it as pillars, their flames flicker)
#   tier 3  r 8,  top at +5   (the King of the Hill ring, r 5.5, a crown in the middle)
#   a spiral icing ramp winds up clockwise: tier 1 -> tier 2 round tier 2's side, tier 2 -> tier 3 round tier 3's side
#   a rolling cherry (3 m) comes down the spiral every 20 s (MK_CHERRY_### is its path; HillCakeShow.cs rolls it)
#   backdrop: the plate, the gingham table (200 x 120), gift boxes, balloons, a party hat, a cup, the room and window
# One SumoArenaSet arena (ARENA_02_cake: MK_ARENA_CENTER, MK_SPAWN_1..8, MK_HILL scaled to the ring radius) like the
# sumo islands, so KingOfTheHillMode plays it as is.
# Usage: blender -b --factory-startup --python HillCake.py [-- render]
# Out: Assets/_Game/Art/Arenas/HillCake.fbx, ArtSource/Maps/HillCake.blend, ArtSource/Maps/_build/HillCake_report.json,
#      renders in ArtSource/Renders/Maps/HillCake_*.png (with "render")
# Colours snap to the nearest cell already on the city palette (the palette is never added to).
import sys, os, math, random, json
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "HillCake.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "HillCake.blend")
OUT_REPORT = os.path.join(HERE, "HillCake_report.json")
OUT_REN = os.path.join(BASE, "ArtSource", "Renders", "Maps")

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
L.new_scene()

UP = (0, 0, 1)
N = 120                      # wall facets round a tier (3 degrees each); ramps sit on the same angles
STEP = 360.0 / N
R1, R2, R3 = 24.0, 16.0, 8.0
Z1, Z2, Z3 = 0.0, 2.5, 5.0
Z_PLATE = -7.0               # tier 1's foot, the plate's surface
Z_TABLE = -7.6               # the tablecloth
Z_FLOOR = -128.0             # the room's floor
Z_CEIL = 262.0
HILL_R = 5.5
RW = 3.6                     # ramp width
# Ramp 1 (tier 1 -> 2): bottom at 60 deg, climbs clockwise to -60, flat landing on to -75.
RA1 = (60.0, -60.0, -75.0)
# Ramp 2 (tier 2 -> 3): bottom at -99, climbs clockwise to -229, a long landing on to -264 (a car needs its length
# to turn in off that tight bend; tier 3's rim is open along all of it).
RA2 = (-99.0, -229.0, -264.0)
CANDLE_R = 12.0
CANDLE_ANGLES = (-45.0, -18.0, 9.0, 36.0, 63.0, 88.0)
CHERRY_R = 1.5

# colours (palette cells)
CREAM, CREAM2, WHITE = "f4ecd8", "f0ece0", "f2f2ed"
BABY, LAV, PINK, RASP, MAGENTA = "a8d0ff", "e0c2ff", "f0b8c0", "ff73b3", "f2268c"
BUTTER, MUSTARD, TEAL = "f3e3a0", "d9ad33", "4aa58e"
GOLD, RED, CHERRY, CHERRY_HI = "d9ad33", "e63c32", "a82a22", "d62828"
LEAF, STEM = "4f8f45", "6b4a2e"
SPRINKLES = ("e63c32", "ffd933", "3380bf", "38853d", "ff8a1f", "ff2bd6", "22e6ff", "9a7fd6")

INFO = {"objects": {}, "markers": {}}
ROOT = mk("ARENA_02_cake", (0, 0, 0), display="PLAIN_AXES", size=3.0)


def P(r, a, z, cx=0.0, cy=0.0):
    t = math.radians(a)
    return (cx + r * math.cos(t), cy + r * math.sin(t), z)


def angles(a0, a1, step=STEP):
    n = max(1, int(round(abs(a1 - a0) / step)))
    return [a0 + (a1 - a0) * k / n for k in range(n + 1)]


def outward(a):
    t = math.radians(a)
    return (math.cos(t), math.sin(t), 0)


def build(mb, name, loc=(0, 0, 0)):
    ob = mb.build(name, loc=loc, parent=ROOT)
    INFO["objects"][name] = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    return ob


# ================================================================ helpers

def ring_wall(mb, r, rows, n=N, a0=0.0, a1=360.0):
    """Vertical wall round the centre, facing out; rows: (z0, z1, colfn(i))."""
    k = max(1, int(round(abs(a1 - a0) / (360.0 / n))))
    for i in range(k):
        a, b = a0 + (a1 - a0) * i / k, a0 + (a1 - a0) * (i + 1) / k
        h = outward((a + b) / 2)
        for (za, zb, cf) in rows:
            mb.face([P(r, a, za), P(r, b, za), P(r, b, zb), P(r, a, zb)], cf(i), hint=h)


def annulus(mb, r0, r1, z, colfn, n=N, a0=0.0, a1=360.0):
    k = max(1, int(round(abs(a1 - a0) / (360.0 / n))))
    for i in range(k):
        a, b = a0 + (a1 - a0) * i / k, a0 + (a1 - a0) * (i + 1) / k
        if r0 <= 1e-6:
            mb.face([(0, 0, z), P(r1, a, z), P(r1, b, z)], colfn(i), hint=UP)
        else:
            mb.face([P(r0, a, z), P(r1, a, z), P(r1, b, z), P(r0, b, z)], colfn(i), hint=UP)


def bead(mb, path, rb, h, colfn, closed=False, nprof=6, shell=3, caps=True):
    """Piped icing: a half tube along a path lying on a surface (its base edges on the surface, no bottom), pinched
    every `shell` points into shells."""
    m = len(path)
    rings = []
    for i, p in enumerate(path):
        if closed:
            q0, q1 = path[i - 1], path[(i + 1) % m]
        else:
            q0, q1 = path[max(i - 1, 0)], path[min(i + 1, m - 1)]
        tx, ty = q1[0] - q0[0], q1[1] - q0[1]
        ln = math.hypot(tx, ty)
        sx, sy = -ty / ln, tx / ln
        k = 0.82 if (shell and i % shell == 0) else 1.0
        ring = []
        for j in range(nprof + 1):
            ph = math.pi * j / nprof
            ring.append((p[0] + sx * rb * k * math.cos(ph), p[1] + sy * rb * k * math.cos(ph), p[2] + h * k * math.sin(ph)))
        rings.append(ring)
    segs = m if closed else m - 1
    for i in range(segs):
        A, B = rings[i], rings[(i + 1) % m]
        pa, pb = path[i], path[(i + 1) % m]
        c = ((pa[0] + pb[0]) / 2, (pa[1] + pb[1]) / 2, (pa[2] + pb[2]) / 2 - 0.01)
        for j in range(nprof):
            mb.face([A[j], A[j + 1], B[j + 1], B[j]], colfn(i), away=c)
    if caps and not closed:
        for idx, other in ((0, 1), (m - 1, m - 2)):
            p, q = path[idx], path[other]
            mb.face(rings[idx], colfn(0), hint=(p[0] - q[0], p[1] - q[1], 0))


def circle_path(r, z, a0, a1, step=1.0, cx=0.0, cy=0.0):
    return [P(r, a, z, cx, cy) for a in angles(a0, a1, step)]


def revolve(mb, cx, cy, z0, prof, n, colfn, a0=0.0):
    """Surface of revolution; prof: (r, z) bottom to top on the outside. colfn(segment, i)."""
    for s in range(len(prof) - 1):
        (ra, za), (rb, zb) = prof[s], prof[s + 1]
        dr, dz = rb - ra, zb - za
        for i in range(n):
            a, b = a0 + 360.0 * i / n, a0 + 360.0 * (i + 1) / n
            m = math.radians((a + b) / 2)
            hint = (dz * math.cos(m), dz * math.sin(m), -dr)
            mb.face([P(ra, a, z0 + za, cx, cy), P(ra, b, z0 + za, cx, cy), P(rb, b, z0 + zb, cx, cy), P(rb, a, z0 + zb, cx, cy)],
                    colfn(s, i), hint=hint)


def sphere(mb, c, rx, ry, rz, nu, nv, colfn):
    top = (c[0], c[1], c[2] + rz)
    bot = (c[0], c[1], c[2] - rz)
    rings = []
    for j in range(1, nv):
        th = math.pi * j / nv
        rings.append([(c[0] + rx * math.sin(th) * math.cos(2 * math.pi * i / nu), c[1] + ry * math.sin(th) * math.sin(2 * math.pi * i / nu),
                       c[2] + rz * math.cos(th)) for i in range(nu)])
    for i in range(nu):
        mb.face([top, rings[0][i], rings[0][(i + 1) % nu]], colfn(0, i), away=c)
    for j in range(len(rings) - 1):
        for i in range(nu):
            k = (i + 1) % nu
            mb.face([rings[j][i], rings[j + 1][i], rings[j + 1][k], rings[j][k]], colfn(j + 1, i), away=c)
    for i in range(nu):
        mb.face([bot, rings[-1][(i + 1) % nu], rings[-1][i]], colfn(nv - 1, i), away=c)


def obox(mb, cx, cy, ang, hl, hw, z0, z1, col, top=None, skip=("-z",)):
    """Box turned `ang` degrees about Z, half length hl (along its X), half width hw; skip: faces left out."""
    t = math.radians(ang)
    ux, uy, vx, vy = math.cos(t), math.sin(t), -math.sin(t), math.cos(t)

    def p(s, w, z):
        return (cx + ux * s * hl + vx * w * hw, cy + uy * s * hl + vy * w * hw, z)
    c = (cx, cy, (z0 + z1) / 2)
    if "+z" not in skip:
        mb.face([p(-1, -1, z1), p(1, -1, z1), p(1, 1, z1), p(-1, 1, z1)], top or col, hint=UP)
    if "-z" not in skip:
        mb.face([p(-1, -1, z0), p(1, -1, z0), p(1, 1, z0), p(-1, 1, z0)], col, hint=(0, 0, -1))
    for (a, b, key) in (((1, -1), (1, 1), "+x"), ((-1, 1), (-1, -1), "-x"), ((1, 1), (-1, 1), "+y"), ((-1, -1), (1, -1), "-y")):
        if key in skip:
            continue
        mb.face([p(a[0], a[1], z0), p(b[0], b[1], z0), p(b[0], b[1], z1), p(a[0], a[1], z1)], col, away=c)


def box(mb, x0, x1, y0, y1, z0, z1, col, top=None, skip=("-z",)):
    obox(mb, (x0 + x1) / 2, (y0 + y1) / 2, 0.0, (x1 - x0) / 2, (y1 - y0) / 2, z0, z1, col, top, skip)


def tube(mb, pts, r, col, n=5, caps=True):
    """Thin round tube through 3D points (strings, stems)."""
    rings = []
    for i, p in enumerate(pts):
        q0, q1 = Vector(pts[max(i - 1, 0)]), Vector(pts[min(i + 1, len(pts) - 1)])
        t = (q1 - q0).normalized()
        a = t.cross(Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))).normalized()
        b = t.cross(a).normalized()
        rings.append([Vector(p) + (a * math.cos(2 * math.pi * k / n) + b * math.sin(2 * math.pi * k / n)) * r for k in range(n)])
    for i in range(len(pts) - 1):
        c = (Vector(pts[i]) + Vector(pts[i + 1])) / 2
        for k in range(n):
            j = (k + 1) % n
            mb.face([tuple(rings[i][k]), tuple(rings[i][j]), tuple(rings[i + 1][j]), tuple(rings[i + 1][k])], col, away=tuple(c))
    if caps:
        mb.face([tuple(v) for v in rings[0]], col, hint=tuple(Vector(pts[0]) - Vector(pts[1])))
        mb.face([tuple(v) for v in rings[-1]], col, hint=tuple(Vector(pts[-1]) - Vector(pts[-2])))


def dome_dot(mb, R, a, z, rd, col, off=0.02, rise=0.1, n=6):
    """A domed dot on a tier's wall facet centred at angle a (parallel to the facet, a little off it)."""
    i = math.floor(a / STEP)
    mid = (i + 0.5) * STEP
    m = math.radians(mid)
    nx, ny = math.cos(m), math.sin(m)
    tx, ty = -ny, nx
    d = R * math.cos(math.radians(STEP / 2))
    c0 = (nx * (d + off), ny * (d + off))
    apex = (nx * (d + off + rise), ny * (d + off + rise), z)
    ring = [(c0[0] + tx * rd * math.cos(2 * math.pi * k / n), c0[1] + ty * rd * math.cos(2 * math.pi * k / n), z + rd * math.sin(2 * math.pi * k / n))
            for k in range(n)]
    for k in range(n):
        mb.face([ring[k], ring[(k + 1) % n], apex], col, hint=(nx, ny, 0))


class Poisson:
    def __init__(self, d):
        self.d, self.g = d, {}

    def ok(self, x, y):
        gx, gy = int(math.floor(x / self.d)), int(math.floor(y / self.d))
        for i in range(gx - 1, gx + 2):
            for j in range(gy - 1, gy + 2):
                for (px, py) in self.g.get((i, j), ()):
                    if (px - x) ** 2 + (py - y) ** 2 < self.d * self.d:
                        return False
        return True

    def add(self, x, y):
        self.g.setdefault((int(math.floor(x / self.d)), int(math.floor(y / self.d))), []).append((x, y))


def in_arc(a, a0, a1):
    """a within the arc going counter-clockwise from a0 to a1 (degrees)."""
    a, a0, a1 = a % 360, a0 % 360, a1 % 360
    return a0 <= a <= a1 if a0 <= a1 else (a >= a0 or a <= a1)


def ramp_z(ra, z0, z1, a):
    bot, top, land = ra
    t = (bot - a) / (bot - top)
    return z0 + (z1 - z0) * min(1.0, max(0.0, t))


# ================================================================ the cake
def tiers():
    # --- decks (ROAD): tier 1 from tier 2's foot to the edge, tier 2 from tier 3's foot, tier 3 whole with the ring band
    mb = MB()
    annulus(mb, R2, R1, Z1, lambda i: CREAM)
    build(mb, "ROAD_HillCakeTier1")
    mb = MB()
    annulus(mb, R3, R2, Z2, lambda i: CREAM2)
    build(mb, "ROAD_HillCakeTier2")
    mb = MB()
    annulus(mb, 0.0, 2.6, Z3, lambda i: WHITE, n=60)
    annulus(mb, 2.6, HILL_R - 0.3, Z3, lambda i: WHITE, n=60)
    annulus(mb, HILL_R - 0.3, HILL_R + 0.3, Z3, lambda i: RASP if (i // 2) % 2 == 0 else GOLD, n=60)
    annulus(mb, HILL_R + 0.3, R3, Z3, lambda i: WHITE, n=N)
    build(mb, "ROAD_HillCakeTier3")

    # --- sides (SOLID): tier 1 baby blue over a cream foot band, tier 2 lavender/white stripes, tier 3 pink
    mb = MB()
    ring_wall(mb, R1, [(Z_PLATE, Z_PLATE + 0.9, lambda i: CREAM), (Z_PLATE + 0.9, Z1, lambda i: BABY)])
    ring_wall(mb, R2, [(Z1, Z2, lambda i: LAV if (i // 2) % 2 == 0 else CREAM2)])
    ring_wall(mb, R3, [(Z2, Z3, lambda i: PINK)])
    build(mb, "SOLID_HillCakeTierSides")

    # --- lips and borders (SOLID): tier 1's frosting lip all round (0.3 m), tier 2 / 3 rims open where the ramps land,
    # the shell borders at the foot of tiers 2 and 3 (left out under the ramps)
    mb = MB()
    bead(mb, circle_path(R1 - 0.3, Z1, 0, 360, 1.0)[:-1], 0.3, 0.36, lambda i: WHITE, closed=True)
    bead(mb, circle_path(R2 - 0.3, Z2, -48, 279, 1.0), 0.3, 0.36, lambda i: WHITE)
    bead(mb, circle_path(R3 - 0.3, Z3, 153, 390, 1.0), 0.28, 0.32, lambda i: PINK)
    bead(mb, circle_path(R2 + 0.08, Z1, 63, 282, 1.0), 0.3, 0.32, lambda i: LAV)
    bead(mb, circle_path(R3 + 0.08, Z2, 264, 453, 1.0), 0.26, 0.28, lambda i: PINK)
    build(mb, "SOLID_HillCakeLips")

    # --- decoration on the sides (DECO): swags with rosettes on tier 1, polka dots, the foot border on the plate
    mb = MB()
    nsw = 30
    for k in range(nsw):
        a0, a1 = 360.0 * k / nsw, 360.0 * (k + 1) / nsw
        pts = angles(a0, a1, 1.0)
        top, bot = [], []
        for j, a in enumerate(pts):
            t = j / (len(pts) - 1)
            s = math.sin(math.pi * t)
            top.append(P(R1 + 0.08, a, -0.15 - 0.9 * s))
            bot.append(P(R1 + 0.08, a, -0.65 - 1.7 * s))
        for j in range(len(pts) - 1):
            mb.face([bot[j], bot[j + 1], top[j + 1], top[j]], WHITE, hint=outward((pts[j] + pts[j + 1]) / 2))
        sphere(mb, P(R1 + 0.22, a0, -0.45), 0.34, 0.34, 0.34, 8, 5, lambda j, i: RASP)
    for k in range(40):
        a = 360.0 * k / 40 + 4.5
        dome_dot(mb, R1, a, -3.4 if k % 2 == 0 else -5.0, 0.42, PINK if k % 2 == 0 else BUTTER)
    for k in range(60):
        a = 360.0 * k / 60 + 1.5
        if in_arc(a, 90.0, 267.0):
            continue
        dome_dot(mb, R3, a, 3.6 if k % 2 == 0 else 4.2, 0.17, WHITE, off=0.015, rise=0.06)
    bead(mb, circle_path(R1 + 0.1, Z_PLATE, 0, 360, 1.0)[:-1], 0.38, 0.4, lambda i: CREAM, closed=True)
    build(mb, "DECO_HillCakeSideDecor")


def ramps():
    """The spiral icing ramp: two pieces round tiers 2 and 3, climbing clockwise, a flat landing at the top, a piped
    lip on the outer edge and across the landing's end."""
    for idx, (ra, rin, z0, z1) in enumerate(((RA1, R2, Z1, Z2), (RA2, R3, Z2, Z3)), 1):
        rout = rin + RW
        rmid = rin + RW / 2
        bot, top, land = ra
        angs = angles(bot, land)
        mb = MB()
        for j in range(len(angs) - 1):
            a, b = angs[j], angs[j + 1]
            za, zb = ramp_z(ra, z0, z1, a), ramp_z(ra, z0, z1, b)
            band = (j // 3) % 2
            mb.face([P(rin, a, za), P(rmid, a, za), P(rmid, b, zb), P(rin, b, zb)], RASP if band else PINK, hint=UP)
            mb.face([P(rmid, a, za), P(rout, a, za), P(rout, b, zb), P(rmid, b, zb)], RASP if band else PINK, hint=UP)
        build(mb, "ROAD_HillCakeSpiral%d" % idx)
        mb = MB()
        for j in range(len(angs) - 1):
            a, b = angs[j], angs[j + 1]
            za, zb = ramp_z(ra, z0, z1, a), ramp_z(ra, z0, z1, b)
            mb.face([P(rout, a, z0), P(rout, b, z0), P(rout, b, zb), P(rout, a, za)], RASP, hint=outward((a + b) / 2))
        t = math.radians(land)
        mb.face([P(rin, land, z0), P(rout, land, z0), P(rout, land, z1), P(rin, land, z1)], RASP, hint=(math.sin(t), -math.cos(t), 0))
        # the lip along the outer edge, and across the end of the landing
        lip = [P(rout - 0.3, a, ramp_z(ra, z0, z1, a)) for a in angles(bot, land + 1.0, 1.0)]
        bead(mb, lip, 0.3, 0.36, lambda i: WHITE)
        # (ramp 2's stops short of tier 3, so a car curving in off the landing does not catch it: its turning circle is
        # about as big as tier 3, which is also why tier 3's rim stays open from 30 to 153 degrees)
        endp = [P(r, land + 1.0, z1) for r in ((rin + 0.35, rin + 1.2, rin + 2.1, rout - 0.6) if idx == 1 else (rin + 1.4, rin + 2.1, rout - 0.6))]
        bead(mb, endp, 0.3, 0.36, lambda i: WHITE, shell=0)
        sphere(mb, P(rout - 0.35, land + 0.8, z1 + 0.25), 0.55, 0.55, 0.5, 8, 5, lambda j, i: RASP)
        build(mb, "SOLID_HillCakeSpiral%dSide" % idx)


def candles():
    stripes = ((WHITE, RASP), (WHITE, "4f7fb0"), (BUTTER, "38853d"), (WHITE, "ff8a1f"), (LAV, "7a4fc9"), (WHITE, RED))
    holders = (BUTTER, PINK, "cdb7e6", LAV, BABY, RASP)
    flames = []
    for k, a in enumerate(CANDLE_ANGLES):
        cx, cy, _ = P(CANDLE_R, a, 0)
        mb = MB()
        z = Z2
        # a flower-shaped holder (no bottom)
        n = 20
        outer = [(cx + (0.75 if i % 2 == 0 else 0.62) * math.cos(2 * math.pi * i / n), cy + (0.75 if i % 2 == 0 else 0.62) * math.sin(2 * math.pi * i / n))
                 for i in range(n)]
        for i in range(n):
            p, q = outer[i], outer[(i + 1) % n]
            mb.face([(p[0], p[1], z), (q[0], q[1], z), (q[0], q[1], z + 0.25), (p[0], p[1], z + 0.25)], holders[k], away=(cx, cy, z + 0.1))
        ring_in = [(cx + 0.5 * math.cos(2 * math.pi * i / 12), cy + 0.5 * math.sin(2 * math.pi * i / 12)) for i in range(12)]
        # holder's top: from the scalloped edge in to the candle's foot (fan between the outline and the candle)
        for i in range(n):
            p, q = outer[i], outer[(i + 1) % n]
            ca = math.atan2((p[1] + q[1]) / 2 - cy, (p[0] + q[0]) / 2 - cx)
            mb.face([(p[0], p[1], z + 0.25), (q[0], q[1], z + 0.25), (cx + 0.5 * math.cos(ca), cy + 0.5 * math.sin(ca), z + 0.25)], holders[k], hint=UP)
        # body: diagonal stripes
        rows, nseg = 11, 12
        zb, zt = z + 0.25, z + 3.75
        for row in range(rows):
            za, zc = zb + (zt - zb) * row / rows, zb + (zt - zb) * (row + 1) / rows
            for i in range(nseg):
                a0, a1 = 360.0 * i / nseg, 360.0 * (i + 1) / nseg
                col = stripes[k][((i + row) // 2) % 2]
                mb.face([P(0.5, a0, za, cx, cy), P(0.5, a1, za, cx, cy), P(0.5, a1, zc, cx, cy), P(0.5, a0, zc, cx, cy)], col, hint=outward((a0 + a1) / 2))
        # melted top: a soft rim, a dished pool, drips down the side
        revolve(mb, cx, cy, zt, [(0.5, 0.0), (0.46, 0.12), (0.36, 0.14), (0.2, 0.08), (0.0, 0.07)], nseg, lambda s, i: stripes[k][0])
        for d in range(4):
            da = 360.0 * d / 4 + 20 * k
            ln = 0.4 + 0.25 * ((d + k) % 3)
            m = math.radians(da)
            nx, ny = math.cos(m), math.sin(m)
            tx, ty = -ny, nx
            r = 0.53
            base = (cx + nx * r, cy + ny * r)
            pts = [(base[0] + tx * 0.12, base[1] + ty * 0.12, zt + 0.02), (base[0] - tx * 0.12, base[1] - ty * 0.12, zt + 0.02),
                   (base[0] - tx * 0.09, base[1] - ty * 0.09, zt - ln), (base[0], base[1], zt - ln - 0.12), (base[0] + tx * 0.09, base[1] + ty * 0.09, zt - ln)]
            mb.face(pts, stripes[k][0], hint=(nx, ny, 0))
        # wick
        tube(mb, [(cx, cy, zt + 0.07), (cx + 0.03, cy, zt + 0.3), (cx + 0.05, cy + 0.02, zt + 0.45)], 0.05, "2a2a2a", n=5)
        build(mb, "SOLID_HillCakeCandle_%d" % (k + 1))
        # the flame (origin at its foot, so it can flicker by scale)
        fz = zt + 0.36
        fm = MB()
        revolve(fm, 0, 0, 0, [(0.0, 0.0), (0.22, 0.12), (0.32, 0.38), (0.26, 0.7), (0.12, 1.02), (0.0, 1.3)], 10, lambda s, i: "ffe27a")
        revolve(fm, 0, 0, -0.05, [(0.0, 0.0), (0.26, 0.11), (0.3, 0.25), (0.16, 0.45), (0.0, 0.55)], 8, lambda s, i: "ff591a", a0=18)
        flames.append(build(fm, "DECO_HillCakeFlame_%d" % (k + 1), loc=(cx + 0.05, cy + 0.02, fz)))
    return flames


def cherry_model():
    mb = MB()
    nu, nv = 14, 9
    rings = []
    for j in range(1, nv):
        th = math.pi * j / nv
        r = CHERRY_R * math.sin(th)
        z = CHERRY_R * math.cos(th)
        if j == 1:
            z -= 0.18          # the dimple where the stem goes in
        rings.append([(r * math.cos(2 * math.pi * i / nu), r * math.sin(2 * math.pi * i / nu), z) for i in range(nu)])
    top = (0, 0, CHERRY_R - 0.3)
    bot = (0, 0, -CHERRY_R)

    def col(j, i):
        return CHERRY_HI if (j in (1, 2) and i in (2, 3, 4)) else CHERRY
    for i in range(nu):
        mb.face([top, rings[0][i], rings[0][(i + 1) % nu]], col(0, i), hint=UP)
    for j in range(len(rings) - 1):
        for i in range(nu):
            k = (i + 1) % nu
            mb.face([rings[j][i], rings[j + 1][i], rings[j + 1][k], rings[j][k]], col(j + 1, i), away=(0, 0, 0))
    for i in range(nu):
        mb.face([bot, rings[-1][(i + 1) % nu], rings[-1][i]], CHERRY, hint=(0, 0, -1))
    stem = [(0, 0, CHERRY_R - 0.32), (0.05, 0.0, CHERRY_R + 0.3), (0.22, 0.0, CHERRY_R + 0.9), (0.5, 0.0, CHERRY_R + 1.35), (0.85, 0.0, CHERRY_R + 1.55)]
    tube(mb, stem, 0.09, STEM, n=6)
    # a leaf at the stem's top (a shallow fold, not a flat card)
    lx, lz = 0.85, CHERRY_R + 1.55
    leaf = [(lx, 0, lz), (lx + 0.35, 0.28, lz + 0.12), (lx + 0.9, 0.3, lz + 0.2), (lx + 1.3, 0.0, lz + 0.15), (lx + 0.9, -0.3, lz + 0.2), (lx + 0.35, -0.28, lz + 0.12)]
    spine = [(lx, 0, lz + 0.04), (lx + 1.3, 0.0, lz + 0.19)]
    for (a, b) in ((leaf[0], leaf[1]), (leaf[1], leaf[2]), (leaf[2], leaf[3])):
        mb.face([a, b, spine[1]], LEAF, hint=(0, 0.3, 1))
    for (a, b) in ((leaf[3], leaf[4]), (leaf[4], leaf[5]), (leaf[5], leaf[0])):
        mb.face([a, b, spine[0] if a is leaf[5] else spine[1]], LEAF, hint=(0, -0.3, 1))
    return mb


def cherry_path():
    """The cherry's path (its centre): from the top landing down ramp 2, across tier 2, down ramp 1, over tier 1 and
    off the edge; MK_CHERRY_### every few metres."""
    pts = []
    bot2, top2, land2 = RA2
    rm2 = R3 + RW / 2
    for a in angles(land2 + 6.0, bot2, 3.0):
        pts.append(P(rm2, a, ramp_z(RA2, Z2, Z3, a) + CHERRY_R))
    bot1, top1, land1 = RA1
    rm1 = R2 + RW / 2
    a_end = land1 + 13.0       # onto ramp 1's landing, near its top
    legs = [((bot2, rm2), (-72.0, 14.0), 8), ((-72.0, 14.0), (a_end, rm1), 8)]
    for (a0, r0), (a1, r1), n in legs:
        for k in range(1, n + 1):
            t = k / n
            s = t * t * (3 - 2 * t)
            pts.append(P(r0 + (r1 - r0) * s, a0 + (a1 - a0) * t, Z2 + CHERRY_R))
    for a in angles(a_end + 3.0, bot1, 3.0):
        pts.append(P(rm1, a, ramp_z(RA1, Z1, Z2, a) + CHERRY_R))
    # run-off over tier 1, over the lip and past the edge
    for k in range(1, 11):
        t = k / 10
        a = bot1 + 16.0 * t
        r = rm1 + (R1 + 2.5 - rm1) * t
        lift = 0.36 * max(0.0, 1.0 - abs(r - (R1 - 0.3)) / 1.6)
        pts.append(P(r, a, Z1 + CHERRY_R + lift))
    return pts


# ================================================================ the plate, the table, the party things
def plate():
    mb = MB()
    annulus(mb, R1, 27.0, Z_PLATE, lambda i: "efefea", n=96)
    prof = [(27.0, 0.0), (28.6, 0.18), (29.9, 0.45), (30.7, 0.68), (31.0, 0.72), (31.2, 0.55), (31.25, -0.6)]
    revolve(mb, 0, 0, Z_PLATE, prof, 96, lambda s, i: GOLD if s in (3, 4) else "efefea")
    build(mb, "SOLID_HillCakePlate")
    # strawberries round the cake's foot
    mb = MB()
    for k in range(24):
        a = 15.0 * k + 7.5
        cx, cy, _ = P(25.6, a, 0)
        z = Z_PLATE
        prof = [(0.55, 0.0), (0.8, 0.35), (0.85, 0.75), (0.68, 1.2), (0.36, 1.6), (0.0, 1.8)]
        revolve(mb, cx, cy, z, prof, 8, lambda s, i: RED if (s + i) % 5 else "d62828", a0=k * 7)
        for j in range(5):
            la = math.radians(72 * j + 13 * k)
            tip = (cx + 1.25 * math.cos(la), cy + 1.25 * math.sin(la), z + 0.04 + 0.012 * j)
            s1 = (cx + 0.5 * math.cos(la - 0.45), cy + 0.5 * math.sin(la - 0.45), z + 0.04 + 0.012 * j)
            s2 = (cx + 0.5 * math.cos(la + 0.45), cy + 0.5 * math.sin(la + 0.45), z + 0.04 + 0.012 * j)
            mb.face([s1, tip, s2], LEAF, hint=UP)
    build(mb, "DECO_HillCakeStrawberries")


TABLE_X, TABLE_Y = 100.0, 60.0
GIFTS = [  # (cx, cy, yaw, sx, sy, h, box colour, ribbon colour)
    (-64.0, 34.0, 12.0, 30.0, 26.0, 24.0, MAGENTA, BUTTER),
    (62.0, -30.0, -8.0, 26.0, 26.0, 20.0, "4f7fb0", WHITE),
]
HAT = (34.0, 44.0)
CUP = (-40.0, -38.0)
PLATES = (80.0, 34.0)
SMALL_GIFT = (-30.0, 46.0)


def table():
    mb = MB()
    cell = 8.0
    nx, ny = int(2 * TABLE_X / cell), int(2 * TABLE_Y / cell)
    for i in range(nx):
        for j in range(ny):
            x0, y0 = -TABLE_X + i * cell, -TABLE_Y + j * cell
            c = MUSTARD if (i % 2 == 0 and j % 2 == 0) else (BUTTER if (i % 2 == 0 or j % 2 == 0) else "efefea")
            mb.face([(x0, y0, Z_TABLE), (x0 + cell, y0, Z_TABLE), (x0 + cell, y0 + cell, Z_TABLE), (x0, y0 + cell, Z_TABLE)], c, hint=UP)
    build(mb, "ROAD_HillCakeTable")
    # the cloth's hanging sides (scalloped hem) and the table's legs
    mb = MB()
    drop = 16.0
    for side in range(4):
        if side in (0, 1):
            ln, n = 2 * TABLE_X, nx
        else:
            ln, n = 2 * TABLE_Y, ny
        for i in range(n):
            u0, u1 = -ln / 2 + i * cell, -ln / 2 + (i + 1) * cell
            c = MUSTARD if i % 2 == 0 else BUTTER
            zs = [Z_TABLE - drop - 1.6 * math.sin(math.pi * t) for t in (0.0, 0.25, 0.5, 0.75, 1.0)]
            us = [u0 + (u1 - u0) * t for t in (0.0, 0.25, 0.5, 0.75, 1.0)]
            if side == 0:
                pts = [(u, -TABLE_Y, z) for u, z in zip(us, zs)] + [(u1, -TABLE_Y, Z_TABLE), (u0, -TABLE_Y, Z_TABLE)]
                h = (0, -1, 0)
            elif side == 1:
                pts = [(u, TABLE_Y, z) for u, z in zip(us, zs)] + [(u1, TABLE_Y, Z_TABLE), (u0, TABLE_Y, Z_TABLE)]
                h = (0, 1, 0)
            elif side == 2:
                pts = [(-TABLE_X, u, z) for u, z in zip(us, zs)] + [(-TABLE_X, u1, Z_TABLE), (-TABLE_X, u0, Z_TABLE)]
                h = (-1, 0, 0)
            else:
                pts = [(TABLE_X, u, z) for u, z in zip(us, zs)] + [(TABLE_X, u1, Z_TABLE), (TABLE_X, u0, Z_TABLE)]
                h = (1, 0, 0)
            mb.face(pts, c, hint=h)
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * (TABLE_X - 9), sy * (TABLE_Y - 9)
            prof = [(3.0, 0.0), (3.4, 6.0), (2.4, 14.0), (2.2, 40.0), (3.6, 52.0), (2.4, 64.0), (2.6, 84.0), (3.8, 92.0),
                    (4.2, Z_TABLE - drop - Z_FLOOR + 0.5)]
            revolve(mb, cx, cy, Z_FLOOR, prof, 10, lambda s, i: "8a4a22" if s in (3, 4, 6, 7) else "b07a45")
    build(mb, "SOLID_HillCakeTableSides")


def gift_box(mb, cx, cy, yaw, sx, sy, h, col, rib):
    z0 = Z_TABLE
    lid = 3.0
    hx, hy = sx / 2, sy / 2
    obox(mb, cx, cy, yaw, hx, hy, z0, z0 + h - lid, col, skip=("-z", "+z"))
    obox(mb, cx, cy, yaw, hx + 0.8, hy + 0.8, z0 + h - lid, z0 + h, col, skip=("-z",))
    t = math.radians(yaw)
    ux, uy, vx, vy = math.cos(t), math.sin(t), -math.sin(t), math.cos(t)
    rw = 1.6
    zt = z0 + h

    def L2(s, w):
        return (cx + ux * s + vx * w, cy + uy * s + vy * w)
    # ribbons down the four sides (box and lid), a little proud of them, and the cross over the top (two heights)
    for (along_u, half_other, half_along) in ((True, hy, hx), (False, hx, hy)):
        for sgn in (-1, 1):
            for (off, za, zb) in ((half_other + 0.12, z0, zt - lid), (half_other + 0.92, zt - lid, zt)):
                if along_u:
                    a, b = L2(-rw / 2, sgn * off), L2(rw / 2, sgn * off)
                    h_ = (vx * sgn, vy * sgn, 0)
                else:
                    a, b = L2(sgn * off, -rw / 2), L2(sgn * off, rw / 2)
                    h_ = (ux * sgn, uy * sgn, 0)
                mb.face([(a[0], a[1], za), (b[0], b[1], za), (b[0], b[1], zb), (a[0], a[1], zb)], rib, hint=h_)
    for k, (along_u, lift) in enumerate(((True, 0.06), (False, 0.12))):
        if along_u:
            q = [L2(-rw / 2, -hy - 0.92), L2(rw / 2, -hy - 0.92), L2(rw / 2, hy + 0.92), L2(-rw / 2, hy + 0.92)]
        else:
            q = [L2(-hx - 0.92, -rw / 2), L2(hx + 0.92, -rw / 2), L2(hx + 0.92, rw / 2), L2(-hx - 0.92, rw / 2)]
        mb.face([(p[0], p[1], zt + lift) for p in q], rib, hint=UP)
        # the ribbon's edges over the lid's top edge
        for p, qq in ((q[0], q[1]), (q[2], q[3])):
            mb.face([(p[0], p[1], zt), (qq[0], qq[1], zt), (qq[0], qq[1], zt + lift), (p[0], p[1], zt + lift)], rib,
                    away=(cx, cy, zt))
    # the bow: two loops, a knot, two tails
    zb = zt + 0.12
    for sgn in (-1, 1):
        c = (cx + ux * sgn * 2.6, cy + uy * sgn * 2.6, zb + 1.7)
        sphere(mb, c, 2.6, 1.0, 1.7, 10, 6, lambda j, i: rib)
        tail = [L2(sgn * 0.6, 0.4), L2(sgn * 3.8, 2.6), L2(sgn * 4.6, 1.6), L2(sgn * 0.8, -0.2)]
        mb.face([(p[0], p[1], zb + 0.05 + 0.02 * (sgn + 1)) for p in tail], rib, hint=UP)
    sphere(mb, (cx, cy, zb + 1.2), 1.1, 1.1, 1.1, 8, 5, lambda j, i: rib)
    return (cx, cy, zb + 2.3)


def party_things():
    anchors = []
    mb = MB()
    for g in GIFTS:
        anchors.append(gift_box(mb, *g))
    # a small yellow box stacked on the blue one (offset and turned; no bottom, a hair above)
    cx, cy = SMALL_GIFT
    z0 = Z_TABLE
    obox(mb, cx, cy, 31.0, 6.5, 5.5, z0, z0 + 8.0, BUTTER, skip=("-z", "+z"))
    obox(mb, cx, cy, 31.0, 7.0, 6.0, z0 + 8.0, z0 + 10.0, BUTTER, top=BUTTER, skip=("-z",))
    t = math.radians(31.0)
    for (s, w, hl, hw) in ((0, 0, 7.1, 0.8), (0, 0, 0.8, 6.1)):
        obox(mb, cx, cy, 31.0, hl, hw, z0 + 10.0, z0 + 10.08 + (0.06 if hl < 1 else 0.0), RASP, skip=("-z",))
    sphere(mb, (cx, cy, z0 + 10.9), 1.3, 1.3, 0.9, 8, 5, lambda j, i: RASP)
    build(mb, "SOLID_HillCakeGiftBox")

    # a party hat, a cup with juice, a stack of paper plates
    mb = MB()
    hx, hy = HAT
    prof = [(7.0, 0.0), (5.6, 4.0), (4.2, 8.0), (2.8, 12.0), (1.4, 16.0), (0.25, 19.6)]
    revolve(mb, hx, hy, Z_TABLE, prof, 16, lambda s, i: (MAGENTA, BUTTER, "3380bf")[((i + s) // 2) % 3])
    sphere(mb, (hx, hy, Z_TABLE + 20.6), 1.9, 1.9, 1.9, 10, 6, lambda j, i: WHITE if (i + j) % 2 else BUTTER)
    cx, cy = CUP
    prof = [(5.0, 0.0), (5.6, 5.0), (6.2, 10.0), (6.6, 14.0), (6.9, 14.3)]
    revolve(mb, cx, cy, Z_TABLE, prof, 16, lambda s, i: (WHITE if i % 2 else "3380bf") if s < 3 else WHITE)
    inner = [(6.5, 14.3), (6.2, 13.2), (5.9, 12.0)]
    # the cup's inside wall (facing in) and the juice
    for s in range(len(inner) - 1):
        (ra, za), (rb, zb2) = inner[s], inner[s + 1]
        for i in range(16):
            a, b = 22.5 * i, 22.5 * (i + 1)
            m = math.radians((a + b) / 2)
            mb.face([P(ra, a, Z_TABLE + za, cx, cy), P(ra, b, Z_TABLE + za, cx, cy), P(rb, b, Z_TABLE + zb2, cx, cy), P(rb, a, Z_TABLE + zb2, cx, cy)],
                    WHITE, hint=(-math.cos(m), -math.sin(m), 0))
    annulus_c = [P(6.5, 22.5 * i, Z_TABLE + 14.3, cx, cy) for i in range(16)]
    outer_c = [P(6.9, 22.5 * i, Z_TABLE + 14.3, cx, cy) for i in range(16)]
    for i in range(16):
        j = (i + 1) % 16
        mb.face([annulus_c[i], outer_c[i], outer_c[j], annulus_c[j]], WHITE, hint=UP)
    mb.face([P(5.9, 22.5 * i, Z_TABLE + 12.0, cx, cy) for i in range(16)], "ff8a1f", hint=UP)
    tube(mb, [(cx + 2.0, cy, Z_TABLE + 11.0), (cx + 4.0, cy + 0.6, Z_TABLE + 19.0), (cx + 4.4, cy + 0.6, Z_TABLE + 22.0), (cx + 6.4, cy + 0.6, Z_TABLE + 23.5)],
         0.45, RASP, n=6)
    px, py = PLATES
    for k in range(3):
        z = Z_TABLE + 0.7 * k + (0.02 * k)
        ox, oy = 1.1 * k, -0.7 * k
        prof = [(9.0, 0.0), (10.6, 0.45), (11.0, 0.62), (10.8, 0.66)]
        revolve(mb, px + ox, py + oy, z, prof, 24, lambda s, i: (WHITE if i % 2 else PINK) if s >= 1 else WHITE)
        if k == 2:
            mb.face([P(10.8, 15.0 * i, z + 0.66, px + ox, py + oy) for i in range(24)], WHITE, hint=UP)
    build(mb, "DECO_HillCakePartyThings")

    # confetti on the cloth (none on top of another, kept off the things on the table)
    mb = MB()
    rnd = random.Random(7)
    pois = Poisson(3.2)
    keep_off = [(0.0, 0.0, 33.0), (SMALL_GIFT[0], SMALL_GIFT[1], 14.0), (HAT[0], HAT[1], 8.5), (CUP[0], CUP[1], 8.0), (PLATES[0], PLATES[1], 13.5)]
    for g in GIFTS:
        keep_off.append((g[0], g[1], max(g[3], g[4]) * 0.8 + 5.0))
    placed = 0
    for _ in range(4000):
        if placed >= 230:
            break
        x, y = rnd.uniform(-TABLE_X + 2, TABLE_X - 2), rnd.uniform(-TABLE_Y + 2, TABLE_Y - 2)
        if any((x - a) ** 2 + (y - b) ** 2 < r * r for a, b, r in keep_off) or not pois.ok(x, y):
            continue
        pois.add(x, y)
        placed += 1
        obox(mb, x, y, rnd.uniform(0, 180), rnd.uniform(0.6, 1.0), rnd.uniform(0.4, 0.7), Z_TABLE, Z_TABLE + 0.05,
             SPRINKLES[rnd.randrange(len(SPRINKLES))], skip=("-z",))
    build(mb, "DECO_HillCakeConfetti")
    return anchors


def balloons(anchor):
    out = []
    cols = (RED, "ffd933", "3380bf", "38853d", RASP, "9a7fd6")
    offs = [(-9.0, 4.0, 46.0), (6.0, -5.0, 52.0), (-2.0, 10.0, 60.0), (12.0, 7.0, 42.0), (-14.0, -6.0, 56.0), (2.0, -12.0, 64.0)]
    ax, ay, az = anchor
    for k, ((ox, oy, oz), c) in enumerate(zip(offs, cols)):
        mb = MB()
        knot = (ox, oy, oz)
        sphere(mb, (ox, oy, oz + 10.6), 8.0, 8.0, 10.0, 14, 9, lambda j, i: ("f2f2ed" if (j == 2 and i in (3, 4)) else c))
        revolve(mb, ox, oy, oz - 0.5, [(0.0, 0.0), (1.3, 0.8), (0.6, 1.2)], 8, lambda s, i: c)
        pts = []
        for j in range(9):
            t = j / 8
            w = math.sin(math.pi * t)
            pts.append((ox * t + 0.8 * w * math.sin(t * 7 + k), oy * t + 0.6 * w * math.cos(t * 5 + k), (oz - 0.5) * t))
        tube(mb, pts, 0.12, WHITE, n=4)
        out.append(build(mb, "DECO_HillCakeBalloon_%d" % (k + 1), loc=(ax, ay, az)))
    return out


# ================================================================ the room (backdrop, no colliders but the floor)
RX0, RX1, RY0, RY1 = -330.0, 330.0, -320.0, 240.0
WIN_X, WIN_Z0, WIN_Z1 = 150.0, 4.0, 214.0


def room():
    mb = MB()
    plank = 14.0
    n = int((RX1 - RX0) / plank)
    for i in range(n):
        x0 = RX0 + i * plank
        mb.face([(x0, RY0, Z_FLOOR), (x0 + plank, RY0, Z_FLOOR), (x0 + plank, RY1, Z_FLOOR), (x0, RY1, Z_FLOOR)],
                ("b07a45", "9a5a3c", "c48d55")[i % 3], hint=UP)
    build(mb, "ROAD_HillCakeRoomFloor")

    # a round rug under the table
    mb = MB()
    annulus(mb, 0.0, 120.0, Z_FLOOR + 0.06, lambda i: "f0b8c0" if (i // 4) % 2 else "cdb7e6", n=48)
    build(mb, "DECO_HillCakeRug")

    # walls: wallpaper stripes, the window in the back wall, skirting, the ceiling
    mb = MB()
    stripe = 16.0

    def paper(i):
        return "8cbfe6" if i % 2 == 0 else CREAM2

    def wall_x(x, sgn):
        k = int((RY1 - RY0) / stripe)
        for i in range(k):
            y0, y1 = RY0 + i * stripe, RY0 + (i + 1) * stripe
            mb.face([(x, y0, Z_FLOOR), (x, y1, Z_FLOOR), (x, y1, Z_CEIL), (x, y0, Z_CEIL)], paper(i), hint=(sgn, 0, 0))

    def wall_y(y, sgn, hole=False):
        k = int((RX1 - RX0) / stripe)
        for i in range(k):
            x0, x1 = RX0 + i * stripe, RX0 + (i + 1) * stripe
            if hole and x1 > -WIN_X and x0 < WIN_X:
                a, b = max(x0, -WIN_X), min(x1, WIN_X)
                if a > x0:
                    mb.face([(x0, y, Z_FLOOR), (a, y, Z_FLOOR), (a, y, Z_CEIL), (x0, y, Z_CEIL)], paper(i), hint=(0, sgn, 0))
                if b < x1:
                    mb.face([(b, y, Z_FLOOR), (x1, y, Z_FLOOR), (x1, y, Z_CEIL), (b, y, Z_CEIL)], paper(i), hint=(0, sgn, 0))
                mb.face([(a, y, Z_FLOOR), (b, y, Z_FLOOR), (b, y, WIN_Z0), (a, y, WIN_Z0)], paper(i), hint=(0, sgn, 0))
                mb.face([(a, y, WIN_Z1), (b, y, WIN_Z1), (b, y, Z_CEIL), (a, y, Z_CEIL)], paper(i), hint=(0, sgn, 0))
            else:
                mb.face([(x0, y, Z_FLOOR), (x1, y, Z_FLOOR), (x1, y, Z_CEIL), (x0, y, Z_CEIL)], paper(i), hint=(0, sgn, 0))
    wall_x(RX0, 1)
    wall_x(RX1, -1)
    wall_y(RY0, 1)
    wall_y(RY1, -1, hole=True)
    # skirting boards (no back faces against the wall)
    box(mb, RX0, RX1, RY1 - 3.0, RY1, Z_FLOOR, Z_FLOOR + 12.0, WHITE, skip=("-z", "+y", "-x", "+x"))
    box(mb, RX0, RX1, RY0, RY0 + 3.0, Z_FLOOR, Z_FLOOR + 12.0, WHITE, skip=("-z", "-y", "-x", "+x"))
    box(mb, RX0, RX0 + 3.0, RY0 + 3.0, RY1 - 3.0, Z_FLOOR, Z_FLOOR + 12.0, WHITE, skip=("-z", "-x", "+y", "-y"))
    box(mb, RX1 - 3.0, RX1, RY0 + 3.0, RY1 - 3.0, Z_FLOOR, Z_FLOOR + 12.0, WHITE, skip=("-z", "+x", "+y", "-y"))
    build(mb, "BLD_HillCakeRoomWalls")

    mb = MB()
    mb.face([(RX0, RY0, Z_CEIL), (RX1, RY0, Z_CEIL), (RX1, RY1, Z_CEIL), (RX0, RY1, Z_CEIL)], "f0ece0", hint=(0, 0, -1))
    build(mb, "BLD_HillCakeRoomCeiling")

    # the window: a recess, a deep sill, frame and glazing bars, curtains, a picture
    mb = MB()
    dep = 14.0
    y0, y1 = RY1, RY1 + dep
    mb.face([(-WIN_X, y0, WIN_Z0), (-WIN_X, y1, WIN_Z0), (-WIN_X, y1, WIN_Z1), (-WIN_X, y0, WIN_Z1)], CREAM, hint=(1, 0, 0))
    mb.face([(WIN_X, y0, WIN_Z0), (WIN_X, y1, WIN_Z0), (WIN_X, y1, WIN_Z1), (WIN_X, y0, WIN_Z1)], CREAM, hint=(-1, 0, 0))
    mb.face([(-WIN_X, y0, WIN_Z1), (WIN_X, y0, WIN_Z1), (WIN_X, y1, WIN_Z1), (-WIN_X, y1, WIN_Z1)], CREAM, hint=(0, 0, -1))
    box(mb, -WIN_X - 10, WIN_X + 10, y0 - 9.0, y1, WIN_Z0 - 4.0, WIN_Z0, WHITE, skip=())
    fy0, fy1 = y1 - 4.0, y1 - 1.0
    for x in (-WIN_X, -WIN_X / 3, WIN_X / 3, WIN_X):
        xa, xb = (x, x + 5.0) if x == -WIN_X else ((x - 5.0, x) if x == WIN_X else (x - 2.5, x + 2.5))
        sk = ("-z", "+z") + (("-x",) if x == -WIN_X else (("+x",) if x == WIN_X else ()))
        box(mb, xa, xb, fy0, fy1, WIN_Z0, WIN_Z1, WHITE, skip=sk)
    for z in (WIN_Z0, (WIN_Z0 + WIN_Z1) * 0.55, WIN_Z1):
        za, zb = (z, z + 5.0) if z == WIN_Z0 else ((z - 5.0, z) if z == WIN_Z1 else (z - 2.5, z + 2.5))
        segs = [(-WIN_X + 5.0, -WIN_X / 3 - 2.5), (-WIN_X / 3 + 2.5, WIN_X / 3 - 2.5), (WIN_X / 3 + 2.5, WIN_X - 5.0)]
        for (xa, xb) in segs:
            box(mb, xa, xb, fy0 + 0.3, fy1 - 0.3, za, zb, WHITE, skip=("-x", "+x") + (("-z",) if z == WIN_Z0 else (("+z",) if z == WIN_Z1 else ())))
    # curtains: pleats hanging from a rod either side
    for sgn in (-1, 1):
        xs = [sgn * (WIN_X - 30.0 + 8.0 * k) for k in range(12)]
        ys = [RY1 - 6.0 - (4.0 if k % 2 else 0.0) for k in range(12)]
        for k in range(11):
            a, b = (xs[k], ys[k]), (xs[k + 1], ys[k + 1])
            col = PINK if k % 2 == 0 else RASP
            mb.face([(a[0], a[1], Z_FLOOR + 30.0), (b[0], b[1], Z_FLOOR + 30.0), (b[0], b[1], WIN_Z1 + 22.0), (a[0], a[1], WIN_Z1 + 22.0)],
                    col, hint=(0, -1, 0))
        tube(mb, [(sgn * (WIN_X - 31.0), RY1 - 3.0, Z_FLOOR + 120.0), (sgn * (WIN_X + 50.0), RY1 - 10.0, Z_FLOOR + 118.0)], 1.0, GOLD, n=5)
    tube(mb, [(-WIN_X - 60.0, RY1 - 4.0, WIN_Z1 + 24.0), (WIN_X + 60.0, RY1 - 4.0, WIN_Z1 + 24.0)], 1.6, GOLD, n=6)
    # a child's drawing in a frame on the left wall
    fx = RX0
    box(mb, fx, fx + 2.0, -60.0, 60.0, 40.0, 130.0, "8a4a22", skip=("-x",))
    mb.face([(fx + 2.3, -54.0, 46.0), (fx + 2.3, 54.0, 46.0), (fx + 2.3, 54.0, 124.0), (fx + 2.3, -54.0, 124.0)], WHITE, hint=(1, 0, 0))
    sun = [(fx + 2.6, 30.0 + 12.0 * math.cos(2 * math.pi * k / 10), 104.0 + 12.0 * math.sin(2 * math.pi * k / 10)) for k in range(10)]
    mb.face(sun, "ffd933", hint=(1, 0, 0))
    mb.face([(fx + 2.6, -40.0, 52.0), (fx + 2.6, -4.0, 52.0), (fx + 2.6, -4.0, 80.0), (fx + 2.6, -40.0, 80.0)], RED, hint=(1, 0, 0))
    mb.face([(fx + 2.9, -44.0, 80.0), (fx + 2.9, 0.0, 80.0), (fx + 2.9, -22.0, 100.0)], "3380bf", hint=(1, 0, 0))
    mb.face([(fx + 2.6, 4.0, 46.5), (fx + 2.6, 54.0 - 0.5, 46.5), (fx + 2.6, 54.0 - 0.5, 56.0), (fx + 2.6, 4.0, 56.0)], "38853d", hint=(1, 0, 0))
    build(mb, "BLD_HillCakeRoomWindow")

    # outside the window: an afternoon sky, a garden hedge, a tree (lit by itself in the game)
    mb = MB()
    yo = RY1 + 60.0
    bands = [(WIN_Z0 - 20, 40.0, "6fae59"), (40.0, 70.0, "bfeafa"), (70.0, 130.0, "a8d0ff"), (130.0, WIN_Z1 + 30, "8cbfe6")]
    for (za, zb, c) in bands:
        mb.face([(-WIN_X - 60, yo, za), (WIN_X + 60, yo, za), (WIN_X + 60, yo, zb), (-WIN_X - 60, yo, zb)], c, hint=(0, -1, 0))
    hedge = [(-WIN_X - 60 + 10.0 * k, yo - 2.0, 40.0 + 10.0 * abs(math.sin(k * 1.3))) for k in range(int((2 * WIN_X + 120) / 10.0) + 1)]
    for k in range(len(hedge) - 1):
        a, b = hedge[k], hedge[k + 1]
        mb.face([(a[0], a[1], WIN_Z0 - 20), (b[0], b[1], WIN_Z0 - 20), b, a], "4f8f45", hint=(0, -1, 0))
    sphere(mb, (70.0, yo - 6.0, 120.0), 40.0, 3.0, 36.0, 12, 6, lambda j, i: "5e9b4f" if (i + j) % 3 else LEAF)
    mb.face([(64.0, yo - 4.0, 40.0), (76.0, yo - 4.0, 40.0), (74.0, yo - 4.0, 90.0), (66.0, yo - 4.0, 90.0)], STEM, hint=(0, -1, 0))
    sun = [(-70.0 + 16.0 * math.cos(2 * math.pi * k / 12), yo - 1.0, 170.0 + 16.0 * math.sin(2 * math.pi * k / 12)) for k in range(12)]
    mb.face(sun, "ffe9a8", hint=(0, -1, 0))
    build(mb, "BLD_HillCakeOutside")

    # bunting across the back wall, either side of the window and over it
    mb = MB()
    cols = (RED, "ffd933", "3380bf", "38853d", RASP, "ff8a1f")
    yb = RY1 - 2.5
    pts = []
    xa, xb, za_, sag = RX0 + 20.0, RX1 - 20.0, Z_CEIL - 18.0, 40.0
    for k in range(41):
        t = k / 40
        pts.append((xa + (xb - xa) * t, yb, za_ - sag * 4 * t * (1 - t)))
    tube(mb, pts, 0.45, WHITE, n=4, caps=False)
    for k in range(40):
        a, b = pts[k], pts[k + 1]
        m = ((a[0] + b[0]) / 2, yb - 0.3, (a[2] + b[2]) / 2)
        mb.face([(a[0] + 1.0, yb - 0.3, a[2] - 0.4), (b[0] - 1.0, yb - 0.3, b[2] - 0.4), (m[0], yb - 0.3, m[2] - 15.0)], cols[k % len(cols)], hint=(0, -1, 0))
    build(mb, "DECO_HillCakeBunting")


# ================================================================ sprinkles on the decks
def sprinkles():
    rnd = random.Random(3)
    pois = Poisson(1.0)
    mb = MB()
    bot1, top1, land1 = RA1
    bot2, top2, land2 = RA2
    candles_xy = [P(CANDLE_R, a, 0)[:2] for a in CANDLE_ANGLES]

    def free(r, a, x, y):
        if R2 + 0.7 < r < R1 - 0.9:
            if r < R2 + RW + 0.6 and in_arc(a, land1 - 3, bot1 + 3):
                return None
            return Z1
        if R3 + 0.6 < r < R2 - 0.9:
            if r < R3 + RW + 0.6 and in_arc(a, land2 - 3, bot2 + 3):
                return None
            if any((x - cx) ** 2 + (y - cy) ** 2 < 1.4 ** 2 for cx, cy in candles_xy):
                return None
            return Z2
        if r < R3 - 0.8:
            if HILL_R - 0.6 < r < HILL_R + 0.6 or r < 2.9:
                return None
            return Z3
        return None
    placed = 0
    for _ in range(9000):
        if placed >= 330:
            break
        r = math.sqrt(rnd.uniform(0, R1 * R1))
        a = rnd.uniform(0, 360)
        x, y, _ = P(r, a, 0)
        z = free(r, a, x, y)
        if z is None or not pois.ok(x, y):
            continue
        pois.add(x, y)
        placed += 1
        obox(mb, x, y, rnd.uniform(0, 180), 0.32, 0.08, z, z + 0.05, SPRINKLES[rnd.randrange(len(SPRINKLES))], skip=("-z",))
    # the crown in the ring (a raised decal)
    for poly in ([(-1.2, -0.7), (1.2, -0.7), (1.2, -0.1), (-1.2, -0.1)], [(-1.2, -0.1), (-0.6, -0.1), (-0.9, 0.7)],
                 [(-0.4, -0.1), (0.4, -0.1), (0.0, 0.9)], [(0.6, -0.1), (1.2, -0.1), (0.9, 0.7)]):
        mb.face([(x * 2.0, y * 2.0, Z3 + 0.03) for x, y in poly], GOLD, hint=UP)
    build(mb, "DECO_HillCakeSprinkles")
    return placed


# ================================================================ build
tiers()
ramps()
flames = candles()
cherry = build(cherry_model(), "DECO_HillCakeCherry", loc=P(R3 + RW / 2, RA2[2] + 6.0, Z3 + CHERRY_R))
plate()
table()
anchors = party_things()
balloons(anchors[0])
room()
n_spr = sprinkles()

# markers
mk("MK_ARENA_CENTER", (0, 0, Z1), parent=ROOT)
mk("MK_HILL", (0, 0, Z3), 0.0, (HILL_R, 1, 1), parent=ROOT)
SPAWN_TAB = [0, 180, 90, 270, 45, 225, 135, 315]
spawns = []
for i, d in enumerate(SPAWN_TAB, 1):
    a = 22.5 + d
    x, y, _ = P(21.8, a, 0)
    t = math.radians(a)
    mk("MK_SPAWN_%d" % i, (x, y, Z1 + 0.3), face_dir_deg(math.sin(t), -math.cos(t)), parent=ROOT)  # facing clockwise
    spawns.append((round(x, 2), round(y, 2)))
path = cherry_path()
for i, p in enumerate(path):
    mk("MK_CHERRY_%03d" % i, p, parent=ROOT, display="SPHERE", size=0.3)
mk("MK_CHERRY_TABLE", (0, 0, Z_TABLE + CHERRY_R), parent=ROOT)
INFO["markers"] = {"spawns": spawns, "cherry_points": len(path),
                   "cherry_length": round(sum((Vector(path[i + 1]) - Vector(path[i])).length for i in range(len(path) - 1)), 2)}
INFO["sprinkles"] = n_spr

new = L.finish(OUT_BLEND)
per, total = L.stats()
INFO["tris"] = total
INFO["new_palette_cells"] = new
INFO["snapped"] = {k: v for k, v in _snap.items() if k != v}
uv_bad = []
for o in bpy.data.objects:
    if o.type != "MESH":
        continue
    uvl = o.data.uv_layers.active.data
    for p in o.data.polygons:
        cells = {(int(uvl[li].uv[0] * 16), int(uvl[li].uv[1] * 16)) for li in p.loop_indices}
        if len(cells) != 1:
            uv_bad.append(o.name)
            break
INFO["uv_bad"] = uv_bad

# Export (as export_fbx.py does).
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.data.objects:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                         use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
json.dump(INFO, open(OUT_REPORT, "w"), indent=1)
print("BUILD_INFO " + json.dumps({k: v for k, v in INFO.items() if k != "objects"}))
print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))


# ================================================================ renders (small, CPU)
def render_views():
    os.makedirs(OUT_REN, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 12
    try:
        sc.cycles.use_denoising = False
    except Exception:
        pass
    sc.render.resolution_x, sc.render.resolution_y = 512, 352
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("RoomWorld")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.98, 0.9, 0.78, 1.0)
    bg.inputs[1].default_value = 0.55
    sc.world = w
    for o in bpy.data.objects:
        if o.name.startswith("BLD_") or o.name.startswith("DECO_HillCakeBunting"):
            o.visible_shadow = False
    ld = bpy.data.lights.new("Sun", "SUN")
    ld.energy = 3.6
    ld.angle = 0.03
    ld.color = (1.0, 0.86, 0.68)
    sun = bpy.data.objects.new("Sun", ld)
    sc.collection.objects.link(sun)
    # from the window (+Y), low afternoon sun
    sun.rotation_euler = (Vector((0.35, -1.0, -0.55))).to_track_quat("-Z", "Y").to_euler()
    cd = bpy.data.cameras.new("Cam")
    cd.clip_end = 3000
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    ceil = bpy.data.objects.get("BLD_HillCakeRoomCeiling")
    views = [
        ("overview", (-58, -70, 44), (0, 0, -1), 30),
        ("ramp", (P(21.8, 74, 2.2)), (P(17, 20, 1.6)), 24),
        ("top", (14, -26, 22), (0, 0, 4.0), 28),
        ("room", (40, -290, 70), (0, 80, 0), 22),
        ("plate", (P(46, 200, -3.0)), (P(20, 210, -4.5)), 30),
        ("cherry", (P(15, 120, 9.5)), (P(9.8, 98, 5.8)), 26),
    ]
    for name, loc, at, lens in views:
        cd.lens = lens
        cam.location = Vector(loc)
        cam.rotation_euler = (Vector(at) - cam.location).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(OUT_REN, "HillCake_%s.png" % name)
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)


if "render" in ARGS:
    render_views()
