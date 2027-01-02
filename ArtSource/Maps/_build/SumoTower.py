"""The skyscraper site: a floor under construction high over a city, with a tower crane in its lift core.
Parts JIB_ turn with the crane and are drawn round its mast; HOOK_ is its load and CABLE_ a metre of rope, drawn round their own middles:
Unity's SumoCrane moves them. Facade walls are drawn by the city's window shader."""
import math
from mathutils import Vector
from SumoKit import moved, walk

GROUND = -190.0
STOREY = 4.6
RING, HALF_LOAD = 15.0, 3.75        # the load's way round the core, and half its length: SumoCrane reads both from the scene
JIB_Y = 31.0

SLAB, SLAB_NEW, SLAB_OLD = 'Screed_979b9e', 'Screed_b4b6b4', 'Slab_868b8f'
CORE = 'Concrete_b2b1ab_runs'
PLY, PLY_DARK = 'Wood_c08a4a', 'Wood_96683a'
DECK, STEEL = 'Corrugated_8b979c', 'Metal_5d666c'
RED, YELLOW, ORANGE, WHITE = 'Metal_9c3e28', 'Metal_e2a21f', 'Paint_d8592a', 'Paint_e2dfd4'
LINE = 'Paint_e0a92b'
NET = 'Fabric_2f7f6b'
REBAR = 'Metal_7a4a33'


def beam(b, part, p, q, t):
    p, q = Vector(p), Vector(q)
    d = (q - p).normalized()
    u = d.cross(Vector((0, 1, 0)) if abs(d.y) < 0.95 else Vector((1, 0, 0))).normalized() * t / 2
    v = u.cross(d).normalized() * t / 2
    c = [u + v, v - u, -u - v, u - v]
    b.solid(part, [[tuple(p + c[i]), tuple(p + c[(i + 1) % 4]), tuple(q + c[(i + 1) % 4]), tuple(q + c[i])] for i in range(4)]
            + [[tuple(p + e) for e in c], [tuple(q + e) for e in c]])


def mast(b, part, x, z, y0, y1, w, bay, t):
    """A square lattice tower."""
    h = w / 2
    legs = [(x - h, z - h), (x + h, z - h), (x + h, z + h), (x - h, z + h)]
    for lx, lz in legs:
        beam(b, part, (lx, y0, lz), (lx, y1, lz), t)
    n = max(1, round((y1 - y0) / bay))
    for k in range(n):
        a, c = y0 + (y1 - y0) * k / n, y0 + (y1 - y0) * (k + 1) / n
        for i in range(4):
            p, q = legs[i], legs[(i + 1) % 4]
            beam(b, part, (p[0], c, p[1]), (q[0], c, q[1]), t * 0.6)
            if k % 2:
                p, q = q, p
            beam(b, part, (p[0], a, p[1]), (q[0], c, q[1]), t * 0.6)


def boom(b, part, z0, z1, y, w, h, bay, t):
    """A three-sided lattice boom along z, its single chord on top."""
    beam(b, part, (-w / 2, y, z0), (-w / 2, y, z1), t)
    beam(b, part, (w / 2, y, z0), (w / 2, y, z1), t)
    beam(b, part, (0, y + h, z0 + 0.6 * math.copysign(1, z1 - z0)), (0, y + h, z1 - 1.4 * math.copysign(1, z1 - z0)), t)
    n = max(1, round(abs(z1 - z0) / bay))
    for k in range(n):
        a, m, c = [z0 + (z1 - z0) * (k + e) / n for e in (0, 0.5, 1)]
        for q in (-1, 1):
            beam(b, part, (q * w / 2, y, a), (0, y + h, m), t * 0.6)
            beam(b, part, (0, y + h, m), (q * w / 2, y, c), t * 0.6)
        beam(b, part, (-w / 2, y, c), (w / 2, y, c), t * 0.6)


def crane_top(b, pre, x, z, y, yaw, long, back, metal, turn=True):
    """What slews: ring, cab, peak, jib, counter jib with its weights. turn: drawn round the mast for JIB_, else set down where it stands."""
    class Local:
        def solid(_, part, faces, middle=None):
            c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
            at = lambda p: (x + p[0] * c + p[2] * s, y + p[1], z - p[0] * s + p[2] * c)
            b.solid(part, [[at(p) for p in f] for f in faces], at(middle) if middle else None)
        box = type(b).box
    o = Local()
    m = f'{pre}__{metal}'
    o.box(f'{pre}__{STEEL}', 0, -0.9, 0, 2.7, 0.9, 2.7, bottom=True)
    o.box(m, 0, 0, 0, 2.1, 1.1, 2.1)
    boom(o, m, 1.0, long, 1.1, 1.7, 1.7, 3.4, 0.26)
    boom(o, m, -1.0, -back, 1.1, 1.7, 1.2, 3.4, 0.26)
    for q in (-1, 1):
        beam(o, m, (q * 0.8, 1.1, 0.8), (0, 8.6, 0), 0.26)
        beam(o, m, (q * 0.8, 1.1, -0.8), (0, 8.6, 0), 0.26)
    for end, up in ((long * 0.68, 2.8), (long * 0.34, 2.8), (-back + 1.2, 2.3)):
        beam(o, f'{pre}__{STEEL}', (0, 8.5, 0), (0, up, end), 0.13)
    for k in range(3):
        o.box(f'{pre}__Concrete_8f8d86', 0, -1.6, -back + 1.0 + k * 1.25, 2.3, 2.9, 1.1, bottom=True)
    # the driver's cab
    o.box(f'{pre}__{WHITE}', 1.75, -1.9, 1.2, 1.5, 0.8, 1.9, bottom=True)
    o.box(f'{pre}__Glass_33515e', 1.75, -1.1, 1.2, 1.4, 1.3, 1.8)
    o.box(f'{pre}__{WHITE}', 1.75, 0.2, 1.2, 1.6, 0.2, 2.0, bottom=True)


