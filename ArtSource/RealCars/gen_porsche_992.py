"""
The rear-engined coupe of 2019 (porsche-992), built from nothing:

  blender -b --python gen_porsche_992.py -- <out .blend>

porsche_992_shell.py holds the outer skin: one grid of quads whose lines are the car's own part lines. Here the grid is divided
into parts along those lines (cargrid.py). What is this car's own: no grille but one wide opening in the front bumper, an oval lamp
set into each front wing, a light strip across the whole tail, a black panel with the tail pipes low in the rear bumper, the engine
under the rear lid and a luggage tub under the bonnet. No badges, no lettering.
Game-ready: one texture (caratlas.py, porsche-992.png beside the .blend) and ten materials.
"""
import bpy, math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carparts as cp
import carwheels as cw
import carheadlamps as hl
import carskin as sk
import cargrid as cg
import carfit as fit
import porsche_992_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from porsche_992_shell import CI, RI, NX, NR, NC, SK, JS, AXF, AXR, WR, ZC, RA, IGF, IGR

Geo = cp.Geo
NAME = "porsche-992"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

LX, LZ, LA, LB = .703, .694, .1325, .1210                        # the head lamp seen from the front: middle, half width, half height
LED = [(-.050, .040, .0155), (.046, .046, .0170), (-.052, -.034, .0155), (.044, -.036, .0170)]      # its four small lights round the projector
PRO = (-.004, .006, .031)


class Mine(Atlas):
    """This car's own pictures, in places its radiator and its slats do not need."""

    def _rad(self, s, t):
        """The lamp's inside, seen square on: black bowl, bright ring, the projector's mask, a fine mesh below."""
        x, y = (s - .5) * 2, (t - .5) * 2
        r = np.hypot(x, y)
        c = np.full(s.shape + (3,), .010)
        hexa = .5 + .5 * np.sin(s * 190) * np.sin(t * 190)
        mesh = (1 - self._step(y, -.43 - .12 * x, .02)) * (1 - self._step(r, .84, .02))
        c = self._mix(c, np.array((.045, .047, .052)), mesh * (.35 + .65 * hexa))
        c = self._mix(c, (.38, .40, .43), self._band(y + .12 * x, -.43, -.385, .015) * (1 - self._step(r, .80, .02)))
        mask = 1 - self._step(np.hypot(x + .03, y - .08), .62, .02)
        c = self._mix(c, (.030, .031, .035), mask * self._step(y, -.36, .02))
        c = self._mix(c, (.11, .115, .125), self._band(np.hypot(x + .03, y - .08), .595, .625, .012) * self._step(y, -.36, .02))
        c = self._mix(c, (.42, .44, .47), self._band(r, .885, .915, .010))
        dots = .5 + .5 * np.sin(np.arctan2(y, x) * 120)
        c = self._mix(c, (.16, .165, .18), self._band(r, .935, .985, .010) * dots * self._step(x, -.1, .3))
        return c

    def _slats(self, s, t):
        """The engine's grille from above: fins running fore and aft, a bridge in the middle."""
        a = (s * 44) % 1
        c = self._mix(np.full(s.shape + (3,), .003), np.array((.052, .053, .057)), self._band(a, .22, .74, .10))
        c = self._mix(c, (.150, .153, .160), self._band(a, .24, .36, .06))
        c = c * (.55 + .45 * np.clip((1 - t) * 3, 0, 1))[..., None]
        c = self._mix(c, (.016, .016, .018), self._band(s, .482, .518, .004))
        return self._mix(c, (.014, .014, .016), 1 - self._band(t, .05, .95, .03))

    def _tail(self, s, t):
        """The light strip: a red bar lit from the middle of its height, prisms inside."""
        v = (.70 + .30 * np.sin(np.pi * t)) * (.94 + .06 * np.sin(s * 2 * np.pi * 90))
        c = np.array((.50, .012, .012)) * v[..., None]
        return c + np.array((.22, .03, .025)) * np.exp(-((t - .60) / .16) ** 2)[..., None]

    def _corner(self, s, t):
        """The lamp's lower segments: clear, finely fluted."""
        v = .130 + .060 * np.sin(s * 2 * np.pi * 40) * np.sin(t * 2 * np.pi * 6) + .10 * np.exp(-((t - .62) / .16) ** 2)
        return v[..., None] * np.array((.97, 1.0, 1.04))


    def _plate(self, s, t):
        """Blank, with a raised rim and the shade of the panel it lies in."""
        c = np.full(s.shape + (3,), .40) * (.80 + .20 * np.clip(t * 1.6, 0, 1))[..., None]
        edge = 1 - self._band(s, .018, .982, .008) * self._band(t, .07, .93, .03)
        return self._mix(c, (.035, .035, .038), edge)


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50),
             Blade=((.020, .021, .023), 0.0, .5), Seat=((0.060, 0.058, 0.060), 0.0, 0.70), DeepRed=((.22, .012, .010), 0.0, .3), Silver=((.46, .47, .49), 0.0, .3),
             AmberDim=((.34, .13, .02), 0.0, .3))
hl.materials()
root = cp.empty(NAME)
LAST = NR - 1

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------
G = S.ring()
T = S.top(G)
W = S.side(G, T)
skin = cg.Skin(S)
skin.ring = G
skin.add(G, "ring")
skin.add(T, "top")                                               # row j is ring column NX + j
skin.add(W, "side", CI["WB"])
R_LI, R_ML, R_MT, R_BT, R_LT = (RI[k] for k in ("li", "ml", "mt", "bt", "lt"))
skin.sharpen([G[R_LI][c] for c in range(NC)])
skin.sharpen([G[R_BT][c] for c in range(CI["F5"] + 1)])
for r_ in (R_BT, R_LT):
    skin.sharpen([G[r_][c] for c in range(CI["LP"], NC)])
skin.sharpen([G[R_MT + 1][c] for c in range(CI["LG"] + 1, NC)])          # the tail's ledge
skin.sharpen([G[LAST][c] for c in range(CI["WB"], CI["BX"])])
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["BX"])])
for c in ("HR", "WB"):
    skin.sharpen(T[CI[c] - NX])
skin.sharpen([T[j][S.CREASE] for j in range(7, CI["HR"] - NX + 1)])


