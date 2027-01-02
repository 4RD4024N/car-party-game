"""The gorgon's four places (RedLightMode): an avenue up to her temple over the sea, a flooded cave, an island garden before a theatre, a canyon by
night. She stands past the goal of each, a head thirty metres high that turns (HUB_head_, MedusaHead.py); those she caught before stand about.
Points: start, route (the way's middle, in order: start line first, goal last), nav. Flames (Fire) and lamps take her eyes' colour while she looks."""
import math
import MedusaHead
import RuinsKit as R
import SumoDetail as D
from SumoPlaces import At, box, smooth, fbm, sea, cone, tyre_marks
from SumoTower import beam, strip, rect
from SumoKit import moved, walk
from PartyKit import bars, shut, stone
from RuinsKit import hard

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


def stepped(b, kind, shapes, *at):
    """One that looked, in three steps of distance (LOD_wide.., PrototypeBuilder.StepPartyParts)."""
    b.stood = getattr(b, 'stood', 0) + 1
    for level, shape in enumerate(shapes):
        put(b, f'LOD_wide{b.stood}_{level}_statues__{kind}', shape, *at)


def warrior(b, x, z, yaw, pose, y=None, s=1.55, kind='Concrete_b3ada0', pre='SOLID', plinth=0.0):
    y = b.ground.at((x, z))[0] if y is None else y
    if plinth:
        if pre == 'SOLID':
            b.box('COL_plinths__none', x, y - 0.1, z, 1.7, plinth + 0.1, 1.9, yaw)
            b.box('COL_plinths__none', x, y + plinth, z, 1.95, 0.22, 2.15, yaw, bottom=True)
        for w, h0, h1 in ((0.2, -0.1, 0.14), (0.06, 0.14, 0.24), (-0.1, 0.24, plinth - 0.08), (0.06, plinth - 0.08, plinth), (0.25, plinth, plinth + 0.22)):
            b.box(f'DECO_plinths__{kind}', x, y + h0, z, 1.7 + w, h1 - h0, 1.9 + w, yaw, bottom=h0 > 0)
        y += plinth + 0.22
    if pre == 'SOLID':
        put(b, 'COL_statues__none', MedusaHead.person(pose), x, y, z, yaw, s)
    stepped(b, kind, MedusaHead.steps(MedusaHead.figure, pose), x, y, z, yaw, s)


def wreck(b, x, z, yaw, model=0, y=None, kind='Concrete_aaa598', pre='SOLID', tilt=0.0, roll=0.0):
    """A car of stone, sunk a little into the ground it has stood on for so long."""
    y = b.ground.at((x, z))[0] if y is None else y
    if pre == 'SOLID':
        put(b, 'COL_statues__none', MedusaHead.car(CARS[model % len(CARS)]), x, y - 0.07, z, yaw, 1.0, tilt, roll)
    stepped(b, kind, MedusaHead.steps(MedusaHead.stone_car, CARS[model % len(CARS)]), x, y - 0.07, z, yaw, 1.0, tilt, roll)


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


def column(b, x, z, y, h, r, kind, broken=None, pre='SOLID', yaw=0.0, n=12):
    """A Doric column on its block; broken: how much of it still stands (0..1). What is seen is RuinsKit's, what stops a car is drawn here."""
    R.column(b, x, z, y, h, r, kind, broken, 'DECO', yaw, n)
    if pre != 'SOLID':
        return
    o, part = At(b, x, y, z, yaw), 'COL_columns__none'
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
    R.drum(b, x, z, yaw, long, r, kind, y, n=12)
    if pre != 'SOLID':
        return
    o = At(b, x, y + r * 0.86, z, yaw)

    class Lying:
        def solid(_, part, faces, middle=None):
            o.solid(part, [[(p[0], p[2], p[1] - long / 2) for p in f] for f in faces], (middle[0], middle[2], middle[1] - long / 2) if middle else None)
    part = 'COL_columns__none'
    shaft(Lying(), part, [(r, 0, 0), (r * 0.96, long, 0)])
    n = 20
    o.solid(part, [[(r * (1.0 if i % 2 else 0.9) * math.cos(2 * math.pi * i / n), r * (1.0 if i % 2 else 0.9) * math.sin(2 * math.pi * i / n), -long / 2) for i in range(n)]], (0, 0, 0))


def brazier(b, x, z, y=None, high=1.5, kind='Concrete_a39c8d', lamp=False, pre='SOLID', power=42, reach=30):
    """A bronze bowl of fire on a block of stone: it burns her colour while she looks."""
    y = b.ground.at((x, z))[0] if y is None else y
    if pre == 'SOLID':
        b.box('COL_plinths__none', x, y - 0.2, z, 1.3, high + 0.2, 1.3, taper=0.1)
        b.box('COL_plinths__none', x, y + high, z, 1.45, 0.2, 1.45, bottom=True)
        b.lathe('COL_bowls__none', x, y + high + 0.2, z, [(0.5, 0), (0.28, 0.16), (0.34, 0.34), (0.92, 0.72), (1.12, 1.06), (1.0, 1.06), (0.5, 0.86), (0, 0.84)], 12)
    R.bowl(b, x, z, y, high, kind)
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


def line(b, x, z, yaw, wide, y, goal=False, on='c6b998'):
    """Laid across the way in marble: one band at the start, two rows of light and dark at the goal."""
    o = At(b, x, 0, z, yaw)
    at = lambda e, u: (lambda p: (p[0], p[2]))(o.p((e, 0, u)))
    if not goal:
        strip(b, D.worn(IVORY, on), at(-wide / 2, 0), at(wide / 2, 0), 0.9, y + 0.025)
        strip(b, D.worn(INK, on), at(-wide / 2, -0.75), at(wide / 2, -0.75), 0.3, y + 0.025)
        return
    n = round(wide / 1.8)
    light, dark = D.worn(IVORY, on), D.worn(INK, on)
    for row in range(2):
        for k in range(n):
            a, c = -wide / 2 + wide * k / n, -wide / 2 + wide * (k + 1) / n
            strip(b, dark if (k + row) % 2 else light, at(a, row * 1.8), at(c, row * 1.8), 1.8, y + 0.025)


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

def finer(b):
    """Edges taken off, round things round, rock that breaks: as the sumo's maps and the track kit have it (SumoKit.edge, .finish)."""
    b.bevel, b.round, b.crag, b.square = 0.06, 40, 36, ('DECO_bars', 'DECO_bands', 'DECO_city', 'DECO_dowels', 'DECO_trim', 'DECO_land_tiers')


