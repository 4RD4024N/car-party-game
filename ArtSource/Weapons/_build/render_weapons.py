
# Weapons previews: <Name>_front.png, <Name>_45.png (+ <Name>_side.png for directional models)
import bpy, math, sys
from mathutils import Vector
OUT = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Renders\Weapons"
SIDE = ("Rocket", "HomingRocket", "Icon_Gun")
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"
sc.render.resolution_x, sc.render.resolution_y = 900, 800
sc.render.image_settings.file_format = "PNG"
sh = sc.display.shading
sh.light = "STUDIO"; sh.color_type = "TEXTURE"; sh.show_cavity = False; sh.show_shadows = False; sh.show_object_outline = False
w = bpy.data.worlds.new("W"); w.color = (0.62, 0.78, 0.95); sc.world = w
objs = [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("DECO_")]
cd = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("_cam_tmp", cd); sc.collection.objects.link(cam)
cd.lens = 50; cd.clip_start = 0.05; cd.clip_end = 500; sc.camera = cam
for o in objs:
    for q in objs:
        q.hide_render = (q is not o)
    vs = [o.matrix_world @ v.co for v in o.data.vertices]
    lo = Vector([min(v[i] for v in vs) for i in range(3)]); hi = Vector([max(v[i] for v in vs) for i in range(3)])
    c = (lo + hi) / 2; S = max(hi - lo)
    d = 2.3 * S
    name = o.name[5:]
    views = [("front", math.radians(-90), math.radians(14)), ("45", math.radians(-45), math.radians(30))]
    if name in SIDE:
        views.append(("side", math.radians(0), math.radians(14)))
    for tag, az, el in views:
        cam.location = c + Vector((d * math.cos(el) * math.sin(az + math.pi / 2) * -1 if False else d * math.cos(el) * math.cos(az), d * math.cos(el) * math.sin(az), d * math.sin(el)))
        cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = OUT + "\\" + name + "_" + tag + ".png"
        bpy.ops.render.render(write_still=True)
    print("RENDERED", name)
