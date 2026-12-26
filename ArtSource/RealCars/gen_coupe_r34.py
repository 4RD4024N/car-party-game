"""
The wide-winged Japanese coupe of 1999 ("coupe-r34"), two doors, twin-turbo straight six, four driven wheels:

  blender -b --python gen_coupe_r34.py -- <out .blend>

coupe_r34_shell.py holds the outer skin (cargrid.py's grid); here it is divided into parts. What is this car's own: the bumper that runs up
round the grille between the lamps, a wide opening with the charge cooler behind it, intakes and slots in its corners over a thin black lip;
lamps with two round units and a cut reflector in a dark housing; four round tail lamps in a panel of their own; the tall wing on two posts
(body_panel_boot_spoiler) and the finned tray between the rear bumper's feet. No lettering. One texture (coupe-r34.png beside the .blend).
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
import coupe_r34_shell as S
from caratlas import Atlas, MESH_CELL, MESH_H, MESH_W, TILES
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from coupe_r34_shell import CI, RI, NX, NR, NC, SK, JS, AXF, AXR, WR, ZC, RA

Geo = cp.Geo
NAME = "coupe-r34"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
BACK = Vector((0, 1, 0))
AHEAD = Vector((0, -1, 0))


class Mine(Atlas):
    """This car's own pictures: the round tail lamps (s round them, t from the middle out), the head lamp's dark housing and its cut
    reflector, the indicator's flutes, the red cam covers of a straight six."""

    def _tail(self, s, t):
        outer = s < .5
        a = (s * 2 % 1) * 4 % 1                                   # one of the lamp's 32 sides: the picture holds four, which repeat
        ring = np.array((.46, .012, .012)) * (.62 + .30 * ((a * 2 % 1) > .5) + .22 * np.sin(np.pi * np.clip((t - .5) / .45, 0, 1)))[..., None]
        fine = .84 + .20 * ((t * 22 % 1) > .5) + .10 * ((a * 2 % 1) > .5)
        core = np.where(outer[..., None], np.array((.78, .030, .024)), np.array((.92, .30, .018))) * fine[..., None]
        core = core * (1.12 - .45 * t)[..., None]
        c = self._mix(core, ring, self._step(t, .50, .02))
        c = self._mix(c, (.060, .003, .003), self._band(t, .475, .535, .02))
        return self._mix(c, (.085, .003, .003), self._step(t, .925, .02))

    def _lamp(self, s, t):
        """The housing: smoked grey, darker to its ends."""
        v = .014 + .014 * np.sin(np.pi * np.clip(s, 0, 1)) + .005 * ((t * 20 % 1) > .5)
        return v[..., None] * np.array((.97, 1.0, 1.04))

    def _corner(self, s, t):
        """The reflector's facets, each with its own share of sky and road."""
        i, j = np.floor(s * 7).astype(int), np.floor(t * 3).astype(int)
        fs, ft = s * 7 % 1, t * 3 % 1
        light = np.array((.50, .12, .30, .07, .36, .18, .05, .56, .14, .24))[(i * 7 + j * 3 + i * j) % 10]
        v = light * (.70 + .45 * np.where((i + j) % 2 == 0, fs, 1 - ft))
        v = np.where(np.minimum(np.minimum(fs, 1 - fs), np.minimum(ft, 1 - ft)) < .030, v * .6, v)
        return np.clip(v, .02, 1)[..., None] * np.array((.96, 1.0, 1.05))

    def _turn(self, s, t):
        v = .72 + .42 * np.abs(np.sin(s * np.pi * 15)) + .30 * np.exp(-((s - .55) / .25) ** 2)
        c = np.array((.66, .165, .010)) * v[..., None]
        return self._mix(c, (.16, .045, .008), 1 - self._band(s, .03, .97, .02) * self._band(t, .06, .94, .04))

    def _mesh(self, s, t):
        """Stretched wire: wide diamonds, three to the height of the shared pattern's repeat, so its measures (mesh_uv) still hold."""
        a, b = MESH_CELL, MESH_CELL * math.sqrt(3) / 3
        x, y = np.abs((s * MESH_W / a) % 1 - .5), (t * MESH_H / b) % 1 - .5
        d = np.abs(x + np.abs(y) - .5)
        tx, ty, w, h = TILES["mesh"]
        self.alpha[ty:ty + h, tx:tx + w] = 1 - self._step(d, .085, .05)
        return np.repeat(np.where((y > 0) == (x + np.abs(y) < .5), .026, .062)[..., None], 3, 2) * np.array((.97, 1.0, 1.04))

    def _amber(self, s, t):
        """The rear bumper's two lenses, fluted: left half clear, right half red."""
        v = .72 + .42 * np.abs(np.sin(s * np.pi * 2 * 11))
        c = np.where((s < .5)[..., None], np.array((.40, .41, .42)), np.array((.42, .012, .010))) * v[..., None]
        u = s * 2 % 1
        return self._mix(c, c * .25, 1 - self._band(u, .05, .95, .03) * self._band(t, .08, .92, .05))

    def _cover(self, s, t):
        red = np.array((.46, .030, .026))
        c = np.ones(s.shape + (3,)) * red * (.84 + .22 * self._band((t * 24) % 1, .2, .7, .2) * (np.abs(s - .5) > .22))[..., None]
        c = self._mix(c, (.028, .028, .030), self._band(s, .38, .62, .02) * self._band(t, .05, .95, .01))
        for k in range(6):
            d = np.hypot(s - .5, (t - .13 - .148 * k) * 2)
            c = self._mix(c, (.16, .16, .17), 1 - self._step(d, .085, .02))
            c = self._mix(c, (.05, .05, .055), 1 - self._step(d, .050, .02))
        d = np.hypot(s - .19, (t - .90) * 2)
        return self._mix(c, (.02, .02, .022), 1 - self._step(d, .11, .02))


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), LensSmoke=((0.40, 0.41, 0.43), 0.0, 0.20),
             Gloss=((0.010, 0.010, 0.011), 0.0, 0.15), LampRing=((0.26, 0.27, 0.29), 0.0, 0.30), WheelDark=((0.085, 0.088, 0.094), 0.0, 0.45), Seat=((0.050, 0.052, 0.058), 0.0, 0.70), Caliper=((0.42, 0.27, 0.07), 0.3, 0.45))
hl.materials()
_rim = cp.M["Rim"]                                                # stock wheels: dark silver-grey (the garage's rim colours replace it)
_rim.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = _rim.diffuse_color = (.185, .188, .195, 1)
_pane = cp.M["GlassLamp"]                                         # the usual pane is pale blue and greys the black housing behind it
_pane.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = _pane.diffuse_color = (.030, .032, .036, 1)
_pane.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = .10
cp.mat("GlassTail", (.030, .032, .036), 0.0, .05, .10)             # the tail lamps' pane: clear, the colours lie behind it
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
R_LI, R_DB, R_CR, R_WA, R_SH, R_GB, R_TP, R_CH = (RI[k] for k in ("li", "db", "cr", "wa", "sh", "gb", "tp", "ch"))
skin.sharpen([G[R_CH][c] for c in range(CI["LE"] + 1)])                          # the creases: the bonnet's front edge, the bumpers' foot, the door's lower line
skin.sharpen([G[R_LI][c] for c in range(NC)])
skin.sharpen([G[R_WA][c] for c in range(CI["HR"], CI["B0"] - 1)])
skin.sharpen([G[RI["le"]][c] for c in range(CI["FQ"], CI["A0"] + 1)])                    # the shelf under the lamps, the proud middle round the grille
skin.sharpen([G[r][CI["FQ"]] for r in range(RI["le"], R_CH + 1)])
skin.sharpen([G[LAST][c] for c in range(CI["WB"], CI["B1"] + 1)])
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["B1"] + 1)])
for c in ("HR", "WB", "B1"):
    skin.sharpen(T[CI[c] - NX])
