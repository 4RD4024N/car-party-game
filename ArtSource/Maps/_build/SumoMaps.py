"""The six sumo maps, each a recipe over its plan (ArtSource/Maps/SumoPlans/<id>.json).
blender -b --python ArtSource/Maps/_build/SumoMaps.py -- [id ...]   -> Assets/_Game/Art/Arenas/Sumo/<id>.fbx and SumoPlans/<id>.built.json
Then Unity's Car Party > Maps > Sumo > Rebuild All Sumo Maps.
Every map is a real place at its real size: worn dark ground, one or two colours that mean something, the rest from nature. The edge you
fall over always has a tone the floor has not."""
import bpy, json, math, os, sys
from mathutils import Vector, noise
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import SumoKit
from SumoKit import Builder, outline, inside, off_line, off_loop, walk, moved

HERE = os.path.dirname(os.path.abspath(__file__))
PLANS = os.path.normpath(os.path.join(HERE, '..', 'SumoPlans'))
OUT = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'Assets', '_Game', 'Art', 'Arenas', 'Sumo'))

PALM = ['Art/Flora/Plants/JunglePalm', 'Art/Flora/Plants/JunglePalmTall', 'Art/Flora/Plants/JungleKapok']
SHORE = ['Art/Flora/Plants/ShorePalm', 'Art/Flora/Plants/ShorePalmTall']
SPRUCE = ['Art/Drift/TeaGenerated/Vegetation/KitSpruceTall', 'Art/Drift/TeaGenerated/Vegetation/KitSpruceMid', 'Art/Drift/TeaGenerated/Vegetation/KitSpruceYoung']
STREET = ['Art/Flora/StreetTree_Round', 'Art/Flora/StreetTree_Tall']
CACTUS = ['Art/Drift/CanyonGenerated/Vegetation/Cactus0', 'Art/Drift/CanyonGenerated/Vegetation/Cactus1']
SCRUB = ['Art/Drift/CanyonGenerated/Vegetation/Scrub0', 'Art/Drift/CanyonGenerated/Vegetation/Scrub1']
MESA = 'Art/Trackside/Prefabs/TK_Mesa'
BUSH = ['Art/Flora/Bush_Round', 'Art/Flora/Bush_Wide', 'Art/Flora/Bush_Flowering']


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def rough(x, z, size, seed=0.0):
    return noise.noise(Vector((x / size, seed, z / size)))


def near_path(p, path):
    return min(off_line(p, a, b) for a, b in zip(path, path[1:]))


def country(b, valley, foot, far, rise, highs=(), wave=1.2, plateau=None):
    """Land that lies `valley` deep round the platform and climbs from `foot` to `far` metres out to `rise`.
    highs: (path, height, reach): behind such a guarded side the land stays up instead."""
    memo = {}

    def height(x, z):
        key = (round(x, 2), round(z, 2))
        if key in memo:
            return memo[key]
        d = b.from_floor((x, z))
        y = lerp(valley, rise, smooth(foot, far, d)) + rough(x, z, 23) * wave * smooth(2, 30, d) + rough(x, z, 71, 5) * wave * 3 * smooth(30, 120, d)
        for path, up, reach in highs:
            e = near_path((x, z), path)
            # up only behind it: as near to the wall as to the floor
            k = 1 - smooth(1.5, reach, e - d)
            if k > 0:
                y = lerp(y, up + rough(x, z, 19, 2) * 0.35 * smooth(3, 14, d) + rough(x, z, 71, 5) * wave * 3 * smooth(40, 130, d), k)
        if d == 0:
            y = min(y, -0.35) if y > -0.35 else y
        memo[key] = y
        return y
    return height


def turned(x, z, yaw):
    """(right, ahead) of something at a spot, turned like a box is: into the plan."""
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    return lambda a, b: (x + a * c + b * s, z - a * s + b * c)


def upright(x, y, z, yaw, lean=0.0):
    """place() of a slab that stands: a along yaw, depth across it."""
    at = turned(x, z, yaw)

    def place(a, up, e):
        q = at(a, e + up * lean)
        return (q[0], y + up, q[1])
    return place


def ring(x, z, r, n=40):
    return [(x + r * math.cos(2 * math.pi * i / n), z + r * math.sin(2 * math.pi * i / n)) for i in range(n)]


def spaced(path, gap):
    """Points `gap` apart along a line, however finely it is drawn."""
    out, left = [path[0]], gap
    for a, b in zip(path, path[1:]):
        d, at = math.dist(a, b), 0.0
        while d - at >= left:
            at += left
            out.append((lerp(a[0], b[0], at / d), lerp(a[1], b[1], at / d)))
            left = gap
        left -= d - at
    return out


def blots(b, spots, colours, on=lambda f: True):
    """Broad soft-edged tones in a floor: (x, z, radius)."""
    out = []
    for i, (x, z, r) in enumerate(spots):
        s, k = b.random.uniform(0, 6), b.random.uniform(0.45, 0.8)
        o = [(x + r * (1 + 0.2 * math.sin(3 * a + s) + 0.09 * math.sin(7 * a + s)) * math.cos(a), z + r * k * (1 + 0.17 * math.cos(2 * a + s) + 0.08 * math.sin(6 * a)) * math.sin(a))
             for a in [2 * math.pi * j / 34 for j in range(34)]]
        out.append((o, colours[i % len(colours)], on))
    return out


def blocks(b, path, y, long, high, thick, colours, name='kerbs', gap=0.12):
    """Short barriers one after another, in turn in each colour."""
    line = walk(path, long)
    for i, (p, q) in enumerate(zip(line, line[1:])):
        m = ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2)
        b.box(f'SOLID_{name}__{colours[i % len(colours)]}', m[0], (y(m) if callable(y) else y) - 0.1, m[1], math.dist(p, q) - gap, high + 0.1, thick,
              math.degrees(math.atan2(-(q[1] - p[1]), q[0] - p[0])), taper=0.05)


def container(b, x, y, z, yaw, colour, pre='DECO', long=6.1, name='box'):
    """A shipping container: ribbed walls in a frame of its own darker tone."""
    at = turned(x, z, yaw)
    r, g, h = [int(colour[i:i + 2], 16) for i in (0, 2, 4)]
    dark = ''.join('%02x' % int(v * 0.72) for v in (r, g, h))
    b.box(f'{pre}_{name}__Corrugated_{colour}', x, y + 0.06, z, long - 0.16, 2.46, 2.3, yaw)
    for q in (-1, 1):
        for up in (0, 2.42):
            p = at(0, q * 1.16)
            b.box(f'DECO_{name}frame__Metal_{dark}', p[0], y + up, p[1], long, 0.18, 0.18, yaw, bottom=True)
        for e in (-1, 1):
            p = at(e * (long / 2 - 0.09), q * 1.16)
            b.box(f'DECO_{name}frame__Metal_{dark}', p[0], y, p[1], 0.2, 2.6, 0.2, yaw)


