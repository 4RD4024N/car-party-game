"""The ten car hats (Resources/Hats/<id>.fbx), modelled procedurally.

    blender -b --factory-startup --python ArtSource/Hats/gen_hats.py

Builds every hat with bmesh, saves ArtSource/Hats/hats.blend and exports one FBX a hat to Assets/_Game/Resources/Hats.

A hat: one mesh object named as its id, origin (0, 0, 0), base at Z = 0 centred on the Z axis, front toward -Y (Unity
+Z after the export), metres. Only the propeller hat has a child: the mesh "propeller", its origin on the spin axis.
Every part is a closed shell with outward normals; parts either cut into each other or stay millimetres apart, never
coplanar. "HatPaint" is the one material the game tints with the car's colour.
"""
import bpy, bmesh, math, os, random, sys
from math import sin, cos, pi, radians
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "_Game", "Resources", "Hats")
BLEND = os.path.join(HERE, "hats.blend")
TRI_LIMIT = 4000

# name: (rgb linear, metallic, roughness)
PALETTE = {
    "HatPaint":        ((1.00, 1.00, 1.00), 0.0, 0.55),     # the car's colour in the game
    "Hat_Black":       ((0.012, 0.012, 0.016), 0.0, 0.40),  # top hat silk
    "Hat_Leather":     ((0.23, 0.115, 0.045), 0.0, 0.70),   # cowboy felt
    "Hat_Brass":       ((0.80, 0.56, 0.16), 0.9, 0.35),
    "Hat_CapDark":     ((0.030, 0.034, 0.045), 0.0, 0.60),  # cap peak, button, eyelets
    "Hat_PartyWhite":  ((0.90, 0.90, 0.88), 0.0, 0.60),
    "Hat_PartyYellow": ((1.00, 0.72, 0.05), 0.0, 0.60),
    "Hat_Gold":        ((1.00, 0.74, 0.22), 1.0, 0.35),
    "Hat_GemRed":      ((0.75, 0.02, 0.04), 0.0, 0.40),
    "Hat_GemBlue":     ((0.03, 0.14, 0.80), 0.0, 0.40),
    "Hat_GemGreen":    ((0.02, 0.55, 0.12), 0.0, 0.40),
    "Hat_Velvet":      ((0.36, 0.015, 0.04), 0.0, 0.80),
    "Hat_Steel":       ((0.56, 0.58, 0.61), 0.9, 0.35),
    "Hat_Bronze":      ((0.50, 0.31, 0.12), 0.9, 0.35),
    "Hat_Horn":        ((0.86, 0.78, 0.60), 0.0, 0.50),
    "Hat_ChefWhite":   ((0.93, 0.93, 0.91), 0.0, 0.80),
    "Hat_ChefBand":    ((0.78, 0.79, 0.80), 0.0, 0.75),
    "Hat_WizardBlue":  ((0.035, 0.065, 0.42), 0.0, 0.70),
    "Hat_WizardBand":  ((0.25, 0.04, 0.38), 0.0, 0.60),
    "Hat_KnitCream":   ((0.86, 0.82, 0.72), 0.0, 0.80),     # beanie cuff and pompom
    "Hat_PropYellow":  ((1.00, 0.72, 0.05), 0.0, 0.50),
    "Hat_PropRed":     ((0.80, 0.04, 0.04), 0.0, 0.50),
}


# ============================================================================================================ helpers
def lerp(a, b, t):
    return a + (b - a) * t


def clamp(v, a=0.0, b=1.0):
    return max(a, min(b, v))


def smooth01(t):
    t = clamp(t)
    return t * t * (3.0 - 2.0 * t)


def lin(a, b, n):
    return [a + (b - a) * i / (n - 1) for i in range(n)]


def tab(xs, ys, x):
    """Piecewise linear table."""
    if x <= xs[0]:
        return ys[0]
    for i in range(1, len(xs)):
        if x <= xs[i]:
            return lerp(ys[i - 1], ys[i], (x - xs[i - 1]) / (xs[i] - xs[i - 1]))
    return ys[-1]


def bez(p, t):
    a, b, c, d = p
    s = 1.0 - t
    return a * (s * s * s) + b * (3 * s * s * t) + c * (3 * s * t * t) + d * (t * t * t)


def prof(*pts, n=3, closed=False):
    """A lathe profile [(r, z)] from corners (r, z) or (r, z, radius): a corner with a radius is rounded in n steps."""
    P = [Vector((p[0], p[1])) for p in pts]
    out = []
    m = len(pts)
    for i, p in enumerate(pts):
        rad = p[2] if len(p) > 2 else 0.0
        if rad <= 0.0 or (not closed and (i == 0 or i == m - 1)):
            out.append((p[0], p[1]))
            continue
        a, b, c = P[(i - 1) % m], P[i], P[(i + 1) % m]
        u1, u2 = a - b, c - b
        l1, l2 = u1.length, u2.length
        u1 /= l1
        u2 /= l2
        ang = u1.angle(u2)
        d = min(rad / max(math.tan(ang / 2.0), 1e-6), 0.45 * l1, 0.45 * l2)
        q0, q1 = b + u1 * d, b + u2 * d
        for k in range(n + 1):
            t = k / n
            q = q0 * ((1 - t) ** 2) + b * (2 * t * (1 - t)) + q1 * (t * t)
            out.append((q.x, q.y))
    return out


def catmull(pts, sub=2):
    """A smoother profile through the points of an open one."""
    out = []
    P = [Vector(p) for p in pts]
    for i in range(len(P) - 1):
        p0, p1, p2, p3 = P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, len(P) - 1)]
        for k in range(sub):
            t = k / sub
            q = 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)
            out.append((max(q.x, 0.0), q.y))
    out.append(tuple(pts[-1]))
    return out


def frame(pos, normal, up=None):
    """Local Z along the normal, local Y toward 'up'."""
    z = normal.normalized()
    ref = up if up is not None else Vector((0, 0, 1))
    if abs(z.dot(ref.normalized())) > 0.985:
        ref = Vector((0, 1, 0))
    x = ref.cross(z).normalized()
    y = z.cross(x)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = pos
    return m


