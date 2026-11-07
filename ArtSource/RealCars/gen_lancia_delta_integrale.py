
"""
Lancia Delta HF Integrale (Evoluzione), built procedurally for Unity (ARABA_MODELI_TEKNIK.md):

  blender -b --python gen_lancia_delta_integrale.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "lancia-delta-integrale" -> body (+ body_cabin,
body_details), 4 wheel-*, LampRig. Export with export_realcar.py.
"""
import bpy, bmesh, math, sys
from mathutils import Vector

NAME = "lancia-delta-integrale"
OUT = sys.argv[sys.argv.index("--") + 1]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0

# ------------------------------------------------------------------ materials
M = {}
def mat(name, rgb, metal=0.0, rough=0.5):
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    b = m.node_tree.nodes.get("Principled BSDF") if m.node_tree else None
    if b:
        b.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
        b.inputs["Metallic"].default_value = metal
        b.inputs["Roughness"].default_value = rough
    m.diffuse_color = (rgb[0], rgb[1], rgb[2], 1.0)
    m.metallic = metal
    m.roughness = rough
    M[name] = m

mat("CarPaint", (0.21, 0.33, 0.48), 0.35, 0.3)
mat("Glass", (0.008, 0.015, 0.026), 0.0, 0.05)
mat("Chrome", (0.62, 0.62, 0.64), 1.0, 0.25)
mat("Tire", (0.015, 0.015, 0.015), 0.0, 0.9)
mat("Rim", (0.60, 0.62, 0.64), 0.6, 0.35)
mat("RimDark", (0.02, 0.02, 0.02), 0.0, 0.6)
mat("Trim", (0.012, 0.012, 0.014), 0.0, 0.6)
mat("LensClear", (0.50, 0.55, 0.58), 0.0, 0.1)
mat("LensAmber", (0.90, 0.32, 0.02), 0.0, 0.2)
mat("LensRed", (0.50, 0.02, 0.02), 0.0, 0.2)
mat("LensWhite", (0.75, 0.75, 0.75), 0.0, 0.2)
mat("Underbody", (0.010, 0.010, 0.010), 0.0, 0.9)
mat("GrilleDark", (0.012, 0.012, 0.014), 0.0, 0.6)
mat("GrilleRed", (0.55, 0.02, 0.03), 0.0, 0.4)
mat("Badge", (0.03, 0.07, 0.20), 0.3, 0.4)
mat("BadgeGold", (0.90, 0.62, 0.05), 0.5, 0.3)
mat("LampShell", (0.5, 0.5, 0.5), 0.0, 0.5)

# ------------------------------------------------------------------ helpers
def new_obj(name, bm, mats, parent=None):
    me = bpy.data.meshes.new(name + "_mesh")
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(M[m])
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    if parent:
        ob.parent = parent
    return ob

FACES = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]

def hexa(bm, x0, x1, y0, y1, zb0, zb1, zt0, zt1, mi=0):
    x0, x1 = min(x0, x1), max(x0, x1)
    vs = [bm.verts.new(p) for p in [(x0, y0, zb0), (x1, y0, zb0), (x1, y1, zb1), (x0, y1, zb1),
                                     (x0, y0, zt0), (x1, y0, zt0), (x1, y1, zt1), (x0, y1, zt1)]]
    for idx in FACES:
        f = bm.faces.new([vs[i] for i in idx])
        f.material_index = mi

def box(bm, x0, x1, y0, y1, z0, z1, mi=0):
    hexa(bm, x0, x1, y0, y1, z0, z0, z1, z1, mi)

def cyl_y(bm, xc, zc, r, y0, y1, N=12, mi=0):
    a = [bm.verts.new((xc + r * math.cos(2 * math.pi * i / N), y0, zc + r * math.sin(2 * math.pi * i / N))) for i in range(N)]
    b = [bm.verts.new((xc + r * math.cos(2 * math.pi * i / N), y1, zc + r * math.sin(2 * math.pi * i / N))) for i in range(N)]
    for i in range(N):
        f = bm.faces.new((a[i], a[(i + 1) % N], b[(i + 1) % N], b[i]))
        f.material_index = mi
    for ring in (a, b):
        f = bm.faces.new(ring)
        f.material_index = mi

