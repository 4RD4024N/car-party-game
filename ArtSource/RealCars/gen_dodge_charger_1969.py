
"""
Dodge Charger 1969, built procedurally for Unity from measurements of the reference renders (ARABA_MODELI_TEKNIK.md):

  blender -b --python gen_dodge_charger_1969.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "dodge-charger-1969" -> body (+ body_cabin,
body_details), 4 wheel-*, LampRig. Export with export_realcar.py.
"""
import bpy, bmesh, math, sys
from mathutils import Vector

NAME = "dodge-charger-1969"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

if bpy.app.background:
    bpy.ops.wm.read_factory_settings(use_empty=True)
else:
    for _ob in list(bpy.data.objects):
        bpy.data.objects.remove(_ob, do_unlink=True)
    for _coll in (bpy.data.meshes, bpy.data.materials, bpy.data.cameras, bpy.data.lights):
        for _b in list(_coll):
            _coll.remove(_b)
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

mat("CarPaint", (0.20, 0.30, 0.43), 0.35, 0.30)
mat("Glass", (0.010, 0.018, 0.028), 0.0, 0.05)
mat("Chrome", (0.70, 0.71, 0.73), 1.0, 0.18)
mat("Tire", (0.015, 0.015, 0.015), 0.0, 0.9)
mat("Rim", (0.62, 0.64, 0.66), 0.8, 0.25)
mat("RimDark", (0.02, 0.02, 0.022), 0.0, 0.5)
mat("Trim", (0.012, 0.012, 0.014), 0.0, 0.6)
mat("LensClear", (0.45, 0.50, 0.54), 0.0, 0.1)
mat("LensAmber", (0.90, 0.32, 0.02), 0.0, 0.2)
mat("LensRed", (0.45, 0.015, 0.015), 0.0, 0.2)
mat("Underbody", (0.010, 0.010, 0.010), 0.0, 0.9)
mat("GrilleDark", (0.010, 0.010, 0.012), 0.0, 0.6)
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

def loft(stations, seg_mat, cap_mat, creases=(), crease_val=0.8):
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
    if creases:
        lay = bm.edges.layers.float.get("crease_edge") or bm.edges.layers.float.new("crease_edge")
        for k in range(len(rings) - 1):
            (R0, L0), (R1, L1) = rings[k], rings[k + 1]
            for j in creases:
                for A, B in ((R0[j], R1[j]), (L0[j], L1[j])):
                    e = bm.edges.get((A, B))
                    if e:
                        e[lay] = crease_val
    finish(bm)
    # recalc_face_normals can pick the wrong side on a lofted shell; a closed shell must have positive volume
    vol = 0.0
    for f in bm.faces:
        vs = [v.co for v in f.verts]
        for k in range(1, len(vs) - 1):
            vol += vs[0].dot(vs[k].cross(vs[k + 1])) / 6.0
    if vol < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    return bm

def densify(tab):
    """Insert a cubic-Hermite midpoint between consecutive rows (column 0 = station s)."""
    n, nc = len(tab), len(tab[0])
    def tang(i, c):
        if i == 0:
            return (tab[1][c] - tab[0][c]) / (tab[1][0] - tab[0][0])
        if i == n - 1:
            return (tab[-1][c] - tab[-2][c]) / (tab[-1][0] - tab[-2][0])
        return (tab[i + 1][c] - tab[i - 1][c]) / (tab[i + 1][0] - tab[i - 1][0])
    out = []
    for i in range(n - 1):
        out.append(tuple(tab[i]))
        h = tab[i + 1][0] - tab[i][0]
        row = [0.5 * (tab[i][0] + tab[i + 1][0])]
        for c in range(1, nc):
            row.append(0.5 * tab[i][c] + 0.125 * tang(i, c) * h + 0.5 * tab[i + 1][c] - 0.125 * tang(i + 1, c) * h)
        out.append(tuple(row))
    out.append(tuple(tab[-1]))
    return out

def bake(ob):
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    new_me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    old = ob.data
    for m in list(ob.modifiers):
        ob.modifiers.remove(m)
    ob.data = new_me
    bpy.data.meshes.remove(old)
    new_me.name = ob.name + "_mesh"

