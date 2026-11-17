# SUPERSEDED: the creature in the game is built by ArtSource/RealCars/gen_creature.py (build_all.sh creature). This is the
# first, low-detail model, kept for reference; running it would write the old model over the new one.
# GECE AVI creature car (half van / half hearse, fused with flesh) -> Assets/_Game/Art/RealCars/creature/creature.fbx
# Follows ArtSource/RealCars/ARABA_MODELI_TEKNIK.md: Blender Z up, front -Y, ground Z=0, metres.
# Run inside Blender:  exec(open(r"...\build_creature.py", encoding="utf-8").read())
import sys, os, math, random, importlib
import bpy, bmesh
from mathutils import Vector, Matrix

BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
HERE = BASE + r"\ArtSource\Party\_build"
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import horror_geo as G
importlib.reload(G)
from horror_geo import Xf, beam, obox, prof_prism, cyl, frame_loft, ring_pts

OUT_DIR = BASE + r"\Assets\_Game\Art\RealCars\creature"
OUT_FBX = OUT_DIR + r"\creature.fbx"
BLEND = BASE + r"\ArtSource\Party\Creature.blend"
EXPORTER = BASE + r"\ArtSource\RealCars\export_realcar.py"

MATDEF = {
    # name: (base colour, roughness, metallic, emission (r,g,b,strength) or None)
    'CarPaint': ((0.62, 0.62, 0.62), 0.55, 0.55, None),      # tinted by the game (almost black in this mode)
    'Flesh': ((0.42, 0.11, 0.13), 0.45, 0.0, None),
    'FleshDark': ((0.17, 0.045, 0.06), 0.5, 0.0, None),
    'Vein': ((0.33, 0.04, 0.12), 0.35, 0.0, None),
    'Bone': ((0.62, 0.58, 0.45), 0.7, 0.0, None),
    'Teeth': ((0.72, 0.66, 0.46), 0.4, 0.0, None),
    'Chain': ((0.2, 0.2, 0.23), 0.5, 0.9, None),
    'Tire': ((0.065, 0.065, 0.065), 0.95, 0.0, None),
    'Rim': ((0.27, 0.15, 0.085), 0.7, 0.6, None),
    'Glass': ((0.035, 0.05, 0.065), 0.1, 0.0, None),
    'Rust': ((0.30, 0.15, 0.08), 0.8, 0.4, None),
    'EyeLens': ((0.5, 0.45, 0.1), 0.2, 0.0, (1.0, 0.85, 0.2, 1.5)),
    'TailLens': ((0.45, 0.04, 0.03), 0.2, 0.0, (0.9, 0.05, 0.02, 0.8)),
    'TurnLens': ((0.5, 0.27, 0.04), 0.2, 0.0, (1.0, 0.5, 0.05, 0.8)),
    'LampShell': ((0.9, 0.9, 0.9), 0.2, 0.0, None),
}
_MATS = {}


def get_mat(name):
    m = _MATS.get(name) or bpy.data.materials.get(name)
    if m:
        _MATS[name] = m
        return m
    col, rough, metal, em = MATDEF[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (col[0], col[1], col[2], 1.0)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if em:
        b.inputs["Emission Color"].default_value = (em[0], em[1], em[2], 1.0)
        b.inputs["Emission Strength"].default_value = em[3]
    m.diffuse_color = (col[0], col[1], col[2], 1.0)
    _MATS[name] = m
    return m


class CB:
    """Minimal multi-material mesh builder with the same .face() interface as arena_lib.MB."""
    def __init__(self):
        self.bm = bmesh.new()
        self.uvl = self.bm.loops.layers.uv.new("UVMap")
        self.vc = {}
        self.mats = []

    def vert(self, p):
        k = (round(p[0], 5), round(p[1], 5), round(p[2], 5))
        v = self.vc.get(k)
        if v is None:
            v = self.bm.verts.new(Vector(p))
            self.vc[k] = v
        return v

    def face(self, pts, mat, hint=None, away=None):
        P = [Vector(p) for p in pts]
        m = len(P)
        n = Vector((0, 0, 0))
        for i in range(m):
            a, b = P[i], P[(i + 1) % m]
            n.x += (a.y - b.y) * (a.z + b.z)
            n.y += (a.z - b.z) * (a.x + b.x)
            n.z += (a.x - b.x) * (a.y + b.y)
        if n.length < 1e-12:
            return None
        flip = False
        if hint is not None:
            flip = n.dot(Vector(hint)) < 0
        elif away is not None:
            c = sum(P, Vector()) / m
            flip = n.dot(c - Vector(away)) < 0
        if flip:
            P.reverse()
        vs = []
        for p in P:
            v = self.vert(p)
            if not vs or vs[-1] is not v:
                vs.append(v)
        if len(vs) > 1 and vs[0] is vs[-1]:
            vs.pop()
        if len(vs) < 3:
            return None
        try:
            f = self.bm.faces.new(vs)
        except ValueError:
            return None
        if mat not in self.mats:
            self.mats.append(mat)
        f.material_index = self.mats.index(mat)
        return f

    def build(self, name, parent=None, loc=(0, 0, 0)):
        bm = self.bm
        bm.normal_update()
        for f in bm.faces:
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            for l in f.loops:
                c = l.vert.co
                u, v = [(c.y, c.z), (c.x, c.z), (c.x, c.y)][ax]
                l[self.uvl].uv = (u, v)
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        for m in self.mats:
            me.materials.append(get_mat(m))
        me.update()
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        ob.location = loc
        if parent is not None:
            ob.parent = parent
        return ob


def new_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.cameras, bpy.data.lights):
        for d in list(coll):
            coll.remove(d)
    _MATS.clear()
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.unit_settings.scale_length = 1.0


