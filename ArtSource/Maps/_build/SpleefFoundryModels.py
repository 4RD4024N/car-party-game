# -*- coding: utf-8 -*-
# SpleefFoundryModels.py - the Foundry of ÇÖKEN ZEMİN (SpleefMode.Map.Foundry): steel plates over a pit of molten metal in a melting shop, at real size.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefFoundryModels.py
# Shader CarParty/Spleef Foundry, second UV x: 0 painted steel, 0.2 bare steel, 0.4 brick and concrete, 0.6 molten metal, 0.8 lamps and lit glass, 1 floor plate; y: light reaching it.
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from soft_kit import Soft, make, ease, TAU  # noqa: E402
from SpleefTempleModels import RIM, SIDES, half, outline, outward, rim_at  # noqa: E402

PAINT, BARE, BRICK, HOT, LAMP, PLATE = 0.0, 0.2, 0.4, 0.6, 0.8, 1.0
IRON, IRON_D, STEEL, YELLOW, RED, BLUE = "#4A4E54", "#2C2E33", "#9AA0A8", "#EDBD29", "#A82A22", "#3F5566"
BRICKS, STONE, MOLTEN, LIGHT, RUST = "#8F4230", "#808080", "#FF8A1F", "#FFE9A8", "#6E4330"


def beam(s, a, b, w, h, col, kind=PAINT):
    """A solid bar from a to b, w across, h deep."""
    ax, ay, az = a
    dx, dy, dz = b[0] - ax, b[1] - ay, b[2] - az
    flat = math.hypot(dx, dy)
    s.at(ax, ay, az, rz=math.degrees(math.atan2(dy, dx)), ry=-math.degrees(math.atan2(dz, flat)))
    long_ = math.sqrt(flat * flat + dz * dz)
    s.block((long_ / 2, 0, 0), (long_, w, h), 0.06, col, kind, 1)
    s.at()


def cell(s):
    """A cast plate, six-sided, 5.92 flat to flat (sides to +-X), 1 thick, its edge rolled over: 32 triangles; tread, frame and bolts are the shader's."""
    ring = lambda k, z: [(math.cos(TAU * c / 6 + TAU / 4) * 5.92 / math.sqrt(3) * k, math.sin(TAU * c / 6 + TAU / 4) * 5.92 / math.sqrt(3) * k, z) for c in range(6)]
    s.grid([ring(1, -0.5), ring(1, 0.42), ring(0.973, 0.5)], IRON, PLATE, [0.4, 1, 1], cap0=True, cap1=True)


DECK = 8.0                                                     # fixed plates round the pit, this wide past the floor's teeth (DeckOut in the map)


def rim(across):
    """What the floor is let into, cut to the plates' teeth like a lock to its key: the pit's wall, a yellow lip, then the floor's own pattern going on as
    fixed plates, level with the shop's ground. Metres, level 0 the plates' top."""
    def fn(s):
        pts, h = outline(across), half(across)
        teeth = lambda d, z: [(x, y, z) for x, y in outward(pts, d)]
        line = lambda d, z: [(math.cos(a) * rim_at(a) * d / RIM, math.sin(a) * rim_at(a) * d / RIM, z) for a in (math.atan2(y, x) for x, y in pts)]
        s.sharp = 25.0
        rows = [teeth(0.05, -9), teeth(0.05, -0.75), teeth(0.05, 0.3), teeth(0.05, 0.86), teeth(0.14, 0.95), teeth(0.42, 0.95)]
        s.grid(rows[::-1], [YELLOW, YELLOW, YELLOW, IRON, BRICKS], [PAINT, PAINT, PAINT, PAINT, BRICK])
        s.grid([teeth(0.42, 0.95), line(h + DECK, 0.95)][::-1], IRON, PLATE)
        s.grid([line(h + DECK, 0.95), line(h + DECK + 0.5, 0.95)][::-1], YELLOW, PAINT)
    return fn


def apron(s):
    """The shop's floor from a six-sided hole 1 to its side out to a circle; the map scales it."""
    ways = [TAU * k / 48 for k in range(48)]
    s.grid([[(math.cos(a) * rim_at(a) / RIM, math.sin(a) * rim_at(a) / RIM, 0) for a in ways], [(math.cos(a) * 1.72, math.sin(a) * 1.72, 0) for a in ways]], STONE, PAINT, flip=True)


