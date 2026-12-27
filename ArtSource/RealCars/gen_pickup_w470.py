"""
The four-door pickup of 2017 with a car's face (pickup-w470): open bed, smooth sides. Built from nothing:

  blender -b --python gen_pickup_w470.py -- <out .blend>

pickup_w470_shell.py holds the outer skin: one grid of quads whose lines are the car's own part lines, measured out of five photographs. Here
the grid is divided into parts along those lines (cargrid.py). What is this car's own: a wide grille with two bright blades running to a ring
in its middle, head lamps that reach round onto the wings, a black lower face with a sunk corner on either side, a bed that stands apart from
the cab by a dark gap, slim upright tail lamps beside a wide plain tailgate. The ring holds a blank disc; no badges, no lettering.
Game-ready: one texture (caratlas.py, pickup-w470.png beside the .blend) and ten materials.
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
import pickup_w470_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, lerp, sm
from pickup_w470_shell import CI, RI, NX, NR, NC, NS, AXF, AXR, WR, ZC, AW, CAF, CAR

Geo = cp.Geo
NAME = "pickup-w470"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
# the tail lamp from the tailgate outward: how far the clear pocket reaches; from below: red, clear, amber, red
POCKET, TF = .43, (.315, .535, .770)


class Mine(Atlas):
    def _lamp(self, s, t):
        """Behind the head lamp's glass: bright reflector in upright facets, darker toward its rim."""
        v = .30 + .13 * (np.sin(s * np.pi * 2 * 17) > 0) + .10 * (np.sin(s * np.pi * 2 * 5 + t * 7) > .2)
        box = np.maximum(np.abs(s - .5) * 2, np.abs(t - .5) * 2)
        v = v * (1 - .55 * np.clip(box, 0, 1) ** 5)
        return v[..., None] * np.array((.97, 1.0, 1.03))

    def _mesh(self, s, t):
        return super()._mesh(s, t) * .30

    def _corner(self, s, t):
        v = .36 + .16 * (np.sin(s * np.pi * 2 * 16) > 0)
        return v[..., None] * np.array((.97, 1.0, 1.03))

    def _amber(self, s, t):
        v = .84 + .20 * (np.sin(s * np.pi * 2 * 11) > 0)
        return np.array((.66, .36, .13)) * v[..., None]

    def _tail(self, s, t):
        """s 0 at the tailgate, 1 round on the car's side."""
        rib = self._prisms(s * 1.5, t * 6.0, 5)
        plain = np.full(s.shape, .95)
        red = np.array((.50, .008, .010)) * np.where(t > TF[2], rib, plain)[..., None]
        red = self._mix(red, np.array((.72, .020, .016)), (1 - self._step(t, .15, .02)) * .8)
        for z in (.18, TF[0] - .02):
            red = self._mix(red, (.20, .004, .005), self._band(t, z - .006, z + .006, .005))
        clear = np.array((.60, .60, .62)) * (.86 + .22 * (np.sin(s * np.pi * 2 * 26) > 0))[..., None]
        amber = np.array((.86, .52, .26)) * (.86 + .22 * (np.sin(s * np.pi * 2 * 26) > 0))[..., None]
        x, y = np.maximum(0, s - (POCKET - .14)) / .14, np.maximum(0, np.abs(t - (TF[0] + TF[2]) / 2) - ((TF[2] - TF[0]) / 2 - .075)) / .075
        r = np.hypot(x, y)
        inside = 1 - self._step(r, .93, .05)
        c = self._mix(red, self._mix(clear, amber, self._step(t, TF[1], .008)), inside)
        c = self._mix(c, (.62, .63, .65), self._band(r, .90, 1.04, .05))
        return self._mix(c, (.62, .63, .65), self._band(t, TF[1] - .010, TF[1] + .010, .006) * inside)


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.022, 0.023, 0.025), 0.0, 0.70), Gloss=((0.0065, 0.0065, 0.0075), 0.0, 0.2), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), Seat=((0.050, 0.050, 0.054), 0.0, 0.80),
             Silver=((.36, .37, .385), 0.0, .3), RedLens=((.50, .010, .010), 0.0, .3), Liner=((.020, .020, .022), 0.0, .8), Rim=((.30, .31, .33), .7, .32), Pillar=((.016, .016, .018), 0.0, .5))
hl.materials()
cp.mat("GlassTail", (.42, .10, .10), 0.0, .05, .12)                 # the tail lamps' clear pane over the coloured body; it cracks by itself
root = cp.empty(NAME)
LAST = NR - 1
R_DB, R_M0, R_M1, R_PT, R_DT, R_SM, R_WA, R_SH = (RI[k] for k in ("db", "m0", "m1", "pt", "dt", "sm", "wa", "sh"))
BACK, UP = Vector((0, 1, 0)), Vector((0, 0, 1))

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------
G = S.ring()
SD = S.side(G)
T = S.top(G, SD)
S.power(T)
BK = S.back(SD, T)
J_CW, J_WT = CI["CW"] - NX, CI["WT"] - NX


def smooth(rows, axes, keep):
    """Ripples out of a run of the grid, its border stays."""
    edge = rows[0] + rows[-1] + [r[0] for r in rows] + [r[-1] for r in rows]
    mid = [r[0] for r in rows if abs(r[0].x) < 1e-6]             # (the car's middle is no border)
    stay = [p for p in edge if not any(p is q for q in mid[1:-1])]
    return cg.fair(rows + [list(c) for c in zip(*rows)], stay, keep, axes)


print("FAIR bonnet %.4f, front wing %.4f, bed %.4f" % (
    smooth(T[:J_CW + 1], (2,), .10),
    smooth([G[r][CI["CD"]:CI["CW"] + 1] for r in range(RI["m1"], LAST + 1)], (0,), .05),
    smooth([G[r][CI["G1"]:CI["RB"] + 1] for r in range(RI["m1"], LAST + 1)], (0,), .05)))
skin = cg.Skin(S)
skin.ring = G
skin.add(G, "ring")
skin.add(SD, "side", c0=CI["CW"])
skin.add(T, "top")
skin.add(BK, "back")
for r_ in (0, R_DB):
    skin.sharpen([p for p in G[r_] if p is not None])
skin.sharpen([G[LAST][c] for c in range(CI["G1"], NC)])
for c_ in (CI["HJ"] + 2, CI["HJ"] + 3):
    skin.sharpen([G[r_][c_] for r_ in range(0, R_PT + 1)])
for r_ in (R_M1, R_DT):
    skin.sharpen([G[r_][c] for c in range(CI["RB"], NC)])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "top":
        return "bonnet" if r < J_CW else "glass_front" if J_CW < r < J_WT else "body"
    if tag == "back":
        return "glass_rear" if 1 <= r < 8 and c < NX - 1 else "body"
    if tag == "side":
        if r < NS - 1 and CI["DF"] <= c < CI["D3"]:
            if c in (CI["D2"] - 1, CI["D2"]):
                return ("door" if c < CI["D2"] else "rdoor") + s                       # the black pillar
            return ("doorglass" if c < CI["D2"] else "rdoorglass") + s
        return "body"
    if c < CI["SC"] and r < R_SM or c < CI["HI"]:
        return "grille" if c < CI["GE"] and r >= R_DT else "bumper_front"
    if CI["HI"] <= c < CI["HO"] and r >= R_SM:
        return "headlamp" + s
    if CI["DF"] <= c < CI["D3"] and r >= R_DB:
        return ("door" if c < CI["D2"] else "rdoor") + s
    if CI["G0"] <= c < CI["G1"]:
        return "gap" + s
    if c >= CI["RB"] and r < R_DT:
        return "bumper_rear"
    if CI["RB"] <= c < CI["TI"] and R_DT < r < R_SH:
        return "taillamp" + s
    if c >= CI["TG"]:
        return "boot"
    return "body"


skin.close(zone)
V, F, ZONES = skin.V, skin.F, skin.zones
seat, left, cell = skin.seat, skin.left, skin.cell
BVH = BVHTree.FromPolygons([tuple(v) for v in V], [f[0] for f in F])


def hit(at, way):
    p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 9.0)
    return p, (n if n.dot(Vector(way)) < 0 else -n)


def side_x(y, z):
    return hit((3, y, z), (-1, 0, 0))[0].x


class Place:
    """Laying a drawn outline flat: points of the skin found from the front (x, z), the rear (x, z) or the side (y, z)."""

    def __init__(self, U, W=UP):
        self.U, self.W = Vector(U), Vector(W).normalized()
        self.flat = skin.on_plane(self.U, self.W)

    def of(self, p):
        return (p.dot(self.U), p.dot(self.W))

    def f(self, x, z):
        return self.of(hit((x, -6, z), (0, 1, 0))[0])

    def r(self, x, z):
        return self.of(hit((x, 6, z), (0, -1, 0))[0])

    def s(self, y, z):
        return self.of(hit((3, y, z), (-1, 0, 0))[0])


