"""
The formula car (race), built from nothing: an open-wheel single-seater of the ground-effect years, with a halo.

  blender -b --python gen_race.py -- <out .blend>

race_shell.py holds the skin and brings real metres to the game's size; A() below does the same for everything that is not the skin.
Round things (wheels, helmet, steering wheel, exhaust) are given in the game's own metres. No lettering, badges or numbers.
"""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carparts as cp
import carwheels as cw
import cargrid as cg
import carfit as fit
import race_shell as S
from caratlas import Atlas, KIND, GLOSS
from cargrid import Part, picture, sheet, lerp, sm
from race_shell import YS, R, UP, LO, PO, CK1, CQ, CJ, AXF, AXR, WR, SX, SY, SZ

Geo, A = cp.Geo, S.at
NAME = "race"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None


class Mine(Atlas):
    """This car's own pictures."""

    def _lamp(self, s, t):
        """A strip of light: five cells one over the other, each a bright pool in a dark frame."""
        a = (t * 5) % 1
        v = .16 + .70 * np.clip(1 - np.hypot((s - .5) * 1.7, (a - .5) * 1.7), 0, 1)
        c = v[..., None] * np.array((.95, 1.0, 1.06))
        return self._mix(c, (.02, .02, .022), 1 - self._band(s, .06, .94, .04) * self._band(a, .07, .93, .06))

    def _led(self, s, t, col, n):
        a = (t * n) % 1
        v = .35 + .75 * np.clip(1 - np.hypot((s - .5) * 1.5, (a - .5) * 1.5), 0, 1)
        return self._mix(np.array(col) * v[..., None], (.015, .012, .012), 1 - self._band(s, .06, .94, .04) * self._band(a, .06, .94, .05))

    def _tread(self, s, t):
        """A slick: no grooves, a paler worn band."""
        return np.repeat((.016 + .010 * self._band(t, .12, .88, .10) + .0015 * np.sin(t * 90))[..., None], 3, 2)

    def _tail(self, s, t):
        return self._led(s, t, (.62, .014, .012), 6)

    def _turn(self, s, t):
        return self._led(s, t, (.80, .24, .012), 3)


cp.reset()
ATLAS = Mine(NAME)
KIND.update(Halo=GLOSS, Helmet=GLOSS, Visor=GLOSS)
cg.materials(ATLAS, TrimGrey=((.030, .031, .033), 0.0, .70), Trim=((.0145, .0148, .0165), 0.0, .55), Halo=((.012, .012, .014), 0.0, .3),
             Helmet=((.80, .80, .78), 0.0, .3), HelmetBand=((.55, .030, .022), 0.0, .3), Visor=((.010, .013, .020), 0.0, .1), Suit=((.050, .052, .060), 0.0, .9),
             TyreBand=((.80, .56, .035), 0.0, .7), Plank=((.090, .062, .040), 0.0, .9), Rim=((.62, .64, .66), .8, .30))
root = cp.empty(NAME)
body = cp.empty("body_", root)                                     # stands in until the body's own mesh is built
KEEP_ = []


def named(P, name):
    KEEP_.append((P, name))


def loft(g, rings, m, angle=35, caps=True):
    vr = [[g.bm.verts.new(p) for p in r] for r in rings]                # the ends share the sides' points, or half of them face inward
    n = len(vr[0])
    fs = [g._face((a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]), m) for a, b in zip(vr, vr[1:]) for j in range(n)]
    if caps:
        fs += [g._face(vr[0], m), g._face(vr[-1], m)]
    fs = [f for f in fs if f]
    g.solid(fs)
    g.shade(angle, [f for f in fs if f.is_valid])
    return fs


FOIL = [(0, 0), (.035, .55), (.14, .95), (.35, 1.0), (.65, .70), (1, .12), (1, -.12), (.65, -.45), (.35, -.75), (.14, -.80), (.035, -.50)]


def wing(g, spans, line, thick, m, tip=None):
    """An element: line(s, u) -> (point, normal) at span s, chord share u; both already in the game's metres."""
    rings = []
    for s in spans:
        ring = []
        for u, v in FOIL:
            p, n = line(s, u)
            ring.append(p + n * v * thick * (tip if tip and abs(s) > 1.6 else 1))
        rings.append(ring)
    return loft(g, rings, m, 40)


def both(g, build):
    h = Geo()
    build(h)
    g.both(h)
    h.bm.free()


# ---- the skin --------------------------------------------------------------------------------------------------------------
skin = cg.Skin(S)
ck, box, inn, ec, end = R["ck"], R["box"], R["in"], R["ec"], len(YS) - 1
UPx = [[None if ck < r < box and c < CK1 else p for c, p in enumerate(row)] for r, row in enumerate(UP)]
skin.add(UPx, "up")
skin.add(LO[:inn + 1], "low")
TOE = A(0, S.Y_NOSE - .003, .195)                                      # the nose's blunt end closed
skin.add([[TOE] * len(UP[0]), UP[0]], "toe")
skin.add([[TOE] * len(LO[0]), LO[0]], "toe")


def lip_row(d, back):
    """The pod's mouth rolled in: its edge moved d into the opening and 'back' rearward."""
    P = PO[0]
    out = []
    for i, p in enumerate(P):
        a, b = P[max(0, i - 1)], P[min(len(P) - 1, i + 1)]
        t = Vector((b.x - a.x, 0, b.z - a.z)).normalized()
        out.append(p + Vector((t.z, 0, -t.x)) * d + Vector((0, back, 0)))
    return out


