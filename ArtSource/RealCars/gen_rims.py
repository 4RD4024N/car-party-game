"""The garage's modelled rims: rims.blend and the game's Resources/Rims/rims.fbx.

  blender -b --python ArtSource/RealCars/gen_rims.py -- <out .blend> <out .fbx>

One object per rim, centred on the axle, all for a 0.66 m tyre 0.2 m wide: outboard +X, SEAT the radius where tyre and
rim meet, FLANGE the outer edge's place along the axle. "barrel" is the well they all share. KitRims.cs fits them to a
wheel; the object names are its ids. Materials: Rim (takes the garage's rim colour), RimDark, Chrome.

A face is a net of cells: each cell is bounded by the middle lines of the spokes around it and has one window. The
window is the cell drawn in by the spokes' half widths with its corners rounded, so spokes grow out of hub and rim.
"""
import bpy, bmesh, math, sys
from mathutils import Vector

SEAT, FLANGE = 0.218, 0.080
FACE = 0.211                       # the face's outer edge, inside the lip
TAU = math.tau


def polar(r, a):
    return Vector((math.cos(a) * r, math.sin(a) * r))


def close_ends(t):
    """0..1 with the steps closer together at both ends, where a window has its corners."""
    return t + (0.5 - 0.5 * math.cos(math.pi * t) - t) * 0.8


def arc(r, a0, a1, n):
    return [polar(r, a0 + (a1 - a0) * close_ends(i / n)) for i in range(n + 1)]


def dist(p, line):
    best = 9.0
    for a, b in zip(line, line[1:]):
        d = b - a
        t = max(0.0, min(1.0, (p - a).dot(d) / max(d.length_squared, 1e-12)))
        best = min(best, (p - a - d * t).length)
    return best