def in_lamp(f, k):
    """Does a cell of the front wing reach into the lamp's oval, k times as large?"""
    vs, tag, r, c, sx = f
    if tag != "ring" or r < R_BT or not CI["F3"] + 1 <= c < CI["AX"]:
        return False
    P = [skin.V[v] for v in vs]
    P = [(abs(p.x), p.z) for p in P]
    n = len(P)
    for i in range(n):
        for q in range(4):
            a = [P[i][j] + (P[(i + 1) % n][j] - P[i][j]) * q / 4 for j in (0, 1)]
            if math.hypot((a[0] - LX) / (LA * k), (a[1] - LZ) / (LB * k)) < 1:
                return True
    m = [sum(p[j] for p in P) / n for j in (0, 1)]
    return math.hypot((m[0] - LX) / (LA * k), (m[1] - LZ) / (LB * k)) < 1


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if r < R_BT and c < CI["A0"]:
            return "bumper_front"
        if r < R_BT and c >= CI["B1"]:
            return "bumper_rear"
        if R_BT <= r < R_LT and c >= CI["LP"]:
            return "taillamp"
        if CI["DF"] <= c < CI["DR"] and r >= R_ML:
            return "door" + s
        return "headlamp" + s if in_lamp(f, 1.05) else "body"
    if tag == "top":                                             # its rows are the ring's columns, its columns run out from the middle
        cc = r + NX
        if cc < CI["HR"]:
            return "bonnet"
        if CI["WB"] <= cc < CI["WT"] and c < IGF:
            return "glass_front"
        if CI["B0"] <= cc < CI["LP"] and c < IGR:
            return "glass_rear"
        if CI["LP"] <= cc < CI["LG"] and c < IGR:
            return "vents"
        return "boot" if cc >= CI["LG"] else "body"
    if 1 <= r < SK - 2 and CI["GS"] <= c < CI["BF"]:
        return "doorglass" + s
    if 1 <= r < SK - 2 and CI["DR"] <= c < CI["BX"] - 1:
        return "quarter" + s
    if CI["DF"] <= c < CI["DR"] and r < SK - 2:
        return "door" + s
    return "body"


skin.close(zone)
V, F, ZONES = skin.V, skin.F, skin.zones
seat, left, cell = skin.seat, skin.left, skin.cell
AT = {}                                                          # skin point -> (row, column, side) of the ring
for r_ in range(NR):
    for c_ in range(NC):
        if G[r_][c_] is not None:
            for sx in (1, -1):
                AT.setdefault(skin.vid((sx * G[r_][c_].x, G[r_][c_].y, G[r_][c_].z)), (r_, c_, sx))


def whole(v, fi):
    """A ring point laid flat, both sides of the car at once: arc length from the car's end (right side negative), height."""
    r, c, sx = AT[v]
    s = S.col_s(c, V[v].z)
    return sx * (s if c < NC / 2 else S.SMAX - s), V[v].z


def paint(fi):
    """Paint, the belt's seal, the black between the side windows, the cowl."""
    _v, t, r, c, _s = F[fi]
    if t == "top" and r + NX == CI["HR"]:
        return "Trim"
    if t == "side":
        if r == 0 and CI["DF"] <= c < CI["BX"] - 1:
            return "Trim"
        if 1 <= r < SK - 2 and (CI["BF"] <= c < CI["DR"] or CI["DF"] <= c < CI["GS"]):
            return "Trim"
    return "CarPaint"


def pt(r, c, f=0.0, inn=0.0, sx=1):
    """A point on the ring at row r, dense column c (fraction f toward the next row), set 'inn' into the body."""
    c0 = min(int(c), NC - 2)
    q = c - c0
    a = G[r][c0].lerp(G[r][c0 + 1], q)
    if f:
        a = a.lerp(G[r + 1][c0].lerp(G[r + 1][c0 + 1], q), f)
    t = (G[r][min(c0 + 1, NC - 1)] - G[r][max(c0 - 1, 0)])
    n = Vector((t.y, -t.x, 0)).normalized()
    a = a - n * inn
    return Vector((sx * a.x, a.y, a.z))


def both_row(fn, c0, c1):
    """Points across the car from the right to the left: fn(c, sx)."""
    return [fn(c, -1) for c in range(c1, c0, -1)] + [fn(c, 1) for c in range(c0, c1 + 1)]


# ---- body -----------------------------------------------------------------------------------------------------------------
def body_back(fi):
    _v, t, r, c, _s = F[fi]
    if t == "ring" and not (CI["HR"] <= c < CI["B1"]):
        return "CarPaint"
    return "Interior"


def no_back(fi):
    _v, t, r, c, _s = F[fi]
    return t == "ring" and (CI["DF"] <= c < CI["DR"]) and r < 3


B = Part()
OPEN = [fi for z in ("glass_front", "glass_rear", "quarter_L", "quarter_R", "taillamp", "headlamp_L", "headlamp_R") for fi in ZONES[z]]
INF, INR, _bc = Part(), Part(), Part()                           # inner front, inner rear; the cabin's lining
_bf, _br = Part(), Part()


def back_home(fi):
    _v, t, r, c, _s = F[fi]
    if t == "ring" and c < CI["HR"]:
        return _bf
    if t == "ring" and c >= CI["B1"]:
        return _br
    return _bc


with skin.holes(OPEN):
    skin.skin_part(B, ZONES["body"], paint, flange=0.018, wall_mat="LampDark", back=body_back, skip_back=no_back, back_to=back_home)
fit.absorb(B, _bc.coarse(.5))
fit.absorb(INF, _bf.coarse(.25))
fit.absorb(INR, _br.coarse(.25))

# ---- windows -------------------------------------------------------------------------------------------------------------
glass = {}
for z, nm, foot, head in (("glass_front", "body_glass_front", T[CI["WB"] - NX][0], T[CI["WT"] - NX][0]), ("glass_rear", "body_glass_rear", T[CI["LP"] - NX][0], T[CI["B0"] - NX][0])):
    P = Part()
    row_ = [(p.x, p.dot((head - foot).normalized())) for p in T[CI["WB"] - NX]]
    foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
    rear_ = z == "glass_rear"
    skin.window(ZONES[z], B, P, skin.on_plane((1, 0, 0), head - foot), .004, (lambda q: .012 if q[1] < -.9 else .055) if rear_ else .050,
                (lambda q: "Trim" if q[1] < -1.255 else "CarPaint") if rear_ else (lambda q: "Trim" if q[1] < foot_b(q[0]) + .03 else "CarPaint"), .013, .0035, band=.030, n=8, rows=4)
    glass[nm] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = Vector((-.44, 0, .90)).normalized()                       # the side windows' tumblehome
# behind the gap between the door's window and the quarter window: without it the sky shows through
col = [W[r][CI["DR"] - CI["WB"]] for r in range(0, SK - 1)]
for sx in (1, -1):
    for look in (1, -1):
        rows_ = [[B.vert((sx * (p.x - i_ - .002 * (look < 0)), p.y + d, p.z)) for d, i_ in ((-.034, .015), (.003, .015), (.003, .0015))] for p in col]
        for a_, b_ in zip(rows_, rows_[1:]):
            for k_ in (0, 1):
                q = [a_[k_], a_[k_ + 1], b_[k_ + 1], b_[k_]]
                B.face(q if sx * look > 0 else q[::-1], "LampDark" if look > 0 else "Interior", None, False)
