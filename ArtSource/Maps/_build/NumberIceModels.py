# -*- coding: utf-8 -*-
# NumberIceModels.py - the Frozen Lake of DOĞRU KARE (NumberFloorMode.NumberIce): a mountain lake at night, everything at real size.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/NumberIceModels.py
# Shader CarParty/Frozen Lake, second UV x: 0 wood and stone (snow lies on its top), 0.2 snow, 0.4 needles (snow on the boughs), 0.6 lit glass and bulbs,
# 0.8 land (rock where steep, snow where flat), 1 ice; y: light reaching it. The aurora (CarParty/Aurora): x along it, y up it.
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from soft_kit import Soft, make, ease, TAU  # noqa: E402
from mathutils import noise, Vector  # noqa: E402
from SpleefTempleModels import contour, outward  # noqa: E402

WOODY, SNOW, NEEDLE, LAMP, LAND, ICE = 0.0, 0.2, 0.4, 0.6, 0.8, 1.0
WHITE, LOG, LOG_D, STONE, GREEN, WARM, DARK, BLUE = "#F2F2F7", "#6B4A2E", "#45331F", "#6B7380", "#2F4A2B", "#FFB226", "#26262E", "#A9C9E8"


def rough(x, y, s, seed=0.0):
    return noise.noise(Vector((x * s, y * s, seed)))


def cell(s):
    """A slab 5.32 flat to flat (sides to +-X), 1 thick, its edge worn round, its corners cut back to the flats."""
    r = 5.32 / math.sqrt(3)
    rows = []
    for k, z, q in ((0.97, -0.5, 0.3), (1.0, -0.36, 0.3), (1.0, 0.36, 0.3), (0.985, 0.46, 0.3), (0.95, 0.5, 0.3)):
        row = []
        for c in range(6):
            a = TAU * c / 6 + TAU / 4
            for t in (-1, 0, 1):
                b = a + t * 0.055
                row.append((math.cos(b) * r * k * (0.978 if t == 0 else 0.9707), math.sin(b) * r * k * (0.978 if t == 0 else 0.9707), z))
        rows.append(row)
    s.grid(rows, BLUE, ICE, [0.2, 0.5, 0.9, 1, 1], cap0=True, cap1=True)


def height(a, d):
    """The land round the lake: bank, shelf, forest slope, mountains; the valley opens at the south-west (a in turns)."""
    x, y = math.cos(a) * d, math.sin(a) * d
    bank = 1.0 * ease(51, 56, d) + 1.6 * ease(56, 74, d)
    hill = 26 * ease(76, 190, d) * (0.8 + 0.7 * rough(x, y, 0.012, 3))
    valley = 1 - 0.75 * math.exp(-((math.degrees(a) - 235) / 24) ** 2)
    ridge = 0.55 + 0.75 * abs(rough(x, y, 0.0075, 8)) * 1.5 + 0.35 * rough(x, y, 0.021, 1)
    mount = 78 * ease(170, 380, d) * ridge * valley * (1 - 0.5 * ease(380, 470, d))
    return -2.6 + bank + 1.2 * ease(48, 51, d) + hill + mount + 0.5 * rough(x, y, 0.09, 5) * ease(54, 70, d)


def near(d):
    """The land drawn in to the lake: 0.72 by the water, the mountains where they were"""
    return d * (0.72 + 0.28 * ease(70, 260, d))


def shore(s):
    n = 120
    ds = [47.5, 49.5, 51, 53, 56, 61, 68, 77, 90, 108, 130, 155, 182, 212, 245, 280, 315, 350, 385, 425, 470]
    rows = []
    for d in ds:
        row = []
        for i in range(n):
            a = TAU * i / n
            w = 3.6 * rough(math.cos(a) * 3, math.sin(a) * 3, 1.0, 2) + 1.3 * rough(math.cos(a) * 9, math.sin(a) * 9, 1.0, 4)
            q = d + max(w, -1.5) * (1 - ease(60, 100, d))
            # peaks off the rings: a jagged skyline
            q += 7 * rough(math.cos(a) * 5, math.sin(a) * 5, 1.0, d * 0.01) * ease(180, 280, d) * (1 if d < 460 else 0)
            row.append((math.cos(a) * near(q), math.sin(a) * near(q), height(a, d) if d > 48 else -4.5))
        rows.append(row)
    s.grid(rows, WHITE, LAND, flip=True)


