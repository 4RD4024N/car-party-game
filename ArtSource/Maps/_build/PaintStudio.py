# -*- coding: utf-8 -*-
# PaintStudio.py - BOYA SAVASI: Ressam Atolyesi (kod arenasi parcalari, FBX)
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/PaintStudio.py
# Out: Assets/_Game/Art/Resources/Party/PaintStudio*.fbx, ArtSource/Maps/PaintStudio.blend, ArtSource/Maps/_build/PaintStudio_report.json
#
# Dims (X, Y, Z) = Unity box (x, z, y). A Blender point (x, y, z) lands at Unity local (x, z, y) after ArenaKit.Dress.
#   PaintStudioTube / TubeBlue  3 x 10 x 2       a squeezed tube; low crimp at -Y, cap and the ramp's lip at +Y
#                                                (its top follows z = 0.2 (y + 5), the wedge collider in PaintStudioArena)
#   PaintStudioEasel            6 x 30 x 3       the bridge: slopes |y| 6..15 from 0 to 2.85, deck |y| < 6 at 2.85,
#                                                underside 2.55 (a car's 2.4 m room stays open under it), kerbs to 3.0
#   PaintStudioCanvas           19.2 x 6 x 26    the giant easel and its picture, straddling the bridge
#   PaintStudioBrush            1.6 x 1.2 x 13    hangs from its top end, sways in front of the picture
#   PaintStudioJar              6 x 6 x 10       a brush jar, for the board's corners
#   PaintStudioRim              1.2 x 12 x 1.4   canvas stretcher bar, no end caps (laid end to end at exactly 12 m)
#   PaintStudioFan              40 x 40 x 46     ceiling fan on its rod, turns about its middle
#   PaintStudioLoft             260 x 260 x 104  the room, every face inward; floor at z = 0
# Rules: no two faces in one plane overlapping; props have no bottom face.
import bpy, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "Party", "_build")))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, beam, revolve = F.b2, F.cyl, F.beam, F.revolve

OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Maps", "PaintStudio.blend")
OUT_REPORT = os.path.join(HERE, "PaintStudio_report.json")

C = {
    "plank": "#C48D55", "plank2": "#B07A45", "plank3": "#A06A3A", "plank4": "#997040", "dark": "#6E4A2A", "darker": "#4B3524",
    "cream": "#F0E6D0", "cream2": "#F4ECD8", "cream3": "#EBDDBE", "white": "#F2F2ED",
    "red": "#E63326", "red_d": "#A82A22", "yellow": "#FAD940", "blue": "#2F5E9E", "blue_l": "#8FB4D9", "green": "#3E8A48",
    "orange": "#F28C26", "pink": "#F0B8C0", "violet": "#7A4FC9", "teal": "#58A6B8",
    "silver": "#C9CDD2", "silver_d": "#8E949B", "steel": "#5A5F66", "ink": "#2A2A2E", "black": "#18181A",
    "brick": "#B5553C", "brick2": "#8F4230", "plaster": "#F0ECE0", "plaster2": "#D9C79E",
    "sky": "#A8D0FF", "sky2": "#8CBFE6", "light": "#FFF2BF", "water": "#79C3E8", "glass": "#BFEAFA",
    "floor": "#9E7A4C", "floor2": "#7A5A3C", "floor3": "#8A6A2E",
}


# ================================================================ the tube
def tube_top(y):
    return 0.2 * (y + 5.0)