Q, P = Part(), Part()
skin.window(left(ZONES["quarter_L"]), Q, P, skin.on_plane((0, 1, 0), LEAN), .003, lambda q: .012 if q[0] < .8 else .016, (lambda q: "Trim" if q[0] < 1.10 else "CarPaint"), .011, .0034, band=.004, n=7, rows=3)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
glass["body_glass_quarter_L"] = (P, lambda p: (p.y, p.z))
glass["body_glass_quarter_R"] = (fit.mirror(Part, P), lambda p: (p.y, p.z))

RIGP = {}


# ---- strips on the skin's own net ------------------------------------------------------------------------------------------
def strip(part, r0, c0, c1, lo, hi, lev, mat, n=None, rows=3, tile=None, crown=0.0, taper=(0, 0), sx=1):
    """A strip along the ring over the span of rows r0.. (three rows high): lo(h), hi(h) its edges as heights over the span's foot, h the
    span's height there; lev its level out of the skin; taper: how many columns its ends take to open."""
    n = n or max(2, int(round((c1 - c0) * 1.5)))
    net = []
    for i in range(n + 1):
        c = lerp(c0, c1, i / n)
        at_ = [0.0]                                              # how far up the skin each of the three rows lies
        for j in range(3):
            at_.append(at_[-1] + (pt(r0 + j + 1, c) - pt(r0 + j, c)).length)
        h = at_[-1]
        a, b = lo(h), hi(h)
        k = 1.0
        if taper[0]:
            k = min(k, (c - c0) / taper[0])
        if taper[1]:
            k = min(k, (c1 - c) / taper[1])
        k = .30 + .70 * sm(max(0, min(1, k)))
        m = (a + b) / 2
        a, b = m + (a - m) * k, m + (b - m) * k
        t_ = (pt(r0, min(c + .5, math.ceil(c1) - .001)) - pt(r0, max(c - .5, 0)))
        row = []
        for j in range(rows + 1):
            v = float(np.interp(lerp(a, b, j / rows), at_, [0, 1, 2, 2.9999]))
            p = pt(r0 + int(v), c, v - int(v))
            up = pt(r0 + int(v) + 1, c) - pt(r0 + int(v), c)
            nn = t_.cross(up).normalized()
            p = p + nn * (lev + crown * math.sin(math.pi * j / rows))
            row.append(part.vert((sx * p.x, p.y, p.z)))
        net.append(row)
    for i in range(n):
        for j in range(rows):
            q = [net[i][j], net[i + 1][j], net[i + 1][j + 1], net[i][j + 1]]
            uv = [ATLAS.uv(tile, (i + a_) / n, (j + b_) / rows) for a_, b_ in ((0, 0), (1, 0), (1, 1), (0, 1))] if tile else None
            if sx < 0:
                q.reverse()
                uv = uv and uv[::-1]
            part.face(q, mat, None, True, uv)


def pair(fn):
    """Builds fn(part) on the left into the body, and its mirror image."""
    Q = Part()
    fn(Q)
    fit.absorb(B, Q)
    fit.absorb(B, fit.mirror(Part, Q))


# ---- the lamp band across the tail: a black recess, in it the red strip and, at the outer ends, the lamp's lower lights --------
TL = ZONES["taillamp"]
skin.recess(B, TL, .013, "LampDark", "LampDark", None)
CT0, CTE = CI["LG"] - 1.2, NC - 1
st_lo, st_hi = (lambda h: h - .030), (lambda h: h - .011)
LOW = dict(c0=CI["LG"] - .6, c1=CI["R1"] - .7, lo=lambda h: .009, hi=lambda h: .0165, taper=(3, 1))
SEG = [(CI["RC"] - .9, CI["RC"] + 1.0), (CI["RC"] + 1.25, CI["R2"] - .15), (CI["R2"] + .05, CI["R2"] + .9)]
seg_lo, seg_hi = (lambda h: .031), (lambda h: .039)


def lamps(Q):
    strip(Q, R_BT, CT0, CTE, st_lo, st_hi, -.0075, "Trim", 26, 4, "tail", .0045, (2, 0))
    strip(Q, R_BT, rows=2, lev=-.0090, mat="Trim", tile="corner", crown=.003, **LOW)
    for a, b in SEG:
        strip(Q, R_BT, a, b, seg_lo, seg_hi, -.0100, "Trim", 3, 2, "corner", .002)


pair(lamps)
P = RIGP["Brake"] = Part()
strip(P, R_BT, CT0, CTE, st_lo, st_hi, -.0045, "LampShell", 26, 4, None, .0045, (2, 0))
P = RIGP["TurnRear"] = Part()
strip(P, R_BT, rows=2, lev=-.0060, mat="LampShell", crown=.003, **LOW)
P = RIGP["Reverse"] = Part()
for a, b in SEG:
    strip(P, R_BT, a, b, seg_lo, seg_hi, -.0070, "LampShell", 3, 2, None, .002)

# ---- head lamps: the wing's oval opening; the unit itself is a panel of its own --------------------------------------------
oval_flat = lambda v, fi: (V[v].x, V[v].z)


