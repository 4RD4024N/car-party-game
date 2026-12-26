"""
The pony-60s: a design of our own in the class of the late sixties' American pony coupes.

  blender -b --python gen_pony_60s.py -- <out .blend>

pony_60s_shell.py holds the outer skin (cargrid.py's grid); here it is divided into parts. What is this car's own: a dark grille of wide low
cells between two square painted lamp houses, a round lamp deep in each; slim chrome blades for bumpers; a raised middle on the bonnet with
three slots a side; one long tail lamp a side in a chrome frame, cut in three; twin pipes under the tail.
No lettering, no signs, no number plates. One texture (pony-60s.png beside the .blend).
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
import pony_60s_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from pony_60s_shell import CI, RI, NX, NR, NC, SK, JS, AXF, AXR, WR, ZC, RA

Geo = cp.Geo
NAME = "pony-60s"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None


class Mine(Atlas):
    def _tail(self, s, t):
        """Behind a tail lamp's pane: three red fields of small prisms, a bulb's hot spot in each, dark posts between them."""
        x, y = (s * 36) % 1 - .5, (t * 9) % 1 - .5
        rib = np.clip(1.18 - 1.1 * np.maximum(np.abs(x), np.abs(y)), .4, 1.2)
        u = (s * 3) % 1
        c = np.array((.50, .016, .012)) * rib[..., None]
        c += np.array((.30, .05, .02)) * (np.exp(-((u - .5) / .20) ** 2 - ((t - .5) / .30) ** 2) * rib)[..., None]
        return self._mix(c, (.014, .004, .004), 1 - self._band(u, .035, .965, .02))

    def _mesh(self, s, t):
        return super()._mesh(s, t) * .55                          # black plastic, not wire

    def _cooler(self, s, t):
        """The grille: wide low cells, GRILLE metres each; four by three pairs of rows fill the tile. The holes are cut by the alpha."""
        W, H = GRILLE
        x, y = s * 4 * W, t * 3 * H
        gx, gy = (x + W / 2) % W - W / 2, (y + H / 2) % H - H / 2
        d = np.minimum(W / 2 - np.abs(gx), H / 2 - np.abs(gy))
        x_, y_, w, h = 512, 0, 512, 176
        self.alpha[y_:y_ + h, x_:x_ + w] = 1 - self._step(d, .0030, .0012)
        c = np.repeat(np.where(gy < 0, .020, .10)[..., None], 3, 2)
        return self._mix(c, (.16, .165, .175), (1 - self._step(np.abs(H / 2 - np.abs(gy)), .0012, .0010)) * .8)


def smooth_line(pts):
    """A line through (place, value) points without corners, for one place or an array of them."""
    m = cg.Mono(pts) if len(pts) > 2 else None
    return lambda s: (np.interp(s, *zip(*pts)) if m is None else np.vectorize(lambda v: float(m(min(max(v, pts[0][0]), pts[-1][0]))))(s))


GRILLE = (.052, .0260)


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), Silver=((0.62, 0.63, 0.65), 0.0, 0.30),
             LensAmberDeep=((0.66, 0.18, 0.010), 0.0, 0.20), LensSmoke=((0.40, 0.41, 0.43), 0.0, 0.20),
             Gloss=((0.010, 0.010, 0.011), 0.0, 0.15), Seat=((0.050, 0.046, 0.044), 0.0, 0.70))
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
skin.sharpen([G[RI["ch"]][c] for c in range(CI["LE"] + 1)])                      # the creases: the bonnet's front edge, the shoulder, the door's lower line
skin.sharpen([G[RI["ch"]][c] for c in range(CI["A1"] + 3, CI["LR"] + 2)])
skin.sharpen([G[RI["ml"]][c] for c in range(CI["WB"], CI["B0"] - 2)])
skin.sharpen([G[RI["li"]][c] for c in range(NC)])
skin.sharpen([G[LAST][c] for c in range(CI["WB"], CI["B1"] + 1)])
skin.sharpen([G[LAST][c] for c in range(CI["RC"], NC)])                           # the lid's lip
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["B1"] + 1)])
for c in ("HR", "WB", "B1"):
    skin.sharpen(T[CI[c] - NX])
skin.sharpen([T[j][S.CREASE] for j in range(2, CI["HR"] - NX + 1)])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
R_BI, R_LB, R_CH, R_MB, R_MT, R_LI, R_ML, R_GT, R_BT = (RI[k] for k in ("bi", "lb", "ch", "mb", "mt", "li", "ml", "gt", "bt"))
DOOR_R0 = R_LI + 1
C_GR = CI["FG"]                                               # the grille's cells end here


def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if R_LB <= r < R_GT and c < C_GR:
            return "grille"
        if R_LB <= r < R_CH and C_GR <= c < CI["FC"]:
            return "headlamp" + s
        if r < R_LB and c < CI["A0"]:
            return "bumper_front"
        if r < R_BI and c >= CI["B1"] or r < R_LB and c >= CI["SR"]:
            return "bumper_rear"
        if r >= R_CH and c < NX:
            return "bonnet"
        if CI["DF"] <= c < CI["DR"] and r >= DOOR_R0:
            return "door" + s
        if R_LB <= r < R_CH and CI["SR"] <= c < CI["R2"]:
            return "taillamp" + s
        if R_LB <= r < R_CH and c >= CI["R2"] or r >= R_CH and c >= CI["RC"]:
            return "boot"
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
    if 1 <= r < 4 and CI["QF"] <= c < CI["BX"] + 2:
        return "quarter" + s
    if r < SK - 2 and CI["DF"] <= c < CI["DR"]:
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
    """Paint; the panel between the tail lamps; the door windows' bright frame, the cowl."""
    _v, t, r, c, _s = F[fi]
    if t == "ring" and R_LB <= r < R_CH and c >= CI["R2"]:
        return "Gloss"
    if t == "top" and r + NX == CI["HR"]:
        return "Trim"
    if t == "side" and CI["DF"] <= c < CI["DR"]:
        if r == 0 or r < SK - 2 and (c >= CI["BF"] or c < CI["GS"]):
            return "Chrome"
    return "CarPaint"


