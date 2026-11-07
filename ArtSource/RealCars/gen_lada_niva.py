"""
Lada Niva 3-door (VAZ-2121, reference: a/b/c/d.jpeg), built procedurally for Unity (ARABA_MODELI_TEKNIK.md):

  blender -b --python gen_lada_niva.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "lada-niva" -> body (+ body_cabin, body_details),
4 wheel-*, LampRig (Headlight_L/R, Brake_L/R, TurnFront_L/R, TurnRear_L/R).
Then export with export_realcar.py (LampRig stays an empty here; the exporter converts it).
"""
import bpy, bmesh, math, sys
from mathutils import Vector

NAME = "lada-niva"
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

mat("CarPaint", (0.50, 0.62, 0.78), 0.35, 0.3)
mat("Glass", (0.020, 0.040, 0.065), 0.0, 0.05)
mat("Chrome", (0.62, 0.62, 0.64), 1.0, 0.25)
mat("Tire", (0.015, 0.015, 0.015), 0.0, 0.9)
mat("Rim", (0.62, 0.64, 0.66), 0.6, 0.35)
mat("RimDark", (0.02, 0.03, 0.07), 0.0, 0.6)
mat("Trim", (0.012, 0.012, 0.014), 0.0, 0.6)
mat("LensClear", (0.55, 0.58, 0.60), 0.0, 0.1)
mat("LensAmber", (0.90, 0.32, 0.02), 0.0, 0.2)
mat("LensRed", (0.50, 0.02, 0.02), 0.0, 0.2)
mat("LensWhite", (0.75, 0.75, 0.75), 0.0, 0.2)
mat("Underbody", (0.010, 0.010, 0.010), 0.0, 0.9)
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

DM = ["Chrome", "GrilleDark", "LensClear", "LensAmber", "LensRed", "LensWhite", "Trim", "Glass", "CarPaint", "Underbody"]
def mi(n):
    return DM.index(n)

def box(bm, x0, x1, y0, y1, z0, z1, m=0):
    x0, x1 = min(x0, x1), max(x0, x1)
    vs = [bm.verts.new(p) for p in [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
                                     (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]]
    for idx in [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]:
        f = bm.faces.new([vs[i] for i in idx])
        f.material_index = m

def bev_box(bm, x0, x1, y0, y1, z0, z1, m, off=0.025):
    before = set(bm.faces)
    box(bm, x0, x1, y0, y1, z0, z1, m)
    bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if f not in before])
    es = list({e for f in bm.faces if f not in before for e in f.edges})
    try:
        bmesh.ops.bevel(bm, geom=es, offset=off, segments=2, profile=0.5, affect='EDGES')
    except Exception as ex:
        print("bevel failed:", ex)

def obox(bm, c, ax, ay, az, hx, hy, hz, m):
    c = Vector(c)
    vs = []
    for a in (-1, 1):
        for b in (-1, 1):
            for g in (-1, 1):
                vs.append(bm.verts.new(c + ax * (a * hx) + ay * (b * hy) + az * (g * hz)))
    fs = []
    for idx in [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]:
        f = bm.faces.new([vs[i] for i in idx])
        f.material_index = m
        fs.append(f)
    bmesh.ops.recalc_face_normals(bm, faces=fs)

def bar(bm, p0, p1, n, w, t, m):
    p0, p1, n = Vector(p0), Vector(p1), Vector(n).normalized()
    ax = (p1 - p0).normalized()
    az = (n - ax * n.dot(ax)).normalized()
    ay = az.cross(ax)
    obox(bm, (p0 + p1) / 2, ax, ay, az, (p1 - p0).length / 2, w / 2, t / 2, m)

def cyl_y(bm, xc, zc, r, y0, y1, m, N=20):
    a = [bm.verts.new((xc + r * math.cos(2 * math.pi * i / N), y0, zc + r * math.sin(2 * math.pi * i / N))) for i in range(N)]
    b = [bm.verts.new((xc + r * math.cos(2 * math.pi * i / N), y1, zc + r * math.sin(2 * math.pi * i / N))) for i in range(N)]
    fs = []
    for i in range(N):
        fs.append(bm.faces.new((a[i], a[(i + 1) % N], b[(i + 1) % N], b[i])))
    fs.append(bm.faces.new(a))
    fs.append(bm.faces.new(b))
    for f in fs:
        f.material_index = m
    bmesh.ops.recalc_face_normals(bm, faces=fs)

