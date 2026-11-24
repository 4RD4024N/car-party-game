# -*- coding: utf-8 -*-
# MazeCornField.py - LABIRENT: "Misir Tarlasi" new parts: crop circles, scarecrows, crows, a crate of cobs.
# The field's walls, blocks and floor stay the MazeCorn* parts of build_maze_number_themes.py.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/MazeCornField.py
# Writes Assets/_Game/Art/Resources/Party/MazeCornField*.fbx, ArtSource/Maps/MazeCornField.blend, ArtSource/Maps/_build/MazeCornField_report.json
#
# Blender (x, y, z) arrives in Unity as (x, z, height) through ArenaKit's half turn, the front (+Y) to the box's +Z.
# Sizes here are the ones LabyrinthMode.MazeCornField.cs asks for. No part has a bottom face where it stands on something.
import bpy, bmesh, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "MazeCornField.blend")
OUT_REPORT = os.path.join(HERE, "MazeCornField_report.json")

UP = (0, 0, 1)
# Map revision (ART_BIBLE §3, colour = surface): straw on the Hay cells; #E6C35A / #DBB85C snapped to PaintedMetal
# (a metallic sheen on the crop circles).
STRAW = ["#B8A56A", "#8E7F4C", "#B8A56A"]
STRAW_D = ["#C99A12", "#B89966", "#8E7F4C"]
STUBBLE = ["#4A7838", "#579940", "#6FA84A"]
WOOD, WOOD_D, WOOD_L = "#6B4A2E", "#4B3524", "#9E7A4C"
SACK, DARK = "#D8C68A", "#2A2A2A"
BLACK, BLACK2, BEAK = "#1F1F24", "#26262E", "#D9B226"


def disc(cx, cy, r, n=12, rot=0.0):
    return [(cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]


def ellipsoid(mb, c, r, col, nlat=4, nlon=8, yaw=0.0, pitch=0.0, colfn=None):
    """An ellipsoid, turned by pitch about X, then yaw about Z."""
    cy, sy, cp, sp = math.cos(yaw), math.sin(yaw), math.cos(pitch), math.sin(pitch)

    def place(x, y, z):
        y, z = y * cp - z * sp, y * sp + z * cp
        x, y = x * cy - y * sy, x * sy + y * cy
        return (c[0] + x, c[1] + y, c[2] + z)

    rings = []
    for i in range(1, nlat):
        a = math.pi * i / nlat - math.pi / 2
        rings.append([place(r[0] * math.cos(a) * math.cos(2 * math.pi * j / nlon), r[1] * math.cos(a) * math.sin(2 * math.pi * j / nlon), r[2] * math.sin(a)) for j in range(nlon)])
    bot, top = place(0, 0, -r[2]), place(0, 0, r[2])
    for j in range(nlon):
        k = (j + 1) % nlon
        fc = colfn(j) if colfn else col
        mb.face([bot, rings[0][k], rings[0][j]], fc, away=c)
        mb.face([top, rings[-1][j], rings[-1][k]], fc, away=c)
        for i in range(len(rings) - 1):
            mb.face([rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j]], fc, away=c)


# ---------------------------------------------------------------- the crop circle: 19.6 x 19.6 x 0.12, laid corn seen from above
# Bands of straw pressed flat in a swirl: each wedge a shallow ramp, a little step down to the next one, so the swirl reads
# in the low sun. Between the bands a ring of cut stubble. Discs stand on all four diagonals at 4.95 m (the scarecrow stands on
# one). Nothing lies flat on another face: ramps pass through the rings, discs stand above the ramps' highest point.
HALF = 9.8
Z_SWIRL = 0.07


def swirl(mb, r0, r1, n, twist, cols):
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        p0, p1 = (r0 * math.cos(a0), r0 * math.sin(a0)), (r0 * math.cos(a1), r0 * math.sin(a1))
        q0, q1 = (r1 * math.cos(a0 + twist), r1 * math.sin(a0 + twist)), (r1 * math.cos(a1 + twist), r1 * math.sin(a1 + twist))
        col = cols[i % len(cols)]
        mb.face([(p0[0], p0[1], 0.0), (q0[0], q0[1], 0.0), (q1[0], q1[1], Z_SWIRL), (p1[0], p1[1], Z_SWIRL)], col, hint=UP)
        am = (a1 + a1 + twist) / 2
        mb.face([(p1[0], p1[1], Z_SWIRL), (q1[0], q1[1], Z_SWIRL), (q1[0], q1[1], 0.0), (p1[0], p1[1], 0.0)], "#8E7F4C", hint=(-math.sin(am), math.cos(am), 0))


