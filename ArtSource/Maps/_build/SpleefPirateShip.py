# -*- coding: utf-8 -*-
# spleef map "Korsan Gemisi" (parts for the code-built arena, SpleefMode.Map.PirateShip.cs): a galleon's deck at sea
# run: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefPirateShip.py
# out: Assets/_Game/Art/Resources/Party/SpleefShip<Part>.fbx, ArtSource/Maps/SpleefPirateShip.blend, SpleefPirateShip_report.json
# Blender (x, y, z) is Unity (x, z, height) once ArenaKit has turned the model. Parts keep their own origin (ArenaKit.Place
# puts it where the code says): the deck's top is z = 0, the water z = -46, a castle's bulkhead stands on y = 0 and its body runs to +y
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SpleefPirateShip.blend")
OUT_REPORT = os.path.join(HERE, "SpleefPirateShip_report.json")

PLANK = ["#C48D55", "#B07A45", "#C48D55", "#B07A45", "#B8A56A", "#9A5A3C", "#8A6A2E"]
SEAM = "#2A231F"
NAIL = "#2A2A2E"
JOIST = "#45331F"
EDGE = "#5A4332"
RAIL = "#4B3524"
OCHRE = "#D9A441"
OCHRE_D = "#C99A12"
WALE = "#2A231F"
BROWN = ["#6E4330", "#5F3E22", "#6A3A1C"]
DARK = ["#4B3524", "#382B20"]
TAR = "#2B2620"
WHITE = "#D8D1BE"
WHITE_D = "#B5AD98"
INNER = "#3B322C"
RED = "#A82A22"
RED_D = "#7A2024"
RED_DD = "#5A1618"
GOLD = "#E8C547"
GOLD_D = "#C99A12"
GLOW = "#FFE27A"
GLOW_L = "#FFE9A8"
IRON = "#29292E"
IRON_L = "#3A3C41"
BORE = "#18181A"
PORT = "#1F1D1C"
WOOD = "#7A5A3C"
WOOD_D = "#6E5640"
WOOD_DD = "#4B3524"
DOOR = "#382B20"
SAIL = ["#EBDDBE", "#E2CFA3", "#F4ECD8"]
SAIL_BACK = "#D9C79E"
ROPE = "#B5A784"
ROPE_D = "#6B5F48"
TARRED = "#3B322C"
MAST = "#8A6A2E"
MAST_D = "#6E4A10"
BLACK = "#1F1F24"
BONE = "#F2F2ED"
ENEMY_SAIL = ["#7A2024", "#5A1618"]
ENEMY_BACK = "#5A1618"
SAND = "#E6D3A8"
SAND_D = "#D9C79E"
GRASS = "#579940"
GRASS_D = "#4F7A44"
ROCK = ["#8D8478", "#7D746A", "#5B5146"]
TRUNK = "#8A6A2E"
TRUNK_D = "#6E4A10"
LEAF = ["#3F7A3A", "#5E9B4F", "#266B33"]
SEA = "#2F5E9E"
SEA_L = "#5F8FAE"
FOAM = "#F2F2ED"
PENNANT = ["#A82A22", "#EBDDBE", "#D9A441", "#24608F"]

WATER = -46.0
KEEL = -50.0
# how far the hull stands out from the deck's edge at a height, and its strakes from the rail down
HULL_OFF = [(0.0, 2.2), (-9.0, 2.9), (-11.5, 3.2), (-24.0, 4.9), (-26.5, 5.2), (-38.0, 5.4), (WATER, 4.6), (KEEL, 3.4)]
HULL_BANDS = [(0.0, -1.2, RAIL), (-1.2, -5.0, OCHRE), (-5.0, -9.0, OCHRE_D), (-9.0, -11.5, WALE), (-11.5, -15.5, BROWN[0]),
              (-15.5, -19.5, BROWN[1]), (-19.5, -24.0, BROWN[2]), (-24.0, -26.5, WALE), (-26.5, -32.0, DARK[0]), (-32.0, -38.0, DARK[1]),
              (-38.0, -42.0, TAR), (-42.0, WATER, WHITE), (WATER, KEEL, WHITE_D)]
HULL_LEVELS = [b[0] for b in HULL_BANDS] + [KEEL]
HULL_COLS = [b[2] for b in HULL_BANDS]


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def hull_off(z):
    if z >= 0.0:
        return HULL_OFF[0][1]
    for k in range(len(HULL_OFF) - 1):
        (za, xa), (zb, xb) = HULL_OFF[k], HULL_OFF[k + 1]
        if z >= zb:
            return xa + (xb - xa) * (z - za) / (zb - za)
    return HULL_OFF[-1][1]


def sheet(mb, pts, col, back, n, gap=0.08):
    """A sheet seen from both sides (cloth): its back is a face of its own a little behind, n the way the front looks."""
    mb.face(pts, col, hint=n)
    mb.face([(p[0] - n[0] * gap, p[1] - n[1] * gap, p[2] - n[2] * gap) for p in pts], back, hint=(-n[0], -n[1], -n[2]))


def ring_section(mb, r, z, w, h, n, col, top=None, cx=0.0, cy=0.0):
    prof = [(r - w, z - h), (r + w, z - h), (r + w, z + h), (r - w, z + h), (r - w, z - h)]
    F.revolve(mb, prof, n, [col, col, top or col, col], cx=cx, cy=cy)


def plank_poly(mb, poly, z, w, cols, seed):
    """A flat (x, y) outline at height z laid as planks along y, w wide."""
    j = J(seed)
    x = min(p[0] for p in poly)
    end = max(p[0] for p in poly)
    while x < end - 1e-6:
        strip = A.clip_poly(poly, 0, x, True)
        if len(strip) >= 3:
            strip = A.clip_poly(strip, 0, x + w, False)
        if len(strip) >= 3:
            mb.face([(p[0], p[1], z) for p in strip], cols[int(j(0, len(cols) - 0.001))], hint=(0, 0, 1))
        x += w


