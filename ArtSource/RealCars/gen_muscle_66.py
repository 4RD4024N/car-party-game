"""
muscle-66: a long two-door hardtop of the class of 1966.

  blender -b --python gen_muscle_66.py -- <out .blend>

muscle_66_shell.py holds the outer skin (cargrid.py's grid); here it is divided into parts. What is this car's own: two round lamps one over the
other in a chrome housing that is the wing's front end; a nose that parts the grille into two deep openings with a diamond net; bumpers of full
chrome cut from the skin itself; the rear window sunk between two sails; four slits a side in a painted tail panel; a bright strip along the sill.
No lettering, no signs, no number plates. One texture (muscle-66.png beside the .blend).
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
import muscle_66_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from muscle_66_shell import CI, RI, NX, NR, NC, SK, SILL, AXF, AXR, WR, ZCS, RA

Geo = cp.Geo
NAME = "muscle-66"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None


class Mine(Atlas):
    def _tail(self, s, t):
        """Behind a tail lamp's pane: red, pressed in fine level ribs, a long bright block round the bulb in the middle."""
        rib = .80 + .28 * (np.sin(t * np.pi * 2 * 9) > 0) + .06 * np.sin(s * np.pi * 2 * 46)
        c = np.array((.47, .015, .012)) * rib[..., None]
        block = self._band(s, .40, .62, .010) * self._band(t, .24, .76, .05)
        c = self._mix(c, np.array((.74, .045, .025)) * (.88 + .22 * (np.sin(s * np.pi * 2 * 60) > 0))[..., None], block)
        edge = self._band(s, .385, .635, .006) * self._band(t, .17, .83, .04) - block
        return self._mix(c, (.10, .005, .005), np.clip(edge, 0, 1) * .8)

    def _mesh(self, s, t):
        return super()._mesh(s, t) * .55                          # black plastic, not wire

    def _cooler(self, s, t):
        """The grille: a net of diamonds, CELLS of GRILLE metres in the tile. The holes are cut by the alpha."""
        (W, H), (nx, ny) = GRILLE, CELLS
        x, y = s * nx, t * ny
        fold = lambda v: np.abs((v + .5) % 1 - .5)
        d = np.minimum(fold(x + y), fold(x - y)) * W * H / math.hypot(W, H)          # 0 on a wire's middle
        x_, y_, w, h = 512, 0, 512, 176
        self.alpha[y_:y_ + h, x_:x_ + w] = 1 - self._step(d, .0024, .0009)
        return np.repeat((.13 + .17 * (1 - np.clip(d / .0024, 0, 1)))[..., None], 3, 2) * np.array((.98, 1.0, 1.03))


def smooth_line(pts):
    """A line through (place, value) points without corners, for one place or an array of them."""
    m = cg.Mono(pts) if len(pts) > 2 else None
    return lambda s: (np.interp(s, *zip(*pts)) if m is None else np.vectorize(lambda v: float(m(min(max(v, pts[0][0]), pts[-1][0]))))(s))


GRILLE, CELLS = (.0340, .0320), (10, 6)


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), Silver=((0.62, 0.63, 0.65), 0.0, 0.30),
             LensAmberDeep=((0.66, 0.18, 0.010), 0.0, 0.20), LensSmoke=((0.40, 0.41, 0.43), 0.0, 0.20),
             EngineBlue=((0.075, 0.22, 0.33), 0.0, 0.45), Gloss=((0.010, 0.010, 0.011), 0.0, 0.15), Seat=((0.050, 0.046, 0.044), 0.0, 0.70))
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
skin.sharpen([G[RI["ch"]][c] for c in range(CI["LE"], CI["TE"] + 1)])             # the creases: the side's line, the sill, the belt, the lid's lip
skin.sharpen([G[RI["ml"]][c] for c in range(CI["LE"], CI["TE"] + 1)])             # the bright strip's upper edge
skin.sharpen([G[LAST][c] for c in range(CI["WB"], CI["B1"] + 1)])
skin.sharpen([G[LAST][c] for c in range(CI["RC"], NC)])
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["B1"] + 1)])
for c in ("HR", "WB"):
    skin.sharpen(T[CI[c] - NX])
for i in (7, 8):                                                                    # the sails' inner walls: their foot and their crest
    skin.sharpen([T[c - NX][i] for c in range(CI["BX"], CI["B1"] + 1)])
skin.sharpen(T[CI["BX"] + SILL - NX][:8])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
R_BI, R_LB, R_CH, R_MB, R_MT, R_LI, R_ML, R_GT, R_BT = (RI[k] for k in ("bi", "lb", "ch", "mb", "mt", "li", "ml", "gt", "bt"))
DOOR_R0 = R_LI
C_LID = CI["B1"] + 1                                          # the boot lid begins a hand behind the rear window


def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if r >= R_LB and CI["FC"] <= c < CI["FE"]:
            return "pod" + s
        if R_LB <= r < R_GT and CI["F1"] <= c < CI["FC"]:
            return "grille" + s
        if R_MT <= r < R_BI and CI["F1"] + 1 <= c < CI["FC"]:
            return "slot" + s
        if r < R_LB and c < CI["LE"]:
            return "bumper_front"
        if r < R_LB and c >= CI["TE"]:
            return "bumper_rear"
        if r >= R_GT and c < NX:
            return "bonnet"
        if CI["DF"] <= c < CI["DR"] and r >= DOOR_R0:
            return "door" + s
        if R_LB <= r < R_CH and c >= CI["SR"]:
            return "tailpanel"
        if r >= R_CH and c >= CI["RC"]:
            return "boot"
        return "body"
    if tag == "top":                                             # its rows are the ring's columns, its columns run out from the middle
        cc = r + NX
        if cc < CI["HR"]:
            return "bonnet"
        if CI["WB"] <= cc < CI["WT"] and c < NX - 1:
            return "glass_front"
        if CI["BX"] <= cc < CI["BX"] + SILL and c < 7:
            return "glass_rear"
        return "boot" if cc >= C_LID else "body"
    if 1 <= r < SK - 2 and CI["GS"] <= c < CI["BF"]:
        return "doorglass" + s
    if 1 <= r < SK - 2 and CI["QF"] <= c < CI["BX"]:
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
    """Paint; the bright strip along the sill; the door windows' bright frame."""
    _v, t, r, c, _s = F[fi]
    if t == "ring" and r < R_ML and CI["LE"] <= c < CI["TE"]:
        return "Chrome"
    if t == "side" and CI["DF"] <= c < CI["DR"]:
        if r == 0 or r < SK - 2 and (c >= CI["BF"] or c < CI["GS"]):
            return "Chrome"
    if t == "side" and CI["DR"] <= c < CI["QF"] and r < SK - 2:      # no middle pillar: one bright strip between the two windows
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
OPEN = [fi for z in ("glass_front", "glass_rear", "quarter_L", "quarter_R", "tailpanel", "grille_L", "grille_R", "pod_L", "pod_R") for fi in ZONES[z]]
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
for z, nm, foot, head in (("glass_front", "body_glass_front", T[CI["WB"] - NX][0], T[CI["WT"] - NX][0]), ("glass_rear", "body_glass_rear", T[CI["BX"] + SILL - NX][0], T[CI["BX"] - NX][0])):
    P = Part()
    row_ = [(p.x, p.dot((head - foot).normalized())) for p in T[CI["WB"] - NX]]
    foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
    skin.window(ZONES[z], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .034, "Chrome",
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
_L, _tags = flowing(_st, outline(_st, [_at(*q) for q in ((.560, .978), (1.030, 1.003), (.990, 1.058), (.830, 1.168), (.700, 1.240), (.560, 1.262))], [.012, .012, .014, .060, .060, .012])[0])
_st.opening(Q, _L, _tags, "CarPaint", inside="Interior")
_st.bead(Q, _L, .013, .0034, "Chrome")
_st.ring(Q, [(_st.inset(_L, .011), -.0012), (_st.inset(_L, .024), -.0010)], "Trim")
_st.ladder(P, _st.inset(_L, .022), 8, 3, "Glass", lambda q, e, x, f: -.0016, exact=True)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
glass["body_glass_quarter_L"] = (P, lambda p: (p.y, p.z))
glass["body_glass_quarter_R"] = (fit.mirror(Part, P), lambda p: (p.y, p.z))

# the tail: a black panel sunk into it from side to side in a bright frame; on it one long lamp a side in a chrome frame, the reversing lamp between them
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "Reverse")}
PANE = Part()
FWD = Vector((0, -1, 0))
ST = lambda x: S.SMAX - S.s_tail(x) if x > 0 else 0.0


