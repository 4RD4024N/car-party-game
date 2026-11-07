# PARK USTASI map 2 - "Açık Hava Sineması": a drive-in cinema at night (docs/MapPlan.md 3.21.2).
#   The screen stands at the origin looking down -Y. Four curved terraces fan out round it, each a flat band of angled
#   bays and a flat aisle behind them (so a car stops dead and counts as parked), joined by long, gentle ramps
#   (0.6 m in 4.5 m, 7.6 deg) over the whole arc. The bays lean by 20 deg, the lean turning over row by row (chevrons);
#   two radial lanes cut every row. Plaza under the screen for the starts, popcorn stand + projection booth at the
#   middle of the back wall, plank fence round everything with an invisible cage in front of it.
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/ParkCinema.py
# Out:   Assets/_Game/Art/Arenas/ParkCinema.fbx, ArtSource/Maps/ParkCinema.blend, ArtSource/Maps/_build/ParkCinema_report.json
#
# Object prefixes (PrototypeBuilder.SetupPrefixedObjects + PrototypeBuilder.ParkCinema):
#   ROAD_/SOLID_  mesh collider, static     COL_ collider only     DECO_ static look     GLOW_ lit by itself
#   ANIM_         moved by ParkCinemaRig    MK_  markers (bays, starts, lamps, the lens, the screen)
import sys, os, math, random, json
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "ParkCinema.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "ParkCinema.blend")
OUT_REPORT = os.path.join(HERE, "ParkCinema_report.json")

# ---------------------------------------------------------------- palette: nearest existing cell, never a new one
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

# ---------------------------------------------------------------- colours
ASPH_A, ASPH_B, ASPH_C = "2b2b30", "33333b", "3d3d45"
WORN_A, WORN_B = "33373d", "3b3b40"
LINE, YELLOW = "eae6dc", "e8c547"
CONC_L, CONC, CONC_D = "9a9a94", "808080", "5a5a60"
PLANK_A, PLANK_B, PLANK_C = "5a4332", "4b3524", "6e4a2a"
RED, RED_D, CREAM, WHITE = "d62828", "a82a22", "efefea", "f2f2ed"
NAVY, NAVY_D = "1e2e52", "16223a"
STEEL, STEEL_D, STEEL_L, STEEL_M = "3a3c41", "26262e", "8e949b", "4a4e54"
LAMP, LENS, WARM = "ffe27a", "fff2bf", "ffcc33"
PINK, CYAN, MAGENTA = "f2268c", "22e6ff", "ff2bd6"
GRASS_A, GRASS_B = "2f3a27", "35402f"
HILL_A, HILL_B = "18181a", "1f1f24"
TREE_A, TREE_B, BARK = "2f4a2b", "3b5a35", "211f14"
POP_A, POP_B = "fad940", "fff2bf"
POSTERS = ["3a66c8", "e63326", "4aa58e", "f28c26", "7a4fc9", "d64c6b"]

# ---------------------------------------------------------------- layout (metres, Blender: Z up; the lot is -Y)
ALPHA = 20.0                       # how far a bay leans off the line to the screen
BAY_W, BAY_D = 3.2, 6.0            # as ParkingMode's BayWidth, BayDepth
BAY_STEP = 3.42                    # along the row, at a bay's head (BAY_W / cos(ALPHA) and a hand's width)
BAND_HALF = 3.4                    # radial half depth of a band of bays: 3 cos20 + 1.6 sin20 = 3.37
AISLE = 8.6
RAMP = 4.5
RISE = 0.6
R0 = 31.0
ROWS = 4
RB = 104.0                         # the back fence
THETA_B = 40.0                     # where the back arc meets the side fences
A = (32.0, 1.0)                    # the front corners
B = (RB * math.sin(math.radians(THETA_B)), -RB * math.cos(math.radians(THETA_B)))
LANES = [-20.0, 20.0]              # radial lanes through the rows (deg)
LANE_HALF = 4.4
ROW0_LIMIT = 48.0                  # the first row stops short of the starts
STAND_HX = 13.4
STAND_Y0, STAND_Y1 = -117.0, -103.4
LENS_AT = (0.0, -107.6, 8.8)
SCREEN_Y0, SCREEN_Y1, SCREEN_Z0, SCREEN_Z1 = 2.0, 4.0, 6.0, 26.0
FENCE_H = 2.9
LIFT = 0.012                       # paint over the floor

ROOT = mk("ARENA_ParkCinema", (0, 0, 0), display="PLAIN_AXES", size=3.0)
INFO = {}


def row_radius(k):
    return R0 + k * (2 * BAND_HALF + AISLE + RAMP)


def row_height(k):
    return RISE * k


def bands():
    """(r0, r1, z0, z1, kind, level) from the plaza out."""
    out = [(0.0, R0 - BAND_HALF, 0.0, 0.0, "plaza", 0)]
    for k in range(ROWS):
        R, h = row_radius(k), row_height(k)
        if k > 0:
            out.append((R - BAND_HALF - RAMP, R - BAND_HALF, h - RISE, h, "ramp", k))
        last = k == ROWS - 1
        out.append((R - BAND_HALF, R + BAND_HALF, h, h, "bays", k))
        out.append((R + BAND_HALF, RB + 0.2 if last else R + BAND_HALF + AISLE, h, h, "aisle", k))
    return out


BANDS = bands()


def floor_h(r):
    for r0, r1, z0, z1, _, _ in BANDS:
        if r0 <= r <= r1:
            return z0 + (z1 - z0) * (r - r0) / (r1 - r0)
    return BANDS[-1][3]


def polar(th_deg, r):
    a = math.radians(th_deg)
    return (r * math.sin(a), -r * math.cos(a))


def rmax(th_deg):
    """Distance from the origin to the lot's edge along a ray (either side)."""
    t = abs(th_deg)
    if t <= THETA_B:
        return RB + 0.2
    d = polar(t, 1.0)
    # origin + s d on the line A + u (B - A)
    ex, ey = B[0] - A[0], B[1] - A[1]
    den = d[0] * ey - d[1] * ex
    s = (A[0] * ey - A[1] * ex) / den
    return s


TH_A = math.degrees(math.atan2(A[0], -A[1]))


def thetas():
    pos = [3.0 * i for i in range(0, 14)] + [THETA_B]
    pos += [THETA_B + 4.0 * i for i in range(1, 13)]
    pos = [p for p in pos if p < TH_A - 0.5] + [TH_A]
    return [-p for p in reversed(pos[1:])] + pos


TH = thetas()


