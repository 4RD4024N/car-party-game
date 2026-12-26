"""Trackside props of the shared kit: the marshals' post and the three brake boards, each with a light far model.

  /Applications/Blender.app/Contents/MacOS/Blender -b -P make_props.py   -> Assets/_Game/Art/TrackKit/Models/*.fbx

Metres, z up; the front looks along -y (Unity +z: the road for the post, the oncoming cars for the boards). Material names are
paints: Unity's TrackKitBuilder puts them all into one vertex-coloured mesh (CoatBaker).
"""
import math, os
import bpy
from mathutils import Vector as V

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "TrackKit", "Models")
os.makedirs(OUT, exist_ok=True)
PAINT = {"Orange": (.93, .33, .05), "White": (.9, .9, .87), "Steel": (.45, .48, .5), "Dark": (.06, .065, .075), "Concrete": (.58, .57, .54),
         "Glass": (.09, .16, .2), "Red": (.8, .07, .05), "Yellow": (.96, .7, .06), "Green": (.08, .55, .2)}


def mat(name):
    m = bpy.data.materials.get(name)
    if not m:
        m = bpy.data.materials.new(name); m.diffuse_color = (*PAINT[name], 1); m.use_nodes = True
        m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*PAINT[name], 1)
        m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = .35 if name in ("Glass", "Orange", "White") else .6
    return m


class Prop:
    def __init__(self): self.obs = []

    def done(self, ob, paint, bevel):
        ob.data.materials.clear(); ob.data.materials.append(mat(paint))
        bpy.context.view_layer.objects.active = ob; ob.select_set(True)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        if bevel:
            b = ob.modifiers.new("b", "BEVEL"); b.width = bevel; b.segments = 1; b.limit_method = "ANGLE"; b.harden_normals = False
            bpy.ops.object.modifier_apply(modifier="b")
        ob.select_set(False); self.obs.append(ob)

    def box(self, x, y, z, paint, bevel=.02, rot=(0, 0, 0)):
        """x, y, z: (from, to) each"""
        bpy.ops.mesh.primitive_cube_add(size=1, location=[(a + b) / 2 for a, b in (x, y, z)], rotation=rot)
        ob = bpy.context.object; ob.scale = [b - a for a, b in (x, y, z)]
        self.done(ob, paint, bevel)

    def bar(self, a, b, r, paint, sides=8):
        a, b = V(a), V(b); d = b - a
        bpy.ops.mesh.primitive_cylinder_add(vertices=sides, radius=r, depth=d.length, location=(a + b) / 2, rotation=d.to_track_quat("Z", "Y").to_euler())
        self.done(bpy.context.object, paint, 0)

    def text(self, s, x, y, z, size, paint):
        bpy.ops.object.text_add(location=(x, y, z), rotation=(math.pi / 2, 0, 0))
        ob = bpy.context.object; c = ob.data; c.body = s; c.size = size; c.extrude = .008; c.align_x = "CENTER"; c.align_y = "CENTER"; c.resolution_u = 2; c.offset = .012
        bpy.ops.object.convert(target="MESH"); self.done(bpy.context.object, paint, 0)

    def join(self, name):
        bpy.ops.object.select_all(action="DESELECT")
        for o in self.obs: o.select_set(True)
        bpy.context.view_layer.objects.active = self.obs[0]; bpy.ops.object.join()
        o = bpy.context.object; o.name = o.data.name = name
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        o.data.calc_loop_triangles(); print("PROP", name, len(o.data.loop_triangles))
        return o


