# Sumo "Dev Pikap": a giant vinyl turntable in a night club (retheme of ARENA 01 dohyo, MapPlan 3.2 #1).
#
# The round floor is the record (ROAD_pikap_record, 41 m across, its lip out to 21.1 m), turning slowly in game
# (6 deg/s, SumoPikapMotion) on its aluminium platter (ANIM_pikap_platter, strobe dots on the rim). The tonearm
# (ANIM_pikap_tonearm, pivot outside the record) sweeps in from its rest to the label every 25 s: it carries two convex
# collider boxes (COL_pikap_tonearm_*). The label is the hill ring (r 6). Outside: the DJ booth (DECO_pikap_booth, its
# LED front and gear), four speaker towers that pulse on the beat (ANIM_pikap_speaker_*), laser fans on them and on the
# booth (ANIM_pikap_laser_*). 40 m below: the club - a dance floor of lit tiles, the crowd, a balcony ring, a bar,
# the hall's walls with neon, a big equalizer screen (ANIM_pikap_eq_*) and a neon record logo, moving-head beams
# reaching up past the arena (ANIM_pikap_beam_*), a truss ring with cans above.
# No colliders on anything outside the record and the tonearm: a car knocked off falls to the kill plane (8 m down).
#
# Use:
#   standalone: blender -b --factory-startup --python SumoPikap.py            (blend + FBX + report)
#               blender -b --factory-startup --python SumoPikap.py -- render  (preview renders of the saved blend)
#   in build_sumo.py: import SumoPikap; spec entry (1, "pikap", SumoPikap.a01)
import sys, os, math, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy
from mathutils import Vector
import arena_lib as L
from arena_lib import MB, mk
import sumo_lib as S

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SumoPikap.blend")
OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "SumoPikap.fbx")
OUT_REPORT = os.path.join(HERE, "sumo_pikap_report.json")
OUT_REN = os.path.join(BASE, "ArtSource", "Renders")

# ---------------------------------------------------------------- palette guard (never add cells to the shared palette)
# Only while this arena builds (build_sumo.py builds the other arenas in the same process with their own colours).
def _guarded(fn):
    def run(*a, **kw):
        orig = L.cell_of
        def cell_of(h):
            n = len(L._P["new"])
            c = orig(h)
            if len(L._P["new"]) != n:
                raise RuntimeError("SumoPikap: colour %s is not a palette cell" % h)
            return c
        L.cell_of = cell_of
        try:
            return fn(*a, **kw)
        finally:
            L.cell_of = orig
    return run

# palette cells (as they are in Art/City/city_palette.png today)
VINYL = ["18181a", "1f1f24", "1c1c1e", "1f1f24"]
VIN_SMOOTH, VIN_GAP, VIN_EDGE = "29292e", "333339", "18181a"
RED, CREAM, WHITE, YELLOW = "d91f1f", "f4ecd8", "f2f2ed", "f5cc1a"
ALU, ALU_D, CHROME, STEEL = "c9cdd2", "8f979f", "e6e6ea", "b6bdc4"
BLACK, DARK, DARK2, GREY = "18181a", "2a2a2e", "29292e", "3a3c41"
CAB = "1f1f24"
RUB, RUB2 = "1c1c1e", "2e2c2a"
CONC, CONC2, CONC3 = "232428", "3a3a40", "2a2a2e"
WOOD = "5e3419"
NEON = ["ff2bd6", "22e6ff", "7a3cff", "b859ff", "4d99ff", "f2268c"]
LAMP, LAMP2 = "ffe9a8", "ffe27a"
SKIN = ["c46a45", "f6c9a8", "9c4f32", "c66a3d"]
SHIRT = ["2a2a2e", "16223a", "1e2e52", "9e402e", "4a4d55", "24204f", "40335a", "18181a", "2f4468"]
UP = (0, 0, 1)

R_FLOOR, R_LIP, R_PLATTER = 20.5, 21.1, 20.6
HILL_R = 6.0
N = 64
PIVOT = (25.0, 0.0)
ARM_REST_DEG = 116.0          # world heading of the arm at rest (pivot -> stylus), Blender XY
ARM_LEN = 21.0                # pivot -> stylus
CLUB_Z = -40.0
HALL_R = 76.0                 # octagon circumradius (vertices within +-72 m: arenas sit 150 m apart)


# ---------------------------------------------------------------- geometry helpers
class X:
    """A face sink that rotates (about z) and moves points before handing them to a MB."""
    def __init__(self, mb, ox=0.0, oy=0.0, oz=0.0, ang=0.0):
        self.mb, self.o = mb, (ox, oy, oz)
        self.c, self.s = math.cos(ang), math.sin(ang)

    def P(self, p):
        x, y, z = p
        return (self.o[0] + self.c * x - self.s * y, self.o[1] + self.s * x + self.c * y, self.o[2] + z)

    def face(self, pts, col, hint=None, away=None):
        q = [self.P(p) for p in pts]
        if hint is not None:
            hint = (self.c * hint[0] - self.s * hint[1], self.s * hint[0] + self.c * hint[1], hint[2])
        if away is not None:
            away = self.P(away)
        return self.mb.face(q, col, hint=hint, away=away)


def box(m, x0, x1, y0, y1, z0, z1, col, top=None, skip=(), side=None):
    side = side or col
    if "+z" not in skip:
        m.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col, hint=(0, 0, 1))
    if "-z" not in skip:
        m.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], col, hint=(0, 0, -1))
    if "+x" not in skip:
        m.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], side, hint=(1, 0, 0))
    if "-x" not in skip:
        m.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], side, hint=(-1, 0, 0))
    if "+y" not in skip:
        m.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], side, hint=(0, 1, 0))
    if "-y" not in skip:
        m.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], side, hint=(0, -1, 0))


def revolve(m, cx, cy, prof, n, cols, a0=None, z=0.0):
    """Lathe about the vertical through (cx, cy). prof: (r, z) traversed bottom -> outside -> top (outward normals).
    cols: one colour per profile segment, or a function (segment, i) -> colour."""
    a0 = math.pi / n if a0 is None else a0
    for k in range(len(prof) - 1):
        (ra, za), (rb, zb) = prof[k], prof[k + 1]
        dr, dz = rb - ra, zb - za
        for i in range(n):
            t0, t1 = a0 + 2 * math.pi * i / n, a0 + 2 * math.pi * (i + 1) / n
            tm = (t0 + t1) / 2
            col = cols(k, i) if callable(cols) else cols[k % len(cols)]
            pts = [(cx + ra * math.cos(t0), cy + ra * math.sin(t0), z + za), (cx + ra * math.cos(t1), cy + ra * math.sin(t1), z + za),
                   (cx + rb * math.cos(t1), cy + rb * math.sin(t1), z + zb), (cx + rb * math.cos(t0), cy + rb * math.sin(t0), z + zb)]
            m.face(pts, col, hint=(math.cos(tm) * dz, math.sin(tm) * dz, -dr))


def basis(d):
    d = Vector(d).normalized()
    u = d.cross(Vector((0, 0, 1)))
    if u.length < 1e-4:
        u = d.cross(Vector((1, 0, 0)))
    u.normalize()
    v = d.cross(u).normalized()
    return d, u, v


def lathe(m, p0, axis, prof, n, cols, a0=None):
    """Lathe about an arbitrary axis from p0. prof: (r, d) with d along the axis; same traversal rule as revolve."""
    d, u, v = basis(axis)
    p0 = Vector(p0)
    a0 = math.pi / n if a0 is None else a0
    for k in range(len(prof) - 1):
        (ra, da), (rb, db) = prof[k], prof[k + 1]
        dr, dd = rb - ra, db - da
        for i in range(n):
            t0, t1 = a0 + 2 * math.pi * i / n, a0 + 2 * math.pi * (i + 1) / n
            tm = (t0 + t1) / 2
            rad = u * math.cos(tm) + v * math.sin(tm)
            def P(r, dd_, t):
                q = p0 + d * dd_ + (u * math.cos(t) + v * math.sin(t)) * r
                return (q.x, q.y, q.z)
            col = cols(k, i) if callable(cols) else cols[k % len(cols)]
            h = rad * dd - d * dr
            m.face([P(ra, da, t0), P(ra, da, t1), P(rb, db, t1), P(rb, db, t0)], col, hint=(h.x, h.y, h.z))


def tube(m, p0, p1, r, n, col, cap0=True, cap1=True, a0=None):
    a, b = Vector(p0), Vector(p1)
    ln = (b - a).length
    prof = ([(0.0, 0.0)] if cap0 else []) + [(r, 0.0), (r, ln)] + ([(0.0, ln)] if cap1 else [])
    lathe(m, p0, b - a, prof, n, [col], a0)


