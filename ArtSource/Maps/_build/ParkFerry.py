# Feribot İskelesi (PARK USTASI): a car-ferry terminal at dusk.
# A concrete quay with the sea north and east, a ro-ro ferry moored stern-to; its car deck holds bays and is reached over one
# linkspan ramp, which the terminal tractors use too (quay shed -> ramp -> the ferry's hold and back), timed in Unity by ParkFerryRig
# Exports:
#   Assets/_Game/Art/Arenas/ParkFerry.fbx         the whole scene: quay, ramp, ferry, harbour, markers
#   Assets/_Game/Art/Arenas/ParkFerryTug.fbx      terminal tractor + roll trailer with a container, 3 x 12.5 x 3.9, nose at Unity +Z (Blender -Y)
#   Assets/_Game/Art/Arenas/ParkFerryTugTank.fbx  the same tractor with a tank container
#
# Blender (x, y, z) is Unity (-x, z, -y) about the origin (quay middle line, quay height)
# Unity reads everything from markers:
#   MK_BAY_nnn        a bay's middle on its floor (quay 0, deck DECK_Z), local -Y (Unity forward) pointing into it
#   MK_SPAWN_nn       a start, local -Y its heading
#   MK_LANE_IN/OUT    the tractor's middle at the ends of its run (inside the shed / inside the ferry's hold)
#   MK_RAMP_LO/HI     the ramp's foot on the quay and its head on the deck (lane middle)
#   MK_GATE_S/N       the lane's doors: the shed's and the hold's
#   MK_QUAY_A/B, MK_DECK_A/B   opposite corners of the two floors (the cage is built from them)
#   MK_LAMP_n (warm masts), MK_DECKLAMP_n (cold), MK_WARN_n (red, on while a tractor runs), MK_GO_n (green, off then),
#   MK_SHOP_n (terminal windows), MK_LIGHTHOUSE (the lantern)
#
# usage: blender -b --factory-startup --python ArtSource/Maps/_build/ParkFerry.py
import sys, os, math, random, json

BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy
from mathutils import Vector
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

ART = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "ParkFerry_report.json")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "ParkFerry.blend")

# Existing palette cells only: a colour snaps to the nearest cell of the city palette, which stays untouched.
_snap = {}
SNAP_WORST = [0.0, ""]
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
        if math.sqrt(bd) > SNAP_WORST[0]:
            SNAP_WORST[0], SNAP_WORST[1] = round(math.sqrt(bd), 1), h
    return c
L.cell_of = _snap_cell_of

UP, DOWN = (0, 0, 1), (0, 0, -1)
RND = random.Random(4242)

XW, YS, YN = 80.0, -48.0, 24.0          # quay: x -XW..XW, y YS..YN; sea north and east, walls south and west
WALL_H, WALL_T = 3.0, 0.7
LANE_HALF = 3.5                         # the tractor lane: x -3.5..3.5 from the shed to the hold
RAMP_HALF, RAMP_Y0, RAMP_Y1 = 4.5, YN, 40.0
DECK_Z, DECK_HALF, DECK_Y0, DECK_Y1 = 1.8, 17.0, RAMP_Y1, 106.0
HULL_HALF, BULWARK_Z = 17.8, 3.3
HOLD_END, SHED_END = 124.0, -68.0
LANE_IN_Y, LANE_OUT_Y = -58.0, 115.0    # the tractor's middle at the ends of its run
WATER_Z = -2.2
BAY_W, BAY_D = 3.2, 6.0
LINE_Z, DECAL_Z = 0.02, 0.03
KERB_W, KERB_H = 0.6, 0.45
TUG_L, TUG_W, TUG_H = 12.5, 3.0, 3.9

C_ASPHALT = ["2B2B30", "2D2B29", "33333B", "29292E"]
C_LANE, PAVE_A, PAVE_B = "3D3D45", "8E8D86", "9A9A94"
C_DECK = ["2F6A32", "335C29", "2E5C29"]
WHITE, YELLOW, RED, BLUE = "F2F2ED", "F5CC1A", "CC1F1A", "24579A"
STEEL, STEEL_LT, STEEL_DK, DARK = "8F979F", "C9CDD2", "5A5F66", "1F1F24"
CONC, CONC_D, PANEL_A, PANEL_B = "9A9A94", "6B6B70", "62666C", "8A8D92"
GLASS, CURB, TIMBER, IRON = "3B4F60", "B0AFA8", "5E4A36", "2A2A2E"
HULL_NAVY, HULL_RED, HULL_WHITE = "172438", "A82A22", "E6E6EA"
WARM, WARM2, COLD, ORANGE, GREEN_L, RED_L = "FFE27A", "FFF2BF", "A8D0FF", "FF591A", "33F26B", "F23333"
BOX_COLS = ["CC1F1A", "24579A", "D9B226", "3A7A3A", "A6402F", "7A8FA0", "E6E6EA", "FF591A", "2F4468"]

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
    a, b = circle(n, r0, cx, cy, math.pi / n), circle(n, r1, cx, cy, math.pi / n)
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

def rod(mb, p0, p1, t, col):
    # three-sided, no ends: ropes, rails, stays
    p0, p1 = Vector(p0), Vector(p1)
    d = (p1 - p0).normalized()
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((1, 0, 0))
    u = d.cross(ref).normalized()
    v = d.cross(u).normalized()
    r = t * 0.6
    cs = [(math.cos(a), math.sin(a)) for a in (math.pi / 2, math.pi * 7 / 6, math.pi * 11 / 6)]
    A = [p0 + u * (a * r) + v * (b * r) for a, b in cs]
    B = [p1 + u * (a * r) + v * (b * r) for a, b in cs]
    mid = (p0 + p1) / 2
    for i in range(3):
        j = (i + 1) % 3
        mb.face([A[i], A[j], B[j], B[i]], col, away=mid)

def strip(mb, a, b, w, z, col):
    nx, ny = lnorm(a, b)
    h = w / 2
    mb.face([(a[0] + nx * h, a[1] + ny * h, z), (b[0] + nx * h, b[1] + ny * h, z), (b[0] - nx * h, b[1] - ny * h, z), (a[0] - nx * h, a[1] - ny * h, z)], col, hint=UP)

def extrude(mb, a, b, prof, cols, caps=True, close=False):
    # prof: (offset to the left of a -> b, z) points round a convex section
    nx, ny = lnorm(a, b)
    def P(p, o, z):
        return (p[0] + nx * o, p[1] + ny * o, z)
    co = sum(o for o, _ in prof) / len(prof)
    cz = sum(z for _, z in prof) / len(prof)
    mid = ((a[0] + b[0]) / 2 + nx * co, (a[1] + b[1]) / 2 + ny * co, cz)
    n = len(prof)
    for i in range(n if close else n - 1):
        (o0, z0), (o1, z1) = prof[i], prof[(i + 1) % n]
        mb.face([P(a, o0, z0), P(b, o0, z0), P(b, o1, z1), P(a, o1, z1)], cols[i % len(cols)], away=mid)
    if caps:
        mb.face([P(a, o, z) for o, z in prof], cols[0], hint=(a[0] - b[0], a[1] - b[1], 0))
        mb.face([P(b, o, z) for o, z in prof], cols[0], hint=(b[0] - a[0], b[1] - a[1], 0))

def arrow(mb, x, y, dx, dy, z, col, shaft=2.2, head=1.3, w=0.3, hw=0.75):
    l = math.hypot(dx, dy)
    dx, dy = dx / l, dy / l
    nx, ny = -dy, dx
    strip(mb, (x - dx * shaft, y - dy * shaft), (x, y), w, z, col)
    mb.face([(x + nx * hw, y + ny * hw, z), (x - nx * hw, y - ny * hw, z), (x + dx * head, y + dy * head, z)], col, hint=UP)

def ramp_z(y):
    if y <= RAMP_Y0: return 0.0
    if y >= RAMP_Y1: return DECK_Z
    return DECK_Z * (y - RAMP_Y0) / (RAMP_Y1 - RAMP_Y0)

BAYS = []       # x, y, into x, into y, floor z

def add_row(x0, y0, dx, dy, n, into, z=0.0):
    l = math.hypot(*into)
    ix, iy = into[0] / l, into[1] / l
    for k in range(n):
        BAYS.append((x0 + dx * k, y0 + dy * k, ix, iy, z))

H60 = math.radians(60)
HERR_STEP = BAY_W / math.sin(H60)
D1_Y, D2_Y = -28.4, -2.4                # middles of the two double rows

def plan_bays():
    BAYS.clear()
    # west: two double rows, back to back
    for mid in (D1_Y, D2_Y):
        add_row(-8.6, mid - 3.0, -BAY_W, 0, 12, (0, 1))
        add_row(-8.6, mid + 3.0, -BAY_W, 0, 12, (0, -1))
    # east: marshalling lanes, two herringbone double rows leaning to the ramp
    for mid in (D1_Y, D2_Y):
        add_row(13.0, mid - 3.0 * math.sin(H60), HERR_STEP, 0, 13, (-math.cos(H60), math.sin(H60)))
        add_row(10.0, mid + 3.0 * math.sin(H60), HERR_STEP, 0, 13, (math.cos(H60), -math.sin(H60)))
    # east edge: nose to the sea
    add_row(75.4, -40.0, 0, BAY_W, 14, (1, 0))
    # the promenade row west of the ramp: nose to the sea
    add_row(-12.0, 17.6, -BAY_W, 0, 12, (0, 1))
    # the ferry's car deck: nose to the bulwarks, two groups a side with a casing between
    for side in (1, -1):
        for y0 in (47.6, 75.6):
            add_row(side * 13.4, y0, 0, BAY_W, 8, (side, 0), DECK_Z)

def right_of(ix, iy):
    return (iy, -ix)

SPAWNS = []
def plan_spawns():
    SPAWNS.clear()
    west = [(x, -18.5, 1.0, 0.0) for x in (-46.0, -36.0, -26.0, -16.0)] + [(x + 5.0, -12.0, -1.0, 0.0) for x in (-46.0, -36.0, -26.0, -16.0)]
    east = [(x, -18.5, -1.0, 0.0) for x in (16.0, 26.0, 36.0, 46.0)] + [(x + 5.0, -12.0, 1.0, 0.0) for x in (16.0, 26.0, 36.0, 46.0)]
    # alternate the halves, so a small lobby starts on both sides of the lane
    for a, b in zip(west, east):
        SPAWNS.append(a)
        SPAWNS.append(b)

# solids inside the play area: x0, x1, y0, y1
CONTAINERS = [  # middle x, y, long axis ("x"/"y"), length, colour index, stack
    (-78.0, -38.0, "y", 12.2, 0, 2), (-78.0, -24.0, "y", 12.2, 1, 1), (-78.0, -8.0, "y", 12.2, 3, 2), (-78.0, 8.0, "y", 6.06, 2, 1),
    (-66.0, -45.6, "x", 12.2, 4, 2), (-50.0, -45.6, "x", 6.06, 5, 1), (-30.0, -45.6, "x", 12.2, 1, 1),
    (28.0, -45.6, "x", 12.2, 2, 2), (46.0, -45.6, "x", 6.06, 0, 1), (64.0, -45.6, "x", 12.2, 6, 1),
    (-62.0, -31.0, "y", 12.2, 7, 2), (-59.2, -31.0, "y", 12.2, 8, 1), (-62.0, -6.0, "y", 12.2, 5, 1), (-59.2, -3.0, "y", 6.06, 3, 2),
]
C_W, C_H = 2.44, 2.59
BOOTHS = [18.0, 30.0, 42.0]             # check-in booths: island x middle; y 10.5..15.5
BOOTH_Y0, BOOTH_Y1 = 10.5, 15.5
MAST_ISLES = [(62.5, D1_Y), (62.5, D2_Y)]
MASTS = [(-16.6, D1_Y), (-35.8, D1_Y), (-16.6, D2_Y), (-35.8, D2_Y)] + MAST_ISLES
PROM_LAMPS = [(x, 22.6) for x in (-70.0, -54.0, -38.0, -22.0, -8.0, 8.0, 22.0, 38.0, 54.0, 70.0)] + [(78.9, y) for y in (-44.8, -28.8, -12.8, 6.4)]
BOLLARDS = [(x, 22.9) for x in (-60.0, -44.0, -28.0, -12.0, 12.0, 28.0, 44.0, 60.0)] + [(78.9, y) for y in (-36.8, -20.8, 14.0)]
DRUMS = [(66.0, 14.5), (68.6, 15.6), (66.4, 17.2)]
CASINGS = [(s * 15.2, 72.8) for s in (1, -1)]          # on the deck, between the bay groups: 3.2 x 1.6
DECK_POSTS = [(s * 16.5, y) for s in (1, -1) for y in (42.0, 72.8, 102.5)]

def container_rect(c):
    x, y, axis, ln = c[0], c[1], c[2], c[3]
    hx, hy = (ln / 2, C_W / 2) if axis == "x" else (C_W / 2, ln / 2)
    return (x - hx, x + hx, y - hy, y + hy)

def solid_rects():
    r = [container_rect(c) + ("container",) for c in CONTAINERS]
    r += [(x - 1.0, x + 1.0, BOOTH_Y0, BOOTH_Y1, "booth") for x in BOOTHS]
    r += [(x - 1.1, x + 1.1, y - 2.2, y + 2.2, "mast isle") for x, y in MAST_ISLES]
    r += [(x - 0.25, x + 0.25, y - 0.25, y + 0.25, "mast") for x, y in MASTS]
    r += [(x - 0.2, x + 0.2, y - 0.2, y + 0.2, "lamp") for x, y in PROM_LAMPS]
    r += [(x - 0.45, x + 0.45, y - 0.45, y + 0.45, "bollard") for x, y in BOLLARDS]
    r += [(x - 1.0, x + 1.0, y - 1.0, y + 1.0, "drum") for x, y in DRUMS]
    r += [(x - 1.6, x + 1.6, y - 0.8, y + 0.8, "casing") for x, y in CASINGS]
    r += [(x - 0.2, x + 0.2, y - 0.2, y + 0.2, "deck post") for x, y in DECK_POSTS]
    return r

def bay_corners(b, grow=0.0):
    x, y, ix, iy = b[:4]
    rx, ry = right_of(ix, iy)
    return [(x + ix * a * (BAY_D / 2 + grow) + rx * c * (BAY_W / 2 + grow), y + iy * a * (BAY_D / 2 + grow) + ry * c * (BAY_W / 2 + grow))
            for a, c in ((1, 1), (1, -1), (-1, -1), (-1, 1))]

def rects_overlap(A, B):
    # separating axes of two convex quads
    for poly in (A, B):
        for i in range(4):
            a, b = poly[i], poly[(i + 1) % 4]
            nx, ny = lnorm(a, b)
            pa = [p[0] * nx + p[1] * ny for p in A]
            pb = [p[0] * nx + p[1] * ny for p in B]
            if max(pa) <= min(pb) + 1e-6 or max(pb) <= min(pa) + 1e-6:
                return False
    return True

def in_quay(p, m):
    return -XW + m <= p[0] <= XW - m and YS + m <= p[1] <= YN - m

def in_deck(p, m):
    return -DECK_HALF + m <= p[0] <= DECK_HALF - m and DECK_Y0 + m <= p[1] <= DECK_Y1 - m

