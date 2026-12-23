"""
The three-door rally hatchback of 2015 (rally-hatch), built from nothing:

  blender -b --python gen_rally_hatch.py -- <out .blend>

rally_hatch_shell.py holds the outer skin (one grid of quads whose lines are the car's own part lines); here it is divided into parts along
those lines (cargrid.py). What is this car's own: the wide six-cornered grille low in the nose over a second mouth; long lamps that sweep
back over the arches; arches built on; tail lamps high on the pillars; the scoop on the roof and the big wing behind it; a stripped cabin
with a cage. Lamps, grille and the pointed side window are drawn outlines (drawn), cut into the cells they lie in.
Game-ready: one texture (rally-hatch.png beside the .blend). No badges, no lettering, no plates.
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
import rally_hatch_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from rally_hatch_shell import CI, RI, NX, NR, NC, SK, AXF, AXR, WR, ZC, RA

Geo = cp.Geo
NAME = "rally-hatch"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

# the tail lamp's picture: t from its foot (0) to its head (1)
T_CLEAR, T_TURN, T_STOP = (.060, .200), (.225, .345), (.375, .97)


class Mine(Atlas):
    """This car's own pictures."""

    def _cooler(self, s, t):
        """The tail lamp behind its pane: red over an amber and a clear band, pressed in prisms, a brighter spine down the red."""
        c = np.full(s.shape + (3,), 1.0) * (.17, .004, .006)
        rib = np.clip(1 - 2.2 * (np.abs(((s * 30) % 1) - .5) + np.abs(((t * 34) % 1) - .5)), 0, 1)
        for (t0, t1), tone in ((T_STOP, (.60, .014, .018)), (T_TURN, (.62, .150, .030)), (T_CLEAR, (.50, .47, .47))):
            deep = .62 + .38 * np.clip((t - t0) / (t1 - t0) * 1.6, 0, 1)
            c = self._mix(c, np.array(tone) * ((.72 + .5 * rib) * deep)[..., None], self._band(t, t0, t1, .008) * self._band(s, .03, .97, .01))
        for k in (.52, .67, .82):
            c = self._mix(c, (.20, .004, .006), self._band(t, k - .008, k + .008, .004) * self._band(s, .03, .97, .01))
        return c

    def _lamp(self, s, t):
        """The head lamp's floor: a dark bezel in broad steps."""
        c = np.full(s.shape + (3,), 1.0) * (.050, .052, .056)
        c = c * (.62 + .50 * np.clip(t, 0, 1))[..., None]
        c = self._mix(c, (.13, .135, .145), self._band((t * 5) % 1, .62, .84, .10) * .8)
        return self._mix(c, (.05, .05, .055), self._band((t * 5) % 1, .90, .99, .04))

    def _mesh(self, s, t):
        return Atlas._mesh(self, s, t) * .42                     # black honeycomb


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.030, 0.031, 0.033), 0.0, 0.70), Gloss=((0.0065, 0.0065, 0.0075), 0.0, 0.2), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50),
             Seat=((0.045, 0.045, 0.050), 0.0, 0.70), Cage=((0.60, 0.61, 0.62), 0.0, 0.45), Belt=((0.42, 0.030, 0.026), 0.0, 0.70),
             TailWall=((.17, .005, .005), 0.0, .4), Reflector=((.42, .012, .012), 0.0, .3))
hl.materials()
cp.mat("GlassTail", (.46, .006, .008), 0.0, .05, .14)               # the tail lamps' pane: a breath of red, seen through
root = cp.empty(NAME)
LAST = NR - 1

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------
G = S.ring()
T = S.top(G)
print("FAIR moved", ["%.1f mm" % (d * 1000) for d in S.FAIRED])
W = S.side(G, T)
skin = cg.Skin(S)
skin.ring = G
skin.add(G, "ring")
skin.add(T, "top")                                               # row j is ring column NX + j
skin.add(W, "side", CI["WB"])
R_SP, R_LI, R_LT, R_AR, R_FL, R_HB, R_HH = (RI[k] for k in ("sp", "li", "lt", "ar", "fl", "hb", "hh"))
C_BT, C_GL = CI["B1"] + 1, CI["B1"] + 2                          # where the hatch begins under the roof's end, and its window


def crease(row, a, b):
    skin.sharpen([G[row][c] for c in range(CI[a], CI[b] + 1) if G[row][c] is not None])


for r_ in (R_SP, R_LI):
    crease(r_, "F0", "A0")
    crease(r_, "A1", "B0")
crease(R_LT, "F0", "K")
crease(R_FL, "A0", "A1")
crease(R_FL, "B0", "B1")
crease(R_HH, "LI", "R0")
crease(R_FL, "LI", "R0")
crease(LAST, "WB", "FB")
crease(LAST, "LI", "R0")
skin.sharpen([G[r][CI["A1"]] for r in range(R_HB + 1)])           # the front arch's step at the door
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["FB"] + 1)])
for c in ("HR", "WB", "B1"):
    skin.sharpen(T[CI[c] - NX])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if R_AR <= r < R_HB and c < NX:
            return "grille"
        if NX <= c < CI["AX"] and R_HB <= r < R_HH:
            return "headlamp" + s
        if c < NX or (c < CI["A0"] and r < R_HB):
            return "bumper_front"
        if CI["DF"] <= c < CI["DR"] and r >= R_LI:
            return "door" + s
        if CI["B1"] <= c < CI["LI"] and R_HB <= r < R_HH:
            return "taillamp" + s
        if c >= CI["B1"] and r < R_FL:
            return "bumper_rear"
        if c >= CI["LI"]:
            return "boot"
        return "body"
    if tag == "top":                                             # its rows are the ring's columns, its columns run out from the middle
        cc = r + NX
        if cc < CI["HR"]:
            return "bonnet"
        if CI["WB"] <= cc < CI["WT"] and c < NX - 1:
            return "glass_front"
        if C_GL <= cc < CI["RC"] - 1 and c < NX - 1:
            return "glass_rear"
        return "boot" if cc >= C_BT else "body"
    if 1 <= r < SK - 2 and CI["GS"] <= c < CI["BF"]:
        return "doorglass" + s
    if 1 <= r < SK - 2 and CI["QG"] <= c < CI["B1"]:
        return "quarter" + s
    if CI["DF"] <= c < CI["DR"] and r < SK - 2:
        return "door" + s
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
    """A ring point laid flat, both sides of the car at once: its place across the car, its height."""
    return V[v].x, V[v].z


def hit(at, way):
    """(point, outward normal) where a ray meets the skin."""
    p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 6.0)
    return p, (n if n.dot(Vector(way)) < 0 else -n)


on_hood = lambda x, y: hit((x, y, 3), (0, 0, -1))
on_side = lambda y, z: hit((3, y, z), (-1, 0, 0))


def paint(fi):
    """Paint; black: the splitter, the diffuser, the sills' foot, the belt's seal, what lies between the side windows, the cowl."""
    _v, t, r, c, _s = F[fi]
    if t == "ring":
        if r < R_LI and c < CI["A0"] or r < R_SP:
            return "Trim"
        if c >= CI["LI"] and r < R_LT:
            return "Trim"
    if t == "top" and r + NX == CI["HR"]:
        return "Trim"
    if t == "top" and r + NX >= C_BT:
        return "Gloss"
    if t == "side":
        if r == 0 and CI["DF"] <= c < CI["B1"]:
            return "Trim"
        if r < SK - 2 and CI["WC"] <= c < CI["GS"]:
            return "Trim"
        if 1 <= r < SK - 2 and CI["BF"] <= c < CI["QG"]:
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


def look_face(part, ps, mat, look, smooth=False):
    """A quad that looks along 'look'."""
    n = (ps[2] - ps[0]).cross(ps[3] - ps[1])
    part.face([part.vert(p) for p in (ps if n.dot(look) > 0 else ps[::-1])], mat, None, smooth)


