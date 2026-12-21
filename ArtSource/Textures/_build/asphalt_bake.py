# Seamless real-asphalt texture for the port drift yard (RaceAsphalt _AsphaltTex / _AsphaltNrm).
# Blender bakes the raw fields from 4D Voronoi and noise laid on a flat torus (u, v each go round a circle), so every field
# tiles exactly; numpy then lays stone, binder and pores together and takes the normal off the height with wrap-around.
#   blender.exe -b --factory-startup --python ArtSource/Textures/_build/asphalt_bake.py -- <out dir> [size] [tile metres]
import bpy, sys, math, os
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")
N = int(argv[1]) if len(argv) > 1 else 2048
TILE = float(argv[2]) if len(argv) > 2 else 2.0  # metres one tile covers
os.makedirs(OUT, exist_ok=True)

scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
scene.cycles.samples = 2
scene.view_settings.view_transform = "Standard"

bpy.ops.mesh.primitive_plane_add(size=2)
plane = bpy.context.active_object
mat = bpy.data.materials.new("Bake")
mat.use_nodes = True
plane.data.materials.append(mat)
nt = mat.node_tree
nt.nodes.clear()
out = nt.nodes.new("ShaderNodeOutputMaterial")
emit = nt.nodes.new("ShaderNodeEmission")
nt.links.new(emit.outputs[0], out.inputs[0])
img_node = nt.nodes.new("ShaderNodeTexImage")
nt.nodes.active = img_node

# the torus: circumference 1 per tile on both axes, so Scale = cells (or noise periods) per tile
uv = nt.nodes.new("ShaderNodeTexCoord")
sep = nt.nodes.new("ShaderNodeSeparateXYZ")
nt.links.new(uv.outputs["UV"], sep.inputs[0])

def math_node(op, a, b=None):
    m = nt.nodes.new("ShaderNodeMath")
    m.operation = op
    for i, x in enumerate((a, b)):
        if x is None:
            continue
        if isinstance(x, (int, float)):
            m.inputs[i].default_value = x
        else:
            nt.links.new(x, m.inputs[i])
    return m.outputs[0]

k = 1.0 / (2.0 * math.pi)
au = math_node("MULTIPLY", sep.outputs[0], 2 * math.pi)
av = math_node("MULTIPLY", sep.outputs[1], 2 * math.pi)
X = math_node("MULTIPLY", math_node("COSINE", au), k)
Y = math_node("MULTIPLY", math_node("SINE", au), k)
Z = math_node("MULTIPLY", math_node("COSINE", av), k)
W = math_node("MULTIPLY", math_node("SINE", av), k)
vec = nt.nodes.new("ShaderNodeCombineXYZ")
nt.links.new(X, vec.inputs[0]); nt.links.new(Y, vec.inputs[1]); nt.links.new(Z, vec.inputs[2])

def voronoi(scale, feature, seed_offset):
    v = nt.nodes.new("ShaderNodeTexVoronoi")
    v.voronoi_dimensions = "4D"
    v.feature = feature
    v.inputs["Scale"].default_value = scale
    v.inputs["Randomness"].default_value = 1.0
    # a different lattice per layer: shift W (adds to the torus' W, keeps the tiling)
    add = math_node("ADD", W, seed_offset)
    nt.links.new(vec.outputs[0], v.inputs["Vector"])
    nt.links.new(add, v.inputs["W"])
    return v

def noise(scale, detail, rough, seed_offset):
    n = nt.nodes.new("ShaderNodeTexNoise")
    n.noise_dimensions = "4D"
    n.inputs["Scale"].default_value = scale
    n.inputs["Detail"].default_value = detail
    n.inputs["Roughness"].default_value = rough
    nt.links.new(vec.outputs[0], n.inputs["Vector"])
    nt.links.new(math_node("ADD", W, seed_offset), n.inputs["W"])
    return n.outputs["Fac"]

def bake(name, r, g, b):
    comb = nt.nodes.new("ShaderNodeCombineXYZ")
    for i, x in enumerate((r, g, b)):
        nt.links.new(x, comb.inputs[i])
    nt.links.new(comb.outputs[0], emit.inputs["Color"])
    image = bpy.data.images.new(name, N, N, float_buffer=True)
    image.colorspace_settings.name = "Non-Color"
    img_node.image = image
    bpy.ops.object.select_all(action="DESELECT")
    plane.select_set(True)
    bpy.context.view_layer.objects.active = plane
    bpy.ops.object.bake(type="EMIT", margin=0)
    px = np.empty(N * N * 4, dtype=np.float32)
    image.pixels.foreach_get(px)
    print("baked", name, flush=True)
    return px.reshape(N, N, 4)[:, :, :3]

def layer(name, size_m, seed):
    cells = TILE / size_m
    edge = voronoi(cells, "DISTANCE_TO_EDGE", seed)
    f1 = voronoi(cells, "F1", seed)
    sepc = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(f1.outputs["Color"], sepc.inputs[0])
    return bake(name, edge.outputs["Distance"], sepc.outputs[0], sepc.outputs[1])

