"""The crash test dummy that drives every car (Resources/Driver/Driver.fbx).

    blender -b --factory-startup --python ArtSource/Driver/gen_driver.py

One mesh object a limb, its origin on the joint it turns about: CarDriver joins them into one skinned mesh and poses it.
Sitting, front toward -Y (Unity +Z after the export), metres, the hips' joint at the origin; the arms point straight ahead.
Two materials: "DriverPaint" takes the player's colour, "Driver" reads its colours off Driver.png, one swatch a face.
"""
import bpy, bmesh, math, os
from math import sin, cos, pi, radians
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(os.path.join(HERE, "..", "..", "Assets", "_Game", "Resources", "Driver"))

# sRGB
SWATCHES = [("suit", (226, 221, 208)), ("skin", (240, 176, 62)), ("black", (34, 36, 44)), ("white", (244, 243, 238)),
            ("glove", (62, 66, 78)), ("shoe", (48, 50, 60)), ("joint", (120, 124, 134)), ("seam", (186, 180, 166))]
INDEX = {n: i for i, (n, _) in enumerate(SWATCHES)}

WAIST = Vector((0, 0.0, 0.05))
SHOULDER = Vector((0.165, 0.0, 0.335))
NECK = Vector((0, -0.005, 0.40))
UPPER, LOWER = 0.27, 0.25
HIP = Vector((0, -0.03, -0.035))
THIGH, SHIN = 0.375, 0.375