skin.sharpen([T[j][S.CREASE] for j in range(1, CI["HR"] - NX + 1)])

# ---- which cell belongs to what -------------------------------------------------------------------------------------------
C_LAMP = CI["TS"] + 1                                             # the outer tail lamp's cells begin here


def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if R_GB <= r < R_TP and c < CI["FO"]:
            return "grille"
        if r < R_GB and c < CI["A0"] or r < R_CH and c < CI["FP"]:
            return "bumper_front"
        if r < R_GB and c >= CI["B1"] or r == R_GB and c >= CI["R1"]:
            return "bumper_rear"
        if R_GB <= r < R_CH and c < CI["LE"]:
            return "headlamp" + s
        if r >= R_CH and c < NX:
            return "bonnet"
        if CI["DF"] <= c < CI["DR"] and r >= R_DB:
            return "door" + s
        if c >= CI["R1"]:
            return "boot"
        if R_GB <= r < R_CH and c >= C_LAMP:
            return ("tailouter" if c < CI["R2"] else "tailinner") + s
        return "tailpanel" if c >= CI["TS"] else "body"
    if tag == "top":                                             # its rows are the ring's columns, its columns run out from the middle
        cc = r + NX
        if cc < CI["HR"]:
            return "bonnet"
        if CI["WB"] <= cc < CI["WT"] and c < NX - 1:
            return "glass_front"
        if CI["BX"] <= cc < CI["B1"] and c < NX - 1:
            return "glass_rear"
        if cc >= CI["B1"] and c < S.LID:
            return "boot"
        return "tailpanel" if cc >= CI["TS"] else "body"
    if 1 <= r < SK - 2 and CI["GS"] <= c < CI["BF"]:
        return "doorglass" + s
    if 1 <= r < SK - 2 and CI["DR"] <= c < CI["B0"]:
        return "quarter" + s
    if r < SK - 2 and CI["DF"] <= c < CI["DR"]:
        return "door" + s
    return "body"


skin.close(zone)
V, F, ZONES = skin.V, skin.F, skin.zones
seat, left, cell = skin.seat, skin.left, skin.cell
along_skin = skin.along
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
    """Paint; the belt's seal, the black between the side windows, the cowl."""
    _v, t, r, c, _s = F[fi]
    if t == "top" and r + NX == CI["HR"]:
        return "Trim"
    if t == "side":
        if r == 0 and CI["DF"] <= c < CI["B0"]:
            return "Trim"
        if 1 <= r < SK - 2 and (CI["BF"] <= c < CI["DR"] or CI["DF"] <= c < CI["GS"]):
            return "LampDark"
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


def joined(P):
    """one_sheet(), and no face keeps a corner twice: two of its corners may have lain within the joining distance, and Blender hangs on such a face."""
    one_sheet(P)
    keep = []
    for i, f in enumerate(P.f):
        at = [k for k in range(len(f)) if f[k] not in f[:k]]
        if len(at) < 3:
            continue
        P.f[i] = [f[k] for k in at]
        P.n[i] = [P.n[i][k] for k in at] if P.n[i] else None
        P.tex[i] = [P.tex[i][k] for k in at] if P.tex[i] else None
        keep.append(i)
    print("JOINED: %d faces fell away" % (len(P.f) - len(keep)))
    for name in ("f", "n", "mat", "smooth", "tex"):
        setattr(P, name, [getattr(P, name)[i] for i in keep])


def scribe(P, pts, w=.0032, up=.0010):
    """A flap's gap drawn on the skin: a closed line of places [(point, normal)...] and a dark strip along it."""
    n = len(pts)
    mid = sum((p for p, _n in pts), Vector()) / n
    a = [P.vert(p + q * up) for p, q in pts]
    b = [P.vert(p + (mid - p).normalized() * w + q * up) for p, q in pts]
    for i in range(n):
        j = (i + 1) % n
        q = [a[i], a[j], b[j], b[i]]
        nn = (P.v[q[1]] - P.v[q[0]]).cross(P.v[q[2]] - P.v[q[0]])
        P.face(q if nn.dot(pts[i][1]) > 0 else q[::-1], "LampDark", None, False)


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
LAMPS_T = [fi for z in ("tailouter_L", "tailouter_R", "tailinner_L", "tailinner_R") for fi in ZONES[z]]
OPEN = [fi for z in ("glass_front", "glass_rear", "quarter_L", "quarter_R") for fi in ZONES[z]] + LAMPS_T + \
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
    skin.skin_part(B, ZONES["tailpanel"], paint, gap=.0022, flange=0.012, wall_mat="LampDark", back=body_back, back_to=back_home)
fit.absorb(B, _bc.coarse(.5))
fit.absorb(INF, _bf.coarse(.25))
fit.absorb(INR, _br.coarse(.25))

# ---- windows and tail lamps: units of their own, seated in rounded openings ---------------------------------------------
glass = {}
for z, nm, foot, head in (("glass_front", "body_glass_front", T[CI["WB"] - NX][0], T[CI["WT"] - NX][0]), ("glass_rear", "body_glass_rear", T[CI["B1"] - NX][0], T[CI["BX"] - NX][0])):
    P = Part()
    row_ = [(p.x, p.dot((head - foot).normalized())) for p in T[CI["WB"] - NX]]
    foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
    skin.window(ZONES[z], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .050, "CarPaint" if z == "glass_rear" else (lambda q: "Trim" if q[1] < foot_b(q[0]) + .03 else "CarPaint"),
           .015, .0045, band=.026, n=8, rows=4)
    glass[nm] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = Vector((-.52, 0, .854))                                   # the side windows' tumblehome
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
skin.window(left(ZONES["quarter_L"]), Q, P, skin.on_plane((0, 1, 0), LEAN), .003, lambda q: .012 if q[0] < .7 else .030, "Trim", .013, .0034, band=.004, turn=16.0, n=7, rows=3)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
glass["body_glass_quarter_L"] = (P, lambda p: (p.y, p.z))
glass["body_glass_quarter_R"] = (fit.mirror(Part, P), lambda p: (p.y, p.z))

# tail lamps: four rounds, the outer ones larger; a red ring round a raised middle, red outside, amber inside
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse")}
ROUND = (("tailouter_L", .655, .840, .0970, 0), ("tailinner_L", .4585, .8265, .0735, .5))      # cells, x, z, radius, where its picture begins
PANE = Part()
SIDES = 32


def polar(P, st, C, R, prof, mat, s0=None):
    """A round net: prof [(share of the radius, level)...] from the middle out; s0: its half of the atlas' picture."""
    net = []
    for r, lev in prof:
        net.append([P.vert(st.lift(C + R * r * np.array((math.cos(2 * math.pi * j / SIDES), math.sin(2 * math.pi * j / SIDES))), lev)[0]) for j in range(SIDES if r else 1)])
    for k in range(len(prof) - 1):
        a, b = net[k], net[k + 1]
        (ra, _a), (rb, _b) = prof[k], prof[k + 1]
        for j in range(SIDES):
            i = (j + 1) % SIDES
            u = lambda q, t: ATLAS.uv("tail", s0 + (j % 4 + q) / 8, t)
            q = [a[0], b[j], b[i]] if len(a) == 1 else [a[j], b[j], b[i], a[i]]
            tx = None if s0 is None else [u(.5, ra), u(0, rb), u(1, rb)] if len(a) == 1 else [u(0, ra), u(0, rb), u(1, rb), u(1, ra)]
            st.face(P, q, mat, None, True, tx)