def cone(m, p0, axis, length, r0, r1, n, col):
    lathe(m, p0, axis, [(r0, 0.0), (r1, length)], n, [col])


def band(m, r0, r1, n, col, z=0.0, cx=0.0, cy=0.0, a0=0.0):
    S.band_faces(m, r0, r1, n, col if callable(col) else (lambda i: col), z=z, a0=a0, cx=cx, cy=cy)


def arc_band(m, cx, cy, r0, r1, t0, t1, steps, col, z):
    for k in range(steps):
        a = math.radians(t0 + (t1 - t0) * k / steps)
        b = math.radians(t0 + (t1 - t0) * (k + 1) / steps)
        m.face([(cx + r0 * math.cos(a), cy + r0 * math.sin(a), z), (cx + r1 * math.cos(a), cy + r1 * math.sin(a), z),
                (cx + r1 * math.cos(b), cy + r1 * math.sin(b), z), (cx + r0 * math.cos(b), cy + r0 * math.sin(b), z)], col, hint=UP)


def octagon(R, n=8, a0=math.pi / 8):
    return [(R * math.cos(a0 + 2 * math.pi * k / n), R * math.sin(a0 + 2 * math.pi * k / n)) for k in range(n)]


# ---------------------------------------------------------------- the record (floor) and platter
def build_record(root):
    mb = MB()
    m = X(mb)
    # label: cream hub, red paper, white rim (= hill ring)
    band(m, 0.45, 1.0, N, CREAM)
    band(m, 1.0, 5.55, N, RED)
    band(m, 5.55, HILL_R, N, WHITE)
    # grooves
    edges = [HILL_R, 7.0]
    gaps = [10.6, 13.9, 17.1]
    r = 7.0
    cols = []
    while r < 19.7 - 1e-6:
        g = next((x for x in gaps if r <= x < r + 0.32 + 1e-6), None)
        if g is not None and r < g:
            edges.append(g); cols.append(VINYL[len(cols) % 4]); r = g
            edges.append(g + 0.3); cols.append(VIN_GAP); r = g + 0.3
            continue
        nr = min(r + 0.32, 19.7)
        edges.append(nr); cols.append(VINYL[len(cols) % 4]); r = nr
    band(m, HILL_R, 7.0, N, VIN_SMOOTH)
    for k in range(1, len(edges) - 1):
        band(m, edges[k], edges[k + 1], N, cols[k - 1])
    band(m, 19.7, R_FLOOR, N, VIN_SMOOTH)
    # the lip: sloped up to 8 cm, its outer wall down to the record's underside, the underside out of the platter
    a0 = 0.0
    P0 = S.circle(N, R_FLOOR, a0=a0)
    P1 = S.circle(N, R_LIP, a0=a0)
    P2 = S.circle(N, R_PLATTER, a0=a0)
    for i in range(N):
        j = (i + 1) % N
        m.face([(P0[i][0], P0[i][1], 0), (P0[j][0], P0[j][1], 0), (P1[j][0], P1[j][1], 0.08), (P1[i][0], P1[i][1], 0.08)], VIN_SMOOTH, hint=UP)
        m.face([(P1[i][0], P1[i][1], 0.08), (P1[j][0], P1[j][1], 0.08), (P1[j][0], P1[j][1], -0.4), (P1[i][0], P1[i][1], -0.4)], VIN_EDGE,
               hint=(P1[i][0] + P1[j][0], P1[i][1] + P1[j][1], 0))
        m.face([(P1[i][0], P1[i][1], -0.4), (P1[j][0], P1[j][1], -0.4), (P2[j][0], P2[j][1], -0.4), (P2[i][0], P2[i][1], -0.4)], VIN_EDGE, hint=(0, 0, -1))
    # label print, 3 cm up (decal rung): a star logo, lines of "text", the side mark
    z = 0.03
    cx, cy = 0.0, 3.0
    star = [((1.3 if k % 2 == 0 else 0.55) * math.cos(math.pi / 2 + k * math.pi / 5), (1.3 if k % 2 == 0 else 0.55) * math.sin(math.pi / 2 + k * math.pi / 5)) for k in range(10)]
    for k in range(10):
        a, b = star[k], star[(k + 1) % 10]
        m.face([(cx, cy, z), (cx + a[0], cy + a[1], z), (cx + b[0], cy + b[1], z)], YELLOW, hint=UP)
    arc_band(m, 0, 0, 1.7, 1.95, 205, 335, 10, WHITE, z)
    arc_band(m, 0, 0, 2.3, 2.48, 220, 320, 8, WHITE, z)
    arc_band(m, 0, 0, 2.75, 2.9, 232, 308, 6, CREAM, z)
    arc_band(m, 0, 0, 4.4, 4.75, 200, 250, 5, WHITE, z)
    arc_band(m, 0, 0, 4.4, 4.75, 262, 340, 7, WHITE, z)
    box(m, 3.2, 4.3, -0.45, 0.45, z, z, BLACK, skip=("-z", "+x", "-x", "+y", "-y"))
    ob = mb.build("ROAD_pikap_record", parent=root)
    return ob


def build_platter(root):
    mb = MB()
    m = X(mb)
    strobe = lambda k, i: (CHROME if i % 2 == 0 else BLACK) if k == 0 else ((ALU_D if i % 2 else BLACK) if k == 2 else ALU)
    prof = [(R_PLATTER, -1.5), (R_PLATTER, -1.3), (R_PLATTER, -1.1), (R_PLATTER, -0.75), (R_PLATTER, -0.4)]
    # revolve wants bottom -> top on the outside: reverse the segment index for the colour rule
    revolve(m, 0, 0, prof, N, lambda k, i: strobe(3 - k, i), a0=0.0)
    # underside and the bearing hub
    revolve(m, 0, 0, [(4.0, -1.5), (R_PLATTER, -1.5)], N, [ALU_D], a0=0.0)
    revolve(m, 0, 0, [(0.0, -3.0), (4.0, -3.0), (4.0, -1.5)], 24, ["5a5f66", "5a5f66"])
    revolve(m, 0, 0, [(4.3, -2.2), (4.3, -1.9)], 24, [GREY])
    revolve(m, 0, 0, [(4.0, -2.2), (4.3, -2.2)], 24, [GREY])
    revolve(m, 0, 0, [(4.3, -1.9), (4.0, -1.9)], 24, [GREY])
    # the spindle through the label
    revolve(m, 0, 0, [(0.45, 0.0), (0.45, 0.4), (0.3, 0.52), (0.0, 0.52)], 16, [CHROME, CHROME, ALU])
    return mb.build("ANIM_pikap_platter", parent=root)


def build_hub(root):
    """Static column from the club floor up under the platter's hub, with glowing rings (separate glow object)."""
    mb = MB()
    m = X(mb)
    revolve(m, 0, 0, [(4.2, CLUB_Z), (4.2, CLUB_Z + 1.2), (3.0, CLUB_Z + 2.0), (3.0, -4.2), (3.6, -3.6), (3.6, -3.05), (0.0, -3.05)], 16,
            [DARK, GREY, CAB, GREY, DARK, DARK])
    ob = mb.build("DECO_pikap_hub", parent=root)
    mb = MB()
    m = X(mb)
    for k, zr in enumerate((-30.0, -22.0, -14.0, -8.0)):
        revolve(m, 0, 0, [(3.12, zr), (3.12, zr + 0.5)], 16, [NEON[k % 2]])
    mb.build("DECO_pikap_neon_hub", parent=root)
    return ob


# ---------------------------------------------------------------- tonearm
def tonearm_geo(m):
    # pivot housing (gimbal), counterweight behind, the arm tube, the headshell and cartridge at the stylus end
    revolve(m, 0, 0, [(0.0, 0.0), (1.0, 0.0), (1.0, 1.8), (0.85, 2.0), (0.7, 2.0), (0.7, 2.6), (0.4, 2.6), (0.4, 3.0), (0.0, 3.0)], 16,
            [BLACK, BLACK, GREY, ALU, ALU, CHROME, CHROME, CHROME])
    revolve(m, 0, 0, [(1.04, 0.7), (1.04, 0.95)], 16, [RED])
    tube(m, (0, 0.8, 1.1), (0, 18.45, 1.1), 0.5, 8, CHROME, cap0=False, cap1=False, a0=0.0)
    for y in (3.0, 3.35):
        tube(m, (0, y, 1.1), (0, y + 0.2, 1.1), 0.58, 8, DARK, a0=0.0)
    tube(m, (0, -0.8, 1.1), (0, -1.2, 1.1), 0.3, 8, GREY, cap0=False, cap1=False)
    tube(m, (0, -1.2, 1.1), (0, -3.0, 1.1), 0.95, 12, STEEL)
    tube(m, (0, -1.95, 1.1), (0, -2.25, 1.1), 0.99, 12, DARK, cap0=False, cap1=False)
    # headshell, angled a little like the real thing (one block; the cartridge under it, the finger lift on its side)
    box(m, -0.8, 0.8, 18.3, 21.0, 0.6, 1.2, DARK, top=GREY)
    box(m, -0.55, 0.55, 18.9, 20.5, 0.2, 0.6, RED, skip=("+z",))
    box(m, -0.35, 0.35, 19.0, 19.2, 0.62, 1.32, ALU, skip=("-z",))
    tube(m, (0.8, 20.2, 1.0), (1.0, 20.9, 1.2), 0.06, 4, CHROME, cap0=False)
    tube(m, (0, 20.3, 0.2), (0, 20.5, 0.04), 0.06, 4, CHROME, cap0=False)


