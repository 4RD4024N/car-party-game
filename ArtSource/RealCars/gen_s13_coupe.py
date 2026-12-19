"""
The S13 coupe ("Yanlama" / "Slider"), built from nothing:

  blender -b --python gen_s13_coupe.py -- <out .blend>

s13_shell.py holds the outer skin: one grid of quads whose lines are the car's own part lines. Here the grid is divided
into parts along those lines. A part keeps the shading normals of the whole skin, so reflections run on across the gaps;
its edge is drawn in by half a gap and turned inward. The parts that come off are body_panel_* (ARABA_MODELI_TEKNIK.md 3):
bonnet, bumpers, head lamps, grille, doors, mirrors, boot lid. Behind them stand an engine bay, radiator, crash beams, a
boot and a cabin. Wheels, seats and the like come from the shared carparts / carwheels helpers. No badges.

Game-ready: one texture (s13_atlas.py, s13-coupe.png beside the .blend) and nine materials: CarPaint (tinted by the game),
Trim_Atlas (everything else that is opaque), LampDark (gaps and wheel wells, kept out of the game's sky rim), Glass, GlassLamp, and on the wheels Tire, Rim, RimShade, BrakeDisc, whose names
the garage's wheel parts go by. What is only seen once a part is gone is in two objects of its own, body_inner_front and
body_inner_rear: the game draws them from the moment a part in front of them comes off.
"""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carparts as cp
import carwheels as cw
import carheadlamps as hl
import carskin as sk
import s13_shell as S
import s13_fit as fit
from s13_atlas import Atlas
from s13_shell import CI, RI, NX, NR, NC, SK, JS, AXF, AXR, WR, ZC, RA, lerp, sm

Geo = cp.Geo
NAME = "s13-coupe"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
cp.reset()
cp.materials(CarPaint=((0.80, 0.80, 0.80), 0.60, 0.20), TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50),
             LensAmberDeep=((0.66, 0.18, 0.010), 0.0, 0.20), LensSmoke=((0.40, 0.41, 0.43), 0.0, 0.20),
             Seat=((0.055, 0.055, 0.060), 0.0, 0.70))
hl.materials()
cp.mat("Trim_Atlas", (1.0, 1.0, 1.0), 0.0, 0.62)
# the body's dark insides (gaps, wheel wells): "Lamp" in its name keeps the game's Car Trim off it, whose sky rim whitens what is seen edge on
cp.mat("LampDark", (.006, .006, .007), 0.0, 0.95)
root = cp.empty(NAME)
ATLAS = Atlas()
KEEP = {"CarPaint": "CarPaint", "Glass": "Glass", "GlassLamp": "GlassLamp", "Tire": "Tire", "Rim": "Rim", "RimShade": "RimShade", "RimDark": "RimShade", "BrakeDisc": "BrakeDisc", "LampDark": "LampDark"}


def swatch(m):
    c = cp.M[m].diffuse_color
    return ATLAS.swatch(m, (c[0], c[1], c[2]))


LAST = NR - 1

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------
G = S.ring()
T = S.top(G)
W = S.side(G, T)
V, _ix = [], {}
F = []              # (vertex indices, patch, row, column, side +1 left / -1 right)


def vid(p):
    k = (round(p[0], 5), round(p[1], 5), round(p[2], 5))
    if k not in _ix:
        _ix[k] = len(V)
        V.append(Vector(p))
    return _ix[k]


def add_grid(A, tag, c0=0):
    for r in range(len(A) - 1):
        for c in range(len(A[0]) - 1):
            q = (A[r][c], A[r][c + 1], A[r + 1][c + 1], A[r + 1][c])
            if any(p is None for p in q):
                continue
            for sx in (1, -1):
                v = [vid((sx * p.x, p.y, p.z)) for p in q]
                v = [a for i, a in enumerate(v) if a != v[i - 1]]
                if len(v) < 3:
                    continue
                if sx < 0:                    # rows and columns run so that the left side looks outward as it is
                    v.reverse()
                F.append((v, tag, r, c + c0, sx))


add_grid(G, "ring")
add_grid(T, "top")             # row j is ring column NX + j
add_grid(W, "side", CI["WB"])
EF = {}                        # edge -> faces
for fi, f in enumerate(F):
    for a, b in zip(f[0], f[0][1:] + f[0][:1]):
        EF.setdefault((min(a, b), max(a, b)), []).append(fi)
bad = [e for e, fs in EF.items() if len(fs) > 2]
print("SKIN verts %d faces %d (%d quads, %d triangles), edges with over two faces %d" % (
    len(V), len(F), sum(len(f[0]) == 4 for f in F), sum(len(f[0]) == 3 for f in F), len(bad)))


def edges_of(A, pts):
    """Mesh edges along a run of grid points, both sides."""
    out = set()
    for p, q in zip(pts, pts[1:]):
        if p is None or q is None:
            continue
        for sx in (1, -1):
            a, b = vid((sx * p.x, p.y, p.z)), vid((sx * q.x, q.y, q.z))
            out.add((min(a, b), max(a, b)))
    return out


SHARP = set()
for row in ("bi", "lb", "ch"):
    SHARP |= edges_of(G, [G[RI[row]][c] for c in range(CI["LE"] + 1)]) | edges_of(G, [G[RI[row]][c] for c in range(CI["LR"], NC)])
SHARP |= edges_of(G, [G[RI["li"]][c] for c in range(NC)])
SHARP |= edges_of(G, [G[LAST][c] for c in range(CI["WB"], CI["B1"] + 1)])
SHARP |= edges_of(T, [T[c - NX][NX] for c in range(CI["WB"], CI["B1"] + 1)])
for c in ("HR", "WB", "B1"):
    SHARP |= edges_of(T, T[CI[c] - NX])
SHARP |= edges_of(T, [T[j][S.CREASE] for j in range(2, CI["HR"] - NX + 1)])

_me = bpy.data.meshes.new("skin")
_me.from_pydata([tuple(p) for p in V], [], [f[0] for f in F])
for p in _me.polygons:
    p.use_smooth = True
for e in _me.edges:
    if (min(e.vertices), max(e.vertices)) in SHARP:
        e.use_edge_sharp = True
_me.update()
_cn = [Vector(c.vector) for c in _me.corner_normals]
CN = {}                        # (face, vertex) -> normal of the whole skin
for p in _me.polygons:
    for li in p.loop_indices:
        CN[(p.index, _me.loops[li].vertex_index)] = _cn[li]
FN = [Vector(p.normal) for p in _me.polygons]
bpy.data.meshes.remove(_me)


