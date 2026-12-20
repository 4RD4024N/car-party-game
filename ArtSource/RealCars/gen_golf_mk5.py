"""
The five-door hot hatch of 2005 (golf-mk5), built from nothing:

  blender -b --python gen_golf_mk5.py -- <out .blend>

golf_mk5_shell.py holds the outer skin: one grid of quads whose lines are the car's own part lines. Here the grid is divided into
parts along those lines (cargrid.py). What is this car's own: the black shield in the nose (upper honeycomb with a red line round it, a
plain band, lower honeycomb) that is the panel the game calls the grille; a hatch cut round one-piece tail lamps with two rounds in each, carrying the
rear window; four doors; unpainted black lip, sills and lower rear bumper. No badges, no lettering.
Game-ready: one texture (caratlas.py, golf-mk5.png beside the .blend) and eleven materials (the tail lamps' red pane is the eleventh).
"""
import bpy, math, os, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carparts as cp
import carwheels as cw
import carheadlamps as hl
import carskin as sk
import cargrid as cg
import carfit as fit
import golf_mk5_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from golf_mk5_shell import CI, RI, NX, NR, NC, SK, JS, AXF, AXR, WR, ZC, RA, IGF

Geo = cp.Geo
NAME = "golf-mk5"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

# the tail lamp's picture, true to size (metres): x outward along the lamp from its outer round's middle, y up from the rounds' height
LAMP_X, LAMP_Y = (-.282, .262), (-.125, .155)
ROUNDS = [dict(x=0.0, R=.0775, bulb=(.78, .27, .035)), dict(x=-.1660, R=.0665, bulb=(.50, .52, .54))]      # the indicator's, the reversing lamp's
COLLAR = .0105


class Mine(Atlas):
    """This car's own pictures, in places its intercooler and its three-lens lamp do not need."""

    def _cooler(self, s, t):
        """The tail lamp: bright red, going over to orange at its head; in it two deep round glasses, each with a chrome-ringed bulb."""
        x, y = lerp(*LAMP_X, s), lerp(*LAMP_Y, t)
        soft = lambda v: np.clip(v, 0, 1) ** 2 * (3 - 2 * np.clip(v, 0, 1))
        c = np.full(s.shape + (3,), 1.0) * (.74, .012, .012)
        c = self._mix(c, (.88, .120, .018), soft((y - .035) / .075) * .85)
        c = c * (.92 + .08 * np.sin(x * 2 * np.pi / .0075))[..., None]                                 # fine upright flutes
        slat = self._band(y, -.045, .054, .004) * soft((x - .100) / .012) * (1 - soft((x - .170) / .030))      # louvres at the car's side
        c = self._mix(c, (.16, .004, .004), self._band((y / .0165) % 1, .18, .62, .10) * slat * .85)
        c = self._mix(c, (.90, .070, .050), self._band((y / .0165) % 1, .66, .80, .06) * slat * .8)
        for o in ROUNDS:
            X, R = x - o["x"], o["R"]
            r, an = np.hypot(X, y), np.arctan2(y, X)
            c = self._mix(c, (.80, .030, .026), self._band(r, R, R + COLLAR, .002))                    # the round's collar
            c = self._mix(c, (.24, .005, .005), np.maximum(self._band(r, R + COLLAR - .0020, R + COLLAR + .0004, .0014), self._band(r, R - .0020, R + .0012, .0014)))
            deep = np.array((.17, .006, .008)) + np.array((.36, .008, .008)) * (soft((r - .030) / (R - .030)) ** 1.6)[..., None]
            c = self._mix(c, deep, 1 - self._step(r, R - .0010, .0018))
            ring = .30 + .42 * soft(.5 + .5 * np.sin(an)) + .20 * np.exp(-((an + 2.2) / .35) ** 2)
            c = self._mix(c, ring[..., None] * np.array((.97, 1.0, 1.03)), self._band(r, .0238, .0298, .0016))
            c = self._mix(c, (.035, .008, .008), self._band(r, .0298, .0345, .0016))
            spoke = .75 + .30 * np.abs(np.sin(an * 8)) * soft(r / .012) + .20 * np.exp(-(r / .006) ** 2)
            c = self._mix(c, np.array(o["bulb"]) * spoke[..., None], 1 - self._step(r, .0240, .0014))
        return c

    def _lamp(self, s, t):
        """The head lamp's floor: a dark bezel, at its foot a clear strip pressed in upright flutes."""
        c = np.full(s.shape + (3,), .020)
        c = self._mix(c, (.034, .035, .038), self._band((t * 11) % 1, .1, .5, .2) * self._step(t, .30, .02))
        fl = .25 + .24 * (np.sin(s * np.pi * 2 * 52) > 0) + .10 * np.sin(np.pi * np.clip(t / .24, 0, 1))
        c = self._mix(c, fl[..., None] * np.array((.97, 1.0, 1.03)), self._band(t, .015, .235, .012))
        return self._mix(c, (.012, .012, .013), self._band(t, .235, .275, .01))

    def _mesh(self, s, t):
        return Atlas._mesh(self, s, t) * .42                     # this car's honeycomb is black, not grey

    def _cover(self, s, t):
        """The engine's black cover from above: ribs, four coil wells, a bright filler cap."""
        c = np.full(s.shape + (3,), .030)
        c = self._mix(c, (.062, .063, .066), self._band((s * 7) % 1, .2, .65, .12) * self._band(t, .30, .96, .01))
        for k in (.14, .38, .62, .86):
            c = self._mix(c, (.10, .10, .105), 1 - self._step(np.hypot((s - k), (t - .16) * 2), .085, .02))
            c = self._mix(c, (.014, .014, .015), 1 - self._step(np.hypot((s - k), (t - .16) * 2), .055, .02))
        return c


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.026, 0.027, 0.029), 0.0, 0.70), Gloss=((0.0065, 0.0065, 0.0075), 0.0, 0.2), RedLine=((.56, .012, .014), 0.0, .4),
             BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), Seat=((0.050, 0.050, 0.054), 0.0, 0.70), Silver=((.46, .47, .49), 0.0, .3), TailWall=((.20, .005, .005), 0.0, .4))
hl.materials()
cp.mat("GlassTail", (.46, .006, .008), 0.0, .05, .30)               # the tail lamps' pane: red, seen through; a pane of its own, so it cracks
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
R_LI, R_ML, R_MT, R_BT, R_SH, R_LT = (RI[k] for k in ("li", "ml", "mt", "bt", "sh", "lt"))
R_LU = NR - 2                                                    # the tail lamps' upper edge
C_GL = CI["B1"] + 1                                              # the rear window's upper edge (a ring column over T)
skin.sharpen([G[R_LI][c] for c in range(NC)])
for r_ in (R_BT, R_SH):
    skin.sharpen([G[r_][c] for c in range(CI["RC"] - 2, NC)])
skin.sharpen([G[LAST][c] for c in range(CI["WB"], CI["DE"] + 1)])
skin.sharpen([G[LAST][c] for c in range(CI["RC"], NC)])
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["B0"] + 1)])
for c in ("HR", "WB", "B1"):
    skin.sharpen(T[CI[c] - NX])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if c < NX and r >= R_ML:
            return "grille"
        if c < CI["LE"] and R_BT <= r < R_LT:
            return "headlamp" + s
        if c < CI["A0"] and r < R_BT:
            return "bumper_front"
        if c >= CI["RC"] and r >= R_SH:
            return "taillamp" + s if c < CI["R2"] and R_LT <= r < R_LU else "boot"
        if c >= CI["B1"] and r < R_LT:
            return "bumper_rear"
        if c >= CI["B1"] and r < R_LU:
            return "taillamp" + s
        if CI["DF"] <= c < CI["DR"] and r >= R_ML:
            return "door" + s
        if CI["DR"] <= c < CI["DE"] and r >= R_ML:
            return "rdoor" + s
        return "body"
    if tag == "top":                                             # its rows are the ring's columns, its columns run out from the middle
        cc = r + NX
        if cc < CI["HR"]:
            return "bonnet"
        if CI["WB"] <= cc < CI["WT"] and c < IGF:
            return "glass_front"
        if cc >= C_GL:
            return "glass_rear"
        return "boot" if cc >= CI["B1"] else "body"
    if 1 <= r < SK - 2:
        if CI["GS"] <= c < CI["BF"]:
            return "doorglass" + s
        if CI["BG"] <= c < CI["GE"]:
            return "rdoorglass" + s
    if r < SK - 2:
        if CI["DF"] <= c < CI["DR"]:
            return "door" + s
        if CI["DR"] <= c < CI["DE"]:
            return "rdoor" + s
    return "body"


