"""The light trails' arenas: a glass-floored stadium over a city, a crossing in a neon district, the floor of a caldera and a station's deck in orbit.
Every floor is flat and 90 m from the middle to its edge (TronMode closes it in from there). What kills says so by the name of a point, and the same
call draws it: hit_r_<radius>, hit_b_<half x>_<half z>, pod_<ring>_<m/s>_<radius>_<degrees> with the hub podN, way_<hub>_<m/s> twice.
Nothing deadly stands between 43 and 66 m from the middle: the cars start there. Floors and houses wear the shaders of PrototypeBuilder.TronLook.cs."""
import bisect
import math

import mathutils
from SumoPlaces import At, box, loft, tube, panel, smooth, fbm, prism, dashes, hatch
from SumoTower import beam, mast, boom, strip, rect, ring_paint
from SumoKit import walk, moved
from PartyKit import shut, parapet, bars, stone, DARK, STEEL, WHITE, BLACK

OWN = ['Street', 'StreetPaint', 'StreetPaver', 'Glass', 'Obsidian', 'Deck', 'DeckPaint', 'DeckWhite', 'TowerConcrete', 'TowerBrick', 'TowerGlass', 'TowerFar',
       'TowerDeep', 'Train', 'Sign', 'Board', 'Shop', 'Crowd', 'Solar', 'Earth', 'EarthAir', 'Stars', 'LavaStream']
NEON = ['Glow_ff3fa8', 'Glow_37c8ff', 'Glow_ffb347', 'Glow_9a6cff']


def wear(b):
    for k in OWN:
        b.material(k, 'Art/Arenas/Party/Tron/' + k)


class Screens:
    """Counts the faces that shine, so each shows something of its own."""

    def __init__(self):
        self.n = 0

    def face(self, o, part, x, y, z, w, h, out=-1, side=False, u=None, v=1.0):
        """An upright face w wide and h high, its foot's middle at x, y, z, looking along z (or x with side) the way out says."""
        self.n += 1
        i = self.n
        at = (lambda a, up: (x, y + up, z + a)) if side else (lambda a, up: (x + a, y + up, z))
        back = (x - out, y + h / 2, z) if side else (x, y + h / 2, z - out)
        # its left as seen from the front
        s = (1 if out < 0 else -1) * (-1 if side else 1)
        u0, u1 = (i, i + 0.999) if u is None else (0, u)
        o.sheet(part, [[at(-s * w / 2, 0), at(s * w / 2, 0)], [at(-s * w / 2, h), at(s * w / 2, h)]], [[(u0, 0), (u1, 0)], [(u0, v), (u1, v)]], back)


def hit_round(b, x, z, r, glow):
    b.point(f'hit_r_{r:g}', x, 0, z)
    ring_paint(b, r + 0.5, 0.2, glow, 0.035, 1.2, 0.5)


def hit_box(b, x, z, hx, hz, yaw, glow):
    b.point(f'hit_b_{hx:g}_{hz:g}', x, 0, z, yaw)
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    at = lambda a, e: (x + a * c + e * s, z - a * s + e * c)
    w, d = hx + 0.5, hz + 0.5
    q = [at(-w, -d), at(w, -d), at(w, d), at(-w, d)]
    for p, r in zip(q, q[1:] + q[:1]):
        strip(b, glow, p, r, 0.2, 0.035)


def starts(b, ring=56, n=12, turn=35):
    """Where the cars stand for twelve of them: for the recipe's own check; the game works its own out."""
    for k in range(n):
        a = 360 / n * (k + 0.5)
        b.point('start', ring * math.sin(math.radians(a)), 0.6, ring * math.cos(math.radians(a)), a + 180 + turn)


def square(s):
    return [(-s, -s), (s, -s), (s, s), (-s, s), (-s, -s)]


# --- the stadium over the city ------------------------------------------------------------------------------------------------------

def sky(b):
    wear(b)
    S = Screens()
    b.lay([dict(box=[0, 0, 196, 196], y=0)])
    b.floors(lambda f: ('Metal', 'Glass'), edge='Glass', skirt='Metal_3a4249', below=-5)
    shut(b, square(94.2), high=24)
    for k in range(4):
        o = At(b, 0, 0, 0, 90 * k)
        # the board of lamps round the floor, its rail on top
        for i in range(8):
            x = -82.5 + i * (165 / 7)
            box(o, f'DECO_rail__{DARK}', x, -0.1, 95.9, 23.2, 1.5, 0.9)
            S.face(o, 'DECO_cityboards__Board', x, 0.12, 95.4, 22.6, 1.1)
        box(o, 'DECO_rail__Brushed_aab2b8', 0, 1.4, 95.8, 191, 0.22, 1.1, bottom=True)
        box(o, 'DECO_lit__Glow_37c8ff', 0, 1.24, 95.3, 190, 0.08, 0.08, bottom=True)
        # two tiers of people
        half = lambda e: 62 + (e - 99) * 0.414
        rows = [(99, 2.4), (116, 10.4), (120, 10.6), (120, 14.5), (137, 27.5), (140, 27.7), (140, 37)]
        for (e0, y0), (e1, y1) in zip(rows, rows[1:]):
            w0, w1 = half(e0), half(e1)
            f = [[(-w0, y0, e0), (w0, y0, e0)], [(-w1, y1, e1), (w1, y1, e1)]]
            if y1 - y0 > 7.5 and e1 - e0 > 10:
                n = 14 if e0 < 110 else 15
                o.sheet('DECO_citycrowd__Crowd', f, [[(-w0 / 0.62, 0), (w0 / 0.62, 0)], [(-w1 / 0.62, n), (w1 / 0.62, n)]], (0, y0 - 20, e1 + 10))
            else:
                o.solid('DECO_stand__Concrete_6f747c', [f[0] + f[1][::-1]], (0, y0 - 8, e1 + 12))
        box(o, 'DECO_stand__Concrete_6f747c', 0, -3, 98.9, half(99) * 2, 5.4, 0.5)
        # stairs between the blocks
        for x in range(-50, 51, 20):
            for (e0, y0), (e1, y1) in ((rows[0], rows[1]), (rows[3], rows[4])):
                beam(o, 'DECO_stand__Concrete_8b9097', (x, y0 + 0.1, e0), (x, y1 + 0.1, e1), 1.3)
        # the front of the upper tier: a ribbon of pictures
        for i in range(6):
            S.face(o, 'DECO_cityboards__Board', -58 + i * 23.2, 10.9, 119.7, 22.8, 2.5)
        box(o, 'DECO_lit__Glow_37c8ff', 0, 13.9, 119.6, 140, 0.14, 0.14, bottom=True)
        # lit boxes under the roof
        for i in range(8):
            S.face(o, 'DECO_cityshops__Shop', -66 + i * 18.9, 28.6, 139.7, 17.6, 4.2)
        # the roof hangs from great trusses, its rim a line of floodlights
        w0, w1 = half(112), half(146)
        for y, s in ((39.5, 1), (38.6, -1)):
            o.solid('DECO_roof__Metal_59636d' if s > 0 else 'DECO_roof__Corrugated_7b858e', [[(-w0, y + 3, 112), (w0, y + 3, 112), (w1, y, 146), (-w1, y, 146)]], (0, y - s * 9, 130))
        box(o, f'DECO_roof__{DARK}', 0, 41.0, 111.6, w0 * 2, 1.9, 1.2, bottom=True)
        for i in range(12):
            x = -w0 + 6 + i * (w0 * 2 - 12) / 11
            box(o, 'DECO_lit__Glow_ffeed8', x, 41.2, 110.9, 3.6, 1.2, 0.2, bottom=True)
        for i in range(8):
            x = -w0 + 5 + i * (w0 * 2 - 10) / 7
            beam(o, 'DECO_roof__Metal_c9d0d5', (x, 40.4, 113), (x, 36.8, 145), 0.7)
            beam(o, 'DECO_roof__Metal_c9d0d5', (x, 38.4, 130), (x, 30, 141), 0.6)
    # the open corners: two masts carry a screen over the view
    for k in range(4):
        o = At(b, 0, 0, 0, 45 + 90 * k)
        for q in (-1, 1):
            box(o, 'DECO_frame__Metal_c9d0d5', q * 17, -5, 141, 2.6, 46, 3.4, taper=0.25)
            box(o, 'DECO_lit__Glow_37c8ff', q * 17, 2, 139.2, 0.25, 34, 0.1, bottom=True)
        box(o, f'DECO_frame__{DARK}', 0, 21.4, 141, 32, 15.2, 1.6, bottom=True)
        S.face(o, 'DECO_cityscreen__Sign', 0, 22, 140.1, 30.6, 14)
        o.solid('DECO_frame__Concrete_6f747c', [[(-28, -0.4, 135.5), (28, -0.4, 135.5), (34, -0.4, 146), (-34, -0.4, 146)]], (0, -9, 140))
    # under the floor its girders, to be seen from the side only
    box(At(b, 0, 0, 0), 'DECO_deep__Metal_3a4249', 0, -11, 0, 190, 6, 190)
    # four masts round the middle, four great lenses, a bar of light before every side
    for x, z in ((17, 17), (-17, 17), (-17, -17), (17, -17)):
        pylon(b, x, z)
    for k in range(4):
        x, z = 37 * math.sin(math.radians(90 * k)), 37 * math.cos(math.radians(90 * k))
        lens(b, S, x, z, 90 * k)
        x, z = 74 * math.sin(math.radians(90 * k)), 74 * math.cos(math.radians(90 * k))
        bar(b, x, z, 90 * k)
        x, z = 74 * math.sin(math.radians(90 * k + 45)), 74 * math.cos(math.radians(90 * k + 45))
        pylon(b, x, z)
    halo(b, S)
    # the city all round, its streets a hundred and fifty metres down
    rnd = b.random
    for i in range(150):
        a, r = rnd.uniform(0, 2 * math.pi), rnd.uniform(185, 640)
        x, z = r * math.cos(a), r * math.sin(a)
        corner = abs(abs(math.degrees(a) % 90 - 45)) < 14
        w, d = rnd.uniform(24, 44), rnd.uniform(24, 44)
        h = rnd.uniform(70, 150) + (rnd.uniform(20, 110) if rnd.random() < 0.42 and not (corner and r < 260) else 0)
        tower(b, x, z, w, d, h, 'TowerDeep' if i % 3 else 'TowerFar', -150, rnd.choice((0, 0, 30, 45)), crown=i % 4 == 0)
    b.box('DECO_cityground__Void_0b0d16', 0, -152, 0, 1500, 1, 1500)
    for c, x, z in (((0.55, 0.8, 1), 70, 70), ((0.55, 0.8, 1), -70, -70), ((0.8, 0.6, 1), -70, 70), ((0.8, 0.6, 1), 70, -70)):
        b.lamp(x, 30, z, c, 420, 120)
    b.lamp(0, 24, 0, (0.75, 0.88, 1), 260, 90)
    starts(b)
    b.air = dict(style='Night', sun=[52, 30, 0], sunColour='9FB6E8', sunPower=0.55, fog='2A2F52', haze=0.0028, sky='0E1430', above='4C5C86', side='3E4568', under='2A2C3E', reach=700)


