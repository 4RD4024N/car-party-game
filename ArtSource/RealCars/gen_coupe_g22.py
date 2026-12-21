"""
The coupe-g22: the proportions of the big-grilled coupe of 2020 with a face and a tail of its own, after a picture the user drew up:

  blender -b --python gen_coupe_g22.py -- <out .blend>

coupe_g22_shell.py holds the outer skin (cargrid.py's grid); here it is divided into parts. What is this car's own: one wide six-cornered
grille in a bright frame with an invented shield on it, a black opening under it that runs out into slatted intakes at the corners, each held
by a painted blade, a bar and a wedge; lamps with one light line and two strokes; a tail lamp from wing to wing with a red line across the
boot lid (no gap is drawn through it); a black lower part with six-cornered tips and a finned diffuser. No lettering. One texture
(coupe-g22.png beside the .blend).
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
import coupe_g22_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from coupe_g22_shell import CI, RI, NX, NR, NC, SK, JS, AXF, AXR, WR, ZC, RA

Geo = cp.Geo
NAME = "coupe-g22"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None


class Mine(Atlas):
    def _lamp(self, s, t):
        """The head lamp's floor: black, a few fine ribs; the light comes from the guides and the two lenses."""
        c = np.full(s.shape + (3,), .012)
        return self._mix(c, (.030, .031, .034), self._band((t * 9) % 1, .1, .45, .2) * self._band(t, .08, .92, .05))

    def _tail(self, s, t):
        """s 0 the lamp's outer end, 1 the car's middle; TAIL_LINES says where the red lines run."""
        rib = self._prisms(s * 9, t, 10)
        c = np.array((.034, .006, .008)) * (.85 + .2 * rib)[..., None]
        for (a, b), mid, half, _lit in TAIL_LINES:
            if b < .2:                                           # the upright is a solid piece of its own
                continue
            m, h = smooth_line(mid)(s), smooth_line(half)(s)
            on = self._band(s, a, b, .004) * (1 - self._step(np.abs(t - m), h, .05))
            c = self._mix(c, (.95, .050, .035), on)
            c = self._mix(c, (1.0, .20, .15), on * (1 - self._step(np.abs(t - m), h * .5, .04)) * .6)
        c = self._mix(c, np.array((.085, .030, .012)) * rib[..., None], self._band(s, .16, .29, .004) * self._band(t, .50, .60, .02))
        return self._mix(c, np.array((.16, .155, .16)) * rib[..., None], self._band(s, .41, .52, .004) * self._band(t, .12, .25, .02))

    def _mesh(self, s, t):
        return super()._mesh(s, t) * .55                          # black plastic, not wire

    def _cooler(self, s, t):
        """The grille: long flat cells, GRILLE metres to a pair of columns and a row; two pairs by three rows fill the tile. The holes are cut by the alpha."""
        W, H = GRILLE
        x, y = s * 2 * W, t * 3 * H
        def cell(x0, y0):
            gx, gy = (x - x0 + W / 2) % W - W / 2, (y - y0 + H / 2) % H - H / 2
            # how far inside a cell with level edges and slanted ends: half height H / 2, its ends' tips W / 3 out
            return np.minimum(H / 2 - np.abs(gy), (W / 3 - np.abs(gx) - np.abs(gy) * (W / 6) / (H / 2)) * .80), gy
        (d0, g0), (d1, g1) = cell(0, 0), cell(W / 2, H / 2)
        d, gy = np.maximum(d0, d1), np.where(d0 > d1, g0, g1)
        x_, y_, w, h = 512, 0, 512, 176
        self.alpha[y_:y_ + h, x_:x_ + w] = 1 - self._step(d, .0040, .0016)
        c = np.repeat(np.where(gy > 0, .012, .062)[..., None], 3, 2)
        return self._mix(c, (.085, .088, .094), (1 - self._step(d, .0014, .0016)) * .8)


def smooth_line(pts):
    """A line through (place, value) points without corners, for one place or an array of them."""
    m = cg.Mono(pts) if len(pts) > 2 else None
    return lambda s: (np.interp(s, *zip(*pts)) if m is None else np.vectorize(lambda v: float(m(min(max(v, pts[0][0]), pts[-1][0]))))(s))


GRILLE = (.225, .0385)
# the tail lamp's red lines: (from, to), [(place along, middle's height)...], [(place along, half its thickness)...], lit with the brakes
TAIL_LINES = [((.125, .66), [(.12, .24), (.21, .24), (.31, .42), (.66, .42)], [(.12, .115), (.22, .10), (.31, .065), (.66, .045)], True),
              ((.095, .165), [(0, .50), (1, .50)], [(0, .37), (1, .37)], True),
              ((.30, 1.01), [(.30, .665), (.70, .60), (.78, .52), (1, .50)], [(.30, .035), (.66, .055), (.78, .17), (1, .22)], True),
              ((.190, .31), [(.19, .90), (.215, .76), (.31, .70)], [(0, .018), (1, .018)], False),
              ((.225, .31), [(.225, .90), (.25, .70), (.31, .645)], [(0, .018), (1, .018)], False)]


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50),
             LensAmberDeep=((0.66, 0.18, 0.010), 0.0, 0.20), LensSmoke=((0.40, 0.41, 0.43), 0.0, 0.20),
             Gloss=((0.010, 0.010, 0.011), 0.0, 0.15), Seat=((0.055, 0.055, 0.060), 0.0, 0.70))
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
R_BI, R_LB, R_CH, R_MB, R_MT, R_LI, R_ML = (RI[k] for k in ("bi", "lb", "ch", "mb", "mt", "li", "ml"))
DOOR_R0 = R_LI + 1
C_GR = CI["FG"] + 1                                               # the grille's cells end here


def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if R_ML <= r < R_LB and c < C_GR:
            return "grille"
        if r < R_LB and c < CI["A0"] or r < R_CH and c < CI["FG"]:
            return "bumper_front"
        if r < R_BI and c >= CI["B1"]:
            return "bumper_rear"
        if R_LB <= r < R_CH and c < CI["LE"]:
            return "headlamp" + s
        if r >= R_CH and c < NX:
            return "bonnet"
        if CI["DF"] <= c < CI["DR"] and r >= DOOR_R0:
            return "door" + s
        if R_LB <= r < R_CH and CI["SR"] <= c:
            return "taillamp"
        if c >= CI["RC"]:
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
    if 1 <= r < SK - 2 and CI["DR"] + 1 <= c < CI["BX"]:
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
    """Paint; the dark sill edge, the bumpers' black feet; the belt's seal, the black between the side windows, the cowl."""
    _v, t, r, c, _s = F[fi]
    if t == "ring" and (r < R_LI or r < R_LI + 1 and c >= CI["B1"]):
        return "TrimGrey"
    if t == "top" and r + NX == CI["HR"]:
        return "Trim"
    if t == "side":
        if r == 0 and CI["DF"] <= c < CI["BX"]:
            return "Gloss"
        if 1 <= r < SK - 2 and (CI["BF"] <= c < CI["DR"] + 1 or CI["DF"] <= c < CI["GS"]):
            return "Gloss"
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
OPEN = [fi for z in ("glass_front", "glass_rear", "quarter_L", "quarter_R", "taillamp") for fi in ZONES[z]] + \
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
_hi = max(V[v].dot(LEAN) for fi in ZONES["quarter_L"] for v in F[fi][0])
skin.window(left(ZONES["quarter_L"]), Q, P, skin.on_plane((0, 1, 0), LEAN), .003, lambda q: .014 if q[0] < .9 else .050 if q[1] > _hi - .13 else .022, "Gloss", .013, .0034, band=.004, turn=16.0, n=8, rows=3)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
glass["body_glass_quarter_L"] = (P, lambda p: (p.y, p.z))
glass["body_glass_quarter_R"] = (fit.mirror(Part, P), lambda p: (p.y, p.z))

