# -*- coding: utf-8 -*-
# KingToy.py - KRAL ARABASI: "Oyuncak Odasi". A child's bedroom floor in warm evening lamplight.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/KingToy.py
# Writes Assets/_Game/Art/Resources/Party/KingToy*.fbx, ArtSource/Maps/KingToy.blend, ArtSource/Maps/_build/KingToy_report.json
#
# Blender (x, y, z) arrives in Unity as (x, z, height) through ArenaKit's half turn, so a part made at world numbers lands
# at world numbers. Nothing here has a bottom face where it stands on something; flats climb the ladder (+0.03, ...).
# The track's centre line is KingToyRig.Loop in C#: the same points, the same uniform closed Catmull-Rom.
import bpy, bmesh, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "KingToy.blend")
OUT_REPORT = os.path.join(HERE, "KingToy_report.json")

UP, DOWN = (0, 0, 1), (0, 0, -1)
RED, BLUE, YELLOW, GREEN, ORANGE, PINK = "#D62828", "#2A5FA8", "#FAD940", "#3E8A48", "#F28C26", "#F0B8C0"
CREAM, WHITE, TAN, TAN_L, DARK = "#E8E4D4", "#F2F2ED", "#D8C68A", "#E2CFA3", "#2A2A2A"
WOOD, WOOD_D, WOOD_L = "#9A5A3C", "#5E3419", "#B07A45"
GOLD, STEEL, NAVY = "#E0B030", "#8F979F", "#1E2E52"


def disc(cx, cy, r, n=10, rot=0.0):
    return [(cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]


def star(cx, cy, r, points=5, inner=0.42, rot=math.pi / 2):
    out = []
    for i in range(points * 2):
        k = r if i % 2 == 0 else r * inner
        a = rot + math.pi * i / points
        out.append((cx + k * math.cos(a), cy + k * math.sin(a)))
    return out


def flat(mb, pts, z, col, normal=UP):
    mb.face([(p[0], p[1], z) for p in pts], col, hint=normal)


def rect(x0, x1, y0, y1):
    return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]


def ellipsoid(mb, c, r, col, nlat=5, nlon=8):
    rings = []
    for i in range(1, nlat):
        a = math.pi * i / nlat - math.pi / 2
        rings.append([(c[0] + r[0] * math.cos(a) * math.cos(2 * math.pi * j / nlon),
                       c[1] + r[1] * math.cos(a) * math.sin(2 * math.pi * j / nlon),
                       c[2] + r[2] * math.sin(a)) for j in range(nlon)])
    bot, top = (c[0], c[1], c[2] - r[2]), (c[0], c[1], c[2] + r[2])
    for j in range(nlon):
        k = (j + 1) % nlon
        mb.face([bot, rings[0][k], rings[0][j]], col, away=c)
        mb.face([top, rings[-1][j], rings[-1][k]], col, away=c)
        for i in range(len(rings) - 1):
            mb.face([rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j]], col, away=c)


# ---------------------------------------------------------------- the floor: parquet, boards side by side over a dark bed
def floor(mb):
    rng = random.Random(3)
    woods = ["#B07A45", "#C48D55", "#A06A3A", "#9E7A4C", "#B07A45", "#997040"]
    X, Y = 62.0, 87.0
    board, seam = 3.0, 0.07
    x = -X
    while x < X - 1e-6:
        x1 = min(X, x + board)
        y = -Y - rng.uniform(0, 14)
        while y < Y:
            y1 = y + rng.uniform(18, 30)
            a, b = max(y, -Y), min(y1, Y)
            if b - a > 0.4:
                flat(mb, rect(x + seam / 2, x1 - seam / 2, a + seam / 2, b - seam / 2), 0.0, woods[rng.randrange(len(woods))])
            y = y1
        x = x1
    flat(mb, rect(-X, X, -Y, Y), -0.03, "#38261A")
    # the sides, down to the box's bottom (never seen, they give the model its metre of height)
    for s in (-1, 1):
        mb.face([(s * X, -Y, -1), (s * X, Y, -1), (s * X, Y, -0.03), (s * X, -Y, -0.03)], "#38261A", hint=(s, 0, 0))
        mb.face([(-X, s * Y, -1), (X, s * Y, -1), (X, s * Y, -0.03), (-X, s * Y, -0.03)], "#38261A", hint=(0, s, 0))


# ---------------------------------------------------------------- the room: walls seen from inside, a ceiling, no outsides
WX, WY, WZ = 60.6, 85.6, 44.0


def wall_pt(axis, s, off, u, z):
    """A point on a wall: axis 'x' is the wall at x = s * WX (u runs along y), 'y' the one at y = s * WY (u along x); off is inward."""
    return (s * (WX - off), u, z) if axis == "x" else (u, s * (WY - off), z)


def wall_n(axis, s):
    return (-s, 0, 0) if axis == "x" else (0, -s, 0)


def wall_q(mb, axis, s, off, u0, u1, z0, z1, col):
    mb.face([wall_pt(axis, s, off, u0, z0), wall_pt(axis, s, off, u1, z0), wall_pt(axis, s, off, u1, z1), wall_pt(axis, s, off, u0, z1)], col, hint=wall_n(axis, s))


def wall_poly(mb, axis, s, off, pts, col):
    mb.face([wall_pt(axis, s, off, u, z) for u, z in pts], col, hint=wall_n(axis, s))


def wall_band(mb, axis, s, off0, z0, off1, z1, half0, half1, col, normal):
    mb.face([wall_pt(axis, s, off0, -half0, z0), wall_pt(axis, s, off0, half0, z0), wall_pt(axis, s, off1, half1, z1), wall_pt(axis, s, off1, -half1, z1)], col, hint=normal)


