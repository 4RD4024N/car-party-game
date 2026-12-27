"""
A full-size American pickup of 1970, single cab, flat-sided short bed (pickup-c10). Built from nothing:

  blender -b --python gen_pickup_c10.py -- <out .blend>

pickup_c10_shell.py holds the outer skin: one grid of quads whose lines are the truck's own part lines. Here the grid is divided into parts
along those lines (cargrid.py). What is this truck's own: one heavy bright frame across the whole nose with two round lamps in square bezels and
a bright bar between them whose ends are the indicators; a slab of a bonnet; raised edges round the arches that run into the low crease; a bed
with a plank floor; tall narrow lamps beside a tailgate with a sunk band; chrome blades for bumpers. No badges, no lettering, no number plates.
Game-ready: one texture (caratlas.py, pickup-c10.png beside the .blend) and ten materials.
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
import pickup_c10_shell as S
from caratlas import Atlas, TILES, MESH_W, MESH_H, MESH_CELL
from cargrid import Part, picture, sheet, thin, lerp, sm
from pickup_c10_shell import CI, RI, NX, NR, NC, SK, JS, AXF, AXR, WR, ZC

Geo = cp.Geo
NAME = "pickup-c10"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
BACK, FRONT = Vector((0, 1, 0)), Vector((0, -1, 0))
LAST = NR - 1
R_LI, R_DB, R_GB, R_AR, R_LB, R_SH = (RI[k] for k in ("li", "db", "gb", "ar", "lb", "sh"))
CLEAR = .765                                                     # the tail lamp: red up to here, clear above (share of its height)


class Mine(Atlas):
    def _mesh(self, s, t):
        """The grille's square cells; the holes are cut by the alpha."""
        a, b = (s * MESH_W / MESH_CELL) % 1, (t * MESH_H / (MESH_CELL * math.sqrt(3) / 2)) % 1
        d = np.minimum(.5 - np.abs(a - .5), .5 - np.abs(b - .5))
        x, y, w, h = TILES["mesh"]
        self.alpha[y:y + h, x:x + w] = 1 - self._step(d, .125, .07)
        lit = np.where(b < .2, .085, .034)                       # a cell's floor catches the light
        return np.repeat(lit[..., None], 3, 2) * np.array((.97, 1.0, 1.04))

    def _cooler(self, s, t):
        """The left third: a sealed beam's inside, seen from the front (s 0 to .34375 is as wide as t is high): bright bowl, upright flutes, the bulb's shield."""
        x, y = s / .34375 * 2 - 1, t * 2 - 1
        r = np.sqrt(x * x + y * y)
        flute = .88 + .16 * np.sin(x * np.pi * 11) * (np.abs(y) < .62) + .10 * np.sign(np.sin(y * np.pi * 7)) * (np.abs(y) > .62)
        v = (.66 - .34 * self._step(r, .84, .22) + .16 * y) * flute
        c = v[..., None] * np.array((.95, .99, 1.05))
        c = self._mix(c, (.16, .17, .19), self._band(r, .16, .23, .03))
        return self._mix(c, (.95, .95, .92), 1 - self._step(r, .16, .03))

    def _turn(self, s, t):
        """A clear pressed lens (the indicators in the bar's ends)."""
        return np.array((.60, .62, .64)) * self._prisms(s * 2.6, t, 6)[..., None]

    def _tail(self, s, t):
        """s up the lamp, t across it from the tailgate out: red, its upper end clear, a bright line between them."""
        rib = self._prisms(s * 3.2, t, 6)
        red = np.array((.50, .012, .012)) * (rib * (.80 + .35 * np.sin(np.pi * np.clip(s / CLEAR, 0, 1)) ** .6))[..., None]
        clear = np.array((.95, .96, .98)) * rib[..., None]
        c = self._mix(red, clear, self._step(s, CLEAR, .004))
        c = self._mix(c, (.62, .63, .66), self._band(s, CLEAR - .012, CLEAR + .012, .004))
        return c * (1 - .55 * (1 - self._band(t, .05, .95, .06)))[..., None]


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.022, 0.023, 0.025), 0.0, 0.70), Gloss=((0.0065, 0.0065, 0.0075), 0.0, 0.2), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50),
             Seat=((0.060, 0.045, 0.036), 0.0, 0.80), Silver=((.50, .51, .53), 0.0, .3), RedLens=((.36, .008, .009), 0.0, .3), Wood=((.250, .115, .045), 0.0, .8), WoodDark=((.190, .084, .032), 0.0, .8),
             Brushed=((.60, .61, .63), 0.0, .4), Orange=((.62, .16, .02), 0.0, .5))
hl.materials()
cp.mat("GlassTail", (.62, .30, .30), 0.0, .05, .14)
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
for a, b in (("E1", "E2"), ("E3", "TC")):                        # the low crease
    skin.sharpen(G[R_GB][CI[a]:CI[b] + 1])
skin.sharpen(G[R_SH][CI["E0"]:CI["TC"] + 1])
for a, b, e0, e1 in (("A0", "A1", "E0", "E1"), ("B0", "B1", "E2", "E3")):       # where the arches' raised edge ends
    skin.sharpen(G[R_AR + 2][CI[a] + 1:CI[b]])
    for e in (e0, e1):
        skin.sharpen([G[r][CI[e]] for r in range(R_GB, R_AR + 1)])
skin.sharpen(G[LAST])
skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["CB"] + 1)])
for c in ("HR", "WB"):
    skin.sharpen(T[CI[c] - NX])
skin.sharpen(T[-1])


def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if c < CI["FG"] and R_GB <= r < R_SH:
            return "grille"
        if c < CI["FX"] and r >= R_SH:
            return "bonnet"
        if CI["DF"] <= c < CI["DR"] and r >= R_DB:
            return "door" + s
        if CI["CB"] <= c < CI["BF"]:
            return "gap"
        if c >= CI["RC"]:
            return "tuck" if r < R_GB else "boot"
        if CI["TC"] <= c and R_GB <= r < R_LB:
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
    if r < SK - 2 and CI["DF"] <= c < CI["DR"]:
        return "door" + s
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
    """The nose (or the tail) laid flat as it is seen from the front."""
    return V[v].x, V[v].z


def from_side(v, fi):
    return V[v].y, V[v].z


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
    if t == "side" and r == 0 and CI["DF"] <= c < CI["DR"]:
        return "Trim"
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


