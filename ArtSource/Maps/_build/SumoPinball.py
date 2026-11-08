# Dev Langirt (SUMO map, retheme of 02 hexagon): a giant pinball table in a dim neon arcade.
#
# Builds ArtSource/Maps/SumoPinball.blend and exports Assets/_Game/Art/Arenas/SumoPinball.fbx (one whole-scene model,
# root ARENA_02_pinball). The play contract of the old hexagon is kept: the same hexagon floor (R 26, z 0), the same
# low hill (top r 6.5 at 0.6 m), the same 0.08 m lip, the same eight starts and the KotH ring marker.
#
# Name prefixes (PrototypeBuilder.SetupPrefixedObjects + PrototypeBuilder.SumoPinball.cs):
#   ROAD_/SOLID_      visible with mesh colliders (floor, hill, lip, rails, corner posts, bumper bodies)
#   DECO_             visual only, static (paint, cabinet, legs, backglass, carpet, machines). "neon" in the name = glow
#   FLIP_SumoPinballFlipper_k   flipper (kinematic, turned by SumoPinballTable about its origin = the pivot)
#   FLIPGLOW_SumoPinballFlipper_k  its warning light strip (re-parented to the flipper in Unity, glows)
#   CAP_SumoPinballBumperCap_k  the pop bumper's cap (flashes on hit, glows)
#   BULB_a / BULB_b   backglass chase bulbs (blink in turn);  DMD_a / DMD_b  the two DMD pages (shown in turn)
#   MK_               markers: arena centre, spawns, hill, flipper rest / flick tips
#
# usage: blender -b --factory-startup --python SumoPinball.py               (build + export)
#        blender -b --factory-startup --python SumoPinball.py -- render     (open the .blend, render previews)
import sys, os, math, json, random
BASE = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy
from mathutils import Vector, Matrix
import arena_lib as L
from arena_lib import MB, mk
import sumo_lib as S
from sumo_lib import circle, ringz, loft_out, offset_loop, band_faces

BLEND = os.path.join(BASE, "ArtSource", "Maps", "SumoPinball.blend")
FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "SumoPinball.fbx")
REN = os.path.join(BASE, "ArtSource", "Renders")
REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "SumoPinball_report.json")

UP = (0, 0, 1)
DOWN = (0, 0, -1)

# ---------------------------------------------------------------- strict palette: never add cells to the shared png
def _strict_cell(hexstr):
    hexstr = hexstr.lower().lstrip("#")
    c = L._P["cache"].get(hexstr)
    if c:
        return c
    rgb = tuple(int(hexstr[i:i + 2], 16) for i in (0, 2, 4)) + (255,)
    for cy in range(16):
        for cx in range(16):
            if L._cellpx(cx, cy) == rgb:
                L._P["cache"][hexstr] = (cx, cy)
                return (cx, cy)
    raise RuntimeError("colour #%s is not a palette cell" % hexstr)
L.cell_of = _strict_cell

# ---------------------------------------------------------------- palette (all existing cells)
NAVY = "14123a"; INDIGO = "24204f"; MIDNIGHT = "1a2e4d"; PURPLE = "40335a"; LILAC = "5a4a7a"; ROYAL = "1f47b8"
BLACK = "18181a"; INK = "1c1c1e"; GRAPHITE = "2a2a2e"; DARKSTEEL = "3a3c41"
CHROME_HI = "e6e6ea"; CHROME = "c9cdd2"; CHROME_MID = "b6bdc4"; CHROME_LO = "8f979f"; STEEL_DK = "5c6068"
WHITE = "f2f2ed"; RED = "e63c32"; RUBBER_RED = "d62828"; YELLOW = "ffd933"; GOLD = "d9ad33"; ORANGE = "f2801a"
DEEPRED = "5a1618"; BLUE = "1f66d9"
N_PINK = "ff2bd6"; N_CYAN = "22e6ff"; N_VIOLET = "7a3cff"; N_PURPLE = "b859ff"; N_BLUE = "4d99ff"; N_ROSE = "f2268c"
N_ORANGE = "ff591a"; N_LAMP = "ffe27a"; N_WARM = "ffe9a8"
CARPET = "16223a"; CARPET2 = "1e2e52"

# ---------------------------------------------------------------- layout (the hexagon's contract)
R = 26.0
APO = R * math.cos(math.radians(30))          # 22.517
HILL_R = 6.0
TOP_R = HILL_R + 0.5
HEX = circle(6, R)                             # vertices at 0, 60, ... deg (CCW)
BUMP_R = 20.5                                  # bumper centres (one per side, at the side midpoints)
BUMP_PHI = 30.0
BUMP_RAD = 1.75
FLIP_PIVOT_R = 21.0                            # flippers at the vertices 0 and 180 deg
FLIP_SWING = 45.0                              # deg, CCW in Blender seen from above
FLIP_R1, FLIP_R2, FLIP_D = 1.0, 0.55, 6.45     # big end, small end, centre distance -> 8.0 m long, 2 m wide
SP_RS, SP_TH, SP_SH = 17.0, 52.5, [10, 10, -10, -10, 10, 10, 5, 5]
CARPET_Z = -30.0

def P2(r, deg):
    a = math.radians(deg)
    return (r * math.cos(a), r * math.sin(a))

def rot(p, deg, c=(0.0, 0.0)):
    a = math.radians(deg)
    x, y = p[0] - c[0], p[1] - c[1]
    return (c[0] + x * math.cos(a) - y * math.sin(a), c[1] + x * math.sin(a) + y * math.cos(a))

def lerp2(a, b, t):
    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)

# ---------------------------------------------------------------- generic geometry helpers
def lathe(mb, cx, cy, prof, n, cols, cap_top=None, a0=0.0, colfn=None, cz=0.0):
    """Surface of revolution about the vertical through (cx, cy); prof = [(r, z)...] from the bottom up (the outside
    is on the right of travel: a segment (dr, dz) faces (dz, -dr))."""
    rings = [[(cx + r * math.cos(a0 + 2 * math.pi * i / n), cy + r * math.sin(a0 + 2 * math.pi * i / n), z + cz) for i in range(n)] for r, z in prof]
    for k in range(len(rings) - 1):
        (ra, za), (rb, zb) = prof[k], prof[k + 1]
        if ra < 1e-6 and rb < 1e-6:
            continue
        nr, nz = (zb - za), -(rb - ra)
        r0, r1 = rings[k], rings[k + 1]
        for i in range(n):
            j = (i + 1) % n
            am = a0 + 2 * math.pi * (i + 0.5) / n
            col = colfn(k, i) if colfn else cols[k % len(cols)]
            mb.face([r0[i], r0[j], r1[j], r1[i]], col, hint=(nr * math.cos(am), nr * math.sin(am), nz))
    if cap_top and prof[-1][0] > 1e-6:
        mb.face(rings[-1], cap_top, hint=UP)

def sphere(mb, cx, cy, cz, r, nu, nv, colfn):
    prof = []
    for k in range(nv + 1):
        t = -math.pi / 2 + math.pi * k / nv
        prof.append((r * math.cos(t), r * math.sin(t)))
    rings = [[(cx + rr * math.cos(2 * math.pi * i / nu), cy + rr * math.sin(2 * math.pi * i / nu), cz + z) for i in range(nu)] for rr, z in prof]
    for k in range(nv):
        for i in range(nu):
            j = (i + 1) % nu
            q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
            mb.face(q, colfn(k, i), away=(cx, cy, cz))

def obox(mb, cx, cy, ang, hl, hw, z0, z1, col, top=None, skip=(), sides=None):
    """Box turned ang (deg) about z: half length hl along the turned x, half width hw. skip: 'top','bottom','+x','-x','+y','-y'."""
    a = math.radians(ang)
    ca, sa = math.cos(a), math.sin(a)
    def Q(sx, sy, z):
        return (cx + ca * sx * hl - sa * sy * hw, cy + sa * sx * hl + ca * sy * hw, z)
    c = (cx, cy, (z0 + z1) / 2)
    if "top" not in skip:
        mb.face([Q(-1, -1, z1), Q(1, -1, z1), Q(1, 1, z1), Q(-1, 1, z1)], top or col, away=c)
    if "bottom" not in skip:
        mb.face([Q(-1, -1, z0), Q(1, -1, z0), Q(1, 1, z0), Q(-1, 1, z0)], col, away=c)
    for tag, (p, q) in (("+x", ((1, -1), (1, 1))), ("+y", ((1, 1), (-1, 1))), ("-x", ((-1, 1), (-1, -1))), ("-y", ((-1, -1), (1, -1)))):
        if tag in skip:
            continue
        mb.face([Q(p[0], p[1], z0), Q(q[0], q[1], z0), Q(q[0], q[1], z1), Q(p[0], p[1], z1)], (sides or {}).get(tag, col), away=c)

def prism(mb, poly, z0, z1, col, top=None, bottom=True, top_face=True):
    n = len(poly)
    cx = sum(p[0] for p in poly) / n
    cy = sum(p[1] for p in poly) / n
    for i in range(n):
        j = (i + 1) % n
        mb.face([(poly[i][0], poly[i][1], z0), (poly[j][0], poly[j][1], z0), (poly[j][0], poly[j][1], z1), (poly[i][0], poly[i][1], z1)],
                col, away=(cx, cy, (z0 + z1) / 2))
    if top_face:
        mb.face([(x, y, z1) for x, y in poly], top or col, hint=UP)
    if bottom:
        mb.face([(x, y, z0) for x, y in poly], col, hint=DOWN)

