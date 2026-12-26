# -*- coding: utf-8 -*-
# spleef map "Korsan Gemisi" (parts for the code-built arena, SpleefMode.Map.PirateShip.cs): a galleon's deck at sea
# run: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefPirateShip.py
# out: Assets/_Game/Art/Resources/Party/SpleefShip<Part>.fbx, ArtSource/Maps/SpleefPirateShip.blend, SpleefPirateShip_report.json
# Blender (x, y, z) is Unity (x, z, height) once ArenaKit has turned the model. Parts keep their own origin (ArenaKit.Place
# puts it where the code says): the deck's top is z = 0, the water z = -30; the ship's plan (beam_at) is the same as Beam in the C#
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

# how far the hull stands out from the deck's edge at a height, and its strakes from the rail down
WATER, KEEL = -30.0, -36.0
HULL_OFF = [(0.0, 1.6), (-5.0, 2.4), (-6.5, 2.7), (-13.5, 4.3), (-15.0, 4.6), (-21.0, 4.8), (-22.5, 4.7), (WATER, 3.2), (KEEL, 0.4)]
HULL_BANDS = [(0.0, -1.0, RAIL), (-1.0, -5.0, OCHRE), (-5.0, -6.5, WALE), (-6.5, -13.5, BROWN[0]), (-13.5, -15.0, WALE),
              (-15.0, -21.0, BROWN[1]), (-21.0, -22.5, WALE), (-22.5, -26.5, DARK[0]), (-26.5, -28.5, TAR), (-28.5, WATER, WHITE), (WATER, KEEL, WHITE_D)]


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
    j = J(seed)
    x = min(p[0] for p in poly)
    end = max(p[0] for p in poly)
    while x < end - 1e-6:
        strip = A.clip_poly(poly, 0, x, True)
        if len(strip) >= 3:
            strip = A.clip_poly(strip, 0, x + w, False)
        if len(strip) >= 3:
            j(0, len(cols) - 0.001)  # drawn to keep the stream
            mb.face([(p[0], p[1], z) for p in strip], cols[0], hint=(0, 0, 1))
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
            j(0, len(PLANK) - 0.001)  # drawn to keep the stream
            F.b2(mb, x0, x1, y0, y1, bed, 0.0, PLANK[0], skip=("-z",))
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


HALF = 100.0
BOW_END, STERN_END = 162.0, -170.0
QUARTER, POOP_AT = -136.0, 25.0
FORE_DECK, QUARTER_DECK = 12.0, 14.0
# the bulwark stands on these stretches of a side (share of HALF); between them the deck is open to the sea. Same as Rails in the C#
RAILS = [(-1.0, -0.78), (-0.56, -0.34), (-0.1, 0.1), (0.34, 0.56), (0.78, 1.0)]
RAIL_TOP = 1.9


def beam_at(y):
    """Half the deck's width; SpleefMode.Map.PirateShip.cs: Beam."""
    u = y / HALF
    if u > 1.0:
        t = min(1.0, (y - HALF) / (BOW_END - HALF))
        return 38.7 * max(0.0, 1.0 - 0.76 * t - 0.24 * t ** 2.5)
    if u < -1.0:
        return 47.2 - 14.0 * (1.0 - math.exp(-0.296 * (-HALF - y) / 14.0))
    if u > -0.1:
        return 60.5 * (1.0 - 0.36 * ((u + 0.1) / 1.1) ** 2.4)
    return 60.5 * (1.0 - 0.22 * ((-0.1 - u) / 0.9) ** 2)


def stations():
    ys = [STERN_END, -160.0, -148.0, QUARTER, -124.0, -112.0, -100.0]
    ys += [-100.0 + 200.0 * i / 25 for i in range(1, 26)]
    return ys + [108.0, 118.0, 128.0, 138.0, 146.0, 153.0, 158.0, 161.0, BOW_END]


def sheer(y):
    return 11.0 * max(0.0, (abs(y) - 80.0) / 88.0) ** 1.5