def frame(Q, st, L, base, top, mat="Chrome", w=.009):
    """A raised frame round an outline, standing on 'base'; what lies in it begins at inset w."""
    st.ring(Q, [(L, base), (L, top - .002), (st.inset(L, .002), top), (st.inset(L, w - .002), top), (st.inset(L, w), top - .006)], mat)


def flat_outline(st, pts, radii, step=.06):
    """As outline(), for a piece that lies free inside an opening."""
    Q, r = [], []
    for (a, b), ra in zip(zip(pts, pts[1:] + pts[:1]), radii):
        n = max(1, int(math.dist(a, b) / step))
        Q += [tuple(lerp(u, v, k / n) for u, v in zip(a, b)) for k in range(n)]
        r += [ra] + [0] * (n - 1)
    L = np.array([(p.x, p.y) for p in sk.round_poly([Vector(p) for p in Q], r, 3)])
    return L if sk.area2(L) > 0 else L[::-1]


def drawn_in(Q, st, rows, c0=0):
    """An opening's outer border drawn back from the neighbouring panels as the panels' own edges are: rows {ring row: up or down}."""
    for v in st.loop:
        r, c = AT[v][:2]
        if r in rows and (c >= c0 or r != R_CH):
            for p in Q.v:
                if (p - V[v]).length < 1e-6:
                    p.z += rows[r] * .0036


SLITS = [(a, b, z0, z1) for a, b in ((.325, .562), (.584, .815)) for z0, z1 in ((.6950, .7330), (.7600, .7980))]


def tail_panel():
    """The painted panel between the boot lid and the bumper, a little sunk in a bright frame; four slits a side, each a lamp in its own frame."""
    st = seat(ZONES["tailpanel"], whole)
    L, tags = outline(st, *across([(0, .6680, 0), (.838, .6680, .026), (.860, .6950, .026), (.848, .8300, .034), (0, .8370, 0)], ST))
    Q = Part()
    st.opening(Q, L, tags, "CarPaint", depth=.008)
    drawn_in(Q, st, {R_LB: 1, R_CH: -1}, CI["RC"] + 1)
    fit.absorb(B, Q)
    st.ring(B, [(L, -.002), (st.inset(L, .0010), .0045), (st.inset(L, .0085), .0050), (st.inset(L, .0105), -.0050)], "Chrome")
    D = -.0165
    st.ring(B, [(st.inset(L, .0100), -.003), (st.inset(L, .0110), D)], "CarPaint", smooth=False)
    st.ladder(B, st.inset(L, .0108), 40, 2, "CarPaint", lambda q, e, x, f: D, exact=True, close=False)
    Q = Part()
    for a, b, z0, z1 in SLITS:
        L = flat_outline(st, [(ST(a), z0), (ST(b), z0), (ST(b), z1), (ST(a), z1)], [.010] * 4)
        I = lambda d: st.inset(L, d)
        frame(Q, st, L, D, .0010, w=.0075)
        st.ring(Q, [(I(.0075), -.0050), (I(.0080), -.0150)], "LampBlack", smooth=False)
        st.ladder(Q, I(.0079), 6, 2, "tail", lambda q, e, x, f: -.0150, exact=True, close=False, uv=lambda a_, f: ATLAS.uv("tail", a_, f))
        st.ladder(PANE, I(.0070), 6, [0, .3, .7, 1], "GlassTail", lambda q, e, x, f: -.0050 + .0025 * (1 - abs(2 * f - 1) ** 2.3), exact=True)
        st.ladder(RIGP["Brake"], I(.0085), 6, 2, "LampShell", lambda q, e, x, f: -.0110, exact=True, close=False)
    fit.absorb(B, Q)
    fit.absorb(B, fit.mirror(Part, Q))


tail_panel()

# the grille: two deep openings, the painted nose between them; their dark hollows stay on the car, the nets with the turn signals come off
SN = S.s_nose
DEEP = .110
st_g = seat(ZONES["grille_L"], whole)
L_G, TAGS_G = outline(st_g, [(SN(.064), .5760), (SN(.130), .5640), (SN(.698), .5600), (SN(.698), .7540), (SN(.400), .7520), (SN(.064), .7350)], [.020, .060, .012, .014, .200, .034])


def openings(Q):
    st_g.opening(Q, L_G, TAGS_G, "CarPaint", depth=.010)
    I = lambda d: st_g.inset(L_G, d)
    st_g.ring(Q, [(L_G, -.002), (I(.0008), .0055), (I(.0095), .0060), (I(.0115), -.0060)], "Chrome")
    st_g.wall(Q, L_G, BACK, [(.0100, .004), (.0140, DEEP)], "Gloss")
    st_g.ladder(Q, I(.0138), 12, 2, "Gloss", lambda q, e, x, f: DEEP, go=BACK, exact=True, close=False)