def bolts(s, r, z, n, size=0.22):
    for k in range(n):
        a = TAU * k / n
        s.ball((math.cos(a) * r, math.sin(a) * r, z), size, STEEL, 6, 4, BARE)


def furnace(s):
    """A blast furnace 46 high, front +Y; its tapping arch is 16 x 8, the middle of it 5.4 up at y = 12.4."""
    s.block((0, 0, 0.6), (30, 27, 2.4), 0.4, STONE, BRICK, 1)
    s.lathe([(12.4, 1.6), (12.4, 11), (12.9, 11.2), (12.9, 12.2), (11.4, 12.6), (12.2, 19), (12.0, 21), (8.4, 36), (8.4, 39), (9.2, 39.2), (9.2, 40.2), (5, 44), (5, 46), (0, 46)], 32,
            [IRON, YELLOW, YELLOW, YELLOW, RUST, IRON, IRON, IRON, YELLOW, YELLOW, IRON, IRON_D, IRON_D], PAINT)
    for z, r in ((15, 11.9), (18, 12.25), (24, 11.3), (28, 10.35), (32, 9.45)):
        s.lathe([(r - 0.3, z - 0.35), (r + 0.18, z - 0.35), (r + 0.18, z + 0.35), (r - 0.3, z + 0.35)], 32, IRON_D, PAINT)
        bolts(s, r + 0.2, z, 24)
    # hot blast main with its elbows into the hearth
    path = [(math.cos(TAU * k / 28) * 15.4, math.sin(TAU * k / 28) * 15.4, 15.6) for k in range(28)]
    s.tube(path, 1.15, BLUE, 10, PAINT, closed=True)
    for k in range(14):
        a = TAU * (k + 0.5) / 14
        c, q = math.cos(a), math.sin(a)
        s.tube([(c * 15.2, q * 15.2, 15), (c * 15.0, q * 15.0, 13), (c * 13.6, q * 13.6, 11.6), (c * 12, q * 12, 11)], 0.48, BLUE, 7, PAINT)
    # tapping arch: brick jambs, glowing inside, a hood over it
    for sx in (-1, 1):
        s.block((sx * 9.2, 12.4, 4.6), (2.6, 4.4, 9.4), 0.3, BRICKS, BRICK, 1)
    s.block((0, 12.4, 10), (21, 4.4, 2.0), 0.3, BRICKS, BRICK, 1)
    s.grid([[(8 - 16 * i / 8, 13.2 - 0.6 * math.sin(math.pi * i / 8), 1.4 + 7.7 * k / 4) for i in range(9)] for k in range(5)], MOLTEN, HOT, [1, 0.9, 0.7, 0.5, 0.35], wrap=False)
    s.block((0, 15.4, 11.4), (20, 5, 0.6), 0.12, YELLOW, PAINT, 1)
    # runner: a trough out to y = 40 with metal in it
    for sx in (-1, 1):
        s.block((sx * 2.9, 27.2, 1.1), (1.4, 26.4, 2.0), 0.25, BRICKS, BRICK, 1)
    s.grid([[(2.3 - 4.6 * i / 4, 13.5 + 27 * k / 12, 1.75 - 0.35 * k / 12) for i in range(5)] for k in range(13)], MOLTEN, HOT, 1.0, wrap=False)
    # its end block over the pit's lip, the metal goes down inside
    s.block((0, 40.9, 1.15), (7.2, 1.2, 2.3), 0.2, IRON_D, PAINT, 1)
    s.block((0, 40.9, 2.4), (5.4, 0.9, 0.35), 0.1, YELLOW, PAINT, 1)
    # platforms with solid rails
    for z, r in ((21.6, 15), (38.4, 11.6)):
        s.lathe([(r - 4, z), (r, z), (r, z + 0.4), (r - 4, z + 0.4)], 28, IRON_D, PAINT)
        for up, w in ((1.0, 0.14), (1.7, 0.18)):
            s.tube([(math.cos(TAU * k / 28) * r * 0.985, math.sin(TAU * k / 28) * r * 0.985, z + up) for k in range(28)], w, YELLOW, 5, PAINT, closed=True)
        for k in range(14):
            a = TAU * k / 14
            s.tube([(math.cos(a) * r * 0.985, math.sin(a) * r * 0.985, z), (math.cos(a) * r * 0.985, math.sin(a) * r * 0.985, z + 1.7)], 0.14, YELLOW, 5, PAINT)
    # four legs, off-gas pipes over the top
    for sx in (-1, 1):
        for sy in (-1, 1):
            beam(s, (sx * 16.5, sy * 13.5, 0), (sx * 13, sy * 10, 38.4), 1.3, 1.3, IRON_D)
        s.tube([(sx * 3.4, 0, 43), (sx * 5.5, 0, 48), (sx * 10, 0, 51), (sx * 17, 0, 49), (sx * 22, 0, 43), (sx * 23, 0, 0)], 1.7, RUST if sx < 0 else IRON, 12, PAINT)