def dome_y(bm, xc, zc, r, ybase, depth, m, N=20):
    """lens dome bulging toward -Y"""
    rings = []
    for k in range(4):
        t = k / 3.0 * (math.pi / 2)
        rr, yy = r * math.cos(t), ybase - depth * math.sin(t)
        if rr < 1e-6:
            rings.append([bm.verts.new((xc, yy, zc))])
        else:
            rings.append([bm.verts.new((xc + rr * math.cos(2 * math.pi * i / N), yy, zc + rr * math.sin(2 * math.pi * i / N))) for i in range(N)])
    fs = []
    for k in range(3):
        a, b = rings[k], rings[k + 1]
        for i in range(N):
            i2 = (i + 1) % N
            fs.append(bm.faces.new((a[i], a[i2], b[0]) if len(b) == 1 else (a[i], a[i2], b[i2], b[i])))
    fs.append(bm.faces.new(rings[0]))
    for f in fs:
        f.material_index = m
    bmesh.ops.recalc_face_normals(bm, faces=fs)

def finish(bm, angle=38):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = True
    lim = math.radians(angle)
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > lim:
            e.smooth = False

def tab(t, x):
    if x <= t[0][0]:
        return t[0][1]
    for i in range(len(t) - 1):
        if x <= t[i + 1][0]:
            u = (x - t[i][0]) / (t[i + 1][0] - t[i][0])
            return t[i][1] + (t[i + 1][1] - t[i][1]) * u
    return t[-1][1]

# ------------------------------------------------------------------ dimensions (Niva: 3.74 x 1.68 x 1.64, wheelbase 2.20)
WB_HALF = 1.10
TRACK_HALF = 0.715
WR = 0.345
YF, YR = -1.76, 1.77        # vertical front / rear body faces

ZT = [(-1.76, 0.90), (-1.74, 0.95), (-0.70, 1.10), (1.74, 1.10), (1.77, 1.06)]                 # body top (centre)
CR = [(-1.76, 0.0), (-1.74, 0.02), (-1.20, 0.035), (-0.72, 0.02), (-0.70, 0.0), (1.77, 0.0)]  # hood crown
HW = [(-1.76, 0.76), (-1.74, 0.80), (-1.70, 0.83), (-1.60, 0.84), (1.60, 0.84), (1.70, 0.83), (1.75, 0.80), (1.77, 0.76)]
ZB = [(-1.76, 0.50), (-1.55, 0.50), (-1.30, 0.40), (-1.00, 0.33), (1.30, 0.33), (1.55, 0.46), (1.77, 0.46)]
BODY_Y = [-1.76, -1.74, -1.70, -1.62, -1.50, -1.35, -1.20, -1.05, -0.90, -0.70, -0.55, -0.35, -0.10, 0.15, 0.40, 0.65,
          0.90, 1.15, 1.40, 1.55, 1.65, 1.70, 1.74, 1.77]

def body_ring(y):
    hw, zt, cr, zb = tab(HW, y), tab(ZT, y), tab(CR, y), tab(ZB, y)
    hwt = hw - 0.09
    half = [(0, zb), (hw - 0.10, zb), (hw - 0.02, zb + 0.03), (hw, zb + 0.12), (hw, zt - 0.10),
            (hw - 0.015, zt - 0.03), (hwt, zt), (hwt * 0.5, zt + cr), (0, zt + cr)]
    other = [(-x, z) for x, z in reversed(half[1:8])]
    return half + other

# ------------------------------------------------------------------ painted lower shell ("body")
def build_shell():
    bm = bmesh.new()
    rows = []
    for y in BODY_Y:
        rows.append([bm.verts.new((x, y, z)) for x, z in body_ring(y)])
    n = len(rows[0])
    for i in range(len(rows) - 1):
        for k in range(n):
            k2 = (k + 1) % n
            bm.faces.new((rows[i][k], rows[i][k2], rows[i + 1][k2], rows[i + 1][k]))
    caps = [bm.faces.new(rows[0]), bm.faces.new(rows[-1])]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.poke(bm, faces=caps, offset=0.0, use_relative_offset=False)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.material_index = 1 if f.normal.z < -0.6 else 0
    return bm

