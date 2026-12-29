"""
The three-door hot hatch of the eighties (hatch-80s), built from nothing:

  blender -b --python gen_hatch_80s.py -- <out .blend>

hatch_80s_shell.py holds the outer skin (one grid of quads whose lines are the car's own part lines); here it is divided into parts along
those lines (cargrid.py). What is this car's own: one black grille from wing to wing with four round lamps in it and a thin red line round
it; bumpers, arch trims, rub strips and sills in grained black plastic; a broad rear pillar behind a long side window; square tail lamps.
Game-ready: one texture (hatch-80s.png beside the .blend). No badges, no lettering, no plates.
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
import hatch_80s_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from hatch_80s_shell import CI, RI, NX, NR, NC, SK, AXF, AXR, WR, ZC, RA

Geo = cp.Geo
NAME = "hatch-80s"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

# the tail lamp's picture: t from its foot (0) to its head (1), s from its inner end to its outer one
T_LOW, T_UP, S_CUT = (.03, .535), (.565, .97), .46


class Mine(Atlas):
    """This car's own pictures."""

    def _cooler(self, s, t):
        """The tail lamp behind its pane: red in four ribbed rows below, above it the clear reversing lamp inside and the amber one outside."""
        c = np.full(s.shape + (3,), 1.0) * (.060, .004, .005)
        rib = np.clip(1 - 2.2 * (np.abs(((s * 34) % 1) - .5) + np.abs(((t * 22) % 1) - .5)), 0, 1)
        fields = (((.02, .98), T_LOW, (.62, .014, .018)), ((.02, S_CUT - .012), T_UP, (.56, .54, .53)), ((S_CUT + .012, .98), T_UP, (.72, .200, .016)))
        for (s0, s1), (t0, t1), tone in fields:
            deep = .66 + .34 * np.clip((t - t0) / (t1 - t0) * 1.4, 0, 1)
            c = self._mix(c, np.array(tone) * ((.74 + .48 * rib) * deep)[..., None], self._band(t, t0, t1, .008) * self._band(s, s0, s1, .008))
        for k in (.155, .282, .408):
            c = self._mix(c, (.16, .004, .006), self._band(t, k - .010, k + .010, .005) * self._band(s, .02, .98, .008))
        return c

    def _lamp(self, s, t):
        """A round lamp seen through its ribbed glass: upright ribs, bright where the bulb stands, a dark hood before it, shade at the rim."""
        x, y = (s - .5) * 2, (t - .5) * 2
        d = np.hypot(x, y)
        rib = .5 + .5 * np.cos(x * np.pi * 15)
        c = np.repeat((.40 + .16 * rib + .10 * y)[..., None], 3, 2) * np.array((.97, 1.0, 1.04))
        c = self._mix(c, (.92, .93, .95), np.exp(-(d / .42) ** 2) * (.45 + .35 * rib))
        c = self._mix(c, (.10, .105, .11), self._band(np.abs(y + .02), -.1, .010, .012) * self._band(np.abs(x), -.1, .90, .05) * .55)      # the glass' two fields
        c = self._mix(c, (.16, .165, .175), (1 - self._step(d, .150, .025)) * .75)
        c = self._mix(c, (.95, .95, .96), 1 - self._step(d, .060, .020))
        return self._mix(c, (.07, .072, .078), self._step(d, .86, .10) * .85)

    def _mesh(self, s, t):
        return Atlas._mesh(self, s, t) * .42                     # black honeycomb


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.030, 0.031, 0.033), 0.0, 0.70), Gloss=((0.0065, 0.0065, 0.0075), 0.0, 0.2), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50),
             Silver=((.62, .63, .65), 0.0, .3), RedLine=((.56, .012, .014), 0.0, .4), Seat=((0.045, 0.045, 0.050), 0.0, 0.70), SeatRed=((0.30, 0.020, 0.022), 0.0, 0.70), TailWall=((.10, .005, .005), 0.0, .4))
hl.materials()
cp.mat("GlassTail", (.030, .032, .036), 0.0, .05, .10)            # the tail lamps' pane: clear, the colours lie behind it. Dark, for a pale one veils them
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
R_LI, R_B0, R_B1, R_B2, R_BI, R_GL, R_GT, R_HH = (RI[k] for k in ("li", "b0", "b1", "b2", "bi", "gl", "gt", "hh"))
C_BT, C_GL = CI["B1"] + 1, CI["B1"] + 2                          # where the hatch begins under the roof's end, and its window
C_QE = CI["BX"] + 3                                               # the side window's cells end here, on the broad pillar


def crease(row, a, b):
    skin.sharpen([G[row][c] for c in range(CI[a], CI[b] + 1) if G[row][c] is not None])


for r_ in (R_LI, R_B0, R_BI):
    crease(r_, "F0", "A0")
    crease(r_, "B1", "R0")