def tube(mb, body, shade, band):
    arcs = 10
    # station: (y, half width, top height, colour of the span from the station before)
    st = [(-5.0, 1.46, 0.045, None), (-4.75, 1.46, tube_top(-4.75), C["silver"]), (-4.5, 1.46, tube_top(-4.5), C["silver_d"]),
          (-4.15, 1.46, tube_top(-4.15), C["silver"]), (-3.2, 1.46, tube_top(-3.2), shade), (-1.6, 1.46, tube_top(-1.6), body),
          (1.6, 1.46, tube_top(1.6), "label"), (3.5, 1.46, tube_top(3.5), body), (3.95, 1.26, tube_top(3.95), C["silver"]),
          (4.3, 0.96, tube_top(4.3), C["silver_d"]), (4.45, 0.86, tube_top(4.45), C["ink"]), (4.62, 0.9, tube_top(4.62), "rib"),
          (4.8, 0.9, tube_top(4.8), "rib"), (4.97, 0.86, 1.994, C["ink"])]

    def ring(w, z):
        pts = []
        for i in range(arcs + 1):
            a = math.pi * i / arcs
            ca, sa = math.cos(a), math.sin(a)
            pts.append((math.copysign(abs(ca) ** 0.42, ca) * w, (abs(sa) ** 0.42) * z if 0 < i < arcs else 0.0))
        return pts

    for k in range(1, len(st)):
        y0, w0, z0, _ = st[k - 1]
        y1, w1, z1, col = st[k]
        r0, r1 = ring(w0, z0), ring(w1, z1)
        for i in range(arcs):
            ma = math.pi * (i + 0.5) / arcs
            c = col
            if col == "label":
                c = C["cream"] if 3 <= i <= 6 else band
            elif col == "rib":
                c = C["ink"] if i % 2 else C["black"]
            mb.face([(r0[i][0], y0, r0[i][1]), (r1[i][0], y1, r1[i][1]), (r1[i + 1][0], y1, r1[i + 1][1]), (r0[i + 1][0], y0, r0[i + 1][1])],
                    c, hint=(math.cos(ma), 0, math.sin(ma)))
    mb.face([(p[0], 4.97, p[1]) for p in ring(0.86, 1.994)], C["black"], hint=(0, 1, 0))
    mb.face([(p[0], -5.0, p[1]) for p in ring(1.46, 0.045)], C["silver_d"], hint=(0, -1, 0))
    # A swatch of its colour on the label (its corners on the arc, 12 mm proud of the label's slope), a dab of paint
    # run down each flank.
    x = 0.5
    for y0, y1 in ((-0.9, 0.9),):
        pts = [(-x, y0, tube_top(y0) + 0.012), (x, y0, tube_top(y0) + 0.012), (x, y1, tube_top(y1) + 0.012), (-x, y1, tube_top(y1) + 0.012)]
        mb.face(pts, band, hint=(0, -0.2, 1))
    for s, y0, y1, h in ((1, 2.6, 3.3, 0.9), (1, 0.9, 1.3, 0.55), (-1, 2.2, 3.1, 0.8), (-1, -0.2, 0.3, 0.45)):
        xa, xb = (1.44, 1.5) if s > 0 else (-1.5, -1.44)
        b2(mb, xa, xb, y0, y1, 0.0, h, body, skip=("-z",))
    # The dollop squeezed out at the nozzle.
    b2(mb, -0.34, 0.34, 4.9, 5.0, 1.55, 2.0, body, skip=("-y",))
    b2(mb, -0.16, 0.16, 4.92, 5.0, 1.2, 1.55, body, skip=("-y", "+z"))


def tube_red(mb):
    tube(mb, C["red"], C["red_d"], C["orange"])


def tube_blue(mb):
    tube(mb, C["blue"], C["teal"], C["blue_l"])


# ================================================================ the bridge
DECK = 2.85
UNDER = 2.55
KERB = 0.15


def deck_z(y):
    return DECK if abs(y) <= 6.0 else DECK * (15.0 - abs(y)) / 9.0