# ---- parts ----------------------------------------------------------------------------------------------------------------
class Part:
    """A mesh being gathered: skin faces with the skin's normals, walls, and shapes made with carparts.Geo."""
    made = []

    def __init__(self):
        self.v, self.f, self.n, self.mat, self.smooth, self.tex = [], [], [], [], [], []

    def vert(self, p):
        self.v.append(Vector(p))
        return len(self.v) - 1

    def face(self, vs, mat, normals=None, smooth=True, uv=None):
        """mat: a material, or with uv (one per corner) the atlas."""
        if len(set(vs)) < 3:
            return
        self.f.append(list(vs))
        self.n.append(normals)
        self.mat.append(mat)
        self.smooth.append(smooth)
        self.tex.append(uv)

    def geo(self, g):
        """Takes in a Geo (freed)."""
        ng = [f for f in g.bm.faces if len(f.verts) > 4]
        if ng:
            bmesh.ops.triangulate(g.bm, faces=ng)
        g.bm.normal_update()
        ix = {v: self.vert(v.co) for v in g.bm.verts}
        tmp = bpy.data.meshes.new("t")
        g.bm.to_mesh(tmp)
        cn = [Vector(c.vector) for c in tmp.corner_normals]
        for p in tmp.polygons:
            vs = list(p.vertices)
            base = len(self.v) - len(tmp.vertices)
            self.face([base + i for i in vs], g.slots[p.material_index], [cn[li] for li in p.loop_indices], p.use_smooth)
        bpy.data.meshes.remove(tmp)
        g.bm.free()
        return self

    def coarse(self, ratio):
        """The same surface with about 'ratio' of its faces: for backs nobody looks at closely."""
        if not self.f:
            return self
        slots = list(dict.fromkeys(self.mat))
        me = bpy.data.meshes.new("c")
        me.from_pydata([tuple(p) for p in self.v], [], self.f)
        for m in slots:
            me.materials.append(cp.M[m])
        for p, m in zip(me.polygons, self.mat):
            p.material_index = slots.index(m)
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
        bm.to_mesh(me)
        bm.free()
        ob = bpy.data.objects.new("c", me)
        cp.scene.collection.objects.link(ob)
        d = ob.modifiers.new("d", 'DECIMATE')
        d.ratio = ratio
        ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        P = Part()
        P.v = [v.co.copy() for v in ev.vertices]
        for p in ev.polygons:
            P.face(list(p.vertices), slots[p.material_index])
        bpy.data.objects.remove(ob)
        bpy.data.meshes.remove(me)
        return P

    def build(self, name, parent, uv=None):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(p) for p in self.v], [], self.f)
        final = ["Trim_Atlas" if t else KEEP.get(m, "Trim_Atlas") for m, t in zip(self.mat, self.tex)]
        slots = list(dict.fromkeys(final))
        for m in slots:
            me.materials.append(cp.M[m])
        l = me.uv_layers.new(name="UVMap")
        for p, m, s, t, f in zip(me.polygons, self.mat, self.smooth, self.tex, final):
            p.material_index = slots.index(f)
            p.use_smooth = s
            for k, li in enumerate(p.loop_indices):
                if t:
                    l.data[li].uv = t[k]
                elif f == "Trim_Atlas":
                    l.data[li].uv = swatch(m)
                elif uv:
                    l.data[li].uv = uv(me.vertices[me.loops[li].vertex_index].co)
                else:                                            # one place for all: a face with a UV of its own shares no vertex,
                    l.data[li].uv = (0.0, 0.0)                   # and the game's dents then shade it flat
        me.update()
        ob = bpy.data.objects.new(name, me)
        cp.scene.collection.objects.link(ob)
        ob.parent = parent
        Part.made.append((ob, self.n))
        return ob

    @staticmethod
    def shade():
        """Puts the normals on at the very end (finish() rebuilds the meshes)."""
        for ob, N in Part.made:
            me = ob.data
            if len(me.polygons) != len(N):
                print("SHADE %s: faces changed, left as they are" % ob.name)
                continue
            cn = [Vector(c.vector) for c in me.corner_normals]
            for p, n in zip(me.polygons, N):
                if n is not None:
                    for li, q in zip(p.loop_indices, n):
                        cn[li] = q
            me.normals_split_custom_set([tuple(c) for c in cn])


def shrink(sel, gap, only_shared=True):
    """{vertex: (new place, mean normal, inward direction)} of a set of skin faces, its border drawn in by 'gap' (where another part lies
    beyond; a free edge such as a wheel arch stays)."""
    sel = set(sel)
    vn, dirs, bnd = {}, {}, []
    for fi in sel:
        for v in F[fi][0]:
            vn[v] = vn.get(v, Vector()) + CN[(fi, v)]
    for fi in sel:
        vs = F[fi][0]
        c = sum((V[v] for v in vs), Vector()) / len(vs)
        for a, b in zip(vs, vs[1:] + vs[:1]):
            fs = EF[(min(a, b), max(a, b))]
            if sum(g in sel for g in fs) == 1:
                shared = len(fs) > 1
                bnd.append((a, b, fi, shared))
                if shared or not only_shared:
                    e = (V[b] - V[a]).normalized()
                    d = FN[fi].cross(e)
                    if d.dot(c - V[a]) < 0:
                        d.negate()
                    dirs.setdefault(a, []).append(d)
                    dirs.setdefault(b, []).append(d)
    out = {}
    for v, n in vn.items():
        n = n.normalized()
        d = dirs.get(v)
        if d:
            s = d[0] + d[-1]
            k = 1 + d[0].dot(d[-1])
            mv = s / max(k, 0.35)
            out[v] = (V[v] + mv * gap, n, mv)
        else:
            out[v] = (V[v].copy(), n, Vector())
    return out, bnd


def skin_part(part, sel, mat, gap=0.0036, depth=0.014, flange=0.0, back=None, back_at=0.012, lift=0.0, wall_mat=None, skip_back=None, back_to=None, coarse=0.16):
    """Puts skin faces into a part: the faces, their border turned in by 'depth', a 'flange' under the neighbour, a back."""
    pos, bnd = shrink(sel, gap)
    ix = {v: part.vert(p + n * lift) for v, (p, n, _d) in pos.items()}
    m_of = mat if callable(mat) else (lambda fi: mat)
    for fi in sel:
        vs = F[fi][0]
        part.face([ix[v] for v in vs], m_of(fi), [CN[(fi, v)] for v in vs])
    ix1, ix2 = {}, {}
    for a, b, fi, shared in bnd:
        for v in (a, b):
            if v not in ix1:
                p, n, d = pos[v]
                ix1[v] = part.vert(p - n * depth)
                if flange:
                    ix2[v] = part.vert(p - n * depth - (d.normalized() if d.length > 1e-6 else d) * flange)
        m = (wall_mat or "GrilleDark") if shared else m_of(fi)          # a gap reads dark
        part.face([ix[b], ix[a], ix1[a], ix1[b]], m, None, False)
        if flange and shared:
            part.face([ix1[b], ix1[a], ix2[a], ix2[b]], wall_mat or "GrilleDark", None, False)
    if back:
        own = Part()
        ib = {}
        for fi in sel:
            if skip_back and skip_back(fi):
                continue
            vs = F[fi][0]
            to = back_to(fi) if back_to else own
            for v in vs:
                if (v, id(to)) not in ib:
                    p, n, d = pos[v]
                    ib[(v, id(to))] = to.vert(p - n * back_at)
            to.face([ib[(v, id(to))] for v in reversed(vs)], back(fi) if callable(back) else back)
        fit.absorb(part, own.coarse(coarse))
    return pos


