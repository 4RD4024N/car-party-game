"""
The wide-track off-road pickup (pickup-p703): four doors and an open bed. Built from nothing:

  blender -b --python gen_pickup_p703.py -- <out .blend>

pickup_p703_shell.py holds the outer skin: one grid of quads whose lines are the truck's own part lines. Here the grid is divided into parts
along those lines (cargrid.py). What is this truck's own: black flares set on the arches, a black grille of long hexagons with a heavy blank
bar across it that reaches into the lamps, a C of light round each lamp, a silver bar and skid plate under a high black bumper, tail lamps
with a red bracket, a stepped rear bumper with a pipe under each end, and a bed with real depth. No badges, no lettering.
Game-ready: one texture (caratlas.py, pickup-p703.png beside the .blend) and ten materials.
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
import pickup_p703_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, lerp, sm
from pickup_p703_shell import CI, RI, RC, NX, NR, NC, NRC, JS, AXF, AXR, WR, ZC, AW

Geo = cp.Geo
NAME = "pickup-p703"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

# ---- the tail lamp's picture: places (a, f), a 0 at its front end .. 1 at the tailgate, f 0 its foot .. 1 its top; metres LW x LH ----------------
LW, LH = .300, .375
C_UP = [(1.0, .895), (.555, .895), (.555, .70), (.77, .595), (.77, .535)]      # the bracket's two halves, a line of width C_W
C_LOW = [(.77, .455), (.77, .405), (.47, .270), (.47, .092), (1.0, .092)]
C_W = .032
WIN_T = [(.665, .845), (1.0, .845), (1.0, .660), (.83, .660), (.665, .735)]      # indicator over reversing lights
WIN_M = [(.875, .59), (.975, .59), (.975, .40), (.855, .40)]
WIN_L = [(.565, .205), (1.0, .205), (1.0, .130), (.565, .130)]


class Mine(Atlas):
    def _tail(self, s, t):
        """s the lamp's height, t from its front end to the tailgate."""
        x, y = t * LW, s * LH

        def line(pts):
            d = np.full(s.shape, 9.0)
            for (a0, f0), (a1, f1) in zip(pts, pts[1:]):
                p, q = np.array((a0 * LW, f0 * LH)), np.array((a1 * LW, f1 * LH))
                v = q - p
                k = np.clip(((x - p[0]) * v[0] + (y - p[1]) * v[1]) / (v @ v), 0, 1)
                d = np.minimum(d, np.hypot(x - p[0] - k * v[0], y - p[1] - k * v[1]))
            return d

        def inside(pts):
            pts = [(a * LW, f * LH) for a, f in pts]
            d = np.full(s.shape, 9.0)
            area = sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(pts, pts[1:] + pts[:1]))
            for p, q in zip(pts, pts[1:] + pts[:1]):
                ln = math.dist(p, q)
                d = np.minimum(d, ((q[0] - p[0]) * (y - p[1]) - (q[1] - p[1]) * (x - p[0])) / ln * (1 if area > 0 else -1))
            return d
        w = .0014
        c = np.zeros(s.shape + (3,)) + np.array((.014, .008, .009))
        c = self._mix(c, (.030, .010, .011), self._step(inside([(.03, .72), (.47, .72), (.70, .59), (.70, .42), (.42, .29), (.05, .30)]), 0, w))      # the dark well on the flank
        for q in ([(.12, .90), (.42, .90), (.42, .755), (.15, .755)], [(.13, .275), (.38, .245), (.38, .10), (.22, .10)]):      # two small red frames on the flank
            d = inside(q)
            c = self._mix(c, (.42, .012, .012), self._step(d, 0, w))
            c = self._mix(c, (.075, .014, .014), self._step(d, .016, w))
        rib = .88 + .22 * (np.sin(s * np.pi * 2 * 44) > 0)
        c = self._mix(c, (.20, .008, .009), self._step(inside([(.60, .385), (1.0, .385), (1.0, .235), (.58, .235)]), 0, w))
        for q in (WIN_T, WIN_M, WIN_L):
            d = inside(q)
            c = self._mix(c, np.array((.46, .46, .48)) * rib[..., None], self._step(d, 0, w))
            c = self._mix(c, np.array((.66, .66, .68)) * rib[..., None], self._step(d, .010, .004))
        for q in (C_UP, C_LOW):
            d = line(q)
            c = self._mix(c, np.array((.56, .014, .014)) * rib[..., None], 1 - self._step(d, C_W / 2, w))
            c = self._mix(c, np.array((.72, .040, .034)) * rib[..., None], 1 - self._step(d, C_W / 5, .004))
        return c

    def _cover(self, s, t):
        """The engine's black cover from above: raised ribs either way of a long middle panel, the filler cap."""
        c = np.zeros(s.shape + (3,)) + .030
        c = self._mix(c, (.060, .061, .064), self._band(s, .06, .94, .02) * self._band(t, .04, .96, .015))
        c = self._mix(c, (.022, .022, .024), self._band((t * 9) % 1, .1, .35, .08) * self._band(s, .10, .30, .02))
        c = self._mix(c, (.022, .022, .024), self._band((t * 9) % 1, .1, .35, .08) * self._band(s, .70, .90, .02))
        c = self._mix(c, (.10, .101, .106), self._band(s, .37, .63, .015) * self._band(t, .10, .90, .01))
        d = np.hypot(s - .20, (t - .90) * 2)
        return self._mix(c, (.55, .36, .03), 1 - self._step(d, .09, .02))


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.030, 0.031, 0.034), 0.0, 0.70), Gloss=((0.0065, 0.0065, 0.0075), 0.0, 0.2), Skid=((.40, .41, .42), 0.0, .45),
             BeamSteel=((0.42, 0.43, 0.45), 0.0, 0.50), Seat=((0.040, 0.040, 0.043), 0.0, 0.80), RedLens=((.42, .010, .010), 0.0, .3),
             Rim=((.075, .077, .082), .4, .4), RimShade=((.030, .031, .033), .2, .5), Pipe=((.33, .29, .23), .6, .4), BedMat=((.024, .024, .026), 0.0, .9),
             Tread=((.115, .117, .12), 0.0, .7), Orange=((.55, .11, .015), 0.0, .7))
hl.materials()
cp.mat("GlassTail", (.80, .78, .76), 0.0, .05, .16)                 # the tail lamps' clear pane over the coloured fields; it cracks by itself
root = cp.empty(NAME)
LAST = NR - 1
R_LI, R_1, R_2, R_3, R_LB, R_LT = (RI[k] for k in ("li", "r1", "r2", "r3", "lb", "lt"))
C_B1, C_WT, C_DT = RC["be1"], RC["wt"], RC["dt"]
BACK = Vector((0, 1, 0))

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------
G = S.ring()
C = S.cab(G)
HD = S.hood(G, C)
T = S.roof(C)
NF = len(JS)
CW = NX + NF                                                     # the cab's column where the back wall's window side begins
skin = cg.Skin(S)
skin.add(G, "ring")
skin.add(HD, "hood")
skin.add(C, "cab")
skin.add(T, "roof")
skin.sharpen([G[R_LI][c] for c in range(NC)])
skin.sharpen([G[R_3][c] for c in range(0, CI["A0"] + 1)])
skin.sharpen([G[R_3][c] for c in range(CI["B1"], NC)])
skin.sharpen([G[R_LB][c] for c in range(0, CI["HO"] + 1)])
skin.sharpen(G[LAST][CI["CB"]:])
skin.sharpen(C[0][NX:])
skin.sharpen(C[0][:NX + 1])
for j_ in (4, 5):
    skin.sharpen([HD[i][j_] for i in range(3, len(HD))])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "roof":
        return "body"
    if tag == "hood":
        return "bonnet" if c < CI["HS"] and r < len(HD) - 2 else "body"
    if tag == "cab":
        if c < 9:
            return "glass_front" if C_B1 <= r < C_WT else "body"
        if c >= CW + 1:
            return "glass_rear" if C_B1 <= r < C_WT else "body"
        k = c - NX + JS[0]
        if C_B1 <= r < C_WT:
            for a, b, n in (("GA", "GB", "doorglass"), ("GC", "GD", "rdoorglass")):
                if CI[a] <= k < CI[b]:
                    return n + s
        if r < C_DT:
            if CI["DF"] <= k < CI["DB"]:
                return "door" + s
            if CI["DB"] <= k < CI["DR"]:
                return "rdoor" + s
        return "body"
    if c < CI["A0"]:
        if r < R_LB:
            return "bumper_front"
        if r < R_LT:
            return "grille" if c < CI["GL"] else "headlamp" + s if c < CI["HO"] else "body"
        return "bonnet" if c < CI["HS"] else "body"
    if r >= R_LI:
        if CI["DF"] <= c < CI["DB"]:
            return "door" + s
        if CI["DB"] <= c < CI["DR"]:
            return "rdoor" + s
    if c >= CI["CB"]:
        if CI["TC"] <= c < CI["TG"] and R_LB <= r < R_LT:
            return "taillamp" + s
        if c >= CI["TG"] and r >= R_3:
            return "boot"
        return "bed"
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


def whole(v, fi):
    """A ring point laid flat, both sides of the car at once: length round the car from its own end (right side negative), height."""
    r, c, sx = AT[v]
    k = 0 if c < NC / 2 else NC - 1
    a = sum((Vector((G[r][i + 1].x - G[r][i].x, G[r][i + 1].y - G[r][i].y)).length for i in range(min(c, k), max(c, k))), 0.0)
    return sx * a, V[v].z


