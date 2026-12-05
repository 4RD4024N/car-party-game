# preview stills of PaintIceLake.blend (small CPU Cycles render), a check of the drawing, lit the way the game lights it:
# a low afternoon sun from over the open lake, blue sky fill, the game's haze in the distance; the terrain throws no shadow, as in the game
#   blender -b ArtSource/Maps/PaintIceLake.blend -t 6 --python ArtSource/Maps/_build/PaintIceLake_render.py -- [view ...] [paint] [res=1600x900] [samples=24]
# writes ArtSource/Renders/painticelake_<view>.png; "paint" lays a mock round's paint on the PAINT_Layer (how player paint reads on the ice)
import bpy, sys, os, math, random
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
BASE = os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), "..", ".."))
OUT = os.path.join(BASE, "ArtSource", "Renders")
RES = next((tuple(int(v) for v in a[4:].split("x")) for a in ARGS if a.startswith("res=")), (1600, 900))
SAMPLES = next((int(a[8:]) for a in ARGS if a.startswith("samples=")), 24)
PAINT = "paint" in ARGS
ONLY = [a for a in ARGS if "=" not in a and a != "paint"]
SUN_EL, SUN_AZ = math.radians(33.0), math.radians(50.0)
SUN_DIR = Vector((math.cos(SUN_EL) * math.sin(SUN_AZ), math.cos(SUN_EL) * math.cos(SUN_AZ), -math.sin(SUN_EL)))  # the way the light travels (PaintIceLake.py)
FOG, FOG_DENSITY = (0.80, 0.88, 0.96), 0.0011  # PrototypeBuilder.PaintIceLake.cs

VIEWS = {
    # name: (camera, target, lens mm, hidden name parts)
    "overview": ((-60.0, -92.0, 44.0), (8.0, 22.0, 0.0), 20, ()),
    "car": ((26.0, -34.0, 2.4), (-16.0, 66.0, 6.0), 20, ()),
    "east": ((-10.0, -12.0, 2.4), (80.0, 8.0, 9.0), 20, ()),
    "west": ((30.0, 2.0, 2.4), (-95.0, -6.0, 11.0), 20, ()),
    "lift": ((-60.0, 10.0, 12.0), (-200.0, 55.0, 40.0), 28, ()),
    "south": ((6.0, 30.0, 2.6), (-14.0, -120.0, 6.0), 20, ()),
    "close": ((20.0, 37.0, 3.2), (37.0, 58.0, 1.4), 24, ()),
    "fire": ((9.0, -8.0, 2.6), (-2.0, 2.0, 1.4), 24, ()),
    "hut": ((13.0, 4.0, 2.2), (23.5, 14.0, 1.5), 26, ()),
    "village": ((8.0, 28.0, 3.0), (-8.0, 72.0, 4.0), 24, ()),
    "boat": ((10.0, 40.0, 2.6), (-3.0, 54.0, 0.8), 24, ()),
    "tower": ((-24.0, -8.0, 2.6), (-66.0, 13.0, 8.0), 24, ()),
    "igloo": ((4.0, -30.0, 2.6), (18.0, -53.0, 1.8), 24, ()),
    "high": ((40.0, -150.0, 95.0), (-10.0, 20.0, 0.0), 22, ()),
    "top": ((0.0, -1.0, 205.0), (0.0, 0.0, 0.0), 28, ()),
}

SLOTS = [(0.84, 0.12, 0.10), (0.42, 0.68, 0.88), (0.98, 0.80, 0.12), (0.12, 0.52, 0.24), (0.44, 0.06, 0.30), (0.96, 0.46, 0.06), (0.00, 0.50, 0.62), (0.93, 0.92, 0.88)]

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