def slab(st, Q, pts, radii, mat, top, foot, n=4, rows=2, edge=.002, smooth=False, uv=None):
    """A solid piece on the skin or inside an opening: its face at level 'top', its sides down to 'foot'."""
    L = np.array([(p.x, p.y) for p in sk.round_poly([Vector(p) for p in pts], radii, 3)])
    if sk.area2(L) < 0:
        L = L[::-1]
    L = fit.dense([tuple(p) for p in L], .16)
    I = st.inset(L, edge)
    if foot < top:
        st.ring(Q, [(L, foot), (L, top - edge), (I, top)], mat if isinstance(mat, str) else mat[1], smooth=smooth)
    m = mat if isinstance(mat, str) else mat[0]
    st.ladder(Q, I, n, rows, m, lambda q, e, x, f: top, close=False, exact=True, uv=uv)
    return I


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
skin.recess(B, ZONES["tuck"], .060, "LampDark", "LampDark")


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


for c in ("DF", "DR"):
    strip(col_run(CI[c]), .030, .026)
strip([(W[SK - 2][c - CI["WB"]], W[SK - 1][c - CI["WB"]] - W[SK - 3][c - CI["WB"]]) for c in range(CI["DF"], CI["DR"] + 1)], .020, .024)
strip([(G[R_DB][c], G[R_DB + 1][c] - G[R_DB - 1][c]) for c in range(CI["DF"], CI["DR"] + 1)], .022, .024)
strip([(G[r][CI["RC"]], Vector((1, 0, 0))) for r in range(R_GB, NR)], .018, .030)

# ---- windows ---------------------------------------------------------------------------------------------------------------------
glass = {}
for z, nm, foot, head, lev, rad, bw in (("glass_front", "body_glass_front", T[CI["WB"] - NX][0], T[CI["WT"] - NX][0], .004, .050, .020), ("glass_rear", "body_glass_rear", N_[0][0], N_[SK - 1][0], .010, .075, .020)):
    P = Part()
    up_ = (head - foot).normalized()
    skin.window(ZONES[z], B, P, skin.on_plane((1, 0, 0), up_), lev, rad, "CarPaint", bw, .0055, band=0, n=9, rows=4)
    glass[nm] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = (T[CI["GB"] - NX][NX] - G[LAST][CI["GB"]]).normalized()

# ---- tail lamps ------------------------------------------------------------------------------------------------------------------
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "Reverse")}


def tail_lamp(Q):
    flat0 = run(CI["RC"])
    st = seat(left(ZONES["taillamp_L"]), lambda v, fi: (-flat0(v, fi)[0], V[v].z))              # a: from the tailgate's edge out
    L, tags = st.rounded(.006, .022)
    st.opening(Q, L, tags, "CarPaint", depth=.012)
    st.ring(Q, [(L, -.006), (st.inset(L, .0008), .0050), (st.inset(L, .0040), .0070), (st.inset(L, .0075), .0055), (st.inset(L, .0085), -.0030)], "Chrome")
    N0, N1 = st.inset(L, .0080), st.inset(L, .0090)
    lo, hi = N1.min(0), N1.max(0)
    share = lambda q: (min(1, max(0, (q[1] - lo[1]) / (hi[1] - lo[1]))), min(1, max(0, (q[0] - lo[0]) / (hi[0] - lo[0]))))
    st.ring(Q, [(N0, -.0020), (N1, -.0170)], "RedLens", smooth=False)
    st.ladder(Q, N1, 4, [0, .25, .5, CLEAR, 1], "Trim", lambda q, e, x, f: -.0165, close=False, exact=True, face_uv=lambda qs: [ATLAS.uv("tail", *share(q)) for q in qs])
    pane = Part()
    st.ladder(pane, N0, 4, [0, .06, .5, .94, 1], "GlassTail", lambda q, e, x, f: .0010 + .0075 * sm(e / .020), exact=True)
    for what, f0, f1 in (("Brake", .03, CLEAR - .02), ("Reverse", CLEAR + .02, .97)):
        z0, z1 = lerp(lo[1], hi[1], f0), lerp(lo[1], hi[1], f1)
        a0, a1 = lerp(lo[0], hi[0], .10), lerp(lo[0], hi[0], .90)
        st.ladder(RIGP[what], fit.soft([(a0, z0), (a1, z0), (a1, z1), (a0, z1)], .008, .05), 3, 4 if what == "Brake" else 2, "LampShell", lambda q, e, x, f: -.0125, exact=True)
    return pane


Q = Part()
PANE = tail_lamp(Q)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
follow(B, POS)


def marker(Q, cells, a0, a1, z0, z1, tile, rig):
    """A lamp in the side: a chrome rim, two bars of coloured glass with a bright rib between them."""
    st = seat(cells, from_side)
    slab(st, Q, [(a0, z0), (a1, z0), (a1, z1), (a0, z1)], [.010] * 4, "Chrome", .0060, -.004, 2, 1, .003)
    m = (z0 + z1) / 2
    for b0, b1 in ((z0 + .010, m - .004), (m + .004, z1 - .010)):
        L = fit.soft([(a0 + .010, b0), (a1 - .010, b0), (a1 - .010, b1), (a0 + .010, b1)], .004, .09)
        st.ring(Q, [(L, .0040), (st.inset(L, .0015), .0085)], "Orange" if tile == "amber" else "RedLens", smooth=False)
        st.ladder(Q, st.inset(L, .0015), 2, 1, "Trim" if tile == "amber" else "RedLens", lambda q, e, x, f: .0085, close=False, exact=True, uv=(lambda a, f: ATLAS.uv(tile, a, f)) if tile == "amber" else None)
        st.ladder(RIGP[rig], st.inset(L, .0015), 2, 1, "LampShell", lambda q, e, x, f: .0115, close=False, exact=True)


flank = lambda a, b, r0, r1: [fi for fi in ZONES["body"] if F[fi][1] == "ring" and F[fi][4] > 0 and a <= F[fi][3] < b and r0 <= F[fi][2] < r1]
Q = Part()
marker(Q, flank(CI["FG"], CI["A0"], R_GB, R_SH), -2.045, -1.885, .752, .834, "amber", "TurnSide")
marker(Q, flank(CI["E3"], CI["TC"], R_GB, R_SH), 2.150, 2.305, .752, .834, "red", "Brake")
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))

