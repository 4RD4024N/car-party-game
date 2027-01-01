"""Protect the king's four places: a moated castle under siege, a caravan town on a wadi, a monastery in the snow and a Roman harbour at low tide.
Each is laid out for one side and turned half round for the other, so neither king has the better house; what stands round about is not.
Points: king (red's, blue's), red and blue (their starts), nav."""
import math
from SumoPlaces import At, loft, panel, smooth, fbm, sea, cone, tyre_marks
from SumoTower import beam, rect
from SumoKit import Builder, inside, moved, walk
from PartyKit import bars, shut, stone

INK, FIRE = 'Void_17130f', 'Fire_ffa040'
TEAMS = ('Banner_a03026', 'Banner_2c4c86')


# --- the toolkit: a layout for one side and its twin ----------------------------------------------------------------------------

class Place:
    """The builder as seen from somewhere else: everything drawn through it is moved and turned. Places stand in places."""

    def __init__(self, b, x=0.0, y=0.0, z=0.0, yaw=0.0):
        self.b, self.o, self.yaw = b, (x, y, z), yaw
        self.c, self.s, self.random = math.cos(math.radians(yaw)), math.sin(math.radians(yaw)), b.random

    def p(self, q):
        return (self.o[0] + q[0] * self.c + q[2] * self.s, self.o[1] + q[1], self.o[2] - q[0] * self.s + q[2] * self.c)

    def face(self, part, points):
        self.b.face(part, [self.p(q) for q in points])

    def solid(self, part, faces, middle=None):
        self.b.solid(part, [[self.p(q) for q in f] for f in faces], self.p(middle) if middle else None)

    def grid(self, part, rows, closed=False):
        self.b.grid(part, [[self.p(q) for q in r] for r in rows], closed)

    def sheet(self, part, rows, uvs, far=None):
        self.b.sheet(part, [[self.p(q) for q in r] for r in rows], uvs, self.p(far) if far else None)

    def point(self, name, x, y, z, yaw=0.0):
        self.b.point(name, *self.p((x, y, z)), (self.yaw + yaw) % 360)

    def prop(self, prefab, x, y, z, yaw=0.0, scale=1.0):
        self.b.prop(prefab, *self.p((x, y, z)), self.yaw + yaw, scale)

    def lamp(self, x, y, z, *a):
        self.b.lamp(*self.p((x, y, z)), *a)

    box, cylinder, gable, lathe, ball, slab, wall, fence = [getattr(Builder, n) for n in ('box', 'cylinder', 'gable', 'lathe', 'ball', 'slab', 'wall', 'fence')]


def turned(shape):
    t = dict(shape)
    if 'poly' in t:
        t['poly'] = [(-x, -z) for x, z in t['poly']]
    for k in ('box', 'circle'):
        if k in t:
            t[k] = [-t[k][0], -t[k][1], *t[k][2:]]
    return t


class Layout:
    """Floors and ramps, each with its ground (surface, material); twin ones come again half a turn round the middle."""

    def __init__(self):
        self.floors, self.ramps = [], []

    def floor(self, ground, y=0.0, twin=True, **shape):
        f = dict(shape, y=y, m=ground)
        self.floors += [f, turned(f)] if twin else [f]

    def ramp(self, ground, a, b, width, y0, y1, twin=True):
        for s in (1, -1) if twin else (1,):
            self.ramps.append(dict(a=[a[0] * s, a[1] * s], b=[b[0] * s, b[1] * s], width=width, y0=y0, y1=y1, m=ground))

    def put(self, b, **k):
        b.lay(self.floors, self.ramps)
        b.floors(lambda f: f['m'], **k)


def both(b, half):
    """half(place, team) for blue (up the map) and for red, turned round."""
    half(Place(b), 1)
    half(Place(b, yaw=180), 0)


def starts(o, team, king, others):
    """The king's place and its guards', by this side's own axes: (x, z, yaw)."""
    b = o
    while isinstance(b, Place):
        b = b.b
    for name, spots in (('king', [king]), (('red', 'blue')[team], others)):
        for x, z, yaw in spots:
            p = o.p((x, 0, z))
            o.point(name, x, b.ground.at((p[0], p[2]))[0] + 0.6, z, yaw)


def finish(b, step=7.0, room=2.4, without=()):
    b.points.sort(key=lambda p: ('king', 'red', 'blue').index(p['name']) * 2 + (p['z'] > 0))
    for name in ('king', 'red', 'blue'):
        b.check(name)
    b.roads(step, room, reach=100, edge=2.2, without=without)


def blob(x, z, rx, rz, seed=0.0, n=16):
    """A patch with no straight side."""
    return [(x + rx * k * math.cos(a), z + rz * k * math.sin(a)) for i in range(n) for a in [2 * math.pi * i / n] for k in [1 + 0.42 * fbm(math.cos(a) * 1.7 + seed * 5, math.sin(a) * 1.7, 1, seed)]]


def sweep(o, part, path, section, cut=200.0, gap=0.0, y=0.0):
    """A convex outline (out, up) drawn along a line, left of it positive, piece by piece with its ends closed."""
    for x, z, yaw, w in bars(walk(path, cut)):
        q, h = At(o, x, y, z, yaw), w / 2 - gap
        A, B = [[(e, u, a) for a, u in section] for e in (-h, h)]
        n = len(section)
        q.solid(part, [A, B] + [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)])


def arch(o, part, x0, x1, spring, rise, top, z0, z1, n=10, ring=None, thick=0.5, y=0.0):
    """The wall over an opening from x0 to x1: both faces, the soffit, and a ring of cut stones standing out of it."""
    m, r = (x0 + x1) / 2, (x1 - x0) / 2
    at = lambda i, e=0.0: (m - (r + e) * math.cos(math.pi * i / n), y + spring + (rise + e) * math.sin(math.pi * i / n))
    mid = (z0 + z1) / 2
    for i in range(n):
        p, q = at(i), at(i + 1)
        for z, far in ((z0, 1), (z1, -1)):
            o.solid(part, [[(p[0], p[1], z), (q[0], q[1], z), (q[0], y + top, z), (p[0], y + top, z)]], (m, y + top, mid))
        o.solid(ring or part, [[(p[0], p[1], z0), (q[0], q[1], z0), (q[0], q[1], z1), (p[0], p[1], z1)]], (m, y + top + 50, mid))
        if ring:
            P, Q = at(i, thick), at(i + 1, thick)
            for z, e in ((z0, -0.12), (z1, 0.12)):
                f = [(p[0], p[1]), (q[0], q[1]), (min(Q[0], x1 + thick), Q[1]), (max(P[0], x0 - thick), P[1])]
                A, B = [(a, u, z + e) for a, u in f], [(a, u, z - e) for a, u in f]
                o.solid(ring, [A, [A[2], A[3], B[3], B[2]], [A[0], A[1], B[1], B[0]]], (sum(a for a, _ in f) / 4, sum(u for _, u in f) / 4, z))


def crown(o, part, path, y, side, size=(1.5, 1.25, 0.6), gap=1.1):
    """Merlons along a wall's outer edge, side metres to its left."""
    for x, z, yaw, w in bars(path):
        n = max(1, int(w / (size[0] + gap)))
        q = Place(o, x, y, z, yaw)
        for k in range(n):
            q.box(part, ((k + 0.5) / n - 0.5) * w, 0, side, size[0], size[1], size[2])


def curtain(o, path, high, thick, body, trim, y=0.0, out=1, slits=9.0, foot=2.4, name='curtain'):
    """A fortress wall: spread foot, walk on top, string course, merlons outwards (out: +1 left of the line), slits."""
    h = thick / 2
    sweep(o, f'SOLID_{name}__{body}', path, [(-h, -3), (-h, high), (h, high), (h, -3)], 14, -h * 0.4, y)
    sweep(o, f'SOLID_{name}foot__{body}', path, [(-h - 0.7, -3), (-h - 0.55, 0.3), (-h + 0.1, foot), (h - 0.1, foot), (h + 0.55, 0.3), (h + 0.7, -3)], 14, -h * 0.4, y)
    for e in (-1, 1):
        sweep(o, f'DECO_trim__{trim}', path, [(e * h, high - 0.75), (e * (h + 0.3), high - 0.45), (e * (h + 0.3), high + 0.1), (e * h, high + 0.1)], 40, -h * 0.4, y)
    crown(o, f'DECO_{name}top__{body}', path, y + high, out * (h - 0.05))
    sweep(o, f'DECO_{name}top__{body}', path, [(-out * (h - 0.1), high), (-out * (h - 0.1), high + 0.5), (-out * (h - 0.5), high + 0.5), (-out * (h - 0.5), high)], 40, 0, y)
    for x, z, yaw, w in bars(path):
        q = Place(o, x, y, z, yaw)
        for k in range(int(w / slits)):
            e = ((k + 0.5) / int(w / slits) - 0.5) * w
            for f in (-1, 1):
                q.box(f'DECO_slits__{INK}', e, high * 0.5, f * (h + 0.01), 0.22, 1.5, 0.04, bottom=True)
                q.box(f'DECO_trim__{trim}', e, high * 0.5 + 1.5, f * (h + 0.04), 0.8, 0.3, 0.12, bottom=True)


def round_tower(o, x, z, r, high, body, trim, roof=None, y=0.0, n=18, solid=True):
    pre = 'SOLID' if solid else 'DECO'
    o.lathe(f'{pre}_tower__{body}', x, y, z, [(r * 1.22, -3), (r * 1.18, 0.3), (r, 3.0), (r, high - 1.7), (r + 0.55, high - 0.8), (r + 0.55, high + 0.35), (r - 0.1, high + 0.35), (r - 0.1, high), (0, high)], n)
    o.lathe(f'DECO_trim__{trim}', x, y, z, [(r, high - 1.95), (r + 0.18, high - 1.9), (r + 0.18, high - 1.6), (r, high - 1.5)], n)
    o.lathe(f'DECO_trim__{trim}', x, y, z, [(r, high * 0.5), (r + 0.14, high * 0.5 + 0.05), (r + 0.14, high * 0.5 + 0.35), (r, high * 0.5 + 0.4)], n)
    k = max(6, int(r * 2.2))
    for i in range(k):
        a = 360 * i / k
        q = Place(o, x, y, z, a)
        if not roof:
            q.box(f'DECO_curtaintop__{body}', 0, high + 0.3, r + 0.24, 1.35, 1.2, 0.6)
        if i % 2 == 0:
            q.box(f'DECO_slits__{INK}', 0, high * (0.62 if i % 4 else 0.3), r - 0.02, 0.22, 1.5, 0.12, bottom=True)
    if roof:
        o.lathe(f'DECO_tower__{body}', x, y, z, [(r, high), (r, high + 1.5)], n)
        o.lathe(f'DECO_roofs__{roof}', x, y, z, [(r - 0.2, high + 1.1), (r + 0.9, high + 1.0), (r + 0.85, high + 1.25), (r * 0.5, high + 1.2 + r * 1.15), (0.06, high + 1.2 + r * 2.5)], n)
        o.ball(f'DECO_finial__Brushed_b08a3c', x, y + high + 1.3 + r * 2.5, z, 0.3, 8)


def gatehouse(o, x, z, yaw, wide, high, deep, span, body, trim, spring=3.9, rise=None, y=0.0, team=None, towers=None, roof=None, leaves=None, top=True):
    """A gate to drive through along z."""
    q = Place(o, x, y, z, yaw)
    rise, h, d = rise or span * 0.42, span / 2, deep / 2
    for e in (-1, 1):
        w = wide / 2 - h
        q.box(f'SOLID_gate__{body}', e * (h + w / 2), -3, 0, w, high + 3, deep)
        q.box(f'SOLID_gate__{trim}', e * (h + 0.14), 0, 0, 0.5, 0.9, deep + 0.5)
        q.box(f'DECO_trim__{trim}', e * (h + 0.02), 0, 0, 0.3, spring, deep + 0.2)
        if leaves:
            # the doors, folded back against the passage
            q.box(f'DECO_doors__{leaves}', e * (h - 0.18), 0.1, d + h * 0.42, 0.22, spring + rise * 0.3, h * 0.8, e * -9)
            for u in (0.9, 2.3, 3.6):
                q.box('DECO_iron__Metal_2f3133', e * (h - 0.2), u, d + h * 0.42, 0.3, 0.16, h * 0.8, e * -9, bottom=True)
        if towers:
            round_tower(q, e * (wide / 2 + towers * 0.35), d * 0.25, towers, high + 2.6, body, trim, roof, n=16)
    arch(q, f'SOLID_gate__{body}', -h, h, spring, rise, high, -d, d, 10, f'DECO_trim__{trim}')
    q.box(f'SOLID_gate__{body}', 0, high, 0, wide, 0.3, deep)
    if top:
        for e in (-1, 1):
            crown(q, f'DECO_curtaintop__{body}', [(-wide / 2, 0), (wide / 2, 0)], high + 0.3, e * (d - 0.25))
            q.box(f'DECO_trim__{trim}', 0, high - 0.5, e * (d + 0.1), wide + 0.1, 0.45, 0.35, bottom=True)
    if team is not None:
        for e in (-1, 1):
            for f in (-1, 1):
                banner(q, e * (h + (wide / 2 - h) * 0.5), high - 0.7, f * (d + 0.3), 0 if f > 0 else 180, 1.3, 3.4, team)


def banner(o, x, y, z, yaw, wide, long, team):
    """Cloth hanging from a bar, its face to z; v runs from the bar to the tails, which the shader lets move."""
    q = Place(o, x, y, z, yaw)
    q.box('DECO_iron__Wood_4a3826', 0, -0.06, 0.03, wide + 0.4, 0.13, 0.13, bottom=True)
    n, m = 4, 5
    rows = [[((i / n - 0.5) * wide, -long * j / m + (0.35 * abs(i / n - 0.5) * -2 if j == m else 0), 0.09) for i in range(n + 1)] for j in range(m + 1)]
    q.sheet(f'DECO_banners__{TEAMS[team]}', rows, [[(i / n, j / m) for i in range(n + 1)] for j in range(m + 1)], (0, -long / 2, -5))


def flag(o, x, y, z, high, team, yaw=90.0, long=3.2):
    """A stout mast with a flag standing out from it."""
    o.cylinder('DECO_iron__Wood_4a3826', x, y, z, 0.13, high, 8, 0.1)
    o.ball('DECO_finial__Brushed_b08a3c', x, y + high, z, 0.2, 8)
    q, w, n, m = Place(o, x, y + high - 0.2, z, yaw), long * 0.55, 8, 4
    rows = [[(0.02, -w * i / m * (1 - 0.25 * j / n) - 0.12 * w * j / n, 0.1 + long * j / n) for i in range(m + 1)] for j in range(n + 1)]
    q.sheet(f'DECO_banners__{TEAMS[team]}', rows, [[(i / m, j / n) for i in range(m + 1)] for j in range(n + 1)], (-5, -w / 2, long / 2))


def flame(o, x, y, z, r, high):
    q = At(o, x, y, z)
    cone(q, f'DECO_fire__{FIRE}', (0, 0, 0), (0, 1, 0), r, high, 10)


def brazier(o, x, z, y=0.0, foot='Stone_8b8475', light=False):
    o.lathe(f'SOLID_brazier__{foot}', x, y, z, [(0.62, -0.1), (0.62, 0.2), (0.4, 0.32), (0.36, 1.15), (0.56, 1.3), (0.56, 1.42), (0, 1.42)], 10)
    o.lathe('SOLID_brazier__Metal_2f3133', x, y + 1.42, z, [(0.25, 0), (0.62, 0.34), (0.72, 0.56), (0.6, 0.56), (0.5, 0.4), (0, 0.38)], 12)
    flame(o, x, y + 1.72, z, 0.52, 1.7)
    if light:
        o.lamp(x, y + 3.4, z, (1, 0.62, 0.28), 30, 20)


def torch(o, x, y, z, yaw):
    """An iron basket on a wall whose face looks along yaw."""
    q = Place(o, x, y, z, yaw)
    q.box('DECO_iron__Metal_2f3133', 0, -0.5, 0.2, 0.12, 0.12, 0.5, bottom=True)
    q.lathe('DECO_iron__Metal_2f3133', 0, -0.45, 0.48, [(0.08, 0), (0.24, 0.35), (0.24, 0.5), (0, 0.45)], 8)
    flame(q, 0, -0.1, 0.48, 0.24, 0.95)


def tab(q, part, x, y, w, h, t, z=0.0, top=True, under=False):
    """Something flat on a wall that looks to +z: only the faces there are to be seen."""
    a, c, lo, hi = x - w / 2, x + w / 2, y, y + h
    f = [[(a, lo, z + t), (c, lo, z + t), (c, hi, z + t), (a, hi, z + t)], [(a, lo, z), (a, lo, z + t), (a, hi, z + t), (a, hi, z)], [(c, lo, z), (c, lo, z + t), (c, hi, z + t), (c, hi, z)]]
    f += [[(a, hi, z), (c, hi, z), (c, hi, z + t), (a, hi, z + t)]] if top else []
    f += [[(a, lo, z), (c, lo, z), (c, lo, z + t), (a, lo, z + t)]] if under else []
    q.solid(part, f, (x, y + h / 2, z - 0.5))


def opening(q, x, y, wide, high, trim, fill=INK, bars_=None, shutters=None, sill=True):
    """A window or door on a wall whose face is at z 0 looking to +z."""
    q.solid(f'DECO_slits__{fill}', [[(x - wide / 2, y, 0.03), (x + wide / 2, y, 0.03), (x + wide / 2, y + high, 0.03), (x - wide / 2, y + high, 0.03)]], (x, y, -5))
    if not trim:
        return
    tab(q, f'DECO_trim__{trim}', x, y + high, wide + 0.5, 0.26, 0.16, 0, False, True)
    for e in (-1, 1):
        tab(q, f'DECO_trim__{trim}', x + e * (wide / 2 + 0.09), y, 0.18, high, 0.13, 0, False)
        if shutters:
            tab(q, f'DECO_shutters__{shutters}', x + e * (wide * 0.76 + 0.18), y, wide * 0.5, high, 0.09)
    if sill:
        tab(q, f'DECO_trim__{trim}', x, y - 0.2, wide + 0.4, 0.2, 0.26)
    if bars_:
        tab(q, f'DECO_shutters__{bars_}', x, y, 0.09, high, 0.05, 0.03, False)
        tab(q, f'DECO_shutters__{bars_}', x, y + high * 0.55, wide, 0.09, 0.05, 0.03, False)


def hip(o, part, x, y, z, w, h, d, yaw=0.0, over=0.5):
    """A roof falling to all four sides."""
    q, a, c = Place(o, x, y, z, yaw), w / 2 + over, d / 2 + over
    k = min(a, c)
    ra, rc = a - k + 0.01, c - k + 0.01
    lo, hi = [(-a, -0.2, -c), (a, -0.2, -c), (a, -0.2, c), (-a, -0.2, c)], [(-ra, h, -rc), (ra, h, -rc), (ra, h, rc), (-ra, h, rc)]
    q.solid(part, [[lo[i], lo[(i + 1) % 4], hi[(i + 1) % 4], hi[i]] for i in range(4)] + [lo], (0, h * 0.3, 0))


