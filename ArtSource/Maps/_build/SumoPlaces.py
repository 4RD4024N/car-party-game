"""Five places to be pushed off: an aircraft carrier, a lava lake, a railway bridge, a dam and an offshore launch pad. Each has one thing it does by itself
(Unity's SumoRunner, SumoPlates, SumoJets), and its floor is laid out and painted round that."""
import math
from mathutils import Vector, noise
from SumoKit import moved, walk, triangles, middle, inside, outline as shape
from SumoTower import beam, mast, strip, guard, rect, ring_paint, tracks, bend
import SumoDetail as D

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
    skin, dark, seam = 'Metal_8a969d', 'Metal_6b767d', 'Metal_5b666d'
    b, yaw = o.b, math.degrees(math.atan2(o.s, o.c))
    side = lambda q: At(b, *o.p((q, 0, 0)), yaw)
    tube(o, f'{pre}__{DARK}', 0, 1.95, 0.05, [(0.55, 0.5), (-0.1, 1.0)], 8)
    loft(o, f'{pre}__{dark}', [(0, 0.06, 0.06, 1.95), (-0.5, 0.2, 0.19, 1.955), (-1.4, 0.42, 0.4, 1.98)])
    loft(o, f'{pre}__{skin}', [(-1.4, 0.42, 0.4, 1.98), (-2.4, 0.58, 0.55, 2.02), (-3.6, 0.7, 0.66, 2.05), (-5.0, 0.84, 0.72, 2.06), (-6.2, 0.95, 0.72, 2.05), (-8.3, 1.08, 0.7, 2.04),
                               (-10.5, 1.15, 0.66, 2.02), (-12.6, 1.1, 0.56, 2.03), (-14.4, 0.98, 0.46, 2.05)])
    loft(o, f'{pre}__Glass_2a3a45', [(-2.5, 0.12, 0.08, 2.62), (-2.95, 0.32, 0.28, 2.67), (-3.5, 0.42, 0.42, 2.72), (-4.2, 0.45, 0.47, 2.75), (-4.8, 0.44, 0.46, 2.76), (-5.7, 0.33, 0.32, 2.75), (-6.4, 0.2, 0.16, 2.72)])
    for z, w, h in ((-3.45, 0.43, 0.43), (-4.75, 0.455, 0.475)):
        # the canopy's hoops
        loft(o, f'{pre}__{skin}', [(z, w + 0.02, h + 0.02, 2.73), (z - 0.13, w + 0.03, h + 0.03, 2.735)])
    loft(o, f'{pre}__{dark}', [(-6.3, 0.34, 0.24, 2.7), (-7.8, 0.42, 0.25, 2.67), (-9.5, 0.42, 0.22, 2.62), (-11.6, 0.32, 0.18, 2.56), (-13.5, 0.2, 0.12, 2.5)])
    for z, w in ((-7.1, 1.03), (-9.4, 1.13), (-11.8, 1.14)):
        loft(o, f'{pre}__{seam}', [(z, w + 0.012, 0.705, 2.04), (z - 0.06, w + 0.012, 0.705, 2.04)])
    for q in (-1, 1):
        # the intake stands off the body; its mouth is dark and deep
        loft(side(q * 1.2), f'{pre}__{dark}', [(-5.85, 0.4, 0.5, 1.98), (-6.1, 0.44, 0.53, 1.98), (-8.4, 0.42, 0.52, 1.98), (-10.4, 0.2, 0.36, 2.0)])
        loft(side(q * 1.2), f'{pre}__{BLACK}', [(-5.8, 0.33, 0.43, 1.98), (-5.9, 0.33, 0.43, 1.98)])
        panel(o, f'{pre}__{skin}', [(q * 0.6, 2.2, -3.6), (q * 1.05, 2.2, -4.7), (q * 1.5, 2.2, -6.9), (q * 0.6, 2.2, -6.9)], 0.1)
        # wings: the leading flap, the plate, the flaps behind
        panel(o, f'{pre}__{skin}', [(q * 1.0, 2.15, -6.6), (q * 5.4, 2.05, -9.9), (q * 5.4, 2.05, -11.3), (q * 1.0, 2.15, -12.0)], 0.2)
        panel(o, f'{pre}__{WHITE}', [(q * 1.5, 2.14, -6.86), (q * 5.4, 2.05, -9.8), (q * 5.4, 2.05, -9.98), (q * 1.5, 2.14, -7.06)], 0.22)
        panel(o, f'{pre}__{dark}', [(q * 1.5, 2.15, -11.35), (q * 3.2, 2.11, -11.05), (q * 3.2, 2.1, -11.7), (q * 1.5, 2.15, -12.0)], 0.23)
        panel(o, f'{pre}__{dark}', [(q * 3.35, 2.11, -11.02), (q * 5.1, 2.06, -10.75), (q * 5.1, 2.06, -11.4), (q * 3.35, 2.11, -11.68)], 0.23)
        # air to air at the tip, two more and a tank under the wing
        for a, y, z0, r, n in ((5.5, 2.05, -9.0, 0.1, 3.0), (4.0, 1.66, -8.6, 0.1, 2.9), (2.55, 1.42, -6.9, 0.3, 4.3)):
            m = side(q * a)
            tube(m, f'{pre}__' + (WHITE if r < 0.2 else skin), 0, y, r, [(z0, 0.05), (z0 - 0.35, 0.7), (z0 - 0.8, 1), (z0 - n + 0.5, 1), (z0 - n, 0.4)], 8)
            for h in (0, 90):
                box(m, f'{pre}__{DARK}', 0, y - (0.02 if h == 0 else r * 2.4), z0 - n + 0.35, r * 4.8 if h == 0 else 0.04, 0.04 if h == 0 else r * 4.8, 0.4, bottom=True)
            if a < 5:
                box(m, f'{pre}__{seam}', 0, y + r * 0.8, z0 - n * 0.5, 0.1, 2.05 - y - r * 0.8, 1.5, bottom=True)
        panel(o, f'{pre}__{skin}', [(q * 0.9, 2.0, -12.9), (q * 3.2, 1.95, -14.6), (q * 3.2, 1.95, -15.6), (q * 0.9, 2.0, -15.0)], 0.14)
        panel(o, f'{pre}__{skin}', [(q * 0.95, 2.4, -11.0), (q * 1.45, 4.5, -13.3), (q * 1.45, 4.5, -14.5), (q * 0.95, 2.4, -14.4)], 0.14)
        panel(o, f'{pre}__{RED}', [(q * 1.45, 4.5, -13.3), (q * 1.6, 5.1, -13.9), (q * 1.6, 5.1, -14.75), (q * 1.45, 4.5, -14.5)], 0.15)
        # nozzles: petals round a dark throat, its lining still glowing
        tube(side(q * 0.5), f'{pre}__{DARK}', 0, 2.05, 0.46, [(-14.0, 1.0), (-14.6, 1.0), (-15.0, 0.92), (-15.4, 0.78)], 12)
        tube(side(q * 0.5), f'{pre}__Metal_8a6a52', 0, 2.05, 0.3, [(-15.38, 1.0), (-15.42, 1.0)], 12)
        tube(side(q * 0.5), f'{pre}__{BLACK}', 0, 2.05, 0.2, [(-15.4, 1.0), (-15.44, 1.0)], 12)
    if gear:
        for x, z, rr in ((-0.16, -3.4, 0.3), (0.16, -3.4, 0.3), (-1.35, -9.4, 0.42), (1.35, -9.4, 0.42)):
            D.wheel(o, pre, x, rr, z, rr, 0.24 if rr > 0.4 else 0.16, WHITE, n=12)
        for x, z in ((0, -3.4), (-1.35, -9.4), (1.35, -9.4)):
            a = 0 if x == 0 else math.copysign(0.24, -x)
            D.pipe(o, f'{pre}__{WHITE}', [(x + a, 0.36, z), (x + a, 1.6, z + (0.25 if x == 0 else 0))], 0.09, 8)
            D.pipe(o, f'{pre}__{STEEL}', [(x + a, 0.75, z), (x + a, 1.5, z - 0.8)], 0.055, 6)
            panel(o, f'{pre}__{WHITE}', [(x + a * 1.9 + (0.3 if x == 0 else 0), 1.5, z + 0.5), (x + a * 1.9 + (0.3 if x == 0 else 0), 1.5, z - 0.7), (x + a * 1.9 + (0.36 if x == 0 else 0), 0.85, z - 0.6), (x + a * 1.9 + (0.36 if x == 0 else 0), 0.85, z + 0.4)], 0.05)


def carrier(b, plan):
    deck, lane = 'Deck_58636a', 'Deck_454e54'
    b.floors(lambda f: ('Metal', deck), band=0.7, edge=D.worn(YELLOW, '515b61'), skirt='Metal_59656d', below=-1.6,
             patches=[(rect(-8.2, -37, 0.2, 46.1), lane), (rect(-1000, -1000, -999, -999), deck)])
    red, white, yellow = D.worn(RED, '515b61'), D.worn(WHITE, '4e585e'), D.worn(YELLOW, '515b61')
    b.looks += [('Mesh', 'Art/TrackKit/Materials/M_Kit_Fence')]
    D.coping(b, 'Metal_6c7880', 0.34, 0.24, lamp='Glow_9fd8ff_hot', every=6.0)
    main = [tuple(p) for p in plan['floors'][0]['poly']]
    # the catapult: a steel slot with its lids, and the box it is worked from
    strip(b, 'Plate_6d767b', (-4, -36), (-4, 45.6), 1.1, 0.02)
    strip(b, BLACK, (-4, -36), (-4, 44.5), 0.13, 0.035)
    for q in (-1, 1):
        dashes(b, red, (-4 + q * 4.2, -36), (-4 + q * 4.2, 45), 0.32, 2.4, 1.2)
    hatch(b, -8.0, 41.5, 0.0, 45.2, material=yellow)
    # the landing deck runs off over the port side
    a, c = (4.5, -36), (-28.5, 18.5)
    for q in (-6.5, 6.5):
        p, r = moved([a, c], q, False)
        r2 = (p[0] + (r[0] - p[0]) * 0.97, p[1] + (r[1] - p[1]) * 0.97)
        if q > 0:
            p, r2 = (p[0] + (r2[0] - p[0]) * 0.0, p[1]), (p[0] + (r2[0] - p[0]) * 0.84, p[1] + (r2[1] - p[1]) * 0.84)
        strip(b, white, p, r2, 0.42, 0.024)
    dashes(b, yellow, a, (c[0] + 3, c[1] - 5), 0.4, 3.2, 2.6)
    # arresting wires
    for k in range(3):
        m = (a[0] + (c[0] - a[0]) * (0.10 + 0.13 * k), a[1] + (c[1] - a[1]) * (0.10 + 0.13 * k))
        d = Vector((c[0] - a[0], c[1] - a[1])).normalized()
        p, q = (m[0] - d.y * 7.6, m[1] + d.x * 7.6), (m[0] + d.y * 7.6, m[1] - d.x * 7.6)
        strip(b, BLACK, p, q, 0.12, 0.04)
        for e in (p, q):
            b.box('DECO_gear__' + STEEL, e[0], 0, e[1], 0.9, 0.12, 0.9, 30)
    # every trap leaves its rubber: lanes of it where the wires are, then whatever else has turned here
    runs = []
    for off in (-2.6, -1.1, 0.3, 1.9):
        d = Vector((c[0] - a[0], c[1] - a[1])).normalized()
        t0, t1 = b.random.uniform(1, 5), b.random.uniform(20, 34)
        p, q = [(a[0] + d.x * t - d.y * off, a[1] + d.y * t + d.x * off) for t in (t0, t1)]
        runs.append((p, q, ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2)))
    D.marks(b, *runs, gap=2.7, w=0.5, strong=0.55)
    D.marks(b, ((-2, -30), (-27, 12), (-15, -10)), ((20, 24), (2, -8), (6, 12)), ((-14, 40), (10, 30), (0, 34)), ((8, -28), (18, -4), (8, -10)))
    D.litter(b, 9, kinds=('oil', 'cover'), size=(0.8, 2.0))
    # where she is worked from: a steel lid over the catapult's pit, its lamp, and tie-down chains' box
    for k in range(12):
        b.box('DECO_gear__' + STEEL, -4 - 0.48, 0.022, -34 + k * 6.6, 0.1, 0.02, 0.5)
        b.box('DECO_gear__' + STEEL, -4 + 0.48, 0.022, -34 + k * 6.6, 0.1, 0.02, 0.5)
    # the lift is down: a square hole in the edge, its floor eight metres below
    b.box('SOLID_lift__' + deck, 18.6, -8.6, 12, 11.6, 0.6, 13.6)
    for z in (5.4, 18.6):
        for x in (13.4, 23.6):
            b.box('DECO_lift__' + STEEL, x, -9, z, 0.5, 8.6, 0.5)
            b.box('DECO_lift__' + YELLOW, x, -8.3, z, 0.7, 0.9, 0.7)
    b.box('DECO_lift__' + BLACK, 11.9, -8, 12, 0.8, 7.4, 13)
    # the hangar's doors half open behind it, lit from inside; stripes round the lift's edge
    for k in range(4):
        b.box('DECO_lift__Metal_7c8a93', 12.36, -7.9, 7.2 + k * 1.1, 0.12, 6.6, 0.9)
        b.box('DECO_lift__Metal_7c8a93', 12.36, -7.9, 16.8 - k * 1.1, 0.12, 6.6, 0.9)
    b.box('DECO_lit__Glow_ffd9a0_hot', 12.34, -2.3, 12, 0.1, 0.35, 3.4, bottom=True)
    strip(b, YELLOW, (13.4, 6.2), (23.9, 6.2), 0.4, -7.96)
    strip(b, YELLOW, (13.4, 17.8), (23.9, 17.8), 0.4, -7.96)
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
    island(b, grey, pale)
    for z in (-31, -27.5, -20, -16.5):
        b.box('DECO_island__' + pale, 16.98, 0.12, z, 0.14, 2.45, 1.4)
        b.box('DECO_island__' + DARK, 16.92, 0.22, z, 0.12, 2.2, 1.1)
        b.box('DECO_island__' + STEEL, 16.84, 1.1, z + 0.38, 0.1, 0.34, 0.1)
        if z in (-27.5, -20):
            D.signal(b, 16.75, 2.95, z, -1, 'DECO_alarm__Glow_ff3a20_hot', 'DECO_island', 1, 0.3)
        else:
            D.bulkhead(b, 'DECO_island', 16.9, 2.95, z, dx=-1, dz=0)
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
        for k in range(3):
            e = x + (k - 1) * w / 3
            for q in (-1, 1):
                beam(b, 'DECO_deflector__' + STEEL, (e + q * w / 9, 0, -39.5), (e + q * w / 9, 2.2, -38.25), 0.16)
            for up in (0.75, 1.7):
                # ribs on the face
                panel(b, 'DECO_deflector__Metal_5d676d', [(e - w / 6 + 0.14, up, -36.87 - up * 0.64), (e + w / 6 - 0.14, up, -36.87 - up * 0.64), (e + w / 6 - 0.14, up + 0.16, -36.87 - (up + 0.16) * 0.64), (e - w / 6 + 0.14, up + 0.16, -36.87 - (up + 0.16) * 0.64)], 0.1)
        b.box('DECO_deflector__' + YELLOW, x, 0.02, -36.55, w, 0.1, 0.28, bottom=True)
    aft = [(-34, -36), (-30, -120), (-24, -150), (22, -150), (26, -120), (26, -36)]
    v, t = triangles([aft])
    for q in t:
        if inside(middle(v, q), aft):
            b.face('DECO_aft__' + deck, [(v[i][0], 0, v[i][1]) for i in q][::-1])
    for p, q in zip(aft, aft[1:]):
        b.solid('DECO_aft__Metal_59656d', [[(p[0], 0, p[1]), (q[0], 0, q[1]), (q[0], -1.6, q[1]), (p[0], -1.6, p[1])]], (0, 0, -90))
    strip(b, white, (12, -140), (4.5, -40), 0.4)
    for q in (-1, 1):
        strip(b, white, (12 + q * 12, -140), (4.5 + q * 10, -40), 0.3)
    deck_crane(b, -24, -80)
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
        for e in walk([p, q], 6.0)[1:-1]:
            # a raft in its canister
            o = At(b, e[0] + n.x * 1.1, -1.0, e[1] + n.y * 1.1, math.degrees(math.atan2(n.x, n.y)))
            D.disc(o, 'DECO_nets__' + WHITE, 0, 0.36, 0, 0.36, 1.5, 'x', 10)
            for w in (-0.45, 0.45):
                D.disc(o, 'DECO_nets__' + DARK, w, 0.36, 0, 0.385, 0.12, 'x', 10)
    hull(b)
    sea(b, SEA)
    for x, z, yaw, s in ((-250, 170, 8, 1.0), (420, 60, -6, 1.0), (240, 620, 3, 1.1)):
        frigate(b, x, z, yaw, s)
    # the runner: the jet on the catapult
    R = At(b, 0, 0, 0)
    before = set(b.parts)
    jet(R, 'RUN_jet')
    for q in (-1, 1):
        cone(R, 'RUN_plume__Plume_ff8a4a', (q * 0.5, 2.05, -15.3), (0, 0, -1), 0.42, 7.5)
    b.run = dict(x=-4, y=0, z=-36, yaw=0, speed=0, push=9.5, lead=0, lane=82, length=15.4, width=8.4, boxes=[0, 1.55, -7.7, 2.7, 2.4, 14.6])