crease(R_LI, "A1", "B0")
crease(R_B1, "F0", "A0")
crease(R_B1, "B1", "R0")
crease(R_GL, "F0", "FC")
crease(R_GT, "K", "R0")
crease(R_GT - 1, "K", "R0")
crease(LAST, "WB", "FB")
crease(LAST, "CS", "R0")
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["FB"] + 1)])
for c in ("HR", "WB", "B1"):
    skin.sharpen(T[CI[c] - NX])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if c < NX and r >= R_GL:
            return "mouth" if r < R_GT else "bonnet"
        if c < CI["A0"] and r < R_BI:
            return "bumper_front"
        if CI["DF"] <= c < CI["DR"] and r >= R_B0:
            return "door" + s
        if CI["BS"] + 1 <= c < CI["LI"] and R_GT <= r < R_HH:
            return "taillamp" + s
        if c >= CI["B1"] and r < R_BI:
            return "bumper_rear"
        if c >= CI["LI"] or c >= CI["CS"] and r < R_GT or c >= CI["FB"] and r >= R_HH:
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
    if 1 <= r < SK - 2 and CI["QG"] <= c < C_QE:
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
    """Paint; black plastic: the lip, the bumpers' bands, the sills, the belt's seal, the mirror's corner, the cowl."""
    _v, t, r, c, _s = F[fi]
    if t == "ring":
        if c < CI["A0"] and r < R_LI:
            return "Trim"
        if (c < CI["A0"] or c >= CI["B1"]) and R_B0 <= r < R_BI:
            return "TrimGrey"
        if CI["A1"] <= c < CI["B0"] and r < R_B0:
            return "TrimGrey"
    if t == "top" and (r + NX == CI["HR"] or r + NX == C_BT):
        return "Trim"
    if t == "side":
        if r == 0 and CI["DF"] <= c < CI["DR"]:
            return "Trim"
        if r < SK - 2 and CI["DF"] <= c < CI["GS"]:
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


drawn, dense, soft = fit.drawn, fit.dense, fit.soft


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


# ---- body -----------------------------------------------------------------------------------------------------------------
def body_back(fi):
    _v, t, r, c, _s = F[fi]
    return "CarPaint" if t == "ring" and not (CI["HR"] <= c < CI["B1"]) else "Interior"


def no_back(fi):
    _v, t, r, c, _s = F[fi]
    return t == "ring" and (CI["DF"] <= c < CI["DR"]) and r < R_B0


B = Part()
OPEN = [fi for z in ("glass_front", "quarter_L", "quarter_R", "taillamp_L", "taillamp_R", "mouth") for fi in ZONES[z]]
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
post = [(G[r][CI["DR"]], (G[r][CI["DR"] + 1] - G[r][CI["DR"] - 1]).normalized()) for r in range(R_B0, NR)] + [(W[r][CI["DR"] - CI["WB"]], (W[r][CI["DR"] + 1 - CI["WB"]] - W[r][CI["DR"] - 1 - CI["WB"]]).normalized()) for r in range(1, SK)]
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

# behind the gaps between two panels, where no flange of the body's reaches: over the rear bumper, round the tail lamps
runs = [([(G[R_BI][c], G[R_BI + 1][c] - G[R_BI - 1][c]) for c in range(CI["B1"], NC)], .018, .017, Vector((.4, 1, 0))),
        ([(G[R_GT][c], G[R_GT + 1][c] - G[R_GT - 1][c]) for c in range(CI["CS"], CI["LI"] + 1)], .014, .021, Vector((.2, 1, 0))),
        ([(G[r][CI["LI"]], G[r][CI["LI"] + 1] - G[r][CI["LI"] - 1]) for r in range(R_GT - 1, R_HH + 2)], .014, .021, Vector((0, 1, .2))),
        ([(G[R_HH][c], G[R_HH + 1][c] - G[R_HH - 1][c]) for c in range(CI["FB"], CI["LI"] + 1)], .014, .021, Vector((.2, 1, .2)))]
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

# ---- windscreen, the long side window ---------------------------------------------------------------------------------------
glass = {}
foot, head = T[CI["WB"] - NX][0], T[CI["WT"] - NX][0]
P = Part()
skin.window(ZONES["glass_front"], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .040, "CarPaint", .021, .0046, band=.012, n=8, rows=4)
glass["body_glass_front"] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = Vector((-.487, 0, .873)).normalized()                      # the side windows' tumblehome


def quarter(Q, P):
    st = seat(left(ZONES["quarter_L"]), skin.on_plane((0, 1, 0), LEAN))
    pts = [(.4970, .9640), (.950, .9670), (1.335, .9740), (1.352, 1.010), (1.225, 1.180), (1.105, 1.312), (.800, 1.3160), (.4970, 1.3120)]
    flat_ = [(y, on_side(y, z)[0].dot(LEAN)) for y, z in pts]
    L = clamp(st, soft(flat_, [.022, .3, .030, .030, .3, .045, .3, .022], .05), .003)
    drawn(st, Q, L, "CarPaint", .007, inside="Interior")
    st.bead(Q, L, .019, .0046)
    st.ladder(P, st.inset(L, .016), 8, 3, "Glass", lambda q, e, x, f: -.0016, exact=True)


Q, P = Part(), Part()
quarter(Q, P)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
glass["body_glass_quarter_L"] = (P, lambda p: (p.y, p.z))
glass["body_glass_quarter_R"] = (fit.mirror(Part, P), lambda p: (p.y, p.z))
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse")}

# ---- the mouth from wing to wing: the hollow stays with the body, grille and lamps stand in it -------------------------------
st_m = seat(ZONES["mouth"], whole)
MX, MZ0, MZ1 = .6520, .5580, .7370
LG = clamp(st_m, soft([(-MX, MZ0), (MX, MZ0), (MX - .006, MZ1), (-MX + .006, MZ1)], .014, .06), .0030)
drawn(st_m, B, LG, "CarPaint", .012)
st_m.ring(B, [(LG, -.010), (st_m.inset(LG, .001), -.088)], "LampDark", smooth=False)
st_m.ladder(B, st_m.inset(LG, .001), 10, 2, "LampDark", lambda q, e, x, f: -.088, close=False, exact=True)

# ---- tail lamps: one square unit a side, its inner edge slanted ----------------------------------------------------------------
BED = .0062


def cut_poly(poly, axis, at, sign):
    """The part of a flat outline on one side of a line across it."""
    out_ = []
    for p, q in zip(poly, poly[1:] + poly[:1]):
        dp, dq = sign * (p[axis] - at), sign * (q[axis] - at)
        if dp >= 0:
            out_.append(p)
        if dp * dq < 0:
            k_ = dp / (dp - dq)
            out_.append((lerp(p[0], q[0], k_), lerp(p[1], q[1], k_)))
    return out_


