# -*- coding: utf-8 -*-
# DriftTeaKitNature.py: vegetation and rock kit for the Rize tea terraces (Map_Drift_Pass), companion of DriftTea.py
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/DriftTeaKitNature.py
# Writes Assets/_Game/Art/Arenas/DriftTeaKit*.fbx, ArtSource/Maps/DriftTeaKitNature.blend, ArtSource/Maps/_build/DriftTeaKitNature_report.json
# Blender (x, y, z) arrives through DriftTeaBuilder's half turn as Unity (x, height z, y): model +Y is the part's forward.
# Every part is modelled with its trunk or base centre at (0, 0) and its foot at z = 0, then settled so the bounding box is
# centred on that point: the builder's Bake (bounds centre, lowest point) lands the pivot on the trunk foot.
# Nothing has a bottom face where it stands on the ground.
# Map Track Palette draws green cells as race grass wherever the face normal is within 41 degrees of up, so leaf facets are
# kept steeper than that (report: grass_up_tris). Tea tops and moss caps face up on purpose, like DriftTeaTerrace and DriftTeaWall.
# Parts (x, y, z in metres). The three spruces, both alders, the chestnut and the hazel also come as <key>Low: the far look,
# same box and pivot (DriftTeaTerraceLow's role).
#   DriftTeaKitSpruceTall     6 x 6 x 18       Black Sea spruce, nine tiers
#   DriftTeaKitSpruceMid      4.4 x 4.4 x 11   seven tiers
#   DriftTeaKitSpruceYoung    2.8 x 2.8 x 5.5  five tiers
#   DriftTeaKitAlderA         6 x 6 x 13       alder, straight trunk, narrow crown of gem chunks
#   DriftTeaKitAlderB         5.6 x 5.6 x 9.5  alder, forked
#   DriftTeaKitChestnut       11 x 11 x 12     chestnut, thick trunk, wide crown, pale blossom facets
#   DriftTeaKitHazel          4.2 x 4.2 x 3.6  hazelnut clump, six stems
#   DriftTeaKitTeaBush        1.1 x 1.1 x 0.9  one tea bush for row ends and gaps
#   DriftTeaKitTeaRowEnd      3 x 2.5 x 1.2    end cap of a DriftTeaTerrace row: joint at -Y (model y = -1.25), rounded nose at +Y
#   DriftTeaKitRhododendron   2.6 x 2.4 x 2    rhododendron mound with pink and purple trusses
#   DriftTeaKitFern           1.5 x 1.5 x 0.8  fern clump, eight thick fronds
#   DriftTeaKitBoulderS       1.5 x 1.3 x 1    mossy boulder
#   DriftTeaKitBoulderL       3 x 2.6 x 2.1    mossy boulder, three lumps
#   DriftTeaKitCascade        6 x 4.5 x 3.4    two-step stream cascade between rocks: water runs towards +Y, back (-Y) goes into the slope
import bpy, bmesh, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
F.OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "DriftTeaKitNature.blend")
OUT_REPORT = os.path.join(HERE, "DriftTeaKitNature_report.json")

UP = (0, 0, 1)
TAU = 2 * math.pi
# DriftTea.py's colours
TEA_TOP = ["#78B35E", "#6FAE59", "#6B9E5C", "#78B35E"]
TEA_SIDE = ["#5C9E4D", "#4F8F45", "#4A8A42", "#5E9B4F"]
FLUSH = "#8FC35A"
SOIL, SOIL_D = "#5C452E", "#403326"
MOSS = ["#4C7A38", "#4A7838", "#5B9040", "#3F7A3A"]
FERN = ["#579940", "#38853D", "#6FA84A"]
STONE, STONE_D, STONE_L = "#8C8578", "#7C7F76", "#A89F8C"
# this kit's own picks, all cells the palette already has
STONE_W, STONE_K = "#7D746A", "#5B5146"
SPRUCE_UNDER = "#2F3A27"
SPRUCE = ["#2F4A2B", "#3B5A35"]
SPRUCE_TIP = "#266B33"
BARK_SPRUCE = ["#4B3524", "#5A4332"]
BARK_ALDER = ["#6B5F48", "#575246"]
BARK_CHESTNUT = ["#5E4A36", "#4B3524"]
BARK_HAZEL = ["#6B4A2E", "#5E4A36"]
# leaves: (under, low, mid, top)
LEAF_ALDER = (["#266B33"], ["#266B33", "#3F7A3A"], ["#3F7A3A", "#38853D"], ["#4A8442", "#38853D"])
LEAF_ALDER_D = (["#2F4A2B"], ["#266B33", "#3B5A35"], ["#266B33", "#3F7A3A"], ["#3F7A3A", "#4F7A44"])
LEAF_CHESTNUT = (["#3F7A3A"], ["#3F7A3A", "#4A8442"], ["#4F8F45", "#579940"], ["#579940", "#6EAD4D"])
LEAF_HAZEL = (["#4A8442"], ["#4A8442", "#4F8F45"], ["#5E9B4F", "#579940"], ["#6EAD4D", "#5E9B4F"])
LEAF_RHODO = (["#2F4A2B"], ["#2F4A2B", "#3B5A35"], ["#3B5A35", "#4E7343"], ["#4E7343", "#557A48"])
BLOSSOM = "#C8D88A"
PINK, PINK_D = "#FF73B3", "#F2268C"
VIOLET, VIOLET_D = "#9A7FD6", "#7A4FC9"
WATER, WATER_D, WATER_FALL, FOAM = "#79C3E8", "#5CC8F2", "#BFEAFA", "#EFEFEA"