def verify_plan():
    errors = []
    solids = solid_rects()
    def hits(x, y, m=0.0):
        return [s[4] for s in solids if s[0] - m <= x <= s[1] + m and s[2] - m <= y <= s[3] + m]
    on_deck = 0
    for i, b in enumerate(BAYS):
        deck = b[4] > 0.1
        on_deck += deck
        inside = in_deck if deck else in_quay
        for p in bay_corners(b):
            if not inside(p, 0.3): errors.append("bay %d outside its floor %s" % (i + 1, p))
            if abs(p[0]) < LANE_HALF + 1.5: errors.append("bay %d on the lane %s" % (i + 1, p))
            if not deck and p[0] > XW - KERB_W - 0.3: errors.append("bay %d in the east kerb" % (i + 1))
            if not deck and p[1] > YN - KERB_W - 0.3: errors.append("bay %d in the north kerb" % (i + 1))
        rx, ry = right_of(b[2], b[3])
        for a in (-0.9, -0.45, 0, 0.45, 0.9):
            for c in (-0.8, -0.4, 0, 0.4, 0.8):
                x = b[0] + b[2] * a * BAY_D / 2 + rx * c * BAY_W / 2
                y = b[1] + b[3] * a * BAY_D / 2 + ry * c * BAY_W / 2
                if hits(x, y): errors.append("bay %d hits %s" % (i + 1, hits(x, y)))
        ax, ay = b[0] - b[2] * 8, b[1] - b[3] * 8
        if not inside((ax, ay), 1.5): errors.append("bay %d aisle outside" % (i + 1))
        if hits(ax, ay, 1.0): errors.append("bay %d aisle blocked %s" % (i + 1, hits(ax, ay, 1.0)))
        if abs(ax) < LANE_HALF + 1.0: errors.append("bay %d aisle on the lane" % (i + 1))
    shrunk = [bay_corners(b, -0.01) for b in BAYS]
    for i in range(len(BAYS)):
        for j in range(i + 1, len(BAYS)):
            if abs(BAYS[i][4] - BAYS[j][4]) > 0.1: continue
            if math.hypot(BAYS[i][0] - BAYS[j][0], BAYS[i][1] - BAYS[j][1]) > 8.0: continue
            if rects_overlap(shrunk[i], shrunk[j]): errors.append("bays %d %d overlap" % (i + 1, j + 1))
    grown = [bay_corners(b, 1.0) for b in BAYS]
    for i, s in enumerate(SPAWNS):
        if not in_quay(s[:2], 4.0): errors.append("spawn %d outside" % i)
        if abs(s[0]) < LANE_HALF + 4.0: errors.append("spawn %d on the lane" % i)
        if hits(s[0], s[1], 3.0): errors.append("spawn %d near %s" % (i, hits(s[0], s[1], 3.0)))
        car = [(s[0] + a * 0.05, s[1] + c * 0.05) for a, c in ((1, 1), (1, -1), (-1, -1), (-1, 1))]
        for j, g in enumerate(grown):
            if BAYS[j][4] < 0.1 and rects_overlap(car, g): errors.append("spawn %d in bay %d" % (i, j + 1))
        for t in SPAWNS[i + 1:]:
            if math.hypot(s[0] - t[0], s[1] - t[1]) < 6.5: errors.append("spawns too close %s %s" % (s, t))
    for s in solids:
        if s[0] < LANE_HALF + 1.0 and s[1] > -LANE_HALF - 1.0: errors.append("solid %s on the lane" % (s,))
        mid = ((s[0] + s[1]) / 2, (s[2] + s[3]) / 2)
        if not (in_quay(mid, 0.0) or in_deck(mid, 0.0)): errors.append("solid %s off the floors" % (s,))
    if RAMP_HALF - TUG_W / 2 < 2.7: errors.append("no room beside the tractor on the ramp")
    if errors:
        raise RuntimeError("layout: " + "; ".join(errors[:12]) + " (%d)" % len(errors))
    slope = math.degrees(math.atan2(DECK_Z, RAMP_Y1 - RAMP_Y0))
    return dict(bays=len(BAYS), deck_bays=on_deck, quay_bays=len(BAYS) - on_deck, spawns=len(SPAWNS),
                quay=[2 * XW, YN - YS], deck=[2 * DECK_HALF, DECK_Y1 - DECK_Y0, DECK_Z],
                ramp=dict(width=2 * RAMP_HALF, length=RAMP_Y1 - RAMP_Y0, rise=DECK_Z, slope_deg=round(slope, 2), beside_tractor=RAMP_HALF - TUG_W / 2),
                lane_run=LANE_OUT_Y - LANE_IN_Y)

# ---------------------------------------------------------------- quay

def build_quay(root):
    mb = MB()
    xs = [-81.0, -64.6, -48.8, -35.8, -22.2, -7.0, -LANE_HALF, LANE_HALF, 7.0, 22.0, 36.0, 50.0, 62.0, 72.4, XW]
    ys = [-49.0, -34.4, -22.4, -8.4, 3.6, 14.6, 20.6, YN]
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            if xs[i] == -LANE_HALF: col = C_LANE
            elif ys[j] == 20.6: col = (PAVE_A, PAVE_B)[i % 2]
            else: col = RND.choice(C_ASPHALT)
            mb.face([(xs[i], ys[j], 0.0), (xs[i + 1], ys[j], 0.0), (xs[i + 1], ys[j + 1], 0.0), (xs[i], ys[j + 1], 0.0)], col, hint=UP)
    mb.face([(-81.0, -49.0, -0.3), (XW, -49.0, -0.3), (XW, -49.0, 0.0), (-81.0, -49.0, 0.0)], CONC_D, hint=(0, -1, 0))
    mb.face([(-81.0, -49.0, -0.3), (-81.0, YN, -0.3), (-81.0, YN, 0.0), (-81.0, -49.0, 0.0)], CONC_D, hint=(-1, 0, 0))
    # the sea faces: concrete above the tide line, dark and wet below, down under the water
    k = 0
    x = -81.0
    while x < XW - 0.01:
        x1 = min(XW, x + 11.5)
        mb.face([(x, YN, -1.2), (x1, YN, -1.2), (x1, YN, 0.0), (x, YN, 0.0)], (CONC, PAVE_A)[k % 2], hint=(0, 1, 0))
        mb.face([(x, YN, -4.4), (x1, YN, -4.4), (x1, YN, -1.2), (x, YN, -1.2)], ("33333B", "2B2B30")[k % 2], hint=(0, 1, 0))
        x, k = x1, k + 1
    y = -49.0
    while y < YN - 0.01:
        y1 = min(YN, y + 12.2)
        mb.face([(XW, y, -1.2), (XW, y1, -1.2), (XW, y1, 0.0), (XW, y, 0.0)], (CONC, PAVE_A)[k % 2], hint=(1, 0, 0))
        mb.face([(XW, y, -4.4), (XW, y1, -4.4), (XW, y1, -1.2), (XW, y, -1.2)], ("33333B", "2B2B30")[k % 2], hint=(1, 0, 0))
        y, k = y1, k + 1
    return mb.build("ROAD_ParkFerry_quay", parent=root)

def paint_lines(mb, bays, z, col):
    lines = {}
    for x, y, ix, iy, _ in bays:
        # back to back rows share their lines: one family for both ways in
        flip = ix < -1e-6 or (abs(ix) < 1e-6 and iy < 0)
        if flip: ix, iy = -ix, -iy
        rx, ry = right_of(ix, iy)
        for side in (1, -1):
            c = (x * rx + y * ry) + side * BAY_W / 2
            t = x * ix + y * iy
            key = next((k for k in lines if abs(k[0] - ix) < 1e-3 and abs(k[1] - iy) < 1e-3 and abs(k[2] - c) < 0.02), (ix, iy, c))
            lines.setdefault(key, []).append((t - BAY_D / 2 + 0.1, t + BAY_D / 2) if flip else (t - BAY_D / 2, t + BAY_D / 2 - 0.1))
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
            strip(mb, (rx * c + ix * a, ry * c + iy * a), (rx * c + ix * b, ry * c + iy * b), 0.12, z, col)

def build_paint(root):
    mb = MB()
    Z = LINE_Z
    paint_lines(mb, [b for b in BAYS if b[4] < 0.1], Z, WHITE)
    # back to back lines of the west rows
    for mid in (D1_Y, D2_Y):
        strip(mb, (-45.6, mid), (-6.9, mid), 0.14, Z, YELLOW)
    # the tractor lane: edge lines, chevrons the way in, a hatched box where the middle drive crosses
    for x in (-LANE_HALF + 0.14, LANE_HALF - 0.14):
        strip(mb, (x, YS), (x, YN), 0.2, Z, YELLOW)
    y = -44.0
    while y <= 20.0:
        if not -22.5 < y < -8.0:
            for side in (1, -1):
                mb.face([(0.0, y, Z), (side * 2.6, y - 3.0, Z), (side * 2.6, y - 2.0, Z), (0.0, y + 1.0, Z)], YELLOW, hint=UP)
        y += 8.0
    for k in range(9):
        y0 = -22.0 + k * 1.5
        mb.face([(-3.1, y0, Z), (3.1, y0 + 1.6, Z), (3.1, y0 + 2.0, Z), (-3.1, y0 + 0.4, Z)], YELLOW, hint=UP)
    # stop bars at the ramp's foot and arrows up it
    for side in (1, -1):
        strip(mb, (side * 3.7, 21.4), (side * 8.2, 21.4), 0.4, Z, WHITE)
    # the queue lanes east of the ramp: dashes and arrows to it
    for y in (17.0, 19.6):
        x = 10.0
        while x < 70.0:
            strip(mb, (x, y), (x + 3.0, y), 0.14, Z, WHITE)
            x += 5.0
    for x in (22.0, 40.0, 58.0):
        arrow(mb, x, 18.3, -1, 0, Z, WHITE)
    for x in (-58.0, -28.0, 30.0, 56.0):
        arrow(mb, x, -39.4, 1 if x < 0 else -1, 0, Z, WHITE)
    for x in (-52.0, -24.0, 24.0, 52.0):
        arrow(mb, x, -15.4, -1 if x < 0 else 1, 0, Z, WHITE)
    for x in (-40.0, -20.0, 24.5, 54.0):
        arrow(mb, x, 9.2 if x < 0 else 6.6, 1 if x < 0 else -1, 0, Z, WHITE)
    # the promenade's edge line and hatching in front of the booths
    strip(mb, (-80.0, 20.9), (-49.2, 20.9), 0.14, Z, YELLOW)
    strip(mb, (8.4, 20.9), (79.0, 20.9), 0.14, Z, YELLOW)
    for x in BOOTHS:
        for k in range(4):
            yy = BOOTH_Y0 - 2.6 + k * 0.6
            mb.face([(x - 0.9, yy, Z), (x + 0.9, yy + 0.3, Z), (x + 0.9, yy + 0.55, Z), (x - 0.9, yy + 0.25, Z)], YELLOW, hint=UP)
    # container slots along the walls
    for c in CONTAINERS:
        x0, x1, y0, y1 = container_rect(c)
        if c[2] == "x":
            strip(mb, (x0 - 0.3, y1 + 0.35), (x1 + 0.3, y1 + 0.35), 0.14, Z, YELLOW)
        elif c[0] < -70:
            strip(mb, (x1 + 0.35, y0 - 0.3), (x1 + 0.35, y1 + 0.3), 0.14, Z, YELLOW)
    o = mb.build("DECO_ParkFerry_paint", parent=root)

    # drains and manholes: dark grates in a paler frame, one rung over the lines
    dr = MB()
    Z2 = DECAL_Z
    for x, y in ((-56.0, -40.0), (-30.0, -40.0), (20.0, -40.0), (48.0, -40.0), (-56.0, -15.4), (-30.0, -17.0), (30.0, -15.4), (56.0, -15.4),
                 (-56.0, 9.0), (-28.0, 11.0), (12.0, 8.0), (54.0, 8.0), (68.5, -30.0), (68.5, -6.0), (-70.0, -16.0), (-70.0, 16.0)):
        for a in range(3):
            dr.face([(x - 0.55, y - 0.3 + a * 0.22, Z2), (x + 0.55, y - 0.3 + a * 0.22, Z2), (x + 0.55, y - 0.18 + a * 0.22, Z2), (x - 0.55, y - 0.18 + a * 0.22, Z2)], DARK, hint=UP)
    for x, y in ((-44.0, -41.5), (36.0, -13.0), (-12.0, 10.5), (60.0, 5.5), (-68.0, 2.0)):
        dr.face([(px, py, Z2) for px, py in circle(10, 0.45, x, y)], STEEL_DK, hint=UP)
    d = dr.build("DECO_ParkFerry_drains", parent=root)
    return o, d

def build_bay_parts(root):
    mb = MB()
    for i, (x, y, ix, iy, z) in enumerate(BAYS):
        rx, ry = right_of(ix, iy)
        ang = math.atan2(ry, rx)
        sx, sy = x + ix * (BAY_D / 2 - 0.5), y + iy * (BAY_D / 2 - 0.5)
        obox(mb, sx, sy, ang, 0.9, 0.12, z, z + 0.12, YELLOW if z > 0.1 else CURB, skip=("-z",))
        px, py = x + ix * 2.85 + rx * 1.35, y + iy * 2.85 + ry * 1.35
        tri = circle(3, 0.07, px, py, ang)
        prism(mb, tri, z, z + 1.9, STEEL_DK)
        obox(mb, px, py, ang, 0.2, 0.2, z + 2.2, z + 2.25, DARK, skip=("-z",))
        lamp = MB()
        obox(lamp, 0, 0, ang, 0.16, 0.16, 0.0, 0.3, WHITE, skip=("+z",))
        lamp.build("DECO_ParkFerryBayLamp_%03d" % (i + 1), loc=(px, py, z + 1.9), parent=root)
    return mb.build("DECO_ParkFerry_bayparts", parent=root)