# tail lamps: one piece from wing to wing, a red line across the lid, a thick hooked one in each end
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse")}
RIGR = {k: Part() for k in ("Brake", "TurnRear", "Reverse")}      # (these are made for both sides at once)
BED = .0130                                                       # how far behind its pane the tail lamp's coloured fields lie
PANES = {1: Part(), -1: Part()}
LID = Part()


def tail_lamp(Q):
    st = seat(ZONES["taillamp"], whole)
    U = st.P[:, 0].max()
    L, tags = st.rounded(1e-5, lambda q: .012 if abs(q[0]) < .5 * U else .030 if q[1] > .86 else .062)
    lid = lambda q: abs(q[0]) < S.SMAX - S.col_s(CI["RC"], q[1]) + .002        # the middle's edge is the boot lid's
    L, tags = flowing(st, L, .45)
    st.opening(Q, L, tags, "CarPaint", depth=.012, only=lambda q: not lid(q))
    st.opening(LID, L, tags, "CarPaint", depth=.012, only=lid)
    st.bead(Q, L, .0045, .0018, "Trim")
    N = st.inset(L, .0065)
    x1 = N[:, 0].max()

    def bed(q):                                                  # deeper where the glass turns the corner, so the lights there can face straight back
        t = 1 - abs(q[0]) / x1
        return BED + .013 * sm((t - .03) / .06) * (1 - sm((t - .30) / .16))
    st.ring(Q, [(st.inset(L, .0042), .0004), (N, .0006), (st.inset(N, .0012), lambda q: -bed(q) - .0060)], "LampDark")
    x1 = N[:, 0].max()
    s_of = lambda x: 1 - abs(x) / x1                              # 0 the outer end, 1 the middle
    half = [0, .10, .24, .38, .52, .66, .80, .92]
    cuts = sorted({round(k * x1 * s, 5) for k in half for s in (1, -1)})[0:]
    # the pane is crowned from its foot to its head: a flat upright one only ever mirrors the road, the round of this one takes the sky
    for sx, P_ in PANES.items():
        st.ladder(P_, st.inset(N, .0004), 14, [0, .07, .18, .34, .5, .66, .82, .93, 1], "GlassTail", stops=cuts, keep=lambda x, f, sx=sx: x * sx > 0,
                  level=lambda q, e, x, f: -.0016 + .0075 * (1 - abs(2 * f - 1) ** 2.3) * sm((x1 - abs(x)) / .05) * lerp(1, .45, sm(s_of(x) * 1.3)), exact=True)
    st.ladder(Q, L, 16, 2, "LampDark", lambda q, e, x, f: -bed(q) - .0085, stops=cuts)      # behind it, so no slit shows the sky
    st.ladder(Q, st.inset(N, .0004), 24, 4, "tail", lambda q, e, x, f: -bed(q), stops=cuts, exact=True,
              uv=lambda a, f: ATLAS.uv("tail", s_of((2 * a - 1) * x1), f))

    def ribbon(P_, sx, s0, s1, mid, hw, n):
        rows = []
        for s in np.linspace(s0, min(s1, 1), n + 1):
            x = sx * min((1 - s) * x1, x1 - .002)
            lo, hi = st.span(N, x if abs(x) > 1e-5 else sx * 1e-5)
            m, h = float(smooth_line(mid)(s)), float(smooth_line(hw)(s))
            rows.append([st.lift(q, -bed(q) + .0035) for q in (np.array((x, lerp(lo, hi, f))) for f in (m - h, m, m + h))])
        for a, b in zip(rows, rows[1:]):
            for j in (0, 1):
                q = [P_.vert(p[0]) for p in (a[j], a[j + 1], b[j + 1], b[j])]
                nn = (P_.v[q[1]] - P_.v[q[0]]).cross(P_.v[q[2]] - P_.v[q[0]])
                P_.face(q if nn.dot(a[1][1]) > 0 else q[::-1], "LampShell")
    def block(P_, sx, s0, s1, mid, hw, n, mat, back=0.0, solid=False):
        """The same where the lamp turns the corner: a block whose face does not follow the glass but turns straight back, as far as the lamp is deep."""
        rows = []
        for s in np.linspace(s0, s1, n + 1):
            x = sx * (1 - s) * x1
            lo, hi = st.span(N, x)
            m, h = float(smooth_line(mid)(s)), float(smooth_line(hw)(s))
            rows.append([st.lift(np.array((x, lerp(lo, hi, f))), 0)[0] for f in (m - h, m + h)])
        y0 = min(p.y for p in rows[0])
        face = [[Vector((p.x, y0 - .0050 - back + .30 * (min(q.y for q in r) - y0), p.z)) for p in r] for r in rows]

        def quad(q):
            P_.face([P_.vert(p) for p in (q[::-1] if sx > 0 else q)], mat, None, False)
        for a, b in zip(face, face[1:]):
            quad([a[0], a[1], b[1], b[0]])
        if solid:
            rim = [r[0] for r in face[::-1]] + [r[1] for r in face]
            for a, b in zip(rim, rim[1:] + rim[:1]):
                d = Vector((0, -.030, 0))
                quad([a, a + d, b + d, b])
    for sx, rig_ in ((1, RIGP), (-1, RIGR)):
        for (a, b), mid, hw, lit in TAIL_LINES:
            if lit:
                if b < .2:                                       # the thick upright at the end
                    block(rig_["Brake"], sx, a, b, mid, hw, 3, "LampShell")
                    block(Q, sx, a, b, mid, hw, 3, "LensRed", .0025, True)
                else:
                    ribbon(rig_["Brake"], sx, a, b, mid, hw, max(6, int((b - a) * 40)))
        block(rig_["TurnRear"], sx, .19, .30, [(0, .55), (1, .55)], [(0, .06), (1, .06)], 4, "LampShell", .004)
        ribbon(rig_["Reverse"], sx, .41, .52, [(0, .185), (1, .185)], [(0, .065), (1, .065)], 3)


# the wing's corners round the corner lamp's tip
def tip_corners(Q):
    st = seat([fi for fi in left(ZONES["headlamp_L"]) if F[fi][3] >= CI["FC"]], along_skin)
    a1 = st.P[:, 0].max()
    L, tags = st.rounded(1e-5, lambda q: .030 if q[1] < .70 else .012)
    st.opening(Q, L, tags, "CarPaint", depth=.012, only=lambda q: q[0] > a1 - .070)


