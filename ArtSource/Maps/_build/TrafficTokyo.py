# -*- coding: utf-8 -*-
# TRAFIKTE SAKLAMBAC map 4 - "Neon Tokyo" (docs/MapPlan.md 3.19.4): a Tokyo-style city at rainy night. Towers and pencil
# buildings hung with neon, izakaya fronts, lantern strings, vending machines, four LED towers round a scramble crossing,
# and the elevated ring expressway (20 m pieces, a curved corner, portal frames over the streets, ramps).
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/TrafficTokyo.py
# Out:   Assets/_Game/Art/Resources/Party/TrafficTokyo*.fbx, ArtSource/Maps/TrafficTokyo.blend, ArtSource/Maps/_build/TrafficTokyo_report.json
# Sizes are (X, Y, Z) = Unity box (x, z, y). A model's front is Blender +Y (ArenaKit turns it to the box's +Z), its +X stays
# the box's +X. The expressway numbers are mirrored in TrafficTokyo.cs (DeckHalf, DeckTop, ArcRadius, RampRun...).
import bpy, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "TrafficTokyo.blend")
OUT_REPORT = os.path.join(HERE, "TrafficTokyo_report.json")

DARK = "#232428"
DARK2 = "#26262E"
DARK3 = "#2A2A2E"
CONC = "#6B6B70"
CONC_D = "#4A4D55"
CONC_L = "#8C8C8C"
ASPH = "#29292E"
GLASS = "#3B4F60"
LIT = "#FFE27A"
LIT2 = "#FFF2BF"
PINK = "#FF2BD6"
MAG = "#F2268C"
CYAN = "#22E6FF"
BLUE = "#4D99FF"
PUR = "#B859FF"
VIO = "#7A3CFF"
ORNG = "#FF591A"
RED = "#E63326"
RED_D = "#9E2E24"
WHITE = "#F2F2F7"
YEL = "#F5CC1A"
STEEL = "#6B7380"
STEEL_D = "#3A3C41"
GREEN = "#337342"
WOOD = "#5E3419"
BLACK = "#121214"
NEONS = (PINK, CYAN, ORNG, PUR, MAG, BLUE, YEL)
WINDOWS = (LIT, GLASS, GLASS, LIT2, GLASS, BLUE, LIT, GLASS)

# The expressway (as in TrafficTokyo.cs).
HALF = 7.0
GIRDER = 0.45
DECK = 1.0        # the road surface above the model's bottom
RAIL = 1.4        # the rail's top above the road
ARC_IN = 37.0
ARC_OUT = 51.0
ARC_R = 44.0
H = 6.6
RAMP_RUN = 54.5
RAMP_PAD = 4.0


def hash01(i, salt=0):
    v = math.sin(i * 12.9898 + salt * 78.233) * 43758.5453
    return v - math.floor(v)


def pick(cols, i, salt=0):
    return cols[int(hash01(i, salt) * len(cols)) % len(cols)]


# ---------------- On a wall ----------------

def quad(mb, side, d, a0, a1, z0, z1, col):
    """A single face on the wall plane at +-d of an axis: side "+x", "-x", "+y", "-y"; a runs along the wall."""
    if side == "+y":
        pts, hint = [(a0, d, z0), (a1, d, z0), (a1, d, z1), (a0, d, z1)], (0, 1, 0)
    elif side == "-y":
        pts, hint = [(a0, -d, z0), (a1, -d, z0), (a1, -d, z1), (a0, -d, z1)], (0, -1, 0)
    elif side == "+x":
        pts, hint = [(d, a0, z0), (d, a1, z0), (d, a1, z1), (d, a0, z1)], (1, 0, 0)
    else:
        pts, hint = [(-d, a0, z0), (-d, a1, z0), (-d, a1, z1), (-d, a0, z1)], (-1, 0, 0)
    mb.face(pts, col, hint=hint)


def window_grid(mb, side, d, a0, a1, z0, z1, cols, rows, salt, palette=WINDOWS, fill=0.72):
    da = (a1 - a0) / cols
    dz = (z1 - z0) / rows
    for r in range(rows):
        for c in range(cols):
            col = pick(palette, c * 31 + r * 7, salt)
            if hash01(c * 13 + r * 5, salt + 3) > 0.85:
                col = DARK3
            x0 = a0 + c * da + da * (1 - fill) / 2
            z = z0 + r * dz + dz * 0.2
            quad(mb, side, d, x0, x0 + da * fill, z, z + dz * 0.6, col)


GLYPHS = {
    "to": ((.4, 0, .4, 1), (.4, .55, .9, .35)),
    "ni": ((.2, .75, .8, .75), (.05, .2, .95, .2)),
    "ra": ((.2, .85, .8, .85), (.1, .55, .9, .55), (.9, .55, .4, 0)),
    "me": ((.8, 1, .2, 0), (.2, .75, .85, .2)),
    "n": ((.2, .8, .4, .65), (.1, .1, .9, .75)),
    "ka": ((.1, .7, .9, .7), (.9, .7, .8, 0), (.5, 1, .3, 0)),
    "ro": ((.1, .9, .9, .9), (.1, .9, .1, .1), (.9, .9, .9, .1), (.1, .1, .9, .1)),
    "ko": ((.1, .9, .9, .9), (.9, .9, .9, .1), (.1, .1, .9, .1)),
    "sa": ((.05, .65, .95, .65), (.3, 1, .3, .35), (.7, 1, .7, .2), (.7, .2, .4, 0)),
    "ki": ((.1, .75, .9, .75), (.1, .45, .9, .45), (.35, 1, .6, 0)),
}
GLYPH_KEYS = tuple(GLYPHS.keys())


def glyph(mb, side, d, a, z, size, name, col, flip=False):
    """Bar strokes of one sign, each a little further out so crossing strokes never share a plane."""
    w = size * 0.075
    for i, (x0, y0, x1, y1) in enumerate(GLYPHS[name]):
        ax0 = a + (x0 - 0.5) * size * (-1 if flip else 1)
        ax1 = a + (x1 - 0.5) * size * (-1 if flip else 1)
        z0 = z + (y0 - 0.5) * size
        z1 = z + (y1 - 0.5) * size
        da, dz = ax1 - ax0, z1 - z0
        n = math.hypot(da, dz)
        pa, pz = -dz / n * w, da / n * w
        ea, ez = da / n * w * 0.8, dz / n * w * 0.8
        dd = d + 0.006 * i
        quad_pts = [(ax0 - ea + pa, z0 - ez + pz), (ax1 + ea + pa, z1 + ez + pz), (ax1 + ea - pa, z1 + ez - pz), (ax0 - ea - pa, z0 - ez - pz)]
        if side == "+y":
            mb.face([(p[0], dd, p[1]) for p in quad_pts], col, hint=(0, 1, 0))
        elif side == "-y":
            mb.face([(p[0], -dd, p[1]) for p in quad_pts], col, hint=(0, -1, 0))
        elif side == "+x":
            mb.face([(dd, p[0], p[1]) for p in quad_pts], col, hint=(1, 0, 0))
        else:
            mb.face([(-dd, p[0], p[1]) for p in quad_pts], col, hint=(-1, 0, 0))


