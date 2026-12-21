"""
saloon-80s, a compact four-door saloon of the early eighties, built from nothing:

  blender -b --python gen_saloon_80s.py -- <out .blend>

saloon_80s_shell.py holds the outer skin (cargrid.py's grid); here it is divided into parts. What is this car's own: an upright chrome-framed
grille standing proud of the nose, rectangular head lamps with the amber round the corner, tail lamps pressed in steps against the dirt, grey
bumpers and lower sides, a thin strip along the flanks, louvres at the foot of the rear pillar, disc-faced alloys with fifteen openings.
No badges, no lettering. One texture (saloon-80s.png beside the .blend).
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
import saloon_80s_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from saloon_80s_shell import CI, RI, NX, NR, NC, SK, JS, AXF, AXR, WR, ZC, RA

Geo = cp.Geo
NAME = "saloon-80s"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None


SPLIT = .575                                                      # the share of the head lamp that is clear, the rest amber
STEPS = 5                                                         # the tail lamp's horizontal steps
FIELDS = (.415, .695, .845)                                      # its fields along it, outer end to inner: amber | red | white | red


class Mine(Atlas):
    def save(self, path):
        Part.swatch("Gloss")                                     # only a tuning part wears it; last, so no other colour's square moves
        return Atlas.save(self, path)

    def _tail(self, s, t):
        """The tail lamp's fields: amber, red, the white blocks of the reversing lamp (every other step shifted), red."""
        rib = self._prisms(s * 5.2, t, 10)
        n = np.floor(np.clip(t, 0, .999) * STEPS)
        off = np.where(n % 2 == 0, .016, -.016)
        amber, red, white = (np.array(c) * rib[..., None] for c in ((.78, .150, .008), (.44, .008, .009), (.56, .56, .58)))
        c = self._mix(amber, red, self._step(s, FIELDS[0], .004))
        c = self._mix(c, white, self._band(s, FIELDS[1] + off, FIELDS[2] + off, .003))
        for k in (.20, .56):                                     # the bulbs' light behind the lens
            c = c * (1 + .45 * np.exp(-((s - k) / .09) ** 2 - ((t - .5) / .34) ** 2))[..., None]
        f = (t * STEPS) % 1                                      # each step: shade under its edge
        return c * (1 - .55 * (1 - self._band(f, .10, .92, .08)))[..., None]

    def _cover(self, s, t):
        """The cam cover: plain cast metal, not the red of the others."""
        return np.repeat(Atlas._cover(self, s, t).max(axis=2, keepdims=True), 3, 2) * .55

    def _amber(self, s, t):
        """The indicator's lens: fine lines lying across it, a warm light in its middle."""
        v = .86 + .22 * (np.sin(t * np.pi * 2 * 9) > 0) + .06 * np.sin(s * np.pi * 2 * 26)
        v = v * (.82 + .30 * np.exp(-((s - .45) / .28) ** 2 - ((t - .5) / .36) ** 2))
        return np.array((.80, .17, .010)) * v[..., None]

    def _lamp(self, s, t):
        """The head lamp's floor: a wide main reflector and a narrow fog lamp at the inner end, a dark wall between them; upright flutes."""
        c = np.full(s.shape + (3,), .020)
        for a, b, n in ((.028, .188, 9), (.214, SPLIT - .006, 17)):
            u = (s - a) / (b - a)
            box = np.maximum(np.abs(u - .5) * 2, np.abs(t - .5) * 2.10)
            v = .30 + .16 * np.sin(u * np.pi * 2 * n) + .30 * np.exp(-((u - .5) / .26) ** 2 - ((t - .5) / .30) ** 2)
            v = v * (1.10 - .55 * np.clip(box, 0, 1) ** 3) * np.where(t > .5, .86, 1.08)
            c = self._mix(c, v[..., None] * np.array((.97, 1.0, 1.03)), 1 - self._step(box, .96, .03))
        return c

    def _slats(self, s, t):
        """The grille: fine dark lamellae, their upper edges lit."""
        a = (t * 4) % 1
        c = self._mix(np.full(s.shape + (3,), .010), np.array((.085, .088, .094)), self._band(a, .28, .80, .06))
        return self._mix(c, (.34, .35, .37), self._band(a, .70, .84, .05))


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.040, 0.044, 0.050), 0.0, 0.65), Bright=((0.62, 0.64, 0.67), 0.0, 0.25), Gloss=((.0065, .0065, .0075), 0.0, .2), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50),
             LensAmberDeep=((0.66, 0.18, 0.010), 0.0, 0.20), LensSmoke=((0.40, 0.41, 0.43), 0.0, 0.20),
             Seat=((0.055, 0.055, 0.060), 0.0, 0.70))
hl.materials()
cp.mat("GlassTail", (.030, .032, .036), 0.0, .05, .10)             # the tail lamps' pane: clear, the colours lie behind it. Dark, for a pale one lies on
                                                                 # them like mist; what shows of it is its shine. A pane of its own, so it cracks
root = cp.empty(NAME)
LAST = NR - 1

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------
G = S.ring()
T = S.top(G)
W = S.side(G, T)
skin = cg.Skin(S)
skin.ring = G
skin.add(G, "ring")
skin.add(T, "top")             # row j is ring column NX + j
skin.add(W, "side", CI["WB"])
for row in ("bi", "lb", "ch"):                                   # the creases
    skin.sharpen([G[RI[row]][c] for c in range(CI["LE"] + 1)])
    skin.sharpen([G[RI[row]][c] for c in range(CI["LR"], NC)])
skin.sharpen([G[RI["li"]][c] for c in range(NC)])
for row in ("ml", "mb"):                                         # the bumpers' lower edge
    skin.sharpen([G[RI[row]][c] for c in range(CI["LE"] + 1)])
    skin.sharpen([G[RI[row]][c] for c in range(CI["SR"], NC)])