def crag(b, x, z, r, h, y=-5.2, material='Cliff_86b4c9', cap='Snow_cfdbe4', pre='DECO', name='bergs'):
    """A lump of rock or ice with a cap of its own."""
    n = 9
    foot = [(x + r * b.random.uniform(0.75, 1.1) * math.cos(2 * math.pi * i / n), z + r * b.random.uniform(0.7, 1.1) * math.sin(2 * math.pi * i / n)) for i in range(n)]
    dx, dz = b.random.uniform(-0.25, 0.25) * r, b.random.uniform(-0.25, 0.25) * r
    mid = [(x + dx * 0.4 + (p[0] - x) * 0.78, y + h * b.random.uniform(0.45, 0.62), z + dz * 0.4 + (p[1] - z) * 0.78) for p in foot]
    top = [(x + dx + (p[0] - x) * 0.34, y + h * b.random.uniform(0.86, 1.05), z + dz + (p[1] - z) * 0.34) for p in foot]
    c = (x, y + h * 0.3, z)
    lo = [(p[0], y, p[1]) for p in foot]
    b.solid(f'{pre}_{name}__{material}', [[lo[i], lo[(i + 1) % n], mid[(i + 1) % n], mid[i]] for i in range(n)], c)
    b.solid(f'{pre}_{name}cap__{cap}', [[mid[i], mid[(i + 1) % n], top[(i + 1) % n], top[i]] for i in range(n)] + [top], c)


def beam(b, part, p, q, t):
    p, q = Vector(p), Vector(q)
    d = (q - p).normalized()
    u = d.cross(Vector((0, 1, 0)) if abs(d.y) < 0.95 else Vector((1, 0, 0))).normalized() * t / 2
    v = u.cross(d).normalized() * t / 2
    c = [u + v, v - u, -u - v, u - v]
    b.solid(part, [[tuple(p + c[i]), tuple(p + c[(i + 1) % 4]), tuple(q + c[(i + 1) % 4]), tuple(q + c[i])] for i in range(4)] + [[tuple(p + e) for e in c], [tuple(q + e) for e in c]])


# --- the maps -------------------------------------------------------------------------------------------------------------------

STACK = ['7f3a30', '2f536c', 'a86f34', '4c6455', '8f9494', '35454f']


def slab_of_ice(b, x, y, z, w, h, d, yaw, lean, pre='SOLID'):
    """A plate of ice pushed up on its edge."""
    at = turned(x, z, yaw)
    P = lambda a, up, e: (at(a, e + up * lean)[0], y + up, at(a, e + up * lean)[1])
    lo = [P(a, 0, e) for a, e in ((-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2))]
    hi = [P(a, h * k, e) for a, e, k in ((-w * 0.38, -d / 2, 1.0), (w * 0.3, -d / 2, 0.82), (w * 0.3, d / 2, 0.82), (-w * 0.38, d / 2, 1.0))]
    b.solid(f'{pre}_ridge__Cliff_86b4c9', [[lo[i], lo[(i + 1) % 4], hi[(i + 1) % 4], hi[i]] for i in range(4)] + [hi])


def ice_hole(b, plan):
    """A floe in a frozen strait, broken open in the middle; an icebreaker lies beside it."""
    hole = outline(plan['floors'][0]['holes'][0])
    ice, blue = 'Cliff_7fa9bd', 'Cliff_3f7690'
    lanes = [(outline(p), ice) for p in plan['patches'] if 'cart' in p['what']]
    ponds = [([(x + r * (1 + 0.22 * math.sin(3 * a + s)) * math.cos(a), z + r * k * (1 + 0.18 * math.cos(2 * a + s)) * math.sin(a)) for a in [2 * math.pi * i / 26 for i in range(26)]], ice)
             for x, z, r, k, s in ((-28, 14, 6, 0.8, 0), (-15, -24, 9, 0.5, 1), (27, -19, 7, 0.7, 2), (-31, -16, 4, 1, 4), (9, -27, 5, 0.6, 5))]
    layers = [(-1.3, 'Snow_b9c8d2'), (-4.2, 'Cliff_7fa9bd'), (-99, 'Cliff_4b7f98')]
    b.floors(lambda f: ('Snow', 'Snow_bccad4'), band=1.4, edge=blue, skirt=layers, below=-9.0, bulge=0.9, rows=6, patches=lanes + ponds)
    ship_at = (4, 62)
    base = country(b, -9.0, 42, 120, 13.0, (), wave=3.0)

    def land(x, z):
        y = base(x, z)
        return y + 26 * smooth(110, 230, math.hypot(x, z)) * (0.6 + rough(x, z, 60, 9))
    b.land(land, 'Snow_b4c3ce', steep='Cliff_59636b', steep_at=0.8)
    b.water(-4.6, 280)
    for r in plan['rails']:
        b.wall(r['path'], 0, 1.15, 1.5, 'Snow_a9bac6', name='bank', step=2.0, rough=0.45, inset=-0.7)
        for p in spaced(moved(r['path'], -0.7, False), 11):
            b.cylinder('DECO_markers__Metal_3a4248', p[0], 0.9, p[1], 0.09, 1.5, 8)
            b.cylinder('DECO_markers__Paint_c4542a', p[0], 2.1, p[1], 0.1, 0.35, 8)
    # the only cover: a pressure ridge
    for dx, dz, w, h, yaw, lean in ((-2.0, 0.2, 3.0, 2.3, 20, 0.3), (0.3, -0.6, 3.4, 2.9, -12, -0.25), (1.8, 0.7, 2.6, 1.9, 40, 0.35), (-0.4, 1.5, 3.2, 1.7, 5, 0.5)):
        slab_of_ice(b, -23.6 + dx, -0.2, -1.1 + dz, w, h, 1.1, yaw, lean)
    ship(b, ship_at[0], ship_at[1], hull=('8c3426', '8c3426', 'd8d6cc'), house='d8d6cc', funnel='c4542a', cargo=0, long=84)
    # ice about: broken plates near, a few bergs far
    spots = [(-52, 10), (-54, -22), (-30, -50), (4, -47), (34, -48), (55, -24), (60, 22), (-50, 38)]
    for i, (x, z) in enumerate(spots):
        for k in range(3):
            q = (x + b.random.uniform(-7, 7), z + b.random.uniform(-7, 7))
            if b.from_floor(q) > 5:
                crag(b, q[0], q[1], b.random.uniform(2.5, 6), b.random.uniform(0.9, 1.5), -5.0, 'Cliff_86b4c9', 'Snow_b9c8d2')
    for i, (x, z, r, h) in enumerate(((-78, 30, 11, 15), (70, -52, 13, 19), (-66, -58, 9, 9), (84, 18, 9, 11))):
        crag(b, x, z, r, h)
    b.scatter(SPRUCE, 150, lambda x, z: b.from_floor((x, z)) > 62 and land(x, z) > -1.5, land, 5, (0.8, 1.35), 185)
    for x, z, r in ((9, 4, 1.8), (15, 9, 1.2), (-1, 13, 1.3), (12, -8, 1.5)):
        if inside((x, z), hole) and off_loop((x, z), hole) > r + 1:
            crag(b, x, z, r, 0.8, -5.0, 'Cliff_86b4c9', 'Snow_b9c8d2')