def path_frames(pts):
    """Tangents and a twist-free pair of normals along a polyline."""
    n = len(pts)
    tang = []
    for i in range(n):
        tang.append((pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized())
    n1 = Vector((1, 0, 0))
    if abs(tang[0].dot(n1)) > 0.9:
        n1 = Vector((0, 1, 0))
    out = []
    for t in tang:
        n1 = (n1 - t * n1.dot(t)).normalized()
        out.append((t, n1.copy(), t.cross(n1)))
    return out


def gore_angles(panels, per, groove, start=-pi / 2):
    """The angles of a dome of sewn panels: a seam vertex, then the panel between the two lips of the seam's groove."""
    angles, seam = [], []
    step = 2 * pi / panels
    for k in range(panels):
        a0 = start + k * step
        angles.append(a0)
        seam.append(True)
        for a in lin(a0 + groove, a0 + step - groove, per - 1):
            angles.append(a)
            seam.append(False)
    return angles, seam


def get_mat(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    rgb, metal, rough = PALETTE[name]
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    b.inputs["Alpha"].default_value = 1.0
    m.diffuse_color = (rgb[0], rgb[1], rgb[2], 1.0)
    m.metallic = metal
    m.roughness = rough
    return m


# ============================================================================================================ building
class Hat:
    """One mesh in the making: parts are built on their own, checked, and added."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.slots = []
        self.parts = []      # (label, bvh, [(centre, normal, area)])
        self.warn = []

    def slot(self, mat):
        if mat not in self.slots:
            self.slots.append(mat)
        return self.slots.index(mat)

    def part(self, label, mat):
        return Part(self, label, mat)

    def overlaps(self, gap=0.002):
        """Area (m2) of faces lying within 'gap' of another part's surface and parallel to it: what would z-fight."""
        out = []
        for ia, (la, _, fa) in enumerate(self.parts):
            for ib, (lb, bvh, _) in enumerate(self.parts):
                if ia == ib:
                    continue
                area = 0.0
                for c, n, a in fa:
                    loc, nrm, _, _ = bvh.find_nearest(c, gap)
                    if loc is not None and abs(nrm.dot(n)) > 0.98:
                        area += a
                if area > 2e-5:
                    out.append((la, lb, area))
        return out


class Part:
    def __init__(self, hat, label, mat):
        self.hat = hat
        self.label = label
        self.mat = mat
        self.bm = bmesh.new()

    # ---------------------------------------------------------------------------------------------- low level
    def face(self, verts, mat=None):
        try:
            f = self.bm.faces.new(verts)
        except ValueError:
            return None
        f.material_index = self.hat.slot(mat or self.mat)
        f.smooth = True
        return f

    def _bridge(self, rings, mat, matfn, closed):
        m = len(rings)
        pairs = [(i, i + 1) for i in range(m - 1)] + ([(m - 1, 0)] if closed else [])
        for i, i2 in pairs:
            A, B = rings[i], rings[i2]
            n = max(len(A), len(B))
            if n == 1:
                continue
            for j in range(n):
                j2 = (j + 1) % n
                mm = matfn(i, j) if matfn else mat
                if len(A) == 1:
                    self.face([A[0], B[j], B[j2]], mm)
                elif len(B) == 1:
                    self.face([A[j], B[0], A[j2]], mm)
                else:
                    self.face([A[j], B[j], B[j2], A[j2]], mm)

    # ---------------------------------------------------------------------------------------------- primitives
    def revolve(self, profile, n=32, mat=None, angles=None, deform=None, matfn=None, closed=False, xf=None):
        """Turns a profile [(r, z)] about Z. A point on the axis is a pole. deform(r, a, z, i, j) -> Vector places a
        vertex; matfn(i, j) names the material of the quad after profile point i and angle j; closed joins the last
        ring to the first (a ring-shaped part)."""
        if angles is None:
            angles = [2 * pi * j / n - pi / 2 for j in range(n)]
        rings = []
        for i, (r, z) in enumerate(profile):
            ring = []
            for j, a in enumerate(angles if r > 1e-7 else angles[:1]):
                p = deform(r, a, z, i, j) if deform else Vector((r * cos(a), r * sin(a), z))
                ring.append(self.bm.verts.new(xf @ p if xf else p))
            rings.append(ring)
        self._bridge(rings, mat, matfn, closed)
        return rings

    def sweep(self, loops, mat=None, closed=False, caps=True, matfn=None, xf=None):
        """Skins a run of closed loops (lists of Vectors, the same count each). A loop shrunk to a point is a tip; an
        open end is capped with a fan."""
        rings = []
        for L in loops:
            c = sum(L, Vector()) / len(L)
            if max((p - c).length for p in L) < 1e-6:
                rings.append([self.bm.verts.new(xf @ c if xf else c)])
            else:
                rings.append([self.bm.verts.new(xf @ p if xf else p) for p in L])
        self._bridge(rings, mat, matfn, closed)
        if caps and not closed:
            for ring, flip in ((rings[0], False), (rings[-1], True)):
                if len(ring) == 1:
                    continue
                c = self.bm.verts.new(sum((v.co for v in ring), Vector()) / len(ring))
                for j in range(len(ring)):
                    j2 = (j + 1) % len(ring)
                    self.face([c, ring[j2], ring[j]] if flip else [c, ring[j], ring[j2]], mat)
        return rings

    def sphere(self, c, r, seg=8, rings=5, mat=None, scale=(1, 1, 1), xf=None):
        prof_ = [(r * sin(pi * k / rings), -r * cos(pi * k / rings)) for k in range(rings + 1)]
        prof_[0] = (0.0, -r)
        prof_[-1] = (0.0, r)
        m = Matrix.Translation(Vector(c)) @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
        return self.revolve(prof_, n=seg, mat=mat, xf=(xf @ m) if xf else m)

    def pompom(self, c, r, mat=None, fluff=0.09, seed=1):
        """A ball of tufts: an icosphere with every vertex pushed in or out a little."""
        rnd = random.Random(seed)
        before = set(self.bm.faces)
        res = bmesh.ops.create_icosphere(self.bm, subdivisions=3, radius=r)
        for v in res["verts"]:
            v.co = v.co * (1.0 + fluff * (rnd.random() * 2.0 - 1.0)) + Vector(c)
        for f in self.bm.faces:
            if f not in before:
                f.material_index = self.hat.slot(mat or self.mat)
                f.smooth = True

    def box(self, size, mat=None, bevel=0.004, xf=None):
        """A chamfered box centred on the local origin."""
        before = set(self.bm.faces)
        res = bmesh.ops.create_cube(self.bm, size=1.0)
        verts = res["verts"]
        bmesh.ops.scale(self.bm, vec=Vector(size), verts=verts)
        edges = list({e for v in verts for e in v.link_edges})
        if bevel > 0:
            bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, offset_type='OFFSET', segments=1, profile=0.5, affect='EDGES')
        new = [f for f in self.bm.faces if f not in before]
        if xf:
            bmesh.ops.transform(self.bm, matrix=xf, verts=list({v for f in new for v in f.verts}))
        for f in new:
            f.material_index = self.hat.slot(mat or self.mat)
            f.smooth = True

    def star(self, xf, R, mat=None, inner=0.42, front=0.016, back=0.03, snap=None, lift=0.003):
        """A five-pointed star, faceted to a ridge at its centre, in the local XY plane (a point toward +Y, the face
        toward +Z). snap: a BVH of the surface it lies on; the outline is dropped onto it along the star's normal."""
        n = (xf.to_3x3() @ Vector((0, 0, 1))).normalized()
        rim = []
        for k in range(10):
            a = pi / 2 + k * pi / 5
            rr = R if k % 2 == 0 else R * inner
            w = xf @ Vector((rr * cos(a), rr * sin(a), 0.0))
            if snap is not None:
                hit = snap.ray_cast(w + n * 0.08, -n, 0.2)
                if hit[0] is not None:
                    w = hit[0] + n * lift
            rim.append(self.bm.verts.new(w))
        top = self.bm.verts.new(xf @ Vector((0, 0, front)))
        bot = self.bm.verts.new(xf @ Vector((0, 0, -back)))
        for k in range(10):
            k2 = (k + 1) % 10
            self.face([top, rim[k], rim[k2]], mat)
            self.face([bot, rim[k2], rim[k]], mat)

    # ---------------------------------------------------------------------------------------------- finishing
    def commit(self, angle=40.0):
        """Outward normals, hard edges past 'angle', a closed-shell check, then into the hat."""
        bm = self.bm
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        if bm.calc_volume(signed=True) < 0.0:
            bmesh.ops.reverse_faces(bm, faces=list(bm.faces))
        bm.normal_update()
        lim = radians(angle)
        open_edges = 0
        for e in bm.edges:
            if len(e.link_faces) == 2:
                e.smooth = e.calc_face_angle(0.0) <= lim
            else:
                open_edges += 1
        if open_edges:
            self.hat.warn.append("%s: %d open or branching edges" % (self.label, open_edges))
        bm.faces.ensure_lookup_table()
        self.hat.parts.append((self.label, BVHTree.FromBMesh(bm),
                               [(f.calc_center_median(), f.normal.copy(), f.calc_area()) for f in bm.faces]))
        tmp = bpy.data.meshes.new("part")
        bm.to_mesh(tmp)
        self.hat.bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
        bm.free()


def finish(hat, parent=None, origin=None):
    """The hat's bmesh as an object: n-gons split, UVs, weighted normals. origin: where the object sits in its parent
    (its geometry was built about its own origin)."""
    bm = hat.bm
    ng = [f for f in bm.faces if len(f.verts) > 4]
    if ng:
        bmesh.ops.triangulate(bm, faces=ng, quad_method='BEAUTY', ngon_method='BEAUTY')
    me = bpy.data.meshes.new(hat.name)
    bm.to_mesh(me)
    bm.free()
    for s in hat.slots:
        me.materials.append(get_mat(s))
    ob = bpy.data.objects.new(hat.name, me)
    bpy.context.scene.collection.objects.link(ob)
    if origin is not None:
        ob.location = Vector(origin)
    if parent is not None:
        ob.parent = parent
    me.uv_layers.new(name="UVMap")
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=radians(66.0), island_margin=0.01)
    bpy.ops.object.mode_set(mode='OBJECT')
    mod = ob.modifiers.new("normals", 'WEIGHTED_NORMAL')
    mod.keep_sharp = True
    mod.mode = 'FACE_AREA'
    mod.weight = 50
    bpy.ops.object.modifier_apply(modifier=mod.name)
    ob.select_set(False)
    return ob