def ladle(s):
    """A casting ladle, its hook's eye at the origin, hanging 17 down; metal glows at its brim."""
    for sx in (-1, 1):
        s.tube([(sx * 0.5, 0, 14), (sx * 0.5, 0, 0)], 0.14, IRON_D, 6, PAINT)
        s.block((sx * 5.1, 0, -6.6), (0.7, 1.5, 9.6), 0.2, YELLOW, PAINT, 1)
        s.at(sx * 4.2, 0, -11, ry=90 * sx)
        s.lathe([(0.75, 0), (0.75, 1.7), (0, 1.75)], 12, STEEL, BARE)
        s.at()
    s.block((0, 0, 0), (2.4, 2.0, 2.2), 0.4, YELLOW, PAINT, 2)
    s.block((0, 0, -2.0), (11.4, 1.7, 1.5), 0.3, YELLOW, PAINT, 1)
    prof = [(0, -17), (3.3, -17), (3.7, -16.4), (4.05, -12.4), (4.5, -12.3), (4.5, -11.2), (4.15, -11.1), (4.45, -7.6), (4.8, -7.5), (4.8, -7.0), (4.2, -7.0), (4.05, -8.0), (0, -8.0)]
    s.lathe(prof, 24, [IRON_D, IRON_D, IRON, IRON, YELLOW, IRON, IRON, STEEL, STEEL, BRICKS, BRICKS, MOLTEN], [PAINT, PAINT, PAINT, PAINT, PAINT, PAINT, PAINT, BARE, BARE, BRICK, BRICK, HOT])
    s.at(0, 4.5, -7.6, rx=-62)
    s.lathe([(1.3, -0.6), (1.0, 1.1), (0.75, 1.1), (0.9, 0)], 10, IRON_D, PAINT)
    s.at()


def bridge(s):
    """The travelling crane's bridge, 100 long along X, its rails' top at 0."""
    for sy in (-1, 1):
        s.block((0, sy * 3.2, 1.7), (100, 1.5, 3.4), 0.15, YELLOW, PAINT, 1)
        for k in range(19):
            s.block((-45 + k * 5, sy * 3.98, 1.7), (0.35, 0.16, 3.0), 0.04, "#C99A12", PAINT, 1)
    for sx in (-1, 1):
        s.block((sx * 49, 0, 0.9), (2.4, 11, 2.0), 0.3, IRON_D, PAINT, 1)


def trolley(s):
    """What runs on the bridge: winch, motor, the driver's cab hung under one end; the ladle's rope leaves at the origin."""
    s.block((0, 0, 4.3), (9, 9.4, 1.6), 0.25, RED, PAINT, 1)
    s.block((-2, 1.5, 5.9), (3.4, 3, 2.2), 0.4, BLUE, PAINT, 1)
    s.at(1.8, -3.4, 6.2, rx=-90)
    s.lathe([(0, 0), (1.5, 0), (1.5, 0.4), (1.15, 0.5), (1.15, 5.6), (1.5, 5.7), (1.5, 6.1), (0, 6.1)], 14, IRON_D, PAINT)
    s.at(-14, -5.6, -0.4)
    s.block((0, 0, 0), (4.4, 3.2, 3.8), 0.25, YELLOW, PAINT, 1)
    s.block((0, -0.2, 0.3), (4.5, 3.0, 1.7), 0.1, LIGHT, LAMP, 1)
    s.at()


def column(s):
    """A hall column 44 high: two flanges laced together, a bracket for the crane rail toward +Y at 30."""
    s.block((0, 0, 0.7), (4.2, 4.2, 1.6), 0.25, STONE, BRICK, 1)
    for sy in (-1, 1):
        s.block((0, sy * 1.35, 22), (2.4, 0.45, 44), 0.06, IRON, PAINT, 1)
    for k in range(14):
        z = 1.6 + k * 3
        beam(s, (0, -1.3, z), (0, 1.3, z + 3), 0.45, 0.3, IRON)
    s.block((0, 0, 3.4), (2.6, 3.4, 3.4), 0.1, YELLOW, PAINT, 1)
    s.block((0, 2.7, 29.2), (2.0, 3.4, 1.4), 0.15, IRON_D, PAINT, 1)


