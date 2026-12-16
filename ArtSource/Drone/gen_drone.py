"""The chaos drone an eliminated player flies (Resources/Models/ChaosDrone.fbx), modelled procedurally.

    blender -b --factory-startup --python ArtSource/Drone/gen_drone.py

Builds the drone with bmesh, saves ArtSource/Drone/drone.blend and exports the FBX (same export settings as the hats).

Model: the mesh "ChaosDrone" (body, arms, motors, ducts, skids, camera, lights) with its origin at the body's middle,
and four child meshes "Rotor_FL/FR/RL/RR", each with its origin on its hub and spinning about Z here (Y in Unity).
Z up, front toward -Y (Unity +Z), metres; the game scales it (ChaosDrone.DroneScale).
Every part is a closed shell with outward normals; parts cut into each other, never coplanar.
"DronePaint" is the material the game tints with the player's colour: top shell and the four ducts, so the colour
reads from the drone's own camera above and from the cars below. No lettering.
"""
import bpy, bmesh, math, os
from math import sin, cos, pi, radians
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Game", "Resources", "Models", "ChaosDrone.fbx")
BLEND = os.path.join(HERE, "drone.blend")
TRI_LIMIT = 3000
SHARP = radians(50.0)

def srgb(hex_):
    def ch(v):
        v /= 255.0
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    return tuple(ch(int(hex_[i:i + 2], 16)) for i in (0, 2, 4))

# name: (rgb linear, roughness, emission strength). Unity reads smoothness as 1 - roughness; nothing is black
PALETTE = {
    "DronePaint":       ((1.0, 1.0, 1.0), 0.60, 0.0),   # the player's colour in the game
    "Drone_Dark":       (srgb("222938"), 0.65, 0.0),    # hull, arms, skids
    "Drone_Grey":       (srgb("8D95A3"), 0.60, 0.0),    # motors, camera ball, top puck
    "Drone_Prop":       (srgb("E2E6EC"), 0.60, 0.0),
    "Drone_Lens":       (srgb("101A2E"), 0.30, 0.0),
    "Drone_LightGreen": (srgb("2BFF6A"), 0.50, 2.5),    # front
    "Drone_LightRed":   (srgb("FF2E2E"), 0.50, 2.5),    # rear
}

# plan, metres
BODY_A, BODY_B, BODY_P = 0.36, 0.46, 2.6     # squircle half width, half length, exponent
MOTOR = 0.78                                 # motor centres at (+-MOTOR, +-MOTOR)
DUCT_IN, PROP_R = 0.462, 0.43
ROTOR_Z = 0.045                              # hub origin above the body's middle