def ground(ob, children=()):
    """Moves the geometry so that its lowest point is Z = 0 (the children's origins follow). Returns the shift."""
    lo = min(v.co.z for v in ob.data.vertices)
    if abs(lo) > 1e-7:
        for v in ob.data.vertices:
            v.co.z -= lo
        for c in children:
            c.location.z -= lo
        ob.data.update()
    return -lo


# ============================================================================================================ the hats
def build_tophat():
    h = Hat("tophat")
    RB, RC, H, TH = 0.335, 0.19, 0.50, 0.026

    def shape(r, a, z, i=0, j=0):
        ca, sa = cos(a), sin(a)
        t = clamp((r - RC - 0.012) / (RB - RC - 0.012)) if z < 0.06 else 0.0
        x = r * ca * 0.96 * (1.0 - 0.06 * t * t * ca * ca)
        y = r * sa * 1.05
        # the brim rolls up at the sides and dips a little front and back
        return Vector((x, y, z + 0.062 * t * t * abs(ca) ** 3 - 0.014 * t * t * sa * sa))

    body = h.part("body", "Hat_Black")
    profile = prof((0, 0), (RC, 0), (0.265, 0), (RB, 0, 0.011), (RB, TH, 0.011), (0.265, TH), (RC + 0.004, TH, 0.022),
                   (RC - 0.012, 0.24, 1.0), (RC + 0.022, H, 0.02), (0.11, H + 0.006), (0, H + 0.008), n=3)
    body.revolve(profile, n=40, deform=shape)
    body.commit(40)

    band = h.part("band", "HatPaint")
    z0, z1 = TH + 0.002, TH + 0.088
    ring = prof((RC - 0.03, z0), (RC + 0.013, z0, 0.004), (RC + 0.007, z1, 0.004), (RC - 0.03, z1), n=2, closed=True)
    band.revolve(ring, n=40, deform=shape, closed=True)
    band.commit(40)
    return h, None


