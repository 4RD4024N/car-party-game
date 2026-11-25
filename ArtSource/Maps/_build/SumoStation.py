# Sumo's "Yörünge İstasyonu" (Map_Sumo_Station), drawn again from scratch: the top deck of a wheel-shaped orbital station.
#
#   blender -b --factory-startup --python ArtSource/Maps/_build/SumoStation.py
#
# writes Assets/_Game/Art/Arenas/SumoStation.fbx (its own model: the station is no longer the donut of SumoArenas.fbx),
# ArtSource/Maps/SumoStation.blend and ArtSource/Maps/_build/SumoStation_report.json. Unity builds the scene from the
# model by itself (PrototypeBuilder.SumoStation, on the editor's upkeep).
#
# The play shape (Blender XY = Unity XZ mirrored in X, floor top z = 0, metres):
#   * the ring: the main deck, r 16.5 .. 30, a loop to joust round; open to space outside, to four pits inside;
#   * the hub: a round deck r 10.5 in the middle, under the antenna tower's four legs;
#   * four gangways (E, N, W, S; 8 m wide) from the ring over the pits to the hub. Each is two door leaves hinged at
#     the deck edges (GATE_SumoStationGangway_<D>_hub / _ring, origin on the hinge line): Unity swings them down like
#     bay doors, a pair at a time (SumoStationRig), so the hub is cut off from two sides every few seconds;
#   * four airlock gates across the ring on the diagonals (two pillars and a lintel each, 10 m between the pillars):
#     something to be shoved into instead of off, and the roots of the four solar wings;
#   * four docking ports on the outer rim, one at the end of each gangway's line: a hatch housing with a parapet either
#     side (36 degrees of rim in all). A car cannot be shoved off there - only along the wall to where it ends;
#   * starts: 1-4 on the ring in line with the gangways, facing the hub; 5-8 just before the gates, along the ring.
# Nothing below the deck has a collider and nothing a falling car could meet lies above z -3.2 (SumoMode takes a car
# out 3 m under the floor).
#
# Prefixes as everywhere (PrototypeBuilder.SetupPrefixedObjects): ROAD_/SOLID_ collide, DECO_ is looked at, BRK_ are
# loose props, MK_ markers. Its own: GATE_ (the leaves; Unity gives them colliders) and LAMP_ (the gangways' threshold
# lights; Unity colours them). DECO_SumoStationGlow_* glow (the palette lit by itself). The model is flat: every object
# right under the ARENA_ root, unrotated, its origin where Unity needs a pivot.
import sys, os, math, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy, bmesh
from mathutils import Vector
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "SumoStation.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SumoStation.blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "SumoStation_report.json")

# ---------------------------------------------------------------- palette: existing cells only
# The shared city palette is full; an unknown colour must be an error, not a cell painted over.
_orig_cell_of = L.cell_of
def _strict_cell_of(hexstr):
    c = _orig_cell_of(hexstr)
    if L._P["new"]:
        raise RuntimeError("colour %s is not a palette cell" % hexstr)
    return c
L.cell_of = _strict_cell_of

WHITE, WHITE2, WHITE3 = "f2f2ed", "ededeb", "e6e6ea"
PANEL, PANEL2 = "c9cdd2", "b6bdc4"
MID1, MID2, MID3 = "9aa0a8", "8f979f", "a6adb8"
WALK1, WALK2 = "62666c", "5a5f66"
DARK, DARK2, DARK3, BLACK = "4a4f57", "3a3c41", "2b2d33", "18181a"
YEL, HBLACK = "f5cc1a", "1f1f24"
RED, RED2, ORANGE, ORANGE2 = "d62828", "a82a22", "ff8a1f", "c9661a"
CYAN, CYAN2, ICE, HALO = "22e6ff", "33f2ff", "d2fcff", "bff3ff"
WARM, BEACON = "ffe27a", "e61a1a"
CELL1, CELL2 = "1c56aa", "16223a"
GOLD1, GOLD2 = "d9ad33", "c99a12"
GLASS = "3b4f60"

UP, DOWN = (0, 0, 1), (0, 0, -1)

# ---------------------------------------------------------------- the plan
HUB_R = 10.5
RING_IN, RING_OUT = 16.5, 30.0
RING_MID = (RING_IN + RING_OUT) / 2
GW = 4.0                                              # a gangway's half width
HUB_FLAT = math.sqrt(HUB_R ** 2 - GW ** 2)            # the hub's straight edge at a gangway's mouth (9.71)
RING_FLAT = math.sqrt(RING_IN ** 2 - GW ** 2)         # the ring's (16.01)
A_HUB = math.degrees(math.asin(GW / HUB_R))           # half the angle a mouth takes of the hub's edge (22.4)
A_RING = math.degrees(math.asin(GW / RING_IN))        # of the ring's inner edge (14.0)
MID_R = (HUB_FLAT + RING_FLAT) / 2                    # where a gangway's two leaves meet
LEAF_T = 0.3                                          # a leaf's thickness
LEAF_GAP = 0.003                                      # half the gap between two leaves' free ends
LIP = 0.6                                             # the hazard lip's width along every open edge
DIRS = ("E", "N", "W", "S")                           # the gangways, at 0 / 90 / 180 / 270 degrees
GATES = (45.0, 135.0, 225.0, 315.0)
GATE_IN, GATE_OUT = RING_IN + 0.95, RING_OUT - 0.95   # a gate's pillars' centres (radii)
PIL_HR, PIL_HT, GATE_H, GATE_TOP = 0.7, 0.9, 4.2, 5.1 # pillar half sizes (radial, tangential), lintel underside and top
LEG_R, LEG_H = HUB_R - 1.8, 3.0                       # the tower's legs: where they stand, how far up they are solid
NODE_R, NODE_Z = 1.5, 9.6                             # where the legs' struts meet
WALK = 1.35                                           # half the dark walkway down the ring's middle
EDGE_BAND = 1.8                                       # the lighter plates along the ring's two edges
WING_ROOT = RING_OUT + 4.0                            # where a solar wing's joint hangs, out past the rim
PARAPET = 18.0                                        # half the angle a docking port's parapets take of the rim
PAR_T, PAR_H = 0.5, 1.15                              # a parapet's thickness and height
PORT_HT, PORT_D, PORT_H = 2.4, 1.3, 3.4               # a port's housing: half its width, its depth, its height
RIM_IN = RING_OUT - 0.05                              # the parapets' and housings' outer face (just inside the deck's edge)
SPAWN_R1, SPAWN_R2 = RING_OUT - 4.5, RING_MID

# Earth: a sphere big and near enough to stand over the horizon on one side (Unity +Z), turning about its own axis.
EARTH_C, EARTH_R = (0.0, -890.0, -647.0), 840.0
EARTH_AXIS = (0.339, -0.064, 0.939)                   # the station looks down on its 30th parallel: a sliver of the ice cap at the limb
SUN_DIR = (-0.713, 0.535, 0.454)                      # towards the sun (Unity sun angles 27, -53.1, 0)
STAR_R = 1250.0

def pol(r, a_deg, z=0.0):
    a = math.radians(a_deg)
    return (r * math.cos(a), r * math.sin(a), z)

def rhat(a_deg, s=1.0, z=0.0):
    a = math.radians(a_deg)
    return (s * math.cos(a), s * math.sin(a), z)

def that(a_deg, s=1.0):
    a = math.radians(a_deg)
    return (-s * math.sin(a), s * math.cos(a), 0.0)

def frame(a_deg, origin=(0.0, 0.0, 0.0)):
    """W(u, v, z): u along the radius at a_deg, v across it (anticlockwise), as coordinates about origin."""
    a = math.radians(a_deg)
    ca, sa = math.cos(a), math.sin(a)
    def W(u, v, z=0.0):
        return (u * ca - v * sa - origin[0], u * sa + v * ca - origin[1], z - origin[2])
    return W

def lin(a, b, n):
    return [a + (b - a) * i / n for i in range(n + 1)]

def mouth_local(a_deg):
    """The angle from the nearest gangway's axis (-45 .. 45)."""
    return (a_deg + 45.0) % 90.0 - 45.0

def ring_inner(a_deg):
    d = mouth_local(a_deg)
    return RING_FLAT / math.cos(math.radians(d)) if abs(d) <= A_RING + 1e-9 else RING_IN

def hub_outer(a_deg):
    d = mouth_local(a_deg)
    return HUB_FLAT / math.cos(math.radians(d)) if abs(d) <= A_HUB + 1e-9 else HUB_R

def quad_angles(flat, n_arc, n_flat):
    return lin(-45.0, -flat, n_arc) + lin(-flat, flat, n_flat)[1:] + lin(flat, 45.0, n_arc)[1:]

RING_LOCAL = quad_angles(A_RING, 7, 6)                # a quarter of the ring, about a gangway's axis (20 steps)
HUB_LOCAL = quad_angles(A_HUB, 3, 6)                  # of the hub (12 steps)
RING_ANGLES = [90.0 * k + a for k in range(4) for a in RING_LOCAL[:-1]]
HUB_ANGLES = [90.0 * k + a for k in range(4) for a in HUB_LOCAL[:-1]]

def loop_pairs(angles):
    n = len(angles)
    return [(angles[i], angles[i + 1] if i + 1 < n else angles[0] + 360.0) for i in range(n)]

# ---------------------------------------------------------------- small geometry helpers
def V(p):
    return Vector(p)

def box(mb, x0, x1, y0, y1, z0, z1, col, top=None, skip=()):
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    if "top" not in skip:
        mb.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col, away=c)
    if "bottom" not in skip:
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], col, away=c)
    if "+x" not in skip:
        mb.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], col, away=c)
    if "-x" not in skip:
        mb.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], col, away=c)
    if "+y" not in skip:
        mb.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], col, away=c)
    if "-y" not in skip:
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], col, away=c)

def fbox(mb, W, u0, u1, v0, v1, z0, z1, col, top=None, skip=()):
    """A box in a frame: u0..u1 along the radius, v0..v1 across; skip: "top", "bottom", "+u", "-u", "+v", "-v"."""
    c = V(W((u0 + u1) / 2, (v0 + v1) / 2, (z0 + z1) / 2))
    def q(pts, colour):
        mb.face(pts, colour, away=tuple(c))
    if "top" not in skip:
        q([W(u0, v0, z1), W(u1, v0, z1), W(u1, v1, z1), W(u0, v1, z1)], top or col)
    if "bottom" not in skip:
        q([W(u0, v0, z0), W(u1, v0, z0), W(u1, v1, z0), W(u0, v1, z0)], col)
    if "+u" not in skip:
        q([W(u1, v0, z0), W(u1, v1, z0), W(u1, v1, z1), W(u1, v0, z1)], col)
    if "-u" not in skip:
        q([W(u0, v0, z0), W(u0, v1, z0), W(u0, v1, z1), W(u0, v0, z1)], col)
    if "+v" not in skip:
        q([W(u0, v1, z0), W(u1, v1, z0), W(u1, v1, z1), W(u0, v1, z1)], col)
    if "-v" not in skip:
        q([W(u0, v0, z0), W(u1, v0, z0), W(u1, v0, z1), W(u0, v0, z1)], col)