BED = .0090                                                       # how far behind its pane the coloured body lies


def tail_lamps(Q):
    whole_panel = [fi for fi in ZONES["tailpanel"]] + LAMPS_T
    pulled = skin.shrink(whole_panel, .0022)[0]                  # the lamps' cells reach the panel's own gaps: their border is drawn in with it
    for nm, x, z, R, s0 in ROUND:
        st = seat(left(ZONES[nm]), skin.on_plane((1, 0, 0), (0, 0, 1)))
        st.V = {v: pulled[v][0] for v in st.n}
        C = np.array((x, z))
        ring = lambda r: np.array([C + r * np.array((math.cos(2 * math.pi * j / SIDES), math.sin(2 * math.pi * j / SIDES))) for j in range(SIDES)])
        fit.drawn(st, Q, ring(R + .0050), "CarPaint", .014)
        L = ring(R + .0050)
        st.ring(Q, [(st.inset(L, -.0010), .0004), (st.inset(L, .0010), .0012), (st.inset(L, .0030), .0020), (st.inset(L, .0050), .0026), (st.inset(L, .0062), .0010), (st.inset(L, .0066), -BED - .003)], "LampDark")
        bump = .0070                                             # the middle stands proud of the ring
        prof = [(0, -BED + bump + .003), (.25, -BED + bump + .002), (.46, -BED + bump), (.50, -BED), (.72, -BED - .002), (.93, -BED), (.985, -BED + .001)]
        polar(Q, st, C, R, prof, "Trim", s0)
        polar(PANE, st, C, R, [(0, .0098), (.25, .0092), (.44, .0072), (.50, .0036), (.55, .0024), (.80, .0024), (.94, .0012), (.985, -.0010)], "GlassTail")
        up = lambda a, b: [({.50: .525}.get(r, r) if a == 0 else r, l + .0036) for r, l in prof if a - 1e-6 <= r <= b + 1e-6]
        polar(RIGP["Brake"], st, C, R, up(0 if s0 == 0 else .50, .93), "LampShell")
        if s0:
            polar(RIGP["TurnRear"], st, C, R, up(0, .46), "LampShell")
        k = Part()                                               # its back, seen from the boot
        polar(k, st, C, R, [(0, -.030), (1.03, -.022)], "PanelCavity")
        for f in k.f:
            f.reverse()
        fit.absorb(INR, k)
        fit.absorb(INR, fit.mirror(Part, k))


def tip_corners(Q):
    """The wing's corners round the head lamp's outer end."""
    st = seat([fi for fi in left(ZONES["headlamp_L"]) if F[fi][3] >= CI["FC"]], along_skin)
    a1 = st.P[:, 0].max()
    L, tags = st.rounded(1e-5, lambda q: .040 if q[1] > .65 else .008)
    st.opening(Q, L, tags, "CarPaint", depth=.0025, only=lambda q: q[0] > a1 - .070)


# dark behind the gap between the boot lid and the inner lamp, whose cells carry no flange of their own
for sx in (1, -1):
    net = [[B.vert(pt(r_, CI["R1"] + d_, 0, .0165, sx)) for d_ in (.40, 0, -.40)] for r_ in range(R_GB, R_CH + 2)]
    for a_, b_ in zip(net, net[1:]):
        for i_ in range(2):
            q = [a_[i_], a_[i_ + 1], b_[i_ + 1], b_[i_]]
            n_ = (B.v[q[1]] - B.v[q[0]]).cross(B.v[q[2]] - B.v[q[0]])
            B.face(q if n_.y > 0 else q[::-1], "LampDark", None, False)

Q = Part()
tail_lamps(Q)
tip_corners(Q)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
joined(B)

# the fuel flap, on the car's right only
flap = [(p.x, p.y) for p in sk.round_poly([Vector(p) for p in ((1.515, .768), (1.680, .775), (1.690, .905), (1.530, .900))], [.018] * 4, 3)]
scribe(B, [hit((-3, y, z), (1, 0, 0)) for y, z in fit.dense(flap, .03)])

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
            own = LIP_F if ax < 0 and i < R_GB else LIP_R if ax > 0 and i >= len(edge) - 1 - R_GB else None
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
Z_BAY, X_BAY, Y_RAD, Y_FW = 0.270, 0.535, -2.070, -0.900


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
    zs = S.HOOD_Z(AXF) - 0.100
    g.cyl((sx * .595, AXF + .02, 0.66), (sx * .595, AXF + .02, zs), 0.096, "CarPaint", 10, r1=0.084, caps=False)
    g.cyl((sx * .595, AXF + .02, zs - .004), (sx * .595, AXF + .02, zs + .004), 0.080, "BeamSteel", 10)
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-.745, -.37, 0, .37, .745)] for y, z in ((.04, .868), (0, .74), (0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 9, 12)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, min(p.y + .04, -.880), .868)) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam0 = both_row(lambda c, s: pt(R_CH, c, 0, .022, s) + Vector((0, 0, -.004)), 0, CI["FP"])
slam1 = [Vector((p.x, max(Y_RAD, p.y + .02), .664)) for p in slam0]
sheet(g, [slam0, slam1, [Vector((p.x, p.y, .630)) for p in slam1]], "CarPaint", (0, .5, 1))
for s in (1, -1):                                                # radiator frame, legs, crush cans
    g.box((s * .450, Y_RAD - .016, .215) if s > 0 else (-.560, Y_RAD - .016, .215), (.560, Y_RAD + .012, .545) if s > 0 else (-.450, Y_RAD + .012, .545), "CarPaint")
    lo, hi = sorted((s * .400, s * .490))
    g.box((lo, Y_RAD + .010, .375), (hi, -1.740, .485), "CarPaint")
    g.box((lo + .005, nose(.45) + .125, .414), (hi - .005, Y_RAD - .016, .496), "EngineMetal")