def load(b):
    """Three girders on a spreader; the foot of the bundle is the origin, the way out from the mast is z."""
    for k, (x, y) in enumerate(((-0.62, 0.0), (0.0, 0.0), (0.62, 0.0), (-0.31, 0.82), (0.31, 0.82))):
        long = HALF_LOAD * 2 - 0.35 * (k % 3)
        for up in (0.0, 0.68):
            b.box(f'HOOK_load__{RED}', x, y + up, 0, 0.54, 0.12, long, bottom=True)
        b.box(f'HOOK_load__{RED}', x, y + 0.12, 0, 0.12, 0.56, long)
    for z in (-2.2, 2.2):
        b.box(f'HOOK_load__{YELLOW}', 0, -0.05, z, 2.2, 0.08, 0.3, bottom=True)
        for q in (-1, 1):
            beam(b, f'HOOK_load__{YELLOW}', (q * 1.08, -0.02, z), (q * 0.55, 1.58, z), 0.12)
            beam(b, f'HOOK_load__{STEEL}', (q * 0.55, 1.55, z), (0, 4.0, z * 0.12), 0.09)
    b.box(f'HOOK_load__{YELLOW}', 0, 3.9, 0, 0.7, 1.1, 0.9, bottom=True)
    b.box('HOOK_load__Paint_2b2e31', 0, 4.2, 0, 0.74, 0.3, 0.94, bottom=True)
    b.box('HOOK_beacon__Glow_ff4a2a', 0, 5.0, 0, 0.5, 0.35, 0.5)
    b.box('CABLE_rope__Metal_3b4043', 0, 0, 0, 0.14, 1.0, 0.14)


def ring_paint(b, r, w, material, y=0.03, dash=2.0, gap=0.0, a0=0.0, a1=360.0):
    """A painted circle, in dashes."""
    step = dash + gap
    n = max(1, round(math.radians(a1 - a0) * r / step))
    for k in range(n):
        s = a0 + (a1 - a0) * k / n
        e = s + (a1 - a0) / n * dash / step
        cut = 4
        for j in range(cut):
            u, v = [math.radians(s + (e - s) * (j + q) / cut) for q in (0, 1)]
            P = lambda a, rr: (rr * math.sin(a), y, rr * math.cos(a))
            f = [P(u, r - w / 2), P(u, r + w / 2), P(v, r + w / 2), P(v, r - w / 2)]
            b.solid(f'DECO_paint__{material}', [f], (f[0][0], -50, f[0][2]))


def strip(b, material, p, q, w, y=0.02):
    d = Vector((q[0] - p[0], q[1] - p[1])).normalized() * w / 2
    n = (-d.y, d.x)
    f = [(p[0] + n[0], y, p[1] + n[1]), (q[0] + n[0], y, q[1] + n[1]), (q[0] - n[0], y, q[1] - n[1]), (p[0] - n[0], y, p[1] - n[1])]
    b.solid(f'DECO_lines__{material}', [f], (f[0][0], -50, f[0][2]))


def rect(x0, z0, x1, z1):
    return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]


CELLS = {'FacadeGlass': 3.6, 'Facade': 3.6, 'FacadeHotel': 3.3, 'FacadeBrick': 3.9, 'FacadeMetal': 3.6}


def house(b, x, z, w, d, h, kind, yaw=0.0, foot=GROUND):
    """A block of the city: a street storey, the walls, sometimes set back, and what stands on its roof."""
    roof = b.random.choice(['Concrete_8a8780', 'Concrete_6f7274', 'Concrete_9b8f80'])
    tiers = [(1.0, h)]
    if h > 70 and b.random.random() < 0.6:
        tiers = [(1.0, h * b.random.uniform(0.35, 0.6)), (b.random.uniform(0.66, 0.84), h)]
        if h > 120 and b.random.random() < 0.6:
            tiers.insert(1, (0.9, h * 0.75))
            tiers.sort(key=lambda t: t[1])
            tiers = [(s, t) for s, t in zip(sorted((s for s, _ in tiers), reverse=True), sorted(t for _, t in tiers))]
    y = foot
    for s, top in tiers:
        top = foot + max(1, round(top / CELLS[kind])) * CELLS[kind]
        b.box(f'DECO_city__{kind}', x, y, z, w * s, top - y, d * s, yaw)
        b.box(f'DECO_cityroofs__{roof}', x, top, z, w * s + 0.9, 1.1, d * s + 0.9, yaw, bottom=True)
        y = top
    y += 1.1
    s = tiers[-1][0]
    b.box('DECO_cityroofs__Metal_767d80', x + w * s * 0.14, y, z - d * s * 0.1, w * s * 0.4, b.random.uniform(3, 6), d * s * 0.36, yaw)
    if getattr(b, 'looks', None) is not None and math.hypot(x, z) < 330:
        # near enough to look down on: a parapet round the roof, machines, a tank on legs, lights on the tallest
        c_, s_ = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        at = lambda a, e: (x + a * c_ + e * s_, z - a * s_ + e * c_)
        W, L = w * s + 0.9, d * s + 0.9
        for q in (-1, 1):
            for m, ww, dd in ((at(q * (W / 2 - 0.3), 0), 0.6, L), (at(0, q * (L / 2 - 0.3)), W, 0.6)):
                b.box(f'DECO_cityroofs__{roof}', m[0], y, m[1], ww, 1.0, dd, yaw)
        for k in range(3):
            m = at(-W * 0.3 + k * 3.6, -L * 0.32)
            b.box('DECO_cityroofs__Metal_9aa1a3', m[0], y, m[1], 2.6, 1.7, 2.2, yaw)
        m = at(-W * 0.28, L * 0.26)
        if int(abs(x) + abs(z) + w * 7) % 3 == 0:
            b.cylinder('DECO_cityroofs__Wood_8a6242', m[0], y + 2.2, m[1], 1.9, 3.4, 10)
            b.cylinder('DECO_cityroofs__Metal_767d80', m[0], y + 5.6, m[1], 2.1, 1.1, 10, 0.1)
            b.box('DECO_cityroofs__Metal_767d80', m[0], y, m[1], 2.6, 2.2, 2.6, yaw)
        else:
            b.box('DECO_cityroofs__Metal_9aa1a3', m[0], y, m[1], 5.0, 1.2, 3.4, yaw)
            for e in (-1.3, 1.3):
                b.cylinder('DECO_cityroofs__Metal_767d80', m[0] + e, y + 1.2, m[1], 1.0, 0.4, 10)
    if h > 130:
        b.box('DECO_cityroofs__Metal_767d80', x - w * s * 0.2, y, z + d * s * 0.2, 1.1, b.random.uniform(16, 34), 1.1, yaw, taper=0.6)


