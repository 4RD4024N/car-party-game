"""
Renders the game's particle textures in Blender (headless): volumetric flipbooks (smoke puff, fireball explosion,
boost fire) with Cycles, and the small procedural sprites (spark, flare, shockwave ring, tyre tread) with numpy.

    blender -b --factory-startup --python Tools/fx/render_fx.py -- <out_dir> [work_dir] [only,names]

Flipbooks are laid out the way Unity's Texture Sheet Animation reads them: frame 0 top-left, rows left to right,
top to bottom. Alpha-blended sheets are straight RGBA; the additive ones are premultiplied onto black (alpha 1).
"""
import math
import os
import sys

import bpy
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0] if argv else "fx_out")
WORK = os.path.abspath(argv[1] if len(argv) > 1 else os.path.join(OUT, "_frames"))
ONLY = set(argv[2].split(",")) if len(argv) > 2 and argv[2] else None
os.makedirs(OUT, exist_ok=True)
os.makedirs(WORK, exist_ok=True)


# ============================================================ scene

def setup_scene(res):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = kind
            prefs.get_devices()
            if any(d.type == kind for d in prefs.devices):
                for d in prefs.devices:
                    d.use = d.type == kind
                scene.cycles.device = "GPU"
                break
        except TypeError:
            continue
    scene.cycles.samples = 384
    scene.cycles.use_denoising = True
    scene.cycles.volume_bounces = 2
    scene.cycles.transparent_max_bounces = 16
    scene.cycles.volume_step_rate = 0.25
    scene.cycles.volume_preview_step_rate = 0.5
    scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "16"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"

    world = bpy.data.worlds.new("World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.66, 0.68, 0.72, 1)
    bg.inputs["Strength"].default_value = 1.0

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = 2.0
    cam = bpy.data.objects.new("Cam", cam_data)
    cam.location = (0, -6, 0)
    cam.rotation_euler = (math.radians(90), 0, 0)
    scene.collection.objects.link(cam)
    scene.camera = cam

    sun_data = bpy.data.lights.new("Sun", "SUN")
    sun_data.energy = 6.0
    sun_data.angle = math.radians(12)
    sun = bpy.data.objects.new("Sun", sun_data)
    sun.rotation_euler = (math.radians(-35), math.radians(-30), 0)  # from above, front-left
    scene.collection.objects.link(sun)

    bpy.ops.mesh.primitive_cube_add(size=2.0)
    domain = bpy.context.active_object
    domain.name = "Domain"
    return scene, domain


class Graph:
    def __init__(self, material):
        material.use_nodes = True
        self.tree = material.node_tree
        self.nodes = self.tree.nodes
        self.nodes.clear()
        self.out = self.nodes.new("ShaderNodeOutputMaterial")

    def node(self, kind, **props):
        n = self.nodes.new(kind)
        for k, v in props.items():
            setattr(n, k, v)
        return n

    def link(self, a, b):
        self.tree.links.new(a, b)

    def math(self, op, a, b=None, clamp=False):
        n = self.node("ShaderNodeMath", operation=op, use_clamp=clamp)
        for i, v in enumerate((a, b)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                self.link(v, n.inputs[i])
        return n.outputs[0]

    def value(self, v):
        n = self.node("ShaderNodeValue")
        n.outputs[0].default_value = v
        return n


def build_volume(domain, fire):
    """The volume: a noisy, domain-warped ball, eroded over time; for fire also a heat field glowing through a ramp.
    Returns the per-frame parameter nodes."""
    mat = bpy.data.materials.new("Vol")
    domain.data.materials.append(mat)
    g = Graph(mat)
    p = {name: g.value(0.0) for name in ("R", "W", "Erode", "Amp", "Density", "HeatCut", "Emit", "Albedo", "Warp", "Scale")}

    coord = g.node("ShaderNodeTexCoord").outputs["Object"]
    # Domain warp: a low-frequency colour noise pushes the lookup around, so the silhouette billows.
    warp_noise = g.node("ShaderNodeTexNoise", noise_dimensions="4D")
    warp_noise.inputs["Scale"].default_value = 1.4
    warp_noise.inputs["Detail"].default_value = 2.0
    g.link(coord, warp_noise.inputs["Vector"])
    g.link(p["W"].outputs[0], warp_noise.inputs["W"])
    centred = g.node("ShaderNodeVectorMath", operation="SUBTRACT")
    g.link(warp_noise.outputs["Color"], centred.inputs[0])
    centred.inputs[1].default_value = (0.5, 0.5, 0.5)
    scaled = g.node("ShaderNodeVectorMath", operation="SCALE")
    g.link(centred.outputs[0], scaled.inputs[0])
    g.link(p["Warp"].outputs[0], scaled.inputs["Scale"])
    warped = g.node("ShaderNodeVectorMath", operation="ADD")
    g.link(coord, warped.inputs[0])
    g.link(scaled.outputs[0], warped.inputs[1])

    noise = g.node("ShaderNodeTexNoise", noise_dimensions="4D")
    noise.inputs["Detail"].default_value = 9.0
    noise.inputs["Roughness"].default_value = 0.58
    noise.inputs["Distortion"].default_value = 0.15
    g.link(warped.outputs[0], noise.inputs["Vector"])
    g.link(p["W"].outputs[0], noise.inputs["W"])
    g.link(p["Scale"].outputs[0], noise.inputs["Scale"])

    length = g.node("ShaderNodeVectorMath", operation="LENGTH")
    g.link(warped.outputs[0], length.inputs[0])
    shape = g.math("SUBTRACT", 1.0, g.math("DIVIDE", length.outputs["Value"], p["R"].outputs[0]))
    n_centred = g.math("SUBTRACT", noise.outputs["Fac"], 0.5)
    field = g.math("SUBTRACT", g.math("ADD", shape, g.math("MULTIPLY", n_centred, p["Amp"].outputs[0])), p["Erode"].outputs[0])

    ramp_d = g.node("ShaderNodeMapRange", clamp=True)
    g.link(field, ramp_d.inputs["Value"])
    ramp_d.inputs["From Min"].default_value = 0.0
    ramp_d.inputs["From Max"].default_value = 0.32
    density = g.math("MULTIPLY", g.math("POWER", ramp_d.outputs[0], 1.4), p["Density"].outputs[0])

    vol = g.node("ShaderNodeVolumePrincipled")
    g.link(density, vol.inputs["Density"])
    albedo = g.node("ShaderNodeCombineColor")
    for i in range(3):
        g.link(p["Albedo"].outputs[0], albedo.inputs[i])
    g.link(albedo.outputs[0], vol.inputs["Color"])
    vol.inputs["Anisotropy"].default_value = 0.25

    if fire:
        heat_field = g.math("SUBTRACT", g.math("ADD", g.math("MULTIPLY", shape, 1.35),
                                               g.math("MULTIPLY", n_centred, 2.2)), p["HeatCut"].outputs[0])
        ramp_h = g.node("ShaderNodeMapRange", clamp=True)
        g.link(heat_field, ramp_h.inputs["Value"])
        ramp_h.inputs["From Min"].default_value = 0.0
        ramp_h.inputs["From Max"].default_value = 0.45
        heat = ramp_h.outputs[0]
        ramp = g.node("ShaderNodeValToRGB")
        cr = ramp.color_ramp
        cr.elements[0].position, cr.elements[0].color = 0.0, (0, 0, 0, 1)
        cr.elements[1].position, cr.elements[1].color = 1.0, (1.0, 0.82, 0.45, 1)
        for pos, col in ((0.18, (0.35, 0.03, 0.0, 1)), (0.45, (1.0, 0.24, 0.01, 1)), (0.75, (1.0, 0.5, 0.08, 1))):
            e = cr.elements.new(pos)
            e.color = col
        g.link(heat, ramp.inputs["Fac"])
        g.link(ramp.outputs["Color"], vol.inputs["Emission Color"])
        g.link(g.math("MULTIPLY", g.math("POWER", heat, 1.6), p["Emit"].outputs[0]), vol.inputs["Emission Strength"])

    g.link(vol.outputs[0], g.out.inputs["Volume"])
    return {k: v.outputs[0] for k, v in p.items()}


def ease_out(t, k=3):
    return 1 - (1 - t) ** k


# Per-effect parameters over the sheet's life (t 0..1).
EFFECTS = {
    # A puff of tyre/engine smoke: soft, white, swelling a little and wearing away from the edges.
    "T_SmokePuff": dict(cols=4, rows=4, res=256, fire=False, additive=False, params=lambda t: dict(
        R=0.7 + 0.2 * ease_out(t, 2), W=t * 0.9, Erode=-0.05 + 0.62 * t ** 1.5, Amp=2.6, Density=3.2 * (1 - 0.4 * t),
        HeatCut=9, Emit=0, Albedo=0.95, Warp=0.6, Scale=2.6)),
    # An explosion: a white-hot ball bursting out, cooling through orange into thick sooty smoke that thins away.
    "T_Explosion": dict(cols=6, rows=6, res=256, fire=True, additive=False, params=lambda t: dict(
        R=0.45 + 0.45 * ease_out(t, 3), W=t * 1.3, Erode=-0.05 + 0.72 * t ** 2.0, Amp=2.4, Density=8.0 * (1 - 0.5 * t),
        HeatCut=-0.3 + 2.0 * t ** 0.9, Emit=5.0 * (1 - t) ** 1.3, Albedo=0.38 + 0.35 * t, Warp=0.6, Scale=2.2)),
    # Licks of fire for the boost flame and burning: emission only, added over the scene.
    "T_Fire": dict(cols=4, rows=4, res=256, fire=True, additive=True, params=lambda t: dict(
        R=0.55 + 0.35 * ease_out(t, 2), W=t * 1.1, Erode=0.0 + 0.6 * t ** 1.3, Amp=2.4, Density=3.0,
        HeatCut=-0.2 + 1.15 * t, Emit=2.6 * (1 - 0.4 * t), Albedo=0.0, Warp=0.7, Scale=2.8)),
}


def read_png(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]  # top-down
    bpy.data.images.remove(img)
    return px


def write_png(path, rgba):
    h, w = rgba.shape[:2]
    img = bpy.data.images.new("out", w, h, alpha=True, float_buffer=False)
    img.alpha_mode = "STRAIGHT"
    img.pixels[:] = np.clip(rgba[::-1], 0, 1).astype(np.float32).ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    print("[fx] wrote", path, f"{w}x{h}")


def edge_mask(res):
    """1 inside, fading to 0 at a frame's edge, so nothing bleeds into the next frame."""
    y, x = np.mgrid[0:res, 0:res].astype(np.float32)
    r = np.hypot((x + 0.5) / res * 2 - 1, (y + 0.5) / res * 2 - 1)
    return np.clip((1.0 - r) / 0.08, 0, 1)[..., None]


def render_sheet(name, spec):
    scene, domain = setup_scene(spec["res"])
    params = build_volume(domain, spec["fire"])
    cols, rows, res = spec["cols"], spec["rows"], spec["res"]
    count = cols * rows
    sheet = np.zeros((rows * res, cols * res, 4), np.float32)
    mask = edge_mask(res)
    for i in range(count):
        t = i / (count - 1)
        for k, v in spec["params"](t).items():
            params[k].default_value = v
        path = os.path.join(WORK, f"{name}_{i:03d}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        frame = read_png(path)
        if spec["additive"]:
            rgb = frame[..., :3] * frame[..., 3:4]
            frame = np.concatenate([rgb, np.ones_like(frame[..., :1])], -1)
            frame[..., :3] *= mask
        else:
            # Where the volume is thin its colour is noise: lean it toward the frame's own mean colour there.
            a = frame[..., 3:4]
            mean = (frame[..., :3] * a).sum((0, 1)) / max(float(a.sum()), 1e-4)
            k = np.clip(a / 0.35, 0, 1)
            frame[..., :3] = frame[..., :3] * k + mean * (1 - k)
            frame[..., 3:4] *= mask
        r, c = divmod(i, cols)
        sheet[r * res:(r + 1) * res, c * res:(c + 1) * res] = frame
        print(f"[fx] {name} frame {i + 1}/{count}")
    write_png(os.path.join(OUT, name + ".png"), sheet)


# ============================================================ procedural sprites

def grid(res):
    y, x = np.mgrid[0:res, 0:res].astype(np.float32)
    return (x + 0.5) / res * 2 - 1, (y + 0.5) / res * 2 - 1


def sprite_spark(res=128):
    """A hot dot: a sharp white core in a soft orange-white glow. Stretched along its velocity it is a streak."""
    x, y = grid(res)
    r = np.hypot(x, y)
    core = np.exp(-(r / 0.16) ** 2)
    glow = np.clip(1 - r, 0, 1) ** 3
    v = np.clip(core + glow * 0.55, 0, 1)
    rgb = np.stack([v, v * 0.97, v * 0.9], -1)
    return np.concatenate([rgb, np.ones_like(v)[..., None]], -1)  # additive: premultiplied on black


def sprite_flare(res=256):
    """A flash: a bright soft core with a few thin rays."""
    x, y = grid(res)
    r = np.hypot(x, y)
    a = np.arctan2(y, x)
    core = np.exp(-(r / 0.12) ** 2) + 0.6 * np.clip(1 - r, 0, 1) ** 4
    rays = (np.abs(np.cos(a * 3)) ** 60 + 0.5 * np.abs(np.cos(a * 3 + 0.52)) ** 90) * np.clip(1 - r, 0, 1) ** 2.2
    v = np.clip(core + rays * 0.7, 0, 1)
    return np.concatenate([np.stack([v, v, v], -1), np.ones_like(v)[..., None]], -1)


def sprite_ring(res=256):
    """A shockwave ring, flat on the ground: a thin bright rim fading inwards."""
    x, y = grid(res)
    r = np.hypot(x, y)
    rim = np.exp(-((r - 0.86) / 0.05) ** 2)
    inner = np.clip((r - 0.3) / 0.56, 0, 1) ** 2 * (r < 0.86) * 0.45
    v = np.clip(rim + inner, 0, 1) * np.clip((1 - r) / 0.06, 0, 1)
    return np.concatenate([np.ones((res, res, 3), np.float32), v[..., None]], -1)


def sprite_tread(w=128, h=64):
    """A tyre's mark, tiled along the trail (U along it, V across): dark rubber, soft edges, faint tread grooves."""
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    v = (y + 0.5) / h * 2 - 1
    u = (x + 0.5) / w
    edges = np.clip((1 - np.abs(v)) / 0.35, 0, 1) ** 1.5
    grooves = 0.78 + 0.22 * (0.5 + 0.5 * np.cos(u * 2 * np.pi * 4 + np.abs(v) * 3.0))
    ribs = 0.85 + 0.15 * (np.abs(np.sin(v * np.pi * 2.0)) > 0.2)
    rng = np.random.default_rng(7)
    grain = 0.85 + 0.15 * rng.random((h, w)).astype(np.float32)
    a = np.clip(edges * grooves * ribs * grain, 0, 1)
    return np.concatenate([np.ones((h, w, 3), np.float32), a[..., None]], -1)


def sprite_beam(w=64, h=64):
    """A beam across a line (V across it, U along it, the same all along): a hot white core in a soft glow."""
    y = (np.mgrid[0:h, 0:w][0].astype(np.float32) + 0.5) / h * 2 - 1
    v = np.clip(np.exp(-(y / 0.12) ** 2) + 0.45 * np.clip(1 - np.abs(y), 0, 1) ** 3, 0, 1)
    return np.concatenate([np.stack([v, v, v], -1), np.ones_like(v)[..., None]], -1)


SPRITES = {"T_Beam": sprite_beam, "T_Spark": sprite_spark, "T_Flare": sprite_flare, "T_Ring": sprite_ring, "T_Tread": sprite_tread}

for name, make in SPRITES.items():
    if ONLY is None or name in ONLY:
        write_png(os.path.join(OUT, name + ".png"), make())
for name, spec in EFFECTS.items():
    if ONLY is None or name in ONLY:
        render_sheet(name, spec)
print("[fx] done")