# ---- wheel arches: the skin's edge turned in, a liner, the inner wall ---------------------------------------------------------------
XW = .560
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
                B.face([B.vert(v) for v in q], m, None, m == "LampDark")
                if m == "LampDark" and k_ == "F":
                    I_.face([I_.vert(v) for v in reversed(q)], "CarPaint")
        for a, b in zip(e2, e2[1:]):
            tri = [a, b, Vector((sx * XW, ax, ZC - .06))]
            if (tri[1] - tri[0]).cross(tri[2] - tri[0]).x * sx < 0:
                tri.reverse()
            B.face([B.vert(v) for v in tri], "LampDark", None, False)
            if k_ == "F":
                I_.face([I_.vert(v) for v in reversed(tri)], "CarPaint", None, False)

# ---- the bed: a plank floor with steel strips, walls, wheel boxes, rolled rails ------------------------------------------------------------
ZFB, ZRB, XB, YB0, YB1 = .632, 1.130, .815, .436, 2.352           # floor, rail, half width, front wall, the tailgate's inner face
BOX, HB = (.530, AXR - .500, AXR + .500), .900                   # the wheel boxes' inner side, front, end; their height
g = Geo()
edges_ = [-XB, -.660, -BOX[0], -.355, -.178, 0, .178, .355, BOX[0], .660, XB]
for i, (a, b) in enumerate(zip(edges_, edges_[1:])):
    m = "Wood" if i % 2 else "WoodDark"
    spans = [(YB0, YB1 + .03)] if abs(a + b) / 2 < BOX[0] else [(YB0, BOX[1] + .02), (BOX[2] - .02, YB1 + .03)]
    for y0, y1 in spans:
        g.poly([(a, y0, ZFB), (b, y0, ZFB), (b, y1, ZFB), (a, y1, ZFB)], m, (0, 0, 1))
        if i:
            g.grid([[(a + dx, y, ZFB + dz) for dx, dz in ((-.011, 0), (-.007, .005), (.007, .005), (.011, 0))] for y in (y0, y1)], "BeamSteel", (0, 0, 1), smooth=False)
for s in (1, -1):
    lo, hi_ = sorted((s * BOX[0], s * (XB + .015)))
    k = Geo()
    k.rbox((lo, BOX[1], ZFB - .10), (hi_, BOX[2], HB), "CarPaint", .055, 3)
    for f in [f for f in k.bm.faces if all(abs(v.co.x) > XB - .002 for v in f.verts) or all(v.co.z < ZFB - .01 for v in f.verts)]:
        k.bm.faces.remove(f)                                     # what would stand in the wheel's arch
    g.stamp(k)
    k.bm.free()
    wall = [(s * XB, YB0), (s * XB, 1.0), (s * XB, 1.90), (s * XB, 2.405)]
    zs = [(ZFB, 0), (.800, 0), (.810, .008), (.850, .008), (.860, 0), (1.040, 0), (ZRB, 0)]
    g.grid([[(x - s * d, y, z) for x, y in wall] for z, d in zs], "CarPaint", (-s, 0, 0), smooth=False)
g.grid([[(x, YB0 + d, z) for x in (-XB, 0, XB)] for z, d in ((ZFB, 0), (.800, 0), (.810, .008), (.850, .008), (.860, 0), (.980, 0), (.990, .008), (1.030, .008), (1.040, 0), (ZRB, 0))], "CarPaint", (0, 1, 0), smooth=False)
g.poly([(-.86, YB0 - .024, .40), (.86, YB0 - .024, .40), (.86, YB0 - .024, ZRB), (-.86, YB0 - .024, ZRB)], "LampDark", (0, -1, 0))
g.poly([(-.86, S.YCB - .010, .36), (.86, S.YCB - .010, .36), (.86, S.YCB - .010, 1.183), (-.86, S.YCB - .010, 1.183)], "LampDark", (0, 1, 0))
g.poly([(-.88, S.YCB - .012, .62), (.88, S.YCB - .012, .62), (.88, YB0 - .02, .62), (-.88, YB0 - .02, .62)], "LampDark", (0, 0, 1))


def cap_row(o, i):
    """Across a rail: from the outer skin over a rounded top to the inner wall."""
    d = (i - o)
    d.z = 0
    u = d.normalized()
    z = o.z
    return [o + u * .0004 + Vector((0, 0, -.001)), o + u * .003 + Vector((0, 0, .0045)), o + u * .010 + Vector((0, 0, .007)), Vector((i.x, i.y, z + .007)) - u * .006, Vector((i.x, i.y, z + .002)), Vector((i.x, i.y, z - .020))]


outer = [G[LAST][c] for c in range(CI["BF"], CI["RC"] + 1)]
inner = [Vector((XB, min(p.y, 2.375), 0)) for p in outer]
for sx in (1, -1):
    rows = [cap_row(o, i) for o, i in zip(outer, inner)]
    g.grid([[mir(p, sx) for p in r] for r in rows], "CarPaint", lambda c, sx=sx: Vector((sx * (abs(c.x) - .850) * 9, 0 if c.y < 2.38 else (c.y - 2.385) * 20, 1)))
    for r, w in ((rows[0], -1), (rows[-1], 1)):
        g.poly([mir(p, sx) for p in r], "CarPaint", (0, w, 0) if w < 0 else (-sx, 0, 0))
    for y in (.56, 1.46, 2.24):                                  # the stake pockets
        g.poly([(sx * x, y + dy, G[LAST][CI["BF"]].z + .0078) for x, dy in ((.835, -.036), (.865, -.036), (.865, .036), (.835, .036))], "LampDark", (0, 0, 1))
zr = G[LAST][CI["BF"]].z
g.rbox((-XB - .004, YB0 - .030, zr - .020), (XB + .004, YB0 + .006, zr + .007), "CarPaint", .005, 1)
BED = g

