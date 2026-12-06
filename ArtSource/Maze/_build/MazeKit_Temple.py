# Labyrinth maze kit, temple theme (TPL, "Antik Tapınak"): docs/MazeKitSpec.md.
#   blender -b --factory-startup -t 4 --python ArtSource/Maze/_build/MazeKit_Temple.py -- [tex] [only=WallA,NodeEnd]
# Writes the FBX files, the textures (with `tex`, or when one is missing), the report and ArtSource/Maze/MazeKit_Temple.blend.
import bpy, bmesh, sys, os, math, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import MazeKit_Temple_tex as TX

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
FBX_REL = "Assets/_Game/Art/Resources/MazeKit/Temple"
TEX_REL = "Assets/_Game/Art/Maze/Temple/Textures"
FBX_DIR = os.path.join(ROOT, *FBX_REL.split("/"))
TEX_DIR = os.path.join(ROOT, *TEX_REL.split("/"))
BLEND = os.path.join(ROOT, "ArtSource", "Maze", "MazeKit_Temple.blend")
REPORT = os.path.join(HERE, "MazeKit_Temple_report.json")

H = 14.0
C = TX.COURSE            # 0.875
JD = 0.03                # joint depth behind a block's face
CH = 0.04                # chamfer width of a block's edge
STONE, CARVE, FLOOR, METAL, PROPS, WATER, EXITGLOW, FIREGLOW = (
    "MZ_TPL_Stone", "MZ_TPL_Carve", "MZ_TPL_Floor", "MZ_TPL_Metal", "MZ_TPL_Props", "MZ_TPL_Water", "MZ_TPL_Exit_Glow", "MZ_TPL_Fire_Glow")


# ----------------------------------------------------------------------------- mesh builder
class MB:
    def __init__(self, name):
        self.name = name
        self.faces = []

    def face(self, pts, uvs, mat, n=None, flat=False):
        pts = [Vector(p) for p in pts]
        uvs = [tuple(u) for u in uvs]
        if n is not None:
            nn = Vector((0, 0, 0))
            for i in range(len(pts)):
                a, b = pts[i], pts[(i + 1) % len(pts)]
                nn += Vector(((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y)))
            if nn.dot(Vector(n)) < 0:
                pts.reverse()
                uvs.reverse()
        self.faces.append((pts, uvs, mat, flat))

    def build(self, sharp_deg=50.0, weighted=True):
        index, verts, polys, uvs, mats, flats, slots = {}, [], [], [], [], [], []
        for pts, uv, mat, flat in self.faces:
            ids = []
            for p in pts:
                key = (round(p.x, 4), round(p.y, 4), round(p.z, 4))
                if key not in index:
                    index[key] = len(verts)
                    verts.append(p)
                ids.append(index[key])
            keep = [i for i in range(len(ids)) if ids[i] != ids[i - 1]]
            if len(set(ids)) < 3 or len(keep) < 3:
                continue
            polys.append([ids[i] for i in keep])
            uvs.append([uv[i] for i in keep])
            if mat not in slots:
                slots.append(mat)
            mats.append(slots.index(mat))
            flats.append(flat)
        me = bpy.data.meshes.new(self.name)
        me.from_pydata(verts, [], polys)
        layer = me.uv_layers.new(name="UVMap")
        k = 0
        for poly, uv in zip(me.polygons, uvs):
            for j in range(poly.loop_total):
                layer.data[poly.loop_start + j].uv = uv[j]
            k += 1
        for slot in slots:
            me.materials.append(material(slot))
        for poly, m, fl in zip(me.polygons, mats, flats):
            poly.material_index = m
            poly.use_smooth = not fl
        me.validate()
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="BEAUTY")
        bm.to_mesh(me)
        bm.free()
        me.set_sharp_from_angle(angle=math.radians(sharp_deg))
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        if weighted:
            mod = ob.modifiers.new("wn", "WEIGHTED_NORMAL")
            mod.keep_sharp = True
            mod.weight = 60
            bpy.context.view_layer.objects.active = ob
            for o in bpy.context.scene.objects:
                o.select_set(o == ob)
            bpy.ops.object.modifier_apply(modifier=mod.name)
        return ob


_MATS = {}


def material(slot):
    """Blender stand-in for the Unity material of a slot (URP Lit made by the integration step)."""
    if slot in _MATS:
        return _MATS[slot]
    info = MATERIALS[slot]
    mat = bpy.data.materials.new(slot)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Metallic"].default_value = info.get("metallic", 0.0)
    bsdf.inputs["Roughness"].default_value = 1.0 - info.get("smoothness", 0.2)

    def tex(name, data):
        path = os.path.join(TEX_DIR, name)
        if not os.path.exists(path):
            return None
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = bpy.data.images.load(path, check_existing=True)
        if data:
            node.image.colorspace_settings.name = "Non-Color"
        return node

    if info.get("shader") == "MapWater":
        bsdf.inputs["Base Color"].default_value = (0.05, 0.22, 0.24, 1)
        bsdf.inputs["Roughness"].default_value = 0.08
    else:
        base = tex(info["baseColor"], False) if info.get("baseColor") else None
        if base:
            nt.links.new(base.outputs["Color"], bsdf.inputs["Base Color"])
            if any(info["emission"]):
                mul = nt.nodes.new("ShaderNodeMix")
                mul.data_type = "RGBA"
                mul.blend_type = "MULTIPLY"
                mul.inputs[0].default_value = 1.0
                nt.links.new(base.outputs["Color"], mul.inputs[6])
                mul.inputs[7].default_value = tuple(info["emission"]) + (1,)
                nt.links.new(mul.outputs[2], bsdf.inputs["Emission Color"])
                bsdf.inputs["Emission Strength"].default_value = info["emissionIntensity"]
        nrm = tex(info["normal"], True) if info.get("normal") else None
        if nrm:
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nt.links.new(nrm.outputs["Color"], nm.inputs["Color"])
            nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
        ms = tex(info["ms"], True) if info.get("ms") else None
        if ms:
            sep = nt.nodes.new("ShaderNodeSeparateColor")
            nt.links.new(ms.outputs["Color"], sep.inputs["Color"])
            nt.links.new(sep.outputs["Red"], bsdf.inputs["Metallic"])
            inv = nt.nodes.new("ShaderNodeMath")
            inv.operation = "SUBTRACT"
            inv.inputs[0].default_value = 1.0
            nt.links.new(ms.outputs["Alpha"], inv.inputs[1])
            nt.links.new(inv.outputs[0], bsdf.inputs["Roughness"])
    _MATS[slot] = mat
    return mat


def mat_info(slot, ms=False, metallic=0.0, smoothness=0.15, emission=(0, 0, 0), intensity=0.0, shader="Lit", textures=True):
    name = slot[len("MZ_TPL_"):]
    return {"slot": slot,
            "baseColor": "T_MZ_TPL_%s_BaseColor.png" % name if textures else None,
            "normal": "T_MZ_TPL_%s_Normal.png" % name if textures and not any(emission) else None,
            "ms": "T_MZ_TPL_%s_MS.png" % name if ms else None,
            "metallic": metallic, "smoothness": smoothness, "alphaClip": False,
            "emission": list(emission), "emissionIntensity": intensity, "shader": shader}


MATERIALS = {
    STONE: mat_info(STONE, smoothness=0.12),
    CARVE: mat_info(CARVE, smoothness=0.12),
    FLOOR: mat_info(FLOOR, smoothness=0.16),
    METAL: mat_info(METAL, ms=True, metallic=1.0, smoothness=0.6),
    PROPS: mat_info(PROPS, ms=True, smoothness=0.25),
    WATER: mat_info(WATER, smoothness=0.9, shader="MapWater", textures=False),
    EXITGLOW: mat_info(EXITGLOW, emission=(0.3, 0.95, 0.4), intensity=3.0),
    FIREGLOW: mat_info(FIREGLOW, emission=(1.0, 0.55, 0.16), intensity=3.5),
}


# ----------------------------------------------------------------------------- UV spaces
def uv_stone(xm, row, zr):
    return (xm / 7.0, (row * C + zr) / 7.0)


def uv_carve(region, s, t):
    return ((region[0] + s) / 7.0, (region[1] + t) / 7.0)


class Frame:
    """A wall face: s runs along it, z up, d out of it. soff shifts s into the sheet's metres."""

    def __init__(self, origin, along, normal, soff=0.0):
        self.o, self.a, self.n, self.soff = Vector(origin), Vector(along), Vector(normal), soff

    def p(self, s, z, d=0.0):
        return self.o + self.a * s + self.n * d + Vector((0, 0, z))


def block(mb, F, s0, s1, z0, z1, d, uv, mat=STONE, jd=JD, ch=CH, edges=(1, 1, 1, 1), chip=None):
    """A stone's face with chamfered edges falling to the joint line. edges: left, right, bottom, top. uv(s, z).
    chip: (corner 0..3 = bl, br, tr, tl; size) breaks that corner off."""
    eL, eR, eB, eT = edges
    i0, i1, k0, k1 = s0 + ch * eL, s1 - ch * eR, z0 + ch * eB, z1 - ch * eT
    P = lambda s, z, dd: F.p(s, z, dd)
    U = lambda s, z: uv(s, z)
    inner = [(i0, k0), (i1, k0), (i1, k1), (i0, k1)]
    outer = [(s0, z0), (s1, z0), (s1, z1), (s0, z1)]
    poly = []                                    # inner polygon points, with the chip's two points in place of its corner
    cut = {}
    for c in range(4):
        if chip and chip[0] == c:
            size = chip[1]
            (ps, pz), (ns, nz) = inner[c - 1], inner[(c + 1) % 4]
            cs, cz = inner[c]
            l1 = math.hypot(ps - cs, pz - cz)
            l2 = math.hypot(ns - cs, nz - cz)
            a = (cs + (ps - cs) * size / l1, cz + (pz - cz) * size / l1)
            b = (cs + (ns - cs) * size / l2, cz + (nz - cz) * size / l2)
            poly += [a, b]
            cut[c] = (a, b)
        else:
            poly.append(inner[c])
    mb.face([P(s, z, d) for s, z in poly], [U(s, z) for s, z in poly], mat, n=F.n)
    flags = [eB, eR, eT, eL]
    for e in range(4):
        c0, c1 = e, (e + 1) % 4
        a = cut[c0][1] if c0 in cut else inner[c0]
        b = cut[c1][0] if c1 in cut else inner[c1]
        if not flags[e]:
            continue
        o0, o1 = outer[c0], outer[c1]
        d0 = -jd if (flags[e]) else d
        mb.face([P(o0[0], o0[1], d0), P(o1[0], o1[1], d0), P(b[0], b[1], d), P(a[0], a[1], d)],
                [U(*o0), U(*o1), U(*b), U(*a)], mat, n=F.n)
    for c, (a, b) in cut.items():
        o = outer[c]
        mb.face([P(a[0], a[1], d), P(b[0], b[1], d), P(o[0], o[1], -jd)], [U(*a), U(*b), U(*o)], mat, n=F.n)


def strip(mb, F, s0, s1, prof, uv, mat, cuts=None):
    """Extrude a profile [(z, d), ...] along s. uv(s, z)."""
    ss = [s0] + sorted(c for c in (cuts or []) if s0 < c < s1) + [s1]
    for a, b in zip(ss[:-1], ss[1:]):
        for (z0, d0), (z1, d1) in zip(prof[:-1], prof[1:]):
            mb.face([F.p(a, z0, d0), F.p(b, z0, d0), F.p(b, z1, d1), F.p(a, z1, d1)],
                    [uv(a, z0), uv(b, z0), uv(b, z1), uv(a, z1)], mat, n=F.n + Vector((0, 0, 0.001 * (d0 - d1))))


def ashlar(mb, F, s0, s1, z0, rows, rng, top_rows=None, chip_p=0.2, proud=(-0.012, 0.014)):
    """Courses of chamfered blocks from z0 up; rows: the sheet row of each course."""
    for i, r in enumerate(rows):
        za = z0 + i * C
        xs = [x - F.soff for x in TX.STONE_ROWS[r]]
        cuts = [x for x in xs if s0 + 0.4 < x < s1 - 0.4]
        e = [s0] + cuts + [s1]
        for a, b in zip(e[:-1], e[1:]):
            d = rng.uniform(*proud)
            chip = (rng.randrange(4), rng.uniform(0.05, 0.16)) if rng.random() < chip_p else None
            block(mb, F, a, b, za, za + C, d, lambda s, z, r=r, za=za: uv_stone(s + F.soff, r, z - za), chip=chip)
    # a backing plane behind the joints: no pinholes where three stones meet
    zb = z0 + len(rows) * C
    back = -JD - 0.002
    mb.face([F.p(s0, z0, back), F.p(s1, z0, back), F.p(s1, zb, back), F.p(s0, zb, back)],
            [uv_stone(s0 + F.soff, rows[0], 0.01)] * 4, STONE, n=F.n)