def build_cowboy():
    h = Hat("cowboy")
    RC, RB, TH, HT = 0.175, 0.39, 0.022, 0.31

    def shape(r, a, z, i=0, j=0):
        ca, sa = cos(a), sin(a)
        brim = z < 0.06
        t = clamp((r - RC - 0.012) / (RB - RC - 0.012)) if brim else 0.0
        x = r * ca * lerp(0.86, 0.90, t)
        y = r * sa * lerp(1.10, 1.0, t)
        side = ca * ca
        z2 = z + 0.15 * t * t * side ** 1.5 - 0.018 * t * t * sa * sa      # sides curled up, front and back dipped
        x *= 1.0 - 0.20 * t * t * side
        if not brim:
            w = smooth01((z - 0.19) / 0.10)
            x *= 1.0 - 0.32 * w * smooth01(-y / 0.14)                      # the crown pinched at the front
            z2 -= 0.05 * w * math.exp(-(x / 0.05) ** 2) * (0.55 + 0.45 * smooth01(0.5 - y / 0.3))   # the centre crease
        return Vector((x, y, z2))

    body = h.part("body", "Hat_Leather")
    profile = prof((0, 0), (RC, 0), (0.25, 0), (0.32, 0), (RB, 0, 0.010), (RB, TH, 0.010), (0.32, TH), (0.25, TH),
                   (RC + 0.012, TH, 0.03), (RC + 0.002, 0.16, 0.6), (RC - 0.016, 0.275, 0.04), (0.115, HT - 0.004),
                   (0.075, HT), (0.04, HT + 0.001), (0, HT + 0.001), n=3)
    body.revolve(profile, n=40, deform=shape)
    body.commit(48)

    band = h.part("band", "HatPaint")
    z0, z1 = TH + 0.004, TH + 0.052
    ring = prof((RC - 0.03, z0), (RC + 0.023, z0, 0.004), (RC + 0.017, z1, 0.004), (RC - 0.03, z1), n=2, closed=True)
    band.revolve(ring, n=40, deform=shape, closed=True)
    band.commit(40)

    buckle = h.part("buckle", "Hat_Brass")
    p = shape(RC + 0.020, 0.0, (z0 + z1) / 2)
    buckle.box((0.016, 0.050, 0.060), bevel=0.004, xf=Matrix.Translation(p + Vector((0.004, 0, 0))))
    buckle.commit(50)
    return h, None


def build_cap():
    h = Hat("cap")
    R, H, ZB, SY, L = 0.275, 0.25, 0.05, 1.06, 0.20
    angles, seam = gore_angles(6, 8, radians(2.0))

    def shape(r, a, z, i=0, j=0):
        k = 1.0 - 0.022 * smooth01((z - 0.012) / 0.02) if seam[j] else 1.0
        return Vector((r * k * cos(a), r * k * sin(a) * SY, z))

    dome = h.part("dome", "HatPaint")
    profile = prof((0, 0), (R, 0, 0.012), (R, ZB), n=3)
    profile += [(R * cos(radians(e)), ZB + (H - ZB) * sin(radians(e))) for e in (10, 20, 30, 40, 50, 60, 70, 80)]
    profile.append((0, H))
    dome.revolve(profile, angles=angles, deform=shape)
    dome.commit(40)

    # the peak: a crescent slab out of the front, drooping to the sides
    peak = h.part("peak", "Hat_CapDark")
    PH, th = radians(62.0), 0.015
    loops = []
    for phi in lin(-PH, PH, 19):
        d = Vector((sin(phi), -cos(phi), 0.0))
        rd = R / math.sqrt(sin(phi) ** 2 + (cos(phi) / SY) ** 2)
        c = max(cos(phi / PH * pi / 2), 0.0)
        rin, rout = rd - 0.045, rd - 0.012 + (L + 0.012) * c ** 0.8
        mid = lerp(rin, rout, 0.5)
        loop = []
        for rho, zl in ((rin, 0.0), (mid, 0.0), (rout - 0.008, 0.0), (rout, th * 0.5), (rout - 0.008, th), (mid, th + 0.002), (rin, th)):
            p = d * rho
            p.z = 0.05 + zl - 0.035 * (p.x / R) ** 2 - 0.04 * max(rho - rd, 0.0)
            loop.append(p)
        loops.append(loop)
    peak.sweep(loops)
    peak.commit(40)

    button = h.part("button", "Hat_CapDark")
    button.sphere((0, 0, H + 0.003), 0.032, seg=10, rings=5, scale=(1, 1, 0.5))
    button.commit(60)

    for k in range(6):
        a = -pi / 2 + (k + 0.5) * pi / 3
        e = radians(52.0)
        pos = Vector((R * cos(e) * cos(a), SY * R * cos(e) * sin(a), ZB + (H - ZB) * sin(e)))
        nrm = Vector((pos.x / R ** 2, pos.y / (SY * R) ** 2, (pos.z - ZB) / (H - ZB) ** 2))
        eye = h.part("eyelet%d" % k, "Hat_CapDark")
        eye.revolve([(0, -0.008), (0.0095, -0.008), (0.0095, 0.0035), (0.006, 0.0050), (0, 0.0025)], n=8, xf=frame(pos, nrm))
        eye.commit(35)
    return h, None