def disc(mb, cx, cy, r, z, n, col, a0=0.0):
    mb.face([(cx + r * math.cos(a0 + 2 * math.pi * i / n), cy + r * math.sin(a0 + 2 * math.pi * i / n), z) for i in range(n)], col, hint=UP)

def annulus(mb, cx, cy, r0, r1, z, n, col, a_from=0.0, a_to=360.0):
    m = n
    for i in range(m):
        a = math.radians(a_from + (a_to - a_from) * i / m)
        b = math.radians(a_from + (a_to - a_from) * (i + 1) / m)
        mb.face([(cx + r0 * math.cos(a), cy + r0 * math.sin(a), z), (cx + r1 * math.cos(a), cy + r1 * math.sin(a), z),
                 (cx + r1 * math.cos(b), cy + r1 * math.sin(b), z), (cx + r0 * math.cos(b), cy + r0 * math.sin(b), z)], col, hint=UP)

def star(mb, cx, cy, z, r_out, r_in, col, a0=90.0, normal=UP, plane="xy"):
    pts = []
    for k in range(10):
        r = r_out if k % 2 == 0 else r_in
        a = math.radians(a0 + 36 * k)
        pts.append((r * math.cos(a), r * math.sin(a)))
    def W(p):
        if plane == "xy":
            return (cx + p[0], cy + p[1], z)
        return (cx + p[0], z, cy + p[1])           # plane "xz": z is the y depth, cy the height
    # convex pieces: the inner pentagon + five tips (no concave n-gons)
    inner = [W(pts[k]) for k in range(1, 10, 2)]
    mb.face(inner, col, hint=normal)
    for k in range(0, 10, 2):
        mb.face([W(pts[(k - 1) % 10]), W(pts[k]), W(pts[(k + 1) % 10])], col, hint=normal)

# ---------------------------------------------------------------- 5x7 pixel font
FONT = {
    "A": ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
    "C": ["01111", "10000", "10000", "10000", "10000", "10000", "01111"],
    "D": ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
    "E": ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
    "G": ["01111", "10000", "10000", "10111", "10001", "10001", "01111"],
    "I": ["11111", "00100", "00100", "00100", "00100", "00100", "11111"],
    "J": ["00111", "00010", "00010", "00010", "00010", "10010", "01100"],
    "K": ["10001", "10010", "10100", "11000", "10100", "10010", "10001"],
    "L": ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
    "N": ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
    "O": ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
    "P": ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
    "R": ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
    "S": ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
    "T": ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
    "U": ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
    "M": ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
    "V": ["10001", "10001", "10001", "10001", "10001", "01010", "00100"],
    "Y": ["10001", "10001", "01010", "00100", "00100", "00100", "00100"],
    "0": ["01110", "10011", "10101", "10101", "11001", "10001", "01110"],
    "2": ["01110", "10001", "00001", "00010", "00100", "01000", "11111"],
    "5": ["11111", "10000", "11110", "00001", "00001", "10001", "01110"],
    "8": ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
    " ": ["00000"] * 7,
}

def text_width(s, px):
    return (len(s) * 6 - 1) * px

def pixel_rows(rows, origin, right, down, px, mb, col, normal):
    """Bitmap rows ('0'/'1' strings) as merged horizontal runs. origin: top-left corner (3D); right/down: unit vectors."""
    O, Rv, Dv = Vector(origin), Vector(right), Vector(down)
    for r, row in enumerate(rows):
        c = 0
        while c < len(row):
            if row[c] != "1":
                c += 1
                continue
            c1 = c
            while c1 < len(row) and row[c1] == "1":
                c1 += 1
            a = O + Rv * (c * px) + Dv * (r * px)
            b = O + Rv * (c1 * px) + Dv * (r * px)
            mb.face([tuple(a), tuple(b), tuple(b + Dv * px), tuple(a + Dv * px)], col, hint=normal)
            c = c1

def pixel_text(mb, s, origin, right, down, px, col, normal):
    rows = [""] * 7
    for ch in s:
        g = FONT[ch]
        for r in range(7):
            rows[r] += g[r] + "0"
    pixel_rows([row[:-1] for row in rows], origin, right, down, px, mb, col, normal)

# ---------------------------------------------------------------- play surface
def build_floor(root, names):
    # Playfield: a starburst of 36 wedges in three bands with painted rings between, one partition (no overlaps).
    mb = MB()
    m = 6
    E = []
    for k in range(6):
        a, b = HEX[k], HEX[(k + 1) % 6]
        for j in range(m):
            E.append(lerp2(a, b, j / m))
    nE = len(E)
    bands = [(0.0, 0.47), (0.47, 0.62), (0.62, 0.655), (0.655, 0.855), (0.855, 0.88), (0.88, 1.0)]
    def col(bi, w):
        if bi == 0:
            return INDIGO
        if bi == 1:
            return PURPLE if w % 2 == 0 else LILAC
        if bi == 2:
            return N_ROSE
        if bi == 3:
            return ROYAL if w % 2 == 0 else MIDNIGHT
        if bi == 4:
            return N_CYAN
        return NAVY
    for w in range(nE):
        p, q = E[w], E[(w + 1) % nE]
        for bi, (s0, s1) in enumerate(bands):
            if s0 == 0.0:
                mb.face([(0, 0, 0), (p[0] * s1, p[1] * s1, 0), (q[0] * s1, q[1] * s1, 0)], col(bi, w), hint=UP)
            else:
                mb.face([(p[0] * s0, p[1] * s0, 0), (p[0] * s1, p[1] * s1, 0), (q[0] * s1, q[1] * s1, 0), (q[0] * s0, q[1] * s0, 0)],
                        col(bi, w), hint=UP)
    names["road"].append(mb.build("ROAD_SumoPinball_floor", parent=root).name)

def hill_profile():
    prof = [(TOP_R, 0.6)]
    r = TOP_R
    for rise, ang in ((0.2, 13.8), (0.2, 10), (0.2, 6)):
        r += rise / math.tan(math.radians(ang))
        prof.append((r, prof[-1][1] - rise))
    return prof