LIP = [lip_row(.030, .070), lip_row(.022, .024), lip_row(.012, .004), lip_row(.004, -.001), PO[0]]
skin.add(LIP, "lip")
skin.add(PO, "pod")
skin.sharpen([r[CJ] for r in UP[inn:]])
skin.sharpen([r[CQ] for r in UP[:R["nc"]]])


def zone(f):
    _v, tag, r, c, sx = f
    if tag in ("pod", "lip"):
        return "door_L" if sx > 0 else "door_R"
    if tag == "toe" or r < R["tip"]:
        return "bumper_front"
    if tag == "up":
        return "bonnet" if r < R["nc"] else ("body" if r < ec else "boot")
    return "body"


skin.close(zone)
Z = skin.zones
low_dark = lambda fi: "Trim" if skin.F[fi][1] == "low" and skin.F[fi][3] >= 6 else "CarPaint"

# ---- the body: tub, cockpit sides, roll hoop -----------------------------------------------------------------------------------
B = Part()
skin.skin_part(B, Z["body"], low_dark, wall_mat="LampDark", flange=.014)
g = Geo()
# the tub's sides on behind the pods, with the bulkhead behind the driver
rows = [[p * 1 for p in r] for r in LO[inn:]]
for r in rows:
    for i, p in enumerate(r):
        p.x = max(0.0, p.x - .006)
        p.z -= .010 if i == 0 else 0
h = Geo()
h.grid(rows, "CarPaint", lambda c: (1, 0, -.4), smooth=True)
g.both(h)
h.bm.free()
bulk = [Vector((p.x * .97, p.y - .012, p.z - .010)) for p in UP[ec]] + [Vector((p.x * .97, p.y - .012, p.z)) for p in LO[-1][1:]]
g.poly([Vector((-p.x, p.y, p.z)) for p in reversed(bulk) if p.x > 1e-4] + bulk[:-1], "TrimGrey", (0, 1, 0))
# the nose's bulkhead behind its tip
t = R["tip"]
nose = [Vector((p.x * .95, p.y + .016, p.z - .010)) for p in UP[t]] + [Vector((p.x * .95, p.y + .016, p.z + .004)) for p in LO[t][1:]]
g.poly([Vector((-p.x, p.y, p.z)) for p in reversed(nose) if p.x > 1e-4] + nose[:-1], "TrimGrey", (0, -1, 0))
for s in (1, -1):
    for z in (.30, .37):
        g.cyl(A(s * .07, S.Y_TIP - .03, z), A(s * .07, S.Y_TIP + .05, z), .010, "EngineBright", 8)
# the roll hoop's face with the engine's air intake
C0 = Vector((0, 0, .952 * SZ))
yb = UP[box][0].y
arc = [Vector((-p.x, p.y, p.z)) for p in reversed(UP[box][1:CK1 + 1])] + UP[box][:CK1 + 1]
nb = 6
foot = [Vector((lerp(arc[-1].x, arc[0].x, i / nb), yb, arc[0].z - .030)) for i in range(nb + 1)]
poly_ = arc + foot[1:-1]


def ray(a):
    """The hoop's outline met from the mouth's middle along the angle a."""
    d, best = (math.cos(a), math.sin(a)), None
    for p, q in zip(poly_, poly_[1:] + poly_[:1]):
        ex, ez, px, pz = q.x - p.x, q.z - p.z, p.x, p.z - C0.z
        det = d[1] * ex - d[0] * ez
        if abs(det) > 1e-9:
            k, u = (pz * ex - px * ez) / det, (d[0] * pz - d[1] * px) / det
            if k > 0 and -1e-6 <= u <= 1 + 1e-6:
                best = max(best or 0, k)
    return Vector((d[0] * best, yb, C0.z + d[1] * best))


loop = [ray(2 * math.pi * k / 40 + .01) for k in range(40)]


def mouth(k, y):
    """The opening: the hoop's own outline drawn in toward its middle (k 1: the outline), so that it never comes through the skin."""
    f = lerp(.70, 1, k)
    return [Vector((p.x * f, y, C0.z + (p.z - C0.z) * f)) for p in loop]


rings = [loop, mouth(.55, yb - .016), mouth(.20, yb - .022), mouth(.05, yb - .018), mouth(0, yb - .004)]
g.grid(rings, "CarPaint", (0, -1, 0), closed=True)
g.grid([[p + Vector((0, .006, 0)) for p in r] for r in rings[:3]], "LampDark", (0, 1, 0), closed=True)
g.grid([mouth(0, yb - .004), mouth(-1.0, yb + .16)], "LampDark", lambda c: (-c.x, 0, C0.z - c.z), closed=True)
g.poly(mouth(-1.0, yb + .16), "LampDark", (0, -1, 0))
B.geo(g)
B.build("body", root)
bpy.data.objects.remove(body)
body = bpy.data.objects["body"]

# ---- panels off the skin --------------------------------------------------------------------------------------------------------
FW = skin.panel(Z["bumper_front"], low_dark, wall_mat="LampDark")
skin.panel(Z["bonnet"], "CarPaint", wall_mat="LampDark").build("body_panel_bonnet", body)
BOOT = skin.panel(Z["boot"], "CarPaint", wall_mat="LampDark")
g = Geo()                                                            # the cover's fin
top = lambda y: float(S.KEY["K0"][1](y))
fin = [(2.30, top(2.30) - .012), (2.62, .945), (2.90, .878), (3.10, .838), (3.20, .800), (3.20, top(3.20) - .012)] + [(y, top(y) - .012) for y in np.linspace(3.1, 2.4, 8)]
loft(g, [[A(x, y, z) for y, z in fin] for x in (-.0075, .0075)], "CarPaint", 30)
BOOT.geo(g)
DOOR = {s: skin.panel(Z["door_" + s], "CarPaint", wall_mat="LampDark", depth=.018, flange=.016) for s in "LR"}


