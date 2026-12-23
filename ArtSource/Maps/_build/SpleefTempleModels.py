# -*- coding: utf-8 -*-
# SpleefTempleModels.py - the Ancient Temple's six-sided floor stones, the jungle round it and the bottomless pit under it (SpleefMode.Map.Temple). The buildings are SpleefTemple.py's.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefTempleModels.py
# Floor stones (CarParty/Spleef Temple Stone) are plain blocks: what is cut into them is in SpleefTempleMaps.py's pictures. First UV: the stone's tile
# in those; second UV x: 0 top, 1 sides; y: light.
# Land, jungle and pit (CarParty/Spleef Temple Gorge): 0 rock, 0.25 ledges and earth, 0.5 leaves, 0.75 trunks, 1 falling water. y: light reaching it.
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from soft_kit import Soft, make, ease, TAU  # noqa: E402
from mathutils import noise, Vector  # noqa: E402

ROCK, EARTH, LEAF, TRUNK, WATER = 0.0, 0.25, 0.5, 0.75, 1.0
C = "#8D8478"
R = 5.92 / math.sqrt(3)      # corner radius of a stone 5.92 m flat to flat


def rough(x, y, s, seed=0.0):
    return noise.noise(Vector((x * s, y * s, seed)))


def fern(s):
    """Arching leaves, 1.7 across, 0.42 high"""
    r = random.Random(5)
    for i in range(8):
        a = TAU * (i + r.uniform(-0.3, 0.3)) / 8
        reach, top, wide = r.uniform(0.6, 0.85), r.uniform(0.26, 0.42), r.uniform(0.12, 0.17)
        o, t = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        rows = []
        for k in range(4):
            u = k / 3
            d, z = reach * u, 0.02 + top * math.sin(math.pi * min(1, u * 0.95 + 0.06)) * (1.15 - 0.4 * u)
            w = wide * math.sin(math.pi * (0.18 + 0.8 * u)) + 0.004
            rows.append([(o[0] * d - t[0] * w, o[1] * d - t[1] * w, z), (o[0] * d, o[1] * d, z + 0.03), (o[0] * d + t[0] * w, o[1] * d + t[1] * w, z)])
        lit = [0.35, 0.85, 1, 1]
        s.grid(rows, C, LEAF, lit, wrap=False, flip=True)


# The land round the court. Its rim is a hexagon RIM metres from the middle to each side, flat sides to +-Y (Unity +-Z); the map scales it to its own floor.
# Level 0 is the court's. A terrace runs along the rim, then the jungle climbs to a ring of cliffs; the pyramid stands on the +Y side, the gate and its way out on -Y.
RIM, N, CLIFF = 60.0, 132, 152.0
PYRAMID = (50.0, 59.0, 138.0)                                  # half as wide, front, back
FALLS = (math.radians(38), math.radians(142))
LEDGES = [(8, 2), (10, 7), (23, 10), (26, 20), (29, 70)]        # up from the hills' last row, back from it


def smooth(a, b, t):
    return ease(a, b, t)


def hexd(x, y):
    return max(abs(y), abs(y * 0.5 + x * 0.8660254), abs(y * 0.5 - x * 0.8660254))


def rim_at(a):
    """How far the rim is along this way"""
    return RIM / hexd(math.cos(a), math.sin(a))


def land(x, y):
    d = hexd(x, y) - RIM
    h = 0.2 + 0.35 * rough(x, y, 0.11, 1) * smooth(1, 6, d)
    up = smooth(10, 46, d) * 12 + smooth(38, 92, d) * 12 + (4.5 * rough(x, y, 0.035, 5) + 1.6 * rough(x, y, 0.1, 6)) * smooth(12, 40, d)
    if y < 0:
        up *= 0.12 + 0.88 * smooth(7, 26, abs(x))
    q = max(abs(x) - PYRAMID[0], PYRAMID[1] - y, y - PYRAMID[2])
    clear = smooth(1, 16, q)
    return (h + up) * clear - 0.4 * (1 - clear)


def towards(a, b):
    return (a - b + math.pi) % TAU - math.pi


