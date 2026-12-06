# preview stills of PaintGraffiti.blend (small Eevee renders), a check of the drawing, lit the way the game should light it:
# a high early-afternoon sun from the south-west, blue sky fill, a light city haze in the distance; the far city throws no shadow
#   blender -b --factory-startup ArtSource/Maps/PaintGraffiti.blend -t 4 --python ArtSource/Maps/_build/PaintGraffiti_render.py -- [view ...] [paint] [res=960x540] [cycles]
# writes ArtSource/Renders/paint_graffiti_<view>.png; "paint" lays a mock round's paint on the PAINT_Layer (how player paint reads on the concrete)
# "game*" views stand where ChaseCamera stands: 9 m behind a car and 4 m up, looking at a point 1 m over it, 60 degrees tall
import bpy, sys, os, math, random
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
BASE = os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), "..", ".."))
OUT = os.path.join(BASE, "ArtSource", "Renders")
RES = next((tuple(int(v) for v in a[4:].split("x")) for a in ARGS if a.startswith("res=")), (960, 540))
PAINT = "paint" in ARGS
CYCLES = "cycles" in ARGS
ONLY = [a for a in ARGS if "=" not in a and a not in ("paint", "cycles")]
SUN_EL, SUN_AZ = math.radians(52.0), math.radians(25.0)
SUN_DIR = Vector((math.cos(SUN_EL) * math.sin(SUN_AZ), math.cos(SUN_EL) * math.cos(SUN_AZ), -math.sin(SUN_EL)))  # the way the light travels (PaintGraffiti.py)
FOG, FOG_DENSITY = (0.76, 0.86, 0.96), 0.0024

def chase(x, y, heading_deg):
    """ChaseCamera behind a car at (x, y) heading that way (degrees from +x toward +y): (camera, target, lens, hidden, the car)."""
    h = Vector((math.cos(math.radians(heading_deg)), math.sin(math.radians(heading_deg)), 0.0))
    p = Vector((x, y, 0.0))
    return (tuple(p - h * 9.0 + Vector((0, 0, 4.0))), tuple(p + Vector((0, 0, 1.0))), "game", (), (x, y, heading_deg))

