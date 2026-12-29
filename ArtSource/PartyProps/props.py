"""Small things several modes put up, where a bare box or drum stood -> Assets/_Game/Art/PartyProps/PartyProps.fbx.

  blender -b --factory-startup -P props.py

Every piece has its origin at the middle of the box or drum it replaces, x and y across, z up, at that shape's own size
(PartyProps.Wear puts it on; the ones named "unit" fill a cube one metre wide). No words: the game writes them.
"""
import sys, os, math, random, bpy, bmesh
from mathutils import noise
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "..", "_lib"))
import shape_kit as kit
from shape_kit import Part, V, M, skin, UP

OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "PartyProps", "PartyProps.fbx"))
kit.setup("PP_", {n: ((.5, .5, .5), 0, .6) for n in ("White", "Black", "Steel", "Iron", "Rubber", "Red", "Yellow", "Green", "Blue", "Brass", "Timber1", "Timber2", "Concrete1", "Concrete2", "Rock1", "Rock2",
                                                    "Grass", "Leaf", "Petal1", "Petal2", "Hull", "Truss", "Rope", "Orange", "Purple", "Glow")}, ("Glow",))
rng = random.Random(77)
X, Y = V((1, 0, 0)), V((0, 1, 0))


def rod(p, a, b, r, paint, sides=10): p.tube([a, b], r, paint, sides)


# ---- the derby's repair kit: a mechanic's case with a spanner on every side

def spanner(p, at, u, v, n, s, paint):
    """a flat spanner lying in the plane u, v, out along n"""
    pts = [(-.10, -.34), (.10, -.34), (.10, .2)]
    pts += [(.24, .3), (.24, .52), (.1, .62), (.1, .42), (-.1, .42), (-.1, .62), (-.24, .52), (-.24, .3), (-.10, .2)]
    at = V(at); f = [at + (u * x + v * y) * s for x, y in pts]; bm = bmesh.new(); a = [bm.verts.new(q) for q in f]; b = [bm.verts.new(q + n * .035) for q in f]; k = len(f)
    bm.faces.new(a); bm.faces.new(b)
    for i in range(k): bm.faces.new((a[i], a[(i + 1) % k], b[(i + 1) % k], b[i]))
    p.take(bm, paint)
    ring = [at + (u * math.cos(t) * .2 + v * (math.sin(t) * .2 - .44)) * s for t in (2 * math.pi * i / 12 for i in range(13))]; p.tube(ring, .075 * s, paint, 6, False)


def repairkit():
    p = Part("RepairKit"); p.box((-.8, -.8, -.5), (.8, .8, .12), "White", .09); p.box((-.8, -.8, .15), (.8, .8, .5), "White", .09); p.box((-.76, -.76, .08), (.76, .76, .2), "Black", 0)
    for s in (-1, 1):
        for a in (0, 1):
            lo = (s * .74, -.34, -.42) if a else (-.34, s * .74, -.42); hi = (s * .83, .34, .42) if a else (.34, s * .83, .42)
            p.box([min(q, r) for q, r in zip(lo, hi)], [max(q, r) for q, r in zip(lo, hi)], "Green", .02, seg=1)
            n = (X if a else Y) * s; spanner(p, n * .83 + V((0, 0, .02)), UP.cross(n), UP, n, .62, "White")
        for t in (-.6, .6): p.box((t - .1, min(s * .78, s * .86), .02), (t + .1, max(s * .78, s * .86), .28), "Steel", .02, seg=1)
    p.box((-.36, -.36, .46), (.36, .36, .52), "Green", .02, seg=1); spanner(p, (0, 0, .52), X, Y, UP, .6, "White")
    for x in (-.8, .8):
        for y in (-.8, .8):
            for z in (-.5, .5): sx, sy, sz = (1 if q > 0 else -1 for q in (x, y, z)); lo, hi = zip(*[sorted((q - w * .2, q + w * .012)) for q, w in ((x, sx), (y, sy), (z, sz))]); p.box(lo, hi, "Steel", .07)
    return p


# ---- what the drones drop

