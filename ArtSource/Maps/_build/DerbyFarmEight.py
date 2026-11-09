# -*- coding: utf-8 -*-
# DEMOLITION DERBY map "Ciftlik Camuru" (docs/MapPlan.md 3.12.2): a figure-8 mud track, the barn in one loop, the silos in
# the other, the two crossing at the middle where the repair kit drops. Parts for the code-built arena
# (Assets/_Game/Scripts/Runtime/Modes/Party/DerbyMode.DerbyFarmEight.cs, DerbyFarmEightLayout.cs: same numbers).
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/DerbyFarmEight.py
# Out: Assets/_Game/Art/Resources/Party/DerbyFarmEight*.fbx, ArtSource/Maps/DerbyFarmEight.blend, ArtSource/Maps/_build/DerbyFarmEight_report.json
# dims (X, Y, Z) = Unity (x, z, y). Blender +X = Unity +X, Blender +Y = Unity +Z once ArenaKit.Dress has turned the model.
# The old farm's barn, silo, fence, bale, stand, flag, light and tractor (DerbyFarm*) are reused as they are.
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
import build_derby_redlight_themes as T  # noqa: E402  (Deck, blob, rect, ribbon)

A = F.A
b2, cyl, beam, pprism, revolve = F.b2, F.cyl, F.beam, F.pprism, F.revolve
Deck, blob, rect = T.Deck, T.blob, T.rect

# ---- the track (DerbyFarmEightLayout.cs has the same numbers)
ROAD_W = 18.0
LOBE_X = 38.0
SQ = math.sqrt(0.5)
RING = LOBE_X * SQ          # the centre line's radius round each lobe's middle (26.87)
ARM = RING                  # middle of the crossing to where the arc begins
WALL_OFF = 0.6              # the fence's middle stands this far off the road's edge
ISLE_R = RING - ROAD_W / 2 - WALL_OFF      # 17.27
ISLE_TIP = (ROAD_W / 2 + WALL_OFF) / SQ    # 13.58: the island's tip from the middle of the crossing

# ---- palette cells
MUD, MUD2, MUD3, MUDL, PUDDLE = "#66543D", "#5C452E", "#403326", "#8A6E48", "#4A4034"
GRASS, GRASS_L, GRASS_D, GRASS_Y = "#4A7838", "#5B9040", "#3F7A3A", "#6FA84A"
HAY, HAY_L, HAY_D, HAY_DD = "#DBB85C", "#E6C35A", "#B89966", "#8E7F4C"
WOOD, WOOD_L, WOOD_D, WOOD_DD, WOOD_G = "#7A5A3C", "#9E7A4C", "#5A4332", "#45331F", "#6B4A2E"
LIME, CREAM, RED, BLACK = "#EDEDEB", "#EFEFEA", "#C8403A", "#2A2A2A"
PINK, YELLOW, ORANGE = "#F0B8C0", "#F5CC1A", "#F28C26"
STEEL, STEEL_L, STEEL_D, STEEL_DD = "#8F979F", "#B6BDC4", "#5A5F66", "#3A3C41"
STONE, STONE_D, TYRE = "#8A8A85", "#7C7F76", "#1A1A1C"
WATER, BARN, ROOF = "#79C3E8", "#9E2E24", "#3A3C41"
LEAF, LEAF_D, LEAF_L = "#4F8F45", "#3B5A35", "#6FAE59"
TILE, PLASTER = "#AD5233", "#F0E6D0"
SOIL, SOIL_D = "#5C452E", "#403326"
CROW = "#121214"


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def road_dist(x, y):
    """Distance of a point to the figure-8's centre line."""
    x, y = abs(x), abs(y)
    a = max(0.0, min(ARM, (x + y) * SQ))
    arm = math.hypot(x - a * SQ, y - a * SQ)
    dx, dy = x - LOBE_X, y
    ang = math.atan2(dy, dx)
    arc = abs(math.hypot(dx, dy) - RING) if ang <= math.radians(135.0) else 1e9
    return min(arm, arc)


def lane(sign, off, a0, step=8.0):
    """One lobe's line, offset (+ outward), from the crossing's upper arm round to its lower arm."""
    pts = []
    for k in range(3):
        a = a0 + (ARM - a0) * k / 3.0
        pts.append((a * SQ - off * SQ, a * SQ + off * SQ))
    n = int(round(270.0 / step))
    for k in range(n + 1):
        th = math.radians(135.0 - 270.0 * k / n)
        pts.append((LOBE_X + (RING + off) * math.cos(th), (RING + off) * math.sin(th)))
    for k in range(1, 3):
        a = ARM + (a0 - ARM) * k / 2.0
        pts.append((a * SQ - off * SQ, -(a * SQ + off * SQ)))
    return [(p[0] * sign, p[1]) for p in pts]


def diamond(half):
    return [(half, 0.0), (0.0, half), (-half, 0.0), (0.0, -half)]


def teardrop(sign, n=28):
    """The island's outline (the fence's middle line), about the lobe's own middle; the tip points at the crossing."""
    pts = [(-sign * (LOBE_X - ISLE_TIP), 0.0)]
    for k in range(n + 1):
        th = math.radians(-135.0 + 270.0 * k / n)
        pts.append((sign * ISLE_R * math.cos(th), ISLE_R * math.sin(th)))
    return pts


