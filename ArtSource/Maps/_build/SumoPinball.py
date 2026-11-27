# Sumo's "Dev Langırt" (Map_Sumo_Pinball), drawn again from scratch: a giant pinball table in a dim arcade.
#
#   blender -b --factory-startup --python ArtSource/Maps/_build/SumoPinball.py
#
# writes Assets/_Game/Art/Arenas/SumoPinball.fbx, ArtSource/Maps/SumoPinball.blend and
# ArtSource/Maps/_build/SumoPinball_report.json. Unity builds the scene from the model by itself
# (PrototypeBuilder.SumoPinball, on the editor's upkeep).
#
# The play shape (Blender XY, floor top z = 0, metres; +Y is the table's back, where the backglass stands, -Y its
# front, the player's end):
#   * the playfield: a slab 42 m wide and 63 m long with an arched top, the outline of a pinball table's field. Its
#     two sides and its arch are open edges with a rubber lip;
#   * the drain: a pit in the front of the field between the two apron blocks, its upper edge a V. The two flippers
#     lie along that V as its gates, a 7.7 m mouth between their tips always open. On a timetable each flipper warns,
#     flicks up (what leans on it is batted up the table), stands up for a moment - the edge under it bare - and
#     drops back, sweeping what is under it into the drain (SumoPinballRig);
#   * the slingshots: two triangles above the flippers, the funnel's walls. Their long faces kick what touches them
#     across the funnel; outside each runs an outlane, a ledge 4.7 m wide between the slingshot's back and the drop:
#     the left one down to the front left corner, the right one to its dead end at the shooter lane;
#   * the shooter lane in the front right corner, the steel ball waiting in it on the plunger;
#   * the jackpot dome in the middle (a low hill, the arena's middle), the eight starts in a ring round it;
#   * the bumper nest above it: three pop bumpers that kick a car away, a fourth guarding the right edge; then the
#     top lanes (four guides, three car-wide chutes out to the arch) and round all of it the orbit road;
#   * cover: the bumpers, the slingshots, the lane guides, the target bank on the left edge, rubber posts (three
#     along each flank of the arch, a car's width apart), the spinner's gate and the wire ramps' tower; six gold
#     arcade tokens lie about as the loose props.
# Nothing below the field has a collider but the drain's own walls (upright, nothing to land on), and nothing a
# falling car could meet lies between z -3.4 and +7 within 22 m of an open edge (SumoMode takes a car out 3 m under
# the floor): the cabinet goes straight down from the edge, its back shelf lies 4.2 m under the field, the backbox
# stands 22.5 m behind the arch.
#
# Prefixes as everywhere (PrototypeBuilder.SetupPrefixedObjects): ROAD_/SOLID_ collide, COL_ collide unseen, DECO_ is
# looked at, BRK_ are loose props, MK_ markers. Its own (Unity gives each its part, PrototypeBuilder.SumoPinball):
#   FLIP_   a flipper (Unity makes its kinematic body)       LAMP_   white lights the rig colours
#   LIT_    palette lights the rig dims and flashes          CAP_    a bumper's cap (flashes on a hit)
#   RING_   a bumper's ring (slams down on a hit)            KICK_   a slingshot's kicker (snaps out)
#   BULB_   the backglass's chase bulbs                      DMD_    the display's pages
#   SPIN_   the spinner's plate, the topper's beacon         PERSON_ the players at the other machines (they sway)
# DECO_SumoPinballGlow_* glow (the palette lit by itself). The model is flat: every object right under the ARENA_
# root, unrotated, its origin where Unity needs a pivot.
import sys, os, math, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy, bmesh
from mathutils import Vector
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg, clip_poly

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "SumoPinball.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SumoPinball.blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "SumoPinball_report.json")

# ---------------------------------------------------------------- palette: existing cells only
# The shared city palette is full; an unknown colour must be an error, not a cell painted over.
_orig_cell_of = L.cell_of
def _strict_cell_of(hexstr):
    c = _orig_cell_of(hexstr)
    if L._P["new"]:
        raise RuntimeError("colour %s is not a palette cell" % hexstr)
    return c
L.cell_of = _strict_cell_of

# The playfield's lacquer, the road painted round it, the art's primaries.
FIELD, FIELD_L, FIELD_D = "1a4f8c", "1c56aa", "1a2e4d"
ASPH, ASPH2 = "34363c", "3a3c41"
CREAM, WHITE, IVORY = "f4ecd8", "f2f2ed", "efefea"
RED, RED2, RED_D, RED_HOT = "d91f1f", "e63c32", "a82a22", "e61a1a"
ORANGE, ORANGE2, AMBER = "f2801a", "ff591a", "ff8a1f"
YEL, YEL2, GOLD, GOLD_D = "f5cc1a", "ffd933", "d9ad33", "c99a12"
BLUE, BLUE2, BLUE3, SKY = "1f66d9", "2878f0", "2e7dff", "4d99ff"
NAVY, INDIGO, MIDNIGHT, MIDNIGHT2 = "14123a", "24204f", "16223a", "1e2e52"
GREEN, GREEN2, GREEN_D = "4cf26a", "59ff73", "2e9e45"
PINK, MAGENTA, CYAN, CYAN2, VIOLET, VIOLET2 = "f2268c", "ff2bd6", "22e6ff", "33f2ff", "7a3cff", "b859ff"
PURPLE, LILAC = "40335a", "5a4a7a"
WARM, WARM2 = "ffe9a8", "ffe27a"
NEON = (MAGENTA, CYAN, YEL2, VIOLET2, GREEN, ORANGE2)
# Metal: chrome (top, side, underside of a round bar), steel, the dark kinds.
CHROME, ALU, ALU2, ALU_D, ALU_DD = "e6e6ea", "c9cdd2", "b6bdc4", "9aa0a8", "8f979f"
STEEL, STEEL_D = "7c828a", "5a5f66"
CHROME3 = (CHROME, ALU, ALU_DD)
DARK3 = ("3a3c41", "2a2a2e", "1f1f24")
BLK, BLK2, BLK3, GRAPH, GRAPH2 = "1c1c1e", "1f1f24", "2a2a2e", "3a3c41", "4a4f57"
PITCH, RUBBER, RUBBER_RED = "050508", "2e2c2a", "d62828"
# The cabinet's wood, the arcade's carpet, walls and people.
WOOD1, WOOD2, WOOD3, WOOD4 = "221e19", "2a231f", "5e3419", "6a3a1c"
CARPET, CARPET2 = "16223a", "1e2e52"
WALL1, WALL2, WALL3 = "14123a", "24204f", "1a2e4d"
SKIN = ("c46a45", "f6c9a8", "9c4f32", "c66a3d")
GLASS = "3b4f60"

UP, DOWN = (0, 0, 1), (0, 0, -1)

# ---------------------------------------------------------------- the plan
W = 21.0                                              # half the table's width
Y0, YA = -31.0, 11.0                                  # its front edge (the player's end), where its arch springs
AR = W                                                # the arch's radius about (0, YA): the table's top is y 32
CORNER = 1.6                                          # the front left corner's radius (the front right is the shooter lane's)
LIP_W, LIP_H = 0.55, 0.08                             # the lip along every open edge
DOME_R, DOME_H = 6.0, 0.5                             # the jackpot dome: a low hill in the arena's middle (0, 0)
DOME_BALL = (DOME_R * DOME_R + DOME_H * DOME_H) / (2.0 * DOME_H)
SPAWN_R = 13.0                                        # the starts' ring
BAR_REACH = 0.7 * (SPAWN_R + 4.0)                     # SumoMode's bar hazard turns about the middle: half its length

# The flippers: the left one's pivot is (-PIV_X, PIV_Y), its bearing FL_REST at rest and FL_UP flicked; the right
# one is its mirror image.
PIV_X, PIV_Y = 11.0, -19.0
FL_LEN, FL_R0, FL_R1 = 8.0, 1.05, 0.52                # pivot to the tip's middle, the two ends' radii
FL_REST, FL_UP = -34.0, 24.0
FL_Z0, FL_Z1 = 0.14, 1.15                             # its underside (over the lip) and its top
FL_A = 1.6                                            # the drain's edge begins this far along a flipper

def flip_point(side, u, ang=FL_REST, v=0.0, z=0.0):
    """A point of a flipper (side -1 left, +1 right): u along it from the pivot, v to its up-table side, at a bearing."""
    a = math.radians(ang)
    x = -PIV_X + u * math.cos(a) - v * math.sin(a)
    y = PIV_Y + u * math.sin(a) + v * math.cos(a)
    return (-side * x, y, z)

PIT_AX, PIT_AY = -flip_point(-1, FL_A)[0], flip_point(-1, FL_A)[1]          # where the V begins under a flipper
TIP_X, TIP_Y = -flip_point(-1, FL_LEN)[0], flip_point(-1, FL_LEN)[1]        # a tip's middle at rest: the V's corners
PIT_S = -29.9                                         # the drain's front wall (the lockdown bar's inner face)
PIT_N = -21.5                                         # the apron blocks' upper edge beside the drain (clear of a flipper's flank)
PIT_DEEP = -4.6                                       # how far down the drain's walls stop a car
APRON_H, LOCK_H = 1.35, 1.6
OUTLANE_X = -16.3                                     # the outlanes' inner line (a slingshot's outer side): the left one's here, the right one's mirrored
OUTLANE_TOP = -4.75                                   # where the outlanes begin (the slingshots' top)
APRON_EAST = 17.1                                     # the right apron block's outer line (the shooter lane begins beyond it)
APRON_TOP = -18.1                                     # the apron blocks' upper edge at their outer ends: the right outlane's dead end
APRON_L = [(OUTLANE_X, PIT_S), (-PIT_AX, PIT_S), (-PIT_AX, PIT_N), (-12.6, PIT_N), (-12.9, -18.5), (OUTLANE_X, APRON_TOP)]
APRON_R = [(PIT_AX, PIT_S), (APRON_EAST, PIT_S), (APRON_EAST, APRON_TOP), (12.9, -18.5), (12.6, PIT_N), (PIT_AX, PIT_N)]

# The slingshots: their three posts (top, outer bottom, inner bottom), the band round them.
SLING_POSTS = {-1: ((-15.65, -5.4), (-15.65, -16.1), (-11.7, -16.9)), 1: ((15.65, -5.4), (15.65, -16.1), (11.7, -16.9))}
SLING_BAND = 0.65
SLING_H = 1.0

# The shooter lane in the front right corner, beside the right apron block.
RAIL_IN, RAIL_OUT, RAIL_T, RAIL_H = 17.3, 20.45, 0.5, 0.95
LANE_TOP = APRON_TOP
BALL = (19.125, -24.2, 1.25)                          # the steel ball's middle; its radius is its height
BALL_R = 1.25

BUMPERS = [(-7.5, 15.0), (7.5, 15.0), (0.0, 20.0), (17.2, 3.5)]
BUMPER_R = 1.9                                        # a bumper's skirt
BUMPER_TINT = (RED, BLUE2, YEL, ORANGE)
GUIDE_X = (-6.3, -2.1, 2.1, 6.3)                      # the top lanes' guides
GUIDE_Y = (24.8, 29.0)
BANK = (-19.75, -19.15, 1.0, 8.6)                     # the target bank on the left edge: x0, x1, y0, y1
FLANK = (43.0, 54.0, 65.0)                                # the arch's flank posts: their bearings about the arch's middle (and mirrored)
FLANK_R = 18.7
FLANK_POSTS = [(s * FLANK_R * math.cos(math.radians(a)), YA + FLANK_R * math.sin(math.radians(a))) for s in (-1.0, 1.0) for a in FLANK]
POSTS = [(-18.9, 12.5), (18.9, 12.5)] + FLANK_POSTS
SPINNER = ((15.7, 9.0), (19.9, 9.0))                  # the spinner's two posts
SPINNER_Z = 3.15                                      # its plate's axle
TOWER = (16.0, 21.5)                                  # the wire ramps' tower
TOWER_R, TOWER_H = 0.75, 8.6

SHELF_Z = -4.2                                        # the cabinet's top behind and beside the arch
BODY_Z = -9.0                                         # the cabinet's underside
HEAD_Y = 54.5                                         # the backbox's face
BODY_Y1 = 60.5                                        # the cabinet's back
FLOOR_Z = -36.0                                       # the arcade's carpet
CEIL_Z = 128.0
ROOM = (-215.0, 215.0, -210.0, 185.0)                 # the arcade's walls: x0, x1, y0, y1

FALL_BAND = (-3.4, 7.0)                               # the heights a car knocked off still passes (SumoMode: out at -3)
FALL_REACH = 22.0                                     # and how far out from the edge it gets by then

# ---------------------------------------------------------------- small geometry helpers
def V(p):
    return Vector(p)

def pol(r, a_deg, z=0.0, c=(0.0, 0.0)):
    a = math.radians(a_deg)
    return (c[0] + r * math.cos(a), c[1] + r * math.sin(a), z)

def rhat(a_deg, s=1.0, z=0.0):
    a = math.radians(a_deg)
    return (s * math.cos(a), s * math.sin(a), z)

def lin(a, b, n):
    return [a + (b - a) * i / n for i in range(n + 1)]

class Fr:
    """A frame: local (x, y, z) turned by ang degrees about z (y mirrored first with flip) and moved to (ox, oy, oz).
    Fr(...)(x, y, z) is a point, .d(x, y, z) a direction."""
    def __init__(self, ox=0.0, oy=0.0, oz=0.0, ang=0.0, flip=False):
        self.o = (ox, oy, oz)
        a = math.radians(ang)
        self.c, self.s, self.m = math.cos(a), math.sin(a), (-1.0 if flip else 1.0)

    def __call__(self, x, y, z=0.0):
        y *= self.m
        return (self.o[0] + self.c * x - self.s * y, self.o[1] + self.s * x + self.c * y, self.o[2] + z)

    def d(self, x, y, z=0.0):
        y *= self.m
        return (self.c * x - self.s * y, self.s * x + self.c * y, z)

ID = Fr()

class Mir:
    """The frame mirrored left to right: x negated."""
    def __init__(self, side):
        self.s = side

    def __call__(self, x, y, z=0.0):
        return (self.s * x, y, z)

    def d(self, x, y, z=0.0):
        return (self.s * x, y, z)

def shade3(nz, cols):
    """A round bar's colour by which way a face of it looks: (top, side, underside)."""
    return cols[0] if nz > 0.4 else (cols[2] if nz < -0.4 else cols[1])

def fbox(mb, F, x0, x1, y0, y1, z0, z1, col, top=None, skip=(), bottom=None, sides=None):
    """A box in a frame; skip: "top", "bottom", "+x", "-x", "+y", "-y"; sides: a colour for some of them."""
    x0, x1 = min(x0, x1), max(x0, x1)
    y0, y1 = min(y0, y1), max(y0, y1)
    c = F((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    sides = sides or {}
    def q(pts, colour):
        mb.face([F(*p) for p in pts], colour, away=c)
    if "top" not in skip:
        q([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col)
    if "bottom" not in skip:
        q([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], bottom or col)
    if "+x" not in skip:
        q([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], sides.get("+x", col))
    if "-x" not in skip:
        q([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], sides.get("-x", col))
    if "+y" not in skip:
        q([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], sides.get("+y", col))
    if "-y" not in skip:
        q([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], sides.get("-y", col))

def quad(mb, F, pts, col, hint):
    """One face given in a frame, looking along hint (a direction in the frame)."""
    mb.face([F(*p) for p in pts], col, hint=F.d(*hint))

def flat(mb, pts, z, col, F=ID, hint=UP):
    """A flat face from 2D points at a height."""
    mb.face([F(p[0], p[1], z) for p in pts], col, hint=hint)

def rect(mb, x0, x1, y0, y1, z, col, F=ID):
    flat(mb, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], z, col, F)

def inset(poly, d):
    """A convex outline (anticlockwise) moved in by d."""
    n = len(poly)
    out = []
    for i in range(n):
        p0, p1, p2 = poly[i - 1], poly[i], poly[(i + 1) % n]
        e1 = (p1[0] - p0[0], p1[1] - p0[1]); l1 = math.hypot(*e1); e1 = (e1[0] / l1, e1[1] / l1)
        e2 = (p2[0] - p1[0], p2[1] - p1[1]); l2 = math.hypot(*e2); e2 = (e2[0] / l2, e2[1] / l2)
        n1, n2 = (-e1[1], e1[0]), (-e2[1], e2[0])
        cr = e1[0] * e2[1] - e1[1] * e2[0]
        if abs(cr) < 1e-9:
            out.append((p1[0] + n1[0] * d, p1[1] + n1[1] * d))
            continue
        bx, by = (n2[0] - n1[0]) * d, (n2[1] - n1[1]) * d
        t = (bx * e2[1] - by * e2[0]) / cr
        out.append((p1[0] + n1[0] * d + e1[0] * t, p1[1] + n1[1] * d + e1[1] * t))
    return out

def rrect(x0, x1, y0, y1, r, n=3):
    """A rectangle with rounded corners, anticlockwise."""
    if r <= 1e-6:
        return [(x1, y0), (x1, y1), (x0, y1), (x0, y0)]
    pts = []
    for (cx, cy, a0) in ((x1 - r, y0 + r, -90.0), (x1 - r, y1 - r, 0.0), (x0 + r, y1 - r, 90.0), (x0 + r, y0 + r, 180.0)):
        for i in range(n + 1):
            a = math.radians(a0 + 90.0 * i / n)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return L.dedupe(pts, 1e-6)                            # (a side no longer than its two corners leaves no straight)

def ngon(r, n, a0=0.0, c=(0.0, 0.0)):
    return [(c[0] + r * math.cos(math.radians(a0 + 360.0 * i / n)), c[1] + r * math.sin(math.radians(a0 + 360.0 * i / n))) for i in range(n)]

def arc(c, r, a0, a1, n):
    return [(c[0] + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), c[1] + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]

def area2(poly):
    return sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly)))

def earclip(poly):
    """Triangles (index triples) of a simple outline, anticlockwise: hollow corners and all."""
    idx = list(range(len(poly)))
    if area2(poly) < 0:
        idx.reverse()
    def cross(a, b, c):
        return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    tris = []
    guard = 0
    while len(idx) > 3 and guard < 10000:
        guard += 1
        m = len(idx)
        for k in range(m):
            i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % m]
            a, b, c = poly[i0], poly[i1], poly[i2]
            if cross(a, b, c) <= 1e-12:
                continue
            inside = False
            for j in idx:
                if j in (i0, i1, i2):
                    continue
                p = poly[j]
                if cross(a, b, p) > 1e-12 and cross(b, c, p) > 1e-12 and cross(c, a, p) > 1e-12:
                    inside = True
                    break
            if inside:
                continue
            tris.append((i0, i1, i2))
            idx.pop(k)
            break
        else:
            break
    if len(idx) == 3:
        tris.append(tuple(idx))
    return tris

def convex(poly):
    n = len(poly)
    s = 0
    for i in range(n):
        a, b, c = poly[i - 1], poly[i], poly[(i + 1) % n]
        cr = (b[0] - a[0]) * (c[1] - b[1]) - (b[1] - a[1]) * (c[0] - b[0])
        if abs(cr) < 1e-9:
            continue
        if s == 0:
            s = 1 if cr > 0 else -1
        elif (cr > 0) != (s > 0):
            return False
    return True

def cap(mb, F, poly, z, col, hint=UP):
    """A flat cap over any simple outline: one face if it bulges everywhere, else its triangles."""
    if convex(poly):
        mb.face([F(p[0], p[1], z) for p in poly], col, hint=hint)
        return
    for (a, b, c) in earclip(poly):
        mb.face([F(poly[a][0], poly[a][1], z), F(poly[b][0], poly[b][1], z), F(poly[c][0], poly[c][1], z)], col, hint=hint)

def slab(mb, F, poly, z0, z1, col, top=None, bottom=None, skip=(), bands=None, lid=True):
    """Any simple outline (anticlockwise, in the frame) raised from z0 to z1. skip: the edges (by their first
    point's index) left without a wall; bands: [(z, colour)...] heights where the walls change colour, upward."""
    n = len(poly)
    if area2(poly) < 0:
        raise RuntimeError("slab: outline must run anticlockwise")
    levels = [(z0, col)] + [(z, c) for (z, c) in (bands or []) if z0 < z < z1] + [(z1, None)]
    for i in range(n):
        if i in skip:
            continue
        a, b = poly[i], poly[(i + 1) % n]
        out = (b[1] - a[1], -(b[0] - a[0]), 0.0)
        if math.hypot(out[0], out[1]) < 1e-9:
            continue
        for k in range(len(levels) - 1):
            za, zb, c = levels[k][0], levels[k + 1][0], levels[k][1]
            mb.face([F(a[0], a[1], za), F(b[0], b[1], za), F(b[0], b[1], zb), F(a[0], a[1], zb)], c, hint=F.d(*out))
    if lid:
        cap(mb, F, poly, z1, top or col)
    if bottom:
        cap(mb, F, poly, z0, bottom, hint=DOWN)

def prism(mb, F, poly, z0, z1, col, top=None, bevel=0.0, bevel_col=None, bottom=None, cap_=True):
    """A convex outline (anticlockwise, in the frame) raised from z0 to z1, its top edge bevelled all round.
    No underside unless bottom gives its colour (it stands on something)."""
    n = len(poly)
    zt = z1 - bevel
    inner = inset(poly, bevel) if bevel > 0 else poly
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        out = (b[1] - a[1], -(b[0] - a[0]), 0.0)
        if math.hypot(out[0], out[1]) < 1e-9:
            continue
        if zt > z0 + 1e-9:
            mb.face([F(a[0], a[1], z0), F(b[0], b[1], z0), F(b[0], b[1], zt), F(a[0], a[1], zt)], col, hint=F.d(*out))
        if bevel > 0:
            ia, ib = inner[i], inner[(i + 1) % n]
            l = math.hypot(out[0], out[1])
            mb.face([F(a[0], a[1], zt), F(b[0], b[1], zt), F(ib[0], ib[1], z1), F(ia[0], ia[1], z1)], bevel_col or col,
                    hint=F.d(out[0] / l, out[1] / l, 1.0))
    if cap_:
        mb.face([F(p[0], p[1], z1) for p in inner], top or col, hint=UP)
    if bottom:
        mb.face([F(p[0], p[1], z0) for p in poly], bottom, hint=DOWN)

def cbox(mb, F, x0, x1, y0, y1, z0, z1, col, top=None, bevel=0.06, corner=0.0, bevel_col=None, bottom=None):
    """A box with its top edge bevelled (and its upright edges rounded by corner)."""
    prism(mb, F, rrect(min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), corner), z0, z1, col, top=top, bevel=bevel, bevel_col=bevel_col, bottom=bottom)

def beam(mb, p0, p1, w, h, color, cap0=True, cap1=True, up=(0, 0, 1), top=None):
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
        mb.face([q(p0, *a), q(p1, *a), q(p1, *b), q(p0, *b)], top if (top and i == 2) else color, away=tuple(c))
    if cap0:
        mb.face([q(p0, *a) for a in corners], color, hint=tuple(-d))
    if cap1:
        mb.face([q(p1, *a) for a in corners], color, hint=tuple(d))

