"""
The rally sedan (rally-sedan), an own design built from nothing:

  blender -b --python gen_rally_sedan.py -- <out .blend>

rally_sedan_shell.py holds the outer skin (cargrid.py's grid); here it is divided into parts. What is this car's own: a lamp running round
the corner with two round lights, a meshed slot with one painted bar between the lamps, a wide mouth and two pods in the bumper, a scoop
on the bonnet, a plain boot lid. Kept plain: the wing and what else makes it wilder are tuning parts
(gen_rally_sedan_parts.py). No badges, no lettering. One texture (rally-sedan.png beside the .blend).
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
import rally_sedan_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from rally_sedan_shell import CI, RI, NX, NR, NC, SK, JS, AXF, AXR, WR, ZC, RA

Geo = cp.Geo
NAME = "rally-sedan"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None


class Mine(Atlas):
    def _lamp(self, s, t):
        """The head lamp's floor: black, a few fine ribs; the light comes from the two bowls."""
        c = np.full(s.shape + (3,), .012)
        return self._mix(c, (.030, .031, .034), self._band((t * 9) % 1, .1, .45, .2) * self._band(t, .08, .92, .05))


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50),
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
skin.sharpen([G[S.SHOULDER][c] for c in range(CI["LE"] + 2, CI["BX"] + 2)])
skin.sharpen([G[LAST][c] for c in range(CI["WB"], CI["B1"] + 1)])
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["B1"] + 1)])
for c in ("HR", "WB", "B1"):
    skin.sharpen(T[CI[c] - NX])
skin.sharpen([T[j][S.CREASE] for j in range(2, CI["HR"] - NX + 1)])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
R_BI, R_LB, R_CH, R_MB, R_MT, R_LI, R_ML = (RI[k] for k in ("bi", "lb", "ch", "mb", "mt", "li", "ml"))
DOOR_R0 = R_LI + 1


def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if r < R_LB and c < CI["A0"]:
            return "bumper_front"
        if r < R_BI and c >= CI["B1"]:
            return "bumper_rear"
        if R_LB <= r < R_CH and c < CI["F1"]:
            return "grille"
        if R_LB <= r < R_CH and c < CI["LE"]:
            return "headlamp" + s
        if r >= R_CH and c < NX:
            return "bonnet"
        if CI["DF"] <= c < CI["DR"] and r >= DOOR_R0:
            return "door" + s
        if CI["DR"] <= c < CI["DE"] and r >= DOOR_R0:
            return "rdoor" + s
        if c >= CI["RC"] and r >= R_CH:
            return "boot"
        if c >= CI["R1"] and R_LB + 2 <= r < R_CH:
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
    if t == "ring" and r < R_ML and c >= CI["R2"] + 1:           # the tail's lower insert: LampDark, for the sky rim would turn it grey
        return "LampDark"
    if t == "ring" and r < R_LI:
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
    skin.window(ZONES[z], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .058, "CarPaint" if z == "glass_rear" else (lambda q: "Trim" if q[1] < foot_b(q[0]) + .03 else "CarPaint"),
           .015, .0045, band=.026, n=8, rows=4)
    glass[nm] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = Vector((-.47, 0, .88)).normalized()                                           # the side windows' tumblehome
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
BED = .0215                                                       # how far behind its pane the tail lamp's coloured fields lie
PANE = Part()


LID = Part()
ZT_LID = G[R_LB + 2][CI["R1"]].z