# ------------------------------------------------------------------ body shape
# (y, half width, z bottom, z top): front is -Y
KEYS = [(-2.40, 0.84, 0.46, 1.08), (-2.30, 0.92, 0.40, 1.10), (-2.00, 0.99, 0.34, 1.12), (-1.40, 1.00, 0.32, 1.14),
        (-0.90, 1.00, 0.31, 1.16), (-0.55, 0.99, 0.30, 1.58), (-0.20, 0.99, 0.30, 1.84), (1.60, 0.99, 0.30, 1.90),
        (2.15, 0.97, 0.32, 1.86), (2.38, 0.90, 0.38, 1.62)]
RING = [(0.62, 0.0), (0.93, 0.08), (1.0, 0.38), (1.0, 0.68), (0.86, 0.93), (0.45, 1.0),
        (-0.45, 1.0), (-0.86, 0.93), (-1.0, 0.68), (-1.0, 0.38), (-0.93, 0.08), (-0.62, 0.0)]
FRONT_Y, REAR_Y = KEYS[0][0], KEYS[-1][0]


def interp(y, col):
    for a, b in zip(KEYS[:-1], KEYS[1:]):
        if a[0] <= y <= b[0]:
            t = (y - a[0]) / (b[0] - a[0])
            return a[col] + (b[col] - a[col]) * t
    return KEYS[-1][col] if y > 0 else KEYS[0][col]


def top_z(y):
    return interp(y, 3)


def width_at(y):
    return interp(y, 1)


def mat_of(k, i, y):
    if i in (10, 0, 11):
        return 'FleshDark'
    if -0.92 < y < -0.5 and i in (4, 5, 6):
        return 'Glass'
    if -0.5 <= y < 1.75 and i in (3, 7):
        if k % 6 == 0:
            return 'CarPaint'
        if (k, i) in ((9, 3), (13, 7), (15, 3)):
            return 'FleshDark'
        return 'Glass'
    if i in (1, 9) and y < -0.9:
        return 'Flesh'
    if i in (2, 8) and (k % 7) in (2, 3):
        return 'Flesh'
    if y > 1.9 and i in (4, 5, 6) and k % 2 == 0:
        return 'Flesh'
    return 'CarPaint'


def build_shell(cb):
    sts = []
    for a, b in zip(KEYS[:-1], KEYS[1:]):
        for s in range(3):
            t = s / 3.0
            sts.append(tuple(a[c] + (b[c] - a[c]) * t for c in range(4)))
    sts.append(KEYS[-1])
    rings = []
    for si, (y, w, zb, zt) in enumerate(sts):
        h = zt - zb
        ring = []
        for idx, (xf, zf) in enumerate(RING):
            x = xf * w
            z = zb + zf * h
            if zf > 0.05 and 0 < si < len(sts) - 1:
                nx = G._h(si, idx, 1, 5) * 0.035
                if abs(xf) >= 0.99:
                    x -= math.copysign(abs(nx), xf)       # flank vertices only dent inwards (keeps the hull width honest)
                else:
                    x += nx
                z += G._h(si, idx, 2, 5) * 0.045
            ring.append((x, y, z))
        rings.append(ring)
    ys = [s[0] for s in sts]
    n = len(RING)
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        c = sum((Vector(p) for p in r0 + r1), Vector()) / (2 * n)
        ym = (ys[k] + ys[k + 1]) / 2
        for i in range(n):
            j = (i + 1) % n
            cb.face([r0[i], r0[j], r1[j], r1[i]], mat_of(k, i, ym), away=(c.x, c.y, c.z))
    cb.face(rings[0], 'CarPaint', hint=(0, -1, 0))
    cb.face(rings[-1], 'CarPaint', hint=(0, 1, 0))