# ring stations (height, radius) of a chunk; its point is at +1, its underside at -DROP. A chunk's height radius is 1.25 times
# its width radius or more, so no leaf facet lies flat enough to be drawn as grass.
GEM = [(-0.4, 0.7), (0.0, 1.0), (0.55, 0.55)]
GEM_FAR = [(0.0, 1.0), (0.55, 0.55)]
MOUND = [(-1.0, 0.82), (-0.2, 1.0), (0.46, 0.52)]
DROP = 0.75


def tube(mb, path, n, cols, rot=0.0, cap=False):
    # path: (x, y, z, radius) stations, rings stay level
    rings = [[(x + r * math.cos(rot + TAU * i / n), y + r * math.sin(rot + TAU * i / n), z) for i in range(n)] for (x, y, z, r) in path]
    for k in range(len(rings) - 1):
        a, b = path[k], path[k + 1]
        c = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2)
        for i in range(n):
            j = (i + 1) % n
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], cols[i % len(cols)], away=c)
    if cap:
        mb.face(rings[-1], cols[0], hint=UP)


def gem(mb, c, r, rng, pal, n=6, jit=0.1, prof=GEM, ground=False, accent=None, accent_p=0.0):
    # an angular chunk: twisted rings joined by triangles, a point above and below. ground: stands open on z = c.z - r.z
    cx, cy, cz = c
    rx, ry, rz = r
    rot = rng.uniform(0, TAU)
    rings = []
    for i, (zf, rf) in enumerate(prof):
        ring = []
        for j in range(n):
            a = rot + (j + 0.5 * i) * TAU / n
            flat = ground and i == 0
            k = rf * (1 + rng.uniform(-jit, jit))
            z = cz + rz * (zf + (0.0 if flat else rng.uniform(-jit, jit) * 0.5))
            ring.append((cx + rx * k * math.cos(a), cy + ry * k * math.sin(a), z))
        rings.append(ring)
    under, low, mid, top = pal
    bands = [(low, low), (mid, mid + top)] if len(prof) == 3 else [(mid, mid + top)]
    if not ground:
        bot = (cx, cy, cz - rz * DROP)
        for j in range(n):
            mb.face([bot, rings[0][(j + 1) % n], rings[0][j]], rng.choice(under), away=c)
    for i in range(len(rings) - 1):
        lo, hi = rings[i], rings[i + 1]
        ca, cb = bands[i]
        for j in range(n):
            k = (j + 1) % n
            mb.face([lo[j], lo[k], hi[j]], rng.choice(ca), away=c)
            mb.face([hi[j], lo[k], hi[k]], rng.choice(cb), away=c)
    tip = (cx + rng.uniform(-jit, jit) * rx * 0.6, cy + rng.uniform(-jit, jit) * ry * 0.6, cz + rz)
    for j in range(n):
        col = accent if accent and rng.random() < accent_p else rng.choice(top)
        mb.face([rings[-1][j], rings[-1][(j + 1) % n], tip], col, away=c)
    return rings, tip


def tier(mb, z0, r, h, n, rng, cols, top_col, droop=0.12, square=False):
    # one whorl of spruce branches: long and short points round the rim, a shoulder, a tip.
    # square: the long points sit on the axes at full reach, so the widest whorl gives the part a box centred on the trunk
    rot = 0.0 if square else rng.uniform(0, TAU)
    rim, sh = [], []
    for k in range(n):
        long = k % 2 == 0
        fixed = square and long
        a = rot + (k + (0.0 if fixed else rng.uniform(-0.15, 0.15))) * TAU / n
        rr = r * (1.0 if long else 0.76) * (1.0 if fixed else rng.uniform(0.94, 1.04))
        rim.append((rr * math.cos(a), rr * math.sin(a), z0 - droop * r if long else z0 + 0.04 * r))
        sh.append((0.5 * r * math.cos(a), 0.5 * r * math.sin(a), z0 + 0.42 * h))
    tip = (0, 0, z0 + h)
    core = (0, 0, z0 + 0.12 * h)
    ref = (0, 0, z0)
    for k in range(n):
        j = (k + 1) % n
        mb.face([rim[k], rim[j], sh[k]], cols[k % 2], away=ref)
        mb.face([sh[k], rim[j], sh[j]], cols[(k + 1) % 2], away=ref)
        mb.face([sh[k], sh[j], tip], top_col if top_col else cols[k % 2], away=ref)
        mb.face([rim[j], rim[k], core], SPRUCE_UNDER, hint=(0, 0, -1))


