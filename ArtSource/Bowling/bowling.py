"""Car bowling's alley -> Assets/_Game/Art/Bowling/Bowling.fbx.

  blender -b --factory-startup -P bowling.py

Measures are BowlingMode's: 12 m a lane, the origin on the middle of its foul line, the pins down +y. The mode lays a set of pieces
for every lane and keeps its own plain boxes as colliders, so tops lie at the same heights as theirs.
"""
import sys, os, math, random, bpy, bmesh
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "..", "_lib"))
import shape_kit as kit
from shape_kit import Part, V, M, arc

OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "Bowling", "Bowling.fbx"))
kit.setup("BW_", {
    "Wood1": ((.72, .42, .17), 0, .3), "Wood2": ((.66, .36, .13), 0, .3), "Wood3": ((.78, .48, .22), 0, .3),
    "Pale1": ((.82, .57, .3), 0, .35), "Pale2": ((.76, .5, .24), 0, .35), "Walnut": ((.13, .05, .02), 0, .4),
    "Steel": ((.45, .47, .5), .7, .35), "Dark": ((.02, .022, .03), 0, .8), "Navy": ((.02, .05, .16), 0, .5), "Red": ((.62, .03, .03), 0, .45),
    "Cream": ((.86, .8, .66), 0, .5), "White": ((.88, .87, .82), 0, .25), "Yellow": ((.9, .55, .03), 0, .5), "Bulb": ((1, .8, .45), 0, .4),
    "Ball1": ((.02, .1, .55), 0, .1), "Ball2": ((.6, .04, .1), 0, .1), "Ball3": ((.03, .35, .2), 0, .1)}, ("Bulb",))
HALF, GUT, DEEP, PITCH, END, START, PIT = 3.25, 2.2, .7, 12, 46, -50, 58
WALL = PITCH / 2 - HALF - GUT   # half a divider: .55


def along(p, prof, y0, y1, paint, angle=30, ends=True):
    """an outline in x, z drawn down the lane"""
    bm = bmesh.new(); a = [bm.verts.new((x, y0, z)) for x, z in prof]; b = [bm.verts.new((x, y1, z)) for x, z in prof]; n = len(prof)
    for k in range(n): bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    if ends: bm.faces.new(a); bm.faces.new(b[::-1])
    return p.take(bm, paint, angle=angle)


def flats(p, shapes, z, paint):
    """inlays: outlines in x, y lying at z, facing up"""
    bm = bmesh.new()
    for pts in shapes:
        bm.faces.new([bm.verts.new((x, y, z)) for x, y in pts])
    ob = p.take(bm, paint); bm = bmesh.new(); bm.from_mesh(ob.data)
    down = [f for f in bm.faces if f.normal.z < 0]
    if down: bmesh.ops.reverse_faces(bm, faces=down)
    bm.to_mesh(ob.data); bm.free(); return ob


def disc(x, y, r, n=12): return [(x + r * math.cos(2 * math.pi * k / n), y + r * math.sin(2 * math.pi * k / n)) for k in range(n)]


def boards(p, x0, x1, y0, y1, n, paints, seed, length):
    """a floor of boards, their ends staggered, a dark seam round each"""
    rnd = random.Random(seed); w = (x1 - x0) / n; by = {k: [] for k in paints}; gap = .014
    along(p, [(x0, -.05), (x0, -.02), (x1, -.02), (x1, -.05)], y0, y1, "Walnut", ends=False)  # brown seams: black ones shimmer from afar
    for i in range(n):
        y, last = y0, None
        while y < y1 - .01:
            to = y + length * (rnd.uniform(.3, 1) if y == y0 else rnd.uniform(.85, 1.15))
            if y1 - to < length * .3: to = y1
            paint = rnd.choice([k for k in paints if k != last]); last = paint
            by[paint].append((x0 + i * w + gap, x0 + (i + 1) * w - gap, y + gap, to - gap)); y = to
    for paint, rects in by.items():
        bm = bmesh.new()
        for a, b, c, d in rects:
            t = [bm.verts.new(q) for q in ((a, c, 0), (b, c, 0), (b, d, 0), (a, d, 0))]; u = [bm.verts.new((v.co.x, v.co.y, -.03)) for v in t]
            bm.faces.new(t)
            for k in range(4): bm.faces.new((t[k], u[k], u[(k + 1) % 4], t[(k + 1) % 4]))
        ob = p.take(bm, paint, angle=20); bm = bmesh.new(); bm.from_mesh(ob.data); bm.faces.ensure_lookup_table()
        for i in range(0, len(bm.faces), 5):  # open below, so the outside was guessed: a board's top faces up
            if bm.faces[i].normal.z < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces[i:i + 5])
        bm.to_mesh(ob.data); bm.free()


