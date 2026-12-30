"""Rising lava's models -> Assets/_Game/Art/Lava/Lava.fbx: the crater's stepped sun temple, its walls and volcano, and what stands on the climb.

  blender -b --factory-startup -P lava.py

Measures are LavaMode's. The mode keeps plain boxes as colliders and lays these on them: a temple wall's stones stand in the collider's face, never
out of it. The crater's sides are modelled as its far (+y) side and laid four times. The climb's road and flank are not here: every round has another road.
Rock carries what its shader reads: vertex colour = shade, alpha = heat. Lava: the second UV map, x -1..1 across, y metres run.
"""
import sys, os, math, random, bpy, bmesh
from mathutils import noise
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "..", "_lib"))
import shape_kit as kit
from shape_kit import Part, V, M, skin, flat, UP
import masonry
from masonry import stones, split, courses

OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "Lava", "Lava.fbx"))
kit.setup("LV_", {
    "Ground1": ((.24, .16, .12), 0, .8), "Ground2": ((.21, .14, .1), 0, .8), "Low1": ((.36, .23, .14), 0, .8), "Low2": ((.32, .2, .12), 0, .8),
    "Mid1": ((.48, .33, .18), 0, .8), "Mid2": ((.43, .29, .16), 0, .8), "High1": ((.6, .46, .26), 0, .8), "High2": ((.54, .41, .23), 0, .8),
    "Joint": ((.1, .06, .045), 0, .9), "Ramp1": ((.3, .28, .26), 0, .8), "Ramp2": ((.26, .24, .23), 0, .8), "Edge": ((.78, .71, .58), 0, .7),
    "Inlay": ((.03, .1, .26), 0, .6), "Gold": ((.75, .42, .05), .3, .4), "Mask": ((.27, .22, .19), 0, .8), "MaskDark": ((.05, .035, .03), 0, .9),
    "Basalt1": ((.05, .042, .05), 0, .8), "Basalt2": ((.075, .063, .068), 0, .8), "Rail": ((.8, .8, .75), 0, .5), "Rock": ((.06, .05, .055), 0, .9), "Stream": ((1, .3, .03), 0, .5),
    "Wood": ((.16, .08, .035), 0, .9), "Iron": ((.035, .03, .03), .4, .6), "White": ((.8, .78, .7), 0, .6), "Red": ((.55, .03, .015), 0, .6), "Lamp": ((1, .6, .2), 0, .4),
    "Orange": ((.8, .2, .02), 0, .5), "Steel": ((.3, .33, .36), .4, .5), "Tyre": ((.03, .03, .035), 0, .9), "Glass": ((.03, .07, .11), 0, .2), "DeckIce": ((.3, .33, .36), .4, .5), "DeckCity": ((.26, .25, .25), .4, .5), "Plate": ((.2, .13, .1), .4, .5), "Cyan": ((.05, .65, .85), 0, .2), "Magenta": ((.75, .08, .6), 0, .2),
    "Concrete": ((.42, .4, .39), 0, .8), "ConcreteDark": ((.17, .165, .17), 0, .8), "Brick": ((.33, .1, .06), 0, .9), "Sandstone": ((.5, .33, .18), 0, .8), "GlassWall": ((.05, .15, .19), 0, .3), "Copper": ((.12, .4, .33), 0, .6), "Yellow": ((.85, .5, .03), 0, .5),
    "Net": ((.1, .4, .2), 0, .9), "Window": ((.9, .5, .2), 0, .4), "Flame": ((1, .45, .05), 0, .4), "Far0": ((.03, .035, .06), 0, .9), "Far1": ((.05, .045, .07), 0, .9),
    "Wreck0": ((.36, .07, .03), .1, .7), "Wreck1": ((.05, .2, .2), .1, .7), "Rust": ((.2, .07, .03), .1, .9), "Soot": ((.02, .018, .018), 0, .95), "Bare": ((.3, .29, .28), .5, .5)},
    ("Stream", "Lamp", "Cyan", "Magenta", "Window", "Flame"))
rng = masonry.rng = random.Random(4407)
GROUND, TIER1, TIER2, PEAK, CRATER = 56, 32, 18, 6, 66


# ---- laid stone: everything goes into one list of faces a piece

FRET = ["11111111", "10000001", "10111101", "10100101", "10110101", "10000101", "11111101"]
STEPS = ["00010000", "00111000", "01111100", "11101110"]
def fret(out, o, u, v, n, a, b, z0, cell, rows, paint, inlay, deep=.1):
    """a carved band: 1 stands in the wall's face, 0 is cut in and painted"""
    w = len(rows[0]); count = max(1, round((b - a) / (cell * w))); step = (b - a) / (count * w); h = len(rows); on = lambda i, j: not (0 <= j < h and 0 <= i < count * w) or rows[h - 1 - j][i % w] == "1"
    P = lambda i, j, k: o + u * (a + i * step) + v * (z0 + j * cell) - n * k
    for j in range(h):
        i = 0
        while i < count * w:
            e = i
            while e < count * w and on(e, j) == on(i, j): e += 1
            k = 0 if on(i, j) else deep
            out.append(([P(i, j, k), P(e, j, k), P(e, j + 1, k), P(i, j + 1, k)], paint if on(i, j) else inlay, n))
            if not on(i, j):
                out.append(([P(i, j, 0), P(i, j + 1, 0), P(i, j + 1, deep), P(i, j, deep)], paint, u)); out.append(([P(e, j, 0), P(e, j + 1, 0), P(e, j + 1, deep), P(e, j, deep)], paint, -u))
                for m in range(i, e):
                    if on(m, j - 1): out.append(([P(m, j, 0), P(m + 1, j, 0), P(m + 1, j, deep), P(m, j, deep)], paint, v))
                    if on(m, j + 1): out.append(([P(m, j + 1, 0), P(m + 1, j + 1, 0), P(m + 1, j + 1, deep), P(m, j + 1, deep)], paint, -v))
            i = e


