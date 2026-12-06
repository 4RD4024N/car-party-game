# Labyrinth maze kit, night library theme (LIB, "Dev Kütüphane"): docs/MazeKitSpec.md.
#   blender -b --factory-startup -t 4 --python ArtSource/Maze/_build/MazeKit_Library.py -- [tex] [only=WallA,NodeEnd] [noexport]
# Writes the FBX files, the textures (with `tex`, or when one is missing), the report and ArtSource/Maze/MazeKit_Library.blend.
import bpy, bmesh, sys, os, math, json, random
import numpy as np
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import MazeKit_Library_tex as TX

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
FBX_REL = "Assets/_Game/Art/Resources/MazeKit/Library"
TEX_REL = "Assets/_Game/Art/Maze/Library/Textures"
FBX_DIR = os.path.join(ROOT, *FBX_REL.split("/"))
TEX_DIR = os.path.join(ROOT, *TEX_REL.split("/"))
BLEND = os.path.join(ROOT, "ArtSource", "Maze", "MazeKit_Library.blend")
REPORT = os.path.join(HERE, "MazeKit_Library_report.json")

H = 4.0
WOOD, BOOKS, FLOOR, BRASS, PROPS, LAMPGLOW, EXITGLOW = (
    "MZ_LIB_Wood", "MZ_LIB_Books", "MZ_LIB_Floor", "MZ_LIB_Brass", "MZ_LIB_Props", "MZ_LIB_Lamp_Glow", "MZ_LIB_Exit_Glow")
UP = Vector((0, 0, 1))


# ----------------------------------------------------------------------------- mesh builder
class MB:
    def __init__(self, name):
        self.name = name
        self.faces = []
        self.stack = []

    def push(self, M):
        self.stack.append(self.stack[-1] @ M if self.stack else M)

    def pop(self):
        self.stack.pop()

    def face(self, pts, uvs, mat, n=None, flat=False):
        pts = [Vector(p) for p in pts]
        uvs = [tuple(u) for u in uvs]
        if self.stack:
            M = self.stack[-1]
            pts = [M @ p for p in pts]
            if n is not None:
                n = M.to_3x3() @ Vector(n)
            elif M.determinant() < 0:
                pts.reverse()
                uvs.reverse()
        if n is not None:
            nn = Vector((0, 0, 0))
            for i in range(len(pts)):
                a, b = pts[i], pts[(i + 1) % len(pts)]
                nn += Vector(((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y)))
            if nn.dot(Vector(n)) < 0:
                pts.reverse()
                uvs.reverse()
        self.faces.append((pts, uvs, mat, flat))

    def build(self, sharp_deg=42.0, weighted=True):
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
        for poly, uv in zip(me.polygons, uvs):
            for j in range(poly.loop_total):
                layer.data[poly.loop_start + j].uv = uv[j]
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


def mat_info(slot, ms=True, metallic=0.0, smoothness=0.3, emission=(0, 0, 0), intensity=0.0):
    name = slot[len("MZ_LIB_"):]
    glow = any(emission)
    return {"slot": slot,
            "baseColor": "T_MZ_LIB_%s_BaseColor.png" % name,
            "normal": None if glow else "T_MZ_LIB_%s_Normal.png" % name,
            "ms": "T_MZ_LIB_%s_MS.png" % name if ms and not glow else None,
            "metallic": metallic, "smoothness": smoothness, "alphaClip": False,
            "emission": list(emission), "emissionIntensity": intensity, "shader": "Lit"}


MATERIALS = {
    WOOD: mat_info(WOOD, smoothness=0.45),
    BOOKS: mat_info(BOOKS, smoothness=0.3),
    FLOOR: mat_info(FLOOR, smoothness=0.55),
    BRASS: mat_info(BRASS, metallic=1.0, smoothness=0.75),
    PROPS: mat_info(PROPS, smoothness=0.3),
    LAMPGLOW: mat_info(LAMPGLOW, emission=(1.0, 1.0, 1.0), intensity=1.6),
    EXITGLOW: mat_info(EXITGLOW, emission=(0.3, 0.95, 0.4), intensity=2.0),
}


# ----------------------------------------------------------------------------- UV spaces
def wuv(u_m, v_m):
    """Wood sheet, metres."""
    return (u_m / TX.WM, v_m / TX.WM)


def ruv(R, u, v):
    """A point of a uv rect (u0, v0, u1, v1)."""
    return (R[0] + (R[2] - R[0]) * u, R[1] + (R[3] - R[1]) * v)


def wrect(R, inset=0.004):
    """A wood-sheet part (metres) as a uv rect."""
    return ((R[0] + inset) / TX.WM, (R[1] + inset) / TX.WM, (R[2] - inset) / TX.WM, (R[3] - inset) / TX.WM)


def brect(R, inset=1.5):
    """A books-atlas rect (px) as a uv rect."""
    return ((R[0] + inset) / TX.BN, (R[1] + inset) / TX.BN, (R[0] + R[2] - inset) / TX.BN, (R[1] + R[3] - inset) / TX.BN)


def grect(R, inset=0.02):
    w, h = R[2] - R[0], R[3] - R[1]
    return (R[0] + w * inset, R[1] + h * inset, R[2] - w * inset, R[3] - h * inset)


def bruv(sw, u, v):
    return TX.brass_uv(sw, u, v)


_gk = [0]


def grain(u_len, v_len):
    """A fresh patch of plain walnut: returns f(a, b) -> uv, a along the grain (metres), b across (0..v_len)."""
    _gk[0] += 1
    k = _gk[0]
    band = TX.R_GRAIN[1] - TX.R_GRAIN[0] - 0.03
    sc = 1.0 if v_len <= band else band / v_len
    v0 = TX.R_GRAIN[0] + 0.015 + ((k * 0.137) % 1.0) * (band - v_len * sc)
    u0 = (k * 0.618) % 1.0 * TX.WM
    return lambda a, b: wuv(u0 + a, v0 + b * sc)


class Frame:
    """A face of a wall: s runs along it, z up, d out of it (along x up = normal)."""

    def __init__(self, normal, origin=(0, 0, 0)):
        self.n = Vector(normal)
        self.a = UP.cross(self.n)
        self.o = Vector(origin)

    def p(self, s, z, d=0.0):
        return self.o + self.a * s + self.n * d + Vector((0, 0, z))


def quad(mb, pts, uvs, mat, n, flat=False):
    mb.face(pts, uvs, mat, n=n, flat=flat)


def strip(mb, F, s0, s1, prof, v0, lens=None, mat=WOOD, mitre=False, uoff=0.0):
    """A moulding: the profile [(z, d)...] run from s0 to s1. v0: the band's v at the profile's start (wood sheet metres).
    mitre: the run's ends follow the profile's depth (a ring round a pier)."""
    arc = 0.0
    for k in range(len(prof) - 1):
        (za, da), (zb, db) = prof[k], prof[k + 1]
        L = lens[k] if lens else math.hypot(zb - za, db - da)
        a0, a1 = (-da, da) if mitre else (s0, s1)
        b0, b1 = (-db, db) if mitre else (s0, s1)
        n = F.n * (zb - za) + UP * (da - db)
        quad(mb, [F.p(a0, za, da), F.p(a1, za, da), F.p(b1, zb, db), F.p(b0, zb, db)],
             [wuv(a0 + 3.5 + uoff, v0 + arc), wuv(a1 + 3.5 + uoff, v0 + arc), wuv(b1 + 3.5 + uoff, v0 + arc + L), wuv(b0 + 3.5 + uoff, v0 + arc + L)], mat, n)
        arc += L


def box(mb, lo, hi, uvf, mat, skip="", flat=False):
    """Axis box. uvf(face, a, b) -> uv with a, b the face's two in-plane coordinates (metres, from the box's low corner). skip: faces among xXyYzZ."""
    (x0, y0, z0), (x1, y1, z1) = lo, hi
    faces = {
        "x": ([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], (-1, 0, 0), (1, 2)),
        "X": ([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], (1, 0, 0), (1, 2)),
        "y": ([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], (0, -1, 0), (0, 2)),
        "Y": ([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], (0, 1, 0), (0, 2)),
        "z": ([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], (0, 0, -1), (0, 1)),
        "Z": ([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], (0, 0, 1), (0, 1)),
    }
    for key, (pts, n, (i, j)) in faces.items():
        if key in skip:
            continue
        quad(mb, pts, [uvf(key, p[i] - lo[i], p[j] - lo[j]) for p in pts], mat, n, flat)


def wood_box(mb, lo, hi, axis=None, skip="", mat=WOOD):
    """A plain walnut box, grain along `axis` (0, 1, 2; default the longest)."""
    size = [hi[i] - lo[i] for i in range(3)]
    if axis is None:
        axis = max(range(3), key=lambda i: size[i])
    maps = {}

    def uvf(key, a, b):
        i, j = {"x": (1, 2), "X": (1, 2), "y": (0, 2), "Y": (0, 2), "z": (0, 1), "Z": (0, 1)}[key]
        if key not in maps:
            along_first = (i == axis) or (j != axis and size[i] >= size[j])
            maps[key] = (along_first, grain(size[i] if along_first else size[j], size[j] if along_first else size[i]))
        along_first, g = maps[key]
        return g(a, b) if along_first else g(b, a)

    box(mb, lo, hi, uvf, mat, skip)


def lathe(mb, prof, seg, uvf, mat, cx=0.0, cy=0.0, a0=0.0, a1=2 * math.pi, sx=1.0, sy=1.0, flat=False):
    """Turn the profile [(r, z)...] about the vertical through (cx, cy). uvf(k, t, arc) with k the profile index, t the turn 0..1."""
    arcs = [0.0]
    for k in range(len(prof) - 1):
        arcs.append(arcs[-1] + math.hypot(prof[k + 1][0] - prof[k][0], prof[k + 1][1] - prof[k][1]))
    for i in range(seg):
        ta, tb = i / seg, (i + 1) / seg
        aa, ab = a0 + (a1 - a0) * ta, a0 + (a1 - a0) * tb
        am = (aa + ab) / 2
        for k in range(len(prof) - 1):
            (ra, za), (rb, zb) = prof[k], prof[k + 1]
            pts = [(cx + ra * math.cos(aa) * sx, cy + ra * math.sin(aa) * sy, za), (cx + ra * math.cos(ab) * sx, cy + ra * math.sin(ab) * sy, za),
                   (cx + rb * math.cos(ab) * sx, cy + rb * math.sin(ab) * sy, zb), (cx + rb * math.cos(aa) * sx, cy + rb * math.sin(aa) * sy, zb)]
            n = Vector((math.cos(am) * (zb - za), math.sin(am) * (zb - za), ra - rb))
            if n.length < 1e-9:
                continue
            mb.face(pts, [uvf(k, ta, arcs[k]), uvf(k, tb, arcs[k]), uvf(k + 1, tb, arcs[k + 1]), uvf(k + 1, ta, arcs[k + 1])], mat, n=n, flat=flat)


def tube(mb, path, radius, sides, uvf, mat, up=UP, closed=False, flat=False):
    """A round bar along the points. radius: number or one per point. uvf(i, j) with i the point, j the side 0..sides."""
    path = [Vector(p) for p in path]
    n = len(path)
    rings = []
    for i, p in enumerate(path):
        a = path[i - 1] if (i > 0 or closed) else p
        b = path[(i + 1) % n] if (i < n - 1 or closed) else p
        t = (b - a).normalized()
        side = t.cross(up)
        if side.length < 1e-6:
            side = t.cross(Vector((1, 0, 0)))
        side.normalize()
        v = side.cross(t)
        r = radius[i] if isinstance(radius, (list, tuple)) else radius
        rings.append([p + (side * math.cos(2 * math.pi * j / sides) + v * math.sin(2 * math.pi * j / sides)) * r for j in range(sides)])
    for i in range(n if closed else n - 1):
        i2 = (i + 1) % n
        for j in range(sides):
            j2 = (j + 1) % sides
            c = (rings[i][j] + rings[i][j2] + rings[i2][j] + rings[i2][j2]) / 4 - (path[i] + path[i2]) / 2
            mb.face([rings[i][j], rings[i][j2], rings[i2][j2], rings[i2][j]], [uvf(i, j), uvf(i, j + 1), uvf(i + 1, j + 1), uvf(i + 1, j)], mat, n=c, flat=flat)


def brass_tube(mb, path, radius, sides=6, sw=TX.BR_POLISHED, closed=False):
    n = len(path)
    tube(mb, path, radius, sides, lambda i, j: bruv(sw, i / max(1, n - (0 if closed else 1)), 0.2 + 0.6 * j / sides), BRASS, closed=closed)


def disc(mb, cx, cy, z, r, seg, uvf, mat, n=(0, 0, 1), r_in=0.0, z_in=None):
    """A flat disc or ring. uvf(x, y) with x, y in -1..1 over the outer radius."""
    z_in = z if z_in is None else z_in
    for i in range(seg):
        a, b = 2 * math.pi * i / seg, 2 * math.pi * (i + 1) / seg
        o0, o1 = (math.cos(a), math.sin(a)), (math.cos(b), math.sin(b))
        k = r_in / r
        if r_in <= 0:
            mb.face([(cx, cy, z_in), (cx + o0[0] * r, cy + o0[1] * r, z), (cx + o1[0] * r, cy + o1[1] * r, z)], [uvf(0, 0), uvf(*o0), uvf(*o1)], mat, n=n)
        else:
            mb.face([(cx + o0[0] * r_in, cy + o0[1] * r_in, z_in), (cx + o0[0] * r, cy + o0[1] * r, z), (cx + o1[0] * r, cy + o1[1] * r, z), (cx + o1[0] * r_in, cy + o1[1] * r_in, z_in)],
                    [uvf(o0[0] * k, o0[1] * k), uvf(*o0), uvf(*o1), uvf(o1[0] * k, o1[1] * k)], mat, n=n)


# ----------------------------------------------------------------------------- the bookcase
BAYS = [(0.24, 0.97), (1.03, 1.70), (1.76, 2.39), (2.45, 3.04), (3.10, 3.66)]
PLINTH_V = TX.R_PLINTH[0] + 0.02
CROWN_V = TX.R_CROWN[0] + 0.02
EDGE_V = TX.R_EDGE[0] + 0.015
TOP_V = TX.R_TOP[0] + 0.015
BACK_V = (TX.R_BACK[0] + 0.02, TX.R_BACK[1] - 0.02)


class Case:
    """Depths of a bookcase face, out from the wall's centre line."""

    def __init__(self, face, stile, edge, back, bookf, top, crown_z, cover):
        self.face, self.stile, self.edge, self.back, self.bookf, self.top, self.crown_z, self.cover = face, stile, edge, back, bookf, top, crown_z, cover
        k = face - stile
        self.plinth = [(0.0, face), (0.20, face), (0.225, face - k * 0.375), (0.24, stile)]
        c, t = crown_z, top
        self.crown = [(c, stile), (c + 0.10, stile), (c + 0.115, stile + k * 0.3), (c + 0.14, stile + k * 0.3), (c + 0.19, stile + k * 0.575), (c + 0.235, face), (t, face)]
        self.bays = BAYS[:4] + [(BAYS[4][0], crown_z)]


WALL = Case(face=0.5, stile=0.46, edge=0.45, back=0.10, bookf=0.438, top=4.0, crown_z=3.66, cover=(0.22, 0.31))
SLAB = Case(face=0.25, stile=0.232, edge=0.224, back=0.03, bookf=0.214, top=3.9, crown_z=3.60, cover=(0.14, 0.18))


def spine_uv(i):
    return brect(TX.spine_cell(i), 1.5)


def book_palette(i):
    return TX.SPINE_COLOUR[i]