tail_lamp(B)
Q = Part()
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
Z_BAY, X_BAY, Y_RAD, Y_FW = 0.270, 0.540, -2.085, -0.900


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
    zs = S.HOOD_Z(AXF) - 0.095
    g.cyl((sx * .610, AXF + .02, 0.70), (sx * .610, AXF + .02, zs), 0.096, "CarPaint", 10, r1=0.084, caps=False)
    g.cyl((sx * .610, AXF + .02, zs - .004), (sx * .610, AXF + .02, zs + .004), 0.080, "BeamSteel", 10)
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-.780, -.39, 0, .39, .780)] for y, z in ((.05, .872), (0, .74), (0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, min(p.y + .05, -.880), .872)) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam0 = both_row(lambda c, s: pt(R_CH, c, 0, .022, s) + Vector((0, 0, -.002)), 0, CI["F2"])
slam0 = thin(slam0, 9)
slam1 = [Vector((p.x * (0.97 if abs(p.x) > .5 else 1), max(Y_RAD, p.y + .02), .668)) for p in slam0]
sheet(g, [slam0, slam1, [Vector((p.x, p.y, .630)) for p in slam1]], "CarPaint", (0, .5, 1))
for s in (1, -1):                                                # radiator frame, legs, crush cans
    g.box((s * .450, Y_RAD - .016, .215) if s > 0 else (-.560, Y_RAD - .016, .215), (.560, Y_RAD + .012, .664) if s > 0 else (-.450, Y_RAD + .012, .664), "CarPaint")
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
    picture(INF, "rad", [(a, Y_RAD, .250), (b, Y_RAD, .250), (b, Y_RAD, .625), (a, Y_RAD, .625)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .262), (a, Y_RAD + .045, .262), (a, Y_RAD + .045, .655), (b, Y_RAD + .045, .655)], s < 0)
g = Geo()
g.box((-.440, Y_RAD + .030, .640), (.440, Y_RAD + .050, .672), "EngineBlock")
# the engine: an upright four, lengthways, under a black cover
ze = S.HOOD_Z(-1.80) - .085
g.box((-.130, -1.830, .300), (.130, -1.130, ze - .090), "EngineBlock")
g.rbox((-.175, -1.850, ze - .085), (.175, -1.130, ze - .004), "EnginePlastic", .020, 1)
g.box((-.100, -1.880, .320), (.100, -1.840, ze - .060), "EngineMetal")
g.cyl((-.240, -1.780, ze - .110), (-.240, -1.200, ze - .110), .044, "EngineBright", 8)
for k in range(4):
    y = -1.740 + .150 * k
    g.box((-.215, y - .022, ze - .160), (-.125, y + .022, ze - .115), "EngineBlock")
    g.bar((.120, y, ze - .140), (.205, y, ze - .185), .036, .032, "EngineHeader")
g.box((.190, -1.780, ze - .225), (.240, -1.240, ze - .165), "EngineHeader")
g.cyl((.265, -1.640, ze - .180), (.265, -1.520, ze - .180), .076, "EngineBright", 10)
g.tube([(.265, -1.640, ze - .115), (.280, -1.900, ze - .110), (-.220, -1.950, ze - .110), (-.240, -1.780, ze - .110)], .030, "EngineMetal", 6)
g.box((.340, -1.180, .400), (.470, -.980, .620), "Battery")
g.box((-.470, -1.900, .420), (-.310, -1.560, .690), "EnginePlastic")
INF.geo(g)

# ---- behind the rear bumper and under the boot lid
Z_BOOT, XB = 0.430, .540
bg = Geo()
for sx in (1, -1):
    rows = []
    for c in thin(range(CI["B1"], CI["RC"] + 1), 5):
        e = G[LAST][c]
        rows.append([Vector((sx * e.x + sx * .010, e.y, e.z - .016)), Vector((sx * .625, min(e.y, 2.16), .840)), Vector((sx * XB, min(e.y, 2.15), .815)), Vector((sx * XB, min(e.y, 2.14), Z_BOOT))])
    sheet(bg, rows, "BootLiner", lambda c, sx=sx: Vector((-sx, 0, .5)), other="CarPaint")
b1 = [T[CI["B1"] - NX][i] for i in (0, 4, 7, 10)]
fr = [(-1, q) for q in b1[:0:-1]] + [(1, q) for q in b1]
sheet(bg, [[Vector((s * p.x, p.y - .006, p.z - .016)) for s, p in fr], [Vector((s * min(p.x, XB), min(p.y, 1.70) + .02, .80)) for s, p in fr],
           [Vector((s * min(p.x, XB), 1.64, Z_BOOT)) for s, p in fr]], "BootLiner", (0, 1, .4))


def lid_edge(c, s):
    return pt(R_BI, c, 0, .030, s) + Vector((0, 0, -.006))


le = [lid_edge(c, 1) for c in range(CI["RC"], CI["R0"] + 1)]
le = le + [Vector((-p.x, p.y, p.z)) for p in le[-2::-1]]
le2 = [Vector((p.x * .96, min(p.y - .05, 2.18), p.z - .010)) for p in le]
sheet(bg, [le, le2], "LampDark", (0, -.2, 1))                    # it lies right behind the lid's lower gap: anything lighter shows as a pale line
sheet(bg, [[le2[i] for i in (0, 3, 6, 10, 14, 17, 20)], [Vector((max(-XB, min(XB, le2[i].x)), 2.145, Z_BOOT)) for i in (0, 3, 6, 10, 14, 17, 20)]], "BootLiner", (0, -1, .6))
bg.box((-XB, 1.64, Z_BOOT - .006), (XB, 2.145, Z_BOOT), "BootLiner")


def tail_in(x, z):
    return Vector((x, tail(x) - .128, z))


sheet(bg, [[tail_in(x, z) for x in np.linspace(-.700, .700, 9)] for z in (.345, .640)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    e = tail_in(.700, .4)
    sheet(bg, [[Vector((s * .700, y, z)) for y in (e.y, AXR + RA + .02)] for z in (.345, .640)], "CarPaint", (s, 0, 0))
    lo, hi = sorted((s * .440, s * .550))
    bg.box((lo, tail(.5) - .130, .410), (hi, tail(.5) - .078, .530), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .062, .470)) for x in np.linspace(.625, -.625, 9)], [(.022, .052), (.004, .012), (.004, -.012), (.022, -.052), (-.018, -.052), (-.018, .052)],
              "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
for s in (1, -1):                                                # what is seen between the boot and the wing when the bumper is off
    lo, hi = sorted((s * .590, s * .780))
    bg.box((lo, 2.055, .630), (hi, 2.065, .785), "BootLiner")
bg.box((-.45, 1.80, .300), (.45, 2.14, .425), "Underbody")
INR.geo(bg)

body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, sx in (("L", 1), ("R", -1)):
    PANES[sx].build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels ---------------------------------------------------------------------------------------------------------------
P = skin.panel(ZONES["bonnet"], paint)