def recess(part, sel, depth, floor, wall, push=None, inset=0.0, behind=None, tile=None):
    """An opening in the skin: walls in from its border and a floor. push: the way in (else along the normals).
    behind: the material of its outside, for a part that comes off and is seen from the back."""
    first = len(part.f)
    if tile:                                                     # tile: the atlas' picture on the floor, across the whole opening
        rr, cc = [F[fi][2] for fi in sel], [F[fi][3] for fi in sel]
        r0, r1, c1 = min(rr), max(rr) + 1, max(cc) + 1

        def place(fi, k):
            r_, c_, sx = F[fi][2] + (k > 1), F[fi][3] + (k in (1, 2)), F[fi][4]
            return ATLAS.uv(tile, .5 + .5 * sx * c_ / c1, (r_ - r0) / (r1 - r0))
    pos, bnd = shrink(sel, inset, only_shared=False)
    go = (lambda n: push * depth) if push is not None else (lambda n: -n * depth)
    if inset:
        rim, inn = {}, {}
        for a, b, fi, _s in bnd:
            for v in (a, b):
                if v not in rim:
                    rim[v], inn[v] = part.vert(V[v]), part.vert(pos[v][0])
            part.face([rim[a], rim[b], inn[b], inn[a]], wall, [CN[(fi, a)], CN[(fi, b)], CN[(fi, b)], CN[(fi, a)]])
    ix = {v: part.vert(p + go(n)) for v, (p, n, _d) in pos.items()}
    for fi in sel:
        vs = F[fi][0]
        order = [0, 1, 2, 3] if F[fi][4] > 0 else [3, 2, 1, 0]
        part.face([ix[v] for v in vs], floor(fi) if callable(floor) else floor, [CN[(fi, v)] for v in vs], True, [place(fi, k) for k in order] if tile else None)
    floor_n = len(part.f)
    top_ = {}
    for a, b, fi, _s in bnd:
        for v in (a, b):
            if v not in top_:
                top_[v] = (part.vert(pos[v][0]), part.vert(pos[v][0] + go(pos[v][1])))
        part.face([top_[a][0], top_[b][0], top_[b][1], top_[a][1]], wall, None, False)
    if behind:
        for q in list(part.f[first:]):
            part.face([part.vert(part.v[i]) for i in reversed(q)], behind, None, False)
    return pos


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
R_BI, R_LB, R_CH, R_MB, R_MT, R_LI, R_ML = (RI[k] for k in ("bi", "lb", "ch", "mb", "mt", "li", "ml"))
DOOR_R0 = R_LI + 1


def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if r < R_LB and c < CI["SE"]:
            return "bumper_front"
        if r < R_BI and c >= CI["SR"]:
            return "bumper_rear"
        if R_LB <= r < R_CH and c < CI["F1"]:
            return "grille"
        if R_LB <= r < R_CH and c < CI["LE"]:
            return "headlamp" + s
        if r >= R_CH and c < NX:
            return "bonnet"
        if CI["DF"] <= c < CI["DR"] and r >= DOOR_R0:
            return "door" + s
        if c >= CI["RC"] and r >= R_CH:
            return "boot"
        if c >= CI["R1"] and R_LB + 2 <= r < R_CH:
            return "boot"
        if R_LB <= r < R_CH and CI["SR"] <= c < CI["R1"]:
            return "taillamp" + s
        return "body"
    if 1 <= r < SK - 2 and CI["GS"] <= c < CI["BF"]:
        return "doorglass" + s
    if 1 <= r < SK - 2 and CI["DR"] <= c < CI["B0"]:
        return "quarter" + s
    if CI["DF"] <= c < CI["DR"] and r < SK - 2:
        return "door" + s
    return "body"


# the top patch's rows are the ring's columns, its columns run out from the middle
ZONES = {}
for fi, f in enumerate(F):
    v, t, r, c, s = f
    if t == "top":
        cc = r + NX
        if cc < CI["HR"]:
            z = "bonnet"
        elif CI["WB"] <= cc < CI["WT"] and c < NX - 1:
            z = "glass_front"
        elif CI["BX"] <= cc < CI["B1"] and c < NX - 1:
            z = "glass_rear"
        elif cc >= CI["B1"]:
            z = "boot"
        else:
            z = "body"
    else:
        z = zone(f)
    ZONES.setdefault(z, []).append(fi)
print("ZONES", {k: len(v) for k, v in sorted(ZONES.items())})


def paint(fi):
    """Paint, the rub strip, the belt's seal, the black between the side windows, the cowl."""
    _v, t, r, c, _s = F[fi]
    if t == "ring" and R_MB <= r < R_MT and c >= CI["FE"]:
        return "Trim"
    if t == "ring" and R_BI <= r < R_LB and c < CI["SE"]:
        return "Trim"
    if t == "top" and r + NX == CI["HR"]:
        return "Trim"
    if t == "side":
        if r == 0 and CI["DF"] <= c < CI["B0"]:
            return "Trim"
        if 1 <= r < SK - 2 and (CI["BF"] <= c < CI["DR"] or CI["DF"] <= c < CI["GS"]):
            return "Trim"
    return "CarPaint"


def mid(fi):
    vs = F[fi][0]
    return sum((V[v] for v in vs), Vector()) / len(vs)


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


# ---- body -----------------------------------------------------------------------------------------------------------------
def body_back(fi):
    _v, t, r, c, _s = F[fi]
    if t == "ring" and not (CI["HR"] <= c < CI["B1"]):
        return "CarPaint"
    return "Interior"


def no_back(fi):
    _v, t, r, c, _s = F[fi]
    return t == "ring" and (CI["DF"] <= c < CI["DR"]) and r < 3


_keep = shrink


def shrink_in(holes):
    """shrink() for a panel with openings: no gap along an opening."""
    def f(sel, gap, only_shared=True):
        if set(sel) & holes or not only_shared:
            return _keep(sel, gap, only_shared)
        s2 = set(sel)
        saved = {}
        for fi in s2:
            vs = F[fi][0]
            for a, b in zip(vs, vs[1:] + vs[:1]):
                e = (min(a, b), max(a, b))
                fs = EF[e]
                if len(fs) == 2 and any(g in holes for g in fs):
                    saved[e] = fs
                    EF[e] = [fi]
        r = _keep(sel, gap, only_shared)
        EF.update(saved)
        return r
    return f


B = Part()
shrink = shrink_in({fi for z in ("glass_front", "glass_rear", "quarter_L", "quarter_R", "taillamp_L", "taillamp_R") for fi in ZONES[z]} |
                   {fi for z in ("headlamp_L", "headlamp_R") for fi in ZONES[z] if F[fi][3] >= CI["FC"]})
INF, INR, _bc = Part(), Part(), Part()                           # inner front, inner rear; the cabin's lining
_bf, _br = Part(), Part()


def back_home(fi):
    _v, t, r, c, _s = F[fi]
    if t == "ring" and c < CI["HR"]:
        return _bf
    if t == "ring" and c >= CI["B1"]:
        return _br
    return _bc


skin_part(B, ZONES["body"], paint, flange=0.018, wall_mat="LampDark", back=body_back, skip_back=no_back, back_to=back_home)
fit.absorb(B, _bc.coarse(.5))
fit.absorb(INF, _bf.coarse(.25))
fit.absorb(INR, _br.coarse(.25))
shrink = _keep

# ---- windows and tail lamps: units of their own, seated in rounded openings ---------------------------------------------
def along_skin(v, fi):
    """A ring cell's corner laid flat: along the car's outline, and height (left side)."""
    _vs, _t, r, c, _s = F[fi]
    k = F[fi][0].index(v)
    r, c = r + (k > 1), c + (k in (1, 2))
    return S.col_s(c, V[v].z), V[v].z


def on_plane(U, W):
    U, W = Vector(U), Vector(W).normalized()
    return lambda v, fi: (V[v].dot(U), V[v].dot(W))


def seat(cells, flat):
    return fit.Seat(V, F, EF, CN, cells, flat)


def left(cells):
    return [fi for fi in cells if F[fi][4] > 0]


def window(zone_, frame, pane_, flat, d, radii, mat, width, height, band=0.0, turn=24.0, n=20, rows=8):
    """A window: the opening and its seal into 'frame', the pane (with a black printed band) into 'pane_'."""
    st = seat(zone_, flat)
    L, tags = st.rounded(d, radii, turn)
    st.opening(frame, L, tags, mat, inside="Interior")
    st.bead(frame, L, width, height)
    if band:
        st.ring(frame, [(st.inset(L, width - .002), -.0012), (st.inset(L, width + band), -.0010)], "Trim")
    st.ladder(pane_, st.inset(L, width - .005 + band), n, rows, "Glass", lambda q, e, x, f: -.0016)
    return st