def pine(seed, tall, wide):
    def build(s):
        r = random.Random(seed)
        s.lathe([(0.34, -1.2), (0.26, 1.6), (0.2, 2.4)], 7, LOG_D, WOODY)
        tiers = 6
        for k in range(tiers):
            t = k / (tiers - 1)
            low = 1.5 + (tall - 3.4) * t
            rad, h = wide * (1 - 0.8 * t) + 0.25, 3.0 - 0.9 * t
            lobes, turn = 9 - k // 2, r.uniform(0, 6)
            rows, n = [], lobes * 2
            for q, (f, up) in enumerate(((0.45, 0.35), (1.0, -0.12), (0.72, 0.55), (0.34, h * 0.62), (0.03, h))):
                row = []
                for i in range(n):
                    a = TAU * i / n + turn
                    tip = (1.0 if i % 2 == 0 else 0.7) if q in (1, 2) else 1
                    droop = -0.4 * rad * 0.28 if (q == 1 and i % 2 == 0) else 0
                    row.append((math.cos(a) * rad * f * tip, math.sin(a) * rad * f * tip, low + up + droop))
                rows.append(row)
            s.grid(rows, GREEN, NEEDLE, [0.15, 0.75, 1, 0.9, 1])
    return build


def cabin(s):
    """9 x 7, ridge along X, front +Y with porch, door and two lit windows; snow lies thick on the roof."""
    s.block((0, 0, 0.1), (10.4, 11, 1.0), 0.2, STONE, WOODY, 1)
    for k in range(9):
        z = 0.78 + k * 0.33
        for sy in (-1, 1):
            s.tube([(-4.9, sy * 3.4, z), (4.9, sy * 3.4, z)], 0.19, LOG if k % 2 else "#734C2E", 8, WOODY)
        for sx in (-1, 1):
            s.tube([(sx * 4.5, -3.8, z + 0.16), (sx * 4.5, 3.8, z + 0.16)], 0.19, "#734C2E" if k % 2 else LOG, 8, WOODY)
    for sx in (-1, 1):
        s.add([(sx * 4.5, -3.5, 3.6), (sx * 4.5, 3.5, 3.6), (sx * 4.5, 0, 6.0)], [[0, 1, 2] if sx > 0 else [2, 1, 0]], LOG, WOODY)
    s.block((0, 0, 2.1), (8.8, 6.6, 3.2), 0.1, LOG_D, WOODY, 1)
    for sy, y1 in ((-1, 4.6), (1, 6.2)):
        for z, thick, col, kind, grow in ((0.0, 0.2, LOG_D, WOODY, 0.0), (0.3, 0.52, WHITE, SNOW, -0.12)):
            n = 9
            top, low = [], []
            for i in range(n):
                x = -5.5 - grow + (11 + 2 * grow) * i / (n - 1)
                w = 0.12 * math.sin(i * 1.7) if kind == SNOW else 0
                pts = [(x, 0, 6.25 + z), (x, sy * y1 * 0.5, 6.25 - y1 * 0.33 + z), (x, sy * (y1 + w), 6.25 - y1 * 0.62 + z)]
                top.append([(p[0], p[1], p[2] + thick) for p in pts])
                low.append(pts)
            s.grid(top, col, kind, wrap=False, flip=sy > 0)
            s.grid(low, col, kind, wrap=False, flip=sy < 0, light=0.5)
            s.grid([[a[-1] for a in low], [a[-1] for a in top]], col, kind, wrap=False, flip=sy > 0)
            for i, turn in ((0, sy > 0), (n - 1, sy < 0)):
                s.grid([low[i], top[i]], col, kind, wrap=False, flip=not turn)
    s.block((0, 3.62, 1.65), (1.3, 0.16, 2.3), 0.05, "#8C3D24", WOODY, 1)
    s.ball((0.42, 3.76, 1.6), 0.07, WARM, 6, 4, WOODY)
    for sx in (-1, 1):
        s.block((sx * 2.6, 3.62, 2.1), (1.5, 0.1, 1.2), 0.04, WARM, LAMP, 1)
        for dx in (-0.8, 0, 0.8):
            s.block((sx * 2.6 + dx, 3.68, 2.1), (0.14 if dx else 0.08, 0.16, 1.4), 0.03, "#EFEFEA", WOODY, 1)
        for dz in (-0.66, 0, 0.66):
            s.block((sx * 2.6, 3.68, 2.1 + dz), (1.74, 0.16, 0.14 if dz else 0.08), 0.03, "#EFEFEA", WOODY, 1)
        s.tube([(sx * 4.6, 5.2, 0.4), (sx * 4.6, 5.2, 3.2)], 0.16, LOG, 8, WOODY)
        s.block((sx * 4.52 + sx * 0.25, 0, 2.2), (0.12, 1.4, 1.1), 0.03, WARM, LAMP, 1)
    s.block((-2.9, -1.4, 5.6), (1.2, 1.2, 4.0), 0.12, STONE, WOODY, 1)
    s.block((-2.9, -1.4, 7.75), (1.45, 1.45, 0.4), 0.16, WHITE, SNOW, 2)
    s.block((3.2, 5.0, 0.95), (1.9, 0.6, 0.7), 0.1, LOG, WOODY, 1)


