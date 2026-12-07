# Havalimanı Otoparkı (PARK USTASI): an airport's open-air car park by day.
# The short-stay zone in front of the terminal is fenced: four barrier gates open and close on a timetable (Unity: ParkAirportRig).
# Exports:
#   Assets/_Game/Art/Arenas/ParkAirport.fbx   the whole scene: lot, fence, gates, terminal, tower, airliners, world, markers
#
# Blender (x, y, z) is Unity (-x, z, -y) about the origin (lot middle, floor height); the terminal is at Blender +y
# Unity reads everything from markers and names:
#   MK_BAY_nnn       a bay's middle on the floor, local -Y (Unity forward) pointing into it
#   MK_SPAWN_nn      a start, local -Y its heading
#   MK_GATE_N/S/W/E  a zone gate's middle on the fence line, local -Y across it (out of the zone)
#   DECO_ParkAirport_boom_X        that gate's arm, origin at its pivot, lying toward the gate's middle
#   DECO_ParkAirport_glow_stop_X / _glow_go_X   its red and green signals
#   MK_JET_START / MK_JET_END      the runway run of DECO_ParkAirportJet (origin on the ground under its middle)
#   DECO_ParkAirportRadar (turns), DECO_ParkAirport_glow_beacon (blinks), DECO_ParkAirportSock (sways)
#   names with _glass_ get the glass shader, _paint_ the gloss paint, _glow_ the glow, DECO_ParkAirport_env_tarmac the far tarmac
#
# usage: blender -b --factory-startup --python ArtSource/Maps/_build/ParkAirport.py
import sys, os, math, random, json

BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy
from mathutils import Vector
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

ART = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "ParkAirport_report.json")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "ParkAirport.blend")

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
RND = random.Random(3131)

XW, YW, CH = 88.0, 56.0, 16.0
WALL_H, WALL_T = 3.0, 0.7
BAY_W, BAY_D = 3.2, 6.0
# the height ladder over the asphalt: tar seams, paint lines, decals, marks on decals
SEAM_Z, LINE_Z, DECAL_Z, MARK_Z = 0.01, 0.02, 0.03, 0.04
ENTRY_Y0, ENTRY_Y1 = -27.0, -17.0                      # the way in from the road: a gap in the east fence, shut
GROUND_Z, TARMAC_Z, FARMARK_Z = -0.25, -0.2, -0.17     # outside the lot

POLY = [(-XW, -YW + CH), (-XW + CH, -YW), (XW - CH, -YW), (XW, -YW + CH), (XW, ENTRY_Y0), (XW, ENTRY_Y1), (XW, YW), (-XW, YW)]
GAP_EDGES = {4, 6}                                     # the entry, and the terminal's front

# the short-stay zone and its gates: (name, middle, along the opening, out of the zone)
ZX, ZY0, ZY1 = 44.0, -4.0, 36.0
GATE_HALF, POST_T = 3.2, 0.5
GATES = [("N", (0.0, ZY1), (1, 0), (0, 1)), ("S", (0.0, ZY0), (1, 0), (0, -1)),
         ("W", (-ZX, 16.0), (0, 1), (-1, 0)), ("E", (ZX, 16.0), (0, 1), (1, 0))]
FENCE_T, FENCE_H = 0.3, 1.1

WALK_Y, WALK_H, WALK_LIP = 50.6, 0.14, 0.3
TERM_X, TERM_Y0, TERM_Y1, TERM_H = 74.0, 57.0, 92.0, 10.0
GLASS_Y = 56.8

C_ASPHALT = ["33333B", "3D3D45", "33333B", "2D2B29", "3D3D45", "2B2B30"]
C_ZONE = ["2B2B30", "29292E", "2D2B29"]
C_CONC_A, C_CONC_B = "8E8D86", "9A9A94"
WHITE, YELLOW, RED, BLUE, GREEN, ORANGE = "F2F2ED", "F5CC1A", "CC1F1A", "24579A", "337342", "FF591A"
STEEL, STEEL_LT, STEEL_DK, DARK = "8F979F", "C9CDD2", "5A5F66", "1F1F24"
CONC, CONC_D, CURB, PAVE = "9A9A94", "6B6B70", "B0AFA8", "C8C7C0"
GLASS, GRASS, HEDGE, HEDGE_T = "3B4F60", "4A7838", "2F4A2B", "3B5A35"
DRY, FIELD = "8E7F4C", "6F7F45"

def lnorm(a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    l = math.hypot(dx, dy)
    return (-dy / l, dx / l)

def offset_loop(P, d):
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

def cbox(mb, x0, x1, y0, y1, z0, z1, col, top=None):
    """A box standing on something: chamfered edges, no bottom face."""
    mb.box(x0, x1, y0, y1, z0, z1, col, top=top, bottom=False, bevel=min(0.04, 0.2 * min(abs(x1 - x0), abs(y1 - y0), abs(z1 - z0))))

def hedge(mb, x0, x1, y0, y1, z0, z1):
    """A clipped hedge: straight to its shoulder, leaning in above, no bottom face."""
    t = min(0.16, 0.3 * min(x1 - x0, y1 - y0))
    zs = z0 + (z1 - z0) * 0.62
    lo = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
    hi = [(x0 + t, y0 + t), (x1 - t, y0 + t), (x1 - t, y1 - t), (x0 + t, y1 - t)]
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    for a in range(4):
        b = (a + 1) % 4
        mb.face([(lo[a][0], lo[a][1], z0), (lo[b][0], lo[b][1], z0), (lo[b][0], lo[b][1], zs), (lo[a][0], lo[a][1], zs)], HEDGE, away=c)
        mb.face([(lo[a][0], lo[a][1], zs), (lo[b][0], lo[b][1], zs), (hi[b][0], hi[b][1], z1), (hi[a][0], hi[a][1], z1)], HEDGE_T, away=c)
    mb.face([(q[0], q[1], z1) for q in hi], HEDGE_T, away=c)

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

def cylinder(mb, cx, cy, r, z0, z1, n, col, top=None, bottom=None):
    prism(mb, circle(n, r, cx, cy, math.pi / n), z0, z1, col, top=top, bottom=bottom)

def cone(mb, cx, cy, r0, r1, z0, z1, n, col, top=None):
    """A tapering round post: r0 at z0, r1 at z1."""
    a, b = circle(n, r0, cx, cy, math.pi / n), circle(n, r1, cx, cy, math.pi / n)
    for i in range(n):
        j = (i + 1) % n
        mb.face([(a[i][0], a[i][1], z0), (a[j][0], a[j][1], z0), (b[j][0], b[j][1], z1), (b[i][0], b[i][1], z1)], col, away=(cx, cy, (z0 + z1) / 2))
    if top: mb.face([(x, y, z1) for x, y in b], top, hint=UP)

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

def hull(mb, A, B, col, col_b=None):
    """The solid between two matching quads (a wing: its top and its underside)."""
    c = sum((Vector(p) for p in A + B), Vector()) / 8
    mb.face(A, col, away=c)
    mb.face(B, col_b or col, away=c)
    for i in range(4):
        j = (i + 1) % 4
        mb.face([A[i], A[j], B[j], B[i]], col, away=c)

def hcyl(mb, c, axis, r, half, n, col, cap=None):
    """A round thing lying down: its axis along x or y through c."""
    ring = [(r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n)) for k in range(n)]
    def P(t, a):
        return (c[0] + t, c[1] + a[0], c[2] + a[1]) if axis == "x" else (c[0] + a[0], c[1] + t, c[2] + a[1])
    for k in range(n):
        j = (k + 1) % n
        mb.face([P(-half, ring[k]), P(-half, ring[j]), P(half, ring[j]), P(half, ring[k])], col, away=c)
    for t in (-half, half):
        mb.face([P(t, a) for a in ring], cap or col, away=c)

def strip(mb, a, b, w, z, col):
    nx, ny = lnorm(a, b)
    h = w / 2
    mb.face([(a[0] + nx * h, a[1] + ny * h, z), (b[0] + nx * h, b[1] + ny * h, z), (b[0] - nx * h, b[1] - ny * h, z), (a[0] - nx * h, a[1] - ny * h, z)], col, hint=UP)

def rect(mb, x0, x1, y0, y1, z, col):
    mb.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], col, hint=UP)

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

BAYS = []
ROWS = []          # (name, first bay index, count) for the report

def add_row(name, x0, y0, dx, dy, n, into, skip=()):
    l = math.hypot(*into)
    ix, iy = into[0] / l, into[1] / l
    first = len(BAYS)
    for k in range(n):
        if k in skip: continue
        BAYS.append((x0 + dx * k, y0 + dy * k, ix, iy))
    ROWS.append((name, first, len(BAYS) - first))

S_ROW_X0, S_ROW_N, S_ROW_Y = -67.2, 43, -52.5
CORRALS = (9, 21, 33)        # slots of the south row given to trolley corrals

def plan_bays():
    BAYS.clear(); ROWS.clear()
    for s, tag in ((1, "e"), (-1, "w")):
        x0, dx = s * 5.6, s * BAY_W
        # the zone: a row along each long fence, a double row back to back down its middle (the gates' cross aisle between the halves)
        add_row("zone north " + tag, x0, 32.5, dx, 0, 11, (0, 1))
        add_row("zone mid a " + tag, x0, 19.5, dx, 0, 8, (0, -1))
        add_row("zone mid b " + tag, x0, 13.5, dx, 0, 8, (0, 1))
        add_row("zone south " + tag, x0, 0.5, dx, 0, 11, (0, -1))
        # long stay: nose to the zone's south fence, then the double row
        add_row("fence " + tag, x0, -7.5, dx, 0, 8, (0, 1))
        add_row("long a " + tag, x0, -33.0, dx, 0, 12, (0, -1))
        add_row("long b " + tag, x0, -39.0, dx, 0, 12, (0, 1))
        add_row("side " + tag, s * 84.5, -1.6, 0, BAY_W, 8, (s, 0))
    add_row("south wall", S_ROW_X0, S_ROW_Y, BAY_W, 0, S_ROW_N, (0, -1), skip=CORRALS)

def right_of(ix, iy):
    return (iy, -ix)

SPAWNS = []
def plan_spawns():
    # the drop-off lanes in front of the terminal, the middle ones first
    SPAWNS.clear()
    for x in (-10.0, 10.0, -30.0, 30.0, -50.0, 50.0):
        SPAWNS.append((x, 41.5, 1.0, 0.0))
        SPAWNS.append((x + 5.0, 46.8, -1.0, 0.0))

# kerbed islands: x0, x1, y0, y1, what stands on it
ISLES = [(-32.6, -30.2, 10.8, 22.2, "tree"), (30.2, 32.6, 10.8, 22.2, "tree"),
         (-45.4, -43.0, -41.7, -30.3, "tree"), (43.0, 45.4, -41.7, -30.3, "tree"),
         (-46.0, -5.0, -22.4, -20.6, "hedge"), (5.0, 46.0, -22.4, -20.6, "hedge"),
         (55.0, 69.0, 6.0, 30.0, "grove"), (-69.0, -55.0, 6.0, 30.0, "grove"),
         (-78.0, -56.0, -27.4, -23.4, "stop")]
MASTS = [(-31.4, 16.5), (31.4, 16.5), (-44.2, -36.0), (44.2, -36.0), (-33.0, -21.5), (-11.0, -21.5), (11.0, -21.5), (33.0, -21.5),
         (62.0, 18.0), (-62.0, 18.0), (-74.0, -25.4), (70.0, -38.0), (-70.0, -38.0)]
WALK_LAMPS = [(x, 51.7) for x in (-77.0, -55.0, -33.0, -11.0, 11.0, 33.0, 55.0, 77.0)]
STRUTS = [(x, 52.6) for x in (-66.0, -54.0, -42.0, -30.0, -18.0, -6.0, 6.0, 18.0, 30.0, 42.0, 54.0, 66.0)]
RACKS = [(-48.0, 54.2), (48.0, 54.2)]                  # trolley shelters on the walk: middles, 5.2 x 1.6
BUS = (-67.0, -20.3, 6.1, 1.3)                         # the shuttle at its stop: middle, half length, half width
ENTRY_ISLE = (80.6, 86.0, -22.7, -21.3)
ENTRY_POSTS = [(84.0, ENTRY_Y0 - 0.9), (84.0, ENTRY_Y1 + 0.9)]

def gate_frame(g):
    name, c, a, n = g
    return name, c, a, n

def fence_runs():
    """The zone fence's straight runs between the gates' posts: (x0, y0, x1, y1), each along one axis."""
    e = GATE_HALF + POST_T
    h = FENCE_T / 2
    runs = []
    for y in (ZY1, ZY0):
        runs.append((-ZX - h, y, -e, y))
        runs.append((e, y, ZX + h, y))
    for x in (-ZX, ZX):
        runs.append((x, ZY0 + h, x, 16.0 - e))
        runs.append((x, 16.0 + e, x, ZY1 - h))
    return runs