def city(b):
    """Streets, a river and blocks under and around the tower; the tallest stand far enough off that the sky stays open."""
    rnd, pitch, street = b.random, 76.0, 20.0
    reach = 11
    river = lambda x: 215 + 38 * math.sin(x / 190.0)
    b.box('COL_ground__none', 0, GROUND - 1, 0, 1900, 1, 1900)
    b.face('DECO_streets__Asphalt_4b5058', [(-950, GROUND, 950), (950, GROUND, 950), (950, GROUND, -950), (-950, GROUND, -950)])
    wide, xs = 34, [-950 + 50 * k for k in range(39)]
    for a, c in zip(xs, xs[1:]):
        lo, hi = lambda x: river(x) - wide, lambda x: river(x) + wide
        b.solid('WATER_river__water', [[(a, GROUND + 0.5, lo(a)), (a, GROUND + 0.5, hi(a)), (c, GROUND + 0.5, hi(c)), (c, GROUND + 0.5, lo(c))]], (a, GROUND - 50, lo(a)))
        for q in (-1, 1):
            edge = lambda x, e: river(x) + q * (wide + e)
            b.solid('DECO_banks__Paver_a59f90', [[(a, GROUND + 0.8, edge(a, 0)), (a, GROUND + 0.8, edge(a, 9)), (c, GROUND + 0.8, edge(c, 9)), (c, GROUND + 0.8, edge(c, 0))]],
                    (a, GROUND - 50, edge(a, 0)))
    for bx in (-228, 0, 228, 456, -456):
        b.box('DECO_streets__Asphalt_4b5058', bx + pitch / 2, GROUND + 5, river(bx + pitch / 2), 16, 1.4, 104, bottom=True)
        for q in (-1, 1):
            b.box('DECO_banks__Concrete_b9b3a5', bx + pitch / 2 + q * 8, GROUND + 5, river(bx + pitch / 2), 0.8, 3, 104)
    cars = ['Paint_c9c6bd', 'Paint_2b2f36', 'Paint_b23b2c', 'Paint_e0a92b', 'Paint_3f6f9c']
    dry = set()
    for i in range(-reach, reach + 1):
        for j in range(-reach, reach + 1):
            x, z = i * pitch, j * pitch
            far = math.hypot(x, z)
            if far > 850:
                continue
            wet = any(abs(z + e - river(x + g)) < wide + 12 for e in (-28, 0, 28) for g in (-28, 28))
            if wet:
                continue
            side = pitch - street
            b.box('DECO_blocks__Paver_8d8a82', x, GROUND, z, side, 0.6, side)
            dry.add((i, j))
            if far < 460:
                strip(b, 'Paint_c9c6bd', (x + pitch / 2, z - 28), (x + pitch / 2, z + 28), 0.7, GROUND + 0.15)
                strip(b, 'Paint_c9c6bd', (x - 28, z + pitch / 2), (x + 28, z + pitch / 2), 0.7, GROUND + 0.15)
            if i == 0 and j == 0:
                continue
            if rnd.random() < 0.09 and far < 600:
                b.box('DECO_parks__Turf_5f8a3f', x, GROUND + 0.6, z, side - 3, 0.3, side - 3)
                for _ in range(16):
                    r = rnd.uniform(3, 5.5)
                    b.ball('DECO_trees__Turf_4a7434', x + rnd.uniform(-24, 24), GROUND + r + 1, z + rnd.uniform(-24, 24), r, 8)
                continue
            tall = rnd.random()
            limit = 120 if far < 120 else 172 if far < 200 else 235 if far < 480 else 300
            if tall < 0.3 and far > 90:
                kind = rnd.choice(['FacadeGlass', 'Facade', 'FacadeGlass', 'FacadeHotel'])
                house(b, x, z, rnd.uniform(30, 42), rnd.uniform(28, 40), rnd.uniform(0.6, 1.0) * limit, kind)
            elif tall < 0.72:
                for q in (-1, 1):
                    kind = rnd.choice(['Facade', 'FacadeHotel', 'FacadeGlass', 'FacadeGlass'])
                    if rnd.random() < 0.5:
                        house(b, x + q * 14, z, 23, rnd.uniform(34, 52), rnd.uniform(35, min(limit, 110)), kind)
                    else:
                        house(b, x, z + q * 14, rnd.uniform(34, 52), 23, rnd.uniform(35, min(limit, 110)), kind)
            else:
                for q in (-1, 1):
                    for e in (-1, 1):
                        house(b, x + q * 14, z + e * 14, 23, 23, rnd.uniform(18, 60), rnd.choice(['FacadeBrick', 'FacadeHotel', 'Facade', 'FacadeGlass', 'FacadeHotel']))
    traffic(b, dry, pitch, cars)