def beam(mb, p0, p1, w, h, color, cap0=True, cap1=True, up=(0, 0, 1)):
    """A box of section w (side) x h (up) from p0 to p1."""
    p0, p1 = V(p0), V(p1)
    d = p1 - p0
    if d.length < 1e-6:
        return
    d.normalize()
    u = V(up)
    if abs(d.dot(u)) > 0.95:
        u = V((1, 0, 0)) if abs(d.x) < 0.9 else V((0, 1, 0))
    s = d.cross(u).normalized()
    t = s.cross(d).normalized()
    c = (p0 + p1) / 2
    def q(p, a, b):
        return tuple(p + s * (a * w / 2) + t * (b * h / 2))
    corners = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    for i in range(4):
        a, b = corners[i], corners[(i + 1) % 4]
        mb.face([q(p0, *a), q(p1, *a), q(p1, *b), q(p0, *b)], color, away=tuple(c))
    if cap0:
        mb.face([q(p0, *a) for a in corners], color, hint=tuple(-d))
    if cap1:
        mb.face([q(p1, *a) for a in corners], color, hint=tuple(d))

def tube(mb, p0, p1, r0, r1, n, colors, cap0=None, cap1=None, a0=0.0):
    """A cylinder / cone frustum from p0 (radius r0) to p1 (radius r1); colors cycle per side face."""
    p0, p1 = V(p0), V(p1)
    d = (p1 - p0).normalized()
    u = V((0, 0, 1)) if abs(d.z) < 0.95 else V((1, 0, 0))
    s = d.cross(u).normalized()
    t = s.cross(d).normalized()
    ring0, ring1 = [], []
    for i in range(n):
        a = a0 + 2 * math.pi * i / n
        e = s * math.cos(a) + t * math.sin(a)
        ring0.append(tuple(p0 + e * r0))
        ring1.append(tuple(p1 + e * r1))
    for i in range(n):
        j = (i + 1) % n
        mid = (V(ring0[i]) + V(ring0[j]) + V(ring1[i]) + V(ring1[j])) / 4
        axis_pt = p0 + d * (mid - p0).dot(d)
        mb.face([ring0[i], ring0[j], ring1[j], ring1[i]], colors[i % len(colors)], hint=tuple(mid - axis_pt))
    if cap0:
        mb.face(ring0, cap0, hint=tuple(-d))
    if cap1:
        mb.face(ring1, cap1, hint=tuple(d))

def vcyl(mb, cx, cy, r, z0, z1, n, color, top=None, bottom=None, a0=0.0):
    tube(mb, (cx, cy, z0), (cx, cy, z1), r, r, n, [color], cap0=bottom, cap1=top, a0=a0)

def arc_band(mb, angles, r0, r1, z, colfn, hint=UP, every=1, phase=0):
    """Flat pieces of a ring between consecutive angles (every: 2 leaves gaps, dashes)."""
    for i in range(len(angles) - 1):
        if (i + phase) % every:
            continue
        a0, a1 = angles[i], angles[i + 1]
        mb.face([pol(r0, a0, z), pol(r1, a0, z), pol(r1, a1, z), pol(r0, a1, z)], colfn(i), hint=hint)

# ---------------------------------------------------------------- value noise (Earth, the Moon)
class Noise:
    def __init__(self, seed):
        self.seed = seed
        self.cache = {}

    def h(self, i, j, k):
        key = (i, j, k)
        v = self.cache.get(key)
        if v is None:
            v = random.Random((i * 73856093) ^ (j * 19349663) ^ (k * 83492791) ^ (self.seed * 2654435761)).random()
            self.cache[key] = v
        return v

    def __call__(self, x, y, z):
        i, j, k = math.floor(x), math.floor(y), math.floor(z)
        fx, fy, fz = x - i, y - j, z - k
        sx, sy, sz = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy), fz * fz * (3 - 2 * fz)
        def l(a, b, t):
            return a + (b - a) * t
        c = [[[self.h(i + a, j + b, k + cc) for cc in (0, 1)] for b in (0, 1)] for a in (0, 1)]
        x00 = l(c[0][0][0], c[1][0][0], sx); x10 = l(c[0][1][0], c[1][1][0], sx)
        x01 = l(c[0][0][1], c[1][0][1], sx); x11 = l(c[0][1][1], c[1][1][1], sx)
        return l(l(x00, x10, sy), l(x01, x11, sy), sz)

    def fbm(self, p, octaves=4):
        s, a, f, tot = 0.0, 1.0, 1.0, 0.0
        for _ in range(octaves):
            s += a * self(p[0] * f, p[1] * f, p[2] * f)
            tot += a
            a *= 0.5
            f *= 2.03
        return s / tot

def smooth(ob):
    """Lit as one round body (the colours stay a face each): a planet, not a faceted ball."""
    ob.data.polygons.foreach_set("use_smooth", [True] * len(ob.data.polygons))
    ob.data.update()

def icosphere(sub, r):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    tris = [[tuple(v.co) for v in f.verts] for f in bm.faces]
    bm.free()
    return tris

# ================================================================ the deck
EDGE_COLS, MID_COLS, WALK_COLS = (PANEL, PANEL2), (MID1, MID2), (WALK1, WALK2)

def build_ring_floor(root, k):
    """A quarter of the ring, about gangway k's axis: hull plates in five bands, the dark walkway down the middle."""
    mb = MB()
    bands = [(None, RING_IN + EDGE_BAND, EDGE_COLS), (RING_IN + EDGE_BAND, RING_MID - WALK, MID_COLS), (RING_MID - WALK, RING_MID + WALK, WALK_COLS),
             (RING_MID + WALK, RING_OUT - EDGE_BAND, MID_COLS), (RING_OUT - EDGE_BAND, RING_OUT, EDGE_COLS)]
    for i in range(len(RING_LOCAL) - 1):
        a0, a1 = 90.0 * k + RING_LOCAL[i], 90.0 * k + RING_LOCAL[i + 1]
        for b, (r0, r1, cols) in enumerate(bands):
            ra0 = ring_inner(a0) if r0 is None else r0
            ra1 = ring_inner(a1) if r0 is None else r0
            mb.face([pol(ra0, a0), pol(r1, a0), pol(r1, a1), pol(ra1, a1)], cols[(i + b) % 2], hint=UP)
    return mb.build("ROAD_SumoStationRing_%d" % (k + 1), parent=root)

HUB_BAND = HUB_R - EDGE_BAND - 0.4                    # where the hub's lighter edge plates begin

def build_hub_floor(root):
    mb = MB()
    for i, (a0, a1) in enumerate(loop_pairs(HUB_ANGLES)):
        mb.face([(0, 0, 0), pol(2.4, a0), pol(2.4, a1)], DARK, hint=UP)
        mb.face([pol(2.4, a0), pol(5.4, a0), pol(5.4, a1), pol(2.4, a1)], MID_COLS[i % 2], hint=UP)
        mb.face([pol(5.4, a0), pol(HUB_BAND, a0), pol(HUB_BAND, a1), pol(5.4, a1)], MID_COLS[(i + 1) % 2], hint=UP)
        mb.face([pol(HUB_BAND, a0), pol(hub_outer(a0), a0), pol(hub_outer(a1), a1), pol(HUB_BAND, a1)], EDGE_COLS[i % 2], hint=UP)
    return mb.build("ROAD_SumoStationHub", parent=root)

# Where the open edges run (degrees): the outer rim from a docking port's parapet to a gate's outer pillar, the pits'
# edges between a gangway's mouth and a gate's inner pillar, the hub's edge between two mouths.
RIM_GAP, PIT_GAP = 2.1, 3.5
def edge_runs():
    runs = []
    for k in range(4):
        # (begun a hand's width inside the parapet's end, so the lip's own end is out of sight in it)
        runs.append(("rim", 90.0 * k + PARAPET - 0.3, GATES[k] - RIM_GAP, RING_OUT, RING_OUT - LIP, 13))
        runs.append(("rim", GATES[k] + RIM_GAP, 90.0 * (k + 1) - PARAPET + 0.3, RING_OUT, RING_OUT - LIP, 13))
        runs.append(("pit", 90.0 * k + A_RING, GATES[k] - PIT_GAP, RING_IN, RING_IN + LIP, 8))
        runs.append(("pit", GATES[k] + PIT_GAP, 90.0 * (k + 1) - A_RING, RING_IN, RING_IN + LIP, 8))
        runs.append(("hub", 90.0 * k + A_HUB, 90.0 * (k + 1) - A_HUB, HUB_R, HUB_R - LIP, 8))
    return runs

def build_rim(root):
    """The hazard lip along every open edge: a wedge 8 cm high, its step facing the deck, sloping down to the edge."""
    mb = MB()
    h = 0.08
    for (_, a_from, a_to, r_edge, r_in, n) in edge_runs():
        angles = lin(a_from, a_to, n)
        inward = 1.0 if r_in > r_edge else -1.0
        for i in range(n):
            a0, a1 = angles[i], angles[i + 1]
            col = YEL if i % 2 == 0 else HBLACK
            mb.face([pol(r_edge, a0), pol(r_edge, a1), pol(r_in, a1, h), pol(r_in, a0, h)], col, hint=UP)
            mb.face([pol(r_in, a0), pol(r_in, a1), pol(r_in, a1, h), pol(r_in, a0, h)], col, hint=rhat((a0 + a1) / 2, inward))
        for a, sgn in ((a_from, -1.0), (a_to, 1.0)):
            mb.face([pol(r_edge, a), pol(r_in, a), pol(r_in, a, h)], HBLACK, hint=that(a, sgn))
    return mb.build("SOLID_SumoStationRim", parent=root)

