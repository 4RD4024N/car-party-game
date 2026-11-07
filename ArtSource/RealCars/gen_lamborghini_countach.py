"""
Lamborghini Countach (5000 QV look, with rear wing), built procedurally for Unity (ARABA_MODELI_TEKNIK.md):

  blender -b --python gen_lamborghini_countach.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "lamborghini-countach" -> body (+ parts),
4 wheel-*, LampRig. Then export with export_realcar.py (LampRig stays an empty here; the exporter converts it).
Also runs inside an open Blender (clears the scene instead of resetting factory settings).
"""
import bpy, bmesh, math, sys
from mathutils import Vector

NAME = "lamborghini-countach"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

if bpy.app.background:
    bpy.ops.wm.read_factory_settings(use_empty=True)
else:
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials):
        for d_ in list(coll):
            coll.remove(d_)
    for c_ in list(bpy.data.collections):
        bpy.data.collections.remove(c_)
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

mat("CarPaint", (0.50, 0.58, 0.70), 0.45, 0.28)
mat("Glass", (0.012, 0.016, 0.024), 0.0, 0.05)
mat("Trim", (0.012, 0.012, 0.014), 0.0, 0.6)
mat("GrilleDark", (0.006, 0.006, 0.007), 0.0, 0.7)
mat("Underbody", (0.010, 0.010, 0.010), 0.0, 0.9)
mat("Chrome", (0.62, 0.62, 0.64), 1.0, 0.25)
mat("Exhaust", (0.30, 0.30, 0.32), 0.9, 0.35)
mat("Tire", (0.015, 0.015, 0.015), 0.0, 0.9)
mat("Rim", (0.70, 0.71, 0.73), 0.8, 0.3)
mat("RimDark", (0.015, 0.015, 0.015), 0.0, 0.6)
mat("Badge", (0.80, 0.58, 0.10), 0.9, 0.3)
mat("LensClear", (0.55, 0.58, 0.60), 0.0, 0.1)
mat("LensAmber", (0.90, 0.36, 0.02), 0.0, 0.2)
mat("LensRed", (0.50, 0.02, 0.02), 0.0, 0.2)
mat("Plate", (0.02, 0.02, 0.025), 0.0, 0.5)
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

BOX_IDX = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]

def hexa(bm, pts, mi, store):
    vs = [bm.verts.new(p) for p in pts]
    for idx in BOX_IDX:
        f = bm.faces.new([vs[i] for i in idx])
        f.material_index = mi
        store.append(f)

