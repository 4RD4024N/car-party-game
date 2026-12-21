"""
The short group B rally coupe, built from nothing:

  blender -b --python gen_s1_quattro.py -- <out .blend>

s1_quattro_shell.py holds the outer skin (one grid of quads whose lines are the car's own part lines); here it is divided into parts along
those lines. The parts that come off are body_panel_* (ARABA_MODELI_TEKNIK.md 3): bonnet, bumpers (the front one with the chin and the
fences up to the wheel arches), lamps, grille, doors, mirrors, tail lid with the wing on it. How the grid is cut, seated, checked and saved is
cargrid.py's. Game-ready: one texture (s1-quattro.png beside the .blend), at most ten materials. No badges, no lettering, no plates.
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
import s1_quattro_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from s1_quattro_shell import CI, RI, NX, NR, NC, SK, JS, AXF, AXR, WR, ZC, RA

Geo = cp.Geo
NAME = "s1-quattro"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None


class Mine(Atlas):
    """This car's lamps."""

    def _lamp(self, s, t):
        """The square lamp's reflector: bright, upright ribs, darker to its corners, the bulb's cap in the middle."""
        d = np.hypot((s - .5) * 1.5, t - .5)
        v = .30 + .34 * np.exp(-(d / .30) ** 2) + .05 * np.sin(s * 2 * np.pi * 14)
        v = v * (.45 + .55 * self._band(s, .03, .97, .06) * self._band(t, .05, .95, .10))
        c = v[..., None] * np.array((.96, 1.0, 1.04))
        c = self._mix(c, (.05, .05, .055), self._band(d, .155, .185, .02))
        return self._mix(c, (.55, .57, .60), 1 - self._step(d, .150, .02))

    def _tail(self, s, t):
        """Above amber (outside) and clear (inside), below red; pressed in prisms, a light in each prism's middle."""
        c = Atlas._tail(self, s, t)
        rib = np.abs(((s * 39) % 1) - .5) + np.abs(((t * 10) % 1) - .5)
        c = c * (1.45 + .55 * np.clip(1 - rib * 2.2, 0, 1) * (c.max(axis=2) > .05))[..., None]
        grey = c.max(axis=2, keepdims=True) - c.min(axis=2, keepdims=True) < .08 * c.max(axis=2, keepdims=True) + .02
        return np.where(grey, np.minimum(c, .62), np.minimum(c, (.92, .34, .62)))


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), Seat=((0.055, 0.055, 0.060), 0.0, 0.70),
             Cage=((0.60, 0.61, 0.62), 0.0, 0.45), Belt=((0.42, 0.030, 0.026), 0.0, 0.70), GrilleBar=((0.030, 0.031, 0.034), 0.0, 0.50))
hl.materials()
cp.mat("GlassTail", (.030, .032, .036), 0.0, .05, .10)             # the tail lamps' pane: clear and dark, the colours lie behind it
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
skin.add(T, "top")             # row j is ring column NX + j
skin.add(W, "side", CI["WB"])
R_CI, R_AR, R_RG, R_BB, R_BT, R_LB, R_CH = (RI[k] for k in ("ci", "ar", "rg", "bb", "bt", "lb", "ch"))


def crease(row, a, b):
    skin.sharpen([G[row][c] for c in range(CI[a], CI[b] + 1)])


for r_ in (R_CI, R_AR, R_BB, R_BT, R_LB, R_CH):
    crease(r_, "F0", "K")
    crease(r_, "FI", "R0")
for r_ in (R_CI, R_RG):
    crease(r_, "K", "WB")
for r_ in (R_CI, R_AR):
    crease(r_, "WB", "DR")
for r_ in (R_CI, R_CH):
    crease(r_, "IN", "FI")
crease(LAST, "WB", "FB")
skin.sharpen([G[r][CI["K"]] for r in range(R_RG + 1)])            # the chin's corners
for n_ in ("DR", "IN", "FB", "FI"):                               # the intake's and the louvres' edges
    skin.sharpen([G[r][CI[n_]] for r in range(R_CH + 1)])
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["FB"] + 1)])
for c in ("HR", "WB", "FB"):
    skin.sharpen(T[CI[c] - NX])
skin.sharpen([T[j][S.CREASE] for j in range(2, CI["HR"] - NX + 1)])
GLASS_END = CI["B1"] + 4                                          # the rear window's lower edge; the wing stands over the paint behind it


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if (r < R_BB and c < CI["A0"]) or (r < R_LB and c < CI["SD"]):
            return "bumper_front"
        if r < R_BB and c >= CI["FI"]:
            return "bumper_rear"
        if R_LB <= r < R_CH and c < CI["L0"]:
            return "grille"
        if R_LB <= r < R_CH and c < CI["SD"]:
            return "headlamp" + s
        if r >= R_CH and c < NX:
            return "bonnet"
        if CI["DF"] <= c < CI["DR"] and r >= R_AR:
            return "door" + s
        if CI["DR"] <= c < CI["IN"] and R_CI <= r < R_CH:
            return "intake" + s
        if CI["FB"] <= c < CI["FI"] and R_CI <= r < R_CH:
            return "louvre" + s
        if R_LB <= r < R_CH and CI["FI"] <= c < CI["RC"]:
            return "taillamp" + s
        if c >= CI["RC"] and r >= R_LB:
            return "boot"
        return "body"
    if tag == "top":                                             # its rows are the ring's columns, its columns run out from the middle
        cc = r + NX
        if cc < CI["HR"]:
            return "bonnet"
        if CI["WB"] <= cc < CI["WT"] and c < NX - 1:
            return "glass_front"
        if CI["B1"] <= cc < GLASS_END and c < NX - 1:
            return "glass_rear"
        return "boot" if cc >= CI["FB"] else "body"
    if 1 <= r < SK - 2 and CI["GS"] <= c < CI["BF"]:
        return "doorglass" + s
    if 1 <= r < SK - 2 and CI["IN"] <= c < CI["BX"]:
        return "quarter" + s
    if CI["DF"] <= c < CI["DR"] and r < SK - 2:
        return "door" + s
    return "body"


skin.close(zone)
V, F, ZONES = skin.V, skin.F, skin.zones
seat, left, cell, along_skin = skin.seat, skin.left, skin.cell, skin.along
BACK = Vector((0, 1, 0))
HULL = BVHTree.FromPolygons([tuple(p) for p in V], [f[0] for f in F])


