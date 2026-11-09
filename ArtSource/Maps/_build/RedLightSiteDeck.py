# -*- coding: utf-8 -*-
# RED LIGHT map "Santiye" (docs/MapPlan.md 3.10.3): a zigzag haul road through a building site, up a ramp onto a +3 m
# scaffold deck for the middle third, then down again, with tower cranes swinging loads across the route.
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/RedLightSiteDeck.py
# Out:   Assets/_Game/Art/Resources/Party/RedLightSiteDeck*.fbx, ArtSource/Maps/RedLightSiteDeck.blend,
#        ArtSource/Maps/_build/RedLightSiteDeck_report.json
# Sizes are (X, Y, Z) = Unity box (x, z, y). A model's front is Blender +Y (ArenaKit turns it to the box's +Z), so Blender
# x, y are Unity's x, z in a dressed box. RedLightSiteDeckArena.cs places these: keep NODES, S_NODES, the deck's s range
# and the yard's rectangle in step with RedLightSiteDeckRoute.
import bpy, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A

# ------------------------------------------------------------------ the route (same numbers as the C# route)
C30 = math.cos(math.radians(30.0))
HALF_Z = (320.0 * C30 + 40.0) * 0.5
HALF_ROAD = 12.0
P0 = (-50.0, -HALF_Z)
NODES = [(P0[0] - 32.0 * 0.5, P0[1] - 32.0 * C30),   # the start pen's back
         (-30.0, -HALF_Z + 40.0 * C30),
         (-50.0, -HALF_Z + 80.0 * C30),
         (50.0, -HALF_Z + 280.0 * C30),
         (30.0, -HALF_Z + 320.0 * C30),
         (30.0, HALF_Z + 42.0)]                      # the run-off's end
S_NODES = [-32.0, 40.0, 80.0, 280.0, 320.0, 402.0]
RAMP_UP = (100.0, 120.0)
RAMP_DOWN = (240.0, 260.0)
YARD_X = 260.0
YARD_Y0, YARD_Y1 = -300.0, 360.0   # local z; the model is centred, the C# box centre is z = +30
YARD_YC = (YARD_Y0 + YARD_Y1) * 0.5
Z_ROAD, Z_PAINT, Z_TOP = 0.03, 0.05, 0.07

# Palette cells
DIRT = ["#8C806B", "#8C7F6B", "#8A6E48", "#8A6A44", "#A8845A", "#8C806B"]
ROAD = ["#55555E", "#3B3B40", "#6E7074", "#4A3A2C"]
WHITE = "#F2F2F7"
BLACK = "#18181A"
AMBER = "#F5CC1A"
ORANGE = "#D9731A"
YELLOW = "#FFCC33"
STEEL = "#7C828A"
DARK = "#2A2A2E"
GALV = "#9AA0A8"
WOOD = ["#B07A45", "#C48D55", "#9E7A4C", "#A06A3A"]
CONC = ["#B0AFA8", "#8E8D86", "#9A9A94"]
BRICK = "#8F4230"


def h01(i, salt=0):
    v = math.sin(i * 12.9898 + salt * 78.233) * 43758.5453
    return v - math.floor(v)


def norm(v):
    n = math.hypot(v[0], v[1]) or 1.0
    return (v[0] / n, v[1] / n)


def right(d):
    return (d[1], -d[0])


def leg_dir(i):
    a, b = NODES[i], NODES[i + 1]
    return norm((b[0] - a[0], b[1] - a[1]))


def mitre(i):
    """Lateral vector at a node: node + l * mitre lies l metres off both legs."""
    if i == 0:
        return right(leg_dir(0))
    if i == len(NODES) - 1:
        return right(leg_dir(i - 1))
    a, b = right(leg_dir(i - 1)), right(leg_dir(i))
    k = 1.0 + a[0] * b[0] + a[1] * b[1]
    return ((a[0] + b[0]) / k, (a[1] + b[1]) / k)


def leg_point(i, u, l):
    m0, m1 = mitre(i), mitre(i + 1)
    a = (NODES[i][0] + l * m0[0], NODES[i][1] + l * m0[1])
    b = (NODES[i + 1][0] + l * m1[0], NODES[i + 1][1] + l * m1[1])
    return (a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u)