glass = {}
for z, nm, foot, head in (("glass_front", "body_glass_front", T[CI["WB"] - NX][0], T[CI["WT"] - NX][0]), ("glass_rear", "body_glass_rear", T[CI["B1"] - NX][0], T[CI["BX"] - NX][0])):
    P = Part()
    row_ = [(p.x, p.dot((head - foot).normalized())) for p in T[CI["WB"] - NX]]
    foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
    window(ZONES[z], B, P, on_plane((1, 0, 0), head - foot), .004, .058, "CarPaint" if z == "glass_rear" else (lambda q: "Trim" if q[1] < foot_b(q[0]) + .03 else "CarPaint"),
           .015, .0045, band=.026, n=8, rows=4)
    glass[nm] = (P, lambda p: (p.x, p.z * 1.4))
LEAN = (-.52, 0, .854)                                           # the side windows' tumblehome
# behind the gap between the door's window and the quarter window: without it the sky shows through
col = [W[r][CI["DR"] - CI["WB"]] for r in range(0, SK - 1)]
for sx in (1, -1):
    for look in (1, -1):
        rows_ = [[B.vert((sx * (p.x - i_ - .002 * (look < 0)), p.y + d, p.z)) for d, i_ in ((-.034, .015), (.003, .015), (.003, .0015))] for p in col]
        for a_, b_ in zip(rows_, rows_[1:]):
            for k_ in (0, 1):                                    # its floor, and its wall up to the quarter window's frame
                q = [a_[k_], a_[k_ + 1], b_[k_ + 1], b_[k_]]     # counted from the left side, looking out
                B.face(q if sx * look > 0 else q[::-1], "LampDark" if look > 0 else "Interior", None, False)
Q, P = Part(), Part()
window(left(ZONES["quarter_L"]), Q, P, on_plane((0, 1, 0), LEAN), .003, .016, "Trim", .015, .0036, band=.005, n=5, rows=2)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
glass["body_glass_quarter_L"] = (P, lambda p: (p.y, p.z))
glass["body_glass_quarter_R"] = (fit.mirror(Part, P), lambda p: (p.y, p.z))

# tail lamps: a black frame, broader at the outer end; below red, above amber and, inside, the reversing lamp
RIGP = {}


LID = Part()
ZT_LID = G[R_LB + 2][CI["R1"]].z


def glow(level):
    """A lamp's lit shell: the lens' own net 3 mm out, so no facet of the lens comes through it; its border stays under the seal."""
    return lambda q, e, x, f: level(q, e, x, f, .0030 * sm(e / .006))


def tail_lamp(Q):
    st = seat(left(ZONES["taillamp_L"]), along_skin)
    a0, a1 = st.P[:, 0].min(), st.P[:, 0].max()
    zm = .5 * (st.P[:, 1].min() + st.P[:, 1].max())
    L, tags = st.rounded(1e-5, lambda q: (.034 if q[1] > zm else .026) if q[0] > .5 * (a0 + a1) else (.026 if q[1] > zm else .046))
    lid = lambda q: q[0] > S.col_s(CI["RC"], q[1]) - .002 and q[1] > ZT_LID        # up there the lamp's corner is the boot lid's
    st.opening(Q, L, tags, "CarPaint", depth=.012, only=lambda q: not lid(q))
    st.opening(LID, L, tags, "CarPaint", depth=.012, only=lid)
    st.bead(Q, L, .0045, .0018, "Trim")
    N = st.inset(L, .012)
    n0, n1 = N[:, 0].min(), N[:, 0].max()
    N[:, 0] = n1 - (n1 - N[:, 0]) * (n1 - n0 - .016) / (n1 - n0)
    st.ring(Q, [(st.inset(L, .0042), .0004), (N, .0012), (st.inset(N, .0012), -.0025)], "Trim")
    x0, x1 = N[:, 0].min(), N[:, 0].max()
    cut = x0 + .655 * (x1 - x0)

    def level(q, e, x, f, up=0.0):
        return -.0016 + .0052 * sm(e / .012) + up
    NET = dict(L=st.inset(N, .0004), n=11, rows=[0, .10, .485, .525, .90, 1], stops=(x0 + .027, cut))
    st.ladder(Q, L, 11, 2, "LampDark", lambda q, e, x, f: -.0105, stops=(x0 + .027, cut))      # behind it, so no slit shows the sky
    st.ladder(Q, mat="tail", level=level, uv=lambda a, f: ATLAS.uv("tail", a, f), **NET)
    for nm, want in (("Brake", lambda x, f: f < .5), ("TurnRear", lambda x, f: f > .5 and x < cut), ("Reverse", lambda x, f: f > .5 and x > cut)):
        P = Part()
        st.ladder(P, mat="LampShell", level=glow(level), keep=lambda x, f, want=want: want(x, f) and not .485 < f < .525, **NET)
        RIGP[nm] = P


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
    L, tags = st.rounded(1e-5, lambda q: .030 if q[1] < .6 else .012)
    st.opening(Q, L, tags, "CarPaint", depth=.012, only=lambda q: q[0] > a1 - .085)


Q = Part()
tail_lamp(Q)
tip_corners(Q)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))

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


def sheet(g, rows, mat, look, thick=0.003, other=None):
    """A pressed sheet seen from both sides: rows of points; 'mat' on the side that looks along / toward look(centre),
    'other' on its back, 'thick' behind."""
    rows = [[Vector(p) for p in r] for r in rows]
    nr, nc = len(rows), len(rows[0])
    look = look if callable(look) else (lambda c, d=Vector(look): d)
    nrm = [[Vector() for _ in range(nc)] for _ in range(nr)]
    quads = []
    for i in range(nr - 1):
        for j in range(nc - 1):
            q = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]
            P = [rows[a][b] for a, b in q]
            n = (P[2] - P[0]).cross(P[3] - P[1])
            c = sum(P, Vector()) / 4
            if n.dot(look(c)) < 0:
                q.reverse()
                n.negate()
            if n.length < 1e-10:
                continue
            quads.append(q)
            for a, b in q:
                nrm[a][b] += n.normalized()
    f0 = [[g.bm.verts.new(p) for p in r] for r in rows]
    b0 = [[g.bm.verts.new(p - (n.normalized() if n.length > 1e-9 else n) * thick) for p, n in zip(r, m)] for r, m in zip(rows, nrm)]
    for q in quads:
        g._face([f0[a][b] for a, b in q], mat, False)
        g._face([b0[a][b] for a, b in reversed(q)], other or mat, False)


# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ---------------------------------------
Z_BAY, X_BAY, Y_RAD, Y_FW = 0.270, 0.515, -1.930, -0.795


def nose(x):
    """The nose's skin at x on the bumper's height."""
    return S.outline(S.s_nose(abs(x)))[1]


def tail(x):
    return S.outline(S.s_tail(abs(x)))[1]


def picture(part, tile, quad, mirror=False):
    """A flat picture from the atlas: quad = its corners (low start, low end, high end, high start)."""
    st = [(0, 0), (1, 0), (1, 1), (0, 1)]
    if mirror:
        st = [(1, 0), (0, 0), (0, 1), (1, 1)]
    part.face([part.vert(p) for p in quad], "Trim", None, False, [ATLAS.uv(tile, *q) for q in st])


