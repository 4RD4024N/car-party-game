# -*- coding: utf-8 -*-
# AKROBASI YARISI map "Aquapark Kaydiraklari" (docs/MapPlan.md 3.23.2): tube-slide rails, tiered pools, inflatables.
# Parts for the code-built track (Assets/_Game/Scripts/Runtime/Modes/Party/StuntAquaTrack.cs).
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/StuntAqua.py
# Out: Assets/_Game/Art/Resources/Party/StuntAqua*.fbx, ArtSource/Maps/StuntAqua.blend, ArtSource/Maps/_build/StuntAqua_report.json
# dims (X, Y, Z) = ArenaKit box (x, z, y). Blender +X = box +X and Blender +Y = box +Z once ArenaKit has turned the model.
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, beam = F.b2, F.cyl, F.beam

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "StuntAqua.blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "StuntAqua_report.json")

# ---- palette cells
BLUE, BLUE_D, BLUE_L = "2a5fa8", "1e2e52", "3a66c8"
SKY, TEAL, PALE = "3380bf", "58a6b8", "8cbfe6"
WATER = "79c3e8"
YEL, YEL_D, ORANGE = "fad940", "e0b030", "f28c26"
RED, WHITE, CREAM = "e63326", "f2f2ed", "e8e4d4"
TILE, TILE_D, CONC = "ededeb", "c8c7c0", "9a9a94"
SAND, SAND_D = "e6d3a8", "b89868"
BARK, BARK_D, LEAF, LEAF_D = "8a6a38", "6a4a28", "4f8f45", "2f6a32"
STEEL, IRON, INK = "b6bdc4", "4a4f57", "1f1f24"
GLASS, LAMP = "3b4f60", "ffe27a"