def yard_face(mb, pts, z, col):
    mb.face([(p[0], p[1] - YARD_YC, z) for p in pts], col, hint=(0, 0, 1))


def road_cell(mb, i, u0, u1, l0, l1, col):
    yard_face(mb, [leg_point(i, u0, l0), leg_point(i, u1, l0), leg_point(i, u1, l1), leg_point(i, u0, l1)], Z_ROAD, col)


def leg_of(s):
    for i in range(len(NODES) - 1):
        if s <= S_NODES[i + 1]:
            return i
    return len(NODES) - 2


def straight(s, l):
    """Point s along the route, l to its right: valid away from the mitre lines."""
    i = leg_of(s)
    d = leg_dir(i)
    r = right(d)
    t = s - S_NODES[i]
    return (NODES[i][0] + d[0] * t + r[0] * l, NODES[i][1] + d[1] * t + r[1] * l)


def mark(mb, s0, s1, l0, l1, z, col):
    yard_face(mb, [straight(s0, l0), straight(s1, l0), straight(s1, l1), straight(s0, l1)], z, col)


def yard(mb):
    # The dirt: mottled tiles side by side (none overlaps), a slab under them.
    step = 20.0
    nx = int(round(YARD_X * 2 / step))
    ny = int(round((YARD_Y1 - YARD_Y0) / step))
    for ix in range(nx):
        for iy in range(ny):
            x0, y0 = -YARD_X + ix * step, YARD_Y0 + iy * step
            col = DIRT[int(h01(ix * 37 + iy, 3) * len(DIRT)) % len(DIRT)]
            yard_face(mb, [(x0, y0), (x0 + step, y0), (x0 + step, y0 + step), (x0, y0 + step)], 0.0, col)
    yc0, yc1 = YARD_Y0 - YARD_YC, YARD_Y1 - YARD_YC
    F.b2(mb, -YARD_X, YARD_X, yc0, yc1, -1.0, -0.001, DIRT[0], skip=("+z", "-z"))

    # The haul road: a mitred ribbon over the dirt, cut away where the ramps and the deck stand over it.
    lanes = [-12.0, -4.0, 4.0, 12.0]
    for i in range(len(NODES) - 1):
        s0, s1 = S_NODES[i], S_NODES[i + 1]
        spans = [(s0, s1)]
        if s0 <= RAMP_UP[0] and s1 >= RAMP_DOWN[1]:
            spans = [(s0, RAMP_UP[0]), (RAMP_DOWN[1], s1)]
        for a, b in spans:
            n = max(1, int(round((b - a) / 10.0)))
            for k in range(n):
                u0 = (a + (b - a) * k / n - s0) / (s1 - s0)
                u1 = (a + (b - a) * (k + 1) / n - s0) / (s1 - s0)
                for c in range(3):
                    col = ROAD[int(h01(i * 91 + k * 7 + c, 5) * 3.3)]
                    road_cell(mb, i, u0, u1, lanes[c], lanes[c + 1], col)

    # Paint. Edge lines stop short of the mitres on each leg; the rest stands well clear of the bends.
    for i in range(len(NODES) - 1):
        s0, s1 = S_NODES[i], S_NODES[i + 1]
        for side in (-1, 1):
            spans = [(s0 + 8.0, s1 - 8.0)]
            if s0 <= RAMP_UP[0] and s1 >= RAMP_DOWN[1]:
                spans = [(s0 + 8.0, RAMP_UP[0] - 0.2), (RAMP_DOWN[1] + 0.2, s1 - 8.0)]
            for a, b in spans:
                l0, l1 = sorted((side * 11.6, side * 11.9))
                mark(mb, a, b, l0, l1, Z_PAINT, WHITE)
    # A dashed centre line.
    s = 4.0
    while s < 358.0:
        if not (RAMP_UP[0] - 8.0 < s < RAMP_DOWN[1] + 2.0):
            if all(abs(s + 1.5 - q) > 5.0 for q in (0.0, 90.0, 180.0, 270.0, 360.0)):
                if all(abs(s + 1.5 - c) > 9.0 for c in S_NODES[1:5]):
                    mark(mb, s, s + 3.0, -0.14, 0.14, Z_PAINT, WHITE)
        s += 8.0
    # Start line and the quarter lines off the deck (the deck's own is painted in code).
    mark(mb, -0.4, 0.4, -11.5, 11.5, Z_PAINT, WHITE)
    for q in (90.0, 270.0):
        mark(mb, q - 0.3, q + 0.3, -11.5, 11.5, Z_PAINT, AMBER)
    # Start bays.
    for k in range(9):
        l = -12.0 + k * 3.0
        if abs(l) < 11.9:
            mark(mb, -8.5, -1.5, l - 0.06, l + 0.06, Z_PAINT, WHITE)
    # The finish: a chequered band across the road.
    for k in range(16):
        for row in range(2):
            col = WHITE if (k + row) % 2 == 0 else BLACK
            mark(mb, 360.0 + row * 1.25, 360.0 + (row + 1) * 1.25, -11.5 + k * 23.0 / 16, -11.5 + (k + 1) * 23.0 / 16, Z_TOP, col)
    # Warning chevrons on the outside of each bend, leaning into it.
    for s_c, side in ((40.0, 1), (80.0, -1), (280.0, 1), (320.0, -1)):
        for k in range(3):
            s_at = s_c - 19.0 + k * 5.0
            l_in, l_out = side * 4.5, side * 10.5
            yard_face(mb, [straight(s_at, l_in), straight(s_at + 1.0, l_in), straight(s_at + 3.0, l_out), straight(s_at + 2.0, l_out)], Z_PAINT, ORANGE)
    # Tyre-worn patches out in the yard, one ladder rung up from the dirt, and clear of the road.
    for k in range(14):
        x = -220.0 + h01(k, 8) * 440.0
        y = -260.0 + h01(k, 9) * 580.0
        if min(math.hypot(x - n[0], y - n[1]) for n in NODES) < 70.0 or -85 < x < 85:
            continue
        w, d = 12 + h01(k, 10) * 14, 10 + h01(k, 11) * 18
        yard_face(mb, [(x - w, y - d), (x + w, y - d), (x + w, y + d), (x - w, y + d)], 0.02, "#66543D")