skin.sharpen([G[S.SHOULDER][c] for c in range(CI["LE"] + 2, CI["BX"] + 2)])
skin.sharpen([G[LAST][c] for c in range(CI["WB"], CI["B1"] + 1)])
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["B1"] + 1)])
for c in ("HR", "WB", "B1"):
    skin.sharpen(T[CI[c] - NX])
skin.sharpen([T[j][S.CREASE] for j in range(2, CI["HR"] - NX + 1)])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
R_BI, R_LB, R_CH, R_MB, R_MT, R_LI, R_ML = (RI[k] for k in ("bi", "lb", "ch", "mb", "mt", "li", "ml"))
DOOR_R0 = R_LI + 2


def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if r < R_BI and c < CI["A0"]:
            return "bumper_front"
        if r < R_BI and c >= CI["SR"]:
            return "bumper_rear"
        if R_LB <= r < R_CH and c < CI["F1"]:
            return "grille"
        if R_LB <= r < R_CH and CI["FG"] <= c < CI["LE"]:
            return "headlamp" + s
        if r >= R_CH and c < NX:
            return "bonnet"
        if CI["DF"] <= c < CI["DR"] and r >= DOOR_R0:
            return "door" + s
        if CI["DR"] <= c < CI["DE"] and r >= DOOR_R0:
            return "rdoor" + s
        if c >= CI["RC"] and r >= R_CH:
            return "boot"
        if R_LB <= r < R_CH and CI["SR"] <= c < CI["R1"]:
            return "taillamp" + s
        return "body"
    if tag == "top":                                             # its rows are the ring's columns, its columns run out from the middle
        cc = r + NX
        if cc < CI["HR"]:
            return "bonnet"
        if CI["WB"] <= cc < CI["WT"] and c < NX - 1:
            return "glass_front"
        if CI["BX"] <= cc < CI["B1"] and c < NX - 1:
            return "glass_rear"
        return "boot" if cc >= CI["B1"] else "body"
    if 1 <= r < SK - 2 and CI["GS"] <= c < CI["BF"]:
        return "doorglass" + s
    if 1 <= r < SK - 2 and CI["BG"] <= c < CI["GE"]:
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
along_skin = skin.along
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
    """Paint; the black lip, sills and lower rear bumper; the belt's seal, the black between the side windows, the cowl."""
    _v, t, r, c, _s = F[fi]
    if t == "ring" and r < R_BI and (c < CI["A0"] or c >= CI["SR"]):                 # the bumpers
        return "TrimGrey"
    if t == "ring" and r < R_ML:                                 # the sills and the wings' feet
        return "TrimGrey"
    if t == "ring" and R_MB <= r < R_MT and CI["A1"] <= c < CI["SR"]:                 # the strip along the flanks
        return "Trim"
    if t == "top" and r + NX == CI["HR"]:
        return "Trim"
    if t == "side":
        if r == 0 and CI["DF"] <= c < CI["DE"]:
            return "Trim"
        if 1 <= r < SK - 2 and CI["DF"] <= c < CI["GS"]:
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
    if t == "ring" and not (CI["HR"] <= c < CI["B1"]):
        return "CarPaint"
    return "Interior"


def no_back(fi):
    _v, t, r, c, _s = F[fi]
    return t == "ring" and (CI["DF"] <= c < CI["DE"]) and r < 3


B = Part()
OPEN = [fi for z in ("glass_front", "glass_rear", "taillamp_L", "taillamp_R") for fi in ZONES[z]] + \
       [fi for z in ("headlamp_L", "headlamp_R") for fi in ZONES[z] if F[fi][3] >= CI["FC"]]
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

# ---- windows and tail lamps: units of their own, seated in rounded openings ---------------------------------------------
glass = {}
for z, nm, foot, head in (("glass_front", "body_glass_front", T[CI["WB"] - NX][0], T[CI["WT"] - NX][0]), ("glass_rear", "body_glass_rear", T[CI["B1"] - NX][0], T[CI["BX"] - NX][0])):
    P = Part()
    row_ = [(p.x, p.dot((head - foot).normalized())) for p in T[CI["WB"] - NX]]
    foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
    skin.window(ZONES[z], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .058, "Trim",
           .015, .0045, band=.026, n=8, rows=4)
    glass[nm] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = Vector((-.43, 0, .90)).normalized()                                           # the side windows' tumblehome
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

# tail lamps: a black frame, broader at the outer end; below red, above amber and, inside, the reversing lamp
RIGP = {}
BED = .0100                                                       # how far behind its pane the tail lamp's coloured fields lie
PANE = Part()


def cut_quads(part, first=0):
    """Cuts the quads from face 'first' on along one diagonal: the steps' quads are not flat, and left whole the game's importer may cut
    the coloured bed and its lit shell differently, so that one comes through the other."""
    for i in range(first, len(part.f)):
        if len(part.f[i]) == 4:
            for k, name in enumerate(("f", "n", "tex")):
                lst = getattr(part, name)
                q = lst[i]
                lst[i] = q and [q[0], q[1], q[2]]
                lst.append(q and [q[0], q[2], q[3]])
            part.mat.append(part.mat[i])
            part.smooth.append(part.smooth[i])