def mono_quad(mb, F, s0, s1, z0, z1, d0=0.0, d1=None, s_anchor=None, horizontal=False, n=None):
    """A face of the dark monolith stone; split so the sheet's 1.75 x 3.5 m region repeats. d0/d1: depth at z0/z1 (or at s0/s1 with horizontal)."""
    d1 = d0 if d1 is None else d1
    sa = s0 if s_anchor is None else s_anchor
    R = TX.R_MONO
    s_cuts = [sa + 1.75 * k for k in range(-8, 9) if s0 < sa + 1.75 * k < s1]
    z_cuts = [3.5 * k for k in range(1, 6) if z0 < 3.5 * k < z1]
    ss = [s0] + s_cuts + [s1]
    zz = [z0] + z_cuts + [z1]
    for a, b in zip(ss[:-1], ss[1:]):
        for c, e in zip(zz[:-1], zz[1:]):
            def dep(s, z):
                t = (s - s0) / (s1 - s0) if horizontal else (z - z0) / (z1 - z0)
                return d0 + (d1 - d0) * t
            ua = (a - sa) % 1.75
            ub = ua + (b - a)
            va = c % 3.5
            vb = va + (e - c)
            mb.face([F.p(a, c, dep(a, c)), F.p(b, c, dep(b, c)), F.p(b, e, dep(b, e)), F.p(a, e, dep(a, e))],
                    [uv_carve(R, ua, va), uv_carve(R, ub, va), uv_carve(R, ub, vb), uv_carve(R, ua, vb)], CARVE, n=n if n is not None else F.n)


def skirt(mb, F, s0, s1, d_face, rng, w_end=0.14, hgt=0.016):
    """Sand drifted against the wall's foot: a low wedge with a wandering edge."""
    R = TX.R_SAND
    n = max(2, int(round((s1 - s0) / 0.42)))
    ss = [s0 + (s1 - s0) * i / n for i in range(n + 1)]
    ws = [w_end] + [rng.uniform(0.1, 0.44) for _ in range(n - 1)] + [w_end]
    for i in range(n):
        a, b = ss[i], ss[i + 1]
        va, vb = (a - s0) % 3.5, (a - s0) % 3.5 + (b - a)
        if vb > 3.5:
            va, vb = 0.0, b - a
        mb.face([F.p(a, hgt, d_face - 0.01), F.p(b, hgt, d_face - 0.01), F.p(b, 0.0, d_face + ws[i + 1]), F.p(a, 0.0, d_face + ws[i])],
                [uv_carve(R, 0.03, va), uv_carve(R, 0.03, vb), uv_carve(R, 0.05 + ws[i + 1] * 1.25, vb), uv_carve(R, 0.05 + ws[i] * 1.25, va)],
                CARVE, n=(0, 0, 1))


# ----------------------------------------------------------------------------- wall segments
# Profiles: (z, depth from the collider face). Every course line dips to the joint.
P_PLINTH = [(0.0, 0.05), (0.74, 0.05), (0.845, 0.0), (C, -JD)]
P_FRIEZE = [(2 * C, -JD), (2 * C + 0.03, 0.04), (2 * C + 0.28, 0.04), (2 * C + 0.32, -0.04),
            (2 * C + 1.43, -0.04), (2 * C + 1.47, 0.04), (2 * C + 1.72, 0.04), (4 * C, -JD)]
P_BAND = [(8 * C, -JD), (8 * C + 0.03, 0.04), (9 * C - 0.03, 0.04), (9 * C, -JD)]
P_COPING = [(15 * C, 0.0), (15 * C + 0.03, 0.04), (H, 0.04)]


def uv_plinth(F):
    return lambda s, z: uv_carve(TX.R_PLINTH, s + F.soff, z)


def uv_frieze(F):
    return lambda s, z: uv_carve(TX.R_FRIEZE, s + F.soff, z - 2 * C)


def uv_band(F, z0):
    return lambda s, z: uv_carve(TX.R_BAND, s + F.soff, z - z0)


def disc(mb, F, s, z, r, d_rim, d_top, uv, mat=CARVE, seg=14):
    """A low dome (the sun disc of the frieze), planar UV."""
    ring = [(s + r * math.cos(2 * math.pi * i / seg), z + r * math.sin(2 * math.pi * i / seg)) for i in range(seg)]
    mid = [(s + r * 0.55 * math.cos(2 * math.pi * i / seg), z + r * 0.55 * math.sin(2 * math.pi * i / seg)) for i in range(seg)]
    dm = d_rim + (d_top - d_rim) * 0.8
    for i in range(seg):
        j = (i + 1) % seg
        mb.face([F.p(*ring[i], d_rim), F.p(*ring[j], d_rim), F.p(*mid[j], dm), F.p(*mid[i], dm)],
                [uv(*ring[i]), uv(*ring[j]), uv(*mid[j]), uv(*mid[i])], mat, n=F.n)
        mb.face([F.p(*mid[i], dm), F.p(*mid[j], dm), F.p(s, z, d_top)], [uv(*mid[i]), uv(*mid[j]), uv(s, z)], mat, n=F.n)


def wall_upper(mb, F, rng, rows9):
    """Everything above the frieze zone shared by all variants: band, one more course, the plain upper face, coping."""
    strip(mb, F, -3.0, 3.0, P_BAND, uv_band(F, 8 * C), CARVE)
    ashlar(mb, F, -3.0, 3.0, 9 * C, [rows9], rng)
    # never seen in play: one face, the sheet tiles up it
    mb.face([F.p(-3, 10 * C, -JD), F.p(3, 10 * C, -JD), F.p(3, 10 * C + CH, 0), F.p(-3, 10 * C + CH, 0)],
            [uv_stone(0.5, 2, 0), uv_stone(6.5, 2, 0), uv_stone(6.5, 2, CH), uv_stone(0.5, 2, CH)], STONE, n=F.n)
    mb.face([F.p(-3, 10 * C + CH, 0), F.p(3, 10 * C + CH, 0), F.p(3, 15 * C, 0), F.p(-3, 15 * C, 0)],
            [uv_stone(0.5, 2, CH), uv_stone(6.5, 2, CH), uv_stone(6.5, 7, 0), uv_stone(0.5, 7, 0)], STONE, n=F.n)
    strip(mb, F, -3.0, 3.0, P_COPING, uv_band(F, 15 * C), CARVE)


def wall_cap(mb):
    mb.face([(-0.54, -3, H), (0.54, -3, H), (0.54, 3, H), (-0.54, 3, H)],
            [uv_stone(0.5, 0, 0.1), uv_stone(0.5, 0, 0.8), uv_stone(6.5, 0, 0.8), uv_stone(6.5, 0, 0.1)], STONE, n=(0, 0, 1))


ROWS = {  # sheet rows for courses 1, 4..7, 9 on each face: the variants and the two faces never show the same stack
    ("A", 1): (1, (4, 5, 6, 7), 1), ("A", -1): (5, (2, 7, 0, 3), 6),
    ("B", 1): (3, (6, 1, 4, 2), 5), ("B", -1): (7, (0, 5, 2, 6), 3),
    ("C", 1): (6, (3, 0, 5, 1), 7), ("C", -1): (2, (1, 6, 3, 4), 0),
}


def wall(name, variant, seed):
    mb = MB(name)
    rng = random.Random(seed)
    for side in (1, -1):
        F = Frame((side * 0.5, 0, 0), (0, 1, 0), (side, 0, 0), soff=3.5)
        r1, r47, r9 = ROWS[(variant, side)]
        if variant == "C":
            false_door(mb, F, rng, r1, r47)
        else:
            strip(mb, F, -3.0, 3.0, P_PLINTH, uv_plinth(F), CARVE)
            skirt(mb, F, -3.0, 3.0, 0.05, rng)
            ashlar(mb, F, -3.0, 3.0, C, [r1], rng)
            strip(mb, F, -3.0, 3.0, P_FRIEZE, uv_frieze(F), CARVE)
            disc(mb, F, 0.0, 2 * C + TX.FRIEZE_LO + 0.66, 0.285, -0.04, -0.005, uv_frieze(F))
            if variant == "A":
                ashlar(mb, F, -3.0, 3.0, 4 * C, list(r47), rng)
            else:
                ashlar(mb, F, -3.0, -1.75, 4 * C, list(r47), rng)
                ashlar(mb, F, 1.75, 3.0, 4 * C, list(r47), rng)
                R = TX.R_PANEL
                block(mb, F, -1.75, 1.75, 4 * C, 8 * C, -0.065, lambda s, z: uv_carve(R, s + 1.75, z - 4 * C), mat=CARVE, ch=0.05)
        wall_upper(mb, F, rng, r9)
    wall_cap(mb)
    return mb


def false_door(mb, F, rng, r1, r47):
    """Variant C: a false door of dark stone, stepped back to 0.23 m, the wall's own courses beside and above it."""
    YO, ZT = 1.5, 7 * C                       # outer half width and top of the frame
    for a, b in ((-3.0, -YO), (YO, 3.0)):
        strip(mb, F, a, b, P_PLINTH, uv_plinth(F), CARVE)
        skirt(mb, F, a, b, 0.05, rng)
        ashlar(mb, F, a, b, C, [r1], rng)
        strip(mb, F, a, b, P_FRIEZE, uv_frieze(F), CARVE)
        ashlar(mb, F, a, b, 4 * C, list(r47[:3]), rng)
    ashlar(mb, F, -3.0, 3.0, 7 * C, [r47[3]], rng)
    skirt(mb, F, -YO, YO, 0.05, rng, w_end=0.2)
    # nested frames: (half width, top, depth of the face inside this frame)
    steps = [(YO, ZT, 0.05), (1.2, ZT - 0.32, -0.07), (0.9, ZT - 0.62, -0.15), (0.6, ZT - 0.92, -0.23)]
    # the outer frame's returns, deep enough to close the wall's recessed bands
    for s in (-1, 1):
        mb.face([F.p(s * YO, 0, -0.07), F.p(s * YO, 0, 0.05), F.p(s * YO, ZT, 0.05), F.p(s * YO, ZT, -0.07)],
                [uv_carve(TX.R_MONO, 0.02, 0.0), uv_carve(TX.R_MONO, 0.14, 0.0), uv_carve(TX.R_MONO, 0.14, 3.4), uv_carve(TX.R_MONO, 0.02, 3.4)],
                CARVE, n=F.a * s)
    mb.face([F.p(-YO, ZT, -0.07), F.p(YO, ZT, -0.07), F.p(YO, ZT, 0.05), F.p(-YO, ZT, 0.05)],
            [uv_carve(TX.R_MONO, 0.0, 0.02), uv_carve(TX.R_MONO, 1.75, 0.02), uv_carve(TX.R_MONO, 1.75, 0.14), uv_carve(TX.R_MONO, 0.0, 0.14)],
            CARVE, n=(0, 0, 1))
    for (ya, za, da), (yb, zb, db) in zip(steps[:-1], steps[1:]):
        # the face between two frames: jambs and lintel
        mono_quad(mb, F, -ya, -yb, 0.0, zb, da, s_anchor=-ya)
        mono_quad(mb, F, yb, ya, 0.0, zb, da, s_anchor=yb)
        mono_quad(mb, F, -ya, ya, zb, za, da, s_anchor=-ya)
        # the reveal down to the next face
        for s in (-1, 1):
            mb.face([F.p(s * yb, 0, da), F.p(s * yb, 0, db), F.p(s * yb, zb, db), F.p(s * yb, zb, da)],
                    [uv_carve(TX.R_MONO, 0.3, 0.0), uv_carve(TX.R_MONO, 0.3 + da - db, 0.0), uv_carve(TX.R_MONO, 0.3 + da - db, 3.4),
                     uv_carve(TX.R_MONO, 0.3, 3.4)], CARVE, n=F.a * -s)
        mb.face([F.p(-yb, zb, da), F.p(yb, zb, da), F.p(yb, zb, db), F.p(-yb, zb, db)],
                [uv_carve(TX.R_MONO, 0.0, 0.5), uv_carve(TX.R_MONO, 1.75, 0.5), uv_carve(TX.R_MONO, 1.75, 0.5 + da - db), uv_carve(TX.R_MONO, 0.0, 0.5 + da - db)],
                CARVE, n=(0, 0, -1))
    # the leaves: two halves with a seam, and the rolled drum under the lintel
    yl, zl, dl = steps[-1]
    for s in (-1, 1):
        a, b = (0.012, yl) if s > 0 else (-yl, -0.012)
        mono_quad(mb, F, a, b, 0.0, zl - 0.2, dl, s_anchor=-yl)
    mb.face([F.p(-0.012, 0, dl), F.p(0, 0, dl - 0.012), F.p(0, zl - 0.2, dl - 0.012), F.p(-0.012, zl - 0.2, dl)],
            [uv_carve(TX.R_MONO, 0.8, 0), uv_carve(TX.R_MONO, 0.82, 0), uv_carve(TX.R_MONO, 0.82, 3.4), uv_carve(TX.R_MONO, 0.8, 3.4)], CARVE, n=F.n)
    mb.face([F.p(0.012, 0, dl), F.p(0, 0, dl - 0.012), F.p(0, zl - 0.2, dl - 0.012), F.p(0.012, zl - 0.2, dl)],
            [uv_carve(TX.R_MONO, 0.84, 0), uv_carve(TX.R_MONO, 0.82, 0), uv_carve(TX.R_MONO, 0.82, 3.4), uv_carve(TX.R_MONO, 0.84, 3.4)], CARVE, n=F.n)
    zc, rr, seg = zl - 0.1, 0.1, 6
    for i in range(seg):
        a0, a1 = math.pi * i / seg, math.pi * (i + 1) / seg
        z0, d0 = zc - rr * math.cos(a0), dl + rr * math.sin(a0) * 0.8
        z1, d1 = zc - rr * math.cos(a1), dl + rr * math.sin(a1) * 0.8
        mb.face([F.p(-yl, z0, d0), F.p(yl, z0, d0), F.p(yl, z1, d1), F.p(-yl, z1, d1)],
                [uv_carve(TX.R_MONO, 0.1, 1.0 + 0.05 * i), uv_carve(TX.R_MONO, 1.3, 1.0 + 0.05 * i),
                 uv_carve(TX.R_MONO, 1.3, 1.05 + 0.05 * i), uv_carve(TX.R_MONO, 0.1, 1.05 + 0.05 * i)], CARVE, n=F.n)
    # threshold slab
    mono_quad(mb, F, -1.2, 1.2, 0.0, 0.16, 0.02, s_anchor=-1.2)
    mb.face([F.p(-1.2, 0.16, 0.02), F.p(1.2, 0.16, 0.02), F.p(1.2, 0.16, -0.23), F.p(-1.2, 0.16, -0.23)],
            [uv_carve(TX.R_MONO, 0.0, 0.2), uv_carve(TX.R_MONO, 1.75, 0.2), uv_carve(TX.R_MONO, 1.75, 0.45), uv_carve(TX.R_MONO, 0.0, 0.45)], CARVE, n=(0, 0, 1))