def lantern(mb, x, y, z, r, col, band=BLACK):
    """A paper lantern, z its middle."""
    h = r * 1.3
    F.cyl(mb, x, y, z - h, z - h * 0.55, r * 0.55, r, 6, col, bottom=True, top=None)
    F.cyl(mb, x, y, z - h * 0.55, z + h * 0.55, r, r, 6, col, bottom=False, top=None)
    F.cyl(mb, x, y, z + h * 0.55, z + h, r, r * 0.55, 6, col, bottom=False, top=band)


# ---------------- The expressway ----------------

def rail_run(mb, side, y0, y1, posts=True):
    """The parapet and steel rail on the side (+1 / -1), straight from y0 to y1, without end caps."""
    x0, x1 = (HALF - 0.45, HALF) if side > 0 else (-HALF, -HALF + 0.45)
    F.b2(mb, x0, x1, y0, y1, DECK, DECK + 0.9, CONC, top=CONC_L, skip=("-z", "+y", "-y"))
    inner = x0 if side > 0 else x1
    # A hazard line low on the road side, a strip of colour above it.
    quad(mb, "-x" if side > 0 else "+x", abs(inner) - 0.01, y0, y1, DECK + 0.05, DECK + 0.22, YEL)
    quad(mb, "-x" if side > 0 else "+x", abs(inner) - 0.01, y0, y1, DECK + 0.5, DECK + 0.6, CYAN)
    mid = (x0 + x1) / 2
    F.b2(mb, mid - 0.09, mid + 0.09, y0, y1, DECK + RAIL - 0.15, DECK + RAIL, STEEL, skip=("+y", "-y"))
    if posts:
        n = max(1, int(round((y1 - y0) / 4.0)))
        for i in range(n):
            y = y0 + (i + 0.5) * (y1 - y0) / n
            F.b2(mb, mid - 0.05, mid + 0.05, y - 0.05, y + 0.05, DECK + 0.9, DECK + RAIL - 0.15, STEEL_D, skip=("+z", "-z"))


def expressway(mb, gap=False):
    # 14 x 20 x 2.4: slab, three box girders, road paint, both rails. No end caps: the pieces lie end to end.
    F.b2(mb, -HALF, HALF, -10, 10, GIRDER, DECK, CONC_D, top=ASPH, skip=("+y", "-y"))
    for x in (-4.6, 0.0, 4.6):
        F.b2(mb, x - 1.1, x + 1.1, -10, 10, 0, GIRDER, STEEL_D, skip=("+z", "+y", "-y"))
    lift = DECK + 0.015
    for y in (-7.5, 2.5):
        F.b2(mb, -0.1, 0.1, y - 2.5, y + 2.5, DECK, lift, YEL, skip=("-z", ))
    for sx in (-1, 1):
        x = sx * 5.9
        if sx > 0 and gap:
            for y0, y1 in ((-10, -HALF), (HALF, 10)):
                F.b2(mb, x - 0.07, x + 0.07, y0, y1, DECK, lift, WHITE, skip=("-z", "+y", "-y"))
        else:
            F.b2(mb, x - 0.07, x + 0.07, -10, 10, DECK, lift, WHITE, skip=("-z", "+y", "-y"))
    # A steel joint across the road at the piece's start.
    F.b2(mb, -5.7, 5.7, -9.85, -9.55, DECK, lift + 0.012, STEEL, skip=("-z", ))
    if gap:
        rail_run(mb, -1, -10, 10)
        rail_run(mb, 1, -10, -HALF, posts=False)
        rail_run(mb, 1, HALF, 10, posts=False)
    else:
        rail_run(mb, -1, -10, 10)
        rail_run(mb, 1, -10, 10)


def part_express(mb):
    expressway(mb, False)


def part_express_open(mb):
    # The piece where a ramp joins: the +X rail has a 14 m gap in its middle.
    expressway(mb, True)


def ring_pt(r, t, z):
    return (r * math.cos(t), r * math.sin(t), z)


def sector(mb, r0, r1, t0, t1, z, col, up=True):
    pts = [ring_pt(r0, t0, z), ring_pt(r1, t0, z), ring_pt(r1, t1, z), ring_pt(r0, t1, z)]
    mb.face(pts, col, hint=(0, 0, 1 if up else -1))


def curved_wall(mb, r, t0, t1, z0, z1, col, out):
    c = (t0 + t1) / 2
    pts = [ring_pt(r, t0, z0), ring_pt(r, t1, z0), ring_pt(r, t1, z1), ring_pt(r, t0, z1)]
    mb.face(pts, col, hint=(math.cos(c) * out, math.sin(c) * out, 0))


