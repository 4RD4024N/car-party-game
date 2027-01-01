"""Hot bomb's yards: a container port, a locomotive depot and a marble quarry. All shut in, with a way round everything and no dead end longer
than a car's turn. Points: start (x, z, yaw), drop (where a load may come down), nav."""
import math
from SumoPlaces import At, box, loft, tube, smooth, fbm, patch_lines, dashes, hatch, sea, tyre_marks, lerp_
from SumoTower import beam, mast, boom, strip, rect, tracks, ring_paint, guard, bend
from SumoKit import inside, moved, walk
from PartyKit import *

COLOURS = ['Corrugated_a8432f', 'Corrugated_2f5f8a', 'Corrugated_3f7a58', 'Corrugated_c98a2b', 'Corrugated_8b9196', 'Corrugated_4b4f78']


def ring_starts(b, spots):
    for x, z, yaw in spots:
        b.point('start', x, b.ground.at((x, z))[0] + 0.6, z, yaw)


# --- the port -------------------------------------------------------------------------------------------------------------------

SEA = -4.6


def port(b):
    quay = [(-66, -42), (-22, -42), (-22, -27), (4, -27), (4, -42), (66, -42), (66, 28), (48, 46), (-48, 46), (-66, 28)]
    dock_a = [(-46, -15), (-26, -15), (-22, -11), (-22, 7), (-26, 11), (-46, 11), (-50, 7), (-50, -11)]
    dock_b = [(20, -18), (44, -18), (48, -14), (48, -4), (44, 0), (20, 0), (16, -4), (16, -14)]
    b.lay([dict(poly=quay, y=0, holes=[dict(poly=dock_a), dict(poly=dock_b)]), dict(box=[2, 22, 26, 10], y=2.6)],
          [dict(a=[-26, 22], b=[-11, 22], width=8, y0=0, y1=2.6), dict(a=[30, 22], b=[15, 22], width=8, y0=0, y1=2.6)])
    old, new, tar = 'Slab_8b8c86', 'Screed_b2b0a6', 'Asphalt_4a4d50'
    patches = [(rect(-64, -40, -24, -28), new), (rect(8, -40, 64, -28), tar), (rect(-20, -25, 12, -14), old), (rect(-16, 30, 40, 43), tar), (rect(-62, 18, -30, 30), old),
               (rect(52, -20, 64, 20), new), (rect(18, 3, 46, 13), old)]
    b.floors(lambda f: ('Metal', 'Plate_7d868a') if f.get('y') or 'a' in f else ('Concrete', 'Screed_9b9c96'), band=0.8, edge='Paint_e0a92b', step='Paint_e0a92b',
             skirt='Concrete_8d8b83_runs', below=-9, patches=patches)
    # the raised deck stands on boxes
    for k in range(5):
        for q in (-1, 1):
            container(b, -7.6 + k * 4.8, 22 + q * 3.75, 90, COLOURS[k % 6], 0.0, 4.7, solid=False)
    edge = [(-66, -42), (-22, -42), (-22, -27), (4, -27), (4, -42), (66, -42), (66, 28), (48, 46), (-48, 46), (-66, 28), (-66, -42)]
    parapet(b, moved(edge[:-1], 1.0) + [moved(edge[:-1], 1.0)[0]])
    shut(b, moved(edge[:-1], 0.6) + [moved(edge[:-1], 0.6)[0]])
    for hole in (dock_a, dock_b):
        line = moved(hole, -0.9)
        for x, z, yaw, w in bars(line + line[:1]):
            b.box('COL_shut__none', x, -1, z, w + 0.4, 15, 0.3, yaw)
        # bollards and chain: stout enough to be seen from a car
        for p in walk(line, 3.4, True):
            b.lathe('SOLID_bollard__Metal_2f3338', p[0], 0, p[1], [(0.42, 0), (0.34, 0.12), (0.27, 0.6), (0.42, 0.72), (0.42, 0.86), (0, 0.92)], 12)
            b.cylinder('DECO_bollard__Paint_e0a92b', p[0], 0.34, p[1], 0.315, 0.18, 12)
        ring = walk(line, 3.4, True)
        for a, c in zip(ring, ring[1:] + ring[:1]):
            m = ((a[0] + c[0]) / 2, 0.42, (a[1] + c[1]) / 2)
            beam(b, 'DECO_chain__Metal_4a4f54', (a[0], 0.68, a[1]), m, 0.1)
            beam(b, 'DECO_chain__Metal_4a4f54', m, (c[0], 0.68, c[1]), 0.1)
    # lanes and bays
    dashes(b, WHITE, (-62, 33), (46, 33), 0.3, 3, 2.4)
    dashes(b, WHITE, (-56, -24), (-56, 26), 0.3, 3, 2.4)
    dashes(b, WHITE, (8, -21), (8, 14), 0.3, 3, 2.4)
    dashes(b, WHITE, (56, -34), (56, 22), 0.3, 3, 2.4)
    hatch(b, -20, -26, 2, -23.5, 2.2, 0.8)
    hatch(b, 51, -18, 53, 0, 2.2, 0.8)
    for x in (-60, -53, -46, -39, -32):
        patch_lines(b, x - 1.9, -40, x + 1.9, -29, 'Paint_d5d2c6', 0.2)
    for x0, x1 in ((12, 62),):
        for z in (-38.6, -30):
            strip(b, 'Metal_8b9296', (x0 - 6, z), (x1 + 3, z), 0.34, 0.024)
            for e in (-0.5, 0.5):
                strip(b, 'Paint_35373a', (x0 - 6, z + e), (x1 + 3, z + e), 0.14, 0.022)
    tyre_marks(b, ((-60, 20), (-30, 36), (-58, 36)), ((8, -16), (30, 8), (10, 8)), ((56, 10), (30, 36), (54, 34)), ((-14, -18), (-54, -20), (-30, -22)), on='Paint_55575a')
    # stacks: one row to the north with gaps, a knot of alleys by the east quay, loose ones between the docks
    pick = lambda k: COLOURS[(k * 5 + k // 3) % 6]
    k = 0
    for x in (-39, -24, 6, 21, 36):
        for z, tiers in ((40.4, 3), (37.6, 2 if x in (-24, 21) else 3)):
            for t in range(tiers):
                container(b, x, z, 90, pick(k), t * 2.6)
                k += 1
    for x, z, yaw, tiers in ((34, 6.5, 90, 2), (58.5, 8, 0, 3), (-8, -6, 0, 2), (-11, -6, 0, 1), (-9, 8.5, 84, 1), (-58.6, -2, 0, 2), (-36, 19.4, 90, 2), (-36, 22.2, 90, 1),
                             (60.6, -14, 0, 2), (3.5, 4, 8, 1), (-34, -20, 90, 1)):
        for t in range(tiers):
            container(b, x, z, yaw + (t * 1.5 if t else 0), pick(k), t * 2.6)
            k += 1
    rtg(b, -36, 20.8, 90)
    quay_crane(b, 36)
    quay_crane(b, 58, far=True)
    ship(b, 30, -56, 90)
    reach_stacker(b, -11, 41.5, 200)
    for x, z in ((-30.5, -24), (12, 30), (50, 14), (-62.4, 17)):
        tyres(b, x, z, 3)
        tyres(b, x + 1.3, z + 0.3, 2)
    for x, z, c in ((-20, 17, 'Metal_b5552f'), (-20.8, 17.5, 'Metal_2f6d86'), (-20.1, 18.1, 'Metal_b5552f'), (12.4, -8, 'Metal_2f6d86'), (12.5, -7.1, 'Metal_c98a2b')):
        drum(b, x, z, c)
    for x, z, yaw in ((-63, 27, 135), (63, 26, 225), (-63, -39, 45), (63, -39, 320), (-16, 14.5, 150)):
        lamp_mast(b, x, z, 14, yaw)
    gatehouse(b, -61.2, 9.5)
    # fenders down the wall
    for p in walk([(4, -42.3), (66, -42.3)], 5) + walk([(-66, -42.3), (-22, -42.3)], 5):
        b.box('DECO_fender__Paint_2b2c2e', p[0], -4.4, p[1], 1.1, 3.6, 0.7, bottom=True)
    # across the water
    sea(b, SEA)
    shore = lambda x, z: -12 + 74 * smooth(190, 430, z + 24 * fbm(x, z, 130, 4) + 0.06 * abs(x)) * (0.72 + 0.6 * fbm(x, z, 120, 7)) if z > 120 else None
    b.land(shore, 'Turf_6d7d4a', 620, 12, steep='Cliff_9c8a72', steep_at=0.8)
    rnd = b.random
    for i in range(74):
        x, z = rnd.uniform(-430, 430), rnd.uniform(214, 300)
        y = shore(x, z)
        if y is None or y < 1:
            continue
        w, h, d = rnd.uniform(11, 17), rnd.uniform(7, 15), rnd.uniform(10, 15)
        b.box('DECO_city__' + rnd.choice(['FacadeHotel', 'Facade', 'FacadeBrick']), x, y - 5, z, w, h + 5, d, rnd.uniform(-12, 12))
        b.box('DECO_cityroofs__' + rnd.choice(['Roof_a8553a', 'Roof_94492f', 'Concrete_9b8f80']), x, y + h, z, w + 0.8, 1.2, d + 0.8, rnd.uniform(-12, 12), taper=0.3)
    for k in range(4):
        far_crane(b, -250 + k * 46, 168)
    b.box('DECO_mole__Concrete_8f8d86', -210, SEA - 3, 150, 420, 6.5, 12)
    b.scatter(['Art/Flora/StreetTree_Round', 'Art/Flora/StreetTree_Tall'], 60, lambda x, z: z > 200 and abs(x) < 300 and shore(x, z) > 6, shore, 12, (1.6, 2.6), 420)
    for x, z in ((-34, 32), (-10, 33.5), (30, 32.8), (55, 4), (55.5, -24), (40, -24), (10, 12), (-3, -20), (-20, -20.5), (-56, -14), (-56, 22), (-56, -34), (-34, -34), (20, -24)):
        b.point('drop', x, 0, z)
    ring_starts(b, [(-54.2, -20 + 10 * k, 0) for k in range(2)] + [(-55.0, 18, 0), (-44, 32.5, 90), (-30, 32.5, 90), (-4, 33.2, 90), (10, 33.2, 90), (24, 33.2, 90), (42, 32, 120), (55, 22, 180),
                     (54.6, 2, 180), (54.6, -8, 180), (55.6, -25, 200), (44, -23.5, 270), (32, -23.5, 270), (20, -23.5, 270), (8, -16, 0), (8, -5, 0), (9.5, 9, 20),
                     (-4.0, -19, 270), (-16, -19, 270), (54.6, 12.5, 180), (-42, -25, 270), (-17.5, 0, 180), (-46, -33, 90), (-30, -36, 90)])
    b.roads(7.0, without=[(0, 28), (7, 28)])
    b.air = dict(style='GoldenHour', sun=[24, 214, 0], sunColour='FFD9AC', sunPower=1.65, fog='B9BFC6', haze=0.0014, sky='4B82BA', above='8FA8C4', side='BDB7AE', under='555963', reach=420)
    b.water_look = dict(shallow='2C6E7C', deep='0D3444', clarity=1.1, ripple=0.42, foam=0.45, wave=0.35)


def rtg(b, x, z, yaw):
    """A yard crane on tyres, astride a stack; cars go under it."""
    o, y = At(b, x, 0, z, yaw), 'Metal_dda32a'
    for q in (-1, 1):
        for e in (-1, 1):
            box(o, 'SOLID_rtg__' + y, q * 6.4, 1.1, e * 4.6, 0.8, 11, 0.8)
            box(o, 'SOLID_rtg__' + DARK, q * 6.4, 0, e * 4.6, 0.9, 1.2, 2.2, bottom=True)
            beam(o, 'DECO_rtg__' + y, (q * 6.4, 9.5, e * 4.6), (q * 6.4, 12, e * 1.2), 0.4)
        box(o, 'DECO_rtg__' + y, q * 6.4, 3.4, 0, 0.6, 0.7, 9.2, bottom=True)
        box(o, 'DECO_rtg__' + y, 0, 12, q * 1.6, 15, 1.1, 0.7, bottom=True)
    for q in (-1, 1):
        box(o, 'DECO_rtg__' + y, q * 6.4, 12, 0, 0.9, 1.0, 10.2, bottom=True)
    box(o, 'DECO_rtg__' + WHITE, 2.4, 10.9, 0, 2.2, 1.2, 2.4, bottom=True)
    box(o, 'DECO_rtg__Glass_2f4a58', 2.4, 9.3, 0, 2.0, 1.6, 2.2, bottom=True)
    box(o, 'DECO_rtg__' + DARK, -1.2, 7.6, 0, 2.4, 0.5, 6, bottom=True)
    for e in (-2, 2):
        beam(o, 'DECO_rtg__' + DARK, (-1.2, 8, e), (-1.2, 12.2, e * 0.5), 0.14)


def quay_crane(b, x, far=False):
    """A ship-to-shore crane on the quay's rails, its boom out over the water (to -z)."""
    o, m = At(b, x, 0, -34.3, 0), 'Metal_2f6f9c' if not far else 'Metal_b5552f'
    for q in (-1, 1):
        for e in (-4.3, 4.3):
            box(o, 'SOLID_sts__' + m, q * 6, 1.5, e, 1.1, 25, 1.1)
            box(o, 'SOLID_sts__' + DARK, q * 6, 0, e, 3.2, 1.6, 1.1, bottom=True)
        beam(o, 'DECO_sts__' + m, (q * 6, 7, -4.3), (q * 6, 22, 4.3), 0.6)
        box(o, 'DECO_sts__' + m, q * 6, 6, 0, 0.9, 1.2, 9.4, bottom=True)
        box(o, 'DECO_sts__' + m, q * 6, 25.4, 0, 1.2, 1.4, 10, bottom=True)
        box(o, 'DECO_sts__' + m, q * 1.7, 26.6, -10, 0.8, 1.7, 62, bottom=True)
        beam(o, 'DECO_sts__' + m, (q * 6, 26, -4.3), (q * 1.2, 41, -3), 0.7)
        for e in (-36, -20):
            beam(o, 'DECO_sts__' + m, (q * 1.2, 41, -3), (q * 1.7, 28.2, e), 0.34)
        beam(o, 'DECO_sts__' + m, (q * 1.2, 41, -3), (q * 1.7, 28.2, 19), 0.34)
    for e in (-4.3, 4.3):
        box(o, 'DECO_sts__' + m, 0, 24.4, e, 13, 1.6, 1.1, bottom=True)
        box(o, 'DECO_sts__' + m, 0, 11.5, e, 13, 1.1, 0.9, bottom=True)
    box(o, 'DECO_sts__' + m, 0, 40.4, -3, 3.4, 0.9, 1, bottom=True)
    for e in range(-40, 21, 6):
        box(o, 'DECO_sts__' + m, 0, 26.9, e, 3.6, 0.6, 0.6, bottom=True)
    box(o, 'DECO_sts__' + WHITE, 0, 28.3, 13, 5, 3.6, 8)
    box(o, 'DECO_sts__' + WHITE, 0, 24.6, -17, 2.4, 2, 2.6, bottom=True)
    box(o, 'DECO_sts__Glass_2f4a58', 0, 23.2, -17, 2.2, 1.5, 2.4, bottom=True)
    if not far:
        for e in (-1, 1):
            beam(o, 'DECO_sts__' + DARK, (e, 26.4, -21), (e, 15.2, -21), 0.14)
        box(o, 'DECO_sts__' + YELLOW, 0, 14.7, -21, 12.2, 0.5, 2.4, bottom=True)
        container(b, x, -34.3 - 21, 90, COLOURS[3], 12.0, solid=False)


def far_crane(b, x, z):
    o, m = At(b, x, SEA + 3, z, 180), 'Metal_6f7f92'
    for q in (-1, 1):
        for e in (-4, 4):
            box(o, 'DECO_farcrane__' + m, q * 6, 0, e, 1.5, 28, 1.5)
    box(o, 'DECO_farcrane__' + m, 0, 27, -6, 3.6, 2.2, 58, bottom=True)
    box(o, 'DECO_farcrane__' + m, 0, 16, 0, 13, 1.4, 9, bottom=True)
    for e in (-32, 20):
        beam(o, 'DECO_farcrane__' + m, (0, 44, 0), (0, 29, e), 0.8)
    box(o, 'DECO_farcrane__' + m, 0, 28, 0, 2, 16, 2, taper=0.4)


def ship(b, x, z, yaw):
    """A feeder at the quay, boxes on its deck, the bridge aft."""
    o = At(b, x, SEA, z, yaw)
    hull, boot = 'Metal_24405a_runs', 'Metal_7e2f28'
    half = [(-58, 7.2), (-50, 9.4), (-20, 10), (30, 10), (46, 7.6), (56, 3), (61, 0.35)]
    for (a, w), (c, v) in zip(half, half[1:]):
        for q in (-1, 1):
            deck = lambda e: 8.4 + 2.4 * smooth(36, 60, e)
            for lo, hi, m in ((-3, 1.1, boot), (1.1, None, hull)):
                f = [(q * w * (0.86 if lo < 0 else 0.95), lo, a), (q * v * (0.86 if lo < 0 else 0.95), lo, c),
                     (q * v * (1 if hi is None else 0.95), deck(c) if hi is None else hi, c), (q * w * (1 if hi is None else 0.95), deck(a) if hi is None else hi, a)]
                o.solid('DECO_ship__' + m, [f], (0, 3, (a + c) / 2))
            o.solid('DECO_ship__' + WHITE, [[(q * w, deck(a), a), (q * v, deck(c), c), (q * v, deck(c) + 0.35, c), (q * w, deck(a) + 0.35, a)]], (0, 3, (a + c) / 2))
        o.solid('DECO_ship__Deck_6b5a52', [[(-w, 8.3, a), (w, 8.3, a), (v, 8.3, c), (-v, 8.3, c)]], (0, -30, 0))
    o.solid('DECO_ship__' + hull, [[(-7.2, -3, -58), (7.2, -3, -58), (7.2, 8.6, -58), (-7.2, 8.6, -58)]], (0, 3, 0))
    box(o, 'DECO_ship__' + WHITE, 0, 8.3, -47, 15, 13, 9)
    box(o, 'DECO_ship__Glass_2b3f4a', 0, 18, -47, 15.2, 1.8, 9.2)
    box(o, 'DECO_ship__' + WHITE, 0, 21.3, -47, 21, 0.6, 5, bottom=True)
    box(o, 'DECO_ship__Metal_c8552c', 0, 21.3, -51, 4, 6, 3.4, taper=0.1)
    box(o, 'DECO_ship__' + WHITE, 0, 21.9, -45, 0.6, 7, 0.6)
    for row, e in enumerate((-32, -18.5, -5, 8.5, 22, 35)):
        for q in range(-3, 4):
            if abs(q) == 3 and e > 30:
                continue
            p = o.p((q * 2.6, 8.4, e))
            for t in range((2, 3, 2, 3, 2, 1)[row] + (q + row) % 2):
                b.box('DECO_shipbox__' + COLOURS[(q * 3 + row * 5 + t * 2) % 6], p[0], p[1] + t * 2.62, p[2], 2.44, 2.6, 12.1, yaw)


def reach_stacker(b, x, z, yaw):
    o, m = At(b, x, 0, z, yaw), 'Metal_d8592a'
    box(o, 'SOLID_stacker__' + m, 0, 0.9, 0, 3.2, 1.5, 7.2, bottom=True)
    box(o, 'SOLID_stacker__' + DARK, 0, 2.4, -2.4, 3, 1.1, 2.4)
    for q in (-1, 1):
        for e in (-2.6, 2.4):
            n = 14
            ring = lambda a, r: [(a, 0.85 + r * math.cos(2 * math.pi * i / n), e + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
            A, B = ring(q * 1.25, 0.85), ring(q * 1.95, 0.85)
            o.solid('SOLID_stacker__Paint_26282b', [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)] + [B])
            o.solid('DECO_stacker__' + YELLOW, [ring(q * 1.97, 0.42)], (0, 0.85, e))
    box(o, 'SOLID_stacker__' + m, 0, 2.4, 0.4, 1.9, 0.3, 2)
    box(o, 'DECO_stacker__Glass_2b3f4a', 0, 2.7, 0.4, 1.7, 1.5, 1.8, taper=0.08)
    box(o, 'DECO_stacker__' + m, 0, 4.2, 0.4, 1.8, 0.14, 1.9, bottom=True)
    for q in (-1, 1):
        beam(o, 'DECO_stacker__' + m, (q * 1.2, 3.2, -2.8), (q * 0.9, 6.6, 5.4), 0.5)
    box(o, 'DECO_stacker__' + YELLOW, 0, 5.9, 5.7, 6.1, 0.5, 2.2, bottom=True)


def gatehouse(b, x, z):
    b.box('SOLID_gate__Plaster_d9d2c0_runs', x, 0, z, 5, 3.4, 7)
    b.box('DECO_gate__Concrete_8f8d86', x, 3.4, z, 6, 0.4, 8, bottom=True)
    b.box('DECO_gate__Glass_2b3f4a', x, 1.3, z, 5.1, 1.3, 5.2, bottom=True)
    b.box('DECO_gate__Glow_ffd9a0', x + 2.56, 2.75, z, 0.06, 0.25, 4.4, bottom=True)


# --- the depot ------------------------------------------------------------------------------------------------------------------

def depot(b):
    """A roundhouse round a turntable, stalls open to drive through with a passage behind them, the coal stage, and the main line along the south
    with its express."""
    R = 66.0
    yard = [(R * math.sin(math.radians(a)), R * math.cos(math.radians(a)) * 0.94 + 4) for a in range(-112, 113, 8)] + [(62, -48), (-62, -48)]
    pit = 13.6
    b.lay([dict(poly=yard, y=0, holes=[dict(circle=[0, 0, pit])]), dict(circle=[0, 0, pit], y=-1.0), dict(box=[40, -22, 12, 12], y=2.4)],
          [dict(a=[40, -1], b=[40, -16], width=8, y0=0, y1=2.4), dict(a=[19, -22], b=[34, -22], width=8, y0=0, y1=2.4)])
    cinder, tar, brick = 'Gravel_6f6862', 'Asphalt_504d4b', 'Brick_96523c_runs'
    fan = lambda a0, a1, r0, r1: [(r0 * math.sin(math.radians(a)), r0 * math.cos(math.radians(a))) for a in range(a0, a1 + 1, 6)] + \
        [(r1 * math.sin(math.radians(a)), r1 * math.cos(math.radians(a))) for a in range(a1, a0 - 1, -6)]
    patches = [(fan(-90, 90, 31.0, 62), 'Paver_7d7368'), (rect(-60, -46.6, 60, -36.5), cinder), (rect(-56, -34, -22, -8), tar), (rect(20, -34, 34, -28), 'Slab_77746d')]
    b.floors(lambda f: ('Concrete', 'Screed_8c867c') if f.get('y', 0) >= 0 and 'circle' not in f else ('Gravel', 'Gravel_5d5752'), band=0.7, edge='Stone_a19b8c', step='Stone_b0a894',
             skirt='Stone_7d776c_runs', below=-3, patches=patches)
    rails = lambda p, q, y=0.03: [strip(b, 'Metal_9aa3a8', *[tuple(e + n * s * 0.78 for e, n in zip(pt, off)) for pt in (p, q)], 0.16, y + 0.012)
                                  for off in [(lambda d: (-(q[1] - p[1]) / d, (q[0] - p[0]) / d))(math.dist(p, q))] for s in (-1, 1)]
    bed = lambda p, q: strip(b, 'Paver_6a6258', p, q, 2.3, 0.016)
    at = lambda a, r: (r * math.sin(math.radians(a)), r * math.cos(math.radians(a)))
    stalls, gap = 9, 20.0
    first = -gap * (stalls - 1) / 2
    for k in range(stalls):
        a = first + k * gap
        bed(at(a, pit + 0.8), at(a, 50))
        rails(at(a, pit + 0.8), at(a, 50))
    for a in (150, 180, 210):
        bed(at(a, pit + 0.8), at(a, 34))
        rails(at(a, pit + 0.8), at(a, 34))
    # the house: piers between the stalls, a back wall with windows, its roof in a ring of saddles
    r0, r1, back = 36.0, 52.0, 61.5
    for k in range(stalls + 1):
        a = first + (k - 0.5) * gap
        o = At(b, *(lambda p: (p[0], 0, p[1]))(at(a, 0)), a)
        for r in (r0 + 0.6, (r0 + r1) / 2, r1):
            box(o, 'SOLID_piers__' + brick, 0, -0.1, r, 1.5, 7.4, 1.5)
            box(o, 'DECO_piers__Stone_b0a894', 0, 0, r, 1.8, 0.7, 1.8)
            box(o, 'DECO_piers__Stone_b0a894', 0, 6.4, r, 1.9, 0.5, 1.9, bottom=True)
        box(o, 'DECO_house__Metal_4a4f54', 0, 6.9, (r0 + back) / 2, 0.6, 0.7, back - r0, bottom=True)
        box(o, 'SOLID_piers__' + brick, 0, -0.1, back - 0.4, 1.5, 8, 1.3)
    for k in range(stalls):
        a = first + k * gap
        o = At(b, 0, 0, 0, a)
        w0, w1 = r0 * math.tan(math.radians(gap / 2)), back * math.tan(math.radians(gap / 2))
        # the front: an arch over the door, a gable with its fanlight
        N = 10
        span, rise, top = w0 - 0.9, 5.0, 8.6
        arch = [(-span, rise)] + [(-span * math.cos(math.pi * i / N), rise + 2.2 * math.sin(math.pi * i / N)) for i in range(1, N)] + [(span, rise)]
        for p, q in zip(arch, arch[1:]):
            for e, s in ((r0, 1), (r0 + 0.8, -1)):
                o.solid('DECO_house__' + brick, [[(p[0], p[1], e), (q[0], q[1], e), (q[0], top + 1.8 * (1 - abs(q[0]) / w0), e), (p[0], top + 1.8 * (1 - abs(p[0]) / w0), e)]], (0, 7, e + s * 5))
            o.solid('DECO_house__Stone_b0a894', [[(p[0], p[1], r0 - 0.12), (q[0], q[1], r0 - 0.12), (q[0], q[1], r0 + 0.9), (p[0], p[1], r0 + 0.9)]], (0, 30, r0))
        for q in (-1, 1):
            o.solid('DECO_house__' + brick, [[(q * span, rise, r0), (q * w0, rise, r0), (q * w0, top, r0), (q * span, top + 1.8 * (1 - span / w0), r0)]], (0, 6, r0 + 5))
            # two slopes of slate to the ridge
            f = [(0, top + 2.2, r0 - 0.5), (q * (w0 + 0.1), top + 0.1, r0 - 0.5), (q * (w1 + 0.1), top + 0.1, back + 0.3), (0, top + 3.2, back + 0.3)]
            o.solid('DECO_houseroof__Roof_59606a', [f], (0, -40, 48))
            o.solid('DECO_house__Wood_6b5440', [[(x, y - 0.25, z) for x, y, z in f]], (0, 90, 48))
        box(o, 'DECO_house__Metal_4a4f54', 0, top + 2.0, 44, 1.5, 2.6, 1.5)
        box(o, 'DECO_house__Metal_4a4f54', 0, top + 4.6, 44, 2.1, 0.3, 2.1, bottom=True)
        # back wall
        box(o, 'SOLID_houseback__' + brick, 0, -0.1, back, 2 * w1, top + 0.4, 0.8)
        for e in (-0.5, 0.5):
            box(o, 'DECO_windows__Glow_ffe0a8_dim', e * w1, 2.2, back - 0.42, 3.6, 4.2, 0.08, bottom=True)
            for u in (-0.9, 0, 0.9):
                box(o, 'DECO_house__Metal_4a4f54', e * w1 + u, 2.2, back - 0.48, 0.14, 4.2, 0.1, bottom=True)
            for u in (3.5, 4.9):
                box(o, 'DECO_house__Metal_4a4f54', e * w1, u, back - 0.48, 3.6, 0.14, 0.1, bottom=True)
            box(o, 'DECO_house__Stone_b0a894', e * w1, 1.9, back - 0.6, 4.1, 0.32, 0.5, bottom=True)
        if k % 2 == 0:
            p = At(b, *(lambda s: (s[0], 0, s[1]))(at(a, r1 - 1.5)), a)
            box(p, 'DECO_lit__Glow_ffd9a0', 0, 6.6, 0, 1.6, 0.25, 0.7, bottom=True)
            b.lamp(*(lambda s: (s[0], 6.2, s[1]))(at(a, 47)), (1, 0.82, 0.58), 26, 20)
    for k, c in ((1, 'Metal_2f4f3f'), (4, 'Metal_6e2b28'), (7, 'Metal_24405a')):
        steam(b, at(first + k * gap, 41.5), first + k * gap + 180, c)
    # the ends of the house run on as the yard's wall
    line = [(x, z) for x, z in moved(yard, 0.9)]
    parapet(b, line + line[:1], high=2.6, thick=0.9, body=brick, cap='Stone_b0a894', block=8, gap=-0.05)
    shut(b, moved(yard, 0.4) + moved(yard, 0.4)[:1])
    # the turntable: a girder bridge level with the yard, going round all the time
    b.hub('table', 0, 0, 0, axis=(0, 1, 0), speed=7.0, body=True)
    b.box('HUB_table_solid__Deck_6f5a44', 0, -0.75, 0, 4.6, 0.72, 2 * pit - 0.7, bottom=True)
    for q in (-1, 1):
        b.box('HUB_table_girder__Metal_3d5a4c', q * 2.1, -0.98, 0, 0.36, 0.95, 2 * pit - 1.0, bottom=True)
        b.box('HUB_table_rail__Metal_9aa3a8', q * 0.78, -0.03, 0, 0.14, 0.05, 2 * pit - 0.8)
        for e in (-1, 1):
            b.box('HUB_table_warn__Paint_e0a92b', q * 1.5, -0.03, e * (pit - 1.0), 1.0, 0.045, 0.7)
    ring_paint(b, pit + 0.55, 0.5, YELLOW, 0.03, 1.5, 1.2)
    for k in range(40):
        a = math.radians(k * 9)
        b.box('DECO_pitrail__Wood_54422f', 11.4 * math.sin(a), -1.02, 11.4 * math.cos(a), 0.3, 0.08, 1.5, k * 9)
    coal_stage(b)
    water_tower(b, -44, -20)
    # the south: the main line behind its fence, and what stands along it
    for z in (-42.0,):
        bed((-60, z), (60, z))
        rails((-60, z), (60, z))
        for q in (-1, 1):
            strip(b, YELLOW, (-58, z + q * 3.3), (58, z + q * 3.3), 0.35, 0.03)
    for x, c in ((-29, 'Wood_7a4a34'), (-20.6, 'Wood_5d6b58')):
        wagon(b, x, -27.5, 90, c)
    for x, z in ((-58, -7), (-57.6, -8.6), (57, -31), (48, 8)):
        tyres(b, x, z, 2)
    for x, z, c in ((-24, -14, 'Metal_b5552f'), (-23.2, -13.4, 'Metal_2f4f3f'), (-24.2, -13, 'Metal_b5552f'), (52, -34, 'Metal_2f4f3f'), (52.8, -33.5, 'Metal_b5552f')):
        drum(b, x, z, c)
    for x, z in ((-6, -30), (6, -30)):
        b.box('SOLID_buffer__' + RED, x * 1.0, 0, z - 4.6, 3.2, 1.3, 0.6)
        b.box('SOLID_buffer__' + DARK, x * 1.0, 0, z - 5.4, 2.6, 0.8, 1.2)
    for x, z, yaw in ((-30, -34.5, 20), (26, -34.5, 340), (-56, 2, 90), (57, 4, 270)):
        lamp_mast(b, x, z, 11, yaw)
    town(b)
    # the express, from the west. It clears the yard before the next
    from SumoPlaces import train, TRAIN, BOXES
    train(b)
    for x in (-57.5, 57.5):
        for z in (-36.4,):
            b.box('SOLID_post__' + STEEL, x, 0, z, 0.4, 4.0, 0.4)
            b.box('DECO_post__' + BLACK, x, 3.0, z, 1.7, 0.7, 0.35, bottom=True)
            for e in (-0.5, 0.5):
                b.box('DECO_alarm__Glow_ff2a18_hot', x + e, 3.12, z + 0.2, 0.44, 0.44, 0.1, bottom=True)
    b.run = dict(x=-62, y=0, z=-42, yaw=90, speed=23, push=0, lead=115, lane=124, length=TRAIN, width=6.2, boxes=BOXES)
    spots = [(at(a, 25), a + 90) for a in range(-80, 81, 32)] + [(at(a, 56.8), a + 90) for a in (-70, -50, -30, -10, 10, 30, 50, 70)]
    spots += [((x, -31.5), 90) for x in (-46, 0, 16)] + [((-53, -20), 0), ((-34, -9), 0), ((50, -12), 180), ((24, -12.5), 200), ((-20, -20), 250), ((2, -22), 90), ((54, -26), 180)]
    ring_starts(b, [(p[0], p[1], y) for p, y in spots])
    b.roads(8.0, 2.4)
    b.air = dict(style='Day', sun=[38, 148, 0], sunColour='FFEFD2', sunPower=1.5, fog='C2C6C4', haze=0.0019, sky='5A8FBF', above='93AABB', side='BBB4A6', under='5B554B', reach=380)


def steam(b, place, yaw, body):
    """A tank engine standing in its stall."""
    o, P = At(b, place[0], 0.05, place[1], yaw), 'SOLID_engine__'
    box(o, P + BLACK, 0, 0.7, 0, 2.5, 0.5, 8.6, bottom=True)
    tube(o, P + body, 0, 2.35, 0.98, [(-1.2, 1), (3.6, 1), (3.62, 0.9)], 18)
    tube(o, P + BLACK, 0, 2.35, 0.99, [(3.1, 1.02), (4.25, 1.02), (4.35, 0.8)], 18)
    for z in (-0.4, 1.2, 2.8):
        tube(o, 'DECO_engine__Brushed_c9a24a', 0, 2.35, 1.005, [(z, 1), (z + 0.1, 1)], 18)
    box(o, P + body, 0, 1.2, -2.5, 2.6, 2.7, 2.5)
    box(o, 'DECO_engine__' + BLACK, 0, 3.9, -2.5, 2.9, 0.16, 3.1, bottom=True)
    box(o, 'DECO_engine__Glass_2b3f4a', 0, 2.8, -2.5, 2.64, 0.75, 1.3, bottom=True)
    for q in (-1, 1):
        box(o, P + body, q * 1.05, 1.2, 1.0, 0.55, 1.15, 4.2)
        box(o, 'DECO_engine__' + RED, q * 0.85, 0.85, 4.45, 0.36, 0.36, 0.5, bottom=True)
        for e in (-2.6, -0.9, 0.8, 2.5):
            n, r = 14, 0.62
            ring = lambda x, s: [(x, 0.62 + s * math.cos(2 * math.pi * i / n), e + s * math.sin(2 * math.pi * i / n)) for i in range(n)]
            A, B = ring(q * 1.0, r), ring(q * 1.22, r)
            o.solid('DECO_engine__' + RED, [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)] + [B])
        box(o, 'DECO_engine__Brushed_9aa3a8', q * 1.28, 0.5, 0, 0.1, 0.22, 5, bottom=True)
    lathe = lambda part, x, y, z, prof: b.lathe(part, *o.p((x, y, z)), prof, 14)
    lathe('DECO_engine__' + BLACK, 0, 3.2, 3.5, [(0.34, 0), (0.27, 0.2), (0.27, 0.8), (0.4, 0.92), (0.36, 1.05), (0.1, 1.05)])
    lathe('DECO_engine__Brushed_c9a24a', 0, 3.25, 1.0, [(0.42, 0), (0.4, 0.3), (0.26, 0.52), (0, 0.6)])
    box(o, 'DECO_engine__' + RED, 0, 0.75, 4.35, 2.5, 0.4, 0.2, bottom=True)
    b.lathe('DECO_lit__Glow_ffe2b0', *o.p((0, 3.35, 4.2)), [(0.2, 0), (0.24, 0.2), (0.2, 0.4), (0, 0.42)], 10)


def wagon(b, x, z, yaw, colour):
    o = At(b, x, 0, z, yaw)
    box(o, 'SOLID_wagon__' + DARK, 0, 0.75, 0, 2.5, 0.35, 7.4, bottom=True)
    box(o, 'SOLID_wagon__' + colour, 0, 1.1, 0, 2.7, 2.4, 7.2)
    box(o, 'DECO_wagon__Roof_59606a', 0, 3.5, 0, 2.95, 0.3, 7.5, taper=0.06, bottom=True)
    for q in (-1, 1):
        box(o, 'DECO_wagon__' + DARK, q * 1.38, 1.15, 0, 0.08, 2.2, 2.2, bottom=True)
        for e in (-3.5, -1.2, 1.2, 3.5):
            box(o, 'DECO_wagon__' + DARK, q * 1.37, 1.1, e, 0.1, 2.4, 0.16)
        for e in (-2.4, 2.4):
            n = 12
            ring = lambda a: [(a, 0.45 + 0.45 * math.cos(2 * math.pi * i / n), e + 0.45 * math.sin(2 * math.pi * i / n)) for i in range(n)]
            A, B = ring(q * 0.7), ring(q * 0.9)
            o.solid('SOLID_wagon__' + BLACK, [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)] + [B])


def coal_stage(b):
    """A raised bunker with a ramp to the north and one to the west, coal heaped against it."""
    for x, z in ((46.6, -16.6), (46.6, -27.4), (33.4 + 0.2, -27.6)):
        b.box('SOLID_stage__Wood_5d4630', x - 0.5, 2.3, z, 0.5, 5.0, 0.5)
    b.box('DECO_stage__Roof_59606a', 43.5, 7.1, -22, 7, 0.3, 13, bottom=True)
    parapet(b, [(45.6, -16.4), (45.6, -27.6), (34.4, -27.6)], 2.4, 0.8, 0.4, 'Wood_5d4630', None, 4)
    for k, (x, z, r) in enumerate(((31, -29.5, 2.6), (28, -30.5, 1.8), (48.6, -30.4, 2.4))):
        for i in range(3):
            stone(b, 'SOLID_coal__Basalt_2e2d2f', x + math.cos(i * 2.1 + k) * r * 0.5, 0.2, z + math.sin(i * 2.1 + k) * r * 0.5, r * (0.75 - 0.1 * i), 0.55, k * 3 + i)


def water_tower(b, x, z):
    b.cylinder('SOLID_tower__Brick_96523c_runs', x, -0.1, z, 3.0, 7.5, 18, 2.7)
    b.cylinder('DECO_tower__Stone_b0a894', x, 7.2, z, 3.4, 0.6, 18)
    b.lathe('DECO_tower__Metal_3d5a4c_runs', x, 7.8, z, [(2.9, 0), (4.1, 0.9), (4.1, 4.6), (4.35, 4.7), (4.35, 5.0), (0.3, 6.6), (0, 6.6)], 20)
    for h in (1.4, 2.9, 4.2):
        b.lathe('DECO_tower__Metal_2f4438', x, 7.8 + h, z, [(4.1, 0), (4.2, 0.05), (4.2, 0.2), (4.1, 0.25)], 20)


def town(b):
    """Streets of brick houses beyond the wall, chimneys, and low hills: nothing nearer than it is good to look at."""
    height = lambda x, z: -0.4 + 34 * smooth(150, 400, math.hypot(x, z) + 50 * fbm(x, z, 120, 3)) * (0.8 + 0.6 * fbm(x, z, 90, 8))
    b.land(height, 'Turf_76805a', 480, 9, hole=lambda x, z: math.hypot(x, z * 1.05) < 56, paint=lambda x, z, y, up: 'Gravel_6f6862' if abs(z + 42) < 7 else 'Paver_857f74' if math.hypot(x, z) < 96 else None)
    for q in (-1, 1):
        for e in (-0.78, 0.78):
            b.box('DECO_rails__Metal_9aa3a8', q * 180, height(q * 70, -42) - 0.05, -42 + e, 240, 0.2, 0.12)
        b.box('DECO_rails__Wood_54422f', q * 180, height(q * 70, -42) - 0.1, -42, 240, 0.12, 2.7)
    # a stone portal where the line leaves the yard: the wall stands open only for the train
    rnd = b.random
    for ring, n in ((92, 26), (122, 30), (158, 30)):
        for k in range(n):
            a = 2 * math.pi * (k + rnd.uniform(-0.2, 0.2)) / n
            x, z = ring * math.sin(a), ring * math.cos(a)
            if abs(z + 42) < 16:
                continue
            w, h, d, yaw = rnd.uniform(8, 13), rnd.uniform(6, 11), rnd.uniform(8, 11), math.degrees(a)
            y = height(x, z)
            b.box('DECO_city__' + rnd.choice(['FacadeBrick', 'FacadeBrick', 'FacadeHotel']), x, y - 2, z, w, h + 2, d, yaw)
            b.gable('DECO_roofs__' + rnd.choice(['Roof_7d4534', 'Roof_8f5240', 'Roof_59606a']), x, y + h, z, w, w * 0.34, d, yaw)
            A, B = b.gable('DECO_roofs__Brick_7d4a38', x, y + h - 0.35, z, w - 0.4, w * 0.34, d, yaw, 0)
            for tri, e in ((A, -1), (B, 1)):
                b.solid('DECO_gables__Brick_8a4d3a', [tri], (x, y + h + 1, z))
            b.box('DECO_gables__Brick_7d4a38', x + w * 0.24 * math.cos(a), y + h, z - w * 0.24 * math.sin(a), 0.9, w * 0.34 + 1.2, 0.9, yaw)
    for x, z, h in ((-118, 62, 46), (-104, 78, 40), (126, 40, 52)):
        b.cylinder('DECO_chimney__Brick_8a4d3a', x, 0, z, 2.6, h, 14, 1.7)
        b.cylinder('DECO_chimney__Stone_b0a894', x, h - 1.4, z, 2.1, 1.2, 14)
        b.box('DECO_city__FacadeBrick', x + 9, 0, z + 14, 30, 13, 18, 20)
    b.scatter(['Art/Flora/StreetTree_Round', 'Art/Flora/StreetTree_Tall', 'Art/Flora/Bush_Wide'], 90, lambda x, z: 84 < math.hypot(x, z) < 210 and abs(z + 42) > 10, height, 9, (1.0, 1.7), 210,
              clear=[(r * math.sin(a), r * math.cos(a), 9) for r in (92, 122, 158) for a in [i * 0.21 for i in range(30)]])


# --- the marble quarry ----------------------------------------------------------------------------------------------------------

def marble(b):
    """Benches cut out of a white mountain, square as the saw leaves them, a green pool in the deepest cut and the way up round its sides."""
    step = 4.0
    floor = [(-34, -30), (-10, -30), (-10, -36), (22, -36), (22, -28), (36, -28), (36, 8), (30, 8), (30, 24), (8, 24), (8, 30), (-22, 30), (-22, 20), (-38, 20), (-38, -12), (-34, -12)]
    one = [(-56, -48), (40, -48), (40, -42), (56, -42), (56, 26), (48, 26), (48, 42), (20, 42), (20, 48), (-40, 48), (-40, 36), (-56, 36)]
    pool = [(2, -14), (22, -14), (22, 4), (14, 4), (14, 10), (-4, 10), (-4, -6), (2, -6)]
    b.lay([dict(poly=floor, y=0, holes=[dict(poly=pool)]), dict(poly=one, y=step, holes=[dict(poly=floor)]), dict(box=[-29, -2, 14, 12], y=step)],
          [dict(a=[-16, 23], b=[-16, 41], width=11, y0=0, y1=step), dict(a=[29, -14], b=[47, -14], width=11, y0=0, y1=step), dict(a=[6, -25], b=[6, -40.5], width=11, y0=0, y1=step),
           dict(a=[-29, -22], b=[-29, -8], width=10, y0=0, y1=step), dict(a=[-36, -2], b=[-52, -2], width=10, y0=step, y1=step + 0.02)])
    vein, dust = 'Slab_b9b2a3', 'Gravel_bdb39f'
    patches = [(rect(-34, -28, -12, -14), dust), (rect(-36, 6, -24, 18), vein), (rect(24, 10, 29, 23), dust), (rect(-20, -10, -6, 4), vein), (rect(-54, -46, 0, -38), vein), (rect(44, -38, 55, 20), dust)]
    b.floors(lambda f: ('Stone', 'Slab_cbc4b4') if 'a' not in f else ('Gravel', dust), band=0.5, edge='Paint_c8573a', step='Slab_e2dccd', skirt='Strata_e4dfd4_runs', below=-7, patches=patches)
    b.water(-2.2, 0, name='pool', poly=pool)
    # the mountain: cut faces to the sky, then rough stone and maquis
    faces(b, one, step)
    line = moved(pool, -0.9)
    for x, z, yaw, w in bars(line + line[:1]):
        b.box('COL_shut__none', x, -1, z, w + 0.4, 15, 0.3, yaw)
    for p in walk(line, 3.2, True):
        b.box('SOLID_kerb__Slab_f0ece2', p[0], -0.05, p[1], 1.3, 0.75, 1.1, b.random.uniform(-14, 14), taper=0.05)
    shut(b, moved(one, 0.5) + moved(one, 0.5)[:1], step)
    # blocks as they wait for the lorry; some stacked, some with the saw's wire still in them
    rnd = b.random
    for x, z, yaw, w, h, d in ((-20, -20, 8, 5, 2.6, 2.8), (-19, -16.6, 12, 4, 2.2, 2.4), (12, -22, -6, 6, 2.8, 3), (26, -2, 90, 5.5, 2.6, 2.8), (26.4, 2, 84, 4, 2.2, 2.6), (16, 17, 4, 5.4, 2.8, 3),
                               (-10, 16, 30, 4.6, 2.4, 2.6), (-30.5, 13, 3, 5, 2.6, 2.8), (-14, -2, 90, 5, 2.4, 2.8), (-50, 26, 90, 5.5, 2.6, 3), (-50, 30.4, 86, 4.4, 2.4, 2.8), (50, 4, 92, 5.5, 2.8, 3),
                               (34, 36, 10, 5.6, 2.6, 2.8), (28, 35, -4, 4.4, 2.4, 2.6), (-34, -43, 2, 6, 2.8, 2.8), (24, -45, 0, 5.4, 2.6, 2.8), (-52, -24, 88, 5, 2.6, 2.8), (51, -30, 84, 4.8, 2.4, 2.8)):
        y = b.ground.at((x, z))[0]
        b.box('SOLID_block__Plaster_e6e0d2', x, y, z, w, h, d, yaw, taper=0.01)
        b.box('SOLID_block__Wood_7a5636', x, y, z + 0.0, w * 0.7, 0.16, d + 0.5, yaw)
        for e in range(4):
            s = (e - 1.5) * w / 4.4
            c, k = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
            b.box('DECO_block__Paint_9b958a', x + s * c, y + 0.1, z - s * k, 0.09, h - 0.05, d + 0.03, yaw)
        if (int(x) + int(z)) % 3 == 0:
            b.box('SOLID_block__Plaster_d9d2c2', x + 0.3, y + h, z, w * 0.8, h * 0.8, d * 0.9, yaw + 6, taper=0.01)
    for k in range(70):
        a, r = rnd.uniform(0, 6.28), rnd.uniform(20, 56)
        x, z = r * math.sin(a), r * math.cos(a)
        on, near = b.ground.at((x, z)), b.ground.at((x + 1.6, z + 1.2))
        if on and near and abs(near[0] - on[0]) > 2:
            stone(b, 'DECO_rubble__Plaster_d5cfc1', x, on[0] + 0.1, z, rnd.uniform(0.25, 0.6), 0.7, k)
    derrick(b, -48, 41.5 - 2, 35)
    digger(b, 44, -33.5, 300)
    lorry(b, -46, -30, 20)
    for x, z, yaw in ((-53, 33, 130), (53, 22, 230), (52.5, -39, 320), (-53, -45, 40)):
        lamp_mast(b, x, z, 9, yaw, y=step)
    # wheel ways worn grey into the floor
    tyre_marks(b, ((-30, -22), (-16, 18), (-22, -6)), ((-16, 20), (24, 14), (4, 20)), ((26, 10), (28, -24), (30, -8)), ((18, -26), (-18, -24), (0, -20)), on='Slab_a39c8d')
    for x, z in ((-29, 2), (-6, -22), (26, 14), (-14, 10), (18, -24)):
        b.point('drop', x, 0, z)
    for x0, z0, x1, z1 in ((-24, -24, 30, -24), (-18, 14, 24, 14), (27, -24, 27, 20), (-12, -28, -12, 24)):
        b.point('roll', x0, 0, z0)
        b.point('roll', x1, 0, z1)
    low = [(-28, -24.5, 90), (-4, -24.5, 90), (18, -25.5, 90), (28.5, -20, 0), (30, 4, 0), (24, 14, 300), (6, 17, 270), (-4, 23, 270), (-31, 7.5, 90), (-20, 9, 180), (-9, -12, 180), (-19, 0, 180)]
    high = [(-48, -42, 90), (-22, -43.5, 90), (16, -42.5, 90), (33, -42, 90), (50, -22, 0), (50, 14, 0), (42, 34, 330), (24, 39, 270), (2, 40, 270), (-32, 42, 270), (-50, 16, 180), (-50, -16, 180)]
    ring_starts(b, low + high)
    b.roads(8.0, 2.4, without=[(-24, -16), (0, -32)])
    b.air = dict(style='Day', sun=[49, -34, 0], sunColour='FFF2DC', sunPower=1.25, fog='C9D6DE', haze=0.0011, sky='2F78C4', above='7FA2C8', side='C4C4BC', under='8C887C', reach=420)
    b.water_look = dict(shallow='3FA79A', deep='0F5A5E', clarity=2.2, ripple=0.12, foam=0.1)


def faces(b, rim, y):
    """Three more benches nobody drives on, each a storey of sawn blocks, and the mountain they are cut from."""
    rnd = b.random
    high = (4.6, 5.4, 6.2)
    at, line = y, rim
    for k, h in enumerate(high):
        fine = walk(line, 7.5, True)
        for i, (p, q) in enumerate(zip(fine, fine[1:] + fine[:1])):
            x, z = (p[0] + q[0]) / 2, (p[1] + q[1]) / 2
            yaw, w = math.degrees(math.atan2(-(q[1] - p[1]), q[0] - p[0])), math.dist(p, q)
            n = (-(q[1] - p[1]) / w, (q[0] - p[0]) / w)
            back = rnd.choice((0.0, 0.0, 0.5, 1.1)) if k else rnd.choice((0.0, 0.25, 0.5))
            deep = 9.0
            cx, cz = x - n[0] * (deep / 2 + back), z - n[1] * (deep / 2 + back)
            tall = h + rnd.choice((0, 0, -1.3, 0.9))
            b.box(('SOLID' if k == 0 else 'DECO') + '_face__' + rnd.choice(('Strata_e4dfd4_runs', 'Strata_dcd6c8_runs', 'Strata_e9e5da_runs')), cx, at - 1.5, cz, w + 0.02, tall + 1.5, deep, yaw)
        line, at = moved(line, -7.5), at + h
    top = at
    def hill(x, z):
        d = math.hypot(x, z)
        side = 0.5 + 0.5 * math.sin(math.atan2(x, z) * 1.0 + 0.6)
        inner = max(abs(x) - 62, abs(z) - 54)
        rise = top - 3.5 + max(0, inner - 14) * (0.15 + 0.62 * side) + 15 * fbm(x, z, 46, 2) * smooth(14, 60, inner) + 4 * fbm(x, z, 15, 6) * smooth(10, 30, inner)
        return rise - 46 * smooth(70, 320, inner) * (1 - side)
    b.land(hill, 'Turf_7c8757', 560, 7.5, hole=lambda x, z: abs(x) < 66 and abs(z) < 58, steep='Cliff_cfc8ba', steep_at=0.82,
           paint=lambda x, z, h, up: 'Gravel_d2ccbe' if max(abs(x) - 62, abs(z) - 54) < 20 + 12 * fbm(x, z, 20, 9) else None)
    b.scatter(['Art/Drift/PassGenerated/Vegetation/Pine0', 'Art/Drift/PassGenerated/Vegetation/Pine1', 'Art/Flora/Bush_Round'], 130,
              lambda x, z: max(abs(x) - 62, abs(z) - 54) > 30 and abs(hill(x + 2, z) - hill(x, z)) + abs(hill(x, z + 2) - hill(x, z)) < 2.4, hill, 6, (2.2, 5.0), 250)


def derrick(b, x, z, yaw):
    """The old quarry crane: a mast, its boom and a block on the chain."""
    o, m, y = At(b, x, 4, z, yaw), 'Metal_c98a2b', 4
    box(o, 'SOLID_derrick__Concrete_a7a49b', 0, -0.1, 0, 3, 1.2, 3)
    mast(b, 'SOLID_derrick__' + m, x, z, y + 1, y + 15, 1.5, 2.2, 0.24)
    beam(o, 'DECO_derrick__' + m, (0, 2.5, 0.6), (0, 17, 19), 0.6)
    beam(o, 'DECO_derrick__' + DARK, (0, 15, 0), (0, 17, 19), 0.16)
    for q in (-1, 1):
        beam(o, 'DECO_derrick__' + DARK, (0, 15, 0), (q * 7, 1, -7), 0.16)
    beam(o, 'DECO_derrick__' + DARK, (0, 17, 19), (0, 9, 19), 0.14)
    box(o, 'DECO_derrick__Plaster_e6e0d2', 0, 6.4, 19, 4, 2.4, 2.4, bottom=True)


def wheel(o, part, x, e, r, w, hub=None):
    n = 16
    ring = lambda a, s: [(a, r + s * math.cos(2 * math.pi * i / n), e + s * math.sin(2 * math.pi * i / n)) for i in range(n)]
    q = 1 if x > 0 else -1
    A, B = ring(x - q * w / 2, r), ring(x + q * w / 2, r)
    o.solid(part, [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)] + [A, B])
    if hub:
        o.solid(hub, [ring(x + q * (w / 2 + 0.02), r * 0.5)], (0, r, e))


