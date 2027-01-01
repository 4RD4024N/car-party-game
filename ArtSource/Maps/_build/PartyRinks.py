"""What stands round car bowling's lanes and car curling's sheet. The lanes, the ice, the pins and every collider are the modes' own
(BowlingMode.Arena.cs, CurlingMode.Arena.cs): here is only what is seen past them."""
import math
from SumoPlaces import At, box, smooth, fbm, lerp_
from SumoTower import beam
from PartyKit import *

# --- the bowling hall: a nineteen-seventies alley, its stripes running round the walls and over the pins -----------------------------

PITCH, HALF, SIDE, BACK, FRONT, HIGH = 12.0, 96.0, 124.0, -67.0, 62.0, 21.0
STRIPES = (('Paint_d9642e', 1.5), ('Paint_e6a53a', 1.1), ('Paint_efe2c4', 0.7), ('Paint_2f8f8a', 1.1))
WALNUT, OAK, TEAL = 'Wood_6b3f26', 'Wood_a8703f', 'Plaster_1f4a52'


def hall(b):
    floor = -0.03
    for q in (-1, 1):
        x0, x1 = sorted((q * (HALF + 1.1), q * SIDE))
        b.box('DECO_paintfloor__Screed_4c4048', (x0 + x1) / 2, floor - 0.1, (BACK + FRONT) / 2, x1 - x0, 0.1, FRONT - BACK, bottom=True)
    b.box('DECO_paintfloor__Screed_4c4048', 0, floor - 0.1, (BACK - 51.1) / 2, 2 * HALF + 2.2, 0.1, -51.1 - BACK, bottom=True)
    # the stripes laid in the floor turn the corner behind the approach
    at = 0.0
    for colour, w in STRIPES:
        for q in (-1, 1):
            b.box('DECO_paintstripe__Screed_' + colour[6:], q * (HALF + 3.0 + at + w / 2), floor, (FRONT - 54.4 - at - w / 2) / 2, w, 0.02, FRONT + 54.4 + at + w / 2, bottom=True)
        b.box('DECO_paintstripe__Screed_' + colour[6:], 0, floor, -54.4 - at - w / 2, 2 * (HALF + 3.0 + at), 0.02, w, bottom=True)
        at += w + 0.12

    # side walls: slats of walnut, a lit shelf, teal above with the stripes
    def wall(o, long, lit):
        """Drawn along x with its face to +z."""
        n = round(long / 1.1)
        box(o, 'DECO_wall__' + 'Wood_4a2c1d', 0, 0, -0.5, long, 6.2, 0.6, bottom=True)
        for k in range(n):
            box(o, 'DECO_slat__' + WALNUT, -long / 2 + (k + 0.5) * long / n, 0.5, -0.12, long / n * 0.68, 5.5, 0.22, bottom=True)
        box(o, 'DECO_wall__' + OAK, 0, 0, -0.05, long, 0.5, 0.45, bottom=True)
        box(o, 'DECO_wall__' + OAK, 0, 6.1, 0.05, long, 0.35, 0.9, bottom=True)
        box(o, 'DECO_ceilingglow__Glow_ffc98a', 0, 6.47, 0.0, long, 0.16, 0.3, bottom=True)
        box(o, 'DECO_wall__' + TEAL, 0, 6.4, -0.5, long, HIGH - 6.4, 0.5, bottom=True)
        up = 9.0
        for colour, w in STRIPES[::-1]:
            box(o, 'DECO_wallstripe__' + colour, 0, up, -0.24, long, w, 0.12, bottom=True)
            up += w + 0.14
        for k in range(round(long / 24)):
            x = -long / 2 + (k + 0.5) * long / round(long / 24)
            # round lamps on the wall, a bowling ball's three holes in each
            for e in (0,):
                disc(o, 'DECO_disc__Paint_efe2c4', x, 11.6, 0.0, 2.7, 0.3)
                disc(o, 'DECO_disc__Paint_' + ('d9642e' if k % 2 else '2f8f8a'), x, 11.6, 0.14, 2.35, 0.3)
                for hx, hy in ((-0.5, 0.75), (0.45, 0.95), (0.15, 0.0)):
                    disc(o, 'DECO_disc__Paint_26282b', x + hx, 11.6 + hy, 0.24, 0.3, 0.3, 14)
    length = FRONT - BACK
    wall(At(b, -SIDE, 0, (FRONT + BACK) / 2, 90), length, True)
    wall(At(b, SIDE, 0, (FRONT + BACK) / 2, -90), length, True)
    wall(At(b, 0, 0, BACK, 0), 2 * SIDE, True)

    # over the pins: the stripes again, in arches, a star and a pin between two lanes at a time
    over = At(b, 0, 0, 49.5, 180)
    box(over, 'DECO_wall__' + TEAL, 0, 0, -1.2, 2 * SIDE, HIGH, 0.6, bottom=True)
    for q in (-1, 1):
        box(over, 'DECO_wall__' + WALNUT, q * (HALF + (SIDE - HALF) / 2 + 0.6), 0, -0.8, SIDE - HALF - 1.2, 11.0, 0.4, bottom=True)
        box(over, 'DECO_wall__' + OAK, q * (HALF + (SIDE - HALF) / 2 + 0.6), 11, -0.7, SIDE - HALF - 1.2, 0.4, 0.8, bottom=True)
    for k in range(8):
        x = (k - 3.5) * 2 * PITCH
        r = 10.6
        for colour, w in STRIPES:
            arch(over, 'DECO_wallstripe__' + colour, x, 9.9, -0.84, r - w, r, 0.16)
            r -= w + 0.14
        if k % 2:
            pin_sign(over, x, 11.3)
        else:
            star(over, x, 14.0, 3.0)
        disc(over, 'DECO_ceilingglow__Glow_ffe2b0', x + PITCH, 18.3, -0.75, 0.55, 0.3, 18)

    # the ceiling: dark boards, walnut beams over the walls between lanes, lights set in rows down every lane
    b.box('DECO_ceiling__Wood_33241c', 0, HIGH, (BACK + FRONT) / 2, 2 * SIDE, 0.5, FRONT - BACK, bottom=True)
    for k in range(-8, 9):
        b.box('DECO_ceilingbeam__' + WALNUT, k * PITCH, HIGH - 1.5, (BACK + FRONT) / 2, 1.0, 1.5, FRONT - BACK, bottom=True)
    for k in range(-10, 10):
        x = (k + 0.5) * PITCH
        for i in range(8):
            z = -58 + i * 14.5
            b.box('DECO_ceilingpan__Paint_efe2c4', x, HIGH - 0.62, z, 4.2, 0.62, 7.0, bottom=True)
            b.box('DECO_ceilingglow__Glow_fff0c8', x, HIGH - 0.7, z, 3.6, 0.1, 6.4, bottom=True)
    for z in (-51, -22, 7, 36):
        b.box('DECO_ceilingbeam__Metal_34393d', 0, HIGH - 2.3, z, 2 * SIDE, 0.8, 0.8, bottom=True)

    # behind the approach: booths, and a bar between them
    for k in range(-9, 10):
        if abs(k) > 1:
            booth(b, k * 11.0, -62.5, 'Fabric_b5432f' if k % 2 else 'Fabric_2f7d78')
    bar(b, 0, -62.5)
    for q in (-1, 1):
        for i, z in enumerate((-46, -14, 22, 50)):
            booth(b, q * 119.3, z, 'Fabric_b5432f' if i % 2 else 'Fabric_2f7d78', 90 * q)
    for x, z in ((-70, -45), (0, -45), (70, -45), (-70, 20), (70, 20), (0, 20)):
        b.lamp(x, 15, z, 'FFE2B8', 260, 60)
    b.air = dict(style='Indoor', sun=[62, 24, 0], sunColour='FFE6C4', sunPower=1.05, fog='4A3A34', haze=0.0006, sky='2A2226', above='8C7C74', side='8A6E5E', under='5E4636', reach=170)


