"""
The front-engined V8 coupe of 2018 ("gt-v8"), built from nothing:

  blender -b --python gen_gt_v8.py -- <out .blend>

gt_v8_shell.py holds the outer skin: one grid of quads whose lines are the car's own part lines. Here the grid is divided into parts
along those lines. A part keeps the shading normals of the whole skin, so reflections run on across the gaps; its edge is drawn in by half
a gap and turned inward. The parts that come off are body_panel_* (ARABA_MODELI_TEKNIK.md 3): the clamshell bonnet, bumpers, head
lamps, grille, doors, mirrors and the hatch with its window. No badges.

What makes this car: the wide low mouth in its black frame, small lamps lying in the corners, the clamshell's seam running from the lamp over
the wheel to the gill, the black gill that goes on as a hollow in the door, the thin red line under the upturned tail that drops into
the wings, the black lower part with a round pipe in each hollow.

How the grid is cut, seated, checked and saved is cargrid.py's; here is only what is this car's own. Game-ready: one texture
(caratlas.py, gt-v8.png beside the .blend). What is only seen once a part is gone is in body_inner_front and body_inner_rear: the game
draws them from the moment a part in front of them comes off.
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
import gt_v8_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from gt_v8_shell import CI, RI, NX, NR, NC, SK, JS, IH, IG, CF, CG0, CG1, AXF, AXR, WR, ZC, RA

Geo = cp.Geo
NAME = "gt-v8"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
# along the tail lamp from its outer end (0) to the car's middle (1): where the hatch's gap crosses it, and where the thin middle strip begins
S_GAP, S_MID = (1 - (S.SMAX - S.s_tail(x)) / (S.SMAX - S.s_y(1.735)) for x in (.575, .335))


class Mine(Atlas):
    """The tail lamp's red lines, the head lamp's black floor, the V8's black cover between its air boxes, dark mesh."""

    def _tail(self, s, t):
        c = np.array((.115, .006, .008)) * (.80 + .25 * self._prisms(s * 14, t, 6))[..., None]
        rows = self._band((t * 4) % 1, .10, .30, .06) * self._band(s, .05, S_GAP, .01)
        c = self._mix(c, (.030, .002, .003), rows * .7)
        line = self._band(t, .50, .74, .03) * self._band(s, .10, S_GAP - .012, .006) + self._band(t, .47, .78, .03) * self._band(s, S_GAP + .012, S_MID - .008, .006) + self._band(t, .34, .72, .03) * self._band(s, S_MID + .008, 1.1, .004)
        c = self._mix(c, (.92, .040, .026), line)
        core = self._band(t, .57, .67, .03) * self._band(s, .10, S_MID - .008, .006) + self._band(t, .46, .60, .03) * self._band(s, S_MID + .008, 1.1, .004)
        c = self._mix(c, (1.0, .17, .11), core * .8)
        c = self._mix(c, np.array((.16, .15, .15)), self._band(t, .14, .32, .02) * self._band(s, .30, S_GAP - .03, .004))
        c = self._mix(c, np.array((.20, .055, .010)), self._band(t, .14, .32, .02) * self._band(s, .14, .28, .004))
        for k in (S_GAP, S_MID):
            c = self._mix(c, (.004, .003, .003), self._band(s, k - .0035, k + .0035, .001))
        return c

    def _lamp(self, s, t):
        c = np.full(s.shape + (3,), .012)
        return self._mix(c, (.055, .057, .062), self._band((s * 46) % 1, .2, .6, .2) * self._band(t, .80, .97, .02))

    def _mesh(self, s, t):
        return super()._mesh(s, t) * .42

    def _cover(self, s, t):
        """The engine from above: ribbed intake in the middle, the banks' covers beside it; t runs along the car."""
        c = np.repeat((.030 + .010 * self._band((t * 30) % 1, .2, .7, .2))[..., None], 3, 2)
        c = self._mix(c, (.075, .076, .080), self._band(s, .30, .70, .015) * self._band(t, .06, .94, .02) * (.6 + .4 * self._band((s * 20) % 1, .25, .75, .1)))
        for k in range(4):
            for x in (.13, .87):
                d = np.maximum(np.abs(s - x) / .075, np.abs(t - (.16 + .22 * k)) / .050)
                c = self._mix(c, (.090, .090, .095), 1 - self._step(d, 1.0, .08))
                c = self._mix(c, (.020, .020, .021), 1 - self._step(d, .6, .08))
        return c


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), LensSmoke=((0.30, 0.03, 0.03), 0.0, 0.20), Caliper=((.055, .056, .060), 0.0, .4),
             Gloss=((0.010, 0.010, 0.011), 0.0, 0.15), Seat=((0.050, 0.050, 0.054), 0.0, 0.70), Titan=((.105, .105, .110), 0.0, .35))
hl.materials()
cp.mat("GlassTail", (.060, .008, .010), 0.0, .05, .16)             # the tail lamps' pane: the lines stand behind it; of its own, so it cracks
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
R_LI, R_LW, R_MD, R_UP, R_PN, R_PL, R_LB, R_LT = (RI[k] for k in ("li", "lw", "md", "up", "pn", "pl", "lb", "lt"))
C_HA = CI["RC"] + 3                                                # beside the tail lamp's middle the hatch ends at this column
skin.sharpen([G[R_LI][c] for c in range(NC)])                    # the creases
skin.sharpen([G[LAST][c] for c in range(CI["WB"], CI["QT"] + 1)])
skin.sharpen([G[LAST][c] for c in range(CI["RC"], NC)])           # the tail's upturned edge
skin.sharpen([G[R_LW][c] for c in range(CI["DF"] + 1, CI["B0"])])   # the sill's upper edge
skin.sharpen([G[R_PN][c] for c in range(CI["LT"] + 1, NC)])        # the crest across the tail
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["QT"] + 1)])
for c in ("HR", "WB"):
    skin.sharpen(T[CI[c] - NX])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if r < R_LB and c < CI["A0"] or c < CI["F1"]:
            return "bumper_front"
        if r >= R_LB and c < NX:
            return "headlamp" + s
        if r >= R_LB and c < CI["DF"]:
            return "bonnet"
        if R_PL <= r < R_LB and c >= CI["R1"]:
            return "boot"
        if r < R_LB and c >= CI["B1"]:
            return "bumper_rear"
        if R_LB <= r < R_LT and c >= CI["LT"]:
            return "taillamp"
        if r >= R_LT and c >= C_HA:
            return "boot"
        if R_UP <= r < R_LB and CI["GT"] <= c < CI["DF"]:
            return "gill" + s
        if CI["DF"] <= c < CI["DR"] and r >= R_LI:
            return "door" + s
        return "body"
    if tag == "top":                                             # its rows are the ring's columns, its columns run out from the middle
        cc = r + NX
        if cc < CI["HR"]:
            return "bonnet"
        if CI["WB"] <= cc < CI["WT"] and c < IH:
            return "glass_front"
        if CG0 <= cc < CG1 and c < IG:
            return "glass_rear"
        return "boot" if cc >= CF and c < IH else "body"
    if 1 <= r < SK - 2 and CI["GS"] <= c < CI["BF"]:
        return "doorglass" + s
    if 1 <= r < SK - 2 and CI["DR"] <= c < CI["QG"]:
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
    """Paint; the black lip and the sill's black foot, the belt's seal, the black between and behind the side windows, the cowl, the black roof."""
    _v, t, r, c, _s = F[fi]
    if t == "ring" and r < R_LI:
        return "Trim"
    if t == "top":
        if r + NX == CI["HR"]:
            return "Trim"
        if CI["WT"] <= r + NX < CF and c < IH:
            return "Gloss"
    if t == "side":
        if r == 0 and CI["DF"] <= c < CI["QT"]:
            return "Trim"
        if 1 <= r < SK - 2 and (CI["BF"] <= c < CI["DR"] or CI["DF"] <= c < CI["GS"] or c >= CI["QG"]):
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


