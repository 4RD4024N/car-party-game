"""The derby's dirt oval at a county fair, and the skate park's shore -> Assets/_Game/Art/Derby/Derby.fbx.

  blender -b --factory-startup -P derby.py

Measures are DerbyMode's: an oval of 50 x 34 m, its wall 1.04 of that, 1.2 m thick and 2.2 high. A stretch of wall runs along +y from 0,
the crowd's side on +x; everything else stands on its foot, front to -y.
"""
import sys, os, math, random, bpy, bmesh
from mathutils import noise
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "..", "_lib"))
import shape_kit as kit
from shape_kit import Part, V, M, skin, UP

OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "Derby", "Derby.fbx"))
kit.setup("DB_", {n: ((.5, .5, .5), 0, .7) for n in ("Dirt1", "Dirt2", "Dirt3", "Grass1", "Grass2", "Concrete1", "Concrete2", "White", "Red", "Yellow", "Blue", "Green", "Orange", "Timber1", "Timber2", "Steel", "Iron", "Rubber", "Dark",
                                                    "Glass", "Lamp", "Rust", "Skin1", "Skin2", "Leaf1", "Leaf2", "Bark", "Sand1", "Sand2", "Foam", "Deck1", "Deck2", "Hill")}, ("Lamp",))
rng = random.Random(505)
X, Y = V((1, 0, 0)), V((0, 1, 0))
A, B = 50 * 1.04, 34 * 1.04


def oval(r, t, z=0.0, grow=0.0): c, s = math.cos(t), math.sin(t); return V((c * (A * r + grow), s * (B * r + grow), z))


def ring(p, edges, paints, n=88, angle=30):
    """bands between edges (functions of the angle to a point), one paint each"""
    f = []
    for i in range(n):
        t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        for (lo, hi), paint in zip(zip(edges, edges[1:]), paints):
            q = [lo(t0), lo(t1), hi(t1), hi(t0)]
            if (q[0] - q[1]).length < 1e-5: q = [q[0], q[2], q[3]]
            f.append((q, paint(i) if callable(paint) else paint, UP))
    skin(p, f, angle)


# ---- the arena

def floor():
    """the ground as the cars leave it: pale and loose by the wall, packed dark where they go round, churned in the middle; all in one plane"""
    p = Part("Floor"); w = lambda r, a, s: (lambda t: oval(r + a * noise.noise(V((math.cos(t) * 1.7 + s, math.sin(t) * 1.7, s))) + a * .5 * math.sin(3 * t + s), t))
    ring(p, [lambda t: V((0, 0, 0)), w(.2, .05, 1), w(.42, .05, 4), w(.8, .035, 7), w(.93, .02, 9), lambda t: oval(1.0, t)], ["Dirt2", "Dirt3", "Dirt2", "Dirt1", "Dirt3"]); return p


def barrier():
    """blocks on a sill, red and white in turn, a steel rail bolted through them; loose earth thrown up at the foot, and the bank the crowd's side"""
    for name, first in (("BarrierA", 0), ("BarrierB", 1)):
        p = Part(name); L = 6; p.box((-.6, 0, 0), (.6, L, .5), "Concrete2", 0)
        for k in range(2):
            paint = "Red" if (k + first) % 2 else "White"; y0, y1 = k * 3 + .03, k * 3 + 2.97
            kit_block(p, y0, y1, paint)
        p.box((-.5, 0, 1.86), (.5, L, 2.2), "Concrete1", .06, seg=1)
        for y in (0, 3): p.box((-.58, y - .16 if y else 0, .4), (-.3, y + .16, 2.02), "Iron", .03, seg=1); p.lathe([(0, -.6), (.07, -.6), (.07, -.56)], "Steel", 6, (0, y + (.08 if not y else 0), 1.6), "x", angle=20)
        f = []; prof = [(-1.5, .0), (-1.05, .1), (-.58, .24)]; n = 6
        for i in range(n):
            for (x0, z0), (x1, z1) in zip(prof, prof[1:]):
                j = lambda k, z: z * (1 + .5 * noise.noise(V(((k % n) * 1.3, z * 9, first))))
                f.append(([V((x0, i, j(i, z0))), V((x0, i + 1, j(i + 1, z0))), V((x1, i + 1, j(i + 1, z1))), V((x1, i, j(i, z1)))], "Dirt3", UP))
        bank = [(.5, 1.75), (1.6, 1.7), (3.2, 1.0), (4.6, .25), (5.6, -.1)]
        for (x0, z0), (x1, z1) in zip(bank, bank[1:]):
            # spread along the outside so the next stretch meets it round the bend
            f.append(([V((x0, -x0 * .06, z0)), V((x0, L + x0 * .06, z0)), V((x1, L + x1 * .06, z1)), V((x1, -x1 * .06, z1))], "Grass2" if x0 < 3 else "Grass1", V((.4, 0, 1))))
        skin(p, f, 40); p.done()


