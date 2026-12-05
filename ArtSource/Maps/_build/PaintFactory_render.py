# preview stills of PaintFactory.blend (small CPU Cycles render), a check of the drawing, lit the way the game lights it:
# the hall's shell throws no shadow, so the sun through the sawtooth lights the whole floor and only the props shade it
#   blender -b ArtSource/Maps/PaintFactory.blend -t 6 --python ArtSource/Maps/_build/PaintFactory_render.py -- [view ...] [paint] [res=1600x900] [samples=24]
# writes ArtSource/Renders/paintfactory_<view>.png; "paint" lays a mock round's paint on the PAINT_Layer (how player paint reads on the floor)
import bpy, sys, os, math, random
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
BASE = os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), "..", ".."))
OUT = os.path.join(BASE, "ArtSource", "Renders")
RES = next((tuple(int(v) for v in a[4:].split("x")) for a in ARGS if a.startswith("res=")), (1600, 900))
SAMPLES = next((int(a[8:]) for a in ARGS if a.startswith("samples=")), 24)
PAINT = "paint" in ARGS
ONLY = [a for a in ARGS if "=" not in a and a != "paint"]
SUN_EL = math.radians(55.0)
SUN_DIR = Vector((0, math.cos(SUN_EL), -math.sin(SUN_EL)))  # the way the light travels (PaintFactory.py)

VIEWS = {
    # name: (camera, target, lens mm, hidden name parts)
    "overview": ((-46.0, -57.0, 19.0), (14.0, 18.0, 2.0), 16, ()),
    "car": ((4.0, -34.0, 2.3), (2.0, 60.0, 10.0), 20, ()),
    "corner": ((27.0, 24.0, 2.6), (59.0, 59.0, 8.5), 22, ()),
    "close": ((43.0, 38.0, 4.5), (58.0, 57.0, 6.0), 26, ()),
    "south": ((8.0, 8.0, 2.4), (-26.0, -70.0, 6.0), 20, ()),
    "east": ((-30.0, -12.0, 2.4), (75.0, 6.0, 11.0), 20, ()),
    "west": ((20.0, 6.0, 2.4), (-75.0, -8.0, 9.0), 20, ()),
    "tub": ((6.0, -4.0, 3.2), (19.5, 19.5, 2.4), 24, ()),
    "up": ((-20.0, -44.0, 2.0), (6.0, -4.0, 26.0), 16, ()),
    "top": ((0.0, -1.0, 175.0), (0.0, 0.0, 0.0), 44, ("_shell_roof", "_shell_truss", "_glow_skylight", "_rays", "_lamps", "_crane", "_pipes", "_sway_")),
}

SLOTS = [(0.84, 0.12, 0.10), (0.42, 0.68, 0.88), (0.98, 0.80, 0.12), (0.12, 0.52, 0.24), (0.44, 0.06, 0.30), (0.96, 0.46, 0.06), (0.00, 0.50, 0.62), (0.93, 0.92, 0.88)]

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
    img = bpy.data.images.new("MockPaint", n * t, n * t, alpha=True)
    px = [0.0] * (n * t * n * t * 4)
    for z in range(n * t):
        for x in range(n * t):
            c = cells[z // t][x // t]
            if c:
                g = rnd.uniform(0.9, 1.0)
                i = (z * n * t + x) * 4
                r, gg, b = SLOTS[c - 1]
                px[i:i + 4] = [r * g, gg * g, b * g, 1.0]
    img.pixels = px
    img.update()
    img.pack()
    img.colorspace_settings.name = "sRGB"
    return img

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
    world = bpy.data.worlds.new("Hall")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.62, 0.56, 0.5, 1.0)
    bg.inputs["Strength"].default_value = 0.4
    sc.world = world

    base = bpy.data.materials.get("M_CityPalette")
    next(n for n in base.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Roughness"].default_value = 0.85

    glow, nt, tex, bsdf = variant(base, "M_Glow")
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 2.6

    gloss, nt, tex, bsdf = variant(base, "M_Gloss")
    bsdf.inputs["Roughness"].default_value = 0.12
    bsdf.inputs["Coat Weight"].default_value = 0.6

    rays = bpy.data.materials.new("M_Rays")
    rays.use_nodes = True
    nt = rays.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    mix = nt.nodes.new("ShaderNodeMixShader")
    clear = nt.nodes.new("ShaderNodeBsdfTransparent")
    emit = nt.nodes.new("ShaderNodeEmission")
    emit.inputs["Color"].default_value = (1.0, 0.9, 0.68, 1.0)
    emit.inputs["Strength"].default_value = 1.6
    col = nt.nodes.new("ShaderNodeVertexColor")
    col.layer_name = "Col"
    gain = nt.nodes.new("ShaderNodeMath")
    gain.operation = "MULTIPLY"
    gain.inputs[1].default_value = 0.11
    nt.links.new(col.outputs["Alpha"], gain.inputs[0])
    nt.links.new(gain.outputs[0], mix.inputs["Fac"])
    nt.links.new(clear.outputs[0], mix.inputs[1])
    nt.links.new(emit.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])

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

    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        n = o.name
        if n.startswith("COL_"):
            o.hide_render = True
            continue
        if n.startswith("PAINT_"):
            mat = layer
        elif n.endswith("_rays"):
            mat = rays
        elif "_glow_" in n:
            mat = glow
        elif "_gloss_" in n:
            mat = gloss
        else:
            mat = None
        if mat:
            o.data.materials.clear()
            o.data.materials.append(mat)
        if "_shell_" in n or "_glow_" in n or n.endswith("_rays") or n.startswith("PAINT_"):
            o.visible_shadow = False
            o.visible_diffuse = False
        if n.endswith("_rays"):
            o.visible_glossy = False

    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 2.1
    sun.color = (1.0, 0.9, 0.74)
    sun.angle = math.radians(2.0)
    ob = bpy.data.objects.new("Sun", sun)
    ob.rotation_euler = SUN_DIR.to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(ob)
    for o in list(bpy.data.objects):
        if o.name.startswith("MK_LAMP_"):
            lamp = bpy.data.lights.new("Lamp", "POINT")
            lamp.energy = 22000.0
            lamp.color = (1.0, 0.8, 0.52)
            lamp.shadow_soft_size = 2.0
            lo = bpy.data.objects.new("Lamp_" + o.name, lamp)
            lo.location = o.matrix_world.translation
            sc.collection.objects.link(lo)

    cam = bpy.data.cameras.new("Cam")
    cam.clip_start, cam.clip_end = 0.3, 1000.0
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
        sc.render.filepath = os.path.join(OUT, "paintfactory_%s%s.png" % (name, "_paint" if PAINT else ""))
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)

main()