def truss(s):
    """A roof truss 100 long along X (scaled to the hall), its foot at 0."""
    s.block((0, 0, 0.5), (100, 1.0, 1.0), 0.08, IRON, PAINT, 1)
    for sx in (-1, 1):
        beam(s, (sx * 50, 0, 3), (0, 0, 9), 1.0, 0.9, IRON)
        for k in range(8):
            x, x2 = sx * k * 6.25, sx * (k + 0.5) * 6.25
            top = lambda q: 9 - abs(q) * 0.12
            beam(s, (x, 0, 0.8), (x2, 0, top(x2)), 0.5, 0.45, IRON)
            beam(s, (x2, 0, top(x2)), (sx * (k + 1) * 6.25, 0, 0.8), 0.5, 0.45, IRON)


def floodlight(s):
    """A hanging hall lamp: bell shade 2.6 across, its glass at the foot."""
    s.tube([(0, 0, 6), (0, 0, 1.6)], 0.08, IRON_D, 5, PAINT)
    s.lathe([(0, 0.1), (1.05, 0.1), (1.3, 0), (1.35, 0.12), (0.75, 1.1), (0.4, 1.8), (0, 1.9)], 16, [LIGHT, IRON_D, IRON_D, "#335C29", "#335C29", IRON_D], [LAMP, PAINT, PAINT, PAINT, PAINT, PAINT])


def coils(s):
    """Three coils of strip, two down and one on top."""
    for x, z in ((-2.35, 2.2), (2.35, 2.2), (0, 6.1)):
        s.at(x, -2, z, rx=-90)
        s.lathe([(0.9, 0), (1.2, 0.06), (1.5, 0), (1.8, 0.06), (2.1, 0), (2.25, 0.12), (2.25, 3.9), (2.1, 4), (1.8, 3.94), (1.5, 4), (1.2, 3.94), (0.9, 4), (0.9, 0)], 28, STEEL, BARE)
        for a in (0, 2.1, 4.2):
            s.block((math.cos(a) * 2.24, math.sin(a) * 2.24, 2), (0.1, 0.1, 4.04), 0.03, IRON_D, PAINT, 1)
    s.at()
    for sx in (-1, 1):
        s.block((sx * 4.7, 0, 0.35), (0.9, 5, 0.7), 0.08, "#66543D", BRICK, 1)


def billets(s):
    """Billets cooling on a bed: the top ones still glow."""
    for z, n, hot in ((0.5, 7, 0), (1.5, 6, 0), (2.5, 5, 1)):
        for k in range(n):
            s.block(((k - (n - 1) / 2) * 1.12, 0, z), (0.95, 9, 0.95), 0.1, MOLTEN if hot else IRON_D, HOT if hot else BARE, 1, 0.55)


def slagcar(s):
    """A slag pot on a rail bogie."""
    for sy in (-1.6, 1.6):
        s.block((0, sy, 0.16), (14, 0.3, 0.32), 0.04, STEEL, BARE, 1)
    s.block((0, 0, 1.5), (9, 3.4, 0.9), 0.15, RED, PAINT, 1)
    for x in (-3.4, -1.9, 1.9, 3.4):
        for sy in (-1.6, 1.6):
            s.at(x, sy, 0.85, rx=-90)
            s.lathe([(0, -0.2), (0.6, -0.2), (0.6, 0.2), (0, 0.2)], 14, IRON_D, BARE)
    s.at()
    for sx in (-1, 1):
        s.block((sx * 3.3, 0, 3.1), (0.8, 1.6, 3.0), 0.12, RED, PAINT, 1)
    s.lathe([(0, 1.9), (1.2, 1.95), (2.2, 2.9), (2.75, 5), (3.05, 5.1), (3.05, 5.5), (2.6, 5.5), (2.5, 4.9), (0, 4.9)], 20, [IRON, IRON, IRON, IRON_D, IRON_D, IRON_D, IRON_D, MOLTEN],
            [PAINT] * 7 + [HOT])