def kit_block(p, y0, y1, paint):
    """battered block on the sill"""
    bm = bmesh.new(); prof = [(-.56, .5), (.56, .5), (.44, 1.86), (-.44, 1.86)]
    a = [bm.verts.new((x, y0, z)) for x, z in prof]; b = [bm.verts.new((x, y1, z)) for x, z in prof]; bm.faces.new(a); bm.faces.new(b)
    for i in range(4): bm.faces.new((a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i]))
    p.take(bm, paint, .04, 1)


def tyre(p, z, r, h, paint, turn, off):
    n = 12 if r < 1 else 16
    at = (off[0], off[1], z + h / 2); t = h / 2
    p.lathe([(r * .5, -t * .75), (r * .68, -t), (r * .9, -t), (r, -t * .55), (r, t * .55), (r * .9, t), (r * .68, t), (r * .5, t * .75), (r * .5, -t * .75)], paint, n, at, "z")
    for k in range(n - 2):
        a = 2 * math.pi * k / (n - 2) + turn; d = V((math.cos(a), math.sin(a), 0)); c = V(at) + d * r; p.beam(c - UP * t * .6, c + UP * t * .6, r * .16, r * .07, "Dark", 0, d)


def tyres():
    p = Part("TyresLow"); tyre(p, 0, .7, .4, "Rubber", .1, (0, 0)); tyre(p, .4, .7, .4, "White", .3, (.03, -.02)); tyre(p, .8, .7, .4, "Rubber", .0, (-.02, .03)); p.done()
    p = Part("TyresHigh"); tyre(p, 0, 1.2, .6, "Rubber", .1, (0, 0)); tyre(p, .6, 1.2, .6, "Red", .25, (.05, .02)); tyre(p, 1.2, 1.17, .6, "Rubber", .0, (-.03, -.04)); p.done()


def person(p, at, r):
    x, y, z = at; shirt = r.choice(("Red", "Blue", "Yellow", "White", "Green", "Orange", "White")); face = r.choice(("Skin1", "Skin2")); k = r.uniform(.92, 1.08); y += r.uniform(-.06, .06)
    p.box((x - .24, y - .16, z), (x + .24, y + .14, z + .62 * k), shirt, 0); p.box((x - .14, y - .15, z + .66 * k), (x + .14, y + .13, z + .97 * k), face, 0); p.box((x - .22, y - .5, z - .1), (x + .22, y - .1, z + .08), r.choice(("Dark", "Blue", "Timber1")), 0)
    if r.random() < .55: p.box((x - .16, y - .2, z + .92 * k), (x + .16, y + .15, z + 1.06 * k), r.choice(("Dark", "Red", "Yellow", "Timber2")), 0)
    if r.random() < .3:
        for s in (-1, 1): p.beam((x + s * .26, y, z + .5), (x + s * .4, y - .1, z + 1.15), .11, .11, shirt, 0)