def post(ob, angle=40):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    finish(bm, angle)
    vol = 0.0
    for f in bm.faces:
        vs = [v.co for v in f.verts]
        for k in range(1, len(vs) - 1):
            vol += vs[0].dot(vs[k].cross(vs[k + 1])) / 6.0
    if vol < 0:                      # closed shell must have positive volume (normals outward)
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(ob.data)
    bm.free()


# ------------------------------------------------------------------ dimensions measured from the reference renders
# side view: 5.28 m = 1487 px -> 281.6 px/m. Front/back views: width/height = 1.51 -> body half width 1.147 m (roof 1.52 m).
YF0 = -2.640
HW = 1.147
WB_F, WB_R = YF0 + 0.994, YF0 + 3.995      # axle y from the wheel centres in the side view
TRACK_HALF = 0.925
WR = 0.343
TOP = [0.628, 0.916, 0.941, 0.966, 0.984, 1.001, 1.016, 1.026, 1.037, 1.044, 1.051, 1.058, 1.062, 1.065, 1.069, 1.069,
       1.069, 1.126, 1.172, 1.253, 1.332, 1.406, 1.477, 1.491, 1.502, 1.509, 1.516, 1.52, 1.52, 1.52, 1.516, 1.513,
       1.506, 1.498, 1.484, 1.466, 1.442, 1.406, 1.363, 1.321, 1.275, 1.232, 1.19, 1.143, 1.101, 1.094, 1.069, 1.058,
       1.044, 1.033, 1.019, 1.008, 0.991]       # side silhouette height every 0.1 m from the nose

def top_z(s):
    i = min(max(s / 0.1, 0.0), 51.999)
    i0 = int(i)
    t = i - i0
    return TOP[i0] * (1 - t) + TOP[i0 + 1] * t

# ------------------------------------------------------------------ lower body: s, bottom z, top z (centre line), width factor, crown
TUB = densify([
    (0.00, 0.50, 0.880, 0.880, 0.040),
    (0.10, 0.46, 0.916, 0.950, 0.060),
    (0.25, 0.38, 0.955, 0.980, 0.075),
    (0.50, 0.30, 1.001, 0.995, 0.090),
    (0.90, 0.25, 1.044, 1.000, 0.090),
    (1.40, 0.25, 1.069, 1.000, 0.085),
    (1.70, 0.25, 1.069, 0.990, 0.060),
    (2.10, 0.25, 1.052, 0.975, 0.030),
    (2.60, 0.25, 1.045, 0.968, 0.025),
    (3.10, 0.25, 1.045, 0.966, 0.025),
    (3.60, 0.25, 1.060, 0.985, 0.025),
    (4.10, 0.25, 1.085, 1.000, 0.025),
    (4.50, 0.30, 1.094, 0.975, 0.035),
    (4.70, 0.376, 1.060, 0.950, 0.035),
    (4.95, 0.395, 1.030, 0.930, 0.035),
    (5.15, 0.44, 1.000, 0.915, 0.035),
    (5.255, 0.55, 0.985, 0.885, 0.030),
    (5.28, 0.58, 0.985, 0.880, 0.030),
])

def tub_half(s, z0, z1, pf, c):
    y = YF0 + s
    xs = HW * pf
    h = z1 - z0
    zc = z1 - c
    return [(0.0, y, z0), (xs - 0.15, y, z0), (xs - 0.03, y, z0 + 0.06 * h), (xs, y, z0 + 0.22 * h),
            (xs, y, zc - 0.20 * h), (xs - 0.015, y, zc - 0.08 * h), (xs - 0.07, y, zc),
            (0.82 * xs, y, zc + 0.35 * c), (0.45 * xs, y, z1 - 0.15 * c), (0.0, y, z1)]

tub_bm = loft([tub_half(*t) for t in TUB],
              lambda j, k: 1 if j == 0 else 0,
              lambda j, k: 0, creases=(1, 3, 5, 6))