# CELL 8 x 8 x 1: deck planking along y, caulked seams, nails at the butts and over the joists
def cell(mb):
    j = J(4107)
    groove = 0.04
    bed = -0.04
    n = 8
    w = 8.0 / n
    F.b2(mb, -4, 4, -4, 4, -0.72, bed, EDGE, top=SEAM, bot=JOIST)
    for y in (-2.7, 0.0, 2.7):
        F.b2(mb, -4, 4, y - 0.25, y + 0.25, -1.0, -0.72, JOIST, skip=("+z",))

    def nail(x, y):
        mb.face([(x - 0.045, y - 0.045, 0.004), (x + 0.045, y - 0.045, 0.004), (x + 0.045, y + 0.045, 0.004), (x - 0.045, y + 0.045, 0.004)],
                NAIL, hint=(0, 0, 1))

    for i in range(n):
        x0 = -4 + i * w + (groove / 2 if i else 0.0)
        x1 = -4 + (i + 1) * w - (groove / 2 if i < n - 1 else 0.0)
        xm = (x0 + x1) / 2
        cuts = [-4.0]
        y = -4.0 + j(1.2, 4.6)
        while y < 3.2:
            cuts.append(y)
            y += j(3.0, 5.0)
        cuts.append(4.0)
        for s in range(len(cuts) - 1):
            y0 = cuts[s] + (groove / 2 if s else 0.0)
            y1 = cuts[s + 1] - (groove / 2 if s < len(cuts) - 2 else 0.0)
            F.b2(mb, x0, x1, y0, y1, bed, 0.0, PLANK[int(j(0, len(PLANK) - 0.001))], skip=("-z",))
            for dx in (-0.24, 0.24):
                if s:
                    nail(xm + dx, y0 + 0.16)
                if s < len(cuts) - 2:
                    nail(xm + dx, y1 - 0.16)
        for y in (-2.7, 0.0, 2.7):
            if all(abs(y - c) > 0.4 for c in cuts[1:-1]):
                nail(xm - 0.24 if i % 2 else xm + 0.24, y)


# ROPE 1.6 dia x 0.24: a coil lying on the deck
def rope(mb):
    ring_section(mb, 0.66, 0.06, 0.14, 0.06, 10, ROPE_D, top=ROPE)
    ring_section(mb, 0.36, 0.06, 0.14, 0.06, 8, ROPE_D, top=ROPE)
    ring_section(mb, 0.52, 0.18, 0.14, 0.06, 10, ROPE, top=ROPE_D)


# HATCH 1.8 x 1.8 x 0.1: a small grating
def hatch(mb):
    mb.face([(-0.76, -0.76, 0.02), (0.76, -0.76, 0.02), (0.76, 0.76, 0.02), (-0.76, 0.76, 0.02)], PORT, hint=(0, 0, 1))
    for s in (-1, 1):
        F.bs(mb, s * 0.9, s * 0.74, -0.9, 0.9, 0.0, 0.1, WOOD_DD, top=WOOD, skip=("-z",))
        F.bs(mb, -0.74, 0.74, s * 0.9, s * 0.74, 0.0, 0.1, WOOD_DD, top=WOOD, skip=("-z",))
    for k in range(4):
        c = -0.45 + k * 0.3
        F.b2(mb, c - 0.04, c + 0.04, -0.74, 0.74, 0.02, 0.08, WOOD_DD, top=WOOD_D, skip=("-z", "-y", "+y"))
        F.b2(mb, -0.74, 0.74, c - 0.04, c + 0.04, 0.02, 0.065, WOOD_DD, top=WOOD_D, skip=("-z", "-x", "+x"))


def barrel(mb, x, y, z0, r, h):
    prof = [(0.0001, z0), (r * 0.8, z0), (r * 0.94, z0 + h * 0.16), (r * 0.97, z0 + h * 0.24), (r, z0 + h * 0.5),
            (r * 0.97, z0 + h * 0.76), (r * 0.94, z0 + h * 0.84), (r * 0.8, z0 + h), (0.0001, z0 + h)]
    F.revolve(mb, prof, 10, [WOOD_DD, WOOD, IRON, WOOD_D, WOOD, IRON, WOOD_D, PLANK[1]], cx=x, cy=y)


def crate(mb, x, y, z0, s):
    h = s / 2
    F.b2(mb, x - h, x + h, y - h, y + h, z0, z0 + s, WOOD, top=PLANK[1], bot=WOOD_DD)
    e = h + 0.08
    for zz in (z0 + s * 0.12, z0 + s * 0.8):
        F.b2(mb, x - e, x + e, y - e, y + e, zz, zz + s * 0.1, WOOD_DD, skip=("+z", "-z"))


# CARGO about 13 x 12 x 8: barrels, crates and sacks for the hold, standing on z = 0
def cargo(mb):
    barrel(mb, -4.0, -3.0, 0.0, 1.7, 4.2)
    barrel(mb, -0.4, -4.4, 0.0, 1.7, 4.2)
    barrel(mb, -2.4, 0.3, 0.0, 1.7, 4.2)
    barrel(mb, -2.3, -2.5, 4.2, 1.5, 3.7)
    crate(mb, 3.6, -2.6, 0.0, 4.0)
    crate(mb, 3.3, 2.6, 0.0, 3.4)
    crate(mb, -3.6, 4.2, 0.0, 3.0)
    crate(mb, 3.4, -2.3, 4.0, 2.8)
    F.b2(mb, -1.0, 2.0, 3.2, 5.4, 0.0, 1.2, ROPE, top=SAND_D)
    F.b2(mb, -0.6, 1.8, 3.0, 5.0, 1.2, 2.3, ROPE_D, top=ROPE)