# =================== floor ===================
def floor(mb):
    # 160 x 88 x 1: grass, the figure-8 of churned mud, ruts along both loops, puddles and straw. Decals end exactly at the top.
    j = J(811)
    XH, YH = 80.0, 44.0
    IN = 2.0
    # top grass, the bank sloping under the land round it, and a skirt down to z 0
    mb.face([(-XH + IN, -YH + IN, 0.95), (XH - IN, -YH + IN, 0.95), (XH - IN, YH - IN, 0.95), (-XH + IN, YH - IN, 0.95)], GRASS, hint=(0, 0, 1))
    rim = [(-XH, -YH), (XH, -YH), (XH, YH), (-XH, YH)]
    top = [(-XH + IN, -YH + IN), (XH - IN, -YH + IN), (XH - IN, YH - IN), (-XH + IN, YH - IN)]
    for i in range(4):
        i2 = (i + 1) % 4
        nx, ny = ((0, -1), (1, 0), (0, 1), (-1, 0))[i]
        mb.face([(rim[i][0], rim[i][1], 0.55), (rim[i2][0], rim[i2][1], 0.55), (top[i2][0], top[i2][1], 0.95), (top[i][0], top[i][1], 0.95)], GRASS_D, hint=(nx * 0.2, ny * 0.2, 1))
        mb.face([(rim[i][0], rim[i][1], 0.0), (rim[i2][0], rim[i2][1], 0.0), (rim[i2][0], rim[i2][1], 0.55), (rim[i][0], rim[i][1], 0.55)], MUD3, hint=(nx, ny, 0))
    dk = Deck(0.95, top=1.0, step=0.0035)
    for _ in range(130):  # grass tones outside the walls
        r = j(2.0, 5.5)
        x, y = j(-XH + IN + r * 1.3, XH - IN - r * 1.3), j(-YH + IN + r * 1.3, YH - IN - r * 1.3)
        if road_dist(x, y) < ROAD_W / 2 + 2.0 + r * 1.3:
            continue
        dk.flat(blob(x, y, r, 7, j, rot=j(0, 1)), 0.951, GRASS_L if j(0, 1) < 0.5 else GRASS_D)
    for _ in range(46):  # mud thrown over the fence
        s = j(-1, 1)
        pts = lane(1 if s > 0 else -1, ROAD_W / 2 + 2.2, 13.0)
        x, y = pts[int(j(0, len(pts) - 0.01))]
        dk.flat(blob(x, y, j(0.7, 1.9), 6, j, rot=j(0, 6)), 0.953, MUD2)
    # the road: two lobes and the diamond between them meet edge to edge
    for w, col, z in ((ROAD_W + 2.6, MUD2, 0.957), (ROAD_W - 0.8, MUD, 0.962)):
        for sign in (1, -1):
            dk.band(lane(sign, 0.0, w / 2), w, z, col)
        dk.flat(diamond(w / 2 / SQ), z, col)
    for _ in range(110):  # churned patches
        sign = 1 if j(0, 1) < 0.5 else -1
        pts = lane(sign, j(-5.5, 5.5), 12.0)
        x, y = pts[int(j(0, len(pts) - 0.01))]
        r = j(2.0, 3.8)
        dk.flat(blob(x, y, r, 8, j, sx=j(0.8, 1.3), rot=j(0, 3)), 0.965, [MUD2, MUD3, MUDL, MUD2][int(j(0, 3.99))])
    # ruts: three pairs of tracks round each loop, broken here and there
    for sign in (1, -1):
        for lan, ph in ((-5.2, 0.3), (0.0, 1.4), (5.2, 2.2)):
            for off in (-0.85, 0.85):
                pts = lane(sign, lan + off, 15.0, step=10.0)
                run = []
                for i, p in enumerate(pts + [None]):
                    if p is None or math.sin(i * 0.8 + ph * 3 + lan) > 0.75:
                        if len(run) > 1:
                            dk.band(run, 0.42, 0.98, MUD3)
                        run = []
                    else:
                        run.append(p)
    # puddles with dark rims, off the racing line
    for sign in (1, -1):
        for th, off in ((20.0, 5.0), (75.0, -5.5), (-30.0, -5.0), (-85.0, 5.0), (120.0, 4.5), (-125.0, -4.5)):
            t = math.radians(th)
            x, y = sign * (LOBE_X + (RING + off) * math.cos(t)), (RING + off) * math.sin(t)
            r, sx, rot = j(1.8, 3.2), j(0.9, 1.6), j(0, 3)
            dk.flat(blob(x, y, r * 1.15, 9, j, sx=sx, rot=rot), 0.976, MUD3)
            dk.flat(blob(x, y, r, 9, j, sx=sx, rot=rot), 0.99, PUDDLE)
    for _ in range(240):  # straw
        sign = 1 if j(0, 1) < 0.5 else -1
        pts = lane(sign, j(-8.0, 8.0), 12.0)
        x, y = pts[int(j(0, len(pts) - 0.01))]
        dk.flat(rect(x + j(-1, 1), y + j(-1, 1), j(0.8, 1.8), 0.14, j(0, math.pi)), 0.995, HAY if j(0, 1) < 0.6 else HAY_L)
    dk.flush(mb)