def tower(b, x, z, w, d, h, kind, y=0.0, yaw=0.0, crown=False, part='DECO_city'):
    """A house as a box or two, what stands on its roof, and sometimes a line of light round its top."""
    rnd = b.random
    lower = h * rnd.uniform(0.62, 0.85) if h > 45 and rnd.random() < 0.6 else h
    b.box(f'{part}__{kind}', x, y, z, w, lower, d, yaw)
    top, tw, td = y + lower, w, d
    if lower < h:
        tw, td = w * 0.72, d * 0.72
        b.box(f'{part}__{kind}', x, y + lower, z, tw, h - lower, td, yaw)
        top = y + h
    b.box(f'{part}roof__Concrete_4d5058', x + tw * 0.12, top, z - td * 0.1, tw * 0.34, 3.2, td * 0.4, yaw)
    if crown:
        glow = rnd.choice(NEON)
        b.box(f'{part}lit__{glow}', x, top - 0.9, z, tw + 0.5, 0.5, td + 0.5, yaw)
        b.box(f'{part}roof__Metal_4b525a', x, top, z, 1.1, 13, 1.1, yaw, taper=0.5)
        b.box(f'{part}lit__Glow_ff4a30', x, top + 13, z, 0.9, 0.9, 0.9, yaw)


def pylon(b, x, z):
    """A mast of light in a steel cage: r 1.5."""
    hit_round(b, x, z, 1.5, 'Glow_37c8ff')
    b.lathe(f'SOLID_obst_foot__{DARK}', x, 0, z, [(1.5, -0.1), (1.5, 0.5), (1.15, 0.8), (1.05, 1.5), (0.5, 1.5)], 16)
    b.lathe('DECO_obst_ring__Brushed_aab2b8', x, 0, z, [(1.53, 0.42), (1.53, 0.56), (1.3, 0.66)], 16)
    b.cylinder('SOLID_obst_core__Glow_9fe4ff', x, 1.4, z, 0.42, 5.6, 12)
    for i in range(4):
        a = math.pi / 4 + i * math.pi / 2
        c, s = math.cos(a), math.sin(a)
        beam(b, 'SOLID_obst_cage__Brushed_aab2b8', (x + c * 1.0, 1.3, z + s * 1.0), (x + c * 0.72, 7.2, z + s * 0.72), 0.24)
    for y in (3.0, 5.0):
        b.lathe('DECO_obst_ring__Brushed_aab2b8', x, y, z, [(0.95, 0), (1.06, 0.06), (1.06, 0.2), (0.95, 0.26)], 16)
    b.lathe(f'DECO_obst_foot__{DARK}', x, 7.0, z, [(0.4, 0), (1.05, 0.15), (1.05, 0.55), (0.3, 1.1), (0, 1.1)], 16)


def lens(b, S, x, z, yaw):
    """A projector as big as a house's room: r 3.2, a dish on a drum, screens round the drum."""
    hit_round(b, x, z, 3.2, 'Glow_37c8ff')
    n = 8
    ring = lambda r, y: [(x + r * math.cos(2 * math.pi * (i + 0.5) / n), y, z + r * math.sin(2 * math.pi * (i + 0.5) / n)) for i in range(n)]
    lev = [(3.2, -0.1), (3.2, 0.7), (2.8, 1.0), (2.8, 3.4), (3.1, 3.7), (3.1, 4.1), (2.2, 4.4)]
    for (r0, y0), (r1, y1) in zip(lev, lev[1:]):
        A, B = ring(r0, y0), ring(r1, y1)
        m = f'SOLID_obst_drum__{DARK}' if y0 in (1.0, -0.1) else 'SOLID_obst_drum__Brushed_aab2b8'
        b.solid(m, [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)], (x, (y0 + y1) / 2 - 0.3, z))
    b.solid(f'SOLID_obst_drum__{DARK}', [ring(2.2, 4.4)], (x, 3, z))
    for i in range(n):
        a = 360 / n * (i + 1)
        o = At(b, x, 0, z, a)
        S.face(o, 'DECO_obst_pictures__Board', 0, 1.25, 2.66, 1.9, 1.9, out=1)
    b.lathe(f'DECO_obst_dish__{STEEL}', x, 4.3, z, [(2.2, 0.0), (2.6, 0.7), (2.45, 0.75), (1.4, 0.3), (0, 0.15)], 20)
    b.lathe('DECO_obst_eye__Glow_9fe4ff', x, 4.5, z, [(1.2, 0), (1.05, 0.5), (0.6, 0.85), (0, 0.95)], 16)


def bar(b, x, z, yaw):
    """A barrier of glass and light: 9 by 1.1 m."""
    hit_box(b, x, z, 9, 1.1, yaw, 'Glow_37c8ff')
    o = At(b, x, 0, z, yaw)
    box(o, f'SOLID_obst_bar__{DARK}', 0, -0.1, 0, 18, 0.9, 2.2, taper=0.04)
    for i in range(4):
        box(o, 'SOLID_obst_bar__Brushed_aab2b8', -8.4 + i * 5.6, 0.7, 0, 0.5, 2.3, 1.0)
    for i in range(3):
        box(o, 'SOLID_obst_pane__Glass_3a6f86', -5.6 + i * 5.6, 0.8, 0, 5.1, 1.8, 0.24)
        box(o, 'DECO_obst_lit__Glow_37c8ff', -5.6 + i * 5.6, 1.66, 0, 5.1, 0.1, 0.3, bottom=True)
    box(o, 'SOLID_obst_bar__Brushed_aab2b8', 0, 2.9, 0, 17.6, 0.24, 1.2, bottom=True)
    box(o, 'DECO_obst_lit__Glow_9fe4ff', 0, 3.14, 0, 17.2, 0.12, 0.4)