def island(b, grey, pale):
    """What stands on the island: its galleries and their rails, windows in frames, the funnel, aerials, and the radar that turns."""
    I = 'DECO_island__'
    # mullions: the bridge looks out of panes, not out of a slot
    for (x, z, w, d), y, h in (((20.4, -23, 7.95, 15.65), 7.6, 1.15), ((20.8, -22.2, 6.7, 8.6), 11.2, 1.1)):
        for q in (-1, 1):
            for k in range(int(d / 1.3) + 1):
                b.box(I + pale, x + q * (w / 2 + 0.02), y - 0.05, z - d / 2 + 0.1 + k * (d - 0.2) / int(d / 1.3), 0.12, h + 0.1, 0.16)
            for k in range(int(w / 1.3) + 1):
                b.box(I + pale, x - w / 2 + 0.1 + k * (w - 0.2) / int(w / 1.3), y - 0.05, z + q * (d / 2 + 0.02), 0.16, h + 0.1, 0.12)
        b.box(I + grey, x, y + h, z, w + 0.7, 0.16, d + 0.7, bottom=True)
        b.box(I + grey, x, y - 0.2, z, w + 0.25, 0.16, d + 0.25, bottom=True)
    # galleries
    for y, x0, x1, z0, z1 in ((6.3, 16.2, 24.8, -33.4, -14.6), (9.7, 16.9, 24.3, -30.6, -15.4)):
        b.box(I + 'Plate_6d767b', (x0 + x1) / 2, y - 0.16, (z0 + z1) / 2, x1 - x0, 0.16, z1 - z0, bottom=True)
        D.rail(b, [(x0, z0), (x1, z0), (x1, z1), (x0, z1), (x0, z0)], y, tube='Metal_93a0a8', infill='', name='islandrail', solid=False, high=1.1)
    for k in range(7):
        beam(b, I + STEEL, (17.0, 5.2, -32 + k * 2.6), (16.3, 6.15, -32 + k * 2.6), 0.14)
    D.ladder(At(b, 17.0, 0, -29.2, 90), I + STEEL, 0, -0.16, 0.3, 7.2, -1)
    # pipes, lockers, hoses by the doors
    for z, h in ((-25.4, 5.4), (-24.9, 4.6), (-22.6, 5.4)):
        D.pipe(b, I + STEEL, [(16.86, 0.3, z), (16.86, h, z), (17.2, h, z)], 0.09, 8, 0.25)
    for z in (-29.0, -18.2):
        b.box(I + RED, 16.9, 0.7, z, 0.3, 1.1, 0.9)
        D.disc(b, I + WHITE, 16.72, 1.25, z, 0.3, 0.08, 'x', 12)
    for k in range(3):
        b.box(I + 'Metal_59656d', 17.0, 3.9, -32 + k * 7.6, 0.2, 0.9, 1.5, bottom=True)
    # funnel, leaning aft, its lip burnt
    for y0, y1, a, c, tone in ((13.2, 15.8, 1.0, 0.95, grey), (15.8, 17.6, 0.95, 0.9, grey), (17.6, 18.5, 0.93, 0.9, BLACK)):
        ring = lambda y, k: [(21.4 + 1.25 * k * math.cos(2 * math.pi * i / 12), y, -28.6 - (y - 13.2) * 0.3 + 2.0 * k * math.sin(2 * math.pi * i / 12)) for i in range(12)]
        A, B = ring(y0, a), ring(y1, c)
        b.solid(I + tone, [[A[i], A[(i + 1) % 12], B[(i + 1) % 12], B[i]] for i in range(12)] + [B], (21.4, (y0 + y1) / 2, -28.6 - ((y0 + y1) / 2 - 13.2) * 0.3))
    mast(b, 'DECO_mast__' + grey, 20.8, -21, 13.2, 27, 2.0, 2.8, 0.26)
    for y, w in ((18.5, 6.5), (22, 4.6), (25.2, 3.0)):
        b.box('DECO_mast__' + pale, 20.8, y, -21, w, 0.24, 1.2, bottom=True)
        for q in (-1, 1):
            beam(b, 'DECO_mast__' + grey, (20.8 + q * 0.9, y - 1.1, -21), (20.8 + q * w * 0.42, y, -21), 0.16)
            b.cylinder('DECO_mast__' + WHITE, 20.8 + q * w * 0.45, y + 0.2, -21, 0.1, 1.9, 6, 0.06)
            b.ball('DECO_domes__Paint_d6d9d4', 20.8 + q * w * 0.28, y + 0.55, -21, 0.4, 10)
    D.ladder(At(b, 20.8, 0, -19.9, 0), 'DECO_mast__' + STEEL, 0, 0, 13.3, 26.5, 1)
    b.cylinder('DECO_mast__' + grey, 20.8, 27, -21, 0.34, 1.3, 12, 0.26)
    # the radar: a curved lattice on an arm
    S, R = 'SPIN_radar__', At(b, -20.8, -28, 21)  # drawn round its own hub
    for k in range(9):
        a = (k - 4) * 0.14
        x, z = 20.8 + 4.6 * math.sin(a) * 1.25, -21 + 1.5 - 4.6 * (1 - math.cos(a)) - 0.6
        box(R, S + pale, x, 28.3, z, 0.16, 2.3, 0.2, math.degrees(a), bottom=True)
        if k < 8:
            a1 = a + 0.14
            x1, z1 = 20.8 + 4.6 * math.sin(a1) * 1.25, -21 + 1.5 - 4.6 * (1 - math.cos(a1)) - 0.6
            for up in (28.35, 29.05, 29.8, 30.5):
                beam(R, S + pale, (x, up, z), (x1, up, z1), 0.13)
    box(R, S + grey, 20.8, 28.2, -20.7, 0.7, 0.5, 1.8, bottom=True)
    beam(R, S + grey, (20.8, 28.4, -21), (20.8, 29.3, -22.6), 0.2)
    box(R, S + RED, 20.8, 29.1, -22.7, 1.3, 0.36, 0.36, bottom=True)
    b.spin = dict(x=20.8, y=28, z=-21, speed=38, axis=[0, 1, 0])
    for x, y, z, r in ((21.2, 20.2, -27, 1.8), (19.0, 14.6, -18.8, 1.3)):
        b.ball('DECO_domes__Paint_d6d9d4', x, y, z, r, 20)
        b.lathe('DECO_domes__' + grey, x, y - r - 0.3, z, [(r * 0.9, 0), (r * 0.72, 0.55)], 14)
    for z in (-30, -17):
        # lights that wash the deck
        b.box(I + DARK, 16.5, 9.0, z, 0.6, 0.5, 1.0, bottom=True)
        b.box('DECO_lit__Glow_fff1d6_hot', 16.18, 9.06, z, 0.08, 0.38, 0.84, bottom=True)


def deck_crane(b, x, z):
    """The yellow crane that lifts a wrecked jet out of the way; parked among them, aft."""
    o = At(b, x, 0, z, 152)
    yel = 'Metal_dda32a'
    box(o, 'DECO_tilly__' + yel, 0, 0.8, 0, 3.0, 1.1, 8.4, bottom=True)
    box(o, 'DECO_tilly__' + yel, 0, 1.9, 2.7, 2.6, 1.5, 2.2, taper=0.15)
    box(o, 'DECO_tilly__Glass_2a3a45', 0, 2.3, 3.0, 2.46, 0.8, 2.1, taper=0.12)
    box(o, 'DECO_tilly__' + DARK, 0, 1.9, -2.4, 2.4, 1.3, 2.6)
    for q in (-1, 1):
        for e in (-3.0, -1.3, 2.9):
            D.wheel(o, 'DECO_tilly', q * 1.45, 0.8, e, 0.8, 0.6, yel)
        beam(o, 'DECO_tilly__' + yel, (q * 0.9, 3.0, -1.4), (q * 0.25, 9.6, 8.4), 0.4)
        beam(o, 'DECO_tilly__' + DARK, (q * 0.9, 3.1, -3.2), (q * 0.25, 9.6, 8.3), 0.1)
    for k in range(6):
        t = 0.12 + k * 0.15
        at = lambda t, q: (q * (0.9 - 0.65 * t), 3.0 + 6.6 * t, -1.4 + 9.8 * t)
        beam(o, 'DECO_tilly__' + yel, at(t, -1), at(t + 0.12, 1), 0.2)
    D.pipe(o, 'DECO_tilly__' + BLACK, [(0, 9.5, 8.4), (0, 5.2, 8.4)], 0.06, 6)
    box(o, 'DECO_tilly__' + RED, 0, 4.6, 8.4, 0.5, 0.7, 0.5, bottom=True)


def tug(b, x, z, yaw):
    o = At(b, x, 0, z, yaw)
    yel = 'Metal_dda32a'
    box(o, 'SOLID_tug__' + yel, 0, 0.3, 0, 1.9, 0.65, 3.4, bottom=True)
    box(o, 'SOLID_tug__' + yel, 0, 0.95, -0.9, 1.7, 0.5, 1.4)
    box(o, 'SOLID_tug__' + BLACK, 0, 0.95, 0.5, 1.2, 0.35, 0.7)
    box(o, 'DECO_tug__' + BLACK, 0, 1.25, 0.2, 1.2, 0.55, 0.16)
    box(o, 'DECO_tug__' + DARK, 0, 0.35, 1.76, 1.7, 0.3, 0.16, bottom=True)
    for k in range(5):
        box(o, 'DECO_tug__' + DARK, -0.56 + k * 0.28, 1.42, -0.9, 0.12, 0.06, 1.0, bottom=True)
    D.pipe(o, 'DECO_tug__' + BLACK, [(0, 0.95, 1.25), (0, 1.35, 1.05)], 0.05, 6)
    D.disc(o, 'DECO_tug__' + BLACK, 0, 1.42, 1.02, 0.22, 0.05)
    D.pipe(o, 'DECO_tug__' + STEEL, [(0, 0.5, -1.7), (0, 0.42, -2.5)], 0.08, 8)
    for q in (-1, 1):
        box(o, 'DECO_tug__' + BLACK, q * 0.955, 0.5, 0, 0.03, 0.2, 1.2, bottom=True)
        box(o, 'DECO_lit__Glow_ffe2b0', q * 0.62, 0.62, 1.71, 0.34, 0.2, 0.05, bottom=True)
        for e in (-1.1, 1.1):
            D.wheel(o, 'DECO_tug', q * 0.9, 0.38, e, 0.38, 0.34, WHITE, n=14)
    b.cylinder('DECO_lit__Glow_ffae2c_hot', *o.p((0.6, 1.45, -1.4)), 0.12, 0.22, 10, 0.08)


