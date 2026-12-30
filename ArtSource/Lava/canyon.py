"""The canyon's mine, run by lava.py with its names: what LavaTrackShape works into the road's legs. Metres; +y is up the road, x to the right."""


def hoodoo(k):
    """a pillar the wind has left: soft beds worn thin, a hard cap on top"""
    r = random.Random(70 + k); p = Part(f"Hoodoo{k}"); sides = 9; vs, fs = [], []
    beds = ([(0, 1.5), (.7, 1.25), (1.5, .95), (2.1, 1.12), (2.6, .82), (3.5, .66), (3.8, .86), (4.3, .62), (4.8, 1.18), (5.5, 1.3), (6.1, .8)],
            [(0, 1.3), (.9, .9), (1.4, 1.05), (2.0, .7), (2.9, .58), (3.2, 1.0), (3.9, 1.1), (4.3, .5)])[k]
    for i, (z, wide) in enumerate(beds):
        off = V((noise.noise(V((z * .5, k, 0))), noise.noise(V((k, z * .5, 3))), 0)) * .45
        for s in range(sides):
            a = 2 * math.pi * s / sides + i * .13; way = V((math.cos(a), math.sin(a), 0)); vs.append(off + way * wide * r.uniform(.86, 1.12) + UP * (z + r.uniform(-.1, .1)))
    for i in range(len(beds) - 1):
        for s in range(sides): t = (s + 1) % sides; fs += [(i * sides + s, i * sides + t, (i + 1) * sides + t), (i * sides + s, (i + 1) * sides + t, (i + 1) * sides + s)]
    fs.append(tuple((len(beds) - 1) * sides + s for s in range(sides)))
    ob = rock(p, vs, fs, lambda i: 0, 1, 1, 12); layer = ob.data.color_attributes["Shade"]
    for q in ob.data.polygons:                                                                                # the canyon's red, its cap darker
        c = V((.4, .18, .1)) if q.center.z < beds[-3][0] else V((.2, .085, .06)); c = c * r.uniform(.88, 1.12)
        for l in q.loop_indices: layer.data[l].color = (*c, 0)
    return p


def frame():
    """a set of mine timber: 12 m clear, two posts, a cap on struts, a lamp hung from it"""
    p = Part("Frame")
    for s in (-1, 1):
        p.beam((s * 6.15, 0, -.4), (s * 5.7, 0, 5.9), .5, .5, "Wood", .05); p.beam((s * 5.75, 0, 4.3), (s * 4.2, 0, 5.9), .34, .34, "Wood", .04)
        p.box((s * 5.95 - .34, -.3, .3), (s * 5.95 + .34, .3, .5), "Iron", .02, seg=1)
        p.box((s * 5.72 - .32, -.29, 5.3), (s * 5.72 + .32, .29, 5.5), "Iron", .02, seg=1)
    p.box((-6.3, -.28, 5.85), (6.3, .28, 6.45), "Wood", .05, seg=1)
    for x in (-3.4, 3.4):
        p.tube([(x, 0, 5.85), (x, 0, 5.45)], .04, "Iron", 5); p.lathe([(0, .3), (.3, .16), (.34, .12), (.2, .1)], "Iron", 10, (x, 0, 5.2), "z"); p.lathe([(0, -.18), (.16, -.14), (.2, 0), (.17, .1)], "Lamp", 10, (x, 0, 5.2), "z")
    return p


def trestle():
    """what holds the bridge's middle: raking legs down to the river, braced, under two long beams"""
    p = Part("Trestle"); deep = 24.5
    p.box((-3, -.3, -.95), (3, .3, -.45), "Wood", .04, seg=1)
    for s in (-1, 1): p.beam((s * 2.2, 0, -.8), (s * 5.2, 0, -deep), .55, .5, "Wood", .04); p.beam((s * .8, 0, -.8), (s * 1.5, 0, -deep), .45, .45, "Wood", .04)
    for i in range(3):
        z0, z1 = -1.6 - i * 7.4, -8.4 - i * 7.4; w0, w1 = 2.2 + 3 * -z0 / deep, 2.2 + 3 * -z1 / deep
        p.beam((-w0, -.32, z0), (w1, -.32, z1), .3, .16, "Wood", .02); p.beam((w0, .32, z0), (-w1, .32, z1), .3, .16, "Wood", .02); p.beam((-w1 - .3, 0, z1), (w1 + .3, 0, z1), .34, .6, "Wood", .03)
    for x in (-2.1, 2.1): p.box((x - .2, -5.6, -.45), (x + .2, 5.6, -.06), "Wood", 0)
    return p