def cylinder_x(bm, x0, x1, yc, zc, R, N=40):
    a = [bm.verts.new((x0, yc + R * math.cos(2 * math.pi * i / N), zc + R * math.sin(2 * math.pi * i / N))) for i in range(N)]
    b = [bm.verts.new((x1, yc + R * math.cos(2 * math.pi * i / N), zc + R * math.sin(2 * math.pi * i / N))) for i in range(N)]
    for i in range(N):
        bm.faces.new((a[i], a[(i + 1) % N], b[(i + 1) % N], b[i]))
    bm.faces.new(a)
    bm.faces.new(b)

cut_bm = bmesh.new()
for sx in (1, -1):
    for yc in (WB_F, WB_R):
        cylinder_x(cut_bm, sx * 0.60, sx * 1.35, yc, WR, 0.40)
bmesh.ops.recalc_face_normals(cut_bm, faces=cut_bm.faces)

root = bpy.data.objects.new(NAME, None)
root.empty_display_type = 'PLAIN_AXES'
scene.collection.objects.link(root)

body = new_obj("body", tub_bm, ["CarPaint", "Underbody"], root)
sub = body.modifiers.new("smooth", 'SUBSURF')
sub.levels = 1
sub.render_levels = 1
bake(body)
cutter = new_obj("cutter", cut_bm, ["Underbody"])
mod = body.modifiers.new("arches", 'BOOLEAN')
mod.operation = 'DIFFERENCE'
mod.object = cutter
mod.solver = 'EXACT'
try:
    mod.material_mode = 'TRANSFER'
except Exception as e:
    print("material_mode not set:", e)
bake(body)
bpy.data.objects.remove(cutter)
post(body, 40)
print("body materials:", [m.name for m in body.data.materials], "polys:", len(body.data.polygons))

ys = [v.co.y for v in body.data.vertices]
YF, YB = min(ys), max(ys)
print("nose y", round(YF, 4), "tail y", round(YB, 4))

def surface_x(y, z):
    best = 0.0
    for v in body.data.vertices:
        if abs(v.co.y - y) < 0.14 and abs(v.co.z - z) < 0.10:
            best = max(best, abs(v.co.x))
    return best

# ------------------------------------------------------------------ greenhouse: roof line = measured silhouette
def clip(v, a, b):
    return max(a, min(b, v))

CS_ = [1.70, 1.80, 1.90, 2.00, 2.10, 2.20, 2.30, 2.45, 2.80, 3.20, 3.50, 3.68, 3.85, 4.08, 4.31, 4.45]
CAB_T = []
for s in CS_:
    zt = top_z(s) + 0.015
    zb = 1.050 if s < 3.4 else 1.050 + (s - 3.4) * 0.043
    xbf = 0.82 if s <= 3.0 else 0.82 - (s - 3.0) * 0.04
    xtf = clip(0.58 + 0.75 * (1.52 - zt), 0.58, 0.82)
    if s >= 4.4:
        zt = zb + 0.006
    CAB_T.append((s, zb, zt, HW * xbf, HW * xtf))
CAB = densify(CAB_T)
CS = [r[0] for r in CAB]

def cab_half(s, zb, zt, xb, xt):
    y = YF0 + s
    return [(0.0, y, 0.92), (xb - 0.02, y, 0.92), (xb, y, zb), ((xb + xt) / 2 + 0.01, y, (zb + zt) / 2),
            (xt + 0.015, y, zt - 0.05), (xt * 0.55, y, zt - 0.004), (0.0, y, zt)]

def cab_mat(j, k):
    sm = 0.5 * (CS[k] + CS[k + 1])
    if j >= 4:                       # top faces: windshield and rear window only (top-down photo), roof + deck painted
        return 1 if (1.70 <= sm < 2.20 or 3.85 <= sm < 4.31) else 0
    if j in (2, 3):                  # door glass from the A-pillar vent window, B-pillar strip painted, quarter glass ends at s 3.68
        return 1 if (1.95 <= sm < 3.00 or 3.10 <= sm < 3.68) else 0
    return 0

cab_bm = loft([cab_half(*r) for r in CAB], cab_mat, lambda j, k: 0, creases=(2, 4))
cab = new_obj("body_cabin", cab_bm, ["CarPaint", "Glass"], body)
sub = cab.modifiers.new("smooth", 'SUBSURF')
sub.levels = 1
sub.render_levels = 1
bake(cab)
post(cab, 40)