# ------------------------------------------------------------------ swept tube (z-fight free polylines)
def tube(cb, pts, w, color, lift=0.0):
    """Square-section sweep along a polyline: ONE continuous mesh with mitred joints, so consecutive segments
    never overlap coplanar (separate beam() boxes overlap in a wedge at every bend -> z-fighting).
    w = (width, height); lift moves every point along the section's up axis (stacks crossing tubes apart)."""
    P = [Vector(p) for p in pts]
    n = len(P)
    if n < 2:
        return
    a, b = w[0] / 2.0, w[1] / 2.0
    rings = []
    for i in range(n):
        d0 = (P[i] - P[i - 1]).normalized() if i > 0 else None
        d1 = (P[i + 1] - P[i]).normalized() if i < n - 1 else None
        t = (d0 + d1) if (d0 is not None and d1 is not None) else (d0 if d1 is None else d1)
        t = t.normalized()
        ref = Vector((0, 0, 1)) if abs(t.z) < 0.95 else Vector((1, 0, 0))
        u = t.cross(ref).normalized()
        v = t.cross(u).normalized()
        if v.z < 0:
            u, v = -u, -v
        c = P[i] + v * lift
        rings.append([tuple(c + u * a + v * b), tuple(c - u * a + v * b), tuple(c - u * a - v * b), tuple(c + u * a - v * b)])
    frame_loft(cb, rings, lambda k, i: color, cap_first=color, cap_last=color)


# ------------------------------------------------------------------ face, mouth, eyes
def eye_profile(sx, grow=0.0):
    # slanted slit, inner end low, outer end high; sx=+1 car-left (+X)
    a = [(0.14, 0.89), (0.62, 0.97), (0.62, 1.04), (0.14, 0.96)]
    cx, cz = 0.38, 0.965
    pts = [(cx + (x - cx) * (1 + grow), cz + (z - cz) * (1 + grow * 1.8)) for (x, z) in a]
    return [(sx * x, z) for (x, z) in pts]


def build_face(cb, teeth, eyes):
    fy = FRONT_Y
    # mouth cavity + lips (the "grille" torn open into a toothed mouth)
    obox(cb, (0, fy - 0.006, 0.665), (1.26, 0.02, 0.34), 'FleshDark')
    obox(cb, (0, fy - 0.012, 0.855), (1.34, 0.045, 0.07), 'Flesh')
    obox(cb, (0, fy - 0.012, 0.485), (1.34, 0.045, 0.07), 'Flesh')
    for sx in (-1, 1):
        obox(cb, (sx * 0.65, fy - 0.012, 0.67), (0.06, 0.039, 0.43), 'Flesh')      # 3 mm thinner than the lips: no shared front/back planes
    # teeth: upper row down, lower row up
    rnd = random.Random(21)
    n = 12
    for k in range(n):
        x = -0.58 + 1.16 * k / (n - 1)
        ln = 0.13 + 0.09 * (k % 3 == 1) + 0.03 * rnd.random()
        beam(teeth, (x, fy - 0.02, 0.83), (x * 1.05, fy - 0.05, 0.83 - ln), 0.085, 0.0, 'Teeth')
    for k in range(n - 1):
        x = -0.54 + 1.08 * k / (n - 2)
        ln = 0.09 + 0.07 * (k % 2) + 0.03 * rnd.random()
        beam(teeth, (x, fy - 0.02, 0.50), (x * 1.04, fy - 0.045, 0.50 + ln), 0.07, 0.0, 'Teeth')
    # two big fangs at the corners
    for sx in (-1, 1):
        beam(teeth, (sx * 0.5, fy - 0.02, 0.83), (sx * 0.52, fy - 0.08, 0.50), 0.11, 0.0, 'Teeth')
    # eyes: dark socket plate, lens plate (body part) -- the lamp shells are added separately (LampRig)
    for sx in (-1, 1):
        prof_prism(eyes, eye_profile(sx, 0.35), 'y', fy - 0.0075, fy - 0.0005, 'FleshDark', cap_color='FleshDark')
        prof_prism(eyes, eye_profile(sx), 'y', fy - 0.010, fy + 0.002, 'EyeLens', cap_color='EyeLens')
        # heavy brow bone above each eye
        beam(teeth, (sx * 0.1, fy - 0.025, 1.07), (sx * 0.72, fy - 0.025, 1.16), 0.07, 0.05, 'Bone')