def slits(Q):
    st = seat([fi for fi in left(ZONES["bonnet"]) if F[fi][1] == "top"], skin.on_plane((1, 0, 0), (0, 1, 0)))
    a = [(.520, -1.215), (.548, -1.225), (.592, -1.055), (.556, -1.045)]
    slab(st, Q, a, [.006] * 4, "LampDark", .0016, -.004, 3)
    for k in range(4):
        u, v = (k + .30) / 4, (k + .75) / 4
        q = [lerp(np.array(a[0]), np.array(a[3]), u), lerp(np.array(a[1]), np.array(a[2]), u), lerp(np.array(a[1]), np.array(a[2]), v), lerp(np.array(a[0]), np.array(a[3]), v)]
        slab(st, Q, [tuple(p) for p in q], [.001] * 4, "Trim", .0045, .001, 1, 1)


twice(P, slits)
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# front bumper: the grille's opening; under it a black one from corner to corner, with a painted wedge, a blade and a bar in each end
ZF, ZG = ZONES["bumper_front"], ZONES["grille"]
C_IN = CI["FE"]
R_BAR = R_LI + 2                                                  # the painted bar between the two openings lies along this row
mouth = [fi for fi in ZF if (R_LI <= cell(fi)[0] < R_ML and cell(fi)[1] < C_IN) or (R_ML <= cell(fi)[0] < RI["bt"] and C_GR <= cell(fi)[1] < C_IN)]
low = [fi for fi in mouth if cell(fi)[0] < R_BAR and cell(fi)[1] < C_GR]                # the slim opening at the foot
high = [fi for fi in mouth if fi not in set(low)]                                     # the slit under the grille and the intakes at its ends: one opening
SN = S.s_nose
HEX = [(0, .340, 0), (.348, .341, .045), (.523, .513, .040), (.372, .646, .050), (.112, .646, .020), (.058, .627, .020), (0, .627, 0)]        # the grille's left half: x, height, radius


def grille(D, st, L):
    """The frame, the cells and the dark behind them; they come off by themselves."""
    st.ring(D, [(L, -.0060), (st.inset(L, .0008), .0050), (st.inset(L, .0050), .0095), (st.inset(L, .0150), .0070), (st.inset(L, .0185), .0005), (st.inset(L, .0190), -.0145)], "ChromeDark")
    LI = st.inset(L, .0186)
    st.ring(D, [(LI, -.0130), (LI, -.070)], "LampDark", smooth=False)
    W_, H_ = GRILLE

    def cells(qs):
        bx, by = math.floor(min(q[0] for q in qs) / W_ + 1e-6) * W_, math.floor((min(q[1] for q in qs) - .010) / H_ + 1e-6) * H_ + .010
        out = [((q[0] - bx) / (2 * W_), (q[1] - by) / (3 * H_)) for q in qs]
        assert all(-1e-4 <= a <= 1 and -1e-4 <= b <= 1 for a, b in out), ("a grille face is too big", qs)
        return [((512 + 512 * a) / 1024, 176 * b / 1024) for a, b in out]
    st.ladder(D, LI, 14, 4, "LampMesh", lambda q, e, x, f: -.0150, close=False, exact=True, face_uv=cells)
    st.ladder(D, st.inset(LI, -.002), 10, 2, "LampDark", lambda q, e, x, f: -.070, close=False, exact=True)
    k = len(D.f)
    st.ladder(D, st.inset(L, .004), 10, 2, "PanelCavity", lambda q, e, x, f: -.074, close=False)
    for i in range(k, len(D.f)):
        D.f[i].reverse()


def shield(D):
    """An invented sign: a five-cornered shield with a four-pointed star cut into it."""
    zc, y0 = .537, nose(0) - .004
    g = Geo()
    out = [(0, .046), (.068, .024), (.047, -.012), (0, -.047)]
    ring_ = lambda k, d, y: [(s * x * k, y, zc + z * k) for s, pts in ((1, out), (-1, out[2:0:-1])) for x, z in pts]
    a, b, c = ring_(1, 0, y0 + .008), ring_(1, 0, y0 - .001), ring_(.90, 0, y0 - .006)
    n = len(a)
    for i in range(n):
        j = (i + 1) % n
        way = Vector((a[i][0] + a[j][0], 0, a[i][2] + a[j][2] - 2 * zc))
        g.poly([a[i], a[j], b[j], b[i]], "Chrome", way)
        g.poly([b[i], b[j], c[j], c[i]], "Chrome", way.normalized() * .6 + Vector((0, -1, 0)))
    g.poly(c, "ChromeDark", (0, -1, 0))
    for k, mat, y in ((1, "Gloss", y0 - .0072), (.62, "ChromeDark", y0 - .0084)):
        tips = [(0, .038), (.044, .010), (0, -.038), (-.044, .010)]
        inn = [(.009, .015), (.009, -.002), (-.009, -.002), (-.009, .015)]
        for i in range(4):
            q = [tips[i], inn[i], (0, .007), inn[i - 1]]
            g.poly([(x * k, y, zc + .006 * (1 - k) + z * k) for x, z in q], mat, (0, -1, 0))
    D.geo(g)


INTAKE = [(.572, .3005, .012), (.655, .262, .040), (.831, .266, .032), (.808, .494, .030), (.768, .492, .045), (.572, .3235, .012)]     # x, height, radius


def intakes(P, st, L):
    """The corners: a black frame round a deep honeycomb, both ends of the slit under the grille."""
    for s in (1, -1):
        K = np.array([(p.x, p.y) for p in sk.round_poly([Vector((s * SN(x), z)) for x, z, _r in INTAKE], [r for _x, _z, r in INTAKE], 5)])
        if sk.area2(K) < 0:
            K = K[::-1]
        st.ring(P, [(K, -.0180), (st.inset(K, .0015), lambda q: -DEEP(q) + .0010), (st.inset(K, .0100), lambda q: -DEEP(q) - .0020), (st.inset(K, .0165), -.0300)], "Trim")
        st.ladder(P, st.inset(K, .0160), 6, 4, "LampMesh", lambda q, e, x, f: -.0270, close=False, exact=True, face_uv=ATLAS.mesh_uv)
    e = SN(.566)
    st.ladder(P, L, 20, 1, "LampMesh", lambda q, e_, x, f: -.0085, stops=(-e, e), keep=lambda x, f: abs(x) < e, close=False, exact=True, face_uv=ATLAS.mesh_uv)


P = Part()
with skin.holes(set(mouth) | set(ZG)):
    skin.skin_part(P, [fi for fi in ZF if fi not in set(mouth)], paint, back="PanelCavity", wall_mat="LampDark", flange=.010)
st = seat(ZG, whole)
pts, radii = across(HEX, SN)
L, tags = outline(st, pts, radii)
st.opening(P, L, tags, "CarPaint", depth=.014)
GR = Part()
grille(GR, st, L)
shield(GR)
st = seat(high, whole)
L, _t = outline(st, *across([(0, .3000, 0), (.560, .3000, .02), (.655, .2605, .05), (.832, .2645, .036), (.809, .4955, .034), (.768, .4935, .050), (.560, .3235, .04), (.440, .3180, .02), (0, .3180, 0)], SN))


def hood(q):
    """How wide the paint falls into the intake: most over it, where it stands out like a brow; nothing along the slit."""
    x = abs(q[0])
    return .0012 + sm((x - SN(.545)) / .10) * lerp(.008, .021, sm((q[1] - .30) / .15))


