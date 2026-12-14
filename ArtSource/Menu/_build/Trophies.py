# -*- coding: utf-8 -*-
# Trophies.py: the trophy kit for the menu garage's stats wall (the game stands them on MenuGarage's TrophySlot_* empties)
# Run: blender -b --factory-startup --python ArtSource/Menu/_build/Trophies.py [-- render <outdir>]
# Writes Assets/_Game/Art/MenuGarage/Trophies.fbx (+ T_Trophy*.png next to it) and ArtSource/Menu/_build/Trophies_report.json.
#
# One object for every shape and tier in use: Trophy_<Kind>_<Tier> (Tier: Bronze, Silver, Gold, Diamond) and Trophy_Plinth for
# a slot not earned yet. The tier decides the size, the base and the materials, and the materials carry the tier in their
# names (M_Bronze, M_Silver, M_Gold, M_Platinum + M_Diamond), so the game sets each material's look once by name.
#   Bronze: smaller, bronze on a stepped wooden base
#   Silver: silver on dark wood over a black lacquer foot with a silver band
#   Gold: full size, gold on white marble with a gold foot and band
#   Diamond: the largest, cut crystal (M_Diamond, flat facets) with platinum on eight-sided black marble with platinum trim
# Everything is modelled in Blender space as the garage is (z up, +y the trophy's front, metres) and exported the same way:
# Unity (x, y, z) = Blender (x, z, y) with MenuGarageLinker's import settings. Each trophy is a root object at the origin,
# its pivot the centre of its base on the shelf.
import bpy, bmesh, math, os, sys, json
import numpy as np
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT_DIR = os.path.join(BASE, "Assets", "_Game", "Art", "MenuGarage")
OUT_FBX = os.path.join(OUT_DIR, "Trophies.fbx")
OUT_REPORT = os.path.join(HERE, "Trophies_report.json")
ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RENDER_DIR = ARGV[1] if len(ARGV) > 1 and ARGV[0] == "render" else None

# ---------------------------------------------------------------- materials
MATS = {}
MAT_SPECS = {
    # name: (srgb hex, roughness, metallic, texture); Unity's FBX import drops metallic to 0, the game puts the look back by name
    "M_Bronze": ("#A9683A", 0.3, 1.0, None),
    "M_Silver": ("#D6D9DD", 0.16, 1.0, None),
    "M_Gold": ("#E3B045", 0.2, 1.0, None),
    "M_Platinum": ("#E6E6E1", 0.1, 1.0, None),
    "M_Diamond": ("#DCEBFA", 0.02, 0.0, None),
    "M_Wood": ("#FFFFFF", 0.5, 0.0, "T_TrophyWood"),
    "M_WoodDark": ("#6B5C5C", 0.4, 0.0, "T_TrophyWood"),
    "M_BaseBlack": ("#121214", 0.15, 0.0, None),
    "M_Marble": ("#FFFFFF", 0.2, 0.0, "T_TrophyMarble"),
    "M_MarbleBlack": ("#FFFFFF", 0.12, 0.0, "T_TrophyMarbleBlack"),
    "M_Rubber": ("#1B1B1D", 0.9, 0.0, None),
    "M_Enamel_Black": ("#111113", 0.25, 0.0, None),
    "M_Enamel_White": ("#EEEEE8", 0.25, 0.0, None),
    "M_Visor": ("#0C1016", 0.05, 0.0, None),
    "M_Velvet": ("#16205A", 0.95, 0.0, None),
    "M_Felt": ("#1E3B2A", 0.98, 0.0, None),
    "M_Dust": ("#8E887E", 0.98, 0.0, None),
    "M_Plinth_Plate": ("#6F6A60", 0.6, 1.0, None),
}

TIERS = {
    # metal: the tier's metal; s: how large the figure is; bs: how large its base is; limit: the tallest it may stand (m)
    "Bronze": {"metal": "M_Bronze", "s": 0.84, "bs": 0.9, "limit": 0.35},
    "Silver": {"metal": "M_Silver", "s": 0.93, "bs": 1.0, "limit": 0.36},
    "Gold": {"metal": "M_Gold", "s": 1.0, "bs": 1.08, "limit": 0.36},
    "Diamond": {"metal": "M_Platinum", "s": 1.25, "bs": 1.22, "limit": 0.49},
}


def srgb(h):
    h = h.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]


def make_materials(images):
    for name, (col, rough, metal, tex) in MAT_SPECS.items():
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        p = m.node_tree.nodes.get("Principled BSDF")
        p.inputs["Base Color"].default_value = (*srgb(col), 1.0)
        p.inputs["Roughness"].default_value = rough
        p.inputs["Metallic"].default_value = metal
        if tex:
            n = m.node_tree.nodes.new("ShaderNodeTexImage")
            n.image = images[tex]
            m.node_tree.links.new(n.outputs["Color"], p.inputs["Base Color"])
        m.diffuse_color = (*srgb(col), 1.0)
        MATS[name] = m


# ---------------------------------------------------------------- textures (numpy, written as sRGB PNGs)
def vnoise(h, w, cy, cx, seed):
    r = np.random.default_rng(seed)
    g = r.random((cy + 2, cx + 2))
    ys = np.linspace(0, cy, h, endpoint=False)
    xs = np.linspace(0, cx, w, endpoint=False)
    y0, x0 = ys.astype(int), xs.astype(int)
    fy, fx = ys - y0, xs - x0
    fy, fx = (fy * fy * (3 - 2 * fy))[:, None], (fx * fx * (3 - 2 * fx))[None, :]
    a, b = g[y0][:, x0], g[y0][:, x0 + 1]
    c, d = g[y0 + 1][:, x0], g[y0 + 1][:, x0 + 1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fbm(h, w, cells, octaves, seed):
    out, amp, tot = np.zeros((h, w)), 1.0, 0.0
    for i in range(octaves):
        c = cells * (2 ** i)
        out += amp * vnoise(h, w, max(1, int(c * h / w)), c, seed + i)
        tot += amp
        amp *= 0.5
    return out / tot


def hexc(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)])


def lerp_img(img, mask, col):
    m = np.clip(mask, 0, 1)[..., None]
    return img * (1 - m) + np.asarray(col)[None, None, :] * m


def save_png(name, arr):
    h, w, _ = arr.shape
    img = bpy.data.images.new(name, w, h, alpha=False)
    rgba = np.ones((h, w, 4), np.float32)
    rgba[..., :3] = np.clip(arr, 0, 1)
    img.pixels.foreach_set(rgba.ravel())
    path = os.path.join(OUT_DIR, name + ".png")
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    img.filepath = path
    return img


def veins(n, seed, freq, width):
    """Thin lines that wander: 1 on a vein, 0 off it."""
    yy, xx = np.mgrid[0:n, 0:n] / float(n)
    warp = fbm(n, n, 3, 4, seed)
    warp2 = fbm(n, n, 2, 3, seed + 40)
    v = np.abs(np.sin((xx * freq + yy * freq * 0.62 + warp * 2.6 + warp2 * 1.3) * math.pi))
    return np.clip((width - v) / width, 0, 1) ** 1.6


def tex_wood():
    n = 256
    yy, xx = np.mgrid[0:n, 0:n] / float(n)
    warp = fbm(n, n, 3, 3, 11)
    rings = np.sin((yy * 9.0 + warp * 2.4 + xx * 0.6) * 2 * math.pi) * 0.5 + 0.5
    fine = vnoise(n, n, 110, 5, 5)
    pores = vnoise(n, n, 200, 14, 9)
    img = np.ones((n, n, 3)) * hexc("#835230")[None, None, :]
    img = lerp_img(img, rings ** 2 * 0.6, hexc("#532F18"))
    img = lerp_img(img, fine * 0.3, hexc("#A06F44"))
    img = lerp_img(img, np.clip(pores - 0.72, 0, 1) * 1.6, hexc("#3F2412"))
    return save_png("T_TrophyWood", img)


def tex_marble(name, base, cloud, vein, vein2, seed):
    n = 256
    img = np.ones((n, n, 3)) * hexc(base)[None, None, :]
    img = lerp_img(img, fbm(n, n, 3, 4, seed + 7) * 0.55, hexc(cloud))
    img = lerp_img(img, veins(n, seed, 2.1, 0.035) * 0.8, hexc(vein))
    img = lerp_img(img, veins(n, seed + 3, 3.7, 0.02) * 0.45, hexc(vein2))
    return save_png(name, img)


# ---------------------------------------------------------------- mesh tools
I4 = Matrix.Identity(4)
MX = Matrix.Diagonal((-1.0, 1.0, 1.0, 1.0))
# a part modelled lying down: local (u, v, w) -> (u, w, v), so an outline drawn in (u, v) stands up facing the front and its depth runs along y
XZ = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))