# =================== crossing ===================
def crossing(mb):
    # A diamond laid over the floor at the crossing: wet churned mud, lime lines round it, a straw ring and a lime cross for
    # the kit, skid marks of every T-bone across it. Flat (nothing to catch a wheel).
    j = J(823)
    half = (ROAD_W - 0.4) / 2 / SQ   # 12.45
    dk = Deck(0.0, step=0.0025)
    dk.flat(diamond(half), 0.0025, MUD3)
    for _ in range(14):
        a, k = j(0, 2 * math.pi), j(0.1, 0.5)
        dk.flat(blob(half * k * math.cos(a), half * k * math.sin(a), j(1.5, 3.0), 8, j, sx=j(0.9, 1.4), rot=j(0, 3)), 0.004, MUD if j(0, 1) < 0.6 else MUD2)
    # corner duckboards in the four points of the diamond
    for (cx, cy) in ((8.7, 0.0), (-8.7, 0.0), (0.0, 8.7), (0.0, -8.7)):
        for k in range(-2, 3):
            ln = 2.6 - abs(k) * 0.38
            col = (WOOD, WOOD_G, WOOD_L)[(k + 2) % 3]
            if cx != 0:
                dk.flat(rect(cx + k * 0.62, cy, 0.52, ln), 0.008, col)
            else:
                dk.flat(rect(cx, cy + k * 0.62, ln, 0.52), 0.008, col)
    # lime edge: four lines just inside the diamond (mitred quads that only touch at the corners)
    o, i = half - 0.35, half - 0.85
    corners = ((1, 0), (0, 1), (-1, 0), (0, -1))
    for k in range(4):
        a, b = corners[k], corners[(k + 1) % 4]
        dk.flat([(a[0] * o, a[1] * o), (b[0] * o, b[1] * o), (b[0] * i, b[1] * i), (a[0] * i, a[1] * i)], 0.012, LIME)
    # skid marks across, along each road
    for k in range(9):
        t = j(-5.5, 5.5)
        ln = j(5.0, 8.0)
        ang = (1 if k % 2 else -1) * math.pi / 4 + j(-0.2, 0.2)
        cx, cy = t * math.cos(ang + math.pi / 2), t * math.sin(ang + math.pi / 2)
        dk.band([(cx - math.cos(ang) * ln / 2, cy - math.sin(ang) * ln / 2), (cx, cy), (cx + math.cos(ang + 0.1) * ln / 2, cy + math.sin(ang + 0.1) * ln / 2)], 0.34, 0.016, BLACK)
    # straw ring round the kit's spots, the lime cross in its middle
    n = 28
    r0, r1 = 9.0, 9.7
    ring = []
    for k in range(n):
        if k % 7 == 6:   # gaps: the ring is laid by hand
            continue
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        ring.append([(r0 * math.cos(a0), r0 * math.sin(a0)), (r1 * math.cos(a0), r1 * math.sin(a0)), (r1 * math.cos(a1), r1 * math.sin(a1)), (r0 * math.cos(a1), r0 * math.sin(a1))])
    dk.add(ring, HAY, 0.02)
    dk.flat(rect(0, 0, 3.6, 0.8), 0.022, LIME)
    dk.flat(rect(0, -1.2, 0.8, 1.6), 0.022, LIME)
    dk.flat(rect(0, 1.2, 0.8, 1.6), 0.022, LIME)
    for _ in range(40):
        a, k = j(0, 2 * math.pi), j(0.1, 0.8)
        dk.flat(rect(half * k * math.cos(a) * 0.7, half * k * math.sin(a) * 0.7, j(0.6, 1.3), 0.12, j(0, math.pi)), 0.028, HAY_L if j(0, 1) < 0.5 else HAY)
    dk.flush(mb)


# =================== shared bits for the islands ===================
def rail_fence(mb, p0, p1, z=1.15):
    """A low paddock fence along an axis: posts and two rails on the posts' outer side."""
    (x0, y0), (x1, y1) = p0, p1
    ln = math.hypot(x1 - x0, y1 - y0)
    n = max(1, int(round(ln / 2.4)))
    along_x = abs(x1 - x0) > abs(y1 - y0)
    for k in range(n + 1):
        x, y = x0 + (x1 - x0) * k / n, y0 + (y1 - y0) * k / n
        b2(mb, x - 0.09, x + 0.09, y - 0.09, y + 0.09, 0, z + 0.08, WOOD_D, top=WOOD_L, skip=("-z",))
    for rz in (z * 0.5, z):
        col = WOOD_L if rz == z else WOOD
        if along_x:
            b2(mb, min(x0, x1), max(x0, x1), y0 + 0.095, y0 + 0.155, rz - 0.07, rz + 0.04, col)
        else:
            b2(mb, x0 + 0.095, x0 + 0.155, min(y0, y1), max(y0, y1), rz - 0.088, rz + 0.022, col)  # lower: they cross the X rails at the corners


def hay_pile(mb, x, y, r, h):
    revolve(mb, [(r, 0.0), (r * 0.82, h * 0.45), (r * 0.4, h * 0.9), (0.0, h)], 9, [HAY_D, HAY, HAY_L], cx=x, cy=y)


def trough(mb, x, y, ln=2.6):
    b2(mb, x - 0.4, x + 0.4, y - ln / 2, y + ln / 2, 0, 0.55, WOOD_D, top=WOOD_G, skip=("-z",))
    mb.face([(x - 0.28, y - ln / 2 + 0.12, 0.553), (x + 0.28, y - ln / 2 + 0.12, 0.553), (x + 0.28, y + ln / 2 - 0.12, 0.553), (x - 0.28, y + ln / 2 - 0.12, 0.553)], WATER, hint=(0, 0, 1))