def machines():
    """Ticket machines: one each side of every gate, beside the posts."""
    out = []
    for name, c, a, n in GATES:
        for s in (1, -1):
            out.append((c[0] - a[0] * 3.45 * s + n[0] * 1.6 * s, c[1] - a[1] * 3.45 * s + n[1] * 1.6 * s, n if s > 0 else (-n[0], -n[1])))
    return out

def solid_rects():
    r = [(a, b, c, d, "isle") for a, b, c, d, _ in ISLES]
    h = FENCE_T / 2
    for x0, y0, x1, y1 in fence_runs():
        r.append((min(x0, x1) - (h if x0 == x1 else 0), max(x0, x1) + (h if x0 == x1 else 0), min(y0, y1) - (h if y0 == y1 else 0), max(y0, y1) + (h if y0 == y1 else 0), "fence"))
    for name, c, a, n in GATES:
        for s in (1, -1):
            px, py = c[0] + a[0] * s * (GATE_HALF + POST_T / 2), c[1] + a[1] * s * (GATE_HALF + POST_T / 2)
            r.append((px - 0.3, px + 0.3, py - 0.3, py + 0.3, "gate post"))
    for x, y, _ in machines():
        r.append((x - 0.45, x + 0.45, y - 0.45, y + 0.45, "ticket machine"))
    r.append((-XW, XW, WALK_Y - WALK_LIP, YW, "walk"))
    r += [(x - 0.3, x + 0.3, y - 0.3, y + 0.3, "mast") for x, y in MASTS]
    for k in CORRALS:
        x = S_ROW_X0 + BAY_W * k
        r.append((x - 1.3, x + 1.3, S_ROW_Y - 2.6, S_ROW_Y + 2.6, "corral"))
    r.append((BUS[0] - BUS[2], BUS[0] + BUS[2], BUS[1] - BUS[3], BUS[1] + BUS[3], "bus"))
    r.append(ENTRY_ISLE + ("entry",))
    r += [(x - 0.3, x + 0.3, y - 0.3, y + 0.3, "entry post") for x, y in ENTRY_POSTS]
    r.append((XW - 0.8, XW, ENTRY_Y0, ENTRY_Y1, "entry bollards"))
    return r

def verify_plan():
    errors = []
    solids = solid_rects()
    def hits(x, y, m=0.0):
        return [s[4] for s in solids if s[0] - m <= x <= s[1] + m and s[2] - m <= y <= s[3] + m]
    def in_gate(x, y, m):
        for name, c, a, n in GATES:
            u = (x - c[0]) * a[0] + (y - c[1]) * a[1]
            v = (x - c[0]) * n[0] + (y - c[1]) * n[1]
            if abs(u) < GATE_HALF + m and abs(v) < 2.0 + m: return name
        return None
    def bay_corners(b):
        x, y, ix, iy = b
        rx, ry = right_of(ix, iy)
        return [(x + ix * a * BAY_D / 2 + rx * c * BAY_W / 2, y + iy * a * BAY_D / 2 + ry * c * BAY_W / 2) for a, c in ((1, 1), (1, -1), (-1, 1), (-1, -1))]
    for i, b in enumerate(BAYS):
        for p in bay_corners(b):
            if not point_in_convex(p, POLY, 0.3): errors.append("bay %d outside the wall %s" % (i + 1, p))
            if in_gate(p[0], p[1], 0.3): errors.append("bay %d in gate %s" % (i + 1, in_gate(p[0], p[1], 0.3)))
        rx, ry = right_of(b[2], b[3])
        for a in (-0.9, -0.45, 0, 0.45, 0.9):
            for c in (-0.8, -0.4, 0, 0.4, 0.8):
                x = b[0] + b[2] * a * BAY_D / 2 + rx * c * BAY_W / 2
                y = b[1] + b[3] * a * BAY_D / 2 + ry * c * BAY_W / 2
                h = hits(x, y)
                if h: errors.append("bay %d hits %s" % (i + 1, h))
        # room to swing in: the aisle 8 m out of the bay's middle is open
        ax, ay = b[0] - b[2] * 8, b[1] - b[3] * 8
        if not point_in_convex((ax, ay), POLY, 1.5): errors.append("bay %d aisle outside" % (i + 1))
        if hits(ax, ay, 1.0): errors.append("bay %d aisle blocked %s" % (i + 1, hits(ax, ay, 1.0)))
        for o in BAYS:
            if o is b: continue
            if abs((ax - o[0]) * o[2] + (ay - o[1]) * o[3]) < BAY_D / 2 and abs((ax - o[0]) * o[3] - (ay - o[1]) * o[2]) < BAY_W / 2:
                errors.append("bay %d aisle is bay at %s" % (i + 1, o[:2]))
    closest = 1e9
    for i in range(len(BAYS)):
        for j in range(i + 1, len(BAYS)):
            a, b = BAYS[i], BAYS[j]
            d = math.hypot(a[0] - b[0], a[1] - b[1])
            closest = min(closest, d)
            if d < 3.19: errors.append("bays %d %d overlap" % (i + 1, j + 1))
    spawn_gap, spawn_solid, spawn_bay = 1e9, 1e9, 1e9
    for i, s in enumerate(SPAWNS):
        if not point_in_convex(s[:2], POLY, 4.0): errors.append("spawn %d outside" % i)
        if hits(s[0], s[1], 3.0): errors.append("spawn %d near %s" % (i, hits(s[0], s[1], 3.0)))
        for q in solids:
            dx = max(q[0] - s[0], 0, s[0] - q[1]); dy = max(q[2] - s[1], 0, s[1] - q[3])
            spawn_solid = min(spawn_solid, math.hypot(dx, dy))
        for b in BAYS:
            spawn_bay = min(spawn_bay, math.hypot(s[0] - b[0], s[1] - b[1]))
            if abs((s[0] - b[0]) * b[2] + (s[1] - b[1]) * b[3]) < BAY_D / 2 + 1 and abs((s[0] - b[0]) * b[3] - (s[1] - b[1]) * b[2]) < BAY_W / 2 + 1:
                errors.append("spawn %d in a bay" % i)
        for t in SPAWNS[i + 1:]:
            spawn_gap = min(spawn_gap, math.hypot(s[0] - t[0], s[1] - t[1]))
            if math.hypot(s[0] - t[0], s[1] - t[1]) < 6.5: errors.append("spawns too close %s %s" % (s, t))
    # nothing stands in a gate's way
    for q in solids:
        if q[4] in ("fence", "gate post", "ticket machine"): continue
        for name, c, a, n in GATES:
            for v in (-6.0, -3.0, 0.0, 3.0, 6.0):
                x, y = c[0] + n[0] * v, c[1] + n[1] * v
                if q[0] - 2.4 <= x <= q[1] + 2.4 and q[2] - 2.4 <= y <= q[3] + 2.4: errors.append("gate %s blocked by %s" % (name, q[4]))
    if errors:
        raise RuntimeError("layout: " + "; ".join(errors[:12]) + " (%d)" % len(errors))
    in_zone = sum(1 for b in BAYS if abs(b[0]) < ZX and ZY0 < b[1] < ZY1)
    return dict(bays=len(BAYS), bays_in_zone=in_zone, rows={n: c for n, f, c in ROWS}, spawns=len(SPAWNS),
                closest_bays=round(closest, 3), closest_spawns=round(spawn_gap, 3), spawn_to_solid=round(spawn_solid, 3),
                spawn_to_bay_middle=round(spawn_bay, 3), overlaps=0)

# ---------------------------------------------------------------- the lot

FLOOR_XS = [-90.0, -77.0, -66.0, -55.0, -44.0, -33.0, -22.0, -11.0, 0.0, 11.0, 22.0, 33.0, 44.0, 55.0, 66.0, 77.0, 90.0]
FLOOR_YS = [-58.0, -49.5, -42.0, -30.0, -20.5, -10.5, -4.0, 3.5, 10.5, 16.5, 22.5, 29.5, 36.0, 43.0, WALK_Y, 58.0]

def build_floor(root):
    mb = MB()
    outer = offset_loop(POLY, -1.0)
    xs, ys = FLOOR_XS, FLOOR_YS
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            cell = clip_rect(outer, xs[i], xs[i + 1], ys[j], ys[j + 1])
            if len(cell) < 3: continue
            zone = xs[i] >= -ZX and xs[i + 1] <= ZX and ys[j] >= ZY0 and ys[j + 1] <= ZY1
            if ys[j] >= ZY1: col = (C_CONC_A, C_CONC_B)[(i + j) % 2]
            elif zone: col = RND.choice(C_ZONE)
            else: col = RND.choice(C_ASPHALT)
            mb.face([(x, y, 0.0) for x, y in cell], col, hint=UP)
    n = len(outer)
    for i in range(n):
        a, b = outer[i], outer[(i + 1) % n]
        nx, ny = lnorm(a, b)
        mb.face([(a[0], a[1], -0.3), (b[0], b[1], -0.3), (b[0], b[1], 0.0), (a[0], a[1], 0.0)], CONC_D, hint=(-nx, -ny, 0))
    return mb.build("ROAD_ParkAirport_floor", parent=root)

def ribbon(mb, pts, w, z, col):
    """A mitred band along a polyline: one quad a leg, sharing its ends (no two overlap)."""
    left, right = L.offset_path(pts, w / 2), L.offset_path(pts, -w / 2)
    for i in range(len(pts) - 1):
        mb.face([(left[i][0], left[i][1], z), (left[i + 1][0], left[i + 1][1], z), (right[i + 1][0], right[i + 1][1], z), (right[i][0], right[i][1], z)], col, hint=UP)

def arrow(mb, x, y, dx, dy, z, col, l=3.2):
    """A lane arrow: its shaft and head, not overlapping."""
    px, py = -dy, dx
    a = (x - dx * l / 2, y - dy * l / 2)
    b = (x + dx * (l / 2 - 1.2), y + dy * (l / 2 - 1.2))
    t = (x + dx * l / 2, y + dy * l / 2)
    mb.face([(a[0] + px * 0.15, a[1] + py * 0.15, z), (b[0] + px * 0.15, b[1] + py * 0.15, z), (b[0] - px * 0.15, b[1] - py * 0.15, z), (a[0] - px * 0.15, a[1] - py * 0.15, z)], col, hint=UP)
    mb.face([(b[0] + px * 0.6, b[1] + py * 0.6, z), (t[0], t[1], z), (b[0] - px * 0.6, b[1] - py * 0.6, z)], col, hint=UP)