def side(name, half, tall, rows, paints, band=None, size=2.6):
    """one side of a level, top at 0; the far side looks along +y"""
    p = Part(name); f = []; o, u, n = V((0, half, 0)), V((1, 0, 0)), V((0, 1, 0)); d = .06
    stones(f, o, u, UP, n, courses(-half + d, half - d, rows, size), paints, "Joint", d)
    if band:
        z0, cell, art, inlay = band; h = z0 + cell * len(art)
        fret(f, o, u, UP, n, -half, half, z0, cell, art, paints[0], inlay)
    # the coping: light stones, their front the wall's own face and their back where the flags start
    x = split(-half, half, 2, .1); f_top = [(a, b, 0, .9, "Edge") for a, b in zip(x, x[1:])]
    for a, b, *_ in f_top:
        g = .025; q = lambda s, y, z: V((s, half - y, z))
        la, lb = (a + .9 if a == -half else a + g), (b - .9 if b == half else b - g)   # mitred at the corners
        ca, cb = (a if a == -half else a + g), (b if b == half else b - g)
        f.append(([q(ca, .04, 0), q(cb, .04, 0), q(lb, .88, 0), q(la, .88, 0)], "Edge", UP)); f.append(([q(ca, 0, -.04), q(cb, 0, -.04), q(cb, .04, 0), q(ca, .04, 0)], "Edge", n + UP))
        f.append(([q(ca, 0, -.36), q(cb, 0, -.36), q(cb, 0, -.04), q(ca, 0, -.04)], "Edge", n))
    f.append(([V((-half, half - .03, -.05)), V((half, half - .03, -.05)), V((half - .95, half - .95, -.05)), V((-half + .95, half - .95, -.05))], "Joint", UP))
    f.append(([V((-half + .03, half - .03, -.4)), V((half - .03, half - .03, -.4)), V((half - .03, half - .03, 0 - .05)), V((-half + .03, half - .03, -.05))], "Joint", n))
    skin(p, f); return p


def flags(name, half, inner, size, paints):
    """a level's paving between its coping and the level on it"""
    p = Part(name); f = []; e = half - .9; n = round(2 * e / size); s = 2 * e / n; cells = []
    for j in range(n):
        y = -e + j * s; x = split(-e, e, size, .12) if j % 2 else [-e] + [-e + s * (i + .5) for i in range(n)] + [e]
        for a, b in zip(x, x[1:]):
            if max(abs(a), abs(b)) < inner and max(abs(y), abs(y + s)) < inner: continue
            cells.append((a, b, y, y + s))
    stones(f, V((0, 0, 0)), V((1, 0, 0)), V((0, 1, 0)), UP, cells, paints, "Joint", .035, .05)
    skin(p, f); return p


def ramp(name, w, l):
    """way up along +y, its top at 0 from y 0 to l, two metres thick"""
    p = Part(name); f = []; x, y = V((1, 0, 0)), V((0, 1, 0)); b = .9; h = w / 2
    ys = split(0, l, 1.5, .0); stones(f, V((0, 0, 0)), x, y, UP, [(s * h if s < 0 else h - b, -h + b if s < 0 else h, c, d, "Edge") for s in (-1, 1) for c, d in zip(ys, ys[1:])], [], "Joint", .035, .03)
    ys = split(0, l, 1.05, .0)
    for k, (c, d) in enumerate(zip(ys, ys[1:])):
        xs = [-h + b, 0, h - b] if k % 2 else [-h + b, -h * .42, h * .42, h - b]
        stones(f, V((0, 0, 0)), x, y, UP, [(q, r, c, d) for q, r in zip(xs, xs[1:])], ["Ramp1", "Ramp2"], "Joint", .035, .03)
    for s in (-1, 1): stones(f, V((s * h, 0, 0)), y, UP, x * s, [(c, d, -.5, 0, "Edge") for c, d in zip(split(0, l, 3, 0), split(0, l, 3, 0)[1:])] + courses(0, l, [(-1.25, -.5), (-2, -1.25)], 2.2), ["Ramp1", "Ramp2"], "Joint")
    f.append(([V((-h, 0, -2)), V((h, 0, -2)), V((h, l, -2)), V((-h, l, -2))], "Ramp2", -UP))
    f.append(([V((-h, 0, 0)), V((h, 0, 0)), V((h, 0, -2)), V((-h, 0, -2))], "Ramp2", -y)); f.append(([V((-h, l, 0)), V((h, l, 0)), V((h, l, -2)), V((-h, l, -2))], "Ramp2", y))
    skin(p, f); return p


def ring(f, r0, r1, z, paint, n=48, a0=0, a1=360):
    m = max(1, round(n * (a1 - a0) / 360)); P = lambda r, i: V((r * math.sin(math.radians(a0 + (a1 - a0) * i / m)), r * math.cos(math.radians(a0 + (a1 - a0) * i / m)), z))
    f += [([P(r0, i), P(r0, i + 1), P(r1, i + 1), P(r1, i)] if r0 else [V((0, 0, z)), P(r1, i + 1), P(r1, i)], paint, UP) for i in range(m)]


def sun():
    """the disc let into the peak's paving: a face nobody fights for, so it lies nearly flat"""
    p = Part("Sun"); f = []; z = .02
    ring(f, 0, 4.05, z, "Inlay"); ring(f, 4.05, 4.4, z, "Gold"); z = .035; ring(f, 0, .95, z, "Gold"); ring(f, 1.12, 1.32, z, "Edge")
    for k in range(16):
        a = math.radians(k * 22.5); d, s = V((math.sin(a), math.cos(a), 0)), V((math.cos(a), -math.sin(a), 0)); r, w, paint = (3.7, .34, "Gold") if k % 2 == 0 else (2.7, .24, "Edge")
        f.append(([d * 1.5 - s * w + UP * z, d * 1.5 + s * w + UP * z, d * r + UP * z], paint, UP))
    skin(p, f); return p


# ---- the crater's wall: basalt columns, and a stone face in the middle that lets the lava out

