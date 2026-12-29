"""The match's end: the podium on its island in the sky, the laurel behind the champion and the cup.

  blender -b --factory-startup -P podium.py [-- --shots <folder>]   -> Assets/_Game/Art/Podium/Podium.fbx

Metres, z up; seen from the front one looks along +y, x to the right. The steps' places and heights are PodiumStage.Steps: cars stand on them.
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector as V, Matrix as M

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "Podium", "Podium.fbx")
FONT = os.path.join(ROOT, "Assets", "_Game", "UI", "Fonts", "SairaStencilOne-Regular.ttf")
sys.path.append(os.path.join(ROOT, "ArtSource", "_lib"))
import shape_kit
from shape_kit import Part, arc, bend
shape_kit.setup("PD_", {
    "Asphalt": ((.045, .055, .07), 0, .8), "Floor": ((.62, .57, .47), 0, .6), "White": ((.80, .78, .72), 0, .5), "Red": ((.55, .03, .025), 0, .45),
    "Navy": ((.012, .022, .055), 0, .45), "Dark": ((.02, .022, .026), 0, .55), "Steel": ((.42, .44, .47), 1, .38), "Winner": ((.05, .3, .8), 0, .5),
    "Gold": ((.90, .52, .09), 1, .22), "GoldDeep": ((.42, .22, .03), 1, .4), "Silver": ((.68, .71, .76), 1, .28), "Bronze": ((.60, .26, .10), 1, .32),
    "Leaf": ((.80, .50, .09), .8, .35), "Glow": ((1, .95, .8), 0, .5), "WinnerGlow": ((.1, .45, 1), 0, .5)}, ("Glow", "WinnerGlow"))

FLOOR = .3
STEPS = ((0, 2.4, "Gold", "1"), (-4.8, 1.6, "Silver", "2"), (4.8, 1.0, "Bronze", "3"))
HALO = (0, 8.9, 8.4)


def ring(part, r0, r1, z0, z1, paint, sides=96, arcs=None, edge=0):
    """a flat band on the ground, its upper edges cut by `edge`"""
    part.lathe([(r0, z0), (r0, z1 - edge), (r0 + edge, z1), (r1 - edge, z1), (r1, z1 - edge), (r1, z0), (r0, z0)] if edge else
               [(r0, z0), (r0, z1), (r1, z1), (r1, z0), (r0, z0)], paint, sides, axis="z", angle=30, arcs=arcs)


def every(n, k, of=2): return [(i * 360 / n, (i + 1) * 360 / n) for i in range(n) if i % of == k]


def rounded(x0, x1, z0, z1, r, top_only=False):
    n = 5
    top = arc(x1 - r, z1 - r, r, 0, 90, n) + arc(x0 + r, z1 - r, r, 90, 180, n)
    return top + ([(x0, z0), (x1, z0)] if top_only else arc(x0 + r, z0 + r, r, 180, 270, n) + arc(x1 - r, z0 + r, r, 270, 360, n))


def number(part, word, at, height, depth, paint):
    """raised figures, upright, facing the front"""
    c = bpy.data.curves.new("n", "FONT"); c.font = bpy.data.fonts.load(FONT, check_existing=True); c.body = word; c.align_x = "CENTER"; c.resolution_u = 4
    o = bpy.data.objects.new("n", c); bpy.context.collection.objects.link(o); bpy.context.view_layer.update()
    flat = bpy.data.meshes.new_from_object(o); bpy.data.objects.remove(o)
    lo, hi = min(v.co.y for v in flat.vertices), max(v.co.y for v in flat.vertices)
    mid = (min(v.co.x for v in flat.vertices) + max(v.co.x for v in flat.vertices)) / 2; k = height / (hi - lo)
    bm = bmesh.new(); bm.from_mesh(flat); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    for v in bm.verts: v.co = V((at[0] + (v.co.x - mid) * k, at[1], at[2] + (v.co.y - (lo + hi) / 2) * k))
    out = bmesh.ops.extrude_face_region(bm, geom=bm.faces[:])
    for v in (g for g in out["geom"] if isinstance(g, bmesh.types.BMVert)): v.co.y -= depth
    part.take(bm, paint, .015, 1, 30)


# ---- the island: an asphalt round with a chequered ring and a kerbed wall at its edge, tapering away underneath
s = Part("Set")
s.lathe([(0, 0), (43.0, 0), (43.0, -.5), (0, -.5)], "Asphalt", 96, axis="z")
s.lathe([(42.8, -.05), (44.4, -.05), (44.4, -1.2), (38, -3.4), (20, -5.2), (0, -5.8)], "Navy", 72, axis="z", angle=30)
ring(s, 41.4, 41.8, -.01, .014, "White")
for row in range(2): ring(s, 17.4 + row * .9, 18.3 + row * .9, -.01, .014, "White", 144, every(72, row))
wall = [(43.0, -.1), (43.0, .25), (43.25, .45), (43.35, .95), (43.45, 1.02), (43.85, 1.02), (43.95, .95), (44.05, .45), (44.3, .25), (44.3, -.1), (43.0, -.1)]
for k, paint in enumerate(("Red", "White")): s.lathe(wall, paint, 144, axis="z", angle=30, arcs=every(72, k))

# ---- the stage: kerbed edge, a lit groove under it, the winner's ring and carpet
s.lathe([(0, FLOOR), (13.62, FLOOR), (13.62, 0), (0, 0)], "Floor", 96, axis="z")
kerb = [(13.6, .1), (13.6, FLOOR), (13.85, FLOOR + .055), (14.1, FLOOR + .07), (14.35, FLOOR + .055), (14.6, FLOOR), (14.66, FLOOR - .05), (14.66, .19), (14.5, .19), (13.6, .1)]
for k, paint in enumerate(("Red", "White")): s.lathe(kerb, paint, 120, axis="z", angle=40, arcs=every(60, k))
ring(s, 13.7, 14.56, .06, .2, "WinnerGlow", 120)
ring(s, 13.7, 14.75, -.02, .07, "Steel", 120, edge=.02)
ring(s, 8.0, 8.9, FLOOR - .02, FLOOR + .02, "Winner", 96)
for r in (7.78, 9.0, 12.9): ring(s, r, r + .1, FLOOR - .02, FLOOR + .016, "GoldDeep" if r < 10 else "Dark", 96)
for i in range(24):  # the floor's plates meet in lines from the ring to the kerb
    a = math.radians(i * 15 + 7.5); d = V((math.sin(a), math.cos(a), 0)); s.beam(d * 9.1 + V((0, 0, FLOOR)), d * 12.9 + V((0, 0, FLOOR)), .02, .06, "Dark", 0, up=(0, 0, 1))
s.box((-1.75, -13.5, FLOOR - .01), (1.75, -2.4, FLOOR + .035), "Winner", .012)
for x in (-1.62, 1.62): s.box((x - .05, -13.5, FLOOR), (x + .05, -2.4, FLOOR + .045), "Gold", 0)

# ---- the steps: one podium of three blocks, a plate of the medal's metal on each with its number raised on it
for x, h, metal, word in STEPS:
    top = FLOOR + h
    s.box((x - 2.36, -2.36, FLOOR - .02), (x + 2.36, 2.36, FLOOR + .16), "Steel", .03)
    s.box((x - 2.28, -2.28, FLOOR), (x + 2.28, 2.28, top - .14), "Navy", .07)
    s.box((x - 2.31, -2.31, top - .235), (x + 2.31, 2.31, top - .165), "Glow", 0)
    s.box((x - 2.38, -2.38, top - .17), (x + 2.38, 2.38, top), metal, .045)
    s.box((x - 2.16, -2.16, top - .02), (x + 2.16, 2.16, top + .008), "Dark", .004)
    z0, z1 = FLOOR + .24, top - .32
    s.plate(rounded(x - 1.95, x + 1.95, z0, z1, .09), -2.36, -2.25, "Steel", .02)
    s.plate(rounded(x - 1.86, x + 1.86, z0 + .08, z1 - .08, .06), -2.385, -2.3, metal, .012)
    high = min((z1 - z0) * .74, 1.15); number(s, word, (x, -2.38, (z0 + z1) / 2), high, .07, "Navy")
    for sx in (-1, 1):
        for z in (z0 + .16, z1 - .16): s.bolt((x + sx * 1.74, -2.385, z), .045, "Steel", .05)

# ---- behind: cloth banners hung between steel posts, tallest in the middle, a chequered hem on each, tyres stacked at their feet
def cloth(k, x0, x1, z0, z1, paint, lift=0.0, cols=14, rows=16):
    """a hanging sheet, its folds deeper towards the bottom; k makes each hang its own way"""
    bm = bmesh.new(); grid = []
    for j in range(rows + 1):
        v = j / rows; line = []
        for i in range(cols + 1):
            u = i / cols; full = (x0 + (x1 - x0) * u + 1.3) / 2.6; down = (TOP - (z1 + (z0 - z1) * v)) / 8
            fold = (.035 + .10 * down) * math.sin(full * 9.5 + k * 1.7 + down * 1.4) + .05 * down * math.sin(full * 21 + k)
            sag = -.10 * math.sin(math.pi * ((full * 3) % 1)) * max(0, 1 - down * 5)
            line.append(bm.verts.new((x0 + (x1 - x0) * u, fold - lift, z1 + (z0 - z1) * v + sag)))
        grid.append(line)
    for p, q in zip(grid, grid[1:]):
        for i in range(cols): bm.faces.new((p[i], q[i], q[i + 1], p[i + 1]))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.02)
    return PANEL.take(bm, paint, angle=60)


tall = (6.5, 8, 9.5, 11, 9.5, 8, 6.5)
for k, h in enumerate(tall):
    PANEL = Part("Panel%d" % k); TOP = h
    cloth(k, -1.28, 1.28, 1.5, h, ("Navy", "Winner", "White", "Winner", "White", "Winner", "Navy")[k])
    for r in range(3):  # the hem, sewn on: three rows of squares
        for c in range(8): cloth(k, -1.28 + c * .32, -1.28 + (c + 1) * .32, 1.62 + r * .32, 1.94 + r * .32, "White" if (r + c) % 2 else "Dark", .03, 2, 2)
    cloth(k, -1.28, 1.28, h - .95, h - .75, "Gold", .03, 14, 2)
    PANEL.tube([(-1.5, 0, h + .06), (1.5, 0, h + .06)], .075, "Steel", 10)
    PANEL.tube([(-1.32, 0, 1.46), (1.32, 0, 1.46)], .06, "Steel", 8)
    for i in range(5): PANEL.lathe([(.07, -.05), (.115, -.05), (.115, .05), (.07, .05), (.07, -.05)], "Gold", 10, (-1.2 + i * .6, 0, h + .06), "x")
    o = PANEL.done(); o.data.transform(M.Rotation(math.radians(-(k - 3) * 15), 4, "Z") @ M.Translation((0, 11.8, FLOOR))); s.obs.append(o)
for k in range(8):
    a = math.radians((k - 3.5) * 15); c = V((math.sin(a) * 11.9, math.cos(a) * 11.9, FLOOR)); h = max(tall[max(k - 1, 0)], tall[min(k, 6)]) + .7
    s.tube([c, c + V((0, 0, h))], .15, "Steel", 12)
    s.lathe([(0, 0), (.42, 0), (.42, .08), (.2, .12), (.18, .5), (0, .5)], "Navy", 14, c, "z")
    s.lathe([(0, h - .02), (.2, h - .02), (.22, h + .06), (.19, h + .2), (.10, h + .3), (0, h + .33)], "Gold", 14, c, "z")
for i in range(27):
    a = math.radians((i - 13) * 4.0); c = V((math.sin(a) * 11.1, math.cos(a) * 11.1, FLOOR))
    for j in range(3 if i % 9 in (3, 4, 5) else 2):
        z = j * .27; at = c + V((.03 * math.sin(i * 5 + j * 2), .03 * math.cos(i * 3 + j), 0))
        s.lathe([(.18, z), (.32, z), (.38, z + .06), (.38, z + .21), (.32, z + .27), (.18, z + .27), (.18, z)], ("Red", "White")[i // 3 % 2] if j != 1 else "Dark", 14, at, "z", 50)
for sx in (-1, 1): s.beam((sx * 1.55, 9.1, HALO[2] - 2.2), (sx * 1.55, 11.9, HALO[2] - 2.2), .22, .22, "Steel", .04)

# ---- lighting towers either side and the confetti cannons
def tower(sx):
    c = V((sx * 16.4, 2.6, 0)); half = .42; H = 12.6
    s.box((c.x - .95, c.y - .95, -.02), (c.x + .95, c.y + .95, .4), "Navy", .08)
    legs = [V((a * half, b * half, 0)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    for l in legs: s.tube([c + l + V((0, 0, .35)), c + l + V((0, 0, H))], .085, "Steel", 8)
    n = 9
    for i in range(n):
        z0, z1 = .5 + i * (H - .6) / n, .5 + (i + 1) * (H - .6) / n
        for f in range(4):
            p, q = legs[f], legs[(f + 1) % 4]
            if i % 2: p, q = q, p
            s.tube([c + p + V((0, 0, z0)), c + q + V((0, 0, z1))], .045, "Steel", 5)
    face = (V((0, 0, 2.5)) - (c + V((0, 0, H)))).normalized(); side = V((0, 0, 1)).cross(face).normalized(); up = face.cross(side)
    turn = M((side, up, face)).transposed().to_4x4(); turn.translation = c + V((0, 0, H + .5)) + face * .5
    s.box((-1.75, -1.15, -.32), (1.75, 1.15, 0), "Navy", .06, turn)
    for i in range(3):
        for j in range(2):
            at = turn @ V(((i - 1) * 1.1, (j - .5) * 1.08, 0)); q = Part("L")
            q.lathe([(0, -.05), (.47, -.05), (.50, .2), (.43, .2), (.40, .06), (0, .06)], "Steel", 20, axis="z"); q.lathe([(0, .05), (.39, .05), (.36, .12), (0, .15)], "Glow", 20, axis="z")
            o = q.done(); m = turn.copy(); m.translation = at; o.data.transform(m); s.obs.append(o)
for sx in (-1, 1):
    tower(sx)
    foot = V((sx * 8.5, 3.6, FLOOR)); aim = V((-sx * .3, 0, 1)).normalized()
    s.box((foot.x - .55, foot.y - .5, FLOOR - .02), (foot.x + .55, foot.y + .5, FLOOR + .3), "Navy", .05)
    q = Part("C"); q.lathe([(0, 0), (.30, 0), (.34, .08), (.30, .2), (.27, 1.0), (.33, 1.06), (.33, 1.2), (.24, 1.2), (.22, .5), (0, .5)], "Steel", 24, axis="z")
    q.lathe([(.285, .42), (.305, .42), (.30, .72), (.28, .72), (.285, .42)], "Red", 24, axis="z")
    o = q.done(); o.data.transform(M.Translation(foot + V((0, 0, .2))) @ V((0, 0, 1)).rotation_difference(aim).to_matrix().to_4x4()); s.obs.append(o)
s.done()

# ---- behind the champion: a lit disc in the winner's colour inside a golden laurel (it jumps as the champion lands)
h = Part("Halo", HALO)
h.lathe([(0, 0), (3.05, 0), (3.05, .3), (0, .3)], "Winner", 72, HALO)
P = lambda a, r: (HALO[0] + math.sin(a) * r, HALO[2] + math.cos(a) * r)
for i in range(16):  # rays out of the star
    a = i * math.pi / 8; h.plate([P(a - .03, 1.1), P(a + .03, 1.1), P(a + .105, 2.66), P(a - .105, 2.66)], HALO[1] - .05, HALO[1] + .05, "WinnerGlow", 0)
bm = bmesh.new(); tip = bm.verts.new((HALO[0], HALO[1] - .5, HALO[2])); rim = []
for i in range(10):
    x, z = P(i * math.pi / 5, 1.75 if i % 2 == 0 else .74); rim.append((bm.verts.new((x, HALO[1] - .16, z)), bm.verts.new((x, HALO[1] + .02, z))))
for p, q in zip(rim, rim[1:] + rim[:1]): bm.faces.new((tip, p[0], q[0])); bm.faces.new((p[0], p[1], q[1], q[0]))
bm.faces.new([p[1] for p in rim]); h.take(bm, "Gold", angle=10)
h.lathe([(3.0, -.12), (3.1, -.2), (3.32, -.2), (3.42, -.1), (3.42, .35), (3.0, .35), (3.0, -.12)], "White", 72, HALO)
h.lathe([(2.72, -.06), (2.84, -.06), (2.84, .02), (2.72, .02), (2.72, -.06)], "White", 72, HALO)


def leaf(root, way, out, length, wide):
    """a folded leaf from its root, pointed, thick enough to catch the light"""
    way, out = V(way).normalized(), V(out).normalized(); side = way.cross(out).normalized(); bm = bmesh.new(); rows = []
    for t, w, lift in ((0, .12, 0), (.22, .75, .08), (.5, 1, .13), (.78, .62, .10), (1, .02, 0)):
        c = V(root) + way * t * length + out * lift * length
        rows.append([bm.verts.new(c + side * w * wide - out * .035), bm.verts.new(c + out * .10 * length * w), bm.verts.new(c - side * w * wide - out * .035), bm.verts.new(c - out * .10)])
    for p, q in zip(rows, rows[1:]):
        for k in range(4): bm.faces.new((p[k], p[(k + 1) % 4], q[(k + 1) % 4], q[k]))
    bm.faces.new(rows[0]); bm.faces.new(rows[-1][::-1]); h.take(bm, "Leaf", angle=25)


R = 3.95
for sx in (-1, 1):
    at = lambda a, r=R, y=-.12: V((HALO[0] + sx * math.sin(a) * r, HALO[1] + y, HALO[2] - math.cos(a) * r))
    h.tube([at(math.radians(d)) for d in range(4, 158, 7)], .085, "GoldDeep", 8)
    n = 12
    for i in range(n):
        a = math.radians(14 + i * 12); along = (at(a + .05) - at(a)).normalized(); out = (at(a) - V(HALO)); out.y = 0; out.normalize(); size = 1.28 - .035 * i
        leaf(at(a), along * .80 + out * .60, (0, -1, 0), size, .24)
        leaf(at(a + .07), along * .86 - out * .50, (0, -1, 0), size * .86, .21)
        if i % 3 == 1: h.lathe([(0, -.17), (.09, -.13), (.13, 0), (.09, .1), (0, .1)], "Gold", 12, at(a + .1, R + .28, -.2))
    leaf(at(math.radians(157)), at(math.radians(170)) - at(math.radians(157)), (0, -1, 0), .95, .2)
    h.plate([(sx * .1, HALO[2] - R + .2), (sx * .95, HALO[2] - R - .95), (sx * .62, HALO[2] - R - .92), (sx * .42, HALO[2] - R - 1.2), (-sx * .12, HALO[2] - R - .1)][::sx], HALO[1] - .30 - .02 * sx, HALO[1] - .2, "Red", .02)
h.box((-.34, HALO[1] - .42, HALO[2] - R - .26), (.34, HALO[1] - .05, HALO[2] - R + .26), "Red", .08)
h.done()

# ---- the cup, its foot at the origin
t = Part("Trophy")
t.plate([(x, z) for x, z in ((-.46, 0), (.46, 0), (.40, .34), (-.40, .34))], -.42, .42, "Navy", .03)
t.box((-.50, -.46, 0), (.50, .46, .07), "GoldDeep", .02)
t.plate(rounded(-.24, .24, .11, .27, .03), -.455, -.38, "Gold", .01)
t.lathe([(0, .34), (.34, .34), (.35, .38), (.31, .42), (.21, .46), (.12, .54), (.085, .64), (.10, .68), (.165, .70), (.175, .735), (.165, .77), (.10, .79), (.09, .82),
         (.15, .87), (.28, .95), (.40, 1.08), (.47, 1.25), (.50, 1.45), (.515, 1.66), (.56, 1.76), (.575, 1.80), (.56, 1.835), (.53, 1.83), (.50, 1.76), (0, 1.70)], "Gold", 48, axis="z", angle=40)
t.lathe([(0, 1.69), (.505, 1.755), (.49, 1.775), (0, 1.715)], "GoldDeep", 48, axis="z")
t.lathe([(.468, 1.245), (.492, 1.24), (.52, 1.45), (.497, 1.455), (.468, 1.245)], "Winner", 48, axis="z")
for z, r in ((1.225, .478), (1.475, .515)): t.lathe([(r - .03, z - .02), (r + .012, z - .018), (r + .022, z), (r + .012, z + .018), (r - .03, z + .02), (r - .03, z - .02)], "Gold", 48, axis="z")
bowl = ((.16, .872), (.285, .945), (.40, 1.07), (.462, 1.2))
for i in range(16):  # flutes up the lower bowl
    a = i * math.pi / 8 + .2; t.tube([(math.sin(a) * (r + .004), math.cos(a) * (r + .004), z) for r, z in bowl], .026, "Gold", 6)
for sx in (-1, 1):
    ctrl = [V(p) for p in ((.50, 0, 1.62), (.72, 0, 1.76), (.98, 0, 1.62), (.88, 0, 1.32), (.72, 0, 1.17), (.56, 0, 1.08), (.40, 0, 1.10))]; pts = []
    for i in range(len(ctrl) - 1):  # a smooth line through them
        p0, p1, p2, p3 = ctrl[max(i - 1, 0)], ctrl[i], ctrl[i + 1], ctrl[min(i + 2, len(ctrl) - 1)]
        for u in (0, .25, .5, .75): pts.append(.5 * (2 * p1 + (p2 - p0) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (3 * p1 - p0 - 3 * p2 + p3) * u ** 3))
    pts.append(ctrl[-1]); t.tube([(sx * p.x, p.y, p.z) for p in pts], .05, "Gold", 10)
    t.lathe([(0, -.07), (.05, -.05), (.07, 0), (.05, .05), (0, .07)], "Gold", 12, (sx * .97, 0, 1.70), "z")
star = [((.13 if i % 2 == 0 else .055) * math.sin(i * math.pi / 5), 1.35 + (.13 if i % 2 == 0 else .055) * math.cos(i * math.pi / 5)) for i in range(10)]
t.plate(star, -.555, -.49, "Gold", .008)
t.done()

names = ["Set", "Halo", "Trophy"]
for n in names:
    o = bpy.data.objects[n]; o.data.calc_loop_triangles(); print("PD", n, len(o.data.loop_triangles), len(o.data.materials))
os.makedirs(os.path.dirname(OUT), exist_ok=True)
shape_kit.export(names, OUT)

if "--shots" in sys.argv:
    folder = sys.argv[sys.argv.index("--shots") + 1]; sc = bpy.context.scene; sc.render.engine = "BLENDER_EEVEE"; sc.view_settings.view_transform = "Standard"
    bpy.data.objects["Halo"].location = HALO
    bpy.data.objects["Trophy"].location = (0, 0, FLOOR + 2.4 + 2)
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.25, .42, .75, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .7
    sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.energy = 3; sun.rotation_euler = (math.radians(48), 0, math.radians(-32)); sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; sc.render.resolution_x, sc.render.resolution_y = 1280, 720; cam.data.clip_end = 500
    for name, eye, look, fov in (("p_wide", (0, -20, 8.1), (3.8, 0, 3.1), 66), ("p_far", (-14, -31, 17), (0, 0, 3), 72), ("p_champion", (-5, -9.5, 6.3), (0, 0, 5.1), 66), ("p_cup", (-1, -4.2, 5.9), (0, 0, 5.6), 34)):
        cam.location = eye; cam.rotation_euler = (V(look) - V(eye)).to_track_quat("-Z", "Y").to_euler(); cam.data.angle = math.radians(fov); sc.render.filepath = os.path.join(folder, name + ".png"); bpy.ops.render.render(write_still=True)