def cylinder_x(bm, x0, x1, yc, zc, R, N=40):
    a = [bm.verts.new((x0, yc + R * math.cos(2 * math.pi * i / N), zc + R * math.sin(2 * math.pi * i / N))) for i in range(N)]
    b = [bm.verts.new((x1, yc + R * math.cos(2 * math.pi * i / N), zc + R * math.sin(2 * math.pi * i / N))) for i in range(N)]
    for i in range(N):
        bm.faces.new((a[i], a[(i + 1) % N], b[(i + 1) % N], b[i]))
    bm.faces.new(a)
    bm.faces.new(b)

ARCH_R = 0.40
cut_bm = bmesh.new()
for sx in (1, -1):
    for yc in (-WB_HALF, WB_HALF):
        cylinder_x(cut_bm, sx * 0.52, sx * 1.02, yc, WR, ARCH_R)
bmesh.ops.recalc_face_normals(cut_bm, faces=cut_bm.faces)

root = bpy.data.objects.new(NAME, None)
root.empty_display_type = 'PLAIN_AXES'
scene.collection.objects.link(root)

body = new_obj("body", build_shell(), ["CarPaint", "Underbody"], root)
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
for _ in range(2):      # denser mesh so the damage deformation has vertices to push
    es = [e for e in bm.edges if e.calc_length() > 0.30]
    if not es:
        break
    bmesh.ops.subdivide_edges(bm, edges=es, cuts=1, use_grid_fill=True)
finish(bm)
for f in bm.faces:
    if abs(f.normal.y) > 0.95 and abs(f.calc_center_median().y) > 1.7:
        f.smooth = False      # flat front / rear panels (no fan shading artefacts)
bm.to_mesh(new_me)
bm.free()
print("body materials:", [m.name for m in new_me.materials], "polys:", len(new_me.polygons))

# ------------------------------------------------------------------ greenhouse ("body_cabin": roof, pillars, glass)
BELT = 1.10
BASE_W = 0.745
SLOPE = 0.279     # tumblehome: x shrinks 0.279 per metre of height
CAB_ZT = [(-0.70, 1.112), (-0.60, 1.21), (-0.50, 1.31), (-0.40, 1.42), (-0.34, 1.50), (-0.28, 1.56), (-0.22, 1.60),
          (-0.10, 1.616), (1.30, 1.616), (1.36, 1.60), (1.42, 1.575), (1.50, 1.46), (1.58, 1.34), (1.66, 1.22),
          (1.72, 1.14), (1.74, 1.112)]
CAB_Y = [-0.70, -0.60, -0.50, -0.40, -0.34, -0.28, -0.26, -0.22, -0.10, 0.05, 0.20, 0.34, 0.36, 0.44, 0.46, 0.60, 0.80,
         1.00, 1.22, 1.24, 1.30, 1.36, 1.42, 1.50, 1.58, 1.66, 1.72, 1.74]
WIN1 = (-0.26, 0.34)     # door window glass
WIN2 = (0.46, 1.22)      # rear quarter window glass
FRAME = (-0.28, 1.24)    # black gasket zone (belt strip, top strip, vertical margins)
BPILLAR = (0.36, 0.44)
WSHIELD = (-0.70, -0.28)
RGLASS = (1.42, 1.74)

def cab_ring(y):
    zt = tab(CAB_ZT, y)
    h = zt - BELT
    bw = min(BASE_W, tab(HW, y) - 0.09 - 0.005)
    xat = lambda z: bw - SLOPE * (z - BELT)
    zwb = BELT + min(0.06, 0.2 * h)
    zwt = zt - min(0.045, 0.2 * h)
    c = [(xat(BELT), BELT), (xat(zwb), zwb), (xat(zwt), zwt), (xat(zt - 0.014), zt - 0.014),
         (max(0.04, xat(zt) - 0.06 * min(1.0, h / 0.1)), zt), (0.0, zt + 0.012)]
    return c + [(-x, z) for x, z in reversed(c[:5])]

