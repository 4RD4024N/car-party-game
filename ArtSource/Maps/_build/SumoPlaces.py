"""Five places to be pushed off: an aircraft carrier, a lava lake, a railway bridge, a dam and an offshore launch pad. Each has one thing it does by itself
(Unity's SumoRunner, SumoPlates, SumoJets), and its floor is laid out and painted round that."""
import math
from mathutils import Vector, noise
from SumoKit import moved, walk, triangles, middle, inside, outline as shape
from SumoTower import beam, mast, strip, guard, rect, ring_paint, tracks, bend

YELLOW, WHITE, RED, BLACK = 'Paint_dda32a', 'Paint_dcdcd2', 'Paint_b83a28', 'Paint_2b2e31'
STEEL, DARK = 'Metal_5d666c', 'Metal_3a4146'


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def fbm(x, z, s, seed=0.0):
    p = Vector((x / s, seed, z / s))
    return noise.noise(p) * 0.6 + noise.noise(p * 2.1) * 0.28 + noise.noise(p * 4.3) * 0.12


class At:
    """Draws into the map from a place of its own: x to its right, z ahead."""

    def __init__(self, b, x, y, z, yaw=0.0):
        self.b, self.o = b, (x, y, z)
        self.c, self.s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))

    def p(self, q):
        return (self.o[0] + q[0] * self.c + q[2] * self.s, self.o[1] + q[1], self.o[2] - q[0] * self.s + q[2] * self.c)

    def solid(self, part, faces, middle=None):
        self.b.solid(part, [[self.p(q) for q in f] for f in faces], self.p(middle) if middle else None)

    def sheet(self, part, rows, uvs, far=None):
        self.b.sheet(part, [[self.p(q) for q in r] for r in rows], uvs, self.p(far) if far else None)


def box(o, part, *a, **k):
    from SumoKit import Builder
    Builder.box(o, part, *a, **k)


def loft(o, part, sections):
    """Rings (z, half width, half height, height of the middle), eight sided, one after the other."""
    ring = lambda s: [(s[1] * a, s[3] + s[2] * u, s[0]) for a, u in ((1, 0.42), (0.55, 1), (-0.55, 1), (-1, 0.42), (-1, -0.42), (-0.55, -1), (0.55, -1), (1, -0.42))]
    for s, t in zip(sections, sections[1:]):
        A, B = ring(s), ring(t)
        m = (0, (s[3] + t[3]) / 2, (s[0] + t[0]) / 2)
        for i in range(8):
            j = (i + 1) % 8
            o.solid(part, [[A[i], A[j], B[j], B[i]]], m)
    for s, e in ((sections[0], 1), (sections[-1], -1)):
        o.solid(part, [ring(s)], (0, s[3], s[0] - e * (1 if sections[0][0] > sections[-1][0] else -1)))


def tube(o, part, x, y, r, rows, n=16):
    """A round body along z: (z, share of the radius) one after the other."""
    ring = lambda z, w: [(x + r * w * math.cos(2 * math.pi * i / n), y + r * w * math.sin(2 * math.pi * i / n), z) for i in range(n)]
    for (z0, w0), (z1, w1) in zip(rows, rows[1:]):
        A, B = ring(z0, w0), ring(z1, w1)
        for i in range(n):
            o.solid(part, [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]]], (x, y, (z0 + z1) / 2))
    m = (rows[0][0] + rows[-1][0]) / 2
    for z, w in (rows[0], rows[-1]):
        o.solid(part, [ring(z, w)], (x, y, m))


def panel(o, part, points, t):
    """A flat plate through points, t thick."""
    v = [Vector(p) for p in points]
    n = (v[1] - v[0]).cross(v[2] - v[0]).normalized() * t / 2
    A, B = [tuple(p + n) for p in v], [tuple(p - n) for p in v]
    k = len(v)
    o.solid(part, [A, B] + [[A[i], A[(i + 1) % k], B[(i + 1) % k], B[i]] for i in range(k)])


def cone(o, part, foot, way, r, long, n=18):
    """A flame: u round it, v from the nozzle to the tip."""
    d = Vector(way).normalized()
    u = d.cross(Vector((0, 1, 0)) if abs(d.y) < 0.9 else Vector((1, 0, 0))).normalized()
    v = d.cross(u)
    rows, uvs = [], []
    for t, w in ((0, 0.75), (0.12, 1.0), (0.4, 0.8), (0.75, 0.42), (1, 0.05)):
        rows.append([tuple(Vector(foot) + d * long * t + (u * math.cos(2 * math.pi * i / n) + v * math.sin(2 * math.pi * i / n)) * r * w) for i in range(n + 1)])
        uvs.append([(i / n, t) for i in range(n + 1)])
    for r0, r1, a0, a1 in zip(rows, rows[1:], uvs, uvs[1:]):
        c = sum((Vector(p) for p in r0[:-1] + r1[:-1]), Vector()) / (2 * n)
        o.sheet(part, [r0, r1], [a0, a1], tuple(c))


def patch_lines(b, x0, z0, x1, z1, material, w=0.35, y=0.03):
    for p, q in (((x0, z0), (x1, z0)), ((x1, z0), (x1, z1)), ((x1, z1), (x0, z1)), ((x0, z1), (x0, z0))):
        strip(b, material, p, q, w, y)


def dashes(b, material, p, q, w, long=2.0, gap=1.4, y=0.028):
    d = math.dist(p, q)
    n = max(1, int(d / (long + gap)))
    at = lambda s: (p[0] + (q[0] - p[0]) * s / d, p[1] + (q[1] - p[1]) * s / d)
    for k in range(n):
        s = (k + 0.5) * d / n - long / 2
        strip(b, material, at(s), at(s + long), w, y)


def hatch(b, x0, z0, x1, z1, step=1.6, w=0.55, y=0.026, material=YELLOW):
    """Slanting bars across a band, cut at its sides."""
    long_x = x1 - x0 > z1 - z0
    a0, a1, c0, c1 = (x0, x1, z0, z1) if long_x else (z0, z1, x0, x1)
    k = a0
    while k + (c1 - c0) + w <= a1:
        f = [(k, c0), (k + w, c0), (k + w + c1 - c0, c1), (k + c1 - c0, c1)]
        f = [(p[0], y, p[1]) if long_x else (p[1], y, p[0]) for p in f]
        b.solid(f'DECO_lines__{material}', [f], (f[0][0], -50, f[0][2]))
        k += step


def sea(b, y, reach=1500, near=7.0, fine=170):
    """Water with corners enough for its swell."""
    xs = [0.0]
    while xs[-1] < reach:
        xs.append(xs[-1] + (near if xs[-1] < fine else near * (1 + (xs[-1] - fine) / 40)))
    xs = [-x for x in xs[:0:-1]] + xs
    b.grid('WATER_sea__water', [[(x, y, z) for x in xs] for z in xs])


def tyre_marks(b, *runs, on='Slab_83847f'):
    for p, q, c in runs:
        tracks(b, bend(p, q, c), gap=1.6, w=0.24, material=on)


# --- the carrier ------------------------------------------------------------------------------------------------------------------

SEA = -21.0


def jet(o, pre='SOLID_jet', gear=True):
    """A twin-engined fighter with its nose at the origin, 15.4 m long."""
    skin, dark = 'Metal_8a969d', 'Metal_6b767d'
    loft(o, f'{pre}__{skin}', [(0, 0.05, 0.05, 1.95), (-1.4, 0.42, 0.4, 1.98), (-3.6, 0.7, 0.66, 2.05), (-6.2, 0.95, 0.72, 2.05), (-10.5, 1.15, 0.66, 2.02), (-14.4, 0.98, 0.46, 2.05)])
    loft(o, f'{pre}__Glass_2a3a45', [(-2.5, 0.12, 0.08, 2.62), (-3.5, 0.42, 0.42, 2.72), (-4.8, 0.44, 0.46, 2.76), (-6.4, 0.2, 0.16, 2.72)])
    loft(o, f'{pre}__{dark}', [(-6.3, 0.34, 0.24, 2.7), (-9.5, 0.42, 0.22, 2.62), (-13.5, 0.2, 0.12, 2.5)])
    for q in (-1, 1):
        box(o, f'{pre}__{dark}', q * 1.2, 1.5, -7.6, 0.75, 0.95, 3.4, bottom=True)
        box(o, f'{pre}__{BLACK}', q * 1.2, 1.58, -5.88, 0.62, 0.8, 0.06, bottom=True)
        panel(o, f'{pre}__{skin}', [(q * 0.6, 2.2, -3.6), (q * 1.5, 2.2, -6.9), (q * 0.6, 2.2, -6.9)], 0.12)
        panel(o, f'{pre}__{skin}', [(q * 1.0, 2.15, -6.6), (q * 5.4, 2.05, -9.9), (q * 5.4, 2.05, -11.3), (q * 1.0, 2.15, -12.0)], 0.2)
        panel(o, f'{pre}__{dark}', [(q * 2.2, 2.17, -11.2), (q * 4.4, 2.13, -10.9), (q * 4.4, 2.13, -11.5), (q * 2.2, 2.17, -11.85)], 0.2)
        box(o, f'{pre}__{WHITE}', q * 5.5, 1.96, -10.6, 0.18, 0.18, 2.9, bottom=True)
        panel(o, f'{pre}__{skin}', [(q * 0.9, 2.0, -12.9), (q * 3.2, 1.95, -14.6), (q * 3.2, 1.95, -15.6), (q * 0.9, 2.0, -15.0)], 0.14)
        panel(o, f'{pre}__{skin}', [(q * 0.95, 2.4, -11.0), (q * 1.45, 4.5, -13.3), (q * 1.45, 4.5, -14.5), (q * 0.95, 2.4, -14.4)], 0.14)
        panel(o, f'{pre}__{RED}', [(q * 1.45, 4.5, -13.3), (q * 1.6, 5.1, -13.9), (q * 1.6, 5.1, -14.75), (q * 1.45, 4.5, -14.5)], 0.15)
        loft(o, f'{pre}__{DARK}', [(-14.3, 0.42, 0.42, 2.05), (-15.4, 0.36, 0.36, 2.05)] if False else [(-14.3, 0.4, 0.4, 2.05), (-15.4, 0.33, 0.33, 2.05)]) if q > 0 else None
    for q in (-1, 1):
        sub = At(o.b, *o.p((q * 0.5, 0, 0)), math.degrees(math.atan2(o.s, o.c)))
        loft(sub, f'{pre}__{DARK}', [(-14.2, 0.42, 0.42, 2.05), (-15.4, 0.34, 0.34, 2.05)])
        box(sub, f'{pre}__Fabric_e8e4d8', q * 2.4, 1.45, -9.6, 0.3, 0.3, 2.8, bottom=True)
    if gear:
        for x, z in ((0, -3.4), (-1.35, -9.4), (1.35, -9.4)):
            box(o, f'{pre}__{WHITE}', x, 0.5, z, 0.16, 1.2, 0.16)
            box(o, f'{pre}__{BLACK}', x, 0, z, 0.3, 0.72, 0.72, bottom=True)