def drops():
    p = Part("OilDrum"); r = .5
    p.lathe([(0, -.7), (.44, -.7), (.44, -.67), (.5, -.7), (.5, -.62), (.47, -.6), (.47, -.27), (.5, -.24), (.5, -.2), (.47, -.17), (.47, .17), (.5, .2), (.5, .24), (.47, .27), (.47, .6), (.5, .62), (.5, .7), (.44, .7), (.44, .67), (0, .67)], "Iron", 20, axis="z")
    p.lathe([(.472, -.15), (.485, -.13), (.485, .13), (.472, .15)], "Yellow", 20, axis="z")
    for k in range(4): a = k * math.pi / 2; d = V((math.cos(a), math.sin(a), 0)); p.beam(d * .49 - UP * .1 + d.cross(UP) * .1, d * .49 + UP * .1 - d.cross(UP) * .1, .08, .012, "Black", 0, d)
    p.lathe([(.09, .66), (.09, .73), (0, .73)], "Steel", 8, (.27, 0, 0), "z"); p.lathe([(.05, .66), (.05, .71), (0, .71)], "Steel", 8, (-.3, .05, 0), "z"); p.done()
    p = Part("ShockCharge"); p.box((-.42, -.42, -.42), (.42, .42, .42), "Purple", .1)
    for s in (-1, 1):
        for a in range(3):
            n = V([s if i == a else 0 for i in range(3)]); u = V([1 if i == (a + 1) % 3 else 0 for i in range(3)]); v = n.cross(u)
            p.lathe([(0, .42), (.27, .42), (.24, .5), (0, .5)] if s > 0 else [(0, -.42), (.27, -.42), (.24, -.5), (0, -.5)], "Glow", 8, axis="xyz"[a])
            p.lathe([(.27, s * .4), (.34, s * .4), (.34, s * .47), (.27, s * .47), (.27, s * .4)], "Black", 8, axis="xyz"[a])
    for x in (-1, 1):
        for y in (-1, 1):
            for z in (-1, 1): lo, hi = zip(*[sorted((q * .27, q * .47)) for q in (x, y, z)]); p.box(lo, hi, "Steel", .05, seg=1)
    p.done()
    p = Part("Tyre"); t = .275
    p.lathe([(.38, -t * .7), (.5, -t), (.66, -t), (.73, -t * .72), (.75, -t * .3), (.75, t * .3), (.73, t * .72), (.66, t), (.5, t), (.38, t * .7), (.38, -t * .7)], "Rubber", 24, axis="z")
    for k in range(20):
        a = 2 * math.pi * k / 20
        for s in (-1, 1): d = V((math.cos(a + s * .04), math.sin(a + s * .04), 0)); p.beam(d * .745 + UP * s * .03, d * .715 + UP * s * .25, .13, .05, "Black", 0, d)
    p.lathe([(.505, t - .005), (.6, t - .005), (.6, t + .012), (.505, t + .012)], "Black", 24, axis="z"); p.lathe([(.505, -t + .005), (.6, -t + .005), (.6, -t - .012), (.505, -t - .012)], "Black", 24, axis="z"); p.done()


# ---- red light: the quarter flag, the museum's boards

def cloth(p, w, h, nx, nz, z0, paint, wave=.12, x0=0.0, thick=.03, wind=5.2):
    """hanging from its left edge, paint(i, k) for its squares"""
    P = lambda i, k: V((x0 + w * i / nx, math.sin(i / nx * wind) * wave * (i / nx) ** .7, z0 + h * k / nz - .06 * (i / nx) ** 2)); f = []
    for i in range(nx):
        for k in range(nz):
            q = [P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1)]; n = (q[1] - q[0]).cross(q[3] - q[0]).normalized()
            for s in (-1, 1): f.append(([v + n * s * thick / 2 for v in q], paint(i, k), n * s))
    skin(p, f, 40)