def hit(at, way):
    p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 9.0)
    assert p is not None, ("no skin", at, way)
    return p, (n if n.dot(Vector(way)) < 0 else -n)


def side_x(y, z):
    return hit((3, y, z), (-1, 0, 0))[0].x


def paint(fi):
    _v, t, r, c, _s = F[fi]
    if t == "hood" and r >= len(HD) - 2 and c < CI["HS"]:
        return "Trim"
    if t == "ring" and r < R_3 and (c < CI["A0"] or c >= CI["B1"]):
        return "TrimGrey" if c < CI["TG"] else "LampDark"
    return "CarPaint"


def twice(dst, fn):
    """Builds fn(part) on the left into dst, and its mirror image."""
    Q = Part()
    fn(Q)
    fit.absorb(dst, Q)
    fit.absorb(dst, fit.mirror(Part, Q))


def rect(s0, s1, z0, z1, r):
    q = sk.round_poly([(s0, z0), (s1, z0), (s1, z1), (s0, z1)], [r] * 4, 3)
    return np.array([(p.x, p.y) for p in q])


def pad(g, pts, way, up, mat, side=None, sink=.004):
    """A low block standing on the skin over the outline pts (seen along 'way'), 'up' high."""
    way = Vector(way)
    lo, hi_ = [], []
    for p in pts:
        q, n = hit(Vector(p) - way * 3, way)
        lo.append(q - n * sink)
        hi_.append(q + n * up)
    c = sum(hi_, Vector()) / len(hi_)
    top = g.poly(hi_, mat, -way)
    g.grid([lo + lo[:1], hi_ + hi_[:1]], side or mat, lambda m: m - c - way * (m - c).dot(way), smooth=False)
    return hi_


def follow(part, pos):
    """The openings' strips were built to the skin's own corners; where a panel's gap has drawn such a corner in, theirs follow."""
    key = lambda p: (round(p.x, 5), round(p.y, 5), round(p.z, 5))
    to = {key(V[v]): p for v, (p, _n, d) in pos.items() if d.length > 1e-9}
    for i, p in enumerate(part.v):
        if key(p) in to:
            part.v[i] = to[key(p)].copy()


# ---- body -----------------------------------------------------------------------------------------------------------------
B, _bc = Part(), Part()
OPEN = [fi for z in ["glass_front", "glass_rear", "taillamp_L", "taillamp_R"] for fi in ZONES[z]]
with skin.holes(OPEN):
    POS = skin.skin_part(B, ZONES["body"], paint, flange=.020, wall_mat="LampDark", back=lambda fi: "Interior" if F[fi][1] in ("cab", "roof") else "PanelCavity", back_to=lambda fi: _bc)
    POSB = skin.skin_part(B, ZONES["bed"], paint, gap=.0095, depth=.040, flange=.010, wall_mat="LampDark")
fit.absorb(B, _bc.coarse(.4))


def strip(run, half, deep, mat="LampDark"):
    """A dark band under a gap: run [(point, way across the gap)]."""
    for sx in (1, -1):
        rows_ = []
        for i, (p, way) in enumerate(run):
            a, b = run[max(0, i - 1)][0], run[min(len(run) - 1, i + 1)][0]
            way = way.normalized()
            n = way.cross(b - a).normalized()
            if n.dot(Vector((p.x, 0, 0)) if abs(p.y) < 2.4 else Vector((0, p.y, 0))) < 0:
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


def col_run(name):
    """A door seam from the sill to the roof: ring, then cab."""
    c, k = CI[name], CI[name] - JS[0] + NX
    out = [(G[r][c], G[r][c + 1] - G[r][c - 1]) for r in range(R_LI, NR)]
    return out + [(C[r][k], C[r][k + 1] - C[r][k - 1]) for r in range(1, C_DT + 1)]


for nm in ("DF", "DB", "DR"):
    strip(col_run(nm), .026, .024)
strip([(C[C_DT][c], C[C_DT + 1][c] - C[C_DT - 1][c]) for c in range(NX, NX + NF)], .016, .020)
strip([(G[r][CI["CB"]], G[r][CI["CB"] + 1] - G[r][CI["CB"] - 1]) for r in range(0, NR)], .034, .046)
strip([(G[r][CI["TG"]], G[r][CI["TG"] + 1] - G[r][CI["TG"] - 1]) for r in range(R_3, NR)], .016, .020)

# ---- screen and rear window -------------------------------------------------------------------------------------------------
glass = {}
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse")}
for key, k in (("glass_front", 0), ("glass_rear", len(C[0]) - 1)):
    foot, head = C[C_B1][k], C[C_WT][k]
    P = Part()
    skin.window(ZONES[key], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .050, "CarPaint", .017, .0040, band=.020, n=12, rows=5)
    glass["body_" + key] = (P, lambda p: (p.x, p.z * 1.3))

# ---- side windows -------------------------------------------------------------------------------------------------------------
kc = CI["DB"] - JS[0] + NX
LEAN = (C[C_WT][kc] - C[C_B1][kc]).normalized()


def side_window(key, rad):
    W, Pn = Part(), Part()
    skin.window(ZONES[key + "_L"], W, Pn, skin.on_plane((0, 1, 0), LEAN), .005, rad, "CarPaint", .020, .0040, turn=16.0, n=8, rows=5)
    return W, Pn


# ---- tail lamps ------------------------------------------------------------------------------------------------------------
def on_lamp(st, box, a, f, lev):
    x0, x1, z0, z1 = box
    return st.lift(np.array((x1 - a * (x1 - x0), z0 + f * (z1 - z0))), lev)[0]


def line_on(P, place, pts, w, scale, mat, look, step=.030):
    """A band of width w along the points (a, f) of a lamp: place(a, f) -> the point in space; mitred."""
    q = [np.array((a * scale[0], f * scale[1])) for a, f in pts]
    path = []
    for i, p in enumerate(q):
        d0 = (p - q[i - 1]) if i else (q[1] - p)
        d1 = (q[i + 1] - p) if i < len(q) - 1 else d0
        d0, d1 = d0 / np.linalg.norm(d0), d1 / np.linalg.norm(d1)
        n0, n1 = np.array((-d0[1], d0[0])), np.array((-d1[1], d1[0]))
        path.append((p, (n0 + n1) / max(1 + n0 @ n1, .4)))
    rows = []
    for (p, m), (p2, m2) in zip(path, path[1:]):
        k = max(1, int(math.ceil(np.linalg.norm(p2 - p) / step)))
        for i in range(k):
            t = i / k
            rows.append((p + (p2 - p) * t, m + (m2 - m) * t if i else m, i == 0))
    rows.append((path[-1][0], path[-1][1], True))
    # between the mitres the band's own normal
    for i, (p, m, corner) in enumerate(rows):
        if not corner:
            d = rows[i + 1][0] - rows[i - 1][0]
            d = d / np.linalg.norm(d)
            rows[i] = (p, np.array((-d[1], d[0])), False)
    pr = [[P.vert(place((p + m * w / 2 * s)[0] / scale[0], (p + m * w / 2 * s)[1] / scale[1])) for s in (-1, 1)] for p, m, _c in rows]
    for a, b in zip(pr, pr[1:]):
        vs = [a[0], b[0], b[1], a[1]]
        n = (P.v[vs[1]] - P.v[vs[0]]).cross(P.v[vs[2]] - P.v[vs[0]])
        if n.dot(Vector(look)) < 0:
            vs.reverse()
        P.face(vs, mat, None, False)


def field_on(P, place, pts, mat, look):
    ids = [P.vert(place(a, f)) for a, f in pts]
    n = (P.v[ids[1]] - P.v[ids[0]]).cross(P.v[ids[2]] - P.v[ids[0]])
    if n.dot(Vector(look)) < 0:
        ids.reverse()
    for i in range(1, len(ids) - 1):
        P.face([ids[0], ids[i], ids[i + 1]], mat, None, False)


def tail_lamp(Q):
    st = seat(left(ZONES["taillamp_L"]), whole)
    mid = float(np.mean(st.P[:, 0]))
    L, tags = st.rounded(.0045, lambda q: .040 if q[0] > mid else .008)
    st.opening(Q, L, tags, "CarPaint", depth=.012)
    st.bead(Q, L, .0050, .0010, "LampDark", sink=.006)
    N0, N1 = st.inset(L, .0040), st.inset(L, .0055)
    box = (N1[:, 0].min(), N1[:, 0].max(), N1[:, 1].min(), N1[:, 1].max())
    st.ring(Q, [(N0, -.0040), (N1, -.0190)], "Gloss", smooth=False)
    st.ladder(Q, N1, 9, 5, "Trim", lambda q, e, x, f: -.0180, close=False, exact=True,
              face_uv=lambda qs: [ATLAS.uv("tail", max(0, min(1, (q[1] - box[2]) / (box[3] - box[2]))), max(0, min(1, (box[1] - q[0]) / (box[1] - box[0])))) for q in qs])
    pane = Part()
    st.ladder(pane, N0, 7, 4, "GlassTail", lambda q, e, x, f: -.0010 + .0045 * sm(e / .014), exact=True)
    at = lambda a, f: on_lamp(st, box, a, f, -.0135)
    look, sc = (.5, 1, 0), (LW, LH)
    for q in (C_UP, C_LOW):
        line_on(RIGP["Brake"], at, [(min(a, .985), f) for a, f in q], C_W, sc, "LampShell", look)
    field_on(RIGP["TurnRear"], at, [(min(a, .985), f) for a, f in WIN_T], "LampShell", look)
    for q in (WIN_M, WIN_L):
        field_on(RIGP["Reverse"], at, [(min(a, .985), f) for a, f in q], "LampShell", look)
    k = [Q.vert(st.lift(q)[0] - st.lift(q)[1] * .030) for q in st.inset(L, -.003)]                  # dark behind it all
    for i in range(1, len(k) - 1):
        st.face(Q, [k[0], k[i], k[i + 1]], "LampDark", None, False)
    return pane