# ----------------------------------------------------------------------------- piers (node pieces)
def ring_pts(w, c, z):
    """Square of half width w with its corners cut by c, counter-clockwise from the +X face's -Y end."""
    return [Vector(p + (z,)) for p in ((w, -w + c), (w, w - c), (w - c, w), (-w + c, w), (-w, w - c), (-w, -w + c), (-w + c, -w), (w - c, -w))]


SIDES = ("+X", "+Y", "-X", "-Y")


def pier(mb, prof, arms=(), cc=0.035, skip=None, slim=0.42, cols3=True):
    """Sweep a cut-corner square up a profile. prof: [(z, half width, mode)], the mode names the sheet of the stretch that starts there:
    ("stone", row, z0) | ("frieze",) | ("band", z0) | ("plinth",) | ("metal", v0) | None to leave the stretch out.
    Faces toward an arm (a wall runs into them) keep only their outer strips. skip(side, mode, z0, z1) -> True drops a main face."""
    for (z0, w0, mode), (z1, w1, _) in zip(prof[:-1], prof[1:]):
        if mode is None:
            continue
        r0, r1 = ring_pts(w0, cc, z0), ring_pts(w1, cc, z1)

        def uv(s, z, w):
            kind = mode[0]
            if kind == "stone":
                return uv_stone(s * (0.5 / 0.56), mode[1], z - mode[2])
            if kind == "frieze":
                return uv_carve(TX.R_FRIEZE, s, z - 2 * C)
            if kind == "band":
                return uv_carve(TX.R_BAND, s, z - mode[1])
            if kind == "plinth":
                return uv_carve(TX.R_PLINTH, s, z)
            if kind == "metal":
                return METAL_UV(mode[1], s + 0.65, z - mode[2])
            raise ValueError(kind)

        mat = STONE if mode[0] == "stone" else METAL if mode[0] == "metal" else CARVE
        for k in range(4):
            side = SIDES[k]
            a0, b0, a1, b1 = r0[2 * k], r0[2 * k + 1], r1[2 * k], r1[2 * k + 1]
            nrm = Vector(((1, 0, 0), (0, 1, 0), (-1, 0, 0), (0, -1, 0))[k])
            # main face, s from -(w - c) to +(w - c)
            sa0, sb0, sa1, sb1 = -(w0 - cc), (w0 - cc), -(w1 - cc), (w1 - cc)
            if not (skip and skip(side, mode, z0, z1)):
                cols = [(-9, -slim), (-slim, slim), (slim, 9)] if cols3 else [(-9, 9)]
                for ci, (ca, cb) in enumerate(cols):
                    if cols3 and ci == 1 and side in arms:
                        continue
                    def at(t, lo):
                        s = (sa0 if lo else sa1) + ((sb0 if lo else sb1) - (sa0 if lo else sa1)) * t
                        return s
                    def pt(s, lo):
                        a, b = (a0, b0) if lo else (a1, b1)
                        sa, sb = (sa0, sb0) if lo else (sa1, sb1)
                        t = (s - sa) / (sb - sa)
                        return a + (b - a) * t
                    l0, h0 = max(ca, sa0), min(cb, sb0)
                    l1, h1 = max(ca, sa1), min(cb, sb1)
                    mb.face([pt(l0, True), pt(h0, True), pt(h1, False), pt(l1, False)],
                            [uv(l0, z0, w0), uv(h0, z0, w0), uv(h1, z1, w1), uv(l1, z1, w1)], mat, n=nrm + Vector((0, 0, 0.01 * (w0 - w1))))
            # the cut corner after this face
            c0, d0_, c1, d1_ = r0[2 * k + 1], r0[(2 * k + 2) % 8], r1[2 * k + 1], r1[(2 * k + 2) % 8]
            nn = nrm + Vector(((0, 1, 0), (-1, 0, 0), (0, -1, 0), (1, 0, 0))[k])
            mb.face([c0, d0_, d1_, c1], [uv(sb0, z0, w0), uv(sb0 + cc * 1.4, z0, w0), uv(sb1 + cc * 1.4, z1, w1), uv(sb1, z1, w1)], mat, n=nn)


def pier_frame(side, w):
    k = SIDES.index(side)
    nrm = Vector(((1, 0, 0), (0, 1, 0), (-1, 0, 0), (0, -1, 0))[k])
    along = Vector(((0, 1, 0), (-1, 0, 0), (0, -1, 0), (1, 0, 0))[k])
    return Frame(nrm * w, along, nrm)


def drum(z0, w, row, z1=None, wj=None):
    """Profile points of one stone drum of the shaft, with its bed joints."""
    z1 = z0 + C if z1 is None else z1
    wj = w - 0.02 if wj is None else wj
    return [(z0, wj, ("stone", row, z0)), (z0 + 0.03, w, ("stone", row, z0)), (z1 - 0.03, w, ("stone", row, z0))]


def node_profile():
    p = [(0.0, 0.60, ("plinth",)), (0.70, 0.60, ("plinth",)), (0.84, 0.565, ("plinth",))]
    p += drum(C, 0.56, 3)
    p += [(2 * C, 0.54, ("frieze",)), (2 * C + 0.03, 0.60, ("frieze",)), (2 * C + 0.28, 0.60, ("frieze",)), (2 * C + 0.32, 0.56, ("frieze",)),
          (2 * C + 1.43, 0.56, ("frieze",)), (2 * C + 1.47, 0.60, ("frieze",)), (2 * C + 1.72, 0.60, ("frieze",))]
    for i, row in zip(range(4, 8), (0, 5, 2, 7)):
        p += drum(i * C, 0.56, row)
    p += [(8 * C, 0.54, ("band", 8 * C)), (8 * C + 0.03, 0.60, ("band", 8 * C)), (9 * C - 0.03, 0.60, ("band", 8 * C))]
    p += drum(9 * C, 0.56, 4)
    p += [(10 * C, 0.54, ("stone", 2, 10 * C)), (10 * C + 0.03, 0.56, ("stone", 2, 10 * C)), (15 * C - 0.03, 0.56, ("stone", 2, 10 * C))]
    p += [(15 * C, 0.54, ("band", 15 * C)), (15 * C + 0.03, 0.60, ("band", 15 * C)), (H - 0.03, 0.60, ("band", 15 * C)), (H, 0.57, None)]
    return p


def pier_cap(mb, w, z, cc=0.035, mat=STONE):
    pts = ring_pts(w, cc, z)
    mb.face(pts, [uv_stone((p.x * 0.5 / 0.6), 0, 0.44 + p.y * 0.5) for p in pts], mat, n=(0, 0, 1))


def pier_skirt(mb, w, rng, out=0.26, hgt=0.02):
    R = TX.R_SAND
    n = 16
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n

        def sq(a, r):          # a point on a rounded square of "radius" r
            x, y = math.cos(a), math.sin(a)
            k = r / (abs(x) ** 4 + abs(y) ** 4) ** 0.25
            return x * k, y * k
        i0, i1 = sq(a0, w - 0.02), sq(a1, w - 0.02)
        o0, o1 = sq(a0, w + out + 0.07 * math.sin(i * 2.4)), sq(a1, w + out + 0.07 * math.sin((i + 1) * 2.4))
        v0, v1 = 3.4 * i / n, 3.4 * (i + 1) / n
        mb.face([Vector((i0[0], i0[1], hgt)), Vector((i1[0], i1[1], hgt)), Vector((o1[0], o1[1], 0)), Vector((o0[0], o0[1], 0))],
                [uv_carve(R, 0.03, v0), uv_carve(R, 0.03, v1), uv_carve(R, 0.45, v1), uv_carve(R, 0.45, v0)], CARVE, n=(0, 0, 1))


def node(name, arms, seed):
    mb = MB(name)
    rng = random.Random(seed)
    free = [s for s in SIDES if s not in arms]
    end_face = "+Y" if name.endswith("NodeEnd") else None

    def skip(side, mode, z0, z1):
        return side == end_face and mode[0] == "stone" and z0 > 4 * C + 0.02 and z1 < 8 * C - 0.02

    pier(mb, node_profile(), arms=arms, skip=skip)
    pier_cap(mb, 0.57, H)
    pier_skirt(mb, 0.60, rng)
    for side in free:
        F = pier_frame(side, 0.0)
        disc(mb, F, 0.0, 2 * C + TX.FRIEZE_LO + 0.60, 0.345, 0.56, 0.60, lambda s, z: uv_carve(TX.R_FRIEZE, s, z - 2 * C))
    if end_face:
        F = pier_frame(end_face, 0.56)
        R = TX.R_TALL
        s0, s1, z0, z1 = -0.525, 0.525, 4 * C + 0.03, 8 * C - 0.03
        mb.face([F.p(s0, z0), F.p(s1, z0), F.p(s1, z1), F.p(s0, z1)],
                [uv_carve(R, 0.0, 0.0), uv_carve(R, 1.1, 0.0), uv_carve(R, 1.1, 3.5), uv_carve(R, 0.0, 3.5)], CARVE, n=F.n)
    return mb