def tail_lamp(Q):
    st = seat(left(ZONES["taillamp_L"]), along_skin)
    a0, a1 = st.P[:, 0].min(), st.P[:, 0].max()
    zm = .5 * (st.P[:, 1].min() + st.P[:, 1].max())
    L, tags = st.rounded(1e-5, lambda q: (.040 if q[1] > zm else .070) if q[0] > .5 * (a0 + a1) else (.060 if q[1] > zm else .034))
    lid = lambda q: q[0] > S.col_s(CI["RC"], q[1]) - .002 and q[1] > ZT_LID        # up there the lamp's corner is the boot lid's
    st.opening(Q, L, tags, "CarPaint", depth=.012, only=lambda q: not lid(q))
    st.opening(LID, L, tags, "CarPaint", depth=.012, only=lid)
    st.bead(Q, L, .0045, .0018, "Trim")
    N = st.inset(L, .012)
    n0, n1 = N[:, 0].min(), N[:, 0].max()
    N[:, 0] = n1 - (n1 - N[:, 0]) * (n1 - n0 - .016) / (n1 - n0)
    st.ring(Q, [(st.inset(L, .0042), .0004), (N, .0012), (st.inset(N, .0012), -BED - .0006)], "Trim")
    x0, x1 = N[:, 0].min(), N[:, 0].max()
    # the pane is crowned from its foot to its head: a flat upright one only ever mirrors the road, the round of this one takes the sky
    st.ladder(PANE, st.inset(N, .0004), 11, [0, .07, .18, .34, .5, .66, .82, .93, 1], "GlassTail",
              lambda q, e, x, f: -.0016 + .0100 * (1 - abs(2 * f - 1) ** 2.3) * sm(min(x - x0, x1 - x) / .035), exact=True)
    st.ladder(Q, L, 11, 2, "LampDark", lambda q, e, x, f: -BED - .0060)                  # behind it, so no slit shows the sky
    st.ladder(Q, st.inset(N, .0004), 14, 4, "LampBlack", lambda q, e, x, f: -BED, close=False, exact=True)

    def s_at(x, z):
        """The place along the lamp that lies x out from the car's middle at height z."""
        lo, hi = x0 - .05, x1 + .05                              # x falls as s grows
        for _ in range(22):
            mid_ = .5 * (lo + hi)
            lo, hi = (mid_, hi) if st.lift(np.array((mid_, z)))[0].x > x else (lo, mid_)
        return .5 * (lo + hi)

    def turned(part, C, rel, mats, up=0.0, m=30):
        """A round turned into the panel: rel [(radius, height over the panel)], a material per band."""
        net = [[st.lift(np.array((s_at(C[0] + r * math.cos(a), C[1] + r * math.sin(a)), C[1] + r * math.sin(a))), -BED + h + up) for a in (2 * math.pi * j / m for j in range(m))] for r, h in rel]
        ids = [[part.vert(p_) for p_, _n in row] if r else [part.vert(row[0][0])] * m for row, (r, _h) in zip(net, rel)]
        for k in range(len(rel) - 1):
            for j in range(m):
                q = [ids[k][j], ids[k + 1][j], ids[k + 1][(j + 1) % m], ids[k][(j + 1) % m]]
                q = [v for n_, v in enumerate(q) if v != q[n_ - 1]]
                if len(q) < 3:
                    continue
                f = (part.v[q[1]] - part.v[q[0]]).cross(part.v[q[2]] - part.v[q[0]])
                part.face(q if f.dot(net[k + 1][j][1]) > 0 else q[::-1], mats[k] if isinstance(mats, list) else mats)

    zc = .5 * (N[:, 1].min() + N[:, 1].max())
    R1 = R2 = .0580                                              # the same size, side by side on the flat of the panel
    xi = st.lift(np.array((x1, zc)))[0].x
    C2 = (xi + .0240 + R2, zc)
    C1 = (C2[0] + R2 + .0240 + R1, zc)
    print("TAIL rounds: inner end at x %.3f, rounds at %.3f and %.3f, the outer one ends at %.3f of %.3f" % (xi, C2[0], C1[0], C1[0] + R1, st.lift(np.array((x0, zc)))[0].x))
    for nm in ("Brake", "TurnRear", "Reverse"):
        RIGP[nm] = Part()
    for C, R, mid, lit in ((C1, R1, "LensAmber", "TurnRear"), (C2, R2, "LensWhite", "Reverse")):
        a = R * .50                                              # within it the small round
        rel = [(0, .0040), (a * .62, .0030), (a - .004, .0000), (a, .0050), (a + .005, .0050), (a + .008, -.0030), (a + (R - a) * .45, .0060), (R - .011, .0075), (R - .006, .0020), (R - .004, .0085), (R, .0085), (R + .001, -.0060)]
        rel = [(r_, h_ + .0060) for r_, h_ in rel]               # clear of the panel, whose flat strips stand out where the car rounds
        turned(Q, C, rel, [mid, mid, mid, "LampSilver", "LensRedDeep", "LensRed", "LensRed", "LensRedDeep", "LampSilver", "LampSilver", "LampBlack"])
        # lit: a plain flat ring over the relief, so none of its slopes comes through
        turned(RIGP["Brake"], C, [(a + .007, .0160), (.5 * (a + R), .0165), (R - .006, .0160)], "LampShell")
        turned(RIGP[lit], C, rel[0:3], "LampShell", .0026)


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
    L, tags = st.rounded(1e-5, lambda q: .058 if q[1] < .70 else .026)
    st.opening(Q, L, tags, "CarPaint", depth=.012, only=lambda q: q[0] > a1 - .105)


Q = Part()
tail_lamp(Q)
tip_corners(Q)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))