def tail_lamp(home):
    a, b, c = Vector((.776, 1.794, .775)), Vector((.458, 1.916, .775)), Vector((.664, 1.832, .947))
    TU = (a - b).normalized()                                    # from its inner end to its outer one
    TN = TU.cross(c - (a + b) / 2).normalized()
    TN = TN if TN.y > 0 else -TN
    TV = TN.cross(TU)
    TV = TV if TV.z > 0 else -TV
    st = seat(left(ZONES["taillamp_L"]), skin.on_plane(TU, TV))
    at = lambda x, z: hit((x, 4, z), (0, -1, 0))[0]
    side_ = lambda y, z: on_side(y, z)[0]
    pts = [at(.470, .7830), at(.640, .7830), side_(1.768, .7830), side_(1.762, .860), side_(1.752, .9390), at(.655, .9400), at(.553, .9400)]
    L = [(p.dot(TU), p.dot(TV)) for p in pts]
    if sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(L, L[1:] + L[:1])) * st.P.shape[0] and fit.sk.area2(np.array(L)) * fit.sk.area2(st.P) < 0:
        L = L[::-1]
    L = clamp(st, soft(L, .012, .035), .0038)
    drawn(st, home, L, "CarPaint", .012)
    st.bead(home, L, .0050, .0016, "LampDark", sink=.006)
    NT, NI = st.inset(L, .0040), st.inset(L, .0054)
    st.ladder(home, L, 7, 4, "LampDark", lambda q, e, x, f: -BED - .0110)
    pane = Part()
    st.ladder(pane, NT, 9, [0, .12, .38, .64, .88, 1], "GlassTail", lambda q, e, x, f: -.0014 + .0045 * sm(e / .020), exact=True)
    st.ring(home, [(NT, -.0040), (NI, -BED)], "TailWall", smooth=False)
    a0, a1, b0, b1 = NI[:, 0].min(), NI[:, 0].max(), NI[:, 1].min(), NI[:, 1].max()
    place = lambda qs: [ATLAS.uv("cooler", min(1, max(0, (q[0] - a0) / (a1 - a0))), min(1, max(0, (q[1] - b0) / (b1 - b0)))) for q in qs]
    bed = lambda q, e, x, f: -BED
    st.ladder(home, NI, 9, 8, "Trim", bed, exact=True, close=False, face_uv=place)
    whole_ = [tuple(q) for q in NI]
    for nm_, (s0, s1), (t0, t1), rows_ in (("Brake", (0, 1), T_LOW, 4), ("Reverse", (0, S_CUT - .012), T_UP, 3), ("TurnRear", (S_CUT + .012, 1), T_UP, 3)):
        poly = whole_
        for axis, v, sign in ((0, lerp(a0, a1, s0), 1), (0, lerp(a0, a1, s1), -1), (1, lerp(b0, b1, t0), 1), (1, lerp(b0, b1, t1), -1)):
            poly = cut_poly(poly, axis, v, sign)
        poly = np.array([p for i, p in enumerate(poly) if math.dist(p, poly[i - 1]) > 4e-4])
        st.ladder(RIGP[nm_], poly, 8, rows_, "LampShell", lambda q, e, x, f: -BED + .0040, exact=True, close=False)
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


def dark_edges(part, tone="TrimGrey"):
    """The skin's own turned edge in the wheel openings goes black with the trims."""
    n = 0
    for i, f in enumerate(part.f):
        if part.mat[i] == "CarPaint":
            for ax in (AXF, AXR):
                if all(abs(p.x) > .70 and p.z < ZC + RA + .01 and (math.hypot(p.y - ax, p.z - ZC) if p.z > ZC else abs(p.y - ax)) < RA + .0012 for p in (part.v[k] for k in f)):
                    part.mat[i] = tone
                    n += 1
                    break
    print("EDGES %d black in the wheel openings" % n)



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
            look_face(own, [m[i], m[i + 1], m1[i + 1], m1[i]], "TrimGrey", look)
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


def side_strip(P, rows, mat, sx, smooth=True, look=None):
    """Bands over the car's side: rows of (y, z, metres out of the skin)."""
    g = Geo()
    pts = []
    for row in rows:
        line = []
        for y, z, o, *by in row:                                  # by: moved along the side after that (over an opening's edge)
            p, n = on_side(y, z)
            p = p + n * o + (Vector((0, *by)) if by else Vector())
            line.append(Vector((sx * p.x, p.y, p.z)))
        pts.append(line)
    g.grid(pts, mat, look or (lambda c: Vector((sx, 0, 0))), smooth=smooth)
    g.shade(48)
    P.geo(g)


BAND = [(.0015, -.024), (.0015, .0085), (.0090, .0115), (.0440, .0100), (.0570, .0060), (.0620, -.0030)]      # its section: metres from the opening, out of the skin


def arch_band(P, ax, z_end, way, sx, band=BAND, mat="TrimGrey", over=.0040):
    """The plastic trim round a wheel arch: up from the sill, over the top, down to the bumper's upper edge. way: where the bumper lies (-1 ahead, 1 behind)."""
    rows = []
    for d, o in band:
        r = RA + d
        e = over if d < .002 else 0                              # its inner edge covers the panel's own
        line = [(ax - way * r, z, o, way * e, 0) for z in (.212, .256, ZC)]
        a1 = math.pi - math.asin((z_end - ZC) / r)
        n = 17
        line += [(ax - way * r * math.cos(a1 * i / n), ZC + r * math.sin(a1 * i / n), o, way * e * math.cos(a1 * i / n), -e * math.sin(a1 * i / n)) for i in range(1, n + 1)]
        rows.append(line)
    # (its inner wall looks at the wheel: sideways alone would leave that to chance)
    side_strip(P, rows, mat, sx, look=lambda c: Vector((sx, 0, 0)) + Vector((0, ax - c.y, min(0, ZC - c.z))).normalized() * .2)