Q = Part()
PANE = tail_lamp(Q)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
follow(B, POS)
follow(B, POSB)

# ---- wheel arches: the skin's edge turned in, a liner, the inner wall; the black flares on them --------------------------------
XW = .600
for ax, c0, cm, c1, ah in S.ARCH:
    edge = [G[r][c0] for r in range(0, R_3 + 1)] + [G[R_3][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(R_3, -1, -1)]
    for sx in (1, -1):
        e1 = [B.vert((sx * (p.x - .004), ax + (p.y - ax) * 1.008, ZC + (p.z - ZC) * 1.008)) for p in edge]
        e2 = [B.vert((sx * (XW + .03 * (ax > 0)), ax + (p.y - ax) * 1.02, ZC + (p.z - ZC) * 1.02)) for p in edge]
        for i in range(len(edge) - 1):
            a_ = [e1[i], e1[i + 1], e2[i + 1], e2[i]]
            n = (B.v[a_[1]] - B.v[a_[0]]).cross(B.v[a_[2]] - B.v[a_[0]])
            c_ = (B.v[a_[0]] + B.v[a_[2]]) / 2
            if n.dot(Vector((0, ax - c_.y, ZC - c_.z))) < 0:
                a_.reverse()
            B.face(a_, "LampDark")
        inner = [B.v[i] for i in e2]
        for a, b in zip(inner, inner[1:]):
            tri = [B.vert(a), B.vert(b), B.vert((sx * (XW + .03 * (ax > 0)), ax, ZC - .06))]
            n = (B.v[tri[1]] - B.v[tri[0]]).cross(B.v[tri[2]] - B.v[tri[0]])
            if n.x * sx < 0:
                tri.reverse()
            B.face(tri, "LampDark", None, False)


def flare(g, ax, ah, a0, a1, foot, top_out):
    """One flare (left): a black band from the skin out over the tyre. a0, a1 its ends in degrees, 0 toward the nose, 90 on top."""
    P_ = 2.35
    rows = [[] for _ in range(7)]
    out = lambda th, w, h: (ax - math.copysign(abs(math.cos(th)) ** (2 / P_), math.cos(th)) * w, ZC + h * max(0, math.sin(th)) ** (2 / P_) if math.sin(th) >= 0 else ZC + math.sin(th) * w * .75)
    N = 30
    for i in range(N + 1):
        th = math.radians(lerp(a0, a1, i / N))
        yo, zo = out(th, .592, top_out - ZC)
        yi, zi = out(th, .468, ah - .012)
        try:
            xb = side_x(yo, max(zo, .52))
        except AssertionError:
            xb = .915
        xb = min(xb, .955)
        xp = lerp(1.004, 1.014, max(0, math.sin(th)))
        for k, (t, x) in enumerate(((0, xb - .004), (.02, xb + .016), (.42, lerp(xb, xp, .74)), (.80, xp - .001), (.95, xp), (1.0, xp - .010))):
            rows[k].append(Vector((x, lerp(yo, yi, t), lerp(zo, zi, t))))
        rows[6].append(Vector((xb - .022, lerp(yo, yi, 1.07), lerp(zo, zi, 1.07))))    # back in past the skin: no paint shows under it
    c = Vector((0, ax, ZC))
    fs = g.grid(rows[:6], "TrimGrey", lambda m: Vector((1, (m.y - ax) * .6, (m.z - ZC) * .6)))
    fs += g.grid(rows[5:], "TrimGrey", lambda m: Vector((0, ax - m.y, ZC - m.z)))
    g.shade(32, fs)
    for e, w in ((0, -1), (-1, 1)):                               # its two ends
        q = [r[e] for r in rows]
        g.poly(q, "TrimGrey", (0, 0, -1))


fl = Geo()
flare(fl, AXF, S.AHF, 22.0, 189.0, 0, 1.112)
flare(fl, AXR, S.AHR, -9.0, 188.0, 0, 1.196)
g = Geo()
g.both(fl)
fl.bm.free()
FL = Part().geo(g)

# ---- what is only seen with parts gone ---------------------------------------------------------------------------------------
INF, INR = Part(), Part()
g = Geo()
XB = .580                                                        # the engine bay: walls along the arches, ledges out to the wings, firewall, floor
for s in (1, -1):
    ys = (-2.200, -1.95, -1.65, -1.40, -1.10)
    led = [Vector((s * .800, y, lerp(1.130, 1.265, (y + 2.2) / 1.1))) for y in ys]
    sheet(g, [led, [Vector((s * .660, p.y, p.z - .012)) for p in led], [Vector((s * XB, p.y, p.z - .035)) for p in led], [Vector((s * XB, p.y, .74)) for p in led]], "CarPaint", lambda c, s=s: Vector((-s, 0, 1.2)), other="PanelCavity")
g.poly([(-XB, -2.26, .745), (XB, -2.26, .745), (XB, -1.10, .745), (-XB, -1.10, .745)], "EngineBay", (0, 0, 1))
g.poly([(-.80, -1.105, .74), (.80, -1.105, .74), (.80, -1.105, 1.315), (-.80, -1.105, 1.315)], "EngineBay", (0, -1, 0))
g.rbox((-.800, -2.330, 1.085), (.800, -2.215, 1.118), "TrimGrey", .008, 1)                                   # the slam panel, the radiator's frame, the crash bar
for s in (1, -1):
    g.box((s * .560, -2.300, .620), (s * .620, -2.230, 1.090), "TrimGrey")
    g.box((s * .400, -2.340, .610), (s * .480, -2.100, .700), "Chassis")
    g.box((s * .600, -2.225, .800), (s * .860, -2.205, 1.095), "PanelCavity")
fs = g.sweep([Vector((x, -2.372 + .10 * (abs(x) / .70) ** 2.2, .660)) for x in np.linspace(-.700, .700, 9)], [(.030, .060), (-.030, .060), (-.030, -.060), (.030, -.060)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
ZE = 1.150
g.rbox((-.260, -1.960, .860), (.260, -1.300, ZE), "EnginePlastic", .025, 1)
for s in (1, -1):
    g.rbox((s * .270, -1.900, .800), (s * .400, -1.330, 1.040), "EngineMetal", .02, 1)
g.rbox((.360, -2.170, .900), (.560, -1.940, 1.130), "Battery", .012, 1)
g.rbox((-.560, -2.180, .880), (-.330, -1.930, 1.110), "EnginePlastic", .02, 1)
g.tube([(-.42, -1.95, 1.05), (-.40, -1.80, 1.09), (-.30, -1.70, 1.08)], .042, "Hose", 8)
g.rbox((.420, -1.460, .980), (.560, -1.250, 1.170), "Reservoir", .02, 1)
g.rbox((-.560, -1.420, .980), (-.420, -1.200, 1.190), "EngineMetal", .03, 1)
g.tube([(.30, -2.22, 1.02), (.30, -2.08, 1.06), (.20, -1.95, 1.04)], .024, "Hose", 6)
INF.geo(g)
picture(INF, "cover", [(-.245, -1.945, ZE + .002), (.245, -1.945, ZE + .002), (.245, -1.315, ZE + .002), (-.245, -1.315, ZE + .002)])
for a, b in ((-.555, 0), (0, .555)):
    picture(INF, "rad", [(a, -2.276, .640), (b, -2.276, .640), (b, -2.276, 1.080), (a, -2.276, 1.080)])
    picture(INF, "fan", [(b, -2.232, .760), (a, -2.232, .760), (a, -2.232, 1.080), (b, -2.232, 1.080)])

bg = Geo()                                                       # behind the rear bumper: the bed's end sill, the beam on two brackets
bg.rbox((-.720, 2.655, .690), (.720, 2.705, .800), "BeamSteel", .008, 1)
for s in (1, -1):
    bg.box((s * .440, 2.45, .640), (s * .520, 2.660, .740), "Chassis")
    bg.box((s * .600, 2.60, .700), (s * .850, 2.615, .860), "PanelCavity")
bg.poly([(-.76, 2.640, .62), (.76, 2.640, .62), (.76, 2.640, .885), (-.76, 2.640, .885)], "CarPaint", (0, 1, 0))
INR.geo(bg)

body = B.build("body", root)
FL.build("body_flares", body)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, m_ in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m_(PANE).build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- the bed ------------------------------------------------------------------------------------------------------------------
ZB, YB0, YB1, XBI, XH = .918, 1.180, 2.695, .792, .612            # floor, front, tailgate, half width, half width between the arches' boxes (1.224)
rail = [G[LAST][c] for c in range(CI["CB"], CI["TG"] + 1)]
d = Geo()
in_x = lambda y: lerp(XBI, .702, sm((y - 2.590) / .035))          # the opening at the tailgate is 1.40 wide
hy = [(y, z) for y, z in ((AXR + 1.05 * (y - AXR), ZC + 1.045 * (z - ZC)) for y, z in ((p.y, p.z) for p in (G[R_3][c] for c in range(CI["B0"], CI["B1"] + 1)))) if z > ZB + .01]
hy = [(hy[0][0] - .020, ZB)] + hy + [(hy[-1][0] + .020, ZB)]      # the arch's own outline, a little over the liner under it
over = lambda y: float(np.interp(y, [q[0] for q in hy], [q[1] for q in hy], left=ZB, right=ZB)) - .01
ys = [YB0] + [q[0] for q in hy if q[0] > YB0 + .01] + [ 2.585, 2.605, 2.625, 2.664]
for s in (1, -1):
    zr = lambda y: float(np.interp(y, [p.y for p in rail], [p.z for p in rail]))
    for y0, y1 in zip(ys, ys[1:]):
        d.poly([(s * in_x(y0), y0, over(y0)), (s * in_x(y1), y1, over(y1)), (s * in_x(y1), y1, zr(y1) - .012), (s * in_x(y0), y0, zr(y0) - .012)], "BedMat", (-s, 0, 0))
    # the arches' boxes
    d.grid([[(s * XH, y, z) for y, z in hy], [(s * XBI, y, z) for y, z in hy]], "BedMat", lambda c, s=s: Vector((0, (c.y - 1.64) * .5, 1)))
    d.poly([(s * XH, y, z) for y, z in hy], "BedMat", (-s, 0, 0))
    d.box((s * in_x(2.65), 2.625, ZB - .01), (s * .745, 2.664, rail[-1].z - .012), "BedMat")
    # tie-downs
    for y in (1.255, 2.480):
        d.rbox((s * (XBI - .020), y - .022, 1.180), (s * XBI, y + .022, 1.215), "BeamSteel", .004, 1)
d.poly([(-XH, YB0, ZB), (XH, YB0, ZB), (XH, YB1, ZB), (-XH, YB1, ZB)], "BedMat", (0, 0, 1))
for s in (1, -1):
    d.poly([(s * XH, hy[-1][0], ZB), (s * XBI, hy[-1][0], ZB), (s * XBI, YB1, ZB), (s * XH, YB1, ZB)], "BedMat", (0, 0, 1))
    if hy[0][0] > YB0:
        d.poly([(s * XH, YB0, ZB), (s * XBI, YB0, ZB), (s * XBI, hy[0][0], ZB), (s * XH, hy[0][0], ZB)], "BedMat", (0, 0, 1))
for k in range(-5, 6):                                            # the liner's ribs
    x = k * .109
    d.box((x - .022, YB0 + .03, ZB - .002), (x + .022, YB1 - .03, ZB + .009), "TrimGrey")
d.box((-XBI, YB0 - .035, ZB - .02), (XBI, YB0, 1.420), "BedMat")
for x in (-.55, -.18, .18, .55):
    d.box((x - .10, YB0 - .002, ZB + .06), (x + .10, YB0 + .008, 1.36), "TrimGrey")
# the rails' black caps, and one across the front
for s in (1, -1):
    rows = []
    run = [p for p in rail if p.y < 2.70]
    run[0] = Vector((run[0].x, 1.082, run[0].z))
    for p in run:
        xo, xi = p.x + .002, in_x(p.y) - .004
        rows.append([Vector((s * x, p.y, z)) for x, z in ((xo, p.z - .010), (xo + .001, p.z + .003), (xo - .010, p.z + .011), (xi + .012, p.z + .011), (xi, p.z + .003), (xi, p.z - .030))])
    d.shade(30, d.grid(rows, "TrimGrey", lambda c, s=s: Vector((s * (c.x * s - .826) * 3, 0, 1))))
    for r, w in ((rows[0], -1), (rows[-1], 1)):
        d.poly(r, "TrimGrey", (0, w, 0))
d.rbox((-.800, 1.138, 1.395), (.800, YB0 + .010, 1.442), "TrimGrey", .008, 1)
d.poly([(-.80, 1.108, .80), (.80, 1.108, .80), (.80, 1.108, 1.442), (-.80, 1.108, 1.442)], "CarPaint", (0, 1, 0))
Part().geo(d).build("body_bed", body)

# ---- bonnet -------------------------------------------------------------------------------------------------------------------
P = skin.panel(ZONES["bonnet"], paint, wall_mat="LampDark")
g = Geo()
for s in (1, -1):                                                 # two black outlets by the screen, each a pair of slots
    q = [(.330, -1.560), (.540, -1.560), (.620, -1.500), (.585, -1.445), (.400, -1.445), (.330, -1.480)]
    pad(g, [(s * x, y, 2.2) for x, y in q], (0, 0, -1), .008, "TrimGrey")
    for y0, y1 in ((-1.543, -1.520), (-1.500, -1.477)):
        pad(g, [(s * .355, y0, 2.2), (s * .550, y0, 2.2), (s * .565, y1, 2.2), (s * .355, y1, 2.2)], (0, 0, -1), .0105, "LampDark")
P.geo(g)
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# ---- front bumper: painted strip, black bumper with the mouth and the two pockets, silver bar, skid plate ------------------------
ZF = ZONES["bumper_front"]
mouth = [fi for fi in ZF if R_1 <= cell(fi)[0] < R_2 and cell(fi)[1] < CI["GL"]]
pocket = [fi for fi in ZF if R_1 <= cell(fi)[0] < R_3 and CI["GL"] + 2 <= cell(fi)[1] < CI["HO"]]
P = Part()
with skin.holes(mouth + pocket):
    pos_ = skin.skin_part(P, [fi for fi in ZF if fi not in set(mouth + pocket)], paint, back="PanelCavity", flange=.010, wall_mat="LampDark")
st = seat(mouth, whole)
L, tags = st.rounded(.004, .018)
st.opening(P, L, tags, "TrimGrey", depth=.010)
st.ring(P, [(st.inset(L, .001), -.008), (st.inset(L, .012), -.028), (st.inset(L, .014), -.100)], "Trim", smooth=False)
st.ladder(P, L, 8, 1, "Trim", lambda q, e, x, f: -.095, close=False, exact=True, uv=lambda a, f: ATLAS.uv("core", a, f))
ML = L


def comb(P, st, L, cells, w, h, t, level, deep, mat="TrimGrey", skew=0.0):
    """Long hexagons standing in an opening: cells [(s, z)] their middles, w x h their pitch, t the frame's width; clamped into the outline L."""
    lo, hi_ = L[:, 0].min(), L[:, 0].max()

    def clamp(q):
        s = max(lo + 1e-4, min(hi_ - 1e-4, q[0]))
        a, b = st.span(L, s)
        return np.array((s, max(a, min(b, q[1]))))
    for s0, z0 in cells:
        six = lambda k: [np.array((s0 + x * (w / 2 - k * 1.1), z0 + z * (h / 2 - k))) for x, z in ((-.62, -1), (.62, -1), (1, 0), (.62, 1), (-.62, 1), (-1, 0))]
        o, i = [clamp(q) for q in six(0)], [clamp(q) for q in six(t)]
        if max(q[0] for q in i) - min(q[0] for q in i) < w * .25 or max(q[1] for q in i) - min(q[1] for q in i) < h * .3:
            continue
        a, b, c = ([P.vert(st.lift(q, lv)[0]) for q in ring_] for ring_, lv in ((o, level - .004), (i, level), (i, level - deep)))
        for k in range(6):
            j = (k + 1) % 6
            st.face(P, [a[k], a[j], b[j], b[k]], mat, None, False)
            st.face(P, [b[k], b[j], c[j], c[k]], "Trim", None, False)


for s in (1, -1):                                                # honeycomb at the mouth's two ends, a black shutter between
    comb(P, st, L, [(s * (.330 + .058 * i), .578 + .021 * j + (.0)) for i in range(5) for j in range(5) if (i + j) % 2 == 0], .074, .040, .0045, -.020, .030)
    st.ladder(P, rect(s * .2935 - .006, s * .2935 + .006, .556, .664, .002), 1, 1, "TrimGrey", lambda q, e, x, f: -.022, close=False, exact=True)
for z in (.585, .612, .639):
    st.ladder(P, rect(-.285, .285, z - .0085, z + .0085, .001), 6, 1, "Trim", lambda q, e, x, f: -.050 - .014 * f, close=False, exact=True)

st = seat(left(pocket), whole)
zz = lambda s: float(np.interp(s, st.P[:, 0][np.argsort(st.P[:, 0])], st.P[:, 0][np.argsort(st.P[:, 0])]))
s0, s1 = st.P[:, 0].min(), st.P[:, 0].max()
PK = fit.soft([(s0 + .045, .632), (s1 - .060, .640), (s1 - .012, .722), (s0 + .012, .722)], [.012, .012, .010, .010], step=.05, n=3)


def pocket_(Q):
    fit.drawn(st, Q, PK, "TrimGrey", .006)
    st.ring(Q, [(PK, -.001), (PK, .0045), (st.inset(PK, .007), .0045), (st.inset(PK, .010), -.004)], "TrimGrey", smooth=False)
    st.ring(Q, [(st.inset(PK, .009), -.003), (st.inset(PK, .016), -.045)], "Trim", smooth=False)
    st.ladder(Q, st.inset(PK, .014), 5, 1, "Trim", lambda q, e, x, f: -.043, close=False, exact=True)
    g = Geo()                                                    # a blind black cap where the fog lamp sits
    sc = lerp(s0, s1, .42)
    p, n = st.lift(np.array((sc, .680)), -.042)
    g.rbox((p.x - .020, p.y - .026, p.z - .022), (p.x + .020, p.y + .010, p.z + .022), "Gloss", .006, 1)
    Q.geo(g)


twice(P, pocket_)
follow(P, pos_)

# the silver bar stands out of the black, its upper face slopes; the skid plate runs back under the nose
st = seat([fi for fi in ZF if cell(fi)[0] < R_1 and cell(fi)[1] < CI["HS"]], whole)
bar_ = np.array([(-.640, .470), (-.470, .462), (.470, .462), (.640, .470), (.606, .556), (.545, .549), (-.545, .549), (-.606, .556)])
bar_ = fit.dense([tuple(q) for q in bar_], .075)
st.ring(P, [(bar_, -.004), (bar_, .010), (st.inset(bar_, .020), .024)], "Skid", smooth=False)
st.ladder(P, st.inset(bar_, .020), 12, 1, "Skid", lambda q, e, x, f: .024, close=False, smooth=False, exact=True)
for s in (1, -1):                                                # caps over the tow points
    q = np.array([(s * x, z) for x, z in ((.290, .447), (.480, .447), (.500, .492), (.310, .492))][::s])
    q = fit.dense([tuple(v) for v in q], .08)
    st.ring(P, [(q, .000), (q, .030), (st.inset(q, .006), .033)], "TrimGrey", smooth=False)
    st.ladder(P, st.inset(q, .006), 4, 1, "TrimGrey", lambda q, e, x, f: .033, close=False, smooth=False, exact=True)
g = Geo()
xs = np.linspace(-.560, .560, 15)
y_li = lambda x: hit((x, -4, .470), (0, 1, 0))[0].y
rows = []
for t, (dy, z) in enumerate(((-.008, .462), (.034, .398), (.122, .360), (.420, .335))):
    wv = [(.013 if t in (1, 2) else 0) * (1 if k % 4 in (1, 2) else 0) for k in range(len(xs))]           # pressed ribs
    rows.append([Vector((x * (1 - .06 * t), y_li(x) + dy + w_, z + w_ * .8)) for x, w_ in zip(xs, wv)])
sheet(g, rows, "Skid", (0, -.6, -1), thick=.012, other="Underbody")
# the plate's holder: a flat black board, no plate
yp = hit((0, -4, .735), (0, 1, 0))[0].y
g.rbox((-.268, -2.4965, .672), (.268, yp + .02, .794), "Gloss", .004, 1)
P.geo(g)
P.build("body_panel_bumper_front", body)

# ---- grille ------------------------------------------------------------------------------------------------------------------
ZG_ = ZONES["grille"]
P = Part()
st = seat(ZG_, whole)
L, tags = st.rounded(.0030, .012)
st.opening(P, L, tags, "TrimGrey", depth=.012)
i1, i2 = st.inset(L, .020), st.inset(L, .024)
st.ring(P, [(st.inset(L, .001), -.006), (st.inset(L, .003), .006), (i1, .008), (i2, -.004), (st.inset(L, .025), -.085)], "TrimGrey", smooth=False)
st.ladder(P, st.inset(L, .018), 8, 2, "Trim", lambda q, e, x, f: -.082, close=False, exact=True, uv=lambda a, f: ATLAS.uv("core", a, f * .6))
IN = st.inset(L, .022)
PW, PH = .1330, .0480
rowsz = [(.870, 0), (.894, 1), (.918, 0), (.942, 1), (1.108, 1), (1.084, 0)]
comb(P, st, IN, [((k + .5 * odd) * .1090 * 1.0, z) for z, odd in rowsz for k in range(-7, 8)], .0725, .0480, .0052, -.010, .034)
zt = lambda x: float(np.interp(abs(x), [0, .5], [1.146, 1.149])) - .0115
for a, b in ((-.440, -.300), (-.270, -.105), (-.075, .075), (.105, .270), (.300, .440)):      # slots in the frame's upper edge
    st.ladder(P, rect(a, b, zt(0) - .0040, zt(0) + .0040, .001), 3, 1, "LampDark", lambda q, e, x, f: .0098, close=False, exact=True)

# the bar: a heavy black beam that follows the nose round and stops short of the lamps' outer ends; blank
g = Geo()
nose_y = lambda x, z=1.020: hit((x, -4, z), (0, 1, 0))[0].y
Z0, Z1, XE = .938, 1.108, .752
xs = [-XE, -.722, -.640, -.560] + list(np.linspace(-.47, .47, 9)) + [.560, .640, .722, XE]
rows = []
prof = [(-.030, 0, 0), (.012, 0, 0), (.040, .020, 1), (.046, .034, 1), (.034, .044, 1), (.034, .5, 1)]      # out of the skin, in from the edge
sec = [(o, 0, e) for o, e, _k in prof[:5]] + [(o, 1, e) for o, e, _k in prof[4::-1]]
for i, x in enumerate(xs):
    endk = 1 if abs(x) > XE - .001 else 0
    y = nose_y(x)
    h = .034 if endk else .008 if abs(x) > .70 else 0
    z0, z1 = Z0 + h, Z1 - h
    drop = .032 if endk else 0
    in_ = abs(x) > .60                                           # the sunk field ends before the bar does
    row = []
    for o, up, e in sec:
        o2 = o - drop * (o > .013)
        if o == .034 and in_:
            o2 = .046 - drop
        # out along the nose's own way, more forward than sideways
        nx = max(-.35, min(.35, x * .45))
        row.append(Vector((x + nx * o2 * .5, y - o2, (z1 - e) if up else (z0 + e))))
    rows.append(row)
fs = g.grid(rows, "TrimGrey", lambda c: Vector((c.x * .15, -1, (c.z - 1.023) * 6)), smooth=False)
for r, w in ((rows[0], -1), (rows[-1], 1)):
    g.poly(r, "TrimGrey", (w, -.4, 0))
for x in (-.46, -.155, .155, .46):                                # four flat blank plaques in the field
    y = max(nose_y(x - .13), nose_y(x + .13))
    q = [Vector((x + dx, nose_y(x + dx) - .0405, 1.023 + dz)) for dx, dz in ((-.118, -.036), (.118, -.036), (.132, -.020), (.132, .020), (.118, .036), (-.118, .036), (-.132, .020), (-.132, -.020))]
    g.poly(q, "TrimGrey", (0, -1, 0))
    g.grid([q + q[:1], [p + Vector((0, .012, 0)) for p in q + q[:1]]], "Trim", lambda m, x=x: Vector((m.x - x, 0, m.z - 1.023)), smooth=False)
P.geo(g)
P.build("body_panel_grille", body)

# ---- head lamps ------------------------------------------------------------------------------------------------------------
H, L_ = Part(), Part()
zl = left(ZONES["headlamp_L"])
st = seat(zl, whole)
smin, smax = st.P[:, 0].min(), st.P[:, 0].max()
sc_ = lerp(smin, smax, .6)
L, tags = st.rounded(.0040, lambda q: (.030 if q[1] > 1.0 else .075) if q[0] > sc_ else .006)
st.opening(H, L, tags, "CarPaint", depth=.014)
st.bead(H, L, .0060, .0010, "LampDark", sink=.008)
N0 = st.inset(L, .0050)
lens = lambda q, e, x, f, up=0.0: -.0025 + .0040 * sm(e / .020) + up
st.ladder(L_, N0, 12, 5, "GlassLamp", lens, exact=True)
st.wall(H, N0, BACK, [(.0, .003), (.004, .090)], "LampBlack")
st.ladder(H, st.inset(N0, .003), 7, 2, "LampBlack", lambda q, e, x, f: .088, go=BACK, close=False, exact=True)
k = Part()
for fi in zl:
    k.face([k.vert(V[v] + BACK * .100) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(H, k.coarse(.3))
# the C of light: along the upper edge, round the outer end, back along the foot
top_, foot_ = [], []
LX = sorted(set(np.round(N0[:, 0], 4)))
s_out = N0[:, 0].max()


def edge_line(d, n=26):
    """The lamp's outline drawn in by d from the inner upper corner round the outer end to the inner lower corner."""
    M = st.inset(N0, d)
    i_up = int(np.argmin((M[:, 0] - smin) ** 2 + (M[:, 1] - 1.2) ** 2 * 4))
    lowest = [i for i in range(len(M)) if M[i][1] < .95]
    i_lo = min(lowest, key=lambda i: M[i][0])
    ln = [M[(i_lo + k) % len(M)] for k in range(len(M))]
    j = [k for k in range(len(ln)) if np.allclose(ln[k], M[i_up])][0]
    way1 = ln[:j + 1]
    way2 = [ln[0]] + ln[:j - 1:-1]
    way = way1 if max(q[0] for q in way1) > max(q[0] for q in way2) - 1e-6 else way2
    return [np.array(q) for q in way[::-1]]


def even(pts, step):
    s = [0.0]
    for a, b in zip(pts, pts[1:]):
        s.append(s[-1] + float(np.linalg.norm(b - a)))
    n = max(2, int(s[-1] / step))
    A = np.array(pts)
    return [np.array((np.interp(t, s, A[:, 0]), np.interp(t, s, A[:, 1]))) for t in np.linspace(0, s[-1], n + 1)], s[-1]


C_IN, C_OUT = even(edge_line(.0260), .022)[0], even(edge_line(.0100), .022)[0]
m_ = min(len(C_IN), len(C_OUT))
C_IN, C_OUT = even(edge_line(.0260), 9)[0], C_OUT
n_c = 34
tot = lambda q: [np.array(v) for v in q]


def same(pts, n):
    s = [0.0]
    for a, b in zip(pts, pts[1:]):
        s.append(s[-1] + float(np.linalg.norm(b - a)))
    A = np.array(pts)
    return [np.array((np.interp(t, s, A[:, 0]), np.interp(t, s, A[:, 1]))) for t in np.linspace(0, s[-1], n + 1)]


O_, I_ = same(edge_line(.0095), n_c), same(edge_line(.0265), n_c)
for i in range(n_c + 1):                                         # the upper arm is broader at its inner end
    if O_[i][1] > 1.05 and I_[i][0] < smin + .115:
        I_[i] = np.array((I_[i][0], I_[i][1] - .014 * sm((smin + .115 - I_[i][0]) / .03)))


def light(P, lv, mat, grow=0.0):
    a = [P.vert(st.lift(o + (o - i) * grow, lv)[0]) for o, i in zip(O_, I_)]
    b = [P.vert(st.lift(i - (o - i) * grow, lv)[0]) for o, i in zip(O_, I_)]
    for k in range(n_c):
        vs = [a[k], b[k], b[k + 1], a[k + 1]]
        n = (P.v[vs[1]] - P.v[vs[0]]).cross(P.v[vs[2]] - P.v[vs[0]])
        if n.dot(Vector((.6, -1, 0))) < 0:
            vs.reverse()
        P.face(vs, mat, None, True)
    return a, b


light(H, -.0165, "LampGuide")
light(RIGP["Headlight"], -.0130, "LampShell")
wall_ = Part()
for q in (O_, I_):                                               # the guide's sides
    a, b = [H.vert(st.lift(p, -.0165)[0]) for p in q], [H.vert(st.lift(p, -.0400)[0]) for p in q]
    for k in range(n_c):
        for vs in ([a[k], a[k + 1], b[k + 1], b[k]], [b[k], b[k + 1], a[k + 1], a[k]]):
            H.face(vs, "LampSilver", None, False)
# the indicator: a clear block under the upper arm
z_t = 1.098
T_ = np.array([(smin + .150, z_t - .026), (smin + .262, z_t - .026), (smin + .285, z_t + .004), (smin + .165, z_t + .004)])
T_ = fit.dense([tuple(q) for q in T_], .04)
st.ring(H, [(T_, -.040), (T_, -.022)], "LampSilver", smooth=False)
st.ladder(H, T_, 5, 1, "Trim", lambda q, e, x, f: -.022, close=False, exact=True, uv=lambda a, f: ATLAS.uv("corner", a, f))
st.ladder(RIGP["TurnFront"], T_, 5, 1, "LampShell", lambda q, e, x, f: -.0185, close=False, exact=True)
# two projectors, one over the other, each in its own square tube, looking straight down the road
g, g2 = Geo(), Geo()
PANE_ = BVHTree.FromPolygons([tuple(p) for p in L_.v], L_.f)
for xm, zm, hw in ((.822, 1.066, .0270), (.800, .948, .0285)):
    def sq(grow, y, r=.006):
        w = hw + grow
        return [Vector((xm + p.x, y, zm + p.y)) for p in sk.round_poly([(-w, -w * .92), (w, -w * .92), (w, w * .92), (-w, w * .92)], [r] * 4, 2)]
    ys = [PANE_.ray_cast(Vector((q.x, -4, q.z)), Vector((0, 1, 0)))[0] for q in sq(.004, 0)]
    front = max(p.y for p in ys if p is not None) + .010
    loop = lambda r: r + r[:1]
    out = lambda q, xm=xm, zm=zm: Vector((q.x - xm, 0, q.z - zm))
    g.grid([loop(sq(.004, front + .070)), loop(sq(.004, front))], "LampBezel", out, smooth=False)
    g.grid([loop(sq(.004, front)), loop(sq(-.002, front - .0005))], "LampSilver", (0, -1, 0), smooth=False)
    g.grid([loop(sq(-.002, front - .0005)), loop(sq(-.004, front + .016))], "LampBlack", lambda q: -out(q), smooth=False)
    g.poly(sq(-.004, front + .016), "LampBlack", (0, -1, 0))
    r_ = hw * .70
    g.dome((xm, front + .0155, zm), (0, -1, 0), r_, .010, "LampLens", 12, 3)
    g2.dome((xm, front + .0125, zm), (0, -1, 0), r_, .010, "LampShell", 12, 3)
H.geo(g)
RIGP["Headlight"].geo(g2)
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x + p.y, p.z))

# ---- rear bumper: a step in the middle for the plate, a wing with a tread either side ---------------------------------------------
P = Part()
g = Geo()
MID = [(2.765, .866), (2.790, .866), (2.803, .852), (2.812, .650), (2.846, .632), (2.859, .620), (2.855, .575), (2.720, .560)]
WING = [(.160, .806), (.085, .812), (.014, .806), (.001, .788), (.000, .735), (.003, .672), (.020, .648), (.130, .632)]
sta = []
for x in (0, .20, .340, .395):
    sta.append([Vector((x + (.0 if x < .3 else .012 * (1 - k / 7) - .012), y, z)) for k, (y, z) in enumerate(MID)])
for x, y, nx, ny in ((.455, 2.858, 0, 1), (.560, 2.858, 0, 1), (.700, 2.855, .02, 1), (.820, 2.842, .16, .99), (.900, 2.812, .52, .85), (.942, 2.758, .90, .43), (.955, 2.690, 1, .06), (.956, 2.612, 1, 0)):
    sta.append([Vector((x - nx * d_ + (0 if x > .5 else .018 * (k / 7)), y - ny * d_, z + (.010 * sm((x - .7) / .25) if k > 4 else 0))) for k, (d_, z) in enumerate(WING)])
full = [[Vector((-p.x, p.y, p.z)) for p in r] for r in sta[:0:-1]] + sta
# inner points must not run past the middle of the corner
fs = g.grid(full, "TrimGrey", lambda c: Vector((0, .3, 1)) if abs(c.x) < .42 and 2.813 < c.y < 2.846 and c.z < .66 else Vector((c.x * .3, 1.0 if c.z < .80 else .2, (c.z - .73) * 8)))
g.shade(28, fs)
for r, w in ((full[0], -1), (full[-1], 1)):
    g.poly(r, "TrimGrey", (0, -1, 0))
back_ = [[r[0] + Vector((0, -.004, 0)), r[-1] + Vector((0, -.004, 0))] for r in full]
g.grid(back_, "PanelCavity", (0, -1, 0))
for s in (1, -1):                                                # the treads' pads on the wings, the steps' slots beside the plate
    for x0 in (.500, .600, .700):
        lo, hi_ = sorted((s * x0, s * (x0 + .075)))
        g.box((lo, 2.725, .808), (hi_, 2.768, .8155), "Trim")
    lo, hi_ = sorted((s * .300, s * .362))
    g.box((lo, 2.800, .690), (hi_, 2.8105, .800), "LampDark")
for x in (-.26, -.09, .09, .26):
    g.box((x - .07, 2.822, .628), (x + .07, 2.850, .6365), "Trim")
P.geo(g)
P.build("body_panel_bumper_rear", body)

# ---- tailgate: skin outside, liner inside, the cap along its upper edge, the black grip panel ------------------------------------
P = Part()
skin.skin_part(P, ZONES["boot"], paint, back="PanelCavity", wall_mat="LampDark")
g = Geo()
y_in = 2.672
g.poly([(-.698, y_in, ZB + .004), (.698, y_in, ZB + .004), (.698, y_in, 1.462), (-.698, y_in, 1.462)], "BedMat", (0, -1, 0))
g.box((-.55, y_in - .008, 1.00), (.55, y_in + .001, 1.36), "TrimGrey")
tg = [G[LAST][c] for c in range(CI["TG"], NC)]
run = [Vector((p.x, p.y, p.z)) for p in tg] + [Vector((-p.x, p.y, p.z)) for p in tg[-2::-1]]
run[0].x, run[-1].x = run[0].x - .005, run[-1].x + .005
rows = [[Vector((p.x, y + o, p.z + z)) for y, o, z in ((p.y, .010, -.014), (p.y, .013, .004), (p.y, .002, .012), (y_in, .006, .012), (y_in, -.003, .003), (y_in, -.003, -.020))] for p in run]
g.shade(30, g.grid(rows, "TrimGrey", lambda c: Vector((0, (c.y - 2.695) * 90, 1))))
for r, w in ((rows[0], 1), (rows[-1], -1)):
    g.poly(r, "TrimGrey", (w, 0, 0))
q = fit.dense([(-.665, 1.010), (-.590, 1.150), (-.530, 1.183), (.530, 1.183), (.590, 1.150), (.665, 1.010)], .12)      # the pressed line across it, running down at the ends
q = [Vector((float(v[0]), float(v[1]))) for v in q]
q = q[q.index(min(q, key=lambda v: (v.y, v.x))):] + q[:q.index(min(q, key=lambda v: (v.y, v.x)))]
q = [v for v in q if abs(v.y - 1.010) > .004 or abs(v.x) > .655]
if q[1].x > 0:
    q = q[:1] + q[:0:-1]
rows = []
for i, v in enumerate(q):
    t = (q[min(i + 1, len(q) - 1)] - q[max(i - 1, 0)]).normalized()
    nn, k = Vector((-t.y, t.x)), min(1, min(i, len(q) - 1 - i) / 2)
    rows.append([])
    for o, up in ((.060, -.0015), (.022, .005 * k), (0, .012 * k), (-.007, .009 * k), (-.013, -.0015)):
        w = v + nn * o
        w.x = max(-.735, min(.735, w.x))
        p, n = hit((w.x, 4, w.y), (0, -1, 0))
        rows[-1].append(p + n * up)
g.shade(45, g.grid(rows, "CarPaint", (0, 1, 0)))
q = [(-.212, 1.452), (.212, 1.452), (.200, 1.385), (.165, 1.336), (-.165, 1.336), (-.200, 1.385)]
pad(g, [(x, 4, z) for x, z in q], (0, -1, 0), .0060, "TrimGrey")
pad(g, [(x, 4, z) for x, z in ((-.105, 1.405), (.105, 1.405), (.105, 1.372), (.080, 1.350), (-.080, 1.350), (-.105, 1.372))], (0, -1, 0), .0082, "LampDark")
pad(g, [(x, 4, z) for x, z in ((-.105, 1.410), (.105, 1.410), (.105, 1.390), (-.105, 1.390))], (0, -1, 0), .0150, "TrimGrey")
P.geo(g)
P.build("body_panel_boot", body)


# ---- doors -----------------------------------------------------------------------------------------------------------------
def handle(g, y0, z):
    a, na = hit((3, y0, z), (-1, 0, 0))
    b, nb = hit((3, y0 + .200, z + .004), (-1, 0, 0))
    u, w = (b - a).normalized(), na.cross(b - a).normalized()
    m = (a + b) / 2
    g.slab(m + na * .0005, u, w, (.062, .030, .006), "LampDark", .005, 1)
    g.slab(m + na * .034, u, w, ((b - a).length / 2, .0150, .0085), "CarPaint", .005, 1)
    for e in (a.lerp(b, .09), a.lerp(b, .91)):
        g.slab(e + na * .015, u, w, (.016, .013, .017), "CarPaint", .004, 1)


for nm, key, rad, h0, zh in (("door", "doorglass", lambda q: .030, -.235, 1.196), ("rdoor", "rdoorglass", lambda q: .085 if q[0] > .6 and q[1] < 1.62 else .030, .665, 1.222)):
    DW, DP = side_window(key, rad)
    # the black sash along the pillar between the two doors
    for s, sx in (("L", 1), ("R", -1)):
        P = Part()
        sash = lambda fi: "Gloss" if F[fi][1] == "cab" and C_B1 <= F[fi][2] < C_WT and (CI["GB"] <= F[fi][3] - NX + JS[0] < CI["GC"]) else paint(fi)
        with skin.holes(ZONES[key + "_" + s]):
            pos_ = skin.skin_part(P, ZONES[nm + "_" + s], sash, back=lambda fi: "Interior", wall_mat="LampDark")
        fit.absorb(P, DW if sx > 0 else fit.mirror(Part, DW))
        g, g0 = Geo(), Geo()
        handle(g0, h0, zh)
        x1 = side_x(0, 1.05)
        y0, y1 = (-.80, -.02) if nm == "door" else (.14, .78)
        g0.rbox((x1 - .105, y0, 1.030), (x1 - .040, y1, 1.085), "Dash", .012, 1)
        g.stamp(g0, mirror=sx < 0)
        g0.bm.free()
        P.geo(g)
        P.build("body_panel_%s_%s" % (nm, s), body)
        (DP if sx > 0 else fit.mirror(Part, DP)).build("body_panel_%s_%s_glass" % (nm, s), body, lambda p: (p.y, p.z))

# ---- mirrors: a painted cap over a black base on a flat arm, the repeater along the cap's foot ----------------------------------
g, gs = Geo(), Geo()
p, n = hit((3, -.900, 1.420), (-1, 0, 0))
g.slab(p + n * .004, (0, 1, 0), LEAN, (.070, .045, .008), "Trim", .006, 1)
g.rbox((p.x - .020, -.955, 1.385), (.930, -.870, 1.428), "Trim", .010, 1)
MX0, MX1, MY0, MY1 = .900, 1.104, -.985, -.865


def shell_(z0, z1, mat, k0, k1):
    """A slice of the mirror's head: rounded in plan, drawn in toward its top."""
    rows = []
    for t, k in ((0, k0), (.5, 1.0 if k0 < 1 and k1 < 1 else (k0 + k1) / 2), (.85, lerp(1, k1, .5)), (1, k1)):
        cx, w = (MX0 + MX1) / 2, (MX1 - MX0) / 2 * k
        q = sk.round_poly([(cx - w, MY1), (cx - w, MY0 + .030), (cx - w + .040, MY0), (cx + w - .060, MY0 + .004), (cx + w, MY0 + .045), (cx + w, MY1)], [.004, .02, .02, .03, .02, .004], 2)
        rows.append([Vector((v.x, v.y + (1 - k) * .10, lerp(z0, z1, t))) for v in q])
    fs = g.grid(rows, mat, lambda c: Vector((c.x - 1.0, c.y + .90, 0)), closed=True)
    g.shade(40, fs)
    g.poly(rows[-1], mat, (0, 0, 1))
    g.poly(rows[0], mat, (0, 0, -1))
    return rows


shell_(1.345, 1.394, "Trim", .80, 1.0)
shell_(1.402, 1.516, "CarPaint", 1.0, .84)
g.box((MX0 + .012, MY0 + .022, 1.392), (MX1 - .035, MY1 - .004, 1.404), "LampDark")
g.poly([(MX0 + .014, MY1 + .0030, 1.362), (MX1 - .012, MY1 + .0030, 1.362), (MX1 - .020, MY1 + .0030, 1.500), (MX0 + .022, MY1 + .0030, 1.500)], "Mirror", (0, 1, 0))
for geo, o, m in ((g, .0, "amberlens"), (gs, .0032, "LampShell")):
    q = [(.955, MY0 - .0010), (1.030, MY0 + .0015), (1.066, MY0 + .012), (1.092, MY0 + .034)]
    rows = [[Vector((x + o * .3, y - .0030 - o, z)) for x, y in q] for z in (1.3915, 1.4045)]
    geo.grid(rows, "LensAmber" if m == "amberlens" else m, (.3, -1, 0))
RIGP["TurnSide"].geo(gs)
cp.side_pair(g, "body_panel_mirror", body)

rig = cp.empty("LampRig", root)
for nm in RIGP:
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# ---- small parts on the body ------------------------------------------------------------------------------------------------
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.560, -1.150), (.250, -1.205), blade=.52)
cp.wiper(d, SG, (-.060, -1.225), (-.400, -1.155), blade=.48)
for s in (1, -1):                                                # the outlet behind the front arch: a black slanted blade with two slots
    pad(d, [(s * 3, y, z) for y, z in ((-1.262, 1.196), (-1.372, 1.196), (-1.368, 1.150), (-1.215, 1.026), (-1.128, 1.026), (-1.150, 1.075))], (-s, 0, 0), .0075, "TrimGrey")
    for q in (((-1.262, 1.180), (-1.335, 1.180), (-1.325, 1.150), (-1.240, 1.120)), ((-1.225, 1.105), (-1.290, 1.105), (-1.215, 1.045), (-1.170, 1.045))):
        pad(d, [(s * 3, y, z) for y, z in q], (-s, 0, 0), .0095, "LampDark")
# the fuel flap on the bed's left side
q = [(1.235, 1.262), (1.415, 1.262), (1.415, 1.400), (1.235, 1.400)]
for grow, up, m in ((0, .0012, "LampDark"), (.005, .0018, "CarPaint")):
    c0_ = (1.325, 1.331)
    pts = sk.round_poly([(y + (grow if y < 1.3 else -grow), z + (grow if z < 1.3 else -grow)) for y, z in q], [.018] * 4, 2)
    pad(d, [(3, p.x, p.y) for p in pts], (-1, 0, 0), up, m, "LampDark")
# the aerial's foot on the roof
zr_ = hit((0, .72, 3), (0, 0, -1))[0].z
d.rbox((-.018, .690, zr_ - .006), (.018, .770, zr_ + .022), "Trim", .008, 1)
# side steps on three brackets, bright strips across the tread
for s in (1, -1):
    zs = lambda y: .462
    sec = [(.876, .392), (.884, .432), (.905, .446), (.985, .446), (1.006, .432), (1.008, .405), (.985, .384), (.900, .380)]
    rows = []
    for y, k in ((-1.045, .72), (-1.000, 1.0), (-.5, 1.0), (0, 1.0), (.5, 1.0), (.955, 1.0), (1.000, .72)):
        rows.append([Vector((s * (.884 + (x - .884) * k), y, z)) for x, z in sec])
    fs = d.grid([r + r[:1] for r in rows], "TrimGrey", lambda c, s=s: Vector((c.x - s * .945, 0, (c.z - .415) * 2)))
    d.shade(30, fs)
    for r, w in ((rows[0], -1), (rows[-1], 1)):
        d.poly(r, "TrimGrey", (0, w, 0))
    for y in np.linspace(-.90, .86, 17):
        x0, x1 = sorted((s * .908, s * .982))
        d.poly([(x0, y - .012, .4475), (x1, y - .012, .4475), (x1, y + .012, .4475), (x0, y + .012, .4475)], "Tread", (0, 0, 1))
    for y in (-.80, 0, .80):
        x0, x1 = sorted((s * .620, s * .890))
        d.box((x0, y - .035, .405), (x1, y + .035, .430), "Chassis")
    # mud flaps
    for y, x0, x1, zt_, zb_, tilt in ((-1.085, .720, .985, .600, .300, .030), (2.165, .720, .985, .700, .360, .050)):
        d.hexa([(s * x0, y + tilt, zb_), (s * x1, y + tilt, zb_), (s * x1, y + tilt + .012, zb_), (s * x0, y + tilt + .012, zb_),
                (s * x0, y, zt_), (s * x1, y, zt_), (s * x1, y + .012, zt_), (s * x0, y + .012, zt_)][::1] if s > 0 else
               [(s * x1, y + tilt, zb_), (s * x0, y + tilt, zb_), (s * x0, y + tilt + .012, zb_), (s * x1, y + tilt + .012, zb_),
                (s * x1, y, zt_), (s * x0, y, zt_), (s * x0, y + .012, zt_), (s * x1, y + .012, zt_)], "Trim")
    # recovery hooks under the rear bumper
    d.tube([(s * .535, 2.60, .585), (s * .535, 2.815, .585), (s * .565, 2.850, .585), (s * .595, 2.815, .585), (s * .595, 2.60, .585)], .0115, "Trim", 6)
Part().geo(d).build("body_details", body)

PIPE = (.720, 2.800, .588)
d = Geo()
for s in (1, -1):
    c = (s * PIPE[0], PIPE[1], PIPE[2])
    prof = [(-.300, .040), (-.240, .040), (-.225, .046), (-.006, .046), (0.0, .0445), (0.0, .0405), (-.220, .0385)]
    d.lathe(prof, ["Pipe"] * 5 + ["Underbody"], c, (0, 1, 0), 16)
    d.disc((c[0], c[1] - .215, c[2]), (0, 1, 0), .039, "Underbody", 16)
Part().geo(d).build("body_exhaust", body)
cp.exhaust_mouth(1, PIPE, .040, body)
cp.exhaust_mouth(2, (-PIPE[0], PIPE[1], PIPE[2]), .040, body)

# ---- cabin ----------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL, YF, YR, XI = .600, -1.085, 1.045, .862
it.poly([(-XI, YF, ZFL), (XI, YF, ZFL), (XI, YR, ZFL), (-XI, YR, ZFL)], "Interior", (0, 0, 1))
it.poly([(-.85, YF, ZFL), (.85, YF, ZFL), (.80, YF, 1.350), (-.80, YF, 1.350)], "Interior", (0, 1, 0))
it.poly([(-.85, YR, ZFL), (.85, YR, ZFL), (.80, YR, 1.470), (-.80, YR, 1.470)], "Interior", (0, -1, 0))
for s in (1, -1):
    a, b = sorted((s * XI, s * .905))
    it.poly([(a, -1.02, .572), (b, -1.02, .572), (b, 1.0, .572), (a, 1.0, .572)], "Trim", (0, 0, 1))
    it.poly([(s * XI, -1.02, .572), (s * XI, 1.0, .572), (s * XI, 1.0, ZFL), (s * XI, -1.02, ZFL)], "Trim", (s, 0, 0))
    a, b = sorted((s * .800, s * .868))
    it.rbox((a, .035, ZFL), (b, .125, 1.40), "Interior", .015, 1)                                             # the pillar between the doors
DX, DZ = .380, 1.292
cp.dashboard(it, -1.120, -.770, DZ, .800, .92, cluster_x=DX)
it.rbox((-.105, -.800, 1.040), (.105, -.765, 1.330), "Gloss", .008, 1)                                       # the upright screen
cp.steering_wheel(it, (DX, -.610, 1.225), tilt=24.0, r=.185, spokes=3, column=.22)
for s in (1, -1):
    cp.seat(it, s * DX, -.420, .985, w=.52, cushion=.50, back_h=.60, recline=18.0, bolster=.05)
    it.rbox((s * DX - .20, -.36, ZFL), (s * DX + .20, .02, .90), "Dash", .02, 1)
it.rbox((-.135, -.740, ZFL), (.135, .110, .985), "Dash", .03, 1)
cp.gear_lever(it, 0, -.560, .975, h=.10)
cp.seat(it, 0, .440, .985, w=1.44, cushion=.46, back_h=.56, recline=12.0, bench=True)
it.rbox((-.70, .50, ZFL), (.70, .88, .90), "Dash", .02, 1)
cp.rearview_mirror(it, (0, -.580, 1.760))
it.to_object("body_interior", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
half = [p for p in G[0] if p is not None]
for a0, a1 in ((AXF + AW, AXR - AW), (AXR + AW, 2.66)):
    pts = [p for p in half if a0 - .03 <= p.y <= a1 + .03 and p.x > .45]
    u_.grid([[(-p.x + .010, p.y, p.z + .010) for p in pts], [(p.x - .010, p.y, p.z + .010) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    u_.poly([(-XW, ax - AW - .02, .640), (XW, ax - AW - .02, .640), (XW, ax + AW + .02, .640), (-XW, ax + AW + .02, .640)], "Underbody", (0, 0, -1))
u_.poly([(-.62, -2.26, .640), (.62, -2.26, .640), (.62, -2.08, .640), (-.62, -2.08, .640)], "Underbody", (0, 0, -1))
for s in (1, -1):
    for y0, y1, z0, z1 in ((-2.20, -1.10, .50, .62), (-1.10, 1.10, .400, .510), (1.10, 1.30, .50, .64), (1.95, 2.60, .580, .690)):
        u_.box((s * .455 - .035, y0, z0), (s * .455 + .035, y1, z1), "Chassis")                                   # the frame, up over the axle
    u_.tube([(s * .455, 1.28, .56), (s * .455, 1.45, .665), (s * .455, 1.80, .665), (s * .455, 1.97, .62)], .045, "Chassis", 6)
    u_.cyl((s * .22, AXF, .420), (s * .70, AXF, WR), .026, "Chassis", 8)                                        # half shafts, arms, coil-overs
    u_.bar((s * .40, AXF + .22, .400), (s * .72, AXF, .325), .060, .035, "Chassis")
    u_.bar((s * .40, AXF - .22, .400), (s * .72, AXF, .325), .060, .035, "Chassis")
    u_.cyl((s * .60, AXF + .02, .340), (s * .545, AXF + .02, .760), .036, "Orange", 8)
    u_.cyl((s * .56, AXR - .10, .390), (s * .52, AXR - .02, .800), .034, "Orange", 8)
    u_.bar((s * .50, AXR, .360), (s * .44, AXR - .62, .430), .050, .040, "Chassis")
    u_.tube([(s * .30, 1.05, .470), (s * .30, 1.30, .62), (s * .30, 1.95, .62), (s * .52, 2.25, .600), (s * PIPE[0], 2.42, .588), (s * PIPE[0], 2.52, .588)], .030, "Exhaust", 7)
u_.rbox((-.280, -2.02, .350), (.280, -1.30, .640), "Chassis", .04, 1)
u_.rbox((-.170, -1.30, .400), (.170, -.35, .600), "Chassis", .04, 1)
u_.cyl((.05, -.35, .460), (.05, AXR - .10, WR), .035, "Chassis", 8)
u_.ball((.05, AXR, WR), .140, "Chassis", 10, 6)
u_.cyl((-.66, AXR, WR), (.66, AXR, WR), .045, "Chassis", 8)
u_.rbox((-.42, -.20, .350), (-.12, .80, .520), "Chassis", .04, 1)
u_.rbox((.14, .20, .390), (.42, 1.00, .520), "Exhaust", .05, 1)
u_.cyl((0, 2.35, .640), (0, 2.35, .850), .36, "Tire" if False else "Underbody", 16)                            # the spare
Part().geo(u_).build("body_under", body)

# ---- wheels: seventeen-inch, dark grey, six forked spokes; square shoulder blocks ----------------------------------------------
WW, RIM = .285, .2159
af = cw.flange_a(WW)


def _fork(g, el):
    """A spoke of two arms: one root at the hub, spread quickly to the elbow, then parallel out to the rim. path: (r, half spread, width, a)."""
    part = cw.Geo()
    for sg in (1, -1):
        rows = []
        for r, t, w, a in el["path"]:
            ring = [(-w / 2, -.024), (-w / 2, -.007), (-.30 * w, 0.0), (.30 * w, 0.0), (w / 2, -.007), (w / 2, -.024)]
            rows.append([part.bm.verts.new((a + da, sg * t + q, r)) for q, da in ring])
        fs = [part._face((a[j], a[(j + 1) % 6], b[(j + 1) % 6], b[j]), ("RimShade", "Rim", "Rim", "Rim", "RimShade", "RimShade")[j]) for a, b in zip(rows, rows[1:]) for j in range(6)]
        fs += [part._face(rows[0], "RimShade", False), part._face(rows[-1], "RimShade", False)]
        part.solid([f for f in fs if f])
    part.shade(30)
    for k in range(6):
        g.stamp(part, cw.Matrix.Rotation(math.radians(60 * k + 30), 4, 'X'))
    part.bm.free()


cw.FACE["fork"] = _fork
fork = dict(kind="fork", path=[(.060, .014, .030, af - .020), (.096, .024, .031, af - .015), (.138, .047, .029, af - .010), (RIM - .007, .053, .031, af - .010)])
wheel = dict(R=WR, W=WW, rim_R=RIM, N=30, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(blocks=.014, bulge=.006), valve=False,
             disc=dict(r=.166, a=af - .100, th=.026), caliper=dict(mat="BeamSteel"),
             face=[fork, dict(kind="ring", prof=[(af - .050, .030), (af - .022, .074), (af - .014, .070), (af - .012, .040)], mat="Rim", N=18),
                   dict(kind="cap", r=.041, a=af - .014, h=.012, mat="Rim", shape="flat"),
                   dict(kind="lugs", n=6, r=.0585, a=af - .016, mat="Chrome", size=.0095, h=.014, phase=60.0)])
cw.add_wheels(root, wheel, wheel, .855, .855, AXF, AXR)

DIAL = (DX, DZ + .022)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.45, panels=cp.PANELS4)
cg.save(OUT)