def scaffold(mb):
    # 24 x 10 x 3: one tile of the deck, its top flush at 3 m. Neighbours touch end to end, so nothing stands on the ends.
    n = 10
    for k in range(n):
        y0, y1 = -5.0 + k, -4.0 + k
        col = WOOD[int(h01(k, 2) * 4) % 4]
        F.b2(mb, -12.0, 12.0, y0, y1, 2.86, 3.0, col, skip=("-y", "+y"))
    # Joists under the boards, ledgers across, standards down to the ground, bracing.
    for x in (-11.4, -7.6, -3.8, 0.0, 3.8, 7.6, 11.4):
        F.b2(mb, x - 0.09, x + 0.09, -5.0, 5.0, 2.62, 2.84, STEEL, skip=("+y", "-y"))
    for y in (-2.5, 2.5):
        F.b2(mb, -12.0, 12.0, y - 0.08, y + 0.08, 2.36, 2.6, AMBER)
        F.b2(mb, -12.0, 12.0, y - 0.05, y + 0.05, 1.2, 1.3, GALV)
        for x in (-11.4, -5.7, 0.0, 5.7, 11.4):
            F.b2(mb, x - 0.11, x + 0.11, y - 0.11, y + 0.11, 0.0, 2.36, GALV, skip=("-z", "+z"))
            F.b2(mb, x - 0.3, x + 0.3, y - 0.3, y + 0.3, 0.0, 0.06, DARK, skip=("-z",))
    for x0, x1 in ((-11.4, -5.7), (5.7, 11.4)):
        F.beam(mb, (x0, -2.5, 0.2), (x1, -2.5, 2.3), 0.07, ORANGE)
        F.beam(mb, (x0, 2.5, 2.3), (x1, 2.5, 0.2), 0.07, ORANGE)
    # Cross braces in the Y direction, between the frames.
    for x in (-11.4, 11.4):
        F.beam(mb, (x + 0.2, -2.5, 0.25), (x + 0.2, 2.5, 2.25), 0.07, GALV)