def carts(b, x, z, yaw):
    """Crates lashed under a net of straps and a fuel bowser with its hose reel."""
    o = At(b, x, 0, z, yaw)
    for k, (a, c, w, h) in enumerate(((-1.5, 0, 1.5, 1.2), (0.2, 0.2, 1.5, 1.2), (-0.6, 0.1, 1.4, 1.0))):
        y = 1.2 if k == 2 else 0
        box(o, 'SOLID_carts__Fabric_5f665a', a, y, c, w, h, 1.3, k * 3)
        for q in (-0.38, 0.38):
            box(o, 'DECO_carts__' + BLACK, a + q, y, c, 0.1, h + 0.03, 1.34, k * 3)
        for up in (0.08, h - 0.2):
            box(o, 'DECO_carts__Fabric_4a5147', a, y + up, c, w + 0.05, 0.12, 1.35, k * 3)
        box(o, 'DECO_carts__' + YELLOW, a, y + h * 0.42, c + 0.67, 0.3, 0.3, 0.03, k * 3 + 0.01, bottom=True)
    box(o, 'SOLID_carts__Metal_8d9496', 1.95, 0.25, 0, 1.3, 1.1, 1.9)
    box(o, 'DECO_carts__' + YELLOW, 1.95, 1.35, 0, 1.0, 0.12, 1.5, bottom=True)
    D.disc(o, 'DECO_carts__' + RED, 1.95, 0.85, 1.02, 0.42, 0.16)
    D.disc(o, 'DECO_carts__' + BLACK, 1.95, 0.85, 1.06, 0.3, 0.2)
    for q in (-1, 1):
        D.wheel(o, 'DECO_carts', 1.95 + q * 0.6, 0.27, 0.6, 0.27, 0.2, n=10)
        D.wheel(o, 'DECO_carts', 1.95 + q * 0.6, 0.27, -0.6, 0.27, 0.2, n=10)
    D.pipe(o, 'DECO_carts__' + YELLOW, [(1.45, 1.2, -0.95), (1.45, 1.75, -1.15), (2.45, 1.75, -1.15), (2.45, 1.2, -0.95)], 0.05, 6, 0.15)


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
        # plates and scuttles along her side, an anchor at the bow
        for k in range(16):
            z = -140 + k * 11
            if half(z, -6) > 14:
                b.box('DECO_hull__' + DARK, q * half(z, -12) - 3 + q * 0.06, -13.2, z, 0.3, 0.8, 1.0, bottom=True)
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
    mast(o.b, 'DECO_escort__' + g, *[o.p((0, 0, 12))[i] for i in (0, 2)], SEA + 19, SEA + 36, 3.4, 3.4, 0.5)
    for y, w in ((25, 9), (30, 6)):
        box(o, 'DECO_escort__' + g, 0, y, 12, w, 0.5, 1.2, bottom=True)
    o.b.ball('DECO_escort__' + WHITE, *o.p((0, 21.5, 2)), 2.0, 12)
    o.b.ball('DECO_escort__' + WHITE, *o.p((0, 15, -27)), 1.6, 12)
    # the funnels, the gun and the flat where her helicopter lands
    for a in (-6, -12):
        box(o, 'DECO_escort__' + DARK, 0, 19.5, a * s, 3.4, 2.2, 3.4, taper=0.15)
    o.b.cylinder('DECO_escort__' + g, *o.p((0, 7.5, 38 * s)), 2.4, 2.4, 10, 1.7)
    beam(o, 'DECO_escort__' + DARK, (0, 9.4, 39 * s), (0, 10.6, 48 * s), 0.5)
    for q in (-1, 1):
        for k in range(5):
            box(o, 'DECO_escort__' + WHITE, q * 6.3 * s, 8.0, (-20 + k * 4) * s, 0.9, 0.9, 2.2)
        D.pipe(o, 'DECO_escort__' + STEEL, [(q * 6.6 * s, 8.2, -58 * s), (q * 7.6 * s, 8.2, -38 * s), (q * 8.0 * s, 8.2, 0), (q * 6.8 * s, 9.2, 30 * s)], 0.12, 5)
    box(o, 'DECO_escort__Glass_21333f', 0, 16, 14.2 * s, 9.6 * s, 1.2, 16 * s)


# --- the volcano ------------------------------------------------------------------------------------------------------------------

LAVA = -8.0


def volcano(b, plan):
    hub, crust = 'Basalt_5a5053_warm', ASH
    b.floors(lambda f: ('Stone', hub), band=0.45, edge=crust, skirt='Basalt_4c4142_hot', below=LAVA - 3)
    for level, loop in b.rims:
        D.crust(b, 'DECO_lines__' + crust, loop, True, -1, 0.95, 0.75, 0.016)
    for level, loop in b.rims:
        # blocks that have come away from the edge hang on below it
        for p in walk(loop, 2.1, True):
            s = b.random.uniform(0.5, 1.15)
            prism(b, 'DECO_ledge__Rock_4a3f40', p[0] * 1.002, p[1] * 1.002, s, b.random.uniform(0.9, 3.2), -3.6 - b.random.uniform(0, 1.2), 6, 0.9)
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
            column(b, 'SOLID_plug__' + ('Rock_6a5a58' if (i + count) % 2 else 'Rock_574a4b'), x, z, 0.98, h)
    # what wells up round it, here and there
    for a0, a1, w in ((10, 62, 0.34), (88, 120, 0.26), (150, 228, 0.42), (262, 300, 0.3), (322, 352, 0.24)):
        for k, (tone, share, y) in enumerate((('Glow_ff4a10_hot', 1.0, 0.03), ('Glow_ff8a1e_hot', 0.45, 0.036))):
            arc = [(4.45 * math.cos(math.radians(a0 + (a1 - a0) * t / 12)), 4.45 * math.sin(math.radians(a0 + (a1 - a0) * t / 12))) for t in range(13)]
            D.crust(b, 'DECO_lines__' + tone, arc, False, 1, w * share, 0.5 * share, y, a0)
    # broken columns lie about
    for x, z, yaw, long in ((9.4, -7.5, 30, 3.4), (-10.6, 3.2, 100, 2.8), (1.8, 10.8, -14, 3.0)):
        lying(b, x, z, yaw, long)
    D.marks(b, ((-11, -6), (7, 11), (-6, 7)), ((10, 9), (11, -9), (16, 1)), ((-3, -12), (-12, 8), (-14, -3)), strong=0.6)
    # the lake and the walls round it
    b.sheet('DECO_lake__Lava_ff6a10', [[(-260, LAVA, z), (260, LAVA, z)] for z in (-260, 260)], [[(0, 0), (1, 0)], [(0, 1), (1, 1)]])
    gap = math.radians(62)       # a breach the last flow went out by
    way = lambda r, f: 0.055 * math.sin(r * 0.07 + f * 5) + 0.02 * math.sin(r * 0.19 + f)
    falls = ((math.radians(205), 13), (math.radians(300), 8), (math.radians(128), 10))

    def wall(x, z):
        r, a = math.hypot(x, z), math.atan2(z, x)
        if r < 92:
            return None
        away = abs(math.atan2(math.sin(a - gap), math.cos(a - gap)))
        rough = fbm(x, z, 46, 3) * 26 + fbm(x, z, 13, 8) * 6
        # the channels lava has worn on its way down: no ribs or steps there
        worn = max(smooth(17, 9, abs(math.atan2(math.sin(a - f - way(r, f)), math.cos(a - f - way(r, f)))) * r) for f, _ in falls)
        edge = 128 + 20 * fbm(math.cos(a) * 40, math.sin(a) * 40, 22, 1) - D.buttress(x, z, 40, 6) * 1.25 * (1 - worn)
        up = smooth(edge - 26, edge + 88, r)
        top = 92 - 74 * (1 - smooth(0.12, 0.62, away))
        y = LAVA - 6 + up * top + rough * up * 0.9 * (1 - worn * 0.7)
        y += (D.ledges(y, LAVA, 17.0, x, z) - y) * smooth(LAVA - 2, LAVA + 6, y) * (1 - worn)
        return y - 3.0 * worn * smooth(0.02, 0.1, up)
    rock = 'Strata_7a5f58_cap8a7163'
    b.land(wall, rock, 300, 4.0, fine=175)
    D.boulders(b, 'DECO_scree__' + rock, 90, lambda x, z: (wall(x, z) or -99) > LAVA + 0.5 and wall(x, z) < 50, wall_or(wall), (0.9, 3.2), 190, 95, 5)
    # lava comes down in three places
    for a, w in falls:
        rows, uvs, run, last, ceil = [], [], 0.0, None, 1e9
        for k in range(120):
            r = 206 - k * 1.5
            x, z = r * math.cos(a + way(r, a)), r * math.sin(a + way(r, a))
            nx, nz = -math.sin(a), math.cos(a)
            ww = w * (0.34 + 0.5 * smooth(0, 70, k) + 0.16 * noise.noise(Vector((k * 0.09, a * 3, 4))))
            y = max(max(wall(x + nx * ww * e, z + nz * ww * e) or LAVA for e in (-0.6, 0, 0.6)), LAVA - 0.5)
            ceil = min(ceil, y)
            row = [(x + nx * ww * e, ceil + 1.5 - abs(e) ** 2 * 1.5, z + nz * ww * e) for e in (-1, -0.5, 0, 0.5, 1)]
            if last:
                run += math.dist(last, row[2])
            last = row[2]
            rows.append(row)
            uvs.append([(e * ww / 16, -run / 16) for e in (-1, -0.5, 0, 0.5, 1)])
            if ceil <= LAVA + 0.2:
                break
        b.sheet('DECO_falls__LavaFall_ff6a10', rows, uvs)
    # crust adrift
    for _ in range(46):
        a, r = b.random.uniform(0, 6.28), b.random.uniform(38, 112)
        s = b.random.uniform(1.5, 6.5)
        prism(b, 'DECO_drift__Rock_4a4042', r * math.cos(a), r * math.sin(a), s, 1.2 + s * b.random.uniform(0.05, 0.3), LAVA - 0.8, b.random.randint(5, 8), 0.72)
    # stacks of columns stand in the lake: what is left of the floor that was
    for k, (deg, r, tall) in enumerate(((20, 47, 9), (48, 60, 15), (82, 50, 7), (112, 66, 19), (148, 48, 11), (176, 63, 16), (228, 50, 8), (252, 70, 21), (282, 52, 12), (322, 58, 17), (345, 76, 24))):
        cx, cz = r * math.cos(math.radians(deg)), r * math.sin(math.radians(deg))
        rad = 1.15 + 0.03 * tall
        for ring, count in ((0, 1), (1, 6), (2, 12)):
            for i in range(count):
                a = math.pi * 2 * i / count + k
                if ring == 2 and noise.noise(Vector((i * 0.7, k, 2))) < -0.1:
                    continue
                h = tall * (1 - 0.3 * ring) * b.random.uniform(0.72, 1.1)
                column(b, 'DECO_stacks__' + ('Rock_6a5a58' if (i + ring) % 2 else 'Rock_574a4b'), cx + ring * rad * 1.74 * math.cos(a), cz + ring * rad * 1.74 * math.sin(a), rad, h + 3, LAVA - 3)
    for k in range(5):
        a = k * 1.257
        b.lamp(33 * math.cos(a), LAVA + 5, 33 * math.sin(a), (1, 0.42, 0.12), 90, 46)


ASH = 'Slab_a8917a'


def wall_or(wall):
    return lambda x, z: wall(x, z) if wall(x, z) is not None else LAVA - 9