def booth(s):
    """The control booth: a cabin on legs, a lit window band, front +Y."""
    for sx in (-1, 1):
        for sy in (-1, 1):
            s.block((sx * 5, sy * 2.6, 3), (0.7, 0.7, 6), 0.06, IRON_D, PAINT, 1)
    s.block((0, 0, 6.3), (13, 8, 0.7), 0.1, IRON_D, PAINT, 1)
    s.block((0, 0, 7.5), (11.6, 6.4, 1.8), 0.15, BLUE, PAINT, 1)
    s.block((0, 0, 9.3), (11.3, 6.1, 1.9), 0.05, LIGHT, LAMP, 1)
    for x in (-5.65, -2.85, 0, 2.85, 5.65):
        for sy in (-3.1, 3.1):
            s.block((x, sy, 9.3), (0.35, 0.3, 1.9), 0.04, BLUE, PAINT, 1)
    s.block((0, 0, 10.6), (12.4, 7.2, 0.8), 0.2, IRON, PAINT, 1)
    s.tube([(-6.3, 3.9, 7.6), (6.3, 3.9, 7.6)], 0.14, YELLOW, 6, PAINT)
    for k in range(6):
        s.tube([(-6.3 + k * 2.52, 3.9, 6.4), (-6.3 + k * 2.52, 3.9, 7.6)], 0.12, YELLOW, 6, PAINT)


def pillar(s):
    """What a plate stands on: a brick pier tapering up, scorched by the metal; 7 high, its foot at the origin."""
    s.lathe([(1.5, -1), (1.3, 2), (1.05, 6), (1.35, 6.4), (1.35, 7)], 10, [BRICKS, BRICKS, IRON_D, IRON_D], [BRICK, BRICK, PAINT, PAINT], [0.5, 0.8, 1, 1, 1], flip=False)


def rail(s, a, b, z, posts):
    """A handrail between two points at height z, 1.1 high."""
    for up in (0.55, 1.1):
        s.tube([(a[0], a[1], z + up), (b[0], b[1], z + up)], 0.07, YELLOW, 5, PAINT)
    for k in range(posts + 1):
        t = k / posts
        x, y = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
        s.block((x, y, z + 0.55), (0.12, 0.12, 1.1), 0.02, YELLOW, PAINT, 1)


def converter(s):
    """A steel converter 15 high: a pear of plate on its trunnions, tipped to +Y, metal glowing at its mouth."""
    for sx in (-1, 1):
        s.block((sx * 7.6, 0, 0.6), (4.4, 7, 1.2), 0.2, STONE, BRICK, 1)
        beam(s, (sx * 7.6, -3, 1), (sx * 7.6, -0.6, 8.6), 1.1, 1.0, IRON_D)
        beam(s, (sx * 7.6, 3, 1), (sx * 7.6, 0.6, 8.6), 1.1, 1.0, IRON_D)
        s.block((sx * 7.6, 0, 8.6), (2.2, 3.2, 2.4), 0.3, YELLOW, PAINT, 1)
        s.at(sx * 5.0, 0, 8.6, ry=90 * sx)
        s.lathe([(1.0, -0.4), (1.0, 3.9), (0, 4.0)], 14, STEEL, BARE)
        s.at()
    s.block((9.9, 0, 8.6), (2.4, 4.2, 4.2), 0.3, BLUE, PAINT, 1)
    s.at(0, 0, 8.6, rx=-32)
    s.lathe([(0, -7), (3.0, -6.8), (4.6, -5.4), (5.0, -3.6), (5.0, -1.0), (5.35, -0.9), (5.35, 0.9), (5.0, 1.0), (4.9, 2.4), (3.1, 6.2), (3.35, 6.3), (3.35, 6.9), (2.5, 6.9), (2.3, 5.6), (0, 5.4)], 26,
            [IRON_D, IRON_D, IRON, IRON, IRON, YELLOW, YELLOW, YELLOW, IRON, RUST, IRON_D, IRON_D, MOLTEN, MOLTEN], [PAINT] * 12 + [HOT, HOT])
    s.at()
    # the hood over it and its flue
    s.lathe([(4.6, 17.2), (4.9, 17.2), (2.0, 21.5), (2.0, 34), (1.7, 34)], 18, [IRON_D, RUST, RUST, IRON_D], PAINT)