RUB = ((.4550, -.003), (.4600, .0100), (.4680, .0125), (.5080, .0125), (.5160, .0100), (.5210, -.003))


def rub_strip(P, y0, y1, sx, n=5):
    """The rub strip along the flank, its ends closed."""
    ys = np.linspace(y0, y1, n)
    side_strip(P, [[(y, z, o) for y in ys] for z, o in RUB], "TrimGrey", sx)
    for y, d in ((y0, -1), (y1, 1)):
        g = Geo()
        ps = []
        for z, o in RUB:
            p, nn = on_side(y, z)
            p = p + nn * o
            ps.append((sx * p.x, p.y, p.z))
        g.poly(ps, "TrimGrey", (0, d, 0))
        P.geo(g)


for sx in (1, -1):
    arch_band(B, AXF, .5270, -1, sx)
    arch_band(B, AXR, .5860, 1, sx)
    rub_strip(B, -.842, -.745, sx, 3)
    rub_strip(B, .461, .948, sx, 4)

# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ---------------------------------------
_nose, _tail = S.across("bi"), S.across("bi", False)
nose = lambda x: _nose(abs(x))
tail = lambda x: _tail(abs(x))

Z_BAY, X_BAY, Y_RAD, Y_FW = .270, .490, -1.745, -.935
g = Geo()
for sx in (1, -1):                                               # the bay's sides, strut towers
    rows = []
    for c in thin(range(NX, CI["HR"] + 1), 8):
        e = G[LAST][c]
        y = max(e.y, Y_RAD)
        xb = min(X_BAY, e.x - .020)
        rows.append([Vector((sx * x, y_, z)) for x, y_, z in ((e.x + .012, e.y, e.z - .016), (e.x - .016, max(e.y, -1.73), e.z - .026), (xb, y, min(.70, e.z - .07)), (xb, y, Z_BAY))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
    zs = .800
    g.cyl((sx * .435, AXF, .60), (sx * .435, AXF, zs), .090, "CarPaint", 10, r1=.080, caps=False)
    g.cyl((sx * .435, AXF, zs - .004), (sx * .435, AXF, zs + .004), .076, "BeamSteel", 10)
g.bar((-.435, AXF, .812), (.435, AXF, .812), .030, .022, "BeamSteel")
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-w, -w / 2, 0, w / 2, w)] for w, y, z in ((.60, .02, .880), (.512, 0, .74), (.512, 0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 2, 4, 6, 8)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, max(p.y + .012, Y_FW - .02), .880)) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam0 = thin(both_row(lambda c, s: Vector((s * G[LAST][c].x, G[LAST][c].y + .024, G[LAST][c].z - .018)), 0, NX), 9)
slam1 = [Vector((p.x, Y_RAD, .632)) for p in slam0]
sheet(g, [slam0, [Vector((p.x, Y_RAD - .012, .738)) for p in slam0], slam1, [Vector((p.x, p.y, .580)) for p in slam1]], "CarPaint", (0, .5, 1))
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
g.box((-.240, -1.400, ze - .110), (.240, -1.170, ze - .004), "EngineMetal")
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
    rim_ = [T[j][NX] for j in range(C_BT - NX, CI["FB"] - NX + 1)] + [G[r][CI["LI"]] + Vector((-.012, -.030, 0)) for r in (R_HH, R_GT)] + [G[R_BI][CI["CS"]] + Vector((-.012, -.030, 0))]
    rows = []
    for p in rim_:
        rows.append([Vector((sx * (p.x + .006), p.y - .014, p.z - .008)), Vector((sx * (p.x - .030), p.y - .032, p.z - .016)), Vector((sx * min(p.x - .040, .53), min(p.y - .080, Y_B1 - .01), p.z - .022))])
    sheet(bg, rows, "CarPaint", lambda c, sx=sx: Vector((-sx * .5, 1, .1)), other="BootLiner")
    sheet(bg, [[Vector((sx * x, y, z)) for y in (Y_B0, 1.50, Y_B1)] for x, z in ((.530, .930), (XB, .74), (XB, Z_BOOT))], "BootLiner", (-sx, 0, .3), other="CarPaint")
sill = [G[R_BI][c] for c in (CI["CS"], CI["LI"], CI["RC"], CI["R1"], CI["R0"])]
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

dark_edges(B)
body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, m_ in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m_(PANE).build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels ---------------------------------------------------------------------------------------------------------------
P = skin.panel(ZONES["bonnet"], paint, wall_mat="LampDark")
for s in (1, -1):                                                # the air slots before the windscreen, two rows a side
    for i in range(9):
        x0 = .070 + .040 * i
        for y in (-.985, -.962):
            y = y + .080 * (x0 / .72) ** 2.4
            q = [on_hood(s * x, yy) for x, yy in ((x0, y), (x0 + .032, y + .003), (x0 + .032, y + .017), (x0, y + .014))]
            look_face(P, [p + n * .0012 for p, n in q], "LampDark", Vector((0, 0, 1)))
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

AHEAD = Vector((0, -1, 0))
LAMPS = [(.5480, .6475, .0815), (.3440, .6475, .0620)]           # a side's two round lamps: x, z, radius