def skin(y, z):
    """A point of the outside: y along the ship, z 0 at the deck's edge (the sheer lifts it) down to KEEL, over 0 straight up."""
    d = max(0.0, -z / 36.0)
    ends = max(0.0, min(1.0, (BOW_END - y) / 40.0)) ** 0.5
    x = beam_at(y) + (hull_off(z) if z <= 0.0 else 1.6 - 0.11 * z) * ends
    fine = max(0.0, (y - 60.0) / 102.0)
    x *= 1.0 - 0.55 * d ** 1.3 * fine ** 1.4
    if y < -110.0:
        x *= 1.0 - 0.35 * d ** 2 * (-110.0 - y) / 60.0
    yy = y - 20.0 * d * fine ** 2 + (7.0 * d ** 1.5 * ((-110.0 - y) / 60.0) if y < -110.0 else 0.0)
    return max(0.0, x), yy, z + sheer(y) * (max(0.0, 1.0 + z / 30.0) if z <= 0.0 else 1.0)


def inner(y, z):
    """The hold's side: under the deck's edge, drawn in where the hull is finer than that."""
    return min(beam_at(y) + 0.3, skin(y, z)[0] - 0.9)


def both(mb, pts, col, out):
    """A face of the ship's right side and its mirror image."""
    mb.face(pts, col, hint=out)
    mb.face([(-p[0], p[1], p[2]) for p in pts], col, hint=(-out[0], out[1], out[2]))


def strip(mb, y0, y1, z0, z1, col, proud=0.0):
    (xa, ya, za), (xb, yb, zb) = skin(y0, z0), skin(y1, z0)
    (xc, yc, zc), (xd, yd, zd) = skin(y1, z1), skin(y0, z1)
    both(mb, [(xa + proud, ya, za), (xb + proud, yb, zb), (xc + proud, yc, zc), (xd + proud, yd, zd)], col, (1.0, 0.4 if y0 > 90 else 0.0, 0.0))


def railed(y):
    u = y / HALF
    return any(a - 1e-6 <= u <= b + 1e-6 for a, b in RAILS)


def shell(mb):
    ys = stations()
    for k in range(len(ys) - 1):
        y0, y1 = ys[k], ys[k + 1]
        for (za, zb, col) in HULL_BANDS:
            wale = col == WALE
            strip(mb, y0, y1, za, zb, col, 0.55 if wale else 0.0)
            if wale:
                for (z, up) in ((za, 1), (zb, -1)):
                    a, b = skin(y0, z), skin(y1, z)
                    both(mb, [a, b, (b[0] + 0.55, b[1], b[2]), (a[0] + 0.55, a[1], a[2])], WALE, (0, 0, up))
        # foam where the sea meets it
        a, b = skin(y0, WATER), skin(y1, WATER)
        both(mb, [(a[0], a[1], WATER + 0.55), (b[0], b[1], WATER + 0.55), (b[0] + 3.4, b[1] + (1.5 if y1 > 100 else 0), WATER + 0.35),
                  (a[0] + 3.4, a[1] + (1.5 if y0 > 100 else 0), WATER + 0.35)], FOAM, (0, 0, 1))
        # the inside of the hold, seen through the holes, and its floor
        if -HALF - 1e-6 <= y0 and y1 <= HALF + 1e-6:
            wa, wb = beam_at(y0) + 0.3, beam_at(y1) + 0.3
            for (za, zb) in ((KEEL, WATER), (WATER, -15.0), (-15.0, -0.3)):
                both(mb, [(inner(y0, za), y0, za), (inner(y1, za), y1, za), (inner(y1, zb), y1, zb), (inner(y0, zb), y0, zb)], INNER, (-1, 0, 0))
            fa, fb = inner(y0, -33.0), inner(y1, -33.0)
            mb.face([(-fa, y0, -33.0), (fa, y0, -33.0), (fb, y1, -33.0), (-fb, y1, -33.0)], JOIST, hint=(0, 0, 1))
            if k % 2:
                for s in (-1, 1):
                    F.beam(mb, (s * (inner(y0, KEEL) - 0.6), y0, KEEL), (s * (wa - 0.6), y0, -0.6), 1.4, WOOD_DD)
            # waterway: from the breaking planks out to the skin
            both(mb, [(wa - 0.5, y0, -0.12), (wb - 0.5, y1, -0.12), (skin(y1, 0)[0], y1, -0.02), (skin(y0, 0)[0], y0, -0.02)], RAIL, (0, 0, 1))