O, tags = tagged(st, grown(st, L, hood))
DEEP = lambda q: .0004 + sm((abs(q[0]) - SN(.535)) / .10) * lerp(.0055, .0130, sm((q[1] - .28) / .10))
st.opening(P, O, tags, "CarPaint", depth=0)
press(P, st, O, L, DEEP, .008)
box_in(st, P, L, .062, n=14)
intakes(P, st, L)
st = seat(low, whole)
L, tags = outline(st, *across([(0, .2190, 0), (.440, .2190, .03), (.540, .2230, .008), (.420, .2700, .09), (.330, .2745, .05), (0, .2745, 0)], SN))
st.opening(P, L, tags, "CarPaint", depth=.012)
box_in(st, P, L, .050, n=16)
st.ladder(P, L, 16, 1, "LampMesh", lambda q, e, x, f: -.0100, close=False, exact=True, face_uv=ATLAS.mesh_uv)
behind(P, mouth, .066)
fit.absorb(P, LIP_F)
one_sheet(P)
P.build("body_panel_bumper_front", body)
GR.build("body_panel_grille", body)

# rear bumper: a black lower part set into the paint, higher round the tips, a finned diffuser; an upright vent at each corner
ZR_ = ZONES["bumper_rear"]
ST_ = lambda x: S.SMAX - S.s_tail(x)
PX, PZ, PR = .598, .276, .045                                      # the tips' middle, and as wide as a round pipe would be
C_V = CI["SR"] + 1
rear_hole = [fi for fi in ZR_ if R_LI + 1 <= cell(fi)[0] < (R_MT if cell(fi)[1] > C_V else R_ML) and cell(fi)[1] >= C_V]
pocket = [fi for fi in ZR_ if R_ML <= cell(fi)[0] < R_BI and CI["SR"] <= cell(fi)[1] <= C_V]      # both sides' air outlets
BLACK = [(0, .2745, 0), (.800, .2755, .004), (.806, .2850, .010), (.752, .3330, .06), (.688, .4180, .030), (.455, .4180, .035), (.388, .3830, .050), (0, .3750, 0)]
def rear_insert(P, hole, half, depth, mat="TrimGrey", edge=.003):
    """The black lower part, set into the painted bumper: one opening right across. half: its left half's outline from the foot's middle outward
    and back over the top [(x, z, radius)...]. depth 0: one flush plate; else a hollow with a thick edge."""
    st = seat(hole, whole)
    L, tags = outline(st, *across(half, ST_))
    foot = lambda q: q[1] < .300 and abs(q[0]) < ST_(.790)
    st.opening(P, L, tags, lambda q: mat if foot(q) else "CarPaint", depth=.001)
    up = lambda k: (lambda q: k * sm((q[1] - .277) / .012))      # it stands out of the paint, and runs level into the black foot
    if not depth:
        st.ring(P, [(L, -.004), (st.inset(L, .0015), up(edge)), (st.inset(L, .006), up(edge + .001))], mat)
        st.ladder(P, st.inset(L, .006), 26, 4, mat, lambda q, e, x, f: up(edge + .001)(q), close=False, exact=True)
        return st
    st.ring(P, [(L, -.004), (st.inset(L, .003), .0030), (st.inset(L, .024), .0020), (st.inset(L, .032), -depth)], mat, smooth=False)
    st.ladder(P, st.inset(L, .031), 26, 4, mat, lambda q, e, x, f: -depth, close=False, exact=True)
    return st


def honey_band(P, st, half, level):
    """A band of honeycomb across the black part, in a raised edge."""
    pts, radii = across(half, ST_)
    L, _t = outline(st, pts, radii)
    st.ring(P, [(st.inset(L, -.0060), level - .001), (st.inset(L, -.0022), level + .0050), (L, level + .0045), (st.inset(L, .0008), level + .0004)], "TrimGrey")
    st.ladder(P, L, 16, 2, "LampDark", lambda q, e, x, f: level + .0006, close=False, exact=True)
    st.ladder(P, L, 16, 2, "LampMesh", lambda q, e, x, f: level + .0022, close=False, exact=True, face_uv=ATLAS.mesh_uv)


VENT = [(.410, .8375, .8230), (.440, .8420, .8215), (.489, .8430, .8180), (.545, .8380, .8120), (.590, .8250, .8060), (.606, .8160, .8060)]      # height, its edge toward the wheel, the one toward the tail


def outlets(P):
    """The air outlets, pressed into the bumper's own skin: a crisp edge toward the wheel, a long soft fall from the tail's side that sweeps in at the top."""
    e = S.s_tail
    zs = [v[0] for v in VENT]
    a_, b_ = cg.Spline(zs, [e(v[1]) for v in VENT]), cg.Spline(zs, [e(v[2]) for v in VENT])
    t = (1 - np.cos(np.linspace(0, math.pi, 17))) / 2            # closer together at both ends, which are round
    z = zs[0] + t * (zs[-1] - zs[0])
    mid = np.array([(a_(q) + b_(q)) / 2 for q in z])
    half = np.array([(b_(q) - a_(q)) / 2 * (1 - abs(2 * u - 1) ** 5) ** .5 for q, u in zip(z, t)])
    way = 1 if half[8] > 0 else -1
    wide = np.array([.018 + .010 * sm((.46 - q) / .05) + .052 * sm((q - .49) / .11) for q in z])      # how far it falls in on the tail's side
    grow = np.array([.012 * sm((q - .575) / .03) - .014 * sm((.435 - q) / .025) for q in z])
    kl, kr = np.stack([mid - half, z], 1), np.stack([mid + half, z], 1)
    ol, or_ = np.stack([mid - half - way * .004, z + grow], 1), np.stack([mid + half + way * wide, z + grow], 1)
    top = [(ol[-1] * (1 - u) + or_[-1] * u + np.array((0, .004 * math.sin(math.pi * u)))) for u in (.15, .35, .6, .85)]      # over the top and under the foot in an arch
    low_ = [(or_[0] * (1 - u) + ol[0] * u - np.array((0, .005 * math.sin(math.pi * u)))) for u in (.3, .7)]
    K = np.array(list(kl) + [kl[-1]] * 4 + list(kr[::-1]) + [kr[0]] * 2)
    O = np.array(list(ol) + top + list(or_[::-1]) + low_)
    K = K + np.stack([np.arange(len(K)) * 1e-7, np.zeros(len(K))], 1)
    KR = np.array(list(kl) + list(kr[::-1][1:-1]))               # the same edge without the doubled points, for the frame
    if sk.area2(K) < 0:
        K, O, KR = K[::-1], O[::-1], KR[::-1]
    st = seat(left(pocket), along_skin)
    # the pocket reaches the lid's gap: its border lies exactly where the panel's does, drawn in along the gap, or a step shows there
    gone = set(rear_hole) | set(pocket)
    pulled = skin.shrink(ZR_, .0036)[0]
    with skin.holes(gone):
        pulled.update(skin.shrink([fi for fi in ZR_ if fi not in gone], .0036)[0])
    st.V = {v: pulled[v][0] if v in pulled else skin.V[v] for v in st.n}

    def one(Q):
        O2, tags = tagged(st, O, True)
        i = int(np.argmin(np.linalg.norm(O - O2[0], axis=1)))
        K2 = np.roll(K, -i, 0)
        st.opening(Q, O2, tags, "CarPaint", depth=0)
        press(Q, st, O2, K2, .0130, .006)
        st.ring(Q, [(KR, -.0180), (st.inset(KR, .0010), -.0118), (st.inset(KR, .0030), -.0128), (st.inset(KR, .0038), -.0190)], "Trim")
        st.ladder(Q, st.inset(KR, .0034), 2, 4, "LampDark", lambda q, e_, x, f: -.0225, close=False, exact=True)
        st.ladder(Q, st.inset(KR, .0034), 2, 4, "LampMesh", lambda q, e_, x, f: -.0175, close=False, exact=True, face_uv=ATLAS.mesh_uv)
    twice(P, one)


