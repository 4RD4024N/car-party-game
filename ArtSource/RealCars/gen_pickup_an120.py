"""
A four-door pickup of 2020 with an open bed (pickup-an120). Built from nothing:

  blender -b --python gen_pickup_an120.py -- <out .blend>

pickup_an120_shell.py holds the outer skin: one grid of quads whose lines are the truck's own part lines. Here the grid is divided into parts
along those lines (cargrid.py). What is this truck's own: a tall six-sided grille in a heavy bright frame that reaches down into the bumper, slim
lamps swept back from the frame's upper corners, the bed as a unit behind the cab with its inner walls, wheel boxes and rail caps, a plain
tailgate between two tall lamps, a step bumper with bright corners. No badges, no lettering, no number plates.
Game-ready: one texture (caratlas.py, pickup-an120.png beside the .blend) and ten materials.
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
import pickup_an120_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from pickup_an120_shell import CI, RI, NX, NR, NC, SK, JS, AXF, AXR, WR, ZC

Geo = cp.Geo
NAME = "pickup-an120"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
BACK = Vector((0, 1, 0))
LAST = NR - 1
R_LI, R_DB, R_GB, R_AR, R_LB, R_SH = (RI[k] for k in ("li", "db", "gb", "ar", "lb", "sh"))

# the tail lamp's picture, metres: from the tailgate's edge out, height over the lamp's foot. (a0, a1, z0, z1, what)
TAIL_W, TAIL_H = .46, .40
FIELDS = ((.016, .118, .262, .352, "Brake"), (.016, .118, .148, .238, "TurnRear"), (.016, .118, .034, .124, "Reverse"))
PLATE_F, PLATE_R = .572, .655                                    # the middles of the places for the number plates


class Mine(Atlas):
    def _lamp(self, s, t):
        """The head lamp's inside: dark, a few level steps that catch the light."""
        v = .020 + .030 * self._band((t * 7) % 1, .55, .80, .10) + .012 * (np.sin(s * np.pi * 2 * 30) > 0)
        return v[..., None] * np.array((.97, 1.0, 1.05))

    def _tail(self, s, t):
        """s from the tailgate out, t up, true to size (TAIL_W x TAIL_H): deep red round three stacked chambers in thick red frames."""
        x, z = s * TAIL_W, t * TAIL_H
        rib = self._prisms(x / .055, z / .055, 5)
        c = np.array((.19, .004, .005)) * (.80 + .20 * rib)[..., None]
        c = self._mix(c, (.13, .004, .005), self._band((z / .024) % 1, .0, .22, .10) * self._step(x, .150, .006))
        for a0, a1, z0, z1, what in FIELDS:
            d = lambda m: self._band(x, a0 - m, a1 + m, .002) * self._band(z, z0 - m, z1 + m, .002)
            c = self._mix(c, (.36, .008, .009), d(.012))
            c = self._mix(c, (.030, .004, .005), d(.002))
            tone = {"Brake": (.62, .016, .014), "TurnRear": (.74, .30, .070), "Reverse": (.55, .56, .58)}[what]
            hot = 1 + .45 * np.exp(-((x - (a0 + a1) / 2) / .030) ** 2 - ((z - (z0 + z1) / 2) / .024) ** 2)
            c = self._mix(c, np.array(tone) * (rib * hot)[..., None], d(-.004))
        return c

    def _slats(self, s, t):
        """The low intake's back: level blades in the dark."""
        a = (t * 5) % 1
        c = self._mix(np.full(s.shape + (3,), .004), np.array((.026, .027, .029)), self._band(a, .35, .88, .05))
        return self._mix(c, (.075, .078, .082), self._band(a, .78, .88, .05))


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.022, 0.023, 0.025), 0.0, 0.70), Gloss=((0.0065, 0.0065, 0.0075), 0.0, 0.2), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50),
             Seat=((0.055, 0.055, 0.060), 0.0, 0.80), Silver=((.46, .47, .49), 0.0, .3), RedLens=((.36, .008, .009), 0.0, .3), Guide=((.80, .82, .85), 0.0, .3), Slat=((.013, .0135, .0145), 0.0, .5),
             WheelDark=((.020, .020, .022), 0.0, .6))
hl.materials()
cp.mat("GlassTail", (.55, .05, .05), 0.0, .05, .16)
root = cp.empty(NAME)

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------------
G = S.ring()
T = S.top(G)
W = S.side(G, T)
N_ = S.back(T, W)
skin = cg.Skin(S)
skin.ring = G
skin.add(G, "ring")
skin.add(T, "top")                                               # row j is ring column NX + j
skin.add(W, "side", CI["WB"])
skin.add([list(reversed(r)) for r in N_], "back")                # columns from the corner in
skin.sharpen([p for p in G[R_LI] if p is not None])
skin.sharpen([p for p in G[R_GB][CI["DF"]:CI["CB"] + 1]])
skin.sharpen(G[LAST])
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["CB"] + 1)])
for c in ("HR", "WB"):
    skin.sharpen(T[CI[c] - NX])
skin.sharpen([T[j][S.CREASE] for j in range(1, CI["HR"] - NX + 1)])
skin.sharpen([G[r][CI["RC"]] for r in range(R_AR, NR)])


def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if c < CI["A0"]:
            if c < CI["GE"] and r >= R_GB:
                return "grille"
            return "headlamp" + s if r >= R_LB else "bumper_front"
        if CI["DF"] <= c < CI["DE"] and r >= R_DB:
            return ("door" if c < CI["DR"] else "rdoor") + s
        if CI["CB"] <= c < CI["BF"]:
            return "gap"
        if c >= CI["TL"]:
            if r < R_AR:
                return "tuck"
            if R_LB <= r and c >= CI["RC"]:
                return "boot"
            if R_LB <= r < R_SH and c < CI["RC"]:
                return "taillamp" + s
        return "body"
    if tag == "top":
        cc = r + NX
        if cc < CI["HR"]:
            return "bonnet"
        return "glass_front" if CI["WB"] <= cc < CI["WT"] and c < NX - 1 else "body"
    if tag == "back":
        return "glass_rear" if 1 <= r < SK - 2 and c >= 2 else "body"
    if 1 <= r < SK - 2 and CI["GS"] <= c < CI["GB"]:
        return "doorglass" + s
    if 1 <= r < SK - 2 and CI["GC"] <= c < CI["GD"]:
        return "rdoorglass" + s
    if r < SK - 2 and CI["DF"] <= c < CI["DE"]:
        return ("door" if c < CI["DR"] else "rdoor") + s
    return "body"


skin.close(zone)
V, F, ZONES = skin.V, skin.F, skin.zones
seat, left, cell = skin.seat, skin.left, skin.cell
AT = {}
for r_ in range(NR):
    for c_ in range(NC):
        if G[r_][c_] is not None:
            for sx in (1, -1):
                AT.setdefault(skin.vid((sx * G[r_][c_].x, G[r_][c_].y, G[r_][c_].z)), (r_, c_, sx))
BVH = BVHTree.FromPolygons([tuple(v) for v in V], [f[0] for f in F])


def from_front(v, fi):
    """The nose laid flat as it is seen from the front."""
    return V[v].x, V[v].z


def run(c0):
    """Laid flat by true length along each row, measured from column c0; height."""
    def at(v, fi):
        r, c, sx = AT[v]
        a, b = min(c, c0), max(c, c0)
        s = sum((G[r][i + 1] - G[r][i]).length for i in range(a, b))
        return sx * (s if c >= c0 else -s), V[v].z
    return at


def hit(at, way):
    p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 6.0)
    return p, (n if n.dot(Vector(way)) < 0 else -n)


def side_x(y, z):
    return hit((3, y, z), (-1, 0, 0))[0].x