def tail_lamp(Q):
    st = seat(left(ZONES["taillamp_L"]), along_skin)
    a0, a1 = st.P[:, 0].min(), st.P[:, 0].max()
    L, tags = st.rounded(1e-5, lambda q: .020 if q[0] < .5 * (a0 + a1) else .010)
    st.opening(Q, L, tags, "CarPaint", depth=.012)
    st.bead(Q, L, .0050, .0022, "Trim")
    N = st.inset(L, .0090)
    st.ring(Q, [(st.inset(L, .0046), .0008), (N, .0014), (st.inset(N, .0012), -BED - .0006)], "Trim")
    x0, x1 = N[:, 0].min(), N[:, 0].max()
    # the pane stands in steps: every other one lies back, so the light catches their edges
    rows, lev = [0], [-.0020]
    for k in range(STEPS):
        out_ = .0050 if k % 2 == 0 else .0
        rows += [(k + .08) / STEPS, (k + .92) / STEPS]
        lev += [out_, out_]
    rows, lev = rows + [1], lev + [-.0020]
    at = lambda f: float(np.interp(f, rows, lev))
    ends = lambda x: sm(min(x - x0, x1 - x) / .008)
    st.ladder(PANE, st.inset(N, .0004), 9, rows, "GlassTail", lambda q, e, x, f: lerp(-.0020, at(f), ends(x)), exact=True)
    cuts = [x0 + k * (x1 - x0) for k in FIELDS]
    NET = dict(L=st.inset(N, .0004), n=11, rows=rows, stops=cuts)
    bed = lambda up: (lambda q, e, x, f: -BED + up + lerp(-.0020, at(f), ends(x)) * .8)
    st.ladder(Q, L, 9, 2, "LampDark", lambda q, e, x, f: -BED - .0080)                    # behind it, so no slit shows the sky
    first = len(Q.f)
    st.ladder(Q, mat="tail", level=bed(0), uv=lambda a, f: ATLAS.uv("tail", a, f), **NET)
    cut_quads(Q, first)
    for nm, want in (("TurnRear", lambda x: x < cuts[0]), ("Brake", lambda x: cuts[0] < x < cuts[1] or x > cuts[2]), ("Reverse", lambda x: cuts[1] < x < cuts[2])):
        P = Part()
        st.ladder(P, mat="LampShell", level=bed(.0045), keep=lambda x, f, want=want: want(x), **NET)
        cut_quads(P)
        RIGP[nm] = P


# behind the corner where the rear bumper's end meets the tail lamp's panel
for sx in (1, -1):
    net = [[B.vert(pt(r_, c_, 0, .017, sx) - Vector((0, 0, .010 if r_ < R_BI else 0))) for c_ in range(CI["SR"] - 1, CI["SR"] + 3)] for r_ in range(R_BI - 1, R_BI + 2)]
    for a_, b_ in zip(net, net[1:]):
        for i_ in range(len(a_) - 1):
            q = [a_[i_], a_[i_ + 1], b_[i_ + 1], b_[i_]]
            B.face(q if sx > 0 else q[::-1], "LampDark", None, False)


# the wing's corners round the corner lamp's tip
def tip_corners(Q):
    st = seat([fi for fi in left(ZONES["headlamp_L"]) if F[fi][3] >= CI["FC"]], along_skin)
    a1 = st.P[:, 0].max()
    L, tags = st.rounded(1e-5, lambda q: .014)
    st.opening(Q, L, tags, "CarPaint", depth=.012, only=lambda q: q[0] > a1 - .105)


Q = Part()
tail_lamp(Q)
tip_corners(Q)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))

