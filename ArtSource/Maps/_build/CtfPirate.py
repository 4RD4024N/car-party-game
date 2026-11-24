# -*- coding: utf-8 -*-
# BAYRAK KAPMA map "Korsan Koyu" (docs/MapPlan.md 3.11.4): a pirate cove at golden hour. Parts for the code-built arena
# (Assets/_Game/Scripts/Runtime/Modes/Party/CaptureTheFlagMode.CtfPirate.cs): two beached ships with gangplanks at the
# ends, a sandy island with a two-faced skull rock and a treasure tunnel in the middle, a shallow lagoon, rope bridges on
# the flanks.
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/CtfPirate.py
# Out: Assets/_Game/Art/Resources/Party/CtfPirate*.fbx, ArtSource/Maps/CtfPirate.blend, ArtSource/Maps/_build/CtfPirate_report.json
# dims (X, Y, Z) = Unity (x, z, y). Blender +X = Unity +X and Blender +Y = Unity +Z once ArenaKit.Dress has turned the
# model. Colours are palette cells; nothing lies coplanar. height_at below is the same function as PirateHeight in C#.
import bpy, math, os, sys, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, beam, revolve = F.b2, F.cyl, F.beam, F.revolve

# ---- palette cells
# Map revision (ART_BIBLE §3, colour = surface): the beach a mid sand (Sand cell; was near-white #E6D3A8), the wet
# sand a step darker, the stream bed on Dirt (#B89868 snapped to Hay).
SAND, SAND_WET, SAND_BED = "b5a784", "8d8770", "8c7f6b"
LAG, LAG_L, LAG_LL, LAG_D, LAG_DD = "5cc7f2", "8cbfe6", "bfeafa", "58a6b8", "4aa58e"
HULL_D, HULL, HULL_L = "38261a", "5e3419", "6a3a1c"
WOOD_D, WOOD, WOOD_L = "4b3524", "734c2e", "8a4a22"
DECK_A, DECK_B, DECK_C = "b07a45", "8a6a2e", "a06a3a"   # every plank on WoodPlanks (#9E7A4C snapped to Hay)
GOLD, GOLD_L, GOLD_D = "e0b030", "f5cc1a", "b58a20"
IRON, IRON_D = "3a3c41", "1f1f24"
LAMP = "ffe27a"
ROPE, ROPE_D = "8a8458", "8e7f4c"
ROCK_D, ROCK, ROCK_L, ROCK_LL = "5b5146", "7d746a", "8d8478", "9e9c94"
BONE, BONE_D, BONE_L = "bdb5a2", "a89f8c", "d8d1be"
BLACK = "1f1d1c"
MOSS, LEAF, LEAF_D, LEAF_L = "4c5a3a", "4f8f45", "2f6a32", "6fae59"
BARK, BARK_L = "7a5a30", "8a6a38"
CREAM, RED, RED_D, BLUE, BLUE_D = "e8e4d4", "c8403a", "963028", "2a5fa8", "1e2e52"
GULL, GULL_D = "f2f2ed", "6b6e66"

def rope(mb, p0, p1, w, col):
    """A four-sided strand with no end caps and a section fixed in X and Z (the ropes run along Y): strands meeting at a
    knot share their end section exactly, so their faces never overlap. A strand straight up uses X and Y instead."""
    p0, p1 = Vector(p0), Vector(p1)
    vertical = abs(p1.y - p0.y) < 1e-6
    a = Vector((w / 2, 0, 0))
    b = Vector((0, w / 2, 0)) if vertical else Vector((0, 0, w / 2))
    c = (p0 + p1) / 2
    q0 = [p0 + a + b, p0 - a + b, p0 - a - b, p0 + a - b]
    q1 = [p1 + a + b, p1 - a + b, p1 - a - b, p1 + a - b]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([q0[i], q0[j], q1[j], q1[i]], col, away=c)


# ---- the ground (the arena's collider mesh in C# is built from the same numbers, on the same 2 m grid)
GRID_X0, GRID_Z0, GRID_NX, GRID_NZ, GRID_STEP = -71.0, -39.0, 71, 39, 2.0
BED, WATER_Y = -0.45, -0.05
BANK = 3.5


def outside(x, z):
    """Metres outside the land (negative: on it)."""
    ax, az = abs(x), abs(z)
    island = (math.sqrt((x / 22.0) ** 2 + (z / 16.0) ** 2) - 1.0) * 16.0
    islet = (math.sqrt((x / 16.0) ** 2 + ((az - 28.0) / 6.5) ** 2) - 1.0) * 6.5
    beach = 33.0 + 7.0 * (az / 38.0) ** 2 - ax
    return min(island, islet, beach)


def height_at(x, z):
    d = outside(x, z)
    if d <= 0.0:
        return 0.0
    t = min(d / BANK, 1.0)
    return BED * t * t * (3.0 - 2.0 * t)


def hole(xm, zm):
    """The ground has a hole under the hulls and the planks: the bots' map reads the deck, and nothing is hidden there."""
    ax = abs(xm)
    return (49.0 < ax < 63.0 and abs(zm) < 13.0) or (35.0 < ax < 49.0 and 3.0 < abs(zm) < 11.0)


def floor(mb):
    for i in range(GRID_NX):
        for k in range(GRID_NZ):
            x0, z0 = GRID_X0 + i * GRID_STEP, GRID_Z0 + k * GRID_STEP
            x1, z1 = x0 + GRID_STEP, z0 + GRID_STEP
            xm, zm = (x0 + x1) / 2, (z0 + z1) / 2
            if hole(xm, zm):
                continue
            d = outside(xm, zm)
            col = SAND if d < -1.6 else SAND_WET if d < 1.5 else SAND_BED
            mb.face([(x0, z0, height_at(x0, z0)), (x1, z0, height_at(x1, z0)), (x1, z1, height_at(x1, z1)), (x0, z1, height_at(x0, z1))],
                    col, hint=(0, 0, 1))
    # One low lip along +X so the part has its height even where the bed is flat: the wall hides it.
    mb.face([(71, -39, BED), (71, -37, BED), (71, -37, 0.0), (71, -39, 0.0)], SAND_BED, hint=(1, 0, 0))


