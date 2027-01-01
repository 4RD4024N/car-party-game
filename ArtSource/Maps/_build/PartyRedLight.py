"""The gorgon's four places (RedLightMode): an avenue up to her temple over the sea, a flooded cave, an island garden before a theatre, a canyon by
night. She stands past the goal of each, a head thirty metres high that turns (HUB_head_, MedusaHead.py); those she caught before stand about.
Points: start, route (the way's middle, in order: start line first, goal last), nav. Flames (Fire) and lamps take her eyes' colour while she looks."""
import math
import MedusaHead
from SumoPlaces import At, box, smooth, fbm, sea, cone, tyre_marks
from SumoTower import beam, strip, rect
from SumoKit import moved, walk
from PartyKit import bars, shut, stone

INK, IVORY = 'Paint_2f2c2c', 'Paint_e6dfcc'
CARS = ['muscle-70', 'hatch-80s', 'porsche-992', 'pickup-c10']


# --- things every one of them has ---------------------------------------------------------------------------------------------------

def medusa(b, x, y, z, yaw, s, skin):
    """Her foot at y, looking along yaw; s metres to a unit (she is 3.9 of them high with her snakes). After roads(): she is drawn round the origin."""
    v, f, uv = MedusaHead.head()
    up = 2.0
    def light(p):
        if p[2] < 0.1:
            return 0.0
        d = min(math.dist(p, (q * MedusaHead.EYE[0], MedusaHead.EYE[1], 0.9)) for q in (-1, 1))
        return max(0.0, 1 - d / 0.62)
    part = f'HUB_head_smooth_stone__{skin}'
    b.parts[part] = ([(p[0] * s, (p[1] + up) * s, p[2] * s) for p in v], list(f))
    put = [(o, w) if w > 0 else (o, -light(p)) for (o, w), p in zip(uv, v)]
    b.uvs[part] = [[put[i] for i in g] for g in f]
    v, f, uv = MedusaHead.eyes()
    part = 'HUB_head_smooth_eyes__MedusaEye'
    b.parts[part] = ([(p[0] * s, (p[1] + up) * s, p[2] * s) for p in v], list(f))
    b.uvs[part] = [[uv[i] for i in g] for g in f]
    r, e = 0.78 * s, MedusaHead.EYE
    for q in (-1, 1):
        c = (q * e[0] * s, (e[1] + up) * s, 1.1 * s)
        b.sheet('HUB_head_glare__MedusaGlare', [[(c[0] + a * r, c[1] + u * r, c[2]) for a in (-1, 1)] for u in (-1, 1)], [[(a, u) for a in (-1, 1)] for u in (-1, 1)], (0, c[1], 0))
    b.material(skin, 'Art/Arenas/Medusa/' + skin.split('_')[0])
    b.material('MedusaEye', 'Art/Arenas/Medusa/MedusaEye')
    b.material('MedusaGlare', 'Art/Arenas/Medusa/MedusaGlare')
    b.hub('head', x, y, z, yaw)


def put(b, part, shape, x, y, z, yaw=0.0, s=1.0, tilt=0.0, roll=0.0):
    """A shape out of MedusaHead set down: tilt noses it down, roll lays it over."""
    v, f = shape
    ct, st, cr, sr = math.cos(math.radians(tilt)), math.sin(math.radians(tilt)), math.cos(math.radians(roll)), math.sin(math.radians(roll))
    o, out = At(b, x, y, z, yaw), []
    for p in v:
        a, u, e = p[0] * s, p[1] * s, p[2] * s
        a, u = a * cr - u * sr, a * sr + u * cr
        u, e = u * ct - e * st, u * st + e * ct
        out.append(o.p((a, u, e)))
    verts, faces = b.parts.setdefault(part, ([], []))
    k = len(verts)
    verts += out
    faces += [tuple(k + i for i in g) for g in f]


def warrior(b, x, z, yaw, pose, y=None, s=1.55, kind='Concrete_b3ada0', pre='SOLID', plinth=0.0):
    y = b.ground.at((x, z))[0] if y is None else y
    if plinth:
        b.box(f'{pre}_plinths__{kind}', x, y - 0.1, z, 1.7, plinth + 0.1, 1.9, yaw)
        b.box(f'{pre}_plinths__{kind}', x, y + plinth, z, 1.95, 0.22, 2.15, yaw, bottom=True)
        y += plinth + 0.22
    put(b, f'{pre}_statues__{kind}', MedusaHead.person(pose), x, y, z, yaw, s)


def wreck(b, x, z, yaw, model=0, y=None, kind='Concrete_aaa598', pre='SOLID', tilt=0.0, roll=0.0):
    """A car of stone, sunk a little into the ground it has stood on for so long."""
    y = b.ground.at((x, z))[0] if y is None else y
    put(b, f'{pre}_statues__{kind}', MedusaHead.car(CARS[model % len(CARS)]), x, y - 0.07, z, yaw, 1.0, tilt, roll)


def shaft(o, part, rings, n=20):
    """A fluted drum: rings of (radius, height, slope of its top); lid on the last."""
    rows = []
    for r, h, lean in rings:
        rows.append([(r * (1.0 if i % 2 else 0.9) * math.cos(2 * math.pi * i / n), h + lean * math.cos(2 * math.pi * i / n + 1.0), r * (1.0 if i % 2 else 0.9) * math.sin(2 * math.pi * i / n)) for i in range(n)])
    for lo, hi in zip(rows, rows[1:]):
        m = (0, (lo[0][1] + hi[0][1]) / 2, 0)
        for i in range(n):
            j = (i + 1) % n
            o.solid(part, [[lo[i], hi[i], hi[j], lo[j]]], m)
    o.solid(part, [rows[-1]], (0, rows[-1][0][1] - 9, 0))


def column(b, x, z, y, h, r, kind, broken=None, pre='SOLID', yaw=0.0):
    """A Doric column on its block; broken: how much of it still stands (0..1)."""
    o, part = At(b, x, y, z, yaw), f'{pre}_columns__{kind}'
    box(o, part, 0, -0.3, 0, r * 2.7, 0.75, r * 2.7)
    if broken:
        t = h * broken
        shaft(o, part, [(r, 0.45, 0), (r * 0.95, t * 0.6, 0), (r * 0.9, t, r * 0.55)])
        return
    shaft(o, part, [(r, 0.45, 0), (r * 0.95, h * 0.5, 0), (r * 0.8, h - r * 1.1, 0)])
    b.lathe(part, x, y, z, [(r * 0.8, h - r * 1.1), (r * 0.95, h - r * 0.95), (r * 1.3, h - r * 0.5)], 14)
    box(o, part, 0, h - r * 0.5, 0, r * 2.75, r * 0.5, r * 2.75, bottom=True)


def drum(b, x, z, yaw, long, r, kind, y=None, pre='SOLID'):
    """A piece of a fallen column lying on its side."""
    y = b.ground.at((x, z))[0] if y is None else y
    o = At(b, x, y + r * 0.86, z, yaw)

    class Lying:
        def solid(_, part, faces, middle=None):
            o.solid(part, [[(p[0], p[2], p[1] - long / 2) for p in f] for f in faces], (middle[0], middle[2], middle[1] - long / 2) if middle else None)
    part = f'{pre}_columns__{kind}'
    shaft(Lying(), part, [(r, 0, 0), (r * 0.96, long, 0)])
    n = 20
    o.solid(part, [[(r * (1.0 if i % 2 else 0.9) * math.cos(2 * math.pi * i / n), r * (1.0 if i % 2 else 0.9) * math.sin(2 * math.pi * i / n), -long / 2) for i in range(n)]], (0, 0, 0))