# wheel arches: the skin's edge turned in, a liner, the inner wall
AR = []
LIP_F, LIP_R = Part(), Part()                                     # the arches' turned-in edge along the bumpers: it comes off with them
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
            own = LIP_F if ax < 0 and i < R_LB else LIP_R if ax > 0 and i >= len(edge) - 1 - R_BI else None
            if own:
                own.face([own.vert(m[v]) for v in q], "CarPaint", None, False)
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
Z_BAY, X_BAY, Y_RAD, Y_FW = 0.270, 0.515, -1.900, -0.860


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
        rows.append([Vector((sx * x, y, z)) for x, z in ((e.x + 0.012, zt), (e.x - 0.035, zt - 0.006), (X_BAY + 0.02, min(0.700, zt - 0.045)), (X_BAY, Z_BAY))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
    zs = S.HOOD_Z(AXF) - 0.085
    g.cyl((sx * .585, AXF + .02, 0.70), (sx * .585, AXF + .02, zs), 0.096, "CarPaint", 10, r1=0.084, caps=False)
    g.cyl((sx * .585, AXF + .02, zs - .004), (sx * .585, AXF + .02, zs + .004), 0.080, "BeamSteel", 10)
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-.735, -.37, 0, .37, .735)] for y, z in ((.05, .905), (0, .74), (0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, min(p.y + .05, -.865), .905)) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam0 = both_row(lambda c, s: pt(R_CH, c, 0, .022, s) + Vector((0, 0, -.002)), 0, CI["FC"])
slam0 = thin(slam0, 9)
slam1 = [Vector((p.x * (0.97 if abs(p.x) > .5 else 1), max(Y_RAD, p.y + .02), .700)) for p in slam0]
sheet(g, [slam0, slam1, [Vector((p.x, p.y, .650)) for p in slam1]], "CarPaint", (0, .5, 1))
for s in (1, -1):                                                # radiator frame, legs, crush cans
    g.box((s * .450, Y_RAD - .016, .215) if s > 0 else (-.560, Y_RAD - .016, .215), (.560, Y_RAD + .012, .664) if s > 0 else (-.450, Y_RAD + .012, .664), "CarPaint")
    lo, hi = sorted((s * .400, s * .490))
    g.box((lo, Y_RAD + .010, .375), (hi, -1.560, .485), "CarPaint")
    g.box((lo + .005, nose(.45) + .099, .414), (hi - .005, Y_RAD - .016, .496), "EngineMetal")