def water(mb):
    rnd = random.Random(11)
    for i in range(GRID_NX):
        for k in range(GRID_NZ):
            x0, z0 = GRID_X0 + i * GRID_STEP, GRID_Z0 + k * GRID_STEP
            x1, z1 = x0 + GRID_STEP, z0 + GRID_STEP
            corners = [height_at(x0, z0), height_at(x1, z0), height_at(x1, z1), height_at(x0, z1), height_at((x0 + x1) / 2, (z0 + z1) / 2)]
            if min(corners) >= WATER_Y + 0.01:
                continue
            d = outside((x0 + x1) / 2, (z0 + z1) / 2)
            if d < 1.6:
                col = LAG_LL
            elif d < 3.0:
                col = LAG_L
            elif d < 7.5:
                col = LAG
            else:
                col = LAG_D if rnd.random() < 0.82 else LAG_DD
            mb.face([(x0, z0, 0.0), (x1, z0, 0.0), (x1, z1, 0.0), (x0, z1, 0.0)], col, hint=(0, 0, 1))
    # A short lip down at the walls: the part's thickness.
    for s in (-1, 1):
        mb.face([(s * 71, -39, 0.0), (s * 71, -37, 0.0), (s * 71, -37, -0.1), (s * 71, -39, -0.1)], LAG_D, hint=(s, 0, 0))


# ---- the ship
HALF_W = 6.85


def hw(y):
    """The hull's half width along its length (taper at both ends)."""
    table = [(0.0, 1.0), (15.0, 1.0), (16.5, 0.84), (17.4, 0.58), (18.0, 0.32)]
    a = abs(y)
    for (y0, w0), (y1, w1) in zip(table, table[1:]):
        if a <= y1:
            return HALF_W * (w0 + (w1 - w0) * (a - y0) / (y1 - y0))
    return HALF_W * table[-1][1]


def ship(mb):
    st = [-18, -17.4, -16.5, -15, -12, -9, -6, -3, 0, 3, 6, 9, 12, 15, 16.5, 17.4, 18]
    # The hull's sides in strakes.
    bands = [(0.0, 0.7, HULL_D), (0.7, 1.35, HULL), (1.35, 2.0, HULL_L), (2.35, 3.0, HULL)]
    for z0, z1, col in bands:
        for a, b in zip(st, st[1:]):
            for s in (-1, 1):
                mb.face([(s * hw(a), a, z0), (s * hw(b), b, z0), (s * hw(b), b, z1), (s * hw(a), a, z1)], col,
                        hint=(s, 0, 0))
    # The wale: a gold-trimmed rub strake round the hull, the part's full width.
    for a, b in zip(st, st[1:]):
        for s in (-1, 1):
            xa, xb = s * (hw(a) + 0.15), s * (hw(b) + 0.15)
            ia, ib = s * hw(a), s * hw(b)
            mb.face([(xa, a, 2.0), (xb, b, 2.0), (xb, b, 2.35), (xa, a, 2.35)], GOLD_D, hint=(s, 0, 0))
            mb.face([(ia, a, 2.35), (ib, b, 2.35), (xb, b, 2.35), (xa, a, 2.35)], WOOD_D, hint=(0, 0, 1))
            mb.face([(ia, a, 2.0), (ib, b, 2.0), (xb, b, 2.0), (xa, a, 2.0)], WOOD_D, hint=(0, 0, -1))
    # The prow and the stern close on a stem post.
    for s in (-1, 1):
        ye = s * 18.0
        w = hw(18.0)
        mb.face([(-w, ye, 0.0), (w, ye, 0.0), (w, ye, 3.0), (-w, ye, 3.0)], HULL_D, hint=(0, s, 0))
    # The deck: planks along its length, one strip each, in the part's plane +3.
    edges = [-7.0, -5.2, -3.6, -1.8, 0.0, 1.8, 3.6, 5.2, 7.0]
    cols = [DECK_A, DECK_B, DECK_C, DECK_A, DECK_B, DECK_C, DECK_A, DECK_B]
    for j in range(len(edges) - 1):
        for y0, y1 in ((-12.0, -4.0), (-4.0, 4.0), (4.0, 12.0)):
            mb.face([(edges[j], y0, 3.0), (edges[j + 1], y0, 3.0), (edges[j + 1], y1, 3.0), (edges[j], y1, 3.0)],
                    cols[(j + int(y0 / 8.0 + 2)) % 3], hint=(0, 0, 1))
    # Hatch gratings, a hand high over the deck: driven over.
    for y0, y1 in ((-10.8, -7.8), (7.8, 10.8)):
        b2(mb, -1.4, 1.4, y0, y1, 3.0, 3.06, WOOD_D, top=WOOD, skip=("-z",))
    # Bulwarks: 1.2 m over the deck. The -X side (towards the middle of the arena) opens for the two gangplanks.
    rails = [(-12.0, -11.0), (-3.0, 3.0), (11.0, 12.0)]
    for y0, y1 in rails:
        bulwark(mb, -6.95, -6.55, y0, y1)
    bulwark(mb, 6.55, 6.95, -12.0, 12.0)
    # Gun ports and muzzles on the hull's flanks.
    for s, ys in ((1, (-9.0, -4.5, 0.0, 4.5, 9.0)), (-1, (-1.5, 1.5, -13.2, 13.2))):
        for y in ys:
            x0, x1 = (HALF_W, HALF_W + 0.1) if s > 0 else (-HALF_W - 0.1, -HALF_W)
            skip = ("-x",) if s > 0 else ("+x",)
            b2(mb, x0, x1, y - 0.5, y + 0.5, 0.95, 1.8, IRON_D, skip=skip)
            beam(mb, (s * (HALF_W + 0.1), y, 1.37), (s * 7.0, y, 1.37), 0.34, IRON)
    # Cannons on the deck's sea side, for the look of it (no collider: the bulwark's invisible wall is in front of them).
    for y in (-9.0, 9.0):
        cannon(mb, 6.1, y)
    castle(mb, 1, 5.6, False)
    castle(mb, -1, 6.3, True)
    # Masts on the castles, with yards and crow's nests: the sails are their own parts, they sway.
    for s, zc in ((1, 5.6), (-1, 6.3)):
        my = s * 14.4
        cyl(mb, 0, my, zc, 10.0, 0.26, 0.11, 8, WOOD_D, bottom=False)
        beam(mb, (-4.6, my, 9.25), (4.6, my, 9.25), 0.14, WOOD_D)
        cyl(mb, 0, my, 7.75, 8.15, 0.5, 0.72, 8, WOOD, top=WOOD_D)
        for dx in (-3.8, 3.8):
            beam(mb, (dx, my, 9.2), (dx * 1.6, my, zc + 0.05), 0.05, ROPE)
    # Bowsprit and figurehead.
    beam(mb, (0, 16.2, 5.0), (0, 17.92, 6.7), 0.18, WOOD_D)
    b2(mb, -0.2, 0.2, 17.3, 17.75, 5.6, 6.2, GOLD, skip=("-z",))
    cyl(mb, 0, 17.52, 6.2, 6.62, 0.27, 0.15, 8, GOLD_L, bottom=False)


