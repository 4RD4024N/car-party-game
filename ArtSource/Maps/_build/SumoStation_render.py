# Preview renders of SumoStation.blend (small, CPU Cycles, few samples):
#   blender -b ArtSource/Maps/SumoStation.blend --python ArtSource/Maps/_build/SumoStation_render.py -- <outdir>
import bpy, sys, os, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(os.path.abspath(__file__)), "out", "renders")
os.makedirs(OUT, exist_ok=True)

sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.device = "CPU"
sc.cycles.samples = 12
sc.cycles.use_denoising = True
sc.render.resolution_x, sc.render.resolution_y = 512, 288
sc.render.image_settings.file_format = "PNG"
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("Space")
w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.0, 0.0, 0.0, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.0
sc.world = w

sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
sun.data.energy = 4.5
sun.data.angle = math.radians(0.6)
sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
sc.collection.objects.link(sun)
fill = bpy.data.objects.new("Fill", bpy.data.lights.new("Fill", "SUN"))
fill.data.energy = 0.5
fill.data.color = (0.5, 0.65, 1.0)
fill.rotation_euler = (math.radians(170), 0, 0)   # earthshine from below
sc.collection.objects.link(fill)

base = bpy.data.materials.get("M_CityPalette")
glow = base.copy()
glow.name = "M_Glow"
nt = glow.node_tree
bsdf = [n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"][0]
tex = [n for n in nt.nodes if n.type == "TEX_IMAGE"][0]
nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
bsdf.inputs["Emission Strength"].default_value = 3.0
for o in bpy.data.objects:
    if o.type == "MESH" and any(k in o.name for k in ("Stars", "HullLights", "Beacon")):
        o.data.materials[0] = glow

views = {
    "overview": ((38, -44, 34), (0, 0, -2), 24),
    "chase": ((0, -19, 3.2), (16, 4, 0.5), 20),
    "bulkhead": ((10.5, -6.5, 2.6), (16.5, 0, 1.8), 24),
    "rotors": ((-2, 26, 9), (-12, 6, 1), 20),
    "shuttle": ((-14, 2, 8), (-40, 40, -4), 22),
    "below": ((30, -30, -24), (0, 0, -60), 18),
    "hole": ((0, -8, 22), (0, 0, -300), 18),
    "space": ((70, 50, 30), (0, 0, -60), 24),
}
only = os.environ.get("VIEWS")
for name, (loc, tgt, lens) in views.items():
    if only and name not in only.split(","):
        continue
    cam = bpy.data.objects.new("cam_" + name, bpy.data.cameras.new("c"))
    cam.data.lens = lens
    cam.data.clip_end = 2000
    sc.collection.objects.link(cam)
    cam.location = loc
    cam.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    sc.render.filepath = os.path.join(OUT, "station_%s.png" % name)
    bpy.ops.render.render(write_still=True)
    print("RENDERED", sc.render.filepath)