g.box((-.560, Y_RAD - .030, .200), (.560, Y_RAD + .020, .248), "Chassis")
xs = np.linspace(-.610, .610, 9)
fs = g.sweep([Vector((x, nose(x) + .090, .455)) for x in xs], [(0.022, 0.046), (0.004, 0.012), (0.004, -0.012), (0.022, -0.046), (-0.018, -0.046), (-0.018, 0.046)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
g.box((-.700, -1.930, .300), (-.610, -1.800, .470), "Reservoir")
INF.geo(g)
for s in (1, -1):                                                # radiator from the front, the fans from the engine's side
    a, b = sorted((0.0, s * .450))
    picture(INF, "rad", [(a, Y_RAD, .250), (b, Y_RAD, .250), (b, Y_RAD, .625), (a, Y_RAD, .625)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .262), (a, Y_RAD + .045, .262), (a, Y_RAD + .045, .655), (b, Y_RAD + .045, .655)], s < 0)
g = Geo()
g.box((-.440, Y_RAD + .030, .640), (.440, Y_RAD + .050, .672), "EngineBlock")
# the engine: block, sump, red-topped head, plenum, manifold, turbo
ze = S.HOOD_Z(-1.70) - .075
g.rbox((-.380, -1.700, .340), (.380, -1.260, .560), "EngineBlock", .030, 1)                  # the flat engine: wide and low, its heads at the sides
for s in (1, -1):
    lo, hi = sorted((s * .380, s * .440))
    g.box((lo, -1.680, .370), (hi, -1.280, .535), "EngineMetal")
    g.tube([(s * .26, -1.48, .560), (s * .22, -1.46, .680), (s * .06, -1.40, .720)], .030, "EngineBright", 6)
g.box((-.110, -1.700, .560), (.110, -1.420, ze - .004), "EnginePlastic")
g.rbox((-.270, -1.360, .760), (.270, -1.030, .835), "EngineBright", .012, 1)                      # the intercooler on top, under the scoop
g.tube([(.27, -1.20, .795), (.36, -1.10, .760), (.34, -.98, .640)], .034, "Hose", 6)
g.box((.330, -1.140, .400), (.450, -.940, .620), "Battery")
g.box((-.450, -1.180, .420), (-.300, -.920, .680), "EnginePlastic")
INF.geo(g)
picture(INF, "cover", [(-.105, -1.690, ze), (.105, -1.690, ze), (.105, -1.430, ze), (-.105, -1.430, ze)])

# ---- behind the rear bumper and under the boot lid
Z_BOOT, XB = 0.430, .512
bg = Geo()
for sx in (1, -1):
    rows = []
    for c in thin(range(CI["B1"], CI["RC"] + 1), 5):
        e = G[LAST][c]
        rows.append([Vector((sx * e.x + sx * .010, e.y, e.z - .016)), Vector((sx * .600, min(e.y, 1.96), .840)), Vector((sx * XB, min(e.y, 1.95), .815)), Vector((sx * XB, min(e.y, 1.94), Z_BOOT))])
    sheet(bg, rows, "BootLiner", lambda c, sx=sx: Vector((-sx, 0, .5)), other="CarPaint")
b1 = [T[CI["B1"] - NX][i] for i in (0, 4, 7, 10)]
fr = [(-1, q) for q in b1[:0:-1]] + [(1, q) for q in b1]
sheet(bg, [[Vector((s * p.x, p.y - .006, p.z - .016)) for s, p in fr], [Vector((s * min(p.x, XB), min(p.y, 1.52) + .02, .80)) for s, p in fr],
           [Vector((s * min(p.x, XB), 1.46, Z_BOOT)) for s, p in fr]], "BootLiner", (0, 1, .4))


def lid_edge(c, s):
    return pt(R_CH if c < CI["R1"] else R_LB + 2, c, 0, .016, s) + Vector((0, 0, .002))


le = [lid_edge(c, 1) for c in (CI["RC"], CI["R2"])] + [pt(R_CH, CI["R1"], 0, .016, 1)] + [lid_edge(c, 1) for c in (CI["R1"], CI["R0"])]
le = le + [Vector((-p.x, p.y, p.z)) for p in le[-2::-1]]
sheet(bg, [le, [Vector((p.x * .96, min(p.y - .05, 1.97), p.z - .006)) for p in le], [Vector((max(-XB, min(XB, p.x)), 1.945, Z_BOOT)) for p in le]], "BootLiner", (0, -1, .6), other="CarPaint")
bg.box((-XB, 1.46, Z_BOOT - .006), (XB, 1.945, Z_BOOT), "BootLiner")


def tail_in(x, z):
    return Vector((x, tail(x) - .128, z))


sheet(bg, [[tail_in(x, z) for x in np.linspace(-.660, .660, 9)] for z in (.345, .655)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    e = tail_in(.660, .4)
    sheet(bg, [[Vector((s * .660, y, z)) for y in (e.y, AXR + RA + .02)] for z in (.345, .655)], "CarPaint", (s, 0, 0))
    lo, hi = sorted((s * .440, s * .550))
    bg.box((lo, tail(.5) - .130, .410), (hi, tail(.5) - .078, .530), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .062, .470)) for x in np.linspace(.625, -.625, 9)], [(.022, .052), (.004, .012), (.004, -.012), (.022, -.052), (-.018, -.052), (-.018, .052)],
              "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
bg.cyl((-.150, 1.680, .300), (-.150, 1.680, .425), .222, "Underbody", 14)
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


def scoop(P, Y0, Y1, W0, W1, H, vanes=(-.36, .36)):
    """An air scoop: a square-shouldered lip over the skin, its mouth toward the nose, its back running out."""

    def at(u, k, up):                                            # u -1..1 across, k 0 mouth .. 1 back; up: share of the height
        w = lerp(W0, W1, k)
        x = u * w
        q, _n = hit((x, lerp(Y0 - .020 * (1 - u * u) * (1 - k), Y1, k), 3), (0, 0, -1))
        round_ = (1 - abs(u) ** 10) ** .7
        return q + Vector((0, 0, up * H * round_ * (1 - sm(k ** 1.35)) - .0015 - .006 * abs(u) ** 24))
    us = [-1, -.985, -.95, -.88, -.70, -.35, 0, .35, .70, .88, .95, .985, 1]
    ks = [0, .05, .16, .32, .50, .68, .85, 1]
    g = Geo()
    g.grid([[at(u, k, 1.0) for u in us] for k in ks], "CarPaint", (0, 0, 1))
    g.grid([[at(u, 0, 1.0) for u in us], [at(u, 0, .80) + Vector((0, .012, 0)) for u in us]], "CarPaint", (0, -1, -.4))      # the lip's thickness
    g.shade(50)
    P.geo(g)
    g = Geo()                                                    # the dark throat and its floor
    g.grid([[at(u, 0, .80) + Vector((0, .012, 0)) for u in us], [at(u, .30, .62) for u in us]], "LampDark", (0, -.3, -1))
    g.grid([[at(u, .30, .62) for u in us], [at(u, .30, 0) for u in us]], "LampDark", (0, -1, 0))
    g.grid([[at(u, 0, 0) + Vector((0, .006, .0060)) for u in us], [at(u, .30, 0) + Vector((0, 0, .0060)) for u in us]], "LampDark", (0, 0, 1))
    for u in vanes:                                        # two upright vanes
        a, b = at(u, .02, 0), at(u, .02, .80)
        g.bar(a, b, .009, .030, "TrimGrey", (0, 1, 0))
    P.geo(g)


scoop(P, -1.500, -1.035, .285, .250, .086)
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# front bumper: the wide mouth, the two pods
ZF = ZONES["bumper_front"]
low = [fi for fi in ZF if R_LI <= cell(fi)[0] < R_MB and cell(fi)[1] < CI["F2"] - 1]
pods = [fi for fi in ZF if R_ML <= cell(fi)[0] < R_MB and CI["F2"] + 1 <= cell(fi)[1] < CI["FD"]]
hole = set(low + pods)
P = Part()
with skin.holes(hole):
    skin.skin_part(P, [fi for fi in ZF if fi not in hole], paint, back="PanelCavity", flange=.010)


def intake(Q, cells, radii, deep, n):
    """A rounded opening with dark walls, the mesh a little way in and the radiator at its end."""
    st = seat(cells, whole)
    L, tags = st.rounded(.0020, radii)
    st.opening(Q, L, tags, "CarPaint", depth=.016)
    LI = st.inset(L, .0015)
    st.ring(Q, [(LI, -.012), (LI, -deep)], "LampDark", smooth=False)
    st.ladder(Q, LI, n, 4, "LampMesh", lambda q, e, x, f: -.0180, close=False, face_uv=ATLAS.mesh_uv, exact=True)
    z0, z1 = LI[:, 1].min(), LI[:, 1].max()
    st.ladder(Q, st.inset(LI, -.002), n, 2, "core", lambda q, e, x, f: -deep, close=False, uv=lambda a, f: ATLAS.uv("core", a, .12 + .62 * f), exact=True)


intake(P, low, lambda q: .040, .062, 14)


def pod(Q):
    intake(Q, left(pods), lambda q: .034, .060, 8)


twice(P, pod)
g = Geo()
zt, zb = .4415, .2305
top_ = both_row(lambda c, s: Vector((s * G[R_MB][c].x, G[R_MB][c].y, zt)), 0, CI["F2"] - 1)
bot_ = both_row(lambda c, s: Vector((s * G[R_LI][c].x, G[R_LI][c].y, zb)), 0, CI["F2"] - 1)
g.grid([[p + BACK * .014 for p in top_], [p + BACK * .066 for p in top_]], "LampDark", (0, 0, -1))
g.grid([[p + BACK * .014 for p in bot_], [Vector((p.x, q.y + .066, p.z)) for p, q in zip(bot_, top_)]], "LampDark", (0, 0, 1))
g.grid([[p + BACK * .066 for p in top_], [Vector((p.x, q.y + .066, p.z)) for p, q in zip(bot_, top_)]], "LampDark", (0, -1, 0))
P.geo(g)
k = Part()                                                       # its openings from behind
for fi in low + pods:
    k.face([k.vert(V[v] - skin.CN[(fi, v)] * (.068 if fi in low else .066)) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.2))
fit.absorb(P, LIP_F)
P.build("body_panel_bumper_front", body)

# rear bumper: the number plate's recess
ZR_ = ZONES["bumper_rear"]
plate = {fi for fi in ZR_ if R_ML + 1 <= cell(fi)[0] < RI["bt"] - 1 and cell(fi)[1] >= CI["R1"] + 1}
P = Part()
with skin.holes(plate):
    skin.skin_part(P, [fi for fi in ZR_ if fi not in plate], paint, back="PanelCavity")
skin.recess(P, list(plate), 0.026, "CarPaint", "CarPaint", -BACK)
g = Geo()
yp = tail(0) - .026
g.box((-.264, yp - .004, .470), (.264, yp + .0040, .590), "LampDark")
P.geo(g)
picture(P, "plate", [(.260, yp + .0046, .474), (-.260, yp + .0046, .474), (-.260, yp + .0046, .586), (.260, yp + .0046, .586)])
fit.absorb(P, LIP_R)
P.build("body_panel_bumper_rear", body)

with skin.holes(ZONES["taillamp_L"] + ZONES["taillamp_R"]):
    P = skin.panel(ZONES["boot"], paint)
fit.absorb(P, LID)
fit.absorb(P, fit.mirror(Part, LID))
P.build("body_panel_boot", body)
# doors with their glass
DOORS = {"door": ("doorglass_", (-.680, .190), .105, .800, lambda q, hi: .012),
         "rdoor": ("rdoorglass_", (.240, .860), .915, .826, lambda q, hi: (.060 if q[0] > .80 and q[1] > hi - .12 else .030 if q[0] > .80 else .012))}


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
        g.rbox((sx * (x0 - .020), yh - .078, zh - .019), (sx * (x0 + .0060), yh + .078, zh - .006), "LampDark", .004, 1)        # the hollow under the bar
        g.rbox((sx * (x0 - .010), yh - .092, zh - .012), (sx * (x0 + .022), yh + .092, zh + .020), "CarPaint", .010, 1)
        x1 = side_x((ya + yb) / 2, .45)
        lo, hi_ = sorted((sx * (x1 - .105), sx * (x1 - .150)))
        g.box((lo, ya + .16, .450), (hi_, yb - .12, .520), "Dash")                                                             # its card inside
        g.shade(35)
        P.geo(g)
        P.build("body_panel_%s_%s" % (nm, s), body)
        (DG if sx > 0 else fit.mirror(Part, DG)).build("body_panel_%s_%s_glass" % (nm, s), body, lambda p: (p.y, p.z))

# grille: the mesh in its slot, one painted bar across
P = Part()
skin.recess(P, ZONES["grille"], 0.045, "GrilleDark", "Trim", BACK, inset=0.004)
for fi in ZONES["grille"]:
    vs = F[fi][0]
    P.face([P.vert(V[v] + BACK * .016) for v in vs], "LampMesh", [skin.CN[(fi, v)] for v in vs], True, ATLAS.mesh_uv([(V[v].x, V[v].z) for v in vs]))
k = Part()
for fi in ZONES["grille"]:
    k.face([k.vert(V[v] + BACK * .048) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.3))
g = Geo()
path = both_row(lambda c, s: pt(R_LB + 1, c, .5, .004, s), 0, CI["F1"])
path[0].x += .008
path[-1].x -= .008
g.shade(30, g.sweep(path, [(-.014, -.0150), (.0020, -.0120), (.0045, .0), (.0020, .0120), (-.014, .0150)], "CarPaint", up=(0, 0, 1)))
P.geo(g)
P.build("body_panel_grille", body)

# head lamps: one unit round the corner, two round lights behind its glass, the indicator at its tip
H, L_ = Part(), Part()
zl = left(ZONES["headlamp_L"])
_c = seat(zl, along_skin).P
ca = _c[:, 0].max()
cdir = (BACK * .86 + Vector((-.50, 0, 0))).normalized()
st, N, rib, (cut, args) = skin.lamp_unit(H, L_, zl, lambda q: (.052 if q[1] < .65 else .022) if q[0] < ca - .25 else (.0085 if q[0] < ca - .085 else (.058 if q[1] < .70 else .026)), cdir, .050, "lamp", 9, "GlassLamp", lean=.35, split=.80)
P = Part()
st.ladder(P, N, 7, [0, .12, .88, 1], "LampShell", glow(rib), keep=lambda x, f: x > cut + .0013, **args)
RIGP["TurnFront"] = P
g = Geo()                                                        # the lamp's inner end and its roof, dark: the housing leans inward there
end_ = [pt(r, CI["F1"], 0, .004) + Vector((.006, 0, 0)) for r in range(R_LB, R_CH + 1)]
roof_ = [pt(R_CH, c, 0, .004) - Vector((0, 0, .006)) for c in range(CI["F1"], CI["LE"])]
g.grid([end_, [p + cdir * .062 + Vector((.026, 0, 0)) for p in end_]], "LampBlack", (1, 0, 0))
g.grid([roof_, [p + cdir * .060 for p in roof_]], "LampBlack", (0, 0, -1))
H.geo(g)
k = Part()                                                       # and all of it once more behind the reflector, whose slanted end leaves a corner open
for fi in zl:
    k.face([k.vert(V[v] + cdir * .076) for v in F[fi][0]], "LampBlack")
fit.absorb(H, k)
g, g2 = Geo(), Geo()
for x, z, r, deep, look in ((.458, .651, .057, .025, (.04, -1, .02)), (.600, .656, .060, .029, (.13, -1, .02))):
    LOOK = Vector(look).normalized()
    p, _n = hit((x, -4, z), (0, 1, 0))
    p = p + BACK * deep
    g.lathe([(-.048, r + .003), (.0020, r + .003), (.0050, r), (.0030, r - .0045), (-.010, r - .008), (-.026, r * .62), (-.036, r * .36)],
            ["LampBlack", "LampSilver", "LampSilver", "LampDark", "LampSilver", "LampSilver"], p, LOOK, 30)      # rim, dark step, the bowl
    g.dome(p - LOOK * .034, LOOK, r * .40, .022, "LampLens", 22, 4)
    g2.lathe([(-.0075, r - .0095), (-.0235, r * .62 - .001), (-.030, r * .42)], "LampShell", p, LOOK, 30)
    g2.dome(p - LOOK * .031, LOOK, r * .40, .022, "LampShell", 22, 4)
H.geo(g)
RIGP["Headlight"] = Part().geo(g2)
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))
x = S.outline(S.s_y(-.885))[0] + .002                                   # the side repeater's lit shell, 3 mm out of it all round
g = Geo()
g.rbox((x - .001, -.9165, .6225), (x + .0092, -.8555, .6515), "LampShell", .004, 1)
RIGP["TurnSide"] = Part().geo(g)
rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# mirrors
g = Geo()
x0, x1, y0, y1, z0, z1 = .835, 1.005, -.590, -.480, .945, 1.060
m_ = Geo()
m_.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", .038, 2)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in m_.bm.verts:
    t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
    k = lerp(.62, 1.0, t ** .5)
    v.co.x, v.co.z = cx + (v.co.x - cx) * k, cz + (v.co.z - cz) * k
    v.co.y += .16 * (v.co.x - x0)