def columns():
    p = Part("Columns"); f = []; r = 1.12; across = r * math.sqrt(3); n = int((2 * CRATER + 14) / across)
    for row in range(4):
        for i in range(n + 1):
            x = (i - n / 2 + (row % 2) / 2) * across; y = CRATER + r + row * r * 1.5
            wild = noise.noise(V((x * .09, row * .4, 3.3))); top = 17.2 + wild * 4 + rng.uniform(-.9, .9) + row * .5
            if row == 0 and abs(x) < 8: top = min(top, 12)
            z = -3; paint = rng.choice(("Basalt1", "Basalt1", "Basalt2")); lift = 0
            while z < top - .01:
                e = min(top, z + rng.uniform(4.5, 9)) if row == 0 else top
                if top - e < 1.5: e = top
                t, dx, dy = rng.uniform(-.06, .06), rng.uniform(-.05, .05), rng.uniform(0, .12); R = r * rng.uniform(.95, 1.01)
                C = lambda k, q, h: V((x + dx + q * math.sin(math.radians(60 * k) + t), y + dy + q * math.cos(math.radians(60 * k) + t), h))
                for k in range(1, 5):                                   # the corners that look into the crater
                    look = V((math.sin(math.radians(60 * k + 30)), math.cos(math.radians(60 * k + 30)), 0))
                    f.append(([C(k, R, z), C(k + 1, R, z), C(k + 1, R, e - .16), C(k, R, e - .16)], paint, look))
                    f.append(([C(k, R, e - .16), C(k + 1, R, e - .16), C(k + 1, R * .87, e), C(k, R * .87, e)], paint, look + UP))
                f.append(([C(k, R * .87, e) for k in range(6)], "Basalt2", UP)); z = e
    f.append(([V((-80, CRATER + .9, -3)), V((80, CRATER + .9, -3)), V((80, CRATER + .9, 14)), V((-80, CRATER + .9, 14))], "Basalt1", V((0, -1, 0))))
    skin(p, f); return p


def head():
    """a carved face over the ring of lava, looking in; its mouth is the spout"""
    p = Part("Head"); y = CRATER; B = p.box
    B((-7.5, y - .6, 9), (7.5, y + 5, 23), "Mask", .35)                       # the block it is cut from
    B((-5.6, y - 2.2, 17.4), (5.6, y + 1, 19.2), "Mask", .4)                  # brow
    B((-5.9, y - 2.6, 19.3), (5.9, y + 1, 20.5), "Edge", .2)                  # the band of the headdress
    for k in range(-2, 3): B((k * 2.1 - .75, y - 2.85, 19.5), (k * 2.1 + .75, y - 2, 20.3), "Inlay" if k % 2 else "Gold", .12)
    for k in range(-3, 4): h = 24.6 - abs(k) * .75; B((k * 1.75 - .82, y - 1.4, 20.5), (k * 1.75 + .82, y + 2, h), "Mask" if k % 2 else "Edge", .25)
    for s in (-1, 1):
        a, b = sorted((s * 1.5, s * 5)); B((a, y - .9, 15.2), (b, y, 17.4), "MaskDark", .1)
        a, b = sorted((s * 2, s * 4.5)); B((a, y - 1.35, 15.5), (b, y - .5, 16.9), "Edge", .3)
        a, b = sorted((s * 2.7, s * 3.7)); B((a, y - 1.6, 15.6), (b, y - 1, 16.8), "Inlay", .2)
        a, b = sorted((s * 2.9, s * 6.2)); B((a, y - 1.9, 12.6), (b, y + .5, 15.1), "Mask", .5)      # cheeks
        a, b = sorted((s * 2.4, s * 3.4)); B((a, y - 2.3, 10.2), (b, y + .5, 13.4), "Mask", .35)
        p.lathe([(0, y - 2), (.55, y - 2), (.55, y - 1.7), (1, y - 1.7), (1.1, y - 1.6), (1.1, y)], "Gold", 24, (s * 7.6, 0, 15.2)); p.lathe([(1.1, y - 1.4), (1.75, y - 1.4), (1.9, y - 1.2), (1.9, y)], "Mask", 24, (s * 7.6, 0, 15.2))
        a, b = sorted((s * 6.7, s * 8.5)); B((a, y - 1, 10.4), (b, y + .5, 13.2), "Edge", .3)
    p.plate([(-1.1, 14.1), (1.1, 14.1), (.62, 17.6), (-.62, 17.6)], y - 2.9, y, "Mask", .3)
    B((-1.65, y - 2.7, 13.8), (1.65, y, 14.7), "Mask", .35)                   # nostrils
    B((-3.1, y - 2.5, 12.9), (3.1, y, 13.7), "Edge", .3); B((-3.1, y - 3.1, 9.6), (3.1, y, 10.5), "Edge", .3)
    B((-2.6, y - .75, 10.3), (2.6, y, 13), "MaskDark", 0)
    for s in (-1, 1): a, b = sorted((s * 1.7, s * 2.35)); B((a, y - 2.3, 12.1), (b, y - 1.6, 13), "Edge", .12)
    return p


def lava_mesh(p, rows, uv, paint="Stream"):
    me = bpy.data.meshes.new(p.name); w = len(rows[0]); vs = [q for r in rows for q in r]
    me.from_pydata([tuple(q) for q in vs], [], [(i * w + k, i * w + k + 1, i * w + w + k + 1, i * w + w + k) for i in range(len(rows) - 1) for k in range(w - 1)])
    me.uv_layers.new(name="Plain"); layer = me.uv_layers.new(name="Run")
    for l in me.loops: layer.data[l.index].uv = uv[l.vertex_index // w][l.vertex_index % w]
    me.materials.append(kit.mat(paint)); ob = bpy.data.objects.new(p.name, me); bpy.context.collection.objects.link(ob)
    for q in me.polygons: q.use_smooth = True
    p.obs.append(ob); return ob


def turned_out(ob, look):
    """faces of an open sheet turned to look one way"""
    bm = bmesh.new(); bm.from_mesh(ob.data); bm.normal_update()
    for q in bm.faces:
        if q.normal.dot(look(q.calc_center_median())) < 0: q.normal_flip()
    bm.to_mesh(ob.data); bm.free()


def fall():
    """out of the mouth, over the lip and down past the lowest the lava stands"""
    p = Part("Fall"); path = [(CRATER - .8, 11.3), (CRATER - 2.4, 11.2), (CRATER - 3.3, 10.8), (CRATER - 3.8, 9.8)] + [(CRATER - 3.95 - .012 * k * k, 9.8 - k * 1.5) for k in range(1, 9)]
    rows, uv, run = [], [], 0
    for i, (y, z) in enumerate(path):
        if i: run += math.dist(path[i], path[i - 1])
        half = 2.35 - min(run, 6) * .07 + max(0, run - 9) * .05; rows.append([V((half * t, y - .55 * (1 - t * t) * min(1, .3 + run * .2), z + .25 * (1 - t * t) * max(0, 1 - run * .3))) for t in (-1, -.6, -.2, .2, .6, 1)]); uv.append([(t, run) for t in (-1, -.6, -.2, .2, .6, 1)])
    ob = lava_mesh(p, rows, uv); turned_out(ob, lambda c: V((0, -1, .6))); return p


# ---- rock with its shades in the vertex colours

DARK, GREY, RUST = V((.115, .1, .108)), V((.2, .175, .175)), V((.27, .125, .085))
def n01(q): return .5 + .5 * max(-1, min(1, noise.noise(q) * 1.3))
def lerp_in(a, b, x): return max(0, min(1, (x - a) / (b - a)))
def tone(at, lift=1):
    c = DARK.lerp(GREY, lerp_in(.35, .75, n01(V((at.x * .012, at.y * .012, at.z * .06)))))
    c = c.lerp(RUST, lerp_in(.62, .8, n01(at * .021 + V((50, 50, 50)))) * .8)
    return c * (.9 + .2 * n01(at * .3)) * lift


def rock(p, verts, faces, heat, scale=1, lift=1, angle=28):
    me = bpy.data.meshes.new(p.name); me.from_pydata([tuple(v) for v in verts], [], faces); me.materials.append(kit.mat("Rock"))
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    layer = me.color_attributes.new("Shade", "FLOAT_COLOR", "CORNER")
    for q in me.polygons:
        c = tone(V(q.center) * scale, lift)
        for l in q.loop_indices: layer.data[l].color = (*c, heat(me.loops[l].vertex_index))
    me.color_attributes.active_color = layer
    ob = bpy.data.objects.new(p.name, me); bpy.context.collection.objects.link(ob)
    bpy.ops.object.select_all(action="DESELECT"); bpy.context.view_layer.objects.active = ob; ob.select_set(True); bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle)); p.obs.append(ob); return ob