def oval(st, k=1.0, n=52):
    """The lamp's oval and, for each point, the place on the cells' border it belongs to (both by the angle round its middle)."""
    L = np.array([(LX + LA * k * math.cos(a), LZ + LB * k * math.sin(a)) for a in (2 * math.pi * i / n for i in range(n))])
    ang = lambda q: math.atan2((q[1] - LZ) / LB, (q[0] - LX) / LA) % (2 * math.pi)
    bd = np.unwrap([ang(q) for q in st.P])
    if bd[-1] < bd[0]:
        raise SystemExit("the lamp's border runs backwards")
    s = int(np.argmin([min(b % (2 * math.pi), 2 * math.pi - b % (2 * math.pi)) for b in bd]))      # begin where the border passes angle 0
    tags, j = [], s
    nb = len(bd)
    full = lambda i: bd[i % nb] + 2 * math.pi * (i // nb) - 2 * math.pi * round(bd[s] / (2 * math.pi))
    for i in range(n):
        a = 2 * math.pi * i / n
        while j + 1 < s + nb and abs(full(j + 1) - a) <= abs(full(j) - a):
            j += 1
        tags.append(j)
    return L, tags


GO = Vector((-.12, .86, -.50)).normalized()                      # into the lamp
Q, H, L_ = Part(), Part(), Part()
st = seat(left(ZONES["headlamp_L"]), oval_flat)
L, tags = oval(st)
st.opening(Q, L, tags, "CarPaint", depth=.016)
st.wall(Q, L, GO, [(.0, .012), (.004, .085)], "LampDark")        # the pot the lamp stands in, there when the lamp is gone
st.ladder(Q, st.inset(L, .004), 4, 2, "LampDark", lambda q, e, x, f: .085, go=GO)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
st.bead(H, st.inset(L, .0022), .0125, .0046, "LampDark", sink=.006)
M = st.inset(L, .0135)
st.wall(H, st.inset(L, .010), GO, [(.0, .002), (.006, .045)], "LampBlack")


def face_uv(qs):
    return [ATLAS.uv("rad", min(1, max(0, .5 + .5 * (q[0] - LX) / LA)), min(1, max(0, .5 + .5 * (q[1] - LZ) / LB))) for q in qs]


N = st.inset(L, .0150)
st.ladder(H, N, 8, 5, "Trim", lambda q, e, x, f: .040, go=GO, close=False, face_uv=face_uv)
lens = lambda q, e, x, f, up=0.0: -.0010 + .0105 * sm(e / .060) + up
st.ladder(L_, st.inset(L, .0120), 9, [0, .08, .28, .5, .72, .92, 1], "GlassLamp", lens)
k = len(H.f)                                                     # the housing from behind
st.ladder(H, st.inset(L, .004), 4, 2, "PanelCavity", lambda q, e, x, f: .056, go=GO, close=False)
for i in range(k, len(H.f)):
    H.f[i].reverse()
bk = [H.vert(st.lift(q)[0] + GO * .012) for q in st.inset(L, .003)]
b2 = [H.vert(st.lift(q)[0] + GO * .056) for q in st.inset(L, .004)]
for i in range(len(bk)):
    j = (i + 1) % len(bk)
    st.face(H, [bk[j], bk[i], b2[i], b2[j]], "PanelCavity", None, False)
LOOK = Vector((.10, -.93, .30)).normalized()
g, g2 = Geo(), Geo()
for dx, dz, r in LED + [PRO]:
    p = st.lift(np.array((LX + dx, LZ + dz)))[0] + GO * .030
    big = r > .025
    g.lathe([(-.016, r + .005), (.004, r + .005), (.006, r + .001), (-.002, r)], ["LampBlack", "LampSilver", "LampBlack"], p, LOOK, 18 if big else 12)
    g.dome(p, LOOK, r, r * .45, "LampLens", 18 if big else 12, 3)
    g2.dome(p + LOOK * .003, LOOK, r, r * .45, "LampShell", 18 if big else 12, 3)
H.geo(g)
RIGP["Headlight"] = Part().geo(g2)

# ---- wheel arches: the skin's edge turned in, a liner, the inner wall ------------------------------------------------------
XW = .560
for ax, c0, cm, c1, row in S.ARCH:
    r1 = RI[row]
    edge = [G[r][c0] for r in range(0, r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
    for sx in (1, -1):
        e0 = [B.vert((sx * p.x, p.y, p.z)) for p in edge]
        e1 = [B.vert((sx * (p.x - .024), p.y, p.z)) for p in edge]
        e1b = [B.vert((sx * (p.x - .024), p.y, p.z)) for p in edge]
        e2 = [B.vert((sx * XW, ax + (p.y - ax) * 1.02, ZC + (p.z - ZC) * 1.02)) for p in edge]
        for i in range(len(edge) - 1):
            q = [e0[i], e0[i + 1], e1[i + 1], e1[i]]
            q2 = [e1b[i], e1b[i + 1], e2[i + 1], e2[i]]
            m = B.v
            for a_ in (q, q2):
                n = (m[a_[1]] - m[a_[0]]).cross(m[a_[2]] - m[a_[0]])
                c_ = (m[a_[0]] + m[a_[2]]) / 2
                if n.dot(Vector((0, ax - c_.y, ZC - c_.z))) < 0:
                    a_.reverse()
            B.face(q, "CarPaint", None, False)
            B.face(q2, "LampDark")
            I_ = INF if ax < 0 else INR
            I_.face([I_.vert(m[i_]) for i_ in reversed(q2)], "Underbody")                            # the liner's other side
        inner = [B.v[i] for i in e2]
        for a, b in zip(inner, inner[1:]):
            for flip in (False, True):
                I_ = B if not flip else INF if ax < 0 else INR
                tri = [I_.vert(a), I_.vert(b), I_.vert((sx * XW, ax, ZC - .06))]
                n = (I_.v[tri[1]] - I_.v[tri[0]]).cross(I_.v[tri[2]] - I_.v[tri[0]])
                if (n.x * sx < 0) != flip:
                    tri.reverse()
                I_.face(tri, "LampDark" if not flip else "Underbody", None, False)


# ---- what is only seen with parts gone --------------------------------------------------------------------------------------
def nose(x):
    return S.outline(S.s_nose(abs(x)))[1]


def tail(x):
    return S.outline(S.s_tail(abs(x)))[1]


Z_TUB, X_TUB, Y_T0, Y_T1 = .330, .400, -1.960, -1.080
g = Geo()
ring_ = []                                                       # the luggage tub: from the bonnet's edge down a step and into a deep box
for c in thin(range(NX, CI["HR"] + 1), 8):
    ring_.append(G[LAST][c] if c > NX else G[R_BT][NX])
for sx in (1, -1):
    rows = []
    for e in ring_:
        y = max(e.y, -2.05)
        yy = min(max(e.y, Y_T0), Y_T1)
        rows.append([Vector((sx * x, y_, z)) for x, y_, z in ((e.x + .012, y, e.z - .014), (e.x - .020, y, e.z - .024), (min(X_TUB + .01, e.x - .025), yy, min(.66, e.z - .07)), (min(X_TUB, e.x - .03), yy, Z_TUB))])
    sheet(g, rows, "BootLiner", lambda c, sx=sx: Vector((-sx, 0, .6)), other="CarPaint")
g.poly([(-X_TUB, Y_T0, Z_TUB), (X_TUB, Y_T0, Z_TUB), (X_TUB, Y_T1, Z_TUB), (-X_TUB, Y_T1, Z_TUB)], "BootLiner", (0, 0, 1))
fr = thin(both_row(lambda c, s: pt(R_BT, c, 0, .020, s) + Vector((0, 0, -.010)), 0, NX), 9)
xt = lambda x: max(-X_TUB, min(X_TUB, x * 1.04))
sheet(g, [fr, [Vector((p.x, p.y + .05, p.z - .006)) for p in fr], [Vector((xt(p.x), Y_T0 - .02, .50)) for p in fr], [Vector((xt(p.x), Y_T0, Z_TUB)) for p in fr]], "BootLiner", (0, .7, 1), other="CarPaint")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .015)) for s, p in hr], [Vector((s * p.x, p.y - .06, p.z - .030)) for s, p in hr], [Vector((s * min(p.x, X_TUB), Y_T1, .70)) for s, p in hr],
          [Vector((s * min(p.x, X_TUB), Y_T1, Z_TUB)) for s, p in hr]], "BootLiner", (0, -.6, 1), other="CarPaint")