# HULL 16 long (y), the ship's side under the deck's edge: stands out to +x, a gun port in the middle
def hull(mb):
    L = 8.0
    top = -0.25
    mb.face([(0.05, -L, top), (2.2, -L, top), (2.2, L, top), (0.05, L, top)], EDGE, hint=(0, 0, 1))
    for (za, zb, col) in HULL_BANDS:
        za = min(za, top)
        xa, xb = hull_off(za), hull_off(zb)
        if col == WALE:
            out = 0.5
            mb.face([(xa, -L, za), (xa + out, -L, za), (xa + out, L, za), (xa, L, za)], WALE, hint=(0, 0, 1))
            mb.face([(xb, -L, zb), (xb + out, -L, zb), (xb + out, L, zb), (xb, L, zb)], WALE, hint=(0, 0, -1))
            xa += out
            xb += out
        mb.face([(xa, -L, za), (xa, L, za), (xb, L, zb), (xb, -L, zb)], col, hint=(1, 0, 0))
    mb.face([(0.05, -L, KEEL), (hull_off(KEEL), -L, KEEL), (hull_off(KEEL), L, KEEL), (0.05, L, KEEL)], WHITE_D, hint=(0, 0, -1))
    mb.face([(0.05, -L, KEEL), (0.05, L, KEEL), (0.05, L, top), (0.05, -L, top)], INNER, hint=(-1, 0, 0))
    for y in (-7.5, -4.3, 4.3):
        F.beam(mb, (hull_off(-11.5) + 0.2, y, -11.5), (hull_off(-24.0) + 0.2, y, -24.0), 0.8, WALE, h=0.5)
        F.beam(mb, (hull_off(-26.5) + 0.2, y, -26.5), (hull_off(-38.0) + 0.2, y, -38.0), 0.8, WALE, h=0.5)
    # gun port: dark opening, red frame, lid swung up, the gun run out
    z0, z1, hw = -20.0, -15.0, 2.5
    x0, x1 = hull_off(z0) + 0.06, hull_off(z1) + 0.06
    mb.face([(x0, -hw, z0), (x0, hw, z0), (x1, hw, z1), (x1, -hw, z1)], PORT, hint=(1, 0, 0))
    F.beam(mb, (x0 + 0.1, -hw, z0), (x1 + 0.1, -hw, z1), 0.5, RED, h=0.4)
    F.beam(mb, (x0 + 0.1, hw, z0), (x1 + 0.1, hw, z1), 0.5, RED, h=0.4)
    F.b2(mb, x0 - 0.2, x0 + 0.4, -hw - 0.25, hw + 0.25, z0 - 0.5, z0, RED)
    F.b2(mb, x1 - 0.2, x1 + 4.8, -hw - 0.1, hw + 0.1, z1 + 0.05, z1 + 0.5, BROWN[1], bot=RED)
    gx = hull_off(-17.6) - 0.4
    F.loftX(mb, [(gx, 1.0), (gx + 2.6, 0.95), (gx + 4.4, 0.78), (gx + 4.4, 1.0), (gx + 5.0, 1.0), (gx + 5.0, 0.55)], 0.0, -17.6, 10,
            lambda i, k: IRON_L if k == 3 else IRON, cap1=BORE)


# castles: the plan of a deck as (share of the half beam, y) down one side, mirrored
BOW = [(1.0, 0.0), (1.0, 28.0), (0.955, 50.0), (0.84, 72.0), (0.62, 92.0), (0.33, 107.0), (0.0, 115.0)]
STERN = [(1.0, 0.0), (1.0, 45.0), (1.0, 70.0), (0.97, 86.0), (0.9, 96.0), (0.8, 100.0)]
HALF = 100.0


def ring_at(outline, z, pinch):
    """The hull's plan at height z: pushed out by the flare, drawn in towards its end and raked back low down."""
    half = HALF + hull_off(z)
    depth = min(1.0, max(0.0, z / KEEL))
    ymax = outline[-1][1]
    pts = []
    for (sx, y) in outline:
        t = y / ymax
        pts.append((sx * half * (1.0 - pinch * depth * t * t), y * (1.0 - 0.14 * depth * t)))
    return pts + [(-x, y) for (x, y) in reversed(pts)]


def plan_ys(outline):
    return [p[1] for p in outline] + [p[1] for p in reversed(outline)]


def side_walls(mb, outline, levels, cols, pinch, ymin=-1.0, ymax=1e9):
    ys = plan_ys(outline)
    for k in range(len(levels) - 1):
        a = ring_at(outline, levels[k], pinch)
        b = ring_at(outline, levels[k + 1], pinch)
        zm = (levels[k] + levels[k + 1]) / 2
        for i in range(len(a) - 1):
            if min(ys[i], ys[i + 1]) < ymin - 1e-6 or max(ys[i], ys[i + 1]) > ymax + 1e-6:
                continue
            mb.face([(a[i][0], a[i][1], levels[k]), (a[i + 1][0], a[i + 1][1], levels[k]),
                     (b[i + 1][0], b[i + 1][1], levels[k + 1]), (b[i][0], b[i][1], levels[k + 1])], cols[k], away=(0.0, 20.0, zm))


def bulwark(mb, outline, z0, z1, ymin=-1.0, ymax=1e9, t=1.4):
    """Inside and top of the wall round a castle's deck (its outside is the hull's side)."""
    ys = plan_ys(outline)
    a = ring_at(outline, z1, 0.0)
    c = (0.0, 30.0)

    def inn(p):
        d = math.hypot(p[0] - c[0], p[1] - c[1])
        return (p[0] - (p[0] - c[0]) / d * t, p[1] - (p[1] - c[1]) / d * t)

    for i in range(len(a) - 1):
        if min(ys[i], ys[i + 1]) < ymin - 1e-6 or max(ys[i], ys[i + 1]) > ymax + 1e-6:
            continue
        p, q = a[i], a[i + 1]
        pi, qi = inn(p), inn(q)
        mb.face([(p[0], p[1], z1), (q[0], q[1], z1), (qi[0], qi[1], z1), (pi[0], pi[1], z1)], RAIL, hint=(0, 0, 1))
        mb.face([(pi[0], pi[1], z1), (qi[0], qi[1], z1), (qi[0], qi[1], z0), (pi[0], pi[1], z0)], OCHRE_D,
                hint=(c[0] - (p[0] + q[0]) / 2, c[1] - (p[1] + q[1]) / 2, 0))


