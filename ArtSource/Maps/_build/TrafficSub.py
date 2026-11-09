# -*- coding: utf-8 -*-
# TrafficSub.py - TRAFIKTE SAKLAMBAC: Banliyo (code arena parts, FBX). An American suburb on a sunny weekend: three kinds of
# house, picket fences, a brick school with a yellow bus, a playground, a gazebo, a water tower over it all.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/TrafficSub.py
# Out: Assets/_Game/Art/Resources/Party/TrafficSub*.fbx, ArtSource/Maps/TrafficSub.blend, ArtSource/Maps/_build/traffic_sub_report.json
# dims (X, Y, Z) = the Unity box's (x, z, y). Every model's front is Blender +Y (the box's +Z), its right Blender +X. Nothing
# has a floor face: they all stand on the ground. A house's garage door is where TrafficSubLayout.Garage says.
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "Party", "_build")))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, beam = F.b2, F.cyl, F.beam

IVORY = "#F4ECD8"; CREAM = "#F0E6D0"; LINEN = "#EBDDBE"; TAN = "#D9C79E"; WHITE = "#F0ECE0"; SKY = "#8CBFE6"; MINT = "#B5DFB5"
TERRA = "#C46A45"; NAVY = "#2F4468"; OCHRE = "#A38D3E"; SAGE = "#5F7A6B"
ROOF_GREY = "#3A3836"; ROOF_DARK = "#2C2E33"; ROOF_RED = "#7A2024"; ROOF_BROWN = "#4A4034"
GLASS = "#3B4F60"; DOOR_RED = "#A6402F"; DOOR_BLUE = "#264CB2"; DOOR_DARK = "#2A3A47"; GARAGE = "#EAE6DC"; GARAGE2 = "#D0CFC8"
BRICK = "#B5553C"; BRICK_D = "#8F4230"; STONE = "#9E9E98"; STONE_L = "#D8D1BE"; CONCRETE = "#B8B5AD"; CONCRETE_D = "#8C8C8C"
WOOD = "#6E4A2A"; WOOD_D = "#4B3524"; WOOD_L = "#8A6A2E"; METAL = "#5C6068"; METAL_L = "#9AA0A8"; DARK = "#1F1F24"; RUBBER = "#1A1A1C"
YELLOW = "#F5CC1A"; AMBER = "#E0B030"; RED = "#CC1F1A"; BLUE = "#24579A"; GREEN = "#337342"; ORANGE = "#D9731A"
LEAF_A = "#4F8F45"; LEAF_B = "#5C9E4D"; LEAF_C = "#3A7A3A"; LEAF_D = "#6FAE59"; BARK = "#6A4A28"
HILL_A = "#4C7A38"; HILL_B = "#3F7A3A"; HILL_C = "#579940"; HILL_D = "#4A7838"; CLOUD = "#EDEDEB"; WATER_T = "#8FB4D9"


def extrude_x(mb, poly, x0, x1, col, caps=True, cap_col=None):
    """A prism along X from a (y, z) polygon."""
    n = len(poly)
    cy = sum(p[0] for p in poly) / n
    cz = sum(p[1] for p in poly) / n
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        mb.face([(x0, a[0], a[1]), (x1, a[0], a[1]), (x1, b[0], b[1]), (x0, b[0], b[1])], col, away=((x0 + x1) / 2, cy, cz))
    if caps:
        mb.face([(x1, p[0], p[1]) for p in poly], cap_col or col, hint=(1, 0, 0))
        mb.face([(x0, p[0], p[1]) for p in poly], cap_col or col, hint=(-1, 0, 0))


def extrude_y(mb, poly, y0, y1, col, caps=True, cap_col=None, cap_back=True):
    """A prism along Y from an (x, z) polygon."""
    n = len(poly)
    cx = sum(p[0] for p in poly) / n
    cz = sum(p[1] for p in poly) / n
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        mb.face([(a[0], y0, a[1]), (a[0], y1, a[1]), (b[0], y1, b[1]), (b[0], y0, b[1])], col, away=(cx, (y0 + y1) / 2, cz))
    if caps:
        mb.face([(p[0], y1, p[1]) for p in poly], cap_col or col, hint=(0, 1, 0))
        if cap_back:
            mb.face([(p[0], y0, p[1]) for p in poly], cap_col or col, hint=(0, -1, 0))


def gable_x(mb, x0, x1, y0, y1, z0, zr, roof, wall, ov=0.4, th=0.14):
    """A gable roof whose ridge runs along X over the box x0..x1, y0..y1 from z0 to zr, with gable walls under it."""
    yc = (y0 + y1) / 2
    slope = (zr - z0) / ((y1 - y0) / 2)
    ez = z0 - ov * slope
    # The slab: outer eave low, the top, the other eave, then the underside back up (a closed section).
    poly = [(y0 - ov, ez), (y0 - ov, ez + th), (yc, zr + th), (y1 + ov, ez + th), (y1 + ov, ez), (yc, zr)]
    extrude_x(mb, poly, x0 - ov, x1 + ov, roof)
    for x, s in ((x1, 1), (x0, -1)):
        mb.face([(x, y0, z0), (x, y1, z0), (x, yc, zr)], wall, hint=(s, 0, 0))


def gable_y(mb, x0, x1, y0, y1, z0, zr, roof, wall, ov=0.3, th=0.12, front_only=False, ov_y=None):
    """The same with its ridge along Y (a porch or a wing facing the street)."""
    ovy = ov if ov_y is None else ov_y
    xc = (x0 + x1) / 2
    slope = (zr - z0) / ((x1 - x0) / 2)
    ez = z0 - ov * slope
    poly = [(x0 - ov, ez), (x0 - ov, ez + th), (xc, zr + th), (x1 + ov, ez + th), (x1 + ov, ez), (xc, zr)]
    extrude_y(mb, poly, y0, y1 + ovy, roof, cap_back=not front_only)
    mb.face([(x0, y1, z0), (x1, y1, z0), (xc, y1, zr)], wall, hint=(0, 1, 0))
    if not front_only:
        mb.face([(x0, y0 + 0.001, z0), (x1, y0 + 0.001, z0), (xc, y0 + 0.001, zr)], wall, hint=(0, -1, 0))


def hip(mb, x0, x1, y0, y1, z0, zr, roof, fascia, ov=0.4, th=0.14):
    """A hip roof over the box, ridge along X, with a fascia plate under its eaves."""
    X0, X1, Y0, Y1 = x0 - ov, x1 + ov, y0 - ov, y1 + ov
    b2(mb, X0, X1, Y0, Y1, z0 - th, z0, fascia, skip=("+z",))
    run = (Y1 - Y0) / 2
    yc = (Y0 + Y1) / 2
    r0, r1 = X0 + run, X1 - run
    mb.face([(X0, Y1, z0), (X1, Y1, z0), (r1, yc, zr), (r0, yc, zr)], roof, hint=(0, 1, 1))
    mb.face([(X1, Y0, z0), (X0, Y0, z0), (r0, yc, zr), (r1, yc, zr)], roof, hint=(0, -1, 1))
    mb.face([(X1, Y1, z0), (X1, Y0, z0), (r1, yc, zr)], roof, hint=(1, 0, 1))
    mb.face([(X0, Y0, z0), (X0, Y1, z0), (r0, yc, zr)], roof, hint=(-1, 0, 1))