def brazier(b, x, z, y=None, high=1.5, kind='Concrete_a39c8d', lamp=False, pre='SOLID', power=42, reach=30):
    """A bronze bowl of fire on a block of stone: it burns her colour while she looks."""
    y = b.ground.at((x, z))[0] if y is None else y
    b.box(f'{pre}_plinths__{kind}', x, y - 0.2, z, 1.3, high + 0.2, 1.3, taper=0.1)
    b.box(f'{pre}_plinths__{kind}', x, y + high, z, 1.45, 0.2, 1.45, bottom=True)
    b.lathe(f'{pre}_bowls__Metal_6e5738', x, y + high + 0.2, z, [(0.5, 0), (0.28, 0.16), (0.34, 0.34), (0.92, 0.72), (1.12, 1.06), (1.0, 1.06), (0.5, 0.86), (0, 0.84)], 12)
    cone(b, 'DECO_flames__Fire', (x, y + high + 0.95, z), (0, 1, 0), 0.95, 3.3, 9)
    if lamp:
        b.lamp(x, y + high + 2.6, z, (1, 0.62, 0.3), power, reach)


def rounded(points, cut=16.0, n=7):
    """A line with its corners taken off."""
    out = [points[0]]
    for a, c, e in zip(points, points[1:], points[2:]):
        k0, k1 = min(cut, math.dist(a, c) / 2.05) / math.dist(a, c), min(cut, math.dist(c, e) / 2.05) / math.dist(c, e)
        p, q = [(c[i] + (a[i] - c[i]) * k0) for i in (0, 1)], [(c[i] + (e[i] - c[i]) * k1) for i in (0, 1)]
        for j in range(n + 1):
            t = j / n
            out.append(tuple((1 - t) ** 2 * p[i] + 2 * t * (1 - t) * c[i] + t * t * q[i] for i in (0, 1)))
    return out + [points[-1]]


def along(path, s, e=0.0):
    """(x, z, heading) s metres on from a line's beginning and e to the right of it."""
    for a, c in zip(path, path[1:]):
        d = math.dist(a, c)
        if s <= d or c is path[-1]:
            u, w = (c[0] - a[0]) / d, (c[1] - a[1]) / d
            return a[0] + u * s + w * e, a[1] + w * s - u * e, math.degrees(math.atan2(u, w))
        s -= d


def route(b, path):
    for p, q in zip(path, path[1:] + [None]):
        q = q or (2 * p[0] - path[-2][0], 2 * p[1] - path[-2][1])
        b.point('route', p[0], b.ground.at(p)[0], p[1], math.degrees(math.atan2(q[0] - p[0], q[1] - p[1])))


def starts(b, x, z, yaw, rows, across, gap=4.3, deep=7.0):
    """Rows of cars behind a line, the first one nearest to it."""
    o = At(b, x, 0, z, yaw)
    for r in range(rows):
        for k in range(across):
            p = o.p(((k - (across - 1) / 2) * gap, 0, -5.0 - deep * r))
            b.point('start', p[0], b.ground.at((p[0], p[2]))[0] + 0.6, p[2], yaw)


def line(b, x, z, yaw, wide, y, goal=False):
    """Laid across the way in marble: one band at the start, two rows of light and dark at the goal."""
    o = At(b, x, 0, z, yaw)
    at = lambda e, u: (lambda p: (p[0], p[2]))(o.p((e, 0, u)))
    if not goal:
        strip(b, IVORY, at(-wide / 2, 0), at(wide / 2, 0), 0.9, y + 0.025)
        strip(b, INK, at(-wide / 2, -0.75), at(wide / 2, -0.75), 0.3, y + 0.025)
        return
    n = round(wide / 1.8)
    for row in range(2):
        for k in range(n):
            a, c = -wide / 2 + wide * k / n, -wide / 2 + wide * (k + 1) / n
            strip(b, INK if (k + row) % 2 else IVORY, at(a, row * 1.8), at(c, row * 1.8), 1.8, y + 0.025)


def curb(b, path, y, high, thick, kind, cap, gaps=(), name='curb', rough=0.0):
    """A low wall along the way, and nothing to fly over above it. gaps: where it has fallen in (x, z, r)."""
    run, runs = [], []
    for p in walk(path, 3.0):
        if any(math.dist(p, g[:2]) < g[2] for g in gaps):
            runs, run = runs + [run], []
        else:
            run.append(p)
    for r in runs + [run]:
        if len(r) > 1:
            b.wall(r, y, high, thick, kind, cap, name, rough=rough)


# --- the avenue ---------------------------------------------------------------------------------------------------------------------

