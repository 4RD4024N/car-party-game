# -*- coding: utf-8 -*-
# NumberHiveModels.py - the Hive (NumberFloorMode.NumberHive), second design: a hollow of dark propolis with real combs hanging in it.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/NumberHiveModels.py
# Shader: CarParty/Hive Comb. Second UV x: 0 wax, 0.5 wax cap, 1 honey; y: light reaching it (honey: how thick, 0..1).
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from soft_kit import Soft, make, ease, TAU, Vector  # noqa: E402

WAX, HONEY = "#E9B94F", "#FFA81F"
BLACK, YELLOW, CREAM, EYE = "#2B2B2B", "#F2C230", "#F4ECD8", "#1F1F24"
CAP, HON = 0.5, 1.0
C60 = 1 / math.cos(math.pi / 6)


def hexring(half, soft):
    """12 points round a hexagon with flats to +-u: corners pulled in by soft (0 sharp .. 1 round)"""
    out = []
    for k in range(12):
        a = TAU * k / 12
        r = half if k % 2 == 0 else half * (C60 + (1.02 - C60) * soft)
        out.append((math.cos(a) * r, math.sin(a) * r))
    return out


def sheet(s, cells, pitch, place, kind_of, seed=1, back=1.5):
    """A comb: cells = set of (column, row); place(u, v, out) -> point; kind_of(c, r, rnd) -> 'empty' | 'honey' | 'cap'. Rounded lip round its outline."""
    rnd = random.Random(seed)
    mid = lambda c, r: ((c + 0.5 * (r % 2)) * pitch, r * pitch * 0.8660254)
    half = pitch / 2
    edges = {}
    for c, r in sorted(cells):
        cu, cv = mid(c, r)
        what = kind_of(c, r, rnd)
        ring = lambda h, soft, out: [place(cu + x, cv + y, out) for x, y in hexring(h, soft)]
        w = pitch * 0.01
        rows = [ring(half, 0, 0.0), ring(half * 0.9, 0.35, 0.0), ring(half * 0.8, 0.6, -7 * w)]
        light = [1.0, 1.0, 0.8]
        if what == "empty":
            rows += [ring(half * 0.76, 0.7, -80 * w)]
            light += [0.05]
            s.grid(rows, WAX, 0.0, light, cap1=True)
        elif what == "honey":
            s.grid(rows + [ring(half * 0.78, 0.65, -20 * w)], WAX, 0.0, light + [0.55])
            sag = rnd.uniform(-2, 5) * w
            s.grid([ring(half * 0.79, 0.65, -17 * w), ring(half * 0.55, 0.9, -11 * w + sag), ring(half * 0.2, 1, -8 * w + sag)], HONEY, HON, [0.35, 0.75, 1.0], cap1=True)
        else:
            up = rnd.uniform(2, 9) * w
            s.grid(rows[:2] + [ring(half * 0.82, 0.6, -5 * w)], WAX, 0.0, [1.0, 1.0, 0.7])
            s.grid([ring(half * 0.82, 0.6, -5 * w), ring(half * 0.6, 0.9, up * 0.7), ring(half * 0.25, 1, up)], WAX, CAP, [0.7, 0.95, 1.0], cap1=True)
        corners = [(cu + math.cos(TAU * (2 * k + 1) / 12) * half * C60, cv + math.sin(TAU * (2 * k + 1) / 12) * half * C60) for k in range(6)]
        odd = r % 2
        near = [(c + 1, r), (c + odd, r + 1), (c - 1 + odd, r + 1), (c - 1, r), (c - 1 + odd, r - 1), (c + odd, r - 1)]
        for k in range(6):
            if near[k] not in cells:
                edges.setdefault("e", []).append((corners[k - 1], corners[k], TAU * k / 6))
    away = {}
    key = lambda p: (round(p[0], 3), round(p[1], 3))
    for a, b, t in edges["e"]:
        for p in (a, b):
            q = away.setdefault(key(p), [0.0, 0.0])
            q[0] += math.cos(t)
            q[1] += math.sin(t)
    for a, b, t in edges["e"]:
        cols = []
        for p in (a, b):
            d = Vector(away[key(p)]).normalized()
            cols.append([place(p[0] + d.x * o * pitch, p[1] + d.y * o * pitch, z * pitch) for o, z in ((0, 0), (0.1, -0.05), (0.17, -0.25), (0.1, -0.7), (-0.25, -back))])
        s.grid([[x, y] for x, y in zip(*cols)], WAX, 0.0, [1.0, 0.95, 0.7, 0.35, 0.05], wrap=False, flip=True)