def nose_side(Q):
    openings(Q)
    drawn_in(Q, st_g, {R_LB: 1, R_GT: -1})


twice(B, nose_side)

# the lamps' housings: their rear edge is the border of the hole in the wing, their front a rounded upright frame
st_p = seat(ZONES["pod_L"], whole)
PC = Vector((.8060, 0, .7080))                                    # the housing's middle
POD = ((.7130, .8960), (.5330, .8890))
RIMP = [V[v].copy() for v in st_p.loop]
g = Geo()
in_pod = lambda c: Vector((PC.x - c.x, 0, PC.z - c.z))
g.grid([[p + in_pod(p).normalized() * .006 + BACK * .004 for p in RIMP], [Vector((lerp(p.x, PC.x, .10), max(p.y, -2.24) + .12, lerp(p.z, PC.z, .10))) for p in RIMP]], "LampDark", in_pod, closed=True)
g.poly([Vector((lerp(p.x, PC.x, .10), max(p.y, -2.24) + .12, lerp(p.z, PC.z, .10))) for p in RIMP], "LampDark", (0, -1, 0))
Q = Part().geo(g)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))


def lamp_mark(cells, y0, y1, z0, z1, mat, rig_):
    """The small lamp on each corner of the car: a bright frame laid on the skin, the lens in it, its lit shell."""
    pts = lambda d: [(S.s_y(y0 + d if y0 < y1 else y0 - d), z0 + d), (S.s_y(y1 - d if y0 < y1 else y1 + d), z0 + d), (S.s_y(y1 - d if y0 < y1 else y1 + d), z1 - d), (S.s_y(y0 + d if y0 < y1 else y0 - d), z1 - d)]
    Q = Part()
    patch(Q, cells, pts(0), [.008] * 4, "Chrome", .0040, 4)
    patch(Q, cells, pts(.0065), [.005] * 4, mat, .0075, 4)
    fit.absorb(B, Q)
    fit.absorb(B, fit.mirror(Part, Q))
    st = seat(cells, along_skin)
    L = flat_outline(st, pts(.009), [.004] * 4)
    st.ladder(rig_, L, 4, 2, "LampShell", lambda q, e, x, f: .0108, close=False, exact=True)


_ring = lambda r0, r1, c0, c1: [fi for fi in left(ZONES["body"]) if F[fi][1] == "ring" and r0 <= cell(fi)[0] < r1 and c0 <= cell(fi)[1] < c1]
lamp_mark(_ring(0, R_BT, CI["A1"], CI["DF"]), -.965, -.800, .2790, .3230, "LensAmber", RIGP["TurnSide"])      # the turn signals' repeater sits in the bright strip



def pinstripe(P, c0, c1, sx=1, d0=0.0, d1=0.0):
    """The thin bright line on the side's crease, from column c0 to c1 (drawn in by d at the ends)."""
    r = RI["ch"]
    pts = [G[r][c] for c in range(c0, c1 + 1)]
    pts[0] = pts[0].lerp(pts[1], d0 / (pts[1] - pts[0]).length)
    pts[-1] = pts[-1].lerp(pts[-2], d1 / (pts[-2] - pts[-1]).length)
    g = Geo()
    g.grid([[Vector((sx * (p.x + o), p.y, p.z + z)) for p in pts] for o, z in ((-.002, -.0042), (.0022, -.0024), (.0022, .0018), (-.003, .0034))], "Chrome", (sx, 0, 0))
    g.shade(60)
    P.geo(g)


for sx in (1, -1):
    pinstripe(B, CI["FE"], CI["DF"], sx, .004, .004)
    pinstripe(B, CI["DR"], CI["TE"] + 1, sx, .004, 0)

# the dark behind the gaps over the two bumpers
for c0, c1 in ((0, CI["LE"]), (CI["TE"], NC - 1)):
    for sx in (1, -1):
        g = Geo()
        pts = []
        for c in range(c0, c1 + 1):
            p, t_ = G[R_LB][c], G[R_LB][min(c + 1, NC - 1)] - G[R_LB][max(c - 1, 0)]
            n_ = Vector((t_.y, -t_.x, 0)).normalized()
            n_ = n_ if n_.dot(Vector((p.x, p.y * .3, 0))) > 0 else -n_
            pts.append((Vector((sx * max(p.x - n_.x * .034, 0), p.y - n_.y * .034, p.z)), Vector((sx * n_.x, n_.y, 0))))
        g.grid([[p + Vector((0, 0, z)) for p, _n in pts] for z in (-.040, .026)], "LampDark", lambda c, q=pts: min(q, key=lambda e: (e[0] - c).length)[1])
        B.geo(g)