def sealed_beam(H, L_, LX, LZ, LR):
    """A round lamp that looks straight ahead: a black can with a black ring, the bright bowl, the crowned lens."""
    front = min(hit((LX + LR * a, -4, LZ + LR * b), (0, 1, 0))[0].y for a, b in ((0, -1), (-.7, -.7), (-1, 0), (0, 0), (.7, -.7))) + .010
    N_ = 28 if LR > .07 else 24

    def hoop(r, y):
        return [Vector((LX + r * math.cos(2 * math.pi * i / N_), y, LZ + r * math.sin(2 * math.pi * i / N_))) for i in range(N_)]
    g, g2, g3 = Geo(), Geo(), Geo()
    in_ = lambda c: Vector((LX - c.x, -.02, LZ - c.z))
    g.grid([hoop(LR, front + .064), hoop(LR, front + .003)], "Trim", lambda c: -in_(c), closed=True)
    g.grid([hoop(LR, front + .003), hoop(LR - .003, front - .002), hoop(LR - .0085, front - .001), hoop(LR - .0105, front + .010)], "Trim", lambda c: AHEAD, closed=True)
    RB = LR - .0100
    rs = [hoop(RB * k, front + d) for k, d in ((1, .006), (.82, .014), (.52, .020), (.02, .023))]
    for a, b in zip(rs, rs[1:]):                                  # the ribbed glass and the bowl behind it, drawn in the atlas
        for i in range(N_):
            j = (i + 1) % N_
            q = [a[i], a[j], b[j], b[i]]
            uv = [ATLAS.uv("lamp", .5 + (p.x - LX) / (2.04 * RB), .5 + (p.z - LZ) / (2.04 * RB)) for p in q]
            if (q[1] - q[0]).cross(q[2] - q[0]).y > 0:
                q, uv = q[::-1], uv[::-1]
            H.face([H.vert(p) for p in q], "lamp", None, True, uv)
    g.poly(hoop(LR, front + .064), "PanelCavity", (0, 1, 0))
    g.shade(40)
    H.geo(g)
    for d, mat, up, k0 in ((g2, "GlassLamp", 0.0, 1.0), (g3, "LampShell", .0040, .985)):
        rs = [hoop(RB * k * k0, front + .006 - .012 * (1 - k * k) - up) for k in (1, .8, .5, .2)]
        d.grid(rs, mat, AHEAD, closed=True)
        d.poly(rs[-1], mat, AHEAD)
    g2.shade(60)
    L_.geo(g2)
    RIGP["Headlight"].geo(g3)


def grille(lamps=LAMPS, bars=7, red="RedLine"):
    """The grille: a black frame with the red line on it, level blades that stop at the lamps, the dark behind them."""
    GR = Part()
    I = lambda d: st_m.inset(LG, d)
    st_m.ring(GR, [(I(.0012), -.0100), (I(.0014), .0010), (I(.0030), .0026), (I(.0125), .0022), (I(.0140), -.0040)], "Trim")
    if red:
        st_m.ring(GR, [(I(.0052), .0022), (I(.0058), .0038), (I(.0092), .0038), (I(.0098), .0020)], red, smooth=False)
    st_m.ring(GR, [(I(.0135), -.0030), (I(.0140), -.0480)], "LampDark", smooth=False)
    st_m.ladder(GR, I(.0130), 10, 2, "LampDark", lambda q, e, x, f: -.0480, close=False, exact=True)
    k = len(GR.f)
    st_m.ladder(GR, I(.0020), 10, 2, "PanelCavity", lambda q, e, x, f: -.0520, close=False, exact=True)
    for i in range(k, len(GR.f)):
        GR.f[i].reverse()
    g = Geo()
    z0, z1, half = MZ0 + .0150, MZ1 - .0150, MX - .0170
    for i in range(bars):
        z = lerp(z0, z1, (i + .5) / bars)
        th = (z1 - z0) / bars * .36
        free = [(-half, half)]
        for lx, lz, lr in lamps:
            if abs(z - lz) < lr - .002:
                w = math.sqrt((lr - .002) ** 2 - (z - lz) ** 2)
                for c in (lx, -lx):
                    free = [q for a, b in free for q in ((a, min(b, c - w)), (max(a, c + w), b)) if q[1] - q[0] > .006]
        for a, b in free:
            xs = np.linspace(a, b, max(2, int((b - a) / .11) + 1))
            y = {x: hit((x, -4, z), (0, 1, 0))[0].y for x in xs}
            prof = [(.040, th * .9), (.0075, th), (.0060, th * .5), (.0110, -th), (.040, -th * 1.2)]
            g.grid([[Vector((x, y[x] + d, z + dz)) for x in xs] for d, dz in prof], "Trim", lambda c, z=z: Vector((0, -.35, (c.z - z) * 90)), smooth=False)
    GR.geo(g)
    return GR


grille().build("body_panel_grille", body)
H, L_ = Part(), Part()
for l_ in LAMPS:
    sealed_beam(H, L_, *l_)

# front bumper: the black band with the amber lamps in it, the painted valance with its slot, the black lip
ZF = ZONES["bumper_front"]
turns = [fi for fi in ZF if CI["F2"] <= cell(fi)[1] < NX and R_B1 <= cell(fi)[0] < R_B2]
slot = [fi for fi in ZF if cell(fi)[1] < CI["F2"] and R_LI <= cell(fi)[0] < R_B0]
ducts = [fi for fi in ZF if CI["F2"] <= cell(fi)[1] < NX and R_LI <= cell(fi)[0] < R_B0]
gone = set(turns) | set(slot) | set(ducts)