def room(mb):
    paper, paper2, panel, base = "#4F7FB0", "#4C73B2", "#F0E6D0", "#F4ECD8"
    for axis, s in (("x", 1), ("x", -1), ("y", 1), ("y", -1)):
        half = WY if axis == "x" else WX
        inn = wall_n(axis, s)
        # skirting (its face is what a car meets: 2 cm in front of the colliders), a slope to the wainscot, a rail, then paper
        h0, h1, h2 = half - 0.58, half - 0.3, half - 0.5
        wall_q(mb, axis, s, 0.58, -h0, h0, 0.0, 2.6, base)
        wall_band(mb, axis, s, 0.58, 2.6, 0.3, 3.0, h0, h1, base, (inn[0], inn[1], 1))
        wall_q(mb, axis, s, 0.3, -h1, h1, 3.0, 13.0, panel)
        wall_band(mb, axis, s, 0.3, 13.0, 0.5, 13.0, h1, h2, WOOD_L, DOWN)
        wall_q(mb, axis, s, 0.5, -h2, h2, 13.0, 13.8, WOOD_L)
        wall_band(mb, axis, s, 0.5, 13.8, 0.0, 13.8, h2, half, WOOD_L, UP)
        # wallpaper: broad stripes side by side
        n = int(round(half * 2 / 6.0))
        for i in range(n):
            u0 = -half + 2 * half * i / n
            wall_q(mb, axis, s, 0.0, u0, u0 + 2 * half / n, 13.8, WZ, paper if i % 2 == 0 else paper2)
    flat(mb, rect(-WX, WX, -WY, WY), WZ, "#2F4468", DOWN)
    # glow-in-the-dark stars on the ceiling (apart: one rung is enough)
    rng = random.Random(11)
    placed = []
    while len(placed) < 40:
        x, y, r = rng.uniform(-54, 54), rng.uniform(-78, 78), rng.uniform(1.0, 2.2)
        if all(math.hypot(x - a, y - b) > r + c + 0.2 for a, b, c in placed):
            placed.append((x, y, r))
            flat(mb, star(x, y, r), WZ - 0.04, "#FFF2BF", DOWN)

    # ---- the window, on the +X wall: dusk outside. Panes on one rung, its frame in front, sun and hills between
    z0, z1, y0, y1 = 16.0, 39.0, -18.0, 18.0
    for a, b, c in ((z0, z0 + 5, "#FF731A"), (z0 + 5, z0 + 10, "#D64C6B"), (z0 + 10, z0 + 16, "#5A4A7A"), (z0 + 16, z1, "#24204F")):
        wall_q(mb, "x", 1, 0.03, y0, y1, a, b, c)
    wall_poly(mb, "x", 1, 0.06, disc(-6, z0 + 6.2, 3.6, 14), "#FFE27A")
    wall_poly(mb, "x", 1, 0.09, [(y0, z0), (y1, z0), (y1, z0 + 2.6), (9, z0 + 4.4), (2, z0 + 2.7), (-7, z0 + 3.4), (-13, z0 + 2.2), (y0, z0 + 3.4)], "#24204F")
    for u, z, r in ((-13, 35, 0.7), (-4, 37, 0.5), (6, 33.5, 0.8), (13, 36.5, 0.6), (9, 29.5, 0.45)):
        wall_poly(mb, "x", 1, 0.06, star(u, z, r), "#FFF2BF")
    fx, fb = WX - 0.75, WX - 0.15
    for a, b, c, d, sk in ((y0 - 1.0, y0, z0 - 1.7, z1 + 1.0, ("+x", "-z")), (y1, y1 + 1.0, z0 - 1.7, z1 + 1.0, ("+x", "-z")), (y0, y1, z1, z1 + 1.0, ("+x", "+y", "-y")), (y0, y1, z0 - 1.0, z0, ("+x", "+y", "-y", "-z"))):
        F.b2(mb, fx, fb, a, b, c, d, WHITE, skip=sk)
    F.b2(mb, fx - 0.5, fb, y0 - 2.0, y1 + 2.0, z0 - 1.7, z0 - 1.0, WHITE, skip=("+x", "+z"))
    F.b2(mb, fx + 0.15, fb, -0.35, 0.35, z0, z1, WHITE, skip=("+x", "+z", "-z"))
    F.b2(mb, fx + 0.2, fb, y0, -0.35, z0 + 11.2, z0 + 11.8, WHITE, skip=("+x", "-y", "+y"))
    F.b2(mb, fx + 0.2, fb, 0.35, y1, z0 + 11.2, z0 + 11.8, WHITE, skip=("+x", "+y", "-y"))
    # the curtain rod over it (the curtains are their own model, they sway)
    F.b2(mb, fx - 1.5, fb, -29.0, 29.0, z1 + 2.3, z1 + 2.9, WOOD_D, skip=("+x",))
    for s in (-1, 1):
        ellipsoid(mb, (fx - 1.25, s * 29.72, z1 + 2.6), (0.72, 0.72, 0.72), GOLD)

    # ---- the shelves on the -X wall, books and toys on them
    rng = random.Random(21)
    sx0, sx1 = -WX, -WX + 4.2
    for y0, y1, z in ((-52, -8, 22.0), (8, 52, 22.0), (-40, 40, 32.0)):
        F.b2(mb, sx0, sx1, y0, y1, z - 0.7, z, WOOD_L, skip=("-x",))
        for yb in (y0 + 3, y1 - 3):
            F.b2(mb, sx0, sx0 + 3, yb - 0.3, yb + 0.3, z - 3.0, z - 0.7, WOOD_D, skip=("-x", "+z"))
        mid = (y0 + y1) / 2
        y = y0 + 1.2
        while y < y1 - 3:
            w = rng.uniform(0.7, 1.4)
            if abs(y + w / 2 - mid) < 3.0:
                y = mid + 3.0  # room for the toy in the middle
                continue
            if rng.random() < 0.72:
                h = rng.uniform(3.0, 5.6)
                F.b2(mb, sx0 + 0.6, sx1 - rng.uniform(0.5, 1.0), y, y + w, z, z + h, rng.choice([RED, BLUE, YELLOW, GREEN, ORANGE, "#963028", NAVY, CREAM]), skip=("-z", "-x"))
                y += w + 0.04
            else:
                y += rng.uniform(1.0, 3.0)
        ellipsoid(mb, (sx0 + 2.2, mid, z + 1.7), (1.7, 1.7, 1.7), RED)
    # ---- the door on the +Z wall: frame, panels, a brass knob
    dx0, dx1 = 27.0, 48.0
    F.b2(mb, dx0, dx1, WY - 0.42, WY - 0.05, 3.0, 13.0, WOOD_L, skip=("+y", "-z", "+z"))
    F.b2(mb, dx0, dx1, WY - 0.3, WY - 0.05, 13.8, 34.0, WOOD_L, skip=("+y", "-z"))
    for a, b, c, d, off in ((dx0 + 3, dx1 - 3, 5.0, 11.5, 0.45), (dx0 + 3, dx1 - 3, 16.0, 23.0, 0.33), (dx0 + 3, dx1 - 3, 25.0, 31.5, 0.33)):
        wall_q(mb, "y", 1, off, a, b, c, d, "#C48D55")
    ellipsoid(mb, (dx1 - 2.4, WY - 1.0, 18.0), (0.9, 0.9, 0.9), GOLD)
    # ---- a paper chain of pennants along the -Z wall, over the castle
    for i in range(18):
        u = -48 + i * 5.6
        wall_poly(mb, "y", -1, 0.05, [(u - 2.2, 38.0), (u + 2.2, 38.0), (u, 33.6)], (RED, YELLOW, BLUE, GREEN, ORANGE)[i % 5])
    # ---- a star poster on the +Z wall, over the other castle
    wall_q(mb, "y", 1, 0.05, -18, 18, 28, 41, CREAM)
    wall_poly(mb, "y", 1, 0.09, star(0, 34.5, 5.2), RED)