def bulwarks(mb):
    """Along the deck: panelled, capped, with a post at each end and a little gun looking out."""
    for (u0, u1) in RAILS:
        n = 4
        ys = [HALF * (u0 + (u1 - u0) * i / n) for i in range(n + 1)]
        for i in range(n):
            y0, y1 = ys[i], ys[i + 1]
            top0, top1 = RAIL_TOP + sheer(y0) * 1.4, RAIL_TOP + sheer(y1) * 1.4
            xa, xb = skin(y0, 0)[0], skin(y1, 0)[0]
            ia, ib = beam_at(y0) + 0.35, beam_at(y1) + 0.35
            both(mb, [(xa, y0, -0.1), (xb, y1, -0.1), (xb, y1, top1), (xa, y0, top0)], RED, (1, 0, 0))
            both(mb, [(ia, y0, -0.1), (ib, y1, -0.1), (ib, y1, top1), (ia, y0, top0)], OCHRE_D, (-1, 0, 0))
            both(mb, [(ia - 0.25, y0, top0 + 0.3), (ib - 0.25, y1, top1 + 0.3), (xb + 0.35, y1, top1 + 0.3), (xa + 0.35, y0, top0 + 0.3)], RAIL, (0, 0, 1))
            both(mb, [(xa + 0.35, y0, top0), (xb + 0.35, y1, top1), (xb + 0.35, y1, top1 + 0.3), (xa + 0.35, y0, top0 + 0.3)], RAIL, (1, 0, 0))
            both(mb, [(ia - 0.25, y0, top0), (ib - 0.25, y1, top1), (ib - 0.25, y1, top1 + 0.3), (ia - 0.25, y0, top0 + 0.3)], RAIL, (-1, 0, 0))
            both(mb, [(xa + 0.08, y0, 0.6), (xb + 0.08, y1, 0.6), (xb + 0.08, y1, 0.95), (xa + 0.08, y0, 0.95)], GOLD_D, (1, 0, 0))
        for y in (ys[0], ys[-1]):
            top = RAIL_TOP + sheer(y) * 1.4 + 0.75
            for s in (-1, 1):
                F.bs(mb, s * (beam_at(y) + 0.1), s * (skin(y, 0)[0] + 0.4), y - 0.45, y + 0.45, -0.3, top, WOOD_DD, top=GOLD_D)


def gun_ports(mb):
    for (z0, z1, first, step) in ((-12.2, -8.4, -104.0, 13.0), (-20.0, -16.6, -97.5, 13.0)):
        y = first
        while y < 112.0:
            for s in (-1, 1):
                def at(yy, z, out=0.0):
                    q = skin(yy, z)
                    return (s * (q[0] + out), q[1], q[2])
                h = 1.9
                mb.face([at(y - h, z0, 0.08), at(y + h, z0, 0.08), at(y + h, z1, 0.08), at(y - h, z1, 0.08)], PORT, hint=(s, 0, 0))
                for (a, b) in ((at(y - h, z0, .15), at(y - h, z1, .15)), (at(y + h, z0, .15), at(y + h, z1, .15)), (at(y - h, z0, .15), at(y + h, z0, .15))):
                    F.beam(mb, a, b, 0.5, RED, h=0.5)
                a, b = at(y - h, z1, 0.1), at(y + h, z1, 0.1)
                la, lb = at(y - h, z1 + 0.9, 3.0), at(y + h, z1 + 0.9, 3.0)
                mb.face([a, b, lb, la], BROWN[1], hint=(0, 0, 1))
                mb.face([(p[0], p[1], p[2] - 0.25) for p in (a, b, lb, la)], RED, hint=(0, 0, -1))
                m = at(y, (z0 + z1) / 2 - 0.3)
                x0 = m[0]
                st = [(x0 - s * 0.4, 0.95), (x0 + s * 2.3, 0.85), (x0 + s * 3.8, 0.72), (x0 + s * 3.8, 0.95), (x0 + s * 4.3, 0.95)]
                F.loftX(mb, st if s > 0 else list(reversed(st)), m[1], m[2], 8, lambda i, k: IRON,
                        cap1=BORE if s > 0 else None, cap0=BORE if s < 0 else None)
            y += step