def part_express_curve(mb):
    # A quarter of a ring round (0, 0): radii 37..51, from +X to +Y, no end caps. Box 51 x 51 x 2.4.
    n = 15
    step = math.pi / 2 / n
    lift = DECK + 0.015
    for i in range(n):
        t0, t1 = i * step, (i + 1) * step
        if i == n - 1:
            t1 = math.pi / 2
        sector(mb, ARC_IN, ARC_OUT, t0, t1, DECK, ASPH)
        sector(mb, ARC_IN, ARC_OUT, t0, t1, GIRDER, CONC_D, up=False)
        curved_wall(mb, ARC_OUT, t0, t1, GIRDER, DECK, CONC_D, 1)
        curved_wall(mb, ARC_IN, t0, t1, GIRDER, DECK, CONC_D, -1)
        for rc in (ARC_R - 4.6, ARC_R, ARC_R + 4.6):
            sector(mb, rc - 1.1, rc + 1.1, t0, t1, 0, STEEL_D, up=False)
            curved_wall(mb, rc + 1.1, t0, t1, 0, GIRDER, STEEL_D, 1)
            curved_wall(mb, rc - 1.1, t0, t1, 0, GIRDER, STEEL_D, -1)
        # Road paint: the dashed middle, both edge lines.
        if i % 2 == 0:
            sector(mb, ARC_R - 0.1, ARC_R + 0.1, t0, t1, lift, YEL)
        sector(mb, ARC_IN + 1.03, ARC_IN + 1.17, t0, t1, lift, WHITE)
        sector(mb, ARC_OUT - 1.17, ARC_OUT - 1.03, t0, t1, lift, WHITE)
        # Parapets, rails.
        for r0, r1 in ((ARC_IN, ARC_IN + 0.45), (ARC_OUT - 0.45, ARC_OUT)):
            sector(mb, r0, r1, t0, t1, DECK + 0.9, CONC_L)
            curved_wall(mb, r0, t0, t1, DECK, DECK + 0.9, CONC, -1)
            curved_wall(mb, r1, t0, t1, DECK, DECK + 0.9, CONC, 1)
            rm = (r0 + r1) / 2
            sector(mb, rm - 0.09, rm + 0.09, t0, t1, DECK + RAIL, STEEL)
            curved_wall(mb, rm - 0.09, t0, t1, DECK + RAIL - 0.15, DECK + RAIL, STEEL, -1)
            curved_wall(mb, rm + 0.09, t0, t1, DECK + RAIL - 0.15, DECK + RAIL, STEEL, 1)
            sector(mb, rm - 0.09, rm + 0.09, t0, t1, DECK + RAIL - 0.15, STEEL, up=False)
            if i % 2 == 0:
                x, y = rm * math.cos((t0 + t1) / 2), rm * math.sin((t0 + t1) / 2)
                F.b2(mb, x - 0.05, x + 0.05, y - 0.05, y + 0.05, DECK + 0.9, DECK + RAIL - 0.15, STEEL_D, skip=("+z", "-z"))
        road_side = ARC_IN + 0.44, ARC_OUT - 0.44
        curved_wall(mb, road_side[0], t0, t1, DECK + 0.05, DECK + 0.22, YEL, 1)
        curved_wall(mb, road_side[1], t0, t1, DECK + 0.05, DECK + 0.22, YEL, -1)
        curved_wall(mb, road_side[0], t0, t1, DECK + 0.5, DECK + 0.6, CYAN, 1)
        curved_wall(mb, road_side[1], t0, t1, DECK + 0.5, DECK + 0.6, CYAN, -1)


def part_portal(mb):
    # 22.46 x 1.6 x 5.6: two legs on the pavements, a beam over the street under the deck.
    for sx in (-1, 1):
        x = sx * 10.6
        F.b2(mb, x - 0.6, x + 0.6, -0.6, 0.6, 0, 4.75, CONC, skip=("-z", "+z"))
        # Hazard bands round the foot, a poster band, the knee brace.
        for k in range(3):
            z = 0.25 + k * 0.5
            F.b2(mb, x - 0.62, x + 0.62, -0.62, 0.62, z, z + 0.25, YEL if k % 2 == 0 else BLACK, skip=("+z", "-z"))
        F.b2(mb, x - 0.63, x + 0.63, -0.63, 0.63, 2.3, 3.5, pick(NEONS, int(sx + 2)), skip=("+z", "-z"))
        inner = x - sx * 0.6
        pts = [(inner, -0.5, 3.4), (inner, 0.5, 3.4), (inner - sx * 1.5, 0.5, 4.75), (inner - sx * 1.5, -0.5, 4.75)]
        mb.face(pts, CONC_D, hint=(-sx, 0, -1))
        for y in (-0.5, 0.5):
            mb.face([(inner, y, 3.4), (inner - sx * 1.5, y, 4.75), (inner, y, 4.75)], CONC_D, hint=(0, y, 0))
    F.b2(mb, -11.2, 11.2, -0.8, 0.8, 4.75, 5.6, CONC_D, top=CONC_D)
    # A strip of lamps under the beam.
    for x in (-6.0, -2.0, 2.0, 6.0):
        F.b2(mb, x - 0.8, x + 0.8, -0.2, 0.2, 4.68, 4.75, LIT2, skip=("+z", ))


def part_column(mb):
    # 14 x 2.4 x 5.6: a round column and a hammer head under the curve's deck.
    F.cyl(mb, 0, 0, 0, 3.8, 0.9, 0.9, 10, CONC, bottom=False, top=CONC_D)
    for k in range(3):
        z = 0.25 + k * 0.5
        F.cyl(mb, 0, 0, z, z + 0.25, 0.92, 0.92, 10, YEL if k % 2 == 0 else BLACK, bottom=False, top=None)
    head = [(-7, 0.6, 5.0), (7, 0.6, 5.0), (0.9, 0.9, 3.8), (-0.9, 0.9, 3.8)]
    mb.face([(p[0], 1.2 if abs(p[0]) < 1 else p[1] * 2, p[2]) for p in head], CONC_D, hint=(0, 1, -0.2))
    mb.face([(p[0], -1.2 if abs(p[0]) < 1 else -p[1] * 2, p[2]) for p in head], CONC_D, hint=(0, -1, -0.2))
    for sx in (-1, 1):
        mb.face([(sx * 7, -1.2, 5.0), (sx * 7, 1.2, 5.0), (sx * 0.9, 1.2, 3.8), (sx * 0.9, -1.2, 3.8)], CONC_D, hint=(sx, 0, -1))
    F.b2(mb, -7, 7, -1.2, 1.2, 5.0, 5.6, CONC_D, skip=("-z", ))


def ramp_surface(y):
    # Local y from -29.25 (the foot, on the ground) to +29.25 (the end at the ring): the road's height.
    top = 29.25 - RAMP_PAD
    return H if y >= top else H * (y + 29.25) / RAMP_RUN