# ---- what is only seen with parts gone ----------------------------------------------------------------------------------------------------
Y_RAD, Y_FW, Z_BAY, X_BAY = -1.985, -.900, .430, .540
g = Geo()
for sx in (1, -1):                                               # the bay's sides
    rows = []
    for c in range(NX + 1, CI["HR"] + 1):
        e = G[LAST][c]
        rows.append([Vector((sx * x, max(e.y, Y_RAD), z)) for x, z in ((e.x + .010, e.z - .018), (e.x - .050, e.z - .026), (X_BAY + .020, .930), (X_BAY, Z_BAY))])
    sheet(g, thin(rows, 7), "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, y, z)) for x in (-w, -w / 2, 0, w / 2, w)] for y, z, w in ((Y_FW, 1.150, .760), (Y_FW, .96, .760), (Y_FW, .93, .545), (Y_FW, Z_BAY, .545))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .018)) for s, p in hr], [Vector((s * p.x, p.y + .080, min(p.z - .020, 1.150))) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam = [Vector((x, -2.185 + .075 * (abs(x) / .8) ** 1.35, .955)) for x in np.linspace(-.76, .76, 9)]
sheet(g, [slam, [Vector((p.x * .97, p.y + .10, .950)) for p in slam], [Vector((p.x * .97, p.y + .10, .860)) for p in slam]], "CarPaint", (0, -.4, 1))
for s in (1, -1):                                                # radiator support, frame horns
    a, b = sorted((s * .400, s * .800))
    g.box((a, Y_RAD - .014, .440), (b, Y_RAD + .012, .950), "CarPaint")
    a, b = sorted((s * .400, s * .490))
    g.box((a, -2.170, .430), (b, -1.75, .540), "Chassis")
g.box((-.420, Y_RAD - .030, .410), (.420, Y_RAD + .020, .450), "Chassis")
ye0, ye1 = -1.780, -1.180                                        # a V8 under a round air cleaner
g.rbox((-.190, ye0, .480), (.190, ye1, .740), "EngineIron", .030, 1)
g.rbox((-.100, ye0 + .03, .740), (.100, ye1 - .03, .880), "EngineBlock", .02, 1)
for s in (1, -1):
    A = Vector((s * .70, 0, .72)).normalized()
    c = Vector((s * .225, (ye0 + ye1) / 2, .800))
    g.slab(c, (0, 1, 0), A.cross(Vector((0, 1, 0))), (.285, .075, .070), "EngineIron", .012, 1)
    g.slab(c + A * .092, (0, 1, 0), A.cross(Vector((0, 1, 0))), (.270, .056, .026), "Orange", .014, 1)
g.lathe([(0, .0), (0, .175), (.012, .182), (.050, .182), (.062, .172), (.066, .030), (.080, .022), (.080, 0)], ["Gloss", "Chrome", "Trim", "Chrome", "Chrome", "Chrome", "Chrome"], (0, -1.46, .930), (0, 0, 1), 20)
g.tube([(.06, ye0 + .03, .86), (.10, ye0 - .08, .88), (.14, Y_RAD + .06, .88)], .030, "Hose", 6)
g.box((-.520, Y_RAD + .06, .700), (-.330, Y_RAD + .32, .900), "Battery")
g.rbox((.340, Y_FW - .22, .800), (.470, Y_FW - .02, .930), "Reservoir", .02, 1)
g.cyl((.52, Y_FW - .13, .97), (.52, Y_FW, .97), .085, "EngineMetal", 12)
INF.geo(g)
for s in (1, -1):
    a, b = sorted((0.0, s * .400))
    picture(INF, "rad", [(a, Y_RAD, .450), (b, Y_RAD, .450), (b, Y_RAD, .900), (a, Y_RAD, .900)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .045, .450), (a, Y_RAD + .045, .450), (a, Y_RAD + .045, .900), (b, Y_RAD + .045, .900)], s < 0)
g = Geo()                                                        # behind the rear bumper: the bed's sill, the frame's ends
g.box((-.800, 2.335, .560), (.800, 2.372, .628), "Chassis")
for s in (1, -1):
    a, b = sorted((s * .400, s * .480))
    g.box((a, 2.05, .470), (b, 2.470, .550), "Chassis")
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


# ---- bumpers: a chrome blade each --------------------------------------------------------------------------------------------------------------
def blade(name, path, sec, us, sign, end, bolts):
    """path(u): its plan, left half; sec [(out, z)...] from its upper edge over the face to the lower one; end(u): 0..1, how far it is drawn in to its tip."""
    P = Part()
    um = us[-1]
    rows = []
    for u in us:
        p = path(u)
        d = path(min(u + 1e-3, um)) - path(max(u - 1e-3, 0))
        n = Vector((-d[1] * sign, d[0] * sign, 0)).normalized() if u else Vector((0, sign, 0))
        if u and n.dot(Vector((max(0, u - .8), sign * .3, 0))) < 0:
            n = -n
        k = end(u)
        zm = sec[2][1]
        rows.append([Vector((p[0], p[1], zm + (z - zm) * (1 - k))) + n * o * (1 - .4 * k) for o, z in sec])
    full = [[mir(q, -1) for q in r] for r in rows[:0:-1]] + rows
    ids = [[P.vert(q) for q in r] for r in full]
    for a, b in zip(ids, ids[1:]):
        for j in range(len(sec) - 1):
            q = [a[j], b[j], b[j + 1], a[j + 1]]
            P.face(q if sign > 0 else q[::-1], "Chrome", None, True)
    inn = [[P.vert(r[k] + Vector((0, -sign * .004, 0))) for k in (0, len(sec) - 1)] for r in full]                # its back
    for a, b in zip(inn, inn[1:]):
        q = [a[1], b[1], b[0], a[0]]
        P.face(q if sign > 0 else q[::-1], "PanelCavity", None, False)
    for e, r in ((-1, full[0]), (1, full[-1])):
        c = P.vert(sum(r, Vector()) / len(r))
        e_ = [P.vert(p) for p in r]
        for a, b in zip(e_, e_[1:]):
            t = [c, a, b]
            if (P.v[a] - P.v[c]).cross(P.v[b] - P.v[c]).dot(Vector((e * .4, -sign, 0))) < 0:
                t.reverse()
            P.face(t, "Chrome", None, False)
    g = Geo()
    for x, z in bolts:
        k = min(range(len(rows) - 1), key=lambda i: abs((rows[i][3].x + rows[i + 1][3].x) / 2 - x))
        f = (x - rows[k][3].x) / (rows[k + 1][3].x - rows[k][3].x)
        a = [rows[k][j].lerp(rows[k + 1][j], f) for j in range(len(sec))]
        j = next(j for j in range(1, len(sec) - 1) if a[j].z >= z >= a[j + 1].z)
        p = a[j].lerp(a[j + 1], (a[j].z - z) / (a[j].z - a[j + 1].z))
        for sx in (1, -1):
            g.dome(mir(p, sx), (0, sign, 0), .012, .007, "Chrome", 8, 2)
    P.geo(g)
    return P