def build_cabin():
    bm = bmesh.new()
    rows = [[bm.verts.new((x, y, z)) for x, z in cab_ring(y)] for y in CAB_Y]
    for i in range(len(CAB_Y) - 1):
        yc = (CAB_Y[i] + CAB_Y[i + 1]) / 2
        for k in range(10):
            seg = k if k <= 4 else 9 - k
            mat_i = 0
            if WSHIELD[0] <= yc <= WSHIELD[1] or RGLASS[0] <= yc <= RGLASS[1]:
                mat_i = 1 if seg == 4 else 0
            elif FRAME[0] <= yc <= FRAME[1] and not (BPILLAR[0] <= yc <= BPILLAR[1]):
                if seg == 1:
                    mat_i = 1 if (WIN1[0] <= yc <= WIN1[1] or WIN2[0] <= yc <= WIN2[1]) else 2
                elif seg in (0, 2):
                    mat_i = 2
            f = bm.faces.new((rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k]))
            f.material_index = mat_i
            f.normal_update()
            c = f.calc_center_median()
            if f.normal.dot(c - Vector((0, c.y, 0.9))) < 0:
                f.normal_flip()
    for _ in range(2):
        es = [e for e in bm.edges if e.calc_length() > 0.30]
        if not es:
            break
        bmesh.ops.subdivide_edges(bm, edges=es, cuts=1, use_grid_fill=True)
    for f in bm.faces:
        f.smooth = True
    lim = math.radians(38)
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > lim:
            e.smooth = False
    return bm

cabin = new_obj("body_cabin", build_cabin(), ["CarPaint", "Glass", "Trim"], body)

# ------------------------------------------------------------------ details (bumpers, grille, lamps lenses, mirrors, ...)
d = bmesh.new()

def flare(bm_, sx, yc, r0=ARCH_R - 0.005, r1=ARCH_R + 0.04, a0=-8, a1=188, x0=0.836, x1=0.852, n=16):
    angs = [math.radians(a0 + (a1 - a0) * i / n) for i in range(n + 1)]
    def ring(r, x):
        return [bm_.verts.new((sx * x, yc + r * math.cos(a), WR + r * math.sin(a))) for a in angs]
    io, ii, bo, bi = ring(r1, x1), ring(r0, x1), ring(r1, x0), ring(r0, x0)
    m = mi("CarPaint")
    fs = []
    for i in range(n):
        for q in ((io[i], io[i + 1], ii[i + 1], ii[i]), (bo[i], bo[i + 1], io[i + 1], io[i]),
                  (ii[i], ii[i + 1], bi[i + 1], bi[i]), (bo[i], bi[i], bi[i + 1], bo[i + 1])):
            fs.append(bm_.faces.new(q))
    fs.append(bm_.faces.new((io[0], ii[0], bi[0], bo[0])))
    fs.append(bm_.faces.new((io[n], bo[n], bi[n], ii[n])))
    for f in fs:
        f.material_index = m
    bmesh.ops.recalc_face_normals(bm_, faces=fs)

# bumpers (black plastic, beveled)
bev_box(d, -0.86, 0.86, -1.87, -1.63, 0.40, 0.57, mi("Trim"), 0.03)
bev_box(d, -0.86, 0.86, 1.63, 1.87, 0.40, 0.58, mi("Trim"), 0.03)
# front surround + grille
box(d, -0.76, 0.76, YF - 0.020, YF + 0.004, 0.585, 0.825, mi("Trim"))
box(d, -0.40, 0.40, YF - 0.024, YF + 0.004, 0.60, 0.81, mi("GrilleDark"))
for i in range(6):
    z = 0.615 + i * 0.034
    box(d, -0.40, 0.40, YF - 0.028, YF + 0.004, z, z + 0.007, mi("Trim"))
for xs in (-0.26, -0.13, 0.0, 0.13, 0.26):
    box(d, xs - 0.003, xs + 0.003, YF - 0.027, YF + 0.004, 0.60, 0.81, mi("Trim"))
box(d, -0.055, 0.055, YF - 0.034, YF - 0.026, 0.675, 0.725, mi("Chrome"))
# rear lock
box(d, -0.03, 0.03, YR - 0.004, YR + 0.014, 0.98, 1.03, mi("Trim"))