# ---------------------------------------------------------------- the toy castle: the game's own footprint, in plastic
# x as in the world, y = world z - 72: the front wall on y = -10 (world 62), the side walls on x = +-20 to y = 13 (world 85).
def toy_wall(mb, x0, x1, y0, y1, team, along_y, ends=()):
    F.b2(mb, x0, x1, y0, y1, 0.0, 1.3, team, skip=("+z", "-z") + ends)
    F.b2(mb, x0, x1, y0, y1, 1.3, 6.4, CREAM, skip=("+z", "-z") + ends)
    F.b2(mb, x0 - 0.08, x1 + 0.08, y0 - 0.08, y1 + 0.08, 6.4, 7.0, YELLOW, top=CREAM)
    # crenels, alternately team and white, on the wall's top
    length = (y1 - y0) if along_y else (x1 - x0)
    n = max(1, int(length // 2.4))
    for i in range(n):
        a = i * length / n + 0.35
        b = (i + 1) * length / n - 0.35
        col = team if i % 2 == 0 else WHITE
        if along_y:
            F.b2(mb, x0 + 0.1, x1 - 0.1, y0 + a, y0 + b, 7.0, 8.2, col, skip=("-z",))
        else:
            F.b2(mb, x0 + a, x0 + b, y0 + 0.1, y1 - 0.1, 7.0, 8.2, col, skip=("-z",))


def toy_tower(mb, cx, cy, team, roof):
    R = 3.0
    ring = disc(cx, cy, R, 12)
    for z0, z1, c in ((0.0, 1.6, team), (1.6, 5.6, CREAM), (5.6, 6.6, YELLOW), (6.6, 10.4, CREAM), (10.4, 12.0, team)):
        for i in range(12):
            a, b = ring[i], ring[(i + 1) % 12]
            mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], c, away=(cx, cy, z0))
    F.cyl(mb, cx, cy, 12.0, 12.6, 3.6, 3.6, 12, WHITE)
    F.cyl(mb, cx, cy, 12.6, 21.0, 3.45, 0.0, 12, roof, bottom=False)
    F.beam(mb, (cx, cy, 20.4), (cx, cy, 24.0), 0.16, STEEL)
    for n in ((0, 1, 0), (0, -1, 0)):
        off = 0.015 * n[1]
        mb.face([(cx + 0.08, cy + off, 24.0), (cx + 2.2, cy + off, 23.2), (cx + 0.08, cy + off, 22.3)], roof, hint=n)
    # windows on the outward sides, just proud of the facets
    for a in (-90, -60, -120):
        r = math.radians(a + 15)
        ap = R * math.cos(math.radians(15)) + 0.012
        px, py = cx + ap * math.cos(r), cy + ap * math.sin(r)
        tx, ty = -math.sin(r) * 0.42, math.cos(r) * 0.42
        mb.face([(px - tx, py - ty, 7.4), (px + tx, py + ty, 7.4), (px + tx, py + ty, 9.6), (px - tx, py - ty, 9.6)], NAVY, hint=(math.cos(r), math.sin(r), 0))


def castle(team, roof):
    def build(mb):
        ya, yb = -10.75, -9.25
        for s in (-1, 1):
            xa, xb = sorted((s * 19.25, s * 20.75))
            toy_wall(mb, xa, xb, -7.0, 13.0, team, True)
            xa, xb = sorted((s * 8.0, s * 17.0))
            toy_wall(mb, xa, xb, ya, yb, team, False, ends=("+x", "-x"))
            toy_tower(mb, s * 20.0, -10.0, team, roof)
            # toy-brick marks on the front wall, away from the banners (world x +-10, 2 m wide)
            for x, z in ((12.8, 3.0), (15.2, 4.6), (13.4, 5.4), (15.6, 2.2)):
                mb.face([(s * x - 0.8, ya - 0.012, z - 0.35), (s * x + 0.8, ya - 0.012, z - 0.35), (s * x + 0.8, ya - 0.012, z + 0.35), (s * x - 0.8, ya - 0.012, z + 0.35)], "#C8B88C", hint=(0, -1, 0))
            # the gate posts, tall enough to carry the arch
            xa, xb = sorted((s * 7.0, s * 8.0))
            F.b2(mb, xa, xb, -11.05, -8.95, 0.0, 9.0, YELLOW, top=team, skip=("-z",))
        # the gate's arch over the way in: a beam, a shield, the portcullis's teeth up out of reach
        F.b2(mb, -7.0, 7.0, -10.9, -9.1, 8.0, 9.8, team, skip=("+x", "-x"))
        for i in range(7):
            x = -6 + i * 2.0
            F.b2(mb, x - 0.3, x + 0.3, -10.3, -9.7, 7.2, 8.0, STEEL, skip=("+z",))
            if i % 2 == 0:
                F.b2(mb, x - 0.6, x + 0.6, -10.6, -9.4, 9.8, 11.0, WHITE, skip=("-z",))
        mb.face([(p[0], -10.93, p[1]) for p in disc(0, 8.9, 0.75, 10)], YELLOW, hint=(0, -1, 0))
        # the yard's mat in the team's colour with a pale border, the drawbridge's boards before the gate
        mat = 0.04
        flat(mb, rect(-19.2, 19.2, -9.2, 13.0), mat, CREAM)
        flat(mb, rect(-17.6, 17.6, -7.6, 11.4), mat + 0.015, team)
        flat(mb, star(0, 3, 6.2), mat + 0.03, YELLOW)
        for i in range(5):
            flat(mb, rect(-6.8, 6.8, -13.4 + i * 0.84, -13.4 + i * 0.84 + 0.8), mat, WOOD_L if i % 2 == 0 else WOOD)
    return build