def veg_bed(mb, dk, x0, x1, y0, y1, col, j):
    dk.flat([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], 0.009, SOIL_D)
    x = x0 + 0.5
    while x < x1 - 0.3:
        y = y0 + 0.45
        while y < y1 - 0.3:
            cyl(mb, x + j(-0.08, 0.08), y + j(-0.08, 0.08), 0.0, 0.42, 0.26, 0.1, 5, col, bottom=False)
            y += 0.95
        x += 0.95


# =================== barn island ===================
def infield_barn(mb):
    # The left loop's infield (tip to +X, origin the lobe's middle): the barn stands in code at x -3; a dirt yard from its
    # door to the tip, two paddocks with a trough, hay piles, a hen house, vegetable beds, a wheelbarrow.
    j = J(827)
    dk = Deck(0.0, step=0.003)
    mb.face([(p[0], p[1], 0.0) for p in F.ccw(teardrop(-1))], GRASS_D, hint=(0, 0, 1))
    for _ in range(26):
        a, r = j(0, 2 * math.pi), j(2, 13)
        dk.flat(blob(r * math.cos(a), r * math.sin(a), j(1.2, 2.8), 7, j, rot=j(0, 1)), 0.003, GRASS if j(0, 1) < 0.6 else GRASS_L)
    dk.flat([(3.5, -3.0), (13, -3.0), (21.5, -1.6), (21.5, 1.6), (13, 3.0), (3.5, 3.0)], 0.006, MUDL)  # the yard's lane
    dk.flat([(5.0, 4.4), (11.6, 4.4), (11.6, 10.6), (5.0, 10.6)], 0.006, MUD2)    # paddocks trodden bare
    dk.flat([(5.0, -10.6), (11.6, -10.6), (11.6, -4.4), (5.0, -4.4)], 0.006, MUD2)
    dk.flat(blob(9.4, -8.6, 1.5, 8, j, sx=1.3), 0.012, PUDDLE)
    dk.flat(blob(-13.6, 4.0, 2.2, 8, j), 0.006, MUDL)                              # the hens' scratch
    veg_bed(mb, dk, -8.0, -3.0, 11.0, 14.5, LEAF, j)
    veg_bed(mb, dk, -8.0, -3.0, -14.5, -11.0, LEAF_L, j)
    dk.flush(mb)
    for yy in (4.2, 10.8):
        rail_fence(mb, (4.8, yy), (11.8, yy))
        rail_fence(mb, (4.8, -yy), (11.8, -yy))
    for sgn in (1, -1):
        rail_fence(mb, (11.8, sgn * 4.2), (11.8, sgn * 10.8))
        rail_fence(mb, (4.8, sgn * 7.6), (4.8, sgn * 10.8))  # the side by the lane stands open half way
    trough(mb, 10.6, 7.8)
    hay_pile(mb, 16.5, 4.6, 1.6, 2.5)
    hay_pile(mb, 18.6, -3.4, 1.3, 2.0)
    hay_pile(mb, 15.4, -5.6, 1.1, 1.7)
    # the hen house, on legs, with a ramp
    for dx, dy in ((-15.0, 2.9), (-12.6, 2.9), (-15.0, 5.1), (-12.6, 5.1)):
        b2(mb, dx - 0.07, dx + 0.07, dy - 0.07, dy + 0.07, 0, 0.6, WOOD_D, skip=("-z",))
    b2(mb, -15.2, -12.4, 2.7, 5.3, 0.6, 1.8, WOOD_L, skip=("+z",))
    b2(mb, -14.1, -13.5, 2.694, 2.7, 0.8, 1.45, WOOD_DD, skip=("+y",))
    for sy, ny in ((-1, -0.6), (1, 0.6)):
        mb.face([(-15.45, 4.0 + sy * 1.55, 1.68), (-12.15, 4.0 + sy * 1.55, 1.68), (-12.15, 4.0, 2.55), (-15.45, 4.0, 2.55)], TILE, hint=(0, ny, 0.8))
    for sx in (-15.2, -12.4):
        mb.face([(sx, 2.7, 1.8), (sx, 5.3, 1.8), (sx, 4.0, 2.5)], WOOD_G, away=(-13.8, 4.0, 2.0))
    beam(mb, (-13.8, 1.3, 0.05), (-13.8, 2.65, 0.75), 0.5, WOOD, h=0.05)
    # a wheelbarrow by the barn's door
    b2(mb, 5.6, 6.8, 0.9, 1.7, 0.42, 0.74, STEEL_D, top=HAY_DD)
    beam(mb, (5.5, 1.0, 0.45), (7.4, 1.0, 0.72), 0.07, WOOD_D)
    beam(mb, (5.5, 1.6, 0.45), (7.4, 1.6, 0.72), 0.07, WOOD_D)
    cyl(mb, 5.2, 1.3, 0.0, 0.46, 0.16, 0.16, 6, TYRE, bottom=False)
    b2(mb, 7.0, 7.08, 0.95, 1.05, 0.0, 0.52, WOOD_D, skip=("-z",))
    b2(mb, 7.0, 7.08, 1.55, 1.65, 0.0, 0.52, WOOD_D, skip=("-z",))