def bulwark(mb, x0, x1, y0, y1):
    """A plank wall on the deck: open bottom, gold cap rail."""
    b2(mb, x0, x1, y0, y1, 3.0, 4.1, HULL_L, skip=("-z", "+z"))
    b2(mb, x0, x1, y0, y1, 4.1, 4.2, GOLD_D, skip=("-z",))
    n = max(1, int((y1 - y0) / 3.0))
    outer = x0 < 0
    for i in range(n + 1):
        y = y0 + (y1 - y0) * i / n
        y = min(max(y, y0 + 0.1), y1 - 0.1)
        xi0 = x1 if outer else x0 - 0.08
        xi1 = x1 + 0.08 if outer else x0
        b2(mb, xi0, xi1, y - 0.09, y + 0.09, 3.0, 4.1, WOOD_D, skip=("-z", "+x" if not outer else "-x"))


def cannon(mb, x, y):
    b2(mb, x - 0.42, x + 0.42, y - 0.45, y + 0.45, 3.02, 3.35, WOOD, skip=("-z",))
    beam(mb, (x + 0.42, y, 3.62), (x - 0.5, y, 3.62), 0.34, IRON)
    b2(mb, x - 0.44, x + 0.44, y - 0.48, y + 0.48, 3.0, 3.02, IRON_D, skip=("-z", "+z"))


def castle(mb, s, top, stern):
    """A raised castle at one end of the deck: solid (its collider is the box in C#), with a door and windows."""
    st = [12.0, 15.0, 16.5, 17.4, 18.0]
    # The front wall facing the deck.
    fy = s * 12.0
    cols = [WOOD_L, WOOD, WOOD_L, WOOD]
    zs = [3.0, top * 0.25 + 2.25, top * 0.5 + 1.5, top * 0.75 + 0.75, top]
    for k in range(4):
        mb.face([(-7.0, fy, zs[k]), (7.0, fy, zs[k]), (7.0, fy, zs[k + 1]), (-7.0, fy, zs[k + 1])], cols[k], hint=(0, -s, 0))
    d0, d1 = (fy, fy - 0.08) if s > 0 else (fy + 0.08, fy)
    y0, y1 = min(d0, d1), max(d0, d1)
    # A door in the middle, two lit windows either side.
    skipf = ("+y",) if s > 0 else ("-y",)
    b2(mb, -1.0, 1.0, y0, y1, 3.0, 5.05, IRON_D, skip=skipf + ("-z",))
    for wx in (-4.2, 4.2):
        b2(mb, wx - 0.65, wx + 0.65, y0, y1, 3.75, 4.65, LAMP, skip=skipf)
    # Side walls and ends, from the deck to the top.
    prev = None
    for y in st:
        here = (hw(y), s * y)
        if prev:
            for sx in (-1, 1):
                mb.face([(sx * prev[0], prev[1], 3.0), (sx * here[0], here[1], 3.0), (sx * here[0], here[1], top), (sx * prev[0], prev[1], top)],
                        HULL_L if stern else HULL, hint=(sx, 0, 0))
        prev = here
    w = hw(18.0)
    ye = s * 18.0
    mb.face([(-w, ye, 3.0), (w, ye, 3.0), (w, ye, top), (-w, ye, top)], HULL_D, hint=(0, s, 0))
    # The top: its plan as one face.
    plan = [(-hw(y), s * y) for y in st] + [(hw(y), s * y) for y in reversed(st)]
    mb.face([(p[0], p[1], top) for p in plan], DECK_C, hint=(0, 0, 1))
    # A rim round the top.
    for sx in (-1, 1):
        for a, b in zip(st, st[1:]):
            xa, xb = sx * hw(a), sx * hw(b)
            ia, ib = sx * (hw(a) - 0.25), sx * (hw(b) - 0.25)
            mb.face([(xa, s * a, top), (xb, s * b, top), (xb, s * b, top + 0.42), (xa, s * a, top + 0.42)], GOLD_D, hint=(sx, 0, 0))
            mb.face([(ia, s * a, top + 0.42), (ib, s * b, top + 0.42), (xb, s * b, top + 0.42), (xa, s * a, top + 0.42)], WOOD_D, hint=(0, 0, 1))
            mb.face([(ia, s * a, top), (ib, s * b, top), (ib, s * b, top + 0.42), (ia, s * a, top + 0.42)], WOOD_D, hint=(-sx, 0, 0))
    if stern:
        # The stern gallery: lit windows and lanterns on the transom's flanks, a ship's wheel on top.
        for sx in (-1, 1):
            for yy in (15.6,):
                a, b = s * (yy - 0.75), s * (yy + 0.75)
                xa, xb = sx * (hw(yy - 0.75) + 0.03), sx * (hw(yy + 0.75) + 0.03)
                mb.face([(xa, a, 4.1), (xb, b, 4.1), (xb, b, 5.1), (xa, a, 5.1)], LAMP, hint=(sx, 0, 0))
        cyl(mb, 0.0, s * 12.9, top, top + 0.9, 0.12, 0.09, 6, WOOD_D, bottom=False)
        cyl(mb, 0.0, s * 12.9, top + 0.9, top + 1.03, 0.5, 0.5, 8, WOOD, top=GOLD_D)
        cyl(mb, -4.6, s * 13.3, top, top + 1.2, 0.09, 0.09, 6, IRON_D, bottom=False)
        cyl(mb, -4.6, s * 13.3, top + 1.2, top + 1.65, 0.24, 0.2, 6, LAMP, top=IRON_D)
        cyl(mb, 4.6, s * 13.3, top, top + 1.2, 0.09, 0.09, 6, IRON_D, bottom=False)
        cyl(mb, 4.6, s * 13.3, top + 1.2, top + 1.65, 0.24, 0.2, 6, LAMP, top=IRON_D)
    else:
        # Coiled rope and a keg on the forecastle.
        cyl(mb, 3.2, s * 13.6, top, top + 0.26, 0.62, 0.55, 8, ROPE, top=ROPE_D, bottom=False)
        cyl(mb, -3.2, s * 13.6, top, top + 0.7, 0.38, 0.38, 8, WOOD_L, top=WOOD_D, bottom=False)