def stubble(mb, r, width, n, seed):
    """A ring of cut stalks: a flat band at 3 cm through the ramps' edges, short stumps on it."""
    r0, r1 = r - width / 2, r + width / 2
    rng = random.Random(seed)
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        mb.face([(r0 * math.cos(a0), r0 * math.sin(a0), 0.03), (r1 * math.cos(a0), r1 * math.sin(a0), 0.03),
                 (r1 * math.cos(a1), r1 * math.sin(a1), 0.03), (r0 * math.cos(a1), r0 * math.sin(a1), 0.03)], "#3F4D33", hint=UP)
    for i in range(n * 2):
        a, rr = 2 * math.pi * (i + rng.uniform(0.1, 0.9)) / (n * 2), rng.uniform(r0 + 0.1, r1 - 0.1)
        cx, cy = rr * math.cos(a), rr * math.sin(a)
        F.cyl(mb, cx, cy, 0.03, 0.12, 0.09, 0.0, 3, STUBBLE[i % 3], rot=rng.uniform(0, 2), bottom=False)


def spot(mb, x, y, r, col, eye=None, sides=12):
    F.cyl(mb, x, y, 0.0, 0.085, r, r, sides, "#8E7F4C", top=col, bottom=False)
    if eye:
        F.cyl(mb, x, y, 0.085, 0.105, r * 0.55, r * 0.5, sides, eye, bottom=False)


def corner_straw(mb, seed):
    """Stalks blown flat over the corners outside the circle, each on its own height and slope."""
    rng = random.Random(seed)
    k = 0
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        for i in range(12):
            for _ in range(20):
                x, y = rng.uniform(7.2, HALF - 0.05), rng.uniform(7.2, HALF - 0.05)
                if math.hypot(x, y) > HALF + 0.5:
                    break
            a = math.atan2(sy * y, sx * x) + math.pi / 2 + rng.uniform(-0.7, 0.7)
            ln = rng.uniform(0.5, 1.2)
            ex, ey = sx * x + math.cos(a) * ln, sy * y + math.sin(a) * ln
            ex, ey = max(-HALF, min(HALF, ex)), max(-HALF, min(HALF, ey))
            nx, ny = -math.sin(a) * 0.09, math.cos(a) * 0.09
            z0, z1 = 0.01 + 0.004 * (k % 12), 0.06 + 0.005 * (k % 9)
            k += 1
            mb.face([(sx * x - nx, sy * y - ny, z0), (sx * x + nx, sy * y + ny, z0), (ex + nx, ey + ny, z1), (ex - nx, ey - ny, z1)], STRAW[i % 3], hint=UP)
    # the corners of the bounding square itself, one stalk tip on each, so the model fills its box
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        mb.face([(sx * HALF, sy * HALF, 0.012), (sx * (HALF - 0.5), sy * (HALF - 0.12), 0.05), (sx * (HALF - 0.12), sy * (HALF - 0.5), 0.05)], STRAW_D[0], hint=UP)


def circle_a(mb):
    # one wide swirl and one narrow one the other way: the "eye"
    swirl(mb, 0.02, 1.5, 10, 0.5, STRAW)
    stubble(mb, 1.65, 0.4, 16, 1)
    swirl(mb, 1.8, 6.1, 32, 0.55, STRAW)
    stubble(mb, 6.3, 0.5, 44, 2)
    swirl(mb, 6.5, HALF, 56, -0.34, [STRAW[0], STRAW_D[1], STRAW[1], STRAW_D[0]])
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        spot(mb, sx * 3.5, sy * 3.5, 1.45, STRAW_D[0], STRAW[0])
        spot(mb, sx * 8.0 * 0.707, sy * 8.0 * 0.707, 0.6, STRAW[1])
    corner_straw(mb, 5)


def circle_b(mb):
    # three narrow bands and a sun of spots on the axes: another clearing, known at a glance
    swirl(mb, 0.02, 0.9, 8, -0.6, STRAW)
    stubble(mb, 1.05, 0.3, 12, 3)
    swirl(mb, 1.2, 2.3, 20, -0.5, [STRAW[1], STRAW_D[0]])
    stubble(mb, 2.45, 0.3, 20, 4)
    swirl(mb, 2.6, 7.3, 36, 0.8, [STRAW[0], STRAW[2], STRAW_D[1]])
    stubble(mb, 7.5, 0.4, 52, 6)
    swirl(mb, 7.7, HALF, 56, 0.2, [STRAW_D[0], STRAW[1]])
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        spot(mb, sx * 3.5, sy * 3.5, 1.45, STRAW[2], STRAW_D[0])
    for x, y in ((6.0, 0.0), (-6.0, 0.0), (0.0, 6.0), (0.0, -6.0)):
        spot(mb, x, y, 0.8, STRAW_D[1])
    corner_straw(mb, 9)


