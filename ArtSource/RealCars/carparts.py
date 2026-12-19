"""Shared building blocks of the realistic cars (gen_*.py), run inside Blender. Rules: ARABA_MODELI_TEKNIK.md.

Blender space: Z up, front toward -Y, the car's left +X, metres, ground at Z = 0.
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

M = {}
scene = None
PROTECT = []        # objects realcar_zfix must not move besides "body": panels cut out of the skin (carskin.Panel)


def reset():
    global scene
    if bpy.app.background:
        bpy.ops.wm.read_factory_settings(use_empty=True)
    else:
        for o in list(bpy.data.objects):
            bpy.data.objects.remove(o, do_unlink=True)
        for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.curves, bpy.data.cameras, bpy.data.lights):
            for b in list(coll):
                coll.remove(b)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0
    M.clear()
    PROTECT.clear()
    return scene


def mat(name, rgb, metal=0.0, rough=0.5, alpha=1.0, emission=None):
    """A plain material. emission: (r, g, b, strength) for a surface that glows by itself (a creature's eye)."""
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    b = m.node_tree.nodes.get("Principled BSDF") if m.node_tree else None
    if b:
        b.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
        b.inputs["Metallic"].default_value = metal
        b.inputs["Roughness"].default_value = rough
        b.inputs["Alpha"].default_value = alpha
        if emission:
            b.inputs["Emission Color"].default_value = (emission[0], emission[1], emission[2], 1.0)
            b.inputs["Emission Strength"].default_value = emission[3]
    m.diffuse_color = (rgb[0], rgb[1], rgb[2], alpha)
    m.metallic = metal
    m.roughness = rough
    if alpha < 1.0:
        try:
            m.surface_render_method = 'BLENDED'
        except Exception:
            pass
    M[name] = m
    return m


# name: (rgb, metallic, roughness, alpha). Only CarPaint keeps highlights in game (RealCarPostprocessor)
# "Glass" in a name makes a pane that cracks (CarDamage); "Chrome" and "Rim" are toned down on import
PALETTE = {
    "CarPaint":   ((0.20, 0.30, 0.43), 0.35, 0.30, 1.0),
    "Glass":      ((0.016, 0.026, 0.036), 0.0, 0.05, 0.62),
    "Chrome":     ((0.70, 0.71, 0.73), 1.0, 0.20, 1.0),
    "ChromeDark": ((0.30, 0.31, 0.33), 1.0, 0.30, 1.0),
    "Trim":       ((0.012, 0.012, 0.014), 0.0, 0.60, 1.0),
    "Rubber":     ((0.022, 0.022, 0.024), 0.0, 0.85, 1.0),
    "Tire":       ((0.016, 0.016, 0.017), 0.0, 0.90, 1.0),
    "Rim":        ((0.62, 0.64, 0.66), 0.8, 0.30, 1.0),
    "RimShade":   ((0.20, 0.21, 0.22), 0.6, 0.45, 1.0),
    "RimDark":    ((0.018, 0.018, 0.020), 0.0, 0.60, 1.0),
    "BrakeDisc":  ((0.34, 0.34, 0.36), 0.9, 0.50, 1.0),
    "Caliper":    ((0.55, 0.03, 0.03), 0.2, 0.40, 1.0),
    "LensClear":  ((0.60, 0.65, 0.68), 0.0, 0.10, 1.0),
    "LensDeep":   ((0.24, 0.27, 0.30), 0.0, 0.15, 1.0),
    "LensAmber":  ((0.90, 0.34, 0.02), 0.0, 0.20, 1.0),
    "LensRed":    ((0.50, 0.018, 0.018), 0.0, 0.20, 1.0),
    "LensRedDeep": ((0.24, 0.008, 0.008), 0.0, 0.25, 1.0),
    "LensWhite":  ((0.78, 0.78, 0.76), 0.0, 0.20, 1.0),
    "Underbody":  ((0.012, 0.012, 0.013), 0.0, 0.90, 1.0),
    "Chassis":    ((0.045, 0.045, 0.048), 0.2, 0.80, 1.0),
    "Exhaust":    ((0.26, 0.25, 0.24), 0.9, 0.45, 1.0),
    "GrilleDark": ((0.010, 0.010, 0.012), 0.0, 0.60, 1.0),
    "Interior":   ((0.030, 0.030, 0.034), 0.0, 0.75, 1.0),
    "Seat":       ((0.070, 0.060, 0.055), 0.0, 0.70, 1.0),
    "Dash":       ((0.020, 0.020, 0.022), 0.0, 0.65, 1.0),
    "Mirror":     ((0.36, 0.42, 0.48), 0.0, 0.10, 1.0),
    "Badge":      ((0.80, 0.58, 0.10), 0.9, 0.30, 1.0),
    "LampShell":  ((0.5, 0.5, 0.5), 0.0, 0.5, 1.0),
    # crash-detachable panels (ARABA_MODELI_TEKNIK.md 13): their backs and what shows when they are gone
    "PanelCavity": ((0.028, 0.028, 0.030), 0.0, 0.90, 1.0),
    "EngineBay":  ((0.022, 0.022, 0.024), 0.0, 0.85, 1.0),
    # the engine (engine()): mid-tone metals, a coloured cam cover per car, no near-black slabs
    "EngineBlock": ((0.46, 0.47, 0.48), 0.0, 0.60, 1.0),          # cast aluminium: block, head, plenum
    "EngineIron": ((0.24, 0.245, 0.25), 0.0, 0.75, 1.0),          # a diesel's cast-iron block
    "EngineCover": ((0.075, 0.075, 0.08), 0.0, 0.80, 1.0),        # black crinkle
    "EngineCoverRed": ((0.52, 0.045, 0.035), 0.0, 0.75, 1.0),
    "EngineCoverBlue": ((0.07, 0.17, 0.42), 0.0, 0.70, 1.0),
    "EngineCoverSilver": ((0.62, 0.63, 0.65), 0.0, 0.50, 1.0),
    "EngineCoverOrange": ((0.78, 0.26, 0.04), 0.0, 0.60, 1.0),
    "EngineMetal": ((0.34, 0.34, 0.35), 0.0, 0.55, 1.0),          # steel: pulleys, brackets, the radiator
    "EngineBright": ((0.74, 0.75, 0.77), 0.0, 0.35, 1.0),         # polished: air cleaner, trumpets, fan, compressor
    "EngineHeader": ((0.42, 0.34, 0.28), 0.0, 0.65, 1.0),         # heat-tinted exhaust headers
    "EnginePlastic": ((0.10, 0.10, 0.105), 0.0, 0.70, 1.0),       # coil packs, air box, fan backing
    "Battery":    ((0.12, 0.12, 0.13), 0.0, 0.70, 1.0),
    "Reservoir":  ((0.80, 0.78, 0.70), 0.0, 0.55, 1.0),           # off-white coolant / washer tanks
    "CapRed":     ((0.70, 0.06, 0.04), 0.0, 0.50, 1.0),
    "CapYellow":  ((0.88, 0.62, 0.06), 0.0, 0.50, 1.0),
    "CapBlue":    ((0.06, 0.26, 0.62), 0.0, 0.50, 1.0),
    "Hose":       ((0.045, 0.045, 0.05), 0.0, 0.80, 1.0),
    "BootLiner":  ((0.055, 0.055, 0.058), 0.0, 0.95, 1.0),
    "HVOrange":   ((0.85, 0.30, 0.03), 0.0, 0.60, 1.0),
}


def materials(**overrides):
    """The shared palette; overrides give other values or new names (name=(rgb, metal, rough[, alpha[, emission]]))."""
    spec = dict(PALETTE)
    spec.update(overrides)
    for name, v in spec.items():
        mat(name, v[0], v[1], v[2], v[3] if len(v) > 3 else 1.0, v[4] if len(v) > 4 else None)
    return M


def empty(name, parent=None):
    ob = bpy.data.objects.new(name, None)
    ob.empty_display_type = 'PLAIN_AXES'
    scene.collection.objects.link(ob)
    if parent:
        ob.parent = parent
    return ob


def V(*a):
    return Vector(a[0]) if len(a) == 1 else Vector(a)


def lerp(a, b, t):
    return a + (b - a) * t


def clamp(v, a, b):
    return max(a, min(b, v))


def smooth01(t):
    t = clamp(t, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def lin(a, b, n):
    return [a + (b - a) * i / (n - 1) for i in range(n)]


def tab(table, x, col=1):
    if x <= table[0][0]:
        return table[0][col]
    for a, b in zip(table, table[1:]):
        if x <= b[0]:
            t = (x - a[0]) / (b[0] - a[0]) if b[0] > a[0] else 0.0
            return a[col] + (b[col] - a[col]) * t
    return table[-1][col]


def row(table, x):
    return [tab(table, x, c) for c in range(1, len(table[0]))]


def spline(table, x, col=1):
    """Catmull-Rom lookup (smooth through the rows; rows sorted by column 0, not evenly spaced)."""
    n = len(table)
    if x <= table[0][0]:
        return table[0][col]
    if x >= table[-1][0]:
        return table[-1][col]
    for i in range(n - 1):
        if x <= table[i + 1][0]:
            break
    x0, x1 = table[i][0], table[i + 1][0]
    p0, p1 = table[i][col], table[i + 1][col]
    def slope(k):
        if k <= 0:
            return (table[1][col] - table[0][col]) / (table[1][0] - table[0][0])
        if k >= n - 1:
            return (table[-1][col] - table[-2][col]) / (table[-1][0] - table[-2][0])
        return (table[k + 1][col] - table[k - 1][col]) / (table[k + 1][0] - table[k - 1][0])
    h = x1 - x0
    t = (x - x0) / h
    m0, m1 = slope(i) * h, slope(i + 1) * h
    return (2 * t ** 3 - 3 * t ** 2 + 1) * p0 + (t ** 3 - 2 * t ** 2 + t) * m0 + (-2 * t ** 3 + 3 * t ** 2) * p1 + (t ** 3 - t ** 2) * m1


def resample(pts, step, closed=False):
    pts = [Vector(p) for p in pts]
    if closed:
        pts = pts + [pts[0]]
    out = []
    for a, b in zip(pts, pts[1:]):
        n = max(1, int(math.ceil((b - a).length / step - 1e-6)))
        out += [a + (b - a) * (i / n) for i in range(n)]
    if not closed:
        out.append(pts[-1])
    return out


def fillet(pts, radius, n=4, closed=False):
    """Rounds the corners of a polyline (2D or 3D) with arcs of 'radius' in n steps."""
    P = [Vector(p) for p in pts]
    m = len(P)
    out = []
    for i in range(m):
        if not closed and i in (0, m - 1):
            out.append(P[i])
            continue
        a, b, c = P[(i - 1) % m], P[i], P[(i + 1) % m]
        d0, d1 = (a - b), (c - b)
        l0, l1 = d0.length, d1.length
        if l0 < 1e-9 or l1 < 1e-9:
            out.append(b)
            continue
        d0 /= l0
        d1 /= l1
        cosang = clamp(d0.dot(d1), -1.0, 1.0)
        ang = math.acos(cosang)
        if ang > math.pi - 1e-3 or ang < 1e-3:
            out.append(b)
            continue
        t = min(radius / math.tan(ang / 2), 0.45 * l0, 0.45 * l1)
        p0, p1 = b + d0 * t, b + d1 * t
        for k in range(n + 1):
            s = k / n
            out.append((1 - s) ** 2 * p0 + 2 * s * (1 - s) * b + s ** 2 * p1)
    return out


def rounded_rect(w, h, r, n=3):
    r = min(r, 0.499 * w, 0.499 * h)
    pts = []
    for cx, cy, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)):
        for k in range(n + 1):
            a = math.radians(a0 + 90.0 * k / n)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def circle(r, n=12, phase=0.0):
    return [(r * math.cos(2 * math.pi * k / n + phase), r * math.sin(2 * math.pi * k / n + phase)) for k in range(n)]


def frame_matrix(origin, x_axis, y_axis, z_axis=None):
    """A matrix whose columns are the given axes (z: x cross y when not given), at origin."""
    x = Vector(x_axis).normalized()
    y = Vector(y_axis).normalized()
    z = Vector(z_axis).normalized() if z_axis is not None else x.cross(y).normalized()
    m = Matrix(((x.x, y.x, z.x, origin[0]), (x.y, y.y, z.y, origin[1]), (x.z, y.z, z.z, origin[2]), (0, 0, 0, 1)))
    return m


def _perp(a):
    a = Vector(a).normalized()
    ref = Vector((0, 0, 1)) if abs(a.z) < 0.9 else Vector((1, 0, 0))
    u = (ref - a * ref.dot(a)).normalized()
    return u, a.cross(u)