def finish(bm, angle=38):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = True
    lim = math.radians(angle)
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > lim:
            e.smooth = False

def loft(stations, seg_mat, cap_mat):
    bm = bmesh.new()
    rings = []
    for half in stations:
        n = len(half) - 1
        R = [bm.verts.new(p) for p in half]
        L = [None] * (n + 1)
        L[0], L[n] = R[0], R[n]
        for i in range(1, n):
            L[i] = bm.verts.new((-half[i][0], half[i][1], half[i][2]))
        rings.append((R, L))
    for k in range(len(rings) - 1):
        (R0, L0), (R1, L1) = rings[k], rings[k + 1]
        for j in range(len(R0) - 1):
            f = bm.faces.new((R0[j], R0[j + 1], R1[j + 1], R1[j]))
            f.material_index = seg_mat(j, k)
            f = bm.faces.new((L0[j + 1], L0[j], L1[j], L1[j + 1]))
            f.material_index = seg_mat(j, k)
    for k in (0, len(rings) - 1):
        R, L = rings[k]
        for j in range(len(R) - 1):
            vs = list(dict.fromkeys((R[j], R[j + 1], L[j + 1], L[j])))
            if len(vs) >= 3:
                f = bm.faces.new(vs)
                f.material_index = cap_mat(j, k)
    finish(bm)
    return bm

# ------------------------------------------------------------------ dimensions
WB_HALF = 1.245         # wheelbase 2.49
TRACK_HALF = 0.750      # track 1.50
WR = 0.305              # wheel radius (205/50 R15)

# ------------------------------------------------------------------ lower body ("tub": bumpers, hood, flared wings, belt)
ZB = 0.17
TUB = [  # y, top z, half width, crown
    (-1.950, 0.460, 0.850, 0.000),
    (-1.905, 0.470, 0.885, 0.000),
    (-1.865, 0.470, 0.890, 0.000),
    (-1.852, 0.655, 0.885, 0.004),
    (-1.700, 0.692, 0.890, 0.010),
    (-1.400, 0.765, 0.890, 0.018),
    (-1.100, 0.838, 0.885, 0.022),
    (-0.880, 0.892, 0.870, 0.020),
    (-0.730, 0.925, 0.835, 0.010),
    (-0.300, 0.925, 0.832, 0.000),
    (0.300, 0.925, 0.832, 0.000),
    (0.730, 0.925, 0.835, 0.000),
    (0.880, 0.930, 0.870, 0.000),
    (1.100, 0.940, 0.885, 0.000),
    (1.500, 0.940, 0.890, 0.006),
    (1.800, 0.950, 0.890, 0.008),
    (1.865, 0.945, 0.885, 0.006),
    (1.875, 0.545, 0.885, 0.003),
    (1.915, 0.530, 0.870, 0.000),
    (1.950, 0.520, 0.835, 0.000),
]

def tub_half(y, zt, W, c):
    h = zt - ZB
    return [(0.0, y, ZB), (0.82 * W, y, ZB), (0.96 * W, y, ZB + 0.10 * h), (W, y, ZB + 0.32 * h),
            (W, y, ZB + 0.74 * h), (0.975 * W, y, zt - 0.045), (0.90 * W, y, zt),
            (0.50 * W, y, zt + 0.5 * c), (0.0, y, zt + c)]

def tub_at(y):
    for i in range(len(TUB) - 1):
        a, b = TUB[i], TUB[i + 1]
        if a[0] <= y <= b[0]:
            t = (y - a[0]) / (b[0] - a[0]) if b[0] > a[0] else 0.0
            return tuple(a[k] + (b[k] - a[k]) * t for k in (1, 2, 3))
    return TUB[-1][1:]

def side_x(y):
    return tub_at(y)[1]

