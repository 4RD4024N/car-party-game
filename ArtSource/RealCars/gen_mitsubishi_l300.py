"""
Mitsubishi L300 high-roof minibus (reference: trans*.jpeg), built procedurally for Unity (ARABA_MODELI_TEKNIK.md):

  blender -b --python gen_mitsubishi_l300.py -- <out .blend>

Blender: Z up, front -Y, car's left +X, metres, ground Z=0. Root empty "mitsubishi-l300" -> body (+ body_details), 4 wheel-*, LampRig.
Then export with export_realcar.py (LampRig stays an empty here; the exporter converts it).
"""
import bpy, bmesh, math, sys
from mathutils import Vector

NAME = "mitsubishi-l300"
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

mat("CarPaint", (0.45, 0.58, 0.76), 0.35, 0.3)
mat("Cladding", (0.035, 0.040, 0.050), 0.0, 0.7)
mat("Glass", (0.010, 0.018, 0.030), 0.0, 0.05)
mat("Chrome", (0.62, 0.62, 0.64), 1.0, 0.25)
mat("Tire", (0.015, 0.015, 0.015), 0.0, 0.9)
mat("Rim", (0.62, 0.64, 0.66), 0.6, 0.35)
mat("RimDark", (0.02, 0.02, 0.02), 0.0, 0.6)
mat("Trim", (0.012, 0.012, 0.014), 0.0, 0.6)
mat("LensClear", (0.50, 0.55, 0.58), 0.0, 0.1)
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

DM = ["Chrome", "GrilleDark", "LensClear", "LensAmber", "LensRed", "LensWhite", "Trim", "Glass", "CarPaint", "Cladding", "Underbody"]
def mi(n):
    return DM.index(n)