def build_walls(root):
    mb = MB()
    cnt = 0
    def run(a, b):
        nonlocal cnt
        ln = math.hypot(b[0] - a[0], b[1] - a[1])
        m = max(1, int(round(ln / 8.0)))
        nx, ny = lnorm(a, b)         # into the lot
        for s in range(m):
            t0, t1 = s / m, (s + 1) / m
            p0 = (a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0)
            p1 = (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)
            q0, q1 = (p0[0] - nx * WALL_T, p0[1] - ny * WALL_T), (p1[0] - nx * WALL_T, p1[1] - ny * WALL_T)
            hin, hout = (nx, ny, 0), (-nx, -ny, 0)
            mb.face([(p0[0], p0[1], 0), (p1[0], p1[1], 0), (p1[0], p1[1], 1.1), (p0[0], p0[1], 1.1)], (CONC, PAVE_A)[cnt % 2], hint=hin)
            mb.face([(p0[0], p0[1], 1.1), (p1[0], p1[1], 1.1), (p1[0], p1[1], WALL_H), (p0[0], p0[1], WALL_H)], (PANEL_A, PANEL_B)[cnt % 2], hint=hin)
            mb.face([(q0[0], q0[1], -0.3), (q1[0], q1[1], -0.3), (q1[0], q1[1], WALL_H), (q0[0], q0[1], WALL_H)], PANEL_A, hint=hout)
            # a pitched coping
            mx0, my0 = p0[0] - nx * WALL_T / 2, p0[1] - ny * WALL_T / 2
            mx1, my1 = p1[0] - nx * WALL_T / 2, p1[1] - ny * WALL_T / 2
            mb.face([(p0[0], p0[1], WALL_H), (p1[0], p1[1], WALL_H), (mx1, my1, WALL_H + 0.18), (mx0, my0, WALL_H + 0.18)], STEEL_DK, hint=UP)
            mb.face([(q0[0], q0[1], WALL_H), (q1[0], q1[1], WALL_H), (mx1, my1, WALL_H + 0.18), (mx0, my0, WALL_H + 0.18)], STEEL_DK, hint=UP)
            if s > 0:
                ang = math.atan2(b[1] - a[1], b[0] - a[0])
                obox(mb, p0[0] + nx * 0.06, p0[1] + ny * 0.06, ang, 0.14, 0.06, 0.0, WALL_H + 0.05, STEEL_DK, skip=("-z",))
            cnt += 1
        for p, d in ((a, -1), (b, 1)):
            q = (p[0] - nx * WALL_T, p[1] - ny * WALL_T)
            dx, dy = (b[0] - a[0]) / ln * d, (b[1] - a[1]) / ln * d
            mb.face([(p[0], p[1], 0), (q[0], q[1], 0), (q[0], q[1], WALL_H), (p[0], p[1], WALL_H)], CONC_D, hint=(dx, dy, 0))
    run((-XW, YS), (-4.6, YS))
    run((4.6, YS), (XW + 0.2, YS))
    run((-XW, YN), (-XW, YS))
    # corner piers
    for x, y in ((-XW - 0.35, YS - 0.35), (-XW - 0.35, YN - 0.5), (XW + 0.2, YS - 0.35)):
        box(mb, x - 0.55, x + 0.55, y - 0.55, y + 0.55, -0.3, WALL_H + 0.5, CONC, top=STEEL_DK, skip=("-z",))
    return mb.build("SOLID_ParkFerry_walls", parent=root)