def stand():
    """28 x 10 m of benches under a roof, on a timber frame"""
    for name, seed in (("StandA", 3), ("StandB", 8)):
        p = Part(name); r = random.Random(seed); n = 6; z0, dz, dy = 1.9, .78, 1.35; y0 = -4.6
        p.box((-14, -5, 0), (14, -4.75, 1.7), "White", 0); p.box((-14, -5.04, 1.05), (14, -4.72, 1.35), "Red", 0); p.box((-14.05, -5.08, 1.7), (14.05, -4.68, 1.86), "Timber2", .03, seg=1)
        for k in range(n):
            z = z0 + k * dz; y = y0 + k * dy; p.box((-13.8, y, z - .3), (13.8, y + dy, z - .1), "Concrete1", 0); p.box((-13.8, y + dy - .06, z - .3), (13.8, y + dy, z + dz - .1), "Timber2", 0)
            for s in range(4): p.box((-13.6 + s * 7, y + .62, z + .22), (-13.6 + s * 7 + 6.2, y + 1.12, z + .34), ("Blue", "Yellow", "Red", "White")[(s + k) % 4], 0)
            for x in range(26):
                at = -13.2 + x * 1.0; inside = (at + 13.6) % 7 < 6.0
                if inside and r.random() < .62: person(p, (at + r.uniform(-.1, .1), y + .86, z + .34), r)
        top = z0 + n * dz
        for x in (-13.8, -6.9, 0, 6.9, 13.8):
            p.box((x - .18, 3.9, 0), (x + .18, 4.26, 9.0), "Timber1", .03, seg=1); p.beam((x, 4.05, 7.2), (x, -3.2, 9.55), .26, .3, "Timber2", 0, X); p.beam((x, 4.05, 5.6), (x, 0.2, 8.4), .22, .24, "Timber1", 0, X)
        for s in (-1, 1):
            skin(p, [([V((s * 13.85, -4.7, .1)), V((s * 13.85, 4.1, .1)), V((s * 13.85, 4.1, top - .3)), V((s * 13.85, -4.7, z0 - .2))], "Timber2", X * s)])
            p.beam((s * 13.9, -4.7, z0 + .8), (s * 13.9, 3.9, top + .75), .14, .14, "White", 0, X)
            for k in range(4): p.box((s * 13.9 - .06, -4.6 + k * 2.8, z0 + k * 1.6), (s * 13.9 + .06, -4.48 + k * 2.8, z0 + .85 + k * 1.6), "White", 0)
        p.box((-14, 4.0, 0), (14, 4.14, top + .3), "Timber2", 0)
        # the roof: long strips, red and white
        for k in range(14):
            x = -14.6 + k * 29.2 / 14; w = 29.2 / 14; q = lambda y, z: (V((x + .02, y, z)), V((x + w - .02, y, z))); a, b = q(-4.6, 10.15); d, c = q(4.7, 7.15); paint = "Red" if k % 2 else "White"
            u = UP * .12; skin(p, [([a + u, b + u, c + u, d + u], paint, UP), ([a, b, c, d], "Timber2", -UP), ([a, b, b + u, a + u], paint, -Y), ([V((x + .02, -4.62, 9.55)), V((x + w - .02, -4.62, 9.55)), b + u - Y * .02, a + u - Y * .02], paint, -Y)])
        p.done()


def light():
    p = Part("LightTower"); h = 17; w0, w1 = 1.5, .7
    for sx in (-1, 1):
        for sy in (-1, 1): p.beam((sx * w0, sy * w0, 0), (sx * w1, sy * w1, h), .3, .3, "Steel", 0); p.box((sx * w0 - .4, sy * w0 - .4, 0), (sx * w0 + .4, sy * w0 + .4, .4), "Concrete1", .05, seg=1)
    n = 6; at = lambda k: (h * k / n, w0 + (w1 - w0) * k / n)
    for k in range(n):
        (z0, a), (z1, b) = at(k), at(k + 1); s = 1 if k % 2 else -1
        for u, v in ((X, Y), (Y, X)):
            for e in (-1, 1): p.beam(v * e * a - u * a * s + UP * z0, v * e * b + u * b * s + UP * z1, .16, .14, "Steel", 0, v); p.beam(v * e * b - u * b + UP * z1, v * e * b + u * b + UP * z1, .16, .14, "Iron", 0, v)
    p.box((-2.6, -1.0, h), (2.6, 1.0, h + .25), "Iron", .04, seg=1); p.box((-2.9, -.95, h + .5), (2.9, -.65, h + 3.4), "Iron", .06, seg=1)
    for x in (-2.0, 2.0): p.beam((x, .8, h + .2), (x, -.6, h + 2.4), .2, .2, "Steel", 0, X)
    for r in range(2):
        for c in range(4): cx, cz = -2.1 + c * 1.4, h + 1.2 + r * 1.45; p.lathe([(.62, -.95), (.62, -1.2), (.52, -1.2), (.5, -1.04)], "Steel", 12, (cx, 0, cz)); p.lathe([(0, -1.05), (.52, -1.05)], "Lamp", 12, (cx, 0, cz))
    return p


def flag():
    p = Part("Pennant"); p.lathe([(.12, 0), (.1, 5.9), (0, 5.9)], "White", 8, axis="z"); p.lathe([(0, 5.85), (.17, 5.95), (.17, 6.08), (0, 6.2)], "Yellow", 8, axis="z"); f = []; n = 6
    P = lambda i, e: V((.08 + 2.2 * i / n, math.sin(i * .95) * .13 * i / n * 2, 5.1 + e * .62 * (1 - i / n * .92)))
    for i in range(n):
        q = [P(i, -1), P(i + 1, -1), P(i + 1, 1), P(i, 1)]; m = (q[1] - q[0]).cross(q[3] - q[0]).normalized(); paint = "Red" if i < 2 or i > 3 else "Yellow"
        for s in (-1, 1): f.append(([v + m * s * .015 for v in q], paint, m * s))
    skin(p, f, 40); return p