def tray(g, row, ax0, ax1):
    """The flat underside between a run of the ring's lowest points."""
    pts = sorted([p for p in row if p is not None and p.x > .10 and ax0 - .03 <= p.y <= ax1 + .02], key=lambda p: p.y)
    keep_ = [pts[0]]
    for p in pts[1:]:
        if p.y - keep_[-1].y > .004:
            keep_.append(p)
    if len(keep_) > 1:
        g.grid([[(-p.x + .004, p.y, p.z + .010) for p in keep_], [(p.x - .004, p.y, p.z + .010) for p in keep_]], "Underbody", (0, 0, -1), smooth=False)


def drawn(st, part, L, mat, depth, inside=None):
    """An opening of any drawn outline L in the seat's cells: each of its points is tied to the nearest corner of the border, in order all
    the way round (the least sum of squares), so that no face of the strip between them reaches over the opening."""
    area = lambda q: float(np.sum(q[:, 0] * np.roll(q[:, 1], -1) - q[:, 1] * np.roll(q[:, 0], -1)))
    assert area(L) * area(st.P) > 0, "the outline runs the other way round"
    n, nb = len(L), len(st.P)
    D = ((L[:, None, :] - st.P[None, :, :]) ** 2).sum(2)
    k0 = int(np.argmin(D[0]))
    D = D[:, [(k0 + j) % nb for j in range(nb)]]
    cost, came = D[0] + 1e3 * (np.arange(nb) > 0), []
    for i in range(1, n):
        best = np.minimum.accumulate(cost)
        came.append([int(np.argmin(cost[:j + 1])) for j in range(nb)])
        cost = best + D[i]
    j = int(np.argmin(cost))
    tags = [j]
    for row in came[::-1]:
        j = row[j]
        tags.append(j)
    st.opening(part, L, [k0 + j for j in tags[::-1]], mat, depth=depth, inside=inside)


def dense(pts, step):
    """A closed outline with points at least every 'step'."""
    out = []
    for a, b in zip(pts, pts[1:] + pts[:1]):
        k = max(1, int(math.ceil(math.dist(a, b) / step)))
        out += [(lerp(a[0], b[0], i / k), lerp(a[1], b[1], i / k)) for i in range(k)]
    return np.array(out)



def clamp(st, L, d=.004):
    """A drawn outline kept d inside its cells."""
    B_ = st.inset(st.P, d)
    out_ = []
    def inside(q):
        n = False
        for a, b in zip(B_, np.roll(B_, -1, 0)):
            if (a[1] > q[1]) != (b[1] > q[1]) and q[0] < (b[0] - a[0]) * (q[1] - a[1]) / (b[1] - a[1]) + a[0]:
                n = not n
        return n
    moved = 0.0
    for q in np.asarray(L, float):
        if not inside(q):
            best = None
            for a, b in zip(B_, np.roll(B_, -1, 0)):
                u = b - a
                t = max(0.0, min(1.0, float(np.dot(q - a, u) / max(1e-12, np.dot(u, u)))))
                p = a + u * t
                e = float(np.linalg.norm(p - q))
                if best is None or e < best[0]:
                    best = (e, p)
            moved = max(moved, best[0])
            q = best[1]
        if not out_ or np.linalg.norm(out_[-1] - q) > 1.5e-3:
            out_.append(q)
    if np.linalg.norm(out_[0] - out_[-1]) < 1.5e-3:
        out_.pop()
    print("OUTLINE moved in by up to %.1f mm" % (moved * 1000))
    return np.array(out_)


def soft(pts, radii, step=.04, n=4):
    """A closed outline with rounded corners, points at least every 'step'."""
    return dense([(p.x, p.y) for p in sk.round_poly(list(pts), radii if isinstance(radii, (list, tuple)) else [radii] * len(pts), n)], step)


# ---- body -----------------------------------------------------------------------------------------------------------------
def body_back(fi):
    _v, t, r, c, _s = F[fi]
    return "CarPaint" if t == "ring" and not (CI["HR"] <= c < CI["B1"]) else "Interior"


def no_back(fi):
    _v, t, r, c, _s = F[fi]
    return t == "ring" and (CI["DF"] <= c < CI["DR"]) and r < R_LI


B = Part()
OPEN = [fi for z in ("glass_front", "quarter_L", "quarter_R", "taillamp_L", "taillamp_R", "headlamp_L", "headlamp_R") for fi in ZONES[z]]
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
fit.absorb(INF, _bf)
fit.absorb(INR, _br)

# behind the gap between the door and the body: without it the sky shows through
post = [(G[r][CI["DR"]], (G[r][CI["DR"] + 1] - G[r][CI["DR"] - 1]).normalized()) for r in range(R_LI, NR)] + [(W[r][CI["DR"] - CI["WB"]], (W[r][CI["DR"] + 1 - CI["WB"]] - W[r][CI["DR"] - 1 - CI["WB"]]).normalized()) for r in range(1, SK)]
for sx in (1, -1):
    for out_ in (True, False):
        rows_ = []
        for i, (p, along_) in enumerate(post):
            a, b = post[max(0, i - 1)][0], post[min(len(post) - 1, i + 1)][0]
            n = along_.cross(b - a).normalized()
            q = [p + along_ * d - n * (.024 if out_ else .040) for d in (-.034, .030)]
            rows_.append([B.vert((sx * v.x, v.y, v.z)) for v in q])
        for a, b in zip(rows_, rows_[1:]):
            q = [a[0], a[1], b[1], b[0]]
            B.face(q if (sx > 0) == out_ else q[::-1], "LampDark" if out_ else "Interior", None, not out_)

# behind the gaps between two panels, where no flange of the body's reaches: beside and under the hatch, over the rear bumper, before the bonnet
runs = [([(G[r][CI["LI"]], G[r][CI["LI"] + 1] - G[r][CI["LI"] - 1]) for r in range(R_FL, LAST + 1)], .012, .016, Vector((0, 1, .2))),
        ([(G[R_FL][c], G[R_FL + 1][c] - G[R_FL - 1][c]) for c in range(CI["B1"], NC)], .018, .017, Vector((.4, 1, 0))),
        ([(G[LAST][c], T[1][c] - G[LAST - 1][c]) for c in range(0, NX + 1)], .018, .017, Vector((0, -.6, .8))),
        ([(G[R_HB][c], G[R_HB + 1][c] - G[R_HB - 1][c]) for c in range(NX, CI["A0"] + 1)], .012, .016, Vector((.5, -.6, .4)))]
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
            o_ = Vector((sx * out_w.x, out_w.y, out_w.z))
            B.face(q if m.dot(o_) > 0 else q[::-1], "LampDark", None, False)

# ---- windscreen, the pointed side window ----------------------------------------------------------------------------------
glass = {}
foot, head = T[CI["WB"] - NX][0], T[CI["WT"] - NX][0]
P = Part()
row_ = [(p.x, p.dot((head - foot).normalized())) for p in T[CI["WB"] - NX]]
foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
skin.window(ZONES["glass_front"], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .045, lambda q: "Trim" if q[1] < foot_b(q[0]) + .03 else "CarPaint", .015, .0042, band=.026, n=8, rows=4)
glass["body_glass_front"] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = Vector((-.50, 0, .866)).normalized()                       # the side windows' tumblehome