def lane():
    p = Part("Lane")
    boards(p, -HALF + .06, HALF - .06, .26, END, 13, ("Wood1", "Wood2", "Wood3"), 4, 7)
    # the arrows, darts of walnut let into the boards; a spot under every pin
    darts = [[(x, y + .75), (x + s * .17, y - .5), (x, y - .3)] for x, y in ((j * .9, 14 + (3 - abs(j)) * 1.1) for j in range(-3, 4)) for s in (-1, 1)]
    flats(p, [disc(x * .5, 8.5, .1, 8) for x in (-5, -4, -3, 3, 4, 5)] + [disc((k - r * .5) * 1.75, 37 + r * 1.75, .3) for r in range(4) for k in range(r + 1)] + darts, .008, "Walnut")
    for s in (-1, 1):
        # the lane's steel edge, then the gutter: a trough with round corners
        along(p, [(s * (HALF - .06), -.4), (s * (HALF - .06), .006), (s * HALF, .006), (s * HALF, -.4)], 0, END, "Steel")
        a, b, r = HALF, HALF + GUT, .34
        inner = [(a, 0)] + arc(a + r, -DEEP + r, r, 180, 270, 5) + arc(b - r, -DEEP + r, r, 270, 360, 5) + [(b, 0)]
        along(p, [(s * x, z) for x, z in inner + [(b, -1), (a, -1)]], 0, END, "Steel", 40)
        along(p, [(s * (b - .1), -.02), (s * (b - .1), .03), (s * (b + .02), .03), (s * (b + .02), -.02)], 0, END, "Dark")
    return p


def approach():
    p = Part("Approach"); e = PITCH / 2 - WALL
    boards(p, -e, e, START, -.26, 14, ("Pale1", "Pale2", "Wood3"), 9, 9)
    flats(p, [disc(j * 1.2, y, .19) for j in range(-2, 3) for y in (-4, -14)] + [disc(j * 1.2, -32, .13, 8) for j in range(-2, 3)], .008, "Walnut")
    # the foul line, let in between two steel strips
    p.box((-e, -.2, -.05), (e, .2, .004), "Yellow", 0)
    for y in (-.23, .23): p.box((-e, y - .03, -.05), (e, y + .03, .008), "Steel", 0)
    return p


def capped(p, y0, y1, top, foot):
    """a divider's body between two heights with its rounded coping"""
    w = WALL
    along(p, [(-w, foot), (-w, top - .1), (w, top - .1), (w, foot)], y0, y1, "Navy")
    side = [(w + .06, top - .12), (w + .06, top - .02)] + [(w + .06 - .1 + .1 * math.cos(t), top - .02 + .1 * math.sin(t)) for t in (.5, 1.0, 1.57)]
    along(p, side + [(-x, z) for x, z in reversed(side)], y0 - .03, y1 + .03, "Cream", 50)
    along(p, [(-.2, top + .06), (-.2, top + .1), (.2, top + .1), (.2, top + .06)], y0 + .1, y1 - .1, "Walnut")


