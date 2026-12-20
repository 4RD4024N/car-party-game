"""Zebra stripes on a car's paint: they show every bump, hollow and kink that plain shading hides.

  blender -b <car>.blend --python zebra.py -- <out prefix> [views] [X|Y|Z]

views: hood, above, front34, side, rear34, roof (default: all). Stripes that run on evenly: a fair surface. A stripe that swells, closes into
an island, or jumps at a gap: a bump, a dome next to a hollow, a kink. The axis is the reflection's the stripes are cut across.
"""
import bpy, math, sys
from mathutils import Vector

VIEWS = {"hood": ((0, -4.4, 2.6), (0, -1.5, .7), 75), "above": ((.35, -5.4, 3.3), (.02, -1.1, .65), 62), "front34": ((2.2, -4.2, 1.9), (.2, -1.45, .7), 75),
         "side": ((8, 0, 1.1), (0, 0, .65), 65), "rear34": ((2.8, 5.0, 1.6), (.1, 1.2, .65), 70), "roof": ((1.2, -.6, 7), (0, .3, .9), 55)}
a = sys.argv[sys.argv.index("--") + 1:]
views, axis = (a[1].split(",") if len(a) > 1 else list(VIEWS)), (a[2] if len(a) > 2 else "X")
sc = bpy.context.scene
for o in bpy.data.objects:
    if o.parent and o.parent.name == "LampRig":
        o.hide_render = True
for m in bpy.data.materials:
    if not m.name.startswith("CarPaint"):
        continue
    nt = m.node_tree
    new, link = nt.nodes.new, nt.links.new
    tc, sep, mul, sine, cut, em = (new("ShaderNode" + n) for n in ("TexCoord", "SeparateXYZ", "Math", "Math", "Math", "Emission"))
    mul.operation, sine.operation, cut.operation = 'MULTIPLY', 'SINE', 'GREATER_THAN'
    mul.inputs[1].default_value, cut.inputs[1].default_value = 26, 0
    link(tc.outputs["Reflection"], sep.inputs[0])
    link(sep.outputs[axis], mul.inputs[0])
    link(mul.outputs[0], sine.inputs[0])
    link(sine.outputs[0], cut.inputs[0])
    link(cut.outputs[0], em.inputs[0])
    link(em.outputs[0], nt.nodes["Material Output"].inputs[0])
w = bpy.data.worlds.new("zebra")
sc.world, w.use_nodes = w, True
w.node_tree.nodes["Background"].inputs[0].default_value = (.4, .4, .4, 1)
for engine in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
    try:
        sc.render.engine = engine
        break
    except TypeError:
        pass
sc.eevee.taa_render_samples = 16
sc.view_settings.view_transform = 'Standard'
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
sc.collection.objects.link(cam)
sc.camera, sc.render.resolution_x, sc.render.resolution_y = cam, 1100, 800
for v in views:
    at, to, lens = VIEWS[v]
    cam.location, cam.data.lens = at, lens
    cam.rotation_euler = (Vector(to) - Vector(at)).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = "%s_%s.png" % (a[0], v)
    bpy.ops.render.render(write_still=True)