def tube(mb, p0, p1, r0, r1, n, colors, cap0=None, cap1=None, a0=0.0, shade=False):
    """A cylinder / cone frustum from p0 (radius r0) to p1 (radius r1). colors cycle per side face, or with shade are
    (top, side, underside) picked by where each face looks: a round bar lit from above."""
    p0, p1 = V(p0), V(p1)
    d = p1 - p0
    if d.length < 1e-6:
        return
    d.normalize()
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
        am = a0 + 2 * math.pi * (i + 0.5) / n
        e = s * math.cos(am) + t * math.sin(am)
        col = shade3(e.z, colors) if shade else colors[i % len(colors)]
        mb.face([ring0[i], ring0[j], ring1[j], ring1[i]], col, hint=tuple(e))
    if cap0 and r0 > 1e-6:
        mb.face(ring0, cap0, hint=tuple(-d))
    if cap1 and r1 > 1e-6:
        mb.face(ring1, cap1, hint=tuple(d))

def revolve(mb, prof, n, cols, c=(0.0, 0.0), a0=0.0, sweep=360.0, z=0.0):
    """Lathe about the vertical through c. prof: (r, z) pairs walked bottom -> outside -> top (anticlockwise in the
    r-z half plane): the faces look outward; walked the other way they look inward (a bore). cols: a colour per
    profile step (cycled), or a function (step, sector) -> colour. sweep < 360 leaves it open."""
    for k in range(len(prof) - 1):
        (ra, za), (rb, zb) = prof[k], prof[k + 1]
        dr, dz = rb - ra, zb - za
        if abs(dr) < 1e-9 and abs(dz) < 1e-9:
            continue
        for i in range(n):
            t0, t1 = math.radians(a0 + sweep * i / n), math.radians(a0 + sweep * (i + 1) / n)
            tm = (t0 + t1) / 2
            col = cols(k, i) if callable(cols) else cols[k % len(cols)]
            mb.face([(c[0] + ra * math.cos(t0), c[1] + ra * math.sin(t0), z + za), (c[0] + ra * math.cos(t1), c[1] + ra * math.sin(t1), z + za),
                     (c[0] + rb * math.cos(t1), c[1] + rb * math.sin(t1), z + zb), (c[0] + rb * math.cos(t0), c[1] + rb * math.sin(t0), z + zb)],
                    col, hint=(math.cos(tm) * dz, math.sin(tm) * dz, -dr))

def lathe(mb, p0, axis, prof, n, cols, a0=0.0, shade=False):
    """As revolve, about the axis from p0: prof is (r, d) with d along the axis. With shade, cols are (top, side,
    underside) picked by where each face looks."""
    d = V(axis).normalized()
    u = d.cross(V((0, 0, 1)))
    if u.length < 1e-4:
        u = d.cross(V((1, 0, 0)))
    u.normalize()
    v = d.cross(u)
    p0 = V(p0)
    for k in range(len(prof) - 1):
        (ra, da), (rb, db) = prof[k], prof[k + 1]
        dr, dd = rb - ra, db - da
        if abs(dr) < 1e-9 and abs(dd) < 1e-9:
            continue
        for i in range(n):
            t0, t1 = a0 + 2 * math.pi * i / n, a0 + 2 * math.pi * (i + 1) / n
            tm = (t0 + t1) / 2
            rad = u * math.cos(tm) + v * math.sin(tm)
            h = rad * dd - d * dr
            def P(r, along, t):
                q = p0 + d * along + (u * math.cos(t) + v * math.sin(t)) * r
                return (q.x, q.y, q.z)
            if shade:
                col = shade3(h.normalized().z if h.length > 1e-9 else 0.0, cols)
            else:
                col = cols(k, i) if callable(cols) else cols[k % len(cols)]
            mb.face([P(ra, da, t0), P(ra, da, t1), P(rb, db, t1), P(rb, db, t0)], col, hint=(h.x, h.y, h.z))

def flat_ring(mb, r0, r1, angles, colfn, z, c=(0.0, 0.0), hint=UP, every=1, phase=0):
    """Flat pieces of a ring between consecutive angles (every: 2 leaves gaps, dashes)."""
    for i in range(len(angles) - 1):
        if (i + phase) % every:
            continue
        a0, a1 = angles[i], angles[i + 1]
        mb.face([pol(r0, a0, z, c), pol(r1, a0, z, c), pol(r1, a1, z, c), pol(r0, a1, z, c)], colfn(i) if callable(colfn) else colfn, hint=hint)

def disc(mb, r, n, col, z, c=(0.0, 0.0), hint=UP, a0=0.0):
    mb.face([pol(r, a0 + 360.0 * i / n, z, c) for i in range(n)], col, hint=hint)

def sphere(mb, c, r, nu, nv, colfn):
    """A ball: colfn(ring from the bottom, sector) -> colour."""
    rings = []
    for k in range(nv + 1):
        t = -math.pi / 2 + math.pi * k / nv
        rings.append([(c[0] + r * math.cos(t) * math.cos(2 * math.pi * i / nu), c[1] + r * math.cos(t) * math.sin(2 * math.pi * i / nu), c[2] + r * math.sin(t))
                      for i in range(nu)])
    for k in range(nv):
        for i in range(nu):
            j = (i + 1) % nu
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], colfn(k, i), away=tuple(c))

def star(mb, c, r_out, r_in, z, col, a0=90.0, F=ID, lift=None, points=5, hint=UP):
    """A star lying flat (or on whatever lift(x, y) says): its middle and its tips, no hollow faces."""
    pts = []
    for k in range(2 * points):
        r = r_out if k % 2 == 0 else r_in
        a = math.radians(a0 + 180.0 / points * k)
        pts.append((c[0] + r * math.cos(a), c[1] + r * math.sin(a)))
    def P(p):
        return F(p[0], p[1], z + (lift(p[0], p[1]) if lift else 0.0))
    mb.face([P(pts[k]) for k in range(1, 2 * points, 2)], col, hint=hint)
    for k in range(0, 2 * points, 2):
        mb.face([P(pts[(k - 1) % (2 * points)]), P(pts[k]), P(pts[(k + 1) % (2 * points)])], col, hint=hint)

def lace(mb, p0, p1, r, col, trim=0.14, n=3):
    """A thin brace from p0 to p1, its ends pulled in so braces meeting at a node share no plane there."""
    a, b = V(p0), V(p1)
    if (b - a).length < 2.5 * trim:
        return
    d = (b - a).normalized() * trim
    tube(mb, tuple(a + d), tuple(b - d), r, r, n, [col])

def wire(mb, pts, r, n, cols, shade=True):
    """A bent bar through the points."""
    for a, b in zip(pts, pts[1:]):
        tube(mb, a, b, r, r, n, cols, shade=shade)

def walk(pts, step, first=None):
    """Points every step along a bent line (3D), each with the way the line runs there."""
    out = []
    left = step * 0.5 if first is None else first
    for a, b in zip(pts, pts[1:]):
        a, b = V(a), V(b)
        seg = (b - a).length
        if seg < 1e-9:
            continue
        d = (b - a) / seg
        at = left
        while at <= seg:
            out.append((tuple(a + d * at), tuple(d)))
            at += step
        left = at - seg
    return out

# ---------------------------------------------------------------- a 5 x 7 dot letter
FONT = {
    "A": ["01110", "10001", "10001", "11111", "10001", "10001", "10001"], "B": ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
    "C": ["01111", "10000", "10000", "10000", "10000", "10000", "01111"], "D": ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
    "E": ["11111", "10000", "10000", "11110", "10000", "10000", "11111"], "F": ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
    "G": ["01111", "10000", "10000", "10111", "10001", "10001", "01111"], "H": ["10001", "10001", "10001", "11111", "10001", "10001", "10001"],
    "I": ["11111", "00100", "00100", "00100", "00100", "00100", "11111"], "J": ["00111", "00010", "00010", "00010", "00010", "10010", "01100"],
    "K": ["10001", "10010", "10100", "11000", "10100", "10010", "10001"], "L": ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
    "M": ["10001", "11011", "10101", "10101", "10001", "10001", "10001"], "N": ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
    "O": ["01110", "10001", "10001", "10001", "10001", "10001", "01110"], "P": ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
    "R": ["11110", "10001", "10001", "11110", "10100", "10010", "10001"], "S": ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
    "T": ["11111", "00100", "00100", "00100", "00100", "00100", "00100"], "U": ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
    "V": ["10001", "10001", "10001", "10001", "10001", "01010", "00100"], "W": ["10001", "10001", "10001", "10101", "10101", "11011", "10001"],
    "X": ["10001", "10001", "01010", "00100", "01010", "10001", "10001"], "Y": ["10001", "10001", "01010", "00100", "00100", "00100", "00100"],
    "Z": ["11111", "00001", "00010", "00100", "01000", "10000", "11111"],
    "0": ["01110", "10011", "10101", "10101", "11001", "10001", "01110"], "1": ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
    "2": ["01110", "10001", "00001", "00010", "00100", "01000", "11111"], "3": ["11110", "00001", "00001", "01110", "00001", "00001", "11110"],
    "4": ["00010", "00110", "01010", "10010", "11111", "00010", "00010"], "5": ["11111", "10000", "11110", "00001", "00001", "10001", "01110"],
    "6": ["01110", "10000", "10000", "11110", "10001", "10001", "01110"], "7": ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
    "8": ["01110", "10001", "10001", "01110", "10001", "10001", "01110"], "9": ["01110", "10001", "10001", "01111", "00001", "00001", "01110"],
    " ": ["00000"] * 7, "!": ["00100", "00100", "00100", "00100", "00100", "00000", "00100"], "-": ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
}

def text_width(s, px):
    return (len(s) * 6 - 1) * px

def dot_rows(mb, rows, origin, right, down, px, col, hint, lift=None):
    """Rows of '0'/'1' as runs of dots joined: origin is their top left corner, right and down unit ways."""
    O, Rv, Dv = V(origin), V(right), V(down)
    def P(p):
        return (p.x, p.y, p.z + (lift(p.x, p.y) if lift else 0.0))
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
            mb.face([P(a), P(b), P(b + Dv * px), P(a + Dv * px)], col, hint=hint)
            c = c1

def dot_text(mb, s, origin, right, down, px, col, hint, lift=None):
    """A word in dots, from its top left corner."""
    rows = [""] * 7
    for ch in s:
        g = FONT[ch]
        for r in range(7):
            rows[r] += g[r] + "0"
    dot_rows(mb, [row[:-1] for row in rows], origin, right, down, px, col, hint, lift)

def floor_text(mb, s, cx, cy, px, col, z, ang=0.0, lift=None):
    """A word lying on the floor, read from the front of the table (turned by ang), its middle at (cx, cy)."""
    F = Fr(cx, cy, 0.0, ang)
    w, h = text_width(s, px), 7 * px
    dot_text(mb, s, F(-w / 2, h / 2, z), F.d(1, 0, 0), F.d(0, -1, 0), px, col, UP, lift)

class Wall:
    """A frame on an upright face: u along it to the right as it is looked at, v up, w out of it toward whoever
    looks. yaw 0 looks at the table's front (-Y): the backbox's face."""
    def __init__(self, ox, oy, oz, yaw=0.0):
        self.o = (ox, oy, oz)
        a = math.radians(yaw)
        self.r = (math.cos(a), math.sin(a))
        self.n = (math.sin(a), -math.cos(a))

    def __call__(self, u, v, w=0.0):
        return (self.o[0] + self.r[0] * u + self.n[0] * w, self.o[1] + self.r[1] * u + self.n[1] * w, self.o[2] + v)

    def d(self, u, v, w=0.0):
        return (self.r[0] * u + self.n[0] * w, self.r[1] * u + self.n[1] * w, v)

def wall_text(mb, F, s, cu, v_top, px, col, w):
    """A word in dots on an upright face, its middle at cu, its top at v_top, w proud of the face."""
    dot_text(mb, s, F(cu - text_width(s, px) / 2, v_top, w), F.d(1, 0, 0), F.d(0, -1, 0), px, col, F.d(0, 0, 1))

# ================================================================ the table's edge
ARCH_N = 48

def arch_points(lo=0, hi=ARCH_N):
    return [(AR * math.cos(math.pi * i / ARCH_N), YA + AR * math.sin(math.pi * i / ARCH_N)) for i in range(lo, hi + 1)]

def open_edge():
    """The open edge, from the shooter lane's top up the right side, over the arch, down the left side and round the
    front left corner to the outlane's inner line: (x, y, nx, ny), the normal looking out over the drop."""
    run = [(W, LANE_TOP, 1.0, 0.0)]
    for i in range(0, ARCH_N + 1):
        a = math.pi * i / ARCH_N
        run.append((AR * math.cos(a), YA + AR * math.sin(a), math.cos(a), math.sin(a)))
    cx, cy = -W + CORNER, Y0 + CORNER
    for i in range(0, 7):
        a = math.radians(180.0 + 90.0 * i / 6)
        run.append((cx + CORNER * math.cos(a), cy + CORNER * math.sin(a), math.cos(a), math.sin(a)))
    run.append((OUTLANE_X, Y0, 0.0, -1.0))
    return run

def pit_edge():
    """The drain's upper edge: down the left stub, along the V under the two flippers and the mouth between their
    tips, up the right stub. The normal looks into the drain."""
    pts = [(-PIT_AX, PIT_N), (-PIT_AX, PIT_AY), (-TIP_X, TIP_Y), (TIP_X, TIP_Y), (PIT_AX, PIT_AY), (PIT_AX, PIT_N)]
    normals = []
    for a, b in zip(pts, pts[1:]):
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        normals.append(((b[1] - a[1]) / l, -(b[0] - a[0]) / l))
    run = []
    for i, p in enumerate(pts):
        ns = [normals[j] for j in (i - 1, i) if 0 <= j < len(normals)]
        nx, ny = sum(n[0] for n in ns), sum(n[1] for n in ns)
        l = math.hypot(nx, ny)
        run.append((p[0], p[1], nx / l, ny / l))
    return run

OPEN = open_edge()
PIT_RUN = pit_edge()
PIT = [(-PIT_AX, PIT_S), (PIT_AX, PIT_S), (PIT_AX, PIT_AY), (TIP_X, TIP_Y), (-TIP_X, TIP_Y), (-PIT_AX, PIT_AY)]     # anticlockwise

def off_table(x, y):
    """How far outside the table's outline a point is (0 or less: over it)."""
    if y >= YA:
        return math.hypot(x, y - YA) - AR
    dx = abs(x) - W
    dy = Y0 - y
    if x < -W + CORNER and y < Y0 + CORNER:
        return math.hypot(x - (-W + CORNER), y - (Y0 + CORNER)) - CORNER
    if dx > 0 and dy > 0:
        return math.hypot(dx, dy)
    return max(dx, dy)

def to_open_edge(x, y, beyond=False):
    """How far a point is from the nearest open stretch of the edge. With beyond, only the stretches the point lies
    out past count: a car that goes over an edge keeps going outward, it does not come back round a corner behind
    the edge's line (to the plunger's knob in front of the cabinet, say, from the right side's edge)."""
    best = 1e9
    for a, b in zip(OPEN, OPEN[1:]):
        ex, ey = b[0] - a[0], b[1] - a[1]
        l2 = ex * ex + ey * ey
        t = 0.0 if l2 < 1e-12 else max(0.0, min(1.0, ((x - a[0]) * ex + (y - a[1]) * ey) / l2))
        px, py = a[0] + ex * t, a[1] + ey * t
        if beyond and (x - px) * (a[2] + b[2]) + (y - py) * (a[3] + b[3]) < 0.0:
            continue
        best = min(best, math.hypot(x - px, y - py))
    return best

def in_pit(x, y, margin=0.0):
    """Over the drain (or within margin of it)."""
    if abs(x) > PIT_AX + margin or y < PIT_S - margin:
        return False
    ax = abs(x)
    top = TIP_Y if ax <= TIP_X else TIP_Y + (PIT_AY - TIP_Y) * (ax - TIP_X) / (PIT_AX - TIP_X)
    return y < top + margin

def edge_point(o, w, z=0.0):
    """In from the edge's point o by w."""
    return (o[0] - o[2] * w, o[1] - o[3] * w, z)

# ================================================================ the playfield (still)
def build_field(root):
    """The floor: the whole slab but the drain, in five pieces that share their corners."""
    mb = MB()
    upper = [(-W, PIT_AY), (-PIT_AX, PIT_AY), (PIT_AX, PIT_AY), (W, PIT_AY)] + arch_points()
    left = [(-PIT_AX, Y0), (-PIT_AX, PIT_S), (-PIT_AX, PIT_AY), (-W, PIT_AY)] + arc((-W + CORNER, Y0 + CORNER), CORNER, 180.0, 270.0, 6)
    right = [(W, Y0), (W, PIT_AY), (PIT_AX, PIT_AY), (PIT_AX, PIT_S), (PIT_AX, Y0)]
    front = [(-PIT_AX, Y0), (PIT_AX, Y0), (PIT_AX, PIT_S), (-PIT_AX, PIT_S)]
    tongue = [(-PIT_AX, PIT_AY), (-TIP_X, TIP_Y), (TIP_X, TIP_Y), (PIT_AX, PIT_AY)]
    for poly in (upper, left, right, front, tongue):
        flat(mb, poly, 0.0, FIELD)
    return mb.build("ROAD_SumoPinballField", parent=root)

def lip_run(mb, run, step, top, caps=False):
    """A lip along a stretch of edge: a kerb 8 cm high, its step facing the floor, sloping down to the edge."""
    for a, b in zip(run, run[1:]):
        inward = (-(a[2] + b[2]) / 2, -(a[3] + b[3]) / 2, 0.0)
        mb.face([edge_point(a, LIP_W), edge_point(b, LIP_W), edge_point(b, LIP_W, LIP_H), edge_point(a, LIP_W, LIP_H)], step, hint=inward)
        mb.face([edge_point(a, LIP_W, LIP_H), edge_point(b, LIP_W, LIP_H), edge_point(b, 0.3, LIP_H), edge_point(a, 0.3, LIP_H)], top, hint=UP)
        mb.face([edge_point(a, 0.3, LIP_H), edge_point(b, 0.3, LIP_H), edge_point(b, 0.0), edge_point(a, 0.0)], top, hint=UP)
    if caps:
        for o, other in ((run[0], run[1]), (run[-1], run[-2])):
            away = (o[0] - other[0], o[1] - other[1], 0.0)
            mb.face([edge_point(o, LIP_W), edge_point(o, LIP_W, LIP_H), edge_point(o, 0.3, LIP_H), edge_point(o, 0.0)], step, hint=away)

def build_lip(root):
    """The lip along every open edge (white rubber) and along the drain's upper edge (yellow: the flippers lie on it)."""
    mb = MB()
    lip_run(mb, OPEN, GRAPH, WHITE)
    lip_run(mb, PIT_RUN, BLK, YEL)
    return mb.build("SOLID_SumoPinballLip", parent=root)

def dome_z(x, y):
    """The dome's height over a point of the floor."""
    r2 = x * x + y * y
    if r2 >= DOME_R * DOME_R:
        return 0.0
    return math.sqrt(DOME_BALL * DOME_BALL - r2) - (DOME_BALL - DOME_H)

DOME_RINGS = (0.0, 1.5, 2.9, 4.2, 5.2, DOME_R)
DOME_N = 36