def sail(col, col_d):
    def build(mb):
        # A billowing square sail hung from its yard, a pale skull on it. The yard is at the top edge (the sway's pivot).
        nx, nz = 6, 4
        W, H = 8.4, 3.5

        def p(i, k):
            u, v = i / nx * 2 - 1, k / nz
            depth = 0.85 * (1 - u * u) * math.sin(v * math.pi * 0.9 + 0.2)
            return (u * W / 2, depth - 0.4, -v * H)
        for i in range(nx):
            for k in range(nz):
                c = col if (i + k) % 2 == 0 else col_d
                mb.face([p(i, k), p(i + 1, k), p(i + 1, k + 1), p(i, k + 1)], c, hint=(0, 1, 0))
                back = [Vector(q) - Vector((0, 0.03, 0)) for q in (p(i, k), p(i + 1, k), p(i + 1, k + 1), p(i, k + 1))]
                mb.face(back, c, hint=(0, -1, 0))
        # Skull badge, floated a little off both faces of the belly.
        for s in (1, -1):
            yb = 0.62 if s > 0 else 0.12
            pts = [(1.0 * math.cos(a), 1.0 * math.sin(a)) for a in [2 * math.pi * j / 8 for j in range(8)]]
            mb.face([(x * 0.85, yb + (0.05 if s > 0 else -0.05), z * 0.85 - 1.6) for x, z in pts], CREAM, hint=(0, s, 0))
            for ex in (-0.34, 0.34):
                eye = [(0.2 * math.cos(a), 0.2 * math.sin(a)) for a in [2 * math.pi * j / 6 for j in range(6)]]
                mb.face([(x + ex, yb + (0.08 if s > 0 else -0.08), z - 1.45) for x, z in eye], BLUE_D if col == BLUE else "1f1d1c", hint=(0, s, 0))
    return build


# ---- gangplank: the high end at +Y, its top meeting the deck at +3 at y = 7. Solid-looking sides: the collider is a wedge.
def plank_z(y):
    return (y + 7.0) / 14.0 * 3.0


def gangplank(mb):
    n = 14
    for i in range(n):
        y0, y1 = -7.0 + i, -6.0 + i
        c = DECK_A if i % 3 == 0 else DECK_B if i % 3 == 1 else DECK_C
        mb.face([(-4, y0, plank_z(y0)), (4, y0, plank_z(y0)), (4, y1, plank_z(y1)), (-4, y1, plank_z(y1))], c, hint=(0, 0, 1))
        for s in (-1, 1):
            mb.face([(s * 4, y0, 0.0), (s * 4, y1, 0.0), (s * 4, y1, plank_z(y1)), (s * 4, y0, plank_z(y0))], WOOD if i % 2 else WOOD_D, hint=(s, 0, 0))
    # Cleats across it: lifted, so they stand off the planks.
    for y in (-5.5, -2.5, 0.5, 3.5, 5.5):
        y0, y1 = y - 0.1, y + 0.1
        lift = 0.05
        mb.face([(-3.6, y0, plank_z(y0) + lift), (3.6, y0, plank_z(y0) + lift), (3.6, y1, plank_z(y1) + lift), (-3.6, y1, plank_z(y1) + lift)], WOOD_D, hint=(0, 0, 1))
        mb.face([(-3.6, y0, plank_z(y0)), (3.6, y0, plank_z(y0)), (3.6, y0, plank_z(y0) + lift), (-3.6, y0, plank_z(y0) + lift)], HULL_D, hint=(0, -1, 0))
        mb.face([(-3.6, y1, plank_z(y1)), (3.6, y1, plank_z(y1)), (3.6, y1, plank_z(y1) + lift), (-3.6, y1, plank_z(y1) + lift)], HULL_D, hint=(0, 1, 0))
    # Posts and ropes: 1.2 m rail on both sides.
    posts = [-6.4, -3.2, 0.0, 3.2, 6.8]
    for s in (-1, 1):
        for y in posts:
            z = plank_z(y)
            top = plank_z(y) + 1.2
            b2(mb, s * 3.8 - 0.09, s * 3.8 + 0.09, y - 0.09, y + 0.09, z - 0.03, top, WOOD_D, top=GOLD_D, skip=("-z",))
        for y0, y1 in zip(posts, posts[1:]):
            a = (s * 3.8, y0, plank_z(y0) + 1.15)
            b = (s * 3.8, y1, plank_z(y1) + 1.15)
            m = (s * 3.8, (y0 + y1) / 2, (a[2] + b[2]) / 2 - 0.14)
            rope(mb, a, m, 0.06, ROPE)
            rope(mb, m, b, 0.06, ROPE)


# ---- rope bridge
BRIDGE = [(-14.0, 0.0), (-10.0, 0.9), (0.0, 0.72), (10.0, 0.9), (14.0, 0.0)]


def bridge_z(y):
    for (y0, z0), (y1, z1) in zip(BRIDGE, BRIDGE[1:]):
        if y <= y1:
            return z0 + (z1 - z0) * (y - y0) / (y1 - y0)
    return BRIDGE[-1][1]


def rope_bridge(mb):
    n = 28
    for i in range(n):
        y0, y1 = -14.0 + i, -13.0 + i
        c = WOOD_L if i % 3 == 0 else WOOD if i % 3 == 1 else DECK_C
        mb.face([(-3, y0, bridge_z(y0)), (3, y0, bridge_z(y0)), (3, y1, bridge_z(y1)), (-3, y1, bridge_z(y1))], c, hint=(0, 0, 1))
        for s in (-1, 1):
            mb.face([(s * 3, y0, BED), (s * 3, y1, BED), (s * 3, y1, bridge_z(y1) - 0.12), (s * 3, y0, bridge_z(y0) - 0.12)], HULL_D, hint=(s, 0, 0))
            mb.face([(s * 3, y0, bridge_z(y0) - 0.12), (s * 3, y1, bridge_z(y1) - 0.12), (s * 3, y1, bridge_z(y1)), (s * 3, y0, bridge_z(y0))], ROPE, hint=(s, 0, 0))
    posts = [-13.0, -6.5, 0.0, 6.5, 13.0]
    for s in (-1, 1):
        for y in posts:
            z = bridge_z(y)
            tall = 1.6 if abs(y) > 6.6 else 1.25
            cyl(mb, s * 2.82, y, z - 0.02, z + tall, 0.14, 0.11, 6, WOOD_D, top=WOOD, bottom=False)
        for y0, y1 in zip(posts, posts[1:]):
            t0 = bridge_z(y0) + (1.5 if abs(y0) > 6.6 else 1.15)
            t1 = bridge_z(y1) + (1.5 if abs(y1) > 6.6 else 1.15)
            seg = 5
            last = (s * 2.82, y0, t0)
            for j in range(1, seg + 1):
                u = j / seg
                y = y0 + (y1 - y0) * u
                z = t0 + (t1 - t0) * u - 0.5 * 4 * u * (1 - u)
                here = (s * 2.82, y, z)
                rope(mb, last, here, 0.07, ROPE)
                if j < seg:
                    rope(mb, here, (s * 2.82, y, bridge_z(y) + 0.02), 0.035, ROPE_D)
                last = here
    # Mooring pile tops at the bed, for the part's full height of look: the skirt reaches BED already.