def dark_mouth(Q, st, L, blades, depth=.050):
    """An opening in the valance: painted edge, dark walls, blades across it."""
    drawn(st, Q, L, "CarPaint", .012)
    st.ring(Q, [(st.inset(L, .0008), -.0080), (st.inset(L, .0020), -depth)], "LampDark", smooth=False)
    st.ladder(Q, st.inset(L, .0010), 8, 2, "LampDark", lambda q, e, x, f: -depth, close=False, exact=True)
    for f0, f1 in blades:
        st.ladder(Q, st.inset(L, .0015), 8, [f0, f0 + .02, f1 - .02, f1], "Trim", lambda q, e, x, f, f0=f0, f1=f1: -.012 if f0 + .01 < f < f1 - .01 else -.030, close=False, exact=True, smooth=False)


def turn_lamp(Q, band="TrimGrey"):
    """The amber lamp let into the bumper's band."""
    st = seat(left(turns), whole)
    L = clamp(st, soft([(.5480, .4320), (.6500, .4320), (.6500, .4860), (.5480, .4860)], .006, .03), .003)
    drawn(st, Q, L, band, .010)
    st.bead(Q, L, .0040, .0012, "Trim", sink=.006)
    N = st.inset(L, .0030)
    lev = lambda q, e, x, f, up=0.0: -.0030 + .0030 * sm(e / .010) + up
    st.ladder(Q, N, 6, [0, .14, .5, .86, 1], "amber", lev, uv=lambda a, f: ATLAS.uv("amber", a, f), exact=True)
    if not RIGP["TurnFront"].f:
        st.ladder(RIGP["TurnFront"], N, 6, [0, .14, .5, .86, 1], "LampShell", glow(lev), exact=True)


def front_bumper(band="TrimGrey", lip="Trim"):
    P = Part()
    tone = lambda fi: {"TrimGrey": band, "Trim": lip}.get(paint(fi), paint(fi))
    with skin.holes(gone):
        skin.skin_part(P, [fi for fi in ZF if fi not in gone], tone, back="PanelCavity", flange=.010, wall_mat="LampDark")
    st = seat(slot, whole)
    dark_mouth(P, st, clamp(st, soft([(-.440, .2820), (.440, .2820), (.440, .3480), (-.440, .3480)], .014, .06), .003), [(.30, .44), (.64, .78)])
    Q = Part()
    turn_lamp(Q, band)
    st = seat(left(ducts), whole)
    dark_mouth(Q, st, clamp(st, soft([(.505, .2860), (.612, .2860), (.618, .3440), (.505, .3440)], .010, .04), .003), [(.38, .62)])
    fit.absorb(P, Q)
    fit.absorb(P, fit.mirror(Part, Q))
    k = Part()                                                   # the backs of the openings
    for fi in gone:
        k.face([k.vert(V[v] - skin.CN[(fi, v)] * .056) for v in reversed(F[fi][0])], "PanelCavity")
    fit.absorb(P, k.coarse(.2))
    fit.absorb(P, LIP_F)
    dark_edges(P)
    g = Geo()                                                    # the underside goes with it
    tray(g, G[0], -2.00, AXF - RA)
    P.geo(g)
    return P


front_bumper().build("body_panel_bumper_front", body)


def rear_bumper(band="TrimGrey"):
    P = Part()
    skin.skin_part(P, ZONES["bumper_rear"], lambda fi: band if paint(fi) == "TrimGrey" else paint(fi), back="PanelCavity", wall_mat="LampDark", flange=.010)
    fit.absorb(P, LIP_R)
    dark_edges(P)
    return P


rear_bumper().build("body_panel_bumper_rear", body)

# ---- the hatch: its window, the plate's hollow, the wiper; the black lip over the window is a piece of its own ------------------------
P, RG = Part(), Part()
plate = [fi for fi in ZONES["boot"] if F[fi][1] == "ring" and cell(fi)[1] >= CI["R1"] and R_GT <= cell(fi)[0] < R_HH]
with skin.holes(ZONES["glass_rear"] + plate + ZONES["taillamp_L"] + ZONES["taillamp_R"]):
    skin.skin_part(P, [fi for fi in ZONES["boot"] if fi not in set(plate)], paint, back="PanelCavity", wall_mat="LampDark")
st = seat(plate, whole)
L = clamp(st, soft([(-.290, .7890), (.290, .7890), (.290, .9300), (-.290, .9300)], .020, .06), .003)
drawn(st, P, L, "CarPaint", .002)
st.ring(P, [(L, 0), (st.inset(L, .0030), -.0030), (st.inset(L, .0100), -.0260), (st.inset(L, .0150), -.0290)], "CarPaint")
st.ladder(P, st.inset(L, .0150), 8, 2, "CarPaint", lambda q, e, x, f: -.0290, close=False, exact=True)
foot, head = T[CI["RC"] - NX][0], T[C_GL - NX][0]
skin.window(ZONES["glass_rear"], P, RG, skin.on_plane((1, 0, 0), head - foot), .0045, .050, "CarPaint", .0260, .0050, band=.016, n=10, rows=5)
g = Geo()                                                        # the wiper: a boss at the window's foot, the arm lying along it
pw, nw = hit((0, 4, 1.012), (0, -1, 0))
g.cyl(pw - nw * .006, pw + nw * .022, .016, "Trim", 10)
pts = []
for x, z in ((0, 1.012), (-.12, 1.036), (-.25, 1.050), (-.38, 1.058)):
    q, n = hit((x, 4, z), (0, -1, 0))
    pts.append(q + n * .017)
for a, b in zip(pts, pts[1:]):
    g.bar(a, b, .014, .008, "Trim", nw)
P.geo(g)
P.build("body_panel_boot", body)
RG.build("body_panel_boot_glass", body, lambda p: (p.x, p.z * 1.4))


