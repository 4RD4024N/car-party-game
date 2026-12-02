"""
Shared building blocks of the realistic cars (ArtSource/RealCars/gen_*.py); the rules they build to are in
ARABA_MODELI_TEKNIK.md. Runs inside Blender (bpy).

Blender space: Z up, front toward -Y, the car's left +X, metres, ground at Z = 0.

  reset() / materials()          scene and the shared material palette (M[name])
  Geo                            a mesh being built: primitives (box, rbox, lathe, sweep, tube, prism, text...) that
                                 each return the faces they made; stamp() copies another Geo in (transformed, mirrored)
  loft() / subsurf() / boolean() the body shells: half rings lofted and mirrored, smoothed, cut
  Surf                           ray casts onto finished shells, to seat details on them
  flare_arches() / arch_cutter() / arch_lip()      wheel openings
  groove_cutter()                panel gaps (door, bonnet and boot shut lines) as real grooves
  make_windows() / thicken()     glass panes set into frames, split off as their own objects; the shell given an inside
  round_lamp() / rect_lamp() / lamp_shell()        lamps and the LampRig glow shells over their lenses
  seat() / steering_wheel() / dashboard() ...      the cabin
  badge()                        raised lettering
  report() / check()             what was built, held against the spec
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

M = {}
scene = None


# ====================================================================================================== scene, materials
def reset():
    """An empty scene in metres (factory settings in background mode; the open scene cleared otherwise)."""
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


# name: (rgb, metallic, roughness, alpha). In the game only CarPaint keeps highlights (RealCarPostprocessor); every
# other surface is matt, so the look comes from the shapes and from these tones. A material whose name holds "Glass"
# is a pane that cracks (CarDamage); "Chrome" and "Rim" are toned down on import.
PALETTE = {
    "CarPaint":   ((0.20, 0.30, 0.43), 0.35, 0.30, 1.0),
    "Glass":      ((0.016, 0.026, 0.036), 0.0, 0.05, 0.62),
    "Chrome":     ((0.70, 0.71, 0.73), 1.0, 0.20, 1.0),
    "ChromeDark": ((0.30, 0.31, 0.33), 1.0, 0.30, 1.0),
    "Trim":       ((0.012, 0.012, 0.014), 0.0, 0.60, 1.0),     # black plastic, shut lines
    "Rubber":     ((0.022, 0.022, 0.024), 0.0, 0.85, 1.0),     # window seals, wiper blades
    "Tire":       ((0.016, 0.016, 0.017), 0.0, 0.90, 1.0),
    "Rim":        ((0.62, 0.64, 0.66), 0.8, 0.30, 1.0),
    "RimShade":   ((0.20, 0.21, 0.22), 0.6, 0.45, 1.0),        # the barrel behind the spokes
    "RimDark":    ((0.018, 0.018, 0.020), 0.0, 0.60, 1.0),
    "BrakeDisc":  ((0.34, 0.34, 0.36), 0.9, 0.50, 1.0),
    "Caliper":    ((0.55, 0.03, 0.03), 0.2, 0.40, 1.0),
    "LensClear":  ((0.60, 0.65, 0.68), 0.0, 0.10, 1.0),
    "LensDeep":   ((0.24, 0.27, 0.30), 0.0, 0.15, 1.0),        # the bowl seen through a clear lens
    "LensAmber":  ((0.90, 0.34, 0.02), 0.0, 0.20, 1.0),
    "LensRed":    ((0.50, 0.018, 0.018), 0.0, 0.20, 1.0),
    "LensRedDeep": ((0.24, 0.008, 0.008), 0.0, 0.25, 1.0),
    "LensWhite":  ((0.78, 0.78, 0.76), 0.0, 0.20, 1.0),
    "Underbody":  ((0.012, 0.012, 0.013), 0.0, 0.90, 1.0),
    "Chassis":    ((0.045, 0.045, 0.048), 0.2, 0.80, 1.0),     # axles, tank, subframes under the floor
    "Exhaust":    ((0.26, 0.25, 0.24), 0.9, 0.45, 1.0),
    "GrilleDark": ((0.010, 0.010, 0.012), 0.0, 0.60, 1.0),
    "Interior":   ((0.030, 0.030, 0.034), 0.0, 0.75, 1.0),
    "Seat":       ((0.070, 0.060, 0.055), 0.0, 0.70, 1.0),
    "Dash":       ((0.020, 0.020, 0.022), 0.0, 0.65, 1.0),
    "Mirror":     ((0.36, 0.42, 0.48), 0.0, 0.10, 1.0),
    "Badge":      ((0.80, 0.58, 0.10), 0.9, 0.30, 1.0),
    "LampShell":  ((0.5, 0.5, 0.5), 0.0, 0.5, 1.0),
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


# ====================================================================================================== small maths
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
    """Piecewise-linear lookup in rows sorted by column 0."""
    if x <= table[0][0]:
        return table[0][col]
    for a, b in zip(table, table[1:]):
        if x <= b[0]:
            t = (x - a[0]) / (b[0] - a[0]) if b[0] > a[0] else 0.0
            return a[col] + (b[col] - a[col]) * t
    return table[-1][col]


def row(table, x):
    """A whole interpolated row (without column 0)."""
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
    """Points along a polyline (2D or 3D tuples) about every 'step'; the corners stay."""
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
            out.append((1 - s) ** 2 * p0 + 2 * s * (1 - s) * b + s ** 2 * p1)   # quadratic Bezier ~ arc
    return out


def rounded_rect(w, h, r, n=3):
    """Outline of a w x h rectangle centred on the origin with rounded corners, counter-clockwise (u, v)."""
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


# ====================================================================================================== Geo
class Geo:
    """A mesh being built, with named material slots. Every primitive returns the faces it made."""

    def __init__(self):
        self.bm = bmesh.new()
        self.slots = []

    # ------------------------------------------------------------------ basics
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
        """Smooth faces with the edges sharper than 'angle' kept hard."""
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

    # ------------------------------------------------------------------ flat pieces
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
        """A flat disc (or ring) facing 'normal'."""
        u, w = _perp(normal)
        c = Vector(center)
        if r_in <= 0:
            return self.poly([c + (u * math.cos(2 * math.pi * k / n) + w * math.sin(2 * math.pi * k / n)) * r for k in range(n)], mat_name, normal)
        rows = [[c + (u * math.cos(2 * math.pi * k / n) + w * math.sin(2 * math.pi * k / n)) * rr for k in range(n)] for rr in (r_in, r)]
        return self.grid(rows, mat_name, normal, smooth=False, closed=True)

    # ------------------------------------------------------------------ boxes
    def hexa(self, p, mat_name, smooth=False):
        """Eight corners: bottom ring p[0..3], top ring p[4..7] (same order)."""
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
        """A box with rounded edges (radius r), optionally placed by 'matrix' / mirrored."""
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

    # ------------------------------------------------------------------ revolved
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
        """A cylinder (or cone, r1) from p0 to p1."""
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

    # ------------------------------------------------------------------ swept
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
        # arc length parameter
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

    # ------------------------------------------------------------------ extruded outlines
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

    # ------------------------------------------------------------------ lettering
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


# ====================================================================================================== objects
def shade_ob(ob, angle=38.0):
    g = Geo.from_object(ob)
    g.shade(angle)
    g.bm.to_mesh(ob.data)
    g.bm.free()


def bake(ob):
    """Applies the object's modifiers."""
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


