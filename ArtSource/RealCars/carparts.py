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


def exhaust_mouth(n, at, r, parent, out=(0, 1, 0)):
    """Marks the n-th (from 1) exhaust mouth for the game's flame, smoke and bangs: an empty in the mouth's middle and a second one
    the mouth's radius further out along the gas' way, so the two give place, width and direction."""
    at, A = Vector(at), Vector(out).normalized()
    empty("ExhaustMouth%d" % n, parent).location = at
    empty("ExhaustMouth%d_aim" % n, parent).location = at + A * r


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
    engine_check(root, err)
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
        front = n.startswith(("Headlight", "TurnFront", "TurnSide"))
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


def engine_check(root, err):
    """body_engine against the rest of the car: no triangle of it crossing the body, the panels, the wheels or the
    lamps, and its least clearance under the closed bonnet / engine lid (at least 2 cm). Prints an ENGINECHECK line."""
    eng = next((o for o in root.children_recursive if o.name == "body_engine"), None)
    if eng is None or not len(eng.data.polygons):
        return
    E = _bvh(_tris_of(eng, None, 0.02))
    hits = {}
    for o in root.children_recursive:
        if o.type != 'MESH' or o is eng or not len(o.data.polygons):
            continue
        T = _bvh(_tris_of(o))
        k = len(E.overlap(T)) if T is not None else 0
        if k:
            hits[o.name] = k
    lids = [o for o in root.children_recursive if o.type == 'MESH' and o.name in ("body_panel_bonnet", "body_panel_boot")]
    L = _bvh([t for o in lids for t in _tris_of(o)]) if lids else None
    cl = 9.0
    if L is not None:
        mw = eng.matrix_world
        for v in eng.data.vertices:
            h = L.ray_cast(mw @ v.co, Vector((0, 0, 1)), 0.5)
            if h[0] is not None:
                cl = min(cl, h[3])
    print("  ENGINECHECK crosses %s, least clearance under the lid %s" % (
        ", ".join("%s %d" % kv for kv in hits.items()) or "nothing", "%.3f m" % cl if cl < 9 else "-"))
    for k, n in hits.items():
        err("body_engine crosses %s (%d triangle pairs)" % (k, n))
    if cl < 0.02:
        err("body_engine is %.3f m under the lid (2 cm at least)" % cl)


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