def build_hood_detail(bones, flesh):
    rnd = random.Random(5)
    # roof spines on the centre line
    for k in range(11):
        y = -0.1 + k * 0.2
        zt = top_z(y)
        hgt = 0.22 + 0.2 * (0.5 + 0.5 * math.sin(k * 1.3)) + 0.05 * rnd.random()
        beam(bones, (0, y, zt - 0.04), (0, y + 0.1, zt + hgt), 0.11, 0.0, 'Bone')
    # ribs across the roof
    for y in (0.0, 0.5, 1.0, 1.5, 2.0):
        zt = top_z(y)
        pts = [(-0.45, zt + 0.02), (-0.2, zt + 0.07), (0.2, zt + 0.07), (0.45, zt + 0.02)]
        tube(bones, [(x, y, z) for (x, z) in pts], (0.075, 0.075), 'Bone')
    # thorns along both flanks, swept backwards
    for sx in (-1, 1):
        for k in range(10):
            y = -1.3 + k * 0.33
            w = width_at(y)
            zb = interp(y, 2)
            h = top_z(y) - zb
            z = zb + 0.52 * h
            beam(bones, (sx * (w - 0.01), y, z), (sx * (w + 0.025), y + 0.26, z + 0.03), 0.075, 0.0, 'Bone')
    # fan of bones at the rear roof edge
    for k in range(-2, 3):
        beam(bones, (k * 0.2, 2.2, 1.78), (k * 0.26, 2.52, 1.92 + 0.06 * abs(k)), 0.09, 0.0, 'Bone')
    # fused flesh lumps
    lumps = [(-1.95, 0.32, 0.17, 'Flesh'), (-1.6, -0.3, 0.2, 'FleshDark'), (-1.25, 0.1, 0.14, 'Vein'),
             (0.25, -0.28, 0.16, 'Flesh'), (0.95, 0.3, 0.2, 'FleshDark'), (1.5, -0.2, 0.15, 'Flesh'),
             (1.95, 0.25, 0.17, 'Vein'), (-0.7, 0.28, 0.13, 'Flesh')]
    for (y, x, r, m) in lumps:
        zt = top_z(y) - 0.04
        rings = [ring_pts(x, y, zt, r, 6, rot=y * 20), ring_pts(x, y, zt + r * 0.5, r * 0.9, 6, rot=y * 20 + 10),
                 ring_pts(x, y, zt + r * 0.95, r * 0.45, 6, rot=y * 20 + 20)]
        frame_loft(flesh, rings, lambda k, i, m=m: m, cap_last=m)
    # veins crawling over hood and roof
    paths = []
    for seed in range(7):
        r = random.Random(seed + 40)
        x = (r.random() - 0.5) * 0.7
        y = FRONT_Y + 0.4
        xs = []
        while y < 2.2:
            xs.append(x)
            y += 0.28
            x = max(-0.42, min(0.42, x + (r.random() - 0.5) * 0.25))
        paths.append(xs)
    # keep veins >= GAP apart at every sample: two veins then never run (or cross) almost parallel, which would
    # leave their side walls nearly coplanar and overlapping -> z-fighting (they still cross at steep angles)
    GAP = 0.045
    for i in range(len(paths[0])):
        for s in range(1, len(paths)):
            for _ in range(12):
                hit = [paths[t][i] for t in range(s) if abs(paths[s][i] - paths[t][i]) < GAP - 1e-9]
                if not hit:
                    break
                xt = hit[0]
                sg = 1.0 if paths[s][i] >= xt else -1.0
                nx = xt + sg * GAP
                paths[s][i] = nx if abs(nx) <= 0.42 else xt - sg * GAP
    for seed, xs in enumerate(paths):
        pts = [(x, FRONT_Y + 0.4 + 0.28 * i, top_z(FRONT_Y + 0.4 + 0.28 * i) + 0.003) for i, x in enumerate(xs)]
        # one swept tube per vein; each vein sits on its own 3 mm layer so crossing veins never share a plane
        tube(flesh, pts, (0.036, 0.036), 'Vein', lift=0.003 * seed)


