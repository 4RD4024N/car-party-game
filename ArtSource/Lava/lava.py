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
    "Basalt1": ((.05, .042, .05), 0, .8), "Basalt2": ((.075, .063, .068), 0, .8), "Rail": ((.8, .8, .75), 0, .5), "Rock": ((.06, .05, .055), 0, .9), "Stream": ((1, .3, .03), 0, .5)},
    ("Stream",))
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
        crack = abs(noise.noise(w * 1.5 + V((k * 7, 3, 1)))); c = max(0, 1 - crack / .055); d -= .055 * c; hot.append(c * .9)
        v.co = V((w.x * .55, w.y * .53, w.z * .49)) * d
    vs = [v.co.copy() for v in bm.verts]; fs = [[v.index for v in f.verts] for f in bm.faces]; bm.free()
    p = Part(f"Boulder{k}"); rock(p, vs, fs, lambda i: hot[i], 1, 1.65, 24); p.done()
    bm = bmesh.new(); w = [V(q) for q in vs[::9]]
    for q in w: bm.verts.new(q)
    g = bmesh.ops.convex_hull(bm, input=bm.verts); bmesh.ops.delete(bm, geom=list({e for e in g["geom_interior"] + g["geom_unused"] if isinstance(e, bmesh.types.BMVert)}), context="VERTS")
    me = bpy.data.meshes.new("h"); bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new(f"BoulderHull{k}", me); bpy.context.collection.objects.link(ob); me.materials.append(kit.mat("Rock")); ob.name = me.name = f"BoulderHull{k}"
    bpy.ops.object.select_all(action="DESELECT"); bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    m = ob.modifiers.new("d", "DECIMATE"); m.ratio = min(1, 150 / len(me.polygons)); bpy.ops.object.modifier_apply(modifier="d")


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
columns().done(); head().done(); fall().done(); cone().done(); peaks().done(); summit().done(); rail().done(); boulder(0); boulder(1)
names = [o.name for o in bpy.data.objects if o.type == "MESH"]
for n in names: me = bpy.data.objects[n].data; me.calc_loop_triangles(); print("PIECE", n, len(me.loop_triangles), "verts", len(me.vertices), [round(c, 2) for c in bpy.data.objects[n].dimensions])
kit.export(names, OUT)