# =================== silo island ===================
def infield_silo(mb):
    # The right loop's infield (tip to -X, origin the lobe's middle): the silos, the wind pump and a tractor stand in code; a
    # corn field in the tip with a scarecrow, a pumpkin patch behind the silos, sacks, a cart.
    j = J(829)
    dk = Deck(0.0, step=0.003)
    mb.face([(p[0], p[1], 0.0) for p in F.ccw(teardrop(1))], GRASS_Y, hint=(0, 0, 1))
    for _ in range(18):
        a, r = j(0, 2 * math.pi), j(3, 13)
        dk.flat(blob(r * math.cos(a), r * math.sin(a), j(1.2, 2.8), 7, j, rot=j(0, 1)), 0.003, GRASS if j(0, 1) < 0.5 else GRASS_L)
    dk.flat(F.octagon(4.2, 1.0, 9.0, 10, 0.2), 0.006, MUDL)     # the silos' yard
    dk.flat(F.octagon(-5.8, -9.0, 3.4, 8), 0.006, MUD2)         # under the wind pump
    # corn rows: soil stripes along Y, tufts on them
    x = -19.4  # the crossing sign stands in the tip, in front of the first row
    rows = []
    while x < -10.0:
        half = min(12.0, (x + LOBE_X - ISLE_TIP) * 0.9 - 1.3)
        if half > 0.8:
            dk.flat([(x - 0.42, -half), (x + 0.42, -half), (x + 0.42, half), (x - 0.42, half)], 0.006, SOIL)
            rows.append((x, half))
        x += 1.75
    dk.flat(blob(11.5, 0.0, 3.8, 10, j, sx=0.8, sy=1.75), 0.006, SOIL)   # the pumpkin patch
    dk.flush(mb)
    for x, half in rows:
        y = -half + 0.35
        while y < half - 0.2:
            xx, yy = x + j(-0.1, 0.1), y + j(-0.08, 0.08)
            h = j(1.7, 2.3)
            cyl(mb, xx, yy, 0.0, h, 0.2, 0.06, 3, LEAF, bottom=False, rot=j(0, 3))
            beam(mb, (xx, yy, h * 0.55), (xx + j(-0.45, 0.45), yy + 0.42, h * 0.72), 0.2, LEAF_L, h=0.03)
            beam(mb, (xx, yy, h * 0.42), (xx + j(-0.45, 0.45), yy - 0.42, h * 0.58), 0.2, LEAF_D, h=0.03)
            b2(mb, xx - 0.05, xx + 0.05, yy - 0.05, yy + 0.05, h * 0.82, h * 0.82 + 0.26, HAY_L, skip=("-z",))
            y += 1.55
    for k in range(13):
        a, r = j(0, 2 * math.pi), j(0.2, 0.92)
        x, y = 11.5 + 2.6 * r * math.cos(a), 6.0 * r * math.sin(a)
        p = j(0.32, 0.55)
        revolve(mb, [(p * 0.7, 0.0), (p, p * 0.55), (p * 0.75, p * 1.05), (0.0, p * 1.15)], 7, [ORANGE, ORANGE, "#FF731A"], cx=x, cy=y)
        b2(mb, x - 0.05, x + 0.05, y - 0.05, y + 0.05, p * 1.13, p * 1.32, LEAF_D, skip=("-z",))
    # scarecrow on the field's edge
    sx, sy = -6.5, 1.8
    b2(mb, sx - 0.07, sx + 0.07, sy - 0.07, sy + 0.07, 0, 1.36, WOOD_D, skip=("-z", "+z"))
    pprism(mb, [(sx - 0.42, sy - 0.2), (sx + 0.42, sy - 0.2), (sx + 0.42, sy + 0.2), (sx - 0.42, sy + 0.2)], 1.35, 2.45, RED, bottom=False)
    pprism(mb, [(sx - 1.0, sy - 0.11), (sx - 0.43, sy - 0.15), (sx - 0.43, sy + 0.15), (sx - 1.0, sy + 0.11)], 2.05, 2.35, RED)
    pprism(mb, [(sx + 0.43, sy - 0.15), (sx + 1.0, sy - 0.11), (sx + 1.0, sy + 0.11), (sx + 0.43, sy + 0.15)], 2.05, 2.35, RED)
    cyl(mb, sx, sy, 2.45, 2.92, 0.2, 0.24, 7, HAY_L, top=HAY, bottom=False)
    cyl(mb, sx, sy, 2.93, 3.0, 0.54, 0.5, 8, WOOD_G, top=WOOD_L)
    cyl(mb, sx, sy, 3.0, 3.4, 0.27, 0.16, 8, WOOD_G, top=WOOD_L, bottom=False)
    for dx in (-1.18, 1.18):
        b2(mb, sx + dx - 0.12, sx + dx + 0.12, sy - 0.1, sy + 0.1, 2.08, 2.32, HAY)
    # sacks, a cart with hay
    for dx, dy, lv in ((10.3, -9.8, 0), (11.5, -9.3, 0), (10.9, -9.5, 1)):
        b2(mb, dx - 0.5, dx + 0.5, dy - 0.32, dy + 0.32, lv * 0.46, lv * 0.46 + 0.45, "#C8B88C", top="#E2CFA3", skip=("-z",))
    cx, cy = -3.0, 12.2
    b2(mb, cx - 1.5, cx + 1.5, cy - 0.8, cy + 0.8, 0.66, 0.82, WOOD_D, top=WOOD)
    for sgn in (-1, 1):
        b2(mb, cx - 1.5, cx + 1.5, cy + sgn * 0.84 - 0.03, cy + sgn * 0.84 + 0.03, 0.74, 1.18, WOOD_L, skip=("-z",))
        wheel_y = cy + sgn * 0.96
        F.cylY(mb, cx, 0.43, wheel_y - 0.05, wheel_y + 0.05, 0.43, 8, WOOD_DD, cap=WOOD_G)
    revolve(mb, [(0.75, 0.84), (0.55, 1.35), (0.0, 1.6)], 8, [HAY, HAY_L], cx=cx, cy=cy)
    beam(mb, (cx + 1.5, cy, 0.72), (cx + 3.1, cy, 0.34), 0.1, WOOD_D)