def win_y(mb, y, s, xc, z0, z1, w, frame=WHITE, shutter=None, mull=True, glass=GLASS):
    """A window on a wall facing +Y (s=1) or -Y (s=-1), the wall's face at y: frame, glass proud of it, sill, shutters."""
    sk = ("-y",) if s > 0 else ("+y",)

    def ly(a, b):
        return (y + s * a, y + s * b) if s > 0 else (y + s * b, y + s * a)

    fr = 0.09
    y0, y1 = ly(0.0, 0.04)
    b2(mb, xc - w / 2 - fr, xc + w / 2 + fr, y0, y1, z0 - fr, z1 + fr, frame, skip=sk)
    y0, y1 = ly(0.0, 0.065)
    b2(mb, xc - w / 2, xc + w / 2, y0, y1, z0, z1, glass, skip=sk)
    y0, y1 = ly(0.0, 0.13)
    b2(mb, xc - w / 2 - fr - 0.05, xc + w / 2 + fr + 0.05, y0, y1, z0 - fr - 0.07, z0 - fr, frame, skip=sk)
    if mull:
        y0, y1 = ly(0.0, 0.085)
        b2(mb, xc - 0.03, xc + 0.03, y0, y1, z0 + 0.012, z1 - 0.012, frame, skip=sk)
        b2(mb, xc - w / 2 + 0.012, xc - 0.03, y0, y1, (z0 + z1) / 2 - 0.03, (z0 + z1) / 2 + 0.03, frame, skip=sk)
        b2(mb, xc + 0.03, xc + w / 2 - 0.012, y0, y1, (z0 + z1) / 2 - 0.03, (z0 + z1) / 2 + 0.03, frame, skip=sk)
    if shutter:
        y0, y1 = ly(0.0, 0.055)
        sw = w * 0.32
        b2(mb, xc - w / 2 - fr - sw - 0.03, xc - w / 2 - fr - 0.03, y0, y1, z0 - fr, z1 + fr, shutter, skip=sk)
        b2(mb, xc + w / 2 + fr + 0.03, xc + w / 2 + fr + sw + 0.03, y0, y1, z0 - fr, z1 + fr, shutter, skip=sk)


def win_x(mb, x, s, yc, z0, z1, w, frame=WHITE, glass=GLASS):
    """A window on a wall facing +X (s=1) or -X (s=-1)."""
    sk = ("-x",) if s > 0 else ("+x",)

    def lx(a, b):
        return (x + s * a, x + s * b) if s > 0 else (x + s * b, x + s * a)

    fr = 0.09
    x0, x1 = lx(0.0, 0.04)
    b2(mb, x0, x1, yc - w / 2 - fr, yc + w / 2 + fr, z0 - fr, z1 + fr, frame, skip=sk)
    x0, x1 = lx(0.0, 0.065)
    b2(mb, x0, x1, yc - w / 2, yc + w / 2, z0, z1, glass, skip=sk)
    x0, x1 = lx(0.0, 0.13)
    b2(mb, x0, x1, yc - w / 2 - fr - 0.05, yc + w / 2 + fr + 0.05, z0 - fr - 0.07, z0 - fr, frame, skip=sk)


def door_y(mb, y, xc, w, h, col, frame=WHITE):
    """A front door on a wall facing +Y: frame, panel, little panes, handle."""
    b2(mb, xc - w / 2 - 0.12, xc + w / 2 + 0.12, y, y + 0.05, 0.0, h + 0.12, frame, skip=("-y", "-z"))
    b2(mb, xc - w / 2, xc + w / 2, y, y + 0.08, 0.0, h, col, skip=("-y", "-z"))
    b2(mb, xc - w * 0.3, xc + w * 0.3, y, y + 0.1, h * 0.68, h * 0.9, GLASS, skip=("-y",))
    b2(mb, xc + w * 0.32, xc + w * 0.4, y, y + 0.13, h * 0.44, h * 0.5, METAL_L, skip=("-y",))


def garage_y(mb, y, xc, w, h, col=GARAGE, ribs=4):
    """A garage door on a wall facing +Y: a frame, ribbed panels, a row of little windows."""
    b2(mb, xc - w / 2 - 0.14, xc + w / 2 + 0.14, y, y + 0.05, 0.0, h + 0.14, WHITE, skip=("-y", "-z"))
    b2(mb, xc - w / 2, xc + w / 2, y, y + 0.08, 0.0, h, col, skip=("-y", "-z"))
    for k in range(1, ribs):
        z = h * k / ribs
        b2(mb, xc - w / 2 + 0.012, xc + w / 2 - 0.012, y, y + 0.1, z - 0.03, z + 0.03, GARAGE2, skip=("-y",))
    n = 4
    z1 = h * (ribs - 0.25) / ribs
    z0 = h * (ribs - 0.75) / ribs
    for k in range(n):
        c = xc - w / 2 + w * (k + 0.5) / n
        b2(mb, c - w / n * 0.33, c + w / n * 0.33, y, y + 0.1, z0, z1, GLASS, skip=("-y",))


def foundation(mb, x0, x1, y0, y1, h=0.35, col=STONE, t=0.06):
    """A stone base proud of the walls: its top a thin ledge. Sides and top only."""
    b2(mb, x0 - t, x1 + t, y0 - t, y1 + t, 0.0, h, col, skip=("-z",))


def walls(mb, x0, x1, y0, y1, z0, z1, col):
    b2(mb, x0, x1, y0, y1, z0, z1, col, skip=("-z", "+z"))


def chimney(mb, x, y, z0, z1, w=0.9):
    b2(mb, x - w / 2, x + w / 2, y - w / 2, y + w / 2, z0, z1 - 0.2, BRICK, skip=("-z", "+z"))
    b2(mb, x - w / 2 - 0.06, x + w / 2 + 0.06, y - w / 2 - 0.06, y + w / 2 + 0.06, z1 - 0.2, z1, BRICK_D, skip=("-z",))


def gutter(mb, x0, x1, y, z, s):
    a, b = (y, y + 0.1) if s > 0 else (y - 0.1, y)
    b2(mb, x0, x1, a, b, z - 0.1, z, WHITE)