def deck(mb, outline, z, y0, y1, seed):
    poly = A.dedupe(ring_at(outline, z, 0.0))
    poly = A.clip_poly(poly, 1, y0, True)
    if y1 is not None:
        poly = A.clip_poly(poly, 1, y1, False)
    plank_poly(mb, poly, z, 4.0, PLANK, seed)


def window(mb, x, wall, z, w, h):
    y = wall - 0.06
    mb.face([(x - w / 2, y, z), (x + w / 2, y, z), (x + w / 2, y, z + h), (x - w / 2, y, z + h)], GLOW, hint=(0, -1, 0))
    t = 0.4
    for (x0, x1, za, zb) in ((x - w / 2 - t, x + w / 2 + t, z - t, z), (x - w / 2 - t, x + w / 2 + t, z + h, z + h + t),
                             (x - w / 2 - t, x - w / 2, z, z + h), (x + w / 2, x + w / 2 + t, z, z + h)):
        F.b2(mb, x0, x1, wall - 0.35, wall, za, zb, DOOR, skip=("+y",))
    F.b2(mb, x - 0.12, x + 0.12, wall - 0.22, y, z, z + h, DOOR, skip=("+y", "+z", "-z"))
    F.b2(mb, x - w / 2, x + w / 2, wall - 0.2, y, z + h * 0.55 - 0.12, z + h * 0.55 + 0.12, DOOR, skip=("+y", "+x", "-x"))


def door(mb, x, wall, z0, w, h):
    y = wall - 0.1
    mb.face([(x - w / 2, y, z0), (x - 0.05, y, z0), (x - 0.05, y, z0 + h), (x - w / 2, y, z0 + h)], DOOR, hint=(0, -1, 0))
    mb.face([(x + 0.05, y, z0), (x + w / 2, y, z0), (x + w / 2, y, z0 + h), (x + 0.05, y, z0 + h)], WOOD_DD, hint=(0, -1, 0))
    for s in (-1, 1):
        F.bs(mb, x + s * w / 2, x + s * (w / 2 + 0.6), wall - 0.5, wall, z0, z0 + h, WOOD_DD, skip=("+y", "-z", "+z"))
        for zz in (z0 + h * 0.25, z0 + h * 0.75):
            F.bs(mb, x + s * w / 2, x + s * (w / 2 - 1.7), y - 0.08, y, zz - 0.22, zz + 0.22, IRON, skip=("+y",))
        F.bs(mb, x + s * 0.3, x + s * 0.75, y - 0.16, y, z0 + h * 0.45, z0 + h * 0.55, GOLD, skip=("+y",))
    F.b2(mb, x - w / 2 - 0.9, x + w / 2 + 0.9, wall - 0.6, wall, z0 + h, z0 + h + 0.9, GOLD_D, skip=("+y",))


def bulkhead(mb, y, z0, z1, door_bays, lanterns, below):
    """A castle's wall across the ship, looking to -y: strakes, pilasters, lit windows, doors, the rail and lanterns on top."""
    half = HALF + hull_off(0.0)
    h = z1 - z0
    wall = y + 1.0
    foot = z0
    if below:
        foot = -0.25
        mb.face([(-half, y + 0.05, KEEL), (half, y + 0.05, KEEL), (half, y + 0.05, foot), (-half, y + 0.05, foot)], INNER, hint=(0, -1, 0))
        mb.face([(-half, y + 0.05, foot), (half, y + 0.05, foot), (half, wall, foot), (-half, wall, foot)], RAIL, hint=(0, 0, 1))
    zs = [foot, z0 + h * 0.34, z0 + h * 0.66, z0 + h * 0.86, z1]
    cols = [WOOD, WOOD_D, WOOD, RED]
    for k in range(4):
        mb.face([(-half, wall, zs[k]), (half, wall, zs[k]), (half, wall, zs[k + 1]), (-half, wall, zs[k + 1])], cols[k], hint=(0, -1, 0))
    F.b2(mb, -half, half, wall - 0.35, wall, zs[3] - 0.3, zs[3] + 0.3, GOLD_D, skip=("+y",))
    F.b2(mb, -half, half, wall - 0.7, wall, z1 - 0.6, z1, RAIL, skip=("+y",))
    bays = 8
    bw = 2 * HALF / bays
    for b in range(bays + 1):
        x = -HALF + b * bw
        F.b2(mb, max(-half, x - 1.3), min(half, x + 1.3), wall - 0.75, wall, z0, zs[3] - 0.3, WOOD_DD, skip=("+y", "-z"), top=GOLD_D)
    for b in range(bays):
        cx = -HALF + (b + 0.5) * bw
        if b in door_bays:
            door(mb, cx, wall, z0, 7.0, h * 0.62)
        else:
            for dx in (-bw * 0.22, bw * 0.22):
                window(mb, cx + dx, wall, z0 + h * 0.3, 4.6, h * 0.34)
    n = int(round(2 * half / 5.0))
    for i in range(n + 1):
        x = -half + i * (2 * half / n)
        F.b2(mb, x - 0.3, x + 0.3, wall - 0.55, wall + 0.05, z1, z1 + 3.0, OCHRE, skip=("-z", "+z"))
    F.b2(mb, -half, half, wall - 0.75, wall + 0.25, z1 + 3.0, z1 + 3.5, RAIL)
    F.b2(mb, -half, half, wall - 0.35, wall - 0.15, z1 + 1.4, z1 + 1.7, RAIL, skip=("-x", "+x"))
    for x in lanterns:
        F.b2(mb, x - 0.4, x + 0.4, wall - 0.65, wall + 0.15, z1 + 3.5, z1 + 6.5, IRON, skip=("-z",))
        F.cyl(mb, x, wall - 0.25, z1 + 6.5, z1 + 9.6, 1.2, 1.5, 6, GLOW, top=IRON_L, bcol=IRON)
        F.cyl(mb, x, wall - 0.25, z1 + 9.6, z1 + 11.0, 1.8, 0.25, 6, IRON)