def disc(o, part, x, y, z, r, d, n=32):
    """A flat round plate on a wall that looks along +z."""
    ring = [(r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n)) for k in range(n)]
    face = [(x + a, y + c, z + d) for a, c in ring]
    o.solid(part, [face] + [[(x + a[0], y + a[1], z), (x + c[0], y + c[1], z), (x + c[0], y + c[1], z + d), (x + a[0], y + a[1], z + d)] for a, c in zip(ring, ring[1:] + ring[:1])], (x, y, z))


def arch(o, part, x, y, z, r0, r1, d, n=20):
    P = lambda r, k, w: (x + r * math.cos(math.pi * k / n), y + r * math.sin(math.pi * k / n), z + w)
    for k in range(n):
        o.solid(part, [[P(r0, k, d), P(r1, k, d), P(r1, k + 1, d), P(r0, k + 1, d)], [P(r1, k, 0), P(r1, k + 1, 0), P(r1, k + 1, d), P(r1, k, d)],
                       [P(r0, k, 0), P(r0, k + 1, 0), P(r0, k + 1, d), P(r0, k, d)]], P((r0 + r1) / 2, k + 0.5, -0.1))


def star(o, x, y, r):
    z = -0.84
    pts = [(x + (r if k % 2 == 0 else r * 0.36) * math.sin(math.pi * k / 4), y + (r if k % 2 == 0 else r * 0.36) * math.cos(math.pi * k / 4), z + 0.05) for k in range(8)]
    for a, c in zip(pts, pts[1:] + pts[:1]):
        o.solid('DECO_sign__Paint_efe2c4', [[a, c, (x, y, z + 0.5)]], (x, y, z - 1))