def paint(fi):
    """Paint, the dark band under the fence's edge, the belt's seal, the black between the side windows, the cowl."""
    _v, t, r, c, _s = F[fi]
    if t == "ring":
        if r == R_RG - 1 and CI["K"] <= c < CI["A1"]:
            return "LampDark"
        if r == R_BT and c < CI["SD"] or R_BB <= r < R_BT and c >= CI["FI"]:
            return "Trim"
    if t == "top" and r + NX == CI["HR"]:
        return "Trim"
    if t == "side":
        if r == 0 and CI["DF"] <= c < CI["BX"]:
            return "Trim"
        if 1 <= r < SK - 2 and (CI["BF"] <= c < CI["IN"] or CI["DF"] <= c < CI["GS"]):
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


def on_hood(x, y):
    p, n, _i, _d = HULL.ray_cast(Vector((x, y, 3)), Vector((0, 0, -1)))
    return p, n


def on_side(y, z):
    p, n, _i, _d = HULL.ray_cast(Vector((3, y, z)), Vector((-1, 0, 0)))
    return p, n


def blades(part, edge, n, proud, deep, m=1, fill=.62, mat="GrilleBar", plate=None, lip=.004, at=.12):
    """n louvres: edge(f, u) -> (point, normal), f across the stack, u along a blade. A blade stands 'proud' at its near edge and falls to
    'deep' at its far one, with a lip under the near edge. plate: (level, material) of the dark sheet behind them."""
    if plate:
        for i in range(m):
            q = [edge(f, u) for f, u in ((0, i / m), (0, (i + 1) / m), (1, (i + 1) / m), (1, i / m))]
            look_face(part, [p + a * plate[0] for p, a in q], plate[1], q[0][1])
    for k in range(n):
        f0 = (k + at) / n
        f1 = f0 + fill / n
        for i in range(m):
            a, b, c, d = edge(f0, i / m), edge(f0, (i + 1) / m), edge(f1, (i + 1) / m), edge(f1, i / m)
            q = [a[0] + a[1] * proud, b[0] + b[1] * proud, c[0] + c[1] * deep, d[0] + d[1] * deep]
            look_face(part, q, mat, a[1])
            look_face(part, [a[0] + a[1] * (proud - lip), b[0] + b[1] * (proud - lip), q[1], q[0]], mat, a[0] - d[0])


# ---- body -----------------------------------------------------------------------------------------------------------------
def body_back(fi):
    _v, t, r, c, _s = F[fi]
    if t == "ring" and not (CI["HR"] <= c < CI["B1"]):
        return "CarPaint"
    return "Interior"


def no_back(fi):
    _v, t, r, c, _s = F[fi]
    return t == "ring" and (CI["DF"] <= c < CI["DR"]) and r < R_AR


B = Part()
OPEN = [fi for z in ("glass_front", "glass_rear", "quarter_L", "quarter_R", "taillamp_L", "taillamp_R", "intake_L", "intake_R", "louvre_L", "louvre_R") for fi in ZONES[z]]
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

# ---- the intake before the rear wheel: a black frame with mesh in it, a bar across; the louvres beside the tail lamps ------
for s in ("L", "R"):
    ZI = ZONES["intake_" + s]
    skin.recess(B, ZI, .050, "LampDark", "Trim", inset=.014)
    pos, _b = skin.shrink(ZI, .012, only_shared=False)
    for fi in ZI:
        vs = F[fi][0]
        ps = [pos[v][0] - pos[v][1] * .008 for v in vs]
        flat_ = [(p.y * 1.25 + p.x * .5, p.z) for p in ps]
        B.face([B.vert(p) for p in ps], "LampMesh", [skin.CN[(fi, v)] for v in vs], True, ATLAS.mesh_uv(flat_))
    r_ = R_RG + 1                                                 # the bar between its two fields
    sx = 1 if s == "L" else -1
    cs = range(CI["DR"], CI["IN"] + 1)
    nn = [skin.FN[next(fi for fi in ZI if cell(fi) == (r_, min(c, CI["IN"] - 1)))] for c in cs]
    ps = [Vector((sx * G[r_][c].x, G[r_][c].y, G[r_][c].z)) for c in cs]
    for i in range(len(ps) - 1):
        for (z0, l0), (z1, l1) in (((-.016, -.012), (-.010, .001)), ((-.010, .001), (.010, .001)), ((.010, .001), (.016, -.012))):
            q = [ps[i] + nn[i] * l0 + Vector((0, 0, z0)), ps[i + 1] + nn[i + 1] * l0 + Vector((0, 0, z0)), ps[i + 1] + nn[i + 1] * l1 + Vector((0, 0, z1)), ps[i] + nn[i] * l1 + Vector((0, 0, z1))]
            look_face(B, q, "Trim", nn[i] + Vector((0, 0, z0 + z1)) * 40)

    ZV = ZONES["louvre_" + s]
    skin.recess(B, ZV, .040, "LampDark", "Trim", Vector((0, -1, 0)), inset=.009)
    q = [G[r][CI[n]] for r, n in ((R_CI, "FB"), (R_CI, "FI"), (R_CH, "FB"), (R_CH, "FI"))]
    q = [Vector((sx * p.x, p.y, p.z)) for p in q]
    mid = sum(q, Vector()) / 4
    q = [p + Vector((math.copysign(.0085, mid.x - p.x), 0, math.copysign(.009, mid.z - p.z))) for p in q]

    def edge(f, u, q=q):
        a, b = q[0].lerp(q[2], f), q[1].lerp(q[3], f)
        p = a.lerp(b, u)
        ys_ = [float(np.interp(p.z, [G[r][CI[n]].z for r in range(R_CI, R_CH + 1)], [G[r][CI[n]].y for r in range(R_CI, R_CH + 1)])) for n in ("FB", "FI")]
        return Vector((p.x, lerp(*ys_, u) - .007, p.z)), BACK
    blades(B, edge, 15, .000, -.022, fill=.70)

# ---- windows and tail lamps: units of their own, seated in rounded openings ---------------------------------------------
glass = {}
top_row = lambda cc: T[cc - NX]
for z, nm, foot, head in (("glass_front", "body_glass_front", top_row(CI["WB"])[0], top_row(CI["WT"])[0]), ("glass_rear", "body_glass_rear", top_row(GLASS_END)[0], top_row(CI["B1"])[0])):
    P = Part()
    row_ = [(p.x, p.dot((head - foot).normalized())) for p in top_row(CI["WB"])]
    foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
    skin.window(ZONES[z], B, P, skin.on_plane((1, 0, 0), head - foot), .006, .050, "CarPaint" if z == "glass_rear" else (lambda q: "Trim" if q[1] < foot_b(q[0]) + .03 else "CarPaint"),
                .015, .0045, band=.024, n=8, rows=4)
    glass[nm] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = (-.55, 0, .835)                                           # the side windows' tumblehome