def house_a(mb):
    """A long low ranch house, sky-blue boards under a grey hip roof: a two-car garage at its right, a planter under the big
    window, a brick chimney at the back."""
    X, Y = 7.2, 5.0
    foundation(mb, -X, X, -Y, Y)
    walls(mb, -X, X, -Y, Y, 0.35, 3.2, SKY)
    # Boards: three thin bands round the long front.
    for z in (1.1, 1.85, 2.6):
        b2(mb, -X, -2.0, Y, Y + 0.02, z - 0.02, z + 0.02, WHITE, skip=("-y",))
    hip(mb, -X, X, -Y, Y, 3.2, 5.8, ROOF_GREY, WHITE)
    chimney(mb, -3.0, -2.0, 4.0, 6.0)
    garage_y(mb, Y, 4.3, 5.0, 2.45)
    door_y(mb, Y, -1.0, 1.0, 2.2, DOOR_RED)
    # The stoop and its little roof on two posts.
    b2(mb, -2.0, 0.0, Y, Y + 0.4, 0.0, 0.18, CONCRETE, skip=("-z", "-y"))
    win_y(mb, Y, 1, -4.7, 1.0, 2.5, 2.8, shutter=None)
    b2(mb, -6.3, -3.1, Y, Y + 0.32, 0.0, 0.5, BRICK_D, top=LEAF_A, skip=("-z", "-y"))
    for y in (-3.0, 0.3, 3.0):
        win_x(mb, -X, -1, y, 1.2, 2.5, 1.5)
    win_x(mb, X, 1, -2.6, 1.2, 2.5, 1.5)
    for x in (-5.2, -0.5, 4.2):
        win_y(mb, -Y, -1, x, 1.2, 2.5, 1.7, mull=True)


def house_b(mb):
    """A white two-storey colonial with navy shutters, a dark gable roof, a columned porch over the door and a one-car garage
    at its left."""
    X, Y = 6.1, 4.6
    foundation(mb, -X, X, -Y, Y)
    walls(mb, -X, X, -Y, Y, 0.35, 6.0, IVORY)
    # A trim band between the floors.
    b2(mb, -X - 0.04, X + 0.04, -Y - 0.04, Y + 0.04, 3.05, 3.2, WHITE, skip=("-z", "+z"))
    gable_x(mb, -X, X, -Y, Y, 6.0, 8.5, ROOF_DARK, IVORY)
    chimney(mb, 3.9, 0.0, 7.2, 9.1)
    garage_y(mb, Y, -3.6, 3.4, 2.4)
    door_y(mb, Y, 2.1, 1.05, 2.3, DOOR_BLUE)
    # The porch: a low floor, two columns, a little gable.
    b2(mb, 0.7, 3.5, Y, Y + 0.8, 0.0, 0.2, CONCRETE, skip=("-z", "-y"))
    for x in (0.95, 3.25):
        cyl(mb, x, Y + 0.62, 0.2, 2.75, 0.13, 0.11, 8, WHITE, bottom=False, top=None)
    gable_y(mb, 0.72, 3.48, Y, Y + 0.7, 2.75, 3.75, ROOF_DARK, WHITE, ov=0.08, th=0.09, front_only=True, ov_y=0.1)
    win_y(mb, Y, 1, 5.0, 1.2, 2.5, 1.2, shutter=NAVY)
    for x in (-3.9, 0.2, 4.4):
        win_y(mb, Y, 1, x, 4.0, 5.3, 1.3, shutter=NAVY)
    for x in (-3.5, 0.0, 3.5):
        win_y(mb, -Y, -1, x, 1.2, 2.5, 1.3)
        win_y(mb, -Y, -1, x, 4.0, 5.3, 1.3)
    for y in (-2.0, 2.0):
        win_x(mb, X, 1, y, 1.2, 2.5, 1.2)
        win_x(mb, X, 1, y, 4.0, 5.3, 1.2)
        win_x(mb, -X, -1, y, 4.0, 5.3, 1.2)
    # A low wooden deck at the back.
    b2(mb, -3.0, 3.0, -5.4, -Y, 0.0, 0.25, WOOD, skip=("-z", "+y"))


def house_c(mb):
    """A terracotta craftsman with a porch on square posts under its main gable, a lower garage wing at its right facing the
    street with its own gable."""
    X0, X1, Y = -7.6, 2.6, 5.0
    foundation(mb, X0, X1, -Y, Y)
    walls(mb, X0, X1, -Y, Y, 0.35, 4.2, TERRA)
    gable_x(mb, X0, X1, -Y, Y, 4.2, 7.1, ROOF_BROWN, LINEN)
    # The wing, set a little forward.
    W0, W1, Y0, Y1 = 2.6, 7.6, -3.6, 5.2
    foundation(mb, W0 + 0.08, W1, Y0, Y1, h=0.31, col=STONE)
    walls(mb, W0 + 0.08, W1, Y0, Y1, 0.35, 3.1, LINEN)
    gable_y(mb, W0 + 0.08, W1, Y0, Y1, 3.1, 5.1, ROOF_BROWN, TERRA, ov=0.4, ov_y=0.2, front_only=False)
    garage_y(mb, Y1, 4.6 + 0.5, 3.9, 2.4)
    door_y(mb, Y, -2.4, 1.05, 2.25, GREEN)
    # The porch floor and its posts (the roof's own eave over it).
    b2(mb, -6.8, 1.6, Y, 5.6, 0.0, 0.25, WOOD, skip=("-z", "-y"))
    for x in (-6.5, -3.6, -1.2, 1.3):
        b2(mb, x - 0.14, x + 0.14, 5.22, 5.5, 0.25, 3.05, WHITE, skip=("+z",))
    b2(mb, -6.8, 1.6, 5.0, 5.56, 3.05, 3.3, WOOD_D, skip=("-y",))
    win_y(mb, Y, 1, -5.1, 1.1, 2.6, 2.0, frame=LINEN)
    win_y(mb, Y, 1, 0.3, 1.1, 2.6, 1.6, frame=LINEN)
    for x in (-5.2, -2.4, 0.4):
        win_y(mb, -Y, -1, x, 1.2, 2.6, 1.4, frame=LINEN)
    win_x(mb, X0, -1, 2.0, 1.2, 2.6, 1.4, frame=LINEN)
    win_x(mb, X0, -1, -2.0, 1.2, 2.6, 1.4, frame=LINEN)
    win_x(mb, X0, -1, 0.0, 4.6, 5.6, 0.9, frame=LINEN)
    win_x(mb, W1, 1, 0.8, 1.2, 2.3, 1.2, frame=WHITE)
    chimney(mb, -6.0, -2.4, 5.0, 7.3, w=0.95)