def build_paint(root):
    lines, decal, marks, seams = MB(), MB(), MB(), MB()
    Z = LINE_Z
    spans = {}
    for x, y, ix, iy in BAYS:
        rx, ry = right_of(ix, iy)
        for side in (1, -1):
            c = (x * rx + y * ry) + side * BAY_W / 2
            t = x * ix + y * iy
            key = (round(ix, 3), round(iy, 3), round(c, 2))
            spans.setdefault(key, []).append((t - BAY_D / 2, t + BAY_D / 2 - 0.1))
    for (ix, iy, c), sp in spans.items():
        rx, ry = right_of(ix, iy)
        sp.sort()
        cur = list(sp[0])
        out = []
        for a, b in sp[1:]:
            if a <= cur[1] + 0.01:
                cur[1] = max(cur[1], b)
            else:
                out.append(tuple(cur))
                cur = [a, b]
        out.append(tuple(cur))
        for a, b in out:
            strip(lines, (rx * c + ix * a, ry * c + iy * a), (rx * c + ix * b, ry * c + iy * b), 0.12, Z, WHITE)
    # the double rows' spines, the wall rows' head lines
    for s in (1, -1):
        strip(lines, (s * 4.0, 16.5), (s * 29.6, 16.5), 0.14, Z, YELLOW)
        strip(lines, (s * 4.0, -36.0), (s * 42.4, -36.0), 0.14, Z, YELLOW)
    # drop-off lanes: a broken line between them, a yellow no-waiting line at the kerb, zebras from the walk to the zone
    ZEBRAS = (-22.0, 22.0)
    def clear(x0, x1):
        return all(x1 < z - 2.6 or x0 > z + 2.6 for z in ZEBRAS)
    x = -84.0
    while x < 84.0:
        if clear(x, x + 3.0): strip(lines, (x, 44.2), (x + 3.0, 44.2), 0.14, Z, WHITE)
        x += 6.0
    x = -86.0
    while x < 86.0:
        x1 = min(x + 4.0, 86.0)
        if clear(x, x1): strip(lines, (x, 49.9), (x1, 49.9), 0.16, Z, YELLOW)
        x += 4.0
    for zx in ZEBRAS:
        y = 37.3
        while y < 49.6:
            rect(lines, zx - 2.2, zx + 2.2, y, y + 0.55, Z, WHITE)
            y += 1.1
    # the spine road's middle line, broken
    x = -42.0
    while x < 42.0:
        if abs(x + 1.5) > 6.0: strip(lines, (x, -15.5), (x + 3.0, -15.5), 0.12, Z, WHITE)
        x += 7.0

    # decals: lane arrows, keep-clear hatching at the gates, blue bays, drains and manholes, slab joints on the concrete
    for x, y, dx in ((-22.0, 26.0, 1), (22.0, 26.0, 1), (-22.0, 7.0, -1), (22.0, 7.0, -1), (-30.0, -46.0, 1), (30.0, -46.0, 1),
                     (-30.0, -26.8, -1), (30.0, -26.8, -1), (-18.0, -13.2, -1), (18.0, -17.8, 1), (-60.0, 41.6, 1), (60.0, 46.9, -1)):
        arrow(decal, x, y, dx, 0, DECAL_Z, WHITE)
    for x, y, dy in ((0.0, 26.0, -1), (0.0, 7.0, 1), (-37.5, 26.0, -1), (37.5, 7.0, 1), (77.5, -10.0, 1), (-77.5, -10.0, -1)):
        arrow(decal, x, y, 0, dy, DECAL_Z, WHITE)
    for name, c, a, n in GATES:
        for s in (1, -1):
            def P(u, v):
                return (c[0] + a[0] * u + n[0] * v * s, c[1] + a[1] * u + n[1] * v * s, DECAL_Z)
            v0, v1 = 1.3, 4.5
            u = -2.7
            while u + 0.35 + (v1 - v0) <= 2.7 + 1e-6:
                decal.face([P(u, v0), P(u + 0.35, v0), P(u + 0.35 + (v1 - v0), v1), P(u + (v1 - v0), v1)], YELLOW, hint=UP)
                u += 1.1
    for s in (1, -1):
        rect(decal, s * 5.6 - 1.3, s * 5.6 + 1.3, 30.0, 34.6, DECAL_Z, BLUE)
        rect(marks, s * 5.6 - 0.55, s * 5.6 + 0.55, 31.2, 32.3, MARK_Z, WHITE)
    drains = [(x, 50.05) for x in (-70.0, -42.0, -14.0, 14.0, 42.0, 70.0)] + [(x, -49.0) for x in (-52.0, 0.0, 52.0)] \
             + [(-40.0, 26.0), (40.0, 7.0), (-70.0, 4.0), (70.0, 4.0), (0.0, -27.0)]
    for i, (x, y) in enumerate(drains):
        if y > 50.0:
            rect(decal, x - 0.7, x + 0.7, y + 0.03, y + 0.25, DECAL_Z, DARK)       # a kerb gully in the gutter
        elif i % 2 == 0:
            rect(decal, x - 0.45, x + 0.45, y - 0.3, y + 0.3, DECAL_Z, STEEL_DK)
            for k in range(4):
                rect(marks, x - 0.37 + k * 0.2, x - 0.27 + k * 0.2, y - 0.24, y + 0.24, MARK_Z, DARK)
        else:
            decal.face([(px, py, DECAL_Z) for px, py in circle(10, 0.42, x, y)], STEEL_DK, hint=UP)
            marks.face([(px, py, MARK_Z) for px, py in circle(10, 0.3, x, y, 0.3)], CONC_D, hint=UP)
    for x in [v for v in FLOOR_XS[1:-1]]:
        for y0, y1 in ((36.3, 43.0), (43.0, 50.3)):
            if all(abs(x - z) > 2.4 for z in ZEBRAS) and abs(x) > 0.1:
                strip(seams, (x + (0.0 if y0 < 40 else 5.5), y0), (x + (0.0 if y0 < 40 else 5.5), y1), 0.05, SEAM_Z, CONC_D)
    # row marks on the floor: a colour for the lot's part, as many bars as the row's number (no letters)
    for x, y, col, count in ((-41.6, 32.5, BLUE, 1), (-36.0, 19.5, BLUE, 2), (-36.0, 13.5, BLUE, 3), (-41.6, 0.5, BLUE, 4),
                             (41.6, 32.5, BLUE, 1), (36.0, 19.5, BLUE, 2), (36.0, 13.5, BLUE, 3), (41.6, 0.5, BLUE, 4),
                             (-32.6, -7.5, ORANGE, 1), (32.6, -7.5, ORANGE, 1), (-48.2, -33.0, GREEN, 1), (48.2, -33.0, GREEN, 1),
                             (-48.2, -39.0, GREEN, 2), (48.2, -39.0, GREEN, 2), (-71.0, -52.5, GREEN, 3), (71.0, -52.5, GREEN, 3)):
        rect(decal, x - 0.8, x + 0.8, y - 0.8, y + 0.8, DECAL_Z, col)
        w = 0.22
        for k in range(count):
            bx = x - (count - 1) * 0.17 + k * 0.34
            rect(marks, bx - w / 2, bx + w / 2, y - 0.5, y + 0.5, MARK_Z, WHITE)

    # tar seams: sealed cracks wandering over the asphalt, one a floor cell so no two cross
    cells = [(i, j) for i in range(1, len(FLOOR_XS) - 2) for j in range(1, 12)]
    RND.shuffle(cells)
    for i, j in cells[:46]:
        x0, x1, y0, y1 = FLOOR_XS[i] + 0.8, FLOOR_XS[i + 1] - 0.8, FLOOR_YS[j] + 0.6, FLOOR_YS[j + 1] - 0.6
        if y1 - y0 < 2.0: continue
        if RND.random() < 0.5:
            pts = [(x0 + (x1 - x0) * t / 4, RND.uniform(y0, y1)) for t in range(5)]
        else:
            pts = [(RND.uniform(x0, x1), y0 + (y1 - y0) * t / 3) for t in range(4)]
        ribbon(seams, pts, RND.uniform(0.05, 0.09), SEAM_Z, DARK)
    return (lines.build("DECO_ParkAirport_paint", parent=root), decal.build("DECO_ParkAirport_decals", parent=root),
            marks.build("DECO_ParkAirport_marks", parent=root), seams.build("DECO_ParkAirport_seams", parent=root))

def build_bay_parts(root):
    mb = MB()
    for i, (x, y, ix, iy) in enumerate(BAYS):
        rx, ry = right_of(ix, iy)
        ang = math.atan2(ry, rx)
        sx, sy = x + ix * (BAY_D / 2 - 0.5), y + iy * (BAY_D / 2 - 0.5)
        obox(mb, sx, sy, ang, 0.9, 0.12, 0.0, 0.12, CURB, top=PAVE, skip=("-z",))
        # the bay's lamp on a slim post at its head
        px, py = x + ix * 2.85 + rx * 1.35, y + iy * 2.85 + ry * 1.35
        obox(mb, px, py, ang, 0.04, 0.04, 0.0, 2.1, STEEL_DK, skip=("-z", "+z"))
        obox(mb, px, py, ang, 0.22, 0.22, 2.44, 2.5, DARK)
        lamp = MB()
        obox(lamp, 0, 0, ang, 0.16, 0.16, 0.0, 0.32, WHITE, skip=("-z", "+z"))
        lamp.build("DECO_ParkAirportBayLamp_%03d" % (i + 1), loc=(px, py, 2.12), parent=root)
    return mb.build("DECO_ParkAirport_bayparts", parent=root)

def build_walls(root):
    """The airport's fence round three sides: a concrete plinth, steel panels, posts, the top leaning in."""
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
        nx, ny = lnorm(a, b)
        ang = math.atan2(b[1] - a[1], b[0] - a[0])
        for s in range(m):
            t0, t1 = s / m, (s + 1) / m
            p0 = (a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0)
            p1 = (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)
            q0 = (oa[0] + (ob[0] - oa[0]) * t0, oa[1] + (ob[1] - oa[1]) * t0)
            q1 = (oa[0] + (ob[0] - oa[0]) * t1, oa[1] + (ob[1] - oa[1]) * t1)
            hin, hout = (nx, ny, 0), (-nx, -ny, 0)
            mb.face([(p0[0], p0[1], 0), (p1[0], p1[1], 0), (p1[0], p1[1], 0.9), (p0[0], p0[1], 0.9)], (CONC, C_CONC_A)[cnt % 2], hint=hin)
            mb.face([(p0[0], p0[1], 0.9), (p1[0], p1[1], 0.9), (p1[0], p1[1], WALL_H), (p0[0], p0[1], WALL_H)], (STEEL, "8A8D92")[cnt % 2], hint=hin)
            mb.face([(q0[0], q0[1], 0), (q1[0], q1[1], 0), (q1[0], q1[1], WALL_H), (q0[0], q0[1], WALL_H)], STEEL, hint=hout)
            mb.face([(p0[0], p0[1], WALL_H), (p1[0], p1[1], WALL_H), (q1[0], q1[1], WALL_H), (q0[0], q0[1], WALL_H)], STEEL_DK, hint=UP)
            # the leaning top: a band from the fence's middle up and in
            m0 = ((p0[0] + q0[0]) / 2, (p0[1] + q0[1]) / 2)
            m1 = ((p1[0] + q1[0]) / 2, (p1[1] + q1[1]) / 2)
            lean = [(m0[0], m0[1], WALL_H), (m1[0], m1[1], WALL_H), (m1[0] + nx * 0.45, m1[1] + ny * 0.45, WALL_H + 0.5), (m0[0] + nx * 0.45, m0[1] + ny * 0.45, WALL_H + 0.5)]
            mb.face(lean, STEEL_LT, hint=(nx, ny, 1))
            mb.face([(p[0] - nx * 0.022, p[1] - ny * 0.022, p[2] + 0.02) for p in lean], STEEL_DK, hint=(-nx, -ny, 1))
            if s > 0:
                cx, cy = p0[0] + nx * 0.05, p0[1] + ny * 0.05
                obox(mb, cx, cy, ang, 0.08, 0.05, 0.9, WALL_H + 0.08, STEEL_DK, skip=("-z",))
            # a rail along the panels' middle, proud of them
            r0 = (p0[0] + (p1[0] - p0[0]) * 0.03 + nx * 0.03, p0[1] + (p1[1] - p0[1]) * 0.03 + ny * 0.03)
            r1 = (p0[0] + (p1[0] - p0[0]) * 0.97 + nx * 0.03, p0[1] + (p1[1] - p0[1]) * 0.97 + ny * 0.03)
            mb.face([(r0[0], r0[1], 1.9), (r1[0], r1[1], 1.9), (r1[0], r1[1], 2.0), (r0[0], r0[1], 2.0)], STEEL_DK, hint=hin)
            cnt += 1
    return mb.build("SOLID_ParkAirport_walls", parent=root)

def build_fence(root):
    """The zone's low fence: what is seen (kerb, posts, two rails) and a plain wall to drive against."""
    deco, col = MB(), MB()
    h = FENCE_T / 2
    for x0, y0, x1, y1 in fence_runs():
        along_x = y0 == y1
        a, b = (min(x0, x1), max(x0, x1)) if along_x else (min(y0, y1), max(y0, y1))
        if along_x:
            box(deco, a, b, y0 - h, y0 + h, 0.0, 0.4, CURB, top=PAVE, skip=("-z",))
            box(col, a + 0.01, b - 0.01, y0 - h - 0.02, y0 + h + 0.02, 0.0, FENCE_H + 0.3, CONC, skip=("-z",))
            for z in (0.74, 1.06):
                box(deco, a + 0.05, b - 0.05, y0 - 0.03, y0 + 0.03, z, z + 0.06, STEEL_LT)
        else:
            # the long fences' kerbs own the corners: these stop against them, uncapped
            box(deco, x0 - h, x0 + h, a, b, 0.0, 0.4, CURB, top=PAVE, skip=("-z",))
            box(col, x0 - h - 0.02, x0 + h + 0.02, a + 0.03, b - 0.03, 0.0, FENCE_H + 0.3, CONC, skip=("-z",))
            for z in (0.74, 1.06):
                box(deco, x0 - 0.03, x0 + 0.03, a + 0.05, b - 0.05, z, z + 0.06, STEEL_LT)
        m = max(1, int(round((b - a) / 2.8)))
        for k in range(m + 1):
            t = a + 0.25 + (b - a - 0.5) * k / m
            px, py = (t, y0) if along_x else (x0, t)
            box(deco, px - 0.05, px + 0.05, py - 0.05, py + 0.05, 0.4, FENCE_H + 0.08, STEEL_DK, skip=("-z",))
    return deco.build("DECO_ParkAirport_fence", parent=root), col.build("COL_ParkAirport_fence", parent=root)