def on_pod(y, c):
    """The pod's skin at a station y, column c (both may lie between the net's lines), and its outward normal."""
    r = min(max(np.interp(y, YS[inn:], range(len(PO))), 0), len(PO) - 1.001)
    c = min(max(c, 0), len(PO[0]) - 1.001)
    i, j = int(r), int(c)
    p00, p01, p10, p11 = PO[i][j], PO[i][j + 1], PO[i + 1][j], PO[i + 1][j + 1]
    p = p00.lerp(p01, c - j).lerp(p10.lerp(p11, c - j), r - i)
    return p, ((p01 - p00) + (p11 - p10)).cross((p10 - p00) + (p11 - p01)).normalized()


for s, m in (("L", False), ("R", True)):                             # seven louvres let the radiator's air out over the pod
    h = Geo()
    for k in range(7):
        y0 = 1.98 + .092 * k
        cs = np.linspace(2.0 - .10 * k, 6.6 - .22 * k, 7)
        q = [on_pod(y0, c) for c in cs], [on_pod(y0 + .066, c) for c in cs]
        up = [math.sin(math.pi * (i + .35) / 6.7) ** .5 * .017 for i in range(7)]
        low = [p + n * .0008 for p, n in q[0]]
        high = [p + n * u for (p, n), u in zip(q[1], up)]
        back = [p - n * .002 for p, n in q[1]]
        lead = [a.lerp(b, .5) + n * (.0042 if 0 < i < 6 else 0) for i, (a, b, (_p, n)) in enumerate(zip(low, high, q[1]))]
        h.grid([low, lead, high], "CarPaint", (0, 0, 1))
        h.grid([high, back], "LampDark", (0, 1, 0), smooth=False)
    k_ = Geo()
    k_.stamp(h, mirror=m)
    h.bm.free()
    DOOR[s].geo(k_)
    DOOR[s].build("body_panel_door_" + s, body)

# ---- nose tip with the front wing ---------------------------------------------------------------------------------------------------
X_T, R_T = .905, .085                                                # where the elements turn up; their radius
Y_L = S.T((0, -1.200), (.25, -1.170), (.6, -1.055), (1.0, -.905))
Y_E = S.T((0, -.520), (.3, -.470), (.7, -.455), (1.0, -.480))
AMP = S.T((0, .150), (.16, .178), (.40, .180), (.70, .150), (1.0, .125))
BASE = S.T((0, .118), (.30, .108), (.72, .088), (1.0, .090))


def span(s):
    """s 0..1 the flat part, 1..2 the turn up into the end plate -> x, rise, turn."""
    if s <= 1:
        return s * X_T, 0.0, 0.0
    a = (s - 1) * math.pi / 2 * .93
    return X_T + R_T * math.sin(a), R_T * (1 - math.cos(a)), a


def element(c0, c1, drop):
    def line(s, u):
        x, up, a = span(abs(s))
        c = c0 + (c1 - c0) * u
        p = A(math.copysign(x, s) if s else 0, lerp(Y_L(x), Y_E(x), c), BASE(x) + AMP(x) * (.12 * c + .88 * c * c) + drop * (1 - u) ** 1.5 + up)
        return p, Vector((-math.copysign(math.sin(a), s), 0, math.cos(a)))
    return line


g = Geo()
TIP = [1.25, 1.5, 1.75, 2.0]
flat = [.14, .28, .42, .56, .70, .85, 1.0]
wing(g, [-s for s in reversed(flat + TIP)] + [0.0] + flat + TIP, element(0, .37, 0), .0095, "Trim")
for c0, c1, x0, m in ((.335, .60, .10, "CarPaint"), (.560, .800, .125, "Trim"), (.765, 1.0, .135, "CarPaint")):
    sp = [x0 / X_T, .24, .36, .48, .62, .76, .90, 1.0] + TIP
    both(g, lambda h: wing(h, sp, element(c0, c1, .026), .0070, m))
PL = [(-.955, .100), (-.930, .170), (-.885, .270), (-.815, .350), (-.710, .420), (-.600, .455), (-.492, .468), (-.470, .440), (-.468, .300), (-.475, .180), (-.500, .104), (-.620, .086), (-.800, .084)]
XP = lambda y, z: .988 + .035 * sm((z - .15) / .35) - .030 * sm((-.72 - y) / .24)      # the end plate: leans out, its nose toed in


def plate(h):
    loft(h, [[A(XP(y, z) + d, y, z) for y, z in PL] for d in (-.004, .010)], "CarPaint", 35)
    h.hexa([A(x, y, z) for z in (.082, .094) for x, y in ((.94, -.86), (1.022, -.80), (1.030, -.49), (.94, -.49))], "Trim")      # its foot


both(g, plate)
FW.geo(g)
FW.build("body_panel_bumper_front", body)

rig = cp.empty("LampRig", root)
SHELL = {}


def lamp(P, name, tile, quad, off):
    """A flat lit face: the atlas' picture, and its glowing shell just outside. quad: low start, low end, high end, high start."""
    off = Vector(off)
    if (quad[1] - quad[0]).cross(quad[3] - quad[0]).dot(off) < 0:
        quad = [quad[1], quad[0], quad[3], quad[2]]
    picture(P, tile, quad)
    q = SHELL.setdefault(name, Part())
    q.face([q.vert(p + off.normalized() * .003) for p in quad], "LampShell", None, False)