class Rim:
    def __init__(self, name):
        self.name, self.bm, self.mats = name, bmesh.new(), []

    def face(self, pts, toward, mat=0):
        """A face through 3D points, turned toward a direction."""
        keep = [p for i, p in enumerate(pts) if (p - pts[i - 1]).length > 1e-6]
        if len(keep) < 3:
            return
        n = Vector((0, 0, 0))
        for a, b in zip(keep, keep[1:] + keep[:1]):
            n += a.cross(b)
        if n.length < 1e-12:
            return
        if n.dot(toward) < 0:
            keep.reverse()
        f = self.bm.faces.new([self.bm.verts.new(p) for p in keep])
        f.material_index = mat
        f.smooth = True

    def lathe(self, prof, n=48, mat=0, turn=0.0):
        """[(x, r)] turned round the axle; the profile's left is outside (a wall seen from outboard runs inward)."""
        for (x0, r0), (x1, r1) in zip(prof, prof[1:]):
            dx, dr = x1 - x0, r1 - r0
            for i in range(n):
                a, b = turn + TAU * i / n, turn + TAU * (i + 1) / n
                m = (a + b) / 2
                q = [Vector((x, math.cos(t) * r, math.sin(t) * r)) for x, r, t in ((x0, r0, a), (x0, r0, b), (x1, r1, b), (x1, r1, a))]
                self.face(q, Vector((-dr, dx * math.cos(m), dx * math.sin(m))), mat)

    def tube(self, p, q, r0, r1, n, mat, cap=True, turn=0.0):
        d = (q - p).normalized()
        u = d.cross(Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((0, 1, 0))).normalized()
        w = d.cross(u)
        ring = lambda c, r: [c + (u * math.cos(turn + TAU * i / n) + w * math.sin(turn + TAU * i / n)) * r for i in range(n)]
        a, b = ring(p, r0), ring(q, r1)
        for i in range(n):
            j = (i + 1) % n
            self.face([a[i], a[j], b[j], b[i]], (a[i] + a[j]) / 2 - p, mat)
        if cap:
            self.face(b, d, mat)

    def cell(self, edges, front, bevel=0.004, depth=0.034, crest=0.0, fade=0.02, rho=0.006, hole=None, draft=0.002, back=True, floor=None):
        """edges: [(points, half width or function of radius)] round the cell. front(r): the face's x. hole: (centre, radius) for
        a round window. crest: how far the spokes' middle stands proud. floor: material closing the window at its depth."""
        loop = [p for line, _ in edges for p in line[:-1]]
        n = len(loop)
        area = sum(a.x * b.y - a.y * b.x for a, b in zip(loop, loop[1:] + loop[:1])) / 2
        mid = sum(((a + b) * (a.x * b.y - a.y * b.x) for a, b in zip(loop, loop[1:] + loop[:1])), Vector((0, 0))) / (6 * area)
        rs = [p.length for p in loop]
        lo, hi = min(rs), max(rs)
        if hole:
            mid = hole[0]
            f = lambda p: hole[1] - (p - mid).length
        else:
            def f(p):
                ds = [dist(p, line) - (h(p.length) if callable(h) else h) for line, h in edges]
                m = min(ds)
                return m - rho * math.log(sum(math.exp(-(d - m) / rho) for d in ds))

        def at(b, level):
            a, z = 0.0, 1.0
            for _ in range(22):
                m = (a + z) / 2
                if f(mid.lerp(b, m)) > level:
                    a = m
                else:
                    z = m
            return mid.lerp(b, a)

        def proud(p):
            r = p.length
            t = max(0.0, min(1.0, (r - lo) / fade, (hi - r) / fade))
            return crest * t * t * (3 - 2 * t)
        P = lambda p, x: Vector((x, p.x, p.y))
        rings = [[P(b, front(b.length) + proud(b)) for b in loop]]
        edge = [at(b, -bevel) for b in loop]
        if crest > 0.003:
            half = [b.lerp(e, 0.55) for b, e in zip(loop, edge)]
            rings.append([P(h, front(h.length) + 0.72 * proud(b)) for h, b in zip(half, loop)])
        elif hole:
            for t in (0.45,):
                rings.append([P(q, front(q.length)) for q in (b.lerp(e, t) for b, e in zip(loop, edge))])
        rings.append([P(e, front(e.length)) for e in edge])
        rings.append([P(q, front(q.length) - bevel) for q in (at(b, 0.0) for b in loop)])
        deep = [at(b, draft) for b in loop]
        rings.append([P(q, front(q.length) - depth) for q in deep])
        c = P(mid, 0)
        for k, (a, b) in enumerate(zip(rings, rings[1:])):
            wall = k == len(rings) - 2
            for i in range(n):
                j = (i + 1) % n
                m = (a[i] + a[j]) / 2
                toward = Vector((0, c.y - m.y, c.z - m.z)) if wall else Vector((1, 0, 0)) + Vector((0, c.y - m.y, c.z - m.z)) * 0.5
                self.face([a[i], a[j], b[j], b[i]], toward)
        if back:
            for i in range(n):
                j = (i + 1) % n
                a = [P(loop[k], front(loop[k].length) - depth) for k in (i, j)]
                self.face([a[0], a[1], rings[-1][j], rings[-1][i]], Vector((-1, 0, 0)))
        if floor is not None:
            self.face(list(rings[-1]), Vector((1, 0, 0)), floor)

    def hub(self, front, r0, lugs=5, pcd=0.046, well=0.0105, cap=0.025, turn=0.0, deep=0.013, dome=0.007):
        """The pad inside r0: lug nuts in their wells round a chrome cap. turn: the first nut's angle."""
        s = TAU / lugs
        pad = lambda r: front(r0)
        x = front(r0)
        for i in range(lugs):
            a = turn + i * s
            rim, inn = arc(r0, a - s / 2, a + s / 2, 60 // lugs), arc(cap, a - s / 2, a + s / 2, 4)
            self.cell([(rim, 0), ([rim[-1], inn[-1]], 0), (inn[::-1], 0), ([inn[0], rim[0]], 0)], pad, bevel=0.0018, depth=deep,
                      hole=(polar(pcd, a), well), draft=0.0004, back=False, floor=1)
            c = polar(pcd, a)
            p = Vector((x - deep, c.x, c.y))
            self.tube(p, p + Vector((deep - 0.001, 0, 0)), 0.0068, 0.0062, 6, 2, turn=a)
        self.lathe([(x, cap), (x - 0.002, cap), (x - 0.002, cap - 0.0015)], 24)
        self.lathe([(x - 0.002, cap - 0.0015), (x + dome * 0.45, cap - 0.002), (x + dome * 0.8, cap * 0.72), (x + dome, cap * 0.35), (x + dome, 0)], 24, 2)

    def done(self):
        me = bpy.data.meshes.new(self.name)
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=2e-5)
        bmesh.ops.triangulate(self.bm, faces=[f for f in self.bm.faces if len(f.verts) > 4])
        for e in self.bm.edges:
            e.smooth = len(e.link_faces) == 2 and e.link_faces[0].material_index == e.link_faces[1].material_index and e.calc_face_angle(3) < math.radians(38)
        uv = self.bm.loops.layers.uv.new("UVMap")
        for f in self.bm.faces:
            for l in f.loops:
                l[uv].uv = (0, 0)
        self.bm.to_mesh(me)
        self.bm.free()
        for name, colour, metal, rough in (("Rim", (0.74, 0.75, 0.77, 1), 0.6, 0.35), ("RimDark", (0.03, 0.03, 0.034, 1), 0.1, 0.6), ("Chrome", (0.8, 0.81, 0.83, 1), 0.9, 0.2)):
            m = bpy.data.materials.get(name)
            if not m:
                m = bpy.data.materials.new(name)
                m.use_nodes = True
                b = m.node_tree.nodes["Principled BSDF"]
                b.inputs["Base Color"].default_value, b.inputs["Metallic"].default_value, b.inputs["Roughness"].default_value = colour, metal, rough
            me.materials.append(m)
        o = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(o)
        w = o.modifiers.new("Normals", "WEIGHTED_NORMAL")
        w.keep_sharp = True
        me.calc_loop_triangles()
        print("RIM", self.name, len(me.loop_triangles), "tris")
        return o