def hood_z(y, x=0.0):
    zt, W, c = tub_at(y)
    x = abs(x)
    if x <= 0.5 * W:
        return zt + c * (1 - x / W)
    return zt + 0.5 * c * max(0.0, 1 - (x - 0.5 * W) / (0.4 * W))

tub_bm = loft([tub_half(*t) for t in TUB],
              lambda j, k: 2 if j == 0 else 0,
              lambda j, k: 0)

def cylinder_x(bm, x0, x1, yc, zc, R, N=40):
    a = [bm.verts.new((x0, yc + R * math.cos(2 * math.pi * i / N), zc + R * math.sin(2 * math.pi * i / N))) for i in range(N)]
    b = [bm.verts.new((x1, yc + R * math.cos(2 * math.pi * i / N), zc + R * math.sin(2 * math.pi * i / N))) for i in range(N)]
    for i in range(N):
        bm.faces.new((a[i], a[(i + 1) % N], b[(i + 1) % N], b[i]))
    bm.faces.new(a)
    bm.faces.new(b)

cut_bm = bmesh.new()
for sx in (1, -1):
    for yc in (-WB_HALF, WB_HALF):
        cylinder_x(cut_bm, sx * 0.50, sx * 1.05, yc, WR, 0.375)
bmesh.ops.recalc_face_normals(cut_bm, faces=cut_bm.faces)

root = bpy.data.objects.new(NAME, None)
root.empty_display_type = 'PLAIN_AXES'
scene.collection.objects.link(root)

body = new_obj("body", tub_bm, ["CarPaint", "Glass", "Underbody"], root)
cutter = new_obj("cutter", cut_bm, ["Underbody"])
mod = body.modifiers.new("arches", 'BOOLEAN')
mod.operation = 'DIFFERENCE'
mod.object = cutter
mod.solver = 'EXACT'
try:
    mod.material_mode = 'TRANSFER'
except Exception as e:
    print("material_mode not set:", e)
bpy.context.view_layer.update()
dg = bpy.context.evaluated_depsgraph_get()
new_me = bpy.data.meshes.new_from_object(body.evaluated_get(dg))
old_me = body.data
body.modifiers.remove(mod)
body.data = new_me
bpy.data.objects.remove(cutter)
bpy.data.meshes.remove(old_me)
new_me.name = "body_mesh"
bm = bmesh.new()
bm.from_mesh(new_me)
finish(bm)
bm.to_mesh(new_me)
bm.free()
print("body materials:", [m.name for m in new_me.materials], "polys:", len(new_me.polygons))

# ------------------------------------------------------------------ greenhouse
BELT = 0.925
CAB = [  # y, roof z, half width at belt, half width at roof
    (-0.730, 0.940, 0.748, 0.725),
    (-0.620, 1.052, 0.748, 0.690),
    (-0.500, 1.175, 0.748, 0.655),
    (-0.400, 1.277, 0.748, 0.625),
    (-0.310, 1.352, 0.748, 0.605),
    (-0.220, 1.375, 0.748, 0.600),
    (0.270, 1.382, 0.748, 0.598),
    (0.340, 1.382, 0.748, 0.597),
    (0.900, 1.381, 0.748, 0.592),
    (0.950, 1.380, 0.748, 0.590),
    (1.100, 1.377, 0.748, 0.588),
    (1.220, 1.362, 0.748, 0.585),
    (1.350, 1.272, 0.748, 0.600),
    (1.550, 1.150, 0.748, 0.640),
    (1.750, 1.030, 0.748, 0.690),
    (1.800, 0.995, 0.748, 0.710),
]
WIN = [(-0.50, 0.27), (0.34, 0.90), (0.95, 1.22)]

def cab_half(y, zr, hb, hr):
    H = zr - BELT
    t2 = min(0.04 / H, 0.35)
    t3 = min(max(1 - 0.07 / H, 0.5), 0.9)
    wx = lambda t: hb - (hb - hr) * t
    return [(0.0, y, BELT), (hb, y, BELT), (wx(t2), y, BELT + H * t2), (wx(t3), y, BELT + H * t3),
            (hr, y, BELT + H * 0.985), (0.5 * hr, y, zr + 0.012), (0.0, y, zr + 0.022)]

