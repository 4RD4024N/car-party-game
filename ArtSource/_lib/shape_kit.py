"""Bevelled boxes, lathes, tubes and plates joined into named parts: what the prize wheel and the podium are made with (run inside Blender).

Metres, z up; seen from the front one looks along +y, x to the right. An outline that is turned should be closed: its outside is found by itself.
"""
import bpy, bmesh, math, random
from mathutils import Vector as V, Matrix as M

PREFIX, PAINT, GLOWS = "", {}, ()


def setup(prefix, paint, glows=()):
    """an empty file and the paints: name -> colour, metallic, roughness"""
    global PREFIX, PAINT, GLOWS
    PREFIX, PAINT, GLOWS = prefix, paint, glows
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)


def mat(name):
    m = bpy.data.materials.get(PREFIX + name)
    if not m:
        m = bpy.data.materials.new(PREFIX + name); m.use_nodes = True
        c, metal, rough = PAINT[name]; b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
        if name in GLOWS: b.inputs["Emission Color"].default_value = (*c, 1); b.inputs["Emission Strength"].default_value = 3
    return m


class Part:
    """Pieces joined into one object of this name, its origin at `pivot`."""
    def __init__(self, name, pivot=(0, 0, 0)): self.name, self.pivot, self.obs = name, V(pivot), []

    def take(self, bm, paint, bevel=0, seg=2, angle=35):
        me = bpy.data.meshes.new(self.name); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
        ob = bpy.data.objects.new(self.name, me); bpy.context.collection.objects.link(ob); me.materials.append(mat(paint))
        bpy.ops.object.select_all(action="DESELECT"); bpy.context.view_layer.objects.active = ob; ob.select_set(True)
        if bevel:
            b = ob.modifiers.new("b", "BEVEL"); b.width = bevel; b.segments = seg; b.limit_method = "ANGLE"; b.angle_limit = math.radians(40)
            bpy.ops.object.modifier_apply(modifier="b")
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))
        self.obs.append(ob); return ob

    def box(self, lo, hi, paint, bevel=.03, turn=None, seg=2):
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
        for v in bm.verts: v.co = V([(a + b) / 2 + c * (b - a) for a, b, c in zip(lo, hi, v.co)])
        if turn: bmesh.ops.transform(bm, matrix=turn, verts=bm.verts)
        return self.take(bm, paint, bevel, seg)

    def beam(self, a, b, w, d, paint, bevel=.035, up=(0, 1, 0)):
        """a box section w x d from a to b"""
        a, b = V(a), V(b); z = (b - a).normalized(); x = V(up).cross(z).normalized(); y = z.cross(x)
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
        for v in bm.verts: v.co = a + z * ((v.co.z + .5) * (b - a).length) + x * v.co.x * w + y * v.co.y * d
        return self.take(bm, paint, bevel)

    def plate(self, pts, y0, y1, paint, bevel=.02):
        """an outline in x, z between two depths"""
        bm = bmesh.new(); f = [bm.verts.new((x, y0, z)) for x, z in pts]; b = [bm.verts.new((x, y1, z)) for x, z in pts]
        bm.faces.new(f); bm.faces.new(b[::-1]); n = len(pts)
        for i in range(n): bm.faces.new((f[i], b[i], b[(i + 1) % n], f[(i + 1) % n]))
        ob = self.take(bm, paint, bevel); return ob

    def lathe(self, prof, paint, sides=64, at=(0, 0, 0), axis="y", angle=35, arcs=None):
        """profile (radius, along) turned about y (or z, x); arcs: only these spans, in degrees"""
        bm = bmesh.new()
        def P(r, h, a):
            u, w = math.sin(a) * r, math.cos(a) * r
            return V(at) + (V((u, h, w)) if axis == "y" else V((u, w, h)) if axis == "z" else V((h, u, w)))
        for lo, hi in arcs or [(0, 360)]:
            n = max(1, round(sides * (hi - lo) / 360)); full = hi - lo >= 360
            rows = [[bm.verts.new(P(r, h, math.radians(lo + (hi - lo) * i / n))) for r, h in prof] for i in range(n if full else n + 1)]
            for i in range(n):
                p, q = rows[i], rows[(i + 1) % len(rows)]
                for k in range(len(prof) - 1): bm.faces.new((p[k], p[k + 1], q[k + 1], q[k]))
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        return self.take(bm, paint, angle=angle)

    def tube(self, pts, r, paint, sides=12, caps=True):
        bm = bmesh.new(); pts = [V(p) for p in pts]; last = None; x = None
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            x = (x - d * x.dot(d)).normalized() if x else d.orthogonal().normalized(); y = d.cross(x)
            ring = [bm.verts.new(p + (x * math.cos(t) + y * math.sin(t)) * r) for t in (2 * math.pi * k / sides for k in range(sides))]
            if last:
                for k in range(sides): bm.faces.new((last[k], last[(k + 1) % sides], ring[(k + 1) % sides], ring[k]))
            elif caps: bm.faces.new(ring)
            last = ring
        if caps: bm.faces.new(last)
        return self.take(bm, paint, angle=50)

    def bolt(self, at, r, paint="Steel", h=.05, axis="y", way=-1):
        """hex head on a washer; the face it sits on looks `way` along the axis"""
        self.lathe([(0, 0), (r * 1.45, 0), (r * 1.45, way * h * .3), (0, way * h * .3)], paint, 10, at, axis)
        self.lathe([(r, way * h * .3), (r, way * h * 1.1), (r * .85, way * h * 1.3), (0, way * h * 1.3)], paint, 6, at, axis, angle=20)

    def done(self):
        bpy.ops.object.select_all(action="DESELECT")
        for o in self.obs: o.select_set(True)
        bpy.context.view_layer.objects.active = self.obs[0]; bpy.ops.object.join(); o = bpy.context.object
        o.name = o.data.name = self.name; o.data.transform(M.Translation(-self.pivot))
        return o