def press(s):
    """A forging press 13 high: four columns, a ram over a glowing block on the anvil."""
    s.block((0, 0, 0.9), (11, 8, 1.8), 0.25, IRON_D, PAINT, 1)
    s.block((0, 0, 2.3), (5.4, 4.2, 1.2), 0.15, STEEL, BARE, 1)
    s.block((0, 0, 3.7), (3.2, 2.6, 1.6), 0.25, MOLTEN, HOT, 1, 0.8)
    for sx in (-1, 1):
        for sy in (-1, 1):
            s.at(sx * 4.2, sy * 2.7, 1.8)
            s.lathe([(0.62, 0), (0.62, 9.4), (1.0, 9.4), (1.0, 11.6), (0, 11.7)], 12, [STEEL, YELLOW, YELLOW, YELLOW], [BARE, PAINT, PAINT, PAINT])
            s.at()
    s.block((0, 0, 7.6), (10.6, 7.4, 1.7), 0.25, YELLOW, PAINT, 1)
    s.block((0, 0, 5.9), (4.4, 3.4, 1.8), 0.15, STEEL, BARE, 1)
    s.block((0, 0, 11.8), (11.4, 8.2, 2.2), 0.3, BLUE, PAINT, 1)
    s.lathe([(1.5, 8.4), (1.5, 10.8)], 16, STEEL, BARE)
    s.lathe([(2.2, 12.8), (2.2, 15.2), (0, 15.4)], 18, IRON, PAINT)
    for sx in (-1, 1):
        s.tube([(sx * 1.6, 0, 14.4), (sx * 4.6, 0, 14.4), (sx * 6.6, 0, 13), (sx * 6.6, 0, 0)], 0.32, RUST, 8, PAINT)


def mill(s):
    """A rolling line 30 long along X: a slab glowing on the rollers, two mill stands over it."""
    for sy in (-1, 1):
        s.block((0, sy * 2.2, 0.9), (30, 0.6, 1.5), 0.08, IRON_D, PAINT, 1)
        s.block((0, sy * 2.55, 1.75), (30, 0.12, 0.3), 0.03, YELLOW, PAINT, 1)
    for k in range(20):
        s.tube([(-14.2 + k * 1.5, -2, 1.3), (-14.2 + k * 1.5, 2, 1.3)], 0.42, STEEL, 9, BARE)
    s.block((-3.4, 0, 1.98), (15, 2.6, 0.5), 0.1, MOLTEN, HOT, 1, 0.8)
    s.block((9.2, 0, 1.86), (9, 2.6, 0.24), 0.06, MOLTEN, HOT, 1, 0.65)
    for x in (-6.5, 4.6):
        for sy in (-1, 1):
            s.block((x, sy * 3.1, 3.7), (3.4, 1.5, 7.4), 0.25, BLUE, PAINT, 1)
            s.block((x, sy * 3.1, 7.6), (2.4, 1.2, 0.6), 0.1, YELLOW, PAINT, 1)
        s.block((x, 0, 6.8), (2.8, 5.2, 1.4), 0.2, BLUE, PAINT, 1)
        s.tube([(x, -2.4, 3.2), (x, 2.4, 3.2)], 0.85, STEEL, 14, BARE)
        s.tube([(x, -2.4, 5.0), (x, 2.4, 5.0)], 0.95, IRON, 14, BARE)
        s.block((x, -5.6, 1.8), (3, 3.4, 3.6), 0.3, RED, PAINT, 1)
        s.tube([(x, -4.2, 3.2), (x, -3, 3.2)], 0.4, STEEL, 8, BARE)