# BOW: the forecastle and the ship's head beyond the floor's +y edge; origin at the middle of that edge, deck top
def bow(mb):
    H = 14.0
    side_walls(mb, BOW, [H + 3.5, H, H * 0.5, 0.0], [OCHRE, RED, RED_D], 0.45)
    side_walls(mb, BOW, HULL_LEVELS, HULL_COLS, 0.45)
    bulwark(mb, BOW, H, H + 3.5)
    deck(mb, BOW, H, 1.0, None, 311)
    bulkhead(mb, 0.0, 0.0, H, (2, 5), (-75.0, -25.0, 25.0, 75.0), True)
    F.beam(mb, (0.0, 92.0, H + 1.6), (0.0, 178.0, 44.0), 3.2, MAST, h=3.2)
    F.b2(mb, -2.2, 2.2, 108.0, 112.0, H, H + 6.0, WOOD_DD, top=GOLD_D, skip=("-z",))
    F.b2(mb, -1.6, 1.6, 114.5, 119.0, 6.0, 13.0, GOLD, top=GOLD_D)
    F.cyl(mb, 0.0, 22.0, H, H + 3.4, 3.4, 2.6, 8, WOOD_DD, top=WOOD)
    F.cyl(mb, 0.0, 22.0, H + 3.4, H + 4.4, 3.6, 3.6, 8, RAIL, top=WOOD_D, bottom=True)


# STERN: quarterdeck and poop beyond the floor's other edge, built to +y like the bow (the code turns it round)
def stern(mb):
    H1, H2 = 14.0, 26.0
    side_walls(mb, STERN, [H1, H1 * 0.5, 0.0], [RED, RED_D], 0.3)
    side_walls(mb, STERN, [H1 + 3.5, H1], [OCHRE], 0.3, ymax=45.0)
    side_walls(mb, STERN, [H2 + 3.5, H2, (H1 + H2) / 2, H1], [OCHRE, RED_D, RED], 0.3, ymin=45.0)
    side_walls(mb, STERN, HULL_LEVELS, HULL_COLS, 0.3)
    bulwark(mb, STERN, H1, H1 + 3.5, ymax=45.0)
    bulwark(mb, STERN, H2, H2 + 3.5, ymin=45.0)
    deck(mb, STERN, H1, 1.0, 46.0, 517)
    deck(mb, STERN, H2, 46.0, None, 523)
    bulkhead(mb, 0.0, 0.0, H1, (1, 6), (-50.0, 50.0), True)
    bulkhead(mb, 45.0, H1, H2, (3, 4), (-75.0, 75.0), False)
    # the stern's face: two rows of lit windows between gold bands, three great lanterns over the rail
    tw = 0.8 * (HALF + hull_off(0.0))
    for (za, zb) in ((3.0, 9.0), (17.0, 23.0)):
        for i in range(6):
            x = -tw + (i + 0.5) * 2 * tw / 6
            mb.face([(x - 8.0, 100.12, za), (x + 8.0, 100.12, za), (x + 8.0, 100.12, zb), (x - 8.0, 100.12, zb)], GLOW, hint=(0, 1, 0))
            F.b2(mb, x - 0.3, x + 0.3, 100.0, 100.3, za, zb, DOOR, skip=("-y", "-z", "+z"))
        F.b2(mb, -tw, tw, 100.0, 100.5, za - 1.4, za - 0.6, GOLD_D, skip=("-y",))
        F.b2(mb, -tw, tw, 100.0, 100.5, zb + 0.6, zb + 1.4, GOLD_D, skip=("-y",))
    for x in (-50.0, 0.0, 50.0):
        F.b2(mb, x - 0.6, x + 0.6, 97.6, 98.8, H2 + 3.5, H2 + 10.0, IRON, skip=("-z",))
        F.cyl(mb, x, 98.2, H2 + 10.0, H2 + 17.0, 2.6, 3.2, 6, GLOW, top=IRON_L, bcol=IRON)
        F.cyl(mb, x, 98.2, H2 + 17.0, H2 + 20.0, 3.8, 0.4, 6, IRON)


def sail(mb, P, s, z_top, hw, drop, belly, cols, back, y0=2.2, nx=10, nz=5):
    """A square sail under its yard, bellied to +y, both faces; returns its two lower corners."""
    def at(u, v):
        x = (2 * u - 1) * hw * (1.0 + 0.06 * v)
        lift = 1.0 - 0.08 * math.sin(math.pi * u) * v
        y = y0 + belly * math.sin(math.pi * u) ** 0.8 * math.sin(0.62 * math.pi * v) / 0.93
        return P(x, y, z_top - drop * v * lift)
    for i in range(nx):
        for k in range(nz):
            q = [at(i / nx, k / nz), at((i + 1) / nx, k / nz), at((i + 1) / nx, (k + 1) / nz), at(i / nx, (k + 1) / nz)]
            sheet(mb, q, cols[i % len(cols)], back, (0, 1, 0), gap=0.1 * s)
    return at(0.0, 1.0), at(1.0, 1.0)