def spruce(mb, height, r0, r1, tiers, n, zb, trunk, seed, far=False):
    rng = random.Random(seed)
    if far:
        tube(mb, [(0, 0, 0, trunk * 1.2), (0, 0, zb + 0.4, trunk * 0.8)], 4, BARK_SPRUCE)
        tier(mb, zb, r0, height * 0.64 - zb, 8, rng, SPRUCE, None, square=True)
        tier(mb, height * 0.42, r0 * 0.6, height * 0.58, 8, rng, SPRUCE, None)
        return
    tube(mb, [(0, 0, 0, trunk * 1.45), (0, 0, trunk * 1.6, trunk), (0, 0, zb + 0.6, trunk * 0.72)], 6, BARK_SPRUCE)
    h_last = max(1.9, r1 * 2.6)
    z_last = height - h_last
    step = (z_last - zb) / (tiers - 1)
    for k in range(tiers):
        t = k / (tiers - 1)
        r = (r0 + (r1 - r0) * t ** 0.9) * (1.0 if k in (0, tiers - 1) else rng.uniform(0.93, 1.06))
        h = h_last if k == tiers - 1 else max(1.2 * r, step * 1.7)
        tier(mb, zb + step * k, r, h, n, rng, SPRUCE, SPRUCE_TIP if k == tiers - 1 else None, square=k == 0)


def spruce_tall(mb): spruce(mb, 18.0, 3.0, 0.85, 9, 8, 1.9, 0.3, 11)
def spruce_tall_low(mb): spruce(mb, 18.0, 3.0, 0.85, 9, 8, 1.9, 0.3, 11, far=True)
def spruce_mid(mb): spruce(mb, 11.0, 2.2, 0.7, 7, 8, 1.3, 0.22, 12)
def spruce_mid_low(mb): spruce(mb, 11.0, 2.2, 0.7, 7, 8, 1.3, 0.22, 12, far=True)
def spruce_young(mb): spruce(mb, 5.5, 1.4, 0.5, 5, 8, 0.7, 0.15, 13)
def spruce_young_low(mb): spruce(mb, 5.5, 1.4, 0.5, 5, 8, 0.7, 0.15, 13, far=True)


def broadleaf(mb, trunk, trunk_n, limbs, chunks, pal, bark, seed, accent=None, accent_p=0.0):
    rng = random.Random(seed)
    tube(mb, trunk, trunk_n, bark, cap=True)
    for limb in limbs:
        tube(mb, limb, 5, bark, rot=rng.uniform(0, 1))
    for c, r, n in chunks:
        gem(mb, c, r, rng, pal, n=n, accent=accent, accent_p=accent_p)


def far_tree(mb, trunk_r, trunk_h, chunks, pal, bark, seed):
    rng = random.Random(seed)
    tube(mb, [(0, 0, 0, trunk_r), (0, 0, trunk_h, trunk_r * 0.7)], 4, bark)
    for c, r, n in chunks:
        gem(mb, c, r, rng, pal, n=n, jit=0.06, prof=GEM_FAR)


ALDER_A = [((0, 0, 7.2), (2.2, 2.2, 3.6), 7), ((0.15, -0.1, 10.6), (1.5, 1.5, 2.4), 6), ((1.6, 0.5, 5.9), (1.4, 1.4, 1.9), 5),
           ((-1.5, 1.2, 6.5), (1.45, 1.45, 2.0), 5), ((-0.5, -1.6, 6.1), (1.4, 1.4, 1.9), 5), ((1.1, -1.3, 8.4), (1.25, 1.25, 1.8), 5),
           ((-1.1, 0.9, 9.2), (1.25, 1.25, 1.8), 5), ((0.4, 1.9, 7.0), (1.3, 1.3, 1.8), 5)]
ALDER_B = [((-0.9, 0.3, 5.3), (1.5, 1.5, 2.2), 6), ((0.8, -0.4, 6.1), (1.65, 1.65, 3.4), 7), ((0.2, 1.5, 4.9), (1.25, 1.25, 1.7), 5),
           ((1.8, 0.4, 5.0), (1.0, 1.0, 1.5), 5), ((-0.4, -1.5, 4.7), (1.25, 1.25, 1.7), 5), ((-1.7, -0.5, 5.0), (1.05, 1.05, 1.5), 5),
           ((-0.3, 0.4, 7.2), (1.1, 1.1, 1.6), 5)]