def cliff_at(a, k):
    """Row k of the cliffs (-1: their foot)"""
    x, y = math.cos(a), math.sin(a)
    foot = land(x * CLIFF, y * CLIFF)
    if k < 0:
        return CLIFF, foot
    u = a / TAU * 34 + 0.45 * rough(x * 4, y * 4, 1.0, 3)
    rnd = random.Random((math.floor(u) % 34) * 13 + 5)
    cleft = 1 - ease(0.035, 0.09, min(abs(towards(a, f)) for f in FALLS))
    z, back = LEDGES[k]
    r = CLIFF + back + rnd.uniform(-6, 6) * (1 - 0.6 * cleft) * (1 if k < 4 else 0) + 1.8 * rough(x * 14, y * 14, 1.0, k * 1.7) + 6 * cleft * (1 - 0.15 * k)
    return r, 22 + z + rnd.uniform(-5, 5) * (1 - cleft) + 3 * rough(x * 7, y * 7, 1.0, k + 20)


def ground(s):
    """The land and the cliffs, one mesh"""
    ways = [TAU * i / N for i in range(N)]
    rows, kinds, light = [], [], []
    for d, kind, l in ((3, EARTH, 0.6), (6, EARTH, 0.8), (10, EARTH, 0.75), (15, EARTH, 0.5), (22, EARTH, 0.4), (32, EARTH, 0.4), (45, EARTH, 0.4), (60, EARTH, 0.45), (76, EARTH, 0.55), (92, EARTH, 0.8)):
        row = []
        for a in ways:
            r0 = rim_at(a)
            r = r0 + d + (CLIFF - r0 - 92) * (d / 92.0) ** 1.5
            x, y = math.cos(a) * r, math.sin(a) * r
            row.append((x, y, land(x, y) if d > 3 else 0.05))
        rows.append(row)
        kinds.append(kind)
        light.append(l)
    kinds[-1] = ROCK
    for k, kind in enumerate((EARTH, ROCK, EARTH, EARTH, EARTH)):
        rows.append([(math.cos(a) * cliff_at(a, k)[0], math.sin(a) * cliff_at(a, k)[0], cliff_at(a, k)[1]) for a in ways])
        kinds.append(kind)
        light.append(1.0)
    s.grid(rows, C, kinds, light, flip=True)
    for f in FALLS:
        pts = [(cliff_at(f, 3)[0] + 8, cliff_at(f, 3)[1] + 1)] + [(cliff_at(f, k)[0] - 2.5, cliff_at(f, k)[1] + (0.8 if k == 2 else 0)) for k in (2, 1, 0, -1)]
        fall, reach = [pts[0], pts[1]], pts[1][0]
        for r, z in pts[2:]:
            reach = min(r, reach - 0.6)
            fall.append((reach, z))
        t = (-math.sin(f), math.cos(f))
        rows = [[(math.cos(f) * (r - b) + t[0] * (5.5 + 0.4 * q) * u, math.sin(f) * (r - b) + t[1] * (5.5 + 0.4 * q) * u, z) for u, b in ((-1, 0), (-0.55, 1.1), (0, 1.5), (0.55, 1.1), (1, 0))]
                for q, (r, z) in enumerate(fall)]
        s.grid(rows, C, WATER, 1.0, wrap=False)
        s.grid(rows, C, WATER, 1.0, wrap=False, flip=True)


def both(s, rows, kind, light):
    s.grid(rows, C, kind, light, wrap=False)
    s.grid(rows, C, kind, light, wrap=False, flip=True)


def crown(s, x, y, z, rad, seed, tall=0.7, n=8):
    """A head of leaves: domed, its skirt ragged, hollow and dark beneath"""
    r = random.Random(seed)
    turn = r.uniform(0, TAU)
    ring = lambda k, h, wild, tooth: [(x + math.cos(turn + TAU * i / n) * rad * k * (1 + r.uniform(-wild, wild) + (tooth if i % 2 else -tooth)),
                                       y + math.sin(turn + TAU * i / n) * rad * k * (1 + r.uniform(-wild, wild) + (tooth if i % 2 else -tooth)),
                                       z + rad * (h + r.uniform(-0.12, 0.12) - (tooth if i % 2 else 0))) for i in range(n)]
    s.grid([ring(0.5, -0.42, 0.15, 0), ring(1.0, -0.08, 0.13, 0.07), ring(0.8, tall * 0.6, 0.15, 0.03), ring(0.33, tall, 0.2, 0)], C, LEAF, [0.1, 0.5, 0.92, 1], cap0=True, cap1=True)