def fin(g, x, prof, mat="Gloss", half=.005):
    """An upright plate at x; prof: its outline [(y, z)...]."""
    n = len(prof)
    mid = Vector((0, sum(p[0] for p in prof) / n, sum(p[1] for p in prof) / n))
    for s in (1, -1):
        g.poly([(x + s * half, y, z) for y, z in prof], mat, (s, 0, 0))
    for (y0, z0), (y1, z1) in zip(prof, prof[1:] + prof[:1]):
        g.poly([(x - half, y0, z0), (x + half, y0, z0), (x + half, y1, z1), (x - half, y1, z1)], mat, Vector((0, (y0 + y1) / 2, (z0 + z1) / 2)) - mid)


def diffuser(g, half, top, foot, fins, fin_out, wide=0.0, rows=9, mat="Trim", fin_half=.005):
    """A plate falling forward from its upper edge to its foot, with upright fins. top, foot: (z, metres out of the tail); wide: how much wider its foot is."""
    (z1, o1), (z0, o0) = top, foot
    xs = list(np.linspace(-half, half, rows))
    y = lambda x, o: tail(x) + o
    edge = lambda x: .012 * (abs(x) / half) ** 2
    w = lambda x: x * (1 + wide / half)
    face = [[(x, y(x, o1), z1 - .012) for x in xs], [(w(x), y(w(x), o0), z0 + edge(x)) for x in xs]]
    g.grid([[(x * .97, y(x, o1 - .050), z1) for x in xs], [(x, y(x, o1 - .003), z1) for x in xs], face[0]], mat, (0, 1, 1), smooth=False)
    g.grid(face, mat, (0, 1, -.2), smooth=False)
    g.grid([face[1], [(w(x), y(w(x), o0 - .10), z0 + edge(x) + .02) for x in xs]], "LampDark", (0, 0, -1), smooth=False)
    for s in (1, -1):
        x, e = s * half, -1 if s > 0 else 0
        g.poly([(x * .97, y(x, o1 - .050), z1), (x, y(x, o1 - .003), z1), face[0][e], face[1][e], (w(x), y(w(x), o0 - .10), z0 + .032)], mat, (s, 0, 0))
    for x in fins:
        fin(g, x, [(y(x, o1 - .02), z1 - .002), (y(x, o1 + fin_out * .5), z1 - .010), (y(x, o0 + fin_out + .010), z0 - .008), (y(x, o0 - .05), z0 - .008)], mat, fin_half)


def flowing(st, L, hold=None):
    """An outline's corners cut once more, so a lamp's edge runs in a curve and not from vertex to vertex; hold(q): left as it is there."""
    out = []
    for a, b in zip(L, np.roll(L, -1, 0)):
        if hold and (hold(a) or hold(b)):
            out.append(a)
        elif np.linalg.norm(b - a) > .012:
            out += [a * .75 + b * .25, a * .25 + b * .75]
        else:
            out.append((a + b) / 2)
    return tagged(st, np.array(out))


def window(zone_, frame, pane_, flat, d, radii, mat, width, height, band, turn=24.0, n=10, rows=4):
    """Skin.window() with a glossy black band round the pane, as this car's windows have it."""
    st = seat(zone_, flat)
    L, tags = st.rounded(d, radii, turn)
    st.opening(frame, L, tags, mat, inside="Interior")
    st.bead(frame, L, width, height, "LampDark")
    st.ring(frame, [(st.inset(L, width - .002), -.0012), (st.inset(L, width + band), -.0010)], "Gloss")
    st.ladder(pane_, st.inset(L, width - .005 + band), n, rows, "Glass", lambda q, e, x, f: -.0016, exact=True)
    return st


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
OPEN = [fi for z in ("glass_front", "quarter_L", "quarter_R", "taillamp", "headlamp_L", "headlamp_R", "gill_L", "gill_R") for fi in ZONES[z]]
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
fit.absorb(B, _bc.coarse(.40))
fit.absorb(INF, _bf.coarse(.25))
fit.absorb(INR, _br.coarse(.25))


def gill(Q):
    """The black gill behind the front wheel: under the clamshell's seam, up to the door; its floor falls away toward the wheel."""
    st = seat(left(ZONES["gill_L"]), along_skin)
    y_ = S.s_y
    top_ = [(S.col_s(c, G[R_LB][c].z), G[R_LB][c].z - .0032) for c in range(CI["DF"] - 1, CI["GT"], -1)]
    zd = G[R_LB][CI["DF"]].z - .0034
    door = lambda z: S.col_s(CI["DF"], z) - .0042
    pts = [(y_(-.893), .6890), (y_(-.880), .6620), (y_(-.836), .6080), (y_(-.780), .5690), (y_(-.722), .5450), (y_(-.662), .5330), (door(.5290), .5290), (door(.63), .63), (door(zd), zd)] + top_
    rad = [.004, .03, .05, .05, .05, .05, .006, 0, .004] + [0] * len(top_)
    L = np.array([(p.x, p.y) for p in sk.round_poly([Vector(p) for p in pts], rad, 3)])
    L, tags = tagged(st, L if sk.area2(L) > 0 else L[::-1], True)
    st.opening(Q, L, tags, "CarPaint", depth=.012)
    a0, a1 = L[:, 0].min(), L[:, 0].max()
    deep = lambda q: -.005 - .030 * (1 - sm((q[0] - a0) / (a1 - a0) / .62))
    LI = st.inset(L, .0012)
    st.ring(Q, [(LI, -.003), (LI, lambda q: deep(q) - .001)], "LampDark", smooth=False)
    st.ladder(Q, LI, 8, 5, "Gloss", lambda q, e, x, f: deep(q), close=False, exact=True)


twice(B, gill)

# what lies behind the gaps between two loose panels
top_at = lambda c, i: T[c - NX][i]
strip(B, [(G[LAST][c], G[LAST][c] - G[LAST - 1][c]) for c in range(0, CI["F1"] + 1)], .020, .020)                              # bonnet and nose
strip(B, [(G[R_LB][c], G[R_LB + 1][c] - G[R_LB - 1][c]) for c in range(NX, CI["A0"] + 1)], .018, .018)                        # bonnet and bumper beside the wheel
strip(B, [(G[R_PL][c], G[R_PL + 1][c] - G[R_PL - 1][c]) for c in range(CI["R1"], NC)], .014, .020)                      # hatch and rear bumper
strip(B, [(G[r][CI["DR"]], G[r][CI["DR"] + 1] - G[r][CI["DR"] - 1]) for r in range(R_LI, NR)], .024, .024)              # the door's rear edge
strip(B, [(G[r][CI["DF"]], G[r][CI["DF"] + 1] - G[r][CI["DF"] - 1]) for r in range(R_LI, NR)], .022, .030)              # and its front edge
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
head_b = T[CI["WT"] - NX][IH].dot((head - foot).normalized())
window(ZONES["glass_front"], B, P, skin.on_plane((1, 0, 0), head - foot), .003, lambda q: .012 if q[1] > head_b - .05 else .040, lambda q: "Trim" if q[1] < foot_b(q[0]) + .03 else "Gloss", .010, .0030, band=.024, n=8, rows=5)
glass["body_glass_front"] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = Vector((-.44, 0, .90)).normalized()                       # the side windows' tumblehome
Q, P = Part(), Part()
skin.window(left(ZONES["quarter_L"]), Q, P, skin.on_plane((0, 1, 0), LEAN), .003, lambda q: .010 if q[0] < .88 else .020, "Trim", .010, .0030, band=.004, n=5, rows=3)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
glass["body_glass_quarter_L"] = (P, lambda p: (p.y, p.z))
glass["body_glass_quarter_R"] = (fit.mirror(Part, P), lambda p: (p.y, p.z))
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse")}

# ---- tail lamp: one thin piece from wing to wing under the upturned tail, a red line in it ------------------------------------------------
BED = .012                                                        # how far behind its pane the coloured floor lies
PANES = {1: Part(), -1: Part()}