def curtain(seed, columns, lobes):
    """One of the great combs round the wall: bent to a ring 57 m out, its foot in lobes. Local origin on the hive's axis, comb towards +Y looking back in."""
    def fn(s):
        pitch, R = 6.4, 57.0

        def place(u, v, out):
            r = R - out - 2.2 * math.sin(v * 0.07) + 1.3 * math.sin(u * 0.16 + seed)
            a = u / R
            return (math.sin(a) * r, math.cos(a) * r, v)
        cells = set()
        for r in range(0, 9):
            for c in range(-columns, columns + 1):
                u = (c + 0.5 * (r % 2)) / (columns + 0.5)
                foot = min(abs((u - lu) / lw) ** 2 * 3.2 + lh for lu, lw, lh in lobes)
                if r >= foot and abs(u) < 1.0 - 0.10 * math.cos(r * 1.1 + seed):
                    cells.add((c, r))

        def kind(c, r, rnd):
            x = math.sin(c * 0.9 + seed) + math.cos(r * 0.8 + c * 0.35) + rnd.uniform(-0.9, 0.9)
            return "honey" if x > 0.55 else "cap" if x > -0.75 else "empty"
        sheet(s, cells, pitch, place, kind, seed)
    return fn


def comb(s):
    """A comb hanging free, 26 wide and 27 high, foot at 0: cells on the front, plain wax behind."""
    pitch, half = 3.7, 12.0
    place = lambda u, v, out: (-u, 1.6 + out + 0.8 * math.cos(u * 0.2), v)
    cells = {(c, r) for r in range(0, 9) for c in range(-4, 5) if abs((c + 0.5 * (r % 2)) * pitch) < half * math.sqrt(ease(-1.6, 4.5, r)) + 0.5}
    sheet(s, cells, pitch, place, lambda c, r, rnd: ("honey" if rnd.random() < 0.42 else "cap" if rnd.random() < 0.75 else "empty"), 5, back=0.85)
    # the back: one bulging face
    rows = []
    for k in range(9):
        v = -2.0 + 31.5 * k / 8
        w = (half + 2.2) * math.sqrt(ease(-4.5, 13, v))
        rows.append([(x * w, -0.6 - 1.4 * math.cos(x * 1.45), v) for x in (-1, -0.6, -0.2, 0.2, 0.6, 1)])
    s.grid(rows, WAX, 0.0, 0.5, wrap=False)


def cell(s):
    """A floor cell, 5.32 across the flats, 1 high: wax rim, honey under a clear skin level with it, tapering foot."""
    half = 2.66
    pts = lambda h, z, soft=0.0: [(x, y, z) for x, y in hexring(h, soft)]
    s.grid([pts(half * 0.8, -0.5), pts(half * 0.97, -0.05), pts(half, 0.32), pts(half * 0.985, 0.44), pts(half * 0.955, 0.495), pts(half * 0.93, 0.5), pts(half * 0.87, 0.5, 0.2),
            pts(half * 0.845, 0.485, 0.3), pts(half * 0.83, 0.455, 0.35)], WAX, 0.0, [0.1, 0.4, 0.7, 0.9, 1, 1, 1, 0.9, 0.6], cap0=True)
    s.grid([pts(half * 0.835, 0.462, 0.35), pts(half * 0.77, 0.47, 0.4), pts(half * 0.4, 0.472, 0.6)], HONEY, HON, [0.3, 0.8, 1.0], cap1=True)