g.box((-.560, Y_RAD - .030, .200), (.560, Y_RAD + .020, .248), "Chassis")
xs = np.linspace(-.600, .600, 9)
fs = g.sweep([Vector((x, nose(x) + .150, .510)) for x in xs], [(0.022, 0.034), (0.004, 0.010), (0.004, -0.010), (0.022, -0.034), (-0.018, -0.034), (-0.018, 0.034)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
g.box((-.690, -2.020, .300), (-.600, -1.900, .470), "Reservoir")
INF.geo(g)
for s in (1, -1):                                                # radiator from the front, the fans from the engine's side
    a, b = sorted((0.0, s * .450))
    picture(INF, "rad", [(a, Y_RAD, .250), (b, Y_RAD, .250), (b, Y_RAD, .625), (a, Y_RAD, .625)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .262), (a, Y_RAD + .045, .262), (a, Y_RAD + .045, .655), (b, Y_RAD + .045, .655)], s < 0)
g = Geo()
g.box((-.400, Y_RAD + .030, .640), (.400, Y_RAD + .050, .664), "EngineBlock")
# the engine: a long upright six under red covers; intake with its six pipes on the car's left, two turbos on the right
ze = S.HOOD_Z(-1.72) - .075
Y0, Y1 = -1.740, -1.000
g.box((-.120, Y0, .300), (.120, Y1, ze - .090), "EngineBlock")
g.box((-.125, Y0 + .010, ze - .090), (.125, Y1 - .010, ze - .004), "EngineCoverRed")
g.box((-.105, Y0 - .045, .320), (.105, Y0, ze - .060), "EnginePlastic")
g.cyl((.265, Y0 + .040, ze - .100), (.265, Y1 - .060, ze - .100), .050, "EngineBright", 10)
for k in range(6):
    y = Y0 + .085 + .114 * k
    g.bar((.245, y, ze - .110), (.110, y, ze - .150), .044, .040, "EngineMetal")
    g.bar((-.110, y, ze - .150), (-.185, y, ze - .200), .034, .030, "EngineHeader")
g.box((-.225, Y0 + .050, ze - .240), (-.175, Y1 - .060, ze - .180), "EngineHeader")
for y in (-1.600, -1.260):
    g.cyl((-.255, y, ze - .190), (-.255, y + .100, ze - .190), .070, "EngineBright", 10)
    g.cyl((-.255, y + .100, ze - .190), (-.255, y + .150, ze - .190), .055, "EngineHeader", 10)
g.tube([(-.255, -1.600, ze - .130), (-.300, -1.820, ze - .100), (-.150, -1.900, ze - .085), (.150, -1.900, ze - .085), (.265, -1.830, ze - .095), (.265, Y0 + .040, ze - .100)], .034, "EngineBright", 7)
g.tube([(-.595, AXF + .02, ze + .012), (0, AXF + .02, ze + .030), (.595, AXF + .02, ze + .012)], .014, "BeamSteel", 6)      # the bar between the towers
g.box((.350, -1.090, .480), (.500, -.930, .720), "Battery")
g.box((-.510, -1.980, .440), (-.350, -1.740, .690), "EnginePlastic")
INF.geo(g)
picture(INF, "cover", [(-.125, Y0 + .010, ze), (.125, Y0 + .010, ze), (.125, Y1 - .010, ze), (-.125, Y1 - .010, ze)])

# ---- behind the rear bumper and under the boot lid
Z_BOOT, XB, YB0, YB1 = 0.430, .520, 1.500, 2.030
bg = Geo()
C_L = CI["R1"]
for sx in (1, -1):
    rows = []
    for j in thin(range(CI["B1"] - NX, len(T)), 5):
        e = T[j][S.LID]
        rows.append([Vector((sx * (e.x + .010), e.y, e.z - .016)), Vector((sx * XB, max(1.560, min(e.y, YB1)), .900)), Vector((sx * XB, max(YB0, min(e.y, YB1)), Z_BOOT))])
    sheet(bg, rows, "BootLiner", lambda c, sx=sx: Vector((-sx, 0, .5)))
    up_ = [G[r][C_L] for r in thin(range(R_GB + 1, NR), 4)]
    sheet(bg, [[Vector((sx * (p.x + .010), p.y - .020, p.z)) for p in up_], [Vector((sx * XB, YB1, p.z)) for p in up_]], "BootLiner", lambda c, sx=sx: Vector((-sx * .3, 1, 0)))
b1 = [T[CI["B1"] - NX][i] for i in (0, 2, 4, S.LID)]
fr = [(-1, q) for q in b1[:0:-1]] + [(1, q) for q in b1]
sheet(bg, [[Vector((s * p.x, p.y - .006, p.z - .016)) for s, p in fr], [Vector((s * min(p.x, XB), min(p.y, 1.56), .900)) for s, p in fr],
           [Vector((s * min(p.x, XB), YB0, Z_BOOT)) for s, p in fr]], "BootLiner", (0, 1, .4))
le = both_row(lambda c, s: pt(R_GB + 1, CI["R0"] - c, 0, .018, s) + Vector((0, 0, -.004)), 0, CI["R0"] - C_L)
le = thin(le, 7)
sheet(bg, [le, [Vector((p.x * 1.3, YB1 + .020, p.z - .010)) for p in le], [Vector((p.x * XB / abs(le[0].x), YB1, Z_BOOT)) for p in le]], "BootLiner", (0, -1, .6))
bg.box((-XB, YB0, Z_BOOT - .006), (XB, YB1, Z_BOOT), "BootLiner")


def tail_in(x, z):
    return Vector((x, tail(x) - .150, z))


sheet(bg, [[tail_in(x, z) for x in np.linspace(-.660, .660, 9)] for z in (.345, .690)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    e = tail_in(.660, .4)
    sheet(bg, [[Vector((s * .660, y, z)) for y in (e.y, AXR + RA + .02)] for z in (.345, .690)], "CarPaint", (s, 0, 0))
    lo, hi = sorted((s * .440, s * .550))
    bg.box((lo, tail(.5) - .150, .480), (hi, tail(.5) - .090, .580), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .074, .530)) for x in np.linspace(.600, -.600, 9)], [(.022, .048), (.004, .012), (.004, -.012), (.022, -.048), (-.018, -.048), (-.018, .048)],
              "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
bg.cyl((-.120, 1.720, .245), (-.120, 1.720, .425), .222, "CarPaint", 14)
INR.geo(bg)

body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s_, m_ in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m_(PANE).build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels ---------------------------------------------------------------------------------------------------------------
skin.panel(ZONES["bonnet"], paint).build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# front bumper: it runs up round the grille; a wide opening with the charge cooler, in each corner an indicator, an intake and a slot
ZB_, ZG = ZONES["bumper_front"], ZONES["grille"]
SN = S.s_nose
pick = lambda cells, r0, r1, c0, c1: [fi for fi in cells if r0 <= cell(fi)[0] < r1 and c0 <= cell(fi)[1] < c1]
mouth = pick(ZB_, R_LI, R_SH, 0, CI["FO"])
intake = pick(ZB_, R_LI, R_CR, CI["FP"], CI["FC"] + 1)
signal = pick(ZB_, R_CR, R_SH, CI["F2"], CI["FC"] + 1)
slot = pick(ZB_, 0, R_LI, CI["FP"], CI["FC"] + 1)
hole = mouth + intake + signal + slot


def pressed(Q, cells, pts, radii, wide, depth, turn=.004):
    """An opening whose paint falls in to it: (its seat, its outline). wide(q): how far the paint begins to fall before it."""
    st = seat(cells, whole)
    K, _t = outline(st, pts, radii)
    O, tags = tagged(st, grown(st, K, wide), True)
    i = int(np.argmin(np.linalg.norm(grown(st, K, wide) - O[0], axis=1)))
    K = np.roll(K, -i, 0)
    st.opening(Q, O, tags, "CarPaint", depth=0)
    press(Q, st, O, K, depth, turn)
    return st, K


def dark_box(st, Q, K, at, depth, n, rows):
    """box_in() for a pressed opening: the walls begin a hair outside the paint's inner edge (which ends at 'at'), so no light shows between the two."""
    LI = st.inset(K, .0015)
    st.ring(Q, [(st.inset(K, -.0005), .0010 - at), (LI, -.004 - at), (LI, -depth)], "LampDark", smooth=False)
    st.ladder(Q, LI, n, rows, "LampDark", lambda q, e, x, f: -depth, close=False, exact=True)


def corner(Q):
    st, K = pressed(Q, left(intake), [(SN(x), z) for x, z in ((.452, .2740), (.726, .2700), (.738, .3620), (.440, .3660))], [.008, .016, .016, .008],
                    lambda q: .0070 + .016 * sm((SN(.52) - q[0]) / .07) + .009 * sm((.300 - q[1]) / .02), .0200)
    dark_box(st, Q, K, .0240, .050, 5, 2)
    st.ladder(Q, st.inset(K, .001), 5, 2, "LampMesh", lambda q, e, x, f: -.0290, close=False, exact=True, face_uv=ATLAS.mesh_uv)
    st, K = pressed(Q, left(slot), [(SN(x), z) for x, z in ((.420, .1860), (.690, .1900), (.706, .2215), (.428, .2235))], [.007] * 4, lambda q: .0050, .0060)
    dark_box(st, Q, K, .0100, .040, 5, 1)
    st, K = pressed(Q, left(signal), [(SN(x), z) for x, z in ((.610, .4370), (.716, .4370), (.716, .4990), (.610, .4990))], [.012] * 4, lambda q: .0050, .0040, .010)
    st.bead(Q, st.inset(K, .0003), .0040, -.0030, "Trim", sink=.012)
    N = st.inset(K, .0036)

    def level(q, e, x, f, up=0.0):
        return -.0060 + .0045 * sm(e / .010) + up
    st.ladder(Q, N, 5, [0, .15, .85, 1], "turn", level, uv=lambda a, f: ATLAS.uv("turn", a, f), exact=True)
    st.ladder(RIGP["TurnFront"], N, 5, [0, .15, .85, 1], "LampShell", glow(level), exact=True)


P = Part()
with skin.holes(set(hole) | set(ZG)):
    skin.skin_part(P, [fi for fi in ZB_ if fi not in set(hole)], paint, back="PanelCavity", wall_mat="LampDark", flange=.010)
twice(P, corner)
pts, radii = across([(0, .2760, 0), (.318, .2760, .022), (.350, .4700, .026), (0, .4700, 0)], SN)             # wider at its top; round it a broad painted frame
st, K = pressed(P, mouth, pts, radii, lambda q: .0260, .0300, .006)
LI = st.inset(K, .0015)
st.ring(P, [(st.inset(K, -.0005), -.0350), (LI, -.0400), (LI, -.095)], "LampDark", smooth=False)
st.ladder(P, LI, 12, 2, "Trim", lambda q, e, x, f: -.095, close=False, exact=True, uv=lambda a, f: ATLAS.uv("cooler", a, f))
BOX = np.array([(SN(x) * s if x else 0.0, z) for x, z, s in ((.350, .2770, -1), (.350, .2770, 1), (.350, .4690, 1), (.350, .4690, -1))])     # a plain rectangle: the walls cut it
st.ladder(P, BOX, 14, 3, "LampMesh", lambda q, e, x, f: -.0420, close=False, exact=True, face_uv=ATLAS.mesh_uv)
# the grille's opening, in the bumper; the grille itself comes off
GR = Part()
st = seat(ZG, whole)
L, tags = outline(st, *across([(0, .5780, 0), (.3190, .5780, .014), (.3150, .6575, .016), (0, .6575, 0)], SN))
st.opening(P, L, tags, "CarPaint", depth=.030)
LI = st.inset(L, .0015)
st.ring(GR, [(st.inset(L, -.0005), -.0290), (LI, -.0325), (LI, -.075)], "LampDark", smooth=False)
st.ladder(GR, LI, 12, 1, "LampDark", lambda q, e, x, f: -.075, close=False, exact=True)
st.ladder(GR, LI, 12, 1, "LampMesh", lambda q, e, x, f: -.0330, close=False, exact=True, face_uv=ATLAS.mesh_uv)
k = len(GR.f)
st.ladder(GR, LI, 8, 1, "PanelCavity", lambda q, e, x, f: -.079, close=False)
for i in range(k, len(GR.f)):
    GR.f[i].reverse()
behind(P, mouth, .099)
behind(P, intake, .054)
behind(P, slot + signal, .050)
g = Geo()                                                        # the splitter: a black blade of its own under the lip, standing out before it
path = both_row(lambda c, s: pt(0, c, 0, .004, s), 0, CI["A0"] - 1)
g.shade(30, g.sweep(path, [(-.060, -.020), (.030, -.022), (.040, -.018), (.041, -.010), (.034, -.005), (.004, .003), (-.060, .003)], "LampDark", up=(0, 0, 1),
                    scale=lambda i, t: (1 - .55 * sm((abs(2 * t - 1) - .72) / .28), 1)))
P.geo(g)
fit.absorb(P, LIP_F)
joined(P)
P.build("body_panel_bumper_front", body)
GR.build("body_panel_grille", body)

# rear bumper: the number plate's place between the reversing lamp (left) and the fog lamp (right); a black finned tray between its feet
ZR_ = ZONES["bumper_rear"]
ST_ = lambda x: S.SMAX - S.s_tail(x)
niche = pick(ZR_, R_DB, R_SH, CI["R1"] - 1, NC)
P = Part()
with skin.holes(niche):
    skin.skin_part(P, [fi for fi in ZR_ if fi not in set(niche)], paint, back="PanelCavity", wall_mat="LampDark", flange=.014)
pts, radii = across([(0, .4700, 0), (.186, .4700, .008), (.192, .5120, .004), (.334, .5120, .012), (.334, .6000, .012), (0, .6000, 0)], ST_)
st, K = pressed(P, niche, pts, radii, lambda q: .0060, .0050)
box_in(st, P, K, .034, n=12, rows=2)
for s, m_ in ((1, "LensSmoke"), (-1, "LensRed")):
    q_ = [(s * ST_(x), z) for x, z in ((.203, .5190), (.327, .5190), (.327, .5930), (.203, .5930))]
    O_ = np.array([(p.x, p.y) for p in sk.round_poly([Vector(p) for p in q_], [.008] * 4, 3)])
    O_ = O_ if sk.area2(O_) > 0 else O_[::-1]
    st.ring(P, [(O_, -.034), (O_, -.0080), (st.inset(O_, .002), -.0060)], m_)
    st.ladder(P, st.inset(O_, .002), 4, 2, m_, lambda q, e, x, f: -.0060, close=False, exact=True, uv=lambda a, f, s=s: ATLAS.uv("amber", (a if s > 0 else 1 + a) * .5, f))
    if s > 0:
        R_ = np.array([(p.x, p.y) for p in sk.round_poly([Vector(p) for p in q_], [.008] * 4, 3)])
        R_ = R_ if sk.area2(R_) > 0 else R_[::-1]
        st.ladder(RIGP["Reverse"], R_, 4, 2, "LampShell", lambda q, e, x, f: -.0030, close=False, exact=True)
behind(P, niche, .038)
g = Geo()
diffuser(g, .612, (.420, -.050), (.225, -.190), (-.520, -.130, .130, .560), .018, mat="Trim", fin_half=.006)
for s in (1, -1):                                                # two painted teeth hang from its middle
    y = hit((s * .240, 4, .455), (0, -1, 0))[0].y
    fin(g, s * .240, [(y + .001, .4600), (y - .003, .3950), (y - .016, .3520), (y - .070, .3520), (y - .070, .4600)], "CarPaint", .012)
P.geo(g)
fit.absorb(P, LIP_R)
joined(P)
P.build("body_panel_bumper_rear", body)

# boot lid with the high brake lamp; the wing on its two posts
P = Part()
with skin.holes(LAMPS_T):
    skin.skin_part(P, ZONES["boot"], paint, back="PanelCavity", wall_mat="LampDark", flange=.010)


def strip(P_, x0, x1, z0, z1, up, mat, n=4):
    """A flat piece on the tail between two heights."""
    rows = [[(lambda h: h[0] + h[1] * up)(hit((x, 4, z), (0, -1, 0))) for x in np.linspace(x0, x1, n + 1)] for z in (z0, (z0 + z1) / 2, z1)]
    for a, b in zip(rows, rows[1:]):
        for i in range(n):
            P_.face([P_.vert(p) for p in (a[i + 1], a[i], b[i], b[i + 1])], mat, None, True)


strip(P, -.088, .088, .9700, 1.0000, .0012, "LampDark", 6)
strip(P, -.082, .082, .9740, .9960, .0030, "LensRed", 6)
strip(RIGP["Brake"], .001, .082, .9740, .9960, .0060, "LampShell", 3)
P.build("body_panel_boot", body)

g = Geo()
AIR = [(0, 0), (.022, .015), (.075, .027), (.150, .036), (.232, .050), (.232, .043), (.150, .015), (.075, -.004), (.022, -.010)]      # the blade's section: y, z
Y_W, Z_W = 1.880, 1.150


def section(x, grow=1.0, dy=0.0, dz=0.0, thick=1.0):
    my, mz = .120, .018
    return [Vector((x, Y_W + my + dy + (y - my) * grow, Z_W + mz + dz + (z - mz) * grow * thick)) for y, z in AIR]


ENDS = []                                                        # the pods at its ends: they swell out of the blade and close in a round
for t in (0, .10, .22, .36, .50, .64, .77, .88, .95, 1):
    fat = sm(t / .55) if t < .55 else math.sqrt(max(.10, 1 - ((t - .55) / .47) ** 2))
    ENDS.append((lerp(.604, .722, t), lerp(1.0, 1.14, fat) if t < .55 else lerp(.50, 1.14, fat), .016 * t, .002 * fat, lerp(1.0, 2.35, fat)))
secs = [section(-e[0], *e[1:]) for e in ENDS[::-1]] + [section(x) for x in (-.40, -.20, 0, .20, .40)] + [section(e[0], *e[1:]) for e in ENDS]
loop_ = lambda q: q + q[:1]
for a, b in zip(secs, secs[1:]):
    m = sum(a + b, Vector()) / (2 * len(a))
    g.grid([loop_(a), loop_(b)], "CarPaint", lambda c, m=m: c - Vector((c.x, m.y, m.z)))
g.poly(secs[0], "CarPaint", (-1, 0, 0))
g.poly(secs[-1], "CarPaint", (1, 0, 0))
flap_ = [(.128, .040), (.246, .066), (.247, .058), (.128, .030)]                                                                  # the black blade over its rear half
rows = [[Vector((x, Y_W + y, Z_W + z)) for y, z in flap_ + flap_[:1]] for x in np.linspace(-.606, .606, 7)]
g.grid(rows, "LampDark", lambda c: Vector((0, 0, 1 if c.z > Z_W + .044 + (c.y - Y_W - .187) * .22 else -1)) if abs(c.y - Y_W - .187) < .05 else Vector((0, c.y - Y_W - .187, 0)), smooth=False)
for s in (1, -1):                                                # a post: broad on the lid, slim under the blade
    x = s * .448
    zf = lambda y: hit((x, y, 3), (0, 0, -1))[0].z - .004
    rows = []
    for f, y0, y1, h, dx in ((0, 1.848, 2.070, .034, 0), (.10, 1.860, 2.060, .026, 0), (.24, 1.888, 2.046, .017, 0), (.60, 1.902, 2.046, .014, .004), (1, 1.905, 2.055, .014, .008)):
        z_ = lambda y: lerp(zf(y), Z_W + .002 + .06 * (y - 1.90), f)
        ring_ = [(-h * .35, y0), (h * .35, y0), (h, lerp(y0, y1, .25)), (h, lerp(y0, y1, .75)), (h * .35, y1), (-h * .35, y1), (-h, lerp(y0, y1, .75)), (-h, lerp(y0, y1, .25))]
        rows.append([Vector((x + s * dx + a, y, z_(y))) for a, y in ring_])
    for a, b in zip(rows, rows[1:]):
        g.grid([loop_(a), loop_(b)], "CarPaint", lambda c, x=x: Vector((c.x - x, (c.y - 1.965) * .3, .0)))
g.shade(62)
Part().geo(g).build("body_panel_boot_spoiler", body)


# doors with their glass
def side_x(y, z):
    return hit((3, y, z), (-1, 0, 0))[0].x


DQ, DG = Part(), Part()
cells = ZONES["doorglass_L"]
hi = max(V[v].dot(LEAN) for fi in cells for v in F[fi][0])
skin.window(cells, DQ, DG, skin.on_plane((0, 1, 0), LEAN), .003, lambda q: .30 if (q[0] < .05 and q[1] > hi - .06) else .012, "Trim", .013, .0034, turn=14.0, n=9, rows=3)
for s, sx in (("L", 1), ("R", -1)):
    P = Part()
    with skin.holes(ZONES["doorglass_" + s]):
        skin.skin_part(P, ZONES["door_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
    fit.absorb(P, DQ if sx > 0 else fit.mirror(Part, DQ))
    g = Geo()
    yh, zh = .355, .810
    x0 = min(side_x(yh - .10, zh), side_x(yh + .10, zh))
    g.rbox((sx * (x0 - .020), yh - .118, zh - .034), (sx * (x0 + .0030), yh + .118, zh + .034), "LampDark", .0025, 1)
    g.rbox((sx * (x0 - .012), yh - .108, zh - .012), (sx * (x0 + .0095), yh + .108, zh + .028), "CarPaint", .006, 1)
    lo, hi_ = sorted((sx * .752, sx * .716))
    g.box((lo, -.58, .440), (hi_, .40, .500), "Dash")                                                                    # its card inside
    g.shade(35)
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    (DG if sx > 0 else fit.mirror(Part, DG)).build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

# head lamps: a dark housing; inside a round unit with its glass ball, in the middle a cut reflector, outside the small round lamp
H, L_ = Part(), Part()
zl = left(ZONES["headlamp_L"])
_c = seat(zl, along_skin).P
ca, ci = _c[:, 0].max(), _c[:, 0].min()
DEEP = .090
skin.lamp_unit(H, L_, zl, lambda q: .010 if q[0] < ci + .12 else (.040 if q[1] > .65 else .008) if q[0] > ca - .07 else .006, BACK, DEEP, "lamp", 7, "GlassLamp")
for i, m in enumerate(H.mat):                                    # black inside: the atlas would shine grey with the sky
    if m in ("lamp", "LampBezel", "LampBlack"):
        H.mat[i], H.tex[i] = "LampDark", None
k = Part()                                                       # all of it once more behind, so no slit shows the road
for fi in zl:
    k.face([k.vert(V[v] + BACK * (DEEP + .008)) for v in F[fi][0]], "LampBlack")
fit.absorb(H, k)
PANE_ = BVHTree.FromPolygons([tuple(p) for p in L_.v], [q for q in L_.f])


def glass_y(places):
    """How far forward something may stand behind the glass: the rearmost the pane comes over these (x, z) places."""
    ys = [PANE_.ray_cast(Vector((x, -4, z)), Vector((0, 1, 0)))[0] for x, z in places]
    ys = [p.y for p in ys if p]
    return max(ys) + .0065


around = lambda x, z, r: [(x + r * math.cos(t), z + r * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 16, False)]
g, g2 = Geo(), Geo()
for x, z, r, ball in ((.4770, .6410, .0480, .0300), (.7130, .6610, .0360, .0235)):
    p = Vector((x, glass_y(around(x, z, r + .003)), z))
    g.lathe([(-.070, r), (-.001, r + .002), (.0010, r), (.0005, r - .0050), (-.0080, r - .0075), (-.0190, ball + .001)], ["LampDark", "LampRing", "LampRing", "LampSilver", "LampSilver" if r > .04 else "LampDark"], p, AHEAD, 24)
    c = p - AHEAD * .0185
    g.dome(c, AHEAD, ball, ball * .42, "LampLens", 20, 3)
    if r > .04:
        g2.dome(c + AHEAD * .003, AHEAD, ball, ball * .42, "LampShell", 20, 3)
x, z, w, h = .5960, .6520, .0560, .0480                         # the reflector: its face runs with the glass, a shallow bowl of facets
CUT = [(-1, -.94), (.90, -1), (1, .86), (-.94, 1)]
YS_ = [glass_y([(x + a * (w + .004), z + b * (h + .004))]) + .004 for a, b in CUT]
edge_ = lambda k, d: [Vector((x + a * (w + k), y + d, z + b * (h + k))) for (a, b), y in zip(CUT, YS_)]
out_ = lambda q: Vector((q.x - x, 0, q.z - z))
g.grid([loop_(edge_(.0040, .060)), loop_(edge_(.0040, 0))], "LampDark", out_, smooth=False)
g.grid([loop_(edge_(.0040, 0)), loop_(edge_(0, .0005))], "LampRing", AHEAD, smooth=False)
H.geo(g)


def bowl(u, v, d):
    c = edge_(0, d)
    return c[0].lerp(c[1], u).lerp(c[3].lerp(c[2], u), v) + BACK * .020 * (1 - (2 * u - 1) ** 2) * (1 - .4 * (2 * v - 1) ** 2)


p = bowl(.5, .5, -.004)                                         # the main beam's bulb: only this lights up in it
g2.dome(p, (AHEAD + Vector((.25, 0, 0))).normalized(), .027, .009, "LampShell", 20, 3)
for i in range(6):
    for j in range(3):
        q = [(i / 6, j / 3), ((i + 1) / 6, j / 3), ((i + 1) / 6, (j + 1) / 3), (i / 6, (j + 1) / 3)]
        H.face([H.vert(bowl(a, b, 0)) for a, b in q], "Trim", None, True, [ATLAS.uv("corner", a, b) for a, b in q])
RIGP["Headlight"].geo(g2)
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))

# mirrors: painted, on a foot at the door window's corner
g = Geo()
x0, x1, y0, y1, z0, z1 = .806, .978, -.560, -.415, .930, 1.058
m_ = Geo()
m_.rbox((x0, y0, z0), (x1, y1, z1), "CarPaint", .036, 2)
cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
for v in m_.bm.verts:
    t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
    o = (v.co.x - x0) / (x1 - x0)
    v.co.x, v.co.z = cx + (v.co.x - cx) * lerp(.80, 1.0, t ** .5), cz + (v.co.z - cz) * lerp(.60, 1.0, t ** .5) * lerp(1.0, .86, o)
    v.co.y += .16 * (v.co.x - x0)
m_.shade(50)
g.stamp(m_)
m_.bm.free()
out = [(p.x, p.y) for p in sk.round_poly([(x0 + .013, z0 + .012), (x1 - .013, z0 + .020), (x1 - .013, z1 - .020), (x0 + .013, z1 - .012)], [.036] * 4, 3)]
g.poly([(a, y1 + .0015 + .16 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
g.bar((.742, -.590, .936), (x0 + .060, -.495, .968), .096, .040, "CarPaint", (0, 0, 1), .012)
cp.side_pair(g, "body_panel_mirror", body)

# small parts on the body
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.54, -.780), (.16, -.850), blade=.54)
cp.wiper(d, SG, (-.06, -.870), (-.44, -.800), blade=.48)
xr = side_x(-.905, .715)
lean_ = (side_x(-.930, .715) - side_x(-.880, .715)) / .050       # the wing falls away behind the wheel: the repeater lies along it


def along_wing(g_, box, *how):
    """A box on the left wing, turned with the skin."""
    q = Geo()
    q.rbox(box[0], box[1], *how)
    for v in q.bm.verts:
        v.co.x -= lean_ * (v.co.y + .905)
    g_.stamp(q)
    g_.stamp(q, mirror=True) if g_ is d else None
    q.bm.free()


along_wing(d, ((xr - .006, -.9385, .7015), (xr + .0065, -.8715, .7285)), "LensAmber", .004, 1)
for s in (1, -1):
    cs = list(range(CI["A1"] + 1, CI["B0"]))                     # a slim black skirt under each door
    k_ = [sm(min(i, len(cs) - 1 - i) / 2.5) for i in range(len(cs))]
    edge_ = lambda f, up, o: [pt(R_LI, c, 0, -o * k - .001, s) * (1 - f) + pt(0, c, 0, -o * k - .001, s) * f + Vector((0, 0, up * k)) for c, k in zip(cs, k_)]
    d.grid([edge_(.30, .004, .001), edge_(.55, 0, .012), edge_(.85, 0, .014)], "CarPaint", (s, 0, .4), smooth=False)
    d.grid([edge_(.85, 0, .014), edge_(1, 0, .004)], "LampDark", (s * .3, 0, -1), smooth=False)
g = Geo()
along_wing(g, ((xr - .001, -.9410, .6990), (xr + .0095, -.8690, .7310)), "LampShell", .004, 1)
RIGP["TurnSide"].geo(g)
d.rbox((.235, 1.770, .185), (.600, 2.040, .345), "Chassis", .045, 1)
Part().geo(d).build("body_details", body)
d = Geo()                                                        # the tail pipe by itself: the garage changes it
TIP = ((.392, .326),)
YP, PR = 2.262, .062
for x, z in TIP:
    cp.exhaust_tip(d, (x, YP, z), r=PR, length=.20, N=24)
Part().geo(d).build("body_exhaust", body)
for n_, (x, z) in enumerate(TIP):
    cp.exhaust_mouth(n_ + 1, (x, YP, z), PR, body)

rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    if nm != "Reverse":                                          # there is one reversing lamp, on the left
        fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# ---- cabin ----------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL, YF, YS, YR = .215, -.885, .800, 1.180                       # floor, front wall, where the wheel boxes begin, the rear seat's back
XI, XWB = .715, .512
it.poly([(-XI, YF, ZFL), (XI, YF, ZFL), (XI, YS, ZFL), (XWB, YS, ZFL), (XWB, YR, ZFL), (-XWB, YR, ZFL), (-XWB, YS, ZFL), (-XI, YS, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * XI, y, ZFL) for y in (YF, -.76)], [(s * .728, y, .850) for y in (YF, -.76)]], "Interior", (-s, 0, 0))
    it.grid([[(s * XI, y, ZFL) for y in (-.76, 0, .56)], [(s * .765, y, .325) for y in (-.76, 0, .56)]], "Interior", (-s, 0, 0))
    low_ = [(XI, .56), (XI, YS), (XWB, YS), (XWB, YR)]
    it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .740) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
    it.poly([(s * XWB, YS, .740), (s * XI, YS, .740), (s * XI, YR, .740), (s * XWB, YR, .740)], "Interior", (0, 0, 1))
    it.grid([[(s * XI, y, .740) for y in (.56, .90, YR)] + [(s * .665, 1.35, .850)], [(s * x, y, z) for x, y, z in ((.735, .56, .938), (.722, .90, .955), (.700, YR, .970), (.655, 1.36, .978))]], "Interior", (-s, 0, 0))
    it.rbox((s * .745, -.70, .300), (s * .776, .33, .320), "Trim", .006, 1)                                          # sill plate