def shaped(st, pts, radii, m=3):
    """An opening's outline drawn freely (anticlockwise corner points and radii, flat), and for each of its points the border vertex it goes with."""
    L = np.array([(p.x, p.y) for p in sk.round_poly([Vector(p) for p in pts], radii, m)])
    if sk.area2(L) < 0:
        L = L[::-1]
    lo, hi = st.P.min(0), st.P.max(0)
    ang = lambda Q: np.arctan2(*((Q - (lo + hi) / 2) / (hi - lo)).T[::-1])
    A, n = ang(st.P), len(st.P)
    raw = [int(np.argmin(np.abs((A - a + math.pi) % (2 * math.pi) - math.pi))) for a in ang(L)]
    k = next(i for i in range(len(raw)) if raw[i] != raw[i - 1])                          # begin where a new border vertex begins
    L, raw = np.roll(L, -k, 0), raw[k:] + raw[:k]
    tags = [raw[0]]
    for a in raw[1:]:
        step = (a - tags[-1]) % n
        tags.append(min(tags[-1] + (step if step < n / 2 else 0), raw[0] + n))
    return L, tags


def soft(P, rounds=2):
    """A closed outline's corners cut twice over: a flowing line through a drawn polygon."""
    P = [np.array(p) for p in P]
    for _ in range(rounds):
        P = [q for a, b in zip(P, P[1:] + P[:1]) for q in (a * .75 + b * .25, a * .25 + b * .75)]
    return [tuple(p) for p in P]


def patch(Q, cells, pts, radii, mat, h=.0035, n=6):
    """A thin piece laid on the skin (a reflector, a blade, a trim strip)."""
    st = seat(cells, along_skin)
    L = np.array([(p.x, p.y) for p in sk.round_poly([Vector(p) for p in pts], radii, 3)])
    if sk.area2(L) < 0:
        L = L[::-1]
    st.ring(Q, [(L, -.0025), (st.inset(L, .0012), h * .7), (st.inset(L, .0045), h)], mat)
    st.ladder(Q, st.inset(L, .0045), n, 2, mat, lambda q, e, x, f: h, close=False, exact=True)


def outline(st, pts, radii, step=.07):
    """An opening's outline as shaped() makes it, with points along the long edges too: between two far ones it would cut the bent skin short.
    Each of its points goes with a border vertex, in order round the opening and as near as can be (by angle, a hollow outline folds over)."""
    Q, r = [], []
    for (a, b), ra in zip(zip(pts, pts[1:] + pts[:1]), radii):
        n = max(1, int(math.dist(a, b) / step))
        Q += [tuple(lerp(u, v, k / n) for u, v in zip(a, b)) for k in range(n)]
        r += [ra] + [0] * (n - 1)
    return tagged(st, shaped(st, Q, r)[0])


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


def flowing(st, L, straight=0.0):
    """An outline's corners cut once more, so a lamp's edge runs in a curve and not from vertex to vertex; left as it is within 'straight' of the middle."""
    out = []
    for a, b in zip(L, np.roll(L, -1, 0)):
        if max(abs(a[0]), abs(b[0])) < straight:
            out.append(a)
        elif np.linalg.norm(b - a) > .012:
            out += [a * .75 + b * .25, a * .25 + b * .75]
        else:
            out.append((a + b) / 2)
    return tagged(st, np.array(out))


def grown(st, L, w):
    """An outline moved outward, each point by its own w(q)."""
    return st.inset(L, -np.array([[w(q)] for q in L]))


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


def box_in(st, Q, L, depth, floor="LampDark", n=10, rows=3):
    """Dark walls and a dark floor inside an opening."""
    LI = st.inset(L, .0015)
    st.ring(Q, [(LI, -.012), (LI, -depth)], "LampDark", smooth=False)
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


def slats(st, Q, L, at, thick, front, back, mat="Gloss", keep=None, n=8):
    """Blades across an opening, running with its upper and lower edge: at: their places from foot to head."""
    for b in at:
        st.ladder(Q, L, n, [b - thick * .62, b - thick * .5, b + thick * .5, b + thick * .62], mat,
                  lambda q, e, x, f, b=b: front if abs(f - b) < thick * .55 else back, keep=keep, close=False, exact=True, smooth=False)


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
OPEN = [fi for z in ("glass_front", "glass_rear", "quarter_L", "quarter_R", "taillamp_L", "taillamp_R") for fi in ZONES[z]]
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
    skin.window(ZONES[z], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .058, "Chrome",
           .015, .0045, band=.026, n=8, rows=4)
    glass[nm] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = Vector((-.50, 0, .86)).normalized()                                           # the side windows' tumblehome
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