def traffic(b, dry, pitch, cars, reach=6):
    """Streets for SumoTraffic to drive: axis (0 x, 1 z), the street's middle across it, from and to along it, junction to junction. And the cars, one each colour."""
    lanes = []
    for axis in (0, 1):
        for s in range(-reach, reach):
            run = None
            # a stretch of street has a block on either side of it; one in the river ends it
            for k in range(-reach, reach + 2):
                sides = [(k, s), (k, s + 1)] if axis == 0 else [(s, k), (s + 1, k)]
                there = k <= reach and all(c in dry for c in sides)
                if there and run is None:
                    run = k
                elif not there and run is not None:
                    if k - run >= 2:
                        lanes += [axis, (s + 0.5) * pitch, (run - 0.5) * pitch, (k - 0.5) * pitch]
                    run = None
    b.traffic = dict(ground=GROUND + 0.05, block=pitch, lane=3.2, lanes=lanes)
    for col in cars:
        part = 'CARS_body__' + col
        b.box(part, 0, 0.35, 0, 1.9, 0.62, 4.5, bottom=True, taper=0.04)
        b.box(part, 0, 1.36, -0.3, 1.5, 0.12, 2.0)
    b.box('CARS_dark__Glass_23323c', 0, 0.95, -0.3, 1.74, 0.45, 2.7, taper=0.14)
    for q in (-1, 1):
        for e in (-1.4, 1.4):
            b.box('CARS_dark__Glass_23323c', q * 0.86, 0, e, 0.3, 0.64, 0.68)
        b.box('CARS_lamps__Glow_fff0c8', q * 0.62, 0.62, 2.24, 0.42, 0.18, 0.08, bottom=True)
        b.box('CARS_tails__Glow_ff2a18', q * 0.66, 0.68, -2.24, 0.42, 0.16, 0.08, bottom=True)


def under(b, outline):
    """The storeys below: bare slabs and columns, then netting, then the finished glass down to the street."""
    bare = 5
    for k in range(1, bare + 1):
        y = -STOREY * k
        for a, c in zip(outline, outline[1:] + outline[:1]):
            b.solid('DECO_edges__' + SLAB, [[(a[0], y, a[1]), (c[0], y, c[1]), (c[0], y - 0.45, c[1]), (a[0], y - 0.45, a[1])]], (0, y - 0.2, 0))
        for x0, z0, x1, z1 in ((-34, -25, 20, -13), (-34, -13, 34, 25)):
            for up, part in ((0, SLAB_OLD), (-0.45, 'Concrete_77756f')):
                f = [(x0, y + up, z0), (x1, y + up, z0), (x1, y + up, z1), (x0, y + up, z1)]
                b.solid('DECO_storeys__' + part, [f], (0, y - 0.2, 0))
    inner = moved(outline, 1.0)
    for k in range(0, bare):
        y = -STOREY * (k + 1)
        for p in walk(inner, 11.5, True):
            b.box('DECO_storeys__' + CORE, p[0], y, p[1], 0.9, STOREY - 0.45, 0.9)
        b.box('DECO_storeys__' + CORE, 0, y, 0, 11, STOREY - 0.45, 9)
        # lit where they are working
        for _ in range(5):
            x, z = b.random.uniform(-30, 16), b.random.uniform(-22, 22)
            b.box('DECO_storeys__Glow_ffd08a', x, y + STOREY - 0.75, z, 2.2, 0.16, 0.3, bottom=True)
        for p in walk(moved(outline, 0.4), 6.0, True)[::3]:
            b.box('DECO_storeys__' + PLY, p[0], y, p[1], 1.6, 1.1, 1.0)
    glass = -STOREY * (bare)
    for i, (a, c) in enumerate(zip(outline, outline[1:] + outline[:1])):
        n = Vector((c[1] - a[1], a[0] - c[0])).normalized()
        f = [(a[0], glass - 0.45, a[1]), (c[0], glass - 0.45, c[1]), (c[0], GROUND, c[1]), (a[0], GROUND, a[1])]
        m = ((a[0] + c[0]) / 2 - n.x, -100, (a[1] + c[1]) / 2 - n.y)
        b.solid('DECO_shaft__FacadeGlass', [f], m)
        # scaffold netting on two sides of the bare storeys
        if i in (0, 5):
            A, C = (a[0] + n.x * 1.3, a[1] + n.y * 1.3), (c[0] + n.x * 1.3, c[1] + n.y * 1.3)
            b.solid('DECO_nets__' + NET, [[(A[0], -4.4, A[1]), (C[0], -4.4, C[1]), (C[0], glass - 6, C[1]), (A[0], glass - 6, A[1])]], m)
            b.solid('DECO_nets__' + NET, [[(A[0], -4.4, A[1]), (C[0], -4.4, C[1]), (C[0], glass - 6, C[1]), (A[0], glass - 6, A[1])]],
                    ((A[0] + C[0]) / 2 + n.x * 9, -20, (A[1] + C[1]) / 2 + n.y * 9))
            for p in walk([A, C], 5.7):
                b.box('DECO_nets__' + STEEL, p[0] + n.x * 0.15, glass - 6.3, p[1] + n.y * 0.15, 0.2, -glass + 2.4, 0.2)
            for k in range(1, bare + 1):
                beam(b, 'DECO_nets__' + STEEL, (A[0] + n.x * 0.15, -STOREY * k, A[1] + n.y * 0.15), (C[0] + n.x * 0.15, -STOREY * k, C[1] + n.y * 0.15), 0.2)


def column(b, x, z, h, w=1.1, bars=1.3, wrapped=False):
    b.box('SOLID_columns__' + CORE, x, -0.1, z, w, h + 0.1, w)
    if wrapped:
        # still in its formwork
        for q in (-1, 1):
            b.box('SOLID_columns__' + PLY, x + q * (w / 2 + 0.06), 0, z, 0.12, h - 0.25, w + 0.24)
            b.box('SOLID_columns__' + PLY, x, 0, z + q * (w / 2 + 0.06), w + 0.24, h - 0.25, 0.12)
        for y in (0.5, 1.7, 2.9):
            if y < h - 0.4:
                b.box('DECO_columns__' + STEEL, x, y, z, w + 0.6, 0.2, w + 0.6, bottom=True)
    if bars:
        for i in range(3):
            for j in range(3):
                if i == j == 1:
                    continue
                b.box('DECO_rebar__' + REBAR, x + (i - 1) * w * 0.36, h, z + (j - 1) * w * 0.36, 0.09, bars * b.random.uniform(0.85, 1.1), 0.09)