def temple(b):
    """Three terraces up a headland, a colonnade either side, the sea far down to the right; her temple fell in round her."""
    finer(b)
    W, FAR = 17.0, -42.0
    marble, old, white = 'Concrete_d9d1c0_runs', 'Slab_cfc4ac', 'Concrete_e4ddcf'
    levels = [(-178, -66, 0.0), (-52, 36, 2.6), (50, 96, 5.2)]
    court = [(-W, 96), (W, 96), (34, 108), (34, 140), (-34, 140), (-34, 108)]
    b.lay([dict(poly=rect(-W, a, W, c), y=y) for a, c, y in levels] + [dict(poly=court, y=5.2)],
          [dict(a=[0, -66], b=[0, -52], width=2 * W, y0=0, y1=2.6), dict(a=[0, 36], b=[0, 50], width=2 * W, y0=2.6, y1=5.2)])
    base = lambda z: 2.6 * smooth(-66, -52, z) + 2.6 * smooth(36, 50, z)
    flat = lambda z: 2.6 * max(0, min(1, (z + 66) / 14)) + 2.6 * max(0, min(1, (z - 36) / 14))
    # paved: a road of worn slabs up the middle, broad pale ones beside it, grass where some are gone
    chance = R.rng(b, 'paving')
    way, side, seam = ['Slab_b9a884', 'Slab_c4b594', 'Slab_ac9b78'], ['Slab_d3c9b2', 'Slab_c9bda3', 'Slab_ddd4c0'], 'Gravel_8d7f5c'
    grown = ['Turf_8c9150', 'Gravel_a3946c']
    patches = []
    for a, c in ((-177.1, -66.2), (-51.1, 35.1), (50.9, 139)):
        patches += R.courses(lambda s, e: (e, a + s), c - a, 13.0, (1.9, 2.2), way, chance, 0.0)
        patches.append((rect(-6.5, a, 6.5, c), seam))
        for q in (-1, 1):
            worn = lambda x, z: 0.05 + 0.22 * smooth(0.1, 0.5, fbm(x, z, 15, 5))
            patches += R.courses(lambda s, e: (q * (11.35 + e), a + s), min(c, 96) - a, 9.6, (2.5, 2.5), side, chance, worn, fill=grown)
            patches.append((rect(6.55, a, 16.15, min(c, 96)) if q > 0 else rect(-16.15, a, -6.55, min(c, 96)), seam))
    for q in (-1, 1):
        patches += R.courses(lambda s, e: (q * (20 + e), 96.4 + s), 42.8, 26.6, (2.6, 2.7), side, chance, 0.07, fill=grown, keep=lambda x, z: bool(b.ground.at((x, z))) and z > 98.5 + (abs(x) - 17) * 0.72)
    b.floors(lambda f: ('Stone', way[1] if 'a' in f else old), band=0.8, edge=side[1], step=side[1], skirt='Stone_b3a78d_runs', below=-14, patches=patches)
    for z0, y0 in ((-66, 0), (36, 2.6)):                                                          # the two slopes: the same slabs, laid on
        for four, tone in R.courses(lambda s, e: (e, z0 + 0.1 + s), 13.8, 2 * W - 2.2, (1.75, 2.2), way, chance, 0.0, joint=0.1):
            b.solid(f'DECO_lines_slabs__{tone}', [[(x, y0 + 2.6 * (z - z0) / 14 + 0.018, z) for x, z in four]], (0, -99, z0))
    R.cracks(b, chance, 26)
    R.ruts(b, [(0, -172), (0.6, -110), (-0.5, -60), (0.4, 0), (0, 60), (0, 126)], lambda p: flat(p[1]), 1.6, 0.34, 0.42)
    line(b, 0, -140, 0, 2 * W - 1.6, 0)
    line(b, 0, 112, 0, 40, 5.2, goal=True)
    starts(b, 0, -140, 0, 4, 7)
    route(b, [(0, -140), (0, -66), (0, -52), (0, 36), (0, 50), (0, 112)])
    # the sides: a low wall, and behind it the colonnades on their steps
    seen = R.rng(b, 'seen')
    for q in (-1, 1):
        for a, c, y in ((-178, -66, 0.0), (-52, 36, 2.6), (50, 96, 5.2)):
            b.wall([(q * (W - 0.45), a), (q * (W - 0.45), c)], y, 0.85, 0.8, marble, white, 'low')
            for z in range(int(a) + 4, int(c), 8):                                                 # a pier every eight metres
                b.box(f'DECO_piers__{marble}', q * (W - 0.45), y - 0.1, z, 1.0, 1.2, 1.3)
                b.box(f'DECO_piers__{white}', q * (W - 0.45), y + 1.08, z, 1.16, 0.16, 1.46, bottom=True)
        for z0, z1, y0, y1 in ((-66, -52, 0, 2.6), (36, 50, 2.6, 5.2)):
            b.wall([(q * (W - 0.45), z0), (q * (W - 0.45), z1)], lambda p: y0 + (y1 - y0) * (p[1] - z0) / (z1 - z0), 0.85, 0.8, marble, white, 'low')
        b.wall([(q * (W - 0.45), 95.5), (q * 33.4, 107.6), (q * 33.4, 139.5)], 5.2, 0.85, 0.8, marble, white, 'low')
        shut(b, [(q * (W + 0.1), -179), (q * (W + 0.1), 96), (q * 34.1, 108), (q * 34.1, 141)], 0, 24)
        rnd = b.random
        x, run = q * (W + 3.2), []
        def over(run):
            """What is left of the roof's edge over a run of whole columns."""
            if len(run) > 1:
                o = At(b, x, base(run[0]) + 12.0, (run[0] + run[-1]) / 2, 90)
                R.entablature(o, -(run[-1] - run[0]) / 2 - 1.3, (run[-1] - run[0]) / 2 + 1.3, 0, 2.3, 'Concrete_d2c8b4_runs', 0.82)
        for k in range(23):
            z = -172 + k * 11.6
            y = base(z)
            if -68 < z < -50 or 34 < z < 52 or z > 92:
                over(run)
                run = []
                continue
            b.box('DECO_steps__Concrete_c9bea8_runs', x, y - 5, z, 5.0, 5.5, 11.6)
            b.box('DECO_steps__Concrete_c9bea8_runs', x, y - 5, z, 6.2, 5.16, 11.6)
            fate = rnd.random()
            whole = fate > 0.36
            column(b, x, z, y + 0.5, 11.5, 1.05, marble, None if whole else rnd.uniform(0.18, 0.7), 'DECO')
            if run and base(run[-1]) != y:
                over(run)
                run = []
            if whole:
                run.append(z)
            else:
                over(run)
                run = []
                R.rubble(b, f'DECO_rubble__{marble}', x + q * 2.0, z + seen.uniform(-3, 3), y + 0.2, 4, 2.6, (0.35, 0.95), seen)
                if seen.random() < 0.6:
                    R.drum(b, x + q * 4.6, z + seen.uniform(-3, 3), seen.uniform(-30, 30), seen.uniform(2.5, 5), 1.0, marble, y - 0.3)
        over(run)
    shut(b, [(-W, -178.4), (W, -178.4)], 0, 24)
    b.wall([(-W, -177.6), (W, -177.6)], 0, 2.4, 1.2, marble, white, 'low')
    shut(b, [(-34, 140.3), (34, 140.3)], 5, 24)
    # what lies and stands in the way
    for x, z, yaw, long in ((-9, -108, 64, 5.5), (10.5, -86, 20, 4.6), (4.5, -36, 78, 6.0), (-11.5, 8, 30, 4.4), (11.5, 27, 84, 5.0), (-5.0, 72, 70, 5.6), (20, 121, 35, 5.5)):
        drum(b, x, z, yaw, long, 1.05, marble)
    for x, z, yaw, m in ((5.5, -117, 200, 0), (-4.5, -80, 24, 1), (-10.5, -40, 195, 3), (10, -18, 340, 2), (1.5, 4, 172, 1), (-10.8, 30, 12, 0), (9.5, 62, 205, 2), (-22, 116, 130, 3), (13, 88, 8, 1)):
        wreck(b, x, z, yaw, m, kind='Concrete_a8a59c')
    for x, z, yaw, p in ((-12, -124, 10, 0), (12.2, -104, 350, 1), (0.5, -94, 0, 2), (-12.5, -72, 20, 1), (12.4, -44, 350, 0), (-3.5, -20, 10, 1), (-12.4, -2, 0, 0), (6.5, 16, 355, 2), (-12, 58, 10, 1), (0.5, 84, 0, 0),
                         (24, 110, 330, 2)):
        warrior(b, x, z, yaw, p, kind='Concrete_a8a59c')
    for z in (-136, -74, -46, 30, 54, 104):
        for q in (-1, 1):
            x = q * (15.0 if z < 100 else 24.5)
            brazier(b, x, z, kind='Concrete_d2c8b4', lamp=z in (-46, 104) and q > 0)
    # her temple
    y = 5.2
    for k in range(5):
        b.box('SOLID_steps__Concrete_d3c8b2_runs', 0, y - 1 + k * 0.9, 178 + k * 1.0, 92 - k * 2.2, 1.9, 78 - k * 2.0)
    top = y + 4.5
    pedestal(b, 0, top, 172, 36, 32, 4.8, marble, white, 'Paint_2f5f86')
    for q in (-1, 1):
        for k, z in enumerate((149, 162, 175, 188, 201)):
            for j, x in enumerate((26.5, 38)):
                whole = (k + j + (q > 0)) % 4 != 1
                column(b, q * x, z, top, 21, 1.75, marble, None if whole else 0.25 + 0.1 * k, 'DECO', n=15)
                if not whole:
                    R.rubble(b, f'DECO_rubble__{marble}', q * (x + 2), z + 2, top, 6, 4.5, (0.6, 1.7), seen)
        for x, z, w in ((38, 181.5 if q > 0 else 188, 43 if q > 0 else 30), (26.5, 194 if q > 0 else 168, 17)):
            R.entablature(At(b, q * x, top + 21, z, 90), -w / 2, w / 2, 0, 3.9, 'Concrete_d2c8b4_runs', 1.5)
    for x in (-15, -3.8, 7.5, 18.5):
        column(b, x, 208, top, 21, 1.75, marble, None if x < 0 else 0.55, 'DECO', n=15)
    o = At(b, -20.5, top + 21, 208, 0)
    R.entablature(o, -21.5, 21.5, 0, 3.9, 'Concrete_d2c8b4_runs', 1.5)
    # half of a gable over it, its slope still edged
    gable = [(-20.5, 4.6), (17.5, 4.6), (18.6, 7.4), (15.8, 9.3), (17.0, 11.6), (14.5, 12.9)]
    for e in (-1.2, 1.2):
        o.solid('DECO_beams__Concrete_d2c8b4_runs', [[(x, u, e) for x, u in gable]], (0, 8, 0))
    o.solid('DECO_beams__Concrete_d2c8b4_runs', [[(*gable[i], -1.2), (*gable[i + 1], -1.2), (*gable[i + 1], 1.2), (*gable[i], 1.2)] for i in range(1, 5)], (0, 7, 0))
    beam(b, 'DECO_bands__Paint_a8452f', o.p((-22.5, 4.7, 0)), o.p((15.4, 13.5, 0)), 1.1)
    for e in (-1.5, 1.5):
        beam(b, f'DECO_beams__{white}', o.p((-22.9, 5.3, e)), o.p((15.6, 14.1, e)), 1.5)
    for x, z, yaw, long in ((16, 146, 70, 8), (-20, 145.5, 100, 7)):
        R.drum(b, x, z, yaw, long, 1.7, marble, y + 2.7, n=18)
    # the headland: pines and scrub up to the left, cliffs to the sea on the right
    def coast(z):
        return 46 + 20 * fbm(0, z, 90, 3) + 26 * smooth(120, 260, z) + 9 * fbm(4, z, 24, 9)

    def ground(x, z):
        y = base(min(z, 130)) + 0.7 * fbm(x, z, 14, 2) - 0.9
        by = abs(x) - (W + 5)
        if by < 0 or (abs(x) < 50 and 90 < z < 222):
            by = 0
        if x < 0:
            rise = 52 * smooth(12, 190, by) * (0.75 + 0.6 * fbm(x, z, 80, 6)) + 5 * smooth(0, 30, by) * fbm(x, z, 26, 8)
            # the hill breaks into ledges of pale rock
            y += rise + (D.ledges(rise, 3, 9.5, x, z, 0.62, 0.75) - rise) * smooth(5, 14, rise)
        out = max(x - coast(z), -z - 214 + 24 * fbm(x, 0, 60, 5), z - 262 - 26 * fbm(x, 3, 70, 1), -x - 330)
        out += D.buttress(x, z, 30, 6) * 0.8 * smooth(-16, 0, out)
        down = (y - FAR + 7) * smooth(-4, 21, out) ** 0.8
        low = y - down
        y = low + (D.ledges(low, FAR, 11.0, x, z, 0.5, 0.8) - low) * smooth(1, 6, down) * smooth(FAR - 4, FAR + 4, low)
        return y if out < 60 else None
    b.land(ground, 'Turf_7f8a44', 420, 6.0, steep='Cliff_cbbda0', steep_at=0.78, hole=lambda x, z: abs(x) < W - 3 and -174 < z < 128, fine=95)
    sea(b, FAR, 1700, 16)
    for x, z, r, h in ((118, 60, 15, 34), (150, 10, 10, 21), (104, 190, 12, 29), (175, 150, 20, 40)):
        for k in range(3):                                                                         # stacks the sea has left standing
            stack(b, x + k * r * 0.62 - r * 0.5, z + (k % 2) * r * 0.6, FAR, r * (0.72 - 0.16 * k), h * (1 - 0.27 * k), 'Cliff_cbbda0_cap7f8a44', x + k)
    isle = lambda x, z: FAR - 6 + 95 * smooth(210, 30, math.dist((x * 0.6, z), (390, 330))) * (0.7 + 0.7 * fbm(x, z, 70, 12))
    rows = [[(x, isle(x, z), z) for x in range(330, 1030, 26)] for z in range(90, 580, 24)]
    for r0, r1 in zip(rows, rows[1:]):
        for i in range(len(r0) - 1):
            f = [r0[i], r1[i], r1[i + 1], r0[i + 1]]
            if max(p[1] for p in f) > FAR - 2:
                b.solid('DECO_land_isle__Cliff_b0a68c_cap74804c', [f], (f[0][0], -999, f[0][2]))
    for k in range(46):                                                                            # a white town across the water
        x, z = 455 + seen.uniform(-42, 60), 235 + seen.uniform(-64, 90)
        y = isle(x, z)
        if y > FAR + 5:
            R.house(b, x, z, y, seen.uniform(8, 13), seen.uniform(5, 10), seen.uniform(8, 12), seen.uniform(-20, 20), seen)
    for x, z, s, yaw in ((210, 40, 1.5, 200), (260, -60, 1.5, 230), (170, 250, 1.3, 170), (330, 160, 1.6, 215), (240, -190, 1.4, 250)):
        R.sailboat(b, x, z, FAR, s, yaw)
    near = lambda x, z: abs(x) > W + 9 and not (abs(x) < 50 and z > 90) and -250 < z < 260
    b.scatter(['Art/Flora/StreetTree_Umbrella', 'Art/Drift/PassGenerated/Vegetation/Pine0', 'Art/Flora/StreetTree_Umbrella'], 26,
              lambda x, z: near(x, z) and x < -34 and (ground(x, z) or -99) > -2, ground, 11, (1.5, 2.4), 260)
    flatish = lambda x, z: all(abs((ground(x + a, z + e) or 99) - (ground(x, z) or 0)) < 1.6 for a, e in ((2, 0), (-2, 0), (0, 2), (0, -2)))
    for q in (-1, 1):                                                                              # cypresses stand behind the colonnades
        for k in range(20):
            z = -176 + k * 13.4 + seen.uniform(-2, 2)
            x = q * (W + 11.5 + seen.uniform(-1, 3))
            if z < 84 and (q < 0 or k % 3 == 0) and flatish(x, z):
                R.cypress(b, x, z, ground(x, z) - 0.2, seen.uniform(10, 16.5), seen)
    for k in range(54):
        x, z = -(W + 16) - 190 * seen.random() ** 1.5, seen.uniform(-210, 250)
        if near(x, z) and flatish(x, z):
            if k % 3 == 0:
                R.cypress(b, x, z, ground(x, z) - 0.2, seen.uniform(9, 17), seen)
            else:
                R.bush(b, x, z, ground(x, z) - 0.2, seen.uniform(0.9, 2.2), seen, 'Turf_6b7f3c_leaf')
    for k in range(60):
        x, z = W + 8 + 24 * seen.random(), seen.uniform(-200, 90)
        if x < coast(z) - 7:
            R.bush(b, x, z, ground(x, z) - 0.15, seen.uniform(0.6, 1.5), seen, 'Turf_6b7f3c_leaf')
    R.tufts(b, lambda: (seen.choice((-1, 1)) * (W - 1.15 - 1.2 * seen.random() ** 2), seen.choice((seen.uniform(-176, -68), seen.uniform(-50, 34), seen.uniform(52, 95)))), 120, seen)
    for k in range(22):
        z, q = -168 + k * 12.3, 1 if k % 2 else -1
        if z < 84:
            b.prop('Art/Flora/Bush_Flowering', q * (W + 7.6), base(z) - 0.7, z, None, seen.uniform(1.3, 1.9))
    keep, b.random = b.random, seen
    D.boulders(b, 'DECO_rocks__Cliff_cbbda0', 46, lambda x, z: near(x, z) and (ground(x, z) or -99) > -3, ground, (0.7, 2.2), 260, 20, 7)
    b.random = keep
    b.roads(7.5, 2.5, reach=185)
    medusa(b, 0, top + 4.6, 172, 180, 13.0, 'MedusaMarble_c9c0ac')
    b.air = dict(style='GoldenHour', sun=[27, 38, 0], sunColour='FFDDB2', sunPower=1.75, fog='C3C8C8', haze=0.0009, sky='3C86C6', above='8FB0D2', side='C6BBA6', under='6A6152', reach=520)
    b.water_look = dict(shallow='2FA0A6', deep='0B4868', clarity=1.5, ripple=0.4, foam=0.6, wave=0.4)