# =================== wind pump ===================
def mill(mb):
    # 3.96 x 3.96+ x 13.42: a farm wind pump: four splayed legs and bracing up to a platform and a head with a tail vane (to -Y);
    # the wheel (DerbyFarmEightMillRotor) turns in front of the head, on +Y, 13.06 m up.
    w0, w1 = 1.8, 0.42
    H1 = 12.0

    def leg(sx, sy, z):
        w = w0 + (w1 - w0) * z / H1
        return (sx * w, sy * w, z)
    corners = ((1, 1), (-1, 1), (-1, -1), (1, -1))
    for sx, sy in corners:
        b2(mb, sx * w0 - 0.2, sx * w0 + 0.2, sy * w0 - 0.2, sy * w0 + 0.2, 0, 0.26, STONE_D, top=STONE, skip=("-z",))
        beam(mb, leg(sx, sy, 0.3), leg(sx, sy, H1 - 0.02), 0.13, WOOD_D)
    for zc in (2.6, 5.2, 7.6, 9.8):
        for k in range(4):
            a, b = corners[k], corners[(k + 1) % 4]
            zz = zc + (0.02 if k % 2 else 0.0)  # sides at two heights: they cross each other at the legs
            beam(mb, leg(a[0], a[1], zz), leg(b[0], b[1], zz), 0.07, WOOD_G)
    for zc0, zc1 in ((0.3, 2.6), (2.6, 5.2), (5.2, 7.6)):
        for k in range(4):
            a, b = corners[k], corners[(k + 1) % 4]
            beam(mb, leg(a[0], a[1], zc0), leg(b[0], b[1], zc1), 0.05, WOOD)
    b2(mb, -0.72, 0.72, -0.72, 0.72, 12.0, 12.14, WOOD_D, top=WOOD_L)
    cyl(mb, 0, 0, 12.14, 12.7, 0.22, 0.18, 8, STEEL_D, bottom=False)        # the pump rod
    b2(mb, -0.3, 0.3, -0.55, 0.45, 12.7, 13.42, STEEL, top=STEEL_L)         # the head
    F.cylY(mb, 0, 13.06, 0.45, 0.7, 0.1, 8, STEEL_DD, cap=STEEL_DD)         # the hub's shaft forward
    beam(mb, (0, -0.55, 13.08), (0, -1.75, 13.08), 0.09, STEEL_D)           # the tail boom and its vane
    b2(mb, -0.03, 0.03, -2.0, -1.75, 12.76, 13.4, RED)
    # the tail would make the part longer in -Y than the legs reach: dims are the true size (Y -2.0 .. +2.0)
    b2(mb, -0.03, 0.03, 1.8, 2.0, 0.0, 0.08, STONE_D, skip=("-z",))


def mill_rotor(mb):
    # 6 x 0.42 x 6: the wheel: a ring of angled blades on two hoops, a red tip here and there. Round its middle, in the X-Z plane.
    R0, R1 = 0.95, 3.0
    n = 12
    for k in range(n):
        a = 2 * math.pi * k / n
        c, s = math.cos(a), math.sin(a)
        w0, w1 = 0.13, 0.42
        tx, tz = -s, c  # across the blade
        tw = 0.16
        col = RED if k % 3 == 0 else STEEL_L
        p = [(R0 * c - tx * w0, -tw, R0 * s - tz * w0), (R0 * c + tx * w0, tw, R0 * s + tz * w0),
             (R1 * c + tx * w1, tw, R1 * s + tz * w1), (R1 * c - tx * w1, -tw, R1 * s - tz * w1)]
        mb.face(p, col, hint=(0, 1, 0))
        mb.face(list(reversed(p)), STEEL_D, hint=(0, -1, 0))
        beam(mb, (c * 0.2, 0.0, s * 0.2), (c * R0, 0.0, s * R0), 0.05, STEEL_DD)
    for rr, yy in ((1.65, 0.18), (2.8, 0.18)):
        m = 24
        for k in range(m):
            a0, a1 = 2 * math.pi * k / m, 2 * math.pi * (k + 1) / m
            yk = yy + (0.012 if k % 2 else 0.0)  # neighbours overlap at the joints: not in one plane
            beam(mb, (rr * math.cos(a0), yk, rr * math.sin(a0)), (rr * math.cos(a1), yk, rr * math.sin(a1)), 0.05, STEEL_DD)
    F.cylY(mb, 0, 0, -0.21, 0.21, 0.2, 8, STEEL_DD, cap=STEEL_D)