def ramp(mb):
    # 24 x 20 x 3: the wedge up onto the deck, foot at -Y, a hazard band across the foot.
    rise = lambda y: 3.0 * (y + 10.0) / 20.0
    for k in range(20):
        y0, y1 = -10.0 + k, -9.0 + k
        if k < 2:
            for c in range(12):
                x0, x1 = -12.0 + c * 2.0, -10.0 + c * 2.0
                col = AMBER if (c + k) % 2 == 0 else BLACK
                mb.face([(x0, y0, rise(y0)), (x1, y0, rise(y0)), (x1, y1, rise(y1)), (x0, y1, rise(y1))], col, hint=(0, -0.15, 1))
        else:
            col = WOOD[int(h01(k, 4) * 4) % 4]
            mb.face([(-12, y0, rise(y0)), (12, y0, rise(y0)), (12, y1, rise(y1)), (-12, y1, rise(y1))], col, hint=(0, -0.15, 1))
    for side in (-1, 1):
        mb.face([(side * 12, -10, 0), (side * 12, 10, 0), (side * 12, 10, 3)], STEEL, hint=(side, 0, 0))
    # The high end's face, under the deck's edge.
    mb.face([(-12, 10, 0), (12, 10, 0), (12, 10, 2.8), (-12, 10, 2.8)], DARK, hint=(0, 1, 0))


def rail(mb):
    # 0.4 x 10 x 1.2: toe board, posts, slats, a top tube. Its ends butt against the next piece's: no end caps there.
    F.b2(mb, -0.2, 0.2, -5, 5, 0.0, 0.26, ORANGE, skip=("-z", "+y", "-y"))
    F.b2(mb, -0.07, 0.07, -5, 5, 1.08, 1.2, AMBER, skip=("+y", "-y"))
    F.b2(mb, -0.05, 0.05, -5, 5, 0.66, 0.74, GALV, skip=("+y", "-y"))
    for y in (-2.5, 2.5):
        F.b2(mb, -0.09, 0.09, y - 0.09, y + 0.09, 0.26, 1.08, GALV, skip=("-z", "+z"))
    for k in range(10):
        y = -4.5 + k
        if abs(abs(y) - 2.5) < 0.6:
            continue
        col = WHITE if k % 2 else ORANGE
        F.b2(mb, -0.03, 0.03, y - 0.2, y + 0.2, 0.26, 0.66, col, skip=("-z", "+z"))


def ramp_rail(mb):
    # 0.4 x 20 x 4.2: a hoarding panel by the ramp, its top running from the wall's 2.4 m to the deck rail's 4.2 m.
    top = lambda y: 2.4 + 1.8 * (y + 10.0) / 20.0
    n = 8
    for k in range(n):
        y0, y1 = -10.0 + k * 2.5, -7.5 + k * 2.5
        col = WHITE if k % 2 else ORANGE
        for side in (-1, 1):
            mb.face([(side * 0.2, y0, 0), (side * 0.2, y1, 0), (side * 0.2, y1, top(y1)), (side * 0.2, y0, top(y0))], col, hint=(side, 0, 0))
        mb.face([(-0.2, y0, top(y0)), (0.2, y0, top(y0)), (0.2, y1, top(y1)), (-0.2, y1, top(y1))], AMBER, hint=(0, -0.3, 1))
    mb.face([(-0.2, -10, 0), (0.2, -10, 0), (0.2, -10, 2.4), (-0.2, -10, 2.4)], AMBER, hint=(0, -1, 0))
    mb.face([(-0.2, 10, 0), (0.2, 10, 0), (0.2, 10, 4.2), (-0.2, 10, 4.2)], AMBER, hint=(0, 1, 0))