Q, P = Part(), Part()
skin.window(left(ZONES["quarter_L"]), Q, P, skin.on_plane((0, 1, 0), LEAN), .005, lambda q: .040 if q[0] > 1.1 else .018, "Trim", .015, .0036, band=.005, n=7, rows=3)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
glass["body_glass_quarter_L"] = (P, lambda p: (p.y, p.z))
glass["body_glass_quarter_R"] = (fit.mirror(Part, P), lambda p: (p.y, p.z))
# behind the gap between the door's window and the quarter window: without it the sky shows through
col = [W[r][CI["DR"] - CI["WB"]] for r in range(0, SK - 1)]
for sx in (1, -1):
    for look in (1, -1):
        rows_ = [[B.vert((sx * (p.x - i_ - .002 * (look < 0)), p.y + d, p.z)) for d, i_ in ((-.030, .015), (.004, .015), (.004, .0015))] for p in col]
        for a_, b_ in zip(rows_, rows_[1:]):
            for k_ in (0, 1):
                q = [a_[k_], a_[k_ + 1], b_[k_ + 1], b_[k_]]
                B.face(q if sx * look > 0 else q[::-1], "LampDark" if look > 0 else "Interior", None, False)

RIGP = {}
BED = .0085                                                       # how far behind its pane the tail lamp's coloured fields lie
PANE = Part()


def tail_lamp(Q):
    st = seat(left(ZONES["taillamp_L"]), along_skin)
    L, tags = st.rounded(.004, .008)
    st.opening(Q, L, tags, "CarPaint", depth=.012)
    st.bead(Q, L, .0045, .0018, "Trim")
    N = st.inset(L, .0085)
    st.ring(Q, [(st.inset(L, .0042), .0004), (N, .0012), (st.inset(N, .0012), -BED - .0006)], "Trim")
    x0, x1 = N[:, 0].min(), N[:, 0].max()
    cut = x0 + .655 * (x1 - x0)

    def level(q, e, x, f, up=0.0):                               # the coloured fields, set back in the frame
        return -BED + up
    # the pane is crowned from its foot to its head: a flat upright one only ever mirrors the road, the round of this one takes the sky
    st.ladder(PANE, st.inset(N, .0004), 10, [0, .07, .20, .36, .5, .64, .80, .93, 1], "GlassTail",
              lambda q, e, x, f: -.0016 + .0095 * (1 - abs(2 * f - 1) ** 2.3) * sm(min(x - x0, x1 - x) / .035), exact=True)
    NET = dict(L=st.inset(N, .0004), n=10, rows=[0, .10, .485, .525, .90, 1], stops=(cut,))
    st.ladder(Q, L, 10, 2, "LampDark", lambda q, e, x, f: -BED - .0060, stops=(cut,))      # behind it, so no slit shows the sky
    top_ = -.0028
    st.ladder(Q, st.inset(N, .0006), 10, [.462, .482, .528, .548], "LampDark", lambda q, e, x, f: top_ if .47 < f < .54 else -BED - .0005, close=False)
    st.ladder(Q, mat="tail", level=level, uv=lambda a, f: ATLAS.uv("tail", a, f), **NET)
    for nm, want in (("Brake", lambda x, f: f < .5), ("TurnRear", lambda x, f: f > .5 and x < cut), ("Reverse", lambda x, f: f > .5 and x > cut)):
        P = Part()
        st.ladder(P, mat="LampShell", level=lambda q, e, x, f: -BED + .0026, keep=lambda x, f, want=want: want(x, f) and not .485 < f < .525, **NET)
        RIGP[nm] = P


Q = Part()
tail_lamp(Q)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))

