"""The melting glacier, run by lava.py: ice, and an expedition that has left in a hurry. Metres; +y up the road; what stands by the road looks along -y."""
PALE, BLUE, DEEP, SNOW = V((.5, .78, .9)), V((.2, .52, .74)), V((.09, .3, .53)), V((.86, .92, .97))


def icy(seed):
    def colour(q, n):
        if n.z > .55: return SNOW
        c = DEEP.lerp(BLUE, lerp_in(.25, .6, n01(q * .35 + V((seed, 0, 0))))); return c.lerp(PALE, lerp_in(.45, .8, n01(q * .8 + V((0, seed, 7)))))
    return colour


def serac(k):
    """blocks of ice the glacier has pushed up, leaning on each other"""
    r = random.Random(500 + k); p = Part(f"Serac{k}"); vs, fs = [], []
    for i in range((5, 4, 6)[k]):
        a = i * 2.4 + k; far = 0 if i == 0 else r.uniform(1, 1.9); high = (6.5, 9, 4.6)[k] * (1 if i == 0 else r.uniform(.35, .75))
        shaft(vs, fs, (math.cos(a) * far, math.sin(a) * far, -1.2), (r.uniform(-.2, .2) + math.cos(a) * .1 * far, r.uniform(-.2, .2) + math.sin(a) * .1 * far, 1), high + 1.2, (1.35 if i == 0 else r.uniform(.7, 1.1)) * (1.7 if i == 0 else 1.45), r.choice((4, 5, 5)), 0, r, taper=r.uniform(.72, .95))
    tinted(p, vs, fs, icy(k)); return p


def icicles(k):
    """a fringe of them; hung by z 0"""
    r = random.Random(540 + k); p = Part(f"Icicles{k}"); vs, fs = [], []; n = (9, 7)[k]
    for i in range(n): x = (i - (n - 1) / 2) * .62; shaft(vs, fs, (x + r.uniform(-.15, .15), r.uniform(-.35, .35), .5), (r.uniform(-.04, .04), r.uniform(-.04, .04), -1), .8 + r.uniform(.6, 1.6) + (2.2 if i % 3 == k else 0), r.uniform(.2, .34), 5, .93, r)
    tinted(p, vs, fs, lambda q, n: PALE.lerp(SNOW, .5) if q.z > -1 else PALE); return p


def ice_frame():
    """a steel rib of the ice tunnel, 12 m clear, a floodlight either side"""
    p = Part("IceFrame"); path = [(5.9, -.5), (5.9, 3), (5, 5.2), (3, 6.5), (0, 6.95)]
    for s in (-1, 1):
        for (x0, z0), (x1, z1) in zip(path, path[1:]): p.beam((s * x0, 0, z0), (s * x1, 0, z1), .3, .42, "Orange", 0)
        for x, z in path[1:4]: p.lathe([(0, -.3), (.32, -.3), (.32, .3), (0, .3)], "Steel", 8, (s * x, 0, z))
        p.box((s * 5.95 - .4, -.4, -.3), (s * 5.95 + .4, .4, .25), "Steel", .04, seg=1); p.box((s * 4.05 - .5, -.55, 5.3), (s * 4.05 + .5, -.15, 5.75), "Steel", .04, seg=1); p.box((s * 4.05 - .4, -.62, 5.36), (s * 4.05 + .4, -.54, 5.69), "Lamp", 0)
    return p


def pylon(name, frame, brace):
    """a steel tower under a bridge: two legs either side, crossed, on a wide foot"""
    p = Part(name); deep = 24.5; p.box((-3, -.35, -1), (3, .35, -.45), frame, .04, seg=1)
    for s in (-1, 1): p.beam((s * 2.3, 0, -.8), (s * 4.3, 0, -deep), .62, .62, frame, 0)
    for i in range(3):
        z0, z1 = -1.4 - i * 7.6, -9 - i * 7.6; w0, w1 = 2.3 + 2 * -z0 / deep, 2.3 + 2 * -z1 / deep
        p.beam((-w0, -.1, z0), (w1, -.1, z1), .28, .2, brace, 0); p.beam((w0, .1, z0), (-w1, .1, z1), .28, .2, brace, 0); p.beam((-w1, 0, z1), (w1, 0, z1), .34, .4, frame, 0)
    for x in (-2.1, 2.1): p.box((x - .2, -5.6, -.45), (x + .2, 5.6, -.06), frame, 0)
    return p


