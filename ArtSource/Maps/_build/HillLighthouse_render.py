# Preview renders of HillLighthouse.blend (small, CPU, few samples): ArtSource/Renders/Maps/HillLighthouse_*.png
# Run: blender -b --factory-startup ArtSource/Maps/HillLighthouse.blend --python ArtSource/Maps/_build/HillLighthouse_render.py
import bpy, math, os
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(BASE, "ArtSource", "Renders", "Maps")
os.makedirs(OUT, exist_ok=True)

sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.device = "CPU"
sc.cycles.samples = 14
try:
    sc.cycles.use_denoising = False
except Exception:
    pass
sc.render.resolution_x = 480
sc.render.resolution_y = 320
sc.render.image_settings.file_format = "PNG"
sc.view_settings.view_transform = "Standard"

w = bpy.data.worlds.new("Morning")
w.use_nodes = True
bg = w.node_tree.nodes["Background"]
bg.inputs[0].default_value = (0.62, 0.8, 0.97, 1.0)
bg.inputs[1].default_value = 0.9
sc.world = w

ld = bpy.data.lights.new("Sun", "SUN")
ld.energy = 3.6
ld.angle = 0.03
ld.color = (1.0, 0.95, 0.85)
sun = bpy.data.objects.new("Sun", ld)
sc.collection.objects.link(sun)
sun.rotation_euler = Vector((-0.75, 0.35, -0.5)).to_track_quat("-Z", "Y").to_euler()

pal = bpy.data.materials.get("M_CityPalette")


def see_through(name, alpha):
    m = pal.copy()
    m.name = name
    bsdf = [n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"][0]
    bsdf.inputs["Alpha"].default_value = alpha
    return m


for ob_name, alpha in (("DECO_HillLighthouseGlass", 0.3), ("MOV_HillLighthouseWave", 0.7), ("WATER_HillLighthousePoolWater", 0.55)):
    ob = bpy.data.objects.get(ob_name)
    if ob:
        ob.data.materials.clear()
        ob.data.materials.append(see_through(ob_name + "_mat", alpha))

cd = bpy.data.cameras.new("Cam")
cd.lens = 32
cd.clip_end = 3000
cam = bpy.data.objects.new("Cam", cd)
sc.collection.objects.link(cam)
sc.camera = cam


def shot(name, at, look, lens=32):
    cd.lens = lens
    cam.location = Vector(at)
    cam.rotation_euler = (Vector(look) - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, "HillLighthouse_%s.png" % name)
    bpy.ops.render.render(write_still=True)


shot("overview", (62, -66, 50), (0, 0, 0), 30)
shot("beach_low", (44, 7, 3.5), (-29, 0, 9), 30)
shot("ring", (-23, -15, 7), (0, 0, 2), 30)
shot("lighthouse", (-12, -20, 10), (-29, 0, 13), 32)
shot("pool_hut", (-20, 2, 6), (-31, -10, 1), 30)
# the wave mid-sweep with the buoys on the shelves
wv = bpy.data.objects["MOV_HillLighthouseWave"]
b1 = bpy.data.objects["MOV_HillLighthouseBuoy_1"]
b2 = bpy.data.objects["MOV_HillLighthouseBuoy_2"]
wv.location = (4.0, -6.0, -0.25)
b1.location = (-21.5, -4.6, 1.25)
b2.location = (22.0, -4.6, 1.25)
shot("wave", (-6, -48, 16), (2, 0, 0), 30)
shot("boat", (8, -6, 5), (70, 92, 5), 40)