# ---- round about it: the fair

def booth():
    """where the announcer sits: a cabin on timber legs, its window to the arena"""
    p = Part("Booth"); h = 5.2
    for sx in (-1, 1):
        for sy in (-1, 1): p.beam((sx * 2.7, sy * 2.2, 0), (sx * 2.3, sy * 1.9, h), .36, .36, "Timber1", .03)
        p.beam((sx * 2.65, -2.1, .8), (sx * 2.4, 1.9, h - .6), .2, .2, "Timber2", 0, X); p.beam((sx * 2.65, 2.1, .8), (sx * 2.4, -1.9, h - .6), .2, .2, "Timber2", 0, X)
    p.box((-3.6, -3.2, h), (3.6, 2.8, h + .3), "Timber2", .04, seg=1); p.box((-2.9, -2.2, h + .3), (2.9, 2.2, h + 1.5), "Red", .04, seg=1); p.box((-2.92, -2.22, h + .82), (2.92, 2.22, h + 1.05), "White", 0)
    p.box((-2.7, -2.0, h + 1.5), (2.7, 2.0, h + 2.9), "Glass", 0); p.box((-2.9, -2.2, h + 2.8), (2.9, 2.2, h + 3.1), "White", .03, seg=1)
    for x in (-2.8, -.95, .95, 2.8): p.box((x - .1, -2.2, h + 1.4), (x + .1, -1.98, h + 2.9), "White", 0); p.box((x - .1, 1.98, h + 1.4), (x + .1, 2.2, h + 2.9), "White", 0)
    for s in (-1, 1): p.box((s * 2.8 - .1, -.1, h + 1.4), (s * 2.8 + .1, .1, h + 2.9), "White", 0)
    kit.drawn(p, [(-3.6, h + 3.05), (0, h + 4.3), (3.6, h + 3.05), (3.6, h + 3.2), (0, h + 4.5), (-3.6, h + 3.2)], -3.0, 2.8, "Timber2"); kit.drawn(p, [(-2.9, h + 3.05), (2.9, h + 3.05), (0, h + 4.3)], -2.2, 2.2, "White")
    for x in (-3.5, 3.5): p.box((x - .06, -3.15, h + .3), (x + .06, -3.03, h + 1.3), "White", 0)
    p.box((-3.55, -3.15, h + 1.2), (3.55, -3.03, h + 1.34), "White", 0); p.box((-3.55, -3.13, h + .7), (3.55, -3.05, h + .8), "White", 0)
    for s in (-1, 1): p.lathe([(.16, -3.3), (.24, -3.5), (.62, -3.95), (.55, -3.95), (.12, -3.4)], "Steel", 12, (s * 2.2, 0, h + 3.5)); p.box((s * 2.2 - .1, -3.4, h + 3.1), (s * 2.2 + .1, -2.9, h + 3.45), "Iron", 0)
    for k in range(9): p.box((2.95, 2.6 + (8 - k) * .42, k * .62), (4.1, 3.05 + (8 - k) * .42, k * .62 + .14), "Timber1", 0)
    for x in (2.92, 4.13): p.beam((x, 6.4, 0), (x, 2.7, h + .1), .12, .34, "Timber2", 0, X)
    return p


def gate():
    """the way in: two towers and a beam across, its doors shut"""
    p = Part("Gate")
    for s in (-1, 1):
        p.box((s * 6.4 - 1.1, -1.1, 0), (s * 6.4 + 1.1, 1.1, 8.2), "Red", .06, seg=1); p.box((s * 6.4 - 1.3, -1.3, 0), (s * 6.4 + 1.3, 1.3, .9), "Concrete1", .06, seg=1); p.box((s * 6.4 - 1.3, -1.3, 8.1), (s * 6.4 + 1.3, 1.3, 8.6), "White", .06, seg=1)
        for z in (2.4, 5.2): p.box((s * 6.4 - 1.13, -1.13, z), (s * 6.4 + 1.13, 1.13, z + .7), "White", 0)
        p.lathe([(1.2, 8.6), (.2, 10.4), (0, 10.5)], "Yellow", 4, (s * 6.4, 0, 0), "z", angle=10)
        lo, hi = sorted((s * .05, s * 5.3)); p.box((lo, -.2, .2), (hi, .1, 5.0), "Timber1", 0)
        for k in range(6): x = s * (.45 + k * .88); p.box((x - .03, -.24, .2), (x + .03, -.18, 5), "Timber2", 0)
        for z in (.8, 4.2): p.box((lo, -.34, z - .2), (hi, -.18, z + .2), "Iron", .02, seg=1)
        p.beam((s * .3, -.28, 1.0), (s * 5.1, -.28, 4.0), .34, .12, "Iron", .02, Y)
    p.box((-5.4, -.6, 5.6), (5.4, .6, 7.8), "White", .08, seg=1); p.box((-5.1, -.66, 5.9), (5.1, .66, 7.5), "Red", .04, seg=1)
    # chequers instead of a name
    f = []
    for i in range(16):
        for k in range(2): f.append(([V((-4.8 + i * .6 + a, -.67, 6.1 + k * .6 + b)) for a, b in ((0, 0), (.6, 0), (.6, .6), (0, .6))], "White" if (i + k) % 2 else "Dark", -Y))
    skin(p, f)
    for x in (-3.6, -1.2, 1.2, 3.6): p.lathe([(0, 7.75), (.24, 7.8), (.3, 8.05), (.18, 8.3), (0, 8.36)], "Lamp", 10, (x, 0, 0), "z")
    return p