def pedestal(b, x, y, z, w, d, high, stone_, cap, inlay, pre='DECO'):
    """The block she rises from: a stepped foot, sunk panels between pilasters with a bronze shield in each, a moulded top."""
    h = high
    for q, a, c in ((0.0, 0, 0.45), (0.5, 0.45, 0.8), (1.5, 0.8, h - 1.0), (0.9, h - 1.0, h - 0.72), (0.2, h - 0.72, h - 0.3), (0.7, h - 0.3, h)):
        b.box(f'{pre}_steps__{cap if a > h - 0.9 or a < 0.3 else stone_}', x, y + a, z, w - q * 2, c - a, d - q * 2)
    o = At(b, x, y, z, 0)
    for side, long, deep in ((0, w, d), (90, d, w), (180, w, d), (270, d, w)):
        g = At(b, x, y, z, side)
        n = max(3, round((long - 3) / 4.6))
        for k in range(n + 1):
            e = -(long - 3.6) / 2 + (long - 3.6) * k / n
            box(g, f'{pre}_steps__{cap}', e, 0.8, deep / 2 - 1.5, 0.8, h - 1.8, 0.5)
            if k < n:
                m = e + (long - 3.6) / n / 2
                mid = 0.8 + (h - 1.8) / 2
                for r, out, kind in ((1.05, 0.10, R.BRONZE), (0.45, 0.22, R.BRONZE)):
                    r = min(r, (h - 2.2) / 2) * (1 if r > 1 else r)
                    ring = lambda q, f: [(m + q * math.cos(2 * math.pi * i / 12), mid + q * math.sin(2 * math.pi * i / 12), deep / 2 - 1.5 + f) for i in range(12)]
                    A, B = ring(r, 0), ring(r * 0.9, out)
                    g.solid(f'{pre}_shields__{kind}', [B] + [[A[i], A[(i + 1) % 12], B[(i + 1) % 12], B[i]] for i in range(12)], (m, mid, 0))
        box(g, f'{pre}_bands__{inlay}', 0, h - 0.66, deep / 2 - 0.2, long - 0.6, 0.2, 0.1, bottom=True)