def load(mb):
    # 3 x 3 x 2: a pallet of cement sacks in a steel cage, hazard stripes round it, lifting bar and eye on top.
    for x in (-1.2, 0.0, 1.2):
        F.b2(mb, x - 0.14, x + 0.14, -1.5, 1.5, 0.0, 0.12, "#6E4A2A")
    for k in range(6):
        y0 = -1.5 + k * 0.5
        F.b2(mb, -1.5, 1.5, y0 + 0.02, y0 + 0.48, 0.14, 0.24, WOOD[k % 4])
    # The sacks: three layers, each a little in from the one below.
    for layer in range(3):
        z0 = 0.26 + layer * 0.46
        ins = layer * 0.03
        for ix in range(3):
            for iy in range(3):
                x0, y0 = -1.22 + ins + ix * 0.81, -1.22 + ins + iy * 0.81
                col = "#D8D1BE" if (ix + iy + layer) % 2 else "#BDB5A2"
                F.b2(mb, x0, x0 + 0.79, y0, y0 + 0.79, z0, z0 + 0.44, col, skip=("-z",))
    # Corner posts and the hazard band.
    for sx in (-1, 1):
        for sy in (-1, 1):
            F.b2(mb, sx * 1.36 - 0.1, sx * 1.36 + 0.1, sy * 1.36 - 0.1, sy * 1.36 + 0.1, 0.26, 1.74, AMBER, skip=("-z",))
    for sx in (-1, 1):
        for k in range(6):
            y0, y1 = -1.26 + k * 0.42, -1.26 + (k + 1) * 0.42
            col = AMBER if k % 2 == 0 else BLACK
            mb.face([(sx * 1.32, y0, 0.74), (sx * 1.32, y1, 0.74), (sx * 1.32, y1, 1.16), (sx * 1.32, y0, 1.16)], col, hint=(sx, 0, 0))
            mb.face([(y0, sx * 1.32, 0.74), (y1, sx * 1.32, 0.74), (y1, sx * 1.32, 1.16), (y0, sx * 1.32, 1.16)], col, hint=(0, sx, 0))
    # The cage's top ring and the lifting bar.
    for s in (-1, 1):
        F.b2(mb, -1.26, 1.26, s * 1.36 - 0.06, s * 1.36 + 0.06, 1.68, 1.76, ORANGE)
        F.b2(mb, s * 1.36 - 0.06, s * 1.36 + 0.06, -1.26, 1.26, 1.69, 1.77, ORANGE)
    F.b2(mb, -1.3, 1.3, -0.1, 0.1, 1.76, 1.86, DARK)
    F.b2(mb, -0.1, 0.1, -1.3, 1.3, 1.78, 1.88, DARK)
    F.cyl(mb, 0, 0, 1.88, 2.0, 0.2, 0.14, 6, STEEL)


def mast(mb):
    # 6 x 6 x 44: the tower: a footing, a yellow lattice, a slewing ring. The jib turns on top (RedLightSiteDeckJib).
    F.b2(mb, -3, 3, -3, 3, 0.0, 1.2, CONC[1], skip=("-z",))
    for sx in (-1, 1):
        F.b2(mb, sx * 2.2 - 0.3, sx * 2.2 + 0.3, -2.2, 2.2, 1.2, 1.5, DARK, skip=("-z",))
    F.lattice(mb, 0, 0, 1.3, 1.5, 42.8, 10, 0.34, 0.12, YELLOW, zsafe=True)
    F.b2(mb, -1.9, 1.9, -1.9, 1.9, 42.8, 43.1, ORANGE)
    F.cyl(mb, 0, 0, 43.1, 44.0, 1.6, 1.4, 10, DARK)