def picket(mb, x0, x1, y0, y1, z0, z1, col=WHITE):
    """One pointed board: a pentagon through its thickness. x0..x1 thin across X or Y, whichever is smaller."""
    if x1 - x0 <= y1 - y0:
        w = (y0 + y1) / 2
        poly = [(y0, z0), (y1, z0), (y1, z1 - 0.1), (w, z1), (y0, z1 - 0.1)]
        extrude_x(mb, poly[:], x0, x1, col, caps=False)
        mb.face([(x1, p[0], p[1]) for p in poly], col, hint=(1, 0, 0))
        mb.face([(x0, p[0], p[1]) for p in poly], col, hint=(-1, 0, 0))
    else:
        w = (x0 + x1) / 2
        poly = [(x0, z0), (x1, z0), (x1, z1 - 0.1), (w, z1), (x0, z1 - 0.1)]
        extrude_y(mb, poly, y0, y1, col)


def fence_run(mb, length):
    """A straight piece of picket fence along Y, centred, no end caps on its rails: the next piece runs on from here."""
    H, T = 1.15, 0.08
    y0, y1 = -length / 2, length / 2
    for z in (0.28, 0.82):
        b2(mb, -T, -0.01, y0, y1, z, z + 0.08, CREAM, skip=("+y", "-y"))
    step = 0.36
    n = int(length / step)
    gap = length / n
    for k in range(n):
        c = y0 + (k + 0.5) * gap
        picket(mb, -0.01, T, c - 0.06, c + 0.06, 0.0, H)


def fence_short(mb):
    fence_run(mb, 6.0)


def fence_long(mb):
    fence_run(mb, 12.0)


def yard(mb):
    """A back garden's picket fence in one piece: both sides and the back, open at the front (at the house)."""
    W, D, H = 17.0, 8.0, 1.15
    x1, y0, y1 = W / 2, -D / 2, D / 2
    T = 0.14
    for z in (0.28, 0.82):
        b2(mb, -x1, x1, y0 + 0.02, y0 + 0.08, z, z + 0.08, CREAM, skip=("+x", "-x"))
        for s in (1, -1):
            a, b = (x1 - 0.08, x1 - 0.02) if s > 0 else (-x1 + 0.02, -x1 + 0.08)
            b2(mb, a, b, y0 + 0.08, y1, z, z + 0.08, CREAM, skip=("+y", "-y"))
    n = 46
    for k in range(n):
        c = -x1 + (k + 0.5) * W / n
        picket(mb, c - 0.06, c + 0.06, y0, y0 + 0.02, 0.0, H)
    m = 21
    for k in range(m):
        c = y0 + 0.14 + (k + 0.5) * (D - 0.14) / m
        for s in (1, -1):
            a, b = (x1 - 0.02, x1) if s > 0 else (-x1, -x1 + 0.02)
            picket(mb, a, b, c - 0.06, c + 0.06, 0.0, H)


def mailbox(mb):
    """A wooden post, a round-topped steel box on it, its red flag up."""
    b2(mb, -0.05, 0.05, -0.05, 0.05, 0.0, 0.95, WOOD, skip=("-z", "+z"))
    # The box: an arch section along Y.
    arch = [(-0.13, 0.95), (0.13, 0.95), (0.13, 1.1)]
    n = 6
    for k in range(1, n):
        t = math.pi * k / n
        arch.append((0.13 * math.cos(t), 1.1 + 0.13 * math.sin(t)))
    arch.append((-0.13, 1.1))
    extrude_y(mb, arch, -0.3, 0.3, METAL_L, caps=True, cap_col=METAL)
    b2(mb, 0.13, 0.15, 0.02, 0.06, 1.03, 1.3, RED, skip=("-x",))
    b2(mb, 0.13, 0.15, 0.06, 0.2, 1.18, 1.3, RED, skip=("-x",))
    # A base stone so it reads from afar.
    cyl(mb, 0, 0, 0.0, 0.1, 0.25, 0.2, 8, STONE, bottom=False)
    # Fills the box's length: 0.5 wide by the base, the flag; 0.7 long with the little door proud.
    b2(mb, -0.1, 0.1, 0.3, 0.35, 1.0, 1.15, METAL, skip=("-y",))
    b2(mb, -0.05, 0.05, -0.35, -0.3, 1.0, 1.1, METAL, skip=("+y",))


def school(mb):
    """A two-storey red-brick school: long wings, a white columned entrance in the middle with a pediment, a plaque panel
    over it, rows of tall windows, a white parapet on the flat roof, and a little clock cupola on top."""
    X, Y0, Y1 = 23.0, -11.0, 7.0
    b2(mb, -X - 0.08, X + 0.08, Y0 - 0.08, Y1 + 0.08, 0.0, 0.7, STONE_L, skip=("-z",))
    walls(mb, -X, X, Y0, Y1, 0.7, 7.8, BRICK)
    # A white band between the floors, a white parapet with a cap, the roof inside it.
    b2(mb, -X - 0.05, X + 0.05, Y0 - 0.05, Y1 + 0.05, 3.9, 4.15, WHITE, skip=("-z", "+z"))
    b2(mb, -X - 0.1, X + 0.1, Y0 - 0.1, Y1 + 0.1, 7.8, 8.6, WHITE, skip=("-z",), top=ROOF_DARK)
    # Windows.
    for x in [-20.4 + 3.4 * k for k in range(13)]:
        if abs(x) < 5.0:
            continue
        win_y(mb, Y1, 1, x, 1.4, 3.3, 1.8, glass=GLASS)
        win_y(mb, Y1, 1, x, 4.9, 6.9, 1.8, glass=GLASS)
    for x in [-20.4 + 3.4 * k for k in range(13)]:
        win_y(mb, Y0, -1, x, 1.4, 3.3, 1.8)
        win_y(mb, Y0, -1, x, 4.9, 6.9, 1.8)
    for y in (-8.0, -4.0, 0.0, 4.0):
        for s, x in ((1, X), (-1, -X)):
            win_x(mb, x, s, y, 1.4, 3.3, 1.8)
            win_x(mb, x, s, y, 4.9, 6.9, 1.8)
    # The entrance: wide steps, a porch, four columns, a pediment, double doors.
    b2(mb, -6.0, 6.0, Y1, 10.0, 0.0, 0.3, STONE_L, skip=("-z", "-y"))
    b2(mb, -6.0, 6.0, 10.0, 11.0, 0.0, 0.15, STONE_L, skip=("-z", "-y"))
    for x in (-4.6, -1.6, 1.6, 4.6):
        cyl(mb, x, 9.2, 0.3, 6.4, 0.34, 0.28, 10, WHITE, bottom=False, top=None)
    b2(mb, -5.2, 5.2, Y1, 9.9, 6.4, 7.0, WHITE, skip=("-y",))
    gable_y(mb, -5.2, 5.2, Y1, 9.9, 7.0, 9.0, ROOF_DARK, IVORY, ov=0.2, ov_y=0.08, front_only=True)
    for x in (-2.2, 0.0, 2.2):
        b2(mb, x - 0.95, x + 0.95, Y1, Y1 + 0.12, 0.3, 3.0, DOOR_RED, skip=("-y", "-z"))
        b2(mb, x - 0.65, x + 0.65, Y1, Y1 + 0.15, 1.4, 2.7, GLASS, skip=("-y",))
    # The plaque's panel (the name is written on it in the game) and a clock-faced cupola over the middle.
    b2(mb, -4.6, 4.6, Y1, Y1 + 0.1, 4.3, 6.1, IVORY, skip=("-y",))
    b2(mb, -1.8, 1.8, -5.0, -1.4, 8.6, 10.2, WHITE, skip=("-z",), top=ROOF_DARK)
    for s, y in ((1, -1.4), (-1, -5.0)):
        a, b = (y, y + 0.08) if s > 0 else (y - 0.08, y)
        cyl_y_disc(mb, 0.0, y, 9.4, 0.62, s, IVORY, DARK)
    cyl(mb, 0.0, -3.2, 10.2, 12.5, 2.1, 0.0, 8, ROOF_RED, bottom=False, top=None, rot=math.pi / 8)