def column(b, part, x, z, r, h, y=-0.1):
    """One column of basalt: six sided, its top worn round, a joint or two across it."""
    at = lambda q, u: [(x + q * math.cos(math.pi * i / 3 + x), y + u, z + q * math.sin(math.pi * i / 3 + x)) for i in range(6)]
    cuts = sorted(h * b.random.uniform(0.3, 0.9) for _ in range(2 if h > 5 else 1))
    prof = [(r, 0)]
    for c in cuts:
        prof += [(r, c - 0.09), (r * 0.93, c - 0.03), (r * 0.93, c + 0.03), (r, c + 0.09)]
    prof += [(r, h - 0.22), (r * 0.8, h)]
    rows = [at(q, u) for q, u in prof]
    for A, B in zip(rows, rows[1:]):
        b.solid(part, [[A[i], B[i], B[(i + 1) % 6], A[(i + 1) % 6]] for i in range(6)], (x, (A[0][1] + B[0][1]) / 2, z))
    b.solid(part, [rows[-1]], (x, y, z))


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
    top, side, rim = f'PLATE_{n}_top__Basalt_625659_hot', f'PLATE_{n}_side__Basalt_4c4142_hot', f'PLATE_{n}_rim__' + ASH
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
        # its side: a lip, then broken back unevenly
        mid = [(p[0] + (c[0] - p[0]) * k, y + 0.5 * noise.noise(Vector((p[0] * 0.5, 1, p[1] * 0.5))), p[1] + (c[2] - p[1]) * k) for p in (loop[i], loop[j]) for k, y in ((0.07, -1.2), (0.05, -2.6))]
        rows = [[(loop[i][0], 0, loop[i][1]), (loop[j][0], 0, loop[j][1])], [mid[0], mid[2]], [mid[1], mid[3]], [(low[i][0], -4.5, low[i][1]), (low[j][0], -4.5, low[j][1])]]
        for A, B in zip(rows, rows[1:]):
            b.solid(side, [[A[0], A[1], B[1], B[0]]], c)
    way = 1 if area(loop) < 0 else -1
    far = [p for p in loop if math.hypot(*p) > outer - 0.9]
    if len(far) > 2:
        D.crust(b, rim.replace('_rim__', '_crust__'), far, False, way, 0.95, 0.8, 0.016, n)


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
    yellow, white = D.worn(YELLOW, '8f8e86'), D.worn(WHITE, '8b8c86')
    b.looks += [('Mesh', 'Art/TrackKit/Materials/M_Kit_Fence')]
    patches = [(rect(-40, -3.3, 40, 3.3), 'Wood_3c3026'), (rect(-34, -30, -18, -9), old), (rect(-2, -30, 14, -9), new), (rect(-14, 9, 2, 28), new), (rect(18, 9, 34, 28), old),
               (rect(-40, -9, -20, -3.3), new), (rect(20, 3.3, 40, 9), old)]
    b.floors(lambda f: ('Concrete', slab), band=0.75, edge=yellow, skirt='Concrete_8d8b83_runs', below=-1.5, patches=patches)
    D.coping(b, 'Metal_8a3a28', 0.55, 0.2, bolts='Metal_7a3222', every=2.4)
    # the crossing: boards between and beside the rails, a panel every four metres, its bolts at the ends
    rows = [(-0.56 + 0.285 * k, 0.262) for k in range(5)] + [(q * (1.18 + 0.33 * k), 0.305) for q in (-1, 1) for k in range(7)]
    for k in range(20):
        for z, w in rows:
            x0, tone = -39.95 + k * 4 + b.random.uniform(0, 0.03), b.random.choice(('Grain_8a6a48', 'Grain_77593c', 'Grain_8a6a48', 'Grain_997a55'))
            f = [(x0, 0.014, z - w / 2), (x0 + 3.92, 0.014, z - w / 2), (x0 + 3.92, 0.014, z + w / 2), (x0, 0.014, z + w / 2)]
            b.solid('DECO_lines__' + tone, [f], (x0, -50, z))
        for x in (-39.7 + k * 4, -36.3 + k * 4):
            for z in (-2.5, -1.4, 0, 1.4, 2.5):
                b.box('DECO_lines__Metal_5d666c', x, 0.012, z, 0.16, 0.012, 0.16)
    for q in (-1, 1):
        strip(b, BLACK, (-40, q * 0.86), (40, q * 0.86), 0.34, 0.02)
        b.box('DECO_rails__Brushed_aab2b6', 0, 0, q * 0.78, 80, 0.06, 0.1)
        b.box('DECO_rails__Metal_6e4a38', 0, 0, q * 0.86, 80, 0.03, 0.05)
        strip(b, yellow, (-39.2, q * 3.9), (39.2, q * 3.9), 0.3)
        hatch(b, -39, *(sorted((q * 4.3, q * 5.5))[:1]), 39, sorted((q * 4.3, q * 5.5))[1], step=2.2, w=0.7, material=yellow)
        # channel iron along the boards' ends
        b.box('DECO_rails__Metal_5d666c', 0, 0, q * 3.36, 79.6, 0.03, 0.14)
    for x in (-18, -2, 14):
        strip(b, 'Concrete_6b6a64', (x, -29.2), (x, -9), 0.09)
    for x in (-14, 2, 18):
        strip(b, 'Concrete_6b6a64', (x, 9), (x, 27.2), 0.09)
    for z in (-19.5, 18.5):
        strip(b, 'Concrete_6b6a64', (-33.2 if z < 0 else -13.2, z), (13.2 if z < 0 else 33.2, z), 0.09)
    # loading bays, painted, an arrow in each showing which way in
    for x, z0, q in ((-29, -28, 1), (-22.5, -28, 1), (22, 13, -1), (28.5, 13, -1)):
        patch_lines(b, x - 2.6, z0, x + 2.6, z0 + 13, white, 0.22)
        m, yy = z0 + 6.5, 0.027
        for f in ([(x - 0.22, m - 2.2 * q), (x + 0.22, m - 2.2 * q), (x + 0.22, m + 0.4 * q), (x - 0.22, m + 0.4 * q)], [(x - 0.8, m + 0.4 * q), (x + 0.8, m + 0.4 * q), (x, m + 2.0 * q)]):
            b.solid('DECO_lines__' + white, [[(c[0], yy, c[1]) for c in f]], (x, -50, m))
    D.marks(b, ((-26, -24), (6, 14), (-14, 0)), ((26, 22), (-8, -14), (8, 6)), ((-34, 2), (4, -24), (-6, -4)), ((10, -11), (-12, 24), (6, 12)), ((30, 6), (20, 26), (14, 10)))
    D.litter(b, 11, clear=((3.5, -19, 9),))
    for x, z in ((-31.5, -13), (11.5, -14.5), (-11, 14.5), (31, 25.5), (-16.4, -27.5), (16.4, 11.5)):
        D.spot(b, 'drain', x, z, 1.3, 0.8, 90, 0.9)
    for x, z in ((-12, -12), (12, 18), (26, 11)):
        D.spot(b, 'cover', x, z, 1.1, 1.1, 0, 0.85)
    gantry(b)
    # crossing lamps out by both ends
    for x, z in ((-36.5, -7.4), (36.5, 7.4), (-36.5, 7.4), (36.5, -7.4)):
        b.cylinder('SOLID_post__' + STEEL, x, 0, z, 0.19, 3.9, 12)
        b.cylinder('DECO_post__' + DARK, x, 0, z, 0.42, 0.14, 12)
        D.hazard(b, 'DECO_post', x, 0.14, z, 0.44, 0.44, 0.9)
        q = math.copysign(1, z)
        b.box('DECO_post__' + BLACK, x, 2.55, z, 1.7, 0.85, 0.2, bottom=True)
        for e in (-0.48, 0.48):
            for f in (-1, 1):
                D.disc(b, 'DECO_alarm__Glow_ff2a18_hot', x + e, 2.97, z + f * 0.14, 0.27, 0.1)
                D.disc(b, 'DECO_post__' + DARK, x + e, 2.97, z + f * 0.09, 0.36, 0.06)
        # the cross over them
        for a in (-1, 1):
            beam(b, 'DECO_post__' + WHITE, (x - 0.75, 3.95 - a * 0.4, z), (x + 0.75, 3.95 + a * 0.4, z), 0.17)
            for e in (-0.55, 0.55):
                beam(b, 'DECO_post__' + RED, (x + e - 0.16, 3.95 + a * (e - 0.16) * 0.533, z), (x + e + 0.16, 3.95 + a * (e + 0.16) * 0.533, z), 0.18)
    # goods on the yards
    D.container(b, -10.5, -26.4, 90, 'Corrugated_2f6d86')
    D.container(b, -10.5, -26.4, 90, 'Corrugated_b5552f', 2.6)
    D.container(b, 8.2, 24.6, 84, 'Corrugated_c79a34')
    D.container(b, 31.4, 12.6, 0, 'Corrugated_54806a')
    for x, z in ((-30.6, -11.6), (10.6, -12.5), (-11, 12.5)):
        logs(b, x, z, 90 if x > 0 else 0)
    yard_crane(b)
    for path in ([(-33.7, -29), (-33.7, -19)], [(13.7, -28), (13.7, -20)], [(33.7, 14), (33.7, 27)], [(-13.7, 18), (-13.7, 27.5)], [(-8, 27.7), (3, 27.7)]):
        D.rail(b, path)
    signal_box(b)
    # the line goes on over open girders: nothing to drive on
    red = 'Metal_a8442e'
    for q in (-1, 1):
        for z in (-1.35, 1.35):
            b.box('DECO_line__' + red, q * 96, -2.0, z, 112, 1.9, 0.5, bottom=True)
            b.box('DECO_rails__Metal_9aa3a8', q * 96, 0, math.copysign(0.78, z), 112, 0.06, 0.12)
        for k in range(112):
            b.box('DECO_line__Wood_54422f', q * (40.6 + k), -0.18, 0, 0.3, 0.16, 3.6, bottom=True)
        for k in range(10):
            x = q * (44 + k * 11)
            beam(b, 'DECO_line__' + red, (x, -1.8, -1.3), (x + q * 5.5, -1.8, 1.3), 0.2)
        for k in range(28):
            # stiffeners on the girders
            for z in (-1.63, 1.63):
                b.box('DECO_line__' + red, q * (42 + k * 3.5), -1.95, z, 0.16, 1.8, 0.2, bottom=True)
        for z in (-1.35, 1.35):
            for up in (-2.1, -0.28):
                b.box('DECO_line__' + red, q * 90, up, z, 99, 0.14, 0.8, bottom=True)
        # a walkway for the men who look after it
        b.box('DECO_line__Plate_6d767b', q * 90, -0.22, 2.55, 98, 0.1, 1.0, bottom=True)
        for k in range(21):
            x = q * (42 + k * 4.7)
            b.box('DECO_line__' + YELLOW, x, -0.2, 3.0, 0.15, 1.3, 0.15)
            beam(b, 'DECO_line__' + red, (x, -1.7, 1.6), (x, -0.3, 2.95), 0.16)
        for up in (0.5, 1.06):
            b.box('DECO_line__' + YELLOW, q * 90, up, 3.0, 94.5, 0.1, 0.1, bottom=True)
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
    rock = 'Strata_a3917a_cap6f9440'
    b.land(ground_v, rock, 430, 4.4, paint=lambda x, z, y, up: 'Gravel_b0a287' if y < RIVER + 3.5 else None, fine=165,
           # the hillside is open where the line goes into it
           hole=lambda x, z: abs(z) < 15.6 and MOUTH - 0.7 < abs(x) < MOUTH + 2, lines=[q * (MOUTH + d) for q in (-1, 1) for d in (-0.6, 1.8)])
    b.water(RIVER, 420)
    # a stream comes over the rim and down the steps of the far wall
    rows, uvs, y, run = [], [], 1e9, 0.0
    for k in range(64):
        x = 168 - k * 2.0
        y = min(y, max(ground_v(x + a, z) for a in (-1, 1) for z in (96, 99, 102, 105)) + 0.7)
        w = 4.2 + 1.5 * noise.noise(Vector((k * 0.2, 3, 0)))
        row = [(x, y, 100.5 + e * w) for e in (-1, -0.33, 0.33, 1)]
        run += math.dist(rows[-1][1], row[1]) if rows else 0
        rows.append(row)
        uvs.append([((e + 1) * w, run) for e in (-1, -0.33, 0.33, 1)])
        if y < RIVER + 1:
            break
    b.sheet('DECO_fall__Flow_4c828a_white', rows, uvs)
    trees = ['Art/Drift/PassGenerated/Vegetation/Pine0', 'Art/Drift/PassGenerated/Vegetation/Pine1', 'Art/Drift/PassGenerated/Vegetation/Pine2']

    def soft(x, z):
        y = ground_v(x, z)
        if y < RIVER + 5 or y > 90 or abs(z) < 26 and abs(x) > 74:
            return False
        return abs(ground_v(x + 2, z) - y) + abs(ground_v(x, z + 2) - y) < 2.3
    b.scatter(trees + ['Art/Drift/TeaGenerated/Vegetation/Spruce0', 'Art/Drift/TeaGenerated/Vegetation/Spruce1'], 250, soft, ground_v, 6.0, (9.0, 19.0), 330)
    b.scatter(['Art/Flora/Bush_Wide', 'Art/Flora/Bush_Round'], 65, lambda x, z: soft(x, z) and abs(x) < 190, ground_v, 4.0, (1.6, 3.2), 190)
    # what has come down lies at the foot of the cliffs
    D.boulders(b, 'DECO_scree__' + rock, 150, lambda x, z: ground_v(x, z) < 40 and not (abs(z) < 22 and abs(x) > 90), ground_v, (1.0, 3.6), 260, 50)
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
    d += D.buttress(x, z, 38, 3) * smooth(22, 48, d)
    up = smooth(26, 150, d + n * 0.55)
    y = RIVER - 5 + up * 128 + max(0, d - 140) * 0.24 + n * 0.55 * smooth(20, 90, d)
    # cliffs one over the other, scree and green on the steps between them
    y += (D.ledges(y, RIVER, 21.0, x, z) - y) * smooth(28, 46, d)
    # the line comes out at its own height
    if abs(x) > 78 and abs(z) < 40:
        # a cutting up to the tunnel's front, and the mountain rising behind it
        over = lerp_(15.5 + min(36, max(0, abs(x) - MOUTH)) * 0.5, 24, smooth(18, 38, abs(z))) + n * 0.3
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
    """Trunks between stakes: bark on them, rings in their ends."""
    o = At(b, x, 0, z, yaw)
    N = 12
    for row, n in enumerate((4, 3, 2)):
        for k in range(n):
            c, y, r = (k - (n - 1) / 2) * 0.66, 0.34 + row * 0.56, 0.33 - 0.03 * ((row + k) % 2)
            ring = lambda e, q=1.0: [(c + r * q * (1 + 0.05 * math.sin(3 * i + k)) * math.cos(2 * math.pi * i / N), y + r * q * math.sin(2 * math.pi * i / N), e) for i in range(N)]
            a0, a1 = -2.6 - 0.25 * (k % 2), 2.6 + 0.2 * ((k + row) % 2)
            A, B = ring(a0), ring(a1)
            o.solid('SOLID_goods__Bark_7a5636', [[A[i], A[(i + 1) % N], B[(i + 1) % N], B[i]] for i in range(N)], (c, y, 0))
            for e, far in ((a0, 0), (a1, 0)):
                o.solid('SOLID_goods__Grain_cfa56c', [ring(e, 0.99)], (c, y, far))
                s_ = math.copysign(0.012, e)
                for q, tone in ((0.72, 'Grain_b98a52'), (0.62, 'Grain_cfa56c'), (0.34, 'Grain_b98a52'), (0.25, 'Grain_cfa56c')):
                    s_ += math.copysign(0.006, e)
                    o.solid('DECO_goods__' + tone, [ring(e + s_, q)], (c, y, 0))
    for e in (-1.7, 1.7):
        box(o, 'DECO_goods__' + DARK, 0, 0, e, 3.0, 0.1, 0.24, bottom=True)
        for q in (-1, 1):
            box(o, 'DECO_goods__' + DARK, q * 1.44, 0, e, 0.18, 1.5, 0.24)


def gantry(b):
    """The signals over the line: two braced legs on their footings, a trussed bridge with a walkway, hooded heads that look both ways."""
    red = 'Metal_a8442e'
    for q in (-1, 1):
        for x in (-1.1, 1.1):
            b.box('SOLID_gantry__' + red, x, -0.1, q * 7.6, 0.55, 8.2, 0.55)
            b.box('DECO_gantry__' + DARK, x, 0.7, q * 7.6, 0.86, 0.1, 0.86, bottom=True)
        for y in (1.6, 3.8, 6.0):
            b.box('DECO_gantry__' + red, 0, y, q * 7.6, 2.2, 0.3, 0.3, bottom=True)
        for y in (1.75, 3.95):
            beam(b, 'DECO_gantry__' + red, (-1.0, y, q * 7.6), (1.0, y + 2.1, q * 7.6), 0.18)
            beam(b, 'DECO_gantry__' + red, (1.0, y, q * 7.6), (-1.0, y + 2.1, q * 7.6), 0.18)
        b.box('SOLID_gantry__Concrete_9c9a92', 0, -0.1, q * 7.6, 3.4, 0.8, 1.5)
        for k in range(6):
            b.box('DECO_gantry__' + (YELLOW if k % 2 else BLACK), -1.42 + k * 0.567, 0.18, q * 7.6, 0.567, 0.34, 1.54, bottom=True)
        D.ladder(At(b, 1.55, 0, q * 7.6, 90), 'DECO_gantry__' + STEEL, 0, 0, 0.7, 10.9, 1)
    for x in (-1.1, 1.1):
        for y in (7.8, 9.6):
            b.box('DECO_gantry__' + red, x, y, 0, 0.36, 0.36, 16, bottom=True)
        for k in range(8):
            z = -7.6 + k * 1.9
            beam(b, 'DECO_gantry__' + red, (x, 8, z), (x, 9.7, z + 0.95), 0.2)
            beam(b, 'DECO_gantry__' + red, (x, 9.7, z + 0.95), (x, 8, z + 1.9), 0.2)
            b.box('DECO_gantry__' + red, x * 1.17, 7.75, z, 0.08, 0.5, 0.7, bottom=True)
        D.pipe(b, 'DECO_gantry__' + YELLOW, [(x * 1.15, 11.1, -7.9), (x * 1.15, 11.1, 7.9)], 0.06, 8)
        D.pipe(b, 'DECO_gantry__' + YELLOW, [(x * 1.15, 10.6, -7.9), (x * 1.15, 10.6, 7.9)], 0.045, 6)
        for k in range(8):
            D.pipe(b, 'DECO_gantry__' + YELLOW, [(x * 1.15, 9.95, -7.8 + k * 2.23), (x * 1.15, 11.1, -7.8 + k * 2.23)], 0.05, 6)
    b.box('DECO_gantry__Plate_6d767b', 0, 9.95, 0, 2.7, 0.1, 16, bottom=True)
    for q in (-1, 1):
        for z in (-2.6, 2.6):
            D.signal(b, q * 1.5, 5.75, z, q, 'DECO_alarm__Glow_ff2a18_hot')
            b.box('DECO_gantry__' + STEEL, q * 1.4, 7.7, z, 0.2, 0.5, 0.2)


