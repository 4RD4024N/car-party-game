"""
Building a game-ready car on one structured grid of quads. Nothing in here belongs to a particular car.

A car is three files (the S13 coupe is the worked example):
  <car>_shell.py       its measurements: the plan outline, the grid's columns and rows, and the patches they make
  gen_<car>.py         its zones (which cells are which panel), lamps, insides, wheels
  gen_<car>_parts.py   its tuning parts (cartuning.py)
and shares this kit:
  Spline, Mono, Outline        the curves a shell is drawn with
  Skin                         the whole outer skin: points, cells, normals; cuts panels, openings, windows and lamps out of it
  Part                         one mesh being gathered; Part.atlas says which texture its plain colours go to
  sheet, picture, thin         the insides
  materials, finish, save      the game's materials, the checks, the texture, the .blend

What a shell module must offer (names as in s13_shell.py):
  CI, RI                       {name: dense column / row}; NC, NR how many
  outline(s)                   (x, y, outward nx, ny) of the plan at arc length s
  col_s(c, z)                  the arc length of column c at height z
Axes: Z up, nose -Y, the car's left +X, metres, ground at 0.
"""
import bpy, bmesh, contextlib, math, os
import numpy as np
from mathutils import Vector
import carparts as cp
import carfit

Geo = cp.Geo
# what keeps a material of its own; everything else that is opaque goes into Trim_Atlas
KEEP = {"CarPaint": "CarPaint", "Glass": "Glass", "GlassLamp": "GlassLamp", "GlassTail": "GlassTail", "Tire": "Tire", "Rim": "Rim", "RimShade": "RimShade", "RimDark": "RimShade", "BrakeDisc": "BrakeDisc", "LampDark": "LampDark", "LampMesh": "LampMesh"}