def arc(cx, cy, r, a0, a1, n): return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]
def bend(pts, r=.5, n=7):
    """a line of points with its corners rounded"""
    pts = [V(p) for p in pts]; out = [pts[0]]
    for a, b, c in zip(pts, pts[1:], pts[2:]):
        p, q = b + (a - b).normalized() * r, b + (c - b).normalized() * r
        out += [p.lerp(b, t).lerp(b.lerp(q, t), t) for t in (i / n for i in range(n + 1))]
    return out + [pts[-1]]


def skin(p, faces, angle=1):
    """faces: (corners, paint, a point it looks away from or a direction it looks in)"""
    bm = bmesh.new(); names = sorted({f[1] for f in faces}); me = bpy.data.meshes.new(p.name)
    for n in names: me.materials.append(mat(n))
    for pts, paint, look in faces:
        f = bm.faces.new([bm.verts.new(q) for q in pts]); f.normal_update(); f.material_index = names.index(paint)
        d = f.calc_center_median() - look[1] if isinstance(look, tuple) else look
        if f.normal.dot(d) < 0: f.normal_flip()
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new(p.name, me); bpy.context.collection.objects.link(ob)
    bpy.ops.object.select_all(action="DESELECT"); bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle)); p.obs.append(ob); return ob


UP, FRONT = V((0, 0, 1)), V((0, -1, 0))
def flat(p, rects, z, paint): skin(p, [([V((a, c, z)), V((b, c, z)), V((b, d, z)), V((a, d, z))], paint, UP) for a, b, c, d in rects])


def drawn(p, prof, y0, y1, paint, angle=30):
    """a closed outline in x, z drawn along y"""
    bm = bmesh.new(); a = [bm.verts.new((x, y0, z)) for x, z in prof]; b = [bm.verts.new((x, y1, z)) for x, z in prof]; n = len(prof)
    for k in range(n): bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    bm.faces.new(a); bm.faces.new(b[::-1]); return p.take(bm, paint, angle=angle)


def along(me):
    """UV0 in metres for the detail maps with a direction (CarParty/Map Painted, _DetailUV): v runs along every piece, u across it, each piece from its own place on the map"""
    import numpy as np
    nv, ne, nl, nf = len(me.vertices), len(me.edges), len(me.loops), len(me.polygons)
    co = np.empty(nv * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    ev = np.empty(ne * 2, int); me.edges.foreach_get("vertices", ev); ev = ev.reshape(-1, 2)
    lv, le = np.empty(nl, int), np.empty(nl, int); me.loops.foreach_get("vertex_index", lv); me.loops.foreach_get("edge_index", le)
    fn = np.empty(nf * 3); me.polygons.foreach_get("normal", fn); fn = fn.reshape(-1, 3)
    fa, fm, total = np.empty(nf), np.empty(nf, int), np.empty(nf, int)
    me.polygons.foreach_get("area", fa); me.polygons.foreach_get("material_index", fm); me.polygons.foreach_get("loop_total", total)
    lf = np.repeat(np.arange(nf), total)
    # a piece: faces of one paint that hang together by their edges
    top = list(range(nf)); first = {}
    def root(i):
        while top[i] != i: top[i] = top[top[i]]; i = top[i]
        return i
    for f, e in zip(lf.tolist(), le.tolist()):
        k = (e, fm[f])
        if k in first: top[root(f)] = root(first[k])
        else: first[k] = f
    pieces = {}
    for f in range(nf): pieces.setdefault(root(f), []).append(f)
    order = np.argsort(lf, kind="stable"); start = np.concatenate(([0], np.cumsum(total)))
    uv = np.zeros((nl, 2)); place = random.Random(4099)
    for faces in pieces.values():
        faces = np.array(faces); ls = np.concatenate([order[start[f]:start[f + 1]] for f in faces]); es = np.unique(le[ls])
        d = co[ev[es, 1]] - co[ev[es, 0]]; size = np.linalg.norm(d, axis=1); d = d[size > 1e-6] / size[size > 1e-6, None]; size = size[size > 1e-6]
        off = V((place.uniform(0, 7), place.uniform(0, 7)))
        if not len(d): continue
        # the way most of its edges run
        d[(d @ (1, .31, .17)) < 0] *= -1; key, back = np.unique(np.round(d, 2), axis=0, return_inverse=True); a = key[np.argmax(np.bincount(back.ravel(), size))]; a = a / np.linalg.norm(a)
        n = fn[faces]; side = np.abs(n @ a) < .8
        b = n[np.argmax(fa[faces] * side)] if side.any() else np.array(V(a).orthogonal()); b = b - a * (b @ a); b /= np.linalg.norm(b); c = np.cross(a, b)
        p = co[lv[ls]]; end = np.abs(fn[lf[ls]] @ a) >= .8; pa, pb, pc = p @ a, p @ b, p @ c
        # across is both ways at once: no seam where a face turns the corner
        uv[ls, 0] = np.where(end, pb, pb + pc) + off.x; uv[ls, 1] = np.where(end, pc, pa) + off.y
    me.uv_layers.new(name="Along").data.foreach_set("uv", uv.ravel())


def export(names, out):
    for me in {bpy.data.objects[n].data for n in names}:
        if not me.uv_layers: along(me)
    bpy.ops.object.select_all(action="DESELECT")
    for n in names: bpy.data.objects[n].select_set(True)
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, mesh_smooth_type="OFF", use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, colors_type="LINEAR")