for s, sx in (("L", 1), ("R", -1)):                                  # a light pod on each end plate's nose
    P, h = Part(), Geo()
    x0, x1, yf = sx * .958, sx * .994, -.968
    h.rbox(tuple(A(x0, yf, .118)), tuple(A(x1, yf + .105, .262)), "Trim", .005, 1)
    P.geo(h)
    fx = lambda k: lerp(x0, x1, k)
    q = lambda z0, z1: [A(fx(.13), yf, z0) - Vector((0, .0035, 0)), A(fx(.87), yf, z0) - Vector((0, .0035, 0)), A(fx(.87), yf, z1) - Vector((0, .0035, 0)), A(fx(.13), yf, z1) - Vector((0, .0035, 0))]
    lamp(P, "Headlight_" + s, "lamp", q(.126, .214), (0, -1, 0))
    lamp(P, "TurnFront_" + s, "turn", q(.219, .254), (0, -1, 0))
    P.build("body_panel_headlamp_" + s, body)

# ---- rear wing: two planes rolling down into the end plates, a beam wing, twin posts --------------------------------------------------------
RW, g = Part(), Geo()
XT, RT = .497, .105


def rear(y0, y1, z0, z1, sag):
    def line(s, u):
        k = abs(s)
        a = max(0.0, k - 1) * math.pi / 2
        x = min(k, 1) * XT + RT * math.sin(a)
        z = lerp(z0, z1, u ** 1.35) - sag * math.sin(math.pi * u) - RT * (1 - math.cos(a)) - .022 * sm((min(k, 1) - .55) / .45)
        return A(math.copysign(x, s) if s else 0, lerp(y0, y1, u), z), Vector((math.copysign(math.sin(a), s), 0, math.cos(a)))
    return line


half_ = [0, .25, .5, .72, .88, 1, 1.17, 1.34, 1.5, 1.67, 1.84, 2]
SPAN = [-k for k in reversed(half_[1:])] + half_
MAIN, FLAP = (3.36, 3.86, .945, .985, .030), (3.835, 4.08, 1.000, 1.072, .006)
wing(g, SPAN, rear(*MAIN), .017, "Trim", .45)
wing(g, SPAN, rear(*FLAP), .010, "CarPaint", .6)
# the end plate starts inside the planes' turned-down ends: one skin over the shoulder, no notch between
XE = lambda z: lerp(.534, .603, sm((z - .49) / .24))
ends = [(lerp(e[0], e[1], u), lerp(e[2], e[3], u ** 1.35) - e[4] * math.sin(math.pi * u) - RT - .022 + .016) for e, us in ((MAIN, (0, .15, .32, .5, .68, .85, .97)), (FLAP, (.25, .5, .75, 1))) for u in us]
EP = [(3.335, ends[0][1] - .020)] + ends + [(4.108, ends[-1][1] - .012), (4.122, .880), (4.124, .800), (4.104, .720), (4.074, .640), (4.050, .560), (4.018, .505), (3.960, .484), (3.780, .478), (3.660, .488), (3.590, .530), (3.540, .610), (3.480, .690), (3.400, .765)]
both(g, lambda h: loft(h, [[A(XE(z) + d, y, z) for y, z in EP] for d in (-.0088, .0088)], "CarPaint", 35))
for y0, y1, z0, z1 in ((3.62, 3.84, .455, .498), (3.80, 3.98, .508, .575)):       # the beam wing's two blades
    def beam(s, u, y0=y0, y1=y1, z0=z0, z1=z1):
        return A(s * lerp(.532, .562, (z0 - .455) / .053 * .8), lerp(y0, y1, u), lerp(z0, z1, u ** 1.3) + .06 * s * s), Vector((0, 0, 1))
    wing(g, [-1, -.8, -.6, -.4, -.2, 0, .2, .4, .6, .8, 1], beam, .009, "Trim")
SW = [(3.30, .47), (3.27, .62), (3.255, .78), (3.265, .92), (3.310, 1.000), (3.385, 1.030), (3.460, 1.015), (3.520, .965)]      # the posts, over the wing's front edge
wid = [.090, .085, .078, .072, .068, .066, .060, .050]
_t, _s = np.linspace(0, len(SW) - 1, 22), cg.Spline(range(len(SW)), SW)         # a curve through them
SW, wid = [tuple(_s(t)) for t in _t], [float(np.interp(t, range(len(wid)), wid)) for t in _t]


def post(h):
    rings = []
    for i, (y, z) in enumerate(SW):
        a, b = SW[max(0, i - 1)], SW[min(len(SW) - 1, i + 1)]
        t = Vector((0, b[0] - a[0], b[1] - a[1])).normalized()
        n = Vector((0, t.z, -t.y))
        c = A(.085, y, z)
        rings.append([c + n * (wid[i] / 2 * v) + Vector((w * .0085, 0, 0)) for w, v in ((0, 1), (.8, .55), (1, 0), (.7, -.7), (0, -1), (-.7, -.7), (-1, 0), (-.8, .55))])
    loft(h, rings, "Trim", 50)
both(g, post)
g.rbox(tuple(A(-.022, 3.62, .950)), tuple(A(.022, 3.86, 1.035)), "Trim", .008, 2)                                        # the flap's actuator
RW.geo(g)
for s, sx in (("L", 1), ("R", -1)):                                  # a strip of light down each end plate's rear edge
    h = Geo()
    edge = [(4.124, .905), (4.124, .800), (4.074, .640)]
    for a, b, ks, tile, nm in ((edge[0], edge[1], (.10, .98), "turn", "TurnRear_"), (edge[1], edge[2], (.0, .97), "tail", "Brake_")):
        pt = lambda k, w, d: A(sx * (XE(lerp(a[1], b[1], k)) + w), lerp(a[0], b[0], k) + d, lerp(a[1], b[1], k))
        k0, k1 = ks
        h.hexa([pt(k0, -.014, -.02), pt(k0, .016, -.02), pt(k0, .016, .004), pt(k0, -.014, .004), pt(k1, -.014, -.02), pt(k1, .016, -.02), pt(k1, .016, .004), pt(k1, -.014, .004)], "Trim")
        lamp(RW, nm + s, tile, [pt(k1, -.011, .0075), pt(k1, .013, .0075), pt(k0, .013, .0075), pt(k0, -.011, .0075)], (0, 1, 0))
    RW.geo(h)