def quarter(Q, P):
    st = seat(left(ZONES["quarter_L"]), skin.on_plane((0, 1, 0), LEAN))
    belt = lambda y: float(np.interp(y, [.6, .95, 1.175, 1.30, 1.36], [on_side(a, b)[0].dot(LEAN) for a, b in ((.612, .958), (.950, .986), (1.175, 1.030), (1.300, 1.088), (1.362, 1.152))]))
    pts = [(.612, .958), (.950, .986), (1.175, 1.030), (1.300, 1.088), (1.362, 1.152), (1.285, 1.202), (1.075, 1.256), (.850, 1.284), (.668, 1.290)]
    flat_ = []
    for y, z in pts:
        p, _n = on_side(y, z)
        flat_.append((y, p.dot(LEAN)))
    L = clamp(st, soft(flat_, [.014, .3, .3, .05, .020, .12, .3, .3, .014], .05), .003)
    drawn(st, Q, L, lambda q: "Trim" if q[0] < .665 or q[0] < 1.35 and q[1] < belt(q[0]) + .016 else "CarPaint", .007, inside="Interior")
    st.bead(Q, L, .015, .0036, "Trim")
    st.ladder(P, st.inset(L, .012), 8, 3, "Glass", lambda q, e, x, f: -.0016, exact=True)


Q, P = Part(), Part()
quarter(Q, P)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
glass["body_glass_quarter_L"] = (P, lambda p: (p.y, p.z))
glass["body_glass_quarter_R"] = (fit.mirror(Part, P), lambda p: (p.y, p.z))
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "Brake", "TurnRear", "Reverse")}

# ---- head lamps: the wing's opening; the unit itself is a panel of its own ---------------------------------------------------
HN = Vector((.56, -.60, .57)).normalized()                       # the lamp's face looks this way
HU = Vector((.30, .60, .22))
HU = (HU - HN * HU.dot(HN)).normalized()                         # along it, from its front end to its rear
HW_ = HN.cross(HU)
HW_ = HW_ if HW_.z > 0 else -HW_
GO = Vector((-.40, .84, -.36)).normalized()                      # into it
LOOK = Vector((.06, -.98, .16)).normalized()                     # where its lights look
st = seat(left(ZONES["headlamp_L"]), skin.on_plane(HU, HW_))
LOW = [(.448, -1.83, .548), (.560, -1.77, .580), (.660, -1.68, .614), (.725, -1.58, .648), (.748, -1.45, .680), (.750, -1.34, .708), (.738, -1.24, .752)]
UP = [(.722, -1.245, .772), (.722, -1.30, .770), (.690, -1.45, .765), (.632, -1.58, .742), (.560, -1.68, .690), (.490, -1.77, .640), (.436, -1.83, .598)]
L = [(Vector(p).dot(HU), Vector(p).dot(HW_) + d) for ps, d in ((LOW, -.016), (UP, .012)) for p in ps]
L = clamp(st, soft(L, [.012, .2, .2, .2, .2, .2, .006, .006, .2, .2, .2, .2, .2, .012], .035, 3), .0045)
Q, H, L_ = Part(), Part(), Part()
drawn(st, Q, L, "CarPaint", .014)
st.wall(Q, L, GO, [(.0, .012), (.004, .110)], "LampDark")        # the pot the lamp stands in, there when the lamp is gone
st.ladder(Q, st.inset(L, .003), 5, 2, "LampDark", lambda q, e, x, f: .110, go=GO)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
st.bead(H, st.inset(L, .0010), .0050, .0016, "LampDark", sink=.006)
st.wall(H, st.inset(L, .0040), GO, [(.0, .002), (.003, .024), (.007, .088)], "LampBlack")
NH = st.inset(L, .0050)
st.ladder(H, st.inset(L, .0044), 10, [0, .33, .67, 1], "lamp", lambda q, e, x, f: .090, go=GO, close=False, uv=lambda a, f: ATLAS.uv("lamp", a, f))
st.ladder(L_, NH, 12, [0, .12, .38, .64, .88, 1], "GlassLamp", lambda q, e, x, f: -.0012 + .0036 * sm(e / .016), exact=True)
k = len(H.f)                                                     # the housing from behind
st.ladder(H, st.inset(L, .005), 5, 2, "PanelCavity", lambda q, e, x, f: .100, go=GO, close=False)
for i in range(k, len(H.f)):
    H.f[i].reverse()
bk = [H.vert(st.lift(q)[0] + GO * .010) for q in st.inset(L, .003)]
b2 = [H.vert(st.lift(q)[0] + GO * .100) for q in st.inset(L, .005)]
for i in range(len(bk)):
    j = (i + 1) % len(bk)
    st.face(H, [bk[j], bk[i], b2[i], b2[j]], "PanelCavity", None, False)
g, g2, g3 = Geo(), Geo(), Geo()
for x, z, r, deep, to in ((.502, .606, .0225, .028, g3), (.580, .643, .0350, .040, g2), (.668, .690, .0400, .046, g2)):       # the indicator inside, two bowls beside it
    p, _n = hit((x, -4, z), (0, 1, 0))
    p = p + GO * deep
    g.lathe([(.000, r + .0008), (.0055, r + .0036), (.0070, r + .0012), (.002, r - .003), (-.012, r * .86), (-.022, r * .60), (-.028, r * .30), (-.024, r * .26)],
            ["LampSilver"] * 6 + ["LampBezel"], p, LOOK, 20)
    g.dome(p - LOOK * .026, LOOK, r * .30, r * .36, "LampLens" if to is g2 else "LensAmber", 12, 3)
    to.dome(p + LOOK * .0085, LOOK, r + .0028, r * .10, "LampShell", 18, 3)
H.geo(g)
RIGP["Headlight"].geo(g2)
RIGP["TurnFront"].geo(g3)

# ---- tail lamps: one unit, high on the pillar beside the hatch ------------------------------------------------------------------
BED = .0062