# ---------------------------------------------------------------- the scarecrow: 5.4 x 2 x 6.2, looking to +Y
# Seen from straight above it is a broad hat and the cross of its arms, in colours that stand out of the corn.
def scarecrow(hat, band, scarf, coat, coat2, trousers, rag, crow_on_arm):
    def build(mb):
        # a heap of straw round the foot, the pole through everything
        F.revolve(mb, [(1.0, 0.0), (0.82, 0.32), (0.46, 0.64), (0.14, 0.8)], 10, [STRAW[0], STRAW[1], STRAW_D[1]])
        F.cyl(mb, 0, 0, 0.0, 5.0, 0.15, 0.11, 6, WOOD, bottom=False)
        F.beam(mb, (-2.45, 0, 4.36), (2.45, 0, 4.36), 0.14, WOOD_D)
        # stuffed trousers hanging from the coat, straw from their ends
        for s in (-1, 1):
            F.cyl(mb, s * 0.31, 0.02, 1.15, 2.5, 0.17, 0.22, 6, trousers, bottom=False, rot=0.2 * s)
            for k in range(4):
                a = 2 * math.pi * k / 4 + 0.4
                F.beam(mb, (s * 0.31, 0.02, 1.2), (s * 0.31 + 0.14 * math.cos(a), 0.02 + 0.14 * math.sin(a), 0.86), 0.05, STRAW[k % 3])
        # the coat: skirt, chest, shoulders; patches proud of its sides; straw from the hem
        F.cyl(mb, 0, 0, 2.15, 3.3, 0.68, 0.54, 8, coat, bottom=False, rot=0.39)
        F.cyl(mb, 0, 0, 3.3, 4.42, 0.54, 0.56, 8, coat, top=None, bottom=False, rot=0.39)
        F.cyl(mb, 0, 0, 4.42, 4.72, 0.56, 0.2, 8, coat2, bottom=False, rot=0.39)
        for x, z, w, h, col in ((0.16, 3.62, 0.17, 0.2, coat2), (-0.2, 2.74, 0.2, 0.18, rag)):
            mb.face([(x - w, 0.62, z - h), (x + w, 0.62, z - h), (x + w, 0.62, z + h), (x - w, 0.62, z + h)], col, hint=(0, 1, 0))
        for k in range(10):
            a = 2 * math.pi * (k + 0.5) / 10
            F.beam(mb, (0.6 * math.cos(a), 0.6 * math.sin(a), 2.22), (0.72 * math.cos(a), 0.72 * math.sin(a), 1.82), 0.06, STRAW[k % 3])
        # the sleeves along the bar, drooping, the cuffs a shade off, straw hands, rags hanging under them
        for s in (-1, 1):
            F.beam(mb, (s * 0.42, 0, 4.48), (s * 1.95, 0, 4.34), 0.42, coat2 if s > 0 else coat, 0.38)
            F.beam(mb, (s * 1.95, 0, 4.34), (s * 2.1, 0, 4.33), 0.5, coat2, 0.46)
            for k, (dy, dz) in enumerate(((0.0, 0.0), (0.14, 0.09), (-0.13, 0.08), (0.08, -0.12), (-0.09, -0.13))):
                F.beam(mb, (s * 2.05, dy * 0.4, 4.33 + dz * 0.4), (s * 2.7, dy * 1.5, 4.26 + dz * 1.7), 0.05, STRAW[k % 3])
            for k, (x0, x1, z0, y) in enumerate(((0.75, 0.98, 3.66, 0.05), (1.08, 1.27, 3.42, -0.05), (1.4, 1.62, 3.72, 0.0))):
                F.b2(mb, s * x0 if s > 0 else s * x1, s * x1 if s > 0 else s * x0, y - 0.015, y + 0.015, z0, 4.2, rag if k != 1 else coat2)
        # the scarf, the head of sack, its stitched face
        F.cyl(mb, 0, 0, 4.58, 4.82, 0.38, 0.33, 8, scarf, bottom=False)
        F.b2(mb, 0.1, 0.34, 0.33, 0.37, 3.92, 4.62, scarf)
        ellipsoid(mb, (0, 0, 5.12), (0.44, 0.42, 0.5), SACK, 5, 10)
        for s in (-1, 1):
            ellipsoid(mb, (s * 0.16, 0.37, 5.22), (0.075, 0.05, 0.075), DARK, 3, 6)
            F.beam(mb, (s * 0.02, 0.405, 4.96), (s * 0.2, 0.37, 5.01), 0.03, DARK)
        ellipsoid(mb, (0, 0.42, 5.1), (0.06, 0.05, 0.05), "#C66A3D", 3, 6)
        # the hat: a wide brim (a top-down mark), crown, band
        F.cyl(mb, 0, 0, 5.46, 5.56, 1.0, 0.96, 12, hat, top=hat, bcol="#6B5C33")
        F.cyl(mb, 0, 0, 5.56, 6.2, 0.5, 0.36, 10, hat, top=band if crow_on_arm else hat, bottom=False)
        F.cyl(mb, 0, 0, 5.56, 5.72, 0.53, 0.5, 10, band, bottom=False, top=band)
        if crow_on_arm:
            # a bold crow on its left arm
            ellipsoid(mb, (-1.25, 0.0, 4.74), (0.14, 0.26, 0.15), BLACK, 3, 7)
            ellipsoid(mb, (-1.25, 0.2, 4.9), (0.09, 0.1, 0.09), BLACK2, 3, 6)
            F.cyl(mb, -1.25, 0.32, 4.9, 4.92, 0.02, 0.0, 3, BEAK, bottom=False)
            F.beam(mb, (-1.25, 0.28, 4.895), (-1.25, 0.4, 4.885), 0.05, BEAK)
    return build


