# -*- coding: utf-8 -*-
# SpleefKitchenModels.py - the Giant Kitchen (GiantKitchenMap), second design: a retro pastry kitchen, everything rounded.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefKitchenModels.py
# Shader CarParty/Spleef Kitchen Glaze, second UV x: 0 enamel, 0.2 steel, 0.4 matt (dough, paper, wood), 0.6 oven inside, 0.8 heating coil, 1 chocolate; y: light reaching it.
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from soft_kit import Soft, make, ease, TAU  # noqa: E402

ENAMEL, STEEL, MATT, INSIDE, COIL, CHOC = 0.0, 0.2, 0.4, 0.6, 0.8, 1.0
MINT, MINT_D, CREAM, CORAL, CORAL_D = "#7FC4B4", "#4F9A8C", "#F4ECD8", "#E8604C", "#A82A22"
CHROME, DARK, COPPER, BROWN, MILK = "#C9CDD2", "#2B2B2B", "#D07A45", "#4A2A18", "#7A4526"
DOUGH, BISCUIT, WHITE, PINK, RED = "#E2B877", "#C48D55", "#EFEFEA", "#F0A0B4", "#D9453A"
HOT, WALL = "#FF7A1F", "#6B3A22"


def square(s, half, y_rows, col, kind, n=5, **kw):
    """Rings of a rounded square: (half width, corner radius, height)"""
    rows = []
    for h, r, z in y_rows:
        row = []
        for q in range(4):
            cx, cy = ((1, 1), (-1, 1), (-1, -1), (1, -1))[q]
            for i in range(n):
                a = TAU * (q + i / (n - 1)) / 4
                row.append((cx * (h - r) + math.cos(a) * r, cy * (h - r) + math.sin(a) * r, z))
        rows.append(row)
    s.grid(rows, col, kind, **kw)


def cell(s):
    """A square of the bar, 6.42 wide, 1 high: soft edges, flat top (its groove and stamp are drawn by the shader)."""
    square(s, 0, [(2.95, 0.35, -0.5), (3.21, 0.42, -0.2), (3.21, 0.42, 0.34), (3.13, 0.42, 0.455), (2.98, 0.42, 0.5)], BROWN, CHOC, 4,
           light=[0.3, 0.7, 1, 1, 1], cap0=True, cap1=True)


def nuts(s):
    r = random.Random(4)
    for k in range(7):
        a, d = k * 2.4, 0.5 + 0.28 * k
        s.at(math.cos(a) * d, math.sin(a) * d, 0, rz=r.uniform(0, 360))
        s.lathe([(0.42, 0), (0.4, 0.07), (0.28, 0.13), (0, 0.16)], 10, [DOUGH, BISCUIT, BISCUIT], MATT)
    s.at()


def sprinkles(s):
    r = random.Random(9)
    for k in range(12):
        a, d = k * 2.39996, 0.68 * math.sqrt(k + 0.4)
        s.at(math.cos(a) * d, math.sin(a) * d, 0.07, rz=r.uniform(0, 180))
        s.tube([(-0.32, 0, 0), (-0.22, 0, 0.0), (0.22, 0, 0.0), (0.32, 0, 0)], [0.04, 0.1, 0.1, 0.04], (CORAL, MINT, CREAM, PINK, "#F2C230")[k % 5], 5, ENAMEL)
    s.at()


def knob(s, x, y, z, r, turn, col=CREAM):
    s.at(x, y, z, rx=-90)
    s.lathe([(r * 1.15, 0), (r * 1.15, 1), (r, 1.6), (r * 0.94, 5), (r * 0.8, 6), (0, 6.2)], 18, [CHROME, CHROME, col, col, col], [STEEL, STEEL, ENAMEL, ENAMEL, ENAMEL])
    s.at(x, y + 6.4, z, ry=turn)
    s.block((0, 0, r * 0.45), (1.3, 1.2, r * 0.8), 0.5, CORAL, ENAMEL, 1)
    s.at()