def cab_seg(j, k):
    y0, y1 = CAB[k][0], CAB[k + 1][0]
    e = 1e-6
    if j == 0:
        return 2
    in_win = any(y0 >= a - e and y1 <= b + e for a, b in WIN)
    pill = y0 >= -0.50 - e and y1 <= 1.22 + e
    if j == 1:
        return 3 if pill else 0
    if j == 2:
        return 1 if in_win else (3 if pill else 0)
    if j == 3:
        return 3 if pill else 0
    if y1 <= -0.31 + e or y0 >= 1.22 - e:
        return 1
    return 0

cab_bm = loft([cab_half(*c) for c in CAB], cab_seg, lambda j, k: 0)
new_obj("body_cabin", cab_bm, ["CarPaint", "Glass", "Underbody", "Trim"], body)

# ------------------------------------------------------------------ details
DM = ["Chrome", "GrilleDark", "GrilleRed", "LensClear", "LensAmber", "LensRed", "LensWhite", "Trim", "CarPaint",
      "Underbody", "Badge", "BadgeGold"]
mi = DM.index
d = bmesh.new()
YF, YB, YR, YB2 = -1.860, -1.950, 1.870, 1.950

# front grille (two red-edged panels, chrome frame, badge)
box(d, -0.400, 0.400, YF - 0.012, YF + 0.012, 0.490, 0.640, mi("Chrome"))
for sx in (1, -1):
    box(d, sx * 0.020, sx * 0.385, YF - 0.014, YF + 0.012, 0.498, 0.632, mi("GrilleRed"))
    box(d, sx * 0.030, sx * 0.372, YF - 0.016, YF + 0.012, 0.508, 0.622, mi("GrilleDark"))
box(d, -0.018, 0.018, YF - 0.018, YF + 0.012, 0.490, 0.640, mi("Chrome"))
box(d, -0.035, 0.035, YF - 0.022, YF + 0.010, 0.585, 0.640, mi("Badge"))
box(d, -0.300, -0.220, YF - 0.018, YF + 0.012, 0.545, 0.585, mi("BadgeGold"))