RW.build("body_panel_bumper_rear", body)

# ---- tail: gearbox end, crash structure, rain light, exhaust ----------------------------------------------------------------------------------
D, g = Part(), Geo()
tailp = [Vector((p.x * .96, p.y - .010, p.z)) for p in UP[-1]] + [Vector((p.x * .96, p.y - .010, p.z)) for p in PO[-1][1:]]
g.poly([Vector((-p.x, p.y, p.z)) for p in reversed(tailp) if p.x > 1e-4] + tailp, "LampDark", (0, 1, 0))
box_ = lambda y, w, z0, z1: [A(x, y, z) for x, z in cp.fillet([(-w, z0), (w, z0), (w, z1), (-w, z1)], .022, 2, closed=True)]
loft(g, [box_(3.40, .075, .235, .400), box_(3.70, .060, .255, .390), box_(3.93, .046, .275, .385), box_(3.965, .040, .283, .378)], "Trim", 40)
g.rbox(tuple(A(-.036, 3.94, .287)), tuple(A(.036, 3.985, .374)), "Trim", .004, 1)
EX, ER = A(0, 3.80, .455), .042
cp.exhaust_tip(g, EX, r=ER, length=.26, mat_name="Exhaust", N=16)
D.geo(g)
q = [A(-.030, 3.985, .294), A(.030, 3.985, .294), A(.030, 3.985, .367), A(-.030, 3.985, .367)]
picture(D, "tail", [p + Vector((0, .003, 0)) for p in (q[1], q[0], q[3], q[2])])
for s, a, b in (("L", 0, 1), ("R", -1, 0)):                           # the rain light brakes too: a half to each side's lamp
    P = SHELL["Brake_" + s]
    P.face([P.vert(A(x * .030, 3.985, z) + Vector((0, .006, 0))) for x, z in ((b, .294), (a, .294), (a, .367), (b, .367))], "LampShell", None, False)
cp.exhaust_mouth(1, EX, ER, body)

# ---- halo, camera, mirrors, steering arms ---------------------------------------------------------------------------------------------------
g = Geo()
HALO = [(0, 1.115, .945), (.075, 1.135, .947), (.150, 1.190, .950), (.215, 1.280, .950), (.258, 1.400, .944), (.276, 1.530, .930), (.276, 1.640, .900), (.264, 1.760, .845), (.250, 1.880, .765), (.243, 1.94, .715)]
P0 = [A(*p) for p in HALO]
P0 = cp.resample([Vector((-p.x, p.y, p.z)) for p in reversed(P0[1:])] + P0, .036)
oval = [(.027 * math.cos(a), .0185 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 12, endpoint=False)]
g.sweep(P0, oval, "Halo", up=(0, 0, 1), scale=lambda i, t: (1 + .35 * (abs(2 * t - 1) > .8) * (abs(2 * t - 1) - .8) / .2,) * 2)
FT_ = [A(0, y, z) for y, z in ((.840, .735), (.905, .765), (.985, .835), (1.060, .905), (1.120, .945))]
wdt = [.030, .020, .017, .020, .040]
rings = []
for i, p in enumerate(FT_):
    t = (FT_[min(4, i + 1)] - FT_[max(0, i - 1)]).normalized()
    n = Vector((0, -t.z, t.y))
    d = [.012, .034, .034, .028, .018][i]
    rings.append([p + Vector((w * wdt[i], 0, 0)) + n * v * d for w, v in ((0, 1), (.7, .6), (1, -.1), (.6, -.8), (0, -1), (-.6, -.8), (-1, -.1), (-.7, .6))])
loft(g, rings, "Halo", 60)
g.rbox(tuple(A(-.012, 1.86, 1.045)), tuple(A(.012, 1.94, 1.115)), "Trim", .004, 1)                                        # the T camera
g.rbox(tuple(A(-.105, 1.850, 1.105)), tuple(A(.105, 1.925, 1.137)), "Trim", .009, 2)
for s in (1, -1):
    g.rbox(tuple(A(s * .070, 1.846, 1.108)), tuple(A(s * .108, 1.930, 1.134)), "TyreBand", .008, 1)


def arm(a, b, w, t=.013, m="Trim"):
    """A suspension arm: a flat streamlined bar, both sides."""
    for s in (1, -1):
        p, q = A(s * a[0], *a[1:]), A(s * b[0], *b[1:])
        t_ = (q - p).normalized()
        f = Vector((0, 1, 0)) - t_ * t_.y
        f.normalize()
        n = t_.cross(f)
        loft(g, [[c + f * u * w + n * v * t for u, v in ((-.5, 0), (-.2, .5), (.15, .45), (.5, 0), (.15, -.45), (-.2, -.5))] for c in (p, q)], m, 50)