Q, P = Part(), Part()
_st = seat(left(ZONES["quarter_L"]), skin.on_plane((0, 1, 0), LEAN))
_at = lambda y, z: (y, hit((3, y, z), (-1, 0, 0))[0].dot(LEAN))
_L, _tags = outline(_st, [_at(*q) for q in ((.866, .952), (1.215, .962), (1.190, 1.010), (.910, 1.112))], [.030, .018, .026, .030])
_st.opening(Q, _L, _tags, "CarPaint", inside="Interior")
_st.bead(Q, _L, .013, .0034, "Chrome")
_st.ring(Q, [(_st.inset(_L, .011), -.0012), (_st.inset(_L, .024), -.0010)], "Trim")
_st.ladder(P, _st.inset(_L, .022), 8, 3, "Glass", lambda q, e, x, f: -.0016, exact=True)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
glass["body_glass_quarter_L"] = (P, lambda p: (p.y, p.z))
glass["body_glass_quarter_R"] = (fit.mirror(Part, P), lambda p: (p.y, p.z))

# tail lamps: one long lamp a side in a chrome frame; its coloured floor lies behind a pane of its own
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "Brake", "Reverse")}
PANE = Part()


def tail_lamp(Q):
    st = seat(left(ZONES["taillamp_L"]), along_skin)
    e = S.s_tail
    L, tags = outline(st, [(e(.752), .634), (e(.428), .634), (e(.428), .772), (e(.752), .772)], [.030] * 4, .035)
    st.opening(Q, L, tags, "CarPaint", depth=.006)
    I = lambda d: st.inset(L, d)
    st.ladder(Q, I(-.012), 12, 2, "LampDark", lambda q, e, x, f: -.050, exact=True)               # behind it all: no slit shows the sky
    st.ring(Q, [(L, -.003), (I(.0010), .0050), (I(.0050), .0070), (I(.0110), .0066), (I(.0135), .0020)], "Chrome")
    st.ring(Q, [(I(.0135), .0020), (I(.0150), -.0230)], "LampBlack", smooth=False)
    st.ladder(Q, I(.0148), 12, 3, "tail", lambda q, e, x, f: -.0230, exact=True, close=False, uv=lambda a, f: ATLAS.uv("tail", a, f))
    st.ladder(PANE, I(.0128), 12, [0, .2, .5, .8, 1], "GlassTail", lambda q, e, x, f: .0006 + .0050 * (1 - abs(2 * f - 1) ** 2.3), exact=True)
    st.ladder(RIGP["Brake"], I(.0152), 12, 3, "LampShell", lambda q, e, x, f: -.0180, exact=True, close=False)
    a0, a1 = I(.0135)[:, 0].min(), I(.0135)[:, 0].max()
    for k in (1, 2):                                             # the two posts
        m = lerp(a0, a1, k / 3)
        slab(st, Q, [(m - .0055, .648), (m + .0055, .648), (m + .0055, .758), (m - .0055, .758)], [.001] * 4, "Chrome", .0074, -.022, 1, 2)


Q = Part()
tail_lamp(Q)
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
Z_BAY, X_BAY, Y_RAD, Y_FW = 0.270, 0.540, -2.030, -0.900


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
    zs = S.HOOD_Z(AXF) - 0.120
    g.cyl((sx * .610, AXF + .02, 0.60), (sx * .610, AXF + .02, zs), 0.096, "CarPaint", 10, r1=0.084, caps=False)
    g.cyl((sx * .610, AXF + .02, zs - .004), (sx * .610, AXF + .02, zs + .004), 0.080, "BeamSteel", 10)
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-.765, -.38, 0, .38, .765)] for y, z in ((.05, .800), (0, .70), (0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, min(p.y + .05, -.880), .800)) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam0 = both_row(lambda c, s: pt(R_CH, c, 0, .022, s) + Vector((0, 0, -.002)), 0, CI["F2"])
slam0 = thin(slam0, 9)
slam1 = [Vector((p.x * (0.97 if abs(p.x) > .5 else 1), Y_RAD - .010, .628)) for p in slam0]
sheet(g, [slam0, slam1, [Vector((p.x, p.y, .590)) for p in slam1]], "CarPaint", (0, .5, 1))
for s in (1, -1):                                                # radiator frame, legs, crush cans
    g.box((s * .450, Y_RAD - .016, .215) if s > 0 else (-.560, Y_RAD - .016, .215), (.560, Y_RAD + .012, .624) if s > 0 else (-.450, Y_RAD + .012, .624), "CarPaint")
    lo, hi = sorted((s * .400, s * .490))
    g.box((lo, Y_RAD + .010, .375), (hi, -1.740, .485), "CarPaint")
    g.box((lo + .005, nose(.45) + .121, .414), (hi - .005, Y_RAD - .016, .496), "EngineMetal")
