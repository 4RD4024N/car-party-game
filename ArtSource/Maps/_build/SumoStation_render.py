# Preview stills of SumoStation.blend (small, CPU Cycles, few samples - no GPU), for one look at the model:
#   blender -b ArtSource/Maps/SumoStation.blend --python ArtSource/Maps/_build/SumoStation_render.py -- <outdir> [view ...]
# Writes <outdir>/station_<view>.png for each view (all four without names). The stills are a check of the drawing, not
# of the game's light: the sun comes from the model's own bearing, everything named Glow / LAMP / Beacon is lit by
# itself, the Earth's air shell (added to the picture in Unity) is left out.
import bpy, sys, os, math
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = ARGS[0] if ARGS else os.path.join(os.path.dirname(bpy.data.filepath), "_build", "out")
ONLY = ARGS[1:]
SUN_DIR = Vector((-0.713, 0.535, 0.454))

VIEWS = {
    # name: (camera, target, lens mm)
    "top": ((0.0, -30.0, 100.0), (0.0, 2.0, 0.0), 24),
    "ring": ((20.6, 5.2, 3.3), (10.5, 22.0, 1.4), 20),
    "hub": ((25.0, -1.6, 3.4), (0.0, 0.5, 3.6), 20),
    "earth": ((5.0, 25.0, 3.6), (0.0, -40.0, 1.0), 20),
}

def glow_material(base):
    m = base.copy()
    m.name = "M_Glow"
    nt = m.node_tree
    tex = next(n for n in nt.nodes if n.type == "TEX_IMAGE")
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 4.0
    return m

def main():
    os.makedirs(OUT, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 40
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 3
    sc.render.resolution_x, sc.render.resolution_y = 640, 360
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("Space")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.02, 0.025, 0.05, 1.0)
    bg.inputs["Strength"].default_value = 0.6
    sc.world = world

    base = bpy.data.materials.get("M_CityPalette")
    glow = glow_material(base)
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        if "Glow_" in o.name or o.name.startswith("LAMP_") or "Beacon" in o.name:
            o.data.materials.clear()
            o.data.materials.append(glow)
        if o.name == "DECO_SumoStationEarthAir":
            o.hide_render = True

    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 4.5
    sun.angle = math.radians(1.0)
    ob = bpy.data.objects.new("Sun", sun)
    ob.rotation_euler = (-SUN_DIR).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(ob)

    cam = bpy.data.cameras.new("Cam")
    cam.clip_start, cam.clip_end = 0.3, 4000.0
    camera = bpy.data.objects.new("Cam", cam)
    sc.collection.objects.link(camera)
    sc.camera = camera
    for name, (pos, target, lens) in VIEWS.items():
        if ONLY and name not in ONLY:
            continue
        cam.lens = lens
        camera.location = pos
        camera.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(OUT, "station_%s.png" % name)
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)

main()