class Part:
    def __init__(self, name, at):
        self.name, self.at, self.bm = name, Vector(at), bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def face(self, vs, colour):
        if len(set(vs)) < 3:
            return
        try:
            f = self.bm.faces.new(list(dict.fromkeys(vs)))
        except ValueError:
            return
        self.dye(f, colour)

    def dye(self, f, colour):
        f.smooth = True
        f.material_index = 0 if colour == "paint" else 1
        u = 0.5 if colour == "paint" else (INDEX[colour] + 0.5) / len(SWATCHES)
        for l in f.loops:
            l[self.uv].uv = (u, 0.5)

    def rings(self, rings, colour, caps=(True, True)):
        """rings of points, joined; colour: a name or f(ring, point)"""
        rows = [[self.bm.verts.new(p) for p in r] for r in rings]
        pick = colour if callable(colour) else lambda i, k: colour
        n = len(rows[0])
        for i in range(len(rows) - 1):
            for k in range(n):
                c = pick(i, k)
                if c:
                    self.face([rows[i][k], rows[i][(k + 1) % n], rows[i + 1][(k + 1) % n], rows[i + 1][k]], c)
        for end, row in ((0, rows[0]), (1, rows[-1])):
            if caps[end]:
                self.face(row if end else row[::-1], pick(0 if end == 0 else len(rows) - 2, 0) or "black")
        return rows

    def loft(self, path, colour, n=12, power=2.4):
        """superellipse sections along a path: (centre, half width x, half depth, normal's tilt frame up)"""
        rings = []
        for c, a, b, along in path:
            along = Vector(along).normalized()
            x = Vector((1, 0, 0))
            y = along.cross(x).normalized()
            ring = []
            for k in range(n):
                t = 2 * pi * k / n
                ct, st = cos(t), sin(t)
                ring.append(Vector(c) + x * (math.copysign(abs(ct) ** (2 / power), ct) * a) + y * (math.copysign(abs(st) ** (2 / power), st) * b))
            rings.append(ring)
        return self.rings(rings, colour)

    def limb(self, a, b, ra, rb, colour, n=10, round_a=True, round_b=True):
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        path = []
        for s in ((0.92, 0.38), (0.6, 0.8), (0.0, 1.0)) if round_a else ((0, 1),):
            path.append((a - d * ra * s[0], ra * s[1], ra * s[1], d))
        for s in ((0.0, 1.0), (0.6, 0.8), (0.92, 0.38)) if round_b else ((0, 1),):
            path.append((b + d * rb * s[0], rb * s[1], rb * s[1], d))
        self.loft(path, colour, n, 2.0)

    def ball(self, c, r, colour, n=10, m=6, scale=(1, 1, 1)):
        rings = []
        for i in range(1, m):
            a = pi * i / m
            rings.append([Vector(c) + Vector((cos(2 * pi * k / n) * sin(a) * scale[0], sin(2 * pi * k / n) * sin(a) * scale[1], -cos(a) * scale[2])) * r for k in range(n)])
        self.rings(rings, colour)

    def disc(self, centre, normal, up, r, colours, n=16, puff=0.004):
        """a target: quarters of two colours, a rim round it"""
        normal, up = Vector(normal).normalized(), Vector(up)
        side = up.cross(normal).normalized()
        up = normal.cross(side)
        mid = self.bm.verts.new(Vector(centre) + normal * puff)
        def ring(rad, off):
            return [self.bm.verts.new(Vector(centre) + side * cos(2 * pi * k / n) * rad + up * sin(2 * pi * k / n) * rad + normal * off) for k in range(n)]
        inner, outer, under = ring(r * 0.86, puff), ring(r, puff), ring(r, -0.012)
        for k in range(n):
            j = (k + 1) % n
            self.face([mid, inner[k], inner[j]], colours[(k * 4 // n) % 2])
            self.face([inner[k], outer[k], outer[j], inner[j]], "black")
            self.face([outer[k], under[k], under[j], outer[j]], "black")

    def finish(self, mats):
        bmesh.ops.recalc_face_normals(self.bm, faces=[f for f in self.bm.faces if not f.tag])
        # origin on the joint
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        for m in mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me)
        ob.location = self.at
        bpy.context.scene.collection.objects.link(ob)
        return ob


def hips():
    p = Part("Hips", (0, 0, 0))
    p.loft([((0, 0.0, -0.105), 0.10, 0.07, (0, 0, 1)), ((0, 0.0, -0.09), 0.145, 0.10, (0, 0, 1)), ((0, 0, -0.02), 0.16, 0.112, (0, 0, 1)),
            ((0, 0, 0.05), 0.15, 0.105, (0, 0, 1)), ((0, 0, 0.09), 0.13, 0.09, (0, 0, 1))], "suit", 14, 2.8)
    return p


def legs():
    """both thighs, both shins: one part each, straight ahead like the arms (CarDriver bends them to the car's floor)"""
    up, lo = Part("Thighs", HIP), Part("Shins", HIP + Vector((0, -THIGH, 0)))
    for s in (-1, 1):
        up.limb((s * 0.085, 0, 0), (s * 0.115, -THIGH, 0), 0.078, 0.062, "suit")
        lo.limb((s * 0.115, 0, 0), (s * 0.10, -SHIN + 0.03, 0), 0.060, 0.047, "suit")
        foot = Vector((s * 0.10, -SHIN, 0))
        lo.loft([(foot + Vector((0, 0, -0.055)), 0.035, 0.03, (0, -0.2, 1)), (foot + Vector((0, -0.005, -0.035)), 0.05, 0.043, (0, -0.2, 1)),
                 (foot + Vector((0, -0.02, 0.07)), 0.055, 0.036, (0, -0.2, 1)), (foot + Vector((0, -0.04, 0.13)), 0.035, 0.02, (0, -0.2, 1))], "shoe", 10, 2.6)
    return [up, lo]


def chest():
    p = Part("Chest", WAIST)
    levels = [(-0.03, 0.118, 0.085, 0.0), (0.04, 0.128, 0.095, 0.0), (0.12, 0.145, 0.105, 0.0), (0.21, 0.165, 0.112, 0.0), (0.29, 0.168, 0.105, 0.002),
              (0.34, 0.145, 0.088, 0.004), (0.365, 0.09, 0.065, 0.004), (0.375, 0.055, 0.05, 0.004)]
    p.loft([((0, y, z), a, b, (0, 0, 1)) for z, a, b, y in levels], "suit", 20, 2.6)
    p.limb((0, 0.0, 0.36), (0, 0.0, 0.42), 0.045, 0.045, "joint", 10, False, False)
    # harness in the player's colour, over the shoulders and down to the buckle
    def front(x, z):
        for i in range(len(levels) - 1):
            z0, a0, b0, _ = levels[i]
            z1, a1, b1, _ = levels[i + 1]
            if z0 <= z <= z1:
                t = (z - z0) / (z1 - z0)
                a, b = a0 + (a1 - a0) * t, b0 + (b1 - b0) * t
                return b * max(0.0, 1 - abs(x / a) ** 2.6) ** (1 / 2.6)
        return 0.05
    for s in (-1, 1):
        spine = [(s * (0.045 + 0.05 * t ** 1.4), 0.03 + 0.315 * t) for t in [i / 9 for i in range(10)]]
        rows = []
        for x, z in spine:
            y = -front(x, z)
            rows.append([Vector((x - 0.022, y - 0.009 + 0.004, z)), Vector((x + 0.022, y - 0.009 + 0.004, z)), Vector((x + 0.022, y + 0.012, z)), Vector((x - 0.022, y + 0.012, z))])
        x, z = spine[-1]
        for y, dz in ((-0.045, 0.022), (0.04, 0.024), (0.098, -0.03), (0.108, -0.10)):
            rows.append([Vector((x - 0.022, y, z + dz + 0.006)), Vector((x + 0.022, y, z + dz + 0.006)), Vector((x + 0.022, y, z + dz - 0.02)), Vector((x - 0.022, y, z + dz - 0.02))])
        p.rings(rows, "paint")
    p.disc((0, -front(0, 0.215) - 0.004, 0.215), (0, -1, 0.02), (0, 0, 1), 0.052, ("skin", "black"))
    p.disc((0, -front(0, 0.045) - 0.006, 0.045), (0, -1, 0), (0, 0, 1), 0.026, ("joint", "joint"), 12, 0.006)
    return p


def head():
    p = Part("Head", WAIST + NECK)
    C = Vector((0, -0.012, 0.135))
    RX, RY, RZ = 0.132, 0.148, 0.140
    # helmet: rings of equal x, so the stripe and the side targets fall on its own edges
    xs = [-0.985, -0.95, -0.86, -0.72, -0.56, -0.38, -0.19, 0.19, 0.38, 0.56, 0.72, 0.86, 0.95, 0.985]
    n = 24
    def shell(grow, x, k):
        a = 2 * pi * k / n                      # 0 ahead, quarter up
        r = math.sqrt(max(0, 1 - x * x)) ** 0.92
        q = Vector((x * (RX + grow), -cos(a) * r * (RY + grow), sin(a) * r * (RZ + grow)))
        if q.z < -0.085:                        # flat below, longer behind the neck
            q.z = -0.085 - (q.z + 0.085) * -0.25
        return C + q
    def opened(i, k):
        mid = (xs[i] + xs[i + 1]) / 2
        a = ((k + 0.5) * 360 / n + 180) % 360 - 180
        half = 0.62
        if abs(mid) > half:
            return False
        lo, hi = -62, 27
        if abs(mid) > 0.45:
            lo, hi = -50, 16
        return lo < a < hi
    def colour(i, k):
        if opened(i, k):
            return None
        return "white" if abs((xs[i] + xs[i + 1]) / 2) < 0.1 else "paint"
    outer = p.rings([[shell(0, x, k) for k in range(n)] for x in xs], colour, (True, True))
    inner = [[p.bm.verts.new(shell(-0.02, x * 0.97, k)) for k in range(n)] for x in xs]
    for i in range(len(xs) - 1):
        for k in range(n):
            if not opened(i, k):
                continue
            j = (k + 1) % n
            for a, b, near in (((i, k), (i, j), (i - 1, k)), ((i + 1, j), (i + 1, k), (i + 1, k)), ((i, k), (i + 1, k), (i, (k - 1) % n)), ((i + 1, j), (i, j), (i, j))):
                if not opened(*near):
                    p.face([outer[a[0]][a[1]], outer[b[0]][b[1]], inner[b[0]][b[1]], inner[a[0]][a[1]]], "black")
    for i in range(len(xs)):
        for v in inner[i]:
            if not v.link_faces:
                p.bm.verts.remove(v)
    # peak over the brow
    rows = []
    for t in [i / 6 * 2 - 1 for i in range(7)]:
        x = t * 0.098
        y0 = -0.128 + 0.045 * t * t
        z0 = 0.196 - 0.012 * t * t
        out = 0.062 * (1 - 0.35 * t * t)
        rows.append([Vector((x, y0 + 0.02, z0 + 0.012)), Vector((x, y0 - out, z0 + 0.006)), Vector((x, y0 - out, z0 - 0.004)), Vector((x, y0 + 0.02, z0 - 0.004))])
    p.rings(rows, "black")
    # targets on the sides
    for s in (-1, 1):
        p.disc(C + Vector((s * (RX * 0.985 + 0.003), 0.012, 0.008)), (s, 0, 0.0), (0, 0, 1), 0.050, ("skin", "black"), 16, 0.004)
    # the dummy's face
    F = Vector((0, -0.018, 0.118))
    p.ball(F, 1.0, "skin", 16, 9, (0.112, 0.122, 0.118))
    def on_face(x, z, lift):
        q = 1 - (x / 0.112) ** 2 - (z / 0.118) ** 2
        return F + Vector((x, -0.122 * math.sqrt(max(0, q)) - lift, z))
    def patch(cx, cz, w, h, colour, lift, n=14):
        ring = [p.bm.verts.new(on_face(cx + cos(2 * pi * k / n) * w, cz + sin(2 * pi * k / n) * h, lift)) for k in range(n)]
        rim = [p.bm.verts.new(on_face(cx + cos(2 * pi * k / n) * w * 1.02, cz + sin(2 * pi * k / n) * h * 1.02, -0.003)) for k in range(n)]
        mid = p.bm.verts.new(on_face(cx, cz, lift + 0.003))
        for k in range(n):
            j = (k + 1) % n
            p.face([mid, ring[k], ring[j]], colour)
            p.face([ring[k], rim[k], rim[j], ring[j]], colour)
    for s in (-1, 1):
        patch(s * 0.040, 0.012, 0.025, 0.032, "white", 0.004)
        patch(s * 0.036, 0.008, 0.012, 0.017, "black", 0.009, 10)
    # mouth: the flat slot of a dummy
    rows = [[on_face(x, -0.052 + 0.006 * (x / 0.034) ** 2 + dz, l) for dz, l in ((0.005, 0.004), (-0.005, 0.004), (-0.005, -0.004), (0.005, -0.004))] for x in (-0.034, -0.02, 0, 0.02, 0.034)]
    p.rings(rows, "black")
    p.ball(F + Vector((0, -0.124, -0.018)), 0.013, "skin", 8, 5)
    return p


def arm(side):
    s = 1 if side == "L" else -1            # it faces -Y: its left is +X
    up = Part("ArmUpper_" + side, WAIST + Vector((s * SHOULDER.x, SHOULDER.y, SHOULDER.z - 0.03)))
    up.ball((0, 0, 0), 0.062, "suit", 12, 8)
    up.limb((0, 0, 0), (0, -UPPER + 0.03, 0), 0.055, 0.044, "suit", 10, False, True)
    up.ball((0, -UPPER, 0), 0.043, "joint", 10, 6)
    lo = Part("ArmLower_" + side, up.at + Vector((0, -UPPER, 0)))
    lo.limb((0, -0.03, 0), (0, -LOWER + 0.075, 0), 0.045, 0.038, "suit", 10, False, False)
    lo.limb((0, -LOWER + 0.09, 0), (0, -LOWER + 0.05, 0), 0.047, 0.047, "paint", 10, False, False)
    # fist round the rim
    lo.loft([((0, -LOWER + 0.055, 0), 0.030, 0.030, (0, -1, 0)), ((0, -LOWER + 0.04, 0), 0.043, 0.040, (0, -1, 0)), ((0, -LOWER, 0), 0.048, 0.047, (0, -1, 0)),
             ((0, -LOWER - 0.03, 0), 0.042, 0.040, (0, -1, 0)), ((0, -LOWER - 0.045, 0), 0.024, 0.022, (0, -1, 0))], "glove", 10, 2.8)
    lo.limb((-s * 0.040, -LOWER + 0.01, 0.018), (-s * 0.034, -LOWER - 0.035, 0.03), 0.016, 0.014, "glove", 8)
    return [up, lo]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats = []
    for name, rgb in (("DriverPaint", (0.8, 0.8, 0.8, 1)), ("Driver", (0.7, 0.6, 0.4, 1))):
        m = bpy.data.materials.new(name)
        m.diffuse_color = rgb
        mats.append(m)
    # palette
    os.makedirs(OUT, exist_ok=True)
    w, h = len(SWATCHES) * 4, 4
    img = bpy.data.images.new("Driver", w, h, alpha=False)
    px = []
    for _ in range(h):
        for x in range(w):
            px += [c / 255 for c in SWATCHES[x // 4][1]] + [1.0]
    img.pixels = px
    img.filepath_raw = os.path.join(OUT, "Driver.png")
    img.file_format = "PNG"
    img.save()
    m = mats[1]
    m.use_nodes = True
    t = m.node_tree.nodes.new("ShaderNodeTexImage")
    t.image, t.interpolation = img, "Closest"
    b = next(x for x in m.node_tree.nodes if x.type == "BSDF_PRINCIPLED")
    m.node_tree.links.new(t.outputs[0], b.inputs["Base Color"])
    mats[0].use_nodes = True
    next(x for x in mats[0].node_tree.nodes if x.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.75, 0.03, 0.03, 1)

    parts = [hips(), *legs(), chest(), head(), *arm("L"), *arm("R")]
    obs = [p.finish(mats) for p in parts]
    tris = sum(sum(len(f.vertices) - 2 for f in o.data.polygons) for o in obs)
    print("DRIVER", tris, "tris", {o.name: tuple(round(v, 3) for v in o.location) for o in obs})
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "driver.blend"))
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Driver.fbx"), object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, mesh_smooth_type="FACE",
                             use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
main()
