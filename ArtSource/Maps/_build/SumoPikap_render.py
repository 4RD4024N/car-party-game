# Preview stills of SumoPikap.blend (small, CPU Cycles, few samples - no GPU), for one look at the model:
#   blender -b ArtSource/Maps/SumoPikap.blend --python ArtSource/Maps/_build/SumoPikap_render.py -- <outdir> [day|night] [view ...]
# Writes <outdir>/pikap_<mode>_<view>.png for each view (all of them without names). The stills are a check of the
# drawing, not of the game's light. "day" lights everything evenly (shapes and colours); "night" lights it as a club:
# everything named Glow / LAMP_ / TILE_ / EQ_ / ...GLOW_ is lit by itself, lasers and beams are light in the air.
# A view named "<view>+in" has the tonearm swung in to the label.
import bpy, sys, os, math
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = ARGS[0] if ARGS else os.path.join(os.path.dirname(bpy.data.filepath), "_build", "out")
MODE = ARGS[1] if len(ARGS) > 1 and ARGS[1] in ("day", "night") else "day"
ONLY = [a for a in ARGS[1:] if a not in ("day", "night")]

VIEWS = {
    # name: (camera, target, lens mm)
    "top": ((5.0, -0.5, 27.5), (5.0, 0.0, 0.0), 13),
    "deck": ((-7.0, -11.0, 3.4), (22.0, 9.0, 0.8), 22),
    "arm": ((19.5, -15.5, 2.4), (26.0, -8.5, 0.8), 28),
    "tower": ((19.0, 9.0, 2.6), (27.5, 16.5, 0.9), 28),
    "corner": ((-5.0, -7.5, 3.2), (-15.5, -17.5, 0.4), 24),
    "adapter": ((-6.0, 7.0, 3.0), (-16.0, 16.0, 0.6), 26),
    "booth": ((0.0, 6.0, 4.0), (5.0, -62.0, 1.0), 26),
    "hall": ((52.0, 40.0, 3.0), (2.0, -4.0, -4.0), 20),
    "below": ((-34.0, -40.0, -37.0), (6.0, 2.0, -6.0), 20),
    "rig": ((-12.0, 14.0, 2.5), (14.0, -10.0, 17.0), 18),
}

def emission(base, name, strength, alpha=1.0):
    m = base.copy()
    m.name = name
    nt = m.node_tree
    tex = next(n for n in nt.nodes if n.type == "TEX_IMAGE")
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(tex.outputs["Color"], em.inputs["Color"])
    em.inputs["Strength"].default_value = strength
    if alpha < 1.0:
        clear = nt.nodes.new("ShaderNodeBsdfTransparent")
        mix = nt.nodes.new("ShaderNodeMixShader")
        mix.inputs[0].default_value = alpha
        nt.links.new(clear.outputs[0], mix.inputs[1])
        nt.links.new(em.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs["Surface"])
    else:
        nt.links.new(em.outputs[0], out.inputs["Surface"])
    return m

def glossy(base):
    m = base.copy()
    m.name = "M_Gloss"
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = 0.22
    return m

def light(kind, at, aim, energy, colour, angle=70.0):
    data = bpy.data.lights.new("L", kind)
    data.energy = energy
    data.color = colour
    if kind == "SPOT":
        data.spot_size = math.radians(angle)
    if kind == "SUN":
        data.angle = math.radians(2.0)
    ob = bpy.data.objects.new("L", data)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = at
    ob.rotation_euler = (Vector(aim) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    return ob

def main():
    os.makedirs(OUT, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 32
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 3
    sc.render.resolution_x, sc.render.resolution_y = 640, 360
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    night = MODE == "night"
    world = bpy.data.worlds.new("Club")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.02, 0.012, 0.05, 1.0) if night else (0.75, 0.78, 0.82, 1.0)
    bg.inputs["Strength"].default_value = 0.8 if night else 0.9
    sc.world = world

    base = bpy.data.materials.get("M_CityPalette")
    gloss = glossy(base)
    glow = emission(base, "M_Glow", 4.0) if night else None
    air = emission(base, "M_Air", 2.0, 0.2) if night else None
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        n = o.name
        if n.startswith("COL_"):
            o.hide_render = True
        elif n.startswith(("BEAM_", "LASER_")):
            if night:
                o.data.materials.clear()
                o.data.materials.append(air)
            else:
                o.hide_render = True
        elif night and ("Glow_" in n or n.startswith(("LAMP_", "TILE_", "EQ_", "CROWDGLOW_", "SPKGLOW_", "DJGLOW_"))):
            o.data.materials.clear()
            o.data.materials.append(glow)
        elif n.startswith(("SPIN_SumoPikapRecord", "ARM_")) or n in ("SOLID_SumoPikapSpindle", "SOLID_SumoPikapAdapter"):
            o.data.materials.clear()
            o.data.materials.append(gloss)

    if night:
        light("SUN", (0, 0, 50), (-20, -12, 0), 0.4, (0.6, 0.55, 1.0))
        for at, colour in (((24.0, 20.0, 20.0), (1.0, 0.9, 0.8)), ((-14.0, 0.0, 20.0), (1.0, 0.35, 0.85)), ((24.0, -20.0, 20.0), (0.35, 0.9, 1.0))):
            light("SPOT", at, (5.0, 0.0, 0.0), 90000.0, colour, 80.0)
        for at, colour in (((5.0, -40.0, -30.0), (1.0, 0.25, 0.8)), ((40.0, 25.0, -30.0), (0.2, 0.85, 1.0)), ((-30.0, 25.0, -30.0), (0.55, 0.3, 1.0))):
            light("POINT", at, (5.0, 0.0, -40.0), 150000.0, colour)
    else:
        light("SUN", (0, 0, 50), (-18, -26, 0), 1.2, (1.0, 0.98, 0.95))
        # The hall is a closed box: lamps inside it stand in for the open sky.
        for at in ((5.0, 0.0, 26.0), (5.0, -45.0, 10.0), (45.0, 20.0, 10.0), (-35.0, 20.0, 10.0), (5.0, 0.0, -25.0)):
            light("POINT", at, (5.0, 0.0, 0.0), 26000.0, (1.0, 1.0, 1.0))

    cam = bpy.data.cameras.new("Cam")
    cam.clip_start, cam.clip_end = 0.3, 600.0
    camera = bpy.data.objects.new("Cam", cam)
    sc.collection.objects.link(camera)
    sc.camera = camera
    arm = [bpy.data.objects.get("ARM_SumoPikapTonearm"), bpy.data.objects.get("LAMP_SumoPikapStylus")]
    pivot = bpy.data.objects.get("MK_PIKAP_PIVOT").location
    end = bpy.data.objects.get("MK_PIKAP_END").location
    rest = bpy.data.objects.get("MK_PIKAP_STYLUS").location
    swing = math.atan2(end.y - pivot.y, end.x - pivot.x) - math.atan2(rest.y - pivot.y, rest.x - pivot.x)
    for name in (ONLY or list(VIEWS)):
        key, _, pose = name.partition("+")
        if key not in VIEWS:
            continue
        pos, target, lens = VIEWS[key]
        for o in arm:
            if o:
                o.rotation_euler = (0.0, 0.0, swing if pose == "in" else 0.0)
        cam.lens = lens
        camera.location = pos
        camera.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(OUT, "pikap_%s_%s.png" % (MODE, name.replace("+", "_")))
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)

main()