def build_gates(root):
    solid, deco = MB(), MB()
    for name, c, a, n in GATES:
        def P(u, v, z):
            return (c[0] + a[0] * u + n[0] * v, c[1] + a[1] * u + n[1] * v, z)
        def B(mb_, u0, u1, v0, v1, z0, z1, colour, top=None, chamfer=False, skip=()):
            p, q = P(u0, v0, 0), P(u1, v1, 0)
            args = (min(p[0], q[0]), max(p[0], q[0]), min(p[1], q[1]), max(p[1], q[1]), z0, z1, colour)
            if chamfer: cbox(mb_, *args, top=top)
            else: box(mb_, *args, top=top, skip=skip)
        e0, e1 = GATE_HALF, GATE_HALF + POST_T
        for s in (1, -1):
            u0, u1 = sorted((s * e0, s * e1))
            B(solid, u0, u1, -0.25, 0.25, 0.0, 1.25, YELLOW, top=STEEL_DK, chamfer=True)
            # black bands round the post, 1 cm proud, and the gantry's leg up from it
            for z in (0.25, 0.75):
                B(deco, u0 - 0.01, u1 + 0.01, -0.26, 0.26, z, z + 0.22, DARK, skip=("+z", "-z"))
            B(deco, s * (e0 + 0.17), s * (e0 + 0.33), -0.08, 0.08, 1.25, 4.7, STEEL_DK, skip=("-z", "+z"))
        # the gantry's beam and its signal heads: the lenses' dark backs here, their lights in the glow parts
        B(deco, -e1 + 0.1, e1 - 0.1, -0.12, 0.12, 4.7, 4.95, STEEL_DK)
        B(deco, -1.75, 1.75, -0.1, 0.1, 3.7, 4.7, DARK, skip=("+z",))
        stop, go = MB(), MB()
        for s in (1, -1):
            v = s * 0.11
            hn = (n[0] * s, n[1] * s, 0)
            for u, lens in ((-0.85 * s, "red"), (0.85 * s, "green")):
                ring = [P(u + 0.4 * math.cos(2 * math.pi * k / 10) * s, v, 4.2 + 0.4 * math.sin(2 * math.pi * k / 10)) for k in range(10)]
                deco.face(ring, "2A2A2E", hint=hn)
            v2, v3 = s * 0.125, s * 0.14
            # stop: a red disc with a white bar; go: a green arrow pointing down
            stop.face([P(-0.85 * s + 0.36 * math.cos(2 * math.pi * k / 10) * s, v2, 4.2 + 0.36 * math.sin(2 * math.pi * k / 10)) for k in range(10)], "F23333", hint=hn)
            stop.face([P(-0.85 * s - 0.25, v3, 4.14), P(-0.85 * s + 0.25, v3, 4.14), P(-0.85 * s + 0.25, v3, 4.26), P(-0.85 * s - 0.25, v3, 4.26)], WHITE, hint=hn)
            g = 0.85 * s
            go.face([P(g - 0.11, v2, 4.5), P(g + 0.11, v2, 4.5), P(g + 0.11, v2, 4.18), P(g - 0.11, v2, 4.18)], "33E65C", hint=hn)
            go.face([P(g - 0.3, v2, 4.18), P(g + 0.3, v2, 4.18), P(g, v2, 3.88)], "33E65C", hint=hn)
        stop.build("DECO_ParkAirport_glow_stop_%s" % name, parent=root)
        go.build("DECO_ParkAirport_glow_go_%s" % name, parent=root)
        # the arm's housing on the zone side of one post, and the arm from its pivot to a rest on the other post
        B(solid, -e1 + 0.02, -e0 - 0.02, -0.78, -0.3, 0.0, 1.15, ORANGE, top=STEEL_DK, chamfer=True)
        B(deco, e0 + 0.08, e0 + 0.2, -0.62, -0.46, 0.0, 0.92, STEEL_DK, skip=("-z",))
        B(deco, e0 + 0.02, e0 + 0.26, -0.66, -0.42, 0.92, 0.96, STEEL_DK)
        boom = MB()
        seg = 6.3 / 7
        for k in range(7):
            u0, u1 = k * seg, (k + 1) * seg
            p, q = (a[0] * u0, a[1] * u0), (a[0] * u1, a[1] * u1)
            w = 0.045
            x0, x1 = min(p[0], q[0]) - (w if a[0] == 0 else 0), max(p[0], q[0]) + (w if a[0] == 0 else 0)
            y0, y1 = min(p[1], q[1]) - (w if a[1] == 0 else 0), max(p[1], q[1]) + (w if a[1] == 0 else 0)
            skip = []
            if k > 0: skip.append(("-x" if a[0] > 0 else "+x") if a[0] != 0 else ("-y" if a[1] > 0 else "+y"))
            if k < 6: skip.append(("+x" if a[0] > 0 else "-x") if a[0] != 0 else ("+y" if a[1] > 0 else "-y"))
            box(boom, x0, x1, y0, y1, -0.06, 0.06, (RED, WHITE)[k % 2], skip=tuple(skip))
        # its counterweight behind the pivot
        p, q = (-a[0] * 0.55, -a[1] * 0.55), (-a[0] * 0.02, -a[1] * 0.02)
        box(boom, min(p[0], q[0]) - (0.07 if a[0] == 0 else 0), max(p[0], q[0]) + (0.07 if a[0] == 0 else 0),
            min(p[1], q[1]) - (0.07 if a[1] == 0 else 0), max(p[1], q[1]) + (0.07 if a[1] == 0 else 0), -0.1, 0.1, STEEL_DK)
        pivot = P(-e0 - 0.1, -0.54, 1.02)
        boom.build("DECO_ParkAirport_boom_%s" % name, loc=pivot, parent=root)
        mk("MK_GATE_%s" % name, (c[0], c[1], 0.0), rotz_deg=face_dir_deg(n[0], n[1]), parent=root)
    # ticket machines on their plinths: a screen, a slot, a little roof
    glow = MB()
    for x, y, f in machines():
        cbox(solid, x - 0.42, x + 0.42, y - 0.42, y + 0.42, 0.0, 0.14, CURB, top=PAVE)
        cbox(solid, x - 0.2, x + 0.2, y - 0.2, y + 0.2, 0.14, 1.32, YELLOW, top=STEEL_DK)
        box(deco, x - 0.27, x + 0.27, y - 0.27, y + 0.27, 1.36, 1.42, STEEL_DK)
        fx, fy = x + f[0] * 0.205, y + f[1] * 0.205
        px, py = -f[1], f[0]
        def Q(u, z, d=0.0):
            return (fx + px * u + f[0] * d, fy + py * u + f[1] * d, z)
        deco.face([Q(-0.15, 0.95), Q(0.15, 0.95), Q(0.15, 1.25), Q(-0.15, 1.25)], DARK, hint=(f[0], f[1], 0))
        glow.face([Q(-0.11, 1.02, 0.01), Q(0.11, 1.02, 0.01), Q(0.11, 1.2, 0.01), Q(-0.11, 1.2, 0.01)], "4D99FF", hint=(f[0], f[1], 0))
        glow.face([Q(-0.09, 0.78, 0.0), Q(0.09, 0.78, 0.0), Q(0.09, 0.83, 0.0), Q(-0.09, 0.83, 0.0)], "33E65C", hint=(f[0], f[1], 0))
    return (solid.build("SOLID_ParkAirport_gates", parent=root), deco.build("DECO_ParkAirport_gates", parent=root),
            glow.build("DECO_ParkAirport_glow_machines", parent=root))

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

LEAF = ("4A8442", "3A7A3A", "2F6A32")
PINE = ("2E5C29", "335C29", "3A7A3A")

def build_islands(root):
    mb, plants = MB(), MB()
    for x0, x1, y0, y1, kind in ISLES:
        h, l = 0.14, 0.3
        o = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
        i = [(x0 + l, y0 + l), (x1 - l, y0 + l), (x1 - l, y1 - l), (x0 + l, y1 - l)]
        for a in range(4):
            b = (a + 1) % 4
            mb.face([(o[a][0], o[a][1], 0), (o[b][0], o[b][1], 0), (i[b][0], i[b][1], h), (i[a][0], i[a][1], h)], CURB, hint=UP)
        mb.face([(p[0], p[1], h) for p in i], PAVE if kind == "stop" else GRASS, hint=UP)
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        if kind == "tree":
            for ty in (y0 + 2.4, y1 - 2.4):
                cylinder(plants, cx, ty, 0.16, h, 2.3, 6, "5E4A36")
                tree_crown(plants, cx, ty, 2.1, 4.2, 1.7, LEAF)
        elif kind == "hedge":
            x = x0 + 0.9
            while x + 3.0 < x1 - 0.5:
                if all(abs(m[0] - (x + 1.6)) > 2.4 for m in MASTS if abs(m[1] - cy) < 1):
                    hedge(plants, x, x + 3.2, cy - 0.45, cy + 0.45, h, h + RND.uniform(0.75, 0.95))
                x += 3.6
        elif kind == "grove":
            for tx, ty, r in ((cx - 4.0, y0 + 4.0, 2.3), (cx + 3.5, y0 + 9.0, 2.0), (cx - 3.0, y1 - 4.5, 2.5), (cx + 4.2, y1 - 3.6, 1.9)):
                cylinder(plants, tx, ty, 0.2, h, 2.6, 6, "5E4A36")
                tree_crown(plants, tx, ty, 2.3, 5.4, r, LEAF)
            hedge(plants, x0 + 1.0, x1 - 1.0, y0 + 0.7, y0 + 1.5, h, h + 0.8)
            hedge(plants, x0 + 1.0, x1 - 1.0, y1 - 1.5, y1 - 0.7, h, h + 0.85)
    return mb.build("SOLID_ParkAirport_islands", parent=root), plants.build("SOLID_ParkAirport_plants", parent=root)

def row_sign(mb, x, y, z, col, count, along_x=True):
    """A row's sign on a mast: a coloured square, as many white pips as the row's number, both faces."""
    for s in (1, -1):
        if along_x:
            f = y + s * 0.2
            box(mb, x - 0.6, x + 0.6, min(y, f) + (0.14 if s > 0 else 0), max(y, f) - (0.14 if s < 0 else 0), z, z + 1.2, col)
            for k in range(count):
                px = x - (count - 1) * 0.15 + k * 0.3
                fy = y + s * 0.21
                mb.face([(px - 0.09, fy, z + 0.3), (px + 0.09, fy, z + 0.3), (px + 0.09, fy, z + 0.9), (px - 0.09, fy, z + 0.9)], WHITE, hint=(0, s, 0))
        else:
            f = x + s * 0.2
            box(mb, min(x, f) + (0.14 if s > 0 else 0), max(x, f) - (0.14 if s < 0 else 0), y - 0.6, y + 0.6, z, z + 1.2, col)
            for k in range(count):
                py = y - (count - 1) * 0.15 + k * 0.3
                fx = x + s * 0.21
                mb.face([(fx, py - 0.09, z + 0.3), (fx, py + 0.09, z + 0.3), (fx, py + 0.09, z + 0.9), (fx, py - 0.09, z + 0.9)], WHITE, hint=(s, 0, 0))

def mast(mb, x, y, z0, h, dirs):
    cone(mb, x, y, 0.3, 0.17, z0, z0 + 0.6, 6, STEEL_DK)
    cone(mb, x, y, 0.17, 0.11, z0 + 0.6, h, 6, STEEL, top=STEEL_DK)
    for dx, dy in dirs:
        beam(mb, (x + dx * 0.08, y + dy * 0.08, h - 0.5), (x + dx * 1.7, y + dy * 1.7, h), 0.09, STEEL_DK)
        cx, cy = x + dx * 2.05, y + dy * 2.05
        hx, hy = (0.45, 0.2) if dx != 0 else (0.2, 0.45)
        box(mb, cx - hx, cx + hx, cy - hy, cy + hy, h - 0.03, h + 0.1, STEEL_DK, top=STEEL_LT, skip=("-z",))
        mb.face([(cx - hx + 0.05, cy - hy + 0.04, h - 0.03), (cx + hx - 0.05, cy - hy + 0.04, h - 0.03), (cx + hx - 0.05, cy + hy - 0.04, h - 0.03), (cx - hx + 0.05, cy + hy - 0.04, h - 0.03)], "E6E6EA", hint=DOWN)