m_.shade(50)
g.stamp(m_)
m_.bm.free()
out = [(p.x, p.y) for p in sk.round_poly([(x0 + .014, z0 + .012), (x1 - .014, z0 + .012), (x1 - .014, z1 - .012), (x0 + .014, z1 - .012)], [.028] * 4, 3)]
g.poly([(a, y1 + .0015 + .16 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
g.bar((.750, -.600, .955), (x0 + .03, -.545, .972), .070, .036, "CarPaint", (0, 0, 1), .012)
cp.side_pair(g, "body_panel_mirror", body)

# small parts on the body
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.52, -.760), (.18, -.815), blade=.52)
cp.wiper(d, SG, (-.06, -.860), (-.40, -.790), blade=.46)
for s in (1, -1):
    x = S.outline(S.s_y(-.885))[0] + .002
    lo, hi = sorted((s * (x - .006), s * (x + .0062)))            # the side repeater
    d.rbox((lo, -.914, .6250), (hi, -.858, .6490), "LensAmber", .004, 1)
d.rbox((.230, 1.700, .175), (.600, 1.980, .300), "Exhaust", .045, 1)
Part().geo(d).build("body_details", body)
d = Geo()                                                        # the tail pipe by itself: the garage changes it
cp.exhaust_tip(d, (.480, 2.195, .240), r=.048, length=.22, N=16)
Part().geo(d).build("body_exhaust", body)
cp.exhaust_mouth(1, (.480, 2.195, .240), .048, body)

# ---- cabin ----------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL, YF, YS, YR = .230, -.860, .830, 1.200                       # floor, front wall, where the wheel boxes begin, the rear seat's back
XI, XWB = .700, .520
it.poly([(-XI, YF, ZFL), (XI, YF, ZFL), (XI, YS, ZFL), (XWB, YS, ZFL), (XWB, YR, ZFL), (-XWB, YR, ZFL), (-XWB, YS, ZFL), (-XI, YS, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * XI, y, ZFL) for y in (YF, -.78)], [(s * .700, y, .86) for y in (YF, -.78)]], "Interior", (-s, 0, 0))
    it.grid([[(s * XI, y, ZFL) for y in (-.78, 0, .62)], [(s * .755, y, .330) for y in (-.78, 0, .62)]], "Interior", (-s, 0, 0))
    low_ = [(XI, .62), (XI, YS), (XWB, YS), (XWB, YR)]
    it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .80) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
    it.poly([(s * XWB, YS, .80), (s * XI, YS, .80), (s * XI, YR, .80), (s * XWB, YR, .80)], "Interior", (0, 0, 1))
    it.grid([[(s * .712, y, .80) for y in (.80, 1.00, YR, 1.42)], [(s * x, y, z) for x, y, z in ((.712, .80, .955), (.712, 1.00, .962), (.712, YR, .970), (.700, 1.42, .978))]], "Interior", (-s, 0, 0))
    it.rbox((s * .725, -.74, .300), (s * .790, .62, .320), "Trim", .006, 1)                                          # sill plate
