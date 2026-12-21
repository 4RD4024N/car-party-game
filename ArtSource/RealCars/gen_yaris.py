"""
The small five-door hatchback of 2008 (yaris), built from nothing:

  blender -b --python gen_yaris.py -- <out .blend>

yaris_shell.py holds the outer skin: one grid of quads whose lines are the car's own part lines. Here the grid is divided into
parts along those lines (cargrid.py). What is this car's own: the head lamps lying back between bumper and bonnet; the honeycomb with its
foot drawn down to a point, over a wide mouth with painted bars; the tail lamps, whole on the body, the hatch cut beside them; the black
corner in front of the door; no badges, no lettering, no plates.
Game-ready: one texture (caratlas.py, yaris.png beside the .blend).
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
import yaris_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from yaris_shell import CI, RI, NX, NR, NC, SK, AXF, AXR, WR, ZC, RA, IGF

Geo = cp.Geo
NAME = "yaris"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

# the tail lamp's picture: s from the car's side (0) to the hatch (1), t from its foot (0) to its head (1)
T_CLEAR, T_TURN = (.075, .285), (.300, .485)                     # the clear block: reversing lamp, over it the indicator
S_CLEAR = .285                                                   # the block begins here; before it the fluted red strip on the car's side
EYE = (.44, .735)                                                # the brake lamp's bowl


class Mine(Atlas):
    """This car's own pictures, in places its intercooler and its three-lens lamp do not need."""

    def _cooler(self, s, t):
        """The tail lamp behind its pane: a deep faceted bowl over a clear block in two halves, a strip of flutes on the car's side."""
        soft = lambda v: np.clip(v, 0, 1) ** 2 * (3 - 2 * np.clip(v, 0, 1))
        c = np.full(s.shape + (3,), 1.0) * (.60, .010, .012)
        x, y = (s - EYE[0]) * 1.10, t - EYE[1]
        r, an = np.hypot(x, y), np.arctan2(y, x)
        facet = .78 + .22 * self._band((an / (2 * np.pi) * 26) % 1, .10, .90, .10) * self._band((r / .062) % 1, .10, .90, .10)
        bowl = np.array((.16, .004, .006)) + np.array((.62, .020, .022)) * (soft((r - .05) / .30) * facet)[..., None]
        c = self._mix(c, bowl, (1 - self._step(r, .330, .010)) * self._step(t, .520, .010))
        ring = .34 + .40 * soft(.5 + .5 * np.sin(an))
        c = self._mix(c, ring[..., None] * np.array((1.0, .55, .55)), self._band(r, .050, .072, .006))
        c = self._mix(c, (.95, .30, .26), 1 - self._step(r, .046, .010))
        for (t0, t1), tone, k in ((T_CLEAR, (.66, .60, .60), 60), (T_TURN, (.70, .50, .42), 60)):
            grid = .80 + .20 * self._band((s * k) % 1, .12, .88, .14) * self._band((t * k * .72) % 1, .12, .88, .14)
            deep = .62 + .38 * soft((t - t0) / (t1 - t0) * 1.4)
            c = self._mix(c, np.array(tone) * (grid * deep)[..., None], self._band(t, t0, t1, .006) * self._step(s, S_CLEAR, .006))
        slat = self._band(s, .040, S_CLEAR - .040, .010) * self._band(t, .050, .500, .010)
        c = self._mix(c, (.20, .004, .006), self._band((t * 15) % 1, .15, .55, .12) * slat)
        c = self._mix(c, (.86, .040, .036), self._band((t * 15) % 1, .60, .78, .08) * slat)
        c = self._mix(c, (.22, .004, .006), np.maximum(self._band(t, T_TURN[1], T_TURN[1] + .030, .006), self._band(t, T_CLEAR[1], T_TURN[0], .004) * self._step(s, S_CLEAR, .006)))
        return self._mix(c, (.22, .004, .006), self._band(s, S_CLEAR - .030, S_CLEAR, .006) * (1 - self._step(t, T_TURN[1], .01)))

    def _lamp(self, s, t):
        """The head lamp's floor: a light plated bezel in broad steps, darker toward its foot."""
        c = np.full(s.shape + (3,), 1.0) * (.17, .175, .185)
        c = c * (.62 + .50 * np.clip(t, 0, 1))[..., None]
        c = self._mix(c, (.30, .31, .33), self._band((t * 5) % 1, .62, .84, .10) * .8)
        c = self._mix(c, (.07, .07, .075), self._band((t * 5) % 1, .90, .99, .04))
        return self._mix(c, (.10, .10, .11), 1 - self._step(t, .035, .02))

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
cg.materials(ATLAS, TrimGrey=((0.026, 0.027, 0.029), 0.0, 0.70), Gloss=((0.0065, 0.0065, 0.0075), 0.0, 0.2),
             BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), Seat=((0.050, 0.050, 0.054), 0.0, 0.70), Silver=((.46, .47, .49), 0.0, .3), TailWall=((.20, .005, .005), 0.0, .4))
hl.materials()
cp.mat("GlassTail", (.46, .006, .008), 0.0, .05, .14)               # the tail lamps' pane: a breath of red, seen through; a pane of its own, so it cracks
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
R_LI, R_ML, R_MT, R_BB, R_BT, R_SH, R_LT = (RI[k] for k in ("li", "ml", "mt", "bb", "bt", "sh", "lt"))
R_GR = R_BT + 7                                                  # the honeycomb's cells end here
R_LU = NR - 2                                                    # the tail lamps' upper edge
C_GL = CI["B1"] + 1                                              # the rear window's upper edge (a ring column over T)
skin.sharpen([G[R_BT][c] for c in range(CI["RC"], NC)])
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
        if c < CI["F1"] and R_BB <= r < R_GR:
            return "grille"
        if NX <= c < CI["LE"] and R_BT <= r < R_LU:
            return "headlamp" + s
        if c < NX or (c < CI["A0"] and r < R_BT):
            return "bumper_front"
        if c >= CI["RC"] and r >= R_BT:
            return "boot"
        if CI["B1"] <= c < CI["RC"] and R_SH <= r < R_LU:
            return "taillamp" + s
        if c >= CI["B1"] and r < R_SH:
            return "bumper_rear"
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
    if 1 <= r < SK - 3:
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
    """Paint; the belt's seal, the black between the side windows and round the mirror's foot, the cowl, the seal over the head lamp."""
    _v, t, r, c, _s = F[fi]
    if t == "ring" and NX <= c < CI["LE"] and r == R_LU:
        return "LampDark"
    if t == "top" and r + NX in (CI["HR"],):
        return "Trim"
    if t == "side":
        if r == 0 and CI["DF"] <= c < CI["DE"]:
            return "Trim"
        if r < SK - 2 and CI["WB"] < c < CI["GS"]:
            return "Trim"
        if 1 <= r < SK - 2 and CI["BF"] <= c < CI["BG"]:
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