def easel(mb):
    ys = [-15.0 + 1.5 * i for i in range(21)]
    strips = [-2.7, -1.35, 0.0, 1.35, 2.7]
    planks = [C["plank"], C["plank2"], C["plank3"], C["plank4"]]
    splats = {(3, 1): C["red"], (4, 1): C["red"], (9, 2): C["blue"], (10, 2): C["blue"], (13, 0): C["yellow"], (16, 3): C["green"], (17, 3): C["green"], (6, 3): C["orange"]}
    for r in range(20):
        y0, y1 = ys[r], ys[r + 1]
        z0, z1 = deck_z(y0), deck_z(y1)
        for s in range(4):
            col = splats.get((r, s), planks[(r * 3 + s * 5) % 4])
            xa, xb = strips[s], strips[s + 1]
            mb.face([(xa, y0, z0), (xb, y0, z0), (xb, y1, z1), (xa, y1, z1)], col, hint=(0, 0, 1))
        for side in (-1, 1):
            xi, xo = (2.7, 3.0) if side > 0 else (-2.7, -3.0)
            # The kerb: a ruler, marked every 1.5 m.
            tick = C["cream"] if r % 2 else C["ink"]
            mb.face([(xi, y0, z0 + KERB), (xo, y0, z0 + KERB), (xo, y1, z1 + KERB), (xi, y1, z1 + KERB)], tick, hint=(0, 0, 1))
            mb.face([(xi, y0, z0), (xi, y1, z1), (xi, y1, z1 + KERB), (xi, y0, z0 + KERB)], C["dark"], hint=(-side, 0, 0))
            low0 = 0.0 if abs(y0) > 6.0 or abs(y1) > 6.0 else UNDER
            mb.face([(xo, y0, low0), (xo, y1, low0), (xo, y1, z1 + KERB), (xo, y0, z0 + KERB)], planks[(r + 1) % 2 * 2 + (0 if side > 0 else 1)], hint=(side, 0, 0))
    for side in (-1, 1):
        for sy in (-1, 1):
            # The tips of the kerbs, the faces of the slopes under the deck.
            y = sy * 15.0
            xa, xb = (2.7, 3.0) if side > 0 else (-3.0, -2.7)
            mb.face([(xa, y, 0.0), (xb, y, 0.0), (xb, y, KERB), (xa, y, KERB)], C["dark"], hint=(0, sy, 0))
            # Easel pegs on the skirts: dark holes, a brass pin in every other.
            for n, py in enumerate((7.8, 10.2)):
                cx = side * 3.006
                cy = sy * py
                cz = deck_z(py) * 0.5
                pts = [(cx, cy + 0.3 * math.cos(math.pi * 2 * i / 6), cz + 0.3 * math.sin(math.pi * 2 * i / 6)) for i in range(6)]
                mb.face(pts, C["darker"] if n else C["steel"], hint=(side, 0, 0))
    for sy in (-1, 1):
        mb.face([(-3.0, sy * 6.0, 0.0), (3.0, sy * 6.0, 0.0), (3.0, sy * 6.0, UNDER), (-3.0, sy * 6.0, UNDER)], C["darker"], hint=(0, -sy, 0))
    mb.face([(-3.0, -6.0, UNDER), (3.0, -6.0, UNDER), (3.0, 6.0, UNDER), (-3.0, 6.0, UNDER)], C["dark"], hint=(0, 0, -1))
    # Under the deck: joists along it and the two trestles, an easel's legs, the feet leaning out.
    for x in (-2.75, -0.9, 0.9, 2.75):
        b2(mb, x - 0.12, x + 0.12, -5.9, 5.9, 2.42, UNDER - 0.004, C["darker"], skip=("+z", "-y", "+y"))
    for sy in (-1, 1):
        for x in (-2.75, 2.75):
            beam(mb, (x, sy * 5.68, 0.12), (x, sy * 4.5, 2.44), 0.38, C["dark"])
            b2(mb, x - 0.25, x + 0.25, sy * 5.62 - 0.34, sy * 5.62 + 0.34, 0.0, 0.14, C["darker"], skip=("-z",))
        b2(mb, -2.56, 2.56, sy * 4.5 - 0.14, sy * 4.5 + 0.14, 2.2, 2.42, C["plank4"])
    for x in (-2.75, 2.75):
        beam(mb, (x, -4.4, 2.3), (x, 4.4, 2.3), 0.18, C["dark"])
    # Paint run down the skirts, 6 mm proud.
    for side, py0, py1, zt, col in ((1, 6.3, 7.2, 2.0, C["red"]), (1, 11.0, 11.5, 0.9, C["blue"]), (-1, 8.6, 9.3, 1.6, C["yellow"]), (-1, 12.0, 12.4, 0.6, C["green"]),
                                    (1, -9.0, -8.4, 1.5, C["orange"]), (-1, -7.4, -6.9, 2.2, C["violet"])):
        x = side * 3.006
        mb.face([(x, py0, 0.02), (x, py1, 0.02), (x, py1, zt), (x, py0, zt)], col, hint=(side, 0, 0))


# ================================================================ the giant easel
def picture(i, j, nx, ny):
    u = (i + 0.5) / nx
    v = (j + 0.5) / ny
    d = math.hypot((u - 0.68) * nx / ny, v - 0.68)
    if d < 0.13:
        return C["yellow"] if d < 0.08 else C["light"]
    hill = 0.34 + 0.12 * math.sin(u * 7.0) + 0.05 * math.sin(u * 19.0)
    hill2 = 0.2 + 0.08 * math.sin(u * 5.0 + 2.0)
    if v < hill2:
        return C["green"]
    if v < hill:
        return C["violet"] if u < 0.45 else C["teal"]
    if v < 0.55:
        return C["orange"]
    if v < 0.72:
        return C["pink"] if (i + j) % 3 else C["orange"]
    return C["sky"] if (i + 2 * j) % 4 else C["sky2"]


