# -*- coding: utf-8 -*-
# build_king_spleef_arenas.py - KRAL ARABASI: Col Kalesi ve Buz Kalesi; COKEN ZEMIN: Lav Golu ve Buzul (parcalar FBX)
# Calistir: blender -b --factory-startup --python ArtSource/Party/_build/build_king_spleef_arenas.py
# Cikti:
#   Assets/_Game/Art/Resources/Party/<Anahtar>.fbx
#   ArtSource/Party/KingSpleefArenas.blend
#   ArtSource/Party/_build/king_spleef_report.json
# Yardimcilar ve palet build_bomb_factory.py'den: renkler sehir paletinin en yakin hucresine oturur, palet degismez.
# Olculer (X, Y, Z) = Unity'de kutunun (x, z, y) boyutu; parca kutusuna birebir oturtulur.
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_bomb_factory as F  # noqa: E402

_lift = [0]


def up(z):
    """A flat patch's top, a hair above the last one's: overlapping patches never share a plane."""
    _lift[0] += 1
    return z + 0.0004 * (_lift[0] % 40)


def _clip(subject, clipp):
    out = subject
    m = len(clipp)
    for i in range(m):
        a, b = clipp[i], clipp[(i + 1) % m]
        ex, ey = b[0] - a[0], b[1] - a[1]
        inp, out = out, []
        if not inp:
            break
        for k in range(len(inp)):
            p, q = inp[k], inp[(k + 1) % len(inp)]
            sp = ex * (p[1] - a[1]) - ey * (p[0] - a[0])
            sq = ex * (q[1] - a[1]) - ey * (q[0] - a[0])
            if sp >= 0:
                out.append(p)
            if (sp >= 0) != (sq >= 0):
                t = sp / (sp - sq)
                out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
    return out


def _overlap(pa, pb):
    """Area shared by two convex polygons (2D)."""
    poly = _clip(F.ccw(pa), F.ccw(pb))
    n = len(poly)
    if n < 3:
        return 0.0
    return 0.5 * abs(sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n)))


class Layers:
    """Heights of flat, same-facing patches (decals, slabs, caps) of one plane family.
    Two patches that overlap in plan are kept at least `gap` apart, so overlapping faces are never coplanar (z-fighting);
    patches that do not overlap may share a height. 3 mm stays above the 2 mm coplanar tolerance after F.fit."""
    GAP = 0.003

    def __init__(self, gap=None):
        self.gap = gap or self.GAP
        self.items = []

    def add(self, poly, z):
        xs, ys = [p[0] for p in poly], [p[1] for p in poly]
        self.items.append((poly, (min(xs), max(xs), min(ys), max(ys)), z))
        return z

    def pick(self, poly, cands):
        """The first candidate height that clears every overlapping patch already placed."""
        xs, ys = [p[0] for p in poly], [p[1] for p in poly]
        bb = (min(xs), max(xs), min(ys), max(ys))
        near = [z for (q, qb, z) in self.items
                if qb[0] < bb[1] and bb[0] < qb[1] and qb[2] < bb[3] and bb[2] < qb[3] and _overlap(poly, q) > 1e-6]
        for z in cands:
            if all(abs(z - zo) >= self.gap - 1e-9 for zo in near):
                return self.add(poly, z)
        raise RuntimeError("Layers: no free height for patch at %s" % (bb,))


def steps(z0, n, d=Layers.GAP):
    return [z0 + d * i for i in range(n)]


def rect(x0, x1, y0, y1):
    return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]