def tips(g, ring_mat="Chrome"):
    """The stock tips: a six-cornered bright frame each, a round pipe in its dark inside."""
    half = [(.528, .236), (.690, .238), (.728, .268), (.682, .314), (.498, .314), (.468, .284)]
    mid = (sum(p[0] for p in half) / 6, sum(p[1] for p in half) / 6)
    small = lambda d: [(x + (mid[0] - x) * d / .130, z + (mid[1] - z) * d / .040) for x, z in half]
    for s in (1, -1):
        rows = []
        for d, o in ((0, -.040), (0, .000), (.003, .006), (.009, .005), (.011, -.004), (.012, -.050)):
            r = [Vector((s * x, tail(x) + o, z)) for x, z in small(d)]
            rows.append(r + r[:1])
        c = Vector((s * mid[0], 0, mid[1]))
        away = lambda q: Vector((q.x - c.x, 0, (q.z - c.z) * 3))
        g.grid(rows[:3], ring_mat, away, smooth=False)
        g.grid(rows[2:4], ring_mat, (0, 1, 0), smooth=False)
        g.grid(rows[3:5], ring_mat, lambda q: -away(q), smooth=False)
        g.grid(rows[4:], "LampDark", lambda q: -away(q), smooth=False)
        g.poly(rows[-1][:-1], "LampDark", (0, 1, 0))
        cp.exhaust_tip(g, (s * PX, tail(PX) - .014, PZ), r=.0275, length=.030, mat_name="Chrome", N=16)


P = Part()
with skin.holes(set(rear_hole) | set(pocket)):
    skin.skin_part(P, [fi for fi in ZR_ if fi not in set(rear_hole) | set(pocket)], paint, back="PanelCavity", wall_mat="LampDark", flange=.014)      # the flange closes the lid's lower gap
st = rear_insert(P, rear_hole, BLACK, 0)
honey_band(P, st, [(0, .2960, 0), (.418, .2960, .010), (.470, .3270, .012), (.690, .3270, .020), (.742, .2860, .006), (.772, .2860, .006), (.712, .3500, .020), (0, .3500, 0)], .004)
for s in (1, -1):
    slab(st, P, [(s * ST_(x), z) for x, z in ((.478, .3800), (.690, .3800), (.670, .4030), (.500, .4030))], [.004] * 4, "LensRed", .0060, 0, 6, 1)
    slab(st, P, [(s * ST_(x), z) for x, z in ((.522, .2760), (.700, .2760), (.742, .2765), (.688, .3225), (.490, .3225), (.456, .2860))], [.004] * 6, "LampDark", .0046, 0, 6, 2)      # the dark round the tips
behind(P, rear_hole + pocket, .034)
g = Geo()
diffuser(g, .425, (.288, .0055), (.200, -.034), (-.290, -.100, .100, .290), .010, wide=.012, mat="TrimGrey", fin_half=.007)
P.geo(g)
outlets(P)
fit.absorb(P, LIP_R)
one_sheet(P)
P.build("body_panel_bumper_rear", body)

# boot lid; the tail lamps' inner halves keep their place on the body
ZB = ZONES["boot"]
P = Part()
with skin.holes(set(ZONES["taillamp"])):
    skin.skin_part(P, ZB, paint, back="PanelCavity", wall_mat="LampDark")
fit.absorb(P, LID)
PLZ = .775
a_, b_ = (hit((0, 4, PLZ + d), (0, -1, 0))[0].y for d in (-.056, .056))
a_, b_ = max(a_, b_ - .012), max(b_, a_ - .012)
g = Geo()
g.grid([[(x, y - .004, z) for x in (-.264, .264)] for y, z in ((a_ + .005, PLZ - .060), (b_ + .005, PLZ + .060))], "LampDark", (0, 1, 0))
P.geo(g)
picture(P, "plate", [(.260, a_ + .006, PLZ - .056), (-.260, a_ + .006, PLZ - .056), (-.260, b_ + .006, PLZ + .056), (.260, b_ + .006, PLZ + .056)])
P.build("body_panel_boot", body)
# doors with their glass
DOORS = {"door": ("doorglass_", (-.680, .420), .360, .838, lambda q, hi: .012)}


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
        K = Part()                                               # the round hollow behind the bar
        patch(K, left(ZONES[nm + "_L"]), [(S.s_y(yh + .105 * math.cos(t)), zh + .002 + .032 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 16, False)], [0] * 16, "LampDark", .0012, 8)
        fit.absorb(P, K if sx > 0 else fit.mirror(Part, K))
        g = Geo()
        x0 = side_x(yh, zh)
        g.rbox((sx * (x0 - .020), yh - .078, zh - .012), (sx * (x0 + .0020), yh + .078, zh - .006), "LampDark", .004, 1)        # the hollow under the bar
        g.rbox((sx * (x0 - .010), yh - .092, zh - .012), (sx * (x0 + .022), yh + .092, zh + .020), "CarPaint", .010, 1)
        x1 = side_x((ya + yb) / 2, .45)
        lo, hi_ = sorted((sx * (x1 - .115), sx * (x1 - .150)))
        g.box((lo, ya + .16, .450), (hi_, yb - .12, .520), "Dash")                                                             # its card inside
        g.shade(35)
        P.geo(g)
        P.build("body_panel_%s_%s" % (nm, s), body)
        (DG if sx > 0 else fit.mirror(Part, DG)).build("body_panel_%s_%s_glass" % (nm, s), body, lambda p: (p.y, p.z))

# head lamps: one unit round the corner, a light line and two strokes behind its glass, the indicator along its upper edge
H, L_ = Part(), Part()
zl = left(ZONES["headlamp_L"])
_c = seat(zl, along_skin).P
ca, ci = _c[:, 0].max(), _c[:, 0].min()
cdir = (BACK * .80 + Vector((-.60, 0, 0))).normalized()
_seat = skin.seat


def curved(cells, flat):
    st = _seat(cells, flat)
    plain = st.rounded
    st.rounded = lambda d, radii: flowing(st, plain(d, radii)[0])
    return st


skin.seat = curved
st, N, rib, _n = skin.lamp_unit(H, L_, zl, lambda q: .007 if q[0] < ci + .10 else (.012 if q[1] > .70 else .030) if q[0] > ca - .12 else .006, cdir, .070, "lamp", 9, "GlassLamp")      # deep: its projectors do not follow the glass
skin.seat = _seat
n0, n1 = N[:, 0].min(), N[:, 0].max()