def canvas(mb):
    # Two legs a side, in an A seen from the end; a bar on top and the tray under the picture. Feet on sledges.
    for sx in (-1, 1):
        x = sx * 9.0
        for sy in (-1, 1):
            beam(mb, (x, sy * 2.5, 0.3), (x, sy * 0.6, 25.5), 0.6, C["plank"] if sy > 0 else C["plank2"])
        b2(mb, x - 0.6, x + 0.6, -3.0, 3.0, 0.0, 0.6, C["dark"], skip=("-z",))
        b2(mb, x - 0.44, x + 0.44, -0.7, 0.7, 25.2, 26.0, C["darker"])
        # Stay between the two legs of an A.
        b2(mb, x - 0.2, x + 0.2, -1.92, 1.92, 7.0, 7.4, C["dark"])
    for sy in (-1, 1):
        b2(mb, -8.7, 8.7, sy * 0.6 - 0.2, sy * 0.6 + 0.2, 25.4, 25.8, C["plank3"])
    # The tray, with tubes and rags on it.
    b2(mb, -8.9, 8.9, -1.1, 1.1, 6.9, 7.3, C["plank4"], top=C["plank2"], skip=("+x", "-x"))
    for sy in (-1, 1):
        ya, yb = (1.04, 1.16) if sy > 0 else (-1.16, -1.04)
        b2(mb, -8.9, 8.9, ya, yb, 7.3, 7.62, C["dark"], skip=("-z", "+x", "-x"))
    for n, (x, col) in enumerate(((-7.0, C["red"]), (-5.4, C["yellow"]), (-3.9, C["blue"]), (3.6, C["green"]), (5.2, C["orange"]), (6.8, C["violet"]))):
        y = 0.72 * (1 if n % 2 else -1)
        b2(mb, x - 0.55, x + 0.55, y - 0.24, y + 0.24, 7.31, 7.72, col, skip=("-z",))
        b2(mb, x + 0.55, x + 0.8, y - 0.1, y + 0.1, 7.4, 7.62, C["silver"], skip=("-x",))
    # The picture itself: both sides, in tiles; the body has no faces under them.
    x0, x1, z0, z1, t = -8.2, 8.2, 7.8, 24.8, 0.3
    nx, ny = 16, 16
    for i in range(nx):
        for j in range(ny):
            xa, xb = x0 + (x1 - x0) * i / nx, x0 + (x1 - x0) * (i + 1) / nx
            za, zb = z0 + (z1 - z0) * j / ny, z0 + (z1 - z0) * (j + 1) / ny
            col = picture(i, j, nx, ny)
            mb.face([(xa, t, za), (xb, t, za), (xb, t, zb), (xa, t, zb)], col, hint=(0, 1, 0))
            mb.face([(xa, -t, za), (xb, -t, za), (xb, -t, zb), (xa, -t, zb)], picture(nx - 1 - i, j, nx, ny), hint=(0, -1, 0))
    # The frame round it: bars proud of the picture, the canvas's edge behind them.
    fr = 0.45
    for sy in (-1, 1):
        y0, y1 = (t, t + 0.14) if sy > 0 else (-t - 0.14, -t)
        b2(mb, x0 - fr, x1 + fr, y0, y1, z0 - fr, z0, C["plank"])
        b2(mb, x0 - fr, x1 + fr, y0, y1, z1, z1 + fr, C["plank"])
        b2(mb, x0 - fr, x0, y0, y1, z0, z1, C["plank2"], skip=("+z", "-z"))
        b2(mb, x1, x1 + fr, y0, y1, z0, z1, C["plank2"], skip=("+z", "-z"))
    # The edge of the canvas between the two frames.
    mb.face([(x0, -t, z1), (x1, -t, z1), (x1, t, z1), (x0, t, z1)], C["cream"], hint=(0, 0, 1))
    mb.face([(x0, -t, z0), (x1, -t, z0), (x1, t, z0), (x0, t, z0)], C["cream"], hint=(0, 0, -1))
    mb.face([(x0, -t, z0), (x0, t, z0), (x0, t, z1), (x0, -t, z1)], C["cream"], hint=(-1, 0, 0))
    mb.face([(x1, -t, z0), (x1, t, z0), (x1, t, z1), (x1, -t, z1)], C["cream"], hint=(1, 0, 0))
    # The pin the brush swings on.
    b2(mb, -0.22, 0.22, 0.44, 1.5, 24.95, 25.4, C["steel"])