F_UP, F_LO = (.735, .020, .490), (.735, -.010, .205)
arm((.130, -.300, .470), F_UP, .074, .019)
arm((.170, .420, .560), F_UP, .074, .019)
arm((.100, -.330, .305), F_LO, .072, .018)
arm((.150, .400, .375), F_LO, .072, .018)
arm((.135, -.130, .500), (.700, -.020, .245), .036, .016)               # push rod
arm((.110, -.360, .395), (.720, -.165, .350), .042)                     # track rod
R_UP, R_LO = (.690, 3.60, .490), (.690, 3.60, .205)
arm((.150, 3.02, .520), R_UP, .072, .018)
arm((.060, 3.62, .470), R_UP, .072, .018)
arm((.200, 3.00, .270), R_LO, .074, .018)
arm((.050, 3.72, .280), R_LO, .072, .018)
arm((.130, 3.18, .290), (.670, 3.52, .455), .036, .016)
for s in (1, -1):
    g.cyl(A(s * .05, 3.60, .345), (s * .640, AXR, WR), .024, "Chassis", 10)
    for ax, x in ((AXF, .700), (AXR, .630)):                          # the brake drums the arms end on
        g.cyl((s * (x - .040), ax, WR), (s * x, ax, WR), .150, "Trim", 20)
D.geo(g)
D.build("body_details", body)
h = Geo()
h.rbox(tuple(A(.500, 1.045, .785)), tuple(A(.690, 1.105, .848)), "Trim", .016, 2)
h.poly([A(x, 1.105, z) + Vector((0, .0032, 0)) for x, z in ((.512, .793), (.678, .793), (.678, .840), (.512, .840))], "Mirror", (0, 1, 0))
h.bar(A(.190, 1.090, .710), A(.520, 1.080, .800), .030, .009, "Trim", (0, 0, 1), .003)
h.bar(A(.560, 1.200, .640), A(.590, 1.090, .795), .022, .008, "Trim", (1, 0, 0), .002)
cp.side_pair(h, "body_panel_mirror", body)

# ---- cockpit: dark walls, the driver, a small wheel ----------------------------------------------------------------------------------------
it = Geo()
edge = [UP[r][CK1] for r in range(ck, box + 1)]
rows = []
for d, z in ((.004, -.008), (-.008, .009), (-.020, .002), (-.024, -.020)):
    rows.append([Vector((max(.02, p.x + d), p.y, p.z + z)) for p in edge])
rows.append([Vector((max(.02, p.x - .024) * (.96), p.y, .34)) for p in edge])
hh = Geo()
hh.grid(rows[:4], "Rubber", lambda c: (-.3, 0, 1))
hh.grid([rows[3], rows[4]], "Interior", (-1, 0, 0))
it.both(hh)
hh.bm.free()
front = UP[ck][:CK1 + 1]
fr = [Vector((-p.x, p.y, p.z)) for p in reversed(front[1:])] + front
it.grid([[p + Vector((0, 0, .002)) for p in fr], [p + Vector((0, .016, .004)) for p in fr], [p + Vector((0, .030, -.022)) for p in fr], [Vector((p.x, p.y + .034, .34)) for p in fr]], "Interior", (0, 1, .4))
yb_ = UP[box][0].y
it.poly([Vector((-.17, edge[0].y, .345)), Vector((.17, edge[0].y, .345)), Vector((.17, yb_, .345)), Vector((-.17, yb_, .345))], "Interior", (0, 0, 1))
it.rbox((-.098, yb_ - .075, .360), (.098, yb_ + .010, .815), "Interior", .030, 2)                                         # the seat's back and the head's pad
HC, HR = Vector((0, S.Y0 + SY * 1.575, .738)), .122
helm = [(-.118, .070), (-.105, .098), (-.070, .118), (-.02, .122), (.03, .1185), (.070, .101), (.100, .070), (.118, .034), (.124, 0)]
def shape(i, k, a, r):                                                # longer than wide, the chin forward
    return r * (1 + .07 * math.cos(2 * (2 * math.pi * k / 20)))
it.lathe(helm, ["Suit"] + ["Helmet"] * 4 + ["HelmetBand"] + ["Helmet"] * 2, HC, (0, 0, 1), 20, u=Vector((0, 1, 0)), w=Vector((1, 0, 0)), radial=shape)
n_ = 9
vis = [[HC + Vector((math.sin(a) * r_, -math.cos(a) * r_ * 1.07, z)) for a in np.radians(np.linspace(-82, 82, n_))] for z, r_ in ((-.030, .1235), (.004, .1245), (.040, .1195))]
it.grid(vis, "Visor", lambda c: c - HC)
it.rbox((-.150, HC.y - .075, .440), (.150, HC.y + .060, .640), "Suit", .050, 3)                                          # shoulders
for s in (1, -1):
    it.tube([Vector((s * .140, HC.y - .030, .585)), Vector((s * .148, HC.y - .150, .520)), Vector((s * .105, HC.y - .300, .560))], .036, "Suit", 8)
    it.ball((s * .105, HC.y - .312, .575), .036, "HelmetBand", 8, 5)
it.lathe([(-.045, .100), (-.045, .128), (.0, .128), (.0, .100)], "Suit", HC - Vector((0, 0, .100)), (0, 0, 1), 16)
SWC = Vector((0, HC.y - .330, .590))
a = math.radians(24)
ax_, vu = Vector((0, math.cos(a), math.sin(a))), Vector((0, -math.sin(a), math.cos(a)))
for s in (1, -1):
    it.bar(SWC + Vector((s * .112, 0, 0)) - vu * .050, SWC + Vector((s * .112, 0, 0)) + vu * .050, .028, .024, "Dash", ax_, .008)