def mast_at(mb, ox, oy, oz, s, sail_cols, sail_back, flag, emblem, ratlines=7):
    """A full mast standing on (ox, oy, oz), s its scale: pole in three lengths, two tops, three yards and sails, shrouds, a flag."""
    def P(x, y, z):
        return (ox + x * s, oy + y * s, oz + z * s)

    for (z0, z1, r0, r1, col) in ((0, 60, 2.6, 2.0, MAST), (56, 100, 1.7, 1.3, MAST_D), (96, 134, 1.0, 0.55, MAST)):
        F.cyl(mb, ox, oy, oz + z0 * s, oz + z1 * s, r0 * s, r1 * s, 8, col, top=col, bottom=False)
    F.cyl(mb, ox, oy, oz + 55.5 * s, oz + 57.0 * s, 5.0 * s, 6.5 * s, 10, WOOD_DD, top=WOOD)
    F.cyl(mb, ox, oy, oz + 57.0 * s, oz + 59.6 * s, 6.5 * s, 6.5 * s, 10, WOOD_D, top=WOOD, bottom=False)
    F.cyl(mb, ox, oy, oz + 95.5 * s, oz + 96.8 * s, 3.0 * s, 4.0 * s, 8, WOOD_DD, top=WOOD)
    yards = ((54.0, 62.0, 36.0, 10.0), (93.0, 48.0, 31.0, 8.0), (124.0, 33.0, 22.0, 6.0))
    low = None
    for n, (zy, half, drop, belly) in enumerate(yards):
        F.loftX(mb, [(ox - half * s, 0.5 * s), (ox - half * 0.5 * s, 0.9 * s), (ox + half * 0.5 * s, 0.9 * s), (ox + half * s, 0.5 * s)],
                oy + 2.2 * s, oz + zy * s, 6, lambda i, k: MAST_D, cap0=MAST_D, cap1=MAST_D)
        a, b = sail(mb, P, s, zy - 1.0, half * 0.94, drop, belly, sail_cols, sail_back)
        # sheets: the lowest sail's corners to the deck, the others to the yard below
        if low is None:
            F.beam(mb, a, P(-half - 4.0, -5.0, 0.0), 0.4 * s, ROPE_D)
            F.beam(mb, b, P(half + 4.0, -5.0, 0.0), 0.4 * s, ROPE_D)
        else:
            F.beam(mb, a, P(-low[1], 2.2, low[0]), 0.35 * s, ROPE_D)
            F.beam(mb, b, P(low[1], 2.2, low[0]), 0.35 * s, ROPE_D)
        low = (zy, half)
    for sx in (-1, 1):
        feet = [P(sx * (30.0 + 4.0 * i), -9.0 + 3.0 * i, 0.0) for i in range(4)]
        head = P(sx * 1.5, 0.0, 55.0)
        for f in feet:
            F.beam(mb, head, f, 0.45 * s, TARRED)
        for r in range(1, ratlines + 1):
            t = r / (ratlines + 1.0)
            F.beam(mb, tuple(head[i] + (feet[0][i] - head[i]) * t for i in range(3)),
                   tuple(head[i] + (feet[3][i] - head[i]) * t for i in range(3)), 0.3 * s, TARRED)
        for yy in (-2.5, 2.5):
            F.beam(mb, P(sx * 0.9, 0.0, 95.0), P(sx * 6.0, yy, 59.6), 0.35 * s, TARRED)
        F.beam(mb, P(0.0, -1.0, 99.0), P(sx * 20.0, -20.0, 0.0), 0.4 * s, TARRED)
    # flag streaming downwind (+y) from the head
    fz0, fz1, fy0, fy1 = 123.5, 133.5, 0.8, 17.0
    sheet(mb, [P(0, fy0, fz0), P(0, fy1, fz0), P(0, fy1, fz1), P(0, fy0, fz1)], flag, flag, (1, 0, 0), gap=0.12 * s)
    if emblem:
        cy, cz = (fy0 + fy1) / 2, (fz0 + fz1) / 2
        for x, n in ((0.06, (1, 0, 0)), (-0.18, (-1, 0, 0))):
            mb.face([P(x, cy + 1.9 * math.cos(a), cz + 1.6 + 1.9 * math.sin(a)) for a in [math.pi / 3 * i for i in range(6)]], BONE, hint=n)
            for d in (-1, 1):
                ux, uz = math.cos(0.5) * d, math.sin(0.5)
                px, pz = -uz * 0.45, ux * 0.45
                c0, c1 = (cy - ux * 4.4, cz - 1.6 - uz * 4.4), (cy + ux * 4.4, cz - 1.6 + uz * 4.4)
                xx = x + 0.02 * d * (1 if x > 0 else -1)
                mb.face([P(xx, c0[0] - px, c0[1] - pz), P(xx, c0[0] + px, c0[1] + pz), P(xx, c1[0] + px, c1[1] + pz), P(xx, c1[0] - px, c1[1] - pz)],
                        BONE, hint=n)


# MAST 134 tall: stands on its foot at the origin, sails bellied to +y, black flag with a bone emblem
def mast(mb):
    mast_at(mb, 0.0, 0.0, 0.0, 1.0, SAIL, SAIL_BACK, BLACK, True)


# STAY 260 long (y): a rope sagging between two mast heads, hung with pennants; origin at one end
def stay(mb):
    L, sag, n = 260.0, 24.0, 26
    pts = [(0.0, L * i / n, -sag * 4 * (i / n) * (1 - i / n)) for i in range(n + 1)]
    for i in range(n):
        F.beam(mb, pts[i], pts[i + 1], 0.45, ROPE_D)
        m = tuple((pts[i][k] + pts[i + 1][k]) / 2 for k in range(3))
        a = math.radians(35 if i % 2 else -35)
        dx, dy = math.sin(a) * 3.2, math.cos(a) * 3.2
        col = PENNANT[i % len(PENNANT)]
        sheet(mb, [(m[0] - dx, m[1] - dy, m[2] - 0.2), (m[0] + dx, m[1] + dy, m[2] - 0.2), (m[0], m[1], m[2] - 8.0)], col, col,
              (math.cos(a), -math.sin(a), 0), gap=0.1)