def part_ramp(mb):
    # 14 x 58.5 x 8.0: solid under the slope (walled in, nothing drives under it), a short flat pad past the abutment.
    low, crest, high = -29.25, 29.25 - RAMP_PAD, 29.25
    # The road.
    mb.face([(-HALF, low, 0), (HALF, low, 0), (HALF, crest, H), (-HALF, crest, H)], ASPH, hint=(0, -0.1, 1))
    mb.face([(-HALF, crest, H), (HALF, crest, H), (HALF, high, H), (-HALF, high, H)], ASPH, hint=(0, 0, 1))
    # The pad's slab under it, the abutment's face.
    mb.face([(-HALF, crest, H - 1), (HALF, crest, H - 1), (HALF, high, H - 1), (-HALF, high, H - 1)], CONC_D, hint=(0, 0, -1))
    mb.face([(-HALF, crest, 0), (HALF, crest, 0), (HALF, crest, H - 1), (-HALF, crest, H - 1)], CONC, hint=(0, 1, 0))
    for sx in (-1, 1):
        x = sx * HALF
        wall = x - sx * 0.04
        # The retaining wall in six panels (colour bands low down), under the slope.
        for k in range(6):
            y0 = low + (crest - low) * k / 6
            y1 = low + (crest - low) * (k + 1) / 6
            z0, z1 = ramp_surface(y0), ramp_surface(y1 - 0.001)
            col = CONC if k % 2 == 0 else CONC_D
            mb.face([(wall, y0, 0), (wall, y1, 0), (wall, y1, z1), (wall, y0, z0)], col, hint=(sx, 0, 0))
        # A neon line along the wall, parallel to the road, 1.1 m under it.
        y0 = low + 14.0
        y1 = crest - 0.2
        z0, z1 = ramp_surface(y0) - 1.1, ramp_surface(y1) - 1.1
        xs = x - sx * 0.01
        mb.face([(xs, y0, z0), (xs, y1, z1), (xs, y1, z1 + 0.14), (xs, y0, z0 + 0.14)], CYAN if sx > 0 else PINK, hint=(sx, 0, 0))
        mb.face([(x - sx * 0.02, crest, H - 1), (x - sx * 0.02, high, H - 1), (x - sx * 0.02, high, H), (x - sx * 0.02, crest, H)], CONC_D, hint=(sx, 0, 0))
        # The parapet and rail along the slope and the pad.
        x0, x1 = (x - 0.45, x) if sx > 0 else (x, x + 0.45)
        rail_x = (x0 + x1) / 2
        for ya, yb in ((low, crest), (crest, high)):
            za, zb = ramp_surface(ya), ramp_surface(yb - 0.001) if yb == crest else H
            mb.face([(x0, ya, za + 0.9), (x1, ya, za + 0.9), (x1, yb, zb + 0.9), (x0, yb, zb + 0.9)], CONC_L, hint=(0, 0, 1))
            mb.face([(x1, ya, za), (x1, yb, zb), (x1, yb, zb + 0.9), (x1, ya, za + 0.9)], CONC, hint=(1, 0, 0))
            mb.face([(x0, ya, za), (x0, yb, zb), (x0, yb, zb + 0.9), (x0, ya, za + 0.9)], CONC, hint=(-1, 0, 0))
            road_x = x0 - 0.01 if sx > 0 else x1 + 0.01
            mb.face([(road_x, ya, za + 0.05), (road_x, yb, zb + 0.05), (road_x, yb, zb + 0.22), (road_x, ya, za + 0.22)], YEL, hint=(-sx, 0, 0))
            mb.face([(road_x, ya, za + 0.5), (road_x, yb, zb + 0.5), (road_x, yb, zb + 0.6), (road_x, ya, za + 0.6)], CYAN, hint=(-sx, 0, 0))
            F.beam(mb, (rail_x, ya, za + RAIL - 0.075), (rail_x, yb, zb + RAIL - 0.075), 0.18 if ya == low else 0.168, STEEL, h=0.15)
        # Its blunt end at the foot.
        mb.face([(x0, low, 0), (x1, low, 0), (x1, low, 0.9), (x0, low, 0.9)], YEL, hint=(0, -1, 0))
        for k in range(14):
            y = low + 2 + k * 4
            z = ramp_surface(y)
            F.b2(mb, rail_x - 0.05, rail_x + 0.05, y - 0.05, y + 0.05, z + 0.9, z + RAIL - 0.15, STEEL_D, skip=("+z", "-z"))
        # Edge lines.
        ex = sx * 5.9
        z0 = 0.015
        z1 = H + 0.015
        mb.face([(ex - 0.07, low + 0.2, z0 + ramp_surface(low + 0.2)), (ex + 0.07, low + 0.2, z0 + ramp_surface(low + 0.2)), (ex + 0.07, crest, z1), (ex - 0.07, crest, z1)], WHITE, hint=(0, -0.1, 1))
    # The dashed middle.
    for k in range(5):
        y0 = low + 3 + k * 10
        y1 = y0 + 5
        mb.face([(-0.1, y0, ramp_surface(y0) + 0.015), (0.1, y0, ramp_surface(y0) + 0.015), (0.1, y1, ramp_surface(y1) + 0.015), (-0.1, y1, ramp_surface(y1) + 0.015)], YEL, hint=(0, -0.1, 1))


def part_gantry(mb):
    # 14 x 0.55 x 6.5: a steel gantry over the deck from rail to rail, a green board with the way off.
    for sx in (-1, 1):
        F.b2(mb, sx * 6.8 - 0.2, sx * 6.8 + 0.2, -0.2, 0.2, 0, 6.2, STEEL_D, skip=("-z", "+z"))
    F.b2(mb, -7, 7, -0.25, 0.25, 6.2, 6.5, STEEL_D, skip=())
    F.b2(mb, -5.5, 5.5, -0.15, 0.15, 3.9, 6.2, GREEN, skip=("+z", ))
    F.b2(mb, -5.6, 5.6, -0.3, -0.15, 3.8, 3.9, WHITE, skip=("+y", ))
    for s, side in ((1, "+y"), (-1, "-y")):
        quad(mb, side, 0.16, -5.3, 5.3, 4.05, 4.15, WHITE)
        quad(mb, side, 0.16, -5.3, 5.3, 5.95, 6.05, WHITE)
        for i, name in enumerate(("ka", "n", "to")):
            glyph(mb, side, 0.17, -3.6 + i * 1.8, 5.05, 1.3, name, WHITE)
        # An arrow towards +X on both faces: the side the ramp leaves by.
        quad(mb, side, 0.17, 2.5, 4.3, 4.92, 5.18, YEL)
        y = s * 0.172
        mb.face([(4.3, y, 4.45), (5.1, y, 5.05), (4.3, y, 5.65)], YEL, hint=(0, s, 0))


# ---------------- The city ----------------