def brush(mb):
    # Tip down (-z), hung from the top end: the handle, the ferrule, flat bristles loaded with paint.
    n = 8
    revolve(mb, [(0.34, 12.86), (0.0, 13.0)], n, [C["red_d"]])
    revolve(mb, [(0.4, 11.0), (0.34, 12.86)], n, [C["red"]])
    revolve(mb, [(0.52, 7.4), (0.4, 11.0)], n, [C["red"]])
    revolve(mb, [(0.6, 5.9), (0.52, 7.4)], n, [C["red_d"]])
    # Ferrule, then bristles: boxes, wider than deep.
    b2(mb, -0.78, 0.78, -0.42, 0.42, 4.9, 5.92, C["silver"], top=C["silver_d"])
    b2(mb, -0.8, 0.8, -0.44, 0.44, 5.2, 5.5, C["silver_d"], skip=("+z", "-z"))
    bands = [(3.6, C["cream3"], 0.72, 0.4), (2.2, C["plaster2"], 0.7, 0.38), (1.0, C["blue"], 0.62, 0.34), (0.0, C["teal"], 0.48, 0.24)]
    top = 4.9
    for z, col, w, dep in bands:
        b2(mb, -w, w, -dep, dep, z, top, col, skip=("+z",) if top < 4.9 else ())
        top = z


# ================================================================ the jar
def jar(mb):
    n = 16
    # Thick glass, cloudy water, a rim; brushes standing in it at a lean.
    revolve(mb, [(2.7, 0.0), (2.95, 0.2), (3.0, 0.5), (3.0, 5.4), (2.75, 5.7), (2.85, 5.95), (2.95, 6.0)], n,
            [C["sky2"], C["glass"], C["glass"], C["glass"], C["silver"], C["silver"]])
    revolve(mb, [(2.95, 6.0), (2.5, 6.02)], n, [C["silver"]])
    revolve(mb, [(2.5, 6.02), (2.5, 3.8)], n, [C["sky2"]])
    revolve(mb, [(2.5, 3.8), (0.0, 3.8)], n, [C["water"]])
    # Brushes (lean, a stick each, with a coloured grip, a ferrule, a tuft).
    for (bx, by, tx, ty, col, tip) in ((-1.0, -0.4, -2.5, -1.4, C["red"], C["cream3"]), (0.9, -0.8, 2.1, -2.2, C["yellow"], C["blue"]),
                                       (0.1, 1.1, 0.5, 2.4, C["green"], C["pink"]), (-0.5, 0.2, -0.9, 2.3, C["blue"], C["orange"])):
        beam(mb, (bx, by, 3.6), (tx, ty, 9.0), 0.34, col)
        mx, my = bx + (tx - bx) * 0.74, by + (ty - by) * 0.74
        beam(mb, (mx, my, 7.6), (tx + (tx - bx) * 0.07, ty + (ty - by) * 0.07, 9.4), 0.44, C["silver"])
        beam(mb, (tx + (tx - bx) * 0.07, ty + (ty - by) * 0.07, 9.4), (tx + (tx - bx) * 0.1, ty + (ty - by) * 0.1, 9.96), 0.6, tip)


# ================================================================ the rim
def rim(mb):
    y0, y1 = -6.0, 6.0
    n = 4
    for k in range(n):
        ya, yb = y0 + (y1 - y0) * k / n, y0 + (y1 - y0) * (k + 1) / n
        col = C["plank"] if k % 2 else C["plank2"]
        # Top bar (bevelled), wrapped canvas below it. No end caps.
        mb.face([(-0.42, ya, 1.4), (0.42, ya, 1.4), (0.42, yb, 1.4), (-0.42, yb, 1.4)], col, hint=(0, 0, 1))
        for s in (-1, 1):
            mb.face([(s * 0.42, ya, 1.4), (s * 0.59, ya, 1.22), (s * 0.59, yb, 1.22), (s * 0.42, yb, 1.4)], C["plank3"], hint=(s, 0, 1))
            mb.face([(s * 0.59, ya, 1.04), (s * 0.59, yb, 1.04), (s * 0.59, yb, 1.22), (s * 0.59, ya, 1.22)], C["plank4"], hint=(s, 0, 0))
            mb.face([(s * 0.59, ya, 0.0), (s * 0.59, yb, 0.0), (s * 0.59, yb, 1.04), (s * 0.59, ya, 1.04)], C["cream3"] if k % 2 else C["cream"], hint=(s, 0, 0))
            # The tacks holding the canvas.
            for j in range(2):
                ym = ya + (yb - ya) * (0.25 + 0.5 * j)
                xa, xb = (0.59, 0.6) if s > 0 else (-0.6, -0.59)
                b2(mb, xa, xb, ym - 0.09, ym + 0.09, 0.83, 1.0, C["steel"], skip=("-x" if s > 0 else "+x",))
    # A smear of paint on the wrapped canvas, one piece of the bar in two.
    for s, ya, yb, zt, col in ((1, -4.6, -3.4, 0.62, C["red"]), (1, 1.2, 2.0, 0.42, C["blue"]), (-1, -1.5, -0.4, 0.5, C["yellow"]), (-1, 3.6, 4.5, 0.7, C["green"])):
        x = s * 0.597
        mb.face([(x, ya, 0.1), (x, yb, 0.1), (x, yb, zt), (x, ya, zt)], col, hint=(s, 0, 0))