def alder_a(mb):
    broadleaf(mb, [(0, 0, 0, 0.42), (0.02, 0, 0.5, 0.3), (0.1, 0.04, 3.0, 0.25), (0.0, 0.1, 6.4, 0.18)], 6,
              [[(0.08, 0.04, 3.4, 0.13), (1.5, 0.45, 5.4, 0.1)], [(0.05, 0.06, 3.9, 0.13), (-1.3, 1.0, 6.0, 0.1)]],
              ALDER_A, LEAF_ALDER, BARK_ALDER, 31)


def alder_a_low(mb): far_tree(mb, 0.36, 5.0, [((0, 0, 8.1), (3.0, 3.0, 4.9), 6)], LEAF_ALDER, BARK_ALDER, 31)


def alder_b(mb):
    broadleaf(mb, [(0, 0, 0, 0.36), (0, 0, 0.45, 0.26), (-0.06, 0.05, 2.4, 0.22)], 6,
              [[(-0.06, 0.05, 2.2, 0.18), (-0.9, 0.3, 4.6, 0.12)], [(-0.06, 0.05, 2.2, 0.19), (0.75, -0.35, 5.2, 0.12)]],
              ALDER_B, LEAF_ALDER_D, BARK_ALDER, 32)


def alder_b_low(mb): far_tree(mb, 0.3, 3.8, [((0, 0, 5.9), (2.8, 2.8, 3.6), 6)], LEAF_ALDER_D, BARK_ALDER, 32)


def chestnut_chunks(lobes, n):
    rng = random.Random(40)
    chunks = [((0, 0, 8.1), (3.0, 3.0, 3.9), n + 1)]
    for a, d, z in lobes:
        rr = rng.uniform(2.3, 2.45)
        chunks.append(((math.cos(a) * d, math.sin(a) * d, z), (rr, rr, rng.uniform(3.0, 3.3)), n))
    return chunks


def chestnut(mb):
    lobes = ((0.05, 3.1, 6.9), (1.15, 3.3, 7.2), (2.05, 3.3, 6.6), (3.2, 3.1, 7.1), (4.3, 3.3, 6.7), (5.25, 3.3, 7.0))
    broadleaf(mb, [(0, 0, 0, 0.9), (0, 0, 0.6, 0.62), (0.05, 0, 3.0, 0.55)], 7,
              [[(0.05, 0, 2.8, 0.34), (2.3, 0.6, 5.6, 0.24)], [(0.05, 0, 2.8, 0.34), (-1.8, 1.7, 5.7, 0.24)],
               [(0.05, 0, 2.8, 0.34), (-0.5, -2.3, 5.5, 0.24)], [(0.05, 0, 3.0, 0.4), (0, 0, 6.5, 0.25)]],
              chestnut_chunks(lobes, 6), LEAF_CHESTNUT, BARK_CHESTNUT, 41, accent=BLOSSOM, accent_p=0.22)


def chestnut_low(mb):
    far_tree(mb, 0.7, 5.0, chestnut_chunks(((0.0, 3.1, 6.9), (1.57, 3.1, 7.0), (3.14, 3.1, 6.8), (4.71, 3.1, 7.0)), 5), LEAF_CHESTNUT, BARK_CHESTNUT, 41)


def hazel(mb):
    rng = random.Random(52)
    for a0 in (0.0, 0.85, 1.6, 3.1, 3.95, 4.7):
        a = a0 + rng.uniform(-0.08, 0.08)
        d, z = rng.uniform(1.2, 1.35), rng.uniform(1.45, 1.8)
        ca, sa = math.cos(a), math.sin(a)
        tube(mb, [(ca * 0.18, sa * 0.18, 0, 0.11), (ca * d, sa * d, z, 0.075)], 4, BARK_HAZEL, rot=a)
        rr = rng.uniform(0.82, 0.93)
        gem(mb, (ca * d, sa * d, z + 0.35), (rr, rr, rng.uniform(1.15, 1.3)), rng, LEAF_HAZEL, n=5)
    gem(mb, (0.05, 0, 2.25), (1.0, 1.0, 1.35), rng, LEAF_HAZEL, n=6)


def hazel_low(mb):
    far_tree(mb, 0.24, 1.3, [((1.2, 0, 2.05), (0.95, 0.95, 1.3), 5), ((0, 1.2, 2.1), (0.95, 0.95, 1.3), 5), ((-1.2, 0, 2.0), (0.95, 0.95, 1.3), 5),
                             ((0, -1.2, 2.1), (0.95, 0.95, 1.3), 5), ((0, 0, 2.25), (0.9, 0.9, 1.35), 5)], LEAF_HAZEL, BARK_HAZEL, 52)


def tuft(mb, x, y, z, r=0.13, h=0.15):
    base = [(x + r, y, z), (x, y + r, z), (x - r, y, z), (x, y - r, z)]
    for k in range(4):
        mb.face([base[k], base[(k + 1) % 4], (x, y, z + h)], FLUSH, away=(x, y, z - 0.3))