def divider():
    """between two lanes, from the approach to the pin deck"""
    p = Part("Divider"); capped(p, START, 28, 1.2, -1)
    for s in (-1, 1):
        x = s * WALL
        along(p, [(x - s * .02, 0), (x - s * .02, .22), (x + s * .025, .2), (x + s * .025, 0)], START, 0, "Dark")
        along(p, [(x - s * .02, .78), (x - s * .02, .9), (x + s * .03, .9), (x + s * .03, .78)], START, 28, "Red")
        for k in range(13):
            y = START + 3 + k * 6
            p.box((min(x, x + s * .02), y - .04, .24), (max(x, x + s * .02), y + .04, .76), "Dark", 0)
    return p


def kickback(name, y0, y1):
    """the tall side walls round the pins, padded where the pins fly"""
    p = Part(name); capped(p, y0, y1, 3.2, -4)
    n = round((y1 - y0) / 6); step = (y1 - y0) / n
    for s in (-1, 1):
        x = s * WALL
        for k in range(n):
            a = y0 + k * step + .12
            p.box((min(x, x + s * .05), a, .3), (max(x, x + s * .05), a + step - .24, 2.55), "Red", .03, seg=1)
            for y in (a + .3, a + step - .54):
                for z in (.6, 2.25): p.lathe([(0, 0), (.09, 0), (.07, s * .025), (0, s * .03)], "Steel", 8, (x + s * .05, y, z), "x")
        along(p, [(x - s * .02, 2.68), (x - s * .02, 2.86), (x + s * .03, 2.86), (x + s * .03, 2.68)], y0, y1, "Cream")
    if y0 > START:
        # the front edge, rounded off
        p.lathe([(0, -1), (WALL + .01, -1), (WALL + .01, 3.1), (0, 3.1)], "Navy", 20, (0, y0, 0), "z")
        p.lathe([(0, 3.08), (WALL + .06, 3.08), (WALL + .06, 3.18), (WALL, 3.27), (0, 3.28)], "Cream", 20, (0, y0, 0), "z")
    return p


def back():
    p = Part("Back"); n = PITCH / 2; y = START - .5
    p.box((-n, y - .5, -1), (n, y + .5, 1.1), "Navy", 0); p.box((-n, y - .56, 1.08), (n, y + .56, 1.27), "Cream", 0)
    p.box((-n, y + .49, .78), (n, y + .53, .9), "Red", 0); p.box((-n, y + .49, 0), (n, y + .525, .22), "Dark", 0)
    return p


PIN = [(.28, 0), (.33, .05), (.4, .14), (.5, .38), (.57, .62), (.6, .82), (.585, 1.0), (.53, 1.18), (.44, 1.36), (.355, 1.52), (.33, 1.58), (.3, 1.68),
       (.29, 1.74), (.29, 1.8), (.3, 1.9), (.325, 2.05), (.34, 2.2), (.325, 2.34), (.28, 2.47), (.2, 2.57), (.1, 2.62), (0, 2.63)]


def pin(name, sides, skip=1):
    p = Part(name)
    prof = [q for i, q in enumerate(PIN) if i % skip == 0 or i in (9, 10, 12, 13, len(PIN) - 1)]
    red = [(1.52, 1.58), (1.74, 1.8)]; run, paint = [prof[0]], "White"; pieces = []
    for a, b in zip(prof, prof[1:]):
        now = "Red" if any(lo - .001 <= (a[1] + b[1]) / 2 <= hi + .001 for lo, hi in red) else "White"
        if now != paint: pieces.append((paint, run)); run, paint = [a], now
        run.append(b)
    pieces.append((paint, run))
    # each band closed towards the axis so its outside is found, the inner discs taken off again
    for k, (paint, run) in enumerate(pieces):
        closed = ([(0, run[0][1])] if run[0][0] > 0 else []) + run + ([(0, run[-1][1])] if run[-1][0] > 0 else [])
        ob = p.lathe(closed, paint, sides, axis="z", angle=60); bm = bmesh.new(); bm.from_mesh(ob.data)
        inner = [f for f in bm.faces if abs(f.normal.z) > .99 and any(v.co.xy.length < 1e-4 for v in f.verts) and .01 < f.calc_center_median().z < 2.6]
        bmesh.ops.delete(bm, geom=inner, context="FACES"); bm.to_mesh(ob.data); bm.free()
    if skip == 1: p.lathe([(0, -.004), (.3, -.004), (.335, .05), (.31, .06), (0, .06)], "Dark", sides, axis="z")
    return p