def castle(mb, ys, z1, cols, seed, front):
    """A deck raised on the hull from ys[0] on: its sides, its rail with balusters, its planks."""
    levels = [0.0, z1 * 0.5, z1, z1 + 1.0]
    for k in range(len(ys) - 1):
        y0, y1 = ys[k], ys[k + 1]
        low = [min(1.0, sheer(y) / max(z1, 1.0)) for y in (y0, y1)]
        def pt(y, z):
            q = skin(y, z)
            return (q[0], y, max(z, sheer(y) - 0.05))
        for i in range(3):
            both(mb, [pt(y0, levels[i]), pt(y1, levels[i]), pt(y1, levels[i + 1]), pt(y0, levels[i + 1])], cols[i], (1.0, 0.4 if front else 0.0, 0.0))
        a, b = pt(y0, z1 + 1.0), pt(y1, z1 + 1.0)
        n = max(1, int(abs(y1 - y0) / 3.0))
        for i in range(n):
            t = (i + 0.5) / n
            x, y = a[0] + (b[0] - a[0]) * t - 0.4, y0 + (y1 - y0) * t
            if x > 1.0:
                for s in (-1, 1):
                    F.cyl(mb, s * x, y, z1 + 1.0, z1 + 3.0, 0.32, 0.32, 4, OCHRE, bottom=False)
        for s in (-1, 1):
            F.beam(mb, (s * (a[0] - 0.4), y0, z1 + 3.2), (s * (b[0] - 0.4), y1, z1 + 3.2), 1.1, RAIL, h=0.5)
        both(mb, [(a[0] - 0.9, y0, z1 + 1.0), (b[0] - 0.9, y1, z1 + 1.0), (b[0], y1, z1 + 1.0), (a[0], y0, z1 + 1.0)], RAIL, (0, 0, 1))
        both(mb, [(a[0] - 0.9, y0, z1), (b[0] - 0.9, y1, z1), (b[0] - 0.9, y1, z1 + 1.0), (a[0] - 0.9, y0, z1 + 1.0)], OCHRE_D, (-1, 0, 0))
        mb.face([(-a[0], y0, z1), (a[0], y0, z1), (b[0], y1, z1), (-b[0], y1, z1)], PLANK[0], hint=(0, 0, 1))
        # a gilt line along the side
        both(mb, [(pt(y0, z1)[0] + 0.15, y0, z1 - 0.5), (pt(y1, z1)[0] + 0.15, y1, z1 - 0.5), (pt(y1, z1)[0] + 0.15, y1, z1), (pt(y0, z1)[0] + 0.15, y0, z1)],
             GOLD_D, (1, 0, 0))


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


class Turned:
    """Builds the same thing turned half round about a point of the ship's middle line."""
    def __init__(self, mb, y):
        self.mb, self.y = mb, y

    def _p(self, p):
        return (-p[0], self.y - p[1], p[2])

    def face(self, pts, col, hint=None, away=None):
        kw = {}
        if hint is not None:
            kw["hint"] = (-hint[0], -hint[1], hint[2])
        if away is not None:
            kw["away"] = self._p(away)
        self.mb.face([self._p(p) for p in pts], col, **kw)


def bulkhead(mb, half, z0, z1, bays, door_bays, lanterns, stairs=False):
    """A castle's wall across the ship, on y = 0 and looking to -y."""
    h = z1 - z0
    wall = 0.0
    zs = [z0, z0 + h * 0.34, z0 + h * 0.66, z0 + h * 0.86, z1]
    cols = [WOOD, WOOD_D, WOOD, RED]
    for k in range(4):
        mb.face([(-half, wall, zs[k]), (half, wall, zs[k]), (half, wall, zs[k + 1]), (-half, wall, zs[k + 1])], cols[k], hint=(0, -1, 0))
    F.b2(mb, -half, half, wall - 0.35, wall, zs[3] - 0.3, zs[3] + 0.3, GOLD_D, skip=("+y",))
    F.b2(mb, -half, half, wall - 0.7, wall, z1 - 0.6, z1, RAIL, skip=("+y",))
    bw = 2 * half / bays
    for b in range(bays + 1):
        x = -half + b * bw
        F.b2(mb, max(-half, x - 0.8), min(half, x + 0.8), wall - 0.75, wall, z0, zs[3] - 0.3, WOOD_DD, skip=("+y", "-z"), top=GOLD_D)
    for b in range(bays):
        cx = -half + (b + 0.5) * bw
        if b in door_bays:
            door(mb, cx, wall, z0, min(7.0, bw * 0.6), h * 0.62)
        else:
            window(mb, cx, wall, z0 + h * 0.3, min(5.0, bw * 0.45), h * 0.34)
    n = int(round(2 * half / 4.0))
    for i in range(n + 1):
        x = -half + i * (2 * half / n)
        F.b2(mb, x - 0.3, x + 0.3, wall - 0.55, wall + 0.05, z1, z1 + 3.0, OCHRE, skip=("-z", "+z"))
    F.b2(mb, -half, half, wall - 0.75, wall + 0.25, z1 + 3.0, z1 + 3.5, RAIL)
    for x in lanterns:
        F.b2(mb, x - 0.4, x + 0.4, wall - 0.65, wall + 0.15, z1 + 3.5, z1 + 6.5, IRON, skip=("-z",))
        F.cyl(mb, x, wall - 0.25, z1 + 6.5, z1 + 9.6, 1.2, 1.5, 6, GLOW, top=IRON_L, bcol=IRON)
        F.cyl(mb, x, wall - 0.25, z1 + 9.6, z1 + 11.0, 1.8, 0.25, 6, IRON)