def bay_shell(mb, F, C, s0, s1, z0, z1, first, last):
    """The inside of a bay: back, floor, ceiling and both sides, in the occluded band of the sheet."""
    b = C.back
    ff = C.stile if first else C.edge
    cf = C.stile if last else C.edge
    u0, u1 = s0 + 3.5, s1 + 3.5
    va, vb = BACK_V
    quad(mb, [F.p(s0, z0, b), F.p(s1, z0, b), F.p(s1, z1, b), F.p(s0, z1, b)], [wuv(u0, va), wuv(u1, va), wuv(u1, vb), wuv(u0, vb)], WOOD, F.n)
    quad(mb, [F.p(s0, z0, ff), F.p(s1, z0, ff), F.p(s1, z0, b), F.p(s0, z0, b)],
         [wuv(u0, TOP_V), wuv(u1, TOP_V), wuv(u1, TOP_V + ff - b), wuv(u0, TOP_V + ff - b)], WOOD, UP)
    quad(mb, [F.p(s0, z1, cf), F.p(s1, z1, cf), F.p(s1, z1, b), F.p(s0, z1, b)], [wuv(u0, vb - 0.03), wuv(u1, vb - 0.03), wuv(u1, vb), wuv(u0, vb)], WOOD, -UP)
    for s, n in ((s0, F.a), (s1, -F.a)):
        quad(mb, [F.p(s, z0, C.stile), F.p(s, z0, b), F.p(s, z1, b), F.p(s, z1, C.stile)],
             [wuv(s + 3.5 + 0.3, va), wuv(s + 3.5, va), wuv(s + 3.5, vb), wuv(s + 3.5 + 0.3, vb)], WOOD, n)


def fill_books(mb, F, C, s0, s1, z0, zh, rng, gap_p=0.06, stack_p=0.06, lean_p=0.10, thick=(0.05, 0.125)):
    """Stand books along a shelf: sets, singles, leaning ones, lying stacks and gaps. Only faces that can show are made."""
    row = []          # upright books, in order: [a, b, h, d, w, spine, pages, joined_to_previous]
    s = s0 + rng.uniform(0.0, 0.015)
    base_h = zh * rng.uniform(0.70, 0.93)
    base_d = C.bookf - rng.uniform(0.0, 0.03)
    joined = False
    since = 0
    hmax = zh - 0.03

    def upright(t, h, d, w, sp, pg):
        nonlocal s, joined
        row.append([s, s + t, h, d, w, sp, pg, joined])
        s += t + 0.0015
        joined = True

    while s < s1 - thick[0]:
        r = rng.random()
        room = s1 - s
        if since > 4 and rng.random() < 0.35:
            base_h = zh * rng.uniform(0.66, 0.94)
            base_d = C.bookf - rng.uniform(0.0, 0.035)
            since = 0
        if r < gap_p and row and room > 0.4:
            # a leaning book closes the run, then a gap
            if rng.random() < 0.75:
                t = rng.uniform(thick[0], thick[1] * 0.8)
                h = min(hmax, base_h * rng.uniform(0.9, 1.0))
                ang = math.radians(rng.uniform(10, 22))
                foot = h * math.sin(ang)
                if joined and room > foot + t + 0.1:
                    lean_book(mb, F, s + foot, z0, t, h, ang, base_d - 0.004, min(rng.uniform(*C.cover), base_d - C.back - 0.004), int(rng.integers(0, 128)))
                    s += foot + t * math.cos(ang)
            s += rng.uniform(0.07, 0.3)
            joined = False
        elif r < gap_p + stack_p and room > 0.62:
            L = rng.uniform(0.40, 0.55) * min(1.0, C.cover[1] / 0.22)
            z = z0
            n = 0
            while n < 4:
                t = rng.uniform(0.055, 0.115)
                if z + t > z0 + zh * 0.62 or (n >= 2 and rng.random() < 0.4):
                    break
                Lk = L * rng.uniform(0.82, 1.0)
                off = (L - Lk) * rng.random()
                flat_book(mb, F, s + 0.01 + off, s + 0.01 + off + Lk, z, z + t, base_d - rng.uniform(0.0, 0.03), min(C.cover[1], base_d - C.back - 0.03), int(rng.integers(0, 128)), n)
                z += t
                n += 1
            s += L + 0.03
            joined = False
        else:
            n = int(rng.choice([1, 1, 1, 1, 1, 1, 1, 1, 2, 2, 3, 4, 6]))
            sp = int(rng.integers(0, 128))
            t = rng.uniform(*thick) * (0.8 if n > 2 else 1.0)
            if rng.random() < 0.25:
                t = rng.uniform(thick[0] * 0.8, thick[0] * 1.3)
            h = min(hmax, base_h * rng.uniform(0.88, 1.05))
            d = base_d + rng.uniform(-0.01, 0.004)
            w = min(rng.uniform(*C.cover), d - C.back - 0.004)
            pg = 1 if rng.random() < 0.12 else 0
            for k in range(n):
                if s + t > s1 - 0.004:
                    break
                upright(t, h if n > 1 else h, d + (rng.uniform(-0.004, 0.004) if n > 1 else 0.0), w, sp, pg)
                since += 1
    # faces
    for i, (a, b, h, d, w, sp, pg, jn) in enumerate(row):
        z1 = z0 + h
        R = spine_uv(sp)
        quad(mb, [F.p(a, z0, d), F.p(b, z0, d), F.p(b, z1, d), F.p(a, z1, d)], [(R[0], R[1]), (R[2], R[1]), (R[2], R[3]), (R[0], R[3])], BOOKS, F.n)
        P = brect(TX.R_PAGES[pg], 2)
        quad(mb, [F.p(a, z1, d), F.p(b, z1, d), F.p(b, z1, d - w), F.p(a, z1, d - w)], [(P[0], P[1]), (P[2], P[1]), (P[2], P[3]), (P[0], P[3])], BOOKS, UP)
        S = brect(TX.R_SWATCH[book_palette(sp)], 4)
        left = row[i - 1] if (i > 0 and jn) else None
        right = row[i + 1] if (i + 1 < len(row) and row[i + 1][7]) else None
        for nb, s_, nrm in ((left, a, -F.a), (right, b, F.a)):
            at_wall = nb is None and ((s_ - s0 < 0.02) if nrm == -F.a else (s1 - s_ < 0.02))
            if at_wall:
                continue
            if nb is None or h > nb[2] + 0.008 or d > nb[3] + 0.004:
                quad(mb, [F.p(s_, z0, d), F.p(s_, z0, d - w), F.p(s_, z1, d - w), F.p(s_, z1, d)], [(S[0], S[1]), (S[2], S[1]), (S[2], S[3]), (S[0], S[3])], BOOKS, nrm)


def lean_book(mb, F, sp_, z0, t, h, ang, d, w, sp):
    """A book leaning left, standing on its lower left corner at s = sp_."""
    c, sn = math.cos(ang), math.sin(ang)

    def P(x, z, dd):
        return F.p(sp_ + x * c - z * sn, z0 + x * sn + z * c, dd)

    R = spine_uv(sp)
    quad(mb, [P(0, 0, d), P(t, 0, d), P(t, h, d), P(0, h, d)], [(R[0], R[1]), (R[2], R[1]), (R[2], R[3]), (R[0], R[3])], BOOKS, F.n)
    Pg = brect(TX.R_PAGES[0], 2)
    quad(mb, [P(0, h, d), P(t, h, d), P(t, h, d - w), P(0, h, d - w)], [(Pg[0], Pg[1]), (Pg[2], Pg[1]), (Pg[2], Pg[3]), (Pg[0], Pg[3])], BOOKS, UP)
    S = brect(TX.R_SWATCH[book_palette(sp)], 4)
    quad(mb, [P(t, 0, d), P(t, 0, d - w), P(t, h, d - w), P(t, h, d)], [(S[0], S[1]), (S[2], S[1]), (S[2], S[3]), (S[0], S[3])], BOOKS, F.a + UP * 0.3)


def flat_book(mb, F, a, b, z0, z1, d, w, sp, k=0):
    """A book lying on a shelf, its back to the room."""
    R = spine_uv(sp)
    quad(mb, [F.p(a, z0, d), F.p(b, z0, d), F.p(b, z1, d), F.p(a, z1, d)], [(R[0], R[1]), (R[0], R[3]), (R[2], R[3]), (R[2], R[1])], BOOKS, F.n)
    pal = book_palette(sp)
    if pal in TX.COVER_COLOUR:
        Cv = brect(TX.R_COVER[TX.COVER_COLOUR.index(pal)], 3)
    else:
        Cv = brect(TX.R_SWATCH[pal], 4)
    quad(mb, [F.p(a, z1, d), F.p(b, z1, d), F.p(b, z1, d - w), F.p(a, z1, d - w)], [(Cv[0], Cv[1]), (Cv[0], Cv[3]), (Cv[2], Cv[3]), (Cv[2], Cv[1])], BOOKS, UP)
    Pg = brect(TX.R_PAGES[0], 2)
    for s_, nrm in ((a, -F.a), (b, F.a)):
        quad(mb, [F.p(s_, z0, d - 0.008), F.p(s_, z0, d - w), F.p(s_, z1, d - w), F.p(s_, z1, d - 0.008)], [(Pg[0], Pg[1]), (Pg[0], Pg[3] * 0.4 + Pg[1] * 0.6), (Pg[2], Pg[3] * 0.4 + Pg[1] * 0.6), (Pg[2], Pg[1])], BOOKS, nrm)


def scrolls(mb, F, C, s0, s1, z0, zh, rng):
    """Rolled parchments stacked like logs, ends to the room."""
    r = 0.058
    E, B = brect(TX.R_SCROLL_END, 3), brect(TX.R_SCROLL_BODY, 3)
    n0 = int((s1 - s0 - 0.02) / (2 * r))
    k = 0
    while True:
        zc = z0 + r + k * r * 1.74
        n = n0 - k
        if zc + r > z0 + zh - 0.06 or n < 2:
            break
        for i in range(n):
            if k > 1 and rng.random() < 0.18:
                continue
            sc = s0 + 0.012 + r + (i + 0.5 * k) * 2 * r + (s1 - s0 - 0.024 - n0 * 2 * r) * 0.5
            d = C.bookf - rng.uniform(0.0, 0.07)
            ring = [(sc + r * math.cos(math.pi / 3 * j + math.pi / 6), zc + r * math.sin(math.pi / 3 * j + math.pi / 6)) for j in range(6)]
            mb.face([F.p(s, z, d) for s, z in ring], [ruv(E, 0.5 + 0.5 * math.cos(math.pi / 3 * j + math.pi / 6), 0.5 + 0.5 * math.sin(math.pi / 3 * j + math.pi / 6)) for j in range(6)], BOOKS, n=F.n)
            for j in (0, 1):          # the two faces that look up
                (sa, za), (sb, zb) = ring[j], ring[j + 1]
                quad(mb, [F.p(sa, za, d), F.p(sb, zb, d), F.p(sb, zb, C.back + 0.02), F.p(sa, za, C.back + 0.02)],
                     [ruv(B, 0.1, j * 0.5), ruv(B, 0.1, j * 0.5 + 0.5), ruv(B, 0.9, j * 0.5 + 0.5), ruv(B, 0.9, j * 0.5)], BOOKS, UP)
        k += 1


def boxes(mb, F, C, s0, s1, z0, zh, rng):
    """Archive boxes with blank brass label holders."""
    Fr, Sw = brect(TX.R_BOX, 3), brect(TX.R_SWATCH[6], 4)
    s = s0 + 0.02
    while s < s1 - 0.2:
        w = rng.uniform(0.2, 0.3)
        if s + w > s1 - 0.01:
            break
        h = min(zh - 0.04, rng.uniform(0.34, 0.52))
        d = C.bookf - rng.uniform(0.0, 0.03)
        back = C.back + 0.03
        levels = [(z0, z0 + h)]
        if h < zh * 0.55 and rng.random() < 0.6:
            levels.append((z0 + h, min(z0 + zh - 0.04, z0 + h + rng.uniform(0.12, 0.2))))
        for (za, zb) in levels:
            quad(mb, [F.p(s, za, d), F.p(s + w, za, d), F.p(s + w, zb, d), F.p(s, zb, d)], [(Fr[0], Fr[1]), (Fr[2], Fr[1]), (Fr[2], Fr[3]), (Fr[0], Fr[3])], BOOKS, F.n)
            quad(mb, [F.p(s, zb, d), F.p(s + w, zb, d), F.p(s + w, zb, back), F.p(s, zb, back)], [(Sw[0], Sw[1]), (Sw[2], Sw[1]), (Sw[2], Sw[3]), (Sw[0], Sw[3])], BOOKS, UP)
            for s_, nrm in ((s, -F.a), (s + w, F.a)):
                quad(mb, [F.p(s_, za, d), F.p(s_, za, back), F.p(s_, zb, back), F.p(s_, zb, d)], [(Sw[0], Sw[1]), (Sw[2], Sw[1]), (Sw[2], Sw[3]), (Sw[0], Sw[3])], BOOKS, nrm)
        s += w + rng.uniform(0.012, 0.05)


def panel_door(mb, F, s0, s1, z0, z1, d, fw=0.075, sink=0.014, glass=None, bars=(1, 3)):
    """A framed door leaf: a sunk fielded panel, or glass behind glazing bars."""
    gs, gr = grain(z1 - z0, fw), grain(s1 - s0, fw)
    for a, b in ((s0, s0 + fw), (s1 - fw, s1)):
        quad(mb, [F.p(a, z0, d), F.p(b, z0, d), F.p(b, z1, d), F.p(a, z1, d)], [gs(0, 0), gs(0, fw), gs(z1 - z0, fw), gs(z1 - z0, 0)], WOOD, F.n)
    for a, b in ((z0, z0 + fw), (z1 - fw, z1)):
        quad(mb, [F.p(s0 + fw, a, d), F.p(s1 - fw, a, d), F.p(s1 - fw, b, d), F.p(s0 + fw, b, d)], [gr(fw, 0), gr(s1 - s0 - fw, 0), gr(s1 - s0 - fw, fw), gr(fw, fw)], WOOD, F.n)
    i0, i1, j0, j1 = s0 + fw, s1 - fw, z0 + fw, z1 - fw
    bv = 0.02
    di = d - sink
    gb = grain(z1 - z0, bv * 2)
    ring_o = [(i0, j0), (i1, j0), (i1, j1), (i0, j1)]
    ring_i = [(i0 + bv, j0 + bv), (i1 - bv, j0 + bv), (i1 - bv, j1 - bv), (i0 + bv, j1 - bv)]
    nrm = [UP, -F.a, -UP, F.a]
    for k in range(4):
        k2 = (k + 1) % 4
        quad(mb, [F.p(ring_o[k][0], ring_o[k][1], d), F.p(ring_o[k2][0], ring_o[k2][1], d), F.p(ring_i[k2][0], ring_i[k2][1], di), F.p(ring_i[k][0], ring_i[k][1], di)],
             [gb(0, 0), gb(0.5, 0), gb(0.5, bv), gb(0, bv)], WOOD, F.n + nrm[k] * 0.7)
    a, b, c, e = i0 + bv, i1 - bv, j0 + bv, j1 - bv
    if glass is None:
        gp = grain(e - c, b - a)
        quad(mb, [F.p(a, c, di), F.p(b, c, di), F.p(b, e, di), F.p(a, e, di)], [gp(0, 0), gp(0, b - a), gp(e - c, b - a), gp(e - c, 0)], WOOD, F.n)
    else:
        G, flip = glass
        u0, u1 = (G[2], G[0]) if flip else (G[0], G[2])
        quad(mb, [F.p(a, c, di), F.p(b, c, di), F.p(b, e, di), F.p(a, e, di)], [(u0, G[1]), (u1, G[1]), (u1, G[3]), (u0, G[3])], PROPS, F.n)
        bw = 0.022
        dm = d - 0.004
        gm = grain(e - c, bw)
        for k in range(bars[0]):
            sc = a + (b - a) * (k + 1) / (bars[0] + 1)
            quad(mb, [F.p(sc - bw / 2, c, dm), F.p(sc + bw / 2, c, dm), F.p(sc + bw / 2, e, dm), F.p(sc - bw / 2, e, dm)], [gm(0, 0), gm(0, bw), gm(e - c, bw), gm(e - c, 0)], WOOD, F.n)
        for k in range(bars[1]):
            zc = c + (e - c) * (k + 1) / (bars[1] + 1)
            quad(mb, [F.p(a, zc - bw / 2, dm), F.p(b, zc - bw / 2, dm), F.p(b, zc + bw / 2, dm), F.p(a, zc + bw / 2, dm)], [gm(0, 0), gm(b - a, 0), gm(b - a, bw), gm(0, bw)], WOOD, F.n)