def _engine_core(geo, lo, hi, layout="inline", n=4, along_y=False, slant=0.0, bank=90.0, turbo=False, intake=None, diesel=False,
                 aircooled=False, front=-1, battery=True, mats=None, cover=None, radiator=None, ignition=None, dress=None,
                 real=False, gear=0, gearkind=None, info=None):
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
    "hose", "cable", "plastic", ...}. Everything is kept inside the box. Prints an ENGINE line; returns the faces.
    real: the box is the engine's own real-size envelope (engine() places it in the bay): the block's length is fixed
    to the box less its belt drive, nothing is drawn in, no ENGINE line, the bay's pieces are left to engine();
    gear 0-3: the gearbox (none, bell housing, short, full) of kind gearkind ("transverse", "tunnel", "transaxle",
    "f1") on the block's flywheel end; info: a dict that gets the points engine() needs (throttle, thermostat, water
    pump, crank height, flywheel end)."""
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
        dress = base.y < 0 and layout in ("inline", "v") and not real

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
        if real:        # the block to the box's flywheel end, the belt drive before its other end
            Lc = La - 0.10
            ac = -sf * (0.5 * La - 0.015 - 0.5 * Lc)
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
        if not along_y and not real:   # gearbox at the far end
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
    if real:
        if layout in ("inline", "v"):
            ac_, Lc_ = core
            a_fw, zg = ac_ - sf * 0.5 * Lc_, min(0.20 * H, 0.06 + 0.04 * H)
        elif layout == "flat":
            a_fw, zg = ac - sf * 0.5 * Lc, zcl
        elif layout == "twin":
            a_fw, zg = ac - sf * 0.27 * La, 0.24 * H
        else:
            a_fw, zg = None, None
        if gear and a_fw is not None:
            fs.extend(_gearbox(geo, P, sf, a_fw, zg, gear, gearkind, m))
        if info is not None:
            info.update(tb=tb, therm=therm, wpump=wpump, a_fw=a_fw, zcr=zg, sf=sf, si=si, xs=xs)
        return fs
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


def _gearbox(geo, P, sf, a0, zg, level, kind, m):
    """The gearbox on the block's flywheel end a0 (core frame: a along the crank, b across, z up; zg the crank's
    height), its length by level (1 bell housing only, 2 short, 3 full) - real sizes. kind: "transverse" (a front
    drive box in line with the crank, its differential behind), "tunnel" (a longitudinal box running back into the
    tunnel), "transaxle" (a wide box with the differential, rear and mid engines), "f1" (a long narrow race box)."""
    fs = []
    d = -sf
    O = P(0, 0, 0)
    A, Bv = P(1, 0, 0) - O, P(0, 1, 0) - O

    def at(a, b, z):
        return P(a0 + d * a, b, z)

    def cyl(a_, a1_, b, z, r, mat_, N=14, r1=None):
        fs.extend(geo.cyl(at(a_, b, z), at(a1_, b, z), r, mat_, N, r1=r1))

    def box(a_, b, z, ha, hb, hz, mat_, r=0.02):
        fs.extend(geo.slab(at(a_, b, z), A, Bv, (ha, hb, hz), mat_, r, 2))

    metal, rib = m["metal"], m["head"]
    if kind == "transverse":
        cyl(-0.01, 0.11, 0.03, zg + 0.02, 0.19, metal, 16, r1=0.16)
        cyl(0.02, 0.15, 0.14, zg - 0.08, 0.11, metal, 12)
        if level >= 2:
            Lk = 0.13 if level == 2 else 0.24
            box(0.11 + Lk / 2, 0.05, zg + 0.02, Lk / 2, 0.15, 0.15, metal, 0.035)
            for k in (0.3, 0.7):
                box(0.11 + k * Lk, 0.05, zg + 0.02, 0.006, 0.157, 0.157, rib, 0.01)
            cyl(0.11 + Lk - 0.01, 0.11 + Lk + 0.03, 0.03, zg + 0.03, 0.10, metal, 12)
            box(0.11 + 0.5 * Lk, 0.13, zg + 0.20, 0.04, 0.035, 0.035, m["plastic"], 0.01)
            for k in (-1, 1):
                fs.extend(geo.tube([at(0.11 + 0.5 * Lk + k * 0.02, 0.16, zg + 0.21), at(0.11 + 0.5 * Lk + k * 0.02, 0.24, zg + 0.20),
                                    at(0.11 + 0.5 * Lk + k * 0.04, 0.30, zg + 0.12)], 0.007, m["hose"], 5))
    elif kind == "tunnel":
        cyl(-0.01, 0.20, 0.0, zg, 0.21, metal, 16, r1=0.15)
        if level >= 2:
            Lk = 0.16 if level == 2 else 0.34
            cyl(0.19, 0.20 + Lk, 0.0, zg, 0.13, metal, 14, r1=0.115)
            for k in (0.35, 0.75):
                cyl(0.20 + k * Lk - 0.006, 0.20 + k * Lk + 0.006, 0.0, zg, 0.135 - 0.015 * k, rib, 14)
            fs.extend(geo.cyl(at(0.20 + 0.6 * Lk, 0.0, zg + 0.10), at(0.20 + 0.6 * Lk, 0.0, zg + 0.20), 0.022, m["plastic"], 8))
            if level >= 3:
                cyl(0.20 + Lk - 0.01, 0.20 + Lk + 0.18, 0.0, zg, 0.075, metal, 12, r1=0.06)
    elif kind == "transaxle":
        cyl(-0.01, 0.10, 0.0, zg, 0.17, metal, 16, r1=0.155)
        if level >= 2:
            Lk = 0.14 if level == 2 else 0.26
            box(0.10 + Lk / 2, 0.0, zg - 0.01, Lk / 2, 0.17, 0.14, metal, 0.035)
            for s in (-1, 1):
                fs.extend(geo.cyl(at(0.10 + 0.55 * Lk, s * 0.16, zg - 0.04), at(0.10 + 0.55 * Lk, s * 0.21, zg - 0.04), 0.09, rib, 12))
            cyl(0.10 + Lk - 0.01, 0.10 + Lk + 0.03, 0.0, zg + 0.02, 0.08, metal, 12)
    else:   # "f1"
        cyl(-0.01, 0.08, 0.0, zg + 0.01, 0.15, metal, 14, r1=0.125)
        if level >= 2:
            Lk = 0.18 if level == 2 else 0.40
            box(0.08 + Lk / 2, 0.0, zg + 0.02, Lk / 2, 0.11, 0.12, metal, 0.03)
            for k in (0.25, 0.55, 0.85):
                box(0.08 + k * Lk, 0.0, zg + 0.02, 0.006, 0.115, 0.125, rib, 0.01)
            cyl(0.08 + Lk - 0.01, 0.08 + Lk + 0.03, 0.0, zg + 0.02, 0.06, metal, 10)
    return fs


def _win(a, wx, wy, fn, pad):
    """Each cell of a 2D array combined (fn: np.maximum / np.minimum) with the cells within wx, wy of it."""
    import numpy as np
    nx, ny = a.shape
    p = np.full((nx + 2 * wx, ny + 2 * wy), pad, dtype=a.dtype)
    p[wx:wx + nx, wy:wy + ny] = a
    out = a.copy()
    for dx in range(-wx, wx + 1):
        for dy in range(-wy, wy + 1):
            out = fn(out, p[wx + dx:wx + dx + nx, wy + dy:wy + dy + ny])
    return out


class Bay:
    """An engine bay as height fields over a grid of 'step' cells in the box lo..hi (x, y): the lid's underside
    less 'clear' and the floor under it (the first surface of the car below the lid: the tub's floor and walls, the
    wheel arches, the lamps' backs). Both are taken the safe way, from the 3 x 3 cells round each. A column the lid
    does not cover is no place. 'pit': the tub floor's height (geometry under it is cut away: there the engine goes
    on down out of sight). lid None: a plain box, floor lo z, top hi z. Also keeps what has been placed (the lowest
    and highest z of it in each cell)."""

    def __init__(self, lo, hi, lid=None, step=0.02, clear=0.035, pit=None):
        import numpy as np
        self.step, self.clear = step, clear
        self.x0, self.y0 = lo[0], lo[1]
        self.nx = max(1, int(math.ceil((hi[0] - lo[0]) / step)))
        self.ny = max(1, int(math.ceil((hi[1] - lo[1]) / step)))
        self.pit = lo[2] if pit is None else pit
        xs = self.x0 + step * (np.arange(self.nx) + 0.5)
        ys = self.y0 + step * (np.arange(self.ny) + 0.5)
        self.X, self.Y = np.meshgrid(xs, ys, indexing="ij")
        lz = np.full((self.nx, self.ny), np.nan)
        fz = np.full((self.nx, self.ny), np.nan)
        if lid is None:
            lz[:] = hi[2] + clear
            fz[:] = lo[2]
        else:
            root = lid
            while root.parent:
                root = root.parent
            obs = [o for o in root.children_recursive if o.type == 'MESH' and o is not lid and len(o.data.polygons)
                   and not o.name.startswith("body_engine")]
            LB, OB = _bvh(_tris_of(lid)), _bvh([t for o in obs for t in _tris_of(o)])
            top = max((lid.matrix_world @ v.co).z for v in lid.data.vertices) + 0.2
            dn = Vector((0, 0, -1))
            AB = _bvh([t for o in obs + [lid] for t in _tris_of(o)])
            up = Vector((0, 0, 1))
            for i, x in enumerate(xs):
                for j, y in enumerate(ys):
                    h = LB.ray_cast(Vector((x, y, top)), dn)
                    if h[0] is not None:
                        q = h[0]
                        for _ in range(8):
                            g = LB.ray_cast(q - Vector((0, 0, 0.0005)), dn, 0.12)
                            if g[0] is None:
                                break
                            q = g[0]
                        f = OB.ray_cast(Vector((x, y, q.z - 0.003)), dn)
                        if f[0] is not None:
                            lz[i, j], fz[i, j] = q.z, f[0].z
                    # the pit going on under the body (a slam panel, the cowl): its ceiling is the body over it
                    p = Vector((x, y, self.pit + 0.006))
                    d = OB.ray_cast(p, dn, 0.02)
                    if d[0] is not None and d[0].z >= self.pit - 0.006:
                        u = AB.ray_cast(p, up, 3.0)
                        if u[0] is not None and (np.isnan(lz[i, j]) or u[0].z - d[0].z > lz[i, j] - fz[i, j] + 0.02):
                            lz[i, j], fz[i, j] = u[0].z, d[0].z
        ok = ~np.isnan(lz) & ~np.isnan(fz) & (lz - fz > 0.03)
        self.lid_raw = np.where(ok, lz, -9.0)
        self.floor_raw = np.where(ok, fz, 9.0)
        self.valid = _win(ok.astype(np.uint8), 1, 1, np.minimum, 0).astype(bool)
        self.lid = _win(self.lid_raw, 1, 1, np.minimum, -9.0) - clear
        self.floor = _win(self.floor_raw, 1, 1, np.maximum, 9.0)
        self.occ_lo = np.full((self.nx, self.ny), np.inf)
        self.occ_hi = np.full((self.nx, self.ny), -np.inf)
        self.ylim = (-np.inf, np.inf)

    def idx(self, X, Y):
        import numpy as np
        i = np.floor((X - self.x0) / self.step).astype(int)
        j = np.floor((Y - self.y0) / self.step).astype(int)
        inside = (i >= 0) & (i < self.nx) & (j >= 0) & (j < self.ny)
        return np.clip(i, 0, self.nx - 1), np.clip(j, 0, self.ny - 1), inside

    def pit_at(self, i, j):
        return self.floor[i, j] <= self.pit + 0.012

    def bad(self, W, E, gap=0.012, cut=True):
        """How many of the points W (n x 3, world) are out of the bay - above the lid less its clearance, in or
        under the floor and walls, in what has been placed - not counting those under the pit's cut, plus the
        edges E (pairs of indices) that the cut crosses anywhere but over the pit's floor."""
        import numpy as np
        zc = self.pit + 0.002
        keep = W[:, 2] >= zc if cut else np.ones(len(W), bool)
        i, j, inside = self.idx(W[:, 0], W[:, 1])
        z = W[:, 2]
        good = inside & self.valid[i, j] & (z <= self.lid[i, j]) & ((z >= self.floor[i, j] + gap) | (self.pit_at(i, j) & cut))
        good &= (z < self.occ_lo[i, j] - gap) | (z > self.occ_hi[i, j] + gap)
        good &= (W[:, 1] >= self.ylim[0]) & (W[:, 1] <= self.ylim[1])
        n = int(np.count_nonzero(keep & ~good))
        if cut and len(E):
            a, b = E[:, 0], E[:, 1]
            cr = keep[a] != keep[b]
            if cr.any():
                pa, pb = W[a[cr]], W[b[cr]]
                t = ((zc - pa[:, 2]) / (pb[:, 2] - pa[:, 2]))[:, None]
                pc = pa + t * (pb - pa)
                i2, j2, in2 = self.idx(pc[:, 0], pc[:, 1])
                n += int(np.count_nonzero(~(in2 & self.valid[i2, j2] & self.pit_at(i2, j2))))
        return n

    def why(self, W, gap=0.012):
        """What is wrong with points W (debugging): counts of those outside, over the lid, in the walls, in what is
        placed, past the y limits (all above the cut)."""
        import numpy as np
        zc = self.pit + 0.002
        keep = W[:, 2] >= zc
        i, j, inside = self.idx(W[:, 0], W[:, 1])
        z = W[:, 2]
        out = keep & ~(inside & self.valid[i, j])
        lid = keep & ~out & (z > self.lid[i, j])
        wall = keep & ~out & ~((z >= self.floor[i, j] + gap) | self.pit_at(i, j))
        occ = keep & ~((z < self.occ_lo[i, j] - gap) | (z > self.occ_hi[i, j] + gap))
        yl = keep & ~((W[:, 1] >= self.ylim[0]) & (W[:, 1] <= self.ylim[1]))
        r = dict(out=int(out.sum()), lid=int(lid.sum()), wall=int(wall.sum()), occ=int(occ.sum()), ylim=int(yl.sum()))
        if out.any():
            r["out_at"] = tuple(np.round(W[out][0], 3))
        if wall.any():
            r["wall_at"] = tuple(np.round(W[wall][0], 3))
        return r

    def occupy(self, tris, pad=0.0):
        """Marks the cells under triangles (world) as taken between their lowest and highest z."""
        s = self.step
        for t in tris:
            xs, ys, zs = [p[0] for p in t], [p[1] for p in t], [p[2] for p in t]
            i0, i1 = int(math.floor((min(xs) - pad - self.x0) / s)), int(math.floor((max(xs) + pad - self.x0) / s))
            j0, j1 = int(math.floor((min(ys) - pad - self.y0) / s)), int(math.floor((max(ys) + pad - self.y0) / s))
            i0, j0 = max(i0, 0), max(j0, 0)
            i1, j1 = min(i1, self.nx - 1), min(j1, self.ny - 1)
            if i0 > i1 or j0 > j1:
                continue
            lo_, hi_ = min(zs), max(zs)
            sl = (slice(i0, i1 + 1), slice(j0, j1 + 1))
            self.occ_lo[sl] = self.occ_lo[sl].clip(None, lo_)
            self.occ_hi[sl] = self.occ_hi[sl].clip(hi_, None)

    def spot(self, hx, hy, h, cost, mode="floor", gap=0.012, flat=0.06, hmin=None):
        """The best place (lowest cost(X, Y)) for a piece of footprint 2hx x 2hy (x across, y along), h tall (None:
        up to the lid): mode "floor" stands it on the floor (flat to 'flat' under it, no wall rising beside it),
        "sink" stands it in the pit from the cut up, "hang" hangs it as high as it goes (on a wall: the brake
        booster). Returns (x, y, z0, h) or None."""
        import numpy as np
        s = self.step
        wx, wy = max(0, int(math.ceil(hx / s - 0.5))), max(0, int(math.ceil(hy / s - 0.5)))
        V = _win(self.valid.astype(np.uint8), wx, wy, np.minimum, 0).astype(bool)
        F = _win(self.floor, wx, wy, np.maximum, 9.0)
        Fr = _win(self.floor_raw, wx, wy, np.maximum, 9.0)
        Fm = _win(self.floor_raw, wx, wy, np.minimum, -9.0)
        L = _win(self.lid, wx, wy, np.minimum, -9.0)
        OL = _win(self.occ_lo, wx + 1, wy + 1, np.minimum, np.inf)
        OH = _win(self.occ_hi, wx + 1, wy + 1, np.maximum, -np.inf)
        if mode == "sink":
            z0 = np.full(V.shape, self.pit + 0.002)
            ok = V & (F <= self.pit + 0.012)
        elif mode == "hang":
            z0 = L - (h if h is not None else 0.0)
            ok = V & (z0 >= F + gap)
        else:
            z0 = Fr + 0.003
            ok = V & (F <= z0 + 0.012) & (z0 - Fm <= flat)
        hh = (L - z0) if h is None else np.full(V.shape, float(h))
        ok &= (z0 + hh <= L + 1e-6) & (hh >= (hmin if hmin is not None else (h or 0.0)) - 1e-6)
        ok &= (OH < z0 - gap) | (OL > z0 + hh + gap)
        ok &= (self.Y - hy >= self.ylim[0]) & (self.Y + hy <= self.ylim[1])
        if not ok.any():
            return None
        c = np.where(ok, cost(self.X, self.Y), np.inf)
        k = np.unravel_index(int(np.argmin(c)), c.shape)
        return float(self.X[k]), float(self.Y[k]), float(z0[k]), float(hh[k])