def yard_crane(b):
    """The travelling crane over the south yard: box girders with their flanges and ribs, wheels under the legs, a trolley with drum, block and hook."""
    yel, pale = 'Metal_dda32a', 'Metal_c08a20'
    for x in (-4.4, 11.4):
        for z in (-25, -13):
            b.box('SOLID_crane__' + yel, x, 0, z, 0.8, 8.6, 0.8)
            D.hazard(b, 'DECO_crane', x, 0.95, z, 0.84, 0.84, 1.2)
            b.box('DECO_crane__' + yel, x, 7.1, z, 1.15, 0.5, 1.15, taper=-0.1, bottom=True)
            for e in (-0.75, 0.75):
                D.disc(b, 'DECO_crane__' + DARK, x, 0.32, z + e, 0.34, 0.5, 'x')
                b.box('DECO_crane__' + yel, x, 0.3, z + e, 0.9, 0.5, 0.6, bottom=True)
        for y, h in ((0.45, 0.55), (7.7, 0.9)):
            b.box('DECO_crane__' + yel, x, y, -19, 0.6, h, 13.4, bottom=True)
            for up in (y, y + h - 0.08):
                b.box('DECO_crane__' + yel, x, up, -19, 0.86, 0.1, 13.5, bottom=True)
        for k in range(9):
            for q in (-1, 1):
                b.box('DECO_crane__' + pale, x + q * 0.34, 7.75, -24.2 + k * 1.3, 0.08, 0.8, 0.1, bottom=True)
        for z, q in ((-25, 1), (-13, -1)):
            beam(b, 'DECO_crane__' + yel, (x, 5.9, z + q * 0.3), (x, 7.8, z + q * 2.3), 0.3)
    # the bridge: two girders with the trolley on rails between them
    for z in (-19.7, -18.3):
        b.box('DECO_crane__' + yel, 3.5, 8.65, z, 18.5, 1.15, 0.42, bottom=True)
        for up in (8.6, 9.75):
            b.box('DECO_crane__' + yel, 3.5, up, z, 18.6, 0.12, 0.66, bottom=True)
        for k in range(14):
            b.box('DECO_crane__' + pale, -5.0 + k * 1.3, 8.75, z + math.copysign(0.24, z + 19), 0.1, 1.0, 0.1, bottom=True)
        b.box('DECO_crane__' + DARK, 3.5, 9.86, z, 18.2, 0.1, 0.12, bottom=True)
    for x in (-5.55, 12.55):
        b.box('DECO_crane__' + yel, x, 8.6, -19, 0.4, 1.3, 2.3, bottom=True)
    D.pipe(b, 'DECO_crane__' + BLACK, [(-5, 8.55, -20.3), (12, 8.55, -20.3)], 0.07, 6)
    b.box('DECO_crane__' + DARK, 3.0, 9.96, -19, 2.4, 0.35, 2.2, bottom=True)
    b.box('DECO_crane__Metal_4d6f86', 3.7, 10.3, -19, 0.9, 0.8, 1.5)
    D.disc(b, 'DECO_crane__' + STEEL, 2.5, 10.6, -19, 0.42, 1.5)
    for q in (-0.28, 0.28):
        b.box('DECO_crane__' + BLACK, 2.7, 5.5, -19 + q, 0.07, 4.9, 0.07)
    D.disc(b, 'DECO_crane__' + YELLOW, 2.7, 5.35, -19, 0.42, 0.62)
    b.box('DECO_crane__' + RED, 2.7, 4.75, -19, 0.5, 0.5, 0.66, bottom=True)
    hook = [(2.7, 4.8, -19), (2.7, 4.35, -19), (3.05, 4.0, -19), (2.95, 3.6, -19), (2.6, 3.5, -19), (2.35, 3.75, -19)]
    D.pipe(b, 'DECO_crane__' + DARK, hook, 0.11, 8, 0.2)
    # the driver's cab under one end of the bridge, its ladder up the leg
    b.box('DECO_crane__' + WHITE, 9.6, 6.1, -17.4, 1.9, 0.9, 1.9, bottom=True)
    b.box('DECO_crane__Glass_23323c', 9.6, 7.0, -17.4, 1.8, 1.2, 1.8)
    b.box('DECO_crane__' + WHITE, 9.6, 8.2, -17.4, 2.1, 0.3, 2.1, bottom=True)
    D.ladder(At(b, 11.4, 0, -12.55, 0), 'DECO_crane__' + STEEL, 0, 0, 2.3, 8.9, 1)
    for x in (-3, 10):
        b.box('DECO_lit__Glow_fff0c8_hot', x, 8.45, -19, 0.9, 0.16, 0.5, bottom=True)


def signal_box(b):
    """Out on brackets behind the north rail: the cabin the yard is run from. Nothing a car on the yard can reach."""
    wood, trim, roof = 'Wood_8f5236', 'Paint_e6dfcc', 'Roof_4f5d68'
    x0, z0 = -2.5, 31.4
    b.box('SOLID_cabin__Plate_6d767b', x0, -0.5, z0, 11.4, 0.45, 6.4, bottom=True)
    for x in (-7.4, -2.5, 2.4):
        beam(b, 'DECO_cabin__Metal_a8442e', (x, -0.6, 34.2), (x, -5.5, 28.2), 0.42)
        b.box('DECO_cabin__Metal_a8442e', x, -0.95, 31, 0.4, 0.45, 6.4, bottom=True)
    b.box('SOLID_cabin__Brick_9a5a44', x0, -0.1, z0 + 0.2, 7.0, 2.1, 4.2)
    b.box('DECO_cabin__' + trim, x0, 1.95, z0 + 0.2, 7.3, 0.2, 4.5, bottom=True)
    b.box('SOLID_cabin__' + wood, x0, 2.1, z0 + 0.2, 6.9, 0.9, 4.1)
    b.box('DECO_cabin__Glass_2b3d48', x0, 3.0, z0 + 0.2, 6.7, 1.35, 3.9)
    for q in (-1, 1):
        for k in range(7):
            b.box('DECO_cabin__' + trim, x0 - 3.36 + k * 1.12, 2.95, z0 + 0.2 + q * 1.99, 0.18, 1.45, 0.16)
        for k in range(4):
            b.box('DECO_cabin__' + trim, x0 + q * 3.38, 2.95, z0 - 1.7 + k * 1.27, 0.16, 1.45, 0.18)
    b.box('DECO_cabin__' + trim, x0, 4.35, z0 + 0.2, 7.2, 0.28, 4.4, bottom=True)
    b.gable('DECO_cabin__' + roof, x0, 4.6, z0 + 0.2, 4.4, 1.5, 7.2, 90, 0.55)
    for q in (-1, 1):
        g = [(x0 + q * 3.45, 4.6, z0 - 1.95), (x0 + q * 3.45, 4.6, z0 + 2.35), (x0 + q * 3.45, 6.0, z0 + 0.2)]
        b.solid('DECO_cabin__' + wood, [g], (x0, 5, z0))
    b.box('DECO_cabin__Brick_9a5a44', x0 - 2.3, 5.2, z0 + 1.1, 0.7, 1.9, 0.7)
    b.box('DECO_cabin__' + trim, x0 - 2.3, 7.05, z0 + 1.1, 0.9, 0.2, 0.9, bottom=True)
    b.box('DECO_cabin__Paint_2f5d54', x0 + 2.4, 0, z0 - 1.95, 1.0, 2.0, 0.12)
    D.bulkhead(b, 'DECO_cabin', x0 + 1.3, 1.35, z0 - 2.0, dz=-1)
    b.box('DECO_lit__Glow_ffe2b0_hot', x0, 4.05, z0 + 0.2, 5.4, 0.16, 2.4, bottom=True)
    D.rail(b, [(-8.0, 34.4), (3.0, 34.4)], -0.05, name='cabinrail', solid=False)
    # a semaphore beside it: the arm is a shape, not a word
    b.cylinder('DECO_cabin__' + STEEL, 2.3, 0, 33.2, 0.14, 9.0, 10, 0.1)
    b.box('DECO_cabin__' + RED, 1.4, 7.9, 33.0, 1.9, 0.42, 0.1, bottom=True)
    b.box('DECO_cabin__' + WHITE, 0.95, 7.9, 32.97, 0.26, 0.43, 0.1, bottom=True)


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
    con, cap = 'Concrete_a9a59a_runs', 'Concrete_bdb9ad'
    blue = D.worn('Paint_2f86ad', '8f9691')
    b.looks += [('Mesh', 'Art/TrackKit/Materials/M_Kit_Fence')]
    patches = [(rect(x - 7.3, -21, x + 7.3, 20.1), chute) for x in map(lane_x, BAYS)]
    b.floors(lambda f: ('Concrete', crest), band=0.75, edge=D.worn(YELLOW, '96948a'), skirt=con, below=-14, patches=patches)
    # the lip: a cast nosing with a steel edge, drip grooves under it
    D.coping(b, cap, 0.7, 0.3)
    for x in map(lane_x, BAYS):
        # its bay: what the water takes when the gate goes up
        for q in (-1, 1):
            strip(b, blue, (x + q * 7.0, -19), (x + q * 7.0, 16.6), 0.3)
            # a low steel strip beside it, let into the floor
            strip(b, 'Plate_7d868a', (x + q * 7.45, -19), (x + q * 7.45, 16.6), 0.22, 0.02)
        for k in range(4):
            z = 11 - k * 7.2
            for q in (-1, 1):
                strip(b, blue, (x + q * 2.6, z + 1.8), (x, z), 0.5, 0.03)
        strip(b, 'Plate_6d767b', (x - 7.0, 17.2), (x + 7.0, 17.2), 0.9, 0.024)
        for k in range(7):
            b.box('DECO_lines__Metal_4a5258', x - 6 + k * 2, 0.026, 17.2, 0.16, 0.014, 0.16)
        # slots that drain the sill
        for k in range(5):
            D.spot(b, 'drain', x - 5.6 + k * 2.8, 15.6, 1.5, 0.55, 0, 0.9)
    for z in (-7.5, 6):
        strip(b, 'Concrete_6e6c64', (-43, z), (43, z), 0.1, 0.018)
    for x in (-38.6, -20.35, 0, 20.35, 38.6):
        strip(b, 'Concrete_6e6c64', (x, -7.5), (x, 12.5), 0.09, 0.018)
    D.marks(b, ((-36, 4), (34, 8), (0, -4)), ((-8, -16), (24, 10), (4, 6)), ((-28, -16), (-6, 8), (-26, 4)), ((36, -14), (8, 2), (30, 6)), ((-40, -6), (-14, 12), (-20, -10)))
    D.litter(b, 9, kinds=('tar', 'oil'), clear=[(lane_x(x), 15, 6) for x in BAYS])
    # piers, gates and the hoists over them
    red, yel, pale = 'Metal_b04a30', 'Metal_dda32a', 'Metal_c08a20'
    piers = (-43.2, -20.35, 0, 20.35, 43.2)
    for n, x in enumerate(piers):
        w = 3.6 if abs(x) < 40 else 2.2
        b.box('SOLID_piers__' + con, x, -0.3, 17.4, w, 11.2, 9.0)
        nose = [(x - w / 2, 12.9), (x + w / 2, 12.9), (x, 11.2)]
        b.solid('SOLID_piers__' + con, [[(p[0], -0.1, p[1]), (q[0], -0.1, q[1]), (q[0], 7, q[1]), (p[0], 7, p[1])] for p, q in zip(nose, nose[1:] + nose[:1])] + [[(p[0], 7, p[1]) for p in nose]], (x, 3, 12.4))
        out = [(x - w / 2 - 0.12, 12.95), (x + w / 2 + 0.12, 12.95), (x, 11.0)]
        b.solid('DECO_piers__' + cap, [[(p[0], 7, p[1]) for p in out], [(p[0], 7.35, p[1]) for p in out]] + [[(p[0], 7, p[1]), (q[0], 7, q[1]), (q[0], 7.35, q[1]), (p[0], 7.35, p[1])] for p, q in zip(out, out[1:] + out[:1])], (x, 7.2, 12.4))
        b.box('DECO_piers__' + cap, x, 10.15, 17.4, w + 0.5, 0.75, 9.4, bottom=True)
        b.box('DECO_piers__' + cap, x, 9.9, 17.4, w + 0.22, 0.25, 9.15, bottom=True)
        for k in range(4):
            b.box('DECO_piers__' + (YELLOW if k % 2 == 0 else BLACK), x, 0.02 + k * 0.4, 14.9, w + 0.06, 0.4, 4.1, bottom=True)
        for q in (-1, 1):
            if abs(x + q) > 43.5:
                continue
            side = x + q * (w / 2 + 0.03)
            # a sunk panel in its cheek, the gate's guides, a staff that shows how high the water stood
            b.box('DECO_piers__Concrete_8f8b80', side, 2.2, 14.2, 0.05, 6.4, 1.7)
            for z in (GATE_Z - 0.85, GATE_Z - 2.2):
                b.box('DECO_piers__' + DARK, side, 0, z, 0.2, 10, 0.24)
            for k in range(8):
                b.box('DECO_piers__' + ('Paint_2f6fa8' if k % 2 else WHITE), side, 1.75 + k * 0.5, 13.05, 0.08, 0.5, 0.36, bottom=True)
            D.bulkhead(b, 'DECO_piers', side + q * 0.08, 8.0, 14.0, dx=q, dz=0)
        # the frame that carries the hoists
        b.box('DECO_hoist__' + yel, x, 10.9, 17.4, 1.2, 3.2, 1.2)
        for q in (-1, 1):
            if abs(x + q) < 43.3:
                beam(b, 'DECO_hoist__' + yel, (x, 12.3, 17.4), (x + q * 1.9, 13.8, 17.4), 0.4)
    D.ladder(At(b, 43.2, 0, 12.75, 180), 'DECO_hoist__' + STEEL, 0, 0, 7.4, 12.4, 1)
    b.box('DECO_hoist__Concrete_b7b3a7', 0, 10.9, 17.4, 90, 0.8, 5.6, bottom=True)
    for z in (14.75, 20.05):
        b.box('DECO_hoist__' + yel, 0, 10.55, z, 90, 0.95, 0.3, bottom=True)
        for k in range(30):
            b.box('DECO_hoist__' + pale, -43.5 + k * 3, 10.65, z + math.copysign(0.19, z - 17.4), 0.14, 0.75, 0.1, bottom=True)
    for z in (15.4, 19.4):
        b.box('DECO_hoist__' + yel, 0, 13.6, z, 88, 0.7, 0.5, bottom=True)
        for up in (13.55, 14.24):
            b.box('DECO_hoist__' + yel, 0, up, z, 88.2, 0.1, 0.74, bottom=True)
    for k in range(23):
        b.box('DECO_hoist__' + yel, -42.9 + k * 3.9, 13.75, 17.4, 0.3, 0.35, 4.0, bottom=True)
    D.rail(b, [(-44, 14.9), (44, 14.9)], 11.7, name='bridgerail')
    for i, x in enumerate(BAYS):
        b.box('DECO_hoist__Metal_4d6f86', x, 11.7, 17.6, 5.2, 2.8, 3.2)
        b.box('DECO_hoist__Metal_c9cbc4', x, 14.5, 17.6, 5.6, 0.3, 3.6, bottom=True)
        b.box('DECO_hoist__Metal_c9cbc4', x, 14.8, 17.6, 1.6, 0.4, 1.6, taper=0.2, bottom=True)
        for k in range(5):
            b.box('DECO_hoist__Metal_3d586b', x - 1.1 + k * 0.1, 12.3 + k * 0.32, 15.97, 1.9, 0.14, 0.12, bottom=True)
        b.box('DECO_hoist__' + WHITE, x + 1.6, 11.75, 15.95, 1.0, 2.0, 0.1, bottom=True)
        # drums either side of the house, their motors, and the ropes down to the gate
        for q in (-1, 1):
            D.disc(b, 'DECO_hoist__' + STEEL, x + q * 5, 12.9, 17.6, 0.72, 1.5, 'x')
            for e in (-0.85, 0.85):
                D.disc(b, 'DECO_hoist__' + yel, x + q * 5 + e, 12.9, 17.6, 0.98, 0.14, 'x')
                b.box('DECO_hoist__' + DARK, x + q * 5 + e, 11.7, 17.6, 0.3, 1.2, 1.1, taper=0.3)
            D.pipe(b, 'DECO_hoist__' + STEEL, [(x + q * 2.6, 12.9, 17.6), (x + q * 4.2, 12.9, 17.6)], 0.15, 8)
        D.signal(At(b, x, 0, 14.6, 90), 0, 9.15, 0, 1, 'DECO_alarm__Glow_ff3a20_hot', 'DECO_hoist', 1, 0.36)
        G = f'GATE_{i}_'
        b.box(G + 'skin__' + red, x, 0.02, GATE_Z - 1.4, 16.6, 5.0, 0.4, bottom=True)
        for y in (0.4, 1.9, 3.4, 4.6):
            b.box(G + 'ribs__' + red, x, y, GATE_Z - 1.8, 16.6, 0.34, 0.5, bottom=True)
        for k in range(7):
            b.box(G + 'ribs__' + red, x - 7.8 + k * 2.6, 0.05, GATE_Z - 1.75, 0.3, 4.9, 0.4)
        for q in (-1, 1):
            for e in (-0.22, 0.22):
                b.box(G + 'rods__' + STEEL, x + q * 5 + e, 5, GATE_Z - 1.4, 0.14, 6.2, 0.14)
            b.box(G + 'ribs__' + red, x + q * 5, 4.9, GATE_Z - 1.45, 0.9, 0.55, 0.36, taper=0.25)
            D.disc(b, G + 'rods__' + STEEL, x + q * 5, 5.35, GATE_Z - 1.45, 0.22, 0.5)
            b.box(G + 'ribs__' + red, x + q * 8.1, 0.05, GATE_Z - 1.85, 0.5, 4.95, 0.5)
            for y in (0.9, 2.65, 4.2):
                # the wheels it runs up its guides on
                D.disc(b, G + 'rods__' + STEEL, x + q * 7.75, y, GATE_Z - 2.05, 0.3, 0.2)
                D.disc(b, G + 'rods__' + DARK, x + q * 7.75, y, GATE_Z - 2.16, 0.12, 0.12)
        b.box(G + 'rods__' + BLACK, x, 0.0, GATE_Z - 1.62, 16.4, 0.18, 0.16, bottom=True)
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
    rock = 'Strata_a8937f_cap76903f'
    b.land(ground_d, rock, 440, 4.6, paint=lambda x, z, y, up: 'Gravel_b7a78c' if y < FOOT + 6 else None, fine=170)
    pines = ['Art/Drift/PassGenerated/Vegetation/Pine0', 'Art/Drift/PassGenerated/Vegetation/Pine1']

    def soft(x, z):
        y = ground_d(x, z)
        return (y > LAKE + 3 or z < -40 and y > FOOT + 5) and not (abs(z) < 34 and y < 12) and abs(ground_d(x + 2, z) - y) + abs(ground_d(x, z + 2) - y) < 1.9
    b.scatter(pines + ['Art/Drift/TeaGenerated/Vegetation/Spruce0'], 170, soft, ground_d, 6.5, (8.0, 16.0), 330)
    b.scatter(['Art/Flora/Bush_Wide', 'Art/Flora/Bush_Round'], 50, soft, ground_d, 4, (1.6, 3.4), 210)
    D.boulders(b, 'DECO_scree__' + rock, 130, lambda x, z: z < -60 and FOOT + 3 < ground_d(x, z) < 20 or z > 40 and LAKE - 1 < ground_d(x, z) < LAKE + 16, ground_d, (1.2, 4.0), 260, 50)
    intake(b, con, cap)
    # the power house at the foot
    for x in (-46, 46):
        z = face_z(FOOT) - 16
        b.box('DECO_house__Concrete_b7b3a7', x, FOOT, z, 34, 15, 20)
        b.box('DECO_house__Concrete_8f8b80', x, FOOT, z, 34.8, 2.4, 20.8, bottom=True)
        b.box('DECO_house__Metal_4d6f86', x, FOOT + 15, z, 36, 1.2, 22, bottom=True)
        for k in range(6):
            b.box('DECO_house__Concrete_b7b3a7', x - 16 + k * 6.4, FOOT + 2, z - 10.2, 1.0, 13, 0.7, bottom=True)
        for k in range(5):
            b.box('DECO_house__Glass_2a3a45', x - 12.8 + k * 6.4, FOOT + 5, z - 10.1, 4.2, 7, 0.3, bottom=True)
            for up in (7.2, 9.6):
                b.box('DECO_house__Concrete_b7b3a7', x - 12.8 + k * 6.4, FOOT + up, z - 10.3, 4.2, 0.3, 0.2, bottom=True)
            b.box('DECO_house__Metal_c9cbc4', x - 12.8 + k * 6.4, FOOT + 16.2, z, 2.6, 1.5, 4.5, taper=0.3)
        # the penstock down to it, and its switch yard
        q = math.copysign(1, x)
        for e in (-6, 6):
            D.pipe(b, 'DECO_house__Metal_5d7f92', [(x + e, y, face_z(y) - 1.9) for y in (-34, -60, -84, int(FOOT) + 8)], 1.9, 14, flanges=9.0)
        for k in range(3):
            cx = x + q * (24 + k * 7)
            b.box('DECO_house__Metal_7d8a86', cx, FOOT + 3, z - 2, 4.2, 4.4, 5.4)
            for e in (-1.2, 0, 1.2):
                b.cylinder('DECO_house__Paint_7a3b2a', cx + e, FOOT + 7.4, z - 2, 0.32, 2.2, 8, 0.16)