# wheel arches: the skin's edge turned in, a liner, the inner wall
AR = []
for ax, c0, cm, c1, row in S.ARCH:
    r1 = RI[row]
    edge = [G[r][c0] for r in range(0, r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
    AR.append((ax, edge))
    for sx in (1, -1):
        e0 = [B.vert((sx * p.x, p.y, p.z)) for p in edge]
        e1 = [B.vert((sx * (p.x - .026), p.y, p.z)) for p in edge]
        e1b = [B.vert((sx * (p.x - .026), p.y, p.z)) for p in edge]
        e2 = [B.vert((sx * .520, ax + (p.y - ax) * 1.02, ZCS[ax] + (p.z - ZCS[ax]) * 1.10)) for p in edge]
        for i in range(len(edge) - 1):
            q = [e0[i], e0[i + 1], e1[i + 1], e1[i]]
            q2 = [e1b[i], e1b[i + 1], e2[i + 1], e2[i]]
            if sx < 0:
                q.reverse()
                q2.reverse()
            m = B.v
            n = (m[q[1]] - m[q[0]]).cross(m[q[2]] - m[q[0]])
            c_ = (m[q[0]] + m[q[2]]) / 2
            if n.dot(Vector((0, ax - c_.y, ZCS[ax] - c_.z))) < 0:
                q.reverse()
            n = (m[q2[1]] - m[q2[0]]).cross(m[q2[2]] - m[q2[0]])
            if n.dot(Vector((0, ax - c_.y, ZCS[ax] - c_.z))) < 0:
                q2.reverse()
            B.face(q, "LampDark", None, False)
            B.face(q2, "LampDark")
            I_ = INF if ax < 0 else INR
            I_.face([I_.vert(m[i_]) for i_ in reversed(q2)], "CarPaint" if ax < 0 else "Underbody")      # the liner's other side
        g = Geo()                                                # the arch's bright moulding, a little proud of the skin
        rows_ = []
        for r_, o_ in ((.0150, -.0010), (.0130, .0038), (-.0040, .0048), (-.0060, -.0300)):
            rows_.append([])
            for p in edge:
                d_ = Vector((0, p.y - ax, p.z - ZCS[ax])).normalized()
                rows_[-1].append(Vector((sx * (p.x + o_), p.y, p.z)) + d_ * r_)
        g.grid(rows_, "Chrome", lambda c, a_=ax, s_=sx: Vector((s_, (a_ - c.y) * .8, (ZCS[a_] - c.z) * .8)))
        g.shade(50)
        B.geo(g)
        inner = [B.v[i] for i in e2]
        for a, b in zip(inner, inner[1:]):
            for flip, mt in ((False, "Underbody"), (True, "CarPaint" if ax < 0 else "Underbody")):
                I_ = B if not flip else INF if ax < 0 else INR
                tri = [I_.vert(a), I_.vert(b), I_.vert((sx * .520, ax, ZCS[ax] - .06))]
                n = (I_.v[tri[1]] - I_.v[tri[0]]).cross(I_.v[tri[2]] - I_.v[tri[0]])
                if (n.x * sx < 0) != flip:
                    tri.reverse()
                I_.face(tri, mt, None, False)


# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ---------------------------------------
Z_BAY, X_BAY, Y_RAD, Y_FW = 0.300, 0.540, -2.010, -0.900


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
    a = rows[0][:3]                                              # on to the nose beside the grille
    sheet(g, [[Vector((p.x, -2.190, min(p.z, .800))) for p in a], a], "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .3)))
    zs = S.HOOD_Z(AXF) - 0.120
    g.cyl((sx * .610, AXF + .02, 0.60), (sx * .610, AXF + .02, zs), 0.096, "CarPaint", 10, r1=0.084, caps=False)
    g.cyl((sx * .610, AXF + .02, zs - .004), (sx * .610, AXF + .02, zs + .004), 0.080, "BeamSteel", 10)
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-.765, -.38, 0, .38, .765)] for y, z in ((.05, .800), (0, .70), (0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, min(p.y + .05, -.850), .820)) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam0 = both_row(lambda c, s: pt(R_GT, c, 0, .150, s) + Vector((0, 0, .004)), 0, CI["FC"])
slam0 = thin(slam0, 11)
slam1 = [Vector((p.x * (0.97 if abs(p.x) > .5 else 1), Y_RAD - .010, .628)) for p in slam0]
sheet(g, [slam0, slam1, [Vector((p.x, p.y, .590)) for p in slam1]], "CarPaint", (0, .5, 1))
for s in (1, -1):                                                # radiator frame, legs, crush cans
    g.box((s * .450, Y_RAD - .016, .300) if s > 0 else (-.560, Y_RAD - .016, .300), (.560, Y_RAD + .012, .624) if s > 0 else (-.450, Y_RAD + .012, .624), "CarPaint")
    lo, hi = sorted((s * .400, s * .490))
    g.box((lo, Y_RAD + .010, .375), (hi, -1.740, .485), "CarPaint")
    g.box((lo + .005, nose(.45) + .150, .414), (hi - .005, Y_RAD - .016, .496), "EngineMetal")
g.box((-.560, Y_RAD - .030, .296), (.560, Y_RAD + .020, .330), "Chassis")
xs = np.linspace(-.610, .610, 9)
fs = g.sweep([Vector((x, nose(x) + .135, .465)) for x in xs], [(0.022, 0.046), (0.004, 0.012), (0.004, -0.012), (0.022, -0.046), (-0.018, -0.046), (-0.018, 0.046)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
g.box((-.690, -2.000, .330), (-.600, -1.900, .490), "Reservoir")
INF.geo(g)
for s in (1, -1):                                                # radiator from the front, the fans from the engine's side
    a, b = sorted((0.0, s * .450))
    picture(INF, "rad", [(a, Y_RAD, .320), (b, Y_RAD, .320), (b, Y_RAD, .592), (a, Y_RAD, .592)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .325), (a, Y_RAD + .045, .325), (a, Y_RAD + .045, .612), (b, Y_RAD + .045, .612)], s < 0)
g = Geo()
g.box((-.440, Y_RAD + .030, .600), (.440, Y_RAD + .050, .630), "EngineBlock")
# the engine: a V8 lengthways, a cover on each bank and the plenum between them
ze = S.HOOD_Z(-1.70) - .095
g.box((-.200, -1.800, .300), (.200, -1.130, ze - .150), "EngineBlue")
g.box((-.150, -1.850, .320), (.150, -1.800, ze - .090), "EngineMetal")
for s in (1, -1):
    lo, hi = sorted((s * .165, s * .330))
    g.rbox((lo, -1.790, ze - .170), (hi, -1.150, ze - .055), "EnginePlastic", .022, 1)
    for k in range(4):
        y = -1.710 + .150 * k
        g.box((min(s * .195, s * .300), y - .030, ze - .057), (max(s * .195, s * .300), y + .030, ze - .040), "Chrome")
g.rbox((-.120, -1.760, ze - .150), (.120, -1.170, ze - .085), "EngineMetal", .020, 1)
g.cyl((0, -1.470, ze - .085), (0, -1.470, ze - .050), .070, "EngineMetal", 12)                      # the carburettor under a round air cleaner
g.cyl((0, -1.470, ze - .050), (0, -1.470, ze + .004), .185, "Chrome", 24)
g.cyl((0, -1.470, ze + .004), (0, -1.470, ze + .014), .190, "Chrome", 24, r1=.176)
g.cyl((0, -1.470, ze + .014), (0, -1.470, ze + .026), .016, "Chrome", 8)
g.tube([(-.08, -1.780, ze - .120), (-.10, -1.900, ze - .110), (-.14, Y_RAD + .06, .600)], .026, "Hose", 8)
g.box((.340, -1.180, .400), (.470, -.980, .620), "Battery")
g.box((-.470, -1.900, .420), (-.310, -1.560, .690), "EnginePlastic")
INF.geo(g)

# ---- behind the rear bumper and under the boot lid
Z_BOOT, XB = 0.450, .540
bg = Geo()
for sx in (1, -1):
    rows = []
    for c in thin(range(C_LID, CI["RC"] + 1), 5):
        e = G[LAST][c]
        rows.append([Vector((sx * e.x + sx * .010, e.y, e.z - .016)), Vector((sx * .660, min(e.y, 2.72), .830)), Vector((sx * XB, min(e.y, 2.71), .790)), Vector((sx * XB, min(e.y, 2.58), Z_BOOT))])
    sheet(bg, rows, "BootLiner", lambda c, sx=sx: Vector((-sx, 0, .5)), other="CarPaint")
    a = rows[0]                                                  # the corner between this side and the front wall
    bg.poly([a[0], a[1], a[2], Vector((sx * XB, a[0].y + .004, .825))], "BootLiner", (0, 1, .2))
b1 = [T[C_LID - NX][i] for i in (0, 4, 7, 10)]
fr = [(-1, q) for q in b1[:0:-1]] + [(1, q) for q in b1]
sheet(bg, [[Vector((s * p.x, p.y - .006, p.z - .016)) for s, p in fr], [Vector((s * min(p.x, XB), p.y + .01, .82)) for s, p in fr],
           [Vector((s * min(p.x, XB), 2.060, Z_BOOT)) for s, p in fr]], "BootLiner", (0, 1, .4))


def lid_edge(c, s):
    return pt(R_CH, c, 0, .012, s) + Vector((0, 0, -.004))


le = [lid_edge(c, 1) for c in range(CI["RC"], CI["R0"] + 1)]
le = le + [Vector((-p.x, p.y, p.z)) for p in le[-2::-1]]
le2 = [Vector((p.x * .97, p.y - .055, p.z - .012)) for p in le]
sheet(bg, [le, le2], "LampDark", (0, -.2, 1))                    # it lies right behind the lid's lower gap: anything lighter shows as a pale line
sheet(bg, [[le2[i] for i in (0, 3, 6, 10, 14, 17, 20)], [Vector((max(-XB, min(XB, le2[i].x)), 2.580, Z_BOOT)) for i in (0, 3, 6, 10, 14, 17, 20)]], "BootLiner", (0, -1, .6))
bg.box((-XB, 2.060, Z_BOOT - .006), (XB, 2.580, Z_BOOT), "BootLiner")


def tail_in(x, z):
    return Vector((x, tail(x) - S.TUCK_R(z) - .045, z))


sheet(bg, [[tail_in(x, z) for x in np.linspace(-.700, .700, 9)] for z in (.400, .470, .580)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    lo, hi = sorted((s * .440, s * .550))
    bg.box((lo, tail(.5) - .140, .520), (hi, tail(.5) - .062, .590), "EngineMetal")
    lo, hi = sorted((s * .700, s * .780))
    bg.box((lo, 2.380, .470), (hi, 2.640, .600), "CarPaint")
fs = bg.sweep([Vector((x, tail(x) - .062, .555)) for x in np.linspace(.640, -.640, 9)], [(.020, .034), (.004, .010), (.004, -.010), (.020, -.034), (-.018, -.034), (-.018, .034)],
              "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
bg.box((-.45, 2.12, .310), (.45, 2.46, .430), "Underbody")
INR.geo(bg)

body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, P in (("L", PANE), ("R", fit.mirror(Part, PANE))):
    P.build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels ---------------------------------------------------------------------------------------------------------------
def bonnet():
    P = Part()
    skin.skin_part(P, ZONES["bonnet"], paint, back="PanelCavity", wall_mat="LampDark", flange=.012, depth=.0165)
    return P


height = lambda x, y: hit((x, y, 3), (0, 0, -1))[0].z
ELL = lambda x, n: max(0.0, 1 - abs(x) ** n) ** (1 / n)


def scoop(P, y0=-1.770, y1=-1.000, wide=(.195, .120), up=((0, .034), (.30, .040), (.62, .022), (1, 0)), split=.013):
    """The bonnet's low scoop: it rises from the sheet, two flat nostrils toward the nose, and runs out before the windscreen."""
    g = Geo()
    ys = [y0 + (y1 - y0) * k for k in (0, .05, .12, .22, .34, .48, .62, .76, .89, 1)]
    us = [math.sin(math.pi / 2 * u) for u in np.linspace(-1, 1, 17)]
    lift = cg.Mono(list(up))

    def section(y, shrink=0.0, sink=0.0):
        k = (y - y0) / (y1 - y0)
        w = lerp(*wide, sm(k)) - shrink
        h = lift(k) - shrink
        return [Vector((u * w, y - .022 * ELL(u, 3.2) * (1 - k), height(u * w, y) - .003 + max(h, 0) * ELL(u, 3.0) - sink)) for u in us]
    g.grid([section(y) for y in ys], "CarPaint", lambda c: Vector((c.x * 2, -.1, .5)))
    lip, inner = section(y0), section(y0 + .003, .006)
    g.grid([lip, inner], "CarPaint", (0, -1, .2), smooth=False)
    g.grid([inner, section(y0 + .09, .006)], "LampDark", lambda c: Vector((-c.x, 0, -1)))
    g.poly(section(y0 + .088, .006), "LampDark", (0, -1, 0))
    g.grid([[Vector((p.x, p.y, height(p.x, p.y) + .0022)) for p in section(y)] for y in (y0 + .002, y0 + .09)], "LampDark", (0, 0, 1))
    if split:
        z = height(0, y0)
        g.box((-split, y0 - .016, z - .004), (split, y0 + .09, z + lift(0) - .006), "CarPaint")
    g.shade(45)
    P.geo(g)
    return P


P = scoop(bonnet())
one_sheet(P)
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

ZF = ZONES["bumper_front"]


def honey(qs):
    """A face's places in the grille's tile from its corners laid flat."""
    (W_, H_), (nx_, ny_) = GRILLE, CELLS
    bx, by = math.floor(min(q[0] for q in qs) / W_ + 1e-6) * W_, math.floor((min(q[1] for q in qs) - .010) / H_ + 1e-6) * H_ + .010
    out = [((q[0] - bx) / (nx_ * W_), (q[1] - by) / (ny_ * H_)) for q in qs]
    assert all(-1e-4 <= a <= 1 and -1e-4 <= b <= 1 for a, b in out), ("a grille face is too big", qs)
    return [((512 + 512 * a) / 1024, 176 * b / 1024) for a, b in out]


AHEAD = Vector((0, -1, 0))
PROUD = .016                                                     # the bumpers stand this far out of the skin they are cut from
st_s = seat(ZONES["slot_L"], whole)
L_S, TAGS_S = outline(st_s, [(SN(.200), .4180), (SN(.668), .4180), (SN(.692), .4440), (SN(.692), .4900), (SN(.225), .4900)], [.012, .016, .016, .012, .014])


def front_bumper(mat="Chrome", PROUD=PROUD):
    """The bumper, cut from the skin and standing PROUD of it (0: a pan flush with the wings), a long dark slot on each side of the middle."""
    P = Part()
    with skin.holes(ZONES["slot_L"] + ZONES["slot_R"]):
        skin.skin_part(P, ZF, mat, back="PanelCavity", wall_mat=mat, lift=PROUD, depth=PROUD + .014)

    def hollow(Q):
        st_s.opening(Q, L_S, TAGS_S, mat, depth=.014, level=PROUD)
        I = lambda d: st_s.inset(L_S, d)
        st_s.ring(Q, [(I(.0005), PROUD - .010), (I(.0040), PROUD - .085)], "LampDark", smooth=False)
        st_s.ladder(Q, I(.0035), 12, 2, "LampDark", lambda q, e, x, f: PROUD - .085, close=False, exact=True)
        k = len(Q.f)
        st_s.ladder(Q, L_S, 8, 2, "PanelCavity", lambda q, e, x, f: PROUD - .088, close=False, exact=True)
        for i in range(k, len(Q.f)):
            Q.f[i].reverse()
    twice(P, hollow)
    return one_sheet(P) or P


front_bumper().build("body_panel_bumper_front", body)

# the nets: each in a thin bright frame deep in its opening, the turn signal at its outer end
GR = Part()
NET = -.048


def net(Q):
    L = flat_outline(st_g, [(SN(.118), .5960), (SN(.180), .5880), (SN(.672), .5850), (SN(.672), .7300), (SN(.400), .7280), (SN(.118), .7120)], [.016, .050, .012, .012, .150, .022])
    I = lambda d: st_g.inset(L, d)
    st_g.ring(Q, [(L, NET - .030), (L, NET), (I(.0015), NET + .002), (I(.0065), NET + .002), (I(.0080), NET - .004)], ["Gloss", "Chrome", "Chrome", "Chrome"])
    st_g.ladder(Q, I(.0070), 14, 3, "LampMesh", lambda q, e, x, f: NET - .003, close=False, exact=True, face_uv=honey)
    st_g.ladder(Q, L, 10, 2, "LampDark", lambda q, e, x, f: NET - .030, close=False, exact=True)
    k = len(Q.f)
    st_g.ladder(Q, L, 10, 2, "PanelCavity", lambda q, e, x, f: NET - .034, close=False, exact=True)
    for i in range(k, len(Q.f)):
        Q.f[i].reverse()
    pts = lambda d: [(SN(.520 + d), .6170 + d), (SN(.650 - d), .6170 + d), (SN(.650 - d), .6980 - d), (SN(.520 + d), .6980 - d)]
    L = flat_outline(st_g, pts(0), [.020] * 4)
    I = lambda d: st_g.inset(L, d)
    st_g.ring(Q, [(L, NET - .006), (L, NET + .020), (I(.0060), NET + .022), (I(.0080), NET + .018)], ["Gloss", "Gloss", "Gloss"])
    st_g.ring(Q, [(I(.0075), NET + .018), (I(.0085), NET + .023), (I(.0125), NET + .023), (I(.0140), NET + .019)], "Chrome")
    lens = lambda q, e, x, f: NET + .0195 + .0035 * (1 - abs(2 * f - 1) ** 2.3)
    st_g.ladder(Q, I(.0135), 6, [0, .2, .5, .8, 1], "LensWhite", lens, close=False, exact=True)
    if not RIGP["TurnFront"].f:
        st_g.ladder(RIGP["TurnFront"], I(.0145), 6, [0, .2, .5, .8, 1], "LampShell", lambda q, e, x, f: lens(q, e, x, f) + .0032, close=False, exact=True)


twice(GR, net)
GR.build("body_panel_grille", body)

# rear bumper: cut from the skin as the front one, the reversing lamps low in it
ZR_ = ZONES["bumper_rear"]


def rear_bumper(mat="Chrome", proud=PROUD):
    P = Part()
    skin.skin_part(P, ZR_, mat, back="PanelCavity", wall_mat=mat, lift=proud, depth=proud + .014)

    def lamp(Q):
        st = seat(ZR_, whole)
        L = flat_outline(st, [(ST(.320), .4740), (ST(.450), .4740), (ST(.450), .5120), (ST(.320), .5120)], [.008] * 4)
        I = lambda d: st.inset(L, d)
        st.ring(Q, [(L, proud - .003), (I(.001), PROUD + .0050), (I(.006), PROUD + .0050), (I(.0075), PROUD + .0015)], "Gloss")
        st.ladder(Q, I(.0070), 4, 2, "LensWhite", lambda q, e, x, f: PROUD + .0025, close=False, exact=True)
        if not RIGP["Reverse"].f:
            st.ladder(RIGP["Reverse"], I(.0080), 4, 2, "LampShell", lambda q, e, x, f: PROUD + .0058, close=False, exact=True)
    twice(P, lamp)
    return one_sheet(P) or P


rear_bumper().build("body_panel_bumper_rear", body)
PX, PZ = .540, .3300                                             # the tail pipes: one a side, under the bumper

P = Part()
skin.skin_part(P, ZONES["boot"], paint, back="PanelCavity", wall_mat="LampDark", flange=.014)      # without the flange the sky shows through its gap
P.build("body_panel_boot", body)
# doors with their glass
DOORS = {"door": ("doorglass_", (-.700, .500), .400, .8420, lambda q, hi: .012)}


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
        K = Part()                                               # the handle: a bright bar on two feet, the button behind it
        kg = Geo()
        at_ = lambda y, o: Vector((side_x(y, zh) + o, y, zh))
        kg.bar(at_(yh - .075, .022), at_(yh + .040, .022), .016, .010, "Chrome", (0, 0, 1), .003)
        for y in (yh - .066, yh + .032):
            kg.bar(at_(y, -.004), at_(y, .022), .018, .014, "Chrome", (0, 0, 1), .003)
        kg.lathe([(-.002, .0105), (.008, .0105), (.010, .008), (.010, 0)], "Chrome", at_(yh + .070, 0), (1, 0, 0), 14)
        a_, b_ = Vector((0, -.372, .972)), Vector((0, -.250, 1.236))      # the small front pane's bright post
        a_.x, b_.x = side_x(a_.y, a_.z) + .002, side_x(b_.y, b_.z) + .002
        kg.bar(a_, b_, .014, .012, "Chrome", (1, 0, .4), .003)
        kg.shade(40)
        K.geo(kg)
        fit.absorb(P, K if sx > 0 else fit.mirror(Part, K))
        pinstripe(P, CI["DF"], CI["DR"], sx, .004, .004)
        g = Geo()
        x1 = side_x((ya + yb) / 2, .45)
        lo, hi_ = sorted((sx * (x1 - .115), sx * (x1 - .150)))
        g.box((lo, ya + .16, .430), (hi_, yb - .12, .500), "Dash")                                                             # its card inside
        g.shade(35)
        P.geo(g)
        P.build("body_panel_%s_%s" % (nm, s), body)
        (DG if sx > 0 else fit.mirror(Part, DG)).build("body_panel_%s_%s_glass" % (nm, s), body, lambda p: (p.y, p.z))

# head lamps: two sealed beams a side, one over the other in a chrome housing
H, L_ = Part(), Part()
LR = .0775
YF_ = lambda x, z: -2.3080 + .11 * (x - .713) + .16 * max(0.0, z - .80)              # the housing's front


def pod():
    """From the hole in the wing forward to a rounded frame, over its edge and in again to a bright plate."""
    (x0, x1), (z0, z1) = POD
    poly = np.array([(p.x, p.y) for p in sk.round_poly([Vector(p) for p in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))], [.050, .070, .075, .045], 8)])
    c = np.array((PC.x, PC.z))

    def ray(p):
        d = np.array((p.x, p.z)) - c
        best = None
        for a, b in zip(poly - c, np.roll(poly, -1, 0) - c):
            e = b - a
            den = d[0] * e[1] - d[1] * e[0]
            if abs(den) < 1e-12:
                continue
            t, u = (a[0] * e[1] - a[1] * e[0]) / den, (a[0] * d[1] - a[1] * d[0]) / den
            if t > 0 and -1e-6 <= u <= 1 + 1e-6:
                best = t if best is None else min(best, t)
        return c + d * best
    rim = []                                                     # the border with points between far neighbours
    for a, b in zip(RIMP, RIMP[1:] + RIMP[:1]):
        n = max(1, int(math.ceil(max((b - a).length / .030, np.linalg.norm(ray(b) - ray(a)) / .023))))
        rim += [a.lerp(b, k / n) for k in range(n)]
    F0 = [ray(p) for p in rim]

    def loop(d, dy):
        out = []
        for q in F0:
            r = q + (c - q) / np.linalg.norm(c - q) * d
            out.append(Vector((r[0], YF_(*r) + dy, r[1])))
        return out
    back_ = [p + in_pod(p).normalized() * .003 for p in rim]
    g = Geo()
    out_ = lambda q: -in_pod(q)
    g.grid([[p + BACK * .016 for p in back_], back_, [p.lerp(q, .5) for p, q in zip(back_, loop(-.001, .014))], loop(0, .012), loop(.003, .003), loop(.008, 0)], "Chrome", out_, closed=True)
    g.grid([loop(.008, 0), loop(.013, .002), loop(.017, .022)], "Chrome", lambda q: in_pod(q) + Vector((0, -.05, 0)), closed=True)
    plate = loop(.0165, .022)
    g.poly(plate, "Chrome", (0, -1, 0))
    g.poly([p + BACK * .014 for p in back_], "PanelCavity", BACK)
    g.shade(42)
    H.geo(g)


pod()


def sealed_beam(LX, LZ):
    front = YF_(LX, LZ) + .008
    N_ = 28

    def hoop(r, y):
        return [Vector((LX + r * math.cos(2 * math.pi * i / N_), y, LZ + r * math.sin(2 * math.pi * i / N_))) for i in range(N_)]
    g, g2, g3 = Geo(), Geo(), Geo()
    in_ = lambda c: Vector((LX - c.x, -.02, LZ - c.z))
    g.grid([hoop(LR, front + .020), hoop(LR, front + .004)], "Chrome", lambda c: -in_(c), closed=True)
    g.grid([hoop(LR, front + .004), hoop(LR - .003, front - .002), hoop(LR - .007, front - .002), hoop(LR - .010, front + .010)], "Chrome", lambda c: AHEAD, closed=True)
    RB = LR - .010
    rs = [hoop(RB * k, front + d) for k, d in ((1, .006), (.84, .0085), (.60, .0105), (.32, .0120), (.14, .0125))]
    g.grid(rs, "Silver", in_, closed=True)
    g.poly(rs[-1], "LampBezel", AHEAD)
    g.ball((LX, front + .0085, LZ), .009, "LensWhite", 8, 5)
    g.shade(40)
    H.geo(g)
    for d, mat, up, k0 in ((g2, "GlassLamp", 0.0, 1.0), (g3, "LampShell", .0040, .985)):
        rs = [hoop(RB * k * k0, front + .006 - .014 * (1 - k * k) - up) for k in (1, .8, .5, .2)]
        d.grid(rs, mat, AHEAD, closed=True)
        d.poly(rs[-1], mat, AHEAD)
    g2.shade(60)
    L_.geo(g2)
    RIGP["Headlight"].geo(g3)


for z in (.7885, .6285):
    sealed_beam(.8060, z)
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))

# mirrors: a round chrome head on a slim stalk
g = Geo()
MX, MY, MZ = .905, -.600, 1.030
g.lathe([(-.034, 0), (-.031, .028), (-.020, .048), (0, .056), (.004, .054)], "Chrome", (MX, MY, MZ), (0, 1, 0), 20)
g.disc((MX, MY + .0035, MZ), (0, 1, 0), .0535, "Mirror", 20)
zb = hit((.850, -.580, 3), (0, 0, -1))[0]
g.bar((zb.x, -.580, zb.z - .006), (MX - .018, MY - .014, MZ - .034), .034, .016, "Chrome", (0, 1, 0), .006)
g.rbox((zb.x - .020, -.612, zb.z - .014), (zb.x + .020, -.548, zb.z + .008), "Chrome", .006, 1)
g.shade(45)
cp.side_pair(g, "body_panel_mirror", body)

rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# small parts on the body
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.56, -.700), (.18, -.768), blade=.52)
cp.wiper(d, SG, (-.06, -.775), (-.44, -.735), blade=.46)
for s in (1, -1):
    lo, hi = sorted((s * .36, s * .70))
    d.rbox((lo, 2.180, .225), (hi, 2.420, .320), "Exhaust", .045, 1)