skin.close(zone)
V, F, ZONES = skin.V, skin.F, skin.zones
seat, left, cell = skin.seat, skin.left, skin.cell
BACK = Vector((0, 1, 0))
AT = {}                                                          # skin point -> (row, column, side) of the ring
for r_ in range(NR):
    for c_ in range(NC):
        if G[r_][c_] is not None:
            for sx in (1, -1):
                AT.setdefault(skin.vid((sx * G[r_][c_].x, G[r_][c_].y, G[r_][c_].z)), (r_, c_, sx))
BVH = BVHTree.FromPolygons([tuple(v) for v in V], [f[0] for f in F])


def whole(v, fi):
    """A ring point laid flat, both sides of the car at once: arc length from the car's end (right side negative), height."""
    r, c, sx = AT[v]
    s = S.col_s(c, V[v].z)
    return sx * (s if c < NC / 2 else S.SMAX - s), V[v].z


def hit(at, way):
    """(point, outward normal) where a ray meets the skin."""
    p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 6.0)
    return p, (n if n.dot(Vector(way)) < 0 else -n)


def paint(fi):
    """Paint; the unpainted lip, sills and lower rear bumper; the belt's seal, the black between the side windows, the cowl."""
    _v, t, r, c, _s = F[fi]
    if t == "ring":
        if r < R_LI or (CI["A1"] <= c < CI["B0"] and r < R_ML) or (c >= CI["B1"] and r < R_MT):
            return "TrimGrey"
    if t == "top" and r + NX == CI["HR"]:
        return "Trim"
    if t == "side":
        if r == 0 and CI["DF"] <= c < CI["DE"]:
            return "Trim"
        if 1 <= r < SK - 2 and (CI["BF"] <= c < CI["BG"] or CI["DF"] <= c < CI["GS"] or CI["GE"] <= c < CI["DE"]):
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


def twice(dst, fn):
    """Builds fn(part) on the left into dst, and its mirror image."""
    Q = Part()
    fn(Q)
    fit.absorb(dst, Q)
    fit.absorb(dst, fit.mirror(Part, Q))


# ---- body -----------------------------------------------------------------------------------------------------------------
def body_back(fi):
    _v, t, r, c, _s = F[fi]
    if t == "ring" and not (CI["HR"] <= c < CI["B0"]):
        return "CarPaint"
    return "Interior"


def no_back(fi):
    _v, t, r, c, _s = F[fi]
    return t == "ring" and (CI["DF"] <= c < CI["DE"]) and r < 3


B = Part()
OPEN = [fi for z in ("glass_front", "taillamp_L", "taillamp_R", "headlamp_L", "headlamp_R") for fi in ZONES[z]]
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
    POS = skin.skin_part(B, ZONES["body"], paint, flange=0.018, wall_mat="LampDark", back=body_back, skip_back=no_back, back_to=back_home)
fit.absorb(B, _bc.coarse(.5))
fit.absorb(INF, _bf.coarse(.6))
fit.absorb(INR, _br.coarse(.25))

# the middle pillar, behind the gap between the two doors: without it the sky shows through
post = [(G[r][CI["DR"]], (G[r][CI["DR"] + 1] - G[r][CI["DR"] - 1]).normalized()) for r in range(2, NR)] + [(W[r][CI["DR"] - CI["WB"]], (W[r][CI["DR"] + 1 - CI["WB"]] - W[r][CI["DR"] - 1 - CI["WB"]]).normalized()) for r in range(1, SK)]
for sx in (1, -1):
    for out_ in (True, False):
        rows_ = []
        for i, (p, along_) in enumerate(post):
            a, b = post[max(0, i - 1)][0], post[min(len(post) - 1, i + 1)][0]
            n = along_.cross(b - a).normalized()
            q = [p + along_ * d - n * (.028 if out_ else .050) for d in (-.050, .050)]
            rows_.append([B.vert((sx * v.x, v.y, v.z)) for v in q])
        for a, b in zip(rows_, rows_[1:]):
            q = [a[0], a[1], b[1], b[0]]
            B.face(q if (sx > 0) == out_ else q[::-1], "LampDark" if out_ else "Interior", None, not out_)

# behind the hatch's gap along the ledge and between the two lamps, where no flange of the body's reaches
runs = [[(G[r][CI["RC"]], G[r][CI["RC"] + 1] - G[r][CI["RC"] - 1]) for r in range(R_SH - 1, R_LT + 1)],
        [(G[R_SH][c], G[R_SH + 1][c] - G[R_SH - 1][c]) for c in range(CI["RC"] - 1, NC)],
        [(G[R_LT][c], G[R_LT + 1][c] - G[R_LT - 1][c]) for c in range(CI["B1"], CI["RC"] + 1)]]
for n_run, run in enumerate(runs):
    for sx in (1, -1):
        rows_ = []
        for i, (p, way) in enumerate(run):
            a, b = run[max(0, i - 1)][0], run[min(len(run) - 1, i + 1)][0]
            way = way.normalized()
            n = way.cross(b - a).normalized()
            n = n if n.y > 0 else -n
            beside = n_run == 2       # beside a lamp: narrow, its bowl is deeper than this strip
            w_, d_ = (.0075, .014) if beside else (.024, .020)
            rows_.append([B.vert((sx * v.x, v.y, v.z)) for v in (p - way * w_ - n * d_, p + way * w_ - n * d_)])
        for a, b in zip(rows_, rows_[1:]):
            q = [a[0], a[1], b[1], b[0]]
            m = (B.v[q[1]] - B.v[q[0]]).cross(B.v[q[2]] - B.v[q[0]])
            B.face(q if m.y > 0 else q[::-1], "LampDark", None, False)

# ---- windscreen ----------------------------------------------------------------------------------------------------------
glass = {}
foot, head = T[CI["WB"] - NX][0], T[CI["WT"] - NX][0]
P = Part()
row_ = [(p.x, p.dot((head - foot).normalized())) for p in T[CI["WB"] - NX]]
foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
skin.window(ZONES["glass_front"], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .050, lambda q: "Trim" if q[1] < foot_b(q[0]) + .03 else "CarPaint", .015, .0042, band=.026, n=8, rows=4)
glass["body_glass_front"] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = Vector((-.47, 0, .88)).normalized()                       # the side windows' tumblehome
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse")}