def shell(s):
    """The hollow itself, seen from inside: ribs of propolis running up into a dome."""
    prof = [(66, -13), (65, -6), (64, 4), (63.5, 16), (62.5, 28), (60, 38), (55, 47), (46, 55), (33, 61), (17, 64), (0, 65)]
    rib = lambda a, k: 1 + (0.022 * math.sin(a * 11 + k * 0.35) + 0.014 * math.sin(a * 23 - k * 0.6)) * (1 - k / 10)
    s.lathe(prof, 72, WAX, 0.0, [0.35, 0.6, 0.8, 0.9, 0.95, 0.9, 0.8, 0.7, 0.65, 0.6, 0.6], rib, flip=True)


def pool(s):
    prof = [(0, 0)] + [(r, 0) for r in (10, 20, 30, 40, 50, 60, 66)]
    s.lathe(prof, 40, HONEY, HON, 1.0, flip=True)


def mound(s):
    """Wax grown up out of the honey, 13 wide 11 high, honey run over its head."""
    r = random.Random(3)
    wob = [r.uniform(-1, 1) for _ in range(4)]
    b = lambda a, k: 1 + 0.10 * math.sin(a * 3 + wob[0] + k * 0.5) + 0.05 * math.sin(a * 5 + wob[1] - k * 0.8)
    prof = [(6.6, -1), (5.6, 0.4), (4.6, 1.8), (4.0, 3.6), (4.15, 5.0), (3.4, 6.6), (3.0, 8.0), (2.9, 8.8), (2.0, 9.7), (0, 10)]
    s.lathe(prof, 20, WAX, 0.0, [0.1, 0.35, 0.5, 0.65, 0.8, 0.8, 0.9, 1, 1, 1], b)
    run = lambda a, k: b(a, 7) * (1.04 + (0.14 * max(0, math.sin(a * 4 + 1)) if k < 2 else 0))
    top = lambda a: 8.6 - 3.8 * max(0.0, math.sin(a * 4 + 1)) ** 2 - 1.2 * max(0.0, math.sin(a * 3 + 2))
    n = 28
    rows = []
    for f, g in ((1.0, 0.0), (1.09, 0.35), (1.06, 0.75), (0.78, 1.15), (0.35, 1.32), (0.001, 1.36)):
        row = []
        for i in range(n):
            a = TAU * i / n
            low = top(a)
            z = low + (9.0 - low) * min(1, g) + max(0, g - 1) * 4
            base = 3.0 + 1.1 * ease(8.5, 4.5, z)
            q = base * f * b(a, 6) * 1.03
            row.append((math.cos(a) * q, math.sin(a) * q, z))
        rows.append(row)
    s.grid(rows, HONEY, HON, [0.3, 0.8, 1, 1, 1, 1])


def fall(s):
    """A string of honey 20 long: a full lip above, a thread that swells and thins, thicker again where it lands at 0."""
    H, rows, light = 20.0, [], []
    for k in range(29):
        h = k / 28
        z = H * h
        r = 0.42 + 1.5 * ease(0.74, 1.0, h) ** 1.6 + 0.35 * ease(0.16, 0.0, h) + 0.13 * math.sin(h * 19) * (1 - ease(0.7, 0.9, h)) + 0.35 * math.exp(-((h - 0.47) / 0.035) ** 2)
        r *= math.sqrt(max(0.0004, 1 - ease(0.9, 1.0, h)))      # wells out of a cell: round at the top
        x, y = 0.22 * math.sin(h * 7), 0.16 * math.sin(h * 5 + 1)
        rows.append([(x + math.cos(TAU * i / 12) * r * 1.12, y + math.sin(TAU * i / 12) * r * 0.9, z) for i in range(12)])
        light.append(min(1, 0.35 + r * 0.45))
    s.grid(rows, HONEY, HON, light, cap1=True)


def coil(s):
    """Where a string lands: honey folding on itself, 5 wide."""
    prof = [(2.6, -0.1), (2.55, 0.16), (2.2, 0.42), (1.75, 0.5), (1.82, 0.72), (1.6, 0.95), (1.2, 1.02), (1.26, 1.22), (1.05, 1.42), (0.7, 1.5), (0.5, 1.8), (0, 1.9)]
    s.lathe(prof, 20, HONEY, HON, 1.0, lambda a, k: 1 + 0.05 * math.sin(a * 2 + k))


def drip(s):
    prof = [(0, -1.1), (0.24, -1.04), (0.41, -0.82), (0.44, -0.56), (0.34, -0.2), (0.2, 0.2), (0.1, 0.65), (0, 1.1)]
    s.lathe(prof, 12, HONEY, HON, 0.8)