# ---------------------------------------------------------------- frames and primitives
class Frame:
    def __init__(self, o=(0, 0, 0), yaw_deg=0.0, X=None, Y=None, Z=None):
        self.o = Vector(o)
        if X is not None:
            self.X, self.Y, self.Z = Vector(X).normalized(), Vector(Y).normalized(), Vector(Z).normalized()
        else:
            a = math.radians(yaw_deg)
            self.X = Vector((math.cos(a), math.sin(a), 0))
            self.Y = Vector((-math.sin(a), math.cos(a), 0))
            self.Z = Vector((0, 0, 1))

    def p(self, x, y, z):
        return self.o + self.X * x + self.Y * y + self.Z * z


W0 = Frame()


def fbox(mb, F, x0, x1, y0, y1, z0, z1, col, top=None, skip=()):
    c = F.p((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    P = lambda x, y, z: tuple(F.p(x, y, z))
    if "+z" not in skip:
        mb.face([P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1)], top or col, away=tuple(c))
    if "-z" not in skip:
        mb.face([P(x0, y0, z0), P(x1, y0, z0), P(x1, y1, z0), P(x0, y1, z0)], col, away=tuple(c))
    if "+x" not in skip:
        mb.face([P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), P(x1, y0, z1)], col, away=tuple(c))
    if "-x" not in skip:
        mb.face([P(x0, y0, z0), P(x0, y1, z0), P(x0, y1, z1), P(x0, y0, z1)], col, away=tuple(c))
    if "+y" not in skip:
        mb.face([P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1)], col, away=tuple(c))
    if "-y" not in skip:
        mb.face([P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1)], col, away=tuple(c))


def box(mb, x0, x1, y0, y1, z0, z1, col, top=None, skip=()):
    fbox(mb, W0, x0, x1, y0, y1, z0, z1, col, top=top, skip=skip)


def beam(mb, a, b, w, col):
    """A square bar from a to b."""
    a, b = Vector(a), Vector(b)
    t = (b - a).normalized()
    s = t.cross(Vector((0, 0, 1)))
    if s.length < 1e-6:
        s = Vector((1, 0, 0))
    s.normalize()
    u = s.cross(t).normalized()
    h = w / 2
    ring = lambda p: [p + s * h + u * h, p - s * h + u * h, p - s * h - u * h, p + s * h - u * h]
    ra, rb = ring(a), ring(b)
    ctr = (a + b) / 2
    for k in range(4):
        j = (k + 1) % 4
        mb.face([tuple(ra[k]), tuple(ra[j]), tuple(rb[j]), tuple(rb[k])], col, away=tuple(ctr))
    mb.face([tuple(p) for p in ra], col, hint=tuple(a - b))
    mb.face([tuple(p) for p in rb], col, hint=tuple(b - a))


def prism(mb, c, r, z0, z1, n, col, top=None, a0=0.0, r1=None, skip_bottom=True):
    """An n-sided upright prism / frustum."""
    r1 = r if r1 is None else r1
    P0 = [(c[0] + r * math.cos(a0 + 2 * math.pi * i / n), c[1] + r * math.sin(a0 + 2 * math.pi * i / n)) for i in range(n)]
    P1 = [(c[0] + r1 * math.cos(a0 + 2 * math.pi * i / n), c[1] + r1 * math.sin(a0 + 2 * math.pi * i / n)) for i in range(n)]
    ctr = (c[0], c[1], (z0 + z1) / 2)
    for i in range(n):
        j = (i + 1) % n
        mb.face([(P0[i][0], P0[i][1], z0), (P0[j][0], P0[j][1], z0), (P1[j][0], P1[j][1], z1), (P1[i][0], P1[i][1], z1)], col, away=ctr)
    mb.face([(p[0], p[1], z1) for p in P1], top or col, hint=(0, 0, 1))
    if not skip_bottom:
        mb.face([(p[0], p[1], z0) for p in P0], col, hint=(0, 0, -1))


def octahedron(mb, c, s, col, yaw=0.0):
    c = Vector(c)
    ca, sa = math.cos(yaw) * s, math.sin(yaw) * s
    P = [c + Vector((ca, sa, 0)), c + Vector((-sa, ca, 0)), c + Vector((-ca, -sa, 0)), c + Vector((sa, -ca, 0))]
    top, bot = c + Vector((0, 0, s * 1.3)), c - Vector((0, 0, s * 1.3))
    for k in range(4):
        a, b = P[k], P[(k + 1) % 4]
        mb.face([tuple(a), tuple(b), tuple(top)], col, away=tuple(c))
        mb.face([tuple(b), tuple(a), tuple(bot)], col, away=tuple(c))


# A 5 x 7 block font, a square per lit pixel.
FONT = {
    "S": [".####", "#....", "#....", ".###.", "....#", "....#", "####."],
    "I": ["#####", "..#..", "..#..", "..#..", "..#..", "..#..", "#####"],
    "İ": ["..#..", ".....", "#####", "..#..", "..#..", "..#..", "#####"],
    "N": ["#...#", "##..#", "##..#", "#.#.#", "#..##", "#..##", "#...#"],
    "E": ["#####", "#....", "#....", "####.", "#....", "#....", "#####"],
    "M": ["#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#"],
    "A": [".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"],
    "Ç": [".####", "#....", "#....", "#....", ".####", "..#..", ".##.."],
    "K": ["#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#"],
    "H": ["#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"],
    "V": ["#...#", "#...#", "#...#", "#...#", ".#.#.", ".#.#.", "..#.."],
    "R": ["####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#"],
    " ": [".....", ".....", ".....", ".....", ".....", ".....", "....."],
}


def pixel_text(mb, text, x_mid, y, z_mid, px, col, reads_plus_x, facing):
    """Text as flat squares in the plane y; reads along +X or -X (as the viewer on its face side sees it)."""
    width = (len(text) * 6 - 1) * px
    sign = 1.0 if reads_plus_x else -1.0
    gap = px * 0.1
    for n, ch in enumerate(text):
        rows = FONT[ch]
        for ry, row in enumerate(rows):
            for rx, c in enumerate(row):
                if c != "#":
                    continue
                u0 = -width / 2 + (n * 6 + rx) * px + gap
                u1 = u0 + px - 2 * gap
                z1 = z_mid + (3.5 - ry) * px - gap
                z0 = z1 - px + 2 * gap
                x0, x1 = x_mid + sign * u0, x_mid + sign * u1
                mb.face([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], col, hint=(0, facing, 0))


def build(mb, name, loc=(0, 0, 0), parent=ROOT):
    return mb.build(name, loc=loc, parent=parent)


# ---------------------------------------------------------------- the terraces (the drivable floor)
BAND_COL = {"plaza": (WORN_A, WORN_B), "bays": (ASPH_B, ASPH_B), "aisle": (ASPH_A, ASPH_A), "ramp": (WORN_B, ASPH_C)}


def clip_r(th, r, r0, r1, z0, z1):
    rm = rmax(th)
    rr = min(r, rm)
    t = 0.0 if r1 <= r0 else max(0.0, min(1.0, (rr - r0) / (r1 - r0)))
    return polar(th, rr) + (z0 + (z1 - z0) * t,)