def paint(fi):
    _v, t, r, c, _s = F[fi]
    if t == "ring" and r < R_LI:
        return "TrimGrey"
    if t == "top" and r + NX == CI["HR"]:
        return "Trim"                                            # the cowl
    if t == "side":
        if r == 0 and CI["DF"] <= c < CI["DE"]:
            return "Trim"
        if r < SK - 2 and (CI["DF"] <= c < CI["GS"] or CI["GB"] <= c < CI["GC"]):
            return "LampDark" if c >= CI["GB"] else "Trim"
    return "CarPaint"


def twice(dst, fn):
    """Builds fn(part) on the left into dst, and its mirror image."""
    Q = Part()
    fn(Q)
    fit.absorb(dst, Q)
    fit.absorb(dst, fit.mirror(Part, Q))


def follow(part, pos):
    """The openings' strips were built to the skin's own corners; where a panel's gap has drawn such a corner in, theirs follow."""
    key = lambda p: (round(p.x, 5), round(p.y, 5), round(p.z, 5))
    to = {key(V[v]): p for v, (p, _n, d) in pos.items() if d.length > 1e-9}
    for i, p in enumerate(part.v):
        if key(p) in to:
            part.v[i] = to[key(p)].copy()


def mir(p, sx):
    return Vector((sx * p.x, p.y, p.z))


# ---- body -----------------------------------------------------------------------------------------------------------------------
def body_back(fi):
    _v, t, r, c, _s = F[fi]
    return "CarPaint" if t == "ring" and c < CI["HR"] else "Interior"


def no_back(fi):
    _v, t, r, c, _s = F[fi]
    return t == "ring" and (c >= CI["CB"] or r < R_DB)           # the bed has walls of its own


INF, INR = Part(), Part()
_bf, _bc = Part(), Part()
B = Part()
OPEN = [fi for z in ("glass_front", "glass_rear", "taillamp_L", "taillamp_R", "gap", "tuck") for fi in ZONES[z]]
with skin.holes(OPEN):
    POS = skin.skin_part(B, ZONES["body"], paint, depth=.020, flange=.018, wall_mat="LampDark", back=body_back, skip_back=no_back,
                         back_to=lambda fi: _bf if F[fi][1] == "ring" and F[fi][3] < CI["HR"] else _bc)
fit.absorb(B, _bc.coarse(.45))
fit.absorb(INF, _bf.coarse(.30))
skin.recess(B, ZONES["gap"], .040, "LampDark", "LampDark")
for s_ in (1, -1):
    skin.recess(B, [fi for fi in ZONES["tuck"] if F[fi][4] == s_], .045, "LampDark", "LampDark")


def strip(run_, half, deep, mat="LampDark"):
    """A dark band under a gap: run_ [(point, way across the gap)], left side; its mirror image too."""
    for sx in (1, -1):
        rows_ = []
        for i, (p, way) in enumerate(run_):
            a, b = run_[max(0, i - 1)][0], run_[min(len(run_) - 1, i + 1)][0]
            way = way.normalized()
            n = way.cross(b - a).normalized()
            if n.dot(Vector((p.x, 0, .2)) if abs(p.y) < 2.3 else Vector((0, p.y, 0))) < 0:
                n = -n
            rows_.append([(mir(q, sx), mir(n, sx)) for q in (p - way * half - n * deep, p + way * half - n * deep)])
        for a, b in zip(rows_, rows_[1:]):
            q = [a[0], a[1], b[1], b[0]]
            if (q[1][0] - q[0][0]).cross(q[2][0] - q[0][0]).dot(q[0][1]) < 0:
                q.reverse()
            ids = [B.vert(v) for v, _n in q]
            B.face(ids, mat, None, False)
            B.face([B.vert(B.v[i] - q[k][1] * .008) for k, i in enumerate(ids)][::-1], "Interior", None, False)


def col_run(c, up=True):
    out = [(G[r][c], G[r][c + 1] - G[r][c - 1]) for r in range(R_LI, NR) if all(G[r][c + d] is not None for d in (-1, 0, 1))]
    k = c - CI["WB"]
    return out + ([(W[r][k], W[r][k + 1] - W[r][k - 1]) for r in range(1, SK - 1)] if up else [])


for c in ("DF", "DR", "DE"):
    strip(col_run(CI[c]), .034, .026)
strip([(W[SK - 2][c - CI["WB"]], W[SK - 1][c - CI["WB"]] - W[SK - 3][c - CI["WB"]]) for c in range(CI["DF"], CI["DE"] + 1)], .020, .024)
strip([(G[R_DB][c], G[R_DB + 1][c] - G[R_DB - 1][c]) for c in range(CI["DF"], CI["DE"] + 1)], .022, .024)
strip([(G[r][CI["RC"]], Vector((1, 0, 0))) for r in range(R_LB - 1, NR)], .030, .030)
strip([(G[R_LB][c], Vector((0, 0, 1))) for c in range(CI["RC"], NC)], .026, .030)

# ---- windows ---------------------------------------------------------------------------------------------------------------------
glass = {}
for z, nm, foot, head, frame in (("glass_front", "body_glass_front", T[CI["WB"] - NX][0], T[CI["WT"] - NX][0], "Trim"), ("glass_rear", "body_glass_rear", N_[0][0], N_[SK - 1][0], "CarPaint")):
    P = Part()
    up_ = (head - foot).normalized()
    skin.window(ZONES[z], B, P, skin.on_plane((1, 0, 0), up_), .004 if z == "glass_front" else .012, .055 if z == "glass_front" else .060, frame, .016, .0045, band=.024, n=9, rows=4)
    glass[nm] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = (T[CI["GB"] - NX][NX] - G[LAST][CI["GB"]]).normalized()


# ---- tail lamps ------------------------------------------------------------------------------------------------------------------
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "Brake", "TurnRear", "Reverse")}


def tail_lamp(Q):
    flat0 = run(CI["RC"])
    st = seat(left(ZONES["taillamp_L"]), lambda v, fi: (-flat0(v, fi)[0], V[v].z))              # a: from the tailgate's edge out
    L, tags = st.rounded(.006, lambda q: .012 if q[0] < .05 else .034)
    st.opening(Q, L, tags, "CarPaint", depth=.012)
    st.bead(Q, L, .0050, .0020, "LampDark", sink=.006)
    N0, N1 = st.inset(L, .0042), st.inset(L, .0056)
    z0 = L[:, 1].min()
    st.ring(Q, [(N0, -.0040), (N1, -.0190)], "RedLens", smooth=False)
    st.ladder(Q, N1, 9, 6, "Trim", lambda q, e, x, f: -.0180, close=False, exact=True,
              face_uv=lambda qs: [ATLAS.uv("tail", min(1, max(0, q[0] / TAIL_W)), min(1, max(0, (q[1] - z0) / TAIL_H))) for q in qs])
    pane = Part()
    lev = lambda q, e, x, f: -.0010 + .0060 * sm(e / .014)
    st.ladder(pane, N0, 9, 5, "GlassTail", lev, exact=True)
    for a0, a1, b0, b1, what in FIELDS:
        M_ = fit.dense([(a0, z0 + b0), (a1, z0 + b0), (a1, z0 + b1), (a0, z0 + b1)], .04)
        st.ladder(RIGP[what], M_, 4, 3, "LampShell", lambda q, e, x, f: -.0135, exact=True)
    # the red round them burns too: an upright band past the chambers
    a0, a1 = .138, .205
    M_ = fit.dense([(a0, z0 + .034), (a1, z0 + .034), (a1, z0 + .300), (a0, z0 + .352)], .06)
    st.ladder(RIGP["Brake"], M_, 3, 4, "LampShell", lambda q, e, x, f: -.0135, exact=True)
    return pane


Q = Part()
PANE = tail_lamp(Q)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
follow(B, POS)