def giant(s, x, y, z, r):
    """A tree of the jungle's roof on its board roots, lianas down from it"""
    tall, thick, turn = r.uniform(15, 22), r.uniform(0.75, 1.05), r.uniform(0, TAU)
    lean = (r.uniform(-1.5, 1.5), r.uniform(-1.5, 1.5))
    s.tube([(x, y, z - 1), (x + lean[0] * 0.2, y + lean[1] * 0.2, z + 4), (x + lean[0], y + lean[1], z + tall)], [thick * 1.25, thick, thick * 0.6], C, 7, TRUNK, [0.35, 0.6, 0.45])
    for k in range(4):
        a = turn + TAU * k / 4 + r.uniform(-0.3, 0.3)
        o, t = (math.cos(a), math.sin(a)), (-math.sin(a) * 0.16, math.cos(a) * 0.16)
        fin = [(0.3, 5.2), (1.5, 1.9), (3.2, -0.3)]
        for sgn in (-1, 1):
            rows = [[(x + o[0] * d + t[0] * sgn, y + o[1] * d + t[1] * sgn, z - 0.8) for d, _ in fin], [(x + o[0] * d, y + o[1] * d, z + h) for d, h in fin]]
            s.grid(rows, C, TRUNK, [0.3, 0.7], wrap=False, flip=sgn > 0)
    top = (x + lean[0], y + lean[1], z + tall)
    big = r.uniform(6.5, 8.5)
    crown(s, *top, big, r.random())
    for k in range(2):
        a = turn + TAU * k / 2 + r.uniform(-0.6, 0.6)
        crown(s, top[0] + math.cos(a) * big * 0.75, top[1] + math.sin(a) * big * 0.75, top[2] - r.uniform(1.5, 4), big * r.uniform(0.5, 0.65), r.random(), n=7)
    for k in range(3):
        a, d, long = r.uniform(0, TAU), big * r.uniform(0.45, 0.85), r.uniform(5, 11)
        lx, ly = top[0] + math.cos(a) * d, top[1] + math.sin(a) * d
        w = r.uniform(0.14, 0.3)
        both(s, [[(lx - w * f * math.sin(a), ly + w * f * math.cos(a), top[2] - 0.5 - long * u), (lx + w * f * math.sin(a), ly - w * f * math.cos(a), top[2] - 0.5 - long * u)] for u, f in ((0, 0.6), (0.6, 1.3), (1, 0.2))], LEAF, [0.5, 0.7, 0.9])


def palm(s, x, y, z, r):
    tall, a0 = r.uniform(8, 13), r.uniform(0, TAU)
    bend = r.uniform(1.0, 3.0)
    path = [(x + math.cos(a0) * bend * u * u, y + math.sin(a0) * bend * u * u, z - 0.5 + (tall + 0.5) * u) for u in (0, 0.5, 1)]
    s.tube(path, [0.42, 0.28, 0.24], C, 5, TRUNK, [0.4, 0.7, 0.6])
    x, y, z = path[-1]
    for k in range(8):
        a = a0 + TAU * k / 8 + r.uniform(-0.2, 0.2)
        o, t, long, up = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a)), r.uniform(3.6, 4.8), r.uniform(0.5, 1.7)
        rows = []
        for u, w in ((0, 0.12), (0.35, 0.85), (0.75, 0.7), (1, 0.05)):
            d, h = long * u, up * math.sin(u * 2.2) * 1.2 - 2.4 * u * u
            rows.append([(x + o[0] * d - t[0] * w, y + o[1] * d - t[1] * w, z + h - 0.35 * w), (x + o[0] * d, y + o[1] * d, z + h + 0.12), (x + o[0] * d + t[0] * w, y + o[1] * d + t[1] * w, z + h - 0.35 * w)])
        both(s, rows, LEAF, [0.5, 0.85, 1, 1])


def broad(s, x, y, z, r, big):
    """Big leaves from one root (a plantain)"""
    for k in range(6):
        a = TAU * k / 6 + r.uniform(-0.35, 0.35)
        o, t, up, out, w = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a)), big * r.uniform(0.75, 1.15), big * r.uniform(0.6, 0.95), big * 0.2
        rows = [[(x + o[0] * out * d + t[0] * w * f * v, y + o[1] * out * d + t[1] * w * f * v, z - 0.2 + up * h - abs(v) * 0.1 * f) for v in (-1, 0, 1)] for d, h, f in ((0.02, 0, 0.15), (0.35, 0.75, 1), (0.8, 0.95, 0.85), (1.1, 0.7, 0.05))]
        both(s, rows, LEAF, [0.3, 0.8, 1, 1])