def carrier(b, plan):
    deck, lane = 'Deck_58636a', 'Deck_454e54'
    b.floors(lambda f: ('Metal', deck), band=0.7, edge=YELLOW, skirt='Metal_59656d', below=-1.6,
             patches=[(rect(-8.2, -37, 0.2, 46.1), lane), (rect(-1000, -1000, -999, -999), deck)])
    main = [tuple(p) for p in plan['floors'][0]['poly']]
    # the catapult: a steel slot with its lids, and the box it is worked from
    strip(b, 'Plate_6d767b', (-4, -36), (-4, 45.6), 1.1, 0.02)
    strip(b, BLACK, (-4, -36), (-4, 44.5), 0.13, 0.035)
    for q in (-1, 1):
        dashes(b, RED, (-4 + q * 4.2, -36), (-4 + q * 4.2, 45), 0.32, 2.4, 1.2)
    hatch(b, -8.0, 41.5, 0.0, 45.2)
    # the landing deck runs off over the port side
    a, c = (4.5, -36), (-28.5, 18.5)
    for q in (-6.5, 6.5):
        p, r = moved([a, c], q, False)
        r2 = (p[0] + (r[0] - p[0]) * 0.97, p[1] + (r[1] - p[1]) * 0.97)
        if q > 0:
            p, r2 = (p[0] + (r2[0] - p[0]) * 0.0, p[1]), (p[0] + (r2[0] - p[0]) * 0.84, p[1] + (r2[1] - p[1]) * 0.84)
        strip(b, WHITE, p, r2, 0.42, 0.024)
    dashes(b, YELLOW, a, (c[0] + 3, c[1] - 5), 0.4, 3.2, 2.6)
    # arresting wires
    for k in range(3):
        m = (a[0] + (c[0] - a[0]) * (0.10 + 0.13 * k), a[1] + (c[1] - a[1]) * (0.10 + 0.13 * k))
        d = Vector((c[0] - a[0], c[1] - a[1])).normalized()
        p, q = (m[0] - d.y * 7.6, m[1] + d.x * 7.6), (m[0] + d.y * 7.6, m[1] - d.x * 7.6)
        strip(b, BLACK, p, q, 0.12, 0.04)
        for e in (p, q):
            b.box('DECO_gear__' + STEEL, e[0], 0, e[1], 0.9, 0.12, 0.9, 30)
    tyre_marks(b, ((-2, -30), (-27, 12), (-15, -10)), ((20, 24), (2, -8), (6, 12)), ((-14, 40), (10, 30), (0, 34)), ((8, -28), (18, -4), (8, -10)), on='Deck_363d41')
    # the lift is down: a square hole in the edge, its floor eight metres below
    b.box('SOLID_lift__' + deck, 18.6, -8.6, 12, 11.6, 0.6, 13.6)
    for z in (5.4, 18.6):
        for x in (13.4, 23.6):
            b.box('DECO_lift__' + STEEL, x, -9, z, 0.5, 8.6, 0.5)
    b.box('DECO_lift__' + BLACK, 11.9, -8, 12, 0.8, 7.4, 13)
    hatch(b, 9.9, 5.2, 11.7, 18.8)
    # the island
    I, grey, pale = 'SOLID_island__', 'Metal_7c8a93', 'Metal_93a0a8'
    b.box(I + grey, 20.6, -0.1, -24, 7.2, 6.4, 19)
    b.box(I + pale, 20.4, 6.3, -23, 7.8, 3.4, 15.5, bottom=True)
    b.box('DECO_island__Glass_21333f', 20.4, 7.6, -23, 7.95, 1.15, 15.65, bottom=True)
    b.box(I + grey, 20.8, 9.7, -23.5, 6.0, 3.2, 11)
    b.box('DECO_island__Glass_21333f', 20.8, 11.2, -22.2, 6.7, 1.1, 8.6, bottom=True)
    b.box(I + pale, 20.8, 12.9, -23.5, 6.6, 0.4, 11.6, bottom=True)
    b.box(I + grey, 21.2, 13.3, -27, 4.0, 5.4, 4.6, taper=0.14)
    mast(b, 'DECO_mast__' + grey, 20.8, -21, 13.2, 27, 2.0, 2.8, 0.26)
    for y, w in ((18.5, 6.5), (22, 4.6), (25.2, 3.0)):
        b.box('DECO_mast__' + pale, 20.8, y, -21, w, 0.24, 1.2, bottom=True)
    b.box('DECO_mast__' + pale, 20.8, 27, -21, 5.2, 1.9, 0.5, 24, bottom=True)
    b.ball('DECO_domes__Paint_d6d9d4', 21.2, 20.2, -27, 1.8, 14)
    b.ball('DECO_domes__Paint_d6d9d4', 19.0, 14.6, -18.8, 1.3, 12)
    for z in (-31, -27.5, -20, -16.5):
        b.box('DECO_island__' + DARK, 16.96, 0.2, z, 0.12, 2.2, 1.1)
        b.box('DECO_alarm__Glow_ff3a20_hot' if z in (-27.5, -20) else 'DECO_island__Glow_ffe2b0_hot', 16.9, 3.1, z, 0.2, 0.3, 0.7, bottom=True)
    for k in range(4):
        b.box('DECO_island__' + STEEL, 16.7, 4.6 + k * 0.45, -24, 0.1, 0.08, 18.6, bottom=True)
    b.box('DECO_island__' + RED, 17.0, 5.6, -24, 0.12, 0.5, 19.06, bottom=True)
    # aft: blast deflectors, the crash barrier, and the air group behind it
    b.box('COL_barrier__none', -17, -0.2, -36.4, 34.6, 6, 0.8)
    b.box('COL_barrier__none', 9, -0.2, -36.4, 20, 6, 0.8)
    for x in (-31, -21, -11.5, 3.5, 13.5):
        w = 8.0 if x not in (-11.5, 3.5) else 5.6
        for k in range(3):
            e = x + (k - 1) * w / 3
            panel(b, 'DECO_deflector__Plate_7a8489', [(e - w / 6 + 0.08, 0.1, -36.9), (e + w / 6 - 0.08, 0.1, -36.9), (e + w / 6 - 0.08, 2.6, -38.5), (e - w / 6 + 0.08, 2.6, -38.5)], 0.18)
        strip(b, RED, (x - w / 2, -35.9), (x + w / 2, -35.9), 0.4, 0.04)
        beam(b, 'DECO_deflector__' + STEEL, (x, 0, -39.4), (x, 2.3, -38.2), 0.3)
    aft = [(-34, -36), (-30, -120), (-24, -150), (22, -150), (26, -120), (26, -36)]
    v, t = triangles([aft])
    for q in t:
        if inside(middle(v, q), aft):
            b.face('DECO_aft__' + deck, [(v[i][0], 0, v[i][1]) for i in q][::-1])
    for p, q in zip(aft, aft[1:]):
        b.solid('DECO_aft__Metal_59656d', [[(p[0], 0, p[1]), (q[0], 0, q[1]), (q[0], -1.6, q[1]), (p[0], -1.6, p[1])]], (0, 0, -90))
    strip(b, WHITE, (12, -140), (4.5, -40), 0.4)
    for k, (x, z, yaw) in enumerate(((16, -52, -58), (17, -64, -58), (18, -76, -58), (18, -88, -58), (-22, -50, 118), (-22, -64, 118), (-21, -96, 100))):
        jet(At(b, x - 6, 0, z + 5, yaw), 'DECO_parked')
    # one still on the arena, chained down by the port edge; its tractor
    J = At(b, -24.5, 0, -22, 38)
    jet(J, 'DECO_jet')
    b.box('COL_jet__none', *J.p((0, 0, -8))[:3], 2.8, 2.9, 13, 38)
    tug(b, -13.5, -26, 72)
    tug(b, 20.5, 26.5, -30)
    carts(b, 9.5, 41, 0)
    carts(b, -28, 3.5, 90)
    # catwalks and nets along the edge, below the deck
    for i, (p, q) in enumerate(zip(main, main[1:] + main[:1])):
        n = Vector((q[1] - p[1], p[0] - q[0])).normalized()
        if shape(plan['floors'][0])[0] != main[0] or True:
            c = ((p[0] + q[0]) / 2 + n.x, (p[1] + q[1]) / 2 + n.y)
            if b.ground.at(c):
                n = -n
        long = math.dist(p, q)
        if long < 9 or p[1] == q[1] == -36 or (11 < p[0] < 13 and 11 < q[0] < 13) or p[1] == q[1]:
            continue
        for e in walk([p, q], 3.0):
            beam(b, 'DECO_nets__' + STEEL, (e[0], -1.3, e[1]), (e[0] + n.x * 2.0, -0.9, e[1] + n.y * 2.0), 0.14)
        f = [(p[0], -1.35, p[1]), (q[0], -1.35, q[1]), (q[0] + n.x * 2.0, -0.95, q[1] + n.y * 2.0), (p[0] + n.x * 2.0, -0.95, p[1] + n.y * 2.0)]
        for up in (-50, 50):
            b.solid('DECO_nets__Fabric_4a5357', [f], (f[0][0], up, f[0][2]))
        beam(b, 'DECO_nets__' + STEEL, f[3], f[2], 0.16)
    hull(b)
    sea(b, SEA)
    for x, z, yaw, s in ((-330, 210, 8, 1.0), (420, 60, -6, 1.0), (240, 620, 3, 1.1)):
        frigate(b, x, z, yaw, s)
    # the runner: the jet on the catapult
    R = At(b, 0, 0, 0)
    before = set(b.parts)
    jet(R, 'RUN_jet')
    for q in (-1, 1):
        cone(R, 'RUN_plume__Plume_ff8a4a', (q * 0.5, 2.05, -15.3), (0, 0, -1), 0.42, 7.5)
    b.run = dict(x=-4, y=0, z=-36, yaw=0, speed=0, push=9.5, lead=0, lane=82, length=15.4, width=8.4, boxes=[0, 1.55, -7.7, 2.7, 2.4, 14.6])


def tug(b, x, z, yaw):
    o = At(b, x, 0, z, yaw)
    box(o, 'SOLID_tug__Metal_dda32a', 0, 0.3, 0, 1.9, 0.65, 3.4, bottom=True)
    box(o, 'SOLID_tug__Metal_dda32a', 0, 0.95, -0.9, 1.7, 0.5, 1.4)
    box(o, 'SOLID_tug__' + BLACK, 0, 0.95, 0.5, 1.2, 0.35, 0.7)
    for q in (-1, 1):
        for e in (-1.1, 1.1):
            box(o, 'DECO_tug__' + BLACK, q * 0.9, 0, e, 0.32, 0.75, 0.75)


def carts(b, x, z, yaw):
    """Crates and a fuel bowser's hose reel, lashed down."""
    o = At(b, x, 0, z, yaw)
    for k, (a, c, w, h) in enumerate(((-1.5, 0, 1.5, 1.2), (0.2, 0.2, 1.5, 1.2), (-0.6, 0.1, 1.4, 1.0))):
        y = 1.2 if k == 2 else 0
        box(o, 'SOLID_carts__Fabric_5f665a', a, y, c, w, h, 1.3, k * 3)
        for q in (-0.38, 0.38):
            box(o, 'DECO_carts__' + BLACK, a + q, y, c, 0.1, h + 0.03, 1.34, k * 3)
    box(o, 'SOLID_carts__Metal_8d9496', 1.95, 0.25, 0, 1.3, 1.1, 1.9)
    box(o, 'DECO_carts__' + YELLOW, 1.95, 1.35, 0, 1.0, 0.12, 1.5, bottom=True)