Part.swatch("ChromeDark")                                         # (the garage's round pipes are drawn with it)
d.shade(35)
c0 = T[CI["HR"] - NX][0]                                         # the air slots in the cowl
for k in range(3):
    y = c0.y + .060 + .026 * k
    for s in (1, -1):
        lo, hi = sorted((s * .030, s * .400))
        z = hit((s * .2, y, 3), (0, 0, -1))[0].z
        d.box((lo, y, z - .004), (hi, y + .012, z + .0030), "LampDark")
P = Part().geo(d)
P.build("body_details", body)
d = Geo()                                                        # the tail pipes by themselves: the garage changes them
YP = 2.7350


def round_tip(g, x, y, z, r, length):
    """A round tail pipe pointing back, cut square; the dark inside."""
    g.lathe([(-length, r * .92), (-.012, r), (0, r), (0, r - .0045), (-.004, r - .0055)], "Chrome", (x, y, z), BACK, 20)
    g.lathe([(-.004, r - .0055), (-length * .8, r - .0070), (-length * .8, 0)], "Underbody", (x, y, z), BACK, 20)


for s in (1, -1):
    round_tip(d, s * PX, YP, PZ, .0320, .200)
Part().geo(d).build("body_exhaust", body)
for n_, x in enumerate((-PX, PX)):
    cp.exhaust_mouth(n_ + 1, (x, YP, PZ), .029, body)

