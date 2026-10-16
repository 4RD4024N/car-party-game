"""
Car Party - yukleme ekrani gorselleri (Blender)

Kullanim (Blender icinden):
    import runpy; ns = runpy.run_path(r"<...>/ArtSource/UI/_build/build_loading.py", run_name="lib")
    ns["build_all"](); ns["render_track"](); ns["render_car"]("sedan") ...
Komut satirindan hepsini yapmak icin:
    blender -b --python ArtSource/UI/_build/build_loading.py

Uretilen:
    Assets/_Game/UI/Resources/Loading/loading_track.png                (2048x2048)
    Assets/_Game/UI/Resources/Loading/loading_car_<tip>_paint.png      (512x256)
    Assets/_Game/UI/Resources/Loading/loading_car_<tip>_detail.png     (512x256)
    ArtSource/Renders/loading_preview.png                    (1920x1080)
    ArtSource/UI/Loading.blend

Tum veri bloklari "LD_" on ekiyle olusturulur; cleanup() yalnizca bunlari siler.
Eksenler: kamera tam tepeden, ortografik, goruntunun ustu +Y. Araba onu +X.
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

try:
    ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
except NameError:
    ROOT = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"

OUT_DIR = os.path.join(ROOT, "Assets", "_Game", "UI", "Resources", "Loading")
PREV_PATH = os.path.join(ROOT, "ArtSource", "Renders", "loading_preview.png")
BLEND_PATH = os.path.join(ROOT, "ArtSource", "UI", "Loading.blend")

# ---------------------------------------------------------------- ayarlar
TRACK_ORTHO = 24.6
TRACK_PX = 2048
CAR_ORTHO = 5.0
CAR_W, CAR_H = 512, 256
TRACK_SAMPLES = 96
CAR_SAMPLES = 128

SUN_ENERGY = 2.6
SUN_TILT_DEG = 28.0          # tepeden sapma
SUN_AZIMUTH_DEG = -135.0     # isik sol ustten gelir, golge sag alta duser
SKY_COLOR = (176, 196, 228)
SKY_STRENGTH = 0.55

PAINT_BASE = (190, 190, 190)  # sRGB
PAINT_EMIT = 0.18             # golgede boya cok kararmasin

CAR_TYPES = ("sedan", "hatch", "pickup")

PLAYER_COLORS = [
    (226, 57, 53), (255, 140, 26), (250, 210, 40), (140, 210, 50), (40, 170, 90),
    (30, 190, 190), (50, 110, 230), (150, 80, 220), (240, 100, 170), (236, 236, 236),
]


def srgb(r, g, b, a=1.0):
    def c(v):
        v = v / 255.0
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    return (c(r), c(g), c(b), a)


# ---------------------------------------------------------------- dugum yardimcisi
class NB:
    def __init__(s, tree):
        s.t, s.n, s.l = tree, tree.nodes, tree.links

    def new(s, idname, **props):
        nd = s.n.new(idname)
        for k, v in props.items():
            setattr(nd, k, v)
        return nd

    def put(s, sock, val):
        if isinstance(val, bpy.types.NodeSocket):
            s.l.new(val, sock)
        elif val is not None:
            sock.default_value = val

    def math(s, op, a, b=None, c=None, clamp=False):
        nd = s.new("ShaderNodeMath", operation=op, use_clamp=clamp)
        s.put(nd.inputs[0], a)
        if b is not None:
            s.put(nd.inputs[1], b)
        if c is not None:
            s.put(nd.inputs[2], c)
        return nd.outputs[0]

    def vmath(s, op, a, b=None, out=0):
        nd = s.new("ShaderNodeVectorMath", operation=op)
        s.put(nd.inputs[0], a)
        if b is not None:
            s.put(nd.inputs[1], b)
        return nd.outputs[out]

    def mrange(s, v, a, b, c, d, interp="LINEAR", clamp=True):
        nd = s.new("ShaderNodeMapRange", interpolation_type=interp, clamp=clamp)
        for i, x in enumerate((v, a, b, c, d)):
            s.put(nd.inputs[i], x)
        return nd.outputs[0]

    def mix(s, fac, a, b, blend="MIX"):
        nd = s.new("ShaderNodeMix", data_type="RGBA", blend_type=blend)
        nd.clamp_factor = True
        s.put(nd.inputs[0], fac)
        s.put(nd.inputs[6], a)
        s.put(nd.inputs[7], b)
        return nd.outputs[2]

    def noise(s, vec, scale, detail=3.0, rough=0.5):
        nd = s.new("ShaderNodeTexNoise", noise_dimensions="3D")
        s.put(nd.inputs["Vector"], vec)
        s.put(nd.inputs["Scale"], scale)
        s.put(nd.inputs["Detail"], detail)
        s.put(nd.inputs["Roughness"], rough)
        return nd.outputs["Factor"]

    def voronoi(s, vec, scale):
        nd = s.new("ShaderNodeTexVoronoi", voronoi_dimensions="3D", feature="F1")
        s.put(nd.inputs["Vector"], vec)
        s.put(nd.inputs["Scale"], scale)
        return nd.outputs["Distance"], nd.outputs["Color"]

    def sep(s, col):
        nd = s.new("ShaderNodeSeparateColor")
        s.put(nd.inputs[0], col)
        return nd.outputs[0], nd.outputs[1], nd.outputs[2]


# ---------------------------------------------------------------- malzemeler
MATS = {}


def principled(name, base, rough=0.5, metal=0.0, emit=None, emit_str=0.0, spec=0.5):
    m = bpy.data.materials.new("LD_" + name)
    m.use_nodes = True
    bs = m.node_tree.nodes["Principled BSDF"]
    bs.inputs["Base Color"].default_value = base
    bs.inputs["Roughness"].default_value = rough
    bs.inputs["Metallic"].default_value = metal
    bs.inputs["Specular IOR Level"].default_value = spec
    if emit is not None:
        bs.inputs["Emission Color"].default_value = emit
        bs.inputs["Emission Strength"].default_value = emit_str
    return m


def glass_material():
    m = bpy.data.materials.new("LD_glass")
    m.use_nodes = True
    nt = m.node_tree
    b = NB(nt)
    bs = nt.nodes["Principled BSDF"]
    bs.inputs["Base Color"].default_value = srgb(16, 26, 42)
    bs.inputs["Roughness"].default_value = 0.08
    bs.inputs["Specular IOR Level"].default_value = 0.8
    tc = b.new("ShaderNodeTexCoord")
    v = b.vmath("DOT_PRODUCT", tc.outputs["Object"], (0.9, 0.6, 0.0), out=1)
    streak = b.mrange(b.math("SINE", b.math("MULTIPLY", v, 2.6)), 0.88, 0.99, 0.0, 1.0, "SMOOTHSTEP")
    nt.links.new(b.mix(streak, srgb(10, 18, 30), srgb(100, 150, 210)), bs.inputs["Emission Color"])
    nt.links.new(b.math("MULTIPLY", streak, 0.25), bs.inputs["Emission Strength"])
    return m


def make_materials():
    MATS["paint"] = principled("CarPaint", srgb(*PAINT_BASE), 0.38, 0.0, srgb(255, 255, 255), PAINT_EMIT, 0.5)
    MATS["glass"] = glass_material()
    MATS["tire"] = principled("tire", srgb(22, 22, 25), 0.9, spec=0.2)
    MATS["headlight"] = principled("headlight", srgb(246, 228, 170), 0.25, emit=srgb(255, 226, 140), emit_str=0.55)
    MATS["taillight"] = principled("taillight", srgb(190, 18, 18), 0.25, emit=srgb(255, 30, 20), emit_str=0.8)
    MATS["plastic"] = principled("plastic", srgb(34, 34, 38), 0.6)
    MATS["bedliner"] = principled("bedliner", srgb(34, 34, 38), 0.9, spec=0.2)
    MATS["rib"] = principled("rib", srgb(58, 58, 64), 0.9, spec=0.2)


KEYS = {  # anahtar -> katman
    "paint": "paint", "glass": "detail", "tire": "detail", "headlight": "detail",
    "taillight": "detail", "plastic": "detail", "bedliner": "detail", "rib": "detail",
}


# ---------------------------------------------------------------- sahne yardimcilari
def cleanup():
    for sc in list(bpy.data.scenes):
        if sc.name.startswith("LD_"):
            bpy.data.scenes.remove(sc)
    for coll in (bpy.data.objects, bpy.data.meshes, bpy.data.materials, bpy.data.lights,
                 bpy.data.cameras, bpy.data.worlds, bpy.data.images):
        for d in list(coll):
            if d.name.startswith("LD_"):
                coll.remove(d)
    MATS.clear()


def make_world(name, color, strength):
    w = bpy.data.worlds.new("LD_" + name)
    try:
        w.use_nodes = True
    except Exception:
        pass
    bg = w.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = color
    bg.inputs["Strength"].default_value = strength
    return w


def make_sun():
    data = bpy.data.lights.new("LD_sun", "SUN")
    data.energy = SUN_ENERGY
    data.angle = math.radians(7.0)
    data.color = (1.0, 0.97, 0.92)
    ob = bpy.data.objects.new("LD_sun", data)
    ob.location = (0, 0, 30)
    ob.rotation_euler = (math.radians(SUN_TILT_DEG), 0.0, math.radians(SUN_AZIMUTH_DEG))
    return ob


def make_camera(name, ortho, z=40.0):
    cd = bpy.data.cameras.new("LD_" + name)
    cd.type = "ORTHO"
    cd.ortho_scale = ortho
    cd.clip_start = 0.1
    cd.clip_end = 200.0
    ob = bpy.data.objects.new("LD_" + name, cd)
    ob.location = (0, 0, z)
    ob.rotation_euler = (0, 0, 0)  # -Z'ye bakar, goruntunun ustu +Y
    return ob


def setup_render(sc, w, h, samples, denoise=True, transparent=True):
    r = sc.render
    r.engine = "CYCLES"
    r.resolution_x, r.resolution_y, r.resolution_percentage = w, h, 100
    r.film_transparent = transparent
    r.use_motion_blur = False
    r.image_settings.file_format = "PNG"
    r.image_settings.color_mode = "RGBA"
    r.image_settings.color_depth = "8"
    r.image_settings.compression = 15
    try:
        sc.view_settings.view_transform = "Standard"
    except Exception:
        pass
    try:
        sc.view_settings.look = "None"
    except Exception:
        pass
    sc.view_settings.exposure = 0.0
    sc.view_settings.gamma = 1.0
    sc.display_settings.display_device = "sRGB"
    c = sc.cycles
    c.device = "CPU"
    c.samples = samples
    c.use_denoising = denoise
    if denoise:
        try:
            c.denoiser = "OPENIMAGEDENOISE"
        except Exception:
            pass
    c.filter_width = 1.5
    c.max_bounces = 4
    c.diffuse_bounces = 2
    c.glossy_bounces = 2
    c.transparent_max_bounces = 8


def new_scene(name, world, ortho_cam=None):
    sc = bpy.data.scenes.new("LD_" + name)
    sc.world = world
    if ortho_cam is not None:
        sc.collection.objects.link(ortho_cam)
        sc.camera = ortho_cam
    return sc


# ---------------------------------------------------------------- PIST
def track_material():
    mat = bpy.data.materials.new("LD_track")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    b = NB(nt)
    out = b.new("ShaderNodeOutputMaterial")
    bs = b.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bs.outputs[0], out.inputs[0])
    pos = b.new("ShaderNodeTexCoord").outputs["Object"]

    add = lambda a, c: b.math("ADD", a, c)
    sub = lambda a, c: b.math("SUBTRACT", a, c)
    mul = lambda a, c: b.math("MULTIPLY", a, c)
    gt = lambda a, t: b.math("GREATER_THAN", a, t)
    mx = lambda a, c: b.math("MAXIMUM", a, c)
    mn = lambda a, c: b.math("MINIMUM", a, c)
    ab = lambda a: b.math("ABSOLUTE", a)
    mr = b.mrange
    mix = b.mix
    lerp = lambda f, a, c: add(a, mul(sub(c, a), f))
    off = lambda x, y, z: b.vmath("ADD", pos, (x, y, z))
    n01 = lambda vec, sc, det=3.0, rough=0.5: mr(b.noise(vec, sc, det, rough), 0.3, 0.7, 0.0, 1.0)

    r = b.vmath("LENGTH", b.vmath("MULTIPLY", pos, (1.0, 1.0, 0.0)), out=1)

    big = n01(pos, 0.45, 3)
    mid = n01(off(11, 7, 3), 5.0, 5, 0.55)
    hi = n01(off(3, 19, 5), 55.0, 3)
    bd = n01(off(23, 2, 9), 2.2, 3)
    bd2 = n01(off(5, 41, 2), 14.0, 3)
    crumb = n01(off(9, 33, 17), 28.0, 3)

    # ---- toprak
    soil = mix(mid, srgb(122, 86, 56), srgb(160, 116, 76))
    soil = mix(mul(big, 0.55), soil, srgb(182, 140, 98))
    dA, cA = b.voronoi(off(2, 5, 8), 9.0)
    rA, gA, _ = b.sep(cA)
    blobA = mul(mr(dA, 0.18, 0.36, 1.0, 0.0, "SMOOTHSTEP"), gt(rA, 0.76))
    soil = mix(blobA, soil, mix(gA, srgb(84, 72, 60), srgb(168, 150, 124)))
    dB, cB = b.voronoi(off(14, 3, 1), 24.0)
    rB, _, _ = b.sep(cB)
    blobB = mul(mr(dB, 0.15, 0.32, 1.0, 0.0, "SMOOTHSTEP"), gt(rB, 0.5))
    soil = mix(mul(blobB, 0.55), soil, srgb(70, 56, 44))

    d1 = ab(sub(r, 9.4))
    d2 = ab(sub(r, 10.6))
    rut = mx(mr(d1, 0.0, 0.30, 1.0, 0.0, "SMOOTHSTEP"), mr(d2, 0.0, 0.30, 1.0, 0.0, "SMOOTHSTEP"))
    rut = mul(rut, add(0.55, mul(mid, 0.45)))
    soil = mix(mul(rut, 0.6), soil, srgb(92, 63, 40))

    dr = mn(ab(sub(r, 8.5)), ab(sub(r, 11.5)))
    ridge = mul(mr(dr, 0.0, 0.25, 1.0, 0.0, "SMOOTHSTEP"), add(0.5, mul(bd2, 0.5)))
    soil = mix(mul(ridge, 0.35), soil, srgb(188, 146, 102))

    H_soil = add(add(mul(mid, 0.6), mul(hi, 0.15)),
                 add(sub(mul(ridge, 0.9), mul(rut, 0.8)), add(mul(blobA, 0.9), mul(blobB, 0.3))))

    # ---- cimen
    rb = add(8.3, add(mul(sub(bd, 0.5), 0.5), mul(sub(bd2, 0.5), 0.22)))
    gm = mr(r, sub(rb, 0.08), add(rb, 0.08), 1.0, 0.0, "SMOOTHSTEP")
    spill = mul(gt(hi, 0.62), mr(r, rb, add(rb, 0.5), 1.0, 0.0))
    gmask = mx(gm, mul(spill, 0.9))

    calm = mr(r, 4.2, 5.0, 0.0, 1.0, "SMOOTHSTEP")      # merkez 4.5 m sade
    inner = mr(r, 0.0, 8.3, 1.0, 0.0)
    gcol = mix(mul(inner, 0.5), srgb(92, 156, 50), srgb(138, 196, 74))
    gcol = mix(lerp(calm, 0.45, mul(mid, 0.9)), gcol, srgb(64, 124, 40))
    hiG = n01(off(8, 2, 21), 110.0, 2)
    gcol = mix(lerp(calm, 0.2, mul(hiG, 0.4)), gcol, srgb(150, 208, 84))
    gcol = mix(mul(mr(r, sub(rb, 0.4), rb, 0.0, 1.0), 0.55), gcol, srgb(54, 106, 34))

    dT, cT = b.voronoi(off(7, 3, 4), 2.6)
    rT, _, _ = b.sep(cT)
    tn = n01(off(19, 8, 13), 26.0, 2)
    dTn = add(dT, mul(sub(tn, 0.5), 0.5))
    tuft = mul(mul(mr(dTn, 0.18, 0.40, 1.0, 0.0, "SMOOTHSTEP"), gt(rT, 0.92)), mr(r, 4.5, 4.9, 0.0, 1.0))
    tsp = n01(off(2, 27, 9), 85.0, 2)
    gcol = mix(mul(tuft, 0.9), gcol, mix(tsp, srgb(46, 96, 30), srgb(118, 174, 58)))

    dF, cF = b.voronoi(off(31, 17, 6), 3.3)
    rF, gF, _ = b.sep(cF)
    flower = mul(mul(mul(mr(dF, 0.10, 0.17, 1.0, 0.0), gt(rF, 0.982)), mr(r, 4.6, 4.9, 0.0, 1.0)),
                 mr(r, 7.7, 8.0, 1.0, 0.0))
    gcol = mix(flower, gcol, mix(gt(gF, 0.5), srgb(255, 252, 244), srgb(255, 214, 58)))

    H_grass = add(mul(calm, mul(mid, 0.2)), mul(tuft, 0.3))

    col = mix(gmask, soil, gcol)
    gfr = mul(mul(gt(hi, 0.7), mr(r, 11.75, 12.0, 0.0, 1.0)), 0.85)   # dis kenarda cim kirintilari
    col = mix(gfr, col, srgb(80, 140, 44))
    H = lerp(gmask, H_soil, H_grass)

    # ---- dis kenar: 11.7 -> 12.1 yumusak kirinti, sonrasi seffaf
    t = mr(r, 11.7, 12.1, 0.0, 1.0)
    alpha = mr(sub(add(0.12, mul(crumb, 0.8)), t), 0.0, 0.06, 0.0, 1.0)

    bump = b.new("ShaderNodeBump")
    b.put(bump.inputs["Strength"], 1.1)
    b.put(bump.inputs["Distance"], 0.05)
    b.put(bump.inputs["Height"], H)

    b.put(bs.inputs["Base Color"], col)
    b.put(bs.inputs["Roughness"], 0.95)
    b.put(bs.inputs["Specular IOR Level"], 0.15)
    b.put(bs.inputs["Alpha"], alpha)
    nt.links.new(bump.outputs["Normal"], bs.inputs["Normal"])
    return mat


def build_track(sun, world):
    cam = make_camera("track_cam", TRACK_ORTHO)
    sc = new_scene("Track", world, cam)
    sc.collection.objects.link(sun)
    h = TRACK_ORTHO / 2
    bm = bmesh.new()
    vs = [bm.verts.new(p) for p in ((-h, -h, 0), (h, -h, 0), (h, h, 0), (-h, h, 0))]
    bm.faces.new(vs)
    me = bpy.data.meshes.new("LD_track")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("LD_track", me)
    ob.data.materials.append(track_material())
    sc.collection.objects.link(ob)
    setup_render(sc, TRACK_PX, TRACK_PX, TRACK_SAMPLES)
    return sc


# ---------------------------------------------------------------- ARABALAR
def interp(x, pts, ease=True):
    if x <= pts[0][0]:
        return pts[0][1]
    for (x0, v0), (x1, v1) in zip(pts, pts[1:]):
        if x <= x1:
            t = (x - x0) / (x1 - x0) if x1 > x0 else 0.0
            if ease:
                t = t * t * (3 - 2 * t)
            return v0 + (v1 - v0) * t
    return pts[-1][1]


def shrink(x, x0, x1, e0, e1, p):
    s = 1.0
    for e, d in ((e0, x - x0), (e1, x1 - x)):
        if e > 0 and d < e:
            u = min(1.0, max(0.0, (e - d) / e))
            s *= max(0.03, (1 - u ** p) ** (1 / p))
    return s


class Car:
    def __init__(s, name, sc):
        s.name, s.sc, s.bms = name, sc, {}

    def bm(s, key):
        if key not in s.bms:
            s.bms[key] = bmesh.new()
        return s.bms[key]

    def top_z(s, x, x0, x1, z1, e0, e1, p, drop):
        sc = shrink(x, x0, x1, e0, e1, p)
        return z1(x) - drop * (1 - sc)

    def loft(s, key, x0, x1, hw, z1, z0, n=3.2, e0=0.0, e1=0.0, p=2.4, drop=0.14, K=56, N=28):
        bm = s.bm(key)
        rings = []
        for k in range(K + 1):
            x = x0 + (x1 - x0) * (1 - math.cos(math.pi * k / K)) / 2
            f = shrink(x, x0, x1, e0, e1, p)
            h = hw(x) * f
            top = z1(x) - drop * (1 - f)
            bot = z0(x) + drop * 0.5 * (1 - f)
            zc, hh = (top + bot) / 2, max(0.01, (top - bot) / 2)
            ring = []
            for i in range(N):
                t = 2 * math.pi * i / N
                c, sn = math.cos(t), math.sin(t)
                y = h * math.copysign(abs(c) ** (2 / n), c)
                z = zc + hh * math.copysign(abs(sn) ** (2 / n), sn)
                ring.append(bm.verts.new((x, y, z)))
            rings.append(ring)
        for i in range(K):
            for j in range(N):
                f_ = bm.faces.new((rings[i][j], rings[i][(j + 1) % N], rings[i + 1][(j + 1) % N], rings[i + 1][j]))
                f_.smooth = True
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1][::-1])

    def box(s, key, c, size, r=0.0, rot=None):
        bm = s.bm(key)
        vs = bmesh.ops.create_cube(bm, size=1.0)["verts"]
        for v in vs:
            co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
            if rot is not None:
                co = rot @ co
            v.co = co + Vector(c)
        if r > 0:
            edges = list({e for v in vs for e in v.link_edges})
            bmesh.ops.bevel(bm, geom=edges, offset=min(r, min(size) * 0.45), segments=2, affect="EDGES")

    def strut(s, key, p0, p1, w, h):
        p0, p1 = Vector(p0), Vector(p1)
        d = p1 - p0
        z = d.normalized()
        x = z.cross(Vector((0, 0, 1)))
        if x.length < 1e-4:
            x = Vector((1, 0, 0))
        x.normalize()
        y = z.cross(x)
        M = Matrix((x, y, z)).transposed()
        s.box(key, (p0 + p1) / 2, (w, h, d.length), r=min(w, h) * 0.3, rot=M)

    def ell(s, key, c, scl, seg=(20, 12)):
        bm = s.bm(key)
        vs = bmesh.ops.create_uvsphere(bm, u_segments=seg[0], v_segments=seg[1], radius=1.0)["verts"]
        for v in vs:
            v.co = Vector((v.co.x * scl[0], v.co.y * scl[1], v.co.z * scl[2])) + Vector(c)
        for f in {f for v in vs for f in v.link_faces}:
            f.smooth = True

    def wheel(s, x, y, z, r, w):
        bm = s.bm("tire")
        vs = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=28,
                                   radius1=r, radius2=r, depth=w)["verts"]
        M = Matrix.Rotation(math.radians(90), 3, "X")
        for v in vs:
            v.co = M @ v.co + Vector((x, y, z))
        edges = list({e for v in vs for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=0.035, segments=2, affect="EDGES")

    def lamp(s, kind, x, y, zs, sx=.085, sy=.165):
        s.ell("plastic", (x, y, zs - .02), (sx * 1.5, sy * 1.4, .04))
        s.ell(kind, (x, y, zs - .005), (sx, sy, .045))

    def finish(s):
        for key, bm in s.bms.items():
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            nm = "LD_%s_%s" % (s.name, key)
            me = bpy.data.meshes.new(nm)
            bm.to_mesh(me)
            bm.free()
            ob = bpy.data.objects.new(nm, me)
            ob.data.materials.append(MATS[key])
            ob["layer"] = KEYS[key]
            s.sc.collection.objects.link(ob)
        s.bms = {}


def pillars(c, gx, gz, z0g, b_x, roof_hw, side_hw):
    zc = lambda x: (z0g + interp(x, gz, False)) / 2
    xa0, xa1 = gx[-1][0], gx[-2][0]       # on baz -> on tavan kenari
    xc0, xc1 = gx[0][0], gx[1][0]         # arka baz -> arka tavan kenari
    for sgn in (1, -1):
        c.strut("paint", (xa0, sgn * gx[-1][1], zc(xa0)), (xa1, sgn * gx[-2][1], zc(xa1)), 0.07, 0.045)
        c.strut("paint", (xc1, sgn * gx[1][1], zc(xc1)), (xc0, sgn * gx[0][1], zc(xc0)), 0.07, 0.045)
        c.strut("paint", (b_x, sgn * roof_hw, interp(b_x, gz, False) - 0.02),
                (b_x, sgn * side_hw, interp(b_x, gz, False) - 0.37), 0.08, 0.045)


def tz_fn(c, x0, x1, z1, E):
    return lambda x: c.top_z(x, x0, x1, z1, E["e0"], E["e1"], E["p"], E["drop"]) - .025


def car_sedan(c):
    x0, x1 = -2.2, 2.2
    hw = lambda x: interp(x, [(-2.2, .82), (-1.6, .835), (1.2, .835), (2.2, .79)])
    z1 = lambda x: interp(x, [(-2.2, .84), (-1.7, .90), (-1.25, .90), (-0.8, .88), (0.95, .88), (1.3, .81), (2.2, .74)])
    E = dict(e0=.34, e1=.40, p=2.4, drop=.14)
    tz = tz_fn(c, x0, x1, z1, E)
    c.loft("paint", x0, x1, hw, z1, lambda x: .24, n=3.3, **E)
    gx = [(-1.25, .72), (-0.85, .63), (0.20, .63), (0.95, .77)]
    gz = [(-1.25, .90), (-0.85, 1.40), (0.20, 1.40), (0.95, .90)]
    c.loft("glass", -1.25, 0.95, lambda x: interp(x, gx, False), lambda x: interp(x, gz, False), lambda x: .84, n=3.0)
    c.loft("paint", -0.83, 0.17, lambda x: .58, lambda x: 1.46, lambda x: 1.36, n=3.0, e0=.16, e1=.2, p=2.2, drop=.04)
    pillars(c, gx, gz, .84, -0.30, .50, .64)
    for sgn in (1, -1):
        c.box("paint", (0.75, sgn * .91, .93), (.10, .18, .06), r=.03)
        c.lamp("headlight", 2.00, sgn * .58, tz(2.00), .085, .165)
        c.lamp("taillight", -2.03, sgn * .58, tz(-2.03), .07, .17)
        c.box("plastic", (-0.33, sgn * .47, 1.452), (.70, .018, .01), r=.003)
    c.ell("plastic", (2.12, 0, tz(2.12) + .005), (.05, .30, .035))
    for xa in (1.35, -1.30):
        for sgn in (1, -1):
            c.wheel(xa, sgn * .79, .32, .32, .22)


def car_hatch(c):
    x0, x1 = -1.95, 1.95
    hw = lambda x: interp(x, [(-1.95, .80), (-1.4, .815), (1.0, .815), (1.95, .78)])
    z1 = lambda x: interp(x, [(-1.95, .84), (-1.75, .90), (-1.0, .90), (0.85, .88), (1.2, .82), (1.95, .74)])
    E = dict(e0=.34, e1=.38, p=2.2, drop=.14)
    tz = tz_fn(c, x0, x1, z1, E)
    c.loft("paint", x0, x1, hw, z1, lambda x: .24, n=3.0, **E)
    gx = [(-1.78, .72), (-1.38, .63), (0.12, .63), (0.85, .76)]
    gz = [(-1.78, .90), (-1.38, 1.36), (0.12, 1.36), (0.85, .90)]
    c.loft("glass", -1.78, 0.85, lambda x: interp(x, gx, False), lambda x: interp(x, gz, False), lambda x: .84, n=3.0)
    c.loft("paint", -1.34, 0.08, lambda x: .57, lambda x: 1.44, lambda x: 1.34, n=3.0, e0=.16, e1=.2, p=2.2, drop=.04)
    pillars(c, gx, gz, .84, -0.40, .50, .64)
    c.box("paint", (-1.48, 0, 1.41), (.22, 1.14, .045), r=.015)
    for sgn in (1, -1):
        c.box("paint", (-1.48, sgn * .55, 1.25), (.14, .05, .30), r=.012)
        c.box("paint", (0.70, sgn * .90, .93), (.10, .18, .06), r=.03)
        c.lamp("headlight", 1.84, sgn * .55, tz(1.84), .085, .16)
        c.lamp("taillight", -1.88, sgn * .55, tz(-1.88), .07, .17)
        c.box("plastic", (-0.63, sgn * .46, 1.433), (1.0, .018, .01), r=.003)
    c.ell("plastic", (1.94, 0, tz(1.94) + .005), (.05, .28, .035))
    for xa in (1.18, -1.12):
        for sgn in (1, -1):
            c.wheel(xa, sgn * .765, .31, .31, .22)


def car_pickup(c):
    x0, x1 = -0.70, 2.30
    hw = lambda x: interp(x, [(-0.7, .87), (1.0, .88), (2.3, .84)])
    z1 = lambda x: interp(x, [(-0.7, 1.0), (1.1, 1.0), (1.4, .97), (2.3, .88)])
    E = dict(e0=0.0, e1=.36, p=2.4, drop=.14)
    tz = tz_fn(c, x0, x1, z1, E)
    c.loft("paint", x0, x1, hw, z1, lambda x: .30, n=3.3, **E)
    gx = [(-0.70, .76), (-0.45, .66), (0.58, .66), (1.15, .79)]
    gz = [(-0.70, 1.02), (-0.45, 1.52), (0.58, 1.52), (1.15, 1.02)]
    c.loft("glass", -0.70, 1.15, lambda x: interp(x, gx, False), lambda x: interp(x, gz, False), lambda x: .94, n=3.0)
    c.loft("paint", -0.42, 0.55, lambda x: .60, lambda x: 1.58, lambda x: 1.48, n=3.0, e0=.16, e1=.2, p=2.2, drop=.04)
    pillars(c, gx, gz, .94, 0.05, .52, .66)
    bx0, bx1 = -2.25, -0.70
    cx, ln = (bx0 + bx1) / 2, bx1 - bx0
    c.box("bedliner", (cx, 0, .545), (ln, 1.78, .04), r=.01)
    for i in range(7):
        c.box("rib", (-0.95 - i * .2, 0, .572), (.05, 1.5, .012), r=.004)
    for sgn in (1, -1):
        c.box("paint", (cx, sgn * .845, .79), (ln, .08, .48), r=.022)
        c.ell("paint", (-1.50, sgn * .72, .565), (.46, .12, .26))
        c.box("paint", (0.95, sgn * .96, 1.08), (.11, .18, .07), r=.03)
        c.lamp("headlight", 2.12, sgn * .60, tz(2.12), .085, .165)
        c.box("taillight", (-2.22, sgn * .78, 1.02), (.07, .20, .06), r=.012)
        c.box("plastic", (0.05, sgn * .49, 1.573), (.80, .018, .01), r=.003)
    c.box("paint", (-2.21, 0, .79), (.08, 1.78, .48), r=.022)
    c.box("plastic", (-2.26, 0, .45), (.09, 1.70, .14), r=.02)
    c.ell("plastic", (2.22, 0, tz(2.22) + .005), (.05, .32, .035))
    for xa in (1.45, -1.50):
        for sgn in (1, -1):
            c.wheel(xa, sgn * .81, .34, .34, .23)


CAR_BUILDERS = {"sedan": car_sedan, "hatch": car_hatch, "pickup": car_pickup}


def build_car(name, sun, world):
    cam = make_camera("car_cam", CAR_ORTHO, z=20.0)
    sc = new_scene("car_" + name, world, cam)
    sc.collection.objects.link(sun)
    car = Car(name, sc)
    CAR_BUILDERS[name](car)
    car.finish()
    setup_render(sc, CAR_W, CAR_H, CAR_SAMPLES)
    return sc


# ---------------------------------------------------------------- render
def _render(sc, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True, scene=sc.name)


def render_track():
    sc = bpy.data.scenes["LD_Track"]
    path = os.path.join(OUT_DIR, "loading_track.png")
    _render(sc, path)
    return path


def render_car(name):
    sc = bpy.data.scenes["LD_car_" + name]
    paths = []
    for layer in ("paint", "detail"):
        for ob in sc.objects:
            if "layer" in ob.keys():
                ob.is_holdout = (ob["layer"] != layer)
        p = os.path.join(OUT_DIR, "loading_car_%s_%s.png" % (name, layer))
        _render(sc, p)
        paths.append(p)
    for ob in sc.objects:
        if "layer" in ob.keys():
            ob.is_holdout = False
    return paths


def stats(path):
    """PNG'yi ham (sRGB kodlu) degerlerle okuyup ozet verir."""
    import numpy as np
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "CHANNEL_PACKED"
    w, h = img.size
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)
    a = px[..., 3]
    res = {"size": [w, h], "alpha_min": float(a.min()), "alpha_max": float(a.max()),
           "opaque_frac": float((a > 0.95).mean()), "corner_alpha": float(a[0, 0])}
    m = a > 0.95
    if m.any():
        g = px[..., :3].mean(axis=2)[m]
        res["gray_min"] = float(g.min())
        res["gray_p1"] = float(np.percentile(g, 1))
        res["gray_mean"] = float(g.mean())
        res["gray_max"] = float(g.max())
        ys, xs = np.where(a > 0.05)
        res["bbox_px"] = [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())]
    bpy.data.images.remove(img)
    return res


