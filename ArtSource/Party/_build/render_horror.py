# Preview renders of every Haunt* part: dark ground, one warm yellow spot (like a headlight).
# Run inside Blender with Horror.blend open:  exec(open(r"...\render_horror.py", encoding="utf-8").read())
import bpy, math, os
from mathutils import Vector

BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
OUT = BASE + r"\ArtSource\Renders"
os.makedirs(OUT, exist_ok=True)
sc = bpy.context.scene
for eng in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT', 'CYCLES'):
    try:
        sc.render.engine = eng
        break
    except TypeError:
        continue
sc.render.resolution_x, sc.render.resolution_y = 800, 600
sc.render.film_transparent = False
try:
    sc.view_settings.view_transform = 'Standard'
except Exception:
    pass
w = bpy.data.worlds.get("HorrorWorld") or bpy.data.worlds.new("HorrorWorld")
w.use_nodes = True
bg = w.node_tree.nodes.get("Background")
bg.inputs[0].default_value = (0.012, 0.014, 0.02, 1)
bg.inputs[1].default_value = 1.0
sc.world = w

mat = bpy.data.materials.get("M_PreviewGround") or bpy.data.materials.new("M_PreviewGround")
mat.use_nodes = True
mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.05, 0.045, 0.04, 1)
mat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0

cam_d = bpy.data.cameras.get("PrevCam") or bpy.data.cameras.new("PrevCam")
cam = bpy.data.objects.get("PrevCam") or bpy.data.objects.new("PrevCam", cam_d)
if cam.name not in sc.collection.objects:
    sc.collection.objects.link(cam)
sc.camera = cam
lt_d = bpy.data.lights.get("PrevSpot") or bpy.data.lights.new("PrevSpot", 'SPOT')
lt = bpy.data.objects.get("PrevSpot") or bpy.data.objects.new("PrevSpot", lt_d)
if lt.name not in sc.collection.objects:
    sc.collection.objects.link(lt)
gm = bpy.data.meshes.get("PrevGround") or bpy.data.meshes.new("PrevGround")
if not gm.vertices:
    gm.from_pydata([(-1, -1, 0), (1, -1, 0), (1, 1, 0), (-1, 1, 0)], [], [(0, 1, 2, 3)])
    gm.update()
    gm.materials.append(mat)
gr = bpy.data.objects.get("PrevGround") or bpy.data.objects.new("PrevGround", gm)
if gr.name not in sc.collection.objects:
    sc.collection.objects.link(gr)

parts = [o for o in bpy.data.objects if o.name.startswith("Haunt") and o.type == 'MESH']
_only = globals().get("ONLY")
done = []
for tgt in parts:
    if _only and tgt.name not in _only:
        continue
    for o in parts:
        o.hide_render = (o is not tgt)
    dims = Vector(tgt.dimensions)
    diag = dims.length
    c = Vector(tgt.location)
    # the floor/roof/wall pieces are huge: shoot them from further and flatter
    dist = diag * (1.75 if diag < 60 else 0.95)
    az = math.radians(-38)
    el = math.radians(24 if diag < 60 else 38)
    cam.location = c + Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))) * dist
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
    cam_d.lens = 35
    cam_d.clip_end = max(2000.0, dist * 4)
    gr.location = (c.x, c.y, c.z - dims.z / 2.0 - 0.01)
    gr.scale = (max(diag * 2.5, 12), max(diag * 2.5, 12), 1)
    laz = math.radians(55)
    lel = math.radians(32)
    lt.location = c + Vector((math.sin(laz) * math.cos(lel), -math.cos(laz) * math.cos(lel), math.sin(lel))) * dist * 0.85
    lt.rotation_euler = (c - lt.location).to_track_quat('-Z', 'Y').to_euler()
    lt_d.color = (1.0, 0.78, 0.32)
    lt_d.energy = 2200.0 * (dist * 0.85 / 8.0) ** 2
    lt_d.spot_size = math.radians(70)
    lt_d.spot_blend = 0.6
    lt_d.shadow_soft_size = 0.1
    sc.render.filepath = OUT + "\\horror_" + tgt.name + ".png"
    bpy.ops.render.render(write_still=True)
    done.append(tgt.name)
for o in parts:
    o.hide_render = False
result = {"rendered": done}