def terraces():
    for level in range(ROWS):
        mb = MB()
        if level == 0:
            # The strip in front of the plaza's fan, up to the front fence.
            mb.face([(0, 0, 0), (A[0], A[1], 0), (-A[0], A[1], 0)], WORN_A, hint=(0, 0, 1))
        for r0, r1, z0, z1, kind, lv in BANDS:
            if lv != level:
                continue
            cols = BAND_COL[kind]
            for i in range(len(TH) - 1):
                ta, tb = TH[i], TH[i + 1]
                if r0 >= rmax(ta) and r0 >= rmax(tb):
                    continue
                col = cols[i % 2]
                if r0 <= 1e-6:
                    pts = [(0.0, 0.0, 0.0), clip_r(tb, r1, r0, r1, z0, z1), clip_r(ta, r1, r0, r1, z0, z1)]
                else:
                    pts = [clip_r(ta, r0, r0, r1, z0, z1), clip_r(tb, r0, r0, r1, z0, z1),
                           clip_r(tb, r1, r0, r1, z0, z1), clip_r(ta, r1, r0, r1, z0, z1)]
                mb.face(pts, col, hint=(0, 0, 1))
        build(mb, "ROAD_ParkCinemaTerrace_%d" % (level + 1))


# ---------------------------------------------------------------- the bays
def bay_corners(mid, into, right):
    c = []
    for sa, sb in ((1, 1), (1, -1), (-1, -1), (-1, 1)):
        c.append((mid[0] + into[0] * BAY_D / 2 * sa + right[0] * BAY_W / 2 * sb,
                  mid[1] + into[1] * BAY_D / 2 * sa + right[1] * BAY_W / 2 * sb))
    return c


def polys_overlap(p, q):
    for poly in (p, q):
        for i in range(4):
            a, b = poly[i], poly[(i + 1) % 4]
            nx, ny = b[1] - a[1], a[0] - b[0]
            pa = [nx * v[0] + ny * v[1] for v in p]
            pb = [nx * v[0] + ny * v[1] for v in q]
            if max(pa) < min(pb) or max(pb) < min(pa):
                return False
    return True


def wall_clearance(x, y):
    """Metres from (x, y) to the side fence's line on its side, positive inside."""
    ax = abs(x)
    ex, ey = B[0] - A[0], B[1] - A[1]
    n = math.hypot(ex, ey)
    # Inward normal of the +x side line: the left of A -> B when walking away from the screen, towards x = 0.
    nx, ny = ey / n, -ex / n
    if nx * (0 - A[0]) + ny * (-50 - A[1]) < 0:
        nx, ny = -nx, -ny
    return nx * (ax - A[0]) + ny * (y - A[1])


def lamp_spots():
    """Where the lamp posts stand: (row, theta) on the head line of a row."""
    spots = []
    for k in range(ROWS):
        R = row_radius(k) - BAND_HALF + 0.5
        for lane in LANES:
            s = (LANE_HALF + 0.5) / R * 180.0 / math.pi
            spots.append((k, lane + (s if lane > 0 else -s)))
        if k in (1, 3):
            spots += [(k, -36.0), (k, 36.0)]
    return spots


def make_bays():
    bays = []
    posts = lamp_spots()
    for k in range(ROWS):
        R, h = row_radius(k), row_height(k)
        # The rows curve, the bays close in towards their heads: the room is measured there.
        d_th = BAY_STEP / (R - BAND_HALF) * 180.0 / math.pi
        lean = ALPHA if k % 2 == 0 else -ALPHA
        row = []
        for side in (1, -1):
            th = d_th * 0.75
            while th < 80.0:
                t = th
                th += d_th
                if k == 0 and t > ROW0_LIMIT:
                    break
                if any(abs(R * math.radians(side * t - lane)) < LANE_HALF + BAY_W / 2 for lane in LANES):
                    continue
                if any(pk == k and abs(R * math.radians(side * t - pt)) < 3.1 for pk, pt in posts):
                    continue
                mid = polar(side * t, R)
                to_screen = Vector((-mid[0], -mid[1], 0)).normalized()
                a = math.radians(lean * side)
                into = (to_screen.x * math.cos(a) - to_screen.y * math.sin(a), to_screen.x * math.sin(a) + to_screen.y * math.cos(a))
                right = (into[1], -into[0])
                corners = bay_corners(mid, into, right)
                # Clear of the side fence, its mouth too, and of the bay beside it.
                if min(wall_clearance(*c) for c in corners) < 1.5:
                    break
                mouth = (mid[0] - into[0] * 8.0, mid[1] - into[1] * 8.0)
                if wall_clearance(*mouth) < 2.5:
                    break
                if any(polys_overlap(corners, o["corners"]) for o in row):
                    continue
                row.append({"mid": mid, "into": into, "right": right, "z": h, "row": k, "corners": corners, "mouth": mouth, "th": side * t})
        row.sort(key=lambda b: b["th"])
        bays += row
    return bays


def paint_bays(bays):
    lines, stops = MB(), MB()
    for k in range(ROWS):
        row = [b for b in bays if b["row"] == k]
        for i, b in enumerate(row):
            z = b["z"] + LIFT
            for side in (1, -1):
                # Each bay's own two side lines, short of the neighbour's by the small angle between them.
                u = Vector((b["into"][0], b["into"][1], 0))
                r = Vector((b["right"][0], b["right"][1], 0))
                c = Vector((b["mid"][0], b["mid"][1], z)) + r * side * (BAY_W / 2 - 0.07)
                hw, hl = 0.04, BAY_D / 2 - 0.1
                pts = [c + u * hl + r * hw, c + u * hl - r * hw, c - u * hl - r * hw, c - u * hl + r * hw]
                lines.face([tuple(p) for p in pts], LINE, hint=(0, 0, 1))
            yaw = math.degrees(math.atan2(b["into"][1], b["into"][0]))
            F = Frame((b["mid"][0] + b["into"][0] * 2.45, b["mid"][1] + b["into"][1] * 2.45, b["z"]), yaw)
            fbox(stops, F, -0.13, 0.13, -0.9, 0.9, 0.0, 0.13, CONC_L, top=YELLOW, skip=("-z",))
    # A yellow line along the crest of each ramp (the head of the row above it) and two arrows per aisle.
    for k in range(1, ROWS):
        R = row_radius(k) - BAND_HALF
        z = row_height(k) + LIFT * 2
        for i in range(len(TH) - 1):
            if TH[i] < -THETA_B - 8 or TH[i + 1] > THETA_B + 8:
                continue
            ra, rb = R + 0.02, R + 0.2
            pts = [polar(TH[i], ra), polar(TH[i + 1], ra), polar(TH[i + 1], rb), polar(TH[i], rb)]
            if min(rmax(TH[i]), rmax(TH[i + 1])) < rb:
                continue
            lines.face([(p[0], p[1], z) for p in pts], YELLOW, hint=(0, 0, 1))
    for k in range(ROWS):
        R = row_radius(k) + BAND_HALF + AISLE / 2
        z = row_height(k) + LIFT
        for th, dirn in ((-30.0, 1), (0.0, -1), (30.0, 1)):
            c = polar(th, R)
            tang = Vector((math.cos(math.radians(th)), math.sin(math.radians(th)), 0)) * dirn
            nrm = Vector((-tang.y, tang.x, 0))
            o = Vector((c[0], c[1], z))
            shaft = [o - tang * 1.6 - nrm * 0.14, o + tang * 0.4 - nrm * 0.14, o + tang * 0.4 + nrm * 0.14, o - tang * 1.6 + nrm * 0.14]
            head = [o + tang * 0.4 - nrm * 0.55, o + tang * 1.6, o + tang * 0.4 + nrm * 0.55]
            lines.face([tuple(p) for p in shaft], LINE, hint=(0, 0, 1))
            lines.face([tuple(p) for p in head], LINE, hint=(0, 0, 1))
    build(lines, "DECO_ParkCinemaBayLines")
    build(stops, "DECO_ParkCinemaWheelStops")


