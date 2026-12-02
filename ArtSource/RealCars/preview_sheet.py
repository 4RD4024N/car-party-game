"""blender -b --python preview_sheet.py -- <out.png> <cell px> <views csv> <car.fbx or car.blend> [...]
Renders each car from the given views (f34, r34, side, front, rear, top, under, hi) into one contact sheet, a row per
car. Workbench renderer, material colours, every material but the paint matt and back faces culled, as the game
draws them (an inside-out face shows as a hole). The stray turns Blender's FBX export leaves on nested nodes
(RealCarPostprocessor removes them in Unity) are removed here too."""
import bpy, sys, os, math
from mathutils import Vector
args = sys.argv[sys.argv.index("--") + 1:]
out, cell, views, models = args[0], int(args[1]), args[2].split(","), args[3:]
DIRS = {"f34": (0.9, -1.25, 0.55), "r34": (-0.9, 1.25, 0.55), "side": (1, 0, 0.12), "front": (0, -1, 0.15),
        "rear": (0, 1, 0.15), "top": (0, -0.001, 1), "under": (0.6, -0.9, -0.7), "f34l": (-0.9, -1.25, 0.55),
        "wheel": (1, -0.25, 0.1), "hi": (0.7, -1.0, 1.1)}
tmp = os.path.join(os.path.dirname(out), "_cells")
os.makedirs(tmp, exist_ok=True)
cells = []
for mi, m in enumerate(models):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if m.lower().endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=m)
    else:
        bpy.ops.wm.open_mainfile(filepath=m)
    sc = bpy.context.scene
    if m.lower().endswith(".fbx"):
        # export_realcar.py leaves a stray quarter turn on nodes below the root's children (Unity's postprocessor removes it)
        for o in sc.objects:
            if o.parent and o.parent.parent:
                e = o.rotation_euler
                onwheel = o.parent.name.startswith('wheel-')
                if (onwheel or o.location.length < 1e-4) and abs(abs(e.x) - math.pi / 2) < 0.02 and abs(e.y) < 0.02 and abs(e.z) < 0.02:
                    o.location = (0, 0, 0)
                    print("STRAY", o.name, tuple(round(math.degrees(a), 1) for a in e))
                    o.rotation_euler = (0, 0, 0)
        bpy.context.view_layer.update()
    for o in list(sc.objects):
        if o.type in ('CAMERA', 'LIGHT'):
            bpy.data.objects.remove(o)
        elif o.parent and o.parent.name.startswith("LampRig") or o.name.startswith("LampRig"):
            o.hide_render = True
    mn = Vector((1e9,) * 3); mx = Vector((-1e9,) * 3)
    for o in sc.objects:
        if o.type == 'MESH' and not o.hide_render:
            for c in o.bound_box:
                w = o.matrix_world @ Vector(c)
                for i in range(3):
                    mn[i] = min(mn[i], w[i]); mx[i] = max(mx[i], w[i])
    ctr = (mn + mx) / 2
    size = (mx - mn).length
    # PREVIEW_MATT: as in the game, only the paint shines
    for mt in bpy.data.materials:
        if not mt.name.startswith("CarPaint"):
            mt.metallic = 0.0
            mt.roughness = 0.7
        else:
            mt.metallic = 0.3
            mt.roughness = 0.35
        # clear glass: an imported FBX carries the alpha in its shader only, and the preview draws the viewport colour
        bsdf = mt.node_tree.nodes.get("Principled BSDF") if mt.node_tree else None
        if bsdf and bsdf.inputs["Alpha"].default_value < 0.999 and mt.diffuse_color[3] > 0.999:
            mt.diffuse_color[3] = bsdf.inputs["Alpha"].default_value
    sc.render.engine = 'BLENDER_WORKBENCH'
    sh = sc.display.shading
    sh.light = 'STUDIO'; sh.color_type = 'MATERIAL'; sh.show_cavity = True; sh.cavity_type = 'BOTH'
    sh.show_shadows = False; sh.show_backface_culling = True   # as the game draws: inside-out faces show as holes; sh.show_specular_highlight = True
    try:
        sh.curvature_ridge_factor = 1.2; sh.curvature_valley_factor = 1.4
    except Exception:
        pass
    sc.render.resolution_x = cell; sc.render.resolution_y = int(cell * 0.62)
    sc.render.film_transparent = False
    sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.55, 0.58, 0.62)
    sc.view_settings.view_transform = 'Standard'
    cam_d = bpy.data.cameras.new("c"); cam = bpy.data.objects.new("c", cam_d); sc.collection.objects.link(cam)
    sc.camera = cam; cam_d.lens = 70
    for v in views:
        zoom = 1.0
        if ":" in v:
            v, z = v.split(":"); zoom = float(z)
        d = Vector(DIRS[v]).normalized()
        cam.location = ctr + d * size * 1.9 / zoom
        cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        if v == "wheel":
            cam.location = Vector((mx.x, mn.y + (mx.y - mn.y) * 0.2, 0.33)) + d * 2.2
            cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        p = os.path.join(tmp, "m%d_%s.png" % (mi, v))
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        cells.append((mi, views.index(v) if v in views else 0, p))
# compose
import numpy as np
W, H = cell, int(cell * 0.62)
nv = len(views)
sheet = np.zeros((H * len(models), W * nv, 4), dtype=np.float32)
col = {}
for mi, vi_, p in cells:
    k = col.get(mi, 0); col[mi] = k + 1
    img = bpy.data.images.load(p)
    a = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, 4)
    r0 = (len(models) - 1 - mi) * H
    sheet[r0:r0 + H, k * W:(k + 1) * W] = a
    bpy.data.images.remove(img)
res = bpy.data.images.new("sheet", W * nv, H * len(models), alpha=False)
res.pixels = sheet.ravel().tolist()
res.filepath_raw = out; res.file_format = 'PNG'; res.save()
print("SHEET", out, W * nv, H * len(models))
