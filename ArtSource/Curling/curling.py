"""Car curling's sheet and what stands round it -> Assets/_Game/Art/Curling/Curling.fbx.

  blender -b --factory-startup -P curling.py

Measures are CurlingMode's: the origin on the middle of the release line, the house down +y, the ice at 0, the snow round it at -0.9.
The mode keeps its own plain boxes as colliders and lays these on them. No words anywhere: what has to be read is written by the game.
"""
import sys, os, math, random, bpy, bmesh
from mathutils import noise
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "..", "_lib"))
import shape_kit as kit
from shape_kit import Part, V, M, arc, bend, skin, flat, drawn, UP, FRONT

OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "Curling", "Curling.fbx"))
kit.setup("CU_", {
    "Ice": ((.8, .89, .96), 0, .15), "IceBand": ((.76, .86, .95), 0, .15), "IceSide": ((.33, .62, .85), 0, .3), "IceBlock": ((.5, .75, .92), 0, .3),
    "Blue": ((.02, .1, .6), 0, .4), "Red": ((.65, .03, .04), 0, .4), "White": ((.88, .88, .86), 0, .5), "Yellow": ((.95, .58, .02), 0, .5),
    "Green": ((.04, .5, .12), 0, .5), "Navy": ((.015, .03, .1), 0, .6), "Pad": ((.02, .1, .45), 0, .6), "Steel": ((.5, .52, .55), .4, .4),
    "Dark": ((.02, .02, .025), 0, .8), "Granite": ((.2, .22, .26), 0, .3), "GraniteDark": ((.07, .08, .1), 0, .3), "GranitePale": ((.42, .44, .48), 0, .5),
    "Asphalt": ((.06, .07, .09), 0, .8), "Concrete": ((.55, .53, .48), 0, .8), "Timber": ((.45, .22, .08), 0, .6), "Snow": ((.85, .91, .97), 0, .8),
    "Rock": ((.2, .22, .27), 0, .9), "Peak": ((.24, .3, .44), 0, .9), "PeakSnow": ((.85, .91, .97), 0, .9),
    "Cloth": ((.72, .04, .04), 0, .55), "ClothWhite": ((.88, .88, .86), 0, .55), "ClothBlue": ((.03, .14, .62), 0, .55)})
SHEET, END, LANE, START, DECK = 13, 80, 6.5, -52, -.9
HOUSE, RADIUS, HOG, BACK = 56, 12, 36, 68



def rings(p, spans, centre, n, up=True, lift=0):
    """painted rings side by side, none over another: (inner, outer, paint)"""
    c, out = V(centre), []
    at = (lambda r, t: c + V((math.cos(t) * r, math.sin(t) * r, lift))) if up else (lambda r, t: c + V((math.cos(t) * r, -lift, math.sin(t) * r)))
    for a, b, paint in spans:
        for k in range(n):
            s, t = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
            out.append(([at(a, s), at(b, s), at(b, t), at(a, t)] if a else [at(0, 0), at(b, s), at(b, t)], paint, UP if up else FRONT))
    skin(p, out)


def sheet():
    p = Part("Sheet"); w = SHEET + 1; band = 2 * w / 7
    for k in range(7): flat(p, [(-w + k * band, -w + (k + 1) * band, 0, END)], 0, "IceBand" if k % 2 else "Ice")   # the passes of the ice shaver
    p.box((-w, 0, -3.9), (w, END, -.02), "IceSide", .25)
    p.box((-w - .3, -.0, -5.1), (w + .3, END + .3, -3.9), "IceBlock", .3)
    rings(p, [(0, 1.5, "White"), (1.5, 4, "Red"), (4, 8, "White"), (8, RADIUS, "Blue"), (RADIUS, RADIUS + .3, "Navy")], (0, HOUSE, 0), 96, lift=.014)
    flat(p, [(-SHEET, SHEET, HOG - .45, HOG + .45), (-SHEET, SHEET, -.4, .4)], .024, "Yellow")
    flat(p, [(-SHEET, SHEET, BACK - .15, BACK + .15), (-SHEET, SHEET, HOUSE - .1, HOUSE + .1)], .024, "White")
    flat(p, [(-.1, .1, HOG + .45, HOUSE - .1), (-.1, .1, HOUSE + .1, BACK - .15)], .024, "White")
    flat(p, [(-.08, .08, .4, HOG - .45)], .02, "ClothBlue")
    return p


