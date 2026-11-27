# Sumo's "Dev Pikap" (Map_Sumo_01_dohyo), drawn again from scratch: a giant DJ turntable in a night club.
#
#   blender -b --factory-startup --python ArtSource/Maps/_build/SumoPikap.py
#
# writes Assets/_Game/Art/Arenas/SumoPikap.fbx (its own model: the turntable is no longer the first island of
# SumoArenas.fbx), ArtSource/Maps/SumoPikap.blend and ArtSource/Maps/_build/SumoPikap_report.json. Unity builds the
# scene from the model by itself (PrototypeBuilder.SumoPikap, on the editor's upkeep).
#
# The play shape (Blender XY = Unity XZ turned half round, floor top z = 0, metres; +Y is the deck's back):
#   * the deck: the whole top of the turntable, a rounded rectangle 51 x 42 m, every edge of it a drop;
#   * the platter: a disc of r 18.7 m set flush into the deck, its middle the arena's - it turns (the record and the
#     rim with the strobe dots are looked at, SPIN_; the floor under the wheels is one still collider, the platter
#     being round) and carries whatever stands on it round (SumoPikapRig);
#   * the platter all but touches the deck's front, back and left edges (2.1 m of deck between them, a car's
#     width): three stretches of rim where a shove off the record is a shove off the deck. Between them the deck's
#     two left corners (the strobe lamp and the START pad in the front one, the 45 adapter in the back one) and, on
#     the right, the 11 m wide arm board;
#   * the tonearm: its tower in the back right corner, the arm at rest along the right edge, a rail nobody is
#     shoved through. Every half minute it swings in over the arm board, drops its needle on the record, tracks in
#     to the label and comes back - sweeping whatever is between it and the right edge off the deck (SumoPikapRig);
#   * cover: the spindle in the middle, the strobe lamp, the 45 adapter, the pitch fader's knob, the target light,
#     the cue lever's housing, the arm's rest post; yellow 45 adapters lie about as the loose props;
#   * starts: eight on the record, a ring of r 13 m, each facing in past the spindle the way the record turns.
# Nothing below the deck has a collider and nothing a falling car could meet lies above z -3.4 within 22 m of the
# deck's edge (SumoMode takes a car out 3 m under the floor).
#
# Prefixes as everywhere (PrototypeBuilder.SetupPrefixedObjects): ROAD_/SOLID_ collide, COL_ collide unseen, DECO_ is
# looked at, BRK_ are loose props, MK_ markers. Its own (Unity gives each its part, PrototypeBuilder.SumoPikap):
#   SPIN_   turns with the platter              ARM_    the tonearm (Unity makes its body and colliders)
#   LAMP_   lights the rig colours              SPK_    speaker towers, pumping on the beat (SPKGLOW_ their strips)
#   EQ_     the screen's equalizer bars         CROWD_  the dancers, bobbing in three groups (CROWDGLOW_ their sticks)
#   TILE_   the dance floor's lit tiles         DJ_     the DJ (DJGLOW_ the headphones' lights)
#   LASER_  laser fans                          BEAM_   light cones
# DECO_SumoPikapGlow_* glow (the palette lit by itself). The model is flat: every object right under the ARENA_ root,
# unrotated, its origin where Unity needs a pivot.
# (No mirror ball anywhere: that is the number floor's Disko's, MapPlan 6. Over the deck hangs the centre cluster.)
import sys, os, math, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy, bmesh
from mathutils import Vector
import arena_lib as L
import crowd_lib as CL
from arena_lib import MB, mk, face_dir_deg

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "SumoPikap.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SumoPikap.blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "SumoPikap_report.json")

# ---------------------------------------------------------------- palette: existing cells only
# The shared city palette is full; an unknown colour must be an error, not a cell painted over.
_orig_cell_of = L.cell_of
def _strict_cell_of(hexstr):
    c = _orig_cell_of(hexstr)
    if L._P["new"]:
        raise RuntimeError("colour %s is not a palette cell" % hexstr)
    return c
L.cell_of = _strict_cell_of

# Vinyl: the grooves' shades, the sheen across them (weakest to strongest), the bands between the tracks.
VIN = ("1c1c1e", "18181a", "1f1f24", "18181a")
VIN_HI = ("2b2d33", "3a3c41", "4a4f57", "5a5f66")
VIN_GAP, VIN_FLAT, VIN_EDGE = "3a3c41", "1f1f24", "1c1c1e"
LBL_RED, LBL_DARK, LBL_CREAM = "d91f1f", "a82a22", "f4ecd8"
# Metal: the deck's aluminium, machined faces, chrome (top, side, underside of a round bar).
ALU, ALU2, ALU_D, ALU_DD = "c9cdd2", "b6bdc4", "9aa0a8", "8f979f"
CHROME, STEEL, STEEL_D = "e6e6ea", "7c828a", "5a5f66"
CHROME3 = (CHROME, ALU, ALU_DD)
DARK3 = ("3a3c41", "2a2a2e", "1f1f24")
BLK, BLK2, BLK3, GRAPH, GRAPH2 = "1c1c1e", "1f1f24", "2a2a2e", "3a3c41", "4a4f57"
PLASTIC, PITCH, RUBBER, FLAT_BLK = "3a3d44", "050508", "2e2c2a", "2b2b2b"
WHITE, YEL, RED, RED_HOT = "f2f2ed", "f5cc1a", "d62828", "e61a1a"
PINK, MAGENTA, CYAN, CYAN2, VIOLET, VIOLET2, BLUE, GREEN = "f2268c", "ff2bd6", "22e6ff", "33f2ff", "7a3cff", "b859ff", "4d99ff", "4cf26a"
WARM, WARM2, AMBER = "ffe9a8", "ffe27a", "ff8a1f"
# The club's light: one family - violet into magenta - and amber against it; cyan only in the one odd laser.
NEON = (VIOLET, MAGENTA, VIOLET2, PINK, AMBER, MAGENTA)
# The club: plaster walls, concrete, plywood cabinets, people.
WALL1, WALL2, WALL3, WALL4 = "14123a", "24204f", "1a2e4d", "40335a"
CONC1, CONC2, CONC3 = "232428", "3a3a40", "4a4d55"
WOOD1, WOOD2, WOOD3 = "221e19", "2a231f", "5e3419"
GLASS = "3b4f60"
SKIN = ("c46a45", "f6c9a8", "9c4f32", "c66a3d")
SHIRT = ("2a2a2e", "16223a", "1e2e52", "9e402e", "4a4d55", "24204f", "40335a", "18181a", "2f4468")

UP, DOWN = (0, 0, 1), (0, 0, -1)

# ---------------------------------------------------------------- the plan
SPINDLE_R = 0.42
LABEL_R, RUNOUT_R, LEADIN_R, REC_R = 5.65, 6.85, 16.45, 17.0   # the label, where the grooves begin and end, the edge
PLAT_R = 18.7                                         # the platter's rim (the strobe dots between it and the record)
WELL_R = 18.86                                        # the deck's cut-out round the platter
TRIM_R = 19.16                                        # the bright ring round the well (the LED ring sits on it)
PX0, PX1, PY0, PY1 = -21.0, 30.0, -21.0, 21.0         # the deck
PCORN = 2.4                                           # its corners' radius
LIP_W, LIP_H = 0.55, 0.08                             # the lip along every edge
BODY_Z = -8.6                                         # the underside of the turntable's body
HC = ((PX0 + PX1) / 2, 0.0)                           # the deck's middle: the hall, the podium and the rig centre on it

PIVOT = (28.7, 18.0)                                  # the tonearm's pivot: the tube at rest lies 1.3 m in from the right edge,
                                                      # so a car it pushes there has its middle past the edge
ARM_Z, TUBE_R = 1.0, 0.42                             # the arm tube's axis above the deck, its radius
TUBE_LEN = 23.2                                       # pivot to the bend
HEAD_TURN = 24.0                                      # degrees the head turns in (toward the platter) at the bend
NECK, SHELL = 2.6, 3.4                                # bend to the collar, the headshell beyond it
STYLUS_AT = 5.0                                       # the stylus, from the bend along the head
TAIL = 4.6                                            # the counterweight's end, behind the pivot
TOWER_R = 1.2                                         # the tower's collider
DROP_R, END_R = 16.3, 7.0                             # where the needle comes down on the record, where it lifts

STYLUS_UV = (TUBE_LEN + STYLUS_AT * math.cos(math.radians(HEAD_TURN)), STYLUS_AT * math.sin(math.radians(HEAD_TURN)))
HEAD_UV = (TUBE_LEN + (NECK + SHELL) * math.cos(math.radians(HEAD_TURN)), (NECK + SHELL) * math.sin(math.radians(HEAD_TURN)))
EFF_LEN = math.hypot(*STYLUS_UV)                      # pivot to stylus
PIVOT_D = math.hypot(*PIVOT)                          # pivot to spindle

def _swing_to(r):
    """Degrees the arm has swung in from its rest (the tube along the right edge) with the stylus r from the spindle."""
    at_pivot = math.degrees(math.acos((EFF_LEN ** 2 + PIVOT_D ** 2 - r * r) / (2 * EFF_LEN * PIVOT_D)))
    to_spindle = math.degrees(math.atan2(-PIVOT[1], -PIVOT[0])) % 360.0
    rest = 270.0 - math.degrees(math.atan2(STYLUS_UV[1], STYLUS_UV[0]))       # where the stylus is seen from the pivot at rest
    return rest - (to_spindle + at_pivot)

SWING_DROP, SWING_END = _swing_to(DROP_R), _swing_to(END_R)
ARM_REACH = math.hypot(*HEAD_UV) + 0.6                # nothing taller than the tube's underside within this of the pivot

def arm_point(u, v, swing=0.0, z=0.0):
    """A point of the arm: u from the pivot along the tube, v in toward the platter, the arm swung in by swing degrees."""
    a = math.radians(270.0 - swing)
    return (PIVOT[0] + u * math.cos(a) + v * math.sin(a), PIVOT[1] + u * math.sin(a) - v * math.cos(a), z)

SPAWN_R = 13.0
HALL_R = 74.0                                         # the hall: an octagon, this to its corners
HALL_AP = HALL_R * math.cos(math.pi / 8)              # and this to its walls
FLOOR_Z, GALLERY_Z, STAGE_Z, CEIL_Z = -40.0, -6.0, -3.6, 30.0
GALLERY_IN = 54.0                                     # the gallery's inner edge (to its sides' middles)
TRUSS_R, TRUSS_Z = 38.0, 21.0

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

def shade3(nz, cols):
    """A round bar's colour by which way a face of it looks: (top, side, underside)."""
    return cols[0] if nz > 0.4 else (cols[2] if nz < -0.4 else cols[1])