# ---------------------------------------------------------------- pist: 4 parca render (makineyi yormaz)
TILE_DIR = os.path.join(ROOT, "ArtSource", "Renders", "_tiles")


def render_track_tile(ix, iy, samples=64, threads=8):
    """Pisti 4 ceyrege boler: her biri 1024x1024, ayni piksel yogunlugu (83 px/m)."""
    sc = bpy.data.scenes["LD_Track"]
    cam = sc.camera
    half = TRACK_ORTHO / 2
    keep = (cam.data.ortho_scale, cam.location.copy(), sc.render.resolution_x, sc.render.resolution_y,
            sc.cycles.samples, sc.render.threads_mode, sc.render.threads)
    cam.data.ortho_scale = half
    cam.location = ((ix - 0.5) * half, (iy - 0.5) * half, cam.location.z)
    sc.render.resolution_x = sc.render.resolution_y = TRACK_PX // 2
    sc.cycles.samples = samples
    sc.render.threads_mode = "FIXED"
    sc.render.threads = threads
    p = os.path.join(TILE_DIR, "t_%d%d.png" % (ix, iy))
    try:
        _render(sc, p)
    finally:
        (cam.data.ortho_scale, cam.location, sc.render.resolution_x, sc.render.resolution_y,
         sc.cycles.samples, sc.render.threads_mode, sc.render.threads) = keep
    return p