def under_deck(mb, half, y, way):
    at = HALF if y > 0 else -HALF
    ring = [(min(half, inner(at, z)), z) for z in (KEEL, WATER, -15.0)] + [(half, 0.0)]
    mb.face([(-x, y, z) for x, z in ring] + [(x, y, z) for x, z in reversed(ring)], INNER, hint=(0, way, 0))


def transom(mb):
    """The stern's face: raked tiers of lit windows between gilt bands, quarter lights, an arched taffrail, three lanterns."""
    def edge(z):
        q = skin(STERN_END, z)
        return q[0], q[1] - (0.16 * z if z > 0 else 0.0), max(q[2], z)
    zs = [KEEL, WATER, -22.0, -14.0, -5.0, 0.0, 13.0, POOP_AT + 1.0]
    cols = [WHITE_D, TAR, DARK[0], BROWN[1], RED_DD, RED_D, RED]
    for k in range(len(zs) - 1):
        a, b = edge(zs[k]), edge(zs[k + 1])
        mb.face([(-a[0], a[1], a[2]), (a[0], a[1], a[2]), (b[0], b[1], b[2]), (-b[0], b[1], b[2])], cols[k], hint=(0, -1, 0))
    for (z0, z1, n, share) in ((-12.0, -7.0, 7, 0.84), (3.6 + sheer(STERN_END) * 0.0, 9.6, 7, 0.86), (15.0, 21.5, 5, 0.8)):
        a, b = edge(z0), edge(z1)
        w = min(a[0], b[0]) * share
        y = min(a[1], b[1]) - 0.5
        F.b2(mb, -w - 2.0, w + 2.0, y - 1.6, y + 3.0, z0 - 2.0, z0 - 0.9, GOLD_D, skip=("+y",))
        F.b2(mb, -w - 1.2, w + 1.2, y - 0.6, y + 3.0, z1 + 0.6, z1 + 1.5, GOLD, skip=("+y",))
        F.b2(mb, -w, w, y, y + 3.0, z0 - 0.9, z1 + 0.6, DOOR, skip=("+y",))
        bw = 2 * w / n
        for i in range(n):
            x = -w + (i + 0.5) * bw
            hw = bw * 0.36
            mb.face([(x - hw, y - 0.08, z0), (x + hw, y - 0.08, z0), (x + hw, y - 0.08, z1 - 1.0), (x, y - 0.08, z1), (x - hw, y - 0.08, z1 - 1.0)], GLOW, hint=(0, -1, 0))
            F.b2(mb, x - 0.14, x + 0.14, y - 0.25, y - 0.05, z0, z1 - 0.2, DOOR, skip=("+y",))
            F.b2(mb, x - hw, x + hw, y - 0.25, y - 0.05, (z0 + z1) / 2 - 0.4, (z0 + z1) / 2 - 0.1, DOOR, skip=("+y",))
        for i in range(n + 1):
            x = -w + i * bw
            F.b2(mb, x - 0.55, x + 0.55, y - 0.7, y, z0 - 0.9, z1 + 0.6, GOLD_D, skip=("+y", "+z", "-z"))
    # the taffrail over the poop: an arch with a gilt rim, a bone emblem in its middle
    top = edge(POOP_AT)
    w, y = top[0] - 0.5, top[1]
    n = 12
    def arch(i, more=0.0):
        t = 2.0 * i / n - 1.0
        return (w * t, y, POOP_AT + 3.4 + (7.0 + more) * max(0.0, 1.0 - t * t) ** 0.7)
    for i in range(n):
        p, q = arch(i), arch(i + 1)
        for (d, hint, col) in ((-0.5, -1, RED_D), (0.7, 1, WOOD_D)):
            mb.face([(p[0], y + d, POOP_AT), (q[0], y + d, POOP_AT), (q[0], y + d, q[2]), (p[0], y + d, p[2])], col, hint=(0, hint, 0))
        F.beam(mb, (p[0], y + 0.1, p[2]), (q[0], y + 0.1, q[2]), 1.9, GOLD, h=0.9)
    F.cylY(mb, 0.0, POOP_AT + 4.6, y - 1.1, y - 0.4, 2.7, 10, BONE)
    for d in (-1, 1):
        F.b2(mb, d * 1.05 - 0.6, d * 1.05 + 0.6, y - 1.3, y - 1.0, POOP_AT + 4.6, POOP_AT + 5.9, PORT)
        F.beam(mb, (-d * 5.6, y - 0.75, POOP_AT + 1.6), (d * 5.6, y - 0.75, POOP_AT + 7.0), 0.9, BONE, h=0.4)
    for x in (-24.0, 0.0, 24.0):
        z = POOP_AT + 3.4 + 7.0 * (1.0 - (x / w) ** 2) ** 0.7
        F.beam(mb, (x, y + 0.2, z - 1.0), (x, y - 2.2, z + 5.0), 0.8, IRON)
        F.cyl(mb, x, y - 2.2, z + 5.0, z + 5.8, 2.4, 2.8, 6, GOLD_D)
        F.cyl(mb, x, y - 2.2, z + 5.8, z + 11.0, 2.2, 2.7, 6, GLOW, bottom=False)
        F.cyl(mb, x, y - 2.2, z + 11.0, z + 14.0, 3.3, 0.5, 6, GOLD_D)
    # rudder
    r0, r1 = edge(-8.0), edge(KEEL)
    F.beam(mb, (0.0, r0[1] - 1.6, -8.0), (0.0, r1[1] - 1.6, KEEL), 1.6, WOOD_DD, h=5.0)
    # quarter lights: little bays on both sides under the poop
    for s in (-1, 1):
        for (z0, z1) in ((3.0, 10.0), (15.0, 21.0)):
            x = skin(-158.0, z0)[0]
            F.bs(mb, s * (x - 1.0), s * (x + 2.4), -166.0, -150.0, z0 - 1.4, z0, GOLD_D)
            F.bs(mb, s * (x - 1.0), s * (x + 1.8), -165.0, -151.0, z0, z1, DOOR)
            for yy in (-162.4, -158.0, -153.6):
                xx = s * (x + 1.88)
                mb.face([(xx, yy - 1.6, z0 + 0.8), (xx, yy + 1.6, z0 + 0.8), (xx, yy + 1.6, z1 - 0.8), (xx, yy - 1.6, z1 - 0.8)], GLOW, hint=(s, 0, 0))
            F.bs(mb, s * (x - 1.0), s * (x + 2.4), -166.0, -150.0, z1, z1 + 1.0, GOLD_D)