def fbox(mb, F, x0, x1, y0, y1, z0, z1, col, top=None, skip=(), bottom=None):
    """A box in a frame; skip: "top", "bottom", "+x", "-x", "+y", "-y"."""
    c = F((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    def q(pts, colour):
        mb.face([F(*p) for p in pts], colour, away=c)
    if "top" not in skip:
        q([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col)
    if "bottom" not in skip:
        q([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], bottom or col)
    if "+x" not in skip:
        q([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], col)
    if "-x" not in skip:
        q([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], col)
    if "+y" not in skip:
        q([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], col)
    if "-y" not in skip:
        q([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], col)

def quad(mb, F, pts, col, hint):
    """One face given in a frame, looking along hint (a direction in the frame)."""
    mb.face([F(*p) for p in pts], col, hint=F.d(*hint))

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
    return pts

def ngon(r, n, a0=0.0, c=(0.0, 0.0)):
    return [(c[0] + r * math.cos(math.radians(a0 + 360.0 * i / n)), c[1] + r * math.sin(math.radians(a0 + 360.0 * i / n))) for i in range(n)]

def prism(mb, F, poly, z0, z1, col, top=None, bevel=0.0, bevel_col=None, bottom=None, cap=True):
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
    if cap:
        mb.face([F(p[0], p[1], z1) for p in inner], top or col, hint=UP)
    if bottom:
        mb.face([F(p[0], p[1], z0) for p in poly], bottom, hint=DOWN)

def cbox(mb, F, x0, x1, y0, y1, z0, z1, col, top=None, bevel=0.06, corner=0.0, bevel_col=None, bottom=None):
    """A box with its top edge bevelled (and its upright edges rounded by corner)."""
    prism(mb, F, rrect(x0, x1, y0, y1, corner), z0, z1, col, top=top, bevel=bevel, bevel_col=bevel_col, bottom=bottom)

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

def chevron(mb, F, x, y, size, t, z, col, way=1.0):
    """A V pointing along +x of the frame (way 1) or -x (way -1), its point at x."""
    for sg in (1.0, -1.0):
        mb.face([F(x, y, z), F(x - way * t, y, z), F(x - way * (size + t), y + sg * size, z), F(x - way * size, y + sg * size, z)], col, hint=UP)

def lace(mb, p0, p1, r, col, trim=0.14, n=3):
    """A thin brace from p0 to p1, its ends pulled in so braces meeting at a node share no plane there."""
    a, b = V(p0), V(p1)
    if (b - a).length < 2.5 * trim:
        return
    d = (b - a).normalized() * trim
    tube(mb, tuple(a + d), tuple(b - d), r, r, n, [col])

def truss(mb, p0, p1, size, bay, chord, col, col2=None):
    """A three-chord truss from p0 to p1: one chord on top, two below, laced on all three sides every bay."""
    a, b = V(p0), V(p1)
    d = b - a
    length = d.length
    if length < 1e-6:
        return
    d.normalize()
    up = V((0, 0, 1)) if abs(d.z) < 0.9 else V((1, 0, 0))
    s = d.cross(up).normalized()
    t = s.cross(d).normalized()
    offs = [t * (size * 0.58), -t * (size * 0.29) + s * (size * 0.5), -t * (size * 0.29) - s * (size * 0.5)]
    for o in offs:
        tube(mb, tuple(a + o), tuple(b + o), chord, chord, 4, [col])
    n = max(1, int(round(length / bay)))
    for i in range(n):
        f0, f1 = a + d * (length * i / n), a + d * (length * (i + 1) / n)
        for k in range(3):
            o0, o1 = offs[k], offs[(k + 1) % 3]
            if (i + k) % 2 == 0:
                lace(mb, tuple(f0 + o0), tuple(f1 + o1), chord * 0.55, col2 or col)
            else:
                lace(mb, tuple(f0 + o1), tuple(f1 + o0), chord * 0.55, col2 or col)

# ================================================================ the deck's outline
def build_outline():
    """Points round the deck's edge, anticlockwise, each with the outward normal there: the straight runs stepped by
    2.4 degrees as seen from the platter's middle (so the well's rim, cut at the same bearings, is round), the
    corners in eight."""
    xi0, xi1, yi0, yi1 = PX0 + PCORN, PX1 - PCORN, PY0 + PCORN, PY1 - PCORN
    pts = []
    def straight(a, b, normal):
        ta, tb = math.atan2(a[1], a[0]), math.atan2(b[1], b[0])
        dt = (tb - ta) % (2 * math.pi)
        k = max(1, int(math.ceil(math.degrees(dt) / 2.4)))
        ex, ey = b[0] - a[0], b[1] - a[1]
        for i in range(k):
            t = ta + dt * i / k
            c, s = math.cos(t), math.sin(t)
            q = (a[0] * ey - a[1] * ex) / (c * ey - s * ex)
            pts.append((c * q, s * q, normal[0], normal[1]))
    def corner(cx, cy, a0):
        for i in range(8):
            a = math.radians(a0 + 90.0 * i / 8)
            pts.append((cx + PCORN * math.cos(a), cy + PCORN * math.sin(a), math.cos(a), math.sin(a)))
    straight((xi0, PY0), (xi1, PY0), (0, -1)); corner(xi1, yi0, -90.0)
    straight((PX1, yi0), (PX1, yi1), (1, 0)); corner(xi1, yi1, 0.0)
    straight((xi1, PY1), (xi0, PY1), (0, 1)); corner(xi0, yi1, 90.0)
    straight((PX0, yi1), (PX0, yi0), (-1, 0)); corner(xi0, yi0, 180.0)
    return pts

OUT = build_outline()
OUT_ANG = [math.degrees(math.atan2(o[1], o[0])) % 360.0 for o in OUT]
_first = min(range(len(OUT)), key=lambda j: OUT_ANG[j])
OUT = OUT[_first:] + OUT[:_first]                       # from bearing 0 on, so the bearings only grow
OUT_ANG = OUT_ANG[_first:] + OUT_ANG[:_first]
WELL_ANG = OUT_ANG + [OUT_ANG[0] + 360.0]               # the well's rim, cut where the outline's points are

def edge_point(o, w, z=0.0):
    """In from the outline's point o by w."""
    return (o[0] - o[2] * w, o[1] - o[3] * w, z)

def edge_pairs():
    n = len(OUT)
    return [(OUT[j], OUT[(j + 1) % n]) for j in range(n)]

RAIL_Y0, RAIL_Y1 = -12.5, 16.2                          # the right edge's stretch the arm guards at rest

# ================================================================ the deck (still)
def build_plinth(root):
    """The deck's top plate: aluminium from the bright ring round the well out to the edge."""
    mb = MB()
    for j, (a, b) in enumerate(edge_pairs()):
        ta, tb = WELL_ANG[j], WELL_ANG[j + 1]
        mb.face([pol(WELL_R, ta), pol(TRIM_R, ta), pol(TRIM_R, tb), pol(WELL_R, tb)], CHROME, hint=UP)
        mb.face([pol(TRIM_R, ta), (a[0], a[1], 0.0), (b[0], b[1], 0.0), pol(TRIM_R, tb)], ALU, hint=UP)
    return mb.build("ROAD_SumoPikapPlinth", parent=root)

def build_lip(root):
    """The lip along every edge: a rubber kerb 8 cm high, its step facing the deck, sloping down to the edge."""
    mb = MB()
    for (a, b) in edge_pairs():
        inward = (-(a[2] + b[2]) / 2, -(a[3] + b[3]) / 2, 0.0)
        mb.face([edge_point(a, LIP_W), edge_point(b, LIP_W), edge_point(b, LIP_W, LIP_H), edge_point(a, LIP_W, LIP_H)], BLK, hint=inward)
        mb.face([edge_point(a, LIP_W, LIP_H), edge_point(b, LIP_W, LIP_H), edge_point(b, 0.3, LIP_H), edge_point(a, 0.3, LIP_H)], RUBBER, hint=UP)
        mb.face([edge_point(a, 0.3, LIP_H), edge_point(b, 0.3, LIP_H), edge_point(b, 0.0), edge_point(a, 0.0)], RUBBER, hint=UP)
    return mb.build("SOLID_SumoPikapLip", parent=root)

def build_edge_lights(root):
    """Lights set into the deck just inside the lip (+0.05, the glowing rung): pink where the platter all but touches
    the edge, cyan elsewhere; the stretch the arm guards is the rig's to colour (LAMP_)."""
    glow, rail = MB(), MB()
    for j, (a, b) in enumerate(edge_pairs()):
        if j % 2:
            continue
        mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        on_rail = abs(a[0] - PX1) < 1e-6 and abs(b[0] - PX1) < 1e-6 and RAIL_Y0 <= my <= RAIL_Y1
        if on_rail:
            rail.face([edge_point(a, 0.60, 0.05), edge_point(b, 0.60, 0.05), edge_point(b, 0.88, 0.05), edge_point(a, 0.88, 0.05)], WHITE, hint=UP)
        else:
            col = PINK if math.hypot(mx, my) < WELL_R + 4.2 else VIOLET2
            glow.face([edge_point(a, 0.60, 0.05), edge_point(b, 0.60, 0.05), edge_point(b, 0.76, 0.05), edge_point(a, 0.76, 0.05)], col, hint=UP)
    return glow.build("DECO_SumoPikapGlow_edge", parent=root), rail.build("LAMP_SumoPikapRail", parent=root)

def build_well(root):
    """The gap between the platter and the deck: the deck's inner wall, the dark floor of the well under it."""
    mb = MB()
    for j in range(len(OUT)):
        ta, tb = WELL_ANG[j], WELL_ANG[j + 1]
        mb.face([pol(WELL_R, ta), pol(WELL_R, tb), pol(WELL_R, tb, -0.8), pol(WELL_R, ta, -0.8)], BLK, hint=rhat((ta + tb) / 2, -1.0))
    flat_ring(mb, PLAT_R - 0.5, WELL_R, WELL_ANG, PITCH, -0.8)
    disc(mb, 0.55, 12, BLK, -0.012)                       # under the spindle's foot
    return mb.build("DECO_SumoPikapWell", parent=root)

def build_platter_floor(root):
    """What the wheels stand on over the platter: one still disc (the platter is round, so a turning one would be
    the same floor), 4 mm under the record's face and a hand's width under the deck's inner edge."""
    mb = MB()
    radii = [0.0, 5.0, 10.0, 15.0, WELL_R + 0.05]
    for k in range(len(radii) - 1):
        flat_ring(mb, radii[k], radii[k + 1], WELL_ANG, BLK, -0.004)
    return mb.build("COL_SumoPikapPlatter", parent=root)

def build_body(root):
    """The turntable's body under the deck (no colliders): the aluminium top shell, a dark groove with a light in it,
    the heavy base, four rubber feet, the back panel's sockets and cables."""
    mb, glow = MB(), MB()
    prof = [(0.0, 0.0), (0.0, -1.7), (0.2, -1.7), (0.2, -2.0), (0.0, -2.0), (0.0, BODY_Z)]
    cols = [ALU, ALU_DD, BLK, BLK3, BLK2]
    for j, (a, b) in enumerate(edge_pairs()):
        out = ((a[2] + b[2]) / 2, (a[3] + b[3]) / 2, 0.0)
        for s in range(5):
            (w0, z0), (w1, z1) = prof[s], prof[s + 1]
            hint = out if abs(w1 - w0) < 1e-9 else (DOWN if s == 1 else UP)
            mb.face([edge_point(a, w0, z0), edge_point(b, w0, z0), edge_point(b, w1, z1), edge_point(a, w1, z1)], cols[s], hint=hint)
        if j % 2 == 0:                                    # the light in the groove, 3 cm proud of its wall
            col = MAGENTA if abs(out[1]) > abs(out[0]) else AMBER
            glow.face([edge_point(a, 0.17, -1.79), edge_point(b, 0.17, -1.79), edge_point(b, 0.17, -1.91), edge_point(a, 0.17, -1.91)], col, hint=out)
    mb.face([edge_point(o, 0.0, BODY_Z) for o in OUT], BLK, hint=DOWN)
    # The feet: rubber insulators with a chrome collar.
    for (fx, fy) in ((PX0 + 6.5, PY0 + 6.0), (PX1 - 6.5, PY0 + 6.0), (PX1 - 6.5, PY1 - 6.0), (PX0 + 6.5, PY1 - 6.0)):
        revolve(mb, [(0.0, -11.0), (3.0, -11.0), (3.2, -10.8), (3.2, -9.6), (3.35, -9.5), (3.35, -9.1), (3.0, -8.9), (3.0, BODY_Z)], 20,
                [RUBBER, RUBBER, RUBBER, CHROME, CHROME, ALU_D, BLK], c=(fx, fy))
    # The back panel (y = PY1, well under the deck): a rating plate, the hinges' sockets, the leads' plugs.
    B = Fr(0.0, PY1, 0.0, 180.0)                          # x runs along the wall leftward, -y is out of it
    def plate(x0, x1, z0, z1, col, proud=0.05):
        quad(mb, B, [(x0, -proud, z0), (x1, -proud, z0), (x1, -proud, z1), (x0, -proud, z1)], col, (0, -1, 0))
    plate(-3.5, 3.5, -5.2, -3.6, ALU_D)
    for i in range(4):
        plate(-3.0, 3.0 - 1.1 * (i % 2) - 0.6 * (i // 2), -4.05 - 0.27 * i, -3.93 - 0.27 * i, GRAPH, 0.08)
    for hx in (-19.0, 11.0):
        plate(hx - 2.0, hx + 2.0, -1.45, -0.45, BLK, 0.03)
        plate(hx - 1.5, hx + 1.5, -1.2, -0.7, STEEL_D, 0.06)
    # The leads: two phono plugs and the mains, out of the back and down to the club's floor.
    leads = ((9.0, RED, BLK2, (11.0, 28.0)), (10.4, WHITE, BLK2, (4.0, 30.0)), (21.0, BLK3, BLK2, (26.0, 26.5)))
    for (lx, plug, cable, (ex, ey)) in leads:
        tube(mb, (lx, PY1 - 0.05, -5.6), (lx, PY1 + 0.9, -5.6), 0.32, 0.32, 8, [plug], cap1=plug)
        tube(mb, (lx, PY1 + 0.9, -5.6), (lx, PY1 + 1.5, -5.6), 0.2, 0.2, 6, [GRAPH])
        path = [(lx, PY1 + 1.45, -5.6), (lx, PY1 + 3.4, -7.4), ((lx + ex) / 2, PY1 + 4.6, -16.0), (ex, ey - 1.5, -31.0), (ex, ey, FLOOR_Z + 0.2)]
        for p, q in zip(path, path[1:]):
            tube(mb, p, q, 0.17, 0.17, 5, [cable])
    # The maker's badge on the front.
    Fw = Fr(0.0, PY0, 0.0, 0.0)
    quad(mb, Fw, [(-3.2, -0.05, -1.3), (3.2, -0.05, -1.3), (3.2, -0.05, -0.5), (-3.2, -0.05, -0.5)], GRAPH, (0, -1, 0))
    x = -2.7
    for w in (1.3, 0.45, 0.9, 0.45, 1.5):
        quad(mb, Fw, [(x, -0.08, -1.08), (x + w, -0.08, -1.08), (x + w, -0.08, -0.72), (x, -0.08, -0.72)], CHROME, (0, -1, 0))
        x += w + 0.2
    return mb.build("DECO_SumoPikapBody", parent=root), glow.build("DECO_SumoPikapGlow_body", parent=root)

# ================================================================ the record and the platter (they turn)
def record_bands():
    """The record's rings from the run-out to the lead-in: (r0, r1, a band between two tracks or not)."""
    out = []
    r = RUNOUT_R
    for g in (9.0, 11.2, 13.1, 14.9, LEADIN_R):
        k = max(1, int(round((g - r) / 0.37)))
        for i in range(k):
            out.append((r + (g - r) * i / k, r + (g - r) * (i + 1) / k, False))
        r = g
        if g < LEADIN_R:
            out.append((g, g + 0.2, True))
            r = g + 0.2
    return out

def build_record(root):
    """The record (SPIN_: looked at only, turned by the rig about its middle): the label and its print, the dead
    wax, five tracks of grooves with the sheen a spinning record shows drawn into them (so it is seen to turn), the
    lead-in and the raised bead at its edge."""
    mb = MB()
    N = 96
    angs = lin(0.0, 360.0, N)
    def sheen(i):
        x = ((angs[i] + angs[i + 1]) / 2 - 35.0) % 180.0
        return max(0.0, 1.0 - min(x, 180.0 - x) / 22.0)
    flat_ring(mb, SPINDLE_R, 1.3, angs, LBL_CREAM, 0.0)
    flat_ring(mb, 1.3, 4.9, angs, LBL_RED, 0.0)
    flat_ring(mb, 4.9, 5.2, angs, LBL_DARK, 0.0)
    flat_ring(mb, 5.2, LABEL_R, angs, LBL_CREAM, 0.0)
    flat_ring(mb, LABEL_R, 6.25, angs, lambda i: VIN_HI[1] if sheen(i) > 0.55 else VIN_FLAT, 0.0)
    flat_ring(mb, 6.25, 6.4, angs, VIN_GAP, 0.0)
    flat_ring(mb, 6.4, RUNOUT_R, angs, lambda i: VIN_HI[1] if sheen(i) > 0.55 else VIN_FLAT, 0.0)
    for k, (r0, r1, gap) in enumerate(record_bands()):
        def col(i, k=k, gap=gap):
            h = sheen(i)
            if gap:
                return VIN_HI[3] if h > 0.45 else VIN_GAP
            h -= 0.14 * (k % 2)                            # streaky: the grooves do not all catch the light alike
            return VIN[k % 4] if h <= 0.03 else VIN_HI[min(3, int(h * 4.0))]
        flat_ring(mb, r0, r1, angs, col, 0.0)
    flat_ring(mb, LEADIN_R, 16.8, angs, lambda i: VIN_HI[2] if sheen(i) > 0.5 else (VIN_HI[0] if sheen(i) > 0.0 else VIN_FLAT), 0.0)
    revolve(mb, [(REC_R, -0.03), (REC_R, 0.0), (16.9, 0.03), (16.8, 0.0)], N, [VIN_EDGE, VIN_EDGE, VIN_FLAT])
    # The label's print: paint (+0.015) and what lies on it (+0.03).
    zp, zd = 0.015, 0.03
    def arc(r0, r1, a0, a1, col, n=None):
        flat_ring(mb, r0, r1, lin(a0, a1, n or max(1, int(abs(a1 - a0) / 9.0))), col, zp)
    quad(mb, ID, [(-1.75, 2.25, zp), (1.75, 2.25, zp), (1.75, 3.0, zp), (-1.75, 3.0, zp)], YEL, UP)            # a car: its body,
    quad(mb, ID, [(-0.95, 3.0, zp), (0.75, 3.0, zp), (0.45, 3.6, zp), (-0.6, 3.6, zp)], YEL, UP)               # its cabin,
    quad(mb, ID, [(-0.5, 3.08, zd), (0.38, 3.08, zd), (0.22, 3.48, zd), (-0.38, 3.48, zd)], LBL_CREAM, UP)     # its window,
    for wx in (-1.05, 1.05):
        disc(mb, 0.4, 8, BLK, zd, c=(wx, 2.25), a0=22.5)                                                        # its wheels
    arc(1.75, 2.0, 205.0, 335.0, WHITE)
    arc(2.35, 2.52, 222.0, 318.0, WHITE)
    arc(2.85, 2.98, 232.0, 308.0, LBL_CREAM)
    arc(3.5, 3.85, 200.0, 255.0, WHITE)
    arc(3.5, 3.85, 268.0, 340.0, WHITE)
    for a in list(range(12, 80, 6)) + list(range(100, 170, 6)):
        arc(4.3, 4.48, float(a), a + 3.4, LBL_CREAM, n=1)
    quad(mb, ID, [(-3.9, -0.35, zp), (-2.9, -0.35, zp), (-2.9, 0.35, zp), (-3.9, 0.35, zp)], BLK, UP)
    return mb.build("SPIN_SumoPikapRecord", parent=root)

def build_platter(root):
    """The platter's rim round the record (SPIN_): a machined shelf, four rows of strobe dots stepping down from it
    (each row its own level, 14 mm under the last: no two share a plane), its side going down into the well."""
    mb = MB()
    N = 96
    flat_ring(mb, REC_R, 17.45, lin(0.0, 360.0, N), ALU_D, -0.03)
    rows = ((17.45, 17.76, 84), (17.76, 18.07, 88), (18.07, 18.38, 92), (18.38, PLAT_R, 96))
    for k, (r0, r1, dots) in enumerate(rows):
        z = -0.036 - 0.014 * k
        a = lin(0.0, 360.0, 2 * dots)
        for i in range(2 * dots):
            mb.face([pol(r0, a[i], z), pol(r1, a[i], z), pol(r1, a[i + 1], z), pol(r0, a[i + 1], z)], BLK2 if i % 2 == 0 else CHROME, hint=UP)
    revolve(mb, [(PLAT_R, -0.8), (PLAT_R, -0.078)], N, [ALU_DD])
    return mb.build("SPIN_SumoPikapPlatter", parent=root)

def build_spindle(root):
    mb = MB()
    revolve(mb, [(SPINDLE_R, 0.0), (SPINDLE_R, 0.72), (0.34, 0.86), (0.18, 0.94), (0.0, 0.96)], 12, [CHROME, ALU, CHROME, ALU])
    return mb.build("SOLID_SumoPikapSpindle", parent=root)

# ================================================================ the deck's furniture
STROBE = (-18.3, -18.3)
ADAPTER = (-17.0, 17.0)
KNOB = (23.2, -2.0)
TARGET = (13.2, -18.2)
REST_POST = arm_point(9.0, 0.0)[:2]
CUE = (PIVOT[0] + 4.6 * math.cos(math.radians(197.0)), PIVOT[1] + 4.6 * math.sin(math.radians(197.0)))
PADS = (("start", -16.6, -12.0, -20.1, -16.9, 0.14), ("33", -11.2, -9.2, -20.1, -18.95, 0.1), ("45", -8.6, -6.8, -20.1, -19.2, 0.1))

def build_strobe(root):
    """The strobe lamp in the front left corner: a pillar with the power dial on top, its red window on the platter."""
    mb, glow = MB(), MB()
    prof = [(1.34, 0.0), (1.34, 0.1), (1.22, 0.2), (1.22, 1.5), (1.12, 1.62), (0.9, 1.62), (0.9, 1.98), (0.8, 2.08), (0.0, 2.08)]
    def col(k, i):
        if k == 5:
            return BLK2 if i % 2 == 0 else BLK3                # the dial's knurled side
        return (ALU_DD, ALU_D, ALU, CHROME, ALU2, None, GRAPH, GRAPH)[k]
    revolve(mb, prof, 20, col, c=STROBE)
    F = Fr(STROBE[0], STROBE[1], 0.0, 45.0)                   # x toward the platter's middle
    quad(mb, F, [(0.2, -0.05, 2.095), (0.74, -0.05, 2.095), (0.74, 0.05, 2.095), (0.2, 0.05, 2.095)], WHITE, UP)
    revolve(glow, [(1.24, 0.55), (1.24, 1.2)], 5, [RED_HOT], c=STROBE, a0=20.0, sweep=50.0)
    quad(glow, F, [(0.95, -0.07, 1.635), (1.07, -0.07, 1.635), (1.07, 0.07, 1.635), (0.95, 0.07, 1.635)], RED_HOT, UP)
    return mb.build("SOLID_SumoPikapStrobe", parent=root), glow.build("DECO_SumoPikapGlow_strobe", parent=root)

def build_pads(root):
    """START-STOP and the two speed pads along the front edge: low, bevelled, a car bumps over them. Their lights
    are the rig's (LAMP_)."""
    mb = MB()
    lamps = []
    for name, x0, x1, y0, y1, h in PADS:
        cbox(mb, ID, x0, x1, y0, y1, 0.0, h, PLASTIC, top=GRAPH, bevel=0.05, corner=0.25, bevel_col=GRAPH2)
    def on_pad(n, pts, col, target=None, z=0.015):
        """A mark on pad n's top, said from the pad's front left corner."""
        _, x0, _, y0, _, h = PADS[n]
        (target or mb).face([(x0 + px, y0 + py, h + z) for px, py in pts], col, hint=UP)
    def bar(n, x0, x1, y0, y1, col, target=None, z=0.015):
        on_pad(n, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], col, target, z)
    # START-STOP: a play mark and a pause mark, a rule, two words' worth of bars.
    on_pad(0, [(0.85, 0.38), (1.65, 0.8), (0.85, 1.22)], WHITE)
    for bx in (2.65, 3.15):
        bar(0, bx, bx + 0.28, 0.38, 1.22, WHITE)
    bar(0, 0.5, 4.1, 1.5, 1.57, ALU_D)
    bar(0, 0.6, 2.2, 1.95, 2.2, ALU)
    bar(0, 2.7, 4.0, 1.95, 2.2, ALU)
    bar(1, 0.6, 1.4, 0.25, 0.45, ALU)                     # 33: one bar; 45: two
    for bx in (0.25, 0.9):
        bar(2, bx, bx + 0.45, 0.2, 0.38, ALU)
    solid = mb.build("SOLID_SumoPikapPads", parent=root)
    for n, name, (x0, x1, y0, y1) in ((0, "StartLed", (0.5, 4.1, 2.68, 2.9)), (1, "Led33", (0.4, 1.6, 0.78, 0.94)), (2, "Led45", (0.3, 1.5, 0.6, 0.74))):
        lamp = MB()
        bar(n, x0, x1, y0, y1, WHITE, lamp, 0.05)
        lamps.append(lamp.build("LAMP_SumoPikap" + name, parent=root))
    return solid, lamps

def build_adapter(root):
    """The 45 adapter in the back left corner: a chrome puck a car is shoved into, not over."""
    mb = MB()
    prof = [(2.3, 0.0), (2.3, 0.12), (2.24, 0.18), (2.24, 0.98), (2.3, 1.04), (2.3, 1.12), (2.16, 1.26), (0.78, 1.26), (0.62, 1.1), (0.62, 0.35), (0.0, 0.35)]
    def col(k, i):
        if k == 2:
            return ALU if i % 2 == 0 else ALU2                 # its knurled waist
        return (ALU_DD, ALU_D, None, CHROME, CHROME, ALU, CHROME, ALU_D, GRAPH, BLK)[k]
    revolve(mb, prof, 24, col, c=ADAPTER)
    flat_ring(mb, 1.34, 1.42, lin(0.0, 360.0, 24), ALU_DD, 1.275, c=ADAPTER)
    return mb.build("SOLID_SumoPikapAdapter", parent=root)

def build_pitch(root):
    """The pitch fader's knob on the arm board: low and wide, under the arm's sweep; its lamp is the rig's."""
    mb = MB()
    x, y = KNOB
    cbox(mb, ID, x - 1.2, x + 1.2, y - 0.65, y + 0.65, 0.0, 0.45, BLK3, top=GRAPH, bevel=0.07, corner=0.18, bevel_col=GRAPH2)
    for dy, col in ((-0.38, BLK2), (0.0, WHITE), (0.38, BLK2)):
        fbox(mb, ID, x - 0.9, x + 0.9, y + dy - 0.05, y + dy + 0.05, 0.45, 0.5, col, skip=("bottom",))
    lamp = MB()
    quad(lamp, ID, [(22.45, -0.2, 0.05), (22.8, -0.2, 0.05), (22.8, 0.15, 0.05), (22.45, 0.15, 0.05)], WHITE, UP)
    return mb.build("SOLID_SumoPikapPitchKnob", parent=root), lamp.build("LAMP_SumoPikapPitchLed", parent=root)

def build_target(root, drop):
    """The target light on the front ledge: a pop-up lamp looking at where the needle comes down."""
    mb, lamp = MB(), MB()
    prof = [(0.62, 0.0), (0.62, 0.12), (0.5, 0.2), (0.5, 1.2), (0.58, 1.26), (0.58, 1.6), (0.46, 1.72), (0.0, 1.72)]
    revolve(mb, prof, 12, [ALU_DD, ALU_D, CHROME, ALU, ALU2, CHROME, ALU], c=TARGET, a0=15.0)
    toward = math.degrees(math.atan2(drop[1] - TARGET[1], drop[0] - TARGET[0]))
    revolve(lamp, [(0.6, 1.32), (0.6, 1.54)], 3, [WHITE], c=TARGET, a0=toward - 27.0, sweep=54.0)
    return mb.build("SOLID_SumoPikapTarget", parent=root), lamp.build("LAMP_SumoPikapTargetLens", parent=root)

def build_arm_base(root):
    """What the tonearm stands on and rests in: the base ring under its bearing, the rest post under the tube (both
    lower than the arm's underside), and the tower's collider - fixed, so the bots' map has it."""
    mb = MB()
    revolve(mb, [(1.3, 0.0), (1.3, 0.2), (1.2, 0.3), (0.0, 0.3)], 20, [GRAPH, GRAPH2, ALU_DD], c=PIVOT)
    revolve(mb, [(0.5, 0.0), (0.5, 0.08), (0.34, 0.14), (0.34, 0.38), (0.44, 0.44), (0.44, 0.5), (0.0, 0.5)], 10,
            [ALU_DD, ALU_D, CHROME, ALU, BLK, BLK2], c=REST_POST)
    col = MB()
    prism(col, Fr(PIVOT[0], PIVOT[1]), ngon(TOWER_R, 12, 15.0), 0.0, 1.9, BLK)
    return mb.build("SOLID_SumoPikapArmBase", parent=root), col.build("COL_SumoPikapArmTower", parent=root)

def build_cue(root):
    """The cue lever's housing behind the arm's sweep, the anti-skate dial on it."""
    mb = MB()
    F = Fr(CUE[0], CUE[1], 0.0, 0.0)
    cbox(mb, F, -1.2, 1.2, -0.75, 0.75, 0.0, 0.5, ALU, top=ALU2, bevel=0.06, corner=0.15, bevel_col=CHROME)
    quad(mb, F, [(-0.05, -0.08, 0.515), (0.95, -0.08, 0.515), (0.95, 0.08, 0.515), (-0.05, 0.08, 0.515)], BLK, UP)
    beam(mb, F(0.35, 0.0, 0.5), F(0.75, 0.0, 1.2), 0.12, 0.12, CHROME, cap0=False)
    tube(mb, F(0.74, 0.0, 1.14), F(0.84, 0.0, 1.44), 0.17, 0.17, 8, [BLK2], cap0=BLK2, cap1=BLK3)
    def knurl(k, i):
        return (BLK2 if i % 2 == 0 else BLK3) if k == 0 else GRAPH
    revolve(mb, [(0.36, 0.5), (0.36, 0.74), (0.3, 0.8), (0.0, 0.8)], 12, knurl, c=F(-0.65, 0.0)[:2])
    quad(mb, Fr(F(-0.65, 0.0)[0], F(-0.65, 0.0)[1], 0.0, 135.0), [(0.05, -0.03, 0.815), (0.27, -0.03, 0.815), (0.27, 0.03, 0.815), (0.05, 0.03, 0.815)], WHITE, UP)
    return mb.build("SOLID_SumoPikapCue", parent=root)

def build_deck_lamps(root):
    """The rig's lights on the deck (+0.05): the LED ring round the platter in three groups (lit in turn, they run
    the way the record turns) and the chevrons on the arm board, pointing at the edge the arm sweeps to."""
    out = []
    groups = [MB(), MB(), MB()]
    for i in range(120):
        a = 3.0 * i
        flat_ring(groups[i % 3], 18.93, 19.11, [a + 0.7, a + 2.3], WHITE, 0.05)
    for g, tag in zip(groups, "abc"):
        out.append(g.build("LAMP_SumoPikapChase_" + tag, parent=root))
    wedge = MB()
    for y in (12.0, 8.0, 4.0, 0.0, -4.0, -8.0):
        chevron(wedge, ID, PIVOT[0] - 0.9, y, 0.8, 0.3, 0.05, WHITE)
    out.append(wedge.build("LAMP_SumoPikapWedge", parent=root))
    return out

def build_marks(root):
    """Paint (+0.015) and decals (+0.03) on the deck: never two pieces of one rung over each other."""
    paint, decal = MB(), MB()
    zp, zd = 0.015, 0.03
    def bar(x0, x1, y0, y1, col, target=paint, z=zp):
        quad(target, ID, [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], col, UP)
    # The arm board's seam.
    bar(19.62, 19.68, PY0 + 0.7, PY1 - 0.7, ALU_DD)
    # The pitch fader: its slot, its scale, its frame, the mark at its middle.
    bar(KNOB[0] - 0.15, KNOB[0] + 0.15, KNOB[1] - 6.5, KNOB[1] + 6.5, BLK)
    for t in range(-8, 9):
        y = KNOB[1] + 0.75 * t
        bar(KNOB[0] + 0.55, KNOB[0] + (1.35 if t % 4 == 0 else 1.05), y - 0.035, y + 0.035, GRAPH)
    fx0, fx1, fy0, fy1 = KNOB[0] - 1.5, KNOB[0] + 1.7, KNOB[1] - 7.1, KNOB[1] + 7.1
    bar(fx0, fx1, fy0, fy0 + 0.05, ALU_DD); bar(fx0, fx1, fy1 - 0.05, fy1, ALU_DD)
    bar(fx0, fx0 + 0.05, fy0 + 0.05, fy1 - 0.05, ALU_DD); bar(fx1 - 0.05, fx1, fy0 + 0.05, fy1 - 0.05, ALU_DD)
    paint.face([(KNOB[0] - 1.3, KNOB[1] + 0.95, zp), (KNOB[0] - 0.95, KNOB[1] + 1.15, zp), (KNOB[0] - 1.3, KNOB[1] + 1.35, zp)], GREEN, hint=UP)
    # The tonearm's scale round its base.
    for i in range(11):
        F = Fr(PIVOT[0], PIVOT[1], 0.0, 185.0 + 5.0 * i)
        quad(paint, F, [(2.15, -0.03, zp), (2.6 if i % 5 == 0 else 2.42, -0.03, zp), (2.6 if i % 5 == 0 else 2.42, 0.03, zp), (2.15, 0.03, zp)], GRAPH, UP)
    # The maker's bars in the front right corner, one of them pink.
    x = 22.0
    for i, w in enumerate((1.2, 0.5, 0.9, 0.5, 1.4)):
        bar(x, x + w, PY0 + 1.25, PY0 + 1.62, PINK if i == 3 else ALU_DD)
        x += w + 0.25
    # The dish the 45 adapter sits in.
    flat_ring(paint, 2.46, 2.62, lin(0.0, 360.0, 24), ALU_DD, zp, c=ADAPTER)
    # A fine frame round the START pad, and the dust cover's two hinge sockets along the back edge (each a dark slot
    # with its pin, a rung higher).
    px0, px1, py0, py1 = PADS[0][1] - 0.25, PADS[0][2] + 0.3, PY0 + 0.8, PADS[0][4] + 0.3
    bar(px0, px1, py1 - 0.05, py1, ALU_DD)
    bar(px0, px0 + 0.05, py0, py1 - 0.05, ALU_DD)
    bar(px1 - 0.05, px1, py0, py1 - 0.05, ALU_DD)
    for hx in (-10.5, 14.0):
        paint.face([(hx + x, PY1 - 1.2 + y, zp) for x, y in rrect(-1.3, 1.3, -0.4, 0.4, 0.2)], BLK, hint=UP)
        bar(hx - 0.9, hx + 0.9, PY1 - 1.26, PY1 - 1.14, STEEL_D, decal, zd)
    # Screws: a dark head (decal) and its slot (a rung higher).
    for i, (sx, sy) in enumerate(((20.6, PY1 - 1.05), (20.6, PY0 + 1.05), (PX1 - 1.05, PY0 + 1.05), (PX0 + 1.05, -14.4), (PX0 + 1.05, 14.2), (-12.4, PY1 - 1.05),
                                  (25.0, PY1 - 1.05))):
        disc(decal, 0.26, 8, ALU_DD, zd, c=(sx, sy), a0=22.5)
        F = Fr(sx, sy, 0.0, 30.0 + 47.0 * i)
        quad(decal, F, [(-0.2, -0.035, 0.045), (0.2, -0.035, 0.045), (0.2, 0.035, 0.045), (-0.2, 0.035, 0.045)], BLK, UP)
    return paint.build("DECO_SumoPikapMarks_paint", parent=root), decal.build("DECO_SumoPikapMarks_decals", parent=root)

def build_adapter45(root, n, loc):
    """A loose 45 adapter (the yellow kind): a puck a car sends skating."""
    mb = MB()
    def col(k, i):
        return (YEL if (i // 2) % 2 == 0 else "e8c547") if k in (1, 2) else ("c9661a" if k >= 4 else YEL)
    revolve(mb, [(0.0, 0.02), (1.0, 0.02), (1.0, 0.3), (0.9, 0.38), (0.36, 0.38), (0.3, 0.3), (0.3, 0.1), (0.0, 0.1)], 12, col)
    return mb.build("BRK_adapter45_%d" % n, loc=loc, parent=root)

LOOSE = ((21.6, 12.0), (21.4, -14.6), (27.2, -17.0), (-14.2, -14.3), (-12.6, 15.6), (20.8, 17.2))

# ================================================================ the tonearm
def arm_frame(u, v, turn=0.0):
    """A frame on the arm at rest, about the pivot: x along the tube from (u, v) (turned in by turn degrees), y in
    toward the platter, z up from the deck."""
    a = math.radians(270.0)
    return Fr(u * math.cos(a) + v * math.sin(a), u * math.sin(a) - v * math.cos(a), 0.0, 270.0 - turn, flip=True)

def build_tonearm(root):
    """The arm at rest along the right edge (ARM_: Unity makes its body, turned about its origin, the pivot): the
    bearing's yoke, the tube, the bend, the headshell with its cartridge and finger lift, the counterweight behind.
    Its underside is 0.58 m up (the head's 0.26): what it sweeps over is lower than that."""
    mb = MB()
    A = arm_frame(0.0, 0.0)
    H = ARM_Z
    # The bearing: a ring turning on the base, the yoke's two posts, the block the tube runs through.
    revolve(mb, [(1.16, 0.32), (1.16, 0.44), (1.08, 0.5), (0.0, 0.5)], 20, [GRAPH, GRAPH2, ALU_DD])
    for sv in (-1.0, 1.0):
        y0, y1 = sorted((sv * 0.74, sv * 0.98))
        fbox(mb, A, -0.28, 0.28, y0, y1, 0.5, 1.72, ALU, top=CHROME, skip=("bottom",))
        lathe(mb, A(0.0, sv * 0.98, H), A.d(0.0, sv, 0.0), [(0.3, 0.0), (0.3, 0.1), (0.22, 0.16), (0.0, 0.16)], 10, [CHROME, ALU, BLK])
        tube(mb, A(0.0, sv * 0.56, H), A(0.0, sv * 0.74, H), 0.14, 0.14, 8, [CHROME])
    fbox(mb, A, -0.62, 0.62, -0.56, 0.56, 0.5, 1.5, BLK3, top=GRAPH, skip=("bottom",))
    revolve(mb, [(0.34, 1.5), (0.34, 1.62), (0.26, 1.7), (0.0, 1.7)], 10, [CHROME, ALU, CHROME])
    # The tube: a locking collar at the bearing, two thin rings, the sleeve it rests on, then all the way to the bend.
    tube(mb, A(0.62, 0.0, H), A(1.0, 0.0, H), 0.55, 0.55, 12, [BLK2, BLK3], cap1=GRAPH)
    tube(mb, A(1.0, 0.0, H), A(TUBE_LEN - 0.25, 0.0, H), TUBE_R, TUBE_R, 12, CHROME3, shade=True)
    for u0, u1, r, cols in ((2.5, 2.62, 0.47, (ALU_D, ALU_DD, STEEL_D)), (2.8, 2.92, 0.47, (ALU_D, ALU_DD, STEEL_D)), (8.65, 9.35, 0.46, DARK3)):
        tube(mb, A(u0, 0.0, H), A(u1, 0.0, H), r, r, 12, cols, cap0=cols[1], cap1=cols[1], shade=True)
    # The bend: a knurled joint, the neck turned in toward the platter, the collar the headshell locks into.
    t = math.radians(HEAD_TURN)
    hu, hv = math.cos(t), math.sin(t)
    bu, bv = math.cos(t / 2), math.sin(t / 2)
    tube(mb, A(TUBE_LEN - 0.3 * bu, -0.3 * bv, H), A(TUBE_LEN + 0.3 * bu, 0.3 * bv, H), 0.5, 0.5, 12, [ALU_DD, ALU_D], cap0=GRAPH, cap1=GRAPH)
    tube(mb, A(TUBE_LEN + 0.25 * hu, 0.25 * hv, H), A(TUBE_LEN + NECK * hu, NECK * hv, H), TUBE_R, 0.36, 12, CHROME3, shade=True)
    tube(mb, A(TUBE_LEN + (NECK - 0.12) * hu, (NECK - 0.12) * hv, H), A(TUBE_LEN + NECK * hu, NECK * hv, H), 0.46, 0.46, 12, CHROME3, cap0=ALU, shade=True)
    tube(mb, A(TUBE_LEN + NECK * hu, NECK * hv, H), A(TUBE_LEN + (NECK + 0.5) * hu, (NECK + 0.5) * hv, H), 0.5, 0.5, 12, [BLK2, BLK3], cap0=GRAPH, cap1=GRAPH)
    # The headshell (its frame: x along the head from the collar's front, y in toward the platter).
    Hd = arm_frame(TUBE_LEN + (NECK + 0.5) * hu, (NECK + 0.5) * hv, HEAD_TURN)
    tip = SHELL - 0.5
    fbox(mb, Hd, -0.02, 0.55, -0.2, 0.2, 0.88, 1.08, BLK2, skip=("-x",))
    prism(mb, Hd, [(0.45, -0.55), (tip - 0.3, -0.85), (tip, -0.6), (tip, 0.6), (tip - 0.3, 0.85), (0.45, 0.55)], 0.9, 1.06, BLK2, top=BLK3, bevel=0.04,
          bevel_col=GRAPH, bottom=BLK)
    for sq in (-1.0, 1.0):                                # the slots the cartridge's screws sit in, and the screws
        q0, q1 = sorted((sq * 0.345, sq * 0.415))
        quad(mb, Hd, [(0.95, q0, 1.072), (2.35, q0, 1.072), (2.35, q1, 1.072), (0.95, q1, 1.072)], BLK, UP)
        mb.face([Hd(1.55 + 0.11 * math.cos(math.radians(60.0 * i)), sq * 0.38 + 0.11 * math.sin(math.radians(60.0 * i)), 1.085) for i in range(6)], CHROME, hint=UP)
    beam(mb, Hd(2.25, -0.8, 0.98), Hd(2.25, -1.55, 0.98), 0.16, 0.08, CHROME, cap0=False)        # the finger lift
    beam(mb, Hd(2.25, -1.5, 0.99), Hd(2.25, -1.92, 1.4), 0.15, 0.08, CHROME, cap0=False)
    # The cartridge under it: a red body with a cream band, the stylus guard, four pins and their leads.
    fbox(mb, Hd, 0.75, tip - 0.15, -0.6, 0.6, 0.5, 0.9, RED, skip=("top",))
    for sq in (-1.0, 1.0):
        quad(mb, Hd, [(0.9, sq * 0.612, 0.62), (tip - 0.3, sq * 0.612, 0.62), (tip - 0.3, sq * 0.612, 0.76), (0.9, sq * 0.612, 0.76)], LBL_CREAM, (0, sq, 0))
    fbox(mb, Hd, 1.2, tip - 0.25, -0.42, 0.42, 0.26, 0.5, WHITE, skip=("top",))
    for i, (q, z, col) in enumerate(((-0.2, 0.62, RED), (0.2, 0.62, GREEN), (-0.2, 0.78, BLUE), (0.2, 0.78, WHITE))):
        tube(mb, Hd(0.75, q, z), Hd(0.52, q, z), 0.05, 0.05, 5, [CHROME], cap1=CHROME)
        tube(mb, Hd(0.52, q, z), Hd(0.14, q * 0.7, 0.96), 0.035, 0.035, 4, [col])
    stylus = STYLUS_AT - NECK - 0.5
    tube(mb, Hd(stylus - 0.45, 0.0, 0.3), Hd(stylus, 0.0, 0.08), 0.04, 0.025, 5, [CHROME])
    # Behind the pivot: the stub, the counterweight with its scale ring, the auxiliary weight's rod.
    tube(mb, A(-0.62, 0.0, H), A(-1.5, 0.0, H), TUBE_R, 0.34, 12, CHROME3, shade=True)
    def weight(k, i):
        if k == 2:
            return WHITE if i % 2 == 0 else BLK2            # the scale
        if k == 3:
            return BLK2 if i % 2 == 0 else BLK3             # the knurling
        return (GRAPH, GRAPH2, None, None, GRAPH2, GRAPH)[k]
    lathe(mb, A(-1.5, 0.0, H), A.d(-1.0, 0.0, 0.0), [(0.0, 0.0), (0.78, 0.0), (0.86, 0.08), (0.86, 0.34), (0.86, 2.1), (0.78, 2.2), (0.0, 2.2)], 16, weight)
    tube(mb, A(-3.7, 0.0, H), A(-TAIL + 0.15, 0.0, H), 0.2, 0.2, 8, CHROME3, shade=True)
    tube(mb, A(-TAIL + 0.15, 0.0, H), A(-TAIL, 0.0, H), 0.3, 0.3, 10, [BLK2, BLK3], cap0=GRAPH, cap1=GRAPH)
    arm = mb.build("ARM_SumoPikapTonearm", loc=(PIVOT[0], PIVOT[1], 0.0), parent=root)

    # The stylus' own light (it rides the arm): a small diamond under the cartridge.
    lamp = MB()
    c = V(Hd(stylus, 0.0, 0.17))
    r = 0.13
    tips = [c + V((0, 0, r)), c - V((0, 0, r))]
    ring = [c + V((r * math.cos(math.radians(90.0 * i)), r * math.sin(math.radians(90.0 * i)), 0.0)) for i in range(4)]
    for i in range(4):
        for tp in tips:
            lamp.face([tuple(ring[i]), tuple(ring[(i + 1) % 4]), tuple(tp)], WHITE, away=tuple(c))
    return arm, lamp.build("LAMP_SumoPikapStylus", loc=(PIVOT[0], PIVOT[1], 0.0), parent=root)

# ================================================================ the club round it (no colliders anywhere)
HALL_HALF = HALL_R * math.sin(math.pi / 8)             # half a wall's length
GALLERY_D = HALL_AP - GALLERY_IN                       # the gallery's depth, wall to railing
GALLERY_HALF = GALLERY_IN * math.tan(math.pi / 8)      # half its inner edge's length
NE, NORTH, NW, WEST, SW, SOUTH, SE, EAST = range(8)

def hall_side(k):
    """The frame of the hall's wall k (0 the north-east one, then anticlockwise): x along it, y in from it, z up."""
    m = 45.0 + 45.0 * k
    return Fr(HC[0] + HALL_AP * math.cos(math.radians(m)), HC[1] + HALL_AP * math.sin(math.radians(m)), 0.0, m + 90.0)

def in_hall(x, y, apothem):
    """Within the hall's octagon shrunk to this apothem."""
    dx, dy = x - HC[0], y - HC[1]
    return all(dx * math.cos(math.radians(45.0 * k)) + dy * math.sin(math.radians(45.0 * k)) <= apothem for k in range(8))

STAGE_HALF, STAGE_DEPTH = 26.0, 22.0                   # the stage on the south wall: half its width, how far it comes out
TILE, TILES = 6.0, 12                                  # the dance floor: 12 x 12 tiles of 6 m about the deck's middle
PODIUM_R = 17.0
BEAM_R = 50.0                                          # the floor's moving heads stand about this far from the middle
# The floor's moving heads, as the crew dropped them (radius, bearing from the middle): seven, none in line, none
# on the stage's side.
HEADS = ((50.0, 5.0), (47.0, 38.0), (52.5, 96.0), (48.5, 131.0), (51.0, 178.0), (46.0, 222.0), (53.0, 318.0))
CASE = (28.0, 23.0, -19.5, -11.02)                     # the flight case under the turntable: half sizes, bottom, top

# A pile of road cases left on the dance floor by the stage's east corner (the crowd keeps clear of it).
CASES_AT = (HC[0] + 35.5, -41.0)
CASES_KEEP_OFF = [(CASES_AT[0], CASES_AT[1], 5.2)]

def truss_feet():
    return [(HC[0] + sx * 34.0, HC[1] + sy * 28.0) for sx in (-1, 1) for sy in (-1, 1)]

def build_hall(root):
    """The hall: an octagon of dark plaster walls with pilasters and corner columns, the dance floor 40 m under the
    deck, a gallery all round but for the stage's wall, the bar on the north gallery, the ceiling."""
    floor, walls, gallery, glow = MB(), MB(), MB(), MB()
    floor.face([pol(HALL_R, 22.5 + 45.0 * k, FLOOR_Z, HC) for k in range(8)], CONC1, hint=UP)
    D = TILE * TILES / 2
    floor.face([(HC[0] - D, -D, FLOOR_Z + 0.04), (HC[0] + D, -D, FLOOR_Z + 0.04), (HC[0] + D, D, FLOOR_Z + 0.04), (HC[0] - D, D, FLOOR_Z + 0.04)], PITCH, hint=UP)
    walls.face([pol(HALL_R, 22.5 + 45.0 * k, CEIL_Z, HC) for k in range(8)], PITCH, hint=DOWN)
    for by in (-40.0, -14.0, 14.0, 40.0):                 # the ceiling's beams
        half = min(HALL_AP, HALL_AP * math.sqrt(2.0) - abs(by)) - 0.6
        fbox(walls, ID, HC[0] - half, HC[0] + half, by - 0.8, by + 0.8, CEIL_Z - 2.2, CEIL_Z, WALL1, skip=("top",))
    h = HALL_HALF
    for k in range(8):
        W = hall_side(k)
        quad(walls, W, [(-h, 0, FLOOR_Z), (h, 0, FLOOR_Z), (h, 0, GALLERY_Z - 1.2), (-h, 0, GALLERY_Z - 1.2)], WALL1, (0, 1, 0))
        quad(walls, W, [(-h, 0, GALLERY_Z - 1.2), (h, 0, GALLERY_Z - 1.2), (h, 0, CEIL_Z), (-h, 0, CEIL_Z)], WALL2, (0, 1, 0))
        fbox(walls, W, -h + 1.0, h - 1.0, 0.0, 0.8, CEIL_Z - 3.6, CEIL_Z - 2.3, WALL1, skip=("-y",))    # a cornice under the beams
        vx, vy, _ = pol(HALL_R - 0.6, 22.5 + 45.0 * k, 0.0, HC)
        prism(walls, Fr(vx, vy), ngon(1.5, 8, 22.5), FLOOR_Z, CEIL_Z, WALL4, cap=False)                # the corner's column
        if k != SOUTH:
            for px in (-h / 2, h / 2):
                fbox(walls, W, px - 0.5, px + 0.5, 0.0, 0.5, FLOOR_Z, CEIL_Z - 3.6, WALL4, skip=("-y", "top", "bottom"))
                quad(glow, W, [(px - 0.1, 0.53, -4.0), (px + 0.1, 0.53, -4.0), (px + 0.1, 0.53, 25.0), (px - 0.1, 0.53, 25.0)],
                     NEON[(k + (0 if px < 0 else 3)) % 6], (0, 1, 0))
        if k % 2 == 0:                                    # the diagonal walls: acoustic panels, 12 cm proud
            cols = (WALL3, WALL4, WALL1)
            for bay, (x0, x1) in enumerate(((-h + 2.2, -h / 2 - 0.9), (-h / 2 + 0.9, h / 2 - 0.9), (h / 2 + 0.9, h - 2.2))):
                nx = max(1, int((x1 - x0) / 3.4))
                wx = (x1 - x0) / nx
                for i in range(nx):
                    for j in range(8):
                        z0 = -3.4 + 3.5 * j
                        quad(walls, W, [(x0 + wx * i + 0.2, 0.12, z0), (x0 + wx * (i + 1) - 0.2, 0.12, z0), (x0 + wx * (i + 1) - 0.2, 0.12, z0 + 3.1),
                                        (x0 + wx * i + 0.2, 0.12, z0 + 3.1)], cols[(i + j + bay) % 3], (0, 1, 0))
        # Neon round the hall, clear of the pilasters (none where a wall has a sign or the screen).
        for z, skip in ((8.0, (SOUTH, NORTH, EAST, WEST)), (20.5, (EAST, WEST))):
            if k not in skip:
                tube(glow, W(-h + 2.5, 0.8, z), W(h - 2.5, 0.8, z), 0.18, 0.18, 4, [NEON[(k + int(z)) % 6]])
        if k == SOUTH:
            continue
        # The gallery: its slab, the fascia and the light under it, the railing, a column under each end.
        d, hi = GALLERY_D, GALLERY_HALF
        zt, zb = GALLERY_Z, GALLERY_Z - 1.2
        quad(gallery, W, [(-h, 0, zt), (h, 0, zt), (hi, d, zt), (-hi, d, zt)], CONC2 if k % 2 else CONC3, UP)
        quad(gallery, W, [(-h, 0, zb), (h, 0, zb), (hi, d, zb), (-hi, d, zb)], CONC1, DOWN)
        quad(gallery, W, [(-hi, d, zb), (hi, d, zb), (hi, d, zt), (-hi, d, zt)], BLK3, (0, 1, 0))
        if k == SW:
            quad(gallery, W, [(h, 0, zb), (hi, d, zb), (hi, d, zt), (h, 0, zt)], BLK3, (1, 0, 0))
        if k == SE:
            quad(gallery, W, [(-h, 0, zb), (-hi, d, zb), (-hi, d, zt), (-h, 0, zt)], BLK3, (-1, 0, 0))
        quad(glow, W, [(-hi + 0.4, d + 0.04, zb + 0.2), (hi - 0.4, d + 0.04, zb + 0.2), (hi - 0.4, d + 0.04, zb + 0.45), (-hi + 0.4, d + 0.04, zb + 0.45)],
             NEON[k % 6], (0, 1, 0))
        posts = lin(-hi + 0.5, hi - 0.5, 13)
        for px in posts:
            fbox(gallery, W, px - 0.07, px + 0.07, d - 0.42, d - 0.28, zt, zt + 1.15, GRAPH, skip=("bottom", "top"))
        for rz in (zt + 0.62, zt + 1.19):
            beam(gallery, W(posts[0], d - 0.35, rz), W(posts[-1], d - 0.35, rz), 0.1, 0.08, ALU_DD)
    for k in range(8):                                    # the gallery's columns, at its inner corners
        vx, vy, _ = pol(GALLERY_IN / math.cos(math.pi / 8) + 0.9, 22.5 + 45.0 * k, 0.0, HC)
        prism(gallery, Fr(vx, vy), ngon(0.9, 8, 22.5), FLOOR_Z, GALLERY_Z - 1.2, CONC2, cap=False)
    # The bar on the north gallery: a counter with stools, the shelves behind it, their bottles lit.
    W = hall_side(NORTH)
    zt = GALLERY_Z
    fbox(gallery, W, -14.0, 14.0, 6.0, 7.3, zt, zt + 1.1, WOOD3, skip=("bottom", "top"))
    fbox(gallery, W, -14.3, 14.3, 5.8, 7.5, zt + 1.1, zt + 1.24, BLK2, top=GRAPH)
    fbox(gallery, W, -12.5, 12.5, 0.0, 0.9, zt, zt + 3.5, WOOD1, skip=("-y", "bottom"))
    for s in range(3):
        fbox(gallery, W, -12.3, 12.3, 0.9, 1.25, zt + 1.05 + 0.82 * s, zt + 1.13 + 0.82 * s, WOOD3, skip=("-y",))
        for q in range(16):
            bx = -11.4 + 1.52 * q + 0.35 * (s % 2)
            fbox(glow, W, bx - 0.14, bx + 0.14, 0.95, 1.2, zt + 1.13 + 0.82 * s, zt + 1.6 + 0.82 * s + 0.08 * (q % 3),
                 (WARM2, MAGENTA, AMBER, VIOLET2, WARM)[(q + 2 * s) % 5], skip=("bottom", "-y"))
    for q in range(9):
        sx, sy, _ = W(-12.0 + 3.0 * q, 8.3)
        revolve(gallery, [(0.1, zt), (0.1, zt + 0.72), (0.34, zt + 0.72), (0.34, zt + 0.82), (0.0, zt + 0.82)], 6, [CHROME, RED, RED, RED], c=(sx, sy))
    # A cocktail glass in neon over the bar, a record on the west wall, a car on the east one.
    def stroke(Wk, pts, col, r=0.2):
        for (x0, z0), (x1, z1) in zip(pts, pts[1:]):
            lace(glow, Wk(x0, 0.7, z0), Wk(x1, 0.7, z1), r, col, trim=0.02, n=4)
    def circle(Wk, cx, cz, r, n, col):
        stroke(Wk, [(cx + r * math.cos(2 * math.pi * i / n), cz + r * math.sin(2 * math.pi * i / n)) for i in range(n + 1)], col)
    stroke(W, [(-3.0, 16.0), (0.0, 12.2), (3.0, 16.0), (-3.0, 16.0)], PINK)
    stroke(W, [(0.0, 12.2), (0.0, 8.6)], PINK)
    stroke(W, [(-1.6, 8.6), (1.6, 8.6)], PINK)
    circle(W, 1.2, 17.0, 0.55, 8, WARM2)
    W = hall_side(WEST)
    circle(W, 0.0, 13.5, 7.5, 28, MAGENTA)
    circle(W, 0.0, 13.5, 5.0, 20, VIOLET)
    circle(W, 0.0, 13.5, 1.8, 12, WARM2)
    stroke(W, [(9.5, 22.0), (9.5, 19.5), (4.2, 15.2)], WARM2)
    stroke(W, [(4.5, 15.9), (3.4, 14.3)], WARM2, r=0.34)
    W = hall_side(EAST)
    stroke(W, [(-8.0, 10.0), (-8.0, 12.2), (-5.5, 12.7), (-3.2, 15.3), (2.6, 15.3), (5.0, 12.9), (8.0, 12.2), (8.0, 10.0)], AMBER)
    for x0, x1 in ((-8.0, -6.7), (-3.3, 3.3), (6.7, 8.0)):
        stroke(W, [(x0, 10.0), (x1, 10.0)], AMBER)
    stroke(W, [(-2.7, 12.9), (-1.6, 14.5), (2.2, 14.5), (3.4, 12.9), (-2.7, 12.9)], WARM2, r=0.14)
    for wx in (-5.0, 5.0):
        circle(W, wx, 10.0, 1.5, 12, MAGENTA)
    # Doors off the gallery on the diagonal walls, an EXIT light over each.
    for k in (NE, NW, SW, SE):
        W = hall_side(k)
        for dx in (-20.5, 20.5):
            quad(walls, W, [(dx - 1.3, 0.05, GALLERY_Z), (dx + 1.3, 0.05, GALLERY_Z), (dx + 1.3, 0.05, GALLERY_Z + 3.0), (dx - 1.3, 0.05, GALLERY_Z + 3.0)], BLK, (0, 1, 0))
            fbox(glow, W, dx - 0.8, dx + 0.8, 0.05, 0.25, GALLERY_Z + 3.3, GALLERY_Z + 3.75, GREEN, skip=("-y",))
    return [floor.build("DECO_SumoPikapHall_floor", parent=root), walls.build("DECO_SumoPikapHall_walls", parent=root),
            gallery.build("DECO_SumoPikapHall_gallery", parent=root)], glow.build("DECO_SumoPikapGlow_hall", parent=root)

def build_tiles(root):
    """The dance floor's lit tiles, in three groups the rig lights in turn (TILE_), 8 cm over the floor."""
    groups = [MB(), MB(), MB()]
    D = TILE * TILES / 2
    S = hall_side(SOUTH)
    for ix in range(TILES):
        for iy in range(TILES):
            x0, y0 = HC[0] - D + ix * TILE, -D + iy * TILE
            cx, cy = x0 + TILE / 2, y0 + TILE / 2
            if math.hypot(cx - HC[0], cy - HC[1]) < PODIUM_R + 4.0 or cy < S(0, STAGE_DEPTH)[1] + 1.0:
                continue
            g = (ix * 7 + iy * 3) % 5
            if g > 2:
                continue
            z = FLOOR_Z + 0.08
            groups[g].face([(x0 + 0.2, y0 + 0.2, z), (x0 + TILE - 0.2, y0 + 0.2, z), (x0 + TILE - 0.2, y0 + TILE - 0.2, z), (x0 + 0.2, y0 + TILE - 0.2, z)],
                           NEON[(ix + 2 * iy) % 6], hint=UP)
    return [g.build("TILE_SumoPikap_" + tag, parent=root) for g, tag in zip(groups, "abc")]

def driver(mb, F, x, y, z, r, n=14):
    """A loudspeaker's cone on a cabinet's front (the frame's +y): the rim, the surround, the cone, the dust cap -
    all a little proud of the baffle, so nothing is cut into it."""
    lathe(mb, F(x, y, z), F.d(0.0, 1.0, 0.0), [(r * 1.06, 0.0), (r * 1.06, 0.14), (r * 0.9, 0.14), (r * 0.36, 0.035), (0.0, 0.11)], n,
          [GRAPH, BLK3, BLK2, GRAPH2])

def horn(mb, F, x, y, z, hw, hh):
    """A horn's mouth on a cabinet's front: a frame, the flare, the dark throat."""
    o = [(-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh)]
    i_ = [(-hw + 0.14, -hh + 0.14), (hw - 0.14, -hh + 0.14), (hw - 0.14, hh - 0.14), (-hw + 0.14, hh - 0.14)]
    t_ = [(-hw * 0.25, -hh * 0.2), (hw * 0.25, -hh * 0.2), (hw * 0.25, hh * 0.2), (-hw * 0.25, hh * 0.2)]
    for q in range(4):
        r = (q + 1) % 4
        mid = ((o[q][0] + o[r][0]) / 2, (o[q][1] + o[r][1]) / 2)
        quad(mb, F, [(x + o[q][0], y, z + o[q][1]), (x + o[r][0], y, z + o[r][1]), (x + o[r][0], y + 0.3, z + o[r][1]), (x + o[q][0], y + 0.3, z + o[q][1])],
             GRAPH, (mid[0], 0.0, mid[1]))
        quad(mb, F, [(x + o[q][0], y + 0.3, z + o[q][1]), (x + o[r][0], y + 0.3, z + o[r][1]), (x + i_[r][0], y + 0.3, z + i_[r][1]),
                     (x + i_[q][0], y + 0.3, z + i_[q][1])], GRAPH2, (0, 1, 0))
        quad(mb, F, [(x + i_[q][0], y + 0.3, z + i_[q][1]), (x + i_[r][0], y + 0.3, z + i_[r][1]), (x + t_[r][0], y + 0.04, z + t_[r][1]),
                     (x + t_[q][0], y + 0.04, z + t_[q][1])], BLK3, (-mid[0], 1.5, -mid[1]))
    quad(mb, F, [(x + p[0], y + 0.04, z + p[1]) for p in t_], PITCH, (0, 1, 0))

SPEAKER_SIDES = (NE, NW, SW, SE)
CABS = ((3.2, 2.5, 0.0, 3.3), (3.18, 2.48, 3.34, 6.6), (3.16, 2.46, 6.64, 9.5), (2.3, 2.0, 9.54, 10.9))   # half width, half depth, from, to
# No two towers alike (a hired rig is stacked by hand): how far along its wall each stands, how it is turned, which
# cabinets it has (CABS, bottom up) and its strips' tints.
SPEAKER_CFG = {
    NE: dict(dx=-2.6, yaw=7.0, cabs=(0, 1, 2, 3), tint=(MAGENTA, VIOLET2)),
    NW: dict(dx=1.9, yaw=-5.0, cabs=(0, 1, 3), tint=(VIOLET, MAGENTA)),
    SW: dict(dx=0.6, yaw=-10.0, cabs=(0, 1, 2, 3), tint=(MAGENTA, AMBER)),
    SE: dict(dx=3.0, yaw=4.0, cabs=(0, 2), tint=(VIOLET2, PINK)),
}

def build_speaker(root, n, k):
    """A speaker tower on the gallery of a diagonal wall (SPK_: it pumps on the beat about its origin, its foot): two
    bass bins, a mid-high cabinet with a horn, a tweeter array on top; light strips up its front (SPKGLOW_)."""
    W = hall_side(k)
    cfg = SPEAKER_CFG[k]
    origin = W(cfg["dx"], 6.5, GALLERY_Z + 0.5)
    T = Fr(0.0, 0.0, 0.0, 45.0 + 45.0 * k + 90.0 + cfg["yaw"])   # about the origin: x along the wall, y its front
    mb, glow = MB(), MB()
    tint = cfg["tint"]
    stack, at = [], 0.0
    for i in cfg["cabs"]:                                 # the tower's own cabinets, stacked from the riser up
        hx, hy, z0, z1 = CABS[i]
        stack.append((i, (hx, hy, at, at + z1 - z0)))
        at += z1 - z0 + 0.04
    for i, (hx, hy, z0, z1) in stack:
        cbox(mb, T, -hx, hx, -hy, hy, z0, z1, WOOD1 if i % 2 == 0 else WOOD2, top=WOOD2, bevel=0.08, corner=0.12, bevel_col=GRAPH)
        zm = (z0 + z1) / 2
        if i < 2:
            for sx in (-1.55, 1.55):
                driver(mb, T, sx, hy, zm, 1.3)
            quad(mb, T, [(-0.1, hy + 0.02, z0 + 0.55), (0.1, hy + 0.02, z0 + 0.55), (0.1, hy + 0.02, z1 - 0.55), (-0.1, hy + 0.02, z1 - 0.55)], PITCH, (0, 1, 0))
        elif i == 2:
            for sx in (-2.0, 2.0):
                driver(mb, T, sx, hy, zm, 0.9)
            horn(mb, T, 0.0, hy, zm, 0.95, 0.8)
        else:
            for sx in (-1.4, 0.0, 1.4):
                driver(mb, T, sx, hy, zm, 0.42, n=10)
            quad(glow, T, [(-2.0, hy + 0.03, z1 - 0.2), (2.0, hy + 0.03, z1 - 0.2), (2.0, hy + 0.03, z1 - 0.1), (-2.0, hy + 0.03, z1 - 0.1)], tint[1], (0, 1, 0))
        if i < 3:
            for sx in (-1.0, 1.0):
                x0, x1 = sorted((sx * 2.95, sx * 3.03))
                quad(glow, T, [(x0, hy + 0.03, z0 + 0.15), (x1, hy + 0.03, z0 + 0.15), (x1, hy + 0.03, z1 - 0.22), (x0, hy + 0.03, z1 - 0.22)], tint[0], (0, 1, 0))
                quad(mb, T, [(sx * (hx + 0.02), -0.6, zm - 0.22), (sx * (hx + 0.02), 0.6, zm - 0.22), (sx * (hx + 0.02), 0.6, zm + 0.22),
                             (sx * (hx + 0.02), -0.6, zm + 0.22)], PITCH, (sx, 0, 0))                     # a handle's recess
    return mb.build("SPK_SumoPikap_%d" % n, loc=origin, parent=root), glow.build("SPKGLOW_SumoPikap_%d" % n, loc=origin, parent=root)

def build_stage(root):
    """The stage on the south wall: its deck 3.6 m under the turntable's, a wall of bass bins down to the dance
    floor, a stack either side, the risers the speaker towers stand on (round the gallery)."""
    mb = MB()
    S = hall_side(SOUTH)
    X, Dp = STAGE_HALF, STAGE_DEPTH
    fbox(mb, S, -X, X, 0.0, Dp, STAGE_Z - 1.0, STAGE_Z, BLK3, top=CONC1, skip=("-y",))
    quad(mb, S, [(-X, Dp, FLOOR_Z), (X, Dp, FLOOR_Z), (X, Dp, STAGE_Z - 1.0), (-X, Dp, STAGE_Z - 1.0)], WOOD1, (0, 1, 0))
    for sx in (-1.0, 1.0):
        quad(mb, S, [(sx * X, 0.0, FLOOR_Z), (sx * X, Dp, FLOOR_Z), (sx * X, Dp, STAGE_Z - 1.0), (sx * X, 0.0, STAGE_Z - 1.0)], WOOD2, (sx, 0, 0))
    cols, rows = 10, 6
    cw, ch = 2 * X / cols, (STAGE_Z - 1.0 - FLOOR_Z) / rows
    for i in range(cols):
        for j in range(rows):
            cx, cz = -X + cw * (i + 0.5), FLOOR_Z + ch * (j + 0.5)
            mb.face([S(cx + 1.9 * math.cos(math.radians(22.5 + 45.0 * q)), Dp + 0.04, cz + 1.9 * math.sin(math.radians(22.5 + 45.0 * q))) for q in range(8)],
                    GRAPH if (i + j) % 2 == 0 else BLK3, hint=S.d(0, 1, 0))
            mb.face([S(cx + 0.7 * math.cos(math.radians(22.5 + 45.0 * q)), Dp + 0.08, cz + 0.7 * math.sin(math.radians(22.5 + 45.0 * q))) for q in range(8)],
                    BLK2, hint=S.d(0, 1, 0))
    for sx in (-1.0, 1.0):                                # the stacks either side of the booth: not a pair
        x0, x1 = sorted((sx * 17.5, sx * 23.5))
        tall = 8.6 if sx < 0 else 5.6
        cbox(mb, S, x0, x1, 13.0, 18.0, STAGE_Z, STAGE_Z + tall, WOOD2, top=WOOD1, bevel=0.1, corner=0.15, bevel_col=GRAPH)
        for dz, r in (((1.9, 1.5), (5.2, 1.5)) if sx < 0 else ((2.0, 1.6),)):
            driver(mb, S, sx * 20.5, 18.0, STAGE_Z + dz, r)
        horn(mb, S, sx * 20.5, 18.0, STAGE_Z + tall - 1.0, 1.6, 0.6)
    # Road cases stacked by the wall behind the left stack, every one a little askew.
    rnd = random.Random(31)
    for (cx, cy, w, d, h, z0) in ((-22.5, 2.4, 2.4, 1.6, 1.5, 0.0), (-19.6, 2.1, 2.0, 1.4, 1.2, 0.0), (-22.3, 2.5, 2.0, 1.3, 1.1, 1.5),
                                   (-16.8, 3.0, 1.6, 1.6, 1.8, 0.0), (-20.0, 6.2, 1.2, 1.2, 0.9, 0.0)):
        px, py, _ = S(cx, cy, 0.0)
        T = Fr(px, py, 0.0, rnd.uniform(-7.0, 7.0))
        cbox(mb, T, -w / 2, w / 2, -d / 2, d / 2, STAGE_Z + z0, STAGE_Z + z0 + h, BLK3, top=GRAPH, bevel=0.05, corner=0.06, bevel_col=ALU_DD)
        for e in (-1.0, 1.0):                             # the aluminium edging
            fbox(mb, T, e * w / 2 - 0.04, e * w / 2 + 0.04, -d / 2 - 0.02, d / 2 + 0.02, STAGE_Z + z0 + 0.05, STAGE_Z + z0 + h - 0.08, ALU_DD,
                 skip=("bottom", "top"))
    for k in SPEAKER_SIDES:
        dx = SPEAKER_CFG[k]["dx"]
        fbox(mb, hall_side(k), dx - 4.1, dx + 4.1, 3.3, 9.7, GALLERY_Z, GALLERY_Z + 0.5, BLK3, top=GRAPH, skip=("bottom",))
    return mb.build("DECO_SumoPikapStage", parent=root)

def build_floor_cases(root):
    """Road cases and a cable drum left on the dance floor by the stage's east corner: a heap, not a pattern."""
    mb = MB()
    rnd = random.Random(53)
    ox, oy = CASES_AT
    for (dx, dy, w, d, h, z0, turn) in ((0.0, 0.0, 2.6, 1.7, 1.4, 0.0, 12.0), (2.4, 0.9, 2.0, 1.5, 1.2, 0.0, -9.0), (0.3, -0.2, 2.0, 1.4, 1.0, 1.4, 21.0),
                                        (-2.6, 1.6, 1.4, 1.4, 1.9, 0.0, 4.0), (1.2, -2.6, 3.0, 1.0, 0.8, 0.0, -31.0)):
        T = Fr(ox + dx, oy + dy, 0.0, turn + rnd.uniform(-3.0, 3.0))
        cbox(mb, T, -w / 2, w / 2, -d / 2, d / 2, FLOOR_Z + z0, FLOOR_Z + z0 + h, BLK3, top=GRAPH, bevel=0.05, corner=0.06, bevel_col=ALU_DD)
        for e in (-1.0, 1.0):
            fbox(mb, T, e * w / 2 - 0.04, e * w / 2 + 0.04, -d / 2 - 0.02, d / 2 + 0.02, FLOOR_Z + z0 + 0.05, FLOOR_Z + z0 + h - 0.08, ALU_DD,
                 skip=("bottom", "top"))
    # The cable drum lying on its side, its cable trailing off toward the stage.
    lathe(mb, (ox - 1.8, oy - 3.4, FLOOR_Z + 0.9), (math.cos(0.4), math.sin(0.4), 0.0),
          [(0.9, -0.5), (0.9, -0.42), (0.55, -0.42), (0.55, 0.42), (0.9, 0.42), (0.9, 0.5), (0.0, 0.5)], 12,
          [WOOD3, WOOD3, RUBBER, RUBBER, WOOD3, WOOD3])
    lace(mb, (ox - 2.2, oy - 3.9, FLOOR_Z + 0.35), (ox - 9.0, oy - 5.6, FLOOR_Z + 0.06), 0.06, RUBBER, trim=0.05, n=4)
    return mb.build("DECO_SumoPikapFloorCases", parent=root)

BOOTH_Y, DJ_Y = 11.0, 7.4                               # the booth's table and the DJ, out from the south wall
BOOTH_X = 3.5                                           # the booth stands off the stage's middle, toward its east end
BOOTH_SCALE = 1.5                                       # both drawn at 4 m of DJ, then made this much bigger: seen from the deck

def grow(mb, about, k):
    """Everything drawn into mb so far made k times bigger about a point."""
    c = V(about)
    for v in mb.bm.verts:
        v.co = c + (v.co - c) * k

def shift(mb, d):
    """Everything drawn into mb so far moved by d."""
    d = V(d)
    for v in mb.bm.verts:
        v.co = v.co + d

def build_booth(root):
    """The DJ's booth on the stage: the table with its LED front, two decks and a mixer on it, a laptop."""
    mb, glow = MB(), MB()
    S = hall_side(SOUTH)
    y0, y1, z0 = BOOTH_Y - 1.6, BOOTH_Y + 1.6, STAGE_Z + 1.6
    fbox(mb, S, -8.0, 8.0, y0, y1, STAGE_Z, z0, BLK2, top=GRAPH, skip=("bottom",))
    rnd = random.Random(7)
    for c in range(26):                                   # the LED front: a still picture of an equalizer
        x0 = -7.6 + c * 0.585
        tall = int(1.5 + 3.2 * abs(math.sin(c * 0.5 + 0.4)) + rnd.random())
        for r in range(min(tall, 5)):
            zc = STAGE_Z + 0.18 + r * 0.27
            quad(glow, S, [(x0, y1 + 0.04, zc), (x0 + 0.5, y1 + 0.04, zc), (x0 + 0.5, y1 + 0.04, zc + 0.2), (x0, y1 + 0.04, zc + 0.2)],
                 VIOLET if r < 2 else (MAGENTA if r < 4 else WARM2), (0, 1, 0))
    quad(glow, S, [(-8.0, y1 + 0.04, z0 - 0.13), (8.0, y1 + 0.04, z0 - 0.13), (8.0, y1 + 0.04, z0 - 0.03), (-8.0, y1 + 0.04, z0 - 0.03)], MAGENTA, (0, 1, 0))
    for sx in (-1.0, 1.0):                                # the decks: the giant one's small sisters
        cx = sx * 4.6
        cbox(mb, S, cx - 1.7, cx + 1.7, BOOTH_Y - 1.2, BOOTH_Y + 1.2, z0, z0 + 0.22, ALU, top=ALU2, bevel=0.04, corner=0.12)
        px, py, _ = S(cx - 0.35, BOOTH_Y)
        revolve(mb, [(1.02, z0 + 0.22), (1.02, z0 + 0.3), (0.0, z0 + 0.3)], 14, [ALU_D, BLK2], c=(px, py))
        disc(mb, 0.3, 10, LBL_RED, z0 + 0.315, c=(px, py))
        ax, ay, _ = S(cx + 1.25, BOOTH_Y + 0.75)
        revolve(mb, [(0.16, z0 + 0.22), (0.16, z0 + 0.5), (0.0, z0 + 0.5)], 6, [CHROME, ALU], c=(ax, ay))
        tube(mb, S(cx + 1.25, BOOTH_Y + 0.75, z0 + 0.46), S(cx + 0.45, BOOTH_Y - 0.5, z0 + 0.4), 0.04, 0.04, 4, [CHROME])
        quad(glow, S, [(cx + 1.2, BOOTH_Y - 1.05, z0 + 0.235), (cx + 1.5, BOOTH_Y - 1.05, z0 + 0.235), (cx + 1.5, BOOTH_Y - 0.8, z0 + 0.235),
                       (cx + 1.2, BOOTH_Y - 0.8, z0 + 0.235)], RED_HOT, UP)
    cbox(mb, S, -1.15, 1.15, BOOTH_Y - 1.3, BOOTH_Y + 1.3, z0, z0 + 0.3, GRAPH, top=BLK2, bevel=0.04, corner=0.1)      # the mixer
    for ch in range(4):
        kx = -0.75 + 0.5 * ch
        for r in range(3):
            sx, sy, _ = S(kx, BOOTH_Y + 1.0 - 0.36 * r)
            revolve(mb, [(0.1, z0 + 0.3), (0.1, z0 + 0.44), (0.0, z0 + 0.44)], 6, [(YEL, RED, ALU)[r], ALU], c=(sx, sy))
        quad(mb, S, [(kx - 0.03, BOOTH_Y - 1.1, z0 + 0.312), (kx + 0.03, BOOTH_Y - 1.1, z0 + 0.312), (kx + 0.03, BOOTH_Y - 0.1, z0 + 0.312),
                     (kx - 0.03, BOOTH_Y - 0.1, z0 + 0.312)], PITCH, UP)
        fy = BOOTH_Y - 0.95 + 0.22 * ((ch * 3) % 4)
        fbox(mb, S, kx - 0.11, kx + 0.11, fy - 0.06, fy + 0.06, z0 + 0.3, z0 + 0.4, CHROME, skip=("bottom",))
    for led in range(6):
        for sx in (-1.0, 1.0):
            x0, x1 = sorted((sx * 1.0, sx * 1.08))
            quad(glow, S, [(x0, BOOTH_Y + 0.9 - 0.2 * led, z0 + 0.312), (x1, BOOTH_Y + 0.9 - 0.2 * led, z0 + 0.312),
                           (x1, BOOTH_Y + 1.03 - 0.2 * led, z0 + 0.312), (x0, BOOTH_Y + 1.03 - 0.2 * led, z0 + 0.312)],
                 GREEN if led > 1 else (WARM2 if led == 1 else RED_HOT), UP)
    # The laptop: its lid to the hall (a lit mark on it), its screen to the DJ.
    fbox(mb, S, -7.9, -6.5, BOOTH_Y - 0.8, BOOTH_Y + 0.2, z0, z0 + 0.06, ALU_D, top=GRAPH, skip=("bottom",))
    quad(mb, S, [(-7.9, BOOTH_Y + 0.2, z0 + 0.06), (-6.5, BOOTH_Y + 0.2, z0 + 0.06), (-6.5, BOOTH_Y + 0.5, z0 + 0.98), (-7.9, BOOTH_Y + 0.5, z0 + 0.98)], ALU, (0, 1, -0.3))
    quad(glow, S, [(-7.85, BOOTH_Y + 0.17, z0 + 0.1), (-6.55, BOOTH_Y + 0.17, z0 + 0.1), (-6.55, BOOTH_Y + 0.46, z0 + 0.95), (-7.85, BOOTH_Y + 0.46, z0 + 0.95)],
         BLUE, (0, -1, 0.3))
    quad(glow, S, [(-7.35, BOOTH_Y + 0.365, z0 + 0.45), (-7.05, BOOTH_Y + 0.365, z0 + 0.45), (-7.05, BOOTH_Y + 0.44, z0 + 0.68), (-7.35, BOOTH_Y + 0.44, z0 + 0.68)],
         WHITE, (0, 1, -0.3))
    for part in (mb, glow):
        shift(part, S.d(BOOTH_X, 0.0, 0.0))
        grow(part, S(BOOTH_X, BOOTH_Y, STAGE_Z), BOOTH_SCALE)
    return mb.build("DECO_SumoPikapBooth", parent=root), glow.build("DECO_SumoPikapGlow_booth", parent=root)

def build_dj(root):
    """The DJ behind the booth, 6 m of him (DJ_: he bobs about his origin, his feet) - the shared spectator's build
    (crowd_lib.dj): a hoodie, a cap turned back, headphones with lit cups (DJGLOW_), one hand up with its fingers
    spread, the other on the mixer. He looks at the turntable (+Y)."""
    mb, glow = MB(), MB()
    S = hall_side(SOUTH)
    origin = S(BOOTH_X, DJ_Y, STAGE_Z)
    CL.dj(mb, glow, random.Random(11), hoodie="7a4fc9", jeans="16223a", skin=SKIN[0], cap=BLK2, cup_glow=AMBER, phones=GRAPH, trim=WHITE)
    for part in (mb, glow):
        grow(part, (0.0, 0.0, 0.0), BOOTH_SCALE)
    return mb.build("DJ_SumoPikap", loc=origin, parent=root), glow.build("DJGLOW_SumoPikap", loc=origin, parent=root)

EQ_BARS, EQ_W, EQ_GAP, EQ_H = 16, 2.3, 0.5, 15.0

def build_screen(root):
    """The LED wall over the stage and its sixteen equalizer bars (EQ_: each grows and shrinks about its origin, its
    foot)."""
    mb = MB()
    S = hall_side(SOUTH)
    fbox(mb, S, -24.0, 24.0, 0.0, 0.6, -1.0, 16.0, GRAPH, skip=("-y",))
    quad(mb, S, [(-23.2, 0.63, -0.4), (23.2, 0.63, -0.4), (23.2, 0.63, 15.4), (-23.2, 0.63, 15.4)], PITCH, (0, 1, 0))
    objs = [mb.build("DECO_SumoPikapScreen", parent=root)]
    tints = (VIOLET, VIOLET, VIOLET2, VIOLET2, MAGENTA, VIOLET2, MAGENTA, PINK, MAGENTA, MAGENTA, AMBER, PINK, VIOLET2, MAGENTA, VIOLET, AMBER)
    total = EQ_BARS * EQ_W + (EQ_BARS - 1) * EQ_GAP
    for i in range(EQ_BARS):
        bar = MB()
        fbox(bar, ID, -EQ_W / 2, EQ_W / 2, 0.0, 0.22, 0.0, EQ_H, tints[i], skip=("-y", "bottom"))
        xc = -total / 2 + EQ_W / 2 + i * (EQ_W + EQ_GAP)
        objs.append(bar.build("EQ_SumoPikap_%02d" % (i + 1), loc=S(xc, 0.66, -0.2), parent=root))
    return objs

def build_podium(root):
    """What the turntable stands on: a flight case under its feet (aluminium edges, latches, handles, stencilled
    arrows), an octagonal tower with rings of light under that, four truss legs out to the dance floor."""
    mb, glow = MB(), MB()
    hx, hy, z0, z1 = CASE
    F = Fr(HC[0], HC[1])
    fbox(mb, F, -hx, hx, -hy, hy, z0, z1, FLAT_BLK, top=BLK2)
    e = 0.14                                              # the edge extrusions, proud of the panels
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            x0, x1 = sorted((sx * (hx - 0.5), sx * (hx + e)))
            y0, y1 = sorted((sy * (hy - 0.5), sy * (hy + e)))
            fbox(mb, F, x0, x1, y0, y1, z0 - 0.06, z1 + 0.06, ALU)
    for zc in (z0 + 0.3, -14.4, z1 - 0.3):                # bottom rail, the lid's seam, top rail
        for sy in (-1.0, 1.0):
            y0, y1 = sorted((sy * hy, sy * (hy + e * 0.7)))
            fbox(mb, F, -hx + 0.3, hx - 0.3, y0, y1, zc - 0.3, zc + 0.3, ALU2, skip=("-y" if sy > 0 else "+y",))
        for sx in (-1.0, 1.0):
            x0, x1 = sorted((sx * hx, sx * (hx + e * 0.7)))
            fbox(mb, F, x0, x1, -hy + 0.3, hy - 0.3, zc - 0.3, zc + 0.3, ALU2, skip=("-x" if sx > 0 else "+x",))
    def on_side(side, a, zc, w, hh, col, proud):
        """A plate on one of the case's four sides (0 front, 1 right, 2 back, 3 left) at a along it."""
        G = Fr(HC[0], HC[1], 0.0, 90.0 * side)
        depth = hy if side % 2 == 0 else hx
        quad(mb, G, [(a - w, -depth - proud, zc - hh), (a + w, -depth - proud, zc - hh), (a + w, -depth - proud, zc + hh), (a - w, -depth - proud, zc + hh)],
             col, (0, -1, 0))
    for side in range(4):
        length = hx if side % 2 == 0 else hy
        for a in ((-length * 0.6, 0.0, length * 0.6) if side % 2 == 0 else (-length * 0.45, length * 0.45)):
            on_side(side, a, -14.4, 0.9, 0.9, GRAPH, 0.12)       # a butterfly latch: its dish, its wings
            on_side(side, a, -14.4, 0.55, 0.22, CHROME, 0.16)
            on_side(side, a, -14.4, 0.16, 0.6, ALU_D, 0.19)
        for a in (-length * 0.3, length * 0.3):
            on_side(side, a, -17.2, 1.3, 0.55, BLK, 0.03)         # a handle in its recess
            on_side(side, a, -17.2, 1.0, 0.1, CHROME, 0.1)
        # THIS WAY UP: two arrows and a pink stripe.
        G = Fr(HC[0], HC[1], 0.0, 90.0 * side)
        depth = (hy if side % 2 == 0 else hx) + 0.03
        for a in (-length * 0.82, length * 0.82):
            quad(mb, G, [(a - 0.25, -depth, -18.6), (a + 0.25, -depth, -18.6), (a + 0.25, -depth, -17.0), (a - 0.25, -depth, -17.0)], WHITE, (0, -1, 0))
            mb.face([G(a - 0.75, -depth, -17.0), G(a + 0.75, -depth, -17.0), G(a, -depth, -15.9)], WHITE, hint=G.d(0, -1, 0))
        on_side(side, 0.0, -12.3, length * 0.5, 0.16, PINK, 0.03)
    # The tower under it and its rings of light.
    prism(mb, F, ngon(PODIUM_R, 8, 22.5), FLOOR_Z, z0 - 0.02, CONC1, cap=False)
    for q in range(8):
        a = 22.5 + 45.0 * q
        vx, vy, _ = pol(PODIUM_R, a, 0.0, HC)
        prism(mb, Fr(vx, vy), ngon(0.7, 6, a), FLOOR_Z, z0 - 0.02, CONC3, cap=False)
        for j, zr in enumerate((-36.0, -30.0, -24.0)):
            p, r = pol(PODIUM_R + 0.25, a, zr, HC), pol(PODIUM_R + 0.25, a + 45.0, zr, HC)
            lace(glow, p, r, 0.22, NEON[(q + j) % 2], trim=1.0, n=4)
    for (fx, fy), sx, sy in zip(truss_feet(), (-1, -1, 1, 1), (-1, 1, -1, 1)):
        truss(mb, (HC[0] + sx * (hx - 3.0), HC[1] + sy * (hy - 3.0), z0 - 0.2), (fx, fy, FLOOR_Z + 0.3), 1.8, 3.0, 0.12, ALU_DD, ALU_D)
        fbox(mb, Fr(fx, fy), -1.4, 1.4, -1.4, 1.4, FLOOR_Z, FLOOR_Z + 0.3, GRAPH, skip=("bottom",))
    return mb.build("DECO_SumoPikapPodium", parent=root), glow.build("DECO_SumoPikapGlow_podium", parent=root)

# ================================================================ the rig over it, the lights, the people
CLUSTER_Z = 17.2                                        # where the centre cluster hangs from, under the rig's hub
HUB_R = 6.0                                             # the small truss ring in the middle of the big one
LASER_AT = (0, 1, 3, 4, 5, 7)                           # the big ring's corners with a laser on them

def ring_corner(k, r=TRUSS_R, z=TRUSS_Z):
    return pol(r, 22.5 + 45.0 * k, z, HC)

def build_rig(root):
    """The lighting rig: an octagonal truss ring 21 m over the deck on chain hoists, four spokes in to a hub ring the
    centre cluster hangs from, moving heads, cans, blinders, laser boxes, two line arrays - and the moving heads on the
    dance floor the beams come from."""
    tr, fx, glow = MB(), MB(), MB()
    for k in range(8):
        a, b = V(ring_corner(k)), V(ring_corner(k + 1))
        truss(tr, tuple(a), tuple(b), 1.4, 2.25, 0.09, ALU_DD, ALU_D)
        fbox(tr, Fr(a.x, a.y), -0.55, 0.55, -0.55, 0.55, TRUSS_Z - 0.6, TRUSS_Z + 1.0, GRAPH)              # the corner's block
        tube(tr, (a.x, a.y, TRUSS_Z + 1.9), (a.x, a.y, CEIL_Z), 0.05, 0.05, 3, [BLK2])                   # its chain and motor
        fbox(tr, Fr(a.x, a.y), -0.28, 0.28, -0.28, 0.28, TRUSS_Z + 1.0, TRUSS_Z + 1.9, YEL, top=BLK2, skip=("bottom",))
        h0, h1 = V(pol(HUB_R, 22.5 + 45.0 * k, TRUSS_Z, HC)), V(pol(HUB_R, 67.5 + 45.0 * k, TRUSS_Z, HC))
        truss(tr, tuple(h0), tuple(h1), 1.0, 2.3, 0.07, ALU_DD, ALU_D)
        # Two moving heads under each side, looking in and down.
        side = b - a
        for t in (0.27, 0.73):
            p = a + side * t
            inward = (V((HC[0], HC[1], TRUSS_Z)) - p).normalized()
            F = Fr(p.x, p.y, 0.0, math.degrees(math.atan2(side.y, side.x)))
            fbox(fx, F, -0.45, 0.45, -0.3, 0.3, TRUSS_Z - 1.3, TRUSS_Z - 0.72, BLK3, top=GRAPH)
            for sx in (-1.0, 1.0):
                x0, x1 = sorted((sx * 0.4, sx * 0.5))
                fbox(fx, F, x0, x1, -0.12, 0.12, TRUSS_Z - 2.0, TRUSS_Z - 1.3, GRAPH, skip=("top",))
            aim = (inward * 0.72 + V((0, 0, -0.7))).normalized()
            c = V((p.x, p.y, TRUSS_Z - 1.85))
            tube(fx, tuple(c - aim * 0.45), tuple(c + aim * 0.6), 0.33, 0.36, 8, [BLK2, BLK3], cap0=BLK3)
            lathe(glow, tuple(c + aim * 0.61), tuple(aim), [(0.3, 0.0), (0.0, 0.0)], 8, [NEON[(2 * k + (0 if t < 0.5 else 1)) % 6]])
    for q in range(4):                                    # the spokes, two cans under each
        a = 90.0 * q
        p0, p1 = V(pol(TRUSS_R * math.cos(math.pi / 8) - 0.9, a, TRUSS_Z, HC)), V(pol(HUB_R * math.cos(math.pi / 8) + 0.7, a, TRUSS_Z, HC))
        truss(tr, tuple(p0), tuple(p1), 1.2, 2.3, 0.08, ALU_DD, ALU_D)
        tube(tr, tuple(p1 + V((0, 0, 0.75))), (p1.x, p1.y, CEIL_Z), 0.05, 0.05, 3, [BLK2])
        for t in (0.35, 0.7):
            c = p0 + (p1 - p0) * t
            tube(fx, (c.x, c.y, TRUSS_Z - 0.55), (c.x, c.y, TRUSS_Z - 1.5), 0.28, 0.4, 8, [BLK3, BLK2], cap0=GRAPH)
            disc(glow, 0.34, 8, WARM, TRUSS_Z - 1.51, c=(c.x, c.y), hint=DOWN)
        # A blinder under the hub, looking out.
        F = Fr(p1.x, p1.y, 0.0, a - 90.0)                 # y out from the middle
        fbox(fx, F, -0.9, 0.9, -1.0, -0.72, TRUSS_Z - 1.7, TRUSS_Z - 0.6, BLK3)
        for bx in (-0.45, 0.45):
            for bz in (-1.43, -0.87):
                quad(glow, F, [(bx - 0.3, -0.69, TRUSS_Z + bz - 0.2), (bx + 0.3, -0.69, TRUSS_Z + bz - 0.2), (bx + 0.3, -0.69, TRUSS_Z + bz + 0.2),
                               (bx - 0.3, -0.69, TRUSS_Z + bz + 0.2)], WARM2, (0, 1, 0))
    # The centre cluster's hoist under the hub, its chain down to the cluster's bridle.
    fbox(fx, Fr(HC[0], HC[1]), -0.5, 0.5, -0.5, 0.5, TRUSS_Z - 1.3, TRUSS_Z - 0.5, GRAPH)
    tube(fx, (HC[0], HC[1], CLUSTER_Z + 0.05), (HC[0], HC[1], TRUSS_Z - 1.3), 0.07, 0.07, 5, [BLK2])
    for q in range(4):
        e = V(pol(HUB_R * math.cos(math.pi / 8) - 0.4, 90.0 * q, TRUSS_Z - 0.35, HC))
        lace(fx, (HC[0], HC[1], TRUSS_Z - 0.9), tuple(e), 0.06, ALU_DD, trim=0.3)
    # The laser boxes under six of the corners, each with its lens to the middle.
    for k in LASER_AT:
        c = ring_corner(k)
        F = Fr(c[0], c[1], 0.0, 22.5 + 45.0 * k + 180.0)  # x in to the middle
        fbox(fx, F, 0.3, 1.3, -0.4, 0.4, TRUSS_Z - 1.25, TRUSS_Z - 0.62, GRAPH, top=BLK3)
        quad(glow, F, [(1.32, -0.2, TRUSS_Z - 1.08), (1.32, 0.2, TRUSS_Z - 1.08), (1.32, 0.2, TRUSS_Z - 0.8), (1.32, -0.2, TRUSS_Z - 0.8)], GREEN, (1, 0, 0))
    # The line arrays under the two southern diagonal sides: seven boxes each, curling in under themselves.
    for k in (SW, SE):
        mid = (V(ring_corner(k)) + V(ring_corner(k + 1))) / 2
        hdir = (V((HC[0], HC[1], mid.z)) - mid).normalized()
        top = mid + V((0, 0, -1.3))
        beam(fx, tuple(top - hdir * 0.9), tuple(top + hdir * 0.9), 3.3, 0.22, GRAPH2)
        for sx in (-1.0, 1.0):
            sidev = hdir.cross(V((0, 0, 1))) * (1.2 * sx)
            tube(fx, tuple(top + sidev + V((0, 0, 0.1))), tuple(mid + sidev + V((0, 0, -0.45))), 0.04, 0.04, 3, [BLK2])
        for i in range(7):
            tilt = math.radians(4.0 + 6.5 * i)
            d = hdir * math.cos(tilt) - V((0, 0, 1)) * math.sin(tilt)
            c = top - V((0, 0, 0.7 + 1.04 * i)) - hdir * (0.05 * i * i)
            beam(fx, tuple(c - d * 0.8), tuple(c + d * 0.8), 3.0, 0.94, BLK3 if i % 2 == 0 else BLK2, top=GRAPH)
    # The moving heads on the dance floor (their beams are BEAM_).
    for (hr, ha) in HEADS:
        x, y, _ = pol(hr, ha, 0.0, HC)
        F = Fr(x, y, FLOOR_Z, ha)                         # x out from the middle
        fbox(fx, F, -0.9, 0.9, -0.9, 0.9, 0.0, 0.5, BLK3, top=GRAPH, skip=("bottom",))
        for sy in (-1.0, 1.0):
            y0, y1 = sorted((sy * 0.6, sy * 0.75))
            fbox(fx, F, -0.2, 0.2, y0, y1, 0.5, 1.6, GRAPH, skip=("bottom",))
        tube(fx, F(0.1, 0.0, 0.8), F(-0.25, 0.0, 2.0), 0.5, 0.5, 10, [BLK2, BLK3], cap0=BLK3)
    return [tr.build("DECO_SumoPikapTruss", parent=root), fx.build("DECO_SumoPikapRig", parent=root)], glow.build("DECO_SumoPikapGlow_rig", parent=root)

def build_cluster(root):
    """The centre cluster hung from the rig's hub, 13 m over the deck (SPK_: it pumps on the beat about its origin,
    where it hangs from): six cabinets back to back in a ring, a cone and a horn each, a frame and its bridle over
    them, a strip of light on each and a ring of it underneath (SPKGLOW_)."""
    mb, glow = MB(), MB()
    for k in range(6):
        T = Fr(0.0, 0.0, 0.0, 60.0 * k)
        cbox(mb, T, -1.1, 1.1, 1.95, 3.25, -3.9, -0.5, WOOD1 if k % 2 == 0 else WOOD2, top=WOOD2, bevel=0.08, corner=0.12, bevel_col=GRAPH, bottom=BLK)
        driver(mb, T, 0.0, 3.25, -2.85, 0.8)
        horn(mb, T, 0.0, 3.25, -1.3, 0.8, 0.42)
        quad(glow, T, [(-0.95, 3.28, -3.84), (0.95, 3.28, -3.84), (0.95, 3.28, -3.74), (-0.95, 3.28, -3.74)], VIOLET2 if k % 2 == 0 else (AMBER if k == 3 else MAGENTA), (0, 1, 0))
        lace(mb, pol(2.6, 60.0 * k + 30.0, -0.24), (0.0, 0.0, 0.0), 0.05, ALU_DD, trim=0.05)
    prism(mb, ID, ngon(3.3, 6, 30.0), -0.46, -0.24, GRAPH, top=GRAPH2, bottom=BLK3)
    flat_ring(glow, 2.25, 2.7, lin(0.0, 360.0, 12), VIOLET2, -3.96, hint=DOWN)
    origin = (HC[0], HC[1], CLUSTER_Z)
    return mb.build("SPK_SumoPikap_5", loc=origin, parent=root), glow.build("SPKGLOW_SumoPikap_5", loc=origin, parent=root)

def build_lasers(root):
    """Laser fans from the rig's corners across the hall, over the deck (LASER_: each sweeps about its origin)."""
    out = []
    for n, k in enumerate(LASER_AT, 1):
        c = V(ring_corner(k, TRUSS_R - 1.4, TRUSS_Z - 0.94))
        mb = MB()
        toward = 22.5 + 45.0 * k + 180.0
        tilt = math.radians(8.0)
        for off in (-13.0, 0.0, 13.0):
            a = math.radians(toward + off)
            d = V((math.cos(a) * math.cos(tilt), math.sin(a) * math.cos(tilt), -math.sin(tilt)))
            tube(mb, tuple(d * 0.4), tuple(d * 84.0), 0.045, 0.045, 3, [(MAGENTA, VIOLET2, MAGENTA, AMBER, CYAN, VIOLET2)[n - 1]])
        out.append(mb.build("LASER_SumoPikap_%d" % n, loc=tuple(c), parent=root))
    return out

def build_beams(root):
    """The light cones from the dance floor's moving heads up past the deck (BEAM_: each sways about its origin)."""
    out = []
    tints = (WARM, VIOLET2, MAGENTA, WARM, VIOLET2, AMBER, MAGENTA)
    leans = (12.0, 9.0, 14.0, 11.0, 13.0, 8.0, 12.5)
    for k, (hr, ha) in enumerate(HEADS):
        F = Fr(0.0, 0.0, 0.0, ha)
        t = math.radians(leans[k])
        d = V(F.d(-math.sin(t), 0.0, math.cos(t)))
        mb = MB()
        tube(mb, tuple(d * 0.2), tuple(d * 68.0), 0.4, 3.2, 8, [tints[k]])
        x, y, _ = pol(hr, ha, 0.0, HC)
        head = Fr(x, y, FLOOR_Z, ha)(-0.25, 0.0, 2.0)
        out.append(mb.build("BEAM_SumoPikap_%d" % (k + 1), loc=head, parent=root))
    return out

CROWD_POSES = ("cheer", "cheer", "wave", "stand", "clap", "cheer", "point")

def person(mb, glow, rnd, x, y, z, k, lod):
    """One of the crowd (the shared spectator, crowd_lib): turned to the turntable, most with their hands up, a glow
    stick for some - in the club's own light."""
    look = CL.look(rnd, shirts=SHIRT, skins=SKIN, pants=("16223a", "1e2e52", "2a2a2e", "18181a", "4a4d55"),
                   hairs=("1c1c1e", WOOD1, WOOD3, WOOD2), shoes=(BLK2, WHITE, BLK3))
    CL.spectator(mb, x, y, z, rnd=rnd, look_at=HC, pose=rnd.choice(CROWD_POSES), lod=lod, look=look,
                 glow=glow if rnd.random() < 0.3 else None, glow_col=NEON[k % 6])

def build_crowd(root):
    """The dancers, in three groups the rig bobs out of step (CROWD_, their glow sticks CROWDGLOW_): the dance floor
    (thickest before the stage and round the podium), the gallery, two behind the bar."""
    rnd = random.Random(1977)
    bodies, sticks = [MB(), MB(), MB()], [MB(), MB(), MB()]
    count = [0]
    def add(x, y, z, facing, lod=1):
        g = count[0] % 3
        person(bodies[g], sticks[g], rnd, x, y, z, count[0], lod)
        count[0] += 1
    S = hall_side(SOUTH)
    stage_front = S(0.0, STAGE_DEPTH)[1]
    keep_off = [(fx, fy, 3.0) for fx, fy in truss_feet()] + [pol(hr, ha, 0.0, HC)[:2] + (2.2,) for hr, ha in HEADS] + CASES_KEEP_OFF
    step = 1.6
    n = int(GALLERY_IN / step)
    for ix in range(-n, n + 1):
        for iy in range(-n, n + 1):
            x, y = HC[0] + ix * step + rnd.uniform(-0.35, 0.35), HC[1] + iy * step + rnd.uniform(-0.35, 0.35)
            if not in_hall(x, y, GALLERY_IN - 2.5):
                continue
            r = math.hypot(x - HC[0], y - HC[1])
            if r < PODIUM_R + 2.2 or (y < stage_front + 1.6 and abs(x - HC[0]) < STAGE_HALF + 1.5):
                continue
            if any(math.hypot(x - kx, y - ky) < kr for kx, ky, kr in keep_off):
                continue
            before_stage = max(0.0, 1.0 - (y - stage_front) / 22.0) if abs(x - HC[0]) < STAGE_HALF + 6.0 else 0.0
            round_podium = max(0.0, 1.0 - (r - PODIUM_R) / 14.0)
            if rnd.random() < 0.05 + 0.3 * before_stage + 0.12 * round_podium:
                add(x, y, FLOOR_Z, 0.0)
    floor_count = count[0]
    for k in range(8):
        if k == SOUTH:
            continue
        W = hall_side(k)
        gy = 2.0
        while gy < GALLERY_D - 1.3:
            half = HALL_HALF - (HALL_HALF - GALLERY_HALF) * gy / GALLERY_D - 1.0
            gx = -half
            while gx < half:
                x, y = gx + rnd.uniform(-0.4, 0.4), gy + rnd.uniform(-0.4, 0.4)
                gx += 1.7
                if k in SPEAKER_SIDES and abs(x - SPEAKER_CFG[k]["dx"]) < 5.3 and 2.3 < y < 10.7:
                    continue                              # the tower's riser
                if k == NORTH and abs(x) < 15.5 and y < 9.2:
                    continue                              # the bar
                if rnd.random() < 0.08 + 0.14 * (y / GALLERY_D):
                    wx, wy, _ = W(x, y)
                    add(wx, wy, GALLERY_Z, 45.0 + 45.0 * k + 90.0, lod=2)
            gy += 1.7
    W = hall_side(NORTH)
    for bx in (-6.0, 5.0):
        wx, wy, _ = W(bx, 3.6)
        add(wx, wy, GALLERY_Z, 180.0, lod=2)
    objs = []
    for g, tag in enumerate("abc"):
        objs.append(bodies[g].build("CROWD_SumoPikap_" + tag, parent=root))
        objs.append(sticks[g].build("CROWDGLOW_SumoPikap_" + tag, parent=root))
    return objs, floor_count, count[0] - floor_count

# ================================================================ starts and markers
def spawn_list():
    """Eight starts on the record, opposite pairs first: each faces in past the spindle (5 m off it) the way the
    record turns, so the first seconds are a swirl round the middle, not eight noses on one pole."""
    out = []
    t = math.radians(24.0)
    for a in (22.5, 202.5, 112.5, 292.5, 67.5, 247.5, 157.5, 337.5):
        x, y, _ = pol(SPAWN_R, a)
        ar = math.radians(a)
        inward, along = (-math.cos(ar), -math.sin(ar)), (math.sin(ar), -math.cos(ar))
        out.append((x, y, 0.3, inward[0] * math.cos(t) + along[0] * math.sin(t), inward[1] * math.cos(t) + along[1] * math.sin(t)))
    return out

SPAWNS = spawn_list()
DROP_AT = arm_point(STYLUS_UV[0], STYLUS_UV[1], SWING_DROP)
END_AT = arm_point(STYLUS_UV[0], STYLUS_UV[1], SWING_END)

def build_markers(root):
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    for i, (x, y, z, fx, fy) in enumerate(SPAWNS, 1):
        mk("MK_SPAWN_%d" % i, (x, y, z), face_dir_deg(fx, fy), parent=root)
    # The tonearm: its pivot, the stylus at rest / where it comes down / where it lifts, the tube's bend, the head's
    # tip and the counterweight's end (Unity reads the swing and builds the arm's colliders from these).
    mk("MK_PIKAP_PIVOT", (PIVOT[0], PIVOT[1], 0.0), parent=root)
    mk("MK_PIKAP_STYLUS", arm_point(STYLUS_UV[0], STYLUS_UV[1]), parent=root)
    mk("MK_PIKAP_DROP", DROP_AT, parent=root)
    mk("MK_PIKAP_END", END_AT, parent=root)
    mk("MK_PIKAP_BEND", arm_point(TUBE_LEN, 0.0, z=ARM_Z), parent=root)
    mk("MK_PIKAP_HEAD", arm_point(HEAD_UV[0], HEAD_UV[1], z=ARM_Z), parent=root)
    mk("MK_PIKAP_TAIL", arm_point(-TAIL, 0.0, z=ARM_Z), parent=root)
    # One dot of each group of the LED ring, in the order the mesh has them (Unity finds which way round that is).
    for tag, a in zip("ABC", (1.5, 4.5, 7.5)):
        mk("MK_PIKAP_CHASE_" + tag, pol(19.02, a, 0.05), parent=root)
    # Where the lights go.
    mk("MK_PIKAP_STROBE", (STROBE[0] + 1.7 * math.cos(math.radians(45.0)), STROBE[1] + 1.7 * math.sin(math.radians(45.0)), 0.9), parent=root)
    mk("MK_PIKAP_TARGET", (TARGET[0], TARGET[1], 1.45), parent=root)
    mk("MK_PIKAP_RAIL", (PX1 - 2.4, (RAIL_Y0 + RAIL_Y1) / 2, 2.6), parent=root)
    mk("MK_PIKAP_HALL", (HC[0], HC[1], 0.0), parent=root)
    mk("MK_PIKAP_BOOTH", hall_side(SOUTH)(BOOTH_X, BOOTH_Y + 5.0, STAGE_Z + 4.0), parent=root)
    for i, a in enumerate((60.0, 180.0, 300.0), 1):
        mk("MK_PIKAP_KEY_%d" % i, pol(TRUSS_R * 0.6, a, TRUSS_Z - 1.0, HC), parent=root)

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

def off_deck(x, y):
    """How far outside the deck's outline a point is (0 or less: over the deck)."""
    dx = max(PX0 + PCORN - x, 0.0, x - (PX1 - PCORN))
    dy = max(PY0 + PCORN - y, 0.0, y - (PY1 - PCORN))
    return math.hypot(dx, dy) - PCORN

FALL_BAND = (-3.4, 7.0)                                  # the heights a car knocked off still passes (SumoMode: out at -3)
FALL_REACH = 22.0                                        # and how far out from the edge it gets by then

def check(report):
    """What the play needs of the model: said here so a slip in the drawing fails the build, not a round."""
    problems = []
    names = [o.name for o in bpy.data.objects]
    if len(set(names)) != len(names) or any("." in n for n in names):
        problems.append("object names not unique")
    light = ("BEAM_", "LASER_")
    on_deck = ("ARM_", "LAMP_", "SPIN_", "BRK_")
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        if len(o.data.polygons) == 0:
            problems.append("no faces in " + o.name)
            continue
        if any(p.area < 1e-7 for p in o.data.polygons):
            problems.append("degenerate face in " + o.name)
        pts = [o.matrix_world @ v.co for v in o.data.vertices]
        solid = o.name.startswith(("ROAD_", "SOLID_", "COL_"))
        if solid:
            low = min(p.z for p in pts)
            if low < -0.05:
                problems.append("%s reaches below the deck (%.2f): a car could land on it" % (o.name, low))
            if o.name not in ("SOLID_SumoPikapArmBase", "COL_SumoPikapArmTower"):
                # Nothing fixed stands in the arm's way: under the tube 0.52 m at most, under the head 0.2 m.
                for p in pts:
                    dx, dy = p.x - PIVOT[0], p.y - PIVOT[1]
                    r = math.hypot(dx, dy)
                    if r > ARM_REACH or r < 2.0:
                        continue
                    head = r > TUBE_LEN - 1.0
                    bearing = math.degrees(math.atan2(dy, dx)) % 360.0
                    if 270.0 - SWING_END - (9.0 if head else 3.0) <= bearing <= 273.0 and p.z > (0.2 if head else 0.52):
                        problems.append("%s stands in the tonearm's sweep (%.2f m up, %.1f m from the pivot)" % (o.name, p.z, r))
                        break
            continue
        if o.name.startswith(light + on_deck):
            continue
        # Looked at only: nothing of it where a car knocked off the deck still is.
        hit = sum(1 for p in pts if 0.3 < off_deck(p.x, p.y) < FALL_REACH and FALL_BAND[0] < p.z < FALL_BAND[1])
        if hit:
            problems.append("%s: %d points where a falling car still is" % (o.name, hit))
    if len([n for n in names if n.startswith("MK_SPAWN_")]) != 8:
        problems.append("eight starts expected")
    for i, a in enumerate(SPAWNS):
        if math.hypot(a[0], a[1]) > REC_R - 2.0:
            problems.append("start %d is not well on the record" % (i + 1))
        l = math.hypot(a[3], a[4])
        if any(off_deck(a[0] + a[3] / l * d, a[1] + a[4] / l * d) > -1.0 for d in (2.0, 4.0, 6.0, 8.0)):
            problems.append("start %d faces the edge" % (i + 1))
        for b in SPAWNS[i + 1:]:
            if math.hypot(a[0] - b[0], a[1] - b[1]) < 3.6:
                problems.append("starts closer than 3.6 m")
    if not (5.0 < SWING_DROP < SWING_END < 80.0):
        problems.append("the tonearm's swing is out of order: %.1f, %.1f" % (SWING_DROP, SWING_END))
    report["problems"] = problems
    return problems

def flat(*things):
    out = []
    for t in things:
        if isinstance(t, (list, tuple)):
            out += flat(*t)
        elif hasattr(t, "name"):
            out.append(t)
    return out

def main():
    L.new_scene()
    root = mk("ARENA_pikap", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    made = []
    made += flat(build_plinth(root), build_lip(root), build_edge_lights(root), build_well(root), build_platter_floor(root), build_body(root))
    made += flat(build_record(root), build_platter(root), build_spindle(root))
    made += flat(build_strobe(root), build_pads(root), build_adapter(root), build_pitch(root), build_target(root, DROP_AT),
                 build_arm_base(root), build_cue(root), build_deck_lamps(root), build_marks(root), build_tonearm(root))
    for n, (x, y) in enumerate(LOOSE, 1):
        made.append(build_adapter45(root, n, (x, y, 0.0)))
    made += flat(build_hall(root), build_tiles(root), build_stage(root), build_floor_cases(root), build_booth(root), build_dj(root), build_screen(root),
                 build_podium(root))
    for n, k in enumerate(SPEAKER_SIDES, 1):
        made += flat(build_speaker(root, n, k))
    made += flat(build_rig(root), build_cluster(root), build_lasers(root), build_beams(root))
    crowd, on_floor, on_gallery = build_crowd(root)
    made += crowd
    build_markers(root)
    assert not L._P["new"], "palette untouched"

    bpy.context.view_layer.update()
    per, total = L.stats()
    groups = {}
    for name, tris in per.items():
        key = name.split("_")[0]
        g = groups.setdefault(key, [0, 0])
        g[0] += 1
        g[1] += tris
    deck = sum(t for n, t in per.items() if n.startswith(("ROAD_", "SOLID_", "COL_", "SPIN_", "ARM_", "LAMP_", "BRK_"))
               or n in ("DECO_SumoPikapWell", "DECO_SumoPikapBody", "DECO_SumoPikapGlow_body", "DECO_SumoPikapGlow_edge", "DECO_SumoPikapGlow_strobe",
                        "DECO_SumoPikapMarks_paint", "DECO_SumoPikapMarks_decals"))
    report = dict(fbx=OUT_FBX, tris_total=total, tris_turntable=deck, tris_club=total - deck, objects=len(per),
                  by_prefix={k: dict(objects=v[0], tris=v[1]) for k, v in sorted(groups.items())}, per_object=per,
                  spawns=[list(s) for s in SPAWNS], rmax=SPAWN_R, crowd=dict(dance_floor=on_floor, gallery=on_gallery),
                  plan=dict(deck=[PX0, PX1, PY0, PY1], deck_corner=PCORN, record_r=REC_R, platter_r=PLAT_R, well_r=WELL_R, label_r=LABEL_R,
                            ledge_front_back=PY1 - WELL_R, ledge_left=-PX0 - WELL_R, arm_board=PX1 - WELL_R, lip=[LIP_W, LIP_H],
                            pivot=list(PIVOT), arm_pivot_to_stylus=EFF_LEN, arm_reach=ARM_REACH, arm_underside=ARM_Z - TUBE_R,
                            swing_to_drop_deg=SWING_DROP, swing_to_end_deg=SWING_END, drop_at=list(DROP_AT), end_at=list(END_AT),
                            rail_y=[RAIL_Y0, RAIL_Y1], hall_centre=list(HC), hall_r=HALL_R, floor_z=FLOOR_Z, gallery_z=GALLERY_Z, stage_z=STAGE_Z,
                            truss=[TRUSS_R, TRUSS_Z], cluster_z=CLUSTER_Z, fall_band=list(FALL_BAND), fall_reach=FALL_REACH),
                  bounds={o.name: bounds(o) for o in bpy.data.objects if o.type == "MESH" and o.name.startswith(("ROAD_", "SOLID_", "COL_", "ARM_", "BRK_"))})
    problems = check(report)
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    if problems:
        json.dump(report, open(OUT_REPORT, "w"), indent=1)
        raise RuntimeError("SumoPikap: " + "; ".join(problems))
    export_fbx(OUT_FBX)
    json.dump(report, open(OUT_REPORT, "w"), indent=1)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
    print("PIKAP TRIS", total, "turntable", deck, "club", total - deck, "OBJECTS", len(per), "CROWD", on_floor, on_gallery)

main()