def jib(mb):
    # 4 x 72 x 7: its pivot at x 0, y 0, z 0 of this model's own numbers; the long arm toward +Y (56 m), the counter arm
    # toward -Y (16 m), concrete counterweights, the cab, the A-frame and its ties.
    F.b2(mb, -1.1, -0.9, -2.0, 56.0, 0.0, 0.2, YELLOW)
    F.b2(mb, 0.9, 1.1, -2.0, 56.0, 0.0, 0.2, YELLOW)
    F.b2(mb, -0.1, 0.1, 0.0, 54.0, 2.3, 2.5, YELLOW)
    n = 13
    for k in range(n):
        y0, y1 = 2.0 + k * 4.0, 6.0 + k * 4.0
        if k % 2 == 0:
            F.beam(mb, (-1.0, y0, 0.2), (0.0, y1, 2.3), 0.1, ORANGE)
            F.beam(mb, (1.0, y0, 0.2), (0.0, y1, 2.3), 0.1, ORANGE)
        else:
            F.beam(mb, (0.0, y0, 2.3), (-1.0, y1, 0.2), 0.118, ORANGE)
            F.beam(mb, (0.0, y0, 2.3), (1.0, y1, 0.2), 0.118, ORANGE)
        F.b2(mb, -0.9, 0.9, y1 - 0.05, y1 + 0.05, 0.03, 0.13, ORANGE)
    # The nose.
    F.beam(mb, (0.0, 54.0, 2.3), (-1.0, 56.0, 0.2), 0.118, ORANGE)
    F.beam(mb, (0.0, 54.0, 2.3), (1.0, 56.0, 0.2), 0.118, ORANGE)
    # Counter arm and weights.
    F.b2(mb, -1.4, -1.2, -16.0, -2.0, 0.0, 0.3, YELLOW)
    F.b2(mb, 1.2, 1.4, -16.0, -2.0, 0.0, 0.3, YELLOW)
    F.b2(mb, -1.2, 1.2, -6.0, -2.2, 0.06, 0.2, DARK)
    for k in range(4):
        y0 = -16.0 + k * 1.2
        F.b2(mb, -2.0, 2.0, y0 + 0.03, y0 + 1.17, 0.32, 2.3, CONC[k % 3])
    # The cab beside the pivot.
    F.b2(mb, 1.12, 1.97, -1.2, 1.4, 0.0, 2.0, WHITE, skip=("-z",))
    mb.face([(1.985, -0.8, 0.8), (1.985, 1.0, 0.8), (1.985, 1.0, 1.8), (1.985, -0.8, 1.8)], "#3B4F60", hint=(1, 0, 0))
    mb.face([(1.2, 1.415, 0.8), (1.92, 1.415, 0.8), (1.92, 1.415, 1.8), (1.2, 1.415, 1.8)], "#3B4F60", hint=(0, 1, 0))
    # The A-frame over the pivot and its ties to the arm.
    for s in (-1, 1):
        F.beam(mb, (s * 1.0, -0.6, 0.2), (0.0, 0.0, 6.9), 0.16 if s < 0 else 0.178, YELLOW)
    F.b2(mb, -0.2, 0.2, -0.2, 0.2, 6.75, 7.0, ORANGE)
    F.beam(mb, (0.03, 0.05, 6.9), (0.0, 30.0, 2.5), 0.06, DARK)
    F.beam(mb, (-0.03, -0.05, 6.9), (0.0, -13.0, 2.3), 0.06, DARK)
    F.beam(mb, (0.03, 0.08, 6.8), (0.0, 46.0, 2.5), 0.05, DARK)


def hook(mb):
    # 2 x 2.5 x 1.6: the trolley on the arm's chords and the hook block under it.
    F.b2(mb, -1.0, 1.0, -1.25, 1.25, 0.9, 1.1, DARK)
    for sx in (-1, 1):
        for sy in (-1, 1):
            F.cyl(mb, sx * 0.8, sy * 0.95, 1.1, 1.6, 0.2, 0.2, 6, STEEL)
    F.cyl(mb, 0, 0, 0.3, 0.9, 0.3, 0.3, 8, AMBER)
    F.cyl(mb, 0, 0, 0.0, 0.3, 0.12, 0.3, 8, BLACK)


def post(mb):
    # 1.8 x 1.8 x 2.8: a striped safety drum on the bend's corner, with a little lamp cage on top.
    z = 0.0
    bands = 6
    h = 2.3 / bands
    for k in range(bands):
        col = ORANGE if k % 2 == 0 else WHITE
        F.cyl(mb, 0, 0, z, z + h, 0.9, 0.9, 12, col, bottom=False, top=col, rot=0.13)
        z += h
    F.cyl(mb, 0, 0, z, z + 0.14, 0.8, 0.5, 12, DARK, bottom=False, rot=0.13)
    F.cyl(mb, 0, 0, z + 0.14, z + 0.5, 0.2, 0.16, 8, AMBER, bottom=False, top="#FFE27A")


def stack(mb):
    # 5 x 1.6 x 1.6: a lumber stack on bearers, banded. Layers are 2 cm apart and shift a little, so no faces meet.
    for y in (-0.55, 0.55):
        F.b2(mb, -2.5, 2.5, y - 0.1, y + 0.1, 0.0, 0.16, DARK, skip=("-z",))
    z = 0.18
    for layer in range(4):
        ins = 0.0 if layer % 2 == 0 else 0.05
        for k in range(5):
            y0 = -0.8 + ins + k * 0.32
            col = WOOD[int(h01(layer * 5 + k, 6) * 4) % 4]
            F.b2(mb, -2.5 + ins, 2.5 - ins, y0 + 0.01, y0 + 0.31 - (ins * 0.4 if k == 4 else 0.0), z, z + 0.33, col, skip=("-z",))
        z += 0.355
    for x in (-1.6, 1.6):
        F.beam(mb, (x, -0.79, 1.6 - 0.02), (x, 0.79, 1.6 - 0.02), 0.06, BLACK)


