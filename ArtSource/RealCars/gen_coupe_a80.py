"""
The straight-six coupe of 1993 ("coupe-a80"), built from nothing:

  blender -b --python gen_coupe_a80.py -- <out .blend>

coupe_a80_shell.py holds the outer skin: one grid of quads whose lines are the car's own part lines. Here the grid is divided
into parts along those lines. A part keeps the shading normals of the whole skin, so reflections run on across the gaps;
its edge is drawn in by half a gap and turned inward. The parts that come off are body_panel_* (ARABA_MODELI_TEKNIK.md 3):
bonnet, bumpers, head lamps, grille, doors, mirrors and the hatch with its window and the tall hoop wing. No badges.

What makes this car: the big lamps lying back into the wings with three rounds under one clear cover, the front bumper's three
openings that the paint falls into softly, four round lamps in a grey housing at each end of the tail, the scooped side before the
rear wheel, the hoop wing.

How the grid is cut, seated, checked and saved is cargrid.py's; here is only what is this car's own. Game-ready: one texture
(caratlas.py, coupe-a80.png beside the .blend) and ten materials. What is only seen once a part is gone is in body_inner_front and
body_inner_rear: the game draws them from the moment a part in front of them comes off.
"""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carparts as cp
import carwheels as cw
import carheadlamps as hl
import carskin as sk
import cargrid as cg
import carfit as fit
import coupe_a80_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from coupe_a80_shell import CI, RI, NX, NR, NC, SK, JS, IH, IG, CF, CG0, CG1, AXF, AXR, WR, ZC, RA

Geo = cp.Geo
NAME = "coupe-a80"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

# the tail lamp's four rounds, along the lamp from its outer end: place, colour
ROUNDS = [(.144, "amber"), (.390, "red"), (.628, "red"), (.852, "white")]
ROUND_R = (.098, .425)                                             # their radii as shares of the lamp's length and height
# the head lamp's rounds: x, height, radius (the reflector, the big projector, the small one)
EYES = [(.440, .627, .066), (.559, .634, .052), (.660, .641, .042)]


class Mine(Atlas):
    """The tail lamps' round lights in their smoked housing, the head lamps' pale fluted bowl, the six's black cam covers."""

    def _tail(self, s, t):
        """s 0 the lamp's outer end, 1 its inner end."""
        c = np.repeat((.100 + .022 * np.sin(s * np.pi * 2 * 90) + .035 * t)[..., None], 3, 2) * np.array((1.0, .99, .97))
        tone = dict(amber=(.80, .235, .010), red=(.60, .012, .014), white=(.62, .62, .58))
        for k, col in ROUNDS:
            x, y = (s - k) / ROUND_R[0], (t - .5) / ROUND_R[1]
            r = np.hypot(x, y)
            rib = .82 + .36 * (np.sin(s * np.pi * 2 * 74) > 0) * (r < .66)
            glow_ = np.exp(-(r / .42) ** 2)
            v = np.array(tone[col]) * (rib * (.62 + .75 * glow_))[..., None]
            if col == "red":                                     # a plain ring round a fluted middle
                v = self._mix(v, np.array(tone[col]) * .80, self._band(r, .64, .97, .03))
                v = self._mix(v, (.10, .004, .004), self._band(r, .62, .67, .03))
            c = self._mix(c, (.018, .018, .020), 1 - self._step(r, 1.10, .04))
            c = self._mix(c, v, 1 - self._step(r, 1.0, .03))
        return c

    def _lamp(self, s, t):
        """The bowl behind the clear cover: pale, finely fluted, darker toward its edge."""
        v = .58 + .13 * np.sin(s * np.pi * 2 * 60) + .10 * t
        edge = self._band(s, .02, .98, .04) * self._band(t, .06, .94, .12)
        return (v * (.55 + .45 * edge))[..., None] * np.array((1.0, .99, .95))

    def _corner(self, s, t):
        """The big round reflector: a bright bowl with upright flutes and the bulb's dark cap."""
        x, y = s * 2 - 1, t * 2 - 1
        r = np.hypot(x, y)
        v = .42 + .20 * np.sin(s * np.pi * 2 * 13) * (np.abs(y) < .55) + .22 * np.exp(-((r - .55) / .20) ** 2)
        c = np.repeat(v[..., None], 3, 2) * np.array((1.0, .99, .95))
        c = self._mix(c, (.16, .16, .16), 1 - self._step(r, .20, .05))
        return self._mix(c, (.75, .75, .72), 1 - self._step(r, .10, .05))

    def _cover(self, s, t):
        """Two dark cam covers with the coils' valley between them, from above: t runs along the engine."""
        c = np.repeat((.050 + .012 * self._band((t * 24) % 1, .2, .7, .2))[..., None], 3, 2)
        c = self._mix(c, (.018, .018, .019), self._band(s, .36, .64, .02))
        for k in range(6):
            d = np.maximum(np.abs(s - .5) / .10, np.abs(t - (.11 + .156 * k)) / .045)
            c = self._mix(c, (.105, .105, .110), 1 - self._step(d, 1.0, .08))
            c = self._mix(c, (.030, .030, .032), 1 - self._step(d, .55, .08))
        for x in (.05, .31, .69, .95):
            for k in range(7):
                d = np.hypot((s - x) * .5, t - (.04 + .153 * k))
                c = self._mix(c, (.42, .42, .43), 1 - self._step(d, .010, .006))
        d = np.hypot(s - .19, (t - .10) * 2)
        return self._mix(c, (.16, .16, .165), 1 - self._step(d, .085, .02))


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50),
             LensSmoke=((0.40, 0.36, 0.34), 0.0, 0.20), Caliper=((.30, .305, .31), 0.0, .5),
             Gloss=((0.010, 0.010, 0.011), 0.0, 0.15), Seat=((0.050, 0.050, 0.054), 0.0, 0.70))
hl.materials()
cp.mat("GlassTail", (.030, .032, .036), 0.0, .05, .10)             # the tail lamps' pane: clear and dark, the rounds stand behind it; of its own, so it cracks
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
R_LI, R_LW, R_MD, R_UP, R_LB, R_LT = (RI[k] for k in ("li", "lw", "md", "up", "lb", "lt"))
R_HA = R_LB + 2                                                    # between the tail lamps the hatch ends at this row
C_HA = CI["RC"] + 2                                                # and beside them at this column
skin.sharpen([G[R_LI][c] for c in range(NC)])                    # the creases
skin.sharpen([G[LAST][c] for c in range(CI["WB"], CI["B0"] + 1)])
skin.sharpen([G[LAST][c] for c in range(CI["RC"] + 1, NC)])       # the hatch's rear edge
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["B0"] + 1)])
for c in ("HR", "WB"):
    skin.sharpen(T[CI[c] - NX])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if r < R_LB and c < CI["A0"] or c < CI["F1"]:
            return "bumper_front"
        if c < NX:
            return "headlamp" + s
        if r < R_LB and c >= CI["SR"] or r < R_HA and c >= CI["R1"]:
            return "bumper_rear"
        if R_LB <= r < R_LT and CI["RC"] <= c < CI["R1"]:
            return "taillamp" + s
        if r >= R_LT and c >= C_HA or r >= R_HA and c >= CI["R1"]:
            return "boot"
        if CI["DF"] <= c < CI["DR"] and r >= R_LW:
            return "door" + s
        if CI["DR"] <= c < CI["B0"] and r < R_LB:
            return "skirt"
        return "body"
    if tag == "top":                                             # its rows are the ring's columns, its columns run out from the middle
        cc = r + NX
        if cc < CI["HR"]:
            return "bonnet"
        if CI["WB"] <= cc < CI["WT"] and c < NX - 1:
            return "glass_front"
        if CG0 <= cc < CG1 and c < IG:
            return "glass_rear"
        return "boot" if cc >= CF and c < IH else "body"
    if 1 <= r < SK - 2 and CI["GS"] <= c < CI["BF"]:
        return "doorglass" + s
    if 1 <= r < SK - 2 and CI["DR"] <= c < CI["B0"]:
        return "quarter" + s
    if CI["DF"] <= c < CI["DR"] and r < SK - 2:
        return "door" + s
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


def paint(fi):
    """Paint; the black lip and the sill's black foot, the belt's seal, the black between the side windows, the cowl."""
    _v, t, r, c, _s = F[fi]
    if t == "ring" and r < R_LI and c < CI["SR"]:                 # behind, the bumper is painted down to its edge
        return "Trim"
    if t == "top" and r + NX == CI["HR"]:
        return "Trim"
    if t == "side":
        if r == 0 and CI["DF"] <= c < CI["B0"] - 1:
            return "Trim"
        if 1 <= r < SK - 2 and (CI["BF"] <= c < CI["DR"] or CI["DF"] <= c < CI["GS"]):
            return "Trim"
    return "CarPaint"


def whole(v, fi):
    """A ring point laid flat, both sides of the car at once: arc length from the car's end (right side negative), height."""
    r, c, sx = AT[v]
    s = S.col_s(c, V[v].z)
    return sx * (s if c < NC / 2 else S.SMAX - s), V[v].z