ENEMY_ST = [(-72.0, 11.0, 30.0), (-60.0, 15.0, 30.0), (-40.0, 17.0, 26.0), (-39.4, 17.0, 20.0), (0.0, 18.0, 19.0), (40.0, 16.5, 20.0),
            (40.6, 16.4, 25.0), (60.0, 11.0, 26.0), (74.0, 4.0, 27.5), (82.0, 0.3, 29.0)]
ENEMY_GUNS = [-35.0 + 10.0 * i for i in range(8)]
ENEMY_GUN_Z = 10.0


def enemy_beam(y):
    for k in range(len(ENEMY_ST) - 1):
        (ya, wa, _), (yb, wb, _) = ENEMY_ST[k], ENEMY_ST[k + 1]
        if ya <= y <= yb:
            return wa + (wb - wa) * (y - ya) / (yb - ya)
    return ENEMY_ST[-1][1]


# ENEMY 154 long (y), 34 wide: the other ship, whole; origin at the waterline amidships, guns out of both sides
def enemy(mb):
    def section(y, w, top):
        return [(0.0, y, -5.0), (w * 0.5, y, -4.5), (w * 0.92, y, 0.0), (w, y, 7.0), (w * 0.97, y, 13.0), (w * 0.9, y, top)]
    cols = [WHITE_D, TAR, DARK[1], BROWN[1], RED_D]
    secs = [section(*st) for st in ENEMY_ST]
    for k in range(len(secs) - 1):
        a, b = secs[k], secs[k + 1]
        ym = (a[0][1] + b[0][1]) / 2
        for i in range(5):
            for sx in (1, -1):
                mb.face([(sx * a[i][0], a[i][1], a[i][2]), (sx * a[i + 1][0], a[i + 1][1], a[i + 1][2]),
                         (sx * b[i + 1][0], b[i + 1][1], b[i + 1][2]), (sx * b[i][0], b[i][1], b[i][2])], cols[i],
                        away=(0.0, ym, (a[i][2] + a[i + 1][2]) / 2 + 1.0))
        da, db = ENEMY_ST[k][2] - 0.7, ENEMY_ST[k + 1][2] - 0.7
        mb.face([(-a[5][0], a[5][1], da), (a[5][0], a[5][1], da), (b[5][0], b[5][1], db), (-b[5][0], b[5][1], db)],
                PLANK[1] if k % 2 else PLANK[5], hint=(0, 0, 1))
    t = secs[0]
    mb.face([(p[0], p[1], p[2]) for p in t] + [(-p[0], p[1], p[2]) for p in reversed(t)], DARK[1], hint=(0, -1, 0))
    for x in (-6.0, 0.0, 6.0):
        mb.face([(x - 2.0, -72.1, 19.0), (x + 2.0, -72.1, 19.0), (x + 2.0, -72.1, 24.0), (x - 2.0, -72.1, 24.0)], GLOW, hint=(0, -1, 0))
    F.cyl(mb, 0.0, -72.5, 30.0, 34.0, 1.2, 1.5, 6, GLOW, top=IRON, bcol=IRON)
    for y in ENEMY_GUNS:
        w = enemy_beam(y)
        for sx in (1, -1):
            x = sx * (w * 0.985 + 0.06)
            mb.face([(x, y - 1.5, ENEMY_GUN_Z - 1.5), (x, y + 1.5, ENEMY_GUN_Z - 1.5), (x, y + 1.5, ENEMY_GUN_Z + 1.5), (x, y - 1.5, ENEMY_GUN_Z + 1.5)],
                    PORT, hint=(sx, 0, 0))
            st = [(sx * (w - 0.5), 0.75), (sx * (w + 2.6), 0.6), (sx * (w + 2.6), 0.78), (sx * (w + 3.2), 0.78)]
            F.loftX(mb, st if sx > 0 else list(reversed(st)), y, ENEMY_GUN_Z, 8, lambda i, k: IRON,
                    cap1=BORE if sx > 0 else None, cap0=BORE if sx < 0 else None)
    F.beam(mb, (0.0, 78.0, 27.0), (0.0, 110.0, 39.0), 1.6, MAST_D, h=1.6)
    mast_at(mb, 0.0, -52.0, 29.3, 0.4, ENEMY_SAIL, ENEMY_BACK, RED, False, ratlines=4)
    mast_at(mb, 0.0, -8.0, 18.4, 0.6, ENEMY_SAIL, ENEMY_BACK, BLACK, True, ratlines=4)
    mast_at(mb, 0.0, 50.0, 24.8, 0.48, ENEMY_SAIL, ENEMY_BACK, RED, False, ratlines=4)


def palm(mb, x, y, z, h, lean, j):
    lx, ly = math.cos(lean), math.sin(lean)
    pts = [(x, y, z - 1.0), (x + lx * h * 0.06, y + ly * h * 0.06, z + h * 0.35),
           (x + lx * h * 0.18, y + ly * h * 0.18, z + h * 0.7), (x + lx * h * 0.36, y + ly * h * 0.36, z + h)]
    for i in range(3):
        F.beam(mb, pts[i], pts[i + 1], 1.7 - 0.25 * i, TRUNK if i % 2 else TRUNK_D)
    tx, ty, tz = pts[3]
    n = 7
    for i in range(n):
        a = 2 * math.pi * (i + j(0.0, 0.5)) / n
        dx, dy = math.cos(a), math.sin(a)
        r = h * j(0.2, 0.26)
        mid = (tx + dx * r, ty + dy * r, tz + h * 0.07)
        tip = (tx + dx * r * 2.1, ty + dy * r * 2.1, tz - h * j(0.1, 0.2))
        F.beam(mb, (tx, ty, tz), mid, h * 0.13, LEAF[i % 3], h=0.3)
        F.beam(mb, mid, tip, h * 0.1, LEAF[(i + 1) % 3], h=0.3)


