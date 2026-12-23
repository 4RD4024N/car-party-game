# -*- coding: utf-8 -*-
# SpleefFoundryModels.py - the Foundry of ÇÖKEN ZEMİN (SpleefMode.Map.Foundry): steel plates over a pit of molten metal in a melting shop, at real size.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefFoundryModels.py
# Shader CarParty/Spleef Foundry, second UV x: 0 painted steel, 0.2 bare steel, 0.4 brick and concrete, 0.6 molten metal, 0.8 lamps and lit glass, 1 floor plate; y: light reaching it.
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from soft_kit import Soft, make, ease, TAU  # noqa: E402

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
    """A cast plate 6.42 square, 1 thick, its edge rolled over; tread, frame and bolts are the shader's."""
    rows = []
    for h, r, z in ((3.1, 0.3, -0.5), (3.21, 0.34, -0.38), (3.21, 0.34, 0.4), (3.17, 0.34, 0.475), (3.08, 0.34, 0.5)):
        row = []
        for q in range(4):
            cx, cy = ((1, 1), (-1, 1), (-1, -1), (1, -1))[q]
            for i in range(4):
                a = TAU * (q + i / 3) / 4
                row.append((cx * (h - r) + math.cos(a) * r, cy * (h - r) + math.sin(a) * r, z))
        rows.append(row)
    s.grid(rows, IRON, PLATE, [0.3, 0.6, 1, 1, 1], cap0=True, cap1=True)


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
    # and where it runs over the pit's edge
    rows = []
    for k in range(9):
        t = k / 8
        y, z, w = 40.4 + 2.6 * math.sin(t * 1.4), 1.4 - 9.6 * t * t, 2.3 - 0.9 * t
        rows.append([(math.cos(TAU * i / 12) * w, y + math.sin(TAU * i / 12) * (0.35 + 0.35 * t), z) for i in range(12)])
    s.grid(rows, MOLTEN, HOT, 1.0, flip=True)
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


PARTS = [("SpleefFoundryCell", cell), ("SpleefFoundryFurnace", furnace), ("SpleefFoundryLadle", ladle), ("SpleefFoundryCrane", bridge), ("SpleefFoundryTrolley", trolley), ("SpleefFoundryColumn", column),
         ("SpleefFoundryTruss", truss), ("SpleefFoundryLamp", floodlight), ("SpleefFoundryCoils", coils), ("SpleefFoundryBillets", billets), ("SpleefFoundrySlagCar", slagcar),
         ("SpleefFoundryBooth", booth), ("SpleefFoundryPier", pillar)]

if __name__ == "__main__":
    make(PARTS, "SpleefFoundryModels_report.json")