def temple(b):
    """Three terraces up a headland, a colonnade either side, the sea far down to the right; her temple fell in round her."""
    W, FAR = 17.0, -42.0
    marble, old, dark = 'Concrete_d3c8b2_runs', 'Slab_c9bda4', 'Slab_a99d86'
    levels = [(-178, -66, 0.0), (-52, 36, 2.6), (50, 96, 5.2)]
    court = [(-W, 96), (W, 96), (34, 108), (34, 140), (-34, 140), (-34, 108)]
    b.lay([dict(poly=rect(-W, a, W, c), y=y) for a, c, y in levels] + [dict(poly=court, y=5.2)],
          [dict(a=[0, -66], b=[0, -52], width=2 * W, y0=0, y1=2.6), dict(a=[0, 36], b=[0, 50], width=2 * W, y0=2.6, y1=5.2)])
    way = 'Paver_c2b596'
    patches = [(rect(-6.5, a + 0.9, 6.5, c - 0.9), way) for a, c, _ in levels[:2]] + [(rect(-6.5, 50.9, 6.5, 139), way)]
    patches += [(rect(-16, -128, -7.5, -112), dark), (rect(8, -94, 16, -78), dark), (rect(-16, -30, -8, -12), dark), (rect(7.5, 6, 16, 22), dark), (rect(-15, 62, -7.5, 84), dark),
                (rect(12, 110, 30, 124), dark)]
    b.floors(lambda f: ('Stone', way if 'a' in f else old), band=0.8, edge=dark, step=dark, skirt='Stone_b3a78d_runs', below=-14, patches=patches)
    base = lambda z: 2.6 * smooth(-66, -52, z) + 2.6 * smooth(36, 50, z)
    line(b, 0, -140, 0, 2 * W - 1.6, 0)
    line(b, 0, 112, 0, 40, 5.2, goal=True)
    starts(b, 0, -140, 0, 4, 7)
    route(b, [(0, -140), (0, -66), (0, -52), (0, 36), (0, 50), (0, 112)])
    # the sides: a low wall, and behind it the colonnades on their steps
    for q in (-1, 1):
        for a, c, y in ((-178, -66, 0.0), (-52, 36, 2.6), (50, 96, 5.2)):
            b.wall([(q * (W - 0.45), a), (q * (W - 0.45), c)], y, 0.85, 0.8, marble, 'Concrete_dcd2be', 'low')
        for z0, z1, y0, y1 in ((-66, -52, 0, 2.6), (36, 50, 2.6, 5.2)):
            b.wall([(q * (W - 0.45), z0), (q * (W - 0.45), z1)], lambda p: y0 + (y1 - y0) * (p[1] - z0) / (z1 - z0), 0.85, 0.8, marble, 'Concrete_dcd2be', 'low')
        b.wall([(q * (W - 0.45), 95.5), (q * 33.4, 107.6), (q * 33.4, 139.5)], 5.2, 0.85, 0.8, marble, 'Concrete_dcd2be', 'low')
        shut(b, [(q * (W + 0.1), -179), (q * (W + 0.1), 96), (q * 34.1, 108), (q * 34.1, 141)], 0, 24)
        rnd = b.random
        last = None
        for k in range(23):
            z = -172 + k * 11.6
            y = base(z)
            if -68 < z < -50 or 34 < z < 52 or z > 92:
                last = None
                continue
            x = q * (W + 3.2)
            b.box('DECO_steps__' + 'Concrete_c6baa2_runs', x, y - 5, z, 5.0, 5.5, 11.6)
            fate = rnd.random()
            whole = fate > 0.36
            column(b, x, z, y + 0.5, 11.5, 1.05, marble, None if whole else rnd.uniform(0.18, 0.7), 'DECO')
            if whole and last is not None:
                b.box('DECO_beams__Concrete_cbbfa8_runs', x, y + 12.0, (z + last) / 2, 2.5, 1.5, 11.7, bottom=True)
                b.box('DECO_frieze__Paint_2f5f86', x, y + 13.5, (z + last) / 2, 2.56, 0.5, 11.7)
                b.box('DECO_frieze__Paint_a8452f', x, y + 14.0, (z + last) / 2, 2.62, 0.16, 11.7)
                b.box('DECO_beams__Concrete_cbbfa8_runs', x, y + 14.16, (z + last) / 2, 3.2, 0.5, 11.9, bottom=True)
            last = z if whole else None
    shut(b, [(-W, -178.4), (W, -178.4)], 0, 24)
    b.wall([(-W, -177.6), (W, -177.6)], 0, 2.4, 1.2, marble, 'Concrete_dcd2be', 'low')
    shut(b, [(-34, 140.3), (34, 140.3)], 5, 24)
    # what lies and stands in the way
    for x, z, yaw, long in ((-9, -108, 64, 5.5), (10.5, -86, 20, 4.6), (4.5, -36, 78, 6.0), (-11.5, 8, 30, 4.4), (11.5, 27, 84, 5.0), (-5.0, 72, 70, 5.6), (20, 121, 35, 5.5)):
        drum(b, x, z, yaw, long, 1.05, marble)
    for x, z, yaw, m in ((5.5, -117, 200, 0), (-4.5, -80, 24, 1), (-10.5, -40, 195, 3), (10, -18, 340, 2), (1.5, 4, 172, 1), (-10.8, 30, 12, 0), (9.5, 62, 205, 2), (-22, 116, 130, 3), (13, 88, 8, 1)):
        wreck(b, x, z, yaw, m)
    for x, z, yaw, p in ((-12, -124, 10, 0), (12.2, -104, 350, 1), (0.5, -94, 0, 2), (-12.5, -72, 20, 1), (12.4, -44, 350, 0), (-3.5, -20, 10, 1), (-12.4, -2, 0, 0), (6.5, 16, 355, 2), (-12, 58, 10, 1), (0.5, 84, 0, 0),
                         (24, 110, 330, 2)):
        warrior(b, x, z, yaw, p, kind='Concrete_bdb5a5')
    for z in (-136, -74, -46, 30, 54, 104):
        for q in (-1, 1):
            x = q * (15.0 if z < 100 else 24.5)
            brazier(b, x, z, kind='Concrete_cbbfa8', lamp=z in (-46, 104) and q > 0)
    # her temple
    y = 5.2
    for k in range(5):
        b.box('SOLID_steps__Concrete_d3c8b2_runs', 0, y - 1 + k * 0.9, 178 + k * 1.0, 92 - k * 2.2, 1.9, 78 - k * 2.0)
    top = y + 4.5
    b.box('DECO_steps__Concrete_c6baa2_runs', 0, top, 172, 36, 2.6, 32, taper=0.05)
    b.box('DECO_steps__Concrete_d3c8b2_runs', 0, top + 2.6, 172, 31, 2.2, 28, taper=0.04)
    for q in (-1, 1):
        for k, z in enumerate((149, 162, 175, 188, 201)):
            for j, x in enumerate((26.5, 38)):
                whole = (k + j + (q > 0)) % 4 != 1
                column(b, q * x, z, top, 21, 1.75, marble, None if whole else 0.25 + 0.1 * k, 'DECO')
        b.box('DECO_beams__Concrete_cbbfa8_runs', q * 38, top + 21, 181.5 if q > 0 else 188, 4.2, 3.0, 43 if q > 0 else 30, bottom=True)
        b.box('DECO_beams__Concrete_cbbfa8_runs', q * 26.5, top + 21, 194 if q > 0 else 168, 4.2, 3.0, 17 if q > 0 else 17, bottom=True)
    for x in (-15, -3.8, 7.5, 18.5):
        column(b, x, 208, top, 21, 1.75, marble, None if x < 0 else 0.55, 'DECO')
    b.box('DECO_beams__Concrete_cbbfa8_runs', -20, top + 21, 208, 40, 3.0, 4.2, bottom=True)
    b.solid('DECO_beams__Concrete_cbbfa8_runs', [[(-42, top + 24, e), (0, top + 24, e), (0, top + 31, e), (-4, top + 32.5, e)][::1] for e in (206, 210)]
            + [[(-42, top + 24, 206), (-4, top + 32.5, 206), (-4, top + 32.5, 210), (-42, top + 24, 210)], [(0, top + 24, 206), (0, top + 31, 206), (0, top + 31, 210), (0, top + 24, 210)],
               [(0, top + 31, 206), (-4, top + 32.5, 206), (-4, top + 32.5, 210), (0, top + 31, 210)]])
    for x, z, yaw, long in ((16, 146, 70, 8), (-20, 145.5, 100, 7)):
        drum(b, x, z, yaw, long, 1.7, marble, y + 2.7, 'DECO')
    # the headland: pines and scrub up to the left, cliffs to the sea on the right
    def coast(z):
        return 46 + 20 * fbm(0, z, 90, 3) + 26 * smooth(120, 260, z) + 9 * fbm(4, z, 24, 9)

    def ground(x, z):
        y = base(min(z, 130)) + 0.7 * fbm(x, z, 14, 2) - 0.9
        by = abs(x) - (W + 5)
        if by < 0 or (abs(x) < 50 and 90 < z < 222):
            by = 0
        if x < 0:
            y += 52 * smooth(12, 190, by) * (0.75 + 0.6 * fbm(x, z, 80, 6)) + 5 * smooth(0, 30, by) * fbm(x, z, 26, 8)
        out = max(x - coast(z), -z - 214 + 24 * fbm(x, 0, 60, 5), z - 262 - 26 * fbm(x, 3, 70, 1), -x - 330)
        y -= (y - FAR + 7) * smooth(-4, 21, out) ** 0.8
        return y if out < 60 else None
    b.land(ground, 'Turf_8b8a50', 420, 6.0, steep='Cliff_bfae90', steep_at=0.78, hole=lambda x, z: abs(x) < W - 3 and -174 < z < 128)
    sea(b, FAR, 1700, 12)
    for x, z, r, h in ((118, 60, 15, 30), (150, 10, 10, 19), (104, 190, 12, 26), (175, 150, 20, 34)):
        for k in range(3):
            stone(b, 'DECO_stacks__Cliff_bfae90_cap8b8a50', x + k * r * 0.6 - r * 0.5, FAR + h * 0.15, z + (k % 2) * r * 0.5, r * (1 - 0.2 * k), h / r * (0.75 - 0.12 * k), x + k, 12)
    isle = lambda x, z: FAR - 6 + 95 * smooth(210, 30, math.dist((x * 0.6, z), (390, 330))) * (0.7 + 0.7 * fbm(x, z, 70, 12))
    rows = [[(x, isle(x, z), z) for x in range(330, 1030, 34)] for z in range(90, 580, 30)]
    for r0, r1 in zip(rows, rows[1:]):
        for i in range(len(r0) - 1):
            f = [r0[i], r1[i], r1[i + 1], r0[i + 1]]
            if max(p[1] for p in f) > FAR - 2:
                b.solid('DECO_land_isle__Cliff_a79c84_cap7d8250', [f], (f[0][0], -999, f[0][2]))
    rnd = b.random
    for k in range(34):                                                                            # a white town across the water
        x, z = 455 + rnd.uniform(-38, 60), 235 + rnd.uniform(-60, 90)
        y = isle(x, z)
        if y > FAR + 5:
            w, h = rnd.uniform(8, 13), rnd.uniform(6, 11)
            b.box('DECO_city__Plaster_ece6da', x, y - 6, z, w, h + 6, rnd.uniform(8, 12), rnd.uniform(-20, 20))
    near = lambda x, z: abs(x) > W + 9 and not (abs(x) < 50 and z > 90) and -250 < z < 260
    b.scatter(['Art/Flora/StreetTree_Umbrella', 'Art/Drift/PassGenerated/Vegetation/Pine0', 'Art/Flora/StreetTree_Umbrella'], 44,
              lambda x, z: near(x, z) and x < -28 and (ground(x, z) or -99) > -2, ground, 9, (1.3, 2.3), 300)
    b.scatter(['Art/Flora/Bush_Wide', 'Art/Flora/Plants/DryBush', 'Art/Flora/Bush_Round'], 46, lambda x, z: near(x, z) and (ground(x, z) or -99) > -3, ground, 5, (1.0, 1.9), 190)
    for k in range(22):
        z, q = -168 + k * 12.3, 1 if k % 2 else -1
        if z < 84:
            b.prop('Art/Flora/Bush_Flowering', q * (W + 7.2), base(z) - 0.7, z, None, rnd.uniform(1.3, 1.9))
    for x, z, s in ((-30, -120, 2.4), (-27.5, -60, 1.8), (-31, 12, 2.6), (-28, 66, 2.0), (28, -70, 1.7), (29, 20, 2.1), (-29, -165, 2.2), (30, -150, 1.9)):
        b.prop('TrackGen/Biomes/Rocks/Rock1_Base', x, ground(x, z) - 0.3, z, None, s)
    b.roads(7.5, 2.5, reach=185)
    medusa(b, 0, top + 4.6, 172, 180, 13.0, 'MedusaMarble_c9c0ac')
    b.air = dict(style='GoldenHour', sun=[21, 38, 0], sunColour='FFD3A0', sunPower=1.75, fog='C9BBA8', haze=0.0011, sky='4F86BC', above='93A6C2', side='C9B69C', under='6A6152', reach=520)
    b.water_look = dict(shallow='2E8A93', deep='0E3F55', clarity=1.3, ripple=0.4, foam=0.5, wave=0.4)