def tail_lamp(Q):
    st = seat(ZONES["taillamp"], whole)
    L, tags = st.rounded(1e-5, lambda q: .011)
    L, tags = flowing(st, L)
    st.opening(Q, L, tags, "CarPaint", depth=.012)
    st.bead(Q, L, .0030, .0010, "LampDark")
    N = st.inset(L, .0040)
    st.ring(Q, [(st.inset(L, .0028), .0002), (N, .0002), (st.inset(N, .0010), -BED - .004)], "LampDark")
    x1 = N[:, 0].max()
    s_of = lambda x: 1 - abs(x) / x1                              # 0 the outer end, 1 the middle
    cuts = [0.0]
    for sx, P_ in PANES.items():
        st.ladder(P_, st.inset(N, .0004), 22, [0, .12, .36, .64, .88, 1], "GlassTail", stops=cuts, keep=lambda x, f, sx=sx: x * sx > 0,
                  level=lambda q, e, x, f: -.0010 + .0045 * (1 - abs(2 * f - 1) ** 2.3) * sm((x1 - abs(x)) / .05), exact=True)
    st.ladder(Q, st.inset(N, .0004), 26, 2, "tail", lambda q, e, x, f: -BED, stops=cuts, exact=True, uv=lambda a, f: ATLAS.uv("tail", s_of((2 * a - 1) * x1), f))

    def ribbon(P_, s0, s1, f0, f1, n):
        rows = []
        for s in np.linspace(s0, s1, n + 1):
            x = max(1e-5, min((1 - s) * x1, x1 - .002))
            lo, hi = st.span(N, x)
            rows.append([st.lift(np.array((x, lerp(lo, hi, f))), -BED + .0030) for f in (f0, (f0 + f1) / 2, f1)])
        for a, b in zip(rows, rows[1:]):
            for j in (0, 1):
                q = [P_.vert(p[0]) for p in (a[j], a[j + 1], b[j + 1], b[j])]
                nn = (P_.v[q[1]] - P_.v[q[0]]).cross(P_.v[q[2]] - P_.v[q[0]])
                P_.face(q if nn.dot(a[1][1]) > 0 else q[::-1], "LampShell")
    ribbon(RIGP["Brake"], .10, S_GAP - .012, .48, .76, 10)
    ribbon(RIGP["Brake"], S_GAP + .012, S_MID - .008, .45, .80, 8)
    ribbon(RIGP["Brake"], S_MID + .008, 1.0, .32, .74, 7)
    ribbon(RIGP["TurnRear"], .14, .28, .12, .34, 4)
    ribbon(RIGP["Reverse"], .30, S_GAP - .03, .12, .34, 4)


tail_lamp(B)

# ---- head lamps: small and dark, lying in the corner under the bonnet's edge; the unit itself is a panel of its own ---------------------------
_n = sum((skin.CN[(fi, v)] for fi in left(ZONES["headlamp_L"]) for v in F[fi][0]), Vector()).normalized()
LN = _n                                                          # the way out of the lamp
HU = Vector((-LN.y, LN.x, 0)).normalized()
HW_ = LN.cross(HU) * (1 if LN.cross(HU).z > 0 else -1)
GO = Vector((-.24, .92, -.30)).normalized()                       # into it
LOOK = Vector((.08, -.97, .20)).normalized()                      # where its lights look
st = seat(left(ZONES["headlamp_L"]), skin.on_plane(HU, HW_))


def lamp_corner(q):
    k = min(range(len(st.loop)), key=lambda i: float(np.linalg.norm(st.P[i] - q)))
    r, c, _s = AT[st.loop[k]]
    return {(True, True): .010, (True, False): .034, (False, True): .003, (False, False): .010}[(c < CI["F1"] + 3, r > R_LB + 4)]


HL, tags = st.rounded(.0022, lamp_corner, turn=20)
HL, tags = flowing(st, HL, lambda q: q[0] > HL[:, 0].max() - .02 or q[0] < HL[:, 0].min() + .02 and q[1] > HL[:, 1].mean())
H, L_, NOSE_FILL = Part(), Part(), Part()
up_edge = lambda q: st.span(HL, min(max(q[0], HL[:, 0].min() + 1e-4), HL[:, 0].max() - 1e-4))
st.flat_ = lambda p: np.array((p.dot(HU), p.dot(HW_)))
_front = [fi for fi in ZONES["bumper_front"]]
with skin.holes(ZONES["headlamp_L"] + ZONES["headlamp_R"]):       # the filled corner ends where the bumper itself does, drawn in along the bonnet's gap
    _pull = skin.shrink(_front, .0036)[0]
st.V = {v: _pull[v][0] if v in _pull else V[v] for v in st.n}
corners(st, HL, tags, lambda q, d: None if q[1] > sum(up_edge(q)) / 2 and d < .0032 and q[0] > HL[:, 0].min() + .010 else NOSE_FILL)      # along the bonnet's edge its gap stays open
st.V = V
Q = Part()
st.wall(Q, HL, GO, [(-.004, .010), (.004, .100)], "LampDark")       # the pot the lamp stands in, there when the lamp is gone
st.ladder(Q, st.inset(HL, .004), 5, 2, "LampDark", lambda q, e, x, f: .100, go=GO)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
st.bead(H, st.inset(HL, .0006), .0052, .0014, "LampDark", sink=.008)
N = st.inset(HL, .0054)
st.wall(H, N, GO, [(.0, .003), (.003, .030), (.008, .072)], "LampBlack")
lens = lambda q, e, x, f, up=0.0: -.0010 + .0040 * sm(e / .035) + up
st.ladder(L_, st.inset(HL, .0048), 12, [0, .08, .28, .5, .72, .92, 1], "GlassLamp", lens, exact=True)
M = st.inset(HL, .0130)
st.ladder(H, M, 10, [0, .33, .66, 1], "lamp", lambda q, e, x, f: .070, go=GO, close=False, exact=True, uv=lambda a, f: ATLAS.uv("lamp", a, f))
k = len(H.f)                                                     # the housing from behind
st.ladder(H, st.inset(HL, .006), 5, 2, "PanelCavity", lambda q, e, x, f: .084, go=GO, close=False)
for i in range(k, len(H.f)):
    H.f[i].reverse()
bk = [H.vert(st.lift(q)[0] + GO * .010) for q in st.inset(HL, .003)]
b2 = [H.vert(st.lift(q)[0] + GO * .084) for q in st.inset(HL, .006)]
for i in range(len(bk)):
    j = (i + 1) % len(bk)
    st.face(H, [bk[j], bk[i], b2[i], b2[j]], "PanelCavity", None, False)
n0, n1 = N[:, 0].min(), N[:, 0].max()


def inside(a, f, d):
    """A place in the lamp: a 0 its inner end .. 1 its tip, f 0 its lower edge .. 1 its upper, d behind the skin."""
    x = n0 + (n1 - n0) * a
    lo, hi = st.span(N, x)
    return st.lift(np.array((x, lerp(lo, hi, f))))[0] + GO * d


def ribbon(P_, way, w, mat, d, n=7, out=0.0):
    """A flat strip in the lamp along [(a, f)...], w: half its width as a share of the lamp's height there."""
    rows = [[inside(a, f + k * w, d - out) for k in (-1, 0, 1)] for a, f in way]
    for p, q in zip(rows, rows[1:]):
        for j in (0, 1):
            f_ = [p[j], p[j + 1], q[j + 1], q[j]]
            nn = (f_[1] - f_[0]).cross(f_[2] - f_[0])
            P_.face([P_.vert(v) for v in (f_ if nn.dot(GO) < 0 else f_[::-1])], mat)


g, g2 = Geo(), Geo()
RIGHT = LOOK.cross(Vector((0, 0, 1))).normalized()
UP = RIGHT.cross(LOOK).normalized()
EYE = inside(.560, .52, .022)                                     # the round projector and, nearer the grille, four small lenses in one plate
FOUR = inside(.270, .52, .022)
for c_, hw, hh in ((EYE, .043, .021), (FOUR, .037, .022)):       # their plates: a wide one and an upright one make a cross
    g.slab(c_ - LOOK * .012, RIGHT, UP, (hw * 1.12, hh * .62, .010), "LampBezel", .004, 1)
    g.slab(c_ - LOOK * .013, RIGHT, UP, (hw * .66, hh, .010), "LampBezel", .004, 1)