# ---- the skull rock: two faces, a tunnel along X
def skull_ring(x):
    """The rock's outline at station x: from the ground on +Y over the top to the ground on -Y."""
    table = [(0.0, 10.0, 12.0), (4.0, 10.0, 12.0), (8.0, 9.4, 11.5), (11.0, 8.0, 10.5), (11.6, 7.2, 9.7)]
    a = abs(x)
    for (x0, w0, h0), (x1, w1, h1) in zip(table, table[1:]):
        if a <= x1:
            t = (a - x0) / (x1 - x0)
            w, h = w0 + (w1 - w0) * t, h0 + (h1 - h0) * t
            break
    pts = []
    n = 12
    for i in range(n + 1):
        th = math.pi * i / n
        c, s = math.cos(th), math.sin(th)
        y = w * (abs(c) ** 0.7) * (1 if c >= 0 else -1)
        z = h * (s ** 0.7)
        j = 1.0 + 0.035 * math.sin(i * 2.3 + a * 0.9) if 0 < i < n else 1.0
        pts.append((y * j, min(z * j, 12.0) if i != n // 2 else h))
    return pts


def tunnel_ring(half, apex):
    """Same count as skull_ring: the tunnel's outline, walls up to 4 m and an arch to the apex."""
    pts = []
    n = 12
    for i in range(n + 1):
        th = math.pi * i / n
        c, s = math.cos(th), math.sin(th)
        if i == 0:
            pts.append((half, 0.0))
        elif i == n:
            pts.append((-half, 0.0))
        elif i <= 2 or i >= 10:
            sgn = 1 if i <= 2 else -1
            k = i if i <= 2 else n - i
            pts.append((sgn * half, 4.0 * k / 3.0))
        else:
            pts.append((half * c * 1.0, 4.0 + (apex - 4.0) * s))
    return pts


def rock_col(i, x):
    return (ROCK if (i + int(abs(x))) % 3 == 0 else ROCK_L if (i + int(abs(x))) % 3 == 1 else ROCK_LL)


def skull(mb):
    st = [-11.6, -11.0, -8.0, -4.0, 0.0, 4.0, 8.0, 11.0, 11.6]
    rings = {x: skull_ring(x) for x in st}
    # The outer rock.
    for a, b in zip(st, st[1:]):
        ra, rb = rings[a], rings[b]
        for i in range(12):
            z_mid = (ra[i][1] + ra[i + 1][1]) / 2
            col = MOSS if z_mid > 10.7 and (i + int(a)) % 2 == 0 else rock_col(i, a)
            mb.face([(a, ra[i][0], ra[i][1]), (a, ra[i + 1][0], ra[i + 1][1]), (b, rb[i + 1][0], rb[i + 1][1]), (b, rb[i][0], rb[i][1])], col,
                    away=(((a + b) / 2), 0, 3.0))
    # The two faces: bone from ring to the tunnel's mouth.
    mouth = tunnel_ring(3.5, 5.5)
    for s in (-1, 1):
        x = s * 11.6
        r = rings[x]
        for i in range(12):
            c = BONE if i % 2 == 0 else BONE_D
            mb.face([(x, r[i][0], r[i][1]), (x, r[i + 1][0], r[i + 1][1]), (x, mouth[i + 1][0], mouth[i + 1][1]), (x, mouth[i][0], mouth[i][1])], c,
                    hint=(s, 0, 0))
        # Eye sockets: dark plates raised off the face, a brow over each.
        for ey in (-3.65, 3.65):
            ring = [(ey + 1.75 * math.cos(2 * math.pi * j / 10), 7.8 + 1.5 * math.sin(2 * math.pi * j / 10)) for j in range(10)]
            xe = s * 11.74
            mb.face([(xe, p[0], p[1]) for p in ring], BLACK, hint=(s, 0, 0))
            for j in range(10):
                p, q = ring[j], ring[(j + 1) % 10]
                mb.face([(x, p[0], p[1]), (x, q[0], q[1]), (xe, q[0], q[1]), (xe, p[0], p[1])], BONE_D, away=(x, ey, 7.8))
            # The brow, leaning out: the part's full length (+-12).
            by0, by1 = ey - 2.1, ey + 2.1
            xo = s * 12.0
            mb.face([(x, by0, 9.55), (x, by1, 9.55), (xo, by1, 9.2), (xo, by0, 9.2)], BONE_L, hint=(s, 0, 0.5))
            mb.face([(xo, by0, 9.2), (xo, by1, 9.2), (x, by1, 9.0), (x, by0, 9.0)], BONE_D, hint=(s, 0, -0.5))
            mb.face([(x, by0, 9.55), (xo, by0, 9.2), (x, by0, 9.0)], BONE_D, hint=(0, -1, 0))
            mb.face([(x, by1, 9.55), (xo, by1, 9.2), (x, by1, 9.0)], BONE_D, hint=(0, 1, 0))
        # The nose: a dark upside-down heart over the mouth.
        xn = s * 11.72
        nose = [(0.0, 7.25), (0.62, 6.2), (0.0, 5.92), (-0.62, 6.2)]
        mb.face([(xn, p[0], p[1]) for p in nose], BLACK, hint=(s, 0, 0))
        for j in range(4):
            p, q = nose[j], nose[(j + 1) % 4]
            mb.face([(x, p[0], p[1]), (x, q[0], q[1]), (xn, q[0], q[1]), (xn, p[0], p[1])], BONE_D, away=(x, 0, 6.5))
        # The teeth: upper row hanging over the mouth; lower jaw blocks either side. No colliders, above a car's roof.
        for k in range(7):
            ty = -3.0 + k
            tz1 = 4.0 + (5.5 - 4.0) * math.sin(math.acos(max(-1.0, min(1.0, ty / 3.5))))
            tz0 = tz1 - 0.72
            x0, x1 = (x, x + 0.4) if s > 0 else (x - 0.4, x)
            b2(mb, x0, x1, ty - 0.38, ty + 0.38, tz0, tz1 + 0.01, BONE_L, skip=("-x" if s > 0 else "+x", "+z"))
        for sy in (-1, 1):
            for k, tz in enumerate((0.0, 1.0, 2.0)):
                y0, y1 = (3.5, 4.4) if sy > 0 else (-4.4, -3.5)
                x0, x1 = (x, x + 0.32) if s > 0 else (x - 0.32, x)
                b2(mb, x0, x1, y0, y1, tz + 0.06, tz + 0.92, BONE_L if k != 1 else BONE, skip=("-x" if s > 0 else "+x",))
    # The tunnel: straight walls, a wider chamber in the middle for the treasure.
    tst = [(-11.6, 3.5, 5.5), (-5.2, 3.5, 5.5), (-4.8, 5.0, 6.3), (4.8, 5.0, 6.3), (5.2, 3.5, 5.5), (11.6, 3.5, 5.5)]
    for (a, ha, aa), (b, hb, ab) in zip(tst, tst[1:]):
        ra, rb = tunnel_ring(ha, aa), tunnel_ring(hb, ab)
        for i in range(12):
            col = ROCK_D if i % 2 == 0 else "665c52"
            mb.face([(a, ra[i][0], ra[i][1]), (a, ra[i + 1][0], ra[i + 1][1]), (b, rb[i + 1][0], rb[i + 1][1]), (b, rb[i][0], rb[i][1])], col,
                    hint=(0, -sum(p[0] for p in (ra[i], ra[i + 1])), -sum(p[1] - 2.8 for p in (ra[i], ra[i + 1]))))
    # A few gold veins in the chamber's walls.
    for sy in (-1, 1):
        for x0, z0 in ((-3.4, 3.2), (1.1, 3.6), (3.0, 2.6)):
            y = sy * 4.96
            mb.face([(x0, y, z0), (x0 + 0.7, y, z0 + 0.15), (x0 + 0.4, y, z0 + 0.65)], GOLD_L, hint=(0, -sy, 0))
    # Stubby bushes on the crown.
    for bx, by in ((-5.0, 3.0), (5.0, -3.0), (0.0, -6.5), (0.5, 6.0)):
        hgt = skull_top(bx, by)
        cyl(mb, bx, by, hgt - 0.5, min(hgt + 0.0, 12.0), 1.0, 0.65, 6, LEAF_D, top=LEAF, bottom=False)


def skull_top(x, y):
    ring = skull_ring(x)
    best = 0.0
    for i in range(12):
        a, b = ring[i], ring[i + 1]
        if min(a[0], b[0]) <= y <= max(a[0], b[0]):
            t = (y - a[0]) / (b[0] - a[0]) if abs(b[0] - a[0]) > 1e-6 else 0.0
            best = max(best, a[1] + (b[1] - a[1]) * t)
    return best


# ---- palm
def palm(mb):
    pts = [(0.0, 0.0, 0.0), (0.18, 0.05, 1.6), (0.5, 0.12, 3.2), (0.95, 0.22, 4.9), (1.35, 0.3, 6.1)]
    radii = [0.26, 0.22, 0.19, 0.16, 0.14]
    n = 6
    for k in range(4):
        p0, p1 = pts[k], pts[k + 1]
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            a0 = (p0[0] + radii[k] * math.cos(t0), p0[1] + radii[k] * math.sin(t0), p0[2])
            a1 = (p0[0] + radii[k] * math.cos(t1), p0[1] + radii[k] * math.sin(t1), p0[2])
            b0 = (p1[0] + radii[k + 1] * math.cos(t0), p1[1] + radii[k + 1] * math.sin(t0), p1[2])
            b1 = (p1[0] + radii[k + 1] * math.cos(t1), p1[1] + radii[k + 1] * math.sin(t1), p1[2])
            mb.face([a0, a1, b1, b0], BARK if (i + k) % 2 else BARK_L, away=((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2, (p0[2] + p1[2]) / 2))
    top = Vector(pts[-1])
    fronds = 8
    rnd = random.Random(5)
    for f in range(fronds):
        yaw = 2 * math.pi * f / fronds + rnd.uniform(-0.12, 0.12)
        d = Vector((math.cos(yaw), math.sin(yaw), 0))
        side = Vector((-math.sin(yaw), math.cos(yaw), 0))
        length = 3.1 if f % 2 == 0 else 2.7
        rise = 0.85
        stations = [(0.0, 0.05), (0.35, 0.42), (0.7, 0.34), (1.0, 0.02)]
        col = LEAF if f % 3 == 0 else LEAF_D if f % 3 == 1 else LEAF_L
        for j in range(3):
            u0, w0 = stations[j]
            u1, w1 = stations[j + 1]
            c0 = top + d * (u0 * length) + Vector((0, 0, rise * math.sin(u0 * 2.6) - 1.7 * u0 * u0))
            c1 = top + d * (u1 * length) + Vector((0, 0, rise * math.sin(u1 * 2.6) - 1.7 * u1 * u1))
            # A fold along the rib: two blades, one quad each.
            droop = 0.22
            for s in (-1, 1):
                mb.face([c0, c1, c1 + side * (s * w1) + Vector((0, 0, -droop * w1)), c0 + side * (s * w0) + Vector((0, 0, -droop * w0))], col,
                        hint=(0, 0, 1))
    for cx, cy, cz in ((0.22, 0.18, -0.2), (-0.2, 0.14, -0.26), (0.02, -0.24, -0.24)):
        c = top + Vector((cx, cy, cz))
        cyl(mb, c.x, c.y, c.z - 0.13, c.z + 0.13, 0.15, 0.15, 6, WOOD_D, top=HULL_D, bcol=HULL_D)


# ---- barrel
def barrel(mb):
    prof = [(0.5, 0.0), (0.58, 0.2), (0.6, 0.75), (0.58, 1.3), (0.5, 1.5)]
    revolve(mb, prof, 8, [WOOD_L, WOOD, WOOD, WOOD_L])
    mb.face([(0.5 * math.cos(2 * math.pi * i / 8), 0.5 * math.sin(2 * math.pi * i / 8), 1.5) for i in range(8)], WOOD_D, hint=(0, 0, 1))
    for z0, z1, r0, r1 in ((0.2, 0.32, 0.585, 0.595), (1.18, 1.3, 0.595, 0.585)):
        # Iron hoops stood off the staves.
        for i in range(8):
            t0, t1 = 2 * math.pi * i / 8, 2 * math.pi * (i + 1) / 8
            mb.face([(r0 * math.cos(t0), r0 * math.sin(t0), z0), (r0 * math.cos(t1), r0 * math.sin(t1), z0),
                     (r1 * math.cos(t1), r1 * math.sin(t1), z1), (r1 * math.cos(t0), r1 * math.sin(t0), z1)], IRON, away=(0, 0, (z0 + z1) / 2))


# ---- chest and treasure
def chest(mb):
    b2(mb, -0.9, 0.9, -0.6, 0.6, 0.0, 0.7, WOOD_L, skip=("-z", "+z"))
    # The lid, open back, gold spilling out at its mouth.
    b2(mb, -0.92, 0.92, -0.64, -0.5, 0.7, 1.45, WOOD, skip=("-z",))
    b2(mb, -0.86, 0.86, -0.5, 0.56, 0.62, 0.74, GOLD, top=GOLD_L, skip=("-z",))
    for x in (-0.65, 0.65):
        b2(mb, x - 0.07, x + 0.07, -0.63, 0.63, 0.0, 0.71, IRON_D, skip=("-z", "+z"))
    for x, y, r in ((-0.3, 0.2, 0.2), (0.25, -0.1, 0.22), (0.5, 0.3, 0.14)):
        cyl(mb, x, y, 0.74, 0.86, r, r * 0.7, 6, GOLD_L, top=GOLD, bottom=False)


def treasure(mb):
    # A long heap of coin, goblets and chests along the tunnel's chamber wall (its flat back at +Y, on the wall).
    nx, ny = 10, 3
    W, D = 5.0, 1.5

    def h(i, k):
        u = i / nx * 2 - 1
        v = k / ny
        return 1.25 * (1 - u * u) * math.sin(v * math.pi * 0.5 + 0.25) * (1.0 if k else 0.0) * (0.85 + 0.15 * math.sin(i * 2.1))
    for i in range(nx):
        for k in range(ny):
            x0, x1 = -W + 2 * W * i / nx, -W + 2 * W * (i + 1) / nx
            y0, y1 = -D / 2 + D * k / ny, -D / 2 + D * (k + 1) / ny
            mb.face([(x0, y0, h(i, k)), (x1, y0, h(i + 1, k)), (x1, y1, h(i + 1, k + 1)), (x0, y1, h(i, k + 1))],
                    GOLD_L if (i + k) % 3 == 0 else GOLD if (i + k) % 3 == 1 else GOLD_D, hint=(0, 0, 1))
    for x, y, z, r in ((-2.8, -0.1, 0.55, 0.26), (0.6, 0.2, 1.1, 0.3), (2.7, 0.0, 0.62, 0.24)):
        cyl(mb, x, y, z - 0.1, z + 0.32, r * 0.7, r, 6, GOLD_L, top=GOLD_D)
    for x, s in ((-1.0, 0.8), (1.8, 0.7)):
        b2(mb, x - 0.7 * s, x + 0.7 * s, 0.1 - 0.42 * s, 0.1 + 0.42 * s, 0.9, 0.9 + 0.62 * s, WOOD, top=GOLD_D, skip=("-z",))


# ---- rocks, cliffs, wall
def rock(mb):
    rnd = random.Random(19)
    n = 8
    rings = []
    zs = [0.0, 1.2, 2.3, 3.0]
    sc = [1.0, 0.92, 0.6, 0.0]
    for k, z in enumerate(zs):
        ring = []
        for i in range(n):
            a = 2 * math.pi * i / n
            j = 1.0 + (rnd.uniform(-0.12, 0.12) if k and k < 3 else 0.0)
            ring.append((3.0 * sc[k] * j * math.cos(a), 2.5 * sc[k] * j * math.sin(a), z))
        rings.append(ring)
    for k in range(3):
        for i in range(n):
            j = (i + 1) % n
            col = ROCK_D if k == 0 else ROCK if (i + k) % 2 == 0 else ROCK_L
            if k < 2:
                mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], col, away=(0, 0, 1.0))
            else:
                mb.face([rings[k][i], rings[k][j], rings[k + 1][i]], MOSS if i % 2 else col, away=(0, 0, 1.6))


def wall(mb):
    """Rock wall with a timber cap, no end caps: the pieces meet exactly end to end."""
    ys = [-5.0, -3.0, -1.0, 1.0, 3.0, 5.0]
    zs = [0.0, 1.05, 2.1, 2.72]
    rnd = random.Random(23)
    off = {}
    for j, y in enumerate(ys):
        for k, z in enumerate(zs):
            end = j == 0 or j == len(ys) - 1
            off[(j, k)] = 0.5 if end else rnd.uniform(0.40, 0.5)
    for s in (-1, 1):
        for j in range(len(ys) - 1):
            for k in range(len(zs) - 1):
                col = ROCK_D if k == 0 else ROCK if (j + k) % 2 else ROCK_L
                def P(jj, kk):
                    return (s * off[(jj, kk)], ys[jj], zs[kk])
                mb.face([P(j, k), P(j + 1, k), P(j + 1, k + 1), P(j, k + 1)], col, hint=(s, 0, 0))
    for j in range(len(ys) - 1):
        mb.face([(-off[(j, 3)], ys[j], zs[3]), (off[(j, 3)], ys[j], zs[3]), (off[(j + 1, 3)], ys[j + 1], zs[3]), (-off[(j + 1, 3)], ys[j + 1], zs[3])], ROCK_D, hint=(0, 0, 1))
    # Timber cap lashed on top, its posts through it.
    b2(mb, -0.3, 0.3, -5.0, 5.0, 2.72, 2.9, WOOD, top=WOOD_L, skip=("-z", "+y", "-y"))
    for y in (-3.4, 0.0, 3.4):
        b2(mb, -0.14, 0.14, y - 0.14, y + 0.14, 2.9, 3.0, WOOD_D, skip=("-z",))


def cliff(mb):
    """A backdrop bluff: a face towards the cove (-Y here, turned in code), tiers of rock, a grassy top."""
    W, D, H = 22.0, 9.0, 26.0
    nx = 14
    rnd = random.Random(61)
    tiers = [(0.0, 1.0), (4.0, 0.93), (9.0, 0.8), (14.0, 0.63), (18.0, 0.55), (22.0, 0.4), (26.0, 0.22)]
    rings = []
    for z, s in tiers:
        ring = []
        for i in range(nx):
            a = 2 * math.pi * i / nx + math.pi / nx
            j = 1.0 if s == 1.0 else rnd.uniform(0.86, 1.08)
            xv = W * s * j * math.cos(a) / math.cos(math.pi / nx)
            yv = D * s * j * math.sin(a) / math.cos(math.pi / nx)
            ring.append((max(-W, min(W, xv)), max(-D, min(D, yv)), z))
        rings.append(ring)
    for k in range(len(rings) - 1):
        for i in range(nx):
            j = (i + 1) % nx
            col = ROCK_D if k == 0 else ROCK if (i + k) % 2 == 0 else ROCK_L if k < 4 else LEAF_D
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], col, away=(0, 0, tiers[k][0] + 1))
    mb.face(list(rings[-1]), LEAF, hint=(0, 0, 1))
    # Force the full footprint and height: an arrow of rock at the corners, grass tufts on the ledges.
    for cx, cy, z, r in ((-11.0, -1.0, 7.2, 3.0), (10.0, 2.0, 13.8, 2.6), (-5.0, 3.0, 20.8, 2.0)):
        cyl(mb, cx, cy, z, z + 1.3, r, r * 0.55, 6, LEAF_D, top=LEAF_L, bottom=False)