def shrouds(mb, y, z, head, spread, n=5):
    """The mast's side ropes with their ladder, from the platform out to the channels on the ship's side."""
    for s in (-1, 1):
        feet = []
        for i in range(n):
            yy = y - 3.0 - 3.2 * i
            feet.append((s * (max(skin(yy, 0.0)[0], 1.0) + spread), yy, z))
        top = (s * 1.6, y, head)
        F.bs(mb, feet[0][0] - s * 2.6, feet[0][0] + s * 0.6, y - 4.0 - 3.2 * n, y - 1.0, z - 0.6, z, WOOD_DD)
        for f in feet:
            F.beam(mb, top, f, 0.42, TARRED)
        for r in range(1, 9):
            t = r / 9.0
            a, b = feet[0], feet[-1]
            F.beam(mb, tuple(top[i] + (a[i] - top[i]) * t for i in range(3)), tuple(top[i] + (b[i] - top[i]) * t for i in range(3)), 0.28, TARRED)


def jib(mb, tack, head, clew, col):
    m = tuple((head[i] + clew[i]) / 2 for i in range(3))
    belly = (m[0] + 4.0, m[1], m[2])
    for t in ([tack, belly, head], [tack, clew, belly]):
        sheet(mb, t, col, SAIL_BACK, (1, 0, 0), gap=0.12)