# wheel arches: the skin's edge turned in, a liner, the inner wall
LIP_F = Part()                                                    # the front arches' turned-in edge along the chin: it comes off with it
for ax, c0, cm, c1, row in S.ARCH:
    r1 = RI[row]
    edge_ = [G[r][c0] for r in range(0, r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
    for sx in (1, -1):
        e0 = [B.vert((sx * p.x, p.y, p.z)) for p in edge_]
        e1 = [B.vert((sx * (p.x - .026), p.y, p.z)) for p in edge_]
        e1b = [B.vert((sx * (p.x - .026), p.y, p.z)) for p in edge_]
        e2 = [B.vert((sx * .520, ax + (p.y - ax) * 1.02, ZC + (p.z - ZC) * 1.02)) for p in edge_]
        for i in range(len(edge_) - 1):
            q = [e0[i], e0[i + 1], e1[i + 1], e1[i]]
            q2 = [e1b[i], e1b[i + 1], e2[i + 1], e2[i]]
            m = B.v
            c_ = (m[q[0]] + m[q[2]]) / 2
            inw = Vector((0, ax - c_.y, ZC - c_.z))
            if (m[q[1]] - m[q[0]]).cross(m[q[2]] - m[q[0]]).dot(inw) < 0:
                q.reverse()
            if (m[q2[1]] - m[q2[0]]).cross(m[q2[2]] - m[q2[0]]).dot(inw) < 0:
                q2.reverse()
            if ax < 0 and i < r1:
                LIP_F.face([LIP_F.vert(m[v]) for v in q], "CarPaint", None, False)
            else:
                B.face(q, "CarPaint", None, False)
            if ax < 0 and i < r1:                                # below the opening's corner it hangs behind the chin only
                LIP_F.face([LIP_F.vert(m[v]) for v in q2], "LampDark")
            else:
                B.face(q2, "LampDark")
            I_ = INF if ax < 0 else INR
            I_.face([I_.vert(m[i_]) for i_ in reversed(q2)], "CarPaint" if ax < 0 else "Underbody")      # the liner's other side
        inner = [B.v[i] for i in e2]
        for i, (a, b) in enumerate(zip(inner, inner[1:])):
            for flip, mt in ((False, "Underbody"), (True, "CarPaint" if ax < 0 else "Underbody")):
                I_ = (LIP_F if ax < 0 and i < r1 else B) if not flip else INF if ax < 0 else INR
                tri = [I_.vert(a), I_.vert(b), I_.vert((sx * .520, ax, ZC - .06))]
                n = (I_.v[tri[1]] - I_.v[tri[0]]).cross(I_.v[tri[2]] - I_.v[tri[0]])
                if (n.x * sx < 0) != flip:
                    tri.reverse()
                I_.face(tri, mt, None, False)


# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ---------------------------------------
Z_BAY, X_BAY, Y_RAD, Y_FW = 0.270, 0.500, -1.705, -0.700
_nose, _tail_y = S.across("bt"), S.across("rg", False)
nose = lambda x: _nose(abs(x))                                    # the skin at x, at the bumpers' height
tail = lambda x: _tail_y(abs(x))

g = Geo()
for sx in (1, -1):                                               # the bay's sides, strut towers
    rows = []
    for c in thin(range(NX, CI["HR"] + 1), 8):
        e = G[LAST][c]
        zt, y = e.z - 0.016, max(e.y, Y_RAD)
        rows.append([Vector((sx * x, y, z)) for x, z in ((e.x + 0.012, zt), (e.x - 0.035, zt - 0.006), (X_BAY + 0.005, min(0.700, zt - 0.045)), (X_BAY, Z_BAY))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
    zs = S.HOOD_Z(AXF) - 0.085
    g.cyl((sx * .560, AXF + .02, 0.70), (sx * .560, AXF + .02, zs), 0.096, "CarPaint", 10, r1=0.084, caps=False)
    g.cyl((sx * .560, AXF + .02, zs - .004), (sx * .560, AXF + .02, zs + .004), 0.080, "BeamSteel", 10)
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-.700, -.35, 0, .35, .700)] for y, z in ((.05, .872), (0, .74), (0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 2, 4, 6, 8)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, min(p.y + .05, Y_FW - .005), .872)) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam0 = both_row(lambda c, s: pt(R_CH, c, 0, .022, s) + Vector((0, 0, -.004)), 0, CI["FC"])
slam0 = thin(slam0, 9)
slam1 = [Vector((p.x * (0.97 if abs(p.x) > .5 else 1), max(Y_RAD, p.y + .02), .715)) for p in slam0]
sheet(g, [slam0, slam1, [Vector((p.x, p.y, .660)) for p in slam1]], "CarPaint", (0, .5, 1))
for s in (1, -1):                                                # radiator frame, legs, crush cans
    lo, hi = sorted((s * .450, s * .560))
    g.box((lo, Y_RAD - .016, .215), (hi, Y_RAD + .012, .715), "CarPaint")
    lo, hi = sorted((s * .400, s * .490))
    g.box((lo, Y_RAD + .010, .375), (hi, -1.420, .485), "CarPaint")
    g.box((lo + .005, nose(.45) + .099, .464), (hi - .005, Y_RAD - .016, .546), "EngineMetal")
g.box((-.560, Y_RAD - .030, .200), (.560, Y_RAD + .020, .248), "Chassis")
xs = np.linspace(-.600, .600, 9)
fs = g.sweep([Vector((x, nose(x) + .090, .505)) for x in xs], [(0.022, 0.046), (0.004, 0.012), (0.004, -0.012), (0.022, -0.046), (-0.018, -0.046), (-0.018, 0.046)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
INF.geo(g)
for s in (1, -1):                                                # radiator from the front, the fans from the engine's side
    a, b = sorted((0.0, s * .450))
    picture(INF, "rad", [(a, Y_RAD, .250), (b, Y_RAD, .250), (b, Y_RAD, .690), (a, Y_RAD, .690)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .262), (a, Y_RAD + .045, .262), (a, Y_RAD + .045, .690), (b, Y_RAD + .045, .690)], s < 0)
g = Geo()
g.box((-.440, Y_RAD + .030, .672), (.440, Y_RAD + .050, .704), "EngineBlock")
# the engine: five in a row, leaning; block, cam cover, plenum, manifold, a big turbo
ze = .742
g.box((-.110, -1.600, .300), (.110, -.900, ze - .090), "EngineBlock")
g.box((-.100, -1.590, ze - .090), (.100, -.910, ze - .004), "EngineCoverRed")
g.box((-.095, -1.632, .320), (.095, -1.600, ze - .060), "EnginePlastic")
g.cyl((-.235, -1.560, ze - .060), (-.235, -.940, ze - .060), .052, "EngineBright", 8)
for k in range(5):
    y = -1.530 + .140 * k
    g.box((-.215, y - .020, ze - .125), (-.095, y + .020, ze - .080), "EngineBlock")
    g.bar((.100, y, ze - .120), (.185, y, ze - .165), .036, .032, "EngineHeader")
g.box((.170, -1.560, ze - .200), (.215, -.950, ze - .145), "EngineHeader")
g.cyl((.265, -1.430, ze - .150), (.265, -1.300, ze - .150), .088, "EngineBright", 10)
g.tube([(.265, -1.430, ze - .080), (.280, -1.635, ze - .060), (-.220, -1.640, ze - .060), (-.235, -1.560, ze - .060)], .032, "EngineMetal", 6)
g.box((.340, -.960, .420), (.460, -.780, .610), "Battery")
g.box((-.440, -1.080, .440), (-.310, -.800, .660), "EnginePlastic")
INF.geo(g)
picture(INF, "cover", [(-.100, -1.590, ze), (.100, -1.590, ze), (.100, -.910, ze), (-.100, -.910, ze)])

# ---- behind the rear bumper and under the tail lid
Z_BOOT, XB, Y_BK = 0.430, .505, 1.420
bg = Geo()
for sx in (1, -1):
    sheet(bg, [[Vector((sx * x, y, z)) for y in (Y_BK, 1.90)] for x, z in ((.700, .900), (.600, .740), (XB, .715), (XB, Z_BOOT))], "BootLiner", lambda c, sx=sx: Vector((-sx, 0, .5)), other="CarPaint")
sheet(bg, [[Vector((x, Y_BK, z)) for x in (-XB, 0, XB)] for z in (.775, Z_BOOT)], "BootLiner", BACK)
bg.poly([(-.700, Y_BK, .772), (.700, Y_BK, .772), (.700, 1.905, .772), (-.700, 1.905, .772)], "BootLiner", (0, 0, -1))
bg.box((-XB, Y_BK, Z_BOOT - .006), (XB, 1.930, Z_BOOT), "BootLiner")
sill_ = [Vector((x, tail(x) - .034, .655)) for x in np.linspace(-.605, .605, 7)]
sheet(bg, [sill_, [Vector((p.x * .96, p.y - .055, .652)) for p in sill_], [Vector((max(-XB, min(XB, p.x)), 1.925, Z_BOOT)) for p in sill_]], "BootLiner", (0, -1, .6))
sheet(bg, [[Vector((x, tail(x) - .100, z)) for x in np.linspace(-.700, .700, 9)] for z in (.350, .580)], "CarPaint", BACK)
for s in (1, -1):
    lo, hi = sorted((s * .440, s * .550))
    bg.box((lo, tail(.5) - .102, .420), (hi, tail(.5) - .066, .530), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .050, .475)) for x in np.linspace(.640, -.640, 9)], [(.022, .046), (.004, .012), (.004, -.012), (.022, -.046), (-.018, -.046), (-.018, .046)], "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