# ------------------------------------------------------------------ top details (measured from the top-down photo charger.jpeg)
# hood: centre crease, two forward-facing blisters with dark mouths, panel seams; cowl vents; fuel cap; boot-lid seams
from mathutils.bvhtree import BVHTree
bpy.context.view_layer.update()
_bvh = BVHTree.FromObject(body, bpy.context.evaluated_depsgraph_get())
def surf(x, y, fallback=1.0):
    hit = _bvh.ray_cast(Vector((x, y, 2.5)), Vector((0.0, 0.0, -1.0)))
    return hit[0].z if hit[0] is not None else fallback

TM = ["CarPaint", "GrilleDark", "Trim", "Chrome"]
tb = bmesh.new()
def orient_f(f, out):
    f.normal_update()
    if f.normal.dot(Vector(out)) < 0:
        f.normal_flip()
def tface(vs, m, out, smooth=False):
    vs = list(dict.fromkeys(vs))
    if len(vs) < 3:
        return
    f = tb.faces.new(vs)
    f.material_index = TM.index(m)
    orient_f(f, out)
    f.smooth = smooth

def bump(x_of, hw_of, s_of, h_of, na, nb, m="CarPaint", mouth=False, lift=0.0015):
    rows = []
    for i in range(na + 1):
        a = i / na
        y = YF0 + s_of(a)
        hw = hw_of(a)
        h = h_of(a)
        row = []
        for j in range(nb + 1):
            u = -1.0 + 2.0 * j / nb
            x = x_of(a) + u * hw
            prof = math.cos(u * math.pi / 2) ** 0.6 if abs(u) < 0.999 else 0.0
            row.append(tb.verts.new((x, y, surf(x, y) + lift + h * prof)))
        rows.append(row)
    for i in range(na):
        for j in range(nb):
            tface((rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j]), m, (0, 0, 1), True)
    if mouth:
        r0 = rows[0]
        g = [r0[0]] + [tb.verts.new((v.co.x, v.co.y, surf(v.co.x, v.co.y) + lift)) for v in r0[1:-1]] + [r0[-1]]
        for j in range(nb):
            tface((g[j], g[j + 1], r0[j + 1], r0[j]), "GrilleDark" if 1 <= j <= nb - 2 else "CarPaint", (0, -1, 0))

for sx in (1, -1):
    bump(lambda a, sx=sx: sx * 0.46, lambda a: 0.17 + 0.05 * a, lambda a: 0.62 + 0.72 * a,
         lambda a: 0.042 * (1 - a) ** 0.9, 16, 10, mouth=True)
bump(lambda a: 0.0, lambda a: 0.03, lambda a: 0.07 + 1.12 * a, lambda a: 0.011 * math.sin(math.pi * a) ** 0.6, 28, 6)

def strip(pts, w, m, lift=0.0025):
    L, R = [], []
    for k, (x, y) in enumerate(pts):
        if k == 0:
            dx, dy = pts[1][0] - x, pts[1][1] - y
        elif k == len(pts) - 1:
            dx, dy = x - pts[k - 1][0], y - pts[k - 1][1]
        else:
            dx, dy = pts[k + 1][0] - pts[k - 1][0], pts[k + 1][1] - pts[k - 1][1]
        n = math.hypot(dx, dy)
        px, py = -dy / n * w / 2, dx / n * w / 2
        a, b = (x + px, y + py), (x - px, y - py)
        L.append(tb.verts.new((a[0], a[1], surf(*a) + lift)))
        R.append(tb.verts.new((b[0], b[1], surf(*b) + lift)))
    for k in range(len(pts) - 1):
        tface((L[k], L[k + 1], R[k + 1], R[k]), m, (0, 0, 1))

def lin(a, b, n):
    return [a + (b - a) * i / (n - 1) for i in range(n)]
HS = 0.73                                    # hood seam half width
for sx in (1, -1):
    strip([(sx * HS, YF0 + s) for s in lin(0.09, 1.545, 19)], 0.006, "Trim")