# ================================================================ the fan
def fan(mb):
    z = 2.0
    # Hub, rod, four blades: the bounds stay centred on the spin axis.
    revolve(mb, [(0.0, 0.0), (2.4, 0.4), (2.8, 1.8), (2.2, 3.2), (0.7, 3.8)], 12, [C["steel"], C["ink"], C["silver_d"], C["ink"]])
    revolve(mb, [(0.7, 3.8), (0.5, 46.0), (0.0, 46.0)], 8, [C["ink"], C["ink"]])
    for k in range(4):
        a = math.pi * 0.5 * k
        ca, sa = math.cos(a), math.sin(a)

        def P(u, v, h):
            return (u * ca - v * sa, u * sa + v * ca, h)
        mb.face([P(2.2, -1.2, z - 0.05), P(20.0, -2.4, z - 0.5), P(20.0, 2.4, z - 0.2), P(2.2, 1.2, z + 0.1)], C["plank"] if k % 2 else C["plank2"], hint=(0, 0, 1))
        mb.face([P(2.2, 1.2, z + 0.02), P(20.0, 2.4, z - 0.28), P(20.0, -2.4, z - 0.58), P(2.2, -1.2, z - 0.13)], C["plank3"], hint=(0, 0, -1))


# ================================================================ the room
R = 126.0


def wall_box(mb, T, u0, u1, d0, d1, z0, z1, col, skip=()):
    """A box in a wall's own terms (u along the wall, d out into the room from its inner face), any wall."""
    c = T((u0 + u1) / 2, (d0 + d1) / 2, (z0 + z1) / 2)
    sk = set(skip)
    us, ds, zs = (u0, u1), (d0, d1), (z0, z1)
    if "+z" not in sk:
        mb.face([T(u0, d0, z1), T(u1, d0, z1), T(u1, d1, z1), T(u0, d1, z1)], col, away=c)
    if "-z" not in sk:
        mb.face([T(u0, d0, z0), T(u1, d0, z0), T(u1, d1, z0), T(u0, d1, z0)], col, away=c)
    if "+d" not in sk:
        mb.face([T(u0, d1, z0), T(u1, d1, z0), T(u1, d1, z1), T(u0, d1, z1)], col, away=c)
    if "-d" not in sk:
        mb.face([T(u0, d0, z0), T(u1, d0, z0), T(u1, d0, z1), T(u0, d0, z1)], col, away=c)
    if "+u" not in sk:
        mb.face([T(u1, d0, z0), T(u1, d1, z0), T(u1, d1, z1), T(u1, d0, z1)], col, away=c)
    if "-u" not in sk:
        mb.face([T(u0, d0, z0), T(u0, d1, z0), T(u0, d1, z1), T(u0, d0, z1)], col, away=c)


def wall_rect(mb, T, u0, u1, d, z0, z1, col):
    room = T((u0 + u1) / 2, d + 5.0, (z0 + z1) / 2)
    at = T((u0 + u1) / 2, d - 5.0, (z0 + z1) / 2)
    mb.face([T(u0, d, z0), T(u1, d, z0), T(u1, d, z1), T(u0, d, z1)], col, hint=tuple(room[i] - at[i] for i in range(3)))