# ---------------------------------------------------------------- building blocks: 2 x 2 x 2, chamfered, a shape on each side
def block(col, shape_col, side_shape):
    def build(mb):
        r, c, t = 0.985, 0.13, 1.985
        # four sides, four chamfers; no bottom, it stands on something
        for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if sx:
                mb.face([(sx * r, -r + c, 0), (sx * r, r - c, 0), (sx * r, r - c, t - c), (sx * r, -r + c, t - c)], col, hint=(sx, 0, 0))
                mb.face([(sx * r, -r + c, t - c), (sx * r, r - c, t - c), (sx * (r - c), r - c, t), (sx * (r - c), -r + c, t)], col, hint=(sx, 0, 1))
            else:
                mb.face([(-r + c, sy * r, 0), (r - c, sy * r, 0), (r - c, sy * r, t - c), (-r + c, sy * r, t - c)], col, hint=(0, sy, 0))
                mb.face([(-r + c, sy * r, t - c), (r - c, sy * r, t - c), (r - c, sy * (r - c), t), (-r + c, sy * (r - c), t)], col, hint=(0, sy, 1))
        for sx in (-1, 1):
            for sy in (-1, 1):
                a, b = (sx * r, sy * (r - c)), (sx * (r - c), sy * r)
                mb.face([(a[0], a[1], 0), (b[0], b[1], 0), (b[0], b[1], t - c), (a[0], a[1], t - c)], shape_col, hint=(sx, sy, 0))
                mb.face([(a[0], a[1], t - c), (b[0], b[1], t - c), (sx * (r - c), sy * (r - c), t)], shape_col, hint=(sx, sy, 1))
        flat(mb, rect(-r + c, r - c, -r + c, r - c), t, col)
        flat(mb, disc(0, 0, 0.62, 10), 2.0, shape_col)
        # a raised shape on each side, out to the box's own face (x, y = +-1)
        pts = {"star": star(0, 0, 0.72), "disc": disc(0, 0, 0.62, 10), "tri": [(-0.66, -0.52), (0.66, -0.52), (0, 0.66)],
               "square": [(-0.55, -0.55), (0.55, -0.55), (0.55, 0.55), (-0.55, 0.55)]}[side_shape]
        for sx in (-1, 1):
            mb.face([(sx * 1.0, p[0], 1.0 + p[1]) for p in pts], shape_col, hint=(sx, 0, 0))
        for sy in (-1, 1):
            mb.face([(p[0], sy * 1.0, 1.0 + p[1]) for p in pts], shape_col, hint=(0, sy, 0))
    return build


def plank(mb):
    # a long bar for the arch, 11 x 2.4 x 1
    L, W, H = 5.5, 1.2, 1.0
    F.b2(mb, -L, L, -W, W, 0.0, H - 0.03, RED)
    flat(mb, rect(-L + 0.5, L - 0.5, -W + 0.3, W - 0.3), H, "#E63326")
    for s in (-1, 1):
        for x in (-3.3, 0.0, 3.3):
            mb.face([(x + p[0], s * (W + 0.012), 0.48 + p[1]) for p in star(0, 0, 0.42)], YELLOW, hint=(0, s, 0))


# ---------------------------------------------------------------- the train: 2 x 10 x 2, its front to +Y
def wheelset(mb, y, r=0.42, half=1.0):
    for s in (-1, 1):
        ring = [(y + r * math.cos(2 * math.pi * i / 10), r + r * math.sin(2 * math.pi * i / 10)) for i in range(10)]
        xo, xi = s * half, s * (half - 0.2)
        for i in range(10):
            a, b = ring[i], ring[(i + 1) % 10]
            mb.face([(xo, a[0], a[1]), (xo, b[0], b[1]), (xi, b[0], b[1]), (xi, a[0], a[1])], DARK, away=(s * half, y, r))
        mb.face([(xo, p[0], p[1]) for p in ring], RED, hint=(s, 0, 0))


def train(mb):
    F.b2(mb, -0.75, 0.75, -5.0, 4.2, 0.32, 0.61, "#26262E")
    for y in (-3.9, -1.6, 0.4, 2.3):
        wheelset(mb, y)
    # the boiler along Y, its bands
    F.cylY(mb, 0.0, 1.32, -0.75, 4.2, 0.68, 12, GREEN, cap=RED)
    for y in (0.2, 1.4, 3.6):
        F.cylY(mb, 0.0, 1.32, y, y + 0.14, 0.71, 12, GOLD, cap=GOLD)
    # the funnel (its top is the model's top) and the dome
    F.cyl(mb, 0.0, 3.0, 1.95, 2.0, 0.36, 0.42, 10, RED, bottom=False)
    F.cyl(mb, 0.0, 3.0, 1.9, 1.95, 0.22, 0.36, 10, DARK, bottom=False)
    F.cyl(mb, 0.0, 1.0, 1.9, 1.98, 0.36, 0.2, 10, GOLD, bottom=False)
    mb.face([(p[0], 4.22, p[1] + 1.32) for p in disc(0, 0, 0.3, 10)], "#FFE27A", hint=(0, 1, 0))
    # the cow-catcher, a wedge to the very front
    mb.face([(-0.9, 4.25, 0.62), (0.9, 4.25, 0.62), (0.9, 5.0, 0.02), (-0.9, 5.0, 0.02)], RED, hint=(0, 1, 1))
    for s in (-1, 1):
        mb.face([(s * 0.9, 4.25, 0.62), (s * 0.9, 5.0, 0.02), (s * 0.9, 4.25, 0.02)], RED, hint=(s, 0, 0))
    # the cab
    F.b2(mb, -0.97, 0.97, -3.0, -0.6, 0.62, 1.75, RED, skip=("-z", "+z"))
    F.b2(mb, -0.99, 0.99, -3.2, -0.4, 1.75, 1.95, YELLOW)
    for s in (-1, 1):
        mb.face([(s * 0.985, -2.4, 1.0), (s * 0.985, -1.2, 1.0), (s * 0.985, -1.2, 1.6), (s * 0.985, -2.4, 1.6)], NAVY, hint=(s, 0, 0))
    # the tender behind, coal on it
    F.b2(mb, -0.93, 0.93, -5.0, -3.05, 0.62, 1.35, BLUE, skip=("-z", "+y"))
    F.pprism(mb, [(-0.8, -4.85), (0.8, -4.85), (0.8, -3.45), (-0.8, -3.45)], 1.35, 1.6, DARK, bottom=False)