INR.geo(bg)

# behind two gaps the sky shows through: they belong to the body, for the inner parts are not drawn until a panel is gone
g = Geo()
sheet(g, [both_row(lambda c, s: pt(R_LB, c, 0, in_, s) + Vector((0, 0, dz)), 0, CI["SD"]) for in_, dz in ((.017, .005), (.032, -.004), (.032, -.045))], "GrilleDark", (0, -1, 0))      # under the lamps
for s in (1, -1):                                                # the rear bumper's ends
    lo, hi = sorted((s * .735, s * .815))
    g.box((lo, 1.862, .346), (hi, 1.893, .560), "GrilleDark")
B.geo(g)
body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, m_ in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m_(PANE).build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels ---------------------------------------------------------------------------------------------------------------
P = skin.panel(ZONES["bonnet"], paint)


def hood_edge(y0, y1, xa0, xb0, xa1=None, xb1=None, slant=0.0):
    """A field on the bonnet from y0 (its rear edge) to y1: between xa0 and xb0 there, xa1 and xb1 at y1."""
    xa1, xb1 = xa0 if xa1 is None else xa1, xb0 if xb1 is None else xb1
    return lambda f, u: on_hood(lerp(lerp(xa0, xa1, f), lerp(xb0, xb1, f), u), lerp(y0, y1, f) + slant * (u - .5))


DARK = (.0022, "GrilleDark")
for s in (1, -1):
    blades(P, hood_edge(-.735, -.865, s * .140, s * .400), 7, .0060, .0026, m=2, mat="Trim", plate=DARK)                              # at the back, hot air out
    blades(P, hood_edge(-1.340, -1.530, s * .064, s * .074, s * .036, s * .200), 7, .0045, .0026, mat="Trim", plate=DARK)              # the triangles
    e_ = Part()                                                   # the low bulges over the bonnet's edges
    cx, cy, rx, ry = s * .515, -1.005, .046, .115
    ring_ = [[on_hood(cx + rx * k * math.cos(a), cy + ry * k * math.sin(a))[0] + Vector((0, 0, h)) for a in np.linspace(0, 2 * math.pi, 13)[:-1]] for k, h in ((1, -.001), (.80, .010), (.45, .018))]
    ix = [[e_.vert(p) for p in r] for r in ring_] + [[e_.vert(on_hood(cx, cy)[0] + Vector((0, 0, .021)))] * 12]
    for a, b in zip(ix, ix[1:]):
        for i in range(12):
            j = (i + 1) % 12
            f_ = [a[i], a[j], b[j], b[i]] if b[i] != b[j] else [a[i], a[j], b[i]]
            e_.face(f_, "CarPaint")
    fit.absorb(P, e_)
blades(P, hood_edge(-1.345, -1.450, -.046, .046, -.004, .004), 4, .0045, .0026, mat="Trim", plate=DARK)
for k in range(5):                                                # five slanted gills on the right
    y = -1.180 - .092 * k
    blades(P, hood_edge(y, y - .044, -.500, -.632, slant=-.060), 1, .0125, .0012, fill=.86, at=.10, mat="CarPaint", plate=DARK, lip=.010)
q = [on_hood(x, y) for x, y in ((-.430, -1.735), (-.200, -1.752), (-.200, -1.655), (-.430, -1.640))]                              # the fresh air mesh
look_face(P, [p + n * .0022 for p, n in q], "GrilleDark", Vector((0, 0, 1)))
ps = [p + n * .0040 for p, n in q]
P.face([P.vert(p) for p in ps], "LampMesh", None, False, ATLAS.mesh_uv([(p.x, p.y) for p in ps]))
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")


def tray(g, row, ax0, ax1):
    """The flat underside between a run of the ring's lowest points."""
    pts = sorted([p for p in row if p is not None and p.x > .10 and ax0 - .03 <= p.y <= ax1 + .02], key=lambda p: p.y)
    keep_ = [pts[0]]
    for p in pts[1:]:
        if p.y - keep_[-1].y > .004:
            keep_.append(p)
    if len(keep_) > 1:
        g.grid([[(-p.x + .004, p.y, p.z + .010) for p in keep_], [(p.x - .004, p.y, p.z + .010) for p in keep_]], "Underbody", (0, 0, -1), smooth=False)


# front bumper: the band with its mesh openings and the indicators round its corners, the chin and the fences
ZF = ZONES["bumper_front"]
mid_row = R_BB + 1
up_mesh = [fi for fi in ZF if cell(fi)[0] == mid_row and (cell(fi)[1] < 3 or CI["F1"] <= cell(fi)[1] < CI["L0"] + 2)]
up_turn = [fi for fi in ZF if cell(fi)[0] == mid_row and CI["FC"] <= cell(fi)[1] < CI["SD"]]
hole = set(up_mesh + up_turn)
P = Part()
with skin.holes(hole):
    skin.skin_part(P, [fi for fi in ZF if fi not in hole], paint, back="PanelCavity", flange=.010)
skin.recess(P, up_mesh, .060, "LampDark", "Trim", BACK, inset=.004)
for fi in up_mesh:
    vs = F[fi][0]
    P.face([P.vert(V[v] + BACK * .010) for v in vs], "LampMesh", [skin.CN[(fi, v)] for v in vs], True, ATLAS.mesh_uv([(V[v].x, V[v].z) for v in vs]))


def turn_signal(Q):
    st = seat(left(up_turn), along_skin)
    L, tags = st.rounded(.004, .009)
    st.opening(Q, L, tags, "CarPaint", depth=.012)
    st.bead(Q, L, .0035, .0010, "Trim", sink=.006)
    N = st.inset(L, .0030)
    cut = S.col_s(CI["K"], 0)

    def level(q, e, x, f, up=0.0):
        return -.0025 + .0045 * sm(e / .008) + up
    st.ladder(Q, N, 8, [0, .2, .8, 1], "turn", level, uv=lambda a, f: ATLAS.uv("turn", a, f), stops=(cut,))
    for nm, want in (("TurnFront", lambda x: x < cut), ("TurnSide", lambda x: x > cut)):
        P_ = RIGP[nm] = Part()
        st.ladder(P_, N, 8, [0, .2, .8, 1], "LampShell", glow(level), stops=(cut,), keep=lambda x, f, want=want: want(x))