def build_party():
    h = Hat("party")
    RB, H, N, M = 0.28, 0.70, 32, 12
    twist = radians(200.0)
    stripes = (["HatPaint"] * 5 + ["Hat_PartyWhite"] * 3 + ["HatPaint"] * 5 + ["Hat_PartyYellow"] * 3) * 2

    cone = h.part("cone", "HatPaint")
    profile = [(0, 0.012)] + [(lerp(RB, 0.02, k / M), lerp(0.012, H, k / M)) for k in range(M + 1)] + [(0, H)]

    def shape(r, a, z, i, j):
        a2 = a + twist * (z / H)
        return Vector((r * cos(a2), r * sin(a2), z))

    cone.revolve(profile, n=N, deform=shape, matfn=lambda i, j: "Hat_PartyWhite" if i == 0 else stripes[j])
    cone.commit(40)

    # a ruffled roll around the base
    rim = h.part("rim", "Hat_PartyWhite")
    rr = 0.024
    circ = [(RB + 0.002 + rr * cos(radians(e)), rr + rr * sin(radians(e))) for e in (-90, -30, 30, 90, 150, 210)]

    def ruffle(r, a, z, i, j):
        r2 = r + 0.007 * cos(8 * a) * (1.0 if r > RB else 0.3)
        return Vector((r2 * cos(a), r2 * sin(a), z))

    rim.revolve(circ, n=N, deform=ruffle, closed=True)
    rim.commit(70)

    pom = h.part("pompom", "Hat_PartyYellow")
    pom.pompom((0, 0, H + 0.035), 0.075, fluff=0.09, seed=4)
    pom.commit(180)
    return h, None


def build_crown():
    h = Hat("crown")
    RI, RO, ZB, HV, HP, FL, NPT, PER = 0.262, 0.284, 0.112, 0.17, 0.34, 0.10, 8, 8
    N = NPT * PER
    gems = ["Hat_GemRed", "Hat_GemBlue", "Hat_GemGreen"]

    def height(a):
        u = ((a + pi / 2) * NPT / (2 * pi)) % 1.0
        return HV + (HP - HV) * (1.0 - abs(2.0 * u - 1.0)) ** 1.4

    # the wall: a band whose top rises into the points, flaring outward with height
    wall = h.part("wall", "Hat_Gold")
    loops = []
    c = 0.004
    for j in range(N):
        a = 2 * pi * j / N - pi / 2 + pi / NPT      # a point at the front
        ht = height(a)
        f = lambda z: FL * z
        sec = [(RI, 0.0), (RO - c, 0.0), (RO + f(c), c), (RO + f(ZB), ZB), (RO + f(ht - c), ht - c), (RO + f(ht) - c, ht),
               (RI + f(ht), ht), (RI + f(ZB), ZB)]
        loops.append([Vector((r * cos(a), r * sin(a), z)) for r, z in sec])
    wall.sweep(loops, closed=True)
    wall.commit(52)

    def roll(label, rc, zc, rr):
        p = h.part(label, "Hat_Gold")
        p.revolve([(rc + rr * cos(radians(e)), zc + rr * sin(radians(e))) for e in (-90, -18, 54, 126, 198)], n=32, closed=True)
        p.commit(80)

    roll("base roll", RO + 0.003, 0.016, 0.016)
    roll("band roll", RO + FL * ZB + 0.002, ZB, 0.011)

    for k in range(NPT):
        a = -pi / 2 + (k + 0.5) * 2 * pi / NPT
        out = Vector((cos(a), sin(a), 0.0))
        # a round stone in a gold cup on the band, under each point
        zg = 0.064
        pos = out * (RO + FL * zg) + Vector((0, 0, zg))
        nrm = (out - Vector((0, 0, FL))).normalized()
        m = frame(pos, nrm)
        cup = h.part("cup%d" % k, "Hat_Gold")
        cup.revolve(prof((0, -0.012), (0.032, -0.012), (0.032, 0.006, 0.003), (0.024, 0.009), (0, 0.009), n=1), n=8, xf=m)
        cup.commit(50)
        gem = h.part("band gem%d" % k, gems[k % 3])
        gem.sphere((0, 0, 0.010), 0.023, seg=8, rings=4, scale=(1, 1, 0.62), xf=m)
        gem.commit(80)
        # and one on the point's tip
        ht = HP
        tip = h.part("tip gem%d" % k, gems[(k + 1) % 3])
        tip.sphere(out * ((RI + RO) / 2 + FL * ht) + Vector((0, 0, ht + 0.014)), 0.027, seg=8, rings=5)
        tip.commit(80)

    velvet = h.part("velvet", "Hat_Velvet")
    vp = [(0, 0.04), (RI - 0.03, 0.04), (RI + FL * 0.115 + 0.010, 0.115)] + catmull(
        [(0.245, 0.185), (0.19, 0.235), (0.11, 0.268), (0.0, 0.28)], sub=2)
    velvet.revolve(vp, n=24)
    velvet.commit(60)

    orb = h.part("orb", "Hat_Gold")
    orb.sphere((0, 0, 0.30), 0.034, seg=10, rings=6)
    orb.commit(80)
    return h, None