def bowl(x, sink, r0, r1=FACE, power=1.6):
    """The face's x at a radius: at x on the rim, sunk by sink at the hub's edge."""
    return lambda r: x - sink * (1 - max(0.0, min(1.0, (r - r0) / (r1 - r0)))) ** power


def spoke(r0, r1, angle, n=6):
    return [polar(r0 + (r1 - r0) * u, angle(u)) for u in (close_ends(i / n) for i in range(n + 1))]


def fan(rim, n, r0, r1, half, front, sweep=lambda u: 0.0, rimhalf=0.010, hubhalf=0.004, turn=0.0, seg=6, **kw):
    """n equal windows between n spokes."""
    s = TAU / n
    for i in range(n):
        a = turn + i * s
        one, two = (spoke(r0, r1, lambda u, a=a: a + sweep(u), seg), spoke(r0, r1, lambda u, a=a: a + s + sweep(u), seg))
        top = arc(r1, a + sweep(1), a + s + sweep(1), max(4, round(56 / n)))
        low = arc(r0, a, a + s, max(2, round(30 / n)))
        rim.cell([(one, half), (top, rimhalf), (two[::-1], half), (low[::-1], hubhalf)], front, **kw)


def taper(*at):
    """A half width by radius from (radius, half) points."""
    def h(r):
        if r <= at[0][0]:
            return at[0][1]
        for (r0, h0), (r1, h1) in zip(at, at[1:]):
            if r <= r1:
                t = (r - r0) / (r1 - r0)
                t = t * t * (3 - 2 * t)
                return h0 + (h1 - h0) * t
        return at[-1][1]
    return h


UP = math.pi / 2


def barrel():
    r = Rim("barrel")
    f, s = FLANGE, SEAT
    r.lathe([(f - .010, s + .012), (f + .001, s + .0125), (f + .006, s + .010), (f + .0075, s + .005), (f + .006, s - .001), (f + .001, s - .005),
             (f - .010, s - .007), (f - .045, s - .024), (-f + .045, s - .024), (-f + .025, s - .014),
             (-f - .006, s - .002), (-f - .005, s + .012), (-f + .008, s + .012)], 44)
    return r.done()


def twin():
    r, r0 = Rim("twin"), 0.060
    front, s = bowl(.073, .026, r0), TAU / 5
    half = taper((.060, .0095), (.10, .0070), (.17, .0070), (.211, .0080))
    side = lambda a, k: lambda u: a + k * (.17 + .06 * u ** 1.4)
    for i in range(5):
        a = UP + i * s
        l, m, n = (spoke(r0, FACE, g, 7) for g in (side(a, -1), side(a, 1), side(a + s, -1)))
        for one, two, k in ((l, m, 5), (m, n, 9)):
            ang = lambda p: math.atan2(p.y, p.x)
            a0, a1 = (lambda x, y: (x, y if y > x else y + TAU))(ang(one[-1]), ang(two[-1]))
            b0, b1 = (lambda x, y: (x, y if y > x else y + TAU))(ang(one[0]), ang(two[0]))
            r.cell([(one, half), (arc(FACE, a0, a1, k), .0085), (two[::-1], half), (arc(r0, b0, b1, 4)[::-1], .004)], front, crest=.0035, fade=.035, bevel=.0032, rho=.007)
    r.hub(front, r0, turn=UP + s / 2)
    return r.done()