def loft(mb):
    # The floor: boards, seen far below and round the board. Bounds: exactly +-130 x +-130 x 0..104.
    for i in range(13):
        for j in range(13):
            x0, y0 = -130 + 20 * i, -130 + 20 * j
            mb.face([(x0, y0, 0.0), (x0 + 20, y0, 0.0), (x0 + 20, y0 + 20, 0.0), (x0, y0 + 20, 0.0)],
                    [C["floor"], C["floor2"], C["floor3"]][(i * 2 + j) % 3], hint=(0, 0, 1))
    walls = [lambda u, d, z: (u, R - d, z), lambda u, d, z: (-u, -R + d, z), lambda u, d, z: (R - d, -u, z), lambda u, d, z: (-R + d, u, z)]
    bay_n, bay = 5, 50.4
    for T in walls:
        for b in range(bay_n):
            u0 = -R + bay * b
            u1 = u0 + bay
            w0, w1 = u0 + 7.0, u1 - 7.0
            # Brick base, plaster head (tiled so a face is not one huge flat colour).
            for r in range(4):
                z0, z1 = 5.0 * r, 5.0 * (r + 1)
                wall_rect(mb, T, u0, u1, 0.0, z0, z1, C["brick"] if r % 2 else C["brick2"])
            wall_rect(mb, T, u0, u1, 0.0, 76.0, 92.0, C["plaster"])
            wall_rect(mb, T, u0, u1, 0.0, 92.0, 98.0, C["plaster2"])
            for s0, s1 in ((u0, w0), (w1, u1)):
                wall_rect(mb, T, s0, s1, 0.0, 20.0, 76.0, C["plaster"])
            # The window: panes set 1.5 m back, reveals, the sky bright above.
            nu, nz = 4, 6
            for i in range(nu):
                for j in range(nz):
                    ua, ub = w0 + (w1 - w0) * i / nu, w0 + (w1 - w0) * (i + 1) / nu
                    za, zb = 22.0 + 54.0 * j / nz, 22.0 + 54.0 * (j + 1) / nz
                    col = C["sky"] if j < 2 else (C["light"] if (j == 5 and i in (1, 2)) or (j == 4 and i == 1) else C["sky2"] if j < 3 else C["sky"])
                    wall_rect(mb, T, ua, ub, -1.5, za, zb, col)
            wall_rect(mb, T, w0, w1, 0.0, 20.0, 22.0, C["plaster2"])
            # Reveals and sill: inward faces of the opening.
            mb.face([T(w0, -1.5, 22.0), T(w1, -1.5, 22.0), T(w1, 0.0, 22.0), T(w0, 0.0, 22.0)], C["cream3"], hint=(0, 0, 1))
            mb.face([T(w0, -1.5, 76.0), T(w1, -1.5, 76.0), T(w1, 0.0, 76.0), T(w0, 0.0, 76.0)], C["plaster2"], hint=(0, 0, -1))
            for u in (w0, w1):
                mb.face([T(u, -1.5, 22.0), T(u, 0.0, 22.0), T(u, 0.0, 76.0), T(u, -1.5, 76.0)], C["plaster2"],
                        hint=tuple(((w0 + w1) / 2 - u) * v for v in _along(T)))
            # Glazing bars, in front of the panes.
            for i in range(1, nu):
                ua = w0 + (w1 - w0) * i / nu
                wall_box(mb, T, ua - 0.35, ua + 0.35, -1.5, -0.9, 22.0, 76.0, C["ink"], skip=("-d", "+z", "-z"))
            for j in range(1, nz):
                za = 22.0 + 54.0 * j / nz
                wall_box(mb, T, w0, w1, -1.4, -0.75, za - 0.35, za + 0.35, C["ink"], skip=("-d", "+u", "-u"))
    # Picture rail: a wooden band round the room at the head of the windows.
    for k, T in enumerate(walls):
        e = R if k < 2 else R - 1.2  # the east and west bars stop at the others, no shared corner
        wall_box(mb, T, -e, e, 0.0, 1.2, 76.0, 78.0, C["plank3"], skip=("-d", "+u", "-u"))
    # The ceiling, boarded with skylights, under trusses.
    n = 13
    for i in range(n):
        for j in range(n):
            x0, y0 = -130 + 20 * i, -130 + 20 * j
            sky = i in (3, 4, 8, 9) and j in (2, 3, 6, 7, 10)
            mb.face([(x0, y0, 104.0), (x0 + 20, y0, 104.0), (x0 + 20, y0 + 20, 104.0), (x0, y0 + 20, 104.0)],
                    C["light"] if sky else (C["plaster"] if (i + j) % 2 else C["cream3"]), hint=(0, 0, -1))
    # The room's head between the rail and the ceiling on the corners' side.
    for T in walls:
        wall_rect(mb, T, -R, R, 0.0, 98.0, 104.0, C["plaster2"])
    for y in (-90, -45, 0, 45, 90):
        b2(mb, -126.0, 126.0, y - 1.2, y + 1.2, 92.0, 94.6, C["dark"], skip=("+x", "-x"))
    for x in (-60, 60):
        b2(mb, x - 1.0, x + 1.0, -126.0, 126.0, 94.7, 97.0, C["darker"], skip=("+y", "-y"))
    # Along the north wall (T[0]): a shelf with cans, jars and books.
    T = walls[0]
    wall_box(mb, T, -96.0, -18.0, 0.0, 7.0, 18.4, 19.6, C["plank3"], skip=("-d", ))
    u = -94.0
    for k, (w, h, col) in enumerate(((5, 12, C["red"]), (4, 15, C["blue"]), (3, 10, C["cream"]), (6, 13, C["green"]), (4, 16, C["orange"]), (5, 11, C["violet"]),
                                      (3, 14, C["yellow"]), (7, 9, C["teal"]), (4, 15, C["red_d"]), (5, 13, C["pink"]), (6, 12, C["blue"]), (4, 10, C["cream"]))):
        wall_box(mb, T, u, u + w, 0.4, 5.8, 19.61, 19.61 + h, col, skip=("-d", "-z"))
        u += w + 1.0 if k % 3 else w + 2.6
    for x0, zt in ((-90.0, 18.4), (-24.0, 18.4)):
        wall_box(mb, T, x0, x0 + 3.0, 0.4, 6.0, 0.0, zt - 0.02, C["darker"], skip=("-d", "-z", "+z"))
    # Along the east wall (T[2]): stretched canvases leaning on it, big to small, and a tall ladder.
    T = walls[2]
    for (u0, u1, top, lean, col, col2) in ((-110.0, -74.0, 44.0, 10.0, C["cream"], C["blue_l"]), (-92.0, -62.0, 34.0, 12.0, C["cream2"], C["pink"]),
                                            (-70.0, -48.0, 26.0, 14.0, C["cream3"], C["orange"])):
        pts = (T(u0, lean, 0.0), T(u1, lean, 0.0), T(u1, 0.6, top), T(u0, 0.6, top))
        mb.face(list(pts), col, hint=_out(T))
        inset = 0.12
        um0, um1 = u0 + (u1 - u0) * inset, u1 - (u1 - u0) * inset
        z0, z1 = top * inset, top * (1 - inset)
        mb.face([T(um0, lean - (lean - 0.6) * inset + 0.2, z0), T(um1, lean - (lean - 0.6) * inset + 0.2, z0), T(um1, 0.6 + (lean - 0.6) * inset + 0.2, z1), T(um0, 0.6 + (lean - 0.6) * inset + 0.2, z1)], col2, hint=_out(T))
    for x in (34.0, 46.0):
        beam(mb, T(x, 12.0, 0.7), T(x, 0.8, 62.0), 1.0, C["plank"])
    for k in range(9):
        t = (k + 1) / 10.0
        d = 12.0 + (0.8 - 12.0) * t
        beam(mb, T(34.5, d, 62.0 * t), T(45.5, d, 62.0 * t), 0.7, C["plank3"])