class Geo:
    """A mesh being built, with named material slots. Every primitive returns the faces it made."""

    def __init__(self):
        self.bm = bmesh.new()
        self.slots = []

    def mi(self, name):
        if name not in M:
            raise KeyError("material %r is not defined" % name)
        if name not in self.slots:
            self.slots.append(name)
        return self.slots.index(name)

    def _face(self, vs, mat_name, smooth=True):
        vs = list(dict.fromkeys(vs))
        if len(vs) < 3:
            return None
        try:
            f = self.bm.faces.new(vs)
        except ValueError:
            return None
        f.material_index = self.mi(mat_name)
        f.smooth = smooth
        return f

    @staticmethod
    def _orient(f, out):
        f.normal_update()
        if f.normal.dot(Vector(out)) < 0:
            f.normal_flip()

    def solid(self, faces):
        """Normals of a closed piece made outward (positive volume)."""
        faces = [f for f in faces if f is not None and f.is_valid]
        if not faces:
            return faces
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        vol = 0.0
        for f in faces:
            vs = [v.co for v in f.verts]
            for k in range(1, len(vs) - 1):
                vol += vs[0].dot(vs[k].cross(vs[k + 1])) / 6.0
        if vol < 0:
            bmesh.ops.reverse_faces(self.bm, faces=faces)
        return faces

    def shade(self, angle=35.0, faces=None):
        self.bm.normal_update()
        fs = faces if faces is not None else self.bm.faces
        lim = math.radians(angle)
        edges = set()
        for f in fs:
            f.smooth = True
            edges.update(f.edges)
        for e in edges:
            if len(e.link_faces) == 2:
                e.smooth = e.calc_face_angle(0.0) <= lim
            else:
                e.smooth = True
        return fs

    def flat(self, faces):
        for f in faces:
            f.smooth = False
        return faces

    def stamp(self, other, matrix=None, mirror=False):
        """Copies another Geo in: transformed by 'matrix', then (mirror) reflected to the car's other side."""
        vmap = {}
        for v in other.bm.verts:
            co = v.co.copy()
            if matrix is not None:
                co = matrix @ co
            if mirror:
                co.x = -co.x
            vmap[v] = self.bm.verts.new(co)
        out = []
        for f in other.bm.faces:
            vs = [vmap[v] for v in f.verts]
            if mirror:
                vs.reverse()
            try:
                nf = self.bm.faces.new(vs)
            except ValueError:
                continue
            nf.material_index = self.mi(other.slots[f.material_index])
            nf.smooth = f.smooth
            out.append(nf)
        for e in other.bm.edges:
            if not e.smooth:
                ne = self.bm.edges.get((vmap[e.verts[0]], vmap[e.verts[1]]))
                if ne:
                    ne.smooth = False
        return out

    def both(self, other, matrix=None):
        """Stamps a part on the car's left (as built, +X) and mirrored on its right. Returns (left, right) faces."""
        return self.stamp(other, matrix), self.stamp(other, matrix, mirror=True)

    @classmethod
    def from_object(cls, ob):
        g = cls()
        g.bm.from_mesh(ob.data)
        g.slots = [m.name for m in ob.data.materials]
        return g

    def to_object(self, name, parent=None):
        me = bpy.data.meshes.new(name + "_mesh")
        self.bm.normal_update()
        self.bm.to_mesh(me)
        self.bm.free()
        for n in self.slots:
            me.materials.append(M[n])
        ob = bpy.data.objects.new(name, me)
        scene.collection.objects.link(ob)
        if parent:
            ob.parent = parent
        return ob

    def tris(self):
        return sum(len(f.verts) - 2 for f in self.bm.faces)

    def poly(self, pts, mat_name, out=None, smooth=False):
        f = self._face([self.bm.verts.new(p) for p in pts], mat_name, smooth)
        if f is None:
            return []
        if out is not None:
            self._orient(f, out)
        return [f]

    def grid(self, rows, mat_name, out=None, smooth=True, closed=False):
        """Quads over rows of points (all rows as long). out: a direction the faces look toward (or a function
        of the face centre giving one). closed: the last column joins the first."""
        vr = [[self.bm.verts.new(p) for p in r] for r in rows]
        fs = []
        n = len(vr[0])
        for i in range(len(vr) - 1):
            for j in range(n if closed else n - 1):
                j2 = (j + 1) % n
                f = self._face((vr[i][j], vr[i][j2], vr[i + 1][j2], vr[i + 1][j]), mat_name, smooth)
                if f is None:
                    continue
                if out is not None:
                    self._orient(f, out(f.calc_center_median()) if callable(out) else out)
                fs.append(f)
        return fs

    def disc(self, center, normal, r, mat_name, n=16, r_in=0.0):
        u, w = _perp(normal)
        c = Vector(center)
        if r_in <= 0:
            return self.poly([c + (u * math.cos(2 * math.pi * k / n) + w * math.sin(2 * math.pi * k / n)) * r for k in range(n)], mat_name, normal)
        rows = [[c + (u * math.cos(2 * math.pi * k / n) + w * math.sin(2 * math.pi * k / n)) * rr for k in range(n)] for rr in (r_in, r)]
        return self.grid(rows, mat_name, normal, smooth=False, closed=True)

    def hexa(self, p, mat_name, smooth=False):
        vs = [self.bm.verts.new(q) for q in p]
        fs = []
        for idx in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            f = self._face([vs[i] for i in idx], mat_name, smooth)
            if f:
                fs.append(f)
        return self.solid(fs)

    def box(self, lo, hi, mat_name):
        x0, x1 = min(lo[0], hi[0]), max(lo[0], hi[0])
        y0, y1 = min(lo[1], hi[1]), max(lo[1], hi[1])
        z0, z1 = min(lo[2], hi[2]), max(lo[2], hi[2])
        return self.hexa([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
                          (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], mat_name)

    def rbox(self, lo, hi, mat_name, r=0.01, seg=2, matrix=None, mirror=False):
        g = Geo()
        g.box(lo, hi, mat_name)
        size = [abs(hi[i] - lo[i]) for i in range(3)]
        r = min(r, 0.49 * min(size))
        if r > 1e-5:
            bmesh.ops.bevel(g.bm, geom=list(g.bm.edges), offset=r, offset_type='OFFSET', segments=seg, profile=0.5,
                            affect='EDGES', clamp_overlap=True)
        g.shade(40)
        fs = self.stamp(g, matrix, mirror)
        g.bm.free()
        return fs

    def slab(self, center, x_axis, y_axis, half, mat_name, r=0.0, seg=2, mirror=False):
        """A (rounded) box given by its centre, two of its axes and half sizes along x, y, z = x cross y."""
        m = frame_matrix(center, x_axis, y_axis)
        return self.rbox((-half[0], -half[1], -half[2]), half, mat_name, r, seg, m, mirror)

    def lathe(self, prof, mat_name, origin=(0, 0, 0), axis=(1, 0, 0), N=24, u=None, w=None, phase=0.0, flip=False,
              smooth=True, radial=None, arc=None):
        """Surface of revolution about 'axis' through 'origin'. prof: [(a, r), ...] (along the axis, radius); r <= 0 is a
        pole. mat_name: one name or one per profile segment. The surface looks to the LEFT of the profile's direction
        of travel in the (a, r) plane (a profile running +a along its top looks outward). radial(i, k, a, r) -> r
        alters single vertices. arc=(a0, a1) in radians makes a partial revolution."""
        O = Vector(origin)
        A = Vector(axis).normalized()
        if u is None:
            u, w = _perp(A)
        else:
            u, w = Vector(u), Vector(w)
        names = mat_name if isinstance(mat_name, (list, tuple)) else [mat_name] * (len(prof) - 1)
        full = arc is None
        steps = N if full else N + 1
        def ang(k):
            return (2 * math.pi * k / N + phase) if full else lerp(arc[0], arc[1], k / N)
        rings = []
        for i, (a, r) in enumerate(prof):
            if r <= 1e-7:
                rings.append([self.bm.verts.new(O + A * a)])
            else:
                ring = []
                for k in range(steps):
                    rr = radial(i, k, a, r) if radial else r
                    t = ang(k)
                    ring.append(self.bm.verts.new(O + A * a + (u * math.cos(t) + w * math.sin(t)) * rr))
                rings.append(ring)
        fs = []
        for i in range(len(prof) - 1):
            ra, rb = rings[i], rings[i + 1]
            da, dr = prof[i + 1][0] - prof[i][0], prof[i + 1][1] - prof[i][1]
            if abs(da) < 1e-9 and abs(dr) < 1e-9 or (len(ra) == 1 and len(rb) == 1):
                continue
            na, nr = -dr, da
            if flip:
                na, nr = -na, -nr
            for k in range(N if full else N):
                k2 = (k + 1) % steps if full else k + 1
                if len(ra) == 1:
                    vs = (ra[0], rb[k2], rb[k])
                elif len(rb) == 1:
                    vs = (ra[k], ra[k2], rb[0])
                else:
                    vs = (ra[k], ra[k2], rb[k2], rb[k])
                f = self._face(vs, names[i], smooth)
                if f is None:
                    continue
                t = 0.5 * (ang(k) + ang(k + 1))
                self._orient(f, A * na + (u * math.cos(t) + w * math.sin(t)) * nr)
                fs.append(f)
        return fs

    def cyl(self, p0, p1, r, mat_name, N=12, caps=True, r1=None, smooth=True):
        p0, p1 = Vector(p0), Vector(p1)
        L = (p1 - p0).length
        r1 = r if r1 is None else r1
        prof = ([(0.0, 0.0)] if caps else []) + [(0.0, r), (L, r1)] + ([(L, 0.0)] if caps else [])
        fs = self.lathe(prof, mat_name, p0, p1 - p0, N, smooth=smooth)
        return fs

    def torus(self, center, axis, R, r, mat_name, N=24, n=8):
        prof = [(r * math.sin(2 * math.pi * k / n), R + r * math.cos(2 * math.pi * k / n)) for k in range(n + 1)]
        return self.lathe(prof, mat_name, center, axis, N)

    def dome(self, center, axis, r, height, mat_name, N=16, n=4, base=False):
        """A cap bulging 'height' along 'axis' from a circle of radius r at 'center'."""
        prof = [(height * math.sin(math.pi / 2 * k / n), r * math.cos(math.pi / 2 * k / n)) for k in range(n + 1)]
        prof[-1] = (height, 0.0)
        if base:
            prof = [(0.0, 0.0)] + prof
        return self.lathe(prof, mat_name, center, axis, N)

    def ball(self, center, r, mat_name, N=12, n=6):
        prof = [(-r * math.cos(math.pi * k / n), r * math.sin(math.pi * k / n)) for k in range(n + 1)]
        prof[0] = (-r, 0.0)
        prof[-1] = (r, 0.0)
        return self.lathe(prof, mat_name, center, (0, 0, 1), N)

    @staticmethod
    def _frames(path, up=None, closed=False):
        P = [Vector(p) for p in path]
        n = len(P)
        out = []
        S_prev = None
        for i in range(n):
            if closed:
                d0 = (P[i] - P[i - 1]).normalized()
                d1 = (P[(i + 1) % n] - P[i]).normalized()
            else:
                d0 = (P[i] - P[i - 1]).normalized() if i > 0 else None
                d1 = (P[i + 1] - P[i]).normalized() if i < n - 1 else None
                if d0 is None:
                    d0 = d1
                if d1 is None:
                    d1 = d0
            T = d0 + d1
            if T.length < 1e-9:
                T = d1.copy()
            T.normalize()
            if up is not None:
                S = T.cross(Vector(up))
                if S.length < 1e-6:
                    S = S_prev.copy() if S_prev is not None else _perp(T)[0]
            elif S_prev is None:
                S = _perp(T)[0]
            else:
                S = S_prev - T * S_prev.dot(T)
            S.normalize()
            Nn = S.cross(T).normalized()
            B = d1 - d0
            k = 1.0
            if B.length > 1e-6:
                B.normalize()
                k = 1.0 / max(0.25, T.dot(d1))
            else:
                B = None
            out.append((P[i], T, S, Nn, B, k))
            S_prev = S
        return out

    def sweep(self, path, section, mat_name, up=None, closed=False, caps=True, scale=None, smooth=True, solid=True):
        """A section (closed outline [(u, v), ...]: u to the right of travel, v along 'up') swept along a path with
        mitred corners. mat_name: one name or one per section edge. scale(i, t) -> (su, sv) tapers it (t: 0..1 along
        the path)."""
        frames = self._frames(path, up, closed)
        names = mat_name if isinstance(mat_name, (list, tuple)) else [mat_name] * len(section)
        L = [0.0]
        for a, b in zip(frames, frames[1:]):
            L.append(L[-1] + (b[0] - a[0]).length)
        tot = L[-1] or 1.0
        rings = []
        for i, (P, T, S, Nn, B, k) in enumerate(frames):
            su, sv = scale(i, L[i] / tot) if scale else (1.0, 1.0)
            ring = []
            for (cu, cv) in section:
                q = S * (cu * su) + Nn * (cv * sv)
                if B is not None and k != 1.0:
                    q += B * (q.dot(B) * (k - 1.0))
                ring.append(self.bm.verts.new(P + q))
            rings.append(ring)
        fs = []
        m = len(section)
        n = len(rings)
        for i in range(n if closed else n - 1):
            ra, rb = rings[i], rings[(i + 1) % n]
            for j in range(m):
                j2 = (j + 1) % m
                f = self._face((ra[j], ra[j2], rb[j2], rb[j]), names[j], smooth)
                if f:
                    fs.append(f)
        if caps and not closed:
            for ring in (rings[0], rings[-1]):
                f = self._face(ring, names[0], False)
                if f:
                    fs.append(f)
        if solid:
            self.solid(fs)
        return fs

    def tube(self, path, r, mat_name, N=8, closed=False, caps=True, up=None, scale=None):
        return self.sweep(path, circle(r, N), mat_name, up, closed, caps, scale)

    def bar(self, p0, p1, w, t, mat_name, normal=(0, 0, 1), r=0.0):
        """A flat bar from p0 to p1: 'w' wide across, 't' thick along 'normal'."""
        p0, p1 = Vector(p0), Vector(p1)
        ax = (p1 - p0).normalized()
        nz = Vector(normal)
        nz = (nz - ax * nz.dot(ax)).normalized()
        ay = nz.cross(ax)
        return self.slab((p0 + p1) / 2, ax, ay, ((p1 - p0).length / 2, w / 2, t / 2), mat_name, r, 1)

    def prism(self, outline, mat_name, origin, U, Vv, depth, bevel=0.0, seg=1, mat_side=None, mat_back=None, back=True,
              matrix=None, mirror=False, angle=40.0):
        """An outline [(u, v), ...] in the plane (origin, U, Vv) extruded 'depth' along U x Vv (its front face there).
        bevel rounds the front rim."""
        g = Geo()
        O, U, W = Vector(origin), Vector(U).normalized(), Vector(Vv).normalized()
        Nn = U.cross(W).normalized()
        front = [g.bm.verts.new(O + U * a + W * b + Nn * depth) for a, b in outline]
        rear = [g.bm.verts.new(O + U * a + W * b) for a, b in outline]
        ff = g._face(front, mat_name, False)
        fs = [ff]
        if back:
            fs.append(g._face(list(reversed(rear)), mat_back or mat_side or mat_name, False))
        n = len(outline)
        for i in range(n):
            j = (i + 1) % n
            fs.append(g._face((rear[i], rear[j], front[j], front[i]), mat_side or mat_name, False))
        fs = [f for f in fs if f]
        if back:
            g.solid(fs)
        else:
            g._orient(ff, Nn)
            bmesh.ops.recalc_face_normals(g.bm, faces=fs)
            ff.normal_update()
            if ff.normal.dot(Nn) < 0:
                bmesh.ops.reverse_faces(g.bm, faces=list(g.bm.faces))
        if bevel > 1e-6 and ff.is_valid:
            bmesh.ops.bevel(g.bm, geom=list(ff.edges), offset=bevel, offset_type='OFFSET', segments=seg, profile=0.5,
                            affect='EDGES', clamp_overlap=True)
        g.shade(angle)
        out = self.stamp(g, matrix, mirror)
        g.bm.free()
        return out

    def text(self, body, mat_name, origin, right, up, height, depth=0.004, align='CENTER', spacing=1.0, res=2, shear=0.0):
        """Raised lettering: baseline centre (or left end) at 'origin', reading along 'right', standing along 'up',
        'height' tall capitals, 'depth' thick toward right x up."""
        cu = bpy.data.curves.new("txt", 'FONT')
        cu.body = body
        cu.size = 1.0
        cu.extrude = 0.5
        cu.resolution_u = res
        cu.align_x = align
        cu.space_character = spacing
        cu.shear = shear
        ob = bpy.data.objects.new("txt", cu)
        scene.collection.objects.link(ob)
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
        bpy.data.objects.remove(ob)
        bpy.data.curves.remove(cu)
        g = Geo()
        g.bm.from_mesh(me)
        bpy.data.meshes.remove(me)
        g.slots = [mat_name]
        self.mi(mat_name)
        bmesh.ops.remove_doubles(g.bm, verts=list(g.bm.verts), dist=1e-5)
        s = height / 0.69            # Bfont capitals are 0.69 of the size
        R, U = Vector(right).normalized(), Vector(up).normalized()
        Nn = R.cross(U).normalized()
        for v in g.bm.verts:
            v.co = Vector(origin) + R * (v.co.x * s) + U * (v.co.y * s) + Nn * ((v.co.z + 0.5) * depth)
        for f in g.bm.faces:
            f.material_index = 0
        g.solid(list(g.bm.faces))
        g.shade(30)
        out = self.stamp(g)
        g.bm.free()
        return out


def shade_ob(ob, angle=38.0):
    g = Geo.from_object(ob)
    g.shade(angle)
    g.bm.to_mesh(ob.data)
    g.bm.free()


def bake(ob):
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    new_me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    old = ob.data
    for m in list(ob.modifiers):
        ob.modifiers.remove(m)
    ob.data = new_me
    bpy.data.meshes.remove(old)
    new_me.name = ob.name + "_mesh"


def subsurf(ob, levels=1):
    if levels <= 0:
        return
    m = ob.modifiers.new("smooth", 'SUBSURF')
    m.levels = levels
    m.render_levels = levels
    bake(ob)


def boolean(ob, cutter, op='DIFFERENCE', keep=False, self_cut=False):
    """ob (op) cutter with the exact solver; the cutter's materials come along on the cut faces. The cutter object is
    removed unless keep. Returns True when the mesh changed."""
    before = len(ob.data.polygons)
    m = ob.modifiers.new("cut", 'BOOLEAN')
    m.operation = op
    m.object = cutter
    m.solver = 'EXACT'
    m.use_self = self_cut
    try:
        m.material_mode = 'TRANSFER'
    except Exception as e:
        print("material_mode not set:", e)
    bake(ob)
    if not keep:
        me = cutter.data
        bpy.data.objects.remove(cutter)
        bpy.data.meshes.remove(me)
    after = len(ob.data.polygons)
    if after == 0:
        raise RuntimeError("boolean emptied " + ob.name)
    return after != before


def tidy(ob, angle=38.0, weld=2e-5, tri=True):
    """After cuts: welds, drops degenerate faces, splits the n-gons into triangles and shades."""
    g = Geo.from_object(ob)
    bmesh.ops.remove_doubles(g.bm, verts=list(g.bm.verts), dist=weld)
    bmesh.ops.dissolve_degenerate(g.bm, dist=1e-6, edges=list(g.bm.edges))
    if tri:
        ng = [f for f in g.bm.faces if len(f.verts) > 4]
        if ng:
            bmesh.ops.triangulate(g.bm, faces=ng, quad_method='BEAUTY', ngon_method='BEAUTY')
    g.shade(angle)
    g.bm.to_mesh(ob.data)
    g.bm.free()


def volume(ob):
    g = Geo.from_object(ob)
    vol = g.bm.calc_volume(signed=True)
    g.bm.free()
    return vol


def loft(stations, face_mat, cap_mat=None, crease=None, ring_crease=None):
    """A closed, mirrored shell through half rings. stations: [[(x, y, z), ...], ...], every ring from the centre
    line at the bottom (x = 0) round the car's left side to the centre line at the top (x = 0), all as long.
    face_mat(j, k) -> material of the strip between ring points j, j+1 and stations k, k+1; cap_mat(j, end) for the
    two end faces (end 0 / 1). crease(j, k) -> crease (0..1) of the lengthwise edge at ring point j between stations
    k, k+1; ring_crease(j, k) -> crease of the ring edge j..j+1 at station k."""
    g = Geo()
    bm = g.bm
    rings = []
    for half in stations:
        n = len(half) - 1
        R = [bm.verts.new(p) for p in half]
        L = [None] * (n + 1)
        L[0], L[n] = R[0], R[n]
        for i in range(1, n):
            L[i] = bm.verts.new((-half[i][0], half[i][1], half[i][2]))
        rings.append((R, L))
    fs = []
    for k in range(len(rings) - 1):
        (R0, L0), (R1, L1) = rings[k], rings[k + 1]
        for j in range(len(R0) - 1):
            name = face_mat(j, k)
            fs.append(g._face((R0[j], R0[j + 1], R1[j + 1], R1[j]), name))
            fs.append(g._face((L0[j + 1], L0[j], L1[j], L1[j + 1]), name))
    for end, k in enumerate((0, len(rings) - 1)):
        R, L = rings[k]
        for j in range(len(R) - 1):
            fs.append(g._face((R[j], R[j + 1], L[j + 1], L[j]), cap_mat(j, end) if cap_mat else face_mat(j, min(k, len(rings) - 2))))
    if crease or ring_crease:
        lay = bm.edges.layers.float.get("crease_edge") or bm.edges.layers.float.new("crease_edge")
        for k in range(len(rings)):
            R0, L0 = rings[k]
            if crease and k < len(rings) - 1:
                R1, L1 = rings[k + 1]
                for j in range(len(R0)):
                    c = crease(j, k)
                    if c:
                        for A, B in ((R0[j], R1[j]), (L0[j], L1[j])):
                            e = bm.edges.get((A, B))
                            if e:
                                e[lay] = c
            if ring_crease:
                for j in range(len(R0) - 1):
                    c = ring_crease(j, k)
                    if c:
                        for A, B in ((R0[j], R0[j + 1]), (L0[j], L0[j + 1])):
                            e = bm.edges.get((A, B))
                            if e:
                                e[lay] = c
    g.solid([f for f in fs if f])
    return g


class Surf:
    """Ray casts onto finished objects (their meshes as they are now), to seat parts on them."""

    def __init__(self, *obs):
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        self.trees = [BVHTree.FromObject(o, dg) for o in obs]

    def ray(self, origin, direction, dist=30.0):
        """(point, normal, distance) of the nearest hit, or None."""
        o, d = Vector(origin), Vector(direction).normalized()
        best = None
        for t in self.trees:
            loc, nrm, idx, dst = t.ray_cast(o, d, dist)
            if loc is not None and (best is None or dst < best[2]):
                best = (loc, nrm, dst)
        return best

    def side(self, y, z, sx=1):
        return self.ray((sx * 5.0, y, z), (-sx, 0, 0))

    def top(self, x, y):
        return self.ray((x, y, 5.0), (0, 0, -1))

    def front(self, x, z):
        return self.ray((x, -8.0, z), (0, 1, 0))

    def rear(self, x, z):
        return self.ray((x, 8.0, z), (0, -1, 0))

    def x(self, y, z, sx=1, default=None):
        h = self.side(y, z, sx)
        if h is None:
            if default is None:
                raise ValueError("no body at y %.3f z %.3f" % (y, z))
            return default
        return abs(h[0].x)

    def z(self, x, y, default=None):
        h = self.top(x, y)
        if h is None:
            if default is None:
                raise ValueError("no body at x %.3f y %.3f" % (x, y))
            return default
        return h[0].z

    def yf(self, x, z, default=None):
        h = self.front(x, z)
        if h is None:
            if default is None:
                raise ValueError("no body at x %.3f z %.3f" % (x, z))
            return default
        return h[0].y

    def yr(self, x, z, default=None):
        h = self.rear(x, z)
        if h is None:
            if default is None:
                raise ValueError("no body at x %.3f z %.3f" % (x, z))
            return default
        return h[0].y

    def view(self, view, a, b, sx=1):
        """Hit of a point given in a flat view: 'side' (y, z), 'top' (x, y), 'front' / 'rear' (x, z)."""
        if view == 'side':
            return self.side(a, b, sx)
        if view == 'top':
            return self.top(a, b)
        if view == 'front':
            return self.front(a, b)
        return self.rear(a, b)


def flare_arches(ob, arches, x_min):
    """Swells the body sides round the wheel openings. arches: [(yc, zc, R, amp, band)]: at the opening's edge
    (radius R round (yc, zc) in the side view) the skin moves out by amp, fading to nothing 'band' further out.
    Only vertices beyond |x| > x_min move."""
    me = ob.data
    for v in me.vertices:
        ax = abs(v.co.x)
        if ax < x_min:
            continue
        push = 0.0
        for (yc, zc, R, amp, band) in arches:
            d = math.hypot(v.co.y - yc, v.co.z - zc) - R
            if d >= band:
                continue
            t = max(0.0, d / band)
            push = max(push, amp * (1 - t) ** 2 * (1 + 2 * t))
        if push > 0.0:
            fade = smooth01((ax - x_min) / 0.06)
            v.co.x += math.copysign(push * fade, v.co.x)
    me.update()


def arch_cutter(arches, x_in, x_out, mat_name="Underbody", N=40):
    """The cutter of the wheel wells, both sides. arches: [(yc, zc, R)] round ones, or [(yc, zc, outline)] with an
    outline [(dy, dz), ...] (counter-clockwise seen from the car's left) for another shape."""
    g = Geo()
    for sx in (1, -1):
        for arch in arches:
            yc, zc = arch[0], arch[1]
            out = arch[2] if isinstance(arch[2], (list, tuple)) else [(arch[2] * math.cos(2 * math.pi * i / N), arch[2] * math.sin(2 * math.pi * i / N)) for i in range(N)]
            a = [g.bm.verts.new((sx * x_in, yc + dy, zc + dz)) for dy, dz in out]
            b = [g.bm.verts.new((sx * x_out, yc + dy, zc + dz)) for dy, dz in out]
            fs = [g._face((a[i], a[(i + 1) % len(out)], b[(i + 1) % len(out)], b[i]), mat_name) for i in range(len(out))]
            fs += [g._face(a, mat_name), g._face(b, mat_name)]
            g.solid([f for f in fs if f])
    return g.to_object("cutter")


def arch_lip(geo, surf, yc, zc, R, section, mat_name, a0=-12.0, a1=192.0, n=28, sides=(1, -1), outline=None):
    """A rolled lip (or a flare) round a wheel opening, following the body side. section: [(rho, xi), ...] closed
    outline - rho: outward along the radius from the opening's edge, xi: out from the body skin (negative: into the
    well). outline: for a non-round opening, its [(dy, dz), ...] (then a0/a1/n are not used and the lip follows it)."""
    fs = []
    if outline is None:
        dirs = []
        for i in range(n + 1):
            a = math.radians(lerp(a0, a1, i / n))
            dirs.append((R * math.cos(a), R * math.sin(a), math.cos(a), math.sin(a)))
    else:
        dirs = []
        m = len(outline)
        for i in range(m):
            (py, pz), (qy, qz), (ry, rz) = outline[i - 1], outline[i], outline[(i + 1) % m]
            ty, tz = ry - py, rz - pz
            L = math.hypot(ty, tz) or 1.0
            dirs.append((qy, qz, tz / L, -ty / L))
    for sx in sides:
        rings = []
        last = None
        for (dy, dz, ny, nz) in dirs:
            ring = []
            edge = surf.x(yc + dy + ny * 0.008, zc + dz + nz * 0.008, sx, default=-1.0)
            if edge < 0:
                if last is None:
                    continue
                break
            last = edge
            for (rho, xi) in section:
                y, z = yc + dy + ny * rho, zc + dz + nz * rho
                xs = edge
                if rho > 0.008:
                    xs = surf.x(y, z, sx, default=edge)
                    if abs(xs - edge) > 0.06:
                        xs = edge
                ring.append((sx * (xs + xi), y, z))
            rings.append(ring)
        if len(rings) < 2:
            continue
        vr = [[geo.bm.verts.new(p) for p in ring] for ring in rings]
        part = []
        m = len(section)
        for i in range(len(vr) - 1):
            for j in range(m):
                f = geo._face((vr[i][j], vr[i][(j + 1) % m], vr[i + 1][(j + 1) % m], vr[i + 1][j]), mat_name)
                if f:
                    part.append(f)
        for ring in (vr[0], vr[-1]):
            f = geo._face(ring, mat_name, False)
            if f:
                part.append(f)
        geo.solid(part)
        geo.shade(50, part)
        fs += part
    return fs


def groove_cutter(surf, lines, width=0.008, depth=0.010, rise=0.03, step=0.035, mat_name="Trim"):
    """Blades that cut panel gaps into a shell. lines: [(view, points, sides, closed)] - view 'side' with points
    (y, z) and sides (1, -1) / (1,) / (-1,), or 'top' (x, y), 'front' / 'rear' (x, z) with sides (1,) (as drawn) or
    (1, -1) (also mirrored in x). The blades follow the surface: 'depth' into it, 'rise' above it, 'width' wide.
    Returns the cutter object (None when no blade found the body)."""
    g = Geo()
    count = 0
    for line in lines:
        view, pts, sides = line[0], line[1], line[2]
        closed = len(line) > 3 and line[3]
        pts2 = resample(pts, step, closed)
        for sx in sides:
            runs, run = [], []
            for p in pts2:
                a, b = (p[0], p[1])
                if view != 'side' and sx < 0:
                    a = -a
                h = surf.view(view, a, b, sx)
                if h is None:
                    if len(run) > 1:
                        runs.append(run)
                    run = []
                    continue
                run.append((h[0].copy(), h[1].copy()))
            whole = closed and len(run) == len(pts2)
            if len(run) > 1:
                runs.append(run)
            for run in runs:
                n = len(run)
                rings = []
                for i in range(n):
                    P, Nn = run[i]
                    if whole:
                        d0, d1 = (P - run[i - 1][0]), (run[(i + 1) % n][0] - P)
                    else:
                        d0 = (P - run[i - 1][0]) if i > 0 else (run[1][0] - P)
                        d1 = (run[i + 1][0] - P) if i < n - 1 else (P - run[i - 1][0])
                    if d0.length < 1e-9 or d1.length < 1e-9:
                        continue
                    d0.normalize()
                    d1.normalize()
                    T = (d0 + d1)
                    if T.length < 1e-6:
                        T = d1.copy()
                    T.normalize()
                    S = Nn.cross(T)
                    if S.length < 1e-6:
                        continue
                    S.normalize()
                    k = 1.0 / max(0.5, T.dot(d1))
                    w = S * (width * 0.5 * k)
                    rings.append([g.bm.verts.new(P + w + Nn * rise), g.bm.verts.new(P - w + Nn * rise),
                                  g.bm.verts.new(P - w - Nn * depth), g.bm.verts.new(P + w - Nn * depth)])
                if len(rings) < 2:
                    continue
                fs = []
                m = len(rings)
                for i in range(m if whole else m - 1):
                    ra, rb = rings[i], rings[(i + 1) % m]
                    for j in range(4):
                        fs.append(g._face((ra[j], ra[(j + 1) % 4], rb[(j + 1) % 4], rb[j]), mat_name))
                if not whole:
                    fs.append(g._face(rings[0], mat_name))
                    fs.append(g._face(rings[-1], mat_name))
                g.solid([f for f in fs if f])
                count += 1
    if count == 0:
        g.bm.free()
        return None
    return g.to_object("grooves")


def cut_grooves(ob, surf, lines, width=0.008, depth=0.010, mat_name="Trim", batch=1):
    done = 0
    for i in range(0, len(lines), batch):
        cutter = groove_cutter(surf, lines[i:i + batch], width, depth, mat_name=mat_name)
        if cutter is None:
            print("groove: no body under", lines[i][0], lines[i][1][:2])
            continue
        if boolean(ob, cutter):
            done += 1
        else:
            print("groove: cut changed nothing", lines[i][0], lines[i][1][:2])
    return done


def _regions(faces):
    left = set(faces)
    out = []
    while left:
        f = left.pop()
        grp, stack = [f], [f]
        while stack:
            cur = stack.pop()
            for e in cur.edges:
                for o in e.link_faces:
                    if o in left:
                        left.remove(o)
                        grp.append(o)
                        stack.append(o)
        out.append(grp)
    return out


def make_windows(ob, parent, glass="Glass", frames=(("Rubber", 0.012, -0.007),), corner=0.03, prefix="body_glass",
                 uv_scale=1.0):
    """Turns the faces of material 'glass' on a shell into set-in panes: each connected patch of glass gets its
    corners eased (a corner vertex slides up to 'corner' metres toward the pane), then one ring of faces per entry of frames (material, width, depth: how far the rest steps in
    (negative) or out) round it, and is split off as its own object (so each pane cracks on its own), with UVs in
    metres. Returns the pane objects."""
    g = Geo.from_object(ob)
    bm = g.bm
    if glass not in g.slots:
        g.bm.free()
        return []
    gi = g.slots.index(glass)
    bm.normal_update()
    regions = _regions([f for f in bm.faces if f.material_index == gi])
    panes = []
    for reg in regions:
        regset = set(reg)
        # ease corners: slide a corner vertex toward the middle of its neighbours
        if corner > 0:
            border = {}
            for f in reg:
                for e in f.edges:
                    if sum(1 for o in e.link_faces if o in regset) == 1:
                        for v in e.verts:
                            border.setdefault(v, []).append(e.other_vert(v))
            moves = {}
            for v, nb in border.items():
                if len(nb) != 2:
                    continue
                a, b = nb[0].co - v.co, nb[1].co - v.co
                if a.length < 1e-9 or b.length < 1e-9:
                    continue
                if a.normalized().dot(b.normalized()) > -0.75:      # more than ~40 degrees off straight
                    m = (a + b) * 0.25
                    if m.length > corner:
                        m *= corner / m.length
                    moves[v] = v.co + m
            for v, co in moves.items():
                v.co = co
        cur = reg
        for (fm, width, depth) in frames:
            res = bmesh.ops.inset_region(bm, faces=cur, thickness=width, depth=depth, use_even_offset=True, use_boundary=True)
            fi = g.mi(fm)
            for f in res["faces"]:
                f.material_index = fi
                f.smooth = True
        panes.append(cur)
    obs = []
    info = []
    for idx, reg in enumerate(panes):
        n = Vector((0, 0, 0))
        c = Vector((0, 0, 0))
        area = 0.0
        for f in reg:
            a = f.calc_area()
            n += f.normal * a
            c += f.calc_center_median() * a
            area += a
        if area < 1e-9:
            continue
        info.append((idx, reg, n.normalized(), c / area))
    names = {}
    for idx, reg, n, c in info:
        if abs(n.x) > max(abs(n.y) * 1.2, 0.5):
            base = "L" if c.x > 0 else "R"
        elif n.y < 0:
            base = "front"
        else:
            base = "rear"
        names.setdefault(base, []).append((c.y, idx))
    label = {}
    for base, lst in names.items():
        lst.sort()
        for k, (_, idx) in enumerate(lst):
            label[idx] = base if len(lst) == 1 else "%s%d" % (base, k + 1)
    for idx, reg, n, c in info:
        pg = Geo()
        pg.slots = [glass]
        vmap = {}
        uvl = pg.bm.loops.layers.uv.new("UVMap")
        u_ax = Vector((0, 0, 1)).cross(n)
        if u_ax.length < 0.2:
            u_ax = Vector((1, 0, 0))
        u_ax.normalize()
        v_ax = n.cross(u_ax).normalized()
        for f in reg:
            vs = []
            for v in f.verts:
                if v not in vmap:
                    vmap[v] = pg.bm.verts.new(v.co)
                vs.append(vmap[v])
            try:
                nf = pg.bm.faces.new(vs)
            except ValueError:
                continue
            nf.smooth = True
            for lp in nf.loops:
                d = lp.vert.co - c
                lp[uvl].uv = (0.5 + d.dot(u_ax) * uv_scale, 0.5 + d.dot(v_ax) * uv_scale)
        obs.append(pg.to_object("%s_%s" % (prefix, label[idx]), parent))
    bmesh.ops.delete(bm, geom=[f for reg in panes for f in reg], context='FACES')
    bm.to_mesh(ob.data)
    for name in g.slots[len(ob.data.materials):]:
        ob.data.materials.append(M[name])
    bm.free()
    return obs


def drop_faces(ob, test):
    g = Geo.from_object(ob)
    g.bm.normal_update()
    doomed = [f for f in g.bm.faces if test(f)]
    if doomed:
        bmesh.ops.delete(g.bm, geom=doomed, context='FACES')
    g.bm.to_mesh(ob.data)
    g.bm.free()
    return len(doomed)


def thicken(ob, thickness=0.022, inner="Interior"):
    """Gives an open shell (a cabin with its panes taken out) an inside and reveals round its openings, so it does
    not vanish when seen through the glass. The new faces are of material 'inner'."""
    names = [m.name for m in ob.data.materials]
    if inner not in names:
        ob.data.materials.append(M[inner])
        names.append(inner)
    n_before = len(ob.data.polygons)
    m = ob.modifiers.new("shell", 'SOLIDIFY')
    m.thickness = thickness
    m.offset = -1.0
    m.use_rim = True
    m.use_even_offset = False       # even offset throws spikes where the shell folds flat (the foot of a screen)
    bake(ob)
    ii = names.index(inner)
    polys = ob.data.polygons
    # modifier order: original faces, inner copies, rim
    for i in range(n_before, len(polys)):
        polys[i].material_index = ii
    ob.data.update()


def round_lamp(geo, c, r, facing=(0, -1, 0), lens="LensClear", bezel="Chrome", bezel_w=0.012, proud=0.010, bulge=0.22,
               inner="LensDeep", N=20, mirror=False, back=0.03):
    """A round lamp at c looking along 'facing': a bezel ring, a domed lens with a darker heart, a can behind.
    Returns the lens faces (for lamp_shell)."""
    g = Geo()
    A = Vector(facing).normalized()
    if bezel:
        prof = [(-back, r + bezel_w * 0.6), (proud * 0.5, r + bezel_w), (proud, r + bezel_w * 0.55), (proud * 0.8, r), (-0.004, r - 0.002)]
        g.lathe(prof, bezel, c, A, N)
    h = r * bulge
    prof = [(0.0, r), (h * 0.55, r * 0.80), (h * 0.9, r * 0.45)]
    lens_faces = g.lathe(prof, lens, c, A, N)
    lens_faces += g.lathe([(h * 0.9, r * 0.45), (h * 1.0, 0.0)], inner or lens, c, A, N)
    g.shade(40)
    lens_set = set(lens_faces)
    order = list(g.bm.faces)
    out = geo.stamp(g, None, mirror)
    res = [out[i] for i, f in enumerate(order) if f in lens_set]
    g.bm.free()
    return res


def rect_lamp(geo, c, w, h, facing=(0, 1, 0), up=(0, 0, 1), parts=(("LensRed", 1.0),), frame="Chrome", frame_w=0.008,
              proud=0.008, depth=0.03, bulge=0.004, r=0.006, gap=0.0025, rows=None, mirror=False, bed=None):
    """A rectangular lamp centred at c, w wide (across 'facing' and 'up') and h high, looking along 'facing'.
    parts: [(lens material, share of the width), ...] from the lamp's left to right as seen from outside; rows: the
    same split top to bottom [(material or None, share)] - None keeps the column's material. A frame round it,
    the lenses slightly domed, the frame showing in thin lines between them - or, with bed (a material), a bed of that
    material under the lenses and the frame as a raised rim round it (a fluted glass over a dark bowl).
    Returns {material: lens faces}."""
    g = Geo()
    A = Vector(facing).normalized()
    Uu = Vector(up).normalized()
    R = Uu.cross(A).normalized()
    O = Vector(c)
    lens_by_mat = {}
    if frame:
        o = rounded_rect(w + frame_w, h + frame_w, r + frame_w / 2, 2) if bed else rounded_rect(w + 2 * frame_w, h + 2 * frame_w, r + frame_w, 2)
        g.prism(o, bed or frame, O - A * depth, R, Uu, depth + proud, bevel=0.0 if bed else min(frame_w * 0.45, 0.004))
        if bed:
            ring = [O + R * a + Uu * b + A * (proud + 0.004 - (depth * 0.7 + proud + 0.004) / 2) for a, b in rounded_rect(w + frame_w, h + frame_w, r + frame_w / 2, 3)]
            g.sweep(ring, rounded_rect(frame_w, depth * 0.7 + proud + 0.004, min(0.003, frame_w * 0.3), 1), frame, up=A, closed=True)
    tot = sum(s for _, s in parts)
    rws = rows or ((None, 1.0),)
    rtot = sum(s for _, s in rws)
    x = -w / 2
    for (mname, share) in parts:
        cw = w * share / tot
        z = h / 2
        for (rm, rshare) in rws:
            ch = h * rshare / rtot
            name = rm or mname
            cx, cz = x + cw / 2, z - ch / 2
            o = rounded_rect(cw - gap, ch - gap, min(r, 0.3 * min(cw, ch)), 2)
            fs = g.prism(o, name, O + R * cx + Uu * cz - A * 0.004, R, Uu, proud + 0.004 + 0.003 + bulge, bevel=bulge + 0.002, seg=2, back=False)
            lens_by_mat.setdefault(name, []).extend(fs)
            z -= ch
        x += cw
    order = list(g.bm.faces)
    index = {f: i for i, f in enumerate(order)}
    out = geo.stamp(g, None, mirror)
    res = {name: [out[index[f]] for f in fs if f in index] for name, fs in lens_by_mat.items()}
    g.bm.free()
    return res


def lamp_shell(name, faces, rig, facing=None, lift=0.005, spread=0.35):
    """A LampRig node from lens faces: the faces looking along 'facing' (all when None), a few millimetres outside."""
    g = Geo()
    g.slots = []
    li = g.mi("LampShell")
    vmap = {}
    keep = []
    for f in faces:
        if not f.is_valid:
            continue
        f.normal_update()
        if facing is not None and f.normal.dot(Vector(facing).normalized()) < spread:
            continue
        keep.append(f)
    if not keep:
        raise ValueError("lamp %s: no lens faces look along %s" % (name, facing))
    vn = {}
    for f in keep:
        for v in f.verts:
            vn[v] = vn.get(v, Vector((0, 0, 0))) + f.normal
    for f in keep:
        vs = []
        for v in f.verts:
            if v not in vmap:
                vmap[v] = g.bm.verts.new(v.co + vn[v].normalized() * lift)
            vs.append(vmap[v])
        try:
            nf = g.bm.faces.new(vs)
        except ValueError:
            continue
        nf.material_index = li
        nf.smooth = True
    return g.to_object(name, rig)


def box_shell(name, rig, lo, hi):
    g = Geo()
    g.box(lo, hi, "LampShell")
    return g.to_object(name, rig)


def seat(geo, x, y, z, w=0.50, mat_name="Seat", cushion=0.48, back_h=0.56, recline=20.0, headrest=True, thick=0.11,
         bolster=0.03, bench=False):
    """A seat facing -Y: the cushion's front edge at y, its top at z (cushion slopes back), centred on x."""
    rb = 0.035
    geo.slab((x, y + cushion / 2, z - thick / 2), (1, 0, 0), (0, math.cos(math.radians(-5)), math.sin(math.radians(-5))),
             (w / 2, cushion / 2, thick / 2), mat_name, rb, 2)
    a = math.radians(recline)
    up = Vector((0, math.sin(a), math.cos(a)))
    base = Vector((x, y + cushion - 0.03, z - 0.03))
    geo.slab(base + up * (back_h / 2) + Vector((0, thick * 0.35, 0)), (1, 0, 0), up, (w / 2, back_h / 2, thick * 0.42), mat_name, rb, 2)
    if bolster > 0 and not bench:
        for s in (-1, 1):
            geo.slab(base + up * (back_h * 0.45) + Vector((s * (w / 2 - 0.03), thick * 0.35 - 0.035, 0)), (1, 0, 0), up,
                     (0.035, back_h * 0.40, thick * 0.42), mat_name, 0.025, 2)
    if headrest:
        xs = (x,) if not bench else (x - w * 0.27, x + w * 0.27)
        for hx in xs:
            top = Vector((hx, base.y, base.z)) + up * (back_h + 0.10) + Vector((0, thick * 0.35, 0))
            geo.slab(top, (1, 0, 0), up, (0.12, 0.085, 0.045), mat_name, 0.03, 2)
            for s in (-1, 1):
                p = Vector((hx + s * 0.05, base.y + thick * 0.35, base.z)) + up * (back_h - 0.02)
                geo.cyl(p, p + up * 0.06, 0.007, "Chrome", 6, caps=False)


# turning part of each steering wheel; finish() parents it as "SteeringWheel" (Cars/SteeringWheelVisual.cs)
STEERING_NODE = "SteeringWheel"
_steering = []


def steering_wheel(geo, c, tilt=24.0, r=0.185, rim_r=0.014, spokes=3, mat_name="Dash", column=0.30):
    """A steering wheel centred at c facing the driver (the rim's axis tilted 'tilt' degrees up from the -Y... +Y
    line), with its column running forward-down. The column stays in geo (it does not turn); the rim, spokes and hub
    become the SteeringWheel node at finish(), modelled in place (origin at the car's, like every body part), so the
    game finds its pivot (the rim's centre) and axis (the rim's normal) from the mesh."""
    a = math.radians(tilt)
    axis = Vector((0, math.cos(a), math.sin(a)))
    turning = Geo()
    turning.torus(c, axis, r, rim_r, mat_name, 20, 6)
    # u across the car, w up the rim (not _perp's, which runs u up the rim and lays the spokes a quarter turn round)
    u = Vector((1, 0, 0))
    w = Vector((0, -math.sin(a), math.cos(a)))
    C = Vector(c)
    hub = C - axis * 0.035
    turning.cyl(hub - axis * 0.02, hub + axis * 0.025, 0.045, mat_name, 10)
    angs = {2: (0, 180), 3: (0, 180, 270), 4: (30, 150, 210, 330)}.get(spokes, (0, 180, 270))
    for d in angs:
        t = math.radians(d)
        dirn = u * math.cos(t) + w * math.sin(t)
        turning.bar(hub + dirn * 0.03, C + dirn * (r - rim_r * 0.5), 0.030, 0.012, mat_name, axis, 0.004)
    geo.cyl(hub - axis * column, hub - axis * 0.02, 0.022, mat_name, 8)
    _steering.append(turning)


def attach_steering(root):
    body = next((o for o in root.children if o.name == "body"), None)
    while _steering:
        g = _steering.pop(0)
        if body is None:
            g.bm.free()
            continue
        g.to_object(STEERING_NODE, body)


def dashboard(geo, y0, y1, z_top, half_w, z_low, mat_name="Dash", cluster_x=0.36, vents=True, console=True):
    """A dashboard across the car: its windscreen edge at y0, its cabin edge at y1 (toward +Y), top at z_top, hanging
    to z_low. An instrument cowl before the driver (the car's left, +X)."""
    prof = [(y0, z_low), (y0, z_top - 0.02), (y0 + 0.05, z_top), (y1 - 0.08, z_top + 0.005), (y1, z_top - 0.05),
            (y1 - 0.02, z_top - 0.16), (y1 - 0.10, z_low)]
    g = Geo()
    g.prism([(p[0], p[1]) for p in prof], mat_name, (-half_w, 0, 0), (0, 1, 0), (0, 0, 1), 2 * half_w, bevel=0.0)
    geo.stamp(g)
    g.bm.free()
    cx = cluster_x
    geo.rbox((cx - 0.17, y1 - 0.17, z_top - 0.01), (cx + 0.17, y1 - 0.01, z_top + 0.065), mat_name, 0.03, 2)
    for dx in (-0.075, 0.075):
        geo.disc((cx + dx, y1 - 0.006, z_top + 0.022), (0, 1, 0.25), 0.045, "LensWhite", 12)
    if vents:
        for vx in (-half_w + 0.12, -0.11, 0.11, half_w - 0.12):
            geo.rbox((vx - 0.06, y1 - 0.012, z_top - 0.115), (vx + 0.06, y1 + 0.004, z_top - 0.065), "Trim", 0.006, 1)
    if console:
        geo.rbox((-0.11, y1 - 0.06, z_low - 0.02), (0.11, y1 + 0.02, z_top - 0.14), mat_name, 0.02, 2)


def gear_lever(geo, x, y, z, h=0.17, mat_name="Dash"):
    geo.cyl((x, y, z), (x, y + 0.02, z + h), 0.008, "Chrome", 6, caps=False)
    geo.ball((x, y + 0.02, z + h + 0.012), 0.024, mat_name, 8, 4)


def rearview_mirror(geo, c, w=0.20, h=0.055):
    geo.rbox((c[0] - w / 2, c[1], c[2] - h), (c[0] + w / 2, c[1] + 0.025, c[2]), "Dash", 0.008, 1)
    geo.poly([(c[0] - w / 2 + 0.01, c[1] + 0.0285, c[2] - h + 0.008), (c[0] + w / 2 - 0.01, c[1] + 0.0285, c[2] - h + 0.008),
              (c[0] + w / 2 - 0.01, c[1] + 0.0285, c[2] - 0.008), (c[0] - w / 2 + 0.01, c[1] + 0.0285, c[2] - 0.008)], "Mirror", (0, 1, 0))
    geo.cyl((c[0], c[1] + 0.012, c[2]), (c[0], c[1] - 0.03, c[2] + 0.05), 0.008, "Dash", 6)


def wiper(geo, surf, pivot_xy, tip_xy, blade=0.42, lift=0.012):
    """A wiper on the screen: its pivot and the blade's middle given in the top view (x, y); arm and blade lie on
    the glass, the blade along the arm."""
    h0, h1 = surf.top(*pivot_xy), surf.top(*tip_xy)
    if h0 is None or h1 is None:
        return []
    p0, p1 = h0[0] + h0[1] * lift, h1[0] + h1[1] * (lift + 0.016)
    fs = geo.bar(p0, p1, 0.014, 0.007, "Trim", h1[1], 0.002)
    fs += geo.cyl(h0[0] - h0[1] * 0.01, h0[0] + h0[1] * (lift + 0.010), 0.015, "Trim", 8)
    arm = (p1 - p0).normalized()
    ends = []
    for sgn in (-1, 1):
        e = p1 + arm * (sgn * blade * 0.5)
        h = surf.ray(e + h1[1] * 0.25, -h1[1])
        ends.append(h[0] + h[1] * 0.007 if h is not None else e)
    fs += geo.bar(ends[0], ends[1], 0.016, 0.010, "Rubber", h1[1], 0.002)
    return fs


def door_handle(geo, surf, y, z, sx, length=0.17, kind="bar", mat_name="Chrome", h=0.022):
    """A door handle on the body side at (y, z): 'bar' (a chrome pull on two feet over a dished recess), 'flap'
    (a flush flap in a dark recess) or 'grip' (a chunky pull)."""
    x0 = surf.x(y, z, sx)
    fs = []
    if kind == "flap":
        fs += geo.rbox((sx * (x0 - 0.02), y - length / 2, z - h), (sx * (x0 + 0.003), y + length / 2, z + h), "Trim", 0.004, 1)
        fs += geo.rbox((sx * (x0 - 0.01), y - length / 2 + 0.012, z - h * 0.2), (sx * (x0 + 0.007), y + length / 2 - 0.012, z + h * 0.75), mat_name, 0.004, 1)
        return fs
    fs += geo.rbox((sx * (x0 - 0.015), y - length / 2 - 0.012, z - h - 0.008), (sx * (x0 + 0.002), y + length / 2 + 0.012, z + h + 0.008), "Trim", 0.006, 1)
    out = 0.024 if kind == "bar" else 0.032
    th = 0.011 if kind == "bar" else 0.018
    fs += geo.rbox((sx * (x0 + out - 0.012), y - length / 2, z - th), (sx * (x0 + out), y + length / 2, z + th), mat_name, 0.005, 2)
    for yy in (y - length / 2 + 0.018, y + length / 2 - 0.018):
        fs += geo.rbox((sx * (x0 - 0.004), yy - 0.011, z - th * 0.8), (sx * (x0 + out - 0.006), yy + 0.011, z + th * 0.8), mat_name, 0.004, 1)
    return fs


def side_mirror(geo, base, sx, w=0.15, h=0.105, d=0.085, arm=0.06, mat_name="Trim", sweep_back=0.0, stalk_drop=0.0, r=0.022):
    """A door mirror: 'base' is where its arm leaves the body (a point on the skin); the head stands 'arm' out
    from it, w wide (across the car), h high, d deep, its glass looking back."""
    bx, by, bz = base
    head_c = Vector((sx * (abs(bx) + arm + w / 2), by + sweep_back, bz + stalk_drop + h * 0.25))
    fs = geo.rbox((head_c.x - w / 2, head_c.y - d / 2, head_c.z - h / 2), (head_c.x + w / 2, head_c.y + d / 2, head_c.z + h / 2), mat_name, r, 2)
    gx0, gx1 = head_c.x - w / 2 + 0.012, head_c.x + w / 2 - 0.012
    gy = head_c.y + d / 2 + 0.0032
    fs += geo.poly([(gx0, gy, head_c.z - h / 2 + 0.012), (gx1, gy, head_c.z - h / 2 + 0.012), (gx1, gy, head_c.z + h / 2 - 0.012),
                    (gx0, gy, head_c.z + h / 2 - 0.012)], "Mirror", (0, 1, 0))
    a = Vector((sx * (abs(bx) - 0.02), by, bz))
    b = Vector((head_c.x - sx * w * 0.30, head_c.y, head_c.z - h * 0.22))
    fs += geo.bar(a, b, 0.05, 0.028, mat_name, (0, 0, 1), 0.008)
    return fs


def exhaust_tip(geo, c, r=0.032, length=0.12, mat_name="Chrome", N=12, facing=(0, 1, 0)):
    A = Vector(facing).normalized()
    prof = [(-length, r * 0.9), (-0.012, r), (0.0, r * 1.06), (0.0, r * 0.82), (-length * 0.8, r * 0.78)]
    fs = geo.lathe(prof[:3], mat_name, c, A, N)
    fs += geo.lathe(prof[2:], ["ChromeDark", "Underbody"], c, A, N)
    fs += geo.disc(Vector(c) - A * length * 0.8, A, r * 0.78, "Underbody", N)
    return fs


def antenna(geo, base, h=0.55, lean=(0.0, 0.25), r=0.004):
    b = Vector(base)
    tip = b + Vector((lean[0], lean[1], 1.0)).normalized() * h
    fs = geo.cyl(b - Vector((0, 0, 0.005)), b + Vector((0, 0, 0.018)), 0.012, "Trim", 8)
    fs += geo.cyl(b, tip, r, "Chrome", 5, r1=r * 0.5)
    return fs


def badge(geo, text, c, facing, height=0.035, up=(0, 0, 1), mat_name="Chrome", depth=0.005, shear=0.0, spacing=1.0):
    A = Vector(facing).normalized()
    Uu = Vector(up).normalized()
    Uu = (Uu - A * Uu.dot(A)).normalized()
    R = Uu.cross(A).normalized()
    return geo.text(text, mat_name, Vector(c) - Uu * (height / 2) - A * 0.004, R, Uu, height, depth + 0.004, shear=shear, spacing=spacing)


def grille_bars(geo, lo, hi, facing_y, n_h=6, n_v=0, bar=0.006, mat_name="Trim", back="GrilleDark", depth=0.03, proud=0.0, flat=False):
    """A grille in the rectangle lo..hi (x, z) on a face at y = facing_y[0] looking along facing_y[1] (-1 front,
    +1 rear): a dark back panel 'depth' behind, n_h horizontal and n_v vertical bars. flat: no recess behind it -
    the dark panel lies at facing_y[0] (set it a few millimetres out of the skin) and the bars stand 'proud' of it."""
    y0, s = facing_y
    (x0, z0), (x1, z1) = lo, hi
    if flat:
        fs = geo.poly([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], back, (0, s, 0))
        for i in range(n_h):
            z = z0 + (z1 - z0) * (i + 0.5) / n_h
            fs += geo.box((x0, y0 - s * 0.002, z - bar / 2), (x1, y0 + s * proud, z + bar / 2), mat_name)
        for i in range(n_v):
            x = x0 + (x1 - x0) * (i + 0.5) / n_v
            fs += geo.box((x - bar / 2, y0 - s * 0.002, z0), (x + bar / 2, y0 + s * max(0.003, proud - 0.003), z1), mat_name)
        return fs
    fs = geo.poly([(x0, y0 - s * depth, z0), (x1, y0 - s * depth, z0), (x1, y0 - s * depth, z1), (x0, y0 - s * depth, z1)], back, (0, s, 0))
    for (xa, xb, za, zb) in ((x0, x0, z0, z1), (x1, x1, z0, z1)):
        fs += geo.poly([(xa, y0 - s * depth, za), (xa, y0, za), (xb, y0, zb), (xb, y0 - s * depth, zb)], back, (1 if xa == x0 else -1, 0, 0))
    fs += geo.poly([(x0, y0 - s * depth, z0), (x1, y0 - s * depth, z0), (x1, y0, z0), (x0, y0, z0)], back, (0, 0, 1))
    fs += geo.poly([(x0, y0 - s * depth, z1), (x1, y0 - s * depth, z1), (x1, y0, z1), (x0, y0, z1)], back, (0, 0, -1))
    yf = y0 + s * proud
    for i in range(n_h):
        z = z0 + (z1 - z0) * (i + 0.5) / n_h
        fs += geo.box((x0, yf, z - bar / 2), (x1, yf - s * depth * 0.5, z + bar / 2), mat_name)
    for i in range(n_v):
        x = x0 + (x1 - x0) * (i + 0.5) / n_v
        fs += geo.box((x - bar / 2, yf - s * 0.003, z0), (x + bar / 2, yf - s * depth * 0.6, z1), mat_name)
    return fs


def bumper_path(half_w, y_face, wrap, corner_r, sign, z, n=5):
    """The centre line of a bumper in the top view: across the car at y_face, round the corners and 'wrap' back
    along the sides. sign: -1 front (the sides run toward +y), +1 rear."""
    back = -sign
    pts = [(half_w, y_face + back * wrap, z), (half_w, y_face, z), (-half_w, y_face, z), (-half_w, y_face + back * wrap, z)]
    return fillet(pts, corner_r, n)


def cab_ring(y, zb, zt, xb, xt, base=0.13, crown=0.0, rail=0.085, mid=0.012):
    """The usual half ring of a greenhouse at station y: 0-1 the base, sunk 'base' into the body; 2 the belt (xb, zb);
    3 mid side; 4 the roof rail's lower edge; 5 the roof's corner; 6 the rail's inner edge; 7, 8 the roof; 9 the
    centre line (zt + crown). Side glass is the strips 2 and 3, windscreen / rear window / roof the strips 6, 7, 8,
    the pillars and roof rails 4 and 5. Low stations (the foot of a screen) keep the same points, drawn together."""
    k = clamp((zt - zb) / 0.30, 0.04, 1.0)
    return [(0.0, y, zb - base), (xb - 0.02, y, zb - base), (xb, y, zb), ((xb + xt) / 2 + mid, y, (zb + zt) / 2 - 0.02 * k),
            (xt + 0.024, y, zt - rail * k), (xt + 0.004, y, zt - 0.032 * k), (xt - 0.05, y, zt - 0.012 * k),
            (xt * 0.62, y, zt - 0.005 * k + 0.45 * crown), (xt * 0.30, y, zt - 0.001 * k + 0.85 * crown), (0.0, y, zt + crown)]


def cockpit(body, stations, top=None, mat_name="Interior"):
    """Hollows the cabin out of the body: stations [(y, half width, floor z)], cut from the floor up through
    everything above. Steps (a seat pan, a parcel shelf) are two stations close together."""
    zt = top if top is not None else max(v.co.z for v in body.data.vertices) + 0.5
    cut = loft([[(0.0, y, zf), (w, y, zf), (w, y, zt), (0.0, y, zt)] for y, w, zf in stations], lambda j, k: mat_name)
    return boolean(body, cut.to_object("cutter"))


def drop_under(ob, surf, eps=0.004):
    def test(f):
        c = f.calc_center_median()
        h = surf.top(c.x, c.y)
        return h is not None and h[0].z > c.z + eps
    return drop_faces(ob, test)


def greenhouse(body, stations, face_mat, skin, levels=1, crease=None, frames=(("Chrome", 0.014, 0.0), ("Rubber", 0.007, -0.006)),
               thickness=0.022, corner=0.03, name="body_cabin"):
    """A cabin from half rings (see cab_ring): lofted, smoothed, its foot under the body skin removed, its "Glass"
    faces turned into framed panes of their own, the shell given an inside. Returns (cabin object, panes)."""
    cab = loft(stations, face_mat, lambda j, e: "CarPaint", crease=crease or (lambda j, k: {2: 0.5, 5: 0.45}.get(j, 0.0)))
    cabin = cab.to_object(name, body)
    subsurf(cabin, levels)
    drop_under(cabin, skin)
    panes = make_windows(cabin, body, frames=frames, corner=corner)
    thicken(cabin, thickness)
    shade_ob(cabin, 40)
    return cabin, panes


def lamp_rig(root, lamps):
    """The LampRig node with one glow shell per entry of lamps {name: lens faces} (call it before the meshes
    holding those faces are turned into objects). Front lamps keep their forward-looking faces, rear ones the
    backward-looking."""
    rig = empty("LampRig", root)
    for name, faces in lamps.items():
        front = name.startswith(("Headlight", "TurnFront"))
        lamp_shell(name, faces, rig, (0, -1, 0) if front else (0, 1, 0))
    return rig


def side_strip(geo, surf, pts, section, mat_name, lift=0.0, step=0.12, up=(0, 0, 1), sx=1, caps=True):
    """A moulding along the left flank of the car: pts [(y, z), ...] in the side view, laid on the skin ('lift' out
    of it). section: [(u, v)] with u out of the body and v along 'up'."""
    path = []
    for p in resample(pts, step):
        h = surf.side(p[0], p[1], sx)
        if h is None:
            continue
        path.append((sx * (abs(h[0].x) + lift), p[0], p[1]))
    if len(path) < 2:
        return []
    return geo.sweep(path, section, mat_name, up=up, caps=caps)


def top_strip(geo, surf, pts, section, mat_name, lift=0.0, step=0.12, up=(0, 0, 1)):
    """A moulding on the upper surfaces: pts [(x, y), ...] in the top view, laid on the skin. section: [(u, v)]
    with v out of the surface (up)."""
    path = []
    for p in resample(pts, step):
        h = surf.top(p[0], p[1])
        if h is None:
            continue
        path.append((p[0], p[1], h[0].z + lift))
    if len(path) < 2:
        return []
    return geo.sweep(path, section, mat_name, up=up)


def framed_grille(geo, c, w, h, facing=-1, frame="Chrome", frame_w=0.02, depth=0.05, proud=0.02, r=0.02, n_h=5, n_v=1,
                  bar=0.008, bar_mat="Chrome", back="GrilleDark", inset=0.012):
    """A radiator grille standing on a front (facing -1) or rear (+1) face: centre c (on the face), w wide, h high;
    a frame 'proud' of the face and reaching 'depth' back, a dark back, level and upright bars set 'inset' back."""
    cx, cy, cz = c
    s = facing
    outline = rounded_rect(w - frame_w, h - frame_w, r, 3)
    path = [(cx + u, cy + s * (proud - (proud + depth) / 2), cz + v) for u, v in outline]
    geo.sweep(path, rounded_rect(frame_w, proud + depth, min(0.006, frame_w * 0.3), 2), frame, up=(0, s, 0), closed=True)
    x0, x1 = cx - w / 2 + frame_w * 0.8, cx + w / 2 - frame_w * 0.8
    z0, z1 = cz - h / 2 + frame_w * 0.8, cz + h / 2 - frame_w * 0.8
    yb = cy - s * depth * 0.6
    geo.poly([(x0, yb, z0), (x1, yb, z0), (x1, yb, z1), (x0, yb, z1)], back, (0, s, 0))
    yf = cy + s * (proud - inset)
    for i in range(n_h):
        z = z0 + (z1 - z0) * (i + 0.5) / n_h
        geo.box((x0, yf, z - bar / 2), (x1, yf - s * 0.02, z + bar / 2), bar_mat)
    for i in range(n_v):
        x = x0 + (x1 - x0) * (i + 0.5) / n_v
        geo.box((x - bar * 0.75, yf + s * 0.003, z0), (x + bar * 0.75, yf - s * 0.016, z1), bar_mat)


PANELS = ("bumper_front", "bumper_rear", "bonnet", "boot", "door_L", "door_R", "mirror_L", "mirror_R", "grille", "headlamp_L",
          "headlamp_R")       # the crash panels (body_panel_<name>) the game knows; a car without one gives its own list
PANELS4 = PANELS + ("rdoor_L", "rdoor_R")     # the same for a car with four doors


def finish(root, rig, name, out, zfix=True, panels=()):
    """The last steps of every generator: overlapping coplanar faces pulled apart, n-gons split, the report and the
    checks of the spec printed, the .blend saved. panels: the crash panels the car must have (PANELS, less what it
    lacks), checked by panel_check."""
    import realcar_zfix
    attach_steering(root)
    if os.environ.get("CAR_ZDEBUG"):
        zreport(root)
    if zfix:
        realcar_zfix.resolve(root, protect=("body",) + tuple(PROTECT))
    finish_root(root, rig)
    rep = report(root, rig)
    errors = check(root, rig, name, panels)
    save(out)
    return rep, errors


SKIN_MATS = ("CarPaint", "Cladding", "TrimGrey", "Trim", "Bumper", "Rubber", "Chrome")


def tuck_under(body, axles, arch, keep=(), mats=("Exhaust", "Chassis"), margin=0.012):
    """Lifts the underbody's exhaust and chassis pieces that hang below the body's lower edge to just above it: seen from
    the side behind a wheel they read as a loose black block. The edge is measured beside each piece outside the wheel
    arches (axles' y, arch radius); a piece only inside an arch is left. Vertices near a `keep` point (where a tail pipe
    meets its tip) keep their place, so the pipe still runs into the tip. Prints what it moved."""
    under = next(o for o in body.children if o.name.startswith("body_under"))
    skin = []
    for ob in [body] + list(body.children_recursive):
        if ob.type != 'MESH' or ob is under or any(k in ob.name for k in ("under", "interior", "wheel", "glass", "lamp")):
            continue
        mw = ob.matrix_world
        names = [s.material.name if s.material else "" for s in ob.material_slots]
        me = ob.data
        for poly in me.polygons:
            n = names[poly.material_index] if poly.material_index < len(names) else ""
            if n.startswith(SKIN_MATS):
                for i in poly.vertices:
                    skin.append(mw @ me.vertices[i].co)
    outside = lambda y: all(abs(y - a) > arch * 1.05 for a in axles)
    mw, inv = under.matrix_world, under.matrix_world.inverted()
    bm = bmesh.new()
    bm.from_mesh(under.data)
    bm.faces.ensure_lookup_table()
    names = [s.material.name if s.material else "" for s in under.material_slots]
    seen = set()
    moved = 0
    for f in bm.faces:
        if f.index in seen:
            continue
        stack, island = [f], []
        while stack:
            g = stack.pop()
            if g.index in seen:
                continue
            seen.add(g.index)
            island.append(g)
            for e in g.edges:
                stack.extend(h for h in e.link_faces if h.index not in seen)
        if names[island[0].material_index] not in mats:
            continue
        verts = list({v for g in island for v in g.verts})
        world = [mw @ v.co for v in verts]
        out = [p for p in world if outside(p.y)]
        if not out:
            continue
        y0, y1 = min(p.y for p in out), max(p.y for p in out)
        edge = [p.z for p in skin if y0 - 0.05 <= p.y <= y1 + 0.05 and abs(p.x) > 0.25]
        if not edge:
            continue
        lift = min(edge) + margin - min(p.z for p in out)
        if lift <= 0.0:
            continue
        for v, p in zip(verts, world):
            share = 1.0
            for k in keep:
                d = (Vector(k) - p).length
                share = min(share, smooth01((d - 0.1) / 0.2))
            v.co = inv @ (p + Vector((0.0, 0.0, lift * share)))
        moved += 1
        print("TUCK %-8s y %.2f..%.2f up %.3f" % (names[island[0].material_index], y0, y1, lift))
    bm.to_mesh(under.data)
    bm.free()
    under.data.update()
    return moved


WHEELS = ("wheel-front-left", "wheel-front-right", "wheel-back-left", "wheel-back-right")
LAMPS = ("Headlight_L", "Headlight_R", "Brake_L", "Brake_R", "TurnFront_L", "TurnFront_R")


def finish_root(root, rig):
    for ob in root.children_recursive:
        if ob.type != 'MESH':
            continue
        g = Geo.from_object(ob)
        ng = [f for f in g.bm.faces if len(f.verts) > 4]
        if ng:
            bmesh.ops.triangulate(g.bm, faces=ng, quad_method='BEAUTY', ngon_method='BEAUTY')
        loose = [v for v in g.bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(g.bm, geom=loose, context='VERTS')
        g.bm.to_mesh(ob.data)
        g.bm.free()


def report(root, rig):
    """Prints what was built; returns {'body_min', 'body_max', 'tris', 'wheels': {name: (centre, radius)}}."""
    mn = Vector((1e9, 1e9, 1e9))
    mx = Vector((-1e9, -1e9, -1e9))
    tris = body_tris = 0
    wheels = {}
    rows = []
    for ob in root.children_recursive:
        if ob.type != 'MESH' or ob == rig:
            continue
        t = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        in_wheel = any(ob.name == w or (ob.parent and ob.parent.name == w) for w in WHEELS)
        if ob.parent == rig:
            continue
        tris += t
        rows.append((ob.name, len(ob.data.vertices), t))
        if in_wheel:
            if ob.name in WHEELS:
                zs = [v.co.z for v in ob.data.vertices]
                ys = [v.co.y for v in ob.data.vertices]
                wheels[ob.name] = (tuple(round(c, 4) for c in ob.matrix_world.translation),
                                   round((max(zs) - min(zs)) / 2, 4), round((max(ys) - min(ys)) / 2, 4))
            continue
        body_tris += t
        for v in ob.data.vertices:
            w = ob.matrix_world @ v.co
            for i in range(3):
                mn[i] = min(mn[i], w[i])
                mx[i] = max(mx[i], w[i])
    for r in rows:
        print("  PART %-26s verts %6d tris %6d" % r)
    print("BODY BBOX", tuple(round(c, 3) for c in mn), tuple(round(c, 3) for c in mx), "BODY TRIS", body_tris, "ALL TRIS", tris)
    for k in WHEELS:
        print("  WHEEL", k, wheels.get(k))
    return {"body_min": tuple(mn), "body_max": tuple(mx), "tris": tris, "body_tris": body_tris, "wheels": wheels}


def check(root, rig, name, panels=()):
    """The spec's rules (ARABA_MODELI_TEKNIK.md) held against the model; prints CHECK lines, returns the errors."""
    errors = []
    def err(msg):
        errors.append(msg)
        print("CHECK ERROR", msg)
    if panels:
        panel_check(root, panels, err)
    if root.name != name:
        err("root is %r, not %r" % (root.name, name))
    kids = {o.name: o for o in root.children}
    for w in WHEELS:
        if w not in kids:
            err("missing " + w)
    if "body" not in kids:
        err("missing body")
    for o in [root] + list(root.children_recursive):
        if any(abs(a) > 1e-6 for a in o.rotation_euler) or any(abs(s - 1.0) > 1e-6 for s in o.scale):
            err("%s has a rotation or scale" % o.name)
        if o.type == 'MESH' and o.name not in WHEELS and o.location.length > 1e-6 and not (o.parent and o.parent.name in WHEELS):
            err("%s is moved off the origin" % o.name)
    radii = []
    for w in WHEELS:
        o = kids.get(w)
        if not o or o.type != 'MESH':
            continue
        zs = [v.co.z for v in o.data.vertices]
        ys = [v.co.y for v in o.data.vertices]
        xs = [v.co.x for v in o.data.vertices]
        if abs(max(zs) + min(zs)) > 2e-3 or abs(max(ys) + min(ys)) > 2e-3:
            err("%s: pivot is not at the wheel's centre" % w)
        r = (max(zs) - min(zs)) / 2
        radii.append(r)
        if abs(o.location.z - r) > 3e-3:
            err("%s: bottom is at z %.4f, not on the ground" % (w, o.location.z - r))
        left = "left" in w
        if (o.location.x > 0) != left:
            err("%s is on the wrong side" % w)
        front = "front" in w
        if (o.location.y < 0) != front:
            err("%s is at the wrong end" % w)
    if radii and max(radii) - min(radii) > 1e-3:
        err("wheel radii differ: %s" % [round(r, 4) for r in radii])
    lamps = {o.name: o for o in rig.children}
    for l in LAMPS:
        if l not in lamps:
            err("missing lamp " + l)
    for n, o in lamps.items():
        if o.type != 'MESH' or not len(o.data.polygons):
            err("lamp %s has no mesh" % n)
            continue
        cs = [o.matrix_world @ v.co for v in o.data.vertices]
        c = sum(cs, Vector((0, 0, 0))) / len(cs)
        mn = Vector((min(p.x for p in cs), min(p.y for p in cs), min(p.z for p in cs)))
        mx = Vector((max(p.x for p in cs), max(p.y for p in cs), max(p.z for p in cs)))
        c = (mn + mx) / 2
        left = n.endswith("_L")
        if (c.x > 0) != left:
            err("lamp %s is on the wrong side (x %.3f)" % (n, c.x))
        front = n.startswith("Headlight") or n.startswith("TurnFront")
        if (c.y < 0) != front:
            err("lamp %s is at the wrong end (y %.3f)" % (n, c.y))
        if abs(c.x) > 1.1:
            err("lamp %s is too far out (x %.3f)" % (n, c.x))
        print("  LAMP %-12s centre (%.3f %.3f %.3f) tris %d" % (n, c.x, c.y, c.z, sum(len(p.vertices) - 2 for p in o.data.polygons)))
    paint = False
    for o in root.children_recursive:
        if o.type != 'MESH':
            continue
        used = {p.material_index for p in o.data.polygons}
        for i, m in enumerate(o.data.materials):
            if i in used and m.name.startswith("CarPaint"):
                paint = True
        if o.parent != rig and o != rig and any(len(p.vertices) > 4 for p in o.data.polygons):
            err("%s still has n-gons" % o.name)
    if not paint:
        err("no CarPaint material in use")
    print("CHECK", "OK" if not errors else "%d ERRORS" % len(errors))
    return errors


CAVITY_MATS = ("PanelCavity", "EngineBay", "BootLiner")


def _tris_of(ob, mats=None, shrink=0.0):
    """World triangles of an object (only faces of the materials 'mats'), each drawn in toward its middle by 'shrink'."""
    me = ob.data
    me.calc_loop_triangles()
    names = [mm.name if mm else "" for mm in me.materials]
    mw = ob.matrix_world
    out = []
    for lt in me.loop_triangles:
        if mats is not None and (lt.material_index >= len(names) or not names[lt.material_index].startswith(mats)):
            continue
        ps = [mw @ me.vertices[i].co for i in lt.vertices]
        c = (ps[0] + ps[1] + ps[2]) / 3.0
        out.append([c + (p - c) * (1.0 - shrink) for p in ps])
    return out


def _bvh(tris):
    vs, fs = [], []
    for t in tris:
        fs.append((len(vs), len(vs) + 1, len(vs) + 2))
        vs.extend(t)
    return BVHTree.FromPolygons(vs, fs) if fs else None


LENS_MATS = ("Glass", "Lens", "EyeLens", "Lamp")     # what a lamp that is a crash panel shows (its paint is the skin's)


def panel_check(root, expect, err):
    """The crash panels: each expected body_panel_<name> there and not empty (a PANELCHECK line each: tris with its
    glass / lamps, size, open edges), no face of a panel lying on a face of
    the body or of another panel (z-fighting), and the body's cavities (PanelCavity, EngineBay, BootLiner) clear of
    the lamps (they would show through the lens; a lamp that is a crash panel is tested by its lens and housing only:
    its painted edge stands on its own cavity's rim)."""
    import realcar_zfix
    obs = [o for o in root.children_recursive if o.type == 'MESH' and len(o.data.polygons) and not (o.parent and o.parent.name == "LampRig")]
    body = next((o for o in obs if o.name == "body"), None)
    pan = [o for o in obs if o.name.lower().startswith("body_panel_")]
    for p in expect:
        nm = "body_panel_" + p
        main = next((o for o in pan if o.name == nm), None)
        if main is None:
            err("panel %s is missing" % nm)
            continue
        parts = [o for o in pan if o.name.lower().startswith(nm.lower())]
        tris = sum(len(lt.vertices) - 2 for o in parts for lt in o.data.polygons)
        cs = [o.matrix_world @ v.co for o in parts for v in o.data.vertices]
        mn = Vector((min(c.x for c in cs), min(c.y for c in cs), min(c.z for c in cs)))
        mx = Vector((max(c.x for c in cs), max(c.y for c in cs), max(c.z for c in cs)))
        bm = bmesh.new()
        bm.from_mesh(main.data)
        opn = sum(1 for e in bm.edges if len(e.link_faces) < 2)
        bm.free()
        print("  PANELCHECK %-24s tris %5d (%s) size %.2f x %.2f x %.2f centre (%.2f %.2f %.2f) open edges %d" % (
            nm, tris, ", ".join(o.name[len(nm):] or "main" for o in parts), mx.x - mn.x, mx.y - mn.y, mx.z - mn.z,
            (mn.x + mx.x) / 2, (mn.y + mx.y) / 2, (mn.z + mx.z) / 2, opn))
        if main.location.length > 1e-6 or (main.parent and main.parent.name != "body"):
            err("panel %s must sit under body at the origin" % nm)
    if body is not None and pan:
        objs = [body] + pan
        pairs, (V, T, OID, PID, N, P0) = realcar_zfix.find_pairs(objs)
        bad = {}
        for i, j, ar, hs in pairs:
            a, b = objs[int(OID[i])].name, objs[int(OID[j])].name
            if a != b:
                bad[(a, b)] = bad.get((a, b), 0) + 1
        for (a, b), k in bad.items():
            err("%s and %s have %d faces lying on each other" % (a, b, k))
        cav = _bvh(_tris_of(body, CAVITY_MATS, 0.03))
        hits = 0
        if cav is not None:
            for o in obs:
                if o is body or "lamp" not in o.name.lower():
                    continue
                t = _bvh(_tris_of(o, LENS_MATS if o in pan else None, 0.03))
                if t is None:
                    continue
                k = len(cav.overlap(t))
                if k:
                    hits += k
                    err("the body's cavity crosses %s (%d triangle pairs): it shows through the lens" % (o.name, k))
        print("  PANELCHECK %d panels, %d lie-on-each-other pairs, cavity crosses lamps %d" % (len(pan), sum(bad.values()), hits))


def side_pair(geo, name, parent=None):
    """A part built on the car's left (+X) as two objects: <name>_L as built and <name>_R its mirror image (a crash
    panel such as a mirror: body_panel_mirror). Frees geo."""
    r = Geo()
    r.stamp(geo, mirror=True)
    return geo.to_object(name + "_L", parent), r.to_object(name + "_R", parent)


def merge_into(ob, geo, mirror=False):
    """Adds a Geo's faces to an existing mesh object (in its own coordinates; mirror: reflected x -> -x)."""
    g = Geo.from_object(ob)
    g.stamp(geo, mirror=mirror)
    g.bm.normal_update()
    g.bm.to_mesh(ob.data)
    me = ob.data
    for nm in g.slots[len(me.materials):]:
        me.materials.append(M[nm])
    g.bm.free()
    me.update()
    return ob


def silhouette(surf, y_of, top, step=0.1, i0=2):
    """The centre line's height over the measured side silhouette (a list, one value every 'step' from the nose):
    (min, max) error in metres."""
    err = []
    for i in range(i0, len(top) - 1):
        h = surf.top(0.0, y_of(i * step))
        if h is not None:
            err.append(h[0].z - top[i])
    return (round(min(err), 3), round(max(err), 3)) if err else None


def zreport(root, limit=40):
    """Lists the same-facing coplanar overlaps realcar_zfix would pull apart (to remove them at the source)."""
    import realcar_zfix
    bpy.context.view_layer.update()
    objs = [o for o in root.children_recursive if o.type == 'MESH' and len(o.data.polygons)]
    pairs, (Vv, T, OID, PID, N, P0) = realcar_zfix.find_pairs(objs)
    groups = {}
    for i, j, ar, hs in pairs:
        oi, oj = objs[int(OID[i])], objs[int(OID[j])]
        pi, pj = oi.data.polygons[int(PID[i])], oj.data.polygons[int(PID[j])]
        mi = oi.data.materials[pi.material_index].name if oi.data.materials else "-"
        mj = oj.data.materials[pj.material_index].name if oj.data.materials else "-"
        key = (oi.name, mi, oj.name, mj)
        g = groups.setdefault(key, [0, 0.0, None, None])
        g[0] += 1
        g[1] += ar
        if g[2] is None:
            g[2] = tuple(round(c, 3) for c in (oi.matrix_world @ pi.center))
            g[3] = (tuple(round(c, 2) for c in N[i].tolist()), round(sum(hs) / len(hs) * 1000, 2))
    print("ZREPORT %d pairs in %d groups" % (len(pairs), len(groups)))
    for key, g in sorted(groups.items(), key=lambda kv: -kv[1][1])[:limit]:
        print("  ZPAIR %-16s %-10s | %-16s %-10s n=%3d area=%.5f at %s normal %s gap %s mm" % (key + (g[0], g[1], g[2]) + g[3]))
    return len(pairs)


def save(out):
    if out:
        bpy.ops.wm.save_as_mainfile(filepath=out)
        print("SAVED", out)


ENGINE_COVERS = {"red": "EngineCoverRed", "blue": "EngineCoverBlue", "silver": "EngineCoverSilver", "black": "EngineCover",
                 "orange": "EngineCoverOrange"}


def _hull2(pts):
    """Convex hull of 2D points, counter-clockwise."""
    pts = sorted(set(pts))
    if len(pts) < 3:
        return pts

    def cr(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo_, up_ = [], []
    for p in pts:
        while len(lo_) >= 2 and cr(lo_[-2], lo_[-1], p) <= 0:
            lo_.pop()
        lo_.append(p)
    for p in reversed(pts):
        while len(up_) >= 2 and cr(up_[-2], up_[-1], p) <= 0:
            up_.pop()
        up_.append(p)
    return lo_[:-1] + up_[:-1]


def engine(geo, lo, hi, layout="inline", n=4, along_y=False, slant=0.0, bank=90.0, turbo=False, intake=None, diesel=False,
           aircooled=False, front=-1, battery=True, mats=None, cover=None, radiator=None, ignition=None, dress=None):
    """An engine (1.5-3.5k triangles) filling the box lo..hi (world, metres; keep its top 3-4 cm under the lid's back),
    built to read at game distance: countable cylinders (coil packs or plug leads, intake runners, header pipes),
    mid-tone metals and a coloured cam cover. layout: "inline" (n cylinders, leaning 'slant' degrees: one cam cover
    with an oil filler), "v" (n, 'bank' degrees between the banks: two covers, intake in the valley), "flat" (boxer:
    finned cylinders lying either side; aircooled: the upright fan in its shroud), "twin" (an air-cooled twin: two
    finned cylinders beside a round fan housing), "electric" (ribbed motor drum, inverter, orange cables, coolant
    lines), "heart" (organic: a lump with vessels; give mats). along_y: the crank runs along the car, else across.
    front: the end (sign along the crank) the belt is on. turbo: the snail and the intercooler pipe. intake: None
    (plenum and runners), "cleaner" (round air cleaner on a carburettor), "trumpets" (a race engine's open
    trumpets, one per cylinder), "blower" (supercharger with its belt), "box" (same as None). diesel: a heavier iron
    block, injectors and their lines instead of coils. cover: the cam cover colour, "red" "blue" "silver" "black"
    "orange", a material name or an (r, g, b). radiator: a world point the top radiator hose runs to (front
    engines; the bottom hose meets the box's face below it). ignition: "coils" or "leads" (plug leads to a
    distributor; default with intake "cleaner"). dress: the bay's battery, reservoirs and air box in the free
    corners (default for front engines). mats: overrides of {"block", "head", "cover", "metal", "bright", "header",
    "hose", "cable", "plastic", ...}. Everything is kept inside the box. Prints an ENGINE line; returns the faces."""
    m = {"block": "EngineIron" if diesel else "EngineBlock", "head": "EngineBlock", "cover": "EngineCover",
         "metal": "EngineMetal", "bright": "EngineBright", "header": "EngineHeader", "hose": "Hose", "cable": "HVOrange",
         "plastic": "EnginePlastic", "battery": "Battery", "tank": "Reservoir", "capred": "CapRed",
         "capyellow": "CapYellow", "capblue": "CapBlue"}
    if cover is not None:
        if isinstance(cover, str):
            m["cover"] = ENGINE_COVERS.get(cover, cover)
        else:
            if "EngineCoverPaint" not in M:
                mat("EngineCoverPaint", tuple(cover), 0.0, 0.7)
            m["cover"] = "EngineCoverPaint"
    m.update(mats or {})
    lo, hi = Vector(lo), Vector(hi)
    base = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    ax = Vector((0, 1, 0)) if along_y else Vector((1, 0, 0))
    bx = Vector((1, 0, 0)) if along_y else Vector((0, 1, 0))
    up = Vector((0, 0, 1))
    La = (hi.y - lo.y) if along_y else (hi.x - lo.x)
    Wb = (hi.x - lo.x) if along_y else (hi.y - lo.y)
    H = hi.z - lo.z
    fs = []
    t0 = geo.tris()
    sf = 1 if front > 0 else -1            # the belt end along the crank
    xs = 1 if along_y else -1              # exhaust side across the crank (across the car: toward its nose)
    si = -xs                               # intake side
    k = 1.15 if diesel else 1.0
    if ignition is None:
        ignition = "leads" if intake == "cleaner" else "coils"
    if dress is None:
        dress = base.y < 0 and layout in ("inline", "v")

    def P(a, b, z):
        return base + ax * a + bx * b + up * z

    def D(a, b, z):
        return ax * a + bx * b + up * z

    def blk(a, b, z, ha, hb, hz, mat_, tilt=0.0, r=0.0, seg=1):
        t = math.radians(tilt)
        Y = bx * math.cos(t) + up * math.sin(t)
        fs.extend(geo.slab(P(a, b, z), ax, Y, (ha, hb, hz), mat_, r, seg))

    def slabd(c, xd, yd, half, mat_, r=0.0):
        fs.extend(geo.slab(P(*c), D(*xd), D(*yd), half, mat_, r, 1))

    def pipe(pts, r, mat_, N=6):
        fs.extend(geo.tube([P(*p) for p in pts], r, mat_, N))

    def cyl(p0, p1, r, mat_, N=10, r1=None):
        fs.extend(geo.cyl(P(*p0), P(*p1), r, mat_, N, r1=r1))

    def lathe(prof, mats_, p0, p1, N=10):
        o = P(*p0)
        fs.extend(geo.lathe(prof, mats_, o, (P(*p1) - o).normalized(), N))

    def trumpet(p0, p1, r0, r1, N=8):
        h = (P(*p1) - P(*p0)).length
        lathe([(0.0, r0), (h, r1), (h, 0.74 * r1), (0.35 * h, 0.72 * r0)], [m["bright"], m["bright"], m["plastic"]], p0, p1, N)

    def R(F, u, v):                        # bank frame (u across the bank, v up its cylinders) -> (b, z)
        bb, zb, t = F
        c, s = math.cos(math.radians(t)), math.sin(math.radians(t))
        return bb + u * c - v * s, zb + u * s + v * c

    def Q(F, a, u, v):
        b, z = R(F, u, v)
        return (a, b, z)

    def blkF(F, a, u, v, ha, hu, hv, mat_, r=0.0, seg=1):
        b, z = R(F, u, v)
        blk(a, b, z, ha, hu, hv, mat_, F[2], r, seg)

    def bank_(F, a0, L, nb, hb, hh, hc, wbk, wh, wc):
        """block, head and cam cover of one bank; returns the cylinders' a, their pitch and the cover's top v"""
        blkF(F, a0, 0, hb / 2, L / 2, wbk / 2, hb / 2, m["block"])
        blkF(F, a0, 0, hb + hh / 2, L / 2 - 0.004, wh / 2, hh / 2, m["head"], 0.006)
        blkF(F, a0, 0, hb + hh + hc / 2, L / 2 - 0.016, wc / 2, hc / 2, m["cover"], min(0.42 * hc, 0.22 * wc), 2)
        pitch = (L - 0.05) / nb
        return [a0 - (L - 0.05) / 2 + pitch * (i + 0.5) for i in range(nb)], pitch, hb + hh + hc

    def tops(F, As, pitch, vtop, wc):
        """what sits on a cam cover, one per cylinder: coil packs or injectors"""
        if diesel:
            for a in As:
                cyl(Q(F, a, 0, vtop - 0.01), Q(F, a, 0, vtop + 0.030), 0.013, m["bright"], 8)
        elif ignition == "coils":
            rc = min(0.021, 0.27 * pitch)
            hcl = min(0.07 * H, 0.032)
            for a in As:
                cyl(Q(F, a, 0, vtop - 0.01), Q(F, a, 0, vtop + hcl), rc, m["plastic"], 8)
                cyl(Q(F, a, 0, vtop + hcl), Q(F, a, 0, vtop + hcl + 0.006), 0.7 * rc, m["metal"], 8)

    def injector_lines(F, As, vtop, wc, pump):
        for j, a in enumerate(As):
            q = pump[0] + (j - (len(As) - 1) / 2) * 0.012
            pipe([(q, pump[1], pump[2]), Q(F, a, si * (0.5 * wc + 0.012), vtop + 0.012), Q(F, a, 0, vtop + 0.030)], 0.0055,
                 m["bright"], 4)

    def headers(F, As, so, wh, hb, hh, acol, bcol, zcol, rh, reach):
        """one pipe per cylinder from the head's side down into a collector running along the block"""
        for a in As:
            p0 = Q(F, a, so * (wh / 2 - 0.004), hb + 0.5 * hh)
            p1 = Q(F, a, so * (wh / 2 + reach), hb + 0.35 * hh)
            p2 = (0.6 * a + 0.4 * acol, bcol, max(zcol + 0.06 * H, 0.5 * (p1[2] + zcol)))
            pipe([p0, p1, p2, (acol, bcol, zcol)], rh, m["header"], 6)

    def pulleys(a_bp, wheels, w=0.014):
        """belt-driven accessories: pulleys [(b, z, r), ...] in the plane a_bp and the belt around them"""
        for b, z, r in wheels:
            cyl((a_bp - w, b, z), (a_bp + w, b, z), r, m["metal"], 12)
            cyl((a_bp + w * 0.9, b, z), (a_bp + w * 1.15, b, z), 0.35 * r, m["bright"], 8)
        pts = []
        for b, z, r in wheels:
            for kk in range(12):
                t = 2 * math.pi * kk / 12
                pts.append((round(b + (r + 0.004) * math.cos(t), 5), round(z + (r + 0.004) * math.sin(t), 5)))
        hull = _hull2(pts)
        path = [P(a_bp, b, z) for b, z in hull]
        sec = [(-0.003, -0.9 * w), (0.003, -0.9 * w), (0.003, 0.9 * w), (-0.003, 0.9 * w)]
        fs.extend(geo.sweep(path, sec, m["hose"], up=ax, closed=True))

    def turbo_at(a, b, z, r, toward):
        """the snail: turbine housing (exhaust side), centre and compressor; returns the compressor outlet"""
        sa = -sf
        cyl((a - sa * 0.9 * r, b, z), (a - sa * 0.2 * r, b, z), r, m["header"], 12)
        cyl((a - sa * 0.2 * r, b, z), (a + sa * 0.2 * r, b, z), 0.45 * r, m["metal"], 8)
        cyl((a + sa * 0.2 * r, b, z), (a + sa * 0.85 * r, b, z), 1.05 * r, m["bright"], 12)
        fs.extend(geo.torus(P(a + sa * 0.55 * r, b, z), ax, 0.95 * r, 0.32 * r, m["bright"], 12, 6))
        cyl((a + sa * 0.85 * r, b, z), (a + sa * 1.05 * r, b, z), 0.5 * r, m["plastic"], 10)
        return (a + sa * 0.55 * r, b + toward * 0.3 * r, z + 0.9 * r)

    # free places in the bay for the battery, reservoirs and air box: (belt end?, side sign) -> a and b ranges
    def slot(belt_end, sb):
        sa = sf if belt_end else -sf
        if along_y:
            ar = (0.08, 0.40) if belt_end else (0.12, 0.48)
            br = (0.35, 0.49)
        else:
            ar, br = (0.37, 0.49), (0.27, 0.49)
        a0, a1 = sorted((sa * ar[0] * La, sa * ar[1] * La))
        b0, b1 = sorted((sb * br[0] * Wb, sb * br[1] * Wb))
        return (a0, a1), (b0, b1), sa, sb

    def corner(s, ha, hb):
        """centre of a piece ha x hb pushed into the outer corner of slot s"""
        (a0, a1), (b0, b1), sa, sb = s
        ha, hb = min(ha, (a1 - a0) / 2), min(hb, (b1 - b0) / 2)
        return (a1 - ha if sa > 0 else a0 + ha), (b1 - hb if sb > 0 else b0 + hb), ha, hb

    def battery_(s):
        a, b, ha, hb = corner(s, 0.12, 0.085)
        hz = min(0.095, 0.24 * H)
        blk(a, b, hz + 0.004, ha, hb, hz, m["battery"], 0.0, 0.008)
        rt = min(0.016, 0.3 * hb)
        for j, cm in ((-1, m["capred"]), (1, m["plastic"])):
            cyl((a + j * 0.6 * ha, b - 0.45 * hb * s[3], 2 * hz + 0.002), (a + j * 0.6 * ha, b - 0.45 * hb * s[3], 2 * hz + 0.022),
                rt, cm, 8)
        blk(a, b + 0.3 * hb * s[3], 2 * hz + 0.008, 0.6 * ha, 0.012, 0.004, m["metal"])
        return a, b

    def reservoir(s, cap, tall=1.0):
        a, b, ha, hb = corner(s, 0.075, 0.07)
        hz = min(0.13 * tall, 0.27 * H * tall)
        blk(a, b, hz + 0.01, ha, hb, hz, m["tank"], 0.0, min(0.025, 0.45 * min(ha, hb, hz)), 2)
        rc = min(0.026, 0.55 * min(ha, hb))
        cyl((a, b, 2 * hz + 0.008), (a, b, 2 * hz + 0.032), rc, m[cap], 10)
        return a, b, 2 * hz

    def airbox(s, to):
        a, b, ha, hb = corner(s, 0.14, 0.10)
        ha, hb = ha - 0.005, hb - 0.005
        hz = min(0.075, 0.18 * H)
        zc_ = min(0.42 * H, H - 2 * hz - 0.02)
        blk(a, b, zc_, ha, hb, hz, m["plastic"], 0.0, 0.02, 2)
        blk(a, b, zc_ + 0.15 * hz, ha + 0.004, hb + 0.004, 0.006, m["metal"])
        rd = min(0.032, 0.5 * hz)
        pipe([(a - s[2] * 0.4 * ha, b - s[3] * 0.5 * hb, zc_ + hz), (a - s[2] * 0.4 * ha, b - s[3] * 0.8 * hb, zc_ + hz + rd),
              ((a + to[0]) / 2, (b + to[1]) / 2, max(zc_ + hz + rd, to[2]) + 0.01), to], rd, m["hose"], 8)

    def booster(s):
        a, b, ha, hb = corner(s, 0.11, 0.12)
        r = min(ha, hb, 0.26 * H)
        z = r + 0.06 * H
        if along_y:     # the firewall is the far end: the booster's axis runs along the crank
            ae = s[0][1] if s[2] > 0 else s[0][0]
            cyl((ae, b, z), (ae - s[2] * 0.07, b, z), r, m["plastic"], 14)
            cyl((ae - s[2] * 0.07, b, z), (ae - s[2] * 0.16, b, z), 0.25 * r, m["metal"], 8)
            reservoir_pt = (ae - s[2] * 0.12, b, z + 0.25 * r)
        else:           # across: the firewall is behind (+b)
            be = 0.49 * Wb
            cyl((a, be, z), (a, be - 0.07, z), r, m["plastic"], 14)
            cyl((a, be - 0.07, z), (a, be - 0.16, z), 0.25 * r, m["metal"], 8)
            reservoir_pt = (a, be - 0.12, z + 0.25 * r)
        x, y, zz = reservoir_pt
        blk(x, y, zz + 0.025, 0.03, 0.03, 0.025, m["tank"], 0.0, 0.008)
        cyl((x, y, zz + 0.05), (x, y, zz + 0.065), 0.018, m["capyellow"], 8)

    tb = None          # throttle: where the air box duct ends
    therm = None       # thermostat: where the top radiator hose starts
    wpump = None
    if layout == "inline":
        Lc, ac = 0.66 * La, -sf * 0.02 * La
        wbk = min(0.30 * Wb, 0.20) * k
        wh, wc = 1.08 * wbk, 0.92 * wbk
        zb = 0.10 * H
        F = (0.0, zb, slant)
        hb, hh, hc = 0.43 * H, 0.16 * H, 0.12 * H
        blk(ac, 0, 0.056 * H, 0.46 * Lc, 0.45 * wbk, 0.05 * H, m["block"], 0.0, 0.01)
        As, pitch, vtop = bank_(F, ac, Lc, n, hb, hh, hc, wbk, wh, wc)
        tops(F, As, pitch, vtop, wc)
        if not diesel:     # oil filler cap between the first two cylinders
            cyl(Q(F, 0.5 * (As[0] + As[1]), 0.27 * wc, vtop - 0.005), Q(F, 0.5 * (As[0] + As[1]), 0.27 * wc, vtop + 0.016),
                min(0.022, 0.17 * wc), m["plastic"], 10)
        else:
            cyl(Q(F, 0.5 * (As[0] + As[1]), 0.27 * wc, vtop - 0.005), Q(F, 0.5 * (As[0] + As[1]), 0.27 * wc, vtop + 0.016),
                min(0.022, 0.17 * wc), m["capyellow"], 10)
        # intake: runners from the head's side up into a plenum along it, the throttle at its far end
        rr = min(0.019, 0.26 * pitch)
        up_ = 0.10 * Wb
        hpw = 0.042 * Wb + 0.01
        reach = abs(R(F, si * (wh / 2 + up_), hb + 1.05 * hh)[0]) + hpw + 0.07 * H * abs(math.sin(math.radians(slant)))
        up_ = max(0.0, up_ - max(0.0, reach - (0.5 * Wb - 0.018)))     # a narrow bay: the plenum comes in
        plen = Q(F, ac, si * (wh / 2 + up_), hb + 1.05 * hh)
        for a in As:
            pipe([Q(F, a, si * (wh / 2 - 0.004), hb + 0.45 * hh), Q(F, a, si * (wh / 2 + 0.55 * up_), hb + 0.40 * hh),
                  Q(F, 0.85 * a + 0.15 * ac, si * (wh / 2 + up_), hb + 0.95 * hh)], rr, m["head"], 6)
        blkF(F, ac, si * (wh / 2 + up_), hb + 1.05 * hh, 0.44 * Lc, hpw, 0.07 * H, m["head"], 0.02, 2)
        if intake == "cleaner":     # carburettor on the plenum under a round air cleaner
            rcl = min(0.15, 0.30 * Wb, 0.32 * Lc)
            bcl = si * min(abs(plen[1]), 0.5 * Wb - rcl - 0.004)
            zb0 = H - 0.11 * H
            blk(ac, bcl, 0.5 * (plen[2] + zb0), 0.045, 0.04, 0.5 * (zb0 - plen[2]), m["metal"])
            cyl((ac, bcl, zb0), (ac, bcl, zb0 + 0.02 * H), rcl, m["bright"], 18)
            cyl((ac, bcl, zb0 + 0.02 * H), (ac, bcl, zb0 + 0.065 * H), 0.96 * rcl, m["plastic"], 18)
            cyl((ac, bcl, zb0 + 0.065 * H), (ac, bcl, zb0 + 0.085 * H), rcl, m["bright"], 18)
            cyl((ac, bcl, zb0 + 0.085 * H), (ac, bcl, H - 0.003), 0.02, m["metal"], 8)
        else:
            ta = ac - sf * 0.44 * Lc
            cyl((ta, plen[1], plen[2]), (ta - sf * 0.045, plen[1], plen[2]), min(0.032, 0.08 * H), m["bright"], 10)
            tb = (ta - sf * 0.05, plen[1], plen[2])
        if ignition == "leads" and not diesel:     # plug leads from the cover's top to a distributor on the far side
            dpos = (ac - sf * 0.38 * Lc, xs * (0.5 * wh + 0.035), 0.50 * H)
            cyl((dpos[0], dpos[1], 0.30 * H), (dpos[0], dpos[1], dpos[2]), 0.030, m["plastic"], 10)
            cyl((dpos[0], dpos[1], dpos[2]), (dpos[0], dpos[1], dpos[2] + 0.015), 0.034, m["capred"], 10)
            for a in As:
                p0 = Q(F, a, 0, vtop + 0.004)
                cyl(Q(F, a, 0, vtop - 0.005), Q(F, a, 0, vtop + 0.016), 0.012, m["plastic"], 6)
                p1 = Q(F, a, xs * (0.5 * wc + 0.012), vtop + 0.012)
                pipe([Q(F, a, 0, vtop + 0.016), p1, (0.5 * (a + dpos[0]), dpos[1], 0.5 * (p1[2] + dpos[2])), (dpos[0], dpos[1], dpos[2] + 0.017)],
                     0.0055, m["hose"], 4)
        # exhaust: headers into a collector (or the turbo)
        rh = min(0.017, 0.22 * pitch)
        bcol = xs * (0.5 * wbk + 0.07 * Wb)
        if turbo:
            rt = min(0.055, 0.12 * Wb, 0.15 * H)
            at_ = ac - sf * 0.18 * Lc
            bt = xs * min(wh / 2 + 0.11 * Wb, 0.5 * Wb - 1.3 * rt)
            zt = 0.40 * H
            headers(F, As, xs, wh, hb, hh, at_ + sf * 1.2 * rt, bt, zt, rh, 0.05 * Wb)
            outlet = turbo_at(at_, bt, zt, rt, xs)
            if along_y:
                pipe([outlet, (outlet[0], outlet[1], 0.62 * H), (-0.5 * La + 0.01 if sf < 0 else 0.5 * La - 0.01, 0.42 * Wb * xs, 0.62 * H)],
                     0.03, m["bright"], 8)
            else:
                pipe([outlet, (outlet[0], xs * (0.5 * Wb - 0.03), outlet[2] + 0.03)],
                     min(0.03, 0.9 * rt), m["bright"], 8)
        else:
            acol = ac - sf * 0.30 * Lc
            headers(F, As, xs, wh, hb, hh, acol, bcol, 0.22 * H, rh, 0.05 * Wb)
            pipe([(acol, bcol, 0.22 * H), (acol - sf * 0.05, bcol, 0.10 * H), (acol - sf * 0.07, bcol, rh * 1.6 + 0.004)], rh * 1.6, m["header"], 8)
        if diesel:
            pump = (ac + sf * 0.30 * Lc, si * (0.5 * wbk + 0.045), 0.42 * H)
            blk(pump[0], pump[1], pump[2] - 0.05, 0.07, 0.035, 0.05, m["metal"], 0.0, 0.01)
            injector_lines(F, As, vtop, wc, pump)
        if not along_y:   # gearbox at the far end
            blk(-sf * 0.43 * La, 0, 0.30 * H, 0.06 * La, 0.17 * Wb, 0.22 * H, m["head"], 0.0, 0.02)
        therm = Q(F, ac + sf * (0.5 * Lc + 0.01), 0.0, hb + 0.55 * hh)
        cyl(Q(F, ac + sf * (0.5 * Lc - 0.02), 0.0, hb + 0.55 * hh), therm, 0.024, m["head"], 8)
        core = (ac, Lc)
    elif layout == "v":
        Lc, ac = 0.76 * La, -sf * 0.02 * La
        t = 0.5 * bank
        cs, sn = math.cos(math.radians(t)), math.sin(math.radians(t))
        zc = 0.24 * H
        top_room = (0.70 if intake in ("cleaner", "blower", "trumpets") else 0.78) * H
        v = min((top_room - zc) / (cs + 0.22 * sn), (0.5 * Wb - 0.025) / (sn + 0.22 * cs))
        hb, hh, hc = 0.52 * v, 0.25 * v, 0.23 * v
        wbk, wh, wc = 0.40 * v * k, 0.44 * v * k, 0.38 * v * k
        blk(ac, 0, 0.5 * zc + 0.01, 0.48 * Lc, min(0.17 * Wb, 0.9 * (hb * sn + wbk / 2 * cs)), 0.5 * zc, m["block"], 0.0, 0.01)
        blk(ac, 0, zc + 0.25 * v * cs, 0.49 * Lc, 0.5 * v * sn, 0.30 * v * cs, m["block"])
        banks = []
        for sg in (-1, 1):
            F = (0.0, zc, sg * t)
            As, pitch, vtop = bank_(F, ac + sg * 0.012, Lc, n // 2, hb, hh, hc, wbk, wh, wc)
            banks.append((F, As, pitch, vtop, -sg))     # -sg: the bank's outward u
            tops(F, As, pitch, vtop, wc)
            rh = min(0.016, 0.22 * pitch)
            side = -sg      # the bank with t > 0 leans toward -b
            bo = R(F, -sg * (wh / 2), hb)[0]
            bcol = side * min(abs(bo) + 0.035, 0.5 * Wb - 0.02)
            headers(F, As, -sg, wh, hb, hh, ac - sf * 0.35 * Lc, bcol, 0.16 * H, rh, min(0.03, 0.09 * Wb))
        # the valley: inner top edges of the covers
        vin = abs(R(banks[0][0], banks[0][4] * -1 * (wc / 2), banks[0][3])[0])
        zin = R(banks[0][0], banks[0][4] * -1 * (wc / 2), banks[0][3])[1]
        if intake == "trumpets":
            rt0 = min(0.022, 0.30 * banks[0][2], 0.45 * vin)
            for F, As, pitch, vtop, so in banks:
                bb = 0.5 * R(F, -so * 0.5 * wh, hb + hh)[0]
                blk(ac, bb, zin - 0.02, 0.47 * Lc, max(0.45 * vin, rt0 + 0.004), 0.04, m["head"], 0.0, 0.008)
                for a in As:
                    trumpet((a, bb, zin + 0.015), (a, bb, H - 0.004), rt0, min(1.45 * rt0, 0.6 * banks[0][2]), 8)
            tb = None
        elif intake in ("cleaner", "blower"):
            blk(ac, 0, zin - 0.01, 0.30 * Lc, 0.9 * vin, 0.05 * H, m["head"], 0.0, 0.01)
            if intake == "cleaner":
                rcl = min(0.19, 0.48 * Wb * 0.5, 0.30 * Lc)
                zb0 = max(zin + 0.04 * H, H - 0.13 * H)
                blk(ac, 0, 0.5 * (zin + zb0), 0.07, 0.06, 0.5 * (zb0 - zin), m["metal"])
                cyl((ac, 0, zb0), (ac, 0, zb0 + 0.025 * H), rcl, m["bright"], 20)
                cyl((ac, 0, zb0 + 0.025 * H), (ac, 0, zb0 + 0.075 * H), 0.96 * rcl, m["plastic"], 20)
                cyl((ac, 0, zb0 + 0.075 * H), (ac, 0, zb0 + 0.10 * H), rcl, m["bright"], 20)
                fs.extend(geo.dome(P(ac, 0, zb0 + 0.10 * H), up, 0.55 * rcl, min(0.02 * H, H - zb0 - 0.11 * H), m["bright"], 16, 2))
                cyl((ac, 0, zb0 + 0.10 * H), (ac, 0, H - 0.002), 0.022, m["metal"], 8)
            else:
                blk(ac, 0, zin + 0.06 * H, 0.26 * Lc, 0.8 * vin, 0.06 * H, m["cover"], 0.0, 0.015, 2)
                blk(ac, 0, H - 0.04 * H, 0.10 * Lc, 0.5 * vin, 0.035 * H, m["bright"], 0.0, 0.01)
                pulleys(ac + sf * (0.26 * Lc + 0.03), [(0.0, zin + 0.06 * H, 0.04)])
            tb = None
        else:
            # plenum in the valley, a runner to each cylinder, throttle at the far end
            zpl = zin + 0.03 * H
            hpl = min(0.06 * H, 0.5 * (0.90 * H - zpl))
            blk(ac, 0, zpl, 0.44 * Lc, max(0.75 * vin, 0.04), hpl, m["head"], 0.0, 0.02, 2)
            for F, As, pitch, vtop, so in banks:
                for a in As:
                    p0 = Q(F, a, -so * (wh / 2 - 0.004), hb + 0.55 * hh)
                    pipe([p0, (a, 0.5 * p0[1], zpl - 0.3 * hpl), (a, 0.2 * p0[1], zpl)], min(0.016, 0.24 * pitch), m["head"], 6)
            ta = ac - sf * 0.44 * Lc
            cyl((ta, 0, zpl), (ta - sf * 0.05, 0, zpl), min(0.035, 0.6 * hpl + 0.01), m["bright"], 10)
            tb = (ta - sf * 0.055, 0, zpl)
            if turbo:
                rt = min(0.055, 0.12 * Wb, 0.12 * H)
                at_ = ac - sf * 0.36 * Lc
                zt = min(zpl + hpl + rt + 0.005, H - 1.3 * rt - 0.006)
                outlet = turbo_at(at_, 0.0, zt, rt, xs)
                for F, As, pitch, vtop, so in banks:
                    pipe([(ac - sf * 0.35 * Lc, R(F, so * (wh / 2 + 0.03), hb)[0], 0.16 * H),
                          (at_ - sf * 0.9 * rt, R(F, so * (wh / 2 + 0.03), hb)[0], 0.55 * H), (at_ - sf * 0.6 * rt, 0.4 * so * rt, zt)],
                         0.018, m["header"], 6)
                pipe([outlet, (outlet[0], xs * 0.40 * Wb, min(outlet[2] + 0.02, H - 0.04)),
                      (sf * (0.5 * La - 0.01), xs * 0.42 * Wb, 0.62 * H)], 0.028, m["bright"], 8)
        if ignition == "leads":
            # distributor at the front of the valley, a plug lead from each cylinder
            ad = ac + sf * 0.40 * Lc
            zd = zin + 0.02
            cyl((ad, 0, zin - 0.04), (ad, 0, zd + 0.05), 0.035, m["plastic"], 10)
            cyl((ad, 0, zd + 0.05), (ad, 0, zd + 0.065), 0.04, m["capred"], 10)
            for F, As, pitch, vtop, so in banks:
                for a in As:
                    p0 = Q(F, a, so * (wh / 2 + 0.006), hb + 0.75 * hh)
                    p1 = Q(F, a, so * (wc / 2 + 0.010), vtop + 0.012)
                    pipe([p0, p1, (0.5 * (a + ad), 0.5 * p1[1], max(p1[2], zd + 0.05)), (ad, 0.3 * p1[1] / max(abs(p1[1]), 1e-6) * 0.03, zd + 0.06)],
                         0.0055, m["hose"], 4)
        if diesel:
            pump = (ac + sf * 0.30 * Lc, 0.0, zin + 0.01)
            blk(pump[0], 0, zin - 0.02, 0.07, 0.04, 0.04, m["metal"], 0.0, 0.01)
            for F, As, pitch, vtop, so in banks:
                for j, a in enumerate(As):
                    pipe([(pump[0] + (j - 1.5) * 0.01, 0.0, pump[2] + 0.02), Q(F, a, -so * (0.5 * wc + 0.012), vtop + 0.012),
                          Q(F, a, 0, vtop + 0.030)], 0.0055, m["bright"], 4)
        therm = (ac + sf * (0.5 * Lc + 0.005), 0.0, zin + 0.02)
        cyl((ac + sf * (0.5 * Lc - 0.03), 0, zin + 0.02), therm, 0.026, m["head"], 8)
        core = (ac, Lc)
    elif layout == "flat":
        Lc, ac = 0.80 * La, -sf * 0.06 * La
        zcl = 0.30 * H
        blk(ac, 0, zcl, 0.5 * Lc, 0.11 * Wb, 0.17 * H, m["head"], 0.0, 0.015)
        blk(ac, 0, 0.06 * H, 0.42 * Lc, 0.09 * Wb, 0.05 * H, m["metal"], 0.0, 0.01)
        nb = max(1, n // 2)
        pitch = (Lc - 0.04) / nb
        rcore = min(0.36 * pitch, 0.10 * H)
        rfin = min(0.47 * pitch, 0.15 * H)
        for s in (-1, 1):
            for i in range(nb):
                a = ac - (Lc - 0.04) / 2 + pitch * (i + 0.5) + s * 0.012
                cyl((a, s * 0.10 * Wb, zcl), (a, s * 0.335 * Wb, zcl), rcore, m["metal"], 8)
                for kk in range(5):
                    bf = s * (0.135 + kk * 0.045) * Wb
                    cyl((a, bf - 0.004, zcl), (a, bf + 0.004, zcl), rfin, m["head"], 10)
                pipe([(a, s * 0.37 * Wb, zcl - 0.09 * H), (a, s * 0.36 * Wb, 0.10 * H), (a + 0.03, s * 0.33 * Wb, 0.05 * H)],
                     0.016, m["header"], 6)
            blk(ac + s * 0.012, s * 0.375 * Wb, zcl + 0.01 * H, 0.5 * Lc, 0.035 * Wb, 0.13 * H, m["head"], 0.0, 0.008)
            blk(ac + s * 0.012, s * 0.43 * Wb, zcl - 0.01 * H, 0.47 * Lc, 0.022 * Wb, 0.09 * H, m["cover"], 0.0, 0.008, 2)
        if aircooled:
            af = sf * 0.20 * La
            zf = 0.64 * H
            rf = min(0.33 * H, 0.18 * Wb, H - zf - 0.006)
            dep = min(0.10, 0.22 * La)
            a0 = af - sf * dep / 2
            lathe([(0.0, rf), (dep, rf), (dep, 0.84 * rf), (0.015, 0.84 * rf)], [m["cover"]] * 3, (a0, 0, zf), (a0 + sf, 0, zf), 20)
            cyl((a0 - sf * 0.004, 0, zf), (a0 + sf * 0.016, 0, zf), 0.98 * rf, m["cover"], 20)
            cyl((a0 + sf * 0.016, 0, zf), (a0 + sf * 0.02, 0, zf), 0.84 * rf, m["plastic"], 20)
            blk(af - sf * 0.004, 0, 0.5 * (zf + zcl), 0.5 * dep - 0.004, 0.62 * rf, 0.5 * (zf - zcl), m["cover"], 0.0, 0.01)
            for s in (-1, 1):
                blk(af - sf * 0.004, s * (0.62 * rf + 0.06 * Wb), zcl + 0.15 * H, 0.5 * dep - 0.01, 0.06 * Wb, 0.035 * H, m["cover"], 0.0, 0.008)
            nbl = 9
            for kk in range(nbl):
                th = 2 * math.pi * kk / nbl
                rm_ = 0.58 * rf
                slabd((a0 + sf * 0.6 * dep, rm_ * math.cos(th), zf + rm_ * math.sin(th)), (1, 0, 0),
                      (0, math.cos(th), math.sin(th)), (0.018, 0.22 * rf, 0.010), m["bright"])
            a_bp = sf * (0.5 * La - 0.022)
            cyl((a0 + sf * 0.02, 0, zf), (a_bp, 0, zf), 0.30 * rf, m["bright"], 12)
            pulleys(a_bp, [(0.0, zf, 0.26 * rf), (0.0, zcl, min(0.07, 0.17 * H))])
            cyl((ac + sf * 0.5 * Lc - sf * 0.01, 0, zcl), (a_bp, 0, zcl), 0.03, m["metal"], 8)
            # intake: plenum lengthwise behind the fan, a runner down to each cylinder's head
            ap = ac - sf * 0.10 * La
            hp = 0.26 * La
            blk(ap, 0, 0.80 * H, hp, 0.065 * Wb, 0.065 * H, m["cover"], 0.0, 0.02, 2)
            for s in (-1, 1):
                for i in range(nb):
                    a = ac - (Lc - 0.04) / 2 + pitch * (i + 0.5) + s * 0.012
                    a_in = min(max(a, ap - hp + 0.03), ap + hp - 0.03)
                    pipe([(a_in, s * 0.05 * Wb, 0.80 * H), (0.5 * (a + a_in), s * 0.20 * Wb, 0.74 * H), (a, s * 0.33 * Wb, 0.62 * H),
                          (a, s * 0.37 * Wb, zcl + 0.13 * H)], 0.018, m["metal"], 6)
            # air cleaner at the far end, its duct into the plenum; coil and oil filler beside it
            ae = -sf * 0.40 * La
            blk(ae, 0, 0.74 * H, 0.09 * La, 0.17 * Wb, 0.08 * H, m["plastic"], 0.0, 0.02, 2)
            pipe([(ae + sf * 0.08 * La, 0, 0.80 * H), (ap - sf * hp, 0, 0.80 * H)], 0.035, m["hose"], 8)
            cyl((ae, 0.28 * Wb, 0.40 * H), (ae, 0.28 * Wb, 0.62 * H), 0.03, m["plastic"], 10)
            cyl((ae, 0.28 * Wb, 0.62 * H), (ae, 0.28 * Wb, 0.66 * H), 0.018, m["capred"], 8)
            cyl((ae, -0.28 * Wb, 0.30 * H), (ae, -0.28 * Wb, 0.62 * H), 0.025, m["metal"], 8)
            cyl((ae, -0.28 * Wb, 0.62 * H), (ae, -0.28 * Wb, 0.66 * H), 0.034, m["capyellow"], 10)
        else:
            blk(ac, 0, 0.62 * H, 0.30 * Lc, 0.10 * Wb, 0.10 * H, m["cover"], 0.0, 0.02, 2)
        core = (ac, Lc)
    elif layout == "twin":
        ac = -sf * 0.17 * La
        rcore = min(0.045, 0.30 * Wb)
        rfin = min(0.085, 0.47 * Wb)
        blk(ac, 0, 0.22 * H, 0.27 * La, min(0.40 * Wb, 0.09), 0.20 * H, m["head"], 0.0, 0.015)
        cyls = [ac - 0.14 * La, ac + 0.14 * La]
        for a in cyls:
            cyl((a, 0, 0.40 * H), (a, 0, 0.70 * H), rcore, m["metal"], 10)
            for kk in range(5):
                zf_ = (0.45 + kk * 0.055) * H
                cyl((a, 0, zf_ - 0.004), (a, 0, zf_ + 0.004), rfin, m["head"], 12)
            cyl((a, 0, 0.70 * H), (a, 0, 0.77 * H), 0.92 * rfin, m["head"], 12)
            blk(a, 0, 0.80 * H, 0.75 * rfin, min(0.42 * Wb, 0.75 * rfin), 0.03 * H, m["cover"], 0.0, 0.012, 2)
            be = xs * (0.5 * Wb - 0.02)
            pipe([(a, xs * 0.80 * rfin, 0.74 * H), (a, be, 0.60 * H), (a + sf * 0.05, be, 0.08 * H)], 0.016, m["header"], 6)
        # carburettor and its round air cleaner between the cylinders
        rcl = min(0.08, 0.13 * La)
        blk(ac, 0, 0.78 * H, 0.035, 0.035, 0.08 * H, m["metal"])
        cyl((ac, 0, 0.86 * H), (ac, 0, 0.89 * H), rcl, m["bright"], 16)
        cyl((ac, 0, 0.89 * H), (ac, 0, 0.94 * H), 0.95 * rcl, m["plastic"], 16)
        cyl((ac, 0, 0.94 * H), (ac, 0, 0.97 * H), rcl, m["bright"], 16)
        # the round fan housing at the belt end, its face to the back
        af = sf * 0.26 * La
        zf = 0.50 * H
        rf = min(0.30 * H, 0.22 * La)
        b0 = -0.45 * Wb
        lathe([(0.0, rf), (0.9 * Wb, rf), (0.9 * Wb, 0.82 * rf), (0.02, 0.82 * rf)], [m["cover"]] * 3, (af, b0, zf), (af, b0 + 1, zf), 20)
        cyl((af, b0 - 0.004, zf), (af, b0 + 0.02, zf), 0.98 * rf, m["cover"], 20)
        cyl((af, b0 + 0.02, zf), (af, b0 + 0.024, zf), 0.82 * rf, m["plastic"], 20)
        cyl((af, b0 + 0.02, zf), (af, 0.47 * Wb, zf), 0.26 * rf, m["bright"], 12)
        for kk in range(8):
            th = 2 * math.pi * kk / 8
            slabd((af + 0.55 * rf * math.cos(th), 0.25 * Wb, zf + 0.55 * rf * math.sin(th)), (0, 1, 0),
                  (math.cos(th), 0, math.sin(th)), (0.02, 0.2 * rf, 0.009), m["bright"])
        blk(0.5 * (af + cyls[0 if sf < 0 else 1]), 0, 0.42 * H, 0.10 * La, 0.30 * Wb, 0.05 * H, m["cover"], 0.0, 0.01)
        # coil and two plug leads
        cc = (ac, -xs * 0.30 * Wb, 0.58 * H)
        cyl((cc[0], cc[1], 0.42 * H), (cc[0], cc[1], 0.62 * H), 0.022, m["plastic"], 8)
        for a in cyls:
            pipe([(a, -xs * 0.6 * rfin, 0.72 * H), (0.5 * (a + ac), -xs * 0.40 * Wb, 0.70 * H), (cc[0], cc[1], 0.63 * H)], 0.005, m["hose"], 4)
        core = (ac, 0.6 * La)
    elif layout == "electric":
        rm = min(0.30 * H, 0.32 * Wb, 0.20)
        am, Lm = -0.06 * La, 0.42 * La
        zm = max(0.40 * H, rm * 1.1 + 0.01)
        cyl((am - Lm / 2, 0, zm), (am + Lm / 2, 0, zm), rm, m["metal"], 20)
        for kk in range(6):
            ar_ = am - Lm / 2 + Lm * (kk + 0.5) / 6
            cyl((ar_ - 0.007, 0, zm), (ar_ + 0.007, 0, zm), 1.08 * rm, m["head"], 20)
        for e in (-1, 1):
            cyl((am + e * Lm / 2, 0, zm), (am + e * (Lm / 2 + 0.03), 0, zm), 0.88 * rm, m["head"], 16)
        ag = am + Lm / 2 + 0.03 + 0.11 * La
        blk(ag, 0, zm - 0.02 * H, 0.11 * La, min(0.22 * Wb, 1.05 * rm), 0.9 * rm, m["head"], 0.0, 0.03, 2)
        for e, a_in in ((-1, am - Lm / 2 - 0.03), (1, ag + 0.11 * La)):
            cyl((a_in, 0, zm - 0.3 * rm), (e * (0.5 * La - 0.004), 0, zm - 0.3 * rm), 0.026, m["metal"], 8)
        # inverter on top: a ribbed box
        ai = -0.02 * La
        hz = 0.075 * H
        zi = H - hz - 0.012
        blk(ai, 0.04 * Wb, zi, 0.30 * La, 0.25 * Wb, hz, m["cover"], 0.0, 0.02, 2)
        for kk in range(7):
            blk(ai - 0.24 * La + kk * 0.08 * La, 0.04 * Wb, zi + hz + 0.004, 0.012, 0.21 * Wb, 0.006, m["metal"])
        for e in (-1, 1):
            blk(ai + e * 0.22 * La, 0.04 * Wb, 0.5 * (zm + rm + zi - hz), 0.02, 0.15 * Wb, 0.5 * (zi - hz - zm - rm) + 0.01, m["metal"])
        # three orange phase cables from the inverter's front into the motor's terminal box, two feeds to the front
        tbx = (am - 0.20 * Lm, -0.75 * rm, zm + 0.55 * rm)
        blk(tbx[0], tbx[1], tbx[2], 0.06, 0.04, 0.04, m["head"], 0.0, 0.01)
        for j in (-1, 0, 1):
            aj = tbx[0] + j * 0.035
            pipe([(aj, 0.04 * Wb - 0.25 * Wb + 0.01, zi - 0.4 * hz), (aj, -0.38 * Wb, zi - 0.8 * hz), (aj, -0.38 * Wb, tbx[2] + 0.02),
                  (aj, tbx[1] - 0.02, tbx[2] + 0.02)], 0.017, m["cable"], 8)
        for j in (-1, 1):
            pipe([(ai - 0.30 * La + 0.01, 0.04 * Wb + j * 0.08 * Wb, zi - 0.3 * hz), (-0.42 * La, j * 0.10 * Wb, zi - 0.5 * hz),
                  (-0.46 * La, j * 0.10 * Wb, 0.22 * H), (-0.46 * La, j * 0.10 * Wb, 0.04)], 0.019, m["cable"], 8)
        # coolant lines: inverter to motor, motor to the front, and their reservoir
        pipe([(ai + 0.25 * La, 0.04 * Wb + 0.25 * Wb - 0.01, zi - 0.3 * hz), (ai + 0.25 * La, 0.40 * Wb, zi - 0.6 * hz),
              (am + 0.3 * Lm, 0.40 * Wb, zm + 0.3 * rm), (am + 0.3 * Lm, 0.9 * rm, zm + 0.3 * rm)], 0.014, m["hose"], 6)
        pipe([(am - 0.35 * Lm, 0.9 * rm, zm - 0.2 * rm), (am - 0.35 * Lm, 0.42 * Wb, zm - 0.2 * rm), (-0.40 * La, 0.42 * Wb, 0.25 * H),
              (-0.40 * La, 0.5 * Wb - 0.004, 0.25 * H)], 0.014, m["hose"], 6)
        s = ((0.38 * La, 0.49 * La), (0.28 * Wb, 0.49 * Wb), 1, 1)
        ra, rb, rz = reservoir(s, "capblue", 0.8)
        pipe([(ra, rb - 0.03, 0.10 * H), (0.30 * La, 0.30 * Wb, 0.10 * H), (ag, 0.20 * Wb, 0.25 * H)], 0.010, m["hose"], 6)
        core = None
        battery = False
    else:   # "heart"
        R0 = 0.36 * min(La, Wb, 1.0 * H)
        c = (0.0, 0.0, 0.50 * H)
        zt_ = H - 0.2 * R0 - 0.012
        axh = Vector((0.18, 0.10, -1.0)).normalized()
        prof = []
        for kk in range(11):
            th = math.pi * kk / 10
            along = -math.cos(th) * R0 * (0.90 if kk < 5 else 1.30)
            prof.append((along, math.sin(th) * R0 * (1.0 - 0.12 * math.sin(2 * th))))
        prof[0] = (prof[0][0], 0.0)
        prof[-1] = (prof[-1][0], 0.0)
        fs.extend(geo.lathe(prof, m["block"], P(*c), D(axh.x, axh.y, axh.z), 16))
        for e in (-1, 1):
            fs.extend(geo.ball(P(0.42 * R0 * e, 0.15 * R0, min(0.50 * H + 0.75 * R0, H - 0.45 * R0 - 0.01)), 0.42 * R0, m["cover"], 12, 6))
        aorta = [(0.0, -0.1 * R0, 0.50 * H + 0.5 * R0), (0.05 * R0, -0.15 * R0, min(zt_, 0.50 * H + 1.25 * R0)),
                 (0.55 * R0, -0.25 * R0, min(zt_, 0.50 * H + 1.45 * R0)), (1.0 * R0, -0.30 * R0, min(zt_ - 0.02, 0.50 * H + 1.1 * R0)),
                 (0.42 * La, -0.30 * Wb, 0.20 * H)]
        fs.extend(geo.tube([P(*p) for p in aorta], 0.20 * R0, m["block"], 12, scale=lambda i, tt: (1.0 - 0.45 * tt,) * 2))
        pul = [(-0.15 * R0, 0.05 * R0, 0.50 * H + 0.5 * R0), (-0.35 * R0, 0.10 * R0, min(zt_, 0.50 * H + 1.25 * R0)),
               (-0.85 * R0, 0.20 * R0, min(zt_ - 0.02, 0.50 * H + 1.10 * R0)), (-0.42 * La, 0.32 * Wb, 0.30 * H)]
        fs.extend(geo.tube([P(*p) for p in pul], 0.15 * R0, m["cover"], 10, scale=lambda i, tt: (1.0 - 0.5 * tt,) * 2))
        for j, (a, b) in enumerate(((-0.45, -0.3), (0.45, -0.25), (-0.30, 0.42), (0.40, 0.40))):
            pipe([(0.1 * a * La, 0.1 * b * Wb, 0.55 * H), (a * La * 0.6, b * Wb * 0.7, 0.75 * H), (a * La, b * Wb, 0.25 * H)], 0.02 + 0.006 * (j % 2), m["hose"])
        for j in range(5):     # veins over the surface
            th0 = 2 * math.pi * j / 5 + 0.4
            pts = []
            for kk in range(4):
                ph = 0.35 + 0.30 * kk
                rr_ = 1.03 * R0 * math.sin(ph * math.pi * 0.9)
                pts.append(Vector(c) + Vector((rr_ * math.cos(th0 + 0.25 * kk), rr_ * math.sin(th0 + 0.25 * kk), 0.0))
                           + Vector(tuple(axh)) * (-math.cos(ph * math.pi * 0.9) * R0 * 1.1))
            pipe([tuple(p) for p in pts], 0.012, m["hose"], 5)
        core = None
        battery = False
    if layout in ("inline", "v") and core is not None:
        ac_, Lc_ = core
        a_bp = sf * (0.5 * La - 0.022)
        zcr = min(0.20 * H, 0.06 + 0.04 * H)
        rcp = min(0.075, 0.19 * H, zcr - 0.012)
        wp = (0.0, (0.48 if layout == "inline" else 0.42) * H, 0.6 * rcp)
        ra_ = min(0.060, 0.09 * Wb, 0.15 * H)
        alt = (si * min(0.16 * Wb, 0.2), (0.55 if layout == "inline" else 0.60) * H, 0.42 * rcp)
        wheels = [(0.0, zcr, rcp), wp, alt]
        if layout == "v":
            wheels.append((xs * min(0.16 * Wb, 0.2), 0.55 * H, 0.45 * rcp))
            cyl((a_bp - sf * 0.02, xs * min(0.16 * Wb, 0.2), 0.55 * H), (a_bp - sf * 0.12, xs * min(0.16 * Wb, 0.2), 0.55 * H),
                min(0.05, 0.08 * Wb), m["head"], 12)
        pulleys(a_bp, wheels)
        cyl((a_bp - sf * 0.02, alt[0], alt[1]), (a_bp - sf * 0.13, alt[0], alt[1]), ra_, m["head"], 14)
        for kk in range(3):
            ar_ = a_bp - sf * (0.04 + 0.035 * kk)
            cyl((ar_ - 0.004, alt[0], alt[1]), (ar_ + 0.004, alt[0], alt[1]), 1.06 * ra_, m["metal"], 14)
        cyl((a_bp - sf * 0.02, 0, wp[1]), (ac_ + sf * 0.5 * Lc_ - sf * 0.01, 0, wp[1]), 0.045, m["head"], 10)
        cyl((a_bp - sf * 0.02, 0, zcr), (ac_ + sf * 0.5 * Lc_ - sf * 0.01, 0, zcr), 0.035, m["metal"], 8)
        wpump = (a_bp - sf * 0.05, 0.0, wp[1] - 0.05)
    if radiator is not None and therm is not None:
        d = Vector(radiator) - base
        ra, rb, rz = d.dot(ax), d.dot(bx), d.z
        ra = max(-0.5 * La + 0.03, min(0.5 * La - 0.03, ra))
        rb = max(-0.5 * Wb + 0.03, min(0.5 * Wb - 0.03, rb))
        rz = max(0.10 * H, min(H - 0.03, rz))
        pipe([therm, (therm[0] + sf * 0.02, therm[1], therm[2] + 0.03), (0.5 * (therm[0] + ra), 0.5 * (therm[1] + rb), max(therm[2], rz) + 0.03),
              (ra, rb, rz)], 0.021, m["hose"], 8)
        if wpump is not None:
            if along_y:
                end = (-0.5 * La + 0.024, rb, 0.16 * H)
            else:
                end = (ra, -0.5 * Wb + 0.024, 0.10 * H)
            pipe([wpump, (wpump[0], 0.5 * (wpump[1] + end[1]), 0.12 * H), end], 0.021, m["hose"], 8)
    if dress and layout in ("inline", "v"):
        reservoir(slot(True, si), "capyellow")
        if not (turbo and along_y):
            reservoir(slot(True, xs), "capblue", 1.15)
        if intake == "cleaner" or diesel and layout == "v":
            booster(slot(False, si))
        elif tb is not None:
            airbox(slot(False, si), tb)
        if battery:
            battery_(slot(False, xs))
    # keep it inside the box: a side that reaches past it is drawn in (reported, so the layout can be fixed)
    vs = list({v for f in fs if f is not None and f.is_valid for v in f.verts})
    fit = []
    for i, (l_, h_) in enumerate(zip(lo, hi)):
        mn = min(v.co[i] for v in vs)
        mx = max(v.co[i] for v in vs)
        nmn, nmx = max(mn, l_ + 0.001), min(mx, h_ - 0.001)
        if nmn > mn + 1e-6 or nmx < mx - 1e-6:
            if nmn > mn + 0.0015 or nmx < mx - 0.0015:
                fit.append("%s %+.0f/%+.0f mm" % ("xyz"[i], (mn - l_) * 1000, (mx - h_) * 1000))
            if os.environ.get("ENGINE_DEBUG"):
                for f in fs:
                    if f is not None and f.is_valid and any(v.co[i] > h_ - 0.001 or v.co[i] < l_ + 0.001 for v in f.verts):
                        print("  ENGINEOUT", "xyz"[i], geo.slots[f.material_index], tuple(round(c, 3) for c in f.calc_center_median()))
            sc = (nmx - nmn) / max(mx - mn, 1e-9)
            for v in vs:
                v.co[i] = nmn + (v.co[i] - mn) * sc
    print("ENGINE %s %s%s%s%s%s, %s, cover %s, box (%.2f %.2f %.2f)..(%.2f %.2f %.2f), %d tris%s" % (
        layout, "%d" % n if layout in ("inline", "v", "flat") else "", " %+.0f deg" % slant if slant and layout == "inline" else "",
        " turbo" if turbo else "", " " + intake if intake else "", " diesel" if diesel else "" + (" air-cooled" if aircooled else ""),
        "longitudinal" if along_y else "transverse", m["cover"], lo.x, lo.y, lo.z, hi.x, hi.y, hi.z, geo.tris() - t0,
        ", drawn in to fit: " + ", ".join(fit) if fit else ", inside its box"))
    return fs