def tent(name, r, h, a, b, n=12):
    p = Part(name); f = []; q = lambda k, rr, z: V((math.cos(2 * math.pi * k / n) * rr, math.sin(2 * math.pi * k / n) * rr, z))
    for k in range(n):
        c = a if k % 2 else b; o = q(k + .5, 1, 0)
        f += [([q(k, r, 0), q(k + 1, r, 0), q(k + 1, r, h * .42), q(k, r, h * .42)], c, o), ([q(k, r * 1.08, h * .4), q(k + 1, r * 1.08, h * .4), q(k + 1, r * .45, h * .72), q(k, r * .45, h * .72)], c, o + UP), ([q(k, r * .45, h * .72), q(k + 1, r * .45, h * .72), q(k + .5, .001, h)], c, o + UP),
              ([q(k, r * 1.08, h * .4), q(k + 1, r * 1.08, h * .4), q(k + .5, r * 1.08, h * .32)], c, o)]
    skin(p, f, 1); p.lathe([(.1, h - .2), (.08, h + 1.6), (0, h + 1.6)], "White", 6, axis="z")
    skin(p, [([V((.05, s * .02, h + 1.5)), V((1.3, s * .02, h + 1.15)), V((.05, s * .02, h + .8))], a, Y * s) for s in (-1, 1)]); return p


def wheel():
    """a ferris wheel, standing still behind the far stand"""
    p = Part("FerrisWheel"); R, H = 11, 13.5; n = 12
    for s in (-1, 1):
        for e in (-1, 1): p.beam((e * 6, s * 2.4, 0), (0, s * 1.5, H), .6, .5, "White", 0, Y)
        ringpts = [(math.cos(2 * math.pi * k / 24) * R, s * 1.0, H + math.sin(2 * math.pi * k / 24) * R) for k in range(25)]; p.tube(ringpts, .2, "Red", 5, False)
        for k in range(n): t = 2 * math.pi * k / n; p.beam((0, s * 1.0, H), (math.cos(t) * R, s * 1.0, H + math.sin(t) * R), .2, .2, "Yellow" if k % 2 else "White", 0, Y)
    p.lathe([(0, -1.8), (.9, -1.8), (.9, 1.8), (0, 1.8)], "Red", 12, (0, 0, H))
    for k in range(n):
        t = 2 * math.pi * (k + .0) / n; c = V((math.cos(t) * R, 0, H + math.sin(t) * R)); paint = ("Red", "Blue", "Yellow", "Green")[k % 4]
        p.box(c + V((-.95, -.8, -2.0)), c + V((.95, .8, -1.1)), paint, .1, seg=1); p.box(c + V((-1.05, -.9, -.2)), c + V((1.05, .9, .05)), "White", .05, seg=1)
        for x in (-.85, .85): p.box(c + V((x - .06, -.06, -1.2)), c + V((x + .06, .06, -.1)), "White", 0)
    p.box((-8, -3.4, 0), (8, 3.4, .5), "Timber2", .05, seg=1); return p