# ---- wheel arches: the skin's edge turned in, a liner, the inner wall ---------------------------------------------------------------
XW = .548
LIP_F = Part()
for k_, c0, cm, c1, row in S.ARCH:
    r1, ax = RI[row], AXF if k_ == "F" else AXR
    edge = [G[r][c0] for r in range(0, r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
    I_ = INF if ax < 0 else INR
    for sx in (1, -1):
        e0 = [mir(p, sx) for p in edge]
        e1 = [Vector((sx * (p.x - .026), p.y, p.z)) for p in edge]
        e2 = [Vector((sx * XW, S.AY[k_] + (p.y - S.AY[k_]) * 1.02, ZC + (p.z - ZC) * 1.02)) for p in edge]
        for i in range(len(edge) - 1):
            for a, b, m in ((e0, e1, "CarPaint"), (e1, e2, "LampDark")):
                q = [a[i], a[i + 1], b[i + 1], b[i]]
                mid = (q[0] + q[2]) / 2
                if (q[1] - q[0]).cross(q[2] - q[0]).dot(Vector((0, S.AY[k_] - mid.y, ZC - mid.z))) < 0:
                    q.reverse()
                own = LIP_F if k_ == "F" and m == "CarPaint" and i < r1 else B
                own.face([own.vert(v) for v in q], m, None, m == "LampDark")
                if m == "LampDark" and k_ == "F":
                    I_.face([I_.vert(v) for v in reversed(q)], "CarPaint")
        for a, b in zip(e2, e2[1:]):
            tri = [a, b, Vector((sx * XW, ax, ZC - .06))]
            if (tri[1] - tri[0]).cross(tri[2] - tri[0]).x * sx < 0:
                tri.reverse()
            B.face([B.vert(v) for v in tri], "LampDark", None, False)
            if k_ == "F":
                I_.face([I_.vert(v) for v in reversed(tri)], "CarPaint", None, False)

# ---- the bed: floor with ribs, walls, wheel boxes, rail caps ---------------------------------------------------------------------------
ZFB, ZRB, XB, YB0, YB1 = .832, 1.300, .768, .936, 2.508           # floor, rail, half width, front wall, the tailgate's inner face
g = Geo()
xs = [(0, 1)]
for x in (.090, .182, .275, .400, .492, .584, .676):
    xs += [(x - .026, 1), (x - .018, 0), (x + .018, 0), (x + .026, 1)]
xs += [(XB, 1)]
prof = [(-x, u) for x, u in xs[:0:-1]] + xs
BOX = .545, 1.070, 1.800                                         # the wheel boxes' inner side, front, end: under them there is no floor, the arch comes up there
mid_ = [q for q in prof if abs(q[0]) < BOX[0]]
mid_ = [(-BOX[0], 1)] + mid_ + [(BOX[0], 1)]
g.grid([[(x, y, ZFB + .010 * u) for x, u in mid_] for y in (YB0, BOX[1], BOX[2], YB1 + .02)], "CarPaint", (0, 0, 1))
for s in (1, -1):
    out_ = [(BOX[0], 1)] + [q for q in xs if q[0] > BOX[0]]
    for a, b in ((YB0, BOX[1] + .01), (BOX[2] - .01, YB1 + .02)):
        g.grid([[(s * x, y, ZFB + .010 * u) for x, u in out_] for y in (a, b)], "CarPaint", (0, 0, 1))
plan_ = [(0, YB0), (.40, YB0), (.735, YB0), (.759, YB0 + .010), (XB, YB0 + .034), (XB, 1.075), (XB, 1.795), (XB, 2.360), (.760, 2.420), (.735, 2.452), (.700, 2.466), (.664, 2.470), (.660, 2.476), (.660, 2.548)]
for sx in (1, -1):
    pts = [Vector((sx * x, y, 0)) for x, y in plan_]
    look_ = lambda c, sx=sx: Vector((-sx * (0 if c.y < YB0 + .006 else 1), 1 if c.y < YB0 + .03 else -1.2 if c.y > 2.40 else 0, 0))
    for a, b in ((0, 6), (5, 7), (6, len(pts))):                 # before the wheel box, over it, behind it
        run_ = pts[a:b]
        z0 = .960 if (a, b) == (5, 7) else ZFB
        g.grid([[p + Vector((0, 0, z)) for p in run_] for z in (z0, 1.06, ZRB)], "CarPaint", look_)
    hump = [(BOX[0], ZFB), (BOX[0], .950), (.553, .972), (.572, .988), (.600, .994), (XB, .994)]
    rows = [[Vector((sx * x, y, z)) for x, z in hump] for y in (BOX[1] + .040, BOX[2] - .040)]
    g.grid(rows, "CarPaint", lambda c, sx=sx: Vector((-sx * (.62 - abs(c.x)) * 9 if abs(c.x) < .62 else 0, 0, max(0, c.z - .93) * 12)))
    for row, y, w in ((rows[0], BOX[1], -1), (rows[1], BOX[2], 1)):    # its ends, rounded over
        sm_ = [Vector((sx * max(abs(p.x), BOX[0] + .010), y + w * -.012, min(p.z, .980))) for p in row]
        en = [Vector((sx * max(abs(p.x), BOX[0] + .040), y, min(p.z, .950))) for p in row]
        g.grid([row, sm_, en], "CarPaint", lambda c, w=w, sx=sx: Vector((-sx * .3 if abs(c.x) < .60 else 0, w, .4)))
        g.poly([en[0], en[1], Vector((sx * XB, y, .950)), Vector((sx * XB, y, ZFB))], "CarPaint", (0, w, 0))
# the front wall's other side, the cab's back under the belt, the dark at the gap's foot
g.poly([(-.800, YB0 - .030, .60), (.800, YB0 - .030, .60), (.800, YB0 - .030, 1.300), (-.800, YB0 - .030, 1.300)], "LampDark", (0, -1, 0))
g.poly([(-.800, .868, .46), (.800, .868, .46), (.800, .868, 1.303), (-.800, .868, 1.303)], "LampDark", (0, 1, 0))
g.poly([(-.800, .860, .930), (.800, .860, .930), (.800, .930, .930), (-.800, .930, .930)], "LampDark", (0, 0, 1))


def cap_row(o, i):
    """Across a rail's cap: from the outer skin over a rounded top to the inner wall."""
    d = (i - o)
    d.z = 0
    u = d.normalized()
    z = o.z
    return [o - u * .0025 + Vector((0, 0, -.010)), o - u * .0035 + Vector((0, 0, .004)), o + u * .008 + Vector((0, 0, .013)), Vector((i.x, i.y, z + .013)) - u * .004, Vector((i.x, i.y, z + .004)) + u * .006,
            Vector((i.x, i.y, z - .022)) + u * .005]


outer = [G[LAST][c] for c in range(CI["BF"], CI["RC"] + 1)]
inner = []
for c in range(CI["BF"], CI["RC"] + 1):
    p = G[LAST][c]
    if c <= CI["TL"]:
        inner.append(Vector((XB, lerp(YB0, 2.360, (p.y - outer[0].y) / (G[LAST][CI["TL"]].y - outer[0].y)), 0)))
    else:
        k = (c - CI["TL"]) / (CI["RC"] - CI["TL"]) * 6
        j = min(int(k), 5)
        inner.append(Vector((*plan_[7 + j], 0)).lerp(Vector((*plan_[8 + j], 0)), k - j))
for sx in (1, -1):
    rows = [cap_row(o, i) for o, i in zip(outer, inner)]
    g.grid([[mir(p, sx) for p in r] for r in rows], "Trim", lambda c, sx=sx: Vector((sx * (abs(c.x) - .797) * 9 if c.y < 2.42 else 0, 0 if c.y < 2.42 else (c.y - 2.50) * 6, 1)))
    for r, w in ((rows[0], -1), (rows[-1], 1)):
        g.poly([mir(p, sx) for p in r], "Trim", (0, w, 0) if w < 0 else (-sx, 0, 0))
zr = G[LAST][CI["BF"]].z
g.rbox((-XB - .004, YB0 - .034, zr - .024), (XB + .004, YB0 + .006, zr + .012), "Trim", .006, 1)
for sx in (1, -1):                                               # lashing eyes
    for y in (1.005, 2.28):
        lo, hi_ = sorted((sx * (XB + .002), sx * (XB - .022)))
        g.rbox((lo, y - .030, 1.150), (hi_, y + .030, 1.166), "BeamSteel", .004, 1)
BED = g

# ---- what is only seen with parts gone ----------------------------------------------------------------------------------------------------
Y_RAD, Y_FW, Z_BAY, X_BAY = -2.330, -1.360, .420, .525
g = Geo()
for sx in (1, -1):                                               # the bay's sides, strut towers
    rows = []
    for c in range(NX + 1, CI["HR"] + 1):
        e = G[LAST][c]
        rows.append([Vector((sx * x, max(e.y, Y_RAD), z)) for x, z in ((e.x + .010, e.z - .016), (e.x - .040, e.z - .022), (X_BAY + .005, .905), (X_BAY, Z_BAY))])
    sheet(g, thin(rows, 7), "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
    g.cyl((sx * .640, AXF + .02, .85), (sx * .640, AXF + .02, S.HOOD(AXF) - .105), .090, "CarPaint", 10, r1=.080)
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, y, z)) for x in (-w, -w / 2, 0, w / 2, w)] for y, z, w in ((Y_FW + .03, 1.215, .745), (Y_FW, .93, .745), (Y_FW, .90, .530), (Y_FW, Z_BAY, .530))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .018)) for s, p in hr], [Vector((s * p.x, p.y + .060, 1.205)) for s, p in hr]], "CarPaint", (0, -.3, 1))
nose = lambda x: S.LOOPS["gb"].at(S.LOOPS["gb"].find("x", abs(x)))[1]
slam = [Vector((x, lerp(-2.560, -2.30, (abs(x) / .70) ** 2), .985 + .03 * abs(x))) for x in np.linspace(-.70, .70, 9)]
sheet(g, [slam, [Vector((p.x * .97, max(p.y + .10, Y_RAD), .975)) for p in slam], [Vector((p.x * .97, max(p.y + .10, Y_RAD), .880)) for p in slam]], "CarPaint", (0, -.4, 1))
for s in (1, -1):                                                # radiator frame, rails, crush cans
    g.box((s * .450, Y_RAD - .016, .380), (s * .570, Y_RAD + .014, .960), "CarPaint")
    g.box((s * .400, Y_RAD + .010, .440), (s * .500, -1.95, .560), "Chassis")
    g.box((s * .405, -2.485, .560), (s * .495, Y_RAD, .660), "EngineMetal")