# wheel arches: the skin's edge turned in, a liner, the inner wall
AR = []
LIP_F = Part()                                     # the arches' turned-in edge along the bumpers: it comes off with them
for ax, c0, cm, c1, row in S.ARCH:
    r1 = RI[row]
    edge = [G[r][c0] for r in range(0, r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
    AR.append((ax, edge))
    for sx in (1, -1):
        e0 = [B.vert((sx * p.x, p.y, p.z)) for p in edge]
        e1 = [B.vert((sx * (p.x - .026), p.y, p.z)) for p in edge]
        e1b = [B.vert((sx * (p.x - .026), p.y, p.z)) for p in edge]
        e2 = [B.vert((sx * .520, ax + (p.y - ax) * 1.02, ZC + (p.z - ZC) * 1.02)) for p in edge]
        for i in range(len(edge) - 1):
            q = [e0[i], e0[i + 1], e1[i + 1], e1[i]]
            q2 = [e1b[i], e1b[i + 1], e2[i + 1], e2[i]]
            if sx < 0:
                q.reverse()
                q2.reverse()
            m = B.v
            n = (m[q[1]] - m[q[0]]).cross(m[q[2]] - m[q[0]])
            c_ = (m[q[0]] + m[q[2]]) / 2
            if n.dot(Vector((0, ax - c_.y, ZC - c_.z))) < 0:
                q.reverse()
            n = (m[q2[1]] - m[q2[0]]).cross(m[q2[2]] - m[q2[0]])
            if n.dot(Vector((0, ax - c_.y, ZC - c_.z))) < 0:
                q2.reverse()
            own = LIP_F if ax < 0 and i < R_BI else None
            if own:
                own.face([own.vert(m[v]) for v in q], "TrimGrey", None, False)
            else:
                B.face(q, "CarPaint", None, False)
            B.face(q2, "LampDark")
            I_ = INF if ax < 0 else INR
            I_.face([I_.vert(m[i_]) for i_ in reversed(q2)], "CarPaint" if ax < 0 else "Underbody")      # the liner's other side
        inner = [B.v[i] for i in e2]
        for a, b in zip(inner, inner[1:]):
            for flip, mt in ((False, "Underbody"), (True, "CarPaint" if ax < 0 else "Underbody")):
                I_ = B if not flip else INF if ax < 0 else INR
                tri = [I_.vert(a), I_.vert(b), I_.vert((sx * .520, ax, ZC - .06))]
                n = (I_.v[tri[1]] - I_.v[tri[0]]).cross(I_.v[tri[2]] - I_.v[tri[0]])
                if (n.x * sx < 0) != flip:
                    tri.reverse()
                I_.face(tri, mt, None, False)


# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ---------------------------------------
Z_BAY, X_BAY, Y_RAD, Y_FW = 0.270, 0.490, -1.905, -0.945


def nose(x):
    """The nose's skin at x on the bumper's height."""
    return S.outline(S.s_nose(abs(x)))[1]


def tail(x):
    return S.outline(S.s_tail(abs(x)))[1]


g = Geo()
for sx in (1, -1):                                               # the bay's sides, strut towers
    rows = []
    for c in thin(range(NX, CI["HR"] + 1), 8):
        e = G[LAST][c]
        zt, y = e.z - 0.016, max(e.y, Y_RAD)
        rows.append([Vector((sx * x, y, z)) for x, z in ((e.x + 0.012, zt), (e.x - 0.035, zt - 0.006), (X_BAY + 0.02, min(0.660, zt - 0.045)), (X_BAY, Z_BAY))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
    zs = S.HOOD_Z(AXF) - 0.110
    g.cyl((sx * .570, AXF + .02, 0.70), (sx * .570, AXF + .02, zs), 0.090, "CarPaint", 10, r1=0.084, caps=False)
    g.cyl((sx * .570, AXF + .02, zs - .004), (sx * .570, AXF + .02, zs + .004), 0.080, "BeamSteel", 10)
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-.690, -.35, 0, .35, .690)] for y, z in ((.05, .838), (0, .70), (0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, min(p.y + .05, -.900), .838)) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam0 = both_row(lambda c, s: pt(R_CH, c, 0, .022, s) + Vector((0, 0, -.004)), 0, CI["FC"])
slam0 = [Vector((p.x, p.y, min(p.z, .728))) for p in thin(slam0, 9)]
slam1 = [Vector((p.x * (0.97 if abs(p.x) > .5 else 1), max(Y_RAD, p.y + .02), .690)) for p in slam0]
sheet(g, [slam0, slam1, [Vector((p.x, p.y, .640)) for p in slam1]], "CarPaint", (0, .5, 1))
for s in (1, -1):                                                # radiator frame, legs, crush cans
    g.box((s * .450, Y_RAD - .016, .215) if s > 0 else (-.560, Y_RAD - .016, .215), (.560, Y_RAD + .012, .655) if s > 0 else (-.450, Y_RAD + .012, .655), "CarPaint")
    lo, hi = sorted((s * .400, s * .490))
    g.box((lo, Y_RAD + .010, .375), (hi, -1.700, .485), "CarPaint")
    g.box((lo + .005, nose(.45) + .099, .414), (hi - .005, Y_RAD - .016, .496), "EngineMetal")
g.box((-.560, Y_RAD - .030, .200), (.560, Y_RAD + .020, .248), "Chassis")
xs = np.linspace(-.610, .610, 9)
fs = g.sweep([Vector((x, nose(x) + .090, .455)) for x in xs], [(0.022, 0.046), (0.004, 0.012), (0.004, -0.012), (0.022, -0.046), (-0.018, -0.046), (-0.018, 0.046)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
INF.geo(g)
for s in (1, -1):                                                # radiator from the front, the fans from the engine's side
    a, b = sorted((0.0, s * .450))
    picture(INF, "rad", [(a, Y_RAD, .250), (b, Y_RAD, .250), (b, Y_RAD, .625), (a, Y_RAD, .625)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .262), (a, Y_RAD + .045, .262), (a, Y_RAD + .045, .655), (b, Y_RAD + .045, .655)], s < 0)
g = Geo()
g.box((-.440, Y_RAD + .030, .640), (.440, Y_RAD + .050, .672), "EngineBlock")
# the engine: a four standing lengthways, its cam cover to the left of the intake pipes, the air filter's drum, battery at the bulkhead
ze = S.HOOD_Z(-1.60) - .085
g.rbox((-.150, -1.745, .320), (.150, -1.180, .600), "EngineBlock", .025, 1)
g.box((-.130, -1.730, .600), (.130, -1.200, ze - .004), "EngineMetal")
for k in range(4):
    y = -1.655 + k * .125
    g.tube([(.120, y, .690), (.230, y, .720), (.310, y + .02, .640)], .021, "EngineBright", 6)
g.rbox((.290, -1.700, .560), (.370, -1.200, .660), "EngineBright", .015, 1)
g.cyl((-.300, -1.600, .600), (-.300, -1.600, .720), .125, "EnginePlastic", 14)
g.tube([(-.300, -1.480, .660), (-.250, -1.300, .700), (0, -1.12, .640)], .032, "Hose", 6)
g.box((.330, -1.150, .420), (.470, -.980, .640), "Battery")
g.box((-.460, -1.200, .420), (-.320, -.990, .660), "Reservoir")
INF.geo(g)
picture(INF, "cover", [(-.115, -1.725, ze), (.115, -1.725, ze), (.115, -1.205, ze), (-.115, -1.205, ze)])

# ---- behind the rear bumper and under the boot lid
Z_BOOT, XB = 0.430, .512
bg = Geo()
for sx in (1, -1):
    rows = []
    for c in thin(range(CI["B1"], CI["RC"] + 1), 5):
        e = G[LAST][c]
        rows.append([Vector((sx * e.x + sx * .010, e.y, e.z - .016)), Vector((sx * .560, min(e.y, 1.96), .840)), Vector((sx * XB, min(e.y, 1.95), .815)), Vector((sx * XB, min(e.y, 1.94), Z_BOOT))])
    sheet(bg, rows, "BootLiner", lambda c, sx=sx: Vector((-sx, 0, .5)), other="CarPaint")
b1 = [T[CI["B1"] - NX][i] for i in (0, 4, 7, 10)]
fr = [(-1, q) for q in b1[:0:-1]] + [(1, q) for q in b1]
sheet(bg, [[Vector((s * p.x, p.y - .006, p.z - .016)) for s, p in fr], [Vector((s * min(p.x, XB), min(p.y, 1.60) + .02, .80)) for s, p in fr],
           [Vector((s * min(p.x, XB), 1.60, Z_BOOT)) for s, p in fr]], "BootLiner", (0, 1, .4))


def lid_edge(c, s):
    return pt(R_CH, c, 0, .016, s) + Vector((0, 0, .002))


le = [lid_edge(c, 1) for c in (CI["RC"], CI["R2"])] + [lid_edge(CI["R1"], 1)] + [lid_edge(CI["R0"], 1)]
le = le + [Vector((-p.x, p.y, p.z)) for p in le[-2::-1]]
sheet(bg, [le, [Vector((p.x * .96, min(p.y - .05, 1.97), p.z - .006)) for p in le], [Vector((max(-XB, min(XB, p.x)), 1.945, Z_BOOT)) for p in le]], "BootLiner", (0, -1, .6), other="CarPaint")
bg.box((-XB, 1.60, Z_BOOT - .006), (XB, 1.945, Z_BOOT), "BootLiner")


def tail_in(x, z):
    return Vector((x, tail(x) - .128, z))


sheet(bg, [[tail_in(x, z) for x in np.linspace(-.660, .660, 9)] for z in (.345, .600)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    e = tail_in(.660, .4)
    sheet(bg, [[Vector((s * .660, y, z)) for y in (e.y, AXR + RA + .02)] for z in (.345, .600)], "CarPaint", (s, 0, 0))
    lo, hi = sorted((s * .440, s * .550))
    bg.box((lo, tail(.5) - .130, .410), (hi, tail(.5) - .078, .530), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .062, .470)) for x in np.linspace(.625, -.625, 9)], [(.022, .052), (.004, .012), (.004, -.012), (.022, -.052), (-.018, -.052), (-.018, .052)],
              "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
bg.cyl((-.150, 1.830, .325), (-.150, 1.830, .425), .200, "Underbody", 14)
INR.geo(bg)

body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, m_ in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m_(PANE).build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels ---------------------------------------------------------------------------------------------------------------
P = skin.panel(ZONES["bonnet"], paint)


P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# front bumper: the bar, the slotted air dam under it, the number plate
ZF = ZONES["bumper_front"]
low = [fi for fi in ZF if R_LI <= cell(fi)[0] < R_LI + 2 and cell(fi)[1] < CI["F2"]]
hole = set(low)
P = Part()
with skin.holes(hole):
    skin.skin_part(P, [fi for fi in ZF if fi not in hole], paint, back="PanelCavity", flange=.010)
st = seat(low, whole)
L, tags = st.rounded(.0020, .022)
st.opening(P, L, tags, "TrimGrey", depth=.014)
LI = st.inset(L, .0015)
st.ring(P, [(LI, -.010), (LI, -.030)], "LampDark", smooth=False)
st.ladder(P, LI, 14, 2, "LampDark", lambda q, e, x, f: -.030, close=False, exact=True)
for f in (.34, .67):                                             # two bars across it
    st.ladder(P, st.inset(LI, -.001), 14, [f - .085, f - .06, f + .06, f + .085], "TrimGrey", lambda q, e, x, g_, f=f: -.006 if abs(g_ - f) < .07 else -.016, close=False)
k = Part()
for fi in low:
    k.face([k.vert(V[v] - skin.CN[(fi, v)] * .034) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.3))


def number_plate(P, y, z, sgn):
    """A blank plate on its dark holder; y: its face, sgn -1 looks forward."""
    g = Geo()
    lo, hi = sorted((y - sgn * .020, y - sgn * .003))
    g.rbox((-.268, lo, z - .064), (.268, hi, z + .064), "LampDark", .003, 1)
    P.geo(g)
    e = .260 * -sgn
    picture(P, "plate", [(-e, y, z - .055), (e, y, z - .055), (e, y, z + .055), (-e, y, z + .055)])


number_plate(P, nose(0) - .008, .433, -1)
fit.absorb(P, LIP_F)
P.build("body_panel_bumper_front", body)

# rear bumper: a plain bar
skin.panel(ZONES["bumper_rear"], paint).build("body_panel_bumper_rear", body)

with skin.holes(ZONES["taillamp_L"] + ZONES["taillamp_R"]):
    P = skin.panel(ZONES["boot"], paint)
g = Geo()                                                        # the grip over the number plate
yb = G[R_CH][CI["R0"]].y
g.rbox((-.285, yb - .010, .757), (.285, yb + .020, .777), "TrimGrey", .006, 1)
g.shade(35)
P.geo(g)
P.build("body_panel_boot", body)
# doors with their glass
DOORS = {"door": ("doorglass_", (-.750, .130), .040, .838, lambda q, hi: .016),
         "rdoor": ("rdoorglass_", (.180, .800), .955, .858, lambda q, hi: (.060 if q[0] > .60 and q[1] > hi - .12 else .024 if q[0] > .80 else .016))}


def side_x(y, z):
    p, _n = hit((3, y, z), (-1, 0, 0))
    return p.x


for nm, (gz, (ya, yb), yh, zh, rad) in DOORS.items():
    DQ, DG = Part(), Part()
    cells = ZONES[gz + "L"]
    hi = max(V[v].dot(LEAN) for fi in cells for v in F[fi][0])
    skin.window(cells, DQ, DG, skin.on_plane((0, 1, 0), LEAN), .003, lambda q: rad(q, hi), "Trim", .013, .0034, turn=16.0, n=9, rows=3)
    for s, sx in (("L", 1), ("R", -1)):
        P = Part()
        with skin.holes(ZONES[gz + s]):
            skin.skin_part(P, ZONES[nm + "_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
        fit.absorb(P, DQ if sx > 0 else fit.mirror(Part, DQ))
        g = Geo()
        x0 = side_x(yh, zh)
        g.rbox((sx * (x0 - .020), yh - .050, zh - .030), (sx * (x0 + .0030), yh + .050, zh + .024), "LampDark", .012, 1)       # the hollow behind the grip
        g.rbox((sx * (x0 - .004), yh - .100, zh - .012), (sx * (x0 + .026), yh + .092, zh + .012), "TrimGrey", .007, 1)
        x1 = side_x((ya + yb) / 2, .45)
        lo, hi_ = sorted((sx * (x1 - .105), sx * (x1 - .150)))
        g.box((lo, ya + .16, .450), (hi_, yb - .12, .520), "Dash")                                                             # its card inside
        if nm == "rdoor":                                        # the bar before the little fixed window
            pq = [hit((sx * 3, .770 - .02 * t_, lerp(.945, 1.285, t_)), (-sx, 0, 0))[0] for t_ in (0, .5, 1)]
            fs = g.sweep([p + Vector((sx * -.001, 0, 0)) for p in pq], [(-.012, -.011), (.006, -.009), (.006, .009), (-.012, .011)], "Trim", up=(0, 1, 0))
        g.shade(35)
        P.geo(g)
        P.build("body_panel_%s_%s" % (nm, s), body)
        (DG if sx > 0 else fit.mirror(Part, DG)).build("body_panel_%s_%s_glass" % (nm, s), body, lambda p: (p.y, p.z))

# grille: an upright chrome frame standing proud of the nose, fine lamellae behind four bright bars and a post, all of it bent with the nose
P = Part()
skin.recess(P, ZONES["grille"], 0.045, "GrilleDark", "Trim", BACK, inset=0.004)
k = Part()
for fi in ZONES["grille"]:
    k.face([k.vert(V[v] + BACK * .048) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.3))
ZG0, ZG1, XG0, XG1 = .533, .814, .334, .352                       # the frame's outer edge: foot, head (at the middle), half widths below and above


def grille_y(x, z):
    """The grille's face: bent across like the nose, leaning back."""
    return lerp(-2.150, -2.090, (z - .533) / .281) + .046 * (abs(x) / .35) ** 1.6


def frame(d, back, m=7):
    """The frame's outline drawn in by d, both sides of the car, its head bowed and its upper corners round; 'back' behind the face."""
    x0, x1, z0 = XG0 - d, XG1 - d, ZG0 + d * .75
    z1 = lambda x: ZG1 - d * 1.15 - .012 * (abs(x) / .35) ** 2
    r = max(.006, .034 - d * .55)
    half = [(x, z0) for x in np.linspace(0, x0 - .010, m)] + [(x0 - .003, z0 + .003), (x0, z0 + .010)]
    half += [(lerp(x0, x1, t), lerp(z0 + .010, z1(x1) - r, t)) for t in (.33, .67, 1)]
    half += [(x1 - r + r * math.cos(a), z1(x1) - r + r * math.sin(a)) for a in (math.pi / 8, math.pi / 4, 3 * math.pi / 8, math.pi / 2)]
    half += [(x, z1(x)) for x in np.linspace(x1 - r, 0, m + 1)[1:]]
    loop = half + [(-x, z) for x, z in half[-2:0:-1]]
    return [Vector((x, grille_y(x, z) + back, z)) for x, z in loop]


g = Geo()
rings = [frame(-.001, .075), frame(0, .006), frame(.004, 0), frame(.026, -.001), frame(.031, .006), frame(.032, .034)]
net = [[g.bm.verts.new(p) for p in r] for r in rings]
for a, b in zip(net, net[1:]):
    for i in range(len(a)):
        j = (i + 1) % len(a)
        g._face([a[i], a[j], b[j], b[i]], "Bright", True)
g.shade(38)
P.geo(g)
zi0, zi1, xi = ZG0 + .032 * .75, ZG1 - .032 * 1.15, XG0 - .032
xs = np.linspace(-1, 1, 11)
wid = lambda z: lerp(XG0, XG1, (z - ZG0) / (ZG1 - ZG0)) - .0315
top_at = lambda x: zi1 - .012 * (abs(x) / .35) ** 2
nb = 5
zs = [lerp(zi0, zi1 - .006, i / nb) for i in range(nb + 1)]
for i in range(nb):                                              # the lamellae, drawn: one tile a field
    for a, b in zip(xs, xs[1:]):
        q = []
        for u_v, z in ((a, zs[i]), (b, zs[i]), (b, zs[i + 1]), (a, zs[i + 1])):
            x = u_v * wid(z)
            z_ = min(z, top_at(x)) if i == nb - 1 and z == zs[-1] else z
            q.append(Vector((x, grille_y(x, z) + .018, z_)))
        P.face([P.vert(p) for p in q], "Trim", None, True, [ATLAS.uv("slats", .5 + .5 * u, t) for u, t in ((a, 0), (b, 0), (b, 1), (a, 1))])
g = Geo()
for z in zs[1:-1]:
    g.sweep([Vector((u * wid(z), grille_y(u * wid(z), z) + .010, z)) for u in xs], [(.010, -.0035), (-.005, -.0030), (-.005, .0030), (.010, .0035)], "Bright", up=(0, 0, 1))
g.sweep([Vector((0, grille_y(0, z) + .008, z)) for z in (zi0 - .002, .5 * (zi0 + zi1), zi1 + .002)], [(-.005, -.010), (-.004, .006), (.004, .006), (.005, -.010)], "Bright", up=(0, -1, 0))
g.shade(35)
P.geo(g)
P.build("body_panel_grille", body)

# head lamps: one unit round the corner, two round lights behind its glass, the indicator at its tip
H, L_ = Part(), Part()
zl = left(ZONES["headlamp_L"])
_c = seat(zl, along_skin).P
ca = _c[:, 0].max()
cdir = (BACK * .86 + Vector((-.50, 0, 0))).normalized()
st, N, rib, (cut, args) = skin.lamp_unit(H, L_, zl, lambda q: .010 if q[0] < ca - .25 else .014, cdir, .050, "lamp", 9, "GlassLamp", lean=0.0, split=SPLIT)
P = Part()
st.ladder(P, N, 7, [0, .12, .88, 1], "LampShell", glow(rib), keep=lambda x, f: x > cut + .0013, **args)
RIGP["TurnFront"] = P
g = Geo()                                                        # the lamp's inner end and its roof, dark: the housing leans inward there
end_ = [pt(r, CI["FG"], 0, .004) + Vector((.006, 0, 0)) for r in range(R_LB, R_CH + 1)]
roof_ = [pt(R_CH, c, 0, .004) - Vector((0, 0, .006)) for c in range(CI["FG"], CI["LE"])]
g.grid([end_, [p + cdir * .062 + Vector((.026, 0, 0)) for p in end_]], "LampBlack", (1, 0, 0))
g.grid([roof_, [p + cdir * .060 for p in roof_]], "LampBlack", (0, 0, -1))
H.geo(g)
k = Part()                                                       # and all of it once more behind the reflector, whose slanted end leaves a corner open
for fi in zl:
    k.face([k.vert(V[v] + cdir * .076) for v in F[fi][0]], "LampBlack")
fit.absorb(H, k)
lx0, lx1 = N[:, 0].min(), N[:, 0].max()
P = Part()
g = Geo()
for a_, b_, r_ in ((.040, .180, .014), (.226, SPLIT - .018, .020)):       # the two lights: a bulb in its shade, and the reflector that lights up
    lo, hi = lx0 + a_ * (lx1 - lx0), lx0 + b_ * (lx1 - lx0)
    st.ladder(P, N, 24, [.10, .30, .50, .70, .90], "LampShell", lambda q, e, x, f: .0140, keep=lambda x, f, lo=lo, hi=hi: lo < x < hi, go=cdir, close=False, stops=(lo, hi))
    q, _n = st.lift(np.array((.5 * (lo + hi), .5 * (N[:, 1].min() + N[:, 1].max()))))
    LOOK = Vector((.10, -1, .02)).normalized()
    g.cyl(q + cdir * .046, q + cdir * .031, r_, "LampSilver", 14)
    g.dome(q + cdir * .031, LOOK, r_, .008, "LampLens", 14, 3)
g.shade(40)
H.geo(g)
RIGP["Headlight"] = P
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))
rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# mirrors
g = Geo()
x0, x1, y0, y1, z0, z1 = .795, .960, -.660, -.560, .868, .972
m_ = Geo()
m_.rbox((x0, y0, z0), (x1, y1, z1), "TrimGrey", .014, 2)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in m_.bm.verts:
    t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
    k = lerp(.62, 1.0, t ** .5)
    v.co.x, v.co.z = cx + (v.co.x - cx) * k, cz + (v.co.z - cz) * k
    v.co.y += .16 * (v.co.x - x0)
m_.shade(50)
g.stamp(m_)
m_.bm.free()
out = [(p.x, p.y) for p in sk.round_poly([(x0 + .014, z0 + .012), (x1 - .014, z0 + .012), (x1 - .014, z1 - .012), (x0 + .014, z1 - .012)], [.010] * 4, 3)]
g.poly([(a, y1 + .0015 + .16 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
g.bar((.735, -.655, .925), (x0 + .03, -.625, .915), .080, .060, "TrimGrey", (0, 0, 1), .010)
cp.side_pair(g, "body_panel_mirror", body)

# small parts on the body
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.02, -.900), (.32, -.850), blade=.48)
for s in (1, -1):                                                # the louvres at the rear pillar's foot
    for i in range(4):
        ps = [hit((s * 3, y, .962 + i * .0125 + .010 * (y - 1.24)), (-s, 0, 0)) for y in (1.245, 1.33, 1.415)]
        d.sweep([p + n * .0005 for p, n in ps], [(-.004, -.0038), (.0022, -.0030), (.0022, .0030), (-.004, .0038)], "Trim", up=(0, 0, 1))
d.rbox((.270, 1.700, .215), (.610, 1.930, .320), "Exhaust", .045, 1)
yp = G[R_LB][CI["R0"]].y                                          # the number plate stands between the tail lamps
PD = Part().geo(d)
number_plate(PD, yp + .016, .680, 1)
PD.build("body_details", body)
d = Geo()                                                        # the tail pipe by itself: the garage changes it
cp.exhaust_tip(d, (.505, 2.130, .275), r=.027, length=.19, N=14)
Part().geo(d).build("body_exhaust", body)
cp.exhaust_mouth(1, (.505, 2.130, .275), .027, body)

rail = [T[c - NX][NX - 1] for c in range(CI["WT"] + 1, CI["BX"])]                      # the dark mouldings along the roof
g = Geo()
for s in (1, -1):
    g.sweep([Vector((s * (p.x + .004), p.y, p.z + .0005)) for p in rail], [(-.005, -.006), (-.004, .0030), (.004, .0030), (.005, -.006)], "Trim", up=(0, 0, 1))
g.shade(30)
Part().geo(g).build("body_rails", body)

# ---- cabin ----------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL, YF, YS, YR = .230, -.900, .800, 1.160                       # floor, front wall, where the wheel boxes begin, the rear seat's back
XI, XWB = .700, .520
it.poly([(-XI, YF, ZFL), (XI, YF, ZFL), (XI, YS, ZFL), (XWB, YS, ZFL), (XWB, YR, ZFL), (-XWB, YR, ZFL), (-XWB, YS, ZFL), (-XI, YS, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * XI, y, ZFL) for y in (YF, -.78)], [(s * .700, y, .80) for y in (YF, -.78)]], "Interior", (-s, 0, 0))
    it.grid([[(s * XI, y, ZFL) for y in (-.78, 0, .62)], [(s * .755, y, .330) for y in (-.78, 0, .62)]], "Interior", (-s, 0, 0))
    low_ = [(XI, .62), (XI, YS), (XWB, YS), (XWB, YR)]
    it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .80) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
    it.poly([(s * XWB, YS, .80), (s * XI, YS, .80), (s * XI, YR, .80), (s * XWB, YR, .80)], "Interior", (0, 0, 1))
    it.grid([[(s * .712, y, .80) for y in (.80, 1.00, YR, 1.42)], [(s * x, y, z) for x, y, z in ((.712, .80, .905), (.712, 1.00, .912), (.705, YR, .920), (.660, 1.40, .935))]], "Interior", (-s, 0, 0))
    it.rbox((s * .725, -.74, .300), (s * .790, .62, .320), "Trim", .006, 1)                                          # sill plate
it.poly([(-.715, YR, ZFL), (.715, YR, ZFL), (.715, YR, .915), (-.715, YR, .915)], "Interior", (0, -1, 0))
it.poly([(-.712, YR, .915), (.712, YR, .915), (.655, 1.42, .930), (.450, 1.590, .945), (-.450, 1.590, .945), (-.655, 1.42, .930)], "Interior", (0, 0, 1))      # the shelf under the rear window
DX, DZ = .345, .830
cp.dashboard(it, -.885, -.510, DZ, .67, .50, cluster_x=DX)
cp.steering_wheel(it, (DX, -.385, .770), tilt=22.0, r=.180, spokes=3, column=.20)
for s in (1, -1):
    cp.seat(it, s * DX, -.170, .440, w=.50, cushion=.48, back_h=.58, recline=18.0, bolster=.055)
cp.seat(it, 0.0, .610, .450, w=1.04, cushion=.44, back_h=.50, recline=18.0, bench=True)
it.rbox((-.085, -.56, ZFL), (.085, .34, .450), "Dash", .03)
cp.gear_lever(it, 0.0, -.270, .450, h=.12)
cp.rearview_mirror(it, (0.0, -.330, 1.245))
it.to_object("body_interior", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
zu = .200
half = []
for c in range(NC):
    p = G[0][c]
    if p is None:
        continue
    half.append(p)
ys = sorted({round(p.y, 3) for p in half})
for ax0, ax1 in ((-2.03, AXF - RA), (AXF + RA, AXR - RA), (AXR + RA, 1.90)):
    pts = [p for p in half if ax0 - .03 <= p.y <= ax1 + .012 and abs(p.x) > .60]
    pts.sort(key=lambda p: p.y)
    if len(pts) > 1:
        u_.grid([[(-p.x + .004, p.y, p.z + .010) for p in pts], [(p.x - .004, p.y, p.z + .010) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    u_.poly([(-.52, ax - RA, zu), (.52, ax - RA, zu), (.52, ax + RA, zu), (-.52, ax + RA, zu)], "Underbody", (0, 0, -1))
u_.rbox((-.15, -1.62, .125), (.15, -1.10, .195), "Chassis", .03)
u_.rbox((-.11, -1.10, .13), (.11, -.55, .19), "Chassis", .03)
u_.cyl((0, -.55, .150), (0, AXR - .12, .165), .030, "Chassis", 6)
u_.ball((0, AXR, .185), .075, "Chassis", 8, 4)
for s in (1, -1):
    u_.cyl((s * .08, AXR, .185), (s * .64, AXR, WR), .022, "Chassis", 8)
    u_.cyl((s * .45, AXR - .20, .185), (s * .63, AXR, WR - .10), .024, "Chassis", 8)
    u_.cyl((s * .42, AXF, .230), (s * .64, AXF, WR), .020, "Chassis", 8)
    u_.cyl((s * .42, AXF + .16, .185), (s * .63, AXF, WR - .10), .024, "Chassis", 8)
u_.tube([(.18, -1.00, .140), (.25, -.60, .135), (.25, .85, .135), (.36, 1.45, .200), (.40, 1.70, .250)], .026, "Exhaust", 6)
u_.tube([(.505, 1.91, .275), (.505, 1.97, .275)], .024, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: the disc-faced alloy with fifteen openings round its rim ------------------------------------------------------
WW, RIM = .192, .1905
af = cw.flange_a(WW)
face = [(af - .014, 0.0), (af - .014, .058), (af - .007, .096), (af - .007, .124), (af - .017, .130), (af - .021, .178), (af - .021, RIM - .006)]
wheel = dict(R=WR, W=WW, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.008), valve=False,
             disc=dict(r=.140, a=af - .080, th=.020), caliper=dict(mat="RimDark"),
             face=[dict(kind="disc", prof=face, th=.010, mat="Rim", N=30, wall="RimShade", back_mat="RimShade",
                        angle=24, holes=dict(n=15, shape="trap", r0=.134, r1=.174, w0=.0135, w1=.0185, fillet=.005)),
                   dict(kind="cap", r=.030, a=af - .014, h=.006, mat="RimShade", shape="flat"),
                   dict(kind="lugs", n=5, r=.056, a=af - .014, mat="RimDark", size=.0085, h=.004, phase=90.0)])
cw.add_wheels(root, wheel, wheel, .714, .7075, AXF, AXR)

DIAL = (DX, DZ + .022)                                        # between the dials, and their height (cp.dashboard)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.44, panels=cp.PANELS4)
cg.save(OUT)
