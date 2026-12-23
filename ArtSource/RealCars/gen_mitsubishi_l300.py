"""
The cab-over minibus of the eighties (mitsubishi-l300): long wheelbase, raised roof. Built from nothing:

  blender -b --python gen_mitsubishi_l300.py -- <out .blend>

mitsubishi_l300_shell.py holds the outer skin: one grid of quads whose lines are the car's own part lines. Here the grid is divided into
parts along those lines (cargrid.py). What is this car's own: no bonnet but a service flap under the screen (the panel the game calls the
bonnet); a grey frame across the nose with the grille sunk between two square lamps, the indicator over the clear side light at each corner;
a sliding door on either side with its rail behind it; an upright tail lamp at each corner beside a high tailgate. No badges, no lettering.
Game-ready: one texture (caratlas.py, mitsubishi-l300.png beside the .blend) and ten materials.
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
import mitsubishi_l300_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from mitsubishi_l300_shell import CI, RI, NX, NR, NC, JS, AXF, AXR, WR, ZC, AW, AH

Geo = cp.Geo
NAME = "mitsubishi-l300"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
FIELD = (.250, .690)                                             # the tail lamp's fields from below: clear, red, amber
CLEAR = .20                                                      # ... the clear one begins this far in from the car's side


class Mine(Atlas):
    def _lamp(self, s, t):
        """The square head lamp's inside: a bright bowl in upright flutes, the bulb's cap in its middle."""
        x, y = (s - .5) * 1.33, t - .5
        r = np.hypot(x, y)
        v = .34 + .15 * (np.sin(s * np.pi * 2 * 15) > 0) + .30 * np.exp(-(r / .26) ** 2)
        v = v * np.where(t > .5, .84, 1.10) * (.94 + .10 * (np.sin(t * np.pi * 2 * 4) > 0))
        box = np.maximum(np.abs(s - .5) * 2, np.abs(t - .5) * 2)
        v = v * (1 - .62 * np.clip(box, 0, 1) ** 4)
        c = v[..., None] * np.array((.97, 1.0, 1.03))
        c = self._mix(c, (.10, .10, .11), self._band(r, .085, .108, .010))
        c = self._mix(c, (.62, .63, .65), 1 - self._step(r, .085, .010))
        return self._mix(c, (.20, .20, .21), 1 - self._step(r, .036, .010))

    def _amber(self, s, t):
        v = .84 + .20 * (np.sin(s * np.pi * 2 * 13) > 0) + .22 * np.exp(-((s - .5) / .26) ** 2 - ((t - .5) / .32) ** 2)
        return np.array((.80, .19, .010)) * v[..., None]

    def _tail(self, s, t):
        """From above: amber, red, at the foot the clear reversing light with a red end. s 0 at the car's side."""
        rib = self._prisms(s * 2.2, t * 3.4, 6)
        amber, red, clear = (np.array(c) * rib[..., None] for c in ((.80, .185, .010), (.50, .010, .010), (.58, .58, .60)))
        c = self._mix(red, amber, self._step(t, FIELD[1], .010))
        c = self._mix(c, clear, (1 - self._step(t, FIELD[0], .010)) * self._step(s, CLEAR, .012))
        for z in (.13, .47, .845):
            c = c * (1 + .42 * np.exp(-((s - .55) / .30) ** 2 - ((t - z) / .11) ** 2))[..., None]
        line = np.maximum(self._band(t, FIELD[0] - .008, FIELD[0] + .008, .006), self._band(t, FIELD[1] - .008, FIELD[1] + .008, .006))
        return self._mix(c, (.045, .010, .008), line * .9)


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.026, 0.027, 0.029), 0.0, 0.70), Gloss=((0.0065, 0.0065, 0.0075), 0.0, 0.2), Frame=((.205, .212, .222), 0.0, .45),
             BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), Seat=((0.105, 0.098, 0.090), 0.0, 0.80), Silver=((.46, .47, .49), 0.0, .3), RedLens=((.50, .010, .010), 0.0, .3),
             Slat=((.040, .041, .044), 0.0, .5))
hl.materials()
cp.mat("GlassTail", (.80, .78, .76), 0.0, .05, .16)                 # the tail lamps' clear pane over the coloured fields; it cracks by itself
root = cp.empty(NAME)
LAST = NR - 1
R_LI, R_RB, R_RC, R_T0, R_T1, R_LB, R_LT, R_WA, R_BE, R_B1, R_WT, R_DT = (RI[k] for k in ("li", "rb", "rc", "tr0", "tr1", "lb", "lt", "wa", "be", "be1", "wt", "dt"))

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------
G = S.ring()
T = S.roof(G)
skin = cg.Skin(S)
skin.ring = G
skin.add(G, "ring")
skin.add(T, "roof")
for r_ in (R_T0, R_T1):
    skin.sharpen([p for p in G[r_] if p is not None])
skin.sharpen([G[R_LI][c] for c in range(NC) if G[R_LI][c] is not None])
for r_ in (R_RB, R_RC):
    skin.sharpen([G[r_][c] for c in range(CI["RB"], NC)])
skin.sharpen(G[R_BE])
skin.sharpen(G[LAST])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "roof":
        return "body"
    if c < CI["LE"]:
        if r < R_T1:
            return "bumper_front"
        if R_LB <= r < R_LT:
            return "grille" if c < CI["HI"] else "headlamp" + s
        if R_LT <= r < R_BE and c < CI["HO"]:
            return "bonnet"
        if R_B1 <= r < R_WT and c < CI["FE"]:
            return "glass_front"
        return "body"
    if c >= CI["RC"]:
        if r < R_RC:
            return "bumper_rear"
        if R_RC <= r < R_DT:
            return "glass_rear" if c >= CI["RG"] and R_B1 <= r < R_WT else "boot"
        return "body"
    if c >= CI["RB"] and r < R_RC:
        return "bumper_rear"
    if c >= CI["TC"] and R_LB <= r < R_LT:
        return "taillamp" + s
    if R_B1 <= r < R_WT:
        for a, b, n in (("GA", "GB", "doorglass"), ("SA", "SB", "slideglass"), ("QA", "QB", "quarterglass")):
            if CI[a] <= c < CI[b]:
                return n + s
    if CI["DF"] <= c < CI["A1"] and r < R_DT and (r >= R_T1 or R_LI <= r and c < CI["A0"]):
        return "door" + s
    if CI["S0"] <= c < CI["S1"] and R_LI <= r < R_DT:
        return "rdoor" + s
    return "body"