def truck():
    """the wreckers' lorry, for hauling out what is left"""
    p = Part("TowTruck"); wheel_ = lambda x, y: (p.lathe([(0, x - .18), (.52, x - .18), (.58, x - .1), (.58, x + .1), (.52, x + .18), (0, x + .18)], "Rubber", 14, (0, y, .58), "x"), p.lathe([(0, x - .2), (.28, x - .2), (.28, x + .2), (0, x + .2)], "Steel", 10, (0, y, .58), "x"))
    p.box((-1.15, -3.9, .6), (1.15, 3.6, 1.0), "Iron", .03, seg=1); [wheel_(s * 1.0, y) for s in (-1, 1) for y in (-2.7, 1.3, 2.7)]
    p.box((-1.15, -3.9, .75), (1.15, -2.3, 1.75), "Yellow", .14); p.box((-1.15, -2.5, .75), (1.15, -.6, 2.9), "Yellow", .14); p.box((-1.0, -2.56, 1.85), (1.0, -2.4, 2.65), "Glass", .03, seg=1)
    for s in (-1, 1): lo, hi = sorted((s * 1.1, s * 1.17)); p.box((lo, -2.2, 1.85), (hi, -1.0, 2.6), "Glass", 0); p.box((s * .8 - .2, -3.96, 1.1), (s * .8 + .2, -3.86, 1.45), "White", .02, seg=1)
    p.box((-.7, -3.98, .95), (.7, -3.88, 1.5), "Dark", 0); p.box((-1.2, -4.05, .55), (1.2, -3.85, .85), "Steel", .04, seg=1); p.box((-.7, -1.7, 2.88), (.7, -1.4, 3.1), "Orange", .04, seg=1)
    p.box((-1.2, -.4, 1.0), (1.2, 3.7, 1.35), "Yellow", .04, seg=1); p.box((-1.22, -.42, 1.1), (1.22, 3.72, 1.22), "Dark", 0)
    for s in (-1, 1): p.beam((s * .7, .2, 1.3), (s * .2, 3.6, 3.9), .24, .24, "Iron", .02); p.beam((s * .7, 1.8, 1.3), (s * .35, 2.5, 3.0), .18, .18, "Iron", 0)
    p.lathe([(0, -.3), (.24, -.3), (.24, .3), (0, .3)], "Steel", 10, (0, 3.65, 3.85), "x"); p.tube([(0, 3.85, 3.8), (0, 3.9, 2.0)], .04, "Dark", 5); p.lathe([(.2, -.05), (.2, .05), (.12, .05), (.12, -.05), (.2, -.05)], "Steel", 10, (0, 3.9, 1.8), "x"); return p


def hulk(p, at, yaw, paint, r):
    """a car after the press: no higher than a crate"""
    q = M.Translation(V(at)) @ M.Rotation(yaw, 4, "Z"); f = lambda lo, hi, c, b=0: p.box(lo, hi, c, b, q, seg=1)
    h = r.uniform(.85, 1.05); f((-.95, -2.1, .06), (.95, 2.1, h * .62), paint, .09); f((-.82, -.9 + r.uniform(-.2, .2), h * .55), (.82, 1.2, h), paint, .1); f((-.86, -.6, h * .66), (.86, .9, h * .84), "Dark", 0)
    for s in (-1, 1):
        for y in (-1.35, 1.35): f((s * .97 - .06, y - .34, 0), (s * .97 + .06, y + .34, .5), "Dark", 0)
        f((s * .55 - .2, -2.14, h * .3), (s * .55 + .2, -2.06, h * .48), "White", 0)
    f((-1.0, -2.2, .16), (1.0, -2.04, .34), "Steel", 0)
    return h


def pile():
    p = Part("Hulks"); r = random.Random(12); cs = ["Red", "Blue", "Rust", "White", "Green", "Yellow", "Rust", "Orange"]; k = 0
    for x in (-3.4, 0, 3.4):
        z = 0
        for i in range(3 if x else 2): z += hulk(p, (x + r.uniform(-.12, .12), r.uniform(-.2, .2), z), r.uniform(-.1, .1) + (math.pi if i % 2 else 0), cs[k % 8], r); k += 1
    return p


def van():
    p = Part("Caravan"); kit.drawn(p, [(-1.25, .7), (1.25, .7), (1.25, 2.6), (1.0, 2.95), (-1.0, 2.95), (-1.25, 2.6)], -3, 3, "White"); p.box((-1.28, -3.02, 1.1), (1.28, 3.02, 1.45), "Orange", 0)
    for s in (-1, 1):
        lo, hi = sorted((s * 1.24, s * 1.3)); p.box((lo, -2.2, 1.7), (hi, -.9, 2.4), "Glass", 0); p.box((lo, 1.1, 1.7), (hi, 2.4, 2.4), "Glass", 0); p.box((lo, -.4, .75), (hi, .5, 2.5), "Timber2", 0)
        p.lathe([(0, s * 1.05 - .12), (.42, s * 1.05 - .12), (.42, s * 1.05 + .12), (0, s * 1.05 + .12)], "Rubber", 12, (0, .2, .42), "x")
    p.box((-.9, -3.06, 1.7), (.9, -2.96, 2.45), "Glass", 0); p.beam((0, -3, .75), (0, -4.4, .6), .16, .12, "Iron", 0); p.box((-.9, -.8, 2.9), (.9, .8, 3.05), "Concrete1", .03, seg=1); return p