def gallery(s):
    """A walkway 26 long at 6 up on columns, a stair at one end, pipes and pumps under it; front +Y."""
    for x in (-12, -4, 4, 12):
        for y in (-1.8, 1.8):
            s.block((x, y, 3), (0.5, 0.5, 6), 0.05, IRON_D, PAINT, 1)
        beam(s, (x, -1.8, 3.6), (x, 1.8, 5.8), 0.25, 0.25, IRON_D)
    s.block((0, 0, 6.15), (26, 4.6, 0.4), 0.05, IRON, PAINT, 1)
    s.block((0, 2.36, 6.15), (26, 0.12, 0.5), 0.03, YELLOW, PAINT, 1)
    rail(s, (-13, 2.2), (13, 2.2), 6.35, 10)
    rail(s, (-13, -2.2), (13, -2.2), 6.35, 10)
    rail(s, (-13, -2.2), (-13, 2.2), 6.35, 2)
    for k in range(12):
        t = (k + 0.5) / 12
        s.block((13 + 6 * t, 0, 6.2 * (1 - t)), (0.6, 2.2, 0.12), 0.02, IRON, PAINT, 1)
    for sy in (-1, 1):
        beam(s, (13, sy * 1.15, 6.2), (19, sy * 1.15, 0), 0.14, 0.35, YELLOW)
        beam(s, (13, sy * 1.15, 7.4), (19, sy * 1.15, 1.2), 0.1, 0.1, YELLOW)
    for y, z, w, col in ((-1.0, 4.7, 0.5, RUST), (0.2, 4.8, 0.36, BLUE), (1.1, 4.7, 0.42, "#2F5A3C")):
        s.tube([(-13, y, z), (13, y, z)], w, col, 10, PAINT)
    for x in (-8, 0, 8):
        s.block((x, 0, 0.3), (4.2, 3.0, 0.6), 0.08, STONE, BRICK, 1)
        s.at(x - 1.5, 0, 1.6, ry=90)
        s.lathe([(0, 0), (1.0, 0), (1.0, 2.2), (0.5, 2.3), (0.5, 3.0), (0, 3.0)], 14, ["#2F5A3C", "#2F5A3C", "#2F5A3C", STEEL, STEEL], PAINT)
        s.at()
        s.tube([(x + 0.6, 0, 2.2), (x + 0.6, 0.2, 4.6)], 0.26, "#2F5A3C", 8, PAINT)


def tanks(s):
    """Three gas tanks 17 high with a stair of hoops, a pipe over them."""
    for x, y, r, h, col in ((-6.4, 0, 3.4, 17, BLUE), (1.4, -0.8, 3.4, 15, IRON), (8.2, 0.4, 2.7, 12.5, RUST)):
        s.at(x, y, 0)
        s.lathe([(r + 0.4, 0), (r + 0.4, 0.8), (r, 0.9), (r, h * 0.45), (r + 0.12, h * 0.45), (r + 0.12, h * 0.45 + 0.4), (r, h * 0.45 + 0.4), (r, h - 1.6), (r * 0.8, h - 0.5), (r * 0.3, h), (0, h)], 22,
                [STONE, STONE, col, YELLOW, YELLOW, YELLOW, col, col, col, col], PAINT)
        s.at()
        for sx in (-0.35, 0.35):
            s.tube([(x + sx, y + r + 0.35, 0.6), (x + sx, y + r + 0.35, h - 0.6)], 0.06, YELLOW, 5, PAINT)
        for k in range(int(h / 0.9) - 1):
            s.block((x, y + r + 0.35, 1.2 + k * 0.9), (0.7, 0.08, 0.08), 0.01, YELLOW, PAINT, 1)
    s.tube([(-6.4, 0, 16.6), (-6.4, 0, 18.6), (1.4, 0, 18.6), (8.2, 0.4, 18.6), (8.2, 0.4, 12)], 0.5, STEEL, 9, BARE)