Q = Part()
turn_signal(Q)
fit.absorb(P, Q)
fit.absorb(P, fit.mirror(Part, Q))
fit.absorb(P, LIP_F)
k = Part()                                                       # its openings from behind
for fi in up_mesh + up_turn:
    k.face([k.vert(V[v] + BACK * (.066 if fi in up_mesh else .030)) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k)
g = Geo()                                                        # the chin's underside goes with it: a shorter bumper brings its own
tray(g, G[0], -2.11, AXF - RA)
P.geo(g)
P.build("body_panel_bumper_front", body)

# rear bumper: the mesh strip across it
ZR_ = ZONES["bumper_rear"]
strip = [fi for fi in ZR_ if cell(fi)[0] in (R_AR, R_AR + 1) and cell(fi)[1] >= CI["RC"] + 1]
P = Part()
with skin.holes(strip):
    skin.skin_part(P, [fi for fi in ZR_ if fi not in set(strip)], paint, back="PanelCavity")
skin.recess(P, strip, .030, "LampDark", "Trim", -BACK, inset=.004)
for fi in strip:
    vs = F[fi][0]
    P.face([P.vert(V[v] - BACK * .008) for v in vs], "LampMesh", [skin.CN[(fi, v)] for v in vs], True, ATLAS.mesh_uv([(V[v].x, V[v].z) for v in vs]))
k = Part()
for fi in strip:
    k.face([k.vert(V[v] - BACK * .034) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k)
P.build("body_panel_bumper_rear", body)

# the tail lid: two black louvred panels between the lamps
vent = [fi for fi in ZONES["boot"] if F[fi][1] == "ring" and R_LB < cell(fi)[0] < R_CH - 1 and CI["R1"] <= cell(fi)[1] < CI["RM"]]
P = Part()
with skin.holes(ZONES["taillamp_L"] + ZONES["taillamp_R"] + vent):
    skin.skin_part(P, [fi for fi in ZONES["boot"] if fi not in set(vent)], paint, back="PanelCavity")


def tail_vent(Q):
    st = seat(left(vent), along_skin)
    L, tags = st.rounded(.002, .036)
    st.opening(Q, L, tags, "CarPaint", depth=.012)
    st.bead(Q, L, .0060, .0024, "Trim")
    st.wall(Q, st.inset(L, .004), -BACK, [(0, .002), (0, .034)], "Trim")
    st.ladder(Q, st.inset(L, .003), 5, 2, "LampDark", lambda q, e, x, f: -.034)
    M = st.inset(L, .0055)
    b0, b1 = M[:, 1].min(), M[:, 1].max()
    turn_ = M[:, ::-1]

    def edge(f, u):
        b = lerp(b0 + .004, b1 - .004, f)
        a = st.span(turn_, b)
        return st.lift(np.array((lerp(a[0], a[1], u), b)))
    blades(Q, edge, 9, -.002, -.020, m=5, fill=.66)
    x_ = [float(np.quantile(M[:, 0], .0)) + k_ * float(np.ptp(M[:, 0])) for k_ in (.34, .67)]
    for a in x_:                                                 # the uprights that hold the blades
        ps = [st.lift(np.array((a + d, b)))[0] + BACK * l for b in (b0 + .002, b1 - .002) for d, l in ((-.004, .0004), (.004, .0004))]
        look_face(Q, [ps[0], ps[1], ps[3], ps[2]], "GrilleBar", BACK)
    kb = Part()
    st.ladder(kb, st.inset(L, .002), 4, 1, "PanelCavity", lambda q, e, x, f: -.038)
    kb.f = [f[::-1] for f in kb.f]
    fit.absorb(Q, kb)


Q = Part()
tail_vent(Q)
fit.absorb(P, Q)
fit.absorb(P, fit.mirror(Part, Q))
P.build("body_panel_boot", body)

# the wing: a deep blade that turns up at its end, between two tall plates that stand on the tail
g = Geo()
XW = .618
low = lambda y: on_hood(XW, y)[0].z - .004
plate_ = [(2.000, low(2.0)), (2.108, 1.160), (2.110, 1.372), (2.100, 1.386), (2.020, 1.364), (1.900, 1.334), (1.780, 1.290), (1.680, 1.234), (1.610, 1.172), (1.572, low(1.572)), (1.700, low(1.70)), (1.850, low(1.85))]
for s in (1, -1):
    g.prism(plate_, "CarPaint", (s * XW - .007, 0, 0), (0, 1, 0), (0, 0, 1), .014)
wing = [(1.670, 1.196), (1.690, 1.210), (1.760, 1.222), (1.860, 1.224), (1.950, 1.238), (2.020, 1.272), (2.070, 1.318), (2.100, 1.366), (2.107, 1.362),
        (2.080, 1.302), (2.032, 1.250), (1.960, 1.212), (1.860, 1.194), (1.740, 1.188)]
g.prism(wing, "CarPaint", (-XW + .006, 0, 0), (0, 1, 0), (0, 0, 1), 2 * XW - .012)
g.shade(38)
Part().geo(g).build("body_panel_boot_spoiler", body)

# doors with their glass
for s, sx in (("L", 1), ("R", -1)):
    P = Part()
    with skin.holes(ZONES["doorglass_" + s]):
        skin.skin_part(P, ZONES["door_" + s], paint, back=lambda fi: "Interior")
    if s == "L":
        DQ, DG = Part(), Part()
        skin.window(ZONES["doorglass_L"], DQ, DG, skin.on_plane((0, 1, 0), LEAN), .004, .016, "Trim", .015, .0036, turn=16.0, n=9, rows=3)
    fit.absorb(P, DQ if s == "L" else fit.mirror(Part, DQ))
    gl = DG if s == "L" else fit.mirror(Part, DG)
    g = Geo()
    y0, z0 = .455, .800
    x0 = on_side(y0, z0)[0].x
    g.rbox((sx * (x0 - .020), y0 - .080, z0 - .020), (sx * (x0 + .0035), y0 + .080, z0 + .020), "Trim", .003, 1)
    g.rbox((sx * (x0 - .012), y0 - .070, z0 - .004), (sx * (x0 + .0085), y0 + .070, z0 + .014), "TrimGrey", .004, 1)
    P.geo(g)
    g = Geo()                                                    # the door's card inside
    lo, hi = sorted((sx * .742, sx * .705))
    g.box((lo, -.44, .420), (hi, .50, .480), "Dash")
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    gl.build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

# grille: nine thin bars across a black opening
P = Part()
skin.recess(P, ZONES["grille"], 0.034, "GrilleDark", "Trim", BACK, inset=0.007)
k = Part()
for fi in ZONES["grille"]:
    k.face([k.vert(V[v] + BACK * .038) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.3))
g = Geo()
z0_, z1_ = G[R_LB][0].z + .014, G[R_CH][0].z - .010
for i in range(9):
    z = lerp(z0_, z1_, (i + .5) / 9)
    f = (z - G[R_LB][0].z) / (G[R_CH][0].z - G[R_LB][0].z)
    path = both_row(lambda c, s: (lambda a, b: Vector((s * a.lerp(b, f).x, a.lerp(b, f).y + .006, z)))(G[R_LB][c], G[R_CH][c]), 0, CI["L0"])
    path[0].x += .006
    path[-1].x -= .006
    g.shade(30, g.sweep(path, [(-.012, -.0050), (.0030, -.0042), (.0030, .0042), (-.012, .0050)], "GrilleBar", up=(0, 0, 1)))
P.geo(g)
P.build("body_panel_grille", body)

# head lamps: a square lamp in a black surround that runs round the corner
H, L_ = Part(), Part()
zl = left(ZONES["headlamp_L"])
main = [fi for fi in zl if cell(fi)[1] < CI["FC"] and R_LB < cell(fi)[0] < R_CH - 1]
with skin.holes(main):
    skin.skin_part(H, [fi for fi in zl if fi not in set(main)], "Trim", back="PanelCavity")
st = seat(main, along_skin)
L, tags = st.rounded(.006, .014)
st.opening(H, L, tags, "Trim", depth=.010)
st.bead(H, L, .0045, .0026, "TrimGrey", sink=.004)
st.wall(H, L, BACK, [(.0040, .002), (.0100, .014)], "LampBlack")
st.wall(H, L, BACK, [(.0100, .014), (.0240, .052)], "LampSilver")
M = st.inset(L, .0235)
st.ladder(H, M, 4, 2, "lamp", lambda q, e, x, f: .052, go=BACK, close=False, uv=lambda a, f: ATLAS.uv("lamp", a, f))
st.ladder(H, st.inset(L, .002), 3, 1, "PanelCavity", lambda q, e, x, f: .058, go=BACK, close=False)
for i in range(1, 1 + sum(1 for m in H.mat[-12:] if m == "PanelCavity")):
    if H.mat[-i] == "PanelCavity":
        H.f[-i].reverse()
g = Geo()
cen = st.lift(M.mean(0))[0]
g.dome((cen.x, cen.y + .050, cen.z), (0, -1, 0), .017, .012, "LampLens", 12, 3)
H.geo(g)
N = st.inset(L, .0036)


def lens(q, e, x, f, up=0.0):
    return -.0012 + .0050 * sm(e / .014) + up


LENS = dict(L=N, n=7, rows=[0, .08, .5, .92, 1])
st.ladder(L_, mat="GlassLamp", level=lens, exact=True, **LENS)
RIGP["Headlight"] = Part()
st.ladder(RIGP["Headlight"], mat="LampShell", level=glow(lens), exact=True, **LENS)
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))
rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# mirrors: small and round, on the window's front corner
g = Geo()
x0, x1, y0, y1, z0, z1 = .785, .930, -.415, -.315, .925, 1.020
m_ = Geo()
m_.rbox((x0, y0, z0), (x1, y1, z1), "Trim", .034, 2)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in m_.bm.verts:
    t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
    k = lerp(.62, 1.0, t ** .5)
    v.co.x, v.co.z = cx + (v.co.x - cx) * k, cz + (v.co.z - cz) * k
    v.co.y += .16 * (v.co.x - x0)