skin.close(zone)
V, F, ZONES = skin.V, skin.F, skin.zones
seat, left, cell = skin.seat, skin.left, skin.cell
BACK = Vector((0, 1, 0))
AT = {}
for r_ in range(NR):
    for c_ in range(NC):
        if G[r_][c_] is not None:
            for sx in (1, -1):
                AT.setdefault(skin.vid((sx * G[r_][c_].x, G[r_][c_].y, G[r_][c_].z)), (r_, c_, sx))
BVH = BVHTree.FromPolygons([tuple(v) for v in V], [f[0] for f in F])


def whole(v, fi):
    """A ring point laid flat, both sides of the car at once: length round the car from its own end (right side negative), height."""
    r, c, sx = AT[v]
    k = 0 if c < NC / 2 else NC - 1
    a = sum((Vector((G[r][i + 1].x - G[r][i].x, G[r][i + 1].y - G[r][i].y)).length for i in range(min(c, k), max(c, k))), 0.0)
    return sx * a, V[v].z


def hit(at, way):
    p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 6.0)
    return p, (n if n.dot(Vector(way)) < 0 else -n)


def side_x(y, z):
    return hit((3, y, z), (-1, 0, 0))[0].x


def paint(fi):
    _v, t, r, c, _s = F[fi]
    if t == "ring" and (r < R_LI):
        return "TrimGrey"
    return "CarPaint"


def twice(dst, fn):
    """Builds fn(part) on the left into dst, and its mirror image."""
    Q = Part()
    fn(Q)
    fit.absorb(dst, Q)
    fit.absorb(dst, fit.mirror(Part, Q))


# ---- body -----------------------------------------------------------------------------------------------------------------
def body_back(fi):
    _v, t, r, c, _s = F[fi]
    return "CarPaint" if t == "ring" and (c < CI["LE"] and r < R_WA) else "Interior"


def at_rear(fi):
    """Cells behind the front doors' pillars, and the raised roof: body_rear, which another body (the pickup's bed) can take the place of."""
    _v, t, r, c, _s = F[fi]
    return t == "roof" or c >= CI["S0"]


SEAM = cg.Mono([(p.z, p.y) for p in (G[r][CI["S0"]] for r in range(NR))])                        # the line between the two, y at z


def split(P):
    """A part's faces before and behind that line -> (front, rear). The raised roof is all rear."""
    out = Part(), Part()
    ix = {}, {}
    for f, n, m, sm_, t in zip(P.f, P.n, P.mat, P.smooth, P.tex):
        c = sum((P.v[i] for i in f), Vector()) / len(f)
        k = int(c.y > SEAM(max(G[0][CI["S0"]].z, min(G[LAST][CI["S0"]].z, c.z))) + .0005 or c.z > gutter_z(c.y) + .004)
        for i in f:
            if i not in ix[k]:
                ix[k][i] = out[k].vert(P.v[i])
        out[k].face([ix[k][i] for i in f], m, n, sm_, t)
    return out


def gutter_z(y):
    """The gutter's height at y; before the screen's head its height there."""
    return G[LAST][0].z if y < G[LAST][CI["LE"]].y else G[LAST][CI["DF"]].z + .004


B = Part()
INF, INR, _bc, _bcr = Part(), Part(), Part(), Part()
WIN = ["%s_%s" % (n, s) for n in ("slideglass", "quarterglass", "doorglass", "taillamp") for s in "LR"]
OPEN = [fi for z in ["glass_front", "glass_rear"] + WIN for fi in ZONES[z]]
with skin.holes(OPEN):
    POS = skin.skin_part(B, ZONES["body"], paint, flange=0.018, wall_mat="LampDark", back=body_back, back_to=lambda fi: _bcr if at_rear(fi) else _bc)
fit.absorb(B, _bc.coarse(.4))
fit.absorb(B, _bcr.coarse(.4))

# behind the gap between front door and pillar, sliding door and pillar, and round the tailgate: dark strips, else the sky shows through
def strip(run, half, deep, mat="LampDark"):
    """A dark band under a gap: run [(point, way across the gap)]."""
    for sx in (1, -1):
        rows_ = []
        for i, (p, way) in enumerate(run):
            a, b = run[max(0, i - 1)][0], run[min(len(run) - 1, i + 1)][0]
            way = way.normalized()
            n = way.cross(b - a).normalized()
            if n.dot(Vector((p.x, 0, 0)) if abs(p.y) < 2.0 else Vector((0, p.y, 0))) < 0:
                n = -n
            rows_.append([(Vector((sx * q.x, q.y, q.z)), Vector((sx * n.x, n.y, n.z))) for q in (p - way * half - n * deep, p + way * half - n * deep)])
        for a, b in zip(rows_, rows_[1:]):
            q = [a[0], a[1], b[1], b[0]]
            m = (q[1][0] - q[0][0]).cross(q[2][0] - q[0][0])
            if m.dot(q[0][1]) < 0:
                q.reverse()
            ids = [B.vert(v) for v, _n in q]
            B.face(ids, mat, None, False)
            B.face([B.vert(B.v[i] - q[k][1] * .008) for k, i in enumerate(ids)][::-1], "Interior", None, False)


def col_run(c, r0, r1):
    return [(G[r][c], G[r][c + 1] - G[r][c - 1]) for r in range(r0, r1 + 1) if G[r][c] is not None and G[r][c + 1] is not None and G[r][c - 1] is not None]


strip(col_run(CI["A1"], R_T1, R_DT), .030, .024)
strip(col_run(CI["S0"], R_LI, R_DT), .030, .024)
strip(col_run(CI["S1"], R_LI, R_DT), .030, .024)
strip(col_run(CI["DF"], R_LI, R_DT), .022, .024)
strip(col_run(CI["RC"], R_RC, R_LB), .018, .020)
strip([(G[R_DT][c], G[R_DT + 1][c] - G[R_DT - 1][c]) for c in range(CI["DF"], CI["S1"] + 1)], .018, .022)