def mock_paint():
    """A round half played: each paint's wandering trail over the 40 x 40 cells, 4 texels a cell, as PaintMode draws it."""
    n, t = 40, 4
    cells = [[0] * n for _ in range(n)]
    rnd = random.Random(5)
    for p in range(8):
        a = math.radians(22.5 + p * 45.0)
        x, z, h = 20 + 12.4 * math.sin(a), 20 + 12.4 * math.cos(a), a + math.pi
        for _ in range(170):
            h += rnd.uniform(-0.45, 0.45)
            x, z = x + math.cos(h) * 0.7, z + math.sin(h) * 0.7
            if not (1 < x < n - 1 and 1 < z < n - 1):
                h += math.pi * 0.6
                x, z = min(n - 2, max(1, x)), min(n - 2, max(1, z))
            for dz in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    if dx * dx + dz * dz <= 1:
                        cells[int(z) + dz][int(x) + dx] = p + 1
    mask_path = os.path.join(BASE, "Assets", "_Game", "Resources", "PaintMaps", "PaintIceLakeMask.txt")
    rows = open(mask_path).read().split("\n")
    img = bpy.data.images.new("MockPaint", n * t, n * t, alpha=True)
    px = [0.0] * (n * t * n * t * 4)
    for z in range(n * t):
        for x in range(n * t):
            c = cells[z // t][x // t]
            if c and rows[z // t][x // t] != "#":
                g = rnd.uniform(0.9, 1.0)
                i = (z * n * t + x) * 4
                r, gg, b = SLOTS[c - 1]
                px[i:i + 4] = [r * g, gg * g, b * g, 1.0]
    img.pixels = px
    img.update()
    img.pack()
    img.colorspace_settings.name = "sRGB"
    return img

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
    ramp.color_ramp.elements[1].position = 0.55
    ramp.color_ramp.elements[1].color = (0.2, 0.42, 0.82, 1.0)
    mid = ramp.color_ramp.elements.new(0.14)
    mid.color = (0.5, 0.7, 0.94, 1.0)
    nt.links.new(coord.outputs["Generated"], split.inputs[0])
    nt.links.new(split.outputs["Z"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 0.9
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
    sc.cycles.transparent_max_bounces = 16
    sc.render.threads_mode = "FIXED"
    sc.render.threads = 6
    sc.render.resolution_x, sc.render.resolution_y = RES
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    sc.world = sky()

    base = bpy.data.materials.get("M_CityPalette")
    next(n for n in base.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Roughness"].default_value = 0.85

    glow, nt, tex, bsdf = variant(base, "M_Glow")
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.5

    gloss, nt, tex, bsdf = variant(base, "M_Gloss")
    bsdf.inputs["Roughness"].default_value = 0.14

    ice, nt, tex, bsdf = variant(base, "M_Ice")
    bsdf.inputs["Roughness"].default_value = 0.3

    layer = bpy.data.materials.new("M_PaintLayer")
    layer.use_nodes = True
    nt = layer.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = 0.5
    if PAINT:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = mock_paint()
        tex.interpolation = "Linear"
        tex.extension = "EXTEND"
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        nt.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])
    else:
        bsdf.inputs["Alpha"].default_value = 0.0
    for m in (base, glow, gloss, ice):
        haze(m)

    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        n = o.name
        if n.startswith("COL_"):
            o.hide_render = True
            continue
        if n.startswith("PAINT_"):
            mat = layer
        elif "_glow_" in n:
            mat = glow
        elif "_gloss_" in n:
            mat = gloss
        elif "_ice_" in n:
            mat = ice
        else:
            mat = None
        if mat:
            o.data.materials.clear()
            o.data.materials.append(mat)
        if "_terrain" in n or "_glow_" in n or n.startswith("PAINT_"):
            o.visible_shadow = False

    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 2.3
    sun.color = (1.0, 0.94, 0.84)
    sun.angle = math.radians(1.5)
    ob = bpy.data.objects.new("Sun", sun)
    ob.rotation_euler = SUN_DIR.to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(ob)
    fire = next((o for o in bpy.data.objects if o.name == "MK_FIRE"), None)
    if fire:
        lamp = bpy.data.lights.new("Fire", "POINT")
        lamp.energy = 2600.0
        lamp.color = (1.0, 0.55, 0.2)
        lamp.shadow_soft_size = 0.6
        lo = bpy.data.objects.new("Fire", lamp)
        lo.location = fire.matrix_world.translation + Vector((0, 0, 0.6))
        sc.collection.objects.link(lo)

    cam = bpy.data.cameras.new("Cam")
    cam.clip_start, cam.clip_end = 0.3, 2500.0
    camera = bpy.data.objects.new("Cam", cam)
    sc.collection.objects.link(camera)
    sc.camera = camera
    for name, (pos, target, lens, hide) in VIEWS.items():
        if ONLY and name not in ONLY:
            continue
        cam.lens = lens
        camera.location = pos
        camera.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
        for o in bpy.data.objects:
            if o.type == "MESH" and not o.name.startswith("COL_"):
                o.hide_render = any(h in o.name for h in hide)
        sc.render.filepath = os.path.join(OUT, "painticelake_%s%s.png" % (name, "_paint" if PAINT else ""))
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)

main()