# ------------------------------------------------------------------ chains, exhausts
def chain(cb, pts, w=0.05):
    for k, (a, b) in enumerate(zip(pts[:-1], pts[1:])):
        wd = (w, w * 0.45) if k % 2 == 0 else (w * 0.45, w)
        beam(cb, a, b, wd, wd, 'Chain')


def build_chains(cb):
    for x in (-0.55, 0.0, 0.6):
        y = REAR_Y + 0.04
        pts = [(x, y, 0.62), (x + 0.03, y + 0.05, 0.5), (x + 0.02, y + 0.07, 0.38), (x + 0.07, y + 0.08, 0.27),
               (x + 0.05, y + 0.07, 0.17), (x + 0.1, y + 0.06, 0.1)]
        chain(cb, pts)
    for sx in (-1, 1):
        pts = [(sx * 1.015, -0.75, 0.95), (sx * 1.02, -0.4, 0.78), (sx * 1.02, 0.0, 0.66), (sx * 1.02, 0.5, 0.7),
               (sx * 1.02, 1.0, 0.82), (sx * 1.015, 1.4, 0.96)]
        chain(cb, pts, 0.045)
    # a few chains dangling from the front lip
    for x in (-0.45, 0.45):
        y = FRONT_Y - 0.03
        pts = [(x, y, 0.46), (x * 1.02, y - 0.02, 0.36), (x * 1.04, y - 0.03, 0.27), (x * 1.06, y - 0.02, 0.18)]
        chain(cb, pts, 0.04)


def build_exhaust(cb):
    ex = Xf(cb, G.euler_m(rx=-90))
    for x in (-0.46, 0.46):
        cyl(ex, x, -0.44, 0.075, 2.15, 2.5, 8, 'Rust', top='FleshDark', cap_bottom=False)   # inner end is closed by the collar cap
        cyl(ex, x, -0.44, 0.095, 2.15, 2.2, 8, 'Chain')


# ------------------------------------------------------------------ wheels
def build_wheel(sx):
    # tyre + rim are ONE mesh (a child node under a moved wheel node would get a wrong stray offset from the FBX exporter)
    tire = CB()
    T = Xf(tire, sc=(sx, 1, 1))
    R = T
    n = 16
    prof = [(-0.13, 0.22), (-0.14, 0.30), (-0.10, 0.38), (0.10, 0.38), (0.14, 0.30), (0.13, 0.22)]

    def P(a, r, t):
        return (a, r * math.cos(t), r * math.sin(t))
    for i in range(len(prof)):
        a0, r0 = prof[i]
        a1, r1 = prof[(i + 1) % len(prof)]
        da, dr = a1 - a0, r1 - r0
        for j in range(n):
            t0 = 2 * math.pi * j / n + 0.1
            t1 = 2 * math.pi * (j + 1) / n + 0.1
            tm = (t0 + t1) / 2
            T.face([P(a0, r0, t0), P(a0, r0, t1), P(a1, r1, t1), P(a1, r1, t0)], 'Tire',
                   hint=(-dr, da * math.cos(tm), da * math.sin(tm)))
    # rim: dish disc, wall, back disc, spokes, nuts, spike
    rr = 0.2
    m = 12
    face_pts = [P(0.12, rr, 2 * math.pi * j / m) for j in range(m)]
    back_pts = [P(0.04, rr, 2 * math.pi * j / m) for j in range(m)]
    R.face(face_pts, 'Rim', hint=(1, 0, 0))
    R.face(back_pts, 'Rim', hint=(-1, 0, 0))
    for j in range(m):
        k = (j + 1) % m
        tm = 2 * math.pi * (j + 0.5) / m
        R.face([back_pts[j], back_pts[k], face_pts[k], face_pts[j]], 'Rim', hint=(0, math.cos(tm), math.sin(tm)))
    for j in range(6):
        t = 2 * math.pi * j / 6 + 0.3
        beam(R, (0.11, 0, 0), (0.112, 0.19 * math.cos(t), 0.19 * math.sin(t)), 0.04, 0.04, 'Rust')
    for j in range(5):
        t = 2 * math.pi * j / 5
        beam(R, (0.125, 0.1 * math.cos(t), 0.1 * math.sin(t)), (0.14, 0.1 * math.cos(t), 0.1 * math.sin(t)), 0.035, 0.03, 'Chain')
    beam(R, (0.12, 0, 0), (0.14, 0, 0), 0.08, 0.0, 'Bone', cap0=False)     # base sits on the rim disc: no hidden back cap
    return tire