def moulds(s):
    """Ingot moulds on a rail bogie 16 long along X, just filled."""
    for sy in (-1.6, 1.6):
        s.block((0, sy, 0.16), (20, 0.3, 0.32), 0.04, STEEL, BARE, 1)
    s.block((0, 0, 1.2), (16, 3.8, 0.7), 0.1, IRON_D, PAINT, 1)
    for x in (-6.4, -2.2, 2.2, 6.4):
        for sy in (-1.6, 1.6):
            s.at(x, sy, 0.65, rx=-90)
            s.lathe([(0, -0.2), (0.5, -0.2), (0.5, 0.2), (0, 0.2)], 12, IRON_D, BARE)
    s.at()
    for k in range(6):
        x = -6.5 + k * 2.6
        q = lambda w, z: [(x + sx * w, sy * w, z) for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
        s.grid([q(1.1, 1.5), q(0.95, 4.6), q(0.7, 4.6), q(0.66, 4.3)], [RUST, IRON_D, IRON_D], PAINT)
        s.grid([q(0.7, 4.2), q(0.68, 4.35)], MOLTEN, HOT, 0.9, cap1=True)


def clutter(s):
    """What stands along a shop's lane: cabinets, barrels, gas bottles in a rack, a tool chest, a stack of plate."""
    for k, x in enumerate((-7.2, -5.4, -3.6)):
        s.block((x, 0, 1.7), (1.7, 1.3, 3.2), 0.06, "#5E6E66", PAINT, 1)
        s.block((x + 0.3, 0.68, 2.6), (0.5, 0.06, 0.4), 0.02, (LIGHT, RED, LIGHT)[k], LAMP, 1)
        s.block((x - 0.5, 0.7, 1.7), (0.1, 0.1, 0.6), 0.02, IRON_D, PAINT, 1)
    for x, y, col in ((-0.9, 0, BLUE), (0.5, 0.3, RED), (-0.2, -1.2, BLUE), (1.6, -0.9, YELLOW)):
        s.at(x, y, 0)
        s.lathe([(0.6, 0), (0.6, 0.6), (0.65, 0.62), (0.65, 0.7), (0.6, 0.72), (0.6, 1.3), (0.65, 1.32), (0.65, 1.4), (0.6, 1.42), (0.6, 1.85), (0.52, 1.85), (0.5, 1.75), (0, 1.75)], 14, col, PAINT)
        s.at()
    s.block((3.9, 0, 0.12), (2.2, 1.1, 0.24), 0.03, IRON_D, PAINT, 1)
    for k in range(4):
        s.at(3.15 + k * 0.5, 0, 0.24)
        s.lathe([(0.21, 0), (0.21, 1.6), (0.1, 1.85), (0.1, 2.1), (0, 2.12)], 9, ["#2F5A3C", "#2F5A3C", STEEL, STEEL], PAINT)
        s.at()
    rail(s, (2.9, 0.45), (4.9, 0.45), 0.2, 2)
    for k in range(6):
        s.block((7.6 + (k % 3) * 0.12, 0, 0.35 + k * 0.24), (3.6, 2.4, 0.2), 0.02, STEEL if k % 2 else RUST, BARE, 1)


def forklift(s):
    """A works forklift, forks to +Y, a crate on them."""
    s.block((0, -0.3, 1.0), (2.0, 3.0, 1.1), 0.2, YELLOW, PAINT, 1)
    s.block((0, -1.6, 1.3), (2.0, 0.8, 1.5), 0.25, IRON_D, PAINT, 1)
    s.block((0, -0.4, 1.8), (0.9, 0.9, 0.4), 0.1, IRON_D, PAINT, 1)
    for sx in (-1, 1):
        beam(s, (sx * 0.85, -1.2, 1.7), (sx * 0.85, -0.9, 3.4), 0.12, 0.12, IRON_D)
        beam(s, (sx * 0.85, 0.9, 1.4), (sx * 0.85, 0.5, 3.4), 0.12, 0.12, IRON_D)
        s.block((sx * 0.55, 1.4, 1.9), (0.18, 0.2, 3.6), 0.02, IRON_D, PAINT, 1)
        s.block((sx * 0.5, 2.4, 0.35), (0.22, 1.9, 0.1), 0.02, STEEL, BARE, 1)
        for y in (-1.2, 0.8):
            s.at(sx * 0.95, y, 0.55, ry=90)
            s.lathe([(0, -0.2), (0.45, -0.2), (0.55, -0.12), (0.55, 0.12), (0.45, 0.2), (0, 0.2)], 14, IRON_D, PAINT)
            s.at()
    s.block((0, -0.2, 3.45), (2.0, 2.0, 0.14), 0.04, IRON_D, PAINT, 1)
    s.block((0, 2.5, 1.15), (1.9, 1.7, 1.4), 0.06, "#8A6A42", PAINT, 1)


PARTS = [("SpleefFoundryPlate", cell), ("SpleefFoundryApron", apron), ("SpleefFoundryFurnace", furnace), ("SpleefFoundryLadle", ladle), ("SpleefFoundryCrane", bridge), ("SpleefFoundryTrolley", trolley), ("SpleefFoundryColumn", column),
         ("SpleefFoundryTruss", truss), ("SpleefFoundryLamp", floodlight), ("SpleefFoundryCoils", coils), ("SpleefFoundryBillets", billets), ("SpleefFoundrySlagCar", slagcar),
         ("SpleefFoundryBooth", booth), ("SpleefFoundryPier", pillar), ("SpleefFoundryConverter", converter), ("SpleefFoundryPress", press), ("SpleefFoundryMill", mill),
         ("SpleefFoundryGallery", gallery), ("SpleefFoundryTanks", tanks), ("SpleefFoundryMoulds", moulds), ("SpleefFoundryClutter", clutter), ("SpleefFoundryForklift", forklift)]

if __name__ == "__main__":
    make(PARTS + [("SpleefFoundryRim%d" % n, rim(n)) for n in SIDES], "SpleefFoundryModels_report.json")