# GALLEON 332 long (y), 128 wide: the whole ship round the floor but for its masts and sails above; origin at the middle of the deck's top
def galleon(mb):
    shell(mb)
    bulwarks(mb)
    gun_ports(mb)
    transom(mb)
    ys = stations()
    bow = [y for y in ys if y >= HALF - 1e-6]
    castle(mb, bow, FORE_DECK, [RED_D, RED, OCHRE], 311, True)
    castle(mb, [y for y in ys if QUARTER - 1e-6 <= y <= -HALF + 1e-6], QUARTER_DECK, [RED_D, RED, OCHRE], 517, False)
    castle(mb, [y for y in ys if y <= QUARTER + 1e-6], POOP_AT, [RED_D, RED, OCHRE], 523, False)
    w = beam_at(HALF) + 1.0
    bulkhead(Moved(mb, HALF), w, 0.0, FORE_DECK, 5, (1, 3), (-w * 0.8, w * 0.8))
    under_deck(mb, w, HALF + 0.05, -1)
    w = beam_at(-HALF) + 1.0
    bulkhead(Turned(mb, -HALF), w, 0.0, QUARTER_DECK, 7, (1, 5), (-w * 0.85, -w * 0.3, w * 0.3, w * 0.85))
    under_deck(mb, w, -HALF - 0.05, 1)
    w = beam_at(QUARTER) + 0.5
    bulkhead(Turned(mb, QUARTER), w, QUARTER_DECK, POOP_AT, 5, (2,), (-w * 0.85, w * 0.85))
    # the wheel on the quarterdeck
    F.cylY(mb, 0.0, QUARTER_DECK + 4.2, QUARTER + 9.6, QUARTER + 10.2, 3.0, 12, WOOD, cap=WOOD_D)
    F.cylY(mb, 0.0, QUARTER_DECK + 4.2, QUARTER + 9.3, QUARTER + 10.5, 2.2, 12, WOOD_DD, cap=PORT)
    for i in range(4):
        a = math.pi * i / 4
        F.beam(mb, (-4.0 * math.cos(a), QUARTER + 9.9, QUARTER_DECK + 4.2 - 4.0 * math.sin(a)), (4.0 * math.cos(a), QUARTER + 9.9, QUARTER_DECK + 4.2 + 4.0 * math.sin(a)), 0.4, GOLD_D)
    F.b2(mb, -0.8, 0.8, QUARTER + 7.0, QUARTER + 9.4, QUARTER_DECK, QUARTER_DECK + 4.6, WOOD_DD)
    # capstan and boats' hatch on the forecastle
    F.cyl(mb, 0.0, 118.0, FORE_DECK, FORE_DECK + 3.4, 2.6, 2.0, 8, WOOD_DD, top=WOOD)
    F.cyl(mb, 0.0, 118.0, FORE_DECK + 3.4, FORE_DECK + 4.4, 2.8, 2.8, 8, RAIL, top=WOOD_D)
    # the head: stem, beak, figurehead, bowsprit
    F.beam(mb, (0.0, BOW_END - 19.0, KEEL), (0.0, BOW_END + 0.6, 6.0), 2.2, WALE, h=2.6)
    F.beam(mb, (0.0, BOW_END - 4.0, -9.0), (0.0, BOW_END + 17.0, 7.0), 2.4, BROWN[0], h=3.2)
    F.beam(mb, (0.0, BOW_END - 4.0, -3.0), (0.0, BOW_END + 16.0, 9.0), 2.0, GOLD_D, h=1.0)
    for s in (-1, 1):
        F.beam(mb, (s * 7.0, BOW_END - 8.0, 6.0), (s * 1.0, BOW_END + 15.0, 9.5), 0.8, GOLD_D, h=0.8)
        F.beam(mb, (s * 8.0, BOW_END - 9.0, 1.0), (s * 1.0, BOW_END + 14.0, 6.0), 0.8, RAIL, h=0.8)
        # anchors hung at the bow
        x = skin(138.0, -3.0)[0] + 1.6
        F.beam(mb, (s * x, 138.0, 8.0), (s * x, 138.0, -9.0), 0.9, IRON)
        F.beam(mb, (s * x, 133.0, -5.5), (s * x, 138.0, -9.0), 0.9, IRON)
        F.beam(mb, (s * x, 143.0, -5.5), (s * x, 138.0, -9.0), 0.9, IRON)
        F.beam(mb, (s * (x - 2.0), 138.0, 5.5), (s * (x + 2.0), 138.0, 5.5), 1.0, WOOD_DD)
    fy = BOW_END + 17.0
    F.loftX(mb, [(-1.5, 1.6), (0.0, 2.3), (1.5, 1.6)], fy + 1.0, 9.0, 7, lambda i, k: GOLD, cap0=GOLD_D, cap1=GOLD_D)
    F.cyl(mb, 0.0, fy + 2.4, 10.2, 13.4, 1.3, 1.6, 8, GOLD, top=GOLD_D)
    for s in (-1, 1):
        F.beam(mb, (s * 1.3, fy + 1.0, 10.4), (s * 3.0, fy - 5.0, 14.0), 0.7, GOLD, h=2.6)
    sprit0, sprit1 = (0.0, 138.0, FORE_DECK + 1.0), (0.0, 226.0, 45.0)
    F.beam(mb, sprit0, sprit1, 3.0, MAST, h=3.0)
    def on(t):
        return tuple(sprit0[i] + (sprit1[i] - sprit0[i]) * t for i in range(3))
    # sprit sail yard, and three jibs to the fore mast
    c = on(0.72)
    F.beam(mb, (-24.0, c[1], c[2] - 1.5), (24.0, c[1], c[2] - 1.5), 1.2, MAST_D)
    a, b = on(0.98), on(0.62)
    for (t, z, back, col) in ((0.98, 118.0, 0.52, SAIL[0]), (0.74, 92.0, 0.34, SAIL[2])):
        tack = on(t)
        head = (0.0, 66.0 + (4.0 if z > 100 else 8.0), z)
        F.beam(mb, tack, head, 0.4, ROPE_D)
        clew = (3.0, 84.0 if z > 100 else 78.0, 48.0 if z > 100 else 34.0)
        m = lambda p, q, r: tuple(p[i] + (q[i] - p[i]) * r for i in range(3))
        jib(mb, m(tack, head, 0.06), m(tack, head, 0.9), clew, col)
        F.beam(mb, clew, (22.0, 104.0, FORE_DECK + 3.4), 0.35, ROPE_D)
    F.beam(mb, (0.0, -128.0, 118.0), (0.0, STERN_END + 2.0, POOP_AT + 9.0), 0.4, TARRED)
    # each mast's foot down through the hold, its ropes
    for (y, z, r) in ((62.0, 0.0, 2.6), (-55.0, 0.0, 2.6)):
        F.cyl(mb, 0.0, y, -33.0, z, r, r, 8, MAST, bottom=False)
    shrouds(mb, 62.0, 1.0, 55.0, 2.0)
    shrouds(mb, -55.0, 1.0, 55.0, 2.0)
    shrouds(mb, -118.0, QUARTER_DECK + 2.0, QUARTER_DECK + 40.0, 0.4, 4)


