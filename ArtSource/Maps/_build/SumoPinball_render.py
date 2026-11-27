# Preview stills of SumoPinball.blend (small, CPU Cycles, few samples - no GPU), for one look at the model:
#   blender -b ArtSource/Maps/SumoPinball.blend --python ArtSource/Maps/_build/SumoPinball_render.py -- <outdir> [day|night] [view ...]
# Writes <outdir>/pinball_<mode>_<view>.png for each view (all of them without names). The stills are a check of the
# drawing, not of the game's light. "day" lights everything evenly (shapes and colours); "night" lights it as the
# arcade: everything named Glow / LIT_ / LAMP_ / CAP_ / BULB_ / DMD_ is lit by itself.
# A view named "<view>+up" has both flippers flicked up.
import bpy, sys, os, math
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = ARGS[0] if ARGS else os.path.join(os.path.dirname(bpy.data.filepath), "_build", "out")
MODE = ARGS[1] if len(ARGS) > 1 and ARGS[1] in ("day", "night") else "day"
ONLY = [a for a in ARGS[1:] if a not in ("day", "night")]

VIEWS = {
    # name: (camera, target, lens mm)
    "top": ((0.0, 0.5, 56.0), (0.0, 0.5, 0.0), 19),
    "player": ((0.0, -46.0, 17.0), (0.0, 8.0, 0.0), 20),
    "chase": ((0.0, -14.0, 4.6), (0.0, 12.0, 1.0), 18),
    "nest": ((-9.0, 3.5, 3.4), (2.0, 20.0, 1.2), 22),
    "funnel": ((0.0, -2.0, 6.5), (0.0, -24.0, 0.2), 20),
    "drain": ((0.0, -13.5, 9.0), (0.0, -26.0, -3.0), 22),
    "outlane": ((-12.0, 2.0, 5.0), (-17.5, -20.0, 0.3), 20),
    "lane": ((9.0, -4.0, 4.5), (19.0, -22.0, 0.8), 24),
    "lanes": ((0.0, 9.0, 4.0), (0.0, 30.0, 1.0), 22),
    "head": ((0.0, 14.0, 7.0), (0.0, 54.0, 17.0), 20),
    "cabinet": ((-52.0, -62.0, -6.0), (0.0, 4.0, -6.0), 22),
    "below": ((46.0, -64.0, -30.0), (0.0, 8.0, -2.0), 18),
    "arcade": ((0.0, 8.0, 3.5), (0.0, -100.0, 6.0), 16),
    "room": ((-120.0, -150.0, 60.0), (10.0, 20.0, 0.0), 16),
}

def emission(base, name, strength):
    m = base.copy()
    m.name = name
    nt = m.node_tree
    tex = next(n for n in nt.nodes if n.type == "TEX_IMAGE")
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(tex.outputs["Color"], em.inputs["Color"])
    em.inputs["Strength"].default_value = strength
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
    sc.cycles.samples = 24
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 2
    sc.render.resolution_x, sc.render.resolution_y = 640, 360
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    night = MODE == "night"
    world = bpy.data.worlds.new("Arcade")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.02, 0.015, 0.05, 1.0) if night else (0.75, 0.78, 0.82, 1.0)
    bg.inputs["Strength"].default_value = 0.8 if night else 0.9
    sc.world = world

    base = bpy.data.materials.get("M_CityPalette")
    gloss = glossy(base)
    glow = emission(base, "M_Glow", 3.0) if night else None
    lamp = emission(base, "M_Lamp", 1.5) if night else None
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        n = o.name
        if n.startswith("COL_"):
            o.hide_render = True
        elif night and ("Glow_" in n or n.startswith(("LIT_", "CAP_", "BULB_", "DMD_", "SPIN_SumoPinballBeacon"))):
            o.data.materials.clear()
            o.data.materials.append(glow)
        elif night and n.startswith("LAMP_"):
            o.data.materials.clear()
            o.data.materials.append(lamp)
        elif n in ("SOLID_SumoPinballBall", "SOLID_SumoPinballTower", "DECO_SumoPinballRamps") or n.startswith("RING_"):
            o.data.materials.clear()
            o.data.materials.append(gloss)
        if n.startswith("DMD_") and not n.endswith("_1"):
            o.hide_render = True
        if not night and n in ("DECO_SumoPinballArcade_room",):
            pass

    if night:
        light("SUN", (0, 0, 50), (-14, -20, 0), 0.35, (0.6, 0.6, 1.0))
        for at in ((0.0, -12.0, 56.0), (0.0, 18.0, 56.0)):
            light("SPOT", at, (at[0], at[1], 0.0), 600000.0, (1.0, 0.92, 0.8), 95.0)
        light("POINT", (0.0, 44.0, 21.0), (0, 0, 0), 60000.0, (0.9, 0.5, 1.0))
        light("POINT", (0.0, -70.0, 10.0), (0, 0, 0), 150000.0, (0.4, 0.8, 1.0))
    else:
        light("SUN", (0, 0, 50), (-18, -26, 0), 2.2, (1.0, 0.98, 0.95))
        # The room is a closed box: lamps inside it stand in for the open sky.
        for at in ((0.0, 0.0, 70.0), (0.0, -90.0, 40.0), (90.0, 30.0, 40.0), (-90.0, 30.0, 40.0), (0.0, 100.0, 60.0), (0.0, 0.0, -20.0)):
            light("POINT", at, (0.0, 0.0, 0.0), 900000.0, (1.0, 1.0, 1.0))

    cam = bpy.data.cameras.new("Cam")
    cam.clip_start, cam.clip_end = 0.3, 900.0
    camera = bpy.data.objects.new("Cam", cam)
    sc.collection.objects.link(camera)
    sc.camera = camera
    flips = {}
    for tag in "LR":
        pivot = bpy.data.objects.get("MK_PINBALL_FLIP_%s_PIVOT" % tag).location
        rest = bpy.data.objects.get("MK_PINBALL_FLIP_%s_REST" % tag).location
        up = bpy.data.objects.get("MK_PINBALL_FLIP_%s_UP" % tag).location
        swing = math.atan2(up.y - pivot.y, up.x - pivot.x) - math.atan2(rest.y - pivot.y, rest.x - pivot.x)
        swing = (swing + math.pi) % (2 * math.pi) - math.pi
        flips[tag] = ([bpy.data.objects.get("FLIP_SumoPinballFlipper_" + tag), bpy.data.objects.get("LAMP_SumoPinballFlip_" + tag)], swing)
    for name in (ONLY or list(VIEWS)):
        key, _, pose = name.partition("+")
        if key not in VIEWS:
            continue
        pos, target, lens = VIEWS[key]
        for objs, swing in flips.values():
            for o in objs:
                if o:
                    o.rotation_euler = (0.0, 0.0, swing if pose == "up" else 0.0)
        cam.lens = lens
        camera.location = pos
        camera.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(OUT, "pinball_%s_%s.png" % (MODE, name.replace("+", "_")))
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)

main()