strip([(x, YF0 + 0.09) for x in lin(-HS, HS, 19)], 0.006, "Trim")
strip([(x, YF0 + 1.545) for x in lin(-HS, HS, 19)], 0.006, "Trim")
# boot lid
BS = 0.78
strip([(x, YF0 + 4.57) for x in lin(-BS, BS, 17)], 0.006, "Trim")
for sx in (1, -1):
    strip([(sx * BS, YF0 + s) for s in lin(4.57, 5.15, 9)], 0.006, "Trim")
# cowl vents (two dark louvre panels each side of the centre line, in front of the windshield)
for sx in (1, -1):
    na, nb = 3, 8
    g = [[tb.verts.new((sx * x, YF0 + s, surf(sx * x, YF0 + s) + 0.003)) for x in lin(0.09, 0.57, nb + 1)] for s in lin(1.56, 1.67, na + 1)]
    for i in range(na):
        for j in range(nb):
            tface((g[i][j], g[i][j + 1], g[i + 1][j + 1], g[i + 1][j]), "GrilleDark", (0, 0, 1))
    for xl in lin(0.17, 0.49, 5):
        strip([(sx * xl, YF0 + s) for s in lin(1.562, 1.668, 4)], 0.004, "Trim", 0.0035)
# fuel cap on the left rear deck
gx, gy = 0.86, YF0 + 4.54
zc = max(surf(gx + dx, gy + dy) for dx, dy in ((0.06, 0), (-0.06, 0), (0, 0.06), (0, -0.06), (0, 0))) + 0.002
for r_, dz, m in ((0.058, 0.0, "Trim"), (0.048, 0.004, "Chrome"), (0.030, 0.0075, "Trim")):
    tface([tb.verts.new((gx + r_ * math.cos(2 * math.pi * k / 18), gy + r_ * math.sin(2 * math.pi * k / 18), zc + dz)) for k in range(18)], m, (0, 0, 1))
new_obj("body_top", tb, TM, body)
print("top details done")


# ------------------------------------------------------------------ chrome windshield moulding
_bvh_cab = BVHTree.FromObject(cab, bpy.context.evaluated_depsgraph_get())
def surf_c(x, y):
    z = surf(x, y, -9.0)
    hit = _bvh_cab.ray_cast(Vector((x, y, 2.5)), Vector((0.0, 0.0, -1.0)))
    if hit[0] is not None:
        z = max(z, hit[0].z)
    return z
mb = bmesh.new()
def ribbon(pts, w, lift=0.014):
    L, R = [], []
    for k, (x, y) in enumerate(pts):
        if k == 0:
            dx, dy = pts[1][0] - x, pts[1][1] - y
        elif k == len(pts) - 1:
            dx, dy = x - pts[k - 1][0], y - pts[k - 1][1]
        else:
            dx, dy = pts[k + 1][0] - pts[k - 1][0], pts[k + 1][1] - pts[k - 1][1]
        n = math.hypot(dx, dy)
        px, py = -dy / n * w / 2, dx / n * w / 2
        a, b = (x + px, y + py), (x - px, y - py)
        L.append(mb.verts.new((a[0], a[1], surf_c(*a) + lift)))
        R.append(mb.verts.new((b[0], b[1], surf_c(*b) + lift)))
    for k in range(len(pts) - 1):
        f = mb.faces.new((L[k], L[k + 1], R[k + 1], R[k]))
        f.material_index = 0
        f.normal_update()
        if f.normal.z < 0:
            f.normal_flip()
        f.smooth = False
WS0, WS1 = 1.70, 2.20
wrows = [r for r in CAB if WS0 - 1e-6 <= r[0] <= WS1 + 1e-6]
for sx in (1, -1):
    _side = [(sx * (r[4] + 0.015), YF0 + r[0]) for r in wrows]
    _dense = []
    for _a, _b in zip(_side[:-1], _side[1:]):
        _dense += [(_a[0] + (_b[0] - _a[0]) * t_ / 3, _a[1] + (_b[1] - _a[1]) * t_ / 3) for t_ in range(3)]
    _dense.append(_side[-1])
    ribbon(_dense, 0.038)
for r, d_ in ((wrows[0], 0.018), (wrows[-1], -0.018)):
    xe = r[4] + 0.015
    ribbon([(x, YF0 + r[0] + d_) for x in lin(-xe, xe, 40)], 0.038)