def build_tonearm(root):
    ang = math.radians(ARM_REST_DEG - 90.0)
    mb = MB()
    tonearm_geo(X(mb, ang=ang))
    arm = mb.build("ANIM_pikap_tonearm", loc=(PIVOT[0], PIVOT[1], 0.0), parent=root)
    # collision: two boxes (made convex in game), a little larger than the art and never in its planes
    mb = MB()
    box(X(mb, ang=ang), -0.62, 0.62, 1.02, 18.34, 0.22, 1.66, BLACK)
    mb.build("COL_pikap_tonearm_arm", parent=arm)
    mb = MB()
    box(X(mb, ang=ang), -0.86, 0.86, 18.25, 21.05, 0.12, 1.28, BLACK)
    mb.build("COL_pikap_tonearm_head", parent=arm)
    tip = X(None, ang=ang).P((0.0, 20.4, 0.0))
    mk("MK_PIKAP_TIP", tip, parent=arm)
    return arm


def build_armbase(root):
    mb = MB()
    m = X(mb)
    revolve(m, 0, 0, [(1.6, CLUB_Z), (1.6, -2.4), (2.4, -1.0), (2.4, -0.55), (2.5, -0.5), (2.5, -0.35), (2.4, -0.3), (2.4, -0.03), (0.0, -0.03)], 12,
            [DARK, GREY, DARK, ALU, CHROME, ALU, DARK, GREY])
    # arm rest: a bracket out to the rest post under the arm (12.5 m along it), with its cradle
    a = math.radians(ARM_REST_DEG)
    px, py = 12.5 * math.cos(a), 12.5 * math.sin(a)
    tube(m, (1.8 * math.cos(a), 1.8 * math.sin(a), -0.7), (px, py, -0.7), 0.22, 6, DARK)
    tube(m, (px, py, -0.92), (px, py, 0.45), 0.2, 8, ALU, cap1=False)
    ca = X(mb, px, py, 0.0, a - math.pi / 2)
    box(ca, -0.62, 0.62, -0.3, 0.3, 0.45, 0.52, BLACK)
    box(ca, -0.62, -0.5, -0.3, 0.3, 0.52, 0.64, BLACK, skip=("-z",))
    box(ca, 0.5, 0.62, -0.3, 0.3, 0.52, 0.64, BLACK, skip=("-z",))
    # the cue lever by the pivot
    box(X(mb, 0, 0, 0, a - math.pi / 2), -1.8, -1.3, -1.6, -1.1, -0.03, 0.9, GREY, top=ALU, skip=("-z",))
    tube(X(mb, 0, 0, 0, a - math.pi / 2), (-1.55, -1.35, 0.9), (-1.55, -1.35, 1.6), 0.07, 6, CHROME, cap0=False)
    return mb.build("DECO_pikap_armbase", loc=(PIVOT[0], PIVOT[1], 0.0), parent=root)


# ---------------------------------------------------------------- speaker towers (6 x 6 x 14), front +Y toward the record
def speaker_geo(m, glow, ncol):
    box(m, -3.0, 3.0, -3.0, 3.0, 0.0, 0.5, DARK)
    box(m, -2.85, 2.85, -2.85, 2.85, 0.5, 13.5, CAB, skip=("-z", "+z"))
    box(m, -3.0, 3.0, -3.0, 3.0, 13.5, 14.0, DARK, top=GREY)
    # laser head on top
    box(m, -0.6, 0.6, -0.6, 0.6, 14.0, 14.6, GREY, top=DARK, skip=("-z",))
    # drivers
    wf = [(1.95, 0.0), (1.95, 0.12), (1.75, 0.25), (1.5, 0.22), (0.55, 0.05), (0.55, 0.08), (0.3, 0.2), (0.0, 0.22)]
    wc = [RUB, RUB, RUB, RUB2, ALU_D, ALU_D, ALU_D]
    for zc in (3.3, 7.6):
        lathe(m, (0, 2.85, zc), (0, 1, 0), wf, 16, wc)
    lathe(m, (-1.25, 2.85, 10.9), (0, 1, 0), [(r * 0.52, d * 0.6) for r, d in wf], 12, wc)
    # horn tweeter
    hx, hz = 1.35, 10.9
    o = [(hx - 0.75, hz - 0.55), (hx + 0.75, hz - 0.55), (hx + 0.75, hz + 0.55), (hx - 0.75, hz + 0.55)]
    i_ = [(hx - 0.63, hz - 0.43), (hx + 0.63, hz - 0.43), (hx + 0.63, hz + 0.43), (hx - 0.63, hz + 0.43)]
    t_ = [(hx - 0.18, hz - 0.1), (hx + 0.18, hz - 0.1), (hx + 0.18, hz + 0.1), (hx - 0.18, hz + 0.1)]
    yb, yf, yt = 2.85, 3.15, 2.92
    for k in range(4):
        j = (k + 1) % 4
        mid = ((o[k][0] + o[j][0]) / 2 - hx, (o[k][1] + o[j][1]) / 2 - hz)
        m.face([(o[k][0], yb, o[k][1]), (o[j][0], yb, o[j][1]), (o[j][0], yf, o[j][1]), (o[k][0], yf, o[k][1])], GREY, hint=(mid[0], 0, mid[1]))
        m.face([(o[k][0], yf, o[k][1]), (o[j][0], yf, o[j][1]), (i_[j][0], yf, i_[j][1]), (i_[k][0], yf, i_[k][1])], GREY, hint=(0, 1, 0))
        m.face([(i_[k][0], yf, i_[k][1]), (i_[j][0], yf, i_[j][1]), (t_[j][0], yt, t_[j][1]), (t_[k][0], yt, t_[k][1])], "4a4d55", hint=(-mid[0], 1, -mid[1]))
    m.face([(p[0], yt, p[1]) for p in t_], BLACK, hint=(0, 1, 0))
    # bass ports, corner guards, handles
    for x0, x1 in ((-2.3, -0.35), (0.35, 2.3)):
        box(m, x0, x1, 2.85, 2.91, 0.75, 1.15, BLACK, skip=("-y",))
    for sx in (-1, 1):
        for sy in (-1, 1):
            for z0, z1, sk in ((0.5, 0.95, ("-z",)), (13.05, 13.5, ("+z",))):
                xa, xb = sorted((sx * 2.68, sx * 2.95))
                ya, yb2 = sorted((sy * 2.68, sy * 2.95))
                box(m, xa, xb, ya, yb2, z0, z1, ALU_D, skip=sk)
        box(m, sx * 2.85 if sx > 0 else -2.95, 2.95 if sx > 0 else -2.85, -0.6, 0.6, 9.0, 9.3, GREY, skip=("+x",) if sx < 0 else ("-x",))
    # glow: front edge strips, a bar under the top, the laser lens
    for x0, x1 in ((-2.7, -2.45), (2.45, 2.7)):
        box(glow, x0, x1, 2.87, 2.93, 0.8, 13.2, ncol[0], skip=("-y",))
    box(glow, -2.45, 2.45, 2.87, 2.93, 12.55, 12.8, ncol[1], skip=("-y", "+x", "-x"))
    box(glow, -0.3, 0.3, 0.6, 0.66, 14.15, 14.45, ncol[1], skip=("-y",))