def house(o, x, z, yaw, w, d, h, s, y=0.0, solid=True, door=(0,), lit=0.3, plain=False):
    """A house with its front to +z. s: wall, trim, roof, shape (gable, hip, flat), and maybe timber, shutter, bars, glow, pitch."""
    q, rnd = Place(o, x, y, z, yaw), o.random
    pre = 'SOLID' if solid else 'DECO'
    wall = rnd.choice(s['wall'])
    q.box(f'{pre}_house__{wall}', 0, -3, 0, w, h + 3, d)
    q.box(f'DECO_plinth__{s.get("foot", s["trim"])}', 0, -3, 0, w + 0.34, 3.0 + s.get('plinth', 0.7), d + 0.34)
    storeys = max(1, round(h / s.get('storey', 3.3)))
    up = h / storeys
    for k in range(4):
        wide, deep = (w, d) if k % 2 == 0 else (d, w)
        f = Place(q, *[(0, 0, deep / 2), (deep / 2, 0, 0), (0, 0, -deep / 2), (-deep / 2, 0, 0)][k], k * 90)
        n = max(1, int(wide / (3.6 if plain else 3.0)))
        t = s.get('timber')
        if t:
            for j in range(1, storeys + 1):
                tab(f, f'DECO_timber__{t}', 0, j * up - 0.3, wide + 0.2, 0.3, 0.14)
            for i in range(n + 1):
                tab(f, f'DECO_timber__{t}', (i / n - 0.5) * (wide - 0.24), up - 0.1 if storeys > 1 else 0.6, 0.24, h - up + 0.1 if storeys > 1 else h - 0.6, 0.11, 0, False)
            if storeys > 1 and not plain:
                for e in (-1, 1):
                    a = wide / 2 - 0.15
                    beam(f, f'DECO_timber__{t}', (e * a, up + 0.1, 0.05), (e * (a - wide / n * 0.8), h - 0.4, 0.05), 0.2)
        for j in range(storeys):
            for i in range(n):
                at = ((i + 0.5) / n - 0.5) * wide
                if j == 0 and k in door and i == n // 2:
                    opening(f, at, 0.0, 1.5, 2.5, None if plain else s['trim'], 'Void_231a12', s.get('shutter'), None, False)
                    continue
                if rnd.random() < (0.5 if plain else 0.24 if j else 0.45):
                    continue
                glow = s.get('glow') if rnd.random() < lit else None
                opening(f, at, j * up + s.get('sill', 1.15), s.get('pane', 0.95), s.get('tall', 1.35), None if plain else s['trim'], glow or INK, None if plain else s.get('bars'), None if plain or rnd.random() < 0.3 else s.get('shutter'))
    roof, shape = rnd.choice(s['roof']), s['shape']
    if shape == 'flat':
        e = 0.28
        for a, c, ww, dd in ((0, d / 2 - e / 2, w, e), (0, -d / 2 + e / 2, w, e), (w / 2 - e / 2, 0, e, d), (-w / 2 + e / 2, 0, e, d)):
            q.box(f'{pre}_house__{wall}', a, h, c, ww, 0.75, dd)
        if s.get('beams'):
            for k in range(int(w / 1.3)):
                q.box(f'DECO_timber__{s["beams"]}', (k + 0.5 - int(w / 1.3) / 2) * 1.3, h - 0.55, 0, 0.24, 0.24, d + 1.0, bottom=True)
        if not plain and min(w, d) > 7:
            q.box(f'DECO_house__{wall}', w * 0.24, h, -d * 0.22, w * 0.34, 2.3, d * 0.34)
    elif shape == 'hip':
        hip(q, f'DECO_roofs__{roof}', 0, h, 0, w, min(w, d) * s.get('pitch', 0.3), d, 0, 0.7)
    else:
        flip = w > d
        a, c = (d, w) if flip else (w, d)
        g = Place(q, yaw=90 if flip else 0)
        rise = a * s.get('pitch', 0.5)
        A, B = g.gable(f'DECO_roofs__{roof}', 0, h, 0, a, rise, c, 0, 0.6)
        for tri in (A, B):
            g.solid(f'DECO_house__{wall}', [tri], (0, h + 0.5, 0))
        if t and not plain:
            for e in (-1, 1):
                for r in (-1, 1):
                    beam(g, f'DECO_timber__{t}', (r * a / 2, h, e * (c / 2 + 0.04)), (0, h + rise, e * (c / 2 + 0.04)), 0.24)
                g.box(f'DECO_timber__{t}', 0, h, e * (c / 2 + 0.04), 0.24, rise * 0.9, 0.14)
        if s.get('stack'):
            g.box(f'DECO_trim__{s["stack"]}', a * 0.22, h + rise * 0.2, -c * 0.25, 1.1, rise * 0.95 + 0.6, 0.9)
            g.box(f'DECO_trim__{s["stack"]}', a * 0.22, h + rise * 1.15 + 0.6, -c * 0.25, 1.35, 0.25, 1.15, bottom=True)


def crates(o, x, z, yaw=0.0, n=4, y=0.0, wood='Wood_7a5c3a'):
    spots = [(0, 0, 0, 1.3), (1.45, 0, 0.2, 1.15), (0.5, 0, 1.4, 1.2), (0.3, 1.3, 0.3, 1.0), (1.7, 0, 1.5, 0.9)][:n]
    q = Place(o, x, y, z, yaw)
    for k, (a, u, c, s) in enumerate(spots):
        g = Place(q, a, u, c, k * 17 - 12)
        g.box(f'SOLID_crates__{wood}', 0, 0, 0, s, s, s)
        for e in (-1, 1):
            for up in (0, s - 0.16):
                g.box('DECO_timber2__Wood_54402a', 0, up, e * s / 2, s + 0.08, 0.16, 0.08, bottom=True)
                g.box('DECO_timber2__Wood_54402a', e * s / 2, up, 0, 0.08, 0.16, s + 0.08, bottom=True)


def barrel(o, x, z, y=0.0, wood='Wood_6d4c2e', r=0.46):
    o.lathe(f'SOLID_barrels__{wood}', x, y, z, [(r * 0.8, 0), (r, 0.35), (r * 1.04, 0.6), (r, 0.85), (r * 0.8, 1.2), (r * 0.72, 1.14), (0, 1.14)], 12)
    for u, k in ((0.2, 0.93), (0.94, 0.95)):
        o.lathe('DECO_iron__Metal_2f3133', x, y, z, [(r * k, u), (r * k + 0.03, u + 0.01), (r * k + 0.03, u + 0.1), (r * k, u + 0.11)], 12)