def oven(s):
    """190 wide, 124 high, front +Y at 62; the window is 128 x 56, its middle 52 up; a real inside with racks, coils and a baking tray."""
    x, z0, z1 = 68, 22, 82
    s.block((0, 0, 11), (190, 124, 22), 8, MINT)
    s.block((0, -4, 101), (190, 116, 38), 12, MINT)
    for sx in (-1, 1):
        s.block((sx * (x + 13.5), -4, 52), (27, 116, 78), 6, MINT)
    s.block((0, -54, 52), (150, 14, 70), 2, MINT, segs=1)
    # the inside: five walls, darker toward the back corners
    y0, y1 = -46, 54
    P = [(-x + 1.2, z0 + 1.2), (x - 1.2, z0 + 1.2), (x - 1.2, z1 - 1.2), (-x + 1.2, z1 - 1.2)]      # proud of the body's own faces
    for k in range(4):
        (ax, az), (bx, bz) = P[k], P[(k + 1) % 4]
        rows = []
        for t in range(5):
            y = y1 + (y0 - y1) * t / 4
            rows.append([(ax + (bx - ax) * i / 6, y, az + (bz - az) * i / 6) for i in range(7)])
        s.grid(rows, WALL, INSIDE, [0.35, 0.6, 0.8, 0.9, 0.75], wrap=False, flip=True)
    s.grid([[(x - 2 * x * i / 6, y0, z0 + (z1 - z0) * k / 4) for i in range(7)] for k in range(5)], WALL, INSIDE, [0.7, 1, 1, 1, 0.7], wrap=False)
    for z in (z0 + 5, z1 - 6):
        path = []
        for k in range(7):
            yy = -36 + k * 12
            path += [((-1 if k % 2 else 1) * 56, yy, z), ((1 if k % 2 else -1) * 56, yy, z)]
        s.tube(path, 1.7, HOT, 6, COIL)
    for z in (39, 40):
        if z == 39:
            for sy in (-38, 44):
                s.tube([(-x, sy, z), (x, sy, z)], 1.1, CHROME, 6, STEEL)
            for k in range(13):
                s.tube([(-60 + k * 10, -38, z), (-60 + k * 10, 44, z)], 0.7, CHROME, 5, STEEL)
    # tray of muffins
    s.block((0, 6, 42), (112, 60, 3.4), 1.4, DARK, STEEL, 2)
    for k in range(10):
        s.at(-44 + (k % 5) * 22, 20 - (k // 5) * 26, 43)
        s.lathe([(6.6, 0), (8.4, 9), (10.2, 10.4), (10, 14), (7.6, 18), (3.6, 20.4), (0, 21)], 16,
                [CORAL if k % 2 else CREAM, BISCUIT, BISCUIT, BROWN, BROWN, BROWN], [MATT, MATT, MATT, CHOC, CHOC, CHOC], bump=lambda a, q: 1 + (0.05 * math.sin(a * 8) if q < 2 else 0.04 * math.sin(a * 5)))
    s.at()
    # the door's frame round the window, chrome inside it, a long handle
    for z, h in ((17, 14), (87, 12)):
        s.block((0, 60, z), (164, 9, h), 4, CREAM)
    for sx in (-1, 1):
        s.block((sx * 73, 60, 52), (18, 9, 80), 4, CREAM)
    s.tube([(-64, 64, 24.5), (64, 64, 24.5), (64, 64, 80.5), (-64, 64, 80.5)], 1.3, CHROME, 6, STEEL, closed=True)
    s.tube([(-62, 64, 88), (-62, 74, 90), (-58, 77, 90), (0, 77, 90), (58, 77, 90), (62, 74, 90), (62, 64, 88)], 3.2, CHROME, 12, STEEL)
    # controls
    s.block((0, 54, 106), (176, 6, 20), 3, CREAM)
    for k, kx in enumerate((-70, -46, 46, 70)):
        knob(s, kx, 57, 106, 7, (20, -60, 100, -20)[k], CORAL if k in (0, 3) else MINT_D)
    s.at(0, 57, 106, rx=-90)
    s.lathe([(12, 0), (12, 2), (10.6, 2.8), (10.2, 2.2), (0, 2.2)], 28, [CHROME, CHROME, CHROME, WHITE], [STEEL, STEEL, STEEL, ENAMEL])
    s.at()
    s.tube([(0, 59.8, 106), (0, 59.8, 113.4)], 0.6, DARK, 5, MATT)
    s.tube([(0, 59.8, 106), (5, 59.8, 103)], 0.6, CORAL, 5, MATT)
    # hob on top
    for sx in (-48, 48):
        s.at(sx, 0, 119.5)
        s.lathe([(34, 0), (33, 2), (28, 2.4), (24, 1.2), (12, 1.2), (11, 4), (0, 4.4)], 28, [CHROME, CHROME, DARK, DARK, CHROME, CHROME], STEEL)
        for k in range(4):
            s.at(sx, 0, 125, rz=k * 90 + 45)
            s.tube([(8, 0, 0), (30, 0, 0), (32, 0, -4)], 1.7, DARK, 6, MATT)
    s.at()


def mixer(s):
    """A stand mixer 150 high, working end +Y: rolled foot, waisted column, a long rounded head over a steel bowl of chocolate."""
    s.block((0, 8, 7), (66, 118, 14), 6.5, CORAL, segs=4)
    s.lathe([(27, 13), (27, 16), (24, 17.5)], 32, CHROME, STEEL)
    rows = []
    for z, w, d, y in ((12, 27, 21, -30), (18, 23, 18, -31), (40, 17, 15, -34), (66, 16, 16, -35), (84, 19, 20, -33), (100, 23, 26, -30)):
        rows.append([(math.copysign(abs(math.cos(a)) ** 0.7, math.cos(a)) * w, y + math.copysign(abs(math.sin(a)) ** 0.7, math.sin(a)) * d, z) for a in (TAU * i / 24 for i in range(24))])
    s.grid(rows, CORAL)
    s.at(0, -66, 112, rx=-90)
    s.lathe([(0, 0), (12, 1.5), (20, 7), (24, 18), (25.5, 40), (25, 70), (23, 96), (20.5, 112), (20.5, 113), (21.8, 113.5), (21.8, 119), (20, 119.6), (18, 124), (11, 129), (0, 131)], 28,
            [CORAL] * 8 + [CHROME] * 3 + [CORAL] * 3, [ENAMEL] * 8 + [STEEL] * 3 + [ENAMEL] * 3)
    s.at()
    for sx in (-1, 1):
        s.block((sx * 25, -6, 112), (2.6, 74, 5), 1.2, CHROME, STEEL, 2)
        s.at(sx * 25, -44, 112, rz=-90 * sx, rx=-90)
        s.lathe([(6, -1), (6, 4), (4.8, 5.4), (0, 5.8)], 16, [CHROME, DARK, DARK], [STEEL, MATT, MATT])
        s.at()
    # bowl, chocolate, whisk
    y = 32
    s.at(0, y, 14)
    s.lathe([(17, 0), (18, 3), (15, 5), (24, 12), (33, 26), (37.5, 44), (38.5, 56), (40, 57), (40, 58.5), (37.8, 58.5), (36.6, 46)], 36, CHROME, STEEL, [0.5, 0.7, 0.6, 0.9, 1, 1, 1, 1, 1, 0.8, 0.5])
    s.lathe([(36.7, 47), (28, 48.4), (18, 46.5), (9, 50), (4, 53), (0, 53)], 28, BROWN, CHOC, bump=lambda a, k: 1 + (0.05 * math.sin(a * 3 + k * 1.2) if k else 0))
    s.tube([(40, 0, 50), (52, 0, 47), (55, 0, 36), (52, 0, 25), (36, 0, 24)], 2.6, CHROME, 8, STEEL)
    s.at(0, y, 0)
    s.lathe([(5, 76), (5, 86), (8, 88), (8, 94)], 16, CHROME, STEEL)
    for k in range(6):
        a = math.pi * k / 6
        loop = []
        for i in range(13):
            t = math.pi * i / 12
            q = math.sin(t) ** 0.8 * 0.5 * (1.0 if i in (0, 12) else 1) * 27
            loop.append((math.cos(a) * math.cos(TAU * i / 24) * 14, math.sin(a) * math.cos(TAU * i / 24) * 14, 78 - math.sin(t) ** 0.7 * 26 + 0 * q))
        s.tube(loop, 0.8, CHROME, 5, STEEL)
    s.at()


def drips(s, r, z, n, seed, col=BROWN, over=2.2, deepest=16.0):
    """Chocolate run over a round edge of radius r at height z: a collar with long and short tongues."""
    rnd = random.Random(seed)
    tongues = [rnd.uniform(0.15, 1.0) for _ in range(n)]
    m = n * 6
    rows = [[], [], [], [], [], []]
    for i in range(m):
        a = TAU * i / m
        k, t = divmod(i / 6.0, 1)
        lob = math.sin(math.pi * t) ** 0.8
        low = 2.5 + deepest * tongues[int(k) % n] * lob
        for q, (dr, dz) in enumerate(((-6, 1.0), (0, 1.6), (over, 0.0), (over * (0.8 + 0.3 * lob), -low * 0.55), (over * (0.9 + 0.55 * lob), -low * 0.92), (0.0, -low))):
            rows[q].append((math.cos(a) * (r + dr), math.sin(a) * (r + dr), z + dz))
    s.grid(rows, col, CHOC, flip=True)


def pot(s):
    """Copper pan of melted chocolate, 116 across, 66 high, boiled over its rim."""
    s.lathe([(0, 0), (50, 0), (54, 3), (56, 12), (56, 58), (58.5, 59), (58.5, 62), (55, 62.5), (53.6, 58), (53, 50)], 44, COPPER, STEEL, [0.4, 0.5, 0.7, 0.9, 1, 1, 1, 1, 0.8, 0.5])
    swirl = lambda a, k: 1 + (0.03 * math.sin(a * 3 + k * 1.1) if k else 0)
    s.lathe([(53.4, 57), (44, 58.4), (36, 57), (26, 59), (16, 57.4), (6, 60), (0, 60.4)], 36, [BROWN, MILK, BROWN, BROWN, MILK, BROWN], CHOC, bump=swirl)
    drips(s, 57.2, 61, 17, 3, over=2.6, deepest=30)
    for sy in (-1, 1):
        s.tube([(-14, sy * 56, 46), (-14, sy * 68, 48), (-8, sy * 72, 48), (8, sy * 72, 48), (14, sy * 68, 48), (14, sy * 56, 46)], 2.7, "#8A6A2E", 8, STEEL)


def cake(s):
    """On a footed stand, 92 across and 78 high: two layers under running chocolate, cream roses, cherries."""
    s.lathe([(0, 0), (20, 0), (21, 1.6), (12, 4), (5, 9), (4.6, 16), (9, 21), (40, 23), (45, 23.6), (46, 25), (45, 26.4), (0, 26.4)], 40, MINT)
    s.lathe([(36, 26.3), (37.4, 27.5), (37.4, 33), (36.4, 34), (36.4, 37), (37.4, 38), (37.4, 47), (36, 50), (0, 50.4)], 40, [BISCUIT, BISCUIT, CREAM, CREAM, CREAM, BISCUIT, BISCUIT, BROWN], MATT)
    drips(s, 35.6, 50, 15, 8, over=2.4, deepest=15)
    s.lathe([(33, 51), (0, 51.6)], 30, BROWN, CHOC)
    for k in range(8):
        a = TAU * k / 8
        s.at(math.cos(a) * 25.5, math.sin(a) * 25.5, 51)
        s.lathe([(6.2, 0), (6.8, 1.8), (5.2, 3.4), (5.6, 4.6), (3.8, 6.4), (3.6, 7.4), (0, 9.4)], 16, CREAM, MATT, bump=lambda q, i: 1 + 0.09 * math.sin(q * 6 + i))
        s.ball((0, 0, 10), 3.6, RED, 12, 8)
        s.tube([(0, 0, 13), (1, 0.6, 17), (3.4, 1.4, 20)], 0.4, "#4F7A44", 4, MATT)
    s.at()


def canister(col, lid):
    def fn(s):
        """Enamel tin 40 across, 58 high, with a cream label and a knobbed lid."""
        s.lathe([(0, 0), (18.4, 0), (20, 1.8), (20, 43), (19, 45)], 32, col)
        s.lathe([(20.35, 13), (20.4, 13.4), (20.4, 31.6), (20.35, 32)], 32, CREAM, MATT)
        s.lathe([(21, 44), (21.4, 45), (21.2, 49), (19, 51.4), (8, 53.4), (4, 53.6), (3, 54.6), (4.6, 56.4), (4.4, 59), (2.4, 60.4), (0, 60.6)], 32, [lid] * 6 + [CREAM] * 4)
    return fn


def macarons(s):
    """A leaning stack of five, 34 across, 50 high."""
    for k, col in enumerate((PINK, MINT, CREAM, CORAL, BISCUIT)):
        s.at((0, 1.6, -0.8, 1.2, 0.4)[k], (0, -1, 1.4, 0.2, -1)[k], k * 10.1, rx=(0, 1.5, -2, 2, -3)[k])
        s.lathe([(0, 0), (13, 0.4), (16.4, 2.2), (16.8, 3.4)], 24, col, MATT)
        s.lathe([(16.8, 3.2), (17.3, 3.8), (16.2, 4.4), (16.6, 5.2), (16.2, 6.0), (17.3, 6.5), (16.8, 7)], 30, [col, col, BROWN, BROWN, col, col], [MATT, MATT, CHOC, CHOC, MATT, MATT], bump=lambda a, i: 1 + 0.012 * math.sin(a * 30 + i))
        s.lathe([(16.8, 6.8), (16.4, 8), (13, 9.8), (0, 10.4)], 24, col, MATT)
    s.at()


def egg(s):
    s.lathe([(0, 0), (4.4, 0.7), (7.6, 3.6), (8.6, 7.4), (7.9, 12), (5.6, 16.4), (2.8, 19), (0, 19.8)], 22, "#F0C8A0", MATT)


def pin(s):
    """Rolling pin along X, 170 long, 22 thick."""
    s.at(0, 0, 11, ry=90)
    s.lathe([(0, -85), (3.6, -84.5), (5, -82), (4.4, -72), (3.2, -61), (3.2, -58.4), (9.4, -58), (11, -56), (11, 56), (9.4, 58), (3.2, 58.4), (3.2, 61), (4.4, 72), (5, 82), (3.6, 84.5), (0, 85)], 24,
            [CORAL] * 4 + [CHROME] + [BISCUIT] * 5 + [CHROME] + [CORAL] * 4, [ENAMEL] * 4 + [STEEL] + [MATT] * 5 + [STEEL] + [ENAMEL] * 4)
    s.at()


def chip(s):
    s.lathe([(0, 0), (8, 0.2), (9.5, 2), (9.2, 4.6), (7, 7.6), (4, 10.4), (2.2, 13), (1.4, 15), (0, 16)], 20, BROWN, CHOC, bump=lambda a, k: 1 + 0.02 * k * math.sin(a + k * 0.5))


def fridge(s):
    """Retro, 300 wide 680 high, front +Y."""
    s.block((0, 0, 350), (300, 230, 660), 46, MINT, segs=5)
    for z, h in ((520, 270), (205, 330)):
        s.block((0, 116, z), (284, 26, h), 12, MINT, segs=3)
        s.tube([(-112, 128, z - 50), (-112, 146, z - 44), (-112, 146, z + 44), (-112, 128, z + 50)], 6, CHROME, 10, STEEL)
    s.block((60, 130, 610), (90, 5, 22), 2.4, CHROME, STEEL, 2)
    for x in (-110, 110):
        s.block((x, 60, 12), (30, 30, 24), 6, DARK, MATT, 2)


def cupboard(s):
    """Wall cupboard 240 wide, 230 high, 100 deep, front +Y; two panelled doors."""
    s.block((0, -4, 115), (240, 92, 230), 6, MINT, segs=2)
    for sx in (-1, 1):
        s.block((sx * 58, 45, 115), (110, 9, 214), 4, MINT, segs=2)
        for x0, w, z, h in ((-44, 16, 115, 206), (44, 16, 115, 206), (0, 74, 212, 14), (0, 74, 18, 14)):
            s.block((sx * 58 + x0, 51, z), (w, 7, h), 3, CREAM, segs=2)
        s.ball((sx * 14, 58, 60), 5.5, "#E8B030", 14, 8, STEEL)


def shelf(s):
    """Open wall shelves 300 wide, 210 high, front +Y: plates, jars, bowls, a trailing plant."""
    for z in (0, 100):
        s.block((0, 0, z + 5), (300, 74, 10), 4, BISCUIT, MATT, 2)
        for sx in (-110, 110):
            s.tube([(sx, -34, z - 34), (sx, -8, z - 26), (sx, 26, z)], 3.4, DARK, 8, MATT)
    for k in range(4):
        s.at(-124 + k * 30, -12, 48, rx=-78)
        s.lathe([(0, 0), (20, 0), (34, 5), (36, 6), (34, 7), (19, 2.6), (0, 2.6)], 28, [WHITE, WHITE, MINT_D if k % 2 else CORAL, CORAL, WHITE, WHITE])
    s.at(40, 0, 10)
    s.lathe([(0, 0), (20, 0), (22, 3), (22, 44), (16, 52), (16, 58), (19, 59), (19, 66), (0, 67)], 24, [CORAL] * 5 + [BISCUIT] * 3, [ENAMEL] * 5 + [MATT] * 3)
    s.at(96, 0, 10)
    for k, c in enumerate((MINT, CREAM, PINK)):
        s.at(96, 0, 10 + k * 13)
        s.lathe([(14, 0), (15, 2), (32, 20), (36, 28), (34, 28), (28, 20)], 28, c)
    s.at(-100, 0, 110)
    s.lathe([(0, 0), (20, 0), (26, 40), (28, 41), (28, 46), (24, 46), (0, 42)], 24, [CREAM] * 5 + [BROWN], MATT)
    r = random.Random(6)
    for k in range(16):
        a, up = k * 2.4, r.uniform(0.2, 1)
        s.at(-100, 0, 152, rz=math.degrees(a), ry=-58 + up * 66)
        s.lathe([(0, 0), (5, 9), (8.4, 22), (6, 36), (0, 46)], 6, ("#4F7A44", "#6B9E5C")[k % 2], MATT, bump=lambda q, i: 1.0 if abs(math.sin(q)) < 0.5 else 0.35)
    for k in range(3):
        s.at(-10 + k * 50, 0, 110)
        s.lathe([(0, 0), (17, 0), (19, 2), (19, 38), (17, 40)], 24, (MINT, CREAM, CORAL)[k])
        s.lathe([(20, 39), (20, 46), (15, 49), (4, 50), (4, 56), (0, 57)], 24, (CREAM, CORAL, CREAM)[k])
    s.at()


PARTS = [("SpleefKitchenCell", cell), ("SpleefKitchenNuts", nuts), ("SpleefKitchenSprinkles", sprinkles), ("SpleefKitchenOven", oven), ("SpleefKitchenMixer", mixer),
         ("SpleefKitchenPot", pot), ("SpleefKitchenCake", cake), ("SpleefKitchenJar", canister(MINT, CORAL)), ("SpleefKitchenJarCocoa", canister(CORAL, MINT)),
         ("SpleefKitchenMacarons", macarons), ("SpleefKitchenEgg", egg), ("SpleefKitchenPin", pin), ("SpleefKitchenChip", chip), ("SpleefKitchenFridge", fridge),
         ("SpleefKitchenCupboard", cupboard), ("SpleefKitchenShelf", shelf)]

if __name__ == "__main__":
    make(PARTS, "SpleefKitchenModels_report.json")