# ---------------------------------------------------------------- crows: 0.44 x 1.7 x 0.48 body, its wings apart (they flap by scale)
def crow(mb):
    ellipsoid(mb, (0, -0.05, 0), (0.25, 0.52, 0.23), BLACK, 3, 8)
    ellipsoid(mb, (0, 0.46, 0.09), (0.16, 0.2, 0.16), BLACK2, 3, 7)
    # beak to the front, tail to the back: both wedges
    tip, z = 0.85, 0.07
    for s in (-1, 1):
        mb.face([(s * 0.07, 0.6, z + 0.05), (0, tip, z), (s * 0.07, 0.6, z - 0.05)], BEAK, hint=(s, 0.3, 0))
    mb.face([(-0.07, 0.6, z + 0.05), (0.07, 0.6, z + 0.05), (0, tip, z)], BEAK, hint=(0, 0.3, 1))
    mb.face([(-0.07, 0.6, z - 0.05), (0, tip, z), (0.07, 0.6, z - 0.05)], BEAK, hint=(0, 0.3, -1))
    mb.face([(-0.12, -0.45, 0.04), (0.12, -0.45, 0.04), (0.2, -0.85, 0.0), (-0.2, -0.85, 0.0)], BLACK2, hint=UP)
    mb.face([(-0.12, -0.45, -0.06), (-0.2, -0.85, -0.02), (0.2, -0.85, -0.02), (0.12, -0.45, -0.06)], BLACK, hint=(0, 0, -1))
    # the top and bottom points that fill the box
    ellipsoid(mb, (0, -0.05, 0.05), (0.08, 0.2, 0.2), BLACK2, 3, 5)


def wing(mb):
    # both wings in one: roots low at x = +-0.15, tips up at +-1.2; a thin slab, feathers on the trailing edge
    T = 0.03
    sec = [(0.15, 0.0, 0.3, -0.26), (0.55, 0.14, 0.35, -0.3), (0.9, 0.32, 0.26, -0.35), (1.2, 0.5, 0.05, -0.2)]
    for s in (-1, 1):
        for k in range(len(sec) - 1):
            x0, z0, f0, b0 = sec[k]
            x1, z1, f1, b1 = sec[k + 1]
            hint_top = (-s * (z1 - z0), 0, x1 - x0)
            top = [(s * x0, f0, z0 + T), (s * x1, f1, z1 + T), (s * x1, b1, z1 + T), (s * x0, b0, z0 + T)]
            low = [(s * x0, f0, z0), (s * x1, f1, z1), (s * x1, b1, z1), (s * x0, b0, z0)]
            col = BLACK if k < 2 else BLACK2
            mb.face(top, col, hint=hint_top)
            mb.face(low, BLACK, hint=(s * (z1 - z0), 0, -(x1 - x0)))
            mb.face([top[0], top[1], low[1], low[0]], BLACK, hint=(0, 1, 0))
            mb.face([low[3], low[2], top[2], top[3]], BLACK, hint=(0, -1, 0))
        # a feather notch hanging behind
        x, z, _, b = sec[1]
        mb.face([(s * (x - 0.16), b, z - 0.05 + T), (s * (x + 0.16), b - 0.02, z + 0.05 + T), (s * x, b - 0.08, z + T)], BLACK2, hint=UP)