def lane():
    p = Part("Lane"); w = LANE + .5
    flat(p, [(-w, w, START, 0)], 0, "Asphalt"); p.box((-w, START, -4), (w, 0, -.02), "Concrete", .1)
    e = LANE - .6
    flat(p, [(s * e - .125, s * e + .125, START + .6, -.4) for s in (-1, 1)] + [(-e, e, -49.2, -48.8)], .02, "White")
    for s in (-1, 1):                                          # ploughed snow left along the boards
        rnd = random.Random(int(s) + 5); n = 60; row = [(START + .5 + (51 * k / n), rnd.uniform(.12, .38), rnd.uniform(.05, .13)) for k in range(n + 1)]; out = []
        for (a, wa, ha), (b, wb, hb) in zip(row, row[1:]):
            q = [V((s * LANE, a, ha)), V((s * LANE, b, hb)), V((s * (LANE - wb), b, .01)), V((s * (LANE - wa), a, .01))]; out.append((q, "Snow", V((-s, 0, 1))))
        skin(p, out, 60)
    return p


def bench():
    """where the waiting cars stand: sixteen bays, eight a row"""
    p = Part("Bench"); flat(p, [(-19, 19, -72, START)], 0, "Concrete"); p.box((-19, -72, -4), (19, START, -.02), "Concrete", .1)
    joints = [(x - .04, x + .04, -72, START) for x in (-9.5, 0, 9.5)] + [(-19, 19, y - .04, y + .04) for y in (-65.3, -58.7)]
    flat(p, joints, .008, "Rock")
    flat(p, [(x - .08, x + .08, c - 2.7, c + 2.7) for x in range(-16, 17, 4) for c in (-60, -66)], .018, "White")
    return p


def board(name, pad, cap):
    """four metres of rink boards along +y, a metre thick: padded panels, a kick strip, a rounded coping"""
    p = Part(name); w = .5
    p.box((-w + .06, 0, DECK), (w - .06, 4, 1.15), "White", 0)
    for s in (-1, 1):
        x = sorted((s * (w - .1), s * w))
        p.box((x[0], 0, 0), (x[1], 4, .26), "Yellow" if pad == "Pad" else "White", .02)
        for k in range(2): p.box((x[0], k * 2 + .02, .29), (x[1], k * 2 + 1.98, 1.16), pad, .07, seg=3)
    r = .16; drawn(p, [(-w - .06, 1.16)] + arc(-w - .06 + r, 1.36 - r, r, 180, 90, 4) + arc(w + .06 - r, 1.36 - r, r, 90, 0, 4) + [(w + .06, 1.16)], 0, 4, cap)
    p.box((-w - .075, -.05, 1.12), (w + .075, .05, 1.375), "Steel", .02)      # the joint to the length before it
    return p


def post(name, paint):
    p = Part(name); p.box((-.62, -.62, DECK), (.62, .62, 1.55), paint, .14, seg=3); p.box((-.68, -.68, 1.52), (.68, .68, 1.72), "White", .09, seg=3)
    return p


def bank(name, seed):
    """snow pushed up against the back of the boards (x from 0 out), four metres that join end to end"""
    p = Part(name); n, m = 8, 9; h = lambda u, v: max(0, (math.sin(min(1, u * 1.15 + .3) * math.pi) ** .8) * (1.05 + .75 * math.sin(math.pi * v) ** 2 * noise.noise((u * 2.2, v * 3.4, seed))))
    wide = lambda v: 2.3 + 1.1 * math.sin(math.pi * v) ** 2 * noise.noise((v * 3, seed, 4))
    g = [[V((wide(j / m) * i / n - .02, 4 * j / m, DECK + (h(i / n, j / m) if i < n else -.05))) for i in range(n + 1)] for j in range(m + 1)]
    skin(p, [([g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]], "Snow", UP) for j in range(m) for i in range(n)], 50); return p