def build_viking():
    h = Hat("viking")
    R, H, ZC = 0.25, 0.30, 0.06

    def surf(e):
        """The dome at elevation e (a point and its outward normal in the (r, z) half plane)."""
        p = Vector((R * cos(e), ZC + (H - ZC) * sin(e)))
        n = Vector((cos(e) / R, sin(e) / (H - ZC))).normalized()
        return p, n

    dome = h.part("dome", "Hat_Steel")
    profile = prof((0, 0.006), (R, 0.006, 0.006), (R, ZC), n=2)
    profile += [(R * cos(radians(e)), ZC + (H - ZC) * sin(radians(e))) for e in (10, 20, 30, 40, 50, 60, 70, 80)]
    profile.append((0, H))
    dome.revolve(profile, n=32)
    dome.commit(40)

    rim = h.part("rim band", "Hat_Bronze")
    ring = prof((R - 0.02, 0.0), (R + 0.015, 0.0, 0.005), (R + 0.015, 0.068, 0.005), (R - 0.02, 0.068), n=1, closed=True)
    rim.revolve(ring, n=32, closed=True)
    rim.commit(50)

    # two straps over the dome, front to back and side to side (the second a little lower where they cross)
    for label, a, top, deep in (("strap fb", -pi / 2, 0.011, -0.015), ("strap lr", 0.0, 0.006, -0.011)):
        strap = h.part(label, "Hat_Bronze")
        d = Vector((cos(a), sin(a), 0.0))
        t = Vector((-sin(a), cos(a), 0.0))
        w, ch = 0.028, 0.003
        loops = []
        for e in lin(radians(-4.0), radians(184.0), 23):
            p, n = surf(e)
            loop = []
            for s, o in ((-w, deep), (w, deep), (w, top - ch), (w - ch, top), (-w + ch, top), (-w, top - ch)):
                q = p + n * o
                loop.append(d * q.x + t * s + Vector((0, 0, q.y)))
            loops.append(loop)
        strap.sweep(loops)
        strap.commit(50)

    boss = h.part("boss", "Hat_Bronze")
    boss.revolve(prof((0, H - 0.03), (0.058, H - 0.03), (0.058, H + 0.006, 0.006), (0.032, H + 0.017), (0.015, H + 0.034, 0.01),
                      (0.013, H + 0.05, 0.006), (0, H + 0.056), n=2), n=12)
    boss.commit(50)

    def rivet(label, pos, nrm):
        p = h.part(label, "Hat_Bronze")
        p.revolve([(0, -0.020), (0.011, -0.020), (0.011, 0.001), (0.0075, 0.0065), (0, 0.0085)], n=6, xf=frame(pos, nrm))
        p.commit(70)

    k = 0
    for i in range(12):
        a = radians(15.0 + 30.0 * i)
        out = Vector((cos(a), sin(a), 0.0))
        rivet("rivet%d" % k, out * (R + 0.015) + Vector((0, 0, 0.034)), out)
        k += 1
    for a, elevs, top in ((-pi / 2, (32.0, 60.0), 0.011), (pi / 2, (32.0, 60.0), 0.011), (0.0, (66.0,), 0.006), (pi, (66.0,), 0.006)):
        d = Vector((cos(a), sin(a), 0.0))
        for e in elevs:
            p, n = surf(radians(e))
            q = p + n * top
            rivet("rivet%d" % k, d * q.x + Vector((0, 0, q.y)), d * n.x + Vector((0, 0, n.y)))
            k += 1

    # the horns: out of the sides, curving up to a point
    for sx in (1.0, -1.0):
        ctrl = [Vector((0.19 * sx, 0, 0.165)), Vector((0.39 * sx, 0, 0.125)), Vector((0.47 * sx, 0, 0.30)), Vector((0.39 * sx, 0, 0.52))]
        ts = [0.0, 0.07, 0.16, 0.27, 0.39, 0.51, 0.63, 0.74, 0.84, 0.92, 0.97, 1.0]
        pts = [bez(ctrl, t) for t in ts]
        frames = path_frames(pts)
        loops = []
        for (t, p, (tg, n1, n2)) in zip(ts, pts, frames):
            r = 0.0 if t >= 1.0 else 0.068 * (1.0 - t) ** 0.8 + 0.004
            loops.append([p + (n1 * cos(2 * pi * k / 12) + n2 * sin(2 * pi * k / 12)) * r for k in range(12)])
        horn = h.part("horn%+d" % sx, "Hat_Horn")
        horn.sweep(loops)
        horn.commit(40)

        tg = (bez(ctrl, 0.10) - bez(ctrl, 0.04)).normalized()
        collar = h.part("collar%+d" % sx, "Hat_Bronze")
        ring = prof((0.05, -0.024), (0.084, -0.024, 0.005), (0.080, 0.022, 0.005), (0.05, 0.022), n=1, closed=True)
        collar.revolve(ring, n=12, closed=True, xf=frame(bez(ctrl, 0.07), tg))
        collar.commit(50)
    return h, None


def build_chef():
    h = Hat("chef")
    RBAND, HB, PLEATS = 0.247, 0.21, 16

    band = h.part("band", "Hat_ChefBand")
    band.revolve(prof((0, 0), (RBAND, 0, 0.006), (RBAND + 0.001, 0.030), (RBAND - 0.004, 0.037), (RBAND + 0.002, 0.044),
                      (RBAND + 0.004, HB, 0.008), (RBAND - 0.032, HB + 0.004, 0.006), (RBAND - 0.045, HB - 0.03), (0, HB - 0.03), n=2), n=32)
    band.commit(40)

    def shape(r, a, z, i, j):
        w = smooth01((z - 0.19) / 0.04) * (1.0 - 0.75 * smooth01((z - 0.30) / 0.22))
        r2 = r * (1.0 + 0.05 * w * cos(PLEATS * a))
        lean = 0.04 * smooth01((z - 0.24) / 0.30)
        return Vector((r2 * cos(a) + lean, r2 * sin(a) - 0.4 * lean, z - 0.03 * lean / 0.04 * (r * cos(a) / 0.36)))

    puff = h.part("puff", "Hat_ChefWhite")
    profile = [(0, 0.14), (0.20, 0.14)] + catmull([(0.225, 0.19), (0.25, 0.225), (0.315, 0.275), (0.36, 0.345), (0.358, 0.42),
                                                   (0.31, 0.485), (0.22, 0.525), (0.11, 0.545), (0.0, 0.55)], sub=2)
    profile = [p for k, p in enumerate(profile) if k < 4 or k % 2 == 0 or k > len(profile) - 4]   # thin the long run
    puff.revolve(profile, n=PLEATS * 4, deform=shape)
    puff.commit(60)
    return h, None