# ---- windscreen ----------------------------------------------------------------------------------------------------------
glass = {}
foot, head = G[R_B1][0], G[R_WT][0]
P = Part()
skin.window(ZONES["glass_front"], B, P, skin.on_plane((1, 0, 0), head - foot), .005, .055, "CarPaint", .016, .0050, band=.016, n=12, rows=5)
st = seat(ZONES["glass_front"], skin.on_plane((1, 0, 0), head - foot))
L, _t = st.rounded(.005, .055)
st.ring(B, [(st.inset(L, .0030), .0040), (st.inset(L, .0045), .0066), (st.inset(L, .0085), .0066), (st.inset(L, .0100), .0040)], "Chrome")       # the bright strip in the rubber
glass["body_glass_front"] = (P, lambda p: (p.x, p.z * 1.3))
LEAN = (G[R_WT][CI["SM"]] - G[R_B1][CI["SM"]]).normalized()
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "Brake", "TurnRear", "Reverse")}


def side_window(key, rad, divide=None):
    """A side window (left): frame parts, pane. divide: where the post between its two panes stands at foot and head (y)."""
    W, Pn = Part(), Part()
    cells = ZONES[key + "_L"]
    skin.window(cells, W, Pn, skin.on_plane((0, 1, 0), LEAN), .006, rad, "CarPaint", .022, .0050, turn=16.0, n=9, rows=4)
    if divide:
        g = Geo()
        z0, z1 = G[R_B1][CI["SM"]].z + .020, G[R_WT][CI["SM"]].z - .020
        pts = [hit((3, lerp(*divide, f), lerp(z0, z1, f)), (-1, 0, 0)) for f in (0, .33, .67, 1)]
        for (a, na), (b, nb) in zip(pts, pts[1:]):
            g.bar(a + na * .0010, b + nb * .0010, .022, .011, "Rubber", (na + nb).normalized())
        W.geo(g)
    return W, Pn


QW, QP = side_window("quarterglass", .050, (1.330, 1.130))
fit.absorb(B, QW)
fit.absorb(B, fit.mirror(Part, QW))
glass["body_glass_quarter_L"] = (QP, lambda p: (p.y, p.z))
glass["body_glass_quarter_R"] = (fit.mirror(Part, QP), lambda p: (p.y, p.z))


# ---- tail lamps ------------------------------------------------------------------------------------------------------------
def tail_lamp(Q):
    st = seat(left(ZONES["taillamp_L"]), whole)
    L, tags = st.rounded(.0035, .010)
    st.opening(Q, L, tags, "CarPaint", depth=.012)
    st.bead(Q, L, .0055, .0020, "LampDark", sink=.006)
    N0, N1 = st.inset(L, .0045), st.inset(L, .0060)
    a0, a1 = N0[:, 0].min(), N0[:, 0].max()
    out = lambda a: 1 - a                                        # (the flat runs from the tail's middle out: the car's side is its far end)
    st.ring(Q, [(N0, -.0040), (N1, -.0200)], "RedLens", smooth=False)
    rows = [0, FIELD[0], .5, FIELD[1], 1]
    st.ladder(Q, N1, 6, rows, "Trim", lambda q, e, x, f: -.0190, close=False, uv=lambda a, f: ATLAS.uv("tail", out(a), f), exact=True)
    pane = Part()
    lev = lambda q, e, x, f, up=0.0: -.0010 + .0060 * sm(e / .012) + up
    stop = a1 - (a1 - a0) * CLEAR
    lad = dict(n=6, rows=rows, level=lev, stops=(stop,))
    st.ladder(pane, N0, lad["n"], lad["rows"], "GlassTail", lad["level"], stops=lad["stops"], exact=True)
    for nm, keep in (("TurnRear", lambda x, f: f > FIELD[1]), ("Brake", lambda x, f: FIELD[0] < f < FIELD[1] or (f < FIELD[0] and x > stop)), ("Reverse", lambda x, f: f < FIELD[0] and x < stop)):
        st.ladder(RIGP[nm], N0, lad["n"], lad["rows"], "LampShell", glow(lad["level"]), stops=lad["stops"], keep=keep, exact=True)
    return pane


Q = Part()
PANE = tail_lamp(Q)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))


def rect(st, s0, s1, z0, z1, r):
    q = sk.round_poly([(s0, z0), (s1, z0), (s1, z1), (s0, z1)], [r] * 4, 3)
    return np.array([(p.x, p.y) for p in q])


def reflector(Q):
    """The red reflector under the tail lamp."""
    st = seat([fi for fi in left(ZONES["body"]) if F[fi][1] == "ring" and R_RC <= cell(fi)[0] < R_T0 and CI["TC"] - 1 <= cell(fi)[1] < CI["RC"]], whole)
    a = st.P[:, 0].min()
    L = rect(st, a + .010, a + .058, .590, .668, .004)
    st.ladder(Q, L, 3, 2, "Chrome", lambda q, e, x, f: .0015, exact=True)
    st.ring(Q, [(L, -.001), (L, .0015)], "Chrome", smooth=False)
    st.ladder(Q, st.inset(L, .004), 3, 2, "RedLens", lambda q, e, x, f: .0055, exact=True)
    st.ring(Q, [(st.inset(L, .004), .0010), (st.inset(L, .004), .0055)], "RedLens", smooth=False)


twice(B, reflector)


def follow(part, pos):
    """The openings' strips were built to the skin's own corners; where a panel's gap has drawn such a corner in, theirs follow."""
    key = lambda p: (round(p.x, 5), round(p.y, 5), round(p.z, 5))
    to = {key(V[v]): p for v, (p, _n, d) in pos.items() if d.length > 1e-9}
    n = 0
    for i, p in enumerate(part.v):
        if key(p) in to:
            part.v[i] = to[key(p)].copy()
            n += 1
    print("FOLLOW %d points" % n)


follow(B, POS)