def lip(reach=.118, drop=.20, mat="TrimGrey", up=.0015):
    """The lip that carries the roof on over the window."""
    g = Geo()
    secs = []
    for i in range(NX + 1):
        k = i / NX
        a = T[CI["B1"] - NX][i]
        b = (T[C_GL - NX][i] if i < NX - 1 else T[C_GL - NX][i]).copy()
        ye = a.y + reach - .022 * k ** 4
        z = lambda y: a.z + up - (y - a.y) * drop
        top_ = [Vector((a.x * (1 - .012 * f), lerp(a.y - .004, ye, f), z(lerp(a.y - .004, ye, f)))) for f in (0, .35, .70, .97, 1)]
        top_[-1].z -= .006
        end = top_[-1]
        secs.append((top_, [end + Vector((0, .003, -.006)), end.lerp(b, .60) + Vector((0, .006, 0)), b + Vector((0, .002, .004))]))
    for s in (1, -1):
        m_ = lambda p: Vector((s * p.x, p.y, p.z))
        g.grid([[m_(p) for p in t] for t, _l in secs], mat, (0, .2, 1))
        g.grid([[m_(p) for p in [t[-1]] + l] for t, l in secs], mat, (0, 1, -.1))
        t, l = secs[-1]
        g.poly([m_(p) for p in t + l], mat, (s, 0, 0))
    g.shade(35)
    return g


Part().geo(lip()).build("body_panel_boot_spoiler", body)

# ---- doors with their glass -----------------------------------------------------------------------------------------------
for s, sx in (("L", 1), ("R", -1)):
    P = Part()
    with skin.holes(ZONES["doorglass_" + s]):
        skin.skin_part(P, ZONES["door_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
    if s == "L":
        DQ, DG = Part(), Part()
        skin.window(ZONES["doorglass_L"], DQ, DG, skin.on_plane((0, 1, 0), LEAN), .004, .014, lambda q: "Trim", .015, .0040, turn=16.0, n=9, rows=3)
    fit.absorb(P, DQ if s == "L" else fit.mirror(Part, DQ))
    gl = DG if s == "L" else fit.mirror(Part, DG)
    y0, z0 = .300, .848                                          # the handle: a dark hollow, the black pull across it
    side_strip(P, [[(y0 + dy, z0 + dz, .0014) for dy in (-.072, 0, .072)] for dz in (-.022, .020)], "LampDark", sx, False)
    g = Geo()
    q, n = on_side(y0, z0)
    lo, hi = sorted((sx * (q.x + .003), sx * (q.x + .021)))
    g.rbox((lo, y0 - .086, z0 + .000), (hi, y0 + .086, z0 + .020), "Trim", .005, 1)
    for dy in (-.078, .078):
        lo, hi = sorted((sx * (q.x - .006), sx * (q.x + .012)))
        g.box((lo, y0 + dy - .008, z0 + .002), (hi, y0 + dy + .008, z0 + .018), "Trim")
    lo, hi = sorted((sx * .760, sx * .725))
    g.box((lo, -.60, .420), (hi, .38, .480), "Dash")             # the door's card inside
    P.geo(g)
    rub_strip(P, -.724, .441, sx, 7)
    P.build("body_panel_door_" + s, body)
    gl.build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))

# mirrors: square black shells on the door's corner
g = Geo()
x0, x1, y0, y1, z0, z1 = .795, .950, -.625, -.535, .945, 1.055
m_ = Geo()
m_.rbox((x0, y0, z0), (x1, y1, z1), "Trim", .022, 2)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in m_.bm.verts:
    t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
    k = lerp(.80, 1.0, t ** .5)
    v.co.x, v.co.z = cx + (v.co.x - cx) * k, cz + (v.co.z - cz) * k
    v.co.y += .12 * (v.co.x - x0)
