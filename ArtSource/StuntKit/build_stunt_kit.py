"""Moving obstacles of the stunt courses (docs/StuntCourse.md): every part modelled here, one FBX.
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python ArtSource/StuntKit/build_stunt_kit.py
Everything below is written in the game's axes (x right, y up, z along the road, metres); P() turns it to Blender's.
Parts that stand at a side of the road are built for the right one; the game turns them half round for the left.
Each part comes twice: <Name> and <Name>_LOD1. Material slots are found by name in StuntHazardKit.
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector as V

ROOT = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(ROOT, "../../Assets/_Game/Art/StuntKit/StuntKit.fbx"))
PINK, WHITE, NAVY, STEEL, DARK, CHROME, STRIPE, AMBER, WATER, FOAM, LAMP, GO = ("Kit_Pink", "Kit_White", "Kit_Navy", "Kit_Steel", "Kit_Dark",
    "Kit_Chrome", "Kit_Warning", "Kit_Amber", "Kit_Water", "Kit_Foam", "Kit_Lamp", "Kit_Go")
X, Y, Z = V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1))
bpy.ops.wm.read_factory_settings(use_empty=True)
far = False          # building the LOD1
report = []

def P(v): return (-v[0], -v[2], v[1])

class Part:
    def __init__(s): s.v, s.f, s.m, s.flat = [], [], [], []
    def add(s, verts, faces, mats, flat=False):
        n = len(s.v); s.v += [V(p) for p in verts]
        for i, f in enumerate(faces):
            s.f.append([n + k for k in f]); s.m.append(mats if isinstance(mats, str) else mats[i]); s.flat.append(flat)

    def hull(s, loops, mats, caps=(None, None)):
        """Closed loops of the same count one after another, skinned; ends shut."""
        n = len(loops[0]); verts = [p for l in loops for p in l]; faces, ms = [], []
        for r in range(len(loops) - 1):
            for k in range(n):
                faces.append([r * n + k, r * n + (k + 1) % n, (r + 1) * n + (k + 1) % n, (r + 1) * n + k])
                ms.append(mats(r, k) if callable(mats) else mats)
        faces += [list(range(n))[::-1], [(len(loops) - 1) * n + k for k in range(n)]]
        ms += [caps[0] or ms[0], caps[1] or ms[-1]]
        s.add(verts, faces, ms)

    def lathe(s, at, axis, rings, n, mats, first=None):
        """rings: (along the axis, out from it)."""
        at, axis = V(at), V(axis).normalized()
        a = V(first) if first else (Y if abs(axis.y) < .9 else Z); a = (a - axis * a.dot(axis)).normalized(); b = axis.cross(a)
        if far: n = max(6, n // 2)
        s.hull([[at + axis * h + (a * math.cos(2 * math.pi * k / n) + b * math.sin(2 * math.pi * k / n)) * max(w, .004) for k in range(n)] for h, w in rings], mats)

    def box(s, lo, hi, mat, bev=.06, ends=None):
        lo, hi = V(lo), V(hi); c, h = (lo + hi) / 2, (hi - lo) / 2
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=2)
        for v in bm.verts: v.co = V((v.co.x * h.x, v.co.y * h.y, v.co.z * h.z))
        bev = min(bev, min(h) * .6)
        if bev > .01 and not far: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bev, segments=1, affect='EDGES')
        bm.verts.ensure_lookup_table(); bm.verts.index_update()
        s.add([v.co + c for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces], mat); bm.free()

    def bar(s, a, b, w, mat, h=None):
        a, b = V(a), V(b); d = (b - a).normalized(); u = (Y if abs(d.y) < .9 else Z); r = d.cross(u).normalized(); u = r.cross(d); h = h or w
        ring = lambda p: [p + r * x * w / 2 + u * y * h / 2 for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        s.hull([ring(a), ring(b)], mat)

    def rod(s, a, b, r, mat, n=12): s.lathe(a, V(b) - V(a), [(0, r), ((V(b) - V(a)).length, r)], n, mat)

    def truss(s, a, b, w, mat, tube=.15):
        """A square lattice beam from a to b, w across."""
        a, b = V(a), V(b); L = (b - a).length; d = (b - a) / L; u = (Y if abs(d.y) < .9 else Z); r = d.cross(u).normalized(); u = r.cross(d)
        c = [(r * x + u * y) * (w - tube) / 2 for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        for q in c: s.bar(a + q, b + q, tube, mat)
        bays = max(2, round(L / (w * 1.15)))
        if far: bays = max(1, bays // 2)
        for i in range(bays):
            for k in range(4):
                p, q = c[k], c[(k + 1) % 4]
                if (i + k) % 2: p, q = q, p
                s.bar(a + d * L * i / bays + p, a + d * L * (i + 1) / bays + q, tube * .62, mat)

    def sweep(s, path, profile, mat):
        """A closed outline (sideways, up) along a path in the x-y plane."""
        loops = []
        for i, p in enumerate(path):
            d = (V(path[min(i + 1, len(path) - 1)]) - V(path[max(i - 1, 0)])).normalized(); up = Z.cross(d)
            if up.y < 0: up = -up
            loops.append([V(p) + Z * a + up * b for a, b in profile])
        s.hull(loops, mat)

    def bolts(s, at, axis, ring, n, size=.09, mat=CHROME):
        if far: return
        at, axis = V(at), V(axis).normalized(); a = (Y if abs(axis.y) < .9 else Z); b = axis.cross(a)
        for k in range(n):
            t = 2 * math.pi * k / n; s.lathe(at + (a * math.cos(t) + b * math.sin(t)) * ring, axis, [(0, size), (size * .8, size), (size * 1.1, size * .6)], 6, mat)

    def blob(s, balls, voxel, faces, mat):
        """Ellipsoids grown together and cut to big facets."""
        bpy.ops.object.select_all(action='DESELECT'); obs = []
        for at, r in balls:
            bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=4, radius=1, location=at); o = bpy.context.object; o.scale = r; obs.append(o)
        for o in obs: o.select_set(True)
        bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.join(); o = bpy.context.object
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        m = o.modifiers.new("r", 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = voxel
        m = o.modifiers.new("s", 'SMOOTH'); m.iterations = 6
        bpy.context.view_layer.update(); n = len(o.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.polygons)
        m = o.modifiers.new("d", 'DECIMATE'); m.ratio = min(1, (faces * (.35 if far else 1)) / (n * 2))
        me = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        s.add([v.co.copy() for v in me.vertices], [list(p.vertices) for p in me.polygons], mat, True)
        bpy.data.objects.remove(o)

def finish(name, p):
    me = bpy.data.meshes.new(name); names = sorted(set(p.m))
    me.from_pydata([P(v) for v in p.v], [], p.f)
    for n in names: me.materials.append(bpy.data.materials.get(n) or bpy.data.materials.new(n))
    for poly, m, fl in zip(me.polygons, p.m, p.flat): poly.material_index = names.index(m)
    uv = me.uv_layers.new(name="UVMap")
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    # metres, from the side a face looks at most
    for poly in me.polygons:
        n = poly.normal; ax = max(range(3), key=lambda k: abs(n[k])); a, b = [(1, 2), (0, 2), (0, 1)][ax]
        for li in poly.loop_indices:
            c = me.vertices[me.loops[li].vertex_index].co; me.uv_layers[0].data[li].uv = (c[a], c[b])
    me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(34))
    for poly, fl in zip(me.polygons, p.flat):
        if fl: poly.use_smooth = False
    me.calc_loop_triangles(); report.append((name, len(me.loop_triangles), len(names)))
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o

def stripes(a, b, n): return [a + (b - a) * i / n for i in range(n + 1)]

# ---------------------------------------------------------------- swinging mallet: pivot 9.6 up over the middle
PIVOT, SWING, POST = 9.6, 8.1, 7.7
def frame(p, high, w=.95):
    for s in (-1, 1):
        p.truss((s * POST, .2, 0), (s * POST, high - .2, 0), w, STEEL)
        p.box((s * POST - .8, -1.5, -.8), (s * POST + .8, .75, .8), NAVY, .12); p.box((s * POST - .86, .45, -.86), (s * POST + .86, .68, .86), PINK, .05)
        # carried by the road's edge
        p.box((min(s * 5.6, s * 7.2), -1.35, -.55), (max(s * 5.6, s * 7.2), -.82, .55), NAVY, .08)
        p.box((s * POST - .68, high - .72, -.68), (s * POST + .68, high + .62, .68), PINK, .1)
        p.bolts((s * (POST - .68), high, 0), (-s, 0, 0), .42, 4, .08)
    p.truss((-POST + .6, high, 0), (POST - .6, high, 0), w, STEEL)
def MalletFrame():
    p = Part(); frame(p, PIVOT + .9)
    p.box((-1.1, PIVOT - .55, -.95), (1.1, PIVOT + 1.45, -.45), NAVY, .12); p.box((-1.1, PIVOT - .55, .45), (1.1, PIVOT + 1.45, .95), NAVY, .12)
    p.lathe((0, PIVOT, -1.25), Z, [(0, .3), (.1, .42), (2.4, .42), (2.5, .3)], 14, lambda r, k: PINK if r != 1 else CHROME)
    p.bolts((0, PIVOT, 1.23), Z, .3, 6, .05)
    return p
def swing(p):
    p.lathe((0, 0, -.42), Z, [(0, .5), (.08, .62), (.76, .62), (.84, .5)], 16, NAVY)
    p.lathe((0, -.4, 0), -Y, [(0, .3), (1.1, .24), (SWING - 2.3, .24), (SWING - 1.8, .4), (SWING - .9, .4)], 12, lambda r, k: DARK if r < 2 else PINK)
    for h in (1.7, 1.95, 2.2): p.lathe((0, -h, 0), -Y, [(0, .3), (.12, .3)], 12, WHITE)
def Mallet():
    p = Part(); swing(p); R = 1.08
    # head lies the way it swings; white padded faces, a seam round each
    p.lathe((-1.45, -SWING, 0), X, [(0, .72), (.1, .95), (.28, 1.04), (.42, 1.04), (.5, .97), (.58, R), (.95, R + .03), (1.0, R - .05), (1.05, R + .03), (1.85, R + .03), (1.9, R - .05), (1.95, R + .03), (2.32, R), (2.4, .97), (2.48, 1.04), (2.62, 1.04), (2.8, .95), (2.9, .72)], 20,
            lambda r, k: WHITE if r < 4 or r > 12 else PINK)
    if not far:
        for s in (-1, 1):
            for k in range(20):
                t = 2 * math.pi * (k + .5) / 20; c = V((s * .9, -SWING + math.cos(t) * R, math.sin(t) * R)); p.bar(c - X * .16, c + X * .16, .05, WHITE)
    p.box((-.5, -SWING + .85, -.5), (.5, -SWING + 1.35, .5), NAVY, .1)
    return p
def ball(p, at, R, axis, n=20, rows=12, mats=(PINK, WHITE)):
    if far: rows = 7
    def m(r, k):
        nn = max(6, n // 2) if far else n
        return NAVY if r in (0, rows - 1) else mats[(k * 10 // nn) % 2]
    p.lathe(at, axis, [(-R * math.cos(math.pi * i / rows), R * math.sin(math.pi * i / rows)) for i in range(rows + 1)], n, m)
def Pendulum():
    p = Part(); swing(p); R = 1.3; rows = 7 if far else 14
    p.lathe((0, -SWING, 0), Y, [(-R * math.cos(math.pi * i / rows), R * math.sin(math.pi * i / rows)) for i in range(rows + 1)], 22, lambda r, k: (PINK, WHITE)[(r * 7 // rows) % 2])
    p.lathe((0, -SWING + R - .12, 0), Y, [(0, .62), (.22, .62), (.3, .45)], 12, NAVY); return p

# ---------------------------------------------------------------- punch wall: road edge at x 6, head's face at 4.1 at rest, 3.9 of travel
FACE, EDGE = 4.1, 6.0
def ram(p):
    p.rod((EDGE - .35, 1.42, 0), (10.3, 1.42, 0), .27, CHROME, 14)
    for x in (EDGE - .3, EDGE + .1): p.lathe((x, 1.42, 0), X, [(0, .4), (.22, .4)], 14, NAVY)
def PunchGlove():
    p = Part(); ram(p); c = FACE + .95
    # P() is undone here: blob() takes part axes as they are
    # fist, the roll of the fingers in front, the back of the hand; the thumb lies on the side a car comes from
    p.blob([((c - .28, 1.5, 0), (.68, .86, 1.12)), ((c + .15, 1.62, 0), (.74, .74, 1.02)), ((c - .3, 1.0, 0), (.64, .58, 1.04)), ((c + .45, 1.42, 0), (.5, .66, .8))], .09, 330, PINK)
    p.blob([((c - .3, 1.28, -1.12), (.42, .24, .26)), ((c + .1, 1.4, -1.06), (.4, .27, .28)), ((c + .4, 1.45, -.86), (.34, .28, .3))], .06, 130, PINK)
    p.blob([((c - .3, 1.28, 1.12), (.42, .24, .26)), ((c + .1, 1.4, 1.06), (.4, .27, .28)), ((c + .4, 1.45, .86), (.34, .28, .3))], .06, 130, PINK)
    p.lathe((c + .68, 1.42, 0), X, [(0, .62), (.05, .76), (.2, .8), (.22, .74), (.26, .74), (.28, .82), (.46, .84), (.48, .78), (.52, .78), (.54, .86), (.66, .86), (.72, .7)], 18,
            lambda r, k: WHITE if r < 3 or 4 < r < 7 else NAVY if r in (3, 4, 7, 8) else PINK)
    if not far:                                                   # laces
        for i in range(3):
            for q in (-1, 1): p.bar((c + .72 + i * .2, 2.2 + i * .03, -.2 * q), (c + .92 + i * .2, 2.24 + i * .03, .2 * q), .06, NAVY)
    return p
def PunchBlock():
    p = Part(); ram(p); zs = stripes(-1.2, 1.2, 5)
    p.box((FACE + .16, .42, -1.06), (EDGE - .3, 2.3, 1.06), NAVY, .05)
    for i in range(5): p.box((FACE, .3, zs[i] + .015), (EDGE - .42, 2.42, zs[i + 1] - .015), (PINK, WHITE)[i % 2], .13)
    p.box((EDGE - .5, .75, -.7), (EDGE - .26, 2.1, .7), STEEL, .06); p.bolts((EDGE - .27, 1.42, 0), X, .55, 6); return p
def PunchWall():
    p = Part()
    # sheet piles with a framed port the glove comes out of
    n = 4 if far else 9
    for s in (-1, 1):
        for i in range(n):
            a = 1.42 + (3.6 - 1.42) * i / n; b = 1.42 + (3.6 - 1.42) * (i + 1) / n; d = .12 * (i % 2)
            p.box((7.0 + d, -.6, s * a if s > 0 else -b), (7.22 + d, 4.15, s * b if s > 0 else -a), STEEL, 0)
        p.box((6.85, 3.95, min(s * 1.4, s * 3.65)), (7.45, 4.25, max(s * 1.4, s * 3.65)), DARK, .06)
        p.box((6.55, -.9, min(s * .98, s * 1.5)), (7.6, 4.5, max(s * .98, s * 1.5)), PINK, .1)
        p.box((6.51, 1.1, min(s * 1.08, s * 1.4)), (6.6, 4.2, max(s * 1.08, s * 1.4)), STRIPE, 0)
        p.box((7.45, -.9, s * 3.0 - .14), (9.6, -.55, s * 3.0 + .14), NAVY, .04); p.bar((7.4, 3.6, s * 3.0), (9.5, -.7, s * 3.0), .2, NAVY)
    p.box((6.55, 2.55, -1.1), (7.6, 4.5, 1.1), PINK, .1); p.box((6.51, 2.75, -.95), (6.6, 3.25, .95), STRIPE, 0)
    p.box((7.5, .55, -.75), (10.5, 2.3, .75), NAVY, .16)
    for x in (8.2, 9.0, 9.8): p.box((x, .5, -.8), (x + .16, 2.35, .8), STEEL, .03)
    p.box((5.9, -1.35, -1.4), (10.2, -.85, 1.4), NAVY, .08)
    p.box((6.46, 3.45, -.75), (6.6, 4.1, .75), DARK, .04); return p
def PunchLamp():
    p = Part()
    for z in (-.42, .42): p.lathe((6.48, 3.78, z), -X, [(0, .24), (.1, .24), (.17, .15)], 12, LAMP)
    return p
def PunchHousing():
    p = Part()
    p.box((6.6, -.95, -1.5), (9.0, 2.75, 1.5), NAVY, .22); p.box((6.52, 2.1, -1.56), (9.06, 2.45, 1.56), PINK, .06)
    p.lathe((6.38, 1.42, 0), X, [(0, .5), (.08, .62), (.3, .62)], 16, STEEL); p.bolts((6.4, 1.42, 0), -X, .52, 8, .05)
    p.box((9.0, .85, -.6), (10.7, 2.0, .6), STEEL, .12); p.box((6.56, .1, -1.35), (6.64, .55, 1.35), STRIPE, 0)
    for z in (-1.05, 1.05): p.rod((7.2, 2.7, z), (7.2, 3.35, z), .16, DARK, 8)
    for z in (-1, 1):
        for i in range(4): p.box((7.2 + i * .36, .3, z * 1.52 - .04), (7.4 + i * .36, 1.7, z * 1.52 + .04), DARK, 0)
    p.box((5.9, -1.35, -1.2), (8.6, -.85, 1.2), NAVY, .08); return p
def HousingLamp():
    p = Part()
    for z in (-1.05, 1.05): p.lathe((7.2, 3.3, z), Y, [(0, .26), (.3, .26), (.42, .15)], 12, LAMP)
    return p

# ---------------------------------------------------------------- sweeper: turns on the middle of a widened road
ARM = 8.1
def SweepBase():
    p = Part(); p.lathe((0, 0, 0), Y, [(0, 1.55), (.14, 1.55), (.24, 1.38)], 28, lambda r, k: (PINK, WHITE)[k // 2 % 2] if r < 2 else NAVY); return p
def SweepHub():
    p = Part()
    p.lathe((0, .16, 0), Y, [(0, 1.15), (.25, 1.2), (.35, .85), (1.35, .85), (1.45, .98), (1.7, .98), (1.8, .5), (3.1, .42), (3.2, .62), (3.75, .62), (3.9, .4)], 20,
            lambda r, k: {0: NAVY, 1: NAVY, 2: NAVY, 3: PINK, 4: PINK, 5: NAVY, 6: STEEL, 7: PINK, 8: PINK, 9: PINK}[r])
    p.lathe((0, 4.05, 0), Y, [(0, .3), (.3, .3), (.42, .18)], 12, AMBER); return p
def SweepArm():
    p = Part(); T, y = .52, .95; rings, mats = [(.7, .3), (1.5, .3), (1.55, T * .8), (1.62, T)], [STEEL, NAVY, NAVY]
    cuts = stripes(1.62, ARM - .1, 9)
    for i in range(9):
        c = (PINK, WHITE)[i % 2]
        if not far and i < 8: rings += [(cuts[i + 1] - .05, T), (cuts[i + 1], T * .9), (cuts[i + 1] + .05, T)]; mats += [c, c, (PINK, WHITE)[(i + 1) % 2]]
        else: rings += [(cuts[i + 1], T)]; mats += [c]
    rings += [(ARM + .16, T * .85), (ARM + .32, T * .5), (ARM + .4, .02)]; mats += [PINK] * 3
    p.lathe((0, y, 0), Z, rings, 14, lambda r, k: mats[r])
    # stays from the mast
    p.bar((0, 3.6, .4), (0, y + .55, 5.1), .13, DARK); p.lathe((0, y, 4.9), Z, [(0, T + .06), (.3, T + .06)], 14, NAVY)
    p.box((-.12, y + .4, 4.92), (.12, y + .8, 5.18), NAVY, .03); return p

# ---------------------------------------------------------------- press: a frame with two cylinders, 2.9 either side of the middle
BEAM, PX = 6.9, 2.9
def PressFrame():
    p = Part(); frame(p, BEAM, 1.05)
    for s in (-1, 1):
        x = s * PX
        p.box((x - .85, BEAM - .8, -.85), (x + .85, BEAM + .85, .85), PINK, .12)
        p.lathe((x, BEAM - 1.0, 0), Y, [(0, .6), (.2, .66), (1.7, .66), (1.9, .52), (4.4, .52), (4.5, .62), (4.8, .62), (4.9, .4)], 18, lambda r, k: STEEL if r in (0, 1) else NAVY if r < 4 else PINK)
        p.bolts((x, BEAM + .85, 0), Y, .72, 8, .06)
        p.bar((x + s * .6, BEAM + 3.3, .3), (s * (POST - .3), BEAM + .5, .3), .12, DARK)
        for z in (-.92, .92): p.box((x - .5, BEAM - .32, z - .08), (x + .5, BEAM + .32, z + .08), DARK, .03)
    return p
def PressLamp():
    p = Part()
    for z in (-1, 1): p.lathe((0, BEAM, z), (0, 0, z), [(0, .24), (.1, .24), (.17, .14)], 12, LAMP)
    return p
def PressHead():
    p = Part(); w, d = 2.55, 1.6
    p.box((-w, 0, -d), (w, .22, d), DARK, .05); p.box((-w - .04, .2, -d - .04), (w + .04, .72, d + .04), STRIPE, .04)
    p.box((-w, .7, -d), (w, 1.3, d), STEEL, .16); p.lathe((0, 1.25, 0), Y, [(0, .95), (.3, .95), (.42, .7)], 18, PINK)
    p.bolts((0, 1.55, 0), Y, .8, 8, .07); p.rod((0, 1.6, 0), (0, 6.6, 0), .4, CHROME, 16)
    if not far:
        for s in (-1, 1):
            for z in (-1, 1): p.box((s * 1.9 - .35, 1.28, z * 1.0 - .3), (s * 1.9 + .35, 1.42, z * 1.0 + .3), NAVY, .04)
            p.bar((s * .7, 1.7, 0), (s * 2.2, 1.35, 0), .22, NAVY)
    return p

# ---------------------------------------------------------------- propeller: hub 5.3 up, 3.9 off the middle
HUB, HX, BLADE = 5.3, 3.9, 4.7
def PropTower():
    p = Part(); x = 8.4
    p.box((x - .9, -1.5, -1.0), (x + .9, .7, 1.0), NAVY, .14); p.box((x - .95, .4, -1.05), (x + .95, .64, 1.05), PINK, .05)
    p.hull([[V((x + a * .62, .6, b * .7)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [V((x + a * .42, HUB + .5, b * .46)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]], WHITE)
    for h in (2.0, 3.6): p.box((x - .64, h, -.7), (x + .64, h + .3, .7), PINK, .04)
    p.box((5.8, -1.35, -.6), (x, -.85, .6), NAVY, .08)
    p.box((x - .75, HUB - .5, -.75), (x + .95, HUB + .75, .75), NAVY, .16)
    # the arm the hub sits on, behind the blades
    p.box((HX - .5, HUB - .32, .55), (x, HUB + .32, 1.1), STEEL, .08); p.bar((x, HUB - 1.9, .82), (HX + 1.6, HUB - .2, .82), .26, STEEL)
    p.lathe((HX, HUB, .35), Z, [(0, .5), (.12, .62), (1.0, .62), (1.2, .4)], 16, NAVY)
    p.lathe((x, HUB + .72, 0), Y, [(0, .2), (.25, .2), (.34, .12)], 10, AMBER); return p
def PropRotor():
    p = Part(); n = 4; r = stripes(.55, BLADE, 7)
    p.lathe((0, 0, -.5), Z, [(0, .1), (.06, .42), (.2, .66), (.3, .72), (.72, .72), (.82, .55)], 20, lambda q, k: PINK if q < 1 else WHITE if q < 3 else STEEL)
    for b in range(n):
        t = 2 * math.pi * b / n; out, side = V((math.sin(t), -math.cos(t), 0)), V((math.cos(t), math.sin(t), 0))
        p.bar(out * .4, out * .75, .34, DARK)
        for i in range(7):
            w0, w1 = [.34 + .14 * min(1, (q - .55) / 1.2) for q in (r[i], r[i + 1])]
            e, bev = .17, .07 if not far else 0
            def ring(q, w): return [out * q + side * a + Z * c for a, c in ((-w, -e + bev), (-w + bev, -e), (w - bev, -e), (w, -e + bev), (w, e - bev), (w - bev, e), (-w + bev, e), (-w, e - bev))] if bev else [out * q + side * a + Z * c for a, c in ((-w, -e), (w, -e), (w, e), (-w, e))]
            p.hull([ring(r[i], w0), ring(r[i + 1], w1)], (WHITE, PINK)[i % 2])
    return p

# ---------------------------------------------------------------- ball chute: hopper out over the sea, lip over the rail
def BallChute():
    p = Part(); n = 6 if far else 12; R = 1.72
    path = [(13.2, 9.2), (11.8, 8.75), (10.2, 7.7), (8.8, 6.5), (7.6, 5.55), (6.7, 5.1), (6.1, 4.98)]
    path = [(x, y - .1, 0) for x, y in path]
    outer = [(-(R + .2) * math.cos(math.pi * k / n), -(R + .2) * math.sin(math.pi * k / n) + R) for k in range(n + 1)]
    inner = [(R * math.cos(math.pi * k / n), -R * math.sin(math.pi * k / n) + R) for k in range(n + 1)]
    p.sweep([(a, b - .1, c) for a, b, c in path], outer + inner, WHITE)
    lips = [[(s * (R - .05), R - .1), (s * (R + .32), R - .1), (s * (R + .32), R + .16), (s * (R - .05), R + .16)] for s in (-1, 1)]
    for l in lips: p.sweep(path, l, PINK)
    # hopper the balls come out of
    p.box((12.2, 8.0, -2.2), (16.2, 12.9, 2.2), NAVY, .3); p.box((12.1, 12.1, -2.28), (16.28, 12.6, 2.28), PINK, .08)
    p.lathe((12.25, 10.75, 0), -X, [(0, 1.95), (.2, 1.95), (.21, 1.7)], 20, lambda r, k: PINK if r < 1 else DARK)
    for i in range(3): p.box((13.0 + i * 1.0, 8.8, -2.26), (13.5 + i * 1.0, 11.4, 2.26), DARK, 0)
    p.box((13.2, -1.5, -1.1), (15.4, 8.1, 1.1), WHITE, .15); p.box((13.1, 5.6, -1.2), (15.5, 6.3, 1.2), PINK, .06)
    # held out from the road's edge
    for z in (-.8, .8): p.box((5.7, -1.4, z - .28), (15.3, -.82, z + .28), NAVY, .08)
    p.box((13.0, -2.0, -1.3), (15.6, -1.3, 1.3), PINK, .12); p.bar((14.2, -1.8, 0), (6.3, -1.25, 0), .3, NAVY); p.bar((13.3, 2.4, 0), (8.2, -.9, 0), .4, NAVY)
    p.bar((13.6, 3.6, 0), (8.9, 6.1, 0), .5, NAVY); return p
def Ball():
    p = Part(); ball(p, (0, 0, 0), 1, Z, 20, 12); return p

# ---------------------------------------------------------------- water jet: middle of its grate at the origin
def GeyserGrate():
    p = Part(); h = 2.0
    for s in (-1, 1):
        p.box((-h, -.02, min(s * (h - .28), s * h)), (h, .05, max(s * (h - .28), s * h)), STRIPE, 0); p.box((min(s * (h - .28), s * h), -.02, -h + .28), (max(s * (h - .28), s * h), .05, h - .28), STRIPE, 0)
    p.box((-h + .2, -.03, -h + .2), (h - .2, .012, h - .2), DARK, 0); n = 5 if far else 11
    for i in range(n):
        c = -1.6 + 3.2 * i / (n - 1); p.box((c - .055, 0, -1.72), (c + .055, .045, 1.72), STEEL, 0)
        if i % 2 == 0: p.box((-1.72, 0, c - .055), (1.72, .04, c + .055), STEEL, 0)
    return p
def GeyserLamp():
    p = Part()
    for x in (-1, 1):
        for z in (-1, 1): p.lathe((x * 1.86, .04, z * 1.86), Y, [(0, .3), (.05, .3), (.08, .2)], 10, LAMP)
    return p
def twisted(p, h0, h1, r, waves, deep, n, rows, twist, mat):
    if far: n, rows = n // 2, rows // 2
    loops = []
    for i in range(rows + 1):
        t = i / rows; q = r(t)
        loops.append([V((math.cos(2 * math.pi * k / n) * w, h0 + (h1 - h0) * t, math.sin(2 * math.pi * k / n) * w)) for k in range(n) for w in [q * (1 + deep * math.cos(waves * 2 * math.pi * k / n + twist * t))]])
    p.hull(loops, mat)
def GeyserJet():
    """One tall: the game stretches it to the height it stands at."""
    p = Part(); twisted(p, 0, 1, lambda t: .95 - .42 * math.sin(math.pi * min(1, t * 1.15)) + .1 * t, 5, .16, 20, 12, 7, WATER)
    twisted(p, 0, .97, lambda t: .62 - .2 * t, 3, .2, 12, 8, -9, FOAM); return p
def GeyserCrown():
    """Rides on the jet's top and falls open."""
    import random; rnd = random.Random(4); p = Part()
    balls = [((0, .15, 0), (1.0, .8, 1.0))]
    for k in range(7):
        a = 2 * math.pi * k / 7; q = 1.0 + .25 * rnd.random(); balls += [((math.cos(a) * q, .1 - .25 * rnd.random(), math.sin(a) * q), (.62, .55, .62)), ((math.cos(a + .3) * q * 1.35, -.6 - .4 * rnd.random(), math.sin(a + .3) * q * 1.35), (.3, .55, .3))]
    p.blob(balls, .12, 520, WATER)
    if not far:
        for k in range(16):
            a = 6.28 * rnd.random(); q = 1.2 + 1.3 * rnd.random(); s = .08 + .1 * rnd.random(); c = V((math.cos(a) * q, -1.6 + 2.8 * rnd.random(), math.sin(a) * q))
            p.lathe(c, Y, [(-s, .01), (-s * .4, s * .9), (s * .4, s * .9), (s, .01)], 6, FOAM)
    return p