def pin_sign(o, x, y):
    """A pin in relief, two red rings round its neck."""
    line = [(0, 0.62), (0.9, 0.98), (1.9, 1.12), (2.9, 0.92), (3.9, 0.5), (4.5, 0.42), (5.2, 0.6), (5.7, 0.56), (6.05, 0.3), (6.15, 0.0)]
    z = -0.84
    for (h0, r0), (h1, r1) in zip(line, line[1:]):
        part = 'DECO_sign__Paint_' + ('c23a2c' if 3.9 <= h0 < 4.5 else 'f2eee2')
        o.solid(part, [[(x - r0, y + h0, z), (x, y + h0, z + r0 * 0.7), (x, y + h1, z + r1 * 0.7), (x - r1, y + h1, z)],
                       [(x, y + h0, z + r0 * 0.7), (x + r0, y + h0, z), (x + r1, y + h1, z), (x, y + h1, z + r1 * 0.7)]], (x, y + (h0 + h1) / 2, z - 2))


def booth(b, x, z, cloth, yaw=0.0):
    """A table between two padded benches, their backs to the neighbours; a lamp over it."""
    o = At(b, x, 0, z, yaw)
    for q in (-1, 1):
        box(o, 'DECO_booth__' + WALNUT, q * 3.6, 0, 0, 2.6, 0.9, 6.0, bottom=True)
        box(o, 'DECO_booth__' + cloth, q * 3.5, 0.9, 0, 2.5, 0.5, 5.8, bottom=True, taper=0.06)
        box(o, 'DECO_booth__' + cloth, q * 4.7, 1.2, 0, 0.6, 2.3, 5.8, bottom=True, taper=0.1)
        box(o, 'DECO_booth__' + OAK, q * 5.0, 0, 0, 0.35, 3.8, 6.2, bottom=True)
    box(o, 'DECO_booth__' + OAK, 0, 1.9, 0, 3.0, 0.25, 5.2, bottom=True)
    box(o, 'DECO_booth__Metal_34393d', 0, 0, 0, 0.6, 1.9, 0.6, bottom=True)