def stitch_track():
    import numpy as np
    n = TRACK_PX // 2
    full = np.zeros((TRACK_PX, TRACK_PX, 4), dtype=np.float32)
    for ix in (0, 1):
        for iy in (0, 1):
            p = os.path.join(TILE_DIR, "t_%d%d.png" % (ix, iy))
            img = bpy.data.images.load(p, check_existing=False)
            img.colorspace_settings.name = "Non-Color"
            img.alpha_mode = "CHANNEL_PACKED"
            px = np.empty(n * n * 4, dtype=np.float32)
            img.pixels.foreach_get(px)
            full[iy * n:(iy + 1) * n, ix * n:(ix + 1) * n] = px.reshape(n, n, 4)
            bpy.data.images.remove(img)
    out = bpy.data.images.new("LD_track_full", TRACK_PX, TRACK_PX, alpha=True)
    out.colorspace_settings.name = "Non-Color"
    out.alpha_mode = "CHANNEL_PACKED"
    out.pixels.foreach_set(full.reshape(-1))
    out.file_format = "PNG"
    path = os.path.join(OUT_DIR, "loading_track.png")
    out.filepath_raw = path
    out.save()
    bpy.data.images.remove(out)
    for ix in (0, 1):
        for iy in (0, 1):
            os.remove(os.path.join(TILE_DIR, "t_%d%d.png" % (ix, iy)))
    os.rmdir(TILE_DIR)
    return path