def volcano(foot, wide, tall, mouth, sides, rows, seed, bite=.16):
    """a cone worn into gullies that open towards the foot, with a broken rim and a throat"""
    gullies = 7 + seed % 4; vs = []
    def at(s, k):
        a = 2 * math.pi * s / sides; v = min(k, rows) / rows; way = V((math.sin(a), math.cos(a), 0)); q = way * 2.2 + V((seed * 3.7, seed * 1.3, v * .8))
        r = mouth + (1 - mouth) * (1 - v) ** 1.7; bend = a * gullies + 2.4 * noise.noise(way * 1.6 + V((seed, 0, v * .9)))
        cut = abs(math.sin(bend / 2)) ** .7; r *= 1 + bite * (1 - v * .75) * (cut - .62) + .16 * noise.noise(q) + .05 * noise.noise(q * 4)
        z = v + (.07 * noise.noise(way * 1.9 + V((seed * 5, 2, 0))) + .025 * noise.noise(way * 7)) * v ** 6
        if k > rows: r *= .74 - .1 * (k - rows - 1); z -= .08 * (k - rows)
        return foot + way * r * wide + UP * z * tall
    total = rows + 3
    for k in range(total):
        for s in range(sides): vs.append(at(s, k))
    faces = [(k * sides + s, k * sides + (s + 1) % sides, (k + 1) * sides + (s + 1) % sides, (k + 1) * sides + s) for k in range(total - 1) for s in range(sides)]
    faces.append(tuple((total - 1) * sides + s for s in range(sides)))
    return at, vs, faces, lambda i: 1.0 if i // sides >= rows else .55 if i // sides == rows - 1 else 0.0


def peaks():
    """other volcanoes out in the lava; seen from the crater too"""
    p = Part("Peaks")
    for k, (turn, away, wide, tall) in enumerate(((20, 780, 330, 260), (75, 920, 420, 420), (128, 700, 260, 170), (186, 860, 380, 340), (243, 720, 280, 210), (301, 940, 460, 500))):
        a = math.radians(turn); _, vs, fs, heat = volcano(V((math.sin(a) * away, math.cos(a) * away, -40)), wide, tall, .19, 72, 16, k + 1); rock(p, vs, fs, heat)
    return p


def summit():
    """over the topmost lap: one across from the axis to its foot, lava in its mouth and over the rim"""
    p = Part("Summit"); sides, rows, tall = 60, 14, 1.25; at, vs, fs, heat = volcano(V((0, 0, 0)), 1, tall, .42, sides, rows, 11, .1)
    rock(p, vs, fs[:-1], heat, 60)
    rim = [at(s, rows + 1) for s in range(sides + 1)]; mid = V((0, 0, tall * .88))
    rows_ = [[mid.lerp(V((q.x, q.y, tall * .88)), t) for q in rim] for t in (0.0001, .55, 1.12)]; ob = lava_mesh(p, rows_, [[(t, s * .7) for s in range(sides + 1)] for t in (0, .15, .3)]); turned_out(ob, lambda c: UP)
    for i in range(5):
        s0 = sides * (i + .4 * n01(V((i * 1.7, 5, 5)))) / 5; steps = rows - 1 - 2 * (i % 3); lines, uv = [], []
        for k in range(steps + 1):
            row = rows - k; f = s0 + 1.1 * noise.noise(V((i * 3.1, k * .33, 0))); half = 1.05 - .72 * k / steps; line = []
            for t in (-1, -.5, 0, .5, 1):
                g = f + half * t; s = math.floor(g); q = at(s % sides, row).lerp(at((s + 1) % sides, row), g - s); o = V((q.x, q.y, 0)).normalized(); line.append(q + (o + UP * .5) * (.006 + .012 * (1 - t * t)))
            lines.append(line); uv.append([(t, k * tall * 45 / rows) for t in (-1, -.5, 0, .5, 1)])
        inside = [q * 1 for q in lines[0]]; inside = [V((q.x * .8, q.y * .8, tall * .885)) for q in inside]
        ob = lava_mesh(p, [inside] + lines, [[(t, -3) for t in (-1, -.5, 0, .5, 1)]] + uv); turned_out(ob, lambda c: V((c.x, c.y, .4)))
    return p