g.box((-.17, -1.20, .72), (.17, -1.10, .80), "Battery")
xs = np.linspace(-.560, .560, 11)
fs = g.sweep([Vector((x, nose(x) + .135, .400)) for x in xs], [(0.022, 0.050), (0.004, 0.012), (0.004, -0.012), (0.022, -0.050), (-0.018, -0.050), (-0.018, 0.050)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
for s in (1, -1):                                                # crush cans, and the radiators that stand before the front wheels
    lo, hi = sorted((s * .425, s * .500))
    g.box((lo, nose(.45) + .150, .350), (hi, -1.760, .450), "EngineMetal")
    lo, hi = sorted((s * .500, s * .790))
    g.box((lo, -1.860, .215), (hi, -1.800, .470), "Chassis")
sheet(g, [[Vector((x, max(nose(x) + .17, -1.98), z)) for x in np.linspace(-.80, .80, 11)] for z in (.20, .53)], "PanelCavity", (0, -1, 0))
INF.geo(g)

# the engine under the rear lid: a flat six's air box with its two fans, seen from above and behind
Z_ENG = .560
bg = Geo()
le = [G[R_LT][c] for c in (CI["RC"], CI["R2"], CI["R1"], CI["R1"] + 2, CI["R0"])]
le = [Vector((p.x, p.y, p.z)) for p in le] + [Vector((-p.x, p.y, p.z)) for p in le[-2::-1]]
sheet(bg, [[p + Vector((0, -.012, -.010)) for p in le], [Vector((p.x * .95, p.y - .060, p.z - .020)) for p in le], [Vector((p.x * .86, p.y - .10, Z_ENG)) for p in le]], "EngineBay", (0, -1, .6), other="CarPaint")
for sx in (1, -1):
    rows = []
    for c in thin(range(CI["LP"], CI["RC"] + 1), 5):
        j = c - NX
        e = G[LAST][c] if c >= CI["LG"] else T[j][IGR]
        rows.append([Vector((sx * (e.x + (.008 if c >= CI["LG"] else .012)), e.y - .004, e.z - .016)), Vector((sx * (e.x - .035), e.y - .010, e.z - .050)), Vector((sx * min(e.x * .84, .58), min(e.y, 2.0), Z_ENG))])
    sheet(bg, rows, "EngineBay", lambda c, sx=sx: Vector((-sx, 0, .5)), other="CarPaint")
b1 = [T[CI["LP"] - NX][i] for i in (0, 3, 6, 8)]
fr = [(-1, q) for q in b1[:0:-1]] + [(1, q) for q in b1]
sheet(bg, [[Vector((s * p.x, p.y + .004, p.z - .016)) for s, p in fr], [Vector((s * p.x, p.y + .020, Z_ENG)) for s, p in fr]], "EngineBay", (0, 1, .3))
bg.box((-.58, 1.590, Z_ENG - .006), (.58, 2.060, Z_ENG), "EngineBay")
bg.rbox((-.440, 1.650, .56), (.440, 1.960, .740), "EnginePlastic", .03, 1)
bg.rbox((-.060, 1.640, .74), (.060, 1.900, .775), "EngineBlock", .012, 1)
for s in (1, -1):
    bg.cyl((s * .235, 1.800, .735), (s * .235, 1.800, .765), .135, "EngineMetal", 18)
    bg.tube([(s * .10, 1.93, .72), (s * .30, 2.00, .70), (s * .50, 1.93, .66)], .026, "EngineBright", 6)
INR.geo(bg)
for s in (1, -1):
    a, b = sorted((s * .110, s * .360))
    picture(INR, "fan", [(a, 1.675, .768), (b, 1.675, .768), (b, 1.925, .768), (a, 1.925, .768)])


def tail_in(x, z):
    return Vector((x, tail(x) - .150, z))


bg = Geo()                                                       # behind the rear bumper: the bare tail, silencers, the beam
sheet(bg, [[tail_in(x, z) for x in np.linspace(-.700, .700, 9)] for z in (.320, .730)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    e = tail_in(.700, .4)
    sheet(bg, [[Vector((s * .700, y, z)) for y in (e.y, AXR + RA + .02)] for z in (.320, .730)], "CarPaint", (s, 0, 0))
    lo, hi = sorted((s * .300, s * .660))
    bg.rbox((lo, 1.850, .215), (hi, 2.050, .335), "Exhaust", .045, 1)
    lo, hi = sorted((s * .440, s * .550))
    bg.box((lo, tail(.5) - .152, .500), (hi, tail(.5) - .105, .600), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .088, .550)) for x in np.linspace(.640, -.640, 11)], [(.022, .052), (.004, .012), (.004, -.012), (.022, -.052), (-.018, -.052), (-.018, .052)],
              "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
INR.geo(bg)

body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels ---------------------------------------------------------------------------------------------------------------
P = skin.panel(ZONES["bonnet"], paint, wall_mat="LampDark")
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")


def rect(u0, u1, z0, z1, cut=0.0):
    """An outline in the flat; cut: how far its inner end leans outward at the top."""
    L = np.array([(u0, z0), (u1, z0), (u1, z1), (u0 + cut, z1)])
    return L if u1 > u0 else np.array([L[1], L[0], L[3], L[2]])


def bar(st, part, L, lv, mat, n=6, rows=(0, .5, 1), tile=None):
    """A bar over the outline L: lv(fraction up) its level."""
    st.ladder(part, L, n, list(rows), mat, lambda q, e, x, f: lv(f), close=False, uv=(lambda a, f: ATLAS.uv(tile, a, f)) if tile else None)


# front bumper: one wide opening; its insert (blades, light bars, the middle's mesh) is the panel the game calls the grille
ZF = ZONES["bumper_front"]
mouth = [fi for fi in ZF if R_ML <= cell(fi)[0] < R_MT and cell(fi)[1] < CI["F5"]]
P, GR = Part(), Part()
with skin.holes(mouth):
    skin.skin_part(P, [fi for fi in ZF if fi not in set(mouth)], paint, back="PanelCavity", flange=.010, wall_mat="LampDark")
st = seat(mouth, whole)
U1 = st.P[:, 0].max()
L, tags = st.rounded(.002, lambda q: .050 if q[1] > .33 else .034)
st.opening(P, L, tags, "CarPaint", depth=.016)
st.ring(P, [(L, -.012), (st.inset(L, .003), -.070)], "LampDark")
k = Part()                                                       # its floor: the whole cells, so nothing shows past the rounded corners
for fi in mouth:
    k.face([k.vert(V[v] - skin.CN[(fi, v)] * .070) for v in F[fi][0]], "LampDark")
fit.absorb(P, k.coarse(.3))
k = Part()
for fi in mouth:
    k.face([k.vert(V[v] - skin.CN[(fi, v)] * .074) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.15))
sz = lambda x: S.s_nose(x)                                        # the place in the flat of a point x out from the middle
st.ring(GR, [(st.inset(L, .0005), -.010), (st.inset(L, .012), -.008), (st.inset(L, .013), -.030)], "LampDark", smooth=False)      # a black frame
bar(st, GR, rect(-sz(.395), sz(.395), .402, .440), lambda f: -.010 - .004 * f, "LampDark", 12)                                # the panel over the middle opening
bar(st, GR, rect(-sz(.395), sz(.395), .392, .402), lambda f: -.050 + .040 * f, "LampDark", 12, (0, 1))
for s in (1, -1):
    u0, u1 = sz(.395), U1 - .020
    bar(st, GR, rect(s * u0, s * u1, .424, .436), lambda f: -.010 - .006 * abs(f - .5), "LampDark", 7)
    for z in (.350, .305, .260):                                 # blades: the lit upper face leans forward and down
        bar(st, GR, rect(s * u0, s * u1, z, z + .026), lambda f: -.014 - .016 * max(0, f - .25) / .75, "Blade", 7, (0, .25, 1))
        bar(st, GR, rect(s * u0, s * u1, z - .004, z), lambda f: -.040 + .026 * f, "LampDark", 7, (0, 1))
    bar(st, GR, rect(s * sz(.245), s * sz(.392), .232, .400), lambda f: -.016 - .004 * f, "TrimGrey", 3)                        # the post between the openings
    bar(st, GR, rect(s * sz(.2445), s * sz(.245), .232, .400), lambda f: -.016, "LampDark", 1)
    for a, b in ((.2445, -.016), (.3925, -.018)):                # its sides
        u = s * sz(a)
        q = [GR.vert(st.lift(np.array((u, z)), l_)[0]) for z, l_ in ((.232, -.06), (.232, b), (.400, b), (.400, -.06))]
        out_ = s if a > .3 else -s
        n = (GR.v[q[1]] - GR.v[q[0]]).cross(GR.v[q[2]] - GR.v[q[0]])
        GR.face(q if n.x * out_ > 0 else q[::-1], "TrimGrey", None, False)
m0 = rect(-sz(.244), sz(.244), .228, .398)                       # the middle's mesh, the dark behind it is the bumper's
st.ladder(GR, m0, 6, 2, "LampMesh", lambda q, e, x, f: -.034, close=False, face_uv=lambda qs: ATLAS.mesh_uv([(q[0], q[1]) for q in qs]))
# the light bar at the top of each side opening: drive light and turn signal
BARL = rect(sz(.415), U1 - .036, .393, .411)
Q = Part()
bar(st, Q, BARL, lambda f: -.009 + .004 * math.sin(math.pi * f), "Trim", 9, (0, .25, .5, .75, 1), "corner")
bar(st, Q, rect(sz(.395), U1 - .020, .386, .393), lambda f: -.030 + .021 * f, "LampDark", 7, (0, 1))
fit.absorb(GR, Q)
fit.absorb(GR, fit.mirror(Part, Q))
bar(st, RIGP.setdefault("TurnFront", Part()), BARL, lambda f: -.006 + .004 * math.sin(math.pi * f), "LampShell", 9, (0, .25, .5, .75, 1))
P.build("body_panel_bumper_front", body)
GR.build("body_panel_grille", body)

# rear bumper: the black panel low in it, with the tail pipes, the plate, side slots and reflectors
ZR_ = ZONES["bumper_rear"]
blk = [fi for fi in ZR_ if R_ML <= cell(fi)[0] < R_MT and cell(fi)[1] >= CI["LG"]]
P = Part()
with skin.holes(blk):
    skin.skin_part(P, [fi for fi in ZR_ if fi not in set(blk)], paint, back="PanelCavity", wall_mat="LampDark")
st = seat(blk, whole)
TU = lambda x: S.SMAX - S.s_tail(abs(x))
U1 = st.P[:, 0].max()
L, tags = st.rounded(.002, lambda q: .016 if q[1] > .36 else .030)
st.opening(P, L, tags, "CarPaint", depth=.014)
st.ring(P, [(L, -.010), (st.inset(L, .002), -.012)], "LampDark")
X_PIPE, Z_PIPE, PW, PH = .425, .338, .086, .047                  # the oval tail pipe and the moulded collar it stands in
DP = .128, .072                                                  # the collar's field in the panel: half width, half height
us = [TU(X_PIPE - DP[0]), TU(X_PIPE + DP[0])]


def uo(z, d=0.0):
    """The opening's outer end at height z, d inside it (it leans: further round the corner at its foot)."""
    best = 0.0
    for p, q in zip(L, np.roll(L, -1, 0)):
        if (p[1] - z) * (q[1] - z) <= 0 and abs(p[1] - q[1]) > 1e-9:
            best = max(best, p[0] + (q[0] - p[0]) * (z - p[1]) / (q[1] - p[1]))
    return best - d


def lean_bar(s, u0, z0, z1, d, lv, mat, n=8, rows=(0, 1)):
    """A bar from u0 out to the opening's leaning end."""
    q = np.array([(u0, z0), (uo(z0, d), z0), (uo(z1, d), z1), (u0, z1)]) * (s, 1)
    st.ladder(P, q if s > 0 else q[[1, 0, 3, 2]], n, list(rows), mat, lambda q_, e, x, f: lv(f), close=False, exact=True)


st.ladder(P, st.inset(L, .002), 16, 3, "TrimGrey", lambda q, e, x, f: -.011, stops=[s * u for s in (1, -1) for u in us + [U1 - .030, U1 - .050]], keep=lambda x, f: not us[0] < abs(x) < us[1], exact=True)
for s in (1, -1):
    a0, a1 = us
    um, hw = (a0 + a1) / 2, (a1 - a0) / 2
    zb = lambda u: st.span(st.inset(L, .002), s * u)
    n = 36
    an = [2 * math.pi * (i + .5) / n for i in range(n)]
    zmid = Z_PIPE

    def oval_(w, h, p):
        return [(um + w * math.copysign(abs(math.cos(a)) ** p, math.cos(a)), zmid + h * math.copysign(abs(math.sin(a)) ** p, math.sin(a))) for a in an]
    field = []                                                   # its border: the gap left in the panel, foot and head as the opening runs
    for a in an:
        c_, s_ = math.cos(a), math.sin(a)
        k = 1 / max(abs(c_), abs(s_))
        u = um + hw * c_ * k
        lo_, hi_ = zb(u)
        field.append((u, zmid + (s_ * k) * ((hi_ - zmid) if s_ > 0 else (zmid - lo_))))
    kx = hw / DP[0]                                              # (metres out from the middle to the flat's)
    loops = [(field, -.011), (oval_((PW + .030) * kx, PH + .021, .80), -.0085), (oval_((PW + .019) * kx, PH + .013, .86), .0050), (oval_((PW + .011) * kx, PH + .008, .88), .0062),
             (oval_((PW + .0065) * kx, PH + .005, .90), .0020), (oval_((PW + .006) * kx, PH + .0045, .90), -.060)]
    rows_ = [[st.lift(np.array((s * u, z)), lv) for u, z in pts] for pts, lv in loops]
    ids = [[P.vert(p) for p, _n in r] for r in rows_]
    for r0, r1, m, smooth in zip(ids, ids[1:], ("TrimGrey", "TrimGrey", "TrimGrey", "TrimGrey", "LampDark"), (True, True, True, True, True)):
        for i in range(n):
            j = (i + 1) % n
            q = [r0[i], r0[j], r1[j], r1[i]]
            st.face(P, q if s > 0 else q[::-1], m, None, smooth)
    mid_ = P.vert(st.lift(np.array((s * um, zmid)), -.060)[0])
    for i in range(n):
        q = [ids[-1][i], ids[-1][(i + 1) % n], mid_]
        st.face(P, q if s > 0 else q[::-1], "LampDark", None, False)
    r0 = us[1] + .016                                            # the reflector along the top, and the side slots under it
    lean_bar(s, r0, .413, .441, .010, lambda f: -.0065, "DeepRed")
    lean_bar(s, r0, .408, .413, .012, lambda f: -.0105 + .004 * f, "LampDark")
    for z in (.376, .334, .292):
        lean_bar(s, r0 + .020, z - .016, z + .014, .016, lambda f: -.0080, "LampDark")
        lean_bar(s, r0 + .020, z + .014, z + .022, .016, lambda f: -.0070 + .006 * f, "Blade")
k = Part()
for fi in blk:
    k.face([k.vert(V[v] - skin.CN[(fi, v)] * .057) for v in F[fi][0]], "LampDark")
fit.absorb(P, k.coarse(.3))
k = Part()
for fi in blk:
    k.face([k.vert(V[v] - skin.CN[(fi, v)] * .060) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.15))
yp = st.lift(np.array((0.0, .38)))[0].y - .011
g = Geo()
g.box((-.212, yp - .010, .308), (.212, yp + .0015, .432), "LampDark")       # a dark bed, the plate in it
g.box((-.200, yp - .004, .318), (.200, yp + .0040, .422), "LampDark")
P.geo(g)
picture(P, "plate", [(.198, yp + .0046, .320), (-.198, yp + .0046, .320), (-.198, yp + .0046, .420), (.198, yp + .0046, .420)])
P.build("body_panel_bumper_rear", body)

# engine lid: the fins in front, the lid's skin behind them down to the lamp band
P = Part()
VT = ZONES["vents"]
with skin.holes(VT):
    skin.skin_part(P, ZONES["boot"], paint, back="PanelCavity", wall_mat="LampDark")
v0 = min(V[v].y for fi in VT for v in F[fi][0])
v1 = max(V[v].y for fi in VT for v in F[fi][0])
vx = max(V[v].x for fi in VT for v in F[fi][0])
skin.recess(P, VT, .010, "Trim", "LampDark", None, inset=.004, behind="PanelCavity", tile=lambda p: ATLAS.uv("slats", .5 + .5 * p.x / vx, max(0, min(1, (p.y - v0) / (v1 - v0)))))
P.build("body_panel_boot", body)

# doors with their glass
for s, sx in (("L", 1), ("R", -1)):
    P = Part()
    zd = ZONES["door_" + s]
    with skin.holes(ZONES["doorglass_" + s]):
        skin.skin_part(P, zd, paint, back=lambda fi: "Interior", wall_mat="LampDark")
    if s == "L":
        DQ, DG = Part(), Part()
        top_b = max(V[v].dot(LEAN) for fi in ZONES["doorglass_L"] for v in F[fi][0])
        skin.window(ZONES["doorglass_L"], DQ, DG, skin.on_plane((0, 1, 0), LEAN), .003, lambda q: .20 if (q[0] < .0 and q[1] > top_b - .10) else .010, "Trim", .011, .0034, turn=14.0,
                    n=9, rows=3)
    fit.absorb(P, DQ if s == "L" else fit.mirror(Part, DQ))
    gl = DG if s == "L" else fit.mirror(Part, DG)
    g = Geo()                                                    # the flush handle in its shallow cup
    y0, z0 = .395, .700
    x0 = S.outline(S.s_y(y0))[0]
    g.rbox((sx * (x0 - .020), y0 - .108, z0 - .024), (sx * (x0 + .0018), y0 + .104, z0 + .026), "LampDark", .0018, 1)
    g.rbox((sx * (x0 - .012), y0 - .104, z0 - .018), (sx * (x0 + .0062), y0 + .100, z0 + .022), "CarPaint", .005, 1)
    P.geo(g)
    g = Geo()                                                    # the door's card inside
    lo, hi = sorted((sx * .772, sx * .730))
    g.box((lo, -.52, .395), (hi, .40, .455), "Dash")
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    gl.build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))

