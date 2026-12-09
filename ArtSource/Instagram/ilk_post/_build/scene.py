"""Render a set of game cars on a shadow catcher from the brand camera (3/4 top-down ortho, light from upper left)."""
import bpy, sys, math, json
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:]
CARS, SPEC, OUT = args[0], args[1], args[2]
SAMPLES = int(args[3]) if len(args) > 3 else 64
spec = json.load(open(SPEC))

ELEV = math.radians(spec.get("elev", 32))
AZ = math.radians(spec.get("az", -132))      # camera direction from the scene; car fronts face -Y

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene


def bbox(objs):
    lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    for o in objs:
        if o.type != 'MESH':
            continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    return lo, hi


def lin(hexs):
    v = [int(hexs[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return tuple(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in v)


for idx, car in enumerate(spec["cars"]):
    name = car["name"]
    with bpy.data.libraries.load(f"{CARS}/{name}.blend") as (src, dst):
        dst.objects = list(src.objects)
    objs = [o for o in dst.objects if o]
    for o in objs:
        scn.collection.objects.link(o)
    root = [o for o in objs if o.parent is None]
    piv = bpy.data.objects.new(f"piv{idx}", None); scn.collection.objects.link(piv)
    for o in root:
        o.parent = piv
    bpy.context.view_layer.update()
    lo, hi = bbox(objs)
    for o in root:
        o.location -= Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    piv.location = (car.get("x", 0), car.get("y", 0), 0)
    piv.rotation_euler = (0, 0, math.radians(car.get("yaw", 0)))
    if car.get("color"):
        m = bpy.data.materials.new(f"Paint{idx}"); m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*lin(car["color"]), 1)
        b.inputs["Roughness"].default_value = 0.42
        for o in objs:
            if o.type == 'MESH':
                for s in o.material_slots:
                    if s.material and s.material.name.startswith("CarPaint"):
                        s.material = m

bpy.ops.mesh.primitive_plane_add(size=200)
bpy.context.active_object.is_shadow_catcher = True

cam = bpy.data.cameras.new("cam"); cam.type = 'ORTHO'; cam.ortho_scale = spec.get("ortho", 8)
co = bpy.data.objects.new("cam", cam); scn.collection.objects.link(co)
d = 80
fwd = Vector((-math.cos(AZ) * math.cos(ELEV), -math.sin(AZ) * math.cos(ELEV), -math.sin(ELEV)))
co.location = Vector((0, 0, 0.6)) - fwd * d
co.rotation_euler = fwd.to_track_quat('-Z', 'Y').to_euler()
scn.camera = co

# key light from the upper left of the frame
right = fwd.cross(Vector((0, 0, 1))).normalized()
src_dir = (-right * 1.0 + Vector((0, 0, 1.5)) - fwd.normalized() * 0.4).normalized()
sun = bpy.data.lights.new("sun", 'SUN'); sun.energy = 2.6; sun.angle = math.radians(14)
so = bpy.data.objects.new("sun", sun); scn.collection.objects.link(so)
so.rotation_euler = (-src_dir).to_track_quat('-Z', 'Y').to_euler()
w = bpy.data.worlds.new("w"); scn.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (1.0, 0.95, 0.85, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.55

scn.render.engine = 'CYCLES'
scn.cycles.samples = SAMPLES
scn.cycles.use_denoising = True
scn.render.film_transparent = True
scn.render.resolution_x = spec.get("w", 2400); scn.render.resolution_y = spec.get("h", 2400)
scn.render.image_settings.color_mode = 'RGBA'
scn.view_settings.view_transform = 'Standard'
scn.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("DONE", OUT)