# =================== animals and signs ===================
def cow(mb):
    # 0.68 x 2.5 x 1.55: a dairy cow, head to +Y, white with black patches.
    b2(mb, -0.34, 0.34, -0.9, 0.7, 0.62, 1.32, CREAM, top=CREAM)
    b2(mb, -0.343, -0.34, -0.55, 0.05, 0.8, 1.26, BLACK, skip=("+x",))
    b2(mb, 0.34, 0.343, 0.0, 0.5, 0.72, 1.2, BLACK, skip=("-x",))
    b2(mb, 0.34, 0.343, -0.8, -0.35, 0.92, 1.28, BLACK, skip=("-x",))
    b2(mb, -0.2, 0.2, -0.5, -0.1, 1.32, 1.323, BLACK, skip=("-z",))
    for sx, sy in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        x, y = sx * 0.22, (0.52 if sy > 0 else -0.72)
        b2(mb, x - 0.09, x + 0.09, y - 0.1, y + 0.1, 0.12, 0.62, CREAM, skip=("+z", "-z"))
        b2(mb, x - 0.1, x + 0.1, y - 0.11, y + 0.11, 0, 0.12, BLACK, skip=("-z",))
    b2(mb, -0.12, 0.12, -0.5, -0.2, 0.44, 0.615, PINK, skip=("+z",))     # the udder
    b2(mb, -0.17, 0.17, 0.7, 0.98, 1.0, 1.32, CREAM, skip=("-y", "+y"))   # neck
    b2(mb, -0.22, 0.22, 0.98, 1.34, 1.08, 1.55, CREAM, top=CREAM)
    b2(mb, -0.2, 0.2, 1.34, 1.55, 1.1, 1.3, PINK, skip=("-y",))
    b2(mb, -0.34, -0.22, 1.08, 1.18, 1.38, 1.48, BLACK, skip=("+x",))
    b2(mb, 0.22, 0.34, 1.08, 1.18, 1.38, 1.48, BLACK, skip=("-x",))
    beam(mb, (0, -0.9, 1.25), (0.04, -0.95, 0.72), 0.05, BLACK)


def crow(mb):
    # 1.4 x 0.6 x 0.22: a crow in flight, heading +Y.
    pprism(mb, [(-0.07, -0.3), (0.07, -0.3), (0.09, 0.14), (0, 0.25), (-0.09, 0.14)], 0.05, 0.17, CROW)
    pprism(mb, [(0.08, -0.08), (0.7, -0.2), (0.7, -0.08), (0.08, 0.13)], 0.1, 0.13, CROW)
    pprism(mb, [(-0.7, -0.2), (-0.08, -0.08), (-0.08, 0.13), (-0.7, -0.08)], 0.1, 0.13, CROW)
    pprism(mb, [(-0.04, 0.2), (0.04, 0.2), (0, 0.3)], 0.0, 0.22, CROW)


def sign(mb):
    # 2.2 x 0.34 x 3.7: a crossing sign: a post, a red-and-white crossbuck, a yellow warning plate. Same both sides.
    b2(mb, -0.3, 0.3, -0.17, 0.17, 0, 0.14, STONE_D, top=STONE, skip=("-z",))
    b2(mb, -0.09, 0.09, -0.09, 0.09, 0.14, 3.7, WOOD_D, top=WOOD_L, skip=("-z",))

    def stripes(xa, za, xb, zb, y):
        n = 5
        for k in range(n):
            t0, t1 = k / n, (k + 1) / n
            beam(mb, (xa + (xb - xa) * t0, y, za + (zb - za) * t0), (xa + (xb - xa) * t1, y, za + (zb - za) * t1), 0.05, RED if k % 2 == 0 else LIME, h=0.3)
    stripes(-1.05, 2.1, 1.05, 3.3, 0.125)
    stripes(-1.05, 3.3, 1.05, 2.1, -0.125)
    b2(mb, -0.75, 0.75, -0.13, -0.095, 1.12, 1.72, YELLOW, top=YELLOW)
    b2(mb, -0.75, 0.75, 0.095, 0.13, 1.12, 1.72, YELLOW, top=YELLOW)
    for yy, ny in ((-0.133, -1), (0.133, 1)):
        for dx in (-0.42, 0.42):
            mb.face([(dx - 0.2, yy, 1.24), (dx + 0.2, yy, 1.24), (dx, yy, 1.6)], RED, hint=(0, ny, 0))