# side marker: a black blade with a light in it, from the front arch forward along the bumper's upper edge
R_S = R_BT - 3


def marker(part, lev, mat, lo, hi, c0, c1, crown=0.0):
    strip(part, R_S, c0, c1, lambda h: h - hi, lambda h: h - lo, lev, mat, 14, 2, None, crown, (2, 0))


mk = (CI["F6"] - .2, CI["A0"] - .10)
Q = Part()
marker(Q, .0012, "LampDark", .005, .046, *mk)
marker(Q, .0070, "AmberDim", .017, .031, mk[0] + .55, mk[1] - .2, .0015)
Part_ = Part()
fit.absorb(Part_, Q)
fit.absorb(Part_, fit.mirror(Part, Q))
RIGP["TurnSide"] = Part()
marker(RIGP["TurnSide"], .0100, "LampShell", .017, .031, mk[0] + .55, mk[1] - .2, .0015)
Part_.build("body_panel_bumper_front_marker", body)

rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# mirrors, standing on the door's shoulder
g = Geo()
x0, x1, y0, y1, z0, z1 = .838, 1.018, -.440, -.315, .878, .985
m_ = Geo()
m_.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", .040, 2)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in m_.bm.verts:
    t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
    k = lerp(.60, 1.0, t ** .5)
    o = (v.co.x - x0) / (x1 - x0)
    v.co.x, v.co.z = cx + (v.co.x - cx) * lerp(.80, 1.0, t ** .5), cz + (v.co.z - cz) * k * lerp(1.0, .84, o)
    v.co.y += .10 * (v.co.x - x0)
