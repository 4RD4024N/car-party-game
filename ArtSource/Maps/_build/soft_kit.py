# -*- coding: utf-8 -*-
# soft_kit.py - rounded, smooth-shaded parts for the party arenas (NumberHiveModels.py, SpleefKitchenModels.py).
# First UV: the palette cell of the colour. Second UV: x = what it is made of (the arena's shader reads it), y = light reaching it (1 open, 0 deep inside).
# Blender (x, y, z) is Unity (x, z, height); fronts build towards +Y (Unity local +Z). Sizes are metres in the game.
import bpy, bmesh, math, os, sys, json
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A
OUT = os.environ.get("SOFT_OUT", F.OUT_FBX)
TAU = 2 * math.pi


def ease(a, b, t):
    t = max(0.0, min(1.0, (t - a) / (b - a)))
    return t * t * (3 - 2 * t)


class Soft:
    def __init__(self):
        self.v, self.f = [], []
        self.m = Matrix.Identity(4)
        self.lay = None          # (point) -> first UV, for a part with maps of its own instead of palette cells
        self.sharp = 38.0        # edges harder than this stay hard (degrees)

    def at(self, x=0, y=0, z=0, rz=0, rx=0, ry=0, s=1.0):
        """Everything added next sits here (degrees); at() alone resets it."""
        self.m = (Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(rz), 4, "Z") @ Matrix.Rotation(math.radians(rx), 4, "X")
                  @ Matrix.Rotation(math.radians(ry), 4, "Y") @ Matrix.Scale(s, 4))
        return self

    def add(self, verts, faces, col, kind=0.0, light=1.0):
        """light: one number, or one for each vertex; col: one colour, or one for each face"""
        n = len(self.v)
        self.v += [self.m @ Vector(p) for p in verts]
        for i, f in enumerate(faces):
            self.f.append(([n + k for k in f], col[i] if isinstance(col, list) else col, kind[i] if isinstance(kind, list) else kind,
                           [light[k] for k in f] if isinstance(light, list) else [light] * len(f)))

    def grid(self, rows, col, kind=0.0, light=None, wrap=True, flip=False, cap0=False, cap1=False):
        """Rows of points; with rows going up and points going round against the clock, faces look outward. col/kind/light may be one for each row."""
        n, verts, faces, cols, kinds, lit = len(rows[0]), [], [], [], [], []
        for r, row in enumerate(rows):
            verts += row
            lit += [light[r] if isinstance(light, list) else (1.0 if light is None else light)] * n
        pick = lambda what, r: what[min(r, len(what) - 1)] if isinstance(what, list) else what
        for r in range(len(rows) - 1):
            for i in range(n if wrap else n - 1):
                j = (i + 1) % n
                f = [r * n + i, r * n + j, (r + 1) * n + j, (r + 1) * n + i]
                faces.append(f[::-1] if flip else f)
                cols.append(pick(col, r))
                kinds.append(pick(kind, r))
        for on, r, turn in ((cap0, 0, True), (cap1, len(rows) - 1, False)):
            if on:
                f = [r * n + i for i in range(n)]
                faces.append(f[::-1] if turn != flip else f)
                cols.append(pick(col, max(0, r - 1)))
                kinds.append(pick(kind, max(0, r - 1)))
        self.add(verts, faces, cols, kinds, lit)

    def lathe(self, prof, n, col, kind=0.0, light=None, bump=None, flip=False):
        """prof: (radius, height) from the foot up the outside; radius 0 closes it. bump(angle, k) scales the radius."""
        rows = []
        for k, (r, z) in enumerate(prof):
            r = max(r, 1e-4)
            rows.append([(math.cos(TAU * i / n) * r * (bump(TAU * i / n, k) if bump else 1), math.sin(TAU * i / n) * r * (bump(TAU * i / n, k) if bump else 1), z)
                         for i in range(n)])
        self.grid(rows, col, kind, light, flip=flip)

    def ball(self, c, r, col, n=12, m=8, kind=0.0, light=1.0):
        rx, ry, rz = r if isinstance(r, tuple) else (r, r, r)
        rows = [[(c[0] + rx * math.cos(TAU * i / n) * math.sin(math.pi * k / m), c[1] + ry * math.sin(TAU * i / n) * math.sin(math.pi * k / m),
                  c[2] - rz * math.cos(math.pi * k / m)) for i in range(n)] for k in range(m + 1)]
        self.grid(rows, col, kind, light)

    def tube(self, path, r, col, n=8, kind=0.0, light=None, closed=False):
        """r: a number, or one for each point"""
        P = [Vector(p) for p in path]
        rows, side = [], None
        for k, p in enumerate(P):
            if closed:
                t = P[(k + 1) % len(P)] - P[k - 1]
            else:
                t = P[min(k + 1, len(P) - 1)] - P[max(k - 1, 0)]
            t.normalize()
            if side is None:
                side = t.cross(Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0)))
            side = (side - t * side.dot(t)).normalized()
            up = t.cross(side)
            q = r[k] if isinstance(r, list) else r
            rows.append([tuple(p + (side * math.cos(TAU * i / n) + up * math.sin(TAU * i / n)) * q) for i in range(n)])
        if closed:
            rows.append(rows[0])
        self.grid(rows, col, kind, light, cap0=not closed, cap1=not closed)

    def block(self, c, size, round_, col, kind=0.0, segs=3, light=1.0):
        """A box with rounded edges; c is its middle."""
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:
            v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=min(round_, min(size) * 0.499), segments=segs, profile=0.5, affect="EDGES")
        bm.verts.index_update()
        self.add([tuple(v.co + Vector(c)) for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces], col, kind, light)
        bm.free()

    def build(self, name):
        me = bpy.data.meshes.new(name)
        bm = bmesh.new()
        uv, uv2 = bm.loops.layers.uv.new("UVMap"), bm.loops.layers.uv.new("Made")
        vs = [bm.verts.new(p) for p in self.v]
        for ids, col, kind, light in self.f:
            seen, keep = set(), []
            for k, i in enumerate(ids):
                key = tuple(round(x, 4) for x in self.v[i])
                if key not in seen:
                    seen.add(key)
                    keep.append((i, light[k]))
            if len(keep) < 3:
                continue
            try:
                f = bm.faces.new([vs[i] for i, _ in keep])
            except ValueError:
                continue
            cx, cy = A.cell_of(col)
            for loop, (_, lit) in zip(f.loops, keep):
                loop[uv].uv = self.lay(loop.vert.co) if self.lay else ((cx + 0.5) / 16.0, (cy + 0.5) / 16.0)
                loop[uv2].uv = (kind, lit)
            f.smooth = True
        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.0005)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
        bm.normal_update()
        for e in bm.edges:
            if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(self.sharp):
                e.smooth = False
        bm.to_mesh(me)
        bm.free()
        me.materials.append(A.get_material())
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        mod = ob.modifiers.new("Normals", "WEIGHTED_NORMAL")
        mod.keep_sharp = True
        return ob


def make(parts, report):
    """parts: (key, function filling a Soft); writes the FBX files and the report"""
    A.new_scene()
    rep = []
    for key, fn in parts:
        s = Soft()
        fn(s)
        ob = s.build(key)
        me = ob.data
        lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
        hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, key + ".fbx"), use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                                 apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                                 use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
        rep.append({"key": key, "min": [round(x, 3) for x in lo], "max": [round(x, 3) for x in hi], "tris": sum(len(p.vertices) - 2 for p in me.polygons)})
    with open(os.path.join(HERE, report), "w", encoding="utf-8") as f:
        json.dump({"parts": rep}, f, indent=1)
    for r in rep:
        print("PART", r["key"], r["tris"], [round(b - a, 1) for a, b in zip(r["min"], r["max"])])