def _along(T):
    a, b = T(1.0, 0.0, 0.0), T(0.0, 0.0, 0.0)
    return tuple(a[i] - b[i] for i in range(3))


def _out(T):
    a, b = T(0.0, 1.0, 0.0), T(0.0, 0.0, 0.0)
    return tuple(a[i] - b[i] for i in range(3))


# ================================================================ main
PARTS = [
    ("PaintStudioTube", tube_red, (3.0, 10.0, 2.0), 1500),
    ("PaintStudioTubeBlue", tube_blue, (3.0, 10.0, 2.0), 1500),
    ("PaintStudioEasel", easel, (6.0, 30.0, 3.0), 3000),
    ("PaintStudioCanvas", canvas, (19.2, 6.0, 26.0), 2500),
    ("PaintStudioBrush", brush, (1.6, 1.2, 13.0), 1000),
    ("PaintStudioJar", jar, (6.0, 6.0, 10.0), 1500),
    ("PaintStudioRim", rim, (1.2, 12.0, 1.4), 1000),
    ("PaintStudioFan", fan, (40.0, 40.0, 46.0), 800),
    ("PaintStudioLoft", loft, (260.0, 260.0, 104.0), 9000),
]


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
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    budget = {p[0]: p[3] for p in PARTS}
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw],
                    "raw_dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)],
                    "tris": tris, "tris_ok": tris <= budget[key], "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    for e in rep:
        print("PART", e["key"], e["raw"], e["raw_dev_pct"], e["tris"], e["tris_ok"], e["uv_in_cells"])


if __name__ == "__main__":
    main()