def jetty(s):
    """A wooden landing 14 long, 3.4 wide, running out along +Y; the deck at 0.35."""
    r = random.Random(3)
    for k in range(22):
        s.block((r.uniform(-0.05, 0.05), 0.3 + k * 0.64, 0.25), (3.4, 0.56, 0.16), 0.03, (LOG, "#66543D", "#5C452E")[k % 3], WOODY, 1)
    for sx in (-1, 1):
        s.block((sx * 1.3, 7, 0.06), (0.22, 14, 0.24), 0.03, LOG_D, WOODY, 1)
        for y in (0.6, 5, 9.4, 13.6):
            s.tube([(sx * 1.75, y, -3.5), (sx * 1.75, y, 1.15)], 0.17, LOG_D, 8, WOODY)
            s.ball((sx * 1.75, y, 1.2), (0.24, 0.24, 0.13), WHITE, 8, 5, SNOW)
    s.at(1.75, 13.6, 1.3)
    s.lathe([(0.2, 0), (0.22, 0.06), (0.17, 0.1), (0.17, 0.42), (0.24, 0.46), (0, 0.66)], 8, [DARK, DARK, WARM, DARK, DARK], [WOODY, WOODY, LAMP, WOODY, WOODY])
    s.at()


def post(s):
    """A post 6.4 high the bulbs hang from, a lantern on its arm toward +Y."""
    s.lathe([(0.55, -0.4), (0.42, 0.25), (0.16, 0.45)], 10, WHITE, SNOW)
    s.lathe([(0.17, 0.2), (0.14, 6.4), (0, 6.45)], 8, LOG_D, WOODY)
    s.ball((0, 0, 6.48), (0.25, 0.25, 0.15), WHITE, 8, 5, SNOW)
    s.tube([(0, 0, 5.3), (0, 1.0, 5.5)], 0.08, LOG_D, 6, WOODY)
    s.at(0, 0.95, 4.55)
    s.lathe([(0.0, 0), (0.24, 0.02), (0.3, 0.1), (0.36, 0.7), (0.44, 0.74), (0.1, 1.0), (0, 1.02)], 8, [DARK, DARK, WARM, DARK, DARK, DARK], [WOODY, WOODY, LAMP, WOODY, WOODY, WOODY])
    s.at()


def bulbs(s):
    """A sagging string along X from post to post, 1 long (scaled to the gap), 6.2 up."""
    sag = lambda t: 6.2 - 1.5 * (1 - (2 * t - 1) ** 2)
    s.tube([(-9.8 + 19.6 * k / 14, 0, sag(k / 14)) for k in range(15)], 0.03, DARK, 4, WOODY)
    for k in range(1, 13):
        t = k / 13
        s.ball((-9.8 + 19.6 * t, 0, sag(t) - 0.2), (0.15, 0.15, 0.2), ("#FFB226", "#FFE9A8")[k % 2], 7, 5, LAMP)


def shelf(s):
    """The lake's shore: snow from the outermost slabs' own teeth out to under the land. Metres, level 0 the ice (HexDiscFloor, 5.3 pitches of 5.4)."""
    pitch = 5.4
    pts = contour([((q + r * 0.5) * pitch, r * math.sqrt(3) / 2 * pitch) for q in range(-7, 8) for r in range(-7, 8) if q * q + q * r + r * r <= 5.3 ** 2], pitch)
    ways = [math.atan2(y, x) for x, y in pts]
    teeth = lambda d, z, wild=0.0: [(x, y, z + wild * rough(x, y, 0.35, 2)) for x, y in outward(pts, d)]

    def ring(d, z, wild=0.0, soft=1.0):
        """Out of the teeth's own line into a round one"""
        row = []
        for (x, y), a in zip(outward(pts, 0.6), ways):
            px, py = x + (math.cos(a) * d - x) * soft, y + (math.sin(a) * d - y) * soft
            row.append((px, py, z + wild * rough(px, py, 0.22, 3)))
        return row
    s.sharp = 60.0
    s.grid([teeth(0.05, -2.6), teeth(0.05, -0.15)][::-1], BLUE, ICE, [1.0, 0.5])
    s.grid([teeth(0.05, -0.15), teeth(0.06, 0.22, 0.1), teeth(0.3, 0.5, 0.25), teeth(0.75, 0.68, 0.4), ring(33.6, 0.72, 0.7, 0.6), ring(35.6, 0.55, 0.8), ring(39, 0.15, 0.4), ring(45, -0.7)], WHITE, SNOW, [0.6, 0.85, 1, 1, 1, 1, 1, 1], flip=True)