def tea_bush(mb):
    rng = random.Random(61)
    n = 8
    c = (0, 0, 0.3)
    rings = []
    for i, (z, r) in enumerate(((0.0, 0.5), (0.3, 0.55), (0.6, 0.47))):
        rings.append([(r * rng.uniform(0.95, 1.05) * math.cos((j + 0.5 * i) * TAU / n), r * rng.uniform(0.95, 1.05) * math.sin((j + 0.5 * i) * TAU / n),
                       z if i == 0 else z + rng.uniform(-0.03, 0.03)) for j in range(n)])
    for i in range(2):
        lo, hi = rings[i], rings[i + 1]
        for j in range(n):
            k = (j + 1) % n
            mb.face([lo[j], lo[k], hi[j]], TEA_SIDE[(j + i) % 4], away=c)
            mb.face([hi[j], lo[k], hi[k]], TEA_SIDE[(j + i + 2) % 4], away=c)
    top = (0.03, -0.02, 0.78)
    for j in range(n):
        mb.face([rings[2][j], rings[2][(j + 1) % n], top], TEA_TOP[j % 2], away=c)
    tuft(mb, 0.05, 0.03, 0.75)
    for a in (0.6, 2.7, 4.6):
        tuft(mb, math.cos(a) * 0.26, math.sin(a) * 0.26, 0.61, r=0.12, h=0.14)


def tea_row_end(mb):
    # DriftTeaTerrace's bed and bush section at the joint (y = -1.25), closing in a rounded nose
    y0, bz = -1.25, 0.26
    foot = [(-1.5, y0), (1.5, y0), (1.5, 0.35), (0.95, 1.05), (0.0, 1.25), (-0.95, 1.05), (-1.5, 0.35)]
    lid = [(-1.34, y0), (1.34, y0), (1.34, 0.3), (0.85, 0.93), (0.0, 1.1), (-0.85, 0.93), (-1.34, 0.3)]
    mb.face([(p[0], p[1], bz) for p in lid], SOIL_D, hint=UP)
    for i in range(len(foot)):
        j = (i + 1) % len(foot)
        mb.face([(foot[i][0], foot[i][1], 0), (foot[j][0], foot[j][1], 0), (lid[j][0], lid[j][1], bz), (lid[i][0], lid[i][1], bz)], SOIL, away=(0, 0, 0.1))
    w, h = 1.24, 1.2
    top, side = TEA_TOP[0], TEA_SIDE[1]
    rings = []
    for yo, k in ((0.02, 0.7), (0.55, 1.0), (1.2, 1.0), (1.75, 0.74), (2.12, 0.4)):
        y = y0 + yo
        hh = 0.2 + (h - 0.2) * (0.72 + 0.28 * k) if k < 1 else h
        rings.append([(-w * k, y, 0.2), (-w * k * 0.84, y, 0.2 + (hh - 0.2) * 0.62), (0, y, hh), (w * k * 0.84, y, 0.2 + (hh - 0.2) * 0.62), (w * k, y, 0.2)])
    centre = (0, -0.3, 0.3)
    for i in range(len(rings) - 1):
        for j in range(4):
            mb.face([rings[i][j], rings[i][j + 1], rings[i + 1][j + 1], rings[i + 1][j]], top if j in (1, 2) else side, away=centre)
    mb.face(rings[0], side, hint=(0, -1, 0))
    nose = (0, y0 + 2.33, 0.2)
    for j in range(4):
        mb.face([rings[-1][j], rings[-1][j + 1], nose], TEA_TOP[2] if j in (1, 2) else side, away=centre)
    for sx, ty in ((-0.36, -0.75), (0.42, -0.25), (-0.3, 0.2)):
        tuft(mb, sx, ty, 0.2 + (h - 0.2) * (1 - abs(sx) / w * 0.62) - 0.03)


def rhododendron(mb):
    rng = random.Random(71)
    spots = []
    for (x, y), r in (((0, 0), (0.95, 0.9, 0.92)), ((0.78, 0.2), (0.6, 0.6, 0.62)), ((-0.72, 0.3), (0.62, 0.6, 0.6)),
                      ((-0.15, -0.68), (0.65, 0.55, 0.66)), ((0.25, 0.72), (0.55, 0.5, 0.55))):
        rings, tip = gem(mb, (x, y, r[2]), r, rng, LEAF_RHODO, n=6, prof=MOUND, ground=True)
        spots.append((tip, rings[-1]))
    trusses = [spots[0][0], spots[0][1][0], spots[0][1][3], spots[1][0], spots[2][1][2], spots[3][0], spots[4][1][1]]
    for i, p in enumerate(trusses):
        hi, lo = (PINK, PINK_D) if i % 2 == 0 else (VIOLET, VIOLET_D)
        r = 0.21 if i else 0.24
        c = (p[0] * 1.04, p[1] * 1.04, p[2] + (0.04 if i == 0 else 0.02))
        rot = rng.uniform(0, TAU)
        ring = [(c[0] + r * math.cos(rot + k * TAU / 5), c[1] + r * math.sin(rot + k * TAU / 5), c[2]) for k in range(5)]
        for k in range(5):
            j = (k + 1) % 5
            mb.face([ring[k], ring[j], (c[0], c[1], c[2] + 0.14)], hi, away=c)
            mb.face([ring[j], ring[k], (c[0], c[1], c[2] - 0.12)], lo, away=c)