def Tr(x=0.0, y=0.0, z=0.0):
    return Matrix.Translation((x, y, z))


def Sc(s):
    return Matrix.Diagonal((s, s, s, 1.0))


def RX(deg):
    return Matrix.Rotation(math.radians(deg), 4, "X")


def RY(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Y")


def RZ(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Z")


FRONT = RX(-90)  # turns a lathe's axis (local +z) to the front (+y)


def smoothstep(x, a, b):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


class Trophy:
    def __init__(self, name, tier=None):
        self.name, self.tier = name, tier
        self.bm = bmesh.new()
        self.mats = []
        self.M = I4.copy()

    def mi(self, mat):
        if mat not in self.mats:
            self.mats.append(mat)
        return self.mats.index(mat)

    def add(self, bm, mat=None, sharp=38.0, flat=False, M=None, mat_sharp=True):
        """Takes a finished part: places it, turns its faces outwards, sets its material and which edges stay crisp."""
        X = self.M @ (M if M is not None else I4)
        bmesh.ops.transform(bm, matrix=X, verts=bm.verts)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.normal_update()
        idx = self.mi(mat) if mat else None
        for f in bm.faces:
            f.smooth = not flat
            if idx is not None:
                f.material_index = idx
        thr = math.radians(sharp)
        for e in bm.edges:
            lf = e.link_faces
            if flat or len(lf) != 2:
                e.smooth = False
            elif mat_sharp and lf[0].material_index != lf[1].material_index:
                e.smooth = False
            else:
                e.smooth = e.calc_face_angle(0.0) < thr
        me = bpy.data.meshes.new("_part")
        bm.to_mesh(me)
        bm.free()
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)


def fillet(pts, rad=0.0012, n=2):
    """Rounds the corners of a profile. A point is (r, z) or (r, z, radius); radius 0 keeps that corner."""
    P = [(p[0], p[1], (p[2] if len(p) > 2 else rad)) for p in pts]
    out = []
    for i, (r, z, rd) in enumerate(P):
        if i == 0 or i == len(P) - 1 or rd <= 0:
            out.append((r, z))
            continue
        a, b, c = Vector(P[i - 1][:2]), Vector((r, z)), Vector(P[i + 1][:2])
        la, lc = (a - b).length, (c - b).length
        if la < 1e-7 or lc < 1e-7 or (b - a).normalized().dot((c - b).normalized()) > 0.99:
            out.append((r, z))
            continue
        d = min(rd, la * 0.45, lc * 0.45)
        p0, p1 = b + (a - b).normalized() * d, b + (c - b).normalized() * d
        nn = 1 if d < 0.0021 else n
        for k in range(nn + 1):
            u = k / nn
            q = p0 * (1 - u) ** 2 + b * (2 * u * (1 - u)) + p1 * (u * u)
            out.append((q.x, q.y))
    return out


def spline(pts, n=4):
    """A smooth curve through the points (Catmull-Rom), n pieces between each pair."""
    P = [Vector(p) for p in pts]
    out = []
    for i in range(len(P) - 1):
        p0, p1, p2, p3 = P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, len(P) - 1)]
        for k in range(n):
            u = k / n
            q = 0.5 * ((2 * p1) + (p2 - p0) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (3 * p1 - p0 - 3 * p2 + p3) * u ** 3)
            out.append(tuple(q))
    out.append(tuple(P[-1]))
    return out


def notch(prof, z, depth=0.0011, w=0.0016):
    """An engraved line round a profile at height z."""
    for i in range(len(prof) - 1):
        (r0, z0), (r1, z1) = prof[i], prof[i + 1]
        if z0 < z - w and z1 > z + w:
            def at(zz):
                return r0 + (r1 - r0) * (zz - z0) / (z1 - z0)
            return prof[:i + 1] + [(at(z - w), z - w), (at(z) - depth, z), (at(z + w), z + w)] + prof[i + 1:]
    return prof


def lathe(t, prof, mat, seg=24, sharp=38.0, M=None, flat=False, closed=False, mod=None, phase=0.0, facet=False):
    """Turns a profile of (radius, height) round the z axis. An open profile is capped on the axis; a closed one is a ring.
    mod(r, z, angle) scales the radius (fluting); facet staggers the rings into flat triangles (cut crystal)."""
    pts = [(max(p[0], 0.0), p[1]) for p in prof]
    if not closed:
        if pts[0][0] > 1e-6:
            pts.insert(0, (0.0, pts[0][1]))
        if pts[-1][0] > 1e-6:
            pts.append((0.0, pts[-1][1]))
    bm = bmesh.new()
    rings = []
    for k, (r, z) in enumerate(pts):
        if r <= 1e-6:
            rings.append([bm.verts.new((0.0, 0.0, z))] * seg)
            continue
        off = phase + (0.5 if facet and k % 2 else 0.0)
        ring = []
        for i in range(seg):
            a = 2 * math.pi * (i + off) / seg
            rr = r * (mod(r, z, a) if mod else 1.0)
            ring.append(bm.verts.new((rr * math.cos(a), rr * math.sin(a), z)))
        rings.append(ring)

    def face(vs):
        u = []
        for v in vs:
            if v not in u:
                u.append(v)
        if len(u) >= 3:
            try:
                bm.faces.new(u)
            except ValueError:
                pass

    n = len(pts)
    for k in range(n if closed else n - 1):
        A, Bn = rings[k], rings[(k + 1) % n]
        for i in range(seg):
            j = (i + 1) % seg
            if not facet:
                face((A[i], A[j], Bn[j], Bn[i]))
            elif k % 2 == 0:
                face((A[i], A[j], Bn[i]))
                face((Bn[i], A[j], Bn[j]))
            else:
                face((A[i], A[j], Bn[j]))
                face((A[i], Bn[j], Bn[i]))
    t.add(bm, mat, sharp=sharp, flat=flat or facet, M=M)


def torus(t, R, r, mat, M=None, seg=28, sides=8, z=0.0, squash=1.0):
    prof = [(R + r * math.cos(2 * math.pi * k / sides), z + r * squash * math.sin(2 * math.pi * k / sides)) for k in range(sides)]
    lathe(t, prof, mat, seg=seg, sharp=50, M=M, closed=True)