def bar(b, x, z):
    o = At(b, x, 0, z, 0)
    tin = lambda part, a, y, c, r, h, n, top=None: b.cylinder(part, x + a, y, z + c, r, h, n, top)
    box(o, 'DECO_bar__' + WALNUT, 0, 0, 2.0, 26, 2.7, 1.8, bottom=True)
    box(o, 'DECO_bar__' + OAK, 0, 2.7, 2.1, 27, 0.3, 2.4, bottom=True)
    for k in range(9):
        tin('DECO_bar__Metal_8b9296', -12 + k * 3, 0, 4.6, 0.16, 1.7, 8)
        tin('DECO_bar__Fabric_b5432f', -12 + k * 3, 1.7, 4.6, 0.75, 0.35, 14)
    for s in range(3):
        box(o, 'DECO_bar__' + OAK, 0, 2.2 + s * 1.9, -3.4, 25, 0.22, 1.3, bottom=True)
        box(o, 'DECO_ceilingglow__Glow_ffc98a', 0, 2.42 + s * 1.9, -3.9, 24.6, 0.12, 0.2, bottom=True)
        for k in range(36):
            c = ('Glass_2f4a58', 'Paint_7a3b2c', 'Paint_c98a2b', 'Paint_3f6a44')[(k * 7 + s * 3) % 4]
            tin('DECO_bottle__' + c, -12 + k * 0.68, 2.42 + s * 1.9, -3.2, 0.2, 0.95 + 0.2 * ((k * 5) % 3), 6, 0.08)


# --- the curling valley: the sheet in the snow above a village, mountains all round -------------------------------------------------

DECK = -0.9


def valley_height(x, z):
    ax = abs(x)
    flat = max(0.0, ax - 47, -78 - z)
    n = fbm(x, z, 60, 4)
    fine = fbm(x, z, 17, 9)
    left = x < 0
    # the slopes: up at once to the east, a shelf with the village to the west
    rise = 0.42 * max(0, flat - 8) if not left else 0.1 * max(0, flat - 4) + 0.62 * max(0, flat - 105)
    y = DECK + rise * (0.7 + 0.75 * n) + (fine - 0.45) * 3.2 * smooth(6, 40, flat) + 62 * smooth(120, 330, flat) * (0.25 + n)
    # a gorge past the back of the sheet, where what slides off is gone; the coach's shelf on its far side
    far = smooth(77.5, 82, z)
    bank = smooth(99, 105.5, z + 5 * (fbm(x, 0, 30, 5) - 0.5) * smooth(20, 40, ax))
    beyond = -5.9 + 0.55 * max(0, z - 122) * (0.55 + n) + (fine - 0.45) * 4 * smooth(124, 150, z) + 0.3 * max(0, ax - 24)
    gorge = -27 + 3 * fine
    past = lerp_(gorge, max(beyond, -5.9), bank)
    return lerp_(y, past if z < 135 else max(past, y * smooth(135, 210, z)), far)