def cyl_y_disc(mb, x, y, z, r, s, face, hand):
    """A clock face on a wall facing +Y (s=1) or -Y (s=-1): a disc proud of it and two hands."""
    n = 12
    yy = y + s * 0.05
    ring = [(x + r * math.cos(2 * math.pi * i / n), yy, z + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    mb.face(ring, face, hint=(0, s, 0))
    for i in range(n):
        a, b = ring[i], ring[(i + 1) % n]
        mb.face([(a[0], y, a[2]), (b[0], y, b[2]), (b[0], yy, b[2]), (a[0], yy, a[2])], face, away=(x, y + s * 0.02, z))
    a, b = (y + s * 0.05, y + s * 0.07) if s > 0 else (y + s * 0.07, y + s * 0.05)
    b2(mb, x - 0.03, x + 0.03, a, b, z, z + r * 0.8, hand)
    b2(mb, x + 0.03, x + r * 0.55, a, b, z - 0.03, z + 0.03, hand)


def wheel_x(mb, x0, x1, y, z, r):
    """A wheel on an axle across X, a tyre and a hub."""
    n = 10
    p = [(y + r * math.cos(2 * math.pi * i / n), z + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    extrude_x(mb, p, x0, x1, RUBBER)
    # The hub proud of whichever side faces out.
    s = 1 if abs(x1) > abs(x0) else -1
    xo = x1 if s > 0 else x0
    h = [(y + r * 0.5 * math.cos(2 * math.pi * i / 6), z + r * 0.5 * math.sin(2 * math.pi * i / 6)) for i in range(6)]
    a, b = (xo, xo + 0.03) if s > 0 else (xo - 0.03, xo)
    extrude_x(mb, h, a, b, METAL_L)


def bus(mb):
    """The yellow school bus: long body, black rub rails, a window band, a stubby hood at the front (+Y), a stop arm."""
    W, L = 1.27, 5.25
    y0, y1 = -L, L - 1.6
    z0 = 0.5
    # The body in section along Y: a chamfered roof.
    sec = [(-W, z0), (W, z0), (W, 2.75), (W - 0.28, 3.1), (-W + 0.28, 3.1), (-W, 2.75)]
    extrude_y(mb, sec, y0, y1, YELLOW)
    for z in (1.0, 1.28, 1.52):
        for s in (1, -1):
            a, b = (W, W + 0.015) if s > 0 else (-W - 0.015, -W)
            b2(mb, a, b, y0, y1, z, z + 0.06, DARK, skip=("-x" if s > 0 else "+x", "+y", "-y"))
    n = 9
    for k in range(n):
        c = y0 + 0.55 + (k + 0.5) * (y1 - y0 - 1.1) / n
        for s in (1, -1):
            a, b = (W, W + 0.03) if s > 0 else (-W - 0.03, -W)
            b2(mb, a, b, c - 0.34, c + 0.34, 1.75, 2.45, GLASS, skip=("-x" if s > 0 else "+x",))
    # The windscreen and the back door.
    b2(mb, -W + 0.12, W - 0.12, y1, y1 + 0.03, 1.75, 2.55, GLASS, skip=("-y",))
    b2(mb, -0.5, 0.5, y0 - 0.03, y0, 0.6, 2.5, DOOR_DARK, skip=("+y",))
    # The hood.
    sec2 = [(-W + 0.1, z0), (W - 0.1, z0), (W - 0.1, 1.45), (-W + 0.1, 1.45)]
    extrude_y(mb, sec2, y1, L - 0.14, YELLOW, cap_back=False)
    b2(mb, -W + 0.3, W - 0.3, L - 0.14, L - 0.1, 0.65, 1.3, DARK, skip=("-y",))
    b2(mb, -W + 0.05, W - 0.05, L - 0.1, L, 0.48, 0.66, METAL, skip=("-z",))
    # Red and amber lights, the stop arm on its left.
    for x in (-0.95, 0.95):
        for yy in (y1 + 0.03, y0 - 0.03):
            a, b = (y1, y1 + 0.05) if yy > 0 else (y0 - 0.05, y0)
            b2(mb, x - 0.12, x + 0.12, a, b, 2.72, 2.92, RED, skip=("-y" if yy > 0 else "+y",))
    b2(mb, -W - 0.09, -W, 2.0, 2.45, 1.3, 1.75, RED, skip=("+x",))
    for y in (-3.3, 2.1):
        for s in (1, -1):
            x0, x1 = (0.95, W + 0.08) if s > 0 else (-W - 0.08, -0.95)
            wheel_x(mb, x0, x1, y, 0.5, 0.5)


def playground(mb):
    """Swings on an A-frame on the left, a tower with a red roof and a yellow slide on the right, a little climbing arch."""
    H = 2.8
    # The swings: an A at each end, a top bar, three swings.
    for y0 in (-3.9, 3.9):
        beam(mb, (-6.8, y0, 0), (-6.8 + 0.5, y0, H), 0.1, BLUE)
        beam(mb, (-5.8, y0, 0), (-6.8 + 0.5, y0, H), 0.085, BLUE)
    beam(mb, (-6.3, -3.9, H), (-6.3, 3.9, H), 0.11, BLUE)
    for y in (-2.3, 0.0, 2.3):
        beam(mb, (-6.3, y - 0.3, H - 0.06), (-6.3, y - 0.3, 0.55), 0.02, METAL)
        beam(mb, (-6.3, y + 0.3, H - 0.06), (-6.3, y + 0.3, 0.55), 0.02, METAL)
        b2(mb, -6.45, -6.15, y - 0.36, y + 0.36, 0.5, 0.56, RED)
    # The tower: four posts, a deck, a pyramid roof.
    for x, y in ((1.0, -1.2), (3.4, -1.2), (1.0, 1.2), (3.4, 1.2)):
        b2(mb, x - 0.09, x + 0.09, y - 0.09, y + 0.09, 0.0, 3.3, WOOD_L, skip=("-z",))
    b2(mb, 0.86, 3.54, -1.34, 1.34, 1.5, 1.62, YELLOW)
    for y in (-1.3, 1.3):
        b2(mb, 1.1, 3.3, y - 0.03, y + 0.03, 1.62, 2.4, RED, skip=("-z",))
    b2(mb, 0.84, 3.56, -1.36, 1.36, 3.3, 3.42, RED)
    mb.face([(0.84, -1.36, 3.42), (3.56, -1.36, 3.42), (2.2, 0, 4.2)], RED, hint=(0, -1, 1))
    mb.face([(3.56, 1.36, 3.42), (0.84, 1.36, 3.42), (2.2, 0, 4.2)], RED, hint=(0, 1, 1))
    mb.face([(3.56, -1.36, 3.42), (3.56, 1.36, 3.42), (2.2, 0, 4.2)], RED, hint=(1, 0, 1))
    mb.face([(0.84, 1.36, 3.42), (0.84, -1.36, 3.42), (2.2, 0, 4.2)], RED, hint=(-1, 0, 1))
    # The slide down to the right.
    w = 0.45
    prof = [(3.54, 1.56), (4.1, 1.5), (6.2, 0.4), (7.0, 0.25)]
    for i in range(len(prof) - 1):
        a, b = prof[i], prof[i + 1]
        mb.face([(a[0], -w, a[1]), (b[0], -w, b[1]), (b[0], w, b[1]), (a[0], w, a[1])], YELLOW, hint=(0, 0, 1))
        mb.face([(a[0], -w, a[1] - 0.06), (b[0], -w, b[1] - 0.06), (b[0], w, b[1] - 0.06), (a[0], w, a[1] - 0.06)], ORANGE, hint=(0, 0, -1))
        for s in (-1, 1):
            mb.face([(a[0], s * w, a[1] - 0.06), (b[0], s * w, b[1] - 0.06), (b[0], s * (w + 0.06), b[1] + 0.16), (a[0], s * (w + 0.06), a[1] + 0.16)], ORANGE, hint=(0, s, 0))
    beam(mb, (6.2, -0.3, 0), (6.2, -0.3, 0.32), 0.07, METAL)
    beam(mb, (6.2, 0.3, 0), (6.2, 0.3, 0.32), 0.07, METAL)
    # The ladder up to the deck on the left of the tower.
    beam(mb, (0.15, -0.3, 0), (0.86, -0.3, 1.55), 0.05, WOOD_L)
    beam(mb, (0.15, 0.3, 0), (0.86, 0.3, 1.55), 0.05, WOOD_L)
    for k in range(1, 5):
        x = 0.15 + 0.71 * k / 5
        beam(mb, (x, -0.3, 1.55 * k / 5), (x, 0.3, 1.55 * k / 5), 0.04, METAL_L)
    # A climbing arch and a spring toy at the front.
    n = 7
    for k in range(n):
        t0, t1 = math.pi * k / n, math.pi * (k + 1) / n
        for x in (-2.8, -1.6):
            beam(mb, (x, 1.3 * math.cos(t0) + 2.6, 1.4 * math.sin(t0)), (x, 1.3 * math.cos(t1) + 2.6, 1.4 * math.sin(t1)), 0.07 if k % 2 else 0.06, GREEN)
    for k in range(n + 1):
        t = math.pi * k / n
        if k % 2 == 0:
            beam(mb, (-2.8, 1.3 * math.cos(t) + 2.6, 1.4 * math.sin(t)), (-1.6, 1.3 * math.cos(t) + 2.6, 1.4 * math.sin(t)), 0.045, METAL_L)
    # The two ends of the box: small posts that frame the piece.
    b2(mb, -7.0, -6.9, -4.5, -4.4, 0.0, 0.5, METAL, skip=("-z",))
    b2(mb, 6.9, 7.0, 4.4, 4.5, 0.0, 0.5, METAL, skip=("-z",))


def sprinkler(mb):
    """A lawn sprinkler head: a little brass stem and a rotating arm. The whole thing turns in the game."""
    cyl(mb, 0, 0, 0.0, 0.05, 0.1, 0.08, 8, METAL, bottom=False)
    cyl(mb, 0, 0, 0.05, 0.3, 0.035, 0.03, 6, AMBER, bottom=False)
    b2(mb, -0.3, 0.3, -0.018, 0.018, 0.3, 0.335, METAL_L)
    b2(mb, 0.26, 0.3, -0.06, 0.018, 0.335, 0.45, METAL_L, skip=("-z",))
    b2(mb, -0.3, -0.26, -0.018, 0.06, 0.335, 0.45, METAL_L, skip=("-z",))


def stop_sign(mb):
    """A DUR sign on a steel post: a red octagon with a white rim, facing +Y. Its word is left to the shape."""
    b2(mb, -0.035, 0.035, -0.045, -0.005, 0.0, 2.15, METAL, skip=("-z", "+z"))
    r0, zc = 0.4, 2.3
    rim = [(r0 * math.cos(math.pi / 8 + i * math.pi / 4), zc + r0 * math.sin(math.pi / 8 + i * math.pi / 4)) for i in range(8)]
    extrude_y(mb, rim, -0.05, 0.0, METAL, cap_col=WHITE, cap_back=True)
    r1 = 0.355
    inner = [(r1 * math.cos(math.pi / 8 + i * math.pi / 4), zc + r1 * math.sin(math.pi / 8 + i * math.pi / 4)) for i in range(8)]
    extrude_y(mb, inner, 0.0, 0.02, RED, cap_back=False)
    # A pale bar across, the word's place.
    b2(mb, -0.2, 0.2, 0.02, 0.05, zc - 0.05, zc + 0.05, WHITE, skip=("-y",))


def gazebo(mb):
    """The park's white bandstand: an octagon on a low plinth, eight posts, a rail with a gap, a shingled roof, a finial."""
    n = 8
    R = 3.7
    rot = math.pi / 8
    cyl(mb, 0, 0, 0.0, 0.45, 4.2, 4.0, n, STONE_L, bottom=False, rot=rot, top=WOOD)
    pts = [(R * math.cos(rot + i * math.pi / 4), R * math.sin(rot + i * math.pi / 4)) for i in range(n)]
    for x, y in pts:
        cyl(mb, x, y, 0.45, 3.2, 0.12, 0.12, 6, WHITE, bottom=False, top=None)
    for i in range(n):
        a, b = pts[i], pts[(i + 1) % n]
        if i in (1,):
            continue
        dx, dy = b[0] - a[0], b[1] - a[1]
        ln = math.hypot(dx, dy)
        ux, uy = dx / ln * 0.1, dy / ln * 0.1
        for z in (0.95, 1.4):
            beam(mb, (a[0] + ux, a[1] + uy, z), (b[0] - ux, b[1] - uy, z), 0.07, WHITE)
    cyl(mb, 0, 0, 3.2, 3.32, 4.3, 4.3, n, WHITE, rot=rot)
    cyl(mb, 0, 0, 3.32, 4.7, 4.3, 0.75, n, ROOF_RED, bottom=False, top=None, rot=rot)
    cyl(mb, 0, 0, 4.7, 5.15, 0.75, 0.7, n, WHITE, bottom=False, top=None, rot=rot)
    cyl(mb, 0, 0, 5.15, 5.6, 0.85, 0.0, n, ROOF_RED, bottom=False, top=None, rot=rot)


def bleacher(mb):
    """A wooden stand on a steel frame: five rows of seats, a rail along the back."""
    L, D = 10.0, 5.0
    for k in range(5):
        y0 = D / 2 - (k + 1) * 0.9
        z = 0.5 + k * 0.5
        b2(mb, -L, L, y0, y0 + 0.5, z - 0.08, z, WOOD_L, skip=("+x", "-x") if False else ())
        b2(mb, -L, L, y0 + 0.5, y0 + 0.9, z - 0.5, z - 0.42, METAL)
    for x in (-L, -L * 0.5, 0.0, L * 0.5, L):
        cx = min(max(x, -L + 0.06), L - 0.06)
        beam(mb, (cx, D / 2 - 0.05, 0.0), (cx, -D / 2 + 0.15, 0.0), 0.08, METAL)
        beam(mb, (cx, D / 2 - 0.45, 0.0), (cx, -D / 2 + 0.2, 2.5), 0.07, METAL)
        b2(mb, cx - 0.05, cx + 0.05, -D / 2, -D / 2 + 0.1, 0.0, 3.2, METAL, skip=("-z",))
    b2(mb, -L, L, -D / 2 + 0.01, -D / 2 + 0.09, 3.08, 3.16, METAL_L, skip=("+x", "-x"))


def lathe(mb, cx, cy, prof, n, col, rot=0.0):
    """A body of revolution from (r, z) points, bottom to top."""
    zm = sum(p[1] for p in prof) / len(prof)
    for k in range(len(prof) - 1):
        (r0, z0), (r1, z1) = prof[k], prof[k + 1]
        c = col(k) if callable(col) else col
        for i in range(n):
            a0, a1 = rot + i * 2 * math.pi / n, rot + (i + 1) * 2 * math.pi / n
            pts = [(cx + r0 * math.cos(a0), cy + r0 * math.sin(a0), z0), (cx + r0 * math.cos(a1), cy + r0 * math.sin(a1), z0)]
            if r1 > 1e-4:
                pts += [(cx + r1 * math.cos(a1), cy + r1 * math.sin(a1), z1)]
            pts += [(cx + r1 * math.cos(a0), cy + r1 * math.sin(a0), z1)]
            if r0 <= 1e-4:
                pts = pts[1:]
            mb.face(pts, c, away=(cx, cy, zm))


def water_tower(mb):
    """The neighbourhood's water tower: four legs and braces, a fat pale-blue tank with a band and a white cap. Seen from
    everywhere over the roofs."""
    R = 7.5
    H = 22.0
    for s in ((1, 1), (-1, 1), (1, -1), (-1, -1)):
        beam(mb, (s[0] * 6.2, s[1] * 6.2, 0), (s[0] * 3.6, s[1] * 3.6, H + 1), 0.45, METAL)
    for z, r in ((7.0, 5.4), (14.5, 4.5)):
        for a, b in (((1, 1), (-1, 1)), ((-1, 1), (-1, -1)), ((-1, -1), (1, -1)), ((1, -1), (1, 1))):
            ax, ay, bx, by = a[0] * r, a[1] * r, b[0] * r, b[1] * r
            ux, uy = (bx - ax) / (2 * r) * 0.2, (by - ay) / (2 * r) * 0.2
            beam(mb, (ax + ux, ay + uy, z), (bx - ux, by - uy, z), 0.25, METAL_L)
    cyl(mb, 0, 0, 0.0, H + 1, 0.8, 0.8, 8, METAL, bottom=False, top=None)
    prof = [(0.0, H), (4.0, H + 0.5), (6.6, H + 2.2), (R, H + 4.6), (R, H + 7.2), (6.4, H + 9.4), (3.6, H + 11.0), (0.0, H + 12.0)]
    cols = {0: WATER_T, 1: WATER_T, 2: SKY, 3: WHITE, 4: SKY, 5: WHITE, 6: WHITE}
    lathe(mb, 0, 0, prof, 16, lambda k: cols[k])
    # A little rail round the waist.
    n = 16
    for i in range(n):
        a0, a1 = i * 2 * math.pi / n, (i + 1) * 2 * math.pi / n
        am, an = a0 + 0.012, a1 - 0.012
        beam(mb, (8.0 * math.cos(am), 8.0 * math.sin(am), H + 3.9), (8.0 * math.cos(an), 8.0 * math.sin(an), H + 3.9), 0.08, METAL)


def wall(mb):
    """A piece of the neighbourhood's wooden sound wall, along Y at its true length: a concrete foot, boards, posts both sides,
    a cap. No end caps: the corners run into the next side."""
    L, H, T = 445.0 / 18.0, 3.2, 0.2
    y0, y1 = -L / 2, L / 2
    b2(mb, -T - 0.05, T + 0.05, y0, y1, 0.0, 0.45, CONCRETE, skip=("-z", "+y", "-y"))
    b2(mb, -T, T, y0, y1, 0.45, H - 0.12, WOOD, skip=("-z", "+z", "+y", "-y"))
    b2(mb, -T - 0.05, T + 0.05, y0, y1, H - 0.12, H, WOOD_D, skip=("-z", "+y", "-y"))
    n = 7
    each = L / n
    for i in range(n):
        ya = y0 + i * each
        for s in (1, -1):
            a, b = (T, T + 0.03) if s > 0 else (-T - 0.03, -T)
            sk = "-x" if s > 0 else "+x"
            # Boards that catch the light differently, a post between each panel.
            b2(mb, a, b, ya + 0.25, ya + each * 0.5 - 0.02, 0.45, H - 0.12, WOOD_L if i % 2 else WOOD, skip=(sk, "-z", "+z"))
            b2(mb, a, b, ya + each * 0.5 + 0.02, ya + each - 0.25, 0.45, H - 0.12, WOOD if i % 2 else WOOD_L, skip=(sk, "-z", "+z"))
            pa, pb = (T, T + 0.06) if s > 0 else (-T - 0.06, -T)
            if i > 0:
                b2(mb, pa, pb, ya - 0.2, ya + 0.2, 0.45, H - 0.12, WOOD_D, skip=(sk, "-z", "+z"))


def tree(mb):
    """A big round street maple: a trunk, a low crown of three lumps. 6 m across, 9 m tall."""
    lathe(mb, 0, 0, [(0.4, 0.0), (0.28, 2.6), (0.16, 5.0)], 6, BARK)

    def blob(cx, cy, z0, z1, r, col, rot):
        m = 8
        prof = []
        zc = (z0 + z1) / 2
        hz = (z1 - z0) / 2
        for k in range(m + 1):
            t = -math.pi / 2 + math.pi * k / m
            prof.append((r * math.cos(t) if 0 < k < m else 0.0, zc + hz * math.sin(t)))
        lathe(mb, cx, cy, prof, 9, col, rot=rot)

    blob(0.0, 0.0, 3.2, 8.2, 2.7, LEAF_A, 0.0)
    blob(-1.25, 0.8, 3.0, 6.3, 1.7, LEAF_C, 0.5)
    blob(1.3, -0.65, 3.4, 6.6, 1.65, LEAF_B, 0.2)
    blob(0.5, 0.9, 5.2, 9.0, 1.8, LEAF_D, 0.3)


def cloud(mb):
    """A fat summer cloud: flattened lumps with a flat underside. Nobody ever gets near it."""
    def lump(cx, cy, z0, h, rx, ry):
        m = 5
        n = 9
        prof = [(1.0 if k == 0 else math.cos(math.pi / 2 * k / m), math.sin(math.pi / 2 * k / m)) for k in range(m + 1)]
        for k in range(m):
            (a0, b0), (a1, b1) = prof[k], prof[k + 1]
            for i in range(n):
                t0, t1 = i * 2 * math.pi / n, (i + 1) * 2 * math.pi / n
                pts = [(cx + rx * a0 * math.cos(t0), cy + ry * a0 * math.sin(t0), z0 + h * b0), (cx + rx * a0 * math.cos(t1), cy + ry * a0 * math.sin(t1), z0 + h * b0)]
                if a1 > 1e-3:
                    pts.append((cx + rx * a1 * math.cos(t1), cy + ry * a1 * math.sin(t1), z0 + h * b1))
                pts.append((cx + rx * a1 * math.cos(t0), cy + ry * a1 * math.sin(t0), z0 + h * b1))
                mb.face(pts, CLOUD, away=(cx, cy, z0))
        mb.face([(cx + rx * math.cos(i * 2 * math.pi / n), cy + ry * math.sin(i * 2 * math.pi / n), z0) for i in range(n)], "#D0CFC8", hint=(0, 0, -1))
    lump(0.0, 0.0, 0.0, 9.0, 11.0, 8.0)
    lump(-11.0, 2.0, 0.04, 6.5, 9.0, 7.0)
    lump(11.0, -2.0, 0.08, 5.5, 9.0, 6.5)
    lump(-5.0, -4.0, 0.12, 5.0, 7.0, 7.0)
    lump(6.0, 5.0, 0.16, 6.0, 7.0, 6.0)


def hills(mb):
    """A ring of soft green hills, far beyond the sound wall, with the middle left open: closed from the inside, open below."""
    rnd = random.Random(8086)
    n, m = 40, 5
    R0, R1 = 560.0, 800.0
    H = 84.0
    off = [rnd.uniform(0.0, 6.28) for _ in range(3)]
    def height(i, j):
        t = i * 2 * math.pi / n
        wave = 0.5 + 0.28 * math.sin(3 * t + off[0]) + 0.22 * math.sin(7 * t + off[1])
        across = math.sin(math.pi * j / m)
        return H * (0.25 + 0.75 * wave) * across ** 0.8 * (0.86 + 0.14 * math.sin(11 * t + j + off[2]))

    P = [[None] * (m + 1) for _ in range(n)]
    for i in range(n):
        t = i * 2 * math.pi / n
        for j in range(m + 1):
            r = R0 + (R1 - R0) * j / m
            # A square ring's reach at this angle, so that the corners stay as far away as the sides.
            P[i][j] = (r * math.cos(t), r * math.sin(t), height(i, j) if 0 < j < m else 0.0)
    cols = [HILL_A, HILL_B, HILL_C, HILL_D]
    for i in range(n):
        for j in range(m):
            a, b, c, d = P[i][j], P[(i + 1) % n][j], P[(i + 1) % n][j + 1], P[i][j + 1]
            col = cols[(i * 3 + j * 5) % 4]
            mb.face([a, b, c], col, hint=(0, 0, 1))
            mb.face([a, c, d], col, hint=(0, 0, 1))


PARTS = [
    ("TrafficSubHouseA", house_a, (15.2, 10.8, 6.0), 1800),
    ("TrafficSubHouseB", house_b, (13.0, 10.8, 9.1), 1800),
    ("TrafficSubHouseC", house_c, (16.0, 11.0, 7.3), 1800),
    ("TrafficSubFence", fence_short, (0.16, 6.0, 1.15), 1500),
    ("TrafficSubFenceLong", fence_long, (0.16, 12.0, 1.15), 1500),
    ("TrafficSubYard", yard, (17.0, 8.0, 1.15), 2500),
    ("TrafficSubMailbox", mailbox, (0.5, 0.7, 1.3), 500),
    ("TrafficSubSchool", school, (46.26, 22.13, 12.5), 5000),
    ("TrafficSubBus", bus, (2.76, 10.55, 3.08), 1500),
    ("TrafficSubPlayground", playground, (14.0, 9.0, 4.22), 1800),
    ("TrafficSubSprinkler", sprinkler, (0.6, 0.2, 0.45), 300),
    ("TrafficSubStopSign", stop_sign, (0.74, 0.1, 2.67), 200),
    ("TrafficSubGazebo", gazebo, (7.95, 7.95, 5.6), 1500),
    ("TrafficSubBleacher", bleacher, (20.0, 5.0, 3.24), 1500),
    ("TrafficSubWaterTower", water_tower, (16.08, 16.08, 34.05), 2500),
    ("TrafficSubWall", wall, (0.52, 445.0 / 18.0, 3.2), 2500),
    ("TrafficSubTree", tree, (5.85, 5.35, 9.0), 1500),
    ("TrafficSubCloud", cloud, (39.5, 21.8, 9.0), 1500),
    ("TrafficSubHills", hills, (1600.0, 1600.0, 77.6), 2000),
]
OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Maps", "TrafficSub.blend")
OUT_REPORT = os.path.join(HERE, "traffic_sub_report.json")


def main():
    A.new_scene()
    objs = []
    for key, fn, dims, _ in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    tmax = {k: t for k, _, _, t in PARTS}
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "tris": tris,
                    "tris_ok": tris <= tmax[key], "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