def build_speakers(root, meta):
    names = []
    for k in range(4):
        phi = math.radians(45 + 90 * k)
        x, y = 34.0 * math.cos(phi), 34.0 * math.sin(phi)
        ang = phi + math.pi / 2
        mb, mg = MB(), MB()
        ncol = (NEON[0], NEON[1]) if k % 2 == 0 else (NEON[1], NEON[2])
        speaker_geo(X(mb, ang=ang), X(mg, ang=ang), ncol)
        sp = mb.build("ANIM_pikap_speaker_%d" % (k + 1), loc=(x, y, -6.0), parent=root)
        mg.build("DECO_pikap_neon_spk_%d" % (k + 1), parent=sp)
        names.append(sp.name)
        # the column it stands on (static)
        mc = MB()
        c = X(mc, x, y, 0.0, ang)
        box(c, -1.6, 1.6, -1.6, 1.6, CLUB_Z, -6.05, CONC3, top=GREY, skip=("-z",))
        for z in (-30.0, -20.0, -12.0):
            box(c, -1.7, 1.7, -1.7, 1.7, z, z + 0.4, GREY)
        mc.build("DECO_pikap_spkcol_%d" % (k + 1), parent=root)
        # the laser fan on its head
        # Three separated beams read as purposeful concert lighting from the gameplay camera.
        build_laser(root, "ANIM_pikap_laser_%d" % (k + 1), (x, y, 8.3), ang, NEON[(k + 1) % 3], 3, 17.0, 14.0, 52.0)
        meta["anim"].append(sp.name)
    return names


def build_laser(root, name, at, ang, col, beams, spread, elev, length):
    mb = MB()
    m = X(mb, ang=ang)
    e = math.radians(elev)
    for b in range(beams):
        az = math.radians(-spread + 2 * spread * b / max(1, beams - 1))
        d = (math.sin(az) * math.cos(e), math.cos(az) * math.cos(e), math.sin(e))
        p0 = (d[0] * 0.75, d[1] * 0.75, d[2] * 0.75)
        p1 = (d[0] * length, d[1] * length, d[2] * length)
        tube(m, p0, p1, 0.07, 3, col, cap0=False, cap1=False)
    return mb.build(name, loc=at, parent=root)


# ---------------------------------------------------------------- DJ booth (30 x 10 x 8) and the DJ
BOOTH_Y = -36.0

