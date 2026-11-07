
"""
Mercedes-Benz W124 sedan, built procedurally for Unity (ARABA_MODELI_TEKNIK.md):

  blender -b --python gen_mercedes_w124.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "mercedes-w124" -> body (+ parts), 4 wheel-*, LampRig.
Then export with export_realcar.py (LampRig stays an empty here; the exporter converts it).
"""
import bpy, bmesh, math, sys
from mathutils import Vector

NAME = "mercedes-w124"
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

mat("CarPaint", (0.26, 0.35, 0.49), 0.35, 0.3)
mat("Cladding", (0.032, 0.045, 0.076), 0.0, 0.7)
mat("Glass", (0.010, 0.018, 0.030), 0.0, 0.05)
mat("Chrome", (0.62, 0.62, 0.64), 1.0, 0.25)
mat("Tire", (0.015, 0.015, 0.015), 0.0, 0.9)
mat("Rim", (0.58, 0.61, 0.64), 0.6, 0.35)
mat("RimDark", (0.02, 0.02, 0.02), 0.0, 0.6)
mat("Trim", (0.012, 0.012, 0.014), 0.0, 0.6)
mat("LensClear", (0.50, 0.55, 0.58), 0.0, 0.1)
mat("LensAmber", (0.90, 0.32, 0.02), 0.0, 0.2)
mat("LensRed", (0.50, 0.02, 0.02), 0.0, 0.2)
mat("LensWhite", (0.75, 0.75, 0.75), 0.0, 0.2)
mat("Underbody", (0.010, 0.010, 0.010), 0.0, 0.9)
mat("Plate", (0.02, 0.02, 0.025), 0.0, 0.5)
mat("GrilleDark", (0.012, 0.012, 0.014), 0.0, 0.6)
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

