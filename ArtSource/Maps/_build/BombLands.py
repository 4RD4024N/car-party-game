# -*- coding: utf-8 -*-
# BombLands.py: the ground, walls and buildings of the bomb mode's four code-built arenas, each its own shape:
# Factory (a round yard), Scrapyard (two round lots and a neck), Quarry (an uneven pit in three steps), Metro (a vaulted hall with round ends).
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/BombLands.py [-- Factory Metro ...]
# Writes Assets/_Game/Art/Resources/Party/BombLand_<name>.fbx and ArtSource/Maps/BombLands.blend; BombMode.Arena.Land.cs puts them up.
# Child meshes by name: "Look_*" palette, "Dirt_*" the lot's earth, "Glow_*" lamps and windows, "Col_<surface>_*" colliders only (never drawn).
# Metres; x, y here are the game's x, z; bearings in degrees clockwise from +z (y here), as Unity's yaw.
import bpy, bmesh, math, os, sys, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
import TracksideKit as T  # noqa: E402

A = T.A
OUT = os.path.join(BASE, "Assets", "_Game", "Art", "Resources", "Party")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "BombLands.blend")

ASPH, ASPH2, CONC, CONCM, CONCD, CONCDD = "#2B2B30", "#33373D", "#B9B8B0", "#8E8D86", "#7A7C74", "#5E605A"
YEL, BLK, WHITE, OFF, RED, BLUE, GRN = "#F2C230", "#2B2B2B", "#E6E6EA", "#F0ECE0", "#D9453A", "#24579A", "#337342"
BRICK, BRICKD, STEEL, STEELD, STEELDD = "#B5553C", "#8F4230", "#8F979F", "#5A5F66", "#3A3C41"
CORR, CORRD, GLASS, SKY, LAMP = "#8A8D92", "#424C5C", "#3B4F60", "#A9C9E8", "#FFF2BF"
RUST, RUSTD, WOOD, ORANGE = "#A65C2A", "#8A4A24", "#B07A45", "#D9731A"


def polar(r, deg, z=0.0):
    a = math.radians(deg)
    return (r * math.sin(a), r * math.cos(a), z)


class Both:
    """draws the same in the look and in the collider mesh"""
    def __init__(self, *ks):
        self.ks = [k for k in ks if k]

    def push(self, *a, **kw):
        for k in self.ks:
            k.push(*a, **kw)
        return self

    def at(self, *a, **kw):
        for k in self.ks:
            k.at(*a, **kw)
        return self

    def __enter__(self):
        return self

    def __exit__(self, *a):
        for k in self.ks:
            k.m.pop()

    def __getattr__(self, name):
        def call(*a, **kw):
            for k in self.ks:
                getattr(k, name)(*a, **kw)
        return call


class K(T.K):
    def at(self, r, deg, z=0.0, turn=0.0):
        x, y, _ = polar(r, deg)
        return self.push(x, y, z, yaw=-deg - turn)

    def sector(self, r0, r1, a0, a1, z0, z1, col, n=0, top=None, bottom=False, ends=True, inner=None, outer=None):
        """a piece of ring; z0, z1 and the colours may be functions of the share 0..1 along it."""
        n = n or max(1, int(abs(a1 - a0) / 5))
        f = lambda v, t: v(t) if callable(v) else v
        def pt(i, r, z):
            return polar(r, a0 + (a1 - a0) * i / n, z)
        for i in range(n):
            t0, t1, tm = i / n, (i + 1) / n, (i + .5) / n
            lo0, lo1, hi0, hi1 = f(z0, t0), f(z0, t1), f(z1, t0), f(z1, t1)
            c = Vector(pt(i + .5, (r0 + r1) / 2, (lo0 + hi0 + lo1 + hi1) / 4))
            q = f(col, i)
            self.face([pt(i, r0, hi0), pt(i, r1, hi0), pt(i + 1, r1, hi1), pt(i + 1, r0, hi1)], f(top, i) or q, c - Vector((0, 0, 9)))
            if bottom:
                self.face([pt(i, r0, lo0), pt(i, r1, lo0), pt(i + 1, r1, lo1), pt(i + 1, r0, lo1)], q, c + Vector((0, 0, 9)))
            self.face([pt(i, r0, lo0), pt(i + 1, r0, lo1), pt(i + 1, r0, hi1), pt(i, r0, hi0)], f(inner, i) or q, c)
            self.face([pt(i, r1, lo0), pt(i + 1, r1, lo1), pt(i + 1, r1, hi1), pt(i, r1, hi0)], f(outer, i) or q, c)
            if ends and i in (0, n - 1):
                for j in ([0] if i == 0 else []) + ([n] if i == n - 1 else []):
                    tt = j / n
                    self.face([pt(j, r0, f(z0, tt)), pt(j, r1, f(z0, tt)), pt(j, r1, f(z1, tt)), pt(j, r0, f(z1, tt))], q, c)

    def flat(self, pts, col, z=0.0):
        self.face([(p[0], p[1], z) for p in pts], col, (sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts), z - 5))

    def ring(self, r0, r1, a0, a1, col, z=0.0, n=0):
        n = n or max(1, int(abs(a1 - a0) / 5))
        for i in range(n):
            b0, b1 = a0 + (a1 - a0) * i / n, a0 + (a1 - a0) * (i + 1) / n
            c = col(i) if callable(col) else col
            self.flat([polar(r0, b0), polar(r1, b0), polar(r1, b1), polar(r0, b1)] if r0 > 0.01 else [(0, 0), polar(r1, b0), polar(r1, b1)], c, z)

    def dashes(self, r, wide, count, col, share=.5, z=.015):
        for i in range(count):
            a = 360 * i / count
            self.ring(r - wide / 2, r + wide / 2, a, a + 360 / count * share, col, z, 1)

    def quad(self, a, b, c, d, col, away):
        self.face([a, b, c, d], col, away)


class Land:
    def __init__(self, name):
        self.name = name
        self.parts = {}

    def __getitem__(self, key):
        if key not in self.parts:
            self.parts[key] = K(len(self.parts) + 7)
        return self.parts[key]

    def solid(self, look, surface="Concrete"):
        return Both(self[look], self["Col_%s_Things" % surface])

    def export(self):
        root = []
        tris = 0
        for key, k in self.parts.items():
            ob = k.mb.build("%s_%s" % (self.name, key))
            bm = bmesh.new()
            bm.from_mesh(ob.data)
            bmesh.ops.triangulate(bm, faces=bm.faces[:])
            smooth = key.startswith("Dirt")
            for f in bm.faces:
                f.smooth = smooth
            if smooth:
                for e in bm.edges:
                    e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(32)
            bm.to_mesh(ob.data)
            bm.free()
            ob.data.name = ob.name = key
            n = len(ob.data.polygons)
            if not key.startswith("Col_"):
                tris += n
            print("  %-26s %6d" % (key, n))
            root.append(ob)
        print("LAND %s: %d drawn triangles in %d meshes" % (self.name, tris, sum(not k.startswith("Col_") for k in self.parts)))
        bpy.ops.object.select_all(action="DESELECT")
        for ob in root:
            ob.select_set(True)
        bpy.context.view_layer.objects.active = root[0]
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "BombLand_%s.fbx" % self.name), use_selection=True, object_types={"MESH"},
                                 apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                                 bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE",
                                 add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
        for ob in root:
            ob.name = self.name + "_" + ob.name


# ------------------------------------------------------------------ the factory: round
def bay_brick(k, w, h):
    k.box(0, 7, 0, w, 14, h, BRICK, top=CONCD)
    k.box(0, -.12, 0, w, .3, 1.2, CONCD)
    for x in (-w / 2 + .5, 0, w / 2 - .5):
        k.box(x, -.2, 1.2, .9, .5, h - 1.2, BRICKD)
    for x in (-w / 4, w / 4):
        k.box(x, -.02, 2.6, w / 2 - 3.2, .2, h - 5.2, GLASS)
        k.box(x, -.12, 2.3, w / 2 - 2.6, .4, .3, CONC)
        k.box(x, -.12, h - 2.6, w / 2 - 2.6, .4, .45, CONC)
        for i in (-1, 0, 1):
            k.box(x + i * (w / 2 - 3.2) / 4, -.14, 2.6, .16, .12, h - 5.2, STEELDD)
        for i in (1, 2):
            k.box(x, -.14, 2.6 + (h - 5.2) * i / 3, w / 2 - 3.2, .12, .16, STEELDD)
    k.box(0, .0, h, w, .8, .5, CONC)
    # saw-tooth roof lights
    for i in range(3):
        x = -w / 2 + w / 6 + i * w / 3
        a, b = w / 6, 12.5
        p = [(x - a, .8, h), (x + a, .8, h), (x + a, .8, h + 2.6)]
        q = [(px, b, pz) for px, _, pz in p]
        c = (x + a / 2, 6, h + .8)
        k.face(p, BRICK, c)
        k.face([p[1], p[2], q[2], q[1]], SKY, c)
        k.face([p[0], p[2], q[2], q[0]], CORR, c)