# ---- head lamps: the wing's opening; the unit itself is a panel of its own ---------------------------------------------------
HU, HW_ = Vector((.865, .50, 0)).normalized(), Vector((-.35, .606, .716)).normalized()        # the plane the lamp lies in
GO = Vector((-.30, .80, -.42)).normalized()                      # into it
LOOK = Vector((.10, -.90, .40)).normalized()                     # where its two lights look
zl = left(ZONES["headlamp_L"])
st = seat(zl, skin.on_plane(HU, HW_))
hx0, hx1 = st.P[:, 0].min(), st.P[:, 0].max()
hzm = st.P[:, 1].mean()
L, tags = st.rounded(lambda q: .0022 + .0090 * sm((q[0] - hx0 - .16) / .12) * sm((q[1] - hzm - .02) / .05), lambda q: .016 if q[0] < hx0 + .10 else (.058 if q[1] > hzm else .022), turn=20)
Q, H, L_ = Part(), Part(), Part()
st.opening(Q, L, tags, "CarPaint", depth=.014)
st.wall(Q, L, GO, [(.0, .012), (.004, .150)], "LampDark")        # the pot the lamp stands in, there when the lamp is gone
st.ladder(Q, st.inset(L, .004), 5, 2, "LampDark", lambda q, e, x, f: .150, go=GO)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
st.bead(H, st.inset(L, .0020), .0075, .0024, "LampDark", sink=.006)
st.wall(H, st.inset(L, .006), GO, [(.0, .002), (.004, .030), (.012, .124)], "LampBlack")
NH = st.inset(L, .0080)
st.ladder(H, st.inset(L, .016), 10, [0, .255, .30, .65, 1], "lamp", lambda q, e, x, f: .034 if f < .26 else .120, go=GO, close=False, uv=lambda a, f: ATLAS.uv("lamp", a, f))
HROWS = [0, .10, .24, .5, .76, .92, 1]
lens = lambda q, e, x, f, up=0.0: -.0012 + .0058 * sm(e / .022) + up
st.ladder(L_, NH, 10, HROWS, "GlassLamp", lens)
k = len(H.f)                                                     # the housing from behind
st.ladder(H, st.inset(L, .006), 5, 2, "PanelCavity", lambda q, e, x, f: .130, go=GO, close=False)
for i in range(k, len(H.f)):
    H.f[i].reverse()
bk = [H.vert(st.lift(q)[0] + GO * .010) for q in st.inset(L, .003)]
b2 = [H.vert(st.lift(q)[0] + GO * .130) for q in st.inset(L, .006)]
for i in range(len(bk)):
    j = (i + 1) % len(bk)
    st.face(H, [bk[j], bk[i], b2[i], b2[j]], "PanelCavity", None, False)
st.ladder(RIGP["TurnFront"], NH, 10, HROWS, "LampShell", glow(lens), keep=lambda x, f: .10 < f < .24 and hx0 + .05 < x < hx1 - .05)
g, g2 = Geo(), Geo()
for x, z, r, deep in ((.662, .722, .062, .062), (.518, .706, .048, .050)):       # the projector outside, the main beam's bowl inside
    p, _n = hit((x, -4, z), (0, 1, 0))
    p = p + GO * deep
    big = x > .6
    g.lathe([(-.040 if big else -.022, r * .80), (.000, r + .0010), (.0060, r + .0045), (.0075, r + .0015), (.002, r - .003), (-.016, r * .70), (-.022, r * .56)],
            ["LampBlack", "LampSilver", "LampSilver", "LampSilver", "LampSilver" if not big else "LampBlack", "LampSilver" if not big else "LampBlack"], p, LOOK, 22)
    c = p - LOOK * .020
    g.dome(c, LOOK, r * .58, r * .34, "LampLens", 20, 3)
    g2.dome(c + LOOK * .003, LOOK, r * .58, r * .34, "LampShell", 20, 3)
H.geo(g)
RIGP["Headlight"].geo(g2)


# ---- tail lamps ------------------------------------------------------------------------------------------------------------
# the lamp's inside, behind its pane: the coloured body lies BED in; a round is a bowl turned into it, the bulb in its chrome ring
# stands up from the bowl's floor. (radius, how far out of the coloured body)
BED = .0165
RELIEF = lambda R: [(0.0, .0062), (.0130, .0054), (.0238, .0030), (.0262, .0058), (.0298, .0056), (.0345, -.0100), (R * .64, -.0125), (R - .0085, -.0065), (R - .0015, .0012), (R + .0015, .0014), (R + .0040, .0002)]
Z_EYE, X_EYE = .903, .706                                        # the rounds' height, the outer one's place