it.poly([(-.715, YR, ZFL), (.715, YR, ZFL), (.715, YR, .960), (-.715, YR, .960)], "Interior", (0, -1, 0))
it.poly([(-.712, YR, .960), (.712, YR, .960), (.690, 1.42, .965), (.450, 1.585, .980), (-.450, 1.585, .980), (-.690, 1.42, .965)], "Interior", (0, 0, 1))      # the shelf under the rear window
DX, DZ = .350, .885
cp.dashboard(it, -.845, -.470, DZ, .68, .50, cluster_x=DX)
cp.steering_wheel(it, (DX, -.345, .810), tilt=22.0, r=.180, spokes=3, column=.20)
for s in (1, -1):
    cp.seat(it, s * DX, -.150, .470, w=.50, cushion=.48, back_h=.60, recline=18.0, bolster=.055)
cp.seat(it, 0.0, .640, .480, w=1.04, cushion=.44, back_h=.52, recline=18.0, bench=True)
it.rbox((-.085, -.56, ZFL), (.085, .34, .450), "Dash", .03)
cp.gear_lever(it, 0.0, -.270, .450, h=.12)
cp.rearview_mirror(it, (0.0, -.320, 1.275))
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
for ax0, ax1 in ((-2.03, AXF - RA), (AXF + RA, AXR - RA), (AXR + RA, 1.72)):
    pts = [p for p in half if ax0 - .03 <= p.y <= ax1 + .012 and abs(p.x) > .60]
    pts.sort(key=lambda p: p.y)
    if len(pts) > 1:
        u_.grid([[(-p.x + .004, p.y, p.z + .010) for p in pts], [(p.x - .004, p.y, p.z + .010) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    u_.poly([(-.52, ax - RA, zu), (.52, ax - RA, zu), (.52, ax + RA, zu), (-.52, ax + RA, zu)], "Underbody", (0, 0, -1))
u_.rbox((-.15, -1.45, .115), (.15, -1.00, .185), "Chassis", .03)
u_.rbox((-.11, -1.00, .12), (.11, -.55, .18), "Chassis", .03)
u_.cyl((0, -.55, .150), (0, AXR - .12, .165), .030, "Chassis", 6)
u_.ball((0, AXR, .185), .075, "Chassis", 8, 4)
for s in (1, -1):
    u_.cyl((s * .08, AXR, .185), (s * .64, AXR, WR), .022, "Chassis", 8)
    u_.cyl((s * .45, AXR - .20, .185), (s * .63, AXR, WR - .10), .024, "Chassis", 8)
    u_.cyl((s * .42, AXF, .230), (s * .64, AXF, WR), .020, "Chassis", 8)
    u_.cyl((s * .42, AXF + .16, .185), (s * .63, AXF, WR - .10), .024, "Chassis", 8)
u_.tube([(.18, -1.00, .140), (.25, -.60, .135), (.25, .90, .135), (.36, 1.45, .200), (.40, 1.70, .250)], .028, "Exhaust", 6)
u_.tube([(.480, 1.96, .240), (.480, 2.02, .240)], .030, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: the seven-spoke alloy ---------------------------------------------------------------------------------------
WW, RIM = .225, .2159
af = cw.flange_a(WW)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.005), valve=False,
             disc=dict(r=.163, a=af - .086, th=.022), caliper=dict(mat="Caliper"),
             face=[dict(kind="spokes", n=5, twin=.062, r0=.050, r1=RIM - .009, a0=af - .036, a1=af - .008, w0=.027, w1=.030, th=.028, mat="Rim", side_mat="RimShade", curve=.4),
                   dict(kind="ring", prof=[(af - .066, 0.0), (af - .066, .066), (af - .036, .066), (af - .036, 0.0)], mat="Rim", N=20),
                   dict(kind="cap", r=.030, a=af - .036, h=.008, mat="RimShade", shape="flat"),
                   dict(kind="lugs", n=5, r=.050, a=af - .036, mat="RimDark", size=.008, h=.010, phase=90.0 + 36)])
cw.add_wheels(root, wheel, wheel, .745, .7475, AXF, AXR)

DIAL = (DX, DZ + .022)                                        # between the dials, and their height (cp.dashboard)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.44, panels=cp.PANELS4)
cg.save(OUT)