def rebate(mb, F, C, s0, s1, z0, z1, d, r0, r1):
    """Close the step between a door / panel at depth d and what surrounds it (stiles, board edges), so no slit shows the hollow case."""
    top = C.edge if r1 < len(C.bays) - 1 else C.stile
    bot = C.stile if r0 == 0 else C.edge
    sides = (((s0, z0), (s0, z1), F.a, C.stile), ((s1, z1), (s1, z0), -F.a, C.stile), ((s1, z0), (s0, z0), UP, bot), ((s0, z1), (s1, z1), -UP, top))
    for (pa, pb, nin, ref) in sides:
        if abs(ref - d) < 1e-5:
            continue
        L = math.hypot(pb[0] - pa[0], pb[1] - pa[1])
        g = grain(L, 0.02)
        quad(mb, [F.p(pa[0], pa[1], d), F.p(pb[0], pb[1], d), F.p(pb[0], pb[1], ref), F.p(pa[0], pa[1], ref)],
             [g(0, 0), g(L, 0), g(L, 0.012), g(0, 0.012)], WOOD, nin if ref > d else -nin)


def knob(mb, F, s, z, d, r=0.028):
    K = wrect(TX.M_KNOB, 0.01)
    tip = F.p(s, z, d + r * 0.9)
    ring = [F.p(s + r * math.cos(math.pi / 3 * j), z + r * math.sin(math.pi / 3 * j), d) for j in range(6)]
    for j in range(6):
        mb.face([ring[j], ring[(j + 1) % 6], tip], [ruv(K, 0.5 + 0.45 * math.cos(math.pi / 3 * j), 0.5 + 0.45 * math.sin(math.pi / 3 * j)),
                                                    ruv(K, 0.5 + 0.45 * math.cos(math.pi / 3 * (j + 1)), 0.5 + 0.45 * math.sin(math.pi / 3 * (j + 1))), ruv(K, 0.5, 0.5)], WOOD, n=F.n)


def shelf_plate(mb, F, s, z, d, w=0.17, h=0.042):
    P = wrect(TX.M_PLATE, 0.006)
    quad(mb, [F.p(s - w / 2, z - h / 2, d), F.p(s + w / 2, z - h / 2, d), F.p(s + w / 2, z + h / 2, d), F.p(s - w / 2, z + h / 2, d)],
         [(P[0], P[1]), (P[2], P[1]), (P[2], P[3]), (P[0], P[3])], WOOD, F.n)


