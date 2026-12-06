# Preview stills of a capture-the-flag field's .blend (small CPU Cycles render), lit the way the game lights it: the scene's sun, a sky fill, the game's haze.
# Shared by CtfGolfMap_render.py and CtfForestMap_render.py; COL_ meshes are hidden, the terrain throws no shadow (as in the game).
import bpy, sys, os, math
from mathutils import Vector


def haze(mat, fog, density):
    """The game's exp2 fog, in the material: the surface gives way to the haze colour with distance from the camera."""
    nt = mat.node_tree
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    surface = out.inputs["Surface"].links[0].from_socket
    cam = nt.nodes.new("ShaderNodeCameraData")

    def math_node(op, a, b=None):
        n = nt.nodes.new("ShaderNodeMath")
        n.operation = op
        for i, v in enumerate((a, b)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                nt.links.new(v, n.inputs[i])
        return n.outputs[0]

    d = math_node("MULTIPLY", cam.outputs["View Distance"], density)
    fac = math_node("SUBTRACT", 1.0, math_node("EXPONENT", math_node("MULTIPLY", math_node("MULTIPLY", d, d), -1.0)))
    emit = nt.nodes.new("ShaderNodeEmission")
    emit.inputs["Color"].default_value = (*fog, 1.0)
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(fac, mix.inputs["Fac"])
    nt.links.new(surface, mix.inputs[1])
    nt.links.new(emit.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])


def sky(horizon, low, zenith, strength):
    world = bpy.data.worlds.new("Sky")
    world.use_nodes = True
    nt = world.node_tree
    bg = nt.nodes["Background"]
    coord = nt.nodes.new("ShaderNodeTexCoord")
    split = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = (*horizon, 1.0)
    ramp.color_ramp.elements[1].position = 0.55
    ramp.color_ramp.elements[1].color = (*zenith, 1.0)
    mid = ramp.color_ramp.elements.new(0.14)
    mid.color = (*low, 1.0)
    nt.links.new(coord.outputs["Generated"], split.inputs[0])
    nt.links.new(split.outputs["Z"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = strength
    return world


def run(prefix, views, sun_el, sun_az, sun_colour=(1.0, 0.94, 0.84), sun_energy=2.6, fog=(0.76, 0.87, 0.96), density=0.0016,
        horizon=None, low=(0.5, 0.7, 0.94), zenith=(0.2, 0.42, 0.82), sky_strength=0.9, gloss=0.12, glow=1.5, lamps=()):
    """views: {name: (camera, target, lens mm)}; args after "--": view names, res=WxH, samples=N. Writes ArtSource/Renders/<prefix>_<view>.png."""
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    base = os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), "..", ".."))
    out = os.path.join(base, "ArtSource", "Renders")
    res = next((tuple(int(v) for v in a[4:].split("x")) for a in args if a.startswith("res=")), (1600, 900))
    samples = next((int(a[8:]) for a in args if a.startswith("samples=")), 20)
    only = [a for a in args if "=" not in a]
    os.makedirs(out, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = samples
    sc.cycles.use_adaptive_sampling = False
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 2
    sc.cycles.diffuse_bounces = 1
    sc.cycles.glossy_bounces = 1
    sc.cycles.transparent_max_bounces = 8
    sc.render.threads_mode = "FIXED"
    sc.render.threads = 4
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    sc.world = sky(horizon or fog, low, zenith, sky_strength)

    mat = bpy.data.materials.get("M_CityPalette")
    next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Roughness"].default_value = 0.85

    def variant(name):
        m = mat.copy()
        m.name = name
        nt = m.node_tree
        return m, nt, next(n for n in nt.nodes if n.type == "TEX_IMAGE"), next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")

    glossy, nt, tex, bsdf = variant("M_Gloss")
    bsdf.inputs["Roughness"].default_value = gloss
    glowing, nt, tex, bsdf = variant("M_Glow")
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = glow
    for m in (mat, glossy, glowing):
        haze(m, fog, density)

    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        n = o.name
        if n.startswith("COL_"):
            o.hide_render = True
            continue
        pick = glossy if "_gloss_" in n else glowing if "_glow_" in n else None
        if pick:
            o.data.materials.clear()
            o.data.materials.append(pick)
        if "_terrain" in n or "_glow_" in n:
            o.visible_shadow = False

    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = sun_energy
    sun.color = sun_colour
    sun.angle = math.radians(1.5)
    ob = bpy.data.objects.new("Sun", sun)
    ob.rotation_euler = Vector((math.cos(sun_el) * math.sin(sun_az), math.cos(sun_el) * math.cos(sun_az), -math.sin(sun_el))).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(ob)
    for (marker, colour, energy) in lamps:
        for o in [o for o in bpy.data.objects if o.name.startswith(marker)]:
            lamp = bpy.data.lights.new("Lamp", "POINT")
            lamp.energy = energy
            lamp.color = colour
            lamp.shadow_soft_size = 0.5
            lo = bpy.data.objects.new("Lamp", lamp)
            lo.location = o.matrix_world.translation + Vector((0, 0, 0.6))
            sc.collection.objects.link(lo)

    cam = bpy.data.cameras.new("Cam")
    cam.clip_start, cam.clip_end = 0.3, 2500.0
    camera = bpy.data.objects.new("Cam", cam)
    sc.collection.objects.link(camera)
    sc.camera = camera
    for name, (pos, target, lens) in views.items():
        if only and name not in only:
            continue
        cam.lens = lens
        camera.location = pos
        camera.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(out, "%s_%s.png" % (prefix, name))
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)