def stack(b, x, z, y, r, h, kind, seed=0.0, n=14):
    """A pillar of rock the sea has cut: beds that stand out and fall back, a flat green top."""
    rows, k = [], 9
    for i in range(k + 1):
        u = i / k
        w = 1.12 - 0.26 * u + 0.055 * math.sin(i * 2.4 + seed) * (0 < i < k)
        rows.append([(x + r * q * math.cos(a), y - 5 + (h + 5) * u + 0.05 * h * fbm(math.cos(a) * 3, math.sin(a) * 3, 2, seed) * (i > 1), z + r * q * math.sin(a)) for a in [2 * math.pi * j / n for j in range(n)]
                     for q in (w * (1 + 0.55 * fbm(math.cos(a) * 1.3 + seed, math.sin(a) * 1.3, 1.0, u * 1.6 + seed)),)])
    for A, B in zip(rows, rows[1:]):
        for j in range(n):
            b.solid(f'DECO_stacks__{kind}', [[A[j], B[j], B[(j + 1) % n], A[(j + 1) % n]]], (x, (A[0][1] + B[0][1]) / 2, z))
    c = (x, sum(p[1] for p in rows[-1]) / n + 0.05 * h, z)
    for j in range(n):
        b.solid(f'DECO_stacks__{kind}', [[rows[-1][j], rows[-1][(j + 1) % n], c]], (x, y, z))


# --- the grotto ---------------------------------------------------------------------------------------------------------------------

