"""Inside the volcano, run by lava.py: basalt, crystals and the hollow mountain round it all."""
NIGHT, BASALT, ASHEN = V((.036, .035, .04)), V((.095, .09, .098)), V((.17, .16, .16))
def gloom(q, n): return NIGHT.lerp(BASALT, lerp_in(.3, .65, n01(q * .3))).lerp(ASHEN, lerp_in(.6, .85, n01(q * .7 + V((9, 1, 4)))))


def crystals(name, seed, n, high, wide, paints, spread=.55):
    """a cluster grown out of the rock, along +z"""
    r = random.Random(seed); p = Part(name); lists = {}
    for i in range(n):
        a = i * 2.4 + r.uniform(-.3, .3); out = 0 if i == 0 else spread * r.uniform(.5, 1.3); long = high * (1 if i == 0 else r.uniform(.35, .8)); w = wide * (1 if i == 0 else r.uniform(.5, .85))
        vs, fs = lists.setdefault(paints[0] if i % 4 else paints[-1], ([], [])); shaft(vs, fs, (math.cos(a) * out * wide * 1.6, math.sin(a) * out * wide * 1.6, -.6), (math.cos(a) * out, math.sin(a) * out, 1), long + .6, w, 6, .24, r, taper=1.06)
    for paint, (vs, fs) in lists.items(): solid(p, vs, fs, paint)
    vs, fs = [], []                                                                                            # the rock they sit in
    for i in range(5): a = i * 1.26; shaft(vs, fs, (math.cos(a) * wide * 1.5, math.sin(a) * wide * 1.5, -.8), (math.cos(a) * .5, math.sin(a) * .5, 1), .8 + r.uniform(.3, .8) * wide, wide * .9, 5, 0, r, taper=.7)
    tinted(p, vs, fs, gloom); return p


def stalactites(k):
    r = random.Random(640 + k); p = Part(f"Stalactite{k}"); vs, fs = [], []
    for i in range((5, 4)[k]): a = i * 2.4; far = 0 if i == 0 else r.uniform(.9, 1.7); shaft(vs, fs, (math.cos(a) * far, math.sin(a) * far, 1.2), (r.uniform(-.06, .06), r.uniform(-.06, .06), -1), 1.2 + (6.5, 4.6)[k] * (1 if i == 0 else r.uniform(.35, .7)), .95 if i == 0 else r.uniform(.4, .7), 6, .9, r)
    tinted(p, vs, fs, gloom); return p


def cave_frame():
    """a gate of basalt columns, crystals for its lamps"""
    p = Part("CaveFrame"); r = random.Random(9); vs, fs = [], []
    for s in (-1, 1):
        for i, (x, y, z, w) in enumerate(((6.6, 0, 6.3, .62), (6.35, -.85, 4.2, .48), (6.5, .9, 3.2, .5), (7.3, -.3, 7.2, .6))): shaft(vs, fs, (s * x, y, -.8), (-s * .02, 0, 1), z + .8, w, 6, 0, r, .52, .97)
    shaft(vs, fs, (-7.6, .1, 6.7), (1, 0, .03), 15.2, .72, 6, 0, r, .52, 1); shaft(vs, fs, (-5.4, -.7, 6.35), (1, .02, -.02), 10.4, .42, 6, 0, r, .5, 1)
    tinted(p, vs, fs, lambda q, n: gloom(q, n) * 1.6)
    for x, paint in ((-4.4, "Cyan"), (4.4, "Cyan"), (0, "Magenta")):
        vs, fs = [], []
        for i in range(4): shaft(vs, fs, (x + (i - 1.5) * .3, -.2 + (i % 2) * .3, 6.3), ((i - 1.5) * .25, r.uniform(-.2, .2), -1), .75 + .55 * (i in (1, 2)), .19, 6, .35, r)
        solid(p, vs, fs, paint)
    return p