def thin(cols, n):
    """About n of the columns, first and last kept."""
    cols = list(cols)
    return [cols[round(i * (len(cols) - 1) / (n - 1))] for i in range(n)]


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
sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-.735, -.37, 0, .37, .735)] for y, z in ((.05, .838), (0, .70), (0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, min(p.y + .05, -.80), .838)) for s, p in hr]], "CarPaint", (0, -.3, 1))
slam0 = both_row(lambda c, s: pt(R_CH, c, 0, .022, s) + Vector((0, 0, -.002)), 0, CI["FC"])
slam0 = thin(slam0, 9)
slam1 = [Vector((p.x * (0.97 if abs(p.x) > .5 else 1), max(Y_RAD, p.y + .02), .664)) for p in slam0]
sheet(g, [slam0, slam1, [Vector((p.x, p.y, .620)) for p in slam1]], "CarPaint", (0, .5, 1))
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
ze = min(S.HOOD_Z(y) for y in (-1.74, -1.4, -1.0)) - .068
g.box((-.120, -1.700, .300), (.120, -1.060, ze - .090), "EngineBlock")
g.box((-.105, -1.690, ze - .090), (.105, -1.070, ze - .004), "EngineCoverRed")
g.box((-.095, -1.735, .320), (.095, -1.700, ze - .060), "EnginePlastic")
g.cyl((-.215, -1.640, ze - .085), (-.215, -1.120, ze - .085), .042, "EngineBright", 8)
for k in range(4):
    y = -1.600 + .145 * k
    g.box((-.200, y - .020, ze - .135), (-.105, y + .020, ze - .095), "EngineBlock")
    g.bar((.110, y, ze - .120), (.185, y, ze - .165), .036, .032, "EngineHeader")
g.box((.170, -1.630, ze - .200), (.215, -1.120, ze - .145), "EngineHeader")
g.cyl((.235, -1.500, ze - .160), (.235, -1.390, ze - .160), .072, "EngineBright", 10)
g.tube([(.235, -1.500, ze - .100), (.250, -1.740, ze - .085), (-.200, -1.800, ze - .085), (-.215, -1.640, ze - .085)], .028, "EngineMetal", 6)
g.box((.330, -1.060, .400), (.450, -.880, .590), "Battery")
g.box((-.440, -1.180, .420), (-.300, -.900, .640), "EnginePlastic")
g.tube([(.10, -1.72, ze - .050), (.18, Y_RAD + .06, ze - .060)], .022, "Hose", 6)
INF.geo(g)
picture(INF, "cover", [(-.105, -1.690, ze), (.105, -1.690, ze), (.105, -1.070, ze), (-.105, -1.070, ze)])

# ---- behind the rear bumper and under the boot lid
Z_BOOT, XB = 0.400, .512
bg = Geo()
for sx in (1, -1):
    rows = []
    for c in thin(range(CI["B1"], CI["RC"] + 1), 5):
        e = G[LAST][c]
        rows.append([Vector((sx * e.x + sx * .010, e.y, e.z - .016)), Vector((sx * .600, min(e.y, 2.0), .735)), Vector((sx * XB, min(e.y, 1.985), .715)), Vector((sx * XB, min(e.y, 1.97), Z_BOOT))])
    sheet(bg, rows, "BootLiner", lambda c, sx=sx: Vector((-sx, 0, .5)), other="CarPaint")
b1 = [T[CI["B1"] - NX][i] for i in (0, 4, 7, 10)]
fr = [(-1, q) for q in b1[:0:-1]] + [(1, q) for q in b1]
sheet(bg, [[Vector((s * p.x, p.y - .006, p.z - .016)) for s, p in fr], [Vector((s * min(p.x, XB), min(p.y, 1.42) + .02, .70)) for s, p in fr],
           [Vector((s * min(p.x, XB), 1.36, Z_BOOT)) for s, p in fr]], "BootLiner", (0, 1, .4))


def lid_edge(c, s):
    return pt(R_CH if c < CI["R1"] else R_LB + 2, c, 0, .016, s) + Vector((0, 0, .002))


le = [lid_edge(c, 1) for c in (CI["RC"], CI["R2"])] + [pt(R_CH, CI["R1"], 0, .016, 1)] + [lid_edge(c, 1) for c in (CI["R1"], CI["R0"])]
le = le + [Vector((-p.x, p.y, p.z)) for p in le[-2::-1]]
sheet(bg, [le, [Vector((p.x * .96, min(p.y - .05, 2.0), p.z - .006)) for p in le], [Vector((max(-XB, min(XB, p.x)), 1.975, Z_BOOT)) for p in le]], "BootLiner", (0, -1, .6), other="CarPaint")
bg.box((-XB, 1.36, Z_BOOT - .006), (XB, 1.975, Z_BOOT), "BootLiner")


def tail_in(x, z):
    return Vector((x, tail(x) - .128, z))


sheet(bg, [[tail_in(x, z) for x in np.linspace(-.660, .660, 9)] for z in (.345, .616)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    e = tail_in(.660, .4)
    sheet(bg, [[Vector((s * .660, y, z)) for y in (e.y, AXR + RA + .02)] for z in (.345, .616)], "CarPaint", (s, 0, 0))
    lo, hi = sorted((s * .440, s * .550))
    bg.box((lo, tail(.5) - .130, .410), (hi, tail(.5) - .078, .530), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .062, .470)) for x in np.linspace(.625, -.625, 9)], [(.022, .052), (.004, .012), (.004, -.012), (.022, -.052), (-.018, -.052), (-.018, .052)],
              "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
bg.cyl((-.150, 1.660, .240), (-.150, 1.660, .405), .222, "CarPaint", 14)
INR.geo(bg)

body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels ---------------------------------------------------------------------------------------------------------------
def panel(name, sel, mat=paint, **kw):
    P = Part()
    kw.setdefault("back", "PanelCavity")
    skin_part(P, sel, mat, **kw)
    return P


P = panel("bonnet", ZONES["bonnet"])
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# front bumper: slats and the turn signals in the upper opening, the lower intake
ZF = ZONES["bumper_front"]
cell = lambda fi: (F[fi][2], F[fi][3])
up_slat = [fi for fi in ZF if R_MB <= cell(fi)[0] < R_MT and cell(fi)[1] < CI["F2"]]
up_turn = [fi for fi in ZF if R_MB <= cell(fi)[0] < R_MT and CI["F2"] <= cell(fi)[1] < CI["FC"]]
low = [fi for fi in ZF if R_LI <= cell(fi)[0] < R_ML and cell(fi)[1] < CI["F2"] - 1]
hole = set(up_slat + up_turn + low)
P = Part()


def open_part(P, sel, holes, mat=paint, **kw):
    """A panel with openings: the openings' cells go, the rest is the part; each opening gets its recess."""
    rest = [fi for fi in sel if fi not in holes]
    # borders against an opening take no gap: shrink() sees the opening as a neighbour, so they are put back by the recess' rim
    skin_part(P, rest, mat, gap=kw.pop("gap", 0.0036), **kw)


BACK = Vector((0, 1, 0))
shrink = shrink_in(hole)
open_part(P, ZF, hole, back="PanelCavity", flange=.010)
shrink = _keep
recess(P, up_slat, 0.016, "GrilleDark", "Trim", BACK, tile="slats")


def turn_signal(Q):
    st = seat(left(up_turn), along_skin)
    L, tags = st.rounded(.004, .009)
    st.opening(Q, L, tags, "CarPaint", depth=.012)
    st.bead(Q, L, .0035, .0010, "Trim", sink=.006)
    N = st.inset(L, .0030)

    def level(q, e, x, f, up=0.0):
        return -.0025 + .0040 * sm(e / .008) + up
    st.ladder(Q, N, 5, [0, .2, .8, 1], "turn", level, uv=lambda a, f: ATLAS.uv("turn", a, f))
    P_ = RIGP["TurnFront"] = Part()
    st.ladder(P_, N, 5, [0, .2, .8, 1], "LampShell", glow(level))