m_.shade(50)
g.stamp(m_)
m_.bm.free()
out = [(p.x, p.y) for p in sk.round_poly([(x0 + .014, z0 + .012), (x1 - .014, z0 + .018), (x1 - .014, z1 - .018), (x0 + .014, z1 - .012)], [.028] * 4, 3)]
g.poly([(a, y1 + .0015 + .10 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
g.bar((.800, -.420, .838), (x0 + .035, -.385, .895), .070, .030, "LampDark", (0, 0, 1), .012)
cp.side_pair(g, "body_panel_mirror", body)

# small parts on the body
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.50, -.780), (.10, -.800), blade=.52)
cp.wiper(d, SG, (-.10, -.925), (-.46, -.780), blade=.46)
Part().geo(d).build("body_details", body)


def pipe(part, s):
    """A tail pipe: a rounded oblong mouth, dark inside."""
    n = 28
    def ring_(w, h, y):
        o = []
        for i in range(n):
            a = 2 * math.pi * i / n
            ca, sa = math.cos(a), math.sin(a)
            o.append(part.vert((s * X_PIPE + w * math.copysign(abs(ca) ** .90, ca), y, Z_PIPE + h * math.copysign(abs(sa) ** .90, sa))))
        return o
    y = st.lift(np.array((s * TU(X_PIPE), Z_PIPE)))[0].y
    R_ = [ring_(PW, PH, y - .060), ring_(PW, PH, y + .0135), ring_(PW - .0015, PH - .0015, y + .0150), ring_(PW - .0050, PH - .0050, y + .0130), ring_(PW - .0070, PH - .0070, y - .055)]
    for a, b, m in zip(R_, R_[1:], ("ChromeDark", "Silver", "Silver", "GrilleDark")):
        for i in range(n):
            j = (i + 1) % n
            part.face([a[j], a[i], b[i], b[j]], m)
    mid = part.vert((s * X_PIPE, y - .055, Z_PIPE))
    for i in range(n):
        part.face([R_[-1][(i + 1) % n], R_[-1][i], mid], "LampDark", None, False)


P = Part()                                                       # by themselves: the garage changes them
for s in (1, -1):
    pipe(P, s)
P.build("body_exhaust", body)
for i_, s in enumerate((1, -1)):
    cp.exhaust_mouth(i_ + 1, (s * X_PIPE, st.lift(np.array((s * TU(X_PIPE), Z_PIPE)))[0].y + .015, Z_PIPE), .060, body)

# ---- cabin ----------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL, YB, YR = .195, .760, 1.060                                  # floor, where the rear seats' step begins, the cabin's rear wall
it.poly([(-.73, -.70, ZFL), (.73, -.70, ZFL), (.73, YB, ZFL), (.53, YB, ZFL), (.53, YR, ZFL), (-.53, YR, ZFL), (-.53, YB, ZFL), (-.73, YB, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * .730, y, ZFL) for y in (-.70, -.60)], [(s * .735, y, .84) for y in (-.70, -.60)]], "Interior", (-s, 0, 0))
    it.grid([[(s * .730, y, ZFL) for y in (-.60, 0, .52)], [(s * .770, y, .300) for y in (-.60, 0, .52)]], "Interior", (-s, 0, 0))
    low_ = [(.730, .52), (.730, YB), (.530, YB), (.530, YR)]
    it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .740) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
    it.poly([(s * .530, YB, .740), (s * .730, YB, .740), (s * .700, YR, .740), (s * .530, YR, .740)], "Interior", (0, 0, 1))
    it.grid([[(s * x, y, .740) for x, y in ((.730, .52), (.730, YB), (.690, .95), (.655, YR))], [(s * x, y, z) for x, y, z in ((.715, .54, .890), (.700, YB, .900), (.668, .95, .918), (.640, YR, .930))]], "Interior", (-s, 0, 0))
    it.rbox((s * .745, -.60, .285), (s * .800, .12, .305), "Trim", .006, 1)                                          # sill plate