def fern(mb):
    rng = random.Random(83)
    wd = 0.17
    # (direction, length): each frond rises steeply and hooks down at its tip
    for i, (a, ln) in enumerate(((0.0, 0.75), (0.85, 0.68), (1.62, 0.75), (2.5, 0.68), (3.2, 0.75), (4.05, 0.68), (4.75, 0.75), (5.55, 0.68))):
        ca, sa = math.cos(a), math.sin(a)
        zt = rng.uniform(0.68, 0.8)

        def at(u, s, z):
            return (ca * u - sa * s, sa * u + ca * s, z)
        b = at(0.05, 0, 0.0)
        ml, mr, mt = at(0.58 * ln, -wd, zt - 0.08), at(0.58 * ln, wd, zt - 0.08), at(0.6 * ln, 0, zt)
        t = at(ln, 0, zt - 0.4)
        under = at(0.6 * ln, 0, 0.0)
        over = at(0.6 * ln, 0, 3.0)
        left, right = FERN[i % 3], FERN[(i + 1) % 3]
        mb.face([b, ml, mt], left, away=under)
        mb.face([b, mt, mr], right, away=under)
        mb.face([ml, t, mt], right, away=under)
        mb.face([mt, t, mr], left, away=under)
        mb.face([b, mr, ml], MOSS[3], away=over)
        mb.face([ml, mr, t], MOSS[0], away=over)
    for x, y, h in ((0.06, 0.02, 0.5), (-0.07, 0.06, 0.42), (0.0, -0.09, 0.36)):
        F.cyl(mb, x, y, 0, h, 0.085, 0.0, 4, FERN[2], rot=x * 9, bottom=False)


def rock_face(mb, pts, c, rng, low):
    P = [F.Vector(p) for p in pts]
    nz = (P[1] - P[0]).cross(P[2] - P[0])
    if nz.dot((P[0] + P[1] + P[2]) / 3 - F.Vector(c)) < 0:
        nz = -nz
    up = nz.normalized().z if nz.length > 1e-9 else 0.0
    if up > 0.55:
        col = rng.choice(MOSS)
    elif up < -0.05:
        col = STONE_K
    elif low:
        col = rng.choice((STONE_D, STONE_W, STONE_D, STONE))
    else:
        col = rng.choice((STONE, STONE_L, STONE, STONE_W))
    mb.face(pts, col, away=c)


def rock(mb, at, r, h, rng, n=7, jit=0.14):
    # an angular lump standing open on z = at.z; faces that look up carry moss
    cx, cy, z0 = at
    rot = rng.uniform(0, TAU)
    rings = []
    for i, (zf, rf) in enumerate(((0.0, 0.9), (0.38, 1.0), (0.8, 0.64))):
        rings.append([(cx + r[0] * rf * (1 + rng.uniform(-jit, jit)) * math.cos(rot + (j + 0.5 * i) * TAU / n),
                       cy + r[1] * rf * (1 + rng.uniform(-jit, jit)) * math.sin(rot + (j + 0.5 * i) * TAU / n),
                       z0 + h * (zf + (rng.uniform(-0.07, 0.07) if i else 0.0))) for j in range(n)])
    c = (cx, cy, z0 + h * 0.35)
    for i in range(2):
        lo, hi = rings[i], rings[i + 1]
        for j in range(n):
            k = (j + 1) % n
            rock_face(mb, [lo[j], lo[k], hi[j]], c, rng, i == 0)
            rock_face(mb, [hi[j], lo[k], hi[k]], c, rng, i == 0)
    top = (cx + rng.uniform(-0.2, 0.2) * r[0], cy + rng.uniform(-0.2, 0.2) * r[1], z0 + h)
    for j in range(n):
        rock_face(mb, [rings[2][j], rings[2][(j + 1) % n], top], c, rng, False)


def boulder_s(mb):
    rng = random.Random(91)
    rock(mb, (-0.09, 0, 0), (0.75, 0.65), 1.0, rng, n=7)
    rock(mb, (0.41, -0.35, 0), (0.35, 0.3), 0.5, rng, n=5)


def boulder_l(mb):
    rng = random.Random(95)
    rock(mb, (-0.4, 0.14, 0), (1.25, 1.15), 2.1, rng, n=8)
    rock(mb, (0.75, 0.49, 0), (0.75, 0.8), 1.3, rng, n=6)
    rock(mb, (-0.8, -0.86, 0), (0.5, 0.45), 0.7, rng, n=5)