def hit(at, way):
    """(point, outward normal) where a ray meets the skin."""
    p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 6.0)
    return p, (n if n.dot(Vector(way)) < 0 else -n)


def tagged(st, L, flat=False):
    """Which border vertex each point of an outline goes with, in order round it: (points, tags). flat: no triangle between them may fold over,
    for an outline with an arch or a long side that the nearest corner does not see."""
    D = np.linalg.norm(L[:, None] - st.P[None], axis=2)
    i0, j0 = np.unravel_index(int(np.argmin(D)), D.shape)
    L, D = np.roll(L, -i0, 0), np.roll(np.roll(D, -i0, 0), -j0, 1)
    D = np.concatenate([D, D[:, :1]], 1) ** 2
    cost, back = np.full(D.shape, 1e9), np.zeros(D.shape, int)
    cost[0, 0] = 0
    turn = 1 if sk.area2(L) > 0 else -1
    P = np.roll(st.P, -j0, 0)
    tri = lambda a, b, c: ((b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])) * turn

    def folds(k, j, i):
        """The cost of the triangles laid when the border goes from k to j while the outline goes from i-1 to i."""
        n = len(P)
        bad = sum(tri(P[m % n], P[(m + 1) % n], L[i - 1]) < 1e-7 for m in range(k, j - 1))
        if j == k:
            bad += tri(P[j % n], L[i], L[i - 1]) < 1e-7
        else:
            a, b = P[(j - 1) % n], P[j % n]
            bad += (tri(a, b, L[i]) < 1e-7) + (tri(a, L[i], L[i - 1]) < 1e-7)
        return float(bad)
    for i in range(1, len(L)):
        for j in range(D.shape[1]):
            way = cost[i - 1, :j + 1]
            if flat:
                way = way + np.array([folds(k, j, i) for k in range(j + 1)])
            k = int(np.argmin(way))
            cost[i, j], back[i, j] = way[k] + D[i, j], k
    j = int(np.argmin(cost[-1]))
    tags = [j]
    for i in range(len(L) - 1, 0, -1):
        j = back[i, j]
        tags.append(j)
    return L, [int(t + j0) for t in tags[::-1]]


def press(P, st, O, K, depth, turn=.005, steps=(0, .25, .5, .75, 1)):
    """The paint pressed in from the outline O down to K, which lies 'depth' (a number or f(q)) under the skin; O and K go point for point.
    It leaves the skin without an edge and turns in at K, so it reads as one sheet with the panel and not as a frame laid on it."""
    d = depth if callable(depth) else (lambda q: depth)
    rows = []
    for t in steps:
        rows.append([st.lift(o * (1 - t) + k * t, -d(k) * (t * t * (3 - 2 * t) if t < .9 else 1.0)) for o, k in zip(O, K)])
    n = len(O)
    nrm = [[r[1] for r in rows[0]]]
    for i in range(1, len(rows)):
        a, b = rows[i - 1], rows[min(i + 1, len(rows) - 1)]
        line = []
        for j in range(n):
            c = (rows[i][(j + 1) % n][0] - rows[i][j - 1][0]).cross(b[j][0] - a[j][0])
            c = c.normalized() if c.length > 1e-12 else rows[i][j][1]
            line.append(c if c.dot(rows[i][j][1]) > 0 else -c)
        nrm.append(line)
    ids = [[P.vert(p) for p, _n in r] for r in rows]
    for i in range(len(rows) - 1):
        for j in range(n):
            k = (j + 1) % n
            st.face(P, [ids[i][j], ids[i][k], ids[i + 1][k], ids[i + 1][j]], "CarPaint", [nrm[i][j], nrm[i][k], nrm[i + 1][k], nrm[i + 1][j]], True)
    if turn:
        st.ring(P, [(K, lambda q: -d(q)), (K, lambda q: -d(q) - turn)], "CarPaint")


def across(half, along_x):
    """A whole outline from its left half [(x, z, radius)...], begun at the middle's foot: (points, radii). along_x(x): the flat place."""
    left_ = [((along_x(x), z), r) for x, z, r in half]
    right = [((-a, z), r) for (a, z), r in left_ if a > 1e-6]
    pts = left_ + right[::-1]
    return [p for p, _r in pts], [r for _p, r in pts]


def behind(P, cells, d):
    """Openings closed from behind."""
    k = Part()
    for fi in cells:
        k.face([k.vert(V[v] - skin.CN[(fi, v)] * d) for v in reversed(F[fi][0])], "PanelCavity")
    fit.absorb(P, k.coarse(.3))


def box_in(st, Q, L, depth, floor="LampDark", n=10, rows=3, start=-.012):
    """Dark walls and a dark floor inside an opening."""
    LI = st.inset(L, .0015)
    st.ring(Q, [(LI, start), (LI, -depth)], "LampDark", smooth=False)
    st.ladder(Q, LI, n, rows, floor, lambda q, e, x, f: -depth, close=False, exact=True)
    return LI


def slab(st, Q, pts, radii, mat, top, foot, n=4, rows=2, smooth=False):
    """A solid piece on the skin or inside an opening: its face at level 'top' (a number or f(q)), its sides down to 'foot'."""
    L = np.array([(p.x, p.y) for p in sk.round_poly([Vector(p) for p in pts], radii, 3)])
    if sk.area2(L) < 0:
        L = L[::-1]
    t = top if callable(top) else (lambda q: top)
    st.ring(Q, [(L, foot), (L, lambda q: t(q) - .002), (st.inset(L, .002), t)], mat, smooth=smooth)
    st.ladder(Q, st.inset(L, .002), n, rows, mat, lambda q, e, x, f: t(q), close=False, exact=True)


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


def one_sheet(P):
    """The paint round an opening shares its vertices with the panel. Left apart they look the same until the first dent, when the game works the normals
    out again and each piece shades by itself. Only corners whose normals already agree are joined; a crease stays a crease."""
    seen, same = {}, {}
    for f, n, m, smooth in zip(P.f, P.n, P.mat, P.smooth):
        if m != "CarPaint" or not smooth or not n:
            continue
        for k, i in enumerate(f):
            if i not in same:
                near = seen.setdefault(tuple(round(c, 4) for c in P.v[i]), [])
                same[i] = next((o for o in near if o[1].dot(n[k]) > .9986), None)
                if same[i] is None:
                    same[i] = (i, n[k].copy())
                    near.append(same[i])
            j, nj = same[i]
            if nj.dot(n[k]) > .9986:
                f[k], n[k] = j, nj
    gone = []                                                    # corners that met: a face with the same point twice hangs Blender later on
    for i, f in enumerate(P.f):
        keep = [k for k in range(len(f)) if f[k] != f[k - 1]]
        if len(keep) < 3 or len({f[k] for k in keep}) < len(keep):
            gone.append(i)
        elif len(keep) < len(f):
            P.f[i] = [f[k] for k in keep]
            for lst in (P.n, P.tex):
                if lst[i]:
                    lst[i] = [lst[i][k] for k in keep]
    for i in reversed(gone):
        for lst in (P.f, P.n, P.mat, P.smooth, P.tex):
            del lst[i]


def cut_up(g):
    """Many-cornered faces into triangles, here and not in finish(): its even-handed way never ends on some of them."""
    ng = [f for f in g.bm.faces if len(f.verts) > 4]
    if ng:
        bmesh.ops.triangulate(g.bm, faces=ng, quad_method='FIXED', ngon_method='EAR_CLIP')
    return g


def rim(pts, radii, m=4, n=3):
    """A closed outline with every corner rounded; the same count of points whatever its shape, so two of them go point for point."""
    P, out = [np.array(p, float) for p in pts], []
    k = len(P)
    ends = []
    for i in range(k):
        a, b, c = P[i - 1], P[i], P[(i + 1) % k]
        u, w = (a - b) / np.linalg.norm(a - b), (c - b) / np.linalg.norm(c - b)
        d = min(radii[i], .48 * np.linalg.norm(a - b), .48 * np.linalg.norm(c - b))
        ends.append((b + u * d, b, b + w * d))
    for i in range(k):
        p, b, q = ends[i]
        out += [p * (1 - t) ** 2 + b * 2 * t * (1 - t) + q * t * t for t in (j / m for j in range(m + 1))]
        nxt = ends[(i + 1) % k][0]
        out += [q + (nxt - q) * j / n for j in range(1, n)]
    return np.array(out)


def pressed(P, st, outer, inner, depth, turn=.008, n=3, steps=(0, .25, .5, .75, 1)):
    """An opening the paint falls into: outer and inner: (points, radii) of the line where it leaves the skin and of the hole. Returns the hole."""
    O, K = rim(*outer, n=n), rim(*inner, n=n)
    if sk.area2(O) < 0:
        O, K = O[::-1], K[::-1]
    O2, tags = tagged(st, O, True)
    i = int(np.argmin(np.linalg.norm(O - O2[0], axis=1)))
    K = np.roll(K, -i, 0)
    st.opening(P, O2, tags, "CarPaint", depth=0)
    press(P, st, O2, K, depth, turn, steps)
    return K