Q = Part()
turn_signal(Q)
fit.absorb(P, Q)
fit.absorb(P, fit.mirror(Part, Q))
recess(P, low, 0.026, "GrilleDark", "Trim", BACK, tile="intake")
k = Part()                                                       # its openings from behind
for fi in up_slat + low + up_turn:
    k.face([k.vert(V[v] + BACK * .030) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.12))
P.build("body_panel_bumper_front", body)

# rear bumper: the number plate's recess
ZR_ = ZONES["bumper_rear"]
plate = {fi for fi in ZR_ if R_ML <= cell(fi)[0] < RI["bt"] - 1 and cell(fi)[1] >= CI["R1"]}
P = Part()
shrink = shrink_in(plate)
open_part(P, ZR_, plate, back="PanelCavity")
shrink = _keep
recess(P, list(plate), 0.026, "CarPaint", "CarPaint", -BACK)
g = Geo()
g.box((-.165, tail(0) - .0255, .452), (.165, tail(0) - .0165, .548), "LensWhite")
P.geo(g)
picture(P, "plate", [(.165, tail(0) - .016, .452), (-.165, tail(0) - .016, .452), (-.165, tail(0) - .016, .548), (.165, tail(0) - .016, .548)])
P.build("body_panel_bumper_rear", body)

shrink = shrink_in(set(ZONES["taillamp_L"] + ZONES["taillamp_R"]))
P = panel("boot", ZONES["boot"])
shrink = _keep
fit.absorb(P, LID)
fit.absorb(P, fit.mirror(Part, LID))
P.build("body_panel_boot", body)
g = Geo()                                                        # the low wing on two feet
blade = [(0.0, 0.0), (.030, .016), (.110, .022), (.196, .012), (.196, .004), (.060, -.003)]
secs = []
for x in np.linspace(-.655, .655, 7):
    k = abs(x) / .655
    y0, z0 = 1.858 - .030 * k ** 3, .944 - .006 * k ** 2 
    secs.append([Vector((x, y0 + a, z0 + b)) for a, b in blade])
for a, b in zip(secs, secs[1:]):
    n = len(blade)
    g.grid([a + a[:1], b + b[:1]], "CarPaint", lambda c: c - Vector((c.x, 1.95, .948)))
for q, d in ((secs[0], -1), (secs[-1], 1)):
    g.poly(q, "CarPaint", (d, 0, 0))
for s in (1, -1):
    lo, hi = sorted((s * .400, s * .440))
    g.box((lo, 1.880, .895), (hi, 2.010, .950), "CarPaint")
g.shade(45)
Part().geo(g).build("body_panel_boot_spoiler", body)

# doors with their glass
for s, sx in (("L", 1), ("R", -1)):
    P = Part()
    zd = ZONES["door_" + s]
    shrink = shrink_in(set(ZONES["doorglass_" + s]))
    skin_part(P, zd, paint, back=lambda fi: "Interior")
    shrink = _keep
    if s == "L":
        DQ, DG = Part(), Part()
        top_b = max(V[v].dot(Vector(LEAN)) for fi in ZONES["doorglass_L"] for v in F[fi][0])
        window(ZONES["doorglass_L"], DQ, DG, on_plane((0, 1, 0), LEAN), .003, lambda q: .42 if (q[0] < .1 and q[1] > top_b - .06) else .012, "Trim", .015, .0036, turn=12.0,
               n=9, rows=3)
    fit.absorb(P, DQ if s == "L" else fit.mirror(Part, DQ))
    gl = DG if s == "L" else fit.mirror(Part, DG)
    g = Geo()
    y0, z0 = .355, .700
    x0 = S.outline(S.s_y(y0))[0]
    g.rbox((sx * (x0 - .020), y0 - .092, z0 - .026), (sx * (x0 + .0025), y0 + .092, z0 + .026), "Trim", .0022, 1)
    g.rbox((sx * (x0 - .012), y0 - .080, z0 - .016), (sx * (x0 + .0065), y0 + .078, z0 + .020), "CarPaint", .005, 1)
    P.geo(g)
    g = Geo()                                                    # the door's card inside
    lo, hi = sorted((sx * .742, sx * .700))
    g.box((lo, -.56, .395), (hi, .40, .455), "Dash")
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    gl.build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

# grille: three slats in body colour over a dark opening
P = Part()
recess(P, ZONES["grille"], 0.030, "GrilleDark", "Trim", BACK, inset=0.004)
k = Part()
for fi in ZONES["grille"]:
    k.face([k.vert(V[v] + BACK * .032) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.3))
g = Geo()
for r_ in range(R_LB, R_CH):
    path = both_row(lambda c, s: pt(r_, c, .5, .004, s), 0, CI["F1"])
    path[0].x += .006
    path[-1].x -= .006
    g.shade(30, g.sweep(path, [(-.012, -.0105), (.0025, -.0090), (.0025, .0090), (-.012, .0105)], "CarPaint", up=(0, 0, 1)))
P.geo(g)
P.build("body_panel_grille", body)

# head lamps: the main unit with three projectors and the corner lamp with its amber tip, each a housing, a seal and a lens
H, L_ = Part(), Part()
zl = left(ZONES["headlamp_L"])


def lamp_unit(cells, radii, go, depth, floor, flutes, lens, lean=0.0, split=None):
    """One unit into the housing H and the lens L_: plate round it, seal, fluted housing, crowned lens."""
    st = seat(cells, along_skin)
    L, tags = st.rounded(.0022, radii)
    st.opening(H, L, tags, "Trim", depth=.010, level=-.0022)
    st.bead(H, L, .0042, .0026, "Trim", sink=.004)
    N = st.inset(L, .0036)
    st.wall(H, L, go, [(.0040, .002), (.0120, depth)], "LampBezel")
    M = st.inset(L, .0115)
    st.ladder(H, M, flutes, [0, .5, 1], floor, lambda q, e, x, f: depth + .006 * math.sin(math.pi * f), go=go, close=False, uv=lambda a, f: ATLAS.uv(floor, a, f))
    k = len(H.f)                                                 # the housing from behind
    st.ladder(H, st.inset(L, .004), 4, 1, "PanelCavity", lambda q, e, x, f: depth + .010, go=go, close=False)
    for i in range(k, len(H.f)):
        H.f[i].reverse()
    bk = [H.vert(st.lift(q)[0] + go * .004) for q in L]
    b2 = [H.vert(st.lift(q)[0] + go * (depth + .010)) for q in st.inset(L, .004)]
    for i in range(len(bk)):
        j = (i + 1) % len(bk)
        st.face(H, [bk[j], bk[i], b2[i], b2[j]], "PanelCavity", None, False)

    def level(q, e, x, f, up=0.0):
        return -.0012 + .0042 * sm(e / .011) + up
    if split is None:
        st.ladder(L_, N, 8, [0, .12, .88, 1], lens, level)
        return st, N, level, None
    x0, x1 = (N[:, 0] - lean * (N[:, 1] - N[:, 1].mean())).min(), (N[:, 0] - lean * (N[:, 1] - N[:, 1].mean())).max()
    cut = x0 + split * (x1 - x0)
    args = dict(lean=lean, stops=(cut - .0013, cut + .0013))
    st.ladder(L_, N, 7, [0, .12, .88, 1], lens, level, keep=lambda x, f: x < cut - .0013, **args)
    rib = level
    st.ladder(H, N, 7, [0, .12, .88, 1], "amber", level, keep=lambda x, f: x > cut + .0013, uv=lambda a, f: ATLAS.uv("amber", a, f), **args)
    st.ladder(H, N, 7, [0, .12, .88, 1], "LampBlack", level, keep=lambda x, f: abs(x - cut) < .0013, **args)
    return st, N, rib, (cut, args)