def digger(b, x, z, yaw):
    """A wheel loader with forks, as they carry marble."""
    o, m = At(b, x, 4, z, yaw), 'Metal_dda32a'
    for q in (-1, 1):
        for e in (-1.9, 1.9):
            wheel(o, 'SOLID_loader__Paint_26282b', q * 1.35, e, 0.95, 0.75, 'DECO_loader__' + m)
    box(o, 'SOLID_loader__' + m, 0, 1.0, -2.2, 2.3, 1.7, 3.2, bottom=True)
    box(o, 'SOLID_loader__' + m, 0, 0.8, 1.2, 1.6, 1.0, 3.2, bottom=True)
    box(o, 'SOLID_loader__Glass_2b3f4a', 0, 2.2, -0.5, 1.7, 1.5, 1.7, taper=0.08)
    box(o, 'DECO_loader__' + m, 0, 3.7, -0.5, 1.9, 0.18, 1.9, bottom=True)
    for q in (-1, 1):
        beam(o, 'DECO_loader__' + m, (q * 0.7, 1.9, 0.6), (q * 0.7, 0.6, 4.0), 0.36)
        box(o, 'SOLID_loader__' + DARK, q * 0.7, 0.25, 4.9, 0.3, 0.16, 2.2, bottom=True)
    box(o, 'SOLID_loader__' + DARK, 0, 0.3, 3.9, 2.6, 1.2, 0.25, bottom=True)


def lorry(b, x, z, yaw):
    o = At(b, x, 4, z, yaw)
    for q in (-1, 1):
        for e in (-3.6, -2.3, 2.9):
            wheel(o, 'SOLID_lorry__Paint_26282b', q * 1.1, e, 0.55, 0.42, 'DECO_lorry__Metal_9aa3a8')
    box(o, 'SOLID_lorry__' + DARK, 0, 0.8, -0.6, 2.2, 0.35, 8.4, bottom=True)
    box(o, 'SOLID_lorry__Wood_7a5636', 0, 1.15, -1.9, 2.5, 0.2, 6)
    box(o, 'SOLID_lorry__Metal_2f6f9c', 0, 0.9, 3.0, 2.4, 2.2, 2.1, bottom=True)
    box(o, 'DECO_lorry__Glass_2b3f4a', 0, 2.1, 3.1, 2.44, 0.8, 2.0, bottom=True)
    box(o, 'SOLID_lorry__Plaster_e6e0d2', 0, 1.35, -2.0, 2.1, 1.9, 4.2)


MAPS = {'bomb_port': port, 'bomb_depot': depot, 'bomb_marble': marble}