m_.shade(50)
g.stamp(m_)
m_.bm.free()
out = [(p.x, p.y) for p in sk.round_poly([(x0 + .010, z0 + .010), (x1 - .010, z0 + .010), (x1 - .010, z1 - .010), (x0 + .010, z1 - .010)], [.014] * 4, 3)]
g.poly([(a, y1 + .0015 + .12 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
g.bar((.745, -.580, .975), (x0 + .030, -.580, .985), .075, .050, "Trim", (0, 0, 1), .012)
cp.side_pair(g, "body_panel_mirror", body)

# the wings' small amber lamps
D = Part()
for sx in (1, -1):
    side_strip(D, [[(y, z, o) for y in (-.826, -.8235, -.7765, -.774)] for z, o in ((.6610, -.001), (.6630, .0060), (.6990, .0060), (.7010, -.001))], "LensAmber", sx, False)
g = Geo()
g.grid([[on_side(y, z)[0] + Vector((.0095, 0, 0)) for y in (-.822, -.778)] for z in (.6645, .6975)], "LampShell", (1, 0, 0))
RIGP["TurnSide"].geo(g)

rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# ---- small parts on the body: wipers, the gutters, the fuel flap's seam, the aerial ------------------------------------------------
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.50, -.800), (.02, -.800), blade=.50)
cp.wiper(d, SG, (-.10, -.835), (-.52, -.760), blade=.46)
for s in (1, -1):                                                # the black gutter from the screen's foot along the roof to the hatch
    ps = [T[c - NX][NX] for c in thin(range(CI["WB"], CI["B1"] + 1), 15)]
    ps = [Vector((s * (p.x + .0015), p.y, p.z + .0010)) for p in ps]
    d.shade(40, d.sweep(ps, [(.0065, .0055), (.0065, -.0055), (-.0065, -.0055), (-.0065, .0055)], "Trim", up=(0, 0, 1)))
D.geo(d)
an = []
for k in (.058, .064):                                           # a rounded square
    row = []
    for i in range(32):
        a = 2 * math.pi * i / 32
        c_, s_ = math.cos(a), math.sin(a)
        r = k / (abs(c_) ** 6 + abs(s_) ** 6) ** (1 / 6)
        p, n = hit((-3, 1.530 + r * c_, .868 + r * s_), (1, 0, 0))
        row.append(p + n * .0014)
    an.append(row + [row[0]])
d = Geo()
d.grid(an, "LampDark", (-1, 0, 0))
zr = on_hood(0, 1.270)[0].z
d.lathe([(0, .013), (.010, .011), (.018, .006), (.018, 0)], "Trim", (0, 1.270, zr - .002), (0, .2, 1), 10)
d.cyl((0, 1.272, zr + .012), (0, 1.400, zr + .290), .0026, "Trim", 5)
D.geo(d)
D.build("body_details", body)
PIPES = [(.395, .2600), (.468, .2600)]                           # two round tips side by side on the left, by themselves: the garage changes them
d = Geo()
PY = tail(.43) + .018
for x, z in PIPES:
    cp.exhaust_tip(d, (x, PY, z), r=.0290, length=.17, N=14)
Part().geo(d).build("body_exhaust", body)
for i_, (x, z) in enumerate(PIPES):
    cp.exhaust_mouth(i_ + 1, (x, PY, z), .0290, body)

# ---- cabin: two seats, a bench behind them, the shelf under the hatch ----------------------------------------------------------------
it = Geo()
ZFL, YF, YB, ZS, X0, X1 = .255, -.915, 1.215, .915, .700, .750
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
    it.grid([[(s * .728, y, .720) for y in (.60, Y_A, YB)] + [(s * .690, 1.62, .720)], [(s * .738, y, .948) for y in (.60, Y_A)] + [(s * .735, YB, .955), (s * .690, 1.62, .965)]], "Interior", (-s, 0, 0))
it.poly([(-X1, YB, ZFL + .10), (X1, YB, ZFL + .10), (X1, YB, ZS), (-X1, YB, ZS)], "Interior", (0, -1, 0))
it.poly([(-.506, YB, ZFL), (.506, YB, ZFL), (.506, YB, ZFL + .10), (-.506, YB, ZFL + .10)], "Interior", (0, -1, 0))
it.poly([(-.728, YB, ZS), (.728, YB, ZS), (.690, 1.62, ZS), (.560, 1.815, ZS), (-.560, 1.815, ZS), (-.690, 1.62, ZS)], "Interior", (0, 0, 1))
Z_D = .900
cp.dashboard(it, Y_F1, -.470, Z_D, .67, .50, cluster_x=.36)
cp.steering_wheel(it, (.36, -.345, .825), tilt=22.0, r=.178, spokes=3, column=.18)
for s in (1, -1):
    cp.seat(it, s * .36, -.140, .455, w=.49, cushion=.47, back_h=.58, recline=18.0, bolster=.055)
    for dx in (-.085, 0, .085):                                   # red piping down the cloth
        it.bar((s * .36 + dx, .305, .560), (s * .36 + dx, .444, .960), .010, .012, "SeatRed", (0, -1, .3))
cp.seat(it, 0.0, .600, .480, w=.98, cushion=.44, back_h=.50, recline=18.0, bench=True)
it.rbox((-.075, -.46, ZFL), (.075, .42, .400), "Dash", .03)
cp.gear_lever(it, 0.0, -.14, .400, h=.22)
it.bar((.0, .06, .425), (.0, .24, .470), .026, .022, "Dash", (0, 0, 1))                                                    # the handbrake
cp.rearview_mirror(it, (0.0, -.265, 1.265))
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
u_.cyl((-.62, AXR + .03, .235), (.62, AXR + .03, .235), .026, "Chassis", 8)      # the rear axle's beam
for s in (1, -1):
    u_.cyl((s * .08, AXF, .220), (s * .66, AXF, WR), .020, "Chassis", 8)
    for ax, d_ in ((AXF, .16), (AXR, -.20)):
        u_.cyl((s * .42, ax + d_, .195), (s * .64, ax, WR - .10), .022, "Chassis", 8)
u_.tube([(.16, -1.05, .155), (.18, -.55, .150), (.10, .10, .155), (.10, .90, .160), (.34, 1.30, .215), (.43, 1.62, .245), (.43, 1.74, .255)], .028, "Exhaust", 6)
for x, z in PIPES:
    u_.tube([(.43, 1.70, .252), (x, PY - .15, z)], .022, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: a flat face with nine openings round its edge ---------------------------------------------------------------------
WW, RIM = .205, .1905
af = cw.flange_a(WW)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="TrimGrey", tyre=dict(grooves=0, bulge=.007), valve=False,
             disc=dict(r=.128, a=af - .080, th=.020), caliper=dict(mat="Caliper"),
             face=[dict(kind="disc", prof=[(af - .024, 0.0), (af - .024, .060), (af - .020, .095), (af - .014, .150), (af - .010, RIM - .008)], th=.014, mat="Rim", wall="TrimGrey", back_mat="TrimGrey", N=36, angle=34,
                        holes=dict(shape="trap", n=9, r0=.098, r1=.163, w0=.024, w1=.040, fillet=.012, phase=90.0)),
                   dict(kind="cap", r=.034, a=af - .024, h=.009, mat="TrimGrey", shape="flat"),
                   dict(kind="lugs", n=4, r=.052, a=af - .024, mat="BeamSteel", size=.008, h=.009, phase=45.0)])
cw.add_wheels(root, wheel, wheel, .7180, .7140, AXF, AXR)
for o in root.children_recursive:                                 # the hat and the caliper's bolts to the atlas: one material less
    if o.type == 'MESH':
        for i, m in enumerate(o.data.materials):
            if m.name in ("RimShade", "RimDark"):
                o.data.materials[i] = cp.M["TrimGrey"]

DIAL = (.36, Z_D + .022)                                         # between the dials, and their height (cp.dashboard)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.50)
cg.save(OUT)