fpath = cg.Spline([0, .20, .45, .70, .84, .94, 1.02, 1.10, 1.17], [(0, -2.262), (.200, -2.2515), (.448, -2.228), (.696, -2.194), (.832, -2.160), (.918, -2.108), (.962, -2.040), (.982, -1.962), (.988, -1.892)])
P = blade("front", fpath, [(-.050, .584), (-.012, .592), (.010, .587), (.021, .570), (.022, .545), (.014, .500), (.004, .455), (-.010, .420), (-.024, .404), (-.055, .402)],
          [0, .10, .20, .32, .45, .58, .70, .78, .84, .89, .94, .98, 1.02, 1.06, 1.11, 1.17], -1, lambda u: .42 * sm((u - .90) / .27), [(.335, .535), (.335, .440), (.760, .490)])
P.build("body_panel_bumper_front", body)
rpath = cg.Spline([0, .30, .60, .80, .90, .97, 1.04, 1.11], [(0, 2.500), (.300, 2.498), (.600, 2.490), (.798, 2.474), (.893, 2.446), (.950, 2.404), (.978, 2.342), (.986, 2.272)])
P = blade("rear", rpath, [(-.045, .556), (-.010, .563), (.010, .558), (.020, .542), (.021, .520), (.014, .480), (.004, .435), (-.010, .400), (-.022, .386), (-.050, .384)],
          [0, .15, .30, .45, .60, .72, .80, .86, .91, .96, 1.00, 1.05, 1.11], 1, lambda u: .40 * sm((u - .86) / .25), [(.420, .510), (.420, .425)])
P.build("body_panel_bumper_rear", body)

# ---- grille: one bright frame across the nose, a bright bar in the middle of a black net ----------------------------------------------------------
P = Part()
st = seat(ZONES["grille"], from_front)
L0, tags = st.rounded(.0045, lambda q: .080 if q[1] > .8 else .062)
st.opening(P, L0, tags, "CarPaint", depth=.012)
a_, b_ = G[R_GB][CI["FG"]], G[R_SH][CI["FG"]]


def loop(d):
    """The frame's outline drawn in by d (metres), point for point the same at every d."""
    x0, x1_, z0, z1 = a_.x + .002 - d, b_.x + .002 - d, (G[R_GB][0].z + a_.z) / 2 + d, (G[R_SH][0].z + b_.z) / 2 - d
    P_ = [(p.x, p.y) for p in sk.round_poly([Vector(q) for q in ((-x0, z0), (x0, z0), (x1_, z1), (-x1_, z1))], [max(.004, r - d) for r in (.060, .060, .078, .078)], 6)]
    out = []
    for p, q in zip(P_, P_[1:] + P_[:1]):
        k = 10 if abs(p[0] - q[0]) > .5 else 3 if abs(p[1] - q[1]) > .1 else 1
        out += [(lerp(p[0], q[0], i / k), lerp(p[1], q[1], i / k)) for i in range(k)]
    return np.array(out)


def framed(Q, rows, mat, smooth=True):
    """Bands of the frame: [(drawn in, how far before the nose)...]; it stands off straight ahead, also where the nose turns its corner."""
    pts = [[Q.vert(hit((x, -4, z), (0, 1, 0))[0] + FRONT * lev) for x, z in loop(d)] for d, lev in rows]
    n = len(pts[0])
    for a, b in zip(pts, pts[1:]):
        for i in range(n):
            q = [a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]]
            Q.face(q, mat, None, smooth)


framed(P, [(-.0035, -.004), (-.0030, .0130), (.0010, .0240), (.0080, .0290), (.0290, .0290), (.0350, .0250), (.0370, .0130), (.0470, .0110), (.0500, .0050)], "Chrome")
framed(P, [(.0500, .0050), (.0510, -.075)], "Gloss", False)
L1 = loop(.0510)


def sheet(x, z0, z1, n, m, deep, mat, uv=None):
    """A flat grid behind the frame, set back straight along the car: the nose leans, so along its normal the foot would open."""
    ids = [[P.vert(hit((lerp(-x, x, i / n), -4, lerp(z0, z1, j / m)), (0, 1, 0))[0] + BACK * deep) for j in range(m + 1)] for i in range(n + 1)]
    flat = lambda i, j: (lerp(-x, x, i / n), lerp(z0, z1, j / m))
    for i in range(n):
        for j in range(m):
            c = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            P.face([ids[a][b] for a, b in c], mat, None, False, uv([flat(*q) for q in c]) if uv else None)


ZL0, ZL1 = L1[:, 1].min(), L1[:, 1].max()
sheet(L1[:, 0].max() + .006, ZL0 - .006, ZL1 + .006, 12, 3, .072, "LampDark")
ZM, XL = .792, .742                                              # the bar's and the lamps' middle height; the lamps' middle
HW, HH = .114, .124                                              # half a bezel's width and height
x1 = XL - HW + .006
sheet(x1 + .002, ZL0 + .008, ZL1 - .008, 8, 4, .026, "LampMesh", ATLAS.mesh_uv)
bar_ = lambda x, h: [(-x, ZM - h), (x, ZM - h), (x, ZM + h), (-x, ZM + h)]
slab(st, P, bar_(x1, .0385), [.002] * 4, "Chrome", .0130, -.030, 8, 1, .004)
slab(st, P, bar_(x1 - .150, .0285), [.004] * 4, "Brushed", .0150, .010, 6, 1, .002)
for z0, z1 in ((L1[:, 1].min(), ZM - .0385), (ZM + .0385, L1[:, 1].max())):    # a thin bright line round each opening's long edges
    for z in (z0 + .010, z1 - .010):
        slab(st, P, [(-x1, z - .0035), (x1, z - .0035), (x1, z + .0035), (-x1, z + .0035)], [.001] * 4, "Chrome", -.004, -.024, 8, 1, .0015)