g.box((-.560, Y_RAD - .030, .200), (.560, Y_RAD + .020, .248), "Chassis")
xs = np.linspace(-.610, .610, 9)
fs = g.sweep([Vector((x, nose(x) + .112, .455)) for x in xs], [(0.022, 0.046), (0.004, 0.012), (0.004, -0.012), (0.022, -0.046), (-0.018, -0.046), (-0.018, 0.046)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
g.box((-.700, -2.060, .300), (-.610, -1.940, .470), "Reservoir")
INF.geo(g)
for s in (1, -1):                                                # radiator from the front, the fans from the engine's side
    a, b = sorted((0.0, s * .450))
    picture(INF, "rad", [(a, Y_RAD, .250), (b, Y_RAD, .250), (b, Y_RAD, .592), (a, Y_RAD, .592)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .262), (a, Y_RAD + .045, .262), (a, Y_RAD + .045, .612), (b, Y_RAD + .045, .612)], s < 0)
g = Geo()
g.box((-.440, Y_RAD + .030, .600), (.440, Y_RAD + .050, .630), "EngineBlock")
# the engine: a V8 lengthways, a cover on each bank and the plenum between them
ze = S.HOOD_Z(-1.70) - .095
g.box((-.200, -1.800, .300), (.200, -1.130, ze - .150), "EngineBlock")
g.box((-.150, -1.850, .320), (.150, -1.800, ze - .090), "EngineMetal")
for s in (1, -1):
    lo, hi = sorted((s * .165, s * .330))
    g.rbox((lo, -1.790, ze - .170), (hi, -1.150, ze - .055), "Chrome", .022, 1)
    for k in range(4):
        y = -1.710 + .150 * k
        g.box((min(s * .195, s * .300), y - .030, ze - .057), (max(s * .195, s * .300), y + .030, ze - .040), "EngineBlock")
g.rbox((-.120, -1.760, ze - .150), (.120, -1.170, ze - .085), "EngineMetal", .020, 1)
g.cyl((0, -1.470, ze - .085), (0, -1.470, ze - .050), .070, "EngineMetal", 12)                      # the carburettor under a round air cleaner
g.cyl((0, -1.470, ze - .050), (0, -1.470, ze + .004), .185, "EngineBlock", 24)
g.cyl((0, -1.470, ze + .004), (0, -1.470, ze + .014), .190, "Chrome", 24, r1=.176)
g.cyl((0, -1.470, ze + .014), (0, -1.470, ze + .026), .016, "Chrome", 8)
g.tube([(-.08, -1.780, ze - .120), (-.10, -1.900, ze - .110), (-.14, Y_RAD + .06, .600)], .026, "Hose", 8)
g.box((.340, -1.180, .400), (.470, -.980, .620), "Battery")
g.box((-.470, -1.900, .420), (-.310, -1.560, .690), "EnginePlastic")
INF.geo(g)

# ---- behind the rear bumper and under the boot lid
Z_BOOT, XB = 0.400, .540
bg = Geo()
for sx in (1, -1):
    rows = []
    for c in thin(range(CI["B1"], CI["RC"] + 1), 5):
        e = G[LAST][c]
        rows.append([Vector((sx * e.x + sx * .010, e.y, e.z - .016)), Vector((sx * .625, min(e.y, 2.10), .755)), Vector((sx * XB, min(e.y, 2.09), .730)), Vector((sx * XB, min(e.y, 2.08), Z_BOOT))])
    sheet(bg, rows, "BootLiner", lambda c, sx=sx: Vector((-sx, 0, .5)), other="CarPaint")
b1 = [T[CI["B1"] - NX][i] for i in (0, 4, 7, 10)]
fr = [(-1, q) for q in b1[:0:-1]] + [(1, q) for q in b1]
sheet(bg, [[Vector((s * p.x, p.y - .006, p.z - .016)) for s, p in fr], [Vector((s * min(p.x, XB), min(p.y, 1.70) + .02, .72)) for s, p in fr],
           [Vector((s * min(p.x, XB), 1.64, Z_BOOT)) for s, p in fr]], "BootLiner", (0, 1, .4))


def lid_edge(c, s):
    return pt(R_LB, c, 0, .030, s) + Vector((0, 0, -.006))


le = [lid_edge(c, 1) for c in range(CI["RC"], CI["R0"] + 1)]
le = le + [Vector((-p.x, p.y, p.z)) for p in le[-2::-1]]
le2 = [Vector((p.x * .96, min(p.y - .05, 2.13), p.z - .010)) for p in le]
sheet(bg, [le, le2], "LampDark", (0, -.2, 1))                    # it lies right behind the lid's lower gap: anything lighter shows as a pale line
sheet(bg, [[le2[i] for i in (0, 3, 6, 10, 14, 17, 20)], [Vector((max(-XB, min(XB, le2[i].x)), 2.085, Z_BOOT)) for i in (0, 3, 6, 10, 14, 17, 20)]], "BootLiner", (0, -1, .6))
bg.box((-XB, 1.64, Z_BOOT - .006), (XB, 2.085, Z_BOOT), "BootLiner")


def tail_in(x, z):
    return Vector((x, tail(x) - .128, z))


sheet(bg, [[tail_in(x, z) for x in np.linspace(-.700, .700, 9)] for z in (.345, .570)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    e = tail_in(.700, .4)
    sheet(bg, [[Vector((s * .700, y, z)) for y in (e.y, AXR + RA + .02)] for z in (.345, .570)], "CarPaint", (s, 0, 0))
    lo, hi = sorted((s * .440, s * .550))
    bg.box((lo, tail(.5) - .130, .410), (hi, tail(.5) - .078, .530), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .062, .470)) for x in np.linspace(.625, -.625, 9)], [(.022, .052), (.004, .012), (.004, -.012), (.022, -.052), (-.018, -.052), (-.018, .052)],
              "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
for s in (1, -1):                                                # what is seen between the boot and the wing when the bumper is off
    lo, hi = sorted((s * .590, s * .780))
    bg.box((lo, 1.990, .560), (hi, 2.000, .720), "BootLiner")
bg.box((-.45, 1.80, .300), (.45, 2.08, .395), "Underbody")
INR.geo(bg)

body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, P in (("L", PANE), ("R", fit.mirror(Part, PANE))):
    P.build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels ---------------------------------------------------------------------------------------------------------------
P = skin.panel(ZONES["bonnet"], paint)


def slits(Q):
    """Three slots a side near the screen, each a dark cut with a bright lip."""
    st = seat([fi for fi in left(ZONES["bonnet"]) if F[fi][1] == "top"], skin.on_plane((1, 0, 0), (0, 1, 0)))
    for k in range(3):
        y = -1.300 + .085 * k
        slab(st, Q, [(.090, y), (.225, y), (.225, y + .040), (.090, y + .040)], [.010] * 4, "LampDark", .0014, -.004, 3, 1)
        slab(st, Q, [(.086, y - .012), (.229, y - .012), (.229, y + .004), (.086, y + .004)], [.004] * 4, "Chrome", .0060, -.002, 3, 1)


twice(P, slits)
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# the nose: the grille in its dark frame between the lamp houses; under it the painted valance with the chrome blade before it
ZF, ZG = ZONES["bumper_front"], ZONES["grille"]
SN = S.s_nose


def both_blade(P, s0, s1, z0, z1, n=22):
    """The blade over the whole width: the left half from the middle out, and its mirror."""
    way = list(np.linspace(s0, s1, n))
    prof = [(-.012, 0), (.55, .02), (.86, .16), (1, .42), (.96, .66), (.62, .92), (.10, 1), (-.012, 1)]
    out, mid = .050, (z0 + z1) / 2

    def row(i, sx):
        s = way[i]
        x, y, nx, ny = S.outline(s)
        k = 1.0 if i < n - 4 else (.92, .74, .48, .12)[i - (n - 4)]
        return [Vector((sx * (x + nx * (o * out * k if o > 0 else o)), y + ny * (o * out * k if o > 0 else o), lerp(z0, z1, f))) for o, f in prof]
    rows = [row(i, -1) for i in range(n - 1, 0, -1)] + [row(i, 1) for i in range(n)]
    g = Geo()
    g.grid(rows, "Chrome", lambda c: Vector((c.x * .25, c.y * .5, (c.z - mid) * 14)))
    g.shade(50)
    P.geo(g)


def honey(qs):
    """A face's places in the grille's tile from its corners laid flat."""
    W_, H_ = GRILLE
    bx, by = math.floor(min(q[0] for q in qs) / W_ + 1e-6) * W_, math.floor((min(q[1] for q in qs) - .010) / H_ + 1e-6) * H_ + .010
    out = [((q[0] - bx) / (4 * W_), (q[1] - by) / (3 * H_)) for q in qs]
    assert all(-1e-4 <= a <= 1 and -1e-4 <= b <= 1 for a, b in out), ("a grille face is too big", qs)
    return [((512 + 512 * a) / 1024, 176 * b / 1024) for a, b in out]


def grille(D, st, L):
    """The black frame, the cells and the dark behind them; they come off by themselves."""
    st.ring(D, [(L, -.0110), (st.inset(L, .0050), -.0120), (st.inset(L, .0110), -.0300), (st.inset(L, .0115), -.0360)], "Gloss")
    LI = st.inset(L, .0112)
    st.ring(D, [(LI, -.0330), (LI, -.085)], "LampDark", smooth=False)
    st.ladder(D, LI, 16, 6, "LampMesh", lambda q, e, x, f: -.0340, close=False, exact=True, face_uv=honey)
    st.ladder(D, st.inset(LI, -.002), 10, 2, "LampDark", lambda q, e, x, f: -.085, close=False, exact=True)
    k = len(D.f)
    st.ladder(D, st.inset(L, .004), 10, 2, "PanelCavity", lambda q, e, x, f: -.089, close=False)
    for i in range(k, len(D.f)):
        D.f[i].reverse()


P = Part()
skin.skin_part(P, ZF, paint, back="PanelCavity", wall_mat="LampDark", flange=.010)
both_blade(P, 0, S.s_y(-1.900), .418, .512)
st = seat(ZG, whole)
GX = .512                                                          # the grille's half width
L, tags = outline(st, *across([(0, .5140, 0), (GX, .5140, .012), (GX, .7230, .012), (0, .7230, 0)], SN))
GR = Part()
st.opening(GR, L, tags, "Gloss", depth=.010)
grille(GR, st, L)
one = lambda z, h, m, up: slab(st, GR, [(-SN(GX - .006), z), (SN(GX - .006), z), (SN(GX - .006), z + h), (-SN(GX - .006), z + h)], [.002] * 4, m, up, -.036, 16, 1)
one(.6120, .0110, "Chrome", -.0140)                                # one bright bar across the middle
st.ring(GR, [(L, -.002), (st.inset(L, .0010), .0045), (st.inset(L, .0060), .0050), (st.inset(L, .0080), -.0060)], "Chrome")


def marker(cells, pts, mat, rig_=None):
    """A small lamp or reflector lying on the skin, with its lit shell."""
    def one(Q):
        patch(Q, cells, pts, [.006] * 4, mat, .0040, 4)
    twice(P, one)
    if rig_:
        st = seat(cells, along_skin)
        L = np.array([(p.x, p.y) for p in sk.round_poly([Vector(p) for p in pts], [.006] * 4, 3)])
        if sk.area2(L) < 0:
            L = L[::-1]
        st.ladder(rig_, st.inset(L, .003), 4, 2, "LampShell", lambda q, e, x, f: .0072, close=False, exact=True)


marker([fi for fi in left(ZF) if R_ML <= cell(fi)[0] < R_BT and cell(fi)[1] < CI["FC"]], [(SN(x), z) for x, z in ((.430, .3280), (.590, .3280), (.590, .3920), (.430, .3920))], "LensAmber", RIGP["TurnFront"])
fit.absorb(P, LIP_F)
one_sheet(P)
P.build("body_panel_bumper_front", body)
GR.build("body_panel_grille", body)

# rear bumper: the painted valance, its chrome blade, a small clear lamp a side
ZR_ = ZONES["bumper_rear"]
P = Part()
skin.skin_part(P, ZR_, paint, back="PanelCavity", wall_mat="LampDark", flange=.014)
both_blade(P, S.SMAX, S.s_y(1.900), .496, .590)
marker([fi for fi in left(ZR_) if R_ML <= cell(fi)[0] < R_BT and cell(fi)[1] >= CI["SR"]], [(S.s_tail(x), z) for x, z in ((.560, .3900), (.430, .3900), (.430, .4380), (.560, .4380))], "LensWhite", RIGP["Reverse"])
fit.absorb(P, LIP_R)
one_sheet(P)
P.build("body_panel_bumper_rear", body)
PX, PZ, PR = .470, .2450, .034                                     # the tail pipes' middle and radius: they hang under the valance

# boot lid with the black panel between the lamps, a plain bright ring on it; the lip is a part of its own that comes off with the lid
P = Part()
skin.skin_part(P, ZONES["boot"], paint, back="PanelCavity", wall_mat="LampDark")
p_, n_ = hit((0, 4, .705), (0, -1, 0))
g = Geo()
g.lathe([(0, .070), (.010, .070), (.0150, .064), (.0150, .054), (.0090, .050)], "Chrome", p_ - n_ * .002, n_, 24)
g.disc(p_ + n_ * .0070, n_, .051, "Gloss", 24)
g.shade(40)
P.geo(g)
P.build("body_panel_boot", body)
# doors with their glass
DOORS = {"door": ("doorglass_", (-.580, .600), .455, .742, lambda q, hi: .012)}


def side_x(y, z):
    p, _n = hit((3, y, z), (-1, 0, 0))
    return p.x


for nm, (gz, (ya, yb), yh, zh, rad) in DOORS.items():
    DQ, DG = Part(), Part()
    cells = ZONES[gz + "L"]
    hi = max(V[v].dot(LEAN) for fi in cells for v in F[fi][0])
    skin.window(cells, DQ, DG, skin.on_plane((0, 1, 0), LEAN), .003, lambda q: rad(q, hi), "Chrome", .013, .0034, turn=16.0, n=9, rows=3)
    for s, sx in (("L", 1), ("R", -1)):
        P = Part()
        with skin.holes(ZONES[gz + s]):
            skin.skin_part(P, ZONES[nm + "_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
        fit.absorb(P, DQ if sx > 0 else fit.mirror(Part, DQ))
        K = Part()                                               # the round hollow behind the bar
        patch(K, left(ZONES[nm + "_L"]), [(S.s_y(yh + .105 * math.cos(t)), zh + .002 + .030 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 16, False)], [0] * 16, "LampDark", .0012, 8)
        fit.absorb(P, K if sx > 0 else fit.mirror(Part, K))
        g = Geo()
        x0 = side_x(yh, zh)
        g.rbox((sx * (x0 - .020), yh - .078, zh - .012), (sx * (x0 + .0020), yh + .078, zh - .006), "LampDark", .004, 1)        # the hollow under the bar
        g.rbox((sx * (x0 - .010), yh - .080, zh - .012), (sx * (x0 + .022), yh + .080, zh + .016), "Chrome", .010, 1)
        x1 = side_x((ya + yb) / 2, .45)
        lo, hi_ = sorted((sx * (x1 - .115), sx * (x1 - .150)))
        g.box((lo, ya + .16, .430), (hi_, yb - .12, .500), "Dash")                                                             # its card inside
        g.shade(35)
        P.geo(g)
        P.build("body_panel_%s_%s" % (nm, s), body)
        (DG if sx > 0 else fit.mirror(Part, DG)).build("body_panel_%s_%s_glass" % (nm, s), body, lambda p: (p.y, p.z))

# head lamps: a square painted house, in it a deep round well with a sealed beam that looks straight ahead
H, L_ = Part(), Part()
LX, LZ, LR = .645, .6180, .0900
AHEAD = Vector((0, -1, 0))
zl = left(ZONES["headlamp_L"])
st = seat(zl, along_skin)
an = np.linspace(0, 2 * math.pi, 32, False)
L, tags = tagged(st, np.array([(SN(LX + LR * math.cos(t)), LZ + LR * math.sin(t)) for t in an]), flat=True)
st.opening(H, L, tags, "CarPaint", depth=.004)
rim_ = [st.lift(q)[0] for q in L]
N_ = len(rim_)
front = max(p.y for p in rim_) + .012                              # the lamp stands behind the rearmost point of its opening


def hoop(r, y):
    return [Vector((LX + r * math.cos(t), y, LZ + r * math.sin(t))) for t in (math.atan2(p.z - LZ, p.x - LX) for p in rim_)]


g, g2 = Geo(), Geo()
in_ = lambda c: Vector((LX - c.x, -.02, LZ - c.z))
g.grid([rim_, hoop(LR - .002, front)], "Gloss", in_, closed=True)                                      # the well
g.grid([hoop(LR - .002, front), hoop(LR - .005, front - .008), hoop(LR - .011, front - .010), hoop(LR - .015, front - .002)], "Chrome", lambda c: Vector((0, -1, 0)), closed=True)
RB = LR - .015
bowl = [(1, .002), (.82, .022), (.58, .038), (.32, .047), (.14, .050)]
rs = [hoop(RB * k, front + d) for k, d in bowl]
g.grid(rs, "Silver", in_, closed=True)
g.poly(rs[-1], "LampBezel", AHEAD)
g.ball((LX, front + .030, LZ), .013, "LensWhite", 10, 6)                                               # the bulb
g.grid([hoop(LR + .004, front + .006), hoop(LR + .004, front + .066)], "PanelCavity", lambda c: -in_(c), closed=True)
g.poly(hoop(LR + .004, front + .066), "PanelCavity", (0, 1, 0))
g.grid([hoop(LR + .004, front + .006), [p + BACK * .003 for p in rim_]], "PanelCavity", lambda c: -in_(c), closed=True)
g.shade(40)
H.geo(g)
dome = lambda k, up: front - .002 - .016 * (1 - k * k) - up
for geo, mat, up in ((L_, "GlassLamp", 0.0), (g2, "LampShell", -.0040)):
    d = Geo() if geo is L_ else geo
    rs = [hoop(RB * k * (1 if up == 0 else .985), dome(k, up)) for k in (1, .85, .6, .3)]
    d.grid(rs, mat, AHEAD, closed=True)
    d.poly(rs[-1], mat, AHEAD)
    if geo is L_:
        d.shade(60)
        L_.geo(d)
RIGP["Headlight"].geo(g2)
k = Part()                                                       # the house from behind
for fi in zl:
    k.face([k.vert(V[v] + BACK * .020) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(H, k)
one_sheet(H)
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))

# mirrors: a round chrome head on a slim stalk
g = Geo()
MX, MY, MZ = .945, -.520, .955
g.lathe([(-.052, 0), (-.046, .026), (-.026, .048), (0, .056), (.004, .054)], "Chrome", (MX, MY, MZ), (0, 1, 0), 20)
g.disc((MX, MY + .0035, MZ), (0, 1, 0), .0535, "Mirror", 20)
zb = hit((.842, -.500, 3), (0, 0, -1))[0]
g.bar((zb.x, -.500, zb.z - .006), (MX - .018, MY - .014, MZ - .034), .034, .016, "Chrome", (0, 1, 0), .006)
g.rbox((zb.x - .026, -.535, zb.z - .010), (zb.x + .026, -.465, zb.z + .008), "Chrome", .006, 1)
g.shade(45)
cp.side_pair(g, "body_panel_mirror", body)

rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "Brake", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# small parts on the body
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.56, -.735), (.18, -.765), blade=.56)
cp.wiper(d, SG, (-.06, -.775), (-.44, -.745), blade=.48)
for s in (1, -1):
    lo, hi = sorted((s * .36, s * .70))
    d.rbox((lo, 1.800, .225), (hi, 2.000, .325), "Exhaust", .045, 1)
P = Part().geo(d)
P.build("body_details", body)
d = Geo()                                                        # the two tail pipes by themselves: the garage changes them
YP = tail(PX) + .006
for s in (1, -1):
    cp.exhaust_tip(d, (s * PX, YP, PZ), r=PR, length=.090, mat_name="Chrome", N=20)
Part().geo(d).build("body_exhaust", body)
for n_, s in enumerate((1, -1)):
    cp.exhaust_mouth(n_ + 1, (s * PX, YP, PZ), PR, body)

# ---- cabin ----------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL, YF, YS, YR = .220, -.890, .830, 1.240                       # floor, front wall, where the wheel boxes begin, the rear seat's back
XI, XWB = .740, .560
it.poly([(-XI, YF, ZFL), (XI, YF, ZFL), (XI, YS, ZFL), (XWB, YS, ZFL), (XWB, YR, ZFL), (-XWB, YR, ZFL), (-XWB, YS, ZFL), (-XI, YS, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * XI, y, ZFL) for y in (YF, -.78)], [(s * .745, y, .800) for y in (YF, -.78)]], "Interior", (-s, 0, 0))
    it.grid([[(s * XI, y, ZFL) for y in (-.78, 0, .62)], [(s * .790, y, .320) for y in (-.78, 0, .62)]], "Interior", (-s, 0, 0))
    low_ = [(XI, .62), (XI, YS), (XWB, YS), (XWB, YR)]
    it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .80) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
    it.poly([(s * XWB, YS, .80), (s * XI, YS, .80), (s * XI, YR, .80), (s * XWB, YR, .80)], "Interior", (0, 0, 1))
    it.grid([[(s * .745, y, .80) for y in (.62, .95, YR)] + [(s * .670, 1.50, .82)], [(s * x, y, z) for x, y, z in ((.735, .62, .868), (.725, .95, .890), (.680, YR, .902), (.625, 1.55, .905))]], "Interior", (-s, 0, 0))
    it.rbox((s * .770, -.68, .285), (s * .835, .24, .303), "Trim", .006, 1)                                          # sill plate
