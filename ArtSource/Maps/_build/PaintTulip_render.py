# preview stills of PaintTulip.blend (small Eevee render), a check of the drawing, lit the way the game lights it:
# a high spring sun from behind the camera's left shoulder, soft blue sky fill, the game's haze in the distance; the land and the clouds throw no shadow, as in the game
#   blender -b ArtSource/Maps/PaintTulip.blend -t 4 --python ArtSource/Maps/_build/PaintTulip_render.py -- [view ...] [paint] [res=960x540] [samples=32]
# writes ArtSource/Renders/paint_tulip_<view>.png; "paint" lays a mock round's paint on the PAINT_Layer (how player paint reads on the meadow)
import bpy, sys, os, math, random
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
BASE = os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), "..", ".."))
OUT = os.path.join(BASE, "ArtSource", "Renders")
RES = next((tuple(int(v) for v in a[4:].split("x")) for a in ARGS if a.startswith("res=")), (960, 540))
SAMPLES = next((int(a[8:]) for a in ARGS if a.startswith("samples=")), 32)
PAINT = "paint" in ARGS
ONLY = [a for a in ARGS if "=" not in a and a != "paint"]
SUN_EL, SUN_AZ = math.radians(47.0), math.radians(38.0)
SUN_DIR = Vector((math.cos(SUN_EL) * math.sin(SUN_AZ), math.cos(SUN_EL) * math.cos(SUN_AZ), -math.sin(SUN_EL)))  # the way the light travels (PaintTulip.py)
FOG, FOG_DENSITY = (0.80, 0.89, 0.97), 0.0012

VIEWS = {
    # name: (camera, target, lens mm): "game" is the other paint arenas' "car" view, the chase camera's height looking up the field; "beauty" their "overview"
    "game": ((34.0, -30.0, 2.6), (-26.0, 56.0, 5.0), 20),
    "beauty": ((-64.0, -96.0, 46.0), (4.0, 24.0, 0.0), 20),
    "east": ((-12.0, -10.0, 2.4), (80.0, 2.0, 7.0), 20),
    "west": ((28.0, 4.0, 2.4), (-95.0, -8.0, 7.0), 20),
    "south": ((6.0, 28.0, 2.6), (-14.0, -120.0, 5.0), 20),
    "quay": ((6.0, 30.0, 2.4), (-16.0, 72.0, 6.0), 22),
    "mill": ((2.0, 36.0, 3.0), (-16.0, 76.0, 13.0), 24),
    "barn": ((22.0, 40.0, 3.0), (43.0, 78.0, 5.5), 30),
    "kerb": ((-36.0, -30.0, 2.0), (-48.0, -46.0, 0.8), 28),
    "centre": ((12.0, -12.0, 2.6), (0.0, 0.0, 3.2), 24),
    "stall": ((-12.0, 5.0, 2.4), (-20.5, 14.0, 1.4), 26),
    "wagon": ((13.0, -8.0, 2.4), (21.0, -15.5, 1.3), 26),
    "bridge": ((30.0, 36.0, 2.6), (46.0, 53.0, 1.2), 26),
    "dyke": ((-70.0, -70.0, 7.0), (0.0, 20.0, 2.0), 22),
    "high": ((40.0, -160.0, 100.0), (-6.0, 26.0, 0.0), 22),
    "north": ((-60.0, 150.0, 40.0), (0.0, 40.0, 0.0), 24),
    "top": ((0.0, -1.0, 205.0), (0.0, 0.0, 0.0), 28),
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
    mask_path = os.path.join(BASE, "Assets", "_Game", "Resources", "PaintMaps", "PaintTulipMask.txt")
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
    ramp.color_ramp.elements[1].position = 0.6
    ramp.color_ramp.elements[1].color = (0.22, 0.46, 0.86, 1.0)
    mid = ramp.color_ramp.elements.new(0.16)
    mid.color = (0.52, 0.72, 0.95, 1.0)
    nt.links.new(coord.outputs["Generated"], split.inputs[0])
    nt.links.new(split.outputs["Z"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 1.0
    return world

def main():
    os.makedirs(OUT, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE_NEXT"
    ee = sc.eevee
    ee.taa_render_samples = SAMPLES
    for attr, value in (("use_shadows", True), ("use_raytracing", True), ("use_gtao", True), ("shadow_ray_count", 2), ("shadow_step_count", 6)):
        if hasattr(ee, attr):
            try:
                setattr(ee, attr, value)
            except Exception:
                pass
    sc.render.threads_mode = "FIXED"
    sc.render.threads = 4
    sc.render.resolution_x, sc.render.resolution_y = RES
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    sc.world = sky()

    base = bpy.data.materials.get("M_CityPalette")
    next(n for n in base.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Roughness"].default_value = 0.85

    glow, nt, tex, bsdf = variant(base, "M_Glow")
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.4

    # the canal as CarParty/Map Water shows it: deep green-blue, the sky mirrored in it
    water = bpy.data.materials.new("M_Water")
    water.use_nodes = True
    bsdf = next(n for n in water.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (0.045, 0.16, 0.22, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.08
    bsdf.inputs["Specular IOR Level"].default_value = 1.0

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
    for attr, value in (("surface_render_method", "BLENDED"), ("blend_method", "BLEND")):
        if hasattr(layer, attr):
            try:
                setattr(layer, attr, value)
            except Exception:
                pass
    floor = bpy.data.materials.get("M_PaintTulipFloor")
    for m in (base, glow, water, floor):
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
        elif n.startswith("WATER_"):
            mat = water
        elif "_glow_" in n:
            mat = glow
        else:
            mat = None
        if mat:
            o.data.materials.clear()
            o.data.materials.append(mat)
        if "_terrain" in n or "_glow_" in n or "cloud" in n or n.startswith("PAINT_") or n.startswith("WATER_"):
            o.visible_shadow = False

    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 3.4
    sun.color = (1.0, 0.96, 0.88)
    sun.angle = math.radians(2.0)
    ob = bpy.data.objects.new("Sun", sun)
    ob.rotation_euler = SUN_DIR.to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(ob)

    cam = bpy.data.cameras.new("Cam")
    cam.clip_start, cam.clip_end = 0.3, 4000.0
    camera = bpy.data.objects.new("Cam", cam)
    sc.collection.objects.link(camera)
    sc.camera = camera
    for name, (pos, target, lens) in VIEWS.items():
        if ONLY and name not in ONLY:
            continue
        if not ONLY and name not in ("game", "beauty"):
            continue
        cam.lens = lens
        camera.location = pos
        camera.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(OUT, "paint_tulip_%s%s.png" % (name, "_paint" if PAINT else ""))
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)

main()