main = [fi for fi in zl if cell(fi)[1] < CI["FC"]]
corner = [fi for fi in zl if cell(fi)[1] >= CI["FC"]]
lamp_unit(main, .0075, BACK, .050, "lamp", 6, "GlassLamp")
_c = seat(corner, along_skin).P
ca, cb = _c[:, 0].min(), _c[:, 0].max()
cdir = (BACK * .75 + Vector((-.66, 0, 0))).normalized()
st, N, rib, (cut, args) = lamp_unit(corner, lambda q: .0065 if q[0] < ca + .03 else (.030 if q[1] < .6 else .010), cdir, .030, "corner", 5, "GlassLamp", lean=.62, split=.68)
P = Part()
st.ladder(P, N, 7, [0, .12, .88, 1], "LampShell", glow(rib), keep=lambda x, f: x > cut + .0013, **args)
fit.absorb(RIGP["TurnFront"], P)
g = Geo()
disc = []
for x in (.336, .440, .552):                                     # a projector: black barrel, bright ring, cone, glass ball
    c = S.CI["F1"] + (x - .268) / (.470 - .268) * 3 if x < .47 else S.CI["F2"] + (x - .470) / (.655 - .470) * 3
    y, z = pt(R_LB, c).y + .021, .6005
    g.lathe([(-.030, .0385), (.0030, .0385), (.0050, .0345), (-.006, .0320)], ["LampBlack", "LampSilver", "LampBlack"], (x, y, z), (0, -1, 0), 22)
    g.dome((x, y + .006, z), (0, -1, 0), .0322, .0125, "LampLens", 22, 3)
    disc.append((x, y - .0125, z))
H.geo(g)
g = Geo()
for c in disc:
    g.dome((c[0], c[1] + .0155, c[2]), (0, -1, 0), .0322, .0125, "LampShell", 22, 3)      # 3 mm before the glass ball
RIGP["Headlight"] = Part().geo(g)
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))
x = S.outline(S.s_y(-.885))[0]                                   # the side repeater's lit shell, 3 mm out of it all round
g = Geo()
g.rbox((x - .001, -.9165, .6225), (x + .0092, -.8555, .6515), "LampShell", .004, 1)
RIGP["TurnSide"] = Part().geo(g)
rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

# mirrors
g = Geo()
x0, x1, y0, y1, z0, z1 = .830, 1.010, -.485, -.375, .868, .972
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
g.bar((.758, -.505, .888), (x0 + .03, -.440, .900), .070, .036, "CarPaint", (0, 0, 1), .012)
cp.side_pair(g, "body_panel_mirror", body)

# small parts on the body
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.52, -.700), (.18, -.755), blade=.50)
cp.wiper(d, SG, (-.06, -.800), (-.40, -.730), blade=.46)
for s in (1, -1):
    x = S.outline(S.s_y(-.885))[0]
    lo, hi = sorted((s * (x - .006), s * (x + .0062)))            # the side repeater
    d.rbox((lo, -.914, .6250), (hi, -.858, .6490), "LensAmber", .004, 1)
cp.exhaust_tip(d, (.430, 2.190, .262), r=.036, length=.20, N=10)
d.rbox((.230, 1.690, .185), (.600, 2.000, .325), "Exhaust", .045, 1)
Part().geo(d).build("body_details", body)

# ---- cabin ----------------------------------------------------------------------------------------------------------------
it = Geo()
ZFL = .215
it.poly([(-.70, -.775, ZFL), (.70, -.775, ZFL), (.70, .785, ZFL), (.506, .785, ZFL), (.506, 1.10, ZFL), (-.506, 1.10, ZFL), (-.506, .785, ZFL), (-.70, .785, ZFL)], "Interior", (0, 0, 1))
for s in (1, -1):
    it.grid([[(s * .700, y, ZFL) for y in (-.775, -.72)], [(s * .735, y, .84) for y in (-.775, -.72)]], "Interior", (-s, 0, 0))
    it.grid([[(s * .700, y, ZFL) for y in (-.72, 0, .52)], [(s * .742, y, .325) for y in (-.72, 0, .52)]], "Interior", (-s, 0, 0))
    low_ = [(.700, .50), (.700, .785), (.506, .785), (.506, 1.10)]
    it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .715) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
    it.poly([(s * .506, .785, .715), (s * .742, .785, .715), (s * .742, 1.10, .715), (s * .506, 1.10, .715)], "Interior", (0, 0, 1))
    it.grid([[(s * .742, y, .715) for y in (.50, .80, 1.10)], [(s * .742, y, z) for y, z in ((.53, .878), (.80, .884), (1.10, .888))]], "Interior", (-s, 0, 0))
    it.poly([(s * .700, .50, .700), (s * .700, .785, .715), (s * .742, .785, .715), (s * .742, .50, .715)], "Interior", (0, 0, 1))
    it.rbox((s * .730, -.70, .300), (s * .790, .33, .322), "Trim", .006, 1)                                          # sill plate
it.poly([(-.506, 1.10, ZFL), (.506, 1.10, ZFL), (.506, 1.10, .715), (-.506, 1.10, .715)], "Interior", (0, -1, 0))
it.poly([(-.742, 1.10, .715), (.742, 1.10, .715), (.742, 1.10, .888), (-.742, 1.10, .888)], "Interior", (0, -1, 0))
it.poly([(-.735, 1.10, .888), (.735, 1.10, .888), (.70, 1.34, .890), (.45, 1.47, .895), (-.45, 1.47, .895), (-.70, 1.34, .890)], "Interior", (0, 0, 1))
cp.dashboard(it, -.765, -.42, .858, .70, .46, cluster_x=.35)
cp.steering_wheel(it, (.35, -.285, .785), tilt=20.0, r=.175, spokes=3, column=.20)
for s in (1, -1):
    cp.seat(it, s * .35, -.10, .42, w=.49, cushion=.47, back_h=.58, recline=17.0, bolster=.05)
cp.seat(it, 0.0, .66, .42, w=.98, cushion=.38, back_h=.42, recline=24.0, bench=True)
it.rbox((-.085, -.50, ZFL), (.085, .42, .405), "Dash", .03)
cp.gear_lever(it, 0.0, -.16, .405, h=.12)
cp.rearview_mirror(it, (0.0, -.165, 1.180))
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
for ax0, ax1 in ((-2.06, AXF - RA), (AXF + RA, AXR - RA), (AXR + RA, 1.70)):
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
u_.tube([(.430, 1.98, .262), (.430, 2.06, .262)], .030, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: the seven-spoke alloy ---------------------------------------------------------------------------------------
WW, RIM = .205, .203
af = cw.flange_a(WW)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.007), valve=False,
             disc=dict(r=.140, a=af - .078, th=.022), caliper=dict(mat="Caliper"),
             face=[dict(kind="spokes", n=7, r0=.040, r1=RIM - .006, a0=af - .046, a1=af - .012, w0=.040, w1=.046, th=.026, mat="Rim", side_mat="RimShade", curve=.5),
                   dict(kind="ring", prof=[(af - .068, 0.0), (af - .068, .062), (af - .040, .062), (af - .040, 0.0)], mat="Rim", N=14),
                   dict(kind="cap", r=.030, a=af - .040, h=.008, mat="RimShade", shape="flat"),
                   dict(kind="lugs", n=4, r=.047, a=af - .042, mat="RimDark", size=.008, h=.010, phase=45.0)])