def plates(name, plate, edge):
    """one stretch of a bridge's side, 4 m along and 1 wide: steel boards on two bearers"""
    p = Part(name)
    for i in range(8): p.box((-.5, -2 + i * .5, -.1), (.5, -1.55 + i * .5, 0), plate, 0)
    # metres across and along for CarParty/Lava Deck, stretched as the game stretches it (about four wide)
    for o in p.obs:
        layer = o.data.uv_layers.new(name="Plain")
        for l in o.data.loops: q = o.data.vertices[l.vertex_index].co; layer.data[l.index].uv = (1.8 + (q.x + .5) * 4, q.y + 2)
    for x in (-.36, .36): p.box((x - .05, -2, -.32), (x + .05, 2, -.1), edge, 0)
    return p


def station():
    """the expedition's hut on legs, its windows still lit, with the radar's dome"""
    p = Part("Station")
    for x in (-5, 0, 5):
        for y in (-1.7, 1.7): p.beam((x, y, -1.5), (x * .96, y * .8, 2.4), .34, .34, "Steel", 0)
    for i, x in enumerate((-5, 0, 5)):
        paint = "Red" if i != 1 else "White"
        prof = [(-2.3, 2.9), (-2.3, 4.9), (-1.6, 5.7), (1.6, 5.7), (2.3, 4.9), (2.3, 2.9), (1.7, 2.3), (-1.7, 2.3)]; bm = bmesh.new(); a = [bm.verts.new((x - 2.35, y, z)) for y, z in prof]; b = [bm.verts.new((x + 2.35, y, z)) for y, z in prof]
        bm.faces.new(a); bm.faces.new(b[::-1])
        for k in range(8): bm.faces.new((a[k], b[k], b[(k + 1) % 8], a[(k + 1) % 8]))
        p.take(bm, paint, .06, 1); p.box((x + 2.3, -2.1, 2.5), (x + 2.7, 2.1, 5.5), "Steel", 0)
        for w in (-1.1, 1.1): p.box((x + w - .62, -2.42, 3.5), (x + w + .62, -2.28, 4.6), "Lamp", .05, seg=1); p.box((x + w - .76, -2.36, 3.36), (x + w + .76, -2.26, 4.74), "Steel", .04, seg=1)
        p.box((x - 2.3, -1.65, 5.68), (x + 2.3, 1.65, 5.86), "White", .06, seg=1)
    p.lathe([(1.2, 5.6), (1.2, 6.6), (1.5, 6.7), (2.05, 7.5), (2.1, 8.3), (1.7, 9.3), (.95, 9.9), (0, 10.1)], "White", 14, (5, 0, 0), "z", 20)
    p.lathe([(.26, 5.6), (.2, 11.5), (0, 11.6)], "Orange", 8, (-5, 0, 0), "z"); p.lathe([(0, .1), (1.2, .5), (1.3, .5), (.2, 0)], "White", 14, (-5, -.4, 10.6), "y")
    for i in range(5): p.box((-7.9 - i * .32, -.7, 2.1 - i * .55), (-7.4 - i * .32, .7, 2.25 - i * .55), "Steel", 0)
    return p