def mask(name, field, stripe):
    """the painted front over the pit, one a lane: the lane's number goes on the disc"""
    p = Part(name); y = END; n = PITCH / 2; lo, hi = 6.5, 11.5
    p.box((-n, y, lo), (n, y + 13.9, hi), field, 0)
    for a, b, c, d in ((-n, n, lo - .12, lo + .3), (-n, n, hi - .3, hi + .12), (-n, -n + .22, lo, hi), (n - .22, n, lo, hi)): p.box((a, y - .3, c), (b, y + .1, d), "Cream", .05, seg=1)
    for z in (lo + .09, hi - .09):
        for k in range(12): p.lathe([(0, .02), (.12, .02), (.12, 0), (.1, -.07), (0, -.11)], "Bulb", 8, (-n + .5 + k, y - .3, z), "y")
    for z, h in ((8.35, .5), (9.15, .16)):
        for s in (-1, 1): p.box((min(s * 1.6, s * 5.75), y - .05, z - h / 2), (max(s * 1.6, s * 5.75), y + .05, z + h / 2), stripe, 0)
    p.lathe([(0, .05), (1.95, .05), (1.95, -.12), (1.85, -.2), (1.72, -.2), (1.72, -.14), (0, -.14)], stripe, 40, (0, y, 9), "y")
    p.lathe([(0, 0), (1.7, 0), (1.7, -.17), (0, -.17)], "Cream", 40, (0, y, 9), "y")
    # a pin either side, leaning out
    side = [(r * 1.25, z * 1.45) for r, z in PIN[:-1]]
    for s in (-1, 1):
        turn = lambda x, z: (s * 3.75 + x * math.cos(s * .2) + z * math.sin(s * .2) - s * .2, 7.05 + z * math.cos(s * .2) - x * math.sin(s * .2))
        p.plate([turn(x, z) for x, z in side] + [turn(0, 2.63 * 1.45)] + [turn(-x, z) for x, z in reversed(side)], y - .2, y + .02, "White", .03)
        for a, b in ((1.5, 1.6), (1.72, 1.82)):
            p.plate([turn(q, z * 1.45) for q, z in ((-.44, a), (.44, a), (.42, b), (-.42, b))], y - .235, y - .1, "Red", 0)
    # below it: the sweep on its arms, then the curtain at the back of the pit
    p.box((-4.9, y + .5, 5.0), (4.9, y + .95, 5.95), "Red", .12); p.box((-4.6, y + .46, 5.38), (4.6, y + .55, 5.56), "Cream", .02)
    for s in (-1, 1):
        p.beam((s * 4.4, y + .75, 5.8), (s * 4.4, y + 2.6, 7.2), .22, .3, "Steel", .03, (1, 0, 0)); p.bolt((s * 4.4, y + .5, 5.47), .13, "Steel", .1)
    for k in range(12): p.box((-n + k + .03, PIT - (.35 if k % 2 else .2), -4), (-n + k + .97, PIT - .1, 6.5), "Dark", 0)
    return p


def sphere(p, at, r, paint, sides=20, rings=10):
    p.lathe([(r * math.sin(math.pi * k / rings), -r * math.cos(math.pi * k / rings)) for k in range(rings + 1)], paint, sides, at, "z", 60)


def ball_return():
    """on top of a divider by the start: rails, the hood the balls come out of, three of them waiting"""
    p = Part("BallReturn"); z = 1.3
    p.box((-.5, -39.4, z), (.5, -37.4, z + 1.25), "Red", .22); p.box((-.36, -39.46, z + .12), (.36, -39.3, z + .98), "Dark", .05)
    p.box((-.52, -38.9, z + .5), (.52, -37.9, z + .66), "Cream", .02)
    for s in (-1, 1): p.tube(kit.bend([(s * .34, -39.3, z + .28), (s * .34, -44.3, z + .28), (s * .34, -44.7, z + .75)], .3, 4), .055, "Steel", 8)
    for y in (-40.4, -42.2, -44): p.box((-.4, y - .06, z - .02), (.4, y + .06, z + .24), "Steel", 0)
    p.tube([(-.34, -44.7, z + .75), (.34, -44.7, z + .75)], .055, "Steel", 8)
    for k in range(3): sphere(p, (0, -44.05 + k * 1.0, z + .68), .47, "Ball%d" % (k + 1))
    return p