def ring_pts(cx, cy, r, n, rot=0.0):
    return [(cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]


def torus(mb, R, r, nu, nv, col_of, z0=0.0):
    """About Z, centred at z0. col_of(u) gives a segment's colour."""
    def pt(i, j):
        a, b = 2 * math.pi * i / nu, 2 * math.pi * j / nv
        return ((R + r * math.cos(b)) * math.cos(a), (R + r * math.cos(b)) * math.sin(a), z0 + r * math.sin(b))
    for i in range(nu):
        for j in range(nv):
            a0, a1 = 2 * math.pi * i / nu, 2 * math.pi * (i + 1) / nu
            b = 2 * math.pi * (j + 0.5) / nv
            am = (a0 + a1) / 2
            mb.face([pt(i, j), pt(i + 1, j), pt(i + 1, j + 1), pt(i, j + 1)], col_of(i),
                    hint=(math.cos(b) * math.cos(am), math.cos(b) * math.sin(am), math.sin(b)))


def blob(mb, c, rx, ry, rz, col, nu=10, nv=6, col_top=None):
    def pt(i, j):
        a, b = 2 * math.pi * i / nu, -math.pi / 2 + math.pi * j / nv
        return (c[0] + rx * math.cos(b) * math.cos(a), c[1] + ry * math.cos(b) * math.sin(a), c[2] + rz * math.sin(b))
    for i in range(nu):
        for j in range(nv):
            am, bm = 2 * math.pi * (i + 0.5) / nu, -math.pi / 2 + math.pi * (j + 0.5) / nv
            h = (math.cos(bm) * math.cos(am) / rx, math.cos(bm) * math.sin(am) / ry, math.sin(bm) / rz)
            q = [pt(i, j), pt(i + 1, j), pt(i + 1, j + 1), pt(i, j + 1)]
            if j == 0:
                q = [pt(i, 0), pt(i + 1, 1), pt(i, 1)]
            elif j == nv - 1:
                q = [pt(i, j), pt(i + 1, j), pt(i, nv)]
            mb.face(q, col_top if (col_top and j >= nv - 2) else col, hint=h)


def tube(mb, path, r, n, col_of, closed_ends=True):
    """A tube along a list of points (a fixed-ish frame from the path's tangent)."""
    from mathutils import Vector
    pts = [Vector(p) for p in path]
    rings = []
    for k, p in enumerate(pts):
        t = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
        s = Vector((0, 0, 1)).cross(t)
        s = s.normalized() if s.length > 1e-4 else Vector((1, 0, 0))
        u = t.cross(s).normalized()
        rings.append([p + s * (r * math.cos(2 * math.pi * i / n)) + u * (r * math.sin(2 * math.pi * i / n)) for i in range(n)])
    for k in range(len(pts) - 1):
        for i in range(n):
            j = (i + 1) % n
            mid = (rings[k][i] + rings[k][j] + rings[k + 1][i] + rings[k + 1][j]) / 4
            away = mid - (pts[k] + pts[k + 1]) / 2
            mb.face([tuple(rings[k][i]), tuple(rings[k][j]), tuple(rings[k + 1][j]), tuple(rings[k + 1][i])], col_of(k), hint=tuple(away))
    if closed_ends:
        for idx, sign in ((0, -1), (len(pts) - 1, 1)):
            t = (pts[min(idx + 1, len(pts) - 1)] - pts[max(idx - 1, 0)]).normalized() * sign
            mb.face([tuple(q) for q in rings[idx]], WHITE, hint=tuple(t))


def make_rail(mb):
    # 0.9 x 1.0 x 2.4: a flange clamped round the road's rail and its tube lip. z 0 is 0.7 under the road's top.
    b2(mb, -0.41, 0.41, -0.5, 0.5, 0.0, 2.1, BLUE, top=YEL)
    b2(mb, -0.3, 0.3, -0.34, 0.34, 2.08, 2.4, YEL, top=YEL_D, skip=("-z",))
    # Bolt heads on the outer face only (the inner one is against the road).
    for y in (-0.28, 0.28):
        for z in (0.55, 1.6):
            b2(mb, 0.4, 0.45, y - 0.08, y + 0.08, z - 0.08, z + 0.08, IRON, skip=("-x",))
    b2(mb, -0.45, -0.4, -0.3, 0.3, 1.45, 2.0, YEL, skip=("+x",))


def make_pool(mb):
    # 4 x 40 x 12: a stretch of pool wall. +X faces out of the pool, -X the water. z = 12 is the coping's top; the water is
    # at z = 10.5. Below z = 9 the inner side is under water.
    b2(mb, -1.8, 1.9, -20, 20, 0, 11.4, TILE, skip=("+y", "-y", "-z"))
    b2(mb, -1.84, 2.0, -20, 20, 11.3, 12, WHITE, top=TILE_D, skip=("+y", "-y"))
    # The tile bands on the outside, each standing a little prouder than the wall.
    b2(mb, 1.85, 1.95, -20, 20, 8.0, 10.6, SKY, skip=("+y", "-y", "-x"))
    b2(mb, 1.85, 1.98, -20, 20, 7.2, 7.9, YEL, skip=("+y", "-y", "-x"))
    b2(mb, 1.85, 1.92, -20, 20, 4.8, 7.0, BLUE, skip=("+y", "-y", "-x"))
    # Pilasters and their lamps.
    for y in (-14, 0, 14):
        b2(mb, 1.85, 1.995, y - 0.7, y + 0.7, 0.6, 10.9, TILE_D, skip=("-x",))
    # A ladder down the water side.
    for y in (9.0, 10.2):
        b2(mb, -2.0, -1.86, y - 0.06, y + 0.06, 8.5, 12.8, STEEL)
    for z in (9.4, 10.2, 11.0, 11.8):
        b2(mb, -1.98, -1.88, 9.06, 10.14, z - 0.05, z + 0.05, STEEL, skip=("+y", "-y"))


def make_water(mb):
    # 100 x 100 x 0.5: faceted water. Its middle plane at z = 0 of the box: the C# puts the box's centre on the surface.
    rnd = random.Random(23)
    n = 24
    step = 100.0 / n
    h = [[rnd.uniform(-0.25, 0.25) for _ in range(n + 1)] for _ in range(n + 1)]
    # Keep the two extremes exact, so it fits its box.
    h[3][3], h[9][9] = 0.25, -0.25
    cols = (WATER, WATER, WATER, PALE, TEAL)
    for i in range(n):
        for j in range(n):
            x0, x1, y0, y1 = -50 + i * step, -50 + (i + 1) * step, -50 + j * step, -50 + (j + 1) * step
            a = (x0, y0, h[i][j])
            b = (x1, y0, h[i + 1][j])
            c = (x1, y1, h[i + 1][j + 1])
            d = (x0, y1, h[i][j + 1])
            mb.face([a, b, c], cols[rnd.randrange(5)], hint=(0, 0, 1))
            mb.face([a, c, d], cols[rnd.randrange(5)], hint=(0, 0, 1))


def make_floatie(mb):
    # 5 x 5 x 1.3: a swim ring.
    torus(mb, 1.85, 0.65, 16, 8, lambda i: RED if i % 4 < 2 else WHITE)


def make_duck(mb):
    # 4.2 x 6.4 x 5.2: a rubber duck, its front to +Y; z 0 at its keel.
    blob(mb, (0, -0.5, 1.5), 2.0, 2.5, 1.5, YEL, 12, 6)
    blob(mb, (0, -2.5, 2.2), 0.8, 0.9, 1.0, YEL_D, 8, 4)
    blob(mb, (0, 1.05, 3.8), 1.3, 1.3, 1.4, YEL, 10, 6)
    blob(mb, (0, 2.6, 3.5), 0.75, 0.4, 0.28, ORANGE, 8, 4)
    for s in (-1, 1):
        blob(mb, (s * 0.95, 1.8, 4.3), 0.2, 0.2, 0.25, INK, 6, 4)
        blob(mb, (s * 1.8, -0.4, 1.9), 0.3, 1.2, 0.7, YEL_D, 6, 4)


def make_hoop(mb):
    # 19 x 2.5 x 19: a slide ring standing over the road; about the box's Z (Blender Y): the car drives through it.
    # Inner radius 8.3, outer 9.5.
    n = 28
    R0, R1, D = 8.3, 9.5, 1.25
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        c = YEL if (i // 2) % 2 == 0 else BLUE
        def p(r, a, y):
            return (r * math.cos(a), y, r * math.sin(a))
        am = (a0 + a1) / 2
        mb.face([p(R1, a0, -D), p(R1, a1, -D), p(R1, a1, D), p(R1, a0, D)], c, hint=(math.cos(am), 0, math.sin(am)))
        mb.face([p(R0, a0, -D), p(R0, a1, -D), p(R0, a1, D), p(R0, a0, D)], WHITE if (i // 2) % 2 == 0 else PALE, hint=(-math.cos(am), 0, -math.sin(am)))
        mb.face([p(R0, a0, D), p(R0, a1, D), p(R1, a1, D), p(R1, a0, D)], c, hint=(0, 1, 0))
        mb.face([p(R0, a0, -D), p(R0, a1, -D), p(R1, a1, -D), p(R1, a0, -D)], c, hint=(0, -1, 0))


def helix(R, turns, z_top, z_bot, per_turn=26):
    n = int(turns * per_turn)
    return [(R * math.cos(2 * math.pi * turns * k / n), R * math.sin(2 * math.pi * turns * k / n), z_top + (z_bot - z_top) * k / n) for k in range(n + 1)]


def make_slide(mb):
    # 32 x 32 x 44: a slide coiling down from a platform to the water (z = 0 at the water).
    R = 13.8
    path = helix(R, 2.25, 39.0, 2.2)
    tube(mb, path, 2.2, 8, lambda k: YEL if (k // 4) % 2 == 0 else BLUE)
    # Struts up from the water to the coil.
    for k in range(4):
        a = 2 * math.pi * (k + 0.1) / 4
        x, y = 15.4 * math.cos(a), 15.4 * math.sin(a)
        b2(mb, x - 0.45, x + 0.45, y - 0.45, y + 0.45, 0, 42.0, STEEL, top=IRON, bot=IRON)
    # The middle stair tower and the top deck.
    b2(mb, -2.5, 2.5, -2.5, 2.5, 0, 38.5, TILE_D, top=CONC)
    for z in range(4, 38, 6):
        b2(mb, -2.9, 2.9, -2.9, 2.9, z, z + 0.5, BLUE, skip=())
    # A bridge from the tower to the slide's mouth and the roof over it.
    b2(mb, 2.45, 13.6, -1.6, 1.6, 38.0, 38.44, SKY, top=WHITE)
    b2(mb, -4, 4, -4, 4, 38.4, 39.0, WHITE, top=CREAM)
    cyl(mb, 0, 0, 41.0, 44.0, 6.2, 0.3, 12, RED, top=WHITE, bottom=True, bcol=WHITE)
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        beam(mb, (3.4 * math.cos(a), 3.4 * math.sin(a), 39.0), (3.4 * math.cos(a), 3.4 * math.sin(a), 41.5), 0.26, STEEL)


def make_tower(mb):
    # 31 x 27 x 82: the park's tower behind the start line (its front, +Y, faces down the road); z = 0 at the ground.
    b2(mb, -11, 11, -9, 9, 0, 72, TILE, top=CONC, bot=CONC)
    for z, c in ((46, SKY), (52, YEL), (58, SKY), (64, BLUE)):
        b2(mb, -11.2, 11.2, -9.2, 9.2, z, z + 3.2, c, skip=())
    # Windows on the front, in rows.
    for z in (48.0, 54.0, 60.0):
        for x in (-7.5, -2.5, 2.5, 7.5):
            b2(mb, x - 1.5, x + 1.5, 9.1, 9.28, z + 0.2, z + 2.8, GLASS, skip=("-y",))
    # The deck at the top with its rail.
    b2(mb, -15, 15, -12, 12, 72, 73.2, WHITE, top=TILE_D)
    for x in (-14, -7, 0, 7, 14):
        for y in (-11.4, 11.4):
            b2(mb, x - 0.12, x + 0.12, y - 0.12, y + 0.12, 73.2, 74.8, STEEL, skip=("-z",))
    b2(mb, -14.4, 14.4, 11.28, 11.52, 74.8, 75.1, YEL, skip=())
    b2(mb, -14.4, 14.4, -11.52, -11.28, 74.8, 75.1, YEL, skip=())
    # Parasol roof on four poles.
    for sx in (-1, 1):
        for sy in (-1, 1):
            beam(mb, (sx * 8, sy * 7, 73.2), (sx * 8, sy * 7, 77.5), 0.34, STEEL)
    cyl(mb, 0, 0, 77.0, 82.0, 13.5, 0.4, 16, YEL, top=WHITE, bottom=True, bcol=WHITE)
    # The stair zigzagging up the left side.
    x0 = -11.0
    for k in range(9):
        z = 2 + k * 7.5
        y0, y1 = (-8, 8) if k % 2 == 0 else (8, -8)
        cx, w = (x0 - 1.2, 1.7) if k % 2 == 0 else (x0 - 1.15, 1.5)
        beam(mb, (cx, y0, z), (cx, y1, z + 7.5), w, BLUE, h=0.28)
    for k in range(10):
        z = 2 + k * 7.5
        y = -8 if k % 2 == 0 else 8
        b2(mb, x0 - 2.3, x0 - 0.1, y - 1.4, y + 1.4, z - 0.45, z - 0.05, STEEL, top=CONC)
    # Slide mouths at the back and side, coloured stubs.
    tube(mb, [(11, -3, 66), (13.8, -3, 64), (15.0, -3, 60.5)], 2.0 * 0.5, 8, lambda k: YEL)
    tube(mb, [(11, 4, 66), (13.8, 4, 64), (15.0, 4, 60.5)], 2.0 * 0.5, 8, lambda k: BLUE)


def make_spout(mb):
    # 22 x 22 x 46: the fountain standing in the funnel's eye; it turns. z = 0 at the water.
    cyl(mb, 0, 0, 0, 1.2, 11.0, 9.5, 16, WHITE, top=TILE_D, bottom=False)
    cyl(mb, 0, 0, 1.2, 30, 3.2, 2.0, 12, SKY, top=WHITE, bottom=False)
    for z in (6.0, 12.0, 18.0, 24.0):
        r = 3.2 + (2.0 - 3.2) * (z - 1.2) / 28.8
        cyl(mb, 0, 0, z, z + 1.2, r + 0.8, r + 0.7, 12, YEL, top=YEL_D)
    # Floaties riding on the arms.
    for k in range(3):
        a = 2 * math.pi * k / 3
        c, s = math.cos(a), math.sin(a)
        beam(mb, (2.4 * c, 2.4 * s, 22.0), (8.5 * c, 8.5 * s, 22.0), 0.5, STEEL)
        b2(mb, 8.2 * c - 0.7, 8.2 * c + 0.7, 8.2 * s - 0.7, 8.2 * s + 0.7, 20.6, 21.75, RED, top=WHITE)
    # The mushroom's cap, sheets of water falling off its edge.
    cyl(mb, 0, 0, 30, 32, 2.2, 9.0, 16, BLUE, top=None, bottom=False)
    cyl(mb, 0, 0, 32, 34, 9.0, 8.5, 16, YEL, top=None, bottom=False)
    cyl(mb, 0, 0, 34, 42, 8.5, 1.0, 16, RED, top=WHITE, bottom=False)
    # Bounds: the jet at the top (z = 46).
    cyl(mb, 0, 0, 42, 46, 0.8, 0.3, 8, WATER, top=WHITE, bottom=False)
    # Water curtain at the rim: thin, off to the outside of the cap.
    for k in range(16):
        a0, a1 = 2 * math.pi * k / 16, 2 * math.pi * (k + 0.55) / 16
        r = 9.6
        mb.face([(r * math.cos(a0), r * math.sin(a0), 16.0), (r * math.cos(a1), r * math.sin(a1), 16.0),
                 (r * math.cos(a1), r * math.sin(a1), 32.0), (r * math.cos(a0), r * math.sin(a0), 32.0)], WATER,
                hint=(math.cos(a0), math.sin(a0), 0))


def make_fall(mb):
    # 30 x 1.6 x 20: a waterfall down a pool wall. Its +Y faces out over the lower pool. Streams with stepped depth, foam at
    # the bottom (z = 0).
    n = 12
    for i in range(n):
        x0 = -15 + i * 30.0 / n
        x1 = x0 + 30.0 / n
        y1 = 0.05 + 0.12 * ((i * 7) % 4)
        c = WATER if i % 3 else PALE
        b2(mb, x0, x1, -0.8, y1, 0, 20, c, top=WHITE, skip=("-z", "-y"))
    rnd = random.Random(7)
    for i in range(7):
        x = -13 + i * 26.0 / 6
        blob(mb, (x, 0.3 + rnd.uniform(-0.06, 0.06), 0.65), 1.8, 0.42, 0.65, WHITE, 8, 3)
    # Its extreme on Y: a lip of water just before it goes over.
    b2(mb, -14, 14, 0.5, 0.8, 19.4, 19.9, WHITE)


def palm(mb, cx, cy, z0, H, lean=0.9, n=7):
    segs = 5
    prev = (cx, cy, z0)
    for k in range(segs):
        t = (k + 1) / segs
        p = (cx + lean * t * t, cy, z0 + H * t)
        beam(mb, prev, p, 0.62 - 0.2 * t, BARK if k % 2 == 0 else BARK_D)
        prev = p
    top = prev
    for k in range(n):
        a = 2 * math.pi * k / n
        c, s = math.cos(a), math.sin(a)
        L = H * 0.42
        mid = (top[0] + c * L * 0.5, top[1] + s * L * 0.5, top[2] + 0.5)
        tip = (top[0] + c * L, top[1] + s * L, top[2] - 1.5 - 0.5 * (k % 3))
        w = 1.0
        q0 = (mid[0] - s * w, mid[1] + c * w, mid[2] - 0.1)
        q1 = (mid[0] + s * w, mid[1] - c * w, mid[2] - 0.1)
        col = LEAF if k % 2 else LEAF_D
        mb.face([top, q0, mid], col, hint=(0, 0, 1))
        mb.face([top, mid, q1], col, hint=(0, 0, 1))
        mb.face([q0, tip, mid], col, hint=(0, 0, 1))
        mb.face([mid, tip, q1], col, hint=(0, 0, 1))


def parasol(mb, x, y, z0, R, c0, c1):
    beam(mb, (x, y, z0), (x, y, z0 + 3.6), 0.14, STEEL)
    n = 8
    for k in range(n):
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        am = (a0 + a1) / 2
        p0 = (x + R * math.cos(a0), y + R * math.sin(a0), z0 + 2.9)
        p1 = (x + R * math.cos(a1), y + R * math.sin(a1), z0 + 2.9)
        mb.face([p0, p1, (x, y, z0 + 3.9)], c0 if k % 2 else c1, hint=(math.cos(am), math.sin(am), 1))


def sunbed(mb, x, y, z0, c):
    b2(mb, x - 0.45, x + 0.45, y - 1.1, y + 1.1, z0 + 0.3, z0 + 0.42, c, top=WHITE)
    for sy in (-0.9, 0.9):
        b2(mb, x - 0.4, x + 0.4, y + sy - 0.05, y + sy + 0.05, z0, z0 + 0.3, STEEL, skip=("-z", "+z"))


def make_island(mb):
    # 34 x 33.5 x 14.3: a sand island with palms, parasols and sunbeds. z = 0 is 1 under the water; the sand's top z = 2.2.
    cyl(mb, 0, 0, 0, 1.4, 17.0, 15.6, 18, SAND_D, top=None, bottom=False)
    cyl(mb, 0, 0, 1.4, 2.2, 15.6, 11.6, 18, SAND, top=SAND, bottom=False)
    palm(mb, -6.5, 3.0, 2.0, 11.8, 1.0)
    palm(mb, -2.0, 7.0, 2.0, 9.0, -0.8)
    palm(mb, 5.5, 6.0, 2.0, 10.0, 0.6)
    parasol(mb, 2.5, -4.5, 2.2, 2.6, RED, WHITE)
    parasol(mb, -3.5, -5.0, 2.2, 2.6, BLUE, YEL)
    for x, y, c in ((0.0, -7.0, BLUE), (1.6, -7.0, RED), (-5.4, -7.5, YEL), (-3.8, -7.5, SKY)):
        sunbed(mb, x, y, 2.2, c)


def make_palm(mb):
    # 12 x 12.2 x 16: a palm on the park's lawn, its foot in a planter.
    cyl(mb, 0, 0, 0, 0.8, 1.1, 1.2, 10, TILE_D, top=SAND_D, bottom=False)
    palm(mb, 0, 0, 0.6, 14.9, 0.6, 7)


def make_sign(mb):
    # 48 x 3 x 18: the park's sign on two posts. Lettering is added in the C# on the -Y side (facing the coming cars).
    for sx in (-1, 1):
        b2(mb, sx * 17 - 0.7, sx * 17 + 0.7, -0.7, 0.7, 0, 6.2, YEL, top=YEL_D, bot=YEL_D)
    b2(mb, -24, 24, -0.6, 0.6, 6.0, 18, BLUE, top=YEL)
    # A frame set off the board on both sides, yellow.
    for y0, y1 in ((-1.5, -0.55), (0.55, 1.5)):
        b2(mb, -23.5, 23.5, y0, y1, 6.3, 7.1, YEL, skip=("+x", "-x"))
        b2(mb, -23.5, 23.5, y0, y1, 16.9, 17.7, YEL, skip=("+x", "-x"))
        for sx in (-1, 1):
            b2(mb, sx * 23 - 0.5, sx * 23 + 0.5, y0, y1, 7.12, 16.88, YEL, skip=("+z", "-z"))


PARTS = [
    ("StuntAquaRail", make_rail, (0.9, 1.0, 2.4), 120),
    ("StuntAquaPool", make_pool, (4.0, 40.0, 12.8), 400),
    ("StuntAquaWater", make_water, (100.0, 100.0, 0.5), 1300),
    ("StuntAquaFloatie", make_floatie, (5.0, 5.0, 1.3), 400),
    ("StuntAquaDuck", make_duck, (4.2, 6.4, 5.2), 700),
    ("StuntAquaHoop", make_hoop, (19.0, 2.5, 19.0), 300),
    ("StuntAquaSlide", make_slide, (32.0, 32.0, 44.0), 2000),
    ("StuntAquaTower", make_tower, (31.0, 27.0, 82.0), 1600),
    ("StuntAquaSpout", make_spout, (22.0, 22.0, 46.0), 900),
    ("StuntAquaFall", make_fall, (30.0, 1.6, 20.0), 900),
    ("StuntAquaIsland", make_island, (34.0, 33.5, 14.3), 1500),
    ("StuntAquaPalm", make_palm, (12.0, 12.2, 16.0), 300),
    ("StuntAquaSign", make_sign, (48.0, 3.0, 18.0), 300),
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
        x += dims[0] / 2 + 8
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    limits = {p[0]: p[3] for p in PARTS}
    bad = 0
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        off = max(abs(raw[i] - dims[i]) / max(dims[i], 1e-6) for i in range(3))
        flag_ = "" if off <= 0.03 and tris <= limits[key] and uv_ok else " <<<"
        bad += 1 if flag_ else 0
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "center": [round(v, 3) for v in rc], "tris": tris, "uv_in_cells": uv_ok})
        print("PART", key, "raw", [round(v, 2) for v in raw], "dims", dims, "tris", tris, "c", [round(v, 2) for v in rc], flag_, flush=True)
    print("PARTS_FLAGGED", bad, flush=True)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)


if __name__ == "__main__":
    main()