def intake(b, con, cap):
    """The tower in the lake the turbines drink from, a footbridge to it, and the floats that keep boats off the gates."""
    x, z, top = -66.0, 62.0, LAKE + 13.0
    b.lathe('DECO_intake__' + con, x, 0, z, [(5.4, LAKE - 8), (5.0, top - 2), (5.9, top - 1.2), (5.9, top), (0, top)], 20)
    for k in range(8):
        a = math.pi * k / 4 + 0.39
        o = At(b, x + 5.05 * math.cos(a), 0, z + 5.05 * math.sin(a), 90 - math.degrees(a))
        box(o, 'DECO_intake__' + DARK, 0, LAKE + 2, 0, 1.5, 4.6, 0.3)
        box(o, 'DECO_intake__' + cap, 0, LAKE + 6.6, 0.05, 2.1, 0.5, 0.5, bottom=True)
    b.lathe('DECO_intake__Plaster_d8d2c0', x, 0, z, [(4.1, top), (4.1, top + 3.6)], 8)
    b.lathe('DECO_intake__Roof_a4553c', x, 0, z, [(5.2, top + 3.4), (5.2, top + 3.75), (0.5, top + 6.6), (0, top + 6.7)], 8)
    b.cylinder('DECO_intake__' + STEEL, x, top + 6.5, z, 0.14, 3.4, 8)
    b.box('DECO_lit__Glow_ff3a20_hot', x, top + 9.8, z, 0.5, 0.5, 0.5, bottom=True)
    for k in range(8):
        a = math.pi * k / 4 + 0.39
        o = At(b, x + 3.8 * math.cos(a), 0, z + 3.8 * math.sin(a), 90 - math.degrees(a))
        box(o, 'DECO_intake__Glass_2b3d48', 0, top + 1.1, 0.05, 1.5, 1.5, 0.3)
    D.rail(b, [(x + 5.5 * math.cos(2 * math.pi * k / 12), z + 5.5 * math.sin(2 * math.pi * k / 12)) for k in range(13)], top, name='intakerail', infill='', solid=False)
    b.box('DECO_intake__Metal_a8442e', x, top - 2.6, (z - 5.2 + 22) / 2, 2.2, 0.5, z - 27, bottom=True)
    b.box('DECO_intake__' + con, x, LAKE - 8, 40, 1.8, top - 2.6 - LAKE + 8, 1.8)
    for q in (-1, 1):
        for k in range(9):
            e0, e1 = 22.5 + k * 3.8, 26.3 + k * 3.8
            b.box('DECO_intake__Metal_a8442e', x + q * 1.05, top - 2.2, e0, 0.16, 1.6, 0.16)
            if e1 < z - 4.6:
                beam(b, 'DECO_intake__Metal_a8442e', (x + q * 1.05, top - 2.1, e0), (x + q * 1.05, top - 0.7, e1), 0.12)
        b.box('DECO_intake__Metal_a8442e', x + q * 1.05, top - 0.75, (z - 5.2 + 22) / 2, 0.16, 0.16, z - 27, bottom=True)
    for k in range(30):
        b.lathe('DECO_floats__Paint_e0682c', -46 + k * 3.2, 0, 46 + 9 * math.sin(math.pi * k / 29), [(0, LAKE - 0.4), (0.7, LAKE - 0.25), (0.75, LAKE + 0.2), (0.4, LAKE + 0.55), (0, LAKE + 0.6)], 8)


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
    rib = D.buttress(x, z, 42, 9)
    d += (rib * (1 - near) + (rib * 0.8 + 2) * near) * smooth(44, 70, d)
    wall = smooth(48, 150, d + n * 0.5 * (1 - 0.8 * near)) * (1 - near) + smooth(52, 118, d) * near
    y = FOOT - 6 + wall * (178 + n)
    return y + (D.ledges(y, FOOT, 23.0, x, z) - y) * smooth(FOOT + 4, FOOT + 25, y)