def bust(mb, F, sc, z0, dc, scale=1.4, depth=0.5):
    """A marble head and shoulders on a socle: the chest is a flattened turning, the head a deeper one set a little forward."""
    Mb = PR_MARBLE
    c = F.p(sc, z0, dc)
    M = Matrix.Translation(c) @ Matrix(((F.a.x, F.n.x, 0, 0), (F.a.y, F.n.y, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
    mb.push(M)
    k = scale
    uvf = lambda i, t, arc: ruv(Mb, t, min(1.0, arc / (1.5 * k)))
    socle = [(0.16, 0.0), (0.16, 0.035), (0.125, 0.06), (0.10, 0.12), (0.10, 0.17), (0.125, 0.20), (0.145, 0.215), (0.0, 0.215)]
    lathe(mb, [(r * k, z * k) for r, z in socle], 10, uvf, PROPS, sy=0.8)
    chest = [(0.0, 0.20), (0.10, 0.21), (0.19, 0.27), (0.265, 0.38), (0.315, 0.50), (0.325, 0.575), (0.29, 0.635), (0.20, 0.675), (0.115, 0.715), (0.078, 0.76), (0.074, 0.86)]
    lathe(mb, [(r * k, z * k) for r, z in chest], 12, uvf, PROPS, sy=depth)
    head = [(0.066, 0.84), (0.082, 0.865), (0.108, 0.90), (0.126, 0.96), (0.136, 1.04), (0.132, 1.12), (0.112, 1.19), (0.07, 1.24), (0.0, 1.26)]
    hy = 0.018 * k
    lathe(mb, [(r * k, z * k) for r, z in head], 10, uvf, PROPS, cy=hy, sy=1.18)
    # brow ridge, nose and chin: a few planes on the front of the head
    y0 = hy + 0.136 * 1.18 * k
    zf = 1.04 * k

    def tri(p0, p1, p2, n):
        mb.face([p0, p1, p2], [ruv(Mb, 0.40, 0.40), ruv(Mb, 0.46, 0.40), ruv(Mb, 0.43, 0.46)], PROPS, n=n)

    tip = (0.0, y0 + 0.045 * k, zf - 0.035 * k)
    top = (0.0, y0 - 0.004 * k, zf + 0.06 * k)
    bl, br = (-0.03 * k, y0 - 0.012 * k, zf - 0.05 * k), (0.03 * k, y0 - 0.012 * k, zf - 0.05 * k)
    tri(top, bl, tip, (-1, 0.6, 0.1))
    tri(top, tip, br, (1, 0.6, 0.1))
    tri(bl, br, tip, (0, 0.3, -1))
    for sx in (-1, 1):
        # brow
        a0, a1, a2 = (sx * 0.012 * k, y0 - 0.004 * k, zf + 0.062 * k), (sx * 0.095 * k, y0 - 0.05 * k, zf + 0.055 * k), (sx * 0.05 * k, y0 + 0.012 * k, zf + 0.085 * k)
        a3 = (sx * 0.055 * k, y0 - 0.02 * k, zf + 0.035 * k)
        tri(a0, a1, a2, (sx * 0.2, 1, 0.6))
        tri(a0, a1, a3, (sx * 0.2, 0.6, -1))
    ch = (0.0, hy + 0.118 * k, 0.895 * k)
    cl, cr, cu = (-0.045 * k, hy + 0.09 * k, 0.90 * k), (0.045 * k, hy + 0.09 * k, 0.90 * k), (0.0, hy + 0.125 * k, 0.945 * k)
    tri(cl, cr, ch, (0, 0.3, -1))
    tri(cl, ch, cu, (-1, 1, 0))
    tri(cr, ch, cu, (1, 1, 0))
    mb.pop()


def niche(mb, F, C, s0, s1, z0, z1):
    """An arched recess with a bust, in place of three shelves."""
    sc = (s0 + s1) / 2
    a = 0.54
    zs = z1 - a - 0.1
    d = C.stile - 0.004
    e = d - (C.back + 0.02)
    nseg = 10
    g1, g2 = grain(z1 - z0, sc - a - s0), grain(z1 - z0, sc - a - s0)
    quad(mb, [F.p(s0, z0, d), F.p(sc - a, z0, d), F.p(sc - a, zs, d), F.p(s0, zs, d)], [g1(0, 0), g1(0, sc - a - s0), g1(zs - z0, sc - a - s0), g1(zs - z0, 0)], WOOD, F.n)
    quad(mb, [F.p(sc + a, z0, d), F.p(s1, z0, d), F.p(s1, zs, d), F.p(sc + a, zs, d)], [g2(0, 0), g2(0, s1 - sc - a), g2(zs - z0, s1 - sc - a), g2(zs - z0, 0)], WOOD, F.n)
    gt = grain(s1 - s0, 0.42)
    arch = [(sc + a * math.cos(math.pi * i / nseg), zs + a * math.sin(math.pi * i / nseg)) for i in range(nseg + 1)]
    for i in range(nseg):
        (sa, za), (sb, zb) = arch[i], arch[i + 1]
        quad(mb, [F.p(sa, za, d), F.p(sa, z1, d), F.p(sb, z1, d), F.p(sb, zb, d)],
             [gt(sa - s0, (za - zs) * 0.6), gt(sa - s0, (z1 - zs) * 0.6), gt(sb - s0, (z1 - zs) * 0.6), gt(sb - s0, (zb - zs) * 0.6)], WOOD, F.n)
    # archivolt: a raised band round the opening
    ga = grain(math.pi * a + 2 * (zs - z0), 0.07)
    path = [(sc + a, z0)] + arch + [(sc - a, z0)]
    outer = [(sc + a + 0.07, z0)] + [(sc + (a + 0.07) * math.cos(math.pi * i / nseg), zs + (a + 0.07) * math.sin(math.pi * i / nseg)) for i in range(nseg + 1)] + [(sc - a - 0.07, z0)]
    run = 0.0
    for i in range(len(path) - 1):
        L = math.hypot(path[i + 1][0] - path[i][0], path[i + 1][1] - path[i][1])
        quad(mb, [F.p(path[i][0], path[i][1], d + 0.012), F.p(outer[i][0], outer[i][1], d + 0.012), F.p(outer[i + 1][0], outer[i + 1][1], d + 0.012), F.p(path[i + 1][0], path[i + 1][1], d + 0.012)],
             [ga(run, 0), ga(run, 0.07), ga(run + L, 0.07), ga(run + L, 0)], WOOD, F.n)
        mid = Vector((path[i][0] + path[i + 1][0] - 2 * sc, 0, 0))
        quad(mb, [F.p(outer[i][0], outer[i][1], d + 0.012), F.p(outer[i][0], outer[i][1], d), F.p(outer[i + 1][0], outer[i + 1][1], d), F.p(outer[i + 1][0], outer[i + 1][1], d + 0.012)],
             [ga(run, 0.06), ga(run, 0.07), ga(run + L, 0.07), ga(run + L, 0.06)], WOOD,
             F.a * (outer[i][0] + outer[i + 1][0] - 2 * sc) + UP * max(0.0, outer[i][1] + outer[i + 1][1] - 2 * zs))
        run += L
    # the recess: half an oval in plan, a quarter dome over it
    va, vb = BACK_V
    nphi, npsi = 8, 4

    def wallp(i, z):
        phi = math.pi * i / nphi
        return F.p(sc + a * math.cos(phi), z, d + 0.012 - (e + 0.012) * math.sin(phi))

    def dome(i, j):
        phi, psi = math.pi * i / nphi, math.pi / 2 * j / npsi
        return F.p(sc + a * math.cos(phi) * math.cos(psi), zs + a * math.sin(psi), d + 0.012 - (e + 0.012) * math.sin(phi) * math.cos(psi))

    for i in range(nphi):
        phm = math.pi * (i + 0.5) / nphi
        nin = -F.a * math.cos(phm) + F.n * math.sin(phm)
        quad(mb, [wallp(i, z0), wallp(i + 1, z0), wallp(i + 1, zs), wallp(i, zs)], [wuv(i * 0.2, va + 0.1), wuv(i * 0.2 + 0.2, va + 0.1), wuv(i * 0.2 + 0.2, vb - 0.1), wuv(i * 0.2, vb - 0.1)], WOOD, nin)
        for j in range(npsi):
            quad(mb, [dome(i, j), dome(i + 1, j), dome(i + 1, j + 1), dome(i, j + 1)],
                 [wuv(i * 0.2, vb - 0.1 + j * 0.02), wuv(i * 0.2 + 0.2, vb - 0.1 + j * 0.02), wuv(i * 0.2 + 0.2, vb - 0.08 + j * 0.02), wuv(i * 0.2, vb - 0.08 + j * 0.02)], WOOD, nin - UP * (0.3 + 0.3 * j))
        mb.face([F.p(sc, z0, d), wallp(i, z0), wallp(i + 1, z0)], [wuv(1.0, TOP_V + 0.02), wuv(1.0 + i * 0.1, TOP_V + 0.3), wuv(1.1 + i * 0.1, TOP_V + 0.3)], WOOD, n=UP)
    bust(mb, F, sc, z0, d - 0.17)


def case_face(mb, F, C, s_lo, s_hi, stiles, layout, rng, ends=(0.09, 0.09), plates=True, rail=True, skirt=True, books=None):
    """One face of a bookcase from s_lo to s_hi. stiles: centres of the inner uprights (0.08 wide). layout(column) -> [(kind, first row, last row)...]."""
    books = books or {}
    strip(mb, F, s_lo, s_hi, C.plinth, PLINTH_V, TX.PLINTH_LEN)
    strip(mb, F, s_lo, s_hi, C.crown, CROWN_V, TX.CROWN_LEN)
    z_lo, z_hi = C.plinth[-1][0], C.crown_z
    edges = [(s_lo, s_lo + ends[0])] + [(c - 0.055, c + 0.055) for c in stiles] + [(s_hi - ends[1], s_hi)]
    for (a, b) in edges:
        g = grain(z_hi - z_lo, b - a)
        quad(mb, [F.p(a, z_lo, C.stile), F.p(b, z_lo, C.stile), F.p(b, z_hi, C.stile), F.p(a, z_hi, C.stile)], [g(0, 0), g(0, b - a), g(z_hi - z_lo, b - a), g(z_hi - z_lo, 0)], WOOD, F.n)
    cols = [(edges[i][1], edges[i + 1][0]) for i in range(len(edges) - 1)]
    nrow = len(C.bays)
    for j, (s0, s1) in enumerate(cols):
        groups = layout(j)
        for gi, (kind, r0, r1) in enumerate(groups):
            z0, z1 = C.bays[r0][0], C.bays[r1][1]
            if r1 < nrow - 1:
                # the board over this group: its front edge
                za, zb = C.bays[r1][1], C.bays[r1 + 1][0]
                quad(mb, [F.p(s0, za, C.edge), F.p(s1, za, C.edge), F.p(s1, zb, C.edge), F.p(s0, zb, C.edge)],
                     [wuv(s0 + 3.5, EDGE_V), wuv(s1 + 3.5, EDGE_V), wuv(s1 + 3.5, EDGE_V + 0.05), wuv(s0 + 3.5, EDGE_V + 0.05)], WOOD, F.n)
                if plates and (j * 7 + r1 * 3) % 5 != 0:
                    shelf_plate(mb, F, (s0 + s1) / 2 + ((j * 5 + r1 * 3) % 3 - 1) * 0.2, (za + zb) / 2, C.edge + 0.003)
            if kind in ("books", "scrolls", "boxes", "empty"):
                bay_shell(mb, F, C, s0, s1, z0, z1, r0 == 0, r1 == nrow - 1)
                if kind == "books":
                    fill_books(mb, F, C, s0 + 0.004, s1 - 0.004, z0, z1 - z0, rng, **books)
                elif kind == "scrolls":
                    scrolls(mb, F, C, s0, s1, z0, z1 - z0, rng)
                elif kind == "boxes":
                    boxes(mb, F, C, s0, s1, z0, z1 - z0, rng)
            elif kind == "cupboard":
                mid = (s0 + s1) / 2
                panel_door(mb, F, s0, mid, z0, z1, C.stile - 0.004)
                panel_door(mb, F, mid, s1, z0, z1, C.stile - 0.004)
                rebate(mb, F, C, s0, s1, z0, z1, C.stile - 0.004, r0, r1)
                for sg in (-1, 1):
                    knob(mb, F, mid + sg * 0.045, (z0 + z1) / 2 + 0.08, C.stile - 0.004)
            elif kind == "glass":
                mid = (s0 + s1) / 2
                G = TX.p_rect(TX.P_GLASS, 3)
                panel_door(mb, F, s0, mid, z0, z1, C.stile - 0.002, sink=0.022, glass=(G, False), bars=(1, 3))
                panel_door(mb, F, mid, s1, z0, z1, C.stile - 0.002, sink=0.022, glass=(G, True), bars=(1, 3))
                rebate(mb, F, C, s0, s1, z0, z1, C.stile - 0.002, r0, r1)
                for sg in (-1, 1):
                    knob(mb, F, mid + sg * 0.04, z0 + (z1 - z0) * 0.42, C.stile - 0.002, r=0.022)
            elif kind == "niche":
                niche(mb, F, C, s0, s1, z0, z1)
                rebate(mb, F, C, s0, s1, z0, z1, C.stile - 0.004, r0, r1)
    if rail:
        # brass ladder rail under the cornice, on a bracket at every upright
        zr, dr = C.crown_z - 0.06, C.face - 0.014
        Br = wrect(TX.M_BRASS, 0.01)
        tube(mb, [F.p(s_lo, zr, dr), F.p(s_hi, zr, dr)], 0.011, 5, lambda i, j: ruv(Br, i, j / 5.0), WOOD)
        for (a, b) in edges:
            sc = (a + b) / 2
            quad(mb, [F.p(sc - 0.012, zr - 0.012, C.stile), F.p(sc + 0.012, zr - 0.012, C.stile), F.p(sc + 0.012, zr - 0.008, dr), F.p(sc - 0.012, zr - 0.008, dr)],
                 [ruv(Br, 0.1, 0.1), ruv(Br, 0.2, 0.1), ruv(Br, 0.2, 0.3), ruv(Br, 0.1, 0.3)], WOOD, UP)
    if skirt:
        border(mb, F, s_lo, s_hi, C.face, C.face + 0.12, 0.006)


def border(mb, F, s0, s1, d0, d1, z, mitre=False):
    """The parquet's dark border plank along a wall foot, in 1 m lengths."""
    B = wrect(TX.M_BORDER, 0.004)
    n = max(1, int(round((s1 - s0))))
    for k in range(n):
        a, b = s0 + (s1 - s0) * k / n, s0 + (s1 - s0) * (k + 1) / n
        a0, b0 = a, b
        a1, b1 = a, b
        if mitre:
            if k == 0:
                a0, a1 = -d0, -d1
            if k == n - 1:
                b0, b1 = d0, d1
        quad(mb, [F.p(a0, z, d0), F.p(b0, z, d0), F.p(b1, z, d1), F.p(a1, z, d1)], [(B[0], B[1]), (B[2], B[1]), (B[2], B[3]), (B[0], B[3])], WOOD, UP)


# ----------------------------------------------------------------------------- wall segments
def wall(name, variant, seed):
    mb = MB(name)
    for side, nx in enumerate((1, -1)):
        F = Frame((nx, 0, 0))
        rng = np.random.default_rng(seed * 10 + side)
        std = [("books", r, r) for r in range(5)]
        if variant == "A":
            stiles = (-1.5, 0.0, 1.5)
            layout = lambda j: std
        elif variant == "B":
            stiles = (-1.5, 0.0, 1.5)
            layout = lambda j: [("cupboard", 0, 0), ("glass", 1, 3), ("books", 4, 4)] if j in (1, 2) else std
        else:
            stiles = (-1.9, -0.8, 0.8, 1.9)

            def layout(j, side=side):
                if j == 2:
                    return [("cupboard", 0, 0), ("niche", 1, 3), ("books", 4, 4)]
                if j == (1 if side == 0 else 3):
                    return [("books", 0, 0), ("books", 1, 1), ("scrolls", 2, 2), ("scrolls", 3, 3), ("books", 4, 4)]
                if j == (3 if side == 0 else 1):
                    return [("boxes", 0, 0), ("boxes", 1, 1), ("books", 2, 2), ("books", 3, 3), ("books", 4, 4)]
                return std
        case_face(mb, F, WALL, -3.0, 3.0, stiles, layout, rng)
    g = grain(6.0, 1.0)
    quad(mb, [(-0.5, -3, H), (0.5, -3, H), (0.5, 3, H), (-0.5, 3, H)], [g(0, 0), g(0, 1), g(6, 1), g(6, 0)], WOOD, UP)
    return mb


# ----------------------------------------------------------------------------- nodes: carved piers
PIER_W, PIER_BASE = 0.52, 0.57
SIDES = {"+X": (1, 0, 0), "+Y": (0, 1, 0), "-X": (-1, 0, 0), "-Y": (0, -1, 0)}


def pier_profiles(w=PIER_W, top=H, base=PIER_BASE):
    k = base - w
    plinth = [(0.0, base), (0.20, base), (0.23, base - k * 0.4), (0.26, w)]
    c = top - 0.34
    crown = [(c, w + 0.008), (c + 0.10, w + 0.008), (c + 0.115, w + 0.03), (c + 0.14, w + 0.03), (c + 0.19, w + 0.042), (c + 0.235, w + 0.06), (top, w + 0.06)]
    return plinth, crown


def panel_uv(z, s, z0=TX.PIER_Z0, z1=TX.PIER_Z1):
    return wuv((z - z0) * TX.WM / (z1 - z0), TX.PANEL_VC + s)


def pier_face(mb, F, w, carved, z0=TX.PIER_Z0, z1=TX.PIER_Z1):
    """The shaft of one side: plain, or framed with two sunk panels (the sheet's panel band carves them)."""
    if not carved:
        g = grain(z1 - z0, 2 * w)
        quad(mb, [F.p(-w, z0, w), F.p(w, z0, w), F.p(w, z1, w), F.p(-w, z1, w)], [g(0, 0), g(0, 2 * w), g(z1 - z0, 2 * w), g(z1 - z0, 0)], WOOD, F.n)
        return
    t = TX.PIER_OPEN_T
    (a0, a1), (b0, b1) = TX.PIER_OPEN

    def rect(sa, sb, za, zb, d=w):
        quad(mb, [F.p(sa, za, d), F.p(sb, za, d), F.p(sb, zb, d), F.p(sa, zb, d)], [panel_uv(za, sa), panel_uv(za, sb), panel_uv(zb, sb), panel_uv(zb, sa)], WOOD, F.n)

    rect(-w, -t, z0, z1)
    rect(t, w, z0, z1)
    rect(-t, t, z0, a0)
    rect(-t, t, a1, b0)
    rect(-t, t, b1, z1)
    bv, sink = 0.02, 0.022
    for (za, zb) in ((a0, a1), (b0, b1)):
        o = [(-t, za), (t, za), (t, zb), (-t, zb)]
        i = [(-t + bv, za + bv), (t - bv, za + bv), (t - bv, zb - bv), (-t + bv, zb - bv)]
        nr = [UP, -F.a, -UP, F.a]
        for k in range(4):
            k2 = (k + 1) % 4
            quad(mb, [F.p(o[k][0], o[k][1], w), F.p(o[k2][0], o[k2][1], w), F.p(i[k2][0], i[k2][1], w - sink), F.p(i[k][0], i[k][1], w - sink)],
                 [panel_uv(o[k][1], o[k][0]), panel_uv(o[k2][1], o[k2][0]), panel_uv(i[k2][1], i[k2][0]), panel_uv(i[k][1], i[k][0])], WOOD, F.n + nr[k] * 0.7)
        rect(-t + bv, t - bv, za + bv, zb - bv, w - sink)


def bracket(mb, F, sc, w, z_top, out):
    """A scroll console under the cornice."""
    hw = 0.07
    prof = [(z_top - 0.40, 0.002), (z_top - 0.33, 0.016), (z_top - 0.25, 0.020), (z_top - 0.16, 0.026), (z_top - 0.07, out * 0.8), (z_top, out)]
    Fr, Sd = wrect(TX.M_BRFRONT, 0.008), wrect(TX.M_BRSIDE, 0.008)
    zb = prof[0][0]
    for k in range(len(prof) - 1):
        (za, da), (zc, dc) = prof[k], prof[k + 1]
        va, vc = (za - zb) / 0.40, (zc - zb) / 0.40
        quad(mb, [F.p(sc - hw, za, w + da), F.p(sc + hw, za, w + da), F.p(sc + hw, zc, w + dc), F.p(sc - hw, zc, w + dc)],
             [ruv(Fr, 0.15, va), ruv(Fr, 0.85, va), ruv(Fr, 0.85, vc), ruv(Fr, 0.15, vc)], WOOD, F.n * (zc - za) + UP * (da - dc))
        for sg in (-1, 1):
            quad(mb, [F.p(sc + sg * hw, za, w), F.p(sc + sg * hw, za, w + da), F.p(sc + sg * hw, zc, w + dc), F.p(sc + sg * hw, zc, w)],
                 [ruv(Sd, 0.1, va), ruv(Sd, 0.1 + da / 0.1, va), ruv(Sd, 0.1 + dc / 0.1, vc), ruv(Sd, 0.1, vc)], WOOD, F.a * sg)
    quad(mb, [F.p(sc - hw, z_top, w), F.p(sc + hw, z_top, w), F.p(sc + hw, z_top, w + out), F.p(sc - hw, z_top, w + out)], [ruv(Fr, 0.15, 0.9), ruv(Fr, 0.85, 0.9), ruv(Fr, 0.85, 1.0), ruv(Fr, 0.15, 1.0)], WOOD, UP)


def node(name, arms):
    mb = MB(name)
    plinth, crown = pier_profiles()
    w = PIER_W
    for key, n in SIDES.items():
        F = Frame(n)
        strip(mb, F, 0, 0, plinth, PLINTH_V, TX.PLINTH_LEN, mitre=True)
        strip(mb, F, 0, 0, crown, CROWN_V, TX.CROWN_LEN, mitre=True)
        # soffit under the cornice's first step
        quad(mb, [F.p(-w, crown[0][0], w), F.p(w, crown[0][0], w), F.p(crown[0][1], crown[0][0], crown[0][1]), F.p(-crown[0][1], crown[0][0], crown[0][1])],
             [wuv(0, BACK_V[1] - 0.02), wuv(1, BACK_V[1] - 0.02), wuv(1, BACK_V[1]), wuv(0, BACK_V[1])], WOOD, -UP)
        free = key not in arms
        pier_face(mb, F, w, free)
        if free:
            for sc in (-0.34, 0.34):
                bracket(mb, F, sc, w, crown[2][0], 0.05)
            border(mb, F, -PIER_BASE - 0.12, PIER_BASE + 0.12, PIER_BASE, PIER_BASE + 0.12, 0.009, mitre=True)
    top = crown[-1][1]
    g = grain(2 * top, 2 * top)
    quad(mb, [(-top, -top, H), (top, -top, H), (top, top, H), (-top, top, H)], [g(0, 0), g(2 * top, 0), g(2 * top, 2 * top), g(0, 2 * top)], WOOD, UP)
    return mb


# ----------------------------------------------------------------------------- floors
PR_MARBLE = TX.p_rect(TX.P_MARBLE, 4)


def floor(name, variant):
    mb = MB(name)
    for i in range(2):
        for j in range(2):
            x0, y0 = -7 + 7 * i, -7 + 7 * j
            quad(mb, [(x0, y0, 0), (x0 + 7, y0, 0), (x0 + 7, y0 + 7, 0), (x0, y0 + 7, 0)], [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)], FLOOR, UP)
    if variant == "B":
        Md = TX.p_rect(TX.P_MEDAL, 3)
        disc(mb, -3.5, 3.5, 0.004, 1.2, 40, lambda x, y: ruv(Md, 0.5 + 0.5 * x, 0.5 + 0.5 * y), PROPS)
        rng = random.Random(5)
        for k, (x, y, a) in enumerate(((2.6, -2.3, 20), (3.4, -3.1, 75), (4.6, -4.4, -35), (2.2, -4.9, 130))):
            S = brect(TX.R_SHEET[k % 2], 3)
            M = Matrix.Translation((x, y, 0.004 + k * 0.0006)) @ Matrix.Rotation(math.radians(a), 4, "Z")
            mb.push(M)
            quad(mb, [(-0.19, -0.28, 0), (0.19, -0.28, 0), (0.19, 0.28, 0), (-0.19, 0.28, 0)], [(S[0], S[1]), (S[2], S[1]), (S[2], S[3]), (S[0], S[3])], BOOKS, UP)
            mb.pop()
    return mb


# ----------------------------------------------------------------------------- rim: the hall's panelled wall with moonlit windows
def rim(name):
    mb = MB(name)
    F = Frame((-1, 0, 0))
    d_wall = 0.44
    # plinth, carved dado, rail, cornice
    strip(mb, F, -3.5, 3.5, [(0.0, 0.5), (0.20, 0.5), (0.225, 0.485), (0.24, 0.47)], PLINTH_V, TX.PLINTH_LEN)
    for k in range(2):
        s0 = -3.5 + 3.5 * k
        quad(mb, [F.p(s0, 0.24, 0.47), F.p(s0 + 3.5, 0.24, 0.47), F.p(s0 + 3.5, 1.30, 0.47), F.p(s0, 1.30, 0.47)], [wuv(0, 0.02), wuv(3.5, 0.02), wuv(3.5, 1.08), wuv(0, 1.08)], WOOD, F.n)
    strip(mb, F, -3.5, 3.5, [(1.30, 0.47), (1.32, 0.495), (1.37, 0.495), (1.40, d_wall)], EDGE_V - 0.005, (0.012, 0.05, 0.012))
    crown = [(z + 1.0, d - 0.02 if d < 0.5 else d) for z, d in WALL.crown]
    crown[0] = (4.56, crown[0][1])
    strip(mb, F, -3.5, 3.5, crown, CROWN_V, TX.CROWN_LEN)
    # pilasters at the middle and at both ends, windows between them
    zb, zt = 1.40, 4.56
    for sc, hw in ((-3.5, 0.26), (0.0, 0.26), (3.5, 0.26)):
        a, b = max(-3.5, sc - hw), min(3.5, sc + hw)
        g = grain(zt - zb, b - a)
        quad(mb, [F.p(a, zb, 0.48), F.p(b, zb, 0.48), F.p(b, zt, 0.48), F.p(a, zt, 0.48)], [g(0, 0), g(0, b - a), g(zt - zb, b - a), g(zt - zb, 0)], WOOD, F.n)
        for s_, nn in ((a, -F.a), (b, F.a)):
            if abs(s_) < 3.49:
                quad(mb, [F.p(s_, zb, 0.48), F.p(s_, zb, d_wall), F.p(s_, zt, d_wall), F.p(s_, zt, 0.48)], [g(0, 0), g(0, 0.04), g(zt - zb, 0.04), g(zt - zb, 0)], WOOD, nn)
    Mo = grect(TX.G_MOON, 0.02)
    for sc in (-1.75, 1.75):
        hw, zs, z0 = 0.80, 3.35, 1.75
        nseg = 10
        arch = [(sc + hw * math.cos(math.pi * i / nseg), zs + hw * math.sin(math.pi * i / nseg)) for i in range(nseg + 1)]
        outline = [(sc + hw, z0)] + arch + [(sc - hw, z0)]
        # wall round the window
        g = grain(3.2, 0.44)
        for (a, b) in ((sc - 1.49, sc - hw), (sc + hw, sc + 1.49)):
            quad(mb, [F.p(a, zb, d_wall), F.p(b, zb, d_wall), F.p(b, zt, d_wall), F.p(a, zt, d_wall)], [g(0, 0), g(0, 0.4), g(zt - zb, 0.4), g(zt - zb, 0)], WOOD, F.n)
        quad(mb, [F.p(sc - hw, zb, d_wall), F.p(sc + hw, zb, d_wall), F.p(sc + hw, z0, d_wall), F.p(sc - hw, z0, d_wall)], [g(0, 0), g(1.6, 0), g(1.6, 0.35), g(0, 0.35)], WOOD, F.n)
        for i in range(nseg):
            (sa, za), (sb2, zb2) = arch[i], arch[i + 1]
            quad(mb, [F.p(sa, za, d_wall), F.p(sa, zt, d_wall), F.p(sb2, zt, d_wall), F.p(sb2, zb2, d_wall)], [g(sa - sc + 0.8, 0), g(sa - sc + 0.8, 0.4), g(sb2 - sc + 0.8, 0.4), g(sb2 - sc + 0.8, 0)], WOOD, F.n)
        # reveal and glass
        dg = d_wall - 0.07
        for i in range(len(outline)):
            (sa, za), (sb2, zb2) = outline[i], outline[(i + 1) % len(outline)]
            nn = -(F.a * (sa + sb2 - 2 * sc) + UP * (za + zb2 - 2 * 2.9))
            quad(mb, [F.p(sa, za, d_wall), F.p(sb2, zb2, d_wall), F.p(sb2, zb2, dg), F.p(sa, za, dg)], [g(0, 0), g(0.3, 0), g(0.3, 0.07), g(0, 0.07)], WOOD, nn)
        mb.face([F.p(s, z, dg) for s, z in outline], [ruv(Mo, (s - sc + hw) / (2 * hw), (z - z0) / (zs + hw - z0)) for s, z in outline], LAMPGLOW, n=F.n)
    # outside face and top
    g = grain(7.0, 0.43)
    quad(mb, [(0.5, -3.5, 0), (0.5, 3.5, 0), (0.5, 3.5, 5), (0.5, -3.5, 5)], [g(0, 0), g(7, 0), g(7, 0.43), g(0, 0.43)], WOOD, (1, 0, 0))
    quad(mb, [(-0.5, -3.5, 5), (0.5, -3.5, 5), (0.5, 3.5, 5), (-0.5, 3.5, 5)], [g(0, 0), g(0, 0.43), g(7, 0.43), g(7, 0)], WOOD, UP)
    return mb


def rim_corner(name):
    mb = MB(name)
    w = 0.54
    plinth, crown = pier_profiles(w=w, top=5.4, base=0.6)
    crown = [(z, min(d, 0.6)) for z, d in crown]
    for key, n in SIDES.items():
        F = Frame(n)
        strip(mb, F, 0, 0, plinth, PLINTH_V, TX.PLINTH_LEN, mitre=True)
        strip(mb, F, 0, 0, crown, CROWN_V, TX.CROWN_LEN, mitre=True)
        z0, z1 = plinth[-1][0], crown[0][0]
        quad(mb, [F.p(-w, z0, w), F.p(w, z0, w), F.p(w, z1, w), F.p(-w, z1, w)],
             [panel_uv(TX.PIER_Z0, -w), panel_uv(TX.PIER_Z0, w), panel_uv(TX.PIER_Z0 + (z1 - z0), w), panel_uv(TX.PIER_Z0 + (z1 - z0), -w)], WOOD, F.n)
        quad(mb, [F.p(-w, z1, w), F.p(w, z1, w), F.p(crown[0][1], z1, crown[0][1]), F.p(-crown[0][1], z1, crown[0][1])],
             [wuv(0, BACK_V[1] - 0.02), wuv(1, BACK_V[1] - 0.02), wuv(1, BACK_V[1]), wuv(0, BACK_V[1])], WOOD, -UP)
    g = grain(1.2, 0.4)
    quad(mb, [(-0.6, -0.6, 5.4), (0.6, -0.6, 5.4), (0.6, 0.6, 5.4), (-0.6, 0.6, 5.4)], [g(0, 0), g(1.2, 0), g(1.2, 0.4), g(0, 0.4)], WOOD, UP)
    return mb


# ----------------------------------------------------------------------------- pieces
PIECES = []


def piece(name, budget, size=None, tol=0.01):
    def deco(fn):
        PIECES.append((name, fn, budget, size, tol))
        return fn
    return deco


piece("WallA", 7000)(lambda n: wall(n, "A", 11))
piece("WallB", 7000)(lambda n: wall(n, "B", 12))
piece("WallC", 7000)(lambda n: wall(n, "C", 13))
piece("NodeEnd", 1500)(lambda n: node(n, ("-Y",)))
piece("NodeStraight", 1500)(lambda n: node(n, ("-Y", "+Y")))
piece("NodeCorner", 1500)(lambda n: node(n, ("-Y", "+X")))
piece("NodeTee", 1500)(lambda n: node(n, ("-Y", "+Y", "+X")))
piece("NodeCross", 1500)(lambda n: node(n, tuple(SIDES)))
piece("FloorA", 3000)(lambda n: floor(n, "A"))
piece("FloorB", 3000)(lambda n: floor(n, "B"))
piece("Rim", 1500)(rim)
piece("RimCorner", 400)(rim_corner)

# ----------------------------------------------------------------------------- loose books
def cover_uv(sp):
    pal = book_palette(sp)
    if pal in TX.COVER_COLOUR:
        return brect(TX.R_COVER[TX.COVER_COLOUR.index(pal)], 3)
    return brect(TX.R_SWATCH[pal], 4)


def book_box(mb, L, W, T, sp, bottom=False):
    """A closed book lying at the origin: x 0..L along its back, y 0..W (the back at y = 0), z 0..T."""
    R = spine_uv(sp)
    quad(mb, [(0, 0, 0), (L, 0, 0), (L, 0, T), (0, 0, T)], [(R[0], R[1]), (R[0], R[3]), (R[2], R[3]), (R[2], R[1])], BOOKS, (0, -1, 0))
    Cv = cover_uv(sp)
    quad(mb, [(0, 0, T), (L, 0, T), (L, W, T), (0, W, T)], [(Cv[0], Cv[1]), (Cv[0], Cv[3]), (Cv[2], Cv[3]), (Cv[2], Cv[1])], BOOKS, UP)
    if bottom:
        quad(mb, [(0, 0, 0), (L, 0, 0), (L, W, 0), (0, W, 0)], [(Cv[0], Cv[1]), (Cv[0], Cv[3]), (Cv[2], Cv[3]), (Cv[2], Cv[1])], BOOKS, -UP)
    Pg = brect(TX.R_PAGES[0], 2)
    vf = Pg[1] + (Pg[3] - Pg[1]) * 0.32
    quad(mb, [(0, W, 0), (L, W, 0), (L, W, T), (0, W, T)], [(Pg[0], Pg[1]), (Pg[0], vf), (Pg[2], vf), (Pg[2], Pg[1])], BOOKS, (0, 1, 0))
    for x, n in ((0, (-1, 0, 0)), (L, (1, 0, 0))):
        quad(mb, [(x, 0.012, 0), (x, W, 0), (x, W, T), (x, 0.012, T)], [(Pg[0], Pg[1]), (Pg[0], vf), (Pg[2], vf), (Pg[2], Pg[1])], BOOKS, n)


def open_book(mb, L, W, sp, lift=0.0):
    """An open book at the origin: gutter along y (0..L), pages out to x = -W and W."""
    Sp = brect(TX.R_SPREAD, 3)
    Sw = brect(TX.R_SWATCH[book_palette(sp)], 4)
    quad(mb, [(-W - 0.015, -0.012, 0.016), (W + 0.015, -0.012, 0.016), (W + 0.015, L + 0.012, 0.016), (-W - 0.015, L + 0.012, 0.016)], [(Sw[0], Sw[1]), (Sw[2], Sw[1]), (Sw[2], Sw[3]), (Sw[0], Sw[3])], BOOKS, UP)
    for a, b in ((-W - 0.015, W + 0.015),):
        for y, n in ((-0.012, (0, -1, 0)), (L + 0.012, (0, 1, 0))):
            quad(mb, [(a, y, 0), (b, y, 0), (b, y, 0.016), (a, y, 0.016)], [(Sw[0], Sw[1]), (Sw[2], Sw[1]), (Sw[2], Sw[3]), (Sw[0], Sw[3])], BOOKS, n)
    for x, n in ((-W - 0.015, (-1, 0, 0)), (W + 0.015, (1, 0, 0))):
        quad(mb, [(x, -0.012, 0), (x, L + 0.012, 0), (x, L + 0.012, 0.016), (x, -0.012, 0.016)], [(Sw[0], Sw[1]), (Sw[2], Sw[1]), (Sw[2], Sw[3]), (Sw[0], Sw[3])], BOOKS, n)
    xs = [-W, -W * 0.12, 0.0, W * 0.12, W]
    zs = [0.034, 0.056 + lift, 0.040 + lift * 0.5, 0.056 + lift, 0.034]
    for k in range(4):
        ua, ub = (xs[k] + W) / (2 * W), (xs[k + 1] + W) / (2 * W)
        quad(mb, [(xs[k], 0, zs[k]), (xs[k + 1], 0, zs[k + 1]), (xs[k + 1], L, zs[k + 1]), (xs[k], L, zs[k])],
             [ruv(Sp, ua, 0), ruv(Sp, ub, 0), ruv(Sp, ub, 1), ruv(Sp, ua, 1)], BOOKS, UP)
    Pg = brect(TX.R_PAGES[0], 2)
    vf = Pg[1] + (Pg[3] - Pg[1]) * 0.3
    for x, n in ((-W, (-1, 0, 0)), (W, (1, 0, 0))):
        quad(mb, [(x, 0, 0.016), (x, L, 0.016), (x, L, 0.034), (x, 0, 0.034)], [(Pg[0], Pg[1]), (Pg[0], vf), (Pg[2], vf), (Pg[2], Pg[1])], BOOKS, n)
    for y, n in ((0, (0, -1, 0)), (L, (0, 1, 0))):
        mb.face([(xs[0], y, 0.016), (xs[4], y, 0.016), (xs[4], y, zs[4]), (xs[3], y, zs[3]), (xs[2], y, zs[2]), (xs[1], y, zs[1]), (xs[0], y, zs[0])],
                [(Pg[0], Pg[1]), (Pg[2], Pg[1]), (Pg[2], vf), (Pg[2], vf), (Pg[0], vf), (Pg[0], vf), (Pg[0], vf)], BOOKS, n=n)


def place(x, y, z, rot_z=0.0, tilt=None):
    M = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(rot_z), 4, "Z")
    if tilt:
        M = M @ Matrix.Rotation(math.radians(tilt[1]), 4, tilt[0])
    return M


def sheet_quad(mb, x, y, z, rot, k, w=0.38, h=0.56):
    S = brect(TX.R_SHEET[k % 2], 3) if k % 3 else brect(TX.R_PAPER_PLAIN, 3)
    mb.push(place(x, y, z, rot))
    quad(mb, [(-w / 2, -h / 2, 0), (w / 2, -h / 2, 0), (w / 2, h / 2, 0), (-w / 2, h / 2, 0)], [(S[0], S[1]), (S[2], S[1]), (S[2], S[3]), (S[0], S[3])], BOOKS, UP)
    mb.pop()


# ----------------------------------------------------------------------------- smashed wall
def wall_broken(name):
    mb = MB(name)
    rng = np.random.default_rng(404)
    Raw = wrect(TX.M_RAW, 0.01)

    def raw_uv(a, b):
        return ruv(Raw, (a * 0.9) % 1.0, min(max(b, 0.0), 1.0))

    # torn stubs at both ends: the plinth, the end upright split into staves, shelf boards snapped off
    for sy in (-1, 1):
        mb.push(Matrix.Scale(sy, 4, (0, 1, 0)))
        ye = 3.0
        for nx in (1, -1):
            F = Frame((nx, 0, 0))
            yb = 2.74
            strip(mb, F, yb * nx if nx > 0 else -ye, ye * nx if nx > 0 else -yb, WALL.plinth, PLINTH_V, TX.PLINTH_LEN)
        g = grain(1.0, 0.3)
        quad(mb, [(-0.46, 2.74, 0.24), (0.46, 2.74, 0.24), (0.46, 3.0, 0.24), (-0.46, 3.0, 0.24)], [g(0, 0), g(0.92, 0), g(0.92, 0.26), g(0, 0.26)], WOOD, UP)
        quad(mb, [(-0.5, 2.74, 0), (0.5, 2.74, 0), (0.5, 2.74, 0.2), (-0.5, 2.74, 0.2)], [raw_uv(0, 0), raw_uv(1, 0), raw_uv(1, 0.5), raw_uv(0, 0.5)], WOOD, (0, -1, 0))
        n_st = 8
        tops = [rng.uniform(1.4, 3.95) for _ in range(n_st)]
        tops[0] = max(tops[0], 3.3)
        tops[-1] = max(tops[-1], 3.2)
        for k in range(n_st):
            x0, x1 = -0.46 + 0.92 * k / n_st, -0.46 + 0.92 * (k + 1) / n_st
            y0 = 2.94 - (0.03 if k in (0, n_st - 1) else rng.uniform(0.0, 0.02))
            za, zb = tops[k], tops[k] - rng.uniform(-0.25, 0.25)
            zb = min(3.98, max(0.6, zb))
            g = grain(4.0, 0.12)
            quad(mb, [(x0, y0, 0.24), (x1, y0, 0.24), (x1, y0, zb), (x0, y0, za)], [g(0, 0), g(0, 0.115), g(zb, 0.115), g(za, 0)], WOOD, (0, -1, 0))
            mb.face([(x0, y0, za), (x1, y0, zb), (x1, 3.0, zb), (x0, 3.0, za)], [raw_uv(0.1, 0.1), raw_uv(0.3, 0.1), raw_uv(0.3, 0.5), raw_uv(0.1, 0.5)], WOOD, n=UP)
            for x, nn, zz in ((x0, (-1, 0, 0), za), (x1, (1, 0, 0), zb)):
                quad(mb, [(x, y0, 0.24), (x, 3.0, 0.24), (x, 3.0, zz), (x, y0, zz)], [g(0, 0), g(0, 0.06), g(zz, 0.06), g(zz, 0)], WOOD, nn)
        # snapped shelf boards on both faces
        for (zb0, zb1) in [(BAYS[i][1], BAYS[i + 1][0]) for i in range(4)]:
            for nx in (1, -1):
                if rng.random() < 0.2:
                    continue
                xa, xb = (0.10, 0.45) if nx > 0 else (-0.45, -0.10)
                ya, yb2 = 2.94 - rng.uniform(0.12, 0.22), 2.94 - rng.uniform(0.04, 0.2)
                g = grain(0.4, 0.3)
                pts_t = [(xa, 2.94, zb1), (xb, 2.94, zb1), (xb, yb2, zb1), ((xa + xb) / 2, min(ya, yb2) - 0.02, zb1), (xa, ya, zb1)]
                mb.face(pts_t, [g(p[0] - xa, 2.94 - p[1]) for p in pts_t], WOOD, n=UP)
                front_x = xb if nx > 0 else xa
                quad(mb, [(front_x, 2.94, zb0), (front_x, yb2 if nx > 0 else ya, zb0), (front_x, yb2 if nx > 0 else ya, zb1), (front_x, 2.94, zb1)],
                     [wuv(0.2, EDGE_V), wuv(0.4, EDGE_V), wuv(0.4, EDGE_V + 0.05), wuv(0.2, EDGE_V + 0.05)], WOOD, (nx, 0, 0))
                for (p, q) in ((pts_t[2], pts_t[3]), (pts_t[3], pts_t[4])):
                    quad(mb, [(p[0], p[1], zb0), (q[0], q[1], zb0), (q[0], q[1], zb1), (p[0], p[1], zb1)], [raw_uv(0, 0.2), raw_uv(0.3, 0.2), raw_uv(0.3, 0.35), raw_uv(0, 0.35)], WOOD, (0, -1, 0))
        mb.pop()

    # rubble, at most 0.15 m high: shelf boards, books, splinters, loose leaves
    placed = []

    def free(x, y, r):
        return all((x - px) ** 2 + (y - py) ** 2 > (r + pr) ** 2 * 0.6 for px, py, pr in placed)

    for k in range(7):
        L, W, T = rng.uniform(0.9, 1.4), 0.34, 0.06
        x, y = rng.normal(0, 0.75), rng.uniform(-2.0, 2.0)
        r = L / 2
        x = min(max(x, -1.95 + r), 1.95 - r)
        rot = rng.uniform(0, 180)
        mb.push(place(x, y, 0, rot) @ Matrix.Translation((-L / 2, -W / 2, 0)))
        g = grain(L, W)
        jag = [(L, 0), (L - rng.uniform(0.05, 0.2), W * 0.3), (L + 0.02, W * 0.55), (L - rng.uniform(0.05, 0.25), W)]
        top = [(0, 0, T), (jag[0][0], 0, T)] + [(jx, jy, T) for jx, jy in jag[1:]] + [(0, W, T)]
        mb.face(top, [g(p[0], p[1]) for p in top], WOOD, n=UP)
        quad(mb, [(0, 0, 0), (L, 0, 0), (L, 0, T), (0, 0, T)], [wuv(0.2, EDGE_V), wuv(0.2 + L, EDGE_V), wuv(0.2 + L, EDGE_V + 0.05), wuv(0.2, EDGE_V + 0.05)], WOOD, (0, -1, 0))
        quad(mb, [(0, W, 0), (jag[3][0], W, 0), (jag[3][0], W, T), (0, W, T)], [g(0, 0), g(L, 0), g(L, T), g(0, T)], WOOD, (0, 1, 0))
        quad(mb, [(0, 0, 0), (0, W, 0), (0, W, T), (0, 0, T)], [g(0, 0), g(W, 0), g(W, T), g(0, T)], WOOD, (-1, 0, 0))
        for i in range(3):
            (ax, ay), (bx, by) = jag[i], jag[i + 1]
            quad(mb, [(ax, ay, 0), (bx, by, 0), (bx, by, T), (ax, ay, T)], [raw_uv(0, 0.2), raw_uv(0.3, 0.2), raw_uv(0.3, 0.35), raw_uv(0, 0.35)], WOOD, (1, 0, 0))
        mb.pop()
        placed.append((x, y, 0.2))
    books = []
    tries = 0
    while len(books) < 58 and tries < 4000:
        tries += 1
        L, W, T = rng.uniform(0.40, 0.56), rng.uniform(0.27, 0.35), rng.uniform(0.05, 0.115)
        r = math.hypot(L, W) / 2
        x, y = rng.normal(0, 0.8), rng.uniform(-2.5, 2.5)
        if abs(x) > 1.97 - r or abs(y) > 2.62 - r or not free(x, y, r):
            continue
        rot = rng.uniform(0, 360)
        placed.append((x, y, r))
        books.append((x, y, rot, L, W, T))
        sp = int(rng.integers(0, 128))
        if rng.random() < 0.14:
            mb.push(place(x, y, 0.0, rot) @ Matrix.Translation((0, -L / 2, 0)))
            open_book(mb, L, W * 0.95, sp)
            mb.pop()
            continue
        mb.push(place(x, y, 0.0, rot) @ Matrix.Translation((-L / 2, -W / 2, 0)))
        book_box(mb, L, W, T, sp)
        mb.pop()
        if rng.random() < 0.3 and T < 0.085:
            L2, W2, T2 = L * rng.uniform(0.8, 0.95), W * rng.uniform(0.8, 0.95), min(0.148 - T, rng.uniform(0.04, 0.07))
            mb.push(place(x + rng.uniform(-0.05, 0.05), y + rng.uniform(-0.05, 0.05), T, rot + rng.uniform(-50, 50)) @ Matrix.Translation((-L2 / 2, -W2 / 2, 0)))
            book_box(mb, L2, W2, T2, int(rng.integers(0, 128)))
            mb.pop()
    for k in range(26):
        x, y = rng.normal(0, 0.9), rng.uniform(-2.5, 2.5)
        x = min(max(x, -1.6), 1.6)
        sheet_quad(mb, x, y, 0.003 + k * 0.0005, rng.uniform(0, 360), k)
    for k in range(22):
        x, y = rng.normal(0, 0.8), rng.uniform(-2.55, 2.55)
        x = min(max(x, -1.6), 1.6)
        L, W = rng.uniform(0.25, 0.7), rng.uniform(0.02, 0.06)
        mb.push(place(x, y, 0.02 + k * 0.0004, rng.uniform(0, 360), ("X", rng.uniform(-8, 8))))
        mb.face([(-L / 2, -W / 2, 0), (L / 2, -W * 0.1, 0), (L / 2 - 0.03, W / 2, 0), (-L / 2 + 0.05, W / 2, 0)], [raw_uv(0, 0.1), raw_uv(L, 0.1), raw_uv(L, 0.1 + W * 2), raw_uv(0, 0.1 + W * 2)], WOOD, n=UP)
        mb.pop()
    return mb


# ----------------------------------------------------------------------------- exit
def exit_floor(name):
    mb = MB(name)
    half, zt, zi = 3.15, 0.06, 0.052
    f0, f1 = 3.03, 2.72
    Bd, In = wrect(TX.M_BORDER, 0.004), wrect(TX.M_INLAY, 0.004)
    for key, n in SIDES.items():
        F = Frame(n)
        # outer bevel, then the marquetry band in 1 m lengths
        quad(mb, [F.p(-half, 0, half), F.p(half, 0, half), F.p(f0, zt, f0), F.p(-f0, zt, f0)], [(Bd[0], Bd[3]), (Bd[2], Bd[3]), (Bd[2], Bd[1]), (Bd[0], Bd[1])], WOOD, F.n + UP)
        nseg = 6
        for k in range(nseg):
            a, b = -f0 + 2 * f0 * k / nseg, -f0 + 2 * f0 * (k + 1) / nseg
            ai = max(a, -f1) if k == 0 else a
            bi = min(b, f1) if k == nseg - 1 else b
            quad(mb, [F.p(ai, zt, f1), F.p(bi, zt, f1), F.p(b, zt, f0), F.p(a, zt, f0)],
                 [ruv(In, (ai - a) / (b - a), 1), ruv(In, (bi - a) / (b - a), 1), ruv(In, 1, 0), ruv(In, 0, 0)], WOOD, UP)
    seg = 48
    r_ring, r_glow = 2.62, 2.42
    # walnut between the round brass and the square band
    for i in range(seg):
        a, b = 2 * math.pi * i / seg, 2 * math.pi * (i + 1) / seg

        def sq(t):
            c, s = math.cos(t), math.sin(t)
            k = f1 / max(abs(c), abs(s))
            return (c * k, s * k, zt)
        pa, pb = sq(a), sq(b)
        ca, cb = (math.cos(a) * r_ring, math.sin(a) * r_ring, zt), (math.cos(b) * r_ring, math.sin(b) * r_ring, zt)
        uvf = lambda p: wuv(p[0] + 3.5, TX.R_GRAIN[0] + 0.02 + (abs(p[1]) % 0.41))
        mb.face([ca, pa, pb, cb], [uvf(ca), uvf(pa), uvf(pb), uvf(cb)], WOOD, n=UP)
    disc(mb, 0, 0, zt, r_ring, seg, lambda x, y: bruv(TX.BR_POLISHED, 0.5 + 0.48 * x, 0.5 + 0.48 * y), BRASS, r_in=r_glow, z_in=zi)
    G = TX.E_FLOOR
    disc(mb, 0, 0, zi, r_glow, seg, lambda x, y: ruv(G, 0.5 + 0.485 * x, 0.5 + 0.485 * y), EXITGLOW)
    return mb, ("c", "c", "lo")


def brass_lathe(mb, prof, seg, cx=0.0, cy=0.0, sw=TX.BR_POLISHED, mat=BRASS, uv=None):
    total = sum(math.hypot(prof[k + 1][0] - prof[k][0], prof[k + 1][1] - prof[k][1]) for k in range(len(prof) - 1)) or 1.0
    if uv is None:
        uv = lambda k, t, arc: bruv(sw, t, arc / total)
    lathe(mb, prof, seg, uv, mat, cx=cx, cy=cy)


def exit_beacon(name):
    mb = MB(name)
    cy = 0.2
    # foot
    for (hw, z0, z1) in ((0.2, 0.0, 0.09), (0.15, 0.09, 0.17)):
        box(mb, (-hw, cy - hw, z0), (hw, cy + hw, z1), lambda key, a, b: bruv(TX.BR_AGED, 0.1 + a, 0.1 + b), BRASS, skip="z")
    col = [(0.11, 0.17), (0.12, 0.23), (0.075, 0.29), (0.06, 0.40), (0.052, 1.20), (0.072, 1.25), (0.072, 1.31), (0.05, 1.37), (0.043, 2.48), (0.066, 2.54),
           (0.066, 2.62), (0.04, 2.68), (0.034, 3.06), (0.052, 3.11), (0.03, 3.20), (0.03, 3.30), (0.056, 3.38), (0.06, 3.45), (0.03, 3.54), (0.0, 3.60)]
    brass_lathe(mb, col, 10, cy=cy)
    Sh = TX.E_SHADE
    for sg in (-1, 1):
        path = [(0, cy, 2.58), (sg * 0.12, cy, 2.54), (sg * 0.26, cy, 2.60), (sg * 0.36, cy, 2.76), (sg * 0.36, cy, 2.93)]
        brass_tube(mb, path, 0.02, 6)
        brass_lathe(mb, [(0.03, 2.90), (0.06, 2.93), (0.05, 2.96)], 8, cx=sg * 0.36, cy=cy)
        shade = [(0.05, 2.95), (0.10, 3.00), (0.135, 3.10), (0.14, 3.20), (0.115, 3.31), (0.06, 3.38)]
        lathe(mb, shade, 10, lambda k, t, arc: (Sh[0] + 0.03 + 0.14 * t, 0.15 + 0.7 * (shade[k][1] - 2.95) / 0.43), EXITGLOW, cx=sg * 0.36, cy=cy)
        brass_lathe(mb, [(0.06, 3.38), (0.035, 3.42), (0.012, 3.44), (0.0, 3.47)], 8, cx=sg * 0.36, cy=cy)
    return mb, ("c", "lo", "lo")


# ----------------------------------------------------------------------------- pivot bookcase and its floor mark
def glow_bar(mb, F, s0, s1, z0, z1, d, G=None, frame=0.022, proud=0.006):
    """A lit strip in a brass channel (the brass comes from the wood sheet)."""
    G = G or grect(TX.G_BULB, 0.06)
    Br = wrect(TX.M_BRASS, 0.01)
    quad(mb, [F.p(s0, z0, d), F.p(s1, z0, d), F.p(s1, z1, d), F.p(s0, z1, d)], [(G[0], G[1]), (G[2], G[1]), (G[2], G[3]), (G[0], G[3])], LAMPGLOW, F.n)
    for (a, b, c, e) in ((s0 - frame, s1 + frame, z0 - frame, z0), (s0 - frame, s1 + frame, z1, z1 + frame), (s0 - frame, s0, z0, z1), (s1, s1 + frame, z0, z1)):
        quad(mb, [F.p(a, c, d + proud), F.p(b, c, d + proud), F.p(b, e, d + proud), F.p(a, e, d + proud)], [ruv(Br, 0, 0), ruv(Br, 1, 0), ruv(Br, 1, 1), ruv(Br, 0, 1)], WOOD, F.n)


def pivot(name):
    mb = MB(name)
    C = SLAB
    rng = np.random.default_rng(71)
    std = [("books", r, r) for r in range(5)]
    # +Y: an ordinary run of shelves
    case_face(mb, Frame((0, 1, 0)), C, -2.95, 2.95, (-1.475, 0.0, 1.475), lambda j: std, rng, ends=(0.08, 0.08), skirt=False, books=dict(thick=(0.05, 0.12)))
    # -Y: the push side
    F = Frame((0, -1, 0))
    strip(mb, F, -2.95, 2.95, C.plinth, PLINTH_V, TX.PLINTH_LEN)
    strip(mb, F, -2.95, 2.95, C.crown, CROWN_V, TX.CROWN_LEN)
    z0, z1 = 0.24, C.crown_z
    d = C.stile
    Br = wrect(TX.M_BRASS, 0.01)
    for (a, b) in ((-2.95, -1.0), (-1.0, 1.0), (1.0, 2.95)):
        panel_door(mb, F, a, b, z0, z1, d, fw=0.13, sink=0.02)
        dp = d - 0.02 + 0.004
        # kick plate
        quad(mb, [F.p(a + 0.2, 0.42, dp), F.p(b - 0.2, 0.42, dp), F.p(b - 0.2, 0.92, dp), F.p(a + 0.2, 0.92, dp)], [ruv(Br, 0, 0), ruv(Br, 1, 0), ruv(Br, 1, 1), ruv(Br, 0, 1)], WOOD, F.n)
        # chevrons climbing the door
        sc, hw = (a + b) / 2, (b - a) / 2 - 0.34
        for k in range(3):
            zc = 1.55 + k * 0.52
            th, rise = 0.15, 0.30
            for sg in (-1, 1):
                quad(mb, [F.p(sc + sg * hw, zc, dp), F.p(sc, zc + rise, dp), F.p(sc, zc + rise + th, dp), F.p(sc + sg * hw, zc + th, dp)],
                     [ruv(Br, 0, 0.1), ruv(Br, 1, 0.1), ruv(Br, 1, 0.9), ruv(Br, 0, 0.9)], WOOD, F.n)
    # lamp strips: one at bumper height, one under the cornice
    glow_bar(mb, F, -2.45, 2.45, 1.10, 1.18, d + 0.008)
    glow_bar(mb, F, -2.45, 2.45, z1 - 0.115, z1 - 0.06, d + 0.008)
    # ends and top
    prof = C.plinth + C.crown
    for sx in (-1, 1):
        x = sx * 2.95
        outline = [(-dd, z) for z, dd in prof] + [(dd, z) for z, dd in reversed(prof)]
        g = grain(3.9, 0.42)
        mb.face([(x, y, z) for y, z in outline], [g(z, (y + 0.25) * 0.8) for y, z in outline], WOOD, n=(sx, 0, 0))
    g = grain(5.9, 0.42)
    quad(mb, [(-2.95, -0.25, C.top), (2.95, -0.25, C.top), (2.95, 0.25, C.top), (-2.95, 0.25, C.top)], [g(0, 0), g(5.9, 0), g(5.9, 0.4), g(0, 0.4)], WOOD, UP)
    return mb, ("c", "c", "lo")


def slab_poly(mb, pts, z, sw, mat=BRASS, bev=0.012):
    """A flat brass inlay: its top at z and a chamfer down to the floor."""
    cx = sum(p[0] for p in pts) / len(pts)
    cy = sum(p[1] for p in pts) / len(pts)
    xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    w, h = (max(xs) - min(xs)) or 1.0, (max(ys) - min(ys)) or 1.0
    uvf = lambda p: bruv(sw, (p[0] - min(xs)) / w, (p[1] - min(ys)) / h)
    mb.face([(p[0], p[1], z) for p in pts], [uvf(p) for p in pts], mat, n=UP)
    n = len(pts)
    for i in range(n):
        a, b = pts[i], pts[(i + 1) % n]
        ex, ey = b[0] - a[0], b[1] - a[1]
        L = math.hypot(ex, ey) or 1.0
        nx, ny = ey / L, -ex / L
        if (a[0] + b[0] - 2 * cx) * nx + (a[1] + b[1] - 2 * cy) * ny < 0:
            nx, ny = -nx, -ny
        mb.face([(a[0], a[1], z), (b[0], b[1], z), (b[0], b[1], 0.0), (a[0], a[1], 0.0)], [uvf(a), uvf(b), uvf(b), uvf(a)], mat, n=(nx, ny, 0.3))


def pivot_mark(name):
    mb = MB(name)
    hx, hy, z = 2.3, 1.3, 0.02
    fw = 0.07
    for (a, b, c, e) in ((-hx, hx, -hy, -hy + fw), (-hx, hx, hy - fw, hy), (-hx, -hx + fw, -hy + fw, hy - fw), (hx - fw, hx, -hy + fw, hy - fw)):
        slab_poly(mb, [(a, c), (b, c), (b, e), (a, e)], z, TX.BR_STUD if (b - a) > 1 else TX.BR_POLISHED)
    hw, th, rise = 1.75, 0.26, 0.52
    for k in range(3):
        yc = -1.0 + k * 0.62
        for sg in (-1, 1):
            slab_poly(mb, [(sg * hw, yc), (0, yc + rise), (0, yc + rise + th), (sg * hw, yc + th)], z, TX.BR_POLISHED)
    return mb, ("c", "c", "lo")


# ----------------------------------------------------------------------------- ladder
def beam(mb, p0, p1, wx, wd, mat=WOOD):
    """A straight timber between two points, wx wide along X and wd deep across its run."""
    p0, p1 = Vector(p0), Vector(p1)
    t = (p1 - p0).normalized()
    ax = Vector((1, 0, 0))
    dd = t.cross(ax).normalized()
    L = (p1 - p0).length
    g = [grain(L, max(wx, wd)) for _ in range(4)]
    cs = [(-wx / 2, -wd / 2), (wx / 2, -wd / 2), (wx / 2, wd / 2), (-wx / 2, wd / 2)]
    for k in range(4):
        (a0, b0), (a1, b1) = cs[k], cs[(k + 1) % 4]
        q = [p0 + ax * a0 + dd * b0, p0 + ax * a1 + dd * b1, p1 + ax * a1 + dd * b1, p1 + ax * a0 + dd * b0]
        nn = ax * (a0 + a1) + dd * (b0 + b1)
        w = math.hypot(a1 - a0, b1 - b0)
        quad(mb, q, [g[k](0, 0), g[k](0, w), g[k](L, w), g[k](L, 0)], mat, nn)
    for p, sgn in ((p0, -1), (p1, 1)):
        q = [p + ax * a + dd * b for a, b in cs]
        quad(mb, q, [g[0](0, 0), g[0](wx, 0), g[0](wx, wd), g[0](0, wd)], mat, t * sgn)


def wheel(mb, cx, cy, cz, r, hw, seg=10, sw=TX.BR_IRON):
    mb.push(Matrix.Translation((cx, cy, cz)) @ Matrix.Rotation(math.pi / 2, 4, "Y"))
    brass_lathe(mb, [(0.0, -hw), (r * 0.8, -hw), (r, -hw * 0.6), (r, hw * 0.6), (r * 0.8, hw), (0.0, hw)], seg, sw=sw)
    mb.pop()


def ladder(name):
    mb = MB(name)
    yb, yt, zt = 0.19, -0.21, 3.70
    xb, xt = 0.50, 0.37

    def rail_pt(sg, z):
        k = (z - 0.10) / (zt - 0.10)
        return Vector((sg * (xb + (xt - xb) * k), yb + (yt - yb) * k, z))

    for sg in (-1, 1):
        beam(mb, rail_pt(sg, 0.10), rail_pt(sg, zt), 0.055, 0.11)
        # hook over the rail, with a roller
        top = rail_pt(sg, 3.64)
        brass_tube(mb, [top + Vector((0, 0.02, 0.0)), top + Vector((0, -0.02, 0.05)), Vector((top.x, -0.262, 3.66)), Vector((top.x, -0.262, 3.56))], 0.013, 5)
        wheel(mb, top.x, -0.245, 3.585, 0.028, 0.025, 8, TX.BR_AGED)
        # castor
        foot = rail_pt(sg, 0.10)
        box(mb, (foot.x - 0.04 + sg * 0.03, 0.14, 0.05), (foot.x + 0.04 + sg * 0.03, 0.26, 0.15), lambda key, a, b: bruv(TX.BR_AGED, 0.2 + a, 0.2 + b), BRASS, skip="z")
        wheel(mb, sg * 0.565, 0.212, 0.063, 0.063, 0.035)
    n = 10
    for k in range(n):
        z = 0.40 + k * 0.325
        a, b = rail_pt(-1, z), rail_pt(1, z)
        wood_box(mb, (a.x, a.y - 0.085, z - 0.02), (b.x, a.y + 0.085, z + 0.02), axis=0, skip="xX")
    for z in (0.24, 3.52):
        a, b = rail_pt(-1, z), rail_pt(1, z)
        brass_tube(mb, [a + Vector((0, -0.07, 0)), b + Vector((0, -0.07, 0))], 0.012, 5)
    return mb, ("c", "c", "lo")


# ----------------------------------------------------------------------------- banker's lamps
def banker_shade(mb, cx, cy, cz, half, r, seg=10, a0=-28.0, a1=208.0):
    """The long green glass shade, its axis along X; lit from inside."""
    G, Bu = grect(TX.G_SHADE, 0.04), grect(TX.G_BULB, 0.06)
    pts = []
    for i in range(seg + 1):
        a = math.radians(a0 + (a1 - a0) * i / seg)
        pts.append((cy + r * math.cos(a), cz + r * math.sin(a)))
    ends = (-half, -half * 0.86, half * 0.86, half)
    scale = (0.82, 1.0, 1.0, 0.82)

    def P(i, e):
        y, z = pts[i]
        k = scale[e]
        return (cx + ends[e], cy + (y - cy) * k, cz + (z - cz) * k - (0.0 if k == 1.0 else r * 0.02))

    for e in range(3):
        for i in range(seg):
            va, vb = i / seg, (i + 1) / seg
            ua, ub = (ends[e] + half) / (2 * half), (ends[e + 1] + half) / (2 * half)
            am = math.radians(a0 + (a1 - a0) * (i + 0.5) / seg)
            nn = Vector((0, math.cos(am), math.sin(am)))
            q = [P(i, e), P(i, e + 1), P(i + 1, e + 1), P(i + 1, e)]
            mb.face(q, [ruv(G, ua, va), ruv(G, ub, va), ruv(G, ub, vb), ruv(G, ua, vb)], LAMPGLOW, n=nn)
            mb.face(q, [ruv(Bu, ua, va), ruv(Bu, ub, va), ruv(Bu, ub, vb), ruv(Bu, ua, vb)], LAMPGLOW, n=-nn)
    for e, sx in ((0, -1), (3, 1)):
        poly = [P(i, e) for i in range(seg + 1)]
        mb.face(poly, [ruv(G, 0.5 + 0.4 * sx, 0.1 + 0.25 * i / seg) for i in range(seg + 1)], LAMPGLOW, n=(sx, 0, 0))
    # the bulb
    tube(mb, [(cx - half * 0.7, cy, cz - r * 0.05), (cx + half * 0.7, cy, cz - r * 0.05)], r * 0.22, 6, lambda i, j: ruv(Bu, 0.3 + 0.4 * i, 0.4 + 0.2 * (j % 2)), LAMPGLOW)


def lamp(name):
    mb = MB(name)
    yb = -0.275
    box(mb, (-0.10, yb, 0.0), (0.10, yb + 0.022, 0.46), lambda key, a, b: bruv(TX.BR_POLISHED, 0.1 + a, 0.1 + b), BRASS, skip="y")
    # boss and gooseneck
    mb.push(Matrix.Translation((0, yb + 0.022, 0.25)) @ Matrix.Rotation(-math.pi / 2, 4, "X"))
    brass_lathe(mb, [(0.07, 0.0), (0.06, 0.03), (0.03, 0.05), (0.0, 0.055)], 8)
    mb.pop()
    brass_tube(mb, [(0, yb + 0.05, 0.25), (0, -0.16, 0.19), (0, -0.04, 0.24), (0, 0.04, 0.38), (0, 0.045, 0.56), (0, 0.045, 0.70)], [0.022, 0.02, 0.018, 0.018, 0.018, 0.016], 6)
    cy, cz, r = 0.055, 0.50, 0.212
    banker_shade(mb, 0.0, cy, cz, 0.45, r)
    # brass spine and finials along the top of the shade
    brass_tube(mb, [(-0.34, cy, cz + r + 0.004), (0.34, cy, cz + r + 0.004)], 0.014, 5)
    for sx in (-0.34, 0.0, 0.34):
        brass_lathe(mb, [(0.022, cz + r - 0.004), (0.026, cz + r + 0.012), (0.012, cz + r + 0.026), (0.0, 0.75)], 6, cx=sx, cy=cy)
    return mb, ("c", "c", "lo")


# ----------------------------------------------------------------------------- reading desk
def wbrass_lathe(mb, prof, seg, cx=0.0, cy=0.0):
    Br = wrect(TX.M_BRASS, 0.01)
    total = sum(math.hypot(prof[k + 1][0] - prof[k][0], prof[k + 1][1] - prof[k][1]) for k in range(len(prof) - 1)) or 1.0
    lathe(mb, prof, seg, lambda k, t, arc: ruv(Br, t, arc / total), WOOD, cx=cx, cy=cy)


def desk(name):
    mb = MB(name)
    rng = np.random.default_rng(31)
    zt = 0.96
    F = Frame((0, 1, 0))
    for sx in (-1, 1):
        x0, x1 = (0.50, 1.42) if sx > 0 else (-1.42, -0.50)
        wood_box(mb, (x0 - 0.03, -0.55, 0.0), (x1 + 0.03, 0.55, 0.10), axis=0, skip="z")
        wood_box(mb, (x0, -0.52, 0.10), (x1, 0.52, zt - 0.06), axis=2, skip="zZY")
        # drawer fronts
        s0, s1 = -x1, -x0
        for (za, zb) in ((0.12, 0.38), (0.40, 0.64), (0.66, zt - 0.08)):
            panel_door(mb, F, s0 + 0.01, s1 - 0.01, za, zb, 0.52, fw=0.04, sink=0.012)
            knob(mb, F, (s0 + s1) / 2, (za + zb) / 2, 0.52 - 0.012, r=0.03)
        g = grain(0.9, 0.3)
        quad(mb, [F.p(s0, 0.10, 0.515), F.p(s1, 0.10, 0.515), F.p(s1, zt - 0.06, 0.515), F.p(s0, zt - 0.06, 0.515)], [g(0, 0), g(0.9, 0), g(0.9, 0.3), g(0, 0.3)], WOOD, F.n)
    wood_box(mb, (-0.50, -0.50, 0.22), (0.50, -0.46, zt - 0.06), axis=0, skip="xXzZ")
    # apron and top
    wood_box(mb, (-1.45, -0.56, zt - 0.06), (1.45, 0.56, zt - 0.0), axis=0, skip="Z")
    wood_box(mb, (-1.5, -0.6, zt), (1.5, 0.6, zt + 0.045), axis=0, skip="z")
    quad(mb, [(-1.5, -0.6, zt), (1.5, -0.6, zt), (1.5, 0.6, zt), (-1.5, 0.6, zt)], [wuv(0, BACK_V[1] - 0.02), wuv(1, BACK_V[1] - 0.02), wuv(1, BACK_V[1]), wuv(0, BACK_V[1])], WOOD, -UP)
    ztop = zt + 0.045
    In = wrect(TX.M_INLAY, 0.004)
    bw, zi = 0.11, ztop + 0.0015
    for (a, b, y0, y1, flip) in ((-1.36, 1.36, 0.36, 0.47, False), (-1.36, 1.36, -0.22, -0.11, True)):
        n = 6
        for k in range(n):
            xa, xb = a + (b - a) * k / n, a + (b - a) * (k + 1) / n
            quad(mb, [(xa, y0, zi), (xb, y0, zi), (xb, y1, zi), (xa, y1, zi)], [(In[0], In[1]), (In[2], In[1]), (In[2], In[3]), (In[0], In[3])], WOOD, UP)
    for (x0, x1) in ((-1.36, -1.25), (1.25, 1.36)):
        quad(mb, [(x0, -0.11, zi), (x1, -0.11, zi), (x1, 0.36, zi), (x0, 0.36, zi)], [(In[0], In[1]), (In[0], In[3]), (In[2] * 0.5 + In[0] * 0.5, In[3]), (In[2] * 0.5 + In[0] * 0.5, In[1])], WOOD, UP)
    # gallery of small drawers along the back
    gz0, gz1 = ztop, ztop + 0.27
    wood_box(mb, (-1.42, -0.6, gz0), (1.42, -0.30, gz1), axis=0, skip="zY")
    Fg = Frame((0, 1, 0), origin=(0, -0.30 - 0.3, 0))
    for k in range(6):
        s0, s1 = -1.42 + 2.84 * k / 6, -1.42 + 2.84 * (k + 1) / 6
        panel_door(mb, Fg, s0 + 0.008, s1 - 0.008, gz0 + 0.01, gz1 - 0.02, 0.30, fw=0.03, sink=0.01)
        knob(mb, Fg, (s0 + s1) / 2, (gz0 + gz1) / 2, 0.29, r=0.022)
    g = grain(2.84, 0.3)
    quad(mb, [Fg.p(-1.42, gz0, 0.295), Fg.p(1.42, gz0, 0.295), Fg.p(1.42, gz1, 0.295), Fg.p(-1.42, gz1, 0.295)], [g(0, 0), g(2.84, 0), g(2.84, 0.27), g(0, 0.27)], WOOD, Fg.n)
    # things on the desk
    mb.push(place(0.28, -0.18, ztop, 6) )
    open_book(mb, 0.50, 0.36, 3, lift=0.01)
    mb.pop()
    mb.push(place(-0.42, -0.02, ztop, 100, ("Y", 0)))
    open_book(mb, 0.40, 0.30, 40)
    mb.pop()
    z = gz1
    for k, (L, W, T, sp, rot) in enumerate(((0.52, 0.27, 0.07, 17, 3), (0.46, 0.26, 0.055, 64, -6))):
        mb.push(place(0.80, -0.45, z, rot) @ Matrix.Translation((-L / 2, -W / 2, 0)))
        book_box(mb, L, W, T, sp)
        mb.pop()
        z += T
    z = ztop
    for k, (L, W, T, sp, rot) in enumerate(((0.50, 0.34, 0.09, 5, 12), (0.44, 0.30, 0.07, 77, -8))):
        mb.push(place(1.08, 0.12, z, rot) @ Matrix.Translation((-L / 2, -W / 2, 0)))
        book_box(mb, L, W, T, sp)
        mb.pop()
        z += T
    sheet_quad(mb, -0.02, 0.28, ztop + 0.003, 20, 1, 0.3, 0.42)
    sheet_quad(mb, 0.72, 0.30, ztop + 0.004, -30, 2, 0.3, 0.42)
    # inkwell
    wbrass_lathe(mb, [(0.06, ztop), (0.07, ztop + 0.02), (0.05, ztop + 0.07), (0.03, ztop + 0.08), (0.03, ztop + 0.10), (0.0, ztop + 0.10)], 8, cx=-0.62, cy=0.26)
    # banker's lamp
    lx, ly = -0.95, -0.02
    wbrass_lathe(mb, [(0.15, ztop), (0.15, ztop + 0.02), (0.07, ztop + 0.045), (0.028, ztop + 0.07), (0.022, ztop + 0.24), (0.035, ztop + 0.255), (0.0, ztop + 0.27)], 10, cx=lx, cy=ly)
    r = 0.105
    cz = ztop + 0.395 - r - 0.0
    banker_shade(mb, lx, ly, cz, 0.30, r, seg=8)
    Br = wrect(TX.M_BRASS, 0.01)
    for sx in (-0.2, 0.2):
        tube(mb, [(lx + sx * 0.3, ly, ztop + 0.25), (lx + sx, ly, cz + 0.02)], 0.012, 5, lambda i, j: ruv(Br, i, j / 5.0), WOOD)
    return mb, ("c", "c", "lo")


# ----------------------------------------------------------------------------- globe
def globe_stand(name):
    mb = MB(name)
    zc = 1.45
    gr = grain(4.6, 0.45)
    lathe(mb, [(0.66, zc - 0.03), (0.81, zc - 0.03), (0.83, zc - 0.01), (0.83, zc + 0.02), (0.80, zc + 0.035), (0.66, zc + 0.035), (0.66, zc - 0.03)], 28,
          lambda k, t, arc: gr(t * 4.6, arc * 0.9), WOOD)
    leg = [(0.05, 0.0), (0.062, 0.04), (0.04, 0.10), (0.034, 0.50), (0.056, 0.57), (0.056, 0.67), (0.036, 0.74), (0.03, 1.20), (0.05, 1.30), (0.052, zc - 0.03)]
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        gl = grain(1.5, 0.3)
        lathe(mb, leg, 6, lambda k_, t, arc: gl(arc, t * 0.3), WOOD, cx=0.70 * math.cos(a), cy=0.70 * math.sin(a))
    for k in range(2):
        mb.push(Matrix.Rotation(math.pi / 4 + k * math.pi / 2, 4, "Z"))
        wood_box(mb, (-0.70, -0.03, 0.59), (0.70, 0.03, 0.65), axis=0, skip="xX")
        mb.pop()
    gp = grain(0.5, 0.3)
    lathe(mb, [(0.10, 0.65), (0.11, 0.68), (0.05, 0.72), (0.045, 0.80), (0.06, 0.82), (0.0, 0.82)], 8, lambda k, t, arc: gp(arc, t * 0.3), WOOD)
    brass_lathe(mb, [(0.03, 0.82), (0.035, 0.85), (0.0, 0.86)], 6)
    # brass meridian with a finial
    n = 28
    R = 0.652
    path = [(R * math.cos(2 * math.pi * i / n), 0.0, zc + R * math.sin(2 * math.pi * i / n)) for i in range(n)]
    tube(mb, path, 0.02, 4, lambda i, j: bruv(TX.BR_POLISHED, (i % 7) / 7.0, 0.2 + 0.15 * j), BRASS, up=Vector((0, 1, 0)), closed=True)
    brass_lathe(mb, [(0.03, zc + R + 0.015), (0.045, zc + R + 0.03), (0.02, zc + R + 0.05), (0.0, 2.16)], 6)
    return mb, ("c", "c", "lo")


def globe_ball(name):
    mb = MB(name)
    G = TX.p_rect(TX.P_GLOBE, 2)
    seg, rings, r = 20, 12, 0.6
    for j in range(rings):
        ta, tb = math.pi * j / rings - math.pi / 2, math.pi * (j + 1) / rings - math.pi / 2
        for i in range(seg):
            pa, pb = 2 * math.pi * i / seg, 2 * math.pi * (i + 1) / seg

            def P(t, p):
                return (r * math.cos(t) * math.cos(p), r * math.cos(t) * math.sin(p), r * math.sin(t))
            q = [P(ta, pa), P(ta, pb), P(tb, pb), P(tb, pa)]
            uv = [ruv(G, i / seg, j / rings), ruv(G, (i + 1) / seg, j / rings), ruv(G, (i + 1) / seg, (j + 1) / rings), ruv(G, i / seg, (j + 1) / rings)]
            c = Vector(P((ta + tb) / 2, (pa + pb) / 2))
            mb.face(q, uv, PROPS, n=c)
    return mb, ("c", "c", "c")


# ----------------------------------------------------------------------------- book pile, rug
def book_pile(name):
    mb = MB(name)
    rng = np.random.default_rng(88)

    def stack(x, y, n, base_rot, size=(0.60, 0.44), top_open=False, zmax=9.0):
        z = 0.0
        for k in range(n):
            L, W, T = size[0] * rng.uniform(0.82, 1.0), size[1] * rng.uniform(0.85, 1.0), rng.uniform(0.09, 0.16)
            if z + T > zmax:
                break
            rot = base_rot + rng.uniform(-16, 16) + (90 if rng.random() < 0.15 else 0)
            mb.push(place(x + rng.uniform(-0.03, 0.03), y + rng.uniform(-0.03, 0.03), z, rot) @ Matrix.Translation((-L / 2, -W / 2, 0)))
            book_box(mb, L, W, T, int(rng.integers(0, 128)))
            mb.pop()
            z += T
        if top_open:
            mb.push(place(x, y, z, base_rot + 20) @ Matrix.Translation((0, -0.24, 0)))
            open_book(mb, 0.48, 0.34, int(rng.integers(0, 128)), lift=0.01)
            mb.pop()
            z += 0.07
        return z

    stack(-0.45, 0.18, 9, 8, zmax=1.12, top_open=True)
    stack(0.40, 0.22, 4, -20, size=(0.62, 0.46))
    # a row that fell like dominoes
    for k, tilt in enumerate((30, 48, 62)):
        L, W, T = 0.56, 0.40, 0.11
        mb.push(place(-0.52 + k * 0.19, -0.68, 0.0, 0) @ Matrix.Rotation(math.radians(tilt - 90), 4, "Y"))
        book_box(mb, L, W, T, int(rng.integers(0, 128)), bottom=True)
        mb.pop()
    # a stray on the floor
    for (x, y, rot, sp) in ((0.56, -0.40, 15, 9),):
        L, W, T = 0.50, 0.36, 0.10
        mb.push(place(x, y, 0.0, rot) @ Matrix.Translation((-L / 2, -W / 2, 0)))
        book_box(mb, L, W, T, sp)
        mb.pop()
    sheet_quad(mb, 0.1, -0.05, 0.004, 40, 1, 0.34, 0.5)
    return mb, ("c", "c", "lo")


def rug(name):
    mb = MB(name)
    R = TX.p_rect(TX.P_RUG, 2)
    hx, hy, z = 2.7, 1.6, 0.02
    nx, ny = 3, 2
    for qx in (-1, 1):
        for qy in (-1, 1):
            for i in range(nx):
                for j in range(ny):
                    xa, xb = hx * i / nx, hx * (i + 1) / nx
                    ya, yb = hy * j / ny, hy * (j + 1) / ny
                    q = [(qx * xa, qy * ya, z), (qx * xb, qy * ya, z), (qx * xb, qy * yb, z), (qx * xa, qy * yb, z)]
                    uv = [ruv(R, 1 - xa / hx, 1 - ya / hy), ruv(R, 1 - xb / hx, 1 - ya / hy), ruv(R, 1 - xb / hx, 1 - yb / hy), ruv(R, 1 - xa / hx, 1 - yb / hy)]
                    mb.face(q, uv, PROPS, n=UP)
            # edges
            quad(mb, [(qx * hx, 0, z), (qx * hx, qy * hy, z), (qx * hx, qy * hy, 0), (qx * hx, 0, 0)], [ruv(R, 0.004, 1), ruv(R, 0.004, 0), ruv(R, 0.012, 0), ruv(R, 0.012, 1)], PROPS, (qx, 0, 0.2))
            quad(mb, [(0, qy * hy, z), (qx * hx, qy * hy, z), (qx * hx, qy * hy, 0), (0, qy * hy, 0)], [ruv(R, 1, 0.004), ruv(R, 0, 0.004), ruv(R, 0, 0.012), ruv(R, 1, 0.012)], PROPS, (0, qy, 0.2))
    return mb, ("c", "c", "lo")


piece("WallBroken", 4000)(wall_broken)
piece("ExitFloor", 1500, (6.3, 6.3, 0.06))(exit_floor)
piece("ExitBeacon", 2500, (1.0, 0.4, 3.6))(exit_beacon)
piece("Pivot", 8000, (5.9, 0.5, 3.9))(pivot)
piece("PivotMark", 8000, (4.6, 2.6, 0.02))(pivot_mark)
piece("Ladder", 8000, (1.2, 0.55, 3.7))(ladder)
piece("Lamp", 8000, (0.9, 0.55, 0.75))(lamp)
piece("Desk", 8000, (3.0, 1.2, 1.4))(desk)
piece("GlobeStand", 8000, (1.66, 1.66, 2.16))(globe_stand)
piece("GlobeBall", 8000, (1.2, 1.2, 1.2))(globe_ball)
piece("BookPile", 8000, (1.8, 1.4, 1.2))(book_pile)
piece("Rug", 8000, (5.4, 3.2, 0.02))(rug)



# ----------------------------------------------------------------------------- build, export, report
def export(ob, path):
    for o in bpy.context.scene.objects:
        o.select_set(o == ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False, path_mode="STRIP")


def fit(ob, size, origin):
    """Bring a prop's bounds onto its listed box exactly (a nudge of a few millimetres). origin: where the pivot sits in the box, per axis: 'c' centre, 'lo' low face."""
    me = ob.data
    for i in range(3):
        lo = min(v.co[i] for v in me.vertices)
        hi = max(v.co[i] for v in me.vertices)
        want_lo = -size[i] / 2 if origin[i] == "c" else 0.0
        k = size[i] / (hi - lo)
        for v in me.vertices:
            v.co[i] = want_lo + (v.co[i] - lo) * k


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

    report = {"theme": "Library", "code": "LIB", "wallHeight": H, "pieces": [], "materials": []}
    problems = []
    for name, fn, budget, size, tol in PIECES:
        key = "MZ_LIB_" + name
        res = fn(key)
        mb, origin = res if isinstance(res, tuple) else (res, None)
        ob = mb.build()
        me = ob.data
        if size and origin:
            fit(ob, size, origin)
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
        uvl = me.uv_layers[0].data
        if any(not (-8.0 < d.uv[0] < 8.0) for d in uvl):
            problems.append("%s: wild uv" % key)
        rel = "%s/%s.fbx" % (FBX_REL, key)
        if "noexport" not in args and (not only or name in only):
            export(ob, os.path.join(FBX_DIR, key + ".fbx"))
        report["pieces"].append({"key": key, "file": rel, "boundsMin": [round(v, 4) for v in lo], "boundsMax": [round(v, 4) for v in hi],
                                 "tris": tris, "slots": slots})
        print("PIECE %-22s tris %5d / %5d  size %.3f %.3f %.3f  z %.3f..%.3f  slots %s" % (key, tris, budget, hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2], lo[2], hi[2], ",".join(s[7:] for s in slots)))
    used = {s for p in report["pieces"] for s in p["slots"]}
    report["materials"] = [m for m in MATERIALS.values() if m["slot"] in used]
    report["notes"] = NOTES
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