# behind the gaps between two panels, where no flange of the body's reaches: under the hatch, beside the tail lamp, before the bonnet
runs = [([(G[r][CI["RC"]], G[r][CI["RC"] + 1] - G[r][CI["RC"] - 1]) for r in range(R_BT, LAST + 1)], .0085, .016, Vector((0, 1, 0))),
        ([(G[R_BT][c], G[R_BT + 1][c] - G[R_BT - 1][c]) for c in range(CI["RC"], NC)], .022, .019, Vector((0, 1, 0))),
        ([(G[LAST][c], T[1][c] - G[LAST - 1][c]) for c in range(0, NX + 1)], .022, .019, Vector((0, -.6, .8))),
        ([(G[R_SH][c], G[R_SH + 1][c] - G[R_SH - 1][c]) for c in range(CI["B1"], CI["RC"] + 1)], .012, .013, Vector((.6, 1, 0)))]
for run, w_, d_, out_w in runs:
    for sx in (1, -1):
        rows_ = []
        for i, (p, way) in enumerate(run):
            a, b = run[max(0, i - 1)][0], run[min(len(run) - 1, i + 1)][0]
            way = way.normalized()
            n = way.cross(b - a).normalized()
            n = n if n.dot(out_w) > 0 else -n
            rows_.append([B.vert((sx * v.x, v.y, v.z)) for v in (p - way * w_ - n * d_, p + way * w_ - n * d_)])
        for a, b in zip(rows_, rows_[1:]):
            q = [a[0], a[1], b[1], b[0]]
            m = (B.v[q[1]] - B.v[q[0]]).cross(B.v[q[2]] - B.v[q[0]])
            B.face(q if m.dot(out_w) > 0 else q[::-1], "LampDark", None, False)

# ---- windscreen ----------------------------------------------------------------------------------------------------------
glass = {}
foot, head = T[CI["WB"] - NX][0], T[CI["WT"] - NX][0]
P = Part()
row_ = [(p.x, p.dot((head - foot).normalized())) for p in T[CI["WB"] - NX]]
foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
skin.window(ZONES["glass_front"], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .055, lambda q: "Trim" if q[1] < foot_b(q[0]) + .03 else "CarPaint", .015, .0042, band=.026, n=8, rows=4)
glass["body_glass_front"] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = Vector((-.52, 0, .854)).normalized()                       # the side windows' tumblehome
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse")}


# ---- head lamps: the wing's opening; the unit itself is a panel of its own ---------------------------------------------------
HN = Vector((.50, -.56, .66)).normalized()                       # the lamp's face looks this way
HU = Vector((.46, .888, 0))
HU = (HU - HN * HU.dot(HN)).normalized()                         # along it, from its front end to its rear
HW_ = HN.cross(HU)
GO = Vector((-.34, .78, -.52)).normalized()                      # into it
LOOK = Vector((.10, -.93, .30)).normalized()                     # where its lights look
zl = left(ZONES["headlamp_L"])
st = seat(zl, skin.on_plane(HU, HW_))
hx0, hx1 = st.P[:, 0].min(), st.P[:, 0].max()
hlen = hx1 - hx0
L, tags = st.rounded(.0024, lambda q: .018 if q[0] < hx0 + .4 * hlen else .012, turn=26)
Q, H, L_ = Part(), Part(), Part()
st.opening(Q, L, tags, "CarPaint", depth=.014)
st.wall(Q, L, GO, [(.0, .012), (.004, .130)], "LampDark")        # the pot the lamp stands in, there when the lamp is gone
st.ladder(Q, st.inset(L, .004), 5, 2, "LampDark", lambda q, e, x, f: .130, go=GO)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
st.bead(H, st.inset(L, .0016), .0060, .0020, "LampDark", sink=.006)
st.wall(H, st.inset(L, .0050), GO, [(.0, .002), (.004, .026), (.012, .104)], "LampBezel")
NH = st.inset(L, .0066)
st.ladder(H, st.inset(L, .0058), 12, [0, .25, .5, .75, 1], "lamp", lambda q, e, x, f: .104 - .016 * f, go=GO, close=False, uv=lambda a, f: ATLAS.uv("lamp", a, f))
HROWS = [0, .10, .30, .55, .80, .92, 1]
lens = lambda q, e, x, f, up=0.0: -.0012 + .0048 * sm(e / .022) + up
st.ladder(L_, NH, 11, HROWS, "GlassLamp", lens, exact=True)
k = len(H.f)                                                     # the housing from behind
st.ladder(H, st.inset(L, .006), 5, 2, "PanelCavity", lambda q, e, x, f: .118, go=GO, close=False)
for i in range(k, len(H.f)):
    H.f[i].reverse()
bk = [H.vert(st.lift(q)[0] + GO * .010) for q in st.inset(L, .003)]
b2 = [H.vert(st.lift(q)[0] + GO * .118) for q in st.inset(L, .006)]
for i in range(len(bk)):
    j = (i + 1) % len(bk)
    st.face(H, [bk[j], bk[i], b2[i], b2[j]], "PanelCavity", None, False)