g.box((-.570, Y_RAD - .030, .360), (.570, Y_RAD + .020, .410), "Chassis")
fs = g.sweep([Vector((x, nose(x) + .120, .610)) for x in np.linspace(-.640, .640, 9)], [(.022, .055), (.004, .014), (.004, -.014), (.022, -.055), (-.018, -.055), (-.018, .055)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
ye0, ye1, ze = Y_RAD + .22, -1.44, 1.050                         # a four in line, along the truck, its cover
g.rbox((-.200, ye0, .520), (.200, ye1, .800), "EngineIron", .030, 1)
g.rbox((-.150, ye0 + .02, .790), (.150, ye1 - .04, .960), "EngineBlock", .025, 1)
g.rbox((-.170, ye0 + .05, .960), (.170, ye0 + .60, ze - .002), "EnginePlastic", .020, 1)
g.tube([(.10, ye0 + .05, .93), (.26, ye0 - .06, .92), (.38, ye0 - .12, .80), (.40, ye0 - .14, .62)], .042, "Hose", 6)
g.tube([(-.14, ye0 + .20, .86), (-.28, ye0 + .10, .88), (-.36, ye0 - .10, .84)], .036, "Hose", 6)
g.ball((-.250, ye0 + .30, .800), .085, "EngineMetal", 10, 5)
g.box((.300, ye0 + .02, .700), (.500, ye0 + .26, .950), "Battery")
g.box((-.520, ye0 - .02, .700), (-.320, ye0 + .26, .990), "EnginePlastic")
g.rbox((.300, Y_FW - .20, .800), (.460, Y_FW - .02, 1.000), "Reservoir", .02, 1)
INF.geo(g)
for s in (1, -1):
    a, b = sorted((0.0, s * .450))
    picture(INF, "rad", [(a, Y_RAD, .420), (b, Y_RAD, .420), (b, Y_RAD, .870), (a, Y_RAD, .870)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .440), (a, Y_RAD + .045, .440), (a, Y_RAD + .045, .880), (b, Y_RAD + .045, .880)], s < 0)
g = Geo()                                                        # behind the rear bumper: its beam on the frame's ends
fs = g.sweep([Vector((x, 2.560 - .030 * (x / .60) ** 2, .610)) for x in np.linspace(.600, -.600, 5)], [(.018, .050), (-.018, .050), (-.018, -.050), (.018, -.050)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
for s in (1, -1):
    g.box((s * .400, 2.10, .560), (s * .480, 2.550, .660), "Chassis")
    rows = [[Vector((s * x, y, z)) for x, y in ((.700, 2.470), (.655, 2.470), (.655, 2.535))] for z in (ZFB, 1.29)]
    g.grid(rows, "CarPaint", (-s * .5, 1, 0), smooth=False)
INR.geo(g)

body = B.build("body", root)
Part().geo(BED).build("body_bed", body)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, m_ in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m_(PANE).build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- bonnet ----------------------------------------------------------------------------------------------------------------------------------
skin.panel(ZONES["bonnet"], paint, wall_mat="LampDark").build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# ---- front bumper: the low intake with the plate's flat place in it, the two upright recesses at its ends --------------------------------------
ZF = ZONES["bumper_front"]
low = [fi for fi in ZF if R_LI <= cell(fi)[0] < R_GB and cell(fi)[1] < CI["GE"] + 2]
cut = [fi for fi in ZF if R_DB <= cell(fi)[0] < R_LB and CI["GE"] + 2 <= cell(fi)[1] < CI["A0"] - 1]
P = Part()
with skin.holes(low + cut):
    skin.skin_part(P, [fi for fi in ZF if fi not in set(low + cut)], paint, back="PanelCavity", flange=.010, wall_mat="LampDark", skip_back=lambda fi: F[fi][3] >= CI["A0"] - 2)


def across(pts, step=.05):
    """A closed outline, the same on both sides, from its left half: [(x, z, corner radius)], from the lowest up."""
    half = [(x, z) for x, z, _r in pts]
    rad = [r for _x, _z, r in pts]
    return fit.soft(half + [(-x, z) for x, z in reversed(half)], rad + rad[::-1], step)


def well(Q, st, L, deep, floor, mat="CarPaint", uv=None):
    """An opening of outline L: its edge turned in softly, dark walls, a floor."""
    fit.drawn(st, Q, L, mat, .012)
    st.ring(Q, [(st.inset(L, .0008), -.010), (st.inset(L, .004), -.022), (st.inset(L, .006), -deep)], "LampDark", smooth=False)
    st.ladder(Q, st.inset(L, .003), 9, 2, floor, lambda q, e, x, f: -deep + .002, close=False, exact=True, uv=uv)


def behind(Q, cells, way):
    """The dark behind an opening."""
    k = Part()
    for fi in cells:
        k.face([k.vert(V[v] + way) for v in F[fi][0]], "LampDark")
    fit.absorb(Q, k.coarse(.4))


st = seat(low, from_front)
LL = across([(.452, .490, .030), (.528, .566, .022), (.482, .614, .022)])
well(P, st, LL, .060, "Trim", uv=lambda a, f: ATLAS.uv("slats", a, f))
behind(P, low, BACK * .066)
g = Geo()
yp = nose(0) - .004
g.rbox((-.282, yp, PLATE_F - .064), (.282, yp + .050, PLATE_F + .056), "TrimGrey", .008, 1)
P.geo(g)


def upright(Q):
    """The recess at the bumper's end: tall and narrow, wider at its foot; blind, with a round cover."""
    st = seat(left(cut), from_front)
    L = fit.soft([(.700, .552), (.812, .572), (.812, .820), (.772, .822), (.758, .670), (.692, .640), (.664, .598)], [.018, .022, .012, .012, .030, .014, .016], .05)
    well(Q, st, L, .040, "LampDark")
    behind(Q, left(cut), Vector((-.030, .034, 0)))
    c, n = st.lift((.742, .606), -.030)
    g = Geo()
    ax = (n + Vector((0, -1, 0))).normalized()
    g.lathe([(0, .030), (.012, .030), (.014, .024), (.010, .022), (.012, 0)], ["TrimGrey", "Silver", "TrimGrey", "TrimGrey"], c, ax, 14)
    Q.geo(g)


twice(P, upright)
fit.absorb(P, LIP_F)
P.build("body_panel_bumper_front", body)

# ---- grille: one heavy bright frame round two openings and the black bar between them ------------------------------------------------------------
P = Part()
st = seat(ZONES["grille"], from_front)
L0, tags = st.rounded(.0045, lambda q: .030 if q[1] > .9 else .060)
st.opening(P, L0, tags, "CarPaint", depth=.012)


def drawn_in(L, width):
    """An outline drawn in by an uneven width(outward normal in the flat, point); what the corners do is evened out along it."""
    n = len(L)
    seg = np.linalg.norm(np.roll(L, -1, 0) - L, axis=1)
    s = np.concatenate([[0], np.cumsum(seg)])
    M = 480                                                      # evenly spaced copies, smoothed there
    u = np.linspace(0, s[-1], M, endpoint=False)
    C = np.stack([np.interp(u, s, np.append(L[:, i], L[0, i])) for i in (0, 1)], 1)
    ker = np.exp(-(np.arange(-40, 41) * s[-1] / M / .042) ** 2)
    ker /= ker.sum()
    run_ = lambda v: np.convolve(np.concatenate([v[-40:], v, v[:40]]), ker, "valid")
    t = np.roll(C, -2, 0) - np.roll(C, 2, 0)
    t = np.stack([run_(t[:, 0]), run_(t[:, 1])], 1)
    t /= np.linalg.norm(t, axis=1)[:, None]
    nr = np.stack([-t[:, 1], t[:, 0]], 1)
    w = run_(np.array([width(a, q) for a, q in zip(nr, C)]))
    off = np.stack([np.interp(s[:-1], np.append(u, s[-1]), np.append(nr[:, i] * w, nr[0, i] * w[0])) for i in (0, 1)], 1)
    return L + off


def wide(n, q):
    """How broad the frame is: thick down its sides, thinner along the top and the foot."""
    side = sm((abs(n[0]) - .25) / .45)
    return lerp(.030 if n[1] < 0 else .050, .080, side)


fr = lambda k: drawn_in(L0, lambda n, q: wide(n, q) * k)
st.ring(P, [(st.inset(L0, .0005), -.016), (st.inset(L0, .0015), .006), (st.inset(L0, .005), .0125), (fr(.45), .0165), (fr(.86), .0120), (fr(.98), .0040), (fr(1.0), -.014)], "Chrome")
L1 = fr(1.0)
L2 = st.inset(L1, .016)
st.ring(P, [(L1, -.012), (L2, -.024)], "Gloss")                  # a black shoulder inside the bright frame
st.ring(P, [(L2, -.024), (st.inset(L2, .002), -.085)], "LampDark", smooth=False)
st.ladder(P, L2, 8, 3, "LampDark", lambda q, e, x, f: -.083, close=False, exact=True)
L1 = L2


def half_w(z):
    return st.span(L1[:, ::-1], z)[1]


def blade(z0, z1, mat, lev, deep=.020, n=8, more=.004):
    """A level bar across the opening: its face and its two edges turned in; lev(f) from its foot up."""
    w0, w1 = half_w(z0) + more, half_w(z1) + more
    rows = []
    for f in (0, .5, 1):
        w, z = lerp(w0, w1, f), lerp(z0, z1, f)
        rows.append([st.lift((lerp(-w, w, i / n), z), lev(f)) for i in range(n + 1)])
    rows = [[(p + BACK * deep, n_) for p, n_ in rows[0]]] + rows + [[(p + BACK * deep, n_) for p, n_ in rows[-1]]]
    ids = [[P.vert(p) for p, _n in r] for r in rows]
    for a, b in zip(ids, ids[1:]):
        for i in range(n):
            q = [a[i], a[i + 1], b[i + 1], b[i]]
            P.face(q, mat, None, False)


z_lo, z_hi = L1[:, 1].min(), L1[:, 1].max()
blade(.840, .922, "LampDark", lambda f: -.010 - .012 * f, .050)       # the bar between the openings
blade(z_lo + .001, z_lo + .016, "Gloss", lambda f: -.016, .040)
for z in (.948, .972, .996):
    blade(z - .0065, z + .0065, "Slat", lambda f: -.022 - .006 * f, .030)
for i in range(4):
    z = lerp(z_lo + .040, .814, i / 3)
    blade(z - .0060, z + .0060, "Slat", lambda f: -.026 - .006 * f, .030)
g = Geo()
for x in (-.30, -.15, 0, .15, .30):                              # the uprights behind the blades
    p, _n = st.lift((x, .80), -.050)
    g.box((x - .004, p.y, z_lo + .01), (x + .004, p.y + .010, z_hi - .004), "Slat")
P.geo(g)
k = Part()
for fi in ZONES["grille"]:
    k.face([k.vert(V[v] + BACK * .092) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.25))
P.build("body_panel_grille", body)

# ---- head lamps ------------------------------------------------------------------------------------------------------------------------------------
H, L_ = Part(), Part()
zl = left(ZONES["headlamp_L"])
flat0 = run(0)
st = seat(zl, flat0)
amax = st.P[:, 0].max()
L, tags = st.rounded(.0030, lambda q: .012 if q[0] < amax - .25 else (.075 if q[1] < 1.0 else .020))
st.opening(H, L, tags, "CarPaint", depth=.012)
st.bead(H, L, .0050, .0015, "LampDark", sink=.006)
N0 = st.inset(L, .0040)
CDIR = (BACK * .88 + Vector((-.47, 0, 0))).normalized()
lens = lambda q, e, x, f: -.0010 + .0050 * sm(e / .016)
st.ladder(L_, N0, 10, [0, .15, .5, .85, 1], "GlassLamp", lens, exact=True)
st.wall(H, N0, CDIR, [(.0, .003), (.004, .070)], "LampBlack")
st.ladder(H, st.inset(N0, .002), 9, 3, "lamp", lambda q, e, x, f: .068, go=CDIR, close=False, uv=lambda a, f: ATLAS.uv("lamp", a, f), exact=True)
a_in = N0[:, 0].min()
foot_ = lambda a: st.span(N0, a)[0]
roof_ = lambda a: st.span(N0, a)[1]


def light(Q, along, w, lev, mat, shell=None):
    """A light guide: a narrow band along a curve in the lamp's flat, raised off the housing; shell: its lit copy."""
    sp = cg.Spline([0.0] + list(np.cumsum([math.dist(p, q) for p, q in zip(along, along[1:])])), along)
    n = 14
    c = [np.array(sp(sp.x[-1] * i / n)) for i in range(n + 1)]
    t = [c[min(i + 1, n)] - c[max(i - 1, 0)] for i in range(n + 1)]
    nn = [np.array((-v[1], v[0])) / np.linalg.norm(v) for v in t]
    for part, lv, m, dw in ((Q, lev, mat, 0), (shell, lev + .0032, "LampShell", .0008)):
        if part is None:
            continue
        rows = [[st.lift(p + v * d, l)[0] for p, v in zip(c, nn)] for d, l in ((-w / 2 - dw, lv - (.022 if part is Q else 0)), (-w / 2 - dw, lv), (w / 2 + dw, lv), (w / 2 + dw, lv - (.022 if part is Q else 0)))]
        rows = rows if part is Q else rows[1:3]
        ids = [[part.vert(p) for p in r] for r in rows]
        for a, b in zip(ids, ids[1:]):
            for i in range(n):
                st.face(part, [a[i], a[i + 1], b[i + 1], b[i]], m, None, False)


# the day light: up the inner end, round the corner and along the lamp's foot
q0 = a_in + .030
light(H, [(q0 + .034, foot_(q0 + .034) + .062), (q0 + .072, foot_(q0 + .072) + .022), (q0 + .130, foot_(q0 + .130) + .017), (q0 + .260, foot_(q0 + .260) + .019), (q0 + .400, foot_(q0 + .400) + .024)],
      .013, -.0135, "Guide", RIGP["Headlight"])
g, gs = Geo(), Geo()
for a, r, inn in ((a_in + .205, .040, .030), (a_in + .315, .040, .030)):       # two lenses in bright pots, straight ahead
    p, _n = st.lift((a, lerp(foot_(a), roof_(a), .56)))
    c = p + CDIR * inn
    A = Vector((0, -1, 0))
    g.lathe([(-.050, r + .006), (.004, r + .006), (.004, r - .001), (-.014, r - .006)], ["LampBlack", "Chrome", "LampSilver"], c, A, 18)
    g.dome(c - A * .014, A, r - .006, .012, "LampLens", 18, 3)
    gs.dome(c - A * .0105, A, r - .007, .012, "LampShell", 18, 3)
g.shade(40)
H.geo(g)
RIGP["Headlight"].geo(gs)
# the indicator: an amber block at the rear end, over the light's end
a0, a1 = a_in + .375, amax - .050
M_ = fit.soft([(a0, roof_(a0) - .056), (a1 - .012, roof_(a1 - .012) - .056), (a1, roof_(a1) - .022), (a0 + .004, roof_(a0 + .004) - .020)], [.005] * 4, .05)
st.ladder(H, M_, 5, 2, "Trim", lambda q, e, x, f: -.0150, close=False, uv=lambda a, f: ATLAS.uv("amber", a, f), exact=True)
st.ring(H, [(M_, -.040), (M_, -.0150)], "LampSilver", smooth=False)
st.ladder(RIGP["TurnFront"], M_, 5, 2, "LampShell", lambda q, e, x, f: -.0118, close=False, exact=True)
k = Part()
for fi in zl:
    k.face([k.vert(V[v] + CDIR * .080) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(H, k.coarse(.4))
g = Geo()                                                        # the housing's ends, closed to the front and the top
end_ = [G[r][CI["GE"]] + Vector((.005, .004, 0)) for r in range(R_LB, NR)]
top_ = [G[LAST][c] + Vector((0, .004, -.007)) for c in range(CI["GE"], CI["A0"] + 1)]
g.grid([end_, [p + CDIR * .076 for p in end_]], "LampBlack", (1, 0, 0))
g.grid([top_, [p + CDIR * .074 for p in top_]], "LampBlack", (0, 0, -1))
H.geo(g)
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x + p.y, p.z))

# ---- rear bumper: a black step, bright corners, a flat black place for the plate in the middle ------------------------------------------------------
P = Part()
path = cg.Spline([0, .30, .60, .72, .80, .855, .915, .985, 1.06, 1.11], [(0, 2.6625), (.30, 2.6605), (.60, 2.652), (.715, 2.635), (.790, 2.600), (.838, 2.555), (.863, 2.500), (.876, 2.440), (.882, 2.375), (.884, 2.325)])
SEC = [(.700, .796, .140), (.700, .800, .026), (.700, .794, .016), (.700, .736, .013), (.700, .728, .013), (.660, .680, .010), (.640, .632, .000), (.600, .585, .022), (.560, .536, .058), (.560, .530, .140)]
us = [0, .13, .268, .276, .300, .312, .45, .60, .70, .765, .82, .87, .93, 1.02, 1.11]
CORNER = 5                                                       # from this station on the bright corner


def bump(i, j):
    u, (_a, z, inn) = us[i], SEC[j]
    x, y = path(u)
    d = path(min(u + 1e-3, 1.11)) - path(max(u - 1e-3, 0))
    n = Vector((d[1], -d[0], 0)).normalized() * -1
    if n.y < 0 and abs(x) < .8:
        n = -n
    if n.x < 0:
        n = -n
    if u < .28:
        n = Vector((0, 1, 0))
    if i <= 4 and 2 < j < 9:                                     # the plate's place: flat, 5 cm in
        k = 1 if i <= 3 else .25
        inn = lerp(inn, .058, k)
    q = Vector((x, y, z)) - n * inn
    if i >= len(us) - 3:                                         # its end slants
        q.y += (z - .600) * .26 * (i - len(us) + 4) / 3
    return q


NET = [[bump(i, j) for i in range(len(us))] for j in range(len(SEC))]
for sx in (1, -1):
    ids = {}
    vid = lambda j, i, key: ids.setdefault((j, i, key), P.vert(mir(NET[j][i], sx)))
    for j in range(len(SEC) - 1):
        for i in range(len(us) - 1):
            m = "Trim" if j < 3 else "LampDark" if j == 3 and i >= CORNER else "TrimGrey" if i < CORNER else "ChromeDark" if j < 8 else "Trim"
            q = [(j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i)]
            ps = [mir(NET[a][b], sx) for a, b in q]
            c = sum(ps, Vector()) / 4 - Vector((sx * .45, 2.42, .665))
            if (ps[2] - ps[0]).cross(ps[3] - ps[1]).dot(Vector((c.x * .5 if i > 7 else 0, c.y if 1 <= j < 8 else 0, c.z * (6 if j in (0, 8) else .5)))) < 0:
                q.reverse()
            P.face([vid(a, b, m) for a, b in q], m, None, 1 < j < 8 and i >= CORNER)
    e = [mir(NET[j][-1], sx) for j in range(len(SEC))]            # its end, closed
    c = P.vert(mir(sum((NET[j][-1] for j in range(1, 9)), Vector()) / 8 + Vector((-.030, 0, 0)), sx))
    e = [P.vert(p) for p in e]
    for a, b in zip(e, e[1:]):
        q = [c, a, b]
        if (P.v[q[1]] - P.v[q[0]]).cross(P.v[q[2]] - P.v[q[0]]).y > 0:
            q.reverse()
        P.face(q, "Trim", None, False)
g = Geo()                                                        # its back, and the ribs of the step
bk = [(-.80, 2.44), (-.72, 2.52), (0, 2.545), (.72, 2.52), (.80, 2.44)]
g.grid([[(x, y, z) for x, y in bk] for z in (.785, .540)], "PanelCavity", (0, -1, 0), smooth=False)
for i in range(4):
    y = 2.560 + .021 * i
    for s in (1, -1):
        g.box((s * .33, y, .7965), (s * .62, y + .008, .8035), "TrimGrey")
P.geo(g)
P.build("body_panel_bumper_rear", body)

# ---- tailgate: plain, a black grip in a sunk plate; a full inner side --------------------------------------------------------------------------------
P = Part()
skin.skin_part(P, ZONES["boot"], paint, wall_mat="LampDark", depth=.018)
g = Geo()
ybt = lambda z: hit((.02, 4, z), (0, -1, 0))[0].y
q = [(-.128, 1.088), (.128, 1.088), (.225, 1.205), (.225, 1.216), (-.225, 1.216), (-.225, 1.205)]
out_ = [(p.x, p.y) for p in sk.round_poly(q, [.016, .016, .010, .006, .006, .010], 3)]
shr = lambda k: [(x * k, 1.152 + (z - 1.152) * (1 - (1 - k) * 2.2)) for x, z in out_]
rows = [[(x, ybt(z) + d, z) for x, z in o + o[:1]] for o, d in ((out_, -.004), (out_, .006), (shr(.965), .007), (shr(.90), .003))]
g.grid(rows, "Trim", (0, 1, 0))
g.poly([(x, y, z) for x, y, z in rows[-1][:-1]], "LampDark", (0, 1, 0))
g.rbox((-.120, ybt(1.185) - .008, 1.160), (.120, ybt(1.185) + .012, 1.198), "Trim", .008, 2)
xg = .651
g.rbox((-xg, YB1, .852), (xg, YB1 + .038, 1.302), "CarPaint", .008, 1)
for z0, z1 in ((.90, 1.02), (1.08, 1.24)):                       # its inner side, pressed
    g.rbox((-.56, YB1 - .007, z0), (.56, YB1 + .010, z1), "CarPaint", .006, 1)
last_ = [G[LAST][c] for c in range(CI["RC"], NC)]
rail = [Vector((-p.x * .995, p.y, p.z)) for p in last_[:-1]] + [Vector((p.x * .995, p.y, p.z)) for p in reversed(last_)]
g.grid([[p + Vector((0, d, dz)) for p in rail] for d, dz in ((.003, -.010), (.004, .003), (-.008, .012), (-.046, .012), (-.056, .003), (-.056, -.022))], "Trim", lambda c: Vector((0, (c.y - 2.515) * 8, 1)))
for s in (1, -1):
    g.poly([(s * .650, 2.551, z) if e else (s * .650, 2.500, z) for z, e in ((1.306, 1), (1.329, 1), (1.329, 0), (1.306, 0))], "Trim", (s, 0, 0))
P.geo(g)
P.build("body_panel_boot", body)


# ---- doors ----------------------------------------------------------------------------------------------------------------------------------------------
def handle(g, y, z):
    a, na = hit((3, y - .085, z), (-1, 0, 0))
    b, nb = hit((3, y + .085, z), (-1, 0, 0))
    u, n = (b - a).normalized(), (na + nb).normalized()
    v = n.cross(u)
    c = (a + b) / 2
    g.slab(c + n * .0005, u, v, (.066, .036, .0025), "LampDark", .002, 1)
    g.slab(c + n * .019, u, v, (.100, .0125, .0075), "Chrome", .006, 2)
    for e in (-.082, .082):
        g.slab(c + u * e + n * .008, u, v, (.017, .013, .013), "Chrome", .005, 1)


for nm, key, yh, zh, card in (("door", "doorglass", -.290, 1.110, (-.95, -.20)), ("rdoor", "rdoorglass", .605, 1.152, (.02, .56))):
    DW, DP = Part(), Part()
    hi = max(V[v].dot(LEAN) for fi in ZONES[key + "_L"] for v in F[fi][0])
    ymid = .5 * (card[0] + card[1])
    rad = (lambda q: .030 if q[0] < -.6 else .016) if nm == "door" else (lambda q: (.085 if q[1] > hi - .2 else .050) if q[0] > .3 else .016)
    skin.window(ZONES[key + "_L"], DW, DP, skin.on_plane((0, 1, 0), LEAN), .004, rad, "Trim", .015, .0040, turn=16.0, n=9, rows=4)
    for s, sx in (("L", 1), ("R", -1)):
        P = Part()
        with skin.holes(ZONES[key + "_" + s]):
            skin.skin_part(P, ZONES[nm + "_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
        fit.absorb(P, DW if sx > 0 else fit.mirror(Part, DW))
        g0, g = Geo(), Geo()
        handle(g0, yh, zh)
        if nm == "rdoor":                                        # the post before the fixed light
            pts = [hit((3, y, z), (-1, 0, 0)) for y, z in ((.505, 1.300), (.512, 1.42), (.518, 1.54), (.522, 1.695))]
            for (a, na), (b, nb) in zip(pts, pts[1:]):
                g0.bar(a + na * .001, b + nb * .001, .020, .010, "Rubber", (na + nb).normalized())
        x1 = side_x(ymid, .95)
        g0.rbox((x1 - .100, card[0], .930), (x1 - .040, card[1], .985), "Dash", .012, 1)
        g.stamp(g0, mirror=sx < 0)
        g0.bm.free()
        P.geo(g)
        P.build("body_panel_%s_%s" % (nm, s), body)
        (DP if sx > 0 else fit.mirror(Part, DP)).build("body_panel_%s_%s_glass" % (nm, s), body, lambda p: (p.y, p.z))

# ---- mirrors ------------------------------------------------------------------------------------------------------------------------------------------------
g = Geo()
x0, x1, y0, y1, z0, z1 = .838, 1.034, -1.075, -.955, 1.236, 1.394
m_ = Geo()
m_.rbox((x0, y0, z0), (x1, y1, z1), "Chrome", .044, 2)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in m_.bm.verts:
    t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
    k = lerp(.60, 1.0, t ** .5)
    v.co.x, v.co.z = cx + (v.co.x - cx) * k, cz + (v.co.z - cz) * k
    if v.co.x > cx:                                              # the outer end tapers
        v.co.z = cz - .012 + (v.co.z - cz + .012) * (1 - .22 * (v.co.x - cx) / (x1 - cx))
    v.co.y += .20 * (v.co.x - x0)
for f in m_.bm.faces:
    if f.calc_center_median().z < cz - .034:
        f.material_index = m_.mi("Trim")
m_.shade(50)
g.stamp(m_)
m_.bm.free()
out = [(p.x, p.y) for p in sk.round_poly([(x0 + .016, z0 + .018), (x1 - .022, z0 + .030), (x1 - .022, z1 - .040), (x0 + .016, z1 - .020)], [.030] * 4, 3)]
g.poly([(a, y1 + .0015 + .20 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
xs_ = side_x(-1.060, 1.262)
g.bar((xs_ - .012, -1.075, 1.262), (x0 + .035, -1.035, 1.268), .085, .042, "Trim", (0, 0, 1), .012)
cp.side_pair(g, "body_panel_mirror", body)

rig = cp.empty("LampRig", root)
for nm in RIGP:
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# ---- small parts on the body ------------------------------------------------------------------------------------------------------------------------------------
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
fy = lambda x: S.foot(abs(x) / .79)[0]
cp.wiper(d, SG, (.62, fy(.62) + .075), (.20, fy(.20) + .075), blade=.60)
cp.wiper(d, SG, (-.04, fy(.04) + .050), (-.44, fy(.44) + .085), blade=.50)
for sx in (1, -1):
    # the step under the doors, on two arms
    pr = [(.742, .372), (.752, .398), (.900, .394), (.914, .378), (.908, .352), (.880, .338), (.770, .342)]
    ys = [(-1.120, .62), (-1.060, .95), (-1.00, 1), (0, 1), (.74, 1), (.80, .95), (.850, .62)]
    lift_ = lambda y: .024 * (y + 1.1) / 1.9
    rows = [[Vector((sx * (.742 + (x - .742) * k), y, z + lift_(y))) for x, z in pr + pr[:1]] for y, k in ys]
    d.grid(rows, "Trim", lambda c, sx=sx: Vector(((abs(c.x) - .83) * sx * .35, 0, c.z - .368 - lift_(c.y))))
    for r, w in ((rows[0], -1), (rows[-1], 1)):
        d.poly(r[:-1], "Trim", (0, w, 0))
    for y0_, y1_ in ((-.97, -.10), (.02, .70)):                  # its treads
        for x in (.785, .815, .845, .875):
            d.poly([(sx * (x + dx), y, .3985 - (x + dx - .752) * .027 + lift_(y)) for dx, y in ((-.008, y0_), (.008, y0_), (.008, y1_), (-.008, y1_))], "TrimGrey", (0, 0, 1))
    for y in (-.70, .45):
        d.box((sx * .50, y - .03, .385), (sx * .77, y + .03, .415), "Chassis")
    for y, zt, x_ in ((S.AY["F"] + S.AW + .010, .52, .872), (S.AY["R"] + S.AW + .010, .56, .885)):      # mud flaps
        d.rbox((sx * (x_ - .215), y - .006, .235), (sx * (x_ - .008), y + .006, zt), "Trim", .004, 1)
# the fuel flap on the bed's left side
ring_ = [(p.x, p.y) for p in sk.round_poly([(.985, 1.100), (1.135, 1.100), (1.135, 1.235), (.985, 1.235)], [.030] * 4, 4)]
vs = []
for k in (0, .0045):
    row = []
    for y, z in ring_:
        v = Vector((y - 1.060, z - 1.1675))
        v = v * (1 - k * 1.2 / v.length)
        p, n = hit((3, 1.060 + v.x, 1.1675 + v.y), (-1, 0, 0))
        row.append(p + n * .0014)
    vs.append(row + [row[0]])
d.grid(vs, "LampDark", (1, 0, 0))
Part().geo(d).build("body_details", body)

PIPE, PWAY = (-.430, 2.390, .462), Vector((0, .93, -.36)).normalized()
d = Geo()
cp.exhaust_tip(d, PIPE, r=.032, length=.20, N=14, facing=PWAY)
Part().geo(d).build("body_exhaust", body)
cp.exhaust_mouth(1, PIPE, .032, body, PWAY)

# ---- cabin --------------------------------------------------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL, YF, YR, XI = .560, Y_FW + .004, .845, .775
XN = XW - .016
YA = S.AY["F"] + S.AW + .035                                     # behind the front wheels' boxes
it.poly([(-XI, YA, ZFL), (XI, YA, ZFL), (XI, YR, ZFL), (-XI, YR, ZFL)], "Interior", (0, 0, 1))
it.poly([(-XN, YF, ZFL + .02), (XN, YF, ZFL + .02), (XN, YA, ZFL), (-XN, YA, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * XN, YF, z), (s * XN, YA, z)] for z in (ZFL, 1.20)], "Interior", (-s, 0, 0), smooth=False)
    it.poly([(s * XN, YA, ZFL), (s * XI, YA, ZFL), (s * XI, YA, 1.20), (s * XN, YA, 1.20)], "Interior", (0, 1, 0))
    it.grid([[(s * XI, y, ZFL) for y in (YA, 0, YR)], [(s * .800, y, .500) for y in (YA, 0, YR)], [(s * .820, y, .470) for y in (YA, 0, YR)]], "Interior", (s * .2, 0, 1), smooth=False)
    it.rbox((s * .772, -1.02, .505), (s * .802, .56, .530), "Trim", .006, 1)
it.poly([(-.78, YR, .50), (.78, YR, .50), (.78, YR, 1.31), (-.78, YR, 1.31)], "Interior", (0, -1, 0))
DX, DZ, DASH1 = .385, 1.195, -.820
cp.dashboard(it, YF + .05, DASH1, DZ, .745, .82, cluster_x=DX)
cp.steering_wheel(it, (DX, DASH1 + .130, DZ - .080), tilt=26.0, r=.188, spokes=3, column=.20)
for s in (1, -1):
    cp.seat(it, s * DX, -.560, .915, w=.53, cushion=.49, back_h=.60, recline=18.0, bolster=.045)
    it.rbox((s * DX - .20, -.52, ZFL), (s * DX + .20, -.12, .80), "Dash", .02, 1)
cp.seat(it, 0.0, .205, .930, w=1.36, cushion=.46, back_h=.56, recline=12.0, bench=True)
it.rbox((-.64, .25, ZFL), (.64, .60, .82), "Dash", .02, 1)
it.rbox((-.120, DASH1 - .05, ZFL), (.120, .02, .870), "Dash", .03)
cp.gear_lever(it, 0, -.600, .860, h=.14)
cp.rearview_mirror(it, (0.0, -.700, 1.650))
it.to_object("body_interior", body)

# ---- underside: the frame, axles, springs -----------------------------------------------------------------------------------------------------------------------------
u_ = Geo()
half = [p for p in G[0] if p is not None]
for a0, a1 in ((-2.60, S.AY["F"] - S.AW), (S.AY["F"] + S.AW, .90), (.895, S.AY["R"] - S.AW), (S.AY["R"] + S.AW, 2.42)):
    pts = [p for p in half if a0 - .004 <= p.y <= a1 + .012 and p.x > .40]
    if len(pts) > 1:
        u_.grid([[(-p.x + .006, p.y, p.z + .014) for p in pts], [(p.x - .006, p.y, p.z + .014) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
for ax, z in ((S.AY["F"], .470), (S.AY["R"], .640)):
    u_.poly([(-XW, ax - S.AW - .01, z), (XW, ax - S.AW - .01, z), (XW, ax + S.AW + .01, z), (-XW, ax + S.AW + .01, z)], "Underbody", (0, 0, -1))
for s in (1, -1):
    u_.box((s * .400, -2.15, .395), (s * .480, .90, .470), "Chassis")
    u_.box((s * .400, .90, .500), (s * .480, 2.45, .590), "Chassis")
    u_.box((s * .500, AXR - .72, .400), (s * .555, AXR + .74, .424), "Chassis")                # leaf springs
    u_.cyl((s * .20, AXF, .372), (s * .66, AXF, WR), .024, "Chassis", 8)
    u_.cyl((s * .34, AXF + .20, .335), (s * .66, AXF, WR - .10), .026, "Chassis", 8)
    u_.cyl((s * .34, AXF - .20, .335), (s * .66, AXF, WR - .10), .026, "Chassis", 8)
    u_.cyl((s * .42, AXR - .10, .350), (s * .42, AXR - .32, .600), .030, "BeamSteel", 8)
u_.rbox((-.30, -2.10, .310), (.30, -1.10, .390), "Chassis", .03, 1)
u_.rbox((-.13, -1.10, .330), (.13, -.45, .440), "Chassis", .04, 1)
u_.cyl((0, -.45, .400), (0, AXR - .12, .392), .036, "Chassis", 8)
u_.ball((0, AXR, WR), .135, "Chassis", 12, 6)
u_.cyl((-.70, AXR, WR), (.70, AXR, WR), .045, "Chassis", 10)
u_.rbox((.140, -.20, .330), (.390, .82, .440), "Chassis", .04, 1)                               # tank
u_.lathe([(0, 0), (0, .215), (.030, .330), (.110, .345), (.180, .330), (.200, .215), (.200, 0)], "Tire", (0, 2.130, .430), (0, 0, 1), 20)
P0 = Vector(PIPE)
u_.tube([(-.24, -1.05, .400), (-.30, -.40, .390), (-.30, .40, .390), (-.30, .86, .440), (-.30, AXR, .570), (-.36, AXR + .46, .560), P0 - PWAY * .24, P0 - PWAY * .17], .027, "Exhaust", 6)
u_.rbox((-.380, -.20, .340), (-.200, .42, .440), "Exhaust", .045, 1)
Part().geo(u_).build("body_under", body)

# ---- wheels: eighteen-inch alloy, six twin spokes, off-road tyres ------------------------------------------------------------------------------------------------------------------
WW, RIM = .265, .2286
af = cw.flange_a(WW)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="WheelDark", tyre=dict(crown=.005, blocks=.010, bulge=.010), valve=False,
             disc=dict(r=.158, a=af - .110, th=.024), caliper=dict(mat="BeamSteel"),
             face=[dict(kind="spokes", n=6, r0=.058, r1=RIM - .008, a0=af - .030, a1=af - .014, w0=.026, w1=.034, th=.030, th1=.022, curve=1.4, twin=.052, K=3, mat="Rim", side_mat="WheelDark", back_mat="WheelDark", phase=90.0),
                   dict(kind="ring", prof=[(af - .060, .030), (af - .024, .074), (af - .022, .050), (af - .024, .034)], mat="Rim", N=24),
                   dict(kind="cap", r=.036, a=af - .026, h=.012, mat="Silver", shape="flat", N=14),
                   dict(kind="lugs", n=6, r=.0585, a=af - .024, mat="WheelDark", size=.010, h=.010, phase=120.0)])
cw.add_wheels(root, wheel, wheel, .770, .775, AXF, AXR)

cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), (DX, DZ + .022), interior=.45, panels=cp.PANELS4)
cg.save(OUT)