def box(bm, x0, x1, y0, y1, z0, z1, m=0):
    x0, x1 = min(x0, x1), max(x0, x1)
    vs = [bm.verts.new(p) for p in [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
                                     (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]]
    for idx in [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]:
        f = bm.faces.new([vs[i] for i in idx])
        f.material_index = m

def finish(bm, angle=38):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = True
    lim = math.radians(angle)
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > lim:
            e.smooth = False

def orient(f, outward):
    f.normal_update()
    if f.normal.dot(Vector(outward)) < 0:
        f.normal_flip()

def poly(bm, pts3, m, outward):
    f = bm.faces.new([bm.verts.new(p) for p in pts3])
    f.material_index = m
    orient(f, outward)
    f.smooth = False

# ------------------------------------------------------------------ dimensions
WB_HALF = 1.21          # wheelbase 2.42, axles at y = -1.21 / +1.21
TRACK_HALF = 0.70
WR = 0.35               # wheel radius
YF, YR = -2.165, 2.03   # vertical front / rear faces (lamp zone)

# half width of the body as a function of height (tumblehome above the beltline)
ZS = [0.38, 0.55, 1.15, 1.87, 2.10]
WS = [0.80, 0.845, 0.845, 0.71, 0.63]
def wz(z):
    if z <= ZS[0]:
        return WS[0]
    for i in range(len(ZS) - 1):
        if z <= ZS[i + 1]:
            t = (z - ZS[i]) / (ZS[i + 1] - ZS[i])
            return WS[i] + (WS[i + 1] - WS[i]) * t
    return WS[-1]

def interp(pl, z):
    for i in range(len(pl) - 1):
        if pl[i][0] <= z <= pl[i + 1][0]:
            t = (z - pl[i][0]) / (pl[i + 1][0] - pl[i][0])
            return pl[i][1] + (pl[i + 1][1] - pl[i][1]) * t
    return pl[-1][1]

# side silhouette: (z, y) of the front and rear boundary
FRONT = [(0.40, -2.12), (0.62, -2.19), (0.78, -2.165), (0.95, -2.165), (1.15, -2.10), (1.275, -1.84),
         (1.5725, -1.60), (1.87, -1.36), (1.97, -1.20), (2.05, -1.02), (2.10, -0.84)]
REAR = [(0.40, 1.95), (0.78, 2.03), (1.275, 2.03), (1.50, 1.94), (1.87, 1.87), (2.05, 1.82), (2.10, 1.72)]
LEVELS = sorted(set([z for z, _ in FRONT] + [z for z, _ in REAR] + [0.55, 1.15]))
NC = 9

# ------------------------------------------------------------------ painted shell ("body")
def build_shell():
    bm = bmesh.new()
    rows = []
    for z in LEVELS:
        w = wz(z)
        yf, yr = interp(FRONT, z), interp(REAR, z)
        ys = [yf + (yr - yf) * j / (NC - 1) for j in range(NC)]
        rows.append(([bm.verts.new((w, y, z)) for y in ys], [bm.verts.new((-w, y, z)) for y in ys]))
    for i in range(len(LEVELS) - 1):
        (L0, R0), (L1, R1) = rows[i], rows[i + 1]
        for j in range(NC - 1):
            bm.faces.new((L0[j], L0[j + 1], L1[j + 1], L1[j]))
            bm.faces.new((R0[j + 1], R0[j], R1[j], R1[j + 1]))
        bm.faces.new((L0[0], R0[0], R1[0], L1[0]))
        bm.faces.new((R0[NC - 1], L0[NC - 1], L1[NC - 1], R1[NC - 1]))
    L, R = rows[0]
    for j in range(NC - 1):
        bm.faces.new((L[j], R[j], R[j + 1], L[j + 1]))
    L, R = rows[-1]
    for j in range(NC - 1):
        bm.faces.new((L[j], L[j + 1], R[j + 1], R[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        c, n = f.calc_center_median(), f.normal
        if n.z < -0.6:
            f.material_index = 2
        elif abs(n.x) > 0.5 and c.z < 0.62:
            f.material_index = 1
        else:
            f.material_index = 0
    edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(35)
             and not all(v.co.z < 0.405 for v in e.verts)]
    try:
        bmesh.ops.bevel(bm, geom=edges, offset=0.04, segments=2, profile=0.5, affect='EDGES', clamp_overlap=True, loop_slide=True)
    except Exception as ex:
        print("bevel failed:", ex)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm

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
        cylinder_x(cut_bm, sx * 0.50, sx * 1.02, yc, WR, 0.46)
bmesh.ops.recalc_face_normals(cut_bm, faces=cut_bm.faces)

root = bpy.data.objects.new(NAME, None)
root.empty_display_type = 'PLAIN_AXES'
scene.collection.objects.link(root)

body = new_obj("body", build_shell(), ["CarPaint", "Cladding", "Underbody"], root)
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
bm.to_mesh(new_me)
bm.free()
print("body materials:", [m.name for m in new_me.materials], "polys:", len(new_me.polygons))

# ------------------------------------------------------------------ details
d = bmesh.new()

def flare(bm_, sx, yc, r0=0.455, r1=0.505, a0=-8, a1=188, x0=0.80, x1=0.872, n=16):
    angs = [math.radians(a0 + (a1 - a0) * i / n) for i in range(n + 1)]
    def ring(r, x):
        return [bm_.verts.new((sx * x, yc + r * math.cos(a), WR + r * math.sin(a))) for a in angs]
    io, ii, bo, bi = ring(r1, x1), ring(r0, x1), ring(r1, x0), ring(r0, x0)
    m = mi("Cladding")
    for i in range(n):
        for q in ((io[i], io[i + 1], ii[i + 1], ii[i]), (bo[i], bo[i + 1], io[i + 1], io[i]),
                  (ii[i], ii[i + 1], bi[i + 1], bi[i]), (bo[i], bi[i], bi[i + 1], bo[i + 1])):
            bm_.faces.new(q).material_index = m
    bm_.faces.new((io[0], ii[0], bi[0], bo[0])).material_index = m
    bm_.faces.new((io[n], bo[n], bi[n], ii[n])).material_index = m

# bumpers
box(d, -0.845, 0.845, -2.30, -2.10, 0.38, 0.70, mi("Cladding"))
box(d, -0.845, 0.845, 1.90, 2.10, 0.38, 0.66, mi("Cladding"))
box(d, -0.46, 0.46, -2.305, -2.29, 0.42, 0.50, mi("Trim"))
box(d, -0.46, 0.46, -2.305, -2.29, 0.54, 0.62, mi("Trim"))
# front: grille, chrome strip
box(d, -0.46, 0.46, YF - 0.035, YF + 0.010, 0.765, 0.915, mi("GrilleDark"))
for zc in (0.80, 0.84, 0.88):
    box(d, -0.46, 0.46, YF - 0.038, YF + 0.010, zc, zc + 0.006, mi("Trim"))
box(d, -0.57, 0.57, YF - 0.006, YF + 0.004, 0.715, 0.727, mi("Chrome"))
# rear handle
box(d, -0.065, 0.065, YR - 0.004, YR + 0.024, 0.76, 0.83, mi("Trim"))

for sx in (1, -1):
    # bumper corner lamps (decor, not a lamp node)
    box(d, sx * 0.60, sx * 0.75, -2.305, -2.29, 0.52, 0.60, mi("LensAmber"))
    box(d, sx * 0.46, sx * 0.60, -2.305, -2.29, 0.50, 0.58, mi("Trim"))
    # front lamp housing + lenses
    box(d, sx * 0.50, sx * 0.83, YF - 0.002, YF + 0.02, 0.765, 0.945, mi("Trim"))
    box(d, sx * 0.52, sx * 0.70, YF - 0.004, YF + 0.012, 0.78, 0.93, mi("LensClear"))
    box(d, sx * 0.725, sx * 0.815, YF - 0.004, YF + 0.012, 0.78, 0.93, mi("LensAmber"))
    # rear lamp housing + lenses
    box(d, sx * 0.70, sx * 0.835, YR - 0.02, YR + 0.002, 0.785, 1.205, mi("Trim"))
    box(d, sx * 0.715, sx * 0.82, YR - 0.012, YR + 0.004, 1.06, 1.19, mi("LensAmber"))
    box(d, sx * 0.715, sx * 0.82, YR - 0.012, YR + 0.004, 0.95, 1.06, mi("LensWhite"))
    box(d, sx * 0.715, sx * 0.82, YR - 0.012, YR + 0.004, 0.80, 0.95, mi("LensRed"))
    # handles, sliding-door rail, sill step, mirror, roof seam strip, mud flap
    box(d, sx * 0.838, sx * 0.870, -0.90, -0.75, 1.13, 1.17, mi("Trim"))
    box(d, sx * 0.838, sx * 0.870, -0.45, -0.39, 1.03, 1.18, mi("Trim"))
    box(d, sx * 0.840, sx * 0.862, 0.65, 1.62, 1.00, 1.035, mi("Chrome"))
    box(d, sx * 0.840, sx * 0.862, 0.65, 1.62, 1.035, 1.07, mi("Trim"))
    box(d, sx * 0.765, sx * 0.865, -0.65, 1.09, 0.29, 0.37, mi("Trim"))
    box(d, sx * 0.80, sx * 0.866, -0.55, 1.00, 0.355, 0.365, mi("Chrome"))
    box(d, sx * 0.86, sx * 0.98, -1.70, -1.60, 1.24, 1.47, mi("Trim"))
    box(d, sx * 0.80, sx * 0.87, -1.66, -1.62, 1.30, 1.36, mi("Trim"))
    box(d, sx * 0.700, sx * 0.735, -1.30, 1.84, 1.855, 1.895, mi("CarPaint"))
    box(d, sx * 0.57, sx * 0.82, 1.595, 1.620, 0.24, 0.62, mi("Cladding"))
    flare(d, sx, -WB_HALF)
    flare(d, sx, WB_HALF)

bmesh.ops.recalc_face_normals(d, faces=d.faces)    # closed boxes done; panels below are oriented by hand

def side_panel(sx, pts, off, m):
    poly(d, [(sx * (wz(z) + off), y, z) for y, z in pts], m, (sx, 0, 0))

def rect(y0, y1, z0, z1, g=0.0):
    return [(y0 - g, z0 - g), (y1 + g, z0 - g), (y1 + g, z1 + g), (y0 - g, z1 + g)]

for sx in (1, -1):
    # windows: front door (slanted front edge), sliding door pair, rear pair
    fd = [(-1.545, 1.325), (-0.725, 1.325), (-0.725, 1.78), (-1.335, 1.78)]
    cx = sum(p[0] for p in fd) / 4.0
    cz = sum(p[1] for p in fd) / 4.0
    side_panel(sx, [(cx + (y - cx) * 1.045, cz + (z - cz) * 1.045) for y, z in fd], 0.0015, mi("Trim"))
    side_panel(sx, fd, 0.0035, mi("Glass"))
    side_panel(sx, rect(-0.50, 0.575, 1.30, 1.79, 0.02), 0.0015, mi("Trim"))
    side_panel(sx, rect(-0.49, 0.03, 1.31, 1.78), 0.0035, mi("Glass"))
    side_panel(sx, rect(0.05, 0.565, 1.31, 1.78), 0.0035, mi("Glass"))
    side_panel(sx, rect(0.663, 1.78, 1.29, 1.80, 0.02), 0.0015, mi("Trim"))
    side_panel(sx, rect(0.675, 1.20, 1.31, 1.78), 0.0035, mi("Glass"))
    side_panel(sx, rect(1.22, 1.765, 1.31, 1.78), 0.0035, mi("Glass"))
    # door shut lines and the beltline crease
    for y, z1 in ((-1.80, 1.20), (-0.68, 1.30), (-0.56, 1.30), (0.62, 1.30)):
        side_panel(sx, rect(y - 0.003, y + 0.003, 0.62, z1), 0.002, mi("Trim"))
    side_panel(sx, rect(-2.09, 1.98, 1.000, 1.012), 0.002, mi("Trim"))

# windshield (plane through the silhouette), wipers
A, D, NRM = (-1.84, 1.275), (0.48, 0.595), (-0.778, 0.628)
def wpt(u, t, off):
    return (u, A[0] + D[0] * t + NRM[0] * off, A[1] + D[1] * t + NRM[1] * off)
def wind(t0, t1, margin, off, m):
    pts = []
    for t in (t0, t1):
        h = wz(A[1] + D[1] * t) - margin
        pts.append((t, h))
    (ta, ha), (tb, hb) = pts
    poly(d, [wpt(-ha, ta, off), wpt(ha, ta, off), wpt(hb, tb, off), wpt(-hb, tb, off)], m, (0, NRM[0], NRM[1]))
wind(0.04, 0.945, 0.065, 0.0015, mi("Trim"))
wind(0.08, 0.90, 0.09, 0.0035, mi("Glass"))
for (u0, u1) in ((-0.57, -0.02), (0.0, 0.60)):
    poly(d, [wpt(u0, 0.05, 0.006), wpt(u1, 0.115, 0.006), wpt(u1, 0.128, 0.006), wpt(u0, 0.063, 0.006)], mi("Trim"), (0, NRM[0], NRM[1]))

# rear window on the (two-slope) rear face
def rear_panel(h, z0, z1, off, m):
    zs = [z0, 1.50, z1] if z0 < 1.50 < z1 else [z0, z1]
    for za, zb in zip(zs[:-1], zs[1:]):
        ya, yb = interp(REAR, za) + off, interp(REAR, zb) + off
        poly(d, [(-h, ya, za), (h, ya, za), (h, yb, zb), (-h, yb, zb)], m, (0, 1, 0.3))
rear_panel(0.615, 1.285, 1.785, 0.0015, mi("Trim"))
rear_panel(0.585, 1.315, 1.755, 0.0035, mi("Glass"))

for f in d.faces:
    f.smooth = False
new_obj("body_details", d, DM, body)

# ------------------------------------------------------------------ wheels
PROF = [(-0.080, 0.0), (-0.080, 0.19), (-0.100, 0.23), (-0.105, 0.28), (-0.098, 0.325), (-0.075, 0.350),
        (0.075, 0.350), (0.098, 0.325), (0.105, 0.28), (0.100, 0.23), (0.085, 0.205),
        (0.080, 0.190), (0.068, 0.170), (0.068, 0.045), (0.085, 0.040), (0.085, 0.0)]
def make_wheel(name, sx, yc):
    N = 32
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
            w.faces.new(vs).material_index = m
    bmesh.ops.recalc_face_normals(w, faces=w.faces)
    for f in w.faces:
        f.smooth = True
    for e in w.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(35):
            e.smooth = False
    # five dark holes in the steel wheel
    for q in range(5):
        a0 = 2 * math.pi * q / 5
        dl = math.radians(11)
        quad = []
        for r, da in ((0.095, -dl), (0.095, dl), (0.145, dl * 0.8), (0.145, -dl * 0.8)):
            quad.append(w.verts.new((sx * (0.068 + 0.0012), r * math.cos(a0 + da), r * math.sin(a0 + da))))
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

FY = (YF - 0.0125, YF - 0.0055)    # lens fronts end up 4.6 mm out (2.5 mm above the 2 mm housing, see realcar_zfix)
RY = (YR + 0.0055, YR + 0.0125)
for sx, side in ((1, "L"), (-1, "R")):
    lamp("Headlight_" + side, [(sx * 0.52, sx * 0.70, FY[0], FY[1], 0.78, 0.93)])
    lamp("TurnFront_" + side, [(sx * 0.725, sx * 0.815, FY[0], FY[1], 0.78, 0.93)])
    lamp("Brake_" + side, [(sx * 0.715, sx * 0.82, RY[0], RY[1], 0.80, 0.95)])
    lamp("TurnRear_" + side, [(sx * 0.715, sx * 0.82, RY[0], RY[1], 1.06, 1.19)])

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