# ISLAND about 240 across, 55 high: sand, grass and a rock peak with palms, a rocky islet beside it; origin at the waterline
def island(mb):
    j = J(9021)
    n = 16
    shape = [j(0.78, 1.2) for _ in range(n)]
    levels = [(112.0, -3.0, 0.0), (96.0, 1.2, 0.0), (76.0, 4.5, 0.15), (58.0, 9.0, 0.3), (40.0, 23.0, 0.6), (24.0, 38.0, 0.85), (9.0, 51.0, 1.0)]
    cols = [(SAND, SAND_D), (SAND_D, SAND), (GRASS, GRASS_D), (ROCK[0], ROCK[1]), (ROCK[1], ROCK[2]), (ROCK[0], ROCK[2])]
    rings = []
    for (r, z, shift) in levels:
        rings.append([(shift * 14.0 + r * shape[i] * j(0.94, 1.06) * math.cos(2 * math.pi * i / n),
                       shift * -9.0 + r * shape[i] * j(0.94, 1.06) * math.sin(2 * math.pi * i / n), z + (j(-1.5, 1.5) if z > 5 else 0.0))
                      for i in range(n)])
    for k in range(len(rings) - 1):
        zm = (levels[k][1] + levels[k + 1][1]) / 2
        for i in range(n):
            q = (i + 1) % n
            mb.face([rings[k][i], rings[k][q], rings[k + 1][q], rings[k + 1][i]], cols[k][i % 2], away=(8.0, -5.0, zm - 30.0))
    top = rings[-1]
    c = (sum(p[0] for p in top) / n, sum(p[1] for p in top) / n, 55.0)
    for i in range(n):
        mb.face([top[i], top[(i + 1) % n], c], ROCK[i % 2], hint=(0, 0, 1))
    for k in range(9):
        a = 2 * math.pi * (k + j(0.0, 0.6)) / 9
        i = int(a / (2 * math.pi) * n) % n
        r = j(62.0, 84.0) * shape[i]
        z = 1.2 + (96.0 * shape[i] - r) / (20.0 * shape[i]) * 3.3 if r > 76.0 * shape[i] else 4.5 + (76.0 * shape[i] - r) / (18.0 * shape[i]) * 4.5
        palm(mb, r * math.cos(a), r * math.sin(a), z, j(20.0, 30.0), a + j(-0.8, 0.8), j)
    F.cyl(mb, 128.0, 64.0, -3.0, 9.0, 17.0, 11.0, 7, ROCK[1], top=ROCK[0], bottom=False)
    F.cyl(mb, 131.0, 62.0, 9.0, 19.0, 9.0, 3.5, 6, ROCK[2], top=ROCK[0], bottom=False)
    F.cyl(mb, -118.0, -52.0, -3.0, 6.0, 9.0, 4.0, 6, ROCK[1], top=ROCK[0], bottom=False)
    F.cyl(mb, 70.0, -112.0, -3.0, 5.0, 7.0, 3.0, 5, ROCK[2], top=ROCK[1], bottom=False)


# WAVE 70 long (x): a low crest with a foam lip, standing on the water at z = 0
def wave(mb):
    n = 10

    def st(i):
        t = 2.0 * i / n - 1.0
        h = 2.6 * max(0.0, 1.0 - t * t) ** 0.6
        y = 6.0 * (1.0 - t * t)
        return (35.0 * t, y, h)

    for i in range(n):
        (xa, ya, ha), (xb, yb, hb) = st(i), st(i + 1)
        mb.face([(xa, ya - 5.5, -0.3), (xb, yb - 5.5, -0.3), (xb, yb, hb), (xa, ya, ha)], SEA, hint=(0, -1, 1))
        mb.face([(xa, ya, ha), (xb, yb, hb), (xb, yb + 1.1, hb * 0.6), (xa, ya + 1.1, ha * 0.6)], FOAM, hint=(0, 1, 1))
        mb.face([(xa, ya + 1.1, ha * 0.6), (xb, yb + 1.1, hb * 0.6), (xb, yb + 3.4, -0.3), (xa, ya + 3.4, -0.3)], SEA_L, hint=(0, 1, 1))


PARTS = [
    ("SpleefShipCell", cell),
    ("SpleefShipRope", rope),
    ("SpleefShipHatch", hatch),
    ("SpleefShipCargo", cargo),
    ("SpleefShipHull", hull),
    ("SpleefShipBow", bow),
    ("SpleefShipStern", stern),
    ("SpleefShipMast", mast),
    ("SpleefShipStay", stay),
    ("SpleefShipEnemy", enemy),
    ("SpleefShipIsland", island),
    ("SpleefShipWave", wave),
]
TRI_MAX = {"SpleefShipCell": 700, "SpleefShipRope": 300, "SpleefShipHatch": 200, "SpleefShipCargo": 900, "SpleefShipHull": 300,
           "SpleefShipBow": 5000, "SpleefShipStern": 8000, "SpleefShipMast": 2500, "SpleefShipStay": 1200, "SpleefShipEnemy": 7500,
           "SpleefShipIsland": 2500, "SpleefShipWave": 100}


def main():
    A.new_scene()
    objs = []
    for key, fn in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        me = ob.data
        lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
        hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
        objs.append((key, ob, lo, hi, None))
    x = 0.0
    for key, ob, lo, hi, _ in objs:
        ob.location = (x - lo[0], 0, 0)
        x += hi[0] - lo[0] + 12
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, lo, hi, _ in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "min": [round(v, 3) for v in lo], "max": [round(v, 3) for v in hi],
                    "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump({"parts": rep, "enemy_guns": {"y": ENEMY_GUNS, "z": ENEMY_GUN_Z, "x": [round(enemy_beam(y) + 3.2, 2) for y in ENEMY_GUNS]}},
                  fh, indent=1)
    for r in rep:
        print("SHIP_PART", r["key"], r["min"], r["max"], r["tris"], r["tris_ok"], r["uv_in_cells"])


if __name__ == "__main__":
    main()