def corners(st, L, tags, home):
    """The skin between a unit's cells and its rounded opening, shared out: home(flat place, how far it is from the cells' border) -> a part or None."""
    Q = Part()
    st.opening(Q, L, tags, "CarPaint", depth=.014)
    n = len(st.loop)
    flat = lambda p: st.flat_(p)
    for f, nn, m, sm_ in zip(Q.f, Q.n, Q.mat, Q.smooth):
        qs = [flat(Q.v[i]) for i in f]
        c = sum(qs) / len(qs)
        to = home(c, max(float(sk.dist_poly(q[None], st.P)[0]) for q in qs))
        if to is not None:
            to.face([to.vert(Q.v[i]) for i in f], m, nn, sm_)


def strip(part, run, w, d, look=None):
    """A dark band behind a gap no flange reaches: run = [(point, way across the gap)], half its width, how deep. Both sides of the car."""
    for sx in (1, -1):
        rows_ = []
        for i, (p, way) in enumerate(run):
            a, b = run[max(0, i - 1)][0], run[min(len(run) - 1, i + 1)][0]
            way = way.normalized()
            n = way.cross(b - a).normalized()
            n = n if n.dot(p - Vector((0, p.y * .9, .45))) > 0 else -n
            rows_.append([part.vert((sx * v.x, v.y, v.z)) for v in (p - way * w - n * d, p + way * w - n * d)])
        for a, b in zip(rows_, rows_[1:]):
            q = [a[0], a[1], b[1], b[0]]
            m = (part.v[q[1]] - part.v[q[0]]).cross(part.v[q[2]] - part.v[q[0]])
            c = part.v[q[0]]
            part.face(q if m.dot(c - Vector((0, c.y * .9, .45))) > 0 else q[::-1], "LampDark", None, False)


# ---- body -----------------------------------------------------------------------------------------------------------------
def body_back(fi):
    _v, t, r, c, _s = F[fi]
    if t == "ring" and not (CI["HR"] <= c < CI["B1"]):
        return "CarPaint"
    return "Interior"


def no_back(fi):
    _v, t, r, c, _s = F[fi]
    return t == "ring" and (CI["DF"] <= c < CI["DR"]) and r < 3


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
    skin.skin_part(B, ZONES["body"], paint, flange=.018, wall_mat="LampDark", back=body_back, skip_back=no_back, back_to=back_home)
# the skirt before the rear wheel, a piece of its own under the seam; in it the intake's mouth, where the scooped side comes out again
MOUTH = [fi for fi in ZONES["skirt"] if R_LW <= cell(fi)[0] < R_UP + 1 and CI["DR"] + 1 <= cell(fi)[1] <= CI["DR"] + 3]
with skin.holes(MOUTH):
    skin.skin_part(B, [fi for fi in ZONES["skirt"] if fi not in set(MOUTH)], paint, flange=.018, wall_mat="LampDark", back="Interior", back_to=lambda fi: _bc)


def intake(Q):
    st = seat(left(MOUTH), skin.on_plane((0, 1, 0), (0, 0, 1)))
    L = np.array([(.758 + (.040 if math.cos(a) > 0 else .027) * math.cos(a) * abs(math.cos(a)) ** -.25, .420 + .084 * math.sin(a)) for a in (2 * math.pi * (i + .5) / 22 for i in range(22))])
    L, tags = tagged(st, L if sk.area2(L) > 0 else L[::-1], True)
    st.opening(Q, L, tags, "CarPaint", depth=.010)
    IN = Vector((-.60, .80, 0))
    st.wall(Q, L, IN, [(.0, .006), (.004, .070)], "LampDark")
    st.ladder(Q, st.inset(L, .003), 3, 3, "LampDark", lambda q, e, x, f: .070, go=IN, close=False, exact=True)


twice(B, intake)
fit.absorb(B, _bc.coarse(.40))
fit.absorb(INF, _bf.coarse(.25))
fit.absorb(INR, _br.coarse(.25))

# what lies behind the gaps between two loose panels
top_at = lambda c, i: T[c - NX][i]
strip(B, [(G[LAST][c], G[LAST][c] - G[LAST - 1][c]) for c in range(0, CI["F1"] + 3)], .020, .020)                              # bonnet and nose
strip(B, [(G[R_HA][c], G[R_HA + 1][c] - G[R_HA - 1][c]) for c in range(CI["R1"], NC)], .018, .020)                      # hatch and rear bumper
strip(B, [(G[r][CI["DR"]], G[r][CI["DR"] + 1] - G[r][CI["DR"] - 1]) for r in range(R_LW, NR)], .024, .024)              # the door's rear edge
post = [W[r][CI["DR"] - CI["WB"]] for r in range(0, SK - 1)]
for sx in (1, -1):                                               # behind the gap between the door's window and the quarter window
    for look in (1, -1):
        rows_ = [[B.vert((sx * (p.x - i_ - .002 * (look < 0)), p.y + d, p.z)) for d, i_ in ((-.034, .015), (.003, .015), (.003, .0015))] for p in post]
        for a_, b_ in zip(rows_, rows_[1:]):
            for k_ in (0, 1):
                q = [a_[k_], a_[k_ + 1], b_[k_ + 1], b_[k_]]
                B.face(q if sx * look > 0 else q[::-1], "LampDark" if look > 0 else "Interior", None, False)

# ---- windscreen and quarter windows -----------------------------------------------------------------------------------------
glass = {}
foot, head = T[CI["WB"] - NX][0], T[CI["WT"] - NX][0]
P = Part()
row_ = [(p.x, p.dot((head - foot).normalized())) for p in T[CI["WB"] - NX]]
foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
skin.window(ZONES["glass_front"], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .050, lambda q: "Trim" if q[1] < foot_b(q[0]) + .03 else "CarPaint", .015, .0045, band=.026, n=8, rows=4)
glass["body_glass_front"] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = Vector((-.55, 0, .835)).normalized()                       # the side windows' tumblehome
QM = float(np.mean([V[v].dot(LEAN) for fi in left(ZONES["quarter_L"]) for v in F[fi][0]]))
Q, P = Part(), Part()
skin.window(left(ZONES["quarter_L"]), Q, P, skin.on_plane((0, 1, 0), LEAN), .003, lambda q: .012 if q[0] < .75 else .110 if q[1] > QM else .050, lambda q: "Trim" if q[0] < (.80 if q[1] > QM else .93) else "CarPaint", .015, .0036, band=.006, n=6, rows=3)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
glass["body_glass_quarter_L"] = (P, lambda p: (p.y, p.z))
glass["body_glass_quarter_R"] = (fit.mirror(Part, P), lambda p: (p.y, p.z))
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse")}

# ---- tail lamps: a grey housing under a clear dark pane, in it four rounds ----------------------------------------------------------
BED = .024                                                        # how far behind its pane the housing's floor lies
PANE, LID_HATCH, LID_BUMP = Part(), Part(), Part()


def tail_lamp(Q):
    st = seat(left(ZONES["taillamp_L"]), skin.on_plane((-1, 0, 0), (0, 0, 1)))                     # a runs from the outer end inward
    a0, a1 = st.P[:, 0].min(), st.P[:, 0].max()
    zm = .5 * (st.P[:, 1].min() + st.P[:, 1].max())
    am = .5 * (a0 + a1)
    L, tags = st.rounded(1e-5, lambda q: (.040 if q[1] > zm else .046) if q[0] < am else (.052 if q[1] > zm else .046))
    zh = G[R_HA][CI["R1"]].z
    st.flat_ = lambda p: np.array((-p.x, p.z))
    corners(st, L, tags, lambda q, d: Q if q[0] < am else LID_HATCH if q[1] > zh else LID_BUMP)
    st.bead(Q, L, .0045, .0012, "LampDark", sink=.012)
    N = st.inset(L, .0042)
    st.ring(Q, [(N, -.002), (st.inset(N, .004), -BED)], "LampBlack")
    # the pane is crowned from foot to head: a flat upright one only ever mirrors the road, this one takes the sky
    x0, x1 = N[:, 0].min(), N[:, 0].max()
    st.ladder(PANE, st.inset(N, .0002), 11, [0, .07, .18, .34, .5, .66, .82, .93, 1], "GlassTail",
              lambda q, e, x, f: -.0016 + .0075 * (1 - abs(2 * f - 1) ** 2.3) * sm(min(x - x0, x1 - x) / .035), exact=True)
    M = st.inset(N, .0036)
    m0, m1 = M[:, 0].min(), M[:, 0].max()
    lo, hi = M[:, 1].min(), M[:, 1].max()
    st.ladder(Q, M, 14, [0, .25, .5, .75, 1], "tail", lambda q, e, x, f: -BED, close=False, exact=True,
              face_uv=lambda qs: [ATLAS.uv("tail", min(1, max(0, (q[0] - m0) / (m1 - m0))), min(1, max(0, (q[1] - lo) / (hi - lo)))) for q in qs])
    g, lit = Geo(), dict(Brake=Geo(), TurnRear=Geo(), Reverse=Geo())
    for k, col in ROUNDS:                                        # each round's rim stands up from the floor, the lit shell lies in it
        q = np.array((lerp(m0, m1, k), .5 * (lo + hi)))
        c, n = st.lift(q, -BED)
        n = (n + Vector((0, 1.6, 0))).normalized()
        r = ROUND_R[1] * (hi - lo)
        g.lathe([(-.004, r + .0045), (.012, r + .0030), (.012, r + .0005), (.000, r - .0010)], ["LampBezel", "LampSilver", "LampBezel"], c, n, 20)
        lit[dict(amber="TurnRear", red="Brake", white="Reverse")[col]].dome(c + n * .0035, n, r - .002, .005, "LampShell", 18, 2)
    Q.geo(g)
    for nm, g_ in lit.items():
        RIGP[nm].geo(g_)