def part_tower(mb):
    # 22 x 22 x 46: dark glass over a lit podium, neon corner strips, a crown; a tall sign on the front.
    F.b2(mb, -10.6, 10.6, -10.6, 10.6, 6, 43, DARK, skip=("-z", "+z"))
    F.b2(mb, -11, 11, -11, 11, 0, 6, DARK2, top=DARK3, skip=("-z", ))
    F.b2(mb, -8, 8, -8, 8, 43, 46, DARK3, top=STEEL_D, skip=("-z", ))
    mb.face([(-10.6, -10.6, 43), (10.6, -10.6, 43), (10.6, 10.6, 43), (-10.6, 10.6, 43)], DARK2, hint=(0, 0, 1))
    for i, side in enumerate(("+x", "-x", "+y", "-y")):
        a0 = -9.8
        a1 = 1.6 if side == "+y" else 9.8
        window_grid(mb, side, 10.63, a0, a1, 7, 42.5, 4 if side == "+y" else 7, 12, 10 + i)
        quad(mb, side, 11.01, -10, 10, 3.9, 5.2, pick(NEONS, i, 2))
        quad(mb, side, 11.01, -10, 10, 0.3, 3.4, LIT2 if i % 2 == 0 else LIT)
        for k in range(5):
            a = -8 + k * 4
            quad(mb, side, 11.02, a - 0.1, a + 0.1, 0.3, 3.4, BLACK)
        quad(mb, side, 8.01, -7.6, 7.6, 44.2, 45.2, pick(NEONS, i + 3, 4))
    for sx in (-1, 1):
        for sy in (-1, 1):
            col = CYAN if sx * sy > 0 else PINK
            quad(mb, "+x" if sx > 0 else "-x", 10.62, min(sy * 10.0, sy * 10.6), max(sy * 10.0, sy * 10.6), 6, 43, col)
            quad(mb, "+y" if sy > 0 else "-y", 10.62, min(sx * 10.0, sx * 10.6), max(sx * 10.0, sx * 10.6), 6, 43, col)
    # The front's tall sign: a board with a column of bar characters.
    F.b2(mb, 3.0, 8.0, 10.63, 10.95, 8, 40, BLACK, skip=("-y", ))
    for i in range(6):
        glyph(mb, "+y", 10.96, 5.5, 11 + i * 5.2, 3.8, GLYPH_KEYS[i], (PINK, CYAN, YEL, PINK, ORNG, CYAN)[i])


def part_tower_b(mb):
    # 10 x 22 x 28: a "pencil" building, its whole street front stacked with lit signs, a billboard frame on the roof.
    F.b2(mb, -5, 5, -11, 11, 0, 25, DARK2, top=DARK3, skip=("-z", ))
    for side in ("+x", "-x"):
        window_grid(mb, side, 5.02, -10, 10, 4, 24, 7, 7, 40 if side == "+x" else 41)
    window_grid(mb, "-y", 11.02, -4.2, 4.2, 4, 24, 3, 7, 42)
    quad(mb, "+y", 11.01, -4.4, 4.4, 0.4, 3.2, LIT)
    for k in range(3):
        a = -2.2 + k * 2.2
        quad(mb, "+y", 11.02, a - 0.08, a + 0.08, 0.4, 3.2, BLACK)
    colors = (PINK, CYAN, ORNG, PUR, MAG, BLUE, YEL)
    z = 4.0
    for i in range(7):
        board = (BLACK, DARK3, BLACK)[i % 3]
        F.b2(mb, -4.4, 4.4, 11.0, 11.25, z, z + 2.6, board, skip=("-y", ))
        quad(mb, "+y", 11.26, -4.3, 4.3, z + 0.05, z + 0.17, colors[i])
        quad(mb, "+y", 11.26, -4.3, 4.3, z + 2.43, z + 2.55, colors[i])
        for k in range(4):
            glyph(mb, "+y", 11.27, -3.2 + k * 2.15, z + 1.3, 1.7, GLYPH_KEYS[(i * 3 + k) % len(GLYPH_KEYS)], colors[i])
        z += 3.0
    # Roof: the steel frame, a water tank.
    for x in (-3.5, 3.5):
        F.b2(mb, x - 0.1, x + 0.1, 8.6, 8.8, 25, 28, STEEL_D, skip=("-z", ))
    F.b2(mb, -4.6, 4.6, 8.8, 9.05, 25.6, 28, BLACK, skip=())
    quad(mb, "+y", 9.06, -4.5, 4.5, 25.7, 25.85, CYAN)
    for k in range(3):
        glyph(mb, "+y", 9.07, -2.8 + k * 2.8, 26.85, 1.7, GLYPH_KEYS[(k + 4) % len(GLYPH_KEYS)], WHITE)
    F.cyl(mb, -1.5, -5, 25, 27.2, 1.4, 1.4, 8, STEEL, bottom=False, top=STEEL_D)
    F.b2(mb, 1, 3.8, -8, -5.5, 25, 26.4, STEEL_D, skip=("-z", ))
    # Exact box: the front signs reach y = 11.25, so the back has a plant on it to match.
    F.b2(mb, -3.5, 3.5, -11.25, -11.0, 0.6, 3.2, STEEL_D, skip=("+y", ))


def part_shop(mb):
    # 10 x 10 x 6.5: an izakaya: a lit front under an awning, noren, two lanterns, a sign board, AC on the roof.
    F.b2(mb, -5, 5, -5, 4, 0, 5.4, "#45331F", top=DARK3, skip=("-z", ))
    quad(mb, "+y", 4.01, -4.6, 4.6, 0.3, 2.8, LIT)
    for a in (-3.1, -1.5, 1.5, 3.1):
        quad(mb, "+y", 4.02, a - 0.06, a + 0.06, 0.3, 2.8, WOOD)
    quad(mb, "+y", 4.03, -4.6, 4.6, 1.0, 1.1, WOOD)
    # The door's noren.
    for k in range(4):
        a = -1.2 + k * 0.62
        F.b2(mb, a, a + 0.55, 4.05, 4.1, 1.8, 2.8, (RED, RED_D)[k % 2], skip=("-y", ))
    # Awning.
    mb.face([(-5, 4.0, 3.5), (5, 4.0, 3.5), (5, 5, 3.0), (-5, 5, 3.0)], RED_D, hint=(0, 0.5, 1))
    mb.face([(-5, 5, 3.0), (5, 5, 3.0), (5, 4.0, 3.0), (-5, 4.0, 3.0)], DARK3, hint=(0, 0, -1))
    # Sign board with characters over the awning.
    F.b2(mb, -4.6, 4.6, 4.0, 4.2, 3.7, 5.2, BLACK, skip=("-y", ))
    for k in range(4):
        glyph(mb, "+y", 4.21, -3.3 + k * 2.2, 4.45, 1.15, ("ra", "me", "n", "ko")[k], (ORNG, LIT, ORNG, LIT)[k])
    for x in (-4.4, 4.4):
        lantern(mb, x, 4.65, 2.2, 0.32, RED)
        F.b2(mb, x - 0.02, x + 0.02, 4.63, 4.67, 2.62, 2.98, BLACK, skip=())
    for side in ("+x", "-x"):
        window_grid(mb, side, 5.01, -3.5, 2.5, 2.6, 5, 2, 1, 50 if side == "+x" else 51, palette=(LIT, GLASS))
    F.b2(mb, -3, -1, -3, -1.4, 5.4, 6.5, CONC, top=CONC_L, skip=("-z", ))
    F.b2(mb, 1.2, 2.8, -2, 0.0, 5.4, 6.0, STEEL, skip=("-z", ))
    F.b2(mb, -0.2, 0.2, 2.8, 3.2, 5.4, 6.2, STEEL_D, skip=("-z", ))