def build_hill(root, names):
    # The jackpot dome: the old hill's profile, its ramps gold and orange rays, its top deep red.
    prof = hill_profile()
    NH = 48
    mb = MB()
    band_faces(mb, 0, TOP_R, NH, lambda i: DEEPRED, z=0.6)
    for k in range(3):
        ra, za = prof[k]
        rb, zb = prof[k + 1]
        for i in range(NH):
            a, b = 2 * math.pi * i / NH, 2 * math.pi * (i + 1) / NH
            c = (GOLD if (i // 2) % 2 == 0 else ORANGE) if k < 2 else (N_VIOLET if (i // 2) % 2 == 0 else PURPLE)
            mb.face([(ra * math.cos(a), ra * math.sin(a), za), (rb * math.cos(a), rb * math.sin(a), zb),
                     (rb * math.cos(b), rb * math.sin(b), zb), (ra * math.cos(b), ra * math.sin(b), za)], c, hint=UP)
    names["road"].append(mb.build("ROAD_SumoPinball_jackpot", parent=root).name)
    return prof[-1][0]

def flipper_pose(k):
    """k 0/1: pivot, rest arm direction (deg), swung direction (deg)."""
    base = 0.0 if k == 0 else 180.0
    pivot = P2(FLIP_PIVOT_R, base)
    rest = base + 180.0
    return pivot, rest, rest + FLIP_SWING

def build_paint(root, names):
    # Painted layer +0.015: flipper sweep zones, bumper rings, lane chevrons; the jackpot ring and star on the hill top.
    mb = MB()
    z = 0.015
    for k in range(2):
        pv, rest, swung = flipper_pose(k)
        annulus(mb, pv[0], pv[1], 8.35, 8.75, z, 12, YELLOW, rest - 2, swung + 4)
        for ang in (rest - 2, swung + 4):
            a = math.radians(ang)
            u, n = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
            r0, r1, hw = 1.35, 8.3, 0.2
            mb.face([(pv[0] + u[0] * r0 + n[0] * hw, pv[1] + u[1] * r0 + n[1] * hw, z), (pv[0] + u[0] * r1 + n[0] * hw, pv[1] + u[1] * r1 + n[1] * hw, z),
                     (pv[0] + u[0] * r1 - n[0] * hw, pv[1] + u[1] * r1 - n[1] * hw, z), (pv[0] + u[0] * r0 - n[0] * hw, pv[1] + u[1] * r0 - n[1] * hw, z)],
                    YELLOW, hint=UP)
    for k in range(6):
        c = P2(BUMP_R, BUMP_PHI + 60 * k)
        annulus(mb, c[0], c[1], 2.05, 2.35, z, 20, WHITE)
    # lane chevrons on the four vertex directions without a flipper, pointing at the jackpot
    for ang in (60, 120, 240, 300):
        for s, r0 in enumerate((15.0, 13.2)):
            a = math.radians(ang)
            u, n = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
            tip = r0 - 1.2
            w, th = 1.3, 0.45
            def Wp(rr, nn):
                return (u[0] * rr + n[0] * nn, u[1] * rr + n[1] * nn, z)
            mb.face([Wp(tip, 0), Wp(r0, w), Wp(r0 + th, w), Wp(tip + th, 0)], WHITE if s == 0 else YELLOW, hint=UP)
            mb.face([Wp(tip, 0), Wp(tip + th, 0), Wp(r0 + th, -w), Wp(r0, -w)], WHITE if s == 0 else YELLOW, hint=UP)
    # hill top: gold ring and a big star
    annulus(mb, 0, 0, HILL_R - 0.25, HILL_R + 0.25, 0.615, 48, GOLD)
    star(mb, 0, 0, 0.615, 5.2, 2.2, GOLD, a0=90.0)
    names["deco"].append(mb.build("DECO_SumoPinball_paint", parent=root).name)

def build_inserts(root, names):
    # Light inserts +0.03 (glow): a ring of round inserts, arrow inserts, rollover stars near the rim, JACKPOT on top.
    mb = MB()
    z = 0.03
    cols = [N_PINK, N_CYAN, N_LAMP]
    k = 0
    for i in range(24):
        ang = 7.5 + 15 * i
        c = P2(14.6, ang)
        skip = False
        for f in range(2):
            pv, rest, swung = flipper_pose(f)
            d = math.hypot(c[0] - pv[0], c[1] - pv[1])
            if d < 9.6:
                skip = True
        if skip:
            continue
        disc(mb, c[0], c[1], 0.5, z, 10, cols[k % 3])
        k += 1
    for ang in (60, 120, 240, 300):
        a = math.radians(ang)
        u, n = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        def Wp(rr, nn):
            return (u[0] * rr + n[0] * nn, u[1] * rr + n[1] * nn, z)
        mb.face([Wp(17.0, -0.45), Wp(19.4, -0.45), Wp(19.4, 0.45), Wp(17.0, 0.45)], N_ORANGE, hint=UP)
        mb.face([Wp(15.9, 0), Wp(17.0, 0.95), Wp(17.0, -0.95)], N_ORANGE, hint=UP)
    for k in range(6):
        ang = 60 * k
        for side in (-1, 1):
            c = P2(APO - 2.6, ang + 30 + side * 14)
            star(mb, c[0], c[1], z, 0.75, 0.32, N_WARM, a0=90.0 + ang)
    # JACKPOT on the hill top (+0.03 over the paint's star)
    px = 0.2
    wdt = text_width("JACKPOT", px)
    pixel_text(mb, "JACKPOT", (-wdt / 2, 0.7, 0.63), (1, 0, 0), (0, -1, 0), px, N_LAMP, UP)
    names["deco"].append(mb.build("DECO_SumoPinball_neon_inserts", parent=root).name)

def build_rim(root, names):
    # The lip (0.08 m, as before) and the chrome rails outside it: 3 pieces a side, posts at the corners.
    mb = MB()
    P = HEX
    Q = offset_loop(HEX, 0.6)
    for i in range(6):
        j = (i + 1) % 6
        mb.face([(P[i][0], P[i][1], 0.0), (P[j][0], P[j][1], 0.0), (Q[j][0], Q[j][1], 0.08), (Q[i][0], Q[i][1], 0.08)], CHROME_MID, hint=UP)
    names["solid"].append(mb.build("SOLID_SumoPinball_lip", parent=root).name)

    prof = [(0.6, 0.08), (0.66, 0.15), (0.78, 0.2), (0.92, 0.2), (1.04, 0.15), (1.1, 0.06), (1.1, -0.1), (1.1, -0.3)]
    pcols = [CHROME, CHROME_HI, CHROME_HI, CHROME, CHROME_MID, CHROME_LO, DARKSTEEL]
    gap = 0.04
    for s in range(6):
        a, b = HEX[s], HEX[(s + 1) % 6]
        L_ = math.hypot(b[0] - a[0], b[1] - a[1])
        t = ((b[0] - a[0]) / L_, (b[1] - a[1]) / L_)
        n = (t[1], -t[0])                                  # outward for a CCW loop
        for piece in range(3):
            t0 = L_ * piece / 3 + (gap if piece > 0 else 0.0)
            t1 = L_ * (piece + 1) / 3 - (gap if piece < 2 else 0.0)
            mb = MB()
            def W(tt, u, zz):
                return (a[0] + t[0] * tt + n[0] * u, a[1] + t[1] * tt + n[1] * u, zz)
            for k in range(len(prof) - 1):
                (u0, z0), (u1, z1) = prof[k], prof[k + 1]
                mid = ((u0 + u1) / 2, (z0 + z1) / 2)
                # outward-ish normal of the profile segment in (u, z), pointing away from (0.85, -0.1)
                mb.face([W(t0, u0, z0), W(t1, u0, z0), W(t1, u1, z1), W(t0, u1, z1)], pcols[k],
                        away=W((t0 + t1) / 2, 0.85, -0.1) if k < 6 else W((t0 + t1) / 2, 0.85, -0.1))
            cap = [(u, zz) for u, zz in prof] + [(0.6, -0.3)]
            for tt, sgn in ((t0, -1), (t1, 1)):
                mb.face([W(tt, u, zz) for u, zz in cap], CHROME_LO, hint=(t[0] * sgn, t[1] * sgn, 0))
            names["solid"].append(mb.build("SOLID_SumoPinballRail_%d_%d" % (s + 1, piece + 1), parent=root).name)
    mb = MB()
    for k in range(6):
        v = HEX[k]
        bis = (math.cos(math.radians(60 * k)), math.sin(math.radians(60 * k)))
        c = (v[0] + bis[0] * 0.98, v[1] + bis[1] * 0.98)
        lathe(mb, c[0], c[1], [(0.62, -0.3), (0.62, 0.02), (0.66, 0.06), (0.66, 0.16), (0.6, 0.2), (0.52, 0.24)], 12,
              [CHROME_LO, RUBBER_RED, RUBBER_RED, CHROME, CHROME_HI], cap_top=CHROME_HI)
    names["solid"].append(mb.build("SOLID_SumoPinball_posts", parent=root).name)

def build_bumpers(root, names):
    # Pop bumpers 3.5 dia x 1.6: chrome base flare, striped body, chrome flange (SOLID); a glowing cap with a star (CAP).
    caps = [RED, YELLOW, BLUE, RED, YELLOW, BLUE]
    for k in range(6):
        c = P2(BUMP_R, BUMP_PHI + 60 * k)
        mb = MB()
        def bodycol(seg, i):
            if seg in (3, 4):
                return WHITE if i % 2 == 0 else caps[k]
            return {0: CHROME_LO, 1: CHROME, 2: CHROME, 5: CHROME, 6: CHROME_HI, 7: CHROME}[seg]
        lathe(mb, 0, 0, [(1.75, 0.0), (1.75, 0.08), (1.52, 0.2), (1.35, 0.22), (1.35, 0.55), (1.35, 0.86), (1.6, 0.88), (1.6, 0.95), (1.3, 0.95)],
              16, None, colfn=bodycol)
        names["solid"].append(mb.build("SOLID_SumoPinballBumper_%d" % (k + 1), loc=(c[0], c[1], 0.0), parent=root).name)
        mb = MB()
        lathe(mb, 0, 0, [(1.45, 0.96), (1.45, 1.22), (1.3, 1.42), (0.95, 1.55), (0.5, 1.6)], 16, [caps[k], caps[k], caps[k], caps[k]], cap_top=caps[k])
        star(mb, 0, 0, 1.615, 0.42, 0.18, N_WARM, a0=90.0)
        names["move"].append(mb.build("CAP_SumoPinballBumperCap_%d" % (k + 1), loc=(c[0], c[1], 0.0), parent=root).name)

def flipper_outline(n_big=14, n_small=8):
    d, r1, r2 = FLIP_D, FLIP_R1, FLIP_R2
    phi = math.asin((r1 - r2) / d)
    a_top = math.pi / 2 - phi
    pts = []
    for i in range(n_big + 1):
        a = a_top + (2 * math.pi - 2 * a_top) * i / n_big
        pts.append((r1 * math.cos(a), r1 * math.sin(a)))
    for i in range(n_small + 1):
        a = -a_top + 2 * a_top * i / n_small
        pts.append((d + r2 * math.cos(a), r2 * math.sin(a)))
    return pts

def build_flippers(root, names):
    # Flippers 8 x 2 x 1: white body, red rubber round the sides, chrome pivot cap. Origin = pivot; the rest pose baked in.
    out = flipper_outline()
    def scaled_outline(inset):
        # inset the outline toward its spine (a crude offset good enough for a bevel)
        res = []
        for x, y in out:
            if x <= 0:
                r = math.hypot(x, y)
                s = (r - inset) / r
                res.append((x * s, y * s))
            elif x >= FLIP_D:
                dx = x - FLIP_D
                r = math.hypot(dx, y)
                s = (r - inset) / r
                res.append((FLIP_D + dx * s, y * s))
            else:
                res.append((x, y - math.copysign(inset, y)))
        return res
    for k in range(2):
        pv, rest, swung = flipper_pose(k)
        layers = [(0.0, 0.03), (0.0, 0.16), (0.0, 0.7), (0.0, 0.84), (0.09, 0.98)]
        lcols = [WHITE, RUBBER_RED, WHITE, WHITE]
        rings = []
        for inset, zz in layers:
            ring = [rot(p, rest) for p in scaled_outline(inset)] if inset else [rot(p, rest) for p in out]
            rings.append([(x, y, zz) for x, y in ring])
        mb = MB()
        n = len(out)
        cx, cy = rot((FLIP_D / 2, 0), rest)
        for li in range(len(rings) - 1):
            for i in range(n):
                j = (i + 1) % n
                q = [rings[li][i], rings[li][j], rings[li + 1][j], rings[li + 1][i]]
                # outward = away from the nearest spine point
                mx = sum(p[0] for p in q) / 4
                my = sum(p[1] for p in q) / 4
                lx, ly = rot((mx, my), -rest)
                sx = min(max(lx, 0.0), FLIP_D)
                spine = rot((sx, 0.0), rest)
                mb.face(q, lcols[li], away=(spine[0], spine[1], (q[0][2] + q[2][2]) / 2))
        mb.face(rings[-1], WHITE, hint=UP)
        lathe(mb, 0, 0, [(0.5, 0.98), (0.5, 1.08), (0.36, 1.14)], 12, [CHROME, CHROME_HI], cap_top=CHROME_HI)
        names["move"].append(mb.build("FLIP_SumoPinballFlipper_%d" % (k + 1), loc=(pv[0], pv[1], 0.0), parent=root).name)
        # its warning strip along the top (glows before each flick)
        mb = MB()
        def S_(x, y):
            p = rot((x, y), rest)
            return (p[0], p[1], 0.995)
        mb.face([S_(1.25, -0.22), S_(5.9, -0.14), S_(5.9, 0.14), S_(1.25, 0.22)], N_LAMP, hint=UP)
        names["move"].append(mb.build("FLIPGLOW_SumoPinballFlipper_%d" % (k + 1), loc=(pv[0], pv[1], 0.0), parent=root).name)
        tip_len = FLIP_D + FLIP_R2 * 0.5
        rp = rot((tip_len, 0), rest)
        sp = rot((tip_len, 0), swung)
        mk("MK_FLIPREST_%d" % (k + 1), (pv[0] + rp[0], pv[1] + rp[1], 0.5), parent=root)
        mk("MK_FLIPTIP_%d" % (k + 1), (pv[0] + sp[0], pv[1] + sp[1], 0.5), parent=root)

# ---------------------------------------------------------------- the table body below the playfield
def build_cabinet(root, names):
    U = 1.08
    out = offset_loop(HEX, U)
    bot = offset_loop(HEX, 0.4)
    mb = MB()
    nmb = MB()
    mb.face([(x, y, -0.3) for x, y in out], GRAPHITE, hint=UP)          # closes the rails' open undersides from below
    bands = [(-0.3, -0.55, CHROME_MID, False), (-0.55, -1.25, BLACK, False), (-1.25, -1.45, N_PINK, True), (-1.45, -1.85, BLACK, False),
             (-1.85, -1.95, N_CYAN, True), (-1.95, -2.7, BLACK, False)]
    for i in range(6):
        j = (i + 1) % 6
        a, b = out[i], out[j]
        for z0, z1, c, glow in bands:
            (nmb if glow else mb).face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], c, away=(0, 0, (z0 + z1) / 2))
        mb.face([(a[0], a[1], -2.7), (b[0], b[1], -2.7), (bot[j][0], bot[j][1], -3.1), (bot[i][0], bot[i][1], -3.1)], GRAPHITE, away=(0, 0, 0))
    mb.face([(x, y, -3.1) for x, y in bot], GRAPHITE, hint=DOWN)
    # coin door on the front (side facing -Y: between vertices 4 and 5)
    a, b = out[4], out[5]
    ln = math.hypot(b[0] - a[0], b[1] - a[1])
    t = ((b[0] - a[0]) / ln, (b[1] - a[1]) / ln)
    nrm = (t[1], -t[0])
    mid = lerp2(a, b, 0.5)
    def F(tt, u, zz):
        return (mid[0] + t[0] * tt + nrm[0] * u, mid[1] + t[1] * tt + nrm[1] * u, zz)
    def fbox(t0, t1, u0, u1, z0, z1, col, m=mb):
        c = F((t0 + t1) / 2, (u0 + u1) / 2, (z0 + z1) / 2)
        m.face([F(t0, u1, z0), F(t1, u1, z0), F(t1, u1, z1), F(t0, u1, z1)], col, away=c)
        m.face([F(t0, u0, z1), F(t1, u0, z1), F(t1, u1, z1), F(t0, u1, z1)], col, away=c)
        m.face([F(t0, u0, z0), F(t1, u0, z0), F(t1, u1, z0), F(t0, u1, z0)], col, away=c)
        m.face([F(t0, u0, z0), F(t0, u1, z0), F(t0, u1, z1), F(t0, u0, z1)], col, away=c)
        m.face([F(t1, u0, z0), F(t1, u1, z0), F(t1, u1, z1), F(t1, u0, z1)], col, away=c)
    fbox(-2.2, 2.2, 0.0, 0.08, -2.55, -0.75, CHROME_LO)
    for s in (-1, 1):
        fbox(s * 1.0 - 0.45, s * 1.0 + 0.45, 0.08, 0.16, -1.45, -0.95, INK)
        fbox(s * 1.0 - 0.28, s * 1.0 + 0.28, 0.16, 0.2, -1.36, -1.04, N_ORANGE, m=nmb)
    fbox(-1.6, 1.6, 0.08, 0.14, -2.35, -1.8, DARKSTEEL)
    names["deco"].append(mb.build("DECO_SumoPinball_cabinet", parent=root).name)
    names["deco"].append(nmb.build("DECO_SumoPinball_neon_cabinet", parent=root).name)
    # legs at the six corners down to the carpet, levelers at the feet
    mb = MB()
    for k in range(6):
        v = bot[k]
        d = math.hypot(*v)
        c = (v[0] * (d - 2.2) / d, v[1] * (d - 2.2) / d)
        ang = 60 * k
        obox(mb, c[0], c[1], ang, 1.1, 1.1, -3.6, -3.1, CHROME_LO, skip=("top",))      # bracket
        rings = []
        for hw, zz in ((0.8, -3.6), (0.62, -29.0)):
            rings.append([(c[0] + x, c[1] + y, zz) for x, y in [rot(p, ang) for p in ((hw, -hw), (hw, hw), (-hw, hw), (-hw, -hw))]])
        loft_out(mb, rings, [CHROME])
        lathe(mb, c[0], c[1], [(1.0, -30.0), (1.0, -29.45), (0.25, -29.4), (0.25, -29.0)], 12, [CHROME_LO, CHROME_LO, STEEL_DK])
        mb.face([(c[0] + x, c[1] + y, -29.0) for x, y in [rot(p, ang) for p in ((0.62, -0.62), (0.62, 0.62), (-0.62, 0.62), (-0.62, -0.62))]], CHROME_LO, hint=DOWN)
    names["deco"].append(mb.build("DECO_SumoPinball_legs", parent=root).name)