def build_edges(root):
    kerb, rail, piles = MB(), MB(), MB()
    prof = [(0.0, 0.0), (0.0, 0.3), (0.15, KERB_H), (KERB_W, KERB_H)]
    cols = [CURB, YELLOW, PAVE_B]
    runs = [((-XW, YN - KERB_W), (-4.95, YN - KERB_W)), ((4.95, YN - KERB_W), (XW, YN - KERB_W)), ((XW - KERB_W, YN - KERB_W), (XW - KERB_W, YS))]
    for a, b in runs:
        extrude(kerb, a, b, prof, cols, caps=True)
    # the rail on the kerb: posts every 4 m, two rails
    def posts(a, b, off):
        nx, ny = lnorm(a, b)
        ln = math.hypot(b[0] - a[0], b[1] - a[1])
        n = int(ln // 4.0)
        dx, dy = (b[0] - a[0]) / ln, (b[1] - a[1]) / ln
        for i in range(n + 1):
            t = min(ln - 0.15, 0.15 + i * (ln - 0.3) / n)
            px, py = a[0] + dx * t + nx * off, a[1] + dy * t + ny * off
            prism(rail, circle(3, 0.06, px, py, i), KERB_H, KERB_H + 1.05, STEEL_LT)
        for z, t_ in ((KERB_H + 1.05, 0.07), (KERB_H + 0.55, 0.05)):
            rod(rail, (a[0] + nx * off + dx * 0.1, a[1] + ny * off + dy * 0.1, z), (b[0] + nx * off - dx * 0.1, b[1] + ny * off - dy * 0.1, z), t_, STEEL_LT)
    for a, b in runs[:2] + [((XW - KERB_W, YN - KERB_W - 0.7), (XW - KERB_W, YS))]:
        posts(a, b, 0.4)
    # fender piles on the sea faces, tyres on every other one
    k = 0
    def pile(x, y, nx, ny):
        nonlocal k
        cx, cy = x + nx * 0.18, y + ny * 0.18
        if nx: box(piles, cx - 0.16, cx + 0.16, cy - 0.16, cy + 0.16, -4.0, 0.25, TIMBER, top="6E4A2A", skip=("-z", "-x" if nx > 0 else "+x"))
        else: box(piles, cx - 0.16, cx + 0.16, cy - 0.16, cy + 0.16, -4.0, 0.25, TIMBER, top="6E4A2A", skip=("-z", "-y" if ny > 0 else "+y"))
        if k % 2 == 0:
            tx, ty = x + nx * 0.5, y + ny * 0.5
            ring = [(0.5 * math.cos(2 * math.pi * i / 8), 0.5 * math.sin(2 * math.pi * i / 8)) for i in range(8)]
            def P(u, w, d):
                return (tx + (-ny) * u + nx * d, ty + nx * u + ny * d, -0.75 + w)
            for i in range(8):
                j = (i + 1) % 8
                piles.face([P(ring[i][0], ring[i][1], -0.14), P(ring[j][0], ring[j][1], -0.14), P(ring[j][0], ring[j][1], 0.14), P(ring[i][0], ring[i][1], 0.14)], DARK, away=(tx, ty, -0.75))
            piles.face([P(u, w, 0.14) for u, w in ring], IRON, hint=(nx, ny, 0))
        k += 1
    x = -74.0
    while x <= 76.0:
        if abs(x) > 9.0: pile(x, YN, 0, 1)
        x += 7.5
    y = -42.0
    while y <= 20.0:
        pile(XW, y, 1, 0)
        y += 7.75
    return kerb.build("SOLID_ParkFerry_kerb", parent=root), rail.build("DECO_ParkFerry_rail", parent=root), piles.build("DECO_ParkFerry_fenders", parent=root)

def build_bollards(root):
    mb = MB()
    for x, y in BOLLARDS:
        cylinder(mb, x, y, 0.42, 0.0, 0.1, 8, IRON, top=IRON)
        cone(mb, x, y, 0.24, 0.2, 0.1, 0.55, 8, IRON)
        cone(mb, x, y, 0.2, 0.38, 0.55, 0.62, 8, IRON)
        cylinder(mb, x, y, 0.38, 0.62, 0.78, 8, IRON, top=YELLOW)
    for x, y in DRUMS:
        cylinder(mb, x, y, 0.95, 0.0, 0.08, 10, TIMBER, top=TIMBER)
        cylinder(mb, x, y, 0.6, 0.08, 1.12, 10, "2F4468")
        cylinder(mb, x, y, 0.95, 1.12, 1.2, 10, TIMBER, top="6E4A2A", bottom=TIMBER)
    return mb.build("SOLID_ParkFerry_bollards", parent=root)

def container(mb, x0, x1, y0, y1, z0, col, ends):
    box(mb, x0, x1, y0, y1, z0, z0 + C_H, col, skip=("-z",))
    if not ends: return
    # door bars and corner posts on the short ends, 3 cm proud
    if x1 - x0 > y1 - y0:
        for fx, s in ((x0 - 0.03, -1), (x1 + 0.03, 1)):
            for y in (y0 + 0.5, (y0 + y1) / 2 - 0.05, y1 - 0.6):
                mb.face([(fx, y, z0 + 0.15), (fx, y + 0.1, z0 + 0.15), (fx, y + 0.1, z0 + C_H - 0.15), (fx, y, z0 + C_H - 0.15)], STEEL_LT, hint=(s, 0, 0))
    else:
        for fy, s in ((y0 - 0.03, -1), (y1 + 0.03, 1)):
            for x in (x0 + 0.5, (x0 + x1) / 2 - 0.05, x1 - 0.6):
                mb.face([(x, fy, z0 + 0.15), (x + 0.1, fy, z0 + 0.15), (x + 0.1, fy, z0 + C_H - 0.15), (x, fy, z0 + C_H - 0.15)], STEEL_LT, hint=(0, s, 0))

def build_containers(root):
    mb = MB()
    for c in CONTAINERS:
        x0, x1, y0, y1 = container_rect(c)
        for lvl in range(c[5]):
            # an upper one sits a little in and aside: no faces shared with the one under it
            ins = 0.05 * lvl
            sh = 0.08 * lvl * (1 if c[4] % 2 else -1)
            ax, ay = (sh, 0.0) if c[2] == "x" else (0.0, sh)
            container(mb, x0 + ins + ax, x1 - ins + ax, y0 + ins + ay, y1 - ins + ay, lvl * C_H, BOX_COLS[(c[4] + lvl * 3) % len(BOX_COLS)], True)
    return mb.build("SOLID_ParkFerryContainers", parent=root)

def lamp_head(mb, glow, x, y, h, dirs, reach=1.8):
    for dx, dy in dirs:
        beam(mb, (x + dx * 0.1, y + dy * 0.1, h - 0.6), (x + dx * reach, y + dy * reach, h), 0.1, STEEL_DK, caps=False)
        cx, cy = x + dx * (reach + 0.3), y + dy * (reach + 0.3)
        hx, hy = (0.42, 0.22) if dx else (0.22, 0.42)
        box(mb, cx - hx, cx + hx, cy - hy, cy + hy, h - 0.04, h + 0.1, STEEL_DK, skip=("-z",))
        glow.face([(cx - hx + 0.06, cy - hy + 0.05, h - 0.05), (cx + hx - 0.06, cy - hy + 0.05, h - 0.05), (cx + hx - 0.06, cy + hy - 0.05, h - 0.05), (cx - hx + 0.06, cy + hy - 0.05, h - 0.05)], WARM, hint=DOWN)

def build_masts(root):
    inner, isles, outer, glow = MB(), MB(), MB(), MB()
    k = 1
    for x, y in MAST_ISLES:
        extrude(isles, (x - 1.1, y - 2.2), (x - 1.1, y + 2.2), [(0.0, 0.0), (-0.25, 0.16), (-1.95, 0.16), (-2.2, 0.0)], [CURB, PAVE_B, CURB], caps=True)
    for x, y in MASTS:
        z0 = 0.16 if (x, y) in MAST_ISLES else 0.0
        cylinder(inner, x, y, 0.3, z0, z0 + 0.5, 6, YELLOW, top=DARK)
        cone(inner, x, y, 0.2, 0.13, z0 + 0.5, 9.0, 6, STEEL_DK, top=STEEL_DK)
        lamp_head(inner, glow, x, y, 9.0, ((1, 0), (-1, 0)))
        mk("MK_LAMP_%d" % k, (x, y, 8.2), parent=root)
        k += 1
    # the promenade's lamps: a short post with a lantern over the kerb side
    for x, y in PROM_LAMPS:
        cylinder(inner, x, y, 0.16, 0.0, 0.7, 6, IRON, top=IRON)
        cone(inner, x, y, 0.09, 0.07, 0.7, 4.6, 6, IRON)
        d = (0, -1) if y > 20 else (-1, 0)
        lamp_head(inner, glow, x, y, 4.9, (d,), reach=0.9)
        mk("MK_LAMP_%d" % k, (x + d[0] * 1.2, y + d[1] * 1.2, 4.3), parent=root)
        k += 1
    # outside the walls, arm reaching in
    def out_mast(x, y, dx, dy):
        nonlocal k
        cone(outer, x, y, 0.2, 0.13, -0.25, 9.0, 6, STEEL_DK, top=STEEL_DK)
        lamp_head(outer, glow, x, y, 9.0, ((dx, dy),))
        mk("MK_LAMP_%d" % k, (x + dx * 2.1, y + dy * 2.1, 8.3), parent=root)
        k += 1
    for x in (-58.0, -32.0, 34.0, 60.0):
        out_mast(x, YS - 1.3, 0, 1)
    for y in (-34.0, -10.0, 12.0):
        out_mast(-XW - 1.3, y, 1, 0)
    return (inner.build("SOLID_ParkFerry_masts", parent=root), isles.build("SOLID_ParkFerry_isles", parent=root),
            outer.build("DECO_ParkFerry_outmasts", parent=root), glow.build("DECO_ParkFerry_glow_masts", parent=root))

def falloff_uv(obj, fn):
    # additive light sheets (Football Beam's falloff map): u across the sheet, v = 1 at the lamp, 0 where it has faded
    me = obj.data
    uv = me.uv_layers.active.data
    for poly in me.polygons:
        for li in poly.loop_indices:
            uv[li].uv = fn(me.vertices[me.loops[li].vertex_index].co)

def build_cones(root):
    # the haze under the tall lamps: two crossed sheets a lamp, drawn additive in Unity
    mb = MB()
    cones = [(x, y, 0.2 if (x, y) in MAST_ISLES else 0.04, 8.9, 1.3, 7.5) for x, y in MASTS]
    cones += [(x - (1 if x > 0 else -1) * 1.9, y, DECK_Z + 0.04, DECK_Z + 6.2, 0.5, 5.0) for x, y in DECK_POSTS]
    for cx, cy, z0, z1, w1, w0 in cones:
        mb.face([(cx - w1, cy + 0.07, z1), (cx + w1, cy + 0.07, z1), (cx + w0, cy + 0.07, z0), (cx - w0, cy + 0.07, z0)], WARM2, hint=(0, -1, 0))
        mb.face([(cx + 0.07, cy - w1, z1), (cx + 0.07, cy + w1, z1), (cx + 0.07, cy + w0, z0), (cx + 0.07, cy - w0, z0)], WARM2, hint=(1, 0, 0))
    obj = mb.build("DECO_ParkFerry_beam_cones", parent=root)
    def fn(co):
        cx, cy, z0, z1, w1, w0 = min(cones, key=lambda c: (c[0] - co.x) ** 2 + (c[1] - co.y) ** 2 + (0 if c[2] - 0.5 < co.z < c[3] + 0.5 else 1e6))
        return (0.0 if (co.x - cx - 0.07) + (co.y - cy - 0.07) < 0 else 1.0, (co.z - z0) / (z1 - z0))
    falloff_uv(obj, fn)
    return obj

def build_booths(root):
    solid, roof, glow = MB(), MB(), MB()
    for x in BOOTHS:
        extrude(solid, (x + 1.0, BOOTH_Y0), (x + 1.0, BOOTH_Y1), [(0.0, 0.0), (0.2, 0.15), (1.8, 0.15), (2.0, 0.0)], [YELLOW, PAVE_B, YELLOW], caps=True)
        box(solid, x - 0.7, x + 0.7, 11.6, 14.4, 0.15, 1.05, "E6E6EA", skip=("-z", "+z"))
        box(solid, x - 0.7, x + 0.7, 11.6, 14.4, 1.05, 2.1, GLASS, skip=("-z", "+z"))
        box(solid, x - 0.82, x + 0.82, 11.48, 14.52, 2.1, 2.4, BLUE, top=STEEL_DK, skip=())
        for sx in (-0.72, 0.72):
            s = 1 if sx > 0 else -1
            glow.face([(x + sx, 11.9, 1.2), (x + sx, 14.1, 1.2), (x + sx, 14.1, 1.95), (x + sx, 11.9, 1.95)], WARM2, hint=(s, 0, 0))
        for y in (10.9, 15.1):
            cylinder(solid, x, y, 0.12, 0.15, 4.4, 6, STEEL_LT)
            cylinder(solid, x, y, 0.2, 0.15, 0.9, 6, YELLOW, top=DARK)
    # one roof over the three, clear of the cars
    x0, x1, y0, y1 = BOOTHS[0] - 5.0, BOOTHS[-1] + 5.0, 9.6, 16.4
    box(roof, x0, x1, y0, y1, 4.4, 4.55, STEEL_LT, top="8E949B")
    box(roof, x0 - 0.12, x1 + 0.12, y0 - 0.12, y1 + 0.12, 4.55, 4.95, BLUE, top="8E949B", skip=("-z",))
    for i, x in enumerate((BOOTHS[0] + 6.0, BOOTHS[1] + 6.0, BOOTHS[0] - 6.0 + 12.0 - 12.0)):
        pass
    # lane signals under the roof's edge: a green arrow down over each lane between the booths
    for x in (BOOTHS[0] - 4.0, (BOOTHS[0] + BOOTHS[1]) / 2, (BOOTHS[1] + BOOTHS[2]) / 2, BOOTHS[2] + 4.0):
        fy = y0 - 0.16
        box(roof, x - 0.7, x + 0.7, y0 - 0.14, y0 - 0.02, 3.55, 4.5, DARK, skip=("+y",))
        glow.face([(x - 0.12, fy, 4.25), (x + 0.12, fy, 4.25), (x + 0.12, fy, 3.95), (x + 0.4, fy, 3.95), (x, fy, 3.65), (x - 0.4, fy, 3.95), (x - 0.12, fy, 3.95)], GREEN_L, hint=(0, -1, 0))
        for yy in (11.0, 13.0, 15.0):
            glow.face([(x - 1.6, yy - 0.3, 4.38), (x + 1.6, yy - 0.3, 4.38), (x + 1.6, yy + 0.3, 4.38), (x - 1.6, yy + 0.3, 4.38)], COLD, hint=DOWN)
    mk("MK_DECKLAMP_20", (BOOTHS[0] + 6.0, 13.0, 3.9), parent=root)
    mk("MK_DECKLAMP_21", (BOOTHS[1] + 6.0, 13.0, 3.9), parent=root)
    return solid.build("SOLID_ParkFerryBooths", parent=root), roof.build("DECO_ParkFerryBoothRoof", parent=root), glow.build("DECO_ParkFerry_glow_booths", parent=root)

def build_lane_studs(root):
    glow = MB()
    def stud(x, y, z):
        box(glow, x - 0.1, x + 0.1, y - 0.1, y + 0.1, z, z + 0.07, ORANGE, skip=("-z",))
    y = -44.0
    while y <= 20.0:
        for x in (-LANE_HALF - 0.35, LANE_HALF + 0.35):
            stud(x, y, 0.0)
        y += 8.0
    y = 44.0
    while y <= 104.0:
        for x in (-LANE_HALF - 0.35, LANE_HALF + 0.35):
            stud(x, y, DECK_Z)
        y += 7.5
    return glow.build("DECO_ParkFerry_glow_studs", parent=root)

# ---------------------------------------------------------------- shed (lane's south door), terminal, sheds

def build_shed(root):
    mb, tun, warn = MB(), MB(), MB()
    FY = YS - WALL_T - 0.2          # front, behind the wall's back
    x0, x1, y0 = -11.0, 11.0, SHED_END - 2.0
    DW, DH = 3.9, 5.2               # door half width, height
    for a, b in ((x0, -DW), (DW, x1)):
        mb.face([(a, FY, -0.25), (b, FY, -0.25), (b, FY, 7.0), (a, FY, 7.0)], PANEL_B, hint=(0, 1, 0))
    mb.face([(-DW, FY, DH), (DW, FY, DH), (DW, FY, 7.0), (-DW, FY, 7.0)], PANEL_B, hint=(0, 1, 0))
    mb.face([(x0, FY, 7.0), (x1, FY, 7.0), (0.0, FY, 9.4)], PANEL_A, hint=(0, 1, 0))
    for x, s in ((x0, -1), (x1, 1)):
        mb.face([(x, y0, -0.25), (x, FY, -0.25), (x, FY, 7.0), (x, y0, 7.0)], PANEL_A, hint=(s, 0, 0))
    mb.face([(x0, y0, -0.25), (x1, y0, -0.25), (x1, y0, 7.0), (x0, y0, 7.0)], PANEL_A, hint=(0, -1, 0))
    mb.face([(x0, y0, 7.0), (x1, y0, 7.0), (0.0, y0, 9.4)], PANEL_A, hint=(0, -1, 0))
    for xa, xb in ((x0 - 0.4, 0.0), (0.0, x1 + 0.4)):
        za, zb = (6.9, 9.4) if xa < 0 else (9.4, 6.9)
        mb.face([(xa, FY + 0.5, za), (xb, FY + 0.5, zb), (xb, y0 - 0.3, zb), (xa, y0 - 0.3, za)], "55555B", hint=UP)
    # the portal: a frame through the wall's gap with hazard stripes
    for s in (1, -1):
        a, b = sorted((s * DW, s * (DW + 0.7)))
        box(mb, a, b, FY, YS + 0.25, 0.0, DH + 0.7, YELLOW, skip=("-z", "-y"))
        fy = YS + 0.27
        for k in range(4):
            z = 0.3 + k * 1.3
            mb.face([(a, fy, z), (b, fy, z + 0.5), (b, fy, z + 1.0), (a, fy, z + 0.5)], DARK, hint=(0, 1, 0))
    box(mb, -DW, DW, FY, YS + 0.25, DH, DH + 0.7, YELLOW, skip=("-y", "+x", "-x"))
    # inside: dark, a floor to drive on
    tun.face([(-DW, -49.0, 0.0), (DW, -49.0, 0.0), (DW, SHED_END, 0.0), (-DW, SHED_END, 0.0)], C_LANE, hint=UP)
    for x, s in ((-DW, 1), (DW, -1)):
        tun.face([(x, FY, 0.0), (x, SHED_END, 0.0), (x, SHED_END, DH), (x, FY, DH)], DARK, hint=(s, 0, 0))
    tun.face([(-DW, FY, DH), (DW, FY, DH), (DW, SHED_END, DH), (-DW, SHED_END, DH)], DARK, hint=DOWN)
    tun.face([(-DW, SHED_END, 0.0), (DW, SHED_END, 0.0), (DW, SHED_END, DH), (-DW, SHED_END, DH)], DARK, hint=(0, 1, 0))
    # beacons over the door
    for x in (-2.4, 2.4):
        box(mb, x - 0.05, x + 0.05, YS + 0.25, YS + 0.45, DH + 0.2, DH + 0.3, DARK, skip=("-y",))
        box(warn, x - 0.2, x + 0.2, YS + 0.45, YS + 0.85, DH + 0.05, DH + 0.45, RED_L)
    mk("MK_WARN_1", (0.0, YS + 2.0, DH), parent=root)
    return mb.build("DECO_ParkFerryShed", parent=root), tun.build("DECO_ParkFerry_shedinside", parent=root), warn

def build_terminal(root):
    mb, glow = MB(), MB()
    x0, x1, y0, y1 = -72.0, -24.0, -66.0, -51.0
    box(mb, x0, x1, y0, y1, -0.25, 4.2, CONC, skip=("-z", "+z"))
    box(mb, x0, x1, y0, y1, 4.2, 8.4, GLASS, skip=("-z", "+z"))
    # roof slab with an overhang and a raised light box
    box(mb, x0 - 1.2, x1 + 1.2, y0 - 0.6, y1 + 0.9, 8.4, 9.0, STEEL_LT, top="8E949B")
    box(mb, x0 + 6.0, x1 - 6.0, y0 + 3.0, y1 - 3.0, 9.0, 10.2, PANEL_B, top="55555B", skip=("-z",))
    # the glazed upper floor: mullions proud of the glass, lit panes between
    n = 12
    w = (x1 - x0) / n
    fy = y1 + 0.03
    for i in range(n + 1):
        x = x0 + i * w
        box(mb, x - 0.12, x + 0.12, y1, y1 + 0.14, 4.2, 8.4, STEEL_LT, skip=("-y", "-z", "+z"))
    for i in range(n):
        if i in (3, 8): continue
        a, b = x0 + i * w + 0.2, x0 + (i + 1) * w - 0.2
        glow.face([(a, fy, 4.6), (b, fy, 4.6), (b, fy, 8.0), (a, fy, 8.0)], (WARM, WARM2)[i % 2], hint=(0, 1, 0))
    for y in (y0 + 3.0, y0 + 9.0):
        glow.face([(x1 + 0.03, y, 4.6), (x1 + 0.03, y + 3.5, 4.6), (x1 + 0.03, y + 3.5, 8.0), (x1 + 0.03, y, 8.0)], WARM, hint=(1, 0, 0))
    # the control tower at its east end, a glazed cab leaning out
    tx0, tx1, ty0, ty1 = -22.0, -15.0, -62.0, -55.0
    box(mb, tx0, tx1, ty0, ty1, -0.25, 15.0, CONC, skip=("-z", "+z"))
    cab = [(tx0 - 0.9, ty0 - 0.9), (tx1 + 0.9, ty0 - 0.9), (tx1 + 0.9, ty1 + 0.9), (tx0 - 0.9, ty1 + 0.9)]
    low = [(tx0, ty0), (tx1, ty0), (tx1, ty1), (tx0, ty1)]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([(low[i][0], low[i][1], 15.0), (low[j][0], low[j][1], 15.0), (cab[j][0], cab[j][1], 15.8), (cab[i][0], cab[i][1], 15.8)], STEEL_DK, away=(-18.5, -58.5, 15.4))
        glow.face([(cab[i][0], cab[i][1], 15.8), (cab[j][0], cab[j][1], 15.8), (cab[j][0], cab[j][1], 18.0), (cab[i][0], cab[i][1], 18.0)], COLD, away=(-18.5, -58.5, 17.0))
    box(mb, tx0 - 1.3, tx1 + 1.3, ty0 - 1.3, ty1 + 1.3, 18.0, 18.5, STEEL_LT, top="55555B")
    cylinder(mb, -18.5, -58.5, 0.12, 18.5, 23.5, 6, STEEL_DK)
    box(glow, -18.7, -18.3, -58.7, -58.3, 23.5, 23.9, RED_L)
    # the roof sign: a board with a ship's outline and waves, lit
    bx0, bx1, by = -58.0, -38.0, y1 - 2.6
    for x in (bx0 + 1.0, bx1 - 1.0):
        box(mb, x - 0.15, x + 0.15, by + 0.1, by + 0.4, 10.2, 14.6, STEEL_DK, skip=("-z", "+z"))
    box(mb, bx0, bx1, by, by + 0.12, 10.6, 14.8, "172438", top=STEEL_DK, skip=())
    f = by + 0.15
    cx = (bx0 + bx1) / 2
    hull = [(cx - 6.5, 12.3), (cx + 6.5, 12.3), (cx + 5.2, 11.4), (cx - 5.4, 11.4)]
    glow.face([(x, f, z) for x, z in hull], WARM2, hint=(0, 1, 0))
    glow.face([(cx - 4.4, f, 12.45), (cx + 2.2, f, 12.45), (cx + 2.2, f, 13.25), (cx - 4.4, f, 13.25)], WARM2, hint=(0, 1, 0))
    glow.face([(cx - 2.6, f, 13.4), (cx + 0.6, f, 13.4), (cx + 0.6, f, 13.95), (cx - 2.6, f, 13.95)], WARM2, hint=(0, 1, 0))
    glow.face([(cx - 0.9, f, 14.05), (cx - 0.1, f, 14.05), (cx - 0.3, f, 14.6), (cx - 0.9, f, 14.6)], "FF591A", hint=(0, 1, 0))
    for k in range(6):
        wx = cx - 6.6 + k * 2.3
        glow.face([(wx, f, 10.9), (wx + 1.0, f, 11.15), (wx + 2.0, f, 10.9), (wx + 2.0, f, 11.05), (wx + 1.0, f, 11.3), (wx, f, 11.05)], "22E6FF", hint=(0, 1, 0))
    mk("MK_SHOP_1", (-60.0, y1 + 3.0, 6.5), parent=root)
    mk("MK_SHOP_2", (-36.0, y1 + 3.0, 6.5), parent=root)
    # two goods sheds east of the tractor's, pitched roofs, roller doors, a lamp over each
    for sx0, sx1 in ((16.0, 44.0), (48.0, 78.0)):
        sy0, sy1, e, r = -74.0, -51.0, 6.0, 9.0
        m = (sx0 + sx1) / 2
        for y, s in ((sy0, -1), (sy1, 1)):
            mb.face([(sx0, y, -0.25), (sx1, y, -0.25), (sx1, y, e), (m, y, r), (sx0, y, e)], PANEL_A if s < 0 else PANEL_B, hint=(0, s, 0))
        for x, s in ((sx0, -1), (sx1, 1)):
            mb.face([(x, sy0, -0.25), (x, sy1, -0.25), (x, sy1, e), (x, sy0, e)], PANEL_A, hint=(s, 0, 0))
        mb.face([(sx0 - 0.3, sy0 - 0.3, e - 0.1), (m, sy0 - 0.3, r + 0.02), (m, sy1 + 0.5, r + 0.02), (sx0 - 0.3, sy1 + 0.5, e - 0.1)], "55555B", hint=UP)
        mb.face([(m, sy0 - 0.3, r + 0.02), (sx1 + 0.3, sy0 - 0.3, e - 0.1), (sx1 + 0.3, sy1 + 0.5, e - 0.1), (m, sy1 + 0.5, r + 0.02)], "4A4A52", hint=UP)
        for dx in (-7.0, 7.0):
            fy2 = sy1 + 0.04
            mb.face([(m + dx - 2.6, fy2, 3.1), (m + dx + 2.6, fy2, 3.1), (m + dx + 2.6, fy2, 5.6), (m + dx - 2.6, fy2, 5.6)], (RED, BLUE)[dx > 0], hint=(0, 1, 0))
            glow.face([(m + dx - 0.5, sy1 + 0.06, 6.0), (m + dx + 0.5, sy1 + 0.06, 6.0), (m + dx + 0.5, sy1 + 0.06, 6.3), (m + dx - 0.5, sy1 + 0.06, 6.3)], WARM, hint=(0, 1, 0))
    return mb.build("DECO_ParkFerryTerminal", parent=root), glow.build("DECO_ParkFerry_glow_terminal", parent=root)

# ---------------------------------------------------------------- linkspan

def build_ramp(root):
    road, sides, deco, paint, warn, go = MB(), MB(), MB(), MB(), MB(), MB()
    y0, y1, H = RAMP_Y0, RAMP_Y1, RAMP_HALF
    # steel plates up the slope, alternating
    n = 4
    for i in range(n):
        a, b = y0 + (y1 - y0) * i / n, y0 + (y1 - y0) * (i + 1) / n
        road.face([(-H, a, ramp_z(a)), (H, a, ramp_z(a)), (H, b, ramp_z(b)), (-H, b, ramp_z(b))], (STEEL_DK, "62666C")[i % 2], hint=UP)
    r = road.build("ROAD_ParkFerry_ramp", parent=root)
    # side girders: box chords, posts and diagonals, 1.25 m over the plates
    for s in (1, -1):
        x = s * (H + 0.2)
        def P(y, up):
            return (x, y, ramp_z(y) + up)
        beam(sides, P(y0 + 0.05, 0.1), P(y1 - 0.12, 0.1), 0.4, YELLOW)
        beam(sides, P(y0, 1.25), P(y1, 1.25), 0.24, YELLOW)
        m = 5
        for i in range(m + 1):
            y = y0 + 0.1 + (y1 - y0 - 0.2) * i / m
            beam(sides, P(y, 0.3), P(y, 1.13), 0.18, YELLOW, caps=False)
            if i < m:
                yn = y0 + 0.1 + (y1 - y0 - 0.2) * (i + 1) / m
                a, b = (P(y + 0.12, 0.34), P(yn - 0.12, 1.1)) if i % 2 == 0 else (P(y + 0.12, 1.1), P(yn - 0.12, 0.34))
                beam(sides, a, b, 0.12, STEEL_DK, caps=False)
    sd = sides.build("SOLID_ParkFerry_rampsides", parent=root)
    # underside, pontoon and the lifting gantry at the ferry end
    for i in range(n):
        a, b = y0 + (y1 - y0) * i / n, y0 + (y1 - y0) * (i + 1) / n
        deco.face([(-H, a, ramp_z(a) - 0.45), (H, a, ramp_z(a) - 0.45), (H, b, ramp_z(b) - 0.45), (-H, b, ramp_z(b) - 0.45)], IRON, hint=DOWN)
    for s in (1, -1):
        deco.face([(s * H, y0, -0.45), (s * H, y1, DECK_Z - 0.45), (s * H, y1, DECK_Z - 0.1), (s * H, y0, -0.1)], IRON, hint=(s, 0, 0))
    box(deco, -6.4, 6.4, 30.5, 35.0, -2.9, -1.3, "2F4468", top=STEEL_DK)
    for s in (1, -1):
        cylinder(deco, s * 3.4, 32.8, 0.3, -1.3, ramp_z(32.8) - 0.45, 8, STEEL_LT)
    GY, GZ = 37.0, 9.2
    for s in (1, -1):
        x = s * 6.3
        box(deco, x - 0.35, x + 0.35, GY - 0.35, GY + 0.35, -4.0, GZ, YELLOW, top=DARK, skip=("-z",))
        box(deco, x - 0.6, x + 0.6, GY - 0.6, GY + 0.6, -4.2, -1.6, CONC_D, top=CONC, skip=("-z",))
        rod(deco, (s * 5.9, GY, GZ - 0.8), (s * (H + 0.2), GY, ramp_z(GY) + 1.3), 0.07, DARK)
        k = 0
        for z in (2.2, 4.2, 6.2):
            f = x - s * 0.37
            deco.face([(f, GY - 0.35, z), (f, GY + 0.35, z + 0.5), (f, GY + 0.35, z + 1.0), (f, GY - 0.35, z + 0.5)], DARK, hint=(-s, 0, 0))
    box(deco, -5.95, 5.95, GY - 0.3, GY + 0.3, GZ - 1.0, GZ - 0.2, YELLOW, skip=("+x", "-x"))
    box(deco, -1.9, 1.9, GY - 0.42, GY - 0.3, GZ - 2.3, GZ - 1.05, DARK, skip=("+y",))
    box(deco, -1.9, 1.9, GY + 0.3, GY + 0.42, GZ - 2.3, GZ - 1.05, DARK, skip=("-y",))
    # the signal: red over the lane while a tractor runs, green otherwise; both faces
    for fy, s in ((GY - 0.45, -1), (GY + 0.45, 1)):
        for x in (-1.1, 1.1):
            warn.face([(px, fy, pz) for px, pz in circle(8, 0.42, x, GZ - 1.68)], RED_L, hint=(0, s, 0))
        go.face([(-0.3, fy, GZ - 1.3), (0.3, fy, GZ - 1.3), (0.3, fy, GZ - 1.75), (0.62, fy, GZ - 1.75), (0.0, fy, GZ - 2.2), (-0.62, fy, GZ - 1.75), (-0.3, fy, GZ - 1.75)], GREEN_L, hint=(0, s, 0))
    mk("MK_WARN_2", (0.0, GY - 2.5, GZ - 2.2), parent=root)
    mk("MK_WARN_3", (0.0, GY + 2.5, GZ - 2.2), parent=root)
    mk("MK_GO_1", (0.0, GY - 2.5, GZ - 2.4), parent=root)
    # yellow edges up the plates
    for s in (1, -1):
        a, b = sorted((s * (H - 0.5), s * (H - 0.3)))
        paint.face([(a, y0, LINE_Z), (b, y0, LINE_Z), (b, y1, DECK_Z + LINE_Z), (a, y1, DECK_Z + LINE_Z)], YELLOW, hint=UP)
    for k in range(3):
        y = y0 + 3.0 + k * 4.5
        for s in (1, -1):
            paint.face([(0.0, y, ramp_z(y) + LINE_Z), (s * 2.2, y - 2.2, ramp_z(y - 2.2) + LINE_Z), (s * 2.2, y - 1.4, ramp_z(y - 1.4) + LINE_Z), (0.0, y + 0.8, ramp_z(y + 0.8) + LINE_Z)], YELLOW, hint=UP)
    return (r, sd, deco.build("DECO_ParkFerry_rampframe", parent=root), paint.build("DECO_ParkFerry_ramppaint", parent=root), warn,
            go.build("DECO_ParkFerry_glow_go", parent=root))

# ---------------------------------------------------------------- ferry

HULL_ST = [(DECK_Y0, HULL_HALF), (125.0, HULL_HALF), (134.0, 17.0), (142.0, 15.3), (150.0, 12.4), (157.0, 8.6), (163.0, 4.4), (168.0, 0.25)]
HULL_LV = [(-3.8, 0.9, HULL_RED), (-1.5, 0.965, HULL_NAVY), (0.9, 1.0, HULL_WHITE), (BULWARK_Z, 1.0, None)]
T0 = [(DECK_HALF, DECK_Y1), (DECK_HALF, 125.0), (16.2, 134.0), (14.5, 142.0), (11.6, 150.0)]   # tier 0's east side, mirrored west
T0_Z, DOOR_H = 7.0, 4.6        # hold door: RAMP_HALF wide, DOOR_H over the deck

def hull_half(y):
    for (y0, h0), (y1, h1) in zip(HULL_ST, HULL_ST[1:]):
        if y0 <= y <= y1:
            return h0 + (h1 - h0) * (y - y0) / (y1 - y0)
    return 0.0

def build_ferry(root):
    hull, deck, solid, sup, glow, paint, warn = MB(), MB(), MB(), MB(), MB(), MB(), MB()
    # hull: three bands down to under the water, flared a little, to a pointed bow
    for s in (1, -1):
        for (ya, ha), (yb, hb) in zip(HULL_ST, HULL_ST[1:]):
            for (z0, f0, col), (z1, f1, _) in zip(HULL_LV, HULL_LV[1:]):
                fl0 = f0 + (1 - f0) * 0.0
                hull.face([(s * ha * f0, ya, z0), (s * hb * f0, yb, z0), (s * hb * f1, yb, z1), (s * ha * f1, ya, z1)], col, hint=(s, 0, 0))
    yb, hb = HULL_ST[-1]
    for (z0, f0, col), (z1, f1, _) in zip(HULL_LV, HULL_LV[1:]):
        hull.face([(-hb * f0, yb, z0), (hb * f0, yb, z0), (hb * f1, yb, z1), (-hb * f1, yb, z1)], col, hint=(0, 1, 0))
    # the stern: bands under the deck, open over it between the bulwarks
    ya, ha = HULL_ST[0]
    lv = [(-3.8, 0.9, HULL_RED), (-1.5, 0.965, HULL_NAVY), (0.9, 1.0, HULL_WHITE), (DECK_Z, 1.0, None)]
    for (z0, f0, col), (z1, f1, _) in zip(lv, lv[1:]):
        hull.face([(-ha * f0, ya, z0), (ha * f0, ya, z0), (ha * f1, ya, z1), (-ha * f1, ya, z1)], col, hint=(0, -1, 0))
    # a thin sheer stripe along the white band, 3 cm proud
    for s in (1, -1):
        x = s * (HULL_HALF + 0.03)
        hull.face([(x, DECK_Y0 + 2.0, 1.25), (x, 124.0, 1.25), (x, 124.0, 1.6), (x, DECK_Y0 + 2.0, 1.6)], BLUE, hint=(s, 0, 0))
    h = hull.build("DECO_ParkFerry_hull", parent=root)

    # the car deck: green plates, a darker lane
    xs = [-DECK_HALF, -10.4, -LANE_HALF, LANE_HALF, 10.4, DECK_HALF]
    ys = [DECK_Y0, 46.0, 59.0, 71.6, 74.0, 86.5, 99.6, DECK_Y1]
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            col = "33333B" if i == 2 else C_DECK[(i + j) % 3]
            deck.face([(xs[i], ys[j], DECK_Z), (xs[i + 1], ys[j], DECK_Z), (xs[i + 1], ys[j + 1], DECK_Z), (xs[i], ys[j + 1], DECK_Z)], col, hint=UP)
    d = deck.build("ROAD_ParkFerry_deck", parent=root)

    # bulwarks: inner faces, a cap out to the hull, frames; the stern's two with the ramp between
    for s in (1, -1):
        x = s * DECK_HALF
        k = 0
        y = DECK_Y0 + 0.4
        while y < DECK_Y1 - 0.01:
            y1 = min(DECK_Y1, y + 8.2)
            solid.face([(x, y, DECK_Z), (x, y1, DECK_Z), (x, y1, BULWARK_Z), (x, y, BULWARK_Z)], (HULL_WHITE, "D9D9D3")[k % 2], hint=(-s, 0, 0))
            a, b = sorted((x - s * 0.22, x))
            box(solid, a, b, y - 0.07 + 0.2, y + 0.07 + 0.2, DECK_Z, BULWARK_Z - 0.1, STEEL, skip=("-z", "+x" if s > 0 else "-x"))
            y, k = y1, k + 1
        a, b = sorted((x, s * HULL_HALF))
        solid.face([(a, DECK_Y0 + 0.4, BULWARK_Z), (b, DECK_Y0 + 0.4, BULWARK_Z), (b, DECK_Y1, BULWARK_Z), (a, DECK_Y1, BULWARK_Z)], STEEL_DK, hint=UP)
        a, b = sorted((s * RAMP_HALF, s * HULL_HALF))
        box(solid, a, b, DECK_Y0, DECK_Y0 + 0.4, DECK_Z, BULWARK_Z, HULL_WHITE, top=STEEL_DK, skip=("-z", "+x" if s > 0 else "-x"))
    # casings between the bay groups: a vent trunk with a cowl
    for x, y in CASINGS:
        box(solid, x - 1.6, x + 1.6, y - 0.8, y + 0.8, DECK_Z, DECK_Z + 2.5, "E6E6EA", top=STEEL_DK, skip=("-z",))
        cylinder(solid, x, y, 0.45, DECK_Z + 2.5, DECK_Z + 3.4, 8, YELLOW, top=DARK)
        fx = x - (1.63 if x > 0 else -1.63)
        s = -1 if x > 0 else 1
        for k in range(3):
            z = DECK_Z + 0.5 + k * 0.5
            solid.face([(fx, y - 0.5, z), (fx, y + 0.5, z), (fx, y + 0.5, z + 0.25), (fx, y - 0.5, z + 0.25)], STEEL_DK, hint=(s, 0, 0))
    # deck light posts at the bulwarks
    k = 1
    for x, y in DECK_POSTS:
        s = 1 if x > 0 else -1
        cone(solid, x, y, 0.14, 0.09, DECK_Z, DECK_Z + 6.2, 6, STEEL_LT)
        beam(solid, (x, y, DECK_Z + 6.0), (x - s * 1.6, y, DECK_Z + 6.3), 0.1, STEEL_LT, caps=False)
        cx = x - s * 1.9
        box(solid, cx - 0.4, cx + 0.4, y - 0.22, y + 0.22, DECK_Z + 6.26, DECK_Z + 6.4, STEEL_DK, skip=("-z",))
        glow.face([(cx - 0.34, y - 0.17, DECK_Z + 6.25), (cx + 0.34, y - 0.17, DECK_Z + 6.25), (cx + 0.34, y + 0.17, DECK_Z + 6.25), (cx - 0.34, y + 0.17, DECK_Z + 6.25)], COLD, hint=DOWN)
        mk("MK_DECKLAMP_%d" % k, (cx, y, DECK_Z + 5.6), parent=root)
        k += 1

    # the superstructure's aft wall: the deck ends at it, the hold's door in the middle
    DT = DECK_Z + DOOR_H
    for s in (1, -1):
        a, b = sorted((s * RAMP_HALF, s * DECK_HALF))
        solid.face([(a, DECK_Y1, DECK_Z), (b, DECK_Y1, DECK_Z), (b, DECK_Y1, DECK_Z + 0.9), (a, DECK_Y1, DECK_Z + 0.9)], HULL_NAVY, hint=(0, -1, 0))
        solid.face([(a, DECK_Y1, DECK_Z + 0.9), (b, DECK_Y1, DECK_Z + 0.9), (b, DECK_Y1, T0_Z), (a, DECK_Y1, T0_Z)], HULL_WHITE, hint=(0, -1, 0))
        # the door's frame, hazard striped
        a, b = sorted((s * RAMP_HALF, s * (RAMP_HALF + 0.6)))
        box(solid, a, b, DECK_Y1 - 0.3, DECK_Y1, DECK_Z, DT + 0.6, YELLOW, skip=("-z", "+y"))
        fy = DECK_Y1 - 0.32
        for i in range(3):
            z = DECK_Z + 0.4 + i * 1.4
            solid.face([(a, fy, z), (b, fy, z + 0.45), (b, fy, z + 0.95), (a, fy, z + 0.5)], DARK, hint=(0, -1, 0))
    solid.face([(-RAMP_HALF, DECK_Y1, DT), (RAMP_HALF, DECK_Y1, DT), (RAMP_HALF, DECK_Y1, T0_Z), (-RAMP_HALF, DECK_Y1, T0_Z)], HULL_WHITE, hint=(0, -1, 0))
    box(solid, -RAMP_HALF, RAMP_HALF, DECK_Y1 - 0.3, DECK_Y1, DT, DT + 0.6, YELLOW, skip=("+y", "+x", "-x"))
    so = solid.build("SOLID_ParkFerry_deckparts", parent=root)

    # the hold behind the door: dark, a floor for the tractor
    sup.face([(-RAMP_HALF, DECK_Y1, DECK_Z), (RAMP_HALF, DECK_Y1, DECK_Z), (RAMP_HALF, HOLD_END, DECK_Z), (-RAMP_HALF, HOLD_END, DECK_Z)], "33333B", hint=UP)
    for x, s in ((-RAMP_HALF, 1), (RAMP_HALF, -1)):
        sup.face([(x, DECK_Y1, DECK_Z), (x, HOLD_END, DECK_Z), (x, HOLD_END, DT), (x, DECK_Y1, DT)], DARK, hint=(s, 0, 0))
    sup.face([(-RAMP_HALF, DECK_Y1, DT), (RAMP_HALF, DECK_Y1, DT), (RAMP_HALF, HOLD_END, DT), (-RAMP_HALF, HOLD_END, DT)], DARK, hint=DOWN)
    sup.face([(-RAMP_HALF, HOLD_END, DECK_Z), (RAMP_HALF, HOLD_END, DECK_Z), (RAMP_HALF, HOLD_END, DT), (-RAMP_HALF, HOLD_END, DT)], DARK, hint=(0, -1, 0))
    for x in (-2.6, 2.6):
        box(warn, x - 0.2, x + 0.2, DECK_Y1 - 0.75, DECK_Y1 - 0.35, DT + 0.1, DT + 0.5, RED_L)
    mk("MK_WARN_4", (0.0, DECK_Y1 - 2.2, DT), parent=root)

    # tier 0: sides following the hull forward, its roof; the side decks and the foredeck at the bulwark's height
    full = T0 + [(-x, y) for x, y in reversed(T0)]
    for s in (1, -1):
        for (xa, ya), (xb, yb) in zip(T0, T0[1:]):
            sup.face([(s * xa, ya, BULWARK_Z), (s * xb, yb, BULWARK_Z), (s * xb, yb, T0_Z), (s * xa, ya, T0_Z)], HULL_WHITE, hint=(s, 0, 0))
            sup.face([(s * xa, ya, BULWARK_Z), (s * xb, yb, BULWARK_Z), (s * hull_half(yb), yb, BULWARK_Z), (s * hull_half(ya), ya, BULWARK_Z)], STEEL_DK, hint=UP)
    xf, yf = T0[-1]
    sup.face([(-xf, yf, BULWARK_Z), (xf, yf, BULWARK_Z), (xf, yf, T0_Z), (-xf, yf, T0_Z)], HULL_WHITE, hint=(0, 1, 0))
    sup.face([(x, y, T0_Z) for x, y in full], STEEL, hint=UP)
    bow = [(hull_half(y), y) for y in (150.0, 157.0, 163.0, 168.0)]
    sup.face([(x, y, BULWARK_Z) for x, y in bow] + [(-x, y, BULWARK_Z) for x, y in reversed(bow)], "2F6A32", hint=UP)
    box(sup, -1.6, 1.6, 156.0, 159.0, BULWARK_Z, BULWARK_Z + 1.1, STEEL_DK, top=DARK, skip=("-z",))
    # tiers 1 and 2, the bridge with its wings
    tiers = [(13.0, 108.0, 140.0, T0_Z, 10.0), (11.5, 112.0, 136.0, 10.0, 13.0)]
    for hw, ya, yb, za, zb in tiers:
        box(sup, -hw, hw, ya, yb, za, zb, HULL_WHITE, top=STEEL, skip=("-z",))
        box(sup, -hw - 0.05, hw + 0.05, ya - 0.05, yb + 0.05, zb - 0.28, zb - 0.1, BLUE, skip=("+z", "-z"))
    box(sup, -15.0, 15.0, 131.0, 138.0, 13.0, 15.6, HULL_WHITE, skip=("-z", "+z"))
    box(sup, -15.4, 15.4, 130.6, 138.4, 15.6, 15.85, STEEL_LT, top="8E949B")
    # windows: lit panes 3 cm proud; aft faces and both sides
    def panes(axis, f, a, b, z0, z1, n, s, col, gap=0.5):
        w = (b - a) / n
        for i in range(n):
            u0, u1 = a + i * w + gap / 2, a + (i + 1) * w - gap / 2
            if axis == "y": glow.face([(u0, f, z0), (u1, f, z0), (u1, f, z1), (u0, f, z1)], col, hint=(0, s, 0))
            else: glow.face([(f, u0, z0), (f, u1, z0), (f, u1, z1), (f, u0, z1)], col, hint=(s, 0, 0))
    panes("y", 108.0 - 0.03, -12.0, 12.0, 7.9, 9.2, 8, -1, WARM, 0.9)
    panes("y", 112.0 - 0.03, -10.5, 10.5, 10.9, 12.2, 7, -1, WARM2, 0.9)
    panes("y", 131.0 - 0.03, -14.2, 14.2, 13.9, 15.1, 10, -1, COLD, 0.3)
    for s in (1, -1):
        panes("x", s * 13.03, 110.0, 138.0, 7.9, 9.2, 9, s, WARM, 1.0)
        panes("x", s * 11.53, 114.0, 134.0, 10.9, 12.2, 7, s, WARM2, 1.0)
        panes("x", s * 15.03, 131.6, 137.4, 13.9, 15.1, 2, s, COLD, 0.3)
        panes("x", s * (DECK_HALF + 0.03), 108.0, 124.0, 4.6, 5.3, 8, s, WARM, 1.2)
    # floodlights on the aft wall over the deck
    for x in (-13.0, -7.5, 7.5, 13.0):
        box(sup, x - 0.35, x + 0.35, DECK_Y1 - 0.4, DECK_Y1 - 0.03, T0_Z - 0.75, T0_Z - 0.45, STEEL_DK, skip=("+y",))
        glow.face([(x - 0.28, DECK_Y1 - 0.34, T0_Z - 0.76), (x + 0.28, DECK_Y1 - 0.34, T0_Z - 0.76), (x + 0.28, DECK_Y1 - 0.08, T0_Z - 0.76), (x - 0.28, DECK_Y1 - 0.08, T0_Z - 0.76)], COLD, hint=DOWN)
    mk("MK_DECKLAMP_7", (-10.0, DECK_Y1 - 2.0, T0_Z - 1.2), parent=root)
    mk("MK_DECKLAMP_8", (10.0, DECK_Y1 - 2.0, T0_Z - 1.2), parent=root)
    # rails on the aft terraces
    for hw, y, z in ((DECK_HALF - 0.2, DECK_Y1 + 0.15, T0_Z), (12.8, 108.2, 10.0), (11.3, 112.2, 13.0)):
        rod(sup, (-hw, y, z + 1.0), (hw, y, z + 1.0), 0.07, STEEL_LT)
        rod(sup, (-hw, y, z + 0.5), (hw, y, z + 0.5), 0.05, STEEL_LT)
        n = int(hw // 2)
        for i in range(-n, n + 1):
            prism(sup, circle(3, 0.05, i * hw / n, y, i), z, z + 1.0, STEEL_LT)
    # the funnel: raked aft, a red band, a black top
    fy0 = 121.0
    def ring(z, rx, ry, sh):
        return [(rx * math.cos(2 * math.pi * i / 10), fy0 + sh + ry * math.sin(2 * math.pi * i / 10), z) for i in range(10)]
    rings = [ring(13.0, 3.1, 4.3, 0.0), ring(17.2, 2.8, 3.9, -0.5), ring(18.6, 2.7, 3.75, -0.67), ring(20.6, 2.55, 3.5, -0.9)]
    for (ra, rb), col in zip(zip(rings, rings[1:]), (HULL_NAVY, RED, DARK)):
        for i in range(10):
            j = (i + 1) % 10
            sup.face([ra[i], ra[j], rb[j], rb[i]], col, away=(0, fy0, (ra[0][2] + rb[0][2]) / 2))
    sup.face(rings[-1], IRON, hint=UP)
    for x in (-0.8, 0.8):
        cylinder(sup, x, fy0 - 0.9, 0.35, 20.6, 21.5, 6, IRON, top=DARK)
    # the mast on the bridge: lights, a yard; the scanner turns in Unity
    cone(sup, 0.0, 134.5, 0.22, 0.1, 15.85, 24.5, 6, STEEL_LT)
    rod(sup, (-2.6, 134.5, 21.0), (2.6, 134.5, 21.0), 0.1, STEEL_LT)
    box(sup, -0.5, 0.5, 134.0, 135.0, 19.0, 19.2, STEEL_DK)
    box(glow, -0.14, 0.14, 134.36, 134.64, 24.5, 24.8, WARM2)
    box(glow, -2.75, -2.45, 134.4, 134.6, 20.7, 20.95, COLD)
    box(glow, 2.45, 2.75, 134.4, 134.6, 20.7, 20.95, COLD)
    box(glow, -15.3, -15.0, 137.0, 137.4, 15.9, 16.25, GREEN_L)     # starboard is Blender -x with the bow north
    box(glow, 15.0, 15.3, 137.0, 137.4, 15.9, 16.25, RED_L)
    radar = MB()
    box(radar, -1.6, 1.6, -0.14, 0.14, 0.0, 0.28, WHITE)
    radar.build("DECO_ParkFerry_spin_radar", loc=(0.0, 134.5, 19.26), parent=root)
    # lifeboats on tier 1's edges, under davits
    for s in (1, -1):
        for y in (117.0, 129.0):
            x = s * 14.2
            pts = [(x - 0.95, y - 2.4), (x, y - 3.5), (x + 0.95, y - 2.4), (x + 0.95, y + 2.4), (x, y + 3.5), (x - 0.95, y + 2.4)]
            prism(sup, pts, 10.9, 11.9, ORANGE, top=WHITE, bottom=ORANGE)
            for dy in (-2.0, 2.0):
                beam(sup, (s * 12.9, y + dy, 10.0), (s * 13.2, y + dy, 12.6), 0.14, STEEL_LT, caps=False)
                beam(sup, (s * 13.2, y + dy, 12.6), (x, y + dy, 12.4), 0.12, STEEL_LT, caps=False)
                rod(sup, (x, y + dy, 12.4), (x, y + dy, 11.9), 0.04, DARK)
    su = sup.build("DECO_ParkFerry_super", parent=root)

    # deck paint: yellow bay lines, lane edges, arrows aboard
    Z = DECK_Z + LINE_Z
    paint_lines(paint, [b for b in BAYS if b[4] > 0.1], Z, YELLOW)
    for x in (-LANE_HALF + 0.14, LANE_HALF - 0.14):
        strip(paint, (x, DECK_Y0), (x, DECK_Y1), 0.2, Z, YELLOW)
    y = 50.0
    while y <= 100.0:
        for s in (1, -1):
            paint.face([(0.0, y, Z), (s * 2.6, y - 3.0, Z), (s * 2.6, y - 2.0, Z), (0.0, y + 1.0, Z)], YELLOW, hint=UP)
        y += 12.5
    for s in (1, -1):
        strip(paint, (s * 10.4, 71.75), (s * 16.9, 71.75), 0.14, Z, WHITE)
        strip(paint, (s * 10.4, 73.85), (s * 16.9, 73.85), 0.14, Z, WHITE)
        for k in range(5):
            y0 = 100.2 + k * 1.1
            paint.face([(s * 10.6, y0, Z), (s * 16.6, y0 + 0.9, Z), (s * 16.6, y0 + 1.3, Z), (s * 10.6, y0 + 0.4, Z)], YELLOW, hint=UP)
    pa = paint.build("DECO_ParkFerry_deckpaint", parent=root)
    g = glow.build("DECO_ParkFerry_glow_ferry", parent=root)

    # mooring lines to the quay's bollards
    ropes = MB()
    for s in (1, -1):
        rod(ropes, (s * 17.4, DECK_Y0 + 0.2, BULWARK_Z), (s * 28.0, 22.9, 0.7), 0.09, "C8B890")
        rod(ropes, (s * 9.0, DECK_Y0 + 0.2, BULWARK_Z), (s * 12.0, 22.9, 0.7), 0.09, "C8B890")
    ro = ropes.build("DECO_ParkFerry_ropes", parent=root)
    return h, d, so, su, pa, g, ro, warn

# ---------------------------------------------------------------- the world round it

def build_land(root):
    mb = MB()
    Z = -0.25
    # the port's apron behind the walls, the town's ground beyond
    mb.face([(-190.0, -90.0, Z), (1150.0, -90.0, Z), (1150.0, -49.0, Z), (-190.0, -49.0, Z)], "4A4A52", hint=UP)
    mb.face([(-1150.0, -1150.0, Z), (1150.0, -1150.0, Z), (1150.0, -90.0, Z), (-1150.0, -90.0, Z)], "3F4D33", hint=UP)
    mb.face([(-1150.0, -90.0, Z), (-190.0, -90.0, Z), (-190.0, -49.0, Z), (-1150.0, -49.0, Z)], "3F4D33", hint=UP)
    mb.face([(-190.0, -49.0, Z), (-81.0, -49.0, Z), (-81.0, 46.0, Z), (-190.0, 46.0, Z)], "33333B", hint=UP)
    # sea walls: the yard's north and west, the coast east of the quay and west of the yard
    for a, b, n in (((-190.0, 46.0), (-81.0, 46.0), (0, 1)), ((-190.0, -49.0), (-190.0, 46.0), (-1, 0)),
                    ((XW, -49.0), (1150.0, -49.0), (0, 1)), ((-1150.0, -49.0), (-190.0, -49.0), (0, 1))):
        mb.face([(a[0], a[1], -4.4), (b[0], b[1], -4.4), (b[0], b[1], Z), (a[0], a[1], Z)], CONC_D, hint=(n[0], n[1], 0))
    mb.face([(-81.0, YN, -4.4), (-81.0, 46.0, -4.4), (-81.0, 46.0, Z), (-81.0, YN, Z)], CONC_D, hint=(1, 0, 0))
    # the coast road's lamps
    glow = MB()
    x = -170.0
    while x <= 400.0:
        if not -80 < x < 84:
            cone(mb, x, -84.0, 0.16, 0.1, Z, 8.0, 5, STEEL_DK)
            box(glow, x - 0.4, x + 0.4, -83.4, -82.6, 7.9, 8.1, WARM)
        x += 38.0
    return mb.build("DECO_ParkFerry_env_land", parent=root), glow

def build_water(root):
    mb = MB()
    pts = [(-1150.0, -52.0)] + [(1150.0 * math.cos(math.pi * i / 16), -52.0 + 1150.0 * math.sin(math.pi * i / 16)) for i in range(17)]
    mb.face([(x, y, WATER_Z) for x, y in pts[1:]], "24579A", hint=UP)
    return mb.build("WATER_ParkFerry_sea", parent=root)

def build_yard(root, glow):
    mb = MB()
    # the container yard west of the wall: blocks of stacks, one to four high
    for bx in (-93.0, -105.5, -118.0, -134.0, -146.5, -159.0):
        for k in range(6):
            y = -38.0 + k * 13.4
            n = RND.choice((1, 2, 2, 3, 3, 4))
            for lvl in range(n):
                ins = 0.04 * lvl
                sh = RND.uniform(-0.12, 0.12) if lvl else 0.0
                container(mb, bx - 1.22 + ins + sh, bx + 1.22 - ins + sh, y - 6.1 + ins, y + 6.1 - ins, -0.25 + lvl * C_H, RND.choice(BOX_COLS), False)
    # yard light towers
    for x, y in ((-99.5, -44.0), (-126.0, 0.0), (-152.5, 40.0), (-99.5, 40.0)):
        cone(mb, x, y, 0.35, 0.2, -0.25, 26.0, 6, STEEL_DK)
        box(mb, x - 1.6, x + 1.6, y - 0.25, y + 0.25, 26.0, 27.0, STEEL_DK)
        for dx in (-1.0, 0.0, 1.0):
            glow.face([(x + dx - 0.35, y - 0.28, 26.15), (x + dx + 0.35, y - 0.28, 26.15), (x + dx + 0.35, y - 0.28, 26.85), (x + dx - 0.35, y - 0.28, 26.85)], WARM2, hint=(0, -1, 0))
            glow.face([(x + dx - 0.35, y + 0.28, 26.15), (x + dx + 0.35, y + 0.28, 26.15), (x + dx + 0.35, y + 0.28, 26.85), (x + dx - 0.35, y + 0.28, 26.85)], WARM2, hint=(0, 1, 0))
    return mb.build("DECO_ParkFerry_yard", parent=root)

def build_cranes(root, glow):
    mb = MB()
    # two ship-to-shore gantries on the yard's quay: portal legs, a boom out over the water, an A-frame with stays
    for cx, col in ((-104.0, "24579A"), (-146.0, "FF591A")):
        ya, yb = 28.0, 44.0             # land legs, water legs
        hz, top = 36.0, 56.0
        for dx in (-9.0, 9.0):
            for y in (ya, yb):
                box(mb, cx + dx - 0.7, cx + dx + 0.7, y - 0.7, y + 0.7, -0.25, hz, col, skip=("-z", "+z"))
            beam(mb, (cx + dx, ya, 12.0), (cx + dx, yb, 12.0), 1.0, col, caps=False)
            beam(mb, (cx + dx, ya, 12.6), (cx + dx, yb, hz - 1.0), 0.5, col, caps=False)
            beam(mb, (cx + dx, ya, -0.25 + 1.0), (cx + dx, yb, -0.25 + 1.0), 1.2, STEEL_DK, caps=True)
        for y in (ya, yb):
            beam(mb, (cx - 9.0, y, hz - 0.6), (cx + 9.0, y, hz - 0.6), 1.2, col, caps=False)
        # the boom: back over the yard, far out over the water
        for dx in (-2.2, 2.2):
            beam(mb, (cx + dx, ya - 16.0, hz + 0.9), (cx + dx, yb + 46.0, hz + 0.9), 1.1, col, caps=True)
        for y in (ya - 16.0, ya, yb, yb + 22.0, yb + 46.0):
            beam(mb, (cx - 2.2, y, hz + 0.9), (cx + 2.2, y, hz + 0.9), 0.6, col, caps=False)
        box(mb, cx - 3.4, cx + 3.4, ya - 12.0, ya - 2.0, hz + 1.5, hz + 5.5, "E6E6EA", top=STEEL_DK, skip=("-z",))
        for dx in (-2.2, 2.2):
            beam(mb, (cx + dx, ya + 2.0, hz + 1.4), (cx, yb - 2.0, top), 0.7, col, caps=False)
            beam(mb, (cx + dx, yb + 1.0, hz + 1.4), (cx + dx * 0.4, yb - 1.4, top - 2.6), 0.7, col, caps=False)
        for y in (ya - 15.0, yb + 22.0, yb + 45.0):
            rod(mb, (cx, yb - 2.0, top), (cx, y, hz + 1.5), 0.3, STEEL_DK)
        # the trolley and its spreader on wires
        ty = yb + 14.0 if cx > -120 else yb + 30.0
        box(mb, cx - 2.0, cx + 2.0, ty - 1.5, ty + 1.5, hz - 0.9, hz + 0.3, YELLOW, skip=())
        box(mb, cx - 1.3, cx + 1.3, ty - 3.1, ty + 3.1, hz - 14.0, hz - 13.6, YELLOW)
        for dx, dy in ((-1.1, -2.6), (1.1, -2.6), (1.1, 2.6), (-1.1, 2.6)):
            rod(mb, (cx + dx, ty + dy * 0.4, hz - 0.9), (cx + dx, ty + dy, hz - 13.6), 0.06, DARK)
        box(glow, cx - 0.3, cx + 0.3, yb - 2.3, yb - 1.7, top, top + 0.6, RED_L)
        box(glow, cx - 0.3, cx + 0.3, yb + 45.4, yb + 46.0, hz + 1.5, hz + 2.0, RED_L)
        for y in (ya + 4.0, yb + 6.0, yb + 40.0):
            glow.face([(cx - 1.4, y - 0.5, hz + 0.2), (cx + 1.4, y - 0.5, hz + 0.2), (cx + 1.4, y + 0.5, hz + 0.2), (cx - 1.4, y + 0.5, hz + 0.2)], WARM2, hint=DOWN)
    return mb.build("DECO_ParkFerry_cranes", parent=root)

LH = (150.0, 196.0)

def build_harbour(root, glow):
    mb = MB()
    # the breakwater: a rubble mole with a walkway, the lighthouse on its head
    a, b = (LH[0] + 6.0, LH[1] + 2.0), (420.0, 250.0)
    extrude(mb, a, b, [(-8.5, -4.2), (-2.4, 1.6), (2.4, 1.6), (8.5, -4.2)], ["4A4A52", CONC_D, "3D3D45"], caps=True)
    head = circle(10, 9.0, LH[0], LH[1])
    cone(mb, LH[0], LH[1], 13.0, 8.0, -4.2, 1.9, 10, "4A4A52", top=CONC_D)
    x, y = LH
    cone(mb, x, y, 3.3, 2.9, 1.9, 8.0, 10, WHITE)
    cone(mb, x, y, 2.9, 2.5, 8.0, 14.0, 10, RED)
    cone(mb, x, y, 2.5, 2.2, 14.0, 20.0, 10, WHITE)
    cylinder(mb, x, y, 3.3, 20.0, 20.35, 10, STEEL_DK, top=STEEL_DK, bottom=STEEL_DK)
    for i, (px, py) in enumerate(circle(10, 3.15, x, y)):
        prism(mb, circle(3, 0.05, px, py, i), 20.35, 21.3, STEEL_LT)
    cylinder(glow, x, y, 1.5, 20.35, 23.0, 8, WARM2)
    cone(mb, x, y, 2.1, 0.15, 23.0, 25.2, 8, RED, top=DARK)
    mk("MK_LIGHTHOUSE", (x, y, 21.7), parent=root)
    # its beam turns in Unity: two thin sheets from the lantern
    bm = MB()
    for s in (1, -1):
        bm.face([(s * 1.6, 0.0, -0.5), (s * 1.6, 0.0, 0.5), (s * 150.0, 0.0, 6.0), (s * 150.0, 0.0, -6.0)], WARM2, hint=(0, -1, 0))
        bm.face([(s * 1.6, -0.5, 0.0), (s * 1.6, 0.5, 0.0), (s * 150.0, 6.0, 0.0), (s * 150.0, -6.0, 0.0)], WARM2, hint=UP)
    falloff_uv(bm.build("DECO_ParkFerry_spin_beam", loc=(x, y, 21.7), parent=root),
               lambda co: (0.0 if co.y + co.z < 0 else 1.0, 1.0 - (abs(co.x) - 1.6) / 148.4))
    # a ship far out, a coaster nearer, their lights
    for sx, sy, ln, hh, col in ((-380.0, 760.0, 150.0, 14.0, "2F4468"), (520.0, 560.0, 90.0, 9.0, "40335A")):
        pts = [(sx - ln / 2, sy), (sx - ln / 2 + 8, sy + 9), (sx + ln / 2 - 14, sy + 9), (sx + ln / 2, sy), (sx + ln / 2 - 14, sy - 9), (sx - ln / 2 + 8, sy - 9)]
        prism(mb, pts, WATER_Z, WATER_Z + hh, col, top=STEEL_DK)
        box(mb, sx - ln / 2 + 10, sx - ln / 2 + 30, sy - 7, sy + 7, WATER_Z + hh, WATER_Z + hh + 12, "C9CDD2", top=STEEL_DK, skip=("-z",))
        for k in range(5):
            wx = sx - ln / 2 + 12 + k * 3.6
            for z in (WATER_Z + hh + 3.0, WATER_Z + hh + 7.0):
                glow.face([(wx, sy - 7.1, z), (wx + 2.2, sy - 7.1, z), (wx + 2.2, sy - 7.1, z + 1.6), (wx, sy - 7.1, z + 1.6)], WARM, hint=(0, -1, 0))
        box(glow, sx + ln / 2 - 6, sx + ln / 2 - 5, sy - 0.5, sy + 0.5, WATER_Z + hh + 6, WATER_Z + hh + 7, WARM2)
    return mb.build("DECO_ParkFerry_harbour", parent=root)

def build_floaters(root):
    out = []
    # channel buoys and a tug moored at the east face: they bob in Unity
    for i, (x, y, col, lamp) in enumerate(((112.0, 62.0, RED, RED_L), (60.0, 118.0, "3A7A3A", GREEN_L), (-52.0, 96.0, RED, RED_L), (118.0, -8.0, "3A7A3A", GREEN_L))):
        b = MB()
        cone(b, 0, 0, 1.3, 1.1, -0.5, 0.9, 8, col, top=STEEL_DK)
        for px, py in circle(3, 0.7):
            rod(b, (px, py, 0.9), (px * 0.25, py * 0.25, 3.6), 0.09, col)
        cylinder(b, 0, 0, 0.3, 3.6, 3.75, 6, STEEL_DK, top=STEEL_DK, bottom=STEEL_DK)
        out.append(b.build("DECO_ParkFerry_bob_buoy_%d" % (i + 1), loc=(x, y, WATER_Z), parent=root))
        g = MB()
        cylinder(g, 0, 0, 0.22, 3.75, 4.2, 6, lamp, top=lamp)
        go_ = g.build("DECO_ParkFerry_glow_buoy_%d" % (i + 1), loc=(x, y, WATER_Z), parent=root)
        go_.parent = out[-1]
        go_.location = (0, 0, 0)
    t = MB()
    st = [(-11.0, 0.3), (-9.0, 3.2), (4.0, 3.6), (9.0, 2.4), (11.5, 0.3)]
    lv = [(-0.9, 0.82, HULL_RED), (0.15, 0.95, DARK), (1.5, 1.0, None)]
    for s in (1, -1):
        for (ya, ha), (yb, hb) in zip(st, st[1:]):
            for (z0, f0, col), (z1, f1, _) in zip(lv, lv[1:]):
                t.face([(s * ha * f0, ya, z0), (s * hb * f0, yb, z0), (s * hb * f1, yb, z1), (s * ha * f1, ya, z1)], col, hint=(s, 0, 0))
    for (yy, hh), s in ((st[0], -1), (st[-1], 1)):
        for (z0, f0, col), (z1, f1, _) in zip(lv, lv[1:]):
            t.face([(-hh * f0, yy, z0), (hh * f0, yy, z0), (hh * f1, yy, z1), (-hh * f1, yy, z1)], col, hint=(0, s, 0))
    t.face([(h_, y_, 1.5) for y_, h_ in st] + [(-h_, y_, 1.5) for y_, h_ in reversed(st)], "6E4A2A", hint=UP)
    box(t, -2.3, 2.3, -1.0, 5.0, 1.5, 3.9, "E6E6EA", skip=("-z", "+z"))
    box(t, -2.5, 2.5, -1.3, 5.3, 3.9, 4.1, RED, top=STEEL_DK)
    box(t, -1.7, 1.7, 0.6, 4.4, 4.1, 6.2, "E6E6EA", top=RED, skip=("-z",))
    cylinder(t, 0.0, -2.6, 0.7, 1.5, 5.0, 8, DARK, top=IRON)
    cylinder(t, 0.0, -2.6, 0.73, 3.9, 4.5, 8, YELLOW)
    cone(t, 0.0, 2.5, 0.08, 0.05, 6.2, 8.6, 5, STEEL_LT)
    for yy in (-9.6, 9.8):
        cylinder(t, 0.0, yy, 0.3, 1.5, 2.1, 6, IRON, top=IRON)
    tug = t.build("DECO_ParkFerry_bob_tug", loc=(88.0, -16.0, WATER_Z + 0.75), parent=root)
    g = MB()
    for s in (1, -1):
        g.face([(s * 1.73, 0.9, 4.7), (s * 1.73, 4.1, 4.7), (s * 1.73, 4.1, 5.8), (s * 1.73, 0.9, 5.8)], WARM, hint=(s, 0, 0))
        for yy in (-0.4, 1.6, 3.6):
            g.face([(s * 2.33, yy, 2.4), (s * 2.33, yy + 0.9, 2.4), (s * 2.33, yy + 0.9, 3.2), (s * 2.33, yy, 3.2)], WARM2, hint=(s, 0, 0))
    g.face([(-1.4, 4.43, 4.7), (1.4, 4.43, 4.7), (1.4, 4.43, 5.8), (-1.4, 4.43, 5.8)], WARM, hint=(0, 1, 0))
    box(g, -0.1, 0.1, 2.4, 2.6, 8.6, 8.85, WARM2)
    go_ = g.build("DECO_ParkFerry_glow_tug", loc=(0, 0, 0), parent=root)
    go_.parent = tug
    out.append(tug)
    return out

def build_hills(root, glow):
    mb = MB()
    # the town's hills round the south, two layers, sinking into the sea at both ends; lit windows on the nearer
    for r, col, hmin, hmax in ((980.0, "5A4A7A", 60.0, 150.0), (740.0, "40335A", 25.0, 85.0)):
        n = 44
        pts, hs = [], []
        for i in range(n + 1):
            t = i / n
            a = math.radians(172.0 + 196.0 * t)
            pts.append((r * math.cos(a), r * math.sin(a)))
            ends = math.sin(math.pi * t) ** 0.6
            hs.append(1.0 + (hmin + (hmax - hmin) * (0.5 + 0.3 * math.sin(a * 3 + r) + 0.2 * math.sin(a * 7 + r * 0.3))) * ends)
        for i in range(n):
            mb.face([(pts[i][0], pts[i][1], -0.25), (pts[i + 1][0], pts[i + 1][1], -0.25), (pts[i + 1][0], pts[i + 1][1], hs[i + 1]), (pts[i][0], pts[i][1], hs[i])],
                    col, hint=(-pts[i][0], -pts[i][1], 0))
    for i in range(110):
        a = math.radians(RND.uniform(196.0, 344.0))
        r = RND.uniform(560.0, 715.0)
        z = RND.uniform(2.0, 34.0) * (1.0 - (r - 560.0) / 400.0) + (r - 560.0) * 0.12
        x, y = r * math.cos(a), r * math.sin(a)
        tx, ty = -math.sin(a), math.cos(a)
        w = RND.uniform(1.2, 2.4)
        glow.face([(x - tx * w, y - ty * w, z), (x + tx * w, y + ty * w, z), (x + tx * w, y + ty * w, z + w * 1.3), (x - tx * w, y - ty * w, z + w * 1.3)],
                  RND.choice((WARM, WARM2, WARM, COLD)), hint=(-x, -y, 0))
    # the town's nearer blocks behind the coast road: dark boxes with a few lit panes
    for i in range(22):
        x = -420.0 + i * 46.0 + RND.uniform(-8, 8)
        if -200 < x < 100: continue
        y = RND.uniform(-200.0, -130.0)
        w, d, h = RND.uniform(14, 24), RND.uniform(12, 18), RND.uniform(12, 30)
        box(mb, x - w / 2, x + w / 2, y - d / 2, y + d / 2, -0.25, h, RND.choice(("40335A", "2F4468", "4A4A52")), top=DARK, skip=("-z",))
        slots = [(i_, j_) for i_ in range(int((w - 3.0) // 3.0)) for j_ in range(int((h - 5.0) // 3.0))]
        for i_, j_ in RND.sample(slots, min(len(slots), RND.randint(2, 5))):
            wx, wz = x - w / 2 + 1.5 + i_ * 3.0, 3.0 + j_ * 3.0
            glow.face([(wx, y + d / 2 + 0.05, wz), (wx + 1.8, y + d / 2 + 0.05, wz), (wx + 1.8, y + d / 2 + 0.05, wz + 1.6), (wx, y + d / 2 + 0.05, wz + 1.6)],
                      RND.choice((WARM, WARM2)), hint=(0, 1, 0))
    return mb.build("DECO_ParkFerry_env_hills", parent=root)

def build_markers(root):
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    for i, (x, y, ix, iy, z) in enumerate(BAYS):
        mk("MK_BAY_%03d" % (i + 1), (x, y, z), rotz_deg=face_dir_deg(ix, iy), parent=root)
    for i, (x, y, dx, dy) in enumerate(SPAWNS):
        mk("MK_SPAWN_%02d" % (i + 1), (x, y, 0.6), rotz_deg=face_dir_deg(dx, dy), parent=root)
    mk("MK_LANE_IN", (0.0, LANE_IN_Y, 0.0), rotz_deg=face_dir_deg(0, 1), parent=root)
    mk("MK_LANE_OUT", (0.0, LANE_OUT_Y, DECK_Z), rotz_deg=face_dir_deg(0, 1), parent=root)
    mk("MK_RAMP_LO", (0.0, RAMP_Y0, 0.0), parent=root)
    mk("MK_RAMP_HI", (0.0, RAMP_Y1, DECK_Z), parent=root)
    mk("MK_GATE_S", (0.0, YS, 0.0), parent=root)
    mk("MK_GATE_N", (0.0, DECK_Y1, DECK_Z), parent=root)
    mk("MK_QUAY_A", (-XW, YS, 0.0), parent=root)
    mk("MK_QUAY_B", (XW, YN, 0.0), parent=root)
    mk("MK_DECK_A", (-DECK_HALF, DECK_Y0, DECK_Z), parent=root)
    mk("MK_DECK_B", (DECK_HALF, DECK_Y1, DECK_Z), parent=root)

# ---------------------------------------------------------------- the terminal tractors

WHEEL_R = 0.52

def build_wheels(root, name):
    for i, y in enumerate((-5.1, -2.5, 3.9, 5.2)):
        w = MB()
        n = 10
        for side in (1, -1):
            xi, xo = (0.95, 1.42) if side > 0 else (-1.42, -0.95)
            ring = [(WHEEL_R * math.cos(2 * math.pi * k / n), WHEEL_R * math.sin(2 * math.pi * k / n)) for k in range(n)]
            hub = [(0.26 * math.cos(2 * math.pi * k / n), 0.26 * math.sin(2 * math.pi * k / n)) for k in range(n)]
            for k in range(n):
                j = (k + 1) % n
                a, b = ring[k], ring[j]
                w.face([(xi, a[0], a[1]), (xo, a[0], a[1]), (xo, b[0], b[1]), (xi, b[0], b[1])], "1A1A1C", away=((xi + xo) / 2, 0, 0))
            xf = xo if side > 0 else xi
            for k in range(n):
                j = (k + 1) % n
                w.face([(xf, ring[k][0], ring[k][1]), (xf, ring[j][0], ring[j][1]), (xf, hub[j][0], hub[j][1]), (xf, hub[k][0], hub[k][1])], "2A2A2E", hint=(side, 0, 0))
            w.face([(xf + side * 0.01, h[0], h[1]) for h in hub], YELLOW if i < 2 else "9AA0A8", hint=(side, 0, 0))
        w.build("DECO_%s_wheel_%d" % (name, i + 1), loc=(0, y, WHEEL_R), parent=root)

def build_tug_body(mb, glow, beacon):
    Y0 = -TUG_L / 2
    # tractor chassis and the fifth wheel deck
    box(mb, -0.6, 0.6, Y0 + 0.2, -1.4, 0.62, 1.0, IRON)
    box(mb, -1.3, 1.3, -4.2, -1.5, 1.0, 1.2, IRON, top=STEEL_DK)
    box(mb, -0.5, 0.5, -3.2, -2.2, 1.2, 1.3, STEEL_LT, skip=("-z",))
    box(mb, -1.45, 1.45, Y0, Y0 + 0.2, 0.5, 1.05, DARK)
    # the one-man cab on the left, glazed all round, a raked screen
    cx0, cx1, cy0, cy1, z0, zb, zt = -1.4, 0.3, Y0 + 0.2, -4.2, 1.0, 1.95, 3.1
    rake = 0.3
    for x, s in ((cx0, -1), (cx1, 1)):
        mb.face([(x, cy0, z0), (x, cy1, z0), (x, cy1, zb), (x, cy0, zb)], YELLOW, hint=(s, 0, 0))
        mb.face([(x, cy0, zb), (x, cy1, zb), (x, cy1, zt), (x, cy0 + rake, zt)], GLASS, hint=(s, 0, 0))
    mb.face([(cx0, cy0, z0), (cx1, cy0, z0), (cx1, cy0, zb), (cx0, cy0, zb)], YELLOW, hint=(0, -1, 0))
    mb.face([(cx0, cy0, zb), (cx1, cy0, zb), (cx1, cy0 + rake, zt), (cx0, cy0 + rake, zt)], GLASS, hint=(0, -1, 0.3))
    mb.face([(cx0, cy1, z0), (cx1, cy1, z0), (cx1, cy1, zb), (cx0, cy1, zb)], YELLOW, hint=(0, 1, 0))
    mb.face([(cx0, cy1, zb), (cx1, cy1, zb), (cx1, cy1, zt), (cx0, cy1, zt)], GLASS, hint=(0, 1, 0))
    box(mb, cx0 - 0.06, cx1 + 0.06, cy0 + rake - 0.06, cy1 + 0.06, zt, zt + 0.12, YELLOW, top=STEEL_DK)
    for x in (cx0 + 0.04, cx1 - 0.04):
        for y in (cy0 + 0.05, cy1 - 0.05):
            pass
    # the engine cover on the right, grille, exhaust stack
    box(mb, 0.3, 1.4, cy0, cy1, 1.0, 1.9, YELLOW, top="D9B226", skip=("-z", "-x"))
    fy = cy0 - 0.02
    for z in (1.2, 1.4, 1.6):
        mb.face([(0.45, fy, z), (1.25, fy, z), (1.25, fy, z + 0.1), (0.45, fy, z + 0.1)], DARK, hint=(0, -1, 0))
    cylinder(mb, 1.1, cy1 + 0.3, 0.09, 1.2, 3.5, 6, STEEL_LT, top=DARK)
    for s in (1, -1):
        gx0, gx1 = sorted((s * 1.3, s * 0.95))
        glow.face([(gx0, Y0 - 0.02, 0.62), (gx1, Y0 - 0.02, 0.62), (gx1, Y0 - 0.02, 0.9), (gx0, Y0 - 0.02, 0.9)], WARM2, hint=(0, -1, 0))
        fx0, fx1 = sorted((s * 0.92, s * 1.45))
        box(mb, fx0, fx1, -5.85, -4.35, 1.1, 1.18, DARK)
        box(mb, fx0, fx1, -3.25, -1.75, 1.2, 1.28, DARK)
    cylinder(beacon, -0.55, -5.0, 0.14, zt + 0.12, zt + 0.36, 6, ORANGE, top=ORANGE)
    # the roll trailer: a low bed on small wheels, a gooseneck to the tractor
    box(mb, -1.45, 1.45, -1.6, TUG_L / 2 - 0.05, 0.78, 1.08, "2F4468", top=STEEL_DK)
    box(mb, -0.35, 0.35, -2.9, -1.6, 1.3, 1.5, "2F4468", skip=("+y",))
    for s in (1, -1):
        fx0, fx1 = sorted((s * 0.92, s * 1.45))
        box(mb, fx0, fx1, 3.2, 5.9, 1.08, 1.14, DARK, skip=("-z",))
        gx0, gx1 = sorted((s * 1.4, s * 0.9))
        glow.face([(gx0, TUG_L / 2 - 0.03, 0.82), (gx1, TUG_L / 2 - 0.03, 0.82), (gx1, TUG_L / 2 - 0.03, 1.02), (gx0, TUG_L / 2 - 0.03, 1.02)], RED_L, hint=(0, 1, 0))

def finish_tug(root, mb, glow, beacon, name):
    mb.build("DECO_%s_body" % name, parent=root)
    glow.build("DECO_%s_glow" % name, parent=root)
    beacon.build("DECO_%s_beacon_glow" % name, parent=root)
    build_wheels(root, name)

def build_tug_container():
    L.new_scene()
    root = mk("ParkFerryTug_root", (0, 0, 0), display="PLAIN_AXES", size=1.0)
    mb, glow, beacon = MB(), MB(), MB()
    build_tug_body(mb, glow, beacon)
    # a 20 ft box on the bed: ribs on the sides, door bars aft, corner castings
    x0, x1, y0, y1, z0, z1 = -1.22, 1.22, -1.1, 4.96, 1.14, 1.14 + C_H
    box(mb, x0, x1, y0, y1, z0, z1, "A6402F", top="8A3526", skip=("-z",))
    for s in (1, -1):
        x = s * 1.25
        k = 0
        y = y0 + 0.35
        while y < y1 - 0.4:
            mb.face([(x, y, z0 + 0.15), (x, y + 0.14, z0 + 0.15), (x, y + 0.14, z1 - 0.15), (x, y, z1 - 0.15)], "8A3526", hint=(s, 0, 0))
            y += 0.55
    for x in (-0.8, -0.05, 0.7):
        mb.face([(x, y1 + 0.03, z0 + 0.15), (x + 0.1, y1 + 0.03, z0 + 0.15), (x + 0.1, y1 + 0.03, z1 - 0.15), (x, y1 + 0.03, z1 - 0.15)], STEEL_LT, hint=(0, 1, 0))
    for sx in (x0 - 0.02, x1 - 0.12):
        for sy in (y0 - 0.02, y1 - 0.12):
            for sz in (z0 - 0.02, z1 - 0.12):
                box(mb, sx, sx + 0.14, sy, sy + 0.14, sz, sz + 0.14, STEEL_DK)
    finish_tug(root, mb, glow, beacon, "ParkFerryTug")
    return root

def build_tug_tank():
    L.new_scene()
    root = mk("ParkFerryTugTank_root", (0, 0, 0), display="PLAIN_AXES", size=1.0)
    mb, glow, beacon = MB(), MB(), MB()
    build_tug_body(mb, glow, beacon)
    # a tank container: the tank in its frame
    x0, x1, y0, y1, z0, z1 = -1.22, 1.22, -1.1, 4.96, 1.14, 1.14 + C_H
    n, cz = 12, (z0 + z1) / 2
    ring = [(1.08 * math.cos(2 * math.pi * k / n + math.pi / n), cz + 1.08 * math.sin(2 * math.pi * k / n + math.pi / n)) for k in range(n)]
    for k in range(n):
        j = (k + 1) % n
        mb.face([(ring[k][0], y0 + 0.35, ring[k][1]), (ring[j][0], y0 + 0.35, ring[j][1]), (ring[j][0], y1 - 0.35, ring[j][1]), (ring[k][0], y1 - 0.35, ring[k][1])],
                ("C9CDD2", "B6BDC4")[k % 2], away=(0, (y0 + y1) / 2, cz))
        mb.face([(ring[k][0], y1 - 0.35, ring[k][1]), (ring[j][0], y1 - 0.35, ring[j][1]), (0, y1 - 0.1, cz)], "9AA0A8", away=(0, y1 - 1, cz))
        mb.face([(ring[k][0], y0 + 0.35, ring[k][1]), (ring[j][0], y0 + 0.35, ring[j][1]), (0, y0 + 0.1, cz)], "9AA0A8", away=(0, y0 + 1, cz))
    for sx in (x0 + 0.07, x1 - 0.07):
        for sy in (y0 + 0.07, y1 - 0.07):
            beam(mb, (sx, sy, z0), (sx, sy, z1), 0.14, BLUE, caps=True)
        for sz in (z0 + 0.07, z1 - 0.07):
            beam(mb, (sx, y0 + 0.14, sz), (sx, y1 - 0.14, sz), 0.14, BLUE, caps=False)
    for sy in (y0 + 0.07, y1 - 0.07):
        for sz in (z0 + 0.07, z1 - 0.07):
            beam(mb, (x0 + 0.14, sy, sz), (x1 - 0.14, sy, sz), 0.14, BLUE, caps=False)
        beam(mb, (x0 + 0.16, sy, z0 + 0.16), (x1 - 0.16, sy, z1 - 0.16), 0.08, BLUE, caps=False)
    box(mb, -0.3, 0.3, y0 + 1.0, y1 - 1.0, cz + 1.09, cz + 1.15, STEEL_DK, skip=("-z",))
    cylinder(mb, 0.0, 1.9, 0.3, cz + 1.15, cz + 1.28, 8, STEEL_LT, top=STEEL)
    finish_tug(root, mb, glow, beacon, "ParkFerryTugTank")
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
    root = mk("ARENA_ParkFerry", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    build_quay(root); build_paint(root); build_bay_parts(root)
    build_walls(root); build_edges(root); build_bollards(root); build_containers(root)
    build_masts(root); build_cones(root); build_booths(root); build_lane_studs(root)
    _, _, warn_shed = build_shed(root)
    build_terminal(root)
    ramp = build_ramp(root)
    ferry = build_ferry(root)
    warn = MB()
    for part in (warn_shed, ramp[4], ferry[7]):
        # one mesh of the three warning groups: joined by re-adding their faces
        part.bm.verts.ensure_lookup_table()
        for f in part.bm.faces:
            nf = warn.face([v.co for v in f.verts], RED_L, hint=tuple(f.normal) if f.normal.length > 0 else None)
        part.bm.free()
    warn.build("DECO_ParkFerry_glow_warn", parent=root)
    land, glow_env = build_land(root)
    build_water(root)
    build_yard(root, glow_env); build_cranes(root, glow_env); build_harbour(root, glow_env)
    build_hills(root, glow_env)
    glow_env.build("DECO_ParkFerry_glow_env", parent=root)
    build_floaters(root)
    build_markers(root)
    assert not L._P["new"], "palette untouched"
    bpy.context.view_layer.update()
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    per, total = L.stats()
    size, lo, hi = bbox(("ROAD_", "SOLID_"))
    export_fbx(os.path.join(ART, "ParkFerry.fbx"))
    big = {k: v for k, v in per.items() if v > 1500}
    lamps = sum(1 for o in bpy.data.objects if o.name.startswith("DECO_ParkFerryBayLamp_"))
    marks = {p: sum(1 for o in bpy.data.objects if o.name.startswith(p)) for p in ("MK_BAY_", "MK_SPAWN_", "MK_LAMP_", "MK_DECKLAMP_", "MK_WARN_")}
    return dict(tris=total, objects=len(per), big_objects=big, play_size=size, play_lo=lo, play_hi=hi, bay_lamps=lamps, markers=marks)

def main():
    plan_bays()
    plan_spawns()
    rep = dict(plan=verify_plan())
    rep["scene"] = build_scene()
    for name, fn, file in (("tug", build_tug_container, "ParkFerryTug.fbx"), ("tug_tank", build_tug_tank, "ParkFerryTugTank.fbx")):
        fn()
        assert not L._P["new"], "palette untouched"
        bpy.context.view_layer.update()
        size, lo, hi = bbox()
        per, total = L.stats()
        rep[name] = dict(raw=size, want=[TUG_W, TUG_L, TUG_H], lo=lo, hi=hi, tris=total)
        export_fbx(os.path.join(ART, file))
    rep["palette_snap_worst"] = SNAP_WORST
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("PARKFERRY", json.dumps(rep))

main()