def water():
    """a water tower, banded red and white"""
    p = Part("WaterTower")
    for k in range(4): a = math.pi / 4 + k * math.pi / 2; p.beam((math.cos(a) * 4.2, math.sin(a) * 4.2, 0), (math.cos(a) * 2.8, math.sin(a) * 2.8, 13), .5, .5, "Steel", 0)
    for z, r in ((4.2, 3.75), (8.6, 3.28)):
        for k in range(4): a, b = math.pi / 4 + k * math.pi / 2, math.pi / 4 + (k + 1) * math.pi / 2; p.beam((math.cos(a) * r, math.sin(a) * r, z), (math.cos(b) * r, math.sin(b) * r, z), .28, .28, "Iron", 0)
    p.lathe([(.5, 0), (.5, 13)], "Steel", 10, axis="z"); p.lathe([(0, 12.2), (2.2, 12.6), (3.6, 13.6), (3.6, 15)], "White", 20, axis="z"); p.lathe([(3.62, 15), (3.62, 17)], "Red", 20, axis="z"); p.lathe([(3.6, 17), (3.6, 19)], "White", 20, axis="z")
    p.lathe([(3.95, 18.9), (3.95, 19.15), (0, 21.4)], "Red", 20, axis="z"); p.lathe([(3.6, 13.3), (4.5, 13.3), (4.5, 13.5), (3.6, 13.5)], "Iron", 20, axis="z"); return p


def trees():
    for k in range(2):
        p = Part(f"Tree{k}"); r = random.Random(60 + k); p.lathe([(.5, 0), (.34, .7), (.28, 3.4)], "Bark", 7, axis="z")
        for x, y, z, s in (((0, 0, 5.6, 2.6), (1.3, .5, 4.4, 1.7), (-1.2, -.6, 4.6, 1.8)) if k == 0 else ((0, 0, 4.6, 2.1), (.2, .1, 6.6, 1.7), (0, .1, 8.1, 1.1))):
            bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2 if s > 2 else 1, radius=s)
            for v in bm.verts: v.co = V((x, y, z)) + V((v.co.x, v.co.y, v.co.z * .85)) * (1 + .22 * noise.noise(v.co * .8 + V((k * 5, x, 0))))
            p.take(bm, "Leaf1" if s > 1.75 else "Leaf2", angle=24)
        p.done()


def land():
    """the field round the arena, worn where people walk, and the hills behind; it starts under the bank"""
    p = Part("Land"); n = 88
    nz = lambda t, s: noise.noise(V((math.cos(t) * 2.2 + s, math.sin(t) * 2.2, s)))
    out = lambda r, z=0.0, wob=0.0, s=0: (lambda t: V((math.cos(t) * (A + r + wob * nz(t, s)), math.sin(t) * (B + r + wob * nz(t, s)), z - .06)))
    hill = lambda r, h, s: (lambda t: V((math.cos(t) * r, math.sin(t) * r * .92, h * (.55 + .9 * abs(nz(t * 1.0, s))) - .06)))
    ring(p, [out(.6), out(6.5, 0, 1.5, 2), out(17, 0, 5, 5), out(24, 0, 8, 8), out(70, .3, 18, 3), hill(190, 2, 1), hill(265, 17, 4), hill(340, 26, 9), hill(400, 2, 9)],
         ["Grass2", "Dirt3", "Grass2", "Grass1", "Grass2", "Hill", "Hill", "Hill"], n, 30); return p


# ---- the skate park: from the deck's wall down to the sea