def grotto(b):
    """A causeway winds over the water of a drowned sanctuary under rock that has fallen in here and there: daylight comes down where it has."""
    finer(b)
    H, SEA = 9.5, -1.5
    path = rounded([(-26, -152), (-26, -112), (30, -72), (-30, -18), (28, 34), (0, 66), (0, 100)], 24, 8)
    left, right = moved(path, H, False), moved(path, -H, False)
    new = 'Slab_9a9a8c'
    b.lay([dict(poly=left + right[::-1], y=0), dict(circle=[0, 104, 26], y=0), dict(circle=[-26, -143, 20], y=0)])
    chance, seen = R.rng(b, 'paving'), R.rng(b, 'seen')
    tones, seam, moss_ = ['Slab_a3a696', 'Slab_94988a', 'Slab_b0b1a1', 'Slab_9b9f8d'], 'Gravel_5c6450', ['Turf_66803f', 'Turf_5b7440']
    length = sum(math.dist(p, q) for p, q in zip(path, path[1:]))
    ends = ((0, 104, 26), (-26, -143, 20))
    worn = lambda x, z: 0.03 + 0.2 * smooth(0.12, 0.5, fbm(x, z, 13, 5))
    patches = []
    for x, z, rr in ends:
        patches += [(o, m) for o, m in R.rings(x, z, 1.4, rr - 1.5, 2.5, 2.7, tones, chance, 0.1, 0.04)]
        patches.append(([(x + 1.25 * math.cos(t), z + 1.25 * math.sin(t)) for t in [i * math.pi / 6 for i in range(12)]], tones[2]))
    patches += R.courses(lambda q, e: along(path, q, e)[:2], length - 1, 2 * H - 2.2, (2.3, 2.5), tones, chance, worn, joint=0.1, fill=moss_, keep=lambda x, z: all(math.dist((x, z), c[:2]) > c[2] - 0.4 for c in ends))
    b.floors(lambda f: ('Stone', seam), band=0.7, edge=new, skirt='Stone_6f7468_runs', below=-9, patches=patches)
    R.cracks(b, chance, 22)
    R.ruts(b, path, 0.0, 1.6, 0.34, 0.34)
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
                for w, u0, u1 in ((0.0, 0, 0.75), (0.16, 0.75, 1.35), (0.5, 1.35, 1.7), (0.9, 1.7, 2.1)):
                    b.box('DECO_beams__Concrete_a2a596_runs', m[0], h + u0, m[1], (2.4 if dx == 0 else abs(dx) + 1) + w, u1 - u0, (2.4 if dz == 0 else abs(dz) + 1) + w, bottom=True)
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
    pedestal(b, 0, 2, 151, 25, 23, 6.5, 'Concrete_9ea092_runs', 'Concrete_b0b2a3', 'Paint_3f6f5c')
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
        R.tooth(b, 'DECO_ceiling_teeth_smooth__MedusaCave_6c7066', x, y + 2.5, z, r * 1.5, h + 2.5, k * 1.7)
        for e in range(2):                                                                         # smaller ones round it
            a = seen.uniform(0, 6.28)
            R.tooth(b, 'DECO_ceiling_teeth_smooth__MedusaCave_6c7066', x + math.cos(a) * r * 1.9, y + 2.5, z + math.sin(a) * r * 1.9, r * 0.7, h * seen.uniform(0.3, 0.6) + 2.5, k + e * 2.0, 7)
        if b.from_floor((x, z)) > r + 3 and k % 2 and not (abs(x) < 26 and z > 118):
            R.tooth(b, 'DECO_ceiling_teeth_smooth__MedusaCave_6c7066', x, -8, z, r * 1.9, -(12 + h * 0.45), k * 2.3)
    for k in range(46):
        a = rnd.uniform(0, 6.28)
        x, z = 62 * math.cos(a) * rnd.uniform(0.35, 1), rnd.uniform(-160, 176)
        r = rnd.uniform(2.5, 7)
        if b.from_floor((x, z)) > r + 2.5 and not (abs(x) < 24 and z > 115):
            stone(b, 'DECO_rock__Cliff_74786c_cap5f7045', x, -4.5, z, r, 0.95, k, 9)
    b.land(lambda x, z: -7.5 + 2.2 * fbm(x, z, 22, 4), 'Sand_7fa79a', 200, 9, name='DECO_land_bed')
    b.water(SEA, 190, 0, 5)
    # where the roof has gone: green hangs over the edge, and water comes in with the light
    roof = [q for row in P for q in row if q[1] > 26]
    top = lambda x, z: min(roof, key=lambda q: (q[0] - x) ** 2 + (q[2] - z) ** 2)[1]
    poured = 0
    for x, z, rr in sky:
        n = int(rr * 2.6)
        for k in range(n):
            a = 2 * math.pi * k / n + seen.uniform(-0.1, 0.1)
            g = rr * 0.97 + seen.uniform(-0.3, 1.2)
            px, pz = x + g * math.sin(a), z + g * math.cos(a)
            y = top(px, pz)
            if seen.random() < 0.8:
                R.vine(b, px, y + 1.2, pz, seen.uniform(4, 15), seen, seen.choice(('Turf_5f8a3f_leaf', 'Turf_4b7438_leaf')))
            if k % 2:
                R.bush(b, px, pz, y + 0.3, seen.uniform(1.0, 2.2), seen, 'Turf_5f8a3f_leaf', low=-1.3)
        best = max((min(b.from_floor((x + rr * 0.9 * math.sin(a), z + rr * 0.9 * math.cos(a))), 9) + seen.random(), a) for a in [i * math.pi / 12 for i in range(24)])
        if best[0] > 5 and poured < 3 and z < 120:
            a, poured = best[1], poured + 1
            lip = [(x + rr * 0.9 * math.sin(a + t), 0, z + rr * 0.9 * math.cos(a + t)) for t in [(-0.5 + i / 6) * 7.0 / rr for i in range(7)]]
            y = top(lip[3][0], lip[3][2])
            R.fall(b, f'sky{poured}', [(q[0], y + 0.5, q[2]) for q in lip], SEA, 7.0, out=-1.2, pour=26.0)
            for e in range(7):                                                                     # what it lands on
                t = seen.uniform(0, 6.28)
                stone(b, 'DECO_rock__Cliff_74786c_cap5f7045', lip[3][0] + 3.4 * math.cos(t), SEA - 0.4, lip[3][2] + 3.4 * math.sin(t), seen.uniform(0.8, 1.8), 0.7, e + 20.0, 8)
    for k in range(90):                                                                            # lilies in the still places
        x, z = seen.uniform(-56, 56), seen.uniform(-150, 130)
        if 3 < b.from_floor((x, z)) < 26:
            for e in range(seen.randint(2, 4)):
                q, cx, cz, a0 = seen.uniform(0.35, 0.8), x + seen.uniform(-1.6, 1.6), z + seen.uniform(-1.6, 1.6), seen.uniform(0, 6)
                b.solid('DECO_land_lilies__Turf_5c9150', [[(cx, SEA + 0.05, cz)] + [(cx + q * math.cos(a0 + i * 0.95), SEA + 0.05, cz + q * math.sin(a0 + i * 0.95)) for i in range(7)]], (cx, -99, cz))
    R.tufts(b, lambda: along(path, seen.uniform(2, length - 2), seen.choice((-1, 1)) * (H - 1.1 - seen.random() ** 2))[:2], 130, seen, 'Turf_6c8c42')
    for k in range(60):                                                                            # ferny green at the walls' feet, over the water's side
        q = seen.uniform(4, length - 4)
        x, z, h = along(path, q, seen.choice((-1, 1)) * (H + 0.5))
        if all(math.dist((x, z), c[:2]) > c[2] + 1 for c in ends):
            R.bush(b, x, z, -0.5, seen.uniform(0.6, 1.3), seen, 'Turf_5f8a3f_leaf')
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
    finer(b)
    chance, seen = R.rng(b, 'paving'), R.rng(b, 'seen')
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
    patches += [(rect(x - w / 2 - 0.45, z - d / 2 - 0.45, x + w / 2 + 0.45, z + d / 2 + 0.45), 'Slab_d6ccb4') for x, z, w, d in beds]      # every bed has its stone edge
    pale, warm, seam = ['Slab_cfc6ae', 'Slab_c2b79c', 'Slab_dbd3be'], ['Slab_b9a582', 'Slab_ad9874', 'Slab_c6b491'], 'Gravel_8f815f'
    worn = lambda x, z: 0.04 + 0.2 * smooth(0.12, 0.5, fbm(x, z, 13, 5))
    for mid_, wide, tone in ((0, 10.0, warm), (-20.5, 30.0, pale), (20.5, 30.0, pale)):              # the court the cars start from
        patches += R.courses(lambda q, e: (mid_ + e, -170.7 + q), 36.4, wide, (2.5, 2.5), tone, chance, worn, fill=[lawn, path])
    patches.append((rect(-W + 1, -171, W - 1, -134), seam))
    patches += R.rings(0, 106, 1.6, 32.6, 2.6, 2.9, pale, chance, 0.09, 0.05)                       # and the theatre's round floor, a darker ring in it
    patches.append(([(33 * math.cos(t), 106 + 33 * math.sin(t)) for t in [i * math.pi / 16 for i in range(32)]], seam))
    b.floors(lambda f: ('Gravel', path), band=0.8, edge='Slab_b9af97', skirt='Stone_b3a78d_runs', below=-6, patches=patches)
    R.cracks(b, chance, 14)
    R.ruts(b, [(0, -168), (0.4, -140), (0, -125)], 0.0, 1.6, 0.34, 0.4)
    line(b, 0, -134, 0, 2 * W - 2, 0)
    line(b, 0, 88, 0, 50, 0, goal=True)
    starts(b, 0, -134, 0, 3, 9, 5.2, 7.4)
    route(b, [(0, -134), (0, 88)])
    hedge, moss = 'Turf_456b35', 'Concrete_a9a796_cap6a8445'
    def clipped(x, z, w, d, h=1.9):
        b.box('COL_hedges__none', x, -0.1, z, w, h - 0.35, d)
        b.box('COL_hedges__none', x, h - 0.45, z, w, 0.5, d, taper=0.05)
        R.hedge(b, x, z, w, d, h + 0.05, seen)
    def basin(x, z, w, d):
        for q in (-1, 1):
            b.box('COL_basins__none', x + q * (w / 2 - 0.35), -0.1, z, 0.7, 0.85, d)
            b.box('COL_basins__none', x, -0.1, z + q * (d / 2 - 0.35), w - 1.4, 0.85, 0.7)
            for o, wide, h0, h1 in ((0.0, 0.7, -0.1, 0.2), (0.08, 0.54, 0.2, 0.58), (0.0, 0.7, 0.58, 0.76)):         # a foot, a sunk face, a coping
                b.box(f'DECO_basins__{trim}', x + q * (w / 2 - 0.35), h0, z, wide, h1 - h0, d - o * 2, bottom=h0 > 0.5)
                b.box(f'DECO_basins__{trim}', x, h0, z + q * (d / 2 - 0.35), w - 1.4 + o * 2, h1 - h0, wide, bottom=h0 > 0.5)
            R.urn(b, x + q * (w / 2 - 0.35), 0.76, z - (d / 2 - 0.35), 0.62, trim, rnd=seen)
        b.water(0.52, 0, name='main', poly=rect(x - w / 2 + 0.6, z - d / 2 + 0.6, x + w / 2 - 0.6, z + d / 2 - 0.6))
        b.box('DECO_basinbed__Slab_6f9a92', x, -0.1, z, w - 1.2, 0.2, d - 1.2)
        b.lathe('COL_basins__none', x, 0.1, z, [(0.9, 0), (0.5, 0.5), (0.4, 1.5), (1.7, 2.1), (1.9, 2.4), (1.6, 2.35), (0, 2.1)], 14)
        b.lathe(f'DECO_basins__{trim}', x, 0.1, z, [(0.95, 0), (0.95, 0.5), (0.6, 0.62), (0.36, 0.95), (0.34, 1.35), (0.5, 1.5), (1.2, 1.75), (1.75, 2.1), (1.9, 2.28), (1.9, 2.4), (1.7, 2.38), (0.3, 2.1)], 14)
        b.lathe(f'DECO_basins__{trim}', x, 2.1, z, [(0.3, 0), (0.18, 0.3), (0.2, 0.85), (0.62, 1.1), (0.8, 1.3), (0.7, 1.32), (0.12, 1.2), (0.1, 1.5), (0, 1.62)], 14)
        for r0, r1, y0, y1 in ((0.8, 1.15, 3.42, 2.42), (1.9, 2.25, 2.5, 0.54)):                      # it still runs: over one bowl into the next
            strands = 9 if r0 > 1 else 6
            for k in range(strands):                                                               # in strands, from the lip's low places
                rows, uvs = [], []
                for i in range(5):
                    u = i / 4
                    g, e_ = r0 + (r1 - r0) * u ** 0.5, 0.17 / r0 * (1 - 0.35 * u)
                    rows.append([(g * math.cos(2 * math.pi * k / strands + e * e_) + x, y0 + (y1 - y0) * u * u, g * math.sin(2 * math.pi * k / strands + e * e_) + z) for e in (-1, 1)])
                    uvs.append([(e * 0.4, (y0 - y1) * u * 2) for e in (0, 1)])
                b.sheet('DECO_fountain__Flow_bfe2e6_white', rows, uvs)
                b.sheet('DECO_fountain__Flow_bfe2e6_white', [q[::-1] for q in rows], [v[::-1] for v in uvs])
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
            R.bush(b, x, z, 2.5, 1.25, seen, 'Turf_4b7439_leaf', 'DECO_topiary_smooth', 1.0, 11)
            for q, e in ((-1, 1), (1, 1)):
                R.bush(b, x + q * w * 0.3, z + d * 0.3, 0.2, 1.1, seen, 'Turf_6b8f45_leaf')
            for q in (-1, 1):
                warrior(b, x + q * w * 0.3, z - d * 0.3, rnd.uniform(-20, 20), (n + q) % 3, kind='Concrete_c2bcab', plinth=0.7)
        elif kind == 3:
            for q in (-1, 0, 1):
                column(b, x + q * w * 0.36, z, 0, 9, 0.8, trim, None if q != (n % 3 - 1) else 0.4)
            if n % 3 != 1:
                R.entablature(At(b, x - w * 0.18 * (1 if n % 3 == 2 else -1), 9, z), -w * 0.25, w * 0.25, 0, 1.7, 'Concrete_cbbfa8_runs', 0.62)
                for k in range(7):                                                                 # a creeper has found it
                    R.vine(b, x - w * 0.18 * (1 if n % 3 == 2 else -1) + seen.uniform(-0.25, 0.25) * w, 10.6, z + seen.choice((-1, 1)) * 1.5, seen.uniform(1.5, 5), seen, 'Turf_5f8a3f_leaf')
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
            b.box(f'DECO_piers__{trim}', q * (W - 0.6), 2.3, -170 + k * 23, 1.95, 0.24, 1.95, bottom=True)
            R.urn(b, q * (W - 0.6), 2.54, -170 + k * 23, 1.0, trim, rnd=seen)
        shut(b, [(q * W, -172), (q * W, 84.4), (q * 26, 84.4)], 0, 18)
    b.wall([(-W, -171.4), (W, -171.4)], 0, 1.3, 1.0, trim, 'Concrete_d6cdb8', 'low')
    shut(b, [(-W, -172), (W, -172)], 0, 18)
    ring = lambda r, a0=-100, a1=100, st=8: [(r * math.sin(math.radians(a)), 106 + r * math.cos(math.radians(a))) for a in range(a0, a1 + 1, st)]
    shut(b, ring(33.6, -132, 132, 6), 0, 20)
    # the theatre: tiers up the hill, a stair every so often, the stage in their middle
    tiers = 15
    spoke = lambda q, a: (q * math.sin(math.radians(a)), 106 + q * math.cos(math.radians(a)))
    for k in range(tiers):
        q0, y = 34.5 + k * 2.6, 0.9 + k * 1.25
        m = 'Concrete_cdc4ae_runs' if k % 5 else 'Concrete_b8ae97_runs'
        for a in range(-112, 112, 7):
            p, q = spoke(q0, a), spoke(q0, a + 7)
            if abs(p[0] + q[0]) / 2 < 20 and p[1] > 100:
                continue
            lost = 3 < k and seen.random() < 0.06                                                  # a block gone here and there
            if lost:
                R.rubble(b, 'DECO_land_tiers__Concrete_b8ae97_runs', *spoke(q0 + 0.8, a + 3), y - 1.1, 3, 1.3, (0.4, 0.8), seen)
            # the seat leans out over its own foot
            prof = ((0.35, -1.3), (0.35, -0.4), (0.0, -0.28), (0.0, 0.0), (1.25, 0.0), (1.3, -0.14), (2.95, -0.14)) if not lost else ((0.35, -1.3), (1.9, -1.1), (2.2, -0.14), (2.95, -0.14))
            for (r0, h0), (r1, h1) in zip(prof, prof[1:]):
                f = [(*spoke(q0 + r0, a), h0), (*spoke(q0 + r0, a + 7), h0), (*spoke(q0 + r1, a + 7), h1), (*spoke(q0 + r1, a), h1)]
                up = abs(h1 - h0) < abs(r1 - r0)
                b.solid(f'DECO_land_tiers__{m}', [[(g[0], y + g[2], g[1]) for g in f]], (p[0], -99, p[1]) if up and h1 >= h0 - 0.2 and not (h0 == -0.4) else ((f[0][0]) * 9, y, 106 + (f[0][1] - 106) * 9))
        for a in (-98, -70, -42, 42, 70, 98):                                                      # stairs between the blocks of seats
            for e in range(2):
                x, z = spoke(q0 + 0.25 + e * 1.3, a)
                b.box('DECO_land_tiers__Concrete_dcd3bd_runs', x, y - 1.3, z, 1.5, 0.72 + e * 0.62, 1.35, a)
    # a walk of columns along its top
    q0, y, was = 34.5 + tiers * 2.6 + 2.0, 0.9 + tiers * 1.25 - 0.4, None
    for k, a in enumerate(range(-96, 97, 8)):
        x, z = spoke(q0, a)
        if abs(x) < 26 and z > 100:
            was = None
            continue
        whole = seen.random() > 0.3
        R.column(b, x, z, y, 7.5, 0.62, trim, None if whole else seen.uniform(0.2, 0.7), 'DECO', a, 8)
        if whole and was:
            m = ((x + was[0]) / 2, (z + was[1]) / 2)
            for w, u0, u1 in ((0, 0, 0.7), (0.5, 0.7, 1.05)):
                b.box('DECO_beams__Concrete_cbbfa8_runs', m[0], y + 7.5 + u0, m[1], math.dist((x, z), was) + 1.1, u1 - u0, 1.4 + w, a - 4, bottom=True)
        was = (x, z) if whole else None
    b.box('SOLID_steps__Concrete_c6baa2_runs', 0, -0.2, 154, 36, 5.2, 28)
    pedestal(b, 0, 5.0, 155, 30, 25, 4.0, 'Concrete_d3c8b2_runs', 'Concrete_ddd4c0', 'Paint_2f5f86')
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
        out = d - rim + D.buttress(x, z, 26, 4) * 0.7 * smooth(-12, 0, d - rim)
        down = (y - FAR + 6) * smooth(-3, 17, out) ** 0.8
        low = y - down
        y = low + (D.ledges(low, FAR, 7.5, x, z, 0.5, 0.8) - low) * smooth(1, 5, down) * smooth(FAR - 4, FAR + 3, low)
        return y if d < rim + 60 else None
    b.land(ground, 'Turf_6c8a42', 300, 6.0, steep='Cliff_c9bda2', steep_at=0.76, hole=lambda x, z: abs(x) < W - 4 and -168 < z < 80, fine=60)
    sea(b, FAR, 1700, 16)
    rows = lambda f, xs, zs: [[(x, f(x, z), z) for x in xs] for z in zs]
    for cx, cz, wide, H, sd in ((-420, 420, 170, 90, 2), (520, 300, 210, 120, 5), (90, 760, 260, 130, 9), (-620, 60, 150, 70, 12)):
        f = lambda x, z: FAR - 8 + H * smooth(wide, wide * 0.12, math.dist((x, z), (cx, cz))) * (0.72 + 0.8 * fbm(x, z, 90, sd))
        g = rows(f, [cx - wide + wide * i / 7 for i in range(15)], [cz - wide + wide * i / 7 for i in range(15)])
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
    for q in (-1, 1):                                                                              # cypresses down both sides, and round the theatre
        for k in range(15):
            x, z = q * (W + 8.5 + seen.uniform(-1, 1.5)), -168 + k * 17 + seen.uniform(-2, 2)
            if z < 76 and (ground(x, z) or -99) > -3:
                R.cypress(b, x, z, ground(x, z) - 0.3, seen.uniform(9, 15), seen)
        for k in range(6):
            x, z = spoke(84 + 5 * (k % 2), q * (24 + k * 13))
            if (ground(x, z) or -99) > 0:
                R.cypress(b, x, z, ground(x, z) - 0.5, seen.uniform(11, 17), seen)
    for x, z, k_, yaw in ((190, 120, 1.4, 200), (-210, -80, 1.5, 150), (240, -160, 1.5, 240), (-180, 190, 1.3, 120)):
        R.sailboat(b, x, z, FAR, k_, yaw)
    for x, z, q, h in ((152, 40, 12, 26), (-150, -130, 13, 30), (160, -110, 10, 20)):
        for k in range(2):
            stack(b, x + k * q * 0.7, z + k * q * 0.5, FAR, q * (0.7 - 0.2 * k), h * (1 - 0.3 * k), 'Cliff_c9bda2_cap6c8a42', x + k)
    R.tufts(b, lambda: (seen.choice((-1, 1)) * (W - 1.5 - 0.8 * seen.random() ** 2), seen.uniform(-170, 82)), 110, seen, 'Turf_7c9a48')
    for x, z, w, d in beds:                                                                        # long grass where nobody cuts it
        R.tufts(b, lambda: (x + seen.uniform(-0.47, 0.47) * w, z + seen.uniform(-0.47, 0.47) * d), 7, seen, 'Turf_7c9a48', (0.3, 0.7), 0.0)
    b.roads(7.0, 2.5, reach=180)
    medusa(b, 0, 9.0, 155, 180, 12.0, 'MedusaMoss_b9b49c')
    b.air = dict(style='Day', sun=[43, 32, 0], sunColour='FFF0D2', sunPower=1.6, fog='BFD2DA', haze=0.0010, sky='3E86C8', above='8FB4D2', side='C6C7B2', under='63664E', reach=520)
    b.water_look = dict(shallow='35A6A6', deep='0D5068', clarity=1.7, ripple=0.34, foam=0.5, wave=0.3)