g, g2, g3 = Geo(), Geo(), Geo()
for x, z, r, deep, to in ((.606, .752, .066, .050, g2), (.706, .846, .036, .030, g3)):       # the two-beam bowl low in front, the indicator's high behind
    p, _n = hit((x, -4, z), (0, 1, 0))
    p = p + GO * deep
    g.lathe([(.000, r + .0008), (.0055, r + .0038), (.0070, r + .0012), (.002, r - .003), (-.012, r * .86), (-.026, r * .60), (-.034, r * .30), (-.030, r * .26)],
            ["LampSilver", "LampSilver", "LampSilver", "LampSilver", "LampSilver", "LampSilver", "LampBezel"], p, LOOK, 22)
    c = p - LOOK * .032
    g.dome(c, LOOK, r * .27, r * .34, "LampLens" if to is g2 else "LensAmber", 12, 3)
    to.dome(p + LOOK * .0085, LOOK, r + .0030, r * .10, "LampShell", 20, 3)
H.geo(g)
RIGP["Headlight"].geo(g2)
RIGP["TurnFront"].geo(g3)


def drawn(st, part, L, mat, depth):
    """An opening of any drawn outline L in the seat's cells: each of its points is tied to the border by the angle round the middle."""
    M = L.mean(0)
    size = np.ptp(st.P, axis=0)
    ang = lambda q: math.atan2((q[1] - M[1]) / size[1], (q[0] - M[0]) / size[0])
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
    st.opening(part, L, tags, mat, depth=depth)


def dense(pts, step):
    """A closed outline with points at least every 'step'."""
    out = []
    for a, b in zip(pts, pts[1:] + pts[:1]):
        k = max(1, int(math.ceil(math.dist(a, b) / step)))
        out += [(lerp(a[0], b[0], i / k), lerp(a[1], b[1], i / k)) for i in range(k)]
    return np.array(out)


# ---- tail lamps: one unit, whole on the body; its pane, behind it a coloured body --------------------------------------------------
BED = .0062


def tail_lamp(home):
    st = seat(left(ZONES["taillamp_L"]), lambda v, fi: skin.along(v, fi))
    z0, z1 = st.P[:, 1].min(), st.P[:, 1].max()
    zb, zt = z0 + .0075, 1.0475
    front, inner = (lambda z: S.col_s(CI["B1"], z) + .0055), (lambda z: S.col_s(CI["RC"], z) - .0060)
    bow = lambda a, b, c, n: [tuple((1 - t) ** 2 * np.array(a) + 2 * t * (1 - t) * np.array(b) + t * t * np.array(c)) for t in (i / n for i in range(n + 1))]
    tip = S.s_y(1.512)
    foot = lambda s: zb + (.7875 - .7680) * (inner(zb) - s) / (inner(zb) - front(.80))        # it climbs toward the car's side
    a, b = front(.80), inner(zb)
    pts = bow((a + .016, foot(a + .016)), (a, foot(a)), (front(foot(a) + .014), foot(a) + .014), 3)
    pts = pts[::-1]                                              # down the front edge, along the foot, up beside the hatch, back over the head
    run_ = [(lerp(pts[-1][0], b - .014, i / 7), foot(lerp(pts[-1][0], b - .014, i / 7))) for i in range(1, 8)]
    up_ = bow(run_[-1], (b, foot(b)), (inner(zb + .016), zb + .016), 3)[1:] + [(inner(z), z) for z in (.815, .850, .885)]
    head_ = bow(up_[-1], (inner(1.010) - .004, 1.020), (lerp(tip, inner(1.0), .50), 1.040), 6)[1:] + bow((lerp(tip, inner(1.0), .50), 1.040), (lerp(tip, inner(1.0), .25), 1.050), (tip + .010, zt), 3)[1:]
    nose_ = bow(head_[-1], (tip - .004, zt - .002), (front(1.0) + .004, 1.0), 4)[1:] + [(front(z), z) for z in (.960, .915, .870, .830)]
    L = np.array(pts + run_ + up_ + head_ + nose_)
    drawn(st, home, L, lambda q: "LampDark" if q[1] < z0 + .03 else "CarPaint", .012)
    st.bead(home, L, .0052, .0016, "LampDark", sink=.006)
    NT, NI = st.inset(L, .0044), st.inset(L, .0058)
    st.ladder(home, L, 6, 2, "LampDark", lambda q, e, x, f: -BED - .0190)
    pane = Part()
    st.ladder(pane, NT, 10, [0, .12, .38, .64, .88, 1], "GlassTail", lambda q, e, x, f: -.0014 + .0048 * sm(e / .022), exact=True)
    st.ring(home, [(NT, -.0040), (NI, -BED)], "TailWall", smooth=False)
    a0, a1 = NI[:, 0].min(), NI[:, 0].max()
    b0, b1 = NI[:, 1].min(), NI[:, 1].max()

    def st_(q):
        s = st.span(NI, min(a1 - 1e-4, max(a0 + 1e-4, q[0])))
        lo, hi = st.span_at(NI, q[1]) if hasattr(st, "span_at") else (a0, a1)
        return (q[0] - a0) / (a1 - a0), (q[1] - b0) / (b1 - b0)
    XA = [0, .10, .20, .285, .36, .43, .50, .57, .64, .72, .82, .92, 1]
    RO = [0, .075, .285, .300, .485, .52, .58, .66, .735, .81, .90, 1]
    stops = [lerp(a0, a1, x) for x in XA[1:-1]]

    def dish(q, e, x, f):
        """The bowl round the brake lamp's bulb, sunk into the coloured body."""
        s, t = st_(q)
        r = math.hypot((s - EYE[0]) * 1.10, t - EYE[1])
        return -BED - (.0170 * (1 - (r / .33) ** 2) * sm(e / .022) if r < .33 and t > .515 else 0.0) + (.0050 * (1 - (r / .06) ** 2) if r < .06 else 0.0)
    place = lambda qs: [ATLAS.uv("cooler", *(min(1, max(0, v)) for v in st_(q))) for q in qs]
    st.ladder(home, NI, 12, RO, "Trim", dish, exact=True, stops=stops, close=False, face_uv=place)
    lit = lambda q, e, x, f: dish(q, e, x, f) + .0026

    def part_of(s0, t0, t1):
        """The bed's outline between two heights, from s0 on to its inner edge: what the picture shows there."""
        poly = [tuple(q) for q in NI]
        for ax_, at, sign in ((0, lerp(a0, a1, s0), 1), (1, lerp(b0, b1, t0), 1), (1, lerp(b0, b1, t1), -1)):
            out_ = []
            for p, q in zip(poly, poly[1:] + poly[:1]):
                dp, dq = sign * (p[ax_] - at), sign * (q[ax_] - at)
                if dp >= 0:
                    out_.append(p)
                if dp * dq < 0:
                    k_ = dp / (dp - dq)
                    out_.append((lerp(p[0], q[0], k_), lerp(p[1], q[1], k_)))
            poly = out_
        return np.array([p for i, p in enumerate(poly) if math.dist(p, poly[i - 1]) > 4e-4])
    for nm_, s0, (t0, t1), rows_ in (("Brake", 0.0, (.520, 1.0), 5), ("Reverse", S_CLEAR + .008, T_CLEAR, 1), ("TurnRear", S_CLEAR + .008, T_TURN, 1)):
        st.ladder(RIGP[nm_], part_of(s0, t0, t1), 10, rows_, "LampShell", lit, exact=True, close=False)
    k = Part()                                                   # the housing seen from inside the car's tail once the hatch is gone
    st.ladder(k, st.inset(L, .002), 6, 1, "PanelCavity", lambda q, e, x, f: -BED - .024, close=False)
    for q in k.f:
        q.reverse()
    k.n = [None] * len(k.f)
    fit.absorb(INR, k)
    fit.absorb(INR, fit.mirror(Part, k))
    print("TAIL LAMP %.3f long, %.3f high" % (a1 - a0, b1 - b0))
    return pane


