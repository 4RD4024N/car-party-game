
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

# render-only overlay: 8 car footprints (2.2 x 5.2, numbered) and the hill ring, built from the markers
OVL = []
def _ovl_mat(name, rgb):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1.0)
    m.use_nodes = False
    return m
if spec.get("overlay"):
    import bmesh
    m_car = _ovl_mat("_ovl_car", (1.0, 0.05, 0.75))
    m_lead = _ovl_mat("_ovl_lead", (0.0, 0.9, 1.0))
    m_txt = _ovl_mat("_ovl_txt", (0.02, 0.02, 0.02))
    m_hill = _ovl_mat("_ovl_hill", (1.0, 0.85, 0.0))
    for o in list(bpy.data.objects):
        if o.name.startswith("MK_SPAWN_"):
            i = int(o.name.split("_")[2].split(".")[0])
            mw = o.matrix_world
            c = mw.translation
            f = mw.to_3x3() @ Vector((0, -1, 0)); f.z = 0; f.normalize()
            s_ = Vector((-f.y, f.x, 0))
            bm = bmesh.new()
            z = c.z + 0.6
            pts = [c + f * 2.6 + s_ * 1.1, c - f * 2.6 + s_ * 1.1, c - f * 2.6 - s_ * 1.1, c + f * 2.6 - s_ * 1.1]
            vs = [bm.verts.new((p.x, p.y, z)) for p in pts]
            bm.faces.new(vs)
            tip = [c + f * 2.6, c + f * 1.4 + s_ * 0.9, c + f * 1.4 - s_ * 0.9]
            bm.faces.new([bm.verts.new((p.x, p.y, z + 0.05)) for p in tip])
            me = bpy.data.meshes.new("_ovl"); bm.to_mesh(me); bm.free()
            me.materials.append(m_lead if i <= 4 else m_car)
            ob = bpy.data.objects.new("_ovl_fp_%s" % o.name, me); sc.collection.objects.link(ob); OVL.append(ob)
            cu = bpy.data.curves.new("_ovl_t", "FONT"); cu.body = str(i); cu.size = 2.4; cu.align_x = "CENTER"; cu.align_y = "CENTER"
            cu.materials.append(m_txt)
            t = bpy.data.objects.new("_ovl_txt_%s" % o.name, cu); t.location = (c.x - f.x * 0.4, c.y - f.y * 0.4, z + 0.1)
            sc.collection.objects.link(t); OVL.append(t)
        elif o.name.startswith("MK_HILL"):
            r = o.matrix_world.to_scale().x
            c = o.matrix_world.translation
            bm = bmesh.new()
            n = 64
            outer = [bm.verts.new((c.x + (r + 0.2) * math.cos(2 * math.pi * k / n), c.y + (r + 0.2) * math.sin(2 * math.pi * k / n), c.z + 0.7)) for k in range(n)]
            inner = [bm.verts.new((c.x + (r - 0.2) * math.cos(2 * math.pi * k / n), c.y + (r - 0.2) * math.sin(2 * math.pi * k / n), c.z + 0.7)) for k in range(n)]
            for k in range(n):
                bm.faces.new([outer[k], outer[(k + 1) % n], inner[(k + 1) % n], inner[k]])
            me = bpy.data.meshes.new("_ovl_h"); bm.to_mesh(me); bm.free(); me.materials.append(m_hill)
            ob = bpy.data.objects.new("_ovl_hill_%s" % o.name, me); sc.collection.objects.link(ob); OVL.append(ob)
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
    for o in OVL:
        o.hide_render = not v.get("overlay", False)
    for o in bpy.data.objects:
        if any(o.name.startswith(p) for p in v.get("hide_prefix", [])) or any(sub in o.name for sub in v.get("hide_sub", [])):
            hidden.append(o); o.hide_render = True
    bpy.ops.render.render(write_still=True)
    for o in hidden:
        o.hide_render = False
    bpy.data.objects.remove(cam)
print("RENDERED", len(spec["views"]))