def speaker_post():
    """The template the builder copies to every bay: base at the origin; the speaker on its -Y side (Unity +Z)."""
    mb = MB()
    box(mb, -0.13, 0.13, -0.13, 0.13, 0.0, 0.1, CONC_D, skip=("-z",))
    prism(mb, (0, 0), 0.05, 0.1, 1.62, 6, STEEL_L, top=STEEL_D)
    # The speaker: a grey box with a dark grille, on a short arm.
    box(mb, -0.03, 0.03, -0.12, -0.04, 1.2, 1.26, STEEL)
    box(mb, -0.17, 0.17, -0.23, -0.12, 1.06, 1.42, STEEL_M)
    box(mb, -0.13, 0.13, -0.245, -0.23, 1.1, 1.38, STEEL_D, skip=("+y", "+z", "-z", "+x", "-x"))
    ob = build(mb, "ANIM_ParkCinemaSpeakerPost")
    INFO["post_dims"] = [round(v, 3) for v in ob.dimensions]


def lamp_posts():
    mb, glow = MB(), MB()
    lamps = []
    for k, th in lamp_spots():
        R = row_radius(k) - BAND_HALF + 0.5
        h = row_height(k)
        c = polar(th, R)
        box(mb, c[0] - 0.36, c[0] + 0.36, c[1] - 0.36, c[1] + 0.36, h - 0.1, h + 0.5, CONC, skip=("-z",))
        prism(mb, c, 0.13, h + 0.5, h + 7.6, 6, STEEL, r1=0.08, top=STEEL_D)
        # An arm out over the aisle side, the lamp under it.
        a = math.radians(th)
        out = Vector((math.sin(a), -math.cos(a), 0))
        tip = Vector((c[0], c[1], h + 7.5)) + out * 1.8
        beam(mb, (c[0], c[1], h + 7.4), tip, 0.1, STEEL_M)
        side = Vector((-out.y, out.x, 0))
        hood = [tip + out * 0.1 + side * 0.32, tip + out * 0.1 - side * 0.32, tip - out * 0.75 - side * 0.32, tip - out * 0.75 + side * 0.32]
        glow.face([tuple(p - Vector((0, 0, 0.12))) for p in hood], LAMP, hint=(0, 0, -1))
        lamps.append((tip[0], tip[1], tip[2] - 0.35))
    build(mb, "SOLID_ParkCinemaLampPosts")
    build(glow, "GLOW_ParkCinemaLampHeads")
    return lamps


# ---------------------------------------------------------------- the fence, its cage
def densify(p, q, step):
    n = max(1, int(round(math.hypot(q[0] - p[0], q[1] - p[1]) / step)))
    return [(p[0] + (q[0] - p[0]) * i / n, p[1] + (q[1] - p[1]) * i / n) for i in range(n)]


def fence_paths():
    side = densify(A, B, 2.5) + [B]
    arc_th = [THETA_B - i * (THETA_B - 7.2) / 13 for i in range(14)]
    arc = [polar(t, RB) for t in arc_th]
    right = side + arc[1:]
    left = [(-x, y) for x, y in right]
    front_r = densify((24.0, 1.0), A, 2.5) + [A]
    front_l = [(-x, y) for x, y in front_r]
    return [right, left, front_r, front_l]


def outward(a, b):
    """The unit normal of the segment pointing out of the lot."""
    dx, dy = b[0] - a[0], b[1] - a[1]
    n = math.hypot(dx, dy)
    nx, ny = dy / n, -dx / n
    mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
    if nx * (0 - mx) + ny * (-45 - my) > 0:
        nx, ny = -nx, -ny
    return nx, ny


def height_at(p):
    return floor_h(math.hypot(p[0], p[1]))