def checkpoint():
    p = Part("Checkpoint"); rod(p, (0, 0, -2), (0, 0, 2.02), .11, "Iron", 10); p.box((-.26, -.26, -2), (.26, .26, -1.86), "Iron", .03, seg=1); p.lathe([(0, 1.98), (.17, 1.98), (.2, 2.08), (.13, 2.24), (0, 2.28)], "Yellow", 10, axis="z")
    for z in (1.0, 1.9): p.lathe([(.11, z - .05), (.15, z - .05), (.15, z + .05), (.11, z + .05)], "Yellow", 10, axis="z")
    cloth(p, 2.1, 1.0, 8, 4, .96, lambda i, k: "White" if (i // 1 + k) % 2 else "Black", .14, .1); return p


def boards():
    """museum: a cloth in a brass frame; the words go just off its front, so nothing but the frame comes forward"""
    for name, w, h, paint in (("BoardGreen", 9, 1.8, "Green"), ("BoardBlue", 9, 1.8, "Blue"), ("BoardOchre", 9, 1.8, "Orange"), ("BoardRed", 24, 2.6, "Red")):
        p = Part(name); x, z = w / 2, h / 2; p.box((-x, -.07, -z), (x, .07, z), paint, 0)
        for s in (-1, 1):
            p.box((-x - .1, -.12, s * z - .09), (x + .1, .12, s * z + .09), "Brass", .03, seg=1); p.box((s * x - .09, -.12, -z), (s * x + .09, .12, z), "Brass", .03, seg=1)
            for e in (-1, 1): p.box((s * x - .2, -.14, e * z - .2), (s * x + .2, .14, e * z + .2), "Brass", .05, seg=1)
            for y in (-1, 1): p.box((-x + .22, min(y * .07, y * .085), s * (z - .24) - .025), (x - .22, max(y * .07, y * .085), s * (z - .24) + .025), "Brass", 0)
        p.done()
    p = Part("BrassRod"); rod(p, (0, 0, -.5), (0, 0, .5), .055, "Brass", 8); p.done()
    p = Part("BrassCuff"); p.lathe([(0, -.12), (.13, -.12), (.16, 0), (.09, .16), (0, .16)], "Brass", 10, axis="z"); p.done()


# ---- a savanna fork

def fork():
    for name, s, paint in (("ForkLeft", -1, "Green"), ("ForkRight", 1, "Red")):
        p = Part(name); w, h = 5.5, 1.5
        for k in range(4):
            z0 = -h + k * h / 2; j = rng.uniform(-.05, .05); inner = -w + abs(j); m = abs(z0 + h / 4) / h; tip = w - .15 - m * 1.35
            p.plate([(s * inner, z0 + .02), (s * (tip - (.35 if k < 2 else -.35) * 1), z0 + .02), (s * (tip + (.35 if k < 2 else -.35) * 1), z0 + h / 2 - .02), (s * inner, z0 + h / 2 - .02)][::s], -.1 + rng.uniform(0, .015), .1, paint, .02)
        for x in (-3.6, 2.6): p.box((s * x - .14, .08, -h - .08), (s * x + .14, .24, h + .08), "Timber2", .02, seg=1)
        for x in (-3.6, 2.6):
            for z in (-.75, .75): p.lathe([(0, -.13), (.07, -.13), (.07, -.09)], "Iron", 6, (s * x, 0, z))
        p.done()
    p = Part("ForkPost"); p.beam((0, 0, -3.4), (.05, 0, 3.4), .46, .3, "Timber1", .05); p.lathe([(.3, -2.3), (.33, -2.25), (.33, -2.1), (.3, -2.05)], "Rope", 8, axis="z")
    p.lathe([(0, 3.36), (.34, 3.36), (.3, 3.52), (0, 3.6)], "Timber2", 6, axis="z")
    for k in range(5): a = k * 1.3; p.box((math.cos(a) * .42 - .2, math.sin(a) * .35 - .18, -3.45), (math.cos(a) * .42 + .2, math.sin(a) * .35 + .18, -3.45 + rng.uniform(.25, .45)), rng.choice(("Rock1", "Rock2")), .07, seg=1)
    p.done()


# ---- suburb: a goal, a flag, the roundabout's island; tokyo's sign post

def suburb():
    p = Part("Goal"); r = .075   # along y, its mouth to -x... the net falls away to +x
    for s in (-1, 1): rod(p, (0, s * 3.5, -1.5), (0, s * 3.5, 1.5), r, "White", 8); rod(p, (0, s * 3.5, 1.46), (.7, s * 3.5, 1.4), .04, "White", 6); rod(p, (.7, s * 3.5, 1.4), (1.6, s * 3.5, -1.45), .04, "White", 6); rod(p, (0, s * 3.5, -1.45), (1.6, s * 3.5, -1.45), .04, "White", 6)
    rod(p, (0, -3.57, 1.5), (0, 3.57, 1.5), r, "White", 8); rod(p, (1.6, -3.5, -1.45), (1.6, 3.5, -1.45), .04, "White", 6); rod(p, (.7, -3.5, 1.4), (.7, 3.5, 1.4), .03, "White", 6)
    for k in range(1, 14): y = -3.5 + k * .5; p.beam((.7, y, 1.4), (1.6, y, -1.45), .025, .025, "White", 0, Y)
    for k in range(1, 6): t = k / 6; p.beam((.7 + .9 * t, -3.5, 1.4 - 2.85 * t), (.7 + .9 * t, 3.5, 1.4 - 2.85 * t), .025, .025, "White", 0, X)
    p.done()
    p = Part("Flagpole"); p.lathe([(.16, -6), (.15, -5.4), (.08, 5.8), (.0, 5.82)], "White", 10, axis="z"); p.lathe([(0, 5.74), (.12, 5.76), (.2, 5.92), (.12, 6.08), (0, 6.12)], "Brass", 10, axis="z")
    p.lathe([(.55, -6), (.55, -5.8), (.4, -5.7), (.17, -5.66), (.17, -5.6)], "Concrete1", 12, axis="z"); p.done()
    p = Part("SchoolFlag"); cloth(p, 2.5, 1.5, 10, 5, -.75, lambda i, k: "White" if k == 2 else "Blue", .16, -1.25, .04); p.done()
    # the island: 15.8 m across, low enough for its own unseen box
    p = Part("RoundIsland"); n = 36
    for k in range(n):
        a0, a1 = 2 * math.pi * (k + .02) / n, 2 * math.pi * (k + .98) / n; R0, R1 = 7.9, 7.35; q = lambda r, a, z: V((math.cos(a) * r, math.sin(a) * r, z)); paint = "White" if k % 2 else "Black"
        skin(p, [([q(R0, a0, -.2), q(R0, a1, -.2), q(R0 - .06, a1, .16), q(R0 - .06, a0, .16)], paint, q(1, (a0 + a1) / 2, 0)), ([q(R0 - .06, a0, .16), q(R0 - .06, a1, .16), q(R1, a1, .2), q(R1, a0, .2)], paint, UP)])
    p.lathe([(7.36, .14), (7.2, .2), (5.6, .42), (4.4, .5), (1.6, .72), (0, .74)], "Grass", 36, axis="z", angle=60)
    p.lathe([(4.45, .4), (4.45, .66), (4.15, .66), (4.15, .5)], "Concrete2", 36, axis="z"); p.lathe([(2.55, .5), (2.55, .74), (2.8, .74), (2.8, .5)], "Concrete2", 36, axis="z"); p.lathe([(4.2, .58), (2.75, .68)], "Timber2", 36, axis="z")
    for k in range(34):
        a = 2 * math.pi * k / 34; r = 3.1 + .7 * (k % 2); c = V((math.cos(a) * r, math.sin(a) * r, .62)); bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=1, radius=.36)
        for v in bm.verts: v.co = c + V((v.co.x, v.co.y, max(-.05, v.co.z * .75))) * rng.uniform(.9, 1.1)
        p.take(bm, ("Petal1", "Leaf", "Petal2")[k // 2 % 3] if k % 2 == 0 else "Leaf")
    p.done()
    p = Part("SignPost"); rod(p, (0, 0, -1.1), (0, 0, 1.1), .1, "Steel", 10); p.lathe([(.3, -1.1), (.3, -1), (.14, -.94), (.1, -.94)], "Concrete2", 10, axis="z")
    for z in (.7, 1.0): p.box((-.16, -.14, z - .04), (.16, .14, z + .04), "Iron", .02, seg=1)
    p.done()


# ---- ropes and rods that hang something: one metre, drawn out to length

def hangers():
    p = Part("Cable")   # two strands turned round each other, each end in a socket (Cuff)
    for s in (0, math.pi): p.tube([(math.cos(s + k * .785) * .045, math.sin(s + k * .785) * .045, -.5 + k / 16) for k in range(17)], .05, "Iron", 5)
    p.done()
    p = Part("Cuff"); p.lathe([(0, -.22), (.12, -.22), (.14, -.1), (.1, .2), (0, .2)], "Steel", 8, axis="z"); p.done()
    p = Part("Chain"); L = 2.8; n = 9; each = L / n
    for k in range(n):
        z = -L / 2 + (k + .5) * each; u = X if k % 2 else Y; h = each * .5 - .01
        p.tube([V((0, 0, z)) + u * (math.cos(t) * .11) + UP * (math.sin(t) * h + (.05 if math.sin(t) > .1 else -.05 if math.sin(t) < -.1 else 0)) for t in (2 * math.pi * i / 10 for i in range(11))], .038, "Iron", 5, False)
    p.done()
    p = Part("RailHook"); p.box((-.2, -.28, .2), (.2, .28, .42), "Yellow", .04, seg=1)
    for s in (-1, 1): p.lathe([(0, s * .29), (.13, s * .29), (.13, s * .39), (0, s * .39)], "Steel", 10, (0, 0, .34), "x")
    rod(p, (0, 0, -.1), (0, 0, .24), .06, "Steel", 8); p.lathe([(.17, -.05), (.17, .05), (.1, .05), (.1, -.05), (.17, -.05)], "Steel", 12, (0, 0, -.24)); p.lathe([(0, -.45), (.34, -.45), (.24, -.36), (0, -.34)], "Steel", 10, axis="z"); p.done()
    p = Part("Strut"); rod(p, (0, 0, -.5), (0, 0, .5), .5, "Steel", 12); p.done()   # unit: a round bar as wide as its box
    p = Part("BoardPost"); rod(p, (0, 0, -2), (0, 0, 2), .11, "Steel", 12); p.lathe([(.26, -2), (.26, -1.9), (.12, -1.84)], "Iron", 12, axis="z")
    for z in (-1.0, -.7): p.lathe([(.11, z), (.125, z), (.125, z + .15), (.11, z + .15)], "Yellow", 12, axis="z")
    p.done()
    p = Part("HoistMast")   # both rails of the site hoist, 2.6 m apart along y, 38 high
    for s in (-1.3, 1.3): p.box((-.12, s - .12, -19), (.12, s + .12, 19), "Iron", 0)
    for k in range(20): z = -18 + k * 1.9; p.box((-.06, -1.3, z - .07), (.06, 1.3, z + .07), "Yellow" if k % 4 == 0 else "Iron", 0)
    for k in range(19): z = -18 + k * 1.9; s = 1 if k % 2 else -1; p.beam((0, -1.25 * s, z), (0, 1.25 * s, z + 1.9), .09, .07, "Iron", 0, X)
    p.done()


# ---- the bomb yards

def bombs():
    p = Part("BombCap"); p.lathe([(1.0, -.4), (1.0, .18), (.9, .3), (.62, .3), (.62, .4), (.3, .4), (.22, .32)], "Steel", 24, axis="z")
    for k in range(10): a = 2 * math.pi * k / 10; p.lathe([(0, .3), (.09, .3), (.09, .38), (0, .38)], "Iron", 6, (math.cos(a) * .76, math.sin(a) * .76, 0), "z", angle=20)
    for k in range(20): a = 2 * math.pi * (k + .5) / 20; d = V((math.cos(a), math.sin(a), 0)); p.beam(d * .99 - UP * .3, d * .99 + UP * .1, .12, .07, "Iron", 0, d)
    p.done()
    p = Part("Fuse")
    for s in range(3): p.tube([(math.cos(s * 2.094 + k * .5) * .09 + math.sin(k * .22) * .0, math.sin(s * 2.094 + k * .5) * .09, -1.5 + k * 3 / 24) for k in range(25)], .1, "Rope", 6)
    p.lathe([(.2, 1.36), (.2, 1.5), (0, 1.5)], "Black", 10, axis="z"); p.done()
    # the quarry's powder store: 12 x 3.2 x 7, its door on -y
    p = Part("Magazine"); p.box((-6, -3.5, -1.6), (6, 3.5, 1.3), "Concrete2", .05, seg=1); p.box((-6.04, -3.54, -1.62), (6.04, 3.54, -1.15), "Concrete1", .05, seg=1)
    kit.drawn(p, [(x * 6.35, 1.25 + (1 - x * x) * .75) for x in (1, .75, .5, .25, 0, -.25, -.5, -.75, -1)] + [(-6.35, 1.05), (6.35, 1.05)], -3.85, 3.85, "Concrete1")
    for x in (-5.6, -3.6, 3.6, 5.6): p.box((x - .3, -3.8, -1.6), (x + .3, -3.4, 1.2), "Concrete1", .05, seg=1)
    for x in (-4.6, 4.6):
        p.box((x - .5, -3.56, .1), (x + .5, -3.48, .7), "Black", 0)
        for k in range(4): p.beam((x - .55, -3.58, .18 + k * .16), (x + .55, -3.58, .18 + k * .16), .1, .05, "Steel", 0, Y)
    p.box((-1.75, -3.9, -1.6), (-1.3, -3.45, 1.15), "Yellow", .04, seg=1); p.box((1.3, -3.9, -1.6), (1.75, -3.45, 1.15), "Yellow", .04, seg=1); p.box((-1.75, -3.9, .95), (1.75, -3.45, 1.35), "Yellow", .04, seg=1)
    for s in (-1, 1):
        lo, hi = sorted((s * .03, s * 1.27)); p.box((lo, -3.66, -1.55), (hi, -3.5, .95), "Red", .02, seg=1)
        for z in (-1.1, .5): lo, hi = sorted((s * .5, s * 1.3)); p.box((lo, -3.72, z - .08), (hi, -3.64, z + .08), "Iron", .015, seg=1)
        p.tube([(s * .16, -3.67, -.5), (s * .16, -3.78, -.45), (s * .16, -3.78, -.05), (s * .16, -3.67, 0)], .035, "Steel", 6)
    p.beam((-.7, -3.74, -.72), (.7, -3.74, -.72), .16, .08, "Iron", .015, Y)
    for x in (-3, 0, 3): p.lathe([(.22, 1.6), (.22, 2.2), (.36, 2.24), (.36, 2.36), (0, 2.48)], "Steel", 10, (x, 1.2, 0), "z")
    for x, y in ((-6, 3.4), (6, 3.4)): rod(p, (x, y, -1.6), (x, y, 4.2), .07, "Iron", 6); p.lathe([(.07, 4.2), (.13, 4.25), (0, 4.8)], "Brass", 6, (x, y, 0), "z")
    p.done()
    for k in range(3): boulder(f"Stone{k}", 40 + k, 1, .5, 1, ("Rock1", "Rock2"))


def boulder(name, seed, w, h, d, paints, flat=False):
    """unit: a broken stone filling its box"""
    r = random.Random(seed); bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=.5); o = V((seed * 3.1, 0, 0))
    planes = [(V((r.uniform(-1, 1), r.uniform(-1, 1), r.uniform(-1, 1))).normalized(), r.uniform(.34, .44)) for _ in range(11)]
    for v in bm.verts:
        for n, c in planes:
            e = v.co.dot(n) - c
            if e > 0: v.co -= n * e
        v.co *= 1 + .12 * noise.noise(v.co * 4 + o)
    lo = [min(v.co[i] for v in bm.verts) for i in range(3)]; hi = [max(v.co[i] for v in bm.verts) for i in range(3)]
    for v in bm.verts: v.co = V([(v.co[i] - lo[i]) / (hi[i] - lo[i]) - .5 for i in range(3)])
    p = Part(name); p.take(bm, paints[seed % 2], angle=24); p.done()


# ---- what comes up out of a floor

def hazards():
    # unit: the top half of a squashed ball, slabs of the floor lifted and broken open; its lower half is under the floor
    p = Part("Riser"); f = []; rings = ((0, .5), (.36, .47), (.72, .36), (1.08, .2), (1.4, .06)); S = 10
    P = lambda t, a, k=1.0: V((math.cos(a) * math.cos(t) * .5 * k, math.sin(a) * math.cos(t) * .5 * k, math.sin(t) * .5 * k))
    lat = [-.5, 0, .42, .84, 1.2]
    for i in range(4):
        n = (12, 12, 8, 5)[i]; off = i * .37
        for k in range(n):
            a0, a1 = off + 2 * math.pi * (k + .04) / n, off + 2 * math.pi * (k + .96) / n; t0, t1 = lat[i] + .03, lat[i + 1] - .02; lift = 1 - rng.uniform(0, .03); steps = 2
            for j in range(steps):
                b0, b1 = a0 + (a1 - a0) * j / steps, a0 + (a1 - a0) * (j + 1) / steps; paint = "Concrete1" if (k * 3 + i) % 5 else "Concrete2"
                f.append(([P(t0, b0, lift), P(t0, b1, lift), P(t1, b1, lift), P(t1, b0, lift)], paint, P((t0 + t1) / 2, (b0 + b1) / 2)))
    cap = [P(1.23, 2 * math.pi * k / 10, .99) for k in range(10)]; f.append((cap, "Concrete2", UP)); skin(p, f, 12)
    p.lathe([(.5 * math.cos(t) * .94, .5 * math.sin(t) * .94) for t in (-.5, 0, .3, .6, .9, 1.2, 1.5707)], "Black", 24, axis="z")
    p.done()
    # unit: a steel beam, chevrons down both sides, a rubber lip along its top
    p = Part("Bar"); p.box((-.44, -.5, -.5), (.44, .5, .4), "Yellow", 0); n = 12
    for s in (-1, 1):
        f = []
        for k in range(n):
            if k % 2: continue
            y0, y1 = -.5 + k / n, -.5 + (k + 1) / n; g = 1 / n if s > 0 else 1 / n; f.append(([V((s * .46, y0, -.42)), V((s * .46, y1, -.42)), V((s * .46, min(.5, y1 + g), .32)), V((s * .46, min(.5, y0 + g), .32))], "Black", X * s))
        skin(p, f); p.box((min(s * .4, s * .5), -.5, .32), (max(s * .4, s * .5), .5, .42), "Steel", 0); p.box((min(s * .4, s * .5), -.5, -.5), (max(s * .4, s * .5), .5, -.42), "Steel", 0); p.box((-.5, min(s * .485, s * .5), -.5), (.5, max(s * .485, s * .5), .46), "Steel", 0)
    p.box((-.36, -.49, .38), (.36, .49, .5), "Rubber", 0); p.done()


# ---- the space station's masts and struts

def station():
    p = Part("StationStrut"); L, r = 1, .5   # 1.1 x 1.1, seventy long: along y
    H = 35; p.tube([(0, -H, 0), (0, H, 0)], .42, "Truss", 10)
    for y, w in ((-H, 1), (H, 1)): s = 1 if y < 0 else -1; p.lathe([(0, y), (.75, y), (.75, y + s * .5), (.55, y + s * 1.4), (.42, y + s * 1.6)], "Hull", 10)
    for k in range(-4, 5): p.lathe([(.42, k * 7 - .35), (.55, k * 7 - .3), (.55, k * 7 + .3), (.42, k * 7 + .35)], "Hull" if k % 2 else "Orange", 10)
    p.tube([(.0, -H + 1, .5), (0, H - 1, .5)], .07, "Iron", 5); p.done()
    p = Part("WingMast"); h = 8.5   # 1.4 x 1.4 x 17
    for x in (-.5, .5):
        for y in (-.5, .5): p.box((x - .11, y - .11, -h), (x + .11, y + .11, h), "Truss", 0)
    for k in range(9):
        z = -h + k * 2 * h / 8; p.box((-.6, -.6, z - .09), (.6, .6, z + .09), "Hull", 0)
        if k < 8:
            for n, u in ((X, Y), (-X, -Y), (Y, -X), (-Y, X)): s = 1 if k % 2 else -1; p.beam(n * .5 - u * .45 * s + UP * (z + .1), n * .5 + u * .45 * s + UP * (z + 2 * h / 8 - .1), .12, .08, "Truss", 0, n)
    p.box((-.95, -.95, -h - .1), (.95, .95, -h + .5), "Hull", .1, seg=1); p.box((-.95, -.95, h - .5), (.95, .95, h), "Hull", .1, seg=1); p.box((-.28, -.28, -h), (.28, .28, h), "Hull", 0); p.done()
    p = Part("StationPylon"); h = 3.75   # 2.4 x 2.4 x 7.5
    p.lathe([(1.2, -h), (1.2, -h + .5), (.85, -h + .9), (.72, -h + 1.4), (.72, h - 1.6), (.95, h - 1), (1.2, h - .6), (1.2, h)], "Hull", 12, axis="z")
    p.lathe([(.73, -.5), (.86, -.4), (.86, .4), (.73, .5)], "Orange", 12, axis="z")
    for k in range(4): a = math.pi / 4 + k * math.pi / 2; d = V((math.cos(a), math.sin(a), 0)); p.beam(d * 1.15 - UP * (h - .4), d * .7 + UP * .4, .26, .3, "Truss", .03, d)
    p.done()
    p = Part("ArmStand"); h = 3   # 5 x 5 x 6
    p.box((-2.5, -2.5, -h), (2.5, 2.5, -h + .7), "Hull", .15); p.lathe([(1.9, -h + .7), (1.9, -h + 1.1), (1.35, -h + 1.6), (1.2, 1.6), (1.7, 2.1), (2.2, 2.3), (2.2, h), (0, h)], "Hull", 16, axis="z")
    p.lathe([(1.24, -.6), (1.4, -.5), (1.4, .5), (1.24, .6)], "Orange", 16, axis="z")
    for k in range(4): a = math.pi / 4 + k * math.pi / 2; d = V((math.cos(a), math.sin(a), 0)); p.beam(d * 2.7 - UP * 2.4, d * 1.3 + UP * .9, .5, .45, "Truss", .05, d); p.lathe([(0, -h + .7), (.22, -h + .7), (.22, -h + .85), (0, -h + .85)], "Iron", 6, tuple(d * 3.0), "z", angle=20)
    for k in range(3): p.tube([(1.3 + k * .0, -.4 + k * .4, -2), (1.55, -.4 + k * .4, -.9), (1.45, -.4 + k * .4, 1.2), (1.75, -.4 + k * .4, 2.2)], .09, "Iron", 6)
    p.done()


def arena():
    # the colosseum's banner masts, 11 high
    p = Part("BannerMast"); p.lathe([(.24, -5.5), (.2, -4.9), (.13, 5.2), (0, 5.2)], "Timber1", 10, axis="z")
    for z in (-3.6, -1, 1.6, 4.2): p.lathe([(.13, z - .12), (.24, z - .1), (.24, z + .1), (.13, z + .12)], "Brass", 10, axis="z")
    p.box((-.4, -.4, -5.5), (.4, .4, -5.1), "Concrete1", .06, seg=1); p.beam((-1.35, 0, 5.25), (1.35, 0, 5.25), .16, .16, "Timber2", .02)
    for x in (-1.4, 1.4): p.lathe([(0, x - .09), (.15, x - .06), (.15, x + .06), (0, x + .09)], "Brass", 8, (0, 0, 5.25), "x")
    p.lathe([(.1, 5.2), (.24, 5.36), (.16, 5.5), (.0, 6.05)], "Brass", 8, axis="z"); p.done()
    # the skate park's corner piers, 1.4 x 1.4 x 3.8; tiles on all four faces
    p = Part("SkatePier"); p.box((-.7, -.7, -1.9), (.7, .7, 1.6), "Concrete1", .06); p.box((-.8, -.8, 1.55), (.8, .8, 1.9), "Concrete2", .07); p.box((-.76, -.76, -1.9), (.76, .76, -1.5), "Concrete2", .05, seg=1)
    tiles = ("Blue", "Yellow", "Orange", "Green", "White"); f = []
    for i, (n, u) in enumerate(((X, Y), (-X, -Y), (Y, -X), (-Y, X))):
        for a in range(4):
            for b in range(3): o = n * .712 + u * (-.56 + a * .28) + UP * (.55 + b * .28); f.append(([o + u * .015 + UP * .015, o + u * .265 + UP * .015, o + u * .265 + UP * .265, o + u * .015 + UP * .265], tiles[(a * 2 + b * 3 + i) % 5], n))
        lo = n * .69 - u * .6 + UP * .5; hi = n * .71 + u * .6 + UP * 1.44; p.box([min(q, r) for q, r in zip(lo, hi)], [max(q, r) for q, r in zip(lo, hi)], "Concrete2", 0)
    skin(p, f); p.lathe([(.3, 1.9), (.42, 2.05), (.48, 2.3), (.36, 2.58), (0, 2.7)], "White", 14, axis="z"); p.done()


def flyer():
    # unit-less: 1.8 x 5 x .6, a wedge of a car drawn in one light colour, nose to +y
    p = Part("Flyer"); kit.drawn(p, [(-.9, -.12), (-.62, -.3), (.62, -.3), (.9, -.12), (.86, .02), (.5, .1), (.36, .3), (-.36, .3), (-.5, .1), (-.86, .02)], -2.4, 1.2, "Glow")
    bm = bmesh.new(); a = [bm.verts.new(c) for c in ((-.9, 1.2, -.12), (-.62, 1.2, -.3), (.62, 1.2, -.3), (.9, 1.2, -.12), (.5, 1.2, .1), (-.5, 1.2, .1))]; b = [bm.verts.new(c) for c in ((-.45, 2.5, -.18), (.45, 2.5, -.18))]
    bm.faces.new((a[0], a[1], b[0])); bm.faces.new((a[1], a[2], b[1], b[0])); bm.faces.new((a[2], a[3], b[1])); bm.faces.new((a[3], a[4], a[5], a[0], b[0], b[1])); bm.faces.new(a); p.take(bm, "Glow")
    for s in (-1, 1): lo, hi = sorted((s * .6, s * .9)); p.box((lo, -2.5, -.1), (hi, -1.5, .26), "Glow", 0)
    p.done()


repairkit().done(); drops(); checkpoint().done(); boards(); fork(); suburb(); hangers(); bombs(); hazards(); station(); arena(); flyer()
names = [o.name for o in bpy.data.objects if o.type == "MESH"]
for n in names: bpy.data.objects[n].data.calc_loop_triangles()
print("PROPS", " ".join(f"{n}:{len(bpy.data.objects[n].data.loop_triangles)}" for n in names)); kit.export(names, OUT)