def wagon(col, cargo):
    def build(mb):
        F.b2(mb, -0.8, 0.8, -2.9, 2.9, 0.32, 0.59, "#26262E")
        for y in (-1.9, 1.9):
            wheelset(mb, y)
        # the sides, their top rims, the load's floor inside
        F.b2(mb, -0.97, 0.97, -2.8, 2.8, 0.6, 1.25, col, skip=("-z", "+z"))
        flat(mb, rect(-0.97, 0.97, -2.8, -2.55), 1.25, YELLOW)
        flat(mb, rect(-0.97, 0.97, 2.55, 2.8), 1.25, YELLOW)
        flat(mb, rect(-0.97, -0.8, -2.55, 2.55), 1.25, YELLOW)
        flat(mb, rect(0.8, 0.97, -2.55, 2.55), 1.25, YELLOW)
        flat(mb, rect(-0.8, 0.8, -2.55, 2.55), 1.0, DARK)
        for x in (-0.8, 0.8):
            mb.face([(x, -2.55, 1.0), (x, 2.55, 1.0), (x, 2.55, 1.25), (x, -2.55, 1.25)], col, hint=(-x, 0, 0))
        for y in (-2.55, 2.55):
            mb.face([(-0.8, y, 1.0), (0.8, y, 1.0), (0.8, y, 1.25), (-0.8, y, 1.25)], col, hint=(0, -y, 0))
        # the buffers, out to the box's length
        for s in (-1, 1):
            F.b2(mb, -0.3, 0.3, min(s * 2.8, s * 3.0), max(s * 2.8, s * 3.0), 0.75, 1.05, STEEL, skip=("+y" if s < 0 else "-y",))
        # the load: toy blocks, turned, none touching; the tallest is the box's top
        for i, (x, y, r, h, c) in enumerate(cargo):
            ang = 0.3 + i * 0.5
            pts = [(x + r * math.cos(ang + k * math.pi / 2), y + r * math.sin(ang + k * math.pi / 2)) for k in range(4)]
            F.pprism(mb, pts, 1.0, 1.0 + h, c, bottom=False)
    return build


# ---------------------------------------------------------------- the track: the figure of eight, one mesh
# Each lobe: straight out of the crossing under the bed, tangent onto an ellipse round the rug (centre x 37, 17 x 22 m), straight back.
LOOP = [(0.0, 0.0), (5.84, 3.91), (11.68, 7.82), (17.51, 11.72), (23.35, 15.63), (29.19, 19.54), (35.21, 21.88), (41.62, 21.17), (47.08, 17.71), (50.98, 12.52), (53.26, 6.44), (54.0, 0.0), (53.26, -6.44), (50.98, -12.52), (47.08, -17.71), (41.62, -21.17), (35.21, -21.88), (29.19, -19.54), (23.35, -15.63), (17.51, -11.72), (11.68, -7.82), (5.84, -3.91), (0.0, 0.0), (-5.84, 3.91), (-11.68, 7.82), (-17.51, 11.72), (-23.35, 15.63), (-29.19, 19.54), (-35.21, 21.88), (-41.62, 21.17), (-47.08, 17.71), (-50.98, 12.52), (-53.26, 6.44), (-54.0, 0.0), (-53.26, -6.44), (-50.98, -12.52), (-47.08, -17.71), (-41.62, -21.17), (-35.21, -21.88), (-29.19, -19.54), (-23.35, -15.63), (-17.51, -11.72), (-11.68, -7.82), (-5.84, -3.91)]
PER_SPAN = 8


def catmull(p0, p1, p2, p3, t):
    t2, t3 = t * t, t * t * t
    return tuple(0.5 * (2 * p1[k] + (p2[k] - p0[k]) * t + (2 * p0[k] - 5 * p1[k] + 4 * p2[k] - p3[k]) * t2 + (3 * p1[k] - p0[k] - 3 * p2[k] + p3[k]) * t3) for k in (0, 1))


def centre_line():
    n = len(LOOP)
    pts = []
    for i in range(n):
        for j in range(PER_SPAN):
            pts.append(catmull(LOOP[(i - 1) % n], LOOP[i], LOOP[(i + 1) % n], LOOP[(i + 2) % n], j / PER_SPAN))
    return pts


# Low: cars drive over them with no collider, the tyres must not sink out of sight. The train rides at RAIL_Z (KingToyRig).
RAIL_GAUGE, SLEEPER, SLEEP_Z, RAIL_Z = 0.75, 1.5, 0.06, 0.14