HL_X, HL_Z, HL_R = 0.60, 0.705, 0.075
HEAD_TIP = YF - 0.028 - 0.014
for sx in (1, -1):
    # headlight pod + dome lens
    cyl_y(d, sx * HL_X, HL_Z, 0.100, YF + 0.004, YF - 0.028, mi("Trim"))
    dome_y(d, sx * HL_X, HL_Z, HL_R, YF - 0.028, 0.014, mi("LensClear"))
    # front indicator/parking housing and lenses
    box(d, sx * 0.455, sx * 0.745, YF - 0.014, YF + 0.004, 0.845, 0.935, mi("Trim"))
    box(d, sx * 0.470, sx * 0.600, YF - 0.018, YF - 0.012, 0.855, 0.925, mi("LensClear"))
    box(d, sx * 0.605, sx * 0.735, YF - 0.018, YF - 0.012, 0.855, 0.925, mi("LensAmber"))
    # side marker, sill moulding
    box(d, sx * 0.838, sx * 0.846, -1.62, -1.56, 0.87, 0.91, mi("LensAmber"))
    box(d, sx * 0.830, sx * 0.857, -0.62, 0.60, 0.335, 0.425, mi("Trim"))
    # rear lamp housing + lenses
    box(d, sx * 0.595, sx * 0.725, YR - 0.010, YR + 0.012, 0.62, 0.955, mi("Trim"))
    box(d, sx * 0.605, sx * 0.715, YR + 0.010, YR + 0.016, 0.860, 0.945, mi("LensRed"))
    box(d, sx * 0.605, sx * 0.715, YR + 0.010, YR + 0.016, 0.785, 0.860, mi("LensAmber"))
    box(d, sx * 0.605, sx * 0.715, YR + 0.010, YR + 0.016, 0.715, 0.785, mi("LensWhite"))
    box(d, sx * 0.605, sx * 0.715, YR + 0.010, YR + 0.016, 0.635, 0.715, mi("LensRed"))
    # tailgate shut line
    box(d, sx * 0.596, sx * 0.603, YR - 0.002, YR + 0.004, 0.58, 1.05, mi("Trim"))
    # door handle, door shut lines
    box(d, sx * 0.838, sx * 0.868, 0.20, 0.36, 0.965, 1.005, mi("Trim"))
    for y in (-0.58, 0.42):
        box(d, sx * 0.838, sx * 0.845, y - 0.003, y + 0.003, 0.43, 1.00, mi("Trim"))
    box(d, sx * 0.838, sx * 0.845, -0.58, 0.42, 0.427, 0.433, mi("Trim"))
    # mirror
    bev_box(d, sx * 0.78, sx * 0.91, -0.50, -0.32, 1.08, 1.24, mi("Trim"), 0.012)
    box(d, sx * 0.745, sx * 0.80, -0.44, -0.38, 1.10, 1.14, mi("Trim"))
    # mud flaps
    box(d, sx * 0.64, sx * 0.84, -0.745, -0.725, 0.18, 0.44, mi("Trim"))
    box(d, sx * 0.60, sx * 0.84, 1.50, 1.52, 0.18, 0.46, mi("Trim"))
    # side vents (C pillar)
    for z in (1.38, 1.425, 1.47):
        xx = BASE_W - SLOPE * (z - BELT)
        box(d, sx * (xx - 0.004), sx * (xx + 0.006), 1.27, 1.40, z, z + 0.014, mi("Trim"))
    flare(d, sx, -WB_HALF)
    flare(d, sx, WB_HALF)
    # cowl louvres
    for y in (-0.84, -0.80, -0.76):
        z0 = tab(ZT, y) + tab(CR, y) - 0.001
        box(d, sx * 0.02, sx * 0.27, y, y + 0.012, z0, z0 + 0.007, mi("Trim"))

# axles / diff (mostly hidden)
box(d, -0.62, 0.62, -1.13, -1.07, 0.28, 0.36, mi("Underbody"))
box(d, -0.62, 0.62, 1.07, 1.13, 0.28, 0.36, mi("Underbody"))
box(d, -0.13, 0.13, 1.00, 1.20, 0.20, 0.34, mi("Underbody"))

# wipers (windshield / rear glass)
NF = Vector((0, -0.738, 0.674))
for (xa, xb) in ((0.56, 0.08), (-0.04, -0.52)):
    y0 = -0.575
    z0 = tab(CAB_ZT, y0) + 0.004
    bar(d, tuple(Vector((xa, y0, z0)) + NF * 0.010),
        tuple(Vector((xb, y0 + 0.012, z0 + 0.016)) + NF * 0.010), NF, 0.014, 0.006, mi("Trim"))
NR = Vector((0, 0.822, 0.569))
yr = 1.42 + 0.32 * (1.575 - 1.20) / 0.463
bar(d, tuple(Vector((0.0, yr, 1.20)) + NR * 0.010), tuple(Vector((-0.43, yr, 1.20)) + NR * 0.010), NR, 0.014, 0.006, mi("Trim"))