new_obj("body_trim", mb, ["CarPaint"], body)
print("windshield trim done")

# ------------------------------------------------------------------ details (positions measured from the front/back/side renders)
DM = ["Chrome", "Trim", "GrilleDark", "LensClear", "LensAmber", "LensRed", "Underbody"]
def mi(n):
    return DM.index(n)
d = bmesh.new()
GY, RY = YF, YB
DEEP = 0.08

# front: chrome bumper with wrap-around ends and two guards
box(d, -1.06, 1.06, GY - 0.03, GY + 0.13, 0.47, 0.58, mi("Chrome"))
for sx in (1, -1):
    box(d, sx * 1.03, sx * 1.12, GY + 0.05, GY + 0.36, 0.47, 0.58, mi("Chrome"))
    box(d, sx * 0.274, sx * 0.306, GY - 0.05, GY - 0.010, 0.30, 0.60, mi("Chrome"))
# grille: two wide black panels, chrome frame and divider
for sx in (1, -1):
    box(d, sx * 0.03, sx * 1.015, GY - 0.008, GY + DEEP, 0.58, 0.80, mi("GrilleDark"))
    box(d, sx * 1.015, sx * 1.04, GY - 0.012, GY + DEEP, 0.56, 0.82, mi("Chrome"))
box(d, -1.04, 1.04, GY - 0.012, GY + DEEP, 0.80, 0.82, mi("Chrome"))
box(d, -1.04, 1.04, GY - 0.012, GY + DEEP, 0.56, 0.58, mi("Chrome"))
box(d, -0.03, 0.03, GY - 0.016, GY + DEEP, 0.56, 0.82, mi("Chrome"))
for sx in (1, -1):
    cyl_y(d, sx * 0.85, 0.69, 0.085, GY - 0.0105, GY + DEEP, 16, mi("LensClear"))
    cyl_y(d, sx * 0.79, 0.376, 0.068, GY - 0.004, GY + DEEP, 16, mi("Chrome"))
    cyl_y(d, sx * 0.79, 0.376, 0.054, GY - 0.0085, GY + DEEP, 16, mi("LensAmber"))
    xm = surface_x(YF0 + 0.40, 0.59)
    box(d, sx * (xm - 0.03), sx * (xm + 0.012), YF0 + 0.35, YF0 + 0.45, 0.56, 0.62, mi("LensAmber"))
# rear: black recess, wide red lenses, chrome bumper, exhaust tips
box(d, -1.07, 1.07, RY - DEEP, RY + 0.008, 0.66, 0.89, mi("GrilleDark"))
box(d, -1.05, 1.05, RY - 0.09, RY + 0.03, 0.58, 0.70, mi("Chrome"))
for sx in (1, -1):
    box(d, sx * 0.21, sx * 0.98, RY - DEEP, RY + 0.0115, 0.705, 0.825, mi("LensRed"))
    box(d, sx * 1.00, sx * 1.08, RY - 0.38, RY - 0.03, 0.58, 0.70, mi("Chrome"))
    box(d, sx * 0.57, sx * 0.70, RY - 0.25, RY - 0.02, 0.34, 0.41, mi("Chrome"))
    xm = surface_x(YF0 + 5.12, 0.65)
    box(d, sx * (xm - 0.03), sx * (xm + 0.012), YF0 + 5.07, YF0 + 5.18, 0.62, 0.68, mi("LensRed"))
    # mirrors, door handles, door shut lines
    box(d, sx * 0.84, sx * 0.95, -0.665, -0.635, 1.03, 1.09, mi("Chrome"))
    box(d, sx * 0.94, sx * 1.00, -0.72, -0.58, 1.08, 1.17, mi("Chrome"))
    xh = surface_x(0.30, 0.90)
    box(d, sx * (xh - 0.02), sx * (xh + 0.022), 0.20, 0.38, 0.88, 0.915, mi("Chrome"))
    for yl in (YF0 + 1.72, YF0 + 3.05):
        xl = surface_x(yl, 0.65)
        box(d, sx * (xl - 0.02), sx * (xl + 0.003), yl - 0.0035, yl + 0.0035, 0.34, 0.96, mi("Trim"))
    xl = surface_x(-0.25, 0.40)
    box(d, sx * (xl - 0.02), sx * (xl + 0.003), YF0 + 1.72, YF0 + 3.05, 0.337, 0.3435, mi("Trim"))
