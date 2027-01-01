"""Demolition derby's places: a county speedway's clay bowl at dusk, a farm's figure-eight after the rain, and an old amphitheatre's sand.
Their play shapes are the mode's (DerbyMode.cs: an oval of 50 by 34 m; DerbyFarmEightLayout.cs; the arena's spina and lifts in
DerbyMode.Arena.DerbyColosseum.cs): change them there and here together."""
import math
from SumoPlaces import At, box, loft, tube, panel, smooth, fbm, sea, dashes
from SumoTower import beam, mast, strip, rect
from SumoKit import walk, moved, inside
from PartyKit import *

A, B = 50.0, 34.0
WIRE = 'Art/TrackKit/Materials/M_Kit_Fence'
TS = 'Art/Trackside/Prefabs/'
LEAVES = ['Art/Flora/StreetTree_Round', 'Art/Flora/StreetTree_Tall', 'Art/Flora/Bush_Wide']


def oval(k, n, off=0.0, a=A, c=B):
    """n points of the oval k times the base one, off metres further out, and the normals away from its middle."""
    line, out = [], []
    for i in range(n):
        t = 2 * math.pi * i / n
        x, z = a * k * math.cos(t), c * k * math.sin(t)
        nx, nz = math.cos(t) / (a * k), math.sin(t) / (c * k)
        d = math.hypot(nx, nz)
        line.append((x + nx / d * off, z + nz / d * off))
        out.append((nx / d, nz / d))
    return line, out


def share(x, z, a=A, c=B):
    """1 on the oval, 0 in its middle."""
    return math.hypot(x / a, z / c)


def lid(b, x, z, y=16.0):
    b.box('COL_shut__none', 0, y, 0, x * 2, 2, z * 2, bottom=True)


def marquee(b, x, z, yaw, w, d, h=3.0, top='Fabric_d9d3c4', stripe=None, y=0.0):
    """A tent: four stout poles, walls on three sides, a hipped roof in panels."""
    o = At(b, x, y, z, yaw)
    for q in (-1, 1):
        for e in (-1, 1):
            box(o, 'DECO_tents__Wood_8a7152', q * w / 2, 0, e * d / 2, 0.16, h, 0.16)
    n = 6
    rise = min(w, d) * 0.42
    for q in (-1, 1):
        for k in range(n):
            p, r = -w / 2 - 0.3 + (w + 0.6) * k / n, -w / 2 - 0.3 + (w + 0.6) * (k + 1) / n
            ridge = lambda e: max(-w / 2 + d / 2, min(w / 2 - d / 2, e)) if w > d else 0
            m = stripe if stripe and k % 2 else top
            o.solid('DECO_tents__' + m, [[(p, h, q * (d / 2 + 0.3)), (r, h, q * (d / 2 + 0.3)), (ridge(r), h + rise, 0), (ridge(p), h + rise, 0)]], (0, h - 3, 0))
            o.solid('DECO_tents__' + m, [[(p, h - 0.5, q * (d / 2 + 0.3)), (r, h - 0.5, q * (d / 2 + 0.3)), (r, h, q * (d / 2 + 0.3)), (p, h, q * (d / 2 + 0.3))]], (0, h, 0))
    for q in (-1, 1):
        r = ridge(q * w)
        o.solid('DECO_tents__' + top, [[(q * (w / 2 + 0.3), h, -d / 2 - 0.3), (q * (w / 2 + 0.3), h, d / 2 + 0.3), (r, h + rise, 0)]], (0, h - 3, 0))
        box(o, 'DECO_tents__' + top, q * w / 2, 0.1, 0, 0.05, h - 0.1, d, bottom=True)
    box(o, 'DECO_tents__' + top, 0, 0.1, -d / 2, w, h - 0.1, 0.05, bottom=True)
    box(o, 'DECO_tents__Wood_7a5a3a', 0, 0, d / 2 - 0.6, w * 0.8, 1.0, 0.6)


def parked(b, x, z, yaw, colour, y=0.0, pick=False):
    """A car seen from far: body, cabin, wheels as one shadow."""
    o = At(b, x, y, z, yaw)
    box(o, 'DECO_parked__Paint_26282b', 0, 0, 0, 1.6, 0.5, 3.6)
    box(o, 'DECO_parked__' + colour, 0, 0.38, 0, 1.8, 0.5, 4.4, bottom=True, taper=0.03)
    e = 0.55 if pick else -0.25
    box(o, 'DECO_parked__Glass_2b3a44', 0, 0.88, e, 1.6, 0.52, 1.7 if pick else 2.4, taper=0.14)
    box(o, 'DECO_parked__' + colour, 0, 1.38, e, 1.36, 0.06, 1.4 if pick else 2.0)
    if pick:
        for q in (-1, 1):
            box(o, 'DECO_parked__' + colour, q * 0.85, 0.88, -1.3, 0.1, 0.34, 1.8)


PAINTS = ['Paint_8d2f2a', 'Paint_2f4f6b', 'Paint_c9c6bb', 'Paint_44484c', 'Paint_7d6a3e', 'Paint_3f5a48', 'Paint_9a9d9f', 'Paint_b5622f']


def round_bale(b, x, z, yaw, r=0.95, long=1.5, y=0.0, pre='SOLID', colour='Straw_c2a056'):
    o = At(b, x, y, z, yaw)
    n = 14
    ring = lambda e, k: [(k * r * math.cos(2 * math.pi * i / n), r * 0.97 + k * r * math.sin(2 * math.pi * i / n), e) for i in range(n)]
    for e0, k0, e1, k1 in ((-long / 2, 0.93, -long / 2 + 0.12, 1), (-long / 2 + 0.12, 1, long / 2 - 0.12, 1), (long / 2 - 0.12, 1, long / 2, 0.93)):
        P, Q = ring(e0, k0), ring(e1, k1)
        for i in range(n):
            o.solid(f'{pre}_bales__{colour}', [[P[i], P[(i + 1) % n], Q[(i + 1) % n], Q[i]]], (0, r, (e0 + e1) / 2))
    for e, s in ((-long / 2, 1), (long / 2, -1)):
        o.solid(f'{pre}_bales__Straw_a98743', [ring(e, 0.93)], (0, r, e + s))


def floodlight(b, x, z, aim, high=17.0, y=0.0, metal='Metal_5f686d', lit=(1, 0.86, 0.66), power=0.0):
    """A lattice mast with two banks of lamps, looking where aim says."""
    b.box('SOLID_mast__Concrete_9c9a92', x, y - 0.3, z, 2.4, 0.9, 2.4)
    mast(b, 'DECO_mast__' + metal, x, z, y + 0.5, y + high, 1.5, 2.1, 0.2)
    b.box('COL_mast__none', x, y, z, 1.6, high, 1.6)
    yaw = math.degrees(math.atan2(aim[0] - x, aim[1] - z))
    o = At(b, x, y + high, z, yaw)
    for r in range(3):
        box(o, 'DECO_mast__' + metal, 0, 0.2 + r * 1.15, 0, 6.0, 0.16, 0.4, bottom=True)
        for k in range(5):
            e = (k - 2) * 1.15
            box(o, f'DECO_mast__{DARK}', e, 0.1 + r * 1.15, 0.3, 0.9, 0.84, 0.35, bottom=True)
            box(o, 'DECO_lit__Glow_ffeccc_hot', e, 0.18 + r * 1.15, 0.5, 0.74, 0.68, 0.05, bottom=True)
    for q in (-1, 1):
        box(o, 'DECO_mast__' + metal, q * 1.4, -0.4, -0.1, 0.18, 3.6, 0.18)
    if power:
        b.lamp(x, y + high, z, lit, power, 62, math.degrees(math.atan2(high, math.dist((x, z), aim))), yaw, 74)


# --- the county fair's speedway ---------------------------------------------------------------------------------------------------