Q = Part()
PANE = tail_lamp(Q)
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
XW = .520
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


Z_BAY, X_BAY, Y_RAD, Y_FW = .270, .490, -1.630, -.960
g = Geo()
for sx in (1, -1):                                               # the bay's sides, strut towers
    rows = []
    for c in thin(range(NX, CI["HR"] + 1), 8):
        e = G[LAST][c]
        y = max(e.y, Y_RAD)
        xb = min(X_BAY, e.x - .020)
        rows.append([Vector((sx * x, y_, z)) for x, y_, z in ((e.x + .012, e.y, e.z - .016), (e.x - .016, max(e.y, -1.62), e.z - .026), (xb, y, min(.70, e.z - .07)), (xb, y, Z_BAY))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
    zs = .845
    g.cyl((sx * .435, AXF, .66), (sx * .435, AXF, zs), .090, "CarPaint", 10, r1=.080, caps=False)
    g.cyl((sx * .435, AXF, zs - .004), (sx * .435, AXF, zs + .004), .076, "BeamSteel", 10)
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-.52, -.26, 0, .26, .52)] for y, z in ((.04, .905), (0, .74), (0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, p.y + .07, .905)) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam0 = thin(both_row(lambda c, s: Vector((s * G[LAST][c].x, G[LAST][c].y + .024, G[LAST][c].z - .018)), 0, NX), 9)
slam1 = [Vector((p.x, Y_RAD, .700)) for p in slam0]
sheet(g, [slam0, slam1, [Vector((p.x, p.y, .640)) for p in slam1]], "CarPaint", (0, .5, 1))
for s in (1, -1):                                                # radiator frame, legs, crush cans
    lo, hi = sorted((s * .410, s * .500))
    g.box((lo, Y_RAD - .016, .215), (hi, Y_RAD + .012, .590), "CarPaint")
    lo, hi = sorted((s * .400, s * .480))
    g.box((lo, Y_RAD + .010, .375), (hi, -1.380, .485), "CarPaint")
    g.box((lo + .005, nose(.44) + .099, .414), (hi - .005, Y_RAD - .016, .496), "EngineMetal")