def hull(b):
    """Flared at the bow, plumb amidships, ending square."""
    half = lambda z, y: max(0.4, (15.5 + 3.5 * (y > -9)) * (1 - smooth(6, 66 - (SEA - y) * -0.55, z) ** 1.6))
    zs = [-150, -148, -120, -90, -60, -30, 0, 10, 20, 28, 36, 43, 49, 54, 58, 62]
    ys = [-1.6, -5, -9.5, -15, SEA - 3]
    for q in (-1, 1):
        rows = []
        for y in ys:
            line = []
            for z in zs:
                zz = z if z < 40 else 40 + (z - 40) * (0.42 + 0.0 * y) * (1 - 0.35 * smooth(-1.6, SEA, y))
                line.append((q * half(z, y) - 3, y, zz))
            rows.append(line)
        for r0, r1 in zip(rows, rows[1:]):
            for i in range(len(zs) - 1):
                b.solid('DECO_hull__Metal_64727b_runs', [[r0[i], r0[i + 1], r1[i + 1], r1[i]]], (-3, -10, min(zs[i], 30)))
        # the boot topping
        for i in range(len(zs) - 1):
            p, r = rows[-1][i], rows[-1][i + 1]
            u, w = rows[-2][i], rows[-2][i + 1]
            lift = lambda a, c, t: (a[0] + (c[0] - a[0]) * t + q * 0.06, a[1] + (c[1] - a[1]) * t, a[2] + (c[2] - a[2]) * t)
            b.solid('DECO_hull__' + BLACK, [[lift(p, u, 0.62), lift(r, w, 0.62), r, p]], (-3, -10, min(zs[i], 30)))
    b.solid('DECO_hull__Metal_64727b_runs', [[(-22, -1.6, -150), (16, -1.6, -150), (13, SEA - 3, -150), (-19, SEA - 3, -150)]], (0, -5, 0))
    # sponsons carry the overhanging deck
    for f in ([(-34, -1.6, 8), (-34, -1.6, -110), (-20, -11, -104), (-20, -11, 2)], [(26, -1.6, 4), (26, -1.6, -110), (15, -10, -104), (15, -10, 0)],
              [(-19, -1.6, 46), (-19, -1.6, 30), (-34, -1.6, 8), (-20, -11, 2), (-17, -11, 34)], [(24, -1.6, 30), (24, -1.6, 19), (14, -10, 19), (12, -10, 28)],
              [(15, -1.6, 46), (24, -1.6, 30), (12, -10, 28), (6, -10, 43)], [(-19, -1.6, 46), (15, -1.6, 46), (3, -9, 47), (-9, -9, 47)]):
        b.solid('DECO_hull__Metal_59656d_runs', [f], (-3, 0, sum(p[2] for p in f) / len(f) - (12 if f[0][2] == 46 else 0)))
    # water torn white along her side
    for q in (-1, 1):
        rows, uvs = [], []
        for k in range(20):
            z = 48 - k * 13
            w = 7.0
            rows.append([(-3 + q * (15.0 * smooth(56, 10, z) - 1.5), SEA + 1.1, z), (-3 + q * (15.0 * smooth(56, 10, z) + w), SEA + 0.7, z)])
            uvs.append([(0, k * 13), (w, k * 13)])
        b.sheet('DECO_wake__Flow_33606f_side', rows, uvs)
    rows = [[(x, SEA + 1.0, -148 - k * 22) for x in (-26 - k * 2, -3, 20 + k * 2)] for k in range(14)]
    b.sheet('DECO_wake__Flow_33606f_wake', rows, [[(0, k * 22), (21, k * 22), (42, k * 22)] for k in range(14)])


def frigate(b, x, z, yaw, s):
    o = At(b, x, SEA, z, yaw)
    g = 'Metal_74828b'
    zs = [(-60, 6.5), (-40, 7.5), (0, 8), (30, 6.8), (50, 3.5), (64, 0.2)]
    for (z0, w0), (z1, w1) in zip(zs, zs[1:]):
        for q in (-1, 1):
            o.solid('DECO_escort__' + g, [[(q * w0 * s, 7 + (z0 > 30) * 1.5, z0 * s), (q * w1 * s, 7 + (z1 > 30) * 1.5, z1 * s), (q * w1 * 0.8 * s, -2, z1 * s), (q * w0 * 0.8 * s, -2, z0 * s)]], (0, 0, 0))
        o.solid('DECO_escort__Metal_5d6a72', [[(-w0 * s, 7, z0 * s), (w0 * s, 7, z0 * s), (w1 * s, 7, z1 * s), (-w1 * s, 7, z1 * s)]], (0, 0, 0))
    for a, y, w, h, d in ((8, 7, 12, 7, 34), (14, 14, 10, 5, 16), (-22, 7, 11, 6, 18), (-6, 14, 6, 6, 9)):
        box(o, 'DECO_escort__' + g, 0, y, a * s, w * s, h, d * s, taper=0.08)
    box(o, 'DECO_escort__' + g, 0, 19, 12, 2, 16, 2, taper=0.5)
    box(o, 'DECO_escort__Glass_21333f', 0, 16, 14.2 * s, 9.6 * s, 1.2, 16 * s)


# --- the volcano ------------------------------------------------------------------------------------------------------------------

LAVA = -8.0


def volcano(b, plan):
    hub, crust = 'Basalt_5a5053_warm', 'Slab_b8a27c'
    b.floors(lambda f: ('Stone', hub), band=0.8, edge=crust, skirt='Rock_40383b', below=LAVA - 3)
    # what can go: three pieces between each pair of ribs, with ragged seams between them
    ribs = [90, 210, 330]
    n = 0
    R0, R1 = 14.6, 28.0
    for r in ribs:
        lo, hi = r + 0, r + 120
        for k in range(3):
            seam = lambda i, t: (lo + (hi - lo) * i / 3) + (0 if i in (0, 3) else 2.2 * math.sin(t * 7 + i * 3 + r))
            path = []
            steps = 7
            side = lambda i, q: [edge_point(i, seam, lo, hi, R0 + (R1 - R0) * t / steps, t / steps, q) for t in range(steps + 1)]
            left, right = side(k, 0.17), side(k + 1, -0.17)
            a0, a1 = [math.degrees(math.atan2(p[1], p[0])) for p in (left[-1], right[-1])]
            a1 += 360 * (a1 < a0)
            outer = []
            for j in range(1, 9):
                a = math.radians(a0 + (a1 - a0) * j / 9)
                rr = R1 + 1.3 * noise.noise(Vector((math.cos(a) * 3, 5, math.sin(a) * 3))) + 0.5
                outer.append((rr * math.cos(a), rr * math.sin(a)))
            a0, a1 = [math.degrees(math.atan2(p[1], p[0])) for p in (left[0], right[0])]
            a1 += 360 * (a1 < a0)
            back = [(R0 * math.cos(math.radians(a1 + (a0 - a1) * j / 6)), R0 * math.sin(math.radians(a1 + (a0 - a1) * j / 6))) for j in range(1, 6)]
            loop = left + outer + right[::-1] + back
            floe(b, n, loop, R1)
            n += 1
    # the plug of an older eruption: columns of basalt
    for ring, count in ((0, 1), (1.75, 6), (3.45, 11)):
        for i in range(count):
            a = 2 * math.pi * i / count + ring
            h = 10.5 - ring * 1.9 + b.random.uniform(-1.4, 1.4)
            x, z = ring * math.cos(a), ring * math.sin(a)
            prism(b, 'SOLID_plug__Rock_57494b' if (i + count) % 2 else 'SOLID_plug__Rock_463c3f', x, z, 0.98, h)
    ring_paint(b, 4.75, 0.5, 'Glow_ff4a10_hot', y=0.03, dash=1.7, gap=1.1)
    # broken columns lie about
    for x, z, yaw, long in ((9.4, -7.5, 30, 3.4), (-10.6, 3.2, 100, 2.8), (1.8, 10.8, -14, 3.0)):
        lying(b, x, z, yaw, long)
    # the lake and the walls round it
    b.sheet('DECO_lake__Lava_ff6a10', [[(-260, LAVA, z), (260, LAVA, z)] for z in (-260, 260)], [[(0, 0), (1, 0)], [(0, 1), (1, 1)]])
    gap = math.radians(62)       # a breach the last flow went out by

    def wall(x, z):
        r, a = math.hypot(x, z), math.atan2(z, x)
        if r < 92:
            return None
        away = abs(math.atan2(math.sin(a - gap), math.cos(a - gap)))
        rough = fbm(x, z, 46, 3) * 26 + fbm(x, z, 13, 8) * 6
        edge = 128 + 20 * fbm(math.cos(a) * 40, math.sin(a) * 40, 22, 1)
        up = smooth(edge - 26, edge + 88, r)
        top = 92 - 74 * (1 - smooth(0.12, 0.62, away))
        steps = math.floor(up * 5) / 5 + smooth(0.55, 1.0, (up * 5) % 1) / 5
        return LAVA - 6 + (steps * 0.7 + up * 0.3) * top + rough * up * 1.1
    b.land(wall, 'Strata_5a4a49_cap74625c', 300, 5.0)
    # lava comes down in three places
    for a, w in ((math.radians(205), 13), (math.radians(300), 8), (math.radians(128), 10)):
        rows, uvs, run, last = [], [], 0.0, None
        for k in range(44):
            r = 184 - k * 2.2
            bend = a + 0.10 * noise.noise(Vector((k * 0.13, a, 0)))
            x, z = r * math.cos(bend), r * math.sin(bend)
            nx, nz = -math.sin(a), math.cos(a)
            ww = w * (0.35 + 0.65 * smooth(0, 26, k) + 0.35 * noise.noise(Vector((k * 0.21, a * 3, 4)))) * 0.75
            mid = max(max(wall(x + q * math.cos(a), z + q * math.sin(a)) or LAVA for q in (-5, -2.5, 0, 2.5, 5)), LAVA) + 2.6
            row = [(x + nx * ww * e, max(max(wall(x + nx * ww * e, z + nz * ww * e) or LAVA, LAVA), mid - 0.6) + 1.8 - abs(e) * 1.6, z + nz * ww * e) for e in (-1, -0.5, 0, 0.5, 1)]
            if last:
                run += math.dist(last, row[2])
            last = row[2]
            rows.append(row)
            uvs.append([(e * ww / 16, -run / 16) for e in (-1, -0.5, 0, 0.5, 1)])
            if row[2][1] <= LAVA + 1.4 and k > 8:
                break
        b.sheet('DECO_falls__LavaFall_ff6a10', rows, uvs)
    # crust adrift
    for _ in range(46):
        a, r = b.random.uniform(0, 6.28), b.random.uniform(38, 112)
        s = b.random.uniform(1.5, 6.5)
        prism(b, 'DECO_drift__Rock_3b3336', r * math.cos(a), r * math.sin(a), s, 1.2 + s * b.random.uniform(0.05, 0.3), LAVA - 0.8, b.random.randint(5, 8), 0.72)
    for k in range(5):
        a = k * 1.257
        b.lamp(33 * math.cos(a), LAVA + 5, 33 * math.sin(a), (1, 0.42, 0.12), 90, 46)