# ------------------------------------------------------------------ lamp shells (LampRig)
def lamp_shell(cb, name, prof, axis, a0, a1):
    prof_prism(cb, prof, axis, a0, a1, 'LampShell', cap_color='LampShell')


def main():
    new_scene()
    root = bpy.data.objects.new("creature", None)
    root.empty_display_type = 'ARROWS'
    bpy.context.scene.collection.objects.link(root)

    shell, teeth, eyes, bones, flesh, chains, exh = CB(), CB(), CB(), CB(), CB(), CB(), CB()
    build_shell(shell)
    build_face(shell, teeth, eyes)
    build_hood_detail(bones, flesh)
    build_chains(chains)
    build_exhaust(exh)

    # ---- lamps: shells (LampRig) a few mm outside the real lens plates that stay in the body
    fy = FRONT_Y
    ry = REAR_Y
    lamps = {}
    for sx, side in ((1, 'L'), (-1, 'R')):
        turn_f = [(sx * 0.70, 0.56), (sx * 0.77, 0.56), (sx * 0.77, 0.70), (sx * 0.70, 0.70)]
        brake = [(sx * 0.55, 0.82), (sx * 0.86, 0.82), (sx * 0.86, 1.16), (sx * 0.55, 1.16)]
        turn_r = [(sx * 0.70, 0.58), (sx * 0.84, 0.58), (sx * 0.84, 0.72), (sx * 0.70, 0.72)]
        for key, prof, y0, y1 in (('Headlight_', eye_profile(sx), fy - 0.0185, fy - 0.0125),
                                  ('TurnFront_', turn_f, fy - 0.0185, fy - 0.0125),
                                  ('Brake_', brake, ry + 0.012, ry + 0.0185),
                                  ('TurnRear_', turn_r, ry + 0.012, ry + 0.0185)):
            cb = CB()
            prof_prism(cb, prof, 'y', y0, y1, 'LampShell', cap_color='LampShell')
            lamps[key + side] = cb
        prof_prism(eyes, turn_f, 'y', fy - 0.010, fy + 0.002, 'TurnLens', cap_color='TurnLens')
        prof_prism(eyes, brake, 'y', ry - 0.002, ry + 0.010, 'TailLens', cap_color='TailLens')
        prof_prism(eyes, turn_r, 'y', ry - 0.002, ry + 0.010, 'TurnLens', cap_color='TurnLens')

    body = shell.build("body", parent=root)
    for name, cb in (("body_teeth", teeth), ("body_eyes", eyes), ("body_bones", bones), ("body_flesh", flesh),
                     ("body_chains", chains), ("body_exhaust", exh)):
        cb.build(name, parent=body)

    WZ = 0.38
    WX = 0.9
    for fb, y in (('front', -1.55), ('back', 1.45)):
        for side, sx in (('left', 1), ('right', -1)):
            tire = build_wheel(sx)
            tire.build("wheel-%s-%s" % (fb, side), parent=root, loc=(sx * WX, y, WZ))

    rig = bpy.data.objects.new("LampRig", None)
    rig.empty_display_type = 'PLAIN_AXES'
    bpy.context.scene.collection.objects.link(rig)
    rig.parent = root
    for name, cb in lamps.items():
        cb.build(name, parent=rig)
    bpy.context.view_layer.update()
    return root


def stats():
    out = {}
    tot = 0
    for o in bpy.data.objects:
        if o.type == 'MESH':
            t = sum(len(p.vertices) - 2 for p in o.data.polygons)
            out[o.name] = t
            tot += t
    return out, tot


def export():
    os.makedirs(OUT_DIR, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=False)      # source .blend first: the exporter rewrites LampRig
    old = sys.argv
    sys.argv = ["blender", "--", "creature", OUT_FBX]
    try:
        exec(compile(open(EXPORTER, encoding="utf-8").read(), EXPORTER, "exec"), {"__name__": "__main__"})
    finally:
        sys.argv = old
    return os.path.getsize(OUT_FBX)


if globals().get("RUN_MAIN", True):
    root = main()
    per, total = stats()
    result = {"tris_total": total, "tris": per}
    if globals().get("RUN_EXPORT", True):
        result["fbx_bytes"] = export()