# ---- cabin ----------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL, YF, YS, YR = .230, -.880, .980, 1.250                       # floor, front wall, where the wheel boxes begin, the rear seat's back
XI, XWB = .740, .560
it.poly([(-XI, YF, ZFL), (XI, YF, ZFL), (XI, YS, ZFL), (XWB, YS, ZFL), (XWB, YR, ZFL), (-XWB, YR, ZFL), (-XWB, YS, ZFL), (-XI, YS, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * XI, y, ZFL) for y in (YF, -.76)], [(s * .745, y, .800) for y in (YF, -.76)]], "Interior", (-s, 0, 0))
    it.grid([[(s * XI, y, ZFL) for y in (-.76, 0, .62)], [(s * .790, y, .320) for y in (-.76, 0, .62)]], "Interior", (-s, 0, 0))
    low_ = [(XI, .62), (XI, YS), (XWB, YS), (XWB, YR)]
    it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .80) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
    it.poly([(s * XWB, YS, .80), (s * XI, YS, .80), (s * XI, YR, .80), (s * XWB, YR, .80)], "Interior", (0, 0, 1))
    it.grid([[(s * .745, y, .80) for y in (.62, .95, YR)] + [(s * .640, 1.38, .82)], [(s * x, y, z) for x, y, z in ((.760, .62, .920), (.750, .95, .945), (.700, YR, .950), (.640, 1.38, .950))]], "Interior", (-s, 0, 0))
    it.rbox((s * .770, -.68, .285), (s * .835, .24, .303), "Trim", .006, 1)                                          # sill plate
