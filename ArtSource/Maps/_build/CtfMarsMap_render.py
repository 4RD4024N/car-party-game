# preview stills of CtfMarsMap.blend (small CPU Cycles render), a check of the modelling, lit the way the game lights it:
# a low sun from the south over the canyon, butterscotch sky and the game's dust haze in the distance; the land beyond the rim throws no shadow, as in the game
#   blender -b ArtSource/Maps/CtfMarsMap.blend -t 4 --python ArtSource/Maps/_build/CtfMarsMap_render.py -- [view ...] [res=1600x900] [samples=24]
# writes ArtSource/Renders/ctfmars_<view>.png; Blender +x is red's half (Unity -X)
import bpy, sys, os, math
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
BASE = os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), "..", ".."))
OUT = os.path.join(BASE, "ArtSource", "Renders")
RES = next((tuple(int(v) for v in a[4:].split("x")) for a in ARGS if a.startswith("res=")), (1600, 900))
SAMPLES = next((int(a[8:]) for a in ARGS if a.startswith("samples=")), 24)
ONLY = [a for a in ARGS if "=" not in a]
SUN_EL, SUN_AZ = math.radians(31.0), math.radians(-24.0)
SUN_DIR = Vector((math.cos(SUN_EL) * math.sin(SUN_AZ), math.cos(SUN_EL) * math.cos(SUN_AZ), -math.sin(SUN_EL)))  # the way the light travels (CtfMarsMap.py)
FOG, FOG_DENSITY = (0.82, 0.56, 0.4), 0.0027  # PrototypeBuilder.CtfMars.cs

VIEWS = {
    # name: (camera, target, lens mm)
    "overview": ((-22.0, -104.0, 58.0), (0.0, 8.0, 0.0), 22),
    "top": ((0.0, -1.0, 150.0), (0.0, 0.0, 0.0), 28),
    "red": ((53.0, 3.0, 6.3), (0.0, -1.0, 1.0), 18),
    "blue": ((-53.0, -3.0, 6.3), (0.0, 1.0, 1.0), 18),
    "field": ((27.0, -12.0, 2.0), (-12.0, 9.0, 3.5), 20),
    "tube": ((23.0, 27.0, 2.0), (-20.0, 33.0, 2.6), 20),
    "lander": ((12.5, -9.5, 0.5), (0.0, 0.0, 3.4), 22),
    "arch": ((19.0, -24.0, 2.0), (-6.0, -32.5, 3.0), 20),
    "base": ((46.5, -21.0, 6.4), (64.0, 5.0, 6.0), 20),
    "foot": ((31.0, 10.0, 1.8), (48.0, -6.0, 3.5), 20),
    "rim": ((-30.0, 20.0, 5.0), (40.0, 80.0, 16.0), 24),
    "high": ((70.0, -150.0, 80.0), (-5.0, 15.0, 0.0), 22),
}

def haze(mat):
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
    d = math_node("MULTIPLY", cam.outputs["View Distance"], FOG_DENSITY)
    fac = math_node("SUBTRACT", 1.0, math_node("EXPONENT", math_node("MULTIPLY", math_node("MULTIPLY", d, d), -1.0)))
    emit = nt.nodes.new("ShaderNodeEmission")
    emit.inputs["Color"].default_value = (*FOG, 1.0)
    emit.inputs["Strength"].default_value = 1.0
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(fac, mix.inputs["Fac"])
    nt.links.new(surface, mix.inputs[1])
    nt.links.new(emit.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])

def variant(base, name):
    m = base.copy()
    m.name = name
    nt = m.node_tree
    return m, nt, next(n for n in nt.nodes if n.type == "TEX_IMAGE"), next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")

def sky():
    world = bpy.data.worlds.new("Sky")
    world.use_nodes = True
    nt = world.node_tree
    bg = nt.nodes["Background"]
    coord = nt.nodes.new("ShaderNodeTexCoord")
    split = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = (*FOG, 1.0)
    ramp.color_ramp.elements[1].position = 0.6
    ramp.color_ramp.elements[1].color = (0.5, 0.34, 0.3, 1.0)
    mid = ramp.color_ramp.elements.new(0.16)
    mid.color = (0.74, 0.5, 0.38, 1.0)
    nt.links.new(coord.outputs["Generated"], split.inputs[0])
    nt.links.new(split.outputs["Z"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 0.85
    return world

def main():
    os.makedirs(OUT, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = SAMPLES
    sc.cycles.use_adaptive_sampling = False
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 2
    sc.cycles.diffuse_bounces = 1
    sc.cycles.glossy_bounces = 1
    sc.cycles.transparent_max_bounces = 8
    sc.render.threads_mode = "FIXED"
    sc.render.threads = 4
    sc.render.resolution_x, sc.render.resolution_y = RES
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    sc.world = sky()

    base = bpy.data.materials.get("M_CityPalette")
    next(n for n in base.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Roughness"].default_value = 0.9

    glow, nt, tex, bsdf = variant(base, "M_Glow")
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 2.2

    gloss, nt, tex, bsdf = variant(base, "M_Gloss")
    bsdf.inputs["Roughness"].default_value = 0.16
    bsdf.inputs["Metallic"].default_value = 0.2
    for m in (base, glow, gloss):
        haze(m)

    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        n = o.name
        if n.startswith("COL_"):
            o.hide_render = True
            continue
        mat = glow if "_glow_" in n else gloss if "_gloss_" in n else None
        if mat:
            o.data.materials.clear()
            o.data.materials.append(mat)
        if "_terrain" in n or "_glow_" in n:
            o.visible_shadow = False

    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 3.1
    sun.color = (1.0, 0.86, 0.7)
    sun.angle = math.radians(2.0)
    ob = bpy.data.objects.new("Sun", sun)
    ob.rotation_euler = SUN_DIR.to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(ob)

    cam = bpy.data.cameras.new("Cam")
    cam.clip_start, cam.clip_end = 0.3, 2500.0
    camera = bpy.data.objects.new("Cam", cam)
    sc.collection.objects.link(camera)
    sc.camera = camera
    for name, (pos, target, lens) in VIEWS.items():
        if ONLY and name not in ONLY:
            continue
        cam.lens = lens
        camera.location = pos
        camera.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(OUT, "ctfmars_%s.png" % name)
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)

main()