def build_dome(root):
    """The jackpot dome: a low hill of twelve wedges round a gold boss, a dark band of lights (LIT_: three groups, lit
    in turn) and a gold rim."""
    mb = MB()
    lit = [MB(), MB(), MB()]
    def P(r, i, lift=0.0):
        a = 2 * math.pi * i / DOME_N
        x, y = r * math.cos(a), r * math.sin(a)
        return (x, y, dome_z(x, y) + lift)
    for k in range(len(DOME_RINGS) - 1):
        r0, r1 = DOME_RINGS[k], DOME_RINGS[k + 1]
        for i in range(DOME_N):
            if k == 0:
                col = GOLD if i % 2 == 0 else GOLD_D
            elif k in (1, 2):
                col = (RED, CREAM)[(i // 3) % 2]
            elif k == 3:
                col = NAVY
            else:
                col = GOLD if i % 2 == 0 else YEL
            if r0 < 1e-6:
                mb.face([P(0.0, 0), P(r1, i), P(r1, i + 1)], col, hint=UP)
            else:
                mb.face([P(r0, i), P(r1, i), P(r1, i + 1), P(r0, i + 1)], col, hint=UP)
    for i in range(DOME_N):                               # the band's lights, a hand's width over it
        a0, a1 = i + 0.14, i + 0.86
        lit[i % 3].face([P(4.38, a0, 0.02), P(5.02, a0, 0.02), P(5.02, a1, 0.02), P(4.38, a1, 0.02)], (YEL2, ORANGE2, WARM2)[i % 3], hint=UP)
    for k in range(8):                                    # eight arrows in the field between the starts, pointing at the dome
        t = math.radians(22.5 + 45.0 * k)
        arrow(lit[k % 3], 12.3 * math.cos(t), 12.3 * math.sin(t), -math.cos(t), -math.sin(t), 1.3, 0.55, ZG, (YEL2, ORANGE2, WARM2)[k % 3])
    trim = MB()
    star(trim, (0.0, 0.0), 1.25, 0.52, 0.02, RED, lift=dome_z)
    for i in range(12):
        a = math.radians(15.0 + 30.0 * i)
        x, y = 5.62 * math.cos(a), 5.62 * math.sin(a)
        revolve(trim, [(0.2, dome_z(x, y) - 0.01), (0.2, dome_z(x, y) + 0.07), (0.0, dome_z(x, y) + 0.1)], 6, [GOLD_D, CHROME], c=(x, y))
    trim.build("DECO_SumoPinballDomeTrim", parent=root)
    return mb.build("ROAD_SumoPinballDome", parent=root), [g.build("LIT_SumoPinballDome_" + t, parent=root) for g, t in zip(lit, "abc")]

# ================================================================ the front: apron, lockdown bar, drain
def build_apron(root):
    """The two apron blocks either side of the drain and the lockdown bar across the table's front: walls. No faces
    where they stand against each other."""
    mb = MB()
    bx0, bx1 = OUTLANE_X, RAIL_OUT + RAIL_T
    rect(mb, bx0, bx1, Y0, PIT_S, LOCK_H, CHROME)
    quad(mb, ID, [(bx0, Y0, 0.0), (bx1, Y0, 0.0), (bx1, Y0, LOCK_H), (bx0, Y0, LOCK_H)], ALU, (0, -1, 0))
    quad(mb, ID, [(bx0, Y0, 0.0), (bx0, PIT_S, 0.0), (bx0, PIT_S, LOCK_H), (bx0, Y0, LOCK_H)], ALU_D, (-1, 0, 0))
    quad(mb, ID, [(bx1, Y0, 0.0), (bx1, PIT_S, 0.0), (bx1, PIT_S, LOCK_H), (bx1, Y0, LOCK_H)], ALU_D, (1, 0, 0))
    for x0, x1, z0 in ((bx0, -PIT_AX, APRON_H), (-PIT_AX, PIT_AX, 0.0), (PIT_AX, APRON_EAST, APRON_H), (APRON_EAST, bx1, 0.0)):
        quad(mb, ID, [(x0, PIT_S, z0), (x1, PIT_S, z0), (x1, PIT_S, LOCK_H), (x0, PIT_S, LOCK_H)], ALU_D, (0, 1, 0))
    for poly in (APRON_L, APRON_R):
        slab(mb, ID, poly, 0.0, APRON_H, ALU_D, top=ALU2, skip=(0,), bands=[(0.2, ALU), (APRON_H - 0.16, CHROME)])
    return mb.build("SOLID_SumoPinballApron", parent=root)

def build_apron_trim(root):
    """What lies on the aprons: the two cards (the rules, the scores), their print, screws, the stripes and a red
    light at the drain's side."""
    mb, glow = MB(), MB()
    zp, zd, ze = APRON_H + 0.015, APRON_H + 0.03, APRON_H + 0.045
    for side, (x0, x1) in ((-1, (-15.6, -10.9)), (1, (10.9, 16.4))):
        y0, y1 = -28.9, -22.6
        rect(mb, x0, x1, y0, y1, zp, CREAM)
        rect(mb, x0 + 0.25, x1 - 0.25, y1 - 1.25, y1 - 0.3, zd, RED if side < 0 else BLUE)
        w = x1 - x0
        if side < 0:
            floor_text(mb, "KURALLAR", (x0 + x1) / 2, y1 - 0.78, 0.085, WHITE, ze)
            for row in range(7):                          # the rules: lines of print, a bullet before each
                yy = y1 - 2.0 - 0.56 * row
                rect(mb, x0 + 0.35, x0 + 0.6, yy - 0.12, yy + 0.12, zd, RED)
                rect(mb, x0 + 0.85, x0 + 0.85 + (w - 1.3) * (0.95, 0.7, 0.86, 0.6, 0.9, 0.75, 0.5)[row], yy - 0.07, yy + 0.07, zd, GRAPH)
        else:
            floor_text(mb, "DEV LANGIRT", (x0 + x1) / 2, y1 - 0.78, 0.075, WHITE, ze)
            for row, (label, bar) in enumerate((("TAMPON", 0.5), ("SAPAN", 0.62), ("FLIPPER", 0.74), ("JACKPOT", 0.95))):
                yy = y1 - 2.15 - 0.95 * row
                floor_text(mb, label, x0 + 0.45 + text_width(label, 0.05) / 2, yy, 0.05, GRAPH, zd)
                rect(mb, x0 + 3.0, x0 + 3.0 + (w - 3.5) * bar, yy - 0.16, yy + 0.16, zd, (YEL, ORANGE, RED, MAGENTA)[row])
        for (sx, sy) in ((x0 + 0.3, y0 + 0.3), (x1 - 0.3, y0 + 0.3), (x0 + 0.3, y1 - 0.3), (x1 - 0.3, y1 - 0.3)):
            disc(mb, 0.16, 6, STEEL_D, ze, c=(sx, sy))
    rect(mb, 16.52, 16.96, -28.7, -19.0, zp, CREAM)       # the shooter's gauge, along the lane's side of the right apron
    for k in range(19):
        yy = -28.4 + 0.5 * k
        rect(mb, 16.58, 16.9 if k % 5 == 0 else 16.76, yy - 0.04, yy + 0.04, zd, RED if k % 5 == 0 else GRAPH)
    # A warning stripe along each block's edge over the drain, and a red light at its end (lit by itself).
    for side in (-1, 1):
        x = side * (PIT_AX + 0.5)
        for k in range(8):
            y0 = PIT_S + 0.5 + k * 1.05
            rect(mb, x - 0.3, x + 0.3, y0, y0 + 0.52, zp, YEL if k % 2 == 0 else BLK)
        disc(glow, 0.34, 8, RED_HOT, zd, c=(side * (PIT_AX + 0.5), PIT_N - 0.6))
    # The button on the lockdown bar, over the drain: a red dome in a chrome bezel.
    bc = (0.0, (Y0 + PIT_S) / 2)
    revolve(mb, [(0.5, LOCK_H), (0.5, LOCK_H + 0.07), (0.38, LOCK_H + 0.07)], 12, [ALU_D, CHROME], c=bc)
    revolve(glow, [(0.36, LOCK_H + 0.07), (0.36, LOCK_H + 0.16), (0.24, LOCK_H + 0.26), (0.0, LOCK_H + 0.3)], 12, [RED_HOT, RED2, RED_HOT], c=bc)
    return mb.build("DECO_SumoPinballApronTrim", parent=root), glow.build("DECO_SumoPinballGlow_apron", parent=root)

def ball_colour(nu, nv):
    """A steel ball's look in flat colours: the floor's blue in its underside, a dark horizon, bright above, a glint."""
    def col(k, i):
        f = (k + 0.5) / nv
        if f < 0.16:
            return BLK3
        if f < 0.40:
            return FIELD_L if (i * 8 // nu) % 4 else FIELD
        if f < 0.52:
            return STEEL_D
        if f < 0.68:
            return ALU_D if i % 2 else ALU_DD
        if f < 0.88:
            return WHITE if (i * 8 // nu) == 1 and f > 0.7 else ALU
        return CHROME
    return col

def build_drain(root):
    """The drain under the field: upright walls that stop a car flying across it (COL_: nothing of them to land on),
    the same drawn a finger behind, a red strip of light round them, the ball trough far down with three balls
    waiting in it."""
    col, mb, glow = MB(), MB(), MB()
    n = len(PIT)
    for i in range(n):
        a, b = PIT[i], PIT[(i + 1) % n]
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        inx, iny = -(b[1] - a[1]) / l, (b[0] - a[0]) / l          # into the drain (the outline runs anticlockwise)
        col.face([(a[0], a[1], 0.0), (b[0], b[1], 0.0), (b[0], b[1], PIT_DEEP), (a[0], a[1], PIT_DEEP)], BLK, hint=(inx, iny, 0.0))
        def back(p, z, d=0.012):
            return (p[0] - inx * d, p[1] - iny * d, z)
        for z0, z1, c in ((-0.9, 0.0, GRAPH), (-3.3, -0.9, BLK3), (BODY_Z + 0.4, -3.3, BLK)):
            mb.face([back(a, z0), back(b, z0), back(b, z1), back(a, z1)], c, hint=(inx, iny, 0.0))
        if l > 2.0:
            sx, sy = (b[0] - a[0]) / l, (b[1] - a[1]) / l
            p, q = (a[0] + sx * 0.6 + inx * 0.03, a[1] + sy * 0.6 + iny * 0.03), (b[0] - sx * 0.6 + inx * 0.03, b[1] - sy * 0.6 + iny * 0.03)
            glow.face([(p[0], p[1], -3.95), (q[0], q[1], -3.95), (q[0], q[1], -3.7), (p[0], p[1], -3.7)], RED_HOT, hint=(inx, iny, 0.0))
    cap(mb, ID, PIT, BODY_Z + 0.4, PITCH)
    # The trough: a chrome channel sloping to the shooter lane's side, the balls at its low end, the kicker at its high one.
    def tz(x):
        return -6.1 - 1.3 * (x + 8.4) / 16.8
    y0, y1 = -28.9, -25.7
    quad(mb, ID, [(-8.4, y0, tz(-8.4)), (8.4, y0, tz(8.4)), (8.4, y1, tz(8.4)), (-8.4, y1, tz(-8.4))], ALU_D, (0, 0, 1))
    for y in (y0, y1):
        tube(mb, (-8.4, y, tz(-8.4) + 0.3), (8.4, y, tz(8.4) + 0.3), 0.16, 0.16, 6, CHROME3, shade=True)
    for bx in (7.0, 4.4, 1.8):
        sphere(mb, (bx, (y0 + y1) / 2, tz(bx) + BALL_R), BALL_R, 12, 8, ball_colour(12, 8))
    fbox(mb, ID, -8.3, -7.0, y0 + 0.5, y1 - 0.5, tz(-8.0), tz(-8.0) + 1.5, RED, top=RED2, skip=("bottom",))
    return col.build("COL_SumoPinballDrain", parent=root), mb.build("DECO_SumoPinballDrain", parent=root), glow.build("DECO_SumoPinballGlow_drain", parent=root)

# ================================================================ the shooter lane
def post(mb, c, r, h, ring_col, sleeve=True):
    """A rubber post: a chrome pin on a foot, a ring of rubber round its waist."""
    revolve(mb, [(r + 0.16, 0.0), (r + 0.16, 0.16), (r, 0.26), (r, h - 0.22), (r + 0.08, h - 0.16), (r + 0.08, h - 0.06), (r - 0.06, h), (0.0, h)], 10,
            [ALU_DD, ALU_D, CHROME, ALU, ALU_D, CHROME, ALU2], c=c, a0=18.0)
    if sleeve:
        revolve(mb, [(r, 0.34), (r + 0.26, 0.4), (r + 0.26, 0.82), (r, 0.88)], 10, [ring_col, ring_col, ring_col], c=c, a0=18.0)

def build_lane(root):
    """The shooter lane in the front right corner: two rails from the lockdown bar up to its gate (where the right
    outlane ends), a rubber post at the inner one's end. The steel ball waits in it on the plunger."""
    mb = MB()
    for x0 in (RAIL_IN, RAIL_OUT):
        fbox(mb, ID, x0, x0 + RAIL_T, PIT_S, LANE_TOP, 0.0, RAIL_H, BLK3, top=CHROME, skip=("-y", "bottom"), sides={"+y": ALU_D})
    post(mb, (RAIL_IN + RAIL_T / 2, LANE_TOP + 0.12), 0.34, 1.2, WHITE)      # (the outer rail ends at the table's edge: no room for one)
    fbox(mb, ID, RAIL_IN + RAIL_T, RAIL_OUT, LANE_TOP - 0.55, LANE_TOP - 0.37, 0.0, 0.8, ALU, top=CHROME, skip=("bottom", "-x", "+x"))
    ball = MB()
    sphere(ball, BALL, BALL_R, 18, 12, ball_colour(18, 12))
    return mb.build("SOLID_SumoPinballLane", parent=root), ball.build("SOLID_SumoPinballBall", parent=root)

def build_plunger(root):
    """The plunger behind the ball: its rubber tip, the rod through the lockdown bar, the spring round it, the housing
    and the black knob out in front of the cabinet."""
    mb = MB()
    x, z = BALL[0], BALL[2]
    tip = BALL[1] - BALL_R
    tube(mb, (x, tip - 0.5, z), (x, tip, z), 0.5, 0.5, 10, [RUBBER, BLK3], cap0=BLK3, cap1=RUBBER)
    tube(mb, (x, Y0 - 3.3, z), (x, tip - 0.5, z), 0.2, 0.2, 8, CHROME3, shade=True)
    turns, per = 6, 8                                     # the spring
    ys = lin(tip - 0.6, PIT_S + 0.1, turns * per)
    pts = [(x + 0.42 * math.cos(2 * math.pi * i / per), ys[i], z + 0.42 * math.sin(2 * math.pi * i / per)) for i in range(turns * per + 1)]
    for i, (p, q) in enumerate(zip(pts, pts[1:])):
        tube(mb, p, q, 0.07, 0.07, 3, [ALU, ALU_D, ALU_DD], a0=0.37 * i)
    lathe(mb, (x, Y0, z), (0, -1, 0), [(0.95, 0.0), (0.95, 0.12), (0.6, 0.2), (0.6, 0.5), (0.2, 0.5)], 12, [ALU_DD, CHROME, ALU, ALU_D])
    lathe(mb, (x, Y0 - 3.3, z), (0, -1, 0), [(0.2, 0.0), (0.62, 0.0), (0.7, 0.12), (0.7, 1.0), (0.56, 1.22), (0.0, 1.22)], 12, [BLK3, BLK2, BLK3, GRAPH, BLK2])
    return mb.build("DECO_SumoPinballPlunger", parent=root)

# ================================================================ the slingshots
def band_hull(posts, r, n=5):
    """Round the posts (anticlockwise), r out from them: the outline of the rubber band stretched on them."""
    out = []
    m = len(posts)
    for i in range(m):
        p0, p1, p2 = posts[i - 1], posts[i], posts[(i + 1) % m]
        a_in = math.degrees(math.atan2(p1[1] - p0[1], p1[0] - p0[0])) - 90.0
        a_out = math.degrees(math.atan2(p2[1] - p1[1], p2[0] - p1[0])) - 90.0
        while a_out < a_in:
            a_out += 360.0
        for k in range(n + 1):
            a = math.radians(a_in + (a_out - a_in) * k / n)
            out.append((p1[0] + r * math.cos(a), p1[1] + r * math.sin(a)))
    return out

def sling_posts(side):
    t, o, i = SLING_POSTS[side]
    return [t, o, i] if side < 0 else [t, i, o]            # anticlockwise

def sling_face(side):
    """A slingshot's kicking face: its two ends on the band, its middle, the way along it and the way it kicks
    (toward the table's middle line)."""
    t, _, i = SLING_POSTS[side]
    dx, dy = i[0] - t[0], i[1] - t[1]
    l = math.hypot(dx, dy)
    tx, ty = dx / l, dy / l
    nx, ny = -ty, tx
    if nx * side > 0:
        nx, ny = -nx, -ny
    a = (t[0] + nx * SLING_BAND, t[1] + ny * SLING_BAND)
    b = (i[0] + nx * SLING_BAND, i[1] + ny * SLING_BAND)
    return a, b, ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2), (tx, ty), (nx, ny)

def build_sling(root, side, plastics):
    """A slingshot: a triangle of three posts with a rubber band round them (a wall), its cover on top; the kicker
    behind the band on its long face (KICK_: it snaps out along the face's normal, about its origin) and its lamps
    (LIT_: two under the cover, an arrow set into the floor in front)."""
    tag = "L" if side < 0 else "R"
    posts = sling_posts(side)
    hull = band_hull(posts, SLING_BAND)
    mb = MB()
    slab(mb, ID, hull, 0.0, SLING_H, BLK3, top=YEL, bands=[(0.36, WHITE), (0.8, YEL2)])
    for p in posts:
        revolve(mb, [(0.36, SLING_H), (0.36, SLING_H + 0.14), (0.24, SLING_H + 0.22), (0.0, SLING_H + 0.22)], 8, [CHROME, ALU, CHROME], c=p)
    # The cover's print: a red field, a yellow one in it, a star.
    cx, cy = sum(p[0] for p in posts) / 3, sum(p[1] for p in posts) / 3
    flat(plastics, inset(hull, 0.42), SLING_H + 0.015, RED)
    flat(plastics, inset(posts, 0.3), SLING_H + 0.03, BLUE)
    star(plastics, (cx, cy), 1.25, 0.52, SLING_H + 0.045, WHITE)

    a, b, mid, (tx, ty), (nx, ny) = sling_face(side)
    half = math.hypot(b[0] - a[0], b[1] - a[1]) / 2 - 1.5
    kick = MB()
    ang = math.degrees(math.atan2(ty, tx))
    K = Fr(0.0, 0.0, 0.0, ang, flip=(tx * ny - ty * nx) < 0)       # x along the face, y the way it kicks
    fbox(kick, K, -half, half, -0.32, -0.06, 0.34, 0.84, RED_D, top=ALU, skip=("bottom",), sides={"+y": RED})
    for q in (-half + 0.5, half - 0.5):
        fbox(kick, K, q - 0.14, q + 0.14, -0.9, -0.32, 0.5, 0.7, ALU_D, skip=("+y",))

    lit = MB()
    for p in (posts[0], posts[1] if side < 0 else posts[2]):       # under the cover, by the top post and the outer one
        lx, ly = cx + (p[0] - cx) * 0.5, cy + (p[1] - cy) * 0.5
        revolve(lit, [(0.5, SLING_H + 0.045), (0.36, SLING_H + 0.3), (0.0, SLING_H + 0.38)], 6, [WARM2, WARM], c=(lx, ly))
    fx, fy = mid[0] + nx * 1.45, mid[1] + ny * 1.45
    flat(lit, [(fx + nx * 0.75, fy + ny * 0.75), (fx - nx * 0.55 + tx * 0.95, fy - ny * 0.55 + ty * 0.95), (fx - nx * 0.55 - tx * 0.95, fy - ny * 0.55 - ty * 0.95)], 0.05, ORANGE2)
    for q in (-3.4, 3.4):
        gx, gy = mid[0] + nx * 1.25 + tx * q, mid[1] + ny * 1.25 + ty * q
        flat(lit, [(gx + nx * 0.5, gy + ny * 0.5), (gx - nx * 0.35 + tx * 0.55, gy - ny * 0.35 + ty * 0.55), (gx - nx * 0.35 - tx * 0.55, gy - ny * 0.35 - ty * 0.55)], 0.05, YEL2)
    return (mb.build("SOLID_SumoPinballSling_" + tag, parent=root), kick.build("KICK_SumoPinballSling_" + tag, loc=(mid[0], mid[1], 0.0), parent=root),
            lit.build("LIT_SumoPinballSling_" + tag, parent=root))

# ================================================================ the pop bumpers
def build_bumper(root, k, c, tint, tint2):
    """A pop bumper, about its origin (its foot's middle): the body on its skirt (a wall), the chrome ring that
    slams down on a hit (RING_), the cap that flashes (CAP_) and a ring of light in the floor round it (LIT_)."""
    name = "SumoPinballBumper_%d" % (k + 1)
    body, ring, capm, lit = MB(), MB(), MB(), MB()
    def body_col(step, i):
        if step == 3:
            return tint if (i // 2) % 2 == 0 else WHITE
        return (WHITE, IVORY, GRAPH, None, CHROME, ALU, BLK3)[step]
    revolve(body, [(BUMPER_R, 0.0), (BUMPER_R, 0.05), (1.38, 0.3), (1.22, 0.3), (1.22, 1.42), (1.36, 1.5), (1.36, 1.62), (0.0, 1.62)], 24, body_col)
    revolve(ring, [(1.56, 0.94), (1.8, 0.94), (1.8, 1.1), (1.56, 1.1), (1.56, 0.94)], 24, [ALU_DD, ALU, CHROME, ALU_D])
    for a in (30.0, 150.0, 270.0):
        x, y, _ = pol(1.68, a)
        tube(ring, (x, y, 1.1), (x, y, 1.6), 0.07, 0.07, 4, [ALU])
    def cap_col(step, i):
        if step == 2:
            return tint if (i // 2) % 2 == 0 else tint2
        return (WARM, tint2, None, tint, tint2)[step]
    revolve(capm, [(1.25, 1.56), (2.0, 1.56), (2.1, 1.72), (1.86, 2.04), (1.2, 2.26), (0.0, 2.26)], 24, cap_col)
    star(capm, (0.0, 0.0), 1.0, 0.42, 2.275, WHITE)
    flat_ring(lit, 2.12, 2.62, lin(0.0, 360.0, 24), tint2, 0.05)
    loc = (c[0], c[1], 0.0)
    return (body.build("SOLID_" + name, loc=loc, parent=root), ring.build("RING_" + name, loc=loc, parent=root),
            capm.build("CAP_" + name, loc=loc, parent=root), lit.build("LIT_SumoPinballSkirt_%d" % (k + 1), loc=loc, parent=root))

# ================================================================ lane guides, targets, posts, the spinner, the tower
def build_guides(root):
    """The top lanes' four guides: low walls with a rubber ring at each end and a wire along the top. Three
    car-wide chutes between them, out to the arch."""
    mb = MB()
    y0, y1 = GUIDE_Y
    for x in GUIDE_X:
        prism(mb, ID, rrect(x - 0.26, x + 0.26, y0, y1, 0.26), 0.0, 0.85, WHITE, top=RED, bevel=0.07, bevel_col=CREAM)
        for y in (y0 + 0.26, y1 - 0.26):
            revolve(mb, [(0.3, 0.26), (0.48, 0.32), (0.48, 0.62), (0.3, 0.68)], 10, [BLK3, BLK2, BLK3], c=(x, y), a0=18.0)
            tube(mb, (x, y, 0.85), (x, y, 1.08), 0.07, 0.07, 4, [ALU])
        tube(mb, (x, y0 + 0.2, 1.06), (x, y1 - 0.2, 1.06), 0.07, 0.07, 5, CHROME3, shade=True)
    return mb.build("SOLID_SumoPinballGuides", parent=root)

def build_bank(root):
    """The target bank on the left edge: three round targets on a steel bracket, their arrows in the floor (LIT_)."""
    mb, lit = MB(), MB()
    x0, x1, y0, y1 = BANK
    fbox(mb, ID, x0, x1, y0, y1, 0.0, 1.15, STEEL_D, top=ALU_D, skip=("bottom",))
    for n in range(3):
        yc = y0 + (y1 - y0) * (n + 0.5) / 3
        lathe(mb, (x1, yc, 0.95), (1, 0, 0), [(0.84, 0.0), (0.84, 0.2), (0.5, 0.2), (0.5, 0.24), (0.0, 0.24)], 12, [YEL2, YEL, RED_D, RED])
        ax = x1 + 2.3
        flat(lit, [(ax - 0.75, yc), (ax + 0.45, yc + 0.62), (ax + 0.45, yc - 0.62)], 0.05, (RED2, YEL2, CYAN)[n])
    return mb.build("SOLID_SumoPinballBank", parent=root), lit.build("LIT_SumoPinballTargets", parent=root)

def build_posts(root, plastics):
    """Rubber posts: one by each of the arch's shoulders, three along each flank of the top lanes - a car's width
    apart, a sieve before the edge - carrying a printed plastic over a car's roof, two flashers on each (LIT_)."""
    mb, flash = MB(), MB()
    for c in POSTS:
        tall = c in FLANK_POSTS
        post(mb, c, 0.36, 2.25 if tall else 1.3, RUBBER_RED)
    arch_c = (0.0, YA)
    for s in (-1.0, 1.0):
        a0, a1 = FLANK[0] - 4.0, FLANK[-1] + 4.0
        angs = [a if s > 0 else 180.0 - a for a in lin(a0, a1, 8)]
        z0, z1 = 2.2, 2.3                                 # (the posts' heads stand a little way into it)
        for i in range(8):
            p0, p1 = angs[i], angs[i + 1]
            plastics.face([pol(17.8, p0, z1, arch_c), pol(19.6, p0, z1, arch_c), pol(19.6, p1, z1, arch_c), pol(17.8, p1, z1, arch_c)], BLUE, hint=UP)
            plastics.face([pol(17.8, p0, z0, arch_c), pol(19.6, p0, z0, arch_c), pol(19.6, p1, z0, arch_c), pol(17.8, p1, z0, arch_c)], NAVY, hint=DOWN)
            plastics.face([pol(18.15, p0, z1 + 0.015, arch_c), pol(19.25, p0, z1 + 0.015, arch_c), pol(19.25, p1, z1 + 0.015, arch_c), pol(18.15, p1, z1 + 0.015, arch_c)],
                          YEL if i % 2 == 0 else RED, hint=UP)
            for r, way in ((17.8, -1.0), (19.6, 1.0)):
                mid = math.radians((p0 + p1) / 2)
                plastics.face([pol(r, p0, z0, arch_c), pol(r, p1, z0, arch_c), pol(r, p1, z1, arch_c), pol(r, p0, z1, arch_c)], SKY, hint=(way * math.cos(mid), way * math.sin(mid), 0.0))
        for end, way in ((angs[0], -1.0), (angs[-1], 1.0)):
            t = math.radians(end)
            turn = way * (1.0 if s > 0 else -1.0)
            plastics.face([pol(17.8, end, z0, arch_c), pol(19.6, end, z0, arch_c), pol(19.6, end, z1, arch_c), pol(17.8, end, z1, arch_c)], SKY,
                          hint=(-turn * math.sin(t), turn * math.cos(t), 0.0))
        for a in ((FLANK[0] + FLANK[1]) / 2, (FLANK[1] + FLANK[2]) / 2):       # the flashers, between the posts
            x, y, _ = pol(FLANK_R, a if s > 0 else 180.0 - a, 0.0, arch_c)
            revolve(flash, [(0.62, z1 + 0.03), (0.5, z1 + 0.34), (0.2, z1 + 0.5), (0.0, z1 + 0.52)], 8, [RED_HOT, RED2, WARM], c=(x, y))
    # Three more flashers set into the field in the bumpers' nest.
    for (x, y) in ((0.0, 16.3), (-4.6, 19.4), (4.6, 19.4)):
        disc(flash, 0.8, 8, WARM2, ZG, c=(x, y), a0=22.5)
    return mb.build("SOLID_SumoPinballPosts", parent=root), flash.build("LIT_SumoPinballFlashers", parent=root)

def build_spinner(root):
    """The spinner over the right lane: two posts with the axle between them (walls) and the plate that spins when a
    car goes under it (SPIN_, about its origin on the axle)."""
    mb, plate = MB(), MB()
    (xa, ya), (xb, yb) = SPINNER
    for c in SPINNER:
        revolve(mb, [(0.42, 0.0), (0.42, 0.16), (0.26, 0.28), (0.26, SPINNER_Z + 0.75), (0.34, SPINNER_Z + 0.82), (0.34, SPINNER_Z + 0.95), (0.0, SPINNER_Z + 0.95)], 8,
                [ALU_DD, ALU_D, CHROME, ALU, CHROME, ALU2], c=c, a0=22.5)
        revolve(mb, [(0.26, 0.36), (0.44, 0.42), (0.44, 0.9), (0.26, 0.96)], 8, [WHITE, WHITE, WHITE], c=c, a0=22.5)
    tube(mb, (xa + 0.2, ya, SPINNER_Z), (xb - 0.2, yb, SPINNER_Z), 0.06, 0.06, 5, CHROME3, shade=True)
    tube(mb, (xa, ya, SPINNER_Z + 0.82), (xb, yb, SPINNER_Z + 0.82), 0.09, 0.09, 5, CHROME3, shade=True)
    hw, hh, t = (xb - xa) / 2 - 0.62, 0.72, 0.045
    fbox(plate, ID, -hw, hw, -t, t, -hh, hh, RED, sides={"+y": WHITE, "-y": RED})
    for face, col in ((-1.0, WHITE), (1.0, RED)):
        F = Wall(0.0, 0.0, 0.0, 0.0 if face < 0 else 180.0)
        star(plate, (0.0, 0.0), 0.58, 0.25, t + 0.012, col, F=F, hint=F.d(0, 0, 1))
        for u in (-hw + 0.3, hw - 0.3):
            quad(plate, F, [(u - 0.1, -hh + 0.15, t + 0.012), (u + 0.1, -hh + 0.15, t + 0.012), (u + 0.1, hh - 0.15, t + 0.012), (u - 0.1, hh - 0.15, t + 0.012)], col, (0, 0, 1))
    origin = ((xa + xb) / 2, (ya + yb) / 2, SPINNER_Z)
    return mb.build("SOLID_SumoPinballSpinnerPosts", parent=root), plate.build("SPIN_SumoPinballSpinner", loc=origin, parent=root)

def build_tower(root):
    """The tower the wire ramps start from, by the arch on the right: a chrome tube with collars (a wall), a red
    lamp on its head."""
    mb, glow = MB(), MB()
    def col(k, i):
        return (ALU_DD, ALU_D, None, CHROME, ALU_D, CHROME, None, CHROME, ALU_D, CHROME, None, ALU_D, CHROME, ALU2)[k] or (ALU if i % 2 == 0 else ALU2)
    r = TOWER_R
    revolve(mb, [(r + 0.25, 0.0), (r + 0.25, 0.22), (r, 0.4), (r, 2.6), (r + 0.1, 2.66), (r + 0.1, 2.9), (r, 2.96), (r, 5.4), (r + 0.1, 5.46), (r + 0.1, 5.7), (r, 5.76),
                 (r, TOWER_H - 0.3), (r + 0.16, TOWER_H - 0.2), (r + 0.16, TOWER_H), (0.0, TOWER_H)], 12, col, c=TOWER)
    revolve(glow, [(0.5, TOWER_H), (0.5, TOWER_H + 0.35), (0.3, TOWER_H + 0.6), (0.0, TOWER_H + 0.66)], 8, [RED_HOT, RED2, RED_HOT], c=TOWER)
    return mb.build("SOLID_SumoPinballTower", parent=root), glow.build("DECO_SumoPinballGlow_tower", parent=root)

LOOSE = ((-10.8, 6.0), (10.8, 6.6), (-4.6, 10.2), (4.4, -10.6), (-12.4, 17.5), (12.6, 19.0))

def build_token(root, n, loc):
    """A loose arcade token (BRK_: a puck a car sends skating): gold, milled round its edge, a star struck in it."""
    mb = MB()
    def col(k, i):
        return (GOLD if i % 2 == 0 else GOLD_D) if k == 1 else (GOLD_D, None, YEL, GOLD)[k]
    revolve(mb, [(0.0, 0.01), (1.0, 0.01), (1.0, 0.26), (0.88, 0.32), (0.0, 0.32)], 14, col)        # (its underside on no rung of the floor's print)
    star(mb, (0.0, 0.0), 0.56, 0.24, 0.335, GOLD_D, a0=18.0 * n)
    return mb.build("BRK_token_%d" % n, loc=loc, parent=root)

# ================================================================ the wire ramps over the field (looked at only)
RAMP_L = [(TOWER[0], TOWER[1], 8.3), (13.2, 25.6, 8.5), (8.6, 27.9, 8.6), (3.0, 29.0, 8.6), (-3.0, 29.0, 8.6), (-8.6, 27.9, 8.5), (-13.0, 24.8, 8.3),
          (-16.0, 19.0, 8.0), (-17.0, 12.0, 7.6), (-17.0, 4.8, 7.2), (-16.6, -1.5, 6.6), (-15.4, -6.0, 5.6), (-14.4, -9.4, 4.7)]
RAMP_R = [(TOWER[0], TOWER[1], 8.3), (17.4, 16.0, 8.0), (17.6, 8.0, 7.5), (17.2, 0.5, 6.8), (16.2, -5.0, 5.7), (15.2, -9.0, 4.7)]

def spline(path, n=3):
    """A smooth line through the points (Catmull-Rom), n pieces to each stretch."""
    P = [V(p) for p in path]
    out = []
    for i in range(len(P) - 1):
        p0, p1, p2, p3 = P[max(0, i - 1)], P[i], P[i + 1], P[min(len(P) - 1, i + 2)]
        for k in range(n):
            t = k / n
            out.append(tuple(0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3)))
    out.append(tuple(P[-1]))
    return out

def habitrail(mb, path, half=0.46, r=0.085, hoop=2.4):
    """A wire ramp along a path: two rails and a hoop under them every so often."""
    path = spline(path)
    pts = [V(p) for p in path]
    sides = []
    for i, p in enumerate(pts):
        a, b = pts[max(0, i - 1)], pts[min(len(pts) - 1, i + 1)]
        d = (b - a)
        s = V((d.y, -d.x, 0.0))
        s.normalize()
        sides.append(s)
    for sg in (-1.0, 1.0):
        wire(mb, [tuple(p + s * (half * sg)) for p, s in zip(pts, sides)], r, 4, CHROME3)
    for (p, d) in walk(path, hoop, first=1.0):
        p, d = V(p), V(d)
        s = V((d.y, -d.x, 0.0)).normalized()
        low = V((0.0, 0.0, -0.36))
        hoop_pts = [p + s * half, p + s * (half * 0.55) + low, p - s * (half * 0.55) + low, p - s * half]
        for a, b in zip(hoop_pts, hoop_pts[1:]):
            lace(mb, tuple(a), tuple(b), 0.055, ALU_D, trim=0.03)

def build_ramps(root):
    """Two wire ramps from the tower: one round over the top lanes and down the left side, one down the right side,
    each ending over a slingshot. Higher than a car is thrown; no colliders. Thin stays down to what stands under
    them."""
    mb = MB()
    habitrail(mb, RAMP_L)
    habitrail(mb, RAMP_R)
    def stay(foot, to, r=0.07):
        lace(mb, foot, to, r, ALU_D, trim=0.02, n=4)
    for path, side in ((RAMP_L, -1), (RAMP_R, 1)):
        end = path[-1]
        posts = SLING_POSTS[side]
        stay((posts[0][0], posts[0][1], SLING_H + 0.2), (end[0], end[1], end[2] - 0.36))
        cxy = (sum(p[0] for p in posts) / 3, sum(p[1] for p in posts) / 3)
        stay((cxy[0], cxy[1], SLING_H + 0.05), (end[0], end[1], end[2] - 0.36))
        # The ramp's mouth: a hoop the ball would drop through.
        for k in range(8):
            a0, a1 = 45.0 * k, 45.0 * (k + 1)
            lace(mb, pol(0.62, a0, end[2] - 0.5, (end[0], end[1])), pol(0.62, a1, end[2] - 0.5, (end[0], end[1])), 0.06, CHROME, trim=0.01)
    for gx in (GUIDE_X[0], GUIDE_X[-1]):                  # off the outer lane guides
        near = min(RAMP_L, key=lambda p: math.hypot(p[0] - gx, p[1] - GUIDE_Y[1]))
        stay((gx, GUIDE_Y[1] - 0.4, 1.08), (near[0], near[1], near[2] - 0.36))
    bx, by = BANK[1] - 0.3, (BANK[2] + BANK[3]) / 2       # off the target bank
    near = min(RAMP_L, key=lambda p: math.hypot(p[0] - bx, p[1] - by))
    stay((bx, by, 1.15), (near[0], near[1], near[2] - 0.36))
    near = min(RAMP_R, key=lambda p: math.hypot(p[0] - SPINNER[0][0], p[1] - SPINNER[0][1]))   # off the spinner's post
    stay((SPINNER[0][0], SPINNER[0][1], SPINNER_Z + 0.95), (near[0], near[1], near[2] - 0.36))
    return mb.build("DECO_SumoPinballRamps", parent=root)

# ================================================================ the flippers
def flipper_outline(ang, n0=10, n1=6):
    """A flipper's outline about its pivot, lying at a bearing: the round big end, its two flanks, the round tip."""
    beta = math.degrees(math.asin((FL_R0 - FL_R1) / FL_LEN))
    tip = (FL_LEN * math.cos(math.radians(ang)), FL_LEN * math.sin(math.radians(ang)))
    return arc((0.0, 0.0), FL_R0, ang + 90.0 - beta, ang + 270.0 + beta, n0) + arc(tip, FL_R1, ang - 90.0 + beta, ang + 90.0 - beta, n1)

def build_flipper(root, side):
    """A flipper at rest along the drain's edge (FLIP_: Unity makes its kinematic body, turned about its origin, the
    pivot): white with a red rubber, the pivot's boss, a bolt at its tip; the strip of light along its top (LAMP_:
    it rides the flipper, the rig colours it) and the one in the floor beside it (LAMP_ gate)."""
    tag = "L" if side < 0 else "R"
    out = flipper_outline(FL_REST)
    if side > 0:
        out = [(-x, y) for (x, y) in reversed(out)]
    mb = MB()
    slab(mb, ID, out, FL_Z0, FL_Z1, WHITE, top=IVORY, bottom=GRAPH, bands=[(0.44, RUBBER_RED), (0.86, WHITE)])
    flat(mb, inset(out, 0.3), FL_Z1 + 0.015, CREAM)
    revolve(mb, [(0.5, 0.0), (0.5, FL_Z0)], 10, [BLK3])
    revolve(mb, [(0.62, FL_Z1), (0.62, FL_Z1 + 0.16), (0.46, FL_Z1 + 0.26), (0.0, FL_Z1 + 0.26)], 10, [CHROME, ALU, CHROME])
    a = math.radians(FL_REST)
    dx, dy = -side * math.cos(a), math.sin(a)             # along the flipper, from the pivot (in its own space)
    px, py = -dy * -side, dx * -side                      # to its up-table side
    revolve(mb, [(0.2, FL_Z1), (0.2, FL_Z1 + 0.1), (0.0, FL_Z1 + 0.1)], 6, [CHROME, ALU], c=(dx * FL_LEN, dy * FL_LEN))
    lamp = MB()
    def P(u, v, z):
        return (dx * u + px * v, dy * u + py * v, z)
    lamp.face([P(1.5, -0.16, FL_Z1 + 0.05), P(FL_LEN - 0.9, -0.16, FL_Z1 + 0.05), P(FL_LEN - 0.9, 0.16, FL_Z1 + 0.05), P(1.5, 0.16, FL_Z1 + 0.05)], WHITE, hint=UP)
    gate = MB()
    gate.face([flip_point(side, 2.7, FL_REST, 1.5, 0.05), flip_point(side, FL_LEN - 0.5, FL_REST, 1.05, 0.05), flip_point(side, FL_LEN - 0.5, FL_REST, 1.4, 0.05),
               flip_point(side, 2.7, FL_REST, 1.85, 0.05)], WHITE, hint=UP)
    loc = (side * PIV_X, PIV_Y, 0.0)
    return (mb.build("FLIP_SumoPinballFlipper_" + tag, loc=loc, parent=root), lamp.build("LAMP_SumoPinballFlip_" + tag, loc=loc, parent=root),
            gate.build("LAMP_SumoPinballGate_" + tag, parent=root))

# ================================================================ starts
def spawn_list():
    """Eight starts on a ring round the dome, opposite pairs first, each facing in a little to the right of the
    middle: the first seconds are a swirl over the dome, not eight noses on one spot."""
    out = []
    t = math.radians(14.0)
    for a in (0.0, 180.0, 90.0, 270.0, 45.0, 225.0, 135.0, 315.0):
        x, y, _ = pol(SPAWN_R, a)
        ar = math.radians(a)
        inward, along = (-math.cos(ar), -math.sin(ar)), (math.sin(ar), -math.cos(ar))
        out.append((x, y, 0.3, inward[0] * math.cos(t) + along[0] * math.sin(t), inward[1] * math.cos(t) + along[1] * math.sin(t)))
    return out

SPAWNS = spawn_list()

def near_solid(x, y, m=0.0):
    """By something that stands on the field (within m of it): no print or light of the floor's goes there."""
    for (bx, by) in BUMPERS:
        if math.hypot(x - bx, y - by) < 2.7 + m:
            return True
    for gx in GUIDE_X:
        if abs(x - gx) < 0.5 + m and GUIDE_Y[0] - 0.3 - m < y < GUIDE_Y[1] + 0.3 + m:
            return True
    for (px, py) in list(POSTS) + list(SPINNER) + [TOWER]:
        if math.hypot(x - px, y - py) < 0.95 + m:
            return True
    return BANK[0] - m < x < BANK[1] + 1.1 + m and BANK[2] - m < y < BANK[3] + m

def along_edge(step, w, first=None):
    """Points every step along the open edge, w in from it: (x, y, nx, ny)."""
    out = []
    left = step / 2 if first is None else first
    for a, b in zip(OPEN, OPEN[1:]):
        seg = math.hypot(b[0] - a[0], b[1] - a[1])
        if seg < 1e-9:
            continue
        at = left
        while at <= seg:
            t = at / seg
            nx, ny = a[2] + (b[2] - a[2]) * t, a[3] + (b[3] - a[3]) * t
            l = math.hypot(nx, ny)
            nx, ny = nx / l, ny / l
            out.append((a[0] + (b[0] - a[0]) * t - nx * w, a[1] + (b[1] - a[1]) * t - ny * w, nx, ny))
            at += step
        left = at - seg
    return out

def arrow(mb, x, y, dx, dy, length, half, z, col):
    """An arrow lying on the floor at (x, y), pointing along (dx, dy)."""
    sx, sy = -dy, dx
    tip, neck, tail = length * 0.5, -length * 0.08, -length * 0.5
    mb.face([(x + dx * tip, y + dy * tip, z), (x + dx * neck + sx * half, y + dy * neck + sy * half, z), (x + dx * neck - sx * half, y + dy * neck - sy * half, z)], col, hint=UP)
    q = half * 0.42
    mb.face([(x + dx * neck + sx * q, y + dy * neck + sy * q, z), (x + dx * tail + sx * q, y + dy * tail + sy * q, z),
             (x + dx * tail - sx * q, y + dy * tail - sy * q, z), (x + dx * neck - sx * q, y + dy * neck - sy * q, z)], col, hint=UP)

# ================================================================ the field's print and its lights
ZA, ZB, ZG, ZD = 0.02, 0.035, 0.05, 0.065                 # paint, what is printed over it, lights, marks on the lights
ROAD_IN, ROAD_OUT, ROAD_MID = 13.0, 18.0, 15.5            # the orbit road: how far from the table's middle line / the arch's middle
ROAD_Y0 = -3.0                                            # where its two straights begin
BURST = (6.7, 10.9)                                       # the starburst round the dome

def build_art(root):
    """The playfield's print, a rung of the ladder to each layer (paint +0.02, print over it +0.035, lights +0.05,
    marks on the lights +0.065): the orbit road with its lines and start grids, the starburst round the dome, the
    funnel's chevrons, the outlane's warning stripes, the drain edge's blocks, stars - and the lights the rig
    works (LIT_: the orbit's running arrows in three groups, the starts, the bonus ladder, the top lanes)."""
    a, b, d, glow = MB(), MB(), MB(), MB()
    arch_c = (0.0, YA)
    angs = lin(0.0, 180.0, ARCH_N)
    # The orbit road: up the right side, over the arch, down the left side.
    flat_ring(a, ROAD_IN, ROAD_OUT, angs, ASPH, ZA, c=arch_c)
    flat_ring(b, ROAD_IN, ROAD_IN + 0.2, angs, lambda i: RED if i % 2 else CREAM, ZB, c=arch_c)       # the inner line a kerb
    flat_ring(b, ROAD_OUT - 0.2, ROAD_OUT, angs, CREAM, ZB, c=arch_c)
    for sx in (-1.0, 1.0):
        rect(a, sx * ROAD_IN, sx * ROAD_OUT, ROAD_Y0, YA, ZA, ASPH)
        rect(b, sx * (ROAD_OUT - 0.2), sx * ROAD_OUT, ROAD_Y0, YA, ZB, CREAM)
        for k in range(10):
            y0 = ROAD_Y0 + (YA - ROAD_Y0) * k / 10
            rect(b, sx * ROAD_IN, sx * (ROAD_IN + 0.2), y0, y0 + (YA - ROAD_Y0) / 10, ZB, CREAM if k % 2 else RED)
        cell = (ROAD_OUT - ROAD_IN - 0.4) / 7
        for i in range(7):                                # the start grid where each straight begins
            for j in range(2):
                if (i + j) % 2 == 0:
                    x0 = ROAD_IN + 0.2 + cell * i
                    rect(b, sx * x0, sx * (x0 + cell), ROAD_Y0 + 0.62 * j, ROAD_Y0 + 0.62 * (j + 1), ZB, WHITE)
    # Its running lights: arrows along its middle, the way a ball goes round (up the right side, over, down the left).
    flow = [(ROAD_MID, y, 0.0, 1.0) for y in (-0.6, 1.8, 4.2, 6.6, 9.0)]
    for j in range(20):
        t = math.radians(4.5 + 9.0 * j)
        flow.append((ROAD_MID * math.cos(t), YA + ROAD_MID * math.sin(t), -math.sin(t), math.cos(t)))
    flow += [(-ROAD_MID, y, 0.0, -1.0) for y in (9.0, 6.6, 4.2, 1.8, -0.6)]
    orbit = [MB(), MB(), MB()]
    for n, (x, y, dx, dy) in enumerate(flow):
        if near_solid(x, y, 0.8) or (abs(x) < 8.8 and y > 23.0):
            continue
        arrow(orbit[n % 3], x, y, dx, dy, 1.4, 0.56, ZG, YEL2)

    # The starburst round the dome, the dome's bezel, the ring round the burst, the word at the dome's foot.
    for k in range(24):
        a0, a1 = 15.0 * k, 15.0 * (k + 1)
        a.face([pol(BURST[0], a0, ZA), pol(BURST[1], a0, ZA), pol(BURST[1], a1, ZA), pol(BURST[0], a1, ZA)], (RED, ORANGE, YEL)[k % 3], hint=UP)
    full = lin(0.0, 360.0, 48)
    flat_ring(b, DOME_R + 0.02, DOME_R + 0.34, full, ALU, ZB)
    flat_ring(b, BURST[1], BURST[1] + 0.2, full, CREAM, ZB)
    floor_text(b, "JACKPOT", 0.0, -8.7, 0.22, WHITE, ZB)

    # The starts: a lit lens each (LIT_), its bezel, a star on it.
    starts = MB()
    for i, s in enumerate(SPAWNS):
        disc(starts, 1.5, 14, (SKY, WARM2)[i % 2], ZG, c=(s[0], s[1]))
        flat_ring(d, 1.5, 1.76, lin(0.0, 360.0, 14), ALU_D, ZD, c=(s[0], s[1]))
        floor_text(d, str(i + 1), s[0], s[1], 0.22, NAVY, ZD)

    # The funnel: chevrons pointing at the drain, the bonus ladder down its middle (LIT_, two groups).
    for (y, hw) in ((-15.0, 8.6), (-17.0, 7.4), (-19.0, 6.1), (-21.0, 4.7)):
        for sg in (-1.0, 1.0):
            a.face([(0.0, y, ZA), (0.0, y + 0.75, ZA), (sg * hw, y + 0.75 + hw * 0.42, ZA), (sg * hw, y + hw * 0.42, ZA)], FIELD_L, hint=UP)
    bonus = [MB(), MB()]
    for n, y in enumerate((-15.9, -17.8, -19.7)):
        disc(bonus[n % 2], 0.74, 10, (YEL2, ORANGE2, RED2)[n], ZG, c=(0.0, y))
        floor_text(d, "%dX" % (n + 1), 0.0, y, 0.1, NAVY, ZD)
        flat_ring(b, 0.74, 0.92, lin(0.0, 360.0, 10), ALU_D, ZB, c=(0.0, y))
    for n, (x, y) in enumerate(((-3.3, -16.6), (3.3, -16.6), (-2.6, -19.4), (2.6, -19.4))):
        disc(bonus[(n + 1) % 2], 0.56, 8, (CYAN, CYAN, GREEN, GREEN)[n], ZG, c=(x, y))
        flat_ring(b, 0.56, 0.72, lin(0.0, 360.0, 8), ALU_D, ZB, c=(x, y))

    # The outlanes: warning stripes down their length (the left one runs to the front corner, the right one ends
    # at the shooter lane).
    x0, x1 = -W + LIP_W + 0.2, OUTLANE_X - 0.45
    for sx, y in ((1.0, Y0 + 1.6), (-1.0, APRON_TOP + 0.7)):
        while y < OUTLANE_TOP - 2.9:
            a.face([(sx * x0, y, ZA), (sx * x1, y + 1.5, ZA), (sx * x1, y + 2.7, ZA), (sx * x0, y + 1.2, ZA)], RED, hint=UP)
            y += 2.4
    # The drain's edge: yellow and black blocks beside each flipper's lip and along the mouth between their tips.
    for side in (-1, 1):
        for k in range(int((FL_LEN - 2.2) / 0.7)):
            u0 = 2.0 + 0.7 * k
            a.face([flip_point(side, u0, FL_REST, 0.62, ZA), flip_point(side, u0 + 0.7, FL_REST, 0.62, ZA), flip_point(side, u0 + 0.7, FL_REST, 1.0, ZA),
                    flip_point(side, u0, FL_REST, 1.0, ZA)], YEL if k % 2 == 0 else BLK, hint=UP)
    blocks = int((2 * TIP_X - 1.2) / 0.7)
    for k in range(blocks):
        xx = -0.35 * blocks + 0.7 * k
        rect(a, xx, xx + 0.7, TIP_Y + 0.62, TIP_Y + 1.0, ZA, YEL if k % 2 == 0 else BLK)

    # The bumpers' stars (the three of the nest), small stars about the field.
    for c in BUMPERS[:3]:
        star(b, c, 3.5, 2.85, ZB, YEL, points=12, a0=15.0)
    rnd = random.Random(42)
    placed = []
    tries = 0
    while len(placed) < 30 and tries < 6000:
        tries += 1
        x, y = rnd.uniform(-12.1, 12.1), rnd.uniform(-3.4, 23.0)
        if math.hypot(x, y) < BURST[1] + 1.1 or (y > YA and math.hypot(x, y - YA) > 12.1):
            continue
        if near_solid(x, y, 1.7) or any(math.hypot(x - s[0], y - s[1]) < 2.9 for s in SPAWNS) or any(math.hypot(x - p[0], y - p[1]) < 2.2 for p in placed):
            continue
        placed.append((x, y))
        star(b, (x, y), 0.6, 0.25, ZB, (WHITE, YEL2, CYAN)[len(placed) % 3], a0=rnd.uniform(0.0, 72.0))

    # The top lanes: a start grid across their mouths, a lit lens with its letter in each (LIT_).
    cell = 0.6
    for i in range(28):
        for j in range(2):
            if (i + j) % 2 == 0:
                rect(d, -8.4 + cell * i, -8.4 + cell * (i + 1), 23.45 + cell * j, 23.45 + cell * (j + 1), ZD, WHITE)
    lanes = []
    for n, (x, col, ch) in enumerate(((-4.2, RED2, "D"), (0.0, YEL2, "E"), (4.2, SKY, "V"))):
        lane = MB()
        flat(lane, rrect(x - 0.85, x + 0.85, 25.6, 28.0, 0.3), ZG, col)
        floor_text(d, ch, x, 26.8, 0.2, NAVY, ZD)
        lanes.append(lane.build("LIT_SumoPinballLane_%d" % (n + 1), parent=root))

    # A fine line round the field inside the lip, the lamps along the edge (lit by themselves): warm, red by the outlane.
    line = along_edge(1.4, 1.25, first=0.0)
    for p, q in zip(line, line[1:]):
        if math.hypot(q[0] - p[0], q[1] - p[1]) > 2.0:
            continue
        b.face([(p[0], p[1], ZB), (q[0], q[1], ZB), (q[0] - q[2] * 0.12, q[1] - q[3] * 0.12, ZB), (p[0] - p[2] * 0.12, p[1] - p[3] * 0.12, ZB)], CREAM, hint=UP)
    for (x, y, nx, ny) in along_edge(2.5, 0.95):
        if near_solid(x, y, 0.2):
            continue
        disc(glow, 0.21, 6, RED_HOT if (abs(x) > -OUTLANE_X - 1.0 and y < OUTLANE_TOP + 0.75) else WARM, ZG, c=(x, y))
    # The shooter lane: arrows up it (lit by themselves), a scale along its inner rail.
    lx = BALL[0]
    for y in (-21.5, -19.9):
        arrow(glow, lx, y, 0.0, 1.0, 1.5, 0.6, ZG, ORANGE2)
    for k in range(3):
        yy = -21.8 + 1.3 * k
        rect(b, RAIL_IN + RAIL_T + 0.08, RAIL_IN + RAIL_T + (0.62 if k % 3 == 0 else 0.4), yy - 0.05, yy + 0.05, ZB, CREAM)
    made = [a.build("DECO_SumoPinballArt_paint", parent=root), b.build("DECO_SumoPinballArt_print", parent=root),
            d.build("DECO_SumoPinballArt_marks", parent=root), glow.build("DECO_SumoPinballGlow_field", parent=root),
            starts.build("LIT_SumoPinballStarts", parent=root)]
    made += [g.build("LIT_SumoPinballOrbit_" + t, parent=root) for g, t in zip(orbit, "abc")]
    made += [g.build("LIT_SumoPinballBonus_" + t, parent=root) for g, t in zip(bonus, "ab")]
    return made + lanes

def build_lamps(root):
    """Two more of the rig's lamps in the floor: SHOOT AGAIN between the flippers, the outlane's at its end."""
    again, special, marks = MB(), MB(), MB()
    floor_text(marks, "OZEL", -18.37, Y0 + 3.3, 0.085, NAVY, ZD)
    star(marks, (0.0, -21.45), 0.58, 0.24, ZD, NAVY)
    marks.build("DECO_SumoPinballArt_lampmarks", parent=root)
    disc(again, 0.9, 12, WHITE, ZG, c=(0.0, -21.45))
    flat(special, rrect(-19.55, -17.2, Y0 + 2.4, Y0 + 4.2, 0.4), ZG, WHITE)
    return again.build("LAMP_SumoPinballShootAgain", parent=root), special.build("LAMP_SumoPinballSpecial", parent=root)

# ================================================================ the cabinet under the field (no colliders)
def outline_loop():
    """All round the table's edge, anticlockwise from the front's left end, with whether each stretch is the arch."""
    pts = [(-W + CORNER, Y0, False), (W, Y0, False), (W, YA, True)]
    pts += [(p[0], p[1], True) for p in arch_points(1, ARCH_N - 1)]
    pts += [(-W, YA, False)]
    pts += [(p[0], p[1], False) for p in arc((-W + CORNER, Y0 + CORNER), CORNER, 180.0, 270.0, 6)[:-1]]
    return pts

def build_cabinet(root):
    """The cabinet: its frame straight down from every edge of the field (a chrome rail along the top of it), the
    body 9 m deep with the back shelf 4.2 m under the field behind and beside the arch, its side art, the flipper
    buttons, the coin door and the start button on its front, four legs down to the carpet."""
    mb, glow = MB(), MB()
    loop = outline_loop()
    n = len(loop)
    for i in range(n):
        p, q = loop[i], loop[(i + 1) % n]
        out = (q[1] - p[1], -(q[0] - p[0]), 0.0)
        levels = [(0.0, CHROME), (-0.14, ALU), (-0.5, BLK2), (SHELF_Z, BLK2)]
        if not p[2]:
            levels.append((BODY_Z, None))
        for k in range(len(levels) - 1):
            mb.face([(p[0], p[1], levels[k][0]), (q[0], q[1], levels[k][0]), (q[0], q[1], levels[k + 1][0]), (p[0], p[1], levels[k + 1][0])], levels[k][1], hint=out)
    # The shelf behind and beside the arch, the body's sides there, its back and its underside.
    ap = arch_points()
    for p, q in zip(ap, ap[1:]):
        mb.face([(p[0], p[1], SHELF_Z), (q[0], q[1], SHELF_Z), (q[0], BODY_Y1, SHELF_Z), (p[0], BODY_Y1, SHELF_Z)], BLK3, hint=UP)
    for sx in (-1.0, 1.0):
        quad(mb, ID, [(sx * W, YA, BODY_Z), (sx * W, BODY_Y1, BODY_Z), (sx * W, BODY_Y1, SHELF_Z), (sx * W, YA, SHELF_Z)], BLK2, (sx, 0, 0))
    quad(mb, ID, [(-W, BODY_Y1, BODY_Z), (W, BODY_Y1, BODY_Z), (W, BODY_Y1, SHELF_Z), (-W, BODY_Y1, SHELF_Z)], BLK2, (0, 1, 0))
    quad(mb, ID, [(-W, Y0, BODY_Z), (W, Y0, BODY_Z), (W, BODY_Y1, BODY_Z), (-W, BODY_Y1, BODY_Z)], BLK, (0, 0, -1))

    # Side art, 3 cm proud: two swooshes, stars and the name, read from outside on either side.
    for sx, yaw in ((1.0, 90.0), (-1.0, -90.0)):
        S = Wall(sx * W, 14.5, 0.0, yaw)                  # u along the side, forward of the cabinet's middle to one hand
        f = sx                                            # u * f grows toward the table's back
        def band(u0, u1, v0, v1, rise, col):
            quad(mb, S, [(f * u0, v0, 0.03), (f * u1, v0 + rise, 0.03), (f * u1, v1 + rise, 0.03), (f * u0, v1, 0.03)], col, (0, 0, 1))
        band(-44.0, 44.0, -8.4, -7.5, 0.0, RED)
        band(-44.0, 44.0, -7.3, -6.9, 0.0, YEL)
        wall_text(mb, S, "DEV LANGIRT", -24.5 * f, -0.95, 0.36, CREAM, 0.03)
        for k in range(6):
            u = (-34.5 + 15.0 * k) * f
            star(mb, (u, -5.6), 0.62, 0.26, 0.03, YEL2, F=S, hint=S.d(0, 0, 1))
        # The flipper button, under where a falling car is still seen: a red dome in a chrome bezel.
        c = S(f * (Y0 + 5.0 - 14.5), -5.0, 0.0)
        lathe(mb, c, S.d(0, 0, 1), [(1.25, 0.0), (1.25, 0.14), (0.95, 0.2), (0.95, 0.24)], 12, [ALU_DD, CHROME, ALU])
        lathe(mb, c, S.d(0, 0, 1), [(0.9, 0.2), (0.9, 0.5), (0.6, 0.72), (0.0, 0.8)], 12, [RED_D, RED, RED2])

    # The front: the name plate under the lockdown bar, the coin door, the start button.
    F = Wall(0.0, Y0, 0.0, 0.0)
    def plate(u0, u1, v0, v1, col, w, target=None):
        quad(target or mb, F, [(u0, v0, w), (u1, v0, w), (u1, v1, w), (u0, v1, w)], col, (0, 0, 1))
    plate(-7.2, 7.2, -2.7, -0.9, GRAPH, 0.03)
    wall_text(mb, F, "DEV LANGIRT", 0.0, -1.2, 0.17, CHROME, 0.06)
    fbox(mb, ID, -7.6, 7.6, Y0 - 0.28, Y0, -8.4, -3.7, GRAPH2, skip=("+y",))
    plate(-7.0, 7.0, -7.9, -4.2, BLK3, 0.31)
    for cu in (-3.4, 3.4):                                # the coin slots (lit), their plates, the return flaps
        plate(cu - 1.5, cu + 1.5, -6.3, -4.6, ALU_D, 0.34)
        plate(cu - 0.22, cu + 0.22, -5.9, -5.0, AMBER, 0.37, glow)
        plate(cu - 1.3, cu + 1.3, -7.7, -6.7, BLK, 0.34)
        plate(cu - 1.1, cu + 1.1, -7.55, -6.85, GRAPH, 0.37)
    lathe(mb, F(0.0, -6.0, 0.31), F.d(0, 0, 1), [(0.42, 0.0), (0.42, 0.1), (0.0, 0.1)], 8, [CHROME, ALU])
    c = F(-13.6, -5.4, 0.0)
    lathe(mb, c, F.d(0, 0, 1), [(1.3, 0.0), (1.3, 0.12), (1.0, 0.18), (1.0, 0.22)], 12, [ALU_DD, CHROME, ALU])
    lathe(glow, c, F.d(0, 0, 1), [(0.95, 0.18), (0.95, 0.36), (0.7, 0.5), (0.0, 0.55)], 12, [GREEN, GREEN2, GREEN])
    # The legs: chrome, bolted to the corners, a leveller under each.
    for lx, ly in ((-W + 1.7, Y0 + 1.7), (W - 1.7, Y0 + 1.7), (-W + 1.7, BODY_Y1 - 1.7), (W - 1.7, BODY_Y1 - 1.7)):
        L_ = Fr(lx, ly)
        fbox(mb, L_, -1.25, 1.25, -1.25, 1.25, FLOOR_Z + 1.4, BODY_Z, ALU_D, skip=("top", "bottom"), sides={"-y": ALU, "+x": ALU2, "-x": ALU2})
        revolve(mb, [(0.5, FLOOR_Z + 0.5), (0.5, FLOOR_Z + 1.4)], 8, [STEEL_D], c=(lx, ly))
        revolve(mb, [(1.9, FLOOR_Z), (1.9, FLOOR_Z + 0.35), (1.2, FLOOR_Z + 0.5), (0.0, FLOOR_Z + 0.5)], 10, [RUBBER, BLK3, GRAPH], c=(lx, ly))
        sy = -1.0 if ly < 0 else 1.0
        for bz in (BODY_Z - 1.6, BODY_Z - 4.0):
            lathe(mb, (lx, ly + sy * 1.25, bz), (0, sy, 0), [(0.5, 0.0), (0.5, 0.25), (0.0, 0.25)], 6, [CHROME, ALU])
    return mb.build("DECO_SumoPinballCabinet", parent=root), glow.build("DECO_SumoPinballGlow_cabinet", parent=root)

def build_shelf(root):
    """What lies on the back shelf, all of it under where a falling car is still seen: arcade tokens, a strip of
    tickets, bolts."""
    mb = MB()
    rnd = random.Random(7)
    def token(x, y, z):
        revolve(mb, [(1.5, z), (1.5, z + 0.2), (1.32, z + 0.22), (1.32, z + 0.2)], 14, [GOLD_D, GOLD, GOLD_D], c=(x, y))
        disc(mb, 1.32, 14, GOLD, z + 0.2, c=(x, y))
        star(mb, (x, y), 0.8, 0.34, z + 0.215, GOLD_D, a0=rnd.uniform(0.0, 72.0))
    for (x, y) in ((-13.5, 41.0), (-9.0, 36.5), (6.0, 38.0), (12.5, 45.5), (15.5, 35.0), (-3.5, 47.5)):
        token(x, y, SHELF_Z)
    for k in range(3):
        token(-15.8 + 0.25 * k, 48.6 - 0.2 * k, SHELF_Z + 0.22 * k)
    T = Fr(9.5, 49.0, SHELF_Z, 24.0)                      # the tickets
    for k in range(6):
        fbox(mb, T, -4.5 + 1.52 * k, -3.0 + 1.52 * k, -0.5, 0.5, 0.0, 0.06, YEL if k % 2 == 0 else ORANGE, skip=("bottom",))
        quad(mb, T, [(-4.2 + 1.52 * k, -0.2, 0.075), (-3.3 + 1.52 * k, -0.2, 0.075), (-3.3 + 1.52 * k, 0.2, 0.075), (-4.2 + 1.52 * k, 0.2, 0.075)], RED_D, (0, 0, 1))
    for (x, y) in ((-19.0, 34.5), (19.0, 34.5), (-19.0, 51.5), (19.0, 51.5)):
        revolve(mb, [(0.6, SHELF_Z), (0.6, SHELF_Z + 0.22), (0.0, SHELF_Z + 0.22)], 6, [ALU_D, ALU], c=(x, y))
    return mb.build("DECO_SumoPinballShelf", parent=root)

# ================================================================ the backbox
HEAD_X, HEAD_Z0, HEAD_Z1 = 24.0, 2.5, 38.5
GLASS_X, GLASS_Z0, GLASS_Z1 = 21.6, 4.6, 36.4
NECK_Y = HEAD_Y + 0.6

CAR_BODY = ["0000011111100000", "0000111111110000", "0111111111111100", "1111111111111110", "1111111111111110"]
CAR_GLASS = ["0000000000000000", "0000011011100000"]

def build_head(root):
    """The backbox, 22.5 m behind the arch: the speaker panel with the display under it, the backglass in its frame
    (LIT_: lit from behind, the rig makes it throb), the name over it (LIT_ marquee), the frame's chase bulbs in
    three groups (BULB_), the display's pages (DMD_: one shown at a time, each a finger further out), the beacon
    turning on top (SPIN_)."""
    mb, glass, title, glow = MB(), MB(), MB(), MB()
    F = Wall(0.0, HEAD_Y, 0.0, 0.0)
    N = Wall(0.0, NECK_Y, 0.0, 0.0)
    fbox(mb, ID, -21.0, 21.0, NECK_Y, BODY_Y1, SHELF_Z, HEAD_Z0, BLK2, skip=("bottom", "top"))
    fbox(mb, ID, -HEAD_X, HEAD_X, HEAD_Y, BODY_Y1 + 0.4, HEAD_Z0, HEAD_Z1, WOOD1, top=BLK2, bottom=BLK, sides={"-y": BLK3})
    for sx in (-1.0, 1.0):                                # a stripe down each side of the box
        S = Wall(sx * HEAD_X, (HEAD_Y + BODY_Y1 + 0.4) / 2, 0.0, 90.0 * sx)
        quad(mb, S, [(-1.2, HEAD_Z0 + 2.0, 0.03), (1.2, HEAD_Z0 + 2.0, 0.03), (1.2, HEAD_Z1 - 2.0, 0.03), (-1.2, HEAD_Z1 - 2.0, 0.03)], RED, (0, 0, 1))
        quad(mb, S, [(-0.5, HEAD_Z0 + 2.4, 0.06), (0.5, HEAD_Z0 + 2.4, 0.06), (0.5, HEAD_Z1 - 2.4, 0.06), (-0.5, HEAD_Z1 - 2.4, 0.06)], YEL, (0, 0, 1))
    def on(mb_, u0, u1, v0, v1, col, w, G=F):
        quad(mb_, G, [(u0, v0, w), (u1, v0, w), (u1, v1, w), (u0, v1, w)], col, (0, 0, 1))
    def round_(mb_, cu, cv, r, n, col, w, G=F, a0=0.0, sweep=360.0):
        pts = [G(cu + r * math.cos(math.radians(a0 + sweep * i / n)), cv + r * math.sin(math.radians(a0 + sweep * i / n)), w) for i in range(n + (0 if sweep >= 360.0 else 1))]
        if sweep < 360.0:
            pts.append(G(cu, cv, w))
        mb_.face(pts, col, hint=G.d(0, 0, 1))

    # The glass: night bands, rays from behind the sun, the sun, a steel ball, a car, a flipper, stars.
    gx, z0, z1 = GLASS_X, GLASS_Z0, GLASS_Z1
    on(glass, -gx, gx, z0, 14.0, NAVY, 0.04)
    on(glass, -gx, gx, 14.0, 25.0, INDIGO, 0.04)
    on(glass, -gx, gx, 25.0, z1, PURPLE, 0.04)
    for (u0, u1, v0, v1) in ((-gx - 0.5, gx + 0.5, z1, z1 + 0.5), (-gx - 0.5, gx + 0.5, z0 - 0.5, z0), (-gx - 0.5, -gx, z0, z1), (gx, gx + 0.5, z0, z1)):
        on(mb, u0, u1, v0, v1, ALU_DD, 0.07)
    sky, dots = random.Random(21), []
    while len(dots) < 34:
        su, sv, sz = sky.uniform(-gx + 0.6, gx - 0.9), sky.uniform(14.5, z1 - 0.9), sky.choice((0.22, 0.3, 0.42))
        if any(abs(su - q[0]) < 0.7 and abs(sv - q[1]) < 0.7 for q in dots):
            continue
        dots.append((su, sv))
        on(glass, su, su + sz, sv, sv + sz, (WHITE, WARM, CYAN)[len(dots) % 3], 0.055)
    for sg in (-1.0, 1.0):
        for i in range(15):
            for j in range(2):
                if (i + j) % 2 == 0:
                    on(glass, sg * (9.4 + 0.8 * i), sg * (10.2 + 0.8 * i), z0 + 0.8 * j, z0 + 0.8 * (j + 1), WHITE, 0.085)
    sun = (0.0, z0 + 1.5)
    for k in range(0, 14, 2):
        a0, a1 = math.radians(12.0 + 11.2 * k), math.radians(12.0 + 11.2 * (k + 1))
        poly = [sun, (sun[0] + 70.0 * math.cos(a0), sun[1] + 70.0 * math.sin(a0)), (sun[0] + 70.0 * math.cos(a1), sun[1] + 70.0 * math.sin(a1))]
        for axis, val, keep in ((0, -gx, True), (0, gx, False), (1, z0, True), (1, z1, False)):
            poly = clip_poly(poly, axis, val, keep)
        if len(poly) >= 3:
            glass.face([F(p[0], p[1], 0.07) for p in poly], BLUE, hint=F.d(0, 0, 1))
    round_(glass, sun[0], z0, 8.6, 12, ORANGE, 0.10, a0=0.0, sweep=180.0)
    round_(glass, sun[0], z0, 5.4, 10, YEL2, 0.13, a0=0.0, sweep=180.0)
    bu, bv = -12.4, 12.6                                  # the ball
    round_(glass, bu, bv, 5.0, 20, ALU_D, 0.10)
    round_(glass, bu - 0.5, bv + 0.6, 4.1, 18, ALU, 0.13)
    round_(glass, bu - 1.2, bv + 1.5, 2.6, 14, CHROME, 0.16)
    round_(glass, bu - 2.0, bv + 2.4, 0.9, 8, WHITE, 0.19)
    px = 0.95                                             # the car, leaping off the flipper
    cu, cv = 4.8, 17.6
    dot_rows(glass, CAR_BODY, F(cu, cv, 0.10), F.d(1, 0, 0), F.d(0, -1, 0), px, CYAN, F.d(0, 0, 1))
    dot_rows(glass, CAR_GLASS, F(cu, cv, 0.13), F.d(1, 0, 0), F.d(0, -1, 0), px, WHITE, F.d(0, 0, 1))
    for wu in (3.5, 11.5):
        round_(glass, cu + wu * px, cv - 5.0 * px, 1.25, 10, BLK, 0.13)
        round_(glass, cu + wu * px, cv - 5.0 * px, 0.55, 8, ALU, 0.16)
    for k, vv in enumerate((cv - 1.6, cv - 3.0, cv - 4.3)):
        on(glass, cu - 5.2 + 0.8 * k, cu - 0.9, vv, vv + 0.35, WHITE, 0.10)
    fo = flipper_outline(160.0)                           # the flipper, bottom right
    glass.face([F(19.0 + p[0] * 1.1, 6.4 + p[1] * 1.1, 0.10) for p in fo], WHITE, hint=F.d(0, 0, 1))
    glass.face([F(19.0 + p[0] * 1.1, 6.4 + p[1] * 1.1, 0.13) for p in inset(fo, 0.34)], RED, hint=F.d(0, 0, 1))
    rnd = random.Random(3)
    for (su, sv, r) in ((-18.5, 30.5, 0.9), (-15.0, 22.0, 0.6), (-6.0, 15.8, 0.5), (18.6, 31.0, 0.8), (16.0, 22.5, 0.6), (20.3, 16.8, 0.5), (-1.6, 17.2, 0.45),
                        (-19.4, 19.5, 0.5), (12.0, 10.8, 0.45)):
        star(glass, (su, sv), r, r * 0.42, 0.10, (WHITE, YEL2)[int(r * 10) % 2], F=F, hint=F.d(0, 0, 1), a0=rnd.uniform(0.0, 72.0))

    # The name: its letters and their shadows.
    for word, px, top, col in (("DEV", 1.2, 35.3, YEL2), ("LANGIRT", 0.92, 25.5, WHITE)):
        dot_text(title, word, F(-text_width(word, px) / 2 + 0.32, top - 0.32, 0.16), F.d(1, 0, 0), F.d(0, -1, 0), px, RED, F.d(0, 0, 1))
        dot_text(title, word, F(-text_width(word, px) / 2, top, 0.22), F.d(1, 0, 0), F.d(0, -1, 0), px, col, F.d(0, 0, 1))

    # The frame's bulbs, clockwise round the glass as it is looked at.
    bulbs = [MB(), MB(), MB()]
    fx, f0, f1 = gx + 1.15, z0 - 1.15, z1 + 1.15
    spots = [(-fx + 2 * fx * i / 21, f1) for i in range(21)] + [(fx, f1 - (f1 - f0) * i / 16) for i in range(16)]
    spots += [(fx - 2 * fx * i / 21, f0) for i in range(21)] + [(-fx, f0 + (f1 - f0) * i / 16) for i in range(16)]
    for i, (su, sv) in enumerate(spots):
        round_(bulbs[i % 3], su, sv, 0.42, 8, WARM2, 0.12, a0=22.5)
        round_(mb, su, sv, 0.6, 8, GRAPH, 0.05, a0=22.5)

    # The speaker panel: two speakers, the display's window and its three pages.
    for su in (-15.2, 15.2):
        round_(mb, su, -0.9, 2.7, 16, ALU_DD, 0.03, N)
        round_(mb, su, -0.9, 2.4, 16, GRAPH, 0.06, N)
        round_(mb, su, -0.9, 1.5, 12, BLK, 0.09, N)
        round_(mb, su, -0.9, 0.55, 8, GRAPH2, 0.12, N)
    on(mb, -11.6, 11.6, -3.7, 1.9, ALU_DD, 0.03, N)
    on(mb, -11.0, 11.0, -3.2, 1.4, PITCH, 0.06, N)
    pages = []
    for n, (word, px) in enumerate((("DEV LANGIRT", 0.3), ("JACKPOT", 0.48), ("TOPU KACIRMA", 0.28))):
        page = MB()
        wall_text(page, N, word, 0.0, -0.9 + 3.5 * px, px, AMBER, 0.09 + 0.02 * n)
        pages.append(page.build("DMD_SumoPinball_%d" % (n + 1), parent=root))

    # The topper: a plinth, the beacon's cage, the beacon (a drum with two lenses, turning), a lit star either side.
    ty = HEAD_Y + 2.9
    fbox(mb, ID, -7.0, 7.0, ty - 1.9, ty + 1.9, HEAD_Z1, HEAD_Z1 + 0.8, BLK3, top=GRAPH, skip=("bottom",))
    for k in range(4):
        x, y, _ = pol(2.1, 45.0 + 90.0 * k, 0.0, (0.0, ty))
        tube(mb, (x, y, HEAD_Z1 + 0.8), (x, y, HEAD_Z1 + 4.2), 0.09, 0.09, 4, [ALU])
    revolve(mb, [(2.0, HEAD_Z1 + 4.2), (2.3, HEAD_Z1 + 4.2), (2.3, HEAD_Z1 + 4.45), (0.0, HEAD_Z1 + 4.8)], 12, [ALU_DD, ALU, CHROME], c=(0.0, ty))
    beacon = MB()
    def lens(k, i):
        return WARM2 if k == 0 and i % 6 in (0, 1) else (RED_D if k == 0 else RED)
    revolve(beacon, [(1.5, 0.0), (1.5, 3.0), (0.0, 3.0)], 12, lens)
    for sx in (-1.0, 1.0):
        star(glow, (sx * 12.0, HEAD_Z1 + 2.4), 2.3, 0.95, 0.0, YEL2, F=Wall(0.0, ty - 1.9, 0.0, 0.0), hint=F.d(0, 0, 1))
        tube(mb, (sx * 12.0, ty - 1.86, HEAD_Z1), (sx * 12.0, ty - 1.86, HEAD_Z1 + 1.2), 0.14, 0.14, 4, [ALU_D])
    return ([mb.build("DECO_SumoPinballHead", parent=root), glass.build("LIT_SumoPinballGlass", parent=root), title.build("LIT_SumoPinballMarquee", parent=root),
             glow.build("DECO_SumoPinballGlow_head", parent=root), beacon.build("SPIN_SumoPinballBeacon", loc=(0.0, ty, HEAD_Z1 + 0.9), parent=root)]
            + [g.build("BULB_SumoPinball_" + t, parent=root) for g, t in zip(bulbs, "abc")] + pages)

# ================================================================ the arcade round it (no colliders anywhere)
# Everything here is to the table's own scale: its field is waist high to the players, 66 m of them; the other
# machines are drawn at their own sizes and brought to that scale.
class Scaled:
    """A frame with everything said in it made k times bigger about its origin."""
    def __init__(self, F, k):
        self.F, self.k = F, k

    def __call__(self, a, b, c=0.0):
        return self.F(a * self.k, b * self.k, c * self.k)

    def d(self, a, b, c=0.0):
        return self.F.d(a, b, c)

PLAYER_H = 66.0
UPRIGHT = [(0.0, 0.0), (0.0, 46.0), (8.0, 49.0), (8.0, 54.0), (-3.0, 58.0), (-12.0, 98.0), (2.0, 103.0), (2.0, 119.0), (-8.0, 123.0), (-58.0, 114.0), (-58.0, 0.0)]
UPRIGHT_HW, UPRIGHT_K = 23.0, 0.62
UPRIGHTS = ((-69.0, GREEN, "invaders"), (-23.0, YEL2, "maze"), (23.0, MAGENTA, "racer"), (69.0, CYAN, "blocks"))
UPRIGHT_Y = -98.0                                        # their fronts
NEIGHBOURS = ((-78.0, GREEN_D, ORANGE, VIOLET), (78.0, PURPLE, CYAN, RED))
CLAW, CLAW_K = (112.0, 26.0), 0.56
HOOPS, HOOPS_K = (-116.0, 46.0), 0.56
GUMBALL, GUMBALL_K = (-104.0, -46.0), 0.5

def screen_art(spot, game):
    """A game's picture on an upright's screen, in a few blocks: spot(u0, u1, t0, t1, colour), t up the screen."""
    if game == "invaders":
        for r in range(3):
            for c in range(6):
                spot(-13.4 + 4.6 * c, -10.6 + 4.6 * c, 0.66 - 0.12 * r, 0.715 - 0.12 * r, (GREEN, CYAN, MAGENTA)[r])
        for sx in (-10.0, 0.0, 10.0):
            spot(sx - 2.0, sx + 2.0, 0.22, 0.26, GREEN_D)
        spot(-2.0, 2.0, 0.12, 0.16, WHITE)
        spot(-0.4, 0.4, 0.16, 0.2, WHITE)
        spot(-6.2, -5.8, 0.3, 0.38, YEL2)
        spot(8.5, 8.9, 0.44, 0.52, YEL2)
    elif game == "maze":
        for (u0, u1, t0, t1) in ((-15.0, 15.0, 0.86, 0.88), (-15.0, 15.0, 0.1, 0.12), (-15.0, -14.4, 0.12, 0.86), (14.4, 15.0, 0.12, 0.86), (-9.0, -3.0, 0.7, 0.72),
                                 (3.0, 9.0, 0.7, 0.72), (-9.0, -8.4, 0.4, 0.7), (8.4, 9.0, 0.4, 0.7), (-4.0, 4.0, 0.5, 0.52), (-8.4, 8.4, 0.26, 0.28)):
            spot(u0, u1, t0, t1, BLUE2)
        spot(-1.2, 1.2, 0.58, 0.64, YEL2)
        spot(5.0, 7.0, 0.58, 0.64, RED2)
        spot(-7.0, -5.0, 0.32, 0.38, PINK)
        spot(10.0, 12.0, 0.32, 0.38, CYAN)
        for i in range(7):
            spot(-12.3 + 4.0 * i, -11.7 + 4.0 * i, 0.17, 0.185, WARM)
    elif game == "racer":
        spot(-16.4, 16.4, 0.64, 0.9, SKY)
        for (hw, t0, t1) in ((10.0, 0.08, 0.26), (7.0, 0.26, 0.44), (4.0, 0.44, 0.64)):
            spot(-hw, hw, t0, t1, GRAPH)
        for (t0, t1) in ((0.1, 0.2), (0.3, 0.4), (0.5, 0.58)):
            spot(-0.5, 0.5, t0, t1, WHITE, 1.0)
        spot(2.2, 6.0, 0.12, 0.2, RED2, 1.0)
        spot(3.0, 5.2, 0.2, 0.25, WHITE, 1.0)
    else:
        cols = (CYAN, YEL2, MAGENTA, GREEN, ORANGE2, VIOLET2, RED2)
        for (u0, u1, t0, t1) in ((-9.0, -8.4, 0.1, 0.9), (8.4, 9.0, 0.1, 0.9), (-9.0, 9.0, 0.08, 0.1)):
            spot(u0, u1, t0, t1, GRAPH2)
        for c, h in enumerate((3, 5, 2, 4, 1, 3)):
            for r in range(h):
                spot(-8.25 + 2.8 * c, -5.75 + 2.8 * c, 0.108 + 0.075 * r, 0.167 + 0.075 * r, cols[(c + r) % 7])
        for (c, r) in ((2, 9), (3, 9), (3, 10)):
            spot(-8.25 + 2.8 * c, -5.75 + 2.8 * c, 0.108 + 0.075 * r, 0.167 + 0.075 * r, cols[5])

def build_upright(mb, glow, screen, F, k, tint, game):
    """An upright video cabinet (F: on the floor under its front's middle, looking out of it; k: its scale): its two
    sides, the fronts between them (kick plate, control panel, screen, marquee, roof), the lit edging along its
    sides, the screen's picture, a stick and buttons, the coin door."""
    P, hw = UPRIGHT, UPRIGHT_HW
    G = Scaled(F, k)
    inner = inset(P, 1.3)
    for sg in (-1.0, 1.0):
        for (a, b, c) in earclip(P):
            mb.face([G(sg * hw, P[i][1], P[i][0]) for i in (a, b, c)], BLK3, hint=G.d(sg, 0, 0))
        for i in range(8):                                # the edging, a finger proud of the side
            glow.face([G(sg * (hw + 0.06), p[1], p[0]) for p in (P[i], P[i + 1], inner[i + 1], inner[i])], tint, hint=G.d(sg, 0, 0))
    fronts = (BLK3, BLK3, tint, GRAPH, BLK, BLK3, None, BLK3, BLK2)
    for i in range(9):
        (w0, v0), (w1, v1) = P[i], P[i + 1]
        (glow if fronts[i] is None else mb).face([G(-hw, v0, w0), G(hw, v0, w0), G(hw, v1, w1), G(-hw, v1, w1)], fronts[i] or tint, hint=G.d(0, -(w1 - w0), v1 - v0))
    # The screen on its slope: t up it, lift out of it.
    (w0, v0), (w1, v1) = P[4], P[5]
    l = math.hypot(w1 - w0, v1 - v0)
    nw, nv = (v1 - v0) / l, -(w1 - w0) / l
    def spot(u0, u1, t0, t1, col, lift=0.7):
        def S(u, t):
            return G(u, v0 + (v1 - v0) * t + nv * lift, w0 + (w1 - w0) * t + nw * lift)
        screen.face([S(u0, t0), S(u1, t0), S(u1, t1), S(u0, t1)], col, hint=G.d(0, nv, nw))
    spot(-17.0, 17.0, 0.06, 0.94, {"invaders": NAVY, "maze": PITCH, "racer": GREEN_D, "blocks": NAVY}[game], 0.3)
    screen_art(spot, game)
    for s in range(3):                                    # the marquee's stripes
        u0 = -16.0 + 12.0 * s
        mb.face([G(u0, 105.0, 2.3), G(u0 + 5.0, 105.0, 2.3), G(u0 + 8.0, 117.0, 2.3), G(u0 + 3.0, 117.0, 2.3)], BLK, hint=G.d(0, 0, 1))
    # The control panel: a stick with a red ball, six buttons.
    def panel(u, s, lift):
        return V(G(u, 54.0 + 4.0 * s + 0.94 * lift, 8.0 - 11.0 * s + 0.34 * lift))
    tube(mb, tuple(panel(-9.0, 0.5, 0.0)), tuple(panel(-9.0, 0.5, 5.0)), 0.55 * k, 0.55 * k, 5, [ALU_D])
    sphere(mb, tuple(panel(-9.0, 0.5, 6.2)), 1.7 * k, 6, 4, lambda r, i: RED if r > 1 else RED_D)
    up = (panel(0.0, 0.5, 1.0) - panel(0.0, 0.5, 0.0)).normalized()
    for i in range(6):
        at = panel(2.5 + 3.6 * (i % 3), 0.3 + 0.42 * (i // 3), 0.0)
        lathe(glow, tuple(at), tuple(up), [(1.15 * k, 0.0), (1.15 * k, 0.5 * k), (0.0, 0.5 * k)], 6, [(RED2, YEL2, CYAN, GREEN, MAGENTA, WARM2)[i]])
    # The coin door.
    def plate(u0, u1, a0, a1, col, w, target=mb):
        target.face([G(u0, a0, w), G(u1, a0, w), G(u1, a1, w), G(u0, a1, w)], col, hint=G.d(0, 0, 1))
    plate(-10.0, 10.0, 11.0, 35.0, ALU_DD, 0.3)
    plate(-9.0, 9.0, 12.0, 34.0, BLK2, 0.6)
    for cu in (-4.0, 4.0):
        plate(cu - 0.8, cu + 0.8, 24.0, 27.0, AMBER, 0.9, glow)

def build_stool(mb, x, y, seat, k=0.6):
    z = FLOOR_Z
    revolve(mb, [(6.0 * k, z), (6.0 * k, z + 1.0 * k), (1.0 * k, z + 2.4 * k), (1.0 * k, z + 39.0 * k), (6.5 * k, z + 40.0 * k), (7.0 * k, z + 41.0 * k), (7.0 * k, z + 43.5 * k),
                 (5.6 * k, z + 44.5 * k), (0.0, z + 44.5 * k)], 10, [ALU_DD, ALU_D, CHROME, ALU_D, BLK3, seat, seat, seat], c=(x, y))

def build_neighbour(mb, glow, cx, field, tint, tint2):
    """A pinball machine like this one, in broad strokes: the body with its field for a top, rails, the lockdown bar,
    a few things on the field, the head with its lit glass, four legs."""
    X0, X1 = cx - 20.0, cx + 20.0
    fbox(mb, ID, X0, X1, Y0, BODY_Y1, BODY_Z, -0.2, BLK2, top=field)
    for sx in (X0, X1 - 0.9):
        fbox(mb, ID, sx, sx + 0.9, Y0 + 1.3, 52.0, -0.2, 1.3, ALU_D, top=CHROME, skip=("bottom", "-y"))
    fbox(mb, ID, X0, X1, Y0, Y0 + 1.3, -0.2, 1.6, ALU, top=CHROME, skip=("bottom",))
    fbox(mb, ID, X0 + 0.9, X1 - 0.9, 51.0, 52.0, -0.2, 1.3, ALU_D, skip=("bottom", "-x", "+x"))
    for (bx, by, col) in ((-7.0, 16.0, tint), (7.0, 16.0, tint2), (0.0, 22.0, YEL2)):
        revolve(mb, [(1.9, -0.2), (1.3, 0.2), (1.3, 1.5), (0.0, 1.5)], 8, [WHITE, IVORY, GRAPH], c=(cx + bx, by))
        revolve(glow, [(2.0, 1.52), (2.0, 1.8), (1.2, 2.2), (0.0, 2.2)], 8, [col, col, col], c=(cx + bx, by))
    for sg in (-1.0, 1.0):
        flat(mb, [(cx + sg * 15.5, -5.0), (cx + sg * 15.5, -16.5), (cx + sg * 11.0, -17.5)], -0.17, tint2)
        mb.face([(cx + sg * 10.0, -19.4, 0.3), (cx + sg * 10.4, -18.4, 0.3), (cx + sg * 2.4, -23.6, 0.3), (cx + sg * 2.8, -24.6, 0.3)], WHITE, hint=UP)
    cap(mb, ID, [(cx - 9.0, -20.0), (cx - 2.8, -24.2), (cx + 2.8, -24.2), (cx + 9.0, -20.0), (cx + 9.0, Y0 + 1.3), (cx - 9.0, Y0 + 1.3)][::-1], -0.17, BLK)
    for s in range(12):
        t = math.radians(15.0 + 30.0 * s)
        disc(glow, 0.8, 6, (tint, tint2, WARM2)[s % 3], -0.15, c=(cx + 11.0 * math.cos(t), 2.0 + 11.0 * math.sin(t)))
    disc(mb, 5.5, 14, tint, -0.17, c=(cx, 2.0))
    # The head and its glass.
    F = Wall(cx, HEAD_Y, 0.0, 0.0)
    fbox(mb, ID, cx - 20.0, cx + 20.0, NECK_Y, BODY_Y1, -0.2, HEAD_Z0, BLK2, skip=("bottom", "top"))
    fbox(mb, ID, cx - 23.0, cx + 23.0, HEAD_Y, BODY_Y1 + 0.4, HEAD_Z0, HEAD_Z1 - 2.0, WOOD1, top=BLK2, bottom=BLK, sides={"-y": BLK3})
    def on(u0, u1, a0, a1, col, w):
        glow.face([F(u0, a0, w), F(u1, a0, w), F(u1, a1, w), F(u0, a1, w)], col, hint=F.d(0, 0, 1))
    on(-20.5, 20.5, 4.6, 14.0, field, 0.04)
    on(-20.5, 20.5, 14.0, 24.0, tint2, 0.04)
    on(-20.5, 20.5, 24.0, 34.4, NAVY, 0.04)
    glow.face([F(9.0 * math.cos(2 * math.pi * i / 14), 17.0 + 9.0 * math.sin(2 * math.pi * i / 14), 0.07) for i in range(14)], tint, hint=F.d(0, 0, 1))
    star(glow, (0.0, 17.0), 6.0, 2.6, 0.1, WHITE, F=F, hint=F.d(0, 0, 1))
    for s in range(5):
        on(-17.0 + 7.4 * s, -12.6 + 7.4 * s, 28.0, 31.6, (YEL2, tint)[s % 2], 0.07)
    for lx, ly in ((X0 + 1.7, Y0 + 1.7), (X1 - 1.7, Y0 + 1.7), (X0 + 1.7, BODY_Y1 - 1.7), (X1 - 1.7, BODY_Y1 - 1.7)):
        fbox(mb, Fr(lx, ly), -1.25, 1.25, -1.25, 1.25, FLOOR_Z, BODY_Z, ALU_D, skip=("top", "bottom"))

def build_claw(mb, glow, rnd):
    """A claw machine: a red base with its controls, a glass case on four posts with a heap of toys in it, the claw
    on its gantry, a lit sign on top."""
    k = CLAW_K
    B = Scaled(Fr(CLAW[0], CLAW[1], FLOOR_Z), k)
    top, case = 52.0, 122.0
    fbox(mb, B, -23.0, 23.0, -23.0, 23.0, 0.0, top, RED_D, top=GRAPH, skip=("bottom",), sides={"-x": RED})
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            fbox(mb, B, sx * 21.0, sx * 23.0, sy * 21.0, sy * 23.0, top, case, ALU_D, skip=("bottom", "top"))
    fbox(mb, B, -23.0, 23.0, -23.0, 23.0, case, case + 22.0, RED_D, top=BLK2, bottom=GRAPH, sides={"-x": BLK})
    Wl = Scaled(Wall(CLAW[0] - 23.0 * k, CLAW[1], FLOOR_Z, 270.0), k)      # the face that looks at the table (west)
    quad(glow, Wl, [(-20.0, case + 3.0, 0.3), (20.0, case + 3.0, 0.3), (20.0, case + 19.0, 0.3), (-20.0, case + 19.0, 0.3)], YEL2, (0, 0, 1))
    for s in range(4):
        quad(mb, Wl, [(-17.0 + 10.0 * s, case + 5.0, 0.6), (-13.0 + 10.0 * s, case + 5.0, 0.6), (-10.0 + 10.0 * s, case + 17.0, 0.6), (-14.0 + 10.0 * s, case + 17.0, 0.6)],
             RED, (0, 0, 1))
    fbox(mb, B, -31.0, -23.0, -12.0, 12.0, top - 10.0, top - 4.0, RED_D, top=GRAPH, skip=("+x",))           # the control ledge
    tube(mb, B(-27.0, -5.0, top - 4.0), B(-27.0, -5.0, top + 1.5), 0.6 * k, 0.6 * k, 5, [ALU_D])
    sphere(mb, B(-27.0, -5.0, top + 2.8), 1.8 * k, 6, 4, lambda r, i: BLK3)
    lathe(glow, B(-27.0, 5.0, top - 4.0), (0, 0, 1), [(2.0 * k, 0.0), (2.0 * k, 0.9 * k), (0.0, 0.9 * k)], 8, [GREEN, GREEN2])
    quad(mb, Wl, [(-9.0, 8.0, 0.3), (9.0, 8.0, 0.3), (9.0, 24.0, 0.3), (-9.0, 24.0, 0.3)], BLK, (0, 0, 1))         # the chute's door
    for sx in (-1.0, 1.0):
        quad(glow, Wl, [(sx * 21.6 - 0.5, top + 2.0, 0.3), (sx * 21.6 + 0.5, top + 2.0, 0.3), (sx * 21.6 + 0.5, case - 2.0, 0.3), (sx * 21.6 - 0.5, case - 2.0, 0.3)],
             CYAN, (0, 0, 1))
    toys = (RED2, YEL2, CYAN, MAGENTA, GREEN, ORANGE, VIOLET2, WHITE)
    for s in range(14):
        r = rnd.uniform(5.0, 7.5)
        a, dist = rnd.uniform(0.0, 360.0), rnd.uniform(0.0, 13.0)
        col = toys[s % len(toys)]
        sphere(mb, B(dist * math.cos(math.radians(a)), dist * math.sin(math.radians(a)), top + r * 0.8 + (13.0 - dist) * 0.9), r * k, 6, 4, lambda kk, i, col=col: col)
    fbox(mb, B, -21.0, 21.0, -3.0, -1.0, case - 6.0, case - 4.0, ALU_DD)                                             # the gantry, the claw
    fbox(mb, B, 3.0, 9.0, -5.0, 1.0, case - 9.0, case - 6.0, GRAPH, skip=("top",))
    tube(mb, B(6.0, -2.0, case - 30.0), B(6.0, -2.0, case - 9.0), 0.35 * k, 0.35 * k, 4, [ALU_D])
    for s in range(3):
        a = math.radians(120.0 * s + 30.0)
        beam(mb, B(6.0, -2.0, case - 30.0), B(6.0 + 5.0 * math.cos(a), -2.0 + 5.0 * math.sin(a), case - 34.0), 0.8 * k, 0.8 * k, CHROME, cap0=False)
        beam(mb, B(6.0 + 5.0 * math.cos(a), -2.0 + 5.0 * math.sin(a), case - 34.0), B(6.0 + 2.2 * math.cos(a), -2.0 + 2.2 * math.sin(a), case - 41.0), 0.7 * k, 0.7 * k, ALU,
             cap0=False)

def build_hoops(mb, glow):
    """A basketball machine: a ramp for the balls, a cage of posts, the backboard and its hoop, the score on top."""
    k = HOOPS_K
    B = Scaled(Fr(HOOPS[0], HOOPS[1], FLOOR_Z), k)        # +x looks at the table
    fbox(mb, B, -30.0, 30.0, -20.0, 20.0, 0.0, 24.0, BLUE, top=GRAPH, skip=("bottom",))
    quad(mb, B, [(-26.0, -18.0, 44.0), (28.0, -18.0, 26.0), (28.0, 18.0, 26.0), (-26.0, 18.0, 44.0)], ORANGE, (0.3, 0, 1))
    for sx in (-28.0, 28.0):
        for sy in (-19.0, 19.0):
            fbox(mb, B, sx - 1.0, sx + 1.0, sy - 1.0, sy + 1.0, 24.0, 118.0, ALU_D, skip=("bottom",))
    for sy in (-19.0, 19.0):
        beam(mb, B(-28.0, sy, 117.0), B(28.0, sy, 117.0), 1.6 * k, 1.6 * k, ALU_DD)
    fbox(mb, B, -29.0, -27.0, -14.0, 14.0, 72.0, 104.0, WHITE, sides={"+x": IVORY})
    quad(mb, B, [(-26.8, -5.0, 78.0), (-26.8, 5.0, 78.0), (-26.8, 5.0, 86.0), (-26.8, -5.0, 86.0)], RED, (1, 0, 0))
    ring = [B(-20.0 + 6.0 * math.cos(math.radians(45.0 * s)), 6.0 * math.sin(math.radians(45.0 * s)), 78.0) for s in range(8)]
    for s in range(8):
        lace(mb, ring[s], ring[(s + 1) % 8], 0.5 * k, ORANGE2, trim=0.05, n=4)
        if s % 2 == 0:
            lace(mb, ring[s], B(-20.0 + 3.6 * math.cos(math.radians(45.0 * s)), 3.6 * math.sin(math.radians(45.0 * s)), 68.0), 0.2 * k, WHITE, trim=0.05)
    for (bx, by, bz) in ((14.0, -8.0, 0.0), (20.0, 6.0, 0.0), (-20.0, 0.0, 83.0)):
        z = 26.0 + (28.0 - bx) / 54.0 * 18.0 + 5.2 if bz == 0.0 else bz
        sphere(mb, B(bx, by, z), 5.2 * k, 8, 5, lambda r, i: ORANGE if (i + r) % 4 else BLK3)
    fbox(mb, B, -29.0, -17.0, -16.0, 16.0, 118.0, 134.0, BLK2, sides={"+x": BLK})
    edge = B(-17.0, 0.0, 0.0)
    S = Scaled(Wall(edge[0], edge[1], FLOOR_Z, 90.0), k)
    dot_text(glow, "24", S(-text_width("24", 1.7) / 2, 132.0, 0.3), S.d(1, 0, 0), S.d(0, -1, 0), 1.7 * k, RED_HOT, S.d(0, 0, 1))

def build_gumball(mb, rnd):
    """A gumball machine: a pole on a foot, the red body with its coin wheel, a globe full of gumballs, a red cap."""
    cx, cy = GUMBALL
    k, z = GUMBALL_K, FLOOR_Z
    revolve(mb, [(10.0 * k, z), (10.0 * k, z + 1.5 * k), (2.0 * k, z + 4.0 * k), (2.0 * k, z + 46.0 * k), (9.5 * k, z + 48.0 * k), (9.5 * k, z + 62.0 * k), (7.0 * k, z + 64.0 * k)], 12,
            [ALU_DD, ALU_D, CHROME, ALU_D, RED, RED_D], c=(cx, cy))
    balls = (RED2, YEL2, CYAN, MAGENTA, GREEN, ORANGE, WHITE, BLUE2)
    sphere(mb, (cx, cy, z + 77.0 * k), 15.0 * k, 12, 8, lambda r, i: balls[rnd.randrange(len(balls))] if r < 5 else GLASS)
    revolve(mb, [(7.5 * k, z + 90.0 * k), (8.5 * k, z + 91.5 * k), (3.0 * k, z + 96.0 * k), (0.0, z + 97.0 * k)], 12, [RED_D, RED, RED2], c=(cx, cy))
    lathe(mb, (cx + 9.5 * k, cy, z + 55.0 * k), (1, 0, 0), [(3.2 * k, 0.0), (3.2 * k, 0.8 * k), (1.0 * k, 1.2 * k), (1.0 * k, 2.6 * k), (0.0, 2.6 * k)], 8, [ALU_DD, CHROME, ALU, ALU_D])

COUNTER = (168.0, 96.0)                                   # the prize counter's middle, by the east wall
HOCKEY, HOCKEY_K = (150.0, -92.0), 0.6
SKEE, SKEE_K = ((-176.0, -62.0), (-176.0, -22.0)), 0.6

def build_counter(mb, glow, rnd):
    """The prize counter by the east wall: a glass-fronted counter, shelves of toys behind it, a lit sign over them."""
    cx, cy = COUNTER
    B = Fr(cx, cy, FLOOR_Z, 180.0)                        # +x looks at the table (west), y along the counter
    fbox(mb, B, 0.0, 12.0, -46.0, 46.0, 0.0, 26.0, PURPLE, top=GRAPH, skip=("bottom",), sides={"+x": NAVY})
    for s in range(6):                                    # the counter's lit front panes
        y0 = -44.0 + 15.0 * s
        quad(glow, B, [(12.2, y0, 5.0), (12.2, y0 + 13.0, 5.0), (12.2, y0 + 13.0, 21.0), (12.2, y0, 21.0)], (CYAN, MAGENTA)[s % 2], (1, 0, 0))
        quad(mb, B, [(12.4, y0 + 1.5, 7.0), (12.4, y0 + 11.5, 7.0), (12.4, y0 + 11.5, 19.0), (12.4, y0 + 1.5, 19.0)], NAVY, (1, 0, 0))
    fbox(mb, B, -34.0, -26.0, -46.0, 46.0, 0.0, 86.0, WOOD2, skip=("bottom",), sides={"+x": WOOD1})      # the shelves' back
    toys = (RED2, YEL2, CYAN, MAGENTA, GREEN, ORANGE, VIOLET2, WHITE, BLUE2)
    for row in range(3):
        z = 30.0 + 18.0 * row
        fbox(mb, B, -26.0, -18.0, -45.0, 45.0, z, z + 1.2, WOOD3, skip=("-x",))
        for s in range(9):
            r = rnd.uniform(3.4, 5.2)
            col = toys[(s + 2 * row) % len(toys)]
            if (s + row) % 3 == 0:
                fbox(mb, B, -25.0, -19.0, -41.0 + 9.6 * s, -41.0 + 9.6 * s + 2.0 * r, z + 1.2, z + 1.2 + 2.0 * r, col, skip=("bottom", "-x"))
            else:
                sphere(mb, B(-22.0, -38.0 + 9.6 * s, z + 1.2 + r), r, 6, 4, lambda kk, i, col=col: col)
    S = Wall(B(-25.8, 0.0)[0], B(-25.8, 0.0)[1], FLOOR_Z, 270.0)
    quad(mb, S, [(-30.0, 90.0, 0.2), (30.0, 90.0, 0.2), (30.0, 106.0, 0.2), (-30.0, 106.0, 0.2)], BLK, (0, 0, 1))
    wall_text(glow, S, "ODULLER", 0.0, 103.0, 1.2, YEL2, 0.5)

def build_hockey(mb, glow):
    """An air hockey table: a white field with its lines, blue rails, two strikers and the puck, a lit bridge over it."""
    k = HOCKEY_K
    B = Scaled(Fr(HOCKEY[0], HOCKEY[1], FLOOR_Z, 0.0), k)
    fbox(mb, B, -24.0, 24.0, -42.0, 42.0, 18.0, 50.0, BLUE, top=WHITE, bottom=NAVY)
    for sx in (-1.0, 1.0):
        fbox(mb, B, sx * 22.0, sx * 24.0, -42.0, 42.0, 50.0, 54.0, BLUE2, skip=("bottom",))
        for sy in (-1.0, 1.0):
            fbox(mb, B, sx * 17.0, sx * 21.0, sy * 33.0, sy * 37.0, 0.0, 18.0, GRAPH, skip=("bottom", "top"))
    for sy in (-1.0, 1.0):
        fbox(mb, B, -22.0, 22.0, sy * 40.0, sy * 42.0, 50.0, 54.0, BLUE2, skip=("bottom", "-x", "+x"))
        quad(mb, B, [(-6.0, sy * 39.9, 50.3), (6.0, sy * 39.9, 50.3), (6.0, sy * 39.9, 53.0), (-6.0, sy * 39.9, 53.0)], PITCH, (0, -sy, 0))
        tube(mb, B(sy * 6.0, sy * 22.0, 50.2), B(sy * 6.0, sy * 22.0, 53.5), 4.2 * k, 4.2 * k, 10, [RED, RED_D], cap1=RED2)
    quad(mb, B, [(-22.0, -0.5, 50.25), (22.0, -0.5, 50.25), (22.0, 0.5, 50.25), (-22.0, 0.5, 50.25)], RED, (0, 0, 1))
    mb.face([B(8.0 * math.cos(math.radians(30.0 * i)), 8.0 * math.sin(math.radians(30.0 * i)) + 12.0, 50.25) for i in range(12)], SKY, hint=UP)
    tube(mb, B(-9.0, -8.0, 50.2), B(-9.0, -8.0, 51.3), 2.6 * k, 2.6 * k, 10, [YEL, GOLD_D], cap1=YEL2)
    for sx in (-1.0, 1.0):
        fbox(mb, B, sx * 25.0, sx * 27.0, -2.0, 2.0, 18.0, 92.0, ALU_D, skip=("bottom", "top"))
    fbox(mb, B, -27.0, 27.0, -5.0, 5.0, 92.0, 104.0, BLK2, bottom=WARM)
    for sy, yaw in ((-1.0, 0.0), (1.0, 180.0)):
        at = B(0.0, sy * 5.0, 0.0)
        S = Scaled(Wall(at[0], at[1], FLOOR_Z, yaw), k)
        dot_text(glow, "3-2", S(-text_width("3-2", 1.3) / 2, 102.5, 0.3), S.d(1, 0, 0), S.d(0, -1, 0), 1.3 * k, RED_HOT, S.d(0, 0, 1))

def build_skee(mb, glow, at):
    """A skee-ball lane by the west wall: the alley, the hump, the target board with its rings, a lit score over it."""
    k = SKEE_K
    B = Scaled(Fr(at[0], at[1], FLOOR_Z, 180.0), k)       # +x from the player to the targets (west)
    fbox(mb, B, -50.0, 22.0, -13.0, 13.0, 0.0, 30.0, RED_D, top=WOOD3, skip=("bottom", "-y", "+y"), sides={"-x": RED})
    quad(mb, B, [(14.0, -11.0, 30.2), (22.0, -11.0, 37.0), (22.0, 11.0, 37.0), (14.0, 11.0, 30.2)], WOOD4, (-0.6, 0, 1))
    for sy in (-1.0, 1.0):
        fbox(mb, B, -50.0, 60.0, sy * 13.0, sy * 15.0, 0.0, 44.0, NAVY, top=BLUE, skip=("bottom", "+x"))
    quad(mb, B, [(24.0, -13.0, 30.0), (60.0, -13.0, 70.0), (60.0, 13.0, 70.0), (24.0, 13.0, 30.0)], GREEN_D, (-0.7, 0, 0.7))
    def ring(t, r, col):                                  # on the board's slope: t up it
        c = V(B(24.0 + 36.0 * t - 0.5, 0.0, 30.0 + 40.0 * t + 0.5))
        u, v = V(B.d(0.0, 1.0, 0.0)), V(B.d(0.669, 0.0, 0.743))
        mb.face([tuple(c + (u * math.cos(math.radians(36.0 * i)) + v * math.sin(math.radians(36.0 * i))) * (r * k)) for i in range(10)], col, hint=B.d(-0.7, 0, 0.7))
    for (t, r, col) in ((0.28, 9.5, WHITE), (0.62, 5.5, WHITE), (0.88, 3.0, WHITE)):
        ring(t, r, col)
    fbox(mb, B, 60.0, 64.0, -15.0, 15.0, 0.0, 96.0, NAVY, skip=("bottom",), sides={"-x": BLK})
    S = Scaled(Wall(B(60.0, 0.0)[0], B(60.0, 0.0)[1], FLOOR_Z, 90.0), k)
    dot_text(glow, "450", S(-text_width("450", 1.5) / 2, 92.0, 0.3), S.d(1, 0, 0), S.d(0, -1, 0), 1.5 * k, GREEN, S.d(0, 0, 1))
    for (bx, by) in ((-44.0, -6.0), (-40.0, 3.0)):
        sphere(mb, B(bx, by, 30.0 + 3.0), 3.0 * k, 6, 4, lambda kk, i: WOOD3 if kk % 2 else WOOD4)

def build_person(root, n, x, y, facing, H, pose, shirt, trousers, skin, hair):
    """One of the arcade's players, to the machines' scale (PERSON_: the rig sways it about its origin, its feet)."""
    mb = MB()
    P = Fr(0.0, 0.0, 0.0, facing - 90.0)                  # +y the way it looks
    for sx in (-1.0, 1.0):
        fbox(mb, P, sx * 0.02 * H, sx * 0.11 * H, -0.05 * H, 0.05 * H, 0.035 * H, 0.46 * H, trousers, skip=("bottom", "top"))
        fbox(mb, P, sx * 0.015 * H, sx * 0.115 * H, -0.055 * H, 0.1 * H, 0.0, 0.035 * H, BLK3, top=GRAPH, skip=("bottom",))
    fbox(mb, P, -0.13 * H, 0.13 * H, -0.065 * H, 0.065 * H, 0.46 * H, 0.78 * H, shirt, bottom=trousers)
    fbox(mb, P, -0.03 * H, 0.03 * H, -0.03 * H, 0.03 * H, 0.78 * H, 0.81 * H, skin, skip=("bottom", "top"))
    fbox(mb, P, -0.065 * H, 0.065 * H, -0.07 * H, 0.07 * H, 0.81 * H, 0.925 * H, skin, skip=("top",))
    fbox(mb, P, -0.07 * H, 0.07 * H, -0.075 * H, 0.075 * H, 0.925 * H, 0.975 * H, hair)
    fbox(mb, P, -0.065 * H, 0.065 * H, 0.075 * H, 0.13 * H, 0.925 * H, 0.94 * H, hair, skip=("-y",))
    for sx in (-1.0, 1.0):
        sh = P(sx * 0.155 * H, 0.0, 0.75 * H)
        if pose == "play" or (pose == "cheer" and sx < 0):
            el, hand = P(sx * 0.165 * H, 0.07 * H, 0.59 * H), P(sx * 0.13 * H, 0.24 * H, 0.56 * H)
        elif pose == "cheer":
            el, hand = P(sx * 0.2 * H, 0.02 * H, 0.86 * H), P(sx * 0.17 * H, 0.04 * H, 1.03 * H)
        else:
            el, hand = P(sx * 0.17 * H, 0.0, 0.6 * H), P(sx * 0.165 * H, 0.02 * H, 0.45 * H)
        beam(mb, sh, el, 0.05 * H, 0.05 * H, shirt)
        beam(mb, el, hand, 0.042 * H, 0.042 * H, skin, cap0=False)
    return mb.build("PERSON_SumoPinball_%d" % n, loc=(x, y, FLOOR_Z), parent=root)

INVADER = ["00100000100", "00010001000", "00111111100", "01101110110", "11111111111", "10111111101", "10100000101", "00011011000"]
PENDANTS = ((0.0, -12.0), (0.0, 18.0), (-78.0, 4.0), (78.0, 4.0), (-46.0, -84.0), (46.0, -84.0))
PENDANT_Z = 58.0
PEOPLE = (  # x, y, the way it looks (degrees from +X), its height, pose, shirt, trousers, skin, hair
    (-78.0, Y0 - 13.5, 90.0, PLAYER_H, "play", RED, MIDNIGHT2, SKIN[1], WOOD1),
    (23.0, UPRIGHT_Y + 18.0, 270.0, PLAYER_H * 1.06, "play", "2f4468", GRAPH, SKIN[0], BLK),
    (CLAW[0] - 34.0, CLAW[1] + 4.0, 0.0, PLAYER_H * 0.9, "cheer", YEL, "24608f", SKIN[3], RED_D),
    (COUNTER[0] + 12.0, COUNTER[1] - 14.0, 180.0, PLAYER_H * 1.04, "stand", "9e402e", BLK3, SKIN[2], BLK2),
    (SKEE[1][0] + 46.0, SKEE[1][1], 180.0, PLAYER_H * 0.86, "cheer", GREEN_D, "24204f", SKIN[1], "8a4a22"),
    (HOCKEY[0] - 6.0, HOCKEY[1] + 34.0, 270.0, PLAYER_H * 0.95, "play", WHITE, "2f4468", SKIN[3], WOOD2),
)

def build_room(root):
    """The arcade: the carpet and its print (lit under the black light), four walls with a neon line and a sign on
    each, the dark ceiling, a pendant lamp over every machine."""
    mb, lamps, glow, carpet = MB(), MB(), MB(), MB()
    x0, x1, y0, y1 = ROOM
    rect(mb, x0, x1, y0, y1, FLOOR_Z, CARPET)
    mb.face([(x0, y0, CEIL_Z), (x1, y0, CEIL_Z), (x1, y1, CEIL_Z), (x0, y1, CEIL_Z)], PITCH, hint=DOWN)
    walls = (Wall((x0 + x1) / 2, y1, FLOOR_Z, 0.0), Wall(x1, (y0 + y1) / 2, FLOOR_Z, -90.0), Wall((x0 + x1) / 2, y0, FLOOR_Z, 180.0), Wall(x0, (y0 + y1) / 2, FLOOR_Z, 90.0))
    halves = ((x1 - x0) / 2, (y1 - y0) / 2, (x1 - x0) / 2, (y1 - y0) / 2)
    high = CEIL_Z - FLOOR_Z
    for s, (Wl, h) in enumerate(zip(walls, halves)):
        quad(mb, Wl, [(-h, 0.0, 0.0), (h, 0.0, 0.0), (h, 38.0, 0.0), (-h, 38.0, 0.0)], WALL1, (0, 0, 1))
        quad(mb, Wl, [(-h, 38.0, 0.0), (h, 38.0, 0.0), (h, high, 0.0), (-h, high, 0.0)], WALL2, (0, 0, 1))
        for i in range(8):                                # pilasters
            u = -h + (i + 0.5) * 2 * h / 8
            quad(mb, Wl, [(u - 4.0, 0.0, 0.4), (u + 4.0, 0.0, 0.4), (u + 4.0, high, 0.4), (u - 4.0, high, 0.4)], WALL3, (0, 0, 1))
        for (v, col) in ((42.0, NEON[s % 2]), (46.0, NEON[(s + 1) % 2])):
            quad(glow, Wl, [(-h + 6.0, v, 0.8), (h - 6.0, v, 0.8), (h - 6.0, v + 1.6, 0.8), (-h + 6.0, v + 1.6, 0.8)], col, (0, 0, 1))
    north, east, south, west = walls
    wall_text(glow, north, "OYUN SALONU", 0.0, 112.0, 2.4, MAGENTA, 0.9)
    quad(glow, north, [(-80.0, 88.0, 0.9), (80.0, 88.0, 0.9), (80.0, 90.5, 0.9), (-80.0, 90.5, 0.9)], CYAN, (0, 0, 1))
    for su in (-104.0, 104.0):
        star(glow, (su, 104.0), 11.0, 4.6, 0.9, YEL2, F=north, hint=north.d(0, 0, 1))
    wall_text(glow, south, "REKOR 999990", 0.0, 112.0, 2.2, CYAN, 0.9)
    wall_text(glow, east, "JETON", 20.0, 112.0, 3.0, YEL2, 0.9)
    east_arrow = [(-70.0, 100.0), (-40.0, 100.0), (-40.0, 92.0), (-22.0, 104.0), (-40.0, 116.0), (-40.0, 108.0), (-70.0, 108.0)]
    for (a, b, c) in earclip(east_arrow):
        glow.face([east(east_arrow[i][0], east_arrow[i][1], 0.9) for i in (a, b, c)], ORANGE2, hint=east.d(0, 0, 1))
    dot_rows(glow, INVADER, west(-62.0, 122.0, 0.9), west.d(1, 0, 0), west.d(0, -1, 0), 4.0, GREEN, west.d(0, 0, 1))
    wall_text(glow, west, "1UP", 30.0, 116.0, 3.2, ORANGE2, 0.9)

    posters = ((north, -150.0, RED, YEL2), (north, 150.0, BLUE, CYAN), (south, -160.0, PURPLE, MAGENTA), (south, 160.0, GREEN_D, YEL2), (east, -120.0, ORANGE, WHITE),
               (west, 110.0, BLUE2, WARM2))
    for (Wl, u, field, ink) in posters:                   # posters: a field, a frame, a star, three lines
        quad(mb, Wl, [(u - 17.0, 56.0, 0.5), (u + 17.0, 56.0, 0.5), (u + 17.0, 104.0, 0.5), (u - 17.0, 104.0, 0.5)], BLK3, (0, 0, 1))
        quad(mb, Wl, [(u - 15.5, 57.5, 0.7), (u + 15.5, 57.5, 0.7), (u + 15.5, 102.5, 0.7), (u - 15.5, 102.5, 0.7)], field, (0, 0, 1))
        star(mb, (u, 86.0), 9.0, 3.8, 0.9, ink, F=Wl, hint=Wl.d(0, 0, 1))
        for s in range(3):
            quad(mb, Wl, [(u - 11.0 + 2.0 * s, 62.0 + 4.0 * s, 0.9), (u + 11.0 - 2.0 * s, 62.0 + 4.0 * s, 0.9), (u + 11.0 - 2.0 * s, 64.0 + 4.0 * s, 0.9),
                          (u - 11.0 + 2.0 * s, 64.0 + 4.0 * s, 0.9)], ink, (0, 0, 1))
    quad(mb, west, [(-126.0, 0.0, 0.5), (-98.0, 0.0, 0.5), (-98.0, 64.0, 0.5), (-126.0, 64.0, 0.5)], PITCH, (0, 0, 1))       # the way out
    quad(mb, west, [(-124.0, 0.0, 0.7), (-100.0, 0.0, 0.7), (-100.0, 61.0, 0.7), (-124.0, 61.0, 0.7)], WOOD2, (0, 0, 1))
    quad(mb, west, [(-122.0, 68.0, 0.7), (-102.0, 68.0, 0.7), (-102.0, 78.0, 0.7), (-122.0, 78.0, 0.7)], BLK, (0, 0, 1))
    wall_text(glow, west, "CIKIS", -112.0, 76.5, 0.75, GREEN, 0.9)
    for i in range(-2, 3):                                # the ceiling's panels: a dim grid of light
        for j in range(-2, 3):
            if (i + j) % 2 == 0:
                px, py = 78.0 * i, -12.0 + 78.0 * j
                glow.face([(px - 9.0, py - 9.0, CEIL_Z - 0.4), (px + 9.0, py - 9.0, CEIL_Z - 0.4), (px + 9.0, py + 9.0, CEIL_Z - 0.4), (px - 9.0, py + 9.0, CEIL_Z - 0.4)],
                          VIOLET, hint=DOWN)
    for by in (-150.0, -40.0, 70.0, 150.0):               # the ceiling's beams
        fbox(mb, ID, x0 + 0.5, x1 - 0.5, by - 4.0, by + 4.0, CEIL_Z - 7.0, CEIL_Z - 0.2, WALL1, skip=("top",))
    for (px, py) in PENDANTS:                             # a rod from the ceiling, the shade, its lit underside
        tube(lamps, (px, py, PENDANT_Z + 9.0), (px, py, CEIL_Z), 0.35, 0.35, 4, [BLK3])
        tube(lamps, (px, py, PENDANT_Z), (px, py, PENDANT_Z + 9.0), 13.0, 3.0, 12, [BLK3, GRAPH], cap1=BLK3)
        disc(glow, 12.2, 12, WARM, PENDANT_Z + 0.3, c=(px, py), hint=DOWN)

    rnd = random.Random(1987)                             # the carpet's print: zigzags, triangles, dots, bars, crosses
    z = 0.06
    step = 9.0
    for ix in range(-17, 18):
        for iy in range(-17, 18):
            x, y = ix * step + rnd.uniform(-1.2, 1.2), 5.0 + iy * step + rnd.uniform(-1.2, 1.2)
            col, kind, s = rnd.choice(NEON), rnd.randrange(5), rnd.uniform(1.5, 2.2)
            C = Fr(x, y, FLOOR_Z, rnd.uniform(0.0, 360.0))
            if math.hypot(x, y - 5.0) > 150.0:
                continue
            if kind == 0:
                line = [(-1.5 * s, 0.0), (-0.5 * s, 0.8 * s), (0.5 * s, -0.8 * s), (1.5 * s, 0.0)]
                other = L.offset_path(line, 0.28 * s)
                for i in range(3):
                    carpet.face([C(line[i][0], line[i][1], z), C(line[i + 1][0], line[i + 1][1], z), C(other[i + 1][0], other[i + 1][1], z), C(other[i][0], other[i][1], z)], col, hint=UP)
            elif kind == 1:
                carpet.face([C(0.0, s, z), C(-0.87 * s, -0.5 * s, z), C(0.87 * s, -0.5 * s, z)], col, hint=UP)
            elif kind == 2:
                carpet.face([C(0.7 * s * math.cos(math.radians(60.0 * i)), 0.7 * s * math.sin(math.radians(60.0 * i)), z) for i in range(6)], col, hint=UP)
            elif kind == 3:
                carpet.face([C(-1.3 * s, -0.17 * s, z), C(1.3 * s, -0.17 * s, z), C(1.3 * s, 0.17 * s, z), C(-1.3 * s, 0.17 * s, z)], col, hint=UP)
            else:
                carpet.face([C(-s, -0.17 * s, z), C(s, -0.17 * s, z), C(s, 0.17 * s, z), C(-s, 0.17 * s, z)], col, hint=UP)
                for sg in (-1.0, 1.0):
                    carpet.face([C(-0.17 * s, sg * 0.17 * s, z), C(0.17 * s, sg * 0.17 * s, z), C(0.17 * s, sg * s, z), C(-0.17 * s, sg * s, z)], col, hint=UP)
    return ([mb.build("DECO_SumoPinballArcade_room", parent=root), lamps.build("DECO_SumoPinballArcade_lamps", parent=root)],
            [glow.build("DECO_SumoPinballGlow_room", parent=root), carpet.build("DECO_SumoPinballGlow_carpet", parent=root)])

def build_machines(root):
    """The other machines: four upright video cabinets across the aisle (their screens LIT_, two groups flickering
    apart), a pinball machine either side of this one, a claw machine, a basketball one, a gumball machine, stools."""
    mb, glow = MB(), MB()
    screens = [MB(), MB()]
    for n, (x, tint, game) in enumerate(UPRIGHTS):
        build_upright(mb, glow, screens[n % 2], Wall(x, UPRIGHT_Y, FLOOR_Z, 180.0), UPRIGHT_K, tint, game)
        if n != 2:
            build_stool(mb, x + (5.0 if n % 2 else -5.0), UPRIGHT_Y + 15.0, (RED, BLUE)[n % 2])
    for n, (x, tint, game) in enumerate(((-84.0, ORANGE2, "maze"), (84.0, VIOLET2, "invaders"))):
        build_upright(mb, glow, screens[(n + 1) % 2], Wall(x, 142.0, FLOOR_Z, 0.0), UPRIGHT_K, tint, game)
    for (cx, field, tint, tint2) in NEIGHBOURS:
        build_neighbour(mb, glow, cx, field, tint, tint2)
    for (bx, by, ang) in ((-150.0, 118.0, 0.0), (128.0, -150.0, 90.0)):        # benches
        Bn = Fr(bx, by, FLOOR_Z, ang)
        fbox(mb, Bn, -22.0, 22.0, -6.0, 6.0, 14.0, 17.0, WOOD3, bottom=WOOD1)
        fbox(mb, Bn, -22.0, 22.0, 5.0, 7.0, 17.0, 32.0, WOOD3, skip=("bottom",))
        for sx in (-18.0, 18.0):
            fbox(mb, Bn, sx - 1.2, sx + 1.2, -5.0, 6.0, 0.0, 14.0, GRAPH, skip=("bottom", "top"))
    for (px, py) in ((-203.0, -100.0), (-203.0, -148.0), (203.0, 172.0)):       # plants in their tubs
        revolve(mb, [(7.0, FLOOR_Z), (9.0, FLOOR_Z + 14.0), (8.2, FLOOR_Z + 14.0), (7.6, FLOOR_Z + 12.5)], 10, ["9c4f32", "8f4230", WOOD1], c=(px, py))
        disc(mb, 7.9, 10, WOOD1, FLOOR_Z + 12.6, c=(px, py))
        for k in range(5):
            a = math.radians(72.0 * k + 20.0)
            tip = (px + 13.0 * math.cos(a), py + 13.0 * math.sin(a), FLOOR_Z + 40.0 + 6.0 * (k % 2))
            tube(mb, (px + 2.0 * math.cos(a), py + 2.0 * math.sin(a), FLOOR_Z + 12.6), tip, 2.6, 0.2, 4, [GREEN_D, "3f7a3a"])
        tube(mb, (px, py, FLOOR_Z + 12.6), (px, py, FLOOR_Z + 52.0), 3.0, 0.2, 5, ["3f7a3a", GREEN_D])
    rnd = random.Random(11)
    build_claw(mb, glow, rnd)
    build_hoops(mb, glow)
    build_gumball(mb, rnd)
    build_counter(mb, glow, rnd)
    build_hockey(mb, glow)
    for at in SKEE:
        build_skee(mb, glow, at)
    return ([mb.build("DECO_SumoPinballArcade_machines", parent=root), glow.build("DECO_SumoPinballGlow_machines", parent=root)]
            + [s.build("LIT_SumoPinballScreen_" + t, parent=root) for s, t in zip(screens, "ab")])

# ================================================================ markers
LANES = (-4.2, 0.0, 4.2)                                  # the top lanes' middles
KEYS = ((0.0, -12.0), (0.0, 18.0))                        # the pendant lamps over the table: where its light comes from
KEY_Z = 34.0                                              # (the light itself from lower down than the shades: it falls off with the square)

def build_markers(root):
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    for i, (x, y, z, fx, fy) in enumerate(SPAWNS, 1):
        mk("MK_SPAWN_%d" % i, (x, y, z), face_dir_deg(fx, fy), parent=root)
    for side, tag in ((-1, "L"), (1, "R")):
        # A flipper: its pivot, its tip at rest and flicked (Unity reads its swing from these); a slingshot's
        # kicking face: its two ends on the band.
        mk("MK_PINBALL_FLIP_%s_PIVOT" % tag, flip_point(side, 0.0), parent=root)
        mk("MK_PINBALL_FLIP_%s_REST" % tag, flip_point(side, FL_LEN, FL_REST), parent=root)
        mk("MK_PINBALL_FLIP_%s_UP" % tag, flip_point(side, FL_LEN, FL_UP), parent=root)
        a, b, _, _, _ = sling_face(side)
        mk("MK_PINBALL_SLING_%s_A" % tag, (a[0], a[1], 0.0), parent=root)
        mk("MK_PINBALL_SLING_%s_B" % tag, (b[0], b[1], 0.0), parent=root)
    # The outlane (two corners of it), the top lanes' middles, the drain's mouth.
    mk("MK_PINBALL_OUTLANE_L_A", (-W, Y0, 0.0), parent=root)
    mk("MK_PINBALL_OUTLANE_L_B", (OUTLANE_X, OUTLANE_TOP, 0.0), parent=root)
    mk("MK_PINBALL_OUTLANE_R_A", (W, APRON_TOP, 0.0), parent=root)
    mk("MK_PINBALL_OUTLANE_R_B", (-OUTLANE_X, OUTLANE_TOP, 0.0), parent=root)
    for n, x in enumerate(LANES, 1):
        mk("MK_PINBALL_LANE_%d" % n, (x, 26.8, 0.0), parent=root)
    mk("MK_PINBALL_MOUTH", (0.0, TIP_Y, 0.0), parent=root)
    # Where the lights go.
    for n, (x, y) in enumerate(KEYS, 1):
        mk("MK_PINBALL_KEY_%d" % n, (x, y, KEY_Z), parent=root)
    mk("MK_PINBALL_GLASS", (0.0, HEAD_Y - 10.0, 21.0), parent=root)
    mk("MK_PINBALL_DRAIN", (0.0, (PIT_S + TIP_Y) / 2, -2.4), parent=root)
    mk("MK_PINBALL_NEST", (0.0, 16.8, 5.5), parent=root)
    mk("MK_PINBALL_SCREENS", (0.0, UPRIGHT_Y + 34.0, 8.0), parent=root)
    mk("MK_PINBALL_HALL", (0.0, 14.0, 0.0), parent=root)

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

def inside(poly, x, y):
    """In an outline (any simple one)."""
    hit = False
    n = len(poly)
    for i in range(n):
        (x0, y0), (x1, y1) = poly[i], poly[(i + 1) % n]
        if (y0 > y) != (y1 > y) and x < x0 + (x1 - x0) * (y - y0) / (y1 - y0):
            hit = not hit
    return hit

def open_floor(x, y, m):
    """Floor a car can stand on, m clear of every edge and of everything that stands on the field."""
    if off_table(x, y) > -m or in_pit(x, y, m) or near_solid(x, y, m):
        return False
    if x > RAIL_IN - m and y < LANE_TOP + 0.6 + m:
        return False                                      # the shooter lane
    if y < PIT_N + 3.6 + m and x > OUTLANE_X - m and abs(x) > TIP_X:
        return False                                      # the aprons and the flippers' ends of the funnel
    for side in (-1, 1):
        if inside(band_hull(sling_posts(side), SLING_BAND + m), x, y):
            return False
        px, py = side * PIV_X, PIV_Y
        if math.hypot(x - px, y - py) < FL_LEN + FL_R1 + m and y < py + (FL_LEN + m) * math.sin(math.radians(FL_UP)) + FL_R0:
            if (x - px) * -side > -FL_R0 - m:
                return False                              # where a flipper lies or swings
    return True

def in_flipper_sweep(side, x, y, margin=0.2):
    """Where a flipper is at some moment of its swing (or within margin of it)."""
    dx, dy = (x + PIV_X) if side < 0 else (PIV_X - x), y - PIV_Y
    r = math.hypot(dx, dy)
    if r > FL_LEN + FL_R1 + margin:
        return False
    half = FL_R0 - (FL_R0 - FL_R1) * min(1.0, r / FL_LEN) + margin
    if r <= half:
        return True
    spread = math.degrees(math.asin(min(1.0, half / r)))
    bearing = math.degrees(math.atan2(dy, dx))
    return FL_REST - spread <= bearing <= FL_UP + spread

NEEDED = ["MK_ARENA_CENTER", "MK_PINBALL_OUTLANE_L_A", "MK_PINBALL_OUTLANE_L_B", "MK_PINBALL_OUTLANE_R_A", "MK_PINBALL_OUTLANE_R_B", "MK_PINBALL_MOUTH", "LIT_SumoPinballFlashers", "MK_PINBALL_GLASS", "MK_PINBALL_DRAIN", "MK_PINBALL_NEST",
          "MK_PINBALL_SCREENS", "MK_PINBALL_HALL", "MK_PINBALL_KEY_1", "MK_PINBALL_KEY_2", "MK_PINBALL_LANE_1", "MK_PINBALL_LANE_2", "MK_PINBALL_LANE_3",
          "ROAD_SumoPinballField", "ROAD_SumoPinballDome", "SOLID_SumoPinballLip", "COL_SumoPinballDrain", "SOLID_SumoPinballBall", "SPIN_SumoPinballSpinner",
          "SPIN_SumoPinballBeacon", "LIT_SumoPinballGlass", "LIT_SumoPinballMarquee", "LIT_SumoPinballStarts", "LIT_SumoPinballTargets", "LAMP_SumoPinballShootAgain",
          "LAMP_SumoPinballSpecial"]
NEEDED += ["%s_SumoPinball%s_%s" % (p, w, t) for t in "LR" for (p, w) in (("FLIP", "Flipper"), ("LAMP", "Flip"), ("LAMP", "Gate"), ("SOLID", "Sling"), ("KICK", "Sling"), ("LIT", "Sling"))]
NEEDED += ["MK_PINBALL_%s_%s_%s" % (w, t, e) for t in "LR" for (w, e) in (("FLIP", "PIVOT"), ("FLIP", "REST"), ("FLIP", "UP"), ("SLING", "A"), ("SLING", "B"))]
NEEDED += ["%s_SumoPinballBumper_%d" % (p, k + 1) for k in range(len(BUMPERS)) for p in ("SOLID", "RING", "CAP")] + ["LIT_SumoPinballSkirt_%d" % (k + 1) for k in range(len(BUMPERS))]
NEEDED += ["%s_SumoPinball%s_%s" % (p, w, t) for (p, w, ts) in (("LIT", "Orbit", "abc"), ("LIT", "Dome", "abc"), ("LIT", "Bonus", "ab"), ("LIT", "Screen", "ab"), ("BULB", "", "abc")) for t in ts]
NEEDED += ["LIT_SumoPinballLane_%d" % n for n in (1, 2, 3)] + ["DMD_SumoPinball_%d" % n for n in (1, 2, 3)]

def check(report):
    """What the play needs of the model: said here so a slip in the drawing fails the build, not a round."""
    problems = []
    names = [o.name for o in bpy.data.objects]
    if len(set(names)) != len(names) or any("." in n for n in names):
        problems.append("object names not unique")
    for need in NEEDED:
        if need not in names:
            problems.append("missing " + need)
    solid = ("ROAD_", "SOLID_", "COL_", "FLIP_")
    flat_ones = ("ROAD_SumoPinballField", "ROAD_SumoPinballDome", "SOLID_SumoPinballLip")
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        if len(o.data.polygons) == 0:
            problems.append("no faces in " + o.name)
            continue
        if any(p.area < 1e-7 for p in o.data.polygons):
            problems.append("degenerate face in " + o.name)
        mw = o.matrix_world
        pts = [mw @ v.co for v in o.data.vertices]
        if o.name.startswith(solid):
            low = min(p.z for p in pts)
            if o.name == "COL_SumoPinballDrain":
                # The drain's walls: upright (nothing of them to land on) and deeper than a car is taken out at.
                if any(abs(p.normal.z) > 1e-3 for p in o.data.polygons):
                    problems.append("the drain's walls lean: a car could land on them")
                if low > -3.6:
                    problems.append("the drain's walls stop above where a car is taken out (%.2f)" % low)
            elif low < -0.05:
                problems.append("%s reaches below the field (%.2f): a car could land on it" % (o.name, low))
            far = max(off_table(p.x, p.y) for p in pts)
            if far > 0.06:
                problems.append("%s stands %.2f m off the table" % (o.name, far))
            if not o.name.startswith("FLIP_") and o.name not in flat_ones:
                for side in (-1, 1):
                    hit = [p for p in pts if p.z > FL_Z0 - 0.03 and in_flipper_sweep(side, p.x, p.y)]
                    if hit:
                        problems.append("%s stands in a flipper's swing (%d points, e.g. %.2f, %.2f, %.2f)" % (o.name, len(hit), hit[0].x, hit[0].y, hit[0].z))
                tall = [p for p in pts if p.z > 0.6 and math.hypot(p.x, p.y) < BAR_REACH + 0.6]
                if tall:
                    problems.append("%s stands where SumoMode's bar turns (%.1f m from the middle)" % (o.name, min(math.hypot(p.x, p.y) for p in tall)))
            continue
        # Looked at only (the rig's lights too): nothing of it where a car knocked off an open edge still is.
        look = pts + [mw @ p.center for p in o.data.polygons]
        hit = [p for p in look if FALL_BAND[0] < p.z < FALL_BAND[1] and off_table(p.x, p.y) > 0.3 and to_open_edge(p.x, p.y, beyond=True) < FALL_REACH]
        if hit:
            problems.append("%s: %d points where a falling car still is (e.g. %.1f, %.1f, %.1f)" % (o.name, len(hit), hit[0].x, hit[0].y, hit[0].z))
    if max(dome_z(0.0, 0.0), DOME_H) > 0.58:
        problems.append("the dome is too tall for SumoMode's hazards to take it for level floor")
    # The starts: eight, apart, on open floor with floor ahead.
    if len([n for n in names if n.startswith("MK_SPAWN_")]) != 8:
        problems.append("eight starts expected")
    for i, a in enumerate(SPAWNS):
        if not open_floor(a[0], a[1], 2.4):
            problems.append("start %d is not on open floor" % (i + 1))
        l = math.hypot(a[3], a[4])
        if any(not open_floor(a[0] + a[3] / l * d, a[1] + a[4] / l * d, 1.0) for d in (2.0, 4.0, 6.0, 8.0)):
            problems.append("start %d does not face open floor" % (i + 1))
        for b in SPAWNS[i + 1:]:
            if math.hypot(a[0] - b[0], a[1] - b[1]) < 3.6:
                problems.append("starts closer than 3.6 m")
    for n, (x, y) in enumerate(LOOSE, 1):
        if not open_floor(x, y, 1.2) or any(math.hypot(x - s[0], y - s[1]) < 3.0 for s in SPAWNS):
            problems.append("token %d does not lie on open floor clear of the starts" % n)
    # A bumper kicks a car 9 m/s away from it: either nobody gets behind it (it guards the edge) or the edge is far.
    for k, (bx, by) in enumerate(BUMPERS):
        gap = to_open_edge(bx, by)
        if 4.4 < gap < 8.0:
            problems.append("bumper %d stands %.1f m from the edge: a kick off it is a fall" % (k + 1, gap))
    # The flippers: the V they lie on meets its mouth, the mouth lets a car through.
    if not (6.5 < 2 * TIP_X - 2 * FL_R1 < 8.5):
        problems.append("the drain's mouth is %.2f m wide" % (2 * TIP_X - 2 * FL_R1))
    report["problems"] = problems
    return problems

def flat_list(*things):
    out = []
    for t in things:
        if isinstance(t, (list, tuple)):
            out += flat_list(*t)
        elif hasattr(t, "name"):
            out.append(t)
    return out

def main():
    L.new_scene()
    root = mk("ARENA_pinball", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    build_field(root); build_lip(root); build_dome(root)
    build_apron(root); build_apron_trim(root); build_drain(root)
    build_lane(root); build_plunger(root)
    plastics = MB()
    gate = [(RAIL_IN + RAIL_T / 2, LANE_TOP - 0.46, 0.8), (RAIL_IN + RAIL_T / 2 + 0.3, LANE_TOP - 0.46, 2.0), (RAIL_OUT + RAIL_T / 2 - 0.3, LANE_TOP - 0.46, 2.0),
            (RAIL_OUT + RAIL_T / 2, LANE_TOP - 0.46, 0.96)]
    for i, (p, q) in enumerate(zip(gate, gate[1:])):     # (each piece turned on its own axis: no two facets share a plane at the bends)
        tube(plastics, p, q, 0.07, 0.07, 5, CHROME3, a0=0.45 * i, shade=True)
    for side in (-1, 1):
        build_sling(root, side, plastics)
        build_flipper(root, side)
    build_posts(root, plastics)
    plastics.build("DECO_SumoPinballPlastics", parent=root)
    for k, c in enumerate(BUMPERS):
        tint = BUMPER_TINT[k % len(BUMPER_TINT)]
        build_bumper(root, k, c, tint, {RED: RED2, BLUE2: SKY, YEL: YEL2, ORANGE: AMBER}[tint])
    build_guides(root); build_bank(root); build_spinner(root); build_tower(root); build_ramps(root)
    for n, (x, y) in enumerate(LOOSE, 1):
        build_token(root, n, (x, y, 0.0))
    build_art(root); build_lamps(root)
    build_cabinet(root); build_shelf(root); build_head(root)
    build_room(root); build_machines(root)
    for n, p in enumerate(PEOPLE, 1):
        build_person(root, n, *p)
    build_markers(root)
    assert not L._P["new"], "palette untouched"

    bpy.context.view_layer.update()
    per, total = L.stats()
    groups = {}
    for name, tris in per.items():
        g = groups.setdefault(name.split("_")[0], [0, 0])
        g[0] += 1
        g[1] += tris
    arcade = sum(t for n, t in per.items() if "Arcade_" in n or n.startswith(("PERSON_", "LIT_SumoPinballScreen"))
                 or n in ("DECO_SumoPinballGlow_room", "DECO_SumoPinballGlow_carpet", "DECO_SumoPinballGlow_machines"))
    a, b, mid, tang, norm = sling_face(-1)
    report = dict(fbx=OUT_FBX, tris_total=total, tris_table=total - arcade, tris_arcade=arcade, objects=len(per),
                  by_prefix={k: dict(objects=v[0], tris=v[1]) for k, v in sorted(groups.items())}, per_object=per,
                  spawns=[list(s) for s in SPAWNS], rmax=SPAWN_R,
                  plan=dict(half_width=W, front=Y0, arch_from=YA, arch_radius=AR, top=YA + AR, lip=[LIP_W, LIP_H], dome=[DOME_R, DOME_H], bar_reach=BAR_REACH,
                            flipper=dict(pivot=[PIV_X, PIV_Y], length=FL_LEN, radii=[FL_R0, FL_R1], rest_deg=FL_REST, up_deg=FL_UP, swing_deg=FL_UP - FL_REST,
                                         under=FL_Z0, top=FL_Z1, tip_rest=[TIP_X, TIP_Y], tip_up=list(flip_point(1, FL_LEN, FL_UP)[:2])),
                            drain=dict(mouth=2 * TIP_X - 2 * FL_R1, v_from=[PIT_AX, PIT_AY], front=PIT_S, walls_to=PIT_DEEP),
                            outlanes=dict(left=[-W, OUTLANE_X, Y0, OUTLANE_TOP], right=[-OUTLANE_X, W, APRON_TOP, OUTLANE_TOP]), apron_h=APRON_H, lockbar_h=LOCK_H,
                            sling=dict(posts={("L" if s < 0 else "R"): [list(p) for p in SLING_POSTS[s]] for s in (-1, 1)}, band=SLING_BAND, height=SLING_H,
                                       face_L=[list(a), list(b)], kick_L=list(norm)),
                            shooter_lane=dict(rails=[RAIL_IN, RAIL_OUT], top=LANE_TOP, ball=list(BALL), ball_r=BALL_R),
                            bumpers=[list(c) for c in BUMPERS], bumper_r=BUMPER_R, bumper_to_edge=[round(to_open_edge(*c), 2) for c in BUMPERS],
                            guides=dict(x=list(GUIDE_X), y=list(GUIDE_Y)), bank=list(BANK), posts=[list(p) for p in POSTS], spinner=[list(p) for p in SPINNER],
                            tower=list(TOWER), shelf_z=SHELF_Z, body_z=BODY_Z, head_y=HEAD_Y, floor_z=FLOOR_Z, ceiling_z=CEIL_Z, room=list(ROOM),
                            fall_band=list(FALL_BAND), fall_reach=FALL_REACH, open_edge_m=round(sum(math.hypot(q[0] - p[0], q[1] - p[1]) for p, q in zip(OPEN, OPEN[1:])), 1)),
                  bounds={o.name: bounds(o) for o in bpy.data.objects if o.type == "MESH" and o.name.startswith(("ROAD_", "SOLID_", "COL_", "FLIP_", "BRK_"))})
    problems = check(report)
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    if problems:
        json.dump(report, open(OUT_REPORT, "w"), indent=1)
        raise RuntimeError("SumoPinball: " + "; ".join(problems))
    export_fbx(OUT_FBX)
    json.dump(report, open(OUT_REPORT, "w"), indent=1)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
    print("PINBALL TRIS", total, "table", total - arcade, "arcade", arcade, "OBJECTS", len(per))

main()