def _world_tris(g):
    out = []
    for f in g.bm.faces:
        vs = [v.co.copy() for v in f.verts]
        for k in range(1, len(vs) - 1):
            out.append([vs[0], vs[k], vs[k + 1]])
    return out


def _cut(g, z):
    """Everything of a Geo below z cut away (open where it is cut: it stands on the bay's floor there)."""
    geom = list(g.bm.verts) + list(g.bm.edges) + list(g.bm.faces)
    bmesh.ops.bisect_plane(g.bm, geom=geom, dist=1e-5, plane_co=(0, 0, z), plane_no=(0, 0, 1), clear_inner=True)
    loose = [v for v in g.bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(g.bm, geom=loose, context='VERTS')


def engine_size(layout, n=4, diesel=False, intake=None):
    """Real outside sizes of an engine: (La along the crank with its belt drive, Wb across it over the manifolds,
    H from the sump's bottom to the top of what sits on it), metres. Inline: bore pitch 92 mm (diesel 108 mm),
    0.68 m tall (diesel 0.74), 0.62 m across; V8 0.80 x 0.72 x 0.70 (a diesel 0.86 x 0.76 x 0.78), a 60-degree V12
    1.00 x 0.66 x 0.62, a race V10 0.62 x 0.55 x 0.50; flat six 0.72 x 0.85 x 0.60; the air-cooled twin
    0.50 x 0.44 x 0.52; an electric drive unit 0.86 x 0.52 x 0.55 (a 0.33 m motor drum)."""
    if layout == "inline":
        p = 0.108 if diesel else 0.092
        return n * p + 0.07 + 0.10, (0.66 if diesel else 0.62), (0.74 if diesel else 0.68) + (0.04 if intake == "cleaner" else 0.0)
    if layout == "v":
        if n >= 12:
            return 0.92, 0.66, 0.62
        if n == 10:
            return 0.62, 0.55, 0.50
        if diesel:
            return 0.86, 0.76, 0.78
        return 0.80, 0.72, 0.70 + (0.06 if intake in ("cleaner", "blower") else 0.0)
    return {"flat": (0.62, 0.85, 0.60), "twin": (0.50, 0.44, 0.52), "electric": (0.86, 0.52, 0.55)}[layout]


def engine(geo, lo, hi, layout="inline", n=4, along_y=False, slant=0.0, bank=90.0, turbo=False, intake=None, diesel=False,
           aircooled=False, front=-1, battery=True, mats=None, cover=None, radiator=None, ignition=None, dress=None,
           lid=None, axle=None, seat="front", sump=0.18, gearbox="auto", fill=True, scale_min=0.4, size=None, show=0.30,
           fallback=None):
    """An engine of its real size for its layout and cylinders (engine_size, or size=(La, Wb, H)), with its
    gearbox, sitting in the bay the way a real one sits, and the bay round it filled with real-size parts.
    lo..hi: the bay (x, y: its opening and depth; lo z: the tub's floor, where the engine is cut - below it, it
    goes on down out of sight). lid: the panel over the bay (bonnet or engine lid): the bay is measured under it
    (Bay) and everything is kept inside it, 3.5 cm under the lid; None: the plain box lo..hi. seat: where it goes
    along the bay - "front" (its front end as far forward as it goes: a front engine behind its radiator, a mid
    engine against the bulkhead), "rear" (as far back: the 911, the 126), "axle" (centred on the axle's y: an
    electric drive) or "centre". sump: the height of the sump's bottom over the ground when the lid lets it (it
    is lowered, then scaled down a step at a time, until it fits: the ENGINE line says how much). gearbox:
    "transverse", "tunnel", "transaxle", "f1", None, or "auto" (by layout: transverse across the car, tunnel
    along it in front, transaxle behind, f1 behind a V10; none for electric). fill: the bay's parts round it -
    front bays: radiator with fan shroud across the front, strut towers over the wheels (axle given: the front
    axle's y), battery, fuse box, air box and duct, brake booster with master cylinder, washer and coolant tanks, a
    wiring loom, a heat shield on the firewall; rear and mid bays: the heat shield on the bulkhead, a coolant tank
    when water-cooled. The rest as _engine_core. The heart (layout "heart") still fills its box. Prints an ENGINE
    line and a BAY line; returns the faces it added."""
    import numpy as np
    if layout == "heart":
        return _engine_core(geo, lo, hi, layout, n, along_y, slant, bank, turbo, intake, diesel, aircooled, front, battery,
                            mats, cover, radiator, ignition, dress)
    m = {"block": "EngineIron" if diesel else "EngineBlock", "head": "EngineBlock", "cover": "EngineCover",
         "metal": "EngineMetal", "bright": "EngineBright", "header": "EngineHeader", "hose": "Hose", "cable": "HVOrange",
         "plastic": "EnginePlastic", "battery": "Battery", "tank": "Reservoir", "capred": "CapRed",
         "capyellow": "CapYellow", "capblue": "CapBlue", "bay": "EngineBay"}
    if cover is not None and isinstance(cover, str):
        m["cover"] = ENGINE_COVERS.get(cover, cover)
    m.update(mats or {})
    lo, hi = Vector(lo), Vector(hi)
    t0 = geo.tris()
    bay = Bay(lo, hi, lid)
    frontbay = (lo.y + hi.y) < 0
    fdir = -1 if frontbay else 1          # toward the end of the car the bay is at
    if gearbox == "auto":
        gearbox = None if layout == "electric" else ("transverse" if not along_y else
                                                     ("tunnel" if frontbay else ("f1" if layout == "v" and n == 10 else
                                                                                 ("tunnel" if layout == "v" else "transaxle"))))
    sf = 1 if front > 0 else -1
    La, Wb, H = size or engine_size(layout, n, diesel, intake)
    out = []
    items = []
    clip = bay.pit + 0.002

    def stamp(g, cut=True, occ=True):
        if cut:
            _cut(g, clip)
        if occ:
            bay.occupy(_world_tris(g))
        out.extend(geo.stamp(g))
        g.bm.free()

    # -- the radiator across the front and the heat shield on the firewall or bulkhead first: the engine goes between
    I_, J_ = np.indices(bay.valid.shape)
    pit_x = bay.X[bay.valid & bay.pit_at(I_, J_)]
    hw = float(np.max(np.abs(pit_x))) + 0.5 * bay.step if len(pit_x) else 0.3
    rad = None
    if fill and frontbay and layout in ("inline", "v") and radiator is not False:
        fans = not along_y and radiator != "thin"   # an engine along the car drives its own fan off the belt: no electric fans
        hy = 0.035 if fans else 0.024
        for hx in np.arange(min(0.40, hw - 0.02), 0.17, -0.02):
            r = bay.spot(hx, hy, None, lambda X, Y: Y * 10 + np.abs(X), mode="sink", hmin=0.22)
            if r:
                rad = (r, hx)
                break
        if rad:
            (x, y, z0, h), hx = rad
            g = Geo()
            _radiator(g, m, x, y, z0, hx, h, fdir, fans)
            items.append("radiator %.2f x %.2f" % (2 * hx, h))
            stamp(g)
            bay.ylim = (y + hy + (0.02 if fans else 0.012), bay.ylim[1])
    # -- the engine: built at its real size round the origin (sump's bottom at z 0), then placed
    if along_y:
        elo, ehi = Vector((-Wb / 2, -La / 2, 0.0)), Vector((Wb / 2, La / 2, H))
    else:
        elo, ehi = Vector((-La / 2, -Wb / 2, 0.0)), Vector((La / 2, Wb / 2, H))
    levels = [3, 2, 1, 0] if gearbox else [0]      # 0: the gearbox all under the floor and firewall, out of sight
    variants = []
    for lv in levels:
        g = Geo()
        info = {}
        _engine_core(g, elo, ehi, layout, n, along_y, slant, bank, turbo, intake, diesel, aircooled, front, battery,
                     mats, cover, None, ignition, False, real=True, gear=lv, gearkind=gearbox, info=info)
        g.bm.verts.index_update()
        V = np.array([v.co[:] for v in g.bm.verts])
        E = np.array([(e.verts[0].index, e.verts[1].index) for e in g.bm.edges], dtype=int).reshape(-1, 2)
        Vm = np.vstack([V, 0.5 * (V[E[:, 0]] + V[E[:, 1]])]) if len(E) else V
        variants.append((lv, g, info, V, E, Vm))
    best = None
    ylo, yhi = bay.y0, bay.y0 + bay.ny * bay.step
    scales = [1.0, 0.96, 0.92, 0.88, 0.84, 0.80, 0.76, 0.72, 0.68, 0.64, 0.60, 0.56, 0.52, 0.48, 0.44, 0.40]
    for sc in [s_ for s_ in scales if s_ >= scale_min - 1e-6]:
        # every place along and across the bay, with the highest the lid lets the engine sit there
        cands = []
        for lv, g, info, V, E, Vm in variants:
            Vs = Vm * sc
            cx = 0.5 * (Vs[:, 0].min() + Vs[:, 0].max())
            dx_nom = -cx if not along_y else 0.0
            cl = []
            for dx in np.arange(-0.16, 0.1601, 0.02) + round(dx_nom / 0.02) * 0.02:
                for dy in np.arange(ylo - Vs[:, 1].min() - 0.1, yhi - Vs[:, 1].max() + 0.1, 0.02):
                    if seat == "front":
                        c = dy + Vs[:, 1].min()
                    elif seat == "rear":
                        c = -(dy + Vs[:, 1].max())
                    elif seat == "axle":
                        c = abs(dy - (axle if axle is not None else 0.5 * (ylo + yhi)))
                    else:
                        c = abs(dy - 0.5 * (ylo + yhi))
                    W = Vs + np.array([dx, dy, 0.0])
                    i, j, inside = bay.idx(W[:, 0], W[:, 1])
                    lidv = np.where(inside & bay.valid[i, j], bay.lid[i, j], np.inf)
                    dzmax = float(np.min(lidv - W[:, 2]))
                    if np.isfinite(dzmax) and dzmax >= 0.03:
                        cl.append((c + 1.5 * abs(dx - dx_nom), dx, dy, dzmax))
            cl.sort()
            cands.append((lv, g, info, Vm * sc, E, cl))
        if os.environ.get("ENGINE_DEBUG_MAP") and sc == 1.0:
            for j in range(bay.ny - 1, -1, -2):
                print("BAYMAP %6.2f " % bay.Y[0, j] + "".join(
                    ("  ." if not bay.valid[i, j] else ("%3d" % (int(round(100 * bay.floor[i, j])) % 100) if not bay.pit_at(i, j) else " p%s" % chr(48 + min(9, int(10 * (bay.lid[i, j] - bay.pit))))))
                    for i in range(0, bay.nx, 3)))
        if os.environ.get("ENGINE_DEBUG") and sc in [float(v) for v in os.environ.get("ENGINE_DEBUG_SC", "1.0 0.84 0.68").split()]:
            I_, J_ = np.indices(bay.valid.shape)
            print("BAYDEBUG valid %d pit %d ylim %s lid %.2f..%.2f" % (bay.valid.sum(), (bay.valid & bay.pit_at(I_, J_)).sum(), bay.ylim,
                  bay.lid[bay.valid].min(), bay.lid[bay.valid].max()))
            for lv, g, info, Vs, E, cl in cands:
                if lv not in (0, 3):
                    continue
                rs = []
                for dzo in (0.0, 0.06, 0.12):
                    r2 = []
                    for _, dx, dy, dzmax in cl:
                        dz = min(sump, dzmax) - dzo
                        r2.append((bay.bad(Vs + np.array([dx, dy, dz]), E), dx, dy, dz, dzmax))
                    r2.sort()
                    rs += r2[:1]
                for b_, dx, dy, dz, dzmax in rs:
                    W = Vs + np.array([dx, dy, dz])
                    print("BAYDEBUG sc %.2f lv %d dx %.2f dy %.2f dz %.3f dzmax %.3f top %.3f bad %d %s" % (sc, lv, dx, dy, dz, dzmax, W[:, 2].max(), b_, bay.why(W)))
        # the highest band (the sump nearest its real height) first, then the longest gearbox, then the best place
        # a little higher than its real sump when the lid lets it (more of it shows), and at least 65 % of it over the
        # pit's floor when its bottom is far under it
        dzt = max(sump + 0.09, bay.pit - 0.35 * H * sc)
        while dzt >= 0.03 and best is None:
            for lv, g, info, Vs, E, cl in cands:
                for _, dx, dy, dzmax in cl:
                    dz = min(dzt, dzmax)
                    if dz <= dzt - 0.03 + 1e-9:
                        continue
                    Wd = Vs + np.array([dx, dy, dz])
                    if Wd[:, 2].max() < bay.pit + max(0.12, show * H * sc):      # too low to show
                        continue
                    if bay.bad(Wd, E) == 0:
                        best = (sc, lv, g, info, dx, dy, dz)
                        break
                if best:
                    break
            dzt -= 0.03
        if best:
            break
    if best is None:
        for v_ in variants:
            v_[1].bm.free()
        if fallback is not None:      # a bay too small for any real engine: the engine drawn to fill this box
            out = _engine_core(geo, fallback[0], fallback[1], layout, n, along_y, slant, bank, turbo, intake, diesel,
                               aircooled, front, battery, mats, cover, radiator, ignition, dress)
            print("ENGINE NOTE: the bay is too small for a real %s engine, drawn to fill (%.2f %.2f %.2f)..(%.2f %.2f %.2f)"
                  % ((layout,) + tuple(fallback[0]) + tuple(fallback[1])))
            return out
        print("ENGINE WARNING: no place in the bay for the %s engine, left out" % layout)
        return out
    sc, lv, g, info, dx, dy, dz = best
    for v_ in variants:
        if v_[1] is not g:
            v_[1].bm.free()
    T = Matrix.Translation((dx, dy, dz)) @ Matrix.Scale(sc, 4)
    for v in g.bm.verts:
        v.co = T @ v.co

    def tw(p):
        return None if p is None else T @ Vector(p)
    tb, therm, wpump = tw(info.get("tb")), tw(info.get("therm")), tw(info.get("wpump"))
    te = geo.tris()
    stamp(g)
    engine_tris = geo.tris() - te
    # -- radiator hoses
    hoses = Geo()
    if rad and therm is not None:
        (x, y, z0, h), hx = rad
        zt = z0 + h - 0.05
        side = 1 if therm.x > x else -1
        inlet = Vector((x + side * (hx - 0.03), y - fdir * 0.03, zt))
        top = max(therm.z, inlet.z) + 0.02
        hoses.tube([therm, therm + Vector((0, fdir * 0.03, 0.02)), Vector((0.5 * (therm.x + inlet.x), 0.5 * (therm.y + inlet.y), top)),
                    inlet - Vector((0, fdir * 0.02, 0)), inlet], 0.021, m["hose"], 8)
        if wpump is not None:
            outl = Vector((x - side * (hx - 0.03), y - fdir * 0.03, z0 + 0.05))
            hoses.tube([wpump, Vector((wpump.x, 0.5 * (wpump.y + outl.y), max(wpump.z - 0.04, outl.z))), outl], 0.021, m["hose"], 8)
    if len(hoses.bm.faces):
        stamp(hoses, occ=False)
    else:
        hoses.bm.free()
    vs_all = [v.co for f in out for v in f.verts]
    emn = Vector([min(c[k] for c in vs_all) for k in range(3)])
    emx = Vector([max(c[k] for c in vs_all) for k in range(3)])
    shield = None
    if fill:
        for hx in np.arange(min(0.50, hw - 0.02), 0.17, -0.02):
            r = bay.spot(hx, 0.008, None, (lambda X, Y: -Y * 10 + np.abs(X)) if frontbay else (lambda X, Y: Y * 10 + np.abs(X)),
                         mode="sink", hmin=0.15)
            if r:
                shield = (r, hx)
                break
        if shield:
            (x, y, z0, h), hx = shield
            g = Geo()
            h = h - 0.03
            _heat_shield(g, m, x, y, z0, hx, h)
            items.append("heat shield %.2f x %.2f" % (2 * hx, h))
            stamp(g)
    if fill and frontbay and layout in ("inline", "v"):
        _bay_front(bay, m, items, stamp, tb, along_y, sf, axle, emn, emx, intake, battery)
    elif fill and not aircooled and layout in ("v", "electric"):
        _bay_rear(bay, m, items, stamp)
    gb = ({0: "under the floor, out of sight", 1: "bell housing", 2: "short", 3: "full"}[lv] + " " + gearbox) if gearbox else "none"
    print("ENGINE %s %s%s%s%s%s, %s, cover %s, real %.2f x %.2f x %.2f m%s, gearbox %s, sump at %.2f, offset (%.2f %.2f), "
          "%d tris engine, %d tris in all" % (
              layout, "%d" % n if layout in ("inline", "v", "flat") else "", " %+.0f deg" % slant if slant and layout == "inline" else "",
              " turbo" if turbo else "", " " + intake if intake else "", " diesel" if diesel else "" + (" air-cooled" if aircooled else ""),
              "longitudinal" if along_y else "transverse", m["cover"], sc * La, sc * Wb, sc * H,
              "" if sc == 1.0 else " (scaled to %.2f to fit)" % sc, gb, dz, dx, dy, engine_tris, geo.tris() - t0))
    print("BAY pit %.2f, %d x %d cells, everything in (%.2f %.2f %.2f)..(%.2f %.2f %.2f); %s" % (
        bay.pit, bay.nx, bay.ny, emn.x, emn.y, emn.z, emx.x, emx.y, emx.z, ", ".join(items) if items else "nothing else"))
    return out


def _radiator(g, m, x, y, z0, hx, h, fdir, fans=True):
    """Radiator across the front (its face toward fdir), end tanks, and (fans) the fan shroud with its fan(s) behind
    it: 7 cm deep in all; without fans 4.8 cm (an engine along the car has its own fan on its belt)."""
    zc = z0 + 0.5 * h
    X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
    yc = y + fdir * (0.017 if fans else 0.0)          # core in front, shroud behind
    g.slab((x, yc, zc), X, Y, (hx - 0.035, 0.014, 0.5 * h - 0.015), m["metal"], 0.004, 1)
    for k in range(1, int(h / 0.05)):
        g.slab((x, yc + fdir * 0.015, z0 + k * 0.05), X, Y, (hx - 0.045, 0.002, 0.004), m["head"], 0.0, 1)
    for s in (-1, 1):
        g.slab((x + s * (hx - 0.022), yc, zc), X, Y, (0.022, 0.018, 0.5 * h), m["plastic"], 0.008, 1)
    g.cyl((x + hx - 0.022, yc, z0 + h - 0.012), (x + hx - 0.022, yc, z0 + h), 0.016, m["metal"], 10)
    if not fans:
        return
    ys = y - fdir * 0.010
    g.slab((x, ys, zc - 0.01), X, Y, (hx - 0.045, 0.008, 0.5 * h - 0.03), m["plastic"], 0.006, 1)
    nf = 2 if hx > 0.30 else 1
    rf = min(0.16, 0.5 * h - 0.05, (hx - 0.05) / nf - 0.01)
    for k in range(nf):
        fx = x + (0 if nf == 1 else (k - 0.5) * (hx - 0.05))
        c0 = Vector((fx, ys - fdir * 0.008, zc - 0.01))
        g.torus(c0 - fdir * Y * 0.004, Y, rf + 0.008, 0.010, m["plastic"], 20, 6)
        g.cyl(c0, c0 - fdir * Y * 0.016, 0.045, m["metal"], 12)
        for b in range(5):
            t = 2 * math.pi * b / 5 + 0.3
            d = Vector((math.cos(t), 0, math.sin(t)))
            g.slab(c0 - fdir * Y * 0.008 + d * (0.5 * rf + 0.02), d, Y, (0.5 * rf - 0.025, 0.007, 0.004), m["plastic"], 0.0, 1)


def _heat_shield(g, m, x, y, z0, hx, h):
    """A ribbed heat shield standing against the firewall or bulkhead."""
    X, Y = Vector((1, 0, 0)), Vector((0, 1, 0))
    g.slab((x, y, z0 + 0.5 * h), X, Y, (hx, 0.005, 0.5 * h), m["metal"], 0.003, 1)
    nr = max(2, int(h / 0.07))
    for k in range(1, nr):
        g.slab((x, y, z0 + k * h / nr), X, Y, (hx - 0.02, 0.009, 0.006), m["bright"], 0.003, 1)


def _tank(m, spot, cap, stamp):
    x, y, z0, h = spot
    g = Geo()
    X, Y = Vector((1, 0, 0)), Vector((0, 1, 0))
    hx = 0.065 if cap == "capblue" else 0.075
    hy = 0.085 if cap == "capblue" else 0.05
    hz = 0.5 * (h - 0.026)
    g.slab((x, y, z0 + hz), X, Y, (hx, hy, hz), m["tank"], min(0.025, 0.45 * min(hx, hy)), 2)
    g.cyl((x, y, z0 + 2 * hz - 0.004), (x, y, z0 + 2 * hz + 0.024), 0.026, m[cap], 10)
    stamp(g, cut=False)


def _bay_front(bay, m, items, stamp, tb, along_y, sf, axle, emn, emx, intake, battery):
    """The front bay's parts round the engine, each where a real one is and only where it fits."""
    import numpy as np
    X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
    yf, yb = bay.y0, bay.y0 + bay.ny * bay.step         # the bay's front and back
    gb_side = -sf if not along_y else 1                 # the gearbox's side (transverse: the end away from the belt)

    def corner(sx, yy):
        return lambda Xa, Ya: np.abs(Xa - sx * 1.0) + 1.2 * np.abs(Ya - yy)

    # strut towers over the front wheels
    if axle is not None:
        for sx in (1, -1):
            r = bay.spot(0.085, 0.085, None, lambda Xa, Ya, sx=sx: -sx * Xa + 2.0 * np.abs(Ya - axle), hmin=0.06, flat=0.05)
            if r and sx * r[0] > 0.35 and abs(r[1] - axle) < 0.25:
                x, y, z0, h = r
                g = Geo()
                ht = h - 0.01
                g.cyl((x, y, z0), (x, y, z0 + ht - 0.02), 0.080, m["bay"], 16)
                g.cyl((x, y, z0 + ht - 0.02), (x, y, z0 + ht), 0.075, m["bay"], 16, r1=0.068)
                g.cyl((x, y, z0 + ht - 0.002), (x, y, z0 + ht + 0.006), 0.030, m["metal"], 10)
                g.cyl((x, y, z0 + ht + 0.006), (x, y, z0 + ht + 0.020), 0.010, m["bright"], 8)
                for b in range(3):
                    t = 2 * math.pi * b / 3 + 0.5
                    p = Vector((x + 0.052 * math.cos(t), y + 0.052 * math.sin(t), z0 + ht - 0.004))
                    g.cyl(p, p + Z * 0.012, 0.009, m["metal"], 6)
                items.append("strut tower")
                stamp(g, cut=False)
    # battery (0.25 x 0.17 x 0.19) in a front corner, over the gearbox's side when the engine is across
    bat = None
    if battery:
        for sx in (gb_side, -gb_side):
            bat = bay.spot(0.09, 0.13, 0.215, corner(sx, yf), flat=0.05)
            if bat:
                break
        if bat:
            x, y, z0, h = bat
            g = Geo()
            g.slab((x, y, z0 + 0.007), X, Y, (0.092, 0.132, 0.007), m["metal"], 0.003, 1)          # tray
            g.slab((x, y, z0 + 0.014 + 0.095), X, Y, (0.085, 0.125, 0.095), m["battery"], 0.008, 2)
            zt = z0 + 0.014 + 0.19
            for k, cm in ((-1, m["capred"]), (1, m["plastic"])):
                p = Vector((x - 0.05 * float(np.sign(x)), y + k * 0.085, zt))
                g.cyl(p - Z * 0.004, p + Z * 0.020, 0.016, cm, 8)
            g.slab((x + 0.02 * float(np.sign(x)), y, zt + 0.006), X, Y, (0.012, 0.11, 0.004), m["metal"], 0.002, 1)   # hold-down bar
            items.append("battery")
            stamp(g, cut=False)
    # fuse box beside the battery
    if bat:
        fuse = bay.spot(0.06, 0.08, 0.085, lambda Xa, Ya: np.hypot(Xa - bat[0], Ya - bat[1]), flat=0.05)
        if fuse:
            x, y, z0, h = fuse
            g = Geo()
            g.slab((x, y, z0 + 0.035), X, Y, (0.055, 0.075, 0.035), m["plastic"], 0.006, 1)
            g.slab((x, y, z0 + 0.077), X, Y, (0.058, 0.078, 0.008), m["plastic"], 0.006, 1)
            items.append("fuse box")
            stamp(g, cut=False)
    # air box and its duct to the throttle
    if tb is not None and intake != "cleaner":
        abx = bay.spot(0.11, 0.16, 0.15, corner(float(np.sign(tb.x)) or -gb_side, yf), flat=0.05)
        if abx:
            x, y, z0, h = abx
            g = Geo()
            g.slab((x, y, z0 + 0.045), X, Y, (0.10, 0.15, 0.045), m["plastic"], 0.02, 2)
            g.slab((x, y, z0 + 0.10), X, Y, (0.10, 0.15, 0.05), m["plastic"], 0.02, 2)
            g.slab((x, y, z0 + 0.092), X, Y, (0.106, 0.156, 0.006), m["metal"], 0.004, 1)
            o = Vector((x + 0.04 * float(np.sign(tb.x - x)), y + 0.06 * float(np.sign(tb.y - y)), z0 + 0.15))
            mid = Vector((0.5 * (o.x + tb.x), 0.5 * (o.y + tb.y), max(o.z, tb.z) + 0.03))
            g.tube([o - Z * 0.02, o + Z * 0.02, mid, tb], 0.034, m["hose"], 8)
            items.append("air box")
            stamp(g, cut=False)
    # brake booster and master cylinder on the firewall, the driver's side (+X)
    bst = bay.spot(0.12, 0.15, 0.25, lambda Xa, Ya: np.abs(Xa - 0.36) * 2.0 - Ya * 4.0, mode="hang")
    if bst:
        x, y, z0, h = bst
        g = Geo()
        r = 0.115
        zc = z0 + r + 0.005
        yb_ = y + 0.15
        g.cyl((x, yb_ - 0.005, zc), (x, yb_ - 0.13, zc), r, m["plastic"], 18)
        g.torus(Vector((x, yb_ - 0.067, zc)), Y, r, 0.008, m["plastic"], 18, 5)
        g.cyl((x, yb_ - 0.13, zc), (x, yb_ - 0.29, zc), 0.032, m["metal"], 10)
        g.slab((x, yb_ - 0.21, zc + 0.032 + 0.03), X, Y, (0.035, 0.05, 0.03), m["tank"], 0.01, 1)
        g.cyl((x, yb_ - 0.21, zc + 0.088), (x, yb_ - 0.21, zc + 0.11), 0.02, m["capyellow"], 10)
        for k in (-1, 1):
            g.tube([Vector((x + k * 0.015, yb_ - 0.27, zc - 0.02)), Vector((x + k * 0.03, yb_ - 0.29, zc - 0.07)),
                    Vector((x + k * 0.05, yb_ - 0.29, zc - 0.16))], 0.0045, m["bright"], 4)
        items.append("brake booster")
        stamp(g, cut=True)
    # washer tank in the other front corner, coolant tank by the right strut tower
    side_b = -gb_side if not bat else (-1 if bat[0] > 0 else 1)
    w = bay.spot(0.07, 0.09, 0.20, corner(side_b, yf), flat=0.05)
    if w:
        _tank(m, w, "capblue", stamp)
        items.append("washer tank")
    c = bay.spot(0.08, 0.055, 0.14, lambda Xa, Ya: np.abs(Xa + 0.5) + np.abs(Ya - (axle if axle is not None else 0.5 * (yf + yb))), flat=0.05)
    if c:
        _tank(m, c, "capyellow", stamp)
        items.append("coolant tank")
    # wiring loom from the battery back along the fender to the firewall and across to the engine
    if bat:
        x, y, z0, h = bat
        zl = z0 + 0.03
        p_end = Vector((0.5 * (emn.x + emx.x), min(emx.y, bay.ylim[1]) - 0.02, zl + 0.04))
        pts = [Vector((x, y + 0.135, zl + 0.15)), Vector((x, y + 0.20, zl + 0.05)), Vector((0.6 * x + 0.4 * p_end.x, 0.5 * (y + 0.2 + p_end.y), zl + 0.05)), p_end]
        W = np.array([[p.x, p.y, p.z] for p in pts])
        sm = np.array([W[k] + (W[k + 1] - W[k]) * t for k in range(len(W) - 1) for t in np.linspace(0.15, 0.85, 5)])
        if bay.bad(sm, np.zeros((0, 2), int), gap=0.0, cut=False) == 0:
            g = Geo()
            g.tube(pts, 0.012, m["hose"], 6)
            items.append("loom")
            stamp(g, cut=False, occ=False)


def _bay_rear(bay, m, items, stamp):
    """A water-cooled rear or mid engine's bay: its coolant tank where it fits."""
    import numpy as np
    c = bay.spot(0.08, 0.055, 0.14, lambda Xa, Ya: -np.abs(Xa) + 0.5 * Ya, flat=0.05)
    if c:
        _tank(m, c, "capyellow", stamp)
        items.append("coolant tank")