def block(mb):
    # 34 x 34 x 40: the half-built concrete frame on the skyline: slabs, columns, brick infill low down, bare rebar on top.
    H = 4.0
    floors = 9
    for f in range(floors):
        z = f * H
        col = CONC[f % 3]
        F.b2(mb, -17, 17, -17, 17, z + 3.55, z + 4.0, col)
        for x in (-15, -5, 5, 15):
            for y in (-15, -5, 5, 15):
                F.b2(mb, x - 0.45, x + 0.45, y - 0.45, y + 0.45, z, z + 3.55, CONC[(f + 1) % 3], skip=("-z", "+z"))
        if f < 3:
            # Brick infill on the long sides, windows left open between the bays.
            for x0, x1 in ((-14.55, -5.45), (5.45, 14.55)):
                for sy in (-1, 1):
                    F.b2(mb, x0, x1, sy * 15 - 0.15, sy * 15 + 0.15, z, z + 1.5, BRICK, skip=("-z", "-x", "+x"))
    for x in (-15, -5, 5, 15):
        for y in (-15, 15):
            for dx, dy in ((-0.25, -0.25), (0.25, 0.25)):
                F.b2(mb, x + dx - 0.03, x + dx + 0.03, y + dy - 0.03, y + dy + 0.03, 36.0, 40.0, "#8C3D24", skip=("-z",))


def cabin(mb):
    # 9 x 3 x 3.2: a site cabin on its skids.
    for x in (-3.5, 3.5):
        F.b2(mb, x - 0.2, x + 0.2, -1.5, 1.5, 0.0, 0.3, DARK, skip=("-z",))
    F.b2(mb, -4.5, 4.5, -1.45, 1.45, 0.3, 3.05, WHITE, skip=("-z",))
    F.b2(mb, -4.45, 4.45, -1.4, 1.4, 3.05, 3.2, STEEL, skip=("-z",))
    for x in (-3.0, 0.2, 3.0):
        mb.face([(x - 0.7, 1.465, 1.3), (x + 0.7, 1.465, 1.3), (x + 0.7, 1.465, 2.4), (x - 0.7, 1.465, 2.4)], "#3B4F60", hint=(0, 1, 0))
    mb.face([(-1.7, 1.465, 0.3), (-0.8, 1.465, 0.3), (-0.8, 1.465, 2.5), (-1.7, 1.465, 2.5)], ORANGE, hint=(0, 1, 0))
    mb.face([(-4.45, -1.465, 2.0), (4.45, -1.465, 2.0), (4.45, -1.465, 2.5), (-4.45, -1.465, 2.5)], ORANGE, hint=(0, -1, 0))


def mixer(mb):
    # 3 x 3 x 2.6: a cement mixer's stand and wheels; the turning drum is RedLightSiteDeckDrum.
    F.b2(mb, -1.5, 1.5, -0.3, 0.3, 0.7, 0.95, ORANGE)
    F.b2(mb, -0.25, 0.25, -1.5, 1.5, 0.96, 1.2, ORANGE)
    for sx in (-1, 1):
        F.b2(mb, sx * 0.9 - 0.1, sx * 0.9 + 0.1, -0.1, 0.1, 0.95, 2.6, DARK, skip=("-z",))
    for sx in (-1, 1):
        ring = 10
        pts = [(sx * 1.25, 0.5 * math.cos(2 * math.pi * i / ring), 0.5 + 0.5 * math.sin(2 * math.pi * i / ring)) for i in range(ring)]
        mb.face(pts, "#1A1A1C", hint=(sx, 0, 0))
        for i in range(ring):
            a, b = pts[i], pts[(i + 1) % ring]
            mb.face([a, b, (a[0] - sx * 0.25, b[1], b[2]), (a[0] - sx * 0.25, a[1], a[2])], "#1A1A1C", away=(sx * 1.1, 0, 0.5))
    F.b2(mb, -0.95, 0.95, -0.06, 0.06, 2.42, 2.56, DARK)