def cascade(mb):
    rng = random.Random(104)
    # (y, z) down the stream bed; the banks stand 0.18 above it
    bed = [(-2.25, 2.3), (-0.55, 2.24), (-0.38, 1.12), (-0.08, 1.1), (0.62, 1.06), (0.78, 0.2), (1.1, 0.2), (2.0, 0.2)]
    wet = [WATER, WATER_FALL, FOAM, WATER_D, WATER_FALL, FOAM, WATER]
    lift, xw, xb = 0.18, 0.9, 1.6
    for s in range(len(bed) - 1):
        (ya, za), (yb, zb) = bed[s], bed[s + 1]
        mb.face([(-xw, ya, za), (xw, ya, za), (xw, yb, zb), (-xw, yb, zb)], wet[s], hint=(0, 0.3, 1))
        dry = (STONE, STONE_D, STONE_W, STONE_L)[s % 4]
        for sx in (-1, 1):
            mb.face([(sx * xw, ya, za + lift), (sx * xb, ya, za + lift), (sx * xb, yb, zb + lift), (sx * xw, yb, zb + lift)],
                    rng.choice(MOSS) if s in (0, 3, 6) else dry, hint=(0, 0.3, 1))
            mb.face([(sx * xw, ya, za), (sx * xw, yb, zb), (sx * xw, yb, zb + lift), (sx * xw, ya, za + lift)], STONE_K, hint=(-sx, 0, 0))
    yf, ye = bed[-1][0], 2.25
    zr = bed[-1][1] + lift
    mb.face([(-xb, yf, zr), (xb, yf, zr), (xb, ye, zr), (-xb, ye, zr)], STONE_L, hint=UP)
    mb.face([(-xw, yf, bed[-1][1]), (xw, yf, bed[-1][1]), (xw, yf, zr), (-xw, yf, zr)], STONE_K, hint=(0, -1, 0))
    mb.face([(-xb, ye, 0), (xb, ye, 0), (xb, ye, zr), (-xb, ye, zr)], STONE_D, hint=(0, 1, 0))
    yb0, zb0 = bed[0]
    mb.face([(-xb, yb0, 0), (xb, yb0, 0), (xb, yb0, zb0), (-xb, yb0, zb0)], STONE_D, hint=(0, -1, 0))
    for sx in (-1, 1):
        mb.face([(sx * xw, yb0, zb0), (sx * xb, yb0, zb0), (sx * xb, yb0, zb0 + lift), (sx * xw, yb0, zb0 + lift)], STONE_D, hint=(0, -1, 0))
    for sx in (-1, 1):
        mb.face([(sx * xb, y, z + lift) for y, z in bed] + [(sx * xb, ye, zr), (sx * xb, ye, 0), (sx * xb, bed[0][0], 0)], STONE_W, hint=(sx, 0, 0))
    rock(mb, (-2.1, -1.0, 0), (0.9, 1.25), 3.4, rng, n=6)
    rock(mb, (2.1, -1.05, 0), (0.9, 1.2), 3.0, rng, n=6)
    rock(mb, (-2.15, 1.05, 0), (0.85, 1.0), 1.5, rng, n=6)
    rock(mb, (2.2, 0.95, 0), (0.8, 1.1), 1.7, rng, n=6)