def halo(b, S):
    """The ring of pictures that turns high over the middle."""
    b.hub('halo', 0, 27, 0, axis=(0, 1, 0), speed=4.0)
    n, R = 24, 17.0
    ring = lambda r, y: [(r * math.cos(2 * math.pi * i / n), y, r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for r0, y0, r1, y1, m in ((R, 0, R + 1.2, 0, DARK), (R + 1.2, 5, R, 5, DARK), (R, 5, R, 0, STEEL)):
        A, B = ring(r0, y0), ring(r1, y1)
        for i in range(n):
            j = (i + 1) % n
            c = ((A[i][0] + A[j][0]) / 2 * 1.02, 2.5, (A[i][2] + A[j][2]) / 2 * 1.02)
            b.solid(f'HUB_halo_body__{m}', [[A[i], A[j], B[j], B[i]]], c)
    for i in range(n):
        a = 360 / n * (i + 0.5)
        S.face(At(b, 0, 0, 0, a), 'HUB_halo_pictures__Board', 0, 0.2, (R + 1.2) * math.cos(math.pi / n) + 0.04, 2 * (R + 1.2) * math.sin(math.pi / n), 4.6, out=1)
    for y in (-0.15, 5.0):
        b.lathe('HUB_halo_lit__Glow_37c8ff', 0, y, 0, [(R + 1.1, 0), (R + 1.35, 0), (R + 1.35, 0.15), (R + 1.1, 0.15)], 48)
    for i in range(6):
        a = math.pi / 3 * i
        beam(b, f'HUB_halo_body__{STEEL}', (R * math.cos(a), 4.8, R * math.sin(a)), (2.2 * math.cos(a), 11, 2.2 * math.sin(a)), 0.3)
    b.lathe(f'HUB_halo_body__{DARK}', 0, 10.4, 0, [(0, 0), (2.4, 0.2), (2.4, 1.2), (0, 1.9)], 16)


# --- the crossing in the neon district --------------------------------------------------------------------------------------------------

AVENUE = 15.0


def city(b):
    wear(b)
    S = Screens()
    b.lay([dict(box=[0, 0, 196, 196], y=0)])
    corner = lambda q, r: rect(*(sorted((q * 62, q * 99))[0], sorted((r * 62, r * 99))[0], sorted((q * 62, q * 99))[1], sorted((r * 62, r * 99))[1]))
    b.floors(lambda f: ('Asphalt', 'Street'), edge='Street', skirt='Concrete_55585e', below=-1,
             patches=[(corner(q, r), 'StreetPaver') for q in (-1, 1) for r in (-1, 1)])
    paint = 'StreetPaint'
    # lanes up to the crossing, its zebras, the two long slanting ones over the middle
    for k in range(4):
        o = At(b, 0, 0, 0, 90 * k)
        at = lambda a, e: o.p((a, 0, e))[::2]
        for a in (-7.5, 7.5):
            dashes(b, paint, at(a, 41), at(a, 92), 0.18, 3, 4.5)
        for a in (-0.16, 0.16):
            strip(b, paint, at(a * 1.6, 41), at(a * 1.6, 92), 0.14)
        for a in (-15, 15):
            strip(b, paint, at(a, 41), at(a, 92), 0.18)
        strip(b, paint, at(-14.6, 39.6), at(-0.6, 39.6), 0.5)
        for i in range(25):
            a = -24 + i * 2
            strip(b, paint, at(a * 0.99, 30), at(a * 0.99, 36.5), 0.85)
        strip(b, paint, at(-62, 62), at(-62, 92), 0.3, 0.021)
        strip(b, paint, at(62, 62), at(62, 92), 0.3, 0.021)
        # arrows before the line
        for a in (-11.2, -3.8):
            strip(b, paint, at(a, 45), at(a, 49), 0.2)
            c = [at(a - 0.7, 45), at(a, 43.2), at(a + 0.7, 45)]
            b.solid(f'DECO_lines__{paint}', [[(p[0], 0.02, p[1]) for p in c]], (c[0][0], -50, c[0][1]))
    for q in (-1, 1):
        d = math.sqrt(0.5)
        for i in range(-13, 14):
            s = i * 1.9
            if abs(s) < 2.5 and q > 0:
                continue
            m = (s * d, q * s * d)
            n = (-q * d * 0 + d, -q * d)     # along the walk's width
            strip(b, paint, (m[0] - n[0] * 2.6, m[1] - n[1] * 2.6), (m[0] + n[0] * 2.6, m[1] + n[1] * 2.6), 0.8, 0.022)
    # covers
    for x, z in ((6, 22), (-21, 8), (28, -52), (-46, 30), (11, -70), (-70, -11), (50, 12), (-5, 58), (-30, -47)):
        b.lathe('DECO_lines__Plate_4a4f55', x, 0, z, [(0.62, 0.0), (0.6, 0.024), (0, 0.026)], 18)
    # round the floor: a low wall, a walk behind it
    shut(b, square(94.0), high=26)
    for k in range(4):
        o = At(b, 0, 0, 0, 90 * k)
        for i in range(21):
            x = -90 + i * 9
            box(o, 'DECO_kerbwall__Concrete_7b7f86_runs', x, -0.1, 95.4, 8.8, 1.0, 0.8, taper=0.1)
            box(o, 'DECO_lit__' + NEON[(k + i // 7) % 4], x, 0.9, 95.2, 8.4, 0.1, 0.12)
        for q in (-1, 1):
            box(o, 'DECO_walk__Paver_6b6a6c_wet', q * 56, 0, 101.2, 82, 0.2, 10.4)
            box(o, 'DECO_walk__Stone_85868a', q * 56, 0, 96.1, 82, 0.24, 0.4)
        # the avenue goes on
        f = [(-AVENUE, 0.0, 96), (AVENUE, 0.0, 96), (AVENUE, 0.0, 620), (-AVENUE, 0.0, 620)]
        o.solid('DECO_cityroad__Street', [f], (0, -50, 300))
        p, q = o.p((0, 0, 97)), o.p((0, 0, 420))
        dashes(b, paint, p[::2], q[::2], 0.3, 4, 6)
    fronts(b, S)
    viaduct(b, S)
    # stout lamps at the walk
    for k in range(4):
        o = At(b, 0, 0, 0, 90 * k)
        for x in (-80, -56, -32, 32, 56, 80):
            if k == 0 and abs(x) in (32, 80):
                continue
            o.b.cylinder('DECO_lamp__Metal_3b4147', *o.p((x, 0.1, 97.6)), 0.26, 8.6, 8, 0.17)
            box(o, 'DECO_lamp__Metal_3b4147', x, 8.5, 96.4, 0.5, 0.26, 3.2, bottom=True)
            box(o, 'DECO_lit__Glow_ffe6c4', x, 8.42, 95.6, 0.42, 0.1, 1.5, bottom=True)
    # what stands on the crossing
    for x, z in ((15, 15), (-15, 15), (-15, -15), (15, -15)):
        column(b, S, x, z)
    for x, z, yaw in ((38.5, 0, 0), (-38.5, 0, 180), (0, -38.5, 90)):
        kiosk(b, S, x, z, yaw)
    kiosk(b, S, 0, 38.5, 270)
    for x, z in ((53, 53), (-53, 53), (-53, -53), (53, -53)):
        cube(b, S, x, z)
    for x, z, yaw in ((74, 22, 0), (-22, 74, 90), (-74, -22, 180), (22, -74, 270)):
        bus(b, S, x, z, yaw)
    # further off
    rnd = b.random
    for i in range(190):
        x, z = rnd.uniform(-620, 620), rnd.uniform(-620, 620)
        r = max(abs(x), abs(z))
        if r < 185 or min(abs(x), abs(z)) < 34:
            continue
        w, d = rnd.uniform(20, 36), rnd.uniform(20, 36)
        tower(b, x, z, w, d, rnd.uniform(40, 95) + (rnd.uniform(40, 110) if rnd.random() < 0.3 else 0), 'TowerFar', 0, 0, crown=i % 5 == 0)
    b.box('DECO_cityground__Asphalt_24262c', 0, -0.6, 0, 1300, 0.5, 1300)
    for c, x, z in (((1, 0.35, 0.72), 74, 74), ((0.3, 0.78, 1), -74, 74), ((1, 0.66, 0.34), -74, -74), ((0.55, 0.45, 1), 74, -74)):
        b.lamp(x, 17, z, c, 330, 95)
    b.lamp(0, 24, 0, (0.85, 0.88, 1), 420, 100)
    starts(b)
    b.air = dict(style='Night', sun=[48, 205, 0], sunColour='8FA4E0', sunPower=0.45, fog='3A2C55', haze=0.0042, sky='100F2A', above='474C78', side='4A3E66', under='2C2836', reach=700)


def fronts(b, S):
    """The houses that look on the crossing: shops at their feet, signs up their walls."""
    rnd, kinds = b.random, ['TowerConcrete', 'TowerBrick', 'TowerGlass']
    for k in range(4):
        o = At(b, 0, 0, 0, 90 * k)
        front = 107.0 if k else 117.0
        for side in (-1, 1):
            e, i = AVENUE + 3.5, 0
            while e < 122:
                w = rnd.uniform(17, 27)
                x, d, h = side * (e + w / 2), rnd.uniform(24, 34), rnd.choice((26, 34, 42, 55, 70, 88)) * rnd.uniform(0.9, 1.15)
                kind, glow = kinds[(k * 2 + i + (side > 0)) % 3], NEON[(k + i * 3 + (side > 0) * 2) % 4]
                c = o.p((x, 0, front + d / 2))
                tower(b, c[0], c[2], w, d, h, kind, 5.2, 90 * k, crown=i % 2 == 0)
                # the shop
                box(o, 'DECO_shopwall__Plaster_5b5c66_runs', x, 0, front + d / 2, w, 5.2, d)
                n = max(1, round(w / 6.5))
                for j in range(n):
                    S.face(o, 'DECO_cityshops__Shop', x - w / 2 + w * (j + 0.5) / n, 0.5, front - 0.06, w / n - 0.7, 3.5)
                box(o, f'DECO_shopwall__{DARK}', x, 4.5, front - 1.0, w - 0.3, 0.34, 2.4, bottom=True)
                box(o, f'DECO_lit__{glow}', x, 4.6, front - 2.25, w - 0.5, 0.16, 0.12, bottom=True)
                S.face(o, 'DECO_citysigns__Sign', x + rnd.uniform(-2, 2), 5.3, front - 0.35, min(w - 3, rnd.uniform(8, 14)), 2.6)
                # a blade that stands out from the wall, pictures on both its sides
                y = rnd.uniform(9, 12)
                high = min(h - y - 2, rnd.uniform(9, 20))
                bx = x + side * (w / 2 - 1.2) * rnd.choice((-1, 1))
                box(o, f'DECO_blade__{DARK}', bx, y - 0.2, front - 1.7, 0.7, high + 0.4, 2.7, bottom=True)
                for q in (-1, 1):
                    S.face(o, 'DECO_citysigns__Sign', bx + q * 0.37, y, front - 1.7, 2.4, high, out=q, side=True)
                box(o, f'DECO_lit__{glow}', bx, y - 0.2, front - 3.1, 0.3, high + 0.4, 0.12, bottom=True)
                # a great picture on some walls
                if h > 38 and i % 2 == side > 0 or h > 60:
                    pw, ph, py = w * 0.66, rnd.uniform(9, 15), rnd.uniform(17, 24)
                    box(o, f'DECO_blade__{DARK}', x, py - 0.5, front - 0.5, pw + 1, ph + 1, 1.0, bottom=True)
                    S.face(o, 'DECO_cityscreen__Sign', x, py, front - 1.04, pw, ph)
                # lines of light up the corners
                if i % 3 == 1:
                    for q in (-1, 1):
                        box(o, f'DECO_lit__{glow}', x + q * (w / 2 - 0.1), 6, front - 0.1, 0.22, h - 1, 0.22, bottom=True)
                # boxes of machines on the wall
                for j in range(3):
                    box(o, 'DECO_blade__Metal_7b838a', x - w / 2 + rnd.uniform(2, w - 2), rnd.uniform(8, h * 0.8), front - 0.4, 1.3, 1.0, 0.8, bottom=True)
                e += w + rnd.choice((0, 0, 1.6))
                i += 1


def viaduct(b, S):
    """The railway over the north walk, and its train."""
    y, z = 9.0, 104.5
    for x in range(-312, 313, 24):
        if abs(x) < AVENUE + 2:
            continue
        b.box('DECO_rail__Concrete_7b7f86_runs', x, -0.1, z, 1.9, y - 1.6, 2.4)
        b.box('DECO_rail__Concrete_7b7f86_runs', x, y - 2.0, z, 2.3, 1.4, 8.4, bottom=True)
    b.box('DECO_rail__Metal_48616f', 0, y - 0.7, z, 660, 1.3, 7.6, bottom=True)
    for q in (-1, 1):
        b.box('DECO_rail__Metal_48616f', 0, y + 0.5, z + q * 4.1, 660, 1.3, 0.34, bottom=True)
        b.box('DECO_lit__Glow_37c8ff', 0, y - 0.55, z + q * 3.95, 660, 0.12, 0.12, bottom=True)
        for x in range(-312, 313, 6):
            b.box('DECO_rail__Metal_37474f', x, y - 0.7, z + q * 4.0, 0.3, 2.5, 0.5, bottom=True) if abs(x) < 190 else None
    b.hub('train', 0, y + 0.55, z)
    for i in range(5):
        x = (i - 2) * 19.6
        b.box('HUB_train_body__Train', x, 0.5, 0, 19, 2.9, 3.1)
        b.box('HUB_train_roof__Metal_8b949b', x, 3.4, 0, 18.6, 0.4, 2.7, taper=0.05)
        b.box(f'HUB_train_roof__{DARK}', x, 0, 0, 17.5, 0.5, 2.6, bottom=True)
        b.box('HUB_train_lit__Glow_37c8ff', x, 0.9, 0, 19.02, 0.16, 3.14, bottom=True)
    for q in (-1, 1):
        b.box('HUB_train_lit__Glow_ffe6c4', q * 48.75, 1.0, 0, 0.1, 0.3, 2.2, bottom=True)
    for x in (-420, 420):
        b.point('way_train_24', x, y + 0.55, z)


def column(b, S, x, z):
    """A pillar for posters, lit: r 1.5."""
    hit_round(b, x, z, 1.5, NEON[0])
    b.lathe(f'SOLID_obst_pillar__{DARK}', x, 0, z, [(1.5, -0.1), (1.5, 0.35), (1.34, 0.6), (1.25, 0.6)], 20)
    b.cylinder(f'SOLID_obst_pillar__{DARK}', x, 0.5, z, 1.2, 3.4, 20)
    n = 16
    for j in range(2):
        S.n += 1
        rows, uvs = [], []
        for y, v in ((0.75, 0), (3.75, 1)):
            rows.append([(x + 1.26 * math.cos(math.pi * (j + i / n)), y, z + 1.26 * math.sin(math.pi * (j + i / n))) for i in range(n + 1)])
            uvs.append([(S.n + 0.999 * i / n, v) for i in range(n + 1)])
        for i in range(n):
            b.sheet('DECO_obst_pictures__Sign', [r[i:i + 2] for r in rows], [u[i:i + 2] for u in uvs], (x, 2.2, z))
    b.lathe('DECO_obst_ring__' + NEON[0], x, 3.82, z, [(1.3, 0), (1.56, 0), (1.56, 0.14), (1.3, 0.14)], 20)
    b.lathe(f'SOLID_obst_pillar__{DARK}', x, 3.95, z, [(1.62, 0), (1.62, 0.2), (1.2, 0.65), (0.5, 1.05), (0.16, 1.5), (0, 1.5)], 20)


def kiosk(b, S, x, z, yaw):
    """A food stand with its shutters up: 5 by 9 m."""
    hit_box(b, x, z, 2.5, 4.5, yaw, NEON[0])
    o = At(b, x, 0, z, yaw)
    box(o, f'SOLID_obst_kiosk__{DARK}', 0, -0.1, 0, 5, 0.4, 9)
    box(o, 'SOLID_obst_kiosk__Corrugated_8a4a44', 0, 0.3, 0, 4.2, 0.95, 8.2)
    box(o, 'SOLID_obst_kiosk__Metal_6b757b', 0, 1.25, 0, 4.4, 0.12, 8.4, bottom=True)
    for q in (-1, 1):
        for e in (-4, 4):
            box(o, f'SOLID_obst_kiosk__{DARK}', q * 2.0, 1.2, e, 0.26, 1.9, 0.26)
        for e in (-2, 2):
            S.face(o, 'DECO_obst_shop__Shop', q * 1.72, 1.35, e, 3.7, 1.6, out=q, side=True)
        # awning
        o.solid('DECO_obst_kiosk__Fabric_a83a4a', [[(q * 2.0, 3.05, -4.1), (q * 2.0, 3.05, 4.1), (q * 2.5, 2.65, 4.1), (q * 2.5, 2.65, -4.1)]], (q * 1.5, 2.0, 0))
        o.solid('DECO_obst_kiosk__Fabric_7a2c38', [[(q * 2.0, 3.0, -4.1), (q * 2.0, 3.0, 4.1), (q * 2.5, 2.6, 4.1), (q * 2.5, 2.6, -4.1)]], (q * 2.5, 5.0, 0))
    box(o, 'SOLID_obst_kiosk__Metal_6b757b', 0, 1.3, 0, 3.4, 1.8, 7.9)
    box(o, f'SOLID_obst_kiosk__{DARK}', 0, 3.05, 0, 4.5, 0.35, 8.6, bottom=True)
    for q in (-1, 1):
        box(o, f'DECO_obst_kiosk__{DARK}', q * 0.0, 3.4, q * 0.2, 0.3, 1.9, 7.2)
        S.face(o, 'DECO_obst_pictures__Sign', q * 0.17, 3.5, q * 0.2, 7.0, 1.7, out=q, side=True)
    box(o, 'DECO_obst_lit__' + NEON[2], 0, 2.98, 0, 4.66, 0.1, 8.76, bottom=True)


def cube(b, S, x, z):
    """A block of screens on a plinth: 10 by 10 m, turned half round."""
    hit_box(b, x, z, 5, 5, 45, NEON[0])
    o = At(b, x, 0, z, 45)
    box(o, 'SOLID_obst_cube__Slab_4c4f57', 0, -0.1, 0, 10, 0.9, 10, taper=0.03)
    box(o, f'SOLID_obst_cube__{DARK}', 0, 0.8, 0, 8.2, 1.2, 8.2)
    box(o, f'SOLID_obst_cube__{DARK}', 0, 2.0, 0, 9.0, 8.4, 9.0, bottom=True)
    for q in (-1, 1):
        S.face(o, 'DECO_obst_pictures__Sign', 0, 2.4, q * 4.53, 8.5, 7.6, out=q)
        S.face(o, 'DECO_obst_pictures__Sign', q * 4.53, 2.4, 0, 8.5, 7.6, out=q, side=True)
    box(o, 'DECO_obst_lit__' + NEON[1], 0, 1.72, 0, 8.7, 0.14, 8.7, bottom=True)
    box(o, 'SOLID_obst_cube__Metal_6b757b', 0, 10.4, 0, 9.4, 0.5, 9.4, bottom=True)
    box(o, 'DECO_obst_lit__' + NEON[1], 0, 10.74, 0, 9.5, 0.1, 9.5, bottom=True)
    box(o, 'SOLID_obst_cube__Metal_4a525a', 0, 10.9, 0, 8.6, 0.3, 8.6)
    box(o, f'DECO_obst_cube__{DARK}', 1.6, 11.2, -1.2, 2.6, 1.0, 2.0)


def bus(b, S, x, z, yaw):
    """A night bus at its stop: 3 by 12 m."""
    hit_box(b, x, z, 1.5, 6, yaw, NEON[0])
    o = At(b, x, 0, z, yaw)
    body = 'Paint_2f6f8f'
    sec = [(-6.0, 1.3), (-5.8, 1.42), (5.5, 1.42), (5.95, 1.2)]
    for (z0, w0), (z1, w1) in zip(sec, sec[1:]):
        for y0, y1, m in ((0.45, 1.3, body), (1.3, 2.62, 'Glass_26323c'), (2.62, 3.2, 'Paint_d8dad6')):
            o.solid(f'SOLID_obst_bus__{m}', [[(q * w0, y0, z0), (q * w1, y0, z1), (q * w1, y1, z1), (q * w0, y1, z0)] for q in (-1, 1)], (0, (y0 + y1) / 2, 0))
        o.solid('SOLID_obst_bus__Paint_d8dad6', [[(-w0, 3.2, z0), (w0, 3.2, z0), (w1, 3.2, z1), (-w1, 3.2, z1)]], (0, 1, 0))
        o.solid(f'DECO_obst_bus__{BLACK}', [[(-w0, 0.45, z0), (w0, 0.45, z0), (w1, 0.45, z1), (-w1, 0.45, z1)]], (0, 2, 0))
    for e, w in ((-6.0, 1.3), (5.95, 1.2)):
        for y0, y1, m in ((0.45, 1.3, body), (1.3, 2.75, 'Glass_26323c'), (2.75, 3.2, 'Paint_d8dad6')):
            o.solid(f'SOLID_obst_bus__{m}', [[(-w, y0, e), (w, y0, e), (w, y1, e), (-w, y1, e)]], (0, 1.5, 0))
    for q in (-1, 1):
        S.face(o, 'DECO_obst_shop__Shop', q * 1.44, 1.42, -0.2, 10.6, 1.08, out=q, side=True)
        for e in (-3.9, 3.5):
            n = 14
            ring = lambda a, r: [(a, 0.52 + r * math.cos(2 * math.pi * i / n), e + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
            A, B = ring(q * 1.1, 0.52), ring(q * 1.47, 0.52)
            o.solid(f'DECO_obst_bus__{BLACK}', [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)] + [B])
            o.solid('DECO_obst_bus__Metal_8b949b', [ring(q * 1.49, 0.27)], (0, 0.52, e))
        box(o, 'DECO_obst_lit__Glow_ffe6c4', q * 0.85, 0.72, 5.97, 0.4, 0.24, 0.06, bottom=True)
        box(o, 'DECO_obst_lit__Glow_ff3a28', q * 1.0, 0.8, -6.03, 0.26, 0.4, 0.06, bottom=True)
    S.face(o, 'DECO_obst_pictures__Board', 0, 2.78, 5.99, 1.9, 0.36, out=1)
    box(o, 'DECO_obst_bus__Metal_8b949b', 0, 3.2, -2.5, 1.9, 0.36, 2.8)


# --- the caldera ------------------------------------------------------------------------------------------------------------------------

LAKE = -3.2
# the falls down the crater wall: degrees, half width
FALLS = ((88, 2.6), (112, 1.7), (148, 2.3), (196, 3.0), (222, 1.8), (252, 2.4), (306, 2.9), (336, 1.9))
BREACH = 32.0


def caldera(b):
    wear(b)
    rnd = b.random
    b.lay([dict(circle=[0, 0, 92], y=0)])
    b.floors(lambda f: ('Stone', 'Obsidian'), edge='Obsidian', skirt='Basalt_3a3436_hot', below=LAKE - 1.5)
    ring = [(93.6 * math.sin(2 * math.pi * i / 48), 93.6 * math.cos(2 * math.pi * i / 48)) for i in range(49)]
    shut(b, ring, high=22)
    around = lambda x, z: math.degrees(math.atan2(x, z)) % 360
    away = lambda a, c: abs((a - c + 180) % 360 - 180)

    def height(x, z):
        r = math.hypot(x, z)
        if r < 112:
            return None
        a = around(x, z)
        n, m = fbm(x, z, 46, 2), fbm(x, z, 15, 5)
        foot = 119 + 9 * n
        first = 25 + 9 * fbm(x, z, 70, 8)
        y = LAKE - 2 + (first + 2) * smooth(foot, foot + 15, r) + (44 + 26 * fbm(x, z, 90, 4)) * smooth(foot + 30, foot + 62, r)
        y += 4.5 * m * smooth(foot, foot + 12, r)
        # gullies down the wall, sharp ridges between them
        rib = 1 - abs(2 * fbm(a * 1.9 + 0.05 * r, 7, 9, 11))
        y += (16 * rib - 9) * smooth(foot + 8, foot + 40, r) + 7 * (1 - 2 * abs(fbm(x, z, 24, 13))) * smooth(foot + 25, foot + 60, r)
        y -= 66 * smooth(235, 520, r) * (0.8 + 0.5 * fbm(x, z, 120, 9))
        # a notch in the wall for every fall
        for c, w in FALLS:
            if away(a, c) < 12:
                y -= 8 * smooth(w + 13, w + 2, math.radians(away(a, c)) * r) * smooth(foot + 2, foot + 14, r)
        # where the wall fell: the lake runs out through it
        gap = smooth(9 + 1600 / r, 17 + 2600 / r, away(a, BREACH))
        out = LAKE - 2.5 + 5 * max(0, m) + 0.012 * (r - 112)
        y = out + (y - out) * gap
        # the mountain that still burns
        cx, cz = 560 * math.sin(math.radians(BREACH + 9)), 560 * math.cos(math.radians(BREACH + 9))
        d = math.hypot(x - cx, z - cz)
        if d < 230:
            turn = math.atan2(x - cx, z - cz)
            rib = 1 - abs(2 * fbm(turn * 7, 3, 2.2, 21))
            y = max(y, 168 * (1 - smooth(20, 230, d)) ** 1.35 + (5 + 9 * smooth(20, 70, d)) * m + 15 * rib * smooth(24, 80, d) * smooth(230, 150, d) - 16 * smooth(28, 8, d))
        return y

    def paint(x, z, y, up):
        if y < LAKE + 1.2 or y < LAKE + 9 + 7 * fbm(x, z, 12, 31) and math.hypot(x, z) < 240:
            return 'Basalt_2e2a2c_hot'
        if up > 0.86 and y > 12:
            return 'Gravel_756660'
        return None
    b.land(height, 'Cliff_75645f', 660, 3.4, steep='Strata_86685c', steep_at=0.62, paint=paint)
    # the lake, and the river out of it
    n = 64
    for i in range(n):
        p = [(rr * math.sin(2 * math.pi * k / n), LAKE, rr * math.cos(2 * math.pi * k / n)) for rr, k in ((90, i), (150, i), (150, i + 1), (90, i + 1))]
        b.solid('DECO_citylake__Lava_ff6a10', [p], (p[0][0], -60, p[0][2]))
    o = At(b, 0, 0, 0, BREACH)
    for k in range(10):
        z0, z1 = 140 + k * 36, 176 + k * 36
        s = lambda z: 14 * math.sin(z * 0.018)
        w = lambda z: 30 + 0.05 * z
        o.solid('DECO_citylake__Lava_ff6a10', [[(s(z0) - w(z0), LAKE + 0.012 * (z0 - 112), z0), (s(z0) + w(z0), LAKE + 0.012 * (z0 - 112), z0),
                                                (s(z1) + w(z1), LAKE + 0.012 * (z1 - 112), z1), (s(z1) - w(z1), LAKE + 0.012 * (z1 - 112), z1)]], (0, -60, z0))
    ground = coarse(height, 660, 3.4)
    for a, w in FALLS:
        fall(b, ground, a, w)
    streams(b, ground, 560 * math.sin(math.radians(BREACH + 9)), 560 * math.cos(math.radians(BREACH + 9)), math.radians(BREACH + 9))
    # columns of basalt stand out of the lake and along the foot of the wall
    for k in range(34):
        a = k * 360 / 34 + rnd.uniform(-3, 3)
        if away(a, BREACH) < 15:
            continue
        r = rnd.uniform(101, 117)
        columns(b, 'DECO_columns', r * math.sin(math.radians(a)), r * math.cos(math.radians(a)), rnd.uniform(3, 6.5), rnd.uniform(4, 17), LAKE - 1, hot=True)
    # deadly rocks (from the middle, degrees, radius, high): three at the last ring, three in mid field, five by the rim
    for far, a, r, high in ((24.5, 30, 1.6, 7), (24.5, 150, 1.6, 6), (24.5, 270, 1.6, 8), (38, 85, 3, 9), (39, 205, 3.4, 11), (37, 325, 2.8, 8.5),
                            (72, 20, 3.6, 12), (75, 92, 3, 10), (71, 164, 4, 13), (74, 236, 3.2, 11), (72, 308, 3.8, 9.5)):
        x, z = far * math.sin(math.radians(a)), far * math.cos(math.radians(a))
        hit_round(b, x, z, r, 'Glow_ff5a14')
        columns(b, 'SOLID_obst_rock', x, z, r, high, -0.1)
    # old blocks along the rim, clear of the edge
    for k in range(5):
        a = math.radians((60, 128, 180, 226, 275)[k])
        b.lamp(108 * math.sin(a), 7, 108 * math.cos(a), (1, 0.42, 0.14), 420, 85)
    a = math.radians(BREACH)
    b.lamp(112 * math.sin(a), 9, 112 * math.cos(a), (1, 0.45, 0.16), 480, 95)
    a = math.radians(BREACH + 9)
    b.ball('DECO_cityfar_glow__Glow_ff7a30', 560 * math.sin(a), 158, 560 * math.cos(a), 17, 12, 0.5)
    starts(b)
    b.air = dict(style='Dusk', sun=[38, 140, 0], sunColour='C9B4C0', sunPower=0.9, fog='8A4838', haze=0.002, sky='3A2A46', above='66608A', side='9A6250', under='A04A24', reach=700)


def coarse(height, reach, near):
    """The ground as land() draws it: flat between the corners of its cells, whichever way a cell is split."""
    x, steps = 0.0, [0.0]
    while x < reach:
        x += near if x < 70 else near * (1 + (x - 70) / 45)
        steps.append(x)
    steps = [-q for q in steps[:0:-1]] + steps
    memo = {}

    def corner(i, j):
        if (i, j) not in memo:
            y = height(steps[i], steps[j])
            memo[i, j] = LAKE - 6 if y is None else y
        return memo[i, j]

    def at(x, z):
        i, j = (max(0, min(len(steps) - 2, bisect.bisect_right(steps, q) - 1)) for q in (x, z))
        u, v = (x - steps[i]) / (steps[i + 1] - steps[i]), (z - steps[j]) / (steps[j + 1] - steps[j])
        a, c, d, e = corner(i, j), corner(i + 1, j), corner(i, j + 1), corner(i + 1, j + 1)
        one = a + u * (c - a) + v * (e - c) if u > v else a + v * (d - a) + u * (e - d)
        two = a + u * (c - a) + v * (d - a) if u + v < 1 else e + (1 - u) * (d - e) + (1 - v) * (c - e)
        return max(one, two)
    return at


def skin(b, rows):
    """Finer rock laid over the coarse land, in the land's own materials."""
    for lo, hi in zip(rows, rows[1:]):
        for q in range(len(lo) - 1):
            f = [lo[q], hi[q], hi[q + 1], lo[q + 1]]
            v = [mathutils.Vector(p) for p in f]
            n = (v[2] - v[0]).cross(v[3] - v[1])
            if n.length < 1e-6:
                continue
            up, y = abs(n.normalized().y), sum(p[1] for p in f) / 4
            b.face('DECO_landskin__' + ('Basalt_2e2a2c_hot' if y < LAKE + 6 else 'Gravel_756660' if up > 0.86 and y > 12 else 'Cliff_75645f' if up > 0.62 else 'Strata_86685c'),
                   f if n.y > 0 else f[::-1])


def fall(b, ground, a, w):
    """One fall: a channel between two levees from the lip of the wall to the lake, and the lava that fills it.
    The lava's u counts half widths from its middle (past 1 it is only its glow on the rock), its v metres down the flow."""
    o = At(b, 0, 0, 0, a)
    bend = lambda r: 1.6 * math.sin(r * 0.06 + a) + 0.7 * math.sin(r * 0.17 + a * 3)

    def land(e, r):
        p = o.p((bend(r) + e, 0, r))
        return ground(p[0], p[2])
    rs = [112 + k * 0.5 for k in range(190)]
    bed = [max(land(e, r) for e in (-w - 1, -w / 2, 0, w / 2, w + 1)) + 0.5 for r in rs]
    top = max(bed[:170])
    end = next(k for k, y in enumerate(bed) if y > 0.96 * top) + 14
    start = next(k for k, y in enumerate(bed) if y > LAKE + 0.5)
    # it never runs uphill, and rounds off the edges it goes over
    for k in range(1, len(bed)):
        bed[k] = max(bed[k], bed[k - 1])
    for _ in range(3):
        soft = [sum(bed[max(0, min(len(bed) - 1, k + q))] for q in range(-5, 6)) / 11 for k in range(len(bed))]
        bed = [max(y, z) for y, z in zip(bed, soft)]
    pick, run = [max(0, start - 7)], 0.0
    for k in range(pick[0], end):
        run += math.dist((rs[k], bed[k]), (rs[k + 1], bed[k + 1]))
        if run > 2.6:
            pick.append(k + 1)
            run = 0.0
    pick.reverse()
    across = [0, 0.5, 1, 1.45, 2, 2.6, 3.3]
    offs = [-15, -11.5] + [-u * w for u in across[:0:-1]] + [u * w for u in across] + [11.5, 15]
    rock, lava, uvs, run = [], [], [], 0.0
    for n, k in enumerate(pick):
        r, y = rs[k], bed[k] if k > start else min(bed[k], LAKE - 0.5)
        slope = (bed[min(k + 3, len(bed) - 1)] - bed[max(k - 3, 0)]) / 3
        lift = min(3.2, math.sqrt(1 + slope * slope))
        if n:
            run += math.dist((r, y), (rs[pick[n - 1]], bed[pick[n - 1]]))
        line, flow, t = [], [], []
        for e in offs:
            u = abs(e) / w
            own = land(e, r)
            rough = 0.9 * fbm(e * 1.3 + a * 7, run, 5, 17)
            if abs(e) >= 15:
                h = own - 3
            elif abs(e) >= 11:
                h = own + 0.1
            elif u <= 1.01:
                h = y
            else:
                h = max(y + lift * (1.7 * smooth(1, 2.1, u) - 0.9 * smooth(2.4, 3.4, u) + rough * smooth(1, 2, u)), own + 0.4)
            p = o.p((bend(r) + e, 0, r))
            line.append((p[0], h, p[2]))
            if u < 3.4 and abs(e) < 11:
                flow.append((p[0], max(h, LAKE + 0.1 if u < 1.5 else h) + lift * (0.16 + 0.95 * max(0, 1 - u * u)), p[2]))
                t.append((e / w, run))
        rock.append(line)
        lava.append(flow)
        uvs.append(t)
    skin(b, rock)
    b.sheet('DECO_cityfalls__LavaStream', lava, uvs)
    # where it meets the lake it spreads, and lights the crust round it
    r = rs[pick[-1]] + 1.5
    rows, t = [], []
    for u, d in ((0.0, 0), (0.7, w * 1.1), (1.15, w * 1.8), (1.9, w * 2.9), (3.0, w * 4.2)):
        ring = [o.p((bend(r) + d * math.sin(q * math.pi / 8), LAKE + 0.22, r + d * math.cos(q * math.pi / 8))) for q in range(17)]
        rows.append(ring)
        t.append([(u, run + d)] * 17)
    b.sheet('DECO_cityfalls__LavaStream', rows, t)


def streams(b, ground, cx, cz, a):
    """The lava on the volcano: thin streams out of the crater that part on the way down, each in a gully of a finer skin on the side that faces us."""
    wind = lambda d, k: 0.05 * math.sin(d * 0.05 + k * 2.1) + 0.025 * math.sin(d * 0.13 + k)
    main = [(-0.62, 0), (0.06, 1), (0.66, 2)]
    path = [(18, 168, 2.6, lambda d, t=t, k=k: t + wind(d, k)) for t, k in main]
    path[1] = (18, 212, 3.4, path[1][3])
    for of, d0, d1, w, turn in ((1, 62, 190, 2.3, -0.3), (1, 104, 205, 2.0, 0.27), (0, 84, 185, 1.8, -0.24), (2, 74, 175, 1.9, 0.25), (1, 138, 200, 1.5, -0.13)):
        path.append((d0, d1, w, lambda d, of=of, d0=d0, turn=turn: path[of][3](d) + turn * (1 - math.exp(-(d - d0) / 45)) + 0.4 * (wind(d, of + 5) - wind(d0, of + 5))))
    spot = lambda t, d: (cx + d * math.sin(a + math.pi + t), cz + d * math.cos(a + math.pi + t))

    def rock(t, d):
        x, z = spot(t, d)
        rim = smooth(1.28, 1.05, abs(t)) * smooth(14, 22, d) * smooth(226, 205, d)
        deep = 0.0
        for d0, d1, w, way in path:
            if d0 - 2 < d < d1 + 4:
                deep = max(deep, smooth(w + 7, w * 0.7, abs(t - way(d)) * d) * smooth(d1 + 4, d1 - 20, d))
        return ground(x, z) - 4 + rim * (11 + 5 * fbm(t * 60, d * 0.35, 9, 41) - 6.5 * deep)
    rows = []
    for k in range(40):
        d = 13 + k * 5.5
        rows.append([(lambda p, y: (p[0], y, p[1]))(spot(t, d), rock(t, d)) for t in [-1.3 + 2.6 * j / 110 for j in range(111)]])
    skin(b, rows)
    for d0, d1, w, way in path:
        lava, uvs, run, last = [], [], 0.0, None
        for k in range(int((d1 - d0) / 4) + 1):
            d = d0 + k * 4
            thin = w * (1 - 0.55 * (d - d0) / (d1 - d0))
            line, t = [], []
            for u in (-3.2, -2, -1.2, -0.6, 0, 0.6, 1.2, 2, 3.2):
                turn = way(d) + u * thin / d
                x, z = spot(turn, d)
                y = max(rock(turn + p / d, d + q) for p in (-2.5, 0, 2.5) for q in (-3, 0, 3)) + 0.5 + 1.1 * max(0, 1 - u * u)
                line.append((x, y, z))
                t.append((u, run))
            run += 4 if last is None else math.dist(line[4], last)
            last = line[4]
            lava.append(line)
            uvs.append([(u, run) for u, _ in t])
        b.sheet('DECO_cityfalls__LavaStream', lava, uvs)


def columns(b, part, x, z, r, high, y, hot=False):
    """A bundle of six-sided columns that fills a circle, the tallest inside."""
    rnd = b.random
    c = max(0.55, r / 3.1)
    spots, n = [], int(r / c) + 2
    for i in range(-n, n + 1):
        for j in range(-n, n + 1):
            p = ((i + 0.5 * (j % 2)) * c * 1.74, j * c * 1.51)
            if math.hypot(*p) + c * 0.96 <= r:
                spots.append(p)
    for p in spots or [(0, 0)]:
        d = math.hypot(*p) / r
        h = high * (1 - 0.72 * d ** 1.3) * rnd.uniform(0.78, 1.1)
        m = ('Basalt_6a6166', 'Basalt_7d7274')[rnd.random() < 0.4] + ('_hot' if hot else '')
        at = (x + p[0], z + p[1])
        ring = lambda s: [(at[0] + s * c * math.cos(math.pi / 3 * i + math.pi / 6), at[1] + s * c * math.sin(math.pi / 3 * i + math.pi / 6)) for i in range(6)]
        lo, hi, top = ring(0.97), ring(0.95), ring(0.8)
        tilt = rnd.uniform(-0.3, 0.3)
        up = lambda q: y + h + tilt * (q[0] - at[0])
        A, B = [(q[0], y, q[1]) for q in lo], [(q[0], up(q) - 0.14, q[1]) for q in hi]
        T = [(q[0], up(q), q[1]) for q in top]
        b.solid(f'{part}__{m}', [[A[i], A[(i + 1) % 6], B[(i + 1) % 6], B[i]] for i in range(6)] + [[B[i], B[(i + 1) % 6], T[(i + 1) % 6], T[i]] for i in range(6)] + [T],
                (at[0], y + h * 0.5, at[1]))


# --- the station ---------------------------------------------------------------------------------------------------------------------------

def hexagon(inner):
    r = inner / math.cos(math.pi / 6)
    return [(r * math.cos(math.radians(30 + 60 * k)), r * math.sin(math.radians(30 + 60 * k))) for k in range(6)]


HULL, TRIM, DARKHULL = 'Plate_b9bec2', 'Paint_d08a2c', 'Plate_4a5058'


def orbit(b):
    wear(b)
    S = Screens()
    rnd = b.random
    b.lay([dict(poly=hexagon(98), y=0)])
    disc = [(20 * math.cos(2 * math.pi * i / 40), 20 * math.sin(2 * math.pi * i / 40)) for i in range(40)]
    b.floors(lambda f: ('Metal', 'Deck'), edge='DeckPaint', band=3.2, skirt=DARKHULL, below=-7, patches=[])
    shut(b, hexagon(94) + hexagon(94)[:1], high=24)
    # paint: the landing ring in the middle, lanes out to the corners, a broken line round
    ring_paint(b, 20, 0.7, 'DeckWhite', 0.022, 3, 0)
    ring_paint(b, 15.5, 0.35, 'DeckPaint', 0.022, 2.4, 1.2)
    ring_paint(b, 47, 0.3, 'DeckWhite', 0.022, 3, 3)
    for k in range(6):
        a = math.radians(30 + 60 * k)
        p = lambda r, e=0.0: (r * math.cos(a) - e * math.sin(a), r * math.sin(a) + e * math.cos(a))
        for e in (-3.4, 3.4):
            strip(b, 'DeckWhite', p(21, e), p(97, e), 0.28, 0.022)
        dashes(b, 'DeckPaint', p(22), p(95), 0.34, 3, 3)
        a2 = math.radians(60 * k)
        for i in range(5):
            r = 74 + i * 2.2
            q = lambda e, rr: (rr * math.cos(a2) - e * math.sin(a2), rr * math.sin(a2) + e * math.cos(a2))
            strip(b, 'DeckPaint', q(-7, r), q(0, r + 3), 0.6, 0.022)
            strip(b, 'DeckPaint', q(7, r), q(0, r + 3), 0.6, 0.022)
    # the coaming: a stout rim with lamps in it
    rim = hexagon(96.4)
    for x, z, yaw, w in bars(rim + rim[:1]):
        o = At(b, x, 0, z, yaw)
        n = 7
        for i in range(n):
            e = (i - (n - 1) / 2) * w / n
            box(o, f'DECO_rim__{HULL}', e, -0.1, 0, w / n - 0.3, 1.25, 2.0, taper=0.06)
            box(o, f'DECO_rim__{DARK}', e, 1.13, 0, w / n - 1.6, 0.2, 1.2)
            for q in (-1, 1):
                box(o, 'DECO_lit__Glow_9cc4ff', e, 0.62, q * 0.97, w / n - 3.0, 0.16, 0.12, bottom=True)
    for x, z in hexagon(97):
        b.lathe(f'DECO_rim__{HULL}', x, -0.1, z, [(2.6, 0), (2.6, 1.6), (2.0, 2.3), (1.3, 2.5), (1.3, 7.4), (1.7, 7.7), (1.7, 8.5), (0.8, 9.0), (0, 9.0)], 12)
        b.lathe('DECO_lit__Glow_ffeed8', x, 7.75, z, [(1.74, 0), (1.74, 0.55)], 12)
    under(b)
    # round the deck, near: what one sees over the rim
    dock(b)
    modules(b, S)
    for q in (-1, 1):
        wing(b, q * 30, -152, q)
    dish(b, 118, 66)
    freighter(b, 168, -72, 140)
    # masts where the edge stops, drones that haul round them
    for k in range(3):
        a = math.radians(120 * k)
        beacon(b, 30 * math.cos(a), 30 * math.sin(a), 120 * k)
    n = 0
    for ring, speed, size, count, first in ((40, 2.8, 2.6, 2, 40), (70, -3.6, 3.4, 3, 130), (82, 2.2, 2.2, 2, 250)):
        for i in range(count):
            b.point(f'pod_{ring}_{speed:g}_{size:g}_{(first + i * 360 / count) % 360:g}', 0, 0, 0)
            drone(b, n, size)
            n += 1
    # the world below, its air, the stars
    a, e, far, r = math.radians(25), math.radians(-35), 1250.0, 925.0
    c = (far * math.cos(e) * math.sin(a), far * math.sin(e), far * math.cos(e) * math.cos(a))
    b.ball('DECO_cityfar_planet_smooth_a__Earth', *c, r, 112)
    b.ball('DECO_cityfar_air_smooth_a__EarthAir', *c, r * 1.022, 96)
    b.ball('DECO_cityfar_stars_smooth_a__Stars', 0, 0, 0, 1300, 20)
    b.ball('DECO_cityfar_moon_smooth_a__Gravel_8b8a88', -760, 330, 420, 38, 28)
    for c, x, z in (((0.72, 0.84, 1), 60, 60), ((0.72, 0.84, 1), -66, 40), ((1, 0.84, 0.66), -40, -68), ((1, 0.84, 0.66), 62, -56)):
        b.lamp(x, 15, z, c, 190, 75)
    b.lamp(0, 18, 0, (0.8, 0.9, 1), 130, 65)
    starts(b, 55, 10, 70)
    b.air = dict(style='Space', sun=[17, 312, 0], sunColour='FFE9CF', sunPower=1.9, fog='03040A', haze=0.0, sky='020208', above='39435C', side='3A4358', under='2C3E62', reach=1400)


def under(b):
    """The girders below the rim."""
    hexa, low = hexagon(99), hexagon(70)
    for k in range(6):
        p, q, r, s = hexa[k], hexa[(k + 1) % 6], low[k], low[(k + 1) % 6]
        for t in range(7):
            m = lambda u, v: (u[0] + (v[0] - u[0]) * t / 6, u[1] + (v[1] - u[1]) * t / 6)
            a, c = m(p, q), m(r, s)
            beam(b, f'DECO_under__{STEEL}', (a[0], -1.5, a[1]), (c[0], -16, c[1]), 0.9)
        beam(b, f'DECO_under__{STEEL}', (r[0], -16, r[1]), (s[0], -16, s[1]), 1.2)


def dock(b):
    """A great wheel that turns beyond the western side: living quarters, spokes and the hub ships come to."""
    x, y, z, R = -178, 30, 46, 46
    b.hub('wheel', x, y, z, yaw=0, axis=(1, 0, 0), speed=3.0)
    n = 36
    for w, rr, m in ((5.2, 4.4, HULL),):
        sec = [(rr * math.cos(t) * 0.82, rr * math.sin(t) * 0.7) for t in [math.pi * 2 * j / 10 for j in range(10)]]
        ring = lambda i: [(s[0], (R + s[1]) * math.cos(2 * math.pi * i / n), (R + s[1]) * math.sin(2 * math.pi * i / n)) for s in sec]
        for i in range(n):
            A, B = ring(i), ring(i + 1)
            a = 2 * math.pi * (i + 0.5) / n
            mm = DARKHULL if i % 6 == 0 else m
            b.solid(f'HUB_wheel_hull__{mm}', [[A[j], A[(j + 1) % 10], B[(j + 1) % 10], B[j]] for j in range(10)], (0, R * math.cos(a), R * math.sin(a)))
            # windows along both flanks
            if i % 6:
                for q in (-1, 1):
                    f = [(q * (rr * 0.82 + 0.06), (R + e) * math.cos(t), (R + e) * math.sin(t)) for e, t in ((-0.5, a - 0.07), (0.5, a - 0.07), (0.5, a + 0.07), (-0.5, a + 0.07))]
                    b.solid('HUB_wheel_lit__Glow_ffe2b4', [f], (0, R * math.cos(a), R * math.sin(a)))
    for k in range(6):
        a = math.pi / 3 * k
        for q in (-1.2, 1.2):
            beam(b, 'HUB_wheel_spoke__Metal_9aa2a8', (q, 6 * math.cos(a), 6 * math.sin(a)), (q, (R - 3) * math.cos(a), (R - 3) * math.sin(a)), 1.1)
    o = At(b, 0, 0, 0, 90)
    tube(o, f'HUB_wheel_hull__{HULL}', 0, 0, 7.5, [(-9, 0.7), (-7, 1), (7, 1), (9, 0.7), (13, 0.62)], 20)
    o = At(b, x, y, z, 90)
    tube(o, f'DECO_dock__{DARKHULL}', 0, 0, 4.0, [(9, 1), (60, 1)], 16)
    for k in range(5):
        tube(o, f'DECO_dock__{TRIM}', 0, 0, 4.25, [(18 + k * 9, 1), (19 + k * 9, 1)], 16)
    beam(b, f'DECO_dock__{STEEL}', (-122, 27, 46), (-96, -2, 38), 3.2)
    beam(b, f'DECO_dock__{STEEL}', (-136, 27, 46), (-100, -6, 20), 2.2)


def modules(b, S):
    """Cylinders along the south-eastern sides, joined by necks, lit ports in rows; the tower over the deck."""
    for x, z, yaw, long, r, y in ((126, -6, 0, 44, 7.5, 2), (60, -126, 60, 40, 7, 0), (-66, -122, 120, 46, 7.5, 1)):
        o = At(b, x, y, z, yaw)
        h = long / 2
        tube(o, f'DECO_module__{HULL}', 0, 0, r, [(-h - 3, 0.45), (-h, 0.95), (-h + 1.5, 1), (h - 1.5, 1), (h, 0.95), (h + 3, 0.45)], 24)
        for e in (-h * 0.6, 0, h * 0.6):
            tube(o, f'DECO_module__{DARKHULL}', 0, 0, r * 1.035, [(e - 1.1, 1), (e + 1.1, 1)], 24)
        tube(o, f'DECO_module__{TRIM}', 0, 0, r * 1.02, [(h * 0.3 - 0.5, 1), (h * 0.3 + 0.5, 1)], 24)
        for q in (-1, 1):
            for i in range(7):
                e = -h * 0.82 + i * h * 0.27
                box(o, 'DECO_lit__Glow_ffe2b4', q * r * 0.985, 0.6, e, 0.3, 1.1, 1.7, bottom=True)
        box(o, f'DECO_module__{STEEL}', 0, r * 0.95, 0, 3, 2.2, long * 0.5, bottom=True)
        box(o, 'DECO_lit__Glow_ff4a30', 0, r + 1.3, 0, 0.7, 0.7, 0.7, bottom=True)
    # the control tower, close by the rim
    o = At(b, 104, 0, -62, 120.6)
    box(o, f'DECO_tower__{DARKHULL}', 0, -8, 4, 15, 20, 13, taper=0.12)
    box(o, f'DECO_tower__{HULL}', 0, 12, 4, 12, 8, 10, taper=-0.16)
    for q in (-1, 1):
        S.face(o, 'DECO_cityshops__Shop', q * 3.2, 14.4, -1.75, 6.2, 3.6, out=-1)
    box(o, f'DECO_tower__{DARKHULL}', 0, 20, 4, 15, 1.2, 13, bottom=True)
    box(o, f'DECO_tower__{TRIM}', 0, 11.2, 4, 13.6, 0.8, 11.6, bottom=True)
    mast(o, f'DECO_tower__{STEEL}', 0, 4, 21, 35, 1.8, 2.8, 0.3)
    box(o, 'DECO_lit__Glow_ff4a30', 0, 35, 4, 1, 1, 1, bottom=True)


def wing(b, x, z, q):
    """Solar wings on a lattice arm."""
    o = At(b, x, 6, z, 0)
    for e in (-1, 1):
        beam(o, f'DECO_arm__{STEEL}', (e, 0, 36), (e, 0, -30), 0.4)
        beam(o, f'DECO_arm__{STEEL}', (e, 2, 36), (e, 2, -30), 0.4)
    for k in range(11):
        zz = 36 - k * 6.6
        beam(o, f'DECO_arm__{STEEL}', (-1, 0, zz), (1, 2, zz - 3), 0.24)
        beam(o, f'DECO_arm__{STEEL}', (1, 0, zz - 3), (-1, 2, zz - 6), 0.24)
    tilt = math.radians(38)
    for k in range(3):
        zz = 18 - k * 21
        for s in (-1, 1):
            at = lambda a, c: (s * (4 + a), 1 + c * math.sin(tilt), zz + c * math.cos(tilt))
            long, wide = 62, 15
            A = [[at(0, -wide / 2), at(long, -wide / 2)], [at(0, wide / 2), at(long, wide / 2)]]
            for back in (-9, 11):
                o.sheet('DECO_wings__Solar', A, [[(0, 0), (long / 1.55, 0)], [(0, wide / 1.55), (long / 1.55, wide / 1.55)]], (s * 30, back, zz))
            for c in (-wide / 2, wide / 2):
                beam(o, 'DECO_arm__Metal_c9d0d5', at(0, c), at(long, c), 0.34)
            for a in (0, long / 3, 2 * long / 3, long):
                beam(o, 'DECO_arm__Metal_c9d0d5', at(a, -wide / 2), at(a, wide / 2), 0.34)
            beam(o, f'DECO_arm__{STEEL}', (0, 1, zz), at(0, 0), 0.8)


def dish(b, x, z):
    b.lathe(f'DECO_dish__{DARKHULL}', x, -8, z, [(5, 0), (5, 9), (3, 11), (1.6, 12), (1.6, 19), (0, 19)], 16)
    at, n = (x, 15, z), 24
    way = mathutils.Vector((0.5, 0.62, 0.6)).normalized()
    u = way.cross(mathutils.Vector((0, 1, 0))).normalized()
    v = way.cross(u)
    rows = []
    for r, h in ((0, 0), (4, 0.6), (8, 2.4), (11, 4.8), (11.3, 5.4)):
        rows.append([tuple(mathutils.Vector(at) + way * h + (u * math.cos(2 * math.pi * i / n) + v * math.sin(2 * math.pi * i / n)) * r) for i in range(n)])
    focus = mathutils.Vector(at) + way * 11
    for lo, hi in zip(rows, rows[1:]):
        for i in range(n):
            f = [lo[i], hi[i], hi[(i + 1) % n], lo[(i + 1) % n]] if lo[0] != lo[1] else [lo[i], hi[i], hi[(i + 1) % n]]
            b.solid(f'DECO_dish__{HULL}', [f], tuple(focus + way * 30))
            b.solid(f'DECO_dish__{STEEL}', [f], tuple(mathutils.Vector(at) + way * 3.2))
    for i in range(3):
        beam(b, f'DECO_dish__{STEEL}', rows[3][i * 8], tuple(focus), 0.3)
    b.ball(f'DECO_dish__{TRIM}', *focus, 1.1, 12)


def freighter(b, x, z, yaw):
    """A hauler that waits off the deck: cab, spine, boxes, engines."""
    o = At(b, x, 12, z, yaw)
    loft(o, f'DECO_hauler__{HULL}', [(30, 1.2, 0.9, 0), (26, 3.4, 2.4, 0.3), (18, 4.2, 3.4, 0.6), (13, 3.6, 3.2, 0.6)])
    box(o, 'DECO_lit__Glow_ffe2b4', 0, 1.4, 25.6, 4.4, 0.7, 1.2, bottom=True)
    box(o, f'DECO_hauler__{DARKHULL}', 0, -0.8, -6, 2.4, 2.4, 40, bottom=True)
    for k in range(4):
        for q in (-1, 1):
            for u in (-1, 1):
                box(o, 'DECO_hauler__' + ('Corrugated_b5682f', 'Corrugated_5b7f8f', 'Corrugated_a9adb0')[(k + q + u) % 3], q * 2.8, 0.4 + u * 2.7 - 2.2, 8 - k * 8, 4.6, 4.6, 7.4, bottom=True)
    for q in (-1, 1):
        for u in (-1, 1):
            tube(o, f'DECO_hauler__{DARKHULL}', q * 3.2, 0.4 + u * 2.6, 2.3, [(-24, 0.7), (-27, 1), (-31, 0.8), (-34, 1.1)], 14)
            tube(o, 'DECO_lit__Glow_7fb8ff', q * 3.2, 0.4 + u * 2.6, 2.0, [(-33.8, 1), (-33.9, 1)], 14)


def beacon(b, x, z, yaw):
    """A mooring mast: r 1.5."""
    hit_round(b, x, z, 1.5, 'Glow_ff8a30')
    b.lathe(f'SOLID_obst_mast__{DARKHULL}', x, 0, z, [(1.5, -0.1), (1.5, 0.6), (1.2, 0.9), (0.75, 1.0)], 16)
    b.lathe(f'SOLID_obst_mast__{HULL}', x, 0, z, [(0.75, 0.9), (0.66, 4.6), (1.0, 4.9), (1.0, 5.9), (0.5, 6.4), (0, 6.4)], 16)
    for k in range(3):
        b.lathe('DECO_obst_band__' + (TRIM if k != 1 else DARK), x, 1.5 + k * 0.8, z, [(0.78, 0), (0.77, 0.55)], 16)
    b.lathe('DECO_obst_lit__Glow_ff8a30', x, 5.05, z, [(1.03, 0), (1.03, 0.6)], 16)
    for i in range(4):
        a = math.radians(yaw + 90 * i)
        beam(b, f'SOLID_obst_mast__{STEEL}', (x + 1.3 * math.cos(a), 0.6, z + 1.3 * math.sin(a)), (x + 0.6 * math.cos(a), 2.6, z + 0.6 * math.sin(a)), 0.28)


def drone(b, n, r):
    """A hauling drone: a tank in a ring of thrusters, r from its middle to its rim, hovering a hand over the deck."""
    b.hub(f'pod{n}', 0, 0, 0)
    P = f'HUB_pod{n}_'
    k = r / 2.6
    at = lambda prof: [(a * k, u * k) for a, u in prof]
    b.lathe(P + f'hull__{HULL}', 0, 0, 0, at([(0, 0.5), (1.3, 0.6), (1.75, 1.2), (1.8, 2.4), (1.5, 3.2), (0.8, 3.7), (0, 3.8)]), 18)
    b.lathe(P + f'hull__{TRIM}', 0, 0, 0, at([(1.84, 1.55), (1.84, 2.0)]), 18)
    b.lathe(P + f'dark__{DARKHULL}', 0, 0, 0, at([(1.7, 0.75), (2.5, 0.55), (2.6, 0.8), (2.6, 1.25), (2.45, 1.45), (1.7, 1.3)]), 18)
    b.lathe(P + 'lit__Glow_ff8a30', 0, 0, 0, at([(2.62, 0.95), (2.62, 1.1)]), 18)
    b.lathe(P + 'lit__Glow_ff8a30', 0, 0, 0, [(r + 0.35, 0.05), (r + 0.35, 0.06), (r + 0.55, 0.06), (r + 0.55, 0.05)], 32)
    for i in range(4):
        a = math.pi / 4 + i * math.pi / 2
        x, z = 2.05 * k * math.cos(a), 2.05 * k * math.sin(a)
        b.cylinder(P + f'dark__{DARK}', x, 0.3 * k, z, 0.42 * k, 0.5 * k, 10, 0.3 * k)
        b.cylinder(P + 'lit__Glow_7fb8ff', x, 0.26 * k, z, 0.34 * k, 0.05, 10)
    for q in (-1, 1):
        b.box(P + 'lit__Glow_ffeed8', q * 0.55 * k, 2.55 * k, 1.66 * k, 0.5 * k, 0.28 * k, 0.16, bottom=True)
    b.cylinder(P + f'dark__{DARK}', 0, 3.7 * k, 0, 0.5 * k, 0.5 * k, 10)
    b.box(P + 'lit__Glow_ff4a30', 0, 4.2 * k, 0, 0.3, 0.3, 0.3)


MAPS = dict(tron_sky=sky, tron_city=city, tron_caldera=caldera, tron_orbit=orbit)