def sign_part(mb, colors, seed):
    # 0.5 x 1.6 x 7.5: a blade sign: both faces carry a column of bar characters.
    F.b2(mb, -0.15, 0.15, -0.62, 0.62, 0.0, 7.5, BLACK, skip=("+y", "-y"))
    F.b2(mb, -0.25, 0.25, -0.8, -0.62, 0.0, 7.5, DARK3, skip=("+y", ))
    F.b2(mb, -0.25, 0.25, 0.62, 0.8, 0.0, 7.5, DARK3, skip=("-y", ))
    for side in ("+x", "-x"):
        for z0 in (0.2, 7.16):
            quad(mb, side, 0.16, -0.58, 0.58, z0, z0 + 0.14, colors[1])
        for k in range(5):
            glyph(mb, side, 0.17, 0.0, 1.05 + k * 1.35, 1.0, GLYPH_KEYS[(seed + k * 2) % len(GLYPH_KEYS)], colors[0])


def part_sign_a(mb):
    sign_part(mb, (PINK, CYAN), 0)


def part_sign_b(mb):
    sign_part(mb, (CYAN, PINK), 3)


def part_sign_c(mb):
    sign_part(mb, (ORNG, LIT), 5)


def part_roof_sign(mb):
    # 14 x 1.2 x 7: a roof billboard on a steel frame, lit characters on both sides.
    for x in (-5.5, 0, 5.5):
        F.b2(mb, x - 0.12, x + 0.12, -0.6, 0.6, 0, 1.6, STEEL_D, skip=("-z", "+z"))
    F.b2(mb, -7, 7, -0.25, 0.25, 1.6, 7, BLACK)
    for side in ("+y", "-y"):
        for z0 in (1.75, 6.72):
            quad(mb, side, 0.26, -6.85, 6.85, z0, z0 + 0.13, CYAN)
        for k in range(4):
            glyph(mb, side, 0.27, -4.9 + k * 3.3, 4.3, 3.2, GLYPH_KEYS[k + 2], (PINK, YEL, CYAN, PINK)[k], flip=False)
    for x in (-4, 4):
        F.b2(mb, x - 0.08, x + 0.08, -0.6, 0.6, 1.3, 1.45, STEEL, skip=())


def vending(mb, body, trim):
    # 1.1 x 0.85 x 1.95: a lit drinks machine, its front +Y.
    F.b2(mb, -0.55, 0.55, -0.425, 0.33, 0, 1.95, body, top=STEEL_D, skip=("-z", ))
    F.b2(mb, -0.5, 0.5, 0.33, 0.425, 0.0, 1.9, body, skip=("-y", "-z"))
    quad(mb, "+y", 0.43, -0.46, 0.46, 0.85, 1.82, LIT2)
    colors = (RED, BLUE, YEL, MAG, GREEN, ORNG, CYAN, WHITE)
    for r in range(3):
        for c in range(6):
            x = -0.4 + c * 0.16
            z = 0.93 + r * 0.31
            quad(mb, "+y", 0.436, x - 0.05, x + 0.05, z, z + 0.2, colors[(r * 3 + c) % 8])
    quad(mb, "+y", 0.43, -0.46, 0.2, 0.2, 0.42, BLACK)
    quad(mb, "+y", 0.43, 0.26, 0.46, 0.45, 0.8, STEEL_D)
    quad(mb, "+y", 0.43, -0.46, 0.2, 0.6, 0.72, trim)
    quad(mb, "+x", 0.556, -0.3, 0.2, 0.2, 1.7, trim)
    quad(mb, "-x", 0.556, -0.3, 0.2, 0.2, 1.7, trim)


def part_vending(mb):
    vending(mb, "#F2F2F7", RED)


def part_vending_b(mb):
    vending(mb, "#264CB2", CYAN)


def part_lanterns(mb):
    # 10 x 0.7 x 1.2: a string of paper lanterns across an alley.
    F.beam(mb, (-5, 0, 1.17), (5, 0, 1.17), 0.06, DARK3, h=0.06)
    for k in range(7):
        x = -4.5 + k * 1.5
        lantern(mb, x, 0, 0.5, 0.35, RED if k % 3 else LIT)
        F.b2(mb, x - 0.012, x + 0.012, -0.012, 0.012, 0.955, 1.14, BLACK, skip=())
    F.b2(mb, -5, -4.9, -0.35, 0.35, 0.0, 0.05, DARK3, skip=())
    F.b2(mb, 4.9, 5, -0.35, 0.35, 0.0, 0.05, DARK3, skip=())