it.poly([(-.700, YR, ZFL), (.700, YR, ZFL), (.700, YR, .900), (-.700, YR, .900)], "Interior", (0, -1, 0))
it.poly([(-.700, YR, .900), (.700, YR, .900), (.640, 1.38, .930), (.560, 1.470, .950), (.440, 1.480, .952), (-.440, 1.480, .952), (-.560, 1.470, .950), (-.640, 1.38, .930)], "Interior", (0, 0, 1))      # the shelf under the rear window
DX, DZ = .370, .845
cp.dashboard(it, -.880, -.490, DZ, .70, .44, cluster_x=DX)
cp.steering_wheel(it, (DX, -.335, .782), tilt=22.0, r=.185, spokes=3, column=.20)
for s in (1, -1):
    cp.seat(it, s * DX, -.080, .395, w=.51, cushion=.48, back_h=.53, recline=18.0, bolster=.055)
cp.seat(it, 0.0, .760, .405, w=1.06, cushion=.42, back_h=.43, recline=24.0, bench=True)
it.rbox((-.095, -.56, ZFL), (.095, .40, .390), "Dash", .03)
cp.gear_lever(it, 0.0, -.270, .390, h=.13)
cp.rearview_mirror(it, (0.0, -.400, 1.180))
it.to_object("body_interior", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
zu = .210
half = []
for c in range(NC):
    p = G[0][c]
    if p is None:
        continue
    half.append(p)
ys = sorted({round(p.y, 3) for p in half})
for ax0, ax1 in ((-2.03, AXF - RA), (AXF + RA, AXR - RA), (AXR + RA, 2.58)):
    pts = [p for p in half if ax0 - .03 <= p.y <= ax1 + .012 and abs(p.x) > .60]
    pts.sort(key=lambda p: p.y)
    if len(pts) > 1:
        u_.grid([[(-p.x + .004, p.y, p.z + .010) for p in pts], [(p.x - .004, p.y, p.z + .010) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    u_.poly([(-.52, ax - RA, zu), (.52, ax - RA, zu), (.52, ax + RA, zu), (-.52, ax + RA, zu)], "Underbody", (0, 0, -1))
for y, z0, z1, d_ in ((AXF - RA, zu, .310, -1), (AXR + RA, zu, .355, 1)):      # the steps up to the nose and the tail
    u_.poly([(-.52, y, z0), (.52, y, z0), (.60, y, z1), (-.60, y, z1)], "Underbody", (0, d_, 0))
u_.rbox((-.15, -1.62, .130), (.15, -1.12, .190), "Chassis", .03)
u_.rbox((-.11, -1.12, .130), (.11, -.60, .185), "Chassis", .03)
u_.cyl((0, -.55, .150), (0, AXR - .12, .165), .030, "Chassis", 6)
u_.ball((0, AXR, .185), .075, "Chassis", 8, 4)
for s in (1, -1):
    u_.cyl((s * .08, AXR, .185), (s * .64, AXR, WR), .022, "Chassis", 8)
    u_.cyl((s * .45, AXR - .20, .185), (s * .63, AXR, WR - .10), .024, "Chassis", 8)
    u_.cyl((s * .42, AXF, .230), (s * .64, AXF, WR), .020, "Chassis", 8)
    u_.cyl((s * .42, AXF + .16, .185), (s * .63, AXF, WR - .10), .024, "Chassis", 8)
u_.tube([(.18, -1.10, .150), (.22, -.60, .145), (.22, .95, .145), (.36, 1.65, .200), (.45, 2.20, .270)], .028, "Exhaust", 6)
for s in (1, -1):
    u_.tube([(s * .52, 2.41, .275), (s * PX, 2.48, PZ - .01), (s * PX, YP - .15, PZ)], .030, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: five short broad spokes, a bright trim ring round them, a small domed cap -----------------
RIM = .1850


def wheel(WW):
    af = cw.flange_a(WW)
    return dict(R=WR, W=WW, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.008), valve=False,
                disc=dict(r=.108, a=af - .090, th=.020), caliper=dict(mat="RimShade"),
                face=[dict(kind="ring", prof=[(af - .001, RIM + .004), (af + .006, RIM - .004), (af + .004, RIM - .016), (af - .012, RIM - .028), (af - .032, RIM - .032)], mat="Rim", N=36),
                      dict(kind="disc", prof=[(af - .034, 0.0), (af - .034, .042), (af - .028, .058), (af - .020, .080), (af - .020, .120), (af - .034, RIM - .030)],
                           th=.012, mat="RimShade", N=30, holes=dict(n=5, shape="trap", r0=.074, r1=.140, w0=.012, w1=.036, fillet=.009, phase=90.0), wall="RimDark"),
                      dict(kind="disc", prof=[(af - .064, .060), (af - .064, .150)], th=.002, mat="LampDark", N=20),      # the dark behind the openings
                      dict(kind="cap", r=.034, a=af - .034, h=.026, mat="Rim", shape="dome", N=20),
                      dict(kind="lugs", n=5, r=.056, a=af - .030, mat="Rim", size=.009, h=.012, phase=90.0 + 36)])


WW = .215
cw.add_wheels(root, wheel(WW), wheel(.225), .7520, .7620, AXF, AXR)

DIAL = (DX, DZ + .022)                                        # between the dials, and their height (cp.dashboard)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.44)
cg.save(OUT)