m_.shade(50)
g.stamp(m_)
m_.bm.free()
out = [(p.x, p.y) for p in sk.round_poly([(x0 + .014, z0 + .012), (x1 - .014, z0 + .012), (x1 - .014, z1 - .012), (x0 + .014, z1 - .012)], [.026] * 4, 3)]
g.poly([(a, y1 + .0015 + .16 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
g.bar((.745, -.390, .935), (x0 + .03, -.370, .955), .060, .034, "Trim", (0, 0, 1), .012)
cp.side_pair(g, "body_panel_mirror", body)

# small parts on the body
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.50, -.545), (.17, -.520), blade=.50)
cp.wiper(d, SG, (-.08, -.590), (-.40, -.515), blade=.46)
d.rbox((-.620, 1.560, .200), (-.300, 1.880, .330), "Exhaust", .045, 1)
P = Part().geo(d)
for sx in (1, -1):                                                # the slotted strip on the shoulder behind the side window
    def strip_(y0, y1, z0, z1, lift, mat):
        q = [on_side(y, z + (y - 1.38) * .062) for y, z in ((y0, z0), (y1, z0), (y1, z1), (y0, z1))]
        q = [p + n * lift for p, n in q]
        look_face(P, [Vector((sx * p.x, p.y, p.z)) for p in q], mat, Vector((sx, 0, 0)))
    for i in range(6):
        strip_(1.385 + .065 * i, 1.385 + .065 * (i + 1), .926, .960, .0040, "LampDark")
        strip_(1.390 + .065 * i, 1.445 + .065 * i, .935, .951, .0056, "GrilleBar")
    ring_ = sk.round_poly([(1.300, 1.030), (1.560, 1.030), (1.575, 1.085), (1.440, 1.150), (1.270, 1.160), (1.240, 1.120)], [.030] * 6, 3)      # the dark panel in the rear pillar
    ring_ = [on_side(p.x, p.y) for p in ring_]
    mid_ = on_side(1.400, 1.095)
    for a, b in zip(ring_, ring_[1:] + ring_[:1]):
        tri = [Vector((sx * q.x, q.y, q.z)) for q in (mid_[0] + mid_[1] * .004, a[0] + a[1] * .004, b[0] + b[1] * .004)]
        if (tri[1] - tri[0]).cross(tri[2] - tri[0]).x * sx < 0:
            tri.reverse()
        P.face([P.vert(q) for q in tri], "LampDark", None, True)
P.build("body_details", body)
d = Geo()                                                        # the tail pipe by itself: the garage changes it
TIP = (-.450, 2.005, .300)
cp.exhaust_tip(d, TIP, r=.040, length=.17, N=12)
Part().geo(d).build("body_exhaust", body)
cp.exhaust_mouth(1, TIP, .040, body)

# ---- cabin: two bucket seats, a cage, bare metal behind them ----------------------------------------------------------------
it = Geo()
ZFL, YF, YB, ZS = .255, -.690, .985, .775
it.poly([(-.70, YF, ZFL), (.70, YF, ZFL), (.70, .785, ZFL), (.506, .785, ZFL), (.506, YB, ZFL), (-.506, YB, ZFL), (-.506, .785, ZFL), (-.70, .785, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * .690, y, ZFL) for y in (YF, -.50)], [(s * .690, y, .872) for y in (YF, -.50)]], "Interior", (-s, 0, 0))
    it.grid([[(s * .700, y, ZFL) for y in (-.52, 0, .60)], [(s * .742, y, .345) for y in (-.52, 0, .60)]], "Interior", (-s, 0, 0))
    low_ = [(.700, .59), (.700, .785), (.506, .785), (.506, YB)]
    it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .715) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
    it.poly([(s * .506, .785, .715), (s * .742, .785, .715), (s * .742, YB, .715), (s * .506, YB, .715)], "Interior", (0, 0, 1))
    it.poly([(s * .700, .59, .700), (s * .700, .785, .715), (s * .742, .785, .715), (s * .742, .59, .715)], "Interior", (0, 0, 1))
    it.grid([[(s * .742, y, .705) for y in (.59, .80, YB, 1.40)], [(s * .742, y, .905) for y in (.59, .80, YB, 1.40)]], "Interior", (-s, 0, 0))
    it.rbox((s * .722, -.50, .318), (s * .790, .56, .336), "Trim", .006, 1)                                          # sill plate