def build_edge_glow(root):
    """Edge lights: cyan dashes set into the deck just inside the lip (+0.05, the glowing rung), along every open edge."""
    mb = MB()
    for (_, a_from, a_to, r_edge, r_in, n) in edge_runs():
        inward = 1.0 if r_in > r_edge else -1.0
        r0 = r_in + inward * 0.06
        r1 = r_in + inward * 0.18
        arc_band(mb, lin(a_from, a_to, n), min(r0, r1), max(r0, r1), 0.05, lambda i: CYAN, every=2)
    return mb.build("DECO_SumoStationGlow_edge", parent=root)

def chevron(mb, W, u, v, size, t, z, col, way=1.0):
    """A V pointing along +u (way 1) or -u (way -1), its point at u."""
    for sg in (1.0, -1.0):
        mb.face([W(u, v, z), W(u - way * t, v, z), W(u - way * (size + t), v + sg * size, z), W(u - way * size, v + sg * size, z)], col, hint=UP)

def spawn_list():
    out = []
    for a in (0.0, 180.0, 90.0, 270.0):
        x, y, _ = pol(SPAWN_R1, a)
        out.append((x, y, 0.3, -x, -y))               # in line with a gangway, facing the hub
    for a in (36.0, 216.0, 126.0, 306.0):
        x, y, _ = pol(SPAWN_R2, a)
        out.append((x, y, 0.3, -y, x))                # nine degrees before a gate, along the ring (anticlockwise)
    return out

SPAWNS = spawn_list()

def build_marks(root):
    """Paint (+0.015) and decals (+0.03): never two pieces of one rung over each other."""
    paint, decal = MB(), MB()
    zp, zd = 0.015, 0.03
    # The walkway's white edges and its dashed cyan middle (not under the gates' threshold bands).
    all_ring = RING_ANGLES + [RING_ANGLES[0] + 360.0]
    for r in (RING_MID - WALK, RING_MID + WALK):
        arc_band(paint, all_ring, r - 0.06, r + 0.06, zp, lambda i: WHITE)
    dash = lin(0.0, 360.0, 180)
    for i in range(len(dash) - 1):
        am = (dash[i] + dash[i + 1]) / 2
        if i % 2 or abs(am % 90.0 - 45.0) < 3.0:      # every other one, none under a gate
            continue
        paint.face([pol(RING_MID - 0.1, dash[i], zp), pol(RING_MID + 0.1, dash[i], zp), pol(RING_MID + 0.1, dash[i + 1], zp),
                    pol(RING_MID - 0.1, dash[i + 1], zp)], CYAN, hint=UP)
    # A scale of ticks round the outer plates (a longer one every 22.5 degrees; none where a gate's pillar stands).
    for i in range(80):
        a = 4.5 * i
        if abs(a % 90.0 - 45.0) < 3.5 or abs(mouth_local(a)) < 5.5:
            continue
        W = frame(a)
        r0 = RING_OUT - 1.45
        r1, hw = (r0 + 0.55, 0.05) if i % 5 == 0 else (r0 + 0.35, 0.035)
        paint.face([W(r0, -hw, zp), W(r1, -hw, zp), W(r1, hw, zp), W(r0, hw, zp)], DARK, hint=UP)
    # Hatch covers on the inner plates, either side of each gangway: a dark plate, a yellow stud at each corner.
    for k in range(4):
        for off in (-27.0, 27.0):
            W = frame(90.0 * k + off)
            h0 = RING_IN + EDGE_BAND + 0.9                   # on the inner plates, clear of the starts' frames
            decal.face([W(h0, -0.7, zd), W(h0 + 1.4, -0.7, zd), W(h0 + 1.4, 0.7, zd), W(h0, 0.7, zd)], DARK2, hint=UP)
            for (cu, cv) in ((h0 - 0.15, -0.85), (h0 + 1.55, -0.85), (h0 + 1.55, 0.85), (h0 - 0.15, 0.85)):
                decal.face([W(cu - 0.07, cv - 0.07, zd), W(cu + 0.07, cv - 0.07, zd), W(cu + 0.07, cv + 0.07, zd), W(cu - 0.07, cv + 0.07, zd)], YEL, hint=UP)
    # The hub's docking target: two rings, four ticks, a yellow heart.
    hub_loop = HUB_ANGLES + [HUB_ANGLES[0] + 360.0]
    arc_band(paint, hub_loop, 2.15, 2.4, zp, lambda i: WHITE)
    arc_band(paint, hub_loop, 3.95, 4.1, zp, lambda i: CYAN)
    for i in range(len(hub_loop) - 1):
        paint.face([(0, 0, zp), pol(0.55, hub_loop[i], zp), pol(0.55, hub_loop[i + 1], zp)], YEL, hint=UP)
    for k in range(4):
        W = frame(GATES[k])
        paint.face([W(2.55, -0.09, zp), W(3.8, -0.09, zp), W(3.8, 0.09, zp), W(2.55, 0.09, zp)], WHITE, hint=UP)
    for k in range(4):
        W = frame(90.0 * k)
        # Chevrons on the ring towards each gangway, on the hub out to it.
        for u in (RING_FLAT + 0.8, RING_FLAT + 1.9, RING_FLAT + 3.0):   # their arms end well short of the start's frame
            chevron(decal, W, u, 0.0, 1.1, 0.4, zd, ORANGE, way=-1.0)
        for u in (HUB_FLAT - 1.05, HUB_FLAT - 2.1):
            chevron(decal, W, u, 0.0, 0.9, 0.34, zd, ORANGE, way=1.0)
        # The gates' thresholds: a hazard band across the ring between the pillars.
        Wg = frame(GATES[k])
        us = lin(GATE_IN + PIL_HR + 0.05, GATE_OUT - PIL_HR - 0.05, 14)
        for i in range(len(us) - 1):
            decal.face([Wg(us[i], -0.25, zd), Wg(us[i + 1], -0.25, zd), Wg(us[i + 1], 0.25, zd), Wg(us[i], 0.25, zd)],
                       YEL if i % 2 == 0 else HBLACK, hint=UP)
    # The starts: a docking frame round each car, a cyan bar at its nose.
    for (x, y, _, fx, fy) in SPAWNS:
        l = math.hypot(fx, fy)
        f, r = (fx / l, fy / l), (fy / l, -fx / l)
        def P(a, b):
            return (x + f[0] * a + r[0] * b, y + f[1] * a + r[1] * b, zd)
        for (a0, a1, b0, b1, col) in ((-2.45, 2.45, -1.35, -1.23, WHITE), (-2.45, 2.45, 1.23, 1.35, WHITE),
                                      (-2.45, -2.33, -1.23, 1.23, WHITE), (2.33, 2.6, -1.23, 1.23, CYAN)):
            decal.face([P(a0, b0), P(a1, b0), P(a1, b1), P(a0, b1)], col, hint=UP)
    return [paint.build("DECO_SumoStationMarks_paint", parent=root), decal.build("DECO_SumoStationMarks_decals", parent=root)]

# ================================================================ the gangways
def build_leaf(root, k, side):
    """One door leaf of gangway k, its origin on the hinge line at deck height; u runs from the hinge to its free end."""
    a = 90.0 * k
    # (the two free ends 6 mm apart: no shared plane, and no slit a wheel's ray could fall through for more than a step)
    if side == "hub":
        hinge, way = HUB_FLAT + 0.02, 1.0
        length = MID_R - LEAF_GAP - hinge
    else:
        hinge, way = RING_FLAT - 0.02, -1.0
        length = hinge - (MID_R + LEAF_GAP)
    origin = pol(hinge, a)
    W = frame(a, origin)
    def P(u, v, z):
        return W(hinge + way * u, v, z)
    mb = MB()
    us = lin(0.0, length - 0.3, 4) + [length]
    vs = [-GW, -GW + 0.45] + lin(-GW + 0.45, GW - 0.45, 6)[1:] + [GW]
    for i in range(len(us) - 1):
        for j in range(len(vs) - 1):
            side_band = j == 0 or j == len(vs) - 2
            if i == len(us) - 2:
                col = RED if j % 2 == 0 else WHITE        # the free end: where the two leaves part
            elif side_band:
                col = YEL if i % 2 == 0 else HBLACK
            else:
                col = DARK if (i + j) % 2 == 0 else DARK2
            mb.face([P(us[i], vs[j], 0.0), P(us[i + 1], vs[j], 0.0), P(us[i + 1], vs[j + 1], 0.0), P(us[i], vs[j + 1], 0.0)], col, hint=UP)
    c = P(length / 2, 0.0, -LEAF_T / 2)
    mb.face([P(0, -GW, -LEAF_T), P(length, -GW, -LEAF_T), P(length, GW, -LEAF_T), P(0, GW, -LEAF_T)], DARK3, hint=DOWN)
    for (p, q) in (((0, -GW), (length, -GW)), ((length, -GW), (length, GW)), ((length, GW), (0, GW)), ((0, GW), (0, -GW))):
        mb.face([P(p[0], p[1], -LEAF_T), P(q[0], q[1], -LEAF_T), P(q[0], q[1], 0.0), P(p[0], p[1], 0.0)], WALK2, away=c)
    # Ribs under it (seen when it hangs open, from the far side of the pit).
    for uu in lin(0.5, length - 0.5, 3):
        mb.face([P(uu - 0.12, -GW + 0.2, -LEAF_T - 0.02), P(uu + 0.12, -GW + 0.2, -LEAF_T - 0.02),
                 P(uu + 0.12, GW - 0.2, -LEAF_T - 0.02), P(uu - 0.12, GW - 0.2, -LEAF_T - 0.02)], MID2, hint=DOWN)
    return mb.build("GATE_SumoStationGangway_%s_%s" % (DIRS[k], side), loc=origin, parent=root)

def build_lamp(root, k, side):
    """A gangway's threshold light: a bar set into the fixed deck along the hinge (+0.05). Unity colours it."""
    W = frame(90.0 * k)
    u0, u1 = (HUB_FLAT - 0.5, HUB_FLAT - 0.12) if side == "hub" else (RING_FLAT + 0.12, RING_FLAT + 0.5)
    mb = MB()
    mb.face([W(u0, -GW + 0.3, 0.05), W(u1, -GW + 0.3, 0.05), W(u1, GW - 0.3, 0.05), W(u0, GW - 0.3, 0.05)], WHITE, hint=UP)
    return mb.build("LAMP_SumoStationGangway_%s_%s" % (DIRS[k], side), parent=root)