r = .0205
g.lathe([(-.010, r + .002), (.006, r + .002), (.009, r - .001), (.004, r - .003), (.002, r - .004)], ["LampSilver", "LampSilver", "LampSilver", "LampBlack"], EYE, LOOK, 20)
g.dome(EYE + LOOK * .002, LOOK, r - .0035, .010, "LampLens", 18, 3)
g2.dome(EYE + LOOK * .0045, LOOK, r - .0030, .010, "LampShell", 18, 3)
for a_ in (1, -1):
    for b_ in (1, -1):
        p = FOUR + RIGHT * (a_ * .0140) + UP * (b_ * .0112)
        g.lathe([(-.006, .0108), (.0015, .0108), (.0015, .0092)], ["LampSilver", "LampBlack"], p, LOOK, 12)
        g.dome(p, LOOK, .0094, .005, "LampLens", 12, 2)
        g2.dome(p + LOOK * .002, LOOK, .0094, .005, "LampShell", 12, 2)
H.geo(g)
RIGP["Headlight"].geo(g2)
for i in range(6):                                               # the outer end: white ribs, the upper ones wink, the lower ones burn by day
    f = .16 + .136 * i
    a0 = .700 + .045 * abs(i / 5 - .15)
    way = [(lerp(a0, .945, t), f) for t in (0, .33, .67, 1)]
    ribbon(H, way, .038, "LampGuide", .016)
    ribbon(RIGP["TurnFront" if i > 2 else "Headlight"], way, .042, "LampShell", .016, out=.003)
rows = [[inside(a, f, .024) for f in (.03, .5, .97)] for a in (.690, .78, .88, .975)]      # and the grey floor they stand on
for p, q in zip(rows, rows[1:]):
    for j in (0, 1):
        f_ = [p[j], p[j + 1], q[j + 1], q[j]]
        H.face([H.vert(v) for v in (f_ if (f_[1] - f_[0]).cross(f_[2] - f_[0]).dot(GO) < 0 else f_[::-1])], "LampBezel")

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
Z_BAY, X_BAY, Y_RAD, Y_FW = .270, .535, -1.990, -.700


def nose(x):
    """The nose's skin at x on the bumper's height."""
    return S.outline(S.s_nose(abs(x)))[1]


def tail(x):
    return S.outline(S.s_tail(abs(x)))[1]


hood = lambda y: S.bonnet(0.0, y)
g = Geo()
for sx in (1, -1):                                               # the bay's sides from the clamshell's seam inward over the wheel, strut towers
    rows = []
    for c in thin(range(NX, CI["DF"] + 1), 10):
        e = G[R_LB][c]
        y = max(e.y, -1.800)
        under = lambda x, z: min(z, S.bonnet(min(x, .80), max(y, -1.74)) - lerp(.075, .030, sm((y + 1.75) / .35)))
        rows.append([Vector((sx * x, y, z)) for x, z in ((e.x - .016, e.z - .020), (e.x - .070, under(e.x - .06, max(e.z, .768))), (X_BAY + .02, under(X_BAY, .780)), (X_BAY, Z_BAY))])
    sheet(g, rows, "EnginePlastic", lambda c, sx=sx: Vector((-sx * .4, 0, 1)), other="Underbody")
    zs = S.bonnet(.58, AXF) - .045
    g.cyl((sx * .590, AXF + .02, .66), (sx * .590, AXF + .02, zs), .085, "EnginePlastic", 10, r1=.074, caps=False)
    g.cyl((sx * .590, AXF + .02, zs - .004), (sx * .590, AXF + .02, zs + .004), .070, "BeamSteel", 10)
    g.bar((sx * .570, AXF + .02, zs + .004), (sx * .085, -.800, .872), .045, .014, "BeamSteel")          # the brace over the engine
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-.760, -.37, 0, .37, .760)] for y, z in ((.05, .845), (0, .72), (0, Z_BAY))], "EnginePlastic", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, min(p.y + .05, -.71), .845)) for s, p in hr]], "EnginePlastic", (0, -.3, 1))
slam0 = [Vector((s * p.x, p.y + .024, p.z - .012)) for s, p in [(-1, G[LAST][c]) for c in (5, 3)] + [(1, G[LAST][c]) for c in (0, 3, 5)]]
slam1 = [Vector((p.x * 1.05, Y_RAD + .01, .650)) for p in slam0]
sheet(g, [slam0, slam1, [Vector((p.x, p.y, .600)) for p in slam1]], "EnginePlastic", (0, .5, 1))
for s in (1, -1):                                                # radiator frame, legs, crush cans
    g.box((s * .450, Y_RAD - .016, .215) if s > 0 else (-.540, Y_RAD - .016, .215), (.540, Y_RAD + .012, .530) if s > 0 else (-.450, Y_RAD + .012, .530), "Chassis")
    lo, hi = sorted((s * .400, s * .490))
    g.box((lo, Y_RAD + .010, .375), (hi, -1.700, .485), "BeamSteel")
    g.box((lo + .005, nose(.45) + .125, .414), (hi - .005, Y_RAD - .016, .496), "EngineMetal")