# ---- wheel arches: the skin's edge turned in, a liner, the inner wall ------------------------------------------------------
XW = .530
for ax, c0, cm, c1, row in S.ARCH:
    r1 = RI[row]
    edge = [G[r][c0] for r in range(0, r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
    I_ = INF if ax < 0 else INR
    for sx in (1, -1):
        e0 = [B.vert((sx * p.x, p.y, p.z)) for p in edge]
        e1 = [B.vert((sx * (p.x - .024), p.y, p.z)) for p in edge]
        e1b = [B.vert((sx * (p.x - .024), p.y, p.z)) for p in edge]
        e2 = [B.vert((sx * XW, ax + (p.y - ax) * 1.02, ZC + (p.z - ZC) * 1.02)) for p in edge]
        for i in range(len(edge) - 1):
            q, q2 = [e0[i], e0[i + 1], e1[i + 1], e1[i]], [e1b[i], e1b[i + 1], e2[i + 1], e2[i]]
            for a_ in (q, q2):
                n = (B.v[a_[1]] - B.v[a_[0]]).cross(B.v[a_[2]] - B.v[a_[0]])
                c_ = (B.v[a_[0]] + B.v[a_[2]]) / 2
                if n.dot(Vector((0, ax - c_.y, ZC - c_.z))) < 0:
                    a_.reverse()
            B.face(q, "CarPaint", None, False)
            B.face(q2, "LampDark")
        inner = [B.v[i] for i in e2]
        for a, b in zip(inner, inner[1:]):
            tri = [B.vert(a), B.vert(b), B.vert((sx * XW, ax, ZC - .06))]
            n = (B.v[tri[1]] - B.v[tri[0]]).cross(B.v[tri[2]] - B.v[tri[0]])
            if n.x * sx < 0:
                tri.reverse()
            B.face(tri, "LampDark", None, False)

# ---- what is only seen with parts gone ---------------------------------------------------------------------------------------
g = Geo()
wall_ = [(1.205, -1.880, .74), (.955, -1.965, .76), (.940, -1.945, .765), (.700, -1.955, .770), (.640, -2.015, .770), (.380, -2.000, .760)]
rows = [[Vector((x, y + (.085 if abs(x) > w * .99 else 0), z)) for x in (-w, -w + .06, -.38, 0, .38, w - .06, w)] for z, y, w in wall_]
sheet(g, rows, "CarPaint", (0, -1, .1), other="Interior")
fs = g.sweep([Vector((x, -2.075 + .030 * (x / .66) ** 2, .500)) for x in np.linspace(-.660, .660, 7)], [(.022, .055), (.004, .014), (.004, -.014), (.022, -.055), (-.018, -.055), (-.018, .055)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
for s in (1, -1):
    lo, hi = sorted((s * .38, s * .46))
    g.box((lo, -2.075, .455), (hi, -2.000, .545), "EngineMetal")
g.box((-.300, -1.965, .985), (-.080, -1.900, 1.090), "EnginePlastic")
g.box((.120, -1.965, .980), (.330, -1.900, 1.100), "Reservoir")
g.tube([(-.55, -1.945, 1.050), (-.42, -1.960, 1.020), (-.30, -1.945, 1.040)], .014, "Hose", 6)
INF.geo(g)
picture(INF, "rad", [(-.440, -1.975, .752), (.440, -1.975, .752), (.440, -1.975, .925), (-.440, -1.975, .925)])

ZFL = .600                                                       # the floor in the back
bg = Geo()
sheet(bg, [[Vector((x, y + (-.07 if abs(x) > .7 else 0), z)) for x in (-.745, -.68, -.3, .3, .68, .745)] for y, z in ((2.165, .555), (2.165, .345))], "CarPaint", (0, 1, 0))
sill = [G[R_RC][c] for c in (CI["RC"], CI["RG"], CI["R2"], CI["R0"])]
sill += [Vector((-p.x, p.y, p.z)) for p in sill[-2::-1]]
# the dark behind the gap between tailgate and bumper: on the body, there with every part on
g = Geo()
dark = [Vector((p.x * .995, p.y, p.z)) for p in sill]
g.grid([[p + Vector((0, .018, -.020)) for p in dark], [p + Vector((0, -.022, -.018)) for p in dark], [p + Vector((0, -.022, .034)) for p in dark]], "LampDark", (0, 1, .6), smooth=False)
B.geo(g)
sheet(bg, [[p + Vector((0, -.026, .004)) for p in sill], [Vector((p.x * .985, p.y - .050, ZFL)) for p in sill], [Vector((p.x * .97, 2.05, ZFL)) for p in sill]], "CarPaint", (0, .3, 1))
jamb = [G[r][CI["RC"]] for r in range(R_RC, R_DT + 1)]
lid = [G[R_DT][c] for c in range(CI["RC"], NC, 4)]
rim = jamb + lid[1:]
for sx in (1, -1):
    m_ = lambda p: Vector((sx * p.x, p.y, p.z))
    rows = [[m_(p + Vector((0, -.012, 0))) for p in rim], [m_(p + Vector((0, -.060, -.008 if p.z > 1.68 else 0))) for p in rim]]
    sheet(bg, rows, "CarPaint", lambda c: Vector((-c.x, .6, 1.2 - c.z)), other="Interior")
fs = bg.sweep([Vector((x, 2.215 - .014 * (x / .62) ** 2, .455)) for x in np.linspace(.620, -.620, 7)], [(.020, .050), (.004, .012), (.004, -.012), (.020, -.050), (-.018, -.050), (-.018, .050)], "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
INR.geo(bg)

BF, BR = split(B)
body = BF.build("body", root)
BR.build("body_rear", body)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, m_ in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m_(PANE).build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels: the service flap ----------------------------------------------------------------------------------------------
skin.panel(ZONES["bonnet"], paint, wall_mat="LampDark").build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# ---- front bumper: the slot in its middle, the indicators, the blank plate -------------------------------------------------
ZF = ZONES["bumper_front"]
slot = [fi for fi in ZF if R_RB - 1 <= cell(fi)[0] < R_RC and cell(fi)[1] < 3]
P = Part()
with skin.holes(slot):
    skin.skin_part(P, [fi for fi in ZF if fi not in set(slot)], paint, back="PanelCavity", flange=.010, wall_mat="LampDark")
st = seat(slot, whole)
L, tags = st.rounded(.0010, .012)
st.opening(P, L, tags, "CarPaint", depth=.016)
st.ring(P, [(st.inset(L, .001), -.012), (st.inset(L, .003), -.050)], "LampDark", smooth=False)
st.ladder(P, L, 6, 1, "LampDark", lambda q, e, x, f: -.048, close=False, exact=True)
st.ladder(P, rect(st, -.285, .285, .519, .531, .002), 6, 1, "Slat", lambda q, e, x, f: -.016 - .012 * f, close=False, exact=True)


def indicator(Q):
    st = seat([fi for fi in left(ZF) if R_LI <= cell(fi)[0] < R_RC and CI["GE"] <= cell(fi)[1]], whole)
    L = rect(st, .588, .752, .452, .540, .007)
    N = st.inset(L, .0065)
    st.ring(Q, [(L, -.002), (L, .0030), (N, .0030), (N, .0015)], "LampBlack", smooth=False)
    lev = lambda q, e, x, f, up=0.0: .0040 + .0030 * sm(e / .012) + up
    st.ladder(Q, N, 5, 3, "Trim", lev, uv=lambda a, f: ATLAS.uv("amber", a, f), exact=True)
    st.ladder(RIGP["TurnFront"], N, 5, 3, "LampShell", glow(lev), exact=True)


twice(P, indicator)


def plate(P, y, z, sgn, w=.260, h=.0560):
    g = Geo()
    g.box((-w - .004, min(y, y - sgn * .012), z - h - .004), (w + .004, max(y, y - sgn * .012), z + h + .004), "LampDark")
    P.geo(g)
    q = [(-sgn * -w, y + sgn * .0012, z - h), (-sgn * w, y + sgn * .0012, z - h), (-sgn * w, y + sgn * .0012, z + h), (-sgn * -w, y + sgn * .0012, z + h)]
    picture(P, "plate", q)


plate(P, G[R_RC][0].y - .012, .620, -1, h=.046)
P.build("body_panel_bumper_front", body)

# ---- grille: the grey frame, the sunk field with its blades ---------------------------------------------------------------
ZG_ = ZONES["grille"]
mouth = [fi for fi in ZG_ if cell(fi)[1] < CI["GE"]]
P = Part()
with skin.holes(mouth):
    pos_ = skin.skin_part(P, [fi for fi in ZG_ if fi not in set(mouth)], lambda fi: "Frame", back="PanelCavity", wall_mat="LampDark")
st = seat(mouth, whole)
L, tags = st.rounded(lambda q: .014, .022)
st.opening(P, L, tags, "Frame", depth=.014)
follow(P, pos_)
st.ring(P, [(st.inset(L, .0005), -.012), (st.inset(L, .004), -.052)], "LampDark", smooth=False)
st.ladder(P, L, 8, 1, "LampDark", lambda q, e, x, f: -.050, close=False, exact=True)
z0, z1 = L[:, 1].min(), L[:, 1].max()
for i in range(4):
    zc = lerp(z0, z1, (i + .5) / 4)
    s0 = L[:, 0].max() - .002
    b = rect(st, -s0, s0, zc - .0125, zc + .0110, .001)
    st.ladder(P, b, 8, [0, .30, 1], "Slat", lambda q, e, x, f: -.0070 - .020 * max(0, f - .30), close=False, exact=True)
    st.ladder(P, rect(st, -s0, s0, zc - .0150, zc - .0120, .0004), 8, 1, "LampDark", lambda q, e, x, f: -.030 + .023 * f, close=False, exact=True)
for s in (-.25, 0, .25):
    st.ladder(P, rect(st, s - .004, s + .004, z0, z1, .0005), 1, 1, "Slat", lambda q, e, x, f: -.024, close=False, exact=True)
P.build("body_panel_grille", body)

# ---- head lamps ------------------------------------------------------------------------------------------------------------
H, L_ = Part(), Part()
zl = left(ZONES["headlamp_L"])
main = [fi for fi in zl if cell(fi)[1] < CI["HO"]]
side_ = [fi for fi in zl if cell(fi)[1] >= CI["HO"]]
st = seat(main, whole)
L, tags = st.rounded(.0065, .026)
st.opening(H, L, tags, "Frame", depth=.020)
N0, N1 = st.inset(L, .0010), st.inset(L, .0130)
st.ring(H, [(N0, -.0020), (N1, -.0170), (st.inset(L, .0145), -.0170)], "LampBlack")
NL = st.inset(L, .0125)
lens = lambda q, e, x, f, up=0.0: -.0165 + .0110 * sm(e / .045) + up
st.ladder(L_, NL, 7, 5, "GlassLamp", lens, exact=True)
st.wall(H, NL, BACK, [(.0, .016), (.012, .040)], "LampSilver")
st.ladder(H, st.inset(NL, .0115), 6, 4, "lamp", lambda q, e, x, f: .038 + .012 * sm(e / .06), go=BACK, close=False, uv=lambda a, f: ATLAS.uv("lamp", a, f), exact=True)
st.ladder(RIGP["Headlight"], NL, 7, 5, "LampShell", glow(lens), exact=True)
MAINL = L
st = seat(side_, whole)
L, tags = st.rounded(.0055, .008)
st.opening(H, L, tags, "Frame", depth=.012)
st.bead(H, L, .0040, .0010, "LampDark", sink=.006)
N0 = st.inset(L, .0036)
CUT = .46                                                        # the clear side light below, the indicator above
rows = [0, CUT / 2, CUT, (1 + CUT) / 2, 1]
pn = lambda q, e, x, f, up=0.0: -.0010 + .0050 * sm(e / .012) + up
st.ladder(H, N0, 6, [0, CUT], "Trim", lambda q, e, x, f: -.0140, close=False, uv=lambda a, f: ATLAS.uv("corner", a, f / CUT * .98), exact=True, keep=None)
up = np.array([(a, b) for a, b in N0])
zc0, zc1 = N0[:, 1].min(), N0[:, 1].max()
zcut = lerp(zc0, zc1, CUT)
st.ladder(H, rect(st, N0[:, 0].min(), N0[:, 0].max(), zcut, zc1, .002), 6, 2, "Trim", lambda q, e, x, f: -.0110, close=False, uv=lambda a, f: ATLAS.uv("amber", a, f), exact=True)
st.ladder(H, rect(st, N0[:, 0].min(), N0[:, 0].max(), zcut - .0035, zcut + .0035, .0005), 6, 1, "LampBlack", lambda q, e, x, f: -.0050, close=False, exact=True)
st.ring(H, [(N0, -.003), (N0, -.0145)], "LampBlack", smooth=False)
st.ladder(L_, N0, 6, rows, "GlassLamp", pn, exact=True)
st.ladder(RIGP["TurnFront"], N0, 6, rows, "LampShell", glow(pn), keep=lambda x, f: f > CUT, exact=True)
st.ladder(RIGP["Headlight"], N0, 6, rows, "LampShell", glow(pn), keep=lambda x, f: f < CUT, exact=True)
# the housing from behind
k = Part()
for fi in zl:
    k.face([k.vert(V[v] - skin.CN[(fi, v)] * .004 + BACK * (.074 if cell(fi)[1] < CI["HO"] + 1 else .030)) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(H, k.coarse(.3))
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x + p.y, p.z))

# ---- rear bumper ------------------------------------------------------------------------------------------------------------
P = Part()
skin.skin_part(P, ZONES["bumper_rear"], paint, back="PanelCavity", flange=.010, wall_mat="LampDark")
P.build("body_panel_bumper_rear", body)

# ---- tailgate: the plate's recess, the grip over it, the big window ---------------------------------------------------------
P, RG = Part(), Part()
ZB_ = ZONES["boot"]
rec = [fi for fi in ZB_ if R_LB <= cell(fi)[0] < R_LT and cell(fi)[1] >= CI["R2"]]
with skin.holes(rec + ZONES["glass_rear"]):
    pos_ = skin.skin_part(P, [fi for fi in ZB_ if fi not in set(rec)], paint, back="PanelCavity", wall_mat="LampDark")
skin.recess(P, rec, 0.020, "CarPaint", "CarPaint", -BACK)
foot, head = G[R_B1][NC - 1], G[R_WT][NC - 1]
skin.window(ZONES["glass_rear"], P, RG, skin.on_plane((1, 0, 0), head - foot), .004, .055, "CarPaint", .017, .0050, band=.012, n=11, rows=4)
follow(P, pos_)
yt = G[R_LT][NC - 1].y
plate(P, yt - .014, .815, 1)
g = Geo()
g.rbox((-.330, yt - .012, .920), (.330, yt + .024, .966), "Trim", .008, 2)
g.rbox((-.322, yt + .012, .930), (.322, yt + .0265, .944), "Chrome", .003, 1)
p, n = hit((0, 4, 1.090), (0, -1, 0))
g.cyl(p - n * .004, p + n * .006, .014, "Chrome", 12)            # the lock
P.geo(g)
P.build("body_panel_boot", body)
RG.build("body_panel_boot_glass", body, lambda p: (p.x, p.z * 1.3))


# ---- doors -----------------------------------------------------------------------------------------------------------------
def front_handle(g):
    x = side_x(-.920, 1.075)
    a, na = hit((3, -.985, 1.075), (-1, 0, 0))
    b, nb = hit((3, -.855, 1.075), (-1, 0, 0))
    g.slab((a + b) / 2 + na * .002, (b - a).normalized(), na.cross(b - a).normalized(), ((b - a).length / 2 + .008, .024, .006), "LampBlack", .004, 1)
    g.slab((a + b) / 2 + na * .009 - Vector((0, 0, -.006)), (b - a).normalized(), na.cross(b - a).normalized(), ((b - a).length / 2, .013, .007), "Chrome", .004, 1)
    p, n = hit((3, -.875, 1.022), (-1, 0, 0))
    g.cyl(p - n * .003, p + n * .004, .011, "Chrome", 10)


def slide_handle(g):
    a, n = hit((3, -.452, .995), (-1, 0, 0))
    b, _n = hit((3, -.452, 1.160), (-1, 0, 0))
    u = (b - a).normalized()
    w = Vector((0, 1, 0))
    g.slab((a + b) / 2 + n * .002, u, w, ((b - a).length / 2 + .010, .026, .006), "LampBlack", .004, 1)
    g.slab((a + b) / 2 + n * .024, u, w, ((b - a).length / 2, .0105, .007), "Chrome", .004, 2)
    for e in (a.lerp(b, .08), a.lerp(b, .92)):
        g.slab(e + n * .012, u, w, (.012, .009, .013), "Chrome", .003, 1)


for nm, key, rad, div, handle, card in (("door", "doorglass", .040, None, front_handle, (-1.700, -.830, .80)), ("rdoor", "slideglass", .050, (.075, -.110), slide_handle, None)):
    DW, DP = side_window(key, rad, div)
    if nm == "door":                                             # the quarter light's post
        gp = Geo()
        a, na = hit((3, -1.600, 1.242), (-1, 0, 0))
        b, nb = hit((3, -1.360, 1.640), (-1, 0, 0))
        gp.bar(a + na * .001, b + nb * .001, .018, .011, "Rubber", (na + nb).normalized())
        DW.geo(gp)
    for s, sx in (("L", 1), ("R", -1)):
        P = Part()
        with skin.holes(ZONES[key + "_" + s]):
            skin.skin_part(P, ZONES[nm + "_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
        fit.absorb(P, DW if sx > 0 else fit.mirror(Part, DW))
        g, g0 = Geo(), Geo()
        handle(g0)
        g.stamp(g0, mirror=sx < 0)
        g0.bm.free()
        if card:
            x1 = side_x(-1.2, 1.05)
            lo, hi_ = sorted((sx * (x1 - .055), sx * (x1 - .105)))
            g.rbox((lo, -1.50, 1.010), (hi_, -.92, 1.060), "Dash", .012, 1)
        P.geo(g)
        P.build("body_panel_%s_%s" % (nm, s), body)
        (DP if sx > 0 else fit.mirror(Part, DP)).build("body_panel_%s_%s_glass" % (nm, s), body, lambda p: (p.y, p.z))

# ---- mirrors: upright black heads on a bent arm ------------------------------------------------------------------------------
g = Geo()
p, n = hit((3, -1.690, 1.165), (-1, 0, 0))
g.slab(p + n * .004, (0, 1, 0), (0, 0, 1), (.026, .040, .007), "Trim", .005, 1)
g.tube([p + n * .004 + Vector((0, 0, .018)), p + n * .050 + Vector((0, -.012, .030)), Vector((.905, -1.690, 1.235))], .0095, "Trim", 8)
g.rbox((.848, -1.722, 1.222), (.982, -1.660, 1.412), "Trim", .018, 2)
g.poly([(.858, -1.6585, 1.234), (.972, -1.6585, 1.234), (.972, -1.6585, 1.400), (.858, -1.6585, 1.400)], "Mirror", (0, 1, 0))
cp.side_pair(g, "body_panel_mirror", body)

rig = cp.empty("LampRig", root)
for nm in RIGP:
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# ---- small parts on the body ------------------------------------------------------------------------------------------------
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
yw = G[R_BE][0].y
cp.wiper(d, SG, (.565, yw + .042), (.225, yw + .050), blade=.46)
cp.wiper(d, SG, (.015, yw + .012), (-.330, yw + .036), blade=.46)
def gutter(d, run, look):
    """The rain gutter along the left half of a roof's foot, and its mirror image."""
    for sx in (1, -1):
        rows = []
        for i, p in enumerate(run):
            t = (run[min(i + 1, len(run) - 1)] - run[max(i - 1, 0)]).normalized()
            n = Vector((t.y, -t.x, 0)).normalized()
            rows.append([Vector((sx * q.x, q.y, q.z)) for q in (p + Vector((0, 0, -.006)) - n * .002, p + n * .0125 + Vector((0, 0, -.004)), p + n * .0140 + Vector((0, 0, .0045)), p + n * .0100 + Vector((0, 0, .0060)), p - n * .006 + Vector((0, 0, .0045)))])
        d.grid(rows, "CarPaint", lambda c, sx=sx: Vector((*look(c, sx), .4)))


dr = Geo()                                                       # the rear body's own
gutter(dr, [G[LAST][c] for c in range(NC)], lambda c, sx: (sx if abs(c.y) < 1.45 or abs(c.x) > .56 else 0, 0 if abs(c.y) < 1.45 else math.copysign(1, c.y)))
# two ribs across the raised roof
for y0 in (.900, 1.330):
    rows = []
    for dy, o in ((-.011, -.001), (-.006, .0045), (.006, .0045), (.011, -.001)):
        row = []
        for x in np.linspace(-.985, .985, 25):
            j = min(range(1, len(T) - 1), key=lambda j_: abs(T[j_][NX].y - (y0 + dy)))
            j = j if T[j][NX].y <= y0 + dy else j - 1
            f = (y0 + dy - T[j][NX].y) / (T[j + 1][NX].y - T[j][NX].y)
            ln = [T[j][i].lerp(T[j + 1][i], f) for i in range(NX + 1)]
            ln[-1] = ln[-1]
            k = abs(math.sin(x * math.pi / 2)) * NX * .985
            i = min(int(k), NX - 1)
            p = ln[i].lerp(ln[i + 1], k - i)
            t = ln[i + 1] - ln[i]
            n = Vector((-t.z, 0, t.x)).normalized()
            p = p + n * o
            row.append(Vector((math.copysign(p.x, x), p.y, p.z)))
        rows.append(row)
    dr.grid(rows, "CarPaint", (0, 0, 1))
# the sliding doors' rails
for sx in (1, -1):
    ys = np.linspace(.585, 1.560, 9)
    for z0_, z1_, up_, m in ((.912, .944, .0025, "LampBlack"), (.918, .926, .0060, "Chrome")):
        rows = []
        for z, o in ((z0_, -.003), (z0_ + .001, up_), (z1_ - .001, up_), (z1_, -.003)):
            rows.append([Vector((sx * (side_x(y, z) + o), y, z)) for y in ys])
        dr.grid(rows, m, (sx, 0, .1), smooth=False)
        for e, w in ((0, -1), (-1, 1)):
            dr.poly([r[e] for r in rows], m, (0, w, 0))
# the fuel flap and the louvres under it, behind the driver's door
q = [(-.752, .728), (-.612, .728), (-.612, .880), (-.752, .880)]
ring_ = [(p.x, p.y) for p in sk.round_poly(q, [.014] * 4, 3)]
vs = []
for k in (0, 1):
    row = []
    for y, z in ring_:
        c = Vector((-.682, .804))
        v = Vector((y, z)) - c
        v = v * (1 - k * .0045 / max(v.length, 1e-6) * 1.2)
        p, n = hit((3, c.x + v.x, c.y + v.y), (-1, 0, 0))
        row.append(p + n * .0014)
    vs.append(row + [row[0]])
d.grid(vs, "LampDark", (1, 0, 0))
for sx in (1, -1):
    for z in (.545, .575, .605):
        rows = [[Vector((sx * (side_x(y, z + dz) + o), y, z + dz)) for y in (-.745, -.690, -.630)] for dz, o in ((-.009, .0010), (.009, .0010))]
        d.grid(rows, "LampDark", (sx, 0, 0))
Part().geo(d).build("body_details", body)
Part().geo(dr).build("body_details_rear", body)

PIPE = (-.250, 2.235, .300)
d = Geo()
cp.exhaust_tip(d, PIPE, r=.026, length=.16, N=14)
Part().geo(d).build("body_exhaust", body)
cp.exhaust_mouth(1, PIPE, .026, body)

# ---- cabin ----------------------------------------------------------------------------------------------------------------
it, ir = Geo(), Geo()                                            # the cab, and the room behind it
YC = -.560                                                       # where the one ends and the other begins
XI, XWB, YF = .755, .500, -1.860
for g_, y0, y1 in ((it, YF, YC), (ir, YC, 2.17)):
    g_.poly([(-XWB, y0, ZFL), (XWB, y0, ZFL), (XWB, y1, ZFL), (-XWB, y1, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    for y0, y1, zt in ((AXF - AW - .03, AXF + AW + .03, .735), (AXR - AW - .03, AXR + AW + .03, .735)):
        a, b = s * XWB, s * .765
        (ir if y0 > YC - .01 else it).poly([(a, y0, zt), (b, y0, zt), (b, y1, zt), (a, y1, zt)], "Interior", (0, 0, 1))      # the wheel's box: open below, the arch is under it
        (ir if y0 > YC - .01 else it).poly([(a, y0, ZFL), (a, y1, ZFL), (a, y1, zt), (a, y0, zt)], "Interior", (-s, 0, 0))
        for y, w in ((y0, -1), (y1, 1)):
            (ir if y0 > YC - .01 else it).poly([(a, y, ZFL), (b, y, ZFL), (b, y, zt), (a, y, zt)], "Interior", (0, w, 0))
    for y0, y1 in ((YF, AXF - AW - .03), (AXF + AW + .03, YC), (YC, AXR - AW - .03), (AXR + AW + .03, 2.17)):
        (ir if y0 > YC - .01 else it).poly([(s * XWB, y0, ZFL), (s * XI, y0, ZFL), (s * XI, y1, ZFL), (s * XWB, y1, ZFL)], "Interior", (0, 0, 1))
    for y0, y1 in ((-1.90, AXF - AW - .015), (-.640, YC), (YC, .640)):         # the sill's inside under the doors: without it one looks through under the floor
        (ir if y0 > YC - .01 else it).poly([(s * .725, y0, .340), (s * .725, y1, .340), (s * .725, y1, ZFL), (s * .725, y0, ZFL)], "Interior", (s, 0, 0))
        (ir if y0 > YC - .01 else it).poly([(s * .725, y0, .345), (s * .770, y0, .345), (s * .770, y1, .345), (s * .725, y1, .345)], "Interior", (0, 0, 1))
    for y0, y1 in ((-1.80, -1.60), (-.755, YC), (YC, .60)):
        (ir if y0 > YC - .01 else it).rbox(tuple(sorted((s * .745, s * .775))[:1]) + (y0, ZFL), tuple(sorted((s * .745, s * .775))[1:]) + (y1, .640), "Trim", .006, 1)
it.poly([(-.755, YF, ZFL), (.755, YF, ZFL), (.745, YF, 1.19), (-.745, YF, 1.19)], "Interior", (0, 1, 0))
it.rbox((-XWB + .004, -1.480, ZFL), (XWB - .004, -.760, .900), "Interior", .02)
it.rbox((-.735, -1.480, .737), (.735, -.760, .905), "Interior", .02)                                                        # the seats stand on the engine's box
DX, DZ = .400, 1.165
cp.dashboard(it, -1.850, -1.560, DZ, .725, .86, cluster_x=DX)
cp.steering_wheel(it, (DX, -1.400, 1.150), tilt=52.0, r=.195, spokes=2, column=.24)
for s in (1, -1):
    cp.seat(it, s * DX, -1.290, 1.045, w=.50, cushion=.46, back_h=.52, recline=12.0, bolster=.04)
it.rbox((-.130, -1.360, .900), (.130, -.860, .985), "Dash", .03)
cp.gear_lever(it, .080, -1.440, .905, h=.24)
for y in (-.300, .480, 1.330):
    cp.seat(ir, 0.0, y, .990, w=1.28 if y < 1 else 1.24, cushion=.42, back_h=.50, recline=12.0, bench=True)
    ir.rbox((-.52, y + .06, ZFL), (.52, y + .36, .885), "Dash", .02)
cp.rearview_mirror(it, (0.0, -1.500, 1.690))
it.to_object("body_interior", body)
ir.to_object("body_interior_rear", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_, ur = Geo(), Geo()
half = [p for p in G[0] if p is not None]
for a0, a1 in ((-2.03, AXF - AW), (AXF + AW, YC), (YC, AXR - AW), (AXR + AW, 2.20)):
    lo, hi_ = (a0 - .04, a1 + .012)
    pts = [p for p in half if lo <= p.y <= hi_ and p.x > .45]
    if a1 == YC:
        pts = [p for p in pts if p.y < G[0][CI["S0"]].y] + [G[0][CI["S0"]]]
    if a0 == YC:
        pts = [G[0][CI["S0"]]] + [p for p in pts if p.y > G[0][CI["S0"]].y]
    (ur if a0 >= YC else u_).grid([[(-p.x + .004, p.y, p.z + .012) for p in pts], [(p.x - .004, p.y, p.z + .012) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    (ur if ax > 0 else u_).poly([(-XW, ax - AW, .345), (XW, ax - AW, .345), (XW, ax + AW, .345), (-XW, ax + AW, .345)], "Underbody", (0, 0, -1))
u_.rbox((-.210, -1.380, .200), (.210, -.700, .350), "Chassis", .04)
u_.rbox((-.120, -.700, .225), (.120, -.200, .350), "Chassis", .04)
u_.cyl((0, -.20, .285), (0, AXR - .10, .300), .030, "Chassis", 8)
u_.ball((0, AXR, .315), .115, "Chassis", 10, 6)
u_.cyl((-.62, AXR, WR), (.62, AXR, WR), .038, "Chassis", 8)
for s in (1, -1):
    u_.cyl((s * .20, AXF, .300), (s * .64, AXF, WR), .022, "Chassis", 8)
    u_.cyl((s * .35, AXF + .20, .270), (s * .62, AXF, WR - .10), .022, "Chassis", 8)
    u_.box((s * .47 - .030, AXR - .62, .262), (s * .47 + .030, AXR + .62, .282), "Chassis")          # leaf springs
u_.tube([(-.20, -.95, .240), (-.27, -.40, .245), (-.27, .15, .245)], .025, "Exhaust", 6)
u_.rbox((-.380, .15, .205), (-.170, .68, .315), "Exhaust", .045, 1)
u_.tube([(-.27, .68, .255), (-.27, 1.00, .235), (-.27, 1.50, .235), (PIPE[0], 1.90, PIPE[2]), (PIPE[0], PIPE[1] - .10, PIPE[2])], .022, "Exhaust", 6)
u_.rbox((.10, -.05, .215), (.42, .62, .345), "Chassis", .04, 1)                                          # tank
Part().geo(u_).build("body_under", body)
Part().geo(ur).build("body_under_rear", body)

# ---- wheels: fourteen-inch pressed steel, silver, eight round-cornered holes, a bright cap ----------------------------------
WW, RIM = .185, .1778
af = cw.flange_a(WW)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.009), valve=False,
             disc=dict(r=.128, a=af - .085, th=.020), caliper=dict(mat="BeamSteel"),
             face=[dict(kind="disc", prof=[(af - .018, 0.0), (af - .018, .066), (af - .026, .078), (af - .026, .090), (af - .012, .104), (af - .016, .142), (af - .034, RIM - .010)], th=.010, mat="Rim", wall="RimShade", back_mat="RimShade", N=32, angle=30,
                        holes=dict(shape="trap", n=8, r0=.109, r1=.140, w0=.0125, w1=.0185, fillet=.009, phase=90.0)),
                   dict(kind="cap", r=.040, a=af - .018, h=.016, mat="Chrome", shape="flat"),
                   dict(kind="lugs", n=5, r=.056, a=af - .018, mat="RimDark", size=.008, h=.010, phase=90.0)])
cw.add_wheels(root, wheel, wheel, .735, .718, AXF, AXR)

DIAL = (DX, DZ + .022)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.40, panels=cp.PANELS4)
cg.save(OUT)