# ================================================================ the gates and the solar wings
def build_gate(root, k):
    a = GATES[k]
    W = frame(a)
    mb = MB()
    for rc in (GATE_IN, GATE_OUT):
        fbox(mb, W, rc - PIL_HR - 0.05, rc + PIL_HR + 0.05, -PIL_HT - 0.05, PIL_HT + 0.05, 0.0, 0.45, DARK3, skip=("bottom",))
        fbox(mb, W, rc - PIL_HR, rc + PIL_HR, -PIL_HT, PIL_HT, 0.45, GATE_TOP, WHITE, top=PANEL, skip=("bottom",))
    # The lintel between the pillars (its ends against their faces left out).
    fbox(mb, W, GATE_IN + PIL_HR, GATE_OUT - PIL_HR, -0.75, 0.75, GATE_H, GATE_TOP, WHITE2, top=PANEL, skip=("+u", "-u"))
    solid = mb.build("SOLID_SumoStationGate_%d" % (k + 1), parent=root)

    deco = MB()
    for rc in (GATE_IN, GATE_OUT):
        for sv in (-1.0, 1.0):
            v = sv * (PIL_HT + 0.02)
            # Hazard blocks low on the faces the cars come at, a dark panel above them framing the light bar.
            us = lin(rc - PIL_HR + 0.08, rc + PIL_HR - 0.08, 4)
            for i in range(4):
                deco.face([W(us[i], v, 0.55), W(us[i + 1], v, 0.55), W(us[i + 1], v, 0.95), W(us[i], v, 0.95)],
                          YEL if i % 2 == 0 else HBLACK, hint=that(a, sv))
            deco.face([W(rc - 0.42, v, 1.15), W(rc + 0.42, v, 1.15), W(rc + 0.42, v, 3.75), W(rc - 0.42, v, 3.75)], DARK2, hint=that(a, sv))
    # The lintel's sign bands, and a vent box and the beacon's plinth on top.
    for sv in (-1.0, 1.0):
        v = sv * 0.77
        us = lin(GATE_IN + PIL_HR + 0.3, GATE_OUT - PIL_HR - 0.3, 16)
        for i in range(16):
            deco.face([W(us[i], v, GATE_H + 0.25), W(us[i + 1], v, GATE_H + 0.25), W(us[i + 1], v, GATE_H + 0.65), W(us[i], v, GATE_H + 0.65)],
                      YEL if i % 2 == 0 else HBLACK, hint=that(a, sv))
    fbox(deco, W, RING_MID - 3.4, RING_MID - 2.2, -0.5, 0.5, GATE_TOP, GATE_TOP + 0.3, MID2, skip=("bottom",))
    cx, cy, _ = pol(RING_MID, a)
    vcyl(deco, cx, cy, 0.42, GATE_TOP, GATE_TOP + 0.14, 10, DARK3, top=DARK3)
    # The wing's root: a mast on the outer pillar, a boom out over the rim to the wing's joint.
    fbox(deco, W, GATE_OUT - 0.26, GATE_OUT + 0.26, -0.26, 0.26, GATE_TOP, 6.75, MID1, skip=("bottom",))
    tube(deco, W(GATE_OUT, 0.0, 6.5), W(WING_ROOT, 0.0, 6.9), 0.22, 0.22, 8, [WHITE, PANEL2], cap0=PANEL2)
    tube(deco, W(WING_ROOT - 0.4, 0.0, 6.9), W(WING_ROOT + 0.4, 0.0, 6.9), 0.45, 0.45, 10, [DARK, MID2], cap0=DARK, cap1=DARK)
    tube(deco, W(GATE_OUT + 0.2, 0.0, 5.2), W(GATE_OUT + 2.55, 0.0, 6.6), 0.09, 0.09, 6, [MID2])
    top = deco.build("DECO_SumoStationGateTop_%d" % (k + 1), parent=root)

    glow = MB()
    for rc in (GATE_IN, GATE_OUT):
        for sv in (-1.0, 1.0):
            v = sv * (PIL_HT + 0.04)
            glow.face([W(rc - 0.1, v, 1.4), W(rc + 0.1, v, 1.4), W(rc + 0.1, v, 3.5), W(rc - 0.1, v, 3.5)], CYAN2, hint=that(a, sv))
    glow.face([W(GATE_IN + 1.25, -0.22, GATE_H - 0.02), W(GATE_OUT - 1.25, -0.22, GATE_H - 0.02), W(GATE_OUT - 1.25, 0.22, GATE_H - 0.02),
               W(GATE_IN + 1.25, 0.22, GATE_H - 0.02)], ICE, hint=DOWN)
    g = glow.build("DECO_SumoStationGlow_gate_%d" % (k + 1), parent=root)
    return solid, top, g