def track(mb):
    pts = centre_line()
    n = len(pts)
    # The eight crosses itself under the bed: the second pass through the middle lies on a rung 15 mm over the first, from
    # far end to far end (the two strands change rung out at the far ends, where they meet nothing).
    right = LOOP.index((54.0, 0.0)) * PER_SPAN
    left = LOOP.index((-54.0, 0.0)) * PER_SPAN

    def lift(i):
        return 0.0 if right <= i % n < left else 0.015

    def tangent(i):
        a, b = pts[(i - 1) % n], pts[(i + 1) % n]
        dx, dy = b[0] - a[0], b[1] - a[1]
        d = math.hypot(dx, dy)
        return dx / d, dy / d

    w = 0.14
    for side in (-1, 1):
        for i in range(n):
            j = (i + 1) % n
            z = lift(i)
            t0, t1 = tangent(i), tangent(j)
            n0, n1 = (-t0[1], t0[0]), (-t1[1], t1[0])
            c0 = (pts[i][0] + n0[0] * side * RAIL_GAUGE, pts[i][1] + n0[1] * side * RAIL_GAUGE)
            c1 = (pts[j][0] + n1[0] * side * RAIL_GAUGE, pts[j][1] + n1[1] * side * RAIL_GAUGE)
            a = (c0[0] - n0[0] * w / 2, c0[1] - n0[1] * w / 2)
            b = (c0[0] + n0[0] * w / 2, c0[1] + n0[1] * w / 2)
            c = (c1[0] + n1[0] * w / 2, c1[1] + n1[1] * w / 2)
            d = (c1[0] - n1[0] * w / 2, c1[1] - n1[1] * w / 2)
            zt, zb = RAIL_Z + z, SLEEP_Z + z
            mb.face([(a[0], a[1], zt), (b[0], b[1], zt), (c[0], c[1], zt), (d[0], d[1], zt)], "#C9CDD2", hint=UP)
            mb.face([(a[0], a[1], zb), (d[0], d[1], zb), (d[0], d[1], zt), (a[0], a[1], zt)], "#6B7380", hint=(-n0[0], -n0[1], 0))
            mb.face([(b[0], b[1], zb), (c[0], c[1], zb), (c[0], c[1], zt), (b[0], b[1], zt)], "#6B7380", hint=(n0[0], n0[1], 0))
    # sleepers every 2 m; the same rung as the rails they carry
    s, next_at = 0.0, 1.0
    for i in range(n):
        p, q = pts[i], pts[(i + 1) % n]
        seg = math.hypot(q[0] - p[0], q[1] - p[1])
        while next_at <= s + seg:
            u = (next_at - s) / seg
            cx, cy = p[0] + (q[0] - p[0]) * u, p[1] + (q[1] - p[1]) * u
            t = ((q[0] - p[0]) / seg, (q[1] - p[1]) / seg)
            nn = (-t[1], t[0])
            corners = [(cx + nn[0] * a + t[0] * b, cy + nn[1] * a + t[1] * b) for a, b in ((-SLEEPER, -0.22), (SLEEPER, -0.22), (SLEEPER, 0.22), (-SLEEPER, 0.22))]
            F.pprism(mb, corners, 0.0, SLEEP_Z + lift(i), "#7A5A3C" if int(next_at / 2) % 2 == 0 else "#6B4A2E", bottom=False)
            next_at += 2.0
        s += seg


# ---------------------------------------------------------------- the rug: raised edges, a medallion
RUG_X, RUG_Y = 10.5, 10.0


def rug(mb):
    def ring(ins, z):
        return [(-RUG_X + ins, -RUG_Y + ins, z), (RUG_X - ins, -RUG_Y + ins, z), (RUG_X - ins, RUG_Y - ins, z), (-RUG_X + ins, RUG_Y - ins, z)]

    def lerp(u, v, t):
        return (u[0] + (v[0] - u[0]) * t, u[1] + (v[1] - u[1]) * t, u[2] + (v[2] - u[2]) * t)

    # the rim: up from the floor to 0.25 m at 0.75 in, down to the inside at 1.5 in (the colliders' capsules follow it)
    profile = [(0.0, 0.0), (0.3, 0.17), (0.75, 0.25), (1.2, 0.17), (1.5, 0.05)]
    for k in range(4):
        for m in range(len(profile) - 1):
            a0, a1 = ring(profile[m][0], profile[m][1]), ring(profile[m + 1][0], profile[m + 1][1])
            p0, p1, q1, q0 = a0[k], a0[(k + 1) % 4], a1[(k + 1) % 4], a1[k]
            segs = 8
            for i in range(segs):
                t0, t1 = i / segs, (i + 1) / segs
                col = RED if i % 2 == 0 else (GOLD if m in (1, 2) else "#963028")
                mb.face([lerp(p0, p1, t0), lerp(p0, p1, t1), lerp(q0, q1, t1), lerp(q0, q1, t0)], col, hint=UP)
    i0, i1 = RUG_X - 1.5, RUG_Y - 1.5
    flat(mb, rect(-i0, i0, -i1, i1), 0.05, "#D8C68A")
    flat(mb, rect(-i0 + 0.8, i0 - 0.8, -i1 + 0.8, i1 - 0.8), 0.065, NAVY)
    flat(mb, rect(-i0 + 1.3, i0 - 1.3, -i1 + 1.3, i1 - 1.3), 0.08, "#963028")
    flat(mb, [(0, 6.2), (6.2, 0), (0, -6.2), (-6.2, 0)], 0.095, "#D8C68A")
    flat(mb, [(0, 5.1), (5.1, 0), (0, -5.1), (-5.1, 0)], 0.11, BLUE)
    flat(mb, star(0, 0, 3.8, 8, 0.55), 0.125, YELLOW)
    flat(mb, disc(0, 0, 1.15, 12), 0.14, RED)
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * 5.6, sy * 5.2
            flat(mb, [(cx, cy + 0.9), (cx + 0.9, cy), (cx, cy - 0.9), (cx - 0.9, cy)], 0.095, YELLOW)