# ---------------------------------------------------------------- a crate of corn cobs: 2.4 x 2.4 x 1.64, left in a dead end
def crate(mb):
    R, r_in = 1.17, 1.12
    # the dark inside (2 cm clear of the slats), the heap lies on it
    F.b2(mb, -1.1, 1.1, -1.1, 1.1, 0.0, 1.08, WOOD_D, skip=("-z",))
    # slats with gaps, each side's slats on its own face; the end of a slat stops at the corner post
    for z0, z1 in ((0.05, 0.33), (0.41, 0.69), (0.77, 1.05)):
        for s in (-1, 1):
            xa, xb = sorted((s * r_in, s * R))
            F.b2(mb, xa, xb, -1.05, 1.05, z0, z1, WOOD_L if z0 > 0.5 else "#997040", skip=("+y", "-y"))
            F.b2(mb, -1.05, 1.05, xa, xb, z0 + 0.01, z1 - 0.01, "#997040" if z0 > 0.5 else WOOD_L, skip=("+x", "-x"))
    for sx in (-1, 1):
        for sy in (-1, 1):
            xa, xb = sorted((sx * 1.04, sx * 1.2))
            ya, yb = sorted((sy * 1.04, sy * 1.2))
            F.b2(mb, xa, xb, ya, yb, 0.0, 1.14, WOOD, skip=("-z",))
    rng = random.Random(14)
    for i in range(14):
        a, rr = rng.uniform(0, 2 * math.pi), 0.95 * math.sqrt(rng.random())
        x, y = rr * math.cos(a), rr * math.sin(a)
        z = 1.2 + (1.0 - rr) * 0.25 + rng.uniform(-0.03, 0.03)
        yaw, pitch = rng.uniform(0, math.pi), rng.uniform(-0.25, 0.25)
        cols = ["#FAD940", "#E6C35A", "#FAD940", "#DBB85C"]
        ellipsoid(mb, (x, y, z), (0.13, 0.4, 0.13), cols[i % 4], 3, 6, yaw, pitch)
        if i % 3 == 0:
            ellipsoid(mb, (x + 0.2 * math.sin(yaw), y - 0.2 * math.cos(yaw), z), (0.17, 0.28, 0.1), "#8FC35A", 2, 5, yaw, pitch)
    # the heap's crown: the model's top
    ellipsoid(mb, (0.05, -0.05, 1.5), (0.14, 0.42, 0.14), "#FAD940", 3, 6, 0.6, 0.1)
    ellipsoid(mb, (-0.25, 0.2, 1.46), (0.14, 0.4, 0.14), "#E6C35A", 3, 6, 2.2, -0.1)


PARTS = [
    ("MazeCornFieldCircle", circle_a, (19.6, 19.6, 0.12)),
    ("MazeCornFieldCircleB", circle_b, (19.6, 19.6, 0.12)),
    ("MazeCornFieldScarecrow", scarecrow("#E0B030", "#CC1F1A", "#CC1F1A", "#56603A", "#8A8458", "#2F5E9E", "#B83A3A", True), (5.4, 2.0, 6.2)),
    ("MazeCornFieldScarecrowBlue", scarecrow("#6B4A2E", "#E8E4D4", "#2A5FA8", "#2F5E9E", "#8FB4D9", "#963028", "#E8E4D4", False), (5.4, 2.0, 6.2)),
    ("MazeCornFieldCrow", crow, (0.44, 1.7, 0.48)),
    ("MazeCornFieldCrowWing", wing, (2.4, 0.73, 0.53)),
    ("MazeCornFieldCrate", crate, (2.4, 2.4, 1.64)),
]
TRI_MAX = {"MazeCornFieldCircle": 4000, "MazeCornFieldCircleB": 4000}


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
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 4
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "dims": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "tris": tris, "max": TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