def edge_point(i, seam, lo, hi, r, t, q):
    """Along a seam; the outer two run beside a rib."""
    if i in (0, 3):
        a = math.radians(lo if i == 0 else hi)
        off = 4.35 if i == 0 else -4.35
        return (r * math.cos(a) - off * math.sin(a), r * math.sin(a) + off * math.cos(a))
    a = math.radians(seam(i, t))
    return (r * math.cos(a) - q * math.sin(a), r * math.sin(a) + q * math.cos(a))


def floe(b, n, loop, outer):
    """A piece of the crust, four metres thick, with its open side marked."""
    top, side, rim = f'PLATE_{n}_top__Basalt_625659_hot', f'PLATE_{n}_side__Rock_40383b', f'PLATE_{n}_rim__Slab_b8a27c'
    inner = moved(loop, 0.8) if area(loop) > 0 else moved(loop[::-1], 0.8)
    v, t = triangles([loop, inner])
    for q in t:
        m = middle(v, q)
        if not inside(m, loop):
            continue
        edge = math.hypot(*m) > outer - 0.7 and not inside(m, inner)
        b.face(rim if edge else top, [(v[i][0], 0, v[i][1]) for i in q][::-1])
    c = (sum(p[0] for p in loop) / len(loop), -2, sum(p[1] for p in loop) / len(loop))
    low = [(p[0] + (c[0] - p[0]) * 0.2, p[1] + (c[2] - p[1]) * 0.2) for p in loop]
    for i in range(len(loop)):
        j = (i + 1) % len(loop)
        b.solid(side, [[(loop[i][0], 0, loop[i][1]), (loop[j][0], 0, loop[j][1]), (low[j][0], -4.5, low[j][1]), (low[i][0], -4.5, low[i][1])]], c)


def area(p):
    return sum(a[0] * c[1] - c[0] * a[1] for a, c in zip(p, p[1:] + p[:1])) / 2


def prism(b, part, x, z, r, h, y=-0.1, n=6, top=1.0):
    lo = [(x + r * math.cos(2 * math.pi * i / n + x), y, z + r * math.sin(2 * math.pi * i / n + x)) for i in range(n)]
    hi = [(x + (p[0] - x) * top, y + h, z + (p[2] - z) * top) for p in lo]
    b.solid(part, [[lo[i], hi[i], hi[(i + 1) % n], lo[(i + 1) % n]] for i in range(n)] + [hi], (x, y + h / 2, z))


def lying(b, x, z, yaw, long, r=0.62):
    o = At(b, x, r * 0.8, z, yaw)
    ring = lambda e: [(r * math.cos(math.pi * i / 3), r * math.sin(math.pi * i / 3), e) for i in range(6)]
    A, B = ring(-long / 2), ring(long / 2)
    o.solid('SOLID_plug__Rock_57494b', [[A[i], A[(i + 1) % 6], B[(i + 1) % 6], B[i]] for i in range(6)] + [A, B])


# --- the railway bridge -----------------------------------------------------------------------------------------------------------

RIVER = -92.0


def viaduct(b, plan):
    slab, old, new = 'Screed_a3a39c', 'Slab_8b8c86', 'Screed_b2b0a6'
    timber = 'Wood_77604a'
    patches = [(rect(-40, -3.3, 40, 3.3), timber), (rect(-34, -30, -18, -9), old), (rect(-2, -30, 14, -9), new), (rect(-14, 9, 2, 28), new), (rect(18, 9, 34, 28), old),
               (rect(-40, -9, -20, -3.3), new), (rect(20, 3.3, 40, 9), old)]
    b.floors(lambda f: ('Concrete', slab), band=0.75, edge=YELLOW, skirt='Concrete_8d8b83_runs', below=-1.5, patches=patches)
    # sleepers to be seen between the boards, and the rails let in
    for k in range(80):
        strip(b, 'Wood_54422f', (-39.5 + k, -3.2), (-39.5 + k, 3.2), 0.12, 0.012)
    for q in (-1, 1):
        strip(b, BLACK, (-40, q * 0.86), (40, q * 0.86), 0.34, 0.02)
        b.box('DECO_rails__Metal_9aa3a8', 0, 0, q * 0.78, 80, 0.06, 0.1)
        strip(b, YELLOW, (-39.2, q * 3.9), (39.2, q * 3.9), 0.3)
        hatch(b, -39, *(sorted((q * 4.3, q * 5.5))[:1]), 39, sorted((q * 4.3, q * 5.5))[1], step=2.2, w=0.7)
    for x in (-18, -2, 14):
        strip(b, 'Paint_6b6a64', (x, -29.2), (x, -9), 0.1)
    for x in (-14, 2, 18):
        strip(b, 'Paint_6b6a64', (x, 9), (x, 27.2), 0.1)
    # loading bays, painted
    for x in (-29, -22.5):
        patch_lines(b, x - 2.6, -28, x + 2.6, -15, WHITE, 0.22)
    for x in (22, 28.5):
        patch_lines(b, x - 2.6, 13, x + 2.6, 26, WHITE, 0.22)
    tyre_marks(b, ((-26, -24), (6, 14), (-14, 0)), ((26, 22), (-8, -14), (8, 6)), ((-34, 2), (4, -24), (-6, -4)))
    # the signal gantry over the line: the way across is under it
    red = 'Metal_a8442e'
    for q in (-1, 1):
        for x in (-1.1, 1.1):
            b.box('SOLID_gantry__' + red, x, -0.1, q * 7.6, 0.55, 8.2, 0.55)
        for y in (1.6, 3.8, 6.0):
            b.box('DECO_gantry__' + red, 0, y, q * 7.6, 2.2, 0.3, 0.3, bottom=True)
        b.box('SOLID_gantry__Concrete_9c9a92', 0, -0.1, q * 7.6, 3.4, 0.8, 1.5)
    for x in (-1.1, 1.1):
        for y in (7.8, 9.6):
            b.box('DECO_gantry__' + red, x, y, 0, 0.36, 0.36, 16, bottom=True)
        for k in range(8):
            z = -7.6 + k * 1.9
            beam(b, 'DECO_gantry__' + red, (x, 8, z), (x, 9.7, z + 0.95), 0.2)
            beam(b, 'DECO_gantry__' + red, (x, 9.7, z + 0.95), (x, 8, z + 1.9), 0.2)
    b.box('DECO_gantry__Plate_6d767b', 0, 9.95, 0, 2.7, 0.1, 16, bottom=True)
    for q in (-1, 1):
        for z in (-2.6, 2.6):
            b.box('DECO_gantry__' + BLACK, q * 1.5, 5.9, z, 0.35, 2.3, 1.1, bottom=True)
            for up in (6.2, 7.2):
                b.box('DECO_alarm__Glow_ff2a18_hot', q * 1.72, up, z, 0.12, 0.62, 0.62, bottom=True)
    # crossing lamps out by both ends
    for x, z in ((-36.5, -7.4), (36.5, 7.4), (-36.5, 7.4), (36.5, -7.4)):
        b.box('SOLID_post__' + STEEL, x, 0, z, 0.34, 3.6, 0.34)
        b.box('DECO_post__' + BLACK, x, 2.7, z, 1.6, 0.6, 0.3, bottom=True)
        b.box('DECO_alarm__Glow_ff2a18_hot', x - 0.5, 2.8, z, 0.42, 0.42, 0.42, bottom=True)
        b.box('DECO_alarm__Glow_ff2a18_hot', x + 0.5, 2.8, z, 0.42, 0.42, 0.42, bottom=True)
    # goods on the yards
    crate_box(b, -10.5, -26.4, 90, 'Corrugated_2f6d86')
    crate_box(b, -10.5, -26.4, 90, 'Corrugated_b5552f', 2.6)
    crate_box(b, 8.2, 24.6, 84, 'Corrugated_c79a34')
    crate_box(b, 31.4, 12.6, 0, 'Corrugated_54806a', solid=True)
    for x, z in ((-30.6, -11.6), (10.6, -12.5), (-11, 12.5)):
        logs(b, x, z, 90 if x > 0 else 0)
    # a travelling crane over the south yard
    yel = 'Metal_dda32a'
    for x in (-4.4, 11.4):
        for z in (-25, -13):
            b.box('SOLID_crane__' + yel, x, 0, z, 0.8, 8.6, 0.8)
        b.box('DECO_crane__' + yel, x, 0.2, -19, 0.7, 0.9, 13.4, bottom=True)
        b.box('DECO_crane__' + yel, x, 7.7, -19, 0.7, 0.9, 13.4, bottom=True)
    b.box('DECO_crane__' + yel, 3.5, 8.6, -19, 18.5, 1.3, 1.5, bottom=True)
    b.box('DECO_crane__' + DARK, 3.0, 7.7, -19, 2.4, 0.9, 2.2, bottom=True)
    b.box('DECO_crane__' + BLACK, 3.0, 5.4, -19, 0.12, 2.3, 0.12)
    b.box('DECO_crane__' + RED, 3.0, 4.6, -19, 0.6, 0.8, 0.5, bottom=True)
    for path in ([(-33.7, -29), (-33.7, -19)], [(13.7, -28), (13.7, -20)], [(33.7, 14), (33.7, 27)], [(-13.7, 18), (-13.7, 27.5)], [(-8, 27.7), (3, 27.7)]):
        guard(b, path)
    # the line goes on over open girders: nothing to drive on
    for q in (-1, 1):
        for z in (-1.35, 1.35):
            b.box('DECO_line__' + red, q * 96, -2.0, z, 112, 1.9, 0.5, bottom=True)
            b.box('DECO_rails__Metal_9aa3a8', q * 96, 0, math.copysign(0.78, z), 112, 0.06, 0.12)
        for k in range(112):
            b.box('DECO_line__Wood_54422f', q * (40.6 + k), -0.18, 0, 0.3, 0.16, 3.6, bottom=True)
        for k in range(10):
            x = q * (44 + k * 11)
            beam(b, 'DECO_line__' + red, (x, -1.8, -1.3), (x + q * 5.5, -1.8, 1.3), 0.2)
        tunnel(b, q)
    # the arch under it
    N, crown, spring = 16, -4.5, -74.0
    X = lambda k: -104 + 208 * k / N
    arch = lambda x: crown + (spring - crown) * (x / 104) ** 2
    for z in (-8, 8):
        for deep in (0, -5.2):
            for k in range(N):
                w = 1.0
                beam(b, 'DECO_arch__' + red, (X(k), arch(X(k)) + deep, z * (1 + 0.5 * (X(k) / 104) ** 2)), (X(k + 1), arch(X(k + 1)) + deep, z * (1 + 0.5 * (X(k + 1) / 104) ** 2)), w)
        for k in range(N + 1):
            zz = z * (1 + 0.5 * (X(k) / 104) ** 2)
            beam(b, 'DECO_arch__' + red, (X(k), arch(X(k)), zz), (X(k), arch(X(k)) - 5.2, zz), 0.5)
            if k < N:
                z2 = z * (1 + 0.5 * (X(k + 1) / 104) ** 2)
                beam(b, 'DECO_arch__' + red, (X(k), arch(X(k)) - 5.2 * (k % 2), zz), (X(k + 1), arch(X(k + 1)) - 5.2 * ((k + 1) % 2), z2), 0.5)
            if arch(X(k)) < -6:
                beam(b, 'DECO_arch__' + red, (X(k), arch(X(k)), zz), (X(k), -1.5, z * 0.16 if abs(X(k)) > 41 else z), 0.8)
                if z > 0:
                    beam(b, 'DECO_arch__' + red, (X(k), arch(X(k)) * 0.5, -(zz + z) * 0.35), (X(k), arch(X(k)) * 0.5, (zz + z) * 0.35), 0.5)
    for k in range(0, N, 1):
        z0, z1 = [8 * (1 + 0.5 * (X(j) / 104) ** 2) for j in (k, k + 1)]
        beam(b, 'DECO_arch__' + red, (X(k), arch(X(k)), -z0), (X(k + 1), arch(X(k + 1)), z1), 0.4)
        beam(b, 'DECO_arch__' + red, (X(k), arch(X(k)), z0), (X(k + 1), arch(X(k + 1)), -z1), 0.4)
    # under the yards: girders, and towers down to the rock
    for x0, x1, z0, z1 in ((-34, 14, -30, -9), (-14, 34, 9, 28)):
        for k in range(6):
            x = x0 + 1 + (x1 - x0 - 2) * k / 5
            b.box('DECO_under__' + red, x, -3.0, (z0 + z1) / 2, 0.6, 1.5, z1 - z0 - 1, bottom=True)
        for x in (x0 + 7, x1 - 7):
            z = z0 + 5 if z0 < 0 else z1 - 5
            mast(b, 'DECO_under__' + red, x, z, ground_v(x, z) - 3, -3.0, 6.5, 9.0, 0.7)
            b.box('DECO_under__Concrete_9c9a92_runs', x, ground_v(x, z) - 6, z, 10, 8, 10)
    # the gorge
    b.land(ground_v, 'Strata_9a948a_cap66794a', 430, 6.5, paint=lambda x, z, y, up: 'Gravel_a29d90' if y < RIVER + 3.5 else None,
           # the hillside is open where the line goes into it
           hole=lambda x, z: abs(z) < 15.6 and MOUTH - 0.7 < abs(x) < MOUTH + 2, lines=[q * (MOUTH + d) for q in (-1, 1) for d in (-0.6, 1.8)])
    b.water(RIVER, 420)
    rows, uvs = [], []
    for k in range(24):
        x, y = 150 - k * 3.0, 0
        rows.append([(x, ground_v(x, z) + 1.2, z) for z in (96, 99, 102, 105)])
        uvs.append([(e, sum(math.dist(rows[j][1], rows[j + 1][1]) for j in range(k))) for e in (0, 3, 6, 9)])
        if rows[-1][1][1] < RIVER + 2:
            break
    b.sheet('DECO_fall__Flow_4c828a_white', rows, uvs)
    trees = ['Art/Drift/PassGenerated/Vegetation/Pine0', 'Art/Drift/PassGenerated/Vegetation/Pine1', 'Art/Drift/PassGenerated/Vegetation/Pine2']

    def soft(x, z):
        y = ground_v(x, z)
        if y < RIVER + 5 or y > 80 or abs(z) < 26 and abs(x) > 74:
            return False
        return abs(ground_v(x + 2, z) - y) + abs(ground_v(x, z + 2) - y) < 2.3
    b.scatter(trees, 330, soft, ground_v, 6.5, (9.0, 17.0), 330)
    train(b)
    b.run = dict(x=-40, y=0, z=0, yaw=90, speed=20, push=0, lead=118, lane=80, length=TRAIN, width=6.4, boxes=BOXES)