def spike(mb, cx, cy, z0, z1, r, n, col):
    """A hanging icicle: cyl(r0=0) without its top cap, which lies hidden against the ledge it hangs from."""
    rb = [(cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    zm = (z0 + z1) / 2
    for i in range(n):
        k = (i + 1) % n
        mb.face([(cx, cy, z0), (rb[k][0], rb[k][1], z1), (rb[i][0], rb[i][1], z1)], col, away=(cx, cy, zm))


A = F.A
b2, cyl, pprism, revolve, beam, octagon = F.b2, F.cyl, F.pprism, F.revolve, F.beam, F.octagon
shade = F.shade

# Colours picked from palette cells whose surface suits them (Art/Surfaces/surfaces.json).
K = dict(F.K)
K.update({
    "sand": "#E6D3A8",                                   # Sand
    "adobe": "#D9C79E", "adobe_l": "#EBDDBE", "adobe_d": "#B5A784", "adobe_dd": "#8D8770",  # Plaster
    "sstone": "#D8D1BE", "sstone_d": "#B5AD98", "sstone_dd": "#A89F8C",                     # Stone
    "beam": "#6B4A2E", "beam_l": "#997040", "plank": "#B07A45",                            # WoodPlanks
    "tile_b": "#3380BF", "tile_t": "#4AA58E", "tile_w": "#F0E6D0",                         # Plaster (painted tiles)
    "water": "#79C3E8", "water_d": "#3380BF",
    "grass": "#6FA84A", "grass_d": "#4A7838", "frond": "#3F7A3A", "frond_l": "#579940",      # Grass
    "trunk": "#7A5A30", "trunk_d": "#6A4A28",                                              # Hedge (bark)
    "cloth_r": "#C8403A", "cloth_b": "#2A5FA8", "cloth_w": "#F2F2ED", "cloth_y": "#FAD940", "cloth_g": "#3E8A48",  # Plastic
    "fruit_o": "#FF731A", "fruit_r": "#D62828", "fruit_y": "#FAD940", "fruit_g": "#3E8A48",
    "clay": "#C46A45", "clay_d": "#9C4F32",
    "dark": "#2A2826",
    "gold": "#D9B226",
    # ice and snow
    "snow": "#F4ECD8", "snow_l": "#F0ECE0", "snow_d": "#CFC8B6",                            # Plaster
    "ice": "#BFEAFA", "ice_m": "#5CC7F2", "ice_d": "#4CA8E6",                                # Ice
    "pine": "#2E5C29", "pine_l": "#3A7A3A", "pine_d": "#2F4A2B",                            # Hedge
    "roof_b": "#3D5485", "roof_bd": "#2F4468",
    "carrot": "#FF731A", "coal": "#26262E",
    # lava and basalt
    "basalt": "#45454A", "basalt_l": "#585C54", "basalt_d": "#2C2E33", "ash": "#7C7F76",
    "ember": "#C66A3D", "ember_d": "#9C4F32", "lava": "#FF591A", "lava_y": "#FFA81F",
    "iron": "#3A3C41", "chain": "#5A5F66",
})


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def merlons(mb, x0, x1, y0, y1, z, h, w, gap, col, top=None):
    """Crenellations along the long side of a wall top (along Y)."""
    n = max(1, int((y1 - y0) / (w + gap)))
    step = (y1 - y0) / n
    for i in range(n):
        ya = y0 + i * step + gap / 2
        b2(mb, x0, x1, ya, ya + step - gap, z, z + h, col, top=top)


def disc(mb, cx, cy, r, z0, z1, col, n=16, top=None):
    cyl(mb, cx, cy, z0, z1, r, r, n, col, top=top)


# ====================================================================== COL KALESI
def desert_floor(mb):
    # 124 x 174 x 1: kum avlu; kaleden kaleye tas dosemeli yol, ortada vaha havuzu ve cimen halkasi, carsi tas zemini
    b2(mb, -62, 62, -87, 87, 0, 0.96, K["adobe_d"], top=K["sand"])
    j = J(11)
    L = Layers()  # every flat top above the sand: overlapping tops stay >= 3 mm apart
    # the road: big flagstones, castle to castle, with a ring round the oasis. Its top sits 4 mm under the bazaar paving
    # where the two meet, and it stops short of the oasis ring on both sides (the y=-16 slab used to poke through the ring).
    for y in [-80 + 4 * k for k in range(41)]:
        if abs(y) < 16 or abs(abs(y) - 32) < 6:
            continue
        for x in (-4, 0):
            sh = j(0.9, 1.05)
            if y == -16:
                continue
            b2(mb, x + 0.1, x + 3.9, y + 0.1, y + 3.9, 0.96, L.add(rect(x + 0.1, x + 3.9, y + 0.1, y + 3.9), 0.986),
               shade(K["sstone"], sh), skip=("-z",))
    for k in range(36):
        a0, a1 = 2 * math.pi * k / 36, 2 * math.pi * (k + 1) / 36
        for r0, r1 in ((12.5, 15.5),):
            pts = [(r0 * math.cos(a0), r0 * math.sin(a0)), (r1 * math.cos(a0), r1 * math.sin(a0)),
                   (r1 * math.cos(a1), r1 * math.sin(a1)), (r0 * math.cos(a1), r0 * math.sin(a1))]
            pprism(mb, pts, 0.96, L.add(pts, 0.99), K["sstone_d"] if k % 2 else K["sstone"], bottom=False)
    # the oasis: grass ring, a stone rim, water (3.5 mm over the rim, its deep middle 3.5 mm over that)
    up(0)  # up() calls kept: the shared lift counter advances as before, so the parts built after this one do not move
    pprism(mb, octagon(0, 0, 12.5, 32), 0.96, L.add(octagon(0, 0, 12.5, 32), 0.985), K["grass"], bottom=False)
    L.add(octagon(0, 0, 9.0, 32), 1.0)
    L.add(octagon(0, 0, 8.2, 32), 1.0035)
    L.add(octagon(0, 0, 5.0, 24), 1.007)
    for k in range(10):
        a = j(0, 2 * math.pi)
        r = j(9.5, 12)
        pts = octagon(r * math.cos(a), r * math.sin(a), j(0.8, 1.6), 7)
        up(0)
        # darker grass tufts: above the grass, under the stone rim and the water
        pprism(mb, pts, 0.985, L.pick(pts, steps(0.988, 4)), K["grass_d"], bottom=False)
    pprism(mb, octagon(0, 0, 9.0, 32), 0.985, 1.0, K["sstone_d"], bottom=False)
    pprism(mb, octagon(0, 0, 8.2, 32), 1.0, 1.0035, K["water"], bottom=False)
    pprism(mb, octagon(0, 0, 5.0, 24), 1.0035, 1.007, K["water_d"], bottom=False)
    # the bazaar squares: stone floors under the stall rows
    for s in (-1, 1):
        b2(mb, -58, 58, s * 32 - 5, s * 32 + 5, 0.96, L.add(rect(-58, 58, s * 32 - 5, s * 32 + 5), 0.98), K["sstone_d"], skip=("-z",))
        for x in [-56 + 4 * k for k in range(29)]:
            b2(mb, x + 0.2, x + 3.8, s * 32 - 4.6, s * 32 + 4.6, 0.98, L.add(rect(x + 0.2, x + 3.8, s * 32 - 4.6, s * 32 + 4.6), 0.99),
               shade(K["sstone"], j(0.92, 1.04)), skip=("-z",))
    # wind ripples in the sand (lighter lines) and scattered pebbles
    for _ in range(60):
        x, y = j(-58, 58), j(-82, 82)
        if abs(x) < 6 or (x * x + y * y) < 17 ** 2 or abs(abs(y) - 32) < 6:
            continue
        Ln = j(2, 6)
        a = j(-0.3, 0.3)
        c, s = math.cos(a), math.sin(a)
        pts = [(x - c * Ln, y - s * Ln), (x + c * Ln, y + s * Ln), (x + c * Ln - s * 0.25, y + s * Ln + c * 0.25), (x - c * Ln - s * 0.25, y - s * Ln + c * 0.25)]
        up(0)
        # low sand ripples: under the bazaar slab, the road and the grass wherever they reach them
        pprism(mb, pts, 0.96, L.pick(pts, steps(0.965, 5)), K["adobe_l"], bottom=False)


def desert_wall(mb):
    # 1.5 x 10 x 6: kerpic sur; koyu taban bandi, ahsap kiris uclari, ust kenarda mazgallar
    b2(mb, -0.75, 0.75, -5, 5, 0, 0.8, K["adobe_dd"], top=K["adobe_d"])
    b2(mb, -0.65, 0.65, -5, 5, 0.8, 5.0, K["adobe"], top=K["adobe_l"])
    # dark band round the top: end faces only where it stands proud of the wall (the rest doubled the wall's end face)
    b2(mb, -0.72, 0.72, -5, 5, 4.6, 4.99, K["adobe_d"], skip=("+z", "-z", "+y", "-y"))
    for yy in (-5, 5):
        for xa, xb in ((-0.72, -0.65), (0.65, 0.72)):
            mb.face([(xa, yy, 4.6), (xb, yy, 4.6), (xb, yy, 4.99), (xa, yy, 4.99)], K["adobe_d"], hint=(0, yy, 0))
    merlons(mb, -0.6, 0.6, -5, 5, 5.0, 1.0, 1.0, 0.7, K["adobe"], top=K["adobe_l"])
    for y in (-3.5, -1.0, 1.5, 4.0):
        for x in (-0.95, 0.65):  # beam ends: no face buried in the wall
            b2(mb, x, x + 0.3, y - 0.12, y + 0.12, 3.7, 3.95, K["beam"], skip=("+x",) if x < 0 else ("-x",))
    j = J(3)
    sides = {-1: Layers(0.004), 1: Layers(0.004)}  # (y, z) plan of each wall face; 4 mm x 0.79 (F.fit) > 3 mm
    for _ in range(6):  # weathering patches: overlapping ones stand out from the wall by different depths
        y, z = j(-4.3, 4.3), j(1.2, 3.8)
        for x in (-0.66, 0.65):
            ya, yb, za, zb = y - j(0.3, 0.8), y + j(0.3, 0.8), z - j(0.2, 0.5), z + j(0.2, 0.5)
            t = sides[1 if x > 0 else -1].pick(rect(ya, yb, za, zb), steps(0.01, 6, 0.004))
            if x < 0:
                b2(mb, -0.65 - t, -0.65, ya, yb, za, zb, K["adobe_d"], skip=("+x",))
            else:
                b2(mb, 0.65, 0.65 + t, ya, yb, za, zb, K["adobe_d"], skip=("-x",))


def desert_tower(mb):
    # 6 x 6 x 12: daralan kasbah kulesi; pencereler, kiris uclari, cini bandi, mazgalli tepe
    for z0, z1, h in ((0, 4, 3.0), (4, 8, 2.8), (8, 11, 2.6)):  # tiers: no bottom (it stands in the plinth / on the tier below)
        b2(mb, -h, h, -h, h, z0, z1, K["adobe"], top=K["adobe_l"], skip=("-z",))
        b2(mb, -h - 0.05, h + 0.05, -h - 0.05, h + 0.05, z1 - 0.3, z1 - 0.01, K["adobe_d"], skip=("+z", "-z"))
    b2(mb, -3.12, 3.12, -3.12, 3.12, 0, 0.6, K["adobe_dd"])
    for i in range(8):  # tile band
        t = -2.6 + i * 0.75
        col = K["tile_b"] if i % 2 == 0 else K["tile_t"]
        for f, (x0, x1, y0, y1) in enumerate(((t, t + 0.6, -2.85, -2.8), (t, t + 0.6, 2.8, 2.85), (-2.85, -2.8, t, t + 0.6), (2.8, 2.85, t, t + 0.6))):
            if f == 3 and i == 7:
                y1 = 2.8  # the last +X tile stops where the +Y row's last tile crosses the corner (they shared a 5 cm square)
            b2(mb, x0, x1, y0, y1, 6.6, 7.2, col)
    for z in (2.0, 5.8, 9.2):  # windows: dark slits with wood lintels (0.345 wide each side: clear of the tile edges at 0.35)
        for (ax, ay) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            h = 3.0 if z < 4 else 2.8 if z < 8 else 2.6
            if ax:
                b2(mb, ax * h - 0.04 if ax > 0 else -h - 0.01, ax * h + 0.01 if ax > 0 else -h + 0.04, -0.345, 0.345, z, z + 1.0, K["dark"])
                b2(mb, ax * h - 0.05 if ax > 0 else -h - 0.1, ax * h + 0.1 if ax > 0 else -h + 0.05, -0.55, 0.55, z + 1.0, z + 1.15, K["beam"])
            else:
                b2(mb, -0.345, 0.345, ay * h - 0.04 if ay > 0 else -h - 0.01, ay * h + 0.01 if ay > 0 else -h + 0.04, z, z + 1.0, K["dark"])
                b2(mb, -0.55, 0.55, ay * h - 0.05 if ay > 0 else -h - 0.1, ay * h + 0.1 if ay > 0 else -h + 0.05, z + 1.0, z + 1.15, K["beam"])
    for i in range(4):  # merlons: three per side, pointed caps. The corner merlons of neighbouring sides overlap a little,
        for k in (-1.8, 0, 1.8):  # so the +-X sides' stand 4 mm taller: their tops never share a plane
            for (x, y) in ((k, -2.3), (k, 2.3), (-2.3, k), (2.3, k)):
                zt = 11.604 if abs(x) > 2 else 11.6
                b2(mb, x - 0.35, x + 0.35, y - 0.35, y + 0.35, 11, zt, K["adobe"], top=K["adobe_l"], skip=("-z",))
                cyl(mb, x, y, zt, 12.0, 0.4, 0.02, 4, K["adobe_l"], rot=math.pi / 4, bottom=False)
        break


def desert_gate(mb):
    # 14 x 2 x 2: kapinin kemer kirisi; cini bezemeli, ortada altin hilal-yildiz levhasi
    b2(mb, -7, 7, -1, 1, 0, 1.7, K["adobe"], skip=("+z",))
    b2(mb, -7.05, 7.05, -1.05, 1.05, 1.7, 2.0, K["adobe_d"], top=K["adobe_l"])
    for i in range(14):
        x = -6.5 + i
        col = K["tile_b"] if i % 2 == 0 else K["tile_w"]
        for y in (-1.02, 1.0):
            b2(mb, x + 0.05, x + 0.95, y, y + 0.02, 0.5, 1.4, col)
    for y in (-1.06, 1.04):
        b2(mb, -1.0, 1.0, y, y + 0.02, 0.2, 1.7, K["gold"])


def desert_stall(mb):
    # 3.5 x 8 x 4: carsi tezgahi; ahsap tezgah, meyve sandiklari, direkler, cizgili tente
    j = J(21)
    b2(mb, -1.6, 1.6, -3.9, 3.9, 0, 1.0, K["plank"], top=K["beam_l"])
    b2(mb, -1.7, 1.7, -4.0, 4.0, 1.0, 1.12, K["beam"])
    fruits = [K["fruit_o"], K["fruit_r"], K["fruit_y"], K["fruit_g"], K["clay"]]
    for i in range(6):
        y = -3.3 + i * 1.32
        b2(mb, -1.3, 1.3, y - 0.55, y + 0.55, 1.12, 1.45, K["beam_l"], top=K["beam"])
        col = fruits[i % len(fruits)]
        for k in range(5):  # each fruit of a crate 4 mm taller than the last: piled fruit never share a top
            x, yy = j(-1.0, 1.0), y + j(-0.35, 0.35)
            cyl(mb, x, yy, 1.45, 1.62 + 0.004 * k, 0.18, 0.12, 6, col, top=shade(col, 1.1), bottom=False)
    for (x, y) in ((-1.6, -3.9), (1.6, -3.9), (-1.6, 3.9), (1.6, 3.9)):  # posts: no bottom (under the counter's corner)
        b2(mb, x - 0.08, x + 0.08, y - 0.08, y + 0.08, 0, 3.4 if x < 0 else 3.0, K["beam"], skip=("-z",))
    # sloping striped awning, front (-X) low... back high
    n = 8
    for i in range(n):
        y0 = -4.2 + i * 8.4 / n
        y1 = y0 + 8.4 / n
        col = K["cloth_r"] if i % 2 == 0 else K["cloth_w"]
        mb.face([(-2.1, y0, 3.0), (-2.1, y1, 3.0), (2.0, y1, 3.6), (2.0, y0, 3.6)], col, hint=(0.15, 0, 1))
        mb.face([(-2.1, y0, 2.98), (2.0, y0, 3.58), (2.0, y1, 3.58), (-2.1, y1, 2.98)], col, hint=(-0.15, 0, -1))
        mb.face([(-2.1, y0, 3.0), (-2.1, y1, 3.0), (-2.1, y1, 2.6), (-2.1, y0, 2.6)], col, hint=(-1, 0, 0))
    # a rug hanging off the back and pots at the ends
    b2(mb, 1.62, 1.68, -2.0, 2.0, 1.2, 2.8, K["cloth_b"])
    b2(mb, 1.66, 1.70, -1.6, 1.6, 1.5, 2.5, K["cloth_y"])
    for y in (-4.4, 4.4):
        revolve(mb, [(0.0, 0.0), (0.3, 0.0), (0.45, 0.35), (0.3, 0.75), (0.18, 0.85), (0.22, 0.95), (0.0, 0.95)], 8,
                [K["clay"], K["clay"], K["clay_d"], K["clay"], K["clay_d"], K["clay_d"]], cx=0.9, cy=y)


def desert_palm(mb):
    # 6 x 6 x 9: palmiye; egik halkali govde, sarkan yapraklar, hurma salkimi
    j = J(7)
    segs = 9
    lean = 0.9
    pts = []
    for i in range(segs + 1):
        t = i / segs
        pts.append((lean * t * t, 0.0, 7.4 * t))
    for i in range(segs):
        (x0, y0, z0), (x1, y1, z1) = pts[i], pts[i + 1]
        r0 = 0.32 - 0.1 * i / segs
        r1 = 0.32 - 0.1 * (i + 1) / segs
        col = K["trunk"] if i % 2 == 0 else K["trunk_d"]
        ra = [(x0 + r0 * math.cos(2 * math.pi * k / 7), y0 + r0 * math.sin(2 * math.pi * k / 7)) for k in range(7)]
        rb = [(x1 + r1 * 1.12 * math.cos(2 * math.pi * k / 7), y1 + r1 * 1.12 * math.sin(2 * math.pi * k / 7)) for k in range(7)]
        for k in range(7):
            m = (k + 1) % 7
            mb.face([(ra[k][0], ra[k][1], z0), (ra[m][0], ra[m][1], z0), (rb[m][0], rb[m][1], z1), (rb[k][0], rb[k][1], z1)], col,
                    away=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    tx, ty, tz = pts[-1]
    cyl(mb, tx, ty, tz - 0.2, tz + 0.35, 0.35, 0.15, 7, K["trunk_d"])
    for k in range(9):
        a = 2 * math.pi * k / 9 + j(-0.15, 0.15)
        L = j(2.6, 3.0)
        droop = j(1.2, 1.9)
        c, s = math.cos(a), math.sin(a)
        mid = (tx + c * L * 0.5, ty + s * L * 0.5, tz + 0.6)
        tip = (tx + c * L, ty + s * L, tz + 0.3 - droop)
        w = 0.55
        px, py = -s * w, c * w
        col = K["frond"] if k % 2 == 0 else K["frond_l"]
        base = (tx, ty, tz + 0.3)
        for side in (1, -1):
            e = (mid[0] + px * side, mid[1] + py * side, mid[2] - 0.15)
            mb.face([base, mid, e], col, hint=(0, 0, 1))
            mb.face([base, e, mid], shade(col, 0.8), hint=(0, 0, -1))
            mb.face([mid, tip, e], col, hint=(0, 0, 1))
            mb.face([mid, e, tip], shade(col, 0.8), hint=(0, 0, -1))
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.5
        cyl(mb, tx + 0.3 * math.cos(a), ty + 0.3 * math.sin(a), tz - 0.6, tz - 0.05, 0.12, 0.2, 6, K["clay"])


def desert_house(mb):
    # 10 x 14 x 6: kerpic ev; yuvarlak koseli korkuluk, pencereler, kapi ve tente, dam ustunde kup ve serili hali
    b2(mb, -5, 5, -7, 7, 0, 0.6, K["adobe_dd"], top=K["adobe_d"])
    b2(mb, -4.9, 4.9, -6.9, 6.9, 0.6, 5.0, K["adobe"], top=K["adobe_l"], skip=("-z",))
    # roof parapet: the long sides run between the end walls instead of through them
    for (x0, x1, y0, y1, sk) in ((-4.9, 4.9, -6.9, -6.5, ("-z",)), (-4.9, 4.9, 6.5, 6.9, ("-z",)),
                                 (-4.9, -4.5, -6.5, 6.5, ("-z", "-y", "+y")), (4.5, 4.9, -6.5, 6.5, ("-z", "-y", "+y"))):
        b2(mb, x0, x1, y0, y1, 5.0, 5.7, K["adobe"], top=K["adobe_l"], skip=sk)
    for y in (-4.5, -1.5, 1.5, 4.5):
        for x in (-4.95, 4.92):
            b2(mb, x - 0.01, x + 0.04, y - 0.5, y + 0.5, 2.6, 3.6, K["dark"])
            b2(mb, x - 0.06, x + 0.09, y - 0.65, y + 0.65, 3.6, 3.75, K["beam"])
            b2(mb, x - 0.03, x + 0.06, y - 0.6, y + 0.6, 2.5, 2.6, K["tile_b"])
    for y in (-6.95, 6.9):
        b2(mb, -0.9, 0.9, y, y + 0.05, 0.6, 2.8, K["beam"])
        b2(mb, -1.5, 1.5, y - 0.9 if y < 0 else y, y if y < 0 else y + 0.9, 3.1, 3.2, K["cloth_g"])
    for (x, y) in ((-3.5, -5.5), (3.5, 5.5)):  # jars on the roof (they stood buried inside the walls at the ground before)
        for k, col in enumerate((K["clay"], K["clay_d"])):
            revolve(mb, [(0.35, 5.0), (0.5, 5.4), (0.3, 5.85), (0.2, 5.95), (0.0, 5.95)], 8,
                    [col] * 4, cx=x - math.copysign(k * 0.8, x), cy=y)
    b2(mb, -3.0, 2.5, -2.0, 3.0, 5.0, 5.05, K["cloth_r"], skip=("-z",))
    b2(mb, -2.6, 2.1, -1.6, 2.6, 5.05, 5.07, K["cloth_y"], skip=("-z",))
    for x in (-3.4, 3.4):  # a washing line
        b2(mb, x - 0.05, x + 0.05, -4.5, -4.4, 5.0, 6.2, K["beam"])
    b2(mb, -3.4, 3.4, -4.47, -4.43, 6.1, 6.13, K["beam_l"])
    for i, col in enumerate((K["cloth_w"], K["cloth_b"], K["cloth_y"], K["cloth_r"])):
        x = -2.6 + i * 1.6
        b2(mb, x, x + 0.9, -4.47, -4.43, 5.4, 6.1, col)


def desert_well(mb):
    # 4 x 4 x 3: tas kuyu; ahsap catal ve makara, kova
    revolve(mb, [(1.4, 0.0), (1.9, 0.0), (1.9, 1.0), (1.4, 1.0)], 16, [K["sstone_d"], K["sstone"], K["sstone_dd"]])
    revolve(mb, [(1.35, 1.0), (2.0, 1.0), (2.0, 1.15), (1.35, 1.15)], 16, [K["sstone_dd"], K["sstone"], K["sstone_dd"]])
    disc(mb, 0, 0, 1.4, 0.2, 0.25, K["water_d"], 16)
    for x in (-1.6, 1.6):  # posts stand in the coping: no bottom
        b2(mb, x - 0.12, x + 0.12, -0.12, 0.12, 1.0, 2.8, K["beam"], skip=("-z",))
    b2(mb, -1.75, 1.75, -0.1, 0.1, 2.65, 2.85, K["beam_l"])
    cyl(mb, 0, 0, 2.0, 2.6, 0.04, 0.04, 4, K["iron"])
    cyl(mb, 0, 0, 1.6, 2.0, 0.28, 0.33, 8, K["beam"], top=K["dark"])
    b2(mb, -1.9, -1.1, 1.0, 1.6, 0.0, 0.5, K["beam_l"], skip=("-z",))


# ====================================================================== BUZ KALESI
def ice_floor(mb):
    # 124 x 174 x 1: karli avlu; donmus gol ortada, catlaklar, kar kumeleri, tas yol
    b2(mb, -62, 62, -87, 87, 0, 0.96, K["snow_d"], top=K["snow"])
    j = J(13)
    for y in [-80 + 4 * k for k in range(41)]:
        if abs(y) < 22:
            continue
        for x in (-4, 0):
            b2(mb, x + 0.15, x + 3.85, y + 0.15, y + 3.85, 0.96, 0.985, shade(K["sstone_d"], j(0.92, 1.05)), skip=("-z",))
    # the frozen lake: blue ice with lighter ice and cracks, a snowy rim
    lake = [(20 * math.cos(a) * (1 + 0.08 * math.sin(3 * a)), 22 * math.sin(a) * (1 + 0.06 * math.cos(2 * a)))
            for a in [2 * math.pi * k / 40 for k in range(40)]]
    pprism(mb, [(x * 1.08, y * 1.08) for x, y in lake], 0.96, 0.975, K["snow_l"], bottom=False)
    pprism(mb, lake, 0.975, 0.99, K["ice"], bottom=False)
    pprism(mb, [(x * 0.6, y * 0.6) for x, y in lake], 0.99, 0.995, K["ice_m"], bottom=False)
    for k in range(14):  # cracks
        a = j(0, 2 * math.pi)
        r0, r1 = j(2, 6), j(10, 18)
        x0, y0 = r0 * math.cos(a), r0 * math.sin(a)
        a2 = a + j(-0.2, 0.2)
        x1, y1 = r1 * math.cos(a2), r1 * math.sin(a2)
        nx, ny = -(y1 - y0), (x1 - x0)
        L = math.hypot(nx, ny) or 1
        nx, ny = nx / L * 0.08, ny / L * 0.08
        pprism(mb, [(x0 - nx, y0 - ny), (x1 - nx, y1 - ny), (x1 + nx, y1 + ny), (x0 + nx, y0 + ny)], 0.995, up(0.998), K["ice"], bottom=False)
    for _ in range(50):  # drifts: lighter snow patches
        x, y = j(-58, 58), j(-82, 82)
        if abs(x) < 6 or (x / 24) ** 2 + (y / 26) ** 2 < 1:
            continue
        pprism(mb, octagon(x, y, j(1.5, 4), 8, j(0, 1)), 0.96, up(0.968), K["snow_l"], bottom=False)


def ice_wall(mb):
    # 1.5 x 10 x 6: buz bloklarindan sur; kar ortulu tepe, mazgallar, sarkitlar
    j = J(17)
    rows = 5
    for r in range(rows):
        z0, z1 = r * 1.0, (r + 1) * 1.0
        off = 0.0 if r % 2 == 0 else 1.0
        y = -5.0
        k = 0
        while y < 5.0 - 1e-6:
            L = 2.0 if k > 0 or off == 0 else 1.0
            y1 = min(5.0, y + L)
            col = [K["ice"], K["ice_m"], K["ice"], K["ice_d"]][int(j(0, 3.99))]
            inset = j(0.0, 0.05)
            b2(mb, -0.7 + inset, 0.7 - inset, y + 0.03, y1 - 0.03, z0 + 0.03, z1 - 0.03, col, top=K["ice"])
            y = y1
            k += 1
    b2(mb, -0.75, 0.75, -5, 5, 5.0, 5.25, K["snow_d"], top=K["snow"], skip=("-z",))
    merlons(mb, -0.6, 0.6, -5, 5, 5.25, 0.75, 1.0, 0.8, K["ice"], top=K["snow"])
    for side in (-1, 1):
        caps = Layers()  # icicle tops that overlap sit 3 mm apart (up into the snow cap)
        for _ in range(9):
            y = j(-4.7, 4.7)
            L = j(0.5, 1.4)
            x = side * 0.76
            cap = [(x + 0.12 * math.cos(2 * math.pi * i / 4), y + 0.12 * math.sin(2 * math.pi * i / 4)) for i in range(4)]
            cyl(mb, x, y, 5.0 - L, caps.pick(cap, steps(5.0, 6)), 0.0, 0.12, 4, K["ice"])


def ice_tower(mb):
    # 6 x 6 x 12: yuvarlak buz kulesi; mazgal halkasi, mavi konik cati ve kar, bayrak diregi
    n = 16
    for r in range(8):
        z0, z1 = r * 1.0, (r + 1) * 1.0
        for k in range(n):
            a0 = 2 * math.pi * (k + 0.5 * (r % 2)) / n
            a1 = a0 + 2 * math.pi / n
            col = [K["ice"], K["ice_m"], K["ice"], K["ice_d"]][(k * 7 + r * 3) % 4]
            R0, R1 = 2.6, 3.0
            pts = [(R0 * math.cos(a0), R0 * math.sin(a0)), (R1 * math.cos(a0), R1 * math.sin(a0)),
                   (R1 * math.cos(a1), R1 * math.sin(a1)), (R0 * math.cos(a1), R0 * math.sin(a1))]
            pprism(mb, pts, z0 + 0.02, z1 - 0.02, col, top=K["ice"])
    disc(mb, 0, 0, 2.62, 0, 8.0, K["ice_d"], n)
    revolve(mb, [(3.0, 8.0), (3.2, 8.0), (3.2, 8.4), (3.0, 8.4)], n, [K["snow_d"], K["snow"], K["snow"]])
    for k in range(8):
        a = 2 * math.pi * k / 8
        b2(mb, 2.85 * math.cos(a) - 0.35, 2.85 * math.cos(a) + 0.35, 2.85 * math.sin(a) - 0.35, 2.85 * math.sin(a) + 0.35, 8.4, 9.0,
           K["ice"], top=K["snow"])
    revolve(mb, [(2.7, 9.0), (2.9, 9.0), (0.0, 11.6)], n, [K["roof_bd"], K["roof_b"]])
    revolve(mb, [(2.95, 8.95), (3.1, 8.95), (2.2, 9.7), (2.0, 9.6)], n, [K["snow_d"], K["snow"], K["snow"]])
    cyl(mb, 0, 0, 11.3, 12.0, 0.05, 0.05, 4, K["iron"])
    for k in range(4):  # arrow slits
        a = 2 * math.pi * k / 4 + math.pi / 4
        x, y = 3.01 * math.cos(a), 3.01 * math.sin(a)
        b2(mb, x - 0.12, x + 0.12, y - 0.12, y + 0.12, 4.5, 5.6, K["dark"])


def ice_gate(mb):
    # 14 x 2 x 2: buz kemer kirisi; kar ortulu, sarkitli, ortada mavi kristal
    j = J(23)
    b2(mb, -7, 7, -1, 1, 0.3, 1.75, K["ice_m"], skip=("+z",))
    b2(mb, -7.05, 7.05, -1.05, 1.05, 1.75, 2.0, K["snow_d"], top=K["snow"])
    for i in range(7):
        x = -6 + i * 2
        b2(mb, x - 0.95, x + 0.95, -1.02, 1.02, 0.35, 1.7, K["ice"] if i % 2 else K["ice_m"])
    for _ in range(18):
        x = j(-6.8, 6.8)
        L = j(0.4, 1.2)
        for y in (-0.95, 0.95):
            spike(mb, x, y, 0.3 - L, 0.3, 0.1, 4, K["ice"])
    cyl(mb, 0, -1.1, 0.5, 1.8, 0.4, 0.0, 6, K["ice_d"])


def ice_pine(mb):
    # 5 x 5 x 9: karli cam; kahverengi govde, dort kat iğne yaprak, katlarin ustunde kar
    cyl(mb, 0, 0, 0, 2.2, 0.32, 0.26, 7, K["trunk_d"], top=K["trunk"])
    tiers = [(1.4, 2.5, 4.4), (3.0, 2.0, 5.9), (4.5, 1.5, 7.3), (5.9, 1.0, 9.0)]
    for i, (z0, r, z1) in enumerate(tiers):
        col = K["pine"] if i % 2 == 0 else K["pine_l"]
        cyl(mb, 0, 0, z0, z1, r, 0.0, 9, col, rot=i * 0.35)
        cyl(mb, 0, 0, z0 + (z1 - z0) * 0.45, z0 + (z1 - z0) * 0.62, r * 0.6, r * 0.42, 9, K["snow"], top=K["snow"], rot=i * 0.35)
        cyl(mb, 0, 0, z0 - 0.02, z0 + 0.12, r * 1.02, r * 0.95, 9, K["snow_l"], rot=i * 0.35)
    cyl(mb, 0, 0, 8.6, 9.0, 0.25, 0.0, 6, K["snow"])


def ice_crystal(mb):
    # 5 x 5 x 10: buz kristali anit; kar tabanda kalin bir merkez kristal ve egik yan kristaller
    revolve(mb, [(2.5, 0.0), (2.5, 0.6), (1.6, 1.1), (0.0, 1.1)], 12, [K["snow_d"], K["snow"], K["snow"]])

    def crystal(cx, cy, z0, r, h, tilt, rot, cols):
        tip = (cx + tilt[0] * h, cy + tilt[1] * h, z0 + h)
        mid = (cx + tilt[0] * h * 0.75, cy + tilt[1] * h * 0.75, z0 + h * 0.75)
        ring0 = [(cx + r * math.cos(rot + 2 * math.pi * k / 6), cy + r * math.sin(rot + 2 * math.pi * k / 6), z0) for k in range(6)]
        ring1 = [(mid[0] + r * math.cos(rot + 2 * math.pi * k / 6), mid[1] + r * math.sin(rot + 2 * math.pi * k / 6), mid[2]) for k in range(6)]
        c = (cx + tilt[0] * h * 0.4, cy + tilt[1] * h * 0.4, z0 + h * 0.4)
        for k in range(6):
            m = (k + 1) % 6
            mb.face([ring0[k], ring0[m], ring1[m], ring1[k]], cols[k % len(cols)], away=c)
            mb.face([ring1[k], ring1[m], tip], cols[(k + 1) % len(cols)], away=c)
    crystal(0, 0, 1.0, 1.1, 9.0, (0, 0), 0.2, [K["ice"], K["ice_m"], K["ice"], K["ice_d"]])
    j = J(5)
    for k in range(6):
        a = 2 * math.pi * k / 6 + j(-0.2, 0.2)
        d = (math.cos(a) * 0.25, math.sin(a) * 0.25)
        crystal(1.2 * math.cos(a), 1.2 * math.sin(a), 0.9, j(0.4, 0.6), j(3.0, 5.5), d, a, [K["ice_m"], K["ice"], K["ice_d"]])


def ice_block(mb):
    # 2 x 10 x 3: buz kutlelerinden engel; ust kar, kenarda sarkit
    j = J(29)
    y = -5.0
    while y < 5.0 - 1e-6:
        L = min(5.0 - y, j(1.6, 2.6))
        h = j(2.5, 3.0)
        col = [K["ice"], K["ice_m"], K["ice_d"]][int(j(0, 2.99))]
        b2(mb, -1.0 + j(0, 0.1), 1.0 - j(0, 0.1), y + 0.04, y + L - 0.04, 0, h, col, top=K["ice"])
        b2(mb, -0.85, 0.85, y + 0.2, y + L - 0.2, h, h + 0.12, K["snow"], top=K["snow"])
        y += L


def igloo(mb):
    # 6 x 6 x 3.5: iglo; kar bloklari halka halka, giris tuneli
    rows = 6
    for r in range(rows):
        a0 = (math.pi / 2) * r / rows
        a1 = (math.pi / 2) * (r + 1) / rows
        R0, R1 = 3.0 * math.cos(a0), 3.0 * math.cos(a1)
        z0, z1 = 3.3 * math.sin(a0), 3.3 * math.sin(a1)
        n = 14
        for k in range(n):
            t0 = 2 * math.pi * (k + 0.5 * (r % 2)) / n
            t1 = t0 + 2 * math.pi / n
            col = K["snow"] if (k + r) % 3 else K["snow_l"]
            pts = [(R0 * math.cos(t0), R0 * math.sin(t0), z0), (R0 * math.cos(t1), R0 * math.sin(t1), z0),
                   (R1 * math.cos(t1), R1 * math.sin(t1), z1), (R1 * math.cos(t0), R1 * math.sin(t0), z1)]
            mb.face(pts, col, away=(0, 0, 0))
    b2(mb, -0.9, 0.9, -3.6, -2.2, 0, 1.6, K["snow_d"], top=K["snow"])
    b2(mb, -0.6, 0.6, -3.62, -3.55, 0, 1.25, K["dark"], skip=("-z",))


def snowman(mb):
    # 2 x 2 x 3: kardan adam; havuc burun, komur gozler, atki, sapka
    revolve(mb, [(0.0, 0.0), (0.9, 0.2), (1.0, 0.7), (0.8, 1.3), (0.0, 1.4)], 10, [K["snow"]] * 4)
    revolve(mb, [(0.0, 1.3), (0.6, 1.45), (0.65, 1.8), (0.5, 2.15), (0.0, 2.25)], 10, [K["snow"]] * 4)
    revolve(mb, [(0.0, 2.15), (0.4, 2.25), (0.42, 2.5), (0.3, 2.72), (0.0, 2.78)], 10, [K["snow_l"]] * 4)
    revolve(mb, [(0.5, 2.05), (0.66, 2.05), (0.66, 2.22), (0.5, 2.22)], 10, [K["cloth_r"]] * 3)
    cyl(mb, 0, 0, 2.7, 2.75, 0.45, 0.45, 10, K["coal"])
    cyl(mb, 0, 0, 2.75, 3.0, 0.3, 0.3, 10, K["coal"])
    beam(mb, (0, -0.38, 2.5), (0, -0.85, 2.48), 0.1, K["carrot"])
    for x in (-0.15, 0.15):
        b2(mb, x - 0.05, x + 0.05, -0.4, -0.33, 2.58, 2.66, K["coal"])


# ====================================================================== COKEN ZEMIN: LAV
def lava_cell(mb):
    # 8 x 8 x 1: bazalt levha; pahli kenar, koyu catlaklar, kul lekeleri
    j = J(41)
    b2(mb, -4, 4, -4, 4, 0, 0.75, K["basalt_d"], top=K["basalt"])
    mb.face([(-4, -4, 0.75), (4, -4, 0.75), (3.75, -3.75, 1.0), (-3.75, -3.75, 1.0)], K["basalt_l"], hint=(0, -1, 1))
    mb.face([(4, -4, 0.75), (4, 4, 0.75), (3.75, 3.75, 1.0), (3.75, -3.75, 1.0)], K["basalt_l"], hint=(1, 0, 1))
    mb.face([(4, 4, 0.75), (-4, 4, 0.75), (-3.75, 3.75, 1.0), (3.75, 3.75, 1.0)], K["basalt_l"], hint=(0, 1, 1))
    mb.face([(-4, 4, 0.75), (-4, -4, 0.75), (-3.75, -3.75, 1.0), (-3.75, 3.75, 1.0)], K["basalt_l"], hint=(-1, 0, 1))
    mb.face([(-3.75, -3.75, 1.0), (3.75, -3.75, 1.0), (3.75, 3.75, 1.0), (-3.75, 3.75, 1.0)], K["basalt"], hint=(0, 0, 1))
    L = Layers()
    for _ in range(7):  # ash spots: overlapping ones 3 mm apart
        x, y = j(-3, 3), j(-3, 3)
        pts = octagon(x, y, j(0.4, 1.1), 7, j(0, 1))
        up(0)  # up() calls kept: the shared lift counter advances as before
        pprism(mb, pts, 1.0, L.pick(pts, steps(1.006, 6)), K["basalt_l"], bottom=False)
    C = Layers()
    for _ in range(5):  # cracks: overlapping ones 3 mm apart
        x, y = j(-3.2, 3.2), j(-3.2, 3.2)
        a = j(0, math.pi)
        L = j(0.8, 2.0)
        L = min(L, 3.5 - max(abs(x), abs(y)))
        c, s = math.cos(a) * L, math.sin(a) * L
        nx, ny = -math.sin(a) * 0.05, math.cos(a) * 0.05
        pts = [(x - c - nx, y - s - ny), (x + c - nx, y + s - ny), (x + c + nx, y + s + ny), (x - c + nx, y - s + ny)]
        up(0)
        pprism(mb, pts, 1.0, C.pick(pts, steps(1.03, 6)), K["basalt_d"], bottom=False)
    for k in range(4):  # rim studs: iron rivets at the corners
        x, y = (3.35 if k % 2 else -3.35), (3.35 if k // 2 else -3.35)
        cyl(mb, x, y, 1.0, 1.06, 0.16, 0.14, 6, K["iron"])


def lava_volcano(mb):
    # 80 x 80 x 46: uzaktaki volkan; katmanli koni, ust kraterde lav, akan lav damarlari
    j = J(43)
    n = 24
    prof = [(40, 0), (34, 8), (26, 18), (18, 30), (11, 42), (9, 46), (7, 44.5), (0, 44.5)]
    for k in range(len(prof) - 1):
        (r0, z0), (r1, z1) = prof[k], prof[k + 1]
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            w0 = 1 + 0.07 * math.sin(i * 1.7 + k)
            w1 = 1 + 0.07 * math.sin((i + 1) * 1.7 + k)
            col = [K["basalt"], K["basalt_d"], K["basalt_l"], K["ash"]][(i + k * 3) % 4] if k < 5 else K["basalt_d"]
            if k == 6:
                col = K["lava"]
            pts = [(r0 * w0 * math.cos(t0), r0 * w0 * math.sin(t0), z0), (r0 * w1 * math.cos(t1), r0 * w1 * math.sin(t1), z0),
                   (r1 * w1 * math.cos(t1), r1 * w1 * math.sin(t1), z1), (r1 * w0 * math.cos(t0), r1 * w0 * math.sin(t0), z1)]
            mb.face(pts, col, away=(0, 0, -20) if k < 5 else (0, 0, 60))
    for i in range(5):  # lava streams down the flank
        t = 2 * math.pi * i / 5 + j(-0.2, 0.2)
        for (r0, z0), (r1, z1) in zip(prof[:4], prof[1:5]):
            w = 0.04
            pts = [((r0 + 0.3) * math.cos(t - w), (r0 + 0.3) * math.sin(t - w), z0), ((r0 + 0.3) * math.cos(t + w), (r0 + 0.3) * math.sin(t + w), z0),
                   ((r1 + 0.3) * math.cos(t + w * 0.7), (r1 + 0.3) * math.sin(t + w * 0.7), z1), ((r1 + 0.3) * math.cos(t - w * 0.7), (r1 + 0.3) * math.sin(t - w * 0.7), z1)]
            mb.face(pts, K["lava"] if z1 > 10 else K["lava_y"], away=(0, 0, -20))


def lava_spire(mb):
    # 8 x 8 x 40: zemini tutan bazalt sutun; kalin kenarli, altigen dilimler, ustte demir kelepce ve zincir halkasi
    j = J(47)
    z = 0.0
    k = 0
    while z < 36:
        h = j(3, 6)
        r = 3.6 - 1.2 * z / 40 + j(-0.2, 0.2)
        col = [K["basalt"], K["basalt_d"], K["basalt_l"]][k % 3]
        cyl(mb, j(-0.2, 0.2), j(-0.2, 0.2), z, min(36, z + h), r, r * 0.95, 6, col, top=K["basalt_l"], rot=k * 0.3)
        z += h
        k += 1
    cyl(mb, 0, 0, 34, 36.5, 2.9, 2.9, 8, K["iron"], top=K["chain"])
    cyl(mb, 0, 0, 36.5, 40, 1.6, 0.4, 6, K["basalt_d"])


def lava_rocks(mb):
    # 20 x 20 x 6: lav golunden cikan kayalik ada; kizgin kenarlar
    j = J(53)
    for _ in range(9):
        x, y = j(-6, 6), j(-6, 6)
        r = j(2.5, 4.5)
        h = j(2.5, 6)
        cyl(mb, x, y, 0, h, r, r * j(0.3, 0.6), 7, [K["basalt"], K["basalt_d"], K["basalt_l"]][int(j(0, 2.99))], top=K["ash"], rot=j(0, 1),
            bottom=False)  # base sunk in the lava: no bottom
    revolve(mb, [(9.8, 0.0), (10.0, 0.0), (8.5, 0.6), (7.0, 0.6)], 14, [K["ember"], K["lava"], K["ember_d"]])


# ====================================================================== COKEN ZEMIN: BUZUL
def glacier_cell(mb):
    # 8 x 8 x 1: buz levhasi; kar kenarli, ic catlaklar, acik mavi yuzey
    j = J(61)
    b2(mb, -4, 4, -4, 4, 0, 0.8, K["ice_d"], top=K["ice"])
    mb.face([(-4, -4, 0.8), (4, -4, 0.8), (3.8, -3.8, 1.0), (-3.8, -3.8, 1.0)], K["snow"], hint=(0, -1, 1))
    mb.face([(4, -4, 0.8), (4, 4, 0.8), (3.8, 3.8, 1.0), (3.8, -3.8, 1.0)], K["snow"], hint=(1, 0, 1))
    mb.face([(4, 4, 0.8), (-4, 4, 0.8), (-3.8, 3.8, 1.0), (3.8, 3.8, 1.0)], K["snow"], hint=(0, 1, 1))
    mb.face([(-4, 4, 0.8), (-4, -4, 0.8), (-3.8, -3.8, 1.0), (-3.8, 3.8, 1.0)], K["snow"], hint=(-1, 0, 1))
    mb.face([(-3.8, -3.8, 1.0), (3.8, -3.8, 1.0), (3.8, 3.8, 1.0), (-3.8, 3.8, 1.0)], K["ice"], hint=(0, 0, 1))
    L = Layers()
    for _ in range(4):  # snow patches: overlapping ones 3 mm apart
        x, y = j(-2.8, 2.8), j(-2.8, 2.8)
        pts = octagon(x, y, j(0.6, 1.4), 8, j(0, 1))
        up(0)  # up() calls kept: the shared lift counter advances as before
        pprism(mb, pts, 1.0, L.pick(pts, steps(1.006, 6)), K["snow_l"], bottom=False)
    C = Layers()
    for _ in range(6):  # cracks: overlapping ones 3 mm apart, counting down from the old tallest (raw height 1.0364 kept)
        x, y = j(-3, 3), j(-3, 3)
        a = j(0, math.pi)
        L = j(0.8, 2.2)
        L = min(L, 3.5 - max(abs(x), abs(y)))
        c, s = math.cos(a) * L, math.sin(a) * L
        nx, ny = -math.sin(a) * 0.04, math.cos(a) * 0.04
        pts = [(x - c - nx, y - s - ny), (x + c - nx, y + s - ny), (x + c + nx, y + s + ny), (x - c + nx, y - s + ny)]
        up(0)
        pprism(mb, pts, 1.0, C.pick(pts, [1.0364 - 0.003 * i for i in range(4)]), K["ice_m"], bottom=False)


def iceberg(mb):
    # 24 x 24 x 14: yuzen buzdagi; sivri tepeler, mavi yarik, karli dorukler
    j = J(67)
    for k in range(7):
        x, y = j(-6, 6), j(-6, 6)
        r = j(4, 7.5)
        h = j(5, 14) if k < 3 else j(3, 7)
        col = [K["ice"], K["ice_m"], K["snow_l"]][k % 3]
        cyl(mb, x, y, 0, h * 0.7, r, r * 0.6, 7, col, top=K["snow"], rot=j(0, 1), bottom=False)  # base sunk in the sea: no bottom
        cyl(mb, x, y, h * 0.7, h, r * 0.6, 0.2, 7, K["snow"], rot=j(0, 1))
    revolve(mb, [(12.0, 0.0), (11.6, 0.4), (9.0, 0.6), (0.0, 0.6)], 16, [K["ice_m"], K["ice"], K["ice"]])


def penguins(mb):
    # 3 x 2 x 1.2: buz kenarinda uc penguen
    for i, (x, y, s) in enumerate(((-1.0, 0.2, 1.0), (0.1, -0.3, 0.85), (1.0, 0.3, 0.95))):
        revolve(mb, [(0.0, 0.0), (0.28 * s, 0.05), (0.32 * s, 0.5 * s), (0.22 * s, 0.9 * s), (0.18 * s, 1.0 * s), (0.0, 1.15 * s)], 8,
                [K["coal"], K["coal"], K["coal"], K["coal"], K["coal"]], cx=x, cy=y)
        b2(mb, x - 0.16 * s, x + 0.16 * s, y - 0.33 * s, y - 0.25 * s, 0.1, 0.8 * s, K["snow_l"])
        beam(mb, (x, y - 0.2 * s, 0.98 * s), (x, y - 0.42 * s, 0.95 * s), 0.07, K["fruit_o"])
        b2(mb, x - 0.2 * s, x + 0.2 * s, y - 0.2, y + 0.1, 0.0, 0.05, K["fruit_o"])


def snow_peak(mb):
    # 90 x 90 x 55: uzak karli dag; kayali etekler, karli tepe
    j = J(71)
    n = 20
    prof = [(45, 0), (36, 14), (26, 28), (16, 40), (7, 50), (0, 55)]
    for k in range(len(prof) - 1):
        (r0, z0), (r1, z1) = prof[k], prof[k + 1]
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            w0 = 1 + 0.12 * math.sin(i * 2.3 + k * 1.1)
            w1 = 1 + 0.12 * math.sin((i + 1) * 2.3 + k * 1.1)
            snowy = k >= 2 or (k == 1 and i % 3 == 0)
            col = (K["snow"] if (i + k) % 3 else K["snow_l"]) if snowy else [K["rock2"], K["rock_d"], K["rock1"]][(i + k) % 3]
            pts = [(r0 * w0 * math.cos(t0), r0 * w0 * math.sin(t0), z0), (r0 * w1 * math.cos(t1), r0 * w1 * math.sin(t1), z0),
                   (r1 * w1 * math.cos(t1), r1 * w1 * math.sin(t1), z1), (r1 * w0 * math.cos(t0), r1 * w0 * math.sin(t0), z1)]
            mb.face(pts, col, away=(0, 0, -30))


PARTS = [
    ("KingDesertFloor", desert_floor, (124, 174, 1.0)),
    ("KingDesertWall", desert_wall, (1.5, 10, 6)),
    ("KingDesertTower", desert_tower, (6, 6, 12)),
    ("KingDesertGate", desert_gate, (14, 2, 2)),
    ("KingDesertStall", desert_stall, (3.5, 8, 4)),
    ("KingDesertPalm", desert_palm, (5.4, 5.6, 8)),
    ("KingDesertHouse", desert_house, (10, 14, 6)),
    ("KingDesertWell", desert_well, (4, 4, 3)),
    ("KingIceFloor", ice_floor, (124, 174, 1.0)),
    ("KingIceWall", ice_wall, (1.5, 10, 6)),
    ("KingIceTower", ice_tower, (6, 6, 12)),
    ("KingIceGate", ice_gate, (14, 2, 2)),
    ("KingIcePine", ice_pine, (5, 5, 9)),
    ("KingIceCrystal", ice_crystal, (5, 5, 10)),
    ("KingIceBlock", ice_block, (2, 10, 3)),
    ("KingIceIgloo", igloo, (6, 6, 3.5)),
    ("KingIceSnowman", snowman, (2, 2, 3)),
    ("SpleefLavaCell", lava_cell, (8, 8, 1)),
    ("SpleefLavaVolcano", lava_volcano, (80, 80, 46)),
    ("SpleefLavaSpire", lava_spire, (8, 8, 40)),
    ("SpleefLavaRocks", lava_rocks, (20, 20, 6)),
    ("SpleefIceCell", glacier_cell, (8, 8, 1)),
    ("SpleefIceberg", iceberg, (24, 24, 9)),
    ("SpleefPenguins", penguins, (2.6, 1.3, 1.15)),
    ("SpleefSnowPeak", snow_peak, (90, 90, 55)),
]
TRI_MAX = {"KingDesertFloor": 9000, "KingIceFloor": 9000, "KingDesertStall": 4000, "KingDesertHouse": 4000, "KingIceWall": 4000,
           "KingIceTower": 4000, "SpleefLavaCell": 600, "SpleefIceCell": 600}
OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Party", "KingSpleefArenas.blend")
OUT_REPORT = os.path.join(HERE, "king_spleef_report.json")


def main():
    only = os.environ.get("KS_ONLY", "")
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        if only and key not in only.split(","):
            continue
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
        print("BUILT", key)
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    A.finish(OUT_BLEND)
    # KS_EXPORT=Key1,Key2: build everything (blend + report stay complete) but write only these FBX
    ex = os.environ.get("KS_EXPORT", "")
    F.export_all([o for o in objs if not ex or o[0] in ex.split(",")])
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 2) for v in raw], "tris": tris,
                    "tris_ok": tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)
    if os.environ.get("KS_RENDERS") == "1":
        F.OUT_REN = os.path.join(F.BASE, "ArtSource", "Renders")
        F.render_all(objs)


if __name__ == "__main__":
    main()