VIEWS = {
    # name: (camera, target, lens mm or "game", hidden name parts[, car])
    "game": chase(-10.0, -33.0, 48.0),
    "game_n": chase(4.0, 30.0, 82.0),
    "game_e": chase(34.0, -6.0, 10.0),
    "game_w": chase(-36.0, 8.0, 172.0),
    "game_s": chase(-6.0, -40.0, -75.0),
    "game_c": chase(-16.0, -11.0, 35.0),
    "beauty": ((-70.0, -92.0, 46.0), (8.0, 8.0, 0.0), 22, ()),
    "beauty2": ((84.0, -70.0, 34.0), (-6.0, 6.0, 0.0), 22, ()),
    "low": ((-46.0, -46.0, 7.0), (30.0, 40.0, 4.0), 20, ()),
    "edge": ((34.0, 36.0, 2.6), (58.0, 66.0, 3.2), 22, ()),
    "can": ((-11.0, -12.0, 3.0), (0.0, 0.0, 3.6), 22, ()),
    "gate": ((0.0, -30.0, 3.0), (0.0, -70.0, 5.0), 22, ()),
    "street": ((-40.0, -79.0, 3.0), (40.0, -74.0, 4.0), 22, ()),
    "pipe": ((-44.0, -10.0, 9.0), (-66.0, 3.0, 3.0), 24, ()),
    "pool": ((44.0, -10.0, 8.0), (66.0, 3.0, 3.0), 24, ()),
    "yard": ((6.0, 42.0, 7.0), (22.0, 66.0, 3.5), 24, ()),
    "high": ((-30.0, -170.0, 110.0), (0.0, 0.0, 0.0), 24, ()),
    "top": ((0.0, -1.0, 235.0), (0.0, 0.0, 0.0), 28, ()),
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
    mask_path = os.path.join(BASE, "Assets", "_Game", "Resources", "PaintMaps", "PaintGraffitiMask.txt")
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
    ramp.color_ramp.elements[1].color = (0.16, 0.4, 0.86, 1.0)
    mid = ramp.color_ramp.elements.new(0.16)
    mid.color = (0.42, 0.66, 0.95, 1.0)
    nt.links.new(coord.outputs["Generated"], split.inputs[0])
    nt.links.new(split.outputs["Z"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 1.0
    return world

def proxy_car(x, y, heading_deg):
    """A stand-in for a player's car (4.4 x 1.9 x 1.3 m), for scale in the game views."""
    me = bpy.data.meshes.new("ProxyCar")
    V = []
    for (x0, x1, y0, y1, z0, z1) in ((-2.2, 2.2, -0.95, 0.95, 0.3, 0.85), (-1.3, 0.9, -0.82, 0.82, 0.85, 1.32)):
        V += [(xx, yy, zz) for zz in (z0, z1) for yy in (y0, y1) for xx in (x0, x1)]
    F = []
    for k in (0, 8):
        F += [(k, k + 1, k + 3, k + 2), (k + 4, k + 6, k + 7, k + 5), (k, k + 4, k + 5, k + 1), (k + 2, k + 3, k + 7, k + 6), (k, k + 2, k + 6, k + 4), (k + 1, k + 5, k + 7, k + 3)]
    me.from_pydata(V, [], F)
    m = bpy.data.materials.new("M_ProxyCar")
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (0.02, 0.32, 0.9, 1.0)
    b.inputs["Roughness"].default_value = 0.3
    me.materials.append(m)
    ob = bpy.data.objects.new("ProxyCar", me)
    ob.location = (x, y, 0.0)
    ob.rotation_euler = (0, 0, math.radians(heading_deg))
    bpy.context.scene.collection.objects.link(ob)
    return ob

def main():
    os.makedirs(OUT, exist_ok=True)
    sc = bpy.context.scene
    if CYCLES:
        sc.render.engine = "CYCLES"
        sc.cycles.device = "CPU"
        sc.cycles.samples = 24
        sc.cycles.use_adaptive_sampling = False
        sc.cycles.use_denoising = True
        sc.cycles.max_bounces = 2
        sc.cycles.transparent_max_bounces = 16
    else:
        try:
            sc.render.engine = "BLENDER_EEVEE"
        except TypeError:
            sc.render.engine = "BLENDER_EEVEE_NEXT"
        ee = sc.eevee
        for key, val in (("taa_render_samples", 24), ("use_shadows", True), ("use_raytracing", False), ("shadow_ray_count", 2), ("shadow_step_count", 6), ("use_gtao", True)):
            if hasattr(ee, key):
                setattr(ee, key, val)
    sc.render.threads_mode = "FIXED"
    sc.render.threads = 4
    sc.render.resolution_x, sc.render.resolution_y = RES
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    sc.world = sky()

    base = bpy.data.materials.get("M_CityPalette")
    next(n for n in base.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Roughness"].default_value = 0.85
    for n in base.node_tree.nodes:
        if n.type == "TEX_IMAGE":
            n.interpolation = "Closest"

    glow, nt, tex, bsdf = variant(base, "M_Glow")
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.5

    gloss, nt, tex, bsdf = variant(base, "M_Gloss")
    bsdf.inputs["Roughness"].default_value = 0.16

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
        if hasattr(layer, "surface_render_method"):
            layer.surface_render_method = "DITHERED"
    mats = [base, glow, gloss] + [m for m in bpy.data.materials if m.name in ("M_PaintGraffitiMurals", "M_PaintGraffitiFloor")]
    for m in mats:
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
        else:
            mat = None
        if mat:
            o.data.materials.clear()
            o.data.materials.append(mat)
        if "_shell_" in n or "_glow_" in n or n.startswith("PAINT_"):
            o.visible_shadow = False

    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 2.9
    sun.color = (1.0, 0.96, 0.88)
    sun.angle = math.radians(1.5)
    ob = bpy.data.objects.new("Sun", sun)
    ob.rotation_euler = SUN_DIR.to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(ob)

    cam = bpy.data.cameras.new("Cam")
    cam.clip_start, cam.clip_end = 0.3, 2500.0
    camera = bpy.data.objects.new("Cam", cam)
    sc.collection.objects.link(camera)
    sc.camera = camera
    for name, view in VIEWS.items():
        if ONLY and name not in ONLY:
            continue
        pos, target, lens, hide = view[:4]
        if lens == "game":
            cam.sensor_fit = "VERTICAL"
            cam.sensor_height = 24.0
            cam.lens = 12.0 / math.tan(math.radians(30.0))
        else:
            cam.sensor_fit = "AUTO"
            cam.lens = lens
        camera.location = pos
        camera.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
        car = proxy_car(*view[4]) if len(view) > 4 else None
        for o in bpy.data.objects:
            if o.type == "MESH" and not o.name.startswith("COL_"):
                o.hide_render = any(h in o.name for h in hide) or (o.name.startswith("PAINT_") and not PAINT)
        sc.render.filepath = os.path.join(OUT, "paint_graffiti_%s%s.png" % (name, "_paint" if PAINT else ""))
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)
        if car:
            bpy.data.objects.remove(car)

main()