def valley(b):
    b.land(valley_height, 'Snow_eef3f8', 360, 3.2, steep='Cliff_7f8790', steep_at=0.74, lines=[q * d for q in (-1, 1) for d in (47.0, 24.0)])
    rnd = b.random
    # the village on its shelf: a street of chalets, a church
    spots = []
    for row, (x, n) in enumerate(((-72, 7), (-93, 8), (-118, 7))):
        for k in range(n):
            p = (x + rnd.uniform(-3, 3), -66 + k * 21 + row * 7 + rnd.uniform(-3, 3))
            if p[1] > 72:
                continue
            spots.append(p)
            chalet(b, p[0], valley_height(*p), p[1], 90 + rnd.uniform(-14, 14), rnd.uniform(0.9, 1.15), rnd)
    cx, cz = -104, 84 - 14
    church(b, -140, valley_height(-140, 18), 18)
    # the lodge behind the bench, and two huts up the slope
    chalet(b, 0, valley_height(0, -98), -98, 0, 1.9, rnd)
    chalet(b, 78, valley_height(78, 30), 30, -80, 1.0, rnd)
    chalet(b, 92, valley_height(92, -34), -34, -100, 1.1, rnd)
    for q in (-1, 1):
        for z in (-46, -4, 74):
            lamp_mast(b, q * (23 if z < 0 else 33), z, 13, 90 * -q, y=DECK)
    pines = ['Art/Drift/PassGenerated/Vegetation/Pine0', 'Art/Drift/PassGenerated/Vegetation/Pine1', 'Art/Drift/PassGenerated/Vegetation/Pine2']
    clear = [(x, z, 13) for x, z in spots] + [(0, -98, 24), (78, 30, 14), (92, -34, 14), (-140, 18, 17)]
    steep = lambda x, z: math.hypot(valley_height(x + 1.5, z) - valley_height(x - 1.5, z), valley_height(x, z + 1.5) - valley_height(x, z - 1.5)) / 3
    wild = lambda x, z: (abs(x) > 50 or z < -84 or z > 124) and not (77 < z < 124)
    b.scatter(pines, 70, lambda x, z: wild(x, z) and x > 0 and steep(x, z) < 2, valley_height, 6, (4.0, 7.5), 150, clear=clear)
    b.scatter(pines, 80, lambda x, z: wild(x, z) and steep(x, z) < 2 and math.hypot(x, z) > 120, valley_height, 9, (5.5, 10.0), 250, clear=clear)
    # boulders with snow on them along the gorge
    for k in range(16):
        x = rnd.uniform(-60, 60)
        z = 75.5 if k % 2 else 107
        if abs(x) < (17 if k % 2 else 15):
            continue
        stone(b, 'DECO_rocks__Cliff_7f8790_capeef3f8', x, valley_height(x, z) - 0.3, z, rnd.uniform(1.2, 2.6), 0.7, k)
    b.air = dict(style='GoldenHour', sun=[24, 232, 0], sunColour='FFD9B0', sunPower=1.5, fog='B7C6DB', haze=0.0012, sky='3F7FC4', above='8DA9D0', side='AFBBD0', under='8792A8', reach=420)