def guard(b, path, y=0.0, name='rail'):
    """Edge protection: steel posts and tubes with orange netting between them; one plain wall stops the cars."""
    line = walk(path, 2.6)
    for p in line:
        b.box(f'DECO_{name}__{STEEL}', p[0], y, p[1], 0.16, 1.3, 0.16)
        b.box(f'DECO_{name}__{STEEL}', p[0], y, p[1], 0.42, 0.06, 0.42)
    for a, c in zip(line, line[1:]):
        beam(b, f'DECO_{name}__{STEEL}', (a[0], y + 1.24, a[1]), (c[0], y + 1.24, c[1]), 0.12)
        beam(b, f'DECO_{name}__{STEEL}', (a[0], y + 0.24, a[1]), (c[0], y + 0.24, c[1]), 0.12)
        yaw, m = math.degrees(math.atan2(-(c[1] - a[1]), c[0] - a[0])), ((a[0] + c[0]) / 2, (a[1] + c[1]) / 2)
        w = math.dist(a, c)
        b.box(f'DECO_{name}net__Fabric_e0682c', m[0], y + 0.27, m[1], w - 0.1, 0.92, 0.04, yaw, bottom=True)
        b.box(f'COL_{name}__none', m[0], y - 0.2, m[1], w + 0.1, 1.6, 0.3, yaw)


def bars_bundle(b, x, z, yaw, long=7.0):
    """Reinforcement as it is delivered: bundles on timbers."""
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    at = lambda a, e: (x + a * c + e * s, z - a * s + e * c)
    for a in (-long * 0.3, long * 0.3):
        p = at(a, 0)
        b.box('SOLID_stock__' + PLY_DARK, p[0], 0, p[1], 0.22, 0.2, 1.7, yaw)
    r = 0.15
    for row, n in enumerate((5, 4, 3)):
        for k in range(n):
            slide, across, y = b.random.uniform(-0.3, 0.3), (k - (n - 1) / 2) * 0.31, 0.2 + r + row * 0.265
            rim = lambda a: [at(a + slide, across + r * math.cos(math.pi * i / 4)) for i in range(8)]
            A, C = [[(q[0], y + r * math.sin(math.pi * i / 4), q[1]) for i, q in enumerate(rim(e))] for e in (-long / 2, long / 2)]
            b.solid('SOLID_stock__' + (REBAR, 'Metal_8a5a40')[(row + k) % 2], [[A[i], A[(i + 1) % 8], C[(i + 1) % 8], C[i]] for i in range(8)] + [A, C])
    for a in (-long * 0.36, 0, long * 0.36):
        p = at(a, 0.03)
        b.box('DECO_stock__' + STEEL, p[0], 0.18, p[1], 0.1, 0.84, 1.62, yaw)


def sheets(b, x, z, yaw, n=7, material=PLY):
    """Formwork sheets in a stack."""
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    for e in (-0.9, 0, 0.9):
        b.box('SOLID_stock__' + PLY_DARK, x + e * c, 0, z - e * s, 0.16, 0.16, 1.4, yaw)
    for k in range(n):
        j = b.random.uniform(-0.06, 0.06)
        b.box('SOLID_stock__' + (material if k % 3 else PLY_DARK), x + j, 0.16 + k * 0.13, z - j, 2.6, 0.12, 1.5, yaw + b.random.uniform(-1.5, 1.5))


def tracks(b, path, gap=1.5, w=0.42, material='Concrete_84888b'):
    """Where the loaders have been running to and fro."""
    line = walk(path, 1.5)
    for q in (-1, 1):
        side = moved(line, q * gap / 2, False)
        l, r_ = moved(side, w / 2, False), moved(side, -w / 2, False)
        for i in range(len(line) - 1):
            f = [(l[i][0], 0.012, l[i][1]), (l[i + 1][0], 0.012, l[i + 1][1]), (r_[i + 1][0], 0.012, r_[i + 1][1]), (r_[i][0], 0.012, r_[i][1])]
            b.solid('DECO_lines__' + material, [f], (f[0][0], -50, f[0][2]))


def bend(p, q, c, n=14):
    return [tuple((1 - t) ** 2 * p[a] + 2 * t * (1 - t) * c[a] + t * t * q[a] for a in (0, 1)) for t in [i / n for i in range(n + 1)]]