def build_booth(root, meta):
    mb, mg = MB(), MB()
    m, g = X(mb), X(mg)
    # hull (no top: the deck sits on it) and deck
    box(m, -15.0, 15.0, -4.8, 4.4, -5.0, 1.6, DARK2, skip=("+z",))
    box(m, -15.4, 15.4, -5.1, 4.8, 1.6, 2.0, VIN_EDGE, top=CAB)
    # chrome corner posts on the front
    for sx in (-1, 1):
        xa, xb = sorted((sx * 14.75, sx * 15.05))
        box(m, xa, xb, 4.4, 4.6, -5.0, 1.6, ALU, skip=("-y", "+z"))
    # LED front: a still VU picture (columns of lit tiles, cyan -> violet -> magenta upward), 4 cm proud of the hull
    rnd = random.Random(5)
    cols_ = 20
    for c in range(cols_):
        x0 = -14.4 + c * 1.44
        h = int(2 + 4 * abs(math.sin(c * 0.55 + 0.4)) + rnd.random() * 1.2)
        for r in range(min(h, 6)):
            z0 = -4.6 + r * 0.98
            colr = NEON[1] if r < 2 else (NEON[2] if r < 4 else NEON[0])
            g.face([(x0, 4.44, z0), (x0 + 1.3, 4.44, z0), (x0 + 1.3, 4.44, z0 + 0.86), (x0, 4.44, z0 + 0.86)], colr, hint=(0, 1, 0))
    # deck front neon edge
    box(g, -15.4, 15.4, 4.8, 4.9, 1.65, 1.95, NEON[0], skip=("-y",))
    # turntables
    for sx in (-1, 1):
        cx, cy = sx * 9.5, -0.5
        box(m, cx - 2.6, cx + 2.6, cy - 2.1, cy + 2.1, 2.0, 2.45, ALU, top=ALU_D, skip=("-z",))
        revolve(m, cx - 0.4, cy, [(1.75, 2.45), (1.75, 2.6)], 24, [DARK])
        band(m, 0.0, 0.5, 24, RED, z=2.6, cx=cx - 0.4, cy=cy)
        band(m, 0.5, 1.75, 24, lambda i: BLACK if (i // 2) % 2 == 0 else CAB, z=2.6, cx=cx - 0.4, cy=cy)
        revolve(m, cx + 1.9, cy + 1.5, [(0.25, 2.45), (0.25, 2.8), (0.0, 2.8)], 8, [ALU, ALU])
        tube(m, (cx + 1.9, cy + 1.5, 2.72), (cx + 0.4, cy - 0.9, 2.72), 0.06, 4, CHROME)
        box(m, cx + 0.15, cx + 0.55, cy - 1.2, cy - 0.8, 2.62, 2.78, BLACK)
        box(g, cx + 2.0, cx + 2.3, cy - 1.8, cy - 1.5, 2.46, 2.46, NEON[3], skip=("-z", "+x", "-x", "+y", "-y"))
    # mixer with faders, knobs and meters
    box(m, -3.0, 3.0, -2.2, 1.8, 2.0, 2.55, GREY, top=DARK, skip=("-z",))
    for k in range(4):
        x = -1.8 + k * 1.2
        box(m, x - 0.08, x + 0.08, -1.9, -0.3, 2.55, 2.58, BLACK, skip=("-z",))
        fy = -1.6 + 0.35 * ((k * 3) % 4)
        box(m, x - 0.25, x + 0.25, fy - 0.12, fy + 0.12, 2.58, 2.75, CHROME, skip=("-z",))
        for r in range(3):
            revolve(m, x, 0.2 + r * 0.5, [(0.17, 2.55), (0.17, 2.7), (0.0, 2.7)], 8, [YELLOW if r == 0 else (RED if r == 1 else ALU), ALU])
        for s in range(5):
            colr = NEON[1] if s < 3 else (LAMP2 if s < 4 else NEON[0])
            g.face([(x + 0.32, 1.45 - s * 0.16, 2.565), (x + 0.5, 1.45 - s * 0.16, 2.565), (x + 0.5, 1.33 - s * 0.16, 2.565),
                    (x + 0.32, 1.33 - s * 0.16, 2.565)], colr, hint=UP)
    # laptop on its stand
    box(m, 3.7, 6.3, -2.6, -0.6, 2.0, 2.6, ALU_D, skip=("-z",))
    box(m, 3.9, 6.1, -2.4, -0.8, 2.6, 2.68, ALU, skip=("-z",))
    # the screen leans back (+y), facing the DJ (-y): its back, its bezel 5 cm in front, the lit screen 3 cm more
    m.face([(3.9, -0.8, 2.68), (6.1, -0.8, 2.68), (6.1, -0.35, 4.0), (3.9, -0.35, 4.0)], ALU, hint=(0, 0.95, -0.32))
    m.face([(3.9, -0.85, 2.68), (6.1, -0.85, 2.68), (6.1, -0.4, 4.0), (3.9, -0.4, 4.0)], DARK, hint=(0, -0.95, 0.32))
    sy = lambda z: -0.88 + 0.45 * (z - 2.68) / 1.32
    g.face([(4.05, sy(2.8), 2.8), (5.95, sy(2.8), 2.8), (5.95, sy(3.9), 3.9), (4.05, sy(3.9), 3.9)], NEON[4], hint=(0, -0.95, 0.32))
    # gooseneck lamps on the deck corners, laser housings on the front corners
    for sx in (-1, 1):
        tube(m, (sx * 14.2, -4.0, 2.0), (sx * 13.6, -3.0, 3.6), 0.06, 4, CHROME, cap0=False)
        revolve(m, sx * 13.6, -3.0, [(0.0, 3.35), (0.28, 3.4), (0.22, 3.7), (0.0, 3.7)], 8, [LAMP2, GREY, GREY])
        box(m, sx * 13.5 - 0.5, sx * 13.5 + 0.5, 3.6, 4.6, 2.0, 2.9, GREY, top=DARK, skip=("-z",))
        box(g, sx * 13.5 - 0.25, sx * 13.5 + 0.25, 4.6, 4.66, 2.3, 2.6, NEON[1], skip=("-y",))
    # a low monitor wedge at each end of the deck
    for sx in (-1, 1):
        wx = X(mb, sx * 14.0, 1.8, 2.0, 0)
        pts = [(-0.7, -1.0), (0.7, -1.0)]
        box(wx, -0.7, 0.7, -1.0, 1.0, 0.0, 0.5, CAB, skip=("-z",))
        wx.face([(-0.7, 1.0, 0.5), (0.7, 1.0, 0.5), (0.7, 0.2, 1.3), (-0.7, 0.2, 1.3)], CAB, hint=(0, 1, 1))
        wx.face([(-0.7, -1.0, 0.5), (0.7, -1.0, 0.5), (0.7, 0.2, 1.3), (-0.7, 0.2, 1.3)], CAB, hint=(0, -1, 1))
        wx.face([(-0.7, -1.0, 0.5), (-0.7, 1.0, 0.5), (-0.7, 0.2, 1.3)], CAB, hint=(-1, 0, 0))
        wx.face([(0.7, -1.0, 0.5), (0.7, 1.0, 0.5), (0.7, 0.2, 1.3)], CAB, hint=(1, 0, 0))
        lathe(wx, (0, 0.62, 0.92), (0, 0.8, 0.8), [(0.38, 0.0), (0.3, 0.06), (0.0, 0.1)], 10, [RUB, ALU_D])
    booth = mb.build("DECO_pikap_booth", loc=(0.0, BOOTH_Y, 0.0), parent=root)
    mg.build("DECO_pikap_neon_booth", loc=(0.0, BOOTH_Y, 0.0), parent=root)
    # supports down to the club floor
    ms = MB()
    s = X(ms, 0.0, BOOTH_Y, 0.0)
    for sx in (-12.0, 12.0):
        for sy in (-3.5, 3.0):
            truss_column(s, sx, sy, CLUB_Z, -5.02, 1.0)
    ms.build("DECO_pikap_env_supports", parent=root)
    # the booth's lasers
    for k, sx in enumerate((-1, 1)):
        build_laser(root, "ANIM_pikap_laser_%d" % (5 + k), (sx * 13.5, BOOTH_Y + 4.7, 2.45), math.radians(sx * 18.0), NEON[0] if k == 0 else NEON[3], 3, 14.0, 9.0, 56.0)
    build_dj(root)
    return booth


def lace(m, p0, p1, r, col, trim=0.12):
    """A thin brace from p0 to p1, its ends pulled in so neighbouring braces never share a face plane where they meet."""
    a, b = Vector(p0), Vector(p1)
    d = (b - a).normalized() * trim
    tube(m, tuple(a + d), tuple(b - d), r, 3, col, cap0=False, cap1=False)


def truss_column(m, cx, cy, z0, z1, w):
    h = w / 2
    for sx in (-1, 1):
        for sy in (-1, 1):
            box(m, cx + sx * h - 0.08, cx + sx * h + 0.08, cy + sy * h - 0.08, cy + sy * h + 0.08, z0, z1, ALU_D, skip=("-z",))
    z = z0 + 0.5
    k = 0
    while z + 2.0 < z1:
        for (ax, ay, bx, by) in ((-h, -h, h, -h), (h, -h, h, h), (h, h, -h, h), (-h, h, -h, -h)):
            if k % 2 == 0:
                lace(m, (cx + ax, cy + ay, z), (cx + bx, cy + by, z + 2.0), 0.05, ALU_D)
            else:
                lace(m, (cx + ax, cy + ay, z + 2.0), (cx + bx, cy + by, z), 0.05, ALU_D)
        z += 2.0
        k += 1


def build_dj(root):
    mb, mg = MB(), MB()
    m, g = X(mb), X(mg)
    box(m, -0.95, 0.95, -0.55, 0.55, 0.0, 2.6, "16223a", skip=("-z",))           # hoodie
    box(m, -0.7, 0.7, 0.55, 0.62, 0.6, 1.6, "2f4468", skip=("-y",))              # pocket
    box(m, -0.2, 0.2, -0.2, 0.2, 2.6, 2.75, SKIN[0], skip=("-z", "+z"))         # neck
    box(m, -0.45, 0.45, -0.45, 0.45, 2.75, 3.55, SKIN[0], skip=("+z",))          # head
    box(m, -0.5, 0.5, -0.5, 0.42, 3.55, 3.8, BLACK)                              # cap
    box(m, -0.45, 0.45, 0.42, 0.95, 3.55, 3.62, BLACK, skip=("-y",))             # its peak
    box(m, -0.2, 0.2, 0.45, 0.52, 2.98, 3.08, BLACK, skip=("-y",))               # shades
    box(m, -0.38, -0.05, 0.45, 0.5, 3.05, 3.2, BLACK, skip=("-y",))
    box(m, 0.05, 0.38, 0.45, 0.5, 3.05, 3.2, BLACK, skip=("-y",))
    # headphones: band over the cap, cups at the ears
    for sx in (-1, 1):
        lathe(m, (sx * 0.45, 0.0, 3.15), (sx, 0, 0), [(0.32, 0.0), (0.32, 0.18), (0.0, 0.18)], 10, [BLACK, BLACK])
        lathe(g, (sx * 0.65, 0.0, 3.15), (sx, 0, 0), [(0.2, 0.0), (0.0, 0.0)], 10, [NEON[0]])
        xa, xb = sorted((sx * 0.51, sx * 0.57))
        box(m, xa, xb, -0.08, 0.08, 3.4, 3.95, GREY, skip=("+z",))
    box(m, -0.57, 0.57, -0.08, 0.08, 3.95, 4.05, GREY)
    # arms: right one up with the hand high, left one down to the mixer
    box(m, 0.93, 1.3, -0.2, 0.2, 2.0, 4.3, "16223a", skip=("+z",))
    box(m, 0.97, 1.28, -0.18, 0.18, 4.3, 4.65, SKIN[0])
    box(m, -1.3, -0.93, -0.2, 0.2, 1.1, 2.5, "16223a")
    # the forearm reaching down to the mixer (its inner side 4 cm off the hoodie)
    m.face([(-1.3, 0.2, 1.1), (-0.99, 0.2, 1.1), (-0.99, 1.6, 0.6), (-1.3, 1.6, 0.6)], "16223a", hint=(0, 0, 1))
    m.face([(-1.3, -0.2, 1.1), (-0.99, -0.2, 1.1), (-0.99, 1.6, 0.3), (-1.3, 1.6, 0.3)], "16223a", hint=(0, 0, -1))
    m.face([(-1.3, -0.2, 1.1), (-1.3, 0.2, 1.1), (-1.3, 1.6, 0.6), (-1.3, 1.6, 0.3)], "16223a", hint=(-1, 0, 0))
    m.face([(-0.99, -0.2, 1.1), (-0.99, 0.2, 1.1), (-0.99, 1.6, 0.6), (-0.99, 1.6, 0.3)], "16223a", hint=(1, 0, 0))
    box(m, -1.3, -0.99, 1.6, 1.95, 0.3, 0.6, SKIN[0], skip=("-y",))
    dj = mb.build("ANIM_pikap_dj", loc=(0.0, BOOTH_Y - 3.4, 2.0), parent=root)
    mg.build("DECO_pikap_neon_dj", parent=dj)
    return dj


# ---------------------------------------------------------------- the club below
def build_club(root, meta, rnd):
    names = []
    # floor: a 12 x 12 dance floor of 6 m tiles (lit ones glow), concrete out to the octagon walls
    mf, mn = MB(), MB()
    f, n = X(mf), X(mn)
    T, HALF = 6.0, 36.0
    for ix in range(12):
        for iy in range(12):
            x0, y0 = -HALF + ix * T, -HALF + iy * T
            lit = ((ix * 7 + iy * 3) % 5) in (0, 2) and not (abs(x0 + 3) < 6 and abs(y0 + 3) < 6)
            pts = [(x0, y0, CLUB_Z), (x0 + T, y0, CLUB_Z), (x0 + T, y0 + T, CLUB_Z), (x0, y0 + T, CLUB_Z)]
            if lit:
                n.face(pts, NEON[(ix + 2 * iy) % len(NEON)], hint=UP)
            else:
                f.face(pts, CONC if (ix + iy) % 2 else CONC3, hint=UP)
    oct_ = octagon(HALL_R)
    sq = lambda t: _ray_square(t, HALF)
    oc = lambda t: _ray_poly(t, oct_)
    angs = [math.radians(22.5 * k) for k in range(16)]
    for k in range(16):
        a, b = angs[k], angs[(k + 1) % 16]
        # the square's edge between two ray samples: add its tile vertices so the ring meets the tiles (no T-junctions)
        sa, sb = sq(a), sq(b)
        inner = _square_path(sa, sb, HALF, T)
        oa, ob_ = oc(a), oc(b)
        # quads between the square's points and matching points along the octagon's edge (all convex)
        nq = len(inner) - 1
        outer = [_lerp2(oa, ob_, q / nq) for q in range(nq + 1)]
        for q in range(nq):
            f.face([(inner[q][0], inner[q][1], CLUB_Z), (inner[q + 1][0], inner[q + 1][1], CLUB_Z),
                    (outer[q + 1][0], outer[q + 1][1], CLUB_Z), (outer[q][0], outer[q][1], CLUB_Z)], CONC2 if k % 2 else CONC, hint=UP)
    names.append(mf.build("DECO_pikap_env_floor", parent=root).name)

    # walls: octagon, inward faces in bands; a balcony ring at -14 with a railing; neon tubes; the cap on top
    mw = MB()
    w = X(mw)
    zb = [CLUB_Z, -30.0, -15.2, 4.0, 16.0]
    wc = [CONC3, CONC, CONC3, CONC]
    for k in range(8):
        a, b = oct_[k], oct_[(k + 1) % 8]
        cx, cy = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        for j in range(4):
            w.face([(a[0], a[1], zb[j]), (b[0], b[1], zb[j]), (b[0], b[1], zb[j + 1]), (a[0], a[1], zb[j + 1])], wc[j], hint=(-cx, -cy, 0))
        # cap
        a2, b2 = (a[0] * 1.02, a[1] * 1.02), (b[0] * 1.02, b[1] * 1.02)
        w.face([(a[0], a[1], 16.0), (b[0], b[1], 16.0), (b2[0], b2[1], 16.0), (a2[0], a2[1], 16.0)], DARK, hint=UP)
    # balcony slab (top -14, fascia down to -15.2)
    inn = octagon(HALL_R - 8.0)
    for k in range(8):
        a, b, ia, ib = oct_[k], oct_[(k + 1) % 8], inn[k], inn[(k + 1) % 8]
        w.face([(ia[0], ia[1], -14.0), (ib[0], ib[1], -14.0), (b[0], b[1], -14.0), (a[0], a[1], -14.0)], "45423d", hint=UP)
        w.face([(ia[0], ia[1], -15.2), (ib[0], ib[1], -15.2), (b[0], b[1], -15.2), (a[0], a[1], -15.2)], CONC3, hint=(0, 0, -1))
        cx, cy = (ia[0] + ib[0]) / 2, (ia[1] + ib[1]) / 2
        w.face([(ia[0], ia[1], -15.2), (ib[0], ib[1], -15.2), (ib[0], ib[1], -14.0), (ia[0], ia[1], -14.0)], DARK, hint=(-cx, -cy, 0))
        # railing: posts and a top rail, a little inside the edge
        ra, rb = _lerp2(ia, a, 0.06), _lerp2(ib, b, 0.06)
        steps = 7
        for s in range(steps + 1):
            p = _lerp2(ra, rb, s / steps)
            tube(w, (p[0], p[1], -14.0), (p[0], p[1], -12.9), 0.07, 4, ALU_D, cap0=False, cap1=False)
        ta, tb = _lerp2(ra, rb, 0.012), _lerp2(ra, rb, 0.988)
        tube(w, (ta[0], ta[1], -12.9), (tb[0], tb[1], -12.9), 0.09, 4, ALU)
    names.append(mw.build("DECO_pikap_env_walls", parent=root).name)

    # neon on the walls, under the balcony edge, and the record logo behind the booth
    for k in range(8):
        a, b = oct_[k], oct_[(k + 1) % 8]
        cx, cy = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        inw = Vector((-cx, -cy, 0)).normalized()
        a3, b3 = Vector((a[0], a[1], 0)) + inw * 0.4, Vector((b[0], b[1], 0)) + inw * 0.4
        sh = (b3 - a3) * 0.04
        for z, col in ((-2.0, NEON[k % 6]), (10.0, NEON[(k + 3) % 6]), (-24.0, NEON[(k + 1) % 6])):
            tube(n, (a3.x + sh.x, a3.y + sh.y, z), (b3.x - sh.x, b3.y - sh.y, z), 0.18, 4, col)
        ia, ib = inn[k], inn[(k + 1) % 8]
        ii = Vector((-(ia[0] + ib[0]) / 2, -(ia[1] + ib[1]) / 2, 0)).normalized() * 0.12
        qa, qb = _lerp2(ia, ib, 0.03), _lerp2(ia, ib, 0.97)
        tube(n, (qa[0] + ii.x, qa[1] + ii.y, -14.6), (qb[0] + ii.x, qb[1] + ii.y, -14.6), 0.1, 4, NEON[(k + 2) % 6])
    # the logo: a neon vinyl on the wall behind the booth (wall at -Y)
    lg = X(mn, 0.0, -(HALL_R * math.cos(math.pi / 8)) + 0.6, 6.0)
    for r, col, seg in ((10.0, NEON[0], 32), (6.5, NEON[2], 24), (2.4, LAMP2, 16)):
        pts = [(r * math.cos(2 * math.pi * s / seg), 0.0, r * math.sin(2 * math.pi * s / seg)) for s in range(seg)]
        for s in range(seg):
            tube(lg, pts[s], pts[(s + 1) % seg], 0.22, 4, col, cap0=False, cap1=False, a0=0.0)
    tube(lg, (0, 0, 0), (7.5, 0, 7.0), 0.22, 4, NEON[1], cap0=False, cap1=False, a0=0.0)   # a tonearm stroke across it
    # the bar on the +X wall: counter, bottles glowing on the back shelf
    mbar = MB()
    xW = HALL_R * math.cos(math.pi / 8)
    bx = X(mbar, xW, 0.0, 0.0)
    box(bx, -6.8, -4.8, -14.0, 14.0, CLUB_Z, CLUB_Z + 1.2, WOOD, skip=("-z", "+z"))
    box(bx, -7.0, -4.6, -14.2, 14.2, CLUB_Z + 1.2, CLUB_Z + 1.4, BLACK, top=CAB)
    box(bx, -2.6, -0.4, -13.0, 13.0, CLUB_Z, CLUB_Z + 6.0, CAB, skip=("-z",))
    for s in range(3):
        box(bx, -2.9, -2.6, -13.0, 13.0, CLUB_Z + 1.5 + s * 1.5, CLUB_Z + 1.62 + s * 1.5, ALU_D, skip=("+x",))
        for q in range(22):
            y = -12.0 + q * 1.1 + (s % 2) * 0.4
            colr = [LAMP2, NEON[0], NEON[1], NEON[3], "ff591a"][(q + s) % 5]
            box(X(mn), xW - 2.85 + 0.0, xW - 2.65, y - 0.16, y + 0.16, CLUB_Z + 1.62 + s * 1.5, CLUB_Z + 2.2 + s * 1.5 + 0.1 * (q % 3), colr, skip=("-z",))
    # stools
    for q in range(9):
        y = -12.0 + q * 3.0
        revolve(bx, -9.0, y, [(0.1, CLUB_Z), (0.1, CLUB_Z + 0.9), (0.45, CLUB_Z + 0.9), (0.45, CLUB_Z + 1.0), (0.0, CLUB_Z + 1.0)], 8, [CHROME, RED, RED, RED])
    names.append(mbar.build("DECO_pikap_env_bar", parent=root).name)
    names.append(mn.build("DECO_pikap_env_neon", parent=root).name)

    # the screen on the +Y wall with its equalizer bars (ANIM: scaled on the beat)
    msc = MB()
    yW = HALL_R * math.cos(math.pi / 8)
    sc = X(msc, 0.0, yW, 0.0)
    box(sc, -19.0, 19.0, -1.2, -0.2, -8.6, 10.6, DARK, skip=("+y",))
    box(sc, -18.0, 18.0, -1.3, -1.2, -7.6, 9.6, BLACK, skip=("+y",))
    names.append(msc.build("DECO_pikap_env_screen", parent=root).name)
    for b in range(16):
        me = MB()
        x0 = -16.6 + b * 2.2
        box(X(me), -0.8, 0.8, -0.15, 0.15, 0.0, 16.4, NEON[[1, 1, 4, 2, 2, 3, 0, 0][b % 8]], skip=("-z",))
        meta["anim"].append(me.build("ANIM_pikap_eq_%d" % (b + 1), loc=(x0 + 0.8, yW - 1.6, -7.4), parent=root).name)

    return names


def _lerp2(a, b, t):
    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)


def _ray_square(t, h):
    c, s = math.cos(t), math.sin(t)
    k = h / max(abs(c), abs(s))
    return (c * k, s * k)


def _ray_poly(t, poly):
    c, s = math.cos(t), math.sin(t)
    best = None
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        ex, ey = b[0] - a[0], b[1] - a[1]
        den = c * ey - s * ex
        if abs(den) < 1e-12:
            continue
        u = (a[0] * ey - a[1] * ex) / den
        v = (a[0] * s - a[1] * c) / den
        if u > 0 and -1e-9 <= v <= 1 + 1e-9:
            if best is None or u < best:
                best = u
    return (c * best, s * best)


def _square_path(a, b, h, T):
    """Points along the square's boundary from a to b (ccw), including the tile grid's vertices in between."""
    def param(p):
        x, y = p
        if abs(x - h) < 1e-6 and y > -h + 1e-9:
            return (y + h)                 # right edge going up: 0..2h
        if abs(y - h) < 1e-6:
            return 2 * h + (h - x)         # top edge going left
        if abs(x + h) < 1e-6:
            return 4 * h + (h - y)         # left edge going down
        return 6 * h + (x + h)             # bottom edge going right
    def point(s):
        s %= 8 * h
        if s < 2 * h:
            return (h, -h + s)
        if s < 4 * h:
            return (h - (s - 2 * h), h)
        if s < 6 * h:
            return (-h, h - (s - 4 * h))
        return (-h + (s - 6 * h), -h)
    sa, sb = param(a), param(b)
    if sb <= sa:
        sb += 8 * h
    pts = [a]
    s = (math.floor(sa / T + 1e-9) + 1) * T
    while s < sb - 1e-6:
        pts.append(point(s))
        s += T
    pts.append(b)
    return pts


def build_crowd(root, rnd):
    mb, mg = MB(), MB()
    m, g = X(mb), X(mg)
    blockers = [(0, 0, 6.0), (PIVOT[0], PIVOT[1], 2.4)]
    for k in range(4):
        phi = math.radians(45 + 90 * k)
        blockers.append((34 * math.cos(phi), 34 * math.sin(phi), 3.2))
    for sx in (-12.0, 12.0):
        for sy in (-3.5, 3.0):
            blockers.append((sx, BOOTH_Y + sy, 1.4))
    for k in range(8):
        phi = math.radians(22.5 + 45 * k)
        blockers.append((58 * math.cos(phi), 58 * math.sin(phi), 2.4))
    xW = HALL_R * math.cos(math.pi / 8)
    count = 0
    sp = 1.5
    nx = int(64 / sp)
    for ix in range(-nx, nx + 1):
        for iy in range(-nx, nx + 1):
            x = ix * sp + rnd.uniform(-0.3, 0.3)
            y = iy * sp + rnd.uniform(-0.3, 0.3)
            r = math.hypot(x, y)
            if r < 22.5 or r > 64.0 or x > xW - 9.6:
                continue
            if any(math.hypot(x - bx, y - by) < br for bx, by, br in blockers):
                continue
            # densest in front of the booth (but not under it) and by the bar
            front = math.exp(-((math.atan2(y, x) + math.pi / 2) ** 2) / 0.5)
            near_bar = 1.0 if x > xW - 16 and abs(y) < 14 else 0.0
            p = 0.035 + 0.42 * front * (1.0 if r > 42.0 else 0.25) + 0.22 * near_bar
            if rnd.random() > p:
                continue
            if abs(y - BOOTH_Y) < 6.0 and abs(x) < 16.5:
                continue
            person(m, g, rnd, x, y, CLUB_Z, count)
            count += 1
    # balcony crowd
    for k in range(8):
        a, b = octagon(HALL_R)[k], octagon(HALL_R)[(k + 1) % 8]
        ia, ib = octagon(HALL_R - 8.0)[k], octagon(HALL_R - 8.0)[(k + 1) % 8]
        for s in range(18):
            if rnd.random() < 0.45:
                continue
            t = (s + 0.5) / 18
            p = _lerp2(_lerp2(ia, a, 0.25 + 0.15 * rnd.random()), _lerp2(ib, b, 0.25), t)
            person(m, g, rnd, p[0], p[1], -14.0, count)
            count += 1
    mb.build("DECO_pikap_env_crowd", parent=root)
    mg.build("DECO_pikap_neon_sticks", parent=root)
    return count


def person(m, g, rnd, x, y, z, k):
    sc, sk = rnd.choice(SHIRT), rnd.choice(SKIN)
    ht = 1.0 + 0.004 * (k % 37) + rnd.uniform(0.0, 0.12)
    ang = rnd.uniform(0, 2 * math.pi)
    p = X(m, x, y, z, ang)
    box(p, -0.3, 0.3, -0.2, 0.2, 0.0, ht, sc, skip=("-z",))
    box(p, -0.17, 0.17, -0.17, 0.17, ht, ht + 0.34, sk, skip=("-z",))
    pose = rnd.random()
    if pose < 0.55:        # both hands up
        for sx in (-1, 1):
            xa, xb = (0.3, 0.44) if sx > 0 else (-0.44, -0.3)
            box(p, xa, xb, -0.07, 0.07, ht - 0.25, ht + 0.6, sc if rnd.random() < 0.5 else sk, skip=("-x",) if sx > 0 else ("+x",))
        if rnd.random() < 0.35:
            q = X(g, x, y, z, ang)
            box(q, 0.33, 0.41, -0.04, 0.04, ht + 0.6, ht + 0.95, NEON[k % len(NEON)], skip=("-z",))
    elif pose < 0.75:      # one up
        box(p, 0.3, 0.44, -0.07, 0.07, ht - 0.25, ht + 0.6, sc, skip=("-x",))


def build_beams(root, meta):
    mf = MB()
    for k in range(8):
        phi = math.radians(22.5 + 45 * k)
        x, y = 58 * math.cos(phi), 58 * math.sin(phi)
        # fixture: base, yoke, head (static), the beam leaves the head
        f = X(mf, x, y, CLUB_Z, phi)
        box(f, -0.9, 0.9, -0.9, 0.9, 0.0, 0.5, DARK, top=GREY, skip=("-z",))
        box(f, -0.75, -0.6, -0.2, 0.2, 0.5, 1.6, GREY, skip=("-z",))
        box(f, 0.6, 0.75, -0.2, 0.2, 0.5, 1.6, GREY, skip=("-z",))
        tube(f, (0.0, 0.0, 0.85), (-0.25, 0.0, 1.95), 0.5, 10, CAB)
        mb = MB()
        b = X(mb, ang=phi)
        t = math.radians(12.0)
        d = (-math.sin(t), 0.0, math.cos(t))
        cone(b, (d[0] * 0.2, 0.0, d[2] * 0.2), d, 78.0, 0.38, 3.4, 8, [LAMP, NEON[3], NEON[1], LAMP, NEON[0], LAMP, NEON[1], NEON[3]][k])
        meta["anim"].append(mb.build("ANIM_pikap_beam_%d" % (k + 1), loc=(x, y, CLUB_Z + 1.2), parent=root).name)
    mf.build("DECO_pikap_env_fixtures", parent=root)


def build_truss(root):
    mb, mg = MB(), MB()
    m, g = X(mb), X(mg)
    R, z0, h = 36.0, 22.0, 1.2
    P = octagon(R)
    PI = octagon(R - h)
    for k in range(8):
        a, b, ia, ib = P[k], P[(k + 1) % 8], PI[k], PI[(k + 1) % 8]
        for (p, q) in ((a, b), (ia, ib)):
            for z in (z0, z0 + h):
                pa, pb = _lerp2(p, q, 0.004), _lerp2(p, q, 0.996)
                tube(m, (pa[0], pa[1], z), (pb[0], pb[1], z), 0.09, 4, ALU_D)
        steps = 12
        for s in range(steps):
            t0, t1 = s / steps, (s + 1) / steps
            for (p, q) in ((a, b), (ia, ib)):
                u, v = _lerp2(p, q, t0), _lerp2(p, q, t1)
                lo, hi = (z0, z0 + h) if s % 2 == 0 else (z0 + h, z0)
                lace(m, (u[0], u[1], lo), (v[0], v[1], hi), 0.045, ALU_D)
        # corner block, cable up, two cans hanging under each side
        for s in range(0, steps + 1, 2):
            u, v = _lerp2(a, b, s / steps), _lerp2(ia, ib, s / steps)
            for z in (z0, z0 + h):
                lace(m, (u[0], u[1], z), (v[0], v[1], z), 0.045, ALU_D)
        tube(m, ((a[0] + ia[0]) / 2, (a[1] + ia[1]) / 2, z0 + h), ((a[0] + ia[0]) / 2, (a[1] + ia[1]) / 2, 70.0), 0.05, 3, BLACK, cap0=False, cap1=False)
        for t in (0.33, 0.67):
            c = _lerp2(_lerp2(a, ia, 0.5), _lerp2(b, ib, 0.5), t)
            box(m, c[0] - 0.12, c[0] + 0.12, c[1] - 0.12, c[1] + 0.12, z0 - 0.3, z0 - 0.05, GREY)
            tilt = Vector((-c[0], -c[1], -40.0)).normalized()
            p0 = Vector((c[0], c[1], z0 - 0.35))
            lathe(m, p0, tilt, [(0.0, -0.2), (0.42, -0.2), (0.42, 0.7), (0.5, 0.75), (0.5, 0.8)], 10, [DARK, CAB, GREY, GREY])
            q = p0 + tilt * 0.81
            lathe(g, (q.x, q.y, q.z), tilt, [(0.42, 0.0), (0.0, 0.0)], 10, [LAMP])
    mb.build("DECO_pikap_env_truss", parent=root)
    mg.build("DECO_pikap_neon_cans", parent=root)


# ---------------------------------------------------------------- arena entry point (build_sumo.py spec signature)
@_guarded
def a01(nn, root, ctx):
    tag = "pikap"
    rnd = random.Random(1969)
    meta = dict(nn=nn, name=tag, road=[], solid=[], deco=[], rot=[], brk=[], env=[], island=[], obstacles=[], flush_ok=[], anim=[])
    meta["road"].append(build_record(root).name)
    meta["anim"].append(build_platter(root).name)
    meta["deco"].append(build_hub(root).name)
    arm = build_tonearm(root)
    meta["anim"].append(arm.name)
    meta["obstacles"].append(arm.name)
    meta["deco"].append(build_armbase(root).name)
    build_speakers(root, meta)
    meta["deco"].append(build_booth(root, meta).name)
    meta["env"] += build_club(root, meta, rnd)
    meta["crowd"] = build_crowd(root, rnd)
    build_beams(root, meta)
    build_truss(root)
    TH, RS = 45.0, 12.5
    spawns = S.ring_spawns(RS, TH, 0.3)
    S.markers(root, nn, spawns, hill=(0, 0, 0.0), hill_r=HILL_R)
    meta.update(spawns=spawns, hill=(0, 0, 0.0), hill_r=HILL_R, rmax=R_FLOOR, top=0.08, layout="ring", theta=TH, ring_r=RS, shifts=None,
                record_deg_s=6.0, arm_pivot=list(PIVOT), arm_rest_deg=ARM_REST_DEG, arm_len=ARM_LEN, arm_cycle_s=25.0)
    return meta


# ---------------------------------------------------------------- standalone: blend, FBX, report
def parts_report():
    out = {}
    def dims_of(names):
        lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
        tris = 0
        for nm in names:
            ob = bpy.data.objects[nm]
            mw = ob.matrix_world
            for v in ob.data.vertices:
                p = mw @ v.co
                lo = Vector((min(lo[i], p[i]) for i in range(3)))
                hi = Vector((max(hi[i], p[i]) for i in range(3)))
            tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
        return [round(hi[i] - lo[i], 2) for i in range(3)], tris
    spec = {"SumoPikapRecord": (["ROAD_pikap_record"], (41, 41, 0.4)),
            "SumoPikapTonearm": (["ANIM_pikap_tonearm"], (24, 2, 3)),
            "SumoPikapSpeaker": (["ANIM_pikap_speaker_1"], (6, 6, 14)),
            "SumoPikapBooth": (["DECO_pikap_booth"], (30, 10, 8))}
    for key, (names, dims) in spec.items():
        raw, tris = dims_of(names)
        out[key] = {"objects": names, "dims": dims, "raw_world_aabb": raw, "tris": tris}
    # the tonearm in its own frame (unrotated)
    return out


def export_fbx(path):
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')


def main_build():
    L.new_scene()
    ctx = {"brk": {}, "rnd": random.Random(11)}
    root = mk("ARENA_01_pikap", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    meta = a01(1, root, ctx)
    per, total = L.stats()
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    export_fbx(OUT_FBX)
    rep = {"total_tris": total, "objects": per, "parts": parts_report(), "meta": json.loads(json.dumps(meta)),
           "new_palette_cells": dict(L._P["new"])}
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("SUMOPIKAP tris", total, "objects", len(per), "crowd", meta.get("crowd"))


# ---------------------------------------------------------------- preview renders (small, Cycles CPU, low samples)
def main_render(which):
    bpy.ops.wm.open_mainfile(filepath=OUT_BLEND)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 20
    try:
        sc.cycles.use_denoising = True
    except Exception:
        pass
    sc.render.resolution_x, sc.render.resolution_y = 512, 320
    sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.file_format = "PNG"
    base = bpy.data.materials["M_CityPalette"]
    tex = [n for n in base.node_tree.nodes if n.type == "TEX_IMAGE"][0].image

    def glow_mat(name, strength, alpha=1.0):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = tex; t.interpolation = "Closest"
        em = nt.nodes.new("ShaderNodeEmission")
        nt.links.new(t.outputs["Color"], em.inputs["Color"])
        em.inputs["Strength"].default_value = strength
        if alpha < 1.0:
            tr = nt.nodes.new("ShaderNodeBsdfTransparent")
            mix = nt.nodes.new("ShaderNodeMixShader")
            mix.inputs[0].default_value = alpha
            nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2])
            nt.links.new(mix.outputs[0], out.inputs["Surface"])
        else:
            nt.links.new(em.outputs[0], out.inputs["Surface"])
        return m
    night = which != "day"
    if night:
        gm, bm_ = glow_mat("Glow", 3.0), glow_mat("Beam", 1.5, 0.22)
        for o in bpy.data.objects:
            if o.type != "MESH":
                continue
            if "neon" in o.name or o.name.startswith(("ANIM_pikap_laser", "ANIM_pikap_eq")):
                o.data.materials[0] = gm
            elif o.name.startswith("ANIM_pikap_beam"):
                o.data.materials[0] = bm_
    for o in bpy.data.objects:
        if o.name.startswith("COL_"):
            o.hide_render = True
    w = bpy.data.worlds.new("W")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.02, 0.012, 0.05, 1) if night else (0.7, 0.74, 0.8, 1)
    bg.inputs[1].default_value = 1.0 if night else 0.9
    sc.world = w
    def light(kind, loc, rot, energy, col, size=None):
        ld = bpy.data.lights.new("L", kind)
        ld.energy = energy
        ld.color = col
        if kind == "SPOT":
            ld.spot_size = math.radians(70)
        if kind == "SUN":
            ld.angle = 0.05
        o = bpy.data.objects.new("L", ld)
        sc.collection.objects.link(o)
        o.location = loc
        o.rotation_euler = rot
        return o
    if night:
        light("SUN", (0, 0, 50), (math.radians(30), 0, math.radians(30)), 0.25, (0.6, 0.55, 1.0))
        for (x, y, c) in ((22, 22, (1, 0.9, 0.8)), (-22, -22, (1, 0.9, 0.8)), (-22, 22, (1, 0.3, 0.85)), (22, -22, (0.3, 0.9, 1))):
            o = light("SPOT", (x, y, 24), (0, 0, 0), 60000, c)
            o.rotation_euler = (Vector((0, 0, 0)) - Vector((x, y, 24))).to_track_quat("-Z", "Y").to_euler()
        for (x, y, c) in ((0, -30, (1, 0.2, 0.8)), (30, 30, (0.2, 0.8, 1)), (-30, 30, (0.6, 0.3, 1))):
            light("POINT", (x, y, -30), (0, 0, 0), 60000, c)
    else:
        light("SUN", (0, 0, 50), (math.radians(35), 0, math.radians(25)), 3.5, (1, 1, 1))
    cd = bpy.data.cameras.new("C")
    cd.lens = 28
    cd.clip_end = 1000
    cam = bpy.data.objects.new("C", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    views = {
        "over": ((10, 58, 34), (0, -4, -2)),
        "arm": ((42, 26, 9), (18, 4, 0.5)),
        "booth": ((0, -12, 9), (0, -36, 1.5)),
        "below": ((52, 30, -18), (0, 0, -24)),
        "low": ((-11, 13, 4), (-24, 24, 2)),
        "top": ((0, -1, 95), (0, 0, -20)),
    }
    os.makedirs(OUT_REN, exist_ok=True)
    for key, (loc, at) in views.items():
        cam.location = loc
        cam.rotation_euler = (Vector(at) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(OUT_REN, "sumo_pikap_%s_%s.png" % (which, key))
        bpy.ops.render.render(write_still=True)
    # the tonearm swept in: rotate it about its pivot to show the hazard pose
    arm = bpy.data.objects["ANIM_pikap_tonearm"]
    arm.rotation_euler[2] = math.radians(60)
    cam.location = (0, 50, 30)
    cam.rotation_euler = (Vector((5, 0, 0)) - Vector(cam.location)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT_REN, "sumo_pikap_%s_sweep.png" % which)
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if argv and argv[0] == "render":
        main_render(argv[1] if len(argv) > 1 else "night")
    else:
        main_build()