def rowboat(mb):
    table = [(-2.75, 0.2), (-2.2, 0.72), (-0.8, 1.05), (0.8, 1.1), (2.0, 0.72), (2.75, 0.0)]
    for (y0, w0), (y1, w1) in zip(table, table[1:]):
        for s in (-1, 1):
            mb.face([(s * w0 * 0.55, y0, 0.0), (s * w1 * 0.55, y1, 0.0), (s * w1, y1, 0.86), (s * w0, y0, 0.86)], WOOD_L, hint=(s, 0, -0.2))
            mb.face([(s * w0 * 0.92, y0, 0.62), (s * w1 * 0.92, y1, 0.62), (s * w1, y1, 0.86), (s * w0, y0, 0.86)], WOOD_D, hint=(-s, 0, 0.3))
        mb.face([(-w0 * 0.92, y0, 0.62), (w0 * 0.92, y0, 0.62), (w1 * 0.92, y1, 0.62), (-w1 * 0.92, y1, 0.62)], HULL, hint=(0, 0, 1))
    for y in (-1.0, 0.8):
        b2(mb, -0.9, 0.9, y - 0.14, y + 0.14, 0.7, 0.76, DECK_A, skip=("-z",))
    w = table[0][1]
    mb.face([(-w, -2.75, 0.0), (w, -2.75, 0.0), (w, -2.75, 0.86), (-w, -2.75, 0.86)], WOOD, hint=(0, -1, 0))
    beam(mb, (0.6, -2.0, 0.76), (1.05, 1.9, 0.95), 0.07, WOOD_D)
    b2(mb, 0.96, 1.1, 1.75, 2.35, 0.86, 0.91, DECK_B, skip=())