def ball_rack():
    p = Part("BallRack")
    for x in (-4.9, 0, 4.9):
        p.box((x - .14, -.75, 0), (x + .14, .75, .2), "Dark", .03); p.beam((x, .45, .1), (x, .45, 3.4), .24, .3, "Navy", .04)
        for z in (.75, 2.35): p.beam((x, .5, z - .05), (x, -.6, z - .05), .16, .2, "Navy", .02, (1, 0, 0))
    for z in (.75, 2.35):
        for y in (-.45, .3): p.tube([(-5.1, y, z + .1), (5.1, y, z + .1)], .07, "Steel", 8)
        for k in range(7): sphere(p, (-4.35 + k * 1.45, -.08, z + .68), .66, "Ball%d" % ((k * 2 + int(z)) % 3 + 1))
    p.box((-5.05, .3, 3.3), (5.05, .6, 3.75), "Cream", .04)
    return p


def plinth():
    p = Part("Plinth")
    p.box((-6, -6, -.1), (6, 6, .6), "Dark", .1); p.box((-5.8, -5.8, .5), (5.8, 5.8, 1.7), "Navy", .08); p.box((-6, -6, 1.66), (6, 6, 2), "Cream", .1)
    for t in range(4):
        turn = M.Rotation(t * math.pi / 2, 4, "Z")
        p.box((-5.5, -5.86, .98), (5.5, -5.78, 1.22), "Red", 0, turn)
    p.lathe([(0, 1.95), (3.6, 1.95), (3.6, 2.06), (3.4, 2.16), (0, 2.16)], "Steel", 40, axis="z")
    return p


def giant_ball():
    """9 m across, its three finger holes really drilled"""
    p = Part("GiantBall"); sphere(p, (0, 0, 0), 4.5, "Ball1", 48, 28); ball = p.obs[0]
    for x, z, r in ((-.8, 2.3, .5), (.8, 2.3, .5), (0, .6, .62)):
        d = V((x, -4, z)).normalized(); bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=r, radius2=r, depth=2.4)
        bmesh.ops.transform(bm, matrix=M.Translation(d * 4.4) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4(), verts=bm.verts)
        me = bpy.data.meshes.new("cut"); bm.to_mesh(me); bm.free(); me.materials.append(kit.mat("Dark")); cut = bpy.data.objects.new("cut", me); bpy.context.collection.objects.link(cut)
        m = ball.modifiers.new("b", "BOOLEAN"); m.object = cut; m.operation = "DIFFERENCE"; m.solver = "EXACT"; m.material_mode = "TRANSFER"
        bpy.context.view_layer.objects.active = ball; bpy.ops.object.modifier_apply(modifier="b"); bpy.data.objects.remove(cut)
    bpy.ops.object.select_all(action="DESELECT"); ball.select_set(True); bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
    return p


parts = [lane(), approach(), divider(), kickback("Kickback", 28, PIT), kickback("Side", START, PIT), back(), pin("Pin", 22), pin("PinFar", 9, 3),
         mask("MaskNavy", "Navy", "Red"), mask("MaskRed", "Red", "Navy"), ball_return(), ball_rack(), plinth(), giant_ball()]
names = []
for p in parts:
    o = p.done(); names.append(o.name); me = o.data; me.calc_loop_triangles(); d = o.dimensions
    print("PIECE", o.name, "tris", len(me.loop_triangles), "mats", len(me.materials), "size %.2f %.2f %.2f" % tuple(d))
kit.export(names, OUT)