# --- the grotto ---------------------------------------------------------------------------------------------------------------------

def grotto(b):
    """A causeway winds over the water of a drowned sanctuary under rock that has fallen in here and there: daylight comes down where it has."""
    H, SEA = 9.5, -1.5
    path = rounded([(-26, -152), (-26, -112), (30, -72), (-30, -18), (28, 34), (0, 66), (0, 100)], 24, 8)
    left, right = moved(path, H, False), moved(path, -H, False)
    old, new, wet = 'Paver_8f9284', 'Slab_9a9a8c', 'Paver_7c8176'
    b.lay([dict(poly=left + right[::-1], y=0), dict(circle=[0, 104, 26], y=0), dict(circle=[-26, -143, 20], y=0)])
    patches = [([(x + 9 * math.cos(t), z + 9 * math.sin(t)) for t in [i * math.pi / 8 for i in range(16)]], new) for x, z in ((21, -72), (-20, -20), (18, 32), (0, 104))]
    patches += [([(x + 4 * math.cos(t), z + 3.3 * math.sin(t)) for t in [i * math.pi / 5 for i in range(10)]], wet) for x, z in ((-22, -126), (0, -92), (4, -50), (2, 6), (4, 62), (12, 110), (-29, -101))]
    b.floors(lambda f: ('Stone', old), band=0.7, edge=new, skirt='Stone_6f7468', below=-9, patches=patches)
    line(b, -26, -124, 0, 17.4, 0)
    line(b, 0, 96, 0, 30, 0, goal=True)
    starts(b, -26, -124, 0, 1, 4, 4.6)
    starts(b, -26, -130.6, 0, 4, 5, 4.4, 6.0)
    i0 = next(i for i, p in enumerate(path) if p[1] > -124)
    route(b, [(-26, -124)] + [p for p in path[i0:] if p[1] < 94] + [(0, 96)])
    # the sides: a worn wall, open in places where the blocks went into the water
    gaps = [(34, -78, 5), (-34, -10, 5), (30, 42, 5), (6, -46, 4), (-10, 14, 4)]
    on = lambda p: b.ground.at(p) is not None
    free = lambda run: [p for p in run if not any(math.dist(p, c[:2]) < c[2] - 0.3 for c in ((0, 104, 26), (-26, -143, 20)))]
    for side in (moved(path, H - 0.5, False), moved(path, 0.5 - H, False)):
        curb(b, free(walk(side, 2.5)), 0, 0.8, 0.9, 'Stone_8a8d7f', 'Concrete_9c9d90', gaps, rough=0.14)
    arc = lambda x, z, r, a0, a1: [(x + r * math.sin(math.radians(a)), z + r * math.cos(math.radians(a))) for a in range(a0, a1 + 1, 6)]
    curb(b, arc(0, 104, 25.4, -156, 156), 0, 0.8, 0.9, 'Stone_8a8d7f', 'Concrete_9c9d90')
    curb(b, arc(-26, -143, 19.4, 30, 330), 0, 0.8, 0.9, 'Stone_8a8d7f', 'Concrete_9c9d90')
    shut(b, arc(0, 104, 26.2, -158, 158), 0, 18)
    shut(b, arc(-26, -143, 20.2, 30, 330), 0, 18)
    # what stands on it
    stoneware, moss = 'Concrete_9ea092', 'Concrete_969c84_cap5f7a45'
    for d, e, yaw, m in ((38, 4.6, 200, 0), (62, -4.8, 15, 1), (88, 3.4, 30, 2), (108, -5, 185, 3), (128, 4.8, 340, 1), (150, -3.5, 20, 0), (176, 4.5, 200, 2), (203, -4.6, 350, 3), (228, 4.4, 25, 1), (246, -4.8, 170, 0),
                         (272, 4.6, 10, 2), (300, -4.5, 200, 3)):
        x, z, h = along(path, d, e)
        if z < 92:
            wreck(b, x, z, h + yaw, m, kind=moss)
    for d, e, yaw, p in ((50, -4.5, 0, 1), (76, 5.6, 10, 0), (98, -1, 0, 2), (118, 2.5, 0, 1), (140, -5.5, 20, 0), (163, 1, 0, 2), (190, -1.2, 0, 1), (215, 5.5, 350, 0), (238, 0.5, 0, 2), (260, 1, 0, 1), (285, -5.4, 0, 0)):
        x, z, h = along(path, d, e)
        if z < 92:
            warrior(b, x, z, h + yaw, p, kind=stoneware)
    wreck(b, 15, 114, 210, 3, kind=moss)
    wreck(b, -17.5, 108, 20, 0, kind=moss)
    warrior(b, -5, 112, 0, 2, kind=stoneware)
    for k, (x, z) in enumerate([(-40, -130), (-12, -130)] + [along(path, d, e)[:2] for d, e in ((84, -7), (135, 7), (186, -7), (236, 7), (276, -7), (276, 7))] + [(-20, 117), (20, 117)]):
        brazier(b, x, z, kind=stoneware, lamp=k in (1, 6), power=40, reach=34)
    # the sanctuary under water: columns, some still holding their beams
    rnd = b.random
    def row(x0, z0, dx, dz, n, h):
        was = None
        for k in range(n):
            x, z = x0 + dx * k, z0 + dz * k
            if b.from_floor((x, z)) < 2.4:
                was = None
                continue
            whole = rnd.random() > 0.4
            column(b, x, z, -7.0, h + 7, 1.2, 'Concrete_9a9d90_runs', None if whole else rnd.uniform(0.5, 0.85), 'DECO', 0)
            if whole and was:
                m = ((x + was[0]) / 2, (z + was[1]) / 2)
                b.box('DECO_beams__Concrete_8f9285_runs', m[0], h, m[1], 2.6 if dx == 0 else abs(dx) + 1, 1.6, 2.6 if dz == 0 else abs(dz) + 1, bottom=True)
            was = (x, z) if whole else None
    row(-46, -96, 0, 12, 15, 13)
    row(46, -110, 0, 12, 16, 13)
    row(-12, -118, 12, 0, 4, 9)
    row(-4, -30, 0, 10, 3, 9)
    row(-16, 42, 0, 11, 4, 11)
    for x, z, yaw, m, t in ((-44, -60, 70, 1, 24), (38, -30, 200, 0, -18), (-14, 28, 120, 2, 14), (40, 66, 250, 3, 20), (8, -112, 150, 2, -12)):
        wreck(b, x, z, yaw, m, SEA - 0.9, moss, 'DECO', t, t * 0.6)
    # her: on a rock in the last of the water
    for k, (x, z, r) in enumerate(((0, 150, 17), (-14, 148, 11), (15, 151, 12), (-4, 139, 9), (9, 140, 8))):
        stone(b, 'DECO_rock__Cliff_74786c_cap5f7045', x, -3, z, r, 0.62, k + 4.0, 13)
    b.box('DECO_steps__Concrete_9ea092_runs', 0, 2, 151, 25, 6.5, 23, taper=0.06)
    # the cave
    sky = [(4, -98, 15), (-14, -6, 17), (24, 62, 14), (0, 128, 22)]
    Z0, Z1 = -182.0, 196.0
    def skin(u, t, out=0.0):
        z = Z0 + (Z1 - Z0) * u
        e = abs(2 * u - 1)
        w = (1 - e ** 7) ** 0.5 if e < 1 else 0
        a = math.pi * (-0.06 + 1.12 * t)
        n = fbm(math.cos(a) * 60 + 9, z + math.sin(a) * 70, 44, 3) * 17 + fbm(math.cos(a) * 60, z + math.sin(a) * 60, 15, 8) * 6
        rx, ry = (72 + n + out) * max(w, 0.02), (58 + n * 0.8 + out) * max(w, 0.02) ** 0.7
        return (-rx * math.cos(a), -10 + ry * max(0, math.sin(a)) ** 0.85 - (6 if math.sin(a) < 0 else 0), z)
    U, T = 66, 40
    P = [[skin(i / U, j / T) for j in range(T + 1)] for i in range(U + 1)]
    def rim(p):
        """The edge of a hole in the roof follows its ring."""
        for x, z, r in sky:
            d = math.dist((p[0], p[2]), (x, z))
            if p[1] > 24 and abs(d - r) < 3.4:
                k = r * (1 + 0.16 * fbm(p[0], p[2], 7, 2)) / d
                return x + (p[0] - x) * k, p[1], z + (p[2] - z) * k
        return p
    P = [[rim(p) for p in row] for row in P]
    for i in range(U):
        for j in range(T):
            f = [P[i][j], P[i + 1][j], P[i + 1][j + 1], P[i][j + 1]]
            c = tuple(sum(p[a] for p in f) / 4 for a in range(3))
            if c[1] > 26 and any(math.dist((c[0], c[2]), s[:2]) < s[2] for s in sky):
                continue
            far = (c[0] * 3, c[1] + (c[1] - 10) * 2 + 1, c[2] + (400 if c[2] > 150 else -400 if c[2] < -140 else 0))
            b.solid('DECO_cave_smooth_rock__MedusaCave_6c7066', [f], far)
    for k in range(70):                                                                            # teeth of rock, over and under
        u, t = rnd.uniform(0.06, 0.94), rnd.uniform(0.2, 0.8)
        x, y, z = skin(u, t, -1.5)
        if y < 24 or any(math.dist((x, z), s[:2]) < s[2] + 5 for s in sky) or (abs(x) < 22 and z > 100):
            continue
        r, h = rnd.uniform(1.4, 3.4), rnd.uniform(7, 19)
        b.lathe('DECO_teeth__MedusaCave_6c7066', x, y + 2, z, [(0, -h), (r * 0.3, -h * 0.6), (r * 0.62, -h * 0.25), (r * 1.5, 1.5)], 8)
        if b.from_floor((x, z)) > r + 3 and k % 2 and not (abs(x) < 26 and z > 118):
            b.lathe('DECO_teeth__MedusaCave_6c7066', x, -8, z, [(r * 1.7, 0), (r, 7.5), (r * 0.5, 10 + h * 0.3), (0, 12 + h * 0.45)], 8)
    for k in range(46):
        a = rnd.uniform(0, 6.28)
        x, z = 62 * math.cos(a) * rnd.uniform(0.35, 1), rnd.uniform(-160, 176)
        r = rnd.uniform(2.5, 7)
        if b.from_floor((x, z)) > r + 2.5 and not (abs(x) < 24 and z > 115):
            stone(b, 'DECO_rock__Cliff_74786c_cap5f7045', x, -4.5, z, r, 0.95, k, 9)
    b.land(lambda x, z: -7.5 + 2.2 * fbm(x, z, 22, 4), 'Sand_7fa79a', 200, 9, name='DECO_land_bed')
    b.water(SEA, 190, 0, 5)
    for s, p, c in zip(sky, (6500, 6500, 6000, 11000), ((1, 0.95, 0.82), (0.93, 0.98, 1), (1, 0.95, 0.82), (1, 0.97, 0.88))):
        b.lamp(s[0], 62, s[1] - (26 if s[1] > 120 else 0), c, p, 120, 90 if s[1] < 120 else 64, 0, 62)
    b.material('MedusaCave_6c7066', 'Art/Arenas/Medusa/MedusaCave')
    b.roads(4.4, 2.3, reach=170)
    medusa(b, 0, 8.4, 152, 180, 9.2, 'MedusaBronze_5d7f70')
    b.air = dict(style='Day', sun=[72, 20, 0], sunColour='DFF0EC', sunPower=0.16, fog='7FAFA8', haze=0.0036, sky='9CD2E4', above='A8D2CC', side='86B0A4', under='5F8A80', reach=420)
    b.water_look = dict(shallow='37B0A4', deep='0B4A55', clarity=3.2, ripple=0.2, foam=0.25)