def GeyserSplash():
    p = Part(); n = 14
    for k in range(n):
        a = 2 * math.pi * k / n; o, t = V((math.cos(a), 0, math.sin(a))), V((-math.sin(a), 0, math.cos(a))); w = .3; h = .9 + .5 * (k % 3) / 2
        p.hull([[o * .9 - t * w, o * 1.2 - t * w, o * 1.2 + t * w, o * .9 + t * w], [o * 1.4 - t * w * .7 + Y * h * .7, o * 1.55 - t * w * .7 + Y * h * .6, o * 1.55 + t * w * .7 + Y * h * .6, o * 1.4 + t * w * .7 + Y * h * .7], [o * 1.85 - t * .03 + Y * h, o * 1.9 - t * .03 + Y * (h - .06), o * 1.9 + t * .03 + Y * (h - .06), o * 1.85 + t * .03 + Y * h]], FOAM if k % 2 else WATER)
    return p

# ---------------------------------------------------------------- turning disc, flush with the road
DISC = 4.3
def Disc():
    p = Part(); n, rows = (32, 3) if far else (64, 7); sw = 16
    verts, faces, mats = [V((0, .035, 0))], [], []
    for r in range(1, rows + 1):
        q = DISC * r / rows
        for k in range(n): a = 2 * math.pi * k / n + .95 * (r / rows) ** 1.2; verts.append(V((math.cos(a) * q, .035, math.sin(a) * q)))
    for k in range(n): faces.append([0, 1 + (k + 1) % n, 1 + k]); mats.append((PINK, WHITE)[k * sw // n % 2])
    for r in range(rows - 1):
        for k in range(n): a, b = 1 + r * n, 1 + (r + 1) * n; faces.append([a + k, a + (k + 1) % n, b + (k + 1) % n, b + k]); mats.append((PINK, WHITE)[k * sw // n % 2])
    p.add(verts, faces, mats)
    p.lathe((0, .01, 0), Y, [(0, .85), (.045, .85), (.06, .7)], 20, STEEL); p.bolts((0, .065, 0), Y, .52, 6, .06); return p
def DiscRim():
    p = Part(); n = 24 if far else 48; prof = [(DISC + .02, -.02), (DISC + .4, -.02), (DISC + .4, .02), (DISC + .3, .05), (DISC + .06, .05), (DISC + .02, .02)]
    verts, faces, mats = [], [], []
    for k in range(n): a = 2 * math.pi * k / n; verts += [V((math.cos(a) * r, y, math.sin(a) * r)) for r, y in prof]
    for k in range(n):
        for i in range(6): a, b = k * 6, (k + 1) % n * 6; faces.append([a + i, a + (i + 1) % 6, b + (i + 1) % 6, b + i]); mats.append(NAVY if k % 4 else PINK)
    p.add(verts, faces, mats); return p

# ---------------------------------------------------------------- road door: hinge at the origin (the rail), 6 across to -x, 11 long
LEAF = 5.5
def DoorLeaf():
    p = Part(); w, z = 5.97, LEAF - .04
    p.box((-w, -.3, -z), (0, 0, z), STEEL, .05)
    for a, b in ((-z, -z + .5), (z - .5, z)): p.box((-w + .02, -.02, a + .02), (-.1, .012, b - .02), STRIPE, 0)
    p.box((-w + .02, -.02, -z + .5), (-w + .52, .012, z - .5), STRIPE, 0)
    n = 3 if far else 6                                     # tread plates
    for i in range(n):
        a, b = -z + .62 + (2 * z - 1.24) * i / n, -z + .62 + (2 * z - 1.24) * (i + 1) / n
        for x0, x1 in ((-w + .64, -w / 2 - .02), (-w / 2 + .05, -.25)): p.box((x0, -.02, a + .04), (x1, .01, b - .04), NAVY, 0)
    for i in range(4): c = -z + 1.2 + i * (2 * z - 2.4) / 3; p.box((-w + .3, -.75, c - .14), (-.3, -.28, c + .14), NAVY, .05)
    p.box((-w + .3, -.8, -z + .3), (-w + .6, -.28, z - .3), PINK, .05)
    p.rod((-.02, -.18, -z), (-.02, -.18, z), .17, CHROME, 10); return p
def DoorLamp():
    p = Part()
    for i in range(5):
        c = -4.0 + i * 2.0
        p.add([(-5.2, .03, c + .55), (-5.2, .03, c + 1.0), (-.5, .03, c - .2), (-.5, .03, c - .65)], [[0, 1, 2, 3]], LAMP)
    return p

# ---------------------------------------------------------------- twin gates: two doorways side by side, one open; a leaf's inner edge is at the origin when shut
GOUT = 12.6
def GateFrame():
    p = Part()
    for s in (-1, 1):
        lo = lambda a, b: min(s * a, s * b); hi = lambda a, b: max(s * a, s * b)
        # the leaf runs between two pairs of posts, on a track held out from the road's edge
        p.box((lo(5.8, GOUT), -1.4, -.75), (hi(5.8, GOUT), -.85, .75), NAVY, .08)
        p.box((lo(6.3, GOUT), -.85, -.5), (hi(6.3, GOUT), -.1, .5), STEEL, .05)
        for z in (-1, 1):
            a, b = min(z * .42, z * 1.1), max(z * .42, z * 1.1)
            p.box((lo(6.4, 7.5), -1.2, a), (hi(6.4, 7.5), 5.2, b), PINK, .12)
            p.box((lo(6.55, 7.35), .9, min(z * 1.08, z * 1.15)), (hi(6.55, 7.35), 4.3, max(z * 1.08, z * 1.15)), STRIPE, 0)
            p.box((lo(11.7, 12.4), -1.2, a), (hi(11.7, 12.4), 4.25, b), NAVY, .1)
            p.box((lo(7.3, 12.2), 3.72, a), (hi(7.3, 12.2), 4.05, z * .42 + z * .3 if z > 0 else b), STEEL, .05)
        p.box((lo(12.1, 12.75), .3, -.95), (hi(12.1, 12.75), 3.2, .95), NAVY, .12)
        p.box((lo(6.3, 7.6), 4.9, -1.2), (hi(6.3, 7.6), 6.0, 1.2), NAVY, .14); p.box((lo(6.25, 7.65), 5.3, -1.25), (hi(6.25, 7.65), 5.6, 1.25), PINK, .05)
        p.bar((s * 11.9, -1.2, 0), (s * 6.2, -2.4, 0), .4, NAVY)
    p.truss((-6.4, 5.45, 0), (6.4, 5.45, 0), 1.0, STEEL)
    # the post between the two doorways; both leaves shut into it
    p.box((-.62, 0, -1.25), (.62, .5, 1.25), NAVY, .12); p.box((-.68, .3, -1.31), (.68, .46, 1.31), PINK, .05)
    for z in (-1, 1):
        a, b = min(z * .42, z * 1.05), max(z * .42, z * 1.05)
        p.box((-.42, .45, a), (.42, 5.0, b), PINK, .1); p.box((-.3, .9, min(z * 1.03, z * 1.1)), (.3, 4.3, max(z * 1.03, z * 1.1)), STRIPE, 0)
    # a sign over each doorway
    for x in (-3.1, 3.1):
        p.box((x - 1.15, 4.35, -.8), (x + 1.15, 6.55, .8), PINK, .16); p.box((x - .95, 4.53, -.87), (x + .95, 6.37, .87), DARK, .05)
    return p
def GateLamp():
    """A cross, for a sign's middle at x 0."""
    p = Part()
    for z in (-1, 1):
        for q in (-1, 1): p.bar((-.62, 5.45 - .62 * q, z * (.92 + .01 * q)), (.62, 5.45 + .62 * q, z * (.92 + .01 * q)), .12, LAMP, .34)
    return p
def GateGo():
    """An arrow down through the doorway."""
    p = Part()
    for z in (-1, 1):
        lo, hi = min(z * .86, z * .98), max(z * .86, z * .98)
        p.box((-.2, 5.35, lo), (.2, 6.2, hi), GO, 0)
        p.hull([[V((-.68, 5.4, q)), V((0, 4.7, q)), V((.68, 5.4, q))] for q in (lo, hi)], GO)
    return p
def GateLeaf():
    p = Part(); w, h = 6.0, 3.55; n = 6
    p.box((.26, .12, -.24), (w, h - .1, .24), NAVY, .04)
    cuts = stripes(.34, w - .06, n)
    for i in range(n): p.box((cuts[i] + .015, .42, -.32), (cuts[i + 1] - .015, h - .3, .32), (WHITE, PINK)[i % 2], .09)
    p.box((.2, .06, -.32), (w, .4, .32), NAVY, .06); p.box((.2, h - .28, -.32), (w, h, .32), NAVY, .06)
    # the padded edge the two meet with
    p.box((.12, .3, -.3), (.34, h - .1, .3), STRIPE, .02); p.lathe((.13, .1, 0), Y, [(0, .1), (.08, .2), (h - .25, .2), (h - .15, .1)], 10, DARK)
    for z in (-1, 1):
        p.box((.4, 1.62, min(z * .3, z * .38)), (w - .1, 1.98, max(z * .3, z * .38)), STEEL, .03)
        for i in range(n): p.bolts(((cuts[i] + cuts[i + 1]) / 2, 1.8, z * .38), (0, 0, z), 0, 1, .1)
    return p

parts = [MalletFrame, Mallet, Pendulum, PunchGlove, PunchBlock, PunchWall, PunchLamp, PunchHousing, HousingLamp, SweepBase, SweepHub, SweepArm, PressFrame, PressLamp,
         PressHead, PropTower, PropRotor, BallChute, Ball, GeyserGrate, GeyserLamp, GeyserJet, GeyserCrown, GeyserSplash, Disc, DiscRim, DoorLeaf, DoorLamp, GateFrame, GateLamp, GateGo, GateLeaf]
objs = []
for make in parts:
    for far in (False, True): objs.append(finish(make.__name__ + ("_LOD1" if far else ""), make()))
for a, b in zip(report[::2], report[1::2]): print("KIT %-14s %5d tris  %5d far  %d paints" % (a[0], a[1], b[1], a[2]))
# single faces lying on the road must look up
for o in objs:
    if o.name.startswith("DoorLamp") or o.name == "Disc" or o.name == "Disc_LOD1":
        for poly in o.data.polygons:
            if poly.normal.z < -.5: poly.flip()
        o.data.update()
bpy.ops.object.select_all(action='SELECT')
os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, axis_forward='-Z', axis_up='Y', bake_space_transform=True, object_types={'MESH'}, mesh_smooth_type='OFF', use_mesh_modifiers=False, add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
print("KIT done", OUT)