def gull(mb):
    """A gull with its wings in a shallow V, seen from any side."""
    for s in (-1, 1):
        mb.face([(s * 0.06, -0.24, 0.0), (s * 0.06, 0.24, 0.0), (s * 0.95, 0.06, 0.32), (s * 0.95, -0.05, 0.32)], GULL if s > 0 else GULL_D, hint=(0, 0, 1))
        mb.face([(s * 0.06, -0.24, -0.015), (s * 0.06, 0.24, -0.015), (s * 0.95, 0.06, 0.305), (s * 0.95, -0.05, 0.305)], GULL_D, hint=(0, 0, -1))
    cyl(mb, 0, 0, -0.08, 0.08, 0.11, 0.11, 6, GULL, top=GULL, bcol=GULL_D)
    mb.face([(-0.08, 0.1, 0.02), (0.08, 0.1, 0.02), (0.0, 0.5, -0.02)], "e0b030", hint=(0, 0, 1))
    mb.face([(-0.08, -0.1, 0.02), (0.08, -0.1, 0.02), (0.0, -0.46, 0.0)], GULL_D, hint=(0, 0, 1))


PARTS = [
    ("CtfPirateFloor", floor, (142, 78, 0.45), 9000),
    ("CtfPirateWater", water, (142, 78, 0.1), 9000),
    ("CtfPirateShip", ship, (14, 36, 10), 9000),
    ("CtfPirateSailRed", sail(RED, RED_D), (8.4, 1.13, 3.5), 400),
    ("CtfPirateSailBlue", sail(BLUE, BLUE_D), (8.4, 1.13, 3.5), 400),
    ("CtfPirateGangplank", gangplank, (8, 14, 4.157), 1500),
    ("CtfPirateRopeBridge", rope_bridge, (6, 28, 2.54), 3500),
    ("CtfPirateSkullRock", skull, (24, 20, 12), 3500),
    ("CtfPiratePalm", palm, (6.2, 6.18, 6.56), 500),
    ("CtfPirateBarrel", barrel, (1.2, 1.2, 1.5), 300),
    ("CtfPirateChest", chest, (1.84, 1.27, 1.45), 300),
    ("CtfPirateTreasure", treasure, (10, 1.5, 1.42), 400),
    ("CtfPirateRock", rock, (6, 5, 3), 200),
    ("CtfPirateWall", wall, (1, 10, 3), 400),
    ("CtfPirateCliff", cliff, (44, 18, 26), 500),
    ("CtfPirateRowboat", rowboat, (2.2, 5.5, 0.98), 300),
    ("CtfPirateGull", gull, (1.9, 0.96, 0.4), 100),
]
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "CtfPirate.blend")
OUT_REPORT = os.path.join(HERE, "CtfPirate_report.json")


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
    limits = {p[0]: p[3] for p in PARTS}
    bad = 0
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        off = max(abs(raw[i] - dims[i]) / dims[i] for i in range(3))
        flag = "" if off <= 0.03 and tris <= limits[key] and uv_ok else " <<<"
        bad += 1 if flag else 0
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "center": [round(v, 3) for v in rc], "tris": tris,
                    "tris_ok": tris <= limits[key], "uv_in_cells": uv_ok})
        print("PART", key, "raw", [round(v, 2) for v in raw], "dims", dims, "tris", tris, flag, flush=True)
    print("PARTS_FLAGGED", bad, flush=True)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)


if __name__ == "__main__":
    main()