# stones in three sizes (real asphalt's 0/11 grading): coarse 11 mm, medium 6 mm, fine 3 mm
L1 = layer("coarse", 0.011, 0.0)
L2 = layer("medium", 0.006, 3.7)
L3 = layer("fine", 0.003, 7.3)
pit_f1 = voronoi(TILE / 0.005, "F1", 11.1)
sp = nt.nodes.new("ShaderNodeSeparateColor")
nt.links.new(pit_f1.outputs["Color"], sp.inputs[0])
PITS = bake("pits", pit_f1.outputs["Distance"], sp.outputs[0], sp.outputs[1])
NOISE = bake("noise", noise(TILE / 0.9, 6, 0.55, 2.0), noise(TILE / 0.0016, 2, 0.5, 5.0), noise(TILE / 0.05, 3, 0.6, 9.0))

def smooth(a, lo, hi):
    t = np.clip((a - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)

macro, sand, mid = NOISE[:, :, 0], NOISE[:, :, 1], NOISE[:, :, 2]

# binder: near black bitumen with sand in it, a touch warmer where it is old
binder = 0.032 + 0.018 * smooth(sand, 0.45, 0.75)
albedo = np.stack([binder, binder * 0.98, binder * 0.95], -1)
height = 0.08 + 0.12 * sand
rough = np.full((N, N), 0.88, np.float32)

# worn patches show more stone, fresh ones keep their binder skin
expose = (macro - 0.5) * 0.25 + (mid - 0.5) * 0.15
for L, thresh, top in ((L3, 0.42, 0.35), (L2, 0.45, 0.6), (L1, 0.48, 1.0)):
    edge, pick, shade = L[:, :, 0], L[:, :, 1], L[:, :, 2]
    here = smooth(pick, thresh - expose - 0.02, thresh - expose + 0.02) * smooth(edge, 0.04, 0.11)
    # each stone its own grey, a few brownish, a few pale quartz; the worn crown a little lighter than its sides
    grey = 0.11 + 0.2 * shade ** 1.4
    grey = np.where(shade > 0.96, 0.4, grey)
    crown = 0.82 + 0.3 * smooth(edge, 0.08, 0.35)
    tint = np.where((pick > 0.86) & (shade < 0.7), 1, 0)[..., None] * np.array([0.08, 0.0, -0.1]) + 1
    stone = (grey * crown)[..., None] * np.array([1.0, 1.0, 0.985]) * tint
    albedo = albedo * (1 - here[..., None]) + stone * here[..., None]
    h = top * np.sqrt(smooth(edge, 0.0, 0.32))
    height = np.maximum(height, h * here + height * (1 - here))
    rough = rough * (1 - here) + (0.62 + 0.12 * (1 - shade)) * here

# pores: the little voids between chips, dark and deep
pore = smooth(0.16 - PITS[:, :, 0], 0.0, 0.05) * (PITS[:, :, 1] > 0.78)
albedo = albedo * (1 - 0.75 * pore[..., None])
height = height - 0.5 * pore
rough = np.maximum(rough, pore)

# broad tone: a road is never one grey
albedo = albedo * (0.88 + 0.24 * macro)[..., None]

# soften by a texel (the bake is point sampled), wrapping round so the tile stays seamless
def blur(a):
    return (a * 4 + np.roll(a, 1, 0) + np.roll(a, -1, 0) + np.roll(a, 1, 1) + np.roll(a, -1, 1)) / 8

height = blur(height)
albedo = np.stack([blur(albedo[:, :, i]) for i in range(3)], -1)
rough = blur(rough)

# normal: the coarse chips stand about 1.2 mm proud; slope in texels -> tangent space, wrap-around differences
texel_mm = TILE * 1000 / N
depth_mm = 1.2
dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 * depth_mm / texel_mm
dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5 * depth_mm / texel_mm
nrm = np.stack([-dx, -dy, np.ones_like(dx)], -1)
nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)

lum = albedo @ np.array([0.2126, 0.7152, 0.0722])
print("ASPHALT_MEAN_LINEAR %.5f" % lum.mean(), "SMOOTH_MEAN %.4f" % (1 - rough).mean(), flush=True)

def srgb(x):
    x = np.clip(x, 0, 1)
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(x, 1 / 2.4) - 0.055)

def save(name, rgba):
    image = bpy.data.images.new(name, N, N, alpha=True)
    image.colorspace_settings.name = "Non-Color"
    image.pixels.foreach_set(np.clip(rgba, 0, 1).astype(np.float32).ravel())
    image.filepath_raw = os.path.join(OUT, name + ".png")
    image.file_format = "PNG"
    image.save()
    print("saved", image.filepath_raw, flush=True)

# albedo in sRGB (the importer decodes it), smoothness in alpha
save("Port_Asphalt_Albedo", np.concatenate([srgb(albedo), (1 - rough)[..., None]], -1))
save("Port_Asphalt_Normal", np.concatenate([nrm * 0.5 + 0.5, np.ones((N, N, 1))], -1))