def cone():
    """the crater's own volcano outside the wall: square at the rim, round further down"""
    p = Part("Cone"); sides, rows = 128, 15; vs = []
    for k in range(rows + 1):
        v = k / rows; r = 71 + 330 * v ** 1.35
        for s in range(sides):
            a = 2 * math.pi * (s + .5) / sides; way = V((math.sin(a), math.cos(a), 0)); m = max(abs(way.x), abs(way.y)); square = 1 / m; t = min(1, v * 2.2)
            b = a * 11 + 2.2 * noise.noise(way * 1.7 + V((0, 0, v))); cut = abs(math.sin(b / 2)) ** .7 - .62
            z = 16.5 - 150 * v ** .92 + (14 * cut + 9 * noise.noise(way * 3 + V((4, 4, v * 2)))) * min(1, v * 3)
            vs.append(way * r * (square * (1 - t) + t * 1.12) + UP * (z + (1.4 * noise.noise(way * 14)) * (1 if k else 0)))
    rock(p, vs, [(k * sides + s, k * sides + (s + 1) % sides, (k + 1) * sides + (s + 1) % sides, (k + 1) * sides + s) for k in range(rows) for s in range(sides)], lambda i: 0.0); return p


def boulder(k):
    """a broken lump about a metre across, still hot in its cracks; and the plain hull it rolls and hits with"""
    r = random.Random(70 + k * 9); bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=4, radius=1)
    cuts = []
    while len(cuts) < 15:
        w = V((r.gauss(0, 1), r.gauss(0, 1), r.gauss(0, 1))).normalized()
        if all(w.dot(c) < .82 for c, _ in cuts): cuts.append((w, r.uniform(.72, .9)))
    hot = []
    for v in bm.verts:
        w = v.co.normalized(); s = sorted(d / max(1e-3, w.dot(c)) for c, d in cuts if w.dot(c) > .1); d = min(1.02, s[0]); near = s[1] - s[0] if len(s) > 1 else 1
        d -= .03 * max(0, 1 - near / .12) + .035 * n01(w * 3.4 + V((k, 9, 9)))
        crack = abs(noise.noise(w * 1.5 + V((k * 7, 3, 1)))); c = max(0, 1 - crack / .1); d -= .075 * c; hot.append(c)
        v.co = V((w.x * .55, w.y * .53, w.z * .49)) * d
    vs = [v.co.copy() for v in bm.verts]; fs = [[v.index for v in f.verts] for f in bm.faces]; bm.free()
    p = Part(f"Boulder{k}"); rock(p, vs, fs, lambda i: hot[i], 1, 1.1, 24); p.done()
    bm = bmesh.new(); w = [V(q) for q in vs[::9]]
    for q in w: bm.verts.new(q)
    g = bmesh.ops.convex_hull(bm, input=bm.verts); bmesh.ops.delete(bm, geom=list({e for e in g["geom_interior"] + g["geom_unused"] if isinstance(e, bmesh.types.BMVert)}), context="VERTS")
    me = bpy.data.meshes.new("h"); bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new(f"BoulderHull{k}", me); bpy.context.collection.objects.link(ob); me.materials.append(kit.mat("Rock")); ob.name = me.name = f"BoulderHull{k}"
    bpy.ops.object.select_all(action="DESELECT"); bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    m = ob.modifiers.new("d", "DECIMATE"); m.ratio = min(1, 150 / len(me.polygons)); bpy.ops.object.modifier_apply(modifier="d")


def prism(verts, faces, heat, at, wide, tall, sides, turn, lean, r, hot=0):
    """one basalt column with a broken, slanting top"""
    first = len(verts); slope = V((r.uniform(-.35, .35), r.uniform(-.35, .35), 0)); way = V((lean.x, lean.y, 1))
    for z, k in ((-1.5, 1.04), (tall, .97)):
        for i in range(sides):
            a = turn + 2 * math.pi * i / sides; o = V((math.cos(a), math.sin(a), 0)) * wide * k
            verts.append(at + o + way * z + (UP * o.dot(slope) if z == tall else V((0, 0, 0)))); heat.append(hot if z < 0 else 0)
    for i in range(sides):
        if math.sin(turn + 2 * math.pi * (i + .5) / sides) > .6: continue                                       # its back is never seen
        j = (i + 1) % sides; faces.append((first + i, first + j, first + sides + j, first + sides + i))
    faces.append(tuple(first + sides + i for i in range(sides)))


def pipes(k):
    """organ pipes: a cluster of basalt columns to stand against the rock beside the road; its front (-y) is flat, its tallest behind"""
    r = random.Random(300 + k); p = Part(f"Pipes{k}"); vs, fs, heat = [], [], []; wide = .52; across = (4, 6, 3)[k]; high = (5.4, 3.8, 6)[k]
    for row in range(3):
        for i in range(across + (row & 1)):
            x = (i - (across - 1 + (row & 1)) / 2) * wide * 1.76; edge = 1 - (abs(x) / (across * wide)) ** 2 * .62
            prism(vs, fs, heat, V((x + r.uniform(-.05, .05), .55 + row * wide * 1.54, 0)), wide * r.uniform(.98, 1.05), high * edge * (.42 + .3 * row) * r.uniform(.78, 1.15), 6, math.pi / 6 + r.uniform(-.06, .06), V((0, 0, 0)), r, .55)
    rock(p, vs, fs, lambda i: heat[i], 9, 1.15, 12); return p