MOUTH, BORE, SPRINGING = 139.0, 4.3, 4.4


def tunnel(b, q):
    """Where the line goes into the mountain: a cut stone front, and a lined bore behind it long enough for the whole train."""
    stone, trim, ring = 'Stone_8d8a80', 'Stone_a8a497', 'Stone_b9b4a4'
    X = lambda d: q * (MOUTH + d)
    N = 14
    arch = [(-BORE, -1.0)] + [(-BORE * math.cos(math.pi * i / N), SPRINGING + BORE * math.sin(math.pi * i / N)) for i in range(N + 1)] + [(BORE, -1.0)]
    half, top, deep = 15.5, 17.0, 25.0
    # the front round the opening
    rim = [(-half, -1.0), (-half, SPRINGING)] + [(max(-half, min(half, -half * 1.35 * math.cos(math.pi * i / N))), min(top, SPRINGING + 17 * math.sin(math.pi * i / N))) for i in range(1, N)] + [(half, SPRINGING), (half, -1.0)]
    for (a, c), (d, e) in zip(zip(arch, rim), zip(arch[1:], rim[1:])):
        b.solid('DECO_portal__' + stone, [[(X(0), a[1], a[0]), (X(0), d[1], d[0]), (X(0), e[1], e[0]), (X(0), c[1], c[0])]], (X(9), 4, 0))
    for z in (-1, 1):
        b.solid('DECO_portal__' + stone, [[(X(0), top, z * half * 0.35), (X(0), top, z * half), (X(0), SPRINGING + 6, z * half)]], (X(9), 4, 0))
        b.solid('DECO_portal__' + stone, [[(X(0), -14, z * half), (X(deep), -14, z * half), (X(deep), top, z * half), (X(0), top, z * half)]], (X(9), 4, 0))
        # buttresses, and a wing wall falling away with the slope
        for c, w in ((6.6, 1.9), (half - 0.9, 2.2)):
            b.box('DECO_portal__' + trim, X(-0.5), -14, z * c, 1.7, top + 13.2, w, taper=0.12)
            b.box('DECO_portal__' + ring, X(-0.5), top - 1.1, z * c, 2.1, 0.6, w + 0.5)
        for k in range(5):
            b.box('DECO_portal__' + stone, X(1.6 + k * 2.3), -14, z * (half + 1.6 + k * 2.6), 3.2, 33.5 - k * 3.6, 2.9)
            b.box('DECO_portal__' + trim, X(1.6 + k * 2.3), 19.5 - k * 3.6, z * (half + 1.6 + k * 2.6), 3.6, 0.5, 3.1, bottom=True)
        b.box('DECO_portal__Metal_3a4146', X(-0.5), 5.6, z * 5.35, 0.5, 0.7, 0.5, bottom=True)
        b.box('DECO_portal__Glow_ffd9a0', X(-0.8), 5.1, z * 5.35, 0.45, 0.55, 0.45, bottom=True)
    b.solid('DECO_portal__' + stone, [[(X(0), -14, -half), (X(0), -14, half), (X(0), -1, half), (X(0), -1, -half)]], (X(9), 4, 0))
    b.solid('DECO_portal__' + trim, [[(X(0), top, -half), (X(0), top, half), (X(deep), top, half), (X(deep), top, -half)]], (X(9), 4, 0))
    for up, high, out in ((top - 2.6, 0.7, 0.9), (top, 1.3, 0.6)):
        b.box('DECO_portal__' + trim, X(0.5 - out / 2), up, 0, 1.4 + out, high, 2 * half + 1.2, bottom=True)
    for k in range(9):
        b.box('DECO_portal__' + ring, X(0.3), top + 1.3, (k - 4) * 3.6, 1.5, 0.75, 2.5, bottom=True)
    b.box('DECO_portal__' + ring, X(-0.2), 10.6, 0, 0.5, 2.0, 5.4, bottom=True)
    # the arch's own stones, every other one longer, and its key
    for i in range(N):
        a0, a1, reach = math.pi * (i + 0.04) / N, math.pi * (i + 0.96) / N, 1.5 if i % 2 else 1.15
        P = lambda a, r: (-r * math.cos(a), SPRINGING + r * math.sin(a))
        four = [P(a0, BORE - 0.08), P(a1, BORE - 0.08), P(a1, BORE + reach), P(a0, BORE + reach)]
        front, back = [(X(-0.35), y, z) for z, y in four], [(X(1.2), y, z) for z, y in four]
        b.solid('DECO_portal__' + ring, [front] + [[front[k], front[(k + 1) % 4], back[(k + 1) % 4], back[k]] for k in range(4)], (X(0.4), sum(p[1] for p in four) / 4, sum(p[0] for p in four) / 4))
    b.box('DECO_portal__' + ring, X(0.3), SPRINGING + BORE - 0.1, 0, 1.6, 2.3, 1.1, taper=-0.12)
    for z in (-1, 1):
        for k in range(4):
            b.box('DECO_portal__' + ring, X(0.35), -1 + k * 1.35, z * (BORE + 0.55 + 0.1 * (k % 2)), 1.4, 1.27, 1.3 + 0.2 * (k % 2), bottom=True)
    # the lining, darker the further in; the end is out of sight
    marks = [(0, 'Stone_77736a'), (3.5, 'Stone_3a3834'), (8, 'Void_15171a'), (14, 'Void_0c0e11'), (108, None)]
    for (d0, mat), (d1, _) in zip(marks, marks[1:]):
        for (z0, y0), (z1, y1) in zip(arch, arch[1:]):
            m = (X(d0), SPRINGING + ((y0 + y1) / 2 - SPRINGING) * 3, (z0 + z1) * 1.5)
            b.solid('DECO_bore__' + mat, [[(X(d0), y0, z0), (X(d0), y1, z1), (X(d1), y1, z1), (X(d1), y0, z0)]], m)
        b.solid('DECO_bore__' + mat, [[(X(d0), -0.3, -BORE), (X(d0), -0.3, BORE), (X(d1), -0.3, BORE), (X(d1), -0.3, -BORE)]], (X(d0), -9, 0))
    b.solid('DECO_bore__Void_0c0e11', [[(X(108), y, z) for z, y in arch]], (X(140), 4, 0))
    b.box('DECO_bore__Metal_3a4146', X(56), SPRINGING + BORE + 0.6, 0, 104, 0.5, 2 * BORE + 2, bottom=True)
    for d in (4, 11, 18, 25):
        b.box('DECO_bore__Metal_3a4146', X(d), 3.5, -BORE + 0.1, 0.9, 0.5, 0.2, bottom=True)
        b.box('DECO_bore__Glow_ffd08a', X(d), 3.6, -BORE + 0.24, 0.6, 0.28, 0.14, bottom=True)


def ground_v(x, z):
    bed = 34 * math.sin(z / 118.0) + 9 * math.sin(z / 41.0)
    d = abs(x - bed * smooth(16, 90, abs(z)))
    n = fbm(x, z, 70, 2) * 40 + fbm(x, z, 21, 5) * 9
    up = smooth(26, 150, d + n * 0.55)
    y = RIVER - 5 + up * 128 + max(0, d - 140) * 0.24 + n * 0.55 * smooth(20, 90, d)
    # benches in the rock
    s = 15.0
    q = (y - RIVER) / s
    step = (math.floor(q) + smooth(0.45, 0.95, q % 1)) * s + RIVER
    y = y + (step - y) * 0.75 * smooth(30, 70, d)
    # the line comes out at its own height
    if abs(x) > 78 and abs(z) < 40:
        # a cutting up to the tunnel's front, and the mountain rising behind it
        over = lerp_(15.5 + max(0, abs(x) - MOUTH) * 0.5, 24, smooth(18, 38, abs(z))) + n * 0.3
        behind = 16.3 + (abs(x) - MOUTH) * 0.8 + max(0, abs(z) - 15) * 1.3
        y = min(max(y, over), behind) if abs(x) > MOUTH else y + (min(y, -3.5) - y) * (1 - smooth(9, 24, abs(z)))
    return y