def wheel(q, x, y, z, r, part='SOLID_carts__Wood_54402a', w=0.16, n=12):
    """A spoked wheel in the plane across x."""
    ring = lambda a, s: [(a, y + s * math.cos(2 * math.pi * i / n), z + s * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for a, s, t in ((x - w / 2, 1, 1), (x + w / 2, 1, 1)):
        O, I = ring(a, r), ring(a, r * 0.82)
        for i in range(n):
            j = (i + 1) % n
            q.solid(part, [[O[i], O[j], I[j], I[i]]], (x, y, z))
    A, B, C, D = ring(x - w / 2, r), ring(x + w / 2, r), ring(x - w / 2, r * 0.82), ring(x + w / 2, r * 0.82)
    for i in range(n):
        j = (i + 1) % n
        q.solid(part, [[A[i], A[j], B[j], B[i]]], (x, y, z))
        q.solid(part, [[C[i], C[j], D[j], D[i]]], (x, y + 2 * r * math.cos(2 * math.pi * (i + 0.5) / n), z + 2 * r * math.sin(2 * math.pi * (i + 0.5) / n)))
    for i in range(4):
        a = math.pi * i / 4
        beam(q, part, (x, y + r * 0.85 * math.cos(a), z + r * 0.85 * math.sin(a)), (x, y - r * 0.85 * math.cos(a), z - r * 0.85 * math.sin(a)), 0.14)
    q.box(part, x, y - 0.18, z, w + 0.3, 0.36, 0.36, bottom=True)


def cart(o, x, z, yaw, load='Straw_b89a55', y=0.0, tip=False):
    q = Place(o, x, y, z, yaw)
    q.box('SOLID_carts__Wood_6d4c2e', 0, 0.95, 0, 1.9, 0.18, 3.6, bottom=True)
    for e in (-1, 1):
        wheel(q, e * 1.12, 0.75, -0.2, 0.75)
        q.box('SOLID_carts__Wood_6d4c2e', e * 0.92, 1.1, 0, 0.1, 0.62, 3.6, bottom=True)
        beam(q, 'SOLID_carts__Wood_54402a', (e * 0.6, 1.0, 1.7), (e * 0.5, 0.5, 4.0), 0.15)
    if load:
        q.box(f'SOLID_carts__{load}', 0, 1.1, -0.1, 1.7, 1.25, 3.2, taper=0.22)


def rubble(o, x, z, r, n, material, y=0.0, seed=1.0, big=1.0, solid=True):
    """What a wall leaves when it comes down."""
    for k in range(n):
        a, d = k * 2.399 + seed, r * math.sqrt((k + 0.4) / n)
        s = big * (1.15 - 0.75 * d / r) * (0.75 + 0.5 * ((k * 37) % 10) / 10)
        q = Place(o, x + d * math.cos(a), y - 0.25 * s, z + d * math.sin(a), (k * 53) % 90)
        if k % 3 == 0:
            stone(q, f'{"SOLID" if solid else "DECO"}_rubble__{material}', 0, 0.35 * s, 0, s * 0.8, 0.75, seed + k, 7)
        else:
            q.box(f'{"SOLID" if solid else "DECO"}_rubble__{material}', 0, 0, 0, s * 1.5, s * 0.95, s * 1.1, taper=0.09)


def column(o, x, z, high, r, body, trim, y=0.0, broken=False, n=12, pre='SOLID'):
    o.box(f'{pre}_columns__{trim}', x, y - 0.1, z, r * 3, 0.4, r * 3)
    o.lathe(f'{pre}_columns_smooth_shaft__{body}', x, y + 0.3, z, [(r * 1.35, 0), (r * 1.35, 0.16), (r * 1.1, 0.34), (r, 0.45), (r * 0.98, high * 0.4), (r * 0.86, high - 0.95)] + ([(r * 0.3, high - 0.5), (0, high - 0.8)] if broken else []), n)
    if not broken:
        o.lathe(f'{pre}_columns__{trim}', x, y, z, [(r * 0.86, high - 0.66), (r * 1.0, high - 0.6), (r * 1.35, high - 0.25), (r * 1.4, high - 0.2)], n)
        o.box(f'{pre}_columns__{trim}', x, y + high - 0.22, z, r * 3, 0.24, r * 3, bottom=True)


def log_pile(o, x, z, yaw, wood='Bark_6a5644', long=4.0, y=0.0, rows=3):
    q = At(o, x, y, z, yaw)
    from SumoPlaces import tube
    for k in range(rows):
        for i in range(rows - k):
            tube(q, f'SOLID_logs__{wood}', (i - (rows - k - 1) / 2) * 0.72, 0.36 + k * 0.62, 0.36, [(-long / 2, 1), (long / 2, 1)], 8)
    for e in (-1, 1):
        q.solid('DECO_logs__Wood_a5835a', [[((i - (rows - k - 1) / 2) * 0.72 + 0.3 * math.cos(t), 0.36 + k * 0.62 + 0.3 * math.sin(t), e * (long / 2 + 0.01)) for t in [j * math.pi / 4 for j in range(8)]] for k in range(rows) for i in range(rows - k)], (0, 1, 0))


def ring_land(b, height, main, outline, **k):
    """Country all round, with the played ground cut out of it."""
    b.land(height, main, hole=lambda x, z: inside((x, z), outline), **k)


# --- the castle -----------------------------------------------------------------------------------------------------------------

def castle(b):
    """One river's moat between two wards, the besiegers' trenches have drained it: over the tower bridge, over a drawbridge, or through the mud and a breach."""
    STONE, TRIM, FOOT = 'Ashlar_968b75_runs', 'Slab_aca28d', 'Ashlar_6f6a5c_damp'
    TILE, SLATE = 'Roof_8a4a34', 'Roof_4d5560'
    earth, mud, cob, turf = ('Dirt', 'Earth_7d6a50'), ('Dirt', 'Earth_56483a_damp'), ('Stone', 'Paver_7f776a'), ('Grass', 'Turf_6a7a42')
    flag_, wood = ('Stone', 'Slab_8f8778'), ('Wood', 'Wood_6f5436')
    bed, up = -3.4, 2.4
    L = Layout()
    ward = [(62, 9), (62, 66), (44, 86), (-44, 86), (-62, 66), (-62, 9), (-40, 10), (-20, 8), (0, 9), (20, 10), (40, 8)]
    L.floor(mud, bed, poly=[(-62, -12), (62, -12), (62, 12), (-62, 12)], twin=False)
    L.floor(earth, poly=ward)
    for x, z, rx, rz, s in ((50, 62, 9, 12, 1), (-34, 70, 13, 7, 2), (53, 31, 7, 9, 3), (28, 60, 8, 4, 4), (-9.5, 46, 2.4, 9, 5), (-32, 17.5, 9, 2.6, 6)):
        L.floor(turf, poly=blob(x, z, rx, rz, s))
    L.floor(cob, poly=[(-6.5, 9.2), (0, 9.2), (6.5, 9.4), (6.4, 34), (11, 37.5), (40, 36.2), (40.5, 16), (41, 8.3), (31, 9.2), (31.5, 16), (31, 29), (14, 31), (9, 50), (-9, 50), (-8, 38), (-30, 37), (-31, 31), (-8.5, 30)])
    L.floor(cob, poly=[(-26, 52), (26, 52), (38, 69), (38, 79), (22, 79), (22, 64), (-22, 64), (-22, 79), (-38, 79), (-38, 69)])
    L.floor(flag_, up, poly=[(-22, 64), (22, 64), (22, 86), (-22, 86)])
    L.floor(earth, up, poly=[(-59, 32), (-45, 32), (-45, 54), (-59, 54)])
    L.floor(cob, 0.02, thin=0.55, poly=[(-6, -9.3), (0, -9), (6, -8.7), (6, 9.3), (0, 9), (-6, 8.7)], twin=False)
    L.floor(wood, 0.02, thin=0.5, poly=[(32, -9.2), (40, -10), (40, 8), (32, 8.8)])
    L.ramp(mud, (-20, 27), (-20, 8), 10, 0, bed)
    L.ramp(mud, (52, 27), (52, 8.4), 9, 0, bed)
    L.ramp(cob, (0, 50), (0, 64), 12, 0, up)
    L.ramp(cob, (36, 74), (22, 74), 9, 0, up)
    L.ramp(cob, (-36, 74), (-22, 74), 9, 0, up)
    L.ramp(earth, (-51, 67), (-51, 54), 8, 0, up)
    L.ramp(earth, (-32, 38), (-45, 38), 9, 0, up)
    L.put(b, band=0.5, edge='Slab_8f8778', step='Slab_9a917f', skirt=STONE, below=-4)
    b.water(bed + 0.16, 0, poly=[(-400, -11), (400, -11), (400, 11), (-400, 11)])
    town = dict(wall=['Plaster_cdbf9f_runs', 'Plaster_bfae8c_runs', 'Plaster_d6cbb2_runs'], trim='Slab_94897a', foot='Ashlar_968b75_runs', roof=[TILE, TILE, 'Roof_74503c'], shape='gable', timber='Wood_4a3626', shutter='Wood_5d4a35',
                bars='Wood_3b2c20', glow='Glow_ffc070', stack='Brick_86604a', pitch=0.56)
    rich = dict(town, wall=['Ashlar_a89d86_runs'], timber=None, roof=[SLATE], storey=8, sill=2.4, shutter=None)

    def half(o, team):
        # the front over the moat
        for p, q in ((-62, -25.6), (-14.4, -7), (7, 30.5), (41.5, 47), (57, 62)):
            curtain(o, [(p, 15), (q, 15)], 7.0, 2.2, STONE, TRIM, out=-1)
        gatehouse(o, 0, 15, 0, 14, 9.5, 5, 9, STONE, TRIM, 4.0, team=team, towers=2.7, roof=SLATE if team else TILE, leaves='Wood_5d4630')
        gatehouse(o, 36, 15, 0, 11, 8.6, 4.4, 7.8, STONE, TRIM, 3.9, team=team, leaves='Wood_5d4630')
        for x, e in ((-26, -1), (-14, 1), (46.6, -1), (57.4, 1)):
            rubble(o, x - e * 0.4, 13.2, 1.9, 8, 'Stone_8a8272', 0, x, 1.0)
            o.box(f'SOLID_curtain__{STONE}', x + e * 0.2, 0, 15, 1.2, 4.4, 2.0, 8, taper=0.14)
        rubble(o, -27.5, 4.5, 2.6, 9, 'Stone_7a7364_damp', bed, 3, 1.2)
        rubble(o, 45, 3, 2.0, 7, 'Stone_7a7364_damp', bed, 5, 1.1)
        # the drawbridge's chains
        for e in (-1, 1):
            beam(o, 'DECO_iron__Metal_2f3133', (36 + e * 3.6, 0.1, -2), (36 + e * 3.3, 6.6, 12.7), 0.16)
            o.box('SOLID_bridge__Wood_5d4630', 36 + e * 4.0, 0, -0.6, 0.3, 0.42, 18.0, 2.9 if e else 0)
        # the ring wall and its towers
        curtain(o, [(63.1, 9), (63.1, 66.4), (44.5, 87.1), (25, 87.1)], 8.5, 2.2, STONE, TRIM, out=-1)
        curtain(o, [(-25, 87.1), (-44.5, 87.1), (-63.1, 66.4), (-63.1, 9)], 8.5, 2.2, STONE, TRIM, out=-1)
        for x, z, r, h, roof in ((64, 12, 4.6, 12, None), (-64, 12, 4.6, 12, SLATE), (64.5, 67, 4.8, 14, TILE), (-64.5, 67, 4.8, 13, None), (45, 88.5, 4.6, 13, None), (-45, 88.5, 4.6, 15, SLATE)):
            round_tower(o, x, z, r, h, STONE, TRIM, roof)
        keep(o, team, STONE, TRIM, SLATE)
        # the king's terrace: a parapet with room to go over it
        for path in ([(-21.4, 64.7), (-8, 64.7)], [(8, 64.7), (21.4, 64.7)], [(21.5, 64.8), (21.5, 68)], [(-21.5, 64.8), (-21.5, 68)], [(21.5, 80), (21.5, 85)], [(-21.5, 80), (-21.5, 85)]):
            sweep(o, f'SOLID_parapet__{STONE}', path, [(-0.32, 0), (-0.32, 0.95), (0.32, 0.95), (0.32, 0)], y=up)
            sweep(o, f'DECO_trim__{TRIM}', path, [(-0.45, 0.95), (-0.45, 1.15), (0.45, 1.15), (0.45, 0.95)], y=up)
        for x, z, y, lit in ((-7.3, 64.9, up, True), (7.3, 64.9, up, False), (-8.6, 20.5, 0, False), (8.6, 20.5, 0, True), (29.8, 20.5, 0, False), (42.4, 20.6, 0, False), (-45.9, 53, up, False)):
            brazier(o, x, z, y, light=lit)
        for x, z, yaw, w, d, h, s in ((-33.5, 25, 0, 9, 8, 6.4, town), (14, 26.4, 90, 11, 9, 6.6, town), (24.6, 26, 90, 10, 8, 9.2, town), (16, 44, 180, 11, 8, 6.4, town), (30, 46, 270, 12, 9, 9.4, town),
                                      (-20, 46, 0, 12, 9, 6.6, town), (-33, 56.5, 90, 12, 9, 6.6, town), (-52, 75, 142, 9, 5.5, 4, town)):
            house(o, x, z, yaw, w, d, h, s)
        chapel(o, 48.6, 53, rich)
        smithy(o, -36.4, 47.5, STONE)
        well(o, -9.6, 34.5, 'Stone_8b8475')
        for x, z, yaw, load in ((-12.4, 21.5, 30, 'Straw_b89a55'), (57.5, 36, 10, None), (30, 82, 100, 'Straw_b89a55'), (-52, 46, 10, 'Straw_a88a4a')):
            cart(o, x, z, yaw, load, up if x == -52 else 0)
        for x, z, n, y in ((41.6, 30, 4, 0), (-41.6, 24, 5, 0), (-57.4, 50.5, 4, up), (10.2, 55.6, 3, 0), (18.6, 82.6, 5, up)):
            crates(o, x, z, x * 7, n, y)
        for x, z, y in ((40.6, 53.2, 0), (41.7, 53.6, 0), (-57.5, 34, up), (-56.4, 33.6, up), (-27.4, 30.4, 0), (-18.6, 82.5, up), (-17.5, 83, up), (9.4, 38.4, 0)):
            barrel(o, x, z, y)
        log_pile(o, -41.6, 31, 90, long=4)
        log_pile(o, 37.6, 60.5, 20, long=4)
        stakes(o, -50, 24, 5, 12)
        stall(o, -14.6, 33.4, 90, 'Fabric_8f4a38', 3)
        stall(o, 22.6, 36.6, 180, 'Fabric_b99a5c', 4)
        stall(o, 9.6, 52.6, -90, 'Fabric_5d6f4c', 5)
        for x, z, yaw in ((-27.6, 34.2, 20), (43.2, 25, -15), (-41.4, 57.5, 90)):
            hay(o, x, z, yaw)
        rack(o, 8.4, 46, 90, team)
        rack(o, -24.6, 62.6, 180, team)
        for run in (((-6, 48), (3, 12), (-1, 30)), ((4, 47), (-2.6, 11), (2, 30)), ((-28, 34), (-2, 33), (-14, 35.5)), ((36, 20), (34, 50), (37.5, 36)), ((52, 29), (40, 70), (42, 45)), ((-20, 28), (-41, 62), (-25, 38)), ((-54, 21), (-26, 32), (-44, 20))):
            ruts(b, o, *run, on='Earth_6c5b45' if abs(run[0][0]) > 30 or run[0][0] == -20 else 'Paver_746c60')
        starts(o, team, (0, 76, 180), [(-10, 57.5, 180), (10, 60.5, 180), (-16.5, 57.5, 180), (17, 60, 180), (-22.5, 58.5, 150), (23, 58, 200), (-3.5, 40, 180), (3.5, 40, 180)])
    both(b, half)
    bridge_tower(b, STONE, TRIM, SLATE)
    for s in (1, -1):
        o = Place(b, yaw=0 if s > 0 else 180)
        for z in (-9.9, 8.5):
            o.box(f'SOLID_bridge__{FOOT}', 36, -4, z, 9, 3.5, 1.2)
        for e in (-1, 1):
            for z in (-3.4, 3):
                beam(o, 'SOLID_bridge__Wood_54402a', (36 + e * 3.7, -3.6, z), (36 + e * 3.7, -0.6, z), 0.5)
        for k in range(3):
            o.box('DECO_bridge__Wood_54402a', 33.4 + k * 2.6, -0.86, -0.5, 0.4, 0.34, 17, bottom=True)
    outline = ward + [(-x, -z) for x, z in ward]
    line = [(63, -66), (63, 66), (44.6, 87), (-44.6, 87), (-63, 66), (-63, -66), (-44.6, -87), (44.6, -87), (63, -66)]
    shut(b, line, 0, 30)
    for e in (-1, 1):
        # the moat goes on through a water gate
        for z in (-11.6, 11.6):
            b.box(f'SOLID_curtain__{FOOT}', e * 64, -4, z, 3, 4.2, 2)
        for k in range(9):
            b.box('DECO_iron__Metal_3a3c3c', e * 63.4, -4, -9 + k * 2.25, 0.22, 5.4, 0.22)
        for u in (-1.2, 0.4, 1.2):
            b.box('DECO_iron__Metal_3a3c3c', e * 63.4, u, 0, 0.2, 0.2, 21, bottom=True)
    height = siege(b, line, STONE)
    finish(b, without=((24.5, -21),))
    windmill(b, 128, height(128, 128), 128, 215)
    b.air = dict(style='GoldenHour', sun=[17, 236, 0], sunColour='FFC48A', sunPower=1.75, fog='C2A998', haze=0.0021, sky='4A6FA0', above='8394B4', side='C2A68E', under='5A5148', reach=420, runs=0.5)
    b.water_look = dict(shallow='5C5B40', deep='2C3326', clarity=0.5, ripple=0.1, foam=0.05)


def keep(o, team, body, trim, roof):
    """The great tower behind the terrace: its front is the terrace's back wall."""
    w, d, h, z = 30, 20, 21, 97
    o.box(f'SOLID_keep__{body}', 0, -3, z, w, h + 3, d)
    o.box(f'SOLID_keep__{body}', 0, -3, z, w + 1.6, 7.4, d + 1.6, taper=0.03)
    for e in (-1, 1):
        for f in (-1, 1):
            round_tower(o, e * w / 2, z + f * d / 2, 3.2, h + 4.2, body, trim, roof, n=14)
        for k in (-1, 0, 1):
            o.box(f'DECO_keep__{body}', k * 7.6 + e * 2.6, 2, z - d / 2 - 0.3, 1.0, h - 4, 0.9)
    f = Place(o, 0, 2.4, z - d / 2 - 0.82, 180)
    opening(f, 0, 0, 4.2, 4.6, trim, 'Void_1b140e', None, None, False)
    for e in (-1, 1):
        f.box('DECO_doors__Wood_5d4630', e * 1.05, 0, 0.12, 2.0, 4.5, 0.2)
        for u in (0.8, 2.3, 3.8):
            f.box('DECO_iron__Metal_2f3133', e * 1.05, u, 0.24, 1.9, 0.2, 0.08, bottom=True)
        banner(f, e * 5, 11.5, 0.5, 0, 2.6, 7.5, team)
        torch(f, e * 3.3, 3.4, 0.1, 0)
        for k, glow in ((1, 'Glow_ffc070'), (2, INK)):
            opening(Place(f, 0, 0, -0.45), e * (1.9 if k > 1 else 8.6), 7.4 + k * 2.4, 1.1, 2.4, trim, glow)
    for e in (-1, 1):
        crown(o, f'DECO_curtaintop__{body}', [(-w / 2, z), (w / 2, z)], h, e * (d / 2 - 0.3))
        crown(o, f'DECO_curtaintop__{body}', [(0, z - d / 2), (0, z + d / 2)], h, e * (w / 2 - 0.3))
    hip(o, f'DECO_roofs__{roof}', 0, h + 0.4, z, w - 5, 6.5, d - 5)
    flag(o, 0, h + 6, z, 9, team, 120, 4.6)


def chapel(o, x, z, s):
    house(o, x, z, 180, 10, 18, 7.5, dict(s, pane=1.0, tall=2.8, pitch=0.7), door=(0,), lit=0.7)
    q = Place(o, x, 0, z - 10.4, 0)
    w = s['wall'][0]
    q.box(f'SOLID_house__{w}', 0, -3, 0, 5, 17, 4.6)
    for k in range(4):
        opening(Place(q, *[(0, 0, 2.3), (2.5, 0, 0), (0, 0, -2.3), (-2.5, 0, 0)][k], k * 90), 0, 10.6, 1.5, 2.4, s['trim'], INK)
    q.box(f'DECO_trim__{s["trim"]}', 0, 13.7, 0, 5.6, 0.5, 5.2, bottom=True)
    hip(q, f'DECO_roofs__{s["roof"][0]}', 0, 14.3, 0, 5, 7.5, 4.6)


def smithy(o, x, z, body):
    """An open shed, its hearth lit."""
    q = Place(o, x, 0, z, 90)
    for e in (-1, 1):
        q.box('SOLID_shed__Wood_54402a', e * 3.4, 0, 2.4, 0.42, 3.4, 0.42)
    q.box(f'SOLID_shed__{body}', 0, -0.2, -2.2, 7.6, 3.6, 0.8)
    q.solid('DECO_roofs__Roof_74503c', [[(-4.2, 4.3, -2.8), (4.2, 4.3, -2.8), (4.2, 3.2, 3.2), (-4.2, 3.2, 3.2)], [(-4.2, 4.1, -2.8), (4.2, 4.1, -2.8), (4.2, 3.0, 3.2), (-4.2, 3.0, 3.2)]], (0, 3.7, 0))
    q.box(f'SOLID_shed__{body}', -1.6, 0, -1.2, 2.2, 1.1, 1.6)
    q.box('DECO_lit__Glow_ff7a2a', -1.6, 1.1, -1.2, 1.5, 0.12, 1.0)
    flame(q, -1.6, 1.15, -1.2, 0.4, 1.1)
    q.box(f'DECO_shed__{body}', -1.6, 3.3, -2.0, 1.6, 3.4, 1.2)
    q.box('SOLID_shed__Wood_54402a', 1.4, 0, 0.3, 0.7, 0.75, 0.7)
    q.box('SOLID_shed__Metal_2f3133', 1.4, 0.75, 0.3, 0.5, 0.35, 1.2)


def stall(o, x, z, yaw, cloth, seed, y=0.0, goods=('Fabric_a9793f', 'Straw_b89a55', 'Fabric_7d3b2c', 'Wood_9a6b3a')):
    """A trader's table under a sloping cloth."""
    q = Place(o, x, y, z, yaw)
    for e in (-1, 1):
        q.box('SOLID_stalls__Wood_54402a', e * 1.9, 0, 1.1, 0.24, 2.5, 0.24)
        q.box('SOLID_stalls__Wood_54402a', e * 1.9, 0, -1.1, 0.24, 3.1, 0.24)
    n = 6
    at = lambda i, c, t: ((i / n - 0.5) * 4.6, (3.1 if c < 0 else 2.45) - 0.16 * math.sin(math.pi * (i % 2)) - 0.1 * (i % 2) + t, c)
    for i in range(n):
        q.solid(f'DECO_awnings__{cloth}', [[at(i, -1.3, 0), at(i + 1, -1.3, 0), at(i + 1, 1.7, 0), at(i, 1.7, 0)]], (0, -9, 0))
        q.solid(f'DECO_awnings__{cloth}', [[at(i, -1.3, -0.04), at(i + 1, -1.3, -0.04), at(i + 1, 1.7, -0.04), at(i, 1.7, -0.04)]], (0, 19, 0))
        q.solid(f'DECO_awnings__{cloth}', [[at(i, 1.7, 0), at(i + 1, 1.7, 0), at(i + 1, 1.72, -0.35), at(i, 1.72, -0.35)]], (0, 2, -9))
    q.box('SOLID_stalls__Wood_7a5c3a', 0, 0.75, 0.2, 3.9, 0.14, 1.5, bottom=True)
    q.box('SOLID_stalls__Wood_6d4c2e', 0, 0, 0.2, 3.5, 0.75, 1.1)
    for k in range(5):
        g = goods[(k * 3 + seed) % len(goods)]
        if (k + seed) % 2:
            q.lathe(f'DECO_goods__{g}', -1.5 + k * 0.75, 0.89, 0.15, [(0.24, 0), (0.33, 0.2), (0.24, 0.4), (0, 0.5)], 8)
        else:
            q.box(f'DECO_goods__{g}', -1.5 + k * 0.75, 0.89, 0.2, 0.55, 0.3, 0.8, k * 11, taper=0.1)


def hay(o, x, z, yaw, y=0.0):
    q = Place(o, x, y, z, yaw)
    for a, u, c, t in ((-0.75, 0, 0, 4), (0.8, 0, 0.1, -6), (0.05, 0.85, 0.05, 11)):
        q.box('SOLID_hay__Straw_b89a55', a, u, c, 1.4, 0.85, 1.9, t, taper=0.05)


def rack(o, x, z, yaw, team, y=0.0):
    """Shields and pikes before the king's door."""
    q = Place(o, x, y, z, yaw)
    for e in (-1, 1):
        q.box('SOLID_stalls__Wood_54402a', e * 1.6, 0, 0, 0.3, 1.7, 0.5)
    q.box('SOLID_stalls__Wood_54402a', 0, 1.3, 0, 3.4, 0.22, 0.24, bottom=True)
    for k in range(4):
        beam(q, 'DECO_rack__Wood_7a5c3a', (-1.2 + k * 0.8, 0, 0.5), (-1.2 + k * 0.8, 3.0, -0.1), 0.12)
        q.lathe('DECO_rack__Metal_8b9094', -1.2 + k * 0.8, 2.95, -0.1, [(0.03, 0), (0.1, 0.1), (0, 0.5)], 4)
    for k in range(3):
        g = At(q, -0.95 + k * 0.95, 0.75, 0.42, 0)
        g.solid(f'DECO_rack__{"Metal_9a2f24" if team == 0 else "Metal_2c4c86"}', [[(-0.36, 0.5, 0), (0, 0.56, 0.1), (0, -0.55, 0.05), (-0.33, 0, 0)], [(0.36, 0.5, 0), (0, 0.56, 0.1), (0, -0.55, 0.05), (0.33, 0, 0)]], (0, 0, -5))


def ruts(b, o, p, q, c, on='Earth_5d4e3c'):
    """Cart tracks, by a half's own axes."""
    at = lambda s: (lambda v: (v[0], v[2]))(o.p((s[0], 0, s[1])))
    tyre_marks(b, (at(p), at(q), at(c)), on=on)


def well(o, x, z, body, y=0.0, roof='Roof_74503c'):
    o.lathe(f'SOLID_well__{body}', x, y, z, [(1.5, -0.1), (1.45, 0.25), (1.3, 0.3), (1.3, 1.0), (1.45, 1.05), (1.45, 1.25), (1.0, 1.25), (1.0, 0.4)], 14)
    o.cylinder(f'DECO_slits__{INK}', x, y + 0.3, z, 1.02, 0.12, 14)
    for e in (-1, 1):
        o.box('SOLID_well__Wood_54402a', x + e * 1.25, y + 1.2, z, 0.3, 2.3, 0.3)
    o.box('DECO_timber2__Wood_54402a', x, y + 2.6, z, 2.6, 0.26, 0.26, bottom=True)
    if roof:
        o.gable(f'DECO_roofs__{roof}', x, y + 3.4, z, 2.4, 1.1, 2.8, 90, 0.35)


def stakes(o, x, z, n, yaw, y=0.0):
    """Sharpened trunks on a log: cover a car can see over."""
    q = Place(o, x, y, z, yaw)
    q.box('SOLID_stakes__Bark_5f4d3c', 0, 0.35, 0, n * 0.9 + 0.6, 0.5, 0.5, bottom=True)
    for k in range(n):
        a = (k - (n - 1) / 2) * 0.9
        for e in (-1, 1):
            beam(q, 'SOLID_stakes__Wood_7a5c3a', (a + e * 0.12, 0, -e * 0.9), (a + e * 0.12, 1.5, e * 0.7), 0.28)


def bridge_tower(b, body, trim, roof):
    """The stone bridge and the tower in its middle."""
    wet = 'Ashlar_6f6a5c_damp'
    for q in (-1, 1):
        sweep(b, f'SOLID_bridge__{body}', [(q * 5.7, -9), (q * 5.7, -3.4)], [(-0.3, -0.5), (-0.3, 0.95), (0.3, 0.95), (0.3, -0.5)])
        sweep(b, f'SOLID_bridge__{body}', [(q * 5.7, 3.4), (q * 5.7, 9)], [(-0.3, -0.5), (-0.3, 0.95), (0.3, 0.95), (0.3, -0.5)])
        for z in (-6.2, 6.2):
            sweep(b, f'DECO_trim__{trim}', [(q * 5.7, z - 2.9), (q * 5.7, z + 2.9)], [(-0.42, 0.95), (-0.42, 1.15), (0.42, 1.15), (0.42, 0.95)])
        b.box(f'SOLID_bridge__{wet}', 0, -4, q * 9.3, 12.6, 3.5, 1.4)
        # two shallow arches either side of the pier the tower stands on
        for z0, z1 in ((-8.7, -3.6), (3.6, 8.7)):
            arch(Place(b, q * 6.02, 0, 0, 90), f'DECO_bridge__{body}', -z1, -z0, -2.2, 1.5, 0.0, -0.3, 0.3, 8, f'DECO_trim__{trim}', 0.35)
    b.box(f'SOLID_bridge__{wet}', 0, -4, 0, 15.4, 3.95, 7.2)
    o = Place(b)
    gatehouse(o, 0, 0, 0, 15, 13, 6.4, 8.6, body, trim, 4.2, leaves='Wood_5d4630')
    hip(o, f'DECO_roofs__{roof}', 0, 13.8, 0, 13, 8, 4.6)
    for e in (-1, 1):
        q = Place(b, 0, 0, e * 3.2, 0 if e > 0 else 180)
        for x in (-3.4, 0, 3.4):
            opening(q, x, 9.0, 1.0, 1.9, trim, 'Glow_ffc070' if x else INK)
        for x in (-5.4, 5.4):
            torch(q, x, 3.6, 0.05, 0)
            banner(q, x, 8.8, 0.15, 0, 1.5, 3.6, 1 if e > 0 else 0)
    b.lamp(0, 5.2, 5.6, (1, 0.62, 0.28), 24, 17)
    b.lamp(0, 5.2, -5.6, (1, 0.62, 0.28), 24, 17)


def tent(b, x, y, z, yaw, w, d, h, cloth, pre='DECO'):
    q = Place(b, x, y, z, yaw)
    for e in (-1, 1):
        n = 5
        rows = [[(e * (w / 2) * (1 - i / n), 0.2 + h * (i / n) ** 1.25 if i else 0.0, c) for i in range(n + 1)] for c in (-d / 2, d / 2)]
        for i in range(n):
            q.solid(f'{pre}_tents__{cloth}', [[rows[0][i], rows[0][i + 1], rows[1][i + 1], rows[1][i]]], (0, 0, 0))
            for c, k in ((-d / 2, 0), (d / 2, 1)):
                q.solid(f'{pre}_tents__{cloth}', [[rows[k][i], rows[k][i + 1], (0, rows[k][i + 1][1], c), (0, rows[k][i][1], c)]], (0, 1, 0))
    q.box('DECO_tentpoles__Wood_54402a', 0, h - 0.1, 0, 0.18, 0.5, d + 1, bottom=True)
    q.box(f'DECO_slits__{INK}', 0, 0, d / 2 + 0.02, w * 0.2, h * 0.55, 0.03)


def trebuchet(b, x, y, z, yaw, s=1.0):
    q, W = Place(b, x, y, z, yaw), 'DECO_engines__Wood_5d4630'
    for e in (-1, 1):
        q.box(W, e * 2.2 * s, 0, 0, 0.6 * s, 0.6 * s, 12 * s, bottom=True)
        for f in (-1, 1):
            beam(q, W, (e * 2.2 * s, 0.4, f * 4.6 * s), (e * 1.6 * s, 9 * s, 0), 0.5 * s)
        beam(q, W, (e * 2.1 * s, 4.4 * s, -2.4 * s), (e * 2.1 * s, 4.4 * s, 2.4 * s), 0.4 * s)
    for c in (-5.4, 0, 5.4):
        q.box(W, 0, 0.1, c * s, 5 * s, 0.5 * s, 0.6 * s, bottom=True)
    beam(q, W, (-2 * s, 9 * s, 0), (2 * s, 9 * s, 0), 0.6 * s)
    beam(q, W, (0, 6.2 * s, 3.4 * s), (0, 17 * s, -10 * s), 0.7 * s)
    q.box('DECO_engines__Wood_6d4c2e', 0, 3.0 * s, 3.6 * s, 2.6 * s, 3.2 * s, 2.6 * s, bottom=True, taper=0.1)
    beam(q, 'DECO_iron__Metal_2f3133', (0, 17 * s, -10 * s), (0, 11 * s, -11.5 * s), 0.18 * s)


def siege_tower(b, x, y, z, yaw):
    q, W = Place(b, x, y, z, yaw), 'DECO_engines__Wood_5d4630'
    for k in range(4):
        w = 6.4 - k * 0.7
        q.box('DECO_engines__Wood_7a5c3a', 0, 1 + k * 3.3, 0, w, 3.1, w, taper=0.04, bottom=True)
        q.box(W, 0, 0.85 + k * 3.3, 0, w + 0.5, 0.35, w + 0.5, bottom=True)
        for e in (-1, 1):
            q.box(f'DECO_slits__{INK}', e * w * 0.25, 2.4 + k * 3.3, w / 2 - 0.02, 0.8, 0.8, 0.1, bottom=True)
            beam(q, W, (e * w / 2, 1.1 + k * 3.3, w / 2), (-e * w / 2 * 0.95, 4.1 + k * 3.3, w / 2), 0.22)
    q.box('DECO_engines__Fabric_7a6a50', 0, 14.2, 0, 5.4, 0.4, 5.4, bottom=True)
    q.box(W, 0, 11.2, 4.2, 2.6, 0.25, 4.6, bottom=True)
    for e in (-1, 1):
        for f in (-1, 1):
            wheel(q, e * 3.5, 1.0, f * 2.2, 1.0, 'DECO_engines__Wood_54402a', 0.35)


def siege(b, line, body):
    """The country round the walls: the camp east and west, villages, wood and hills, a windmill turning on one of them."""
    far = lambda x, z: max(abs(x) - 62, abs(z) - 88, 0)
    def height(x, z):
        d = max(abs(x) - 66, abs(z) - 90, 0)
        y = -0.6 + 2.2 * fbm(x, z, 60, 3) * smooth(0, 40, d) + 46 * smooth(110, 420, d + 60 * fbm(x, z, 170, 5)) * (0.7 + 0.8 * fbm(x, z, 120, 8)) + 5 * fbm(x, z, 70, 2) * smooth(30, 120, d)
        river = abs(z + 20 * math.sin((abs(x) - 66) / 60) * smooth(66, 130, abs(x)))
        return y + (min(-5, y) - y) * (1 - smooth(10, 20, river)) if abs(x) > 60 else y
    def paint(x, z, y, up):
        d = far(x, z)
        if y < -1.6:
            return 'Earth_56483a_damp'
        if d < 34 and abs(z) < 74 and fbm(x, z, 26, 7) > -0.16 * (d < 22):
            return 'Earth_7d6a50'
        f = fbm(x, z, 55, 12)
        return 'Turf_8b8a4c' if f > 0.16 else 'Turf_54683a' if f < -0.2 else None
    ring_land(b, height, 'Turf_6a7a42', line[:-1], reach=560, near=9, steep='Cliff_7f776a', steep_at=0.78, paint=paint)
    rnd = b.random
    cloth = ['Fabric_c9b995', 'Fabric_b5a07a', 'Fabric_a98a6a', 'Fabric_8f4a38', 'Fabric_4d5f7c']
    spots = []
    for k in range(200):
        e = rnd.choice((-1, 1))
        x, z = e * rnd.uniform(78, 128), rnd.uniform(-92, 92)
        if abs(z) < 24 or any(math.dist((x, z), p) < 9.5 for p in spots) or len(spots) > 46:
            continue
        spots.append((x, z))
        big = rnd.random() < 0.2
        tent(b, x, height(x, z), z, e * -90 + rnd.uniform(-35, 35), 6.5 if big else 4.4, 8 if big else 5.6, 5.4 if big else 3.4, rnd.choice(cloth[2:] if big else cloth[:3]))
    for x, z, yaw, s in ((82, 40, 82, 1.1), (84, -52, 98, 1.0), (-82, -34, 262, 1.15), (-84, 56, 278, 1.0), (72, 104, 205, 1.0), (-70, -106, 25, 1.1)):
        trebuchet(b, x, height(x, z), z, yaw, s)
    siege_tower(b, 72.5, height(72, 28), 30, 270)
    siege_tower(b, -72.5, height(-72, -40), -42, 90)
    for x, z in ((76, 60), (-76, 34), (77, -30), (-78, -66)):
        flame(b, x, height(x, z), z, 1.0, 2.8)
    for x, z, t in ((96, 30, 1), (-100, 52, 0), (100, -46, 1), (-96, -40, 0)):
        flag(b, x, height(x, z), z, 11, t, 60, 4.5)
    far_town = dict(wall=['Plaster_cdbf9f_runs', 'Plaster_bfae8c_runs'], trim='Stone_7d7566', roof=['Roof_8a4a34', 'Roof_74503c'], shape='gable', pitch=0.6)
    homes = []
    for cx, cz, n in ((20, 168, 16), (-60, -172, 14), (190, 70, 10), (-200, -40, 9)):
        for k in range(n * 6):
            x, z = cx + rnd.gauss(0, 26), cz + rnd.gauss(0, 18)
            y = height(x, z)
            if far(x, z) < 30 or y < -0.5 or any(math.dist((x, z), p) < 12 for p in homes) or sum(1 for p in homes if math.dist(p, (cx, cz)) < 70) >= n:
                continue
            homes.append((x, z))
            house(b, x, z, rnd.uniform(0, 360), rnd.uniform(7, 10), rnd.uniform(9, 14), rnd.uniform(4, 6), far_town, y, False, (), 0, True)
    trees = ['Art/Flora/StreetTree_Round', 'Art/Flora/StreetTree_Tall', 'Art/Flora/Bush_Wide']
    b.scatter(trees, 130, lambda x, z: far(x, z) > 40 and abs(z) > 24 and not (abs(x) > 62 and abs(z) < 96 and far(x, z) < 72) and fbm(x, z, 70, 21) > 0.0, height, 8, (1.3, 2.6), 330, clear=[(*p, 9) for p in homes] + [(128, 128, 22)])
    return height


def windmill(b, x, y, z, yaw):
    q = Place(b, x, y, z, yaw)
    q.lathe('DECO_mill__Plaster_d6cbb2_runs', 0, -2, 0, [(4.6, 0), (4.4, 4), (3.5, 13.5)], 16)
    q.lathe('DECO_roofs__Roof_4d5560', 0, 11.2, 0, [(3.3, 0), (4.0, 0.1), (3.2, 2.4), (1.2, 4), (0, 4.3)], 16)
    hub = q.p((0, 11.6, 4.4))
    b.hub('sails', *hub, yaw, (0, 0, 1), 16)
    b.box('HUB_sails_hub__Wood_54402a', 0, -0.5, -0.6, 1, 1, 1.6, bottom=True)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        c, s = math.cos(a), math.sin(a)
        beam(b, 'HUB_sails_arm__Wood_54402a', (0, 0, 0), (9 * c, 9 * s, 0), 0.34)
        f = [(c * r - s * w, s * r + c * w, 0.12) for r, w in ((1.8, 0.1), (9, 0.1), (9, 2.1), (1.8, 2.1))]
        panel(b, 'HUB_sails_cloth__Fabric_c9b995', f, 0.1)


# --- the caravan town ---------------------------------------------------------------------------------------------------------------

def crag(b, line, top, foot, lean, material, skip=(), rows=4, name='bank'):
    """Broken rock down a bank, land on the line's left. skip: (x, half width) of what comes down through it."""
    fine = walk(line, 2.3)
    out = moved(fine, -1.0, False)
    cols = []
    for p, q in zip(fine, out):
        col = []
        for r in range(rows + 1):
            t = r / rows
            y = top + (foot - top) * t
            n = fbm(p[0] + y * 2, p[1] - y, 6, 3) * 1.4 + fbm(p[0], p[1] + y * 3, 2.2, 9) * 0.6
            e = 0.02 if r == 0 else max(0.05, lean * (0.2 + 0.8 * t ** 0.7) * (0.9 + n))
            col.append((p[0] + (q[0] - p[0]) * e, y - 0.03, p[1] + (q[1] - p[1]) * e))
        cols.append((p, q, col))
    for (p, q, a), (p2, q2, c) in zip(cols, cols[1:]):
        if any(abs((p[0] + p2[0]) / 2 - x) < w for x, w in skip):
            continue
        for r in range(rows):
            b.solid(f'SOLID_{name}_smooth_rock__{material}', [[a[r], c[r], c[r + 1], a[r + 1]]], (2 * p[0] - q[0], a[r][1] - 1.5, 2 * p[1] - q[1]))


def palm(o, x, z, scale=1.0, y=0.0, tall=False, solid=True):
    o.prop('Art/Flora/Plants/ShorePalm' + ('Tall' if tall else ''), x, y - 0.1, z, (x * 37 + z * 11) % 360, scale)
    if solid:
        o.box('COL_palms__none', x, y - 0.2, z, 0.8, 5, 0.8)


def sail(o, a, c, d, e, cloth, dip=0.7):
    """A cloth slung between four points."""
    n = 5
    at = lambda u, v: tuple((a[i] * (1 - u) + c[i] * u) * (1 - v) + (e[i] * (1 - u) + d[i] * u) * v - (dip * 16 * u * (1 - u) * v * (1 - v) if i == 1 else 0) for i in range(3))
    for i in range(n):
        for j in range(n):
            f = [at(i / n, j / n), at((i + 1) / n, j / n), at((i + 1) / n, (j + 1) / n), at(i / n, (j + 1) / n)]
            o.solid(f'DECO_awnings_smooth_sail__{cloth}', [f], (f[0][0], -60, f[0][2]))
            o.solid(f'DECO_awnings_smooth_lining__{cloth}', [[(x, y - 0.05, z) for x, y, z in f]], (f[0][0], 90, f[0][2]))


def dome(o, x, y, z, r, body, n=18, squash=1.0, drum=1.2, trim=None, pre='DECO', ball=True):
    k = 7
    if drum:
        o.lathe(f'{pre}_domes__{trim or body}', x, y, z, [(r * 1.06, 0), (r * 1.06, drum - 0.25), (r * 1.14, drum - 0.2), (r * 1.14, drum), (r, drum)], n)
    o.lathe(f'{pre}_domes_smooth_shell__{body}', x, y + drum, z, [(r * math.cos(math.pi / 2 * i / k), r * squash * math.sin(math.pi / 2 * i / k)) for i in range(k + 1)], n)
    if ball:
        o.cylinder('DECO_finial__Brushed_b08a3c', x, y + drum + r * squash - 0.1, z, 0.12, 1.2, 6)
        o.ball('DECO_finial__Brushed_b08a3c', x, y + drum + r * squash + 1.1, z, 0.28, 8)


def jar(o, x, z, y=0.0, s=1.0, clay='Plaster_a8623c'):
    o.lathe(f'SOLID_jars__{clay}', x, y, z, [(0.2 * s, 0), (0.42 * s, 0.5 * s), (0.45 * s, 0.8 * s), (0.2 * s, 1.15 * s), (0.17 * s, 1.35 * s), (0.25 * s, 1.45 * s), (0.12 * s, 1.44 * s), (0, 1.3 * s)], 10)


def desert(b):
    """A walled town on the caravan road, cut in two by a dry river: over the stone bridge, over the timber one, or down the banks and along its bed."""
    SAND_, ROAD, BED = ('Sand', 'Sand_c4a888'), ('Stone', 'Paver_a8957c'), ('Gravel', 'Gravel_ab9a82')
    EARTH, FLAG = ('Dirt', 'Earth_9c8068'), ('Stone', 'Slab_c2b299')
    WALL, TRIM, MUD, ROCK = 'Ashlar_b9a184_runs', 'Slab_d6c6a6', 'Plaster_b69878_runs', 'Strata_a87a5c'
    TEAL = 'Roof_3a6e70'
    bed, up = -3.4, 2.8
    mid = lambda x: 0.42 * x + 5 * math.sin(x / 13)
    half_w = lambda x: 9 + 1.5 * math.cos(x / 11)
    N, S = lambda x: mid(x) + half_w(x), lambda x: mid(x) - half_w(x)
    xs = sorted({*[-62 + 4 * k for k in range(32)], -5.5, 0.0, 5.5, 30.0, 34.0, 38.0, -30.0, -34.0, -38.0})
    L = Layout()
    L.floor(BED, bed, twin=False, poly=[(x, S(x) - 3) for x in xs] + [(x, N(x) + 3) for x in xs[::-1]])
    L.floor(SAND_, poly=[(x, N(x)) for x in xs] + [(62, 76), (54, 86), (-54, 86), (-62, 76)])
    for x, z, rx, rz, k in ((-46, 62, 8, 12, 1), (14, 52, 9, 4, 2), (-8, 20, 12, 6, 3), (42, 44, 7, 9, 4), (-54, -4, 6, 7, 5), (30, 78, 7, 5, 6)):
        L.floor(EARTH, poly=blob(x, z, rx, rz, k))
    L.floor(ROAD, poly=[(-5.5, N(-5.5) + 0.01), (0, N(0) + 0.01), (5.5, N(5.5) + 0.01), (7, 26), (6.4, 46), (9, 60), (-9, 60), (-6.6, 44), (-7, 22)])
    L.floor(ROAD, poly=[(30.0, N(30.0) + 0.01), (34, N(34) + 0.01), (38.0, N(38.0) + 0.01), (38, 40), (36, 52), (28, 52), (7, 42), (7, 37), (26, 40), (30, 37)])
    L.floor(ROAD, poly=[(-7, 41), (-27, 39.4), (-29, 54), (-27, 75), (-33, 75), (-34.6, 54), (-29, 26), (-28, 18), (-22, 18), (-23, 27), (-22, 34), (-7, 36)])
    L.floor(FLAG, poly=rect(-26, 57, 26, 85))
    L.floor(FLAG, up, poly=rect(45, 54, 61, 67))
    L.floor(EARTH, up, poly=rect(-60, 20, -45, 44))
    L.floor(ROAD, 0.02, twin=False, thin=0.55, poly=[(x, S(x)) for x in (-5.5, 0, 5.5)] + [(x, N(x)) for x in (5.5, 0, -5.5)])
    L.floor(('Wood', 'Wood_8a6844'), 0.02, thin=0.45, poly=[(x, S(x)) for x in (30.0, 34, 38.0)] + [(x, N(x)) for x in (38.0, 34, 30.0)])
    a, c = N(-20), N(50)
    L.ramp(BED, (-20, a + 18.5), (-20, a - 0.6), 10, 0, bed)
    L.ramp(BED, (50, c + 18.5), (50, c - 0.6), 9, 0, bed)
    L.ramp(EARTH, (33, 60), (45, 60), 8, 0, up)
    L.ramp(EARTH, (52.5, 80.5), (52.5, 67), 9, 0, up)
    L.ramp(EARTH, (-52, 58), (-52, 44), 9, 0, up)
    L.ramp(EARTH, (-31, 32), (-45, 32), 8.5, 0, up)
    L.put(b, band=0.45, edge=TRIM, step=TRIM, skirt=MUD, below=-4.5)
    b.water(bed + 0.13, 0, poly=[(x, mid(x) - 2.6 - 1.4 * math.sin(x / 7)) for x in range(-62, 63, 4)] + [(x, mid(x) + 2.6 + 1.4 * math.sin(x / 5)) for x in range(62, -63, -4)])
    s = dict(wall=['Plaster_c9b090_runs', 'Plaster_b08c6c_runs', 'Plaster_d8c8ac_runs', 'Plaster_a27e62_runs'], trim='Slab_d6c6a6', foot='Plaster_a87f52', roof=['Roof_8c7458'], shape='flat', beams='Wood_5f4428',
             shutter='Wood_6b4a2c', bars='Wood_4a3420', glow='Glow_ffc878', pane=0.9, tall=1.3)
    blue = dict(s, shutter='Wood_2f6f74')
    line = [(63, 9), (63, 76), (54.5, 87), (-54.5, 87), (-63, 76), (-63, -30)]

    def half(o, team):
        crag(o, [(x, N(x)) for x in xs][::-1], 0, bed - 0.3, 1.0, ROCK, ((-20, 5.6), (50, 5.1)))
        # the caravanserai: the king's yard
        for p in ([(-26, 57), (-7.5, 57)], [(7.5, 57), (26, 57)], [(26, 57), (26, 65)], [(26, 75), (26, 86)], [(-26, 86), (-26, 75)], [(-26, 65), (-26, 57)]):
            curtain(o, p, 6.0, 1.5, WALL, TRIM, out=-1, slits=30)
        portal(o, 0, 57, 0, 15, 11, 5, 9, WALL, TRIM, team)
        for e in (-1, 1):
            gatehouse(o, e * 26, 70, 90, 10.6, 7.4, 2.6, 7.8, WALL, TRIM, 3.9, rise=2.6, team=team)
            mud_tower(o, e * 26, 57, 3.0, 9.5, WALL, TRIM)
        arcade(o, -21, 21, 82.4, 7, 5.2, WALL, TRIM, 3.4, TEAL)
        hall(o, team, WALL, TRIM, TEAL, s)
        fountain(o, -14, 71, 'Slab_d8c094', 2.0)
        # houses and what hangs between them
        for x, z, yaw, w, d, h, q in ((-34, 10, 0, 10, 12, 6.8, s), (-53, 6, 90, 12, 12, 3.8, s), (-39.5, 47.5, 90, 10, 9, 7.0, blue), (-14, 29.5, 90, 9, 9.5, 6.6, s), (-43.2, 67, 90, 12, 9.4, 3.9, s),
                                      (15, 30.0, 270, 11, 10, 6.8, blue), (17.5, 47.4, 180, 11, 7.4, 3.9, s), (37, 81, 180, 10, 8, 3.8, blue)):
            house(o, x, z, yaw, w, d, h, q)
        dome(o, -39.5, 7.0, 47.5, 3.2, 'Plaster_e6d3ae_runs', 16, 0.9, 0.9)
        shrine(o, 57.4, 61, up, MUD, TEAL)
        for f, cloth in ((((-29, 5.9, 5), (-29, 5.9, 14), (-15.5, 4.3, 14.4), (-15.5, 4.3, 5.4)), 'Fabric_b5482f'), (((-9.3, 5.7, 26), (-9.3, 5.7, 33), (10, 5.9, 34), (10, 5.9, 27)), 'Fabric_d9b271'),
                         (((-9.3, 5.4, 33.4), (-18, 5.4, 34.4), (-34.9, 6, 44), (-34.9, 6, 50)), 'Fabric_2f7d7c'), (((20, 5.8, 27), (20, 5.8, 35), (30, 4.2, 36), (30, 4.2, 28)), 'Fabric_b5482f'),
                         (((-47, 3.6, 3), (-47, 3.6, 11), (-39, 5.8, 12), (-39, 5.8, 4)), 'Fabric_d9b271')):
            sail(o, *f, cloth)
        for x, z in ((-15.5, 14.4), (-15.5, 5.4), (30, 36), (30, 28)):
            o.box('SOLID_stalls__Wood_54402a', x, -0.2, z, 0.34, 4.7, 0.34)
        for x, z, yaw, cl, k, y in ((-26.6, 9.6, 90, 'Fabric_c98a3c', 2, 0), (-9.8, 44.4, 90, 'Fabric_2f7d7c', 4, 0), (42.6, 35, 90, 'Fabric_d9b271', 5, 0), (-57.6, 31, 90, 'Fabric_b5482f', 6, up),
                                    (49, 65.4, 180, 'Fabric_d9b271', 7, up)):
            stall(o, x, z, yaw, cl, k, y, ('Fabric_a9452f', 'Straw_d8b15a', 'Fabric_d8c9a4', 'Plaster_a8623c'))
        for x, z, sc, t, y in ((-12, 9.5, 1.0, 1, 0), (-26.6, 20.6, 0.9, 0, 0), (10.5, 20.8, 1.0, 1, 0), (42, 29, 1.0, 0, 0), (-58.5, 15.5, 0.9, 1, 0), (-43, 54, 1.1, 1, 0), (29.5, 46.5, 0.9, 0, 0), (-17.5, 62, 0.95, 0, 0),
                               (17.5, 62, 0.95, 1, 0), (-58.2, 41.5, 0.8, 0, up), (-38, 79.5, 1.0, 1, 0), (-9, -1.3, 0.8, 0, bed), (28, 8.2, 0.9, 1, bed)):
            palm(o, x, z, sc, y, t)
        for x, z, k, y in ((-58.6, 79, 4, 0), (23, 61, 4, 0), (-23, 77, 5, 0), (46.6, 55.6, 3, up), (-47, 22, 4, up), (9, 53.4, 3, 0)):
            crates(o, x, z, x * 5, k, y, 'Wood_9a7546')
        for x, z, y in ((-21.6, 78.8, 0), (-22.6, 78.9, 0), (22, 79.4, 0), (-9.7, 38.3, 0), (-10.6, 38.8, 0), (20.5, 53, 0), (21.5, 52.7, 0), (59.8, 55.4, up), (-28.3, 24, 0), (42, 51, 0), (-46.3, 42.6, up)):
            jar(o, x, z, y, 1.0 + 0.2 * (int(x) % 2))
        cart(o, -24, 54.2 - 1.6, 80, 'Fabric_a9793f')
        cart(o, -33, 83, 80, None)
        well(o, 58, 51, 'Ashlar_b9a184_runs', 0, None)
        for x, z, lit in ((-9.6, 53, True), (9.6, 53 - 3.2, False), (-22.8, 60, False), (22.6, 81 - 2, False)):
            brazier(o, x, z, 0, 'Slab_d8c094', light=lit)
        for x, z, r in ((-46, -12.5, 1.5), (6.5, 6.3, 1.2), (57, 27, 1.3), (22.5, 12.5, 1.6)):
            rubble(o, x, z, r, 6, 'Cliff_b98a5c', bed, x, 1.15)
        # the town wall
        q = [(63, N(62) + 1), (63, 76), (54.5, 87), (27, 87)]
        curtain(o, q, 7.0, 2.0, MUD, MUD, out=-1, slits=40, name='townwall')
        curtain(o, [(-27, 87), (-54.5, 87), (-63, 76), (-63, N(-62) + 1)], 7.0, 2.0, MUD, MUD, out=-1, slits=40, name='townwall')
        for x, z in ((63.6, 77), (55, 88), (-55, 88), (-63.6, 77), (63.6, N(62) + 3), (-63.6, N(-62) + 3), (-63.6, 28)):
            mud_tower(o, x, z, 3.4, 10.5, MUD, MUD)
        starts(o, team, (0, 75, 180), [(-3.4, 47, 180), (3.4, 50, 180), (-10, 62.5, 180), (12, 63.8, 180), (-4, 28, 180), (4, 31, 180), (34.2, 44, 180), (34.2, 51, 180)])
        # the wheel that lifts the river to the gardens
        x = 44.0
        slope = math.degrees(math.atan2(-(S(x + 1) - S(x - 1)), 2))
        q = Place(o, x, 0, S(x) + 2.1, slope)
        for e in (-1, 1):
            for f in (-1, 1):
                beam(q, 'SOLID_noria__Wood_54402a', (f * 2.2, bed - 0.2, e * 0.9), (0, 0.9, e * 0.9), 0.42)
        q.box('DECO_noria__Wood_54402a', 0, 0.55, 0, 0.5, 0.5, 2.3, bottom=True)
        b.hub(('wheelred', 'wheelblue')[team], *q.p((0, 0.8, 0)), q.yaw + o.yaw, (0, 0, 1), 20)
    both(b, half)
    b.box('DECO_bridge__Slab_b89a6c', 0, -0.9, 0, 9.6, 0.4, 15, bottom=True)
    for e in (-1, 1):
        edge = [(e * 5.1, S(e * 5.1)), (e * 5.1, N(e * 5.1))]
        sweep(b, f'SOLID_bridge__{WALL}', edge, [(-0.35, -0.6), (-0.35, 0.95), (0.35, 0.95), (0.35, -0.6)])
        sweep(b, f'DECO_trim__{TRIM}', edge, [(-0.47, 0.95), (-0.47, 1.16), (0.47, 1.16), (0.47, 0.95)])
        o = Place(b, e * 5.5, 0, (edge[0][1] + edge[1][1]) / 2, 90)
        for k in (-1, 1):
            arch(o, f'DECO_bridge__{WALL}', k * 4.9 - 3.9, k * 4.9 + 3.9, -2.6, 1.9, 0.0, -0.3, 0.3, 9, f'DECO_trim__{TRIM}', 0.35)
        for k in (-1, 0, 1):
            o.box(f'SOLID_bridge__{WALL}', k * 9.5, bed - 0.5, 0, 2.0, 3.45, 1.4)
    b.box(f'SOLID_bridge__{WALL}', 0, bed - 0.5, 0, 11, 3.3, 1.8, 0)
    for s_ in (1, -1):
        o = Place(b, yaw=0 if s_ > 0 else 180)
        for e in (-3.75, 3.75):
            z0, z1 = S(34 + e), N(34 + e)
            o.box('SOLID_bridge__Wood_6b4a2c', 34 + e, 0, (z0 + z1) / 2, 0.34, 0.5, z1 - z0 + 1)
            for f in (0.28, 0.72):
                beam(o, 'SOLID_bridge__Bark_6a5644', (34 + e, bed - 0.3, z0 + (z1 - z0) * f), (34 + e, -0.3, z0 + (z1 - z0) * f), 0.55)
    ring = [(63, -76), (63, 76), (54.5, 87), (-54.5, 87), (-63, 76), (-63, -76), (-54.5, -87), (54.5, -87), (63, -76)]
    shut(b, ring, 0, 30)
    dunes(b, ring[:-1], mid, s, MUD, WALL, TRIM, TEAL)
    finish(b, without=((-17.5, -21), (17.5, 21)))
    for n in ('wheelred', 'wheelblue'):
        noria(b, n)
    b.air = dict(style='Day', sun=[33, 128, 0], sunColour='FFEACC', sunPower=1.6, fog='D6C8B2', haze=0.0019, sky='5F93BE', above='A3B4C4', side='CDBDA6', under='7C6A56', reach=440, runs=0.35)
    b.water_look = dict(shallow='7C8660', deep='45553F', clarity=0.7, ripple=0.08, foam=0.0)


def noria(b, n):
    W = f'HUB_{n}_wheel__Wood_54402a'
    k, r = 12, 3.6
    at = lambda i, q: (q * math.cos(2 * math.pi * i / k), q * math.sin(2 * math.pi * i / k))
    for e in (-0.5, 0.5):
        for i in range(k):
            p, q, u, v = at(i, r), at(i + 1, r), at(i, r * 0.66), at(i + 1, r * 0.66)
            beam(b, W, (*p, e), (*q, e), 0.22)
            beam(b, W, (*u, e), (*v, e), 0.16)
            if i % 2 == 0:
                beam(b, W, (0, 0, e), (*p, e), 0.18)
    for i in range(k):
        p = at(i, r - 0.1)
        b.box(f'HUB_{n}_pots__Plaster_a8623c', p[0], p[1] - 0.3, 0, 0.5, 0.6, 1.1, bottom=True)


def portal(o, x, z, yaw, wide, high, deep, span, body, trim, team):
    """A tall front round the gate, a band of glazed tiles over its arch."""
    gatehouse(o, x, z, yaw, wide, high, deep, span, body, trim, 4.0, rise=4.0, team=team, leaves='Wood_6b4a2c')
    q = Place(o, x, 0, z, yaw)
    for f in (0, 180):
        g = Place(q, 0, 0, 0, f)
        tab(g, 'DECO_tiles__Roof_3a6e70', 0, high - 1.6, wide - 3.4, 0.8, 0.14, deep / 2, True, True)
        for e in (-1, 1):
            tab(g, f'DECO_trim__{trim}', e * (wide / 2 - 0.35), 0, 0.7, high, 0.22, deep / 2, False)
    for e in (-1, 1):
        dome(o, x + e * (wide / 2 - 1.3), high + 0.3, z, 1.3, 'Roof_3a6e70', 12, 1.15, 0.9, trim)


def mud_tower(o, x, z, r, high, body, trim, y=0.0, solid=True):
    """Square, leaning in, with timber ends sticking out as the builders left them."""
    o.box(f'{"SOLID" if solid else "DECO"}_tower__{body}', x, y - 3, z, r * 2.3, high + 3, r * 2.3, taper=0.16)
    o.box(f'DECO_curtaintop__{body}', x, y + high - 0.3, z, r * 2.15, 0.6, r * 2.15, bottom=True)
    for a in (0, 90, 180, 270):
        q = Place(o, x, y, z, a)
        crown(q, f'DECO_curtaintop__{body}', [(-r, 0), (r, 0)], high + 0.3, r * 0.9, (0.9, 0.9, 0.4), 0.7)
        for k in (-1, 0, 1):
            for u in (0.45, 0.72):
                q.box('DECO_timber__Wood_5f4428', k * r * 0.5, high * u, r * 1.05, 0.2, 0.2, 0.9, bottom=True)


def arcade(o, x0, x1, z, bays, high, body, trim, deep, roof):
    """Piers and pointed arches before a back wall."""
    w = (x1 - x0) / bays
    for k in range(bays + 1):
        o.box(f'SOLID_arcade__{body}', x0 + k * w, -0.2, z, 1.0, 4.0, 1.0)
        o.box(f'DECO_trim__{trim}', x0 + k * w, 2.9, z, 1.25, 0.3, 1.25, bottom=True)
    for k in range(bays):
        arch(o, f'DECO_arcade__{body}', x0 + k * w + 0.5, x0 + (k + 1) * w - 0.5, 3.2, 1.35, high, z - 0.45, z + 0.45, 8, f'DECO_trim__{trim}', 0.3)
    for k in range(bays + 1):
        o.box(f'DECO_arcade__{body}', x0 + k * w, 3.2, z, 1.0, high - 3.2, 0.9)
    o.box(f'DECO_trim__{trim}', (x0 + x1) / 2, high, z + deep / 2 - 0.4, x1 - x0 + 1, 0.3, deep + 1.0, bottom=True)


def hall(o, team, body, trim, tile, s):
    """The governor's house behind the yard."""
    o.box(f'SOLID_keep__{body}', 0, -3, 94, 54, 12.5, 16)
    o.box(f'SOLID_keep__{body}', 0, -3, 96, 20, 19, 13)
    f = Place(o, 0, 0, 86, 180)
    for k in range(-5, 6):
        if abs(k) > 1:
            opening(f, k * 4.4, 6.2, 1.3, 2.0, trim, 'Glow_ffc878' if k % 3 == 0 else INK, 'Wood_4a3420', 'Wood_2f6f74')
    for e in (-1, 1):
        banner(f, e * 4.6, 8.9, 0.15, 0, 1.9, 3.4, team)
        crown(o, f'DECO_curtaintop__{body}', [(-27, 94), (27, 94)], 9.5, e * 7.7)
        dome(o, e * 18, 9.5, 94, 4.2, tile, 18, 0.95, 1.4, trim)
        round_tower(o, e * 27, 88, 2.6, 15, body, trim, None, n=14)
        dome(o, e * 27, 15.2, 88, 2.1, tile, 14, 1.1, 1.0, trim)
    g = Place(o, 0, 0, 89.5, 180)
    for k in (-2, -1, 0, 1, 2):
        opening(g, k * 3.4, 11.3, 1.2, 2.4, trim, 'Glow_ffc878' if k else INK, 'Wood_4a3420')
    dome(o, 0, 16, 96, 6.2, tile, 22, 0.95, 2.2, trim)
    flag(o, -8.5, 16, 91, 7, team, 110, 3.6)


def fountain(o, x, z, body, r, y=0.0):
    """Eight sides and a basin, dry of everything but its own puddle."""
    o.lathe(f'SOLID_well__{body}', x, y, z, [(r * 1.2, -0.1), (r * 1.2, 0.2), (r, 0.25), (r, 0.8), (r * 1.08, 0.85), (r * 1.08, 1.0), (r * 0.86, 1.0), (r * 0.86, 0.6), (0.4, 0.6), (0.3, 1.5), (0.9, 1.75), (0.95, 1.9), (0, 1.8)], 8)


def shrine(o, x, z, y, body, tile):
    o.box(f'SOLID_house__{body}', x, y, z, 5.4, 3.8, 5.4, taper=0.03)
    for a in range(4):
        q = Place(o, x, y, z, a * 90)
        opening(Place(q, 0, 0, 2.66), 0, 0.0 if a == 3 else 1.3, 1.3, 2.4 if a == 3 else 1.3, 'Slab_d6c6a6', INK, None, None, a != 3)
        q.box(f'DECO_curtaintop__{body}', 2.3, 3.8, 2.3, 0.7, 0.9, 0.7, taper=0.2)
    dome(o, x, y + 3.8, z, 2.3, tile, 16, 1.0, 0.7, 'Slab_d6c6a6')


def dunes(b, line, mid, s, mud, wall, trim, tile):
    """Desert to the edge of the sky: the river's course, palms along it, houses outside the walls, flat-topped mountains, a fort on its rock."""
    far = lambda x, z: max(abs(x) - 62, abs(z) - 86, 0)
    course = lambda x: mid(x) if abs(x) < 62 else math.copysign(mid(62) + (abs(x) - 62) * 0.3 + 14 * math.sin((abs(x) - 62) / 50), x)
    def height(x, z):
        d = max(abs(x) - 64, abs(z) - 88, 0)
        y = -0.5 + 2.6 * (1 - abs(fbm(x + 0.5 * z, z, 46, 3)) * 2.4) * smooth(6, 60, d) + 9 * fbm(x, z, 130, 6) * smooth(40, 140, d) + 10 * smooth(120, 420, d)
        m = fbm(x, z, 150, 31) + 0.35 * smooth(170, 380, d)
        y += 46 * smooth(0.24, 0.3, m) * smooth(130, 190, d) + 24 * smooth(0.36, 0.41, m) * smooth(150, 230, d)
        fort = math.hypot(x + 128, z - 120)
        y = max(y, 24 * (1 - smooth(30, 46, fort + 6 * fbm(x, z, 12, 4)))) if fort < 60 else y
        r = abs(z - course(x))
        return y + (min(-6, y) - y) * (1 - smooth(9, 17, r)) if abs(x) > 61 and abs(x) < 260 else y
    def paint(x, z, y, up):
        if y < -2.5 or abs(z - course(x)) < 15 and abs(x) > 62:
            return 'Gravel_ab9a82'
        d = far(x, z)
        if d < 26 and fbm(x, z, 16, 4) > -0.1:
            return 'Earth_9c8068'
        if 8 < abs(z - course(x)) - 10 < 34 and abs(x) > 64 and fbm(x, z, 18, 8) > 0.02:
            return 'Turf_7f8a4a'
        return None
    ring_land(b, height, 'Sand_c8ab86', line, reach=620, near=9, steep='Strata_a87460', steep_at=0.8, paint=paint)
    rnd, homes = b.random, []
    for k in range(900):
        x, z = rnd.uniform(-175, 175), rnd.uniform(-190, 190)
        d = far(x, z)
        if d < 10 or d > 95 or abs(z - course(x)) < 24 and abs(x) > 50 or rnd.random() > 1 - d / 110 or any(math.dist((x, z), p) < 12.5 for p in homes) or math.hypot(x + 128, z - 120) < 50 or len(homes) > 62:
            continue
        homes.append((x, z))
        house(b, x, z, rnd.choice((0, 90)) + rnd.uniform(-9, 9), rnd.uniform(7, 11), rnd.uniform(7, 11), rnd.choice((3.6, 4, 6.6, 7)), dict(s, beams=None), height(x, z), False, (), 0, True)
        if len(homes) % 7 == 0:
            dome(b, x, height(x, z) + 6, z, 3, 'Plaster_e6d3ae_runs', 12, 0.9, 1, ball=False)
    o = Place(b, -128, 23.5, 120, 25)
    for p in ([(-20, -16), (20, -16)], [(20, -16), (20, 16)], [(20, 16), (-20, 16)], [(-20, 16), (-20, -16)]):
        sweep(o, f'DECO_fort__{wall}', p, [(-1.2, -6), (-0.9, 8), (0.9, 8), (1.2, -6)])
        crown(o, f'DECO_curtaintop__{wall}', p, 8, 0)
        mud_tower(o, *p[0], 4, 13, wall, trim, 0, False)
    o.box(f'DECO_fort__{wall}', 2, -2, 2, 20, 16, 14)
    dome(o, 2, 14, 2, 5.5, tile, 18, 0.95, 2, trim)
    b.scatter(['Art/Flora/Plants/ShorePalm', 'Art/Flora/Plants/ShorePalmTall', 'Art/Flora/Plants/ShorePalmShort'], 74, lambda x, z: far(x, z) > 6 and (11 < abs(z - course(x)) < 46 if abs(x) > 64 else rnd.random() < 0.06),
              height, 6, (0.8, 1.25), 210, clear=[(*p, 8) for p in homes])
    b.scatter(['Art/Flora/Plants/DryScrub', 'Art/Flora/Plants/DryBush'], 40, lambda x, z: far(x, z) > 12, height, 9, (1.2, 2.2), 190, clear=[(*p, 8) for p in homes])


# --- the monastery ------------------------------------------------------------------------------------------------------------------

def monastery(b):
    """A monastery on a mountain's shoulder in snow: the church and its two cloister walks in the middle, a yard a storey lower on one side of each
    half, a storey higher on the other, and a mill whose runner stones go round all day."""
    SNOW, PAVE, ICE = ('Snow', 'Snow_ccd6de'), ('Stone', 'Paver_84878a'), ('Snow', 'Snow_dde4ea')
    GRIT = ('Gravel', 'Gravel_7c7b78')
    WALL, TRIM = 'Ashlar_8c8a86_runs', 'Slab_a8a7a2'
    SLATE, RED_ = 'Roof_5a5f68_cape4eaf0', 'Roof_7c463a_cape4eaf0'
    low, up = -2.8, 3.0
    L = Layout()
    outline = [(62, -72), (62, 72), (50, 86), (-50, 86), (-62, 72), (-62, -72), (-50, -86), (50, -86)]
    yard = rect(-61, 20, -42, 58)
    L.floors.append(dict(poly=outline, y=0, m=SNOW, holes=[dict(poly=yard), dict(poly=[(-x, -z) for x, z in yard])]))
    L.floor(SNOW, low, poly=yard)
    L.floor(GRIT, low, poly=blob(-51, 38, 6, 13, 2))
    L.floor(PAVE, twin=False, poly=[(-36, -23), (36, -23), (38, 0), (36, 23), (-36, 23), (-38, 0)])
    L.floor(PAVE, poly=[(-6.5, 23), (6.5, 23), (7, 32), (6.5, 44), (-6.5, 44), (-7, 32)])
    L.floor(PAVE, poly=[(-26, 24), (-16, 25), (-15, 46), (-22, 62), (-24.5, 79), (-39, 79), (-39, 69), (-25, 64), (-24, 36), (-27, 34)])
    L.floor(PAVE, poly=[(8, 25), (28, 25), (27, 45), (26, 62), (39, 70), (39, 79), (24, 79), (24, 64), (19, 46), (8, 44)])
    for x, z, rx, rz, k in ((-36, 12, 6, 5, 1), (12, 51, 5, 5, 2), (-12, 53, 4, 7, 3), (40, 60, 4, 9, 4), (-40, 66, 4, 6, 5), (30, 16, 4, 3, 7)):
        L.floor(ICE, poly=blob(x, z, rx, rz, k))
    L.floor(PAVE, up, poly=rect(-24, 60, 24, 86))
    L.floor(ICE, up, poly=rect(42, 10, 61, 50))
    L.floor(PAVE, up, poly=blob(50, 30, 5, 17, 3))
    L.ramp(PAVE, (0, 44), (0, 60), 12, 0, up)
    for e in (-1, 1):
        L.ramp(PAVE, (e * 39, 74), (e * 24, 74), 9, 0, up)
    L.ramp(PAVE, (50, 66), (50, 50), 9, 0, up)
    L.ramp(PAVE, (50, -6), (50, 10), 9, 0, up)
    L.ramp(GRIT, (-27, 28), (-42, 28), 9.5, 0, low)
    L.ramp(GRIT, (-51, 73), (-51, 58), 9, 0, low)
    L.put(b, band=0.5, edge=TRIM, step=TRIM, skirt=WALL, below=-5)
    s = dict(wall=['Plaster_c9c2b4_runs', 'Plaster_b9b3a8_runs'], trim=TRIM, foot=WALL, roof=[SLATE], shape='gable', shutter='Wood_5a4030', bars='Wood_38291e', glow='Glow_ffc070', stack='Ashlar_8c8a86_runs', pitch=0.62, pane=0.8, tall=1.3)
    stone_ = dict(s, wall=[WALL], plinth=1.2)

    def half(o, team):
        cloister(o, WALL, TRIM, SLATE)
        for x, z, yaw, w, d, h, q in ((-31, 50, 90, 20, 8, 6.8, s), (31.5, 35, 270, 19, 8, 6.8, s), (32, 60.5, 270, 11, 8, 6.8, stone_), (-38.5, 66.6 - 1, 90, 5, 4.6, 3.6, stone_), (57, 43.4, 270, 9, 7, 3.9, s)):
            house(o, x, z, yaw, w, d, h, q, up if x == 57 else 0, lit=0.5)
        # the abbot's range behind the king
        o.box(f'SOLID_keep__{WALL}', 0, -4, 93, 48, 15, 14)
        roof_run(o, f'DECO_roofs__{SLATE}', f'DECO_keep__{WALL}', 0, 11, 93, 49, 7.5, 14)
        f = Place(o, 0, up, 86, 180)
        for k in range(-5, 6):
            for u in (0.9, 4.6):
                if k or u > 2:
                    opening(f, k * 4.2, u, 1.0, 2.0, TRIM, 'Glow_ffc070' if (k * 3 + int(u)) % 4 == 0 else INK, 'Wood_38291e')
        opening(f, 0, 0, 3.2, 3.6, TRIM, 'Void_1b140e', None, None, False)
        for e in (-1, 1):
            f.box('DECO_doors__Wood_5a4030', e * 0.8, 0, 0.1, 1.5, 3.5, 0.16)
            banner(f, e * 2.8 * 1.2, 7.4, 0.3, 0, 1.5, 4.4, team)
            torch(f, e * 2.3, 2.9, 0.1, 0)
            round_tower(o, e * 26, 88, 4.0, 15, WALL, TRIM, SLATE)
        for p in ([(-23.4, 60.6), (-7, 60.6)], [(7, 60.6), (23.4, 60.6)], [(-23.4, 60.6), (-23.4, 69)], [(23.4, 69), (23.4, 60.6)]):
            wallet(o, p, WALL, TRIM, up)
        wallet(o, [(42.5, 48), (42.5, 32)], WALL, TRIM, up)
        wallet(o, [(42.5, 24), (42.5, 12)], WALL, TRIM, up)
        wallet(o, [(-41.4, 56), (-41.4, 35)], WALL, TRIM, 0)
        mill(o, 17.5, 34.5, team)
        belfry(o, 50.5, 26.5, up, WALL, TRIM, SLATE)
        for x, z, y, lit in ((-7.6, 58.6, 0, True), (7.6, 58.6, 0, False), (-8.2, 25, 0, False), (8.2, 25, 0, False), (-43.6, 21.8, low, True), (44, 51.6 - 3, up, False)):
            brazier(o, x, z, y, 'Slab_a8a7a2', light=lit)
        for x, z, yaw, y in ((-37, 38, 90, 0), (25, 52, 20, 0), (-57, 27, 0, low), (55, 17, 80, up)):
            log_pile(o, x, z, yaw, 'Bark_5a4c40', 3.6, y)
        for x, z, yaw, y in ((-13, 39, 15, 0), (-46, 47, 200, low)):
            cart(o, x, z, yaw, 'Snow_dde4ea' if y == 0 else 'Straw_b89a55', y)
        for x, z, n, y in ((-25.6, 41, 3, 0), (26.2, 24.4, 3, 0), (20.6, 82.6, 5, up), (-44, 55.6, 4, low), (58.6, 36.6, 4, up), (-20, 64.5, 3, up)):
            crates(o, x, z, x * 3, n, y, 'Wood_6f5540')
        for x, z, y in ((26.2, 46.4, 0), (26.3, 47.5, 0), (-20.5, 83, up), (-19.4, 83.3, up), (-59, 50, low), (-58.6, 51.2, low)):
            barrel(o, x, z, y)
        for x, z, r, y in ((-36.4, 60, 1.9, 0), (38.6, 52.5, 1.6, 0), (-58.8, 56, 2.0, low), (58.5, 47.6 - 36, 1.7, up), (-10, 57.4 - 1.3, 1.4, 0), (-20.6, 45.4, 1.5, 0), (36.8, 25, 1.4, 0), (14, 57.2, 1.8, 0)):
            drift_(o, x, z, r, y)
        for x, z, sc, y in ((-56.6, 33.5, 1.0, low), (-57.4, 43, 1.25, low), (-36.5, 31.5 - 15, 1.1, 0), (56, 79 - 4, 1.2, 0), (-44.6, 80, 1.3, 0), (43.6, 81, 1.1, 0), (37, 8.6, 0.9, 0)):
            o.prop('ParkGen/Kit/Plants/Snowed_Pine%d' % (int(abs(x)) % 3), x, y - 0.1, z, x * 9 % 360, sc * 7)
            o.box('COL_trees__none', x, y, z, 0.9, 5, 0.9)
        starts(o, team, (0, 74, 180), [(-10.5, 47.6, 180), (10.5, 46.6, 180), (-3.4, 36, 180), (3.4, 36, 180), (-16, 60 + 5, 180), (16, 65, 180), (-20, 32, 180), (38.6, 44, 180)])
        ruts(b, o, (-36, 28), (-20, 47), (-22, 30), 'Gravel_8d8f92')
        ruts(b, o, (40, 20), (38.6, 62), (38, 40), 'Gravel_a3adb5')
    both(b, half)
    church(b, WALL, TRIM, SLATE)
    ring = [(63, -72), (63, 72), (50.5, 87), (-50.5, 87), (-63, 72), (-63, -72), (-50.5, -87), (50.5, -87), (63, -72)]
    shut(b, ring, -4, 36)
    # towards the valley a low wall, towards the mountain a high one
    for p in ([(-62.4, 72), (-62.4, 62)], [(-62.4, 20), (-62.4, -72)], [(-50, 86.6), (-62.4, 72)], [(-62.4, -72), (-50, -86.6)], [(-29.5, 86.6), (-50, 86.6)], [(-50, -86.6), (-29.5, -86.6)]):
        wallet(b, p, WALL, TRIM, 0, 1.1)
    wallet(b, [(-61.6, 60), (-61.6, 20)], WALL, TRIM, low, 1.2)
    for p in ([(29.5, -86.9), (50.5, -87.3)], [(50.5, -87.3), (63.4, -72.5)], [(63.4, -72.5), (63.4, 72.5)], [(63.4, 72.5), (50.5, 87.3)], [(50.5, 87.3), (29.5, 86.9)]):
        sweep(b, f'SOLID_curtain__{WALL}', p, [(1.0, -5), (0.6, 8.6), (-1.0, 8.6), (-1.0, -5)], 16, -0.02)
        sweep(b, 'DECO_snowcap__Snow_dde4ea', p, [(0.95, 8.5), (0.6, 8.95), (-1.1, 8.95), (-1.3, 8.5)], 200)
        for x, z, yaw, w in bars(walk(p, 9.5)):
            b.box(f'SOLID_curtain__{WALL}', x, -5, z, 1.5, 12.2, 2.6, yaw, taper=0.12)
    alps(b, ring[:-1], s, WALL, TRIM, SLATE)
    finish(b, without=((52.5, -21), (59.5, -21)))
    for t in ('red', 'blue'):
        runners(b, 'mill' + t)
    b.air = dict(style='Day', sun=[21, 118, 0], sunColour='FFD9AE', sunPower=1.35, fog='B9C6D4', haze=0.0017, sky='3F73B0', above='7E9CC4', side='A9B7C8', under='6C7887', reach=460, runs=0.45)


def wallet(o, path, body, trim, y=0.0, high=1.0):
    """A breast wall with a coping of snow."""
    sweep(o, f'SOLID_parapet__{body}', path, [(-0.34, -0.1), (-0.3, high), (0.3, high), (0.34, -0.1)], y=y)
    sweep(o, f'DECO_trim__{trim}', path, [(-0.45, high), (-0.45, high + 0.18), (0.45, high + 0.18), (0.45, high)], y=y)
    sweep(o, 'DECO_snowcap__Snow_dde4ea', path, [(-0.42, high + 0.18), (-0.2, high + 0.34), (0.22, high + 0.34), (0.42, high + 0.18)], y=y)


def roof_run(o, part, gable, x, y, z, w, h, d):
    """A long saddle roof along x, with its gable ends."""
    g = Place(o, x, y, z, 90)
    A, B = g.gable(part, 0, 0, 0, d, h, w, 0, 0.7)
    for tri in (A, B):
        g.solid(gable, [tri], (0, 0.5, 0))


def drift_(o, x, z, r, y=0.0):
    """Snow blown against something, soft enough to drive over its skirts."""
    n, rows = 12, []
    for s, u in ((1.5, -0.05), (1.1, 0.12), (0.7, 0.34), (0.3, 0.46), (0.02, 0.48)):
        rows.append([(x + r * s * (1 + 0.3 * fbm(math.cos(a) + x, math.sin(a) + z, 1, 3)) * math.cos(a), y + r * u * 0.9, z + r * s * 0.8 * (1 + 0.3 * fbm(math.cos(a) + z, math.sin(a), 1, 6)) * math.sin(a)) for a in [2 * math.pi * i / n for i in range(n)]])
    for lo, hi in zip(rows, rows[1:]):
        for i in range(n):
            o.solid('DECO_drift_smooth_heap__Snow_dde4ea', [[lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]]], (x, y - 3, z))


def cloister(o, body, trim, roof):
    """A covered walk along the church, open to the cars between its piers."""
    for z in (15.6, 21.4):
        for k in range(8):
            x = -28 + k * 8
            o.box(f'SOLID_arcade__{body}', x, -0.2, z, 1.3, 5.4, 1.1)
            o.box(f'DECO_trim__{trim}', x, 0, z, 1.6, 0.5, 1.4)
            o.box(f'DECO_trim__{trim}', x, 3.5, z, 1.6, 0.3, 1.4, bottom=True)
            if k < 7:
                arch(o, f'DECO_arcade__{body}', x + 0.65, x + 7.35, 3.8, 1.5 - 0.1, 5.7, z - 0.45, z + 0.45, 8, f'DECO_trim__{trim}', 0.3)
        o.box(f'DECO_trim__{trim}', 0, 5.65, z, 57.8, 0.25, 1.3, bottom=True)
    roof_run(o, f'DECO_roofs__{roof}', f'DECO_arcade__{body}', 0, 5.9, 18.5, 57, 2.4, 6.4)
    o.box('DECO_timber__Wood_4a382a', 0, 5.6, 18.5, 57, 0.2, 5.4, bottom=True)


def church(b, body, trim, roof):
    """The church, its long side across the way; domes over the crossing, a tower at each end."""
    b.box(f'SOLID_church__{body}', 0, -1, 0, 30, 10, 13)
    b.box(f'DECO_plinth__{body}', 0, -1, 0, 31, 2.1, 14)
    b.box(f'DECO_church__{body}', 0, 8.5, 0, 31, 5, 7)
    b.box(f'SOLID_church__{body}', 0, -1, 0, 10, 13.5, 16)
    roof_run(b, f'DECO_roofs__{roof}', f'DECO_church__{body}', 0, 13.5, 0, 31, 3.6, 7)
    for e in (-1, 1):
        # aisle roofs leaning on the nave, and the transept's gable
        f = [(-15.6, 8.8, e * 7.3), (15.6, 8.8, e * 7.3), (15.6, 11.4, e * 3.4), (-15.6, 11.4, e * 3.4)]
        b.solid(f'DECO_roofs__{roof}', [f, [(x, y - 0.3, z) for x, y, z in f]], (0, 9.7, e * 5.4))
        g = Place(b, 0, 12.5, e * 5, 0)
        A, B = g.gable(f'DECO_roofs__{roof}', 0, 0, 0, 10, 4.2, 6.4, 0, 0.6)
        for tri in (A, B):
            g.solid(f'DECO_church__{body}', [tri], (0, 0.5, 0))
        q = Place(b, 0, 0, 0, 0 if e > 0 else 180)
        for x in (-12.2, -8.0, 8.0, 12.2):
            opening(Place(q, 0, 0, 6.5), x, 2.6, 1.1, 3.6, trim, 'Glow_ffc070' if x in (-8.0, 12.2) else INK, 'Wood_38291e')
        for x in (-13, -9.4, -5.8, 5.8, 9.4, 13):
            opening(Place(q, 0, 0, 3.5), x, 11.5 - 0.1, 0.9, 1.5, None, INK)
        for x in (-14.9, -10.1, -6.0, 6.0, 10.1, 14.9):
            q.box(f'SOLID_church__{body}', x, -0.5, 7.0, 1.1, 7.4, 1.6, taper=0.15)
        g = Place(q, 0, 0, 8.0)
        arched(g, 0, 0, 3.2, 4.6, trim, 'Void_1b140e')
        for x in (-0.82, 0.82):
            g.box('DECO_doors__Wood_5a4030', x, 0, 0.05, 1.5, 4.0, 0.12)
        g.solid('DECO_slits__Glow_ffb858', [[(1.5 * math.cos(a), 8.6 + 1.5 * math.sin(a), 0.05) for a in [math.pi * i / 8 for i in range(16)]]], (0, 8.6, -5))
        for i in range(8):
            a = math.pi * i / 4
            beam(g, f'DECO_trim__{trim}', (1.65 * math.cos(a), 8.6 + 1.65 * math.sin(a), 0.1), (1.65 * math.cos(a + math.pi / 4), 8.6 + 1.65 * math.sin(a + math.pi / 4), 0.1), 0.3)
            if i < 4:
                beam(g, f'DECO_trim__{trim}', (1.6 * math.cos(a), 8.6 + 1.6 * math.sin(a), 0.1), (-1.6 * math.cos(a), 8.6 - 1.6 * math.sin(a), 0.1), 0.14)
        for x in (-2.6, 2.6):
            torch(g, x, 3.2, 0.05, 0)
        # the towers
        t = Place(b, e * 18.6, 0, 0)
        t.box(f'SOLID_church__{body}', 0, -1, 0, 7.4, 21, 7.4, taper=0.03)
        for a in range(4):
            f = Place(t, 0, 0, 0, a * 90)
            for x in (-1.3, 1.3):
                arched(Place(f, 0, 0, 3.58), x, 14.4, 1.5, 3.4, trim, INK)
            arched(Place(f, 0, 0, 3.66), 0, 7.5, 1.0, 2.4, trim, INK)
            tab(f, f'DECO_trim__{trim}', 0, 12.8, 7.6, 0.4, 0.25, 3.6, True, True)
            tab(f, f'DECO_trim__{trim}', 0, 19.3, 7.6, 0.5, 0.35, 3.55, True, True)
        hip(t, f'DECO_roofs__{roof}', 0, 20, 0, 7.2, 10.5, 7.2, 0, 0.5)
        t.ball('DECO_finial__Brushed_b08a3c', 0, 30.7, 0, 0.45, 8)
        b.lamp(0, 4.6, e * 10.5, (1, 0.66, 0.34), 26, 17)
    b.lathe(f'DECO_church__{body}', 0, 15, 0, [(4.6, 0), (4.6, 5.2), (5.0, 5.4), (5.0, 5.9)], 16)
    for k in range(8):
        arched(Place(b, 0, 15, 0, k * 45 + 22.5), 0, 1.6, 1.0, 2.8, None, 'Glow_ffc070' if k % 3 == 0 else INK, 4.56)
    b.lathe(f'DECO_roofs__{roof}', 0, 20.8, 0, [(5.4, 0), (5.3, 0.3), (4.4, 2.6), (2.6, 4.6), (0.9, 5.7), (0.9, 7.4), (1.1, 7.5), (0.1, 9.6)], 16)
    b.ball('DECO_finial__Brushed_b08a3c', 0, 30.8, 0, 0.5, 8)


def arched(q, x, y, wide, high, trim, fill, z=0.0):
    """A round-headed window or door."""
    r, n = wide / 2, 8
    head = [(x + r * math.cos(math.pi * i / n), y + high - r + r * math.sin(math.pi * i / n)) for i in range(n + 1)]
    q.solid(f'DECO_slits__{fill}', [[(a, u, z + 0.04) for a, u in [(x - r, y), (x + r, y)] + head]], (x, y, z - 5))
    if trim:
        for (a, u), (c, v) in zip(head, head[1:]):
            beam(q, f'DECO_trim__{trim}', (x + (a - x) * 1.14, u, z + 0.05), (x + (c - x) * 1.14, v, z + 0.05), 0.24)
        for e in (-1, 1):
            tab(q, f'DECO_trim__{trim}', x + e * (r + 0.1), y, 0.24, high - r, 0.15, z, False)


def mill(o, x, z, team):
    """The bark mill: a kerbed post, and round it the track the runner stones have worn."""
    o.cylinder('SOLID_mill__Slab_a8a7a2', x, -0.1, z, 2.3, 0.75, 16, 2.15)
    o.cylinder('SOLID_mill__Wood_4a382a', x, 0.6, z, 0.55, 3.2, 10)
    o.cylinder('DECO_mill__Metal_2f3133', x, 3.3, z, 0.62, 0.25, 10)
    n = 28
    for i in range(n):
        a, c = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        o.solid('DECO_lines__Slab_6f7072', [[(x + r * math.cos(t), 0.03, z + r * math.sin(t)) for r, t in ((3.6, a), (5.9, a), (5.9, c), (3.6, c))]], (x, -40, z))
    while isinstance(o, Place):
        top, o = o, o.b
    p = top.p((x, 0, z))
    o.hub('mill' + ('red', 'blue')[team], p[0], 0, p[2], 0 if team else 180, (0, 1, 0), 24, True)


def runners(b, n):
    for e in (-1, 1):
        k, r, a, c = 18, 1.5, 4.1, 5.0
        ring = lambda d, s: [(e * d, 1.55 + s * math.cos(2 * math.pi * i / k), s * math.sin(2 * math.pi * i / k)) for i in range(k)]
        A, B = ring(a, r), ring(c, r)
        b.solid(f'HUB_{n}_solid{"ab"[e > 0]}__Slab_8f8f8c', [A, B] + [[A[i], A[(i + 1) % k], B[(i + 1) % k], B[i]] for i in range(k)], (e * (a + c) / 2, 1.55, 0))
        for d in (a - 0.02, c + 0.02):
            b.solid(f'HUB_{n}_hub__Metal_2f3133', [ring(d, 0.42)], (e * (a + c) / 2, 1.55, 0))
    b.box(f'HUB_{n}_beam__Wood_54402a', 0, 1.38, 0, 11.6, 0.36, 0.36, bottom=True)
    for q in (-1, 1):
        beam(b, f'HUB_{n}_beam__Wood_54402a', (q * 3.6, 1.6, 0), (q * 0.5, 2.9, 0), 0.24)


def belfry(o, x, z, y, body, trim, roof):
    """A bell in its own arch on the upper yard."""
    q = Place(o, x, y, z, 0)
    for e in (-1, 1):
        q.box(f'SOLID_belfry__{body}', e * 2.1, -0.2, 0, 1.3, 5.4, 1.6, taper=0.04)
    arch(q, f'DECO_belfry__{body}', -1.5, 1.5, 4.0, 1.4, 6.4, -0.7, 0.7, 8, f'DECO_trim__{trim}', 0.3)
    for e in (-1, 1):
        q.box(f'DECO_belfry__{body}', e * 2.1, 4.9, 0, 1.25, 1.5, 1.4)
    roof_run(q, f'DECO_roofs__{roof}', f'DECO_belfry__{body}', 0, 6.4, 0, 5.6, 1.3, 1.9)
    q.lathe('DECO_finial__Brushed_8a6c34', 0, 2.7, 0, [(0.85, 0), (0.72, 0.25), (0.55, 0.8), (0.45, 1.3), (0.2, 1.6), (0, 1.65)], 14)
    q.lathe(f'DECO_slits__{INK}', 0, 2.72, 0, [(0, 0.1), (0.8, 0.02)], 14)


def alps(b, line, s, body, trim, roof):
    """The mountain it stands on: up on one side, down to a valley on the other, peaks beyond."""
    def height(x, z):
        d = max(abs(x) - 64, abs(z) - 88, 0)
        side = smooth(-80, 80, x)
        n = fbm(x, z, 62, 3)
        down = -3.5 - 88 * smooth(0, 150, d) * (0.9 + 0.5 * n)
        upw = 1.5 + 1.15 * max(0, d - 4) * (0.75 + 0.9 * n) * smooth(0, 60, d + 20)
        y = down + (min(upw, 150 + 50 * n) - down) * side
        far = smooth(230, 470, math.hypot(x, z))
        ridge = 1 - abs(fbm(x, z, 150, 11)) * 2.6
        return y * (1 - far * 0.55) + far * (34 + 150 * ridge * (0.6 + 0.6 * fbm(x, z, 210, 5))) + 5 * fbm(x, z, 17, 9) * smooth(6, 40, d)
    ring_land(b, height, 'Snow_d3dce4', line, reach=640, near=8.5, steep='Cliff_6d727b_cape4eaf0', steep_at=0.8,
              paint=lambda x, z, y, up: 'Turf_59664a' if y < -60 and up > 0.9 and math.hypot(x, z) < 330 and fbm(x, z, 40, 6) > -0.05 else None)
    # cells on the slope above, a chapel over the drop
    for x, z, yaw, w, d, h in ((84, 30, 265, 12, 8, 6.6), (88, 8, 280, 9, 8, 6.6), (82, -26, 270, 14, 8, 6.6), (92, 58, 250, 9, 8, 3.6), (90, -58, 290, 10, 8, 6.6), (24, 112, 180, 14, 9, 6.6), (-20, -112, 0, 12, 9, 6.6)):
        y = min(height(x + e, z + f) for e in (-4, 4) for f in (-4, 4)) + 2
        b.box(f'DECO_keep__{body}', x, y - 9, z, w + 3, 9, d + 3, yaw, taper=-0.06)
        house(b, x, z, yaw, w, d, h, s, y, False, lit=0.6)
    b.scatter(['ParkGen/Kit/Plants/Snowed_Pine0', 'ParkGen/Kit/Plants/Snowed_Pine1', 'ParkGen/Kit/Plants/Snowed_Spruce0'], 150,
              lambda x, z: max(abs(x) - 64, abs(z) - 88) > 5 and abs(height(x + 2, z) - height(x, z)) + abs(height(x, z + 2) - height(x, z)) < 3.6 and fbm(x, z, 50, 15) > -0.12, height, 6, (6.5, 13.0), 250,
              clear=[(84, 30, 13), (88, 8, 12), (82, -26, 13), (92, 58, 12), (90, -58, 12), (24, 112, 14), (-20, -112, 14)])


# --- the harbour --------------------------------------------------------------------------------------------------------------------

def harbour(b):
    """A Roman port the sea is taking back, at low tide: round the old basin by the quays, over the causeway past the stump of the lighthouse, or down
    the slipways and across the sand among the wrecks."""
    PAVE, SAND_, TURF_ = ('Stone', 'Paver_a89f8c'), ('Sand', 'Sand_a8946c'), ('Grass', 'Turf_7c8450')
    EARTH, FLAG = ('Dirt', 'Earth_94805f'), ('Stone', 'Slab_cfc5ae')
    MOS = ('Stone', 'Paver_b4836a')
    WALL, BRICK, TRIM, MARBLE = 'Ashlar_b9ab8c_runs', 'Mixtum_b98f6c_runs', 'Slab_d8cfba', 'Plaster_ded6c4_runs'
    WET = 'Ashlar_7f785f_damp'
    bed, up, high = -3.3, 2.8, 1.8
    basin = [(-42, -14), (-34, -22), (34, -22), (42, -14), (42, 14), (34, 22), (-34, 22), (-42, 14)]
    L = Layout()
    outline = [(62, -74), (62, 74), (50, 86), (-50, 86), (-62, 74), (-62, -74), (-50, -86), (50, -86)]
    L.floor(SAND_, bed, twin=False, poly=[(x * 1.06, z * 1.1) for x, z in basin])
    for x, z, rx, rz, k in ((-24, 8, 8, 6, 1), (30, 9, 7, 5, 2)):
        L.floor(('Gravel', 'Gravel_857a5e'), bed, poly=blob(x, z, rx, rz, k))
    L.floors.append(dict(poly=outline, y=0, m=PAVE, holes=[dict(poly=basin)]))
    for x, z, rx, rz, k in ((-51, 52, 8, 5, 1), (34, 30, 5, 4, 2), (-37, 74, 7, 7, 3), (40, 80, 7, 4, 4), (-16, 50, 3, 7, 5), (56, 12, 4, 9, 6)):
        L.floor(TURF_, poly=blob(x, z, rx, rz, k))
    for x, z, rx, rz, k in ((-46, 30, 7, 5, 7), (17, 52, 5, 6, 8), (52, -20, 5, 9, 9), (-28, 45, 6, 3, 10)):
        L.floor(EARTH, poly=blob(x, z, rx, rz, k))
    L.floor(FLAG, poly=[(-7, 22.01), (7, 22.01), (7, 50), (-7, 50)])
    L.floor(FLAG, high, poly=rect(-24, 62, 24, 86))
    L.floor(MOS, high, poly=rect(-9, 66, 9, 82))
    L.floor(FLAG, up, poly=rect(43, 34, 61, 64))
    L.floor(PAVE, 0.02, twin=False, circle=[0, 0, 12.5])
    L.floor(PAVE, 0.02, thin=0.6, poly=[(-5.5, 9), (5.5, 9), (5.5, 22), (-5.5, 22)])
    L.ramp(SAND_, (-26, 40), (-26, 22), 10, 0, bed)
    L.ramp(SAND_, (21, 40), (21, 22), 10, 0, bed)
    L.ramp(FLAG, (0, 50), (0, 62), 14, 0, high)
    for e in (-1, 1):
        L.ramp(PAVE, (e * 35, 74), (e * 24, 74), 9, 0, high)
    L.ramp(PAVE, (52, 19), (52, 34), 9, 0, up)
    L.ramp(PAVE, (52, 79), (52, 64), 9, 0, up)
    L.put(b, band=0.7, edge=TRIM, step=TRIM, skirt=WALL, below=-7)
    SEA = bed + 0.16
    sea(b, SEA, 1500, 9)
    s = dict(wall=['Plaster_d8b48a_runs', 'Plaster_c98f68_runs', 'Plaster_dccdb0_runs'], trim=TRIM, foot=BRICK, roof=['Roof_98583e', 'Roof_9c5236'], shape='hip', shutter='Wood_6b4a34', bars='Wood_4a3626', pitch=0.24, plinth=1.1)
    old = dict(s, wall=[BRICK], shutter=None)

    def half(o, team):
        temple(o, high, MARBLE, TRIM, team)
        # the colonnaded street
        for k in range(5):
            z = 26.6 + k * 5.6
            for e in (-1, 1):
                broken = (k * 2 + (e > 0)) % 5 == 1
                column(o, e * 9.6, z, 3.4 if broken else 7.0, 0.52, MARBLE, TRIM, broken=broken)
            if k in (0, 2, 3):
                o.box(f'DECO_columns__{TRIM}', -9.6, 7.0, z + 2.8, 1.1, 0.95, 6.6, bottom=True)
            if k in (1, 3):
                o.box(f'DECO_columns__{TRIM}', 9.6, 7.0, z + 2.8, 1.1, 0.95, 6.6, bottom=True)
        fallen(o, 13.2, 45.2, 24, 5.6, MARBLE)
        fallen(o, -13.6, 30 + 3, 168, 4.4, MARBLE)
        fallen(o, -12, 7.4, 62, 5.6, MARBLE, bed)
        fallen(o, 34, 2, 118, 5.0, MARBLE, bed)
        rotunda(o, -50.4, 41.5, 7.4, BRICK, TRIM)
        for x, z, yaw, w, d, h, q in ((-34.6, 59, 90, 12, 9, 6.8, s), (-51, 65.5, 180, 13, 9, 6.8, s), (34, 44, 270, 13, 8, 6.8, s), (32.6, 60.2, 270, 9, 9, 3.9, old)):
            house(o, x, z, yaw, w, d, h, q, lit=0.0)
        ruin(o, -40, 25.6 + 4, 0, 10, 6, BRICK, TRIM)
        # the stoa on the upper quay
        for k in range(6):
            column(o, 59.2, 36.5 + k * 5, 5.0, 0.42, MARBLE, TRIM, up)
        o.box(f'DECO_columns__{TRIM}', 59.2, up + 5, 49, 1.0, 0.7, 26.2, bottom=True)
        for p in ([(43.6, 36), (43.6, 46)], [(43.6, 53), (43.6, 62)]):
            balustrade(o, p, TRIM, up)
        for p in ([(-23.4, 62.5), (-8, 62.5)], [(8, 62.5), (23.4, 62.5)]):
            balustrade(o, p, TRIM, high)
        for p in ([(-5.1, 12), (-5.1, 21.6)], [(5.1, 21.6), (5.1, 12)]):
            balustrade(o, p, TRIM, 0)
        for e in (-1, 1):
            arch(Place(o, e * 5.55, 0, 17, 90), f'DECO_bridge__{WALL}', -4.2, 4.2, -2.9, 2.1, 0, -0.25, 0.25, 10, f'DECO_trim__{TRIM}', 0.4)
            o.box(f'SOLID_bridge__{WET}', e * 4.9, bed - 0.5, 12, 1.4, 3.3, 1.6)
        o.box(f'SOLID_bridge__{WALL}', 0, bed - 3, 22.4, 11.4, 5.7, 0.8)
        wreck(o, -20.5, -6, 62, bed)
        for x, z, r in ((11.6, 19, 1.9), (-38, 2, 1.7), (37.6, -5, 1.6)):
            rubble(o, x, z, r, 8, 'Slab_a89f86', bed, x, 1.25)
        for x, z, y in ((15, 25.6, 0), (15.9, 26.2, 0), (15.1, 26.9, 0), (-33.4, 24.8, 0), (-32.6, 25.6, 0), (45.4, 62, up), (46.4, 62.3, up), (-21.5, 64.6, high), (-20.6, 64.3, high), (28.4, 53, 0), (28.3, 54.2, 0), (-44.6, 72.6, 0)):
            jar(o, x, z, y, 1.25, 'Plaster_b5683f')
        for x, z, n, y in ((27.8, 25.2, 4, 0), (-28.4, 51, 4, 0), (47.4, 40.5, 4, up), (20.8, 81.6, 4, high), (-57.6, 24, 5, 0)):
            crates(o, x, z, x * 3, n, y, 'Wood_8a6a45')
        cart(o, -18.4, 57.6, 60, 'Fabric_b5a07a')
        statue(o, -16, 72.4, high, TRIM, MARBLE)
        statue(o, 16, 72.4, high, TRIM, MARBLE)
        for x, z, y, lit in ((-9, 59.6, 0, True), (9, 59.6, 0, True), (-11.6, 24, 0, False), (11.6, 24, 0, False)):
            brazier(o, x, z, y, TRIM, light=lit)
        for x, z, t, sc in ((-58, 56, 0, 1.0), (-38, 78, 1, 1.0), (40, 82, 0, 0.9), (57.6, 13, 1, 1.0), (37.6, 29.6, 0, 0.8), (-56.5, 76, 1, 1.1)):
            o.prop('Art/Flora/StreetTree_' + ('Umbrella' if t else 'Tall'), x, 0, z, x * 11 % 360, sc)
            o.box('COL_trees__none', x, 0, z, 0.9, 5, 0.9)
        for p in ([(61.3, 74), (61.3, 66)], [(61.3, 17), (61.3, -74)], [(61.3, 74), (49.7, 85.4)], [(49.7, 85.4), (26, 85.4)], [(-26, 85.4), (-49.7, 85.4)]):
            balustrade(o, p, TRIM, 0, 1.0)
        balustrade(o, [(60.5, 64), (60.5, 34)], TRIM, up)
        treadwheel(o, -46, 12, 90)
        starts(o, team, (0, 73, 180), [(-3.6, 44, 180), (3.6, 44, 180), (-3.6, 32, 180), (3.6, 32, 180), (-11.6, 68, 180), (11.6, 68, 180), (-16.6, 45.6 - 1, 180), (27.5, 46.6, 180)])
    both(b, half)
    b.lathe(f'SOLID_sides__{WET}', 0, 0, 0, [(13.6, bed - 1), (13.0, bed + 0.9), (12.5, bed + 1.2)], 40)
    pharos(b, WALL, TRIM, BRICK)
    ring = [(63, -74), (63, 74), (50.4, 87), (-50.4, 87), (-63, 74), (-63, -74), (-50.4, -87), (50.4, -87), (63, -74)]
    shut(b, ring, -4, 36)
    coast(b, ring[:-1], s, old, SEA, WALL, BRICK, TRIM, MARBLE)
    finish(b, without=((-10.5, -7), (-10.5, 21)))
    b.air = dict(style='Day', sun=[27, 222, 0], sunColour='FFE3BE', sunPower=1.6, fog='BCCBD2', haze=0.0016, sky='3E7FB4', above='8FB0C8', side='C9C2B0', under='6E6A58', reach=480, runs=0.5)
    b.water_look = dict(shallow='4F9189', deep='174B5A', clarity=1.3, ripple=0.3, foam=0.3, wave=0.0)


def balustrade(o, path, body, y=0.0, high=0.95):
    sweep(o, f'SOLID_parapet__{body}', path, [(-0.3, -0.05), (-0.3, 0.2), (0.3, 0.2), (0.3, -0.05)], y=y)
    sweep(o, f'SOLID_parapet__{body}', path, [(-0.32, high - 0.2), (-0.32, high), (0.32, high), (0.32, high - 0.2)], y=y)
    for k, p in enumerate(walk(path, 0.95)):
        if k % 5 == 0:
            o.box(f'SOLID_parapet__{body}', p[0], y, p[1], 0.7, high + 0.15, 0.7)
        else:
            o.lathe(f'DECO_parapet__{body}', p[0], y + 0.2, p[1], [(0.1, 0), (0.19, 0.2), (0.09, high - 0.4)], 6)
    for x, z, yaw, w in bars(path):
        o.box('COL_parapet__none', x, y, z, w, high, 0.4, yaw)


def fallen(o, x, z, yaw, long, body, y=0.0, r=0.55):
    """A column on its side, in drums."""
    from SumoPlaces import tube
    q, at, k = Place(o, x, y, z, yaw), -long / 2, 0
    while at < long / 2:
        d = 1.25 + 0.3 * (k % 2)
        g = Place(q, 0.14 * ((k * 3) % 3 - 1), 0, at + d / 2, ((k * 5) % 7 - 3) * 2.4)
        tube(g, f'SOLID_columns__{body}', 0, r * 0.94, r, [(-d / 2 + 0.03, 0.94), (-d / 2 + 0.1, 1), (d / 2 - 0.1, 1), (d / 2 - 0.03, 0.94)], 12)
        at, k = at + d + 0.12, k + 1


def temple(o, y, body, trim, team):
    """The king's: six columns and their pediment before the cella, a corner of it gone."""
    w, z = 21.0, 88.5
    o.box(f'SOLID_keep__{trim}', 0, y - 4, z + 6, w + 5, 4.7, 21)
    for k in range(2):
        o.box(f'DECO_trim__{trim}', 0, y, z - 4.3 - 0.45 * k, w + 5.4 - k * 0.1, 0.46 - 0.2 * k, 0.9)
    for k in range(6):
        column(o, (k - 2.5) * 3.9, z - 2.6, 8.4, 0.7, body, trim, y + 0.7, n=14)
    for k in range(5):
        for e in (-1, 1):
            column(o, e * 9.75, z + 1.6 + k * 4.0, 8.4, 0.62, body, trim, y + 0.7, broken=(k + (e > 0)) % 4 == 2, n=10, pre='DECO')
    o.box(f'SOLID_keep__{body}', 0, y, z + 8.5, 14.5, 9, 15)
    f = Place(o, 0, y + 0.7, z + 1, 180)
    opening(f, 0, 0, 3.4, 5.6, trim, 'Void_1b140e', None, None, False)
    top = y + 9.1
    o.box(f'DECO_columns__{trim}', 0, top, z - 2.6, 21.6, 1.5, 1.7, bottom=True)
    for e in (-1, 1):
        o.box(f'DECO_columns__{trim}', e * 9.75, top, z + 3.4, 1.6, 1.5, 11, bottom=True)
        banner(Place(o, 0, 0, z - 3.5, 180), e * 5.85, top - 0.4, 0.35, 0, 1.9, 5.2, team)
    for k in range(11):
        o.box(f'DECO_trim__{trim}', (k - 5) * 1.95, top + 0.75, z - 3.5, 0.8, 0.7, 0.2, bottom=True)
    tri = [(-11.2, 0), (11.2, 0), (6.5, 2.0), (2.2, 3.5), (0, 4.3)]
    A, B = [[(a, top + 1.5 + u, e) for a, u in tri] for e in (z - 3.3, z - 2.1)]
    o.solid(f'DECO_columns__{body}', [A, B] + [[A[i], A[(i + 1) % 5], B[(i + 1) % 5], B[i]] for i in range(5)], (0, top + 2.6, z - 2.7))
    for p, q in (((-11.6, 1.4), (0, 6.0)), ((0, 6.0), (11.6, 1.4))):
        beam(o, f'DECO_columns__{trim}', (p[0], top + p[1], z - 2.9), (q[0], top + q[1], z - 2.9), 0.8)
    r = [(-11.6, top + 1.7, z - 2), (0, top + 6.2, z - 2), (0, top + 6.2, z + 9), (-11.6, top + 1.7, z + 7)]
    o.solid('DECO_roofs__Roof_98583e', [r, [(x, u - 0.3, c) for x, u, c in r]], (-5.8, top + 3.8, z + 3))
    r = [(11.6, top + 1.7, z - 2), (0, top + 6.2, z - 2), (0, top + 6.2, z + 4), (11.6, top + 1.7, z + 1)]
    o.solid('DECO_roofs__Roof_98583e', [r, [(x, u - 0.3, c) for x, u, c in r]], (5.8, top + 3.8, z + 0))


def rotunda(o, x, z, r, body, trim):
    """The baths: a drum of brick and stone under what is left of its dome."""
    o.lathe(f'SOLID_house__{body}', x, 0, z, [(r, -1), (r, 6.5)], 20)
    o.lathe(f'DECO_plinth__{body}', x, 0, z, [(r + 0.35, -1), (r + 0.35, 1.0), (r, 1.1)], 20)
    o.lathe(f'DECO_trim__{trim}', x, 0, z, [(r, 6.0), (r + 0.5, 6.2), (r + 0.5, 6.7), (r - 0.9, 6.7)], 20)
    o.lathe(f'DECO_domes_smooth_shell__Plaster_c98f68_runs', x, 6.6, z, [((r - 0.5) * math.cos(a), (r - 0.5) * 0.86 * math.sin(a)) for a in [math.pi / 2 * i / 7 for i in range(6)]], 20)
    o.lathe(f'DECO_trim__{trim}', x, 6.6, z, [((r - 0.5) * math.cos(a) + c, (r - 0.5) * 0.86 * math.sin(a) + u) for a in [math.pi / 2 * 5 / 7] for c, u in ((0.2, -0.1), (0.25, 0.3), (-0.4, 0.35), (-0.4, -0.4))], 20)
    for k in range(10):
        q = Place(o, x, 0, z, k * 36)
        arched(q, 0, 0 if k % 5 == 0 else 2.0, 2.2 if k % 5 == 0 else 1.5, 4.0 if k % 5 == 0 else 2.6, trim, INK, r * math.cos(math.pi / 20) + 0.08)


def ruin(o, x, z, yaw, w, d, body, trim):
    """Walls without a roof, lower at every corner."""
    q = Place(o, x, 0, z, yaw)
    for a, c, ww, dd, hh in ((-w * 0.3, d / 2, w * 0.4, 0.8, 4.6), (w * 0.36, d / 2, w * 0.28, 0.8, 2.6), (w / 2, 0, 0.8, d, 3.4), (-w / 2, 0, 0.8, d, 5.4), (-w * 0.1, -d / 2, w * 0.8, 0.8, 6.2)):
        q.box(f'SOLID_house__{body}', a, -1, c, ww, hh + 1, dd)
        n = max(1, int(max(ww, dd) / 1.4))
        for i in range(n):
            e = ((i + 0.5) / n - 0.5)
            q.box(f'DECO_house__{body}', a + (e * ww if ww > dd else 0), hh - 0.05, c + (e * dd if dd > ww else 0), 1.1 if ww > dd else 0.78, 0.25 + 1.3 * ((i * 7 + int(x * x)) % 5) / 5, 0.78 if ww > dd else 1.1)
    for e in (-1, 1):
        arched(Place(q, 0, 0, -d / 2 - 0.42, 180), e * w * 0.2 + w * 0.1, 1.6, 1.5, 2.8, trim, INK)
    rubble(q, w * 0.3, d / 2 + 0.6, 1.4, 6, 'Slab_a89f86', 0, x, 0.9)


def statue(o, x, z, y, trim, body):
    o.box(f'SOLID_statues__{trim}', x, y, z, 2.0, 0.5, 2.0)
    o.box(f'SOLID_statues__{trim}', x, y + 0.5, z, 1.4, 1.7, 1.4, taper=0.04)
    o.box(f'SOLID_statues__{trim}', x, y + 2.2, z, 1.7, 0.25, 1.7, bottom=True)
    o.lathe(f'DECO_statues_smooth_figure__{body}', x, y + 2.45, z, [(0.62, 0), (0.5, 0.5), (0.42, 1.3), (0.56, 1.9), (0.6, 2.3), (0.34, 2.65), (0.16, 2.72), (0.17, 2.85), (0.27, 3.0), (0.28, 3.2), (0.16, 3.42), (0, 3.45)], 12)
    for e, p, q in ((-1, 2.4, 1.5), (1, 2.4, 3.1)):
        beam(o, f'DECO_statues__{body}', (x + e * 0.5, y + 2.45 + p - 0.25, z), (x + e * 0.95, y + 2.45 + q - 0.2, z - 0.35), 0.26)


def wreck(o, x, z, yaw, y):
    """A merchant's hull, heeled over in the sand, its ribs bare towards the bow."""
    q = Place(o, x, y - 0.5, z, yaw)
    beam_w = lambda s: 2.5 * math.sin(math.pi * (0.1 + 0.84 * s)) ** 0.6
    L_, n = 15.0, 10
    tip = lambda e, u: (e * 0.97 + u * 0.24, u * 0.97 - e * 0.24)
    for i in range(n):
        s0, s1 = i / n, (i + 1) / n
        for e in (-1, 1):
            for k in range(4):
                if i > 5 and k > (1 if e > 0 else 2) or i > 3 and k > 2 and e > 0:
                    continue
                a0, a1 = k / 4, (k + 1) / 4
                f = []
                for s, a in ((s0, a0), (s1, a0), (s1, a1), (s0, a1)):
                    g, u = tip(e * beam_w(s) * math.sin(math.pi / 2 * (0.12 + 0.88 * a)), 2.7 * a ** 1.3)
                    f.append((g, u, (s - 0.5) * L_))
                m = (0, 2.2, (s0 + s1 - 1) / 2 * L_)
                o_ = [(x_ * 1.0, u_, z_) for x_, u_, z_ in f]
                q.solid('SOLID_wreck__Wood_6a5640', [o_], m)
                q.solid('SOLID_wreck__Wood_4c3d2e', [[(x_ * 0.94, u_ + 0.06, z_) for x_, u_, z_ in f]], (f[0][0] * 6, -4, m[2]))
        for e in (-1, 1):
            last = None
            for k in range(6):
                a = k / 5
                g, u = tip(e * (beam_w(s0) - 0.1) * math.sin(math.pi / 2 * (0.12 + 0.88 * a)), 3.3 * a ** 1.3)
                p = (g, u, (s0 - 0.5) * L_)
                if last:
                    beam(q, 'SOLID_wreck__Wood_54402a', last, p, 0.24)
                last = p
    beam(q, 'SOLID_wreck__Wood_54402a', (0, 0.1, -L_ / 2 - 0.6), (0, 0.1, L_ / 2 + 0.3), 0.4)
    beam(q, 'SOLID_wreck__Wood_54402a', (0, 0.1, L_ / 2), (0.9, 4.0, L_ / 2 + 2.2), 0.42)
    beam(q, 'DECO_wreck__Wood_6a5640', (0.4, 1, -1), (4.6, 6.4, -2.4), 0.36)


def pharos(b, body, trim, brick):
    """What an earthquake left of the lighthouse."""
    b.box(f'SOLID_pharos__{body}', 0, -0.5, 0, 9.4, 1.5, 9.4)
    b.box(f'SOLID_pharos__{body}', 0, 0.9, 0, 8.2, 10.5, 8.2, taper=0.05)
    b.box(f'DECO_trim__{trim}', 0, 11.3, 0, 8.6, 0.6, 8.6, bottom=True)
    # the drum, broken off course by course
    for k, h in enumerate((7.8, 8.4, 7.8, 6.6, 6.0, 4.8, 3.6, 3.0, 3.6, 3.0, 4.2, 4.8, 6.0, 5.4, 6.6, 7.2)):
        q = Place(b, 0, 0, 0, k * 22.5)
        q.box(f'DECO_pharos__{brick}', 0, 11.9, 3.0, 1.36, h, 0.8)
        if h > 5:
            q.box(f'DECO_trim__{trim}', 0, 15.9, 3.06, 1.44, 0.36, 0.96, bottom=True)
    for a in range(4):
        q = Place(b, 0, 0, 0, a * 90)
        arched(Place(q, 0, 0, 3.92), 0, 1.0, 2.0, 3.6, trim, INK)
        for x in (-2.2, 2.2):
            arched(Place(q, 0, 0, 3.86), x, 6.6, 1.0, 2.0, trim, INK)
        for e in (-1, 1):
            q.box(f'SOLID_pharos__{trim}', e * 4.0, 0.9, 4.0, 0.8, 1.6, 0.8)
    for x, z in ((6.8, 3.0), (-6.8, -3.0)):
        rubble(b, x * 0.86, z * 1.6, 1.0, 5, 'Slab_a89f86', 0, x, 0.8)


def treadwheel(o, x, z, yaw):
    """The quay's crane, a man's wheel on its side of the jib."""
    q, W = Place(o, x, 0, z, yaw), 'SOLID_crane__Wood_6a5640'
    q.box(W, 0, 0, 0, 3.0, 0.4, 3.4)
    for e in (-1, 1):
        beam(q, W, (e * 1.2, 0.3, -1.4), (e * 0.3, 8.6, 3.6), 0.34)
        beam(q, W, (e * 1.2, 0.3, 1.4), (e * 1.0, 3.4, 0.2), 0.28)
    for k in range(4):
        u = 0.25 + k * 0.2
        beam(q, 'DECO_crane__Wood_6a5640', (-1.2 + 0.9 * u, 0.3 + 8.3 * u, -1.4 + 5 * u), (1.2 - 0.9 * u, 0.3 + 8.3 * u, -1.4 + 5 * u), 0.2)
    wheel(q, 1.9, 2.2, -0.6, 1.9, 'SOLID_crane__Wood_54402a', 0.8, 14)
    beam(q, 'DECO_iron__Metal_3a3c3c', (0, 8.5, 3.6), (0, 3.2, 3.8), 0.12)
    q.box('DECO_crane__Slab_cfc5ae', 0, 2.2, 3.8, 1.5, 1.0, 1.1, bottom=True)


def coast(b, line, s, old, level, wall, brick, trim, marble):
    """A bay: the town on its hill behind the blue king's temple, an aqueduct coming down to it, a mole and drowned streets out in the water."""
    far = lambda x, z: max(abs(x) - 62, abs(z) - 86, 0)
    def height(x, z):
        shore = z + 0.34 * abs(x - 30) * (1 if x < 30 else 0.3) + 22 * fbm(x, z, 90, 4)
        y = -9 + 9.5 * smooth(66, 104, shore) + 62 * smooth(110, 380, shore) * (0.75 + 0.7 * fbm(x, z, 120, 6)) + 3 * fbm(x, z, 40, 2) * smooth(100, 140, shore)
        back = 80 * smooth(330, 560, math.hypot(x, z)) * max(0.0, 0.35 + fbm(x, z, 190, 9)) if z < 120 else 0
        return max(y, -9 + back)
    ring_land(b, height, 'Turf_7c8450', line, reach=640, near=10, steep='Cliff_b3a284', steep_at=0.82,
              paint=lambda x, z, y, up: 'Sand_bda87c' if y < 1.2 else 'Earth_94805f' if y < 30 and fbm(x, z, 30, 3) > 0.12 else 'Turf_5f6f40' if fbm(x, z, 60, 8) > 0.15 else None)
    rnd, homes = b.random, []
    for k in range(900):
        x, z = rnd.uniform(-190, 210), rnd.uniform(96, 290)
        y = height(x, z)
        if y < 1.5 or abs(height(x + 5, z) - height(x - 5, z)) + abs(height(x, z + 5) - height(x, z - 5)) > 7 or abs(x) < 20 and z < 125 or any(math.dist((x, z), p) < 13 for p in homes) or len(homes) > 56:
            continue
        homes.append((x, z))
        house(b, x, z, 180 + rnd.uniform(-30, 30), rnd.uniform(8, 13), rnd.uniform(8, 11), rnd.choice((3.8, 6.8, 6.8)), rnd.choice((s, s, old)), y - 0.5, False, (), 0, True)
    # the great church on the hill
    x, z = 60, 190
    y = height(x, z) + 1
    o = Place(b, x, y, z, 180)
    o.box(f'DECO_far__{brick}', 0, -8, 0, 34, 20, 30)
    for e in (-1, 1):
        o.box(f'DECO_far__{brick}', e * 15, 0, 13, 5, 17, 5)
        o.lathe('DECO_domes_smooth_shell__Roof_8d8f8a', 0, 12, e * 8, [(9 * math.cos(a), 6 * math.sin(a)) for a in [math.pi / 2 * i / 6 for i in range(7)]], 16)
    dome(o, 0, 14, 0, 10.5, 'Roof_8d8f8a', 20, 0.72, 4, trim)
    # the aqueduct, down the hill and broken at the shore
    o = Place(b, -96, 0, 78, 148)
    for k in range(13):
        q = o.p((0, 0, -k * 11))
        foot = height(q[0], q[2])
        o.box(f'DECO_aqueduct__{wall}', 0, min(foot, 0) - 4, -k * 11, 3, 23 - min(foot, 0), 3.2)
        if k < 12:
            arch(Place(o, 0, 0, -k * 11 - 5.5, 90), f'DECO_aqueduct__{wall}', -4, 4, 13, 3.6, 20.5, -1.3, 1.3, 8, f'DECO_trim__{trim}', 0.4)
    # the mole and its tower; streets under water
    for x, z, yaw, w in ((-150, -60, 8, 120), (150, -84, -12, 130)):
        b.box(f'DECO_mole__{wall}', x, level - 5, z, w, 8, 9, yaw, taper=0.03)
        rubble(b, x + w * 0.42 * (1 if x < 0 else -1), z + 8, 6, 14, 'Slab_a89f86', level, x, 3.0, False)
    for k in range(30):
        x, z = rnd.choice((-1, 1)) * rnd.uniform(74, 118), rnd.uniform(-90, 44)
        if k % 3 == 0:
            z, x = -rnd.uniform(98, 140), rnd.uniform(-70, 70)
        if height(x, z) > -5:
            continue
        column(b, x, z, rnd.uniform(4, 11), 0.75, marble, trim, level - 1.5, broken=k % 3 != 1, n=10, pre='DECO')
    for x, z, yaw in ((84, 8, 20), (-88, -22, 100), (30, -112, 8), (-44, -118, 170)):
        q = Place(b, x, level - 2, z, yaw)
        for e in (-1, 1):
            q.box(f'DECO_aqueduct__{wall}', e * 5.2, 0, 0, 2.4, 9, 2.4)
        arch(q, f'DECO_aqueduct__{wall}', -4, 4, 6, 3.4, 11, -1.1, 1.1, 10, f'DECO_trim__{trim}', 0.5)
    for x, z, yaw in ((96, -34, 24), (-112, 20, 200)):
        galley(b, x, level, z, yaw)
    b.scatter(['Art/Flora/StreetTree_Umbrella', 'Art/Flora/StreetTree_Tall', 'Art/Flora/Bush_Round'], 120, lambda x, z: far(x, z) > 12 and height(x, z) > 2, height, 8, (1.1, 2.0), 320, clear=[(*p, 8.5) for p in homes] + [(60, 190, 30)])


def galley(b, x, y, z, yaw):
    """Under way with her sail set."""
    q = Place(b, x, y, z, yaw)
    loft(At(q, 0, 0.6, 0), 'DECO_galley__Wood_6a4a30', [(-9.5, 0.7, 1.3, 1.5), (-6, 2.4, 1.3, 0.6), (4, 2.7, 1.3, 0.4), (9, 0.9, 1.3, 1.0), (11, 0.15, 1.0, 2.2)])
    q.cylinder('DECO_galley__Wood_54402a', 0, 1, 1, 0.25, 11, 8)
    n = 6
    rows = [[((i / n - 0.5) * 9, 11.2 - 7.6 * j / n, 1.3 + 1.5 * math.sin(math.pi * j / n) * math.sin(math.pi * (0.1 + 0.8 * i / n))) for i in range(n + 1)] for j in range(n + 1)]
    for a, c in zip(rows, rows[1:]):
        for i in range(n):
            f = [a[i], a[i + 1], c[i + 1], c[i]]
            q.solid('DECO_galley_smooth_sail__Fabric_d9c8a0', [f], (0, 7, -20))
            q.solid('DECO_galley_smooth_back__Fabric_d9c8a0', [[(p[0], p[1], p[2] - 0.04) for p in f]], (0, 7, 30))
    beam(q, 'DECO_galley__Wood_54402a', (-4.9, 11.3, 1.2), (4.9, 11.3, 1.2), 0.26)


def dress(recipe):
    def made(b):
        b.material(TEAMS[0], 'Art/Arenas/Party/Materials/M_KingBannerRed')
        b.material(TEAMS[1], 'Art/Arenas/Party/Materials/M_KingBannerBlue')
        recipe(b)
        for kind in {part.split('__')[1] for part in b.parts}:
            if kind.startswith(('Ashlar', 'Mixtum')):
                b.material(kind, f'Art/Arenas/Party/Materials/M_King_{kind}')     # KingSkins.py
    return made


MAPS = {'king_castle': dress(castle), 'king_desert': dress(desert), 'king_monastery': dress(monastery), 'king_harbour': dress(harbour)}