# --- the canyon ---------------------------------------------------------------------------------------------------------------------

def canyon(b):
    """A cleft in red rock by moonlight, fires along it; it parts round an outcrop and opens on a city front cut in the cliff, her before it."""
    finer(b)
    chance, seen = R.rng(b, 'paving'), R.rng(b, 'seen')
    Z0, Z1, TOP = -190.0, 138.0, 40.0
    mid = lambda z: 7.5 * math.sin((z + 150) / 46.0) * smooth(70, 20, z) * smooth(-190, -140, z)
    half = lambda z: (12.0 + 6.0 * smooth(-136, -149, z) + 14.0 * smooth(-64, -46, z) * smooth(28, 6, z) + 20 * smooth(44, 72, z) + 2.0 * math.sin(z / 9.0) * smooth(-120, -90, z)) * max(0.0, 1 - ((-168 - z) / 20) ** 2 if z < -168 else 1) ** 0.5
    zs = [-188 + 4 * i for i in range(82)]
    left, right = [(mid(z) - half(z), z) for z in zs], [(mid(z) + half(z), z) for z in zs]
    C = (mid(-18) + 0.0, -18.0)
    isle = [(C[0] + 7.4 * (1 + 0.28 * math.sin(3 * t + 1)) * math.cos(t), C[1] + 23 * (1 + 0.12 * math.sin(2 * t)) * math.sin(t)) for t in [i * 2 * math.pi / 22 for i in range(22)]]
    b.lay([dict(poly=right + left[::-1], y=0, holes=[dict(poly=isle)])])
    sand, packed = 'Sand_b98a5e', 'Sand_a67750'
    tones, seam = ['Slab_ad7f60', 'Slab_9d7054', 'Slab_bd8f6e', 'Slab_a87657'], 'Gravel_6e4a38'
    court = rect(-30, 76, 30, 138)
    wheel = [(mid(z) - 5.0, z) for z in range(-180, -44, 6)] + [(mid(z) + 5.0, z) for z in range(-48, -184, -6)]
    # what is left of the road that led in: slabs the sand hasn't covered, whole again in the court
    buried = lambda x, z: 0.34 + 0.9 * (fbm(x, z, 15, 5) - 0.12) * smooth(66, 40, z)
    free = lambda x, z: bool(b.ground.at((x, z))) and abs(x - mid(z)) < half(z) - 2.2 and ((x - C[0]) / 10.5) ** 2 + ((z - C[1]) / 27.5) ** 2 > 1
    paved = R.courses(lambda q, e: (e, 76.3 + q), 61, 59, (2.6, 2.8), tones, chance, 0.05, joint=0.1, fill=[packed])
    paved += R.courses(lambda q, e: (mid(-184 + q) + e, -184 + q), 138, 8.4, (2.3, 2.7), tones, chance, buried, joint=0.14, keep=free, rough=0.1)
    paved += R.courses(lambda q, e: (mid(8 + q) + e, 8 + q), 66, 8.4, (2.3, 2.7), tones, chance, buried, joint=0.14, keep=free, rough=0.1)
    for q_ in (-1, 1):
        paved += R.courses(lambda q, e: (mid(-46 + q) + q_ * 15.5 * smooth(0, 12, q) * smooth(54, 42, q) + e, -46 + q), 54, 7.0, (2.3, 2.5), tones, chance, buried, joint=0.14, keep=free, rough=0.1)
    b.floors(lambda f: ('Sand', sand), band=0.7, edge=packed, skirt='Strata_9a5a44', below=-3,
             patches=paved + [(court, seam), (wheel, packed), ([(mid(z) - 5, z) for z in range(28, 76, 6)] + [(mid(z) + 5, z) for z in range(70, 24, -6)], packed)])
    R.cracks(b, chance, 12)
    line(b, mid(-146), -146, 0, 23, 0, on='b98a5e')
    line(b, 0, 82, 0, 2 * half(82) - 2, 0, goal=True, on='ad7f60')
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
    F, rose, trim = Z1 + 4, 'Strata_b06a50_dim', 'Concrete_bd8064_dim'
    b.box('DECO_front__' + rose, 0, -2, F + 12, 78, 55, 20)
    shut(b, [(-40, 130), (40, 130)], 0, 22)
    b.box('SOLID_steps__' + trim, 0, -0.2, 137, 66, 1.6, 12)
    b.box('SOLID_steps__' + trim, 0, 1.4, 138.5, 64, 1.4, 9)
    for q in (-1, 1):
        for k, x in enumerate((15.5, 23, 30.5)):
            column(b, q * x, F + 0.6, 2.8, 19, 1.35, trim, None if not (q > 0 and k == 1) else 0.5, 'DECO')
            b.box('DECO_void__Void_0d0908', q * (x + 3.75), 2.8, F + 1.9, 3.6, 10, 0.4) if k < 2 else None
            column(b, q * x, F + 0.9, 29, 14, 1.0, trim, None, 'DECO')
        o = At(b, q * 23, 0, F + 1)
        for u, w, d, teeth in ((21.8, 20.4, 3.6, True), (43, 19.4, 3.2, True)):                     # beam, teeth, cornice
            for e, h0, h1 in ((0, 0, 0.7), (0.2, 0.7, 1.35), (0.6, 1.75, 2.1), (1.3, 2.1, 2.55), (1.6, 2.55, 2.85)):
                box(o, 'DECO_front__' + trim, 0, u + h0, 0, w + e, h1 - h0, d + e, bottom=True)
            box(o, 'DECO_front__' + rose, 0, u + 1.35, 0, w, 0.4, d - 0.2)
            for k in range(20):
                box(o, 'DECO_front__' + trim, (k - 9.5) * w / 20, u + 1.37, -d / 2 - 0.05, 0.5, 0.38, 0.5, bottom=True)
        tri = [(-11.4, 24.65), (11.4, 24.65), (0, 29.9)]
        o.solid('DECO_front__' + rose, [[(x, y, -1.0) for x, y in tri]], (0, 26, 9))
        for (x0, y0), (x1, y1) in ((tri[0], tri[2]), (tri[2], tri[1])):                              # the gable's two raking edges stand proud of it
            beam(b, 'DECO_front__' + trim, o.p((x0, y0 + 0.35, -0.6)), o.p((x1, y1 + 0.35, -0.6)), 1.5)
        b.lathe('DECO_front__' + trim, q * 23, 45.8, F + 0.8, [(1.6, 0), (1.6, 0.5), (0.8, 0.8), (0.7, 1.5), (2.1, 2.6), (2.4, 3.7), (1.7, 4.6), (1.0, 4.9), (1.3, 5.3), (0.5, 6.0), (0.3, 6.9), (0, 7.1)], 14)
        for x in (15.5 + 3.75, 23 + 3.75):                                                         # the doors' frames, a little gable over each, a lamp burning far in
            g = At(b, q * x, 2.8, F + 1.9)
            for e in (-1, 1):
                box(g, 'DECO_front__' + trim, e * 2.1, 0, -0.2, 0.7, 10.3, 0.9)
            box(g, 'DECO_front__' + trim, 0, 10.0, -0.2, 5.2, 0.8, 1.1, bottom=True)
            g.solid('DECO_front__' + trim, [[(-2.8, 10.8, -0.75), (2.8, 10.8, -0.75), (0, 12.3, -0.75)], [(-2.8, 10.8, -0.75), (0, 12.3, -0.75), (0, 12.3, 0.4), (-2.8, 10.8, 0.4)], [(2.8, 10.8, -0.75), (0, 12.3, -0.75), (0, 12.3, 0.4), (2.8, 10.8, 0.4)]], (0, 11, 3))
            g.solid('DECO_lit__Glow_d9762e', [[(-0.9, 0.3, -0.22), (0.9, 0.3, -0.22), (0.75, 2.6, -0.22), (0, 3.2, -0.22), (-0.75, 2.6, -0.22)]], (0, 1, 9))
        for x in (19.2, 26.8):                                                                     # empty niches over them
            g = At(b, q * x, 31, F + 1.9)
            n = [(-1.5, 0)] + [(-1.5 * math.cos(math.pi * i / 8), 5 + 1.5 * math.sin(math.pi * i / 8)) for i in range(9)] + [(1.5, 0)]
            g.solid('DECO_void__Void_1a100d', [[(x_, y_, -0.15) for x_, y_ in n]], (0, 3, 9))
            box(g, 'DECO_front__' + trim, 0, -0.6, -0.3, 4.2, 0.6, 1.0, bottom=True)
        warrior(b, q * 36.5, F - 1, 180, 0, 2.6, 3.4, 'Concrete_b88468_dim', 'DECO')
    N = 12
    arch = [(-10.5, 2)] + [(-10.5 * math.cos(math.pi * i / N), 30 + 10.5 * math.sin(math.pi * i / N)) for i in range(N + 1)] + [(10.5, 2)]
    b.solid('DECO_void__Void_140c0a', [[(x, y, F + 1.7) for x, y in arch]], (0, 20, F + 50))
    for (x0, y0), (x1, y1) in zip(arch, arch[1:]):
        k0, k1 = 1.18, 1.18
        out = lambda x, y: (x * 1.18, y if y < 30 else 30 + (y - 30) * 1.18)
        a, c = out(x0, y0), out(x1, y1)
        b.solid('DECO_front__' + trim, [[(x0, y0, F + 0.6), (x1, y1, F + 0.6), (c[0], c[1], F + 0.6), (a[0], a[1], F + 0.6)], [(x0, y0, F + 0.6), (x1, y1, F + 0.6), (x1, y1, F + 2), (x0, y0, F + 2)]], (0, 20, F + 30))
    b.box('COL_steps__none', 0, -0.2, 123, 27, 8.5, 21, taper=0.05)
    pedestal(b, 0, -0.2, 123, 27, 21, 8.5, rose, trim, 'Paint_2f5f72')
    shut(b, [(-14, 112), (14, 112)], 0, 20)
    # the cliff the front is cut in: rough again past its edges and over its head
    def raw(x, u):
        keep = max(smooth(35.5, 41, abs(x)), smooth(52, 58, u))
        return F + 2.2 - keep * (2.5 + 5.5 * fbm(x, u, 15, 3) + 2.2 * fbm(x, u * 2.2, 6, 8) - 0.05 * u)
    xs, us = [-78 + 5.2 * i for i in range(31)], [-2 + 5.6 * i for i in range(14)]
    for x0, x1 in zip(xs, xs[1:]):
        for u0, u1 in zip(us, us[1:]):
            if max(abs(x0), abs(x1)) > 35 or u1 > 52:
                lift = lambda x, u: u + (4 * fbm(x, 3, 21, 4) if u > 66 else 0)
                b.solid('DECO_cliffs_smooth_front__MedusaCliff_a85f45', [[(x, lift(x, u), raw(x, u)) for x, u in ((x0, u0), (x1, u0), (x1, u1), (x0, u1))]], (x0, u0, F + 90))
    # the dead of the city had their doors along the way in
    for z, q, w, h in ((-131, -1, 6.5, 9), (-117, 1, 7.5, 11), (-94, -1, 7, 10), (-77, 1, 6, 8.5), (-64, -1, 6.5, 10), (-36, 1, 8, 12), (-14, -1, 7, 10), (12, 1, 7, 10.5), (30, -1, 6.5, 9), (47, 1, 7.5, 11.5)):
        # where the wall runs straightest near there, square to it, and none of it in the way
        es = (-w / 2, -w / 4, 0, w / 4, w / 2)
        side = lambda s: mid(s) + q * half(s)
        lean = lambda s: (side(s + w / 2) - side(s - w / 2)) / w
        bend = lambda s: [q * (side(s + e) - side(s) - lean(s) * e) for e in es]
        z = min((z + 0.5 * i for i in range(-16, 17)), key=lambda s: max(bend(s)) - min(bend(s)) + abs(lean(s)) * 0.6 + abs(s - z) * 0.02)
        g = At(b, side(z) + q * (max(bend(z)) + 0.5), 0, z, q * 90 + math.degrees(math.atan(lean(z))))
        box(g, 'DECO_tombs__' + rose, 0, -0.5, 4.5, w, h + 0.5, 9)
        for k in range(3):                                                                         # its steps of crows, as the old tombs here have them
            for e in (-1, 1):
                box(g, 'DECO_tombs__' + rose, e * (w / 2 - 0.55 - k * 0.8), h, 1.5, 1.1 if k == 0 else 0.8, 0.8 * (3 - k), 3)
        for u, d, t in ((h - 1.5, 0.5, 0.35), (h - 0.35, 0.8, 0.4)):
            box(g, 'DECO_tombs__' + trim, 0, u, 0.5, w + d, t, 1.0 + d * 2, bottom=True)
        for e in (-1, 1):
            box(g, 'DECO_tombs__' + trim, e * (w / 2 - 0.5), 0, 0.1, 0.8, h - 1.5, 0.7)
            box(g, 'DECO_tombs__' + trim, e * (w / 2 - 0.5), h - 2.1, 0.1, 1.15, 0.6, 1.0, bottom=True)
            box(g, 'DECO_tombs__' + trim, e * 1.35, 0, 0.05, 0.45, 4.6, 0.5)
        box(g, 'DECO_tombs__' + trim, 0, 4.5, 0.05, 3.9, 0.55, 0.75, bottom=True)
        g.solid('DECO_void__Void_140c0a', [[(-1.15, 0, -0.03), (1.15, 0, -0.03), (1.15, 4.5, -0.03), (-1.15, 4.5, -0.03)]], (0, 2, 9))
        if seen.random() < 0.6:
            g.solid('DECO_lit__Glow_d9762e', [[(-0.55, 0.1, -0.06), (0.55, 0.1, -0.06), (0.5, 1.7, -0.06), (0, 2.1, -0.06), (-0.5, 1.7, -0.06)]], (0, 1, 9))
    # a bridge of rock the wind has left high over the way
    N_, rows = 22, []
    for i in range(N_ + 1):
        t = i / N_
        z = -104 + 5 * math.sin(t * 3)
        x, y = mid(-104) + (t - 0.5) * 2 * (half(-104) + 30), 24.5 + 8.5 * math.sin(math.pi * t) + 2 * fbm(t * 30, 1, 7, 2)
        q = 3.3 + 3.8 * (2 * t - 1) ** 4
        rows.append([(x + 0.6 * math.cos(3 * a + t * 9), y + q * (0.82 + 0.5 * fbm(math.cos(a) * 3, t * 20, 3, 5)) * math.sin(a), z + q * 1.25 * (0.9 + 0.4 * fbm(math.sin(a) * 3, t * 20, 3, 9)) * math.cos(a)) for a in [2 * math.pi * j / 10 for j in range(10)]])
    for A, B in zip(rows, rows[1:]):
        m = tuple(sum(p[a] for p in A + B) / 20 for a in range(3))
        for j_ in range(10):
            b.solid('DECO_cliffs_smooth_bridge__MedusaCliff_a85f45', [[A[j_], B[j_], B[(j_ + 1) % 10], A[(j_ + 1) % 10]]], m)
    # sand blown against the walls' feet, stones in it, and what will grow there
    for edge, q in ((left, -1), (right, 1)):
        line_ = [p for p in edge if -180 < p[1] < 128]
        rows = []
        for x, z in line_:
            g = 0.55 + 0.9 * max(0.0, fbm(x, z, 19, 6) + 0.1)
            rows.append([(x - q * (0.9 + 1.5 * g), 0.015, z), (x - q * 0.7 * g, 0.16 * g, z), (x + q * 0.45, 0.62 * g, z), (x + q * 1.9, 1.25 * g, z)])
        for A, B in zip(rows, rows[1:]):
            for k in range(3):
                b.solid('DECO_land_drifts__Sand_b98a5e', [[A[k], B[k], B[k + 1], A[k + 1]]], (A[k][0], -99, A[k][2]))
        for x, z in line_[::2]:
            R.rubble(b, 'DECO_rocks__Strata_9c5a42', x + q * 0.9, z + seen.uniform(-3, 3), 0.1, 3, 1.1, (0.3, 0.85), seen)
        R.tufts(b, lambda: (lambda p: (p[0] - q * (0.5 + 0.9 * seen.random()), p[1] + seen.uniform(-2, 2)))(seen.choice(line_)), 55, seen, 'Turf_8f8048', (0.3, 0.75), 0.05)
    for k in range(9):
        z, q = -170 + k * 26 + seen.uniform(-5, 5), 1 if k % 2 else -1
        if z < 60:
            b.prop('Art/Flora/Plants/DeadScrub', mid(z) + q * (half(z) - 0.4), 0, z, None, seen.uniform(0.9, 1.4))
    # those who came before
    ware, rnd = 'Concrete_b0886e_dim', b.random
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