def tuck(st, L, m):
    """Keeps an outline at least m inside its cells' border."""
    P, Q = st.P, np.roll(st.P, -1, 0)
    e = Q - P
    ln = np.linalg.norm(e, axis=1)
    n = np.stack([-e[:, 1], e[:, 0]], 1) / ln[:, None]
    L = np.array(L, float)
    for _ in range(4):
        for i, q in enumerate(L):
            t = np.clip(((q - P) * e).sum(1) / ln ** 2, 0, 1)
            d = np.linalg.norm(q - (P + e * t[:, None]), axis=1)
            k = int(np.argmin(d))
            sd = float(((q - P[k]) * n[k]).sum())
            if sd < m and (0 < t[k] < 1 or sd < 0):
                L[i] = q + n[k] * (m - sd)
    return L


def draw(st, pts, radii, step=.040, m=.0025, n=4):
    """A drawn outline, anticlockwise, corners rounded, kept inside the seat."""
    a = sum(p[0] * q[1] - p[1] * q[0] for p, q in zip(pts, pts[1:] + pts[:1]))
    if a < 0:
        pts = pts[::-1]
        radii = radii[::-1] if isinstance(radii, (list, tuple)) else radii
    return tuck(st, fit.soft(pts, radii, step, n), m)


def upright(L, w=.0030):
    """The outline's inner edge made dead upright: Seat.ladder drops a chain of corners that lie closer than 1.2 mm to each other, and the pane then ends short of a
    slightly slanted edge."""
    x = L[:, 0].min()
    L[L[:, 0] < x + w, 0] = x
    return L


def paint(fi):
    _v, t, r, c, _s = F[fi]
    if t == "top" and r == J_CW:
        return "Trim"                                            # the cowl
    if t == "ring" and CI["TI"] <= c < CI["TG"] and r >= R_DT:
        return "LampDark"
    if t == "side" and 1 <= r < NS - 1 and c in (CI["D2"] - 1, CI["D2"]):
        return "Pillar"
    return "CarPaint"


def twice(dst, fn):
    """Builds fn(part) on the left into dst, and its mirror image."""
    Q = Part()
    fn(Q)
    fit.absorb(dst, Q)
    fit.absorb(dst, fit.mirror(Part, Q))


def follow(part, *poses):
    """The openings' strips were built to the skin's own corners; where a panel's gap has drawn such a corner in, theirs follow."""
    key = lambda p: (round(p.x, 5), round(p.y, 5), round(p.z, 5))
    to = {}
    for pos in poses:
        to.update({key(V[v]): p for v, (p, _n, d) in pos.items() if d.length > 1e-9})
    n = 0
    for i, p in enumerate(part.v):
        if key(p) in to:
            part.v[i] = to[key(p)].copy()
            n += 1
    print("FOLLOW %d points" % n)


# ---- body -----------------------------------------------------------------------------------------------------------------
def body_back(fi):
    _v, t, r, c, _s = F[fi]
    return "Interior" if t != "ring" or CI["CW"] <= c < CI["G0"] else "Underbody"


B = Part()
INF, INR = Part(), Part()
OPEN = [fi for z in ["glass_front", "glass_rear"] + [n + s for n in ("headlamp", "taillamp", "gap") for s in ("_L", "_R")] for fi in ZONES[z]]
with skin.holes(OPEN):
    POS = skin.skin_part(B, ZONES["body"], paint, flange=0.018, wall_mat="LampDark", back=body_back, coarse=.11)


def strip(run, half, deep, mat="LampDark"):
    """A dark band under a gap: run [(point, way across the gap)]."""
    for sx in (1, -1):
        rows_ = []
        for i, (p, way) in enumerate(run):
            a, b = run[max(0, i - 1)][0], run[min(len(run) - 1, i + 1)][0]
            way = way.normalized()
            n = way.cross(b - a).normalized()
            if n.dot(Vector((p.x, 0, 0)) if abs(p.y) < 1.9 else Vector((0, p.y, 0))) < 0:
                n = -n
            rows_.append([(Vector((sx * q.x, q.y, q.z)), Vector((sx * n.x, n.y, n.z))) for q in (p - way * half - n * deep, p + way * half - n * deep)])
        for a, b in zip(rows_, rows_[1:]):
            q = [a[0], a[1], b[1], b[0]]
            m = (q[1][0] - q[0][0]).cross(q[2][0] - q[0][0])
            if m.dot(q[0][1]) < 0:
                q.reverse()
            B.face([B.vert(v) for v, _n in q], mat, None, False)
            B.face([B.vert(v - n * .008) for v, n in q][::-1], "Interior", None, False)


D2_ = CI["D2"] - CI["CW"]
strip([(G[r][CI["D2"]], G[r][CI["D2"] + 1] - G[r][CI["D2"] - 1]) for r in range(R_DB, LAST)] + [(SD[k][D2_], SD[k][D2_ + 1] - SD[k][D2_ - 1]) for k in range(0, NS)], .058, .026)
strip([(G[LAST][c], Vector((0, 1, .25))) for c in range(0, CI["HI"] + 1)], .024, .022)


# ---- windows ---------------------------------------------------------------------------------------------------------------
glass = {}
foot, head = T[J_CW + 1][0], T[J_WT][0]
P = Part()
low_ = [np.array((p.x, p.dot((head - foot).normalized()))) for p in T[J_CW + 1][:-2]]
skin.window(ZONES["glass_front"], B, P, skin.on_plane((1, 0, 0), head - foot), lambda q: .013 if abs(q[0]) > .5 else .004, .050,
            lambda q: "Trim" if min(np.hypot(abs(q[0]) - p[0], q[1] - p[1]) for p in low_) < .012 else "CarPaint", .013, .0040, band=.022, n=9, rows=4)
glass["body_glass_front"] = (P, lambda p: (p.x, p.z * 1.3))
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse")}


def window(cells, pl, pts, radii, frame, pane, mat, width=.011, height=.0035, band=.014, n=7, rows=3):
    """A window of drawn outline: its opening and seal into 'frame', the pane into 'pane'."""
    st = seat(cells, pl.flat)
    L = draw(st, pts, radii, .055)
    fit.drawn(st, frame, L, mat, .010, inside="Interior")
    st.bead(frame, L, width, height)
    st.ring(frame, [(st.inset(L, width - .002), -.0012), (st.inset(L, width + band), -.0010)], "Trim")
    st.ladder(pane, st.inset(L, width - .005 + band), n, rows, "Glass", lambda q, e, x, f: -.0016, exact=True)
    return st, L


PR = Place((1, 0, 0), (0, -.25, 1))
half = [(0, 1.366), (.35, 1.367), (.655, 1.374), (.686, 1.396), (.571, 1.655), (.520, 1.676), (.30, 1.682), (0, 1.684)]
pts = [PR.r(x, z) for x, z in half] + [PR.r(-x, z) for x, z in half[-2:0:-1]]
rad = [0, 0, .02, .02, .03, .03, 0, 0]
P = Part()
window(ZONES["glass_rear"], PR, pts, rad + rad[-2:0:-1], B, P, "CarPaint", n=9)
glass["body_glass_rear"] = (P, lambda p: (p.x, p.z * 1.3))

LEAN = SD[NS - 1][D2_] - SD[0][D2_]
PS = Place((0, 1, 0), (LEAN.x, 0, LEAN.z))




ZP = [PS.s(.13, z)[1] for z in (1.236, 1.610, 1.250, 1.630)]                     # the black pillar between the side windows ends here


def door_window(key):
    W, Pn = Part(), Part()
    if key == "doorglass":
        pts = [(.004, 1.254), (.036, 1.641), (-.16, 1.635), (-.322, 1.588), (-.512, 1.486), (-.675, 1.374), (-.768, 1.290), (-.796, 1.238)]
        rad = [.012, .012, .10, .15, .2, .2, .03, .012]
        mat = lambda q: "Pillar" if q[0] > .020 and ZP[0] < q[1] < ZP[1] or q[0] < -.735 and q[1] < PS.s(-.80, 1.30)[1] else "CarPaint"
    else:
        pts = [(.176, 1.256), (.387, 1.264), (.548, 1.277), (.682, 1.298), (.815, 1.331), (.880, 1.363), (.905, 1.437), (.846, 1.650), (.214, 1.652)]
        rad = [.012, .2, .2, .2, .10, .05, .05, .03, .012]
        mat = lambda q: "Pillar" if q[0] < .215 and ZP[2] < q[1] < ZP[3] else "CarPaint"
    st, L = window(ZONES[key + "_L"], PS, [PS.s(*p) for p in pts], rad, W, Pn, mat, band=.010)
    g = Geo()                                                    # the bright strip along the windows' foot
    lo = [q for q in L if st.span(L, q[0]) and q[1] <= st.span(L, q[0])[0] + 1e-6]
    lo.sort(key=lambda q: q[0])
    y0, y1 = (-.80, -.020) if key == "doorglass" else (.170, .862)
    run = [q for q in lo if y0 < q[0] < y1]
    row = []
    for d, up in ((-.0105, .0002), (-.0095, .0034), (-.0025, .0034), (-.0015, .0002)):
        row.append([st.lift(q + np.array((0, d)), up)[0] for q in run])
    g.grid(row, "Chrome", (1, 0, .2))
    W.geo(g)
    return W, Pn