def fork():
    r, r0, rf = Rim("fork"), 0.060, 0.118
    front, s, open_ = bowl(.073, .024, r0), TAU / 5, .31
    stem = taper((.060, .021), (.085, .0165), (.12, .0150))
    arm = taper((.118, .0085), (.17, .0075), (.211, .0085))
    for i in range(5):
        a = UP + i * s
        root = lambda a: spoke(r0, rf, lambda u: a, 3)
        limb = lambda a, k: spoke(rf, FACE, lambda u: a + k * open_ * u ** .85, 6)
        l, m, n = limb(a, -1), limb(a, 1), limb(a + s, -1)
        r.cell([(l, arm), (arc(FACE, a - open_, a + open_, 8), .009), (m[::-1], arm)], front, crest=.003, fade=.035, bevel=.0032, rho=.006)
        r.cell([(root(a), stem), (m, arm), (arc(FACE, a + open_, a + s - open_, 7), .009), (n[::-1], arm), (root(a + s)[::-1], stem),
                (arc(r0, a, a + s, 6)[::-1], .004)], front, crest=.003, fade=.035, bevel=.0032, rho=.008)
    r.hub(front, r0, turn=UP)
    return r.done()


def tri():
    r, r0 = Rim("tri"), 0.062
    front = bowl(.074, .020, r0)
    fan(r, 3, r0, FACE, taper((.062, .040), (.12, .029), (.211, .029)), front, sweep=lambda u: .30 * u ** 1.3, rimhalf=.015, hubhalf=.006,
        turn=UP, seg=14, crest=.006, fade=.06, bevel=.005, rho=.013)
    r.hub(front, r0, turn=UP)
    return r.done()


def eight():
    r, r0 = Rim("eight"), 0.066
    front = bowl(.070, .012, r0)
    fan(r, 8, r0, FACE, taper((.066, .0165), (.10, .0125), (.17, .0125), (.211, .0135)), front, rimhalf=.024, hubhalf=.006, turn=UP, seg=4,
        crest=.0045, fade=.03, bevel=.0035, rho=.0065, depth=.030)
    r.hub(front, r0, lugs=4, pcd=.047, well=.0115, turn=UP + TAU / 8, dome=.012)
    return r.done()


def fivehole():
    r, r0, s = Rim("fivehole"), 0.060, TAU / 5
    # fullest over the holes
    front = lambda x: .074 - .008 * ((x - .137) / .077) ** 2
    for i in range(5):
        a = UP + i * s
        ribs = [arc(FACE, a - s / 2, a + s / 2, 16), arc(r0, a - s / 2, a + s / 2, 8)]
        side = lambda k: [polar(q, a + k * s / 2) for q in (r0, .08, .105, .13, .16, .185, FACE)]
        r.cell([(ribs[0], 0), (side(1)[::-1], 0), (ribs[1][::-1], 0), (side(-1), 0)], front, hole=(polar(.137, a), .0475), bevel=.008, depth=.036)
    r.hub(front, r0, turn=UP + s / 2)
    return r.done()