# --- the garden ---------------------------------------------------------------------------------------------------------------------

def garden(b):
    """A palace garden on an island, gone wild: beds and pools to pick a way between, a theatre cut in the hill behind, and her on its stage."""
    W, FAR = 37.0, -24.0
    stone_, trim = 'Slab_cfc6ae', 'Concrete_cdc4ae_runs'
    b.lay([dict(poly=rect(-W, -172, W, 84), y=0), dict(circle=[0, 106, 34], y=0)])
    lawn, path, sand = 'Turf_6f8f45', 'Gravel_cdb98f', 'Gravel_c2ac80'
    beds, kinds = [], []
    rows = list(range(-112, 64, 22))
    for i, z in enumerate(rows):
        for x, w in (((-25, 15), (0, 16), (25, 15)) if i % 2 == 0 else ((-34.6, 4.5), (-12.5, 15), (12.5, 15), (34.6, 4.5))):
            beds.append((x, z, w, 9.5))
    patches = [(rect(x - w / 2, z - d / 2, x + w / 2, z + d / 2), lawn) for x, z, w, d in beds]
    patches += [*[(rect(a, -171, c, -134), k) for a, c, k in ((-W + 1, -25, stone_), (-25, -5, 'Paver_b9a582'), (-5, 5, 'Paver_a08a68'), (5, 25, 'Paver_b9a582'), (25, W - 1, stone_))], ([(33 * math.cos(t), 106 + 33 * math.sin(t)) for t in [i * math.pi / 16 for i in range(32)]], stone_)]
    b.floors(lambda f: ('Gravel', path), band=0.8, edge='Slab_b9af97', skirt='Stone_b3a78d_runs', below=-6, patches=patches)
    line(b, 0, -134, 0, 2 * W - 2, 0)
    line(b, 0, 88, 0, 50, 0, goal=True)
    starts(b, 0, -134, 0, 3, 9, 5.2, 7.4)
    route(b, [(0, -134), (0, 88)])
    hedge, moss = 'Turf_456b35', 'Concrete_a9a796_cap6a8445'
    def clipped(x, z, w, d, h=1.9):
        b.box(f'SOLID_hedges__{hedge}', x, -0.1, z, w, h - 0.35, d)
        b.box(f'SOLID_hedges__{hedge}', x, h - 0.45, z, w, 0.5, d, taper=0.05)
    def basin(x, z, w, d):
        for q in (-1, 1):
            b.box(f'SOLID_basins__{trim}', x + q * (w / 2 - 0.35), -0.1, z, 0.7, 0.85, d)
            b.box(f'SOLID_basins__{trim}', x, -0.1, z + q * (d / 2 - 0.35), w - 1.4, 0.85, 0.7)
        b.water(0.52, 0, name='main', poly=rect(x - w / 2 + 0.6, z - d / 2 + 0.6, x + w / 2 - 0.6, z + d / 2 - 0.6))
        b.box('DECO_basinbed__Slab_6f9a92', x, -0.1, z, w - 1.2, 0.2, d - 1.2)
        b.lathe(f'SOLID_basins__{trim}', x, 0.1, z, [(0.9, 0), (0.5, 0.5), (0.4, 1.5), (1.7, 2.1), (1.9, 2.4), (1.6, 2.35), (0, 2.1)], 14)
    rnd = b.random
    for n, (x, z, w, d) in enumerate(beds):
        kind = (n * 5 + n // 3) % 7
        if w < 6:
            clipped(x, z, w, d, 2.1)
        elif kind in (0, 4):
            basin(x, z, w - 1.5, d - 1.5)
        elif kind in (1, 5):
            for q in (-1, 1):
                clipped(x + q * (w / 2 - 1.1), z, 2.2, d)
            clipped(x, z + d / 2 - 1.1, w - 4.4, 2.2)
            wreck(b, x, z - 1.2, rnd.uniform(150, 210), n, kind=moss)
            b.prop('Art/Flora/StreetTree_Round', x + (w / 2 - 3.2) * (1 if n % 2 else -1), 0, z + d / 2 - 2.9, None, 0.95, (0.9, 4, 0.9))
        elif kind in (2,):
            clipped(x, z, w, 2.4)
            clipped(x, z, 2.4, d)
            for q in (-1, 1):
                warrior(b, x + q * w * 0.3, z - d * 0.3, rnd.uniform(-20, 20), (n + q) % 3, kind='Concrete_c2bcab', plinth=0.7)
        elif kind == 3:
            for q in (-1, 0, 1):
                column(b, x + q * w * 0.36, z, 0, 9, 0.8, trim, None if q != (n % 3 - 1) else 0.4)
            b.box('DECO_beams__Concrete_cbbfa8_runs', x - w * 0.18 * (1 if n % 3 == 2 else -1), 9, z, w * 0.5, 1.2, 2.0, bottom=True) if n % 3 != 1 else None
            clipped(x - w * 0.18, z, w * 0.3, 1.6, 1.4)
            clipped(x + w * 0.18, z, w * 0.3, 1.6, 1.4)
        else:
            clipped(x, z - d / 2 + 1.2, w, 2.4, 1.7)
            clipped(x, z + d / 2 - 1.2, w, 2.4, 1.7)
            b.prop('Art/Flora/StreetTree_Umbrella', x, 0, z, None, 1.15, (0.9, 4, 0.9))
            for q in (-1, 1):
                b.prop('Art/Flora/Bush_Flowering', x + q * w * 0.3, 0, z, None, 1.2)
    for x, z, yaw, m in ((-12, -124, 190, 0), (23, -123, 12, 1), (-31, -79, 200, 2), (24, -57, 330, 3), (-24, -12.5, 15, 1), (1, -35, 170, 2), (32, 9, 200, 0), (-1, 31, 10, 3), (-20, 66, 160, 1), (17, 69, 200, 2), (-18, 104, 150, 0)):
        wreck(b, x, z, yaw, m, kind=moss)
    for x, z, yaw, p in ((3, -123, 0, 1), (-25, -101, 10, 2), (12, -79, 350, 0), (0, -57, 0, 1), (-35, -35, 20, 0), (25, 9, 350, 2), (-25, 31, 0, 1), (4, 72, 0, 0), (21, 103, 340, 1), (-4, 112, 0, 2)):
        warrior(b, x, z, yaw, p, kind='Concrete_c2bcab')
    for z in (-166, -154, -142):                                                                   # either side of the cars at the start
        for q in (-1, 1):
            clipped(q * (W - 4.6), z, 5.6, 5.6, 1.1)
            b.prop('Art/Flora/StreetTree_Umbrella' if z == -154 else 'Art/Flora/Bush_Flowering', q * (W - 4.6), 0 if z == -154 else 0.7, z, None, 1.0 if z == -154 else 1.9, (0.9, 4, 0.9) if z == -154 else None)
    for z in (-130, -68, -2, 64):
        for q in (-1, 1):
            brazier(b, q * (W - 2.2), z, kind='Concrete_cdc4ae')
    for q in (-1, 1):
        brazier(b, q * 27, 120, kind='Concrete_cdc4ae', lamp=True)
        b.wall([(q * (W - 0.6), -171.5), (q * (W - 0.6), 84)], 0, 1.3, 1.0, trim, 'Concrete_d6cdb8', 'low')
        b.wall([(q * (W - 0.6), 83.6), (q * 27.5, 84.0)], 0, 1.3, 1.0, trim, 'Concrete_d6cdb8', 'low')
        for k in range(12):
            b.box(f'DECO_piers__{trim}', q * (W - 0.6), 0, -170 + k * 23, 1.7, 2.3, 1.7)
            b.ball(f'DECO_piers__{trim}', q * (W - 0.6), 2.95, -170 + k * 23, 0.75, 10)
        shut(b, [(q * W, -172), (q * W, 84.4), (q * 26, 84.4)], 0, 18)
    b.wall([(-W, -171.4), (W, -171.4)], 0, 1.3, 1.0, trim, 'Concrete_d6cdb8', 'low')
    shut(b, [(-W, -172), (W, -172)], 0, 18)
    ring = lambda r, a0=-100, a1=100, st=8: [(r * math.sin(math.radians(a)), 106 + r * math.cos(math.radians(a))) for a in range(a0, a1 + 1, st)]
    shut(b, ring(33.6, -132, 132, 6), 0, 20)
    # the theatre: tiers up the hill, a stair every so often, the stage in their middle
    tiers = 15
    for k in range(tiers):
        r, y = 34.5 + k * 2.6, 0.9 + k * 1.25
        A, B, C = ring(r, -112, 112, 7), ring(r + 2.6, -112, 112, 7), ring(r, -112, 112, 7)
        m = 'Concrete_cdc4ae_runs' if k % 5 else 'Concrete_b8ae97_runs'
        for (a, c, e, g) in zip(A, A[1:], B, B[1:]):
            if abs(a[0] + c[0]) / 2 < 20 and a[1] > 100:
                continue
            b.solid(f'DECO_tiers__{m}', [[(a[0], y, a[1]), (c[0], y, c[1]), (g[0], y, g[1]), (e[0], y, e[1])]], (a[0], -99, a[1]))
            b.solid(f'DECO_tiers__{m}', [[(a[0], y - 1.3, a[1]), (c[0], y - 1.3, c[1]), (c[0], y, c[1]), (a[0], y, a[1])]], (a[0] * 9, 0, 106 + (a[1] - 106) * 9))
    b.box('SOLID_steps__Concrete_c6baa2_runs', 0, -0.2, 154, 36, 5.2, 28)
    b.box('DECO_steps__Concrete_d3c8b2_runs', 0, 5.0, 155, 30, 4.0, 25, taper=0.05)
    for q in (-1, 1):
        for k, x in enumerate((21.5, 27)):
            column(b, q * x, 139 + k * 6, 0.2 if k == 0 else 4, 17, 1.3, trim, None if (q + k) % 2 else 0.6, 'DECO')
    # the island
    def ground(x, z):
        d = math.hypot(x / 1.0, (z + 8) / 1.55)
        rim = 128 + 26 * fbm(x, z, 70, 2) + 9 * fbm(x, z, 21, 7)
        y = -0.5 + 0.5 * fbm(x, z, 12, 3)
        r = math.hypot(x, z - 106)
        if r > 62 and z > 60:
            y += 19 * smooth(40, 78, r) * smooth(60, 110, z) + 3 * fbm(x, z, 30, 5)
        elif r > 34 and z > 92:
            return -3.0
        if abs(x) > 44:
            y += 5 * smooth(44, 90, abs(x)) * (0.5 + fbm(x, z, 40, 6)) * smooth(110, 40, z)
        y -= (y - FAR + 6) * smooth(-3, 17, d - rim) ** 0.8
        return y if d < rim + 60 else None
    b.land(ground, 'Turf_6c8a42', 300, 5.0, steep='Cliff_c9bda2', steep_at=0.76, hole=lambda x, z: abs(x) < W - 4 and -168 < z < 80)
    sea(b, FAR, 1700, 12)
    rows = lambda f, xs, zs: [[(x, f(x, z), z) for x in xs] for z in zs]
    for cx, cz, R, H, sd in ((-420, 420, 170, 90, 2), (520, 300, 210, 120, 5), (90, 760, 260, 130, 9), (-620, 60, 150, 70, 12)):
        f = lambda x, z: FAR - 8 + H * smooth(R, R * 0.12, math.dist((x, z), (cx, cz))) * (0.72 + 0.8 * fbm(x, z, 90, sd))
        g = rows(f, [cx - R + R * i / 7 for i in range(15)], [cz - R + R * i / 7 for i in range(15)])
        for r0, r1 in zip(g, g[1:]):
            for i in range(14):
                q = [r0[i], r1[i], r1[i + 1], r0[i + 1]]
                if max(p[1] for p in q) > FAR - 2:
                    b.solid('DECO_land_isles__Cliff_b3aa92_cap708a4a', [q], (q[0][0], -999, q[0][2]))
    out = lambda x, z: (abs(x) > W + 6 or z < -182 or z > 110) and not (z > 60 and math.hypot(x, z - 106) < 78) and (ground(x, z) or -99) > -2.5
    b.scatter(['Art/Flora/StreetTree_Umbrella', 'Art/Drift/PassGenerated/Vegetation/Pine1', 'Art/Flora/StreetTree_Umbrella', 'Art/Flora/StreetTree_Round'], 40, out, ground, 9, (1.2, 2.2), 215)
    b.scatter(['Art/Flora/Bush_Flowering', 'Art/Flora/Bush_Wide', 'Art/Flora/Bush_Round'], 42, out, ground, 5, (1.1, 2.0), 200)
    for z in range(-160, 80, 20):
        for q in (-1, 1):
            b.prop('Art/Flora/Plants/ShorePalmTall' if (z // 20) % 3 == 0 else 'Art/Flora/Bush_Wide', q * (W + 3.5), -0.5, z + rnd.uniform(-4, 4), None, rnd.uniform(1.1, 1.5))
    b.roads(7.0, 2.5, reach=180)
    medusa(b, 0, 9.0, 155, 180, 12.0, 'MedusaMoss_b9b49c')
    b.air = dict(style='Day', sun=[43, 32, 0], sunColour='FFF0D2', sunPower=1.6, fog='BFD2DA', haze=0.0010, sky='3E86C8', above='8FB4D2', side='C6C7B2', under='63664E', reach=520)
    b.water_look = dict(shallow='35A6A6', deep='0D5068', clarity=1.7, ripple=0.34, foam=0.5, wave=0.3)


# --- the canyon ---------------------------------------------------------------------------------------------------------------------

def canyon(b):
    """A cleft in red rock by moonlight, fires along it; it parts round an outcrop and opens on a city front cut in the cliff, her before it."""
    Z0, Z1, TOP = -190.0, 138.0, 40.0
    mid = lambda z: 7.5 * math.sin((z + 150) / 46.0) * smooth(70, 20, z) * smooth(-190, -140, z)
    half = lambda z: (12.0 + 6.0 * smooth(-136, -149, z) + 14.0 * smooth(-64, -46, z) * smooth(28, 6, z) + 20 * smooth(44, 72, z) + 2.0 * math.sin(z / 9.0) * smooth(-120, -90, z)) * max(0.0, 1 - ((-168 - z) / 20) ** 2 if z < -168 else 1) ** 0.5
    zs = [-188 + 4 * i for i in range(82)]
    left, right = [(mid(z) - half(z), z) for z in zs], [(mid(z) + half(z), z) for z in zs]
    C = (mid(-18) + 0.0, -18.0)
    isle = [(C[0] + 7.4 * (1 + 0.28 * math.sin(3 * t + 1)) * math.cos(t), C[1] + 23 * (1 + 0.12 * math.sin(2 * t)) * math.sin(t)) for t in [i * 2 * math.pi / 22 for i in range(22)]]
    b.lay([dict(poly=right + left[::-1], y=0, holes=[dict(poly=isle)])])
    sand, slab, packed = 'Sand_b98a5e', 'Paver_a5785a', 'Sand_a67750'
    court = rect(-30, 76, 30, 138)
    wheel = [(mid(z) - 5.0, z) for z in range(-180, -44, 6)] + [(mid(z) + 5.0, z) for z in range(-48, -184, -6)]
    b.floors(lambda f: ('Sand', sand), band=0.7, edge=packed, skirt='Strata_9a5a44', below=-3,
             patches=[(court, slab), (wheel, packed), ([(mid(z) - 5, z) for z in range(28, 76, 6)] + [(mid(z) + 5, z) for z in range(70, 24, -6)], packed)])
    line(b, mid(-146), -146, 0, 23, 0)
    line(b, 0, 82, 0, 2 * half(82) - 2, 0, goal=True)
    starts(b, 0, -146, 0, 5, 5, 4.35, 6.4)
    way = [(mid(z), z) for z in range(-146, 78, 8)] + [(0, 82)]
    # the line's middle runs over the outcrop: it only measures how far along a car is
    for p, q in zip(way, way[1:] + [(0, 90)]):
        b.point('route', p[0], 0, p[1], math.degrees(math.atan2(q[0] - p[0], q[1] - p[1])))
    # the walls: beds of rock that lean out as they rise, and the high ground behind
    ups = [-1.5, 1.2, 4, 7, 10.5, 15, 20, 25.5, 31, 36, TOP]
    def rock(edge, q):
        rows = []
        for i, (x, z) in enumerate(edge):
            row = []
            for k, u in enumerate(ups):
                ledge = 1.5 * ((k * 7) % 3) * 0.55
                n = fbm(x + q * 50, z + u * 0.6, 17, 3 + q) * 7 * smooth(0, 9, u) + fbm(z, u * 3, 6, 5 + q) * 1.3 * smooth(0, 5, u)
                row.append((x + q * (0.25 + 0.17 * max(u, 0) + ledge * smooth(3, 8, u) + max(-0.08 * u, n)), u + 2.2 * fbm(x, z, 26, k) * smooth(6, 16, u), z))
            lx, ly, lz = row[-1]
            for out, rise in ((8, 2.5), (24, 5), (60, 3), (130, 14), (260, 22)):
                row.append((lx + q * out, ly + rise * (0.5 + 1.3 * fbm(lx + q * out, lz, 50, 9)), lz + (lz - 0) * out / 420))
            rows.append(row)
        return rows
    for edge, q in ((left, -1), (right, 1)):
        g = rock(edge, q)
        for r0, r1 in zip(g, g[1:]):
            for k in range(len(r0) - 1):
                f = [r0[k], r1[k], r1[k + 1], r0[k + 1]]
                c = tuple(sum(p[a] for p in f) / 4 for a in range(3))
                part = ('SOLID_cliffs_smooth_low__MedusaCliff_a85f45' if k < 5 else 'DECO_cliffs_smooth_high__MedusaCliff_a85f45') if k < len(ups) - 1 else 'DECO_land_heights__Strata_9c6248_capb08058'
                b.solid(part, [f], (c[0] + q * 60, c[1] - 40, c[2]) if k < len(ups) - 1 else (c[0], -999, c[2]))
        shut(b, [(x + q * 0.6, z) for x, z in edge[::3]], 0, 22)
    # its blind end behind the start, and the front behind her
    end = left[0][1]
    shut(b, [(-26, end - 0.3), (26, end - 0.3)], 0, 22)
    back = lambda e, u: (e, u, end - 1.5 - 0.2 * u - 5 * fbm(e, u, 14, 2) * smooth(0, 8, u))
    for e in range(-24, 24, 6):
        for u0, u1 in zip(ups, ups[1:]):
            b.solid('DECO_cliffs_smooth_high__MedusaCliff_a85f45', [[back(e, u0), back(e + 6, u0), back(e + 6, u1), back(e, u1)]], (e, u0, end - 60))
    for x0 in range(-320, 320, 80):
        f = [(x0, TOP + 6, end - 8), (x0 + 80, TOP + 6, end - 8), (x0 + 80, TOP + 10, end - 300), (x0, TOP + 10, end - 300)]
        b.solid('DECO_land_heights__Strata_9c6248_capb08058', [f], (x0, -999, end))
    # the outcrop in its middle
    rows = []
    for k, (u, w) in enumerate(((-1, 1.02), (1.2, 1.0), (3.2, 0.9), (4.8, 0.96), (6.6, 0.74), (8.2, 0.7), (9.4, 0.36))):
        rows.append([(C[0] + (x - C[0]) * w * (1 + 0.16 * fbm(x, z + u * 5, 7, k)), u + 1.3 * fbm(x, z, 9, k) * (u > 2), C[1] + (z - C[1]) * w) for x, z in isle])
    for lo, hi in zip(rows, rows[1:]):
        for i in range(len(isle)):
            j = (i + 1) % len(isle)
            b.solid('SOLID_cliffs__MedusaCliff_a85f45', [[lo[i], hi[i], hi[j], lo[j]]], (C[0], lo[0][1], C[1]))
    b.solid('SOLID_cliffs__MedusaCliff_a85f45', [rows[-1]], (C[0], 0, C[1]))
    # the city front
    F, rose, trim = Z1 + 4, 'Strata_b06a50', 'Concrete_bd8064_runs'
    b.box('DECO_front__' + rose, 0, -2, F + 12, 150, 62, 20)
    b.box('DECO_front__' + rose, 0, 60, F + 13, 120, 9, 18, taper=0.12)
    shut(b, [(-40, 130), (40, 130)], 0, 22)
    b.box('SOLID_steps__' + trim, 0, -0.2, 137, 66, 1.6, 12)
    b.box('SOLID_steps__' + trim, 0, 1.4, 138.5, 64, 1.4, 9)
    for q in (-1, 1):
        for k, x in enumerate((15.5, 23, 30.5)):
            column(b, q * x, F + 0.6, 2.8, 19, 1.35, trim, None if not (q > 0 and k == 1) else 0.5, 'DECO')
            b.box('DECO_void__Void_0d0908', q * (x + 3.75), 2.8, F + 1.9, 3.6, 10, 0.4) if k < 2 else None
            column(b, q * x, F + 0.9, 29, 14, 1.0, trim, None, 'DECO')
        b.box('DECO_front__' + trim, q * 23, 21.8, F + 1, 21, 2.2, 4.4, bottom=True)
        b.box('DECO_front__' + trim, q * 23, 24, F + 1, 22.5, 0.9, 5.4, bottom=True)
        b.solid('DECO_front__' + trim, [[(q * 11.5, 24.9, e), (q * 34.5, 24.9, e), (q * 23, 29.6, e)] for e in (F - 0.6, F + 2.4)] + [[(q * 11.5, 24.9, F - 0.6), (q * 23, 29.6, F - 0.6), (q * 23, 29.6, F + 2.4), (q * 11.5, 24.9, F + 2.4)],
                [(q * 34.5, 24.9, F - 0.6), (q * 23, 29.6, F - 0.6), (q * 23, 29.6, F + 2.4), (q * 34.5, 24.9, F + 2.4)]])
        b.box('DECO_front__' + trim, q * 23, 43, F + 1, 20, 2.0, 4, bottom=True)
        b.box('DECO_front__' + trim, q * 23, 45, F + 1, 21.5, 0.9, 5, bottom=True)
        warrior(b, q * 36.5, F - 1, 180, 0, 2.6, 3.4, 'Concrete_b88468', 'DECO')
    N = 12
    arch = [(-10.5, 2)] + [(-10.5 * math.cos(math.pi * i / N), 30 + 10.5 * math.sin(math.pi * i / N)) for i in range(N + 1)] + [(10.5, 2)]
    b.solid('DECO_void__Void_140c0a', [[(x, y, F + 1.7) for x, y in arch]], (0, 20, F + 50))
    for (x0, y0), (x1, y1) in zip(arch, arch[1:]):
        k0, k1 = 1.18, 1.18
        out = lambda x, y: (x * 1.18, y if y < 30 else 30 + (y - 30) * 1.18)
        a, c = out(x0, y0), out(x1, y1)
        b.solid('DECO_front__' + trim, [[(x0, y0, F + 0.6), (x1, y1, F + 0.6), (c[0], c[1], F + 0.6), (a[0], a[1], F + 0.6)], [(x0, y0, F + 0.6), (x1, y1, F + 0.6), (x1, y1, F + 2), (x0, y0, F + 2)]], (0, 20, F + 30))
    b.box('SOLID_steps__' + trim, 0, -0.2, 123, 27, 8.5, 21, taper=0.05)
    shut(b, [(-14, 112), (14, 112)], 0, 20)
    # those who came before
    ware, rnd = 'Concrete_b0886e', b.random
    at = lambda z, e: (mid(z) + max(-half(z) + 1.9, min(half(z) - 1.9, e)), z)
    for z, e, yaw, m in ((-126, -7.5, 200, 0), (-112, 5.5, 20, 1), (-92, -4.5, 330, 2), (-74, 6, 190, 3), (-32, -20.5, 10, 1), (-9, 22, 170, 0), (11, -12, 200, 2), (40, 5, 20, 3), (54, -7, 160, 1), (72, 15, 210, 2), (98, -20, 130, 0), (104, 21, 220, 3)):
        wreck(b, *at(z, e), yaw, m, kind=ware)
    for z, e, yaw, p in ((-120, 2, 0, 1), (-102, -7.5, 10, 0), (-82, 1, 0, 2), (-62, -6.5, 15, 1), (-27, 21, 350, 0), (-12, -21, 10, 2), (28, 0, 0, 1), (48, 2, 350, 0), (64, -14, 10, 2), (92, 10, 350, 1), (96, -8, 0, 0)):
        warrior(b, *at(z, e), yaw, p, kind=ware)
    for k, (z, e) in enumerate(((-142, -12.5), (-142, 12.5), (-100, 9), (-66, 9.5), (-24, -22.5), (-40, 23), (5, 22), (17, -19), (44, 10), (44, -10), (80, -28), (80, 28), (106, -24), (106, 24))):
        x, _ = at(z, e)
        brazier(b, x, z, kind=ware, high=1.1, lamp=k in (0, 3, 5, 7, 9, 12, 13), power=75, reach=36)
    for x, z, s in ((-9.5, -84, 1.2), (30, 62, 1.8), (-29, 70, 1.6)):
        b.prop('TrackGen/Biomes/Rocks/Rock2_Base', x, -0.2, z, None, s)
    b.material('MedusaCliff_a85f45', 'Art/Arenas/Medusa/MedusaCliff')
    b.roads(4.8, 2.3, reach=200)
    medusa(b, 0, 8.3, 123, 180, 11.0, 'MedusaRose_c08a70')
    b.air = dict(style='Night', sun=[46, 28, 0], sunColour='93AEEA', sunPower=0.7, fog='2C3350', haze=0.0026, sky='141C3A', above='4A5A8C', side='5A4C5E', under='3A2A2C', reach=480)


MAPS = {'medusa_temple': temple, 'medusa_grotto': grotto, 'medusa_garden': garden, 'medusa_canyon': canyon}