# ----------------------------------------------------------------------------- floor
def floor(name, seed, cracked):
    """8 x 8 flagstones of 1.75 m. Each takes one of the sheet's 16 stones, turned any way; edges meet on the joint lines at one height."""
    mb = MB(name)
    rng = random.Random(seed)
    S = 1.75
    plain = [i for i, k in enumerate(TX.FLOOR_KIND) if k == 0]
    marked = [i for i, k in enumerate(TX.FLOOR_KIND) if k != 0]
    zj, ch = -0.02, 0.05
    for j in range(8):
        for i in range(8):
            x0, y0 = -7 + i * S, -7 + j * S
            t = rng.choice(marked) if rng.random() < cracked else rng.choice(plain)
            rot = rng.randrange(4)
            tu, tv = (t % 4) * S, (t // 4) * S
            top = rng.uniform(0.0, 0.01)
            tilt = [top + rng.uniform(-0.004, 0.004) for _ in range(4)]

            def uv(x, y):
                lx, ly = x - x0, y - y0
                for _ in range(rot):
                    lx, ly = ly, S - lx
                return ((tu + lx) / 7.0, (tv + ly) / 7.0)
            outer = [(x0, y0), (x0 + S, y0), (x0 + S, y0 + S), (x0, y0 + S)]
            inner = [(x0 + ch, y0 + ch), (x0 + S - ch, y0 + ch), (x0 + S - ch, y0 + S - ch), (x0 + ch, y0 + S - ch)]
            mb.face([(x, y, tilt[k]) for k, (x, y) in enumerate(inner)], [uv(x, y) for x, y in inner], FLOOR, n=(0, 0, 1))
            for e in range(4):
                a, b = e, (e + 1) % 4
                mb.face([outer[a] + (zj,), outer[b] + (zj,), inner[b] + (tilt[b],), inner[a] + (tilt[a],)],
                        [uv(*outer[a]), uv(*outer[b]), uv(*inner[b]), uv(*inner[a])], FLOOR, n=(0, 0, 1))
    return mb


# ----------------------------------------------------------------------------- rim
def rim(name):
    """Outer apron wall, 1 x 7 x 5 m. Nothing passes x = +-0.5: its faces sit 5 cm inside the box."""
    mb = MB(name)
    rng = random.Random(77)
    for side in (-1, 1):
        F = Frame((side * 0.45, 0, 0), (0, 1, 0), (side, 0, 0), soff=3.5)
        strip(mb, F, -3.5, 3.5, P_PLINTH, uv_plinth(F), CARVE)
        if side < 0:
            for r, i in ((2, 1), (5, 2), (0, 3)):
                za = i * C
                xs = [-3.5] + [x - 3.5 for x in TX.STONE_ROWS[r]] + [3.5]
                for a, b in zip(xs[:-1], xs[1:]):
                    edges = (0 if a == -3.5 else 1, 0 if b == 3.5 else 1, 1, 1)
                    block(mb, F, a, b, za, za + C, rng.uniform(-0.006, 0.008), lambda s, z, r=r, za=za: uv_stone(s + 3.5, r, z - za), edges=edges)
            back = -JD - 0.002
            mb.face([F.p(-3.5, C, back), F.p(3.5, C, back), F.p(3.5, 4 * C, back), F.p(-3.5, 4 * C, back)], [uv_stone(1.0, 2, 0.01)] * 4, STONE, n=F.n)
        else:
            mb.face([F.p(-3.5, C, -JD), F.p(3.5, C, -JD), F.p(3.5, 4 * C, -JD), F.p(-3.5, 4 * C, -JD)],
                    [uv_stone(0, 1, 0), uv_stone(7, 1, 0), uv_stone(7, 4, 0), uv_stone(0, 4, 0)], STONE, n=F.n)
        prof = [(4 * C, -JD), (4 * C + 0.03, 0.05), (5 * C - 0.03, 0.05), (5 * C, 0.0), (5.0, 0.0)]
        strip(mb, F, -3.5, 3.5, prof[:4], uv_band(F, 4 * C), CARVE)
        mb.face([F.p(-3.5, 5 * C, 0), F.p(3.5, 5 * C, 0), F.p(3.5, 5.0, 0), F.p(-3.5, 5.0, 0)],
                [uv_stone(0, 6, 0.1), uv_stone(7, 6, 0.1), uv_stone(7, 6, 0.725), uv_stone(0, 6, 0.725)], STONE, n=F.n)
    mb.face([(-0.45, -3.5, 5.0), (0.45, -3.5, 5.0), (0.45, 3.5, 5.0), (-0.45, 3.5, 5.0)],
            [uv_stone(0, 3, 0.0), uv_stone(0, 3, 0.86), uv_stone(7, 3, 0.86), uv_stone(7, 3, 0.0)], STONE, n=(0, 0, 1))
    return mb


def rim_corner(name):
    mb = MB(name)
    p = [(0.0, 0.60, ("plinth",)), (0.70, 0.60, ("plinth",)), (0.84, 0.565, ("plinth",))]
    for i, row in zip(range(1, 4), (6, 1, 4)):
        p += drum(i * C, 0.56, row)
    p += [(4 * C, 0.54, ("band", 4 * C)), (4 * C + 0.03, 0.60, ("band", 4 * C)), (5 * C - 0.03, 0.60, ("band", 4 * C))]
    p += [(5 * C, 0.54, ("stone", 6, 5 * C - 0.1)), (5 * C + 0.03, 0.57, ("stone", 6, 5 * C - 0.1)), (5.4, 0.57, None)]
    pier(mb, p, cols3=False)
    pier_cap(mb, 0.57, 5.4)
    return mb


# ----------------------------------------------------------------------------- pieces
PIECES = []


def piece(name, budget, size=None, tol=0.01):
    def deco(fn):
        PIECES.append((name, fn, budget, size, tol))
        return fn
    return deco


piece("WallA", 6000)(lambda n: wall(n, "A", 11))
piece("WallB", 6000)(lambda n: wall(n, "B", 12))
piece("WallC", 6000)(lambda n: wall(n, "C", 13))
piece("NodeEnd", 1500)(lambda n: node(n, ("-Y",), 21))
piece("NodeStraight", 1500)(lambda n: node(n, ("-Y", "+Y"), 22))
piece("NodeCorner", 1500)(lambda n: node(n, ("-Y", "+X"), 23))
piece("NodeTee", 1500)(lambda n: node(n, ("-Y", "+Y", "+X"), 24))
piece("NodeCross", 1500)(lambda n: node(n, SIDES, 25))
piece("FloorA", 3000)(lambda n: floor(n, 31, 0.1))
piece("FloorB", 3000)(lambda n: floor(n, 32, 0.45))
piece("Rim", 1500)(rim)
piece("RimCorner", 400)(rim_corner)

# ----------------------------------------------------------------------------- prop helpers
BRONZE, GOLD, LAPIS, AMBER = 0, 1, 2, 3


def muv(sw, u, v):
    """A point of one of the metal sheet's four 1 m swatches."""
    u = min(max(u, 0.015), 0.985)
    v = min(max(v, 0.015), 0.985)
    return ((sw % 2 + u) / 2.0, (sw // 2 + v) / 2.0)


def METAL_UV(sw, s, t):
    return muv(sw, s / 1.32, t)


def puv(R, u, v):
    return (R[0] + (R[2] - R[0]) * u, R[1] + (R[3] - R[1]) * v)


def mono_uv(a, b):
    return uv_carve(TX.R_MONO, min(max(a, 0.0), 1.75), min(max(b, 0.0), 3.5))


def lathe(mb, prof, seg, uv, mat, cx=0.0, cy=0.0, a0=0.0, a1=2 * math.pi, flat=False, vs=None):
    """Turn a profile [(r, z)] about Z at (cx, cy). The outside is on the right hand of the profile's direction.
    uv(fu, fv, x, y, z): fu round the turn, fv along the profile (by length, or the values in vs)."""
    if vs is None:
        ln = [0.0]
        for (r0, z0), (r1, z1) in zip(prof[:-1], prof[1:]):
            ln.append(ln[-1] + math.hypot(r1 - r0, z1 - z0))
        vs = [l / ln[-1] for l in ln]
    for i in range(len(prof) - 1):
        (r0, z0), (r1, z1) = prof[i], prof[i + 1]
        for k in range(seg):
            f0, f1 = k / seg, (k + 1) / seg
            t0, t1 = a0 + (a1 - a0) * f0, a0 + (a1 - a0) * f1
            tm = (t0 + t1) / 2
            P = lambda r, t, z: (cx + r * math.cos(t), cy + r * math.sin(t), z)
            pts = [P(r0, t0, z0), P(r0, t1, z0), P(r1, t1, z1), P(r1, t0, z1)]
            uvs = [uv(f0, vs[i], *pts[0]), uv(f1, vs[i], *pts[1]), uv(f1, vs[i + 1], *pts[2]), uv(f0, vs[i + 1], *pts[3])]
            dr, dz = r1 - r0, z1 - z0
            n = (dz * math.cos(tm), dz * math.sin(tm), -dr)
            mb.face(pts, uvs, mat, n=n, flat=flat)


def bm_hexa(bm, bottom, top, bevel=0.0, seg=1):
    """A six-sided solid from two quads (same winding, counter-clockwise from above)."""
    vs = [bm.verts.new(p) for p in list(bottom) + list(top)]
    fs = [bm.faces.new((vs[3], vs[2], vs[1], vs[0])), bm.faces.new((vs[4], vs[5], vs[6], vs[7]))]
    for i in range(4):
        j = (i + 1) % 4
        fs.append(bm.faces.new((vs[i], vs[j], vs[4 + j], vs[4 + i])))
    if bevel > 0:
        edges = list({e for f in fs for e in f.edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=seg, affect="EDGES", profile=0.5)
    return vs


def bm_box(bm, lo, hi, bevel=0.0, top=(1.0, 1.0), shift=(0.0, 0.0), seg=1):
    """A box; top scales its upper face about the centre, shift slides it."""
    cx, cy = (lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2
    hx, hy = (hi[0] - lo[0]) / 2, (hi[1] - lo[1]) / 2
    b = [(cx - hx, cy - hy, lo[2]), (cx + hx, cy - hy, lo[2]), (cx + hx, cy + hy, lo[2]), (cx - hx, cy + hy, lo[2])]
    t = [(cx + shift[0] - hx * top[0], cy + shift[1] - hy * top[1], hi[2]), (cx + shift[0] + hx * top[0], cy + shift[1] - hy * top[1], hi[2]),
         (cx + shift[0] + hx * top[0], cy + shift[1] + hy * top[1], hi[2]), (cx + shift[0] - hx * top[0], cy + shift[1] + hy * top[1], hi[2])]
    return bm_hexa(bm, b, t, bevel, seg)


def tri_proj(fn, lo, scale=1.0, off=(0.0, 0.0)):
    """Box projection: each face is mapped by the two axes it lies along, measured from lo. fn(a, b) -> uv."""
    def proj(p, n):
        ax = max(range(3), key=lambda i: abs(n[i]))
        if ax == 0:
            a, b = p.y - lo[1], p.z - lo[2]
        elif ax == 1:
            a, b = p.x - lo[0], p.z - lo[2]
        else:
            a, b = p.x - lo[0], p.y - lo[1]
        return fn(a * scale + off[0], b * scale + off[1])
    return proj


def bm_emit(mb, bm, mat, proj, flat=False, drop_below=None):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    for f in bm.faces:
        if drop_below is not None and f.normal.z < -0.9 and all(v.co.z <= drop_below + 1e-4 for v in f.verts):
            continue
        mb.face([v.co.copy() for v in f.verts], [proj(v.co, f.normal) for v in f.verts], mat, n=f.normal, flat=flat)
    bm.free()


def sweep(mb, path, sizes, uv, mat, side=Vector((0, 1, 0)), cap=True, floor=None, rmax=None):
    """A square bar along a path of points; sizes: (width along `side`, thickness) per point."""
    rings = []
    for i, p in enumerate(path):
        p = Vector(p)
        a = Vector(path[max(i - 1, 0)])
        b = Vector(path[min(i + 1, len(path) - 1)])
        t = (b - a).normalized()
        s = side.normalized()
        u = t.cross(s).normalized()
        w, h = sizes[i]
        ring = [p + s * w / 2 + u * h / 2, p - s * w / 2 + u * h / 2, p - s * w / 2 - u * h / 2, p + s * w / 2 - u * h / 2]
        for q in ring:
            if floor is not None:
                q.z = max(q.z, floor)
            if rmax is not None and math.hypot(q.x, q.y) > rmax:
                k = rmax / math.hypot(q.x, q.y)
                q.x, q.y = q.x * k, q.y * k
        rings.append(ring)
    ln = 0.0
    for i in range(len(rings) - 1):
        step = (Vector(path[i + 1]) - Vector(path[i])).length
        for k in range(4):
            j = (k + 1) % 4
            pts = [rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]]
            mid = (pts[0] + pts[1] + pts[2] + pts[3]) / 4
            ctr = (Vector(path[i]) + Vector(path[i + 1])) / 2
            mb.face(pts, [uv(k * 0.25, ln), uv(k * 0.25 + 0.25, ln), uv(k * 0.25 + 0.25, ln + step), uv(k * 0.25, ln + step)], mat, n=mid - ctr)
        ln += step
    if cap:
        for ring, other in ((rings[0], Vector(path[1])), (rings[-1], Vector(path[-2]))):
            c = sum(ring, Vector()) / 4
            mb.face(ring, [uv(0.1, 0.1), uv(0.3, 0.1), uv(0.3, 0.3), uv(0.1, 0.3)], mat, n=c - other)


def mono_top(mb, x0, x1, y0, y1, z, n=(0, 0, 1)):
    """A level face of the monolith stone, split so no part is larger than the sheet's region."""
    xs = [x0] + [x0 + 1.75 * k for k in range(1, 8) if x0 + 1.75 * k < x1 - 1e-6] + [x1]
    ys = [y0] + [y0 + 3.5 * k for k in range(1, 8) if y0 + 3.5 * k < y1 - 1e-6] + [y1]
    for a, b in zip(xs[:-1], xs[1:]):
        for c, e in zip(ys[:-1], ys[1:]):
            mb.face([(a, c, z), (b, c, z), (b, e, z), (a, e, z)], [mono_uv(0, 0), mono_uv(b - a, 0), mono_uv(b - a, e - c), mono_uv(0, e - c)], CARVE, n=n)


# ----------------------------------------------------------------------------- broken wall
def wall_broken(name):
    mb = MB(name)
    rng = random.Random(404)
    # dust and sand where the wall stood
    R = TX.R_SAND
    for k in range(7):
        cx, cy = rng.uniform(-0.9, 0.9), -2.4 + 0.8 * k + rng.uniform(-0.2, 0.2)
        rx, ry = rng.uniform(0.45, 1.0), rng.uniform(0.7, 1.2)
        z = 0.004 + 0.002 * k
        ring = []
        for i in range(10):
            a = 2 * math.pi * i / 10
            r = rng.uniform(0.75, 1.0)
            ring.append((max(-1.98, min(1.98, cx + rx * r * math.cos(a))), max(-2.65, min(2.65, cy + ry * r * math.sin(a)))))
        for i in range(10):
            j = (i + 1) % 10
            uvc = uv_carve(R, 0.32, 1.75)
            ua = uv_carve(R, 0.32 + 0.28 * (ring[i][0] - cx) / rx, 1.75 + (ring[i][1] - cy))
            ub = uv_carve(R, 0.32 + 0.28 * (ring[j][0] - cx) / rx, 1.75 + (ring[j][1] - cy))
            mb.face([(cx, cy, z + 0.012), (ring[i][0], ring[i][1], z), (ring[j][0], ring[j][1], z)], [uvc, ua, ub], CARVE, n=(0, 0, 1))
    # rubble: broken blocks lying flat, none higher than 0.15 m
    bm = bmesh.new()
    for k in range(34):
        big = k < 9
        w, d = (rng.uniform(0.55, 0.95), rng.uniform(0.4, 0.65)) if big else (rng.uniform(0.16, 0.4), rng.uniform(0.14, 0.3))
        hgt = rng.uniform(0.12, 0.148) if big else rng.uniform(0.06, 0.12)
        cx = rng.gauss(0, 0.75)
        cx = max(-1.9 + w, min(1.9 - w, cx))
        cy = rng.uniform(-2.55 + w, 2.55 - w)
        a = rng.uniform(0, math.pi)
        ca, sa = math.cos(a), math.sin(a)
        base, top = [], []
        for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            jx, jy = sx * w / 2 * rng.uniform(0.75, 1.0), sy * d / 2 * rng.uniform(0.75, 1.0)
            base.append((cx + jx * ca - jy * sa, cy + jx * sa + jy * ca, 0.0))
            tx, ty = jx * rng.uniform(0.7, 0.88), jy * rng.uniform(0.7, 0.88)
            top.append((cx + tx * ca - ty * sa, cy + tx * sa + ty * ca, hgt * rng.uniform(0.75, 1.0)))
        bm_hexa(bm, base, top)

    def proj(p, n):
        if n.z > 0.7:
            return uv_stone(1.2 + (p.x + 2.0) * 0.9, 3, 0.25 + ((p.y + 3.0) % 0.4))
        return uv_stone(1.2 + (p.x + 2.0) * 0.9 + (p.y % 0.3), 3, 0.004 + p.z * 0.9)
    bm_emit(mb, bm, STONE, proj, drop_below=0.0)
    # two pieces of the frieze, face up
    for (cx, cy, a, u0) in ((0.9, 0.6, 0.5, 1.2), (-1.05, -1.3, 2.3, 4.5)):
        w, d, hgt = 0.95, 0.7, 0.13
        ca, sa = math.cos(a), math.sin(a)
        loc = lambda x, y, z: (cx + x * ca - y * sa, cy + x * sa + y * ca, z)
        q = [(-w / 2, -d / 2), (w / 2, -d / 2), (w / 2 * 0.8, d / 2), (-w / 2, d / 2 * 0.7)]
        mb.face([loc(x, y, hgt) for x, y in q], [uv_carve(TX.R_FRIEZE, u0 + x, 0.9 + y) for x, y in q], CARVE, n=(0, 0, 1))
        for i in range(4):
            j = (i + 1) % 4
            pa, pb = loc(q[i][0] * 1.08, q[i][1] * 1.08, 0), loc(q[j][0] * 1.08, q[j][1] * 1.08, 0)
            ta, tb = loc(q[i][0], q[i][1], hgt), loc(q[j][0], q[j][1], hgt)
            mb.face([pa, pb, tb, ta], [uv_stone(2.0, 5, 0.3), uv_stone(2.6, 5, 0.3), uv_stone(2.6, 5, 0.45), uv_stone(2.0, 5, 0.45)], STONE,
                    n=(pa[0] + pb[0] - 2 * cx, pa[1] + pb[1] - 2 * cy, 0.3))
    # the stumps: what is left of the wall's foot at each end, inside 0.3 m of it
    for s in (-1, 1):
        bm = bmesh.new()
        y0, y1 = (2.7, 3.0) if s > 0 else (-3.0, -2.7)
        hs = (0.55, 0.42, 0.8, 0.86) if s > 0 else (0.8, 0.7, 0.5, 0.6)
        bm_hexa(bm, [(-0.55, y0, 0), (0.55, y0, 0), (0.55, y1, 0), (-0.55, y1, 0)],
                [(-0.55, y0, hs[0]), (0.55, y0, hs[1]), (0.55, y1, hs[2]), (-0.55, y1, hs[3])])
        bm_hexa(bm, [(-0.5, y0 + 0.04, 0.4), (0.12, y0 + 0.05, 0.4), (0.1, y1 - 0.03, 0.4), (-0.5, y1 - 0.03, 0.4)],
                [(-0.5, y0 + 0.1, 1.25), (0.02, y0 + 0.12, 1.05), (0.06, y1 - 0.03, 1.42), (-0.5, y1 - 0.03, 1.5)])

        def proj2(p, n):
            if abs(n.x) > 0.7:
                return uv_carve(TX.R_PLINTH, 0.9 + (p.y - y0), min(p.z, 0.86))
            return uv_stone(3.2 + (p.x + 0.55) * 0.9, 6, 0.1 + min((p.y - y0) + p.z * 0.4, 0.7))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.normal_update()
        for f in bm.faces:
            if f.normal.z < -0.9:
                continue
            mat = CARVE if abs(f.normal.x) > 0.7 else STONE
            mb.face([v.co.copy() for v in f.verts], [proj2(v.co, f.normal) for v in f.verts], mat, n=f.normal)
        bm.free()
    return mb


# ----------------------------------------------------------------------------- exit
def exit_floor(name):
    mb = MB(name)
    rings = [(3.15, 0.0), (3.09, 0.06), (2.67, 0.06), (2.55, 0.06), (2.53, 0.05)]
    kinds = ["mono", "mono", "gold", "gold"]
    for (ra, za), (rb, zb), kind in zip(rings[:-1], rings[1:], kinds):
        for k in range(4):
            ca, sa = [(1, 0), (0, 1), (-1, 0), (0, -1)][k]

            def P(r, t, z):                       # t along the side, -r..r
                return (ca * r - sa * t, sa * r + ca * t, z)
            for h0, h1 in ((-1.0, 0.0), (0.0, 1.0)):
                pts = [P(ra, ra * h0, za), P(ra, ra * h1, za), P(rb, rb * h1, zb), P(rb, rb * h0, zb)]
                wd = (ra - rb) + abs(za - zb)
                if kind == "mono":
                    uvs = [mono_uv(0.1, 3.2 * abs(h0)), mono_uv(0.1, 3.2 * abs(h1)), mono_uv(0.1 + wd, 3.2 * abs(h1)), mono_uv(0.1 + wd, 3.2 * abs(h0))]
                    mat = CARVE
                else:
                    uvs = [muv(GOLD, 0.1, abs(h0) * 0.9), muv(GOLD, 0.1, abs(h1) * 0.9), muv(GOLD, 0.1 + wd, abs(h1) * 0.9), muv(GOLD, 0.1 + wd, abs(h0) * 0.9)]
                    mat = METAL
                mb.face(pts, uvs, mat, n=(ca * 0.2, sa * 0.2, 1))
    G = TX.G_FLOOR
    g = lambda u, v: (G[0] + (G[2] - G[0]) * u, G[1] + (G[3] - G[1]) * v)
    r = 2.53
    mb.face([(-r, -r, 0.05), (r, -r, 0.05), (r, r, 0.05), (-r, r, 0.05)], [g(0, 0), g(1, 0), g(1, 1), g(0, 1)], EXITGLOW, n=(0, 0, 1), flat=True)
    return mb


def exit_beacon(name):
    """A bronze torch on the boundary's outer face, its bowl burning green. Back at y = 0."""
    mb = MB(name)
    bm = bmesh.new()
    bm_box(bm, (-0.15, 0.0, 1.8), (0.15, 0.05, 4.3), bevel=0.012, top=(0.6, 1.0))
    bm_box(bm, (-0.045, 0.04, 3.86), (0.045, 0.2, 3.96), bevel=0.01)
    bm_emit(mb, bm, METAL, tri_proj(lambda a, b: muv(BRONZE, a, b), (-0.15, 0.0, 1.8), scale=0.38))
    bm = bmesh.new()
    bm_hexa(bm, [(0.12, 0.0, 3.16), (0.5, 0.0, 3.4), (0.5, 0.06, 3.4), (0.12, 0.07, 3.16)],
            [(0.12, 0.0, 3.62), (0.5, 0.0, 3.47), (0.5, 0.06, 3.47), (0.12, 0.07, 3.62)], bevel=0.008)
    bm_hexa(bm, [(-0.5, 0.0, 3.4), (-0.12, 0.0, 3.16), (-0.12, 0.07, 3.16), (-0.5, 0.06, 3.4)],
            [(-0.5, 0.0, 3.47), (-0.12, 0.0, 3.62), (-0.12, 0.07, 3.62), (-0.5, 0.06, 3.47)], bevel=0.008)
    bm_emit(mb, bm, METAL, tri_proj(lambda a, b: muv(GOLD, a, b), (-0.5, 0.0, 3.1), scale=0.9))
    # sun disc on the plate
    for i in range(12):
        a0, a1 = 2 * math.pi * i / 12, 2 * math.pi * (i + 1) / 12
        r = 0.19
        c = (0.0, 0.1, 3.4)
        p0 = (r * math.cos(a0), 0.085, 3.4 + r * math.sin(a0))
        p1 = (r * math.cos(a1), 0.085, 3.4 + r * math.sin(a1))
        mb.face([c, p0, p1], [muv(GOLD, 0.5, 0.5), muv(GOLD, 0.5 + 0.4 * math.cos(a0), 0.5 + 0.4 * math.sin(a0)), muv(GOLD, 0.5 + 0.4 * math.cos(a1), 0.5 + 0.4 * math.sin(a1))],
                METAL, n=(0, 1, 0))
        mb.face([p0, p1, (p1[0], 0.05, p1[2]), (p0[0], 0.05, p0[2])], [muv(GOLD, 0.1, 0.1), muv(GOLD, 0.2, 0.1), muv(GOLD, 0.2, 0.14), muv(GOLD, 0.1, 0.14)], METAL,
                n=(math.cos((a0 + a1) / 2), 0, math.sin((a0 + a1) / 2)))
    prof = [(0.03, 3.72), (0.05, 3.9), (0.15, 4.08), (0.2, 4.26), (0.2, 4.36), (0.165, 4.36), (0.14, 4.3), (0.0, 4.3)]
    lathe(mb, prof, 12, lambda fu, fv, x, y, z: muv(BRONZE, fu, 0.1 + fv * 0.8), METAL, cx=0.0, cy=0.2)
    G = TX.G_FLAME
    fl = [(0.14, 4.3), (0.19, 4.62), (0.15, 5.1), (0.075, 5.6), (0.0, 6.0)]
    lathe(mb, fl, 8, lambda fu, fv, x, y, z: (G[0] + (G[2] - G[0]) * (0.1 + 0.8 * fu), G[1] + (G[3] - G[1]) * (0.03 + 0.94 * (z - 4.3) / 1.7)), EXITGLOW,
          cx=0.0, cy=0.2, a0=math.pi / 2, a1=math.pi / 2 + 2 * math.pi, flat=True)
    return mb


# ----------------------------------------------------------------------------- doors
def collar(z0, z1, w=0.65, wj=0.61, sw=BRONZE):
    m = ("metal", sw, z0)
    return [(z0, wj, m), (z0 + 0.025, w, m), (z1 - 0.025, w, m)]


def door_post(name):
    mb = MB(name)
    p = [(0.0, 0.65, ("plinth",)), (0.70, 0.65, ("plinth",)), (0.84, 0.62, ("plinth",))]
    p += collar(C, 1.075)
    p += drum(1.075, 0.60, 6, z1=2 * C, wj=0.585)
    p += drum(2 * C, 0.60, 1, wj=0.585)
    p += drum(3 * C, 0.60, 4, z1=3.3, wj=0.585)
    p += collar(3.3, 3.5)
    p += [(3.5, 0.60, ("stone", 5, 3.5))]
    p += collar(7.0, 7.2, wj=0.60)
    p += [(7.2, 0.61, ("band", 7.2)), (7.23, 0.65, ("band", 7.2)), (8.045, 0.65, ("band", 7.2))]
    p += drum(8.075, 0.60, 2, z1=10 * C, wj=0.585)
    p += [(10 * C, 0.585, ("stone", 2, 10 * C)), (10 * C + 0.03, 0.60, ("stone", 2, 10 * C)), (13.37, 0.60, ("stone", 2, 10 * C))]
    p += collar(13.4, 13.525, wj=0.585)
    p += [(13.525, 0.61, ("band", 13.525)), (13.555, 0.65, ("band", 13.525)), (14.37, 0.65, ("band", 13.525)), (14.4, 0.62, None)]

    def skip(side, mode, z0, z1):
        return mode[0] == "stone" and z0 >= 3.5 - 1e-6 and z1 <= 7.0 + 1e-6

    pier(mb, p, cc=0.05, skip=skip, cols3=False)
    pier_cap(mb, 0.62, 14.4, cc=0.05)
    R = TX.R_TALL
    for side in SIDES:
        F = pier_frame(side, 0.60)
        mb.face([F.p(-0.55, 3.5), F.p(0.55, 3.5), F.p(0.55, 7.0), F.p(-0.55, 7.0)],
                [uv_carve(R, 0.0, 0.0), uv_carve(R, 1.1, 0.0), uv_carve(R, 1.1, 3.5), uv_carve(R, 0.0, 3.5)], CARVE, n=F.n)
    return mb


def door_sill(name):
    mb = MB(name)
    z = 0.05
    xs = [(-0.9, -0.75, "m"), (-0.75, -0.6, "b"), (-0.6, 0.6, "m"), (0.6, 0.75, "b"), (0.75, 0.9, "m")]
    for x0, x1, k in xs:
        if k == "m":
            xa = x0 + (0.03 if x0 == -0.9 else 0.0)
            xb = x1 - (0.03 if x1 == 0.9 else 0.0)
            mono_top(mb, xa, xb, -2.82, 2.82, z)
        else:
            mb.face([(x0, -2.7, z), (x1, -2.7, z), (x1, 0, z), (x0, 0, z)], [muv(BRONZE, 0.1, 0.02), muv(BRONZE, 0.25, 0.02), muv(BRONZE, 0.25, 0.98), muv(BRONZE, 0.1, 0.98)], METAL, n=(0, 0, 1))
            mb.face([(x0, 0, z), (x1, 0, z), (x1, 2.7, z), (x0, 2.7, z)], [muv(BRONZE, 0.4, 0.98), muv(BRONZE, 0.55, 0.98), muv(BRONZE, 0.55, 0.02), muv(BRONZE, 0.4, 0.02)], METAL, n=(0, 0, 1))
            for s in (-1, 1):
                mono_top(mb, x0, x1, (2.7 if s > 0 else -2.82), (2.82 if s > 0 else -2.7), z)
    # bevelled rim down to the floor
    for s in (-1, 1):
        for ya, yb in ((-2.85, 0.0), (0.0, 2.85)):
            q = [(s * 0.9, ya, 0), (s * 0.9, yb, 0), (s * 0.87, max(min(yb, 2.82), -2.82), z), (s * 0.87, max(min(ya, 2.82), -2.82), z)]
            mb.face(q, [mono_uv(0.05, 0.1), mono_uv(0.05, 2.95), mono_uv(0.11, 2.95), mono_uv(0.11, 0.1)], CARVE, n=(s, 0, 0.5))
        q = [(-0.9, s * 2.85, 0), (0.9, s * 2.85, 0), (0.87, s * 2.82, z), (-0.87, s * 2.82, z)]
        mb.face(q, [mono_uv(0.0, 0.1), mono_uv(1.75, 0.1), mono_uv(1.72, 0.16), mono_uv(0.03, 0.16)], CARVE, n=(0, s, 0.5))
    return mb


def door_slab(name, inlay):
    """Sliding door: a monolith cut into deep panels, metal let into the grooves. Nothing passes x = +-0.2."""
    mb = MB(name)
    G = 0.04                                  # groove depth
    zs = [0.0, 3.5, 7.0, 10.5, 13.5]
    for side in (1, -1):
        F = Frame((side * 0.2, 0, 0), (0, 1, 0), (side, 0, 0))
        for i in range(4):
            y0 = -3.5 + 1.75 * i
            for z0, z1 in zip(zs[:-1], zs[1:]):
                block(mb, F, y0, y0 + 1.75, z0, z1, -0.012, lambda s, z, y0=y0, z0=z0: mono_uv(s - y0, z - z0), mat=CARVE, jd=G, ch=0.06,
                      edges=(1, 1, 0 if z0 == 0 else 1, 0 if z1 == 13.5 else 1))
        for s in (-1, 1):                     # end margins, at groove depth
            ya, yb = (3.5, 3.6) if s > 0 else (-3.6, -3.5)
            mono_quad(mb, F, ya, yb, 0.0, 13.5, -G, s_anchor=ya)
        # metal let into the three upright grooves and the two lower cross grooves
        w, dm = 0.05, -G + 0.012
        for y in (-1.75, 0.0, 1.75):
            for z0, z1 in ((0.25, 3.5), (3.5, 7.0), (7.0, 9.0)):
                mb.face([F.p(y - w, z0, dm), F.p(y + w, z0, dm), F.p(y + w, z1, dm), F.p(y - w, z1, dm)],
                        [muv(inlay, 0.1, 0.02), muv(inlay, 0.17, 0.02), muv(inlay, 0.17, 0.02 + (z1 - z0) / 3.6), muv(inlay, 0.1, 0.02 + (z1 - z0) / 3.6)], METAL, n=F.n)
        for z in (3.5, 7.0):
            for i in range(4):
                y0 = -3.5 + 1.75 * i
                mb.face([F.p(y0 + w, z - w, dm), F.p(y0 + 1.75 - w, z - w, dm), F.p(y0 + 1.75 - w, z + w, dm), F.p(y0 + w, z + w, dm)],
                        [muv(inlay, 0.02, 0.5), muv(inlay, 0.5, 0.5), muv(inlay, 0.5, 0.57), muv(inlay, 0.02, 0.57)], METAL, n=F.n)
        # the emblem where the middle grooves cross: a boss ringed in bronze, rays (A) or lozenges (B) round it
        zc = 5.25
        disc(mb, F, 0.0, zc, 0.6, -0.011, 0.0, lambda s, z: muv(inlay, 0.5 + s * 0.75, 0.5 + (z - zc) * 0.75), mat=METAL, seg=16)
        for i in range(16):
            a0, a1 = 2 * math.pi * i / 16, 2 * math.pi * (i + 1) / 16
            ri, ro, d = 0.6, 0.7, -0.006
            q = [(ri * math.cos(a0), zc + ri * math.sin(a0)), (ro * math.cos(a0), zc + ro * math.sin(a0)),
                 (ro * math.cos(a1), zc + ro * math.sin(a1)), (ri * math.cos(a1), zc + ri * math.sin(a1))]
            mb.face([F.p(s_, z_, d) for s_, z_ in q], [muv(BRONZE, 0.1 + 0.08 * k, 0.1 + i * 0.05 + 0.05 * m) for k, m in ((0, 0), (1, 0), (1, 1), (0, 1))], METAL, n=F.n)
        for i in range(12):
            a = 2 * math.pi * (i + 0.5) / 12
            ca, sa = math.cos(a), math.sin(a)
            if inlay == GOLD:
                q = [(0.74, -0.08), (1.14, 0.0), (0.74, 0.08)]
            else:
                q = [(0.76, 0.0), (0.92, -0.075), (1.08, 0.0), (0.92, 0.075)]
            pts = [F.p(r * ca - t * sa, zc + r * sa + t * ca, -0.005) for r, t in q]
            mb.face(pts, [muv(inlay, 0.3 + 0.3 * (r - 0.7), 0.5 + t) for r, t in q], METAL, n=F.n)
    # ends and top
    for s in (-1, 1):
        for za, zb in ((0.0, 3.5), (3.5, 7.0), (7.0, 10.5), (10.5, 13.5)):
            mb.face([(-0.2 + G, s * 3.6, za), (0.2 - G, s * 3.6, za), (0.2 - G, s * 3.6, zb), (-0.2 + G, s * 3.6, zb)],
                    [mono_uv(0.1, 0), mono_uv(0.42, 0), mono_uv(0.42, zb - za), mono_uv(0.1, zb - za)], CARVE, n=(0, s, 0))
    for i in range(4):
        y0 = -3.5 + 1.75 * i
        mb.face([(-0.188, y0, 13.5), (0.188, y0, 13.5), (0.188, y0 + 1.75, 13.5), (-0.188, y0 + 1.75, 13.5)],
                [mono_uv(0.5, 0.2), mono_uv(0.9, 0.2), mono_uv(0.9, 1.95), mono_uv(0.5, 1.95)], CARVE, n=(0, 0, 1))
    for s in (-1, 1):
        ya, yb = (3.5, 3.6) if s > 0 else (-3.6, -3.5)
        mb.face([(-0.2 + G, ya, 13.5), (0.2 - G, ya, 13.5), (0.2 - G, yb, 13.5), (-0.2 + G, yb, 13.5)], [mono_uv(0.5, 0.2), mono_uv(0.82, 0.2), mono_uv(0.82, 0.3), mono_uv(0.5, 0.3)], CARVE, n=(0, 0, 1))
    return mb


# ----------------------------------------------------------------------------- the clock
def arc(mb, a0, a1, r0, r1, z0, z1, sw, seg_deg=10.0, bev=0.012, z0_out=None, ends=True):
    """A raised band of metal; angles in degrees clockwise from +Y."""
    n = max(1, int(round((a1 - a0) / seg_deg)))
    z0_out = z0 if z0_out is None else z0_out
    pt = lambda r, t, z: (r * math.sin(math.radians(t)), r * math.cos(math.radians(t)), z)
    for i in range(n):
        t0, t1 = a0 + (a1 - a0) * i / n, a0 + (a1 - a0) * (i + 1) / n
        u0 = ((t0 - a0) % 20.0) / 20.0
        u1 = min(u0 + (t1 - t0) / 20.0, 1.0)
        u0, u1 = u0 * 0.96 + 0.02, u1 * 0.96 + 0.02
        v = lambda r: 0.03 + (r - r0)
        ra, rb = r0 + bev, r1 - bev
        tm = math.radians((t0 + t1) / 2)
        mb.face([pt(ra, t0, z1), pt(rb, t0, z1), pt(rb, t1, z1), pt(ra, t1, z1)], [muv(sw, u0, v(ra)), muv(sw, u0, v(rb)), muv(sw, u1, v(rb)), muv(sw, u1, v(ra))], METAL, n=(0, 0, 1))
        mb.face([pt(r1, t0, z0_out), pt(r1, t1, z0_out), pt(rb, t1, z1), pt(rb, t0, z1)], [muv(sw, u0, v(r1) + 0.02), muv(sw, u1, v(r1) + 0.02), muv(sw, u1, v(rb)), muv(sw, u0, v(rb))],
                METAL, n=(math.sin(tm), math.cos(tm), 0.5))
        mb.face([pt(r0, t0, z0), pt(r0, t1, z0), pt(ra, t1, z1), pt(ra, t0, z1)], [muv(sw, u0, 0.01), muv(sw, u1, 0.01), muv(sw, u1, v(ra)), muv(sw, u0, v(ra))],
                METAL, n=(-math.sin(tm), -math.cos(tm), 0.5))
    if ends and (a1 - a0) < 359.9:
        for t, sgn in ((a0, -1), (a1, 1)):
            tn = math.radians(t + 90 * sgn)
            mb.face([pt(r0, t, z0), pt(r1, t, z0), pt(r1 - bev, t, z1), pt(r0 + bev, t, z1)], [muv(sw, 0.05, 0.05), muv(sw, 0.05, 0.05 + r1 - r0), muv(sw, 0.08, 0.05 + r1 - r0), muv(sw, 0.08, 0.05)],
                    METAL, n=(math.sin(tn), math.cos(tn), 0.3))


def dial(name):
    mb = MB(name)
    zs = 0.02
    # the stone bed: eighteen wedges of dark stone
    for i in range(18):
        t0, t1 = math.radians(20 * i), math.radians(20 * i + 20)
        r = 3.19
        mb.face([(0, 0, zs), (r * math.sin(t1), r * math.cos(t1), zs), (r * math.sin(t0), r * math.cos(t0), zs)],
                [mono_uv(0.875, 0.1), mono_uv(0.875 + 0.56, 3.3), mono_uv(0.875 - 0.56, 3.3)], CARVE, n=(0, 0, 1))
    arc(mb, 0, 360, 2.98, 3.20, zs, 0.06, GOLD, z0_out=0.0, bev=0.02)
    arc(mb, 200, 320, 2.10, 2.90, zs, 0.046, GOLD)
    arc(mb, 20, 140, 2.10, 2.90, zs, 0.046, LAPIS)
    arc(mb, 160, 200, 2.10, 2.90, zs, 0.046, AMBER)
    arc(mb, 340, 380, 2.10, 2.90, zs, 0.046, AMBER)
    for i in range(18):
        arc(mb, 20 * i - 2.5, 20 * i + 2.5, 1.72, 2.02, zs, 0.044, BRONZE, seg_deg=5.0, bev=0.01)
    arc(mb, 0, 360, 1.05, 1.22, zs, 0.05, BRONZE, bev=0.02)
    for i in range(12):
        arc(mb, 30 * i - 6, 30 * i + 6, 0.70, 0.98, zs, 0.04, GOLD, seg_deg=12.0, bev=0.02)
    lathe(mb, [(0.58, zs), (0.52, 0.05), (0.2, 0.06), (0.0, 0.06)], 16, lambda fu, fv, x, y, z: muv(BRONZE, 0.5 + x * 0.8, 0.5 + y * 0.8), METAL)
    return mb


def needle(name):
    """Pointer end at +Y, a counterweight disc behind: the box's middle is the pivot."""
    mb = MB(name)
    z0, z1 = -0.015, 0.015

    def plate(pts, sw, inset=0.03):
        c = Vector((sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts)))
        top = []
        for p in pts:
            d = Vector(p) - c
            top.append(tuple(Vector(p) - d.normalized() * min(inset, d.length * 0.5)))
        uv = lambda p: muv(sw, 0.5 + p[0], 0.5 + (p[1] - c.y) * 0.24)
        mb.face([(p[0], p[1], z1) for p in top], [uv(p) for p in top], METAL, n=(0, 0, 1))
        for i in range(len(pts)):
            j = (i + 1) % len(pts)
            e = Vector(pts[j]) - Vector(pts[i])
            mb.face([(pts[i][0], pts[i][1], z0), (pts[j][0], pts[j][1], z0), (top[j][0], top[j][1], z1), (top[i][0], top[i][1], z1)],
                    [uv(pts[i]), uv(pts[j]), uv(top[j]), uv(top[i])], METAL, n=(e.y, -e.x, 0.5))
    plate([(-0.1, -2.15), (0.1, -2.15), (0.13, 1.7), (-0.13, 1.7)], GOLD)
    plate([(-0.35, 1.62), (0.35, 1.62), (0.0, 2.8)], AMBER, inset=0.05)
    plate([(0.35 * math.cos(2 * math.pi * i / 16), -2.45 + 0.35 * math.sin(2 * math.pi * i / 16)) for i in range(16)], BRONZE, inset=0.05)
    plate([(0.22 * math.cos(2 * math.pi * i / 12), 0.22 * math.sin(2 * math.pi * i / 12)) for i in range(12)], BRONZE, inset=0.06)
    return mb


# ----------------------------------------------------------------------------- brazier, flame, pool
def brazier(name):
    mb = MB(name)
    for third in range(3):                       # the sheet's swatch is laid three times round
        a0, a1 = 2 * math.pi * third / 3, 2 * math.pi * (third + 1) / 3
        m = lambda fu, fv, x, y, z: muv(BRONZE, fu, 0.05 + fv * 0.9)
        g = lambda fu, fv, x, y, z: muv(GOLD, fu, 0.1 + fv * 0.5)
        lathe(mb, [(0.0, 1.52), (0.3, 1.54), (0.66, 1.72), (0.9, 1.98), (0.97, 2.16)], 8, m, METAL, a0=a0, a1=a1)
        lathe(mb, [(0.97, 2.16), (1.0, 2.19), (1.0, 2.3), (0.9, 2.3), (0.86, 2.18)], 8, g, METAL, a0=a0, a1=a1)
        lathe(mb, [(0.0, 1.1), (0.1, 1.12), (0.16, 1.3), (0.24, 1.5), (0.3, 1.54)], 4, m, METAL, a0=a0, a1=a1)
        lathe(mb, [(0.60, 0.74), (0.66, 0.7), (0.72, 0.74), (0.66, 0.8), (0.60, 0.74)], 8, m, METAL, a0=a0, a1=a1)
    lathe(mb, [(0.86, 2.18), (0.62, 2.31), (0.3, 2.38), (0.0, 2.4)], 16, lambda fu, fv, x, y, z: puv(TX.P_COAL, 0.5 + x * 0.55, 0.5 + y * 0.55), PROPS)
    for k in range(3):
        a = math.radians(90 + 120 * k)
        ca, sa = math.cos(a), math.sin(a)
        path = [(0.52, 1.8), (0.72, 1.56), (0.8, 1.25), (0.76, 0.95), (0.68, 0.72), (0.7, 0.45), (0.8, 0.2), (0.9, 0.07), (0.9, 0.0)]
        sizes = [(0.26, 0.1), (0.22, 0.14), (0.19, 0.15), (0.17, 0.15), (0.16, 0.15), (0.16, 0.15), (0.2, 0.17), (0.28, 0.2), (0.3, 0.2)]
        pts = [(r * ca, r * sa, z) for r, z in path]
        sweep(mb, pts, sizes, lambda u, v: muv(BRONZE, 0.1 + u * 0.3, 0.05 + v * 0.4), METAL, side=Vector((-sa, ca, 0)), floor=0.0, rmax=1.0)
        sweep(mb, [(0.1 * ca, 0.1 * sa, 1.2), (0.66 * ca, 0.66 * sa, 0.76)], [(0.06, 0.06), (0.06, 0.06)], lambda u, v: muv(BRONZE, 0.6 + u * 0.2, 0.1 + v * 0.5), METAL,
              side=Vector((-sa, ca, 0)), cap=False)
    return mb


def flame(name):
    mb = MB(name)
    uv = lambda fu, fv, x, y, z: (0.1 + 0.8 * fu, 0.3 + 0.68 * z / 1.1)
    core = lambda fu, fv, x, y, z: (0.1 + 0.8 * fu, 0.02 + 0.6 * z / 1.4)
    lathe(mb, [(0.2, 0.0), (0.34, 0.26), (0.3, 0.62), (0.16, 1.04), (0.0, 1.4)], 8, core, FIREGLOW, flat=True, a0=math.pi / 8, a1=math.pi / 8 + 2 * math.pi)
    for k, top in enumerate((0.92, 1.1, 0.8, 1.0)):
        a = math.pi / 2 * k
        cx, cy = 0.29 * math.cos(a), 0.29 * math.sin(a)
        prof = [(0.12, 0.0), (0.21, 0.2 * top), (0.17, 0.5 * top), (0.07, 0.8 * top), (0.0, top)]
        lathe(mb, prof, 6, uv, FIREGLOW, cx=cx, cy=cy, a0=a, a1=a + 2 * math.pi, flat=True)
    return mb


def pool(name):
    mb = MB(name)
    # rim: sandstone coping, mitred at the corners; a lower step at the water
    rings = [(4.0, 0.0), (3.9, 0.08), (3.6, 0.08), (3.58, 0.055), (3.45, 0.055), (3.45, 0.012)]
    for (ra, za), (rb, zb) in zip(rings[:-1], rings[1:]):
        for k in range(4):
            ca, sa = [(1, 0), (0, 1), (-1, 0), (0, -1)][k]
            row = (1, 4, 6, 3)[k]
            P = lambda r, t, z: (ca * r - sa * t, sa * r + ca * t, z)
            cuts = [-1.0, -0.5, 0.0, 0.5, 1.0]
            va = 0.12 + (4.0 - ra) + (0.08 if ra < 3.95 else 0.0) + (0.03 if ra < 3.59 else 0.0)
            vb = va + abs(ra - rb) + abs(za - zb)
            for h0, h1 in zip(cuts[:-1], cuts[1:]):
                pts = [P(ra, ra * h0, za), P(ra, ra * h1, za), P(rb, rb * h1, zb), P(rb, rb * h0, zb)]
                uvs = [uv_stone(3.5 + ra * h0 * 0.86, row, va), uv_stone(3.5 + ra * h1 * 0.86, row, va), uv_stone(3.5 + rb * h1 * 0.86, row, vb), uv_stone(3.5 + rb * h0 * 0.86, row, vb)]
                nn = (ca, sa, 0.2) if ra - rb < 0.005 else (ca * 0.1, sa * 0.1, 1)
                if ra - rb < 0.005:
                    nn = (-ca, -sa, 0.1)
                mb.face(pts, uvs, STONE, n=nn)
    # bed of glazed tiles
    r = 3.45
    n = 4
    for i in range(n):
        for j in range(n):
            x0, y0 = -r + 2 * r * i / n, -r + 2 * r * j / n
            x1, y1 = x0 + 2 * r / n, y0 + 2 * r / n
            mb.face([(x0, y0, 0.012), (x1, y0, 0.012), (x1, y1, 0.012), (x0, y1, 0.012)],
                    [puv(TX.P_TILE, 0, 0), puv(TX.P_TILE, 1, 0), puv(TX.P_TILE, 1, 1), puv(TX.P_TILE, 0, 1)], PROPS, n=(0, 0, 1), flat=True)
    # the water: one level sheet, UV in metres
    zw = 0.045
    mb.face([(-r, -r, zw), (r, -r, zw), (r, r, zw), (-r, r, zw)], [(-r, -r), (r, -r), (r, r), (-r, r)], WATER, n=(0, 0, 1), flat=True)
    # lily pads and lotus flowers lying on it, gathered at the rim
    rng = random.Random(88)
    spots = []
    for k in range(4):
        ca, sa = [(1, 0), (0, 1), (-1, 0), (0, -1)][k]
        for _ in range(5):
            t = rng.uniform(-3.0, 3.0)
            d = rng.uniform(2.55, 3.05)
            spots.append((ca * d - sa * t, sa * d + ca * t))
    for c in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        for _ in range(3):
            spots.append((c[0] * rng.uniform(2.3, 3.0), c[1] * rng.uniform(2.3, 3.0)))
    for idx, (x, y) in enumerate(spots):
        rad = rng.uniform(0.2, 0.36)
        rot = rng.uniform(0, 2 * math.pi)
        zp = zw + 0.006 + 0.0015 * (idx % 3)
        seg = 12
        ring = []
        for i in range(seg):
            a = rot + 2 * math.pi * i / seg
            rr = rad * (0.25 if i == 0 else 1.0)                # the pad's notch
            ring.append((x + rr * math.cos(a), y + rr * math.sin(a), 0.5 + 0.48 * (rr / rad) * math.cos(a - rot), 0.5 + 0.48 * (rr / rad) * math.sin(a - rot)))
        for i in range(seg):
            j = (i + 1) % seg
            mb.face([(x, y, zp), (ring[i][0], ring[i][1], zp), (ring[j][0], ring[j][1], zp)],
                    [puv(TX.P_PAD, 0.5, 0.5), puv(TX.P_PAD, ring[i][2], ring[i][3]), puv(TX.P_PAD, ring[j][2], ring[j][3])], PROPS, n=(0, 0, 1), flat=True)
        if idx % 3 == 0:
            fr = rad * 0.62
            fx, fy = x + rad * 0.3 * math.cos(rot + 2), y + rad * 0.3 * math.sin(rot + 2)
            for i in range(10):
                a0, a1 = rot + 2 * math.pi * i / 10, rot + 2 * math.pi * (i + 1) / 10
                am = (a0 + a1) / 2
                tip = (fx + fr * math.cos(am), fy + fr * math.sin(am), zp + 0.012)
                b0 = (fx + fr * 0.55 * math.cos(a0), fy + fr * 0.55 * math.sin(a0), zp + 0.006)
                b1 = (fx + fr * 0.55 * math.cos(a1), fy + fr * 0.55 * math.sin(a1), zp + 0.006)
                q = lambda p: puv(TX.P_FLOWER, 0.5 + 0.47 * (p[0] - fx) / fr, 0.5 + 0.47 * (p[1] - fy) / fr)
                ctr = (fx, fy, zp + 0.024)
                mb.face([ctr, b0, tip, b1], [q(ctr), q(b0), q(tip), q(b1)], PROPS, n=(0, 0, 1), flat=True)
    return mb


# ----------------------------------------------------------------------------- dead-end props
def treasure(name):
    mb = MB(name)
    rng = random.Random(909)
    # the heap: coins spilling to the edge of the box
    seg, fr = 24, [0.0, 0.3, 0.55, 0.78, 0.92, 1.0]

    def heap(i, k):
        a = 2 * math.pi * k / seg
        R = 1.3 * (1 + 0.22 * math.sin(2 * a) ** 2)
        r = R * fr[i]
        x, y = max(-1.3, min(1.3, r * math.cos(a))), max(-1.3, min(1.3, r * math.sin(a)))
        bump = 0.035 * math.sin(k * 2.3 + i * 1.7) * (1 if 0 < i < 5 else 0)
        z = 0.4 * (1 - fr[i] ** 1.6) + bump * (1 - fr[i])
        return (x, y, max(z, 0.0))
    for i in range(len(fr) - 1):
        for k in range(seg):
            a, b, c, d = heap(i, k), heap(i, (k + 1) % seg), heap(i + 1, (k + 1) % seg), heap(i + 1, k)
            ys = 1.0 if k < seg // 2 else -1.0            # the sheet is mirrored across y = 0: each face stays on its side
            cu = lambda p: puv(TX.P_COIN, 0.5 + p[0] / 2.6 * 0.98, min(max(p[1] * ys, 0.0) / 1.3, 1.0) * 0.98 + 0.01)
            mb.face([a, b, c, d], [cu(a), cu(b), cu(c), cu(d)], PROPS, n=(0, 0, 1))
    # the chest: planks, bronze bands, its lid thrown back
    a_lid, L, T = math.radians(45), 0.62, 0.08
    zt = 1.2 - (L * math.sin(a_lid) + T * math.cos(a_lid)) - 0.004   # hinge height: the lid's corner tops the box at 1.2
    x0, x1, y0, y1, zb = -0.72, 0.72, -0.72, -0.1, 0.22
    wood = lambda a, b: puv(TX.P_WOOD, min(max(0.03 + a * 0.47, 0.01), 0.99), min(max(0.03 + b * 0.94, 0.01), 0.99))
    bm = bmesh.new()
    bm_box(bm, (x0, y0, zb), (x1, y1, zt), bevel=0.012)
    bm_emit(mb, bm, PROPS, tri_proj(wood, (x0, y0, zb), scale=1.0))
    mb.face([(x0 + 0.05, y0 + 0.05, zt + 0.004), (x1 - 0.05, y0 + 0.05, zt + 0.004), (x1 - 0.05, y1 - 0.05, zt + 0.03), (x0 + 0.05, y1 - 0.05, zt + 0.03)],
            [puv(TX.P_COIN, 0.1, 0.1), puv(TX.P_COIN, 0.8, 0.1), puv(TX.P_COIN, 0.8, 0.7), puv(TX.P_COIN, 0.1, 0.7)], PROPS, n=(0, 0, 1))
    ca, sa = math.cos(a_lid), math.sin(a_lid)
    lid = lambda x, t, n: (x, y0 + t * ca - n * sa, zt + t * sa + n * ca)       # t along the lid from the hinge, n out of its top
    bm = bmesh.new()
    bm_hexa(bm, [lid(x0, 0, 0), lid(x1, 0, 0), lid(x1, L, 0), lid(x0, L, 0)], [lid(x0, 0, T), lid(x1, 0, T), lid(x1, L, T), lid(x0, L, T)], bevel=0.01)
    bm_emit(mb, bm, PROPS, lambda p, n: wood(p.x - x0, (p.z - zt) * 1.2 + 0.1))
    bm = bmesh.new()
    e = 0.004
    for xs in (-0.5, 0.0, 0.5):
        bm_box(bm, (xs - 0.05, y0 - 0.014, zb), (xs + 0.05, y1 + 0.014, zt + 0.004))
        bm_hexa(bm, [lid(xs - 0.05, -0.01, -e), lid(xs + 0.05, -0.01, -e), lid(xs + 0.05, L + e, -e), lid(xs - 0.05, L + e, -e)],
                [lid(xs - 0.05, -0.01, T + e), lid(xs + 0.05, -0.01, T + e), lid(xs + 0.05, L + e, T + e), lid(xs - 0.05, L + e, T + e)])
    bm_emit(mb, bm, METAL, tri_proj(lambda a, b: muv(BRONZE, a, b), (-0.6, y0 - 0.02, zb), scale=0.7))
    # a gold bowl, an orb of lapis, gems
    lathe(mb, [(0.0, 0.3), (0.1, 0.31), (0.07, 0.4), (0.24, 0.56), (0.26, 0.6), (0.22, 0.6), (0.06, 0.46), (0.0, 0.46)], 12,
          lambda fu, fv, x, y, z: muv(GOLD, fu, 0.1 + 0.8 * fv), METAL, cx=0.62, cy=0.48)
    orb = [(0.19 * math.sin(math.pi * i / 6), 0.5 - 0.19 * math.cos(math.pi * i / 6)) for i in range(7)]
    lathe(mb, orb, 10, lambda fu, fv, x, y, z: muv(LAPIS, 0.1 + 0.8 * fu, 0.1 + 0.8 * fv), METAL, cx=-0.55, cy=0.55)
    for k in range(7):
        gx, gy = rng.uniform(-1.0, 1.0), rng.uniform(0.1, 1.05)
        gz = 0.4 * (1 - min(1.0, math.hypot(gx, gy) / 1.3) ** 1.6) + 0.02
        s = rng.uniform(0.07, 0.11)
        gu, gv = (k % 2) * 0.5 + 0.1, ((k // 2) % 2) * 0.5 + 0.1
        g = lambda du, dv: puv(TX.P_GEM, gu + du * 0.3, gv + dv * 0.3)
        top, eq = (gx, gy, gz + s * 1.1), [(gx + s * math.cos(a + k), gy + s * math.sin(a + k), gz + s * 0.3) for a in (0, 1.57, 3.14, 4.71)]
        for i in range(4):
            j = (i + 1) % 4
            mb.face([eq[i], eq[j], top], [g(0, 0), g(1, 0), g(0.5, 1)], PROPS, n=(eq[i][0] + eq[j][0] - 2 * gx, eq[i][1] + eq[j][1] - 2 * gy, 0.6), flat=True)
    return mb


def statue(name):
    """A seated jackal-headed guardian of dark stone on a sandstone plinth, facing +Y."""
    mb = MB(name)
    bm = bmesh.new()
    bm_box(bm, (-1.0, -1.0, 0.0), (1.0, 1.0, 0.5), top=(0.97, 0.97))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    for f in bm.faces:
        if f.normal.z < -0.9:
            continue
        if f.normal.z > 0.9:
            mb.face([v.co.copy() for v in f.verts], [uv_carve(TX.R_PLINTH, 2.75 + v.co.x * 0.7, 0.44 + v.co.y * 0.4) for v in f.verts], CARVE, n=f.normal)
        else:
            along_y = abs(f.normal.x) > 0.5
            mb.face([v.co.copy() for v in f.verts], [uv_carve(TX.R_BAND, 1.0 + (v.co.y if along_y else v.co.x), 0.12 + v.co.z * 1.25) for v in f.verts], CARVE, n=f.normal)
    bm.free()
    bm = bmesh.new()
    B = 0.035
    bm_box(bm, (-0.86, -0.92, 0.5), (0.86, 0.98, 0.62), bevel=0.02)                       # footing
    bm_box(bm, (-0.62, -0.92, 0.62), (0.62, 0.02, 1.5), bevel=B)                          # throne
    bm_box(bm, (-0.62, -0.92, 1.5), (0.62, -0.66, 2.3), bevel=B, top=(0.94, 0.9))         # its back
    for s in (-1, 1):
        x0, x1 = (0.09, 0.52) if s > 0 else (-0.52, -0.09)
        bm_box(bm, (x0, -0.3, 1.42), (x1, 0.66, 1.84), bevel=0.1, seg=2)                        # thigh
        bm_box(bm, (x0 + 0.04, 0.36, 0.74), (x1 - 0.04, 0.66, 1.5), bevel=0.08, top=(1.12, 1.0), seg=2)   # shin
        bm_box(bm, (x0, 0.34, 0.62), (x1, 0.97, 0.8), bevel=0.04, top=(0.9, 0.9))         # foot
        xa0, xa1 = (0.5, 0.74) if s > 0 else (-0.74, -0.5)
        bm_box(bm, (xa0, -0.52, 2.0), (xa1, -0.2, 2.98), bevel=0.08, top=(1.0, 1.1), seg=2)      # upper arm
        bm_box(bm, (xa0 - 0.02 * s, -0.36, 1.84), (xa1 - 0.02 * s, 0.56, 2.06), bevel=0.07, top=(0.9, 1.0), seg=2)   # forearm on the thigh
        ex = 0.17 * s                                                                     # ear
        bm_hexa(bm, [(ex - 0.1, -0.56, 3.5), (ex + 0.1, -0.56, 3.5), (ex + 0.1, -0.3, 3.5), (ex - 0.1, -0.3, 3.5)],
                [(ex + 0.05 * s - 0.025, -0.47, 4.0), (ex + 0.05 * s + 0.025, -0.47, 4.0), (ex + 0.05 * s + 0.025, -0.42, 4.0), (ex + 0.05 * s - 0.025, -0.42, 4.0)])
        lx0, lx1 = (0.2, 0.4) if s > 0 else (-0.4, -0.2)                                  # headcloth lappet down to the chest
        bm_box(bm, (lx0, -0.42, 2.62), (lx1, -0.08, 3.4), bevel=0.03, top=(0.9, 1.0))
    bm_box(bm, (-0.38, -0.62, 1.7), (0.38, -0.14, 3.0), bevel=0.1, top=(1.4, 0.92), seg=2)         # torso, wide at the shoulders
    bm_box(bm, (-0.18, -0.52, 2.94), (0.18, -0.2, 3.2), bevel=0.06, seg=2)                        # neck
    bm_box(bm, (-0.27, -0.64, 3.14), (0.27, -0.1, 3.6), bevel=0.1, top=(0.8, 0.86), seg=2)       # skull
    bm_hexa(bm, [(-0.16, -0.16, 3.17), (0.16, -0.16, 3.17), (0.06, 0.54, 3.2), (-0.06, 0.54, 3.2)],
            [(-0.15, -0.16, 3.5), (0.15, -0.16, 3.5), (0.055, 0.54, 3.31), (-0.055, 0.54, 3.31)], bevel=0.04, seg=2)   # muzzle
    lo = (-1.0, -1.0, 0.5)
    bm_emit(mb, bm, CARVE, tri_proj(lambda a, b: mono_uv(a * 0.86 + 0.01, b * 0.97 + 0.02), lo, scale=1.0), drop_below=0.5)
    # gold: a broad collar, arm rings, a disc between the ears
    bm = bmesh.new()
    bm_box(bm, (-0.36, -0.15, 2.52), (0.36, -0.105, 2.94), bevel=0.01, top=(1.25, 1.0))
    for s in (-1, 1):
        xa0, xa1 = (0.485, 0.755) if s > 0 else (-0.755, -0.485)
        bm_box(bm, (xa0, -0.535, 2.5), (xa1, -0.185, 2.62))
    bm_emit(mb, bm, METAL, tri_proj(lambda a, b: muv(GOLD, a, b), (-0.8, -0.6, 2.4), scale=0.6))
    for i in range(12):
        a0, a1 = 2 * math.pi * i / 12, 2 * math.pi * (i + 1) / 12
        r, yc, zc = 0.15, -0.39, 3.76
        p0, p1 = (r * math.cos(a0), zc + r * math.sin(a0)), (r * math.cos(a1), zc + r * math.sin(a1))
        for sgn in (1, -1):
            mb.face([(0, yc + 0.03 * sgn, zc), (p0[0], yc + 0.02 * sgn, p0[1]), (p1[0], yc + 0.02 * sgn, p1[1])],
                    [muv(GOLD, 0.5, 0.5), muv(GOLD, 0.5 + 0.4 * math.cos(a0), 0.5 + 0.4 * math.sin(a0)), muv(GOLD, 0.5 + 0.4 * math.cos(a1), 0.5 + 0.4 * math.sin(a1))], METAL, n=(0, sgn, 0))
        mb.face([(p0[0], yc - 0.02, p0[1]), (p1[0], yc - 0.02, p1[1]), (p1[0], yc + 0.02, p1[1]), (p0[0], yc + 0.02, p0[1])],
                [muv(GOLD, 0.1, 0.1), muv(GOLD, 0.2, 0.1), muv(GOLD, 0.2, 0.14), muv(GOLD, 0.1, 0.14)], METAL, n=(math.cos((a0 + a1) / 2), 0, math.sin((a0 + a1) / 2)))
    return mb


def urn(name):
    mb = MB(name)
    R = TX.P_CLAY
    prof = [(0.24, 0.0), (0.27, 0.03), (0.25, 0.09), (0.33, 0.22), (0.5, 0.45), (0.6, 0.75), (0.57, 0.95), (0.44, 1.15),
            (0.26, 1.28), (0.2, 1.36), (0.2, 1.46), (0.3, 1.57), (0.31, 1.6), (0.25, 1.6), (0.18, 1.5), (0.16, 1.32), (0.0, 1.32)]
    vs = [0.0, 0.02, 0.05, 0.13, 0.27, 0.44, 0.53, 0.66, 0.76, 0.80, 0.85, 0.92, 0.94, 0.96, 0.97, 0.98, 0.99]
    lathe(mb, prof, 20, lambda fu, fv, x, y, z: puv(R, fu, 0.005 + fv * 0.99), PROPS, vs=vs)
    for s in (-1, 1):
        path = [(s * 0.19, 0, 1.43), (s * 0.36, 0, 1.5), (s * 0.5, 0, 1.42), (s * 0.535, 0, 1.26), (s * 0.47, 0, 1.08)]
        sweep(mb, path, [(0.1, 0.055)] * 5, lambda u, v: puv(R, 0.05 + u * 0.2, 0.84 + v * 0.1), PROPS, side=Vector((0, 1, 0)), cap=False)
    return mb


piece("WallBroken", 4000)(wall_broken)
piece("ExitFloor", 1500, (6.3, 6.3, 0.06))(exit_floor)
piece("ExitBeacon", 2500, (1.0, 0.4, 4.2))(exit_beacon)
piece("DoorPost", 8000, (1.3, 1.3, 14.4))(door_post)
piece("DoorSill", 8000, (1.8, 5.7, 0.05))(door_sill)
piece("DoorSlabA", 8000, (0.4, 7.2, 13.5))(lambda n: door_slab(n, GOLD))
piece("DoorSlabB", 8000, (0.4, 7.2, 13.5))(lambda n: door_slab(n, LAPIS))
piece("Dial", 8000, (6.4, 6.4, 0.06))(dial)
piece("Needle", 8000, (0.7, 5.6, 0.03))(needle)
piece("Brazier", 8000, (2.0, 2.0, 2.4))(brazier)
piece("Flame", 8000, (1.0, 1.0, 1.4))(flame)
piece("Pool", 8000, (8.0, 8.0, 0.08))(pool)
piece("Treasure", 8000, (2.6, 2.6, 1.2))(treasure)
piece("Statue", 8000, (2.0, 2.0, 4.0))(statue)
piece("Urn", 8000, (1.2, 1.2, 1.6))(urn)


# ----------------------------------------------------------------------------- build, export, report
def export(ob, path):
    for o in bpy.context.scene.objects:
        o.select_set(o == ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False, path_mode="STRIP")


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = None
    for a in args:
        if a.startswith("only="):
            only = set(a[5:].split(","))
    need = [m for m in MATERIALS.values() if m["baseColor"] and not os.path.exists(os.path.join(TEX_DIR, m["baseColor"]))]
    if "tex" in args or need:
        TX.build(TEX_DIR)

    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    os.makedirs(FBX_DIR, exist_ok=True)

    report = {"theme": "Temple", "code": "TPL", "wallHeight": H, "pieces": [], "materials": list(MATERIALS.values())}
    problems = []
    col = 0
    for name, fn, budget, size, tol in PIECES:
        key = "MZ_TPL_" + name
        ob = fn(key).build()
        me = ob.data
        if WATER in [m.name for m in me.materials]:
            colr = me.color_attributes.new(name="Col", type="BYTE_COLOR", domain="CORNER")
            for d in colr.data:
                d.color = (0.0, 0.0, 0.0, 1.0)
        tris = len(me.polygons)
        lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
        hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
        slots = [m.name for m in me.materials]
        if tris > budget:
            problems.append("%s: %d tris over %d" % (key, tris, budget))
        if len(slots) > 3:
            problems.append("%s: %d slots" % (key, len(slots)))
        if size:
            for i in range(3):
                if abs((hi[i] - lo[i]) - size[i]) > tol:
                    problems.append("%s: axis %d is %.3f, wants %.3f" % (key, i, hi[i] - lo[i], size[i]))
        rel = "%s/%s.fbx" % (FBX_REL, key)
        if not only or name in only:
            export(ob, os.path.join(FBX_DIR, key + ".fbx"))
        report["pieces"].append({"key": key, "file": rel, "boundsMin": [round(v, 4) for v in lo], "boundsMax": [round(v, 4) for v in hi],
                                 "tris": tris, "slots": slots})
        print("PIECE %-22s tris %5d / %5d  size %.3f %.3f %.3f  slots %s" % (key, tris, budget, hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2], ",".join(s[7:] for s in slots)))
        ob["kit_x"] = col
        col += 1
    used = {s for p in report["pieces"] for s in p["slots"]}
    report["materials"] = [m for m in MATERIALS.values() if m["slot"] in used]
    report["notes"] = [
        "Stone, Carve and Floor textures tile: import them with Repeat wrap (piers use negative U).",
        "Stone and Floor UVs are in metres over a 7 m sheet; Carve is an atlas whose U period is 7 m.",
        "Node pieces are 1.2 x 1.2 piers: they overlap the ends of the 6 m segments by 0.1 m and hide the joins.",
        "Wall and node bounds include a sand skirt on the floor (up to 0.47 m out, at most 0.02 m high).",
        "MZ_TPL_Pool: the Water slot carries black vertex colour 'Col' (MapWater: red = foam) and UV0 in metres.",
        "MZ_TPL_Exit_Glow and MZ_TPL_Fire_Glow are the two emissive slots: BaseColor x emission x emissionIntensity.",
        "Metal and Props carry an _MS map (R = metallic, A = smoothness).",
        "DoorSlabA is inlaid with gold (dial set A), DoorSlabB with lapis (dial set B).",
    ]
    with open(REPORT, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=1)
    # the source file shows the kit laid out in a row; the FBX files were written with every piece at the origin
    x = 0.0
    for ob in scene.objects:
        w = ob.dimensions.x
        ob.location.x = x + w / 2
        x += w + 2.0
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, check_existing=False)
    for p in problems:
        print("PROBLEM", p)
    print("DONE pieces %d problems %d" % (len(report["pieces"]), len(problems)))


if __name__ == "__main__":
    main()