bmesh.ops.recalc_face_normals(d, faces=d.faces)
for f in d.faces:
    f.smooth = False
new_obj("body_details", d, DM, body)

# ------------------------------------------------------------------ wheels (Niva steel wheel, 175/80 R16)
PROF = [(-0.072, 0.0), (-0.072, 0.195), (-0.088, 0.240), (-0.092, 0.285), (-0.084, 0.325), (-0.062, 0.345),
        (0.062, 0.345), (0.084, 0.325), (0.092, 0.285), (0.088, 0.240), (0.074, 0.205),
        (0.070, 0.196), (0.060, 0.170), (0.060, 0.050), (0.072, 0.045), (0.072, 0.0)]
def make_wheel(name, sx, yc):
    N = 40
    w = bmesh.new()
    rings = []
    for idx, (x, r) in enumerate(PROF):
        if r < 1e-6:
            rings.append([w.verts.new((sx * x, 0.0, 0.0))])
        else:
            rr = []
            for k in range(N):
                rk = r
                if idx in (5, 6) and k % 2 == 1:
                    rk = r - 0.006          # tread blocks
                rr.append(w.verts.new((sx * x, rk * math.cos(2 * math.pi * k / N), rk * math.sin(2 * math.pi * k / N))))
            rings.append(rr)
    for i in range(len(PROF) - 1):
        a, b = rings[i], rings[i + 1]
        m = 0 if i < 10 else 1
        if i == len(PROF) - 2:
            m = 2        # hub cap
        for k in range(N):
            k2 = (k + 1) % N
            if len(a) == 1:
                vs = (a[0], b[k], b[k2])
            elif len(b) == 1:
                vs = (a[k], a[k2], b[0])
            else:
                vs = (a[k], a[k2], b[k2], b[k])
            w.faces.new(vs).material_index = m
    bmesh.ops.recalc_face_normals(w, faces=w.faces)
    for f in w.faces:
        f.smooth = True
    for e in w.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(35):
            e.smooth = False
    # eight dark holes in the steel wheel
    for q in range(8):
        a0 = 2 * math.pi * q / 8
        dl = math.radians(8)
        quad = []
        for r, da in ((0.092, -dl), (0.092, dl), (0.134, dl * 0.85), (0.134, -dl * 0.85)):
            quad.append(w.verts.new((sx * (0.060 + 0.0012), r * math.cos(a0 + da), r * math.sin(a0 + da))))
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

def lamp(name, boxes, discs=()):
    lb = bmesh.new()
    for b in boxes:
        box(lb, *b, 0)
    for xc, zc, r, y0, y1 in discs:
        cyl_y(lb, xc, zc, r, y0, y1, 0, 16)
    bmesh.ops.recalc_face_normals(lb, faces=lb.faces)
    new_obj(name, lb, ["LampShell"], rig)

FSY = (YF - 0.0245, YF - 0.0205)          # front indicator lens is at YF-0.018
RSY = (YR + 0.0185, YR + 0.0225)          # rear lens is at YR+0.016
HY = (HEAD_TIP - 0.0075, HEAD_TIP - 0.0035)
for sx, side in ((1, "L"), (-1, "R")):
    lamp("Headlight_" + side, [], [(sx * HL_X, HL_Z, HL_R - 0.006, HY[0], HY[1])])
    lamp("TurnFront_" + side, [(sx * 0.605, sx * 0.735, FSY[0], FSY[1], 0.855, 0.925)])
    lamp("Brake_" + side, [(sx * 0.605, sx * 0.715, RSY[0], RSY[1], 0.860, 0.945),
                           (sx * 0.605, sx * 0.715, RSY[0], RSY[1], 0.635, 0.715)])
    lamp("TurnRear_" + side, [(sx * 0.605, sx * 0.715, RSY[0], RSY[1], 0.785, 0.860)])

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
    if ob.type != 'MESH' or ob.parent == rig or ob.name.startswith("wheel"):
        continue
    tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
    for v in ob.data.vertices:
        w = ob.matrix_world @ v.co
        for i in range(3):
            mn[i] = min(mn[i], w[i])
            mx[i] = max(mx[i], w[i])
print("BBOX(no wheels)", tuple(round(c, 3) for c in mn), tuple(round(c, 3) for c in mx), "TRIS", tris)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print("SAVED", OUT)