def fair(b):
    """The clay bowl, its wall and stands in the last light, the pits at the west gate, a fairground behind and farmland round it all."""
    b.material('Crowd', 'Art/Arenas/Party/M_CrowdFair')
    b.material('Mesh', WIRE)
    b.lay([dict(poly=oval(1.0, 90)[0], y=0)])

    def clay(x, z):
        s = share(x, z)
        a = math.atan2(z / B, x / A)
        y = 0.1 * fbm(x, z, 11, 2) + 1.5 * smooth(0.86, 1.06, s) - 1.5 * smooth(1.1, 1.3, s)
        groove = smooth(0.42, 0.52, s) * (1 - smooth(0.88, 0.95, s))
        y += groove * (0.035 * math.sin((s + 0.02 * fbm(x, z, 16, 5)) * 74) + 0.05 * fbm(math.cos(a) * 40, s * 90, 9, 7))
        return y

    def country(x, z):
        r = math.hypot(x, z)
        return -0.1 + 2.2 * fbm(x, z, 120, 3) * smooth(110, 220, r) + 46 * smooth(260, 640, r + 70 * fbm(x, z, 210, 8)) * (0.7 + 0.9 * fbm(x, z, 190, 5))

    # the groove is raced wet and dries outwards; loose dry crumbs lie along the wall
    b.material('Clay', 'Art/Arenas/Party/M_FairClay')
    blend_ground(b, 'Clay', clay, lambda x, z: share(x, z) * 42, lambda x, z: (share(x, z) - 0.975) * 42, lambda x, z: 1.16 - share(x, z), 62, 44, 1.3, 'FLOOR_Dirt_smooth_ground')

    def field(x, z, y, up):
        r = math.hypot(x, z)
        if share(x, z) < 1.75 and z > -70 or -150 < x < -56 and abs(z + 2) < 9 + fbm(x, z, 20) * 3:
            return 'Gravel_8f7654' if fbm(x, z, 17, 4) > -0.25 else 'Earth_7d5f42'
        if abs(z + 118 + 8 * math.sin(x / 90)) < 5 and abs(x) < 700:
            return 'Asphalt_4b4b4a'
        if r > 175:
            c, k = math.cos(0.35), math.sin(0.35)
            u, v = (x * c + z * k) / 95, (z * c - x * k) / 70
            i = int(math.floor(u)) * 7 + int(math.floor(v)) * 13 + int(math.floor(v)) % 3
            if r > 430 and fbm(x, z, 110, 14) > 0.05:
                return 'Turf_4a5a38'
            return [None, 'Straw_b89a56', 'Turf_6d7c42', 'Earth_7a5c40', None, 'Straw_c6ab66', 'Turf_5f7440'][i % 7]
        return 'Turf_7d8450' if fbm(x, z, 30, 9) > 0.15 else None
    b.land(country, 'Turf_6c7a45', 900, 6, hole=lambda x, z: share(x, z) < 1.1, paint=field)

    wall, out = oval(1.04, 76, 0.25)
    shutline = oval(1.04, 76, 0.1)[0]
    shut(b, shutline + shutline[:1], 0, 16)
    lid(b, A + 6, B + 6, 15.4)
    # cast pieces, a few painted; wire above them; old tyres along their foot
    for k in range(4):
        seg = oval(1.04, 76, 0.55)[0]
        seg = [seg[(k * 19 + i) % 76] for i in range(20)]
        parapet(b, seg, 1.2, 1.15, 0.6, 'Concrete_a7a49b_runs' if k % 2 else 'Concrete_9c9a92_runs', 'Paint_b23b2c' if k % 2 else 'Paint_dcd8cb', 4.4)
    rim = oval(1.04, 76, 0.75)[0]
    catch_fence(b, rim + rim[:1], 2.2, 3.4, 5.4)
    for k in range(76):
        if k % 19 in (3, 4, 5, 12, 13):
            p = oval(0.995, 76)[0][k]
            tyres(b, p[0], p[1], 2 + k % 2, 0.62, clay(*p) - 0.08)
    # what the mode drives round: four stacks of big tyres (DerbyMode's, two wrecks beside them)
    for x, z in ((-22, 0), (22, 0), (0, -14), (0, 14)):
        for k in range(3):
            b.lathe('SOLID_tyres__Paint_2b2c2e', x + 0.08 * (k - 1), clay(x, z) - 0.06 + k * 0.56, z, [(0.6, 0.05), (1.02, 0), (1.18, 0.12), (1.18, 0.44), (1.02, 0.56), (0.6, 0.5), (0.55, 0.28)], 18)
        b.lathe('DECO_tyreband__Paint_e0a92b', x, clay(x, z) + 1.14, z, [(1.1, 0), (1.21, 0.06), (1.21, 0.3), (1.1, 0.36)], 18)
    # the stands: two long ones that follow the bowl, a small one over the east bend
    for n0, n1, rows, y in ((10, 28, 13, 0), (48, 66, 13, 0), (70, 82, 7, 0)):
        line, away = oval(1.04, 76, 4.6)
        line, away = [line[i % 76] for i in range(n0, n1 + 1)], [away[i % 76] for i in range(n0, n1 + 1)]
        top, deep = terrace(b, line, away, rows, 0.5, 0.9, 2.3, 0, step='Concrete_8f8b81', seat='Wood_8b6a48', crowd=0.8, back='Corrugated_7b2f29' if rows > 9 else 'Corrugated_3f5f74')
        if rows < 9:
            continue
        # a roof on steel, cut in bays
        m = len(line) - 1
        at = lambda i, o, h: (line[i][0] + away[i][0] * o, h, line[i][1] + away[i][1] * o)
        for i in range(0, m + 1, 3):
            beam(b, 'DECO_roofsteel__Metal_5a4a40', at(i, deep - 0.3, 0), at(i, deep - 0.3, top + 5.2), 0.34)
            beam(b, 'DECO_roofsteel__Metal_5a4a40', at(i, deep - 0.3, top + 5.0), at(i, 2.4, top + 6.6), 0.3)
            beam(b, 'DECO_roofsteel__Metal_5a4a40', at(i, deep - 0.3, top + 2.4), at(i, 6.4, top + 6.0), 0.2)
        for i in range(m):
            for d0, d1, h0, h1 in ((deep + 0.8, 1.8, top + 5.1, top + 7.0),):
                f = [at(i, d0, h0), at(i + 1, d0, h0), at(i + 1, d1, h1), at(i, d1, h1)]
                b.solid('DECO_roof__Corrugated_8b3a30' if i // 3 % 2 else 'DECO_roof__Corrugated_9a8f80', [f], (f[0][0], -60, f[0][2]))
                b.solid('DECO_roof__Corrugated_6d5a4c', [[(p[0], p[1] - 0.12, p[2]) for p in f]], (f[0][0], 90, f[0][2]))
            f = [at(i, 1.8, top + 6.5), at(i + 1, 1.8, top + 6.5), at(i + 1, 1.8, top + 7.1), at(i, 1.8, top + 7.1)]
            b.solid('DECO_roof__Paint_d9d0b8', [f], at(i, 9, top + 6))
            # bulbs along its edge
            for t in (0.25, 0.75):
                p = [f[0][j] + (f[1][j] - f[0][j]) * t for j in range(3)]
                b.box('DECO_bulbs__Glow_ffd48a_hot', p[0], p[1] - 0.16, p[2], 0.2, 0.2, 0.2, bottom=True)
    for q in (-1, 1):
        for e in (-1, 1):
            floodlight(b, q * (A + 4), e * (B + 6), (-q * 4, 0), 18, 0, power=620)
    # the pits: the gate in the west bend, hulks in a row, lorries and tents
    for q in (-1, 1):
        b.box('DECO_gate__Concrete_9c9a92', -55.2, 0, q * 5.6, 1.5, 7.6, 1.5)
        b.box('DECO_gate__Paint_b23b2c', -55.2, 6.0, q * 5.6, 1.7, 1.0, 1.7, bottom=True)
    b.box('DECO_gate__Wood_6e5138', -55.2, 7.4, 0, 1.0, 1.7, 14, bottom=True)
    b.box('DECO_gate__Paint_dcd8cb', -54.6, 7.6, 0, 0.1, 1.3, 13, bottom=True)
    for k in range(9):
        b.box('DECO_bulbs__Glow_ffd48a_hot', -54.5, 9.1, -6 + k * 1.5, 0.24, 0.24, 0.24, bottom=True)
    for k in range(7):
        car_wreck(b, -66 - (k % 2) * 1.2, -16 - k * 3.4, 84 + 9 * fbm(k, 3, 1.3), PAINTS[(k * 3) % 8], 0, k, 'DECO')
    for k, (x, z, y) in enumerate(((-75, -20, 0), (-75.4, -20.3, 1.15), (-75, -25, 0), (-74.6, -25, 1.15), (-75, -25.4, 2.3), (-75.2, -30, 0))):
        car_wreck(b, x, z, 96 + k * 11, PAINTS[(k * 5 + 1) % 8], y, k + 9, 'DECO', wheels=False)
    b.prop(TS + 'TK_Transporters', -84, 0, 26, 95)
    b.prop(TS + 'TK_Service', -72, 0, 17, 90)
    b.prop(TS + 'TK_Stalls', 74, 0, 16, 250)
    b.prop(TS + 'TK_Stalls', 76, 0, -18, 285)
    b.prop(TS + 'TK_Tents', -98, 0, -8, 80)
    b.prop(TS + 'TK_Campsite', -110, 0, -44, 20)
    for x, z, yaw, w, d, m, s in ((62, 42, 220, 7, 5, 'Fabric_d9d3c4', 'Fabric_9c3a30'), (70, 36, 235, 7, 5, 'Fabric_d9d3c4', 'Fabric_3a5f78'), (-62, 38, 130, 8, 5, 'Fabric_d9d3c4', 'Fabric_9c3a30'),
                                  (64, -44, 320, 7, 5, 'Fabric_d9d3c4', 'Fabric_b98a35'), (-70, 32, 120, 6, 5, 'Fabric_cfc6b2', None), (88, 52, 215, 22, 12, 'Fabric_ded6c2', 'Fabric_9c3a30')):
        marquee(b, x, z, yaw, w, d, 5 if w > 20 else 2.9, m, s)
    wheel(b, 104, 40, 300)
    fairground(b, country)
    b.prop(TS + 'TK_BalloonA', -150, 62, 190, 0, 1.0)
    b.prop(TS + 'TK_BalloonB', 190, 84, 240, 0, 1.0)
    # the car park in the meadow south of the stand
    for r in range(4):
        for k in range(22):
            if b.random.random() < 0.82:
                parked(b, -50 + k * 3.6 + b.random.uniform(-0.3, 0.3), -76 - r * 8.5, 180 * (r % 2) + b.random.uniform(-4, 4), b.random.choice(PAINTS), country(-50 + k * 3.6, -76 - r * 8.5), b.random.random() < 0.4)
    farmstead(b, 168, -40, 210, country)
    farmstead(b, -190, 90, 40, country)
    b.scatter(LEAVES, 110, lambda x, z: 92 < math.hypot(x, z) < 400 and not (-60 < x < 40 and -112 < z < -66) and abs(z + 118 + 8 * math.sin(x / 90)) > 9 and math.hypot(x - 100, z - 42) > 24 and fbm(x, z, 60, 31) > -0.05,
              country, 8, (1.1, 2.0), 400)
    starts = [(i / 12 * math.pi * 2 + 0.2) for i in range(12)]
    for t in starts:
        x, z = A * 0.78 * math.cos(t), B * 0.78 * math.sin(t)
        b.point('start', x, clay(x, z) + 0.6, z, math.degrees(math.atan2(-x, -z)))
    b.air = dict(style='GoldenHour', sun=[23, 128, 0], sunColour='FFD3A2', sunPower=2.0, fog='D2B9A2', haze=0.0013, sky='5F8CBE', above='B4C2DA', side='DCC4AA', under='8C725C', reach=700)
    tones_to_one(b)


def bunting(b, p, q, sag=1.0, size=0.55):
    """Pennants on a rope between two points."""
    n = max(4, round(math.dist(p, q) / (size * 1.35)))
    at = lambda t: tuple(p[i] + (q[i] - p[i]) * t - (4 * sag * t * (1 - t) if i == 1 else 0) for i in range(3))
    for k in range(n):
        a, c = at(k / n), at((k + 1) / n)
        m = [(a[i] + c[i]) / 2 for i in range(3)]
        tip = (m[0], m[1] - size * 1.3, m[2])
        a, c = [tuple(m[i] + (e[i] - m[i]) * 0.8 for i in range(3)) for e in (a, c)]
        f = [a, c, tip]
        part = 'DECO_paintflags__Tone_' + ('9c3a30', 'e9e2d6', '3a5f78', 'd8b04a')[k % 4]
        b.face(part, f)
        b.face(part, f[::-1])
        b.face('DECO_paintflags__Tone_44484c', [at(k / n), at((k + 1) / n), tuple(v + 0.07 * (i == 1) for i, v in enumerate(at((k + 1) / n))), tuple(v + 0.07 * (i == 1) for i, v in enumerate(at(k / n)))])


def striped(o, part, x, z, rings, n=16, tones=('9c3a30', 'e9e2d6')):
    """A round thing of (radius, height) rings in upright stripes."""
    at = lambda r, y, i: (x + r * math.cos(2 * math.pi * i / n), y, z + r * math.sin(2 * math.pi * i / n))
    for (r0, y0), (r1, y1) in zip(rings, rings[1:]):
        for i in range(n):
            f = [at(r0, y0, i), at(r0, y0, i + 1)] + ([at(r1, y1, i + 1), at(r1, y1, i)] if r1 > 0.02 else [(x, y1, z)])
            o.solid(f'{part}__Tone_{tones[i * 2 * len(tones) // n % len(tones)]}', [f], (x, min(y0, y1) - (4 if r0 != r1 else 0), z))


def fairground(b, height):
    """What stands above the fence from the bowl: a slide tower, two swing rides, a drop tower, round tents, pennants over all of it."""
    # the slide tower: a cone with its chute wound round it
    for x, z, k in ((74, -33, 1.0), (-82, 46, 0.9)):
        y = height(x, z) - 0.2
        o = At(b, x, y, z)
        striped(o, 'DECO_rides', 0, 0, [(3.4 * k, 0), (2.3 * k, 13 * k)], 16)
        striped(o, 'DECO_rides', 0, 0, [(2.9 * k, 13 * k), (2.9 * k, 13.4 * k)], 16, ('d8b04a',))
        striped(o, 'DECO_rides', 0, 0, [(3.2 * k, 15.6 * k), (0, 18.6 * k)], 16)
        for i in range(8):
            a = math.pi * i / 4
            box(o, 'DECO_rides__Tone_d7d2c4', 2.5 * k * math.cos(a), 13.4 * k, 2.5 * k * math.sin(a), 0.3, 2.3 * k, 0.3)
        m, turns = 52, 2.6
        for i in range(m):
            f = []
            for t in (i / m, (i + 1) / m):
                a, h = 2 * math.pi * turns * t, (12.6 * (1 - t) + 0.5) * k
                r = (3.4 - 1.1 * h / (13 * k)) * k
                f.append([(u * math.cos(a), h + v, u * math.sin(a)) for u, v in ((r, 0), (r + 1.5, 0), (r + 1.6, 0.7), (r + 1.6, -0.35), (r, -0.35))])
            p, q = f
            o.solid('DECO_rides__Tone_d8b04a', [[p[0], p[1], q[1], q[0]]], (0, -40, 0))
            o.solid('DECO_rides__Tone_3a5f78', [[p[3], p[2], q[2], q[3]]], (0, p[0][1], 0))
            o.solid('DECO_rides__Tone_3a5f78', [[p[1], p[2], q[2], q[1]]], (p[2][0] * 3, p[2][1], p[2][2] * 3))
            o.solid('DECO_rides__Tone_7a5a3a', [[p[4], p[3], q[3], q[4]]], (0, 60, 0))
    # swing rides: a painted mast, a crown that turns, the chairs flying out
    for name, x, z, top, speed in (('swinga', 76, 24, 12.5, 34.0), ('swingb', -80, 22, 11.5, -30.0)):
        y = height(x, z) - 0.2
        o = At(b, x, y, z)
        striped(o, 'DECO_rides', 0, 0, [(4.6, 0), (4.6, 0.9)], 16, ('3a5f78', 'd8b04a'))
        striped(o, 'DECO_rides', 0, 0, [(4.6, 0.9), (0, 1.0)], 16, ('7a5a3a',))
        striped(o, 'DECO_rides', 0, 0, [(1.1, 0.9), (0.8, top)], 12, ('9c3a30', 'd8b04a'))
        b.hub(name, x, y + top, z, 0, axis=(0, 1, 0), speed=speed)
        striped(b, f'HUB_{name}_crown', 0, 0, [(1.4, -0.9), (5.2, 0.4), (5.2, 1.3)], 16, ('3a5f78', 'e9e2d6'))
        striped(b, f'HUB_{name}_crown', 0, 0, [(5.2, 1.3), (0, 3.4)], 16)
        for k in range(16):
            a = 2 * math.pi * k / 16
            r, d = 4.9, 2.6
            p, q = (r * math.cos(a), 0.4, r * math.sin(a)), ((r + d) * math.cos(a), -4.4, (r + d) * math.sin(a))
            beam(b, f'HUB_{name}_crown__Tone_44484c', p, q, 0.1)
            b.box(f'HUB_{name}_crown__Tone_' + ('9c3a30', 'd8b04a', '4f7a5a', '3a5f78')[k % 4], q[0], q[1] - 0.5, q[2], 0.7, 0.9, 0.7, -math.degrees(a), bottom=True)
    # the drop tower
    x, z = 96, 4
    y = height(x, z) - 0.2
    b.box('DECO_rides__Tone_3a5f78', x, y, z, 6, 1.0, 6)
    for q in (-1, 1):
        for e in (-1, 1):
            b.box('DECO_rides__Tone_d7d2c4', x + q * 0.9, y + 1, z + e * 0.9, 0.4, 27, 0.4)
    for k in range(9):
        b.box('DECO_rides__Tone_' + ('9c3a30' if k % 2 else 'e9e2d6'), x, y + 2.6 + k * 3, z, 1.7, 0.9, 1.7, bottom=True)
    striped(b, 'DECO_rides', x, z, [(2.9, y + 16.0), (2.9, y + 17.3)], 12, ('d8b04a', '9c3a30'))
    striped(b, 'DECO_rides', x, z, [(2.9, y + 17.3), (0, y + 17.5)], 12, ('44484c',))
    striped(b, 'DECO_rides', x, z, [(2.2, y + 28), (0, y + 31)], 12, ('9c3a30', 'd8b04a'))
    # round tents with a knob on top
    for x, z, r, h, t in ((68, 46, 7.0, 4.2, ('9c3a30', 'e9e2d6')), (86, -14, 6.0, 3.8, ('3a5f78', 'e9e2d6')), (-74, -42, 6.5, 4.0, ('d8b04a', 'e9e2d6')), (-88, 4, 5.5, 3.6, ('9c3a30', 'e9e2d6')), (82, 62, 8.0, 4.6, ('4f7a5a', 'e9e2d6'))):
        y = height(x, z) - 0.2
        striped(b, 'DECO_rides', x, z, [(r, y), (r, y + h)], 16, t)
        striped(b, 'DECO_rides', x, z, [(r * 1.08, y + h - 0.4), (r * 1.08, y + h), (r * 0.42, y + h + r * 0.34), (0, y + h + r * 0.95)], 16, t)
        b.ball('DECO_rides__Tone_d8b04a', x, y + h + r * 0.95 + 0.2, z, 0.35, 8)
    # pennants: masts round the two open bends, ropes from one to the next and out to the rides
    line, away = oval(1.04, 76, 3.4)
    for span in ((-6, -2, 2, 6, 9), (29, 33, 36, 40, 43, 47)):
        tops = []
        for i in span:
            x, z = line[i % 76]
            b.box('DECO_rides__Tone_d7d2c4', x, -0.3, z, 0.3, 8.6, 0.3)
            b.ball('DECO_rides__Tone_d8b04a', x, 8.5, z, 0.3, 8)
            tops.append((x, 8.2, z))
        for p, q in zip(tops, tops[1:]):
            bunting(b, p, q, 1.3)
        for p, far in zip(tops, [(74, 13, -33), (96, 17, 4), (76, 11, 24), (76, 11, 24)] if span[0] < 0 else [(-82, 12, 46), (-80, 10, 22), (-88, 9, 4), (-88, 9, 4), (-74, 9, -42)]):
            bunting(b, p, far, 1.8)


def wheel(b, x, z, yaw):
    """The big wheel, turning: two rims with spokes and sixteen cabins, lamps round it."""
    R, h = 15.0, 17.5
    o = At(b, x, 0, z, yaw)
    for q in (-1, 1):
        for e in (-1, 1):
            beam(o, 'DECO_wheelstand__Paint_d7d2c4', (e * 7.5, 0, q * 3.6), (0, h, q * 2.0), 0.55)
        beam(o, 'DECO_wheelstand__Paint_d7d2c4', (-4.2, 7.7, q * 2.9), (4.2, 7.7, q * 2.9), 0.35)
    box(o, 'DECO_wheelstand__Wood_7a5a3a', 0, 0, 0, 16, 1.0, 8)
    b.hub('wheel', x, h, z, yaw, axis=(0, 0, 1), speed=5.0)
    at = lambda a, r, e: (r * math.cos(a), r * math.sin(a), e)
    for q in (-1.3, 1.3):
        for k in range(32):
            a, c = [2 * math.pi * (k + i) / 32 for i in (0, 1)]
            beam(b, 'HUB_wheel_rim__Paint_9c3a30', at(a, R, q), at(c, R, q), 0.3)
            b.box('HUB_wheel_bulbs__Glow_ffd48a_hot', *at(a, R + 0.3, q * 1.12), 0.3, 0.3, 0.3, bottom=True)
            if k % 2 == 0:
                beam(b, 'HUB_wheel_spokes__Paint_d7d2c4', (0, 0, q), at(a, R, q), 0.16)
                beam(b, 'HUB_wheel_spokes__Paint_d7d2c4', at(a, R * 0.6, q), at(a + math.pi / 8, R * 0.6, q), 0.14)
    for k in range(16):
        p = at(2 * math.pi * k / 16, R, 0)
        b.ball('HUB_wheel_cabins__' + ('Paint_3a5f78', 'Paint_d8b04a', 'Paint_9c3a30', 'Paint_4f7a5a')[k % 4], *p, 1.15, 10, 0.85)


def farmstead(b, x, z, yaw, height, barn='Wood_8a3a2e'):
    """A barn with a broken-backed roof, a house, a silo, all to be seen from far."""
    y = height(x, z) - 0.3
    o = At(b, x, y, z, yaw)
    barn_shape(o, 12, 20, 5.0, barn)
    s = At(b, *o.p((19, 0, 3)), yaw)
    box(s, 'DECO_farm__Plaster_d8d0bd_runs', 0, 0, 0, 8, 5.4, 11)
    b.gable('DECO_farm__Roof_59606a', *s.p((0, 5.4, 0)), 8, 2.9, 11, yaw)
    for q in (-1, 1):
        s.solid('DECO_farm__Plaster_d8d0bd_runs', [[(-4, 5.4, q * 5.5), (4, 5.4, q * 5.5), (0, 8.2, q * 5.5)]], (0, 6, 0))
        for e in (-2.2, 2.2):
            for h in (1.0, 3.5):
                box(s, 'DECO_farm__Glass_2b3a44', q * 4.0, h, e, 0.1, 1.2, 1.0, bottom=True)
    silo(b, *o.p((-10.5, 0, 5))[0::2], 2.6, 13, y)
    return o


def barn_shape(o, w, d, h, wood, pre='DECO_farm', roof='Corrugated_8b8f90'):
    """Walls of boards, white trim, doors, a gambrel roof with a vent along its ridge."""
    half = [(w / 2, h), (w * 0.34, h + w * 0.26), (0, h + w * 0.4)]
    line = [(-a, u) for a, u in half] + [(a, u) for a, u in half[-2::-1]]
    for q in (-1, 1):
        o.solid(f'{pre}__{wood}', [[(-w / 2, -0.3, q * d / 2), (w / 2, -0.3, q * d / 2)] + [(a, u, q * d / 2) for a, u in line[::-1]]], (0, h / 2, 0))
        o.solid(f'{pre}__{wood}', [[(q * w / 2, -0.3, -d / 2), (q * w / 2, -0.3, d / 2), (q * w / 2, h, d / 2), (q * w / 2, h, -d / 2)]], (0, h / 2, 0))
        box(o, f'{pre}__Paint_2a2422', 0, 0, q * (d / 2 + 0.03), w * 0.36, h * 0.8, 0.1)
        for e in (-1, 1):
            box(o, f'{pre}__Paint_ddd6c6', e * w * 0.19, 0, q * (d / 2 + 0.08), 0.26, h * 0.82, 0.14)
            box(o, f'{pre}__{wood}', e * w * 0.31, 0.1, q * (d / 2 + 0.16), w * 0.2, h * 0.78, 0.12)
            beam(o, f'{pre}__Paint_ddd6c6', (e * w * 0.215, 0.3, q * (d / 2 + 0.24)), (e * w * 0.405, h * 0.84, q * (d / 2 + 0.24)), 0.16)
            box(o, f'{pre}__Paint_ddd6c6', e * w / 2, -0.2, q * d / 2, 0.34, h + 0.2, 0.34)
        box(o, f'{pre}__Paint_ddd6c6', 0, h * 0.8, q * (d / 2 + 0.08), w * 0.4, 0.28, 0.16, bottom=True)
        box(o, f'{pre}__Paint_2a2422', 0, h + w * 0.1, q * (d / 2 + 0.03), 1.6, 1.7, 0.1, bottom=True)
        box(o, f'{pre}__Paint_ddd6c6', 0, h + w * 0.1 + 1.7, q * (d / 2 + 0.06), 2.0, 0.2, 0.16, bottom=True)
        for e in range(-2, 3):
            box(o, f'{pre}__Glass_2b3a44', q * (w / 2 + 0.02), h * 0.5, e * d / 6, 0.1, 1.0, 0.9, bottom=True)
    e = d / 2 + 0.6
    for (a, u), (c, v) in zip(line, line[1:]):
        k = 1.06
        f = [(a * k, u + 0.14, -e), (c * k, v + 0.14, -e), (c * k, v + 0.14, e), (a * k, u + 0.14, e)]
        o.solid(f'{pre}roof__{roof}', [f, [(p[0], p[1] - 0.2, p[2]) for p in f]] + [[f[i], f[(i + 1) % 4], (f[(i + 1) % 4][0], f[(i + 1) % 4][1] - 0.2, f[(i + 1) % 4][2]), (f[i][0], f[i][1] - 0.2, f[i][2])] for i in range(4)])
    box(o, f'{pre}roof__{roof}', 0, h + w * 0.4, 0, 1.2, 1.1, 2.4)
    o.solid(f'{pre}roof__{roof}', [[(-0.9, h + w * 0.4 + 1.1, -1.5), (0.9, h + w * 0.4 + 1.1, -1.5), (0, h + w * 0.4 + 2.0, 0)], [(-0.9, h + w * 0.4 + 1.1, 1.5), (0.9, h + w * 0.4 + 1.1, 1.5), (0, h + w * 0.4 + 2.0, 0)],
                                   [(-0.9, h + w * 0.4 + 1.1, -1.5), (-0.9, h + w * 0.4 + 1.1, 1.5), (0, h + w * 0.4 + 2.0, 0)], [(0.9, h + w * 0.4 + 1.1, -1.5), (0.9, h + w * 0.4 + 1.1, 1.5), (0, h + w * 0.4 + 2.0, 0)]], (0, h + w * 0.4 + 1.2, 0))


def silo(b, x, z, r, h, y=0.0, pre='DECO', metal='Corrugated_a3a8a8_runs'):
    b.cylinder(f'{pre}_silo__Concrete_9c9a92', x, y - 0.3, z, r + 0.25, 0.9, 20)
    b.lathe(f'{pre}_silo__{metal}', x, y + 0.6, z, [(r, 0), (r, h), (r * 0.94, h + 0.25), (r * 0.5, h + r * 0.5), (0, h + r * 0.62)], 22)
    for k in range(int(h / 1.6)):
        b.lathe('DECO_silo__Metal_7d868b', x, y + 1.4 + k * 1.6, z, [(r, 0), (r + 0.07, 0.03), (r + 0.07, 0.16), (r, 0.2)], 22)
    for k in range(int(h / 0.9)):
        b.box('DECO_silo__Metal_5d666c', x, y + 1 + k * 0.9, z - r - 0.25, 0.7, 0.09, 0.09, bottom=True)
    for q in (-0.4, 0.4):
        b.box('DECO_silo__Metal_5d666c', x + q, y + 0.6, z - r - 0.25, 0.12, h + 0.4, 0.12)


# --- the farm's figure eight ------------------------------------------------------------------------------------------------------

LOBE, HALF, OFF = 38.0, 9.0, 0.6
RING = LOBE * math.sqrt(0.5)
OUTER, ISLAND, CORNER = RING + HALF + OFF, RING - HALF - OFF, (HALF + OFF) * math.sqrt(2)
BALES = [(1, 120, 6.6), (1, 80, -6.6), (1, 40, 6.6), (1, 0, -6.6), (1, -40, 6.6), (1, -80, -6.6), (1, -120, 6.6), (-1, 90, -6.6), (-1, 50, 6.6), (-1, 10, -6.6), (-1, -30, 6.6), (-1, -70, -6.6), (-1, -115, 6.6)]
STARTS = [(1, 100), (-1, -100), (1, -60), (-1, 60), (1, 20), (-1, -20), (1, -100), (-1, 100), (1, 60), (-1, -60), (1, -20), (-1, 20)]


def on_loop(sign, degrees, off=0.0):
    a = math.radians(degrees)
    return sign * (LOBE + (RING + off) * math.cos(a)), (RING + off) * math.sin(a)


def off_road(x, z):
    """Metres from the middle of the track."""
    x, z = abs(x), abs(z)
    s = max(0.0, min(RING, (x + z) * math.sqrt(0.5)))
    best = math.hypot(x - s * math.sqrt(0.5), z - s * math.sqrt(0.5))
    d = math.hypot(x - LOBE, z)
    if d < 0.01 or math.degrees(math.atan2(z, x - LOBE)) <= 135:
        best = min(best, abs(d - RING))
    return best


def eight_walls():
    """The outer fence (closed) and the two islands', on DerbyFarmEightLayout's own points."""
    arc = lambda sign, r, d: (sign * LOBE + r * math.cos(math.radians(d)), r * math.sin(math.radians(d)))
    outer = [arc(1, OUTER, -135 + 270 * i / 23) for i in range(24)] + [(0, CORNER)] + [arc(-1, OUTER, 45 + 270 * i / 23) for i in range(24)] + [(0, -CORNER)]
    isle = lambda s: [(s * CORNER, 0)] + [(s * (LOBE + ISLAND * math.cos(math.radians(135 - 270 * i / 11))), ISLAND * math.sin(math.radians(135 - 270 * i / 11))) for i in range(12)]
    return outer, isle(1), isle(-1)


def sleepers(b, line, height, wood='Wood_6e5138'):
    """A farm's own barrier: old posts and three heavy rails, dirt thrown up at its foot; one plain wall stops the cars."""
    for x, z, yaw, w in bars(walk(line, 4.5)):
        y = height(x, z)
        o = At(b, x, y, z, yaw)
        box(o, f'DECO_rails__{wood}', -w / 2, -0.3, 0, 0.36, 1.95 + 0.1 * fbm(x, z, 2), 0.36)
        for k in range(3):
            t = 0.05 * fbm(x + k * 7, z, 1.3)
            o.solid(f'DECO_rails__{"Wood_7d5f42" if (int(x * 3) + k) % 4 else "Wood_9a8a70"}', [[(-w / 2, 0.32 + k * 0.5 + h + t * q, e) for q, h, e in ((1, 0, d), (1, 0.34, d))] + [(w / 2, 0.32 + k * 0.5 + h - t * q, e) for q, h, e in ((1, 0.34, d), (1, 0, d))] for d in (-0.1, 0.1)]
                    + [[(-w / 2, 0.66 + k * 0.5 + t, -0.1), (w / 2, 0.66 + k * 0.5 - t, -0.1), (w / 2, 0.66 + k * 0.5 - t, 0.1), (-w / 2, 0.66 + k * 0.5 + t, 0.1)]])
        b.box('COL_shut__none', x, y - 1, z, w + 0.5, 17, 0.9, yaw)


def farm(b):
    """A wet field's track in an eight round a barn and a row of silos, the harvest standing to the fence and the country going on to the hills."""
    b.material('Crowd', 'Art/Arenas/Party/M_CrowdFair')
    outer, right, left = eight_walls()
    b.lay([dict(poly=outer, y=0, holes=[dict(poly=right), dict(poly=left)])])

    def mud(x, z):
        d = off_road(x, z)
        mid = smooth(6, 17, math.hypot(x, z))
        lanes = sum(math.exp(-((d - r) / 0.8) ** 2) for r in (1.6, 4.4))
        return -0.075 * lanes * mid + 0.42 * smooth(6.8, 10.2, d) + 0.07 * fbm(x, z, 7, 3) - 0.05 * (1 - mid)

    stand = lambda x, z: abs(x) < 17 and 24 < abs(z) < 48
    # by the benches the grass is trodden out; d: how far past the edge of that a place is, on the track's side of the fence the verge decides
    trod = lambda x, z: max(abs(x) - 16.5, abs(z) - 45, 22 - abs(z))

    def past(x, z):
        return min(off_road(x, z) - 9.0, trod(x, z))

    def floor(x, z):
        d = off_road(x, z)
        out = country(x, z) + (0.1 if d > 11 else 0)
        rim = min(smooth(13.4, 12.2, d) if d > 12 else 1, 1)
        rim = max(rim, smooth(1.0, 0.0, max(abs(x) - 18.5, abs(z) - 47, 22 - abs(z))))
        y = mud(x, z) * smooth(12.4, 10.2, d) + out * (1 - smooth(12.4, 10.2, d))
        return y - 0.7 * (1 - rim)

    parcels = [(-130, 52, 118, 84, -8, 'wheat'), (118, 74, 84, 104, 12, 'rape'), (8, -98, 104, 60, 4, 'wheat'), (-122, -70, 92, 90, 20, 'plough'), (150, -46, 90, 100, -10, 'green'), (12, 112, 110, 76, 3, 'green')]
    boxes = [(k, At(b, x, 0, z, yaw), w, d, kind) for k, (x, z, w, d, yaw, kind) in enumerate(parcels)]

    def plot(x, z):
        for k, o, w, d, kind in boxes:
            dx, dz = x - o.o[0], z - o.o[2]
            u, v = dx * o.c - dz * o.s, dx * o.s + dz * o.c
            if abs(u) < w / 2 and abs(v) < d / 2:
                return kind
        return None

    def country(x, z):
        r = math.hypot(x, z)
        y = -0.15 + 0.42 * smooth(13, 10, off_road(x, z)) if r < 90 else -0.15
        return y + 3.5 * fbm(x, z, 150, 6) * smooth(90, 230, r) + 62 * smooth(300, 760, r + 90 * fbm(x, z, 230, 2)) * (0.62 + 0.9 * fbm(x, z, 210, 9))

    def field(x, z, y, up):
        r = math.hypot(x, z)
        kind = plot(x, z)
        if kind:
            return {'wheat': 'Straw_a88544', 'rape': 'Turf_7d8038', 'plough': 'Earth_664631', 'green': 'Turf_5c7238'}[kind]
        if abs(x + 92 + 7 * math.sin(z / 50)) < 2.6 and abs(z) < 260 or abs(z - 62 - 5 * math.sin(x / 60)) < 2.4 and abs(x) < 300:
            return 'Gravel_9a8260'
        if r > 205:
            c, k = math.cos(0.5), math.sin(0.5)
            u, v = (x * c + z * k) / 105, (z * c - x * k) / 74
            if r > 480 and fbm(x, z, 120, 14) > 0.02:
                return 'Turf_46583a'
            i = int(math.floor(u)) * 5 + int(math.floor(v)) * 11 + int(math.floor(u)) % 3
            return ['Straw_c4a555', 'Turf_66793e', 'Earth_75553c', 'Turf_7f8a4b', 'Straw_b3954f', 'Turf_b5a33c', None][i % 7]
        return 'Turf_7f8650' if fbm(x, z, 26, 5) > 0.1 and off_road(x, z) > 30 else None
    # its cells are wide: it dives under the track's own verge
    b.land(lambda x, z: country(x, z) - (0.7 * smooth(13.5, 10.5, off_road(x, z)) if math.hypot(x, z) < 90 else 0), 'Turf_68793f', 1000, 5, paint=field, hole=lambda x, z: off_road(x, z) < 10.4)
    b.material('Mud', 'Art/Arenas/Party/M_FarmMud')
    reach = lambda x, z: max(13.4 - off_road(x, z), min(19.5 - abs(x), 48 - abs(z), abs(z) - 20))
    # rounded over the middle line, where the ruts of the two sides meet
    blend_ground(b, 'Mud', floor, lambda x, z: math.sqrt(off_road(x, z) ** 2 + 1.5), past, reach, 80, 49, 1.05, 'FLOOR_Dirt_smooth_ground', 'FLOOR_Grass_smooth_ground')
    for k, o, w, d, kind in boxes:
        crop(b, o, w, d, kind, country, lambda x, z: off_road(x, z) > 15 and not stand(x, z) and abs(x + 92 + 7 * math.sin(z / 50)) > 3.4 and abs(z - 62 - 5 * math.sin(x / 60)) > 3.2 and not (abs(z) < 24 and abs(x) > 70 and abs(x) < 96))

    for line in (outer, right, left):
        sleepers(b, line + line[:1], mud)
    lid(b, 80, 44)
    for p in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        round_bale(b, p[0] * (CORNER - 0.15), p[1] * (CORNER - 0.15), 90 if p[1] else 0, 1.15, 1.8)
    for sign, deg, off in BALES:
        x, z = on_loop(sign, deg, off)
        round_bale(b, x, z, deg * sign + 90, 1.1, 1.7, mud(x, z) - 0.06)
    # the barn's island
    barn_shape(At(b, -LOBE - 3, 0.05, 0, 90), 13, 19, 5.4, 'Wood_8f3a2d_runs')
    for x, z, yaw in ((-27.6, 7.4, 30), (-29, -8.6, 200), (-26.8, -4.2, 110), (-23.5, 2.0, 340)):
        cow(b, x, z, yaw)
    for x, z in ((-31.5, 10.6), (-33.4, 11.2), (-32.3, 11.0)):
        round_bale(b, x, z, 20 + x, 0.9, 1.4, 0.1 if x != -32.3 else 1.75, 'DECO')
    b.box('DECO_trough__Wood_7a5a3a', -25, 0.1, -1.2, 3, 0.6, 0.9, 30)
    # the silos' island
    for x, z, r, h in ((39, 6.0, 3.1, 15), (45.8, 3.6, 3.1, 15), (44.6, -3.6, 2.6, 11)):
        silo(b, x, z, r, h, 0.1)
    b.box('DECO_silo__Metal_8f5a3a', 42.4, 0, 9.4, 2.2, 19.5, 2.2)
    b.box('DECO_silo__Corrugated_8b8f90', 42.4, 19.5, 9.4, 3, 2.2, 3, bottom=True)
    for p, q in (((42.4, 19.4, 9.4), (39, 17.4, 6)), ((42.4, 19.4, 9.4), (45.8, 17.4, 3.6))):
        beam(b, 'DECO_silo__Metal_7d868b', p, q, 0.5)
    tractor(b, 31, 6.5, 30)
    tractor(b, -96, -31, 70, 'Paint_2f5f8a', country(-96, -31))
    pump(b, 32.2, -8.6)
    # benches of planks at the waist and round both ends; people standing along the fence
    for q in (-1, 1):
        line = [(-15 + 5 * k, q * 30.5) for k in range(7)]
        terrace(b, line, [(0, q)] * 7, 8, 0.5, 0.95, 1.1, 0, step='Wood_7d6248', seat='Wood_9b7c57', crowd=0.85, back='Wood_6e5138', part='bench')
        line = [(q * (LOBE + (OUTER + 4.5) * math.cos(a)), (OUTER + 4.5) * math.sin(a)) for a in [math.radians(d) for d in range(-36, 37, 8)]]
        terrace(b, line, normals(line, side=-1 if q > 0 else 1), 6, 0.5, 0.95, 1.1, 0, step='Wood_7d6248', seat='Wood_9b7c57', crowd=0.8, back='Wood_6e5138', part='bench')
    for q in (-1, 1):
        for d in range(-128, 129, 2):
            if abs(d) < 40 or b.random.random() < 0.55:
                continue
            a, r = math.radians(d + b.random.uniform(-0.8, 0.8)), OUTER + b.random.uniform(1.6, 3.4)
            x, z = q * (LOBE + r * math.cos(a)), r * math.sin(a)
            if abs(x) > 17:
                fan(b, x, country(x, z), z, -q * math.cos(a), -math.sin(a), True, part='DECO_fansbench')
    for k, (x, z, yaw) in enumerate(((62, 41.5, 30), (67, 38.5, 36), (-64, 42, 330), (-69, 39, 320), (64, -42, 150), (-60, -43.5, 200), (-65, -41, 212), (26, -42, 176), (30.6, -42.4, 184), (-27, 42.6, 4))):
        parked(b, x, z, yaw, PAINTS[k * 3 % 8], country(x, z), k % 3 != 1)
    for q, e in ((-1, 1), (1, -1), (1, 1), (-1, -1)):
        floodlight(b, q * 42, e * 42.5, (q * LOBE, 0), 14, -0.2, 'Wood_6e5138')
    b.prop(TS + 'TK_Stalls', 84, country(84, 40), 40, 225)
    b.prop(TS + 'TK_HayBales', -86, country(-86, 33), 33, 60)
    farmstead(b, -150, -8, 80, country, 'Wood_7a5a3e')
    farmstead(b, 206, 96, 250, country)
    farmstead(b, -60, 236, 160, country, 'Wood_8a3a2e')
    village(b, 250, -250, country)
    # hedges between the fields, trees in them
    for p, q in (((-70, 96), (-72, 190)), ((70, 72), (66, 170)), ((-76, -36), (-64, -130)), ((66, -68), (92, -132)), ((-190, 20), (-186, 100)), ((106, 4), (196, 24)), ((-60, 100), (66, 92))):
        for x, z, yaw, w in bars(walk([p, q], 7)):
            b.box('DECO_hedge__Turf_4b5d33', x, country(x, z) - 0.4, z, w + 0.8, 2.0 + 0.7 * fbm(x, z, 9), 1.9, yaw + 4 * fbm(x, z, 5), taper=0.16)
    near = lambda x, z: off_road(x, z) > 18 and not stand(x, z) and not (plot(x, z) and fbm(x, z, 40) < 0.3) and abs(x) < 400
    b.scatter(LEAVES[:2] + [LEAVES[0]], 96, lambda x, z: near(x, z) and math.hypot(x, z) > 92 and fbm(x, z, 55, 17) > 0.02, country, 9, (1.1, 2.1), 420)
    for sign, deg in STARTS:
        x, z = on_loop(sign, deg)
        a = math.radians(deg)
        t = (-math.sin(a) * sign, math.cos(a)) if deg >= 0 else (math.sin(a) * sign, -math.cos(a))
        b.point('start', x, mud(x, z) + 0.6, z, math.degrees(math.atan2(t[0], t[1])))
    b.air = dict(style='Day', sun=[27, -58, 0], sunColour='FFE2B4', sunPower=1.6, fog='C9C6B6', haze=0.0013, sky='5E92C2', above='9DB3C6', side='C3B99E', under='5C5038', reach=800)


def crop(b, o, w, d, kind, height, free, cell=3.2):
    """What grows on a plot, as tall as it stands: wheat to the door handles, furrows where it has been ploughed."""
    nu, nv = int(w / cell), int(d / cell)
    tall = {'wheat': 1.0, 'rape': 1.05, 'green': 0.55, 'plough': 0.28}[kind]
    mat = {'wheat': 'Straw_cfae5c', 'rape': 'Turf_d0b736', 'green': 'Turf_5f7d3c', 'plough': 'Earth_5b3e2b'}[kind]
    if kind in ('plough', 'green'):
        for i in range(int(w / 2.2)):
            u, run = -w / 2 + (i + 0.5) * 2.2, []
            for j in range(nv + 1):
                p = o.p((u, 0, -d / 2 + d * j / nv))
                if free(p[0], p[2]) and j < nv:
                    run.append(p)
                    continue
                if len(run) > 1:
                    pts = [run[0], run[len(run) // 2], run[-1]] if len(run) > 2 else [run[0], run[-1]]
                    for P, Q in zip(pts, pts[1:]):
                        y0, y1 = height(P[0], P[2]), height(Q[0], Q[2])
                        s, c = o.c * 0.75, -o.s * 0.75
                        top = [(P[0], y0 + tall, P[2]), (Q[0], y1 + tall, Q[2])]
                        for e in (-1, 1):
                            b.solid(f'DECO_crop__{mat}', [[(P[0] + s * e, y0 - 0.1, P[2] + c * e), (Q[0] + s * e, y1 - 0.1, Q[2] + c * e), top[1], top[0]]], (P[0], y0 - 9, P[2]))
                run = []
        return
    have = {}
    for i in range(nu):
        for j in range(nv):
            p = o.p((-w / 2 + (i + 0.5) * w / nu, 0, -d / 2 + (j + 0.5) * d / nv))
            have[i, j] = free(p[0], p[2])

    def corner(i, j, up=True):
        p = o.p((-w / 2 + i * w / nu, 0, -d / 2 + j * d / nv))
        j1, j2 = fbm(p[0], p[2], 2.3, 5) * 0.8, fbm(p[0], p[2], 2.3, 8) * 0.8
        return (p[0] + j1, height(p[0], p[2]) + (tall * (1 + 0.3 * fbm(p[0], p[2], 6, 2)) if up else -0.2), p[2] + j2)
    for (i, j), ok in have.items():
        if not ok:
            continue
        c = [corner(i, j), corner(i + 1, j), corner(i + 1, j + 1), corner(i, j + 1)]
        m = (sum(p[0] for p in c) / 4, c[0][1] - 20, sum(p[2] for p in c) / 4)
        b.solid(f'DECO_crop_smooth_top__{mat}', [c], m)
        for (di, dj), (p, q) in (((0, -1), ((i, j), (i + 1, j))), ((1, 0), ((i + 1, j), (i + 1, j + 1))), ((0, 1), ((i + 1, j + 1), (i, j + 1))), ((-1, 0), ((i, j + 1), (i, j)))):
            if not have.get((i + di, j + dj)):
                b.solid(f'DECO_crop__{mat}', [[corner(*p), corner(*q), corner(*q, False), corner(*p, False)]], (m[0], c[0][1], m[2]))


def cow(b, x, z, yaw):
    o, skin, patch = At(b, x, 0.12, z, yaw), 'Paint_d8d2c6', 'Paint_2f2926'
    loft(o, 'DECO_cows__' + skin, [(-1.1, 0.24, 0.3, 1.1), (-0.9, 0.4, 0.42, 1.08), (0.2, 0.44, 0.46, 1.04), (0.75, 0.36, 0.42, 1.12), (1.05, 0.2, 0.28, 1.25)])
    loft(o, 'DECO_cows__' + patch, [(-0.5, 0.415, 0.3, 1.24), (-0.1, 0.45, 0.33, 1.24), (0.25, 0.42, 0.28, 1.26)])
    loft(o, 'DECO_cows__' + patch, [(1.0, 0.16, 0.2, 1.35), (1.3, 0.17, 0.2, 1.42), (1.62, 0.11, 0.13, 1.28)])
    for q in (-1, 1):
        box(o, 'DECO_cows__' + patch, q * 0.24, 1.5, 1.14, 0.22, 0.08, 0.1, bottom=True)
        for e in (-0.8, 0.7):
            box(o, 'DECO_cows__' + skin, q * 0.25, 0, e, 0.16, 0.8, 0.18)


def tractor(b, x, z, yaw, colour='Paint_3f6a3c', y=0.1):
    o, P = At(b, x, y, z, yaw), 'DECO_tractor__'
    wheels = lambda part, e, half, r, t: [o.solid(P + part, [[D[i], D[(i + 1) % 16], E[(i + 1) % 16], E[i]] for i in range(16)] + [E, D]) for q in (-1, 1)
                                          for D, E in [[[(q * (half + s), r + r * math.cos(math.pi * i / 8), e + r * math.sin(math.pi * i / 8)) for i in range(16)] for s in (0, t)]]]
    wheels('Paint_232527', -0.9, 0.75, 0.88, 0.5)
    wheels('Paint_232527', 1.55, 0.62, 0.5, 0.3)
    for q in (-1, 1):
        o.solid(P + 'Paint_d8b04a', [[(q * 1.26, 0.88 + 0.45 * math.cos(math.pi * i / 6), -0.9 + 0.45 * math.sin(math.pi * i / 6)) for i in range(12)]], (0, 0.88, -0.9))
        o.solid(P + 'Paint_d8b04a', [[(q * 0.93, 0.5 + 0.26 * math.cos(math.pi * i / 6), 1.55 + 0.26 * math.sin(math.pi * i / 6)) for i in range(12)]], (0, 0.5, 1.55))
        panel(o, P + colour, [(q * 1.0, 1.35, -0.1), (q * 1.0, 1.9, -0.6), (q * 1.0, 1.9, -1.4), (q * 1.0, 1.4, -1.9)], 0.5)
        for e in (-1.5, 0.05):
            beam(o, P + colour, (q * 0.62, 1.5, e), (q * 0.56, 2.72, e), 0.1)
    box(o, P + 'Paint_2e3236', 0, 0.55, 0.4, 0.7, 0.5, 2.9, bottom=True)
    box(o, P + colour, 0, 0.95, 1.1, 0.78, 0.75, 1.9, taper=0.08, bottom=True)
    box(o, P + 'Paint_2e3236', 0, 1.0, 2.06, 0.6, 0.55, 0.06, bottom=True)
    box(o, P + colour, 0, 0.9, -0.8, 1.3, 0.6, 1.6)
    box(o, P + 'Glass_33464f', 0, 1.5, -0.72, 1.16, 1.15, 1.5, bottom=True)
    box(o, P + colour, 0, 2.7, -0.72, 1.4, 0.12, 1.8, bottom=True)
    beam(o, P + 'Paint_2e3236', (0.28, 1.6, 1.5), (0.28, 2.5, 1.5), 0.11)


def pump(b, x, z, high=11.5):
    """The wind pump; its wheel is the mode's to turn."""
    for q in (-1, 1):
        for e in (-1, 1):
            beam(b, 'DECO_pump__Wood_7d6248', (x + q * 1.7, 0, z + e * 1.7), (x + q * 0.3, high, z + e * 0.3), 0.24)
    for k in range(1, 5):
        h, w = high * k / 5, 1.7 - 1.4 * k / 5
        for a, c in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
            beam(b, 'DECO_pump__Wood_7d6248', (x + a[0] * w, h, z + a[1] * w), (x + c[0] * w, h, z + c[1] * w), 0.15)
    b.box('DECO_pump__Metal_7d868b', x, high - 0.1, z, 0.7, 0.7, 1.3, 90, bottom=True)
    panel(b, 'DECO_pump__Paint_9c3a30', [(x + 0.6, high + 0.2, z), (x + 3.0, high + 1.0, z), (x + 3.2, high - 0.6, z), (x + 0.6, high + 0.1, z)], 0.08)
    b.hub('pump', x - 0.9, high + 0.25, z, -90)
    for k in range(16):
        a = 2 * math.pi * k / 16
        at = lambda t, r, e: (r * math.cos(t), r * math.sin(t), e)
        panel(b, 'HUB_pump_blades__Metal_a9aea9', [at(a - 0.05, 0.7, 0.12), at(a + 0.07, 0.7, -0.08), at(a + 0.15, 2.7, -0.14), at(a - 0.1, 2.7, 0.16)], 0.04)
        beam(b, 'HUB_pump_blades__Metal_7d868b', at(a, 1.9, 0), at(a + math.pi / 8, 1.9, 0), 0.08)
    b.ball('HUB_pump_blades__Paint_9c3a30', 0, 0, 0, 0.36, 10)


def village(b, x0, z0, height):
    """Roofs round a church, far off."""
    rnd = b.random
    for k in range(34):
        a, r = rnd.uniform(0, 6.28), 14 + 62 * math.sqrt(rnd.random())
        x, z, w, d, h, yaw = x0 + r * math.cos(a), z0 + r * math.sin(a), rnd.uniform(7, 10), rnd.uniform(9, 14), rnd.uniform(4, 6.5), rnd.uniform(0, 180)
        y = height(x, z) - 1
        b.box('DECO_city__' + rnd.choice(['Plaster_d8d0bd', 'Brick_9a5a44', 'Plaster_cbb99a']), x, y, z, w, h + 1, d, yaw)
        b.gable('DECO_cityroofs__' + rnd.choice(['Roof_8f5240', 'Roof_7d4534', 'Roof_59606a']), x, y + h + 1, z, w, w * 0.42, d, yaw)
        o = At(b, x, y + h + 1, z, yaw)
        for q in (-1, 1):
            o.solid('DECO_city__Plaster_d8d0bd', [[(-w / 2, 0, q * d / 2), (w / 2, 0, q * d / 2), (0, w * 0.42, q * d / 2)]], (0, 1, 0))
    y = height(x0, z0) - 1
    b.box('DECO_city__Stone_b3a88f', x0, y, z0, 9, 9, 20, 20)
    b.gable('DECO_cityroofs__Roof_59606a', x0, y + 9, z0, 9, 6, 20, 20)
    o = At(b, x0, y, z0, 20)
    box(o, 'DECO_city__Stone_b3a88f', 0, 0, 12, 6, 20, 6)
    box(o, 'DECO_cityroofs__Roof_59606a', 0, 20, 12, 6.8, 15, 6.8, taper=0.97)


# --- the amphitheatre -------------------------------------------------------------------------------------------------------------

STONE, PALE, WORN, DEEP = 'Stone_b7a88a_runs', 'Plaster_cdbf9f_runs', 'Concrete_a79878_runs', 'Void_15110d'
RUNS = (-34, -15, 15, 34)
LIFTS = [((15, 14), (0, -1)), ((-20, 14), (1, 0)), ((-15, -14), (0, 1)), ((20, -14), (-1, 0))]


def arcade(b, line, out, y, high, arch, body=STONE, trim=PALE, thick=2.4, part='arcade', back=DEEP, skip=None, seg=6, both=False, ledge=True):
    """Arches one after another along a closed line, each a bay: piers, the arch's ring, what is over it, a cornice. The dark behind it is a
    wall of its own unless both sides are to be seen through."""
    n = len(line)
    for i in range(n):
        if skip and skip(i):
            continue
        j = (i + 1) % n
        p, q = line[i], line[j]
        w = math.dist(p, q)
        t = ((q[0] - p[0]) / w, (q[1] - p[1]) / w)
        m = ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2)
        nx, nz = out[i][0] + out[j][0], out[i][1] + out[j][1]
        d = math.hypot(nx, nz)
        nx, nz = nx / d, nz / d
        at = lambda a, u, e: (m[0] + t[0] * a + nx * e, y + u, m[1] + t[1] * a + nz * e)
        r = w * arch / 2
        spring = high - r - high * 0.2
        ring = [(-r, 0), (-r, spring)] + [(-r * math.cos(math.pi * k / seg), spring + r * math.sin(math.pi * k / seg)) for k in range(1, seg)] + [(r, spring), (r, 0)]
        for e, s in ((0, -1), (thick, 1)) if both else ((0, -1),):
            # the wall round the opening
            for a0, a1 in ((-w / 2, -r), (r, w / 2)):
                b.solid(f'DECO_{part}__{body}', [[at(a0, 0, e), at(a1, 0, e), at(a1, high, e), at(a0, high, e)]], at(0, high / 2, e - s * 3))
            for (a0, u0), (a1, u1) in zip(ring[1:-1], ring[2:-1]):
                b.solid(f'DECO_{part}__{body}', [[at(a0, u0, e), at(a1, u1, e), at(a1, high, e), at(a0, high, e)]], at((a0 + a1) / 2, high, e - s * 3))
        for (a0, u0), (a1, u1) in zip(ring, ring[1:]):
            b.solid(f'DECO_{part}__{trim}', [[at(a0, u0, -0.08), at(a1, u1, -0.08), at(a1, u1, thick), at(a0, u0, thick)]], at((a0 + a1) * 2, (u0 + u1) * 2, thick / 2))
        if back:
            b.solid(f'DECO_{part}dark__{back}', [[at(-r, 0, thick - 0.05), at(r, 0, thick - 0.05), at(r, high * 0.95, thick - 0.05), at(-r, high * 0.95, thick - 0.05)]], at(0, high / 2, thick + 4))
        if ledge:
            c = lambda a, u, e: at(a, high + u, e)
            b.solid(f'DECO_{part}__{trim}', [[c(-w / 2, 0, -0.45), c(w / 2, 0, -0.45), c(w / 2, 0.45, -0.45), c(-w / 2, 0.45, -0.45)], [c(-w / 2, 0.45, -0.45), c(w / 2, 0.45, -0.45), c(w / 2, 0.45, thick), c(-w / 2, 0.45, thick)],
                                             [c(-w / 2, 0, -0.45), c(w / 2, 0, -0.45), c(w / 2, 0, 0.1), c(-w / 2, 0, 0.1)]], c(0, 0.2, thick / 2))
            # half a column at every pier
            b.cylinder(f'DECO_{part}__{trim}', p[0] - out[i][0] * 0.1, y, p[1] - out[i][1] * 0.1, 0.42, high, 8, 0.36)


def colosseum(b):
    """The whole ring: podium, two banks of seats, the arcade on top of them with its sails out over half, one side of it fallen; the old town,
    an aqueduct and umbrella pines on the hills round it."""
    b.material('Crowd', 'Art/Arenas/Party/M_CrowdRome')
    b.lay([dict(poly=oval(1.0, 90)[0], y=0)])
    lifts = [at for at, _ in LIFTS]

    def sand(x, z):
        s = share(x, z)
        near = min(max(abs(x - u), abs(z - v)) for u, v in lifts)
        flat = smooth(3.6, 7, near)
        return flat * (0.06 * fbm(x, z, 8, 3) + 0.5 * smooth(0.9, 1.06, s) * (0.8 + 0.8 * fbm(x, z, 9, 6))) if s > 0.05 else 0.0

    def tone(x, z, y, up):
        s, n = share(x, z), fbm(x, z, 12, 9)
        if abs(s - 0.62 - 0.1 * n) < 0.11:
            return 'Sand_b3a083_damp'
        if fbm(x, z, 6, 30) > 0.42 and s < 0.95:
            return 'Sand_b39a78'
        return 'Sand_cdbb98' if n > 0.14 else None
    hatchway = lambda x, z: any(abs(x - u) < 3.0 and abs(z - v) < 3.0 for u, v in lifts)
    b.land(sand, 'Sand_c2ae8c', 62, 1.3, name='FLOOR_Sand_smooth_ground', paint=tone, hole=lambda x, z: share(x, z) > 1.12)
    # the lifts: a timber lid in a stone frame, drawn one metre high for the mode to press flat
    for k, (at, lip) in enumerate(LIFTS):
        yaw = math.degrees(math.atan2(lip[0], lip[1]))
        o = At(b, at[0], 0, at[1], yaw)
        for q in (-1, 1):
            box(o, 'DECO_hatch__' + WORN, q * 3.25, -0.2, 0, 0.5, 0.245, 7.0)
            box(o, 'DECO_hatch__' + WORN, 0, -0.2, q * 3.25, 6.1, 0.24, 0.5)
        b.hub(f'lift{k}', at[0], 0, at[1], yaw)
        for s in range(8):
            u0, u1 = -3 + s * 0.75 + 0.02, -3 + (s + 1) * 0.75 - 0.02
            wood = ('Wood_7d5f42', 'Wood_6e5138', 'Wood_8b6a48')[s % 3]
            b.solid(f'HUB_lift{k}_deck__{wood}', [[(u0, 0, -3), (u1, 0, -3), (u1, 1, 3), (u0, 1, 3)], [(u0, 0, 3), (u1, 0, 3), (u1, 1, 3), (u0, 1, 3)]], ((u0 + u1) / 2, 0.3, 0.5))
        for q in (-1, 1):
            b.solid(f'HUB_lift{k}_deck__Wood_54422f', [[(q * 3, 0, -3), (q * 3, 0, 3), (q * 3, 1, 3)]], (0, 0.2, 1))
        for e in (-1.9, 0.2, 2.3):
            h = lambda z: (z + 3) / 6 + 0.02
            b.solid(f'HUB_lift{k}_iron__Metal_3a4146', [[(-3, h(e), e), (3, h(e), e), (3, h(e + 0.35), e + 0.35), (-3, h(e + 0.35), e + 0.35)]], (0, -9, e))
    spina(b)
    # the podium: dressed stone, a cornice, sockets where a net once hung
    wall, out = oval(1.04, 112, -0.1)
    n = len(wall)
    gate = lambda i: min(i, n - i) < 2 or abs(i - n / 2) < 2
    for i in range(n):
        j = (i + 1) % n
        x, z = (wall[i][0] + wall[j][0]) / 2, (wall[i][1] + wall[j][1]) / 2
        w, yaw = math.dist(wall[i], wall[j]), math.degrees(math.atan2(-(wall[j][1] - wall[i][1]), wall[j][0] - wall[i][0]))
        nx, nz = (out[i][0] + out[j][0]) / 2, (out[i][1] + out[j][1]) / 2
        b.box('SOLID_podium__' + (STONE if i % 9 else 'Stone_a39272_runs'), x + nx * 0.9, -0.6, z + nz * 0.9, w + 0.12, 4.1, 1.8, yaw)
        b.box('DECO_podiumtrim__' + PALE, x + nx * 0.8, 3.5, z + nz * 0.8, w + 0.1, 0.45, 2.3, yaw, bottom=True)
        b.box('DECO_podiumtrim__' + PALE, x - nx * 0.0, -0.4, z - nz * 0.0, w + 0.1, 0.95, 0.5, yaw)
        b.box('COL_shut__none', x + nx * 0.9, 3, z + nz * 0.9, w + 0.3, 14, 1.8, yaw)
        if i % 4 == 2 and not gate(i):
            b.box('DECO_podiumtrim__' + PALE, x - nx * 0.06, 0.5, z - nz * 0.06, 0.9, 3.0, 0.4, yaw)
        if i % 8 == 0 and not gate(i) and not gate(j):
            o = At(b, x, 0, z, math.degrees(math.atan2(-nx, -nz)))
            box(o, 'DECO_doors__' + DEEP, 0, 0, 0.02, 1.9, 2.3, 0.1)
            box(o, 'DECO_doors__' + PALE, 0, 2.3, 0.05, 2.7, 0.4, 0.5, bottom=True)
            for a in (-0.6, -0.2, 0.2, 0.6):
                box(o, 'DECO_doors__Metal_3a4146', a, 0, 0.12, 0.12, 2.3, 0.1)
            for a in (-1, 1):
                box(o, 'DECO_doors__' + PALE, a * 1.15, 0, 0.05, 0.4, 2.3, 0.5)
    lid(b, A + 5, B + 5)
    # two banks of seats with a walk and its wall between
    front, away = oval(1.04, 80, 2.0)
    fallen = lambda x, z: 0.45 < math.atan2(z / B, x / A) + 0.12 * fbm(x, z, 9, 3) < 1.05
    box_at = lambda x, z: abs(x) < 11 and z > 0
    terrace(b, front, away, 11, 0.5, 0.86, 4.1, 0, True, WORN, 'Plaster_bfb08f', 0.85, 13, 'cavea', skip=lambda x, z: box_at(x, z), roomy=0.62)
    y1, d1 = 4.1 + 10 * 0.5, 11 * 0.86 + 2.0
    walkway, away2 = oval(1.04, 80, d1)
    high, away3 = oval(1.04, 80, d1 + 2.2)
    for i in range(80):
        j = (i + 1) % 80
        q = lambda l, k, h: (l[k][0], h, l[k][1])
        b.solid('DECO_cavea__' + WORN, [[q(walkway, i, y1), q(walkway, j, y1), q(high, j, y1), q(high, i, y1)]], (walkway[i][0], -50, walkway[i][1]))
        m = (high[i][0] + away3[i][0] * 5, y1 + 1.5, high[i][1] + away3[i][1] * 5)
        b.solid('DECO_cavea__' + STONE, [[q(high, i, y1), q(high, j, y1), q(high, j, y1 + 3.2), q(high, i, y1 + 3.2)]], m)
        if i % 4 == 1:
            x, z = (high[i][0] + high[j][0]) / 2, (high[i][1] + high[j][1]) / 2
            o = At(b, x, y1, z, math.degrees(math.atan2(-away3[i][0], -away3[i][1])))
            box(o, 'DECO_doors__' + DEEP, 0, 0, 0.02, 1.7, 2.4, 0.1)
            box(o, 'DECO_doors__' + PALE, 0, 2.4, 0.05, 2.4, 0.35, 0.4, bottom=True)
    empty = lambda x, z: fallen(x, z) or box_at(x, z)
    terrace(b, high, away3, 9, 0.62, 0.86, y1 + 3.2, 0, True, WORN, 'Plaster_b5a582', 0.72, 13, 'cavea', skip=empty, roomy=0.64)
    y2, d2 = y1 + 3.2 + 8 * 0.62, d1 + 2.2 + 9 * 0.86
    # the top arcade, open to the sky; outside three storeys of it to the ground
    bays = 78
    ring, away = oval(1.04, bays, d2 + 0.6)
    mid = lambda i: (ring[i][0], ring[i][1])
    gone = lambda i: fallen(*mid(i)) or fallen(*mid((i + 1) % bays))
    arcade(b, ring, away, y2, 7.2, 0.62, skip=gone, back=None, both=True, part='crown', thick=1.5)
    face, away = oval(1.04, bays, d2 + 5.6)
    flip = [(-x, -z) for x, z in away]
    for k, (y, h) in enumerate(((-0.6, 7.4), (7.2, 7.0), (14.6, 7.0))):
        arcade(b, face, flip, y, h, 0.6, skip=(lambda i: gone(i)) if k == 2 else None, part='outside', seg=4, thick=2.0)
    for i in range(bays):
        j = (i + 1) % bays
        top = y2 if gone(i) else 22.0
        y = y2
        f = [(ring[i][0], y, ring[i][1]), (ring[j][0], y, ring[j][1]), (face[j][0], min(y, 21.9), face[j][1]), (face[i][0], min(y, 21.9), face[i][1])]
        b.solid('DECO_cavea__' + WORN, [f], (f[0][0], -60, f[0][2]))
        if gone(i) or gone(j):
            # what is left of it, in steps
            for s in range(3):
                t = (s + 0.5) / 3
                h = max(0.3, 3.2 * (0.5 + fbm(i * 3.1 + s, 2, 1.7, 3) * 1.6))
                b.box('DECO_crown__' + STONE, ring[i][0] + (ring[j][0] - ring[i][0]) * t, y2, ring[i][1] + (ring[j][1] - ring[i][1]) * t, 1.9, h, 1.4,
                      math.degrees(math.atan2(-(ring[j][1] - ring[i][1]), ring[j][0] - ring[i][0])))
    # masts on the wall and the sails hung from them, over the west and south
    for i in range(0, bays, 2):
        if gone(i):
            continue
        p, v = ring[i], oval(1.04, bays, d2 + 0.6)[1][i]
        beam(b, 'DECO_masts__Wood_6e5138', (p[0] + v[0], y2 + 5, p[1] + v[1]), (p[0] + v[0], y2 + 13.5, p[1] + v[1]), 0.42)
        t = math.degrees(math.atan2(p[1], p[0])) % 360
        k = (i + 2) % bays
        if not (110 < t < 352) or gone(k):
            continue
        r, u = ring[k], oval(1.04, bays, d2 + 0.6)[1][k]
        colour = ('Fabric_cbb48a', 'Fabric_9a4634', 'Fabric_d8c9a6')[i // 2 % 3]
        rows = []
        for s in range(6):
            f = s / 5
            inward, h = 13.5 * f, y2 + 12.6 - 3.4 * f - 1.6 * math.sin(math.pi * f)
            rows.append([(p[0] + (v[0] * (1 - inward)), h, p[1] + v[1] * (1 - inward)), (r[0] + u[0] * (1 - inward), h, r[1] + u[1] * (1 - inward))])
        for lo, hi in zip(rows, rows[1:]):
            f = [lo[0], lo[1], hi[1], hi[0]]
            b.solid('DECO_sails__' + colour, [f], (f[0][0], -90, f[0][2]))
            b.solid('DECO_sails__' + colour, [[(a, c - 0.06, d) for a, c, d in f]], (f[0][0], 190, f[0][2]))
    for s in (-1, 1):
        gatehouse(b, s)
    tribune(b)
    town_of_stone(b, d2 + 5.6)
    for i in range(12):
        t = i / 12 * math.pi * 2 + 0.2
        x, z = A * 0.78 * math.cos(t), B * 0.78 * math.sin(t)
        b.point('start', x, sand(x, z) + 0.6, z, math.degrees(math.atan2(-x, -z)))
    b.air = dict(style='Day', sun=[44, -34, 0], sunColour='FFEBC4', sunPower=1.75, fog='D2C6AC', haze=0.0012, sky='4E8CC8', above='93AFCB', side='CDB890', under='7A6444', reach=800)


def spina(b):
    """The long wall down the middle in four runs, with what stands on it, and the broken things on the sand."""
    for x in RUNS:
        b.box('SOLID_spina__' + STONE, x, -0.3, 0, 9.7, 1.55, 2.3)
        b.box('DECO_spina__' + PALE, x, -0.3, 0, 10, 0.62, 2.6)
        b.box('DECO_spina__' + PALE, x, 1.2, 0, 10, 0.2, 2.6, bottom=True)
        b.box('COL_spina__none', x, -0.3, 0, 10, 1.7, 2.6)
        for k in range(5):
            b.box('DECO_spina__' + PALE, x - 4 + k * 2, 0.3, 0, 0.3, 0.95, 2.46)
    for i, x in enumerate((-37.5, -30.5, -18.5, -11.5, 11.5, 18.5, 30.5, 37.5)):
        broken = i in (1, 4, 6)
        b.box('DECO_statues__' + PALE, x, 1.4, 0, 1.5, 1.1, 1.5)
        b.box('DECO_statues__' + STONE, x, 2.5, 0, 1.2, 0.3, 1.2, bottom=True)
        b.box('COL_spina__none', x, 1.4, 0, 1.4, 5.2, 1.4)
        if broken:
            b.cylinder('DECO_statues__Concrete_cdc4b2', x, 2.8, 0, 0.46, 2.2 + 0.5 * (i % 3), 12, 0.4)
            continue
        figure(b, x, 2.8, 0, 0 if i % 2 == 0 else 180)
    for x in (-34, 34):
        b.box('DECO_statues__Plaster_b98a70', x, 1.4, 0, 1.9, 1.0, 1.9)
        b.box('DECO_statues__Plaster_a9745c_runs', x, 2.4, 0, 1.5, 8.4, 1.5, taper=0.36)
        b.box('DECO_statues__Brushed_c9a24a', x, 10.8, 0, 0.96, 0.9, 0.96, taper=0.98)
        b.box('COL_spina__none', x, 1.4, 0, 1.5, 9, 1.5)
    for k, (x, z) in enumerate(((36, 14), (-36, -14), (-26, 10), (26, -10))):
        b.cylinder('SOLID_cover__Concrete_cdc4b2', x, -0.3, z, 1.25, 0.75, 20, 1.25)
        b.cylinder('SOLID_cover__Concrete_bdb29c', x, 0.45, z, 1.02, 1.1 + 0.3 * (k % 2), 20, 0.98)
        for j in range(20):
            a = 2 * math.pi * j / 20
            b.box('DECO_cover__Concrete_d8cfbc', x + 1.0 * math.cos(a), 0.45, z + 1.0 * math.sin(a), 0.1, 1.05, 0.14, -math.degrees(a))
        for j in range(3):
            stone(b, 'DECO_cover__Concrete_bdb29c', x + 1.7 * math.cos(j * 2.2 + k), 0.06, z + 1.7 * math.sin(j * 2.2 + k), 0.34 - 0.06 * j, 0.7, j + k)
    for x, z, yaw in ((-13, 20, 72), (13, -20, 250)):
        o = At(b, x, 0, z, yaw)
        N = 16
        for q in (-1, 1):
            c = (q * 1.05, 0.72, -0.3)
            tilt = 0.35 if q > 0 else 0
            for k in range(N):
                a, d = [2 * math.pi * (k + e) / N for e in (0, 1)]
                beam(o, 'SOLID_cover__Wood_6e5138', (c[0] + tilt * math.cos(a), c[1] + 0.72 * math.cos(a), c[2] + 0.72 * math.sin(a)), (c[0] + tilt * math.cos(d), c[1] + 0.72 * math.cos(d), c[2] + 0.72 * math.sin(d)), 0.14)
            for k in range(4):
                a = math.pi * k / 4
                beam(o, 'DECO_cover__Wood_8b6a48', (c[0] + tilt * math.cos(a), c[1] + 0.7 * math.cos(a), c[2] + 0.7 * math.sin(a)), (c[0] - tilt * math.cos(a), c[1] - 0.7 * math.cos(a), c[2] - 0.7 * math.sin(a)), 0.1)
        box(o, 'SOLID_cover__Wood_8b6a48', 0, 0.55, -0.3, 1.6, 0.16, 1.5, bottom=True)
        for k in range(7):
            a = math.radians(-90 + 30 * k)
            f = [(0.85 * math.sin(a), 0.7, -0.3 + 0.95 * math.cos(a)), (0.85 * math.sin(a + 0.5), 0.7, -0.3 + 0.95 * math.cos(a + 0.5))] if k < 6 else None
            if f:
                panel(o, 'SOLID_cover__Paint_8f3428', [f[0], f[1], (f[1][0], 1.7, f[1][2]), (f[0][0], 1.7, f[0][2])], 0.1)
                beam(o, 'DECO_cover__Brushed_c9a24a', (f[0][0], 1.72, f[0][2]), (f[1][0], 1.72, f[1][2]), 0.13)
        beam(o, 'SOLID_cover__Wood_6e5138', (0, 0.6, 0.5), (0.3, 0.12, 3.1), 0.17)


def figure(b, x, y, z, yaw):
    """A robed stone man with a spear hand up; whole from a car, nothing close to."""
    o, m = At(b, x, y, z, yaw), 'DECO_statues__Concrete_cdc4b2'
    ring = lambda h, a, d: [(a * math.cos(2 * math.pi * i / 10), h, d * math.sin(2 * math.pi * i / 10)) for i in range(10)]
    body = [(0, 0.5, 0.4), (0.9, 0.38, 0.32), (1.55, 0.34, 0.27), (2.1, 0.48, 0.3), (2.35, 0.4, 0.26), (2.45, 0.14, 0.14), (2.58, 0.15, 0.15)]
    for (h, a, d), (k, c, e) in zip(body, body[1:]):
        P, Q = ring(h, a, d), ring(k, c, e)
        for i in range(10):
            o.solid(m, [[P[i], P[(i + 1) % 10], Q[(i + 1) % 10], Q[i]]], (0, (h + k) / 2, 0))
    b.ball(m, *o.p((0, 2.8, 0.03)), 0.24, 10, 1.2)
    beam(o, m, (0.44, 2.2, 0), (0.78, 2.0, 0.3), 0.19)
    beam(o, m, (0.78, 2.0, 0.3), (0.84, 2.75, 0.42), 0.15)
    beam(o, m, (-0.45, 2.2, 0), (-0.5, 1.5, 0.3), 0.2)
    beam(o, 'DECO_statues__Brushed_8f7a45', (0.84, 0.1, 0.45), (0.84, 3.7, 0.45), 0.09)


def gatehouse(b, s):
    """The gates at both ends of the long axis: a great arch over a portcullis, towers, banners."""
    o = At(b, s * (A * 1.04), 0, 0, -90 * s)
    for q in (-1, 1):
        box(o, 'DECO_gates__' + STONE, q * 5.4, -0.5, -1.2, 3.6, 13.5, 4.2)
        box(o, 'DECO_gates__' + PALE, q * 5.4, 13, -1.2, 4.3, 0.8, 4.9, bottom=True)
        box(o, 'DECO_gates__' + PALE, q * 5.4, 4.0, -1.2, 3.9, 0.5, 4.5, bottom=True)
        for e in (-1.3, 0, 1.3):
            box(o, 'DECO_gates__' + PALE, q * 5.4 + e, 13.8, 0.7, 0.8, 0.9, 0.6)
        box(o, 'DECO_banners__Fabric_8f3428', q * 5.4, 5.4, 0.98, 1.9, 6.8, 0.07, bottom=True)
        box(o, 'DECO_banners__Brushed_c9a24a', q * 5.4, 12.2, 1.0, 2.3, 0.2, 0.2, bottom=True)
        box(o, 'DECO_banners__Brushed_c9a24a', q * 5.4, 6.2, 1.03, 1.9, 0.24, 0.05, bottom=True)
    N, r = 12, 3.6
    box(o, 'DECO_doors__' + DEEP, 0, 0, 0.0, 7.2, 8.2, 0.1)
    for k in range(N):
        a, c = [math.pi * (k + e) / N for e in (0, 1)]
        P = lambda t, rr, e: (-rr * math.cos(t), 4.4 + rr * math.sin(t), e)
        o.solid('DECO_gates__' + (PALE if k % 2 else STONE), [[P(a, r, 0.75), P(c, r, 0.75), P(c, r + 1, 0.75), P(a, r + 1, 0.75)], [P(a, r, 0.75), P(c, r, 0.75), P(c, r, 0), P(a, r, 0)]], P((a + c) / 2, r + 0.5, 0.2))
    o.solid('DECO_gates__' + STONE, [[(-3.7, 8.2, 0.55), (3.7, 8.2, 0.55), (3.7, 11.5, 0.55), (-3.7, 11.5, 0.55)], [(-3.7, 11.5, 0.55), (3.7, 11.5, 0.55), (3.7, 11.5, -3), (-3.7, 11.5, -3)]], (0, 10, -1))
    box(o, 'DECO_gates__' + PALE, 0, 11.5, -0.4, 7.6, 0.6, 2.6, bottom=True)
    for k in range(9):
        e = -3.2 + k * 0.8
        h = 4.4 + math.sqrt(max(0, r * r - e * e))
        box(o, 'DECO_doors__Wood_4f3b28', e, 0, 0.16, 0.26, h, 0.2)
    for u in (0.9, 2.3, 3.7, 5.1):
        box(o, 'DECO_doors__Metal_3a4146', 0, u, 0.3, 6.9, 0.18, 0.12, bottom=True)


def tribune(b):
    """Where the giver of the games sits: a porch of columns over the north wall."""
    o = At(b, 0, 0, B * 1.04 + 0.2, 180)
    box(o, 'DECO_tribune__' + STONE, 0, 2.5, -5.5, 21, 2.8, 11)
    box(o, 'DECO_tribune__' + PALE, 0, 5.3, -5.3, 21.6, 0.4, 11.4, bottom=True)
    for k in range(6):
        e = -9 + k * 3.6
        for d in (-0.6, -7.5):
            b.lathe('DECO_tribune__Concrete_d8cfbc', *o.p((e, 5.7, d)), [(0.62, 0), (0.62, 0.2), (0.45, 0.35), (0.4, 5.0), (0.55, 5.3), (0.66, 5.45), (0.66, 5.65)], 12)
    box(o, 'DECO_tribune__' + PALE, 0, 11.35, -4.1, 20.4, 1.1, 8.6, bottom=True)
    for d, e in ((0.3, 1), (-8.5, -1)):
        o.solid('DECO_tribune__' + PALE, [[(-10.6, 12.45, d), (10.6, 12.45, d), (0, 15.4, d)]], (0, 12.5, d - e))
    for q in (-1, 1):
        o.solid('DECO_tribune__Roof_a8603f', [[(q * 11, 12.4, 0.6), (0, 15.7, 0.6), (0, 15.7, -8.8), (q * 11, 12.4, -8.8)]], (0, 0, -4))
        box(o, 'DECO_banners__Fabric_6f2f4a', q * 7.2, 5.9, -0.95, 2.6, 5.0, 0.1, bottom=True)
    for q in (-3.8, 0, 3.8):
        box(o, 'DECO_banners__Fabric_8f3428', q, 2.4, 0.35, 2.6, 2.9, 0.08, bottom=True)
        box(o, 'DECO_banners__Brushed_c9a24a', q, 2.7, 0.38, 2.6, 0.25, 0.06, bottom=True)
    box(o, 'DECO_tribune__Paint_8f3428', 0, 5.7, -3.6, 1.7, 1.2, 1.5)
    box(o, 'DECO_tribune__Brushed_c9a24a', 0, 5.7, -4.5, 2.1, 3.1, 0.4)
    for k in range(13):
        e = -8 + k * 1.33
        if abs(e) > 1.6:
            p = o.p((e, 5.7, -2.2 - (k % 3) * 0.9))
            fan(b, *p, *(lambda q: (q[0] - o.o[0], q[2] - o.o[2]))(o.p((0, 0, 1))), k % 3 != 0, part='DECO_fanscavea')


def cypress(b, x, z, y, h):
    b.lathe('DECO_cypress__Turf_3f5230', x, y, z, [(0.1, 0), (h * 0.1, h * 0.12), (h * 0.125, h * 0.35), (h * 0.1, h * 0.62), (h * 0.05, h * 0.87), (0, h)], 8)


def town_of_stone(b, off):
    """Streets, houses under tiles, a temple on its hill, the aqueduct."""
    height = lambda x, z: -0.5 + 52 * smooth(230, 640, math.hypot(x, z) + 90 * fbm(x, z, 190, 3)) * (0.6 + 1.0 * fbm(x, z, 170, 8)) + 15 * smooth(70, 0, math.hypot(x - 170, z - 130))
    edge = oval(1.04, 60, off + 16)[0]
    plaza = lambda x, z: inside((x, z), edge)
    road = lambda x, z: min(abs(x * 0.96 + z * 0.28 - 8), abs(z - 0.12 * x + 4), abs(x * 0.6 - z * 0.8 - 60)) < 4.5

    def tone(x, z, y, up):
        r = math.hypot(x, z)
        if plaza(x, z) or road(x, z) and r < 420:
            return 'Paver_a8987a'
        if r < 240:
            return 'Gravel_a8946e' if fbm(x, z, 22, 4) > -0.05 else None
        return 'Turf_6f7448' if fbm(x, z, 80, 2) > 0.1 else 'Straw_ab9152' if fbm(x, z, 60, 7) > 0.05 else None
    core = oval(1.04, 60, off - 3)[0]
    b.land(height, 'Turf_8f8a58', 900, 7, paint=tone, hole=lambda x, z: inside((x, z), core))
    rnd, put = b.random, []
    for k in range(900):
        a, r = rnd.uniform(0, 6.283), rnd.uniform(0, 1) ** 0.7 * 170 + 88
        x, z = r * math.cos(a) * 1.1, r * math.sin(a)
        if plaza(x, z) or road(x, z) or len(put) >= 170 or any(math.dist((x, z), p) < 13.5 for p in put) or math.hypot(x - 170, z - 130) < 44:
            continue
        put.append((x, z))
        w, d, h, yaw = rnd.uniform(8, 11), rnd.uniform(9, 14), rnd.choice([4.2, 7, 7, 9.8]), rnd.choice([16, 106, 196, 286]) + rnd.uniform(-6, 6)
        y = height(x, z) - 1.5
        wall = rnd.choice(['Plaster_d2bd94_runs', 'Plaster_c79c70_runs', 'Plaster_ddd0b2_runs', 'Plaster_b9785a_runs', 'Brick_a8694c'])
        b.box('DECO_city__' + wall, x, y, z, w, h + 1.5, d, yaw)
        b.gable('DECO_cityroofs__' + rnd.choice(['Roof_a8603f', 'Roof_96503a', 'Roof_b5714a']), x, y + h + 1.5, z, w, w * 0.2, d, yaw, 0.7)
        o = At(b, x, y + 1.5, z, yaw)
        for q in (-1, 1):
            o.solid('DECO_city__' + wall, [[(-w / 2, h, q * d / 2), (w / 2, h, q * d / 2), (0, h + w * 0.2, q * d / 2)]], (0, h, 0))
            for s in range(int(h / 2.8)):
                for e in (-1, 0, 1):
                    box(o, 'DECO_citywindows__Paint_3a3029', q * (w / 2 + 0.01), 0.9 + s * 2.8, e * d * 0.3, 0.08, 1.3, 0.9, bottom=True)
                    if e:
                        box(o, 'DECO_citywindows__Paint_3a3029', e * w * 0.25, 0.9 + s * 2.8, q * (d / 2 + 0.01), 0.9, 1.3, 0.08, bottom=True)
    # the temple
    y = height(170, 130)
    o = At(b, 170, y - 1, 130, 232)
    for k in range(4):
        box(o, 'DECO_temple__' + PALE, 0, k * 0.6, 0, 24 - k * 1.2, 0.6, 38 - k * 1.2)
    box(o, 'DECO_temple__' + PALE, 0, 2.4, 0, 12, 9, 24)
    for k in range(9):
        for q in (-1, 1):
            b.cylinder('DECO_temple__Concrete_d8cfbc', *o.p((q * 8.8, 2.4, -16 + k * 4)), 0.85, 9, 10, 0.72)
    for k in range(4):
        for q in (-1, 1):
            b.cylinder('DECO_temple__Concrete_d8cfbc', *o.p((-5.3 + k * 3.53, 2.4, q * 16)), 0.85, 9, 10, 0.72)
    box(o, 'DECO_temple__' + PALE, 0, 11.4, 0, 20, 1.8, 35, bottom=True)
    b.gable('DECO_temple__Roof_a8603f', *o.p((0, 13.2, 0)), 20, 4.4, 35, 232, 0.5)
    for q in (-1, 1):
        o.solid('DECO_temple__' + PALE, [[(-10, 13.2, q * 17.4), (10, 13.2, q * 17.4), (0, 17.5, q * 17.4)]], (0, 14, 0))
    # the aqueduct, across the south-west to the hills
    p, q = (-330, -40), (20, -260)
    n = 38
    line = [(p[0] + (q[0] - p[0]) * k / n, p[1] + (q[1] - p[1]) * k / n) for k in range(n + 1)]
    d = math.dist(p, q)
    side = [((q[1] - p[1]) / d, -(q[0] - p[0]) / d)] * (n + 1)
    for y, h in ((-2, 13), (11.4, 9)):
        arcade(b, line + [(9999, 9999)], side + [(0, 1)], y, h, 0.7, thick=3, part='aqueduct', back=None, both=True, skip=lambda i: i >= n, seg=5)
    for k in range(70):
        a, r = rnd.uniform(0, 6.283), rnd.uniform(100, 330)
        x, z = r * math.cos(a), r * math.sin(a)
        if not plaza(x, z) and not road(x, z) and all(math.dist((x, z), s) > 8 for s in put):
            cypress(b, x, z, height(x, z) - 0.4, rnd.uniform(8, 15))
    b.scatter(['Art/Flora/StreetTree_Umbrella'], 70, lambda x, z: math.hypot(x, z) > 100 and not plaza(x, z) and not road(x, z) and all(math.dist((x, z), s) > 9 for s in put), height, 11, (1.3, 2.3), 380)


# --- the skate park by the sea ----------------------------------------------------------------------------------------------------

HX, HZ, CUT = 78.0, 54.0, 16.0
OCT = [(HX - CUT, HZ), (-HX + CUT, HZ), (-HX, HZ - CUT), (-HX, CUT - HZ), (-HX + CUT, -HZ), (HX - CUT, -HZ), (HX, CUT - HZ), (HX, HZ - CUT)]


def skate(b):
    """A skate plaza on the front: three poured bowls, two spines, rails and palms, hotels along the boulevard behind it, the beach, a pier and
    its wheel before it. The ground is the game's own mesh (PartyPlans/derby_skate.ground.json)."""
    import json, os
    b.material('Crowd', 'Art/Arenas/Party/M_CrowdFair')
    g = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'PartyPlans', 'derby_skate.ground.json')))
    v = [tuple(g['vertices'][i:i + 3]) for i in range(0, len(g['vertices']), 3)]
    b.lay([dict(poly=OCT, y=0)])
    owner = {}
    for k in range(0, len(g['triangles']), 3):
        f = [v[i] for i in g['triangles'][k:k + 3]]
        m = [sum(p[i] for p in f) / 3 for i in range(3)]
        flat = max(abs(p[1]) for p in f) < 0.003
        if flat:
            part = 'FLOOR_Concrete_deck__Slab_b3aea2'
        elif m[1] > 0:
            part = 'FLOOR_Concrete_smooth_spine__Screed_a59f94'
        else:
            low = -3 if math.hypot(m[0], m[2]) < 30 else -1.8
            t = m[1] / low
            part = 'FLOOR_Concrete_smooth_bowl__' + ('Screed_d5cfc0' if t < 0.1 else 'Screed_86aaac' if t < 0.62 else 'Screed_76999f' if t < 0.97 else 'Screed_a9bdb6')
        b.solid(part, [f], (m[0], m[1] - 30, m[2]))
        for i in range(3):
            key = tuple(sorted((tuple(round(c, 2) for c in f[i]), tuple(round(c, 2) for c in f[(i + 1) % 3]))))
            owner.setdefault(key, []).append(flat)
    # steel coping where the deck turns down
    for (p, q), who in owner.items():
        if len(who) == 2 and who[0] != who[1] and math.dist(p, q) > 0.05:
            beam(b, 'DECO_coping__Brushed_a9aeb0', (p[0], p[1] + 0.03, p[2]), (q[0], q[1] + 0.03, q[2]), 0.17)
    dry = lambda x, z: inside((x, z), OCT) and math.hypot(x / 29.5, z / 26.5) > 1
    # where the ground is not level, in squares of 1.2 m
    cells = set()
    for k in range(0, len(g['triangles']), 3):
        f = [v[i] for i in g['triangles'][k:k + 3]]
        if max(abs(p[1]) for p in f) > 0.01:
            for i in range(6):
                for j in range(6 - i):
                    u, w = i / 5, j / 5
                    cells.add(tuple(int((f[0][e] * (1 - u - w) + f[1][e] * u + f[2][e] * w) // 1.2) for e in (0, 2)))
    level = lambda x, z: inside((x, z), OCT) and not any((int(x // 1.2) + i, int(z // 1.2) + j) in cells for i in (-1, 0, 1) for j in (-1, 0, 1))
    open_ = lambda x, z: dry(x, z) and level(x, z)
    # the deck was poured in bays: joints, and some bays of another day
    for i in range(-10, 10):
        for j in range(-7, 7):
            x, z = i * 8 + 4, j * 8 + 4
            if all(open_(x + a, z + c) for a in (-4, 0, 4) for c in (-4, 0, 4)):
                tone = (i * 7 + j * 13 + i * j) % 7
                if tone in (1, 4):
                    b.solid('DECO_lines__' + ('Screed_a19c90' if tone == 1 else 'Slab_c0bbae'), [[(x - 3.96, 0.012, z - 3.96), (x + 3.96, 0.012, z - 3.96), (x + 3.96, 0.012, z + 3.96), (x - 3.96, 0.012, z + 3.96)]], (x, -50, z))
    for axis in (0, 1):
        for k in range(-9, 10):
            for m in range(-19, 19):
                a, c = m * 4, m * 4 + 4
                P = [(k * 8, a), (k * 8, c)] if axis == 0 else [(a, k * 8), (c, k * 8)]
                if all(open_(*e) for e in P):
                    strip(b, 'Concrete_7f7b72', P[0], P[1], 0.09, 0.016)
    # broad bands of court paint round the big bowl, worn
    for r, w, colour in ((1.13, 1.5, 'Paint_c96f4a'), (1.22, 0.8, 'Paint_e2d6b8'), (1.29, 0.5, 'Paint_4f8a94')):
        n = 72
        for k in range(n):
            a, c = [2 * math.pi * (k + e) / n for e in (0, 1)]
            P = lambda t, o: ((28 * r + o) * math.cos(t), (25 * r + o) * math.sin(t))
            q = [P(a, 0), P(c, 0), P(c, w), P(a, w)]
            if all(level(*e) for e in q):
                b.solid('DECO_lines__' + colour, [[(e[0], 0.02, e[1]) for e in q]], (q[0][0], -50, q[0][1]))
    marks = ((-60, 44), (-20, 44), (-40, 34)), ((66, -10), (60, -44), (72, -30)), ((-70, 24), (-44, 4), (-50, 24))
    from SumoPlaces import tyre_marks
    tyre_marks(b, *marks, on='Slab_8d887d')
    # the wall round it: low, capped in timber, painted panels here and there
    ring = OCT + OCT[:1]
    for k, (x, z, yaw, w) in enumerate(bars(walk(ring, 7.5))):
        o = At(b, x, 0, z, yaw)
        d = -0.68 if (o.p((0, 0, 1))[0] * x + o.p((0, 0, 1))[2] * z) < (x * x + z * z) else 0.68
        box(o, 'SOLID_wall__Concrete_aaa499_runs', 0, -0.3, d, w + 0.3, 1.55, 1.1)
        box(o, 'DECO_wallcap__Wood_a07e58', 0, 1.25, d, w + 0.3, 0.14, 1.4, bottom=True)
        if k % 4 == 1:
            box(o, 'DECO_wall__' + ('Paint_c96f4a', 'Paint_4f8a94', 'Paint_d9b25c')[k // 4 % 3], 0, 0.12, d * 0.2, w * 0.82, 0.86, 0.06)
    shut(b, [(x * 1.004, z * 1.004) for x, z in ring], 0, 18)
    lid(b, HX + 2, HZ + 2, 17.4)
    for x, z, yaw in g['rails']:
        o = At(b, x, 0, z, yaw)
        for q in (-3.6, 0, 3.6):
            box(o, 'SOLID_rail__Metal_3f474c', 0, -0.1, q, 0.28, 0.85, 0.28)
            box(o, 'DECO_rail__Metal_3f474c', 0, 0, q, 0.7, 0.06, 0.7)
        box(o, 'SOLID_rail__Paint_c96f4a', 0, 0.7, 0, 0.36, 0.17, 8, bottom=True)
        box(o, 'COL_rail__none', 0, -0.2, 0, 0.5, 1.05, 8)
    for k, (x, z) in enumerate(g['planters']):
        b.box('SOLID_planter__Concrete_c0bbae_runs', x, -0.2, z, 3.9, 0.9, 3.9, taper=0.03)
        b.box('DECO_planter__Wood_a07e58', x, 0.7, z, 4.1, 0.16, 4.1, bottom=True)
        b.box('DECO_planter__Turf_5f7438', x, 0.8, z, 2.7, 0.14, 2.7, taper=0.2)
        palm(b, x, 0.7, z, 7.6 + k % 3, k * 47)
    front(b)
    for x, z in g['spawns']:
        b.point('start', x, 0.6, z, math.degrees(math.atan2(-x, -z)))
    b.air = dict(style='Day', sun=[31, 28, 0], sunColour='FFE6BE', sunPower=1.6, fog='C6D2D4', haze=0.0011, sky='3F8AC6', above='8FB2CC', side='CFC4A8', under='8A7C62', reach=900)
    b.water_look = dict(shallow='3FA0A0', deep='135368', clarity=2.2, ripple=0.34, foam=0.5, wave=0.3)


def palm(b, x, y, z, high, yaw, size=1.0):
    """A leaning trunk in rings and a dozen fronds folded along their rib."""
    a = math.radians(yaw)
    lean = lambda t: (x + 0.9 * math.cos(a) * t * t, y + high * t, z + 0.9 * math.sin(a) * t * t)
    for k in range(6):
        p, q = lean(k / 6), lean((k + 1) / 6)
        r0, r1 = (0.3 - 0.022 * k) * size, (0.25 - 0.022 * k) * size
        P, Q = [[(c[0] + r * math.cos(i * math.pi / 4), c[1], c[2] + r * math.sin(i * math.pi / 4)) for i in range(8)] for c, r in ((p, r0), (q, r1))]
        for i in range(8):
            b.solid('DECO_palms__Bark_8d7658', [[P[i], P[(i + 1) % 8], Q[(i + 1) % 8], Q[i]]], ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2, (p[2] + q[2]) / 2))
    top = lean(1)
    for k in range(13):
        t, up = a + k * 2.4, 0.95 - 0.1 * k
        long, rib = (3.5 + 0.5 * math.sin(k * 5.1)) * size, []
        for s in range(5):
            f = s / 4
            out = long * f * (1 - 0.1 * f)
            rib.append((top[0] + math.cos(t) * out, top[1] + long * (up * f * 0.55 - 0.72 * f * f), top[2] + math.sin(t) * out, 0.52 * size * math.sin(math.pi * min(0.97, 0.12 + 0.86 * f)) + 0.03))
        for p, q in zip(rib, rib[1:]):
            for e in (-1, 1):
                edge = lambda c: (c[0] - math.sin(t) * c[3] * e, c[1] - c[3] * 0.5, c[2] + math.cos(t) * c[3] * e)
                f = [p[:3], q[:3], edge(q), edge(p)]
                b.solid('DECO_palms__Straw_' + ('5d7a3a' if k % 3 else '7f8a45'), [f], (f[0][0], f[0][1] - 50, f[0][2]))
                b.solid('DECO_palms__Straw_4a6431', [[(c[0], c[1] - 0.02, c[2]) for c in f]], (f[0][0], f[0][1] + 50, f[0][2]))


def front(b):
    """What lies round the park: boards, sand and the sea to the north; lawns, the boulevard and its hotels to the south; headlands both ways."""
    SEA_ = -4.4
    shore = lambda x: max(80, 152 + 9 * math.sin(x / 70) - 0.0006 * x * x)

    def ground(x, z):
        y = -0.1
        if z > 66:
            y = -0.1 - 1.0 * smooth(66, 72, z) - 5.2 * smooth(84, shore(x) + 40, z) + 0.2 * fbm(x, z, 9, 4) * smooth(74, 84, z)
        y += 70 * smooth(150, 480, -z + 0.10 * abs(x) + 60 * fbm(x, z, 180, 5)) * (0.5 + 0.9 * fbm(x, z, 170, 9))
        y += 46 * smooth(330, 620, abs(x) + 60 * fbm(x, z, 120, 7)) * smooth(210, 90, z) * (0.7 + 0.7 * fbm(x, z, 100, 2))
        return y

    def tone(x, z, y, up):
        if 66 < z and y < 5:
            return 'Sand_b9a67f_damp' if z > shore(x) - 24 + 5 * fbm(x, z, 14) else None
        if z > 54 or abs(x) < 92 and -66 < z:
            return 'Wood_a98a66' if abs(x) < 130 else 'Turf_78854a'
        if -92 < z < -78 and abs(x) < 420:
            return 'Asphalt_505152'
        if -98 < z < -72 and abs(x) < 420:
            return 'Paver_b7a892'
        if z > -150 and abs(x) < 260:
            return 'Paver_a89c88' if z < -98 else 'Turf_6f8446'
        return 'Cliff_a8927a' if up < 0.86 else 'Turf_5d6c3e' if fbm(x, z, 60, 3) > 0 else 'Turf_7c8350'
    b.land(ground, 'Sand_d6c49c', 860, 6, paint=tone, hole=lambda x, z: inside((x * 1.03, z * 1.04), OCT))
    sea(b, SEA_)
    dashes(b, 'Paint_dcd8cb', (-400, -85), (400, -85), 0.24, 3, 5, -0.05)
    # hotels shoulder to shoulder
    x, k = -232.0, 0
    while x < 232:
        w, h, d = b.random.choice([17, 20, 24, 28]), b.random.choice([13.2, 16.5, 19.8, 26.4, 33]), 20
        m, trim = ('Plaster_e3d3b4', 'Plaster_d9a98f', 'Plaster_b9cdc4', 'Plaster_e6dfd0', 'Plaster_d8bf86')[k % 5], ('Paint_4f8a94', 'Paint_c96f4a', 'Paint_e9e2d2')[k % 3]
        c = x + w / 2
        b.box('DECO_city__FacadeHotel', c, -0.3, -110, w - 1.5, h, d)
        b.box('DECO_cityfront__' + m, c, -0.3, -110, w - 1.0, 4.2, d + 1)
        b.box('DECO_cityfront__' + m, c, h - 0.5, -110, w - 0.8, 1.7, d + 0.8, bottom=True)
        b.box('DECO_cityfront__' + m, c, -0.3, -99.4, 3.2, h + 4.2, 1.6)
        b.box('DECO_cityfront__' + trim, c, 1.0, -98.5, 0.9, h + 4.0, 0.5)
        for s in range(1, int(h / 3.3)):
            b.box('DECO_cityfront__' + trim, c, 3.9 + (s - 1) * 3.3, -99.7, w - 2, 0.22, 1.2, bottom=True)
        b.box('DECO_cityglass__Glass_2b3f4a', c, 0.4, -99.45, w - 3.4, 2.7, 0.1, bottom=True)
        b.box('DECO_cityfront__' + ('Fabric_c96f4a', 'Fabric_4f8a94', 'Fabric_e2d6b8')[(k + 1) % 3], c, 3.0, -98.2, w - 3, 0.2, 2.6, bottom=True)
        b.box('DECO_cityfront__Metal_8d9294', c - w * 0.2, h + 1.2, -112, 4, 2.2, 5)
        x += w + 0.5
        k += 1
    for i in range(44):
        x = -210 + i * 9.7
        if b.random.random() < 0.72:
            parked(b, x, -80.2 - 9.8 * (i % 2), 90 if i % 2 else 270, b.random.choice(PAINTS), -0.05, i % 5 == 0)
    for i in range(20):
        palm(b, -200 + i * 21 + b.random.uniform(-2, 2), -0.2, -74.5, b.random.uniform(8, 11), i * 77, 1.15)
    for i in range(13):
        palm(b, -84 + i * 14 + b.random.uniform(-3, 3), -0.2, 62.5, b.random.uniform(7.5, 10.5), i * 131, 1.1)
    for q in (-1, 1):
        for i in range(7):
            palm(b, q * (88 + b.random.uniform(0, 9)), -0.2, -45 + i * 15, b.random.uniform(7.5, 11), i * 61 + q, 1.1)
    # a stand on the lawn side, people along the boards
    line = [(-34 + 8.5 * i, -57.2) for i in range(9)]
    terrace(b, line, [(0, -1)] * 9, 9, 0.5, 0.9, 1.5, 0, step='Concrete_b9b3a5', seat='Paint_4f8a94', crowd=0.8, back='Corrugated_c98a5a', part='bench')
    for i in range(110):
        x = b.random.uniform(-62, 62)
        fan(b, x, -0.1, 56.4 + b.random.random() * 2.4, 0, -1, True, part='DECO_fansbench')
    for q in (-1, 1):
        for i in range(34):
            fan(b, q * (80.6 + b.random.random() * 2), -0.1, b.random.uniform(-36, 36), -q, 0, True, part='DECO_fansbench')
    b.prop(TS + 'TK_Stalls', -98, -0.1, -58, 200)
    b.prop(TS + 'TK_Stalls', 100, -0.1, -56, 165)
    # the beach
    for i in range(64):
        x, z = b.random.uniform(-230, 230), b.random.uniform(82, 124)
        if abs(x - 30) < 12 or abs(x + 42) < 7:
            continue
        y, c = ground(x, z), ('Fabric_c96f4a', 'Fabric_4f8a94', 'Fabric_e2c56c', 'Fabric_ece4d2')[i % 4]
        b.cylinder('DECO_beach__Wood_a07e58', x, y - 0.3, z, 0.06, 2.6, 6)
        for k in range(8):
            a, e = [2 * math.pi * (k + n) / 8 for n in (0, 1)]
            f = [(x, y + 2.75, z), (x + 1.7 * math.cos(a), y + 2.1, z + 1.7 * math.sin(a)), (x + 1.7 * math.cos(e), y + 2.1, z + 1.7 * math.sin(e))]
            for h in (-50, 50):
                b.solid('DECO_beach__' + (c if k % 2 else 'Fabric_ece4d2'), [[(p[0], p[1] - (0.02 if h > 0 else 0), p[2]) for p in f]], (x, y + h, z))
        for e in (-1, 1):
            o = At(b, x + e * 1.2, y, z, 10 * e)
            box(o, 'DECO_beach__Wood_c2a47c', 0, 0.3, 0, 0.7, 0.08, 1.9, bottom=True)
            panel(o, 'DECO_beach__Wood_c2a47c', [(-0.35, 0.35, -0.5), (0.35, 0.35, -0.5), (0.35, 0.95, -1.1), (-0.35, 0.95, -1.1)], 0.08)
    for x in (-42, 86):
        o = At(b, x, ground(x, 100), 100, 0)
        for q in (-1.5, 1.5):
            for e in (-1.5, 1.5):
                beam(o, 'DECO_guard__Wood_a07e58', (q * 1.2, -0.5, e * 1.2), (q, 3.1, e), 0.26)
        box(o, 'DECO_guard__Wood_a07e58', 0, 3.0, 0, 4.6, 0.2, 4.6, bottom=True)
        box(o, 'DECO_guard__Paint_c96f4a', 0, 3.2, 0.3, 3, 2.2, 2.6)
        box(o, 'DECO_guard__Glass_2b3f4a', 0, 4.1, 0.3, 3.1, 0.9, 2.2, bottom=True)
        box(o, 'DECO_guard__Paint_ece4d2', 0, 5.4, 0.3, 4.2, 0.24, 4, bottom=True)
        panel(o, 'DECO_guard__Wood_a07e58', [(-0.6, 3.0, -2.3), (0.6, 3.0, -2.3), (0.6, -0.2, -6.0), (-0.6, -0.2, -6.0)], 0.15)
    # the pier, its hall and the wheel
    for z in range(104, 232, 9):
        for q in (-1, 1):
            b.cylinder('DECO_pier__Wood_6e5a44', 30 + q * 6, -9, z, 0.42, 9.0, 8)
        b.box('DECO_pier__Wood_7d6248', 30, -0.9, z, 14, 0.5, 0.6, bottom=True)
    b.box('DECO_pier__Wood_a98a66', 30, -0.4, 166, 14, 0.4, 138, bottom=True)
    b.box('DECO_pier__Wood_a98a66', 30, -0.4, 222, 44, 0.4, 36, bottom=True)
    for q in (-1, 1):
        for e in (-1, 1):
            for z in (210, 222, 234):
                b.cylinder('DECO_pier__Wood_6e5a44', 30 + q * (9 + 6 * (e + 1)), -9, z, 0.45, 9, 8)
        for z in range(99, 204, 3):
            b.box('DECO_pier__Paint_ece4d2', 30 + q * 6.8, 0, z, 0.14, 1.1, 0.14)
        b.box('DECO_pier__Paint_ece4d2', 30 + q * 6.8, 1.0, 151, 0.16, 0.14, 105, bottom=True)
    b.box('DECO_pier__Plaster_e6dfd0', 30, 0, 176, 9, 4.4, 26)
    b.gable('DECO_pier__Roof_4f7f86', 30, 4.4, 176, 9, 2.6, 26)
    for q in (-1, 1):
        b.solid('DECO_pier__Plaster_e6dfd0', [[(25.5, 4.4, 176 + q * 13), (34.5, 4.4, 176 + q * 13), (30, 7.0, 176 + q * 13)]], (30, 5, 176))
        for e in range(-4, 5):
            b.box('DECO_pier__Glass_2b3f4a', 30 + q * 4.5, 1.0, 176 + e * 2.7, 0.1, 2.2, 1.6, bottom=True)
    wheel(b, 30, 222, 0)
    b.scatter(LEAVES, 90, lambda x, z: z < -128 and abs(x) < 420 or abs(x) > 300 and z < 60, ground, 9, (1.2, 2.2), 460)
    for i in range(6):
        x, z = -380 + i * 150, 330 + 60 * (i % 3)
        o = At(b, x, SEA_, z, 60 + i * 40)
        loft(o, 'DECO_boats__Paint_ece4d2', [(-4, 1.1, 0.7, 0.5), (0, 1.5, 0.8, 0.5), (3, 1.0, 0.8, 0.6), (5, 0.1, 0.5, 0.9)])
        panel(o, 'DECO_boats__Fabric_ece4d2', [(0, 1.6, 0.2), (0, 12, 0.3), (0.3, 1.8, -3.8)], 0.06)
        panel(o, 'DECO_boats__Fabric_c96f4a', [(0, 1.6, 4.2), (0, 10.5, 0.5), (0.3, 1.8, 0.6)], 0.06)


MAPS = {'derby_fair': fair, 'derby_farm': farm, 'derby_colosseum': colosseum, 'derby_skate': skate}