def tyres(b, x, z, y, pre='SOLID', n=4, white=1):
    """A pile of tyres, one of them painted."""
    for k in range(n):
        b.lathe(f"{pre}_tyres__Paint_{'d5d3ca' if k == white else '26292c'}", x, y + k * 0.32, z, [(0.38, 0), (0.52, 0.05), (0.52, 0.27), (0.38, 0.32)], 12)


def paddock(b, plan):
    """The two yards of an old circuit in the woods, a river between them."""
    dark, worn, white, red = 'Asphalt_4b5158', 'Asphalt_5b6166', 'Paint_dcdad2', 'Paint_b5382e'
    west, east = (lambda f: f['ground'] == 'Paving'), (lambda f: f['ground'] == 'Earth')
    line = 'Concrete_d5d3ca'
    bays = [([(x, z), (x + 0.22, z), (x + 0.22, z + 6), (x, z + 6)], line, west) for z, xs in ((14, range(-38, -17, 4)), (-22, range(-34, -17, 4))) for x in xs]
    bays += [([(16.5, z), (22.5, z), (22.5, z + 0.22), (16.5, z + 0.22)], line, east) for z in range(-28, 30, 4) if not -23 < z < -8 and not 4 < z < 20]
    old = [([(-42, -16), (-28, -19), (-24, -12), (-39, -8)], worn, west), ([(-24, 4), (-14, 6), (-14, 14), (-22, 12)], worn, west), ([(24, 18), (38, 22), (35, 31), (23, 28)], worn, east), ([(27, -26), (36, -24), (38, -14), (29, -18)], worn, east)]
    looks = {'Paving': ('Asphalt', dark), 'Earth': ('Asphalt', dark), 'Stone': ('Concrete', 'Concrete_8d8e89'), 'WoodPlanks': ('Metal', 'Metal_5a666c')}
    joints = [([(x, -30), (x + 0.25, -30), (x + 0.25, 0), (x, 0)], 'Metal_3f484d', lambda f: f['ground'] == 'WoodPlanks') for x in range(-12, 15, 3)]
    b.floors(lambda f: looks[f['ground']], band=0.9, edge=white, skirt=[(-1.0, 'Concrete_9a9a94'), (-99, 'Stone_74726a')], below=-9.0, patches=bays + joints + old)
    b.kerb((red, white), 0.9)
    land = country(b, -9.5, 8, 46, 4.5, (), wave=2.2)
    b.land(land, 'Turf_4c7a35', steep='Cliff_75736a', steep_at=0.72, paint=lambda x, z, y, up: 'Gravel_8d8674' if y < -6.2 else 'Turf_5b8538' if rough(x, z, 26, 3) > 0.12 else None)
    b.water(-7.2, 280)
    for x in (-6.4, 7.4):
        b.box('SOLID_piers__Concrete_8d8e89', x, -10, 12, 2.0, 9.4, 13.2)
    for z in (-21.4, -9.6):   # girders under the steel bridge
        b.box('SOLID_girder__Metal_7a3f30', 0.5, -2.2, z, 26, 2.0, 0.5, bottom=True)
        for x in range(-11, 13, 3):
            b.box('DECO_girder__Metal_64352a', x + 0.5, -2.2, z + (0.3 if z > -15 else -0.3), 0.25, 2.0, 0.25, bottom=True)
    for x in (-6, 7):
        b.box('SOLID_piers__Concrete_8d8e89', x, -10, -15.5, 1.6, 7.9, 11)
    for r in plan['rails']:
        on = abs(r['path'][0][1] - 12) < 7.5 and abs(r['path'][0][0]) < 15
        y = (lambda p: b.ground.at((p[0], 12))[0]) if on else 0
        inset = 0.4 if r['path'][0][1] < 6 and on else -0.4 if on else -0.45 if r['path'][0][1] > 0 else 0.45
        blocks(b, moved(r['path'], inset, False), y, 3.0, 1.0, 0.55, ('Concrete_a9a9a2', 'Concrete_a9a9a2', 'Concrete_a9a9a2', red), gap=0.06)
    # race control: the pivot of the west yard
    x, z, yaw = -27.5, 1, 20
    b.box('SOLID_control__Concrete_b9b7ae', x, -0.1, z, 5, 6.2, 7, yaw)
    b.box('DECO_control__Glass_26343c', x, 6.1, z, 5.6, 2.0, 7.6, yaw, bottom=True)
    b.box('DECO_control__Concrete_b9b7ae', x, 8.1, z, 6.6, 0.45, 8.6, yaw, bottom=True)
    at = turned(x, z, yaw)
    for a in (-2.85, 2.85):
        for e in (-3.8, -1.3, 1.3, 3.8):
            p = at(a, e)
            b.box('DECO_control__Metal_3a4248', p[0], 6.1, p[1], 0.2, 2.0, 0.2, yaw, bottom=True)
    for a, e, w, d in ((0, -3.52, 1.4, 0.1), (2.52, 1.2, 0.1, 2.6)):
        p = at(a, e)
        b.box('DECO_control__Metal_3a4248', p[0], 0, p[1], w, 2.4, d, yaw)
    b.box('DECO_controlband__' + red, x, 4.6, z, 5.12, 0.5, 7.12, yaw, bottom=True)
    b.cylinder('DECO_mast__Metal_8a9296', *[at(1.5, 2.5)[0], 8.5, at(1.5, 2.5)[1]], 0.09, 5, 8)
    # pit garages close the west side, a workshop part of the east
    garages(b, -46, 3, 6, 24, 0, 5)
    garages(b, 41, 8, 6, 12, 172, 3)
    for k in range(7):
        a = 2 * math.pi * k / 7
        tyres(b, 25.5 + 1.15 * math.cos(a), -9 + 1.15 * math.sin(a), 0, white=1)
    tyres(b, 25.5, -9, 0, n=5)
    at = turned(28, 15, 20)
    for i in range(3):
        for q in (-0.75, 0.75):
            p = at(q, (i - 1) * 2.35)
            b.box('SOLID_blocks__Concrete_a9a9a2', p[0], -0.1, p[1], 1.4, 1.1, 2.25, 20, taper=0.03)
        if i != 1:
            p = at(0, (i - 1) * 2.35)
            b.box('SOLID_blocks__Concrete_9a9a94', p[0], 1.0, p[1], 1.4, 1.0, 2.25, 24, taper=0.03)
    # stands on the far bank, looking over the river
    b.prop('Art/TrackKit/Prefabs/Stand_Timber', -14, land(-14, 58) - 0.2, 58, 180)
    b.prop('Art/TrackKit/Prefabs/Stand_Timber', 14, land(14, 58) - 0.2, 58, 180)
    clear = [(-14, 58, 17), (14, 58, 17)]
    b.scatter(SPRUCE, 190, lambda x, z: b.from_floor((x, z)) > 21 and land(x, z) > -3, land, 5, (0.7, 1.2), 165, clear)
    b.scatter(BUSH, 40, lambda x, z: 12 < b.from_floor((x, z)) < 45 and land(x, z) > -5, land, 4, (0.9, 1.5), 90, clear)
    b.scatter(ROCKS, 26, lambda x, z: 7 < b.from_floor((x, z)) < 40, land, 6, (0.8, 1.8), 85, clear)