def snowcat():
    p = Part("Snowcat")
    for s in (-1, 1):
        a, b = sorted((s * .95, s * 1.65)); p.plate([(-2.1, .1), (1.9, .1), (2.4, .75), (1.9, 1.05), (-2.1, 1.05), (-2.5, .6)], a, b, "Tyre", .04).data.transform(M.Rotation(math.pi / 2, 4, "Z"))
        for i in range(4): p.lathe([(0, .02), (.3, .02), (.3, 0), (0, 0)], "Steel", 10, (s * 1.67, -1.5 + i, .55), "x")
    p.box((-1.35, -2.2, .9), (1.35, 2.2, 1.5), "Orange", .1, seg=1); p.box((-1.25, -.4, 1.5), (1.25, 1.6, 2.9), "Orange", .16, seg=1); p.box((-1.1, 1.55, 1.85), (1.1, 1.66, 2.65), "Glass", .03, seg=1)
    for s in (-1, 1): p.box((min(s * 1.2, s * 1.3), -.1, 1.9), (max(s * 1.2, s * 1.3), 1.3, 2.65), "Glass", .03, seg=1); p.box((s * .8 - .2, 2.16, 1.1), (s * .8 + .2, 2.28, 1.36), "Lamp", .03, seg=1)
    p.box((-1.9, 2.5, .1), (1.9, 2.75, 1.0), "Steel", .05, seg=1); p.box((-.9, -2, 1.5), (.9, -.6, 1.9), "Steel", .05, seg=1); p.box((-.8, .3, 2.88), (.8, .7, 3.06), "Lamp", .04, seg=1); return p


def camp():
    """a tent, drums and crates"""
    p = Part("Camp"); prof = [(-1.7, 0), (-1.45, 1.1), (0, 2.1), (1.45, 1.1), (1.7, 0)]; p.plate(prof, -2, 2, "Orange", .04); p.plate([(-.55, 0), (0, 1.5), (.55, 0)], -2.05, -1.98, "Tyre", 0)
    for i, (x, y) in enumerate(((2.9, -1.2), (3.6, -.7), (3, -.1), (3.5, .7))): p.lathe([(0, 0), (.36, 0), (.36, .3), (.39, .33), (.36, .36), (.36, .64), (.39, .67), (.36, .7), (.36, 1), (0, 1)], "Red" if i % 2 else "Steel", 12, (x, y, 0), "z")
    p.box((-3.6, -1, 0), (-2.4, .2, .9), "Steel", .05, seg=1); p.box((-3.4, -.8, .9), (-2.7, 0, 1.45), "Orange", .05, seg=1); return p


def ice_peaks():
    """the range round the glacier: ice and snow, and the volcano that is melting it"""
    p = Part("IcePeaks")
    for k, (turn, away, wide, tall) in enumerate(((8, 900, 330, 380), (48, 820, 300, 260), (88, 930, 360, 440), (135, 780, 280, 240), (178, 900, 340, 400), (222, 800, 300, 280), (300, 860, 320, 330), (335, 800, 260, 230))):
        a = math.radians(turn); vs, fs = massif((math.sin(a) * away, math.cos(a) * away, -50), wide, tall, 34, 11, k + 3)
        tinted(p, vs, fs, lambda q, n: SNOW if n.z > .42 or n01(q * .02) > .7 else V((.2, .33, .47)).lerp(V((.1, .17, .28)), n01(q * .035)))
    a = math.radians(262); _, vs, fs, heat = volcano(V((math.sin(a) * 930, math.cos(a) * 930, -50)), 420, 430, .16, 64, 14, 6)
    ob = rock(p, vs, fs, heat); layer = ob.data.color_attributes["Shade"]
    for q in ob.data.polygons:
        if q.normal.z > .5 and q.center.z < 230:
            for l in q.loop_indices: layer.data[l].color = (*SNOW, layer.data[l].color[3])
    return p


for q in (serac(0), serac(1), serac(2), icicles(0), icicles(1), ice_frame(), pylon("IceTrestle", "Orange", "Steel"), plates("IceDeck", "DeckIce", "Orange"), station(), snowcat(), camp(), ice_peaks()): q.done()