def drum(mb):
    # 2 x 2 x 2: the mixer's drum, about its own Z: spun in code.
    prof = [(0.45, 0.0), (1.0, 0.45), (1.0, 1.15), (0.5, 2.0)]
    F.revolve(mb, prof, 12, [ORANGE, ORANGE, AMBER], rot=0.0)
    ring = [(0.5 * math.cos(2 * math.pi * i / 12), 0.5 * math.sin(2 * math.pi * i / 12), 2.0) for i in range(12)]
    mb.face(ring, BLACK, hint=(0, 0, 1))
    ring = [(0.45 * math.cos(2 * math.pi * i / 12), 0.45 * math.sin(2 * math.pi * i / 12), 0.0) for i in range(12)]
    mb.face(ring, DARK, hint=(0, 0, -1))


def hoist(mb):
    # 3 x 3 x 3: the goods hoist's cage on the half-built block.
    F.b2(mb, -1.5, 1.5, -1.5, 1.5, 0.0, 0.2, DARK)
    F.b2(mb, -1.5, 1.5, -1.5, 1.5, 2.8, 3.0, ORANGE)
    for sx in (-1, 1):
        for sy in (-1, 1):
            F.b2(mb, sx * 1.4 - 0.08, sx * 1.4 + 0.08, sy * 1.4 - 0.08, sy * 1.4 + 0.08, 0.2, 2.8, AMBER, skip=("-z", "+z"))
    for sx in (-1, 1):
        for k in range(5):
            x = -1.0 + k * 0.5
            F.b2(mb, sx * 1.4 - 0.02, sx * 1.4 + 0.02, x - 0.02, x + 0.02, 0.2, 2.8, GALV, skip=("-z", "+z"))
            F.b2(mb, x - 0.02, x + 0.02, sx * 1.4 - 0.02, sx * 1.4 + 0.02, 0.2, 2.8, GALV, skip=("-z", "+z"))
    # Bags on the cage's floor.
    F.b2(mb, -0.9, 0.5, -0.8, 0.6, 0.2, 1.0, "#D8D1BE", skip=("-z",))


PARTS = [
    ("RedLightSiteDeckYard", yard, (520.0, 660.0, 1.07)),
    ("RedLightSiteDeckScaffold", scaffold, (24.0, 10.0, 3.0)),
    ("RedLightSiteDeckRamp", ramp, (24.0, 20.0, 3.0)),
    ("RedLightSiteDeckRail", rail, (0.4, 10.0, 1.2)),
    ("RedLightSiteDeckRampRail", ramp_rail, (0.4, 20.0, 4.2)),
    ("RedLightSiteDeckLoad", load, (3.0, 3.0, 2.0)),
    ("RedLightSiteDeckMast", mast, (6.0, 6.0, 44.0)),
    ("RedLightSiteDeckJib", jib, (4.0, 72.0, 7.0)),
    ("RedLightSiteDeckHook", hook, (2.0, 2.5, 1.6)),
    ("RedLightSiteDeckPost", post, (1.8, 1.8, 2.8)),
    ("RedLightSiteDeckStack", stack, (5.0, 1.6, 1.6)),
    ("RedLightSiteDeckBlock", block, (34.0, 34.0, 40.0)),
    ("RedLightSiteDeckCabin", cabin, (9.0, 3.0, 3.2)),
    ("RedLightSiteDeckMixer", mixer, (3.0, 3.0, 2.6)),
    ("RedLightSiteDeckDrum", drum, (2.0, 2.0, 2.0)),
    ("RedLightSiteDeckHoist", hoist, (3.0, 3.0, 3.0)),
]
TRI_MAX = {"RedLightSiteDeckYard": 9000, "RedLightSiteDeckBlock": 9000, "RedLightSiteDeckMast": 3000,
           "RedLightSiteDeckJib": 2500, "RedLightSiteDeckScaffold": 2500, "RedLightSiteDeckLoad": 1500}
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "RedLightSiteDeck.blend")
OUT_REPORT = os.path.join(HERE, "RedLightSiteDeck_report.json")


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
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
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "tris": tris,
                    "tris_ok": tris <= TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