def wire():
    r = Rim("wire")
    r.lathe([(.074, FACE), (.071, .204), (.060, .198), (.034, .193), (.020, .193)], 48)
    n, w = 16, .0025
    P = lambda x, rad, a: Vector((x, math.cos(a) * rad, math.sin(a) * rad))
    for i in range(n):
        a = i * TAU / n
        for k, x0, q0, x1 in ((1, .070, .026, .050), (-1, .070, .026, .050), (1, .030, .034, .032), (-1, .030, .034, .032)):
            b = a + (0 if x0 > .05 else TAU / n / 2) + k * .035
            r.tube(P(x0, q0, b), P(x1, .1945, b + k * .33), w, w, 4, 2, cap=False)
    # hub, its two flanges and the winged nut
    r.lathe([(.022, .040), (.030, .040), (.034, .034), (.040, .028), (.064, .024), (.070, .030), (.075, .030), (.079, .024), (.079, 0)], 28)
    r.lathe([(.079, .0215), (.090, .0195), (.094, .014), (.0955, 0)], 24, 2)
    for k in range(2):
        out = []
        for u, h in ((.006, .010), (.022, .0085), (.034, .0095), (.040, .0065), (.042, 0)):
            out.append((u, h))
        ring = out + [(u, -h) for u, h in out[-2::-1]]
        sgn = 1 if k == 0 else -1
        lift = lambda u: .084 + .010 * (u / .042) ** 2
        top = [Vector((lift(u) + .0055, sgn * u, sgn * h)) for u, h in ring]
        rim = [Vector((lift(u) + .0035, sgn * u * 1.03, sgn * h * 1.18)) for u, h in ring]
        low = [Vector((lift(u) - .005, sgn * u * 1.03, sgn * h * 1.18)) for u, h in ring]
        c = Vector((.088, sgn * .024, 0))
        r.face(top, Vector((1, 0, 0)), 2)
        r.face(low, Vector((-1, 0, 0)), 2)
        for i in range(len(ring)):
            j = (i + 1) % len(ring)
            m = (rim[i] + rim[j]) / 2 - c
            r.face([top[i], top[j], rim[j], rim[i]], m + Vector((.02, 0, 0)), 2)
            r.face([rim[i], rim[j], low[j], low[i]], m, 2)
    return r.done()


def beadlock():
    r, r0, r1 = Rim("beadlock"), 0.066, 0.176
    front = bowl(.060, .012, r0, r1)
    fan(r, 6, r0, r1, taper((.066, .021), (.11, .0165), (.176, .018)), front, rimhalf=.012, hubhalf=.007, turn=UP, seg=5, crest=.004, fade=.03,
        bevel=.0045, rho=.007, depth=.034)
    r.hub(front, r0, lugs=6, pcd=.049, well=.0100, cap=.030, turn=UP + TAU / 12, dome=.014)
    # the clamping ring over the bead, scalloped by its bolts
    r.lathe([(.070, .2185), (.0835, .2175), (.0860, .2130), (.0860, .1815), (.0835, .1785), (.062, .1765), (.060, r1)], 48, 1)
    for i in range(18):
        c = polar(.1972, UP + (i + .5) * TAU / 18)
        p = Vector((.0855, c.x, c.y))
        r.tube(p, p + Vector((.0022, 0, 0)), .0082, .0082, 10, 2)
        r.tube(p + Vector((.0022, 0, 0)), p + Vector((.0085, 0, 0)), .0056, .0052, 6, 2, turn=i)
    return r.done()


def muscle():
    r, r0, r1 = Rim("muscle"), 0.058, 0.176
    front = bowl(.040, .004, r0, r1)
    fan(r, 5, r0, r1, taper((.058, .026), (.105, .0125), (.140, .0135), (.176, .017)), front, rimhalf=.004, hubhalf=.004, turn=UP, seg=8,
        crest=.011, fade=.04, bevel=.003, rho=.008, depth=.030)
    r.hub(front, r0, pcd=.044, turn=UP + TAU / 10, dome=.018)
    # the wide polished lip in front of the spokes
    r.lathe([(.083, .2145), (.0845, .2110), (.082, .2075), (.074, .2045), (.050, .1960), (.047, .1935), (.0445, .1850), (.040, .1810), (.040, .1755)], 56, 2)
    return r.done()


if __name__ == "__main__":
    blend, fbx = sys.argv[sys.argv.index("--") + 1:][:2]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    made = [f() for f in (barrel, twin, fork, tri, eight, fivehole, wire, beadlock, muscle)]
    # side by side in the .blend, each with its own barrel to be looked at; the export takes them at the origin
    bpy.ops.object.select_all(action="DESELECT")
    for o in made:
        o.rotation_euler = (0, 0, math.pi)       # Unity's x runs the other way: outboard is +X there as well
        o.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
    for i, o in enumerate(made):
        o.rotation_euler = (0, 0, -math.pi / 2)
        o.location = (0.6 * i, 0, 0)
        if i:
            b = bpy.data.objects.new("barrel (%s)" % o.name, made[0].data)
            b.rotation_euler, b.location = o.rotation_euler, o.location
            bpy.context.scene.collection.objects.link(b)
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True)
    print("RIMS OK")
