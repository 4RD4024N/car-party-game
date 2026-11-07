# Small workbench previews of HillCircus.blend (keeps the GPU light: 480 x 270).
# Usage: blender -b ArtSource/Maps/HillCircus.blend --python ArtSource/Maps/_build/HillCircus_render.py -- <outdir>
import sys, os, math, bpy
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out, exist_ok=True)
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"
sc.render.resolution_x, sc.render.resolution_y = 480, 270
sc.render.image_settings.file_format = "PNG"
sh = sc.display.shading
sh.light = "STUDIO"
sh.color_type = "TEXTURE"
sh.show_cavity = True
sh.show_shadows = False
w = bpy.data.worlds.new("W")
w.color = (0.05, 0.03, 0.08)
sc.world = w
for o in bpy.data.objects:
    if o.name.startswith("COL_") or o.name.startswith("MK_"):
        o.hide_render = True

# One view with the trapeze let down over the ring (the rig's low point), the ropes stretched to it.
def lower_trapeze(on):
    bar = bpy.data.objects["ANIM_HillCircusTrapeze"]
    bar.location.z = 2.0 if on else 12.0
    for k in (1, 2):
        r = bpy.data.objects["ANIM_HillCircusTrapezeRope_%d" % k]
        r.scale.z = (20.8 - 2.5) if on else (20.8 - 12.5)

VIEWS = [
    ("01_overview", (34, -40, 34), (0, 0, 0), 24, ["DECO_HillCircusTent", "DECO_HillCircusValance"], False),
    ("02_stands_view", (-30, -26, 9), (2, 4, 1.5), 22, [], False),
    ("03_cannon", (13.5, 5.5, 3.2), (20, 0, 1.6), 28, [], False),
    ("04_elephant", (6, -2, 3.0), (10.6, -10.6, 2.6), 28, [], False),
    ("05_entrance", (-12, 0, 6), (-48, 0, 9), 26, [], False),
    ("06_ring_low", (3, -17, 2.4), (0, 0, 1.6), 24, [], True),
    ("07_up_truss", (8, 4, 2), (0, 0, 20), 16, [], False),
    ("08_top", (0, 0, 120), (0, 0, 0), 32, ["DECO_HillCircusTent", "DECO_HillCircusValance", "DECO_HillCircusTruss",
                                            "DECO_HillCircusPoles"] + ["ANIM_HillCircusBunting_%d" % k for k in range(1, 17)], False),
]
for name, loc, tgt, lens, hide, low in VIEWS:
    for o in bpy.data.objects:
        if not (o.name.startswith("COL_") or o.name.startswith("MK_")):
            o.hide_render = o.name in hide or (o.parent is not None and o.parent.name in hide)
    lower_trapeze(low)
    cd = bpy.data.cameras.new("cam")
    cd.lens = lens
    cd.clip_end = 1000
    cam = bpy.data.objects.new("_cam", cd)
    sc.collection.objects.link(cam)
    cam.location = loc
    d = Vector(tgt) - Vector(loc)
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    sc.render.filepath = os.path.join(out, name + ".png")
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
print("RENDERED", out)