# ---- tail lamps ------------------------------------------------------------------------------------------------------------
class Corner(Place):
    """Round the tail's corner: how far from the lamp's inner edge, whatever way that edge bulges."""
    EDGE = cg.Mono([(p.z, p.y) for p in (G[r][CI["TI"]] for r in range(R_DT, LAST + 1))])

    def of(self, p):
        return (.80 * (p.x - .698) + .60 * (self.EDGE(p.z) - p.y), p.z)


PT = Corner(UP)
PT.flat = lambda v, fi: PT.of(V[v])


def tail_lamp(Q):
    st = seat(ZONES["taillamp_L"], PT.flat)
    pts = [PT.r(.7015, .823), PT.r(.753, .823), PT.s(2.7085, .868), PT.s(2.704, .97), PT.s(2.704, 1.112), PT.s(2.7085, 1.174), PT.r(.737, 1.211), PT.r(.7015, 1.211)]
    L = draw(st, pts, [0, .022, .03, 0, 0, .03, .022, 0], .045)
    L = upright(L)
    fit.drawn(st, Q, L, "CarPaint", .014)
    st.bead(Q, L, .0045, .0010, "LampDark", sink=.006)
    N0, N1 = st.inset(L, .0035), st.inset(L, .0050)
    st.ring(Q, [(N0, -.0040), (N1, -.0165)], "RedLens", smooth=False)
    rows = [0, .16, TF[0], TF[1], TF[2], 1]
    st.ladder(Q, N1, 7, rows, "Trim", lambda q, e, x, f: -.0160, close=False, uv=lambda a, f: ATLAS.uv("tail", a, f), exact=True)
    pane = Part()
    a0, a1 = N0[:, 0].min(), N0[:, 0].max()
    stop = lerp(a0, a1, POCKET)
    lev = lambda q, e, x, f, up=0.0: -.0010 + .0075 * sm(e / .018) + up
    lad = dict(stops=(stop,), exact=True)
    st.ladder(pane, N0, 7, rows, "GlassTail", lev, **lad)
    for nm, keep in (("TurnRear", lambda x, f: x < stop and TF[1] < f < TF[2]), ("Reverse", lambda x, f: x < stop and TF[0] < f < TF[1]), ("Brake", lambda x, f: x > stop or f < TF[0] or f > TF[2])):
        st.ladder(RIGP[nm], N0, 7, rows, "LampShell", glow(lev), keep=keep, **lad)
    return pane


Q = Part()
PANE = tail_lamp(Q)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))

# ---- head lamps: the opening is the body's, the unit a panel of its own -------------------------------------------------------
PH = Place(Vector((.80, .60, 0)))
GO = Vector((-.35, 1, 0)).normalized()
H, L_ = Part(), Part()
st = seat(ZONES["headlamp_L"], PH.flat)
pts = [PH.f(.535, .914), PH.f(.608, .885), PH.f(.796, .914), PH.s(-1.985, .950), PH.s(-1.913, 1.015), PH.f(.780, 1.066), PH.f(.640, 1.041), PH.f(.534, 1.013)]
L = draw(st, pts, [.004, .03, .05, .03, .010, .05, .2, .004], .040, .0040)
L = upright(L)
edge_ = PH.f(.800, 1.0)[0]
Q = Part()
fit.drawn(st, Q, L, lambda q: "CarPaint" if q[0] > edge_ else "LampDark", .016)
Qb = Part()                                                      # what is painted stays on the wing, the dark rim comes off with the lamp
for f_, m_, q_, n_ in zip(Q.f, Q.mat, Q.smooth, Q.n):
    to = Qb if m_ == "CarPaint" else H
    to.face([to.vert(Q.v[i]) for i in f_], m_, None if to is H else n_, to is not H and q_)
twice(B, lambda P_: fit.absorb(P_, Qb))
N0 = st.inset(L, .0030)
lens = lambda q, e, x, f, up=0.0: -.0012 + .0050 * sm(e / .020) + up
CUT = .24                                                        # the narrow row at the lamp's foot: indicator inside, side light outside
rows = [0, CUT, .5, .75, 1]
a0, a1 = N0[:, 0].min(), N0[:, 0].max()
MID = lerp(a0, a1, .46)
lad = dict(stops=(MID,), exact=True)
st.ladder(L_, N0, 9, rows, "GlassLamp", lens, **lad)
st.ladder(RIGP["Headlight"], N0, 9, rows, "LampShell", glow(lens), keep=lambda x, f: f > CUT or x > MID, **lad)
st.ladder(RIGP["TurnFront"], N0, 9, rows, "LampShell", glow(lens), keep=lambda x, f: f < CUT and x < MID, **lad)
st.ring(H, [(st.inset(L, .0015), -.0050), (st.inset(L, .0090), -.0060)], "Gloss", smooth=False)
N1 = st.inset(L, .0085)
st.wall(H, N1, GO, [(.0, .006), (.007, .052)], "LampSilver")
N2 = st.inset(N1, .0065)
st.ladder(H, N2, 6, 3, "Trim", lambda q, e, x, f: .036 + .016 * sm(e / .05), go=GO, close=False, uv=lambda a, f: ATLAS.uv("lamp", a, f), exact=True)
low = lambda q, e, x, f: .013
for nm, keep in (("amber", lambda x, f: x < MID), ("corner", lambda x, f: x > MID)):
    st.ladder(H, N1, 8, [0, CUT * .9, 1], "Trim", low, go=GO, close=False, keep=lambda x, f, k=keep: f < CUT and k(x, f), uv=lambda a, f, nm=nm: ATLAS.uv(nm, a, f / CUT), **lad)
st.ladder(H, N1, 8, [0, CUT * .9, CUT, 1], "Chrome", low, go=GO, close=False, keep=lambda x, f: CUT * .9 < f < CUT, **lad)
g = Geo()
LOOK = Vector((.10, -1, 0)).normalized()
for x, z in ((.632, .985), (.752, .998)):                        # the two round reflectors with their bulbs' caps
    p, _n = hit((x, -4, z), (0, 1, 0))
    p = p + BACK * .036
    r = .046
    g.lathe([(-.012, r + .003), (.004, r + .003), (.004, r - .001), (-.010, r * .82), (-.020, r * .55), (-.026, r * .30)], ["LampSilver", "Chrome", "Chrome", "Chrome", "LampSilver"], p, LOOK, 18)
    g.dome(p - LOOK * .027, LOOK, r * .32, r * .32, "LampLens", 10, 2)