def inside(a, f, d):
    """A place in the lamp: a 0 its inner end .. 1 its tip, f 0 its lower edge .. 1 its upper, d behind the skin."""
    x = n0 + (n1 - n0) * a
    lo, hi = st.span(N, x)
    return st.lift(np.array((x, lerp(lo, hi, f))))[0] + cdir * d


end_ = [inside(.004, f, .002) for f in (.1, .5, .9)]
roof_ = [inside(a, .985, .003) for a in np.linspace(.03, .90, 9)]
g = Geo()                                                        # the lamp's inner end and its roof, dark
g.grid([end_, [p + cdir * .078 for p in end_]], "LampBlack", (1, 0, 0))
g.grid([roof_, [p + cdir * .075 for p in roof_]], "LampBlack", (0, 0, -1))
H.geo(g)
k = Part()                                                       # and all of it once more behind the reflector, whose slanted end leaves a corner open
for fi in zl:
    k.face([k.vert(V[v] + cdir * .096) for v in F[fi][0]], "LampBlack")
fit.absorb(H, k)
g, g2 = Geo(), Geo()
AHEAD = Vector((0, -1, 0))                                       # the glass turns the corner, all that shines behind it faces the road
BAR = [(-.0066, -.0050), (.0066, -.0050), (.0074, -.0005), (.0048, .0040), (0, .0054), (-.0048, .0040), (-.0074, -.0005)]      # flat behind, round in front


def curve(way, d, n):
    """A smooth line through a few places in the lamp [(a, f)...]. It is bent in space, not in a and f: those follow the lamp's edge, corners and all."""
    p = [inside(a, f, d) for a, f in way]
    t = np.concatenate([[0], np.cumsum([(v - u).length for u, v in zip(p, p[1:])])])
    c = cg.Spline(t, [tuple(q) for q in p])
    return [Vector(c(x)) for x in np.linspace(0, t[-1], n)]


# one light line along the foot; two strokes that leave it in a bend and thin out towards their ends
lines = [([(.045, .44), (.115, .235), (.215, .125), (.45, .095), (.70, .115), (.900, .200)], 24, 1.0, 1.0),
         ([(.335, .105), (.400, .135), (.442, .320), (.505, .720)], 12, 1.0, 1.45),
         ([(.690, .118), (.757, .165), (.800, .360), (.862, .800)], 12, 1.0, 1.45)]
for way, n_, w0_, w1_ in lines:
    pts = curve(way, .017, n_)
    if w1_ > w0_:                                                # a stroke's root lies sunk in the line, so no step shows where it leaves it
        pts = [p + cdir * .006 * (1 - sm(i / (n_ * .45))) for i, p in enumerate(pts)]
    wide = lambda i, t, k=1.0: ((lerp(w0_, w1_, sm(t * 1.6)) * k * lerp(.35, 1, min(1, min(t, 1 - t) / .06) ** .5),) + (k,))
    g.sweep(pts, BAR, "LampGuide", up=AHEAD, scale=wide)
    g2.sweep([p - cdir * .0030 for p in pts], BAR, "LampShell", up=AHEAD, scale=lambda i, t: wide(i, t, 1.12))
PANE_ = BVHTree.FromPolygons([tuple(p) for p in L_.v], [q[0] if isinstance(q[0], (list, tuple)) else q for q in L_.f])
for xm, zm, hw in ((.672, .647, .0370), (.809, .688, .0305)):     # two projectors; the glass turns the corner, they look straight down the road
    def six(grow, y):
        w, h = hw + grow, .0180 + grow
        return [Vector((xm + x * w, y, zm + z * h)) for x, z in ((-.72, -1), (.72, -1), (1, -.05), (.80, 1), (-.80, 1), (-1, -.05))]
    front = max(PANE_.ray_cast(Vector((q.x, -4, q.z)), Vector((0, 1, 0)))[0].y for q in six(.006, 0)) + .009      # as far forward as the glass lets its outer edge
    loop = lambda r: r + r[:1]
    out = lambda q, xm=xm, zm=zm: Vector((q.x - xm, 0, q.z - zm))
    tube = [loop(six(.0045, front + .070)), loop(six(.0045, front + .0015)), loop(six(.0030, front)), loop(six(.0012, front))]
    g.grid(tube[:2], "LampBezel", out, smooth=False)
    g.grid(tube[1:], "LampBezel", (0, -1, 0), smooth=False)
    g.grid([tube[-1], loop(six(0, front + .009))], "LampBlack", lambda q: -out(q), smooth=False)
    mid = Vector((xm, 0, zm))
    dome = [[Vector((xm + (q.x - xm) * k, front + .009 - .0075 * (1 - k * k), zm + (q.z - zm) * k)) for q in six(0, 0)] for k in (1, .72, .35)]      # the lens is crowned
    for geo, mat, d in ((g, "LampLens", 0), (g2, "LampShell", .0025)):
        r = [[p + Vector((0, -d, 0)) for p in q] for q in dome]
        geo.grid([loop(q) for q in r], mat, (0, -1, 0))
        geo.poly(r[-1], mat, (0, -1, 0))
H.geo(g)
RIGP["Headlight"].geo(g2)
# the indicator: a bright blade under the lamp's upper edge out to its tip
rows = [curve([(a, f) for a in (.45, .60, .75, .90)], .012, 15) for f in (.86, .945)]
g = Geo()
g.grid(rows, "LampGuide", -cdir)
H.geo(g)
g = Geo()
g.grid([[p - cdir * .0035 for p in r] for r in rows], "LampShell", -cdir)
RIGP["TurnFront"].geo(g)
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))

# mirrors: painted caps over black feet, the repeater along the front
g = Geo()
x0, x1, y0, y1, z0, z1 = .885, 1.068, -.610, -.490, .962, 1.092
m_ = Geo()
m_.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", .040, 2)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in m_.bm.verts:
    t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
    o = (v.co.x - x0) / (x1 - x0)
    v.co.x, v.co.z = cx + (v.co.x - cx) * lerp(.84, 1.0, t ** .5), cz + (v.co.z - cz) * lerp(.62, 1.0, t ** .5) * lerp(1.0, .74, o)
    v.co.y += .20 * (v.co.x - x0)
m_.shade(50)
for f in m_.bm.faces:                                            # its lower third is black
    if f.calc_center_median().z < z0 + .030:
        f.material_index = m_.mi("Gloss")
g.stamp(m_)
mb = BVHTree.FromBMesh(m_.bm)


def on_mirror(x, z, up):
    p, n, _i, _d = mb.ray_cast(Vector((x, -3, z)), Vector((0, 1, 0)), 6)
    return p + (n if n.y < 0 else -n) * up