Q = Part()
tail_lamp(Q)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))

# ---- head lamps: the opening lying back into the wing; the unit itself is a panel of its own ------------------------------------------
LN = Vector((.40, -.60, .69)).normalized()                       # the way out of the lamp
HU = Vector((-LN.y, LN.x, 0)).normalized()
HW_ = LN.cross(HU) * (1 if LN.cross(HU).z > 0 else -1)
GO = Vector((-.22, .90, -.30)).normalized()                       # into it
LOOK = Vector((.10, -.94, .30)).normalized()                      # where its lights look
st = seat(left(ZONES["headlamp_L"]), skin.on_plane(HU, HW_))
hx0, hx1 = st.P[:, 0].min(), st.P[:, 0].max()


def lamp_corner(q):
    k = min(range(len(st.loop)), key=lambda i: float(np.linalg.norm(st.P[i] - q)))
    r, c, _s = AT[st.loop[k]]
    return {(True, True): .085, (True, False): .050, (False, True): .040, (False, False): .005}[(r > R_LB + 4, c < CI["F1"] + 3)]


HL, tags = st.rounded(.0022, lamp_corner, turn=20)
Q, H, L_, NOSE_FILL = Part(), Part(), Part(), Part()
hm = .5 * (hx0 + hx1)
zm_ = .5 * (st.P[:, 1].min() + st.P[:, 1].max())
st.flat_ = lambda p: np.array((p.dot(HU), p.dot(HW_)))
corners(st, HL, tags, lambda q, d: None if q[1] > zm_ and d < .0032 else Q if q[0] > hm else NOSE_FILL)      # along the bonnet's edge its gap stays open
st.wall(Q, HL, GO, [(-.004, .010), (.004, .115)], "LampDark")       # the pot the lamp stands in, there when the lamp is gone
st.ladder(Q, st.inset(HL, .004), 5, 2, "LampDark", lambda q, e, x, f: .115, go=GO)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
st.bead(H, st.inset(HL, .0008), .0085, .0022, "LampDark", sink=.008)
N = st.inset(HL, .0088)
st.wall(H, N, GO, [(.0, .003), (.004, .030), (.010, .084)], "LampSilver")
lens = lambda q, e, x, f, up=0.0: -.0010 + .0060 * sm(e / .045) + up
st.ladder(L_, st.inset(HL, .0080), 10, [0, .08, .28, .5, .72, .92, 1], "GlassLamp", lens, exact=True)
M = st.inset(HL, .0188)
st.ladder(H, M, 10, [0, .33, .66, 1], "lamp", lambda q, e, x, f: .080, go=GO, close=False, exact=True, uv=lambda a, f: ATLAS.uv("lamp", a, f))
k = len(H.f)                                                     # the housing from behind
st.ladder(H, st.inset(HL, .006), 5, 2, "PanelCavity", lambda q, e, x, f: .096, go=GO, close=False)
for i in range(k, len(H.f)):
    H.f[i].reverse()
bk = [H.vert(st.lift(q)[0] + GO * .010) for q in st.inset(HL, .003)]
b2 = [H.vert(st.lift(q)[0] + GO * .096) for q in st.inset(HL, .006)]
for i in range(len(bk)):
    j = (i + 1) % len(bk)
    st.face(H, [bk[j], bk[i], b2[i], b2[j]], "PanelCavity", None, False)
g, g2 = Geo(), Geo()
RIGHT = LOOK.cross(Vector((0, 0, 1))).normalized()
for n_eye, (x, z, r) in enumerate(EYES):
    p, _n = hit((x, -4, z), (0, 1, 0))
    big = n_eye == 0
    p = p + GO * (.050 if big else .050 if n_eye == 1 else .046)
    if big:                                                      # the reflector: a wide shallow bowl, its flutes drawn
        g.lathe([(-.030, r + .001), (.000, r + .001), (.0015, r - .0005), (-.010, r - .010)], ["LampSilver", "LampSilver", "LampSilver"], p, LOOK, 26)
        up = RIGHT.cross(LOOK).normalized()
        rr = r - .009
        ring_ = [(math.cos(a), math.sin(a)) for a in (2 * math.pi * i / 20 for i in range(20))]
        mid = H.vert(p - LOOK * .016)
        vs = [H.vert(p - LOOK * .010 + RIGHT * (a * rr) + up * (b * rr)) for a, b in ring_]
        for i in range(20):
            j = (i + 1) % 20
            uv = [ATLAS.uv("corner", .5, .5)] + [ATLAS.uv("corner", .5 + .5 * ring_[m][0], .5 + .5 * ring_[m][1]) for m in (i, j)]
            f_, n_ = [mid, vs[i], vs[j]], (H.v[vs[i]] - H.v[mid]).cross(H.v[vs[j]] - H.v[mid])
            if n_.dot(LOOK) < 0:
                f_, uv = [f_[0], f_[2], f_[1]], [uv[0], uv[2], uv[1]]
            H.face(f_, "Trim", None, True, uv)
    else:                                                        # a projector: bright ring, dark step, glass ball
        g.lathe([(-.040, r + .001), (.006, r + .001), (.009, r - .003), (.006, r - .007), (-.004, r - .008), (-.004, r - .013)], ["LampBezel", "LampSilver", "LampSilver", "LampBlack", "LampBlack"], p, LOOK, 24)
        g.dome(p - LOOK * .004, LOOK, r - .0125, .013, "LampLens", 20, 3)
    rs = r - .012 if not big else r * .62
    g2.dome(p + LOOK * (-.0010 if not big else -.004), LOOK, rs, .013 if not big else .006, "LampShell", 20, 3)
H.geo(g)
RIGP["Headlight"].geo(g2)