def render_track_tiled():
    for ix in (0, 1):
        for iy in (0, 1):
            render_track_tile(ix, iy)
    return stitch_track()


# ---------------------------------------------------------------- onizleme
def sprite_material(name, img, tint=None):
    m = bpy.data.materials.new("LD_" + name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    b = NB(nt)
    out = b.new("ShaderNodeOutputMaterial")
    tex = b.new("ShaderNodeTexImage", interpolation="Linear", extension="CLIP")
    tex.image = img
    col = tex.outputs["Color"]
    if tint is not None:
        col = b.mix(1.0, col, tint, blend="MULTIPLY")
    em = b.new("ShaderNodeEmission")
    b.put(em.inputs["Color"], col)
    tr = b.new("ShaderNodeBsdfTransparent")
    mixs = b.new("ShaderNodeMixShader")
    nt.links.new(tex.outputs["Alpha"], mixs.inputs[0])
    nt.links.new(tr.outputs[0], mixs.inputs[1])
    nt.links.new(em.outputs[0], mixs.inputs[2])
    nt.links.new(mixs.outputs[0], out.inputs[0])
    return m


def sprite_plane(name, w, h, mat, loc, rot_z):
    bm = bmesh.new()
    vs = [bm.verts.new(p) for p in ((-w / 2, -h / 2, 0), (w / 2, -h / 2, 0), (w / 2, h / 2, 0), (-w / 2, h / 2, 0))]
    f = bm.faces.new(vs)
    uv = bm.loops.layers.uv.new("UVMap")
    for lp, (u, v) in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
        lp[uv].uv = (u, v)
    me = bpy.data.meshes.new("LD_" + name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    ob = bpy.data.objects.new("LD_" + name, me)
    ob.location = loc
    ob.rotation_euler = (0, 0, rot_z)
    try:
        ob.visible_shadow = False
    except Exception:
        pass
    return ob


def car_angles(n=10, k=0.30):
    """Tepede (90 derece) sik, altta seyrek: yogunluk 1 + k*sin(theta)."""
    M = 3600
    dens = [1 + k * math.sin(2 * math.pi * i / M) for i in range(M)]
    cum, acc = [], 0.0
    for d in dens:
        acc += d
        cum.append(acc)
    tot = acc
    res = []
    for i in range(n):
        target = (i + 0.5) / n * tot
        j = next(idx for idx, cv in enumerate(cum) if cv >= target)
        res.append(2 * math.pi * j / M)
    return res


def build_preview():
    world = make_world("black", (0, 0, 0, 1), 0.0)
    cam = make_camera("preview_cam", 1920 / 32.3)    # pist yuksekligin ~%70'i
    sc = new_scene("Preview", world, cam)
    setup_render(sc, 1920, 1080, 16, denoise=False, transparent=False)
    load = lambda n: bpy.data.images.load(n, check_existing=False)
    img_track = load(os.path.join(OUT_DIR, "loading_track.png"))
    img_track.name = "LD_img_track"
    sc.collection.objects.link(sprite_plane("track", TRACK_ORTHO, TRACK_ORTHO,
                                            sprite_material("track_s", img_track), (0, 0, 0), 0))
    imgs = {}
    for t in CAR_TYPES:
        for layer in ("paint", "detail"):
            im = load(os.path.join(OUT_DIR, "loading_car_%s_%s.png" % (t, layer)))
            im.name = "LD_img_%s_%s" % (t, layer)
            imgs[(t, layer)] = im
    order = ["sedan", "hatch", "pickup", "hatch", "sedan", "pickup", "sedan", "hatch", "pickup", "sedan"]
    for i, th in enumerate(car_angles()):
        t = order[i]
        R = 10.0
        loc = (R * math.cos(th), R * math.sin(th))
        rz = th - math.pi / 2          # saat yonu: onu teget yone
        r, g, b_ = PLAYER_COLORS[i]
        tint = srgb(r, g, b_)
        sc.collection.objects.link(sprite_plane("p%d" % i, CAR_ORTHO, CAR_ORTHO / 2,
                                                sprite_material("paint_%d" % i, imgs[(t, "paint")], tint),
                                                (loc[0], loc[1], 0.05), rz))
        sc.collection.objects.link(sprite_plane("d%d" % i, CAR_ORTHO, CAR_ORTHO / 2,
                                                sprite_material("detail_%d" % i, imgs[(t, "detail")]),
                                                (loc[0], loc[1], 0.06), rz))
    return sc


def render_preview():
    sc = bpy.data.scenes["LD_Preview"]
    _render(sc, PREV_PATH)
    return PREV_PATH


# ---------------------------------------------------------------- toplu
def build_all():
    cleanup()
    make_materials()
    world = make_world("sky", srgb(*SKY_COLOR), SKY_STRENGTH)
    sun = make_sun()
    build_track(sun, world)
    for n in CAR_TYPES:
        build_car(n, sun, world)


def save_blend():
    scs = {s for s in bpy.data.scenes if s.name.startswith("LD_")}
    os.makedirs(os.path.dirname(BLEND_PATH), exist_ok=True)
    bpy.data.libraries.write(BLEND_PATH, scs, fake_user=False)
    return BLEND_PATH


def main():
    build_all()
    render_track_tiled()
    for n in CAR_TYPES:
        render_car(n)
    build_preview()
    render_preview()
    save_blend()


if __name__ == "__main__":
    main()