it.poly([(-XWB, YR, ZFL), (XWB, YR, ZFL), (XWB, YR, .740), (-XWB, YR, .740)], "Interior", (0, -1, 0))        # between the wheel boxes, over them the whole width
it.poly([(-.690, YR, .740), (.690, YR, .740), (.690, YR, .950), (-.690, YR, .950)], "Interior", (0, -1, 0))
it.poly([(-.690, YR, .950), (.690, YR, .950), (.640, 1.36, .965), (.520, 1.50, .985), (.400, 1.565, .995), (-.400, 1.565, .995), (-.520, 1.50, .985), (-.640, 1.36, .965)], "Interior", (0, 0, 1))      # the shelf under the rear window
DX, DZ = .355, .868
cp.dashboard(it, -.845, -.470, DZ, .700, .470, cluster_x=DX)
it.rbox((-.095, -.560, DZ - .010), (.095, -.480, DZ + .062), "Dash", .012, 1)                                        # the small screen in its middle
it.poly([(-.080, -.4785, DZ + .002), (.080, -.4785, DZ + .002), (.080, -.4785, DZ + .052), (-.080, -.4785, DZ + .052)], "Gloss", (0, 1, 0))
cp.steering_wheel(it, (DX, -.335, .795), tilt=21.0, r=.178, spokes=3, column=.20)
for s in (1, -1):
    cp.seat(it, s * DX, -.115, .425, w=.51, cushion=.48, back_h=.60, recline=17.0, bolster=.060)