def tail_lamp(home, lid):
    """The tail lamp, one unit round the car's corner: it belongs to the body, the hatch is cut round its inner end. Its outline is a
    drawn curve, not the grid's. The skin's fill up to it goes to 'home' or, over the hatch, to 'lid'. Returns the pane."""
    cells = left(ZONES["taillamp_L"])
    r_m = R_LT + 3                                               # the lamp laid flat: lengths along this row, seen from above, and heights
    plan = [Vector((G[r_m][c].x, G[r_m][c].y, 0)) for c in range(CI["R2"] + 1, CI["B1"] - 2, -1)]
    at = [0.0]
    for a, b in zip(plan, plan[1:]):
        at.append(at[-1] + (b - a).length)

    def along_(p):
        p, best = Vector((p.x, p.y, 0)), None
        for a, b, s0 in zip(plan, plan[1:], at):
            d = b - a
            t = (p - a).dot(d) / d.length_squared
            t = t if a is plan[0] and t < 0 or b is plan[-1] and t > 1 else max(0.0, min(1.0, t))
            e = (p - a - d * t).length
            if best is None or e < best[0]:
                best = e, s0 + t * d.length
        return best[1]
    st = seat(cells, lambda v, fi: (along_(V[v]), V[v].z))
    p, _n = hit((X_EYE, 5, Z_EYE), (0, -1, 0))
    AO = along_(p)
    CS = [np.array((AO + o["x"], Z_EYE)) for o in ROUNDS]
    z0, z1 = st.P[:, 1].min() + .0050, st.P[:, 1].max() - .0075
    front = sorted((q[1], q[0]) for q in st.P if q[0] > AO + .12)                 # the cells' slanted front edge
    fr = lambda z: float(np.interp(z, [a for a, _b in front], [b for _a, b in front])) - .0060
    ai = max(q[0] for q in st.P if q[0] < AO - .15 and z0 < q[1] < z1) + .0050     # the inner end
    zi = Z_EYE + .002
    pts = []
    quarter = lambda cx, cz, rx, rz, t0, t1, n: [(cx + rx * math.cos(math.radians(lerp(t0, t1, i / n))), cz + rz * math.sin(math.radians(lerp(t0, t1, i / n)))) for i in range(n + 1)]
    RT, RB = .165, .120                                          # how long the end's round is over and under its furthest point
    pts += quarter(ai + RB, zi, RB, zi - z0, 180, 270, 8)        # (anticlockwise: from the inner end down, along the foot, up the front, back)
    run = lambda a, b: [(lerp(a[0], b[0], i / n), lerp(a[1], b[1], i / n)) for n in (max(1, int(round(math.dist(a, b) / .035))),) for i in range(1, n)]
    foot, head = (fr(z0), z0), (fr(z1), z1)
    u = (np.array(head) - foot) / math.dist(foot, head)

    def corner(c, a, b, r, n=4):
        """A rounded corner at c between the ways to a and b."""
        a, b, c = (np.array(v, float) for v in (a, b, c))
        a, b = c + (a - c) / np.linalg.norm(a - c) * r, c + (b - c) / np.linalg.norm(b - c) * r
        return [tuple((1 - t) ** 2 * a + 2 * t * (1 - t) * c + t * t * b) for t in (i / n for i in range(n + 1))]
    c0, c1 = corner(foot, pts[-1], head, .016), corner(head, foot, (ai + RT, z1), .022)
    pts += run(pts[-1], c0[0]) + c0 + run(c0[-1], c1[0]) + c1 + run(c1[-1], (ai + RT, z1))
    pts += quarter(ai + RT, zi, RT, z1 - zi, 90, 180, 10)[:-1]
    L = np.array(pts)
    M = np.array((AO - .05, .5 * (z0 + z1)))                      # for each point the place on the cells' border it belongs to, by the angle round the middle
    ang = lambda q: math.atan2((q[1] - M[1]) * 2.0, q[0] - M[0])
    n, nb = len(L), len(st.P)
    bd, la = np.unwrap([ang(q) for q in st.P]), np.unwrap([ang(q) for q in L])
    k0 = int(np.argmin([abs((b - la[0] + math.pi) % (2 * math.pi) - math.pi) for b in bd]))
    off = 2 * math.pi * round((la[0] - bd[k0]) / (2 * math.pi))
    full = lambda i: bd[i % nb] + off + 2 * math.pi * (i // nb)
    tags, j = [], k0
    for a in la:
        while j + 1 < k0 + nb and abs(full(j + 1) - a) <= abs(full(j) - a):
            j += 1
        tags.append(j)
    fill = Part()
    st.opening(fill, L, tags, "CarPaint", depth=.012)
    for f, nn, m, sm_, tx in zip(fill.f, fill.n, fill.mat, fill.smooth, fill.tex):      # the skin's fill: whose it is
        mid_ = sum((fill.v[i] for i in f), Vector()) / len(f)
        to = lid if mid_.x < pt(R_LT if mid_.z < Z_EYE else R_LU, CI["RC"]).x else home
        to.face([to.vert(fill.v[i]) for i in f], m, nn, sm_, tx)
    st.bead(home, L, .0060, .0018, "LampDark", sink=.006)
    NT, NI = st.inset(L, .0050), st.inset(L, .0064)
    st.ladder(home, L, 9, 2, "LampDark", lambda q, e, x, f: -BED - .0150)
    pane = Part()
    st.ladder(pane, NT, 11, [0, .10, .36, .68, .91, 1], "GlassTail", lambda q, e, x, f: -.0016 + .0056 * sm(e / .022), exact=True)
    st.ring(home, [(NT, -.0040), (NI, -BED)], "TailWall", smooth=False)
    print("TAIL LAMP: from %.3f to %.3f out, %.3f to %.3f up of the outer round's middle" % (L[:, 0].min() - AO, L[:, 0].max() - AO, z0 - Z_EYE, z1 - Z_EYE))

    def place(q):
        return ATLAS.uv("cooler", min(1, max(0, (q[0] - AO - LAMP_X[0]) / (LAMP_X[1] - LAMP_X[0]))), min(1, max(0, (q[1] - Z_EYE - LAMP_Y[0]) / (LAMP_Y[1] - LAMP_Y[0]))))
    # the body between the rounds and the edge, half by half: each is seen whole from its round's middle
    cut_ = .5 * (CS[0][0] - ROUNDS[0]["R"] + CS[1][0] + ROUNDS[1]["R"])
    sp = st.span(NI, cut_)

    def half(keep):
        o = [q for q in NI if (q[0] - cut_) * keep > 1e-4]
        k = next(i for i in range(len(o)) if np.hypot(*(o[i] - o[i - 1])) > .06 and abs(o[i][0] - cut_) < .06 and abs(o[i - 1][0] - cut_) < .06)      # where it was cut open
        o = o[k:] + o[:k]
        lo, hi = np.array((cut_, sp[0])), np.array((cut_, sp[1]))
        return np.array(o + ([hi, lo] if keep > 0 else [lo, hi]))
    HALF = [half(1), half(-1)]

    def outside(part, i, r_in, up, mat, uv=False, away=False, k=2, step=.026):
        C, ring_ = CS[i], HALF[i]
        ring_ = [a + (b - a) * q / k_ for a, b in zip(ring_, np.roll(ring_, -1, 0)) for k_ in (max(1, int(math.ceil(float(np.hypot(*(b - a))) / step - 1e-6))),) for q in range(k_)]
        rows_ = []
        for q1 in ring_:
            d = q1 - C
            a = float(np.hypot(*d))
            q0 = C + d / a * min(r_in, a - .0010)
            row = []
            for j in range(k + 1):
                q = q0 + (q1 - q0) * j / k
                p_, n_ = st.lift(q, -BED + up)
                row.append((part.vert(p_), -n_ if away else n_, q))
            rows_.append(row)
        for a, b in zip(rows_, rows_[1:] + rows_[:1]):
            for j in range(k):
                f = [a[j], a[j + 1], b[j + 1], b[j]]
                st.face(part, [v for v, _n, _q in f], mat, [n_ for _v, n_, _q in f], True, [place(q) for _v, _n, q in f] if uv else None)

    def disc(part, i, radii_, up, mat, uv=False, m=28):
        net = []
        for r, h in radii_:
            row = []
            for j in range(m):
                a = 2 * math.pi * j / m
                q = CS[i] + np.array((math.cos(a), math.sin(a))) * r
                row.append((part.vert(st.lift(q, -BED + h + up)[0]), q) if r or not j else row[0])
            net.append(row)
        for a, b in zip(net, net[1:]):
            for j in range(m):
                k = (j + 1) % m
                f = [a[j], b[j], b[k], a[k]] if a[j][0] != a[k][0] else [a[j], b[j], b[k]]
                st.face(part, [v for v, _q in f], mat, None, True, [place(q) for _v, q in f] if uv else None)

    for i, o in enumerate(ROUNDS):
        R, rel = o["R"], RELIEF(o["R"])
        outside(home, i, R + .0005, 0.0, "Trim", True)
        disc(home, i, rel, 0.0, "Trim", True, 30)
        part_of = lambda r0, r1: [(r, float(np.interp(r, [a for a, _h in rel], [h for _a, h in rel]))) for r in sorted({r0, r1} | {a for a, _h in rel if r0 < a < r1})]
        # lit, behind the pane; nothing lies over anything else, since light adds up. Round the bright rounds a dark collar; the body
        # beyond it has normals that look into the car: the lamp shader then burns lower there
        disc(RIGP["Brake"], i, part_of(.0345, R + .0005), .0030, "LampShell", False, 26)
        outside(RIGP["Brake"], i, R + COLLAR, .0030, "LampShell", False, True)
        disc(RIGP["TurnRear" if i == 0 else "Reverse"], i, part_of(0.0, .0330), .0042, "LampShell", False, 18)
    # the housing seen from inside the car's tail once the hatch is gone
    k = Part()
    st.ring(k, [(st.inset(L, -.0005), -.010), (st.inset(L, .004), -BED - .022)], "PanelCavity", smooth=False)
    st.ladder(k, st.inset(L, .004), 5, 1, "PanelCavity", lambda q, e, x, f: -BED - .022, close=False)
    for q in k.f:
        q.reverse()
    k.n = [None] * len(k.f)
    INR.v, base = INR.v + k.v, len(INR.v)
    for f in k.f:
        INR.face([i + base for i in f], "PanelCavity", None, False)
    k2 = [[Vector((-INR.v[i + base].x, INR.v[i + base].y, INR.v[i + base].z)) for i in reversed(f)] for f in k.f]
    for f in k2:
        INR.face([INR.vert(p) for p in f], "PanelCavity", None, False)
    return pane


BP = Part()                                                      # the hatch's own part is built further down; the skin's fill round the lamp goes in here
Q = Part()
PANE = tail_lamp(Q, BP)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))


def follow(part, pos):
    """A panel's corner where a gap meets a lamp's opening is drawn in by the gap, the opening's strip was built to the skin's own corner:
    its points are put where the panel's are, else a hair-thin wedge stays open between the two."""
    key = lambda p: (round(p.x, 5), round(p.y, 5), round(p.z, 5))
    to = {key(V[v]): p for v, (p, _n, d) in pos.items() if d.length > 1e-9}
    n = 0
    for i, p in enumerate(part.v):
        if key(p) in to:
            part.v[i] = to[key(p)].copy()
            n += 1
    print("FOLLOW %d points moved onto the panel's corners" % n)


follow(B, POS)