def bay_gate(k, w, h):
    k.box(0, 7, 0, w, 14, h, CORR, top=CORRD)
    k.box(0, -.12, 0, w, .3, 1.2, CONCD)
    k.box(0, -.15, 0, 8.4, .5, 7.2, STEELDD)
    for i in range(8):
        k.box(0, -.34, .1 + i * .82, 7.4, .2, .7, ORANGE if i % 4 else YEL)
    for s in (-1, 1):
        k.box(s * 4.9, -1.0, 0, .8, .8, 1.3, YEL)
        k.box(s * 6.9, -.15, h - 3.2, 2.6, .3, 1.5, GLASS)
        k.box(s * (w / 2 - .4), -.15, 1.2, .8, .4, h - 1.2, STEELD)
    k.box(0, -.7, 7.3, 9.6, 1.6, .3, YEL)
    k.box(0, -.1, h - .9, w, .4, .9, YEL)
    k.gable(0, 7, h, w - .6, 13, 2.4, CORRD, end=CORR)


def bay_works(k, w, h):
    # tanks and pipes before a low wall
    k.box(0, 9, 0, w, 10, h * .62, CONC, top=CONCD)
    k.box(0, .2, 0, w, .8, 3.4, CONCD, top=CONC)
    for x, r, c in ((-w * .3, 2.7, WHITE), (w * .04, 2.7, STEEL), (w * .34, 2.2, ORANGE)):
        k.cyl(x, 3.6, 0, r, r, h * .8, c, 14)
        k.cyl(x, 3.6, h * .8, r, r * .35, 1.2, c, 14)
        k.cyl(x, 3.6, h * .45, r + .06, r + .06, .7, YEL, 14)
    for z, c in ((4.6, YEL), (5.7, GRN), (6.8, STEEL)):
        k.beam((-w / 2, .5, z), (w / 2, .5, z), .55, c)
    for x in (-w / 2 + .6, 0, w / 2 - .6):
        k.box(x, .5, 3.4, .5, .5, 4.2, STEELDD)