cp.seat(it, 0.0, .655, .430, w=1.00, cushion=.40, back_h=.44, recline=24.0, bench=True)
it.rbox((-.090, -.55, ZFL), (.090, .42, .425), "Dash", .03)
cp.gear_lever(it, 0.0, -.230, .425, h=.11)
cp.rearview_mirror(it, (0.0, -.300, 1.238))
it.to_object("body_interior", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
zu = .200
half = [G[0][c] for c in range(NC) if G[0][c] is not None]
for ax0, ax1 in ((-2.20, AXF - RA), (AXF + RA, AXR - RA), (AXR + RA, 2.03)):
    pts = [p for p in half if ax0 - .03 <= p.y <= ax1 + .012 and abs(p.x) > .60]
    pts.sort(key=lambda p: p.y)
    if len(pts) > 1:
        u_.grid([[(-p.x + .004, p.y, p.z + .010) for p in pts], [(p.x - .004, p.y, p.z + .010) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    u_.poly([(-.52, ax - RA, zu), (.52, ax - RA, zu), (.52, ax + RA, zu), (-.52, ax + RA, zu)], "Underbody", (0, 0, -1))
u_.rbox((-.15, -1.62, .130), (.15, -1.10, .190), "Chassis", .03)
u_.rbox((-.13, -1.10, .130), (.13, -.45, .185), "Chassis", .03)
u_.cyl((0, -.50, .150), (0, AXR - .12, .165), .032, "Chassis", 6)
u_.cyl((.10, -.62, .155), (.10, AXF, .190), .022, "Chassis", 6)      # the shaft to the front axle
u_.ball((0, AXR, .185), .080, "Chassis", 8, 4)
u_.ball((.08, AXF, .200), .060, "Chassis", 8, 4)
for s in (1, -1):
    u_.cyl((s * .08, AXR, .185), (s * .62, AXR, WR), .022, "Chassis", 8)
    u_.cyl((s * .45, AXR - .20, .185), (s * .61, AXR, WR - .10), .024, "Chassis", 8)
    u_.cyl((s * .10, AXF, .200), (s * .62, AXF, WR), .020, "Chassis", 8)
    u_.cyl((s * .42, AXF + .16, .185), (s * .61, AXF, WR - .10), .024, "Chassis", 8)
u_.tube([(-.20, -1.10, .175), (.20, -.60, .175), (.24, .90, .175), (.36, 1.50, .215), (.40, 1.78, .255)], .028, "Chassis", 6)
for x, z in TIP:
    u_.tube([(.420, 2.02, .290), (x, 2.08, z), (x, YP - .14, z)], .032, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: six slim spokes that broaden to the rim and the hub -------------------------------------------------------------
WW, RIM = .245, .2400
af = cw.flange_a(WW)
SWEEP = .026
spoke = dict(kind="spokes", n=6, mat="Rim", side_mat="RimShade")
wheel = dict(R=WR, W=WW, rim_R=RIM, N=40, lip=.009, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.005), valve=False,
             disc=dict(r=.162, a=af - .090, th=.026), caliper=dict(mat="Caliper"),
             face=[dict(spoke, r0=.036, r1=RIM - .008, a0=af - .046, a1=af - .008, w0=.062, w1=.066, th=.028, curve=.75, K=7, sweep=SWEEP),
                   dict(kind="ring", prof=[(af - .076, 0.0), (af - .076, .070), (af - .046, .064), (af - .046, 0.0)], mat="Rim", N=24),
                   dict(kind="cap", r=.030, a=af - .046, h=.016, mat="RimShade", shape="flat", N=6),
                   dict(kind="lugs", n=5, r=.0485, a=af - .044, mat="RimDark", size=.008, h=.010, phase=90.0)])
cw.add_wheels(root, wheel, wheel, .740, .745, AXF, AXR)


def waist(o):
    """The spokes: broad at the hub, slim a third of the way out, broad again where they run into the rim."""
    me = o.data
    vs = {v for p in me.polygons if me.materials[p.material_index].name in ("Rim", "RimShade") for v in p.vertices}
    rows = {}
    for i in vs:
        c = me.vertices[i].co
        r, k = math.hypot(c.y, c.z), round((math.degrees(math.atan2(c.z, c.y)) - 90) / 60) % 6
        ax = Vector((0, math.cos(math.radians(90 + 60 * k)), math.sin(math.radians(90 + 60 * k))))
        up = c.dot(ax)
        n = (up - .036) / (RIM - .044) * 7
        if r < RIM - .004 and -.02 < n < 7.02 and abs(n - round(n)) < .01 and af - .080 < abs(c.x):
            rows.setdefault((k, round(n)), []).append((i, ax))
    done = 0
    for (k, n), ids in rows.items():
        if len(ids) != 6:
            continue
        done += 1
        side = Vector((1, 0, 0)).cross(ids[0][1])
        t = [me.vertices[i].co.dot(side) for i, _a in ids]
        m, f = (min(t) + max(t)) / 2, (1.0, 1.0, .84, .74, .72, .78, .90, 1.0)[n]
        for (i, _a), u in zip(ids, t):
            me.vertices[i].co += side * ((u - m) * (f - 1))
    print("WAIST", o.name, done, "of 48")


for o in root.children:
    if o.name.startswith("wheel-"):
        waist(o)
for o in root.children_recursive:                                # the wheels' dark parts go onto the atlas: one material less
    if o.name.startswith(("wheel-", "caliper-")):
        for i, m in enumerate(o.data.materials):
            if m.name in ("RimShade", "RimDark"):
                o.data.materials[i] = cp.M["WheelDark"]

DIAL = (DX, DZ + .022)                                        # between the dials, and their height (cp.dashboard)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.50)
cg.save(OUT)