it.poly([(-.53, YR, ZFL), (.53, YR, ZFL), (.53, YR, .740), (-.53, YR, .740)], "Interior", (0, -1, 0))
it.poly([(-.70, YR, .740), (.70, YR, .740), (.640, YR, .930), (-.640, YR, .930)], "Interior", (0, -1, 0))
it.poly([(-.640, YR, .930), (.640, YR, .930), (.60, 1.30, .945), (.50, 1.585, .950), (-.50, 1.585, .950), (-.60, 1.30, .945)], "Interior", (0, 0, 1))      # the shelf over the engine
DX = .37
cp.dashboard(it, -.690, -.330, .862, .70, .45, cluster_x=DX)
cp.steering_wheel(it, (DX, -.195, .780), tilt=20.0, r=.175, spokes=3, column=.20)
for s in (1, -1):
    cp.seat(it, s * DX, .02, .40, w=.50, cushion=.47, back_h=.60, recline=18.0, bolster=.06)
    cp.seat(it, s * .28, .78, .46, w=.46, cushion=.28, back_h=.34, recline=20.0, bench=True)
it.rbox((-.095, -.42, ZFL), (.095, .46, .470), "Dash", .03)
cp.gear_lever(it, 0.0, -.10, .470, h=.06)
cp.rearview_mirror(it, (0.0, -.130, 1.185))
it.to_object("body_interior", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
zu = .170
half = [G[0][c] for c in range(NC) if G[0][c] is not None]
for ax0, ax1 in ((-2.12, AXF - RA), (AXF + RA, AXR - RA), (AXR + RA, 2.10)):
    pts = [p for p in half if ax0 - .03 <= p.y <= ax1 + .012 and abs(p.x) > .40]
    pts.sort(key=lambda p: p.y)
    if len(pts) > 1:
        u_.grid([[(-p.x + .004, p.y, p.z + .010) for p in pts], [(p.x - .004, p.y, p.z + .010) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    u_.poly([(-XW, ax - RA, zu + .01), (XW, ax - RA, zu + .01), (XW, ax + RA, zu + .01), (-XW, ax + RA, zu + .01)], "Underbody", (0, 0, -1))
u_.rbox((-.20, 1.30, .178), (.20, 1.75, .240), "Chassis", .03)
for s in (1, -1):
    u_.cyl((s * .10, AXR, .200), (s * .66, AXR, WR), .024, "Chassis", 8)
    u_.cyl((s * .45, AXR - .20, .185), (s * .64, AXR, WR - .10), .024, "Chassis", 8)
    u_.cyl((s * .42, AXF, .230), (s * .66, AXF, WR), .020, "Chassis", 8)
    u_.cyl((s * .42, AXF + .16, .185), (s * .64, AXF, WR - .10), .024, "Chassis", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: five pairs of slim spokes, wider at the back ------------------------------------------------------------------
RIM = .252


def spec(WW, deep):
    af = cw.flange_a(WW)
    return dict(R=WR, W=WW, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.004), valve=False,
                disc=dict(r=.178, a=af - .085 - deep, th=.024), caliper=dict(mat="Caliper", outer=.030),
                face=[dict(kind="spokes", n=5, twin=.070, r0=.050, r1=RIM - .006, a0=af - .040 - deep, a1=af - .010, w0=.017, w1=.018, th=.028, mat="Rim", side_mat="RimShade", curve=.55, K=4),
                      dict(kind="ring", prof=[(af - .075 - deep, 0.0), (af - .075 - deep, .070), (af - .036 - deep, .070), (af - .034 - deep, .062), (af - .036 - deep, 0.0)], mat="Rim", N=20),
                      dict(kind="cap", r=.033, a=af - .036 - deep, h=.008, mat="RimShade", shape="flat"),
                      dict(kind="lugs", n=5, r=.052, a=af - .036 - deep, mat="RimDark", size=.008, h=.008, phase=90.0 + 36)])


WF, WB_ = .245, .285
cw.add_wheels(root, spec(WF, 0.0), spec(WB_, .018), .7900, .7750, AXF, AXR)

DIAL = (DX, .862 + .022)
cg.finish(root, rig, NAME, OUT, (WR, (WF + WB_) / 2, RIM), DIAL)
cg.save(OUT)