def factory(L):
    g = L["Look_Ground"]
    # the yard: a dark ring road, a paler working ring, a concrete apron round the plaza
    n = 72
    g.ring(12, 22, 0, 360, lambda i: CONC if i % 6 < 3 else CONCM, n=n)
    g.ring(22, 37, 0, 360, ASPH, n=n)
    g.ring(37, 57, 0, 360, lambda i: ASPH2, n=n)
    g.ring(57, 72, 0, 360, ASPH, n=n)
    c = L["Col_Asphalt_Yard"]
    c.ring(0, 74, 0, 360, ASPH, n=36)
    m = L["Look_Marks"]
    m.ring(21.4, 22, 0, 360, lambda i: YEL if i % 2 else BLK, .015, 120)
    m.dashes(29.5, .35, 48, WHITE)
    m.dashes(63.5, .35, 90, WHITE)
    m.ring(36.8, 37.15, 0, 360, YEL, .015, 90)
    m.ring(56.85, 57.2, 0, 360, YEL, .015, 120)
    m.ring(68.4, 69.6, 0, 360, lambda i: YEL if i % 2 else BLK, .015, 200)
    for a in range(0, 360, 45):
        for r in (39.5, 43.5, 47.5, 51.5):
            with m.at(r, a):
                m.flat([(-.18, 0), (.18, 0), (.18, 2.4), (-.18, 2.4)], WHITE, .015)
    # arrows round the ring road
    for a in range(20, 380, 45):
        with m.at(66, a, 0, 90):
            m.flat([(-.25, -2), (.25, -2), (.25, .5), (-.25, .5)], WHITE, .015)
            m.flat([(-1, .5), (1, .5), (0, 2.2)], WHITE, .015)
    # plaza: round, four ramps in its foot
    p = L.solid("Look_Plaza")
    p.sector(0.01, 12, 0, 360, 0, 1.2, lambda i: YEL if i % 2 else BLK, 48, top=lambda i: CONC if i % 12 < 6 else CONCM, ends=False)
    L["Look_Plaza"].ring(10.9, 11.7, 0, 360, YEL, 1.215, 48)
    for a in range(0, 360, 90):
        with p.at(0, a):
            p.solid([[(-4, 20.6, -.05), (4, 20.6, -.05), (4, 20.6, 0.0), (-4, 20.6, 0.0)],
                     [(-4, 11.6, -.05), (4, 11.6, -.05), (4, 11.6, 1.2), (-4, 11.6, 1.2)]], CONCD)
        with L["Look_Plaza"].at(0, a):
            for s in (-3.7, 3.7):
                q = L["Look_Plaza"]
                q.face([(s - .25, 20.4, .03), (s + .25, 20.4, .03), (s + .25, 12, 1.2), (s - .25, 12, 1.2)], YEL, (s, 16, -5))
    # the halls all round
    kinds = [bay_brick, bay_gate, bay_brick, bay_works, bay_brick, bay_gate, bay_works, bay_brick]
    w = 2 * 70 * math.tan(math.radians(7.5))
    for i in range(24):
        a = i * 15
        k = L["Look_Halls%d" % (i // 6)]
        with k.at(70, a):
            kinds[(i * 3 + i // 8) % 8](k, w, (11, 13, 10, 12)[i % 4])
        c = L["Col_Concrete_Things"]
        with c.at(70, a):
            c.face([(-w / 2, 0, -1), (w / 2, 0, -1), (w / 2, 0, 24), (-w / 2, 0, 24)], CONC, (0, 9, 5))
    # what stands behind
    b = L["Look_Behind"]
    b.ring(83, 150, 0, 360, lambda i: ASPH2 if i % 5 else CONCM, -.1, 40)
    for a, r, h in ((28, 92, 44), (39, 95, 36), (152, 92, 40), (246, 94, 46), (258, 92, 34)):
        with b.at(r, a):
            for j in range(6):
                t = h / 6
                b.cyl(0, 0, j * t, 2.6 - j * .2, 2.4 - j * .2, t, (RED if j % 2 else WHITE) if j > 2 else BRICK, 12)
            b.cyl(0, 0, h, 1.5, 1.7, 1.0, STEELDD, 12)
    for a, r in ((96, 106), (110, 112), (318, 108)):
        with b.at(r, a):
            b.lathe([(13, 0), (10.5, 10), (9, 20), (9.4, 27), (10, 31), (9.2, 31), (8.4, 24)], [CONC, CONC, CONCM, CONC, WHITE, CONCDD], 20)
    rng = random.Random(4)
    for i in range(46):
        a = i * 360 / 46 + rng.uniform(-2, 2)
        with b.at(rng.uniform(100, 146), a, 0, rng.uniform(-20, 20)):
            h = rng.uniform(9, 22)
            c0 = rng.choice([BRICK, BRICKD, CORR, CORRD, CONCM])
            b.box(0, 0, -.2, rng.uniform(12, 24), 14, h, c0, top=CORRD)
            if i % 3 == 0:
                b.cyl(3, 0, h, 1, .9, rng.uniform(4, 9), STEEL, 8)
    # two open halls, bent with the yard: A the bombs' line, B the paint shop's racks
    for a0, key, roof in ((15, "Look_HallA", BLUE), (115, "Look_HallB", "#C9661A")):
        k, s = L[key], L.solid(key)
        k.sector(37.2, 55.6, a0, a0 + 50, 7.0, 7.4, STEELDD, 12, top=roof, bottom=True)
        for j in range(5):
            k.sector(38.5, 54.5, a0 + 2 + j * 10, a0 + 7 + j * 10, 7.4, 8.5, SKY, 2, top=roof)
        for j in range(5):
            for r in (38.2, 54.6):
                with s.at(r, a0 + 1 + j * 12):
                    s.box(0, 0, 0, .85, .85, 7.0, STEELD)
                with k.at(r, a0 + 1 + j * 12):
                    k.box(0, 0, 0, 1.15, 1.15, .9, YEL)
            with k.at(46.4, a0 + 1 + j * 12):
                k.box(0, 0, 6.2, .5, 16, .8, STEELD, bottom=True)
        for (b0, b1) in ((0, 15), (35, 50)):
            s.sector(55, 55.6, a0 + b0, a0 + b1, 0, 7.0, lambda i: CORR if i % 2 else CORRD, 5)
        for j in range(4):
            k.sector(40, 52.5, a0 + 6.5 + j * 12, a0 + 7.2 + j * 12, 6.7, 6.85, LAMP, 1, bottom=True)
    # the line: a belt bent through hall A with bombs on it
    s, k = L.solid("Look_HallA"), L["Look_HallA"]
    for b0, b1 in ((20, 34), (46, 60)):
        s.sector(45, 47, b0, b1, 0, 1.05, STEELD, 6, top=BLK)
        k.sector(44.75, 45, b0, b1, .75, 1.2, YEL, 6, bottom=True)
        k.sector(47, 47.25, b0, b1, .75, 1.2, YEL, 6, bottom=True)
        for j in range(4):
            with k.at(46, b0 + 2 + j * 3.4):
                k.lathe([(.25, 1.05), (.62, 1.3), (.72, 1.7), (.6, 2.1), (.24, 2.35), (.24, 2.55)], [BLK, BLK, BLK, BLK, STEEL], 10)
    s, k = L.solid("Look_HallB"), L["Look_HallB"]
    for a, r in ((123, 43), (123, 49.5), (157, 43), (157, 49.5), (140, 46.2)):
        with s.at(r, a):
            s.box(0, 0, 0, 1.7, 5.4, 4.6, ORANGE if a != 140 else BLUE)
        with k.at(r, a):
            for z in (.35, 1.8, 3.25):
                for y in (-1.7, 0, 1.7):
                    k.box(0, y, z, 1.86, 1.4, 1.05, (WOOD, RED, YEL, WHITE)[int(z * 2 + y + 9) % 4])
    # the bent overpass on the west side
    s, k = L.solid("Look_Bridge"), L["Look_Bridge"]
    up = 4.2
    s.sector(41.5, 50.5, 240, 300, up - .6, up, CONCD, 14, top=CONCM, bottom=True, inner=YEL, outer=YEL)
    s.sector(41.5, 50.5, 216, 240, -.05, lambda t: .0 + up * t, CONCD, 6, top=CONCM)
    s.sector(41.5, 50.5, 300, 324, -.05, lambda t: up * (1 - t), CONCD, 6, top=CONCM)
    for r in (41.5, 50.15):
        s.sector(r, r + .35, 236, 304, lambda t: up - .1 - (.0 if .06 < t < .94 else .7), lambda t: up + .95 - (.0 if .06 < t < .94 else .7), YEL, 17)
    for a in (246, 262, 278, 294):
        for r in (42.6, 49.4):
            with s.at(r, a):
                s.cyl(0, 0, 0, .6, .6, up - .6, CONCD, 10)
            with k.at(r, a):
                k.cyl(0, 0, 0, .75, .75, 1.0, YEL, 10)
    for i in range(12):
        if 240 <= 218 + i * 9 and 222 + i * 9 <= 300:
            k.ring(45.85, 46.15, 218 + i * 9, 222 + i * 9, WHITE, up + .02, 1)
    # the ring conveyor's posts and rail over the inner road (its bombs ride in the game)
    s, k = L.solid("Look_Rail"), L["Look_Rail"]
    for i in range(8):
        with s.at(36.9, i * 45 + 22.5):
            s.box(0, 0, 0, .6, .6, 9.0, YEL)
        with k.at(36.9, i * 45 + 22.5):
            k.box(0, -1.6, 9.0, .5, 3.8, .5, YEL, bottom=True)
            k.beam((0, 0, 7.4), (0, -1.7, 9.0), .3, YEL)
            k.box(0, 0, 0, 1.1, 1.1, .5, CONCD)
    k.sector(33.75, 34.25, 0, 360, 8.65, 9.0, STEELDD, 72, bottom=True, ends=False)
    k.sector(33.55, 34.45, 0, 360, 8.55, 8.66, ORANGE, 72, bottom=True, ends=False)


# ------------------------------------------------------------------ the scrapyard: two lots and a neck
LOT_A, LOT_B, FILLET = (-38.0, 6.0, 36.0), (38.0, -6.0, 38.0), 12.0


def scrap_outline(step=2.4):
    """counter-clockwise points of the yard's edge"""
    (ax, ay, ar), (bx, by, br), f = LOT_A, LOT_B, FILLET
    d = math.hypot(bx - ax, by - ay)
    ux, uy = (bx - ax) / d, (by - ay) / d
    ra, rb = ar + f, br + f
    t = (ra * ra - rb * rb + d * d) / (2 * d)
    h = math.sqrt(ra * ra - t * t)
    top = (ax + ux * t - uy * h, ay + uy * t + ux * h)
    low = (ax + ux * t + uy * h, ay + uy * t - ux * h)
    ang = lambda c, p: math.atan2(p[1] - c[1], p[0] - c[0])
    def arc(c, r, a0, a1, ccw):
        while ccw and a1 < a0: a1 += 2 * math.pi
        while not ccw and a1 > a0: a1 -= 2 * math.pi
        n = max(2, int(abs(a1 - a0) * r / step))
        return [(c[0] + r * math.cos(a0 + (a1 - a0) * i / n), c[1] + r * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n)]
    A0, B0 = (ax, ay), (bx, by)
    return (arc(B0, br, ang(B0, low), ang(B0, top), True) + arc(top, f, ang(top, B0), ang(top, A0), False)
            + arc(A0, ar, ang(A0, top), ang(A0, low), True) + arc(low, f, ang(low, A0), ang(low, B0), False))


CARS = ["#9E2E24", "#24579A", "#C9CDD2", "#80858C", "#8A4A24", "#30475C", "#A65C2A", "#C9CDD2", "#7A8FA0", "#8C3D24", "#B58A20", "#5A5F66"]


def crushed(k, col, w=4.1, d=2.2, h=1.4, plain=False):
    """a car pressed flat, long along x: body, what is left of the cab, wheels"""
    r = k.rng
    j = lambda s: r.uniform(-s, s)
    a, b = w / 2, d / 2
    if plain:
        k.box(0, 0, 0, w, d, h * .62, col)
        k.box(j(.2), 0, h * .62, w * .55, d * .86, h * .38, STEELDD, top=col)
        return
    def ring(x0, x1, y, z, o=0.0):
        m = (x0 + x1) / 2 + j(.25)
        return [(x0, -y, z + j(o)), (m, -y + j(.12), z), (x1, -y, z + j(o)), (x1, y, z + j(o)), (m, y + j(.12), z), (x0, y, z + j(o))]
    k.solid([ring(-a + .1, a - .1, b - .12, 0), ring(-a, a, b, h * .28), ring(-a + j(.1), a + j(.1), b - .05, h * .6, .06)], [STEELDD, col], top=col)
    c = j(.25)
    k.solid([ring(c - a * .55, c + a * .5, b - .12, h * .56), ring(c - a * .42, c + a * .36, b - .28, h * .88)], [GLASS], top=col)
    k.box(c - a * .03, 0, h * .86, a * .84, d - .42, h * .15, col)
    for s in (-1, 1):
        k.box(s * a * .62, -b + .02, .02, .74, .24, .62, T.TYRE)
        k.box(s * a * .62, -b - .06, .2, .34, .14, .28, STEEL)
    k.box(-a + .04, -b * .55, h * .34, .1, .4, .2, WHITE)
    k.box(a - .04, -b * .55, h * .34, .1, .4, .2, RED)


def heap(k, r, h, n=13, cols=(RUST, STEELD, RUSTD, "#80858C", "#8A4A24")):
    j = [k.rng.uniform(.82, 1.15) for _ in range(n)]
    prev = None
    for f, z in ((1, -.4), (.8, .3), (.55, .62), (.28, .88), (.02, 1.0)):
        ring = [(r * f * j[i] * math.cos(2 * math.pi * i / n), r * f * j[i] * math.sin(2 * math.pi * i / n), h * z + (k.rng.uniform(-.06, .06) * h if 0 < f < 1 else 0)) for i in range(n)]
        if prev:
            for i in range(n):
                e = (i + 1) % n
                k.face([prev[i], prev[e], ring[e]], k.rng.choice(cols), (0, 0, -h))
                k.face([prev[i], ring[e], ring[i]], k.rng.choice(cols), (0, 0, -h))
        prev = ring


def mound(ks, x, y, r, h, top, n=32):
    prof = [(1.0, -.04), (.86, .1), (.7, .34), (.5, .7), (.36, .94), (.26, 1.0)]
    rings = [[(x + (top + (r - top) * (f - .26) / .74) * math.cos(2 * math.pi * i / n), y + (top + (r - top) * (f - .26) / .74) * math.sin(2 * math.pi * i / n), h * z) for i in range(n)] for f, z in prof]
    for k in ks:
        for a, b in zip(rings, rings[1:]):
            for i in range(n):
                j = (i + 1) % n
                k.face([a[i], a[j], b[j], b[i]], RUST, (x, y, -20))
        k.face(rings[-1], RUST, (x, y, -20))


def scrapyard(L):
    edge = scrap_outline()
    n = len(edge)
    def off(i, d):
        a, b = Vector(edge[(i - 1) % n]), Vector(edge[(i + 1) % n])
        t = (b - a).normalized()
        return (edge[i][0] + t.y * d, edge[i][1] - t.x * d)
    dirt, col = L["Dirt_Yard"], L["Col_Dirt_Yard"]
    wide = [off(i, 3) for i in range(n)]
    for k in (dirt, col):
        k.flat(wide, RUST)
    mound((dirt, col), LOT_A[0], LOT_A[1], 17.5, 3.4, 7.5)
    # the ground goes on behind the walls and climbs
    d2 = L["Dirt_Berm"]
    rng = random.Random(9)
    rows = []
    for dist, h in ((2.4, 0), (9, 3.4), (17, 7.5), (30, 9.5), (60, 8)):
        rows.append([(*off(i, dist), h + (rng.uniform(-.7, .7) if h else 0)) for i in range(0, n, 2)])
    for a, b in zip(rows, rows[1:]):
        for i in range(len(a)):
            j = (i + 1) % len(a)
            d2.face([a[i], a[j], b[j], b[i]], RUST, (a[i][0], a[i][1], -60))
    # crushed cars, three to five high, all round
    c = L["Col_Metal_Wall"]
    for i in range(n):
        j = (i + 1) % n
        p, q = edge[i], edge[j]
        c.face([(p[0], p[1], -1), (q[0], q[1], -1), (q[0], q[1], 22), (p[0], p[1], 22)], RUST, (*off(i, 8), 5))
    length, run, last = 0, [], edge[0]
    for i in range(1, n + 1):
        p = edge[i % n]
        length += math.hypot(p[0] - last[0], p[1] - last[1])
        run.append((length, i % n))
        last = p
    count = int(length / 4.35)
    for s in range(count):
        want = (s + .5) * length / count
        i = next(ix for (l, ix) in run if l >= want)
        a, b = Vector(edge[(i - 1) % n]), Vector(edge[(i + 1) % n])
        yaw = math.degrees(math.atan2(b.y - a.y, b.x - a.x))
        k = L["Look_Wall%d" % (s * 4 // count)]
        o = off(i, 1.25)
        tall = 3 + (s * 7 % 3)
        for z in range(tall):
            with k.push(o[0], o[1], z * 1.4 - .02, yaw + k.rng.uniform(-2.5, 2.5)):
                crushed(k, k.rng.choice(CARS), h=1.42)
        o = off(i, 3.6)
        for z in range(max(1, tall - 1), tall + 2):
            with k.push(o[0], o[1], z * 1.4, yaw + k.rng.uniform(-6, 6)):
                crushed(k, k.rng.choice(CARS), w=4.3, plain=True)
    # behind: heaps, dead buses, a chimney line
    b = L["Look_Behind"]
    for i in range(0, n, max(1, n // 15)):
        o = off(i, rng.uniform(22, 34))
        # across the neck's bend the other side is near
        if min(math.hypot(o[0] - q[0], o[1] - q[1]) for q in edge) < 19:
            continue
        with b.push(o[0], o[1], 7.5, rng.uniform(0, 360)):
            heap(b, rng.uniform(8, 13), rng.uniform(6, 12))
    for i, (cc) in zip((int(n * .1), int(n * .37), int(n * .63), int(n * .86)), (YEL, BLUE, "#C9CDD2", RED)):
        o = off(i, 13)
        a = edge[(i + 1) % n]
        with b.push(o[0], o[1], 5.6, math.degrees(math.atan2(a[1] - edge[i][1], a[0] - edge[i][0])) + 8, 0, 4):
            b.box(0, 0, 0, 11, 2.8, 3.0, cc, taper=.12)
            b.box(0, 0, 1.4, 10.2, 2.86, .95, GLASS)
    # inside: the ring of cubes round the hill of the west lot
    s = L.solid("Look_Inside", "Metal")
    for start in (15, 135, 255):
        for j in range(5):
            a = start + j * 11.5
            for z in range(1 + (j * 2 + start // 60) % 3):
                x, y, _ = polar(28.3, a)
                with s.push(LOT_A[0] + x, LOT_A[1] + y, z * 1.4, -a + (j * 37 % 9 - 4)):
                    crushed(L["Look_Inside"], CARS[(j * 3 + start + z * 5) % len(CARS)])
                    L["Col_Metal_Things"].box(0, 0, 0, 4.0, 2.1, 1.4, RUST)


    # the deck of the east lot: two layers to drive over (BombMode adds its slopes)
    for z in range(2):
        for i in range(4):
            for q in range(5):
                with L["Look_Inside"].push(LOT_B[0] - 3.3 + i * 2.2, LOT_B[1] - 8 + q * 4, z * 1.4, 90):
                    crushed(L["Look_Inside"], CARS[(i * 3 + q * 7 + z) % len(CARS)])
    L["Col_Metal_Things"].box(LOT_B[0], LOT_B[1], -.1, 8.6, 20, 2.88, RUST)


# ------------------------------------------------------------------ the quarry: an uneven pit in steps
def wob(deg, base, seed=0.0):
    a = math.radians(deg)
    return base * (1 + .085 * math.sin(2 * a + 1 + seed) + .05 * math.sin(3 * a + 2.1 + seed) + .025 * math.sin(7 * a + seed * 3))


STEP = 4.0
RAMPS1, RAMPS2 = ((20, 66), (200, 246)), ((106, 142), (286, 322))
BANDS = ["#9E9C94", "#8D8478", "#B5AD98", "#7D746A", "#A89F8C", "#BDB5A2"]


def pit(deg):
    return wob(deg, 36), wob(deg, 54, .25), wob(deg, 71, .45)


def quarry(L):
    tops, cliff, col, rim = L["Dirt_Floor"], L["Look_Cliffs"], L["Col_Gravel_Pit"], L["Look_Rim"]
    cuts = sorted(set([i * 3.0 for i in range(120)] + [a for r in RAMPS1 + RAMPS2 for a in r]))
    def shelf(deg, ramps):
        for a, b in ramps:
            if a <= deg <= b:
                return (deg - a) / (b - a)
        return 1.0
    rng = random.Random(3)
    jit = {}
    def j(key, amp):
        if key not in jit:
            jit[key] = rng.uniform(-amp, amp)
        return jit[key]
    def cliff_face(p, q, z0a, z0b, z1a, z1b, lean, key, bands):
        """from foot points p, q (bearing, radius) up; leans outward; layered"""
        for b in range(bands):
            t0, t1 = b / bands, (b + 1) / bands
            def pt(w, t, za, zb, kk):
                push = j((key, round(kk % 360, 2), round(t * 99)), .5) if 0 < t < 1 else 0
                return polar(w[1] + lean * t + push, w[0], za + (zb - za) * t)
            quad = [pt(p, t0, z0a, z1a, p[0]), pt(q, t0, z0b, z1b, q[0]), pt(q, t1, z0b, z1b, q[0]), pt(p, t1, z0a, z1a, p[0])]
            away = polar(p[1] + 30, p[0], 0)
            c = BANDS[(b + key * 2) % len(BANDS)] if j((key, b, p[0], 'c'), 1) < .55 else BANDS[(b + key * 2 + 1) % len(BANDS)]
            cliff.face(quad[:3], c, away)
            cliff.face([quad[0], quad[2], quad[3]], c, away)
            if key < 3:
                col.face(quad, c, away)
    lean = .7
    for i, a in enumerate(cuts):
        b = cuts[(i + 1) % len(cuts)]
        b_ = b if b > a else b + 360
        mid = (a + b_) / 2
        ra, rb = pit(a), pit(b_)
        inside = lambda ramps: any(x <= mid <= y for x, y in ramps)
        ha = shelf(a, RAMPS1) if inside(RAMPS1) else 1.0
        hb = shelf(b_, RAMPS1) if inside(RAMPS1) else 1.0
        ga = shelf(a, RAMPS2) if inside(RAMPS2) else 1.0
        gb = shelf(b_, RAMPS2) if inside(RAMPS2) else 1.0
        P = lambda r, d, z: polar(r, d, z)
        def ground(r0a, r0b, r1a, r1b, z0a, z0b, z1a, z1b):
            q = [P(r0a, a, z0a), P(r1a, a, z1a), P(r1b, b_, z1b), P(r0b, b_, z0b)]
            tops.face(q, RUST, polar(r0a, a, -60))
            col.face(q, RUST, polar(r0a, a, -60))
        # floor, cut in rings so its light runs smoothly
        for f0, f1 in ((0, .4), (.4, .75), (.75, 1)):
            if f0 == 0:
                q = [(0, 0, 0), P(ra[0] * f1, a, 0), P(rb[0] * f1, b_, 0)]
                tops.face(q, RUST, (0, 0, -9)); col.face(q, RUST, (0, 0, -9))
            else:
                ground(ra[0] * f0, rb[0] * f0, ra[0] * f1, rb[0] * f1, 0, 0, 0, 0)
        for lvl, (r0a, r0b, r2a, r2b, sa, sb, key) in enumerate(((ra[0], rb[0], ra[1], rb[1], ha, hb, 0), (ra[1], rb[1], ra[2], rb[2], ga, gb, 1))):
            z = STEP * lvl
            w = 8.5
            top = z + STEP
            za, zb = z + STEP * sa, z + STEP * sb
            cliff_face((a, r0a), (b_, r0b), z, z, za, zb, lean, key, 3)
            ground(r0a + lean, r0b + lean, r0a + w, r0b + w, za, zb, za, zb)
            if sa < 1 or sb < 1:
                cliff_face((a, r0a + w), (b_, r0b + w), za, zb, top, top, lean, key + (0 if key else 0), 3)
                ground(r0a + w + lean, r0b + w + lean, r2a, r2b, top, top, top, top)
            else:
                ground(r0a + w, r0b + w, r2a, r2b, top, top, top, top)
        z = STEP * 2
        # the last wall, with a ledge, then the land above
        cliff_face((a, ra[2]), (b_, rb[2]), z, z, z + 7, z + 7, 1.2, 3, 4)
        rim.face([P(ra[2] + 1.2, a, z + 7), P(rb[2] + 1.2, b_, z + 7), P(rb[2] + 4.4, b_, z + 7.4), P(ra[2] + 4.4, a, z + 7.4)], "#BDB5A2", (0, 0, -90))
        ea, eb = j(('e', a % 360), 1.6), j(('e', b_ % 360), 1.6)
        cliff_face((a, ra[2] + 4.4), (b_, rb[2] + 4.4), z + 7.4, z + 7.4, z + 14 + ea, z + 14 + eb, 1.5, 4, 3)
        prev = [(ra[2] + 5.9, z + 14 + ea), (rb[2] + 5.9, z + 14 + eb)]
        for dr, h in ((9, 14.6), (30, 17), (70, 13)):
            na, nb = (ra[2] + dr + 6, z + h + j((dr, a % 360), 1)), (rb[2] + dr + 6, z + h + j((dr, b_ % 360), 1))
            rim.face([P(prev[0][0], a, prev[0][1]), P(prev[1][0], b_, prev[1][1]), P(nb[0], b_, nb[1]), P(na[0], a, na[1])], "#5B9040", (0, 0, -90))
            prev = [na, nb]
        w = L["Col_Stone_Wall"]
        w.face([P(ra[2] + .3, a, z - 5), P(rb[2] + .3, b_, z - 5), P(rb[2] + .3, b_, z + 26), P(ra[2] + .3, a, z + 26)], CONC, polar(ra[2] + 20, a, z))
        # a second skin behind, its joints elsewhere
        a2, b2 = a + 1.3, b_ + 1.3
        w.face([P(pit(a2)[2] + 1.5, a2, z - 5), P(pit(b2)[2] + 1.5, b2, z - 5), P(pit(b2)[2] + 1.5, b2, z + 26), P(pit(a2)[2] + 1.5, a2, z + 26)], CONC, polar(ra[2] + 20, a, z))
    # the ramps' high side ends: a wall where a shelf jumps from ground to step
    for ramps, idx, z in ((RAMPS1, 0, 0), (RAMPS2, 1, STEP)):
        for a, _ in ramps:
            r = pit(a)[idx]
            q = [polar(r, a, z), polar(r + 8.5, a, z), polar(r + 8.5 + lean, a, z + STEP), polar(r + lean, a, z + STEP)]
            for k in (cliff, col):
                k.face(q, BANDS[1], polar(r + 4, a - 20, z))
    # loose rocks along the steps' lips: a car sees the edge before it goes over
    for idx, top, ramps in ((0, STEP, RAMPS1), (1, STEP * 2, RAMPS2)):
        a = 3.0
        while a < 360:
            on = any(x - 3 < a < y + 4 for x, y in ramps)
            if not on and (int(a / 24) % 3):
                x, y, _ = polar(pit(a)[idx] + 1.35, a)
                size = rng.uniform(.75, 1.15)
                with L["Look_Rocks"].push(x, y, top, rng.uniform(0, 360)):
                    L["Look_Rocks"].rock(0, 0, -.2, size, size * 1.15, BANDS[1], BANDS[2])
                L["Col_Stone_Things"].cyl(x, y, top - .1, size, size * .6, size * 1.1, CONC, 6)
            a += 360 / (2 * math.pi * pit(a)[idx]) * 3.1
    k = L["Look_Rocks"]
    for r, a, size in ((15, 42, 1.9), (17.5, 230, 2.2), (14.5, 318, 1.7), (45, 160, 2.4), (47, 262, 1.8), (63, 60, 2.6), (62, 188, 2.8), (64, 250, 2.2)):
        rr = pit(a)
        z = 0 if r < 30 else STEP if r < 55 else STEP * 2
        rad = r if r < 30 else rr[1] - 2.6 if r < 55 else rr[2] - 3
        x, y, _ = polar(rad, a)
        with k.push(x, y, z, a * 3):
            k.rock(0, 0, -.4, size, size * 1.3, BANDS[0], BANDS[2])
            k.rock(size * 1.05, size * .5, -.3, size * .55, size * .7, BANDS[3], BANDS[2])
            k.rock(-size * .8, size * .8, -.3, size * .45, size * .5, BANDS[1], BANDS[2])
        L["Col_Stone_Things"].cyl(x, y, z - .3, size * 1.05, size * .6, size * 1.35, CONC, 8)
    # pines over the rim
    t = L["Look_Trees"]
    for i in range(70):
        a = i * 360 / 70 + rng.uniform(-2, 2)
        r = pit(a)[2] + rng.uniform(13, 42)
        x, y, _ = polar(r, a)
        h = rng.uniform(7, 13)
        with t.push(x, y, STEP * 2 + 13.6, rng.uniform(0, 90)):
            t.cyl(0, 0, -.5, .35, .3, 2.4, "#6B4A2E", 5)
            for q in range(3):
                t.cyl(0, 0, 1.4 + q * h * .24, h * (.27 - q * .06), .05, h * .42, ("#2F6A32", "#38853D", "#3F7A3A")[(i + q) % 3], 7, bottom=True)
    # crusher's belt: from the mill in the middle up to the silo on the east bench
    m = L["Look_Plant"]
    a, b = Vector((3.4, 0, 6.6)), Vector((61, 0, 14.6))
    for side in (-1, 1):
        off = Vector((0, side * 1.15, 0))
        m.beam(a + off, b + off, .24, YEL)
        m.beam(a + off + Vector((0, 0, 1.4)), b + off + Vector((0, 0, 1.4)), .24, YEL)
        for i in range(15):
            p, q = a.lerp(b, i / 15) + off, a.lerp(b, (i + 1) / 15) + off
            up = Vector((0, 0, 1.4))
            m.beam(p if i % 2 else p + up, q + up if i % 2 else q, .15, YEL)
    m.beam(a + Vector((0, 0, .35)), b + Vector((0, 0, .35)), 1.9, BLK, .2)
    s = L.solid("Look_Plant", "Metal")
    for x, foot in ((22, 0), (47, STEP)):
        z = a.z + (b.z - a.z) * (x - a.x) / (b.x - a.x)
        for side in (-1.1, 1.1):
            s.box(x, side, foot - .2, .6, .5, z - foot + .1, STEELD)
        m.beam((x, -1.1, foot + .6), (x, 1.1, z - 1), .25, STEELD)
        s.box(x, 0, foot - .1, 1.5, 3.2, .8, CONCD)
    s.cyl(63.5, 0, STEP * 2 - .2, 3.0, 3.0, 7.4, STEEL, 14)
    m.cyl(63.5, 0, STEP * 2 + 7.2, 3.0, 1.0, 1.6, YEL, 14)
    m.cyl(63.5, 0, STEP * 2 + 2.6, 3.07, 3.07, .8, YEL, 14)


# ------------------------------------------------------------------ the metro: a vaulted hall, round concourses over the tracks
HALL, SIDE, END, UP = 58.0, 38.0, 46.0, 4.0
T_IN, T_MID, T_OUT, DEEP = 14.0, 19.0, 24.0, 2.5
SPRING, RISE = 9.0, 12.5
CREAM, CREAM2, SAND, TERRA, TERRAD, TEAL, TEALD, NAVY = "#F0ECE0", "#EBDDBE", "#D9C79E", "#C46A45", "#9C4F32", "#4AA58E", "#3F5566", "#2F4468"
PAVE, PAVE2, PAVE3 = "#BDB5A2", "#9E9E98", "#7C7F76"


def tiles(k, x0, x1, y0, y1, z, size, cols, keep=None):
    nx, ny = max(1, round((x1 - x0) / size)), max(1, round((y1 - y0) / size))
    for i in range(nx):
        for j in range(ny):
            a, b = x0 + (x1 - x0) * i / nx, x0 + (x1 - x0) * (i + 1) / nx
            c, d = y0 + (y1 - y0) * j / ny, y0 + (y1 - y0) * (j + 1) / ny
            if keep and not keep((a + b) / 2, (c + d) / 2):
                continue
            k.flat([(a, c), (b, c), (b, d), (a, d)], cols[(i + j) % len(cols)], z)


def metro(L):
    # floors: big tiles, a dark band and a yellow line at every edge over the tracks
    f, c = L["Look_Floor"], L["Col_Concrete_Floor"]
    tiles(f, -HALL, HALL, -12.8, 12.8, 0, 2.13, (PAVE, PAVE2))
    for t in (-1, 1):
        tiles(f, -HALL, HALL, min(t * 25.2, t * 37), max(t * 25.2, t * 37), 0, 1.97, (PAVE, "#A89F8C"))
        for lo, hi, cc in ((12.8, 13.3, PAVE3), (13.3, 13.7, YEL), (13.7, 14, PAVE3), (24, 24.3, PAVE3), (24.3, 24.7, YEL), (24.7, 25.2, PAVE3), (37, 38, TEALD)):
            y0, y1 = sorted((t * lo, t * hi))
            f.flat([(-HALL, y0), (HALL, y0), (HALL, y1), (-HALL, y1)], cc, 0)
        y0, y1 = sorted((t * T_OUT, t * 39))
        c.flat([(-HALL - 1, y0), (HALL + 1, y0), (HALL + 1, y1), (-HALL - 1, y1)], PAVE, 0)
    c.flat([(-HALL - 1, -T_IN), (HALL + 1, -T_IN), (HALL + 1, T_IN), (-HALL - 1, T_IN)], PAVE, 0)
    # the round mosaic in the middle
    m = L["Look_Marks"]
    for r0, r1, n, cols in ((0.01, 5.2, 24, (NAVY,)), (5.2, 8.6, 32, (TEAL, CREAM)), (8.6, 9.3, 48, (NAVY,)), (9.3, 11.2, 48, (TERRA, CREAM2, TERRA, YEL))):
        m.ring(r0, r1, 0, 360, lambda i: cols[i % len(cols)], .015, n)
    tr = L["Look_Track"]
    for t in (-1, 1):
        y = lambda v: t * v
        def slab(v0, v1, x0, x1, z, cc, ks):
            a, b = sorted((y(v0), y(v1)))
            for k in ks:
                k.flat([(x0, a), (x1, a), (x1, b), (x0, b)], cc, z)
        # the car lane beside the rails: down at both ends by a slope
        slab(T_IN, T_MID, -36, 36, -DEEP, CONCM, (tr, c))
        slab(T_MID, T_OUT, -HALL - 1, HALL + 1, -DEEP - .15, "#8C806B", (tr, c))
        for s in (-1, 1):
            a, b = sorted((y(T_IN), y(T_MID)))
            for k in (tr, c):
                k.face([(s * 36, a, -DEEP), (s * 48, a, 0), (s * 48, b, 0), (s * 36, b, -DEEP)], CONCM, (s * 42, y(16), -30))
                k.face([(s * 36, y(T_MID), -DEEP), (s * 48, y(T_MID), 0), (s * 48, y(T_MID), -DEEP - .15)], CREAM, (s * 42, y(T_IN), -1))
                k.face([(s * 48, y(T_MID), 0), (s * (HALL + 1), y(T_MID), 0), (s * (HALL + 1), y(T_MID), -DEEP - .15), (s * 48, y(T_MID), -DEEP - .15)], CREAM, (s * 50, y(T_IN), -1))
            slab(T_IN, T_MID, *sorted((s * 48, s * (HALL + 1))), 0, PAVE2, (tr, c))
            for i in range(6):
                q0 = 37 + i * 1.9
                h = lambda x: -DEEP + (x - 36) / 12 * DEEP + .02
                tr.face([(s * q0, y(14.6), h(q0)), (s * (q0 + .7), y(14.6), h(q0 + .7)), (s * (q0 + .7), y(18.4), h(q0 + .7)), (s * q0, y(18.4), h(q0))], YEL if i % 2 else CONC, (s * q0, y(16), -30))
        # walls of the trench, tiled in two tones
        for v, face_to in ((T_IN, 1), (T_OUT, -1)):
            for z0, z1, cc in ((-DEEP - .15, -1.1, CREAM), (-1.1, -.75, TEAL), (-.75, 0, CREAM)):
                tr.quad((-HALL - 1, y(v), z0), (HALL + 1, y(v), z0), (HALL + 1, y(v), z1), (-HALL - 1, y(v), z1), cc, (0, y(v) - t * face_to * 5, -1))
            c.quad((-HALL - 1, y(v), -DEEP - .15), (HALL + 1, y(v), -DEEP - .15), (HALL + 1, y(v), 0), (-HALL - 1, y(v), 0), CREAM, (0, y(v) - t * face_to * 5, -1))
        # rails and sleepers
        for i in range(98):
            tr.box(-HALL + .6 + i * 1.2, y(21.5), -DEEP - .15, .32, 2.7, .1, "#4B3524")
        for r in (-.75, .75):
            tr.box(0, y(21.5) + r, -DEEP - .05, 2 * HALL + 2, .12, .16, STEEL)
    # the concourses: a deck 4 m up over the tracks at both ends, its front an arcade
    for s in (-1, 1):
        d, ds = L["Look_Deck%s" % ("E" if s > 0 else "W")], L["Col_Concrete_Deck"]
        N = 28
        rim = [(s * (HALL + END * math.cos(math.radians(a))), SIDE * math.sin(math.radians(a))) for a in [-90 + 180 * i / N for i in range(N + 1)]]
        # floor in rings, two tones
        for r0, r1, cc in ((0, .22, (NAVY,)), (.22, .4, (CREAM2, TERRA)), (.4, .46, (NAVY,)), (.46, .8, (PAVE, PAVE2)), (.8, .86, (TEALD,)), (.86, 1, (PAVE2,))):
            for i in range(N):
                P = lambda p, r: (s * HALL + (p[0] - s * HALL) * r, p[1] * r)
                q = [P(rim[i], r0), P(rim[i], r1), P(rim[i + 1], r1), P(rim[i + 1], r0)]
                d.flat(q if r0 else [q[0], q[1], q[2]], cc[i % len(cc)], UP)
                ds.flat(q if r0 else [q[0], q[1], q[2]], PAVE, UP)
        # front wall: arches over the two tracks, blind arches between the stairs
        x = s * HALL
        solid = Both(d, ds)
        for y0, y1 in ((-38, -35.5), (-26.5, -24), (-19, -7), (7, 19), (24, 26.5), (35.5, 38)):
            solid.quad((x, y0, -DEEP), (x, y1, -DEEP), (x, y1, UP), (x, y0, UP), CREAM, (x + s * 9, 0, 0))
        for t in (-1, 1):
            solid.quad((x, t * 19, 2.3), (x, t * 24, 2.3), (x, t * 24, UP), (x, t * 19, UP), CREAM, (x + s * 9, 0, 0))
            # the tunnel mouth: dark, plugged for cars
            ds.quad((x, t * 19, -3), (x, t * 24, -3), (x, t * 24, 2.3), (x, t * 19, 2.3), BLK, (x + s * 9, 0, 0))
            X = x + s * 3.5
            for p, q in (((x, t * 19), (X, t * 19)), ((X, t * 19), (X, t * 24)), ((X, t * 24), (x, t * 24))):
                d.quad((p[0], p[1], -DEEP - .15), (q[0], q[1], -DEEP - .15), (q[0], q[1], 2.3), (p[0], p[1], 2.3), BLK, (p[0] + q[0] - (x + s * 1.7), p[1] + q[1] - t * 21.5, 0))
            d.quad((x, t * 19, 2.3), (x, t * 24, 2.3), (X, t * 24, 2.3), (X, t * 19, 2.3), BLK, (x, t * 21.5, 9))
            d.quad((X, t * 19, -DEEP - .15), (X, t * 24, -DEEP - .15), (X, t * 24, 2.3), (X, t * 19, 2.3), BLK, (X + s * 5, t * 21.5, 0))
            for v, w in ((18.7, .6), (23.7, .6)):
                d.box(x - s * .15, t * (v + .3), -DEEP, .5, w, 4.8, TERRA)
            d.box(x - s * .15, t * 21.5, 2.25, .5, 5.8, .65, TERRA)
            d.box(x - s * .22, t * 21.5, 2.95, .4, 2.4, .6, YEL)
        d.box(x, 0, UP - .5, .7, 76, .5, TERRA)
        # parapet between the stairs
        for y0, y1 in ((-38, -35.5), (-26.5, -7), (7, 26.5), (35.5, 38)):
            solid.box(x + s * .3, (y0 + y1) / 2, UP, .5, y1 - y0, .95, CREAM2)
            d.box(x + s * .3, (y0 + y1) / 2, UP + .95, .75, y1 - y0, .2, TEALD)
        # stairs drawn as broad flat steps on a slope a car takes
        for y0, w in ((0, 14), (-31, 9), (31, 9)):
            for k in (d, ds):
                a, b = y0 - w / 2, y0 + w / 2
                if k is ds:
                    k.face([(s * 39.5, a, -.02), (x, a, UP), (x, b, UP), (s * 39.5, b, -.02)], PAVE, (s * 48, y0, -30))
                else:
                    for i in range(18):
                        x0, x1 = 39.5 + 18.5 * i / 18, 39.5 + 18.5 * (i + 1) / 18
                        zz = lambda v: -.02 + (v - 39.5) / 18.5 * (UP + .02)
                        xm = x0 + (x1 - x0) * .24
                        k.face([(s * x0, a, zz(x0)), (s * xm, a, zz(xm)), (s * xm, b, zz(xm)), (s * x0, b, zz(x0))], TERRA if i % 6 else YEL, (s * x0, y0, -30))
                        k.face([(s * xm, a, zz(xm)), (s * x1, a, zz(x1)), (s * x1, b, zz(x1)), (s * xm, b, zz(xm))], PAVE if i % 2 else CREAM2, (s * x0, y0, -30))
                for e, sg in ((a, -1), (b, 1)):
                    k.face([(s * 39.5, e, -.02), (x, e, UP), (x, e, -.1)], CREAM, (s * 52, y0, 0))
                for e in (a + .18, b - .18):
                    k.solid([[(s * 41, e - .18, .2), (s * 41, e + .18, .2), (s * 41, e + .18, 1.25), (s * 41, e - .18, 1.25)],
                             [(x, e - .18, UP - .1), (x, e + .18, UP - .1), (x, e + .18, UP + .95), (x, e - .18, UP + .95)]], TEALD)
        # the round wall: piers and tall lit windows
        for i in range(N):
            p, q = rim[i], rim[i + 1]
            out = (p[0] * 1.6 - s * HALL * .6, p[1] * 1.6, 5)
            ds.quad((*p, 0), (*q, 0), (*q, 24), (*p, 24), CREAM, out)
            W = L["Look_WallE" if s > 0 else "Look_WallW"]
            mx, my = (p[0] + q[0]) / 2, (p[1] + q[1]) / 2
            lerp = lambda t, z: (p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t, z)
            W.quad(lerp(0, UP), lerp(1, UP), lerp(1, UP + 1.1), lerp(0, UP + 1.1), TERRA, out)
            glass = i % 7 != 3
            W.quad(lerp(0, UP + 1.1), lerp(.14, UP + 1.1), lerp(.14, SPRING), lerp(0, SPRING), CREAM, out)
            W.quad(lerp(.86, UP + 1.1), lerp(1, UP + 1.1), lerp(1, SPRING), lerp(.86, SPRING), CREAM, out)
            if glass:
                L["Glow_Windows"].quad(lerp(.14, UP + 1.1), lerp(.86, UP + 1.1), lerp(.86, SPRING - .5), lerp(.14, SPRING - .5), SKY, out)
                for tt in (.38, .62):
                    W.beam(lerp(tt, UP + 1.1), lerp(tt, SPRING - .5), .16, TEALD)
                W.beam(lerp(.14, UP + 3.1), lerp(.86, UP + 3.1), .16, TEALD)
                W.quad(lerp(.14, SPRING - .5), lerp(.86, SPRING - .5), lerp(.86, SPRING), lerp(.14, SPRING), TERRA, out)
            else:
                W.quad(lerp(.14, UP + 1.1), lerp(.86, UP + 1.1), lerp(.86, SPRING), lerp(.14, SPRING), TEAL, out)
        # what the round hall turns about
        k = L.solid("Look_DeckE" if s > 0 else "Look_DeckW")
        cx = s * 80
        k.cyl(cx, 0, UP - .05, 5.2, 5.0, 1.0, TERRA, 20)
        if s > 0:
            # a tank engine from the old days, on its plinth
            e = d
            with e.push(cx, 0, UP + .95, 90):
                e.box(0, 0, .75, 2.0, 7.6, .5, BLK)
                for yy in (-2.2, 0, 2.2):
                    for q in (-1, 1):
                        with e.push(q * .95, yy, 0):
                            e.wheel(0, 0, .62, .25, RED)
                with e.push(0, 3.3, 2.1, 0, 90):
                    e.cyl(0, 0, 0, .92, .92, 5.0, "#2E9E45", 14, top=BLK, bottom=True)
                    e.cyl(0, 0, .5, .96, .96, .2, YEL, 14)
                    e.cyl(0, 0, 3.4, .96, .96, .2, YEL, 14)
                e.box(0, -2.7, 1.2, 2.2, 2.2, 2.3, "#2E9E45")
                e.box(0, -2.7, 2.6, 2.26, 1.2, .6, GLASS)
                e.box(0, -2.7, 3.5, 2.6, 2.6, .22, BLK)
                e.cyl(0, 2.4, 2.9, .28, .4, 1.1, BLK, 10)
                e.cyl(0, .9, 2.9, .42, .2, .6, YEL, 10)
                e.box(0, 3.95, .5, 2.2, .25, .5, RED)
            L["Col_Concrete_Things"].box(cx, 0, UP + .9, 8, 3, 3.2, CREAM)
        else:
            e = L["Look_DeckW"]
            e.lathe([(2.2, UP + .9), (1.4, UP + 1.5), (.5, UP + 2.2), (.42, UP + 3.2), (2.9, UP + 3.6), (3.1, UP + 4.0), (2.7, UP + 4.0), (.4, UP + 3.7), (.3, UP + 5.4), (1.2, UP + 5.6), (.1, UP + 6.4)],
                    [PAVE2, PAVE2, CREAM, CREAM, CREAM2, YEL, SKY, CREAM, YEL, YEL], 16, x=cx)
            L["Col_Concrete_Things"].cyl(cx, 0, UP + .9, 2.4, 1.2, 4.5, CREAM, 10)
    # long side walls: niches with posters between piers
    n = 14
    for t in (-1, 1):
        W, y = L["Look_Sides%s" % ("N" if t > 0 else "S")], t * SIDE
        c.quad((-HALL - 1, y, -1), (HALL + 1, y, -1), (HALL + 1, y, 24), (-HALL - 1, y, 24), CREAM, (0, y * 2, 5))
        for i in range(n):
            x0, x1 = -HALL + 2 * HALL * i / n, -HALL + 2 * HALL * (i + 1) / n
            out = ((x0 + x1) / 2, y * 1.5, 5)
            W.quad((x0, y, 0), (x1, y, 0), (x1, y, 1.2), (x0, y, 1.2), TERRA, out)
            W.quad((x0, y, 1.2), (x1, y, 1.2), (x1, y, 5.4), (x0, y, 5.4), CREAM, out)
            W.quad((x0, y, 5.4), (x1, y, 5.4), (x1, y, 6.3), (x0, y, 6.3), TEAL, out)
            W.quad((x0, y, 6.3), (x1, y, 6.3), (x1, y, SPRING), (x0, y, SPRING), CREAM2, out)
            W.box(x0 if i else x0 + .3, y - t * .25, 0, .9, .6, SPRING, CREAM)
            W.box(x0 if i else x0 + .3, y - t * .32, 0, 1.2, .7, 1.2, TERRAD)
            xm = (x0 + x1) / 2
            if i % 3 != 2:
                W.box(xm, y - t * .12, 1.75, 5.0, .28, 3.1, TEALD)
                W.box(xm, y - t * .22, 1.95, 4.6, .2, 2.7, (YEL, TEAL, RED, CREAM, ORANGE)[i % 5])
                W.box(xm - .9, y - t * .3, 2.3, 1.7, .16, 2.0, (NAVY, CREAM, NAVY)[i % 3])
                W.box(xm + 1.1, y - t * .3, 2.6, 1.3, .16, .5, (WHITE, NAVY, YEL)[i % 3])
            else:
                L["Glow_Windows"].quad((xm - 1.6, y - t * .03, 6.7), (xm + 1.6, y - t * .03, 6.7), (xm + 1.6, y - t * .03, 8.5), (xm - 1.6, y - t * .03, 8.5), LAMP, out)
                # a way out, its shutter down
                W.box(xm, y - t * .12, 0, 4.6, .3, 4.6, TEALD)
                for q in range(6):
                    W.box(xm, y - t * .26, .15 + q * .68, 3.9, .2, .56, STEEL)
    # the vault: panels between ribs, open to the sky in the middle; quarter domes over the round ends
    prof = [(SIDE * math.cos(math.radians(b)), SPRING + RISE * math.sin(math.radians(b))) for b in (0, 9, 18, 28, 38, 48, 58, 68, 78)]
    V = L["Look_Vault"]
    up = lambda p, g: (p[0] * (1 + g / SIDE), p[1] + g * .8)
    for t in (-1, 1):
        for i in range(n):
            x0, x1 = -HALL + 2 * HALL * i / n, -HALL + 2 * HALL * (i + 1) / n
            for b in range(8):
                p, q = prof[b], prof[b + 1]
                V.quad((x0, t * p[0], p[1]), (x1, t * p[0], p[1]), (x1, t * q[0], q[1]), (x0, t * q[0], q[1]), CREAM2 if b % 2 else CREAM, ((x0 + x1) / 2, t * p[0] * 1.4, p[1] + 9))
                # a sunk panel's frame reads from below as a darker field
                if b in (1, 3, 5):
                    mx = .16
                    P = lambda u, v: (x0 + (x1 - x0) * u, t * (p[0] + (q[0] - p[0]) * v) * .996, p[1] + (q[1] - p[1]) * v - .05)
                    V.quad(P(mx, .16), P(1 - mx, .16), P(1 - mx, .84), P(mx, .84), SAND, ((x0 + x1) / 2, t * p[0] * 1.4, p[1] + 9))
        # the outside, so the vault throws its shade
        for b in range(8):
            p, q = up(prof[b], .5), up(prof[b + 1], .5)
            V.quad((-HALL, t * p[0], p[1]), (HALL, t * p[0], p[1]), (HALL, t * q[0], q[1]), (-HALL, t * q[0], q[1]), TEALD, (0, 0, -40))
        V.box(0, t * (prof[-1][0] + .1), prof[-1][1] - .5, 2 * HALL, .5, .7, TERRA, bottom=True)
    # glazing bars down the skylight
    for y in (-4.2, 0, 4.2):
        V.box(0, y, SPRING + RISE * math.sqrt(1 - (y / SIDE) ** 2) - .2, 2 * HALL, .28, .3, TEALD, bottom=True)

    def rib(k, pts, w, cc):
        for a, b in zip(pts, pts[1:]):
            k.beam(a, b, w, cc, .75)
    full = [(SIDE * math.cos(math.radians(b)), SPRING + RISE * math.sin(math.radians(b)) - .1) for b in range(0, 181, 12)]
    for i in range(n + 1):
        x = -HALL + 2 * HALL * i / n
        rib(V, [(x, p[0], p[1]) for p in full], .75, TERRA if i % 2 == 0 else CREAM)
    N = 28
    for s in (-1, 1):
        for i in range(N):
            a0, a1 = math.radians(-90 + 180 * i / N), math.radians(-90 + 180 * (i + 1) / N)
            P = lambda a, p, g=0: (s * (HALL + (END + g) * p[0] / SIDE * math.cos(a)), p[0] * math.sin(a) * (1 + g / SIDE), p[1] + g * .8)
            for b in range(8):
                p, q = prof[b], prof[b + 1]
                lit = b >= 6
                o = (s * HALL * 1.0 + s * END * 2 * math.cos((a0 + a1) / 2), 80 * math.sin((a0 + a1) / 2), 40)
                if not lit:
                    V.quad(P(a0, p), P(a1, p), P(a1, q), P(a0, q), (CREAM2 if (b + i // 2) % 2 else CREAM), o)
                    V.quad(P(a0, p, .5), P(a1, p, .5), P(a1, q, .5), P(a0, q, .5), TEALD, (s * HALL, 0, 0))
            if i % 4 == 0 and i:
                rib(V, [P(a0, p) for p in prof[:7]], .6, TERRA)
    # lamp posts down the island and the platforms, a clock house in the middle
    k = L.solid("Look_Things")
    g, lk = L["Glow_Lamps"], L["Look_Things"]
    for x in (-34, -13, 13, 34):
        for y in (-11.4, 11.4, -35.6, 35.6):
            k.cyl(x, y, 0, .22, .16, 4.6, TEALD, 8)
            lk.cyl(x, y, 0, .42, .3, .8, TEALD, 8)
            lk.beam((x - .9, y, 4.5), (x + .9, y, 4.5), .16, TEALD)
            for q in (-.9, .9):
                g.lathe([(.12, 4.5), (.36, 4.75), (.36, 5.05), (.1, 5.3)], [LAMP], 8, x=x + q, y=y)
    k.cyl(0, 0, 0, 3.4, 3.3, 1.1, TERRA, 12)
    k.cyl(0, 0, 1.1, 3.1, 3.1, 2.3, CREAM, 12)
    for i in range(12):
        a = i * 30 + 15
        with lk.at(3.0, a):
            lk.box(0, 0, 1.35, 1.15, .16, 1.6, GLASS)
    lk.cyl(0, 0, 3.4, 4.1, 3.9, .35, TEALD, 12, bottom=True)
    lk.cyl(0, 0, 3.75, 3.6, .9, 1.3, TERRA, 12)
    lk.box(0, 0, 4.9, 1.5, 1.5, 1.2, CREAM)
    lk.box(0, 0, 6.1, 2.3, 2.3, 2.3, TEALD, bottom=True)
    lk.pyramid(0, 0, 8.4, 2.7, 1.3, TERRA)
    for a in range(0, 360, 90):
        with g.at(1.16, a, 7.25):
            g.face([(.92 * math.cos(math.radians(q)), .02, .92 * math.sin(math.radians(q))) for q in range(0, 360, 30)], LAMP, (0, -5, 0))
        with lk.at(1.2, a, 7.25):
            lk.box(0, 0, -.05, .12, .06, .75, BLK)
            lk.box(.28, 0, -.06, .62, .06, .12, BLK)
    # one closed ceiling over it all
    c.quad((-110, -40, 23.5), (110, -40, 23.5), (110, 40, 23.5), (-110, 40, 23.5), CREAM, (0, 0, 60))


ALL = {"Factory": factory, "Scrapyard": scrapyard, "Quarry": quarry, "Metro": metro}


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    A.new_scene()
    for name, build in ALL.items():
        if argv and name not in argv:
            continue
        land = Land(name)
        build(land)
        land.export()
    new = A.finish(OUT_BLEND)
    if new:
        raise RuntimeError("palette changed: %s" % new)


if __name__ == "__main__":
    main()