ROCKS = [f'TrackGen/Biomes/Rocks/Rock{i}_Base' for i in range(3)]


def garages(b, x, z, w, d, yaw, n):
    """A row of pit garages: doors on the side that looks along +x of its yaw."""
    b.box('SOLID_garage__Plaster_b4b1a6', x, -0.3, z, w, 5.0, d, yaw)
    b.box('DECO_garage__Metal_4a5358', x, 4.7, z, w + 1.2, 0.5, d + 0.8, yaw, bottom=True)
    at = turned(x, z, yaw)
    for i in range(n):
        p = at(w / 2 + 0.03, (i - (n - 1) / 2) * d / n)
        b.box('DECO_garagedoor__Corrugated_7f878a', p[0], 0, p[1], 0.12, 3.3, d / n - 1.0, yaw)
        b.box('DECO_garagesign__Paint_b5382e', p[0], 3.55, p[1], 0.12, 0.3, d / n - 1.0, yaw, bottom=True)


def container_dock(b, plan):
    """Three piers of a container port, on two levels."""
    yellow, dark = 'Paint_c9982a', 'Concrete_4a4f52'
    looks = {'Gravel': ('Concrete', 'Concrete_7f8280'), 'Paving': ('Asphalt', 'Asphalt_4e504c'), 'Turf': ('Concrete', 'Concrete_7f8280'), 'ConcretePanels': ('Metal', 'Metal_56636a'), 'Stone': ('Concrete', 'Concrete_696d6d')}
    on = lambda *g: (lambda f: f['ground'] in g)
    lines = []
    for x0, x1, z in ((-43, -8, 26.5), (8, 31, 26.5), (-43, -8, 0), (8, 43, 0), (-32, -8, -27.5), (8, 43, -29)):  # lanes and bays
        lines.append(([(x0, z - 0.22), (x1, z - 0.22), (x1, z + 0.22), (x0, z + 0.22)], 'Concrete_c9c8c0', on('Gravel', 'Paving', 'Turf')))
    for x0, z0, x1 in ((-40, 27.5, -10), (10, 27.5, 28), (-30, -36, -9), (9, -36, 24)):
        for i in range(int((x1 - x0) / 3.4) + 1):
            x = x0 + i * 3.4
            lines.append(([(x, z0), (x + 0.3, z0), (x + 0.3, z0 + 6.4), (x, z0 + 6.4)], 'Concrete_b98d2c', on('Gravel', 'Turf')))
    for x0 in (-28, 24):  # turning circle, hatched
        lines += [(ring(x0, 0, 2.2, 24), 'Asphalt_4e504c', on('Paving')), (ring(x0, 0, 2.7, 24), 'Concrete_b98d2c', on('Paving'))]
    lines += [([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], m, on(g)) for x0, z0, x1, z1, m, g in ((-37, 19.5, -24, 25, 'Concrete_8b8d89', 'Gravel'), (12, 28, 20, 33, 'Concrete_737674', 'Gravel'),
              (-41, -5, -33, -1.5, 'Asphalt_5b5d57', 'Paving'), (14, 1.5, 23, 5, 'Asphalt_5b5d57', 'Paving'), (27, -38, 36, -31, 'Concrete_8b8d89', 'Turf'), (-26, -25, -17, -20, 'Concrete_737674', 'Turf'))]
    b.floors(lambda f: looks[f['ground']], band=0.9, edge=yellow, skirt=[(0.9, dark), (0.5, yellow), (-0.7, dark), (-1.1, yellow), (-99, dark)], below=-8.0, patches=lines)
    land = country(b, -11, 160, 235, 9, (), wave=1.5)
    b.land(land, 'Turf_5a6f45', steep='Cliff_6e6f6a', near=9)
    b.water(-4.4, 290)
    for r in plan['rails']:
        p = r['path']
        q = lambda e: b.ground.at((max(-45.4, min(45.4, e[0] * 0.985)), e[1] * 0.985))[0]
        blocks(b, p, q, 2.6, 1.05, 0.6, ('Concrete_9c9d98', 'Concrete_9c9d98', 'Concrete_b98d2c'))
    for s, y, col in zip(plan['solids'], (1.5, 0), ('2f536c', '7f3a30')):
        x, z, w, d, _ = s['box']
        container(b, x, y, z, 0, col, 'SOLID', 5.6, 'cover')
    # tyres along the piers
    for z0, xs in ((35.1, range(-38, 28, 6)), (-41.1, range(22, 37, 5)), (-37.1, range(-26, -6, 5))):
        for x in xs:
            b.lathe('DECO_fenders__Paint_1f2224', x, -2.6, z0 + (0.4 if z0 > 0 else -0.4), [(0.5, 0), (0.62, 0.25), (0.62, 1.75), (0.5, 2.0)], 10)
    # the quay to the north: stacks and cranes
    b.box('DECO_quay__Concrete_777a78', 0, -12, 92, 230, 13.2, 60)
    b.box('DECO_quayedge__' + yellow, 0, 1.2, 62.3, 230, 0.25, 0.9)
    for i in range(24):
        x, z = -98 + (i % 12) * 17.5, 76 + (i // 12) * 13
        for k in range(1 + (i * 7 % 4)):
            for e in (0, 1):
                container(b, x, 1.2 + k * 2.6, z + e * 2.6, 0, STACK[(i * 5 + k * 3 + e) % 6], long=12.2, name='stack')
    for x in (-62, 8, 74):
        crane(b, x, 1.2, 66, 'a4482c' if x == 8 else '2f536c')
    # out on the water: the ship, and stacks on a barge
    ship(b, 6, -84)
    for x, z, yaw in ((-88, 6, 80), (92, 14, 100)):
        b.box('DECO_barge__Metal_35454f', x, -5, z, 34, 2.6, 12, yaw)
        at = turned(x, z, yaw)
        for i in range(4):
            for k in range(1 + i % 3):
                for e in (-1.3, 1.3):
                    q = at(-10.5 + i * 7, e)
                    container(b, q[0], -2.4 + k * 2.6, q[1], yaw, STACK[(i + k * 2 + (e > 0)) % 6], name='stack')
    for x, z, col in ((-58, 40, '9c3a2e'), (58, 38, '3f6b4c'), (-54, -34, '3f6b4c'), (62, -30, '9c3a2e'), (0, -58, 'b98d2c')):
        b.lathe(f'DECO_smooth_buoys__Paint_{col}', x, -5.2, z, [(1.5, 0), (1.6, 1.2), (0.6, 1.7), (0.45, 4.2), (0.0, 4.6)], 12)


def crane(b, x, y, z, colour):
    """A ship-to-shore crane: four legs, a boom over the water, a cab under it."""
    m = f'DECO_cranes__Metal_{colour}'
    for dx in (-7, 7):
        for dz in (0, 14):
            b.box(m, x + dx, y, z + dz, 1.3, 26, 1.3)
        b.box(m, x + dx, y + 11, z + 7, 1.0, 1.2, 14)
    for dz in (0, 14):
        b.box(m, x, y + 25, z + dz, 15.3, 1.6, 1.4, bottom=True)
        beam(b, m, (x - 7, y + 12, z + dz), (x + 7, y + 25, z + dz), 0.7)
    for dx in (-2.2, 2.2):
        b.box(m, x + dx, y + 26.4, z - 10, 1.0, 1.8, 62, bottom=True)
        beam(b, m, (x + dx, y + 40, z + 4), (x + dx, y + 28, z - 36), 0.45)
        beam(b, m, (x + dx, y + 26, z + 4), (x + dx * 0.6, y + 40, z + 4), 0.9)
    b.box('DECO_cranecab__Paint_c9c8c0', x, y + 22.4, z - 14, 3, 3, 3, bottom=True)
    for dx in (-1.4, 1.4):
        beam(b, 'DECO_cranerope__Metal_3b444d', (x + dx, y + 26, z - 22), (x + dx, y + 14.4, z - 22), 0.14)
    container(b, x, y + 11.7, z - 22, 0, '7f3a30', long=12.2, name='lifted')


def ship(b, x, z, hull=('7f3a30', '26323a', 'c9c8c0'), house='c9c8c0', funnel='2f536c', cargo=12, long=118):
    w = 17
    line = [(-long / 2, -w / 2), (long / 2 - 16, -w / 2), (long / 2 - 6, -w * 0.28), (long / 2, 0), (long / 2 - 6, w * 0.28), (long / 2 - 16, w / 2), (-long / 2, w / 2)]
    ring_at = lambda y, k: [(x + p[0] * k, y, z + p[1] * k) for p in line]
    for m, lo, hi, k0, k1 in (('Metal_' + hull[0], -5.4, -2.6, 0.93, 0.97), ('Metal_' + hull[1], -2.6, 4.2, 0.97, 1.0), ('Paint_' + hull[2], 4.2, 5.2, 1.0, 1.006)):
        u, v = ring_at(lo, k0), ring_at(hi, k1)
        n = len(line)
        b.solid(f'DECO_ship__{m}', [[u[i], u[(i + 1) % n], v[(i + 1) % n], v[i]] for i in range(n)] + [v])
    s = -long / 2 + 11
    if not cargo:
        s = -4
    for lo, high, a, d in ((4.6, 5.2, 16, 15), (9.8, 3.4, 13, 14), (13.2, 3.0, 11, 13)):
        b.box('DECO_ship__Paint_' + house, x + s, lo, z, a, high, d)
        for q in (-1, 1):
            b.box('DECO_ship__Glass_1f2c33', x + s, lo + high - 1.7, z + q * d / 2, a - 1.6, 0.9, 0.12, bottom=True)
    b.box('DECO_ship__Glass_1f2c33', x + s, 16.2, z, 11.4, 1.7, 17, bottom=True)
    b.box('DECO_ship__Paint_' + house, x + s, 17.9, z, 12.4, 0.4, 17.6, bottom=True)
    b.cylinder('DECO_ship__Paint_' + funnel, x + s - 9.5, 9, z, 2.0, 9, 14, 1.7)
    b.cylinder('DECO_ship__Metal_1f2224', x + s - 9.5, 18, z, 1.75, 1.0, 14)
    b.cylinder('DECO_ship__Metal_8a9296', x + s, 18.2, z, 0.35, 9, 8, 0.15)
    b.box('DECO_ship__Metal_8a9296', x + s, 24, z, 0.4, 0.4, 5, bottom=True)
    if not cargo:   # a deck crane fore and aft
        for q in (-26, 22):
            b.cylinder('DECO_ship__Metal_b98d2c', x + q, 5, z, 0.9, 6, 10)
            beam(b, 'DECO_ship__Metal_b98d2c', (x + q, 10.6, z), (x + q + 11, 15, z + 2), 0.8)
    for i in range(cargo):
        for j in range(5):
            for k in range(1 + (i * 3 + j) % 4):
                container(b, x - 36 + i * 6.6, 4.8 + k * 2.6, z + (j - 2) * 2.7, 0, STACK[(i * 2 + j + k * 5) % 6], name='cargo')


def black_cove(b, plan):
    """A spit of black sand in a volcanic bay."""
    floor = outline(plan['floors'][0])

    def inner(p):
        o = outline(p)
        c = (sum(q[0] for q in o) / len(o), sum(q[1] for q in o) / len(o))
        out = []
        for q in o:
            k = next((k for k in range(40) if inside((lerp(q[0], c[0], k / 40), lerp(q[1], c[1], k / 40)), floor)
                      and off_loop((lerp(q[0], c[0], k / 40), lerp(q[1], c[1], k / 40)), floor) > 3.0), 40)
            out.append((lerp(q[0], c[0], k / 40), lerp(q[1], c[1], k / 40)))
        return out
    rock, looks = 'Cliff_3d3c3e', ['Gravel_5f5c57', 'Gravel_5f5c57', 'Turf_4a6b33']
    b.floors(lambda f: ('Sand', 'Sand_4d4a49'), band=1.5, edge='Sand_b9ad94', skirt=[(-1.0, 'Cliff_57534f'), (-99, rock)], below=-7.5, bulge=1.8, rows=5,
             patches=[(inner(p), looks[i]) for i, p in enumerate(plan['patches'])]
             + blots(b, ((-38, 14, 8), (-22, -4, 9), (-36, -12, 7), (4, 4, 8), (8, -18, 7), (14, 25, 9), (36, 22, 6)), ('Sand_5b5753', 'Sand_403d3d')))
    base = country(b, -7.0, 78, 170, 24, (), wave=5)

    def land(x, z):
        cone = math.hypot(x + 70, z - 215)
        return base(x, z) + 70 * max(0.0, 1 - cone / 130) ** 1.35 - 16 * max(0.0, 1 - cone / 22)
    b.land(land, 'Turf_3f6a2f', steep=rock, steep_at=0.78, near=5, reach=280,
           paint=lambda x, z, y, up: 'Sand_4d4a49' if y < -1.8 else 'Gravel_4a4543' if y > 46 + 8 * rough(x, z, 20) else 'Turf_527a35' if up > 0.85 and rough(x, z, 30, 4) > 0.15 else None)
    b.water(-4.3, 300)
    # basalt for cover in the big lobe
    for dx, dz, r, h in ((-1.6, 0.4, 2.4, 2.4), (1.5, -0.6, 2.2, 1.8), (0.4, 1.9, 1.7, 1.4)):
        crag(b, -32 + dx, 1 + dz, r, h, -0.25, rock, 'Cliff_504e4e', 'SOLID', 'cover')
    # drift logs along the guarded shores
    for r in plan['rails']:
        inwards = inside(moved(r['path'], 1.2, False)[len(r['path']) // 2], floor)
        line = spaced(moved(r['path'], 1.1 if inwards else -1.1, False), 4.5)
        for i, (p, q) in enumerate(zip(line, line[1:])):
            m, yaw = ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2), math.degrees(math.atan2(-(q[1] - p[1]), q[0] - p[0]))
            beam(b, 'DECO_logs__Wood_7c6b58', (p[0], 0.3, p[1]), (q[0], 0.42, q[1]), 0.85)
            at = turned(m[0], m[1], yaw)
            u, v = at(-1.9, 0.25), at(2.2, -0.2)
            beam(b, 'DECO_logs__Wood_8f8070', (u[0], 0.95, u[1]), (v[0], 0.85 + 0.25 * (i % 2), v[1]), 0.62)
            b.box('COL_logs__none', m[0], -0.1, m[1], math.dist(p, q) + 0.1, 1.5, 0.8, yaw)
    # sea stacks and skerries, palms on the larger ones
    for i, (x, z, r, h) in enumerate(((-70, 32, 11, 13), (72, -30, 13, 19), (4, -52, 8, 5), (-64, -42, 10, 9), (12, 58, 12, 11), (78, 40, 9, 7), (-20, 50, 5, 3), (44, -46, 5, 4))):
        crag(b, x, z, r, h, -6.5, rock, 'Turf_3f6a2f' if h > 6 else 'Cliff_504e4e', name='stacks')
        for k in range(5):
            a = i + k * 1.4
            crag(b, x + r * 1.25 * math.cos(a), z + r * 1.2 * math.sin(a), b.random.uniform(1.2, 3.2), b.random.uniform(2.2, 4.2), -6.0, rock, 'Cliff_504e4e', name='stacks')
        if h > 6:
            b.prop(SHORE[i % 2], x, h - 6.9, z, scale=1.1)
    b.scatter(PALM, 130, lambda x, z: b.from_floor((x, z)) > 88 and -1.2 < land(x, z) < 34, land, 6, (0.8, 1.3), 215)


STRATA = [(1.6, 'Cliff_9a5239'), (0.7, 'Cliff_9d6446'), (-1.4, 'Cliff_83432f'), (-2.6, 'Cliff_ab7550'), (-4.8, 'Cliff_9a5239'), (-99, 'Cliff_66342a')]


def red_canyon(b, plan):
    """Terraces of red rock round a pool."""
    looks = {0: ('Dirt', 'Sand_9c7351'), 1: ('Stone', 'Cliff_96573f'), 2: ('Dirt', 'Sand_a87f5a'), 3: ('Stone', 'Cliff_8a4a35')}
    spread = [([(x + r * (1 + 0.25 * math.sin(3 * a + s)) * math.cos(a), z + r * k * math.sin(a)) for a in [2 * math.pi * i / 24 for i in range(24)]], col, (lambda y: lambda f: f.get('y') == y)(y))
              for x, z, r, k, s, col, y in ((-24, -20, 8, 0.5, 0, 'Sand_94683f', 0), (18, -28, 9, 0.35, 2, 'Sand_94683f', 0), (18, 26, 7, 0.4, 1, 'Sand_a07a50', 2))]
    b.floors(lambda f: looks[f['y']] if 'y' in f else ('Dirt', 'Sand_a98660'), band=0.9, edge='Paint_dccfb4', step='Cliff_5c2c22', skirt=STRATA, below=lambda l: -9.0, patches=spread)
    pit = lambda x, z: -13 < x < 13 and -10 < z < 12
    faces = [([(-26.4, 30.9), (-12.4, 30.9), (-12.4, 33.9), (4, 33.9)], 7.0, 9), ([(-33.9, 21.4), (-33.9, 14)], 7.0, 9)]
    land = country(b, -10.0, 12, 95, 3.0, (), wave=2.0)
    b.land(land, 'Sand_9c7351', steep='Cliff_83432f', steep_at=0.8, hole=pit, paint=lambda x, z, y, up: 'Sand_a87f5a' if rough(x, z, 30, 6) > 0.2 and up > 0.85 else None)
    b.water(-6.6, 0, poly=[(-12.6, -9.6), (12.6, -14.6), (12.6, 11.6), (-12.6, 11.6)])
    # the two rock faces, in the same layers as the terraces
    for path, h, _ in faces:
        for i, (p, q) in enumerate(zip(walk(path, 4.6), walk(path, 4.6)[1:])):
            m = ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2)
            yaw = math.degrees(math.atan2(-(q[1] - p[1]), q[0] - p[0]))
            y0 = (b.ground.at((m[0] + (0.8 if abs(q[0] - p[0]) < 1 else 0), m[1] - (0.8 if abs(q[1] - p[1]) < 1 else 0))) or (2,))[0]
            up = y0 - 0.3
            for k, (hh, col) in enumerate(((2.0, 'Cliff_9a5239'), (1.0, 'Cliff_9d6446'), (2.6, 'Cliff_83432f'), (0.9, 'Cliff_ab7550'), (1.4 + (i * 5 % 3) * 0.9, 'Cliff_9a5239'))):
                b.box('SOLID_face__' + col, m[0], up, m[1], math.dist(p, q) + 0.3, hh, 1.5 + 0.35 * ((i + k) % 3), yaw + (i * 7 % 5 - 2) * 1.5)
                up += hh
    for r in plan['rails']:
        if r['h'] > 2:
            continue
        y0 = b.ground.at((r['path'][0][0] * 0.96, (r['path'][0][1] + r['path'][-1][1]) / 2))[0]
        b.fence(r['path'], y0, 1.25, 'Wood_6b4d36', post=0.42, gap=2.8, thick=0.2)
    # mine tubs heaped with ore, for cover
    for s, ore in zip(plan['solids'], ('5d5752', '6b6259', '5d5752')):
        x, z, w, d, yaw = s['box']
        if d > w:
            w, d, yaw = d, w, yaw + 90
        y0 = b.ground.at((x, z))[0]
        b.box('SOLID_tubs__Metal_6e4632', x, y0 + 0.45, z, w * 0.86, 1.2, d * 0.8, yaw, taper=-0.12, bottom=True)
        b.box('COL_tubs__none', x, y0 - 0.1, z, w, 1.9, d, yaw)
        at = turned(x, z, yaw)
        for a in (-0.28, 0.28):
            for e in (-0.42, 0.42):
                q = at(a * w, e * d)
                ax = at(a * w, e * d + 0.12)
                beam(b, 'DECO_tubwheels__Metal_2c343c', (q[0], y0 + 0.42, q[1]), (ax[0], y0 + 0.42, ax[1]), 0.8)
        for k in range(7):
            q = at((k - 3) * w * 0.115, 0.22 * d * (-1) ** k)
            b.box(f'DECO_ore__Cliff_{ore}', q[0], y0 + 1.35, q[1], 0.75, 0.6 + 0.12 * (k % 3), 0.7, 40 * k, taper=0.25)
    # the mine: a headframe and a water tower on the hill behind
    hx, hz = -44, 34
    y = land(hx, hz)
    for dx, dz in ((-3, -3), (3, -3), (3, 3), (-3, 3)):
        beam(b, 'DECO_headframe__Wood_6b4d36', (hx + dx * 1.6, y - 1, hz + dz * 1.6), (hx + dx * 0.55, y + 17, hz + dz * 0.55), 0.7)
    for up, k in ((5, 1.35), (10.5, 0.98)):
        for a, c in (((-3, -3), (3, -3)), ((3, -3), (3, 3)), ((3, 3), (-3, 3)), ((-3, 3), (-3, -3))):
            beam(b, 'DECO_headframe__Wood_6b4d36', (hx + a[0] * k, y + up, hz + a[1] * k), (hx + c[0] * k, y + up, hz + c[1] * k), 0.45)
    b.box('DECO_headframe__Wood_7f6146', hx, y + 16.6, hz, 6, 0.6, 6, bottom=True)
    beam(b, 'DECO_headwheel__Metal_6e4632', (hx - 0.4, y + 19.4, hz), (hx + 0.4, y + 19.4, hz), 3.4)
    tx, tz = 54, 40
    y = land(tx, tz)
    for dx, dz in ((-2.4, -2.4), (2.4, -2.4), (2.4, 2.4), (-2.4, 2.4)):
        beam(b, 'DECO_tower__Wood_6b4d36', (tx + dx * 1.2, y - 1, tz + dz * 1.2), (tx + dx * 0.9, y + 10, tz + dz * 0.9), 0.6)
    b.lathe('DECO_tower__Wood_7f6146', tx, y + 10, tz, [(0.0, 0), (3.8, 0), (3.9, 5.5)], 16)
    for h in (1.2, 4.2):
        b.lathe('DECO_tower__Metal_6e4632', tx, y + 10 + h, tz, [(3.9, 0), (4.0, 0), (4.0, 0.3), (3.9, 0.3)], 16)
    b.lathe('DECO_tower__Metal_7d7468', tx, y + 15.5, tz, [(4.5, 0), (0.0, 2.6)], 16)
    for i, (x, z, k) in enumerate(((-98, 40, 1.3), (-60, 105, 1.6), (12, 112, 1.2), (80, 88, 1.7), (118, 10, 1.4), (96, -70, 1.2), (20, -110, 1.6), (-66, -96, 1.3), (-120, -30, 1.5))):
        mesa(b, x, z, 17 * k, 26 * k, land(x, z) - 2)
    clear = [(hx, hz, 9), (tx, tz, 8)]
    b.scatter(CACTUS, 44, lambda x, z: b.from_floor((x, z)) > 7, land, 9, (2.6, 4.2), 100, clear)
    b.scatter(SCRUB, 46, lambda x, z: b.from_floor((x, z)) > 5, land, 5, (1.6, 2.6), 85, clear)


def mesa(b, x, z, r, h, y):
    n = 13
    shape = [(math.cos(2 * math.pi * i / n) * b.random.uniform(0.82, 1.12), math.sin(2 * math.pi * i / n) * b.random.uniform(0.75, 1.05)) for i in range(n)]
    rows = [(1.7, 0), (1.12, 0.3), (1.0, 0.42), (0.98, 0.55), (0.93, 0.62), (0.92, 0.86), (0.86, 1.0)]
    cols = ['Sand_9c7351', 'Cliff_9a5239', 'Cliff_9d6446', 'Cliff_83432f', 'Cliff_9a5239', 'Cliff_66342a']
    at = [[(x + p[0] * r * k, y + h * t, z + p[1] * r * k) for p in shape] for k, t in rows]
    for lo, hi, m in zip(at, at[1:], cols):
        b.solid(f'DECO_mesas__{m}', [[lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]] for i in range(n)], (x, lo[0][1] - r, z))
    b.solid('DECO_mesas__Sand_a87f5a', [at[-1]], (x, y, z))