# (key, fn, dims, kind, far look of)
PARTS = [
    ("DriftTeaKitSpruceTall", spruce_tall, (6.0, 6.0, 18.0), "tree", None),
    ("DriftTeaKitSpruceTallLow", spruce_tall_low, (6.0, 6.0, 18.0), "tree", "DriftTeaKitSpruceTall"),
    ("DriftTeaKitSpruceMid", spruce_mid, (4.4, 4.4, 11.0), "tree", None),
    ("DriftTeaKitSpruceMidLow", spruce_mid_low, (4.4, 4.4, 11.0), "tree", "DriftTeaKitSpruceMid"),
    ("DriftTeaKitSpruceYoung", spruce_young, (2.8, 2.8, 5.5), "tree", None),
    ("DriftTeaKitSpruceYoungLow", spruce_young_low, (2.8, 2.8, 5.5), "tree", "DriftTeaKitSpruceYoung"),
    ("DriftTeaKitAlderA", alder_a, (6.0, 6.0, 13.0), "tree", None),
    ("DriftTeaKitAlderALow", alder_a_low, (6.0, 6.0, 13.0), "tree", "DriftTeaKitAlderA"),
    ("DriftTeaKitAlderB", alder_b, (5.6, 5.6, 9.5), "tree", None),
    ("DriftTeaKitAlderBLow", alder_b_low, (5.6, 5.6, 9.5), "tree", "DriftTeaKitAlderB"),
    ("DriftTeaKitChestnut", chestnut, (11.0, 11.0, 12.0), "tree", None),
    ("DriftTeaKitChestnutLow", chestnut_low, (11.0, 11.0, 12.0), "tree", "DriftTeaKitChestnut"),
    ("DriftTeaKitHazel", hazel, (4.2, 4.2, 3.6), "bush", None),
    ("DriftTeaKitHazelLow", hazel_low, (4.2, 4.2, 3.6), "bush", "DriftTeaKitHazel"),
    ("DriftTeaKitTeaBush", tea_bush, (1.1, 1.1, 0.9), "bush", None),
    ("DriftTeaKitTeaRowEnd", tea_row_end, (3.0, 2.5, 1.2), "tile", None),
    ("DriftTeaKitRhododendron", rhododendron, (2.6, 2.4, 2.0), "bush", None),
    ("DriftTeaKitFern", fern, (1.5, 1.5, 0.8), "bush", None),
    ("DriftTeaKitBoulderS", boulder_s, (1.5, 1.3, 1.0), "rock", None),
    ("DriftTeaKitBoulderL", boulder_l, (3.0, 2.6, 2.1), "rock", None),
    ("DriftTeaKitCascade", cascade, (6.0, 4.5, 3.4), "rock", None),
]
TRI_MAX = {"DriftTeaKitSpruceTall": 900, "DriftTeaKitSpruceMid": 900, "DriftTeaKitSpruceYoung": 900, "DriftTeaKitAlderA": 900, "DriftTeaKitAlderB": 900,
           "DriftTeaKitChestnut": 900, "DriftTeaKitHazel": 400, "DriftTeaKitTeaBush": 400, "DriftTeaKitTeaRowEnd": 400, "DriftTeaKitRhododendron": 400,
           "DriftTeaKitFern": 400, "DriftTeaKitBoulderS": 200, "DriftTeaKitBoulderL": 200, "DriftTeaKitCascade": 320,
           "DriftTeaKitSpruceTallLow": 80, "DriftTeaKitSpruceMidLow": 80, "DriftTeaKitSpruceYoungLow": 80, "DriftTeaKitAlderALow": 80,
           "DriftTeaKitAlderBLow": 80, "DriftTeaKitChestnutLow": 140, "DriftTeaKitHazelLow": 120}


def triangulate(ob):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    bm.to_mesh(ob.data)
    bm.free()


def settle(ob, dims):
    # stretch each side of the modelled origin to half the box, so the box centre is the trunk foot
    me = ob.data
    lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
    hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
    if abs(lo[2]) > 1e-4 or lo[0] >= 0 or hi[0] <= 0 or lo[1] >= 0 or hi[1] <= 0:
        raise RuntimeError("%s: origin is not at the foot centre (%s .. %s)" % (ob.name, lo, hi))
    for v in me.vertices:
        co = v.co
        for i in (0, 1):
            co[i] *= dims[i] / 2 / (hi[i] if co[i] >= 0 else -lo[i])
        co[2] *= dims[2] / hi[2]
    me.update()
    return lo, hi


def grass_up(ob):
    # triangles Map Track Palette would draw as race grass: a green cell on a face within 41 degrees of up
    me = ob.data
    uvl = me.uv_layers.active.data
    n = 0
    for p in me.polygons:
        if p.normal.z < 0.75:
            continue
        u, v = uvl[p.loop_indices[0]].uv
        r, g, b, a = A._cellpx(int(u * 16), int(v * 16))
        if g >= r and g >= b:
            n += 1
    return n


def inward_islands(ob):
    # connected pieces whose faces look inwards (a flipped winding)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    seen, bad = set(), 0
    for start in bm.faces:
        if start.index in seen:
            continue
        seen.add(start.index)
        stack, faces = [start], []
        while stack:
            f = stack.pop()
            faces.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g.index not in seen:
                        seen.add(g.index)
                        stack.append(g)
        vs = {v for f in faces for v in f.verts}
        c = sum((v.co for v in vs), F.Vector()) / len(vs)
        if sum((f.verts[0].co - c).dot((f.verts[1].co - c).cross(f.verts[2].co - c)) for f in faces) < 0:
            bad += 1
    bm.free()
    return bad


def main():
    A.new_scene()
    objs = []
    modelled = {}
    for key, fn, dims, kind, far_of in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        triangulate(ob)
        modelled[key] = settle(ob, dims)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
        print("BUILT", key)
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 4
    new_cells = A.finish(OUT_BLEND)
    if new_cells:
        raise RuntimeError("palette changed: %s" % new_cells)
    F.export_all(objs)
    rep = []
    info = {p[0]: p for p in PARTS}
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        lo, hi = modelled[key]
        rep.append({"key": key, "kind": info[key][3], "far_look_of": info[key][4], "dims": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw],
                    "measured": [round(ob.dimensions[i], 3) for i in range(3)],
                    "modelled_min": [round(v, 3) for v in lo], "modelled_max": [round(v, 3) for v in hi],
                    "tris": tris, "max": TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok, "grass_up_tris": grass_up(ob),
                    "inward_islands": inward_islands(ob)})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "pivot": "bounding box centre = trunk or base centre; foot = lowest point",
                   "snapped_colors": {("#" + k).upper(): ("#" + v).upper() for k, v in F._SNAP.items() if k != v}, "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