NOTES = [
    "Wood and Floor textures tile: import them with Repeat wrap. Wood is a trim sheet 3.5 m wide (U period 3.5 m, two periods per 7 m bay; the -X face of a wall runs U mirrored); Floor is one 7 m sheet (herringbone period 1.0 x 0.25 m), floor tile UVs run 0..2.",
    "Books, Props, Brass and both Glow sets are atlases (no tiling needed; Clamp or Repeat both work).",
    "Brass fittings on walls, nodes, the pivot and the desk (ladder rail, shelf label plates, knobs, kick plates, chevrons) are painted into the Wood sheet and are metallic through Wood_MS (R = metallic, A = smoothness), so those pieces stay at 2-3 slots. The MZ_LIB_Brass slot (metallic 1) is used only by ExitFloor, ExitBeacon, PivotMark, Ladder, Lamp and GlobeStand.",
    "MZ_LIB_Lamp_Glow and MZ_LIB_Exit_Glow are the two emissive slots: BaseColor x emission x emissionIntensity. Lamp_Glow's colour lives in its BaseColor (emerald shade, warm bulb strip, cold moon window, warm gradient) so its emission colour is white; Exit_Glow is tinted (0.3, 0.95, 0.4).",
    "Wall segments keep to x = +-0.50 above the floor (puff 0.00). Their bounds are 1.24 m wide only because of a dark plank border lying on the floor (0.12 m out, 6 mm high); node bounds reach 1.38 m for the same reason (border ring 9 mm high).",
    "Node pieces are piers 1.04 m square in the shaft (base 1.14, cornice 1.16): they stand 0.02-0.08 m proud of the segments' faces and hide the joins. Free sides are panelled and carry two scroll brackets; sides with an arm are left open (hidden by the segment).",
    "Segments end in a closed stile at y = +-3.0 with no end cap; they must always meet a node piece (also at pivot doorways: place a node at both jambs even when no other wall attaches there, or the end of the segment shows hollow).",
    "WallB's glass-fronted cabinet is opaque 'night glass' painted in Props (reflection streaks, dim books behind) - no transparent material is needed.",
    "Rim: the -X face looks into the maze (panelled dado, pilasters, two arched moon windows in Lamp_Glow). Its back and top are closed with plain wood.",
    "Pivot: both faces are finished - the push side (-Y) is panelled wood with brass chevrons, kick plates and two warm glow bars (one at 1.10-1.18 m so the top-down camera sees it, one under the cornice); the +Y side is a bookcase. The carcass is symmetric in X; the book fill is not mirrored. At 5.9 m the slab leaves 0.05 m to each pier and its hinge-side corner sweeps a few cm into the pier's cornice while swinging (visual only).",
    "Ladder has no floor-fixed parts except its two castors; hooks sit at 3.6 m on the brass rail that every wall carries at z = 3.60, 0.486 m from the wall axis.",
    "Lamp (sconce): back plate on y = -0.275, shade axis along X; the game's point light belongs about 0.4 m below the shade. Desk carries its own small banker's lamp in Lamp_Glow (light at +0.2 forward, 1.5 up as the rig already does).",
    "GlobeBall: equirect map, poles on +-Z, pivot at the centre; GlobeStand's meridian ring is tilted, the ball itself is modelled upright so it can spin about Z.",
    "FloorB differs from FloorA by a brass-inlaid compass medallion (Props) at (-3.5, +3.5) - a cell centre when tiles sit on the 14 m grid - and four loose sheets of paper (Books); relief stays within 0..+0.006 m.",
    "ExitFloor: chevrons point +Y (outward). ExitBeacon: twin-arm brass standard with two emerald globes, back face on y = 0.",
    "Prop bounds are nudged onto the exact spec boxes at export (fit()): sizes match the spec to < 1 mm.",
    "No readable text anywhere: spines, labels and pages carry abstract tooling and scribble only. No transparent, alpha-clipped or vertex-coloured slots.",
    "The top-down camera (3.85 m, 78 deg) sees mostly the lower three shelf rows, the plinth and the tops of the books; the upper rows and cornice show only on walls further off, so detail density is weighted to the lower bays.",
]

if __name__ == "__main__":
    main()