def build_wizard():
    h = Hat("wizard")
    RB, RC = 0.40, 0.20

    brim = h.part("brim", "Hat_WizardBlue")

    def flop(r, a, z, i, j):
        t = clamp((r - RC) / (RB - RC))
        return Vector((r * cos(a), r * sin(a), z + t * t * (0.022 * sin(3 * a + 0.6) + 0.012 * sin(5 * a + 2.0)) + 0.012 * t))

    brim.revolve(prof((0, 0), (RC, 0), (0.27, 0), (0.34, 0), (RB, 0.002, 0.008), (RB, 0.016, 0.008), (0.34, 0.022), (0.27, 0.028),
                      (RC + 0.012, 0.036), (0, 0.036), n=2), n=40, deform=flop)
    brim.commit(40)

    # the cone: circles along a spine that leans back and droops at the tip, with a few crumples where it bends
    ctrl = [Vector((0, 0, 0.012)), Vector((0, 0, 0.42)), Vector((0.02, 0.05, 0.76)), Vector((0.09, 0.30, 0.66))]
    ts = [0.0, 0.035, 0.08, 0.15, 0.22, 0.29, 0.36, 0.43, 0.50, 0.57, 0.64, 0.71, 0.78, 0.84, 0.90, 0.95, 1.0]
    pts = [bez(ctrl, t) for t in ts]
    frames = path_frames(pts)
    NS = 20

    def radius(t):
        if t >= 1.0:
            return 0.0
        return RC * (1.0 - t) ** 1.08 * (1.0 + 0.045 * sin(27.0 * t) * smooth01((t - 0.3) / 0.2)) + 0.004

    radii = [radius(t) for t in ts]
    loops = [[p + (n1 * cos(2 * pi * k / NS) + n2 * sin(2 * pi * k / NS)) * r for k in range(NS)]
             for p, r, (tg, n1, n2) in zip(pts, radii, frames)]
    cone = h.part("cone", "Hat_WizardBlue")
    cone.sweep(loops)
    cone_bvh = BVHTree.FromBMesh(cone.bm)
    cone.commit(40)

    band = h.part("band", "Hat_WizardBand")
    ring = prof((RC - 0.04, 0.026), (RC + 0.009, 0.026, 0.004), (RC - 0.001, 0.100, 0.004), (RC - 0.04, 0.100), n=2, closed=True)
    band.revolve(ring, n=32, closed=True)
    band.commit(40)

    buckle = h.part("buckle", "Hat_Gold")
    buckle.box((0.075, 0.016, 0.080), bevel=0.005, xf=Matrix.Translation(Vector((0, -(RC + 0.006), 0.063))))
    buckle.commit(50)

    # gold stars lying on the cone: (ring of the spine, angle around it in degrees, size)
    stars = h.part("stars", "Hat_Gold")
    for i, deg, size in ((4, -95, 0.062), (5, 150, 0.050), (6, 20, 0.056), (7, -160, 0.044), (8, 75, 0.050), (9, -60, 0.042),
                         (10, 175, 0.036)):
        tg, n1, n2 = frames[i]
        rad = n1 * cos(radians(deg)) + n2 * sin(radians(deg))
        slope = (radii[i + 1] - radii[i - 1]) / (pts[i + 1] - pts[i - 1]).length
        nrm = (rad - tg * slope).normalized()
        pos = pts[i] + rad * radii[i]
        stars.star(frame(pos + nrm * 0.003, nrm, up=tg), size, snap=cone_bvh)
    stars.commit(8)
    return h, None


def build_beanie():
    h = Hat("beanie")
    RIBS = 20
    N = RIBS * 4

    def knit(amp, r_from):
        def shape(r, a, z, i, j):
            r2 = r * (1.0 + amp * cos(RIBS * a) * smooth01((r - r_from) / 0.06))
            return Vector((r2 * cos(a), r2 * sin(a), z))
        return shape

    body = h.part("body", "HatPaint")
    profile = [(0, 0.02), (0.25, 0.02)] + catmull([(0.262, 0.06), (0.268, 0.115), (0.258, 0.17), (0.232, 0.22), (0.19, 0.26),
                                                   (0.13, 0.29), (0.065, 0.306), (0.0, 0.31)], sub=1)
    body.revolve(profile, n=N, deform=knit(0.014, 0.05))
    body.commit(50)

    cuff = h.part("cuff", "Hat_KnitCream")
    ring = prof((0.235, 0.004), (0.262, 0.0), (0.294, 0.0, 0.024), (0.297, 0.118, 0.024), (0.262, 0.122), (0.235, 0.116), n=2, closed=True)
    cuff.revolve(ring, n=N, deform=knit(0.020, 0.24), closed=True)
    cuff.commit(50)

    pom = h.part("pompom", "Hat_KnitCream")
    pom.pompom((0, 0, 0.385), 0.10, fluff=0.10, seed=7)
    pom.commit(180)
    return h, None