def solid(outline, w0, w1):
    """An outline of (u, v) pulled from w0 to w1."""
    bm = bmesh.new()
    a = [bm.verts.new((u, v, w0)) for u, v in outline]
    b = [bm.verts.new((u, v, w1)) for u, v in outline]
    n = len(outline)
    bm.faces.new(a[::-1])
    bm.faces.new(b)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((a[i], a[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    return bm


def bevel(bm, offset, seg=1, min_angle=40.0, keep=None):
    """Bevels every crisp edge (keep(edge) False leaves one alone)."""
    bm.normal_update()
    thr = math.radians(min_angle)
    edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > thr and (keep is None or keep(e))]
    if edges and offset > 0:
        bmesh.ops.bevel(bm, geom=edges, offset=offset, offset_type="OFFSET", segments=seg, profile=0.5, affect="EDGES", clamp_overlap=True)
    bm.normal_update()


def drop(bm, pred):
    faces = [f for f in bm.faces if pred(f)]
    if faces:
        bmesh.ops.delete(bm, geom=faces, context="FACES")


def block(t, w, d, z0, z1, mat, bev=0.002, corner=0.0, seg=1, x=0.0, y=0.0, bottom=False, sharp=50.0):
    """A box (its corners cut when corner > 0) standing from z0 to z1, edges bevelled; no underside unless asked."""
    hw, hd, c = w / 2, d / 2, corner
    if c > 0:
        o = [(-hw + c, -hd), (hw - c, -hd), (hw, -hd + c), (hw, hd - c), (hw - c, hd), (-hw + c, hd), (-hw, hd - c), (-hw, -hd + c)]
    else:
        o = [(-hw, -hd), (hw, -hd), (hw, hd), (-hw, hd)]
    bm = solid([(x + u, y + v) for u, v in o], z0, z1)
    low = lambda e: all(abs(v.co.z - z0) < 1e-6 for v in e.verts)
    bevel(bm, bev, seg, keep=lambda e: bottom or not low(e))
    if not bottom:
        drop(bm, lambda f: all(abs(v.co.z - z0) < 1e-6 for v in f.verts))
    t.add(bm, mat, sharp=sharp)


def prism(t, outline, y0, y1, mat, bev=0.0015, seg=1, sharp=50.0, M=None, panel=None, flat=False):
    """An outline of (x, z) facing the front, y0..y1 thick. panel = (inset, depth): a sunk (depth < 0) or raised panel on both faces."""
    bm = solid(outline, y0, y1)
    if panel:
        caps = [f for f in bm.faces if abs(f.normal.z) > 0.9]
        bmesh.ops.inset_region(bm, faces=caps, thickness=panel[0], depth=panel[1], use_even_offset=True)
    bevel(bm, bev, seg)
    t.add(bm, mat, sharp=sharp, M=(M if M is not None else I4) @ XZ, flat=flat)


def sweep(t, path, rad, mat, sides=8, sharp=50.0, M=None, wide=1.0, caps=True, across=(0, 1, 0)):
    """A round bar along a path of points; rad a number or one for each point; wide stretches it along across (y: a path drawn in x, z gets a strap's section)."""
    P = [Vector(p) for p in path]
    n = len(P)
    R = list(rad) if isinstance(rad, (list, tuple)) else [rad] * n
    bm = bmesh.new()
    u = Vector(across)
    rings = []
    for i in range(n):
        tg = (P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized()
        if abs(u.dot(tg)) > 0.95:
            u = Vector((1, 0, 0))
        u = (u - tg * u.dot(tg)).normalized()
        w = tg.cross(u)
        rings.append([bm.verts.new(P[i] + (u * (math.cos(2 * math.pi * k / sides) * wide) + w * math.sin(2 * math.pi * k / sides)) * R[i])
                      for k in range(sides)])
    for i in range(n - 1):
        for k in range(sides):
            j = (k + 1) % sides
            bm.faces.new((rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]))
    if caps:
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
    t.add(bm, mat, sharp=sharp, M=M)


def ball(t, c, r, mat, seg=12, rings=8, M=None, squash=1.0):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=r)
    if squash != 1.0:
        bmesh.ops.scale(bm, vec=(1, 1, squash), verts=bm.verts)
    bmesh.ops.translate(bm, vec=c, verts=bm.verts)
    t.add(bm, mat, sharp=60, M=M)


def gem(t, R, M=None, mat="M_Diamond", n=8, crown=0.36, pav=0.84, table=0.56, girdle=0.05):
    """A brilliant cut stone, table up, its girdle from z = 0 to girdle * R: table, star, kite and girdle facets over a pavilion to the culet."""
    bm = bmesh.new()
    g, hc, hp = girdle * R, crown * R, pav * R
    step = math.pi / n

    def at(r, k, z):
        return bm.verts.new((r * math.cos(k * step), r * math.sin(k * step), z))

    Gt = [at(R, k, g) for k in range(2 * n)]
    Gb = [at(R, k, 0.0) for k in range(2 * n)]
    rt, rm = table * R, (table + (1 - table) * 0.52) * R
    Tb = [at(rt, 2 * i, g + hc) for i in range(n)]
    # the kite's side corners sit where it stays flat
    zm = g + hc * (1 - (rm * math.cos(step) - rt) / (R - rt))
    Mi = [at(rm, 2 * i + 1, zm) for i in range(n)]
    rl = 0.3 * R
    L = [at(rl, 2 * i + 1, -hp * (1 - rl * math.cos(step) / R)) for i in range(n)]
    C = bm.verts.new((0, 0, -hp))
    bm.faces.new(Tb)
    for i in range(n):
        j = (i + 1) % n
        h = (i - 1) % n
        bm.faces.new((Tb[i], Mi[i], Tb[j]))
        bm.faces.new((Tb[i], Mi[h], Gt[2 * i], Mi[i]))
        bm.faces.new((Mi[i], Gt[2 * i], Gt[2 * i + 1]))
        bm.faces.new((Mi[i], Gt[2 * i + 1], Gt[(2 * i + 2) % (2 * n)]))
        bm.faces.new((C, L[h], Gb[2 * i], L[i]))
        bm.faces.new((L[i], Gb[2 * i + 1], Gb[2 * i]))
        bm.faces.new((L[i], Gb[(2 * i + 2) % (2 * n)], Gb[2 * i + 1]))
    for k in range(2 * n):
        j = (k + 1) % (2 * n)
        bm.faces.new((Gb[k], Gb[j], Gt[j], Gt[k]))
    t.add(bm, mat, flat=True, M=M)


def spokes(t, mat, n, r0, r1, w0, w1, y0, y1, M=None, phase=0.0, bev=0.0012):
    for k in range(n):
        o = [(-w0 / 2, r0), (w0 / 2, r0), (w1 / 2, r1), (-w1 / 2, r1)]
        prism(t, o, y0, y1, mat, bev=bev, M=(M if M is not None else I4) @ RY(phase + 360.0 * k / n))


# ---------------------------------------------------------------- bases
def plaque(t, w, h, zc, y, mat):
    """The blank engraving plate on a base's front: a thin plate with a sunk panel."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(w, 0.003, h), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, y + 0.0007, zc), verts=bm.verts)
    bm.normal_update()
    front = [f for f in bm.faces if f.normal.y > 0.9]
    bmesh.ops.inset_region(bm, faces=front, thickness=min(w, h) * 0.13, depth=-0.0006, use_even_offset=True)
    drop(bm, lambda f: f.normal.y < -0.9)
    t.add(bm, mat, sharp=30)


def base(t, tier, w=0.125, d=0.125):
    """The tier's base, w x d before the tier's own scale. Returns the height its top is at."""
    P = TIERS[tier]
    w, d, m = w * P["bs"], d * P["bs"], P["metal"]
    if tier == "Bronze":
        block(t, w, d, 0.0, 0.03, "M_Wood", bev=0.003)
        block(t, w - 0.024, d - 0.024, 0.03, 0.038, "M_Wood", bev=0.0025)
        plaque(t, w * 0.5, 0.015, 0.0155, d / 2, m)
        return 0.038
    if tier == "Silver":
        block(t, w, d, 0.0, 0.018, "M_BaseBlack", bev=0.0025)
        block(t, w - 0.008, d - 0.008, 0.018, 0.0225, m, bev=0.0008)
        block(t, w - 0.02, d - 0.02, 0.0225, 0.052, "M_WoodDark", bev=0.003)
        plaque(t, w * 0.48, 0.015, 0.0375, (d - 0.02) / 2, m)
        return 0.052
    if tier == "Gold":
        block(t, w, d, 0.0, 0.006, m, bev=0.0012)
        block(t, w - 0.012, d - 0.012, 0.006, 0.046, "M_Marble", bev=0.002)
        block(t, w - 0.006, d - 0.006, 0.046, 0.052, m, bev=0.0012)
        block(t, w - 0.03, d - 0.03, 0.052, 0.066, "M_Marble", bev=0.003)
        plaque(t, w * 0.46, 0.018, 0.026, (d - 0.012) / 2, m)
        return 0.066
    k = 0.24
    block(t, w, d, 0.0, 0.007, m, bev=0.0012, corner=w * k)
    block(t, w - 0.012, d - 0.012, 0.007, 0.047, "M_MarbleBlack", bev=0.002, corner=(w - 0.012) * k)
    block(t, w - 0.004, d - 0.004, 0.047, 0.053, m, bev=0.0012, corner=(w - 0.004) * k)
    block(t, w - 0.036, d - 0.036, 0.053, 0.083, "M_MarbleBlack", bev=0.002, corner=(w - 0.036) * k)
    block(t, w - 0.03, d - 0.03, 0.083, 0.088, m, bev=0.0012, corner=(w - 0.03) * k)
    block(t, w - 0.052, d - 0.052, 0.088, 0.095, "M_MarbleBlack", bev=0.002, corner=(w - 0.052) * k)
    plaque(t, w * 0.4, 0.02, 0.027, (d - 0.012) / 2, m)
    return 0.095


def stand(t, tier, w=0.125, d=0.125, s=None):
    """Builds the base and sets the figure's frame on top of it. Returns the tier's metal."""
    z = base(t, tier, w, d)
    t.M = Tr(0, 0, z) @ Sc(s if s is not None else TIERS[tier]["s"])
    return TIERS[tier]["metal"]


def pedestal(t, m, h, rf=0.038, rn=0.0095, rk=0.018, rt=0.015, seg=18, z=0.0):
    """A turned stem h tall (0.07 and up): a spreading foot, a knop half way, a collar of radius rt on top."""
    k0 = h * 0.52
    prof = fillet([
        (rf, 0.0, 0), (rf, 0.0035, 0.001), (rf - 0.0035, 0.0065, 0.001), (rf - 0.0035, 0.0085, 0.0008),
        (rf * 0.62, 0.014, 0.012), (rn * 1.5, h * 0.26, 0.02), (rn, h * 0.4, 0.01),
        (rn, k0 - 0.0125, 0.0008), (rk * 0.72, k0 - 0.011, 0.001), (rk, k0 - 0.006, 0.004), (rk, k0 + 0.006, 0.004),
        (rk * 0.72, k0 + 0.011, 0.001), (rn, k0 + 0.0125, 0.0008),
        (rn * 0.9, h * 0.8, 0.01), (rn * 1.1, h - 0.01, 0.006), (rt, h - 0.004, 0.002), (rt, h, 0.0008), (0.0, h, 0)])
    lathe(t, [(r, z + zz) for r, zz in prof], m, seg=seg)


def boss(t, m, h, rf=0.034, rt=0.016, seg=18, z=0.0):
    """A short turned foot (under 0.07): a spreading foot up to a collar."""
    prof = fillet([
        (rf, 0.0, 0), (rf, 0.0035, 0.001), (rf - 0.004, 0.0065, 0.001), (rf - 0.004, 0.0085, 0.0008),
        (rf * 0.6, h * 0.45, 0.01), (rt * 0.85, h * 0.78, 0.006), (rt, h - 0.004, 0.0015), (rt, h, 0.0008), (0.0, h, 0)])
    lathe(t, [(r, z + zz) for r, zz in prof], m, seg=seg)


def flutes(n, amp, z0, z1):
    """Gadrooning: n rounded lobes round the body between two heights."""
    def f(r, z, a):
        w = math.sin(math.pi * min(1.0, max(0.0, (z - z0) / (z1 - z0)))) ** 0.6 if z0 < z < z1 else 0.0
        return 1.0 + amp * w * (abs(math.cos(n * a / 2)) - 0.5)
    return f


# ---------------------------------------------------------------- the shapes
def cup(t, tier):
    """The classic: a deep bowl on a turned stem with two ear handles. In diamond the bowl is cut crystal in a platinum calyx."""
    m = stand(t, tier, s=1.2 if tier == "Diamond" else None)
    pedestal(t, m, 0.088, rf=0.04, rt=0.015)
    reach = 0.108 if tier != "Diamond" else 0.1
    if tier == "Diamond":
        calyx = spline([(0.015, 0.088), (0.03, 0.097), (0.05, 0.118), (0.058, 0.139)], 4)
        calyx += [(0.0588, 0.143), (0.056, 0.1435), (0.048, 0.124), (0.0, 0.108)]
        lathe(t, calyx, m, seg=32, mod=flutes(16, 0.07, 0.092, 0.139))
        lathe(t, [(0.0, 0.114), (0.05, 0.128), (0.0585, 0.152), (0.0635, 0.18), (0.0675, 0.21), (0.0715, 0.24), (0.077, 0.267),
                  (0.0715, 0.267), (0.065, 0.238), (0.059, 0.202), (0.052, 0.162), (0.0, 0.138)], "M_Diamond", seg=14, facet=True)
        lathe(t, fillet([(0.07, 0.2625), (0.0795, 0.2625), (0.0815, 0.2675), (0.0795, 0.2725), (0.07, 0.2725)], 0.001),
              m, seg=32, closed=True)
        gem(t, 0.0085, M=Tr(0, 0.0165, 0.0458) @ RX(-90), n=6)
        gem(t, 0.0085, M=Tr(0, -0.0165, 0.0458) @ RX(90), n=6)
    else:
        outer = spline([(0.015, 0.088), (0.03, 0.097), (0.05, 0.118), (0.062, 0.15), (0.067, 0.19), (0.072, 0.235), (0.079, 0.268)], 3)
        outer = notch(notch(outer, 0.212), 0.226)
        inner = spline([(0.0735, 0.262), (0.066, 0.235), (0.061, 0.19), (0.055, 0.15), (0.04, 0.127), (0.0, 0.119)], 2)
        lathe(t, outer + [(0.0815, 0.2712), (0.081, 0.2752), (0.078, 0.2768), (0.0752, 0.2745)] + inner, m, seg=32,
              mod=flutes(16, 0.07, 0.092, 0.152))
    path = spline([(0.055, 0, 0.148), (0.08, 0, 0.143), (reach - 0.006, 0, 0.16), (reach + 0.004, 0, 0.192), (reach + 0.002, 0, 0.226),
                   (reach - 0.01, 0, 0.25), (0.082, 0, 0.262), (0.072, 0, 0.255)], 2)
    rad = [0.0046 + 0.0026 * math.sin(math.pi * i / (len(path) - 1)) for i in range(len(path))]
    for X in (I4, MX):
        sweep(t, path, rad, m, sides=8, wide=1.35, M=X)
        ball(t, (0.056, 0, 0.1475), 0.0062, m, seg=10, rings=6, M=X)


def urn(t, tier):
    """A slender lidded cup: a fluted egg of a body, two small scroll lugs, a domed lid with a finial."""
    m = stand(t, tier, 0.115, 0.115)
    pedestal(t, m, 0.082, rf=0.036, rt=0.013, rk=0.016)
    body = spline([(0.013, 0.082), (0.028, 0.092), (0.047, 0.118), (0.0555, 0.15), (0.052, 0.182), (0.043, 0.203), (0.0415, 0.211)], 3)
    body = notch(notch(body, 0.171, 0.001), 0.178, 0.001)
    body += [(0.0445, 0.2135), (0.0445, 0.2165), (0.0, 0.2165)]
    lathe(t, body, m, seg=32, mod=flutes(16, 0.075, 0.088, 0.152))
    lid = fillet([(0.046, 0.2165, 0), (0.0468, 0.2195, 0.0008), (0.0425, 0.2225, 0.001), (0.036, 0.231, 0.006), (0.02, 0.2435, 0.006),
                  (0.0075, 0.2475, 0.002), (0.0055, 0.2525, 0.001), (0.0095, 0.256, 0.002), (0.0125, 0.2635, 0.004), (0.0095, 0.2715, 0.003),
                  (0.004, 0.2775, 0.002), (0.0, 0.2835, 0)])
    lathe(t, lid, m, seg=20)
    path = spline([(0.05, 0, 0.17), (0.064, 0, 0.165), (0.074, 0, 0.178), (0.07, 0, 0.196), (0.055, 0, 0.203), (0.046, 0, 0.197)], 3)
    for X in (I4, MX):
        sweep(t, path, 0.0034, m, sides=6, wide=1.3, M=X)


def bowl(t, tier):
    """A wide shallow rose bowl on a low foot, gadrooned underneath, with two ring handles."""
    m = stand(t, tier, 0.12, 0.12)
    boss(t, m, 0.05, rf=0.04, rt=0.014)
    outer = spline([(0.013, 0.05), (0.04, 0.06), (0.07, 0.083), (0.086, 0.115), (0.091, 0.15), (0.0935, 0.166)], 3)
    outer = notch(outer, 0.147, 0.001)
    inner = spline([(0.0875, 0.166), (0.0845, 0.145), (0.078, 0.112), (0.062, 0.088), (0.035, 0.07), (0.0, 0.066)], 2)
    lathe(t, outer + [(0.0955, 0.1695), (0.0945, 0.173), (0.091, 0.174), (0.0885, 0.1715)] + inner, m, seg=32,
          mod=flutes(16, 0.08, 0.054, 0.125))
    path = spline([(0.084, 0, 0.118), (0.1, 0, 0.114), (0.113, 0, 0.128), (0.112, 0, 0.148), (0.1, 0, 0.158), (0.089, 0, 0.154)], 3)
    for X in (I4, MX):
        sweep(t, path, 0.0045, m, sides=8, wide=1.3, M=X)


def cone(t, tier):
    """A traffic cone in metal with two white enamel bands, on its own square foot."""
    m = stand(t, tier, 0.12, 0.12)
    block(t, 0.104, 0.104, 0.0, 0.011, m, bev=0.0025, corner=0.014, seg=2, sharp=40)
    body = fillet([(0.045, 0.011, 0), (0.045, 0.016, 0.0015), (0.0405, 0.019, 0.0015), (0.0122, 0.228, 0.002), (0.0135, 0.231, 0.001),
                   (0.0135, 0.2345, 0.0012), (0.009, 0.24, 0.003), (0.0, 0.2415, 0)])
    lathe(t, body, m, seg=28)

    def rad(z):
        return 0.0405 + (0.0122 - 0.0405) * (z - 0.019) / (0.228 - 0.019)

    for za, zb in ((0.078, 0.112), (0.146, 0.172)):
        e = 0.0009
        lathe(t, [(rad(za), za), (rad(za) + e, za + 0.001), (rad(zb) + e, zb - 0.001), (rad(zb), zb)], "M_Enamel_White", seg=28, closed=True)


def flag_cloth(t, top, down, out, W, H, m, nx=6, ny=4, sub=2, amp=0.0075, th=0.0011, phase=0.0, y0=0.0):
    """A waving chequered cloth hung from top (x, z): down along the pole, out away from it; the checks are the metal and black enamel."""
    bm = bmesh.new()
    gx, gy = nx * sub, ny * sub
    ia, ib = t.mi(m), t.mi("M_Enamel_Black")
    top, down, out = Vector(top), Vector(down), Vector(out)

    def P(i, j, side):
        u, v = i / gx, j / gy
        p = top + down * (v * H + 0.1 * W * u * u) + out * (u * W)
        y = y0 + amp * math.sin(u * math.pi * 2.2 + phase + v * 0.9) * (0.2 + 0.8 * u) + side * th
        return bm.verts.new((p.x, y, p.y))

    F = [[P(i, j, 1) for j in range(gy + 1)] for i in range(gx + 1)]
    K = [[P(i, j, -1) for j in range(gy + 1)] for i in range(gx + 1)]
    for i in range(gx):
        for j in range(gy):
            mi = ia if ((i // sub) + (j // sub)) % 2 else ib
            bm.faces.new((F[i][j], F[i + 1][j], F[i + 1][j + 1], F[i][j + 1])).material_index = mi
            bm.faces.new((K[i][j + 1], K[i + 1][j + 1], K[i + 1][j], K[i][j])).material_index = mi
    for i in range(gx):
        bm.faces.new((F[i][0], K[i][0], K[i + 1][0], F[i + 1][0])).material_index = ia
        bm.faces.new((F[i][gy], F[i + 1][gy], K[i + 1][gy], K[i][gy])).material_index = ia
    for j in range(gy):
        bm.faces.new((F[gx][j], K[gx][j], K[gx][j + 1], F[gx][j + 1])).material_index = ia
        bm.faces.new((F[0][j], F[0][j + 1], K[0][j + 1], K[0][j])).material_index = ia
    t.add(bm, None, sharp=70, mat_sharp=False)


def flag(t, tier):
    """Two chequered flags crossed on their staffs."""
    m = stand(t, tier, 0.13, 0.105)
    boss(t, m, 0.034, rf=0.034, rt=0.02)
    ball(t, (0, 0, 0.04), 0.014, m, seg=14, rings=8)
    for sx, y in ((1, 0.0055), (-1, -0.0055)):
        a, b = Vector((-sx * 0.03, 0.03)), Vector((sx * 0.05, 0.268))
        d = (b - a).normalized()
        out = Vector((sx * d.y, -sx * d.x))
        sweep(t, [(a.x, y, a.y), (b.x, y, b.y)], 0.0034, m, sides=8)
        ball(t, (b.x + d.x * 0.006, y, b.y + d.y * 0.006), 0.0068, m, seg=10, rings=6)
        torus(t, 0.0045, 0.0016, m, M=Tr(b.x - d.x * 0.002, y, b.y - d.y * 0.002) @ RY(-sx * math.degrees(math.atan2(d.x * sx, d.y))), seg=10, sides=6)
        flag_cloth(t, b - d * 0.006, -d, out, 0.088, 0.066, m, phase=0.6 if sx > 0 else 2.2, y0=y)


def star(t, tier):
    """A cut five-pointed star in a ring, on a slim stem."""
    m = stand(t, tier, 0.115, 0.1)
    pedestal(t, m, 0.108, rf=0.034, rt=0.011, rk=0.0155)
    R, r, zc, dep, e = 0.088, 0.037, 0.179, 0.017, 0.0022
    bm = bmesh.new()
    pts = [((R if i % 2 == 0 else r) * math.sin(i * math.pi / 5), (R if i % 2 == 0 else r) * math.cos(i * math.pi / 5)) for i in range(10)]
    F = [bm.verts.new((x, e, zc + z)) for x, z in pts]
    K = [bm.verts.new((x, -e, zc + z)) for x, z in pts]
    cf, cb = bm.verts.new((0, dep, zc)), bm.verts.new((0, -dep, zc))
    for i in range(10):
        j = (i + 1) % 10
        bm.faces.new((cf, F[i], F[j]))
        bm.faces.new((cb, K[j], K[i]))
        bm.faces.new((F[i], K[i], K[j], F[j]))
    t.add(bm, m, flat=True)
    torus(t, 0.057, 0.0042, m, M=Tr(0, -0.003, zc) @ FRONT, seg=36, sides=8, squash=0.8)
    # the clasp the lower rays sit in
    lathe(t, fillet([(0.011, 0.104, 0), (0.016, 0.108, 0.002), (0.016, 0.118, 0.002), (0.0, 0.126, 0)]), m, seg=16)


def wheel(t, tier):
    """A racing wheel standing on a cradle: a tyre with two grooves, a deep rim, five broad spokes and a centre nut."""
    m = stand(t, tier, 0.125, 0.105)
    boss(t, m, 0.03, rf=0.036, rt=0.024)
    block(t, 0.07, 0.05, 0.027, 0.047, m, bev=0.004, seg=2, sharp=40)
    zc = 0.136
    Mw = Tr(0, 0, zc) @ FRONT
    tyre = fillet([(0.0625, -0.0265), (0.067, -0.0305), (0.08, -0.0305, 0.004), (0.0905, -0.0275, 0.006), (0.0955, -0.0205, 0.004),
                   (0.0955, -0.0125, 0), (0.0925, -0.0115, 0), (0.0925, -0.0065, 0), (0.0955, -0.0055, 0),
                   (0.0955, 0.0055, 0), (0.0925, 0.0065, 0), (0.0925, 0.0115, 0), (0.0955, 0.0125, 0),
                   (0.0955, 0.0205, 0.004), (0.0905, 0.0275, 0.006), (0.08, 0.0305, 0.004), (0.067, 0.0305), (0.0625, 0.0265, 0)], 0.0015)
    lathe(t, tyre, "M_Rubber", seg=32, M=Mw, closed=True, sharp=50)
    rim = fillet([(0.0, -0.027, 0), (0.0635, -0.027, 0.001), (0.0665, -0.031, 0.001), (0.0665, 0.031, 0.001), (0.064, 0.0325, 0.001),
                  (0.0605, 0.031, 0.001), (0.059, 0.0075, 0.002), (0.0, 0.0075, 0)])
    lathe(t, rim, m, seg=32, M=Mw)
    lathe(t, [(0.0, 0.0079), (0.0575, 0.0079)], "M_Enamel_Black", seg=24, M=Mw)
    spokes(t, m, 5, 0.012, 0.0598, 0.0105, 0.021, 0.0105, 0.0195, M=Tr(0, 0, zc), bev=0.002)
    hub = fillet([(0.0, 0.008, 0), (0.021, 0.008, 0), (0.021, 0.02, 0.002), (0.016, 0.0245, 0.002), (0.0105, 0.0245, 0), (0.0, 0.0245, 0)])
    lathe(t, hub, m, seg=20, M=Mw)
    lathe(t, [(0.0095, 0.0245), (0.0095, 0.0305), (0.0075, 0.032), (0.0, 0.032)], m, seg=6, M=Mw, flat=True)


def bolt(t, tier):
    """A lightning bolt cut from thick plate, a sunk panel on both faces."""
    m = stand(t, tier, 0.115, 0.1)
    boss(t, m, 0.036, rf=0.034, rt=0.015)
    o = [(-0.012, 0.0), (0.052, 0.12), (0.011, 0.109), (0.04, 0.218), (-0.05, 0.088), (-0.007, 0.101)]
    prism(t, o, -0.0115, 0.0115, m, bev=0.0028, seg=2, sharp=35, panel=(0.0075, -0.0016), M=Tr(0.004, 0, 0.027))


def plate(t, tier):
    """A presentation salver standing on a wire easel: a boss, engraved rings and a gadrooned rim."""
    s = TIERS[tier]["s"] * (1.18 if tier == "Gold" else 1.0)
    m = stand(t, tier, 0.14, 0.105, s=s)
    R = 0.096
    prof = fillet([(0.0, -0.0045, 0), (R - 0.005, -0.0045, 0.002), (R, -0.001, 0.0015), (R, 0.004, 0.0015), (R - 0.004, 0.0062, 0.0012),
                   (R - 0.009, 0.005, 0.001), (R - 0.016, 0.0034, 0), (R - 0.024, 0.0006, 0.003), (R - 0.027, -0.0008, 0.002),
                   (0.05, -0.0012, 0), (0.0492, -0.0022, 0), (0.0484, -0.0012, 0), (0.044, -0.0012, 0), (0.0432, -0.0022, 0), (0.0424, -0.0012, 0),
                   (0.026, -0.0012, 0.001), (0.0235, 0.0018, 0.0015), (0.016, 0.0042, 0.003), (0.008, 0.0068, 0.003), (0.0, 0.0075, 0)])

    def rim(r, z, a):
        return 1.0 + (0.022 * (abs(math.cos(14 * a)) - 0.5) if r > R - 0.0105 else 0.0)

    zc, tilt = 0.105, 11.0
    lathe(t, prof, m, seg=56, M=Tr(0, -0.006, zc) @ RX(tilt) @ FRONT, mod=rim, sharp=32)
    # the easel: two hooks the plate sits in, a rail between them and a prop behind
    for sx in (-1, 1):
        x = sx * 0.045
        sweep(t, spline([(x, -0.05, 0.003), (x, -0.02, 0.004), (x, 0.016, 0.004), (x, 0.024, 0.008), (x, 0.0245, 0.02)], 3), 0.003, m, sides=6)
        sweep(t, spline([(x, -0.05, 0.003), (x, -0.04, 0.05), (x * 0.6, -0.027, 0.105), (0, -0.022, 0.135)], 3), 0.003, m, sides=6)
    sweep(t, [(-0.045, -0.05, 0.003), (0.045, -0.05, 0.003)], 0.003, m, sides=6)
    sweep(t, [(-0.045, 0.016, 0.004), (0.045, 0.016, 0.004)], 0.003, m, sides=6)


def helmet(t, tier):
    """A full-face racing helmet with a dark visor on a short stand."""
    m = stand(t, tier, 0.125, 0.135)
    boss(t, m, 0.046, rf=0.04, rt=0.032)
    ax, ay, az = 0.08, 0.085, 0.082
    nt, nphi, phi_end = 32, 14, 0.72 * math.pi
    zc = 0.044 + az * -math.cos(phi_end) + 0.005
    bm = bmesh.new()
    im, iv, ir = t.mi(m), t.mi("M_Visor"), t.mi("M_Rubber")

    def pos(i, k, scale=1.0, dz=0.0):
        th, ph = 2 * math.pi * i / nt, phi_end * k / nphi
        front = max(0.0, math.cos(th))
        # below the middle the shell runs nearly straight down to the neck
        sp = math.sin(ph) if ph < math.pi / 2 else 1.0 - (1.0 - math.sin(ph)) * 0.4
        x, y, z = ax * math.sin(th) * sp, ay * math.cos(th) * sp, az * math.cos(ph)
        low = smoothstep(ph, 0.52 * math.pi, 0.66 * math.pi)
        y += 0.013 * low * front ** 3 - 0.004 * low * max(0.0, -math.cos(th))
        if math.cos(th) < 0:
            y *= 1.06
        return bm.verts.new((x * scale, y * scale, zc + z + dz))

    def visor(ii, kf):
        if not (7 <= kf <= 10 and -6 <= ii < 6):
            return False
        return not (ii in (-6, 5) and kf in (7, 10))

    top = bm.verts.new((0, 0, zc + az))
    rings = [[pos(i, k) for i in range(nt)] for k in range(1, nphi + 1)]
    rings.append([pos(i, nphi, 0.94, -0.006) for i in range(nt)])
    rings.append([pos(i, nphi, 0.8, 0.0) for i in range(nt)])
    glass = []
    for i in range(nt):
        j = (i + 1) % nt
        ii = (i + nt // 2) % nt - nt // 2
        bm.faces.new((top, rings[0][i], rings[0][j])).material_index = im
        for k in range(len(rings) - 1):
            f = bm.faces.new((rings[k][i], rings[k + 1][i], rings[k + 1][j], rings[k][j]))
            if visor(ii, k + 1):
                f.material_index = iv
                glass.append(f)
            else:
                f.material_index = ir if k == len(rings) - 2 else im
    bm.faces.new(rings[-1][::-1]).material_index = ir
    # the visor sits a little inside the eye port
    c = Vector((0, 0, zc))
    for v in {v for f in glass for v in f.verts}:
        if all(f.material_index == iv for f in v.link_faces):
            v.co = c + (v.co - c) * 0.97
    t.add(bm, None, sharp=34)
    for sx in (-1, 1):
        lathe(t, fillet([(0.0, 0.0, 0), (0.0115, 0.0, 0), (0.0115, 0.003, 0.001), (0.0065, 0.0048, 0.001), (0.0, 0.0048, 0)]), m, seg=12,
              M=Tr(sx * 0.0772, 0.016, zc + 0.006) @ RY(sx * 90))
    # three breathing slots in the chin bar
    for x in (-0.014, 0.0, 0.014):
        block(t, 0.0045, 0.004, zc - 0.0405, zc - 0.0265, "M_Enamel_Black", bev=0.0, x=x, y=ay + 0.0118 - 0.004 * (x / 0.014) ** 2, bottom=True)


def piston(t, tier):
    """A piston on its connecting rod, standing on the big end."""
    s = TIERS[tier]["s"] * (1.12 if tier == "Gold" else 1.0)
    m = stand(t, tier, 0.12, 0.1, s=s)
    block(t, 0.05, 0.034, 0.0, 0.008, m, bev=0.002, seg=2, sharp=40)
    zb = 0.038
    big = fillet([(0.019, -0.012), (0.0315, -0.012), (0.0335, -0.01), (0.0335, 0.01), (0.0315, 0.012), (0.019, 0.012)], 0.001)
    lathe(t, big, m, seg=28, M=Tr(0, 0, zb) @ FRONT, closed=True)
    lathe(t, [(0.0195, -0.0105), (0.0165, -0.0105), (0.0165, 0.0105), (0.0195, 0.0105)], "M_Enamel_Black", seg=28, M=Tr(0, 0, zb) @ FRONT, closed=True)
    # the cap's bolts
    for sx in (-1, 1):
        lathe(t, [(0.0, 0.0), (0.0068, 0.0), (0.0068, 0.052), (0.0052, 0.052), (0.0052, 0.0575), (0.0, 0.0575)], m, seg=6, flat=True,
              M=Tr(sx * 0.0375, 0, 0.011))
        block(t, 0.019, 0.02, zb - 0.006, zb + 0.006, m, bev=0.0015, x=sx * 0.036, bottom=True)
    rod = [(-0.0165, 0.062), (0.0165, 0.062), (0.0095, 0.178), (-0.0095, 0.178)]
    prism(t, rod, -0.0068, 0.0068, m, bev=0.0016, seg=2, sharp=35, panel=(0.0042, -0.0024))
    crown = fillet([(0.0, 0.166, 0), (0.0405, 0.166, 0), (0.0405, 0.157, 0.001), (0.046, 0.157, 0.0015), (0.046, 0.2105, 0),
                    (0.0438, 0.2105, 0), (0.0438, 0.2145, 0), (0.046, 0.2145, 0), (0.046, 0.2195, 0), (0.0438, 0.2195, 0), (0.0438, 0.2235, 0),
                    (0.046, 0.2235, 0), (0.046, 0.2285, 0), (0.0442, 0.2285, 0), (0.0442, 0.2315, 0), (0.046, 0.2315, 0),
                    (0.046, 0.244, 0.002), (0.037, 0.2465, 0.0012), (0.0335, 0.2435, 0.0012), (0.0, 0.2435, 0)])
    lathe(t, crown, m, seg=32, sharp=45)
    pin = [(0.0, -0.0445), (0.0065, -0.0445), (0.0065, -0.0475), (0.0112, -0.0475), (0.0112, 0.0475), (0.0065, 0.0475), (0.0065, 0.0445), (0.0, 0.0445)]
    lathe(t, pin, m, seg=16, M=Tr(0, 0, 0.188) @ FRONT, sharp=45)
    lathe(t, [(0.0112, -0.047), (0.0152, -0.0467), (0.0152, 0.0467), (0.0112, 0.047)], m, seg=16, M=Tr(0, 0, 0.188) @ FRONT, sharp=45)


def gear(t, tier):
    """A spur gear standing on a foot: fourteen teeth, six spokes and a bored hub."""
    s = TIERS[tier]["s"] * (1.16 if tier == "Gold" else 1.0)
    m = stand(t, tier, 0.125, 0.1, s=s)
    boss(t, m, 0.04, rf=0.036, rt=0.02)
    block(t, 0.05, 0.036, 0.036, 0.053, m, bev=0.004, seg=2, sharp=40)
    teeth, Rt, Rr, Ri, zc, hy = 14, 0.087, 0.0715, 0.055, 0.128, 0.0105
    p = 2 * math.pi / teeth
    angs = []
    for k in range(teeth):
        a0 = k * p + math.pi / 2 + p / 2
        angs += [(Rr, a0 - 0.29 * p), (Rt, a0 - 0.15 * p), (Rt, a0 + 0.15 * p), (Rr, a0 + 0.29 * p)]
    bm = bmesh.new()
    n = len(angs)
    O = [[bm.verts.new((r * math.cos(a), y, r * math.sin(a))) for r, a in angs] for y in (-hy, hy)]
    Q = [[bm.verts.new((Ri * math.cos(a), y, Ri * math.sin(a))) for _, a in angs] for y in (-hy, hy)]
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((O[1][i], O[1][j], Q[1][j], Q[1][i]))
        bm.faces.new((O[0][j], O[0][i], Q[0][i], Q[0][j]))
        bm.faces.new((O[0][i], O[0][j], O[1][j], O[1][i]))
        bm.faces.new((Q[0][j], Q[0][i], Q[1][i], Q[1][j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bevel(bm, 0.0013, 1, min_angle=30)
    t.add(bm, m, sharp=50, M=Tr(0, 0, zc))
    spokes(t, m, 6, 0.016, Ri + 0.002, 0.013, 0.009, -0.0055, 0.0055, M=Tr(0, 0, zc), phase=30)
    hub = fillet([(0.0, -0.0135, 0), (0.007, -0.0135, 0), (0.007, -0.0155, 0), (0.02, -0.0155, 0.0015), (0.0225, -0.012, 0.0015), (0.0225, 0.012, 0.0015),
                  (0.02, 0.0155, 0.0015), (0.007, 0.0155, 0), (0.007, 0.0135, 0), (0.0, 0.0135, 0)])
    lathe(t, hub, m, seg=24, M=Tr(0, 0, zc) @ FRONT, sharp=45)


def crown(t, tier):
    """A crown on a velvet cushion: a beaded band set with stones, eight points, four arches and a cut stone on the orb."""
    m = stand(t, tier, 0.16, 0.16, s=1.3)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.138, 0.138, 0.034), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, 0, 0.017), verts=bm.verts)
    bevel(bm, 0.0135, 2)
    for v in bm.verts:
        k = (1 - (v.co.x / 0.069) ** 2) * (1 - (v.co.y / 0.069) ** 2)
        v.co.z += (0.007 * k if v.co.z > 0.017 else 0.0) - 0.002 * (1 - k) * (v.co.z / 0.034)
    drop(bm, lambda f: all(v.co.z < 1e-5 for v in f.verts))
    t.add(bm, "M_Velvet", sharp=60)
    for sx in (-1, 1):
        for sy in (-1, 1):
            ball(t, (sx * 0.067, sy * 0.067, 0.016), 0.0058, m, seg=10, rings=6)
    z0, R = 0.036, 0.06
    band = fillet([(R - 0.0045, z0), (R + 0.0012, z0), (R + 0.0024, z0 + 0.003, 0.0015), (R + 0.0012, z0 + 0.006), (R, z0 + 0.0068, 0),
                   (R, z0 + 0.0232, 0), (R + 0.0012, z0 + 0.024), (R + 0.0024, z0 + 0.027, 0.0015), (R + 0.0012, z0 + 0.03), (R - 0.0045, z0 + 0.03)], 0.0008)
    lathe(t, band, m, seg=32, closed=True)
    zt = z0 + 0.0295
    tall = [(-0.0135, 0.0), (0.0135, 0.0), (0.0165, 0.013), (0.008, 0.028), (0.0125, 0.042), (0.0, 0.064), (-0.0125, 0.042), (-0.008, 0.028), (-0.0165, 0.013)]
    short = [(-0.0095, 0.0), (0.0095, 0.0), (0.007, 0.015), (0.0, 0.03), (-0.007, 0.015)]
    for k in range(8):
        A = RZ(45.0 * k)
        big = k % 2 == 0
        prism(t, tall if big else short, -0.0021, 0.0021, m, bev=0.0009, M=A @ Tr(0, R - 0.0022, zt))
        gem(t, 0.0056, M=A @ Tr(0, R + 0.0002, z0 + 0.015) @ RX(-90), n=4, pav=0.5)
        if big:
            gem(t, 0.0072, M=A @ Tr(0, R - 0.0002, zt + 0.037) @ RX(-90), n=4, pav=0.5)
            arch = spline([(0, R - 0.0022, zt + 0.058), (0, R - 0.002, zt + 0.074), (0, R - 0.018, zt + 0.091), (0, 0.024, zt + 0.096), (0, 0.006, zt + 0.087)], 3)
            sweep(t, arch, 0.0021, m, sides=6, wide=3.2, M=A, across=(1, 0, 0))
        else:
            ball(t, (0, R - 0.0022, zt + 0.0325), 0.0044, m, seg=8, rings=6, M=A)
    lathe(t, spline([(R - 0.005, z0 + 0.026), (R - 0.006, zt + 0.026), (R - 0.02, zt + 0.054), (0.022, zt + 0.068), (0.0, zt + 0.07)], 3), "M_Velvet", seg=24, sharp=60)
    ball(t, (0, 0, zt + 0.092), 0.0115, m, seg=14, rings=8)
    torus(t, 0.0116, 0.0014, m, M=Tr(0, 0, zt + 0.092), seg=16, sides=6)
    gem(t, 0.021, M=Tr(0, 0, zt + 0.1185), n=8)


def gem_trophy(t, tier):
    """One large brilliant in a six-claw setting on a turned stem."""
    m = stand(t, tier, 0.125, 0.125, s=1.42)
    pedestal(t, m, 0.128, rf=0.036, rt=0.0165, rk=0.0165, rn=0.0085)
    lathe(t, fillet([(0.0165, 0.128, 0), (0.021, 0.131, 0.0015), (0.021, 0.136, 0.0015), (0.012, 0.142, 0.002), (0.0, 0.142, 0)]), m, seg=24)
    R, zg = 0.062, 0.198
    claw = spline([(0.012, 0, 0.134), (0.03, 0, 0.147), (0.05, 0, 0.17), (R + 0.0018, 0, zg - 0.006), (R + 0.0022, 0, zg + 0.006), (R - 0.0045, 0, zg + 0.011)], 3)
    rad = [0.0036 - 0.0011 * i / (len(claw) - 1) for i in range(len(claw))]
    for k in range(6):
        sweep(t, claw, rad, m, sides=6, M=RZ(60.0 * k + 30.0))
    for k in range(6):
        gem(t, 0.0042, M=RZ(60.0 * k) @ Tr(0, 0.0212, 0.1335) @ RX(-90), n=4, pav=0.5)
    gem(t, R, M=Tr(0, 0, zg - 0.05 * R / 2), n=8)


def plinth(t):
    """The seat of a trophy not earned yet: a dark wooden plinth, its blank plate dull, dust lying round the empty felt seat."""
    w = 0.125
    block(t, w, w, 0.0, 0.03, "M_WoodDark", bev=0.003)
    block(t, w - 0.024, w - 0.024, 0.03, 0.04, "M_WoodDark", bev=0.0025)
    plaque(t, w * 0.5, 0.015, 0.0155, w / 2, "M_Plinth_Plate")
    bm = bmesh.new()
    seg, h, r, hw = 32, 0.0403, 0.036, (w - 0.024) / 2 - 0.0035
    idust, ifelt = t.mi("M_Dust"), t.mi("M_Felt")
    c = bm.verts.new((0, 0, h + 0.0008))
    ring, rim, sq = [], [], []
    for k in range(seg):
        a = 2 * math.pi * k / seg
        dx, dy = math.cos(a), math.sin(a)
        ring.append(bm.verts.new((dx * r, dy * r, h + 0.0008)))
        rim.append(bm.verts.new((dx * (r + 0.0015), dy * (r + 0.0015), h)))
        q = hw / max(abs(dx), abs(dy))
        sq.append(bm.verts.new((dx * q, dy * q, h)))
    for k in range(seg):
        j = (k + 1) % seg
        bm.faces.new((c, ring[k], ring[j])).material_index = ifelt
        bm.faces.new((ring[k], rim[k], rim[j], ring[j])).material_index = ifelt
        bm.faces.new((rim[k], sq[k], sq[j], rim[j])).material_index = idust
    t.add(bm, None, sharp=30)


SHAPES = {"Cone": cone, "Bowl": bowl, "Urn": urn, "Cup": cup, "Flag": flag, "Star": star, "Wheel": wheel, "Bolt": bolt, "Plate": plate,
          "Helmet": helmet, "Piston": piston, "Gear": gear, "Crown": crown, "Gem": gem_trophy}

# what Achievements.cs asks for, in the order the wall shows them
VARIANTS = [
    ("Cone", "Bronze"), ("Bowl", "Bronze"), ("Flag", "Bronze"), ("Star", "Bronze"), ("Wheel", "Bronze"), ("Bolt", "Bronze"), ("Plate", "Bronze"),
    ("Gear", "Silver"), ("Cone", "Silver"), ("Urn", "Silver"), ("Flag", "Silver"), ("Helmet", "Silver"), ("Wheel", "Silver"),
    ("Bolt", "Gold"), ("Plate", "Gold"), ("Gear", "Gold"), ("Piston", "Gold"), ("Helmet", "Gold"), ("Urn", "Gold"), ("Cup", "Gold"), ("Star", "Gold"),
    ("Gem", "Diamond"), ("Cup", "Diamond"), ("Crown", "Diamond"),
]

COLL = None
OBJS = {}


def finish(t):
    bm = t.bm
    bm.normal_update()
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda k: abs(n[k]))
        for l in f.loops:
            co = l.vert.co
            p = (co.y, co.z) if ax == 0 else (co.x, co.z) if ax == 1 else (co.x, co.y)
            l[uv].uv = (p[0] * 4.0 + 0.5, p[1] * 4.0 + 0.5)
    me = bpy.data.meshes.new(t.name)
    bm.to_mesh(me)
    bm.free()
    for nm in t.mats:
        me.materials.append(MATS[nm])
    ob = bpy.data.objects.new(t.name, me)
    COLL.objects.link(ob)
    mod = ob.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
    mod.keep_sharp = True
    mod.weight = 60
    OBJS[t.name] = ob
    ob["tier"] = t.tier or ""
    return ob


def main():
    global COLL
    bpy.ops.wm.read_factory_settings(use_empty=True)
    COLL = bpy.data.collections.new("Trophies")
    bpy.context.scene.collection.children.link(COLL)
    images = {
        "T_TrophyWood": tex_wood(),
        "T_TrophyMarble": tex_marble("T_TrophyMarble", "#EDEAE3", "#D9D6CF", "#7F8087", "#A9A49A", 21),
        "T_TrophyMarbleBlack": tex_marble("T_TrophyMarbleBlack", "#0B0B0D", "#17171C", "#CFC8B8", "#8C7A52", 33),
    }
    make_materials(images)
    for kind, tier in VARIANTS:
        t = Trophy("Trophy_%s_%s" % (kind, tier), tier)
        SHAPES[kind](t, tier)
        finish(t)
    t = Trophy("Trophy_Plinth")
    plinth(t)
    finish(t)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    for o in COLL.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = COLL.objects[0]
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type="OFF", add_leaf_bones=False, bake_anim=False,
                             path_mode="STRIP", embed_textures=False)
    deps = bpy.context.evaluated_depsgraph_get()
    items, problems = {}, []
    for name, ob in OBJS.items():
        me = ob.evaluated_get(deps).to_mesh()
        me.calc_loop_triangles()
        co = np.array([tuple(v.co) for v in me.vertices])
        lo, hi = co.min(0), co.max(0)
        tier = ob["tier"]
        items[name] = {"tier": tier, "tris": len(me.loop_triangles), "height": round(float(hi[2]), 4),
                       "width": round(float(hi[0] - lo[0]), 4), "depth": round(float(hi[1] - lo[1]), 4),
                       "materials": [s.material.name for s in ob.material_slots]}
        ob.evaluated_get(deps).to_mesh_clear()
        if tier and hi[2] > TIERS[tier]["limit"]:
            problems.append("%s stands %.3f, over %.2f" % (name, hi[2], TIERS[tier]["limit"]))
        if hi[0] - lo[0] > 0.29 or hi[1] - lo[1] > 0.2:
            problems.append("%s footprint %.3f x %.3f" % (name, hi[0] - lo[0], hi[1] - lo[1]))
    rep = {
        "fbx": os.path.relpath(OUT_FBX, BASE).replace("\\", "/"),
        "space": "Unity; each trophy is a root object at the origin, pivot = centre of its base on y = 0, front = +Z",
        "naming": "Trophy_<Kind>_<Tier>; Trophy_Plinth for a slot not earned",
        "tiers": {k: {"metal": v["metal"], "tallest_allowed": v["limit"]} for k, v in TIERS.items()},
        "materials": {k: {"colour": v[0], "smoothness": round(1 - v[1], 2), "metallic": v[2], "texture": v[3]} for k, v in MAT_SPECS.items()},
        "note": "Unity's FBX import gives every material metallic 0: MenuGarage.Props.cs (KitMaterials) sets each one's look by name; "
                "M_Diamond gets the CarParty/Trophy Diamond shader, M_Plinth_Plate the locked slot's tier metal, dulled",
        "tris_total": sum(v["tris"] for v in items.values()),
        "problems": problems,
        "trophies": items,
    }
    with open(OUT_REPORT, "w") as fh:
        json.dump(rep, fh, indent=1)
    print("TROPHIES " + ", ".join("%s %.3f/%d" % (k[7:], v["height"], v["tris"]) for k, v in items.items()))
    print("TROPHIES total tris %d, problems: %s" % (rep["tris_total"], problems or "none"))
    if RENDER_DIR:
        render(RENDER_DIR)


def render(outdir):
    os.makedirs(outdir, exist_ok=True)
    sc = bpy.context.scene
    rows = {"Bronze": [], "Silver": [], "Gold": [], "Diamond": []}
    for name, ob in OBJS.items():
        rows[ob["tier"] or "Diamond"].append(ob)
    for obs in rows.values():
        for i, ob in enumerate(obs):
            ob.location = ((i - (len(obs) - 1) / 2) * 0.255, 0.0, 0.0)
            ob.rotation_euler = (0, 0, math.radians(-16))
    fl = bpy.data.meshes.new("_floor")
    fl.from_pydata([(-3, -3, 0), (3, -3, 0), (3, 3, 0), (-3, 3, 0)], [], [(0, 1, 2, 3)])
    fm = bpy.data.materials.new("_floor")
    fm.diffuse_color = (0.02, 0.018, 0.016, 1)
    fl.materials.append(fm)
    sc.collection.objects.link(bpy.data.objects.new("_floor", fl))
    dm = MATS["M_Diamond"].node_tree.nodes["Principled BSDF"]
    dm.inputs["IOR"].default_value = 2.4
    for key in ("Transmission Weight", "Transmission"):
        if key in dm.inputs:
            dm.inputs[key].default_value = 0.85
    for nm in ("M_WoodDark",):
        MATS[nm].node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.03, 0.02, 0.018, 1)
        for l in list(MATS[nm].node_tree.links):
            MATS[nm].node_tree.links.remove(l) if l.to_socket.name == "Base Color" else None
    w = bpy.data.worlds.new("W")
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"]
    tc, sep, ramp = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeSeparateXYZ"), nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.45, (0.02, 0.02, 0.025, 1)
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.8, (0.8, 0.75, 0.68, 1)
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    nt.links.new(sep.outputs["Z"], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], bg.inputs["Color"])
    sc.world = w
    cd = bpy.data.cameras.new("C")
    cd.sensor_fit = "VERTICAL"
    cd.angle_y = math.radians(13)
    co = bpy.data.objects.new("C", cd)
    sc.collection.objects.link(co)
    sc.camera = co
    sc.render.resolution_x, sc.render.resolution_y = 2000, 500
    sc.render.engine = "BLENDER_EEVEE"
    for loc, e in (((1.2, 1.6, 1.6), 120), ((-1.6, 1.4, 0.9), 70), ((0.2, -0.8, 1.2), 30)):
        lo = bpy.data.objects.new("L", bpy.data.lights.new("L", "AREA"))
        lo.data.energy, lo.data.size = e, 0.8
        lo.location = loc
        lo.rotation_euler = (Vector((0, 0, 0.15)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        sc.collection.objects.link(lo)
    only = ARGV[2].split(",") if len(ARGV) > 2 else list(rows)
    for tier, obs in rows.items():
        if tier not in only:
            continue
        for ob in OBJS.values():
            ob.hide_render = ob not in obs
        top = 0.46 if tier == "Diamond" else 0.37
        cam, tgt = Vector((0.0, 2.3, 0.42)), Vector((0.0, 0.0, top / 2 - 0.01))
        co.matrix_world = Matrix.Translation(cam) @ (tgt - cam).normalized().to_track_quat("-Z", "Y").to_matrix().to_4x4()
        sc.render.filepath = os.path.join(outdir, "trophies_%s.png" % tier.lower())
        bpy.ops.render.render(write_still=True)


main()