def rock(name, hx, hy, power, top, levels, tip, seed, n):
    """a floating rock with snow on it: rings (depth, share of the width), rough strata, snow left on the ledges"""
    p = Part(name); rnd = random.Random(seed); out = []
    def edge(t, k):
        c, s = math.cos(t), math.sin(t); return V((hx * math.copysign(abs(c) ** (2 / power), c) * k, hy * math.copysign(abs(s) ** (2 / power), s) * k, 0))
    ring = []; T = [2 * math.pi * i / n for i in range(n)]
    rim = [1 - .035 * abs(noise.noise((math.cos(t) * 3, math.sin(t) * 3, seed))) for t in T]
    N = lambda t, f, s: noise.noise((math.cos(t) * f, math.sin(t) * f, s))
    for z, k in ((0, .965), (-.12, .985), (-.5, 1), (-1.1, 1), (-1.7, .985)):
        ring.append([edge(t, k * r) + V((0, 0, z * (1 + (.5 * N(t, 5, seed) if z < -1 else 0)))) for t, r in zip(T, rim)])
    snow = len(ring)
    for j, (z, k) in enumerate(levels):
        ring.append([edge(t, k * r * (1 + (.1 + .012 * j) * N(t, 3.2, seed + j // 2 * 1.7))) + V((0, 0, z * (1 + .1 * N(t, 4, seed + j)))) for t, r in zip(T, rim)])
    for j in range(len(ring) - 1):
        mid = V((0, 0, (ring[j][0].z + ring[j + 1][0].z) / 2))
        for i in range(n):
            q = [ring[j][i], ring[j][(i + 1) % n], ring[j + 1][(i + 1) % n], ring[j + 1][i]]
            for tri in ((q[0], q[1], q[2]), (q[0], q[2], q[3])) if j >= snow - 1 else (q,):
                nn = (tri[1] - tri[0]).cross(tri[2] - tri[0]); c = sum(tri, V()) / len(tri); nn = nn if nn.dot(c - mid) > 0 else -nn
                out.append((list(tri), "Snow" if j < snow - 1 or (nn.length and nn.normalized().z > .5) else "Rock", c - mid))
    for i in range(n):
        out.append(([V((0, 0, 0)), ring[0][i], ring[0][(i + 1) % n]], "Snow", UP)); a = ring[-1][i]; out.append(([a, ring[-1][(i + 1) % n], V(tip)], "Rock", V((a.x, a.y, -30))))
    skin(p, out, 24); return p


def peak(name, seed):
    """a far mountain, 240 m high: ridges running down from the top, snow lower on the ridges than in the gullies"""
    p = Part(name); n, m, out = 44, 13, []; rnd = random.Random(seed); ridge = [(rnd.uniform(0, 6.28), rnd.uniform(.7, 1)) for _ in range(5)]
    def on(i, j):
        t, r = 2 * math.pi * i / n, j / m
        crest = max(math.exp(-(((t - a + math.pi) % (2 * math.pi) - math.pi) * 2.6) ** 2) * s for a, s in ridge)
        far = 118 * r * (.72 + .42 * crest * r ** .4 + .1 * noise.noise((math.cos(t) * 2, math.sin(t) * 2, seed)))
        h = 240 * (1 - r) ** 1.05 + (30 * noise.noise((math.cos(t) * far * .035, math.sin(t) * far * .035, seed + 3)) if 0 < j else 0) * min(1, r * 3)
        return V((math.cos(t) * far + 14 * (1 - r), math.sin(t) * far, h)), crest
    for j in range(m):
        for i in range(n):
            a, b, c, d = on(i, j), on(i + 1, j), on(i + 1, j + 1), on(i, j + 1)
            for tri in ([a, c, d], [a, b, c]) if j else ([a, c, d],):
                z = sum(q[0].z for q in tri) / 3; line = 212 - 62 * sum(q[1] for q in tri) / 3 + 22 * noise.noise((tri[0][0].x * .05, tri[0][0].y * .05, seed))
                g = sum((q[0] for q in tri), V()) / 3; out.append(([q[0] for q in tri], "PeakSnow" if z > line else "Peak", V((g.x, g.y, 40))))
    skin(p, out, 12); return p


def stone(name, colour):
    """a curling stone 11 m across on its ice: granite, the rough striking band, the coloured cap and the gooseneck handle"""
    p = Part(name); R = 5.5
    side = [(3.3, .02)] + arc(R - 1.75, 1.85, 1.75, -70, -8, 7) + [(R, 1.95), (R, 2.6)] + arc(R - 1.75, 2.65, 1.75, 8, 78, 7) + [(2.2, 4.5)]
    p.lathe([(0, .3), (2.7, .3), (3, .02)] + side + [(0, 4.5)], "Granite", 64, axis="z", angle=30)
    p.lathe([(R - .1, 1.75), (R + .03, 1.8), (R + .03, 2.72), (R - .1, 2.77)], "GranitePale", 64, axis="z", angle=30)
    rnd = random.Random(7); flecks = []                         # the grain of the granite, big enough to see on a stone this size
    for _ in range(420):
        k = rnd.randrange(1, len(side) - 1); (r0, z0), (r1, z1) = side[k], side[k + 1]; f = rnd.random(); r, z = r0 + (r1 - r0) * f, z0 + (z1 - z0) * f
        if 1.6 < z < 2.9: continue
        t = rnd.uniform(0, 6.283); nr, nz = z1 - z0, -(r1 - r0); L = math.hypot(nr, nz); nn = V((math.cos(t) * nr / L, math.sin(t) * nr / L, nz / L))
        u = V((-math.sin(t), math.cos(t), 0)); w = nn.cross(u); c = V((math.cos(t) * r, math.sin(t) * r, z)) + nn * .02; s = rnd.uniform(.05, .15); a0 = rnd.uniform(0, 6)
        flecks.append(([c + (u * math.cos(a0 + q * 1.2566) + w * math.sin(a0 + q * 1.2566)) * s * rnd.uniform(.6, 1.2) for q in range(5)], rnd.choice(("GraniteDark", "GraniteDark", "GranitePale")), nn))
    skin(p, flecks)
    p.lathe([(0, 4.4), (2.55, 4.4), (2.6, 4.62)] + arc(2.35, 4.62, .25, 0, 90, 4) + [(1.2, 4.98), (0, 4.98)], colour, 48, axis="z", angle=40)
    path = bend([(0, .9, 4.8), (0, .9, 6.35), (0, -3.2, 6.55)], 1.1, 8); p.tube(path, .46, colour, 16)
    p.lathe([(0, -.46)] + arc(0, 0, .46, -90, 90, 8) + [(0, .46)], colour, 16, (0, -3.2, 6.55), "z", 60)
    p.lathe([(.4, 4.95), (.85, 4.95), (.8, 5.15), (.5, 5.25)], "Steel", 24, (0, .9, 0), "z")
    return p


def plinth():
    """a pedestal of sawn ice blocks, snow on top"""
    p = Part("Plinth"); rnd = random.Random(3); w, n = 7.2, 6; b = 2 * w / n
    p.box((-w + .3, -w + .3, DECK), (w - .3, w - .3, -.2), "IceSide", 0)
    for t in range(4):
        turn = M.Rotation(t * math.pi / 2, 4, "Z")
        for k in range(n):
            o = rnd.uniform(0, .14); p.box((-w + k * b + .03, -w - o, DECK - .1), (-w + (k + 1) * b - .03, -w + 1.4, -.12), rnd.choice(("IceSide", "IceBlock")), .1, turn)
    p.box((-w + .12, -w + .12, -.3), (w - .12, w - .12, .02), "Snow", .12, seg=3)
    return p


def arch():
    """the blown-up arch over the release line: lobes of cloth sewn end to end, a cushion of the rings in the middle"""
    p = Part("Arch"); path = bend([(-17, 0, -.7), (-17, 0, 12.3), (17, 0, 12.3), (17, 0, -.7)], 3.8, 14)
    far = [0]; [far.append(far[-1] + (b - a).length) for a, b in zip(path, path[1:])]; total = far[-1]; lobes, sides = 38, 18
    def at(s):
        for a, b, f, g in zip(path, path[1:], far, far[1:]):
            if s <= g + 1e-6: return a.lerp(b, (s - f) / (g - f)), (b - a).normalized()
        return path[-1], (path[-1] - path[-2]).normalized()
    share = (.0, .07, .22, .5, .78, .93, 1); out = []
    def loop(s, r):
        c, d = at(s); x = V((0, 1, 0)); y = d.cross(x).normalized(); return [c + (x * math.cos(t) + y * math.sin(t)) * r for t in (2 * math.pi * k / sides for k in range(sides))], c
    for L in range(lobes):
        paint = "ClothWhite" if min(L, lobes - 1 - L) in (3, 6) else "Cloth"
        rows = [loop(total * (L + f) / lobes, 1.12 + .2 * math.sqrt(max(0, 1 - (2 * f - 1) ** 2))) for f in share]
        for (a, ca), (b, cb) in zip(rows, rows[1:]):
            for k in range(sides): out.append(([a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]], paint, (0, (ca + cb) / 2)))
    skin(p, out, 32)
    for s in (-1, 1): p.box((s * 17 - 1.9, -1.9, DECK - .1), (s * 17 + 1.9, 1.9, .25), "ClothBlue", .35, seg=3)
    z = 12.3
    def cushion(r0, r1, d, paint): p.lathe([(r0, -1.1)] + [(r0 + (r1 - r0) * (1 - math.cos(q)) / 2, -1.3 - d - .28 * math.sin(q)) for q in (math.pi * k / 6 for k in range(7))] + [(r1, -1.1)], paint, 48, (0, 0, z), angle=50)
    p.lathe([(0, -.9), (3.95, -.9), (3.95, -1.25), (3.8, -1.4), (0, -1.4)], "Navy", 48, (0, 0, z))
    for r0, r1, d, paint in ((2.5, 3.75, 0, "ClothBlue"), (1.45, 2.5, .05, "ClothWhite"), (.55, 1.45, .1, "Cloth"), (0, .55, .15, "ClothWhite")): cushion(r0, r1, d, paint)
    return p


HALF, SCALE = 4.8, .36                                          # the drawing of the house on the coach's board, a metre of ice this big
def coach():
    """the coach's board: the house drawn on it; the game sets a small stone for every car in it. Its origin is the drawing's button."""
    p = Part("CoachBoard"); f = HALF + .1
    p.box((-f, 0, -f), (f, .35, f), "White", .03)
    for s in (-1, 1): p.box((s * (f + .3) - .45, -.35, -f - .5), (s * (f + .3) + .45, .65, f + .75), "Timber", .1)
    p.box((-f - .8, -.4, f), (f + .8, .7, f + .85), "Timber", .1); p.box((-f - .8, -.4, -f - .85), (f + .8, .7, -f), "Timber", .1)
    for s in (-1, 1):
        p.box((s * 3.4 - .5, .35, -8.6), (s * 3.4 + .5, 1.25, f), "Timber", .1); p.beam((s * 3.4, .9, .5), (s * 3.4, 5.4, -8.5), .7, .7, "Timber", .08)
        p.box((s * 3.4 - .9, -.3, -8.6), (s * 3.4 + .9, 1.9, -7.7), "Concrete", .12)
        for x, z in ((f + .3, f + .42), (f + .3, -f - .42)): p.bolt((s * x, -.4, z), .16, "Steel", .1)
    rings(p, [(0, 1.5 * SCALE, "White"), (1.5 * SCALE, 4 * SCALE, "Red"), (4 * SCALE, 8 * SCALE, "White"), (8 * SCALE, RADIUS * SCALE, "Blue"), (RADIUS * SCALE, RADIUS * SCALE + .1, "Navy")], (0, 0, 0), 72, False, .015)
    def bar(a, b, c, d, paint): skin(p, [([V((a, -.03, c)), V((b, -.03, c)), V((b, -.03, d)), V((a, -.03, d))], paint, FRONT)])
    bar(-HALF, HALF, -.05, .05, "Navy"); bar(-.05, .05, -HALF, HALF, "Navy"); bar(-HALF, HALF, RADIUS * SCALE + .1, RADIUS * SCALE + .2, "Navy")
    skin(p, snow_cap(-f - .9, f + .9, -.5, .8, f + .8), 50)
    return p


def snow_cap(x0, x1, y0, y1, z, n=22, m=6):
    h = lambda i, j: 0 if i in (0, n) or j in (0, m) else .34 + .2 * noise.noise((i * .5, j * .7, 2))
    g = [[V((x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * j / m, z + h(i, j))) for i in range(n + 1)] for j in range(m + 1)]
    return [([g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]], "Snow", UP) for j in range(m) for i in range(n)]


def magnet():
    """a stone seen from above, as it is set on the coach's board (its cap and handle in the player's colour); looks along -y"""
    p = Part("Magnet"); p.lathe([(0, 0), (.8, 0), (.8, -.12), (.68, -.26), (0, -.26)], "Granite", 28, angle=40)
    p.lathe([(0, -.2), (.5, -.2), (.5, -.3), (.44, -.36), (0, -.36)], "Yellow", 24, angle=40); p.beam((0, -.42, -.3), (0, -.42, .44), .2, .18, "Yellow", .05)
    return p


def broom(name, colour):
    """a sweeping broom as tall as the board, stood in the snow on its handle"""
    p = Part(name); lean = V((.16, .1, 1)).normalized(); a = V((0, 0, -1.2)); b = a + lean * 11.2
    p.tube([a, a.lerp(b, .55)], .3, "White", 14); p.tube([a.lerp(b, .55), b], .3, colour, 14); p.tube([a.lerp(b, .1), a.lerp(b, .34)], .35, "Dark", 14)
    turn = M.Translation(b) @ M.Rotation(.16, 4, "Y") @ M.Rotation(-.1, 4, "X")
    p.box((-.5, -.45, -.4), (.5, .45, .6), "Dark", .12, turn); p.box((-2, -.75, .45), (2, .75, 1.05), colour, .16, turn, seg=3); p.box((-1.85, -.62, 1), (1.85, .62, 1.6), "Snow", .14, turn, seg=3)
    p.lathe([(0, .1), (1.5, .1), (1.2, .55), (.6, .9), (0, 1)], "Snow", 14, axis="z", angle=50)
    return p


def flag(name, colour):
    p = Part(name); p.lathe([(0, 0), (.45, 0), (.45, .3), (.17, .45), (.13, 9), (0, 9)], "White", 12, axis="z"); p.lathe([(0, -.24)] + arc(0, 0, .24, -90, 90, 6) + [(0, .24)], "Yellow", 12, (0, 0, 9.1), "z", 60)
    n = 9; row = [V((.12 + 3.3 * k / n, .32 * math.sin(k * .95) * k / n, -.12 * k / n)) for k in range(n + 1)]; out = []
    for side, look in ((-.02, FRONT), (.02, -FRONT)):
        for a, b in zip(row, row[1:]): out.append(([a + V((0, side, 6.7)), b + V((0, side, 6.7)), b + V((0, side, 8.8)), a + V((0, side, 8.8))], colour, look))
    skin(p, out, 60); return p


big = [(-2.2, .95), (-6, .93), (-7.5, .86), (-13, .82), (-15, .7), (-23, .62), (-26, .5), (-36, .4), (-46, .24)]
parts = [sheet(), lane(), bench(), board("Board", "Pad", "White"), board("BoardHouse", "Pad", "Green"), post("Post", "Pad"), post("PostLine", "Yellow"),
         bank("BankA", 1.3), bank("BankB", 7.7), rock("Island", 46, 78.5, 6, 0, big, (0, -5, -62), 5.1, 112),
         rock("Islet", 22, 12, 2.4, 0, [(-2, .95), (-4.5, .92), (-5.5, .82), (-10, .72), (-12, .56), (-20, .36)], (2, 0, -33), 9.3, 52),
         peak("PeakA", 2.5), peak("PeakB", 11.9), peak("PeakC", 23.2), stone("StoneRed", "Red"), stone("StoneBlue", "Blue"), plinth(), arch(), coach(), magnet(),
         broom("BroomRed", "Red"), broom("BroomBlue", "Blue"), flag("FlagRed", "Cloth"), flag("FlagBlue", "ClothBlue"), flag("FlagYellow", "Yellow")]
names = []
for p in parts:
    o = p.done(); names.append(o.name); me = o.data; me.calc_loop_triangles()
    print("PIECE", o.name, "tris", len(me.loop_triangles), "mats", len(me.materials), "size %.2f %.2f %.2f" % tuple(o.dimensions))
os.makedirs(os.path.dirname(OUT), exist_ok=True); kit.export(names, OUT)