def build_propeller():
    h = Hat("propeller_hat")
    R, H, ZB = 0.27, 0.21, 0.045
    angles, seam = gore_angles(6, 8, radians(2.0))

    def shape(r, a, z, i, j):
        k = 1.0 - 0.022 * smooth01((z - 0.03) / 0.02) if seam[j] else 1.0
        return Vector((r * k * cos(a), r * k * sin(a), z))

    dome = h.part("dome", "HatPaint")
    profile = prof((0, 0.006), (R, 0.006, 0.006), (R, ZB), n=2)
    profile += [(R * cos(radians(e)), ZB + (H - ZB) * sin(radians(e))) for e in (10, 20, 30, 40, 50, 60, 70, 80)]
    profile.append((0, H))
    dome.revolve(profile, angles=angles, deform=shape,
                 matfn=lambda i, j: "HatPaint" if (j // 8) % 2 == 0 else "Hat_PropYellow")
    dome.commit(40)

    rim = h.part("rim band", "Hat_PropRed")
    ring = prof((R - 0.02, 0.0), (R + 0.013, 0.0, 0.006), (R + 0.013, 0.046, 0.006), (R - 0.02, 0.046), n=2, closed=True)
    rim.revolve(ring, n=32, closed=True)
    rim.commit(50)

    stem = h.part("stem", "Hat_Steel")
    stem.revolve(prof((0, 0.19), (0.036, 0.19), (0.036, 0.215, 0.004), (0.022, 0.222), (0.011, 0.230, 0.006), (0.011, 0.300), (0, 0.300), n=2), n=12)
    stem.commit(45)

    ball = h.part("ball", "Hat_PropRed")
    ball.sphere((0, 0, 0.303), 0.021, seg=10, rings=6)
    ball.commit(80)

    # the propeller: its own object, built about the hub's centre
    ZH = 0.262
    pr = Hat("propeller")
    hub = pr.part("hub", "Hat_PropYellow")
    hub.revolve(prof((0, -0.016), (0.03, -0.016, 0.005), (0.03, 0.016, 0.005), (0, 0.016), n=1), n=12)
    hub.commit(40)
    us = [0.0, 0.1, 0.25, 0.4, 0.55, 0.7, 0.82, 0.91, 0.97, 1.0]
    chords = [0.032, 0.046, 0.072, 0.090, 0.098, 0.096, 0.084, 0.064, 0.040, 0.016]
    for k, turn in enumerate((0.0, pi)):
        blade = pr.part("blade%d" % k, "Hat_PropRed")
        loops = []
        for u, chord in zip(us, chords):
            s = 0.016 + 0.232 * u
            th = lerp(0.016, 0.008, u)
            pitch = radians(lerp(32.0, 12.0, u))
            loop = []
            for q in range(8):
                y, z = 0.5 * chord * cos(2 * pi * q / 8), 0.5 * th * sin(2 * pi * q / 8)
                loop.append(Vector((s, y * cos(pitch) - z * sin(pitch), y * sin(pitch) + z * cos(pitch))))
            loops.append(loop)
        blade.sweep(loops, xf=Matrix.Rotation(turn, 4, 'Z'))
        blade.commit(50)
    return h, (pr, Vector((0, 0, ZH)))


BUILDERS = [("tophat", build_tophat), ("cowboy", build_cowboy), ("cap", build_cap), ("party", build_party),
            ("crown", build_crown), ("viking", build_viking), ("chef", build_chef), ("wizard", build_wizard),
            ("beanie", build_beanie), ("propeller", build_propeller)]


# ============================================================================================================ checks
def stats(ob):
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    tris = sum(len(f.verts) - 2 for f in bm.faces)
    ngons = sum(1 for f in bm.faces if len(f.verts) > 4)
    open_edges = sum(1 for e in bm.edges if len(e.link_faces) != 2)
    thin = sum(1 for f in bm.faces if f.calc_area() < 1e-9)
    loose = sum(1 for v in bm.verts if not v.link_faces)
    vol = bm.calc_volume(signed=True)
    bm.free()
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    return {"tris": tris, "ngons": ngons, "open": open_edges, "thin": thin, "loose": loose, "volume": vol,
            "lo": (min(xs), min(ys), min(zs)), "hi": (max(xs), max(ys), max(zs)), "uv": len(me.uv_layers),
            "mats": [m.name for m in me.materials]}


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0
    os.makedirs(OUT_DIR, exist_ok=True)
    failed = []
    for hat_id, build in BUILDERS:
        hat, extra = build()
        problems = list(hat.warn)
        over = hat.overlaps()
        root = finish(hat)
        children = []
        if extra:
            child_hat, origin = extra
            problems += child_hat.warn
            over += child_hat.overlaps()
            children.append(finish(child_hat, parent=root, origin=origin))
        shift = ground(root, children)

        total = 0
        lo, hi = Vector((1e9, 1e9, 1e9)), Vector((-1e9, -1e9, -1e9))
        mats = []
        for ob in [root] + children:
            s = stats(ob)
            total += s["tris"]
            off = ob.location if ob.parent else Vector()
            lo = Vector((min(lo[k], s["lo"][k] + off[k]) for k in range(3)))
            hi = Vector((max(hi[k], s["hi"][k] + off[k]) for k in range(3)))
            mats.append("%s: %s" % (ob.name, ", ".join(s["mats"])))
            if s["ngons"] or s["open"] or s["thin"] or s["loose"] or s["volume"] <= 0 or s["uv"] != 1:
                problems.append("%s: ngons %d open %d thin %d loose %d volume %.5f uv %d"
                                % (ob.name, s["ngons"], s["open"], s["thin"], s["loose"], s["volume"], s["uv"]))
        for a, b, area in over:
            problems.append("coplanar %s | %s: %.1f cm2" % (a, b, area * 1e4))
        if total > TRI_LIMIT:
            problems.append("%d triangles" % total)
        if abs(lo.z) > 1e-5:
            problems.append("base at z %.5f" % lo.z)
        size = hi - lo
        print("HAT %-10s size %.3f x %.3f x %.3f  x[%.3f %.3f] y[%.3f %.3f]  tris %4d  ground %+.4f  | %s"
              % (hat_id, size.x, size.y, size.z, lo.x, hi.x, lo.y, hi.y, total, shift, " | ".join(mats)))
        for c in children:
            print("    child %s origin (%.4f, %.4f, %.4f)" % (c.name, c.location.x, c.location.y, c.location.z))
        for p in problems:
            print("    PROBLEM", p)
        if problems:
            failed.append(hat_id)

        out = os.path.join(OUT_DIR, hat_id + ".fbx")
        bpy.ops.object.select_all(action='DESELECT')
        for ob in [root] + children:
            ob.select_set(True)
        bpy.context.view_layer.objects.active = root
        bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                                 apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                                 use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False,
                                 path_mode='STRIP')
        print("    EXPORTED %s %d bytes" % (out, os.path.getsize(out)))

    # side by side in the saved scene (the files above were written with every hat at the origin)
    roots = [o for o in scene.objects if o.parent is None]
    for k, ob in enumerate(roots):
        ob.location = Vector(((k % 5) * 1.1 - 2.2, (k // 5) * 1.3, 0.0))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    print("SAVED", BLEND)
    print("RESULT", "problems in: " + ", ".join(failed) if failed else "all hats clean")


main()