def lerp_(a, c, t):
    return a + (c - a) * t


def crate_box(b, x, z, yaw, col, y=0.0, solid=True):
    o = At(b, x, y, z, yaw)
    box(o, 'SOLID_goods__' + col, 0, 0.05, 0, 2.44, 2.5, 6.1, bottom=True)
    for q in (-1, 1):
        for e in (-1, 1):
            box(o, 'DECO_goods__' + DARK, q * 1.2, 0, e * 3.02, 0.16, 2.6, 0.16)
        box(o, 'DECO_goods__' + DARK, 0, 2.48, q * 3.0, 2.5, 0.12, 0.14, bottom=True)
        box(o, 'DECO_goods__' + DARK, 0, 0, q * 3.0, 2.5, 0.12, 0.14, bottom=True)


def logs(b, x, z, yaw):
    o = At(b, x, 0, z, yaw)
    for row, n in enumerate((4, 3, 2)):
        for k in range(n):
            c, y, r = (k - (n - 1) / 2) * 0.66, 0.34 + row * 0.56, 0.33
            ring = lambda e: [(c + r * math.cos(math.pi * i / 4), y + r * math.sin(math.pi * i / 4), e) for i in range(8)]
            A, B = ring(-2.6 - 0.2 * (k % 2)), ring(2.6)
            o.solid('SOLID_goods__Wood_7a5636', [[A[i], A[(i + 1) % 8], B[(i + 1) % 8], B[i]] for i in range(8)])
            o.solid('SOLID_goods__Wood_c39a64', [A], (c, y, 0))
            o.solid('SOLID_goods__Wood_c39a64', [B], (c, y, 0))


TRAIN = 73.0
BOXES = [0, 2.2, -8.4, 3.0, 4.2, 16.4]


def train(b):
    """A diesel and four wagons, nose at the origin, running along z."""
    o = At(b, 0, 0.06, 0)
    P = 'RUN_loco__'
    body, dark = 'Metal_c8552c', 'Metal_34393d'
    box(o, P + dark, 0, 0.55, -8.4, 2.8, 0.75, 16.2, bottom=True)
    loft(o, P + body, [(-0.35, 1.2, 0.8, 2.2), (-1.3, 1.42, 1.25, 2.45), (-3.0, 1.45, 1.35, 2.55)])
    box(o, P + body, 0, 1.2, -4.4, 2.95, 2.9, 3.2)
    box(o, P + 'Glass_23323c', 0, 2.75, -3.6, 2.6, 0.85, 1.9, taper=0.1)
    box(o, P + 'Glass_23323c', 0, 2.8, -4.4, 3.0, 0.75, 2.2)
    # a long bonnet with a walkway either side, its doors and radiator
    box(o, P + body, 0, 1.2, -11.0, 1.9, 2.55, 10.0)
    for q in (-1, 1):
        for k in range(5):
            box(o, P + 'Metal_a8462a', q * 0.96, 1.5, -7.0 - k * 1.15, 0.07, 1.75, 0.98, bottom=True)
        for k in range(6):
            box(o, P + dark, q * 0.97, 1.75 + k * 0.27, -14.2, 0.1, 0.13, 2.6, bottom=True)
        for k in range(6):
            box(o, P + WHITE, q * 1.36, 1.25, -6.3 - k * 1.95, 0.09, 1.0, 0.09, bottom=True)
        box(o, P + WHITE, q * 1.36, 2.2, -11.1, 0.1, 0.1, 10.0, bottom=True)
        box(o, P + WHITE, q * 1.42, 1.0, -8.4, 0.1, 0.22, 16.0, bottom=True)
    for z in (-8, -11.2, -14):
        box(o, P + dark, 0, 3.8, z, 1.5, 0.3, 1.7)
    box(o, P + YELLOW, 0, 0.35, -0.6, 2.9, 0.9, 0.5, bottom=True)
    for q in (-1, 1):
        box(o, 'RUN_lamps__Glow_fff0c8_hot', q * 0.8, 1.75, -0.42, 0.42, 0.36, 0.3, bottom=True)
    bogies(o, P, (-3.6, -13.2))
    z = -17.4
    for k, kind in enumerate(('box', 'tank', 'logs', 'box')):
        W = 'RUN_wagon__'
        m = z - 6.6
        box(o, W + dark, 0, 0.75, m, 2.7, 0.45, 13.0, bottom=True)
        box(o, W + dark, 0, 0.8, z + 0.5, 0.3, 0.3, 1.2, bottom=True)
        if kind == 'box':
            for e, col in ((3.2, 'Corrugated_2f6d86' if k else 'Corrugated_4d7a4a'), (-3.2, 'Corrugated_c79a34' if k else 'Corrugated_2f6d86')):
                box(o, W + col, 0, 1.2, m + e, 2.5, 2.6, 6.1)
        elif kind == 'tank':
            tube(o, W + 'Metal_c9cbc4', 0, 2.6, 1.35, [(m + 6.1, 0.55), (m + 5.8, 0.86), (m + 5.4, 1), (m - 5.4, 1), (m - 5.8, 0.86), (m - 6.1, 0.55)])
            for e in (-4.2, 0, 4.2):
                tube(o, W + RED, 0, 2.6, 1.39, [(m + e + 0.22, 1), (m + e - 0.22, 1)])
            box(o, W + dark, 0, 3.9, m, 0.9, 0.4, 0.9)
        else:
            for row, n in enumerate((4, 3, 2)):
                for i in range(n):
                    c, y, r = (i - (n - 1) / 2) * 0.62, 1.52 + row * 0.53, 0.31
                    ring = lambda e: [(c + r * math.cos(math.pi * j / 4), y + r * math.sin(math.pi * j / 4), m + e) for j in range(8)]
                    A, B = ring(-6), ring(6)
                    o.solid(W + 'Wood_7a5636', [[A[j], A[(j + 1) % 8], B[(j + 1) % 8], B[j]] for j in range(8)])
                    o.solid(W + 'Wood_c39a64', [A, B], (c, y, m))
            for e in (-5, -1.7, 1.7, 5):
                for q in (-1, 1):
                    box(o, W + dark, q * 1.3, 1.2, m + e, 0.14, 1.9, 0.14)
        bogies(o, W, (m + 4.4, m - 4.4))
        BOXES.extend([0, 2.1, m, 2.8, 4.0, 13.2])
        z -= 13.9


def bogies(o, part, at):
    for c in at:
        box(o, part + 'Metal_34393d', 0, 0.35, c, 2.2, 0.4, 3.0, bottom=True)
        for e in (-1, 1):
            for q in (-1, 1):
                w = [(q * 0.78, 0.46 + 0.46 * math.sin(math.pi * i / 5), c + e + 0.46 * math.cos(math.pi * i / 5)) for i in range(10)]
                o.solid(part + 'Metal_80888c', [w], (0, 0.46, c + e))


# --- the dam ----------------------------------------------------------------------------------------------------------------------

LAKE, FOOT = 3.6, -118.0
BAYS = (-30.5, -10.2, 10.2, 30.5)
GATE_Z = 20.0
lane_x = lambda x: math.copysign(31.0 if abs(x) > 20 else 9.0, x)


def dam(b, plan):
    crest, chute = 'Screed_a8a79d_damp', 'Slab_8f9691_wet'
    con = 'Concrete_a9a59a_runs'
    patches = [(rect(x - 7.3, -21, x + 7.3, 20.1), chute) for x in map(lane_x, BAYS)]
    b.floors(lambda f: ('Concrete', crest), band=0.75, edge=YELLOW, skirt=con, below=-14, patches=patches)
    for x in map(lane_x, BAYS):
        # its bay: what the water takes when the gate goes up
        for q in (-1, 1):
            strip(b, 'Paint_2f86ad', (x + q * 7.0, -19), (x + q * 7.0, 16.6), 0.3)
        for k in range(4):
            z = 11 - k * 7.2
            for q in (-1, 1):
                strip(b, 'Paint_2f86ad', (x + q * 2.6, z + 1.8), (x, z), 0.5, 0.03)
        strip(b, 'Plate_6d767b', (x - 7.0, 17.2), (x + 7.0, 17.2), 0.9, 0.024)
    for z in (-7.5, 6):
        strip(b, 'Paint_6e6c64', (-43, z), (43, z), 0.1, 0.018)
    tyre_marks(b, ((-36, 4), (34, 8), (0, -4)), ((-8, -16), (24, 10), (4, 6)), ((-28, -16), (-6, 8), (-26, 4)))
    # piers, gates and the hoists over them
    red, yel = 'Metal_b04a30', 'Metal_dda32a'
    piers = (-43.2, -20.35, 0, 20.35, 43.2)
    for x in piers:
        w = 3.6 if abs(x) < 40 else 2.2
        b.box('SOLID_piers__' + con, x, -0.3, 17.4, w, 11.2, 9.0)
        nose = [(x - w / 2, 12.9), (x + w / 2, 12.9), (x, 11.2)]
        b.solid('SOLID_piers__' + con, [[(p[0], -0.1, p[1]), (q[0], -0.1, q[1]), (q[0], 7, q[1]), (p[0], 7, p[1])] for p, q in zip(nose, nose[1:] + nose[:1])] + [[(p[0], 7, p[1]) for p in nose]], (x, 3, 12.4))
        for k in range(4):
            b.box('DECO_piers__' + (YELLOW if k % 2 == 0 else BLACK), x, 0.02 + k * 0.4, 14.9, w + 0.06, 0.4, 4.1, bottom=True)
        b.box('DECO_hoist__' + yel, x, 10.9, 17.4, 1.2, 3.2, 1.2)
    b.box('DECO_hoist__Concrete_b7b3a7', 0, 10.9, 17.4, 90, 0.8, 5.6, bottom=True)
    for z in (15.4, 19.4):
        b.box('DECO_hoist__' + yel, 0, 13.6, z, 88, 0.7, 0.5, bottom=True)
    guard(b, [(-44, 14.9), (44, 14.9)], 11.7, 'bridgerail')
    for i, x in enumerate(BAYS):
        b.box('DECO_hoist__Metal_4d6f86', x, 11.7, 17.6, 5.2, 2.8, 3.2)
        b.box('DECO_hoist__Metal_c9cbc4', x, 14.5, 17.6, 5.6, 0.3, 3.6, bottom=True)
        b.box('DECO_alarm__Glow_ff3a20_hot', x, 10.1, 14.7, 0.9, 0.7, 0.4, bottom=True)
        G = f'GATE_{i}_'
        b.box(G + 'skin__' + red, x, 0.02, GATE_Z - 1.4, 16.6, 5.0, 0.4, bottom=True)
        for y in (0.4, 1.9, 3.4, 4.6):
            b.box(G + 'ribs__' + red, x, y, GATE_Z - 1.8, 16.6, 0.34, 0.5, bottom=True)
        for k in range(7):
            b.box(G + 'ribs__' + red, x - 7.8 + k * 2.6, 0.05, GATE_Z - 1.75, 0.3, 4.9, 0.4)
        for q in (-1, 1):
            b.box(G + 'rods__' + STEEL, x + q * 5, 5, GATE_Z - 1.4, 0.18, 6.2, 0.18)
        b.box('COL_gate__none', x, -0.2, GATE_Z - 1.4, 17, 8, 0.9)
        # what comes: over the floor, over the lip and down the face
        lip = -20.0
        # Flow_..._flood swells by itself up from this line (SumoFlow's _Deep): fine enough here to take waves
        path = [(GATE_Z - 1.6 - k * (GATE_Z - 1.6 - lip) / 32, 0.06) for k in range(33)] + [(lip - 0.5, -0.35), (lip - 0.9, -1.3)] + [(face_z(y) - 0.5, y) for y in range(-3, int(FOOT), -4)]
        across = [k / 8 - 1 for k in range(17)]
        rows, uvs, run = [], [], 0.0
        for k, (z, y) in enumerate(path):
            if k:
                run += math.dist(path[k], path[k - 1])
            spread = 8.0 - smooth(20, 11, z) + 0.035 * max(0, run - 40)
            rows.append([(x + (lane_x(x) - x) * smooth(20, 8, z) + spread * e, y, z) for e in across])
            uvs.append([(8 * e, run) for e in across])
        b.sheet(f'JET_{i}_water__Flow_3b6d74_flood', rows, uvs, far=(x, -300, 300))
    b.jets = dict(water=True, run=round(run, 1), lasts=3.4, lift=3.4, few=1, zones=[v for x in map(lane_x, BAYS) for v in (x, 0, 0, 180, 14.6, 3.2, 40, 0, 1.5, 15.5)])
    dam_body(b, con)
    # the lake behind and the canyon round it
    b.face('WATER_lake__water', [(-420, LAKE, 440), (420, LAKE, 440), (420, LAKE, 21.6), (-420, LAKE, 21.6)])
    b.face('WATER_river__water', [(-140, FOOT + 1.5, face_z(FOOT) - 2), (140, FOOT + 1.5, face_z(FOOT) - 2), (140, FOOT + 1.5, -470), (-140, FOOT + 1.5, -470)])
    b.land(ground_d, 'Strata_b8977c_cap7a8353', 440, 6.5, paint=lambda x, z, y, up: 'Gravel_b7a78c' if y < FOOT + 6 else None)
    pines = ['Art/Drift/PassGenerated/Vegetation/Pine0', 'Art/Drift/PassGenerated/Vegetation/Pine1']

    def soft(x, z):
        y = ground_d(x, z)
        return (y > LAKE + 3 or z < -40 and y > FOOT + 5) and not (abs(z) < 34 and y < 12) and abs(ground_d(x + 2, z) - y) + abs(ground_d(x, z + 2) - y) < 1.9
    b.scatter(pines, 230, soft, ground_d, 7, (8.0, 14.0), 330)
    # the power house at the foot
    for x in (-46, 46):
        b.box('DECO_house__Concrete_b7b3a7', x, FOOT, face_z(FOOT) - 16, 34, 15, 20)
        b.box('DECO_house__Metal_4d6f86', x, FOOT + 15, face_z(FOOT) - 16, 36, 1.2, 22, bottom=True)
        for k in range(5):
            b.box('DECO_house__Glass_2a3a45', x - 12.8 + k * 6.4, FOOT + 5, face_z(FOOT) - 26.1, 4.2, 7, 0.3, bottom=True)