def skyscraper(b, plan):
    import SumoDetail as D  # which draws with this file's beams
    b.square = ('DECO_city', 'DECO_blocks', 'DECO_streets', 'DECO_banks', 'DECO_storeys', 'DECO_nets', 'CARS_', 'DECO_parks')
    line, red = D.worn(LINE, 'a3a5a5'), D.worn('Paint_b4553f', 'a3a5a5')
    outline = [tuple(p) for p in plan['floors'][0]['poly']]
    bays = []
    # the floor was poured a bay at a time, and one corner is still only its steel deck
    tones = [SLAB_NEW, SLAB, SLAB, SLAB_NEW, SLAB_OLD, SLAB]
    xs, zs = [-34, -22.6, -11.3, 0, 11.3, 22.6, 34], [-25, -12.5, 0, 12.5, 25]
    deck = rect(22.6, -13, 34, 0)
    fresh = rect(-34, -25, -22.6, -12.5)
    bays += [(deck, DECK), (fresh, 'Screed_63686d_wet')]
    for i, (x0, x1) in enumerate(zip(xs, xs[1:])):
        for j, (z0, z1) in enumerate(zip(zs, zs[1:])):
            bays.append((rect(x0, z0, x1, z1), tones[(i * 2 + j * 3 + i * j) % 6]))
    b.floors(lambda f: ('Metal', DECK) if f.get('ground') == 'Metal' else ('Concrete', SLAB), band=0.7, edge=D.worn(LINE, '94928b'), skirt='Concrete_979b9e', below=-0.5, patches=bays)
    # edge formwork still on: a board on brackets, a hand below the floor
    D.coping(b, PLY, 0.42, 0.1, bolts='Metal_d8592a', every=2.2)
    b.solid('DECO_underside__' + STEEL, [[(7, -0.5, 25), (19, -0.5, 25), (19, -0.5, 33), (7, -0.5, 33)]], (13, 0, 29))

    # joints between the pours; dark, and only as wide as they are
    for x in xs[1:-1]:
        strip(b, 'Concrete_67655f', (x, -24.3), (x, 24.3), 0.1)
    for z in zs[1:-1]:
        strip(b, 'Concrete_67655f', (-33.3, z), (33.3, z), 0.1)
    # the steel deck: a board along its open side, bars laid over it
    strip(b, PLY_DARK, (22.6, -12.3), (22.6, 0), 0.4, 0.035)
    strip(b, PLY_DARK, (22.6, 0), (33.3, 0), 0.4, 0.035)
    for k in range(7):
        strip(b, REBAR, (23.4 + k * 1.5, -12), (23.4 + k * 1.5, -0.5), 0.09, 0.05)
    for k in range(8):
        strip(b, REBAR, (23, -11.6 + k * 1.5), (33.2, -11.6 + k * 1.5), 0.09, 0.06)
    # the way the load goes round
    inner, outer = RING - HALF_LOAD - 0.6, RING + HALF_LOAD + 0.6
    ring_paint(b, inner, 0.45, line, dash=2.4, gap=0.9)
    ring_paint(b, outer, 0.45, line, dash=2.4, gap=0.9)
    for k in range(8):
        a = k * 45 + 22.5
        for e in range(4):
            ring_paint(b, RING, 5.2, line if e % 2 == 0 else D.worn('Paint_2f3236', 'a3a5a5'), y=0.034, dash=0.75, a0=a + e * 2.9, a1=a + e * 2.9 + 2.9)
    # the setting-out lines, snapped in red chalk
    for x in (-28, 28):
        strip(b, red, (x, -24.2 if x < 0 else -0.2), (x, 24.2), 0.12, 0.024)
    strip(b, red, (-33.2, -20), (19.2, -20), 0.12, 0.024)
    strip(b, red, (-33.2, 20), (33.2, 20), 0.12, 0.024)
    # boards and road plates lie where the ground is broken
    for x, z, yaw in ((-27, -15.5, 4), (-29.5, -15.2, -3), (-24.5, -15.9, 8)):
        b.box('DECO_boards__' + PLY, x, 0, z, 2.4, 0.045, 1.25 * 2, yaw)
    for x, z, yaw in ((21.6, 5, 0), (21.6, 8.1, 0), (-4, -22, 90)):
        b.box('DECO_plates__Metal_6b7276', x, 0, z, 2.2, 0.05, 3.0, yaw)

    # the lift core
    H = 6.2
    b.box('SOLID_core__' + CORE, 0, -0.1, 0, 11, H + 0.1, 9)
    for y in (2.05, 4.1):
        b.box('DECO_core__Concrete_8f8b81', 0, y, 0, 11.04, 0.07, 9.04)
    for q in (-1, 1):
        for x in (-2.9, 2.9):
            b.box('DECO_core__Paint_24272b', x, 0, q * 4.5, 2.3, 2.9, 0.06)
            b.box('DECO_core__' + YELLOW, x, 1.0, q * 4.56, 2.5, 0.16, 0.08, bottom=True)
            b.box('DECO_core__' + YELLOW, x, 0.45, q * 4.56, 2.5, 0.16, 0.08, bottom=True)
        # wall formwork still on its upper half, with its walers
        b.box('DECO_core__' + PLY, q * 5.5, 3.3, 0, 0.36, 3.6, 8.2, bottom=True)
        for y in (3.8, 5.0, 6.2):
            b.box('DECO_core__' + STEEL, q * 5.75, y, 0, 0.24, 0.24, 8.6, bottom=True)
        for z in (-3, 0, 3):
            b.box('DECO_core__' + ORANGE, q * 5.92, 3.1, z, 0.18, 4.1, 0.24, bottom=True)
    core(b, D, H)
    for k in range(10):
        for q in (-1, 1):
            b.box('DECO_rebar__' + REBAR, -4.9 + k * 1.09, H, q * 4.1, 0.1, b.random.uniform(0.9, 1.4), 0.1)
    # the crane
    mast(b, 'DECO_mast__' + YELLOW, 0, 0, H, JIB_Y - 0.9, 2.0, 2.45, 0.26)
    crane_top(b, 'JIB_top', 0, 0, JIB_Y, 0, 46, 15, YELLOW)
    b.box('JIB_top__' + STEEL, 0, JIB_Y + 0.55, RING, 1.9, 0.5, 1.7, bottom=True)
    load(b)

    # the next floor is up over the west end
    for x in (-32.9, -23.4):
        for i, z in enumerate((-23.9, -8, 8, 23.9)):
            column(b, x, z, 5.0, bars=0)
    b.box('SOLID_upper__' + SLAB, -28.4, 5.0, 0, 11.2, 0.45, 50, bottom=True)
    b.box('DECO_upper__' + PLY, -28.4, 4.82, 0, 11.7, 0.18, 50.6, bottom=True)
    for z in range(-22, 23, 4):
        b.box('DECO_upper__' + ORANGE, -28.4, 4.5, z, 12.4, 0.32, 0.22, bottom=True)
    for i, z in enumerate((-23.9, -8, 8, 23.9)):
        for x in (-32.9, -23.4):
            for a in (-0.35, 0.35):
                for c in (-0.35, 0.35):
                    b.box('DECO_rebar__' + REBAR, x + a, 5.45, z + c, 0.1, 1.4, 0.1)
    D.rail(b, [(-33.7, -25), (-33.7, 25)], 5.45, 'Metal_d8592a', 'net', 'upperrail')
    D.rail(b, [(-23, -25), (-23, 25)], 5.45, 'Metal_d8592a', 'net', 'upperrail')
    shores(b, D)
    # columns of the storey to come
    column(b, 28.2, 20.5, 4.4, wrapped=True)
    column(b, 28.2, 3.2, 4.4)
    column(b, -8.5, 23, 3.4, wrapped=True)
    column(b, 8.5, -23, 4.4)

    # guard rails, where they have got to; the rest is open
    for path in ([(-33.6, -6.8), (-33.6, 6.8)], [(-22, 24.6), (-10, 24.6)], [(33.6, 6), (33.6, 19)], [(-20, -24.6), (-9.5, -24.6)]):
        D.rail(b, path, tube='Metal_d8592a', infill='net')
    for x in (7.3, 18.7):
        D.rail(b, [(x, 25.5), (x, 32.8)], tube='Metal_d8592a', infill='net', name='platformrail')
    # what holds the platform out there
    for x in (8, 18):
        b.box('DECO_brackets__' + RED, x, -0.95, 27.5, 0.45, 0.45, 11, bottom=True)
        beam(b, 'DECO_brackets__' + RED, (x, -0.8, 32), (x, -5.2, 25.1), 0.35)

    # the loaders' runs: platform to core, core to the deck, core to the west end
    D.marks(b, ((13, 31.5), (7.6, -1), (14, 8)), ((9, 21), (-19, 17), (-4, 12)), ((-31, -19), (6, -9), (-14, -8)), ((21.5, -3), (8, 6), (18, -2)), ((-16, 21), (-18, -14), (-27, 4)), w=0.34)
    D.litter(b, 10, clear=[(0, 0, 8)])
    for x, z in ((-19, 9.5), (19.5, 18), (3, -19.5)):
        D.spot(b, 'cover', x, z, 1.0, 1.0, 0, 0.8)
    # what a storey takes, set down out of the crane's way
    bars_bundle(b, 27.5, 14.2, 8)
    bars_bundle(b, -13.5, -22.6, 2, 6.0)
    sheets(b, -29.5, 12.2, 12, 9)
    sheets(b, -29.2, 4.2, -6, 5)
    sheets(b, 31.2, 3.0, 90, 6)
    sheets(b, -4.6, -23.3, 0, 6)
    # a bay just poured, still under its curing sheets and boards
    for x, z, w, d, yaw in ((-28.6, -21.4, 5.5, 3.6, 5), (-26.8, -17.6, 6, 3.2, -4)):
        b.box('DECO_boards__Fabric_4f7f9c', x, 0, z, w, 0.035, d, yaw)
    # covers over the openings for pipes
    for x, z in ((-19.5, -8), (-19.5, -6.4), (24.5, 8.5), (5, 21.5)):
        b.box('DECO_boards__' + PLY, x, 0, z, 1.3, 0.05, 1.3)
        b.box('DECO_boards__' + ORANGE, x, 0.0, z, 1.36, 0.058, 0.16, 45)
    # stores against the core, inside the ring
    I = 'Art/Drift/Prefabs/Individual/'
    b.prop(I + 'CableReel', 7.4, 0, -2.6, 90, 1.0, (1.4, 1.5, 1.6))
    b.prop(I + 'Generator', -7.7, 0, 1.6, 90, 1.0, (2.6, 1.6, 1.5))
    # and out in the corners, off the ring
    b.prop('CityGen/Props/CityPipes', 30.5, 0, 22.6, 90)
    b.prop('CityGen/Props/CityBricks', -30.6, 0, 17.5, 4)
    b.prop('CityGen/Props/CitySand', -30.4, 0, -18.8, 0)
    for x, z in ((21.4, -14.6), (21.4, -11.8), (18.2, -22.6), (18.2, -14.6)):
        b.prop('CityGen/Props/CityCone', x, 0, z, 0, 1.2)

    site(b, D)
    under(b, outline)
    # the hoist up the open corner
    mast(b, 'DECO_hoist__' + RED, 30.5, -21.5, GROUND, 9.0, 1.5, 6.5, 0.24)
    b.box('DECO_hoist__' + ORANGE, 28.4, -7.6, -21.5, 2.2, 2.8, 3.4, bottom=True)
    b.box('DECO_hoist__Glass_33515e', 28.4, -6.6, -21.5, 2.26, 1.1, 2.8)
    for y in (-0.6, -14, -30, -60, -100, -140):
        beam(b, 'DECO_hoist__' + STEEL, (30.5, y, -20.8), (30.5, y, -13), 0.3)
    city(b)
    # others are building too
    for x, z, w, h, yaw in ((-152, 76, 30, 178, 140), (228, 304, 32, 226, -110)):
        b.box('DECO_shaft__FacadeGlass', x, GROUND, z, w, h - 18, w)
        for k in range(5):
            b.box('DECO_storeys__' + SLAB, x, GROUND + h - 18 + k * 4.4, z, w, 0.5, w, bottom=True)
            if k < 4:
                for q in (-1, 1):
                    for e in (-1, 0, 1):
                        b.box('DECO_storeys__' + CORE, x + e * (w / 2 - 1), GROUND + h - 17.5 + k * 4.4, z + q * (w / 2 - 1), 1, 3.9, 1)
        mast(b, 'DECO_mast__' + RED, x, z, GROUND + h, GROUND + h + 26, 2.2, 3.4, 0.34)
        crane_top(b, 'DECO_farcrane', x, z, GROUND + h + 27, yaw, 44, 14, RED, False)