def chalet(b, x, y, z, yaw, s, rnd):
    """Stone below, dark timber above, a deep roof under snow, lit windows and a balcony. Its front looks along +z."""
    o = At(b, x, y, z, yaw)
    w, d, lo, up, roof = 9 * s, 10 * s, 3 * s, 3.1 * s, 3.1 * s
    wood = rnd.choice(('Wood_6e452c', 'Wood_5a3826', 'Wood_7d5233'))
    box(o, 'DECO_chalet__Plaster_d8cfbf', 0, -2.5, 0, w, lo + 2.5, d, bottom=True)
    box(o, 'DECO_chalet__Stone_8a857b', 0, -2.5, 0, w + 0.3, 3.3, d + 0.3, bottom=True)
    box(o, 'DECO_chalet__' + wood, 0, lo, 0, w + 0.5, up, d + 0.5, bottom=True)
    top = lo + up
    for e in (-1, 1):
        o.solid('DECO_chalet__' + wood, [[(-w / 2 - 0.25, top, e * (d / 2 + 0.25)), (w / 2 + 0.25, top, e * (d / 2 + 0.25)), (0, top + roof, e * (d / 2 + 0.25))]], (0, top + 1, 0))
        # roof and the snow on it, each a slab
        slope = math.hypot(w / 2, roof)
        for part, lift, thick, out in (('DECO_chaletroof__Wood_4a3022', 0.0, 0.22, 1.5), ('DECO_chaletsnow__Snow_f2f6fa', 0.22, 0.55, 1.35)):
            n = (e * roof / slope, w / 2 / slope)
            ridge, eave = (0.0, top + roof), (e * (w / 2 + out), top - roof * out / (w / 2))
            A = [(p[0] + n[0] * h, p[1] + n[1] * h) for h in (lift, lift + thick) for p in (ridge, eave)]
            A = [A[0], A[1], A[3], A[2]]
            D = d / 2 + out
            F, B = [(a, c, D) for a, c in A], [(a, c, -D) for a, c in A]
            mid = (sum(a for a, _ in A) / 4, sum(c for _, c in A) / 4, 0)
            o.solid(part, [F, B] + [[F[k], F[(k + 1) % 4], B[(k + 1) % 4], B[k]] for k in range(4)], mid)
    for f in (1, -1):
        for e in (-1, 1):
            for h, high, lit in ((lo + 0.9 * s, 1.3 * s, rnd.random() < 0.75), (0.9 * s, 1.3 * s, rnd.random() < 0.6)):
                out = 0.28 if h > lo else 0.02
                X, Z = e * w * 0.25, f * (d / 2 + out)
                box(o, 'DECO_chalettrim__Paint_e9e2d2', X, h - 0.12, Z, 1.5 * s, high + 0.24, 0.16, bottom=True)
                box(o, 'DECO_chaletglow__Glow_ffc978' if lit else 'DECO_chalettrim__Glass_2b3f4a', X, h, Z + f * 0.06, 1.24 * s, high, 0.14, bottom=True)
                for g in (-1, 1):
                    box(o, 'DECO_chalettrim__Paint_' + ('8f3a2c' if wood != 'Wood_5a3826' else '3f6a4c'), X + g * 1.08 * s, h - 0.05, Z + f * 0.05, 0.56 * s, high + 0.1, 0.12, bottom=True)
    box(o, 'DECO_chalet__' + wood, 0, lo - 0.1, d / 2 + 0.9, w + 0.5, 0.24, 1.7, bottom=True)
    box(o, 'DECO_chalet__' + wood, 0, lo + 0.95, d / 2 + 1.65, w + 0.5, 0.2, 0.2, bottom=True)
    for k in range(9):
        box(o, 'DECO_chalet__' + wood, -w / 2 + k * w / 8, lo + 0.1, d / 2 + 1.65, 0.3, 0.9, 0.14, bottom=True)
    box(o, 'DECO_chalettrim__Wood_3c271b', 0, 0, d / 2 + 0.05, 1.3 * s, 2.2 * s, 0.2, bottom=True)
    box(o, 'DECO_chalet__Stone_8a857b', w * 0.26, top, -d * 0.2, 1.1 * s, roof + 1.0, 1.1 * s, bottom=True)
    box(o, 'DECO_chaletsnow__Snow_f2f6fa', w * 0.26, top + roof + 1.0, -d * 0.2, 1.3 * s, 0.35, 1.3 * s, bottom=True)


def church(b, x, y, z):
    o = At(b, x, y, z, 90)
    box(o, 'DECO_chalet__Plaster_e6dfd0', 0, -3, -9, 11, 11, 20, bottom=True)
    b.gable('DECO_chaletsnow__Snow_f2f6fa', x - 9, y + 8, z, 11, 7, 20, 90, 0.9)
    for e in (1, -19):
        o.solid('DECO_chalet__Plaster_e6dfd0', [[(-5.5, 8, e), (5.5, 8, e), (0, 15, e)]], (0, 9, -9))
    box(o, 'DECO_chalet__Plaster_e6dfd0', 0, -3, 3.5, 6, 21, 6, bottom=True)
    box(o, 'DECO_chalet__Stone_8a857b', 0, 17.6, 3.5, 6.7, 0.6, 6.7, bottom=True)
    tip = (0, 31, 3.5)
    c = [(-3.3, 18.2, 0.2), (3.3, 18.2, 0.2), (3.3, 18.2, 6.8), (-3.3, 18.2, 6.8)]
    o.solid('DECO_chaletroof__Roof_7d4534', [[c[k], c[(k + 1) % 4], tip] for k in range(4)], (0, 20, 3.5))
    for e in (-1, 1):
        box(o, 'DECO_chaletglow__Glow_ffc978', e * 1.2, 12.5, 6.5, 1.1, 2.8, 0.2, bottom=True)
        for k in range(3):
            for q in (-1, 1):
                box(o, 'DECO_chaletglow__Glow_ffc978', q * 5.5, 2.2, -4 - k * 5.5, 0.2, 3.4, 1.3, bottom=True)


MAPS = {'bowling_hall': hall, 'curling_valley': valley}