def face_z(y):
    """The downstream face: upright under the lip, then easing out to the foot."""
    t = max(0.0, min(1.0, (-y - 3) / (-FOOT - 3)))
    return -20.8 - 46 * t ** 1.35


def ground_d(x, z):
    n = fbm(x, z, 80, 4) * 34 + fbm(x, z, 24, 7) * 9
    bend = 40 * math.sin(max(0, -z - 90) / 110.0) - 34 * smooth(60, 300, z)
    d = abs(x - bend)
    # held to the dam's ends where it meets them
    near = smooth(75, 24, abs(z + 18))
    wall = smooth(48, 150, d + n * 0.5 * (1 - 0.8 * near)) * (1 - near) + smooth(52, 118, d) * near
    y = FOOT - 6 + wall * (178 + n)
    s = 21.0
    q = (y - FOOT) / s
    step = (math.floor(q) + smooth(0.55, 0.95, q % 1)) * s + FOOT
    return y + (step - y) * 0.8 * smooth(FOOT + 4, FOOT + 25, y) * (1 - near * 0.7)


def dam_body(b, con):
    ys = [-14] + list(range(-22, int(FOOT), -10)) + [FOOT - 4]
    ends = 112
    for y0, y1 in zip(ys, ys[1:]):
        for x0, x1 in ((-ends, -44), (-44, 44), (44, ends)):
            b.solid('DECO_body__' + con, [[(x0, y0, face_z(y0)), (x1, y0, face_z(y0)), (x1, y1, face_z(y1)), (x0, y1, face_z(y1))]], (0, y0, 60))
        # lifts of concrete show as lines
        b.solid('DECO_joints__Concrete_7f7c72', [[(-ends, y1 + 0.25, face_z(y1 + 0.25) - 0.06), (ends, y1 + 0.25, face_z(y1 + 0.25) - 0.06), (ends, y1, face_z(y1) - 0.06), (-ends, y1, face_z(y1) - 0.06)]], (0, y1, 60))
    # below the tongues of the crest
    for x0, x1 in ((-44, -23.5), (-16.5, 16.5), (23.5, 44)):
        b.solid('DECO_body__' + con, [[(x0, 0.0, -20), (x1, 0.0, -20), (x1, -14, face_z(-14)), (x0, -14, face_z(-14))]], (0, -5, 60))
    b.face('DECO_body__Screed_a8a79d_damp', [(-44, -14, -8), (44, -14, -8), (44, -14, face_z(-14)), (-44, -14, face_z(-14))])
    # the road over the closed parts, lower down, and the wall that holds the lake
    for q in (-1, 1):
        lo, hi = sorted((q * 44, q * ends))
        b.face('DECO_body__Asphalt_55595c', [(lo, -14, 21), (hi, -14, 21), (hi, -14, face_z(-14)), (lo, -14, face_z(-14))])
        b.box('DECO_body__' + con, (lo + hi) / 2, -14, 21.6, ends - 44, 19.4, 2.2)
        b.box('DECO_body__Concrete_b7b3a7', (lo + hi) / 2, 5.4, 21.6, ends - 44, 0.5, 3.0, bottom=True)
        b.box('DECO_body__Concrete_b7b3a7', (lo + hi) / 2, -14, face_z(-14) + 0.6, ends - 44, 1.3, 0.6)
        for k in range(5):
            x = q * (52 + k * 13)
            b.box('DECO_body__' + con, x, -14, 18.6, 2.2, 17, 4.2, taper=0.0)
        strip(b, WHITE, (q * 48, -2), (q * 108, -2), 0.3, -13.95)
        for k, col in enumerate(('Paint_dcdcd2', 'Paint_b83a28', 'Paint_3f6f9c')):
            cx, cz = q * (58 + k * 15), -5 + (k % 2) * 6
            b.box('DECO_traffic__' + col, cx, -13.7, cz, 4.4, 0.62, 1.9, bottom=True)
            b.box('DECO_traffic__Glass_23323c', cx + 0.2, -13.08, cz, 2.5, 0.5, 1.7, taper=0.25)
            b.box('DECO_traffic__' + col, cx + 0.2, -12.58, cz, 1.7, 0.1, 1.3)
            for w in (-1.4, 1.4):
                b.box('DECO_traffic__' + BLACK, cx + w, -14, cz, 0.66, 0.62, 1.94)
    b.box('DECO_body__' + con, 0, -20, 21.6, 88, 20, 2.2)
    # white water where the chutes come out
    b.sheet('DECO_basin__Flow_4c828a_white', [[(x, FOOT + 2.2, face_z(FOOT) - 4 - k * 12) for x in (-34, -12, 12, 34)] for k in range(9)], [[(x, k * 12) for x in (0, 22, 46, 68)] for k in range(9)])


# --- the launch pad ---------------------------------------------------------------------------------------------------------------

WAVES = -40.0
GRATES = [(-19.5, 19, 0), (0, 21, 0), (19.5, 19, 0), (-19.5, -19, 180), (0, -21, 180), (19.5, -19, 180)]