def build_masts(root):
    mb = MB()
    signs = {(-31.4, 16.5): (BLUE, 2), (31.4, 16.5): (BLUE, 3), (-44.2, -36.0): (GREEN, 1), (44.2, -36.0): (GREEN, 2),
             (-33.0, -21.5): (ORANGE, 1), (33.0, -21.5): (ORANGE, 1), (-70.0, -38.0): (GREEN, 3), (70.0, -38.0): (GREEN, 3)}
    for x, y in MASTS:
        on_isle = any(a <= x <= b and c <= y <= d for a, b, c, d, _ in ISLES)
        mast(mb, x, y, 0.14 if on_isle else 0.0, 11.0, ((1, 0), (-1, 0)))
        if (x, y) in signs:
            col, count = signs[(x, y)]
            row_sign(mb, x, y, 3.3, col, count)
    for x, y in WALK_LAMPS:
        mast(mb, x, y, WALK_H, 5.2, ((0, -1),))
    return mb.build("SOLID_ParkAirport_masts", parent=root)

def trolley(mb, x, y, s, lift=0.0):
    """A luggage trolley, its handle toward +x * s: a tray on a frame, a basket rail, a bent handle."""
    def bx(u0, u1, v0, v1, z0, z1, col, skip=()):
        a, b = sorted((x + s * u0, x + s * u1))
        box(mb, a, b, y + v0, y + v1, z0 + lift, z1 + lift, col, skip=skip)
    bx(-0.5, 0.35, -0.3, 0.3, 0.2, 0.25, STEEL_LT)
    bx(0.33, 0.37, -0.3, 0.3, 0.25, 1.0, STEEL, skip=("-z", "+z"))
    bx(0.3, 0.52, -0.31, 0.31, 1.0, 1.05, "24579A")
    bx(-0.5, -0.46, -0.3, 0.3, 0.25, 0.42, STEEL, skip=("-z",))
    for u in (-0.42, 0.2):
        bx(u, u + 0.12, -0.27, 0.27, 0.03, 0.2, DARK, skip=("+z",))

def build_walk(root):
    """The terminal's forecourt: the kerb and its paving, the canopy's struts, trolley shelters, benches, bins, planters, bollards."""
    solid, deco = MB(), MB()
    xs = [-XW + 0.0] + [-88.0 + 8.0 * k for k in range(1, 22)] + [XW]
    y0, y1 = WALK_Y, GLASS_Y + 0.25
    for i in range(len(xs) - 1):
        a, b = xs[i], xs[i + 1]
        solid.face([(a, y0 - WALK_LIP, 0.0), (b, y0 - WALK_LIP, 0.0), (b, y0, WALK_H), (a, y0, WALK_H)], CURB, hint=UP)
        solid.face([(a, y0, WALK_H), (b, y0, WALK_H), (b, y0 + 1.1, WALK_H), (a, y0 + 1.1, WALK_H)], ("B9B8B0", CURB)[i % 2], hint=UP)
        solid.face([(a, y0 + 1.1, WALK_H), (b, y0 + 1.1, WALK_H), (b, y1, WALK_H), (a, y1, WALK_H)], (PAVE, "D0CFC8")[i % 2], hint=UP)
    # the canopy's struts: a foot on the walk, two arms up to the roof
    for x, y in STRUTS:
        box(solid, x - 0.3, x + 0.3, y - 0.3, y + 0.3, WALK_H, WALK_H + 0.45, CONC_D, top=STEEL_DK, skip=("-z",))
        beam(solid, (x, y, WALK_H + 0.45), (x, 50.2, 8.55), 0.2, WHITE)
        beam(solid, (x, y, WALK_H + 0.45), (x, 56.2, 10.0), 0.16, WHITE)
    # bollards along the kerb, between the struts
    x = -84.0
    while x <= 84.0:
        if all(abs(x - z) > 2.4 for z in (-22.0, 22.0)):
            cylinder(solid, x, WALK_Y + 0.45, 0.11, WALK_H, WALK_H + 0.85, 6, STEEL, top=STEEL_DK)
            cylinder(deco, x, WALK_Y + 0.45, 0.125, WALK_H + 0.6, WALK_H + 0.7, 6, YELLOW)
        x += 6.0
    for rx, ry in RACKS:
        # a shelter: two hoops, a tinted roof, a back rail; the trolleys nested under it
        for sx in (-2.6, 2.6):
            for sy in (-0.8, 0.8):
                box(solid, rx + sx - 0.05, rx + sx + 0.05, ry + sy - 0.05, ry + sy + 0.05, WALK_H, 2.2, STEEL_DK, skip=("-z", "+z"))
        box(deco, rx - 2.75, rx + 2.75, ry - 0.95, ry + 0.95, 2.2, 2.28, "3B4F60", top=STEEL_LT)
        box(deco, rx - 2.6, rx + 2.6, ry + 0.74, ry + 0.8, 0.9, 0.98, STEEL_LT)
        for k in range(7):
            trolley(deco, rx - 1.6 + k * 0.46, ry - 0.05 + (k % 2) * 0.017, 1, lift=(k % 2) * 0.015)
    trolley(deco, -30.5, 53.4, -1)
    trolley(deco, 12.4, 52.9, 1)
    trolley(deco, 61.0, 53.8, -1)
    for bx_ in (-60.0, -36.0, -12.0, 12.0, 36.0, 60.0):
        # a bench: slats on two feet, a back
        for f in (-0.8, 0.8):
            box(deco, bx_ + f - 0.05, bx_ + f + 0.05, 55.2, 55.7, WALK_H, 0.58, STEEL_DK, skip=("-z",))
        box(deco, bx_ - 1.0, bx_ + 1.0, 55.15, 55.72, 0.58, 0.64, "6E4A2A")
        box(deco, bx_ - 1.0, bx_ + 1.0, 55.74, 55.8, 0.7, 1.05, "6E4A2A")
        # a bin beside it, a planter on the other side
        cylinder(deco, bx_ + 1.7, 55.4, 0.26, WALK_H, 0.95, 8, STEEL_DK, top=DARK)
        cbox(solid, bx_ - 3.2, bx_ - 1.8, 54.9, 55.9, WALK_H, 0.7, CONC, top="3A7A3A")
        tree_crown(deco, bx_ - 2.5, 55.4, 0.7, 1.5, 0.55, LEAF)
    return solid.build("SOLID_ParkAirport_walk", parent=root), deco.build("DECO_ParkAirport_walkdeco", parent=root)

def roof_z(y):
    """The terminal roof's top along its depth: up from the canopy's lip, over the hall, down the back."""
    pts = [(48.8, 8.9), (52.0, 9.75), (58.0, 10.9), (66.0, 11.9), (76.0, 12.3), (86.0, 11.7), (95.0, 10.1)]
    for (a, za), (b, zb) in zip(pts, pts[1:]):
        if a <= y <= b: return za + (zb - za) * (y - a) / (b - a)
    return pts[-1][1]

ROOF_YS = [48.8, 52.0, 58.0, 66.0, 76.0, 86.0, 95.0]

def build_terminal(root):
    """The hall behind the forecourt: its body is the lot's north wall, glazed between white fins, under a wing of a roof."""
    solid, deco, glass, glow, roof = MB(), MB(), MB(), MB(), MB()
    X = TERM_X
    box(solid, -XW - 1.0, XW + 1.0, TERM_Y0, TERM_Y1, 0.0, TERM_H, "3A3C41", skip=("-z", "+z"))
    # glazing in one sheet (the shader cuts its panes), a stone plinth under it, fins and transoms proud of it
    glass.face([(-XW - 0.6, GLASS_Y, 0.75), (XW + 0.6, GLASS_Y, 0.75), (XW + 0.6, GLASS_Y, 9.9), (-XW - 0.6, GLASS_Y, 9.9)], GLASS, hint=(0, -1, 0))
    box(deco, -XW - 0.62, XW + 0.62, GLASS_Y - 0.12, TERM_Y0, WALK_H, 0.75, CONC, top=CURB, skip=("-z", "+y"))
    doors = (-36.0, 0.0, 36.0)
    x = -84.0
    while x <= 84.0:
        if all(abs(x - d) > 3.5 for d in doors):
            box(deco, x - 0.11, x + 0.11, GLASS_Y - 0.3, GLASS_Y - 0.01, 0.75, 9.9, WHITE, skip=("-z", "+y"))
        x += 4.0
    for z in (3.9, 6.9):
        box(deco, -XW - 0.6, XW + 0.6, GLASS_Y - 0.1, GLASS_Y - 0.01, z, z + 0.12, STEEL_LT, skip=("+y",))
    # the doors: a dark portal standing out of the glazing, lit from inside, a coloured lintel over each
    for i, d in enumerate(doors):
        box(deco, d - 3.2, d + 3.2, GLASS_Y - 0.9, GLASS_Y - 0.02, WALK_H, 3.6, "26262E", top=STEEL_DK, skip=("-z", "+y"))
        fy = GLASS_Y - 0.92
        for a, b in ((d - 2.7, d - 0.06), (d + 0.06, d + 2.7)):
            glow.face([(a, fy, WALK_H + 0.08), (b, fy, WALK_H + 0.08), (b, fy, 2.9), (a, fy, 2.9)], "FFF2BF", hint=(0, -1, 0))
        box(deco, d - 3.2, d + 3.2, GLASS_Y - 1.3, GLASS_Y - 0.92, 3.05, 3.5, (BLUE, ORANGE, GREEN)[i], skip=("+y",))
        # the plane sign over the door: a silhouette, no words
        sz = 0.9
        cz = 4.6
        fy2 = GLASS_Y - 0.33
        box(deco, d - 1.5, d + 1.5, GLASS_Y - 0.31, GLASS_Y - 0.02, cz - 0.9, cz + 0.9, BLUE, skip=("+y",))
        sil = [(0.0, 0.75), (0.1, 0.35), (0.75, -0.1), (0.75, -0.28), (0.1, -0.05), (0.07, -0.5), (0.28, -0.68), (0.28, -0.8), (0.0, -0.7),
               (-0.28, -0.8), (-0.28, -0.68), (-0.07, -0.5), (-0.1, -0.05), (-0.75, -0.28), (-0.75, -0.1), (-0.1, 0.35)]
        glow.face([(d + px * sz, fy2, cz + pz * sz) for px, pz in sil], WHITE, hint=(0, -1, 0))
    # the roof: a thin wing, its lip over the forecourt, rising along the hall and arched across it
    def top(x, y):
        return roof_z(y) + 1.6 * math.cos(math.pi * x / (2 * (X + 16.0)))
    xs = [-X - 8.0 + (2 * X + 16.0) * k / 12 for k in range(13)]
    for i in range(len(xs) - 1):
        a, b = xs[i], xs[i + 1]
        for j in range(len(ROOF_YS) - 1):
            ya, yb = ROOF_YS[j], ROOF_YS[j + 1]
            q = [(a, ya, top(a, ya)), (b, ya, top(b, ya)), (b, yb, top(b, yb)), (a, yb, top(a, yb))]
            roof.face(q, (WHITE, "E6E6EA")[(i + j) % 2], hint=UP)
            t = 0.35 if j == 0 else 0.55
            t2 = 0.55
            roof.face([(a, ya, top(a, ya) - t), (b, ya, top(b, ya) - t), (b, yb, top(b, yb) - t2), (a, yb, top(a, yb) - t2)], STEEL_LT, hint=DOWN)
        ya, yb = ROOF_YS[0], ROOF_YS[-1]
        roof.face([(a, ya, top(a, ya) - 0.35), (b, ya, top(b, ya) - 0.35), (b, ya, top(b, ya)), (a, ya, top(a, ya))], BLUE, hint=(0, -1, 0))
        roof.face([(a, yb, top(a, yb) - 0.55), (b, yb, top(b, yb) - 0.55), (b, yb, top(b, yb)), (a, yb, top(a, yb))], STEEL_LT, hint=(0, 1, 0))
    for x, s in ((xs[0], -1), (xs[-1], 1)):
        for j in range(len(ROOF_YS) - 1):
            ya, yb = ROOF_YS[j], ROOF_YS[j + 1]
            t = 0.35 if j == 0 else 0.55
            roof.face([(x, ya, top(x, ya) - t), (x, yb, top(x, yb) - 0.55), (x, yb, top(x, yb)), (x, ya, top(x, ya))], STEEL_LT, hint=(s, 0, 0))
    # behind the glazing's top: the hall's wall up to the roof, so nothing shows between them
    box(deco, -XW - 1.0, XW + 1.0, TERM_Y0, TERM_Y0 + 0.4, TERM_H, 12.0, "3A3C41", skip=("-z", "+z", "+y"))
    # plant on the roof's back, the piers out to the stands, their glazing and jet bridges
    for x in (-52.0, -20.0, 24.0, 56.0):
        cbox(deco, x - 3.0, x + 3.0, 80.0, 85.0, top(x, 82.0) - 0.4, top(x, 82.0) + 1.4, STEEL, top=STEEL_DK)
    for s in (1, -1):
        x0, x1 = sorted((s * (XW + 1.0), s * 190.0))
        box(deco, x0, x1, 66.0, 82.0, GROUND_Z, 6.6, "D9D9D3", top="B6BDC4", skip=("-z", "-x" if s > 0 else "+x"))
        box(deco, x0 - 0.5, x1 + 0.5, 65.5, 82.5, 6.6, 7.1, WHITE, top="C9CDD2", skip=("-z",))
        for y, hn in ((65.9, -1), (82.1, 1)):
            glass.face([(x0 + 1.0, y, 2.6), (x1 - 1.0, y, 2.6), (x1 - 1.0, y, 5.8), (x0 + 1.0, y, 5.8)], GLASS, hint=(0, hn, 0))
        gx = s * 190.1
        glass.face([(gx, 67.0, 2.6), (gx, 81.0, 2.6), (gx, 81.0, 5.8), (gx, 67.0, 5.8)], GLASS, hint=(s, 0, 0))
        for bx_ in (s * 120.0, s * 165.0):
            # a jet bridge from the pier's south face out to its stand
            box(deco, bx_ - 1.5, bx_ + 1.5, 44.0, 65.9, 3.6, 6.4, "C9CDD2", top=STEEL, skip=("+y", "-y"))
            box(deco, bx_ - 1.7, bx_ + 1.7, 41.5, 44.0, 3.4, 6.6, STEEL, top=STEEL_DK)
            cylinder(deco, bx_, 46.0, 0.35, GROUND_Z, 3.6, 8, STEEL_DK)
            box(deco, bx_ - 1.52, bx_ + 1.52, 50.0, 62.0, 4.5, 5.5, GLASS, skip=("+z", "-z", "+y", "-y"))
    return (solid.build("SOLID_ParkAirportTerminal", parent=root), deco.build("DECO_ParkAirportTerminal_trim", parent=root),
            glass.build("DECO_ParkAirport_glass_terminal", parent=root), glow.build("DECO_ParkAirport_glow_terminal", parent=root),
            roof.build("DECO_ParkAirport_paint_roof", parent=root))