def box(bm, x0, x1, y0, y1, z0, z1, mi, store):
    x0, x1 = min(x0, x1), max(x0, x1)
    hexa(bm, [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
              (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], mi, store)

def cyl(bm, axis, c, r, h, mi, store, N=16):
    """closed cylinder along 'X' or 'Y', centre c, radius r, length h"""
    a, b = [], []
    for i in range(N):
        t = 2 * math.pi * i / N
        u, v = r * math.cos(t), r * math.sin(t)
        if axis == 'Y':
            a.append(bm.verts.new((c[0] + u, c[1] - h / 2, c[2] + v)))
            b.append(bm.verts.new((c[0] + u, c[1] + h / 2, c[2] + v)))
        else:
            a.append(bm.verts.new((c[0] - h / 2, c[1] + u, c[2] + v)))
            b.append(bm.verts.new((c[0] + h / 2, c[1] + u, c[2] + v)))
    for i in range(N):
        f = bm.faces.new((a[i], a[(i + 1) % N], b[(i + 1) % N], b[i]))
        f.material_index = mi
        store.append(f)
    for ring in (a, b):
        f = bm.faces.new(ring)
        f.material_index = mi
        store.append(f)

def decal(bm, pts, mi, normal):
    """one-sided polygon, oriented toward 'normal'"""
    f = bm.faces.new([bm.verts.new(p) for p in pts])
    f.material_index = mi
    f.normal_update()
    if f.normal.dot(Vector(normal)) < 0:
        f.normal_flip()
    f.smooth = False
    return f

def finish(bm, angle=32):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = True
    lim = math.radians(angle)
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > lim:
            e.smooth = False

def loft(stations, seg_mat, cap_mat, angle=32):
    """stations: half rings (x>=0) from centre-bottom to centre-top; mirrored to -x"""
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
    finish(bm, angle)
    return bm

def interp(table, y):
    if y <= table[0][0]:
        return list(table[0][1:])
    if y >= table[-1][0]:
        return list(table[-1][1:])
    for a, b in zip(table, table[1:]):
        if a[0] <= y <= b[0]:
            t = (y - a[0]) / (b[0] - a[0]) if b[0] > a[0] else 0.0
            return [p + (q - p) * t for p, q in zip(a[1:], b[1:])]

def resample(table, step):
    ys = []
    for a, b in zip(table, table[1:]):
        n = max(1, int(math.ceil((b[0] - a[0]) / step - 1e-6)))
        ys += [a[0] + (b[0] - a[0]) * i / n for i in range(n)]
    return ys + [table[-1][0]]

# ------------------------------------------------------------------ dimensions (real car: L 4.14, W 2.00, H 1.07, WB 2.45)
YF_AX, YR_AX = -1.10, 1.35       # axles
TF, TR = 0.745, 0.800            # half tracks
WR = 0.31                        # wheel radius (front and rear)
HWF, HWR = 0.112, 0.170          # half tyre widths (225 / 345)

# ------------------------------------------------------------------ lower body ("tub")
TUB = [  # y,     sill z, top z, max half width, top-edge half width, crown
    (-2.100, 0.175, 0.215, 0.700, 0.620, 0.000),   # chin spoiler front
    (-2.074, 0.170, 0.255, 0.760, 0.700, 0.000),   # spoiler top shelf
    (-2.066, 0.180, 0.405, 0.780, 0.720, 0.000),   # bumper face top = hood front edge
    (-2.000, 0.180, 0.424, 0.810, 0.750, 0.004),
    (-1.800, 0.180, 0.484, 0.850, 0.790, 0.008),
    (-1.570, 0.180, 0.555, 0.870, 0.815, 0.010),   # front flare begins
    (-1.520, 0.180, 0.570, 0.950, 0.825, 0.010),
    (-1.100, 0.180, 0.690, 0.958, 0.850, 0.010),   # front axle
    (-0.850, 0.175, 0.770, 0.952, 0.845, 0.006),   # cowl
    (-0.700, 0.175, 0.760, 0.948, 0.830, 0.000),
    (-0.640, 0.175, 0.758, 0.900, 0.815, 0.000),   # front flare ends
    (-0.300, 0.170, 0.745, 0.900, 0.800, 0.000),
    (0.400, 0.170, 0.750, 0.905, 0.800, 0.000),
    (0.780, 0.170, 0.780, 0.910, 0.810, 0.000),    # rear flare begins
    (0.840, 0.175, 0.805, 0.990, 0.840, 0.000),
    (1.200, 0.190, 0.958, 1.000, 0.870, 0.000),
    (1.350, 0.200, 0.962, 1.000, 0.875, 0.000),    # rear axle
    (1.800, 0.230, 0.925, 0.990, 0.870, 0.006),
    (2.000, 0.260, 0.895, 0.965, 0.860, 0.006),
    (2.070, 0.280, 0.880, 0.940, 0.840, 0.004),    # tail face
]

def tub_xz(zb, zt, w, wt, c):
    h = zt - zb
    zl = zb + min(0.10, 0.25 * h)
    zm = zb + 0.58 * h
    zs = zt - min(0.05, 0.2 * h)
    return [(0.0, zb), (w - 0.09, zb), (w - 0.015, zl), (w, zm),
            (wt + 0.25 * (w - wt), zs), (wt, zt), (0.5 * wt, zt + 0.6 * c), (0.0, zt + c)]

def tub_at(y):
    return tub_xz(*interp(TUB, y))

def top_z(x, y):
    zb, zt, w, wt, c = interp(TUB, y)
    ax = abs(x)
    if ax >= wt:
        return zt
    if ax <= 0.5 * wt:
        return zt + c - 0.4 * c * ax / (0.5 * wt)
    return zt + 0.6 * c - 0.6 * c * (ax - 0.5 * wt) / (0.5 * wt)

def side_x(y, z):
    pts = tub_at(y)[1:6]
    if z <= pts[0][1]:
        return pts[0][0]
    for (x0, z0), (x1, z1) in zip(pts, pts[1:]):
        if z0 <= z <= z1:
            return x0 + (x1 - x0) * (z - z0) / (z1 - z0) if z1 > z0 else max(x0, x1)
    return pts[-1][0]

TUB_Y = resample(TUB, 0.11)
tub_bm = loft([[(x, y, z) for (x, z) in tub_at(y)] for y in TUB_Y],
              lambda j, k: 2 if j == 0 else (1 if k == 0 else 0),
              lambda j, k: 1 if k == 0 else (2 if j == 0 else 0))

root = bpy.data.objects.new(NAME, None)
root.empty_display_type = 'PLAIN_AXES'
scene.collection.objects.link(root)
body = new_obj("body", tub_bm, ["CarPaint", "Trim", "Underbody"], root)

# wheel arches: boolean-cut cylinders (the tub is closed, pocket walls come from the cutter)
def cylinder_x(bm, x0, x1, yc, zc, R, N=36):
    a = [bm.verts.new((x0, yc + R * math.cos(2 * math.pi * i / N), zc + R * math.sin(2 * math.pi * i / N))) for i in range(N)]
    b = [bm.verts.new((x1, yc + R * math.cos(2 * math.pi * i / N), zc + R * math.sin(2 * math.pi * i / N))) for i in range(N)]
    for i in range(N):
        bm.faces.new((a[i], a[(i + 1) % N], b[(i + 1) % N], b[i]))
    bm.faces.new(a)
    bm.faces.new(b)

cut_bm = bmesh.new()
for sx in (1, -1):
    cylinder_x(cut_bm, sx * 0.52, sx * 1.10, YF_AX, WR, 0.358)
    cylinder_x(cut_bm, sx * 0.52, sx * 1.10, YR_AX, WR, 0.365)
bmesh.ops.recalc_face_normals(cut_bm, faces=cut_bm.faces)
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

# ------------------------------------------------------------------ greenhouse (windscreen almost in line with the hood)
CAB = [  # y, roof z, half width at belt, half width at roof
    (-0.850, 0.786, 0.700, 0.660),
    (-0.600, 0.852, 0.750, 0.620),
    (-0.300, 0.930, 0.785, 0.575),
    (0.000, 1.002, 0.795, 0.535),
    (0.250, 1.060, 0.795, 0.505),
    (0.400, 1.080, 0.795, 0.490),
    (0.620, 1.084, 0.800, 0.485),
    (0.820, 1.076, 0.810, 0.490),
    (0.950, 1.042, 0.820, 0.530),
    (1.080, 0.996, 0.830, 0.600),
    (1.160, 0.975, 0.835, 0.700),
]
def cab_half(y, zr, hb, hr):
    zb, zt, w, wt, c = interp(TUB, y)
    belt = zt - 0.006
    hb = min(hb, wt - 0.004)
    H = zr - belt
    wx = lambda t: hb - (hb - hr) * t
    pts = [(0.0, belt), (hb, belt)]
    for t in (0.10, 0.46, 0.53, 0.90):
        pts.append((wx(t), belt + H * t))
    pts += [(hr, belt + H * 0.985), (0.55 * hr, zr + 0.010), (0.0, zr + 0.016)]
    return [(x, y, z) for (x, z) in pts]

def cab_seg(j, k):
    y0, y1 = CAB[k][0], CAB[k + 1][0]
    side_win = y0 >= -0.60 - 1e-6 and y1 <= 0.82 + 1e-6
    if j == 0:
        return 2
    if j in (2, 4) and side_win:
        return 1
    if j == 3 and side_win:
        return 3
    if j in (6, 7) and y1 <= 0.40 + 1e-6:          # windscreen
        return 1
    if j in (6, 7) and y0 >= 0.82 - 1e-6 and y1 <= 1.08 + 1e-6:   # small rear window
        return 1
    return 0
cab_bm = loft([cab_half(*c) for c in CAB], cab_seg, lambda j, k: 0, 30)
new_obj("body_cabin", cab_bm, ["CarPaint", "Glass", "Underbody", "Trim"], body)

# ------------------------------------------------------------------ details
DM = ["Chrome", "GrilleDark", "LensClear", "LensAmber", "LensRed", "Trim", "Plate", "CarPaint", "Underbody", "Badge", "Exhaust"]
mi = DM.index
d = bmesh.new()
BOXF = []
UP = (0, 0, 1)

def top_line(x0, y0, x1, y1, wd=0.007, m="Trim"):
    dx, dy = x1 - x0, y1 - y0
    L = math.hypot(dx, dy)
    nx, ny = -dy / L * wd / 2, dx / L * wd / 2
    n = max(1, math.ceil(L / 0.12))      # short pieces follow the curved hood (one long flat strip dipped into it)
    for k in range(n):
        ax, ay = x0 + dx * k / n, y0 + dy * k / n
        bx, by = x0 + dx * (k + 1) / n, y0 + dy * (k + 1) / n
        pts = [(ax + nx, ay + ny), (bx + nx, by + ny), (bx - nx, by - ny), (ax - nx, ay - ny)]
        decal(d, [(x, y, top_z(x, y) + 0.004) for x, y in pts], mi(m), UP)

def top_poly(pts, m, lift=0.004):
    decal(d, [(x, y, top_z(x, y) + lift) for x, y in pts], mi(m), UP)

def side_line(sd, y0, z0, y1, z1, wd=0.007, m="Trim"):
    dy, dz = y1 - y0, z1 - z0
    L = math.hypot(dy, dz)
    ny, nz = -dz / L * wd / 2, dy / L * wd / 2
    pts = [(y0 + ny, z0 + nz), (y1 + ny, z1 + nz), (y1 - ny, z1 - nz), (y0 - ny, z0 - nz)]
    decal(d, [(sd * (side_x(y, z) + 0.005), y, z) for y, z in pts], mi(m), (sd, 0, 0))

def side_poly(sd, pts, m):
    decal(d, [(sd * (side_x(y, z) + 0.005), y, z) for y, z in pts], mi(m), (sd, 0, 0))

# front: bumper face (y ~ -2.068), lenses stand 1 cm proud
FF = -2.080
box(d, -0.300, 0.300, FF + 0.004, -2.062, 0.262, 0.322, mi("GrilleDark"), BOXF)      # centre intake
for zc in (0.278, 0.300):
    box(d, -0.300, 0.300, FF + 0.002, -2.066, zc, zc + 0.006, mi("CarPaint"), BOXF)
box(d, -0.030, 0.030, -1.985, -1.965, top_z(0, -1.975) - 0.004, top_z(0, -1.975) + 0.006, mi("Badge"), BOXF)
for sx in (1, -1):
    box(d, sx * 0.600, sx * 0.735, FF, -2.062, 0.345, 0.395, mi("LensAmber"), BOXF)  # turn signal
    box(d, sx * 0.475, sx * 0.600, FF, -2.062, 0.345, 0.395, mi("LensClear"), BOXF)  # parking / headlamp
    box(d, sx * 0.330, sx * 0.455, FF + 0.004, -2.062, 0.340, 0.398, mi("Trim"), BOXF)  # blank
    box(d, sx * 0.325, sx * 0.455, FF, -2.062, 0.268, 0.318, mi("LensClear"), BOXF)  # driving lamp
    box(d, sx * 0.480, sx * 0.740, FF + 0.004, -2.062, 0.262, 0.322, mi("GrilleDark"), BOXF)  # outer intake
    for zc in (0.278, 0.300):
        box(d, sx * 0.480, sx * 0.740, FF + 0.002, -2.066, zc, zc + 0.006, mi("CarPaint"), BOXF)

    # hood: pop-up headlamp covers + bonnet shut lines
    for ya, yb in ((-1.640, -1.420), (-1.390, -1.170)):
        xa, xb = sx * 0.500, sx * 0.790
        top_line(xa, ya, xb, ya)
        top_line(xb, ya, xb, yb)
        top_line(xb, yb, xa, yb)
        top_line(xa, yb, xa, ya)
    top_line(sx * 0.470, -2.020, sx * 0.340, -0.900)
    top_line(sx * 0.340, -0.900, 0.0, -0.900)
    top_line(sx * 0.470, -2.020, 0.0, -2.020)

    # flanks: door shut lines, door intake, sill intake, side marker, mirror
    side_line(sx, -0.640, 0.735, -0.400, 0.265)
    side_line(sx, -0.400, 0.262, 0.610, 0.262)
    side_line(sx, 0.610, 0.262, 0.600, 0.740)
    side_poly(sx, [(0.180, 0.625), (0.560, 0.585), (0.560, 0.715), (0.400, 0.715)], "GrilleDark")
    side_poly(sx, [(0.700, 0.225), (0.830, 0.225), (0.830, 0.460), (0.760, 0.460)], "GrilleDark")
    side_poly(sx, [(-1.960, 0.360), (-1.900, 0.360), (-1.900, 0.395), (-1.960, 0.395)], "LensAmber")
    box(d, sx * 0.700, sx * 0.840, -0.555, -0.515, 0.790, 0.815, mi("Trim"), BOXF)        # mirror arm
    hexa(d, [(sx * 0.830, -0.585, 0.785), (sx * 0.955, -0.570, 0.790), (sx * 0.955, -0.500, 0.790), (sx * 0.830, -0.495, 0.785),
             (sx * 0.830, -0.585, 0.862), (sx * 0.955, -0.570, 0.855), (sx * 0.955, -0.500, 0.855), (sx * 0.830, -0.495, 0.862)], mi("Trim"), BOXF)  # mirror head

    # rear-deck air boxes behind the side windows: tapered, dark louvred mouth facing forward
    def ab_x(z, inset=0.0):
        t = (z - 0.760) / 0.270
        return sx * (0.600 + 0.060 * t + inset), sx * (0.875 - 0.075 * t - inset)
    a0, b0 = ab_x(0.760)
    a1, b1 = ab_x(1.030)
    a2, b2 = ab_x(0.975)
    hexa(d, [(a0, 0.800, 0.760), (b0, 0.800, 0.760), (b0, 1.520, 0.760), (a0, 1.520, 0.760),
             (a1, 0.800, 1.030), (b1, 0.800, 1.030), (b2, 1.520, 0.975), (a2, 1.520, 0.975)], mi("CarPaint"), BOXF)
    def ab_slab(z0, z1, y0, y1, inset, m):
        p0, q0 = ab_x(z0, inset)
        p1, q1 = ab_x(z1, inset)
        hexa(d, [(p0, y0, z0), (q0, y0, z0), (q0, y1, z0), (p0, y1, z0),
                 (p1, y0, z1), (q1, y0, z1), (q1, y1, z1), (p1, y1, z1)], mi(m), BOXF)
    ab_slab(0.880, 1.012, 0.792, 0.802, 0.014, "GrilleDark")
    for zc in (0.912, 0.945, 0.978):
        ab_slab(zc, zc + 0.009, 0.788, 0.800, 0.014, "CarPaint")

# engine cover louvres
top_poly([(-0.400, 1.240), (0.400, 1.240), (0.400, 1.960), (-0.400, 1.960)], "GrilleDark")
for i in range(9):
    y = 1.27 + i * 0.08
    z = top_z(0, y)
    box(d, -0.390, 0.390, y, y + 0.022, z, z + 0.016, mi("CarPaint"), BOXF)

# rear face (y = 2.07), lenses 8 mm proud
RF = 2.078
box(d, -0.270, 0.270, 2.060, 2.074, 0.470, 0.600, mi("Plate"), BOXF)
box(d, -0.360, 0.360, 2.058, 2.072, 0.720, 0.850, mi("GrilleDark"), BOXF)           # upper rear grille
for i in range(5):
    zc = 0.732 + i * 0.024
    box(d, -0.350, 0.350, 2.060, 2.076, zc, zc + 0.009, mi("CarPaint"), BOXF)
box(d, -0.590, 0.590, 1.780, 2.068, 0.170, 0.300, mi("Underbody"), BOXF)            # diffuser block
for sx in (1, -1):
    box(d, sx * 0.430, sx * 0.900, 2.060, 2.073, 0.525, 0.695, mi("Trim"), BOXF)    # lamp surround
    box(d, sx * 0.760, sx * 0.880, 2.062, RF, 0.545, 0.675, mi("LensAmber"), BOXF)
    box(d, sx * 0.672, sx * 0.755, 2.062, RF, 0.545, 0.675, mi("LensRed"), BOXF)
    box(d, sx * 0.585, sx * 0.667, 2.062, RF, 0.545, 0.675, mi("LensRed"), BOXF)
    box(d, sx * 0.460, sx * 0.580, 2.062, RF, 0.545, 0.675, mi("LensClear"), BOXF)  # reverse
    box(d, sx * 0.480, sx * 0.860, 2.060, 2.074, 0.360, 0.470, mi("GrilleDark"), BOXF)
    for xc in (0.285, 0.370):
        cyl(d, 'Y', (sx * xc, 2.040, 0.250), 0.036, 0.090, mi("Exhaust"), BOXF)
        cyl(d, 'Y', (sx * xc, 2.0855, 0.250), 0.026, 0.002, mi("Underbody"), BOXF)

# rear wing on two struts
WING = [(1.700, 1.104), (1.780, 1.124), (1.950, 1.134), (2.060, 1.140),
        (2.060, 1.126), (1.950, 1.112), (1.780, 1.100), (1.700, 1.098)]
wv = [[d.verts.new((x, y, z)) for (y, z) in WING] for x in (-0.975, 0.975)]
for i in range(len(WING)):
    j = (i + 1) % len(WING)
    f = d.faces.new((wv[0][i], wv[0][j], wv[1][j], wv[1][i]))
    f.material_index = mi("CarPaint")
    BOXF.append(f)
for ring in wv:
    f = d.faces.new(ring)
    f.material_index = mi("CarPaint")
    BOXF.append(f)
for sx in (1, -1):
    x0, x1 = sx * 0.400, sx * 0.445
    zb = top_z(0.42, 1.86) - 0.02
    hexa(d, [(x0, 1.800, zb), (x1, 1.800, zb), (x1, 1.930, zb), (x0, 1.930, zb),
             (x0, 1.860, 1.106), (x1, 1.860, 1.106), (x1, 1.960, 1.110), (x0, 1.960, 1.110)], mi("Trim"), BOXF)

bmesh.ops.recalc_face_normals(d, faces=BOXF)
for f in BOXF:
    f.smooth = False
new_obj("body_details", d, DM, body)

# ------------------------------------------------------------------ wheels ("telephone dial" five-hole rims)
def make_wheel(name, sx, yc, hw):
    N = 32
    PROF = [(-0.75 * hw, 0.0), (-0.75 * hw, 0.15), (-hw, 0.20), (-hw, 0.268), (-0.93 * hw, 0.298), (-0.78 * hw, WR),
            (0.78 * hw, WR), (0.93 * hw, 0.298), (hw, 0.268), (hw, 0.200),
            (0.97 * hw, 0.193), (0.97 * hw, 0.183), (0.90 * hw, 0.175), (0.86 * hw, 0.060), (0.88 * hw, 0.0)]
    TIRE_RINGS = 9
    w = bmesh.new()
    rings = []
    for x, r in PROF:
        if r < 1e-6:
            rings.append([w.verts.new((sx * x, 0.0, 0.0))])
        else:
            rings.append([w.verts.new((sx * x, r * math.cos(2 * math.pi * k / N), r * math.sin(2 * math.pi * k / N))) for k in range(N)])
    for i in range(len(PROF) - 1):
        a, b = rings[i], rings[i + 1]
        m = 0 if i < TIRE_RINGS else 1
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
    finish(w, 35)
    face_x = lambda r: (0.86 * hw + (r - 0.06) / 0.115 * 0.04 * hw) if r > 0.06 else 0.86 * hw + (0.06 - r) / 0.06 * 0.02 * hw
    def disc(cy, cz, rad, m, n=16):
        pts = []
        for q in range(n):
            t = 2 * math.pi * q / n
            yy, zz = cy + rad * math.cos(t), cz + rad * math.sin(t)
            pts.append((sx * (face_x(math.hypot(yy, zz)) + 0.0015), yy, zz))
        decal(w, pts, m, (sx, 0, 0))
    for q in range(5):
        t = 2 * math.pi * q / 5 + math.pi / 2
        disc(0.112 * math.cos(t), 0.112 * math.sin(t), 0.043, 2)
    disc(0.0, 0.0, 0.024, 3, 12)
    ob = new_obj(name, w, ["Tire", "Rim", "RimDark", "Badge"], root)
    ob.location = (sx * (TF if yc < 0 else TR), yc, WR)
    return ob

make_wheel("wheel-front-left", +1, YF_AX, HWF)
make_wheel("wheel-front-right", -1, YF_AX, HWF)
make_wheel("wheel-back-left", +1, YR_AX, HWR)
make_wheel("wheel-back-right", -1, YR_AX, HWR)

# ------------------------------------------------------------------ LampRig (shells 4.5-11.5 mm outside the lenses)
rig = bpy.data.objects.new("LampRig", None)
rig.empty_display_type = 'PLAIN_AXES'
scene.collection.objects.link(rig)
rig.parent = root

def lamp(name, boxes):
    lb = bmesh.new()
    st = []
    for b in boxes:
        box(lb, *b, 0, st)
    bmesh.ops.recalc_face_normals(lb, faces=lb.faces)
    new_obj(name, lb, ["LampShell"], rig)

FY = (FF - 0.0115, FF - 0.0045)
RY = (RF + 0.0045, RF + 0.0115)
for sx, side in ((1, "L"), (-1, "R")):
    lamp("Headlight_" + side, [(sx * 0.475, sx * 0.600, FY[0], FY[1], 0.345, 0.395),
                               (sx * 0.325, sx * 0.455, FY[0], FY[1], 0.268, 0.318)])
    lamp("TurnFront_" + side, [(sx * 0.600, sx * 0.735, FY[0], FY[1], 0.345, 0.395)])
    lamp("Brake_" + side, [(sx * 0.585, sx * 0.755, RY[0], RY[1], 0.545, 0.675)])
    lamp("TurnRear_" + side, [(sx * 0.760, sx * 0.880, RY[0], RY[1], 0.545, 0.675)])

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
        wv_ = ob.matrix_world @ v.co
        for i in range(3):
            mn[i] = min(mn[i], wv_[i])
            mx[i] = max(mx[i], wv_[i])
print("BODY BBOX", tuple(round(c, 3) for c in mn), tuple(round(c, 3) for c in mx), "TRIS", tris)
REPORT = {"bbox_min": [round(c, 3) for c in mn], "bbox_max": [round(c, 3) for c in mx], "body_tris": tris}
if OUT:
    bpy.ops.wm.save_as_mainfile(filepath=OUT)
    print("SAVED", OUT)