def marshal(far):
    p = Prop(); b = 0 if far else .025
    p.box((-1.35, 1.35), (-.15, 2.3), (-.5, .14), "Concrete", b)
    p.box((-1.15, 1.15), (.12, 2.1), (.14, 1.12), "Orange", b)                      # half-height cabin wall
    p.box((-1.17, 1.17), (.1, 2.12), (.78, .92), "White", 0)
    if not far:
        p.box((-1.2, 1.2), (.06, .2), (1.1, 1.18), "Dark", .015)                         # sill
    p.box((-1.15, 1.15), (1.98, 2.1), (1.12, 2.35), "Orange", b)                          # back wall
    for x in (-1.08, 1.08):
        p.box((x - .07, x + .07), (.12, .26), (1.12, 2.35), "Orange", b * .6)
        p.box((x - .02, x + .02), (.26, 1.98), (1.12, 2.3), "Glass", 0)
    p.box((-1.0, 1.0), (.2, .22), (1.75, 2.3), "Glass", 0)                            # a visor of glass, open below: the marshal waves flags here
    p.box((-1.5, 1.5), (-.35, 2.4), (2.35, 2.52), "White", b * 1.6)                    # roof
    p.box((-1.52, 1.52), (-.375, -.3), (2.31, 2.45), "Orange", 0)
    # signal panel on the roof: a green light, dark round it
    p.box((-.5, .5), (-.12, .02), (2.6, 3.2), "Dark", b)
    p.box((-.4, .4), (-.14, -.1), (2.7, 3.1), "Green", 0)
    if not far:
        for x in (-.3, .3): p.box((x - .04, x + .04), (-.08, -.0), (2.5, 2.62), "Dark", 0)
        # flags in a rack on the side, a fire extinguisher, a step
        for i, c in enumerate(("Yellow", "Red", "Green")):
            y = .5 + i * .42
            p.bar((1.24, y, .5), (1.42, y, 2.05), .016, "Steel", 6); p.box((1.395, 1.415), (y - .01, y + .34), (1.62, 2.0), c, 0)
        p.box((1.15, 1.3), (.4, 1.5), (.5, .56), "Steel", 0)
        p.bar((-1.27, .55, .2), (-1.27, .55, .72), .085, "Red", 10); p.bar((-1.27, .55, .72), (-1.27, .55, .82), .035, "Dark", 8)
        p.box((-.45, .45), (2.1, 2.55), (-.4, .1), "Steel", .02)
        p.text("POST", 0, .095, .5, .34, "White")
    return p


def board(number, stripes, far):
    p = Prop(); b = 0 if far else .02
    for x in (-.45, .45):
        p.box((x - .05, x + .05), (.02, .1), (-.4, 2.5), "Steel", 0)
        if not far: p.box((x - .14, x + .14), (-.12, .22), (-.3, .09), "Concrete", .02); p.bar((x, .1, 1.1), (x, .75, 0), .025, "Steel", 6)
    p.box((-.75, .75), (-.05, .02), (.75, 2.55), "White", b)
    p.box((-.8, .8), (-.035, .035), (.7, 2.6), "Dark", 0 if far else .015)
    # slanted bars count down with the distance
    for k in range(stripes):
        z = .98 + k * .27
        bpy.ops.mesh.primitive_plane_add(size=1, location=(0, -.058, z)); ob = bpy.context.object
        for v, co in zip(ob.data.vertices, ((-.62, 0, -.13), (.62, 0, .0), (-.62, 0, .02), (.62, 0, .15))): v.co = co
        ob.data.polygons[0].vertices = (0, 1, 3, 2); ob.data.update()
        p.done(ob, "Red", 0)
    if number == "1":       # the font's own is a bare stroke
        p.box((-.045, .065), (-.066, -.05), (1.86, 2.42), "Dark", 0); p.box((-.16, .19), (-.066, -.05), (1.84, 1.92), "Dark", 0)
        p.box((-.19, .03), (-.066, -.05), (2.27, 2.35), "Dark", 0, (0, -.6, 0))
    else: p.text(number, 0, -.058, 2.14, .78, "Dark")
    return p


def export(name, make):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    near = make(False).join("Near"); far = make(True).join("Far")
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), object_types={"MESH"}, bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                             apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="OFF", bake_anim=False, use_custom_props=False)


export("MarshalPost", marshal)
# a count, not metres: the generator sets them a third of the braking zone apart
for n, k in (("3", 3), ("2", 2), ("1", 1)): export("BrakeBoard" + n, lambda far, n=n, k=k: board(n, k, far))