def fence(rnd):
    mb, bulbs_a, bulbs_b = MB(), MB(), MB()
    posters = MB()
    T = 0.25
    bulb_n = 0
    for path in fence_paths():
        for i in range(len(path) - 1):
            a, b = path[i], path[i + 1]
            nx, ny = outward(a, b)
            ha, hb = height_at(a), height_at(b)
            col = (PLANK_A, PLANK_B, PLANK_C)[i % 3]
            za0, zb0 = ha - 0.7, hb - 0.7
            za1, zb1 = ha + FENCE_H, hb + FENCE_H
            ao, bo = (a[0] + nx * T, a[1] + ny * T), (b[0] + nx * T, b[1] + ny * T)
            mb.face([(a[0], a[1], za0), (b[0], b[1], zb0), (b[0], b[1], zb1), (a[0], a[1], za1)], col, hint=(-nx, -ny, 0))
            mb.face([(ao[0], ao[1], za0), (bo[0], bo[1], zb0), (bo[0], bo[1], zb1), (ao[0], ao[1], za1)], PLANK_B, hint=(nx, ny, 0))
            mb.face([(a[0], a[1], za1), (b[0], b[1], zb1), (bo[0], bo[1], zb1), (ao[0], ao[1], za1)], PLANK_C, hint=(0, 0, 1))
            # A post at every other joint.
            if i % 2 == 0:
                d = Vector((b[0] - a[0], b[1] - a[1], 0)).normalized()
                F = Frame((a[0] + nx * T / 2, a[1] + ny * T / 2, 0), X=d, Y=(nx, ny, 0), Z=(0, 0, 1))
                fbox(mb, F, -0.17, 0.17, -0.22, 0.22, ha - 0.7, ha + FENCE_H + 0.35, PLANK_B, top=STEEL_D, skip=("-z",))
            # A film poster on one panel in five.
            seg = math.hypot(b[0] - a[0], b[1] - a[1])
            if i % 5 == 2 and seg > 2.2 and abs(ha - hb) < 1e-4:
                d = Vector((b[0] - a[0], b[1] - a[1], 0)) / seg
                m = Vector(((a[0] + b[0]) / 2 - nx * 0.03, (a[1] + b[1]) / 2 - ny * 0.03, ha + 1.5))
                hu, hv = 0.72, 1.05
                u = d * hu
                v = Vector((0, 0, hv))
                posters.face([tuple(m - u - v), tuple(m + u - v), tuple(m + u + v), tuple(m - u + v)], POSTERS[rnd.randrange(len(POSTERS))], hint=(-nx, -ny, 0))
                u2, v2 = d * 0.5, Vector((0, 0, 0.4))
                m2 = m - Vector((nx, ny, 0)) * 0.015 + Vector((0, 0, 0.25))
                posters.face([tuple(m2 - u2 - v2), tuple(m2 + u2 - v2), tuple(m2 + u2 + v2), tuple(m2 - u2 + v2)], LENS if i % 2 else CREAM, hint=(-nx, -ny, 0))
            # String lights on the post tops.
            if i % 2 == 0:
                p = (a[0] + nx * T / 2, a[1] + ny * T / 2, ha + FENCE_H + 0.55)
                octahedron(bulbs_a if bulb_n % 2 == 0 else bulbs_b, p, 0.1, LAMP if bulb_n % 4 < 2 else PINK)
                bulb_n += 1
    build(mb, "SOLID_ParkCinemaFence")
    build(posters, "DECO_ParkCinemaPosters")
    return bulbs_a, bulbs_b


def cage():
    """The invisible wall, a hand in front of the fence, 15 m tall and 1.5 m thick."""
    mb = MB()
    right = densify(A, B, 5.0) + [B] + [polar(THETA_B - i * THETA_B / 16, RB) for i in range(1, 17)]
    left = [(-x, y) for x, y in reversed(right)]
    # The whole loop: down the right side from the front corner, round the back, up the left side; the last leg closes the front.
    seen = []
    for p in right + left[1:]:
        if not seen or math.hypot(p[0] - seen[-1][0], p[1] - seen[-1][1]) > 1e-3:
            seen.append(p)
    n = len(seen)
    for i in range(n):
        a, b = seen[i], seen[(i + 1) % n]
        if math.hypot(b[0] - a[0], b[1] - a[1]) < 1e-3:
            continue
        nx, ny = outward(a, b)
        # In from the fence by 6 cm (the path is the fence's face).
        a2 = (a[0] - nx * 0.06, a[1] - ny * 0.06)
        b2 = (b[0] - nx * 0.06, b[1] - ny * 0.06)
        ao, bo = (a2[0] + nx * 1.5, a2[1] + ny * 1.5), (b2[0] + nx * 1.5, b2[1] + ny * 1.5)
        mb.face([(a2[0], a2[1], -1), (b2[0], b2[1], -1), (b2[0], b2[1], 15), (a2[0], a2[1], 15)], CONC, hint=(-nx, -ny, 0))
        mb.face([(ao[0], ao[1], -1), (bo[0], bo[1], -1), (bo[0], bo[1], 15), (ao[0], ao[1], 15)], CONC, hint=(nx, ny, 0))
    build(mb, "COL_ParkCinemaCage")


# ---------------------------------------------------------------- the screen
def screen():
    mb, truss, foot, face = MB(), MB(), MB(), MB()
    Y0, Y1, Z0, Z1 = SCREEN_Y0, SCREEN_Y1, SCREEN_Z0, SCREEN_Z1
    HX, BAR, BACK = 20.0, 0.5, Y0 + 1.6
    # The frame's four bars (the top and bottom run the whole width, the sides between them) and the back plate.
    box(mb, -HX, HX, Y0, BACK, Z1 - BAR, Z1, STEEL_D)
    box(mb, -HX, HX, Y0, BACK, Z0, Z0 + BAR, STEEL_D)
    for s in (-1, 1):
        x0, x1 = sorted((s * (HX - BAR), s * HX))
        box(mb, x0, x1, Y0, BACK, Z0 + BAR, Z1 - BAR, STEEL_D, skip=("+z", "-z"))
    box(mb, -HX, HX, BACK, Y1, Z0, Z1, STEEL)
    ob = build(mb, "SOLID_ParkCinemaScreen")
    INFO["screen_dims"] = [round(v, 3) for v in ob.dimensions]
    # The sheet: the builder puts the film in front of this, between it and the opening.
    fy = Y0 + 1.2
    face.face([(-HX + BAR, fy, Z0 + BAR), (HX - BAR, fy, Z0 + BAR), (HX - BAR, fy, Z1 - BAR), (-HX + BAR, fy, Z1 - BAR)], LENS, hint=(0, -1, 0))
    build(face, "GLOW_ParkCinemaScreenFace")

    # The plinth under it (the front wall of the plaza) with its feet, footlights along the front.
    plinth = MB()
    box(plinth, -24.0, 24.0, 1.0, 6.5, -0.5, 5.6, CONC, top=CONC_D, skip=("-z",))
    box(plinth, -24.4, 24.4, 0.8, 6.7, 5.6, 5.8, CONC_L, skip=())
    for x in (-15.0, -5.0, 5.0, 15.0):
        box(plinth, x - 0.5, x + 0.5, Y0 + 0.2, Y1 - 0.2, 5.8, Z0, STEEL_D, skip=("-z", "+z"))
    build(plinth, "SOLID_ParkCinemaPlinth")
    for i in range(16):
        x = -22.5 + i * 3.0
        box(foot, x - 0.32, x + 0.32, 0.86, 1.0, 4.9, 5.2, LENS, skip=("+y",))
    build(foot, "GLOW_ParkCinemaFootlights")
    # A steel truss behind it, feet on the ground.
    for x in (-18.0, -9.0, 0.0, 9.0, 18.0):
        beam(truss, (x, Y1 + 0.3, Z1 - 1.0), (x, Y1 + 8.0, -0.5), 0.45, STEEL)
        beam(truss, (x + 0.02, Y1 + 0.3, 14.0), (x + 0.02, Y1 + 4.4, 14.0 - 7.0), 0.28, STEEL_M)
    for z in (10.0, 18.0):
        beam(truss, (-18.5, Y1 + 0.6, z), (18.5, Y1 + 0.6, z), 0.28, STEEL_M)
    beam(truss, (-18.5, Y1 + 8.05, 0.2), (18.5, Y1 + 8.05, 0.2), 0.3, STEEL_M)
    build(truss, "DECO_ParkCinemaScreenTruss")