TOWER = (-58.0, 118.0)

def build_tower(root):
    mb, glass, glow = MB(), MB(), MB()
    x, y = TOWER
    n = 8
    def ring(r, z, a0=math.pi / 8):
        return [(px, py, z) for px, py in circle(n, r, x, y, a0)]
    def band(r0, z0, r1, z1, cols, m=mb):
        a, b = ring(r0, z0), ring(r1, z1)
        for i in range(n):
            j = (i + 1) % n
            m.face([a[i], a[j], b[j], b[i]], cols[i % len(cols)], away=(x, y, (z0 + z1) / 2))
    band(3.6, GROUND_Z, 3.2, 3.0, (CONC, C_CONC_A))
    band(3.2, 3.0, 2.6, 29.0, (WHITE, "E6E6EA"))
    band(2.6, 29.0, 5.4, 32.0, ("D9D9D3", "C9CDD2"))
    # the gallery: a slab, its rail
    band(5.4, 32.0, 6.3, 32.0, (STEEL_DK,))
    band(6.3, 32.0, 6.3, 32.3, (STEEL,))
    mb.face(ring(6.3, 32.3), STEEL_DK, hint=UP)
    band(6.19, 33.3, 6.19, 33.38, (STEEL_LT,))
    band(6.19, 33.38, 6.11, 33.38, (STEEL_LT,))
    inner_a, inner_b = ring(6.11, 33.3), ring(6.11, 33.38)
    for i in range(n):
        j = (i + 1) % n
        mb.face([inner_a[i], inner_a[j], inner_b[j], inner_b[i]], STEEL_LT, hint=(x - inner_a[i][0], y - inner_a[i][1], 0))
    for px, py, _ in ring(6.15, 0.0):
        box(mb, px - 0.03, px + 0.03, py - 0.03, py + 0.03, 32.3, 33.3, STEEL_LT, skip=("-z", "+z"))
    # the cab: panes leaning out, a sill under them, a thick roof with a red edge
    band(5.0, 32.3, 5.0, 33.0, ("D9D9D3",))
    band(5.0, 33.0, 5.9, 36.0, (GLASS,), m=glass)
    cab = ring(5.92, 36.0)
    low = ring(5.02, 33.0)
    for i in range(n):
        beam(mb, low[i], cab[i], 0.14, WHITE)
    band(6.2, 36.0, 6.2, 36.5, (RED,))
    mb.face(ring(6.2, 36.0), STEEL_LT, hint=DOWN)
    band(6.2, 36.5, 4.0, 37.1, ("C9CDD2", "B6BDC4"))
    mb.face(ring(4.0, 37.1), STEEL, hint=UP)
    # windows up the shaft: a dark slit a face, 2 cm proud
    for k in (0, 2, 4, 6):
        a = math.pi / 8 + (k + 0.5) * 2 * math.pi / n
        c, s = math.cos(a), math.sin(a)
        for z in (8.0, 15.0, 22.0):
            r = (3.2 + (2.6 - 3.2) * (z + 1.0 - 3.0) / 26.0) * math.cos(math.pi / n) + 0.03
            px, py = x + c * r, y + s * r
            mb.face([(px - s * 0.35, py + c * 0.35, z), (px + s * 0.35, py - c * 0.35, z), (px + s * 0.35, py - c * 0.35, z + 2.0), (px - s * 0.35, py + c * 0.35, z + 2.0)], GLASS, hint=(c, s, 0))
    # aerials, the radar's pedestal, the beacon
    cylinder(mb, x, y, 0.5, 37.1, 38.4, 8, STEEL_DK, top=DARK)
    cylinder(mb, x + 2.4, y - 1.2, 0.07, 37.1, 43.0, 6, STEEL_DK, top=DARK)
    cylinder(mb, x - 2.2, y + 1.6, 0.05, 37.1, 41.0, 6, STEEL_DK, top=DARK)
    box(glow, x + 2.4 - 0.16, x + 2.4 + 0.16, y - 1.2 - 0.16, y - 1.2 + 0.16, 43.0, 43.35, "F23333")
    t = mb.build("DECO_ParkAirportTower", parent=root)
    g = glass.build("DECO_ParkAirport_glass_tower", parent=root)
    b = glow.build("DECO_ParkAirport_glow_beacon", parent=root)
    radar = MB()
    box(radar, -0.16, 0.16, -0.16, 0.16, 0.0, 0.7, STEEL_DK, skip=("-z",))
    # a curved bar of a reflector, in three flat leaves, and its feed horn
    for a0, a1 in ((-2.6, -0.9), (-0.9, 0.9), (0.9, 2.6)):
        y0, y1 = 0.25 * a0 * a0 * 0.12, 0.25 * a1 * a1 * 0.12
        hull(radar, [(a0, -y0 - 0.5, 0.7), (a1, -y1 - 0.5, 0.7), (a1, -y1 - 0.5, 2.0), (a0, -y0 - 0.5, 2.0)],
             [(a0, -y0 - 0.42, 0.7), (a1, -y1 - 0.42, 0.7), (a1, -y1 - 0.42, 2.0), (a0, -y0 - 0.42, 2.0)], ORANGE, WHITE)
    beam(radar, (0, 0, 0.7), (0, -1.5, 1.35), 0.08, STEEL_DK)
    r = radar.build("DECO_ParkAirportRadar", loc=(x, y, 38.4), parent=root)
    return t, g, b, r

def airliner(mb, cx, cy, heading, tail, cowl, z0=TARMAC_Z):
    """An airliner 37.6 m long, 34 m across, its nose along heading (degrees): no words or marks on it, only its colours."""
    ca, sa = math.cos(math.radians(heading)), math.sin(math.radians(heading))
    def W(x, y, z):
        return (cx + ca * x - sa * y, cy + sa * x + ca * y, z0 + z)
    N = 12
    ang = [math.pi / 12 + i * math.pi / 6 for i in range(N)]
    ST = [(18.8, 0.14, 3.15), (17.9, 0.9, 3.3), (16.3, 1.62, 3.5), (13.8, 2.0, 3.6), (-7.5, 2.0, 3.6), (-12.5, 1.55, 3.95), (-16.5, 0.85, 4.35), (-18.8, 0.22, 4.6)]
    rings = [[W(x, r * math.cos(a), zc + r * math.sin(a)) for a in ang] for x, r, zc in ST]
    for k in range(len(ST) - 1):
        mid = W((ST[k][0] + ST[k + 1][0]) / 2, 0, (ST[k][2] + ST[k + 1][2]) / 2)
        for i in range(N):
            j = (i + 1) % N
            up = math.sin(ang[i] + math.pi / 12)
            col = WHITE if up > -0.6 else "C9CDD2"
            if k == 1 and 0.2 < up < 0.9: col = "24303B"            # the flight deck's panes
            if k >= 5 and up > -0.6: col = tail
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], col, away=mid)
    mb.face(rings[0], WHITE, hint=(ca, sa, 0))
    mb.face(rings[-1], tail, hint=(-ca, -sa, 0))
    # the cabin's window line and a stripe under it, on the flat of each side, 1.5 cm proud
    for s in (1, -1):
        y = s * (2.0 * math.cos(math.pi / 12) + 0.015)
        hn = (-sa * s, ca * s, 0)
        mb.face([W(13.0, y, 3.66), W(-7.0, y, 3.66), W(-7.0, y, 3.98), W(13.0, y, 3.98)], "24303B", hint=hn)
        mb.face([W(13.4, y, 3.3), W(-7.3, y, 3.3), W(-7.3, y, 3.5), W(13.4, y, 3.5)], tail, hint=hn)
        # wing, winglet, engine and its pylon, tailplane, main gear
        hull(mb, [W(3.6, s * 1.7, 3.05), W(-3.2, s * 1.7, 3.05), W(-6.0, s * 17.0, 3.78), W(-4.4, s * 17.0, 3.78)],
             [W(3.6, s * 1.7, 2.45), W(-3.2, s * 1.7, 2.45), W(-6.0, s * 17.0, 3.62), W(-4.4, s * 17.0, 3.62)], "E6E6EA", "C9CDD2")
        hull(mb, [W(-4.5, s * 16.95, 3.7), W(-5.9, s * 16.95, 3.7), W(-6.5, s * 17.2, 5.5), W(-5.8, s * 17.2, 5.5)],
             [W(-4.5, s * 17.07, 3.7), W(-5.9, s * 17.07, 3.7), W(-6.5, s * 17.3, 5.5), W(-5.8, s * 17.3, 5.5)], tail)
        E = [(3.9, 0.92), (3.3, 1.08), (1.1, 1.0), (0.2, 0.68)]
        n = 10
        er = [[W(x, s * 5.9 + r * math.cos(2 * math.pi * i / n), 1.75 + r * math.sin(2 * math.pi * i / n)) for i in range(n)] for x, r in E]
        for k in range(len(E) - 1):
            mid = W((E[k][0] + E[k + 1][0]) / 2, s * 5.9, 1.75)
            for i in range(n):
                j = (i + 1) % n
                mb.face([er[k][i], er[k][j], er[k + 1][j], er[k + 1][i]], cowl if k == 0 else ("E6E6EA" if k == 1 else STEEL), away=mid)
        mb.face(er[0], DARK, hint=(ca, sa, 0))
        mb.face(er[-1], DARK, hint=(-ca, -sa, 0))
        hull(mb, [W(3.0, s * 5.75, 2.95), W(0.6, s * 5.75, 2.95), W(0.6, s * 6.05, 2.95), W(3.0, s * 6.05, 2.95)],
             [W(3.2, s * 5.75, 2.6), W(0.8, s * 5.75, 2.6), W(0.8, s * 6.05, 2.6), W(3.2, s * 6.05, 2.6)], "E6E6EA")
        hull(mb, [W(-14.6, s * 0.7, 4.9), W(-17.9, s * 0.7, 4.9), W(-19.6, s * 6.4, 5.2), W(-18.4, s * 6.4, 5.2)],
             [W(-14.6, s * 0.7, 4.6), W(-17.9, s * 0.7, 4.6), W(-19.6, s * 6.4, 5.1), W(-18.4, s * 6.4, 5.1)], "E6E6EA", "C9CDD2")
        hull(mb, [W(-1.2, s * 2.7, 2.2), W(-1.9, s * 2.7, 2.2), W(-1.9, s * 3.0, 2.2), W(-1.2, s * 3.0, 2.2)],
             [W(-1.2, s * 2.7, 0.9), W(-1.9, s * 2.7, 0.9), W(-1.9, s * 3.0, 0.9), W(-1.2, s * 3.0, 0.9)], STEEL)
        hull(mb, [W(-0.9, s * 2.35, 1.1), W(-2.2, s * 2.35, 1.1), W(-2.2, s * 3.35, 1.1), W(-0.9, s * 3.35, 1.1)],
             [W(-0.9, s * 2.35, 0.0), W(-2.2, s * 2.35, 0.0), W(-2.2, s * 3.35, 0.0), W(-0.9, s * 3.35, 0.0)], DARK)
    # the fin, the nose gear
    hull(mb, [W(-12.2, 0.22, 5.4), W(-17.8, 0.22, 5.2), W(-19.4, 0.08, 12.0), W(-17.6, 0.08, 12.0)],
         [W(-12.2, -0.22, 5.4), W(-17.8, -0.22, 5.2), W(-19.4, -0.08, 12.0), W(-17.6, -0.08, 12.0)], tail)
    hull(mb, [W(13.2, -0.1, 1.9), W(12.9, -0.1, 1.9), W(12.9, 0.1, 1.9), W(13.2, 0.1, 1.9)],
         [W(13.2, -0.1, 0.7), W(12.9, -0.1, 0.7), W(12.9, 0.1, 0.7), W(13.2, 0.1, 0.7)], STEEL)
    hull(mb, [W(13.45, -0.3, 0.8), W(12.65, -0.3, 0.8), W(12.65, 0.3, 0.8), W(13.45, 0.3, 0.8)],
         [W(13.45, -0.3, 0.0), W(12.65, -0.3, 0.0), W(12.65, 0.3, 0.0), W(13.45, 0.3, 0.0)], DARK)