def part_screen_tower(mb):
    # 22 x 22 x 52: an LED tower: +Y and +X carry 18 x 28 m screen recesses at 18..46 m (their panels are animated in
    # code, see TrafficTokyo.cs); a lit shopping podium; a roof ring.
    F.b2(mb, -10.6, 10.6, -10.6, 10.6, 8, 48, DARK, skip=("-z", "+z"))
    F.b2(mb, -11, 11, -11, 11, 0, 8, DARK2, top=DARK3, skip=("-z", ))
    F.b2(mb, -8, 8, -8, 8, 48, 52, DARK3, top=STEEL_D, skip=("-z", ))
    mb.face([(-10.6, -10.6, 48), (10.6, -10.6, 48), (10.6, 10.6, 48), (-10.6, 10.6, 48)], DARK2, hint=(0, 0, 1))
    for i, side in enumerate(("+y", "+x")):
        # The recess's panel, a frame standing out of the wall round it.
        quad(mb, side, 10.65, -9, 9, 18, 46, BLACK)
        for a0, a1, z0, z1 in ((-9.6, -9, 17.4, 46.6), (9, 9.6, 17.4, 46.6), (-9, 9, 17.4, 18), (-9, 9, 46, 46.6)):
            if side == "+y":
                F.b2(mb, a0, a1, 10.6, 11, z0, z1, STEEL_D, skip=("-y", ))
            else:
                F.b2(mb, 10.6, 11, a0, a1, z0, z1, STEEL_D, skip=("-x", ))
        window_grid(mb, side, 10.63, -9.6, 9.6, 8.6, 16.8, 7, 3, 60 + i)
    for i, side in enumerate(("-y", "-x")):
        window_grid(mb, side, 10.63, -9.8, 9.8, 8.6, 47.2, 7, 13, 62 + i)
    for i, side in enumerate(("+x", "-x", "+y", "-y")):
        quad(mb, side, 11.01, -10, 10, 5.2, 7.2, pick(NEONS, i + 1, 7))
        quad(mb, side, 11.01, -10, 10, 0.3, 4.4, LIT if i % 2 else LIT2)
        for k in range(5):
            a = -8 + k * 4
            quad(mb, side, 11.02, a - 0.1, a + 0.1, 0.3, 4.4, BLACK)
        quad(mb, side, 8.01, -7.6, 7.6, 49.4, 50.8, MAG if i % 2 else CYAN)


def part_tv_tower(mb):
    # 36 x 36 x 130.3: a red and white lattice tower far beyond the wall: the skyline's mark.
    def half(z):
        return 17.0 * (1 - z / 130.0) ** 1.9 + 0.6

    levels = [0, 10, 20, 30, 42, 54, 66, 78, 90, 100, 110, 120, 130]
    for k in range(len(levels) - 1):
        z0, z1 = levels[k], levels[k + 1]
        r0, r1 = half(z0), half(z1)
        col = RED if k % 2 == 0 else WHITE
        w = 0.5 if z0 < 60 else 0.3
        for sx in (-1, 1):
            for sy in (-1, 1):
                F.beam(mb, (sx * r0, sy * r0, z0), (sx * r1, sy * r1, z1), w * 1.5, col)
        for a, b in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
            ring_z = z1 + (0.03 if a[0] == b[0] else 0.0)  # the two directions apart: their corners never share a plane
            F.beam(mb, (a[0] * r1, a[1] * r1, ring_z), (b[0] * r1, b[1] * r1, ring_z), w, col)
            F.beam(mb, (a[0] * r0, a[1] * r0, z0), (b[0] * r1, b[1] * r1, z1), w * 0.7, col)
    for z, r in ((48, 9.5), (84, 4.5)):
        F.b2(mb, -r, r, -r, r, z, z + 3.2, DARK, top=WHITE)
        for side in ("+x", "-x", "+y", "-y"):
            quad(mb, side, r + 0.02, -r + 0.3, r - 0.3, z + 0.8, z + 2.4, LIT)
    F.b2(mb, -17, 17, -17, 17, 0, 0.5, CONC_D, skip=("-z", ))


def part_torii(mb):
    # 9 x 1.4 x 7.5: a red shrine gate.
    for sx in (-1, 1):
        F.cyl(mb, sx * 3.4, 0, 0, 6.2, 0.42, 0.34, 8, RED, bottom=False, top=None)
        F.cyl(mb, sx * 3.4, 0, 0, 0.8, 0.5, 0.5, 8, BLACK, bottom=False, top=BLACK)
    F.b2(mb, -4.1, 4.1, -0.22, 0.22, 5.0, 5.45, RED)
    F.b2(mb, -4.3, 4.3, -0.32, 0.32, 6.2, 6.6, BLACK)
    mb.face([(-4.5, -0.7, 7.5), (4.5, -0.7, 7.5), (4.5, 0.7, 7.5), (-4.5, 0.7, 7.5)], BLACK, hint=(0, 0, 1))
    mb.face([(-4.5, -0.7, 7.1), (4.5, -0.7, 7.1), (4.5, 0.7, 7.1), (-4.5, 0.7, 7.1)], RED_D, hint=(0, 0, -1))
    for s in (-1, 1):
        mb.face([(-4.5, s * 0.7, 7.1), (4.5, s * 0.7, 7.1), (4.5, s * 0.7, 7.5), (-4.5, s * 0.7, 7.5)], RED_D, hint=(0, s, 0))
        mb.face([(s * 4.5, -0.7, 7.1), (s * 4.5, 0.7, 7.1), (s * 4.5, 0.7, 7.5), (s * 4.5, -0.7, 7.5)], RED_D, hint=(s, 0, 0))
    F.b2(mb, -0.25, 0.25, -0.2, 0.2, 5.45, 6.2, BLACK, skip=("+z", "-z"))
    F.b2(mb, -2.65, 2.65, -0.42, 0.42, 6.6, 7.1, RED_D, skip=("+z", "-z"))
    F.b2(mb, -0.5, 0.5, 0.24, 0.27, 5.5, 6.15, LIT2, skip=("-y", ))