# front bumper openings
box(d, -0.39, 0.39, YB - 0.003, YB + 0.010, 0.31, 0.43, mi("GrilleDark"))
box(d, -0.39, 0.39, YB - 0.003, YB + 0.010, 0.18, 0.29, mi("GrilleDark"))
for sx in (1, -1):
    # four round headlamps in a black housing
    box(d, sx * 0.405, sx * 0.745, YF - 0.0025, YF + 0.012, 0.478, 0.655, mi("Trim"))
    for xc in (0.50, 0.66):
        cyl_y(d, sx * xc, 0.57, 0.074, YF - 0.004, YF + 0.012, 14, mi("LensClear"))
    # bumper: side intakes, turn lens, fog lamp
    box(d, sx * 0.43, sx * 0.66, YB - 0.003, YB + 0.010, 0.35, 0.43, mi("GrilleDark"))
    box(d, sx * 0.66, sx * 0.80, YB - 0.004, YB + 0.010, 0.35, 0.43, mi("LensAmber"))
    box(d, sx * 0.54, sx * 0.69, YB - 0.003, YB + 0.010, 0.20, 0.30, mi("Trim"))
    box(d, sx * 0.555, sx * 0.675, YB - 0.005, YB + 0.010, 0.212, 0.288, mi("LensClear"))
    # hood louvres
    for (xa, xb, y0, y1) in ((0.05, 0.37, -1.52, -1.30), (0.53, 0.67, -1.62, -1.50)):
        z0 = hood_z(y0, 0.5 * (xa + xb))
        z1 = hood_z(y1, 0.5 * (xa + xb))
        hexa(d, sx * xa, sx * xb, y0, y1, z0 - 0.02, z1 - 0.02, z0 + 0.006, z1 + 0.006, mi("GrilleDark"))
    # rear lamp lenses (red / amber / reverse white / red), exhaust side handled below
    box(d, sx * 0.64, sx * 0.775, YR - 0.010, YR + 0.008, 0.745, 0.820, mi("LensRed"))
    box(d, sx * 0.64, sx * 0.775, YR - 0.010, YR + 0.008, 0.675, 0.745, mi("LensAmber"))
    box(d, sx * 0.64, sx * 0.775, YR - 0.010, YR + 0.008, 0.625, 0.675, mi("LensWhite"))
    box(d, sx * 0.64, sx * 0.775, YR - 0.010, YR + 0.008, 0.560, 0.625, mi("LensRed"))
    # door shut lines
    for ys in (-0.73, 0.28, 1.23):
        w = side_x(ys)
        box(d, sx * (w - 0.015), sx * (w + 0.003), ys - 0.003, ys + 0.003, 0.30, 0.90, mi("Trim"))
    # door handles
    for (ya, yb) in ((0.05, 0.21), (1.02, 1.18)):
        w = side_x(0.5 * (ya + yb))
        box(d, sx * (w - 0.014), sx * (w + 0.020), ya, yb, 0.78, 0.85, mi("Trim"))
    # front side repeater
    w = side_x(-0.86)
    box(d, sx * (w - 0.020), sx * (w + 0.006), -0.90, -0.82, 0.76, 0.80, mi("LensAmber"))
    # mirror
    box(d, sx * 0.74, sx * 0.78, -0.58, -0.45, 0.92, 0.96, mi("Trim"))
    box(d, sx * 0.77, sx * 0.89, -0.62, -0.40, 0.93, 1.03, mi("CarPaint"))
    # roof spoiler end plates
    box(d, sx * 0.484, sx * 0.500, 1.16, 1.60, 1.300, 1.400, mi("CarPaint"))

# roof spoiler blade
hexa(d, -0.50, 0.50, 1.16, 1.60, 1.352, 1.364, 1.388, 1.400, mi("CarPaint"))
# exhaust tip (car's right side), rear bumper trim
cyl_y(d, -0.595, 0.26, 0.036, 1.90, 1.958, 10, mi("Chrome"))
box(d, -0.80, 0.80, YB2 - 0.003, YB2 + 0.006, 0.18, 0.26, mi("Trim"))
box(d, -0.035, 0.035, YR - 0.004, YR + 0.008, 0.830, 0.880, mi("Badge"))
finish(d, 80)
for f in d.faces:
    f.smooth = False
new_obj("body_details", d, DM, body)

# ------------------------------------------------------------------ wheels
PROF = [(-0.070, 0.0), (-0.070, 0.190), (-0.095, 0.215), (-0.100, 0.255), (-0.092, 0.292), (-0.070, 0.305),
        (0.070, 0.305), (0.092, 0.292), (0.100, 0.255), (0.095, 0.215), (0.082, 0.192), (0.088, 0.185),
        (0.090, 0.165), (0.090, 0.0)]