# ====================================================================================================== shells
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
        """|x| of the side at (y, z)."""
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


# ====================================================================================================== wheel openings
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
            dirs.append((qy, qz, tz / L, -ty / L))      # outward normal of a counter-clockwise outline
    for sx in sides:
        rings = []
        last = None
        for (dy, dz, ny, nz) in dirs:
            ring = []
            edge = surf.x(yc + dy + ny * 0.008, zc + dz + nz * 0.008, sx, default=-1.0)
            if edge < 0:        # off the body here (below the sill): no lip yet, or the lip ends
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


# ====================================================================================================== panel gaps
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
    """Cuts the lines into ob as grooves, 'batch' lines to a cut (crossing lines belong in different cuts)."""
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


# ====================================================================================================== glass, cabin shell
def _regions(faces):
    """Connected groups (by shared edges) among the given faces."""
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
        # the patch's corners eased: a corner vertex slides (on the surface) toward the middle of its two neighbours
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
                if a.normalized().dot(b.normalized()) > -0.75:      # a corner (more than ~40 degrees off straight)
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
    """Deletes the faces for which test(face) is true."""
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
    # the modifier writes the original faces first, then the inner copies, then the rim
    for i in range(n_before, len(polys)):
        polys[i].material_index = ii
    ob.data.update()