def tail_lamp(home):
    a, b, c, d = Vector((.714, 1.538, .861)), Vector((.502, 1.810, .780)), Vector((.600, 1.450, 1.105)), Vector((.690, 1.400, 1.010))
    TU = (b - a).normalized()
    TN = TU.cross(c - (a + b) / 2).normalized()
    TN = TN if TN.x + TN.y > 0 else -TN
    TV = TN.cross(TU)
    TV = TV if TV.z > 0 else -TV
    st = seat(left(ZONES["taillamp_L"]), skin.on_plane(TU, TV))
    pts = [(.714, 1.538, .861), (.625, 1.720, .812), (.503, 1.812, .782), (.520, 1.700, .905), (.556, 1.560, 1.050), (.578, 1.486, 1.118), (.604, 1.446, 1.118), (.655, 1.412, 1.055), (.700, 1.460, .950)]
    L = clamp(st, soft([(Vector(p).dot(TU), Vector(p).dot(TV)) for p in pts], [.022, .3, .016, .3, .3, .010, .012, .12, .3], .035), .0040)
    drawn(st, home, L, "CarPaint", .012)
    st.bead(home, L, .0048, .0014, "LampDark", sink=.006)
    NT, NI = st.inset(L, .0040), st.inset(L, .0054)
    st.ladder(home, L, 7, 4, "LampDark", lambda q, e, x, f: -BED - .0110)
    pane = Part()
    st.ladder(pane, NT, 9, [0, .12, .38, .64, .88, 1], "GlassTail", lambda q, e, x, f: -.0014 + .0045 * sm(e / .020), exact=True)
    st.ring(home, [(NT, -.0040), (NI, -BED)], "TailWall", smooth=False)
    a0, a1, b0, b1 = NI[:, 0].min(), NI[:, 0].max(), NI[:, 1].min(), NI[:, 1].max()
    # the fields run level on the car: the picture's height is the place's own height
    zs = [st.lift(q)[0].z for q in NI]
    z0, z1 = min(zs), max(zs)
    place = lambda qs: [ATLAS.uv("cooler", (q[0] - a0) / (a1 - a0), min(1, max(0, (q[1] - b0) / (b1 - b0)))) for q in qs]
    bed = lambda q, e, x, f: -BED
    st.ladder(home, NI, 9, 8, "Trim", bed, exact=True, close=False, face_uv=place)

    def part_of(t0, t1):
        poly = [tuple(q) for q in NI]
        for at, sign in ((lerp(b0, b1, t0), 1), (lerp(b0, b1, t1), -1)):
            out_ = []
            for p, q in zip(poly, poly[1:] + poly[:1]):
                dp, dq = sign * (p[1] - at), sign * (q[1] - at)
                if dp >= 0:
                    out_.append(p)
                if dp * dq < 0:
                    k_ = dp / (dp - dq)
                    out_.append((lerp(p[0], q[0], k_), lerp(p[1], q[1], k_)))
            poly = out_
        return np.array([p for i, p in enumerate(poly) if math.dist(p, poly[i - 1]) > 4e-4])
    for nm_, (t0, t1), rows_ in (("Brake", T_STOP, 5), ("TurnRear", T_TURN, 2), ("Reverse", T_CLEAR, 2)):
        st.ladder(RIGP[nm_], part_of(t0, t1), 9, rows_, "LampShell", lambda q, e, x, f: -BED + .0040, exact=True, close=False)
    k = Part()                                                   # the housing seen from inside the car's tail once the hatch is gone
    st.ladder(k, st.inset(L, .002), 6, 1, "PanelCavity", lambda q, e, x, f: -BED - .020, close=False)
    for q in k.f:
        q.reverse()
    k.n = [None] * len(k.f)
    fit.absorb(INR, k)
    fit.absorb(INR, fit.mirror(Part, k))
    print("TAIL LAMP %.3f across, %.3f high" % (a1 - a0, b1 - b0))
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
LIP_F, LIP_R = Part(), Part()                                     # the arches' edges on the bumpers: they come off with them
for ax, c0, cm, c1, row in S.ARCH:
    r1 = RI[row]
    edge = [G[r][c0] for r in range(0, r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
    for sx in (1, -1):
        m = [Vector((sx * p.x, p.y, p.z)) for p in edge]
        m1 = [Vector((sx * (p.x - .022), p.y, p.z)) for p in edge]
        m2 = [Vector((sx * XW, ax + (p.y - ax) * 1.02, ZC + (p.z - ZC) * 1.02)) for p in edge]
        for i in range(len(edge) - 1):
            own = LIP_F if ax < 0 and i < r1 else LIP_R if ax > 0 and i >= len(edge) - 1 - r1 else B
            c_ = (m[i] + m[i + 1]) / 2
            look = Vector((0, ax - c_.y, ZC - c_.z))
            look = look if look.length > 1e-3 else Vector((0, ax - c_.y, 0))
            look_face(own, [m[i], m[i + 1], m1[i + 1], m1[i]], "CarPaint", look)
            look_face(B, [m1[i], m1[i + 1], m2[i + 1], m2[i]], "LampDark", look, True)
            I_ = INF if ax < 0 else INR
            look_face(I_, [m1[i], m1[i + 1], m2[i + 1], m2[i]], "Underbody", -look)
            for flip in (False, True):
                J_ = B if not flip else I_
                tri = [m2[i], m2[i + 1], Vector((sx * XW, ax, ZC - .06))]
                n = (tri[1] - tri[0]).cross(tri[2] - tri[0])
                if (n.x * sx < 0) != flip:
                    tri.reverse()
                J_.face([J_.vert(p) for p in tri], "LampDark" if not flip else "Underbody", None, False)


# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ---------------------------------------
_nose, _tail = S.across("ar"), S.across("ar", False)
nose = lambda x: _nose(abs(x))
tail = lambda x: _tail(abs(x))

Z_BAY, X_BAY, Y_RAD, Y_FW = .270, .490, -1.660, -.985
g = Geo()
for sx in (1, -1):                                               # the bay's sides, strut towers
    rows = []
    for c in thin(range(NX, CI["HR"] + 1), 8):
        e = G[LAST][c]
        y = max(e.y, Y_RAD)
        xb = min(X_BAY, e.x - .020)
        rows.append([Vector((sx * x, y_, z)) for x, y_, z in ((e.x + .012, e.y, e.z - .016), (e.x - .016, max(e.y, -1.65), e.z - .026), (xb, y, min(.70, e.z - .07)), (xb, y, Z_BAY))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
    zs = .800
    g.cyl((sx * .435, AXF, .60), (sx * .435, AXF, zs), .090, "CarPaint", 10, r1=.080, caps=False)
    g.cyl((sx * .435, AXF, zs - .004), (sx * .435, AXF, zs + .004), .076, "BeamSteel", 10)
g.bar((-.435, AXF, .812), (.435, AXF, .812), .030, .022, "BeamSteel")
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-w, -w / 2, 0, w / 2, w)] for w, y, z in ((.60, .04, .868), (.512, 0, .74), (.512, 0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 2, 4, 6, 8)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, max(p.y + .02, Y_FW - .04), .868)) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam0 = thin(both_row(lambda c, s: Vector((s * G[LAST][c].x, G[LAST][c].y + .024, G[LAST][c].z - .018)), 0, NX), 9)
slam1 = [Vector((p.x, Y_RAD, .632)) for p in slam0]
sheet(g, [slam0, slam1, [Vector((p.x, p.y, .580)) for p in slam1]], "CarPaint", (0, .5, 1))
for s in (1, -1):                                                # radiator frame, legs, crush cans
    lo, hi = sorted((s * .410, s * .500))
    g.box((lo, Y_RAD - .016, .215), (hi, Y_RAD + .012, .590), "CarPaint")
    lo, hi = sorted((s * .400, s * .480))
    g.box((lo, Y_RAD + .010, .375), (hi, -1.400, .485), "CarPaint")
    g.box((lo + .005, nose(.44) + .130, .414), (hi - .005, Y_RAD - .016, .496), "EngineMetal")
g.box((-.500, Y_RAD - .030, .200), (.500, Y_RAD + .020, .248), "Chassis")
fs = g.sweep([Vector((x, nose(x) + .120, .455)) for x in np.linspace(-.560, .560, 9)], [(0.022, 0.046), (0.004, 0.012), (0.004, -0.012), (0.022, -0.046), (-0.018, -0.046), (-0.018, 0.046)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
INF.geo(g)
for s in (1, -1):                                                # radiator from the front, the fans from the engine's side
    a, b = sorted((0.0, s * .410))
    picture(INF, "rad", [(a, Y_RAD, .250), (b, Y_RAD, .250), (b, Y_RAD, .600), (a, Y_RAD, .600)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .262), (a, Y_RAD + .045, .262), (a, Y_RAD + .045, .600), (b, Y_RAD + .045, .600)], s < 0)
g = Geo()                                                        # a turbo four across: block, red cover, header, intercooler pipe, air box, battery
g.box((-.400, Y_RAD + .030, .600), (.400, Y_RAD + .050, .628), "EngineBlock")
ze = .742
g.box((-.250, -1.470, .300), (.250, -1.110, ze - .110), "EngineBlock")
g.box((-.240, -1.400, ze - .110), (.240, -1.170, ze - .004), "EngineCoverRed")
for k in range(4):
    x = -.180 + .120 * k
    g.bar((x, -1.400, ze - .080), (x, -1.485, ze - .130), .036, .032, "EngineHeader")
g.box((-.215, -1.515, ze - .165), (.215, -1.475, ze - .115), "EngineHeader")
g.cyl((.260, -1.520, ze - .165), (.350, -1.520, ze - .165), .070, "EngineBright", 10)
g.tube([(.355, -1.520, ze - .130), (.400, -1.560, ze - .110), (.10, -1.580, ze - .125), (-.30, -1.570, ze - .110), (-.330, -1.30, ze - .040), (-.240, -1.120, ze - .020)], .030, "EngineMetal", 6)
g.cyl((-.200, -1.110, ze - .010), (.200, -1.110, ze - .010), .044, "EngineBright", 8)
g.box((.290, -1.420, .420), (.400, -1.230, .640), "Battery")
g.box((-.400, -1.480, .470), (-.280, -1.340, .620), "EnginePlastic")
INF.geo(g)
picture(INF, "cover", [(-.230, -1.395, ze), (.230, -1.395, ze), (.230, -1.175, ze), (-.230, -1.175, ze)])

# ---- behind the rear bumper and under the hatch
Z_BOOT, XB, Y_B0, Y_B1 = .480, .480, 1.240, 1.770
bg = Geo()
for sx in (1, -1):                                               # the hatch's frame on the body: along the window's side, round the lamp, down to the ledge
    rim_ = [T[j][NX] for j in range(C_BT - NX, CI["LI"] - NX + 1)] + [G[r][CI["LI"]] + Vector((-.012, -.030, 0)) for r in (R_HH, R_HB + 3, R_HB, R_FL)]
    rows = []
    for p in rim_:
        rows.append([Vector((sx * (p.x + .006), p.y - .014, p.z - .008)), Vector((sx * (p.x - .030), p.y - .032, p.z - .016)), Vector((sx * min(p.x - .040, .53), min(p.y - .080, Y_B1 - .01), p.z - .022))])
    sheet(bg, rows, "CarPaint", lambda c, sx=sx: Vector((-sx * .5, 1, .1)), other="BootLiner")
    sheet(bg, [[Vector((sx * x, y, z)) for y in (Y_B0, 1.50, Y_B1)] for x, z in ((.530, .900), (XB, .74), (XB, Z_BOOT))], "BootLiner", (-sx, 0, .3), other="CarPaint")
sill = [G[R_FL][c] for c in (CI["LI"], CI["RC"], CI["R1"], CI["R0"])]
sill = sill + [Vector((-p.x, p.y, p.z)) for p in sill[-2::-1]]
sheet(bg, [[p + Vector((0, -.006, -.012)) for p in sill], [Vector((p.x, p.y - .050, p.z - .006)) for p in sill], [Vector((max(-XB, min(XB, p.x)), Y_B1 - .01, Z_BOOT)) for p in sill]], "BootLiner", (0, -1, .6), other="CarPaint")
bg.box((-XB, Y_B0, Z_BOOT - .006), (XB, Y_B1, Z_BOOT), "BootLiner")
sheet(bg, [[Vector((x, tail(x) - .150, z)) for x in np.linspace(-.640, .640, 9)] for z in (.330, .580)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    ye = tail(.64) - .150
    sheet(bg, [[Vector((s * .640, y, z)) for y in (ye, AXR + RA + .02)] for z in (.330, .580)], "CarPaint", (s, 0, 0))
    lo, hi = sorted((s * .420, s * .520))
    bg.box((lo, tail(.5) - .150, .430), (hi, tail(.5) - .085, .540), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .068, .480)) for x in np.linspace(.600, -.600, 9)], [(.022, .052), (.004, .012), (.004, -.012), (.022, -.052), (-.018, -.052), (-.018, .052)], "BeamSteel", up=(0, 0, 1))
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
for s in (1, -1):                                                # the black mesh behind the head lamps, let into the bonnet's corner; pins
    IN_ = [(.560, -1.545), (.500, -1.470), (.490, -1.360), (.535, -1.215)]
    OUT_ = [(.588, -1.545), (.640, -1.455), (.668, -1.340), (.682, -1.225)]
    rim_ = IN_ + OUT_[::-1]
    mid = Vector((sum(p[0] for p in rim_) / 8, sum(p[1] for p in rim_) / 8))
    small = [(lerp(x, mid.x, .13), lerp(y, mid.y, .09)) for x, y in rim_]
    for i in range(3):                                           # in five steps across, so the bonnet's crease does not come through
        a, b, c, d = small[i], small[i + 1], small[6 - i], small[7 - i]
        for j in range(5):
            q = [(lerp(a[0], d[0], j / 5), lerp(a[1], d[1], j / 5)), (lerp(b[0], c[0], j / 5), lerp(b[1], c[1], j / 5)), (lerp(b[0], c[0], (j + 1) / 5), lerp(b[1], c[1], (j + 1) / 5)), (lerp(a[0], d[0], (j + 1) / 5), lerp(a[1], d[1], (j + 1) / 5))]
            look_face(P, [p + n * .0030 for p, n in (on_hood(s * x, y) for x, y in q)], "LampDark", Vector((0, 0, 1)))
    for (a, b, c, d) in zip(small, small[1:] + small[:1], rim_[1:] + rim_[:1], rim_):       # its frame falls in from the paint
        q = [on_hood(s * x, y) for x, y in (a, b, c, d)]
        look_face(P, [q[0][0] + q[0][1] * .0028, q[1][0] + q[1][1] * .0028, q[2][0] + q[2][1] * .0065, q[3][0] + q[3][1] * .0065], "Trim", Vector((0, 0, 1)))
        out_ = [on_hood(s * lerp(x, mid.x, -.03), lerp(y, mid.y, -.02)) for x, y in (d, c)]
        look_face(P, [q[3][0] + q[3][1] * .0065, q[2][0] + q[2][1] * .0065, out_[1][0] + out_[1][1] * .0004, out_[0][0] + out_[0][1] * .0004], "Trim", Vector((0, 0, 1)))
    p, n = on_hood(s * .40, -1.735)
    g = Geo()
    g.lathe([(.0005, .021), (.004, .019), (.0045, .008), (.012, .007), (.013, .0)], ["Trim", "Trim", "BeamSteel", "BeamSteel"], p, n, 12)
    P.geo(g)
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")


# front bumper: under the grille a second mouth, a duct with a round lamp in each corner, the splitter
def mesh_uv(qs):
    """The honeycomb, a little coarser than the tile's own size."""
    return ATLAS.mesh_uv([(q[0] * .72, q[1] * .72) for q in qs])


ZF = ZONES["bumper_front"]
C_MO = CI["L0"] - 1
mouth = [fi for fi in ZF if R_LI <= cell(fi)[0] < R_LT and cell(fi)[1] < C_MO]
ducts = [fi for fi in ZF if R_LI <= cell(fi)[0] < R_LT and CI["L0"] <= cell(fi)[1] < CI["SD"]]
gone = set(mouth) | set(ducts)
P, GR = Part(), Part()
with skin.holes(mouth + ducts + ZONES["grille"]):
    skin.skin_part(P, [fi for fi in ZF if fi not in gone], paint, back="PanelCavity", flange=.010, wall_mat="LampDark")
st = seat(ZONES["grille"], whole)
LG = clamp(st, soft([(-.312, .372), (.312, .372), (.468, .430), (.446, .498), (.356, .590), (-.356, .590), (-.446, .498), (-.468, .430)], [.050, .050, .030, .060, .060, .060, .060, .030], .06), .0045)
drawn(st, P, LG, "CarPaint", .026)
st.ring(GR, [(st.inset(LG, .0012), -.0045), (st.inset(LG, .0100), -.0075), (st.inset(LG, .0125), -.0260)], "Gloss", smooth=False)
st.ladder(GR, st.inset(LG, .0110), 14, 3, "LampMesh", lambda q, e, x, f: -.0180, close=False, face_uv=mesh_uv, exact=True)
st.ladder(GR, st.inset(LG, .0014), 10, 2, "LampDark", lambda q, e, x, f: -.0620, close=False, exact=True)
st.ring(GR, [(st.inset(LG, .0014), -.0080), (st.inset(LG, .0014), -.0620)], "LampDark", smooth=False)
k = Part()
for fi in ZONES["grille"]:
    k.face([k.vert(V[v] + BACK * .070) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(GR, k.coarse(.15))
GR.build("body_panel_grille", body)

st = seat(mouth, whole)
L = clamp(st, soft([(-.425, .172), (.425, .172), (.372, .282), (-.372, .282)], .020, .06), .004)
drawn(st, P, L, "CarPaint", .022)
st.ring(P, [(st.inset(L, .0010), -.0060), (st.inset(L, .0070), -.0090), (st.inset(L, .0090), -.0240)], "TrimGrey", smooth=False)
st.ladder(P, st.inset(L, .0080), 12, 2, "LampMesh", lambda q, e, x, f: -.0180, close=False, face_uv=mesh_uv, exact=True)
st.ring(P, [(st.inset(L, .0010), -.0200), (st.inset(L, .0030), -.0640)], "LampDark", smooth=False)
st.ladder(P, st.inset(L, .0020), 10, 2, "LampDark", lambda q, e, x, f: -.0620, close=False, exact=True)


def duct(Q):
    st = seat(left(ducts), whole)
    pts = [(.520, .176), (.775, .176), (.772, .262), (.722, .284), (.640, .278)]
    L = clamp(st, soft(pts, [.014, .020, .020, .030, .030], .05), .0045)
    drawn(st, Q, L, "CarPaint", .018)
    st.ring(Q, [(st.inset(L, .0010), -.0050), (st.inset(L, .0060), -.0080), (st.inset(L, .0100), -.0420)], "TrimGrey", smooth=False)
    st.ladder(Q, st.inset(L, .0090), 6, 2, "LampDark", lambda q, e, x, f: -.0420, close=False, exact=True)
    g, gl = Geo(), Geo()
    p, _n = hit((.698, -4, .226), (0, 1, 0))
    look, r = Vector((.10, -.995, 0)).normalized(), .0360
    p = p + Vector((-.010, .026, 0))
    g.lathe([(-.030, r + .0065), (.004, r + .0060), (.006, r + .0030), (.001, r), (-.012, r * .85), (-.022, r * .5), (-.024, .0)], ["TrimGrey", "TrimGrey", "TrimGrey", "LampSilver", "LampSilver", "LampSilver"], p, look, 18)
    gl.dome(p + look * .002, look, r - .0005, r * .22, "GlassLamp", 18, 3)
    g2_ = Geo()
    g2_.dome(p + look * .0046, look, r - .0005, r * .22, "LampShell", 18, 3)
    RIGP["Headlight"].geo(g2_)
    Q.geo(g)
    for s_, z in ((0, .206), (1, .240)):                          # two blades beside the lamp
        a, b = hit((.560 + .035 * s_, -4, z), (0, 1, 0))[0], hit((.648, -4, z), (0, 1, 0))[0]
        g3_ = Geo()
        g3_.bar(a + Vector((0, .020, 0)), b + Vector((-.004, .024, 0)), .022, .006, "TrimGrey", (0, 0, 1))
        Q.geo(g3_)
    FOG.geo(gl)


FOG = Part()
Q = Part()
duct(Q)
fit.absorb(P, Q)
fit.absorb(P, fit.mirror(Part, Q))
fit.absorb(P, FOG)
fit.absorb(P, fit.mirror(Part, FOG))
k = Part()                                                       # the backs of the openings
for fi in mouth + ducts:
    k.face([k.vert(V[v] - skin.CN[(fi, v)] * .068) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.2))
fit.absorb(P, LIP_F)
g = Geo()                                                        # the splitter's underside goes with it
tray(g, G[0], -2.00, AXF - RA)
P.geo(g)
P.build("body_panel_bumper_front", body)

# rear bumper: the black diffuser with its fins, the exhaust's round opening, two reflectors
P = Part()
skin.skin_part(P, ZONES["bumper_rear"], paint, back="PanelCavity", wall_mat="LampDark")
fit.absorb(P, LIP_R)
g = Geo()
for s in (1, -1):
    for x in (.115, .235, .440):
        ps = [hit((s * x, 4, z), (0, -1, 0))[0] for z in (.200, .250, .300, .345)]
        prof = [(p.y - .010, p.z) for p in ps] + [(ps[3].y + .004, .345), (ps[2].y + .022, .285), (ps[1].y + .026, .225), (ps[0].y + .020, .192)]
        g.prism(prof, "TrimGrey", (s * x - .004, 0, 0), (0, 1, 0), (0, 0, 1), .008)
    for i in range(3):                                           # the reflectors in the corners
        q = [hit((x, 4, z), (0, -1, 0)) for x, z in ((s * (.585 + .055 * i), .384 + .004 * i), (s * (.640 + .055 * i), .388 + .004 * i), (s * (.640 + .055 * i), .434), (s * (.585 + .055 * i), .434))]
        look_face(P, [p + n * .003 for p, n in q], "Reflector", q[0][1])
EX = -.330
p, n = hit((EX, 4, .262), (0, -1, 0))
g.lathe([(.001, .088), (.010, .084), (.010, .066), (-.004, .063), (-.004, 0)], ["TrimGrey", "TrimGrey", "TrimGrey", "LampDark"], p, n, 20)
P.geo(g)
P.build("body_panel_bumper_rear", body)

# ---- the hatch, its window, the lip that carries the roof on -------------------------------------------------------------------
P, RG = Part(), Part()
with skin.holes(ZONES["glass_rear"]):
    skin.skin_part(P, ZONES["boot"], paint, back="PanelCavity", wall_mat="LampDark")
foot, head = T[CI["RC"] - NX][0], T[C_GL - NX][0]
skin.window(ZONES["glass_rear"], P, RG, skin.on_plane((1, 0, 0), head - foot), .0045, .075, "Gloss", .0070, .0022, band=.030, n=10, rows=5)
g = Geo()
secs = []
for i in range(NX + 1):
    k = i / NX
    a = T[CI["B1"] - NX][i]
    b = (T[C_GL - NX][i] if i < NX - 1 else T[CI["FB"] - NX][i]).copy()
    ye = 1.560 - .030 * k ** 4
    z = lambda y: a.z + .0015 - (y - a.y) * .150
    top_ = [Vector((a.x * (1 - .010 * f), lerp(a.y - .004, ye, f), z(lerp(a.y - .004, ye, f)))) for f in (0, .35, .70, .97, 1)]
    top_[-1].z -= .006
    end = top_[-1]
    n_ = Vector((0, .010, .004))
    secs.append((top_, [end + Vector((0, -.004, -.018)), end.lerp(b, .55) + Vector((0, -.006, -.016)), b + n_]))
for s in (1, -1):
    m_ = lambda p: Vector((s * p.x, p.y, p.z))
    g.grid([[m_(p) for p in t] for t, _l in secs], "CarPaint", (0, .2, 1))
    g.grid([[m_(p) for p in [t[-1]] + l] for t, l in secs], "CarPaint", (0, .5, -1))
    t, l = secs[-1]
    g.poly([m_(p) for p in t + l], "CarPaint", (s, 0, 0))
g.shade(35)
P.geo(g)
p, n = hit((0, 4, .800), (0, -1, 0))                             # the latch's black cup
g = Geo()
g.lathe([(-.004, .024), (.005, .023), (.007, .019), (.002, .013), (-.002, .0)], ["Gloss", "Gloss", "Trim", "LampDark"], p, n, 14)
P.geo(g)
P.build("body_panel_boot", body)
RG.build("body_panel_boot_glass", body, lambda p: (p.x, p.z * 1.4))

# the wing: one black band that rises from the lamps on both sides and turns over into the blade; a second blade and two fins under it
g = Geo()
ST = [(.556, (1.560, 1.128), (1.735, 1.098)), (.578, (1.578, 1.205), (1.790, 1.170)), (.586, (1.604, 1.290), (1.846, 1.285)), (.581, (1.618, 1.328), (1.862, 1.350)), (.562, (1.628, 1.352), (1.870, 1.382)),
      (.530, (1.634, 1.365), (1.875, 1.398)), (.480, (1.637, 1.370), (1.878, 1.404)), (.24, (1.640, 1.374), (1.880, 1.408)), (0, (1.640, 1.375), (1.880, 1.409))]
ST = [(-x, a, b) for x, a, b in ST] + [(x, a, b) for x, a, b in ST[-2::-1]]
at_ = lambda i, f: Vector((ST[i][0], lerp(ST[i][1][0], ST[i][2][0], f), lerp(ST[i][1][1], ST[i][2][1], f) - .010 * 4 * f * (1 - f)))
out_, in_ = [], []
for i in range(len(ST)):
    ps = [at_(i, f) for f in (0, .3, .65, 1)]
    way = at_(min(i + 1, len(ST) - 1), .5) - at_(max(i - 1, 0), .5)
    n = (ps[3] - ps[0]).cross(way).normalized()
    n = n if n.dot(Vector((ps[1].x, 0, .5))) > 0 else -n
    out_.append(ps)
    in_.append([p - n * d for p, d in zip(ps, (.004, .014, .012, .004))])
up_ = lambda c: Vector((0, 0, 1))
for i in range(len(ST) - 1):
    m = out_[i][1] - in_[i][1]
    for j in range(3):
        for A, sg in ((out_, 1), (in_, -1)):
            g.grid([[A[i][j], A[i][j + 1]], [A[i + 1][j], A[i + 1][j + 1]]], "Trim", m * sg)
    g.grid([[out_[i][0], in_[i][0]], [out_[i + 1][0], in_[i + 1][0]]], "Trim", (0, -1, 0))
    g.grid([[out_[i][3], in_[i][3]], [out_[i + 1][3], in_[i + 1][3]]], "Trim", (0, 1, 0))
for i in (0, -1):
    g.grid([out_[i], in_[i]], "Trim", (0, 0, -1))
import bmesh
bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
blade_ = [(1.600, 1.226), (1.627, 1.236), (1.690, 1.244), (1.765, 1.262), (1.765, 1.256), (1.690, 1.226), (1.620, 1.216)]
g.prism(blade_, "Trim", (-.578, 0, 0), (0, 1, 0), (0, 0, 1), 1.156)
for s in (1, -1):                                                # the fins between the blades, and the feet down to the hatch
    g.prism([(1.625, 1.232), (1.655, 1.366), (1.810, 1.384), (1.745, 1.250)], "Trim", (s * .215 - .004, 0, 0), (0, 1, 0), (0, 0, 1), .008)
    p, _n = hit((s * .300, 1.640, 3), (0, 0, -1))
    g.prism([(1.560, p.z + .020), (1.612, 1.226), (1.700, 1.232), (1.650, p.z - .004)], "Trim", (s * .300 - .006, 0, 0), (0, 1, 0), (0, 0, 1), .012)
g.shade(35)
Part().geo(g).build("body_panel_boot_spoiler", body)

# ---- doors with their glass -----------------------------------------------------------------------------------------------
for s, sx in (("L", 1), ("R", -1)):
    P = Part()
    with skin.holes(ZONES["doorglass_" + s]):
        skin.skin_part(P, ZONES["door_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
    if s == "L":
        DQ, DG = Part(), Part()
        skin.window(ZONES["doorglass_L"], DQ, DG, skin.on_plane((0, 1, 0), LEAN), .004, .014, "Trim", .013, .0034, turn=16.0, n=9, rows=3)
    fit.absorb(P, DQ if s == "L" else fit.mirror(Part, DQ))
    gl = DG if s == "L" else fit.mirror(Part, DG)
    g = Geo()
    y0, z0 = .335, .800
    q, n = on_side(y0, z0)
    cup = []                                                     # a dark cup in the skin, the pull over it
    for i in range(13):
        a = 2 * math.pi * i / 12
        cup.append([on_side(y0 + .070 * k_ * math.cos(a), z0 + .024 * k_ * math.sin(a))[0] + Vector((.0012, 0, 0)) for k_ in (0.05, 1)])
    g.grid([[Vector((sx * p.x, p.y, p.z)) for p in c] for c in cup], "LampDark", (sx, 0, 0))
    m = Geo()
    m.rbox((q.x + .002, y0 - .098, z0 - .010), (q.x + .020, y0 + .098, z0 + .014), "CarPaint", .007, 2)
    for v in m.bm.verts:
        v.co.x = on_side(v.co.y, v.co.z)[0].x + (v.co.x - q.x) * (1 - .55 * abs((v.co.y - y0) / .098) ** 3)
        v.co.x *= sx
    if sx < 0:
        import bmesh
        bmesh.ops.reverse_faces(m.bm, faces=m.bm.faces[:])
    m.shade(50)
    g.stamp(m)
    m.bm.free()
    P.geo(g)
    g = Geo()                                                    # the door's card inside
    lo, hi = sorted((sx * .800, sx * .765))
    g.box((lo, -.60, .420), (hi, .42, .480), "Dash")
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    gl.build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x + p.y, p.z))
rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# mirrors: a rounded shell on a foot from the door's front corner
g = Geo()
x0, x1, y0, y1, z0, z1 = .815, .960, -.350, -.245, .860, .966
m_ = Geo()
m_.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", .036, 2)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in m_.bm.verts:
    t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
    k = lerp(.60, 1.0, t ** .5)
    v.co.x, v.co.z = cx + (v.co.x - cx) * k, cz + (v.co.z - cz) * k
    v.co.y += .14 * (v.co.x - x0)
m_.shade(50)
g.stamp(m_)
m_.bm.free()
out = [(p.x, p.y) for p in sk.round_poly([(x0 + .012, z0 + .010), (x1 - .012, z0 + .010), (x1 - .012, z1 - .010), (x0 + .012, z1 - .010)], [.026] * 4, 3)]
g.poly([(a, y1 + .0015 + .14 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
g.bar((.765, -.330, .842), (x0 + .040, -.300, .890), .070, .028, "Trim", (0, 0, 1), .010)
cp.side_pair(g, "body_panel_mirror", body)

# ---- small parts on the body: wipers, the scoop on the roof ------------------------------------------------------------------
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.52, -.905), (.10, -.900), blade=.56)
cp.wiper(d, SG, (-.10, -.965), (-.46, -.880), blade=.46)
P = Part().geo(d)
roof = lambda x, y: on_hood(x, y)[0].z
ys = [-.120, -.050, .030, .130, .230, .315]
tops = [1.350, 1.378, 1.398, 1.409, 1.411, 1.406]
hw = .200
sec = []
for y, z in zip(ys, tops):
    f = (y - ys[0]) / (ys[-1] - ys[0])
    w = hw - .012 * f
    r_ = [(w + .022, roof(w + .022, y) - .004), (w + .006, lerp(roof(w, y), z, .60)), (w - .020, z - .004), (w * .5, z), (0, z + .001)]
    sec.append([Vector((-x, y, z_)) for x, z_ in r_] + [Vector((x, y, z_)) for x, z_ in r_[-2::-1]])
g = Geo()
g.grid(sec, "CarPaint", (0, 0, 1))
g.shade(50)
last = sec[-1]
lo_ = [Vector((p.x, p.y + .050, roof(p.x, p.y + .050) - .003)) for p in last]
g.grid([last, lo_], "CarPaint", (0, 1, .6))
fr = sec[0]
inn = [Vector((p.x * .94, p.y + .004, max(roof(p.x * .94, p.y) + .004, p.z - .008))) for p in fr]
g.grid([fr, inn], "Trim", (0, -1, 0))
deep_ = [Vector((p.x, p.y + .070, max(roof(p.x, p.y + .07) + .002, p.z))) for p in inn]
g.grid([inn, deep_], "LampDark", (0, -.2, -1))
g.grid([deep_, [Vector((p.x, p.y, roof(p.x, p.y) - .004)) for p in deep_]], "LampDark", (0, -1, 0))
P.geo(g)
P.build("body_details", body)
d = Geo()                                                        # the tail pipe by itself: the garage changes it
TIP = (EX, hit((EX, 4, .262), (0, -1, 0))[0].y + .040, .262)
cp.exhaust_tip(d, TIP, r=.052, length=.16, N=16)
Part().geo(d).build("body_exhaust", body)
cp.exhaust_mouth(1, TIP, .052, body)

# ---- cabin: two bucket seats, a cage, bare metal behind them ----------------------------------------------------------------
it = Geo()
ZFL, YF, YB, ZS, X0, X1 = .255, -.960, 1.100, .790, .740, .790
Y_A, Y_F1 = AXR - RA - .015, AXF + RA + .024                     # the cabin keeps clear of both wheel wells
it.poly([(-X0, Y_F1, ZFL), (-.505, Y_F1, ZFL), (-.505, YF, ZFL), (.505, YF, ZFL), (.505, Y_F1, ZFL), (X0, Y_F1, ZFL), (X0, Y_A, ZFL), (.506, Y_A, ZFL), (.506, YB, ZFL), (-.506, YB, ZFL), (-.506, Y_A, ZFL), (-X0, Y_A, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * .505, y, ZFL) for y in (YF, Y_F1)], [(s * .505, y, .800) for y in (YF, Y_F1)]], "Interior", (-s, 0, 0))
    it.grid([[(s * x, Y_F1, ZFL) for x in (.505, X1)], [(s * x, Y_F1, .800) for x in (.505, X1)]], "Interior", (0, 1, 0))
    it.grid([[(s * X0, y, ZFL) for y in (-.80, 0, .62)], [(s * X1, y, .345) for y in (-.80, 0, .62)]], "Interior", (-s, 0, 0))
    low_ = [(X0, .60), (X0, Y_A), (.506, Y_A), (.506, YB)]
    it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .730) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
    it.poly([(s * .506, Y_A, .730), (s * X1, Y_A, .730), (s * X1, YB, .730), (s * .506, YB, .730)], "Interior", (0, 0, 1))
    it.poly([(s * X0, .60, .715), (s * X0, Y_A, .730), (s * X1, Y_A, .730), (s * X1, .60, .730)], "Interior", (0, 0, 1))
    it.grid([[(s * .745, y, .720) for y in (.60, Y_A, YB)] + [(s * .640, 1.36, .720)], [(s * .745, y, .935) for y in (.60, Y_A)] + [(s * .720, YB, .98), (s * .600, 1.36, 1.05)]], "Interior", (-s, 0, 0))
it.poly([(-X1, YB, ZFL + .10), (X1, YB, ZFL + .10), (X1, YB, ZS), (-X1, YB, ZS)], "Interior", (0, -1, 0))
it.poly([(-.506, YB, ZFL), (.506, YB, ZFL), (.506, YB, ZFL + .10), (-.506, YB, ZFL + .10)], "Interior", (0, -1, 0))
it.poly([(-.740, YB, ZS), (.740, YB, ZS), (.620, 1.42, ZS), (.480, 1.77, ZS), (-.480, 1.77, ZS), (-.620, 1.42, ZS)], "Interior", (0, 0, 1))
Z_D = .872
cp.dashboard(it, Y_F1, -.430, Z_D, .70, .48, cluster_x=.36)
cp.steering_wheel(it, (.36, -.300, .800), tilt=20.0, r=.170, spokes=3, column=.18)
for s in (1, -1):
    cp.seat(it, s * .36, -.060, .400, w=.50, cushion=.46, back_h=.64, recline=16.0, bolster=.070)
    for dx in (-.075, .075):                                      # the harness
        it.bar((s * .36 + dx, .360, .900), (s * .36 + dx * .6, .270, .490), .045, .006, "Belt", (0, -1, .2))
it.rbox((-.075, -.46, ZFL), (.075, .42, .400), "Dash", .03)
cp.gear_lever(it, 0.0, -.14, .400, h=.22)
it.cyl((.045, -.02, .400), (.045, -.060, .640), .009, "Trim", 6)                                                    # the handbrake stands upright
cp.rearview_mirror(it, (0.0, -.150, 1.195))
CR = .0190
hoop = [(.690, .615, .300), (.690, .610, .900), (.560, .600, 1.240), (.490, .600, 1.318)]
it.tube(hoop + [(-x, y, z) for x, y, z in hoop[::-1]], CR, "Cage", 6)
it.tube([(-.650, .608, .980), (.470, .600, 1.300)], CR, "Cage", 6)
it.tube([(-.690, .610, .840), (.690, .610, .840)], CR, "Cage", 6)
for s in (1, -1):
    it.tube([(s * .548, .600, 1.262), (s * .535, .080, 1.262), (s * .520, -.080, 1.218), (s * .632, -.640, .930), (s * .690, -.740, .300)], CR, "Cage", 6)
    it.tube([(s * .530, .600, 1.285), (s * .530, 1.420, .800)], CR, "Cage", 6)
    it.tube([(s * .705, .600, .380), (s * .690, -.700, .620)], CR, "Cage", 6)                                          # across the door
it.tube([(-.520, -.080, 1.218), (.520, -.080, 1.218)], CR, "Cage", 6)
it.tube([(-.500, .640, 1.240), (.500, 1.400, .815)], CR, "Cage", 6)
it.cyl((.200, .800, ZFL + .070), (-.160, .800, ZFL + .070), .062, "CapRed", 10)                                       # the extinguisher
it.to_object("body_interior", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
zu = .200
tray(u_, G[0], AXF + RA, AXR - RA)
sheet_ = [G[0][c] for c in thin(range(CI["B1"], NC), 7)]
u_.grid([[(s * p.x * .985, p.y - .008, p.z + .010) for p in sheet_] for s in (-1, 1)], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    u_.poly([(-.52, ax - RA, zu), (.52, ax - RA, zu), (.52, ax + RA, zu), (-.52, ax + RA, zu)], "Underbody", (0, 0, -1))
u_.rbox((-.30, -1.42, .135), (.24, -1.05, .195), "Chassis", .03)
u_.cyl((0, -1.05, .165), (0, AXR - .12, .175), .030, "Chassis", 6)
u_.ball((0, AXR, .195), .080, "Chassis", 8, 4)
for s in (1, -1):
    for ax in (AXF, AXR):                                         # driven at both ends
        u_.cyl((s * .08, ax, .200), (s * .70, ax, WR), .022, "Chassis", 8)
        u_.cyl((s * .42, ax + .16, .195), (s * .69, ax, WR - .11), .024, "Chassis", 8)
u_.tube([(.16, -1.05, .155), (.18, -.55, .150), (-.20, .10, .150), (-.20, .90, .150), (-.34, 1.30, .215), (EX, 1.72, .255), (EX, 1.80, .262)], .032, "Exhaust", 6)
Part().geo(u_).build("body_under", body)

# ---- wheels: fifteen thin spokes ----------------------------------------------------------------------------------------------
WW, RIM = .230, .229
af = cw.flange_a(WW)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="TrimGrey", tyre=dict(grooves=0, bulge=.005), valve=False,
             disc=dict(r=.160, a=af - .080, th=.024), caliper=dict(mat="Caliper"),
             face=[dict(kind="spokes", n=15, r0=.046, r1=RIM - .004, a0=af - .044, a1=af - .008, w0=.013, w1=.019, th=.022, mat="Rim", side_mat="Rim", curve=.8),
                   dict(kind="ring", prof=[(af - .064, 0.0), (af - .064, .066), (af - .030, .060), (af - .030, 0.0)], mat="Rim", N=20),
                   dict(kind="cap", r=.026, a=af - .030, h=.007, mat="TrimGrey", shape="flat"),
                   dict(kind="lugs", n=5, r=.044, a=af - .031, mat="BeamSteel", size=.008, h=.010, phase=54.0)])
cw.add_wheels(root, wheel, wheel, .786, .786, AXF, AXR)
for o in root.children_recursive:                                 # the hat and the caliper's bolts to the atlas: one material less
    if o.type == 'MESH':
        for i, m in enumerate(o.data.materials):
            if m.name in ("RimShade", "RimDark"):
                o.data.materials[i] = cp.M["TrimGrey"]

DIAL = (.36, Z_D + .022)                                         # between the dials, and their height (cp.dashboard)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.44)
cg.save(OUT)