# ---------------------------------------------------------------- the stand and the booth
def stand():
    mb, deco, glow = MB(), MB(), MB()
    HX, Y0, Y1 = STAND_HX, STAND_Y0, STAND_Y1
    G = row_height(ROWS - 1)
    Zg, Zt = G - 0.5, G + 4.4
    # The hall, its front in bands (a red skirt, the lit counter windows, a cream fascia).
    box(mb, -HX, HX, Y0, Y1, Zg, Zt, CREAM, skip=("-z", "+y"))
    zs = G + 1.0
    zw = G + 2.8
    box(mb, -HX - 0.3, HX + 0.3, Y0 - 0.3, Y1 + 0.3, Zt, Zt + 0.28, RED_D, top=STEEL_D)
    fy = Y1
    for z0, z1, c in ((Zg, zs, RED), (zs, zw, STEEL_D), (zw, Zt, CREAM)):
        mb.face([(-HX, fy, z0), (HX, fy, z0), (HX, fy, z1), (-HX, fy, z1)], c, hint=(0, 1, 0))
    # Counter windows: five lit panes with dark mullions behind them, a counter shelf.
    for i in range(5):
        cx = -9.6 + i * 4.8
        x0, x1 = cx - 2.0, cx + 2.0
        glow.face([(x0, fy + 0.02, zs + 0.12), (x1, fy + 0.02, zs + 0.12), (x1, fy + 0.02, zw - 0.12), (x0, fy + 0.02, zw - 0.12)], LAMP, hint=(0, 1, 0))
    box(deco, -HX + 0.2, HX - 0.2, fy, fy + 0.45, zs - 0.08, zs + 0.02, STEEL_L, skip=("-y",))
    pixel_text(glow, "MISIR", 0.0, fy + 0.03, Zt - 0.82, 0.17, PINK, False, 1)
    # Buckets on the counter (seen against the light).
    for i, x in enumerate((-11.6, -7.4, -2.3, 2.4, 7.3, 11.7)):
        prism(deco, (x, fy + 0.24), 0.12, zs + 0.02, zs + 0.34, 6, RED if i % 2 else CREAM, r1=0.17, top=POP_A)
    # A striped awning over the counter: no pillars and no collider, high enough for a van to pass under.
    N = 18
    for i in range(N):
        x0, x1 = -HX + 2 * HX * i / N, -HX + 2 * HX * (i + 1) / N
        pts = [(x0, fy + 0.05, zw + 0.02), (x1, fy + 0.05, zw + 0.02), (x1, fy + 2.3, zw - 0.42), (x0, fy + 2.3, zw - 0.42)]
        deco.face(pts, RED if i % 2 else WHITE, hint=(0, 0.2, 1))
        deco.face(list(reversed(pts)), RED_D if i % 2 else CREAM, hint=(0, -0.2, -1))
    # The projection booth on the roof, the lens on its front.
    Ro = Zt + 0.28
    bx, by0, by1, bz = 5.2, Y0 + 2.0, LENS_AT[1] - 0.5, LENS_AT[2] + 1.7
    box(mb, -bx, bx, by0, by1, Ro, bz, NAVY, top=STEEL_D, skip=("-z",))
    box(mb, -bx - 0.25, bx + 0.25, by0 - 0.25, by1 + 0.25, bz, bz + 0.2, STEEL, skip=())
    lx, lz = LENS_AT[0], LENS_AT[2]
    box(deco, lx - 0.85, lx + 0.85, by1, by1 + 0.3, lz - 0.85, lz + 0.85, STEEL, skip=("-y",))
    N = 10
    ring = [(lx + 0.55 * math.cos(2 * math.pi * i / N), by1 + 0.32, lz + 0.55 * math.sin(2 * math.pi * i / N)) for i in range(N)]
    glow.face(ring, LENS, hint=(0, 1, 0))
    # The roof's reel arms.
    for x in (-2.0, 2.0):
        box(deco, x - 0.12, x + 0.12, by0 + 2.3, by0 + 2.6, bz + 0.2, bz + 1.85, STEEL, skip=("-z",))
    build(mb, "SOLID_ParkCinemaStand")
    build(deco, "DECO_ParkCinemaStandDetail")
    INFO["stand_body"] = [2 * HX, Y1 - Y0, Zt + 0.28 - Zg]

    # Film reels, turning (their axis along Y: the rig turns them round the way to the screen).
    for n, x in enumerate((-2.0, 2.0)):
        r = MB()
        N = 16
        for side, y in ((1, 0.1), (-1, -0.1)):
            for i in range(N):
                a0, a1 = 2 * math.pi * i / N, 2 * math.pi * (i + 1) / N
                c = STEEL_L if i % 4 == 0 else STEEL_D
                r.face([(0, y, 0), (1.5 * math.cos(a0), y, 1.5 * math.sin(a0)), (1.5 * math.cos(a1), y, 1.5 * math.sin(a1))], c, hint=(0, side, 0))
        for i in range(N):
            a0, a1 = 2 * math.pi * i / N, 2 * math.pi * (i + 1) / N
            am = (a0 + a1) / 2
            r.face([(1.5 * math.cos(a0), -0.1, 1.5 * math.sin(a0)), (1.5 * math.cos(a1), -0.1, 1.5 * math.sin(a1)),
                    (1.5 * math.cos(a1), 0.1, 1.5 * math.sin(a1)), (1.5 * math.cos(a0), 0.1, 1.5 * math.sin(a0))], STEEL_M, hint=(math.cos(am), 0, math.sin(am)))
        build(r, "ANIM_ParkCinemaReel_%d" % (n + 1), loc=(x, by0 + 2.75, bz + 1.85))

    # A giant popcorn bucket on the roof, turning (the origin on the roof, its axis up).
    p = MB()
    N = 12
    H = 4.0
    for i in range(N):
        a0, a1 = 2 * math.pi * i / N, 2 * math.pi * (i + 1) / N
        am = (a0 + a1) / 2
        c = RED if i % 2 else WHITE
        p.face([(0.95 * math.cos(a0), 0.95 * math.sin(a0), 0), (0.95 * math.cos(a1), 0.95 * math.sin(a1), 0),
                (1.5 * math.cos(a1), 1.5 * math.sin(a1), H), (1.5 * math.cos(a0), 1.5 * math.sin(a0), H)], c, hint=(math.cos(am), math.sin(am), -0.1))
    p.face([(1.45 * math.cos(2 * math.pi * i / N), 1.45 * math.sin(2 * math.pi * i / N), H - 0.08) for i in range(N)], POP_A, hint=(0, 0, 1))
    rnd = random.Random(44)
    for i in range(26):
        a, r = rnd.uniform(0, 2 * math.pi), 1.3 * math.sqrt(rnd.random())
        octahedron(p, (r * math.cos(a), r * math.sin(a), H + 0.15 + (1.3 - r) * 0.55 + rnd.uniform(0, 0.2)), rnd.uniform(0.22, 0.34), POP_B if i % 3 else POP_A, yaw=rnd.uniform(0, 1.57))
    build(p, "ANIM_ParkCinemaPopcorn", loc=(9.0, (Y0 + Y1) / 2, Ro))
    # On the other side of the booth a neon column.
    n = MB()
    box(n, -10.2, -9.8, (Y0 + Y1) / 2 - 0.2, (Y0 + Y1) / 2 + 0.2, Ro, Ro + 4.6, MAGENTA, top=LENS, skip=("-z",))
    box(n, -10.5, -9.5, (Y0 + Y1) / 2 - 0.5, (Y0 + Y1) / 2 + 0.5, Ro + 4.6, Ro + 5.6, CYAN)
    build(n, "GLOW_ParkCinemaNeonColumn")


