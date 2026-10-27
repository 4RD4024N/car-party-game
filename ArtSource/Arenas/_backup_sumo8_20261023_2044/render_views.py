
import sys, bpy, json, math
from mathutils import Vector
argv = sys.argv[sys.argv.index("--") + 1:]
spec = json.loads(open(argv[0], encoding="utf-8").read())
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"
sc.render.resolution_x, sc.render.resolution_y = spec.get("res", [1600, 900])
sc.render.image_settings.file_format = "PNG"
sh = sc.display.shading
sh.light = "STUDIO"
sh.color_type = "TEXTURE"
sh.show_cavity = False
sh.show_shadows = False
sh.show_object_outline = False
w = bpy.data.worlds.new("W")
w.color = (0.62, 0.78, 0.95)
sc.world = w
for o in bpy.data.objects:
    if o.name.startswith("COL_") or o.name.startswith("MK_"):
        o.hide_render = True
for v in spec["views"]:
    cd = bpy.data.cameras.new("cam")
    cam = bpy.data.objects.new("_cam_tmp", cd)
    sc.collection.objects.link(cam)
    cam.location = v["loc"]
    if v.get("ortho"):
        cd.type = "ORTHO"
        cd.ortho_scale = v["ortho"]
        cam.rotation_euler = (0, 0, math.radians(v.get("rotz", 90)))
    else:
        cd.lens = v.get("lens", 28)
        d = Vector(v["target"]) - Vector(v["loc"])
        cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    cd.clip_start = 0.1
    cd.clip_end = 2000
    sc.camera = cam
    sc.render.filepath = v["out"]
    for key, val in v.get("hide", {}).items():
        pass
    hidden = []
    for o in bpy.data.objects:
        if any(o.name.startswith(p) for p in v.get("hide_prefix", [])) or any(sub in o.name for sub in v.get("hide_sub", [])):
            hidden.append(o); o.hide_render = True
    bpy.ops.render.render(write_still=True)
    for o in hidden:
        o.hide_render = False
    bpy.data.objects.remove(cam)
print("RENDERED", len(spec["views"]))