def get_mat(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    rgb, rough, glow = PALETTE[name]
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
    b.inputs["Metallic"].default_value = 0.0
    b.inputs["Roughness"].default_value = rough
    b.inputs["Alpha"].default_value = 1.0
    if glow > 0.0:
        b.inputs["Emission Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
        b.inputs["Emission Strength"].default_value = glow
    m.diffuse_color = (rgb[0], rgb[1], rgb[2], 1.0)
    m.metallic = 0.0
    m.roughness = rough
    return m

class Shape:
    """One mesh in the making: closed parts added one by one."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.slots = []

    def slot(self, mat):
        if mat not in self.slots:
            self.slots.append(mat)
        return self.slots.index(mat)

    def _face(self, verts, mi):
        f = self.bm.faces.new(verts)
        f.material_index = mi
        f.smooth = True

    def loft(self, rings, mat, xf=None, loop=False, tip=None):
        """Rings of equal length joined by quads. Open ends are capped, the last one with a fan to tip if given;
        loop joins the last ring to the first."""
        mi = self.slot(mat)
        xf = xf or Matrix.Identity(4)
        vr = [[self.bm.verts.new(xf @ Vector(p)) for p in ring] for ring in rings]
        n = len(vr[0])
        pairs = list(zip(vr[:-1], vr[1:])) + ([(vr[-1], vr[0])] if loop else [])
        for a, b in pairs:
            for j in range(n):
                k = (j + 1) % n
                self._face([a[j], a[k], b[k], b[j]], mi)
        if not loop:
            self._face(list(reversed(vr[0])), mi)
            if tip is None:
                self._face(vr[-1], mi)
            else:
                top = self.bm.verts.new(xf @ Vector(tip))
                for j in range(n):
                    self._face([vr[-1][j], vr[-1][(j + 1) % n], top], mi)

    def lathe(self, profile, n, mat, xf=None):
        """(r, z) profile turned about Z, bottom to top. r = 0 at an end makes a point, otherwise the end is capped."""
        mi = self.slot(mat)
        xf = xf or Matrix.Identity(4)
        rows = []
        for r, z in profile:
            if r < 1e-6:
                rows.append([self.bm.verts.new(xf @ Vector((0.0, 0.0, z)))])
            else:
                rows.append([self.bm.verts.new(xf @ Vector((r * cos(2 * pi * k / n), r * sin(2 * pi * k / n), z)))
                             for k in range(n)])
        for a, b in zip(rows[:-1], rows[1:]):
            for j in range(n):
                k = (j + 1) % n
                if len(a) == 1:
                    self._face([a[0], b[k], b[j]], mi)
                elif len(b) == 1:
                    self._face([a[j], a[k], b[0]], mi)
                else:
                    self._face([a[j], a[k], b[k], b[j]], mi)
        if len(rows[0]) > 1:
            self._face(list(reversed(rows[0])), mi)
        if len(rows[-1]) > 1:
            self._face(rows[-1], mi)

    def ring(self, profile, n, mat, xf=None):
        """A closed (r, z) profile turned about Z: a duct."""
        circle = [[(r * cos(2 * pi * k / n), r * sin(2 * pi * k / n), z) for k in range(n)] for r, z in profile]
        self.loft(circle, mat, xf, loop=True)

def squircle(n, a, b, p, z):
    out = []
    for k in range(n):
        c, s = cos(2 * pi * k / n), sin(2 * pi * k / n)
        out.append((a * math.copysign(abs(c) ** (2.0 / p), c), b * math.copysign(abs(s) ** (2.0 / p), s), z))
    return out

def section(w, h, c):
    """A w x h (half sizes) rectangle with its corners cut by c, counter-clockwise in (u, v)."""
    if c <= 0.0:
        return [(w, -h), (w, h), (-w, h), (-w, -h)]
    return [(w, -h + c), (w, h - c), (w - c, h), (-w + c, h), (-w, h - c), (-w, -h + c), (-w + c, -h), (w - c, -h)]

def beam(shape, stations, mat, up=Vector((0, 0, 1))):
    """A bar through the stations [(point, half width, half height, corner cut)], its sections upright."""
    pts = [Vector(s[0]) for s in stations]
    rings = []
    for i, (p, w, h, c) in enumerate(stations):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        side = up.cross(d).normalized()
        rings.append([tuple(pts[i] + side * u + up * v) for u, v in section(w, h, c)])
    shape.loft(rings, mat)

def build_body():
    s = Shape("ChaosDrone")
    A, B, P = BODY_A, BODY_B, BODY_P

    # top shell: the player's colour
    s.loft([squircle(24, A * k, B * k, P, z) for k, z in
            ((1.0, 0.0), (1.0, 0.06), (0.94, 0.125), (0.78, 0.175), (0.48, 0.205))], "DronePaint", tip=(0.0, 0.0, 0.214))
    # hull under it, a little smaller so the shell reads as a lid
    s.loft([squircle(24, A * k, B * k, P, z) for k, z in
            ((0.68, -0.13), (0.88, -0.09), (0.95, -0.03), (0.95, 0.02))], "Drone_Dark")
    # antenna puck
    s.lathe([(0.085, 0.198), (0.085, 0.226), (0.06, 0.243)], 12, "Drone_Grey")

    # light bars in the shell's nose and tail
    for y, mat in ((-0.452, "Drone_LightGreen"), (0.452, "Drone_LightRed")):
        beam(s, [((-0.13, y, 0.032), 0.024, 0.02, 0.008), ((0.13, y, 0.032), 0.024, 0.02, 0.008)], mat,
             up=Vector((0, 0, 1)))

    for sx in (-1, 1):
        for sy in (-1, 1):
            m = Vector((sx * MOTOR, sy * MOTOR, 0.0))
            out = Vector((sx, sy, 0.0)).normalized()
            at = Matrix.Translation(m)
            # arm from inside the body to the motor
            beam(s, [(out * 0.22 + Vector((0, 0, -0.025)), 0.085, 0.052, 0.022),
                     (m - out * 0.03 + Vector((0, 0, -0.02)), 0.058, 0.04, 0.017)], "Drone_Dark")
            s.lathe([(0.10, -0.08), (0.11, 0.03), (0.085, 0.056)], 12, "Drone_Grey", at)
            # light under the motor, for the cars below
            s.lathe([(0.075, -0.122), (0.098, -0.074)], 10, "Drone_LightGreen" if sy < 0 else "Drone_LightRed", at)
            # duct round the propeller, the player's colour again
            s.ring([(DUCT_IN, -0.05), (0.500, -0.05), (0.524, 0.105), (0.468, 0.105)], 24, "DronePaint",
                   at @ Matrix.Rotation(radians(7.5), 4, 'Z'))
            # two struts hold the duct with the arm
            back = math.atan2(-sy, -sx)
            for turn in (radians(120.0), radians(-120.0)):
                d = Vector((cos(back + turn), sin(back + turn), 0.0))
                beam(s, [(m + d * 0.08 + Vector((0, 0, -0.022)), 0.03, 0.02, 0.0),
                         (m + d * 0.485 + Vector((0, 0, -0.022)), 0.03, 0.02, 0.0)], "Drone_Dark")

    # landing skids
    for sx in (-1, 1):
        x = sx * 0.21
        beam(s, [((x, -0.36, -0.2), 0.03, 0.022, 0.0), ((x, -0.27, -0.238), 0.03, 0.022, 0.0),
                 ((x, 0.27, -0.238), 0.03, 0.022, 0.0), ((x, 0.36, -0.2), 0.03, 0.022, 0.0)], "Drone_Dark")
        for y in (-0.17, 0.17):
            beam(s, [((sx * 0.13, y, -0.085), 0.028, 0.022, 0.0), ((x, y, -0.243), 0.022, 0.018, 0.0)], "Drone_Dark",
                 up=Vector((0, 1, 0)))

    # camera ball under the nose, lens forward and a little down
    c = Vector((0.0, -0.2, -0.165))
    R = 0.088
    s.lathe([(0.0, -R)] + [(R * sin(pi * k / 5), -R * cos(pi * k / 5)) for k in range(1, 5)] + [(0.0, R)], 10,
            "Drone_Grey", Matrix.Translation(c))
    aim = Matrix.Translation(c) @ Matrix.Rotation(radians(90.0 + 25.0), 4, 'X')
    s.lathe([(0.058, 0.05), (0.058, 0.098), (0.04, 0.108)], 10, "Drone_Lens", aim)
    return s

def build_rotor(name):
    """Two chunky blades and a hub, about its own origin."""
    s = Shape(name)
    s.lathe([(0.052, 0.0), (0.045, 0.04), (0.02, 0.056)], 8, "Drone_Prop")
    for side in (1, -1):
        rings = []
        for r, chord, pitch in ((0.02, 0.07, 20.0), (0.2, 0.125, 11.0), (PROP_R, 0.075, 5.0)):
            ca, sa = cos(radians(pitch)), sin(radians(pitch))
            ring = []
            for u, v in section(chord * 0.5, 0.008, 0.0):
                # u along the chord, v through the blade; pitched about the blade's length
                y, z = u * ca - v * sa, u * sa + v * ca
                ring.append((side * r, side * y, 0.034 + z))
            rings.append(ring)
        s.loft(rings, "Drone_Prop")
    return s

def finish(shape, parent=None, origin=None):
    """The bmesh as an object: outward normals, sharp edges by angle, n-gons split, UVs, weighted normals."""
    bm = shape.bm
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for e in bm.edges:
        e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0.0) <= SHARP
    open_edges = sum(1 for e in bm.edges if len(e.link_faces) != 2)
    ng = [f for f in bm.faces if len(f.verts) > 4]
    if ng:
        bmesh.ops.triangulate(bm, faces=ng, quad_method='BEAUTY', ngon_method='BEAUTY')
    volume = bm.calc_volume(signed=True)
    me = bpy.data.meshes.new(shape.name)
    bm.to_mesh(me)
    bm.free()
    for name in shape.slots:
        me.materials.append(get_mat(name))
    ob = bpy.data.objects.new(shape.name, me)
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
    me.calc_loop_triangles()
    return ob, len(me.loop_triangles), open_edges, volume

def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0
    os.makedirs(os.path.dirname(OUT), exist_ok=True)

    problems = []
    root, total, open_edges, volume = finish(build_body())
    if open_edges or volume <= 0:
        problems.append("%s: open %d volume %.5f" % (root.name, open_edges, volume))
    objs = [root]
    for sx, sy, name in ((1, -1, "Rotor_FL"), (-1, -1, "Rotor_FR"), (1, 1, "Rotor_RL"), (-1, 1, "Rotor_RR")):
        ob, tris, open_edges, volume = finish(build_rotor(name), parent=root, origin=(sx * MOTOR, sy * MOTOR, ROTOR_Z))
        total += tris
        if open_edges or volume <= 0:
            problems.append("%s: open %d volume %.5f" % (name, open_edges, volume))
        objs.append(ob)
    if total > TRI_LIMIT:
        problems.append("%d triangles" % total)

    lo, hi = Vector((1e9, 1e9, 1e9)), Vector((-1e9, -1e9, -1e9))
    for ob in objs:
        for v in ob.data.vertices:
            p = ob.matrix_world @ v.co if ob.parent is None else Vector(ob.location) + v.co
            lo = Vector((min(lo[k], p[k]) for k in range(3)))
            hi = Vector((max(hi[k], p[k]) for k in range(3)))
    size = hi - lo
    print("DRONE size %.3f x %.3f x %.3f  z[%.3f %.3f]  tris %d  materials %s"
          % (size.x, size.y, size.z, lo.z, hi.z, total, ", ".join(m.name for m in root.data.materials)))
    for ob in objs[1:]:
        print("    %s origin (%.3f, %.3f, %.3f)" % (ob.name, ob.location.x, ob.location.y, ob.location.z))
    for p in problems:
        print("    PROBLEM", p)

    bpy.ops.object.select_all(action='DESELECT')
    for ob in objs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False,
                             path_mode='STRIP')
    print("EXPORTED %s %d bytes" % (OUT, os.path.getsize(OUT)))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    print("SAVED", BLEND)
    print("RESULT", "problems: " + "; ".join(problems) if problems else "drone clean")

main()