def deck():
    """one stretch of the bridge's side, 4 m along and 1 wide (stretched to fit): boards on two joists"""
    r = random.Random(5); p = Part("Deck")
    for i in range(8): y = -2 + i * .5; p.box((-.5, y + .02, -.12 + r.uniform(-.012, 0)), (.5 - r.uniform(0, .05), y + .48, 0), "Wood", .015, seg=1)
    for x in (-.36, .36): p.box((x - .05, -2, -.34), (x + .05, 2, -.12), "Wood", 0)
    p.box((-.48, -2, -.02), (-.44, 2, .015), "Wood", 0)
    return p


def board(name, way):
    """a corner's board: white with red arrows, on two stout posts; its face to -y"""
    p = Part(name)
    for x in (-.85, .85): p.box((x - .1, -.02, -.4), (x + .1, .18, 1.95), "Wood", .02, seg=1)
    p.box((-1.3, -.1, .75), (1.3, 0, 1.85), "White", .03, seg=1); p.box((-1.36, -.07, .69), (1.36, .03, 1.91), "Iron", .02, seg=1)
    for i in range(3):
        x = (-.8 + i * .75) * way; a = .3 * way
        p.plate([(x - a, .85), (x + a * .1, .85), (x + a * 1.3, 1.3), (x + a * .1, 1.75), (x - a, 1.75), (x + a * .2, 1.3)][::1 if way > 0 else -1], -.135, -.09, "Red", 0)
    return p


def headframe():
    """the winding tower over the mine, a landmark on the rim"""
    p = Part("Headframe"); high = 13
    for x in (-1, 1):
        for y in (-1, 1): p.beam((x * 2.6, y * 2.6, -1.5), (x * 1.3, y * 1.3, high), .5, .5, "Wood", .04)
        p.beam((x * 1.2, 1.2, high - 1), (x * 2, 8.5, -1.5), .5, .5, "Wood", .04)
    for i in range(3):
        z0, z1 = i * 4.1, i * 4.1 + 4.1; w0, w1 = 2.6 - 1.3 * (z0 + 1.5) / (high + 1.5), 2.6 - 1.3 * (z1 + 1.5) / (high + 1.5)
        for a in range(4):
            t = M.Rotation(a * math.pi / 2, 4, "Z"); p.beam(t @ V((-w0, -w0, z0)), t @ V((w1, -w1, z1)), .24, .24, "Wood", .02); p.beam(t @ V((-w1, -w1, z1)), t @ V((w1, -w1, z1)), .34, .34, "Wood", .02)
    p.box((-2, -2, high), (2, 2, high + .4), "Wood", .04, seg=1)
    for s in (-1, 1): p.beam((s * .55, -1.5, high + .4), (s * .45, 0, high + 2.3), .3, .3, "Wood", .02); p.beam((s * .55, 1.5, high + .4), (s * .45, 0, high + 2.3), .3, .3, "Wood", .02)
    p.lathe([(1.55, -.14), (1.75, -.14), (1.75, .14), (1.55, .14), (1.55, -.14)], "Red", 28, (0, 0, high + 2.3), "x")
    for i in range(4): a = i * math.pi / 4; d = V((0, math.cos(a), math.sin(a))) * 1.6; c = V((0, 0, high + 2.3)); p.beam(c - d, c + d, .14, .12, "Iron", 0, up=(1, 0, 0))
    p.box((-1.9, -2.5, 2.4), (1.9, 2.2, 5.2), "Iron", .04, seg=1); p.box((-.55, -2.56, 3), (.55, -2.48, 4.2), "Lamp", .02, seg=1)
    return p


hoodoo(0).done(); hoodoo(1).done(); frame().done(); trestle().done(); deck().done(); board("BoardL", -1).done(); board("BoardR", 1).done(); headframe().done()