it.bar(SWC - Vector((.110, 0, 0)), SWC + Vector((.110, 0, 0)), .078, .020, "Dash", ax_, .008)
it.poly([SWC + ax_ * .0125 + Vector((x, 0, 0)) + vu * v for x, v in ((-.040, -.018), (.040, -.018), (.040, .026), (-.040, .026))], "LensDeep", ax_)
it.cyl(SWC - ax_ * .20, SWC - ax_ * .010, .018, "Dash", 8)
Part().geo(it).build("body_interior", body)

# ---- floor: raised mouths with fences, the flat edge under the pods, the diffuser ------------------------------------------------------------
u_ = Geo()
W_ = S.T((.62, .50), (.78, .66), (1.0, .765), (1.35, .800), (2.1, .800), (2.55, .775), (2.90, .700), (3.12, .590), (3.45, .565))
RISE = S.T((.62, .285), (.80, .270), (1.0, .215), (1.25, .120), (1.55, .042), (1.9, .012), (2.4, .006), (2.8, .012), (3.1, .055), (3.45, .170))
FY = [.62, .70, .80, .90, 1.0, 1.12, 1.25, 1.4, 1.55, 1.75, 2.0, 2.3, 2.6, 2.8, 2.95, 3.12, 3.28, 3.45]
ZF = .118


def floor_z(x, y):
    w = W_(y)
    k = sm((w - x) / (.10 if y < 2.7 else .03))                          # falls to the flat edge
    return ZF + RISE(y) * k * (.55 + .45 * sm((x - .10) / .20) if y < 1.6 else 1)


XS = [.10, .22, .34, .46, .58, .70, .82, .92, 1.0]
def floor(h):
    top_ = [[A(max(.10, f * W_(y)), y, floor_z(max(.10, f * W_(y)), y)) for f in XS] for y in FY]
    und = [[p - Vector((0, 0, .012)) if 0 < i < 99 else p for p in r] for i, r in enumerate(top_)]
    h.grid(top_, "Trim", (0, 0, 1))
    h.grid(und, "Underbody", (0, 0, -1))
    for a_, b_ in ((top_, und),):
        h.grid([[r[-1] for r in a_], [r[-1] for r in b_]], "Trim", (1, 0, 0), smooth=False)
        h.grid([a_[-1], b_[-1]], "Trim", (0, 1, 0), smooth=False)
    h.grid([und[0], top_[0]], "Trim", (0, -1, 0), smooth=False)
    loft(h, [[A(W_(y) + d, y, z) for d, z in ((-.020, floor_z(W_(y) - .10, y)), (-.008, floor_z(W_(y) - .10, y)), (-.002, ZF - .035), (-.014, ZF - .035))] for y in FY if y <= 1.75], "Trim", 30)      # the mouth's outer wall
    for i, x in enumerate((.26, .38, .49)):                             # fences in the mouth, each a little further back
        y0 = .585 + .045 * i
        q = [(y0 + .02, .115), (y0, .20), (y0 + .02, floor_z(x, y0 + .06) - .006), (1.05, floor_z(x + .05, 1.05) - .006), (1.05, .095)]
        loft(h, [[A(x + d + .10 * (y - y0), y, z) for y, z in q] for d in (-.004, .004)], "Trim", 30)
    edge_ = [1.30, 1.7, 2.1, 2.5, 2.80]                                 # the edge's own little wing
    loft(h, [[A(W_(y) + d, y, z) for d, z in ((-.02, ZF + .024), (.030, ZF + .028), (.030, ZF + .034), (-.02, ZF + .030))] for y in edge_], "Trim", 30)
    for y in (1.45, 1.95, 2.45):
        h.box(tuple(A(W_(y) - .030, y, ZF)), tuple(A(W_(y) - .024, y + .05, ZF + .032)), "Trim")
    for x in (.17, .34):                                                # the diffuser's fences and side walls
        loft(h, [[A(x + d, y, z) for y, z in ((2.85, .070), (3.44, .085), (3.44, ZF + RISE(3.44) - .010), (3.12, ZF + RISE(3.12) - .010), (2.85, ZF - .006))] for d in (-.009, .009)], "Trim", 30)
    loft(h, [[A(x, y, z) for y, z, x in ((3.12, .060, .578 + d), (3.46, .060, .562 + d), (3.50, .200, .560 + d), (3.46, .325, .560 + d), (3.12, .180, .576 + d))] for d in (0, .010)], "Trim", 30)


both(u_, floor)
u_.hexa([A(x, y, z) for z in (.060, .135) for x, y in ((-.135, .74), (.135, .74), (.135, 3.05), (-.135, 3.05))], "Trim")
u_.hexa([A(x, y, z) for z in (.052, .062) for x, y in ((-.120, .72), (.120, .72), (.120, 2.95), (-.120, 2.95))], "Plank")
# behind the intakes: a duct to the radiator, always there; the pod's cover comes off round it
DUCT = Part()
for sx in (1, -1):
    first = [Vector((sx * (p.x - .004), p.y, p.z)) for p in LIP[0]]
    deep = [Vector((sx * lerp(p.x, .335 * SX, .25), A(0, 1.78, 0).y, lerp(p.z, .47 * SZ, .30))) for p in LIP[0]]
    n = len(first)
    c1 = sum(first, Vector()) / n
    for i in range(n):
        j = (i + 1) % n
        q = [first[i], first[j], deep[j], deep[i]]
        nn = (q[1] - q[0]).cross(q[3] - q[0])
        if nn.dot(c1 - q[0]) < 0:
            q.reverse()
        DUCT.face([DUCT.vert(p) for p in q], "LampDark", None, False)
    xs, zs = [p.x for p in deep], [p.z for p in deep]
    y = deep[0].y - .02
    picture(DUCT, "core", [Vector((min(xs) - .02, y, min(zs) - .02)), Vector((max(xs) + .02, y, min(zs) - .02)), Vector((max(xs) + .02, y, max(zs) + .02)), Vector((min(xs) - .02, y, max(zs) + .02))])
    g = Geo()                                                          # the radiator lying in the pod, its hoses, what the crash structure is
    g.rbox((sx * .300, A(0, 1.82, 0).y, .290), (sx * .540, A(0, 2.02, 0).y, .500), "EngineMetal", .010, 1)
    g.tube([Vector((sx * .43, A(0, 2.0, 0).y, .440)), Vector((sx * .36, A(0, 2.25, 0).y, .400)), Vector((sx * .22, A(0, 2.45, 0).y, .360))], .022, "Hose", 8)
    g.tube([Vector((sx * .43, A(0, 2.0, 0).y, .320)), Vector((sx * .34, A(0, 2.4, 0).y, .260)), Vector((sx * .20, A(0, 2.6, 0).y, .240))], .022, "Hose", 8)
    DUCT.geo(g)
    x0, x1 = sorted((sx * .305, sx * .555))
    picture(DUCT, "cooler", [Vector((x1, A(0, 2.02, 0).y + .003, .298)), Vector((x0, A(0, 2.02, 0).y + .003, .298)), Vector((x0, A(0, 2.02, 0).y + .003, .492)), Vector((x1, A(0, 2.02, 0).y + .003, .492))])