it.poly([(-.700, YR, ZFL), (.700, YR, ZFL), (.700, YR, .880), (-.700, YR, .880)], "Interior", (0, -1, 0))
it.poly([(-.700, YR, .880), (.700, YR, .880), (.620, 1.55, .892), (.560, 1.76, .904), (.440, 1.790, .908), (-.440, 1.790, .908), (-.560, 1.76, .904), (-.620, 1.55, .892)], "Interior", (0, 0, 1))      # the shelf under the rear window
DX, DZ = .360, .810
cp.dashboard(it, -.870, -.480, DZ, .70, .44, cluster_x=DX)
cp.steering_wheel(it, (DX, -.335, .752), tilt=22.0, r=.185, spokes=3, column=.20)
for s in (1, -1):
    cp.seat(it, s * DX, -.120, .375, w=.51, cushion=.48, back_h=.53, recline=18.0, bolster=.055)
cp.seat(it, 0.0, .700, .385, w=1.06, cushion=.42, back_h=.43, recline=24.0, bench=True)
it.rbox((-.095, -.56, ZFL), (.095, .40, .390), "Dash", .03)
cp.gear_lever(it, 0.0, -.270, .390, h=.13)
cp.rearview_mirror(it, (0.0, -.290, 1.118))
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
for ax0, ax1 in ((-2.20, AXF - RA), (AXF + RA, AXR - RA), (AXR + RA, 2.20)):
    pts = [p for p in half if ax0 - .03 <= p.y <= ax1 + .012 and abs(p.x) > .60]
    pts.sort(key=lambda p: p.y)
    if len(pts) > 1:
        u_.grid([[(-p.x + .004, p.y, p.z + .010) for p in pts], [(p.x - .004, p.y, p.z + .010) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    u_.poly([(-.52, ax - RA, zu), (.52, ax - RA, zu), (.52, ax + RA, zu), (-.52, ax + RA, zu)], "Underbody", (0, 0, -1))
u_.rbox((-.15, -1.62, .130), (.15, -1.12, .190), "Chassis", .03)
u_.rbox((-.11, -1.12, .130), (.11, -.60, .185), "Chassis", .03)
u_.cyl((0, -.55, .150), (0, AXR - .12, .165), .030, "Chassis", 6)
u_.ball((0, AXR, .185), .075, "Chassis", 8, 4)
for s in (1, -1):
    u_.cyl((s * .08, AXR, .185), (s * .64, AXR, WR), .022, "Chassis", 8)
    u_.cyl((s * .45, AXR - .20, .185), (s * .63, AXR, WR - .10), .024, "Chassis", 8)
    u_.cyl((s * .42, AXF, .230), (s * .64, AXF, WR), .020, "Chassis", 8)
    u_.cyl((s * .42, AXF + .16, .185), (s * .63, AXF, WR - .10), .024, "Chassis", 8)
u_.tube([(.18, -1.10, .150), (.22, -.60, .145), (.22, .90, .145), (.36, 1.55, .200), (.45, 1.90, .250)], .028, "Exhaust", 6)
for s in (1, -1):
    u_.tube([(s * .53, 1.98, .270), (s * PX, 2.09, PZ), (s * PX, YP - .07, PZ)], .028, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: five broad straight spokes, a bright outer ring, a plain cap -------------------------------------------------------------
WW, RIM = .225, .1955
af = cw.flange_a(WW)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.008), valve=False,
             disc=dict(r=.135, a=af - .080, th=.020), caliper=dict(mat="RimShade"),
             face=[dict(kind="spokes", n=5, r0=.046, r1=RIM - .008, a0=af - .026, a1=af - .012, w0=.050, w1=.066, th=.022, mat="Rim", side_mat="RimShade", K=3),
                   dict(kind="ring", prof=[(af - .050, 0.0), (af - .050, .066), (af - .024, .066), (af - .020, .050), (af - .020, 0.0)], mat="Rim", N=24),
                   dict(kind="cap", r=.034, a=af - .020, h=.022, mat="Rim", shape="flat"),
                   dict(kind="lugs", n=5, r=.054, a=af - .021, mat="RimDark", size=.008, h=.010, phase=90.0 + 36)])
cw.add_wheels(root, wheel, wheel, .7650, .7680, AXF, AXR)

DIAL = (DX, DZ + .022)                                        # between the dials, and their height (cp.dashboard)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.44)
cg.save(OUT)