strip_ = lambda up: [[on_mirror(x, z, up) for x in np.linspace(.920, 1.040, 7)] for z in (1.0020, 1.0075, 1.0130)]
g.grid(strip_(.0012), "LensAmber", (0, -1, 0))
gs = Geo()
gs.grid(strip_(.0042), "LampShell", (0, -1, 0))
RIGP["TurnSide"].geo(gs)
m_.bm.free()
out = [(p.x, p.y) for p in sk.round_poly([(x0 + .013, z0 + .012), (x1 - .013, z0 + .026), (x1 - .013, z1 - .026), (x0 + .013, z1 - .012)], [.030] * 4, 3)]
g.poly([(a, y1 + .0015 + .20 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
g.bar((.800, -.590, .925), (x0 + .040, -.545, .980), .085, .034, "Gloss", (0, 0, 1), .012)
cp.side_pair(g, "body_panel_mirror", body)

rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    (RIGR[nm] if nm in RIGR else fit.mirror(Part, RIGP[nm])).build(nm + "_R", rig)

# small parts on the body
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.56, -.790), (.18, -.860), blade=.58)
cp.wiper(d, SG, (-.06, -.890), (-.44, -.820), blade=.48)
aerial = [(.835, .004), (.900, .034), (.965, .056), (1.005, .060), (1.022, .052), (1.030, .004)]                 # the aerial on the roof: y, height, a blade thinning upward
rf = [(y, S.ROOF_Z(y)) for y, _h in aerial]
for s in (1, -1):
    d.grid([[(s * .026, y, z - .003) for y, z in rf], [(s * .010, y, z + h * .55) for (y, h), (_y, z) in zip(aerial, rf)], [(0, y, z + h) for (y, h), (_y, z) in zip(aerial, rf)]], "CarPaint", (s, 0, .2))
d.poly([(.026, 1.030, S.ROOF_Z(1.030) - .003), (-.026, 1.030, S.ROOF_Z(1.030) - .003), (0, 1.030, S.ROOF_Z(1.030) + .004)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    lo, hi = sorted((s * .36, s * .70))
    d.rbox((lo, 1.880, .190), (hi, 2.120, .320), "Exhaust", .045, 1)
for s in (1, -1):                                                # a slim black skirt under each door
    cs = list(range(CI["A1"] + 1, CI["B0"]))
    k_ = [sm(min(i, len(cs) - 1 - i) / 2.5) for i in range(len(cs))]
    out_ = lambda f, up, o: [pt(R_LI, c, 0, -o * k - .001, s) * (1 - f) + pt(0, c, 0, -o * k - .001, s) * f + Vector((0, 0, up * k)) for c, k in zip(cs, k_)]
    a_, b_, c_, e_ = out_(0, .010, .001), out_(.25, 0, .022), out_(.60, 0, .030), out_(1, 0, .020)
    d.grid([a_, b_, c_], "Trim", (s, 0, .4), smooth=False)
    d.grid([c_, e_], "LampDark", (s * .3, 0, -1), smooth=False)
Part().geo(d).build("body_details", body)
d = Geo()                                                        # the two tail pipes by themselves: the garage changes them
YP = tail(PX) + .002
tips(d)
Part().geo(d).build("body_exhaust", body)
for n_, s in enumerate((1, -1)):
    cp.exhaust_mouth(n_ + 1, (s * PX, YP, PZ), PR, body)

# ---- cabin ----------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL, YF, YS, YR = .220, -.890, .930, 1.300                       # floor, front wall, where the wheel boxes begin, the rear seat's back
XI, XWB = .740, .560
it.poly([(-XI, YF, ZFL), (XI, YF, ZFL), (XI, YS, ZFL), (XWB, YS, ZFL), (XWB, YR, ZFL), (-XWB, YR, ZFL), (-XWB, YS, ZFL), (-XI, YS, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * XI, y, ZFL) for y in (YF, -.78)], [(s * .745, y, .845) for y in (YF, -.78)]], "Interior", (-s, 0, 0))
    it.grid([[(s * XI, y, ZFL) for y in (-.78, 0, .62)], [(s * .790, y, .320) for y in (-.78, 0, .62)]], "Interior", (-s, 0, 0))
    low_ = [(XI, .62), (XI, YS), (XWB, YS), (XWB, YR)]
    it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .80) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
    it.poly([(s * XWB, YS, .80), (s * XI, YS, .80), (s * XI, YR, .80), (s * XWB, YR, .80)], "Interior", (0, 0, 1))
    it.grid([[(s * .745, y, .80) for y in (.62, 1.00, YR)] + [(s * .690, 1.50, .85)], [(s * x, y, z) for x, y, z in ((.755, .62, .950), (.745, 1.00, .990), (.700, YR, 1.018), (.625, 1.55, 1.025))]], "Interior", (-s, 0, 0))
    it.rbox((s * .770, -.68, .285), (s * .835, .24, .303), "Trim", .006, 1)                                          # sill plate
it.poly([(-.700, YR, ZFL), (.700, YR, ZFL), (.700, YR, .985), (-.700, YR, .985)], "Interior", (0, -1, 0))
it.poly([(-.700, YR, .985), (.700, YR, .985), (.620, 1.55, 1.005), (.560, 1.76, 1.030), (.440, 1.815, 1.040), (-.440, 1.815, 1.040), (-.560, 1.76, 1.030), (-.620, 1.55, 1.005)], "Interior", (0, 0, 1))      # the shelf under the rear window
DX, DZ = .370, .872
cp.dashboard(it, -.870, -.480, DZ, .72, .48, cluster_x=DX)
cp.steering_wheel(it, (DX, -.345, .795), tilt=22.0, r=.180, spokes=3, column=.20)
for s in (1, -1):
    cp.seat(it, s * DX, -.120, .430, w=.51, cushion=.48, back_h=.60, recline=18.0, bolster=.055)
cp.seat(it, 0.0, .760, .440, w=1.06, cushion=.42, back_h=.48, recline=24.0, bench=True)
it.rbox((-.095, -.56, ZFL), (.095, .40, .440), "Dash", .03)
cp.gear_lever(it, 0.0, -.270, .440, h=.10)
cp.rearview_mirror(it, (0.0, -.330, 1.232))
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
for ax0, ax1 in ((-2.20, AXF - RA), (AXF + RA, AXR - RA), (AXR + RA, 2.16)):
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
    u_.tube([(s * .58, 2.09, .250), (s * PX, 2.16, PZ), (s * PX, YP - .10, PZ)], .030, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: ten swept blades ---------------------------------------------------------------------------------------
WW, RIM = .225, .2413
af = cw.flange_a(WW)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.006), valve=False,
             disc=dict(r=.158, a=af - .086, th=.022), caliper=dict(mat="RimShade"),
             face=[dict(kind="spokes", n=10, r0=.046, r1=RIM - .008, a0=af - .034, a1=af - .008, w0=.018, w1=.036, th=.024, mat="Rim", side_mat="RimShade", curve=.45, sweep=.050, K=3),
                   dict(kind="ring", prof=[(af - .062, 0.0), (af - .062, .060), (af - .032, .060), (af - .032, 0.0)], mat="Rim", N=20),
                   dict(kind="cap", r=.032, a=af - .032, h=.008, mat="RimShade", shape="flat"),
                   dict(kind="lugs", n=5, r=.048, a=af - .032, mat="RimDark", size=.008, h=.010, phase=90.0 + 36)])
cw.add_wheels(root, wheel, wheel, .7865, .806, AXF, AXR)

DIAL = (DX, DZ + .022)                                        # between the dials, and their height (cp.dashboard)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.44)
cg.save(OUT)