PLANES = [(-120.0, 22.5, 90.0, "1F7A8C", "1F7A8C"), (-165.0, 22.5, 90.0, "CC1F1A", "E6E6EA"),
          (120.0, 22.5, 90.0, "24579A", "F5CC1A"), (165.0, 22.5, 90.0, "FF591A", "E6E6EA")]
JET_FROM, JET_TO, RUNWAY_Y = 560.0, -700.0, 300.0

def build_airliners(root):
    mb = MB()
    for x, y, h, tail, cowl in PLANES:
        airliner(mb, x, y, h, tail, cowl)
    parked = mb.build("DECO_ParkAirport_paint_airliners", parent=root)
    jet = MB()
    airliner(jet, 0.0, 0.0, 180.0, "24579A", "24579A", z0=0.0)
    j = jet.build("DECO_ParkAirportJet", loc=(JET_FROM, RUNWAY_Y, TARMAC_Z), parent=root)
    mk("MK_JET_START", (JET_FROM, RUNWAY_Y, TARMAC_Z), rotz_deg=face_dir_deg(-1, 0), parent=root)
    mk("MK_JET_END", (JET_TO, RUNWAY_Y, TARMAC_Z), rotz_deg=face_dir_deg(-1, 0), parent=root)
    return parked, j

def build_bus_stop(root):
    """The shuttle at its stop in the south-west: a plain bus (no plate, no words), a glazed shelter on the island."""
    solid, deco, glass = MB(), MB(), MB()
    cx, cy, hl, hw = BUS
    x0, x1, y0, y1 = cx - hl, cx + hl, cy - hw, cy + hw
    cbox(solid, x0, x1, y0, y1, 0.38, 1.25, WHITE, top=WHITE)
    box(solid, x0 + 0.06, x1 - 0.12, y0 + 0.05, y1 - 0.05, 1.25, 2.55, "24303B", skip=("-z", "+z"))
    cbox(solid, x0, x1, y0, y1, 2.55, 3.05, WHITE, top="E6E6EA")
    # pillars between its windows, a stripe along its flanks, lamps, a roof pod, the wheels
    for k in range(6):
        px = x0 + 0.3 + k * (2 * hl - 0.9) / 5
        for y, s in ((y0 + 0.04, -1), (y1 - 0.04, 1)):
            deco.face([(px - 0.09, y, 1.25), (px + 0.09, y, 1.25), (px + 0.09, y, 2.55), (px - 0.09, y, 2.55)], WHITE, hint=(0, s, 0))
    for y, s in ((y0 - 0.012, -1), (y1 + 0.012, 1)):
        deco.face([(x0 + 0.3, y, 0.62), (x1 - 0.3, y, 0.62), (x1 - 0.3, y, 0.92), (x0 + 0.3, y, 0.92)], "1F7A8C", hint=(0, s, 0))
        deco.face([(x0 + 0.3, y, 0.98), (x1 - 0.3, y, 0.98), (x1 - 0.3, y, 1.06), (x0 + 0.3, y, 1.06)], ORANGE, hint=(0, s, 0))
    for s in (1, -1):
        deco.face([(x1 + 0.012, cy + s * 0.95 - 0.2, 0.62), (x1 + 0.012, cy + s * 0.95 + 0.2, 0.62), (x1 + 0.012, cy + s * 0.95 + 0.2, 0.84), (x1 + 0.012, cy + s * 0.95 - 0.2, 0.84)], "FFF2BF", hint=(1, 0, 0))
        deco.face([(x0 - 0.012, cy + s * 0.95 - 0.2, 0.7), (x0 - 0.012, cy + s * 0.95 + 0.2, 0.7), (x0 - 0.012, cy + s * 0.95 + 0.2, 0.92), (x0 - 0.012, cy + s * 0.95 - 0.2, 0.92)], "F23333", hint=(-1, 0, 0))
    cbox(deco, cx - 2.2, cx + 1.0, cy - 0.8, cy + 0.8, 3.05, 3.3, "C9CDD2", top=STEEL)
    for wx in (x0 + 2.3, x1 - 2.6):
        for wy in (y0 + 0.16, y1 - 0.16):
            hcyl(deco, (wx, wy, 0.5), "y", 0.5, 0.15, 12, "1A1A1C", cap="5A5F66")
    box(deco, x0 + 0.5, x1 - 0.5, y0 + 0.25, y1 - 0.25, 0.3, 0.4, DARK, skip=("+z",))
    # the shelter: posts, a roof, a glazed back, a bench; a pole with the stop's sign (a disc, no words)
    ix0, ix1, iy0, iy1 = ISLES[-1][:4]
    sx0, sx1, sy = ix0 + 4.0, ix1 - 6.0, iy0 + 0.9
    for x in (sx0, (sx0 + sx1) / 2, sx1):
        box(solid, x - 0.06, x + 0.06, sy - 0.06, sy + 0.06, WALK_H, 2.5, STEEL_DK, skip=("-z", "+z"))
    cbox(deco, sx0 - 0.4, sx1 + 0.4, sy - 0.35, sy + 1.9, 2.5, 2.62, "1F7A8C", top=STEEL_LT)
    glass.face([(sx0 + 0.1, sy, 0.5), (sx1 - 0.1, sy, 0.5), (sx1 - 0.1, sy, 2.3), (sx0 + 0.1, sy, 2.3)], GLASS, hint=(0, 1, 0))
    glass.face([(sx0 + 0.1, sy - 0.02, 0.5), (sx1 - 0.1, sy - 0.02, 0.5), (sx1 - 0.1, sy - 0.02, 2.3), (sx0 + 0.1, sy - 0.02, 2.3)], GLASS, hint=(0, -1, 0))
    box(deco, sx0 + 0.6, sx1 - 0.6, sy + 0.3, sy + 0.75, 0.55, 0.62, "6E4A2A")
    for x in (sx0 + 0.9, sx1 - 0.9):
        box(deco, x - 0.05, x + 0.05, sy + 0.35, sy + 0.7, WALK_H, 0.55, STEEL_DK, skip=("-z",))
    px, py = ix1 - 2.0, iy0 + 2.0
    cylinder(solid, px, py, 0.06, WALK_H, 3.1, 6, STEEL_DK)
    for s in (1, -1):
        deco.face([(px + 0.45 * math.cos(2 * math.pi * k / 12), py + s * 0.07, 3.3 + 0.45 * math.sin(2 * math.pi * k / 12)) for k in range(12)], "1F7A8C", hint=(0, s, 0))
        deco.face([(px + 0.22 * math.cos(2 * math.pi * k / 12), py + s * 0.085, 3.3 + 0.22 * math.sin(2 * math.pi * k / 12)) for k in range(12)], WHITE, hint=(0, s, 0))
    return (solid.build("SOLID_ParkAirportBusStop", parent=root), deco.build("DECO_ParkAirportBusStop_trim", parent=root),
            glass.build("DECO_ParkAirport_glass_stop", parent=root))

def build_corrals(root):
    """Trolley corrals in the south row: two rails on hoops, trolleys left in them."""
    solid, deco = MB(), MB()
    for k in CORRALS:
        x = S_ROW_X0 + BAY_W * k
        y0, y1 = S_ROW_Y - 2.5, S_ROW_Y + 2.5
        for sx in (-1.15, 1.15):
            for y in (y0, (y0 + y1) / 2, y1):
                box(solid, x + sx - 0.04, x + sx + 0.04, y - 0.04, y + 0.04, 0.0, 1.0, STEEL_DK, skip=("-z", "+z"))
            box(solid, x + sx - 0.05, x + sx + 0.05, y0 - 0.05, y1 + 0.05, 1.0, 1.08, YELLOW)
            box(solid, x + sx - 0.035, x + sx + 0.035, y0, y1, 0.5, 0.56, STEEL_LT)
        box(solid, x - 1.15, x + 1.15, y0 - 0.33, y0 - 0.25, 0.0, 1.08, STEEL_DK, skip=("-z",))
        row_sign(deco, x, y0 - 0.29, 1.3, GREEN, 3)
        box(deco, x - 0.04, x + 0.04, y0 - 0.33, y0 - 0.25, 1.08, 1.3, STEEL_DK, skip=("-z", "+z"))
        for t in range(2 + (k % 2)):
            trolley(deco, x - 0.5 + (t % 2) * 0.75, y0 + 0.5 + t * 0.62, 1)
    return solid.build("SOLID_ParkAirport_corrals", parent=root), deco.build("DECO_ParkAirport_corraldeco", parent=root)

def build_entry(root):
    """The way in from the road, shut for the game: bollards across it, a booth on its island, arms down, a canopy over the lanes."""
    solid, deco, glass = MB(), MB(), MB()
    x0, x1, y0, y1 = ENTRY_ISLE
    ym = (y0 + y1) / 2
    cbox(solid, x0, x1, y0, y1, 0.0, 0.16, YELLOW, top=PAVE)
    cbox(solid, 82.2, 85.2, ym - 0.6, ym + 0.6, 0.16, 2.5, WHITE, top=STEEL_LT)
    box(glass, 82.19, 85.21, ym - 0.61, ym + 0.61, 1.15, 2.1, GLASS, skip=("+z", "-z"))
    cbox(deco, 81.9, 85.5, ym - 0.9, ym + 0.9, 2.5, 2.66, BLUE, top=STEEL)
    for s in (1, -1):
        cbox(solid, 81.0, 81.5, ym + s * 0.45 - 0.22, ym + s * 0.45 + 0.22, 0.16, 1.2, ORANGE, top=STEEL_DK)
        a, b = sorted((ym + s * 0.7, ym + s * 4.6))
        for k in range(4):
            ya, yb = a + (b - a) * k / 4, a + (b - a) * (k + 1) / 4
            box(deco, 81.2, 81.3, ya, yb, 1.0, 1.12, (RED, WHITE)[k % 2], skip=tuple(v for v, on in (("-y", k > 0), ("+y", k < 3)) if on))
    for x, y in ENTRY_POSTS:
        cylinder(solid, x, y, 0.2, 0.0, 4.6, 8, STEEL_LT)
        cylinder(deco, x, y, 0.26, 0.0, 0.8, 8, YELLOW, top=YELLOW)
    cbox(deco, 80.5, 87.4, ENTRY_Y0 - 1.6, ENTRY_Y1 + 1.6, 4.6, 5.0, WHITE, top="C9CDD2")
    box(deco, 80.44, 80.5, ENTRY_Y0 - 1.4, ENTRY_Y1 + 1.4, 4.66, 4.94, BLUE, skip=("+x",))
    # the wall's ends at the gap, and the bollards between them
    for y in (ENTRY_Y0 - 0.25, ENTRY_Y1 + 0.25):
        cbox(solid, XW - 0.15, XW + WALL_T + 0.15, y - 0.3, y + 0.3, 0.0, WALL_H + 0.3, CONC, top=STEEL_DK)
    y = ENTRY_Y0 + 0.9
    while y < ENTRY_Y1 - 0.5:
        cylinder(solid, XW + 0.3, y, 0.15, 0.0, 0.95, 8, YELLOW, top=DARK)
        y += 1.17
    return (solid.build("SOLID_ParkAirportEntry", parent=root), deco.build("DECO_ParkAirportEntry_trim", parent=root),
            glass.build("DECO_ParkAirport_glass_entry", parent=root))

# ---------------------------------------------------------------- the world outside