finish(d, 80)
for f in d.faces:
    f.smooth = False
new_obj("body_details", d, DM, body)

# ------------------------------------------------------------------ wheels (tyre 0.27 m wide, 0.343 m radius, 0.235 m rim)
PROF = [(-0.105, 0.0), (-0.105, 0.240), (-0.125, 0.262), (-0.135, 0.300), (-0.120, 0.330), (-0.090, 0.343),
        (0.090, 0.343), (0.120, 0.330), (0.135, 0.300), (0.125, 0.262), (0.112, 0.240), (0.118, 0.232),
        (0.118, 0.205), (0.118, 0.0)]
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
    def add_poly(pts, mi_):
        f = w.faces.new([w.verts.new(p) for p in pts])
        f.material_index = mi_
        f.normal_update()
        if f.normal.x * sx < 0:
            f.normal_flip()
        f.smooth = False
    x1 = 0.118 + 0.0012
    x2 = x1 + 0.0012
    x3 = x2 + 0.0012
    add_poly([(sx * x1, 0.205 * math.cos(2 * math.pi * t / 24), 0.205 * math.sin(2 * math.pi * t / 24)) for t in range(24)], 2)
    for q in range(5):
        a0 = 2 * math.pi * q / 5 + 0.31
        ca, sa = math.cos(a0), math.sin(a0)
        pa, pb = -sa, ca
        pts = []
        for r_, hw in ((0.055, 0.020), (0.212, 0.032)):
            pts.append((sx * x2, r_ * ca + hw * pa, r_ * sa + hw * pb))
        for r_, hw in ((0.212, 0.032), (0.055, 0.020)):
            pts.append((sx * x2, r_ * ca - hw * pa, r_ * sa - hw * pb))
        add_poly(pts, 1)
    add_poly([(sx * x3, 0.058 * math.cos(2 * math.pi * t / 12), 0.058 * math.sin(2 * math.pi * t / 12)) for t in range(12)], 1)
    ob = new_obj(name, w, ["Tire", "Rim", "RimDark"], root)
    ob.location = (sx * TRACK_HALF, yc, WR)
    return ob

make_wheel("wheel-front-left", +1, WB_F)
make_wheel("wheel-front-right", -1, WB_F)
make_wheel("wheel-back-left", +1, WB_R)
make_wheel("wheel-back-right", -1, WB_R)

# ------------------------------------------------------------------ LampRig (every shell sits 5-7 mm outside its lens)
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

HY = (GY - 0.0185, GY - 0.0165)
TY = (GY - 0.0155, GY - 0.0135)
BY = (RY + 0.0165, RY + 0.0185)
for sx, side in ((1, "L"), (-1, "R")):
    lamp("Headlight_" + side, [("cyl", sx * 0.85, 0.69, 0.088, HY[0], HY[1], 16)])
    lamp("TurnFront_" + side, [("cyl", sx * 0.79, 0.376, 0.056, TY[0], TY[1], 16)])
    lamp("Brake_" + side, [("box", sx * 0.21, sx * 0.98, BY[0], BY[1], 0.705, 0.825)])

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
    if ob.name.startswith("wheel"):
        continue
    for v in ob.data.vertices:
        w = ob.matrix_world @ v.co
        for i in range(3):
            mn[i] = min(mn[i], w[i])
            mx[i] = max(mx[i], w[i])
print("BODY BBOX", tuple(round(c, 3) for c in mn), tuple(round(c, 3) for c in mx), "TRIS", tris)
# side silhouette check against the reference (max z per 0.1 m)
err = []
for i in range(2, 52):
    s = i * 0.1
    zs = [v.co.z for o in (body, cab) for v in o.data.vertices if abs(v.co.y - (YF0 + s)) < 0.05]
    if zs:
        err.append(round(max(zs) - TOP[i], 3))
print("SILHOUETTE ERR", min(err), max(err))
if OUT:
    bpy.ops.wm.save_as_mainfile(filepath=OUT)
    print("SAVED", OUT)