def free(x, y, room=0.0):
    """Off the pyramid and off the way out through the gate"""
    if max(abs(x) - PYRAMID[0], PYRAMID[1] - y, y - PYRAMID[2]) < 2 + room:
        return False
    # the falls are seen from the court: nothing tall between
    if room > 2.5 and hexd(x, y) > RIM + 20 and min(abs(towards(math.atan2(y, x), f)) for f in FALLS) < 0.085:
        return False
    return not (y < 0 and abs(x) < 7 + room and hexd(x, y) < RIM + 62)


def spread(seed, d0, d1, apart, room):
    """Points between two distances from the rim, none closer than apart"""
    r, out = random.Random(seed), []
    for _ in range(int(9 * 440 * (d1 - d0 + apart) / apart ** 2)):
        a, d = r.uniform(0, TAU), r.uniform(d0, d1)
        q = rim_at(a) + d
        x, y = math.cos(a) * q, math.sin(a) * q
        if d0 <= hexd(x, y) - RIM <= d1 and math.hypot(x, y) < CLIFF - 3 and free(x, y, room) and all((x - p[0]) ** 2 + (y - p[1]) ** 2 > apart * apart for p in out):
            out.append((x, y))
    return out


SECTOR = lambda x, y: int((math.degrees(math.atan2(y, x)) % 360) // 60)


def jungle(sector):
    """All that grows in a sixth of the land; the camera sees two or three of them"""
    def fn(s):
        s.sharp = 75.0
        here = lambda pts, seed: [(x, y, random.Random(seed * 1000 + i)) for i, (x, y) in enumerate(pts) if SECTOR(x, y) == sector]
        for x, y, r in here(spread(1, 9, 17, 3.7, 1.5), 1):
            if r.random() < 0.55:
                broad(s, x, y, land(x, y), r, r.uniform(2.0, 3.4))
            else:
                crown(s, x, y, land(x, y) + 0.3, r.uniform(1.5, 2.5), r.random(), 0.8, 7)
        for x, y, r in here(spread(2, 16, 32, 10.5, 3), 2):
            (giant if r.random() < 0.5 else palm)(s, x, y, land(x, y), r)
        for x, y, r in here(spread(3, 17, 36, 5.4, 2), 3):
            crown(s, x, y, land(x, y) + 0.5, r.uniform(2.6, 4.4), r.random(), 0.8, 7)
        for x, y, r in here(spread(4, 34, 62, 10, 5), 4):
            z, tall = land(x, y), r.uniform(9, 16)
            s.tube([(x, y, z - 1), (x, y, z + tall)], [0.8, 0.6], C, 4, TRUNK, [0.3, 0.4])
            crown(s, x, y, z + tall, r.uniform(6.5, 9), r.random())
        for x, y, r in here(spread(5, 62, 88, 13, 3), 5):
            crown(s, x, y, land(x, y) + r.uniform(4, 9), r.uniform(7.5, 10.5), r.random(), 0.6, 8)
        r = random.Random(60 + sector)
        for i in range(11):
            a = TAU * (sector + (i + r.uniform(0.1, 0.9)) / 11) / 6
            if min(abs(towards(a, f)) for f in FALLS) < 0.05:
                continue
            q, z = cliff_at(a, 3)
            q += r.uniform(-3, 8)
            crown(s, math.cos(a) * q, math.sin(a) * q, z + r.uniform(0, 3), r.uniform(7, 10), r.random(), 0.6, 8)
    return fn


# the pit under the court: walls built of blocks going down into the dark (both shaders and the layers of SpleefTempleDark lose it there). Not scaled upwards
DEEP = 62.0
PITCH = 6.0                                                    # one stone to the next
SIDES = (17, 21, 25, 29)                                       # stones across the court, one rim for each
COPING, OUT = 0.95, 3.0                                        # the parapet's height; the rim's straight side lies this far outside the court (Gap in the map)


def contour(middles, pitch):
    """The edge of a floor of hexagons (flat sides to +-X) lying at these middles, going round against the clock"""
    laid, start = {(round(x, 1), round(y, 1)) for x, y in middles}, {}
    near = lambda x, y: any((round(x, 1) + i / 10, round(y, 1) + j / 10) in laid or (round(round(x, 1) + i / 10, 1), round(round(y, 1) + j / 10, 1)) in laid for i in (-1, 0, 1) for j in (-1, 0, 1))
    for x, y in middles:
        for k in range(6):
            if not near(x + math.cos(TAU * k / 6) * pitch, y + math.sin(TAU * k / 6) * pitch):
                p = [(x + math.cos(TAU * (k + v) / 6) * pitch / math.sqrt(3), y + math.sin(TAU * (k + v) / 6) * pitch / math.sqrt(3)) for v in (-0.5, 0.5)]
                start[(round(p[0][0]), round(p[0][1]))] = p
    first = key = next(iter(start))
    pts = []
    while True:
        a, b = start[key]
        pts.append(a)
        key = (round(b[0]), round(b[1]))
        if key == first:
            assert len(pts) == len(start)
            return pts


def outline(across):
    """The court's edge as its outer stones make it; the corner stones' outer sides are split at the middle"""
    n = across // 2
    edge = contour([((q + w * 0.5) * PITCH, w * math.sqrt(3) / 2 * PITCH) for q in range(-n, n + 1) for w in range(-n, n + 1) if abs(q + w) <= n], PITCH)
    pts = []
    for i, a in enumerate(edge):
        b = edge[(i + 1) % len(edge)]
        pts.append(a)
        middle = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
        turn = math.degrees(math.atan2(middle[1], middle[0])) % 60
        if min(turn, 60 - turn) < 0.01:
            pts.append(middle)
    return pts


def outward(pts, d):
    """The outline moved out by d all along"""
    moved = []
    for i, p in enumerate(pts):
        a, b = pts[i - 1], pts[(i + 1) % len(pts)]
        n = []
        for u, v in ((a, p), (p, b)):
            long = math.hypot(v[0] - u[0], v[1] - u[1])
            n.append(((v[1] - u[1]) / long, (u[0] - v[0]) / long))
        k = d / (1 + n[0][0] * n[1][0] + n[0][1] * n[1][1])
        moved.append((p[0] + (n[0][0] + n[1][0]) * k, p[1] + (n[0][1] + n[1][1]) * k))
    return moved


def half(across):
    return across // 2 * PITCH * math.sqrt(3) / 2 + PITCH / math.sqrt(3)


def rim(across):
    """The stonework the court fits like a key its lock: walls and parapet follow the stones' teeth, paving behind up to the land (the stonework's shader), in metres"""
    def fn(s):
        pts, h = outline(across), half(across)
        teeth = lambda d, z: [(x, y, z) for x, y in outward(pts, d)]
        # the straight six-sided rim, a point for each of the teeth's
        line = lambda d, z: [(math.cos(a) * rim_at(a) * d / RIM, math.sin(a) * rim_at(a) * d / RIM, z) for a in (math.atan2(y, x) for x, y in pts)]
        edge = h + OUT + 3.5 * (h + OUT) / RIM
        rows = [teeth(0.05, -DEEP - 0.5), teeth(0.05, -1.0), teeth(0.05, COPING - 0.14), teeth(0.2, COPING), line(h + 1.5, COPING), line(h + 1.66, COPING - 0.14), line(h + 1.66, 0.14), line(edge, 0.14), line(edge, -0.6)]
        s.sharp = 25.0
        s.grid(rows[::-1], ["#7D746A", "#A39A84", "#B5AD98", "#B5AD98", "#C2BAA4", "#C2BAA4", "#B5AD98", "#8C7F6B"])
        s.grid([line(h + 1, -DEEP), line(1, -DEEP)], "#2B2620", cap1=True)
    return fn


def rim_vines(across):
    """Creepers over the parapet and down the wall behind the stones' edge (the land's shader)"""
    def fn(s):
        r, pts = random.Random(across), outline(across)
        for i, p in enumerate(pts):
            b = pts[(i + 1) % len(pts)]
            long = math.hypot(b[0] - p[0], b[1] - p[1])
            if long < 3 or r.random() > 0.4:
                continue
            t = ((b[0] - p[0]) / long, (b[1] - p[1]) / long)
            o = (t[1], -t[0])
            middle, deep = r.uniform(0.9, long - 0.9), r.uniform(4, 13)
            for q in range(3):
                m, drop, w = middle + (q - 1) * 0.5 + r.uniform(-0.2, 0.2), deep * r.uniform(0.3, 1), r.uniform(0.2, 0.36)
                rows = []
                for z, d, f in ((COPING + 0.04, r.uniform(0.7, 1.3), 0.4), (COPING + 0.1, 0.2, 1.0), (COPING - 0.2, -0.04, 0.7)) + tuple((0.5 - drop * u, 0.01, (1.25 if n % 2 else 0.6) * (1 - 0.8 * u)) for n, u in enumerate((0.1, 0.4, 0.65, 0.85, 1.0))):
                    wob = r.uniform(-0.14, 0.14)
                    rows.append([(p[0] + o[0] * (d - b2) + t[0] * (m + wob + w * f * v), p[1] + o[1] * (d - b2) + t[1] * (m + wob + w * f * v), z) for v, b2 in ((-1, 0), (0, 0.03), (1, 0))])
                s.grid(rows, C, LEAF, [0.7, 1, 1, 0.9, 0.8, 0.7, 0.6, 0.5], wrap=False)
    return fn


def dark(s):
    """Layers of darkness across the pit, the lowest first (they are drawn in this order): what falls sinks into them"""
    for k in range(12):
        z = -47.0 + 3.0 * k
        s.grid([[(math.cos(TAU * c / 6) * 60.3 * 1.1547, math.sin(TAU * c / 6) * 60.3 * 1.1547, z) for c in range(6)], [(math.cos(TAU * c / 6), math.sin(TAU * c / 6), z) for c in range(6)]], C, 0.0, 1.0, cap1=True)


RED, BLUE, GOLDEN, WHITE, DARK = "#C0392B", "#2E6FB7", "#E8B03A", "#EDE8DC", "#2B2620"


def parrot(s):
    """A macaw without its wings, 1.5 long, beak to +Y; palette colours"""
    s.ball((0, 0.05, 0), (0.17, 0.34, 0.17), RED, 8, 5)
    s.ball((0, 0.42, 0.1), (0.13, 0.15, 0.14), RED, 7, 5)
    s.ball((0, 0.5, 0.09), (0.115, 0.1, 0.09), WHITE, 6, 4)
    s.grid([[(-0.05, 0.56, 0.07), (0.05, 0.56, 0.07), (0.05, 0.56, 0.17), (-0.05, 0.56, 0.17)], [(-0.01, 0.7, 0.0), (0.01, 0.7, 0.0), (0.01, 0.7, 0.03), (-0.01, 0.7, 0.03)]], DARK, 0.0, 1.0, flip=True, cap1=True)
    s.grid([[(-0.1, -0.22, 0.02), (0.1, -0.22, 0.02), (0.1, -0.22, 0.08), (-0.1, -0.22, 0.08)], [(-0.03, -0.95, -0.08), (0.03, -0.95, -0.08), (0.03, -0.95, -0.05), (-0.03, -0.95, -0.05)]], BLUE, 0.0, 1.0, cap1=True)


def parrot_wing(side):
    """From the shoulder out to +-X, red, then gold, then blue"""
    def fn(s):
        cut = ((0, 0.2, -0.16), (0.32, 0.26, -0.22), (0.6, 0.16, -0.26), (1.0, -0.12, -0.3))
        rows = [[(side * d, b, 0.0), (side * d, (f + b) / 2, 0.035), (side * d, f, 0.0)] for d, f, b in cut]
        for flip in (False, True):
            s.grid(rows, [RED, GOLDEN, BLUE], 0.0, 1.0, wrap=False, flip=flip)
    return fn


if __name__ == "__main__":
    make([("SpleefTempleFern", fern), ("SpleefTempleLand", ground), ("SpleefTempleDark", dark),
          ("SpleefTempleParrot", parrot), ("SpleefTempleParrotWingL", parrot_wing(-1)), ("SpleefTempleParrotWingR", parrot_wing(1))]
         + [("SpleefTempleRim%d" % n, rim(n)) for n in SIDES] + [("SpleefTempleRimVines%d" % n, rim_vines(n)) for n in SIDES]
         + [("SpleefTempleJungle%d" % k, jungle(k)) for k in range(6)], "SpleefTempleModels_report.json")