a, b = hit((.690, -4, .940), (0, 1, 0))[0] + BACK * .022, hit((.694, -4, 1.040), (0, 1, 0))[0] + BACK * .022
g.bar(a, b, .010, .012, "Chrome", LOOK)                          # the bright bar between them
H.geo(g)
k = Part()
for fi in ZONES["headlamp_L"]:                                   # the housing from behind
    k.face([k.vert(V[v] + GO * .072) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(H, k.coarse(.2))
bk, b2 = [H.vert(st.lift(q)[0] + GO * .012) for q in st.inset(L, .003)], [H.vert(st.lift(q)[0] + GO * .072) for q in st.inset(L, .003)]
for i in range(len(bk)):
    j = (i + 1) % len(bk)
    st.face(H, [bk[j], bk[i], b2[i], b2[j]], "PanelCavity", None, False)

follow(B, POS)

# ---- the gap between cab and bed: a sunk dark groove -----------------------------------------------------------------------------
twice(B, lambda P_: skin.recess(P_, ZONES["gap_L"], .055, "LampDark", "LampDark", Vector((-1, 0, 0))))

# ---- wheel arches: a liner from the skin's edge in, the inner wall ------------------------------------------------------------
XW = .600
for ax, c0, cm, c1 in S.ARCH:
    edge = [G[r][c0] for r in range(0, R_M1 + 1)] + [G[R_M1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(R_M1, -1, -1)]
    I_ = INF if ax < 0 else INR
    for sx in (1, -1):
        e1 = [Vector((sx * (p.x - .012), p.y, p.z)) for p in edge]
        e2 = [Vector((sx * XW, ax + (p.y - ax) * 1.02, ZC + (p.z - ZC) * 1.02)) for p in edge]
        for i in range(len(edge) - 1):
            q = [e1[i], e1[i + 1], e2[i + 1], e2[i]]
            n = (q[1] - q[0]).cross(q[2] - q[0])
            c_ = (q[0] + q[2]) / 2
            if n.dot(Vector((0, ax - c_.y, ZC - c_.z))) < 0:
                q.reverse()
            B.face([B.vert(p) for p in q], "LampDark")
            if ax < 0:
                I_.face([I_.vert(p) for p in reversed(q)], "Underbody")
            t = [e2[i], e2[i + 1], Vector((sx * XW, ax, ZC - .02))]
            n = (t[1] - t[0]).cross(t[2] - t[0])
            if n.x * sx < 0:
                t.reverse()
            B.face([B.vert(p) for p in t], "LampDark", None, False)
            if ax > 0:                                           # seen across the car from under it
                B.face([B.vert(p + Vector((sx * .004, 0, 0))) for p in reversed(t)], "Underbody", None, False)

# ---- the bed -------------------------------------------------------------------------------------------------------------------
ZF, YB0, YB1, YJ = .806, 1.152, 2.682, 2.655                      # the floor, the front wall, the tailgate's inner face, the corner posts
XB = .750
g = Geo()
xs = []
for i in range(9):
    x = -.66 + .165 * i
    xs += [(x - .034, 0), (x - .024, 1), (x + .024, 1), (x + .034, 0)]
xs = [(-XB, 0)] + xs + [(XB, 0)]
BOX = CAR - .474, CAR + .474, .604                                # inside the wheel boxes there is neither floor nor wall: the arch comes up there
mid_ = [(-BOX[2], 0)] + [q for q in xs if abs(q[0]) < BOX[2]] + [(BOX[2], 0)]
for (y0, y1), run in (((YB0, BOX[0]), xs), ((BOX[0], BOX[1]), mid_), ((BOX[1], YB1), xs)):
    g.grid([[(x, y, ZF + .009 * u) for x, u in run] for y in (y0, y1)], "Liner", (0, 0, 1), smooth=False)
rail = [G[LAST][c] for c in range(CI["G1"], CI["TI"] + 1)]
for sx in (1, -1):
    m_ = lambda p, dx=0.0, dy=0.0, z=None, sx=sx: Vector((sx * (p.x + dx), p.y + dy, p.z if z is None else z))
    # the rail's rounded cap: along the side in to the wall, at the rear corner in to the post
    inn = []
    for p in rail:
        k = sm((p.y - 2.56) / .12)
        inn.append(Vector((min(XB + .002, p.x - .022), min(p.y, YJ + .006) if k else p.y, p.z)))
    rows = [[m_(p, 0, 0, p.z - .002) for p in rail], [m_(p.lerp(q, .10), 0, 0, p.z + .0055) for p, q in zip(rail, inn)], [m_(p.lerp(q, .85), 0, 0, p.z + .0065) for p, q in zip(rail, inn)], [m_(q, 0, 0, q.z - .004) for q in inn]]
    g.grid(rows, "CarPaint", (0, 0, 1))
    for y0, y1 in ((YB0, YJ),):
        ys = [y0, 1.6, 2.15, y1]
        zt = lambda y: lerp(1.272, 1.279, (y - y0) / (y1 - y0))
        g.grid([[Vector((sx * XB, y, z)) for y in ys] for z in (.930, 1.168)], "CarPaint", (-sx, 0, 0), smooth=False)
        g.grid([[Vector((sx * XB, y, z if z else zt(y))) for y in ys] for z in (1.217, None)], "CarPaint", (-sx, 0, 0), smooth=False)
        for a_, b_ in ((y0, BOX[0] + .10), (BOX[1] - .10, y1)):
            g.grid([[Vector((sx * XB, y, z)) for y in (a_, b_)] for z in (ZF, .930)], "CarPaint", (-sx, 0, 0), smooth=False)
        g.grid([[Vector((sx * (XB - .012), y, z)) for y in ys] for z in (1.180, 1.205)], "CarPaint", (-sx, 0, 0), smooth=False)      # a pressed rib along the wall
        g.grid([[Vector((sx * (XB - o), y, z)) for y in ys] for o, z in ((0, 1.217), (.012, 1.205))], "CarPaint", (-sx, 0, .5), smooth=False)
        g.grid([[Vector((sx * (XB - o), y, z)) for y in ys] for o, z in ((0, 1.168), (.012, 1.180))], "CarPaint", (-sx, 0, -.5), smooth=False)
    # the corner post: from the wall in, then back out to the tail's skin
    jr = [G[r][CI["TG"]] for r in range(R_DT, LAST + 1)]
    g.grid([[Vector((sx * x, YJ, z)) for z in (.742, 1.0, 1.282)] for x in (XB, .690)], "CarPaint", (0, -1, 0), smooth=False)
    g.grid([[Vector((sx * .6895, YJ, p.z - (.004 if p is jr[-1] else 0))) for p in jr], [Vector((sx * .6895, p.y - .004, p.z - (.004 if p is jr[-1] else 0))) for p in jr]], "CarPaint", (-sx, 0, 0), smooth=False)
    # the wheel box: an arch in plan along the wall
    N = 16
    XH, AH2, ZH = .596, .505, .948
    prof = []
    for i in range(N + 1):
        a = math.pi * i / N
        y = CAR - AH2 * math.copysign(abs(math.cos(a)) ** (2 / 3.2), math.cos(a))
        z = ZF + (ZH - ZF) * math.sin(a) ** (2 / 3.2)
        prof.append((y, z))
    mid_ = (CAR, ZF)
    rnd = lambda y, z, k: (CAR + (y - CAR) * (1 - k * .06), ZF + (z - ZF) * (1 - k * .14))
    rows = [[Vector((sx * XB, y, z)) for y, z in prof], [Vector((sx * (XH + .022), y, z)) for y, z in prof], [Vector((sx * (XH + .006), *rnd(y, z, .4))) for y, z in prof], [Vector((sx * XH, *rnd(y, z, 1))) for y, z in prof]]
    g.grid(rows, "CarPaint", lambda c, sx=sx: Vector((-sx * .3, c.y - CAR, (c.z - ZF + .15) * 2.5)))
    g.grid([rows[-1], [Vector((sx * XH, p.y, ZF)) for p in rows[-1]]], "CarPaint", (-sx, 0, 0), smooth=False)
# the front wall with its cap, its other side; the floor's end; the ledge under the tailgate
xw = [-.783, -.752, -.40, 0, .40, .752, .783]
yo = G[LAST][CI["G1"]].y
for a, b, mt, look in (((yo, 1.270), (yo + .003, 1.2835), "CarPaint", (0, -1, .5)), ((yo + .003, 1.2835), (YB0 - .004, 1.2835), "CarPaint", (0, 0, 1)), ((YB0 - .004, 1.2835), (YB0, 1.272), "CarPaint", (0, 1, .5)),
                      ((YB0, 1.272), (YB0, ZF), "CarPaint", (0, 1, 0)), ((yo, 1.270), (yo - .040, .74), "LampDark", (0, -1, 0))):
    g.grid([[Vector((x, y, z)) for x in xw] for y, z in (a, b)], mt, look, smooth=False)
g.grid([[Vector((x, y, z)) for x in (-XB, -.345, 0, .345, XB)] for y, z in ((YB1, ZF), (YB1 + .004, ZF - .004), (YB1 + .004, .742), (2.758, .738), (2.758, .700))], "LampDark", lambda c: Vector((0, 1, .8)), smooth=False)
B.geo(g)

# the cab's back under the belt
def cab_back(x_in=0.0):
    rows = []
    for r in range(LAST, R_DB - 1, -3):
        e = G[r][CI["G0"]]
        rows.append([Vector((t * (e.x - .004), lerp(e.y - .002, min(BK[-1][0].y, e.y + .019), 1 - abs(t) ** 8), e.z - (.010 if r == LAST else 0))) for t in (-1, -.97, -.90, -.5, 0, .5, .90, .97, 1)])
    return rows


g = Geo()
rows = cab_back()
rows[0] = [Vector((t * BK[-1][-1].x if abs(t) == 1 else p.x, p.y, BK[-1][0].z + .002)) for t, p in zip((-1, -.97, -.90, -.5, 0, .5, .90, .97, 1), rows[0])]
sheet(g, rows, "CarPaint", (0, 1, 0), other="Interior")
B.geo(g)

# ---- what is only seen with parts gone ---------------------------------------------------------------------------------------
Y_RAD, Y_FW, Z_BAY, X_BAY = -2.105, -1.120, .430, .585
g = Geo()
for sx in (1, -1):                                               # the bay's sides, strut towers
    rows = []
    for c in (CI["HO"], CI["SC"], CI["AX"] - 2, CI["AX"] + 2, CI["A1"], CI["CW"]):
        e = G[LAST][c]
        xb = min(X_BAY, e.x - .12)
        y = max(e.y, Y_RAD)
        rows.append([Vector((sx * x, y_, z)) for x, y_, z in ((e.x - .014, y, e.z - .018), (e.x - .045, y, e.z - .034), (xb + .06, y, 1.02), (xb, y, .92), (xb, y, Z_BAY))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
    g.cyl((sx * .500, AXF, .80), (sx * .500, AXF, 1.035), .095, "CarPaint", 10, r1=.085, caps=False)
    g.cyl((sx * .500, AXF, 1.030), (sx * .500, AXF, 1.040), .082, "BeamSteel", 10)
    # behind the lamp: the wing's inner sheet
    plan = [(.500, -2.110), (.585, -2.050), (.700, -1.945), (.800, -1.862)]
    sheet(g, [[Vector((sx * x, y, lerp(z0, 1.035, f))) for (x, y), z0 in zip(plan, (.68, .74, .92, .96))] for f in (0, .5, 1)], "CarPaint", (0, -1, .1), other="Interior")
    lo, hi = sorted((sx * .400, sx * .500))
    g.box((lo, -2.300, .505), (hi, -1.300, .615), "Chassis")
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW + dy, z)) for x in (-.66, -.33, 0, .33, .66)] for dy, z in ((.030, 1.225), (.0, 1.10), (.0, Z_BAY))], "CarPaint", (0, -1, .1), other="Interior")
hr = [T[J_CW][i] for i in (0, 4, 8, 12, NX)]
hr = [Vector((-q.x, q.y, q.z)) for q in hr[:0:-1]] + hr
sheet(g, [[Vector((p.x, p.y - .006, p.z - .022)) for p in hr], [Vector((p.x * .93, p.y + .055 * abs(p.x) / .7 - .06, 1.222)) for p in hr]], "CarPaint", (0, -.3, 1))
fr = [G[LAST][c] for c in (0, 3, 5, CI["GE"])]
fr = [Vector((-q.x, q.y, q.z)) for q in fr[:0:-1]] + fr
sheet(g, [[Vector((p.x, p.y + .050, p.z - .042)) for p in fr], [Vector((p.x, Y_RAD, 1.000)) for p in fr], [Vector((p.x, Y_RAD, .940)) for p in fr]], "CarPaint", (0, .3, 1))
g.box((-.52, Y_RAD - .020, .430), (.52, Y_RAD + .020, .480), "Chassis")
nose = lambda x: hit((x, -6, .575), (0, 1, 0))[0].y
fs = g.sweep([Vector((x, nose(abs(x)) + .110 + .02 * (abs(x) > .5), .580)) for x in np.linspace(-.640, .640, 9)], [(0.022, 0.060), (0.004, 0.016), (0.004, -0.016), (0.022, -0.060), (-0.018, -0.060), (-0.018, 0.060)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
ze = 1.045                                                       # the engine: long, under a plain black cover
g.box((-.200, -1.900, .500), (.200, -1.240, .860), "EngineIron")
g.box((-.215, -1.885, .860), (.215, -1.250, .960), "EngineBlock")
g.rbox((-.235, -1.900, .960), (.235, -1.230, ze), "EngineCover", .020, 2)
for y in (-1.78, -1.56, -1.34):
    g.box((-.170, y - .030, ze - .001), (.170, y + .030, ze + .008), "EnginePlastic")
g.box((.330, -2.000, .760), (.520, -1.760, .985), "Battery")
g.box((-.550, -2.020, .800), (-.300, -1.760, 1.000), "EnginePlastic")
g.ball((.450, -1.330, .960), .065, "Reservoir", 8, 4)
g.box((-.520, -1.320, .860), (-.350, -1.170, .960), "Dash")
g.tube([(-.30, -1.90, .92), (-.18, -1.96, .93), (.10, Y_RAD + .055, .90)], .030, "Hose", 6)
g.tube([(-.42, -1.76, .95), (-.33, -1.50, .98), (-.235, -1.40, .98)], .034, "EnginePlastic", 6)
INF.geo(g)
for s in (1, -1):
    a, b = sorted((0.0, s * .470))
    picture(INF, "rad", [(a, Y_RAD - .004, .480), (b, Y_RAD - .004, .480), (b, Y_RAD - .004, .945), (a, Y_RAD - .004, .945)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .485), (a, Y_RAD + .045, .485), (a, Y_RAD + .045, .945), (b, Y_RAD + .045, .945)], s < 0)

bg = Geo()                                                       # behind the rear bumper: the bed's end sheet, the cross beam on its horns
sheet(bg, [[Vector((x, 2.640 - .02 * (abs(x) > .7), z)) for x in (-.775, -.70, -.3, .3, .70, .775)] for z in (.735, .520)], "CarPaint", (0, 1, 0), other="Underbody")
fs = bg.sweep([Vector((x, 2.700 - .020 * (x / .72) ** 2, .640)) for x in np.linspace(.720, -.720, 7)], [(.018, .055), (.004, .015), (.004, -.015), (.018, -.055), (-.018, -.055), (-.018, .055)], "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
for s in (1, -1):
    lo, hi = sorted((s * .400, s * .500))
    bg.box((lo, 2.600, .590), (hi, 2.690, .690), "Chassis")
INR.geo(bg)

body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, m_ in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m_(PANE).build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels: bonnet ---------------------------------------------------------------------------------------------------------
skin.panel(ZONES["bonnet"], paint, wall_mat="LampDark").build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")


def mesh_uv(qs):
    """The honeycomb, coarser than the tile's own size."""
    return ATLAS.mesh_uv([(q[0] * .62, q[1] * .62) for q in qs])


def rect(st, s0, s1, z0, z1, r):
    q = sk.round_poly([(s0, z0), (s1, z0), (s1, z1), (s0, z1)], [r] * 4, 3)
    return np.array([(p.x, p.y) for p in q])


def plate(P, y, z, sgn, w=.260, h=.0575, deep=.012):
    """The blank for the number plate: a flat dark carrier, a plain light face."""
    g = Geo()
    g.box((-w - .004, min(y, y - sgn * deep), z - h - .004), (w + .004, max(y, y - sgn * deep), z + h + .004), "TrimGrey")
    P.geo(g)
    picture(P, "plate", [(-sgn * -w, y + sgn * .0012, z - h), (-sgn * w, y + sgn * .0012, z - h), (-sgn * w, y + sgn * .0012, z + h), (-sgn * -w, y + sgn * .0012, z + h)])


def outline_line(d, pts, rad, find, w=.0040):
    ring = [(p.x, p.y) for p in sk.round_poly(pts, rad, 3)]
    ring = [tuple(q) for q in fit.dense(ring, .06)]
    c = Vector((sum(q[0] for q in ring) / len(ring), sum(q[1] for q in ring) / len(ring)))
    rows = []
    for k in (0, 1):
        row = []
        for q in ring:
            v = Vector(q) - c
            v = v * (1 - k * w / max(v.length, 1e-6) * 1.2)
            p, n = find(c.x + v.x, c.y + v.y)
            row.append(p + n * .0012)
        rows.append(row)
    d.grid(rows, "LampDark", lambda q: (q - Vector((0, q.y * .5, .9))) , closed=True)


# ---- front bumper: painted, its lower face black; the wide mouth, a sunk corner with a lamp at either side ------------------------
ZF_ = ZONES["bumper_front"]
dark = [fi for fi in ZF_ if cell(fi)[1] < CI["CD"] and R_DB <= cell(fi)[0] < R_DT or cell(fi)[1] < CI["M1"] and cell(fi)[0] < R_DB]
MOUTH = [fi for fi in dark if R_DB <= cell(fi)[0] < R_PT and cell(fi)[1] < CI["HI"]]
FOG = [fi for fi in dark if R_M0 <= cell(fi)[0] < R_DT and CI["HJ"] <= cell(fi)[1]]
cut = set(MOUTH) | set(FOG)
P = Part()
with skin.holes(ZONES["grille"]):
    pos1 = skin.skin_part(P, [fi for fi in ZF_ if fi not in set(dark)], "CarPaint", back="PanelCavity", flange=.010, wall_mat="LampDark")
with skin.holes(MOUTH + FOG):
    pos2 = skin.skin_part(P, [fi for fi in dark if fi not in cut], "TrimGrey", back="PanelCavity", flange=.010, wall_mat="LampDark")
PF = Place((1, 0, 0))
st = seat(MOUTH, PF.flat)
half = [(0, .5135), (.42, .5145), (.535, .5190), (.553, .5330), (.497, .6050), (0, .6020)]
LM = draw(st, half + [(-a, b) for a, b in half[-2:0:-1]], [0, .05, .016, .012, .016, 0, .016, .012, .016, .05], .050)
Q = Part()
fit.drawn(st, Q, LM, "TrimGrey", .018)
st.ladder(Q, st.inset(LM, .001), 14, 2, "LampMesh", lambda q, e, x, f: -.017, close=False, face_uv=mesh_uv, exact=True)
st.ring(Q, [(st.inset(LM, .001), -.012), (st.inset(LM, .001), -.050)], "LampDark", smooth=False)
st.ladder(Q, LM, 8, 1, "LampDark", lambda q, e, x, f: -.049, close=False, exact=True)
PG = Place(Vector((.80, .60, 0)))


def fog(Q):
    st = seat(left(FOG), PG.flat)
    L = draw(st, [PG.f(.684, .574), PG.f(.806, .552), PG.f(.808, .640), PG.f(.782, .704), PG.f(.612, .694), PG.f(.606, .662)], [.02, .022, .05, .022, .014, .014], .045)
    fit.drawn(st, Q, L, "TrimGrey", .020)
    st.ladder(Q, st.inset(L, .001), 7, 3, "LampMesh", lambda q, e, x, f: -.020, close=False, face_uv=mesh_uv, exact=True)
    st.ring(Q, [(st.inset(L, .001), -.014), (st.inset(L, .001), -.046)], "LampDark", smooth=False)
    st.ladder(Q, L, 5, 1, "LampDark", lambda q, e, x, f: -.045, close=False, exact=True)
    p, _n = hit((.722, -4, .630), (0, 1, 0))
    look = Vector((.12, -1, 0)).normalized()
    p = p - look * .004
    g = Geo()
    g.lathe([(-.020, .043), (.006, .043), (.009, .039), (.004, .036)], "TrimGrey", p, look, 16)
    g.lathe([(.004, .036), (-.003, .030), (-.009, .016), (-.010, .0)], ["Chrome", "Chrome", "LampSilver"], p, look, 16)
    g.dome(p - look * .010, look, .013, .012, "LampLens", 10, 2)
    Q.geo(g)


fit.absorb(P, Q)
twice(P, fog)
low3 = [fi for fi in dark if cell(fi)[0] < R_M0 and cell(fi)[1] < CI["HI"]]
st = seat(low3, PF.flat)
for x in (-.315, 0, .315):                                       # three small ledges along the foot
    L = np.array([(x - .105, .422), (x + .105, .422), (x + .080, .452), (x - .080, .452)])
    st.ladder(P, L, 3, 2, "TrimGrey", lambda q, e, x, f: .012 * (1 - f) + .0012, close=False, exact=True)
    st.ring(P, [(L, -.002), (L, .0012)], "LampDark", smooth=False)
    a, b, c_, d_ = (st.lift(q)[0] for q in L)
    n_ = Vector((0, -1, 0))
    P.face([P.vert(v) for v in (a - BACK * .0132, a, b, b - BACK * .0132)], "LampDark", None, False)
st = seat(ZONES["grille"], PF.flat)
HEX = [(0, 1.0465), (.25, 1.0425), (.456, 1.0330), (.4860, 1.008), (.4815, .944), (.449, .852), (.411, .786), (.355, .764), (.20, .750), (0, .746)]
LG = draw(st, HEX + [(-a, b) for a, b in HEX[-2:0:-1]], [0, 0, .03, .03, .04, .10, .05, .06, 0, 0, 0, .06, .05, .10, .04, .03, .03, 0], .045)
Q = Part()
fit.drawn(st, Q, LG, lambda q: "LampDark" if q[1] > 1.040 - .02 * (abs(q[0]) / .45) else "CarPaint", .022)
fit.absorb(P, Q)
follow(P, pos1, pos2)
g = Geo()                                                        # the tray under the nose
g.grid([[(x, y + .10 * (x / .64) ** 2, z + .05 * (x / .64) ** 2) for x in (-.64, -.5, -.25, 0, .25, .5, .64)] for y, z in ((-2.372, .402), (-2.335, .335), (-2.200, .300), (-2.02, .330))], "TrimGrey", (0, -.4, -1))
g.grid([[(x, y + .10 * (x / .64) ** 2, z + .05 * (x / .64) ** 2 + .004) for x in (-.64, -.25, .25, .64)] for y, z in ((-2.335, .335), (-2.02, .330))], "PanelCavity", (0, 0, 1))
for x in (-.64, .64):                                            # its open ends, seen through the wheel arch
    g.grid([[(x, -2.235, .387), (x, -2.10, .3845), (x, -1.92, .382)], [(x, -2.235, .385), (x, -2.10, .350), (x, -1.92, .380)]], "TrimGrey", (x, 0, 0), smooth=False)
for sx in (1, -1):                                               # the lids over the lamp washers
    outline_line(g, [(sx * .752, .790), (sx * .802, .795), (sx * .800, .850), (sx * .750, .846)], [.008] * 4, lambda x, z: hit((x, -4, z), (0, 1, 0)), .0030)
P.geo(g)
YPF = min(G[r][0].y for r in range(R_M1, R_DT)) - .010
plate(P, YPF, .655, -1, deep=.050)
P.build("body_panel_bumper_front", body)

# ---- grille: black rim, honeycomb, the two bright blades with their slots, the ring round a blank disc -----------------------------
GR = Part()
st.ring(GR, [(st.inset(LG, .0012), -.0070), (st.inset(LG, .0110), -.0060), (st.inset(LG, .0150), -.0120), (st.inset(LG, .0150), -.0280)], "Gloss", smooth=False)
st.ladder(GR, st.inset(LG, .0145), 10, 4, "LampMesh", lambda q, e, x, f: -.0250, close=False, face_uv=mesh_uv, exact=True)
st.ladder(GR, st.inset(LG, .0014), 10, 2, "LampDark", lambda q, e, x, f: -.0600, close=False, exact=True)
st.ring(GR, [(st.inset(LG, .0014), -.0100), (st.inset(LG, .0014), -.0600)], "LampDark", smooth=False)
hexx = lambda z: st.span(np.stack([LG[:, 1], LG[:, 0]], 1), z)[1]


def blades(Q):
    for zc, h0, h1 in ((.971, .031, .0235), (.843, .031, .0235)):
        n_ = 7
        bot = [(lerp(.075, hexx(zc - h1) - .013, i / n_), lerp(zc - h0, zc - h1, sm(i / n_ * 2.2))) for i in range(n_ + 1)]
        top_ = [(lerp(.075, hexx(zc + h1) - .013, i / n_), lerp(zc + h0, zc + h1, sm(i / n_ * 2.2))) for i in range(n_, -1, -1)]
        L = np.array(bot + top_)
        lev = lambda q, e, x, f: -.0075 + .0060 * math.sin(math.pi * f) ** .6
        st.ladder(Q, L, 7, [0, .12, .5, .88, 1], "Silver", lev, close=False, exact=True)
        st.ring(Q, [(L, -.0230), (L, -.0075)], "Silver", smooth=False)
        for a, b in ((.165, .282), (.302, hexx(zc) - .058)):
            s_ = rect(st, a, b, zc - .0095, zc + .0095, .006)
            st.ladder(Q, s_, 3, 2, "LampDark", lambda q, e, x, f: .0006, close=False, exact=True)


twice(GR, blades)
p, n = hit((0, -6, .902), (0, 1, 0))
n = Vector((0, -1, .14)).normalized()
g = Geo()
g.lathe([(-.030, .1050), (.004, .1050), (.0085, .1010), (.0085, .0890), (.002, .0840), (-.006, .0830)], "Silver", p, n, 26)
g.lathe([(-.006, .0830), (.000, .0560), (.0025, .0280), (.003, .0)], "Gloss", p, n, 26)
GR.geo(g)
k = Part()
for fi in ZONES["grille"]:
    k.face([k.vert(V[v] + BACK * .070) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(GR, k.coarse(.12))
GR.build("body_panel_grille", body)

for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x + p.y, p.z))

# ---- rear bumper: painted corners, a black pad along the top, the plate deep in the black middle ------------------------------------
ZR_ = ZONES["bumper_rear"]
corner = [fi for fi in ZR_ if cell(fi)[0] < R_M1 and cell(fi)[1] < CI["PL"] - (cell(fi)[0] < R_DB)]
REC = [fi for fi in ZR_ if R_DB <= cell(fi)[0] < R_PT and cell(fi)[1] >= CI["PL"]]
P = Part()
skin.skin_part(P, corner, "CarPaint", back="PanelCavity", flange=.010, wall_mat="LampDark")
with skin.holes(REC):
    skin.skin_part(P, [fi for fi in ZR_ if fi not in set(corner) | set(REC)], "TrimGrey", back="PanelCavity", flange=.010, wall_mat="LampDark")
skin.recess(P, REC, .118, "TrimGrey", "TrimGrey", -BACK, behind="PanelCavity")
YPR = G[R_DB][NC - 1].y - .118 + .012
plate(P, YPR, .647, 1, deep=.024)
P.build("body_panel_bumper_rear", body)

# ---- tailgate: plain; the black grip plate; a full inner side ------------------------------------------------------------------------
P = Part()
ZB_ = ZONES["boot"]
skin.skin_part(P, ZB_, paint, wall_mat="LampDark")
g = Geo()
xs = (-.6845, -.6845, -.40, -.36, 0, .36, .40, .6845, .6845)
top_z = 1.2825
rows = [[Vector((x, (2.752 if i in (0, 8) else YB1 + .006), z)) for i, x in enumerate(xs)] for z in (.762, .840, 1.200, top_z - .004)]
g.grid(rows, "CarPaint", lambda c: Vector((c.x if abs(c.x) > .68 else 0, -1 if abs(c.x) < .68 else 0, 0)), smooth=False)
g.grid([[Vector((x, y, .762)) for x in (-.6845, 0, .6845)] for y in (YB1 + .006, 2.752)], "CarPaint", (0, 0, -1), smooth=False)
tp = [G[LAST][c] for c in range(CI["TG"], NC, 2)]
tp = [Vector((min(p.x, .6845), p.y, p.z)) for p in tp]
tp = tp + [Vector((-p.x, p.y, p.z)) for p in tp[-2::-1]]
g.grid([[p + Vector((0, 0, -.002)) for p in tp], [p + Vector((0, -.004, .0050)) for p in tp], [Vector((p.x, YB1 + .010, p.z + .0055)) for p in tp], [Vector((p.x, YB1 + .006, p.z - .005)) for p in tp]], "CarPaint", lambda c: Vector((0, .3 if c.y > 2.70 else -.3, 1)))
g.rbox((-.330, YB1 + .000, .900), (.330, YB1 + .012, 1.140), "CarPaint", .006, 1)                          # a pressed field on its inner side
st = seat(ZB_, PF.flat)
L = draw(st, [(-.122, 1.150), (.122, 1.150), (.146, 1.184), (.146, 1.236), (-.146, 1.236), (-.146, 1.184)], [.02] * 6, .06)
lev = lambda q, e, x, f: .0010 + .0045 * sm(e / .008)
st.ladder(P, L, 6, [0, .12, .5, .88, 1], "TrimGrey", lev, exact=True)
st.ring(P, [(L, -.002), (L, .0010)], "TrimGrey", smooth=False)
cup = rect(st, -.066, .066, 1.172, 1.222, .010)
st.ladder(P, cup, 4, 2, "LampDark", lambda q, e, x, f: .0066, close=False, exact=True)
p, n = hit((0, 6, 1.205), (0, -1, 0))
g.slab(p + n * .012, (1, 0, 0), n.cross(Vector((1, 0, 0))).normalized(), (.058, .013, .006), "TrimGrey", .005, 2)
p, n = hit((-.098, 6, 1.190), (0, -1, 0))
g.cyl(p + n * .004, p + n * .0085, .011, "Chrome", 10)           # the lock
P.geo(g)
P.build("body_panel_boot", body)


# ---- doors -----------------------------------------------------------------------------------------------------------------
def handle(g, y, z):
    """A bright bar over a dished hand hole."""
    a, na = hit((3, y - .105, z), (-1, 0, 0))
    b, nb = hit((3, y + .105, z + .004), (-1, 0, 0))
    u, n = (b - a).normalized(), (na + nb).normalized()
    w = n.cross(u).normalized()
    c = (a + b) / 2
    rows = []
    for k in range(4):                                           # the hand hole's shade, a shallow bowl's lower and upper edge
        t = k / 3
        rows.append([side_pt(y - .005 + .050 * math.cos(math.radians(q)) * (1 - t * .999), z - .001 + .029 * math.sin(math.radians(q)) * (1 - t * .999), .0007 + .0002 * k) for q in range(0, 360, 30)])
    g.grid(rows, "Pillar", (1, 0, 0), closed=True)
    g.slab(c + n * .021, u, w, ((b - a).length / 2, .0155, .0075), "Chrome", .006, 2)
    for e in (a.lerp(b, .10), a.lerp(b, .90)):
        g.slab(e + n * .009, u, w, (.018, .011, .012), "Chrome", .004, 1)


def side_pt(y, z, up):
    p, n = hit((3, y, z), (-1, 0, 0))
    return p + n * up


for nm, key, at in (("door", "doorglass", (-.066, 1.094)), ("rdoor", "rdoorglass", (.832, 1.119))):
    DW, DP = door_window(key)
    for s, sx in (("L", 1), ("R", -1)):
        P = Part()
        with skin.holes(ZONES[key + "_" + s]):
            pos_ = skin.skin_part(P, ZONES[nm + "_" + s], paint, back="Interior", wall_mat="LampDark")
        pos3 = skin.shrink(ZONES[key + "_" + s] + ZONES[nm + "_" + s], .0036)[0]
        fit.absorb(P, DW if sx > 0 else fit.mirror(Part, DW))
        follow(P, pos3)
        # the window frame's outer edge turned in, like the panel's own
        sel = set(ZONES[key + "_" + s])
        both = sel | set(ZONES[nm + "_" + s])
        for fi in sel:
            vs = F[fi][0]
            for a, b in zip(vs, vs[1:] + vs[:1]):
                if sum(k in both for k in skin.EF[(min(a, b), max(a, b))]) == 1:
                    q = [pos3[b][0], pos3[a][0], pos3[a][0] - pos3[a][1] * .014, pos3[b][0] - pos3[b][1] * .014]
                    P.face([P.vert(p) for p in q], "LampDark", None, False)
        g, g0 = Geo(), Geo()
        handle(g0, *at)
        g.stamp(g0, mirror=sx < 0)
        g0.bm.free()
        y0, y1 = (-.70, .02) if nm == "door" else (.22, .84)     # the door's inner side: a sill, an arm rest
        x1 = side_x((y0 + y1) / 2, 1.0)
        lo, hi_ = sorted((sx * (x1 - .030), sx * (x1 - .105)))
        g.rbox((lo, y0, .900), (hi_, y1, .960), "Dash", .015, 1)
        P.geo(g)
        P.build("body_panel_%s_%s" % (nm, s), body)
        (DP if sx > 0 else fit.mirror(Part, DP)).build("body_panel_%s_%s_glass" % (nm, s), body, lambda p: (p.y, p.z))

# ---- mirrors: a painted shell over a black foot, the repeater's strip along its middle -------------------------------------------
g = Geo()
YM, XM, ZM, WX, WZ = -.676, .936, 1.306, .106, .084
ring_ = [(p.x, p.y) for p in sk.round_poly([(-WX, -WZ), (WX, -WZ + .018), (WX, WZ - .020), (-WX, WZ)], [.030, .038, .040, .030], 3)]
ring_ = [q for q in fit.dense(ring_, .05)]
prof = ((.0, .955), (-.012, 1.0), (-.055, .985), (-.095, .90), (-.122, .72), (-.138, .44), (-.143, .12))
rows = [[Vector((XM + x * k + .012 * (1 - k), YM + y - .02 * (x / WX) * -1, ZM + z * k - .010 * (1 - k))) for x, z in ring_] for y, k in prof]
fs = g.grid(rows, "CarPaint", lambda c: Vector((c.x - XM, min(-.02, c.y - YM + .03), c.z - ZM)), closed=True)
fs.append(g.poly(rows[-1], "CarPaint", (0, -1, 0), smooth=True))
low_ = g.mi("TrimGrey")
for f in [f for f in g.bm.faces]:
    if f.calc_center_median().z < ZM - .036:
        f.material_index = low_
g.poly(rows[0], "TrimGrey", (0, 1, 0))
g.poly([rows[0][i].lerp(Vector((XM, YM, ZM)), .09) + Vector((0, .0022, 0)) for i in range(len(rows[0]))], "Mirror", (0, 1, 0))
p, n = hit((3, -.770, 1.262), (-1, 0, 0))
g.bar(p - n * .010, Vector((.872, -.735, 1.252)), .070, .034, "TrimGrey", (0, 0, 1), .008)
g.slab(p + n * .003, (0, 1, 0), n.cross(Vector((0, 1, 0))).normalized(), (.050, .030, .006), "TrimGrey", .004, 1)


def band(g, m, z0, z1, up, a=0, b=1):
    """A strip lying on the shell's front, from its inner end round to its outer."""
    tree = BVHTree.FromPolygons([v.co.copy() for v in shell.verts], [[v.index for v in f.verts] for f in shell.faces])
    xs_ = [lerp(-.070, .098, lerp(a, b, i / 8)) for i in range(9)]
    rows = []
    for z in (z0, z1):
        row = []
        for x in xs_:
            h = tree.ray_cast(Vector((XM + x, YM - .4, z)), Vector((0, 1, 0)))
            row.append(h[0] + Vector((0, -1, 0)) * up)
        rows.append(row)
    g.grid(rows, m, (0.2, -1, 0))


import bmesh
shell = bmesh.new()
_me = bpy.data.meshes.new("m")
g.bm.to_mesh(_me)
shell.from_mesh(_me)
shell.verts.ensure_lookup_table()
shell.verts.index_update()
bpy.data.meshes.remove(_me)
band(g, "LampBlack", ZM - .040, ZM - .018, .0035)
band(g, "LensClear", ZM - .035, ZM - .023, .0050, .10, .97)
gs = Geo()
band(gs, "LampShell", ZM - .036, ZM - .022, .0080, .09, .98)
RIGP["TurnSide"].geo(gs)
shell.free()
cp.side_pair(g, "body_panel_mirror", body)

rig = cp.empty("LampRig", root)
for nm in RIGP:
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# ---- small parts on the body ------------------------------------------------------------------------------------------------
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
yw = T[J_CW + 1][0].y
cp.wiper(d, SG, (.560, yw + .075), (.180, yw + .070), blade=.60)
cp.wiper(d, SG, (-.060, yw + .012), (-.390, yw + .070), blade=.50)
# the roof's two dark joint lines, along the doors
for sx in (1, -1):
    row0, row1 = [], []
    for j in range(J_WT + 1, len(T) - 1):
        a, b = T[j][NX], T[j][NX - 1]
        u = (b - a).normalized()
        n = u.cross(Vector((0, 1, 0)))
        n = n if n.z > 0 else -n
        p0, p1 = a.lerp(b, .72) + n * .0012, a.lerp(b, .98) + n * .0012
        row0.append(Vector((sx * p0.x, p0.y, p0.z)))
        row1.append(Vector((sx * p1.x, p1.y, p1.z)))
    d.grid([row0, row1], "LampDark", (0, 0, 1))
# the fuel flap on the car's right
outline_line(d, [(1.386, 1.128), (1.165, 1.128), (1.146, .955), (1.300, .938), (1.386, .990)], [.02, .02, .02, .05, .05], lambda y, z: hit((-3, y, z), (1, 0, 0)))
for s in (1, -1):                                                # the step under the doors
    lo, hi_ = sorted((s * .790, s * .935))
    d.rbox((lo, -.985, .335), (hi_, .905, .372), "Trim", .016, 2)
    for y in (-.70, 0, .66):
        lo, hi_ = sorted((s * .60, s * .82))
        d.box((lo, y - .025, .345), (hi_, y + .025, .365), "Chassis")
Part().geo(d).build("body_details", body)

PIPE = (-.420, 2.440, .462)
d = Geo()
cp.exhaust_tip(d, PIPE, r=.032, length=.16, N=14)
Part().geo(d).build("body_exhaust", body)
cp.exhaust_mouth(1, PIPE, .032, body)

# ---- cabin ----------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL, YF, YE, XI = .500, -1.085, 1.075, .860
it.poly([(-XI, YF, ZFL), (XI, YF, ZFL), (XI, YE - .06, ZFL), (-XI, YE - .06, ZFL)], "Interior", (0, 0, 1))
it.poly([(-.88, YF, ZFL), (.88, YF, ZFL), (.80, YF, 1.17), (-.80, YF, 1.17)], "Interior", (0, 1, 0))
for s in (1, -1):
    it.poly([(s * XI, YF, .44), (s * XI, YE - .08, .44), (s * XI, YE - .08, ZFL), (s * XI, YF, ZFL)], "Interior", (s, 0, 0))
DX, DZ = .385, 1.190
cp.dashboard(it, -1.040, -.640, DZ, .790, .72, cluster_x=DX)
cp.steering_wheel(it, (DX, -.480, 1.120), tilt=26.0, r=.190, spokes=3)
for s in (1, -1):
    cp.seat(it, s * DX, -.300, .840, w=.53, cushion=.52, back_h=.60, recline=16.0)
    it.rbox((s * DX - .20, -.24, ZFL), (s * DX + .20, .20, .76), "Dash", .02, 1)
cp.seat(it, 0.0, .430, .850, w=1.42, cushion=.46, back_h=.52, recline=12.0, bench=True)
it.rbox((-.68, .48, ZFL), (.68, .84, .76), "Dash", .02, 1)
it.rbox((-.105, -.660, ZFL), (.105, .180, .800), "Dash", .03, 2)
cp.gear_lever(it, 0.0, -.480, .800, h=.12)
cp.rearview_mirror(it, (0.0, -.560, 1.610))
it.to_object("body_interior", body)

# ---- underside: frame, axles, springs ----------------------------------------------------------------------------------------
u_ = Geo()
half = [G[0][c] for c in range(CI["A1"], CI["B0"] + 1)]
u_.grid([[(-p.x + .004, p.y, p.z + .012) for p in half], [(p.x - .004, p.y, p.z + .012) for p in half]], "Underbody", (0, 0, -1), smooth=False)
u_.poly([(-XW, AXF - AW, .425), (XW, AXF - AW, .425), (XW, AXF + AW, .425), (-XW, AXF + AW, .425)], "Underbody", (0, 0, -1))
for x, y0, y1 in ((.745, 1.10, CAR - .48), (XW, CAR - .48, CAR + .48), (.745, CAR + .48, 2.66)):
    u_.poly([(-x, y0, .775), (x, y0, .775), (x, y1, .775), (-x, y1, .775)], "Underbody", (0, 0, -1))
for s in (1, -1):
    u_.sweep([Vector((s * .45, y, z)) for y, z in ((1.02, .460), (1.18, .600), (1.90, .620), (2.62, .600))], [(-.035, -.060), (.035, -.060), (.035, .060), (-.035, .060)], "Chassis", up=(0, 0, 1), smooth=False)
    u_.cyl((s * .22, AXF, .360), (s * .68, AXF, WR), .026, "Chassis", 8)
    u_.cyl((s * .40, AXF + .24, .335), (s * .66, AXF, WR - .11), .028, "Chassis", 8)
    u_.cyl((s * .52, AXR + .12, .40), (s * .47, AXR + .20, .740), .030, "Chassis", 8)
    for k in (-1, 1):
        u_.bar((s * .545, AXR + k * .52, .470), (s * .545, AXR, .330), .060, .022, "Chassis")                       # leaf springs
u_.rbox((-.24, -1.75, .290), (.24, -1.05, .430), "Chassis", .05, 1)
u_.rbox((-.13, -1.05, .300), (.13, -.40, .440), "Chassis", .04, 1)
u_.cyl((0, -.40, .370), (0, AXR - .10, .380), .036, "Chassis", 8)
u_.ball((0, AXR, .385), .135, "Chassis", 10, 6)
u_.cyl((-.68, AXR, WR), (.68, AXR, WR), .045, "Chassis", 8)
u_.ball((.10, AXF, .350), .100, "Chassis", 8, 5)
u_.tube([(-.20, -1.05, .345), (-.30, -.60, .345), (-.30, .10, .345)], .028, "Exhaust", 6)
u_.rbox((-.400, .10, .290), (-.180, .72, .415), "Exhaust", .05, 1)
u_.tube([(-.30, .72, .350), (-.30, 1.02, .400), (-.34, 1.30, .545), (-.35, 1.80, .560), (PIPE[0], 2.08, PIPE[2] + .010), (PIPE[0], PIPE[1] - .10, PIPE[2])], .026, "Exhaust", 6)
u_.rbox((.18, -.20, .290), (.56, .70, .430), "Chassis", .05, 1)                                          # tank
u_.cyl((0, 2.10, .640), (0, 2.10, .770), .300, "Tire", 18)                                             # the spare under the bed
Part().geo(u_).build("body_under", body)

# ---- wheels: eighteen inch, grey, six pairs of blades ---------------------------------------------------------------------------
WW, RIM = .255, .2286
af = cw.flange_a(WW)
sp = dict(kind="spokes", n=6, r0=.052, r1=RIM - .008, a0=af - .026, a1=af - .012, w0=.020, w1=.042, th=.030, th1=.024, curve=1.5, K=2, mat="Rim", side_mat="RimShade", back_mat="RimShade")
wheel = dict(R=WR, W=WW, rim_R=RIM, N=28, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.008), valve=False,
             disc=dict(r=.155, a=af - .105, th=.024), caliper=dict(mat="BeamSteel"),
             face=[dict(sp, sweep=.019, phase=133.0), dict(sp, sweep=-.019, phase=107.0),
                   dict(kind="ring", prof=[(af - .050, .030), (af - .020, .070), (af - .018, .048), (af - .022, .034)], mat="Rim", N=24),
                   dict(kind="cap", r=.036, a=af - .024, h=.010, mat="Silver", shape="flat", N=14),
                   dict(kind="lugs", n=6, r=.0560, a=af - .020, mat="RimDark", size=.009, h=.009, phase=90.0)])
cw.add_wheels(root, wheel, wheel, .816, .8125, AXF, AXR)
for o in root.children_recursive:                                 # the barrel's shade and the lugs to the atlas: one material less
    if o.type == 'MESH':
        for i, m in enumerate(o.data.materials):
            if m.name in ("RimShade", "RimDark"):
                o.data.materials[i] = cp.M["TrimGrey"]

cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), (DX, DZ + .022), interior=.45, panels=cp.PANELS4)
print("PLATE front y %.3f z .655, rear y %.3f z .647" % (YPF, YPR))
cg.save(OUT)