def launchpad(b, plan):
    deck, steel, grate = 'Screed_8f9396_damp', 'Plate_6a7379', 'Plate_474f55'
    g = lambda x, z: rect(x - 5.2, z - 4, x + 5.2, z + 4)
    patches = [(g(x, z), grate) for x, z, _ in GRATES] + [(rect(-33, -8.5, -20, 8.5), steel), (rect(20, -8.5, 33, 8.5), steel), (rect(-9.4, -9.4, 9.4, 9.4), steel)]
    b.floors(lambda f: ('Concrete', deck), band=0.75, edge=YELLOW, skirt='Metal_5a646b_runs', below=-3.2, patches=patches)
    for i, (x, z, yaw) in enumerate(GRATES):
        for k in range(1, 13):
            strip(b, BLACK, (x - 5.2 + k * 0.8, z - 3.8), (x - 5.2 + k * 0.8, z + 3.8), 0.26, 0.018)
        for k in range(1, 5):
            strip(b, 'Metal_7b858b', (x - 5, z - 4 + k * 1.6), (x + 5, z - 4 + k * 1.6), 0.14, 0.03)
        for x0, z0, x1, z1 in ((x - 6.2, z - 5, x + 6.2, z - 4.1), (x - 6.2, z + 4.1, x + 6.2, z + 5), (x - 6.2, z - 4.1, x - 5.3, z + 4.1), (x + 5.3, z - 4.1, x + 6.2, z + 4.1)):
            strip(b, BLACK, ((x0 + x1) / 2, z0) if x1 - x0 < 2 else (x0, (z0 + z1) / 2), ((x0 + x1) / 2, z1) if x1 - x0 < 2 else (x1, (z0 + z1) / 2), min(x1 - x0, z1 - z0), 0.02)
            hatch(b, x0, z0, x1, z1, 1.3, 0.5, 0.034)
        for a, c, r, h in ((-2.9, -1.2, 2.1, 10), (0.2, 1.3, 2.4, 13), (3.0, -0.9, 2.0, 9.5), (-0.9, -0.4, 2.2, 11.5)):
            cone(b, f'JET_{i}_fire__Fire_ff8038', (x + a, -0.4, z + c), (0, 1, 0), r, h, 24)
    out = lambda yaw: (0, 27, 9)
    b.jets = dict(water=False, run=0, lasts=1.9, lift=0, few=3, zones=[v for x, z, yaw in GRATES for v in (x, 0, z, yaw, 10.4, 4.5, 8.0, *out(yaw))])
    ring_paint(b, 13.2, 0.4, WHITE, dash=3, gap=0)
    for q in (-1, 1):
        dashes(b, WHITE, (q * 14, 0), (q * 9.6, 0), 0.3) if False else None
        strip(b, YELLOW, (q * 20, -8.5), (q * 20, 8.5), 0.3)
        hatch(b, *sorted((q * 18.2, q * 19.6))[:1], -6.2, sorted((q * 18.2, q * 19.6))[1], 6.2)
    tyre_marks(b, ((-28, 2), (10, 14), (-12, 10)), ((28, -4), (-8, -14), (12, -10)), ((26, 14), (24, -12), (30, 0)))
    # the flame openings either side of the mount go straight down to the sea
    for q in (-1, 1):
        x0, x1 = sorted((q * 10.5, q * 18))
        for a, c in (((x0, -6), (x1, -6)), ((x1, -6), (x1, 6)), ((x1, 6), (x0, 6)), ((x0, 6), (x0, -6))):
            b.solid('DECO_duct__Metal_3a4146', [[(a[0], -3, a[1]), (c[0], -3, c[1]), (c[0], -14, c[1]), (a[0], -14, a[1])]], ((x0 + x1) / 2 + (a[0] + c[0] - x0 - x1), -8, a[1] + c[1]))
            b.solid('DECO_duct__Metal_3a4146', [[(a[0], -3, a[1]), (c[0], -3, c[1]), (c[0], -14, c[1]), (a[0], -14, a[1])]], ((x0 + x1) / 2, -8, 0))
    rocket(b)
    # crane, tank farm, cabins: out of the gratings' way
    yel, orange = 'Metal_dda32a', 'Metal_c8552c'
    b.cylinder('SOLID_crane__' + yel, 27.4, 0, 14.2, 1.5, 9, 14)
    b.box('DECO_crane__' + yel, 27.4, 9, 14.2, 4, 3.2, 5, -35)
    b.box('DECO_crane__Glass_23323c', 26.1, 9.5, 15.6, 1.6, 1.9, 1.8, -35)
    for q in (-0.9, 0.9):
        beam(b, 'DECO_crane__' + yel, (27.4 + q, 11, 14.2 + q), (6 + q * 0.4, 30, 33 + q * 0.4), 0.34)
    for k in range(9):
        t0, t1 = k / 9, (k + 1) / 9
        P = lambda t, q: (27.4 + (6 - 27.4) * t + q * (1 - 0.6 * t), 11 + 19 * t, 14.2 + 18.8 * t + q * (1 - 0.6 * t))
        beam(b, 'DECO_crane__' + yel, P(t0, -0.9), P(t1, 0.9), 0.18)
    for z in (-3.6, 0, 3.6):
        b.cylinder('SOLID_tanks__Metal_d0d3ce', -29.4, 0.5, z, 1.35, 5.2, 14)
        b.ball('DECO_tanks__Metal_d0d3ce', -29.4, 5.7, z, 1.35, 14, 0.5)
        b.cylinder('DECO_tanks__Metal_3f6f9c', -29.4, 3.2, z, 1.38, 0.5, 14)
        b.box('SOLID_tanks__' + STEEL, -29.4, 0, z, 2.4, 0.5, 2.4)
    b.box('DECO_tanks__' + orange, -27.7, 0.9, 0, 0.3, 0.3, 9.2, bottom=True)
    crate_box(b, 28.6, -12.6, 25, 'Corrugated_c8552c')
    crate_box(b, -27.2, -13.4, -40, 'Corrugated_4d6f86')
    for path in ([(-31.6, -6), (-31.6, 6)], [(31.6, -8), (31.6, 6)], [(-15, 29.6), (-8, 29.6)], [(8, -29.6), (15, -29.6)]):
        guard(b, path)
    # lamp towers at the corners
    for x, z, yaw in ((-24.8, 23.6, 135), (24.8, -23.6, -45), (24.8, 23.6, -135), (-24.8, -23.6, 45)):
        b.box('SOLID_towers__' + STEEL, x, 0, z, 0.9, 13, 0.9, 45)
        o = At(b, x, 13, z, yaw)
        box(o, 'DECO_towers__' + STEEL, 0, -0.3, 0, 4.2, 2.2, 0.4, bottom=True)
        for a in (-1.4, 0, 1.4):
            for u in (0.0, 1.0):
                box(o, 'DECO_towers__Glow_fff1d6_hot', a, u - 0.1, 0.24, 0.95, 0.75, 0.2, bottom=True)
        b.lamp(x, 13, z, (1.0, 0.93, 0.8), 430, 62, 34, yaw, 95)
    for x, z in ((-31.5, 17.8), (31.5, -17.8), (-19.8, -29.4), (19.8, 29.4), (-31.5, -17.8), (31.5, 17.8), (19.8, -29.4), (-19.8, 29.4)):
        b.box('DECO_alarm2__Glow_ff3a20_hot', x, 0, z, 0.3, 0.45, 0.3)
    platform(b)
    sea(b, WAVES)
    # a rig on the horizon and the ship that brought it
    for x, z in ((-300, 260), (380, 130)):
        for a in (-14, 14):
            for c in (-14, 14):
                b.box('DECO_far__Metal_59646c', x + a, WAVES, z + c, 4, 34, 4)
        b.box('DECO_far__Metal_59646c', x, -8, z, 44, 7, 44, bottom=True)
        mast(b, 'DECO_far__Metal_8a4a35', x, z, -1, 42, 9, 9, 0.9)
        for k in range(14):
            b.box('DECO_far__Glow_ffd9a0_hot', x + b.random.uniform(-21, 21), -6 + b.random.uniform(0, 9), z - 22.2, 1.4, 0.8, 0.4, bottom=True)
    frig = At(b, 210, WAVES + 1, -190, 40)
    box(frig, 'DECO_far__Metal_4a5c70', 0, 0, 0, 18, 10, 90, bottom=True)
    box(frig, 'DECO_far__Metal_b9bcb6', 0, 10, 30, 16, 14, 16)
    for k in range(12):
        box(frig, 'DECO_far__Glow_ffd9a0_hot', -8.1, 13 + 4 * (k % 3), 24 + 3.4 * (k // 3), 0.3, 1.1, 1.6, bottom=True)


def rocket(b):
    """On its mount, with the tower it is fed from."""
    white, dark, orange = 'Metal_dfe1dc', 'Paint_2b2e31', 'Metal_c8552c'
    b.box('SOLID_mount__Metal_5a646b', 0, -0.1, 0, 12.4, 2.6, 13.4)
    for q in (-1, 1):
        for k in range(8):
            b.box('DECO_mount__' + (YELLOW if k % 2 else BLACK), q * 6.22, 1.9, -5.85 + k * 1.67, 0.1, 0.6, 1.67, bottom=True)
            b.box('DECO_mount__' + (YELLOW if k % 2 else BLACK), -5.4 + k * 1.55, 1.9, q * 6.72, 1.55, 0.6, 0.1, bottom=True)
        for e in (-1, 1):
            b.box('SOLID_mount__' + STEEL, q * 3.1, 2.4, -2.4 + e * 3.1, 1.0, 3.2, 1.0, taper=0.2)
    x, z = 0, -2.4
    b.lathe('DECO_rocket__' + white, x, 0, z, [(2.4, 5.2), (2.5, 6), (2.5, 34)], 24)
    b.lathe('DECO_rocket__' + dark, x, 0, z, [(2.52, 20), (2.52, 21.6)], 24)
    b.lathe('DECO_rocket__' + dark, x, 0, z, [(2.5, 34), (2.0, 35.6)], 24)
    b.lathe('DECO_rocket__' + white, x, 0, z, [(2.0, 35.6), (2.0, 43), (2.9, 45), (2.9, 51), (2.2, 55), (1.1, 58), (0.0, 59.4)], 24)
    b.lathe('DECO_rocket__' + orange, x, 0, z, [(2.93, 45.2), (2.93, 46.2)], 24)
    b.lathe('DECO_rocket__' + dark, x, 0, z, [(1.1, 3.6), (1.5, 3.7), (0.9, 5.3)], 16)
    for q in (-1, 1):
        a = x + q * 3.75
        b.lathe('DECO_rocket__' + white, a, 0, z, [(1.15, 5), (1.25, 5.6), (1.25, 23), (0.9, 25.4), (0.0, 28)], 18)
        b.lathe('DECO_rocket__' + orange, a, 0, z, [(1.27, 7), (1.27, 8.2)], 18)
        b.lathe('DECO_rocket__' + dark, a, 0, z, [(0.6, 3.6), (0.95, 3.7), (0.5, 5.2)], 14)
        panel(b, 'DECO_rocket__' + dark, [(q * 4.9, 5.2, z), (q * 6.4, 4.8, z), (q * 6.4, 6.4, z), (q * 4.9, 9, z)], 0.16)
    red = 'Metal_a8442e'
    mast(b, 'DECO_tower__' + red, 0, 4.4, 2.4, 54, 4.0, 4.3, 0.38)
    b.box('SOLID_tower__' + STEEL, 0, 2.4, 4.4, 4.4, 0.4, 4.4)
    for y in (13, 24, 35, 46):
        b.box('DECO_tower__' + STEEL, 0, y, 4.4, 5.2, 0.25, 5.2, bottom=True)
        b.box('DECO_tower__Metal_c9cbc4', 0, y + 0.3, 1.0, 1.1, 1.3, 3.2 if y != 46 else 2.4, bottom=True)
        for q in (-1, 1):
            b.box('DECO_tower__Glow_fff1d6_hot', q * 2.5, y + 1.6, 1.95, 0.5, 0.25, 0.16, bottom=True)
    b.box('DECO_tower__Glow_ff3a20_hot', 0, 58, 4.4, 0.7, 0.7, 0.7)
    b.box('DECO_tower__' + red, 0, 54, 4.4, 0.5, 4, 0.5)
    for q in (-1, 1):
        b.lamp(q * 15, 2, -14, (0.95, 0.97, 1.0), 520, 75, -52, -q * 52, 42)
        b.box('DECO_spots__' + DARK, q * 8.9, 0, -9.0, 0.9, 0.7, 0.9)


def platform(b):
    """What stands in the sea: legs, bracing and the decks hung under the pad."""
    g = 'Metal_59646c_runs'
    b.box('DECO_below__' + g, 0, -9, 0, 50, 5.8, 46, bottom=True)
    for x0, z0, w, d in ((0, 0, 44, 40),):
        b.box('DECO_below__Metal_454e54', x0, -13.5, z0, w, 4.5, d, bottom=True)
    legs = [(-20, -18), (20, -18), (20, 18), (-20, 18)]
    for x, z in legs:
        b.cylinder('DECO_legs__' + g, x, WAVES - 4, z, 4.2, 33, 18)
        b.cylinder('DECO_legs__' + YELLOW, x, WAVES + 1.6, z, 4.28, 3.4, 18)
    for (x0, z0), (x1, z1) in zip(legs, legs[1:] + legs[:1]):
        beam(b, 'DECO_legs__' + g, (x0, WAVES + 9, z0), (x1, WAVES + 9, z1), 1.8)
        beam(b, 'DECO_legs__' + g, (x0, WAVES + 9, z0), (x1, -14, z1), 1.3)
        beam(b, 'DECO_legs__' + g, (x1, WAVES + 9, z1), (x0, -14, z0), 1.3)
    for k in range(26):
        x, side = b.random.uniform(-23, 23), b.random.choice((-1, 1))
        b.box('DECO_below__Glow_ffd9a0_hot', x, -7.5 + 2.5 * b.random.randint(0, 1), side * 23.1, 1.2, 0.55, 0.2, bottom=True)
        b.box('DECO_below__Glow_ffd9a0_hot', side * 25.1, -7.5 + 2.5 * b.random.randint(0, 1), x * 0.9, 0.2, 0.55, 1.2, bottom=True)