def dam_body(b, con):
    ys = [-14] + list(range(-22, int(FOOT), -10)) + [FOOT - 4]
    ends = 112
    for y0, y1 in zip(ys, ys[1:]):
        for x0, x1 in ((-ends, -44), (-44, 44), (44, ends)):
            b.solid('DECO_body__' + con, [[(x0, y0, face_z(y0)), (x1, y0, face_z(y0)), (x1, y1, face_z(y1)), (x0, y1, face_z(y1))]], (0, y0, 60))
        # lifts of concrete show as lines
        b.solid('DECO_joints__Concrete_7f7c72', [[(-ends, y1 + 0.25, face_z(y1 + 0.25) - 0.06), (ends, y1 + 0.25, face_z(y1 + 0.25) - 0.06), (ends, y1, face_z(y1) - 0.06), (-ends, y1, face_z(y1) - 0.06)]], (0, y1, 60))
    # ribs down the face, the galleries' windows and a balcony along the upper one
    for k in range(14):
        x = -104 + k * 16
        for y0, y1 in zip(ys[:-1], ys[1:]):
            A, B = [(x - 0.8, y0, face_z(y0)), (x + 0.8, y0, face_z(y0)), (x + 0.8, y1, face_z(y1)), (x - 0.8, y1, face_z(y1))], []
            B = [(p[0], p[1], p[2] - 1.0) for p in A]
            b.solid('DECO_ribs__' + con, [B] + [[A[i], A[(i + 1) % 4], B[(i + 1) % 4], B[i]] for i in (1, 3)], (x, (y0 + y1) / 2, (A[0][2] + A[2][2]) / 2 + 3))
    for y, every in ((-26.0, 8), (-58.0, 16)):
        for k in range(int(208 / every)):
            x = -100 + k * every
            b.box('DECO_ribs__' + DARK, x, y, face_z(y) - 0.1, 2.2, 2.6, 1.3)
            b.box('DECO_ribs__Concrete_bdb9ad', x, y + 2.6, face_z(y) - 0.5, 3.0, 0.4, 1.4, bottom=True)
            b.box('DECO_ribs__Concrete_bdb9ad', x, y - 0.4, face_z(y) - 0.7, 3.0, 0.4, 1.8, bottom=True)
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
        dashes(b, WHITE, (q * 47, 1), (q * 109, 1), 0.3, 3.0, 2.6, -13.95)
        for z in (-12.2, 14.4):
            strip(b, WHITE, (q * 46, z), (q * 110, z), 0.24, -13.95)
        b.box('DECO_body__Concrete_b7b3a7', (lo + hi) / 2, -14, 15.9, ends - 44, 0.22, 2.2, bottom=True)
        b.box('DECO_body__Concrete_b7b3a7', (lo + hi) / 2, -14, -14.2, ends - 44, 0.22, 2.0, bottom=True)
        for k in range(9):
            # pilasters along the parapet
            b.box('DECO_body__Concrete_bdb9ad', q * (47 + k * 7.6), -14, face_z(-14) + 0.6, 1.1, 1.7, 1.0)
        b.box('DECO_body__Concrete_bdb9ad', (lo + hi) / 2, -12.72, face_z(-14) + 0.6, ends - 44, 0.16, 0.86, bottom=True)
        for k in range(4):
            x = q * (54 + k * 15)
            b.cylinder('DECO_traffic__' + DARK, x, -14, -13.9, 0.2, 7.4, 10, 0.13)
            D.pipe(b, 'DECO_traffic__' + DARK, [(x, -6.7, -13.9), (x, -6.2, -13.9), (x, -6.1, -11.6)], 0.11, 8, 0.5)
            b.box('DECO_traffic__' + DARK, x, -6.3, -11.2, 0.5, 0.2, 1.3, bottom=True)
            b.box('DECO_lit__Glow_fff0c8_hot', x, -6.38, -11.2, 0.38, 0.1, 1.1, bottom=True)
        for k, col in enumerate(('Paint_dcdcd2', 'Paint_b83a28', 'Paint_3f6f9c', 'Paint_d9a53a')):
            way = k % 2
            D.car(At(b, q * (55 + k * 14.5), -14, 6.4 if way else -5.4, 90 if way else -90), 'DECO_traffic', col)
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
    b.floors(lambda f: ('Concrete', deck), band=0.75, edge=D.worn(YELLOW, '7f8386'), skirt='Metal_5a646b_runs', below=-3.2, patches=patches)
    b.looks += [('Mesh', 'Art/TrackKit/Materials/M_Kit_Fence')]
    D.coping(b, 'Metal_78838a', 0.5, 0.22, bolts='Metal_5d676d', every=2.6)
    white, yellow = D.worn(WHITE, '83878a'), D.worn(YELLOW, '7f8386')
    for i, (x, z, yaw) in enumerate(GRATES):
        # bars of the grating, edge on, and the angle iron they lie in
        for q in (-1, 1):
            b.box('DECO_grates__Metal_7b858b', x, 0.0, z + q * 4.02, 10.6, 0.05, 0.16, bottom=True)
            b.box('DECO_grates__Metal_7b858b', x + q * 5.22, 0.0, z, 0.16, 0.05, 8.1, bottom=True)
            for e in (-4.6, -1.5, 1.5, 4.6):
                b.box('DECO_grates__' + DARK, x + e, 0.05, z + q * 4.02, 0.14, 0.02, 0.14, bottom=True)
        # what the fire has left round it
        for k in range(3):
            D.spot(b, 'oil', x + (k - 1) * 3.4, z + b.random.uniform(-1, 1), 5.6, 7.4, 0, 0.55, 0.05)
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
    D.ring(b, 13.2, 0.4, white)
    D.ring(b, 12.5, 0.14, D.worn(RED, '83878a'), 1.2, 1.0)
    for q in (-1, 1):
        dashes(b, WHITE, (q * 14, 0), (q * 9.6, 0), 0.3) if False else None
        strip(b, yellow, (q * 20, -8.5), (q * 20, 8.5), 0.3)
        hatch(b, *sorted((q * 18.2, q * 19.6))[:1], -6.2, sorted((q * 18.2, q * 19.6))[1], 6.2)
    D.marks(b, ((-28, 2), (10, 14), (-12, 10)), ((28, -4), (-8, -14), (12, -10)), ((26, 14), (24, -12), (30, 0)), ((-12, -24), (-28, -6), (-26, -18)))
    D.litter(b, 8, clear=[(x, z, 8) for x, z, _ in GRATES] + [(0, 0, 12)])
    for x, z in ((-10, 13), (10, -13), (-26, 11), (26, -10.4), (9.6, 27), (-9.6, -27)):
        D.spot(b, 'drain', x, z, 1.4, 0.8, 0, 0.9)
    for x, z in ((-13.6, -11), (13.8, 11.4)):
        D.spot(b, 'cover', x, z, 1.2, 1.2, 0, 0.85)
    # the flame openings either side of the mount go straight down to the sea
    for q in (-1, 1):
        x0, x1 = sorted((q * 10.5, q * 18))
        for a, c in (((x0, -6), (x1, -6)), ((x1, -6), (x1, 6)), ((x1, 6), (x0, 6)), ((x0, 6), (x0, -6))):
            b.solid('DECO_duct__Metal_3a4146', [[(a[0], -3, a[1]), (c[0], -3, c[1]), (c[0], -14, c[1]), (a[0], -14, a[1])]], ((x0 + x1) / 2 + (a[0] + c[0] - x0 - x1), -8, a[1] + c[1]))
            b.solid('DECO_duct__Metal_3a4146', [[(a[0], -3, a[1]), (c[0], -3, c[1]), (c[0], -14, c[1]), (a[0], -14, a[1])]], ((x0 + x1) / 2, -8, 0))
        # ribs down the duct and the glow of a lamp in it
        for k in range(5):
            for e in (x0 + 0.12, x1 - 0.12):
                b.box('DECO_duct__Metal_56616a', e, -13.5, -5 + k * 2.5, 0.22, 10.4, 0.3, bottom=True)
        for e in (-5.9, 5.9):
            b.box('DECO_lit__Glow_ffb45a_hot', (x0 + x1) / 2, -4.4, e, 2.0, 0.3, 0.16, bottom=True)
        b.box('DECO_duct__Metal_56616a', (x0 + x1) / 2, -6.5, 0, 7.4, 0.5, 0.6, bottom=True)
    rocket(b)
    # crane, tank farm, cabins: out of the gratings' way
    yel, orange = 'Metal_dda32a', 'Metal_c8552c'
    b.cylinder('SOLID_crane__' + yel, 27.4, 0, 14.2, 1.5, 9, 14)
    pad_crane(b, yel)
    for z in (-3.6, 0, 3.6):
        b.cylinder('SOLID_tanks__Metal_d0d3ce', -29.4, 0.5, z, 1.35, 5.2, 14)
        b.ball('DECO_tanks__Metal_d0d3ce', -29.4, 5.7, z, 1.35, 18, 0.5)
        b.cylinder('DECO_tanks__Metal_3f6f9c', -29.4, 3.2, z, 1.38, 0.5, 18)
        for y in (1.1, 2.4, 4.9):
            b.lathe('DECO_tanks__Metal_aeb4b2', -29.4, y, z, [(1.35, 0), (1.4, 0.03), (1.4, 0.13), (1.35, 0.16)], 18)
        b.box('SOLID_tanks__' + STEEL, -29.4, 0, z, 2.4, 0.5, 2.4)
        # a valve on top with its vent, a gauge and a wheel in front
        D.pipe(b, 'DECO_tanks__Metal_aeb4b2', [(-29.4, 6.2, z), (-29.4, 7.0, z), (-30.6, 7.0, z), (-30.6, 0.4, z)], 0.11, 8)
        D.disc(b, 'DECO_tanks__' + RED, -29.4, 6.75, z, 0.3, 0.07)
        D.disc(b, 'DECO_tanks__' + WHITE, -28.02, 2.1, z + 0.4, 0.2, 0.06, 'x')
        D.pipe(b, 'DECO_tanks__' + orange, [(-28.3, 0.95, z), (-27.7, 0.95, z), (-27.7, 0.95, z * 0.3)], 0.16, 10)
        D.disc(b, 'DECO_tanks__' + RED, -27.48, 0.95, z * 0.86, 0.3, 0.07, 'x')
    for e, t in ((0.95, orange), (0.55, 'Metal_aeb4b2')):
        D.pipe(b, 'DECO_tanks__' + t, [(-27.7, e, -4.6), (-27.7, e, 4.6)], 0.16, 10, flanges=2.2)
    for z in (-4.2, -1.8, 1.8, 4.2):
        b.box('DECO_tanks__' + DARK, -27.7, 0, z, 0.5, 1.2, 0.16)
    D.ladder(At(b, -30.9, 0, 1.8, -90), 'DECO_tanks__' + YELLOW, 0, 0, 0.2, 6.6, 1, cage=False)
    b.box('DECO_tanks__Plate_6d767b', -29.9, 6.2, 0, 1.3, 0.12, 8.6, bottom=True)
    D.rail(b, [(-30.5, -4.3), (-30.5, 4.3)], 6.3, infill='', name='tankrail', solid=False, high=1.0)
    D.container(b, 28.6, -12.6, 25, 'Corrugated_c8552c')
    D.container(b, -27.2, -13.4, -40, 'Corrugated_4d6f86')
    for path in ([(-31.6, -6), (-31.6, 6)], [(31.6, -8), (31.6, 6)], [(-15, 29.6), (-8, 29.6)], [(8, -29.6), (15, -29.6)]):
        D.rail(b, path)
    # lamp towers at the corners
    for x, z, yaw in ((-24.8, 23.6, 135), (24.8, -23.6, -45), (24.8, 23.6, -135), (-24.8, -23.6, 45)):
        D.light_tower(b, x, z, yaw, 13.0)
        b.lamp(x, 13, z, (1.0, 0.93, 0.8), 430, 62, 34, yaw, 95)
    for x, z in ((-31.5, 17.8), (31.5, -17.8), (-19.8, -29.4), (19.8, 29.4), (-31.5, -17.8), (31.5, 17.8), (19.8, -29.4), (-19.8, 29.4)):
        b.cylinder('DECO_gear__' + DARK, x, 0, z, 0.2, 0.16, 10)
        b.cylinder('DECO_alarm2__Glow_ff3a20_hot', x, 0.16, z, 0.14, 0.3, 10, 0.1)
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


def pad_crane(b, yel):
    """The pad's crane: a slewing ring on its pedestal, the house with its cab, a laced jib with its ropes and block."""
    b.lathe('DECO_crane__' + yel, 27.4, 0, 14.2, [(1.5, 0), (2.0, 0), (2.0, 0.3), (1.5, 0.5)], 18)
    b.lathe('DECO_crane__' + DARK, 27.4, 8.3, 14.2, [(1.5, 0), (2.1, 0.25), (2.1, 0.8), (1.6, 0.9)], 18)
    for k in range(4):
        b.cylinder('DECO_crane__' + (BLACK if k % 2 else YELLOW), 27.4, 0.5 + k * 0.45, 14.2, 1.54, 0.45, 18)
    D.ladder(At(b, 27.4 + 1.5, 0, 14.2 + 0.4, 90), 'DECO_crane__' + STEEL, 0, 0, 2.4, 9.2, 1)
    o = At(b, 27.4, 0, 14.2, -48.7)
    box(o, 'DECO_crane__' + yel, 0, 9.1, -0.7, 3.4, 2.7, 5.4, bottom=True)
    box(o, 'DECO_crane__' + DARK, 0, 9.3, -3.6, 3.6, 2.0, 1.0, bottom=True)
    for k in range(6):
        box(o, 'DECO_crane__' + DARK, 1.72, 9.7, -2.6 + k * 0.36, 0.06, 1.5, 0.18, bottom=True)
    box(o, 'DECO_crane__' + WHITE, -2.3, 9.2, 1.2, 1.3, 0.8, 2.2, bottom=True)
    box(o, 'DECO_crane__Glass_23323c', -2.3, 10.0, 1.2, 1.2, 1.3, 2.1)
    box(o, 'DECO_crane__' + WHITE, -2.3, 11.3, 1.2, 1.5, 0.2, 2.4, bottom=True)
    foot, tip = Vector((0, 10.4, 1.9)), Vector((0, 30, 28.4))
    d = tip - foot
    side = lambda t, q, u: tuple(foot + d * t + Vector((q * (0.9 - 0.55 * t), u * (0.75 - 0.4 * t) * 0.8, -u * (0.75 - 0.4 * t) * 0.6)))
    for q in (-1, 1):
        for u in (-1, 1):
            beam(o, 'DECO_crane__' + yel, side(0, q, u), side(1, q, u), 0.26)
    for k in range(11):
        t0, t1 = k / 11, (k + 1) / 11
        for u in (-1, 1):
            beam(o, 'DECO_crane__' + yel, side(t0, -1 if k % 2 else 1, u), side(t1, 1 if k % 2 else -1, u), 0.15)
        for q in (-1, 1):
            beam(o, 'DECO_crane__' + yel, side(t0, q, -1 if k % 2 else 1), side(t1, q, 1 if k % 2 else -1), 0.15)
    # the frame behind and the ropes from it to the tip
    for q in (-1, 1):
        beam(o, 'DECO_crane__' + yel, (q * 1.1, 11.6, 0.4), (q * 0.5, 16.2, -1.8), 0.28)
        beam(o, 'DECO_crane__' + yel, (q * 1.1, 11.6, -2.8), (q * 0.5, 16.2, -1.8), 0.22)
        beam(o, 'DECO_crane__' + BLACK, (q * 0.45, 16.2, -1.8), tuple(tip + Vector((q * 0.3, 0.4, 0))), 0.09)
    D.disc(o, 'DECO_crane__' + STEEL, 0, 16.2, -1.8, 0.4, 1.0, 'x')
    D.disc(o, 'DECO_crane__' + STEEL, 0, 30.1, 28.6, 0.5, 0.6, 'x')
    D.pipe(o, 'DECO_crane__' + BLACK, [(0, 30, 29.0), (0, 20, 29.0)], 0.06, 6)
    D.disc(o, 'DECO_crane__' + YELLOW, 0, 19.6, 29.0, 0.45, 0.6, 'x')
    D.pipe(o, 'DECO_crane__' + DARK, [(0, 19.3, 29), (0, 18.7, 29), (0, 18.3, 29.35), (0, 17.9, 29.1), (0, 18.0, 28.7)], 0.1, 8, 0.2)
    b.box('DECO_alarm2__Glow_ff3a20_hot', *o.p((0, 30.8, 28.4)), 0.4, 0.4, 0.4, bottom=True)