# ---- curves ---------------------------------------------------------------------------------------------------------------
def sm(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


class Spline:
    """Natural cubic through (x, y...) points (x rising)."""

    def __init__(self, x, y):
        self.x = np.array(x, float)
        y = np.array(y, float)
        self.y = y if y.ndim > 1 else y[:, None]
        n = len(self.x)
        h = np.diff(self.x)
        A = np.eye(n)
        r = np.zeros_like(self.y)
        for i in range(1, n - 1):
            A[i, i - 1], A[i, i], A[i, i + 1] = h[i - 1], 2 * (h[i - 1] + h[i]), h[i]
            r[i] = 6 * ((self.y[i + 1] - self.y[i]) / h[i] - (self.y[i] - self.y[i - 1]) / h[i - 1])
        self.m = np.linalg.solve(A, r)
        self.h = h

    def __call__(self, t):
        i = int(np.clip(np.searchsorted(self.x, t) - 1, 0, len(self.h) - 1))
        h = self.h[i]
        a, b = (self.x[i + 1] - t) / h, (t - self.x[i]) / h
        v = a * self.y[i] + b * self.y[i + 1] + ((a ** 3 - a) * self.m[i] + (b ** 3 - b) * self.m[i + 1]) * h * h / 6
        return v if len(v) > 1 else float(v[0])


class Mono:
    """Monotone cubic (no overshoot) through (x, y) points."""

    def __init__(self, pts):
        self.x = [p[0] for p in pts]
        self.y = [p[1] for p in pts]
        n = len(pts)
        d = [(self.y[i + 1] - self.y[i]) / (self.x[i + 1] - self.x[i]) for i in range(n - 1)]
        m = [d[0]] + [0.0 if d[i - 1] * d[i] <= 0 else 2 * d[i - 1] * d[i] / (d[i - 1] + d[i]) for i in range(1, n - 1)] + [d[-1]]
        self.m = m

    def __call__(self, t):
        x, y, m = self.x, self.y, self.m
        t = max(x[0], min(x[-1], t))
        i = 0
        while i < len(x) - 2 and t > x[i + 1]:
            i += 1
        h = x[i + 1] - x[i]
        s = (t - x[i]) / h
        return ((1 + 2 * s) * (1 - s) ** 2 * y[i] + s * (1 - s) ** 2 * h * m[i] + s * s * (3 - 2 * s) * y[i + 1] + s * s * (s - 1) * h * m[i + 1])


def fair(lines, fixed=(), keep=.02, axes=(0, 1, 2)):
    """Takes the ripples out of a surface given as a net: lines = [[Vector, ...]] run along and across it and share their points (the same
    objects); the points are moved in place. What is made small is how the curvature changes along the lines (so domes and hollows stay,
    bumps go), against 'keep' times the way each point is moved; 'fixed': points that stay; axes=(2,) moves heights only,
    so part lines keep their place in plan. Returns the longest way moved.
    A line that begins at x 0 is taken to run on mirrored across the car."""
    ix, P = {}, []
    for ln in lines:
        for p in ln:
            if id(p) not in ix:
                ix[id(p)] = len(P)
                P.append(p)
    n = len(P)
    stay = {ix[id(p)] for p in fixed if id(p) in ix}
    A = [np.zeros((n, n)), np.zeros((n, n))]                     # x turns over at the middle, y and z do not
    for ln in lines:
        q = [(ix[id(p)], 1, p) for p in ln]
        if abs(ln[0].x) < 1e-6 and len(ln) > 3 and abs(ln[1].x) > 1e-4:
            q = [(ix[id(p)], -1, Vector((-p.x, p.y, p.z))) for p in (ln[2], ln[1])] + q
        s = [0.0]
        for a, b in zip(q, q[1:]):
            s.append(s[-1] + (b[2] - a[2]).length)
        for k in range(len(q) - 3):
            t = s[k:k + 4]
            if min(b - a for a, b in zip(t, t[1:])) < 1e-4:
                continue
            h = (t[3] - t[0]) / 3
            c = [6 * h ** 3 / math.prod(t[i] - t[j] for j in range(4) if j != i) for i in range(4)]
            for m, flip in ((A[0], True), (A[1], False)):
                for i in range(4):
                    for j in range(4):
                        m[q[k + i][0], q[k + j][0]] += c[i] * c[j] * (q[k + i][1] * q[k + j][1] if flip else 1)
    X = np.array([tuple(p) for p in P])
    free = [i for i in range(n) if i not in stay]
    new = X.copy()
    for d in axes:
        m = A[0 if d == 0 else 1]
        r = -m[np.ix_(free, range(n))] @ X[:, d]
        new[free, d] += np.linalg.solve(m[np.ix_(free, free)] + keep * np.eye(len(free)), r)
    far = float(np.linalg.norm(new - X, axis=1).max())
    for p, v in zip(P, new):
        p.x, p.y, p.z = v
    return far


class Outline:
    """The car seen from above as one curve from the nose's middle round the left side to the tail's: pts (x, y)."""

    def __init__(self, pts, nose=.80, tail=.78, side=(.75, .70)):
        """nose, tail: how far from each end s_nose / s_tail look; side: what s_y leaves out at each end."""
        s = [0.0]
        for a, b in zip(pts, pts[1:]):
            s.append(s[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
        self.sp, self.max = Spline(s, pts), s[-1]
        self.S = np.linspace(0, self.max, 3001)
        self.P = np.array([self.sp(a) for a in self.S])
        self.nose, self.tail, self.side = nose, tail, side

    def at(self, s):
        """(x, y, outward nx, ny) at arc length s."""
        p = self.sp(s)
        e = 1e-3
        q0, q1 = self.sp(max(0, s - e)), self.sp(min(self.max, s + e))
        t = q1 - q0
        t = t / np.linalg.norm(t)
        if s < 1e-6 or s > self.max - 1e-6:
            t = np.array([1.0, 0.0]) if s < 1 else np.array([-1.0, 0.0])
        return p[0], p[1], t[1], -t[0]

    def s_y(self, y):
        """Arc length along the side at y."""
        k = (self.S > self.side[0]) & (self.S < self.max - self.side[1])
        return float(np.interp(y, self.P[k, 1], self.S[k]))

    def s_nose(self, x):
        k = self.S < self.nose
        return float(np.interp(x, self.P[k, 0], self.S[k]))

    def s_tail(self, x):
        k = self.S > self.max - self.tail
        return float(np.interp(-x, -self.P[k, 0], self.S[k]))


# ---- parts ----------------------------------------------------------------------------------------------------------------
class Part:
    """A mesh being gathered: skin faces with the skin's normals, walls, and shapes made with carparts.Geo."""
    made = []
    atlas = None                                                 # the car's Atlas; None: a car with plain materials, whose names stay

    @staticmethod
    def swatch(m):
        c = cp.M[m].diffuse_color
        return Part.atlas.swatch(m, (c[0], c[1], c[2]))

    @staticmethod
    def game(m, drawn=False):
        """The material a face ends up in."""
        if Part.atlas is None or m == "LampMesh":
            return m
        return "Trim_Atlas" if drawn else KEEP.get(m, "Trim_Atlas")

    def __init__(self):
        self.v, self.f, self.n, self.mat, self.smooth, self.tex = [], [], [], [], [], []
        self.keep_uv = []                                        # of(): the UVs the faces came with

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
        final = [Part.game(m, t) for m, t in zip(self.mat, self.tex)]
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
                elif p.index < len(self.keep_uv) and self.keep_uv[p.index]:
                    l.data[li].uv = self.keep_uv[p.index][k]
                elif f == "Trim_Atlas" and Part.atlas:
                    l.data[li].uv = Part.swatch(m)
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
    def of(ob):
        """A finished object's mesh as a part again, to be changed and built under the same name."""
        me, P = ob.data, Part()
        cn = [Vector(c.vector) for c in me.corner_normals]
        uv = me.uv_layers.active.data if me.uv_layers else None
        P.v = [v.co.copy() for v in me.vertices]
        for p in me.polygons:
            P.face(list(p.vertices), me.materials[p.material_index].name, [cn[i] for i in p.loop_indices], p.use_smooth)
            P.keep_uv.append([tuple(uv[i].uv) for i in p.loop_indices] if uv else None)
        return P

    def bend(self, move):
        """Moves the points: move(point) -> the new point, or None to leave it. What is not moved keeps its shading exactly."""
        def normals():
            me = bpy.data.meshes.new("b")
            me.from_pydata([tuple(p) for p in self.v], [], self.f)
            for p, s in zip(me.polygons, self.smooth):
                p.use_smooth = s
            out = [[Vector(me.corner_normals[i].vector) for i in p.loop_indices] for p in me.polygons]
            bpy.data.meshes.remove(me)
            return out
        a = normals()
        for i, p in enumerate(self.v):
            q = move(p.copy())
            if q is not None:
                self.v[i] = q
        b = normals()
        self.n = [n and [(q + y - x).normalized() for q, x, y in zip(n, i, j)] for n, i, j in zip(self.n, a, b)]
        return self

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


# ---- the skin -------------------------------------------------------------------------------------------------------------
class Skin:
    """The whole outer skin, both sides. add() the patches, sharpen() the creases, close(); then zones and panels.
    V points, F cells (vertex indices, patch, row, column, +1 left / -1 right), CN {(cell, vertex): normal}, zones {name: [cell]}."""

    def __init__(self, shell):
        self.shell = shell
        self.V, self.F, self.EF, self._ix = [], [], {}, {}
        self.sharp, self.zones, self._holes = set(), {}, set()

    def vid(self, p):
        k = (round(p[0], 5), round(p[1], 5), round(p[2], 5))
        if k not in self._ix:
            self._ix[k] = len(self.V)
            self.V.append(Vector(p))
        return self._ix[k]

    def add(self, A, tag, c0=0):
        """A patch: rows of points on the left side (None: no cell there); c0: its first column's number."""
        for r in range(len(A) - 1):
            for c in range(len(A[0]) - 1):
                q = (A[r][c], A[r][c + 1], A[r + 1][c + 1], A[r + 1][c])
                if any(p is None for p in q):
                    continue
                for sx in (1, -1):
                    v = [self.vid((sx * p.x, p.y, p.z)) for p in q]
                    v = [a for i, a in enumerate(v) if a != v[i - 1]]
                    if len(v) < 3:
                        continue
                    if sx < 0:                    # rows and columns run so that the left side looks outward as it is
                        v.reverse()
                    self.F.append((v, tag, r, c + c0, sx))

    def sharpen(self, pts):
        """The mesh edges along a run of grid points, both sides, are creases."""
        for p, q in zip(pts, pts[1:]):
            if p is None or q is None:
                continue
            for sx in (1, -1):
                a, b = self.vid((sx * p.x, p.y, p.z)), self.vid((sx * q.x, q.y, q.z))
                self.sharp.add((min(a, b), max(a, b)))

    def close(self, zone):
        """All patches are in. zone(cell) -> the panel it belongs to."""
        for fi, f in enumerate(self.F):
            for a, b in zip(f[0], f[0][1:] + f[0][:1]):
                self.EF.setdefault((min(a, b), max(a, b)), []).append(fi)
        bad = [e for e, fs in self.EF.items() if len(fs) > 2]
        print("SKIN verts %d faces %d (%d quads, %d triangles), edges with over two faces %d" % (
            len(self.V), len(self.F), sum(len(f[0]) == 4 for f in self.F), sum(len(f[0]) == 3 for f in self.F), len(bad)))
        self.CN, self.FN = self.normals(self.V, self.sharp)
        for fi, f in enumerate(self.F):
            self.zones.setdefault(zone(f), []).append(fi)
        print("ZONES", {k: len(v) for k, v in sorted(self.zones.items())})

    def normals(self, V, sharp):
        """The skin's shading: {(cell, vertex): normal}, [cell normal]."""
        me = bpy.data.meshes.new("skin")
        me.from_pydata([tuple(p) for p in V], [], [f[0] for f in self.F])
        for p in me.polygons:
            p.use_smooth = True
        for e in me.edges:
            if (min(e.vertices), max(e.vertices)) in sharp:
                e.use_edge_sharp = True
        me.update()
        cn = [Vector(c.vector) for c in me.corner_normals]
        CN = {(p.index, me.loops[li].vertex_index): cn[li] for p in me.polygons for li in p.loop_indices}
        FN = [Vector(p.normal) for p in me.polygons]
        bpy.data.meshes.remove(me)
        return CN, FN

    def cell(self, fi):
        return self.F[fi][2], self.F[fi][3]

    def left(self, cells):
        return [fi for fi in cells if self.F[fi][4] > 0]

    @contextlib.contextmanager
    def holes(self, cells):
        """While a panel with openings is cut: no gap is left along these cells."""
        keep, self._holes = self._holes, set(cells)
        try:
            yield
        finally:
            self._holes = keep

    def shrink(self, sel, gap, only_shared=True):
        """{vertex: (new place, mean normal, inward direction)} of a set of cells with its border drawn in, and that border."""
        holes = self._holes
        if not holes or set(sel) & holes or not only_shared:
            return self._shrink(sel, gap, only_shared)
        saved = {}
        for fi in set(sel):
            vs = self.F[fi][0]
            for a, b in zip(vs, vs[1:] + vs[:1]):
                e = (min(a, b), max(a, b))
                fs = self.EF[e]
                if len(fs) == 2 and any(g in holes for g in fs):
                    saved[e] = fs
                    self.EF[e] = [fi]
        r = self._shrink(sel, gap, only_shared)
        self.EF.update(saved)
        return r

    def _shrink(self, sel, gap, only_shared=True):
        """{vertex: (new place, mean normal, inward direction)} of a set of skin faces, its border drawn in by 'gap' (where another part lies
        beyond; a free edge such as a wheel arch stays)."""
        sel = set(sel)
        vn, dirs, bnd = {}, {}, []
        for fi in sel:
            for v in self.F[fi][0]:
                vn[v] = vn.get(v, Vector()) + self.CN[(fi, v)]
        for fi in sel:
            vs = self.F[fi][0]
            c = sum((self.V[v] for v in vs), Vector()) / len(vs)
            for a, b in zip(vs, vs[1:] + vs[:1]):
                fs = self.EF[(min(a, b), max(a, b))]
                if sum(g in sel for g in fs) == 1:
                    shared = len(fs) > 1
                    bnd.append((a, b, fi, shared))
                    if shared or not only_shared:
                        e = (self.V[b] - self.V[a]).normalized()
                        d = self.FN[fi].cross(e)
                        if d.dot(c - self.V[a]) < 0:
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
                out[v] = (self.V[v] + mv * gap, n, mv)
            else:
                out[v] = (self.V[v].copy(), n, Vector())
        return out, bnd

    def skin_part(self, part, sel, mat, gap=0.0036, depth=0.014, flange=0.0, back=None, back_at=0.012, lift=0.0, wall_mat=None, skip_back=None, back_to=None, coarse=0.16):
        """Puts skin faces into a part: the faces, their border turned in by 'depth', a 'flange' under the neighbour, a back."""
        pos, bnd = self.shrink(sel, gap)
        ix = {v: part.vert(p + n * lift) for v, (p, n, _d) in pos.items()}
        m_of = mat if callable(mat) else (lambda fi: mat)
        for fi in sel:
            vs = self.F[fi][0]
            part.face([ix[v] for v in vs], m_of(fi), [self.CN[(fi, v)] for v in vs])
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
                vs = self.F[fi][0]
                to = back_to(fi) if back_to else own
                for v in vs:
                    if (v, id(to)) not in ib:
                        p, n, d = pos[v]
                        ib[(v, id(to))] = to.vert(p - n * back_at)
                to.face([ib[(v, id(to))] for v in reversed(vs)], back(fi) if callable(back) else back)
            carfit.absorb(part, own.coarse(coarse))
        return pos

    def panel(self, sel, mat, **kw):
        """A panel of its own, with the dark hollow seen from behind."""
        P = Part()
        kw.setdefault("back", "PanelCavity")
        self.skin_part(P, sel, mat, **kw)
        return P

    def recess(self, part, sel, depth, floor, wall, push=None, inset=0.0, behind=None, tile=None):
        """An opening in the skin: walls in from its border and a floor. push: the way in (else along the normals).
        behind: the material of its outside, for a part that comes off and is seen from the back."""
        first = len(part.f)
        if tile:                                                     # tile: the atlas' picture on the floor, across the whole opening
            rr, cc = [self.F[fi][2] for fi in sel], [self.F[fi][3] for fi in sel]
            r0, r1, c1 = min(rr), max(rr) + 1, max(cc) + 1

            def place(fi, k):
                if callable(tile):                                   # a place by itself: tile(point) -> uv
                    return tile(self.V[self.F[fi][0][k if self.F[fi][4] > 0 else 3 - k]])
                r_, c_, sx = self.F[fi][2] + (k > 1), self.F[fi][3] + (k in (1, 2)), self.F[fi][4]
                return Part.atlas.uv(tile, .5 + .5 * sx * c_ / c1, (r_ - r0) / (r1 - r0))
        pos, bnd = self.shrink(sel, inset, only_shared=False)
        go = (lambda n: push * depth) if push is not None else (lambda n: -n * depth)
        if inset:
            rim, inn = {}, {}
            for a, b, fi, _s in bnd:
                for v in (a, b):
                    if v not in rim:
                        rim[v], inn[v] = part.vert(self.V[v]), part.vert(pos[v][0])
                part.face([rim[a], rim[b], inn[b], inn[a]], wall, [self.CN[(fi, a)], self.CN[(fi, b)], self.CN[(fi, b)], self.CN[(fi, a)]])
        ix = {v: part.vert(p + go(n)) for v, (p, n, _d) in pos.items()}
        for fi in sel:
            vs = self.F[fi][0]
            order = [0, 1, 2, 3] if self.F[fi][4] > 0 else [3, 2, 1, 0]
            part.face([ix[v] for v in vs], floor(fi) if callable(floor) else floor, [self.CN[(fi, v)] for v in vs], True, [place(fi, k) for k in order] if tile else None)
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

    # ---- units seated in the skin: windows and lamps (carfit.Seat)
    def along(self, v, fi):
        """A ring cell's corner laid flat: along the car's outline, and height (left side)."""
        _vs, _t, r, c, _s = self.F[fi]
        k = self.F[fi][0].index(v)
        r, c = r + (k > 1), c + (k in (1, 2))
        return self.shell.col_s(c, self.V[v].z), self.V[v].z

    def on_plane(self, U, W):
        U, W = Vector(U), Vector(W).normalized()
        return lambda v, fi: (self.V[v].dot(U), self.V[v].dot(W))

    def seat(self, cells, flat):
        return carfit.Seat(self.V, self.F, self.EF, self.CN, cells, flat)

    def window(self, zone_, frame, pane_, flat, d, radii, mat, width, height, band=0.0, turn=24.0, n=20, rows=8):
        """A window: the opening and its seal into 'frame', the pane (with a black printed band) into 'pane_'."""
        st = self.seat(zone_, flat)
        L, tags = st.rounded(d, radii, turn)
        st.opening(frame, L, tags, mat, inside="Interior")
        st.bead(frame, L, width, height)
        if band:
            st.ring(frame, [(st.inset(L, width - .002), -.0012), (st.inset(L, width + band), -.0010)], "Trim")
        st.ladder(pane_, st.inset(L, width - .005 + band), n, rows, "Glass", lambda q, e, x, f: -.0016, exact=True)
        return st

    def lamp_unit(self, H, L_, cells, radii, go, depth, floor, flutes, lens, lean=0.0, split=None, exact=False):
        """One unit into the housing H and the lens L_: plate round it, seal, fluted housing, crowned lens."""
        st = self.seat(cells, self.along)
        L, tags = st.rounded(.0022, radii)
        st.opening(H, L, tags, "Trim", depth=.010, level=-.0022)
        st.bead(H, L, .0042, .0026, "Trim", sink=.004)
        N = st.inset(L, .0036)
        st.wall(H, L, go, [(.0040, .002), (.0120, depth)], "LampBezel")
        M = st.inset(L, .0115)
        st.ladder(H, M, flutes, [0, .5, 1], floor, lambda q, e, x, f: depth + .006 * math.sin(math.pi * f), go=go, close=False, uv=lambda a, f: Part.atlas.uv(floor, a, f))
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
        args = dict(lean=lean, stops=(cut - .0013, cut + .0013), exact=exact)
        st.ladder(L_, N, 7, [0, .12, .88, 1], lens, level, keep=lambda x, f: x < cut - .0013, **args)
        rib = level
        st.ladder(H, N, 7, [0, .12, .88, 1], "amber", level, keep=lambda x, f: x > cut + .0013, uv=lambda a, f: Part.atlas.uv("amber", a, f), **args)
        st.ladder(H, N, 7, [0, .12, .88, 1], "LampBlack", level, keep=lambda x, f: abs(x - cut) < .0013, **args)
        return st, N, rib, (cut, args)


def glow(level):
    """A lamp's lit shell: the lens' own net 3 mm out, so no facet of the lens comes through it; its border stays under the seal."""
    return lambda q, e, x, f: level(q, e, x, f, .0030 * sm(e / .006))


# ---- insides: plain shapes, the detail drawn in the atlas -----------------------------------------------------------------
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


def picture(part, tile, quad, mirror=False):
    """A flat picture from the atlas: quad = its corners (low start, low end, high end, high start)."""
    st = [(0, 0), (1, 0), (1, 1), (0, 1)]
    if mirror:
        st = [(1, 0), (0, 0), (0, 1), (1, 1)]
    part.face([part.vert(p) for p in quad], "Trim", None, False, [Part.atlas.uv(tile, *q) for q in st])


def thin(cols, n):
    """About n of the columns, first and last kept."""
    cols = list(cols)
    return [cols[round(i * (len(cols) - 1) / (n - 1))] for i in range(n)]


# ---- materials, and the way out -------------------------------------------------------------------------------------------
def materials(atlas, **own):
    """The game's material names. own: colours of this car, Name=((r, g, b), metal, rough); they end up as squares of the atlas."""
    cp.materials(CarPaint=((0.80, 0.80, 0.80), 0.60, 0.20), **own)
    cp.mat("Trim_Atlas", (1.0, 1.0, 1.0), 0.0, 0.62)
    # the body's dark insides (gaps, wheel wells): "Lamp" in its name keeps the game's Car Trim off it, whose sky rim whitens what is seen edge on
    cp.mat("LampDark", (.006, .006, .007), 0.0, 0.95)
    # the mesh in an opening: the atlas with its holes cut out (RealCarPostprocessor turns alpha clipping on by this name)
    cp.mat("LampMesh", (.10, .10, .10), 0.0, 0.60)
    Part.atlas = atlas
    Part.made = []


def decimate(ob, ratio):
    d = ob.modifiers.new("d", 'DECIMATE')
    d.ratio = ratio
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier="d")


def to_atlas(ob, wheel, dial=None):
    """What the shared helpers built, over to the game's materials; tyres get their tread and wall.
    wheel: (tyre radius, width, rim radius); dial: (x between the two dials of cp.dashboard, their height)."""
    WR, WW, RIM = wheel
    me = ob.data
    names = [m.name for m in me.materials]
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv = me.uv_layers[0].data
    final = [KEEP.get(n, "Trim_Atlas") for n in names]
    slots = list(dict.fromkeys(final))
    pick = [(slots.index(final[p.material_index]), names[p.material_index], final[p.material_index]) for p in me.polygons]
    for p, (_i, n, f) in zip(me.polygons, pick):
        co = [me.vertices[me.loops[li].vertex_index].co for li in p.loop_indices]
        if f == "BrakeDisc":                                     # an eighth of the picture's two per eighth of a turn
            an = [math.atan2(c.z, c.y) / (2 * math.pi) for c in co]
            an = [a + (1 if a < max(an) - .5 else 0) for a in an]
            base = math.floor(min(an) * 8) / 8
            for li, a_, c in zip(p.loop_indices, an, co):
                uv[li].uv = Part.atlas.uv("disc", min(1, (a_ - base) * 4), max(0, min(1, (math.hypot(c.y, c.z) - .055) / .085)))
        elif f == "Trim_Atlas" and n == "LensWhite" and ob.name == "body_interior" and dial:                       # the two dials
            left_ = sum(c.x for c in co) / len(co) > dial[0]
            for li, c in zip(p.loop_indices, co):
                s_, t_ = .5 - (c.x - dial[0] - (.075 if left_ else -.075)) / .0935, .5 + (c.z - dial[1]) / .0905
                uv[li].uv = Part.atlas.uv("speedo" if left_ else "tacho", max(0, min(1, s_)), max(0, min(1, t_)))
        elif f == "Trim_Atlas":
            at = Part.swatch(n)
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
                u_v = Part.atlas.uv("tread" if tread else "wall", 0, max(0.0, min(1.0, t)))
                uv[li].uv = (a_ * 2, u_v[1])
    me.materials.clear()
    for n in slots:
        me.materials.append(cp.M[n])
    for p, (i, _n, _f) in zip(me.polygons, pick):
        p.material_index = i


def flat_paint(ob):
    """Painted faces all take one UV: with places of their own no two share a vertex, and the game's dents shade them flat."""
    uv = ob.data.uv_layers.active.data
    for p in ob.data.polygons:
        if ob.data.materials and ob.data.materials[p.material_index].name == "CarPaint":
            for li in p.loop_indices:
                uv[li].uv = (0.0, 0.0)


# the game-ready budget: triangles, materials
BUDGET = 60000, 10


def finish(root, rig, name, out, wheel, dial=None, interior=.55, panels=None):
    """Checks (cp.finish: CHECK OK / CHECK ERROR), the shared helpers' meshes over to the atlas, the skin's normals, the texture
    beside 'out'. interior: what share of the cabin's triangles stays. panels: the crash panels it must have
    (None: a two-door's, cp.PANELS; cp.PANELS4 for four). Saving is save()'s."""
    cp.finish(root, rig, name, None, panels=panels or cp.PANELS)
    done = {ob.name for ob, _n in Part.made}
    for o in [o for o in root.children_recursive if o.type == 'MESH' and o.name not in done]:
        if o.name in ("body_interior", "body_interior_rear"):
            decimate(o, interior)
        to_atlas(o, wheel, dial)
    Part.shade()
    for o in [o for o in root.children_recursive if o.type == 'MESH' and o.data.uv_layers]:
        flat_paint(o)
    img = Part.atlas.save(os.path.join(os.path.dirname(os.path.abspath(out)), name + ".png"))
    for n in ("Trim_Atlas", "Tire", "BrakeDisc", "LampMesh"):
        m = cp.M[n]
        m.use_nodes = True
        t = m.node_tree.nodes.new("ShaderNodeTexImage")
        t.image = img
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (1, 1, 1, 1)
        b.inputs["Metallic"].default_value = 0
        m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
        if n == "LampMesh":
            m.node_tree.links.new(t.outputs["Alpha"], b.inputs["Alpha"])
    for m in bpy.data.materials:
        m.use_backface_culling = True
    inner = total = draws = 0
    for o in root.children_recursive:
        if o.type == 'MESH':
            n = sum(len(p.vertices) - 2 for p in o.data.polygons)
            total += n
            draws += len(o.data.materials)
            if o.name.startswith("body_inner"):
                inner += n
            print("MESH %-32s tris %5d  %s" % (o.name, n, [m.name for m in o.data.materials]))
    used = sorted({m.name for o in root.children_recursive if o.type == 'MESH' for m in o.data.materials})
    print("GAME total %d tris, %d of them hidden until a part comes off; materials %s; sub-meshes %d" % (total, inner, used, draws))
    if total > BUDGET[0] or len(used) > BUDGET[1]:
        print("BUDGET OVER: %d tris (%d), %d materials (%d)" % (total, BUDGET[0], len(used), BUDGET[1]))


def save(out):
    """The .blend, unless a parts script is only borrowing the car (CAR_PARTS)."""
    if "CAR_PARTS" in os.environ:
        return
    for m in list(bpy.data.materials):
        if not m.users:
            bpy.data.materials.remove(m)
    bpy.ops.file.pack_all()
    cp.save(out)