DUCT.geo(u_)
DUCT.build("body_under", body)

# ---- under the covers ------------------------------------------------------------------------------------------------------------------------
fr_ = Geo()
nr = list(range(R["tip"], R["nc"] + 1))
half = [[Vector((max(0, p.x - .012), p.y, p.z - .075)) for p in (UP[r][0], UP[r][3], UP[r][7], UP[r][CJ])] for r in nr[::2] + ([nr[-1]] if (len(nr) - 1) % 2 else [])]
hh = Geo()
hh.grid(half, "EngineBay", (0, 0, 1))
fr_.both(hh)
hh.bm.free()
fr_.poly([Vector((x, UP[nr[-1]][0].y - .004, z)) for x, z in ((-.18, .46), (.18, .46), (.15, UP[nr[-1]][0].z - .035), (-.15, UP[nr[-1]][0].z - .035))], "EngineBay", (0, -1, 0))
for s in (1, -1):
    fr_.cyl(A(s * .035, -.12, .520), A(s * .035, .22, .590), .017, "EngineBright", 10)                                      # dampers, rocker, two fluid pots
    fr_.cyl(A(s * .035, -.02, .545), A(s * .035, .14, .575), .024, "CapYellow", 10)
    fr_.cyl(A(s * .070, .38, .560), A(s * .070, .38, .632), .026, "Reservoir", 12)
fr_.rbox(tuple(A(-.080, -.36, .425)), tuple(A(.080, -.22, .475)), "EngineCover", .008, 1)
Part().geo(fr_).build("body_inner_front", body)
BOOT.build("body_panel_boot", body)
eg = Geo()
cp.engine(eg, (-.27, A(0, 2.10, 0).y, .135), (.27, A(0, 3.40, 0).y, 2.0), layout="v", n=10, bank=72.0, along_y=True, front=-1, intake="trumpets", cover="silver",
          lid=bpy.data.objects["body_panel_boot"], seat="front", sump=.10)
eg.to_object("body_engine", body)
for nm, P in SHELL.items():
    P.build(nm, rig)
cp.empty("HoodCamera", root).location = (0.0, A(0, 1.80, 0).y, 1.085)

# ---- wheels: slicks with a yellow ring, a dished cover ------------------------------------------------------------------------------------------
W_F, W_R, RIM, TF, TR = .285, .370, .212, .790, .748


def wheel(w):
    af, hw, H, b = cw.flange_a(w), w / 2, WR - RIM, .012
    side = lambda k: lerp(hw + .2 * b, hw + b, (k - .30) / .25) if k <= .55 else lerp(hw + b, hw + .4 * b, (k - .55) / .27)
    ring = [(side(k) + .0014, RIM + k * H) for k in (.70, .55, .47)]
    return dict(R=WR, W=w, rim_R=RIM, N=44, rim_mat="Rim", barrel_mat="TrimGrey", tyre=dict(grooves=0, bulge=b, crown=.006), valve=False,
                face=[dict(kind="disc", prof=[(af - .062, 0), (af - .062, .058), (af - .050, .070), (af - .016, .090), (af - .006, .120), (af - .010, RIM - .012)], N=40, th=.008, mat="Rim", back_mat="TrimGrey"),
                      dict(kind="ring", prof=[(af - .0088, RIM - .034), (af - .0062, RIM - .046)], mat="TrimGrey", N=40),
                      dict(kind="ring", prof=[(af - .0605, .0575), (af - .0605, .0)], mat="TrimGrey", N=20),
                      dict(kind="cap", r=.026, a=af - .060, h=.030, mat="ChromeDark", shape="flat", N=12),
                      dict(kind="ring", prof=ring, mat="TyreBand", N=44)])


cw.add_wheels(root, wheel(W_F), wheel(W_R), TF, TR, AXF, AXR)
for o in root.children_recursive:
    if o.type == 'MESH':
        for i, m in enumerate(o.data.materials):
            if m.name in ("RimShade", "RimDark"):
                o.data.materials[i] = cp.M["TrimGrey"]
cg.finish(root, rig, NAME, OUT, (WR, .325, RIM), interior=1.0,
          panels=("bumper_front", "bumper_rear", "bonnet", "boot", "door_L", "door_R", "mirror_L", "mirror_R", "headlamp_L", "headlamp_R"))
cg.save(OUT)