# ---------------------------------------------------------------- the bed: 24 x 30 x 8; 5.4 m to drive under
# The head at +Y. Legs on the corners only: the field's road runs clear through under it.
def bed(mb):
    under, frame_top = 5.6, 6.2
    for sx in (-1, 1):
        for sy in (-1, 1):
            F.revolve(mb, [(0.62, 0.0), (0.7, 0.5), (0.5, 1.4), (0.42, 3.0), (0.56, 4.2), (0.7, 5.4)], 8,
                      [WOOD_D, WOOD, WOOD, WOOD, WOOD], rot=0.39, cx=sx * 10.5, cy=sy * 13.5)
    # the frame's rails (their underside the deck), slats under them, down to the leg tops
    fx, fy = 11.8, 14.2
    F.b2(mb, -fx, fx, -fy, fy, under, frame_top, WOOD, skip=("+z", "+y", "-y"), bot="#4B3524")
    for i in range(9):
        y = -12.0 + i * 3.0
        F.b2(mb, -fx + 0.6, fx - 0.6, y - 0.5, y + 0.5, 5.4, under - 0.004, "#6E4330", skip=("+z",))
    # the mattress, the duvet over its foot end, hanging down the sides, stars on it
    F.b2(mb, -fx + 0.1, fx - 0.1, 3.0, fy - 0.1, frame_top, 7.0, WHITE, skip=("-z", "-y"))
    F.b2(mb, -12.0, 12.0, -14.15, 3.0, 5.2, 7.3, "#3A66C8")
    for x, y in ((-7, -9), (0, -11), (7, -8), (-3.5, -3.5), (4.5, -2.5), (-8, 0.8), (8, 1.0)):
        flat(mb, star(x, y, 1.7), 7.32, YELLOW)
    # the sheet folded back over the duvet's head end
    F.b2(mb, -11.99, 11.99, 2.9, 4.4, 7.0, 7.4, WHITE, skip=("-z",), top=WHITE)
    # pillows, a small plush rabbit keeping the bed
    for x, c in ((-5.4, PINK), (5.4, "#EFEFEA")):
        F.cyl(mb, x, 10.4, 7.0, 7.5, 4.2, 3.7, 10, c, bottom=False)
    ellipsoid(mb, (0.0, 6.6, 7.45), (1.0, 0.9, 0.46), "#E8E4D4", 4, 8)
    # headboard and footboard: panels above the driving height, on the corner legs
    F.b2(mb, -fx, fx, 14.2, 14.985, 5.4, 7.75, "#6E4330", skip=("+z",))
    F.b2(mb, -12.0, 12.0, 14.1, 14.985, 7.75, 8.0, WOOD_L)
    F.b2(mb, -fx, fx, -14.985, -14.2, 5.4, 7.0, "#6E4330", skip=("+z",))
    F.b2(mb, -12.0, 12.0, -14.985, -14.16, 7.0, 7.3, WOOD_L)
    mb.face([(p[0], 15.0, p[1]) for p in star(0, 6.6, 0.75)], RED, hint=(0, 1, 0))
    mb.face([(p[0], 14.188, p[1]) for p in star(0, 7.3, 0.35)], RED, hint=(0, -1, 0))
    mb.face([(p[0], -15.0, p[1]) for p in star(0, 6.2, 0.6)], RED, hint=(0, -1, 0))


# ---------------------------------------------------------------- a tall floor lamp: warm shade, a heavy foot
def lamp(mb):
    brass, brass2, shade, glow, bulb = "#B58A20", "#D9B226", "#F3E3A0", "#FFE27A", "#FFF2BF"
    F.revolve(mb, [(3.0, 0.0), (3.0, 0.5), (2.5, 0.9), (1.0, 1.3), (0.5, 1.8), (0.42, 3.0)], 16, [brass, brass2, brass, brass2, brass])
    F.cyl(mb, 0, 0, 3.0, 26.0, 0.42, 0.34, 10, brass2, bottom=False)
    F.revolve(mb, [(8.0, 25.5), (8.0, 25.8), (4.2, 35.0), (0.0, 35.6)], 16, [GOLD, shade, GOLD])
    F.revolve(mb, [(0.0, 34.0), (4.0, 34.0), (7.8, 25.8)], 16, [glow, glow])
    ellipsoid(mb, (0, 0, 27.0), (2.0, 2.0, 2.4), bulb, 5, 10)


# ---------------------------------------------------------------- a sitting teddy bear, facing +Y
def teddy(mb):
    fur, fur2, muzzle, bow = TAN, "#C8B88C", "#FADBBD", RED
    ellipsoid(mb, (0, 0, 3.4), (3.4, 3.0, 3.4), fur, 6, 12)
    ellipsoid(mb, (0, 1.2, 3.1), (2.1, 2.05, 2.2), TAN_L, 5, 10)
    ellipsoid(mb, (0, 0.4, 8.2), (2.7, 2.5, 2.5), fur, 6, 12)
    ellipsoid(mb, (0, 2.5, 7.8), (1.15, 1.0, 0.85), muzzle, 4, 10)
    ellipsoid(mb, (0, 3.42, 8.1), (0.42, 0.28, 0.3), DARK, 3, 8)
    for s in (-1, 1):
        ellipsoid(mb, (s * 2.1, 0.2, 10.2), (0.85, 0.5, 0.8), fur2, 4, 8)
        ellipsoid(mb, (s * 1.05, 2.45, 8.9), (0.3, 0.2, 0.3), DARK, 3, 6)
        ellipsoid(mb, (s * 3.3, 1.2, 4.4), (1.05, 1.5, 1.05), fur2, 4, 8)
        ellipsoid(mb, (s * 2.4, 2.4, 1.05), (1.25, 1.6, 1.05), fur2, 4, 8)
        ellipsoid(mb, (s * 2.4, 3.9, 1.2), (0.75, 0.2, 0.75), muzzle, 3, 8)
        mb.face([(s * 0.1, 2.9, 5.9), (s * 1.6, 2.75, 6.45), (s * 1.6, 2.75, 5.35)], bow, hint=(0, 1, 0))
    ellipsoid(mb, (0, 2.92, 5.9), (0.35, 0.16, 0.35), bow, 3, 6)


# ---------------------------------------------------------------- picture books in a pile
def books(mb):
    z = 0.0
    for w, l, t, c, off in ((9.8, 13.6, 1.4, RED, 0.0), (8.8, 12.4, 1.2, BLUE, 0.2), (8.8, 11.8, 1.4, YELLOW, -0.4), (7.2, 10.4, 1.0, GREEN, 0.5), (6.6, 9.2, 1.0, ORANGE, -0.3)):
        F.b2(mb, -w / 2 + off, w / 2 + off, -l / 2, l / 2, z, z + t, c, skip=("-z",))
        # the pages, pale, on its long edge
        x = w / 2 + off + 0.012
        mb.face([(x, -l / 2 + 0.1, z + 0.14), (x, l / 2 - 0.1, z + 0.14), (x, l / 2 - 0.1, z + t - 0.14), (x, -l / 2 + 0.1, z + t - 0.14)], WHITE, hint=(1, 0, 0))
        z += t + 0.01
    flat(mb, star(-0.3, 0.0, 2.2), z - 0.01 + 0.012, WHITE)