# =================== the land round it ===================
def land(mb):
    # 900 x 900 x 46: a patchwork of fields, hedges and lanes, hills on the rim, a few far farmsteads. Flat at z 0 well past the
    # arena; props stand on it. No bottom, no collider (nobody gets there).
    j = J(833)
    C = 30.0
    N = int(900 / C)
    FIELDS = [GRASS, "#6FA84A", "#8FC35A", HAY, HAY_D, "#579940", "#C8D88A", GRASS_D, "#B8A56A"]
    colour = {}

    def h(x, y):
        r = max(abs(x), abs(y)) * 0.55 + math.hypot(x, y) * 0.55
        t = (r - 290.0) / 170.0
        if t <= 0:
            return 0.0
        t = min(1.0, t)
        wob = 0.6 + 0.4 * math.sin(x * 0.019 + 1.3) * math.cos(y * 0.023 - 0.4)
        return 46.0 * t * t * (3 - 2 * t) * wob

    top = 0.0
    for ix in range(N):
        for iy in range(N):
            x0, y0 = -450 + ix * C, -450 + iy * C
            x1, y1 = x0 + C, y0 + C
            key = (ix // 2, iy // 3) if (ix // 6 + iy // 6) % 2 else (ix // 3, iy // 2)
            if key not in colour:
                colour[key] = FIELDS[int(j(0, len(FIELDS) - 0.01))]
            p = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
            zz = [h(*q) for q in p]
            top = max(top, max(zz))
            if max(zz) > 0.0:
                col = "#4A7838" if zz[0] < 18 else "#3F7A3A"
                # a hill's quad, split along the diagonal so it never bends out of its plane
                mb.face([(p[0][0], p[0][1], zz[0]), (p[1][0], p[1][1], zz[1]), (p[2][0], p[2][1], zz[2])], col, hint=(0, 0, 1))
                mb.face([(p[0][0], p[0][1], zz[0]), (p[2][0], p[2][1], zz[2]), (p[3][0], p[3][1], zz[3])], col, hint=(0, 0, 1))
            else:
                mb.face([(q[0], q[1], 0.0) for q in p], colour[key], hint=(0, 0, 1))
    print("LAND_TOP", round(top, 2), flush=True)
    dk = Deck(0.0, step=0.03)
    dk.band([(-285, -120), (-140, -96), (0, -104), (150, -90), (285, -130)], 5.0, 0.03, MUDL)
    dk.band([(-285, 110), (-120, 96), (40, 112), (285, 88)], 5.0, 0.03, MUDL)
    dk.band([(-170, -280), (-150, -104), (-136, 100), (-160, 280)], 5.0, 0.06, MUDL)
    dk.band([(180, -280), (160, -96), (172, 92), (150, 280)], 5.0, 0.06, MUDL)
    dk.flat(blob(-226, 186, 24, 12, j, sx=1.5), 0.03, WATER)
    dk.flat(blob(232, -202, 18, 12, j, sx=1.3), 0.03, WATER)
    dk.flush(mb)
    # hedge rows, far farmsteads
    for x0, y0, x1, y1 in ((-280, 60, -180, 60), (-280, -60, -180, -60), (180, 60, 280, 60), (180, -60, 280, -60), (-90, 150, 90, 150), (-90, -150, 90, -150),
                            (-60, 200, -60, 280), (60, -200, 60, -280), (-240, -220, -240, -120), (250, 130, 250, 230)):
        if x0 == x1:
            b2(mb, x0 - 1.0, x0 + 1.0, y0, y1, 0, 2.2, LEAF_D, top=LEAF, skip=("-z",))
        else:
            b2(mb, x0, x1, y0 - 1.0, y0 + 1.0, 0, 2.2, LEAF_D, top=LEAF, skip=("-z",))
    for x, y, w, dp, wall, roof in ((-250, 215, 18, 12, BARN, ROOF), (-225, 248, 10, 8, PLASTER, TILE), (262, 180, 14, 10, PLASTER, TILE), (240, 214, 20, 12, BARN, ROOF),
                                    (205, -250, 12, 9, PLASTER, TILE), (-205, -250, 20, 12, BARN, ROOF), (-182, -225, 8, 8, PLASTER, TILE)):
        H = 6.0
        b2(mb, x - w / 2, x + w / 2, y - dp / 2, y + dp / 2, 0, H, wall, skip=("-z", "+z"))
        for sy in (-1, 1):
            mb.face([(x - w / 2 - 0.5, y + sy * (dp / 2 + 0.5), H - 0.3), (x + w / 2 + 0.5, y + sy * (dp / 2 + 0.5), H - 0.3), (x + w / 2 + 0.5, y, H + 3.6), (x - w / 2 - 0.5, y, H + 3.6)], roof, hint=(0, sy * 0.7, 0.7))
        for sx in (-1, 1):
            mb.face([(x + sx * w / 2, y - dp / 2, H), (x + sx * w / 2, y + dp / 2, H), (x + sx * w / 2, y, H + 3.3)], wall, hint=(sx, 0, 0))


PARTS = [
    ("DerbyFarmEightFloor", floor, (160.0, 88.0, 1.0), 9000),
    ("DerbyFarmEightCrossing", crossing, (24.89, 24.89, 0.035), 2500),
    ("DerbyFarmEightInfieldBarn", infield_barn, (41.694, 34.486, 2.55), 5000),
    ("DerbyFarmEightInfieldSilo", infield_silo, (41.694, 34.486, 3.4), 9000),
    ("DerbyFarmEightMill", mill, (4.0, 4.0, 13.42), 2500),
    ("DerbyFarmEightMillRotor", mill_rotor, (6.0, 0.42, 6.0), 2500),
    ("DerbyFarmEightCow", cow, (0.686, 2.525, 1.55), 400),
    ("DerbyFarmEightCrow", crow, (1.4, 0.6, 0.22), 100),
    ("DerbyFarmEightSign", sign, (2.249, 0.34, 3.7), 400),
    ("DerbyFarmEightLand", land, (900.0, 900.0, 45.75), 9000),
]
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "DerbyFarmEight.blend")
OUT_REPORT = os.path.join(HERE, "DerbyFarmEight_report.json")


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
        print("PART", key, "raw", [round(v, 3) for v in raw], "c", [round(v, 3) for v in rc], "dims", dims, "tris", tris, flag, flush=True)
    print("PARTS_FLAGGED", bad, flush=True)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)


if __name__ == "__main__":
    main()