# ---------------------------------------------------------------- the marquee towers beside the plaza
def marquee(x, text, px, bulbs_a, bulbs_b):
    mb, glow = MB(), MB()
    Y, HW, Z0, Z1 = -6.0, 8.5, 10.0, 16.5
    for lx in (x - 5.0, x + 5.0):
        prism(mb, (lx, Y), 0.32, -0.4, Z0, 8, STEEL, top=STEEL_D)
    box(mb, x - HW, x + HW, Y - 0.3, Y + 0.3, Z0, Z1, NAVY_D, top=STEEL_D, skip=())
    pixel_text(glow, text, x, Y - 0.33, (Z0 + Z1) / 2, px, LAMP, True, -1)
    # Bulbs round the board, chasing.
    k = 0
    u = x - HW
    while u <= x + HW + 1e-3:
        for z in (Z0 + 0.0, Z1):
            octahedron(bulbs_a if k % 2 == 0 else bulbs_b, (u, Y - 0.45, z), 0.13, WARM)
        k += 1
        u += 1.0
    z = Z0 + 1.0
    while z < Z1 - 0.1:
        for u in (x - HW, x + HW):
            octahedron(bulbs_a if k % 2 == 0 else bulbs_b, (u, Y - 0.45, z), 0.13, WARM)
        k += 1
        z += 1.0
    name = "L" if x < 0 else "R"
    build(mb, "DECO_ParkCinemaMarquee" + name)
    build(glow, "GLOW_ParkCinemaMarqueeText" + name)


# ---------------------------------------------------------------- the night round it
def surroundings(rnd):
    g = MB()
    Rs = [0.0, 130.0, 240.0, 340.0]
    N = 32
    for i in range(N):
        a0, a1 = 2 * math.pi * i / N, 2 * math.pi * (i + 1) / N
        for k in range(3):
            r0, r1 = Rs[k], Rs[k + 1]
            c = GRASS_A if (i + k) % 2 else GRASS_B
            pts = [(r1 * math.cos(a0), r1 * math.sin(a0) - 45, -0.45), (r1 * math.cos(a1), r1 * math.sin(a1) - 45, -0.45)]
            if r0 > 0:
                pts += [(r0 * math.cos(a1), r0 * math.sin(a1) - 45, -0.45), (r0 * math.cos(a0), r0 * math.sin(a0) - 45, -0.45)]
            else:
                pts += [(0, -45, -0.45)]
            g.face(pts, c, hint=(0, 0, 1))
    build(g, "DECO_ParkCinemaGround")

    # Hills in silhouette.
    h = MB()
    N = 56
    tops = [rnd.uniform(14, 40) for _ in range(N)]
    far = [rnd.uniform(315, 335) for _ in range(N)]
    for i in range(N):
        j = (i + 1) % N
        a0, a1 = 2 * math.pi * i / N, 2 * math.pi * j / N
        c = HILL_A if i % 2 else HILL_B
        near_r = 240.0
        P = lambda r, a, z: (r * math.cos(a), r * math.sin(a) - 45, z)
        h.face([P(near_r, a0, -0.4), P(near_r, a1, -0.4), P(far[j], a1, tops[j]), P(far[i], a0, tops[i])], c, hint=(-math.cos((a0 + a1) / 2), -math.sin((a0 + a1) / 2), 1))
    build(h, "DECO_ParkCinemaHills")

    # Poplars and pines outside the fence.
    t = MB()
    placed = 0
    tries = 0
    while placed < 44 and tries < 800:
        tries += 1
        a, r = rnd.uniform(0, 2 * math.pi), rnd.uniform(20, 180)
        x, y = r * math.cos(a), r * math.sin(a) - 45
        # Outside the lot by 5 m at least, not behind the screen's middle or on a marquee.
        if abs(y - 0) < 16 and 38 < abs(x) < 64:
            continue
        inside = y < 1 + 5 and math.hypot(x, y) < RB + 6 and wall_clearance(x, y) > -6
        if inside or (abs(x) < 26 and -2 < y < 14) or (abs(x) < 18 and -122 < y < -100):
            continue
        tall = rnd.uniform(9, 18)
        prism(t, (x, y), 0.32, -0.45, 1.5, 5, BARK, top=BARK)
        if rnd.random() < 0.55:
            prism(t, (x, y), 2.0, 1.5, tall, 7, TREE_A if placed % 2 else TREE_B, r1=0.25, a0=rnd.uniform(0, 1))
        else:
            prism(t, (x, y), 3.2, 1.5, tall * 0.6, 7, TREE_A if placed % 2 else TREE_B, r1=1.1, a0=rnd.uniform(0, 1))
            prism(t, (x, y), 2.2, tall * 0.6, tall * 0.95, 7, TREE_B if placed % 2 else TREE_A, r1=0.2, a0=rnd.uniform(0, 1))
        placed += 1
    build(t, "DECO_ParkCinemaTrees")
    INFO["trees"] = placed

    # Stars on a dome, the moon, a far town's lights on the hills.
    s = MB()
    for i in range(150):
        a, el = rnd.uniform(0, 2 * math.pi), math.radians(rnd.uniform(14, 78))
        R = 420.0
        c = Vector((R * math.cos(el) * math.cos(a), R * math.cos(el) * math.sin(a) - 45, R * math.sin(el)))
        n = (Vector((0, -45, 0)) - c).normalized()
        u = n.cross(Vector((0, 0, 1))).normalized()
        v = u.cross(n).normalized()
        k = rnd.uniform(0.6, 1.5)
        s.face([tuple(c + u * k), tuple(c + v * k), tuple(c - u * k), tuple(c - v * k)], LENS if i % 3 else CREAM, hint=tuple(n))
    # The moon, over the back-left of the lot from the screen's side, seen by drivers leaving the screen behind them.
    c = Vector((-150.0, -340.0, 170.0))
    n = (Vector((0, -45, 10)) - c).normalized()
    u = n.cross(Vector((0, 0, 1))).normalized()
    v = u.cross(n).normalized()
    N = 18
    s.face([tuple(c + u * (15 * math.cos(2 * math.pi * i / N)) + v * (15 * math.sin(2 * math.pi * i / N))) for i in range(N)], LENS, hint=tuple(n))
    for i in range(70):
        a = rnd.uniform(0, 2 * math.pi)
        R = rnd.uniform(285, 305)
        c = Vector((R * math.cos(a), R * math.sin(a) - 45, rnd.uniform(5, 14)))
        n = (Vector((0, -45, 0)) - c).normalized()
        u = n.cross(Vector((0, 0, 1))).normalized()
        s.face([tuple(c - u * 0.5 - Vector((0, 0, 0.3))), tuple(c + u * 0.5 - Vector((0, 0, 0.3))), tuple(c + u * 0.5 + Vector((0, 0, 0.3))), tuple(c - u * 0.5 + Vector((0, 0, 0.3)))],
               WARM if i % 2 else LAMP, hint=tuple(n))
    ob = build(s, "GLOW_ParkCinemaSky")
    return ob