def shore():
    """round the park: a boardwalk with a low wall, steps down to the beach, and the sand running out under the sea on +y"""
    p = Part("Shore"); f = []; W, D, w, d = 100, 76, 79, 55; top = -.06
    # planks laid across the way, two tones by the bay
    def planks(x0, y0, x1, y1, along):
        n = round((x1 - x0 if along else y1 - y0) / 1.5)
        for i in range(n):
            a, b = i / n, (i + 1) / n; q = (x0 + (x1 - x0) * a, y0, x0 + (x1 - x0) * b, y1) if along else (x0, y0 + (y1 - y0) * a, x1, y0 + (y1 - y0) * b)
            f.append(([V((q[0], q[1], top)), V((q[2], q[1], top)), V((q[2], q[3], top)), V((q[0], q[3], top))], "Deck1" if i % 2 else "Deck2", UP))
    planks(-W, d, W, D, True); planks(-W, -D, W, -d, True); planks(w, -d, W, d, False); planks(-W, -d, -w, d, False)
    for s in (-1, 1): f.append(([V((-W, s * D, top)), V((W, s * D, top)), V((W, s * D, -1.6)), V((-W, s * D, -1.6))], "Concrete1", Y * s)); f.append(([V((s * W, -D, top)), V((s * W, D, top)), V((s * W, D, -1.6)), V((s * W, -D, -1.6))], "Concrete1", X * s))
    # the sand: level where the parasols stand, dunes at the back and sides, wet at the edge
    xs = [-420, -340, -270, -210, -165, -130, -W, -66, -33, 0, 33, 66, W, 130, 165, 210, 270, 340, 420]; ys = [-320, -250, -190, -145, -108, -D, -40, 0, 40, D, 100, 126, 138, 146, 153, 163, 185]
    base = {126: -1.1, 138: -2.4, 146: -4.5, 153: -5.85, 163: -6.3, 185: -9}
    def P(x, y):
        z = base.get(y, -1.1); e = 0
        if y < 60: e = min(1, max(0, max(abs(x) - 118, -y - 95) / 90)) * min(1, (60 - y) / 60); z += e * 9 * (.45 + noise.noise(V((x * .011, y * .011, 3))))
        if y > 130: y += 6 * noise.noise(V((x * .021, 1, 5)))
        return V((x, y, z))
    for a, b in zip(xs, xs[1:]):
        for c, e in zip(ys, ys[1:]):
            if a >= -W and b <= W and c >= -D and e <= D: continue
            f.append(([P(a, c), P(b, c), P(b, e), P(a, e)], "Sand1" if c < 138 else "Sand2", UP))
        # the line of foam lies on the water where the sand meets it
        n = 3
        for i in range(n):
            g = lambda t, k: V((a + (b - a) * t, 153 + 6 * noise.noise(V(((a + (b - a) * t) * .021, 1, 5))) + k + .9 * noise.noise(V(((a + (b - a) * t) * .13, k, 2))), -5.93))
            f.append(([g(i / n, -.4), g((i + 1) / n, -.4), g((i + 1) / n, 2.0), g(i / n, 2.0)], "Foam", UP))
    skin(p, f, 40)
    for side in range(4):
        R = M.Rotation(side * math.pi / 2, 4, "Z"); hx, hy = (W - .9, D - .9) if side % 2 == 0 else (D - .9, W - .9)
        for a, b in ((-hy, -4.5), (4.5, hy)):
            n = max(1, round((b - a) / 10))
            for i in range(n):
                y0, y1 = a + (b - a) * i / n, a + (b - a) * (i + 1) / n; p.box((hx - .3, y0 + .5, -.1), (hx + .3, y1 - .5, .75), "Concrete2", 0, R); p.box((hx - .4, y0 + .4, .72), (hx + .4, y1 - .4, .95), "White", 0, R)
                if i or a > 0: p.box((hx - .5, y0 - .5, -.1), (hx + .5, y0 + .5, 1.25), "Concrete1", .06, R, seg=1)
            if b < 0: p.box((hx - .5, b - .5, -.1), (hx + .5, b + .5, 1.25), "Concrete1", .06, R, seg=1)
        p.box((hx - .55, hy - .55, -.1), (hx + .55, hy + .55, 1.35), "Concrete1", .06, R, seg=1)
        for k in range(3): p.box((hx + .9 + k * .6, -4, -1.4), (hx + 1.5 + k * .6, 4, -.3 - k * .27), "Concrete1", 0, R)
    return p


floor().done(); barrier(); tyres(); stand(); light().done(); flag().done(); booth().done(); gate().done(); tent("TentRed", 6, 8, "Red", "White").done(); tent("TentBlue", 4, 5.6, "Blue", "White", 10).done(); tent("BigTop", 13, 15, "Yellow", "Red", 16).done()
wheel().done(); truck().done(); pile().done(); van().done(); water().done(); trees(); land().done(); shore().done()
names = [o.name for o in bpy.data.objects if o.type == "MESH"]
for n in names: bpy.data.objects[n].data.calc_loop_triangles()
print("PROPS", " ".join(f"{n}:{len(bpy.data.objects[n].data.loop_triangles)}" for n in names)); kit.export(names, OUT)