# ---------------------------------------------------------------- a spinning top (spins about Z)
def top_toy(mb):
    F.revolve(mb, [(0.0, 0.0), (0.5, 0.5), (2.5, 2.0), (2.5, 2.5), (1.3, 3.1), (0.3, 3.4), (0.22, 5.0), (0.0, 5.0)], 12,
              [DARK, RED, YELLOW, BLUE, RED, GOLD, GOLD])


# ---------------------------------------------------------------- the mobile over the bed: spins about Z, moon and stars
def mobile(mb):
    wire = "#C9CDD2"
    F.beam(mb, (0, 0, 22.0), (0, 0, 13.9), 0.2, wire)
    F.cyl(mb, 0, 0, 13.2, 14.0, 1.2, 0.3, 8, RED)
    drop = 5.5
    for x, y, c, kind in ((13.0, 0.0, YELLOW, "star"), (-13.0, 0.0, "#BFEAFA", "moon"), (0.0, 13.0, RED, "planet"), (0.0, -13.0, "#7A4FC9", "planet")):
        F.beam(mb, (0, 0, 13.6), (x, y, 12.6), 0.22 if x + y > 0 else 0.26, wire)
        F.beam(mb, (x, y, 12.6), (x, y, drop), 0.08, wire)
        if kind == "star":
            for s in (-1, 1):
                mb.face([(x + p[0], y + s * 0.2, p[1]) for p in star(0, drop - 2.7, 2.7)], c, hint=(0, s, 0))
        elif kind == "moon":
            # a crescent: the outer arc, the inner one between the same two tips, each quad between them
            tip = 2.7 * math.cos(math.radians(100))
            for s in (-1, 1):
                for i in range(8):
                    a0, a1 = math.radians(-100 + i * 25), math.radians(-100 + (i + 1) * 25)
                    o0, o1 = (2.7 * math.cos(a0), 2.7 * math.sin(a0)), (2.7 * math.cos(a1), 2.7 * math.sin(a1))
                    n0, n1 = (tip + (o0[0] - tip) * 0.42, o0[1]), (tip + (o1[0] - tip) * 0.42, o1[1])
                    mb.face([(x + q[0], y + s * 0.2, drop - 2.7 + q[1]) for q in (o0, o1, n1, n0)], c, hint=(0, s, 0))
        else:
            ellipsoid(mb, (x, y, drop - 2.0), (2.0, 2.0, 2.0), c, 5, 10)
            F.cyl(mb, x, y, drop - 2.04, drop - 1.96, 3.1, 3.1, 12, "#F2F2ED")
    for x, y, c in ((9, 9, ORANGE), (-9, 9, "#79C3E8"), (9, -9, "#79C3E8"), (-9, -9, ORANGE)):
        F.beam(mb, (x * 0.05, y * 0.05, 13.5), (x, y, 12.9), 0.14, wire)
        F.beam(mb, (x, y, 12.9), (x, y, 8.4), 0.06, wire)
        for s in (-1, 1):
            mb.face([(x + p[0] * (1 if s > 0 else 1), y + s * 0.12, p[1]) for p in star(0, 7.1, 1.3)], c, hint=(0, s, 0))


# ---------------------------------------------------------------- a curtain: pleats, seen from -X, its top at z = 26
def curtain(mb):
    W, H, n = 11.0, 26.0, 10
    for i in range(n):
        y0, y1 = -W / 2 + i * W / n, -W / 2 + (i + 1) * W / n
        x0, x1 = (0.0, -1.0) if i % 2 == 0 else (-1.0, 0.0)
        # a gold band near the hem, proud of the cloth; the cloth above and below it
        col = "#A82A22" if i % 2 == 0 else "#C8403A"
        for z0, z1, c in ((0.0, 2.0, col), (2.0, 3.0, GOLD), (3.0, H, col)):
            mb.face([(x0, y0, z0), (x1, y1, z0), (x1, y1, z1), (x0, y0, z1)], c, hint=(-1, 0, 0))


# ---------------------------------------------------------------- a puff of steam
def puff(mb):
    ellipsoid(mb, (0, 0, 0), (0.5, 0.5, 0.5), "#EFEFEA", 4, 7)


PARTS = [
    ("KingToyFloor", floor, (124, 174, 1)),
    ("KingToyRoom", room, None),
    ("KingToyCastleRed", castle(RED, RED), None),
    ("KingToyCastleBlue", castle(BLUE, BLUE), None),
    ("KingToyBlockRed", block(RED, YELLOW, "star"), (2, 2, 2)),
    ("KingToyBlockBlue", block(BLUE, WHITE, "disc"), (2, 2, 2)),
    ("KingToyBlockYellow", block(YELLOW, RED, "tri"), (2, 2, 2)),
    ("KingToyBlockGreen", block(GREEN, YELLOW, "square"), (2, 2, 2)),
    ("KingToyPlank", plank, None),
    ("KingToyTrain", train, (2, 10, 2)),
    ("KingToyWagonA", wagon(ORANGE, [(0.0, -1.3, 0.62, 0.9, RED), (0.0, 1.3, 0.55, 0.7, YELLOW)]), (2, 6, 1.9)),
    ("KingToyWagonB", wagon("#7A4FC9", [(0.0, -1.3, 0.55, 0.7, GREEN), (0.0, 1.3, 0.62, 0.9, BLUE)]), (2, 6, 1.9)),
    ("KingToyTrack", track, None),
    ("KingToyBed", bed, (24, 30, 8)),
    ("KingToyRug", rug, (21, 20, 0.25)),
    ("KingToyLamp", lamp, None),
    ("KingToyTeddy", teddy, None),
    ("KingToyBooks", books, None),
    ("KingToyTop", top_toy, None),
    ("KingToyMobile", mobile, None),
    ("KingToyCurtain", curtain, (1.0, 11, 26)),
    ("KingToyPuff", puff, (1, 1, 1)),
]


def triangulate(ob):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    bm.to_mesh(ob.data)
    bm.free()


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        triangulate(ob)
        if dims is None:
            me = ob.data
            dims = tuple(max(v.co[i] for v in me.vertices) - min(v.co[i] for v in me.vertices) for i in range(3))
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
        rep.append({"key": key, "dims": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "centre": [round(v, 3) for v in rc], "tris": tris, "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