def build_ball_and_plunger(root, names):
    # The giant steel ball resting in a cup on a stand outside side 210 deg, a wireform ramp back to the cabinet, and
    # the plunger sticking out of the cabinet nearby.
    ang = 210.0
    a = math.radians(ang)
    u = (math.cos(a), math.sin(a))
    t = (-u[1], u[0])
    def W(r, tt, zz):
        return (u[0] * r + t[0] * tt, u[1] * r + t[1] * tt, zz)
    rc = APO + 16.0
    cup_z = -3.0
    ball_r = 4.0
    bz = cup_z + math.sqrt(ball_r ** 2 - 2.0 ** 2)
    c = W(rc, 0, 0)
    mb = MB()
    shades = [STEEL_DK, CHROME_LO, CHROME_MID, CHROME, CHROME, CHROME_HI, CHROME_HI, CHROME_HI, CHROME, CHROME_MID]
    sphere(mb, c[0], c[1], bz, ball_r, 20, 10, lambda k, i: shades[k] if not (k == 7 and i % 5 == 2) else WHITE)
    names["deco"].append(mb.build("DECO_SumoPinballBall", parent=root).name)
    mb = MB()
    lathe(mb, c[0], c[1], [(0.9, CARPET_Z), (0.9, cup_z - 1.4), (1.6, cup_z - 0.6), (2.3, cup_z - 0.25), (2.3, cup_z + 0.05), (2.0, cup_z + 0.15)],
          16, [CHROME_LO, CHROME, CHROME_MID, CHROME_HI, CHROME])
    lathe(mb, c[0], c[1], [(2.6, CARPET_Z), (2.6, CARPET_Z + 0.5), (0.9, CARPET_Z + 0.9)], 16, [STEEL_DK, CHROME_LO])
    # wireform ramp: two rails from the cup to the cabinet, ties every 2 m
    r0, r1 = rc - 2.2, APO + 1.2
    z0, z1 = cup_z + 0.1, -1.0
    for side in (-0.9, 0.9):
        n = 8
        for i in range(n):
            ta, tb = i / n, (i + 1) / n
            ra_, rb_ = r0 + (r1 - r0) * ta, r0 + (r1 - r0) * tb
            za, zb = z0 + (z1 - z0) * ta, z0 + (z1 - z0) * tb
            for (dy0, dz0), (dy1, dz1) in (((-0.1, -0.1), (0.1, -0.1)), ((0.1, -0.1), (0.1, 0.1)), ((0.1, 0.1), (-0.1, 0.1)), ((-0.1, 0.1), (-0.1, -0.1))):
                mb.face([W(ra_, side + dy0, za + dz0), W(rb_, side + dy0, zb + dz0), W(rb_, side + dy1, zb + dz1), W(ra_, side + dy1, za + dz1)],
                        CHROME_HI, away=W((ra_ + rb_) / 2, side, (za + zb) / 2))
    for i in range(1, 8):
        tt = i / 8
        rr = r0 + (r1 - r0) * tt
        zz = z0 + (z1 - z0) * tt - 0.22
        p = W(rr, 0, 0)
        obox(mb, p[0], p[1], ang, 0.08, 1.0, zz - 0.12, zz, CHROME_LO)
    # plunger: rod, spring, red knob, out of the cabinet near vertex 4 side
    tp = -7.0
    pr0, pr1 = APO + 1.08, APO + 6.5
    zr = -1.3
    for (dy0, dz0), (dy1, dz1) in (((-0.22, -0.22), (0.22, -0.22)), ((0.22, -0.22), (0.22, 0.22)), ((0.22, 0.22), (-0.22, 0.22)), ((-0.22, 0.22), (-0.22, -0.22))):
        mb.face([W(pr0, tp + dy0, zr + dz0), W(pr1, tp + dy0, zr + dz0), W(pr1, tp + dy1, zr + dz1), W(pr0, tp + dy1, zr + dz1)], CHROME_HI,
                away=W((pr0 + pr1) / 2, tp, zr))
    obox(mb, W(APO + 1.6, tp, 0)[0], W(APO + 1.6, tp, 0)[1], ang, 0.5, 0.9, zr - 0.9, zr + 0.9, CHROME_LO, skip=("-x",))  # escutcheon plate
    for i in range(7):
        rr = APO + 2.4 + i * 0.42
        p = W(rr, tp, 0)
        obox(mb, p[0], p[1], ang, 0.07, 0.42, zr - 0.42 + 0.004 * i, zr + 0.42 - 0.004 * i, CHROME)
    knob = W(pr1 + 0.6, tp, 0)
    sphere(mb, knob[0], knob[1], zr, 0.85, 12, 6, lambda k, i: RED if k > 1 else "a82a22")
    names["deco"].append(mb.build("DECO_SumoPinball_ballstand", parent=root).name)