def core(b, D, H):
    """What shows how the lift core is made: tie holes, a working platform hung round its top, door frames with their lamps."""
    for q in (-1, 1):
        for k in range(7):
            for y in (1.0, 3.1, 5.2):
                if abs(-4.8 + k * 1.6) in (3.2, 1.6) and y < 3:
                    continue
                D.disc(b, 'DECO_core__Concrete_6f6c65', -4.8 + k * 1.6, y, q * 4.51, 0.09, 0.05, 'z', 8)
        for x in (-2.9, 2.9):
            for e in (-1.22, 1.22):
                b.box('DECO_core__' + STEEL, x + e, 0, q * 4.52, 0.16, 3.0, 0.14)
            b.box('DECO_core__' + STEEL, x, 2.9, q * 4.52, 2.6, 0.16, 0.14, bottom=True)
        D.bulkhead(b, 'DECO_core', 0, 2.6, q * 4.58, dz=q)
        # ribs and ties on the wall forms
        for k in range(9):
            b.box('DECO_core__' + PLY_DARK, q * 5.68, 3.35, -3.9 + k * 0.975, 0.08, 3.5, 0.12, bottom=True)
        for z in (-3, 0, 3):
            for y in (3.95, 5.15):
                D.disc(b, 'DECO_core__' + YELLOW, q * 6.04, y, z, 0.15, 0.1, 'x', 8)
            beam(b, 'DECO_core__' + ORANGE, (q * 5.9, 3.2, z), (q * 5.55, 2.4, z), 0.16)
        # a plank walk on brackets along the long sides, railed
        b.box('DECO_core__' + PLY, 0, 5.0, q * 5.15, 11.0, 0.1, 1.1, bottom=True)
        for x in (-4.6, -1.5, 1.5, 4.6):
            beam(b, 'DECO_core__' + STEEL, (x, 4.0, q * 4.52), (x, 5.0, q * 5.6), 0.12)
            b.box('DECO_core__' + STEEL, x, 4.9, q * 5.1, 0.12, 0.12, 1.2, bottom=True)
        D.rail(b, [(-5.4, q * 5.65), (5.4, q * 5.65)], 5.1, 'Metal_d8592a', '', 'corerail', False, 1.05)
        # floodlights on its corners
        for x in (-5.2, 5.2):
            b.box('DECO_core__' + STEEL, x, H, q * 4.2, 0.14, 1.9, 0.14)
            b.box('DECO_core__Paint_26282b', x, H + 1.5, q * 4.3, 0.9, 0.6, 0.3, bottom=True)
            b.box('DECO_lit__Glow_fff1d6_hot', x, H + 1.56, q * 4.47, 0.76, 0.46, 0.05, bottom=True)
    D.ladder(At(b, 0, 0, 4.58), 'DECO_core__' + YELLOW, 0, 0.12, 0.2, 5.0, 1, False)
    D.ladder(At(b, 0, 0, 0), 'DECO_mast__' + YELLOW, 0.2, 0, H, JIB_Y - 2, 1, False)
    # cable trays up the corner, a board with its switches
    for k, tone in enumerate(('Paint_26282b', 'Metal_c8552c')):
        D.pipe(b, 'DECO_core__' + tone, [(-5.62 - k * 0.02, 0.1, 4.2 - k * 0.24), (-5.62 - k * 0.02, 3.2, 4.2 - k * 0.24)], 0.07, 6)