def roof_parking(b, plan):
    """The top three levels of a car park, over a town in the evening."""
    dark, pale, edge = 'Asphalt_50524d', 'Concrete_7b7c78', 'Paint_d8d4c6'
    at_level = lambda y: (lambda f: f.get('y') == y)
    low, high, deck = at_level(0), at_level(2.4), at_level(1.5)
    white = 'Concrete_cfcdc4'
    box = lambda x0, z0, x1, z1, m, on: ([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], m, on)
    lines = [box(x, 8.5, x + 0.2, 14.0, white, low) for x in range(4, 23, 3)] + [box(x, -14.0, x + 0.2, -8.5, white, low) for x in range(-22, -2, 3)]
    lines += [box(x, 29.6, x + 0.2, 35.0, white, high) for x in range(-6, 30, 3)] + [box(x, -34.0, x + 0.2, -28.6, white, deck) for x in range(-28, 7, 3)]
    lines += [box(x, -0.1, x + 2.2, 0.1, white, low) for x in range(-26, 40, 5) if abs(x - 13) > 6 and abs(x + 13) > 6]
    old = [box(18, -7, 27, -2.5, 'Asphalt_5b5d57', low), box(-26, 1, -20, 7, 'Asphalt_5b5d57', low), box(6, 17, 17, 23, 'Concrete_878883', high), box(-24, -27, -14, -21, 'Concrete_878883', deck)]
    looks = {'Earth': ('Asphalt', dark), 'Concrete': ('Concrete', pale), 'WoodPlanks': ('Concrete', pale), 'Asphalt': ('Concrete', 'Concrete_96968f')}
    storeys, y = [], 0.9
    while y > -12:
        storeys += [(y, 'Concrete_a3a199'), (y - 2.0, 'Paint_24282b')]
        y -= 3.0
    b.floors(lambda f: looks[f['ground']], band=0.7, edge=edge, step='Paint_a98a42', skirt=storeys + [(-99, 'Concrete_a3a199')], below=-12.0, patches=lines + old)
    street = -12.0
    land = lambda x, z: None if max(abs(x), abs(z)) > 250 else street
    lane = lambda u: u % 46 < 12
    b.land(land, 'Paver_84827b', near=11.5, reach=230, paint=lambda x, z, y, up: 'Asphalt_484a46' if lane(x) or lane(z) else None)
    for r in plan['rails']:
        p = r['path']
        b.wall(p, b.ground.at(((p[0][0] + p[-1][0]) / 2, p[0][1] * 0.97))[0], 1.1, 0.35, 'Concrete_a3a199', name='parapet')
    # air plants, where the plan has its cover
    for s in plan['solids']:
        x, z, w, d, yaw = s['box']
        at = turned(x, z, yaw)
        b.box('SOLID_plant__Concrete_8d8e89', x, -0.1, z, w, 0.4, d, yaw)
        for q in (-1, 0, 1):
            p = at(q * w / 3, 0)
            b.box('SOLID_plant__Metal_8f9698', p[0], 0.3, p[1], w / 3 - 0.25, 1.6, d - 0.4, yaw)
            for k in range(4):
                for e in (-1, 1):
                    g = at(q * w / 3, e * (d / 2 - 0.17))
                    b.box('DECO_plant__Metal_4d5558', g[0], 0.55 + k * 0.3, g[1], w / 3 - 0.8, 0.14, 0.1, yaw, bottom=True)
            b.cylinder('DECO_plant__Metal_4d5558', p[0], 1.9, p[1], 0.75, 0.16, 14)
    # stair head beside the low yard, lamps at the corners
    for x, z, y in ((44.2, -7, 0), (44.2, 9, 0), (-44.2, 8, 0), (-44.2, -8, 0), (38, 33, 2.4), (-38, -32, 1.5)):
        b.cylinder('DECO_lampposts__Metal_3a4248', x, street, z, 0.2, y - street + 7.5, 10)
        l = math.hypot(x, z)
        q = (x - x / l * 1.4, z - z / l * 1.4)
        beam(b, 'DECO_lampposts__Metal_3a4248', (x, y + 7.4, z), (q[0], y + 7.6, q[1]), 0.16)
        b.box('DECO_lamphead__Metal_3a4248', q[0], y + 7.5, q[1], 1.1, 0.22, 0.5, math.degrees(math.atan2(-z, x)), bottom=True)
        b.box('DECO_lamps__Glow_ffe2b0', q[0], y + 7.42, q[1], 0.9, 0.1, 0.36, math.degrees(math.atan2(-z, x)), bottom=True)
    walls = [('Brick_7d5546', 'b5aa98'), ('Plaster_a59b88', '8d8472'), ('Concrete_8b8c88', '74756f'), ('Plaster_8c8f8e', '6f7372'), ('Brick_8a6a52', 'b5aa98'), ('Plaster_b0a591', '948a76')]
    for i in range(-5, 6):
        for j in range(-5, 6):
            x, z = i * 46 + 29, j * 46 + 29
            d = b.from_floor((x, z))
            if d < 20 or d > 180:
                continue
            w, e = b.random.uniform(22, 29), b.random.uniform(22, 29)
            h = (b.random.uniform(9, 13) if d < 55 else b.random.uniform(13, 30) + max(0, d - 80) * b.random.uniform(0, 0.25))
            building(b, x, street, z, w, h, e, *walls[(i * 2 + j * 3) % 6])
    b.scatter(STREET, 60, lambda x, z: 5 < b.from_floor((x, z)) < 90 and (12.5 < x % 46 < 14.5 and not lane(z) or 12.5 < z % 46 < 14.5 and not lane(x)), lambda x, z: street, 8, (0.9, 1.2), 120)