g.box((-.500, Y_RAD - .030, .200), (.500, Y_RAD + .020, .248), "Chassis")
fs = g.sweep([Vector((x, nose(x) + .100, .470)) for x in np.linspace(-.560, .560, 9)], [(0.022, 0.046), (0.004, 0.012), (0.004, -0.012), (0.022, -0.046), (-0.018, -0.046), (-0.018, 0.046)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
INF.geo(g)
for s in (1, -1):                                                # radiator from the front, the fans from the engine's side
    a, b = sorted((0.0, s * .410))
    picture(INF, "rad", [(a, Y_RAD, .250), (b, Y_RAD, .250), (b, Y_RAD, .650), (a, Y_RAD, .650)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .262), (a, Y_RAD + .045, .262), (a, Y_RAD + .045, .655), (b, Y_RAD + .045, .655)], s < 0)
g = Geo()                                                        # the engine lies across: block, black cover, belts' end, air box, battery
g.box((-.400, Y_RAD + .030, .655), (.400, Y_RAD + .050, .685), "EngineBlock")
ze = .815
g.box((-.270, -1.480, .300), (.270, -1.120, ze - .130), "EngineBlock")
g.box((-.255, -1.465, ze - .130), (.255, -1.130, ze - .052), "EngineMetal")
g.rbox((-.262, -1.472, ze - .052), (.262, -1.118, ze - .004), "EngineCover", .012, 1)
g.box((-.315, -1.440, .330), (-.270, -1.160, ze - .100), "EnginePlastic")
g.box((.270, -1.500, .420), (.395, -1.310, .680), "Battery")
g.box((.268, -1.270, .520), (.390, -1.080, .760), "EnginePlastic")
g.tube([(.10, -1.47, ze - .080), (.16, -1.53, ze - .085), (.30, Y_RAD + .06, ze - .140)], .026, "Hose", 6)
g.tube([(-.25, -1.10, ze - .090), (-.10, -1.045, ze - .070), (.16, -1.045, ze - .070), (.30, -1.09, ze - .080)], .030, "EnginePlastic", 6)
g.ball((-.330, -1.510, .705), .050, "Reservoir", 8, 4)
INF.geo(g)
picture(INF, "cover", [(-.250, -1.460, ze), (.250, -1.460, ze), (.250, -1.130, ze), (-.250, -1.130, ze)])

# ---- behind the rear bumper and under the hatch
Z_BOOT, XB, Y_B0, Y_B1 = .480, .480, 1.240, 1.730
bg = Geo()
for sx in (1, -1):                                               # the hatch's frame on the body: along the window's side, round the lamp, down to the ledge
    rim = [T[j][NX] for j in range(CI["B1"] - NX, CI["RC"] - NX + 1)] + [G[r][CI["RC"]] + (Vector((-.018, -.050, 0)) if r > R_BT else Vector()) for r in (R_LU, R_LT, R_SH, R_BT)]
    rows = []
    for p in rim:
        rows.append([Vector((sx * (p.x + .010), p.y - .012, p.z - .004)), Vector((sx * (p.x - .030), p.y - .030, p.z - .010)), Vector((sx * min(p.x - .035, .56), min(p.y - .075, Y_B1 - .01), p.z - .012))])
    sheet(bg, rows, "CarPaint", lambda c, sx=sx: Vector((-sx * .5, 1, .1)), other="BootLiner")
    sheet(bg, [[Vector((sx * x, y, z)) for y in (Y_B0, 1.50, Y_B1)] for x, z in ((.560, .950), (XB, .74), (XB, Z_BOOT))], "BootLiner", (-sx, 0, .3), other="CarPaint")
sill = [G[R_BT][c] for c in (CI["RC"], CI["R2"], CI["R1"], CI["R0"])]
sill = sill + [Vector((-p.x, p.y, p.z)) for p in sill[-2::-1]]
sheet(bg, [[p + Vector((0, .002, -.012)) for p in sill], [Vector((p.x, p.y - .045, p.z - .004)) for p in sill], [Vector((max(-XB, min(XB, p.x)), Y_B1 - .01, Z_BOOT)) for p in sill]], "BootLiner", (0, -1, .6), other="CarPaint")
bg.box((-XB, Y_B0, Z_BOOT - .006), (XB, Y_B1, Z_BOOT), "BootLiner")


def tail_in(x, z):
    return Vector((x, tail(x) - .145, z))


sheet(bg, [[tail_in(x, z) for x in np.linspace(-.600, .600, 9)] for z in (.330, .570)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    e = tail_in(.600, .4)
    sheet(bg, [[Vector((s * .600, y, z)) for y in (e.y, AXR + RA + .02)] for z in (.330, .570)], "CarPaint", (s, 0, 0))
    lo, hi = sorted((s * .420, s * .520))
    bg.box((lo, tail(.5) - .146, .430), (hi, tail(.5) - .085, .540), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .068, .480)) for x in np.linspace(.560, -.560, 9)], [(.022, .052), (.004, .012), (.004, -.012), (.022, -.052), (-.018, -.052), (-.018, .052)], "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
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
mouth = [fi for fi in ZF if R_ML <= cell(fi)[0] < R_MT and cell(fi)[1] < CI["F1"]]
sides = [fi for fi in ZF if R_ML <= cell(fi)[0] < R_MT and CI["FI"] <= cell(fi)[1] < CI["F4"]]
gone = set(mouth) | set(sides)
P, GR = Part(), Part()
with skin.holes(mouth + sides + ZONES["grille"]):
    skin.skin_part(P, [fi for fi in ZF if fi not in gone], paint, back="PanelCavity", flange=.010, wall_mat="LampDark")


def mesh_uv(qs):
    """The honeycomb, a little coarser than the tile's own size."""
    return ATLAS.mesh_uv([(q[0] * .72, q[1] * .72) for q in qs])


# the honeycomb: a flat head, its foot drawn down to a point in the middle
st = seat(ZONES["grille"], whole)
half = [(0, .5830), (.050, .5945), (.085, .6100), (.190, .6200), (.300, .6400), (.333, .6560), (.3440, .6800), (.3500, .7150), (.3420, .7350), (.3200, .7395), (.160, .7450), (0, .7470)]
LG = dense([(a, b) for a, b in half] + [(-a, b) for a, b in half[-2:0:-1]], .045)
drawn(st, P, LG, "CarPaint", .022)
st.ring(GR, [(st.inset(LG, .0012), -.0065), (st.inset(LG, .0095), -.0090), (st.inset(LG, .0110), -.0240)], "Gloss", smooth=False)
st.ladder(GR, st.inset(LG, .0100), 16, 3, "LampMesh", lambda q, e, x, f: -.0165, close=False, face_uv=mesh_uv, exact=True)
st.ladder(GR, st.inset(LG, .0014), 10, 2, "GrilleDark", lambda q, e, x, f: -.0520, close=False, exact=True)
st.ring(GR, [(st.inset(LG, .0014), -.0080), (st.inset(LG, .0014), -.0520)], "LampDark", smooth=False)
k = Part()
for fi in ZONES["grille"]:
    k.face([k.vert(V[v] + BACK * .060) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(GR, k.coarse(.15))
GR.build("body_panel_grille", body)

# the lower mouth: painted bars, two across and three upright, before the dark
st = seat(mouth, whole)
L, tags = st.rounded(.0030, lambda q: .050 if q[1] < .36 else .014)
st.opening(P, L, tags, "CarPaint", depth=.040)
LI = st.inset(L, .0010)
st.ring(P, [(LI, -.0380), (st.inset(L, .003), -.0700)], "LampDark", smooth=False)
st.ladder(P, LI, 10, 2, "GrilleDark", lambda q, e, x, f: -.0680, close=False, exact=True)


def bar_(a, b, w, lev, deep, n):
    """A bar over the mouth from flat point a to b, w wide: its face at 'lev', its flanks 'deep' further in."""
    a, b = np.array(a, float), np.array(b, float)
    u = (b - a) / np.linalg.norm(b - a)
    v = np.array((-u[1], u[0])) * w / 2
    rows_ = [[P.vert(st.lift(a + (b - a) * i / n + v * k_, lv)[0]) for k_, lv in ((-1, lev - deep), (-1, lev), (1, lev), (1, lev - deep))] for i in range(n + 1)]
    for p_, q_ in zip(rows_, rows_[1:]):
        for i in range(3):
            st.face(P, [p_[i], q_[i], q_[i + 1], p_[i + 1]], "CarPaint", None, False)


for z in (.3385, .3805):
    x = max(q[0] for q in LI if abs(q[1] - z) < .03)
    bar_((-x, z), (x, z), .0115, -.0100, .020, 12)
for x in (-.182, 0, .182):
    s_ = st.span(LI, x)
    bar_((x, s_[0]), (x, s_[1]), .0095, -.0135, .016, 2)


def fog_pod(Q):
    """The black pod in the bumper's corner: a blind cover with two slats, pointed toward the car's side."""
    st = seat(left(sides), whole)
    z0, z1 = st.P[:, 1].min() + .004, st.P[:, 1].max() - .004
    a0, a1 = S.s_nose(.560), S.s_nose(.728)
    pts = [(p.x, p.y) for p in sk.round_poly([(a0, z0 + .012), (a1 - .070, z0), (a1 - .004, z1 - .030), (a1, z1), (a0, z1 - .006)], [.040, .055, .016, .008, .030], 4)]
    L = dense(pts, .03)
    drawn(st, Q, L, "CarPaint", .016)
    st.ring(Q, [(st.inset(L, .0012), -.0040), (st.inset(L, .0100), -.0060), (st.inset(L, .0150), -.0300)], "TrimGrey", smooth=False)
    st.ladder(Q, st.inset(L, .0140), 6, 2, "LampDark", lambda q, e, x, f: -.0290, close=False, exact=True)
    IN = st.inset(L, .0115)
    for z in (lerp(z0, z1, .36), lerp(z0, z1, .64)):
        xs = [p[0] + (q[0] - p[0]) * (z - p[1]) / (q[1] - p[1]) for p, q in zip(IN, np.roll(IN, -1, 0)) if (p[1] - z) * (q[1] - z) <= 0 and abs(p[1] - q[1]) > 1e-9]
        lo, hi = min(xs), max(xs)
        r_ = [[Q.vert(st.lift(np.array((lerp(lo, hi, i / 4), z + dz)), lv)[0]) for dz, lv in ((-.006, -.026), (-.006, -.011), (.006, -.011), (.006, -.026))] for i in range(5)]
        for p_, q_ in zip(r_, r_[1:]):
            for i in range(3):
                st.face(Q, [p_[i], q_[i], q_[i + 1], p_[i + 1]], "TrimGrey", None, False)


twice(P, fog_pod)
k, k2 = Part(), Part()                                           # the backs of the openings
for fi in mouth + sides:
    k.face([k.vert(V[v] - skin.CN[(fi, v)] * .074) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.2))
g = Geo()                                                        # the towing eye's round cover, a seam in the paint
n_ = 20
vs = []
for r in (.0275, .0315):
    row = []
    for i in range(n_ + 1):
        a = 2 * math.pi * i / n_
        p, n = hit((-.480 + r * math.cos(a), -4, .495 + r * math.sin(a)), (0, 1, 0))
        row.append(p + n * .0014)
    vs.append(row)
g.grid(vs, "LampDark", (0, -1, 0))
P.geo(g)
P.build("body_panel_bumper_front", body)

# rear bumper: the shallow field in its middle, nothing in it
ZR_ = ZONES["bumper_rear"]
plate = [fi for fi in ZR_ if R_ML <= cell(fi)[0] < R_BB - 1 and cell(fi)[1] >= CI["R2"]]
P = Part()
with skin.holes(plate):
    skin.skin_part(P, [fi for fi in ZR_ if fi not in set(plate)], paint, back="PanelCavity", wall_mat="LampDark")
st = seat(plate, whole)
L, tags = st.rounded(.004, .035)
st.opening(P, L, tags, "CarPaint", depth=.0060)
st.ring(P, [(L, -.0050), (st.inset(L, .012), -.0200)], "CarPaint")
st.ladder(P, st.inset(L, .012), 8, 2, "CarPaint", lambda q, e, x, f: -.0200, close=False, exact=True)
P.build("body_panel_bumper_rear", body)

# ---- the hatch: its skin, the rear window, the wiper; the spoiler is a piece of its own ---------------------------------------
P = Part()
RG = Part()
with skin.holes(ZONES["glass_rear"]):
    pos_ = skin.skin_part(P, ZONES["boot"], paint, back="PanelCavity", wall_mat="LampDark")
foot, head = G[LAST][CI["R0"]], T[C_GL - NX][0]
skin.window(ZONES["glass_rear"], P, RG, skin.on_plane((1, 0, 0), head - foot), .0045, lambda q: .045, "CarPaint", .0070, .0022, band=.040, n=10, rows=5)
g = Geo()                                                        # the wiper: a boss at the window's foot, the arm lying along it
pw, nw = hit((-.145, 4, 1.040), (0, -1, 0))
g.cyl(pw - nw * .006, pw + nw * .022, .020, "Trim", 12)
pts = [pw + nw * .020]
for x, z in ((-.105, 1.090), (-.040, 1.120), (.120, 1.134), (.330, 1.132)):
    q, n = hit((x, 4, z), (0, -1, 0))
    pts.append(q + n * .018)
for a, b, w in zip(pts, pts[1:], (.026, .022, .018, .014)):
    g.bar(a, b, w, .009, "Trim", nw)
p, n = hit((0, 4, .772), (0, -1, 0))                             # the latch's black cup
g.lathe([(-.004, .026), (.006, .025), (.009, .021), (.003, .015), (-.002, .0)], ["Gloss", "Gloss", "Trim", "LampDark"], p, n, 16)
P.geo(g)
P.build("body_panel_boot", body)
RG.build("body_panel_boot_glass", body, lambda p: (p.x, p.z * 1.4))
g = Geo()
t0, t1 = T[CI["B1"] - NX], T[C_GL - NX]
secs = []
for i in range(NX + 1):
    a, b = t0[i], t1[i]
    k = i / NX
    ln = .172 - .100 * k ** 2.4
    e = k ** 6
    top_ = [a + Vector((0, .006, .0015)), a + Vector((0, ln * .34, .0010 - .012 * .34)), a + Vector((0, ln * .72, -.011)), a + Vector((0, ln - .006, -.0195)), a + Vector((0, ln, -.0250))]
    low = [a + Vector((0, ln - .004, -.0400 - .008 * e)), a + Vector((0, ln * .70, -.0430 - .010 * e)), b + (b - a).normalized() * -.004 + Vector((0, .006, .003))]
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
DOORS = {"door": ("doorglass_", (-.62, .22), .128, .897, lambda q, hi: .012), "rdoor": ("rdoorglass_", (.36, .90), 1.040, .947, lambda q, hi: (.110 if q[0] > .90 and q[1] > hi - .16 else .020 if q[0] > .90 else .012))}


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
        a, na = hit((3, .905, 1.092), (-1, 0, 0))
        b, nb = hit((3, .915, 1.400), (-1, 0, 0))
        gp.bar(a + na * .001, b + nb * .001, .020, .010, "Trim", (na + nb).normalized())
        DQ.geo(gp)
    for s, sx in (("L", 1), ("R", -1)):
        P = Part()
        with skin.holes(ZONES[gz + s]):
            skin.skin_part(P, ZONES[nm + "_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
        fit.absorb(P, DQ if sx > 0 else fit.mirror(Part, DQ))
        g = Geo()
        x0 = side_x(yh, zh)
        cup = []                                                 # the cup in the skin behind the handle: a dark oval, its lower half
        for r_ in (1.0, .62, 0.0):
            row = []
            for i in range(21):
                a = 2 * math.pi * i / 20
                p, n = hit((3, yh + .030 + .058 * r_ * math.cos(a), zh - .008 + .027 * r_ * math.sin(a)), (-1, 0, 0))
                p = p + n * (.0010 if r_ == 1 else .0016)
                row.append(Vector((sx * p.x, p.y, p.z)))
            cup.append(row)
        g.grid(cup, "LampDark", (sx, 0, 0))
        g.rbox((sx * (x0 - .008), yh - .094, zh - .013), (sx * (x0 + .025), yh + .098, zh + .014), "CarPaint", .011, 2)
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

# ---- mirrors: a rounded shell on the door's black corner ---------------------------------------------------------------------------
g = Geo()
x0, x1, y0, y1, z0, z1 = .790, .992, -.660, -.540, .962, 1.122
m_ = Geo()
m_.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", .044, 3)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in m_.bm.verts:
    t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
    o = (v.co.x - x0) / (x1 - x0)
    v.co.x, v.co.z = cx + (v.co.x - cx) * lerp(.80, 1.0, t ** .5), cz + (v.co.z - cz) * lerp(.64, 1.0, t ** .5) * lerp(1.0, .86, o)
    v.co.y += .16 * (v.co.x - x0)
m_.shade(50)
g.stamp(m_)
m_.bm.free()
out = [(p.x, p.y) for p in sk.round_poly([(x0 + .013, z0 + .012), (x1 - .013, z0 + .020), (x1 - .013, z1 - .020), (x0 + .013, z1 - .012)], [.030] * 4, 3)]
g.poly([(a, y1 + .0015 + .16 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
g.bar((.735, -.640, .990), (x0 + .035, -.605, 1.000), .080, .044, "Trim", (0, 0, 1), .012)
cp.side_pair(g, "body_panel_mirror", body)

# ---- the repeater on the wing: a small oval, its lit shell of the same net ------------------------------------------------------------


def oval(part, up, mat, swell, m=16):
    rows = []
    for r_ in (0.0, .55, .86, 1.0):
        row = []
        for i in range(m):
            a = 2 * math.pi * i / m
            p, n = hit((3, -.965 + .0400 * r_ * math.cos(a), .815 + .0135 * r_ * math.sin(a)), (-1, 0, 0))
            row.append(part.vert(p + n * (up + swell * (1 - r_ ** 4))))
        rows.append(row)
    for i in range(m):
        j = (i + 1) % m
        for a, b in zip(rows, rows[1:]):
            q = [a[i], b[i], b[j], a[j]] if a is not rows[0] else [a[0], b[i], b[j]]
            part.face(q, mat, None, True)


OV, RIM = Part(), Geo()
oval(OV, .0012, "LensAmber", .0060)
oval(RIGP["TurnSide"], .0045, "LampShell", .0060)

rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# ---- small parts on the body ------------------------------------------------------------------------------------------------
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.52, -.965), (.14, -1.035), blade=.56)
cp.wiper(d, SG, (-.06, -1.040), (-.40, -.995), blade=.36)
n_ = 28                                                          # the fuel flap's round seam, on the left
for r0, r1 in ((.0745, .0795),):
    vs = []
    for r in (r0, r1):
        row = []
        for i in range(n_):
            a = 2 * math.pi * i / n_
            p, n = hit((3, 1.425 + r * math.cos(a), .842 + r * math.sin(a)), (-1, 0, 0))
            row.append(p + n * .0016)
        vs.append(row + [row[0]])
    d.grid(vs, "LampDark", (1, 0, 0))
p, n = hit((0, 1.10, 4), (0, 0, -1))                             # the aerial's foot and rod
d.lathe([(-.003, .020), (.006, .018), (.022, .008), (.026, .0045), (.027, 0)], "Trim", p, Vector((0, .20, 1)).normalized(), 10)
d.cyl(p + Vector((0, .004, .020)), p + Vector((0, .055, .075)), .0036, "Trim", 6)
DT = Part().geo(d)
fit.absorb(DT, OV)
fit.absorb(DT, fit.mirror(Part, OV))
DT.build("body_details", body)
PIPES = [(-.425, .232)]                                          # one plain pipe under the bumper on the right, by itself: the garage changes it
d = Geo()
PY = tail(.425) - .070
for x, z in PIPES:
    cp.exhaust_tip(d, (x, PY, z), r=.027, length=.16, N=14)
Part().geo(d).build("body_exhaust", body)
for i_, (x, z) in enumerate(PIPES):
    cp.exhaust_mouth(i_ + 1, (x, PY, z), .027, body)

# ---- cabin ----------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL, YF, YS, YR = .240, -.900, .900, 1.210                       # floor, front wall, where the wheel boxes begin, the rear seat's back
XI, XWB, XFW, YFW = .690, .508, .508, -.785                      # ... the footwell between the front ones, their end
it.poly([(-XFW, YF, ZFL), (XFW, YF, ZFL), (XFW, YFW, ZFL), (XI, YFW, ZFL), (XI, YS, ZFL), (XWB, YS, ZFL), (XWB, YR, ZFL), (-XWB, YR, ZFL), (-XWB, YS, ZFL), (-XI, YS, ZFL), (-XI, YFW, ZFL), (-XFW, YFW, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * x, y, z) for x, y in ((XFW, YF), (XFW, YFW), (XI, YFW))] for z in (ZFL, .90)], "Interior", lambda c, s=s: Vector((-s, .4, 0)), smooth=False)
    it.grid([[(s * XI, y, ZFL) for y in (YFW, 0, .62)], [(s * .745, y, .345) for y in (YFW, 0, .62)]], "Interior", (-s, 0, 0))
    low_ = [(XI, .62), (XI, YS), (XWB, YS), (XWB, YR)]
    it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .86) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
    it.poly([(s * XWB, YS, .86), (s * XI, YS, .86), (s * XI, YR, .86), (s * XWB, YR, .86)], "Interior", (0, 0, 1))
    it.grid([[(s * x, y, .86) for x, y in ((.690, .88), (.690, 1.05), (.690, YR), (.665, 1.35), (.610, 1.50))], [(s * x, y, z) for x, y, z in ((.705, .88, 1.055), (.700, 1.05, 1.060), (.690, YR, 1.062), (.655, 1.35, 1.064), (.600, 1.50, 1.066))]], "Interior", (-s, 0, 0))
    it.rbox((s * .715, -.64, .262), (s * .778, .62, .284), "Trim", .006, 1)                                          # sill plate
it.poly([(-.690, YR, ZFL), (.690, YR, ZFL), (.690, YR, 1.000), (-.690, YR, 1.000)], "Interior", (0, -1, 0))
it.poly([(-.690, YR, 1.000), (.690, YR, 1.000), (.630, 1.42, 1.005), (.540, 1.620, 1.005), (-.540, 1.620, 1.005), (-.630, 1.42, 1.005)], "Interior", (0, 0, 1))      # the shelf under the rear window
DX, DZ = .345, .965
cp.dashboard(it, -.850, -.480, DZ, .66, .52, cluster_x=0.0)
cp.steering_wheel(it, (DX, -.345, .895), tilt=24.0, r=.182, spokes=3, column=.20)
for s in (1, -1):
    cp.seat(it, s * DX, -.140, .545, w=.48, cushion=.47, back_h=.61, recline=18.0, bolster=.055)
cp.seat(it, 0.0, .650, .560, w=1.00, cushion=.43, back_h=.52, recline=18.0, bench=True)
it.rbox((-.080, -.56, ZFL), (.080, .28, .470), "Dash", .03)
cp.gear_lever(it, 0.0, -.290, .470, h=.13)
cp.rearview_mirror(it, (0.0, -.330, 1.345))
it.to_object("body_interior", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
zu = .200
half = [G[0][c] for c in range(NC) if G[0][c] is not None]
for ax0, ax1 in ((-1.80, AXF - RA), (AXF + RA, AXR - RA), (AXR + RA, 1.80)):
    pts = [p for p in half if ax0 - .03 <= p.y <= ax1 + .012 and abs(p.x) > .40]
    pts.sort(key=lambda p: p.y)
    if len(pts) > 1:
        u_.grid([[(-p.x + .004, p.y, p.z + .010) for p in pts], [(p.x - .004, p.y, p.z + .010) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    u_.poly([(-XW, ax - RA, zu), (XW, ax - RA, zu), (XW, ax + RA, zu), (-XW, ax + RA, zu)], "Underbody", (0, 0, -1))
u_.rbox((-.25, -1.48, .140), (.25, -1.12, .200), "Chassis", .03)
for s in (1, -1):
    u_.cyl((s * .12, AXF, .250), (s * .62, AXF, WR), .022, "Chassis", 8)
    u_.cyl((s * .40, AXF + .16, .190), (s * .60, AXF, WR - .10), .024, "Chassis", 8)
    u_.cyl((s * .40, AXR - .20, .195), (s * .60, AXR, WR - .10), .024, "Chassis", 8)
u_.cyl((-.60, AXR + .03, .235), (.60, AXR + .03, .235), .026, "Chassis", 8)
u_.tube([(.0, -1.12, .175), (.0, -.60, .160), (.0, .80, .160), (-.20, 1.22, .200), (-.34, 1.46, .240)], .025, "Exhaust", 6)
u_.rbox((-.560, 1.440, .195), (-.200, 1.700, .335), "Exhaust", .055, 2)
for x, z in PIPES:
    u_.tube([(x, 1.66, z), (x, PY - .14, z)], .022, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: the dished face with five broad openings ------------------------------------------------------------------
WW, RIM = .185, .1905
af = cw.flange_a(WW)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.006), valve=False,
             disc=dict(r=.135, a=af - .074, th=.020), caliper=dict(mat="Chassis"),
             face=[dict(kind="disc", prof=[(af - .030, 0.0), (af - .030, .032), (af - .026, .060), (af - .014, .115), (af - .007, .165), (af - .006, RIM - .007)], th=.016, mat="Rim", wall="RimShade", back_mat="RimShade", N=40, angle=34,
                        holes=dict(shape="trap", n=5, r0=.074, r1=.170, w0=.024, w1=.058, fillet=.016, phase=90.0)),
                   dict(kind="cap", r=.027, a=af - .030, h=.007, mat="RimShade", shape="flat"),
                   dict(kind="lugs", n=4, r=.050, a=af - .030, mat="RimDark", size=.008, h=.009, phase=45.0)])
cw.add_wheels(root, wheel, wheel, .7350, .7300, AXF, AXR)

for o in root.children_recursive:                                 # the barrel's shade and the lugs to the atlas: one material less
    if o.type == 'MESH':
        for i, m in enumerate(o.data.materials):
            if m.name in ("RimShade", "RimDark"):
                o.data.materials[i] = cp.M["TrimGrey"]

DIAL = (0.0, DZ + .022)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.44, panels=cp.PANELS4)
cg.save(OUT)