def box(bm, x0, x1, y0, y1, z0, z1, mi=0):
    x0, x1 = min(x0, x1), max(x0, x1)
    vs = [bm.verts.new(p) for p in [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
                                     (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]]
    for idx in [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]:
        f = bm.faces.new([vs[i] for i in idx])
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
WB_HALF = 1.40          # wheelbase 2.80, axles at y = -1.40 / +1.40
TRACK_HALF = 0.745
WR = 0.316              # wheel radius
WW = 0.098              # half tire width

# ------------------------------------------------------------------ lower body ("tub")
TUB = [  # y, top z, plan scale, crown, y offset of upper rows
    (-2.26, 0.800, 0.90, 0.008, +0.06),
    (-2.17, 0.812, 0.96, 0.010, 0.0),
    (-2.06, 0.830, 0.99, 0.014, 0.0),
    (-1.93, 0.855, 1.00, 0.018, 0.0),
    (-1.55, 0.895, 1.00, 0.024, 0.0),
    (-1.15, 0.935, 1.00, 0.024, 0.0),
    (-0.82, 0.965, 1.00, 0.018, 0.0),
    (-0.30, 0.965, 1.00, 0.000, 0.0),
    (0.24, 0.965, 1.00, 0.000, 0.0),
    (0.80, 0.965, 1.00, 0.000, 0.0),
    (1.28, 0.970, 1.00, 0.000, 0.0),
    (1.70, 0.990, 1.00, 0.010, 0.0),
    (2.10, 1.000, 1.00, 0.014, 0.0),
    (2.30, 0.995, 0.995, 0.012, 0.0),
    (2.38, 0.985, 0.975, 0.010, 0.0),
    (2.49, 0.960, 0.93, 0.008, -0.05),
]
def tub_half(y, zt, s, c, dyu):
    z6 = 0.52 + 0.30 * (zt - 0.05 - 0.52)
    zs = [0.20, 0.20, 0.26, 0.34, 0.50, 0.52, z6, zt - 0.05, zt, zt + 0.5 * c, zt + c]
    xs = [0.0, 0.78, 0.845, 0.867, 0.870, 0.860, 0.868, 0.848, 0.795, 0.795 * 0.55, 0.0]
    return [(x * s, y + (dyu if i >= 6 else 0.0), z) for i, (x, z) in enumerate(zip(xs, zs))]

tub_bm = loft([tub_half(*t) for t in TUB],
              lambda j, k: 2 if j == 0 else (1 if j <= 4 else 0),
              lambda j, k: 1 if j <= 4 else 0)

# wheel arches: boolean-cut four cylinders (the tub is a closed volume, the pocket walls come from the cutter)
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
        cylinder_x(cut_bm, sx * 0.50, sx * 1.02, yc, WR, 0.362)
bmesh.ops.recalc_face_normals(cut_bm, faces=cut_bm.faces)

root = bpy.data.objects.new(NAME, None)
root.empty_display_type = 'PLAIN_AXES'
scene.collection.objects.link(root)

body = new_obj("body", tub_bm, ["CarPaint", "Cladding", "Underbody"], root)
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
CAB = [  # y, roof z, half width at belt, half width at roof
    (-0.85, 0.985, 0.765, 0.745),
    (-0.70, 1.085, 0.780, 0.700),
    (-0.55, 1.180, 0.790, 0.660),
    (-0.42, 1.285, 0.795, 0.625),
    (-0.32, 1.370, 0.797, 0.595),
    (-0.20, 1.398, 0.800, 0.590),
    (0.04, 1.405, 0.800, 0.588),
    (0.30, 1.405, 0.800, 0.586),
    (0.57, 1.403, 0.800, 0.582),
    (0.84, 1.398, 0.800, 0.575),
    (1.00, 1.390, 0.795, 0.565),
    (1.15, 1.360, 0.790, 0.550),
    (1.35, 1.246, 0.780, 0.580),
    (1.55, 1.132, 0.770, 0.640),
    (1.75, 1.018, 0.755, 0.700),
    (1.79, 0.995, 0.750, 0.720),
]
BELT = 0.965
def cab_half(y, zr, hb, hr):
    H = zr - BELT
    t2 = min(0.04 / H, 0.35)
    t3 = min(max(1 - 0.07 / H, 0.5), 0.9)
    wx = lambda t: hb - (hb - hr) * t
    return [(0.0, y, BELT), (hb, y, BELT), (wx(t2), y, BELT + H * t2), (wx(t3), y, BELT + H * t3),
            (hr, y, BELT + H * 0.985), (0.5 * hr, y, zr + 0.012), (0.0, y, zr + 0.022)]

def cab_seg(j, k):
    y0, y1 = CAB[k][0], CAB[k + 1][0]
    if j == 0:
        return 2
    if j == 2 and ((y0 >= -0.55 - 1e-6 and y1 <= 0.04 + 1e-6) or (y0 >= 0.30 - 1e-6 and y1 <= 1.00 + 1e-6)):
        return 1
    if j in (4, 5) and ((y0 >= -0.85 - 1e-6 and y1 <= -0.32 + 1e-6) or (y0 >= 1.15 - 1e-6 and y1 <= 1.79 + 1e-6)):
        return 1
    return 0
cab_bm = loft([cab_half(*c) for c in CAB], cab_seg, lambda j, k: 0)
new_obj("body_cabin", cab_bm, ["CarPaint", "Glass", "Underbody"], body)

# ------------------------------------------------------------------ details (grille, lenses, trim, plates, mirrors...)
DM = ["Chrome", "GrilleDark", "LensClear", "LensAmber", "LensRed", "LensWhite", "Trim", "Plate", "CarPaint", "Underbody"]
mi = DM.index
d = bmesh.new()
YF, YR = -2.20, 2.44          # upper front / rear face planes
# front grille
box(d, -0.275, 0.275, YF - 0.035, YF + 0.015, 0.595, 0.805, mi("Chrome"))
box(d, -0.245, 0.245, YF - 0.045, YF + 0.010, 0.615, 0.780, mi("GrilleDark"))
box(d, -0.009, 0.009, YF - 0.050, YF + 0.010, 0.615, 0.780, mi("Chrome"))
for zc in (0.655, 0.695, 0.735):
    box(d, -0.245, 0.245, YF - 0.048, YF + 0.010, zc, zc + 0.006, mi("Chrome"))
# front plate and intake
box(d, -0.26, 0.26, -2.268, -2.252, 0.29, 0.41, mi("Plate"))
box(d, -0.62, 0.62, -2.268, -2.252, 0.235, 0.285, mi("Trim"))
# rear plate and exhaust
box(d, -0.26, 0.26, YR - 0.004, YR + 0.012, 0.655, 0.775, mi("Plate"))
box(d, 0.50, 0.60, 2.46, 2.50, 0.25, 0.30, mi("Chrome"))
for sx in (1, -1):
    # front: headlamp lens + turn-signal lens
    box(d, sx * 0.31, sx * 0.62, YF - 0.004, YF + 0.012, 0.600, 0.770, mi("LensClear"))
    box(d, sx * 0.62, sx * 0.735, YF - 0.004, YF + 0.012, 0.600, 0.760, mi("LensAmber"))
    # rear lamp lenses: amber top, red middle, white reverse (inboard, bottom)
    box(d, sx * 0.45, sx * 0.77, YR - 0.012, YR + 0.004, 0.715, 0.780, mi("LensAmber"))
    box(d, sx * 0.45, sx * 0.77, YR - 0.012, YR + 0.004, 0.665, 0.715, mi("LensRed"))
    box(d, sx * 0.57, sx * 0.77, YR - 0.012, YR + 0.004, 0.620, 0.665, mi("LensRed"))
    box(d, sx * 0.45, sx * 0.57, YR - 0.012, YR + 0.004, 0.620, 0.665, mi("LensWhite"))
    # door shut lines, rub strip, handles, mirror
    for ys in (-0.82, 0.24, 1.28):
        box(d, sx * 0.862, sx * 0.874, ys - 0.003, ys + 0.003, 0.52, 0.90, mi("Trim"))
    box(d, sx * 0.858, sx * 0.882, -0.95, 1.15, 0.525, 0.600, mi("Trim"))
    box(d, sx * 0.860, sx * 0.880, -0.95, 1.15, 0.600, 0.606, mi("Chrome"))
    box(d, sx * 0.852, sx * 0.882, -0.01, 0.21, 0.775, 0.815, mi("Trim"))
    box(d, sx * 0.852, sx * 0.882, 0.96, 1.18, 0.775, 0.815, mi("Trim"))
    box(d, sx * 0.78, sx * 0.95, -0.64, -0.50, 0.92, 1.03, mi("CarPaint"))
finish(d, 80)
for f in d.faces:
    f.smooth = False
new_obj("body_details", d, DM, body)

# ------------------------------------------------------------------ wheels
PROF = [(-0.080, 0.0), (-0.080, 0.15), (-0.095, 0.205), (-0.098, 0.25), (-0.090, 0.295), (-0.072, 0.316),
        (0.072, 0.316), (0.090, 0.295), (0.098, 0.25), (0.095, 0.205), (0.108, 0.19), (0.113, 0.12),
        (0.110, 0.05), (0.115, 0.04), (0.115, 0.0)]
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
        m = 0 if i < 9 else 1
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
    # ten dark ovals on the wheel cover
    for q in range(10):
        a0 = 2 * math.pi * q / 10
        dl = math.radians(7)
        quad = []
        for r, da in ((0.125, -dl), (0.125, dl), (0.185, dl * 0.8), (0.185, -dl * 0.8)):
            xr = 0.113 - 0.005 * (r - 0.12) / 0.07 + 0.0012
            quad.append(w.verts.new((sx * xr, r * math.cos(a0 + da), r * math.sin(a0 + da))))
        f = w.faces.new(quad)
        f.material_index = 2
        f.normal_update()
        if f.normal.x * sx < 0:
            f.normal_flip()
        f.smooth = False
    ob = new_obj(name, w, ["Tire", "Rim", "RimDark"], root)
    ob.location = (sx * TRACK_HALF, yc, WR)
    return ob

make_wheel("wheel-front-left", +1, -WB_HALF)
make_wheel("wheel-front-right", -1, -WB_HALF)
make_wheel("wheel-back-left", +1, WB_HALF)
make_wheel("wheel-back-right", -1, WB_HALF)

# ------------------------------------------------------------------ LampRig (shells a few mm outside the lenses)
rig = bpy.data.objects.new("LampRig", None)
rig.empty_display_type = 'PLAIN_AXES'
scene.collection.objects.link(rig)
rig.parent = root

def lamp(name, boxes):
    lb = bmesh.new()
    for b in boxes:
        box(lb, *b, 0)
    bmesh.ops.recalc_face_normals(lb, faces=lb.faces)
    new_obj(name, lb, ["LampShell"], rig)

FY = (YF - 0.0115, YF - 0.0045)     # front shell, 4.5-11.5 mm outside the lens front face (YF-0.004)
RY = (YR + 0.0045, YR + 0.0115)
for sx, side in ((1, "L"), (-1, "R")):
    lamp("Headlight_" + side, [(sx * 0.31, sx * 0.62, FY[0], FY[1], 0.600, 0.770)])
    lamp("TurnFront_" + side, [(sx * 0.62, sx * 0.735, FY[0], FY[1], 0.600, 0.760)])
    lamp("Brake_" + side, [(sx * 0.45, sx * 0.77, RY[0], RY[1], 0.665, 0.715), (sx * 0.57, sx * 0.77, RY[0], RY[1], 0.620, 0.665)])
    lamp("TurnRear_" + side, [(sx * 0.45, sx * 0.77, RY[0], RY[1], 0.715, 0.780)])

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