cw.add_wheels(root, wheel, wheel, .7325, .730, AXF, AXR)

cp.finish(root, rig, NAME, None, panels=cp.PANELS)


def decimate(ob, ratio):
    d = ob.modifiers.new("d", 'DECIMATE')
    d.ratio = ratio
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier="d")


def to_atlas(ob):
    """What the shared helpers built, over to the game's materials; tyres get their tread and wall."""
    me = ob.data
    names = [m.name for m in me.materials]
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv = me.uv_layers[0].data
    final = [KEEP.get(n, "Trim_Atlas") for n in names]
    slots = list(dict.fromkeys(final))
    pick = [(slots.index(final[p.material_index]), names[p.material_index], final[p.material_index]) for p in me.polygons]
    for p, (_i, n, f) in zip(me.polygons, pick):
        if f == "Trim_Atlas" or f == "BrakeDisc":
            at = swatch(n)
            for li in p.loop_indices:
                uv[li].uv = at
        elif f == "Tire":
            co = [me.vertices[me.loops[li].vertex_index].co for li in p.loop_indices]
            an = [math.atan2(c.z, c.y) / (2 * math.pi) for c in co]
            an = [a + (1 if a < max(an) - .5 else 0) for a in an]
            rr = [math.hypot(c.y, c.z) for c in co]
            tread = min(rr) > WR * .955
            for li, c, a_, r_ in zip(p.loop_indices, co, an, rr):
                t = (c.x / (WW * .8) + .5) if tread else (r_ - RIM) / (WR - RIM)
                u_v = ATLAS.uv("tread" if tread else "wall", 0, max(0.0, min(1.0, t)))
                uv[li].uv = (a_ * 2, u_v[1])
    me.materials.clear()
    for n in slots:
        me.materials.append(cp.M[n])
    for p, (i, _n, _f) in zip(me.polygons, pick):
        p.material_index = i


done = {ob.name for ob, _n in Part.made}
for o in [o for o in root.children_recursive if o.type == 'MESH' and o.name not in done]:
    if o.name == "body_interior":
        decimate(o, .55)
    to_atlas(o)
Part.shade()
for o in [o for o in root.children_recursive if o.type == 'MESH' and o.data.uv_layers]:
    uv_ = o.data.uv_layers.active.data
    for p in o.data.polygons:
        if o.data.materials and o.data.materials[p.material_index].name == "CarPaint":
            for li in p.loop_indices:
                uv_[li].uv = (0.0, 0.0)
PNG = os.path.join(os.path.dirname(os.path.abspath(OUT or __file__)), NAME + ".png")
img = ATLAS.save(PNG)
for n in ("Trim_Atlas", "Tire"):
    m = cp.M[n]
    m.use_nodes = True
    t = m.node_tree.nodes.new("ShaderNodeTexImage")
    t.image = img
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (1, 1, 1, 1)
    b.inputs["Metallic"].default_value = 0
    m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
for m in bpy.data.materials:
    m.use_backface_culling = True
inner = total = 0
draws = 0
for o in root.children_recursive:
    if o.type == 'MESH':
        n = sum(len(p.vertices) - 2 for p in o.data.polygons)
        total += n
        draws += len(o.data.materials)
        if o.name.startswith("body_inner"):
            inner += n
        print("MESH %-32s tris %5d  %s" % (o.name, n, [m.name for m in o.data.materials]))
print("GAME total %d tris, %d of them hidden until a part comes off; materials %s; sub-meshes %d" % (
    total, inner, sorted({m.name for o in root.children_recursive if o.type == 'MESH' for m in o.data.materials}), draws))


# ---- far models: the same skin in one piece, without gaps or anything behind it, and plain wheels --------------------------
def far_mat(z, fi):
    _v, t, r_, c, _s = F[fi]
    if z.startswith(("glass", "doorglass", "quarter")):
        return "GlassFar"
    if z.startswith("headlamp"):
        return "LensAmberDeep" if c >= CI["SE"] else "LensDeep"
    if z.startswith("taillamp"):
        return ("LensRed" if r_ < R_LB + 2 else "LensSmoke" if c >= CI["R2"] else "LensAmberDeep")
    if fi in hole:
        return "LensAmberDeep" if fi in up_turn else "GrilleDark"
    if z == "grille":
        return "Trim" if r_ == R_LB + 1 else "CarPaint"
    return paint(fi)


def far(level, ratio, N):
    """s13-coupe_LOD<level>: body and four wheel nodes."""
    top_ = cp.empty("%s_LOD%d" % (NAME, level))
    P = Part()
    ix = [P.vert(p) for p in V]
    for z, fis in ZONES.items():
        for fi in fis:
            P.face([ix[v] for v in F[fi][0]], far_mat(z, fi))
    P = P.coarse(ratio)
    for ax in (AXF, AXR):                                        # the wheel wells' dark, the floor
        for s_ in (1, -1):
            q = [(s_ * .60, ax + RA * 1.02 * math.cos(a), ZC + RA * 1.02 * math.sin(a)) for a in np.linspace(-.3, math.pi + .3, 7)]
            vs = [P.vert(p) for p in q]
            P.face(vs if s_ < 0 else vs[::-1], "Underbody", None, False)
    P.face([P.vert(p) for p in ((-.70, -2.0, .25), (-.70, 2.0, .25), (.70, 2.0, .25), (.70, -2.0, .25))], "Underbody", None, False)
    n = sum(len(f) - 2 for f in P.f)
    P.build("body_LOD%d" % level, top_)
    for nm, sx, ax in (("front-left", 1, AXF), ("front-right", -1, AXF), ("back-left", 1, AXR), ("back-right", -1, AXR)):
        g = Geo()
        w = WW / 2
        g.lathe([(w * .55, 0.0), (w * .55, RIM * .30), (w * .62, RIM * .97), (w, RIM * 1.08), (w, WR * .95), (w * .75, WR), (-w * .75, WR), (-w, WR * .95)][::-1],
                ["Tire", "Tire", "Tire", "Tire", "Tire", "Rim", "RimShade"], (0, 0, 0), (1, 0, 0), N)
        Q = Part().geo(g)
        Q.mat = ["TireFar" if m == "Tire" else "RimFar" if m == "Rim" else "RimDark2" if m == "RimShade" else m for m in Q.mat]
        if sx < 0:
            Q = fit.mirror(Part, Q)
        n += sum(len(f) - 2 for f in Q.f)
        ob = Q.build("wheel-%s_LOD%d" % (nm, level), top_)
        ob.location = (sx * .732, ax, WR)
    print("FAR LOD%d %d tris" % (level, n))
    return top_


for n_, like in (("GlassFar", (.030, .040, .050)), ("TireFar", (.018, .018, .019)), ("RimFar", (.50, .52, .54)), ("RimDark2", (.16, .17, .18))):
    cp.mat(n_, like, 0.0, 0.6)
LODS = [far(1, .62, 16), far(2, .17, 10)]
Part.made = [(o, N_) for o, N_ in Part.made if "_LOD" in o.name]
for top_ in LODS:
    for o in [top_] + list(top_.children):
        o.hide_render = True
        o.hide_set(True)
img.pixels.foreach_set(np.dstack([__import__("s13_atlas").srgb(ATLAS.px), np.ones(ATLAS.px.shape[:2])]).astype(np.float32).ravel())
img.save()
for m in list(bpy.data.materials):
    if not m.users:
        bpy.data.materials.remove(m)
bpy.ops.file.pack_all()
cp.save(OUT)