# ====================================================================================================== lamps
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
    R = Uu.cross(A).normalized()            # to the right when looking at the lamp from outside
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
    """A LampRig node that is a thin box (for a lamp without a modelled lens)."""
    g = Geo()
    g.box(lo, hi, "LampShell")
    return g.to_object(name, rig)


# ====================================================================================================== cabin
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


# The turning part of each steering wheel built (rim, spokes, hub), waiting for finish() to put it under the body as
# its own node, "SteeringWheel", which the game turns with the front wheels (Cars/SteeringWheelVisual.cs).
STEERING_NODE = "SteeringWheel"
_steering = []


def steering_wheel(geo, c, tilt=24.0, r=0.185, rim_r=0.014, spokes=3, mat_name="Dash", column=0.30):
    """A steering wheel centred at c facing the driver (the rim's axis tilted 'tilt' degrees up from the -Y... +Y
    line), with its column running forward-down. The column stays in geo (it does not turn); the rim, spokes and hub
    become the SteeringWheel node at finish(), modelled in place (origin at the car's, like every body part), so the
    game finds its pivot (the rim's centre) and axis (the rim's normal) from the mesh."""
    a = math.radians(tilt)
    axis = Vector((0, math.cos(a), math.sin(a)))        # toward the driver and up
    turning = Geo()
    turning.torus(c, axis, r, rim_r, mat_name, 20, 6)
    u, w = _perp(axis)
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
    """The steering wheels built so far, each its own node under the body (at the origin, unturned)."""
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
    # instrument cowl + dials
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
    """An inside mirror hanging at c (top centre of the windscreen), looking back."""
    geo.rbox((c[0] - w / 2, c[1], c[2] - h), (c[0] + w / 2, c[1] + 0.025, c[2]), "Dash", 0.008, 1)
    geo.poly([(c[0] - w / 2 + 0.01, c[1] + 0.0285, c[2] - h + 0.008), (c[0] + w / 2 - 0.01, c[1] + 0.0285, c[2] - h + 0.008),
              (c[0] + w / 2 - 0.01, c[1] + 0.0285, c[2] - 0.008), (c[0] - w / 2 + 0.01, c[1] + 0.0285, c[2] - 0.008)], "Mirror", (0, 1, 0))
    geo.cyl((c[0], c[1] + 0.012, c[2]), (c[0], c[1] - 0.03, c[2] + 0.05), 0.008, "Dash", 6)


# ====================================================================================================== outside parts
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
    """A tailpipe ending at c (its mouth), running 'length' back into the car."""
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
    """Raised lettering centred at c on a surface looking along 'facing'."""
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


# ====================================================================================================== pipeline steps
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
    """Deletes the faces of ob that lie under the skin 'surf' (the foot of a greenhouse, inside the body)."""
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


def finish(root, rig, name, out, zfix=True):
    """The last steps of every generator: overlapping coplanar faces pulled apart, n-gons split, the report and the
    checks of the spec printed, the .blend saved."""
    import realcar_zfix
    attach_steering(root)
    if os.environ.get("CAR_ZDEBUG"):
        zreport(root)
    if zfix:
        realcar_zfix.resolve(root)
    finish_root(root, rig)
    rep = report(root, rig)
    errors = check(root, rig, name)
    save(out)
    return rep, errors


# ====================================================================================================== report, checks
WHEELS = ("wheel-front-left", "wheel-front-right", "wheel-back-left", "wheel-back-right")
LAMPS = ("Headlight_L", "Headlight_R", "Brake_L", "Brake_R", "TurnFront_L", "TurnFront_R")


def finish_root(root, rig):
    """Last pass over the model: every mesh's n-gons split, loose vertices dropped."""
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


def check(root, rig, name):
    """The spec's rules (ARABA_MODELI_TEKNIK.md) held against the model; prints CHECK lines, returns the errors."""
    errors = []
    def err(msg):
        errors.append(msg)
        print("CHECK ERROR", msg)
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