def floe(s):
    r = random.Random(12)
    n = 11
    out = [r.uniform(0.75, 1.1) for _ in range(n)]
    s.grid([[(math.cos(TAU * i / n) * out[i] * k * 2.4, math.sin(TAU * i / n) * out[i] * k * 1.8, z) for i in range(n)] for k, z in ((0.9, -0.4), (1, 0.05), (0.95, 0.16))],
           [BLUE, WHITE], [ICE, SNOW], [0.4, 0.9, 1], cap0=True, cap1=True)


def rocks(s):
    r = random.Random(5)
    for k, (x, y, q) in enumerate(((0, 0, 1.9), (2.3, 0.7, 1.2), (-1.9, 0.9, 1.0))):
        n, m = 11, 7
        rows = []
        for j in range(m + 1):
            b = math.pi * j / m
            rows.append([(x + math.cos(TAU * i / n) * math.sin(b) * q * (1 + 0.35 * rough(i * 1.7 + k * 9, j * 1.3, 1.0, 7)),
                          y + math.sin(TAU * i / n) * math.sin(b) * q * (1 + 0.35 * rough(i * 1.7 + k * 9, j * 1.3, 1.0, 7)), 0.3 * q - math.cos(b) * q * 0.8) for i in range(n)])
        s.grid(rows, STONE, WOODY)


def aurora(s):
    """A curtain of light: a long bent ribbon, 400 out, 120 to 330 up; first face way inward, the shader draws both."""
    n, rows = 72, []
    for k in range(5):
        t = k / 4
        row = []
        for i in range(n):
            u = i / (n - 1)
            a = math.radians(20 + 150 * u)
            d = 400 + 46 * math.sin(u * 13) + 20 * math.sin(u * 31 + 1) - 30 * t
            row.append((math.cos(a) * d, math.sin(a) * d, 120 + 30 * math.sin(u * 7 + 0.6) + t * (200 + 40 * math.sin(u * 5))))
        rows.append(row)
    verts, faces = [p for row in rows for p in row], []
    for k in range(4):
        for i in range(n - 1):
            faces.append([k * n + i, k * n + i + 1, (k + 1) * n + i + 1, (k + 1) * n + i])
    s.add(verts, faces, WHITE, [(i % (n - 1)) / (n - 2) for _ in range(4) for i in range(n - 1)], [k / 4 for k in range(5) for _ in range(n)])


def land(x, y):
    """The land's height at a point of the shore model."""
    d = math.hypot(x, y)
    a = math.atan2(y, x)
    w = 3.6 * rough(math.cos(a) * 3, math.sin(a) * 3, 1.0, 2) + 1.3 * rough(math.cos(a) * 9, math.sin(a) * 9, 1.0, 4)
    return height(a, d - max(w, -1.5) * (1 - ease(60, 100, d)))


def forest(s):
    """The woods on the slopes, in the shore model's place: simple trees, 80 m and farther."""
    r = random.Random(21)
    placed = 0
    while placed < 330:
        a, d = r.uniform(0, TAU), 80 + 120 * r.random() ** 1.3
        x, y = math.cos(a) * d, math.sin(a) * d
        if rough(x, y, 0.02, 11) < -0.12:
            continue
        placed += 1
        tall, turn, z = r.uniform(8, 14), r.uniform(0, 6), land(x, y) - 0.8
        x, y = math.cos(a) * near(d), math.sin(a) * near(d)
        for k in range(3):
            n, rad = 7, tall * (0.25 - 0.06 * k)
            low, top = z + tall * (0.12 + 0.24 * k), z + tall * (0.52 + 0.24 * k)
            rows = [[(x + math.cos(TAU * i / n + turn + k) * rad * f, y + math.sin(TAU * i / n + turn + k) * rad * f, q) for i in range(n)]
                    for f, q in ((1.0, low), (0.5, low + (top - low) * 0.42), (0.02, top))]
            s.grid(rows, GREEN, NEEDLE, [0.6, 1, 1])


PARTS = [("NumberIceForest", forest), ("NumberIceCell", cell), ("NumberIceShore", shore), ("NumberIcePineA", pine(1, 11, 2.7)), ("NumberIcePineB", pine(2, 7.6, 2.2)), ("NumberIceCabin", cabin),
         ("NumberIceJetty", jetty), ("NumberIcePost", post), ("NumberIceBulbs", bulbs), ("NumberIceShelf", shelf), ("NumberIceFloe", floe), ("NumberIceRocks", rocks), ("NumberIceAurora", aurora)]

if __name__ == "__main__":
    make(PARTS, "NumberIceModels_report.json")
    # heights for NumberFloorMode.NumberIce.cs (Unity x, z = -x, -y here: the arena models are turned half round)
    for d in (54, 56.5, 58, 60, 62, 64, 66, 68, 70, 72, 76):
        print("LAND", d, ", ".join("%.1ff" % land(-math.sin(TAU * k / 32) * d, -math.cos(TAU * k / 32) * d) for k in range(32)))