# ---- wheel arches: the skin's edge turned in, a liner, the inner wall ------------------------------------------------------------------
XW = .540
for ax, c0, cm, c1, row in S.ARCH:
    r1 = RI[row]
    edge = [G[r][c0] for r in range(0, r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
    for sx in (1, -1):
        e0 = [B.vert((sx * p.x, p.y, p.z)) for p in edge]
        e1 = [B.vert((sx * (p.x - .026), p.y, p.z)) for p in edge]
        e1b = [B.vert((sx * (p.x - .026), p.y, p.z)) for p in edge]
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
            I_.face([I_.vert(m[i_]) for i_ in reversed(q2)], "CarPaint" if ax < 0 else "Underbody")      # the liner's other side
        inner = [B.v[i] for i in e2]
        for a, b in zip(inner, inner[1:]):
            for flip, mt in ((False, "Underbody"), (True, "CarPaint" if ax < 0 else "Underbody")):
                I_ = B if not flip else INF if ax < 0 else INR
                tri = [I_.vert(a), I_.vert(b), I_.vert((sx * XW, ax, ZC - .06))]
                n = (I_.v[tri[1]] - I_.v[tri[0]]).cross(I_.v[tri[2]] - I_.v[tri[0]])
                if (n.x * sx < 0) != flip:
                    tri.reverse()
                I_.face(tri, mt, None, False)


# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ------------------------------------------------------
Z_BAY, X_BAY, Y_RAD, Y_FW = .270, .535, -1.960, -.735


def nose(x):
    """The nose's skin at x on the bumper's height."""
    return S.outline(S.s_nose(abs(x)))[1]


def tail(x):
    return S.outline(S.s_tail(abs(x)))[1]


hood = lambda y: S.bonnet(0.0, y)
g = Geo()
for sx in (1, -1):                                               # the bay's sides, strut towers
    rows = []
    for c in thin(range(NX, CI["HR"] + 1), 8):
        e = G[LAST][c]
        zt, y = e.z - .016, max(e.y, -1.780)
        rows.append([Vector((sx * x, y, z)) for x, z in ((e.x + .012, zt), (e.x - .035, zt - .006), (min(e.x - .05, X_BAY + .02), min(.690, zt - .045)), (X_BAY, Z_BAY))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
    zs = S.bonnet(.60, AXF) - .060
    g.cyl((sx * .600, AXF + .02, .66), (sx * .600, AXF + .02, zs), .090, "CarPaint", 10, r1=.078, caps=False)
    g.cyl((sx * .600, AXF + .02, zs - .004), (sx * .600, AXF + .02, zs + .004), .074, "BeamSteel", 10)
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-.750, -.37, 0, .37, .750)] for y, z in ((.05, .820), (0, .70), (0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, min(p.y + .05, -.74), .820)) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam0 = [Vector((s * p.x, p.y + .024, p.z - .012)) for s, p in [(-1, G[LAST][c]) for c in (3, 2)] + [(1, G[LAST][c]) for c in (0, 2, 3)]]
slam1 = [Vector((p.x * 1.05, Y_RAD, .640)) for p in slam0]
sheet(g, [slam0, slam1, [Vector((p.x, p.y, .600)) for p in slam1]], "CarPaint", (0, .5, 1))
for s in (1, -1):                                                # radiator frame, legs, crush cans
    g.box((s * .450, Y_RAD - .016, .215) if s > 0 else (-.540, Y_RAD - .016, .215), (.540, Y_RAD + .012, .530) if s > 0 else (-.450, Y_RAD + .012, .530), "CarPaint")
    lo, hi = sorted((s * .400, s * .490))
    g.box((lo, Y_RAD + .010, .375), (hi, -1.660, .485), "CarPaint")
    g.box((lo + .005, nose(.45) + .125, .414), (hi - .005, Y_RAD - .016, .496), "EngineMetal")
g.box((-.540, Y_RAD - .030, .200), (.540, Y_RAD + .020, .248), "Chassis")
fs = g.sweep([Vector((x, nose(x) + .120, .505)) for x in np.linspace(-.560, .560, 9)], [(.022, .040), (.004, .010), (.004, -.010), (.022, -.040), (-.018, -.040), (-.018, .040)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
g.box((-.640, -1.930, .300), (-.560, -1.800, .470), "Reservoir")
INF.geo(g)
for s in (1, -1):                                                # radiator from the front, the fans from the engine's side
    a, b = sorted((0.0, s * .450))
    picture(INF, "rad", [(a, Y_RAD, .250), (b, Y_RAD, .250), (b, Y_RAD, .600), (a, Y_RAD, .600)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .262), (a, Y_RAD + .045, .262), (a, Y_RAD + .045, .630), (b, Y_RAD + .045, .630)], s < 0)
g = Geo()
g.box((-.440, Y_RAD + .030, .615), (.440, Y_RAD + .050, .647), "EngineBlock")
# the engine: a straight six lengthways, two dark cam covers; its intake on the car's left, manifold and two turbos on the right
E0, E1 = -1.700, -.960
ze = min(hood(y) for y in np.linspace(E0, E1, 5)) - .055
g.box((-.125, E0, .300), (.125, E1, ze - .080), "EngineBlock")
g.rbox((-.140, E0 - .005, ze - .080), (.140, E1, ze - .003), "EngineCover", .012, 1)
g.box((-.110, E0 - .050, .320), (.110, E0 - .004, ze - .040), "EnginePlastic")
g.cyl((.0, E0 - .062, .420), (0, E0 - .048, .420), .070, "EngineMetal", 12)
g.rbox((.245, E0 + .05, ze - .150), (.335, E1 - .05, ze - .050), "EngineBright", .030, 2)
for k in range(6):
    y = E0 + .075 + .118 * k
    g.bar((.120, y, ze - .150), (.260, y, ze - .100), .040, .030, "EngineBlock")
    g.bar((-.120, y, ze - .130), (-.200, y, ze - .190), .036, .032, "EngineHeader")
g.box((-.245, E0 + .06, ze - .230), (-.190, E1 - .06, ze - .165), "EngineHeader")
for y in (-1.490, -1.240):
    g.cyl((-.300, y - .055, ze - .200), (-.300, y + .010, ze - .200), .066, "EngineBright", 12)
    g.cyl((-.300, y + .010, ze - .200), (-.300, y + .070, ze - .200), .058, "EngineHeader", 12)
g.tube([(-.300, -1.560, ze - .150), (-.300, -1.800, ze - .130), (.100, -1.850, ze - .120), (.290, -1.800, ze - .110), (.290, E0 + .06, ze - .100)], .032, "EngineBright", 8)
g.rbox((-.480, -1.880, .430), (-.340, -1.640, .640), "EnginePlastic", .02, 1)
g.box((.375, -1.050, .420), (.500, -.850, .640), "Battery")
g.cyl((.430, -1.600, .560), (.430, -1.600, .690), .050, "Reservoir", 10)
g.cyl((-.450, -.850, .600), (-.450, -.760, .600), .100, "EngineCover", 12)
g.tube([(.06, E0 - .04, ze - .050), (.18, Y_RAD + .06, ze - .110)], .022, "Hose", 6)
INF.geo(g)
picture(INF, "cover", [(-.138, E0, ze), (.138, E0, ze), (.138, E1 - .005, ze), (-.138, E1 - .005, ze)])

# ---- behind the rear bumper and under the hatch
Z_BOOT, XB, Y_B0, Y_B1 = .560, .520, 1.080, 1.985
it = Geo()                                                       # what the hatch's glass shows: the cabin's, for body_inner_rear is not drawn on a whole car
for sx in (1, -1):                                               # the hatch's frame on the body, down to the lamp, and the luggage floor's side
    rim_ = [top_at(c, IH) for c in thin(range(CF, CI["RC"] + 1), 9)] + [G[r][C_HA] for r in (R_LT + 3,)]
    rows = []
    for p in rim_:
        rows.append([Vector((sx * (p.x + .008), p.y - .002, p.z - .016)), Vector((sx * (p.x - .028), p.y - .010, p.z - .022)), Vector((sx * min(p.x - .034, .56), min(p.y - .030, Y_B1 - .01), p.z - .045))])
    sheet(it, [r[:2] for r in rows], "CarPaint", lambda c, sx=sx: Vector((-sx, .2, .5)), other="Interior")       # paint only under the hatch's edge
    sheet(it, [r[1:] for r in rows], "Interior", lambda c, sx=sx: Vector((-sx, .2, .5)), other="Interior")
    side_ = [r[2] for r in rows if r[2].y > Y_B0 - .12]
    ys = [max(Y_B0, min(Y_B1, p.y)) for p in side_[:-1]] + [Y_B1]
    sheet(it, [[p, Vector((sx * XB, y, .720)), Vector((sx * XB, y, Z_BOOT))] for p, y in zip(side_, ys)], "BootLiner", (-sx, 0, .3), other="Interior")
sill = [G[R_HA][c] for c in (CI["R1"], CI["R1"] + 2, CI["R0"])]
sill = [Vector((sill[0].x + .30, sill[0].y - .15, sill[0].z - .02)), Vector((sill[0].x - .012, sill[0].y - .065, sill[0].z - .02))] + [Vector((sill[0].x - .014, sill[0].y, sill[0].z))] + sill[1:]     # round behind the lamp
sill = sill + [Vector((-p.x, p.y, p.z)) for p in sill[-2::-1]]
sheet(it, [[p + Vector((0, -.004, -.010)) for p in sill], [Vector((p.x, min(p.y - .050, 2.04), p.z - .004)) for p in sill], [Vector((max(-XB, min(XB, p.x)), Y_B1 - .01, Z_BOOT)) for p in sill]], "BootLiner", (0, -1, .6), other="CarPaint")
it.box((-XB, Y_B0, Z_BOOT - .006), (XB, Y_B1, Z_BOOT), "BootLiner")
it.rbox((-.30, 1.30, Z_BOOT - .002), (.30, 1.86, Z_BOOT + .012), "Interior", .010, 1)
bg = Geo()


def tail_in(x, z):
    return Vector((x, tail(x) - .150, z))


sheet(bg, [[tail_in(x, z) for x in np.linspace(-.640, .640, 9)] for z in (.330, .755)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    e = tail_in(.640, .4)
    sheet(bg, [[Vector((s * .640, y, z)) for y in (e.y, AXR + RA + .02)] for z in (.330, .755)], "CarPaint", (s, 0, 0))
    lo, hi = sorted((s * .420, s * .520))
    bg.box((lo, tail(.5) - .152, .430), (hi, tail(.5) - .098, .540), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .078, .440)) for x in np.linspace(.580, -.580, 9)], [(.022, .045), (.004, .012), (.004, -.012), (.022, -.045), (-.018, -.045), (-.018, .045)], "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
INR.geo(bg)

# the fuel flap on the right: its gap, a thin dark line lying on the wing
flap = rim([(1.640, .690), (1.812, .690), (1.818, .832), (1.640, .836)], [.040] * 4, 5, 4)
mid_ = flap.mean(0)
gap_ = []
for q in flap:
    w_ = (q - mid_) / np.linalg.norm(q - mid_)
    gap_.append([B.vert(p_ + n_ * .0018) for p_, n_ in (hit((-4, *(q + w_ * d)), (1, 0, 0)) for d in (-.0018, .0018))])
for a, b in zip(gap_, gap_[1:] + gap_[:1]):
    f_ = [a[0], a[1], b[1], b[0]]
    if (B.v[f_[1]] - B.v[f_[0]]).cross(B.v[f_[2]] - B.v[f_[0]]).x > 0:
        f_.reverse()
    B.face(f_, "LampDark", None, False)

one_sheet(B)
body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, m_ in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m_(PANE).build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- bonnet -----------------------------------------------------------------------------------------------------------------
P = skin.panel(ZONES["bonnet"], paint, wall_mat="LampDark")
g = Geo()
for s in (1, -1):                                                # the washers' nozzles
    p, n = hit((s * .30, -.93, 3), (0, 0, -1))
    g.rbox(tuple(p - Vector((.011, .008, .002))), tuple(p + Vector((.011, .008, .005))), "Trim", .003, 1)
P.geo(g)
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# ---- front bumper with the nose: three openings the paint falls into, the turn signals in the outer two ----------------------------------------
ZF = ZONES["bumper_front"]
C_M = CI["F1"] + 2                                                # the middle opening's cells end here, the outer one's begin
mid_c = [fi for fi in ZF if R_LI + 1 <= cell(fi)[0] < R_UP and cell(fi)[1] < C_M]
side_c = [fi for fi in ZF if R_LI + 1 <= cell(fi)[0] < R_UP + 2 and C_M <= cell(fi)[1] < NX + 2]
hole = set(mid_c + side_c)
P, GR = Part(), Part()
with skin.holes(list(hole) + ZONES["headlamp_L"] + ZONES["headlamp_R"]):
    skin.skin_part(P, [fi for fi in ZF if fi not in hole], paint, back="PanelCavity", flange=.012, wall_mat="LampDark")
SN = S.s_nose
st = seat(mid_c, whole)
half = lambda pts: ([(SN(x), z) for x, z in pts] + [(-SN(x), z) for x, z in pts[::-1]])
Kmid = pressed(P, st, (half([(.412, .298), (.440, .458)]), [.050, .040, .040, .050]), (half([(.372, .3200), (.402, .4270)]), [.030, .014, .014, .030]), .030, .008, n=9)
box_in(st, P, Kmid, .080, n=14, start=lambda q: -.029)
# across it a low bar and the cooler behind: they are the grille panel
KG = st.inset(Kmid, .004)
x0, x1 = KG[:, 0].min(), KG[:, 0].max()
z0, z1 = KG[:, 1].min(), KG[:, 1].max()
st.ladder(GR, KG, 16, 3, "core", lambda q, e, x, f: -.070, close=False, exact=True, face_uv=lambda qs: [ATLAS.uv("core", (q[0] - x0) / (x1 - x0), (q[1] - z0) / (z1 - z0)) for q in qs])
for b, d_ in ((.80, -.056),):
    st.ladder(GR, KG, 14, [b - .055, b - .045, b + .045, b + .055], "Trim", lambda q, e, x, f, b=b, d_=d_: d_ if abs(f - b) < .05 else -.066, close=False, exact=True, smooth=False)


def outer(Q):
    st = seat(left(side_c), along_skin)
    O = [(.476, .294), (.660, .290), (.728, .385), (.722, .498), (.520, .503)]
    K = [(.560, .338), (.632, .336), (.686, .400), (.692, .4780), (.563, .4790)]
    f = lambda q: [(SN(x), z) for x, z in q]
    deep = lambda q: .018 + .028 * sm((SN(.700) - q[0]) / (SN(.700) - SN(.560)))      # flush outside, deep on the middle's side
    L = pressed(Q, st, (f(O), [.090, .070, .060, .034, .050]), (f(K), [.012, .050, .040, .012, .012]), deep, .006, n=3)
    box_in(st, Q, L, .078, n=5, start=lambda q: -deep(q) + .001)
    for b in (.12, .24, .36, .48):                               # its louvres
        st.ladder(Q, L, 5, [b - .030, b - .012, b + .012, b + .030], "Trim", lambda q, e, x, f, b=b: -.056 if abs(f - b) < .02 else -.070, close=False, exact=True, smooth=False)
    A = rim([(SN(.5655), .4300), (SN(.6885), .4300), (SN(.6885), .4755), (SN(.5655), .4760)], [.006, .010, .008, .006], 3, 3)
    A = A if sk.area2(A) > 0 else A[::-1]
    out_ = lambda q: -.012 - .55 * (deep(q) - .018)
    level = lambda q, e, x, f, up=0.0: out_(q) + .0065 * sm(e / .012) + up
    st.ring(Q, [(A, -.074), (A, out_)], "LampBlack", smooth=False)
    st.ladder(Q, A, 6, [0, .15, .5, .85, 1], "turn", level, exact=True, uv=lambda a, f: ATLAS.uv("turn", a, f))
    st.ladder(RIGP["TurnFront"], A, 6, [0, .15, .5, .85, 1], "LampShell", glow(level), exact=True)


twice(P, outer)
fit.absorb(P, NOSE_FILL)
fit.absorb(P, fit.mirror(Part, NOSE_FILL))
behind(P, list(hole), .080)
one_sheet(P)
P.build("body_panel_bumper_front", body)
GR.build("body_panel_grille", body)

# ---- rear bumper: the plate's wide shallow hollow --------------------------------------------------------------------------------------
ZR_ = ZONES["bumper_rear"]
ST_ = lambda x: S.SMAX - S.s_tail(x)
plate = [fi for fi in ZR_ if R_MD - 1 <= cell(fi)[0] < R_UP + 1 and cell(fi)[1] >= CI["RC"] + 3]
P = Part()
with skin.holes(plate + ZONES["taillamp_L"] + ZONES["taillamp_R"]):
    skin.skin_part(P, [fi for fi in ZR_ if fi not in set(plate)], paint, back="PanelCavity", wall_mat="LampDark", flange=.012)
st = seat(plate, whole)
half = lambda pts: ([(ST_(x), z) for x, z in pts] + [(-ST_(x), z) for x, z in pts[::-1]])
sunk = lambda q: lerp(.034, .016, sm((q[1] - .490) / .150))       # deepest over its foot: the ledge that runs up at both ends
K = pressed(P, st, (half([(.300, .4800), (.420, .5020), (.478, .6000), (.470, .7220)]), [.06, .06, .06, .035, .035, .06, .06, .06]),
            (half([(.285, .4960), (.352, .5140), (.372, .6000), (.366, .7100)]), [.05, .05, .05, .020, .020, .05, .05, .05]), sunk, 0, n=5, steps=(0, .2, .4, .6, .78, .92, 1))
flat_n = lambda q, e, x, f: -sunk(q) - .0008                    # its floor reaches a little under the pressed edge: no crack
k = len(P.f)
st.ladder(P, st.inset(K, -.004), 14, 6, "CarPaint", flat_n, close=False, exact=True)
behind(P, plate, .078)
yp = tail(0) - .018
g = Geo()
g.box((-.085, yp - .010, .7000), (.085, yp + .012, .7120), "Trim")        # the plate's lamp
P.geo(g)
fit.absorb(P, LID_BUMP)
fit.absorb(P, fit.mirror(Part, LID_BUMP))
one_sheet(P)
P.build("body_panel_bumper_rear", body)

# ---- the hatch: its skin, the window, the high brake lamp, the wiper; the hoop wing is a piece of its own ----------------------------------------
P, RG = Part(), Part()
with skin.holes(ZONES["taillamp_L"] + ZONES["taillamp_R"] + ZONES["glass_rear"]):
    skin.skin_part(P, ZONES["boot"], paint, back="PanelCavity", wall_mat="LampDark")
fit.absorb(P, LID_HATCH)
fit.absorb(P, fit.mirror(Part, LID_HATCH))
foot, head = top_at(CG1, 0), top_at(CG0, 0)
gw = (head - foot).normalized()
mid_b = .5 * (foot + head).dot(gw)
skin.window(ZONES["glass_rear"], P, RG, skin.on_plane((1, 0, 0), gw), .0045, lambda q: .075 if q[1] > mid_b else .120, "CarPaint", .0080, .0024, band=.034, n=10, rows=5)
g = Geo()
yb = 1.930
secs, edge_ = [], []
for x in np.linspace(-.165, .165, 9):                              # the high brake lamp, lying on the hatch
    p, n = hit((x, yb - .02 * (x / .165) ** 2, 3), (0, 0, -1))
    e_ = 1 if abs(x) < .16 else .35
    along_ = Vector((0, n.z, -n.y))                              # down the hatch
    secs.append([p - along_ * .015 - n * .002, p - along_ * .012 + n * .0065 * e_, p + along_ * .012 + n * .0065 * e_, p + along_ * .015 - n * .002])
    xo = Vector((x * .055, 0, 0))                                # its dark frame
    edge_.append([p + xo - along_ * .020 - n * .002, p + xo - along_ * .018 + n * .0025, p + xo + along_ * .018 + n * .0025, p + xo + along_ * .020 - n * .002])
g.grid(edge_, "Trim", (0, .3, 1))
g.grid(secs, "LensSmoke", (0, .3, 1))
P.geo(g)
lit = Geo()
lit.grid([[p + Vector((0, .0008, .0030)) for p in r[1:3]] for r in secs if r[0].x >= -1e-3], "LampShell", (0, .3, 1))
RIGP["Brake"].geo(lit)
g = Geo()                                                        # the wiper lies along the window's foot, on the right
pw, nw = hit((-.215, 1.775, 3), (0, 0, -1))
g.cyl(pw - nw * .006, pw + nw * .020, .016, "Trim", 10)
pts = []
for x, y in ((-.215, 1.775), (-.29, 1.735), (-.37, 1.680), (-.44, 1.610)):
    q, n = hit((x, y, 3), (0, 0, -1))
    pts.append(q + n * .016)
for a, b in zip(pts, pts[1:]):
    g.bar(a, b, .015, .008, "Trim", nw)
P.geo(g)
one_sheet(P)
P.build("body_panel_boot", body)
RG.build("body_panel_boot_glass", body, lambda p: (p.x, p.z * 1.4))

# the hoop: from a long foot on each side of the hatch up and back into one blade. x, its front edge (y, z), its rear edge (y, z), thickness
HOOP = [(.603, (1.625, .930), (1.966, .905), .046), (.616, (1.665, .962), (1.978, .945), .041), (.627, (1.735, 1.022), (2.006, 1.010), .036), (.622, (1.805, 1.088), (2.030, 1.082), .034),
        (.600, (1.862, 1.146), (2.058, 1.146), .032), (.553, (1.893, 1.186), (2.080, 1.192), .030), (.480, (1.907, 1.207), (2.095, 1.216), .027), (.360, (1.915, 1.219), (2.105, 1.230), .025),
        (.180, (1.920, 1.226), (2.112, 1.238), .024), (0, (1.922, 1.228), (2.114, 1.240), .024)]
ts = [0.0]
for a, b in zip(HOOP, HOOP[1:]):
    ts.append(ts[-1] + math.dist((a[0], *a[1]), (b[0], *b[1])))
cv = [cg.Spline(ts, [v[k] if k < 0 else (v[0], *v[1], *v[2], v[3])[k] for v in HOOP]) for k in range(6)]
fine = [t + (u - t) * i / 2 for t, u in zip(ts, ts[1:]) for i in range(2)] + ts[-1:]
HOOP = [(x, (a, b), (c, d_), t) for x, a, b, c, d_, t in ([f(t) for f in cv] for t in fine)]
line = [(s * x, a, b, t) for s, rows_ in ((1, HOOP), (-1, HOOP[-2::-1])) for x, a, b, t in rows_]
secs = []
for i, (x, a, b, t) in enumerate(line):
    p, q = Vector((x, *a)), Vector((x, *b))
    if i in (0, len(line) - 1):                                  # the feet stand a little in the hatch
        p.z, q.z = (hit((x, v.y, 3), (0, 0, -1))[0].z - .010 for v in (p, q))
    mids = [Vector((l[0], (l[1][0] + l[2][0]) / 2, (l[1][1] + l[2][1]) / 2)) for l in (line[max(0, i - 1)], line[min(len(line) - 1, i + 1)])]
    ch = q - p
    n = (mids[0] - mids[1]).cross(ch).normalized()
    if n.dot(Vector((x, 0, .35))) < 0:
        n = -n
    up_, dn_ = [(0, 0), (.06, .42), (.25, .62), (.60, .42), (1, .05)], [(1, -.10), (.70, -.26), (.30, -.38), (.05, -.30)]
    secs.append([p + ch * u + n * (t * k) for u, k in up_ + dn_])
g = Geo()
cents = [sum(s_, Vector()) / len(s_) for s_ in secs]
for a, b, ca, cb in zip(secs, secs[1:], cents, cents[1:]):
    g.grid([a + a[:1], b + b[:1]], "CarPaint", lambda c, m=(ca + cb) / 2: c - m)
bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts, dist=1e-5)
g.shade(50)
Part().geo(g).build("body_panel_boot_spoiler", body)

# ---- doors with their glass ---------------------------------------------------------------------------------------------------------
for s, sx in (("L", 1), ("R", -1)):
    P = Part()
    with skin.holes(ZONES["doorglass_" + s]):
        skin.skin_part(P, ZONES["door_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
    if s == "L":
        DQ, DG = Part(), Part()
        skin.window(ZONES["doorglass_L"], DQ, DG, skin.on_plane((0, 1, 0), LEAN), .003, .012, "Trim", .015, .0036, turn=16.0, n=10, rows=4)
        # the handle: an oval hollow with the pull across it, body colour
        st = seat([fi for fi in left(ZONES["door_L"]) if F[fi][1] == "ring" and cell(fi)[0] >= R_LB], along_skin)
        c0, cz = S.s_y(.485), .773
        O = fit.oval((c0, cz), .128, .0300, 24)
        st.ring(DQ, [(O, .0002), (st.inset(O, .0035), .0024), (st.inset(O, .0075), .0008)], "CarPaint")
        st.ladder(DQ, st.inset(O, .0070), 8, 3, "TrimGrey", lambda q, e, x, f: .0006, close=False, exact=True)
        BAR = rim([(c0 - .112, cz - .0125), (c0 + .080, cz - .0125), (c0 + .080, cz + .0130), (c0 - .112, cz + .0130)], [.012] * 4, 3, 3)
        out_ = lambda q: .0170 - .0110 * abs((q[0] - c0 + .016) / .096) ** 3
        st.ring(DQ, [(BAR, .0005), (BAR, lambda q: out_(q) - .004), (st.inset(BAR, .003), out_)], "CarPaint")
        st.ladder(DQ, st.inset(BAR, .003), 6, 2, "CarPaint", lambda q, e, x, f: out_(q), close=False, exact=True)
        LOCK = fit.oval((c0 + .100, cz), .0085, .0085, 10)
        st.ring(DQ, [(LOCK, .0005), (LOCK, .0035)], "BeamSteel")
        st.ladder(DQ, LOCK, 3, 2, "BeamSteel", lambda q, e, x, f: .0035, close=False, exact=True)
    fit.absorb(P, DQ if s == "L" else fit.mirror(Part, DQ))
    gl = DG if s == "L" else fit.mirror(Part, DG)
    g = Geo()                                                    # the door's card inside
    lo, hi = sorted((sx * .760, sx * .705))
    g.rbox((lo, -.50, .400), (hi, .48, .470), "Dash", .015, 1)
    lo, hi = sorted((sx * .775, sx * .745))
    g.box((lo, -.52, .470), (hi, .55, .700), "Seat")
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    gl.build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

# ---- head lamp units, the rig ----------------------------------------------------------------------------------------------------------
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))
d = Geo()
g = Geo()
YS, ZS = -.815, .735                                              # the amber repeater on the wing, between the wheel and the door
p, n = hit((3, YS, ZS), (-1, 0, 0))
tilt = Matrix(((n.x, 0, -n.z), (0, 1, 0), (n.z, 0, n.x)))
for sx, geo_, mat_, k, out_ in ((1, d, "LensAmber", 0, .0050), (-1, d, "LensAmber", 0, .0050), (1, g, "LampShell", .0012, .0080)):
    b = Geo()
    b.rbox((-.006, -.030 - k, -.0155 - k), (out_, .030 + k, .0155 + k), mat_, .005, 2)
    for v in b.bm.verts:
        q = tilt @ v.co + p
        v.co = Vector((sx * q.x, q.y, q.z))
    if sx < 0:
        for f in b.bm.faces:
            f.normal_flip()
    geo_.stamp(b)
    b.bm.free()
RIGP["TurnSide"].geo(g)
rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# ---- mirrors: a round body-coloured head on a foot in the window's corner ---------------------------------------------------------------------
g = Geo()
x0, x1, y0, y1, z0, z1 = .835, 1.005, -.475, -.365, .878, .992
m_ = Geo()
m_.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", .044, 3)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in m_.bm.verts:
    t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
    k = lerp(.55, 1.0, t ** .5)
    v.co.x, v.co.z = cx + (v.co.x - cx) * k, cz + (v.co.z - cz) * k * lerp(1.0, .90, (v.co.x - x0) / (x1 - x0))
    v.co.y += .20 * (v.co.x - x0)
m_.shade(60)
g.stamp(m_)
m_.bm.free()
out = [(p.x, p.y) for p in sk.round_poly([(x0 + .012, z0 + .012), (x1 - .012, z0 + .016), (x1 - .012, z1 - .016), (x0 + .012, z1 - .012)], [.034] * 4, 3)]
g.poly([(a, y1 + .0015 + .20 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
fs = g.sweep([Vector((.735, -.470, .868)), Vector((.790, -.455, .878)), Vector((.835, -.435, .900)), Vector((.870, -.425, .925))],
             [(.040 * math.cos(a), .017 * math.sin(a)) for a in (2 * math.pi * i / 10 for i in range(10))], "CarPaint", up=(0, 0, 1), scale=lambda i, t: ((1.25, 1.0, .9, .8)[i],) * 2)
g.shade(60, fs)
cp.side_pair(cut_up(g), "body_panel_mirror", body)

# ---- small parts on the body -------------------------------------------------------------------------------------------------------------
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.50, -.655), (.16, -.690), blade=.52)
cp.wiper(d, SG, (-.10, -.745), (-.44, -.665), blade=.48)
d.rbox((.300, 1.720, .215), (.640, 1.990, .325), "Chassis", .050, 2)
Part().geo(d).build("body_details", body)
TIP, TR = (.545, 2.200, .272), .046
d = Geo()                                                        # the tail pipe by itself: the garage changes it
cp.exhaust_tip(d, TIP, r=TR, length=.20, N=18)
Part().geo(d).build("body_exhaust", body)
cp.exhaust_mouth(1, TIP, TR, body)

# ---- cabin -----------------------------------------------------------------------------------------------------------------------------------
ZFL, XC = .215, .715
it.poly([(-XC, -.72, ZFL), (XC, -.72, ZFL), (XC, .80, ZFL), (.53, .80, ZFL), (.53, 1.08, ZFL), (-.53, 1.08, ZFL), (-.53, .80, ZFL), (-XC, .80, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * XC, y, ZFL) for y in (-.72, -.62)], [(s * .745, y, .85) for y in (-.72, -.62)]], "Interior", (-s, 0, 0))
    it.grid([[(s * XC, y, ZFL) for y in (-.62, 0, .66)], [(s * .770, y, .335) for y in (-.62, 0, .66)]], "Interior", (-s, 0, 0))
    low_ = [(XC, .62), (XC, .80), (.53, .80), (.53, 1.08)]
    it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .74) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
    it.poly([(s * .53, .80, .74), (s * .745, .80, .74), (s * .745, 1.08, .74), (s * .53, 1.08, .74)], "Interior", (0, 0, 1))
    it.grid([[(s * .745, y, .70) for y in (.62, .85, 1.08)], [(s * .730, y, z) for y, z in ((.62, .900), (.85, .912), (1.08, .920))]], "Interior", (-s, 0, 0))
    it.grid([[(s * .730, y, z) for y, z in ((.62, .900), (.85, .912), (1.08, .920))], [(s * .60, y, z) for y, z in ((.62, .930), (.85, .940), (1.08, .950))]], "Interior", (-s, 0, .5))
    it.rbox((s * .755, -.55, .315), (s * .810, .45, .335), "Trim", .006, 1)                                         # sill plate
it.poly([(-.53, 1.08, ZFL), (.53, 1.08, ZFL), (.53, 1.08, Z_BOOT + .002), (-.53, 1.08, Z_BOOT + .002)], "Interior", (0, -1, 0))
# the dash: low before the passenger, before the driver a hood over the dials, the middle turned toward the seat
CX = .355
prof = lambda y1, zt, zd: [(-.745, .40), (-.745, .800), (-.690, zt - .018), (y1 - .150, zt), (y1 - .040, zt - .012), (y1, zt - .055), (y1 - .015, zd), (y1 - .110, .40)]
stat = [(-.725, -.440, .862, .690), (-.350, -.430, .864, .690), (-.160, -.400, .866, .690), (-.080, -.340, .872, .640), (.060, -.395, .880, .640), (.150, -.440, .912, .700), (CX, -.455, .925, .720), (.560, -.440, .912, .700),
        (.640, -.430, .880, .690), (.725, -.430, .866, .690)]
rows = [[Vector((x, y, z)) for y, z in prof(y1, zt, zd)] for x, y1, zt, zd in stat]
it.shade(35, it.grid(rows, "Dash", lambda c: Vector((0, .5, 1)) if c.z > .80 else Vector((0, 1, 0))))
for x0_, x1_ in ((-.690, -.560), (.610, .700)):
    it.rbox((x0_, -.440, .775), (x1_, -.424, .825), "Trim", .006, 1)
it.rbox((-.075, -.375, .700), (.050, -.350, .820), "Trim", .008, 1)       # vents, radio and knobs in the turned middle
it.rbox((-.070, -.372, .610), (.045, -.346, .680), "TrimGrey", .006, 1)
cp.steering_wheel(it, (CX, -.300, .800), tilt=20.0, r=.178, spokes=4, column=.17)
for s in (1, -1):
    cp.seat(it, s * CX, -.10, .40, w=.50, cushion=.48, back_h=.60, recline=18.0, headrest=False, bolster=.055)
    a = math.radians(18)
    up = Vector((0, math.sin(a), math.cos(a)))
    it.slab(Vector((s * CX, .40, .37)) + up * .670, (1, 0, 0), up, (.115, .105, .045), "Seat", .035, 2)            # its head rest is one with it
cp.seat(it, 0.0, .70, .40, w=1.02, cushion=.36, back_h=.42, recline=26.0, bench=True, headrest=False)
it.rbox((-.095, -.42, ZFL), (.095, .46, .420), "Dash", .03)
it.rbox((-.080, .10, .418), (.080, .44, .470), "Dash", .02, 1)
cp.gear_lever(it, 0.0, -.12, .420, h=.11)
cp.rearview_mirror(it, (0.0, -.055, 1.140))
cut_up(it).to_object("body_interior", body)
P = Part()                                                       # the dials: revs in the middle, speed beside it
g = Geo()
yd = -.452
g.poly([(CX - .165, yd, .775), (CX + .165, yd, .775), (CX + .150, yd - .012, .890), (CX - .150, yd - .012, .890)], "Gloss", (0, 1, .1))
P.geo(g)
for nm, x, r in (("tacho", CX, .052), ("speedo", CX - .098, .043), ("speedo", CX + .098, .036)):
    z = .832
    picture(P, nm, [(x + r, yd + .002, z - r), (x - r, yd + .002, z - r), (x - r, yd - .006, z + r), (x + r, yd - .006, z + r)])
P.build("body_dials", body)

# ---- underside ------------------------------------------------------------------------------------------------------------------------------
u_ = Geo()
zu = .200
half = [G[0][c] for c in range(NC) if G[0][c] is not None]
for ax0, ax1 in ((-2.06, AXF - RA), (AXF + RA, AXR - RA), (AXR + RA, 1.98)):
    pts = [p for p in half if ax0 - .03 <= p.y <= ax1 + .012 and abs(p.x) > .60]
    pts.sort(key=lambda p: p.y)
    if len(pts) > 1:
        u_.grid([[(-p.x + .004, p.y, p.z + .010) for p in pts], [(p.x - .004, p.y, p.z + .010) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    u_.poly([(-XW, ax - RA, zu), (XW, ax - RA, zu), (XW, ax + RA, zu), (-XW, ax + RA, zu)], "Underbody", (0, 0, -1))
u_.rbox((-.15, -1.62, .120), (.15, -1.05, .190), "Chassis", .03)
u_.rbox((-.12, -1.05, .125), (.12, -.45, .185), "Chassis", .03)
u_.cyl((0, -.45, .152), (0, AXR - .12, .170), .034, "Chassis", 6)
u_.ball((0, AXR, .190), .080, "Chassis", 8, 4)
for s in (1, -1):
    u_.cyl((s * .08, AXR, .190), (s * .66, AXR, WR), .022, "Chassis", 8)
    u_.cyl((s * .45, AXR - .20, .185), (s * .65, AXR, WR - .10), .024, "Chassis", 8)
    u_.cyl((s * .42, AXF, .230), (s * .66, AXF, WR), .020, "Chassis", 8)
    u_.cyl((s * .42, AXF + .16, .185), (s * .65, AXF, WR - .10), .024, "Chassis", 8)
u_.tube([(-.20, -1.05, .160), (-.24, -.60, .164), (.22, .20, .164), (.22, .85, .164), (.40, 1.45, .215), (.48, 1.80, .240)], .034, "Exhaust", 6)
u_.tube([(.510, 1.98, .245), (.525, 2.08, .262)], .036, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: 17 inch, five broad spokes that flare into the rim, a round plate over the hub -----------------------------------------------------------


def star(g, el):
    """Spokes with a drawn width along their length and a rounded back; they run out into the rim's ring and the hub."""
    n, K, r0, r1 = el["n"], el["K"], el["r0"], el["r1"]
    prof = [(-.5, -.034), (-.47, -.012), (-.30, -.0025), (0, 0), (.30, -.0025), (.47, -.012), (.5, -.034)]
    part, rows = Geo(), []
    for i in range(K + 1):
        r = lerp(r0, r1, i / K)
        w = el["w"](r)
        ang = lambda t: t * w / r if r > .15 else math.asin(max(-1, min(1, t * w / r)))
        rows.append([Vector((el["a"](r) + d, r * math.sin(ang(t)), r * math.cos(ang(t)))) for t, d in prof])
    part.grid(rows, "Rim", (1, 0, 0))
    part.shade(50)
    for k in range(n):
        g.stamp(part, Matrix.Rotation(2 * math.pi * k / n, 4, 'X'))
    part.bm.free()


cw.FACE["star"] = star
WW, RIM = .240, .216
af = cw.flange_a(WW)
face_a = lambda r: af - .020 + .010 * sm((r - .05) / .12)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.006), valve=False, barrel_drop=.022, lip=.010,
             disc=dict(r=.157, a=af - .085, th=.024), caliper=dict(mat="Caliper", span=34.0, depth=.065, inner=.020, outer=.035),
             face=[dict(kind="star", n=5, K=12, r0=.040, r1=.194, a=face_a, w=lambda r: .084 + .110 * max(0, (r - .118) / .076) ** 2),
                   dict(kind="ring", prof=[(af - .004, .210), (af - .006, .204), (face_a(.2) - .002, .190), (face_a(.2) - .010, .186), (af - .050, .187)], mat="Rim", N=40),
                   dict(kind="ring", prof=[(af - .060, .070), (af - .024, .068), (af - .018, .060), (af - .018, .0)], mat="Rim", N=20),
                   dict(kind="cap", r=.046, a=af - .018, h=.006, mat="Rim", shape="flat", N=24),
                   dict(kind="lugs", n=5, r=.029, a=af - .0122, mat="LampDark", size=.0075, h=.0016, phase=126.0)])
cw.add_wheels(root, wheel, wheel, .760, .7625, AXF, AXR)

cg.finish(root, rig, NAME, OUT, (WR, WW, RIM))
cg.save(OUT)