for sx in (1, -1):                                               # the indicators: clear lenses in the bar's ends
    a0, a1 = sorted((sx * (x1 - .138), sx * (x1 - .012)))
    pts = [(a0, ZM - .029), (a1, ZM - .029), (a1, ZM + .029), (a0, ZM + .029)]
    slab(st, P, pts, [.006] * 4, ("Trim", "Silver"), .0165, .010, 3, 2, .003, uv=lambda a, f: ATLAS.uv("turn", a, f))
    if sx > 0:
        st.ladder(RIGP["TurnFront"], st.inset(fit.soft(pts, .006, .16), .003), 3, 2, "LampShell", lambda q, e, x, f: .0195, close=False, exact=True)
k = Part()
for fi in ZONES["grille"]:
    k.face([k.vert(V[v] + BACK * .092) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.25))
P.build("body_panel_grille", body)

# ---- head lamps: a sealed beam in a round ring, deep in a square bezel -------------------------------------------------------------------------------
H, L_ = Part(), Part()
c0 = np.array((XL, ZM))
SQ = fit.soft([(-HW, -HH), (HW, -HH), (HW, HH), (-HW, HH)], .034, .045)
NP = len(SQ)
ang_ = [math.atan2(q[1], q[0]) for q in SQ]
sq = lambda d: c0 + st.inset(SQ, d)
ci = lambda r: np.array([c0 + r * np.array((math.cos(a), math.sin(a))) for a in ang_])
st.ring(H, [(sq(0), -.050), (sq(0), .0120), (sq(.003), .0165), (sq(.010), .0165), (sq(.014), .0110)], "Chrome")
RL = .0890
st.ring(H, [(sq(.014), .0110), (ci(RL + .014), -.0100)], "Gloss", smooth=False)
p0, n0 = st.lift(tuple(c0), -.012)
g, gl, gs = Geo(), Geo(), Geo()
g.lathe([(-.045, RL + .016), (.000, RL + .015), (.010, RL + .009), (.010, RL + .003), (.002, RL)], "Chrome", p0, FRONT, 32)
g.lathe([(.002, RL), (-.018, RL - .002)], "LampSilver", p0, FRONT, 32)
g.shade(40)
gl.dome(p0 + FRONT * .003, FRONT, RL, .022, "GlassLamp", 24, 4)
gs.dome(p0 + FRONT * .0062, FRONT, RL - .002, .022, "LampShell", 24, 4)
H.geo(g)
L_.geo(gl)
RIGP["Headlight"].geo(gs)
q0 = p0 + BACK * .014                                            # the bowl's picture
ring_ = [q0 + Vector((math.cos(a), 0, math.sin(a))) * (RL - .001) for a in ang_]
uv_ = lambda a, r: ATLAS.uv("cooler", (.5 + .5 * r * math.cos(a)) * .34375, .5 + .5 * r * math.sin(a), 0)
for i in range(NP):
    j = (i + 1) % NP
    H.face([H.vert(q0), H.vert(ring_[i]), H.vert(ring_[j])], "Trim", None, False, [uv_(0, 0), uv_(ang_[i], .99), uv_(ang_[j], .99)])
g = Geo()
g.lathe([(-.075, .0), (-.075, .060), (-.040, RL + .012), (-.030, RL + .016)], "PanelCavity", p0, FRONT, 16)
H.geo(g)
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))

# ---- tailgate: a sunk band across it, the latch in its middle; a full inner side ----------------------------------------------------------------------
P = Part()
ZB = ZONES["boot"]
band_ = [fi for fi in ZB if R_AR + 1 <= cell(fi)[0] < R_LB + 1]
with skin.holes(band_):
    skin.skin_part(P, [fi for fi in ZB if fi not in set(band_)], paint, wall_mat="LampDark", depth=.018)
st = seat(band_, from_front)
L = fit.soft([(-.795, .818), (.795, .818), (.795, .950), (-.795, .950)], [.012] * 4, .10)
fit.drawn(st, P, L, "CarPaint", .0006)
deep = cg.Mono([(0, 0), (.06, .10), (.70, .95), (.80, 1.0), (.90, .92), (.955, .45), (1.0, 0)])
st.ladder(P, L, 16, [0, .06, .35, .70, .80, .90, .955, 1], "CarPaint", lambda q, e, x, f: -.0004 - .040 * deep(f) * sm((.795 - abs(q[0])) / .150), exact=True, close=False)
g = Geo()
ybt = lambda z: hit((.02, 4, z), (0, -1, 0))[0].y
yh = ybt(.935)
g.rbox((-.085, yh - .030, .905), (.085, yh - .002, .972), "CarPaint", .006, 2)                      # the latch's housing and its flap
g.rbox((-.055, yh - .006, .914), (.055, yh + .006, .950), "Chrome", .005, 2)
g.rbox((-XB + .004, YB1, ZFB + .004), (XB - .004, YB1 + .030, 1.146), "CarPaint", .006, 1)
for x0_, x1_ in ((-.74, -.06), (.06, .74)):                      # its inner side, pressed
    g.rbox((x0_, YB1 - .007, .72), (x1_, YB1 + .010, 1.05), "CarPaint", .006, 1)
last_ = [G[LAST][c] for c in range(CI["RC"], NC)]
rail = [Vector((-p.x * .996, p.y, p.z)) for p in last_[:-1]] + [Vector((p.x * .996, p.y, p.z)) for p in reversed(last_)]
g.grid([[p + Vector((0, d, dz)) for p in rail] for d, dz in ((-.0004, -.001), (-.003, .0045), (-.010, .007), (-.044, .007), (-.050, .002), (-.050, -.020))], "CarPaint", lambda c: Vector((0, (c.y - 2.379) * 8, 1)))
P.geo(g)
P.build("body_panel_boot", body)


# ---- the bright strip along the low crease ------------------------------------------------------------------------------------------------------------
def moulding(g, a, b, n):
    """From y a(z) to y b(z): two chrome lines with black between them."""
    a, b = (e if callable(e) else (lambda z, e=e: e) for e in (a, b))
    prof = [(.5480, -.001), (.5495, .0060), (.5560, .0065), (.5575, .0030), (.5885, .0030), (.5900, .0065), (.5965, .0060), (.5980, -.001)]
    pts = [[(lambda h: h[0] + h[1] * d)(hit((3, lerp(a(z), b(z), i / n), z), (-1, 0, 0))) for i in range(n + 1)] for z, d in prof]
    for r0_, r1_, m in ((0, 3, "Chrome"), (3, 4, "Gloss"), (4, 7, "Chrome")):
        g.grid(pts[r0_:r1_ + 1], m, (1, 0, 0), smooth=False)
    for i, w in ((0, -1), (n, 1)):
        g.poly([r[i] for r in pts], "Chrome", (0, w, 0))