def build_tarmac(root):
    """Apron, taxiways, runway and the road in, one level over the ground; their markings a level over that."""
    mb, marks = MB(), MB()
    Z, M = TARMAC_Z, FARMARK_Z
    def slab(x0, x1, y0, y1, col):
        mb.face([(x0, y0, Z), (x1, y0, Z), (x1, y1, Z), (x0, y1, Z)], col, hint=UP)
    # the aprons either side of the lot (the stands), the apron behind the hall, the taxiways out, the runway
    slab(-250.0, -XW - 1.0, -30.0, 57.2, "9A9A94")
    slab(XW + 1.0, 250.0, -10.0, 57.2, "9A9A94")
    slab(-250.0, 250.0, 57.2, 160.0, "8E8D86")
    slab(-170.0, -140.0, 160.0, 277.0, "6B6B70")
    slab(140.0, 170.0, 160.0, 277.0, "6B6B70")
    slab(-900.0, 900.0, 277.0, 323.0, "3D3D45")
    slab(250.0, 520.0, ENTRY_Y0 - 1.0, ENTRY_Y1 + 1.0, "3D3D45")
    slab(XW + 1.0, 250.0, -40.0, -10.0, "3D3D45")
    # runway: edge lines, a broken middle line, the thresholds' keys
    for y in (278.2, 321.8):
        rect(marks, -880.0, 880.0, y - 0.45, y + 0.45, M, WHITE)
    x = -840.0
    while x < 840.0:
        rect(marks, x, x + 30.0, RUNWAY_Y - 0.45, RUNWAY_Y + 0.45, M, WHITE)
        x += 50.0
    for s in (1, -1):
        for k in range(8):
            y = 281.5 + k * 5.0
            if abs(y + 1.0 - RUNWAY_Y) < 2.2: continue
            a, b = sorted((s * 850.0, s * 880.0))
            rect(marks, a, b, y, y + 2.0, M, WHITE)
    # taxi lines in yellow, the stands' lead-in lines, the road's middle line
    for x in (-155.0, 155.0):
        rect(marks, x - 0.2, x + 0.2, 150.0, 277.0, M, YELLOW)
    rect(marks, -240.0, 240.0, 149.6, 150.0, M, YELLOW)
    for x, y, h, _, _ in PLANES:
        rect(marks, x - 0.2, x + 0.2, -8.0 if x > 0 else -28.0, 41.0, M, YELLOW)
        rect(marks, x - 3.0, x + 3.0, 41.0, 41.5, M, YELLOW)
    x = 256.0
    while x < 516.0:
        rect(marks, x, x + 4.0, -22.1, -21.9, M, WHITE)
        x += 9.0
    return mb.build("DECO_ParkAirport_env_tarmac", parent=root), marks.build("DECO_ParkAirport_env_marks", parent=root)

def build_terrain(root):
    mb = MB()
    mb.face([(x, y, GROUND_Z) for x, y in circle(64, 1100.0)], FIELD, hint=UP)
    return mb.build("DECO_ParkAirport_env_terrain", parent=root)

def build_outside(root):
    mb = MB()
    # cypresses and hedges along the south fence, pines beyond; the sides are open to the stands
    x = -86.0
    while x < 86.0:
        l = RND.uniform(5.0, 9.0)
        hedge(mb, x, x + l - 0.4, -61.5, -58.6, GROUND_Z, RND.uniform(1.5, 2.3))
        x += l
    for i in range(22):
        x = -150.0 + i * 14.2 + RND.uniform(-1.2, 1.2)
        y = -66.5 + RND.uniform(-1.5, 1.5)
        h = RND.uniform(9.0, 13.0)
        cylinder(mb, x, y, 0.22, GROUND_Z, 1.6, 6, "5E4A36")
        tree_crown(mb, x, y, 1.2, h, RND.uniform(1.1, 1.5), PINE)
    for i in range(14):
        x = -230.0 + i * 33.0 + RND.uniform(-5, 5)
        y = -92.0 + RND.uniform(-9, 9)
        cylinder(mb, x, y, 0.3, GROUND_Z, 3.0, 6, "5E4A36")
        tree_crown(mb, x, y, 2.4, RND.uniform(6.0, 9.0), RND.uniform(2.6, 3.6), LEAF)
    # hangars beyond the east stands: arched roofs, tall doors toward the apron
    for hx, hy, w, d, h in ((330.0, 110.0, 70.0, 56.0, 15.0), (330.0, 30.0, 60.0, 50.0, 13.0), (-340.0, 96.0, 64.0, 52.0, 14.0)):
        s = -1 if hx > 0 else 1
        n = 8
        prof = [(-w / 2 + w * k / n, h + (h * 0.45) * math.sin(math.pi * k / n)) for k in range(n + 1)]
        for k in range(n):
            (a, za), (b, zb) = prof[k], prof[k + 1]
            mb.face([(hx - d / 2, hy + a, za), (hx + d / 2, hy + a, za), (hx + d / 2, hy + b, zb), (hx - d / 2, hy + b, zb)], ("C9CDD2", "B6BDC4")[k % 2], hint=UP)
        for fx, sn in ((hx - d / 2, -1), (hx + d / 2, 1)):
            mb.face([(fx, hy + a, z) for a, z in prof] + [(fx, hy + w / 2, GROUND_Z), (fx, hy - w / 2, GROUND_Z)], "D9D9D3", hint=(sn, 0, 0))
        for y, sn in ((hy - w / 2, -1), (hy + w / 2, 1)):
            mb.face([(hx - d / 2, y, GROUND_Z), (hx + d / 2, y, GROUND_Z), (hx + d / 2, y, h), (hx - d / 2, y, h)], "C9CDD2", hint=(0, sn, 0))
        fx = hx + s * (d / 2 + 0.06)
        mb.face([(fx, hy - w * 0.38, GROUND_Z), (fx, hy + w * 0.38, GROUND_Z), (fx, hy + w * 0.38, h * 0.85), (fx, hy - w * 0.38, h * 0.85)], "5A5F66", hint=(s, 0, 0))
        mb.face([(fx + s * 0.02, hy - w * 0.38, h * 0.85), (fx + s * 0.02, hy + w * 0.38, h * 0.85), (fx + s * 0.02, hy + w * 0.38, h * 0.85 + 1.2), (fx + s * 0.02, hy - w * 0.38, h * 0.85 + 1.2)], ORANGE, hint=(s, 0, 0))
    # a hotel and offices beyond the road in, a fuel farm far west: the skyline to the south
    for bx_, by, w, d, h, col in ((300.0, -120.0, 60.0, 18.0, 30.0, "D9D9D3"), (380.0, -150.0, 30.0, 30.0, 18.0, "C9CDD2"), (-300.0, -140.0, 44.0, 20.0, 22.0, "D0CFC8")):
        box(mb, bx_ - w / 2, bx_ + w / 2, by - d / 2, by + d / 2, GROUND_Z, h, col, top=STEEL, skip=("-z",))
        z = 3.0
        while z + 1.6 < h:
            for y, sn in ((by - d / 2 - 0.05, -1), (by + d / 2 + 0.05, 1)):
                mb.face([(bx_ - w / 2 + 1.0, y, z), (bx_ + w / 2 - 1.0, y, z), (bx_ + w / 2 - 1.0, y, z + 1.5), (bx_ - w / 2 + 1.0, y, z + 1.5)], GLASS, hint=(0, sn, 0))
            z += 3.4
    for k in range(4):
        cylinder(mb, -420.0 + (k % 2) * 34.0, 10.0 + (k // 2) * 34.0, 13.0, GROUND_Z, 11.0, 14, WHITE, top="C9CDD2")
    # the approach lights off the runway's end, the dry verges beside it
    for k in range(10):
        x = -900.0 - 14.0 - k * 28.0
        if abs(x) > 1080: break
        beam(mb, (x, RUNWAY_Y, GROUND_Z), (x, RUNWAY_Y, 2.2 + k * 0.25), 0.2, STEEL_DK)
        beam(mb, (x, RUNWAY_Y - 5.0, 2.2 + k * 0.25), (x, RUNWAY_Y + 5.0, 2.2 + k * 0.25), 0.16, ORANGE)
    for x0, x1, y0, y1, c in ((-900, -170, 232, 270, DRY), (-140, 140, 232, 270, DRY), (170, 900, 232, 270, DRY), (-900, 900, 330, 372, DRY), (-640, -280, -330, -190, DRY), (260, 640, -360, -210, "4C4729"), (-120, 160, -330, -150, "3F7A3A")):
        mb.face([(x0, y0, TARMAC_Z), (x1, y0, TARMAC_Z), (x1, y1, TARMAC_Z), (x0, y1, TARMAC_Z)], c, hint=UP)
    o = mb.build("DECO_ParkAirport_outside", parent=root)
    # a windsock on its pole beside the east fence: the sock turns about the pole in Unity
    pole = MB()
    wx, wy = 104.0, 2.0
    cone(pole, wx, wy, 0.16, 0.07, GROUND_Z, 8.0, 6, WHITE, top=ORANGE)
    p = pole.build("DECO_ParkAirport_sockpole", parent=root)
    sock = MB()
    n = 8
    segs = [(0.0, 0.6), (1.0, 0.52), (2.0, 0.44), (3.0, 0.36), (4.0, 0.3)]
    for k in range(len(segs) - 1):
        (a, ra), (b, rb) = segs[k], segs[k + 1]
        for i in range(n):
            j = (i + 1) % n
            A = lambda t, r, q: (t, r * math.cos(2 * math.pi * q / n), r * math.sin(2 * math.pi * q / n))
            sock.face([A(a + 0.15, ra, i), A(a + 0.15, ra, j), A(b + 0.15, rb, j), A(b + 0.15, rb, i)], (ORANGE, WHITE)[k % 2], away=((a + b) / 2, 0, 0))
    sk = sock.build("DECO_ParkAirportSock", loc=(wx, wy, 7.4), parent=root)
    return o, p, sk

def build_hills(root):
    """Low ridges far off, pale with the haze."""
    mb = MB()
    for r, col, hmin, hmax in ((1020.0, "8FA6BF", 40.0, 120.0), (860.0, "7A8FA0", 14.0, 52.0)):
        n = 72
        pts = circle(n, r)
        hs = [hmin + (hmax - hmin) * (0.5 + 0.3 * math.sin(2 * math.pi * i / n * 3 + r) + 0.2 * math.sin(2 * math.pi * i / n * 7 + r * 0.3)) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            mb.face([(pts[i][0], pts[i][1], GROUND_Z), (pts[j][0], pts[j][1], GROUND_Z), (pts[j][0], pts[j][1], hs[j]), (pts[i][0], pts[i][1], hs[i])], col, hint=(-pts[i][0], -pts[i][1], 0))
    return mb.build("DECO_ParkAirport_env_hills", parent=root)

def build_markers(root):
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    for i, (x, y, ix, iy) in enumerate(BAYS):
        mk("MK_BAY_%03d" % (i + 1), (x, y, 0.0), rotz_deg=face_dir_deg(ix, iy), parent=root)
    for i, (x, y, dx, dy) in enumerate(SPAWNS):
        mk("MK_SPAWN_%02d" % (i + 1), (x, y, 0.6), rotz_deg=face_dir_deg(dx, dy), parent=root)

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

def build_scene():
    L.new_scene()
    root = mk("ARENA_ParkAirport", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    build_floor(root); build_paint(root); build_bay_parts(root)
    build_walls(root); build_fence(root); build_gates(root)
    build_islands(root); build_masts(root); build_walk(root); build_terminal(root); build_tower(root)
    build_airliners(root); build_bus_stop(root); build_corrals(root); build_entry(root)
    build_tarmac(root); build_terrain(root); build_outside(root); build_hills(root)
    build_markers(root)
    assert not L._P["new"], "palette untouched"
    bpy.context.view_layer.update()
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    per, total = L.stats()
    export_fbx(os.path.join(ART, "ParkAirport.fbx"))
    lot = bbox(("ROAD_ParkAirport_floor",))
    return dict(tris=total, objects=len(per), lot_floor=dict(size=lot[0], lo=lot[1], hi=lot[2]),
                jet=dict(size=bbox(("DECO_ParkAirportJet",))[0]), tower_top=bbox(("DECO_ParkAirportTower", "DECO_ParkAirport_glow_beacon"))[2][2],
                terminal=dict(size=bbox(("SOLID_ParkAirportTerminal", "DECO_ParkAirport_paint_roof"))[0]),
                per_object={k: v for k, v in sorted(per.items()) if not k.startswith("DECO_ParkAirportBayLamp_")},
                bay_lamps=dict(count=sum(1 for k in per if k.startswith("DECO_ParkAirportBayLamp_")), tris_each=8))

def main():
    plan_bays()
    plan_spawns()
    rep = dict(plan=verify_plan())
    rep["gates"] = [dict(name=g[0], middle=g[1], opening=GATE_HALF * 2) for g in GATES]
    rep["scene"] = build_scene()
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("PARKAIRPORT", json.dumps(rep["plan"]), rep["scene"]["tris"])

main()