def arch():
    """a bridge of rock over the road, 9 m clear: its -x foot stands outside the railing and runs down the mountain, the other one in the rock"""
    p = Part("Arch"); path = [V((-9.4, 0, -15)), V((-9.2, 0, -6)), V((-8.9, 0, 0)), V((-8.7, 0, 4.5)), V((-7.6, 0, 8.6)), V((-4.8, 0, 11.3)), V((-1, 0, 12.3)), V((3.2, 0, 11.9)), V((6.8, 0, 10.2)), V((9.2, 0, 7)), V((10.6, 0, 2.5)), V((11.4, 0, -2))]
    fine = []
    for i in range(len(path) - 1):
        a, b, c, d = path[max(0, i - 1)], path[i], path[i + 1], path[min(len(path) - 1, i + 2)]
        for t in (0, .5): fine.append(.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    fine.append(path[-1]); sides = 11; vs, fs = [], []; crack = []
    for i, q in enumerate(fine):
        way = (fine[min(i + 1, len(fine) - 1)] - fine[max(i - 1, 0)]).normalized(); out = way.cross(V((0, 1, 0))).normalized(); thick = 1.35 + .75 * abs(i / (len(fine) - 1) - .5) * 2
        for s in range(sides):
            a = 2 * math.pi * s / sides; o = out * math.cos(a) * thick * .82 + V((0, 1, 0)) * math.sin(a) * thick * 1.25; at = q + o
            at += o.normalized() * (.75 * noise.noise(at * .33 + V((3, 8, 1))) + .3 * noise.noise(at * .9)) ; vs.append(at); crack.append(max(0, 1 - abs(noise.noise(at * .16 + V((7, 2, 5)))) / .07) * .8)
    for i in range(len(fine) - 1):
        for s in range(sides): t = (s + 1) % sides; fs += [(i * sides + s, i * sides + t, (i + 1) * sides + t), (i * sides + s, (i + 1) * sides + t, (i + 1) * sides + s)]
    fs += [tuple(range(sides)), tuple((len(fine) - 1) * sides + s for s in range(sides))]
    rock(p, vs, fs, lambda i: crack[i], 1, 1.1, 14); return p


def shell(p, stations, paint, bevel=.03):
    """a body drawn through cross-sections: (y, half width at the sill, at the belt, bottom, belt, top edge drawn in)"""
    bm = bmesh.new(); rows = []
    for y, sill, belt, low, high, tuck in stations:
        half = [(sill * .86, low), (sill, low + .1), (belt, (low + high) * .52), (belt * .985, high - .07), (belt - tuck, high)]
        rows.append([bm.verts.new((x, y, z)) for x, z in half + [(-x, z) for x, z in half[::-1]]])
    for a, b in zip(rows, rows[1:]):
        for k in range(len(a)): j = (k + 1) % len(a); bm.faces.new((a[k], a[j], b[j], b[k]))
    bm.faces.new(rows[0]); bm.faces.new(rows[-1][::-1]); return p.take(bm, paint, bevel, 1, 30)


def cut(ob, at, radius, wide, inside):
    """a wheel arch out of the body, soot inside"""
    bpy.ops.mesh.primitive_cylinder_add(vertices=18, radius=radius, depth=wide, location=at, rotation=(0, math.pi / 2, 0)); tool = bpy.context.object; tool.data.materials.append(kit.mat(inside))
    bpy.ops.object.select_all(action="DESELECT"); bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    m = ob.modifiers.new("cut", "BOOLEAN"); m.operation = "DIFFERENCE"; m.object = tool; m.solver = "EXACT"; m.material_mode = "TRANSFER"; bpy.ops.object.modifier_apply(modifier="cut"); bpy.data.objects.remove(tool)


def crushed(p, seed, dents):
    """everything so far bent by the fall: pushed in at the dents, and buckled a little all over"""
    for o in p.obs:
        for v in o.data.vertices:
            q = v.co
            for at, wide, push in dents:
                near = max(0, 1 - (q - V(at)).length / wide); q += V(push) * near * near * (3 - 2 * near)
            q += V((noise.noise(q * 1.9 + V((seed, 0, 0))), noise.noise(q * 1.7 + V((0, seed, 4))), noise.noise(q * 2.1 + V((9, 2, seed))))) * .05; v.co = q


def wheel(p, at, lean, tyre):
    x, y, z = at; s = 1 if x > 0 else -1; first = len(p.obs)
    if tyre: p.lathe([(.2, -.11), (.31, -.12), (.345, -.08), (.35, 0), (.345, .08), (.31, .12), (.2, .11)], "Soot", 20, axis="x")
    p.lathe([(0, .07 * s), (.07, .08 * s), (.09, .02 * s), (.19, .03 * s), (.215, .1 * s), (.225, .09 * s), (.225, -.09 * s), (0, -.08 * s)], "Bare", 14, axis="x")
    for o in p.obs[first:]: o.data.transform(M.Translation(V(at)) @ M.Rotation(lean, 4, "Y") @ M.Rotation(lean * .6, 4, "Z"))


def cabin(p, paint, y0, y1, belt, roof, half, rake0, rake1, dropped):
    """pillars, a roof stove in and nothing in the windows"""
    top = [(-half * .8, y0 + rake0, roof), (half * .8, y0 + rake0, roof), (half * .8, y1 - rake1, roof - dropped), (-half * .8, y1 - rake1, roof - dropped)]
    foot = [(-half * .95, y0, belt), (half * .95, y0, belt), (half * .95, y1, belt), (-half * .95, y1, belt)]
    for a, b in zip(foot, top): p.beam(a, b, .1, .1, paint, .02)
    for s in (0, 1):
        mid = (V(top[s]) + V(top[3 - s])) / 2; p.beam((mid.x * 1.18, (y0 + y1) / 2 + .1, belt), mid, .1, .13, paint, .02)
    bm = bmesh.new(); n, m = 6, 8; r = random.Random(int(half * 1000) + int(y0 * 100))
    grid = [[None] * (m + 1) for _ in range(n + 1)]
    for i in range(n + 1):
        for j in range(m + 1):
            u, v = i / n, j / m; a = V(top[0]).lerp(V(top[1]), u); b = V(top[3]).lerp(V(top[2]), u); q = a.lerp(b, v); bow = math.sin(u * math.pi) * math.sin(v * math.pi)
            grid[i][j] = bm.verts.new(q + UP * (.05 - .17 * bow + r.uniform(-.02, .02) * (bow > .01)))
    for i in range(n):
        for j in range(m): bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    ex = bmesh.ops.extrude_face_region(bm, geom=list(bm.faces)); bmesh.ops.translate(bm, vec=(0, 0, -.055), verts=[v for v in ex["geom"] if isinstance(v, bmesh.types.BMVert)]); p.take(bm, paint, 0, 1, 25)


def seats(p, spots, z):
    for x, y in spots: p.box((x - .24, y - .25, z), (x + .24, y + .25, z + .22), "Soot", .04, seg=1); p.box((x - .23, y - .33, z + .15), (x + .23, y - .2, z + .72), "Soot", .04, M.Translation((x, y, z)) @ M.Rotation(.2, 4, "X") @ M.Translation((-x, -y, -z)), seg=1)


def wreck_car():
    """a burnt-out saloon, nose to +y; origin in the middle of its 2 x 4.4 x 1.4 m"""
    p = Part("Wreck0"); w = "Wreck0"
    body = shell(p, [(-2.16, .74, .8, .34, .84, .1), (-1.95, .82, .88, .22, .92, .1), (-1.2, .86, .92, .17, .93, .08), (-.55, .87, .93, .16, .9, .07), (.6, .87, .93, .16, .88, .07), (1.25, .86, .91, .18, .85, .1), (1.9, .82, .87, .22, .76, .13), (2.12, .72, .78, .33, .68, .1)], w)
    for x in (-.93, .93):
        for y in (-1.32, 1.36): cut(body, (x, y, .31), .41, .62, "Soot")
    tub = p.box((-.78, -1.02, .5), (.78, .62, .95), "Soot", 0); cutout = tub                                   # the open inside, a dark floor under the belt
    p.box((-.72, 1.02, .8), (.72, 1.92, .872), "Soot", .02, seg=1)                                             # engine bay
    p.box((-.3, 1.12, .84), (.26, 1.7, .97), "Bare", .04, seg=1); p.lathe([(.13, 0), (.13, .1), (0, .12)], "Rust", 12, (.42, 1.4, .85), "z")
    p.box((-.77, .98, .9), (.77, 1.98, .935), w, .012, M.Translation((0, .98, .9)) @ M.Rotation(.42, 4, "X") @ M.Rotation(.06, 4, "Y") @ M.Translation((0, -.98, -.9)), seg=1)   # bonnet sprung open
    cabin(p, w, -1.12, .88, .9, 1.4, .86, .38, .62, .1); seats(p, ((-.4, .1), (.4, .1), (-.4, -.72), (.4, -.72)), .62)
    p.lathe([(.16, -.02), (.185, 0), (.16, .02), (.15, 0), (.16, -.02)], "Soot", 14, (.4, .55, 1.0), "y")
    for y, z, h in ((2.14, .42, .15), (-2.18, .5, .16)): p.beam((-.8, y, z), (.84, y + .05, z - (.1 if y > 0 else 0)), h, .1, "Bare", .03)
    for x in (-.56, .56): p.lathe([(.12, 0), (.13, .05), (.1, .06), (.09, .01), (0, .0)], "Bare", 14, (x, 2.1, .6), "y"); p.box((x - .15, -2.2, .66), (x + .15, -2.14, .79), "Rust", .02, seg=1)
    for s in (-1, 1): p.box((min(s * .9, s * .945), -.98, .2), (max(s * .9, s * .945), .92, .33), "Rust", .015, seg=1); p.beam((s * .93, -.12, .3), (s * .915, -.12, .86), .025, .02, "Soot", 0); p.beam((s * .935, .02, .72), (s * .935, .2, .72), .04, .05, "Bare", .01)
    crushed(p, 3, [((.95, 1.9, .7), 1.1, (-.34, -.3, -.12)), ((-.9, -.2, 1.3), .9, (.1, 0, -.16)), ((-.7, -2.2, .7), .8, (.12, .24, .05))])
    wheel(p, (-.86, 1.36, .3), .2, True); wheel(p, (.84, -1.32, .3), 0, True); wheel(p, (-.84, -1.32, .27), -.12, False); wheel(p, (.8, 1.3, .27), .34, False)
    for o in p.obs: o.data.transform(M.Translation((0, 0, -.7)))
    return p


def wreck_pickup():
    """a rusted-out pickup, its bed empty and its tailgate hanging"""
    p = Part("Wreck1"); w = "Wreck1"
    body = shell(p, [(-.62, .84, .9, .3, .98, .06), (-.3, .86, .93, .24, 1.0, .06), (.75, .86, .93, .24, .98, .06), (1.2, .85, .91, .26, .96, .1), (1.95, .82, .86, .28, .9, .12), (2.14, .76, .8, .38, .84, .08)], w)
    for x in (-.93, .93): cut(body, (x, 1.42, .33), .43, .6, "Soot")
    for s in (-1, 1):                                                                                          # bed: sides, rails and wheel housings
        side_ = shell(p, [(-2.14, .05, .055, .36, .95, .01), (-.64, .05, .055, .36, .95, .01)], w); side_.data.transform(M.Translation((s * .87, 0, 0))); cut(side_, (s * .87, -1.36, .33), .43, .6, "Soot")
        p.box((s * .87 - .075, -2.16, .93), (s * .87 + .075, -.62, .985), "Rust", .015, seg=1); a, b = sorted((s * .5, s * .84)); p.box((a, -1.74, .5), (b, -.98, .74), "Rust", .05, seg=1)
    p.box((-.86, -2.12, .44), (.86, -.62, .5), "Rust", .01, seg=1); p.box((-.86, -.7, .5), (.86, -.62, .97), w, .015, seg=1)
    for i in range(6): p.box((-.8, -2.05 + i * .24, .5), (.8, -1.97 + i * .24, .522), "Rust", 0)
    p.box((-.8, -2.18, .46), (.8, -2.12, .94), w, .02, M.Translation((0, -2.14, .46)) @ M.Rotation(1.15, 4, "X") @ M.Rotation(.07, 4, "Y") @ M.Translation((0, 2.14, -.46)), seg=1)
    p.box((-.78, -.5, .6), (.78, .6, 1.03), "Soot", 0); cabin(p, w, -.56, .86, .98, 1.5, .87, .1, .5, .06); seats(p, ((-.4, -.05), (.4, -.05)), .7)
    p.box((-.72, 1.0, .9), (.72, 1.9, .975), "Soot", .02, seg=1); p.box((-.26, 1.1, .95), (.3, 1.75, 1.08), "Rust", .04, seg=1); p.box((.4, 1.2, .95), (.62, 1.5, 1.1), "Bare", .02, seg=1)
    p.box((-.66, 2.12, .56), (.66, 2.18, .8), "Soot", .02, seg=1)
    for i in range(5): p.box((-.62, 2.17, .585 + i * .045), (.62, 2.195, .6 + i * .045), "Bare", 0)
    p.beam((-.88, 2.2, .44), (.86, 2.16, .36), .17, .09, "Bare", .025)
    for x in (-.74, .74): p.lathe([(.1, 0), (.12, .05), (.095, .06), (.08, .01), (0, 0)], "Bare", 14, (x, 2.12, .69), "y")
    for y in (-1.95, 0, 1.8): p.box((-.55, y - .05, .24), (.55, y + .05, .34), "Soot", .01, seg=1)
    for x in (-.5, .5): p.box((x - .05, -2.1, .2), (x + .05, 2.0, .34), "Soot", .01, seg=1)
    crushed(p, 8, [((-.95, 1.8, .8), 1.0, (.3, -.22, -.1)), ((.4, .3, 1.5), .9, (0, 0, -.2)), ((.95, -1.6, .9), .8, (-.2, 0, -.06))])
    wheel(p, (.85, 1.42, .33), -.16, True); wheel(p, (-.85, -1.36, .33), .1, True); wheel(p, (.84, -1.36, .3), .22, False)
    p.lathe([(.05, -.95), (.05, .95)], "Rust", 8, (0, -1.36, .33), "x")
    for o in p.obs: o.data.transform(M.Translation((0, 0, -.72)))
    return p


def afar(name):
    """a wreck from down the road"""
    o = bpy.data.objects[name].copy(); o.data = o.data.copy(); o.name = o.data.name = name + "Far"; bpy.context.collection.objects.link(o)
    bpy.ops.object.select_all(action="DESELECT"); bpy.context.view_layer.objects.active = o; o.select_set(True)
    m = o.modifiers.new("less", "DECIMATE"); m.ratio = .16; bpy.ops.object.modifier_apply(modifier="less")


def rail():
    """a stretch of guard rail four metres long: a wave of steel on both faces of a stout post at its near end (+y here)"""
    p = Part("Rail"); l = 2.04; wave = [(.035, .54), (.08, .575), (.08, .645), (.035, .69), (.035, .75), (.08, .795), (.08, .865), (.035, .9)]
    prof = wave + [(-x, z) for x, z in wave[::-1]]
    kit.drawn(p, prof, -l, l, "Rail", 40)
    p.box((-.09, 1.91, -.3), (.09, 2.09, .9), "Rail", .02, seg=1); p.box((-.11, 1.88, .9), (.11, 2.12, .95), "Rail", .015, seg=1)
    return p


side("Side0", GROUND, 8, [(-1.6, -.4), (-2.9, -1.6), (-4.4, -2.9)], ["Ground1", "Ground2"], None, 3.4).done()
side("Side1", TIER1, 4, [(-3.3, -2.05), (-4.05, -3.3)], ["Low1", "Low2"], (-2.05, .2357, FRET, "Inlay")).done()
side("Side2", TIER2, 4, [(-1.6, -.4), (-2.6, -1.6), (-4.05, -3.72)], ["Mid1", "Mid2"], (-3.72, .28, STEPS, "Inlay")).done()
side("Side3", PEAK, 4, [(-3.3, -2.05), (-4.05, -3.3)], ["High1", "High2"], (-2.05, .2357, FRET, "Gold"), 1.9).done()
flags("Top0", GROUND, TIER1, 4, ["Ground1", "Ground1", "Ground2"]).done(); flags("Top1", TIER1, TIER2, 3, ["Low1", "Low1", "Low2"]).done()
flags("Top2", TIER2, PEAK, 2.6, ["Mid1", "Mid1", "Mid2"]).done(); flags("Top3", PEAK, 0, 2.04, ["High1", "High2"]).done(); sun().done()
ramp("Ramp1", 11, 18.2).done(); ramp("Ramp2", 9, 14.4).done(); ramp("Ramp3", 7, 13).done()
columns().done(); head().done(); fall().done(); cone().done(); peaks().done(); summit().done(); rail().done(); arch().done(); wreck_car().done(); wreck_pickup().done(); afar("Wreck0"); afar("Wreck1")
for k in range(3): pipes(k).done()
boulder(0); boulder(1)
for part in ("canyon", "realm_kit", "ice", "cave", "city"): exec(compile(open(os.path.join(HERE, part + ".py"), encoding="utf-8").read(), part + ".py", "exec"))   # the generated maps'
names = [o.name for o in bpy.data.objects if o.type == "MESH"]
for n in names: me = bpy.data.objects[n].data; me.calc_loop_triangles(); print("PIECE", n, len(me.loop_triangles), "verts", len(me.vertices), [round(c, 2) for c in bpy.data.objects[n].dimensions])
kit.export(names, OUT)

if "--shots" in sys.argv:
    folder = sys.argv[sys.argv.index("--shots") + 1]; sc = bpy.context.scene
    for o in bpy.data.objects: o.hide_render = True
    vc = kit.mat("Rock"); nt = vc.node_tree; col = nt.nodes.new("ShaderNodeVertexColor"); col.layer_name = "Shade"; b = nt.nodes["Principled BSDF"]; nt.links.new(col.outputs[0], b.inputs["Base Color"])
    b.inputs["Emission Color"].default_value = (1, .2, .02, 1); nt.links.new(col.outputs[1], b.inputs["Emission Strength"])
    for n, x, y in (("Wreck0", -3.2, 0), ("Wreck1", 3.2, 0), ("Boulder0", -1.2, 5), ("Boulder1", 1.2, 5), ("Pipes0", -8, 10), ("Pipes1", 0, 10), ("Pipes2", 8, 10), ("Arch", 0, 26)):
        o = bpy.data.objects[n]; o.hide_render = False; o.location = (x, y, .7 if n[0] in "WB" else 0)
        if n[0] == "W": o.rotation_euler = (0, 0, math.radians(215 if x < 0 else 150))
        if n[0] == "B": o.scale = (1.8,) * 3
    bpy.ops.mesh.primitive_plane_add(size=300); sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True; bg = sc.world.node_tree.nodes.get("Background") or sc.world.node_tree.nodes.new("ShaderNodeBackground"); bg.inputs[0].default_value = (.5, .6, .8, 1); bg.inputs[1].default_value = .8
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 3.5; sun.rotation_euler = (math.radians(48), 0, math.radians(-38)); sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; sc.render.engine = "BLENDER_EEVEE"; sc.eevee.taa_render_samples = 24; sc.render.resolution_x, sc.render.resolution_y = 1400, 800; sc.view_settings.view_transform = "Standard"
    for n, at, to, lens in (("wrecks", (0, -9, 3.6), (0, 0, .7), 38), ("rear", (0, 9, 4), (0, 0, .7), 38), ("rocks", (0, -4, 4), (0, 10, 2.4), 32), ("arch", (0, 0, 4), (0, 26, 5), 30)):
        cam.location = at; cam.rotation_euler = (V(to) - V(at)).to_track_quat("-Z", "Y").to_euler(); cam.data.lens = lens; sc.render.filepath = os.path.join(folder, "lava_" + n + ".png"); bpy.ops.render.render(write_still=True)