def At(b, x, y, z, yaw=0.0):
    from SumoPlaces import At as A
    return A(b, x, y, z, yaw)


def shores(b, D):
    """Joists under the fresh floor at the west end, heads on its columns."""
    for k in range(25):
        b.box('DECO_upper__' + PLY_DARK, -28.4, 4.62, -24 + k * 2, 11.6, 0.2, 0.12, bottom=True)
    for z in (-23.9, -8, 8, 23.9):
        for x in (-32.9, -23.4):
            b.box('DECO_upper__' + CORE, x, 4.55, z, 1.7, 0.3, 1.7, bottom=True)
    for z in (-16, 0, 16):
        b.box('DECO_upper__Paint_26282b', -28.4, 4.3, z, 1.5, 0.2, 0.35, bottom=True)
        b.box('DECO_lit__Glow_fff1d6_hot', -28.4, 4.25, z, 1.3, 0.06, 0.24, bottom=True)


def site(b, D):
    """Small things that are on every site, where nothing stands that stops a car: hung off the edges and up on what is there already."""
    # a rubbish chute down the north side: ring on ring
    for k in range(13):
        b.lathe('DECO_chute__Paint_d9a53a', -4, -1.0 - k * 1.5, 26.3, [(0.52, 0), (0.64, 1.35), (0.7, 1.4), (0.7, 1.55), (0.6, 1.55)], 14)
    b.box('DECO_chute__' + STEEL, -4, -0.6, 25.6, 1.8, 0.2, 1.6, bottom=True)
    # the loading platform's deck beams, chains up to its corners
    for k in range(5):
        b.box('DECO_brackets__' + RED, 13, -0.78, 26 + k * 1.6, 11.6, 0.26, 0.2, bottom=True)
    # wind sock over the core of the west end: which way the load will swing
    b.cylinder('DECO_upper__' + STEEL, -33.2, 5.45, 24.4, 0.14, 4.6, 10, 0.1)
    for k, tone in enumerate((ORANGE, WHITE, ORANGE, WHITE, ORANGE)):
        o = At(b, -33.2, 9.75, 24.4, 60)
        n, r0, r1 = 10, 0.42 - k * 0.05, 0.37 - k * 0.05
        ring = lambda e, r: [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n) - e * 0.12, 0.15 + e) for i in range(n)]
        A, B = ring(k * 0.6, r0), ring((k + 1) * 0.6, r1)
        o.solid('DECO_upper__' + tone, [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)], (0, -k * 0.07, 0.45 + k * 0.6))