def make_wheel(name, sx, yc):
    N = 28
    w = bmesh.new()
    rings = []
    for x, r in PROF:
        if r < 1e-6:
            rings.append([w.verts.new((sx * x, 0.0, 0.0))])
        else:
            rings.append([w.verts.new((sx * x, r * math.cos(2 * math.pi * k / N), r * math.sin(2 * math.pi * k / N))) for k in range(N)])
    for i in range(len(PROF) - 1):
        a, b = rings[i], rings[i + 1]
        m = 0 if i < 10 else 1
        for k in range(N):
            k2 = (k + 1) % N
            if len(a) == 1:
                vs = (a[0], b[k], b[k2])
            elif len(b) == 1:
                vs = (a[k], a[k2], b[0])
            else:
                vs = (a[k], a[k2], b[k2], b[k])
            f = w.faces.new(vs)
            f.material_index = m
    bmesh.ops.recalc_face_normals(w, faces=w.faces)
    for f in w.faces:
        f.smooth = True
    for e in w.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(35):
            e.smooth = False
    xr = 0.090 + 0.0012
    def add_poly(pts, mi_):
        f = w.faces.new([w.verts.new(p) for p in pts])
        f.material_index = mi_
        f.normal_update()
        if f.normal.x * sx < 0:
            f.normal_flip()
        f.smooth = False
    # twelve round holes in the steel-look wheel face
    for q in range(12):
        a0 = 2 * math.pi * q / 12
        cy, cz = 0.125 * math.cos(a0), 0.125 * math.sin(a0)
        add_poly([(sx * xr, cy + 0.024 * math.cos(2 * math.pi * t / 8), cz + 0.024 * math.sin(2 * math.pi * t / 8)) for t in range(8)], 2)
    # centre cap
    add_poly([(sx * xr, 0.032 * math.cos(2 * math.pi * t / 10), 0.032 * math.sin(2 * math.pi * t / 10)) for t in range(10)], 3)
    ob = new_obj(name, w, ["Tire", "Rim", "RimDark", "Badge"], root)
    ob.location = (sx * TRACK_HALF, yc, WR)
    return ob

make_wheel("wheel-front-left", +1, -WB_HALF)
make_wheel("wheel-front-right", -1, -WB_HALF)
make_wheel("wheel-back-left", +1, WB_HALF)
make_wheel("wheel-back-right", -1, WB_HALF)

# ------------------------------------------------------------------ LampRig (shells 4.5-11.5 mm outside the lenses)
rig = bpy.data.objects.new("LampRig", None)
rig.empty_display_type = 'PLAIN_AXES'
scene.collection.objects.link(rig)
rig.parent = root

def lamp(name, shapes):
    lb = bmesh.new()
    for s in shapes:
        if s[0] == "box":
            box(lb, *s[1:], 0)
        else:
            cyl_y(lb, *s[1:], 0)
    bmesh.ops.recalc_face_normals(lb, faces=lb.faces)
    new_obj(name, lb, ["LampShell"], rig)

FY = (YF - 0.0115, YF - 0.0085)   # headlamp shells: lens front is YF-0.004 -> 4.5-7.5 mm outside
BY = (YB - 0.0115, YB - 0.0085)   # bumper lens front is YB-0.004/-0.005
RY = (YR + 0.0125, YR + 0.0155)   # rear lens front is YR+0.008
for sx, side in ((1, "L"), (-1, "R")):
    lamp("Headlight_" + side, [("cyl", sx * 0.50, 0.57, 0.074, FY[0], FY[1], 14), ("cyl", sx * 0.66, 0.57, 0.074, FY[0], FY[1], 14)])
    lamp("TurnFront_" + side, [("box", sx * 0.66, sx * 0.80, BY[0] - 0.001, BY[1] - 0.001, 0.35, 0.43)])
    lamp("Brake_" + side, [("box", sx * 0.64, sx * 0.775, RY[0], RY[1], 0.745, 0.820),
                           ("box", sx * 0.64, sx * 0.775, RY[0], RY[1], 0.560, 0.625)])
    lamp("TurnRear_" + side, [("box", sx * 0.64, sx * 0.775, RY[0], RY[1], 0.675, 0.745)])

# ------------------------------------------------------------------ z-fighting: pull overlapping coplanar faces 3 mm apart
import os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import realcar_zfix
realcar_zfix.resolve(root)

# ------------------------------------------------------------------ report + save
mn = Vector((1e9, 1e9, 1e9))
mx = Vector((-1e9, -1e9, -1e9))
tris = 0
for ob in root.children_recursive:
    if ob.type != 'MESH' or ob.parent == rig:
        continue
    tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
    for v in ob.data.vertices:
        w = ob.matrix_world @ v.co
        for i in range(3):
            mn[i] = min(mn[i], w[i])
            mx[i] = max(mx[i], w[i])
print("BBOX", tuple(round(c, 3) for c in mn), tuple(round(c, 3) for c in mx), "TRIS", tris)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print("SAVED", OUT)