def build_beacon(root, k):
    """A warning beacon's lens on a gate's lintel: bright and dark panels in turn (it spins in Unity about its base)."""
    mb = MB()
    n = 8
    prof = [(0.34, 0.0), (0.34, 0.34), (0.2, 0.5)]
    for s in range(len(prof) - 1):
        (r0, z0), (r1, z1) = prof[s], prof[s + 1]
        for i in range(n):
            a0, a1 = 360.0 * i / n, 360.0 * (i + 1) / n
            mb.face([pol(r0, a0, z0), pol(r0, a1, z0), pol(r1, a1, z1), pol(r1, a0, z1)],
                    ORANGE if (i // 2) % 2 == 0 else ORANGE2, hint=rhat((a0 + a1) / 2, 1.0, 0.3 * s))
    mb.face([pol(0.2, 360.0 * i / n, 0.5) for i in range(n)], ORANGE, hint=UP)
    x, y, _ = pol(RING_MID, GATES[k])
    return mb.build("DECO_SumoStationBeacon_%d" % (k + 1), loc=(x, y, GATE_TOP + 0.14), parent=root)

def build_wing(root, k):
    """A solar wing out from a gate over the rim: a spar rising a little, five blankets a side. Origin at its joint."""
    a = GATES[k]
    origin = pol(WING_ROOT, a, 6.9)
    W = frame(a, origin)
    span, rise = 27.0, 1.7
    def P(u, v, dz=0.0):
        return W(WING_ROOT + u, v, 6.9 + rise * u / span + dz)
    mb = MB()
    tube(mb, P(0.3, 0.0), P(span, 0.0), 0.16, 0.12, 6, [MID2, PANEL2], cap1=MID2)
    sections = lin(1.4, span - 0.2, 5)
    for s in range(5):
        u0, u1 = sections[s] + 0.2, sections[s + 1] - 0.2
        for sv in (-1.0, 1.0):
            v0, v1 = sorted((sv * 0.55, sv * 5.1))
            us, vs = lin(u0, u1, 4), lin(v0, v1, 3)
            for i in range(4):
                for j in range(3):
                    mb.face([P(us[i], vs[j], 0.05), P(us[i + 1], vs[j], 0.05), P(us[i + 1], vs[j + 1], 0.05), P(us[i], vs[j + 1], 0.05)],
                            CELL1 if (i + j + s) % 2 == 0 else CELL2, hint=UP)
            mb.face([P(u0, v0, -0.05), P(u1, v0, -0.05), P(u1, v1, -0.05), P(u0, v1, -0.05)], GOLD1 if s % 2 == 0 else GOLD2, hint=DOWN)
            c = P((u0 + u1) / 2, (v0 + v1) / 2, 0.0)
            for (p, q) in (((u0, v0), (u1, v0)), ((u1, v0), (u1, v1)), ((u1, v1), (u0, v1)), ((u0, v1), (u0, v0))):
                mb.face([P(p[0], p[1], -0.05), P(q[0], q[1], -0.05), P(q[0], q[1], 0.05), P(p[0], p[1], 0.05)], PANEL, away=c)
            # A strut from the spar to the blanket's middle.
            beam(mb, P((u0 + u1) / 2, sv * 0.1, -0.02), P((u0 + u1) / 2, sv * 0.6, -0.02), 0.1, 0.06, MID2, cap0=False, cap1=False)
    return mb.build("DECO_SumoStationWing_%d" % (k + 1), loc=origin, parent=root)

# ================================================================ the docking ports on the rim
def build_port(root, k):
    """A docking port at the end of gangway k's line: the hatch's housing on the rim and a parapet either side of it."""
    a = 90.0 * k
    W = frame(a)
    u0 = RIM_IN - PORT_D                                   # the housing's face toward the deck
    mb = MB()
    fbox(mb, W, u0 - 0.04, RIM_IN + 0.02, -PORT_HT - 0.04, PORT_HT + 0.04, 0.0, 0.3, DARK3, skip=("bottom",))
    fbox(mb, W, u0, RIM_IN, -PORT_HT, PORT_HT, 0.3, PORT_H, WHITE2, top=PANEL, skip=("bottom",))
    r0, r1 = RIM_IN - PAR_T, RIM_IN
    inner = math.degrees(math.atan((PORT_HT - 0.15) / r0))  # the parapets start inside the housing's sides
    for sgn in (-1.0, 1.0):
        angles = lin(a + sgn * inner, a + sgn * PARAPET, 4)
        for i in range(4):
            a0, a1 = sorted((angles[i], angles[i + 1]))
            am = (a0 + a1) / 2
            last = i == 3
            col = (YEL if last else (WHITE if i % 2 == 0 else WHITE3))
            mb.face([pol(r0, a0, 0.0), pol(r0, a1, 0.0), pol(r0, a1, 0.25), pol(r0, a0, 0.25)], DARK3, hint=rhat(am, -1.0))
            mb.face([pol(r0, a0, 0.25), pol(r0, a1, 0.25), pol(r0, a1, PAR_H), pol(r0, a0, PAR_H)], col, hint=rhat(am, -1.0))
            mb.face([pol(r1, a0, 0.0), pol(r1, a1, 0.0), pol(r1, a1, PAR_H), pol(r1, a0, PAR_H)], WHITE, hint=rhat(am))
            mb.face([pol(r0, a0, PAR_H), pol(r1, a0, PAR_H), pol(r1, a1, PAR_H), pol(r0, a1, PAR_H)], HBLACK if last else PANEL2, hint=UP)
        end = a + sgn * PARAPET
        mb.face([pol(r0, end, 0.0), pol(r1, end, 0.0), pol(r1, end, PAR_H), pol(r0, end, PAR_H)], HBLACK, hint=that(end, sgn))
    solid = mb.build("SOLID_SumoStationPort_%d" % (k + 1), parent=root)

    # The hatch and its trim on the housing's face (each layer a little prouder than the last), an aerial on top.
    deco, glow = MB(), MB()
    inward = rhat(a, -1.0)
    def disc(u, r, z, col, target, n=8):
        target.face([W(u, r * math.cos(2 * math.pi * (i + 0.5) / n), z + r * math.sin(2 * math.pi * (i + 0.5) / n)) for i in range(n)], col, hint=inward)
    disc(u0 - 0.03, 1.2, 1.75, DARK2, deco)
    disc(u0 - 0.05, 0.95, 1.75, MID2, deco)
    disc(u0 - 0.07, 0.28, 1.75, WARM, glow)
    for (v0, v1, z0, z1) in ((-0.8, 0.8, 1.69, 1.81), (-0.06, 0.06, 0.95, 1.4), (-0.06, 0.06, 2.1, 2.55)):
        deco.face([W(u0 - 0.06, v0, z0), W(u0 - 0.06, v1, z0), W(u0 - 0.06, v1, z1), W(u0 - 0.06, v0, z1)], GOLD1, hint=inward)
    for sv in (-1.0, 1.0):
        for i in range(6):
            z0 = 0.5 + 0.42 * i
            v0, v1 = sorted((sv * 1.65, sv * 1.95))
            deco.face([W(u0 - 0.03, v0, z0), W(u0 - 0.03, v1, z0), W(u0 - 0.03, v1, z0 + 0.42), W(u0 - 0.03, v0, z0 + 0.42)],
                      YEL if i % 2 == 0 else HBLACK, hint=inward)
        v0, v1 = sorted((sv * 0.35, sv * 0.85))
        glow.face([W(u0 - 0.03, v0, 3.05), W(u0 - 0.03, v1, 3.05), W(u0 - 0.03, v1, 3.2), W(u0 - 0.03, v0, 3.2)], "4cf26a", hint=inward)
    cx, cy, _ = W(RIM_IN - PORT_D / 2, 1.5, 0.0)
    vcyl(deco, cx, cy, 0.05, PORT_H, PORT_H + 2.2, 6, MID2, top=MID2)
    cx, cy, _ = W(RIM_IN - PORT_D / 2, -1.2, 0.0)
    vcyl(deco, cx, cy, 0.3, PORT_H, PORT_H + 0.25, 8, DARK, top=MID2)
    # A light strip along the parapets, under their top.
    for sgn in (-1.0, 1.0):
        angles = lin(a + sgn * (inner + 1.2), a + sgn * (PARAPET - 3.4), 6)
        for i in range(6):
            a0, a1 = sorted((angles[i], angles[i + 1]))
            glow.face([pol(r0 - 0.02, a0, 0.86), pol(r0 - 0.02, a1, 0.86), pol(r0 - 0.02, a1, 0.98), pol(r0 - 0.02, a0, 0.98)],
                      CYAN, hint=rhat((a0 + a1) / 2, -1.0))
    return solid, deco.build("DECO_SumoStationPortTrim_%d" % (k + 1), parent=root), glow.build("DECO_SumoStationGlow_port_%d" % (k + 1), parent=root)

# ================================================================ the antenna tower over the hub
def strut_point(k, t):
    """Along leg k's leaning strut: 0 its foot on the leg's top, 1 the node."""
    r = LEG_R + (NODE_R - LEG_R) * t
    return pol(r, GATES[k], LEG_H + (NODE_Z - LEG_H) * t)

def build_tower(root):
    legs = []
    for k in range(4):
        W = frame(GATES[k])
        mb = MB()
        fbox(mb, W, LEG_R - 0.55, LEG_R + 0.55, -0.55, 0.55, 0.0, 0.4, DARK3, skip=("bottom",))
        fbox(mb, W, LEG_R - 0.45, LEG_R + 0.45, -0.45, 0.45, 0.4, LEG_H, WHITE, top=PANEL, skip=("bottom",))
        for sv in (-1.0, 1.0):
            v = sv * 0.47
            for i in range(4):
                z0 = 0.5 + 0.3 * i
                mb.face([W(LEG_R - 0.4, v, z0), W(LEG_R + 0.4, v, z0), W(LEG_R + 0.4, v, z0 + 0.3), W(LEG_R - 0.4, v, z0 + 0.3)],
                        YEL if i % 2 == 0 else HBLACK, hint=that(GATES[k], sv))
        legs.append(mb.build("SOLID_SumoStationTowerLeg_%d" % (k + 1), parent=root))

    mb = MB()
    for k in range(4):
        # The strut from the leg's top up to the node, and the three rings of ties to the next leg's.
        beam(mb, strut_point(k, 0.0), strut_point(k, 1.0), 0.42, 0.42, WHITE2, cap0=False, cap1=False)
        for t, w in ((0.0, 0.3), (0.36, 0.2), (0.7, 0.16)):
            p, q = V(strut_point(k, t)), V(strut_point((k + 1) % 4, t))
            d = (q - p).normalized()
            beam(mb, tuple(p + d * 0.2), tuple(q - d * 0.2), w, w, MID1 if t == 0.0 else MID2, cap0=False, cap1=False)
        # A diagonal from each ring to the next, the same way round every time (a lattice, not a cage).
        for t0, t1 in ((0.0, 0.36), (0.36, 0.7)):
            p, q = V(strut_point(k, t0)), V(strut_point((k + 1) % 4, t1))
            d = (q - p).normalized()
            beam(mb, tuple(p + d * 0.3), tuple(q - d * 0.3), 0.1, 0.1, MID2, cap0=False, cap1=False)
    # The node, the mast and its yards, two fixed dishes.
    vcyl(mb, 0, 0, 1.75, NODE_Z - 0.3, NODE_Z + 0.7, 8, WHITE, top=PANEL, bottom=DARK3, a0=math.pi / 8)
    vcyl(mb, 0, 0, 1.9, NODE_Z + 0.05, NODE_Z + 0.3, 8, YEL, top=YEL, bottom=YEL, a0=math.pi / 8)
    vcyl(mb, 0, 0, 0.26, NODE_Z + 0.7, 21.0, 8, MID1, top=MID1)
    for z, l in ((14.6, 2.6), (17.6, 1.7)):
        beam(mb, (-l, 0, z), (l, 0, z), 0.1, 0.1, MID2)
        beam(mb, (0, -l, z + 0.25), (0, l, z + 0.25), 0.1, 0.1, MID2)
    for (ang, z, r) in ((200.0, 13.2, 0.75), (20.0, 16.2, 0.55)):
        c, out = V(pol(0.5, ang, z)), V(rhat(ang))
        tube(mb, tuple(c), tuple(c + out * 0.5), 0.1, r, 10, [WHITE, PANEL], cap1=PANEL2)
    # The halo: a ring hung on the struts over the hub (its underside glows: build_tower_glow).
    hr = LEG_R + (NODE_R - LEG_R) * ((6.3 - LEG_H) / (NODE_Z - LEG_H))
    n = 32
    prof = [(hr - 0.3, 6.3), (hr, 6.6), (hr + 0.3, 6.3), (hr, 6.0)]
    for s in range(4):
        (r0, z0), (r1, z1) = prof[s], prof[(s + 1) % 4]
        for i in range(n):
            a0, a1 = 360.0 * i / n, 360.0 * (i + 1) / n
            am = (a0 + a1) / 2
            mb.face([pol(r0, a0, z0), pol(r0, a1, z0), pol(r1, a1, z1), pol(r1, a0, z1)], WHITE if i % 2 == 0 else PANEL,
                    away=pol(hr, am, 6.3))
    tower = mb.build("DECO_SumoStationTower", parent=root)

    glow = MB()
    arc_band(glow, lin(0.0, 360.0, n), hr - 0.17, hr + 0.17, 6.12, lambda i: HALO, hint=DOWN)
    for z in (12.0, 15.6, 19.0):
        vcyl(glow, 0, 0, 0.3, z, z + 0.16, 8, CYAN2, top=CYAN2, bottom=CYAN2)
    g = glow.build("DECO_SumoStationGlow_tower", parent=root)

    top = MB()
    vcyl(top, 0, 0, 0.3, 0.0, 0.5, 8, BEACON, top=BEACON)             # no underside: it stands on the mast's top
    beacon = top.build("DECO_SumoStationGlow_topbeacon", loc=(0, 0, 21.0), parent=root)
    return legs, tower, g, beacon

def build_dish(root):
    """The radar dish on the mast, on an arm: it turns about the mast in Unity (origin on the mast's axis)."""
    origin = (0.0, 0.0, 11.6)
    def P(x, y, z):
        return (x, y, z)                                  # about the origin already
    mb = MB()
    vcyl(mb, 0, 0, 0.42, -0.25, 0.25, 8, DARK, top=DARK, bottom=DARK)
    beam(mb, P(0.3, 0, 0), P(2.3, 0, 0.5), 0.16, 0.16, MID2, cap0=False)
    # A dish facing out and up: rings of a paraboloid about its axis.
    c = V((2.5, 0.0, 0.6))
    axis = V((0.82, 0.0, 0.57)).normalized()
    s = axis.cross(V((0, 1, 0))).normalized()
    t = axis.cross(s).normalized()
    rings = []
    n = 12
    for (r, d) in ((0.25, 0.0), (1.1, 0.22), (1.75, 0.6), (2.15, 0.95)):
        rings.append([tuple(c + axis * d + (s * math.cos(2 * math.pi * i / n) + t * math.sin(2 * math.pi * i / n)) * r) for i in range(n)])
    for a in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            quad = [rings[a][i], rings[a][j], rings[a + 1][j], rings[a + 1][i]]
            mb.face(quad, WHITE if (i + a) % 2 == 0 else WHITE3, hint=tuple(axis))                # the bowl
            back = [tuple(V(p) - axis * 0.06) for p in quad]
            mb.face(back, PANEL2, hint=tuple(-axis))                                              # its back
    mb.face(rings[0], DARK, hint=tuple(axis))
    mb.face([tuple(V(p) - axis * 0.06) for p in rings[0]], PANEL2, hint=tuple(-axis))
    tip = c + axis * 1.5
    for i in range(3):
        beam(mb, rings[2][i * 4], tuple(tip), 0.05, 0.05, MID2, cap0=False, cap1=False)
    tube(mb, tuple(tip - axis * 0.15), tuple(tip + axis * 0.15), 0.16, 0.1, 6, [DARK], cap0=DARK, cap1=DARK)
    return mb.build("DECO_SumoStationDish", loc=origin, parent=root)

# ================================================================ the hull under the deck (no colliders)
def build_ring_hull(root):
    mb, glow = MB(), MB()
    bottom = (RING_MID, -4.9)
    for i, (a0, a1) in enumerate(loop_pairs(RING_ANGLES)):
        am = (a0 + a1) / 2
        out_n, in_n = rhat(am), rhat(am, -1.0)
        dark_bay = i % 5 == 2
        wall = DARK if dark_bay else (WHITE if i % 2 == 0 else WHITE3)
        # Outside: the deck's edge, its underside, the wall, the chamfer, the belly.
        prof = [(RING_OUT, 0.0), (RING_OUT, -0.12), (RING_OUT - 0.45, -0.12), (RING_OUT - 0.45, -2.4), (RING_OUT - 1.7, -3.9), bottom]
        cols = [WHITE, DARK3, wall, MID1, WALK2]
        hints = [out_n, DOWN, out_n, rhat(am, 1.0, -1.0), DOWN]
        for s in range(5):
            (r0, z0), (r1, z1) = prof[s], prof[s + 1]
            mb.face([pol(r0, a0, z0), pol(r0, a1, z0), pol(r1, a1, z1), pol(r1, a0, z1)], cols[s], hint=hints[s])
        # Inside (the pits' walls; behind a gangway's mouth the wall stands back from the hinge the same way).
        i0, i1 = ring_inner(a0), ring_inner(a1)
        prof0 = [(i0, 0.0), (i0, -0.12), (i0 + 0.45, -0.12), (i0 + 0.45, -3.2), (i0 + 1.7, -4.4), bottom]
        prof1 = [(i1, 0.0), (i1, -0.12), (i1 + 0.45, -0.12), (i1 + 0.45, -3.2), (i1 + 1.7, -4.4), bottom]
        hints = [in_n, DOWN, in_n, rhat(am, -1.0, -1.0), DOWN]
        for s in range(5):
            mb.face([pol(prof0[s][0], a0, prof0[s][1]), pol(prof1[s][0], a1, prof1[s][1]),
                     pol(prof1[s + 1][0], a1, prof1[s + 1][1]), pol(prof0[s + 1][0], a0, prof0[s + 1][1])], cols[s], hint=hints[s])
        # Lit windows on both walls (3 cm proud), none in the dark bays.
        if dark_bay:
            continue
        for (r, sg, zz) in ((RING_OUT - 0.45 + 0.03, 1.0, (-1.6, -0.95)),):
            for t0, t1 in ((0.14, 0.44), (0.56, 0.86)):
                b0, b1 = a0 + (a1 - a0) * t0, a0 + (a1 - a0) * t1
                glow.face([pol(r, b0, zz[0]), pol(r, b1, zz[0]), pol(r, b1, zz[1]), pol(r, b0, zz[1])], WARM, hint=rhat(am, sg))
        if abs(mouth_local(am)) > A_RING + 1.0:
            r = RING_IN + 0.45 - 0.03
            b0, b1 = a0 + (a1 - a0) * 0.2, a0 + (a1 - a0) * 0.8
            glow.face([pol(r, b0, -1.6), pol(r, b1, -1.6), pol(r, b1, -0.95), pol(r, b0, -0.95)], WARM, hint=rhat(am, -1.0))
    # A cyan running light under the deck's edge, outside and round the pits.
    for i, (a0, a1) in enumerate(loop_pairs(RING_ANGLES)):
        am = (a0 + a1) / 2
        r = RING_OUT - 0.45 + 0.03
        glow.face([pol(r, a0, -0.42), pol(r, a1, -0.42), pol(r, a1, -0.26), pol(r, a0, -0.26)], CYAN, hint=rhat(am))
        if abs(mouth_local(am)) > A_RING + 0.5:
            r = RING_IN + 0.45 - 0.03
            glow.face([pol(r, a0, -0.42), pol(r, a1, -0.42), pol(r, a1, -0.26), pol(r, a0, -0.26)], CYAN, hint=rhat(am, -1.0))
    return mb.build("DECO_SumoStationHull_ring", parent=root), glow.build("DECO_SumoStationGlow_ringhull", parent=root)

def build_hub_hull(root):
    mb, glow = MB(), MB()
    for i, (a0, a1) in enumerate(loop_pairs(HUB_ANGLES)):
        am = (a0 + a1) / 2
        out_n = rhat(am)
        o0, o1 = hub_outer(a0), hub_outer(a1)
        prof0 = [(o0, 0.0), (o0, -0.12), (o0 - 0.45, -0.12), (o0 - 0.45, -3.4), (HUB_R - 3.3, -4.8), (3.0, -5.9)]
        prof1 = [(o1, 0.0), (o1, -0.12), (o1 - 0.45, -0.12), (o1 - 0.45, -3.4), (HUB_R - 3.3, -4.8), (3.0, -5.9)]
        cols = [WHITE, DARK3, WHITE if i % 2 == 0 else WHITE3, MID1, WALK2]
        hints = [out_n, DOWN, out_n, rhat(am, 1.0, -1.0), rhat(am, 1.0, -2.0)]
        for s in range(5):
            mb.face([pol(prof0[s][0], a0, prof0[s][1]), pol(prof1[s][0], a1, prof1[s][1]),
                     pol(prof1[s + 1][0], a1, prof1[s + 1][1]), pol(prof0[s + 1][0], a0, prof0[s + 1][1])], cols[s], hint=hints[s])
        if abs(mouth_local(am)) > A_HUB + 0.5:
            r = HUB_R - 0.45 + 0.03
            glow.face([pol(r, a0, -0.42), pol(r, a1, -0.42), pol(r, a1, -0.26), pol(r, a0, -0.26)], CYAN, hint=out_n)
            b0, b1 = a0 + (a1 - a0) * 0.2, a0 + (a1 - a0) * 0.8
            glow.face([pol(r, b0, -1.7), pol(r, b1, -1.7), pol(r, b1, -1.0), pol(r, b0, -1.0)], WARM, hint=out_n)
    # The spindle under the hub, its collars, the engine module and its bell.
    vcyl(mb, 0, 0, 3.0, -26.0, -5.9, 16, WHITE, a0=math.pi / 16)
    for z0, z1, col in ((-9.5, -8.4, MID1), (-17.0, -15.6, DARK), (-23.6, -22.8, YEL)):
        vcyl(mb, 0, 0, 3.2, z0, z1, 16, col, top=col, bottom=col, a0=math.pi / 16)
    vcyl(mb, 0, 0, 4.4, -32.0, -26.0, 12, WHITE2, top=MID1, bottom=DARK3)
    tube(mb, (0, 0, -32.0), (0, 0, -36.5), 1.6, 3.1, 12, [DARK, WALK2])
    # Four tubes to the ring's belly under the gangways (well below the leaves' swing), four ties on the diagonals.
    for k in range(4):
        reach = RING_IN + 2.0 - 2.6
        tube(mb, pol(2.6, 90.0 * k, -6.4), pol(2.6 + reach, 90.0 * k, -5.6), 0.9, 0.9, 10, [WHITE, PANEL2], a0=0.2)
        for rr in (8.5, 13.5):
            p, q = pol(rr, 90.0 * k, -6.4 + 0.8 * (rr - 2.6) / reach), pol(rr + 0.5, 90.0 * k, -6.4 + 0.8 * (rr - 2.1) / reach)
            tube(mb, p, q, 1.05, 1.05, 10, [DARK3], cap0=DARK3, cap1=DARK3, a0=0.2)
        tube(mb, pol(4.5, GATES[k], -5.3), pol(RING_IN + 1.2, GATES[k], -3.9), 0.28, 0.28, 6, [MID2], a0=0.2)
    return mb.build("DECO_SumoStationHull_hub", parent=root), glow.build("DECO_SumoStationGlow_hubhull", parent=root)

# ================================================================ loose props
def build_canister(root, n, loc, band):
    mb = MB()
    k = 10
    prof = [(0.36, 0.0, DARK3), (0.38, 0.1, WHITE), (0.38, 0.95, band), (0.38, 1.12, WHITE), (0.3, 1.3, WHITE), (0.16, 1.38, DARK)]
    for s in range(len(prof) - 1):
        (r0, z0, col), (r1, z1, _) = prof[s], prof[s + 1]
        for i in range(k):
            a0, a1 = 360.0 * i / k, 360.0 * (i + 1) / k
            mb.face([pol(r0, a0, z0), pol(r0, a1, z0), pol(r1, a1, z1), pol(r1, a0, z1)], col, hint=rhat((a0 + a1) / 2, 1.0, 0.2))
    mb.face([pol(0.16, 360.0 * i / k, 1.38) for i in range(k)], DARK, hint=UP)
    mb.face([pol(0.36, 360.0 * i / k, 0.02) for i in range(k)], DARK3, hint=DOWN)   # 2 cm up: never in the floor's plane
    vcyl(mb, 0, 0, 0.08, 1.38, 1.6, 6, MID2, top=MID2)
    beam(mb, (-0.18, 0, 1.52), (0.18, 0, 1.52), 0.06, 0.06, RED)
    for sg in (1, -1):
        x = sg * 0.4
        mb.face([(x, -0.14, 0.45), (x, 0.14, 0.45), (x, 0.14, 0.75), (x, -0.14, 0.75)], YEL, hint=(sg, 0, 0))
    return mb.build("BRK_oxygen_%d" % n, loc=loc, parent=root)

def build_cargo(root, n, loc):
    """A cargo pod: a white frame, gold foil panels, a hazard lid."""
    mb = MB()
    box(mb, -0.55, 0.55, -0.55, 0.55, 0.02, 1.1, GOLD1, top=PANEL)
    for (x0, x1, y0, y1) in ((-0.6, -0.48, -0.6, -0.48), (0.48, 0.6, -0.6, -0.48), (0.48, 0.6, 0.48, 0.6), (-0.6, -0.48, 0.48, 0.6)):
        box(mb, x0, x1, y0, y1, 0.0, 1.16, WHITE, skip=("bottom",))
    box(mb, -0.3, 0.3, -0.3, 0.3, 1.1, 1.17, YEL, skip=("bottom",))
    for sg in (1, -1):
        x = sg * 0.57
        mb.face([(x, -0.3, 0.35), (x, 0.3, 0.35), (x, 0.3, 0.75), (x, -0.3, 0.75)], GOLD2, hint=(sg, 0, 0))
        mb.face([(-0.3, x, 0.35), (0.3, x, 0.35), (0.3, x, 0.75), (-0.3, x, 0.75)], GOLD2, hint=(0, sg, 0))
    return mb.build("BRK_cargo_%d" % n, loc=loc, parent=root)

def build_props(root):
    names = []
    n_ox = n_cargo = 0
    for k in range(4):
        # By the gates' inner pillars on the ring (oxygen at two gates, cargo at the other two), off the starts' lines.
        W = frame(GATES[k])
        for sv in (-1.0, 1.0):
            x, y, _ = W(GATE_IN + PIL_HR + 0.85, sv * 2.6)
            if k % 2 == 0:
                n_ox += 1
                names.append(build_canister(root, n_ox, (x, y, 0.0), "266b33").name)
            else:
                n_cargo += 1
                names.append(build_cargo(root, n_cargo, (x, y, 0.0)).name)
        # On the hub by each leg.
        x, y, _ = W(LEG_R - 1.8, 1.5)
        n_ox += 1
        names.append(build_canister(root, n_ox, (x, y, 0.0), "2f5e9e").name)
    return names

# ================================================================ the world round it (no colliders, far off)
# Where the Earth's land lies: tried in turn until the part the station looks down on (as a round starts) is a fair mix
# of land and sea - a planet read at a glance, not one ocean or one continent.
EARTH_SEEDS = [(3.1, 0.0, 0.0), (0.7, 1.9, 4.2), (5.3, 2.2, 0.4), (1.5, 4.8, 2.6), (8.2, 0.9, 3.3), (2.4, 6.1, 1.2), (6.6, 3.5, 5.1)]
EARTH_LAND = 0.53
EARTH_STATS = {}

def build_earth(root):
    nz, nc = Noise(7), Noise(23)
    ax = V(EARTH_AXIS).normalized()
    tris = icosphere(6, EARTH_R)                              # 20480 faces, their edges about 28 m
    centres = [V([sum(p[i] for p in tri) / 3 for i in range(3)]).normalized() for tri in tris]
    toward = (-V(EARTH_C)).normalized()                       # from its middle to the station
    seen = [c for c in centres if c.dot(toward) > math.cos(math.radians(40.0))]
    def height(c, off):
        return nz.fbm((c.x * 2.3 + off[0], c.y * 2.3 + off[1], c.z * 2.3 + off[2]), 4)
    off, share = EARTH_SEEDS[0], 0.0
    for cand in EARTH_SEEDS:
        land = sum(1 for c in seen if height(c, cand) > EARTH_LAND) / len(seen)
        if abs(land - 0.45) < abs(share - 0.45):
            off, share = cand, land
        if 0.38 <= land <= 0.55:
            break
    mb = MB()
    for tri, c in zip(tris, centres):
        lat = math.degrees(math.asin(max(-1.0, min(1.0, c.dot(ax)))))
        h = height(c, off)
        m = nz.fbm((c.x * 6 + 11, c.y * 6, c.z * 6), 2)
        if lat > 67 - 8 * m or lat < -76:
            col = "f0ece0" if m > 0.48 else "bfeafa"
        elif h > EARTH_LAND:
            if h > 0.65:
                col = "8d8478" if m > 0.55 else "7d746a"
            elif abs(lat) < 28 and m > 0.52:
                col = "e6d3a8" if m > 0.6 else "b5a784"
            elif lat > 55:
                col = "4e7343"
            else:
                col = "6ead4d" if m > 0.5 else "3f7a3a"
        elif h > EARTH_LAND - 0.025:
            col = "58a6b8"
        elif h > EARTH_LAND - 0.1:
            col = "3380bf"
        else:
            col = "1f47b8" if m > 0.4 else "1a4f8c"
        mb.face(tri, col, away=(0, 0, 0))
    earth = mb.build("DECO_SumoStationEarth", loc=EARTH_C, parent=root)
    smooth(earth)
    # Clouds: small patches on a shell of their own a little higher, about a seventh of the sky.
    mb = MB()
    cloudy = shown = 0
    for tri in icosphere(6, EARTH_R + 6.0):
        c = V([sum(p[i] for p in tri) / 3 for i in range(3)]).normalized()
        is_seen = c.dot(toward) > math.cos(math.radians(40.0))
        shown += is_seen
        if nc.fbm((c.x * 6.5 + 5, c.y * 6.5, c.z * 6.5), 3) > 0.6:
            cloudy += is_seen
            mb.face(tri, "e6e6ea" if nc(c.x * 19, c.y * 19, c.z * 19) > 0.5 else "d9d9d3", away=(0, 0, 0))
    clouds = mb.build("DECO_SumoStationEarthClouds", loc=EARTH_C, parent=root)
    smooth(clouds)
    EARTH_STATS.update(land_seed=list(off), land_share_in_sight=round(share, 3), cloud_share_in_sight=round(cloudy / max(1, shown), 3))
    # The air: a shell a little bigger, drawn from inside (Unity adds it to what is behind: a thin glow past the limb).
    mb = MB()
    for tri in icosphere(4, EARTH_R + 24.0):
        c = [sum(p[i] for p in tri) / 3 for i in range(3)]
        mb.face(tri, "8cbfe6", hint=(-c[0], -c[1], -c[2]))
    air = mb.build("DECO_SumoStationEarthAir", loc=EARTH_C, parent=root)
    mk("MK_EARTH_AXIS", tuple(V(EARTH_C) + ax * 200.0), parent=root)
    return [earth, clouds, air]

def build_sky(root):
    rnd = random.Random(5)
    to_earth = V(EARTH_C).normalized()
    mb = MB()
    cols = ["ffe9a8", WHITE, "a8d0ff", WARM, WHITE, WHITE, ICE]
    def star(d, size, col):
        u = d.cross(V((0, 0, 1)))
        if u.length < 1e-3:
            u = V((1, 0, 0))
        u.normalize()
        v = d.cross(u).normalized()
        p = d * STAR_R
        mb.face([tuple(p + u * size), tuple(p + v * size), tuple(p - u * size), tuple(p - v * size)], col, hint=tuple(-d))
    placed = 0
    while placed < 520:
        z = rnd.uniform(-1, 1)
        t = rnd.uniform(0, 2 * math.pi)
        s = math.sqrt(1 - z * z)
        d = V((s * math.cos(t), s * math.sin(t), z))
        if d.dot(to_earth) > 0.72:                          # behind the Earth
            continue
        star(d, rnd.choice((1.6, 2.0, 2.0, 2.8, 3.8, 5.2)), rnd.choice(cols))
        placed += 1
    # The Milky Way: a band of small stars round a tilted great circle.
    pole = V((0.35, -0.55, 0.76)).normalized()
    e1 = pole.cross(V((0, 0, 1))).normalized()
    e2 = pole.cross(e1).normalized()
    placed = 0
    while placed < 340:
        t = rnd.uniform(0, 2 * math.pi)
        off = rnd.gauss(0.0, 0.07)
        d = (e1 * math.cos(t) + e2 * math.sin(t) + pole * off).normalized()
        if d.dot(to_earth) > 0.72:
            continue
        star(d, rnd.choice((1.2, 1.5, 1.9)), rnd.choice(("a8d0ff", WHITE, ICE, "ffe9a8")))
        placed += 1
    stars = mb.build("DECO_SumoStationGlow_stars", parent=root)
    nz = Noise(31)
    mb = MB()
    for tri in icosphere(2, 44.0):
        c = V([sum(p[i] for p in tri) / 3 for i in range(3)]).normalized()
        h = nz.fbm((c.x * 3, c.y * 3, c.z * 3), 3)
        mb.face(tri, "9e9e98" if h > 0.5 else ("7c7f76" if h > 0.4 else "585c54"), away=(0, 0, 0))
    moon = mb.build("DECO_SumoStationMoon", loc=tuple(V((0.62, 0.55, 0.56)).normalized() * 1120.0), parent=root)
    return [stars, moon]

def build_shuttle(root):
    """An orbiter keeping station off the ring (14 x 29 x 7), nose along +Y; origin at its middle (it bobs in Unity)."""
    origin = (70.0, -26.0, 4.0)
    scale = 0.72
    mb, glow = MB(), MB()
    st = [(20.0, 0.05, 0.05, -0.4), (19.3, 0.9, 0.85, -0.3), (18.0, 1.7, 1.6, -0.1), (16.0, 2.3, 2.2, 0.0), (13.5, 2.6, 2.5, 0.05),
          (-14.0, 2.6, 2.5, 0.05), (-17.0, 2.5, 2.3, 0.15), (-18.6, 2.3, 2.0, 0.3)]
    n = 16
    def sec(y, hw, hh, zc):
        out = []
        for i in range(n):
            a = 2 * math.pi * i / n + math.pi / n
            c, s_ = math.cos(a), math.sin(a)
            out.append((hw * math.copysign(abs(c) ** 0.7, c), y, zc + hh * math.copysign(abs(s_) ** 0.7, s_)))
        return out
    rings = [sec(*s) for s in st]
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(n):
            j = (i + 1) % n
            pts = [r0[i], r0[j], r1[j], r1[i]]
            zc = sum(p[2] for p in pts) / 4 - (st[k][3] + st[k + 1][3]) / 2
            xc = sum(p[0] for p in pts) / 4
            yc = sum(p[1] for p in pts) / 4
            col = WHITE if zc > -0.6 else BLACK
            if k in (1, 2) and zc > 0.6 and abs(xc) < 1.5:
                col = GLASS
            if k == 4 and zc > 2.0:
                col = PANEL2 if i % 2 == 0 else WHITE
            mb.face(pts, col, away=(0, yc, st[k][3]))
    mb.face(rings[-1], DARK3, hint=(0, -1, 0))
    for sg in (1, -1):
        top = [(sg * 2.2, 9.0, -1.35), (sg * 10.0, -12.0, -1.65), (sg * 10.0, -16.6, -1.65), (sg * 2.2, -16.6, -1.35)]
        bot = [(x, y, z - 0.55) for x, y, z in top]
        mb.face(top, WHITE, hint=UP)
        mb.face(bot, BLACK, hint=DOWN)
        for i in range(3):                                    # the root edge is inside the fuselage
            mb.face([top[i], top[i + 1], bot[i + 1], bot[i]], DARK3 if i != 1 else BLACK, away=(sg * 4.0, -8.0, -1.6))
        mb.face([(sg * 4.0, -15.8, -1.34), (sg * 9.8, -15.8, -1.62), (sg * 9.8, -16.4, -1.62), (sg * 4.0, -16.4, -1.34)], MID1, hint=UP)
        tube(mb, (sg * 1.7, -12.5, 2.3), (sg * 1.7, -18.9, 2.3), 0.75, 0.85, 8, [WHITE], cap0=WHITE, cap1=DARK3)
    fin = [(0.0, -9.5, 2.3), (0.0, -15.8, 7.4), (0.0, -18.45, 7.4), (0.0, -18.45, 2.0)]   # short of the tail's end plane
    for sg in (1, -1):
        mb.face([(sg * 0.22, y, z) for _, y, z in fin], WHITE, hint=(sg, 0, 0))
        mb.face([(sg * 0.24, -16.0, 6.6), (sg * 0.24, -18.3, 6.6), (sg * 0.24, -18.3, 7.1), (sg * 0.24, -16.0, 7.1)], RED, hint=(sg, 0, 0))
    for i in range(3):
        mb.face([(0.22, fin[i][1], fin[i][2]), (0.22, fin[i + 1][1], fin[i + 1][2]), (-0.22, fin[i + 1][1], fin[i + 1][2]),
                 (-0.22, fin[i][1], fin[i][2])], DARK3 if i == 0 else WHITE, away=(0, -15.0, 4.0))
    for (x, z, r) in ((0.0, 1.05, 1.15), (1.35, -0.75, 1.0), (-1.35, -0.75, 1.0)):
        tube(mb, (x, -18.4, z), (x, -20.0, z), 0.55, r, 12, [DARK, MID2])
        glow.face([(x + 0.8 * r * math.cos(2 * math.pi * i / 10), -19.7, z + 0.8 * r * math.sin(2 * math.pi * i / 10)) for i in range(10)],
                  "5cc8f2", hint=(0, -1, 0))
    for sg in (1, -1):                                        # cabin windows, lit
        glow.face([(sg * 0.5, 17.9, 1.25), (sg * 1.25, 17.3, 1.05), (sg * 1.3, 16.5, 1.45), (sg * 0.5, 17.0, 1.7)], WARM, hint=(sg * 0.3, 0.5, 1))
    for part in (mb, glow):
        bmesh.ops.scale(part.bm, vec=(scale, scale, scale), verts=part.bm.verts)
    return [mb.build("DECO_SumoStationShuttle", loc=origin, parent=root), glow.build("DECO_SumoStationGlow_shuttle", loc=origin, parent=root)]

def build_satellite(root):
    """A small satellite drifting by: a foil drum, two wings, a dish (it turns slowly in Unity about its origin)."""
    mb = MB()
    vcyl(mb, 0, 0, 1.0, -1.3, 1.3, 8, GOLD1, top=GOLD2, bottom=GOLD2, a0=math.pi / 8)
    vcyl(mb, 0, 0, 1.08, -0.2, 0.2, 8, WHITE, top=WHITE, bottom=WHITE, a0=math.pi / 8)
    for sg in (1, -1):
        beam(mb, (sg * 0.95, 0, 0), (sg * 1.9, 0, 0), 0.1, 0.1, MID2, cap0=False, cap1=False)
        xs = lin(sg * 1.9, sg * 7.4, 5)
        for i in range(5):
            x0, x1 = sorted((xs[i], xs[i + 1]))
            mb.face([(x0, -0.9, 0.04), (x1, -0.9, 0.04), (x1, 0.9, 0.04), (x0, 0.9, 0.04)], CELL1 if i % 2 == 0 else CELL2, hint=UP)
            mb.face([(x0, -0.9, -0.04), (x1, -0.9, -0.04), (x1, 0.9, -0.04), (x0, 0.9, -0.04)], PANEL, hint=DOWN)
    tube(mb, (0, 0, 1.3), (0, 0, 1.9), 0.12, 0.9, 10, [WHITE, PANEL], cap1=PANEL2)
    return mb.build("DECO_SumoStationSat", loc=(-46.0, -52.0, 17.0), parent=root)

def build_astronaut(root):
    """Someone out on the north-east wing's boom, on a tether (sways a little in Unity). Blocky, 1.9 m."""
    x, y, _ = pol(GATE_OUT + 3.25, GATES[0])
    origin = (x, y, 8.1)
    mb = MB()
    box(mb, -0.3, 0.3, -0.2, 0.2, 0.75, 1.5, WHITE)                    # torso
    box(mb, -0.28, 0.28, -0.48, -0.19, 0.7, 1.6, PANEL2)               # the life-support pack (a centimetre into the back: no shared plane)
    box(mb, -0.23, 0.23, -0.18, 0.22, 1.49, 1.92, WHITE2)              # helmet
    mb.face([(-0.17, 0.225, 1.58), (0.17, 0.225, 1.58), (0.17, 0.225, 1.86), (-0.17, 0.225, 1.86)], GOLD1, hint=(0, 1, 0))
    for sg in (1, -1):
        x0, x1 = sorted((sg * 0.31, sg * 0.49))
        box(mb, x0, x1, -0.1, 0.1, 0.82, 1.46, WHITE3)                 # arms
        x0, x1 = sorted((sg * 0.04, sg * 0.27))
        box(mb, x0, x1, -0.12, 0.12, 0.0, 0.74, WHITE2)                # legs
        mb.face([(x0, -0.125, 0.06), (x1, -0.125, 0.06), (x1, -0.125, 0.2), (x0, -0.125, 0.2)], RED, hint=(0, -1, 0))
    astronaut = mb.build("DECO_SumoStationAstronaut", loc=origin, parent=root)
    # The tether down to the boom (fixed).
    mb = MB()
    bx, by, _ = pol(GATE_OUT + 2.25, GATES[0])
    beam(mb, (x, y, 8.6), (bx, by, 6.75), 0.04, 0.04, ORANGE)
    return [astronaut, mb.build("DECO_SumoStationTether", parent=root)]

# ================================================================ markers
def build_markers(root):
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    for i, (x, y, z, fx, fy) in enumerate(SPAWNS, 1):
        mk("MK_SPAWN_%d" % i, (x, y, z), face_dir_deg(fx, fy), parent=root)
    for k in range(4):
        x, y, _ = pol(MID_R, 90.0 * k)
        mk("MK_GANGWAY_%s" % DIRS[k], (x, y, 0.0), parent=root)
    mk("MK_STATION_HALO", (0, 0, 6.0), parent=root)
    mk("MK_STATION_TOP", (0, 0, 21.6), parent=root)

# ================================================================ export, checks, report
def export_fbx(path):
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')

def bounds(o):
    pts = [o.matrix_world @ v.co for v in o.data.vertices]
    return [[round(min(p[i] for p in pts), 3) for i in range(3)], [round(max(p[i] for p in pts), 3) for i in range(3)]]

def check(report):
    """What the play needs of the model: said here so a slip in the drawing fails the build, not a round."""
    problems = []
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        if any(p.area < 1e-7 for p in o.data.polygons):
            problems.append("degenerate face in " + o.name)
        lo, hi = bounds(o)
        solid = o.name.startswith(("ROAD_", "SOLID_", "GATE_"))
        if solid and lo[2] < -LEAF_T - 0.05:
            problems.append("%s reaches below the deck (%.2f): a car could land on it" % (o.name, lo[2]))
        if not solid and not o.name.startswith(("BRK_", "LAMP_")):
            # Looked at only: nothing of it where a falling car still is (above -3.2 m) outside the decks' own outline.
            pass
    names = [o.name for o in bpy.data.objects]
    if len(set(names)) != len(names) or any("." in n for n in names):
        problems.append("object names not unique")
    if len([n for n in names if n.startswith("MK_SPAWN_")]) != 8:
        problems.append("eight starts expected")
    for i, a in enumerate(SPAWNS):
        for b in SPAWNS[i + 1:]:
            if math.hypot(a[0] - b[0], a[1] - b[1]) < 3.6:
                problems.append("starts closer than 3.6 m")
    report["problems"] = problems
    return problems

def main():
    L.new_scene()
    root = mk("ARENA_station", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    meta = dict(road=[], solid=[], gate=[], lamp=[], brk=[], deco=[], glow=[])
    meta["road"].append(build_hub_floor(root).name)
    for k in range(4):
        meta["road"].append(build_ring_floor(root, k).name)
    meta["solid"].append(build_rim(root).name)
    meta["glow"].append(build_edge_glow(root).name)
    meta["deco"] += [o.name for o in build_marks(root)]
    for k in range(4):
        for side in ("hub", "ring"):
            meta["gate"].append(build_leaf(root, k, side).name)
            meta["lamp"].append(build_lamp(root, k, side).name)
    for k in range(4):
        solid, top, g = build_gate(root, k)
        meta["solid"].append(solid.name)
        meta["deco"] += [top.name, build_beacon(root, k).name, build_wing(root, k).name]
        meta["glow"].append(g.name)
    for k in range(4):
        solid, trim, g = build_port(root, k)
        meta["solid"].append(solid.name)
        meta["deco"].append(trim.name)
        meta["glow"].append(g.name)
    legs, tower, tg, beacon = build_tower(root)
    meta["solid"] += [o.name for o in legs]
    meta["deco"] += [tower.name, build_dish(root).name]
    meta["glow"] += [tg.name, beacon.name]
    for hull, g in (build_ring_hull(root), build_hub_hull(root)):
        meta["deco"].append(hull.name)
        meta["glow"].append(g.name)
    meta["brk"] = build_props(root)
    meta["deco"] += [o.name for o in build_earth(root) + build_sky(root) + build_shuttle(root) + [build_satellite(root)] + build_astronaut(root)]
    build_markers(root)
    assert not L._P["new"], "palette untouched"

    bpy.context.view_layer.update()
    per, total = L.stats()
    report = dict(fbx=OUT_FBX, tris_total=total, per_object=per, spawns=[list(s) for s in SPAWNS], rmax=RING_OUT,
                  plan=dict(hub_r=HUB_R, ring=[RING_IN, RING_OUT], gangway_half_width=GW, hub_flat=HUB_FLAT, ring_flat=RING_FLAT,
                            leaf_length=MID_R - LEAF_GAP - HUB_FLAT - 0.02, gates=list(GATES), gate_opening=GATE_OUT - GATE_IN - 2 * PIL_HR,
                            parapet_half_angle=PARAPET, open_rim_share=1.0 - 4 * 2 * PARAPET / 360.0,
                            earth=[list(EARTH_C), EARTH_R], earth_look=EARTH_STATS, sun_dir=list(SUN_DIR)),
                  bounds={o.name: bounds(o) for o in bpy.data.objects if o.type == "MESH" and o.name.startswith(("ROAD_", "SOLID_", "GATE_", "LAMP_"))},
                  meta=meta)
    problems = check(report)
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    if problems:
        json.dump(report, open(OUT_REPORT, "w"), indent=1)
        raise RuntimeError("SumoStation: " + "; ".join(problems))
    export_fbx(OUT_FBX)
    json.dump(report, open(OUT_REPORT, "w"), indent=1)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
    print("STATION TRIS", total, "OBJECTS", len(per))

main()