class Moved:
    def __init__(self, mb, y):
        self.mb, self.y = mb, y

    def face(self, pts, col, hint=None, away=None):
        kw = {}
        if hint is not None:
            kw["hint"] = hint
        if away is not None:
            kw["away"] = (away[0], away[1] + self.y, away[2])
        self.mb.face([(p[0], p[1] + self.y, p[2]) for p in pts], col, **kw)


def sail(mb, P, s, z_top, hw, drop, belly, cols, back, y0=2.2, nx=10, nz=5):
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


def mast_at(mb, ox, oy, oz, s, sail_cols, sail_back, flag, emblem, ratlines=7, ropes=True):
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
        if low is None and not ropes:
            pass
        elif low is None:
            F.beam(mb, a, P(-half - 4.0, -5.0, 0.0), 0.4 * s, ROPE_D)
            F.beam(mb, b, P(half + 4.0, -5.0, 0.0), 0.4 * s, ROPE_D)
        else:
            F.beam(mb, a, P(-low[1], 2.2, low[0]), 0.35 * s, ROPE_D)
            F.beam(mb, b, P(low[1], 2.2, low[0]), 0.35 * s, ROPE_D)
        low = (zy, half)
    for sx in (-1, 1) if ropes else ():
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
    mast_at(mb, 0.0, 0.0, 0.0, 1.0, SAIL, SAIL_BACK, BLACK, True, ropes=False)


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
            mb.face([rings[k][i], rings[k][q], rings[k + 1][q], rings[k + 1][i]], cols[k][0], away=(8.0, -5.0, zm - 30.0))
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
    ("SpleefShipGalleon", galleon),
    ("SpleefShipMast", mast),
    ("SpleefShipStay", stay),
    ("SpleefShipEnemy", enemy),
    ("SpleefShipIsland", island),
    ("SpleefShipWave", wave),
]
TRI_MAX = {"SpleefShipCell": 700, "SpleefShipRope": 300, "SpleefShipHatch": 200, "SpleefShipCargo": 900, "SpleefShipGalleon": 26000,
           "SpleefShipMast": 2500, "SpleefShipStay": 1200, "SpleefShipEnemy": 7500,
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