# ---------------------------------------------------------------- the backglass
BG_Y0, BG_Y1 = 35.0, 37.0
BG_X = 20.0
BG_Z0, BG_Z1 = -2.0, 23.0

def build_backglass(root, names):
    mb = MB()          # the box and frame (palette)
    nmb = MB()         # glowing art
    y0, y1 = BG_Y0, BG_Y1
    x0, x1, z0, z1 = -BG_X, BG_X, BG_Z0, BG_Z1
    FRONT = (0, -1, 0)
    # back, sides, top, bottom
    mb.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], BLACK, hint=(0, 1, 0))
    mb.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], PURPLE, hint=(-1, 0, 0))
    mb.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], PURPLE, hint=(1, 0, 0))
    mb.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], BLACK, hint=UP)
    mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], BLACK, hint=DOWN)
    # front frame with two windows: the art (translite) and the DMD in the speaker panel
    AW = (-18.4, 18.4, 5.2, 21.4)
    DW = (-8.4, 8.4, 0.0, 3.6)
    # front plane pieces (rectangles round the windows)
    def fr(xa, xb, za, zb, col=BLACK):
        mb.face([(xa, y0, za), (xb, y0, za), (xb, y0, zb), (xa, y0, zb)], col, hint=FRONT)
    fr(x0, x1, AW[3], z1)                       # top border
    fr(x0, AW[0], AW[2], AW[3]); fr(AW[1], x1, AW[2], AW[3])
    fr(x0, x1, DW[3], AW[2], GRAPHITE)          # band between windows (speaker panel top)
    fr(x0, DW[0], DW[2], DW[3], GRAPHITE); fr(DW[1], x1, DW[2], DW[3], GRAPHITE)
    fr(x0, x1, z0, DW[2], GRAPHITE)
    # window reveals (recessed 0.25) and their back panels
    def window(w, depth, back_col, glow_back=False):
        xa, xb, za, zb = w
        yb = y0 + depth
        for (p, q, nrm) in ((((xa, za), (xb, za)), None, (0, 0, 1)), (((xb, za), (xb, zb)), None, (-1, 0, 0)),
                             (((xb, zb), (xa, zb)), None, (0, 0, -1)), (((xa, zb), (xa, za)), None, (1, 0, 0))):
            (pa, pb) = p
            mb.face([(pa[0], y0, pa[1]), (pb[0], y0, pb[1]), (pb[0], yb, pb[1]), (pa[0], yb, pa[1])], CHROME_MID, hint=nrm)
        return yb
    yb_art = window(AW, 0.3, PURPLE)
    yb_dmd = window(DW, 0.35, INK)
    # art panel: a starburst partition round (0, 13)
    cx, cz = 0.0, 13.6
    border = []
    xa, xb, za, zb = AW
    for i in range(8):
        border.append((xa + (xb - xa) * i / 8, za))
    for i in range(4):
        border.append((xb, za + (zb - za) * i / 4))
    for i in range(8):
        border.append((xb - (xb - xa) * i / 8, zb))
    for i in range(4):
        border.append((xa, zb - (zb - za) * i / 4))
    for i in range(len(border)):
        p, q = border[i], border[(i + 1) % len(border)]
        mb.face([(cx, yb_art, cz), (p[0], yb_art, p[1]), (q[0], yb_art, q[1])], N_VIOLET if i % 2 == 0 else PURPLE, hint=FRONT)
    # DMD back
    xa, xb, za, zb = DW
    mb.face([(xa, yb_dmd, za), (xb, yb_dmd, za), (xb, yb_dmd, zb), (xa, yb_dmd, zb)], INK, hint=FRONT)
    # speakers either side of the DMD: grilles protruding from the frame (their backs against it skipped)
    for sx in (-13.2, 13.2):
        n = 16
        ring_o = [(sx + 2.0 * math.cos(2 * math.pi * i / n), 1.8 + 2.0 * math.sin(2 * math.pi * i / n)) for i in range(n)]
        ring_i = [(sx + 1.6 * math.cos(2 * math.pi * i / n), 1.8 + 1.6 * math.sin(2 * math.pi * i / n)) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            mb.face([(ring_o[i][0], y0, ring_o[i][1]), (ring_o[j][0], y0, ring_o[j][1]), (ring_o[j][0], y0 - 0.2, ring_o[j][1]), (ring_o[i][0], y0 - 0.2, ring_o[i][1])],
                    CHROME, away=(sx, y0 - 0.1, 1.8))
            mb.face([(ring_o[i][0], y0 - 0.2, ring_o[i][1]), (ring_o[j][0], y0 - 0.2, ring_o[j][1]), (ring_i[j][0], y0 - 0.2, ring_i[j][1]), (ring_i[i][0], y0 - 0.2, ring_i[i][1])],
                    CHROME_HI, hint=FRONT)
        mb.face([(p[0], y0 - 0.12, p[1]) for p in ring_i], DARKSTEEL, hint=FRONT)
        for i in range(n):
            j = (i + 1) % n
            mb.face([(ring_i[i][0], y0 - 0.2, ring_i[i][1]), (ring_i[j][0], y0 - 0.2, ring_i[j][1]), (ring_i[j][0], y0 - 0.12, ring_i[j][1]), (ring_i[i][0], y0 - 0.12, ring_i[i][1])],
                    GRAPHITE, hint=(sx - (ring_i[i][0] + ring_i[j][0]) / 2, 0, 1.8 - (ring_i[i][1] + ring_i[j][1]) / 2))
        for rr in (1.1, 0.6):
            ring = [(sx + rr * math.cos(2 * math.pi * i / n), 1.8 + rr * math.sin(2 * math.pi * i / n)) for i in range(n)]
            ring2 = [(sx + (rr - 0.12) * math.cos(2 * math.pi * i / n), 1.8 + (rr - 0.12) * math.sin(2 * math.pi * i / n)) for i in range(n)]
            for i in range(n):
                j = (i + 1) % n
                mb.face([(ring[i][0], y0 - 0.14, ring[i][1]), (ring[j][0], y0 - 0.14, ring[j][1]), (ring2[j][0], y0 - 0.14, ring2[j][1]), (ring2[i][0], y0 - 0.14, ring2[i][1])],
                        GRAPHITE, hint=FRONT)
    # chrome trim along the front edges (protruding strips, their backs skipped)
    for (xa_, xb_, za_, zb_) in ((x0, x1, z1 - 0.35, z1), (x0, x1, z0, z0 + 0.35), (x0, x0 + 0.35, z0 + 0.35, z1 - 0.35), (x1 - 0.35, x1, z0 + 0.35, z1 - 0.35)):
        c = ((xa_ + xb_) / 2, y0 - 0.06, (za_ + zb_) / 2)
        mb.face([(xa_, y0 - 0.12, za_), (xb_, y0 - 0.12, za_), (xb_, y0 - 0.12, zb_), (xa_, y0 - 0.12, zb_)], CHROME_HI, hint=FRONT)
        if xb_ - xa_ > 1.0:      # the side strips abut the top and bottom ones: no ends there
            mb.face([(xa_, y0, za_), (xb_, y0, za_), (xb_, y0 - 0.12, za_), (xa_, y0 - 0.12, za_)], CHROME, away=c)
            mb.face([(xa_, y0, zb_), (xb_, y0, zb_), (xb_, y0 - 0.12, zb_), (xa_, y0 - 0.12, zb_)], CHROME, away=c)
        mb.face([(xa_, y0, za_), (xa_, y0, zb_), (xa_, y0 - 0.12, zb_), (xa_, y0 - 0.12, za_)], CHROME, away=c)
        mb.face([(xb_, y0, za_), (xb_, y0, zb_), (xb_, y0 - 0.12, zb_), (xb_, y0 - 0.12, za_)], CHROME, away=c)
    names["deco"].append(mb.build("DECO_SumoPinballBackglass", parent=root).name)

    # glowing art: DEV / LANGIRT in pink with a cyan drop shadow, stars, a pixel car and a ball
    yA = yb_art - 0.06       # shadow layer
    yB = yb_art - 0.12       # face layer
    def text_at(s, px, zt, col, yy, dx=0.0, dz=0.0):
        w = text_width(s, px)
        pixel_text(nmb, s, (-w / 2 + dx, yy, zt + dz), (1, 0, 0), (0, 0, -1), px, col, FRONT)
    text_at("DEV", 0.62, 20.9, N_CYAN, yA, 0.2, -0.2)
    text_at("DEV", 0.62, 20.9, N_LAMP, yB)
    text_at("LANGIRT", 0.82, 16.2, N_CYAN, yA, 0.3, -0.3)
    text_at("LANGIRT", 0.82, 16.2, N_PINK, yB)
    car = ["00011111100000",
           "00110000110000",
           "01100000011000",
           "11111111111111",
           "11111111111111",
           "01110000001110",
           "00100000000100"]
    pixel_rows(car, (-16.6, yB, 9.6), (1, 0, 0), (0, 0, -1), 0.55, nmb, N_CYAN, FRONT)
    ball = ["0011100", "0111110", "1111111", "1111111", "1111111", "0111110", "0011100"]
    pixel_rows(ball, (11.6, yB, 9.4), (1, 0, 0), (0, 0, -1), 0.55, nmb, N_WARM, FRONT)
    for (sx, sz, rr) in ((-4.8, 7.6, 1.0), (0.0, 6.9, 1.3), (4.8, 7.6, 1.0), (-15.2, 19.8, 0.8), (15.2, 19.8, 0.8)):
        star(nmb, sx, sz, yB, rr, rr * 0.42, N_LAMP, a0=90.0, normal=FRONT, plane="xz")
    names["deco"].append(nmb.build("DECO_SumoPinball_neon_backglass", parent=root).name)

    # DMD pages (shown in turn): JACKPOT, and the score
    for page, s, yy in (("a", "JACKPOT", yb_dmd - 0.05), ("b", "2500000", yb_dmd - 0.09)):
        dm = MB()
        px = 0.36
        w = text_width(s, px)
        pixel_text(dm, s, (-w / 2, yy, 3.06), (1, 0, 0), (0, 0, -1), px, N_ORANGE, FRONT)
        names["move"].append(dm.build("DMD_SumoPinball_%s" % page, parent=root).name)
    # chase bulbs round the art window, two alternating groups
    groups = {"a": MB(), "b": MB()}
    idx = 0
    xa, xb, za, zb = AW
    pts = []
    for i in range(16):
        pts.append((xa + (xb - xa) * (i + 0.5) / 16, zb + 0.75))
        pts.append((xa + (xb - xa) * (i + 0.5) / 16, za - 0.75))
    for i in range(8):
        pts.append((xa - 0.75, za + (zb - za) * (i + 0.5) / 8))
        pts.append((xb + 0.75, za + (zb - za) * (i + 0.5) / 8))
    pts.sort(key=lambda p: math.atan2(p[1] - 13.3, p[0]))
    for i, (bx, bz) in enumerate(pts):
        g = groups["a" if i % 2 == 0 else "b"]
        c = (bx, y0 - 0.15, bz)
        hs = 0.3
        g.face([(bx - hs, y0 - 0.3, bz - hs), (bx + hs, y0 - 0.3, bz - hs), (bx + hs, y0 - 0.3, bz + hs), (bx - hs, y0 - 0.3, bz + hs)], N_WARM, hint=FRONT)
        for (p, q) in (((bx - hs, bz - hs), (bx + hs, bz - hs)), ((bx + hs, bz - hs), (bx + hs, bz + hs)), ((bx + hs, bz + hs), (bx - hs, bz + hs)), ((bx - hs, bz + hs), (bx - hs, bz - hs))):
            g.face([(p[0], y0, p[1]), (q[0], y0, q[1]), (q[0], y0 - 0.3, q[1]), (p[0], y0 - 0.3, p[1])], N_LAMP, away=c)
    for k, g in groups.items():
        names["move"].append(g.build("BULB_SumoPinball_%s" % k, parent=root).name)
    # the stand under it, down to the carpet
    mb = MB()
    obox(mb, 0, (y0 + y1) / 2, 0, 11.0, 0.7, CARPET_Z, BG_Z0, BLACK, skip=("top", "bottom"))
    for sx in (-10.0, 10.0):
        obox(mb, sx, (y0 + y1) / 2 - 0.85, 0, 0.6, 0.12, CARPET_Z + 2.0, BG_Z0 - 1.5, CHROME_MID, skip=("+y",))
    lathe(mb, 0, (y0 + y1) / 2, [(13.0, CARPET_Z), (13.0, CARPET_Z + 0.6), (11.8, CARPET_Z + 1.2)], 8, [STEEL_DK, BLACK], cap_top=BLACK)
    names["deco"].append(mb.build("DECO_SumoPinball_backglass_stand", parent=root).name)

# ---------------------------------------------------------------- the arcade below and around
def build_carpet(root, names, rnd):
    mb = MB()
    Rc = 150.0
    n = 48
    mb.face([(Rc * math.cos(2 * math.pi * i / n), Rc * math.sin(2 * math.pi * i / n), CARPET_Z) for i in range(n)], CARPET, hint=UP)
    # a collider too: nothing that falls past the kill height falls on for ever
    names["solid"].append(mb.build("SOLID_SumoPinball_env_carpet", parent=root).name)
    # cosmic carpet confetti (+0.04: big floor far from the camera), on a jittered grid, never two touching
    nm = MB()
    cols = [N_PINK, N_CYAN, N_LAMP, N_PURPLE, N_BLUE]
    # Keep the arcade floor atmospheric; the closer pinball table and marquee carry the detail.
    step = 9.5
    z = CARPET_Z + 0.04
    cnt = 0
    for gx in range(-21, 22):
        for gy in range(-21, 22):
            x = gx * step + rnd.uniform(-1.3, 1.3)
            y = gy * step + rnd.uniform(-1.3, 1.3)
            if math.hypot(x, y) > Rc - 6:
                continue
            col = cols[rnd.randrange(len(cols))]
            kind = rnd.randrange(4)
            a = rnd.uniform(0, 2 * math.pi)
            s = rnd.uniform(1.0, 1.45)
            def Wp(px_, py_):
                return (x + px_ * math.cos(a) - py_ * math.sin(a), y + px_ * math.sin(a) + py_ * math.cos(a), z)
            if kind == 0:     # triangle
                nm.face([Wp(0, s), Wp(-s * 0.87, -s * 0.5), Wp(s * 0.87, -s * 0.5)], col, hint=UP)
            elif kind == 1:   # zig-zag (3 quads)
                g = 0.8 * s
                for k in range(3):
                    x0 = -1.5 * g + k * g
                    yy = 0.35 * s if k % 2 == 0 else -0.35 * s
                    nm.face([Wp(x0, -yy - 0.18 * s), Wp(x0 + g, yy - 0.18 * s), Wp(x0 + g, yy + 0.18 * s), Wp(x0, -yy + 0.18 * s)], col, hint=UP)
            elif kind == 2:   # ring arc
                for k in range(5):
                    a0_, a1_ = math.pi * k / 5, math.pi * (k + 1) / 5
                    nm.face([Wp(s * math.cos(a0_), s * math.sin(a0_)), Wp(s * 1.35 * math.cos(a0_), s * 1.35 * math.sin(a0_)),
                             Wp(s * 1.35 * math.cos(a1_), s * 1.35 * math.sin(a1_)), Wp(s * math.cos(a1_), s * math.sin(a1_))], col, hint=UP)
            else:             # dot
                nm.face([Wp(0.6 * s * math.cos(2 * math.pi * k / 6), 0.6 * s * math.sin(2 * math.pi * k / 6)) for k in range(6)], col, hint=UP)
            cnt += 1
    names["deco"].append(nm.build("DECO_SumoPinball_neon_carpet", parent=root).name)

class Frame:
    """Local frame of a machine standing on the carpet: x across, y depth (front = -y, toward the table), z up."""
    def __init__(self, cx, cy, face_deg, s=1.0):
        self.c = (cx, cy)
        self.a = math.radians(face_deg)
        self.s = s
    def __call__(self, x, y, z):
        ca, sa = math.cos(self.a), math.sin(self.a)
        return (self.c[0] + (x * ca - y * sa) * self.s, self.c[1] + (x * sa + y * ca) * self.s, CARPET_Z + z * self.s)
    def dir(self, x, y, z):
        ca, sa = math.cos(self.a), math.sin(self.a)
        return (x * ca - y * sa, x * sa + y * ca, z)

def fbox_local(mb, F, x0, x1, y0, y1, z0, z1, col, skip=(), cols=None):
    c = F((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    cols = cols or {}
    faces = {
        "top": [F(x0, y0, z1), F(x1, y0, z1), F(x1, y1, z1), F(x0, y1, z1)],
        "bottom": [F(x0, y0, z0), F(x1, y0, z0), F(x1, y1, z0), F(x0, y1, z0)],
        "-y": [F(x0, y0, z0), F(x1, y0, z0), F(x1, y0, z1), F(x0, y0, z1)],
        "+y": [F(x0, y1, z0), F(x1, y1, z0), F(x1, y1, z1), F(x0, y1, z1)],
        "-x": [F(x0, y0, z0), F(x0, y1, z0), F(x0, y1, z1), F(x0, y0, z1)],
        "+x": [F(x1, y0, z0), F(x1, y1, z0), F(x1, y1, z1), F(x1, y0, z1)],
    }
    for k, pts in faces.items():
        if k in skip:
            continue
        mb.face(pts, cols.get(k, col), away=c)

def extrude_yz(mb, F, poly, x0, x1, col, skip_edges=(), edge_cols=None, cap_col=None):
    """A convex profile in (y, z) extruded along x from x0 to x1. skip_edges: indices of profile edges left open."""
    n = len(poly)
    cy = sum(p[0] for p in poly) / n
    cz = sum(p[1] for p in poly) / n
    for i in range(n):
        if i in skip_edges:
            continue
        j = (i + 1) % n
        (ya, za), (yb, zb) = poly[i], poly[j]
        mb.face([F(x0, ya, za), F(x1, ya, za), F(x1, yb, zb), F(x0, yb, zb)], (edge_cols or {}).get(i, col), away=F((x0 + x1) / 2, cy, cz))
    mb.face([F(x0, y, z) for y, z in poly], cap_col or col, away=F((x0 + x1) / 2, cy, cz))
    mb.face([F(x1, y, z) for y, z in poly], cap_col or col, away=F((x0 + x1) / 2, cy, cz))

def upright(mb, nm, F, body, side, screen, marquee):
    # An upright arcade cabinet, 1 unit = 1 m before the frame's scale. W 0.72, D 0.86, H 1.86.
    w = 0.36
    D, H = 0.86, 1.86
    A_ = [(0.1, 0.0), (D, 0.0), (D, 0.8), (0.1, 0.8)]                 # lower body
    B_ = [(-0.22, 0.8), (D, 0.8), (D, 0.94), (-0.22, 0.94)]           # control deck
    C_ = [(0.04, 0.94), (D, 0.94), (D, 1.58), (0.28, 1.58)]           # screen section (front leans back)
    E_ = [(0.0, 1.58), (D, 1.58), (D, H), (0.0, H)]                   # marquee box
    extrude_yz(mb, F, A_, -w, w, body, skip_edges=(0, 2), cap_col=side, edge_cols={3: body})
    extrude_yz(mb, F, B_, -w - 0.02, w + 0.02, INK, cap_col=GRAPHITE, edge_cols={2: INK, 3: GRAPHITE})
    extrude_yz(mb, F, C_, -w, w, BLACK, skip_edges=(0, 2), cap_col=side)
    extrude_yz(mb, F, E_, -w - 0.02, w + 0.02, BLACK, cap_col=side)
    # screen (glow) just in front of the slanted face, inset
    def on_c(t, u, off):
        y = 0.04 + (0.28 - 0.04) * u
        z = 0.94 + (1.58 - 0.94) * u
        ny, nz = -(1.58 - 0.94), (0.28 - 0.04)
        l = math.hypot(ny, nz)
        return F(t, y + ny / l * off, z + nz / l * off)
    nm.face([on_c(-0.28, 0.1, 0.01), on_c(0.28, 0.1, 0.01), on_c(0.28, 0.9, 0.01), on_c(-0.28, 0.9, 0.01)], screen, away=F(0, 0.6, 1.2))
    nm.face([F(-0.33, -0.01, 1.62), F(0.33, -0.01, 1.62), F(0.33, -0.01, 1.82), F(-0.33, -0.01, 1.82)], marquee, away=F(0, 0.5, 1.7))
    # coin door lights
    for x in (-0.07, 0.07):
        nm.face([F(x - 0.03, 0.09, 0.42), F(x + 0.03, 0.09, 0.42), F(x + 0.03, 0.09, 0.5), F(x - 0.03, 0.09, 0.5)], N_ORANGE, away=F(0, 0.5, 0.45))
    # joystick and buttons on the deck (bottoms skipped)
    stick = F(-0.16, 0.0, 0.94)
    fbox_local(mb, F, -0.175, -0.145, -0.015, 0.015, 0.94, 1.04, CHROME_MID, skip=("bottom", "top"))
    fbox_local(mb, F, -0.2, -0.12, -0.04, 0.04, 1.04, 1.1, RED, skip=())
    for i, c in enumerate((RED, YELLOW, BLUE)):
        fbox_local(nm, F, 0.02 + 0.08 * i, 0.07 + 0.08 * i, -0.06, -0.01, 0.94, 0.965, c, skip=("bottom",))

def pinball_machine(mb, nm, F, body, art, back_art):
    # Another giant pinball: legs, a long body, the playfield art glowing, a backbox. W 0.74, L 1.38.
    w, L = 0.37, 1.38
    for x in (-w + 0.04, w - 0.04):
        for y in (0.06, L - 0.06):
            fbox_local(mb, F, x - 0.03, x + 0.03, y - 0.03, y + 0.03, 0.0, 0.62, CHROME, skip=("bottom", "top"))
    fbox_local(mb, F, -w, w, 0.0, L, 0.62, 0.9, body, skip=("top",), cols={"-y": GRAPHITE})
    # top: glass over the glowing playfield (the playfield is the glow face, a rail band round it)
    fbox_local(mb, F, -w, w, 0.0, 0.08, 0.9, 0.93, CHROME, skip=("bottom",))
    fbox_local(mb, F, -w, w, L - 0.08, L, 0.9, 0.93, CHROME, skip=("bottom",))
    fbox_local(mb, F, -w, -w + 0.04, 0.08, L - 0.08, 0.9, 0.93, CHROME, skip=("bottom", "-y", "+y"))
    fbox_local(mb, F, w - 0.04, w, 0.08, L - 0.08, 0.9, 0.93, CHROME, skip=("bottom", "-y", "+y"))
    nm.face([F(-w + 0.04, 0.08, 0.9), F(w - 0.04, 0.08, 0.9), F(w - 0.04, L - 0.08, 0.9), F(-w + 0.04, L - 0.08, 0.9)], art, hint=UP)
    fbox_local(mb, F, -0.34, 0.34, L - 0.2, L, 0.93, 1.72, BLACK, skip=("bottom",))
    nm.face([F(-0.3, L - 0.21, 1.02), F(0.3, L - 0.21, 1.02), F(0.3, L - 0.21, 1.66), F(-0.3, L - 0.21, 1.66)], back_art, away=F(0, L, 1.3))

def claw_machine(mb, nm, F):
    # A claw crane: a base, four corner posts, prizes heaped inside, the claw on its gantry, a glowing top.
    w = 0.42
    fbox_local(mb, F, -w, w, -w, w, 0.0, 0.8, "a82a22", skip=("bottom",), cols={"top": GRAPHITE})
    for x in (-w, w - 0.05):
        for y in (-w, w - 0.05):
            fbox_local(mb, F, x, x + 0.05, y, y + 0.05, 0.8, 1.7, CHROME, skip=("bottom", "top"))
    fbox_local(mb, F, -w, w, -w, w, 1.7, 1.86, "a82a22", skip=())
    nm.face([F(-w + 0.02, -w - 0.01, 1.72), F(w - 0.02, -w - 0.01, 1.72), F(w - 0.02, -w - 0.01, 1.84), F(-w + 0.02, -w - 0.01, 1.84)], N_PINK, away=F(0, 0, 1.78))
    rnd = random.Random(5)
    cols = ["f0b8c0", "ffd933", "1f66d9", "e63c32", "8fb4d9", "ff8a1f"]
    for i in range(14):
        x, y = rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3)
        r = rnd.uniform(0.07, 0.1)
        sphere(mb, F(x, y, 0)[0], F(x, y, 0)[1], CARPET_Z + (0.8 + r * 0.9 + 0.003 * i) * F.s, r * F.s, 8, 4, lambda k, j, c=cols[i % 6]: c)
    fbox_local(mb, F, -0.01, 0.01, -0.01, 0.01, 1.35, 1.7, CHROME_MID, skip=("top", "bottom"))
    for k in range(3):
        a = 2 * math.pi * k / 3
        fbox_local(mb, F, 0.05 * math.cos(a) - 0.008, 0.05 * math.cos(a) + 0.008, 0.05 * math.sin(a) - 0.008, 0.05 * math.sin(a) + 0.008, 1.2, 1.35, CHROME, skip=("top",))
    fbox_local(mb, F, -0.06, 0.06, -0.06, 0.06, 1.35, 1.4, CHROME_LO, skip=("bottom",))

def build_machines(root, names, rnd):
    mb, nm = MB(), MB()
    S_ = 32.0
    # (angle deg round the table, distance, kind, colours)
    spots = [
        (-100, 92, "upright", ("1f47b8", "1f47b8", N_CYAN, N_PINK)),
        (-70, 102, "upright", ("a82a22", "d91f1f", N_LAMP, N_ORANGE)),
        (-38, 96, "pinball", ("40335a", N_VIOLET, N_PINK)),
        (-5, 104, "upright", ("266b33", "4aa58e", N_PURPLE, N_CYAN)),
        (30, 95, "claw", None),
        (140, 96, "upright", ("c99a12", "d9ad33", N_BLUE, N_PINK)),
        (170, 103, "pinball", ("14123a", N_CYAN, N_LAMP)),
        (205, 94, "upright", ("5a4a7a", "40335a", N_PINK, N_CYAN)),
        (236, 104, "upright", ("29292e", "2a2a2e", N_ORANGE, N_LAMP)),
    ]
    for ang, dist, kind, cols in spots:
        a = math.radians(ang)
        cx, cy = dist * math.cos(a), dist * math.sin(a)
        # face the table: the frame's -y points at the centre
        face = math.degrees(math.atan2(-cy, -cx)) + 90.0
        F = Frame(cx, cy, face, S_)
        if kind == "upright":
            upright(mb, nm, F, cols[0], cols[1], cols[2], cols[3])
        elif kind == "pinball":
            pinball_machine(mb, nm, F, cols[0], cols[1], cols[2])
        else:
            claw_machine(mb, nm, F)
    names["deco"].append(mb.build("DECO_SumoPinball_env_machines", parent=root).name)
    names["deco"].append(nm.build("DECO_SumoPinball_neon_machines", parent=root).name)

def build_walls(root, names):
    # The arcade's walls far round (dark, two neon tubes), and two signs hung in front of them: OYUN SALONU behind the
    # backglass, TILT opposite.
    mb, nm = MB(), MB()
    n, Rw = 24, 148.0
    zb, zt = CARPET_Z, CARPET_Z + 120.0
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        p, q = (Rw * math.cos(a0), Rw * math.sin(a0)), (Rw * math.cos(a1), Rw * math.sin(a1))
        bands = [(zb, zb + 6.0, "29292e"), (zb + 6.0, zb + 9.0, None), (zb + 9.0, zb + 54.0, "24204f"), (zb + 54.0, zb + 56.0, None), (zb + 56.0, zt, "14123a")]
        for z0, z1, c in bands:
            if c is None:
                continue
            mb.face([(p[0], p[1], z0), (q[0], q[1], z0), (q[0], q[1], z1), (p[0], p[1], z1)], c, hint=(-(p[0] + q[0]), -(p[1] + q[1]), 0))
        for (z0, z1), c in (((zb + 6.0, zb + 9.0), N_PINK if i % 2 == 0 else N_CYAN), ((zb + 54.0, zb + 56.0), N_VIOLET)):
            nm.face([(p[0], p[1], z0), (q[0], q[1], z0), (q[0], q[1], z1), (p[0], p[1], z1)], c, hint=(-(p[0] + q[0]), -(p[1] + q[1]), 0))
    def sign(text, ang, rr, px, zc, col, shadow):
        a = math.radians(ang)
        cx, cy = rr * math.cos(a), rr * math.sin(a)
        inward = (-math.cos(a), -math.sin(a))
        right = (-inward[1], inward[0])         # reading left to right seen from the table
        w = text_width(text, px) + 4 * px
        h = 7 * px + 4 * px
        def W(u, v, d):
            return (cx + right[0] * u + inward[0] * d, cy + right[1] * u + inward[1] * d, zc + v)
        c = W(0, 0, -0.6)
        for (u0, v0), (u1, v1) in ((((-w / 2, -h / 2), (w / 2, -h / 2))), (((w / 2, -h / 2), (w / 2, h / 2))), (((w / 2, h / 2), (-w / 2, h / 2))), (((-w / 2, h / 2), (-w / 2, -h / 2)))):
            mb.face([W(u0, v0, 0), W(u1, v1, 0), W(u1, v1, -1.2), W(u0, v0, -1.2)], "1c1c1e", away=c)
        mb.face([W(-w / 2, -h / 2, 0), W(w / 2, -h / 2, 0), W(w / 2, h / 2, 0), W(-w / 2, h / 2, 0)], "1c1c1e", hint=(inward[0], inward[1], 0))
        mb.face([W(-w / 2, -h / 2, -1.2), W(w / 2, -h / 2, -1.2), W(w / 2, h / 2, -1.2), W(-w / 2, h / 2, -1.2)], "1c1c1e", hint=(-inward[0], -inward[1], 0))
        tw = text_width(text, px)
        for layer, (dd, col_, du, dv) in enumerate(((0.15, shadow, px * 0.35, -px * 0.35), (0.3, col, 0.0, 0.0))):
            o = W(-tw / 2 + du, 3.5 * px + dv, dd)
            pixel_text(nm, text, o, (right[0], right[1], 0), (0, 0, -1), px, col_, (inward[0], inward[1], 0))
        # hanging cables
        for u in (-w / 2 + 2 * px, w / 2 - 2 * px):
            p0 = W(u, h / 2, -0.6)
            obox(mb, p0[0], p0[1], ang, 0.12, 0.12, p0[2], zt, "8f979f", skip=("top", "bottom"))
    sign("OYUN SALONU", 90.0, 128.0, 1.5, CARPET_Z + 80.0, N_PINK, N_CYAN)
    sign("TILT", 270.0, 128.0, 2.2, CARPET_Z + 72.0, N_ORANGE, N_LAMP)
    names["deco"].append(mb.build("DECO_SumoPinball_env_walls", parent=root).name)
    names["deco"].append(nm.build("DECO_SumoPinball_neon_walls", parent=root).name)

# ---------------------------------------------------------------- main
def build():
    L.new_scene()
    rnd = random.Random(2402)
    root = mk("ARENA_02_pinball", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    names = {"road": [], "solid": [], "deco": [], "move": []}
    build_floor(root, names)
    build_hill(root, names)
    build_paint(root, names)
    build_inserts(root, names)
    build_rim(root, names)
    build_bumpers(root, names)
    build_flippers(root, names)
    build_cabinet(root, names)
    build_ball_and_plunger(root, names)
    build_backglass(root, names)
    build_carpet(root, names, rnd)
    build_machines(root, names, rnd)
    build_walls(root, names)
    spawns = S.ring_spawns(SP_RS, SP_TH, 0.3, SP_SH)
    S.markers(root, 1, spawns, hill=(0, 0, 0.6), hill_r=HILL_R)
    os.makedirs(os.path.dirname(BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=False)
    per, total = L.stats()
    # export (objects carry locations only: nothing to apply)
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = bpy.data.objects[names["road"][0]]
    bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={"EMPTY", "MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
    # dims of the plan's parts
    def dims(name):
        o = bpy.data.objects[name]
        vs = [o.matrix_world @ v.co for v in o.data.vertices]
        return [round(max(v[i] for v in vs) - min(v[i] for v in vs), 3) for i in range(3)]
    rep = {
        "fbx": FBX, "tris_total": total, "tris": per,
        "parts": {
            "SumoPinballBumper (3.5 dia x 1.6)": [dims("SOLID_SumoPinballBumper_1"), "cap", dims("CAP_SumoPinballBumperCap_1")],
            "SumoPinballFlipper (8 x 2 x 1)": "8.0 long, 2.0 wide (outline), 0.03-1.14 high",
            "SumoPinballBackglass (40 x 2 x 25)": dims("DECO_SumoPinballBackglass"),
            "SumoPinballRail (rim pieces)": dims("SOLID_SumoPinballRail_1_1"),
        },
        "spawns": spawns, "rmax": R, "hill": [0, 0, 0.6], "hill_r": HILL_R,
        "flip": {k: list(bpy.data.objects[k].location) for k in ("MK_FLIPREST_1", "MK_FLIPTIP_1", "MK_FLIPREST_2", "MK_FLIPTIP_2")},
    }
    json.dump(rep, open(REPORT, "w"), indent=1)
    print("TRIS", total)
    print("EXPORTED", FBX, os.path.getsize(FBX))

# ---------------------------------------------------------------- preview renders (small, CPU)
GLOW_KEYS = ("neon", "CAP_", "BULB_", "DMD_", "FLIPGLOW_")

def render(views=None):
    bpy.ops.wm.open_mainfile(filepath=BLEND)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 10
    try:
        sc.cycles.use_denoising = True
    except Exception:
        pass
    sc.render.resolution_x, sc.render.resolution_y = 512, 320
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("Arcade")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.08, 0.05, 0.14, 1.0)
    bg.inputs[1].default_value = 1.0
    sc.world = w
    base = bpy.data.materials["M_CityPalette"]
    glow = base.copy()
    glow.name = "M_Glow"
    nt = glow.node_tree
    bsdf = [n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"][0]
    tex = [n for n in nt.nodes if n.type == "TEX_IMAGE"][0]
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 2.5
    for o in bpy.data.objects:
        if o.type == "MESH" and any(k in o.name for k in GLOW_KEYS):
            o.data.materials[0] = glow
        if o.name.startswith("DMD_SumoPinball_b"):
            o.hide_render = True
    ld = bpy.data.lights.new("Sun", "SUN")
    ld.energy = 2.2
    sun = bpy.data.objects.new("Sun", ld)
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(35), 0, math.radians(-30))
    cd = bpy.data.cameras.new("Cam")
    cd.clip_end = 2000
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    all_views = {
        "overview": ((-12, -70, 48), (0, 4, -4), 24),
        "low": ((-30, -26, 5), (6, 8, 0.5), 22),
        "backglass": ((0, -2, 9), (0, 36, 10), 28),
        "flipper": ((30, -19, 7), (16, -2, 0.3), 26),
        "below": ((60, -95, -12), (0, 0, -18), 22),
        "far": ((0, -60, 20), (0, 120, 30), 22),
        "top": ((0, -8, 78), (0, 0, 0), 30),
        "ball": ((-14, -44, 3), (-33, -18, -1), 30),
    }
    os.makedirs(REN, exist_ok=True)
    for key, (loc, tgt, lens) in all_views.items():
        if views and key not in views:
            continue
        cam.location = loc
        cd.lens = lens
        cam.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(REN, "SumoPinball_%s.png" % key)
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if argv and argv[0] == "render":
        render(argv[1:] or None)
    else:
        build()