# ---- wheel arches: the skin's edge turned in, a liner, the inner wall ------------------------------------------------------
XW = .535
for ax, c0, cm, c1, row in S.ARCH:
    r1 = RI[row]
    edge = [G[r][c0] for r in range(0, r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
    for sx in (1, -1):
        e0 = [B.vert((sx * p.x, p.y, p.z)) for p in edge]
        e1 = [B.vert((sx * (p.x - .022), p.y, p.z)) for p in edge]
        e1b = [B.vert((sx * (p.x - .022), p.y, p.z)) for p in edge]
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


# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ---------------------------------------
def nose(x):
    return S.outline(S.s_nose(abs(x)))[1]


def tail(x):
    return S.outline(S.s_tail(abs(x)))[1]


Z_BAY, X_BAY, Y_RAD, Y_FW = .270, .500, -1.860, -.960
g = Geo()
for sx in (1, -1):                                               # the bay's sides, strut towers
    rows = []
    for c in thin(range(NX, CI["HR"] + 1), 8):
        e = G[LAST][c]
        y = max(e.y, Y_RAD)
        xb = min(X_BAY, e.x - .020)
        rows.append([Vector((sx * x, y_, z)) for x, y_, z in ((e.x + .012, e.y, e.z - .016), (e.x - .016, max(e.y, -1.93), e.z - .026), (xb, y, min(.70, e.z - .07)), (xb, y, Z_BAY))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
    zs = S._HOOD(AXF) - .120
    g.cyl((sx * .435, AXF, .66), (sx * .435, AXF, zs), .090, "CarPaint", 10, r1=.080, caps=False)
    g.cyl((sx * .435, AXF, zs - .004), (sx * .435, AXF, zs + .004), .076, "BeamSteel", 10)
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-.50, -.25, 0, .25, .50)] for y, z in ((.04, .875), (0, .74), (0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, p.y + .07, .875)) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam0 = thin(both_row(lambda c, s: Vector((s * G[LAST][c].x, G[LAST][c].y + .024, G[LAST][c].z - .018)), 0, NX), 9)
slam1 = [Vector((p.x, Y_RAD, .690)) for p in slam0]
sheet(g, [slam0, slam1, [Vector((p.x, p.y, .640)) for p in slam1]], "CarPaint", (0, .5, 1))
for s in (1, -1):                                                # radiator frame, legs, crush cans
    lo, hi = sorted((s * .410, s * .500))
    g.box((lo, Y_RAD - .016, .215), (hi, Y_RAD + .012, .590), "CarPaint")
    lo, hi = sorted((s * .400, s * .480))
    g.box((lo, Y_RAD + .010, .375), (hi, -1.560, .485), "CarPaint")
    g.box((lo + .005, nose(.44) + .099, .414), (hi - .005, Y_RAD - .016, .496), "EngineMetal")
g.box((-.500, Y_RAD - .030, .200), (.500, Y_RAD + .020, .248), "Chassis")
fs = g.sweep([Vector((x, nose(x) + .100, .470)) for x in np.linspace(-.600, .600, 9)], [(0.022, 0.046), (0.004, 0.012), (0.004, -0.012), (0.022, -0.046), (-0.018, -0.046), (-0.018, 0.046)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
INF.geo(g)
for s in (1, -1):                                                # radiator from the front, the fans from the engine's side
    a, b = sorted((0.0, s * .410))
    picture(INF, "rad", [(a, Y_RAD, .250), (b, Y_RAD, .250), (b, Y_RAD, .650), (a, Y_RAD, .650)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .262), (a, Y_RAD + .045, .262), (a, Y_RAD + .045, .655), (b, Y_RAD + .045, .655)], s < 0)
g = Geo()                                                        # the engine lies across: block, black cover, belts' end, air box, battery
g.box((-.400, Y_RAD + .030, .655), (.400, Y_RAD + .050, .685), "EngineBlock")
ze = .800
g.box((-.270, -1.640, .300), (.270, -1.260, ze - .130), "EngineBlock")
g.box((-.255, -1.620, ze - .130), (.255, -1.270, ze - .052), "EngineMetal")
g.rbox((-.262, -1.630, ze - .052), (.262, -1.255, ze - .004), "EngineCover", .012, 1)
g.box((-.315, -1.600, .330), (-.270, -1.300, ze - .100), "EnginePlastic")
g.box((.270, -1.640, .420), (.395, -1.440, .680), "Battery")
g.box((.268, -1.180, .520), (.400, -1.020, .760), "EnginePlastic")
g.tube([(.10, -1.64, ze - .080), (.16, -1.74, ze - .085), (.30, Y_RAD + .07, ze - .140)], .026, "Hose", 6)
g.tube([(-.25, -1.24, ze - .090), (-.10, -1.16, ze - .070), (.16, -1.16, ze - .070), (.30, -1.18, ze - .080)], .030, "EnginePlastic", 6)
g.ball((-.330, -1.660, .705), .050, "Reservoir", 8, 4)
INF.geo(g)
picture(INF, "cover", [(-.250, -1.618, ze), (.250, -1.618, ze), (.250, -1.267, ze), (-.250, -1.267, ze)])

# ---- behind the rear bumper and under the hatch
Z_BOOT, XB, Y_B0, Y_B1 = .470, .500, 1.300, 1.930
bg = Geo()
for sx in (1, -1):                                               # the hatch's frame on the body: along the window's side, round the lamp, down to the ledge
    rim = [T[j][NX] for j in range(CI["B1"] - NX, CI["RC"] - NX + 1)] + [G[r][CI["RC"]] + (Vector((0, -.052, 0)) if r > R_SH else Vector()) for r in (R_LU, R_LT + 3, R_LT, R_SH)]
    rows = []
    for p in rim:
        rows.append([Vector((sx * (p.x + .010), p.y - .012, p.z - .004)), Vector((sx * (p.x - .030), p.y - .030, p.z - .010)), Vector((sx * min(p.x - .035, .56), min(p.y - .075, Y_B1 - .01), p.z - .012))])
    sheet(bg, rows, "CarPaint", lambda c, sx=sx: Vector((-sx * .5, 1, .1)), other="BootLiner")
    sheet(bg, [[Vector((sx * x, y, z)) for y in (Y_B0, 1.62, Y_B1)] for x, z in ((.600, .930), (XB, .74), (XB, Z_BOOT))], "BootLiner", (-sx, 0, .3), other="CarPaint")
sill = [G[R_SH][c] for c in (CI["RC"], CI["R2"], CI["R1"], CI["R0"])]
sill = sill + [Vector((-p.x, p.y, p.z)) for p in sill[-2::-1]]
sheet(bg, [[p + Vector((0, .002, -.012)) for p in sill], [Vector((p.x, p.y - .045, p.z - .004)) for p in sill], [Vector((max(-XB, min(XB, p.x)), Y_B1 - .01, Z_BOOT)) for p in sill]], "BootLiner", (0, -1, .6), other="CarPaint")
bg.box((-XB, Y_B0, Z_BOOT - .006), (XB, Y_B1, Z_BOOT), "BootLiner")


def tail_in(x, z):
    return Vector((x, tail(x) - .145, z))


sheet(bg, [[tail_in(x, z) for x in np.linspace(-.640, .640, 9)] for z in (.330, .680)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    e = tail_in(.640, .4)
    sheet(bg, [[Vector((s * .640, y, z)) for y in (e.y, AXR + RA + .02)] for z in (.330, .680)], "CarPaint", (s, 0, 0))
    lo, hi = sorted((s * .420, s * .520))
    bg.box((lo, tail(.5) - .146, .430), (hi, tail(.5) - .085, .540), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .068, .485)) for x in np.linspace(.600, -.600, 9)], [(.022, .052), (.004, .012), (.004, -.012), (.022, -.052), (-.018, -.052), (-.018, .052)], "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
bg.rbox((.180, 1.745, .225), (.600, 1.930, .345), "Exhaust", .045, 1)
INR.geo(bg)

body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, m_ in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m_(PANE).build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels ---------------------------------------------------------------------------------------------------------------
P = skin.panel(ZONES["bonnet"], paint, wall_mat="LampDark")
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

ZF = ZONES["bumper_front"]
sides = [fi for fi in ZF if R_ML <= cell(fi)[0] < R_MT and CI["FI"] <= cell(fi)[1] < CI["F4"]]
P, GR = Part(), Part()
with skin.holes(sides + ZONES["grille"]):
    skin.skin_part(P, [fi for fi in ZF if fi not in set(sides)], paint, back="PanelCavity", flange=.010, wall_mat="LampDark")


def mesh_uv(qs):
    """The honeycomb at twice the tile's size: this car's is coarse (34 mm)."""
    return ATLAS.mesh_uv([(q[0] * .5, q[1] * .5) for q in qs])


# the shield: opening, black frame with its band across, red line, the two meshes, the dark behind
st = seat(ZONES["grille"], whole)
ztop = st.P[:, 1].max()
L, tags = st.rounded(.0015, lambda q: .050 if q[1] < .40 else .004)
st.opening(P, L, tags, "CarPaint", depth=.018)
LI = st.inset(L, .0020)


def out_at(z):
    """The shield's half width in the flat at height z."""
    best = 0.0
    for p, q in zip(LI, np.roll(LI, -1, 0)):
        if (p[1] - z) * (q[1] - z) <= 0 and abs(p[1] - q[1]) > 1e-9:
            best = max(best, p[0] + (q[0] - p[0]) * (z - p[1]) / (q[1] - p[1]))
    return best


ZB0, ZB1 = .448, .588                                            # the band between the two meshes
tz = LI[:, 1].max() - .0005


def top_z(u):
    s = st.span(LI, u)
    return s[1] if s else tz


def mouth(d):
    """The upper mesh's edge from its left upper corner down and across to the right one, drawn in by d: [(u, z)]."""
    half = []
    r, sag = .050, .006
    w = out_at(ZB1 + .03) - .020 - d
    zb = ZB1 + d
    for i in range(7):                                           # across from the middle: hanging a little
        u = (w - r) * i / 6
        half.append((u, zb - sag * (1 - (u / w) ** 2)))
    for i in range(1, 6):                                        # the corner
        a = math.pi / 2 * i / 5
        half.append((w - r + r * math.sin(a) + .006 * i / 5, zb + r * (1 - math.cos(a))))
    u1 = out_at(tz - .03) - .022 - d
    for i in range(1, 4):
        z = lerp(zb + r, top_z(u1) - .0008, i / 3)
        half.append((lerp(w + .006, u1, i / 3), z))
    return half


def band(part, a, b, la, lb, mat):
    """A strip between two runs of flat points at the levels la and lb, on both sides of the car."""
    for s in (1, -1):
        A = [part.vert(st.lift(np.array((s * u, z)), la)[0]) for u, z in a]
        Z_ = [part.vert(st.lift(np.array((s * u, z)), lb)[0]) for u, z in b]
        for i in range(len(a) - 1):
            q = [A[i], A[i + 1], Z_[i + 1], Z_[i]]
            st.face(part, q if s > 0 else q[::-1], mat)


M0, M1 = mouth(0.0), mouth(.0090)
# the frame: from the opening's edge to the mesh's; below the corner it is the whole band
foot_ = [(min(u, out_at(ZB0)), ZB0) for u, z in M0[:7]]
side_z = [lerp(ZB0, tz - .002, i / 8) for i in range(9)]
edge_ = [(out_at(z), z) for z in side_z]
band(GR, foot_, M0[:7], -.0050, -.0050, "Gloss")
rest_a, rest_b = [foot_[6]] + edge_, [M0[6]] + M0[6:15]
rest_b = [M0[6]] + [M0[6 + round(i * 8 / 8)] for i in range(len(edge_))]
band(GR, rest_a, rest_b, -.0050, -.0050, "Gloss")
band(GR, M0, M1, -.0030, -.0030, "RedLine")
band(GR, [(u, z) for u, z in M0], M0, -.0055, -.0030, "RedLine")
band(GR, M1, M1, -.0030, -.0300, "LampDark")
um = M1[-1][0]
upm = np.array([(u, z) for u, z in M1] + [(-u, z) for u, z in reversed(M1[1:])])
st.ladder(GR, upm, 10, 2, "LampMesh", lambda q, e, x, f: -.0170, close=False, face_uv=mesh_uv, exact=True)
zlow = LI[:, 1].min()
low_ = [tuple(q) for q in LI if q[1] < ZB0 - .003]
low_.sort(key=lambda q: (q[0] < 0, q[1] if q[0] >= 0 else -q[1]))
# in order round: foot from left to right, right side up, across, left side down
foot_l = sorted([q for q in low_ if q[1] < zlow + .002], key=lambda q: q[0])
rs = sorted([q for q in low_ if q[0] > 0 and q[1] >= zlow + .002], key=lambda q: q[1])
lowm = np.array(foot_l + rs + [(out_at(ZB0), ZB0), (-out_at(ZB0), ZB0)] + [(-a, b) for a, b in reversed(rs)])
st.ladder(GR, lowm, 10, 2, "LampMesh", lambda q, e, x, f: -.0170, close=False, face_uv=mesh_uv, exact=True)
band(GR, [(0, ZB0), (out_at(ZB0), ZB0)], [(0, ZB0), (out_at(ZB0), ZB0)], -.0300, -.0050, "LampDark")
st.ring(GR, [(LI, -.0045), (LI, -.0600)], "LampDark", smooth=False)
st.ladder(GR, st.inset(LI, -.0020), 8, 3, "GrilleDark", lambda q, e, x, f: -.0580, close=False, exact=True)
k = Part()
for fi in ZONES["grille"]:
    k.face([k.vert(V[v] + BACK * .064) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(GR, k.coarse(.15))
GR.build("body_panel_grille", body)


def side_intake(Q):
    """A honeycomb intake in the bumper's corner with the round blank of its fog lamp; over it the washer's cover, a seam in the paint."""
    st = seat(left(sides), whole)
    L, tags = st.rounded(.0020, lambda q: .030)
    st.opening(Q, L, tags, "CarPaint", depth=.016)
    LI = st.inset(L, .0015)
    st.ring(Q, [(LI, -.012), (st.inset(L, .003), -.065)], "LampDark", smooth=False)
    st.ladder(Q, LI, 8, 2, "LampMesh", lambda q, e, x, f: -.0150, close=False, face_uv=mesh_uv, exact=True)
    p, n = hit((.652, -4, .362), (0, 1, 0))
    n = (n + Vector((0, -1, 0))).normalized()
    p = p + n * .010
    g = Geo()
    g.lathe([(-.050, .062), (-.010, .062), (-.004, .058), (-.008, .050), (-.012, .046), (-.010, .020), (-.010, 0)],
            ["TrimGrey", "TrimGrey", "TrimGrey", "LampDark", "TrimGrey", "TrimGrey"], p, n, 20)
    Q.geo(g)
    st = seat([fi for fi in left(ZF) if cell(fi)[0] >= R_MT and CI["F1"] <= cell(fi)[1] < CI["LE"]], whole)
    s0, s1 = S.s_nose(.440), S.s_nose(.700)
    cov = sk.round_poly([(s0, .500), (s1, .508), (s1, .558), (s0 + .020, .558)], [.008, .010, .016, .012], 3)
    cov = np.array([(p.x, p.y) for p in cov])
    st.ladder(Q, cov, 8, 2, "LampDark", lambda q, e, x, f: .0016, exact=True)
    st.ladder(Q, st.inset(cov, .0034), 8, 2, "CarPaint", lambda q, e, x, f: .0032, exact=True)


twice(P, side_intake)
for s in (1,):
    k = Part()                                                   # the dark behind the side intakes, and their backs
    for fi in sides:
        k.face([k.vert(V[v] - skin.CN[(fi, v)] * .062) for v in F[fi][0]], "LampDark")
    fit.absorb(P, k.coarse(.4))
    k = Part()
    for fi in sides:
        k.face([k.vert(V[v] - skin.CN[(fi, v)] * .066) for v in reversed(F[fi][0])], "PanelCavity")
    fit.absorb(P, k.coarse(.2))
P.build("body_panel_bumper_front", body)

# rear bumper: the number plate's recess, the cut-out for the two pipes on the left
ZR_ = ZONES["bumper_rear"]
plate = {fi for fi in ZR_ if R_MT - 1 <= cell(fi)[0] < R_MT + 2 and cell(fi)[1] >= CI["R2"] + 2}
cut = [fi for fi in left(ZR_) if cell(fi)[0] < R_ML and CI["RC"] - 1 <= cell(fi)[1] < CI["R2"]]
P = Part()
with skin.holes(set(cut) | plate):
    skin.skin_part(P, [fi for fi in ZR_ if fi not in plate and fi not in set(cut)], paint, back="PanelCavity", wall_mat="LampDark")
skin.recess(P, list(plate), 0.022, "CarPaint", "CarPaint", -BACK)
st = seat(cut, whole)
L, tags = st.rounded(1e-4, lambda q: .055 if q[1] > .28 else .0005)
st.opening(P, L, tags, "TrimGrey", depth=.030, only=lambda q: q[1] > .222)
g = Geo()                                                        # the dark behind the cut-out
yb = tail(.5) - .115
g.poly([(.36, yb, .226), (.68, yb, .226), (.68, yb, .352), (.36, yb, .352)], "LampDark", (0, 1, 0))
g.poly([(.36, yb, .352), (.68, yb, .352), (.66, yb + .075, .352), (.36, yb + .095, .352)], "LampDark", (0, 0, -1))
P.geo(g)
yp = tail(0) - .022
g = Geo()
g.box((-.264, yp - .004, .497), (.264, yp + .0040, .617), "LampDark")
P.geo(g)
picture(P, "plate", [(.260, yp + .0046, .501), (-.260, yp + .0046, .501), (-.260, yp + .0046, .613), (.260, yp + .0046, .613)])
P.build("body_panel_bumper_rear", body)

# ---- the hatch: its skin, the inner lamps, the rear window, the wiper; the spoiler is a piece of its own ------------------------
P = Part()
RG = Part()
with skin.holes(ZONES["taillamp_L"] + ZONES["taillamp_R"] + ZONES["glass_rear"]):
    pos_ = skin.skin_part(P, ZONES["boot"], paint, back="PanelCavity", wall_mat="LampDark")
fit.absorb(P, BP)
fit.absorb(P, fit.mirror(Part, BP))
follow(P, pos_)
foot, head = G[LAST][CI["R0"]], T[C_GL - NX][0]
skin.window(ZONES["glass_rear"], P, RG, skin.on_plane((1, 0, 0), head - foot), .0045, lambda q: .030, "CarPaint", .0070, .0022, band=.040, n=10, rows=5)
g = Geo()                                                        # the wiper: a boss at the window's foot, the arm lying along it
pw, nw = hit((0, 4, 1.103), (0, -1, 0))
g.cyl(pw - nw * .006, pw + nw * .020, .017, "Trim", 10)
pts = []
for x in (0, -.12, -.25, -.37):
    q, n = hit((x, 4, 1.106 + .012 * abs(x) / .37), (0, -1, 0))
    pts.append(q + n * .018)
for a, b in zip(pts, pts[1:]):
    g.bar(a, b, .016, .008, "Trim", nw)
P.geo(g)
P.build("body_panel_boot", body)
RG.build("body_panel_boot_glass", body, lambda p: (p.x, p.z * 1.4))
g = Geo()
t0, t1 = T[CI["B1"] - NX], T[C_GL - NX]
secs = []
for i in range(NX + 1):
    a, b = t0[i], t1[i]
    k = i / NX
    ln = .215 - .050 * k ** 3
    e = k ** 6
    top_ = [a + Vector((0, .006, .0015)), a + Vector((0, ln * .34, .0010 - .016 * .34)), a + Vector((0, ln * .72, -.016)), a + Vector((0, ln - .006, -.0245)), a + Vector((0, ln, -.0300))]
    low = [a + Vector((0, ln - .004, -.0440 - .010 * e)), a + Vector((0, ln * .70, -.0470 - .012 * e)), b + (b - a).normalized() * -.004 + Vector((0, .006, .003))]
    secs.append([top_, low])
for s in (1, -1):
    m_ = lambda p: Vector((s * p.x, p.y, p.z))
    g.grid([[m_(p) for p in t] for t, _l in secs], "CarPaint", (0, .2, 1))
    g.grid([[m_(p) for p in [t[-1]] + l] for t, l in secs], "CarPaint", (0, .3, -1))
    t, l = secs[-1]
    g.poly([m_(p) for p in t + l], "CarPaint", (s, 0, 0))
g.shade(40)
Part().geo(g).build("body_panel_boot_spoiler", body)

# ---- doors with their glass -----------------------------------------------------------------------------------------------
DOORS = {"door": ("doorglass_", (-.720, .205), .095, .828, lambda q, hi: (.012 if q[0] < -.3 else .010)), "rdoor": ("rdoorglass_", (.240, .880), 1.015, .872, lambda q, hi: (.085 if q[0] > .95 and q[1] > hi - .12 else .035 if q[0] > .95 else .010))}
rub_z = lambda y: .497 + (y + .735) * .0552                     # the rub strip's foot: it climbs toward the back


def side_x(y, z):
    p, _n = hit((3, y, z), (-1, 0, 0))
    return p.x


for nm, (gz, (ya, yb), yh, zh, rad) in DOORS.items():
    DQ, DG = Part(), Part()
    cells = ZONES[gz + "L"]
    hi = max(V[v].dot(LEAN) for fi in cells for v in F[fi][0])
    skin.window(cells, DQ, DG, skin.on_plane((0, 1, 0), LEAN), .003, lambda q: rad(q, hi), "Trim", .013, .0034, turn=16.0, n=9, rows=3)
    if nm == "rdoor":                                            # the post between the window that winds and the fixed one
        gp = Geo()
        a, na = hit((3, .955, 1.020), (-1, 0, 0))
        b, nb = hit((3, .965, 1.366), (-1, 0, 0))
        gp.bar(a + na * .001, b + nb * .001, .020, .010, "Trim", (na + nb).normalized())
        DQ.geo(gp)
    for s, sx in (("L", 1), ("R", -1)):
        P = Part()
        with skin.holes(ZONES[gz + s]):
            skin.skin_part(P, ZONES[nm + "_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
        fit.absorb(P, DQ if sx > 0 else fit.mirror(Part, DQ))
        g = Geo()
        x0 = side_x(yh, zh)
        g.rbox((sx * (x0 - .020), yh - .078, zh - .019), (sx * (x0 + .0060), yh + .078, zh - .006), "LampDark", .004, 1)        # the hollow under the bar
        g.rbox((sx * (x0 - .010), yh - .092, zh - .012), (sx * (x0 + .022), yh + .092, zh + .020), "CarPaint", .010, 1)
        ys = np.linspace(ya, yb, 7)
        rows = []
        for dz, o in ((0, -.003), (.005, .0085), (.033, .0085), (.039, -.003)):
            rows.append([Vector((sx * (side_x(y, rub_z(y) + dz) + o), y, rub_z(y) + dz)) for y in ys])
        g.grid(rows, "CarPaint", (sx, 0, .1))
        for e, d in ((0, -1), (-1, 1)):
            g.poly([r[e] for r in rows], "CarPaint", (0, d, 0))
        x1 = side_x((ya + yb) / 2, .45)
        lo, hi_ = sorted((sx * (x1 - .105), sx * (x1 - .150)))
        g.box((lo, ya + .16, .450), (hi_, yb - .12, .520), "Dash")                                                             # its card inside
        g.shade(35)
        P.geo(g)
        P.build("body_panel_%s_%s" % (nm, s), body)
        (DG if sx > 0 else fit.mirror(Part, DG)).build("body_panel_%s_%s_glass" % (nm, s), body, lambda p: (p.y, p.z))

for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))

# ---- mirrors: a wide shell on the door's black corner, the repeater's strip along its front ------------------------------------
g = Geo()
x0, x1, y0, y1, z0, z1 = .838, 1.005, -.700, -.585, .922, 1.052
m_ = Geo()
m_.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", .040, 2)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in m_.bm.verts:
    t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
    o = (v.co.x - x0) / (x1 - x0)
    v.co.x, v.co.z = cx + (v.co.x - cx) * lerp(.84, 1.0, t ** .5), cz + (v.co.z - cz) * lerp(.66, 1.0, t ** .5) * lerp(1.0, .80, o)
    v.co.y += .16 * (v.co.x - x0)
m_.shade(50)
g.stamp(m_)
mb = BVHTree.FromBMesh(m_.bm)


def on_mirror(x, z, up):
    p, n, _i, _d = mb.ray_cast(Vector((x, -3, z)), Vector((0, 1, 0)), 6)
    n = n if n.y < 0 else -n
    return p + n * up


def strip_(up):
    rows = [[on_mirror(x, z, up) for x in np.linspace(.872, .978, 7)] for z in (.9590, .9655, .9720)]
    return rows


g.grid(strip_(.0012), "LensAmber", (0, -1, 0))
gs = Geo()
gs.grid(strip_(.0042), "LampShell", (0, -1, 0))
RIGP["TurnSide"].geo(gs)
m_.bm.free()
out = [(p.x, p.y) for p in sk.round_poly([(x0 + .013, z0 + .012), (x1 - .013, z0 + .022), (x1 - .013, z1 - .022), (x0 + .013, z1 - .012)], [.030] * 4, 3)]
g.poly([(a, y1 + .0015 + .16 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
g.bar((.745, -.690, .925), (x0 + .035, -.640, .945), .080, .036, "Trim", (0, 0, 1), .012)
cp.side_pair(g, "body_panel_mirror", body)

rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# ---- small parts on the body ------------------------------------------------------------------------------------------------
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.54, -.895), (.18, -.985), blade=.54)
cp.wiper(d, SG, (-.04, -1.018), (-.36, -.965), blade=.42)
n_ = 28                                                          # the fuel flap's round seam, on the right
for r0, r1 in ((.074, .080),):
    vs = []
    for r in (r0, r1):
        row = []
        for i in range(n_):
            a = 2 * math.pi * i / n_
            p, n = hit((-3, 1.500 + r * math.cos(a), .915 + r * math.sin(a)), (1, 0, 0))
            row.append(p + n * .0016)
        vs.append(row + [row[0]])
    d.grid(vs, "LampDark", (-1, 0, 0))
Part().geo(d).build("body_details", body)
PIPES = [(.468, .268), (.552, .268)]                             # two round tips side by side on the left, by themselves: the garage changes them
d = Geo()
PY = tail(.51) - .012
for x, z in PIPES:
    cp.exhaust_tip(d, (x, PY, z), r=.037, length=.17, N=14)
Part().geo(d).build("body_exhaust", body)
for i_, (x, z) in enumerate(PIPES):
    cp.exhaust_mouth(i_ + 1, (x, PY, z), .037, body)

# ---- cabin ----------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL, YF, YS, YR = .235, -.900, .905, 1.300                       # floor, front wall, where the wheel boxes begin, the rear seat's back
XI, XWB = .715, .535
it.poly([(-XI, YF, ZFL), (XI, YF, ZFL), (XI, YS, ZFL), (XWB, YS, ZFL), (XWB, YR, ZFL), (-XWB, YR, ZFL), (-XWB, YS, ZFL), (-XI, YS, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * XI, y, ZFL) for y in (YF, -.80)], [(s * .700, y, .86) for y in (YF, -.80)]], "Interior", (-s, 0, 0))
    it.grid([[(s * XI, y, ZFL) for y in (-.80, 0, .62)], [(s * .770, y, .345) for y in (-.80, 0, .62)]], "Interior", (-s, 0, 0))
    low_ = [(XI, .62), (XI, YS), (XWB, YS), (XWB, YR)]
    it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .80) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
    it.poly([(s * XWB, YS, .80), (s * XI, YS, .80), (s * XI, YR, .80), (s * XWB, YR, .80)], "Interior", (0, 0, 1))
    it.grid([[(s * .712, y, .80) for y in (.88, 1.10, YR, 1.62, 1.76)], [(s * x, y, z) for x, y, z in ((.705, .88, .985), (.705, 1.10, 1.005), (.705, YR, 1.020), (.700, 1.62, 1.040), (.680, 1.76, 1.045))]], "Interior", (-s, 0, 0))
    it.rbox((s * .730, -.76, .318), (s * .800, .62, .338), "Trim", .006, 1)                                          # sill plate
it.poly([(-.715, YR, ZFL), (.715, YR, ZFL), (.715, YR, .955), (-.715, YR, .955)], "Interior", (0, -1, 0))
it.poly([(-.700, YR, .955), (.700, YR, .955), (.690, 1.66, .960), (.600, 1.850, .960), (-.600, 1.850, .960), (-.690, 1.66, .960)], "Interior", (0, 0, 1))      # the shelf under the rear window
DX, DZ = .360, .905
cp.dashboard(it, -.885, -.500, DZ, .68, .50, cluster_x=DX)
cp.steering_wheel(it, (DX, -.375, .830), tilt=22.0, r=.180, spokes=3, column=.20)
for s in (1, -1):
    cp.seat(it, s * DX, -.170, .500, w=.50, cushion=.48, back_h=.61, recline=18.0, bolster=.055)
cp.seat(it, 0.0, .700, .520, w=1.08, cushion=.44, back_h=.52, recline=18.0, bench=True)
it.rbox((-.085, -.56, ZFL), (.085, .34, .450), "Dash", .03)
cp.gear_lever(it, 0.0, -.270, .450, h=.12)
cp.rearview_mirror(it, (0.0, -.330, 1.300))
it.to_object("body_interior", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
zu = .200
half = [G[0][c] for c in range(NC) if G[0][c] is not None]
for ax0, ax1 in ((-1.98, AXF - RA), (AXF + RA, AXR - RA), (AXR + RA, 1.99)):
    pts = [p for p in half if ax0 - .03 <= p.y <= ax1 + .012 and abs(p.x) > .40]
    pts.sort(key=lambda p: p.y)
    if len(pts) > 1:
        u_.grid([[(-p.x + .004, p.y, p.z + .010) for p in pts], [(p.x - .004, p.y, p.z + .010) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    u_.poly([(-XW, ax - RA, zu), (XW, ax - RA, zu), (XW, ax + RA, zu), (-XW, ax + RA, zu)], "Underbody", (0, 0, -1))
u_.rbox((-.25, -1.62, .130), (.25, -1.28, .200), "Chassis", .03)
for s in (1, -1):
    u_.cyl((s * .12, AXF, .250), (s * .66, AXF, WR), .022, "Chassis", 8)
    u_.cyl((s * .40, AXF + .16, .190), (s * .64, AXF, WR - .10), .024, "Chassis", 8)
    u_.cyl((s * .40, AXR - .20, .195), (s * .64, AXR, WR - .10), .024, "Chassis", 8)
u_.cyl((-.62, AXR + .03, .235), (.62, AXR + .03, .235), .026, "Chassis", 8)
u_.tube([(.0, -1.28, .170), (.0, -.60, .155), (.0, .80, .155), (.25, 1.35, .215), (.40, 1.75, .262)], .028, "Exhaust", 6)
for x, z in PIPES:
    u_.tube([(x, 1.92, z), (x, PY - .15, z)], .028, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: the dished face with five drop-shaped openings ------------------------------------------------------------------
WW, RIM = .225, .2159
af = cw.flange_a(WW)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.005), valve=False,
             disc=dict(r=.156, a=af - .088, th=.022), caliper=dict(mat="Caliper"),
             face=[dict(kind="disc", prof=[(af - .046, 0.0), (af - .046, .034), (af - .040, .066), (af - .022, .130), (af - .010, .190), (af - .008, RIM - .007)], th=.016, mat="Rim", wall="RimShade", back_mat="RimShade", N=40, angle=34,
                        holes=dict(shape="trap", n=5, r0=.092, r1=.196, w0=.030, w1=.056, fillet=.029, phase=90.0)),
                   dict(kind="cap", r=.030, a=af - .046, h=.007, mat="RimShade", shape="flat"),
                   dict(kind="lugs", n=5, r=.056, a=af - .046, mat="RimDark", size=.008, h=.009, phase=90.0 + 36)])
cw.add_wheels(root, wheel, wheel, .7695, .7640, AXF, AXR)

DIAL = (DX, DZ + .022)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.44, panels=cp.PANELS4)
cg.save(OUT)