it.poly([(-.742, YB, ZFL + .10), (.742, YB, ZFL + .10), (.742, YB, ZS), (-.742, YB, ZS)], "Interior", (0, -1, 0))
it.poly([(-.506, YB, ZFL), (.506, YB, ZFL), (.506, YB, ZFL + .10), (-.506, YB, ZFL + .10)], "Interior", (0, -1, 0))
it.poly([(-.742, YB, ZS), (.742, YB, ZS), (.742, 1.40, ZS), (.700, 1.90, ZS), (-.700, 1.90, ZS), (-.742, 1.40, ZS)], "Interior", (0, 0, 1))
cp.dashboard(it, -.655, -.300, .872, .69, .48, cluster_x=.35)
cp.steering_wheel(it, (.35, -.170, .800), tilt=20.0, r=.170, spokes=3, column=.18)
for s in (1, -1):
    cp.seat(it, s * .35, .015, .430, w=.48, cushion=.46, back_h=.60, recline=17.0, bolster=.065)
    for dx in (-.075, .075):                                      # the harness
        it.bar((s * .35 + dx, .440, .905), (s * .35 + dx * .6, .345, .520), .045, .006, "Belt", (0, -1, .2))
it.rbox((-.075, -.36, ZFL), (.075, .50, .400), "Dash", .03)
cp.gear_lever(it, 0.0, -.02, .400, h=.16)
cp.rearview_mirror(it, (0.0, .010, 1.262))
CR = .0185
it.tube([(-.640, .660, .300), (-.640, .655, .900), (-.470, .640, 1.225), (-.420, .640, 1.262), (.420, .640, 1.262), (.470, .640, 1.225), (.640, .655, .900), (.640, .660, .300)], CR, "Cage", 6)
it.tube([(-.600, .655, .940), (.440, .645, 1.240)], CR, "Cage", 6)
it.tube([(-.640, .655, .860), (.640, .655, .860)], CR, "Cage", 6)
for s in (1, -1):
    it.tube([(s * .470, .640, 1.225), (s * .466, .100, 1.236), (s * .470, .000, 1.210), (s * .655, -.440, .900), (s * .670, -.470, .300)], CR, "Cage", 6)
    it.tube([(s * .455, .640, 1.232), (s * .545, 1.500, .790)], CR, "Cage", 6)
it.cyl((.180, 1.180, ZS + .055), (-.180, 1.180, ZS + .055), .055, "CapRed", 10)                                       # the extinguisher
it.to_object("body_interior", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
zu = .200
for ax0, ax1 in ((AXF + RA, AXR - RA), (AXR + RA, 2.0)):
    tray(u_, G[0], ax0, ax1)
for ax in (AXF, AXR):
    u_.poly([(-.52, ax - RA, zu), (.52, ax - RA, zu), (.52, ax + RA, zu), (-.52, ax + RA, zu)], "Underbody", (0, 0, -1))
u_.rbox((-.15, -1.40, .130), (.15, -.95, .195), "Chassis", .03)
u_.rbox((-.11, -.95, .135), (.11, -.50, .195), "Chassis", .03)
u_.cyl((0, -.50, .165), (0, AXR - .12, .175), .030, "Chassis", 6)
u_.ball((0, AXR, .195), .080, "Chassis", 8, 4)
for s in (1, -1):
    for ax in (AXF, AXR):                                         # driven at both ends
        u_.cyl((s * .08, ax, .200), (s * .70, ax, WR), .022, "Chassis", 8)
        u_.cyl((s * .42, ax + .16, .195), (s * .69, ax, WR - .11), .024, "Chassis", 8)
u_.tube([(.18, -.95, .155), (.22, -.55, .155), (-.25, .10, .155), (-.25, .95, .155), (-.40, 1.40, .230), (-.45, 1.60, .265)], .030, "Exhaust", 6)
Part().geo(u_).build("body_under", body)

# ---- wheels: a cast disc with five tapered windows ------------------------------------------------------------------------
WW, RIM = .255, .212
af = cw.flange_a(WW)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="TrimGrey", tyre=dict(grooves=0, bulge=.007), valve=False,
             disc=dict(r=.145, a=af - .085, th=.022), caliper=dict(mat="Caliper"),
             face=[dict(kind="disc", mat="Rim", wall="TrimGrey", back_mat="TrimGrey", N=40, th=.018, angle=30,
                        prof=[(af - .034, 0.0), (af - .034, .060), (af - .028, .070), (af - .028, .181), (af - .040, .193), (af - .044, RIM - .006)],
                        holes=dict(n=5, shape="trapezoid", r0=.090, r1=.173, w0=.018, w1=.056, fillet=.011, phase=90.0)),
                   dict(kind="cap", r=.026, a=af - .034, h=.007, mat="TrimGrey", shape="flat"),
                   dict(kind="lugs", n=5, r=.045, a=af - .034, mat="BeamSteel", size=.008, h=.010, phase=54.0)])
cw.add_wheels(root, wheel, wheel, .7655, .7755, AXF, AXR)
for o in root.children_recursive:                                 # the hat and the caliper's bolts to the atlas: one material less
    if o.type == 'MESH':
        for i, m in enumerate(o.data.materials):
            if m.name in ("RimShade", "RimDark"):
                o.data.materials[i] = cp.M["TrimGrey"]

DIAL = (.35, .872 + .022)                                        # between the dials, and their height (cp.dashboard)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.44)
cg.save(OUT)