edge = lambda k, s: lambda z: S.AY[k] + s * (S.arch_y(k, z) + .052)
TRIM = Geo()
moulding(TRIM, edge("F", 1), -.772, 3)
moulding(TRIM, .247, S.YCB - .006, 2)
moulding(TRIM, S.YCB + S.GAP + .006, edge("R", -1), 5)
moulding(TRIM, edge("R", 1), 2.350, 4)


# ---- doors ----------------------------------------------------------------------------------------------------------------------------------------------
def handle(g, y, z):
    a, na = hit((3, y - .075, z), (-1, 0, 0))
    b, nb = hit((3, y + .075, z), (-1, 0, 0))
    u, n = (b - a).normalized(), (na + nb).normalized()
    v = n.cross(u)
    c = (a + b) / 2
    g.slab(c + n * .030, u, v, (.082, .0095, .0060), "Chrome", .005, 2)
    for e, w in ((-.070, .012), (.062, .020)):
        g.slab(c + u * e + n * .014, u, v, (w, .013, .017), "Chrome", .005, 1)
    p, n = hit((3, y + .055, z - .055), (-1, 0, 0))              # the lock
    g.cyl(p - n * .002, p + n * .005, .011, "Chrome", 10)


DW, DP = Part(), Part()
hi = max(V[v].dot(LEAN) for fi in ZONES["doorglass_L"] for v in F[fi][0])
skin.window(ZONES["doorglass_L"], DW, DP, skin.on_plane((0, 1, 0), LEAN), .004, lambda q: .014 if q[0] < -.3 else (.070 if q[1] > hi - .2 else .014), "CarPaint", .013, .0040, turn=16.0, n=9, rows=4)
for s, sx in (("L", 1), ("R", -1)):
    P = Part()
    with skin.holes(ZONES["doorglass_" + s]):
        skin.skin_part(P, ZONES["door_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
    fit.absorb(P, DW if sx > 0 else fit.mirror(Part, DW))
    g0, g = Geo(), Geo()
    handle(g0, .110, 1.046)
    moulding(g0, -.758, .232, 5)
    pts = [hit((3, lerp(-.470, -.362, k), lerp(1.200, 1.622, k)), (-1, 0, 0)) for k in (0, .5, 1)]     # the post behind the vent window
    for (a, na), (b, nb) in zip(pts, pts[1:]):
        g0.bar(a + na * .001, b + nb * .001, .022, .010, "Chrome", (na + nb).normalized())
    g0.rbox((side_x(-.26, .92) - .105, -.66, .880), (side_x(-.26, .92) - .045, .10, .935), "Dash", .012, 1)
    g.stamp(g0, mirror=sx < 0)
    g0.bm.free()
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    (DP if sx > 0 else fit.mirror(Part, DP)).build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

# ---- mirrors: a round chrome head on a bent arm ---------------------------------------------------------------------------------------------------------------
g = Geo()
p, n = hit((3, -.610, 1.115), (-1, 0, 0))
c = Vector((1.035, -.560, 1.262))
g.slab(p + n * .004, (0, 1, 0), n.cross(Vector((0, 1, 0))), (.030, .016, .006), "Chrome", .005, 1)
g.tube([p + n * .004, p + n * .040 + Vector((0, 0, .010)), c + Vector((-.030, -.030, -.075)), c + Vector((0, -.022, -.010))], .0065, "Chrome", 6)
A = Vector((-.10, 1, .02)).normalized()
g.lathe([(-.034, 0), (-.030, .032), (-.016, .058), (.000, .0660), (.006, .0660), (.0065, .0600)], "Chrome", c, A, 20)
g.disc(c + A * .0062, A, .0602, "Mirror", 20)
g.shade(45)
cp.side_pair(g, "body_panel_mirror", body)

rig = cp.empty("LampRig", root)
for nm in RIGP:
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# ---- small parts on the body ------------------------------------------------------------------------------------------------------------------------------------
d = Geo()
d.both(TRIM)
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
fy = lambda x: S.foot(abs(x) / .836)[0]
cp.wiper(d, SG, (.56, fy(.56) + .050), (.18, fy(.18) + .070), blade=.42)
cp.wiper(d, SG, (-.10, fy(.10) + .048), (-.48, fy(.48) + .078), blade=.42)
for sx in (1, -1):                                               # the gutter over the doors, down the screen's post
    pts = [T[c - NX][NX] for c in range(CI["GS"] + 1, CI["CB"] + 1)]
    path = [mir(p + Vector((.0035, 0, .002)), sx) for p in pts]
    d.sweep(path, [(-.007, -.006), (.007, -.006), (.009, .004), (.004, .006), (-.007, .004)], "CarPaint", up=(0, 0, 1))
    for i in range(7):                                           # the cowl's slots
        x = sx * (.30 + .030 * i)
        rows = []
        for f in (.22, .78):
            y = lerp(S.hood_rear(abs(x) / .85), fy(x), f)
            rows.append([hit((x + dx, y, 3), (0, 0, -1))[0] + Vector((0, 0, .0012)) for dx in (-.008, .008)])
        d.poly([rows[0][0], rows[0][1], rows[1][1], rows[1][0]], "LampDark", (0, 0, 1))
Part().geo(d).build("body_details", body)

PIPE, PWAY = (-.560, 2.440, .330), Vector((0, 1, -.12)).normalized()
d = Geo()
cp.exhaust_tip(d, PIPE, r=.030, length=.22, N=14, facing=PWAY)
Part().geo(d).build("body_exhaust", body)
cp.exhaust_mouth(1, PIPE, .030, body, PWAY)

# ---- cabin --------------------------------------------------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL, YF, YR, XI = .520, Y_FW + .004, .352, .800
XN = XW - .016
YA = S.AY["F"] + S.AW["F"] + .075                                # behind the front wheels' boxes
it.poly([(-XI, YA, ZFL), (XI, YA, ZFL), (XI, YR, ZFL), (-XI, YR, ZFL)], "Interior", (0, 0, 1))
if YF < YA:
    it.poly([(-XN, YF, ZFL + .02), (XN, YF, ZFL + .02), (XN, YA, ZFL), (-XN, YA, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.poly([(s * XN, YA, ZFL), (s * XI, YA, ZFL), (s * XI, YA, 1.12), (s * XN, YA, 1.12)], "Interior", (0, 1, 0))
    it.grid([[(s * XI, y, ZFL) for y in (YA, 0, YR)], [(s * .845, y, .440) for y in (YA, 0, YR)], [(s * .880, y, .420) for y in (YA, 0, YR)]], "Interior", (s * .2, 0, 1), smooth=False)
    a, b = sorted((s * .815, s * .850))
    it.rbox((a, -.72, .443), (b, .21, .462), "BeamSteel", .005, 1)
it.poly([(-.84, YR, .44), (.84, YR, .44), (.84, YR, 1.20), (-.84, YR, 1.20)], "Interior", (0, -1, 0))
DX, DZ, DASH1 = .385, 1.150, -.610
cp.dashboard(it, YF + .10, DASH1, DZ, .800, .86, cluster_x=DX, console=False)
cp.steering_wheel(it, (DX, DASH1 + .150, DZ - .055), tilt=30.0, r=.200, spokes=3, column=.22)
cp.seat(it, 0.0, -.330, .860, w=1.44, cushion=.48, back_h=.52, recline=14.0, bench=True, headrest=False)
it.rbox((-.66, -.48, ZFL), (.66, -.04, .74), "Dash", .02, 1)
cp.rearview_mirror(it, (0.0, -.500, 1.640))
it.cyl((.10, -.52, ZFL), (.06, -.42, .86), .009, "Chrome", 6)     # the gear lever on the floor
it.ball((.06, -.42, .872), .022, "Dash", 8, 4)
it.to_object("body_interior", body)

# ---- underside: the frame, axles, springs -----------------------------------------------------------------------------------------------------------------------------
u_ = Geo()
half = [p for p in G[0] if p is not None]
F0_, F1_ = S.AY["F"] - S.AW["F"], S.AY["F"] + S.AW["F"] + .05
R0_, R1_ = AXR - S.AW["R"], AXR + S.AW["R"]
for a0, a1 in ((-2.2, F0_ + .05), (F1_, .360), (.395, R0_), (R1_, 2.36)):
    pts = [p for p in half if a0 - .004 <= p.y <= a1 + .012 and p.x > .40]
    if len(pts) > 1:
        u_.grid([[(-p.x + .006, p.y, p.z + .014) for p in pts], [(p.x - .006, p.y, p.z + .014) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
for a0, a1, z in ((F0_ + .03, F1_ + .01, .425), (R0_ - .01, R1_ + .01, .610)):
    u_.poly([(-XW, a0, z), (XW, a0, z), (XW, a1, z), (-XW, a1, z)], "Underbody", (0, 0, -1))
for s in (1, -1):
    def bx(x0, y0, z0, x1, y1, z1, m="Chassis"):
        a, b = sorted((s * x0, s * x1))
        u_.box((a, y0, z0), (b, y1, z1), m)
    bx(.400, -1.90, .335, .480, .90, .410)
    bx(.400, .90, .430, .480, 2.30, .510)
    u_.cyl((s * .20, AXF, .330), (s * .66, AXF, WR), .026, "Chassis", 8)
    for dy in (.18, -.18):
        u_.cyl((s * .34, AXF + dy, .290), (s * .66, AXF, WR - .10), .026, "Chassis", 8)
    u_.cyl((s * .42, AXR + .02, .320), (s * .42, AXR + .02, .600), .060, "BeamSteel", 10)          # coil springs
    u_.cyl((s * .36, .72, .360), (s * .44, AXR, WR - .05), .030, "Chassis", 8)                      # the long trailing arms
u_.rbox((-.28, -1.85, .290), (.28, -1.05, .350), "Chassis", .03, 1)
u_.rbox((-.13, -1.05, .310), (.13, -.45, .400), "Chassis", .04, 1)
u_.cyl((0, -.45, .360), (0, AXR - .12, .355), .036, "Chassis", 8)
u_.ball((0, AXR, WR), .135, "Chassis", 12, 6)
u_.cyl((-.70, AXR, WR), (.70, AXR, WR), .045, "Chassis", 10)
P0 = Vector(PIPE)
u_.tube([(-.24, -1.05, .345), (-.30, -.40, .330), (-.30, .60, .330), (-.32, .95, .440), (-.34, AXR, .555), (-.50, AXR + .56, .500), P0 - PWAY * .30, P0 - PWAY * .19], .026, "Exhaust", 6)
u_.rbox((-.380, -.20, .290), (-.200, .42, .385), "Exhaust", .045, 1)
Part().geo(u_).build("body_under", body)

# ---- wheels: fifteen-inch steel with slots, a bright trim ring and a chrome cap ------------------------------------------------------------------------------------------------------------------
WW, RIM = .235, .1905
af = cw.flange_a(WW)
face = [(af - .036, RIM - .006), (af - .030, .150), (af - .018, .134), (af - .016, .096), (af - .030, .078), (af - .034, .040)]
wheel = dict(R=WR, W=WW, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=3, bulge=.012, crown=.004), valve=False,
             face=[dict(kind="disc", prof=face, th=.010, mat="Rim", N=30, wall="RimShade", back_mat="RimShade", angle=24, holes=dict(n=5, shape="trap", r0=.104, r1=.128, w0=.046, w1=.054, fillet=.009)),
                   dict(kind="ring", prof=[(af + .006, RIM + .012), (af + .011, RIM + .004), (af + .004, RIM - .012), (af - .022, RIM - .030)], mat="Chrome", N=36),
                   dict(kind="cap", r=.052, a=af - .026, h=.052, mat="Chrome", shape="flat", N=20),
                   dict(kind="cap", r=.030, a=af + .026, h=.006, mat="Gloss", shape="flat", N=16),
                   dict(kind="lugs", n=5, r=.070, a=af - .024, mat="Chrome", size=.009, h=.014, phase=90.0 + 36)])
cw.add_wheels(root, wheel, wheel, .815, .800, AXF, AXR)

cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), (DX, DZ + .022), interior=.50, panels=cp.PANELS)
cg.save(OUT)