def part_shrine(mb):
    # 12 x 10 x 8: a small shrine hall on a stone base, lit from inside, a big curved-looking roof.
    F.b2(mb, -6, 6, -5, 5, 0, 0.8, "#7C7F76", top="#585C54", skip=("-z", ))
    F.b2(mb, -4.6, 4.6, -3.6, 3.2, 0.8, 4.4, WOOD, skip=("-z", "+z"))
    quad(mb, "+y", 3.21, -4.2, 4.2, 1.0, 3.6, LIT)
    for a in (-2.8, -1.4, 0, 1.4, 2.8):
        quad(mb, "+y", 3.22, a - 0.07, a + 0.07, 1.0, 3.6, WOOD)
    quad(mb, "+y", 3.23, -4.2, 4.2, 2.25, 2.33, WOOD)
    rx, ry = 6.0, 5.0
    # Low wide eaves, then a steep ridge.
    mb.face([(-rx, -ry, 4.2), (rx, -ry, 4.2), (rx, ry, 4.2), (-rx, ry, 4.2)], DARK3, hint=(0, 0, -1))
    mb.face([(-rx, ry, 4.2), (rx, ry, 4.2), (3.4, 2.2, 5.6), (-3.4, 2.2, 5.6)], DARK2, hint=(0, 1, 1))
    mb.face([(-rx, -ry, 4.2), (rx, -ry, 4.2), (3.4, -2.2, 5.6), (-3.4, -2.2, 5.6)], DARK2, hint=(0, -1, 1))
    mb.face([(rx, -ry, 4.2), (rx, ry, 4.2), (3.4, 2.2, 5.6), (3.4, -2.2, 5.6)], DARK3, hint=(1, 0, 1))
    mb.face([(-rx, -ry, 4.2), (-rx, ry, 4.2), (-3.4, 2.2, 5.6), (-3.4, -2.2, 5.6)], DARK3, hint=(-1, 0, 1))
    mb.face([(-3.4, 2.2, 5.6), (3.4, 2.2, 5.6), (2.2, 0, 7.6), (-2.2, 0, 7.6)], DARK3, hint=(0, 1, 1))
    mb.face([(-3.4, -2.2, 5.6), (3.4, -2.2, 5.6), (2.2, 0, 7.6), (-2.2, 0, 7.6)], DARK3, hint=(0, -1, 1))
    mb.face([(3.4, 2.2, 5.6), (3.4, -2.2, 5.6), (2.2, 0, 7.6)], DARK2, hint=(1, 0, 1))
    mb.face([(-3.4, 2.2, 5.6), (-3.4, -2.2, 5.6), (-2.2, 0, 7.6)], DARK2, hint=(-1, 0, 1))
    F.b2(mb, -2.9, 2.9, -0.2, 0.2, 7.55, 8, BLACK, top=YEL, skip=("-z", ))
    for x in (-5.6, 5.6):
        lantern(mb, x, 4.5, 3.3, 0.3, LIT)


def part_wall(mb):
    # 1 x 24 x 4.2 (no end caps): the city's sound barrier: concrete below, panels above, posters and a neon line.
    F.b2(mb, -0.5, 0.5, -12, 12, 0, 1.2, CONC, top=CONC_L, skip=("-z", "+y", "-y"))
    F.b2(mb, -0.2, 0.2, -12, 12, 1.2, 4.2, CONC_D, top=STEEL, skip=("-z", "+y", "-y"))
    for sx in (-1, 1):
        side = "+x" if sx > 0 else "-x"
        for k in range(4):
            a = -12 + k * 6
            quad(mb, side, 0.21, a + 0.05, a + 0.2, 1.2, 4.2, STEEL_D)
        for k in range(3):
            a = -8 + k * 8
            col = pick((MAG, CYAN, YEL, ORNG), k, 3 + sx)
            quad(mb, side, 0.22, a - 1.2, a + 1.2, 1.6, 3.2, col)
            glyph(mb, side, 0.23, a, 2.4, 1.2, GLYPH_KEYS[(k + 6) % len(GLYPH_KEYS)], BLACK)
        quad(mb, side, 0.215, -12, 12, 3.8, 3.92, CYAN)


def part_kiosk(mb):
    # 4 x 3 x 3.2: a police box (koban) with a red lamp, or any corner kiosk: the map's small landmark at the station yard.
    F.b2(mb, -2, 2, -1.5, 1.2, 0, 2.8, "#D0CFC8", top=DARK3, skip=("-z", ))
    quad(mb, "+y", 1.21, -1.7, 1.7, 0.9, 2.3, LIT)
    quad(mb, "+y", 1.22, -0.03, 0.03, 0.9, 2.3, DARK3)
    F.b2(mb, -2, 2, 1.2, 1.5, 2.3, 2.5, BLUE, skip=("-y", ))
    F.cyl(mb, 0, 0, 2.8, 3.2, 0.25, 0.25, 8, RED, bottom=False, top=RED_D)


PARTS = [
    ("TrafficTokyoExpressway", part_express, (14, 20, 2.4)),
    ("TrafficTokyoExpressOpen", part_express_open, (14, 20, 2.4)),
    ("TrafficTokyoExpressCurve", part_express_curve, (51, 51, 2.4)),
    ("TrafficTokyoExpressPortal", part_portal, (22.46, 1.6, 5.6)),
    ("TrafficTokyoExpressColumn", part_column, (14, 2.4, 5.6)),
    ("TrafficTokyoRamp", part_ramp, (14, 58.5, 8.0)),
    ("TrafficTokyoGantry", part_gantry, (14, 0.55, 6.5)),
    ("TrafficTokyoTower", part_tower, (22, 22, 46)),
    ("TrafficTokyoTowerB", part_tower_b, (10, 22.5, 28)),
    ("TrafficTokyoShop", part_shop, (10, 10, 6.5)),
    ("TrafficTokyoSign", part_sign_a, (0.5, 1.6, 7.5)),
    ("TrafficTokyoSignB", part_sign_b, (0.5, 1.6, 7.5)),
    ("TrafficTokyoSignC", part_sign_c, (0.5, 1.6, 7.5)),
    ("TrafficTokyoRoofSign", part_roof_sign, (14, 1.2, 7)),
    ("TrafficTokyoVending", part_vending, (1.1, 0.85, 1.95)),
    ("TrafficTokyoVendingB", part_vending_b, (1.1, 0.85, 1.95)),
    ("TrafficTokyoLanterns", part_lanterns, (10, 0.7, 1.2)),
    ("TrafficTokyoScreenTower", part_screen_tower, (22, 22, 52)),
    ("TrafficTokyoTvTower", part_tv_tower, (36, 36, 130.3)),
    ("TrafficTokyoTorii", part_torii, (9, 1.4, 7.5)),
    ("TrafficTokyoShrine", part_shrine, (12, 10, 8)),
    ("TrafficTokyoWall", part_wall, (1, 24, 4.2)),
    ("TrafficTokyoKoban", part_kiosk, (4, 3, 3.2)),
]
TRI_MAX = {"TrafficTokyoExpressCurve": 2500, "TrafficTokyoExpressway": 500, "TrafficTokyoExpressOpen": 500, "TrafficTokyoRamp": 1500,
           "TrafficTokyoTower": 3000, "TrafficTokyoTowerB": 3000, "TrafficTokyoScreenTower": 3000, "TrafficTokyoTvTower": 3000}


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
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 2) for v in raw], "tris": tris,
                    "tris_ok": tris <= TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