def entrance(s):
    """The way out: a thick rolled lip of propolis round a hole 11 wide, facing +Y."""
    rows = []
    for r, y in ((8.6, -2), (8.4, 0.2), (7.5, 1.5), (6.4, 1.6), (5.6, 0.6), (5.3, -1.2), (5.2, -3)):
        rows.append([(-math.cos(TAU * i / 28) * r * (1 + 0.05 * math.sin(i * 1.7)), y, math.sin(TAU * i / 28) * r * 0.86 * (1 + 0.04 * math.sin(i * 2.3))) for i in range(28)])
    s.grid(rows, WAX, 0.0, [0.4, 0.7, 1, 1, 0.9, 0.8, 0.8])


def bee(s):
    """3 long, nose +Y: a round furry chest, striped tail, big eyes. Wings are NumberHiveBeeWing."""
    n = 14
    stripes = [BLACK, YELLOW, YELLOW, BLACK, YELLOW, YELLOW, BLACK, BLACK]
    rows = []
    for k, (y, r) in enumerate([(-1.72, 0.02), (-1.6, 0.22), (-1.3, 0.52), (-1.02, 0.66), (-0.98, 0.68), (-0.66, 0.72), (-0.34, 0.66), (-0.3, 0.63), (-0.05, 0.4)]):
        rows.append([(math.cos(TAU * i / n) * r, y, -math.sin(TAU * i / n) * r * 0.95 - 0.08 - 0.1 * (-0.6 - y)) for i in range(n)])
    s.grid(rows, stripes, 0.0)
    s.ball((0, 0.32, 0.06), (0.62, 0.6, 0.6), YELLOW, 14, 9)
    s.ball((0, 0.52, 0.02), (0.55, 0.5, 0.52), CREAM, 12, 8)
    s.ball((0, 1.02, -0.02), (0.44, 0.4, 0.42), BLACK, 12, 8)
    for x in (-1, 1):
        s.ball((x * 0.3, 1.14, 0.1), (0.2, 0.24, 0.27), EYE, 10, 7)
        s.ball((x * 0.33, 1.33, 0.22), 0.065, CREAM, 6, 4)
        s.tube([(x * 0.12, 1.2, 0.32), (x * 0.2, 1.42, 0.62), (x * 0.3, 1.7, 0.68)], [0.05, 0.04, 0.06], BLACK, 5)
        for y in (0.05, 0.36, 0.66):
            s.tube([(x * 0.35, y, -0.35), (x * 0.66, y - 0.08, -0.62), (x * 0.6, y - 0.22, -0.95)], [0.085, 0.07, 0.05], BLACK, 5)


def wing(s):
    """1.6 long along +X from its hinge, both sides drawn."""
    n = 14
    rim = []
    for i in range(n):
        a = TAU * i / n
        x = 0.8 - math.cos(a) * 0.8
        rim.append((x, math.sin(a) * 0.36 * (0.35 + 0.75 * math.sqrt(max(0, x / 1.6))), 0.0))
    s.add(rim + [(0.95, 0, 0.05)], [[i, (i + 1) % n, n] for i in range(n)] + [[(i + 1) % n, i, n] for i in range(n)], CREAM)


PARTS = [("NumberHiveCell", cell), ("NumberHiveDome", shell), ("NumberHiveHoneyPool", pool), ("NumberHivePillar", mound), ("NumberHiveComb", comb),
         ("NumberHiveWall", curtain(1, 4, [(-0.45, 0.6, 0.2), (0.5, 0.55, 1.4)])),
         ("NumberHiveWallB", curtain(4, 4, [(0.1, 0.75, 0.0), (-0.8, 0.5, 2.3), (0.85, 0.4, 1.6)])),
         ("NumberHiveFall", fall), ("NumberHiveCoil", coil), ("NumberHiveDrip", drip), ("NumberHiveEntrance", entrance),
         ("NumberHiveBee", bee), ("NumberHiveBeeWing", wing)]

if __name__ == "__main__":
    make(PARTS, "NumberHiveModels_report.json")