def rocket(b):
    """On its mount, with the tower it is fed from."""
    white, dark, orange, seam = 'Metal_dfe1dc', 'Paint_2b2e31', 'Metal_c8552c', 'Metal_b4b8b4'
    grey, rib = 'Metal_5a646b', 'Metal_6f7a81'
    b.box('SOLID_mount__' + grey, 0, -0.1, 0, 12.4, 2.6, 13.4)
    b.box('DECO_mount__' + rib, 0, 2.4, 0, 12.7, 0.14, 13.7, bottom=True)
    for q in (-1, 1):
        # ribbed sides, a striped curb on top, doors, lamps and the pipes that come up through the deck
        for k in range(8):
            b.box('DECO_mount__' + (YELLOW if k % 2 else BLACK), q * 6.3, 2.0, -5.85 + k * 1.67, 0.16, 0.46, 1.67, bottom=True)
            b.box('DECO_mount__' + (YELLOW if k % 2 else BLACK), -5.4 + k * 1.55, 2.0, q * 6.8, 1.55, 0.46, 0.16, bottom=True)
        for k in range(6):
            b.box('DECO_mount__' + rib, q * 6.27, 0, -6.1 + k * 2.44, 0.18, 1.98, 0.3)
            b.box('DECO_mount__' + rib, -5.6 + k * 2.24, 0, q * 6.77, 0.3, 1.98, 0.18)
        b.box('DECO_mount__' + rib, q * 6.27, 0.0, 0, 0.14, 0.22, 13.4, bottom=True)
        b.box('DECO_mount__' + rib, 0, 0.0, q * 6.77, 12.4, 0.22, 0.14, bottom=True)
        b.box('DECO_mount__Metal_c9cbc4', q * 6.25, 0.1, 1.22, 0.1, 1.8, 1.0)
        b.box('DECO_mount__' + DARK, q * 6.31, 1.0, 1.55, 0.08, 0.3, 0.08, bottom=True)
        D.bulkhead(b, 'DECO_mount', q * 6.3, 1.5, 3.66, dx=q, dz=0)
        D.bulkhead(b, 'DECO_mount', q * 3.36, 1.5, q * 6.8, dz=q)
        for k, tone in enumerate((orange, 'Metal_3f6f9c', 'Metal_c9cbc4')):
            D.pipe(b, 'DECO_mount__' + tone, [(q * (1.9 + k * 0.42), 0.0, -q * 6.95), (q * (1.9 + k * 0.42), 2.75, -q * 6.95), (q * (1.9 + k * 0.42), 2.75, -q * 5.2)], 0.14, 10)
        for e in (-1, 1):
            # hold-down arms: a stepped post, a claw that leans in, its ram
            x, z = q * 3.1, -2.4 + e * 3.1
            b.box('SOLID_mount__' + STEEL, x, 2.4, z, 1.0, 3.2, 1.0, taper=0.2)
            b.box('DECO_mount__' + DARK, x, 2.4, z, 1.5, 0.3, 1.5, bottom=True)
            u = Vector((-q, -e)).normalized()
            beam(b, 'DECO_mount__' + orange, (x, 5.3, z), (x + u.x * 1.7, 6.0, z + u.y * 1.7), 0.5)
            D.pipe(b, 'DECO_mount__Metal_c9cbc4', [(x + u.x * 0.55, 3.4, z + u.y * 0.55), (x + u.x * 1.3, 5.75, z + u.y * 1.3)], 0.13, 8)
    x, z = 0, -2.4
    N = 32
    def ring(y, rad, tone=seam, t=0.16, out=0.035, cx=x):
        b.lathe('DECO_rocket__' + tone, cx, y, z, [(rad - 0.02, 0), (rad + out, 0.02), (rad + out, t - 0.02), (rad - 0.02, t)], N)
    b.lathe('DECO_rocket__' + white, x, 0, z, [(2.2, 5.0), (2.42, 5.25), (2.5, 6), (2.5, 34)], N)
    b.lathe('DECO_rocket__' + dark, x, 0, z, [(2.52, 20), (2.52, 21.6)], N)
    for y in (7.4, 11.5, 15.8, 19.6, 21.8, 26, 30, 33.6):
        ring(y, 2.5)
    # stringers between the stages
    for k in range(28):
        a = 2 * math.pi * k / 28
        b.box('DECO_rocket__' + seam, x + 2.5 * math.cos(a), 30.2, z + 2.5 * math.sin(a), 0.1, 3.3, 0.16, -math.degrees(a), bottom=True)
        b.box('DECO_rocket__' + dark, x + 2.28 * math.cos(a), 34.1, z + 2.28 * math.sin(a), 0.1, 1.4, 0.14, -math.degrees(a), bottom=True)
    b.lathe('DECO_rocket__' + dark, x, 0, z, [(2.5, 34), (2.0, 35.6)], N)
    b.lathe('DECO_rocket__' + white, x, 0, z, [(2.0, 35.6), (2.0, 43), (2.9, 45), (2.9, 51), (2.75, 53), (2.35, 55), (1.75, 56.8), (1.05, 58.2), (0.45, 59.05), (0.0, 59.4)], N)
    for y, rad in ((35.7, 2.0), (39.4, 2.0), (42.8, 2.0), (45.0, 2.9), (48.4, 2.9), (51.0, 2.9)):
        ring(y, rad)
    b.lathe('DECO_rocket__' + orange, x, 0, z, [(2.93, 45.6), (2.93, 46.6)], N)
    for a in (0, math.pi):
        # where the nose opens
        b.box('DECO_rocket__' + seam, x + 2.9 * math.cos(a), 45.2, z + 2.9 * math.sin(a), 0.1, 5.8, 0.24, bottom=True)
    # the cable duct up its side
    for a in (0.9, 0.9 + math.pi):
        b.box('DECO_rocket__' + seam, x + 2.56 * math.cos(a), 6.5, z + 2.56 * math.sin(a), 0.22, 27, 0.4, -math.degrees(a), taper=0.0)
        b.box('DECO_rocket__' + seam, x + 2.06 * math.cos(a), 36, z + 2.06 * math.sin(a), 0.18, 6.6, 0.34, -math.degrees(a), taper=0.0)
    bell = lambda cx, cz, k: b.lathe('DECO_rocket__' + dark, cx, 0, cz, [(1.02 * k, 3.5), (1.1 * k, 3.52), (1.12 * k, 3.7), (0.98 * k, 4.15), (0.76 * k, 4.6), (0.5 * k, 4.95), (0.42 * k, 5.35)], 20)
    hoops = lambda cx, cz, k: [b.lathe('DECO_rocket__Metal_8a6a52', cx, 0, cz, [(w * k, y), (w * k + 0.05, y + 0.03), (w * k + 0.05, y + 0.1), (w * k - 0.03, y + 0.13)], 20) for y, w in ((3.66, 1.12), (4.1, 0.99), (4.5, 0.82))]
    for cx, cz, k in ((x - 0.95, z - 0.95, 0.8), (x + 0.95, z - 0.95, 0.8), (x + 0.95, z + 0.95, 0.8), (x - 0.95, z + 0.95, 0.8)):
        bell(cx, cz, k)
        hoops(cx, cz, k)
    for q in (-1, 1):
        a = x + q * 3.75
        b.lathe('DECO_rocket__' + white, a, 0, z, [(1.1, 4.9), (1.22, 5.15), (1.25, 5.6), (1.25, 23), (1.16, 24.2), (0.95, 25.5), (0.6, 26.9), (0.25, 27.7), (0.0, 28)], 24)
        b.lathe('DECO_rocket__' + orange, a, 0, z, [(1.27, 7), (1.27, 8.2)], 24)
        for y in (6.4, 8.5, 12.4, 16.3, 20.2, 22.9):
            ring(y, 1.25, cx=a)
        bell(a, z, 0.86)
        hoops(a, z, 0.86)
        for y in (9.6, 21.6):
            # what holds it to the core
            b.box('DECO_rocket__' + dark, x + q * 2.5, y, z, 0.8, 0.4, 0.9, bottom=True)
        for w in (-1, 1):
            f = [(q * 4.75, 5.2, z + w * 0.5), (q * 6.3, 4.8, z + w * 1.5), (q * 6.3, 6.4, z + w * 1.5), (q * 4.75, 9, z + w * 0.5)]
            panel(b, 'DECO_rocket__' + dark, f, 0.18)
    red = 'Metal_a8442e'
    mast(b, 'DECO_tower__' + red, 0, 4.4, 2.4, 54, 4.0, 4.3, 0.38)
    b.box('SOLID_tower__' + STEEL, 0, 2.4, 4.4, 4.4, 0.4, 4.4)
    # the lift's shaft and the stairs inside it
    b.box('DECO_tower__Metal_8a969d', 1.15, 2.8, 5.55, 1.3, 50, 1.3, bottom=True)
    for k in range(17):
        y0, q = 2.9 + k * 3.0, 1 if k % 2 else -1
        b.box('DECO_tower__Plate_6d767b', -0.6 * q - 0.3, y0 + 2.9, 3.4 if k % 2 else 5.4, 1.4, 0.1, 1.0, bottom=True)
        beam(b, 'DECO_tower__Plate_6d767b', (-0.9, y0, 3.2 if k % 2 else 5.4), (-0.9, y0 + 3.0, 5.4 if k % 2 else 3.2), 0.34)
    for k, tone in enumerate((orange, 'Metal_3f6f9c', 'Metal_c9cbc4')):
        # feed lines up the tower
        D.pipe(b, 'DECO_tower__' + tone, [(-2.35, 2.6, 3.4 + k * 0.5), (-2.35, 47.5 - k * 11, 3.4 + k * 0.5)], 0.16, 8, flanges=5.0)
    for n, y in enumerate((13, 24, 35, 46)):
        b.box('DECO_tower__Plate_6d767b', 0, y, 4.4, 5.6, 0.25, 5.6, bottom=True)
        D.rail(b, [(-2.75, 1.7), (-2.75, 7.15), (2.75, 7.15), (2.75, 1.7)], y + 0.25, infill='', name='towerrail', solid=False, high=1.1)
        # the arm: a laced gangway, its clamp, and the hoses that hang under it
        far = (-0.05 if y != 46 else 0.35)
        for q in (-1, 1):
            b.box('DECO_tower__' + WHITE, q * 0.62, y + 0.3, (1.8 + far) / 2, 0.16, 0.16, 1.9 - far, bottom=True)
            b.box('DECO_tower__' + WHITE, q * 0.62, y + 1.6, (1.8 + far) / 2, 0.16, 0.16, 1.9 - far, bottom=True)
            for k in range(3):
                beam(b, 'DECO_tower__' + WHITE, (q * 0.62, y + 0.4, 1.75 - k * 0.6), (q * 0.62, y + 1.65, 1.15 - k * 0.6), 0.1)
            b.box('DECO_lit__Glow_fff1d6_hot', q * 2.5, y + 1.6, 1.62, 0.6, 0.3, 0.16, bottom=True)
            D.pipe(b, 'DECO_tower__' + BLACK, [(q * 0.35, y + 0.2, 2.0), (q * 0.35, y - 1.3, 1.2), (q * 0.35, y + 0.1, far + 0.1)], 0.12, 8, 1.0)
        b.box('DECO_tower__Metal_c9cbc4', 0, y + 0.2, far + 0.1, 1.9, 1.7, 0.4, bottom=True)
    b.box('DECO_tower__' + red, 0, 54, 4.4, 4.4, 0.4, 4.4, bottom=True)
    b.cylinder('DECO_tower__' + red, 0, 54.3, 4.4, 0.24, 3.7, 10, 0.16)
    b.ball('DECO_lit__Glow_ff3a20_hot', 0, 58.3, 4.4, 0.42, 12)
    for q in (-1, 1):
        b.lamp(q * 15, 2, -14, (0.95, 0.97, 1.0), 520, 75, -52, -q * 52, 42)
        o = At(b, q * 8.9, 0, -9.0, -q * 52)
        box(o, 'DECO_spots__' + DARK, 0, 0, 0, 0.9, 0.7, 0.9)
        box(o, 'DECO_spots__' + DARK, 0, 0.35, 0.1, 1.06, 0.1, 1.06, bottom=True)
        box(o, 'DECO_lit__Glow_fff1d6_hot', 0, 0.16, 0.46, 0.66, 0.4, 0.05, bottom=True)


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
    # a walkway round the deck below, pipes along it, a boat in its davits and the risers
    for q in (-1, 1):
        b.box('DECO_below__Plate_59646c', 0, -9.2, q * 24, 52, 0.2, 2.2, bottom=True)
        b.box('DECO_below__Plate_59646c', q * 26, -9.2, 0, 2.2, 0.2, 50, bottom=True)
        for y, t, rad in ((-4.0, 'Metal_c8552c', 0.3), (-5.0, 'Metal_c9cbc4', 0.24), (-8.3, 'Metal_3f6f9c', 0.3)):
            D.pipe(b, 'DECO_below__' + t, [(-24.5, y, q * 23.5), (24.5, y, q * 23.5)], rad, 8, flanges=6.0)
        for k in range(9):
            b.box('DECO_below__Metal_6d787f', -24 + k * 6, -9, q * 23.2, 0.5, 5.8, 0.5, bottom=True)
            b.box('DECO_below__Metal_6d787f', q * 25.2, -9, -22 + k * 5.5, 0.5, 5.8, 0.5, bottom=True)
        o = At(b, q * 27.4, -8.4, -8, 0)
        loft(o, 'DECO_below__Metal_e0682c', [(3.9, 0.2, 0.3, 0.9), (3.0, 0.8, 0.85, 0.85), (0, 1.2, 1.1, 0.8), (-3.0, 0.9, 0.9, 0.85), (-3.8, 0.4, 0.5, 0.9)])
        for e in (-2.4, 2.4):
            D.pipe(o, 'DECO_below__' + STEEL, [(-q * 2, 0, e), (-q * 1.8, 3.2, e), (q * 0.3, 3.6, e), (q * 0.3, 1.8, e)], 0.16, 8, 0.9)
    for x, z in ((-4, 3), (0, 5), (4, 3), (-2, -4), (3, -4)):
        D.pipe(b, 'DECO_legs__Metal_6a4a38', [(x, -13, z), (x, WAVES - 3, z)], 0.55, 10)
    for k in range(26):
        x, side = b.random.uniform(-23, 23), b.random.choice((-1, 1))
        b.box('DECO_below__Glow_ffd9a0_hot', x, -7.5 + 2.5 * b.random.randint(0, 1), side * 23.1, 1.2, 0.55, 0.2, bottom=True)
        b.box('DECO_below__Glow_ffd9a0_hot', side * 25.1, -7.5 + 2.5 * b.random.randint(0, 1), x * 0.9, 0.2, 0.55, 1.2, bottom=True)