def cave_trestle():
    """a pillar of rock left standing, an iron yoke on it"""
    p = Part("CaveTrestle"); vs, fs = [], []; sides, beds = 9, [(-1.4, 1.5), (-3.5, 1.25), (-7, 1.45), (-11, 1.2), (-15, 1.6), (-19, 1.9), (-25, 3)]
    for i, (z, w) in enumerate(beds):
        for s in range(sides): a = 2 * math.pi * s / sides + i * .2; way = V((math.cos(a), math.sin(a), 0)); vs.append(way * w * (1 + .35 * noise.noise(way * 1.4 + V((0, 0, z * .3)))) + UP * z)
    fs = [t for i in range(len(beds) - 1) for s in range(sides) for t in ((i * sides + s, i * sides + (s + 1) % sides, (i + 1) * sides + (s + 1) % sides), (i * sides + s, (i + 1) * sides + (s + 1) % sides, (i + 1) * sides + s))] + [tuple(range(sides))]
    tinted(p, vs, fs, gloom); p.box((-3, -.45, -1.5), (3, .45, -.45), "Iron", .06, seg=1); p.lathe([(1.5, -2.6), (1.75, -2.6), (1.75, -1.9), (1.5, -1.9)], "Iron", 9, (0, 0, 0), "z")
    for s in (-1, 1): p.beam((s * 2.6, 0, -1.2), (s * 1.3, 0, -4), .3, .3, "Iron", 0)
    for x in (-2.1, 2.1): p.box((x - .2, -5.6, -.45), (x + .2, 5.6, -.06), "Iron", 0)
    return p


def cave_shell():
    """the mountain from inside: walls of columns drawing together to the crater's mouth, lava down them"""
    p = Part("CaveShell"); sides = 96; rows = [(-70, 960), (0, 940), (60, 925), (120, 890), (190, 850), (270, 780), (350, 680), (430, 560), (500, 440), (555, 330), (590, 270), (640, 262)]; vs = []
    def at(s, k):
        z, r = rows[k]; a = 2 * math.pi * s / sides; way = V((math.sin(a), math.cos(a), 0)); inn = 46 * abs(noise.noise(way * 4 + V((0, 0, z * .002)))) + 30 * noise.noise(way * 9 + V((3, 0, z * .004))) + (14 if s % 2 else 0)
        return way * (r - inn * (1 if k < 10 else .4)) + UP * (z + (18 * noise.noise(way * 7 + V((1, k, 0))) if 0 < k < 11 else 0))
    for k in range(len(rows)):
        for s in range(sides): vs.append(at(s, k))
    fs = [(k * sides + s, k * sides + (s + 1) % sides, (k + 1) * sides + (s + 1) % sides, (k + 1) * sides + s) for k in range(len(rows) - 1) for s in range(sides)]
    ob = tinted(p, vs, fs, lambda q, n: BASALT * (1.1 + .5 * lerp_in(250, 620, q.z)) * (.94 + .12 * n01(q * .02)), lambda i: 1 if i // sides < 2 else 0); turned_out(ob, lambda c: V((-c.x, -c.y, -60)))
    for i in range(9):
        s0 = i * 10.6 + 3 * noise.noise(V((i * 2.3, 1, 1))); half = .3 + .35 * n01(V((i * 1.9, 5, 0))); top = 5 + i % 4; lines, uv, run = [], [], 0
        for k in range(top, -1, -1):
            line = []
            for t in (-1, -.4, .4, 1): g = s0 + half * t; s = math.floor(g); q = at(s % sides, k).lerp(at((s + 1) % sides, k), g - s); line.append(V((q.x * .975, q.y * .975, q.z)))
            lines.append(line); uv.append([(t, run * .22) for t in (-1, -.4, .4, 1)]); run += 70
        ob = lava_mesh(p, lines, uv); turned_out(ob, lambda c: V((-c.x, -c.y, 0)))
    return p


for q in (crystals("CrystalA", 601, 7, 3.4, .5, ("Cyan", "Magenta")), crystals("CrystalB", 602, 6, 2.6, .42, ("Magenta", "Cyan")), crystals("CrystalC", 603, 9, 1.7, .3, ("Cyan", "Magenta"), .8), stalactites(0), stalactites(1), cave_frame(), cave_trestle(),
          plates("CaveDeck", "Plate", "Iron"), crystals("Geode", 604, 13, 13, 1.7, ("Magenta", "Cyan"), .62), cave_shell()): q.done()
