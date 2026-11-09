# -*- coding: utf-8 -*-
# RedLightTulip.py - KIRMIZI ISIK: "Lale Bahceleri" (parts for the code-built arena, RedLightMode.RedLightTulip.cs).
# Dutch tulip fields on a spring morning: a straight canal, two white bridges, a windmill that watches.
#
# Run:  blender -b --factory-startup --python ArtSource/Maps/_build/RedLightTulip.py
# Out:  Assets/_Game/Art/Resources/Party/RedLightTulip<Part>.fbx, ArtSource/Maps/RedLightTulip.blend,
#       ArtSource/Maps/_build/RedLightTulip_report.json
#
# dims = (X, Y, Z) in Blender = (Unity x, z, height); Blender +X is the shape's local +X and +Y its local +Z (ArenaKit.Dress).
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "RedLightTulip.blend")
OUT_REPORT = os.path.join(HERE, "RedLightTulip_report.json")

SOIL = "#5C452E"
SOIL_D = "#403326"
STEM = "#3A7A3A"
LEAF = "#4F8F45"
LEAF_L = "#6FAE59"
RED = "#D62828"
YELLOW = "#FAD940"
PINK = "#F0B8C0"
WHITE_T = "#F2F2ED"
PURPLE = "#7A4FC9"
WHITE = "#F2F2F7"
CREAM = "#F0E6D0"
BRICK = "#B5553C"
BRICK_D = "#8F4230"
BRICK_DD = "#7A3E30"
STONE = "#BDB5A2"
STONE_D = "#8A8A85"
WOOD = "#8A6A2E"
WOOD_L = "#B07A45"
WOOD_D = "#5E3419"
WOOD_DD = "#38261A"
SMOCK = "#2F4A2B"
SMOCK_L = "#3B5A35"
CAP = "#A6402F"
CAP_D = "#6A3A1C"
IRON = "#26262E"
GREEN_P = "#337342"
BLUE_P = "#24579A"
ORANGE_P = "#E8502A"
GLASS = "#3B4F60"
ROOF = "#2B2D33"
TRUNK = "#6A4A28"
POPLAR = ["#2F6A32", "#3A7A3A", "#4A8A42"]
HEDGE = "#3A7A3A"
HEDGE_L = "#4F8F45"
GOLD = "#E0B030"
STRAW = "#B8A56A"
RUBBER = "#1A1A1C"


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def disc_x(mb, x0, x1, cy, cz, r, n, col, cap=None):
    """A short cylinder along X."""
    ring = [(cy + r * math.cos(2 * math.pi * i / n), cz + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    xm = (x0 + x1) / 2
    for i in range(n):
        j = (i + 1) % n
        mb.face([(x0, ring[i][0], ring[i][1]), (x1, ring[i][0], ring[i][1]), (x1, ring[j][0], ring[j][1]), (x0, ring[j][0], ring[j][1])],
                col, away=(xm, cy, cz))
    mb.face([(x1, p[0], p[1]) for p in ring], cap or col, hint=(1, 0, 0))
    mb.face([(x0, p[0], p[1]) for p in ring], cap or col, hint=(-1, 0, 0))


def tulip(mb, j, x, y, z0, z1, col, rich=True):
    """One flower: stem, a pair of leaves, a five-sided cup. z1 is the cup's top."""
    cup = 0.15 * (z1 - z0) / 0.45 + 0.03
    r = 0.075 + j(0, 0.015)
    rot = j(0, 6.28)
    F.cyl(mb, x, y, z0, z1 - cup, 0.018, 0.014, 3, STEM, rot=rot, bottom=False)
    F.cyl(mb, x, y, z1 - cup, z1 - cup * 0.45, r * 0.55, r, 5, col, rot=rot, bottom=False, top=col)
    F.cyl(mb, x, y, z1 - cup * 0.45, z1, r, r * 1.12, 5, col, rot=rot, bottom=False, top=F.shade(col, 0.72))
    if rich:
        a = rot
        for s in (1, -1):
            ex = x + s * 0.13 * math.cos(a)
            ey = y + s * 0.13 * math.sin(a)
            nx, ny = -math.sin(a) * 0.045, math.cos(a) * 0.045
            top = z0 + (z1 - z0) * j(0.5, 0.62)
            mb.face([(x - nx, y - ny, z0), (x + nx, y + ny, z0), (ex, ey, top)], LEAF if s > 0 else LEAF_L, hint=(s * math.cos(a), s * math.sin(a), 0.4))


# ====================================================================== ROW 10 x 3 x 0.6: three ridges of one colour
def tulip_row(col, seed):
    def build(mb):
        j = J(seed)
        F.b2(mb, -5, 5, -1.5, 1.5, 0.0, 0.05, SOIL_D, skip=("-z",))
        for ry in (-1.0, 0.0, 1.0):
            F.b2(mb, -4.9, 4.9, ry - 0.42, ry + 0.42, 0.05, 0.13, SOIL, skip=("-z",))
            n = 12
            for i in range(n):
                x = -4.65 + 9.3 * i / (n - 1) + j(-0.1, 0.1)
                y = ry + j(-0.2, 0.2)
                tulip(mb, j, x, y, 0.13, j(0.53, 0.59), col)
        # The row's tallest flower measures the box.
        tulip(mb, j, 0.33, 0.45, 0.13, 0.6, col)
    return build


# ====================================================================== FIELD 40 x 24 x 0.6: ten long ridges of one colour, seen from afar
def tulip_field(col, seed):
    def build(mb):
        j = J(seed)
        F.b2(mb, -20, 20, -12, 12, 0.0, 0.05, SOIL_D, skip=("-z",))
        for i in range(10):
            ry = -12 + 1.2 + i * 2.4
            F.b2(mb, -19.7, 19.7, ry - 0.95, ry + 0.95, 0.05, 0.14, SOIL, skip=("-z",))
            # The leaves, the colour's band over them, then flower heads standing out of it.
            F.b2(mb, -19.4, 19.4, ry - 0.62, ry + 0.62, 0.14, 0.34, LEAF, skip=("-z",))
            F.b2(mb, -19.2, 19.2, ry - 0.44, ry + 0.44, 0.34, 0.45, col, skip=("-z",))
            for k in range(12):
                x = -18.0 + 36.0 * k / 11 + j(-0.5, 0.5)
                # The first ridge's first head measures the box: 0.6 high.
                top = 0.6 if (i == 0 and k == 0) else j(0.52, 0.59)
                F.cyl(mb, x, ry + j(-0.15, 0.15), 0.4, top, 0.42, 0.72, 5, col, rot=j(0, 6.28), bottom=False, top=F.shade(col, 0.82))
    return build


# ====================================================================== WINDMILL 12 x 12 x 24: a smock mill, front +Y; sails apart
HUB_Z = 19.2


def windmill(mb):
    R0, R1 = 4.6, 3.0        # the smock's corner radius at its foot and head
    Z0, Z1 = 5.9, 18.0
    rot = math.pi / 8        # flats to +-X and +-Y
    # Footing and the brick drum to the gallery.
    F.cyl(mb, 0, 0, 0.0, 0.5, 5.6, 5.5, 8, STONE, rot=rot, bottom=False, top=STONE_D)
    F.cyl(mb, 0, 0, 0.5, 5.6, 5.2, 4.85, 8, BRICK, rot=rot, bottom=False, top=BRICK_DD)
    # The door at the drum's foot, its frame and a step (front).
    ap = 5.2 * math.cos(math.pi / 8)
    F.b2(mb, -1.25, 1.25, ap - 0.1, ap + 0.14, 0.5, 3.3, WHITE, skip=("-y", "-z"))
    F.b2(mb, -1.0, 1.0, ap + 0.14, ap + 0.2, 0.5, 3.05, GREEN_P, skip=("-y", "-z"))
    F.b2(mb, -1.6, 1.6, ap + 0.05, ap + 1.0, 0.5, 0.75, STONE_D, skip=("-y", "-z"), top=STONE)
    # A drum window on each side face.
    for sx in (-1, 1):
        ap2 = 5.05 * math.cos(math.pi / 8)
        a, b = sorted((sx * (ap2 - 0.15), sx * (ap2 + 0.14)))
        F.b2(mb, a, b, -0.8, 0.8, 2.2, 3.6, WHITE, skip=("-x" if sx > 0 else "+x", "-z"))
        a, b = sorted((sx * (ap2 + 0.14), sx * (ap2 + 0.18)))
        F.b2(mb, a, b, -0.6, 0.6, 2.4, 3.4, GLASS, skip=("-x" if sx > 0 else "+x", "-z"))

    # The gallery: a deck on struts, rail all round; the 12 m square is the box.
    W = 6.0
    F.b2(mb, -W + 0.06, W - 0.06, -W + 0.06, W - 0.06, 5.6, 5.85, WOOD_L, bot=WOOD_D)
    for k in range(4):
        sx = -1 if k in (0, 3) else 1
        sy = -1 if k < 2 else 1
        F.beam(mb, (sx * 3.6, sy * 3.6, 2.2), (sx * 5.6, sy * 5.6, 5.58), 0.26, WOOD_D)
    # Posts on the rim, bars inside them. Corner posts come after.
    for t in range(-2, 3):
        p = t * 1.92
        for s in (-1, 1):
            q0, q1 = sorted((s * 5.76, s * W))
            F.b2(mb, p - 0.1, p + 0.1, q0, q1, 5.85, 7.1, WHITE, skip=("-z",))
            F.b2(mb, q0, q1, p - 0.1, p + 0.1, 5.85, 7.1, WHITE, skip=("-z",))
    # The corner posts reach the box's corners.
    for sx in (-1, 1):
        for sy in (-1, 1):
            a, b = sorted((sx * 5.76, sx * W))
            c, d = sorted((sy * 5.76, sy * W))
            F.b2(mb, a, b, c, d, 5.85, 7.15, WHITE, skip=("-z",))
    for z0, z1 in ((6.9, 7.03), (6.3, 6.4)):
        for s in (-1, 1):
            q0, q1 = sorted((s * 5.82, s * 5.94))
            F.b2(mb, -5.88, 5.88, q0, q1, z0, z1, WHITE, skip=("+x", "-x"))
            F.b2(mb, q0, q1, -5.82, 5.82, z0, z1, WHITE, skip=("+y", "-y"))

    # The smock: tapered, thatch dark green, white corner ribs.
    rings = 4
    for r in range(rings):
        z0 = Z0 + (Z1 - Z0) * r / rings
        z1 = Z0 + (Z1 - Z0) * (r + 1) / rings
        r0 = R0 + (R1 - R0) * r / rings
        r1 = R0 + (R1 - R0) * (r + 1) / rings
        n = 8
        for i in range(n):
            t0, t1 = rot + 2 * math.pi * i / n, rot + 2 * math.pi * (i + 1) / n
            tm = (t0 + t1) / 2
            col = SMOCK_L if (i + r) % 2 else SMOCK
            mb.face([(r0 * math.cos(t0), r0 * math.sin(t0), z0), (r0 * math.cos(t1), r0 * math.sin(t1), z0),
                     (r1 * math.cos(t1), r1 * math.sin(t1), z1), (r1 * math.cos(t0), r1 * math.sin(t0), z1)], col,
                    hint=(math.cos(tm), math.sin(tm), 0.1))
    for i in range(8):
        t = rot + 2 * math.pi * i / 8
        F.beam(mb, ((R0 + 0.05) * math.cos(t), (R0 + 0.05) * math.sin(t), Z0), ((R1 + 0.05) * math.cos(t), (R1 + 0.05) * math.sin(t), Z1), 0.2, WHITE)
    # A white window on the smock's back and each side (the front's two are the game's eyes).
    for ang, z in ((0.0, 11.0), (math.pi, 11.0), (-math.pi / 2, 9.0), (-math.pi / 2, 14.0)):
        ca, sa = math.cos(ang), math.sin(ang)
        taper = (z - Z0) / (Z1 - Z0)
        rr = (R0 + (R1 - R0) * taper) * math.cos(math.pi / 8) + 0.08
        tx, ty = -sa, ca
        pts = [(ca * rr + tx * s * 0.62, sa * rr + ty * s * 0.62) for s in (-1, 1)]
        mb.face([(pts[0][0], pts[0][1], z - 0.8), (pts[1][0], pts[1][1], z - 0.8), (pts[1][0], pts[1][1], z + 0.8), (pts[0][0], pts[0][1], z + 0.8)], WHITE, hint=(ca, sa, 0))
        rr2 = rr + 0.05
        pts = [(ca * rr2 + tx * s * 0.42, sa * rr2 + ty * s * 0.42) for s in (-1, 1)]
        mb.face([(pts[0][0], pts[0][1], z - 0.58), (pts[1][0], pts[1][1], z - 0.58), (pts[1][0], pts[1][1], z + 0.58), (pts[0][0], pts[0][1], z + 0.58)], GLASS, hint=(ca, sa, 0))

    # The curb and the cap: a boat-like red dome, a gold ball on top that measures the box.
    F.cyl(mb, 0, 0, Z1, Z1 + 0.35, 3.25, 3.25, 12, WHITE, bottom=True, top=WHITE)
    prof = [(3.45, Z1 + 0.35 + 0.01), (3.5, 19.2), (3.1, 20.6), (2.2, 21.9), (1.1, 22.9), (0.22, 23.35)]
    F.revolve(mb, prof, 12, [CAP, CAP, CAP_D, CAP, CAP_D])
    # The eave's underside (from the curb out to the dome's lip).
    for i in range(12):
        t0, t1 = 2 * math.pi * i / 12, 2 * math.pi * (i + 1) / 12
        z = Z1 + 0.35 + 0.01
        mb.face([(3.2 * math.cos(t0), 3.2 * math.sin(t0), z), (3.2 * math.cos(t1), 3.2 * math.sin(t1), z),
                 (3.45 * math.cos(t1), 3.45 * math.sin(t1), z), (3.45 * math.cos(t0), 3.45 * math.sin(t0), z)], CAP_D, hint=(0, 0, -1))
    F.cyl(mb, 0, 0, 23.3, 23.55, 0.2, 0.16, 6, GOLD, bottom=False, top=GOLD)
    F.cyl(mb, 0, 0, 23.55, 23.8, 0.16, 0.3, 6, GOLD, bottom=False, top=GOLD)
    F.cyl(mb, 0, 0, 23.8, 24.0, 0.3, 0.1, 6, GOLD, bottom=False, top=GOLD)
    # The boss the sails turn on (front), the tail pole down the back to the gallery.
    F.cylY(mb, 0.0, HUB_Z, 2.7, 3.9, 0.85, 10, CAP_D, cap=IRON)
    F.beam(mb, (0.0, -3.0, 19.0), (0.0, -5.72, 7.2), 0.3, WOOD_D)
    F.beam(mb, (-2.2, -1.6, 20.0), (-0.1, -4.9, 10.5), 0.14, WOOD_D)
    F.beam(mb, (2.2, -1.6, 20.0), (0.1, -4.9, 10.5), 0.14, WOOD_D)


# ====================================================================== SAILS 22 x 1.4 x 22: the hub at the box's middle
def sails(mb):
    R = 11.0
    r0 = 2.3
    w = 2.5

    def box(k, u0, u1, v0, v1, y0, y1, col, **kw):
        if k == 0:
            a, b, c, d = u0, u1, v0, v1
        elif k == 1:
            a, b, c, d = -v1, -v0, u0, u1
        elif k == 2:
            a, b, c, d = -u1, -u0, -v1, -v0
        else:
            a, b, c, d = v0, v1, -u1, -u0
        F.b2(mb, a, b, y0, y1, c, d, col, **kw)

    F.cylY(mb, 0.0, 0.0, -0.7, 0.42, 0.72, 10, WOOD_DD, cap=IRON)
    F.cylY(mb, 0.0, 0.0, 0.42, 0.7, 0.92, 10, IRON, cap=WOOD_D)
    for k in range(4):
        box(k, 0.6, R, -0.2, 0.2, -0.17, 0.17, WOOD_D)           # the stock
        box(k, r0, R - 0.2, 0.2, w + 0.2, -0.04, 0.04, CREAM if k % 2 else WHITE)  # the cloth
        box(k, r0 - 0.1, R - 0.1, w + 0.2, w + 0.34, -0.1, 0.1, WOOD_D)      # the outer rail
        # Battens across the cloth, both faces, lower than the stock and the rail.
        n = 9
        for i in range(n):
            u = r0 + (R - 0.2 - r0) * i / (n - 1)
            for ya, yb in ((0.04, 0.075), (-0.075, -0.04)):
                box(k, u - 0.05, u + 0.05, 0.2, w + 0.2, ya, yb, WOOD)
        # A red reef at the tip, between two battens.
        tip0 = r0 + (R - 0.2 - r0) * 7 / 8 + 0.08
        tip1 = R - 0.2 - 0.08
        for ya, yb in ((0.04, 0.06), (-0.06, -0.04)):
            box(k, tip0, tip1, 0.21, w + 0.19, ya, yb, "#D62828")


# ====================================================================== BRIDGE 6 x 14 x 1.5: white rails, plank deck top at z = 0.3
def bridge(mb):
    j = J(415)
    F.b2(mb, -3, 3, -7, 7, 0.0, 0.26, WOOD_DD, bot=WOOD_D)
    n = 28
    cols = ("#9E7A4C", "#997040", "#A06A3A", "#B07A45")
    for i in range(n):
        y0 = -7 + i * 0.5 + (0.012 if i else 0.0)
        y1 = -7 + (i + 1) * 0.5 - (0.012 if i < n - 1 else 0.0)
        F.b2(mb, -2.74, 2.74, y0, y1, 0.26, 0.3, cols[int(j(0, 3.999))], skip=("-z",))
    for s in (-1, 1):
        a, b = sorted((s * 2.76, s * 3.0))
        F.b2(mb, a, b, -7, 7, 0.26, 0.5, WHITE, skip=("-z",))     # the kerb
        q0, q1 = sorted((s * 2.8, s * 2.96))
        for k in range(8):
            y = -7 + 0.12 + k * (14 - 0.24) / 7
            F.b2(mb, q0, q1, y - 0.1, y + 0.1, 0.5, 1.4, WHITE, skip=("-z", "+z"))
        F.b2(mb, a, b, -7, 7, 1.4, 1.5, WHITE, bot=WOOD_D)         # the top rail
        q2, q3 = sorted((s * 2.84, s * 2.92))
        F.b2(mb, q2, q3, -6.78, 6.78, 0.95, 1.03, WHITE, skip=("+y", "-y"))  # the middle rail, between the posts
        # Braces under the middle rail.
        for k in range(7):
            y0 = -7 + 0.22 + k * (14 - 0.24) / 7
            y1 = y0 + (14 - 0.24) / 7 - 0.2
            F.beam(mb, (s * 2.88, y0, 0.5), (s * 2.88, y1, 0.95), 0.05, BLUE_P)


# ====================================================================== GANTRY 8.4 x 14 x 9: the drawbridge's portal and balance arms
def gantry(mb):
    X, Y = 3.8, 6.2
    for sy in (-1, 1):
        for sx in (-1, 1):
            F.b2(mb, sx * X - 0.3, sx * X + 0.3, sy * Y - 0.25, sy * Y + 0.25, 0.4, 8.0, WHITE, skip=("-z", "+z"))
            F.b2(mb, sx * X - 0.42, sx * X + 0.42, sy * Y - 0.37, sy * Y + 0.37, 0.0, 0.4, STONE, skip=("-z",))
        # The crosshead and a brace under each end.
        F.b2(mb, -4.2, 4.2, sy * Y - 0.28, sy * Y + 0.28, 8.0, 8.5, WHITE)
        F.beam(mb, (-X + 0.25, sy * Y, 6.5), (-X + 1.7, sy * Y, 7.98), 0.2, WHITE)
        F.beam(mb, (X - 0.25, sy * Y, 6.5), (X - 1.7, sy * Y, 7.98), 0.2, WHITE)
    # Balance arms along the bridge, both sides: the drawbridge's silhouette. They end in blue weights at the box's ends.
    for sx in (-1, 1):
        x = sx * 3.0
        F.b2(mb, x - 0.2, x + 0.2, -6.8, 6.8, 8.5, 8.92, WHITE, bot=BLUE_P, skip=("+y", "-y"))
        for y0, y1 in ((-7.0, -6.8), (6.8, 7.0)):
            F.b2(mb, x - 0.26, x + 0.26, y0, y1, 8.45, 9.0, BLUE_P)
        # The chains down to the deck's rail.
        for y in (-5.0, -2.5, 2.5, 5.0):
            F.beam(mb, (x, y, 8.48), (sx * 2.88, y, 1.27), 0.06, IRON)


# ====================================================================== PIER 5.4 x 1.2 x 1.4
def pier(mb):
    F.b2(mb, -2.6, 2.6, -0.5, 0.5, 0.0, 1.15, BRICK_D, skip=("-z", "+z"))
    F.b2(mb, -2.7, 2.7, -0.6, 0.6, 1.15, 1.4, STONE, bot=STONE_D)


# ====================================================================== CANAL WALL 0.7 x 20 x 2.4: quay (face -X, to the water) and rail
def canal_wall(mb):
    # z 1.2 is the bank's level (Unity y 0): the brick goes down to the water and below.
    F.b2(mb, -0.35, 0.35, -10, 10, 0.0, 1.2, BRICK_D, skip=("-z", "+z"))
    F.b2(mb, -0.35, 0.35, -10, 10, 1.2, 1.45, STONE, skip=("-z",))
    # Mooring rings on the water side.
    for y in (-6.0, 0.0, 6.0):
        F.b2(mb, -0.39, -0.35, y - 0.12, y + 0.12, 0.7, 0.94, IRON, skip=("+x",))
    for i in range(9):
        y = -10 + 0.14 + i * (20 - 0.28) / 8
        F.b2(mb, -0.08, 0.08, y - 0.08, y + 0.08, 1.45, 2.3, GREEN_P, skip=("-z", "+z"))
    F.b2(mb, -0.11, 0.11, -10, 10, 2.3, 2.4, WHITE, bot=GREEN_P)
    F.b2(mb, -0.05, 0.05, -9.78, 9.78, 1.85, 1.92, WHITE)


# ====================================================================== FENCE 0.5 x 10 x 1.2: white pickets over a clipped box hedge
def fence(mb):
    # The hedge along the foot (the box's thickness), no bottom.
    F.b2(mb, -0.25, 0.25, -5, 5, 0.0, 0.38, HEDGE, top=HEDGE_L, skip=("-z",))
    # Rails, either side of the pickets.
    for z0, z1 in ((0.5, 0.6), (0.98, 1.08)):
        F.b2(mb, -0.09, 0.09, -5, 5, z0, z1, WHITE)
    n = 20
    for i in range(n):
        y = -5 + (i + 0.5) * 0.5
        F.b2(mb, -0.035, 0.035, y - 0.09, y + 0.09, 0.38, 1.13, WHITE, skip=("-z", "+z"))
        # A pointed top: the row's height is 1.2.
        mb.face([(-0.035, y - 0.09, 1.13), (-0.035, y + 0.09, 1.13), (0.0, y, 1.2)], WHITE, hint=(-1, 0, 0.3))
        mb.face([(0.035, y - 0.09, 1.13), (0.035, y + 0.09, 1.13), (0.0, y, 1.2)], WHITE, hint=(1, 0, 0.3))
        mb.face([(-0.035, y + 0.09, 1.13), (0.035, y + 0.09, 1.13), (0.0, y, 1.2)], WHITE, hint=(0, 1, 0.3))
        mb.face([(-0.035, y - 0.09, 1.13), (0.035, y - 0.09, 1.13), (0.0, y, 1.2)], WHITE, hint=(0, -1, 0.3))


# ====================================================================== BIKE RACK 4 x 1.6 x 1.3: three Dutch bikes, the middle one with a basket
def one_bike(mb, x, col, basket):
    W, r = 0.03, 0.34
    disc = 10
    for y in (-0.46, 0.46):
        disc_x(mb, x - W, x + W, y, r, r, disc, RUBBER, cap=STONE_D)
        disc_x(mb, x - W - 0.012, x + W + 0.012, y, r, 0.07, 6, IRON)
    seat = (x, -0.14, 0.86)
    bb = (x, 0.0, 0.32)
    head = (x, 0.38, 0.9)
    F.beam(mb, (x, -0.46, r), bb, 0.036, col)
    F.beam(mb, bb, seat, 0.042, col)
    F.beam(mb, (x, -0.46, r), seat, 0.03, col)
    F.beam(mb, bb, head, 0.048, col)
    F.beam(mb, seat, head, 0.054, col)
    F.beam(mb, head, (x, 0.46, r), 0.072, col)
    F.b2(mb, x - 0.08, x + 0.08, -0.26, -0.02, 0.87, 0.93, IRON)
    F.beam(mb, head, (x, 0.36, 1.06), 0.08, IRON)
    F.beam(mb, (x - 0.25, 0.33, 1.06), (x + 0.25, 0.33, 1.06), 0.035, IRON)
    if basket:
        F.b2(mb, x - 0.16, x + 0.16, 0.42, 0.72, 0.88, 1.08, STRAW, top=SOIL)
        j = J(int(abs(x) * 100) + 3)
        # Each a little lower than the last, so no two heads share a plane.
        for fx, fy, c, top in ((-0.08, 0.5, RED, 1.3), (0.08, 0.64, YELLOW, 1.27), (0.07, 0.48, PINK, 1.24), (-0.07, 0.65, RED, 1.21)):
            tulip(mb, j, x + fx, fy, 1.08, top, c, rich=False)


def bike(mb):
    # The rack: a low bar across, on two feet; each foot is the box's Y.
    F.b2(mb, -2.0, 2.0, -0.05, 0.05, 0.28, 0.36, IRON)
    for x in (-1.92, 1.92):
        F.b2(mb, x - 0.04, x + 0.04, -0.8, 0.8, 0.0, 0.05, IRON, skip=("-z",))
        F.b2(mb, x - 0.03, x + 0.03, -0.03, 0.03, 0.05, 0.28, IRON, skip=("-z", "+z"))
    one_bike(mb, -1.25, BLUE_P, False)
    one_bike(mb, 0.0, ORANGE_P, True)
    one_bike(mb, 1.25, IRON, False)


# ====================================================================== CART 3 x 1.8 x 1.9: a flower seller's handcart under a striped awning
def cart(mb):
    F.b2(mb, -1.5, 1.5, -0.8, 0.8, 0.62, 0.74, WOOD_D, top=WOOD_L)
    # Side boards.
    for s in (-1, 1):
        a, b = sorted((s * 0.72, s * 0.8))
        F.b2(mb, -1.46, 1.46, a, b, 0.74, 0.96, WOOD_L, skip=("-z",))
    # Wheels on the box's Y-sides, axle under.
    F.beam(mb, (0.0, -0.86, 0.42), (0.0, 0.86, 0.42), 0.08, IRON)
    for s in (-1, 1):
        cy = s * 0.86
        ring = [(0.42 * math.cos(2 * math.pi * i / 10), 0.42 + 0.42 * math.sin(2 * math.pi * i / 10)) for i in range(10)]
        for i in range(10):
            a, b = ring[i], ring[(i + 1) % 10]
            mb.face([(a[0], cy - 0.04, a[1]), (b[0], cy - 0.04, b[1]), (b[0], cy + 0.04, b[1]), (a[0], cy + 0.04, a[1])], WOOD_DD, away=(0, cy, 0.42))
        mb.face([(p[0], cy + 0.04, p[1]) for p in ring], WOOD, hint=(0, 1, 0))
        mb.face([(p[0], cy - 0.04, p[1]) for p in ring], WOOD, hint=(0, -1, 0))
    # Legs at one end.
    for s in (-1, 1):
        F.b2(mb, -1.42, -1.34, s * 0.6 - 0.04, s * 0.6 + 0.04, 0.0, 0.62, WOOD_D, skip=("+z", "-z"))
    # Buckets of flowers on the bed.
    j = J(77)
    cols = (RED, YELLOW, PINK, PURPLE, WHITE_T, RED)
    for i, bx in enumerate((-1.0, -0.33, 0.33, 1.0)):
        for by, c in ((-0.32, cols[i]), (0.32, cols[i + 1])):
            F.cyl(mb, bx, by, 0.74, 1.0, 0.19, 0.25, 6, BLUE_P if (i % 2) else GREEN_P, top=SOIL, bottom=False)
            for f in range(4):
                a = f * 1.57 + 0.4
                tulip(mb, j, bx + math.cos(a) * 0.12, by + math.sin(a) * 0.12, 1.0, 1.3 + 0.03 * f, c, rich=False)
    # The awning on four poles; stripes along X.
    for sx in (-1, 1):
        for sy in (-1, 1):
            F.cyl(mb, sx * 1.4, sy * 0.68, 0.74, 1.7, 0.03, 0.03, 4, WHITE, bottom=False, top=WHITE)
    n = 6
    for i in range(n):
        x0 = -1.5 + i * 0.5
        c = RED if i % 2 else WHITE
        mb.face([(x0, 0, 1.9), (x0 + 0.5, 0, 1.9), (x0 + 0.5, 0.9, 1.68), (x0, 0.9, 1.68)], c, hint=(0, 0.2, 1))
        mb.face([(x0, 0, 1.9), (x0 + 0.5, 0, 1.9), (x0 + 0.5, -0.9, 1.68), (x0, -0.9, 1.68)], c, hint=(0, -0.2, 1))
        mb.face([(x0, 0.9, 1.68), (x0 + 0.5, 0.9, 1.68), (x0 + 0.5, 0.9, 1.54), (x0, 0.9, 1.54)], c, hint=(0, 1, 0))
        mb.face([(x0, -0.9, 1.68), (x0 + 0.5, -0.9, 1.68), (x0 + 0.5, -0.9, 1.54), (x0, -0.9, 1.54)], c, hint=(0, -1, 0))


# ====================================================================== CRATES 2.2 x 2.2 x 1.2: two crates of flowers and one on top
def crate(mb, x0, x1, y0, y1, z0, z1, col):
    F.b2(mb, x0, x1, y0, y1, z0, z1, col, top=SOIL, skip=("-z",))
    # A darker strap standing proud round the sides.
    zm = (z0 + z1) / 2
    F.b2(mb, x0 - 0.012, x1 + 0.012, y0 - 0.012, y1 + 0.012, zm - 0.03, zm + 0.03, WOOD_D, skip=("-z", "+z"))


def crates(mb):
    j = J(19)
    crate(mb, -1.06, -0.05, -1.06, 0.2, 0.0, 0.5, WOOD_L)
    crate(mb, 0.0, 1.06, -0.72, 1.06, 0.0, 0.46, WOOD)
    for i in range(7):
        tulip(mb, j, -0.95 + 0.13 * i, -0.85 + 0.24 * (i % 5), 0.5, 0.82, RED, rich=False)
    # On top of the right one, off its edges and a hair above.
    crate(mb, 0.14, 0.92, -0.42, 0.72, 0.47, 0.82, WOOD_L)
    for i in range(6):
        tulip(mb, j, 0.24 + 0.11 * i, -0.3 + 0.18 * i, 0.82, 1.14, YELLOW, rich=False)
    tulip(mb, j, 0.5, 0.05, 0.82, 1.2, PINK, rich=False)
    # Foot boards along two sides measure the box.
    F.b2(mb, -1.1, -1.08, -1.1, 1.1, 0.0, 0.08, WOOD_D, skip=("-z",))
    F.b2(mb, 1.08, 1.1, -1.1, 1.1, 0.0, 0.08, WOOD_D, skip=("-z",))


# ====================================================================== FARM 10 x 12 x 9: a brick farmhouse with stepped gables, front +Y
def farm(mb):
    F.b2(mb, -4.8, 4.8, -5.4, 5.4, 0.0, 5.0, BRICK, skip=("-z", "+z", "+y", "-y"))
    # Stepped gables at both ends (front +Y, back -Y).
    steps = [(5.0, 0.0, 5.3), (4.0, 5.3, 6.2), (3.0, 6.2, 7.1), (2.0, 7.1, 8.0), (1.0, 8.0, 9.0)]
    for s in (-1, 1):
        y0, y1 = sorted((s * 5.4, s * 6.0))
        for hw, z0, z1 in steps:
            F.b2(mb, -hw, hw, y0, y1, z0, z1, BRICK_D if int(hw) % 2 == 0 else BRICK, top=STONE, skip=("-z", "+y" if s < 0 else "-y"))
    # The roof: two slopes from eave to ridge, between the gables.
    eave, ridge = 5.0, 8.6
    mb.face([(-4.9, -5.4, eave), (0, -5.4, ridge), (0, 5.4, ridge), (-4.9, 5.4, eave)], ROOF, hint=(-1, 0, 1))
    mb.face([(4.9, -5.4, eave), (0, -5.4, ridge), (0, 5.4, ridge), (4.9, 5.4, eave)], ROOF, hint=(1, 0, 1))
    F.b2(mb, -0.14, 0.14, -5.4, 5.4, ridge - 0.04, ridge + 0.1, CAP, skip=("-z", "+y", "-y"))
    for s in (-1, 1):
        a, b = sorted((s * 4.82, s * 4.97))
        F.b2(mb, a, b, -5.4, 5.4, 4.82, 4.99, WHITE, skip=("+y", "-y"))
    # Front: green door, white frames, tall windows.
    F.b2(mb, -0.85, 0.85, 6.0, 6.07, 0.0, 2.5, WHITE, skip=("-y", "-z"))
    F.b2(mb, -0.65, 0.65, 6.07, 6.11, 0.0, 2.3, GREEN_P, skip=("-y", "-z"))
    for x, z in ((-3.1, 1.2), (3.1, 1.2), (-1.4, 4.2), (1.4, 4.2), (0.0, 6.4)):
        F.b2(mb, x - 0.68, x + 0.68, 6.0, 6.07, z, z + 1.5, WHITE, skip=("-y",))
        F.b2(mb, x - 0.5, x + 0.5, 6.07, 6.1, z + 0.14, z + 1.36, GLASS, skip=("-y",))
    # Side windows and shutters.
    for s in (-1, 1):
        sk = ("-x" if s > 0 else "+x",)
        for y in (-3.2, 0.0, 3.2):
            a, b = sorted((s * 4.8, s * 4.86))
            F.b2(mb, a, b, y - 0.62, y + 0.62, 1.4, 3.0, WHITE, skip=sk)
            a2, b2 = sorted((s * 4.86, s * 4.9))
            F.b2(mb, a2, b2, y - 0.46, y + 0.46, 1.54, 2.86, GLASS, skip=sk)
            F.b2(mb, a, b, y + 0.62, y + 0.96, 1.4, 3.0, GREEN_P, skip=sk)
            F.b2(mb, a, b, y - 0.96, y - 0.62, 1.4, 3.0, GREEN_P, skip=sk)
    # A chimney through the roof.
    F.b2(mb, 1.4, 2.2, 2.0, 2.8, 6.0, 8.8, BRICK_DD, top=SOIL_D, skip=("-z",))


# ====================================================================== BARGE 3.6 x 12 x 2.2: a canal boat loaded with tulip crates, bow +Y
def barge(mb):
    plan = [(-1.76, -5.4), (-1.76, 3.2), (-1.1, 5.0), (0.0, 6.0), (1.1, 5.0), (1.76, 3.2), (1.76, -5.4), (1.2, -6.0), (-1.2, -6.0)]
    F.pprism(mb, plan, 0.0, 1.0, BLUE_P, top=WOOD_L)
    # A white band round the hull, a hair outside it.
    k = 1.0 + 0.04 / 1.76
    wide = [(x * k, y * 1.006) for x, y in plan]
    n = len(wide)
    for i in range(n):
        a, b = wide[i], wide[(i + 1) % n]
        cx, cy = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        mb.face([(a[0], a[1], 0.72), (b[0], b[1], 0.72), (b[0], b[1], 0.84), (a[0], a[1], 0.84)], WHITE, hint=(cx, cy * 0.3, 0))
    # Wheelhouse astern.
    F.b2(mb, -1.2, 1.2, -5.2, -3.2, 1.0, 2.0, WHITE, skip=("-z", "+z"))
    F.b2(mb, -1.35, 1.35, -5.35, -3.05, 2.0, 2.2, CAP, bot=WOOD_D)
    for sx in (-1, 1):
        a, b = sorted((sx * 1.2, sx * 1.22))
        F.b2(mb, a, b, -4.8, -3.6, 1.3, 1.8, GLASS, skip=("-x" if sx > 0 else "+x",))
    # The load: long crates of flowers down the deck.
    j = J(208)
    cols = (RED, YELLOW, PINK, WHITE_T, PURPLE)
    for i in range(5):
        y0 = -2.7 + i * 1.32
        F.b2(mb, -1.25, 1.25, y0, y0 + 1.16, 1.0, 1.32, WOOD_D, top=SOIL, skip=("-z",))
        for k2 in range(8):
            tulip(mb, j, -1.05 + 0.3 * k2, y0 + 0.2 + 0.74 * (k2 % 3) / 2, 1.32, j(1.56, 1.66), cols[i], rich=False)


# ====================================================================== TREE 3 x 3 x 11: a poplar
def tree(mb):
    F.cyl(mb, 0, 0, 0.0, 2.1, 0.24, 0.18, 6, TRUNK, bottom=False, top=TRUNK)
    tiers = [(2.0, 0.85), (3.4, 1.5), (5.2, 1.42), (7.0, 1.2), (8.8, 0.95)]
    for i in range(len(tiers) - 1):
        z0, r0 = tiers[i]
        z1, r1 = tiers[i + 1]
        F.cyl(mb, 0, 0, z0, z1, r0, r1, 8, POPLAR[i % 3], rot=i * 0.35, bottom=(i == 0), top=POPLAR[i % 3])
    F.cyl(mb, 0, 0, 8.8, 11.0, 0.95, 0.0, 8, POPLAR[1], rot=1.4, bottom=False)


PARTS = [
    ("RedLightTulipRow", tulip_row(RED, 11), (10, 3, 0.6), 1400),
    ("RedLightTulipRowYellow", tulip_row(YELLOW, 12), (10, 3, 0.6), 1400),
    ("RedLightTulipRowPink", tulip_row(PINK, 13), (10, 3, 0.6), 1400),
    ("RedLightTulipRowWhite", tulip_row(WHITE_T, 14), (10, 3, 0.6), 1400),
    ("RedLightTulipRowPurple", tulip_row(PURPLE, 15), (10, 3, 0.6), 1400),
    ("RedLightTulipField", tulip_field(RED, 21), (40, 24, 0.6), 2000),
    ("RedLightTulipFieldYellow", tulip_field(YELLOW, 22), (40, 24, 0.6), 2000),
    ("RedLightTulipFieldPink", tulip_field(PINK, 23), (40, 24, 0.6), 2000),
    ("RedLightTulipFieldWhite", tulip_field(WHITE_T, 24), (40, 24, 0.6), 2000),
    ("RedLightTulipFieldPurple", tulip_field(PURPLE, 25), (40, 24, 0.6), 2000),
    ("RedLightTulipWindmill", windmill, (12, 12, 24), 4000),
    ("RedLightTulipSails", sails, (22, 1.4, 22), 1800),
    ("RedLightTulipBridge", bridge, (6, 14, 1.5), 1500),
    ("RedLightTulipGantry", gantry, (8.44, 14, 9), 1000),
    ("RedLightTulipPier", pier, (5.4, 1.2, 1.4), 100),
    ("RedLightTulipCanalWall", canal_wall, (0.74, 20, 2.4), 500),
    ("RedLightTulipFence", fence, (0.5, 10, 1.2), 500),
    ("RedLightTulipBike", bike, (4, 1.6, 1.3), 1500),
    ("RedLightTulipCart", cart, (3, 1.8, 1.9), 1500),
    ("RedLightTulipCrates", crates, (2.2, 2.2, 1.2), 900),
    ("RedLightTulipFarm", farm, (10, 12.11, 9), 900),
    ("RedLightTulipBarge", barge, (3.6, 12.07, 2.2), 1500),
    ("RedLightTulipTree", tree, (3, 3, 11), 300),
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
        x += dims[0] / 2 + 6
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    A.finish(OUT_BLEND)
    F.export_all(objs)
    limits = {p[0]: p[3] for p in PARTS}
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "dims": list(dims), "raw": [round(v, 3) for v in raw], "centre": [round(v, 3) for v in rc],
                    "dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)],
                    "tris": tris, "tris_ok": tris <= limits[key], "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump({"parts": rep}, fh, indent=1)
    for r in rep:
        print("TULIP_PART", r["key"], r["raw"], r["dev_pct"], r["tris"], r["tris_ok"], r["uv_in_cells"])


if __name__ == "__main__":
    main()