def building(b, x, y, z, w, h, d, wall, trim):
    """A block of the town: glass set back behind piers and floor bands, plant on the roof."""
    kind = wall.split('_')[0]
    n = max(3, round(h / 3.6))
    b.box('DECO_glass__Glass_2b3740', x, y, z, w - 0.7, h - 0.2, d - 0.7)
    for i in range(n + 1):
        b.box(f'DECO_blocks__{wall}', x, y + i * h / n - (0.7 if i else 0), z, w, 1.5 if i < n else 1.7, d, bottom=True)
    for k in range(1, 5):
        t = (k / 5 - 0.5)
        b.box(f'DECO_blocks__{wall}', x + t * (w - 1.0), y, z, 1.1, h, d + 0.02)
        b.box(f'DECO_blocks__{wall}', x, y, z + t * (d - 1.0), w + 0.02, h, 1.1)
    for q in (-1, 1):
        for e in (-1, 1):
            b.box(f'DECO_blocks__{wall}', x + q * (w / 2 - 0.8), y, z + e * (d / 2 - 0.8), 1.7, h, 1.7)
    b.box(f'DECO_blocks__{kind}_{trim}', x, y + h + 0.9, z, w + 0.7, 0.35, d + 0.7, bottom=True)
    b.box('DECO_roofs__Metal_7d8485', x + w * 0.18, y + h + 1.2, z - d * 0.1, w * 0.28, 1.9, d * 0.3)
    # a few rooms with the light on
    for k in range(5):
        q, lvl = b.random.choice((-1, 1)), b.random.randrange(1, n)
        if b.random.random() < 0.5:
            b.box('DECO_rooms__Glow_f2c27c', x + (b.random.randrange(5) - 2) / 5 * (w - 1), y + lvl * h / n + 0.8, z + q * (d / 2 - 0.32), w / 5 - 1.4, h / n - 1.5, 0.08, bottom=True)
        else:
            b.box('DECO_rooms__Glow_f2c27c', x + q * (w / 2 - 0.32), y + lvl * h / n + 0.8, z + (b.random.randrange(5) - 2) / 5 * (d - 1), 0.08, h / n - 1.5, d / 5 - 1.4, bottom=True)


MAPS = {'ice-hole': ice_hole, 'paddock': paddock, 'container-dock': container_dock, 'black-cove': black_cove, 'red-canyon': red_canyon, 'roof-parking': roof_parking}


def make(name):
    plan = json.load(open(os.path.join(PLANS, name + '.json'), encoding='utf8'))
    b = Builder(plan, seed=sum(map(ord, name)))
    MAPS[name](b, plan)
    made = b.finish()
    os.makedirs(OUT, exist_ok=True)
    SumoKit.export(made, os.path.join(OUT, name + '.fbx'))
    starts = []
    for x, z, yaw in plan['spawns']:
        starts += [x, b.ground.at((x, z))[0], z, yaw]
    json.dump(dict(starts=starts, props=b.props, spin=getattr(b, 'spin', None) or {}), open(os.path.join(PLANS, name + '.built.json'), 'w'), indent=0)
    tris = sum(len(p.vertices) - 2 for o in made for p in o.data.polygons)
    print(f'[Sumo] {name}: {len(made)} parts, {tris} triangles, {len(b.props)} prefabs')


if __name__ == '__main__':
    asked = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    for name in asked or MAPS:
        make(name)