g.box((-.540, Y_RAD - .030, .200), (.540, Y_RAD + .020, .248), "Chassis")
fs = g.sweep([Vector((x, nose(x) + .130, .455)) for x in np.linspace(-.560, .560, 9)], [(.022, .040), (.004, .010), (.004, -.010), (.022, -.040), (-.018, -.040), (-.018, .040)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
INF.geo(g)
for s in (1, -1):                                                # radiator from the front, the fans from the engine's side
    a, b = sorted((0.0, s * .450))
    picture(INF, "rad", [(a, Y_RAD, .250), (b, Y_RAD, .250), (b, Y_RAD, .600), (a, Y_RAD, .600)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .262), (a, Y_RAD + .045, .262), (a, Y_RAD + .045, .610), (b, Y_RAD + .045, .610)], s < 0)
g = Geo()
# the engine: a V8 set back behind the axle, its turbos between the banks under a bright shield; two black air boxes ahead of it
E0, E1 = -1.500, -.830
ze = min(hood(y) for y in np.linspace(E0, E1, 5)) - .075
g.box((-.150, E0 + .02, .280), (.150, E1, ze - .140), "EngineBlock")
for s in (1, -1):
    g.bar((s * .185, E0 + .04, ze - .105), (s * .185, E1, ze - .105), .130, .110, "EngineCover", (s * .55, 0, 1), .012)
    g.box((min(s * .200, s * .300), E0 + .08, ze - .260), (max(s * .200, s * .300), E1 - .04, ze - .190), "EngineHeader")
    lo, hi = sorted((s * .070, s * .430))
    g.rbox((lo, -1.940, .500), (hi, -1.620, hood(-1.92) - .062), "EnginePlastic", .025, 1)
    g.tube([(s * .33, -1.640, .640), (s * .35, -1.540, .690), (s * .30, -1.440, .700), (s * .20, -1.400, .690)], .046, "Hose", 8)
    g.cyl((s * .085, -1.140, ze - .060), (s * .085, -1.000, ze - .060), .062, "EngineHeader", 10)
g.rbox((-.180, E0, ze - .100), (.180, -1.160, ze - .003), "EngineCover", .014, 1)
g.rbox((-.150, -1.150, ze - .060), (.150, E1 + .03, ze + .012), "EngineBright", .030, 2)
g.box((-.120, E0 - .040, .320), (.120, E0 + .02, ze - .120), "EnginePlastic")
g.box((.385, -.980, .420), (.500, -.800, .660), "Battery")
g.cyl((-.440, -.880, .560), (-.440, -.880, .760), .055, "Reservoir", 10)
g.cyl((.430, -1.560, .520), (.430, -1.560, .650), .045, "Reservoir", 10)
INF.geo(g)
picture(INF, "cover", [(-.178, E0 + .004, ze), (.178, E0 + .004, ze), (.178, -1.164, ze), (-.178, -1.164, ze)])

# ---- behind the rear bumper and under the hatch
Z_BOOT, XB, Y_B0, Y_B1 = .600, .500, 1.120, 1.985
it = Geo()                                                       # what the hatch's glass shows: the cabin's, for body_inner_rear is not drawn on a whole car
for sx in (1, -1):                                               # the hatch's frame on the body, down to the lamp, and the luggage floor's side
    rim_ = [top_at(c, IH) for c in thin(range(CF, CI["RC"]), 10)] + [G[R_LT + 1][C_HA] + Vector((0, -.050, -.020))]
    rows = []
    for p in rim_:
        rows.append([Vector((sx * (p.x + .008), p.y - .002, p.z - .016)), Vector((sx * (p.x - .028), p.y - .010, p.z - .022)), Vector((sx * min(p.x - .034, .54), min(p.y - .030, Y_B1 - .01), p.z - .045))])
    sheet(it, [r[:2] for r in rows], "CarPaint", lambda c, sx=sx: Vector((-sx, .2, .5)), other="Interior")       # paint only under the hatch's edge
    sheet(it, [r[1:] for r in rows], "Interior", lambda c, sx=sx: Vector((-sx, .2, .5)), other="Interior")
    side_ = [r[2] for r in rows if r[2].y > Y_B0 - .12]
    ys = [max(Y_B0, min(Y_B1, p.y)) for p in side_[:-1]] + [Y_B1]
    sheet(it, [[p, Vector((sx * XB, y, .740)), Vector((sx * XB, y, Z_BOOT))] for p, y in zip(side_, ys)], "BootLiner", (-sx, 0, .3), other="Interior")
sill = [G[R_PL][c] for c in (CI["R1"], CI["R1"] + 2, CI["R0"])]
sill = [Vector((sill[0].x + .10, sill[0].y - .10, sill[0].z - .02)), Vector((sill[0].x - .012, sill[0].y - .030, sill[0].z - .02))] + sill[1:]
sill = sill + [Vector((-p.x, p.y, p.z)) for p in sill[-2::-1]]
sheet(it, [[p + Vector((0, -.012, -.010)) for p in sill], [Vector((p.x, min(p.y - .060, 2.06), p.z - .004)) for p in sill], [Vector((max(-XB, min(XB, p.x)), Y_B1 - .01, Z_BOOT)) for p in sill]], "BootLiner", (0, -1, .6), other="CarPaint")
it.box((-XB, Y_B0, Z_BOOT - .006), (XB, Y_B1, Z_BOOT), "BootLiner")
bg = Geo()


def tail_in(x, z):
    return Vector((x, tail(x) - .160, z))


sheet(bg, [[tail_in(x, z) for x in np.linspace(-.640, .640, 9)] for z in (.330, .770)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    e = tail_in(.640, .4)
    sheet(bg, [[Vector((s * .640, y, z)) for y in (e.y, AXR + RA + .02)] for z in (.330, .770)], "CarPaint", (s, 0, 0))
    lo, hi = sorted((s * .420, s * .520))
    bg.box((lo, tail(.5) - .162, .520), (hi, tail(.5) - .108, .620), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .092, .610)) for x in np.linspace(.560, -.560, 9)], [(.022, .040), (.004, .012), (.004, -.012), (.022, -.040), (-.018, -.040), (-.018, .040)], "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
INR.geo(bg)

# the round fuel flap on the right hip: its gap, a thin dark line lying on the wing
gap_ = []
for a in np.linspace(0, 2 * math.pi, 28, False):
    gap_.append([B.vert(p_ + n_ * .0014) for p_, n_ in (hit((-.700 + (.074 + d) * math.cos(a), 1.440 + (.080 + d) * math.sin(a), 3), (0, 0, -1)) for d in (-.0016, .0016))])
for a, b in zip(gap_, gap_[1:] + gap_[:1]):
    f_ = [a[0], a[1], b[1], b[0]]
    if (B.v[f_[1]] - B.v[f_[0]]).cross(B.v[f_[2]] - B.v[f_[0]]).z < 0:
        f_.reverse()
    B.face(f_, "LampDark", None, False)

one_sheet(B)
body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, sx in (("L", 1), ("R", -1)):
    PANES[sx].build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- bonnet: the whole clamshell down to its seam ------------------------------------------------------------------------------------------
P = skin.panel(ZONES["bonnet"], paint, wall_mat="LampDark")
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# ---- front bumper with the nose: one wide low mouth ----------------------------------------------------------------------------------------
ZF = ZONES["bumper_front"]
SN = S.s_nose
mouth = [fi for fi in ZF if R_LI <= cell(fi)[0] < R_UP and cell(fi)[1] < CI["F2"] + 2]
P, GR = Part(), Part()
with skin.holes(mouth + ZONES["headlamp_L"] + ZONES["headlamp_R"]):
    skin.skin_part(P, [fi for fi in ZF if fi not in set(mouth)], paint, back="PanelCavity", flange=.012, wall_mat="LampDark")
MOUTH = [(0, .2260, 0), (.500, .2260, 0), (.728, .2300, .012), (.716, .2860, .05), (.654, .3720, .06), (.537, .4180, .08), (.420, .4580, .07), (.330, .5130, .040), (0, .5180, 0)]      # the frame's outer edge, left half: x, height, radius
MESH = [(0, .2420, 0), (.500, .2420, 0), (.652, .2440, .010), (.636, .2850, .03), (.588, .3400, .05), (.505, .3780, .07), (.388, .4240, .06), (.306, .4850, .030), (0, .4950, 0)]       # the mesh's edge


def small_mesh(qs, k=.62):
    """Atlas.mesh_uv with finer cells."""
    return ATLAS.mesh_uv([(q[0] / k, q[1] / k) for q in qs])


st = seat(mouth, whole)
O, K = (rim(*across(h, SN), n=3) for h in (MOUTH, MESH))
if sk.area2(O) < 0:
    O, K = O[::-1], K[::-1]
O2, tags = tagged(st, O, True)
K = np.roll(K, -int(np.argmin(np.linalg.norm(O - O2[0], axis=1))), 0)
st.opening(P, O2, tags, lambda q: "CarPaint" if q[1] > .232 or abs(q[0]) > SN(.715) else "Trim", depth=.012)
mix = lambda t: O2 * (1 - t) + K * t
brow = lambda q: sm((q[1] - .25) / .10)                           # the frame stands out over the mouth and runs level into the lip
side_ = lambda q: 1 - sm((abs(q[0]) - .30) / .25)
st.ring(GR, [(st.inset(O2, .0015), -.012), (st.inset(O2, .0015), lambda q: .0030 * brow(q)), (mix(.18), lambda q: .0075 * brow(q)), (mix(.72), lambda q: .0045 * brow(q)), (K, lambda q: -.010), (K, -.040)], "Gloss")
st.ladder(GR, K, 24, 6, "LampMesh", lambda q, e, x, f: -.030, close=False, exact=True, face_uv=small_mesh)
kx0, kx1, kz0, kz1 = K[:, 0].min(), K[:, 0].max(), K[:, 1].min(), K[:, 1].max()
st.ladder(GR, st.inset(K, -.002), 14, 2, "core", lambda q, e, x, f: -.070, close=False, exact=True, face_uv=lambda qs: [ATLAS.uv("core", min(1, max(0, (q[0] - kx0) / (kx1 - kx0))), min(1, max(0, (q[1] - kz0) / (kz1 - kz0)))) for q in qs])
st.ring(GR, [(K, -.030), (st.inset(K, -.002), -.070)], "LampDark", smooth=False)
box_in(st, P, st.inset(O2, .001), .084, n=14)
fit.absorb(P, NOSE_FILL)
fit.absorb(P, fit.mirror(Part, NOSE_FILL))
behind(P, mouth, .084)


def lip_at(s, out, z, sx=1):
    x, y, nx, ny = S.outline(s)
    return Vector((sx * (x + nx * out), y + ny * out, z))


g = Geo()                                                        # the splitter: a thin black blade right round the nose, its ends turned up before the wheels
ss = list(np.linspace(0, S.s_nose(.70), 9)) + list(np.linspace(S.s_nose(.70), S.s_y(-1.775), 7)[1:])
ss = [(s, -1) for s in ss[:0:-1]] + [(s, 1) for s in ss]
se = S.s_y(-1.775)
o_ = lambda s: lerp(.010, .030, sm((s - .25) / .50)) - .012 * sm((s - se + .06) / .06)
u_ = lambda s: .016 * sm((s - se + .26) / .26)
rows = [[lip_at(s, o_(s) + d, z + u_(s), sx) for s, sx in ss] for d, z in ((-.105, .222), (-.022, .2080), (0, .2030), (.002, .1960), (-.004, .1880), (-.105, .1850))]
g.grid(rows[:4], "Gloss", (0, 0, 1))
g.grid(rows[3:5], "Gloss", lambda c: Vector((c.x, c.y, 0)))
g.grid(rows[4:], "Trim", (0, 0, -1))
for i, sx in ((0, -1), (-1, 1)):
    g.poly([r[i] for r in rows], "Gloss", (0, 1, 0))
P.geo(cut_up(g))
one_sheet(P)
P.build("body_panel_bumper_front", body)
GR.build("body_panel_grille", body)

# ---- rear bumper: the plate's hollow, the black lower part with a round pipe in each hollow, the diffuser --------------------------------------------
ZR_ = ZONES["bumper_rear"]
ST_ = lambda x: S.SMAX - S.s_tail(x)
plate = [fi for fi in ZR_ if R_MD <= cell(fi)[0] < R_UP and cell(fi)[1] >= CI["R1"]]
low = [fi for fi in ZR_ if R_LI <= cell(fi)[0] < R_MD and cell(fi)[1] >= CI["B1"] + 1]
P = Part()
with skin.holes(plate + low + ZONES["taillamp"]):
    skin.skin_part(P, [fi for fi in ZR_ if fi not in set(plate + low)], paint, back="PanelCavity", wall_mat="LampDark", flange=.012)
st = seat(plate, whole)
half = lambda pts: ([(ST_(x), z) for x, z in pts] + [(-ST_(x), z) for x, z in pts[::-1]])
sunk = lambda q: lerp(.006, .026, sm((q[1] - .430) / .130))       # deepest under its upper edge
K = pressed(P, st, (half([(.262, .4300), (.424, .5880)]), [.020, .012, .012, .020]), (half([(.262, .4360), (.404, .5820)]), [.018, .008, .008, .018]), sunk, 0, n=8, steps=(0, .35, .75, 1))
st.ladder(P, st.inset(K, -.003), 12, 5, "CarPaint", lambda q, e, x, f: -sunk(q) - .0006, close=False, exact=True)
yp = tail(0) - S.ROWA["up"][-1]
st = seat(low, whole)
LOWER = [(0, .2900, 0), (.600, .2900, 0), (.928, .2900, .010), (.862, .4380, .10), (.788, .5600, .026), (.738, .5760, .030), (.645, .5740, .05), (.535, .5480, .07), (.447, .5060, .07), (.360, .4430, .07), (.255, .3930, .07), (0, .3880, 0)]
POCKET = [(0, .2990, 0), (.600, .2990, 0), (.866, .2990, .008), (.810, .4300, .08), (.752, .5200, .020), (.716, .5310, .022), (.650, .5300, .04), (.560, .5080, .06), (.480, .4700, .06), (.396, .4080, .06), (.290, .3560, .06), (0, .3520, 0)]
O, K = (rim(*across(h, ST_), n=3) for h in (LOWER, POCKET))
if sk.area2(O) < 0:
    O, K = O[::-1], K[::-1]
O2, tags = tagged(st, O, True)
K = np.roll(K, -int(np.argmin(np.linalg.norm(O - O2[0], axis=1))), 0)
st.opening(P, O2, tags, "CarPaint", depth=.010)
mix = lambda t: O2 * (1 - t) + K * t
DEEP = .050
st.ring(P, [(st.inset(O2, .0012), -.010), (st.inset(O2, .0012), .0030), (mix(.18), .0080), (mix(.80), .0050), (K, -.004), (K, -DEEP)], "Gloss")
st.ladder(P, st.inset(K, -.001), 26, 4, "Trim", lambda q, e, x, f: -DEEP, close=False, exact=True)
for s in (1, -1):
    slab(st, P, [(s * ST_(x), z) for x, z in ((.622, .4790), (.730, .4790), (.722, .5080), (.640, .5130))], [.004] * 4, "LensRed", -.030, -DEEP, 5, 1)
    A = np.array([(p.x, p.y) for p in sk.round_poly([Vector((s * ST_(x), z)) for x, z in ((.435, .318), (.625, .318), (.625, .462), (.505, .462), (.455, .420))], [.010, .010, .010, .02, .03], 3)])
    A = A if sk.area2(A) > 0 else A[::-1]
    st.ladder(P, A, 7, 4, "LampDark", lambda q, e, x, f: -DEEP + .0040, close=False, exact=True)
    st.ladder(P, A, 7, 4, "LampMesh", lambda q, e, x, f: -DEEP + .0120, close=False, exact=True, face_uv=small_mesh)
behind(P, plate + low, .064)
PX, PZ, PR = .690, .392, .047
g = Geo()
for s in (1, -1):
    n_ = Vector((0, 1, 0))
    g.disc(Vector((s * PX, tail(PX) - .098, PZ)), n_, .066, "LampDark", 18)
    # a shelf under each hollow and two upright fins on it
    xs = np.linspace(.36, .895, 7)
    top_ = [Vector((s * x, tail(x) - .125, .2960)) for x in xs]
    out_ = [Vector((s * x, tail(x) - .062, .2900 - .010 * k)) for k in (0, 1) for x in xs]
    g.grid([top_, out_[:7], out_[7:]], "Gloss", (0, 1, 1), smooth=False)
    g.grid([out_[7:], [Vector((s * x, tail(x) - .20, .2350)) for x in xs]], "Trim", (0, .3, -1), smooth=False)
    for x in (.555, .705):
        y = tail(x)
        fin(g, s * x, [(y - .16, .284), (y - .066, .284), (y - .078, .205), (y - .18, .215)], "Gloss", .005)
diffuser(g, .410, (.312, -.045), (.188, -.105), [], 0, wide=-.012, mat="Gloss")
g.box((-.130, tail(0) - .040, .5760), (.130, tail(0) - .022, .5860), "Trim")        # the plate's lamp under the hollow's upper edge
P.geo(cut_up(g))
one_sheet(P)
P.build("body_panel_bumper_rear", body)

# ---- the hatch: its skin, the window, the high brake lamp ------------------------------------------------------------------------------------
P, RG = Part(), Part()


def hatch(fi):
    _v, t, r, c, _s = F[fi]
    return "Gloss" if t == "top" and (r + NX < CG0 or r + NX < CG1 - 2 and c == IG) else "CarPaint"


with skin.holes(ZONES["taillamp"] + ZONES["glass_rear"]):
    skin.skin_part(P, ZONES["boot"], hatch, back="PanelCavity", wall_mat="LampDark", back_at=.014, coarse=.35, skip_back=lambda fi: F[fi][1] == "ring" and cell(fi)[0] >= R_LT)
foot, head = top_at(CG1, 0), top_at(CG0, 0)
gw = (head - foot).normalized()
mid_b = .5 * (foot + head).dot(gw)
window(ZONES["glass_rear"], P, RG, skin.on_plane((1, 0, 0), gw), .0020, lambda q: .084 if q[1] > mid_b else .150, lambda q: "Gloss" if q[1] > mid_b else "CarPaint", .0060, .0016, band=.075, n=10, rows=5)
g = Geo()
secs, lit_ = [], []
for x in np.linspace(-.120, .120, 7):                              # the high brake lamp, over the window
    p, n = hit((x, top_at(CG0, 0).y - .012, 3), (0, 0, -1))
    along_ = Vector((0, n.z, -n.y))
    secs.append([p - along_ * .007 - n * .002, p - along_ * .005 + n * .003, p + along_ * .005 + n * .003, p + along_ * .007 - n * .002])
g.grid(secs, "LensSmoke", (0, .3, 1))
P.geo(g)
lit = Geo()
lit.grid([[p + Vector((0, .0008, .0026)) for p in r[1:3]] for r in secs if r[0].x >= -1e-3], "LampShell", (0, .3, 1))
RIGP["Brake"].geo(lit)
one_sheet(P)
P.build("body_panel_boot", body)
RG.build("body_panel_boot_glass", body, lambda p: (p.x, p.z * 1.4))

# ---- doors with their glass ---------------------------------------------------------------------------------------------------------
for s, sx in (("L", 1), ("R", -1)):
    P = Part()
    with skin.holes(ZONES["doorglass_" + s]):
        skin.skin_part(P, ZONES["door_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
    if s == "L":
        DQ, DG = Part(), Part()
        skin.window(ZONES["doorglass_L"], DQ, DG, skin.on_plane((0, 1, 0), LEAN), .003, .012, "Trim", .010, .0030, turn=16.0, n=10, rows=4)
        # the handle lies flush: a fine dark line round it and the hollow one pushes at its front end
        st = seat([fi for fi in left(ZONES["door_L"]) if F[fi][1] == "ring" and cell(fi)[0] >= R_LB], along_skin)
        c0, c1, cz = S.s_y(.480), S.s_y(.655), .830
        O = rim([(c0, cz - .012), (c1, cz - .012), (c1, cz + .013), (c0, cz + .013)], [.010] * 4, 3, 4)
        st.ring(DQ, [(O, .0006), (st.inset(O, .0026), .0006)], "LampDark")
        A = rim([(c0 + .006, cz - .0075), (c0 + .046, cz - .0075), (c0 + .046, cz + .0085), (c0 + .006, cz + .0085)], [.007] * 4, 3, 2)
        st.ladder(DQ, A, 3, 2, "TrimGrey", lambda q, e, x, f: .0007, close=False, exact=True)
    fit.absorb(P, DQ if s == "L" else fit.mirror(Part, DQ))
    gl = DG if s == "L" else fit.mirror(Part, DG)
    g = Geo()                                                    # the door's card inside
    lo, hi = sorted((sx * .770, sx * .700))
    g.rbox((lo, -.44, .460), (hi, .56, .540), "Dash", .015, 1)
    lo, hi = sorted((sx * .790, sx * .755))
    g.box((lo, -.46, .540), (hi, .62, .760), "Seat")
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    gl.build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))

# ---- mirrors: black heads on thin arms that grow out of the door; the repeater in their front ------------------------------------------------------
g = Geo()
x0, x1, y0, y1, z0, z1 = .872, 1.084, -.335, -.185, .935, 1.066
m_ = Geo()
m_.rbox((x0, y0, z0), (x1, y1, z1), "Gloss", .052, 3)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in m_.bm.verts:
    t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
    o = (v.co.x - x0) / (x1 - x0)
    v.co.x, v.co.z = cx + (v.co.x - cx) * lerp(.72, 1.0, t ** .5), cz + (v.co.z - cz) * lerp(.55, 1.0, t ** .5) * lerp(1.06, .60, max(0.0, o) ** 1.5) + .012 * o
    v.co.y += .22 * (v.co.x - x0)
m_.shade(60)
g.stamp(m_)
mb = BVHTree.FromBMesh(m_.bm)


def on_mirror(x, z, up):
    p, n, _i, _d = mb.ray_cast(Vector((x, -3, z)), Vector((0, 1, 0)), 6)
    return p + (n if n.y < 0 else -n) * up


strip_ = lambda up: [[on_mirror(x, z + .06 * (x - .95), up) for x in np.linspace(.940, 1.030, 10)] for z in (.9880, .9955)]
g.grid(strip_(.0030), "LensAmber", (0, -1, 0))
gs = Geo()
gs.grid(strip_(.0060), "LampShell", (0, -1, 0))
RIGP["TurnSide"].geo(gs)
m_.bm.free()
out = [(p.x, p.y) for p in sk.round_poly([(x0 + .010, z0 + .012), (x1 - .016, z0 + .044), (x1 - .018, z1 - .020), (x0 + .012, z1 - .008)], [.030, .030, .034, .034], 3)]
g.poly([(a, y1 + .0015 + .22 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
fs = g.sweep([Vector((.775, -.385, .903)), Vector((.840, -.345, .910)), Vector((.905, -.290, .928)), Vector((.945, -.255, .962))],
             [(.030 * math.cos(a), .0085 * math.sin(a)) for a in (2 * math.pi * i / 10 for i in range(10))], "Gloss", up=(0, 0, 1), scale=lambda i, t: ((1.35, 1.0, .9, .9)[i],) * 2)
g.shade(60, fs)
cp.side_pair(cut_up(g), "body_panel_mirror", body)

rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# ---- small parts on the body -------------------------------------------------------------------------------------------------------------
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.52, -.575), (.14, -.610), blade=.58)
cp.wiper(d, SG, (-.10, -.660), (-.46, -.575), blade=.50)
for s in (1, -1):                                                # a black blade along each sill, widest before the rear wheel
    cs = list(range(CI["A1"] + 1, CI["B0"]))
    y_a, y_b = G[0][cs[0]].y, G[0][cs[-1]].y
    k_ = [sm(min(i, len(cs) - 1 - i) / 2.0) for i in range(len(cs))]
    wide = [lerp(.012, .030, sm((G[0][c].y - y_a) / (y_b - y_a))) for c in cs]
    row_ = lambda f, up, o: [pt(R_LI, c, 0, -o * k * w - .001, s) * (1 - f) + pt(0, c, 0, -o * k * w - .001, s) * f + Vector((0, 0, up * k)) for c, k, w in zip(cs, k_, wide)]
    a_, b_, c_, e_ = row_(.10, 0, .1), row_(.62, 0, .85), row_(.80, 0, 1.0), row_(1, 0, .85)
    d.grid([a_, b_, c_], "Gloss", (s, 0, .4), smooth=False)
    d.grid([c_, e_], "LampDark", (s * .3, 0, -1), smooth=False)
    lo, hi = sorted((s * .300, s * .640))
    d.rbox((lo, 1.800, .230), (hi, 2.020, .340), "Chassis", .045, 2)
Part().geo(d).build("body_details", body)
d = Geo()                                                        # the two tail pipes by themselves: the garage changes them
YP = tail(PX) - .012
for s in (1, -1):
    d.lathe([(-.090, PR * .94), (-.008, PR), (0, PR * .985), (0, PR * .87), (-.075, PR * .84)], ["Titan", "Titan", "Titan", "Underbody"], (s * PX, YP, PZ), (0, 1, 0), 22)
    d.disc((s * PX, YP - .074, PZ), (0, 1, 0), PR * .85, "LampDark", 22)
Part().geo(d).build("body_exhaust", body)
for n_, s in enumerate((1, -1)):
    cp.exhaust_mouth(n_ + 1, (s * PX, YP, PZ), PR, body)

# ---- cabin: two seats, a shelf behind them, the luggage under the hatch ------------------------------------------------------------------------------
ZFL, XC, YB = .215, .715, .980
it.poly([(-XC, -.68, ZFL), (XC, -.68, ZFL), (XC, .90, ZFL), (-XC, .90, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * XC, y, ZFL) for y in (-.68, -.58)], [(s * .770, y, .88) for y in (-.68, -.58)]], "Interior", (-s, 0, 0))
    it.grid([[(s * XC, y, ZFL) for y in (-.58, 0, .74)], [(s * .790, y, .320) for y in (-.58, 0, .74)]], "Interior", (-s, 0, 0))
    it.grid([[(s * x, y, ZFL) for x, y in ((XC, .70), (XC, .90))], [(s * x, y, .80) for x, y in ((.780, .70), (.760, .90))]], "Interior", (-s, 0, 0), smooth=False)
    it.grid([[(s * x, y, .80) for x, y in ((.780, .70), (.760, .90), (.740, 1.12))], [(s * x, y, z) for x, y, z in ((.705, .70, .930), (.680, .90, .965), (.630, 1.12, 1.010))]], "Interior", (-s, 0, 0))
    it.poly([(s * XB, .90, .80), (s * .760, .90, .80), (s * .740, 1.14, .80), (s * XB, 1.14, .80)], "Interior", (0, 0, 1))
    it.poly([(s * XB, 1.14, .80), (s * .740, 1.14, .80), (s * .620, 1.14, 1.00), (s * XB, 1.14, 1.00)], "Interior", (0, -1, 0))
    it.rbox((s * .775, -.52, .300), (s * .830, .55, .322), "Trim", .006, 1)                                         # sill plate
it.poly([(-XC, .90, ZFL), (XC, .90, ZFL), (.760, .90, .80), (-.760, .90, .80)], "Interior", (0, -1, 0))
it.poly([(-XB, .90, .80), (XB, .90, .80), (XB, 1.13, .80), (-XB, 1.13, .80)], "Interior", (0, 0, 1))
it.poly([(-XB, 1.13, .80), (XB, 1.13, .80), (XB, 1.13, Z_BOOT), (-XB, 1.13, Z_BOOT)], "Interior", (0, 1, 0))
CX = .370
it.poly([(-.775, -.675, ZFL), (.775, -.675, ZFL), (.775, -.675, .860), (-.775, -.675, .860)], "Interior", (0, 1, 0))      # the wall before the feet
prof = lambda y1, zt, zd: [(-.690, .40), (-.690, .840), (-.640, zt - .018), (y1 - .150, zt), (y1 - .040, zt - .012), (y1, zt - .055), (y1 - .015, zd), (y1 - .110, .44)]
stat = [(-.745, -.380, .905, .740), (-.350, -.360, .910, .740), (-.140, -.330, .915, .700), (0, -.300, .915, .660), (.140, -.340, .920, .700), (.215, -.385, .940, .750), (CX, -.395, .965, .770), (.525, -.385, .940, .750),
        (.600, -.375, .915, .740), (.745, -.375, .905, .740)]
rows = [[Vector((x, y, z)) for y, z in prof(y1, zt, zd)] for x, y1, zt, zd in stat]
it.shade(35, it.grid(rows, "Dash", lambda c: Vector((0, .5, 1)) if c.z > .86 else Vector((0, 1, 0))))
it.rbox((-.120, -.318, .905), (.120, -.300, .985), "Gloss", .006, 1)      # the screen on the dash
for x0_, x1_ in ((-.700, -.570), (-.115, -.015), (.015, .115), (.625, .720)):
    it.rbox((x0_, -.378 if abs(x0_) > .3 else -.318, .800), (x1_, -.362 if abs(x1_) > .3 else -.290, .848), "Trim", .006, 1)
cp.steering_wheel(it, (CX, -.250, .820), tilt=20.0, r=.175, spokes=3, column=.17)
for s in (1, -1):
    cp.seat(it, s * CX, -.020, .400, w=.52, cushion=.49, back_h=.60, recline=18.0, headrest=False, bolster=.070)
    a = math.radians(18)
    up = Vector((0, math.sin(a), math.cos(a)))
    it.slab(Vector((s * CX, .490, .37)) + up * .670, (1, 0, 0), up, (.120, .105, .042), "Seat", .035, 2)            # its head rest is one with it
it.rbox((-.115, -.36, ZFL), (.115, .60, .520), "Dash", .03)
it.rbox((-.085, .26, .518), (.085, .60, .575), "Dash", .02, 1)
it.rbox((-.055, -.18, .519), (.055, .04, .535), "Gloss", .006, 1)
cp.rearview_mirror(it, (0.0, -.010, 1.145))
cut_up(it).to_object("body_interior", body)
P = Part()                                                       # the dials: one big round one, a dark screen on each side
g = Geo()
yd = -.392
g.poly([(CX - .150, yd, .815), (CX + .150, yd, .815), (CX + .140, yd - .012, .930), (CX - .140, yd - .012, .930)], "Gloss", (0, 1, .1))
P.geo(g)
z, r = .868, .046
picture(P, "tacho", [(CX + r, yd + .002, z - r), (CX - r, yd + .002, z - r), (CX - r, yd - .007, z + r), (CX + r, yd - .007, z + r)])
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
u_.rbox((-.17, -1.45, .148), (.17, -.85, .200), "Chassis", .03)
u_.cyl((0, -.85, .178), (0, AXR - .30, .185), .032, "Chassis", 6)
u_.rbox((-.13, AXR - .32, .150), (.13, AXR + .14, .235), "Chassis", .03)          # the gearbox sits between the rear wheels
for s in (1, -1):
    u_.cyl((s * .12, AXR, .190), (s * .66, AXR, WR), .022, "Chassis", 8)
    u_.cyl((s * .45, AXR - .20, .185), (s * .65, AXR, WR - .10), .024, "Chassis", 8)
    u_.cyl((s * .42, AXF, .230), (s * .66, AXF, WR), .020, "Chassis", 8)
    u_.cyl((s * .42, AXF + .16, .185), (s * .65, AXF, WR - .10), .024, "Chassis", 8)
    u_.tube([(s * .20, -1.00, .160), (s * .24, -.50, .158), (s * .20, .80, .158), (s * .34, 1.45, .200), (s * .45, 1.82, .280)], .032, "Exhaust", 6)
    u_.tube([(s * .60, 1.95, .300), (s * PX, 1.98, PZ - .02), (s * PX, YP - .10, PZ)], .036, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: 20 inch, ten straight slim spokes ----------------------------------------------------------------------------------------------------


def star(g, el):
    """Spokes with a drawn width along their length and a ridge; they run out into the rim's ring and the hub."""
    n, K, r0, r1 = el["n"], el["K"], el["r0"], el["r1"]
    prof = [(-.5, -.030), (-.46, -.008), (-.16, 0), (.16, 0), (.46, -.008), (.5, -.030)]
    part, rows = Geo(), []
    for i in range(K + 1):
        r = lerp(r0, r1, i / K)
        w = el["w"](r)
        rows.append([Vector((el["a"](r) + d, t * w, math.sqrt(max(r * r - (t * w) ** 2, 0)))) for t, d in prof])
    part.grid(rows, "Rim", (1, 0, 0))
    part.shade(40)
    for k in range(n):
        g.stamp(part, Matrix.Rotation(2 * math.pi * (k + .5) / n, 4, 'X'))
    part.bm.free()


cw.FACE["star"] = star
RIM = .254


def wheel_of(WW):
    af = cw.flange_a(WW)
    face_a = lambda r: af - .034 + .026 * sm((r - .05) / .18)
    return dict(R=WR, W=WW, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.006), valve=False, barrel_drop=.022, lip=.010,
                disc=dict(r=.190, a=af - .095, th=.026), caliper=dict(mat="Caliper", span=40.0, depth=.070, inner=.024, outer=.030),
                face=[dict(kind="star", n=10, K=5, r0=.040, r1=.236, a=face_a, w=lambda r: .0235 + .020 * max(0, (r - .195) / .041) ** 2 + .006 * max(0, (.085 - r) / .045)),
                      dict(kind="ring", prof=[(af - .004, .249), (af - .006, .243), (face_a(.23) - .003, .232), (face_a(.23) - .012, .228), (af - .050, .229)], mat="Rim", N=36),
                      dict(kind="ring", prof=[(af - .075, .078), (af - .040, .074), (af - .031, .062), (af - .031, .0)], mat="Rim", N=20),
                      dict(kind="cap", r=.030, a=af - .031, h=.007, mat="LampDark", shape="flat", N=20),
                      dict(kind="lugs", n=5, r=.054, a=af - .032, mat="LampDark", size=.008, h=.006, phase=90.0)])


WWF, WWR = .255, .290
cw.add_wheels(root, wheel_of(WWF), wheel_of(WWR), .8280, .8110, AXF, AXR)

for m in ("Chrome", "ChromeDark", "GrilleDark"):                  # the tuning parts use them
    if m not in cp.M:
        cp.mat(m, *cp.PALETTE[m])
    Part.swatch(m)
cg.finish(root, rig, NAME, OUT, (WR, WWR, RIM), interior=.62)
cg.save(OUT)