# ---------------------------------------------------------------- markers
def markers(bays, lamps):
    for i, b in enumerate(bays):
        mk("MK_BAY_%03d" % i, (b["mid"][0], b["mid"][1], b["z"]), face_dir_deg(b["into"][0], b["into"][1]))
    TAB = [(-9, -6), (9, -6), (-3, -13), (3, -13), (-15, -13), (15, -13), (-21, -6), (21, -6),
           (-3, -6), (3, -6), (-9, -13), (9, -13), (-15, -6), (15, -6), (-21, -13), (21, -13)]
    for i, (x, y) in enumerate(TAB):
        mk("MK_SPAWN_%02d" % (i + 1), (x, y, 0.65), face_dir_deg(0.0, -1.0))
    for i, p in enumerate(lamps):
        mk("MK_LAMP_%02d" % i, p)
    mk("MK_ParkCinemaPostFront", (0.0, 0.0, 0.0))   # no turn: its forward tells which way the post template's speaker looks
    mk("MK_ParkCinemaLens", (LENS_AT[0], LENS_AT[1], LENS_AT[2]))
    mk("MK_ParkCinemaScreen", (0.0, SCREEN_Y0 + 0.6, (SCREEN_Z0 + SCREEN_Z1) / 2))
    for side in (-1, 1):
        mk("MK_ParkCinemaMarqueeLight_%s" % ("L" if side < 0 else "R"), (side * 50.0, -9.0, 13.0))
    mk("MK_ParkCinemaStandLight", (0.0, STAND_Y1 + 3.0, row_height(ROWS - 1) + 3.2))
    INFO["spawns"] = TAB


def checks(bays):
    """The numbers a bay needs: on its flat band, inside the fence, its way in on its own aisle, none overlapping."""
    by_row = {}
    worst_radial = 0.0
    worst_wall, worst_mouth = 1e9, 1e9
    bad_mouth = 0
    for b in bays:
        by_row[b["row"]] = by_row.get(b["row"], 0) + 1
        R = row_radius(b["row"])
        for c in b["corners"]:
            worst_radial = max(worst_radial, abs(math.hypot(*c) - R))
            worst_wall = min(worst_wall, wall_clearance(*c))
        worst_mouth = min(worst_mouth, wall_clearance(*b["mouth"]))
        rm = math.hypot(*b["mouth"])
        lo, hi = R + BAND_HALF, R + BAND_HALF + AISLE
        if not lo <= rm <= hi:
            bad_mouth += 1
    overlaps = sum(1 for i in range(len(bays)) for j in range(i) if polys_overlap(bays[i]["corners"], bays[j]["corners"]))
    INFO["bays"] = {"count": len(bays), "by_row": by_row, "max_radial_from_row_mid": round(worst_radial, 3), "band_half": BAND_HALF,
                    "min_corner_to_side_fence": round(worst_wall, 2), "min_mouth_to_side_fence": round(worst_mouth, 2),
                    "mouth_off_aisle": bad_mouth, "overlapping_pairs": overlaps}
    # Lamp posts (the only fixed things among the rows): clear of every bay by a car's door.
    def to_bay(p, b):
        rx, ry = p[0] - b["mid"][0], p[1] - b["mid"][1]
        along = abs(rx * b["into"][0] + ry * b["into"][1]) - BAY_D / 2
        across = abs(rx * b["right"][0] + ry * b["right"][1]) - BAY_W / 2
        return max(along, across)
    gap = 1e9
    for k, th in lamp_spots():
        c = polar(th, row_radius(k) - BAND_HALF + 0.5)
        gap = min(gap, min(to_bay(c, b) for b in bays))
    INFO["lamp_post_min_to_bay"] = round(gap, 2)
    # Starts: none in a bay, 5 m apart at least.
    T = INFO["spawns"]
    INFO["spawn_min_gap"] = round(min(math.hypot(a[0] - b[0], a[1] - b[1]) for i, a in enumerate(T) for b in T[:i]), 2)
    INFO["spawn_min_to_bay"] = round(min(math.hypot(a[0] - b["mid"][0], a[1] - b["mid"][1]) for a in T for b in bays), 2)
    INFO["ramp_deg"] = round(math.degrees(math.atan2(RISE, RAMP)), 2)
    INFO["rows"] = [{"R": round(row_radius(k), 2), "h": row_height(k)} for k in range(ROWS)]
    INFO["extent_x"] = round(max(abs(b["mid"][0]) for b in bays), 1)
    INFO["extent_y"] = round(min(b["mid"][1] for b in bays), 1)


def main():
    rnd = random.Random(1957)
    bays = make_bays()
    terraces()
    paint_bays(bays)
    speaker_post()
    lamps = lamp_posts()
    bulbs_a, bulbs_b = fence(rnd)
    cage()
    screen()
    stand()
    marquee(50.0, "SİNEMA", 0.36, bulbs_a, bulbs_b)
    marquee(-50.0, "AÇIK HAVA", 0.26, bulbs_a, bulbs_b)
    build(bulbs_a, "GLOW_ParkCinemaBulbsA")
    build(bulbs_b, "GLOW_ParkCinemaBulbsB")
    surroundings(rnd)
    markers(bays, lamps)
    checks(bays)

    new = L.finish(OUT_BLEND)
    per, total = L.stats()
    INFO["new_palette_cells"] = new
    INFO["tris_total"] = total
    INFO["tris"] = per
    INFO["snapped"] = {k: v for k, v in _snap.items() if k != v}

    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump(INFO, f, indent=1, default=str)
    print("BUILD_INFO tris=%d new_cells=%s bays=%d" % (total, new, len(bays)))
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))


main()
