# -*- coding: utf-8 -*-
# TronAurora.py - TRON: Aurora Tas Cemberi (kod arenasi parcalari, FBX)
# Calistir: blender -b --factory-startup --python ArtSource/Maps/_build/TronAurora.py
# Cikti:
#   Assets/_Game/Art/Resources/Party/TronAurora{Stone,Rune,Moor,Sky}.fbx
#   ArtSource/Maps/TronAurora.blend
#   ArtSource/Maps/_build/TronAurora_report.json
# Olculer (X, Y, Z) = Unity'de kutunun (x, z, y) boyutu. TronAuroraArena.cs bu olculeri sabit olarak kullanir:
#   Stone: 3 x 2 x 7, taban z=0.
#   Rune : tasin on/arka yuzune 8 cm onde parlayan isaretler; merkez z=3.6 tas yuksekliginde.
#   Moor : 640 x 640 x 40, z -6..34; oyun zemini z=0'da BIREBIR duz (izler 2B). Disi tepeler, tas duvar.
#   Sky  : 1180 x 1180 x 450, z -50..400; ufuk, yildizlar, ay, durgun aurora perdeleri. Parlak (unlit) cizilir.
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "Party", "_build")))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism, beam = F.b2, F.cyl, F.pprism, F.beam

OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Maps", "TronAurora.blend")
OUT_REPORT = os.path.join(HERE, "TronAurora_report.json")

# Palette cells (see the brief): dark moor, peat, heather, granite.
TURF = ["#2F3A27", "#35402F", "#3F4D33", "#2F3A27", "#35402F", "#4D5C2B"]
SEDGE = ["#4C4729", "#6B5C33"]
PEAT = ["#2B261F", "#403326"]
HEATHER = ["#40335A", "#5A4A7A"]
PATH = ["#5B5146", "#665C52", "#7D746A"]
GRANITE = ["#585C54", "#7C7F76", "#45454A", "#5B5146", "#665C52"]
WALLS = ["#585C54", "#45454A", "#5B5146", "#665C52", "#7D746A"]
BASE_MOSS = "#3F4D33"
LICHEN = ["#5E6B3C", "#8A8A4A"]


# ---------------------------------------------------------------- noise
def _hash(i, j, seed):
    n = (i * 374761393 + j * 668265263 + seed * 1274126177) & 0xFFFFFFFF
    n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((n ^ (n >> 16)) & 0xFFFF) / 65535.0


def vnoise(x, y, seed=1):
    i, j = math.floor(x), math.floor(y)
    fx, fy = x - i, y - j
    sx, sy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a = _hash(i, j, seed) + (_hash(i + 1, j, seed) - _hash(i, j, seed)) * sx
    b = _hash(i, j + 1, seed) + (_hash(i + 1, j + 1, seed) - _hash(i, j + 1, seed)) * sx
    return a + (b - a) * sy


def fbm(x, y, seed=1):
    return (vnoise(x, y, seed) * 0.6 + vnoise(x * 2.1, y * 2.1, seed + 1) * 0.28 + vnoise(x * 4.3, y * 4.3, seed + 2) * 0.12)


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- the stone
# (z, half width, half depth) of the monolith's rings: a plinth, then a taper; the top is a slanted, broken cap.
STONE_ROWS = [(0.0, 1.5, 1.0), (0.32, 1.5, 1.0), (0.42, 1.40, 0.93), (1.4, 1.36, 0.90), (2.8, 1.30, 0.85), (4.3, 1.20, 0.77),
              (5.7, 1.04, 0.65), (6.45, 0.80, 0.48)]


def front_y(z):
    """The half depth of the stone's flat front/back panel at height z (the runes ride it)."""
    for k in range(len(STONE_ROWS) - 1):
        z0, _, d0 = STONE_ROWS[k]
        z1, _, d1 = STONE_ROWS[k + 1]
        if z <= z1:
            return d0 + (d1 - d0) * (z - z0) / (z1 - z0)
    return STONE_ROWS[-1][2]


def part_stone(mb):
    rng = random.Random(41)
    rings = []
    for k, (z, hx, hy) in enumerate(STONE_ROWS):
        a = 0.6 * hx
        b = 0.55 * hy
        # The side corners break in by a few cm (above the plinth); the front and back panels stay true for the runes.
        j = [1.0 - (rng.random() * 0.07 if k >= 2 else 0.0) for _ in range(4)]
        tilt = 0.18 if k == len(STONE_ROWS) - 1 else 0.0  # the broken top leans
        zf = lambda x: z + tilt * x / max(hx, 0.01)
        rings.append([(-a, -hy, zf(-a)), (a, -hy, zf(a)), (hx * j[0], -b, zf(hx)), (hx * j[1], b, zf(hx)),
                      (a, hy, zf(a)), (-a, hy, zf(-a)), (-hx * j[2], b, zf(-hx)), (-hx * j[3], -b, zf(-hx))])
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(8):
            q = (i + 1) % 8
            front = i in (0, 4)
            if k <= 1:
                col = BASE_MOSS if k == 0 else "#45454A"
            elif front:
                col = GRANITE[0] if k % 2 else GRANITE[4]
            else:
                roll = rng.random()
                col = LICHEN[rng.randrange(2)] if roll < 0.14 else GRANITE[rng.randrange(len(GRANITE))]
            mb.face([r0[i], r0[q], r1[q], r1[i]], col, away=(0, 0, r0[i][2] + 0.5))
    # The cap: a shallow fan up to an off-centre peak at z = 7.
    apex = (0.14, 0.05, 7.0)
    top = rings[-1]
    for i in range(8):
        mb.face([top[i], top[(i + 1) % 8], apex], GRANITE[(i * 3) % 5], hint=(0, 0, 1))


# ---------------------------------------------------------------- the runes (a separate glowing mesh in game)
RUNE_Z0, RUNE_Z1 = 1.6, 5.6
RUNE_W = 0.16
FRONT_GLYPH = [((0.0, RUNE_Z0), (0.0, RUNE_Z1)), ((0.0, 3.5), (-0.46, 4.9)), ((0.0, 3.5), (0.46, 4.9))]    # Algiz
BACK_GLYPH = [((0.0, RUNE_Z0), (0.0, RUNE_Z1)), ((0.0, 5.0), (-0.46, 3.7)), ((0.0, 5.0), (0.46, 3.7))]     # Tiwaz


def rune_stroke(mb, a, b, side, level):
    dx, dz = b[0] - a[0], b[1] - a[1]
    length = math.hypot(dx, dz)
    nx, nz = -dz / length * RUNE_W / 2, dx / length * RUNE_W / 2
    # 8 cm proud of the panel, each stroke a further 1.5 cm: strokes crossing at a junction are never in one plane.
    off = 0.08 + level * 0.015
    pieces = max(1, int(math.ceil(length / 0.5)))
    for i in range(pieces):
        t0, t1 = i / pieces, (i + 1) / pieces
        p0 = (a[0] + dx * t0, a[1] + dz * t0)
        p1 = (a[0] + dx * t1, a[1] + dz * t1)
        c = [(p0[0] - nx, p0[1] - nz), (p1[0] - nx, p1[1] - nz), (p1[0] + nx, p1[1] + nz), (p0[0] + nx, p0[1] + nz)]
        mb.face([(x, side * (front_y(z) + off), z) for x, z in c], "#B5DFB5", hint=(0, side, 0))


def part_rune(mb):
    for side, glyph in ((-1, FRONT_GLYPH), (1, BACK_GLYPH)):
        for level, (a, b) in enumerate(glyph):
            rune_stroke(mb, a, b, side, level)


# ---------------------------------------------------------------- the moor: the floor
FLOOR_EDGE = 93.2      # the floor runs under the dry-stone wall (inner face at 92, the deadly edge starts at 90)
DISC = [3.0, 4.6, 12.0, 22.0, 32.0, 36.5, 39.0, 41.0, 43.5, 48.0]
OUT_T = [0.18, 0.38, 0.58, 0.78, 1.0]
SECTORS = 72           # 5 degrees: the square's corners (45 degrees) are vertices


def square_at(angle):
    c, s = math.cos(angle), math.sin(angle)
    r = FLOOR_EDGE / max(abs(c), abs(s))
    return r


def floor_verts():
    rng = random.Random(7)
    rows = []
    n_rows = len(DISC) + len(OUT_T)
    for row in range(n_rows):
        out = []
        for i in range(SECTORS):
            ang = 2 * math.pi * i / SECTORS
            if row < len(DISC):
                r = DISC[row]
            else:
                t = OUT_T[row - len(DISC)]
                r = 48.0 + (square_at(ang) - 48.0) * t
            # In the plane only, so the patches look grown, not ruled; the rim stays on the square, the ring path stays round.
            wild = 0.0 if row == n_rows - 1 or row <= 1 or 5 <= row <= 8 else 1.0
            ang2 = ang + wild * (rng.random() - 0.5) * math.radians(3.2)
            r2 = r + wild * (rng.random() - 0.5) * min(3.0, r * 0.1)
            if row == n_rows - 1:
                r2 = r
            out.append((r2 * math.cos(ang2), r2 * math.sin(ang2), 0.0))
        rows.append(out)
    return rows


def moor_floor(mb):
    rows = floor_verts()
    for i in range(SECTORS):   # the middle's flat slab
        q = (i + 1) % SECTORS
        mb.face([(0.0, 0.0, 0.0), rows[0][i], rows[0][q]], "#585C54" if i % 2 else "#45454A", hint=(0, 0, 1))
    rng = random.Random(19)
    for row in range(len(rows) - 1):
        for i in range(SECTORS):
            q = (i + 1) % SECTORS
            p = [rows[row][i], rows[row][q], rows[row + 1][q], rows[row + 1][i]]
            cx = sum(v[0] for v in p) / 4
            cy = sum(v[1] for v in p) / 4
            if row == 0:
                col = "#3A3A40" if i % 3 == 0 else "#45454A"
            elif 5 <= row <= 7:      # the stones' worn ring (r 36.5 .. 43.5), its crown the palest
                col = PATH[2] if row == 6 else PATH[i % 2]
            else:
                n = fbm(cx / 26.0, cy / 26.0, 5)
                h = fbm(cx / 34.0 + 9.0, cy / 34.0, 11)
                if h > 0.66:
                    col = HEATHER[rng.randrange(2)]
                elif n < 0.34:
                    col = PEAT[rng.randrange(2)]
                elif n > 0.67:
                    col = SEDGE[rng.randrange(2)]
                else:
                    col = TURF[rng.randrange(len(TURF))]
            mb.face(p, col, hint=(0, 0, 1))


# ---------------------------------------------------------------- the moor: the hills beyond the wall
HILL_TOP = 26.0
MOOR_HALF = 320.0
MOOR_BOTTOM = -6.0
MOOR_TOP = 34.0


def hill(x, y):
    d = max(abs(x), abs(y)) - FLOOR_EDGE
    if d <= 0.0:
        return 0.0
    n = fbm(x / 95.0 + 3.0, y / 95.0 - 7.0, 3)
    return min(HILL_TOP, smooth(0.0, 125.0, d) * (2.5 + 40.0 * n * n) + smooth(0.0, 14.0, d) * 0.5)


def moor_hills(mb):
    outs = [FLOOR_EDGE, 97.0, 103.0, 111.0, 121.0, 134.0, 150.0, 170.0, 195.0, 225.0, 260.0, 290.0, MOOR_HALF]
    inner = [-FLOOR_EDGE + 2 * FLOOR_EDGE * i / 12 for i in range(1, 12)]
    xs = [-v for v in reversed(outs)] + inner + outs
    ys = xs
    rng = random.Random(23)
    n = len(xs)
    for i in range(n - 1):
        for j in range(n - 1):
            x0, x1, y0, y1 = xs[i], xs[i + 1], ys[j], ys[j + 1]
            cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
            if abs(cx) < FLOOR_EDGE and abs(cy) < FLOOR_EDGE:
                continue
            h = hill(cx, cy)
            pick = fbm(cx / 40.0, cy / 40.0, 31)
            if h > 17.0 and pick > 0.5:
                col = "#5B5146"
            elif pick > 0.66:
                col = HEATHER[rng.randrange(2)]
            elif pick < 0.34:
                col = PEAT[rng.randrange(2)]
            else:
                col = TURF[rng.randrange(len(TURF))]
            # Two triangles, not a warped quad: nothing to guess at when it is triangulated.
            a = (x0, y0, hill(x0, y0))
            b = (x1, y0, hill(x1, y0))
            c = (x1, y1, hill(x1, y1))
            d = (x0, y1, hill(x0, y1))
            mb.face([a, b, c], col, hint=(0, 0, 1))
            mb.face([a, c, d], col, hint=(0, 0, 1))
    # The skirt under the far edge: the box's bottom.
    for k in range(n - 1):
        for s in (-1, 1):
            v0, v1 = xs[k], xs[k + 1]
            mb.face([(v0, s * MOOR_HALF, hill(v0, s * MOOR_HALF)), (v1, s * MOOR_HALF, hill(v1, s * MOOR_HALF)),
                     (v1, s * MOOR_HALF, MOOR_BOTTOM), (v0, s * MOOR_HALF, MOOR_BOTTOM)], "#2B261F", hint=(0, s, 0))
            mb.face([(s * MOOR_HALF, v0, hill(s * MOOR_HALF, v0)), (s * MOOR_HALF, v1, hill(s * MOOR_HALF, v1)),
                     (s * MOOR_HALF, v1, MOOR_BOTTOM), (s * MOOR_HALF, v0, MOOR_BOTTOM)], "#2B261F", hint=(s, 0, 0))


# ---------------------------------------------------------------- the moor: the dry-stone wall
WALL_IN, WALL_OUT = 92.0, 93.2
WALL_COPE = 2.7
WALL_LEN = 91.7        # each run ends inside a corner cairn (from 91.55), short of the next run's cope


def moor_wall(mb):
    rng = random.Random(61)
    courses = [(0.0, 0.9, 8.0), (0.9, 1.8, 6.0), (1.8, WALL_COPE, 7.0)]
    for side in range(4):
        # (u along the run, v across it from the middle): map to Blender x, y; normal is +/- the v axis.
        def P(u, v, z):
            if side == 0:
                return (u, v, z)
            if side == 1:
                return (v, -u, z)
            if side == 2:
                return (-u, -v, z)
            return (-v, u, z)
        N = {0: (0, 1, 0), 1: (1, 0, 0), 2: (0, -1, 0), 3: (-1, 0, 0)}[side]
        Nin = (-N[0], -N[1], 0)
        for z0, z1, step in courses:
            u = -WALL_LEN
            while u < WALL_LEN - 1e-6:
                u1 = min(WALL_LEN, u + step * (0.75 + rng.random() * 0.5))
                if WALL_LEN - u1 < 2.0:
                    u1 = WALL_LEN
                col_a = WALLS[rng.randrange(len(WALLS))]
                col_b = WALLS[rng.randrange(len(WALLS))]
                mb.face([P(u, WALL_IN, z0), P(u1, WALL_IN, z0), P(u1, WALL_IN, z1), P(u, WALL_IN, z1)], col_a, hint=Nin)
                mb.face([P(u, WALL_OUT, z0), P(u1, WALL_OUT, z0), P(u1, WALL_OUT, z1), P(u, WALL_OUT, z1)], col_b, hint=N)
                u = u1
        # The cope: rough slabs, a little wider than the wall, each its own height; a step between two slabs is one face.
        n = int(2 * WALL_LEN / 4.5)
        tops = [2.86 + rng.random() * 0.14 for _ in range(n)]
        tops[0] = tops[-1] = 3.0
        for i in range(n):
            u0 = -WALL_LEN + 2 * WALL_LEN * i / n
            u1 = -WALL_LEN + 2 * WALL_LEN * (i + 1) / n
            t = tops[i]
            col = WALLS[rng.randrange(len(WALLS))]
            a, b = WALL_IN - 0.15, WALL_OUT + 0.15
            mb.face([P(u0, a, t), P(u1, a, t), P(u1, b, t), P(u0, b, t)], col, hint=(0, 0, 1))
            mb.face([P(u0, a, WALL_COPE), P(u1, a, WALL_COPE), P(u1, a, t), P(u0, a, t)], "#45454A", hint=Nin)
            mb.face([P(u0, b, WALL_COPE), P(u1, b, WALL_COPE), P(u1, b, t), P(u0, b, t)], "#45454A", hint=N)
            if i + 1 < n and abs(tops[i + 1] - t) > 1e-4:
                lo, hi = min(t, tops[i + 1]), max(t, tops[i + 1])
                along = (P(1, 0, 0)[0] - P(0, 0, 0)[0], P(1, 0, 0)[1] - P(0, 0, 0)[1], 0)
                sign = 1 if t > tops[i + 1] else -1
                mb.face([P(u1, a, lo), P(u1, b, lo), P(u1, b, hi), P(u1, a, hi)], "#45454A", hint=(along[0] * sign, along[1] * sign, 0))
    # A cairn at each corner swallows the ends of the runs.
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * 92.8, sy * 92.8
            pts = [(cx - 1.25, cy - 1.25), (cx + 1.25, cy - 1.25), (cx + 1.25, cy + 1.25), (cx - 1.25, cy + 1.25)]
            pprism(mb, pts, 0.0, 3.3, "#585C54", top="#45454A", bottom=False)
            rot = [(cx - 0.8, cy), (cx, cy - 0.8), (cx + 0.8, cy), (cx, cy + 0.8)]
            pprism(mb, rot, 3.3 - 0.04, 4.1, "#7C7F76", top="#585C54", bottom=False)


# ---------------------------------------------------------------- the moor: what stands on the hills
def block(mb, x, y, hw, hd, yaw, z0, z1, col, top=None):
    c, s = math.cos(yaw), math.sin(yaw)
    pts = [(x + c * u - s * v, y + s * u + c * v) for u, v in ((-hw, -hd), (hw, -hd), (hw, hd), (-hw, hd))]
    pprism(mb, pts, z0, z1, col, top=top or col, bottom=False)


def tor(mb, x, y, rng, top_at=None):
    """A granite tor: a stack of weathered blocks, each turned from the one below."""
    z = hill(x, y) - 0.7
    levels = 4
    want = top_at if top_at is not None else z + 3.0 + rng.random() * 3.0
    dz = (want - z) / levels
    for i in range(levels):
        w = (levels - i) * 1.5 + rng.random()
        # Each block a little into the next, the last ending exactly at the top wanted.
        block(mb, x + rng.random() - 0.5, y + rng.random() - 0.5, w, w * (0.6 + rng.random() * 0.3), rng.random() * 3.0, z, z + dz + (0.05 if i < levels - 1 else 0.0),
              GRANITE[rng.randrange(len(GRANITE))])
        z += dz


def outlier(mb, x, y, rng):
    z = hill(x, y) - 0.5
    block(mb, x, y, 0.9, 0.55, rng.random() * 3.14, z, z + 3.2, "#585C54", top="#45454A")
    block(mb, x, y, 0.55, 0.32, rng.random() * 3.14, z + 3.2 - 0.03, z + 4.6, "#665C52")


def thorn(mb, x, y, rng):
    """A thorn tree bent by the wind: all of them lean the same way."""
    z = hill(x, y) - 0.3
    lean = (1.8, 0.7)
    p0 = (x, y, z)
    p1 = (x + lean[0] * 0.5, y + lean[1] * 0.5, z + 2.1)
    p2 = (x + lean[0] * 1.3, y + lean[1] * 1.3, z + 3.4)
    beam(mb, p0, p1, 0.34, "#38261A")
    beam(mb, p1, p2, 0.24, "#38261A")
    for k, (r, zz) in enumerate(((1.7, 3.0), (1.25, 3.75), (0.7, 4.4))):
        cx = p2[0] + k * 0.35
        cy = p2[1] + k * 0.1
        cyl(mb, cx, cy, z + zz - 0.25, z + zz + 0.45, r, r * 0.55, 6, "#2F4A2B" if k % 2 else "#3B5A35", top="#2F4A2B", rot=k * 0.6)


def tussock(mb, x, y, rng, col):
    z = hill(x, y) - 0.1
    r = 0.9 + rng.random() * 1.2
    cyl(mb, x, y, z, z + 0.5 + rng.random() * 0.5, r, r * 0.45, 5, col, top=col, rot=rng.random() * 2, bottom=False)


def peat_stack(mb, x, y, rng):
    z = hill(x, y) - 0.1
    for i in range(3):
        block(mb, x, y, 1.6 - i * 0.4, 0.7 - i * 0.12, 0.3 + i * 0.35, z + i * 0.42, z + (i + 1) * 0.42 + 0.03, PEAT[i % 2])


def abbey(mb, x, y):
    """A ruined chapel on the skyline: a gable, a broken arch, a stump of tower."""
    z = hill(x, y) - 1.0
    stone = "#45454A"
    b2(mb, x - 7.0, x - 5.5, y - 12.0, y + 12.5, z, z + 9.0, stone, top="#585C54", skip=("-z",))
    b2(mb, x + 5.5, x + 7.0, y - 12.0, y + 3.0, z, z + 6.5, stone, top="#585C54", skip=("-z",))
    b2(mb, x - 7.3, x + 7.3, y + 12.0, y + 13.6, z, z + 8.5, "#585C54", top="#45454A", skip=("-z",))
    mb.face([(x - 7.3, y + 12.0, z + 8.5), (x + 7.3, y + 12.0, z + 8.5), (x, y + 12.0, z + 14.6)], "#585C54", hint=(0, -1, 0))
    mb.face([(x - 7.3, y + 13.6, z + 8.5), (x + 7.3, y + 13.6, z + 8.5), (x, y + 13.6, z + 14.6)], "#45454A", hint=(0, 1, 0))
    mb.face([(x - 7.3, y + 12.0, z + 8.5), (x, y + 12.0, z + 14.6), (x, y + 13.6, z + 14.6), (x - 7.3, y + 13.6, z + 8.5)], "#45454A", away=(x, y + 12.8, z))
    mb.face([(x + 7.3, y + 12.0, z + 8.5), (x, y + 12.0, z + 14.6), (x, y + 13.6, z + 14.6), (x + 7.3, y + 13.6, z + 8.5)], "#45454A", away=(x, y + 12.8, z))
    block(mb, x + 8.0, y - 13.0, 2.6, 2.6, 0.0, z, z + 11.5, "#585C54", top="#45454A")


def moor_props(mb):
    rng = random.Random(77)

    def far(minimum=9.0, limit=300.0):
        while True:
            x, y = rng.uniform(-limit, limit), rng.uniform(-limit, limit)
            if max(abs(x), abs(y)) - FLOOR_EDGE >= minimum:
                return x, y

    for _ in range(16):
        x, y = far(30.0)
        tor(mb, x, y, rng)
    # The highest thing on the moor, its top exactly the box's: 34.
    tor(mb, -240.0, 250.0, rng, top_at=MOOR_TOP)
    for _ in range(9):
        x, y = far(14.0, 200.0)
        outlier(mb, x, y, rng)
    for _ in range(14):
        x, y = far(8.0, 240.0)
        thorn(mb, x, y, rng)
    for _ in range(46):
        x, y = far(4.0, 170.0)
        tussock(mb, x, y, rng, [HEATHER[0], HEATHER[1], SEDGE[1], "#2F4A2B", "#4C4729"][rng.randrange(5)])
    for _ in range(6):
        x, y = far(6.0, 130.0)
        peat_stack(mb, x, y, rng)
    abbey(mb, 60.0, 190.0)


def part_moor(mb):
    moor_floor(mb)
    moor_hills(mb)
    moor_wall(mb)
    moor_props(mb)


# ---------------------------------------------------------------- the sky
SKY_R = 590.0
SKY_BOTTOM = -50.0
SKY_TOP = 400.0
MOON_AZ = math.radians(62.0)


def sky_point(az, el, r=570.0, zr=SKY_TOP):
    return (r * math.cos(el) * math.cos(az), r * math.cos(el) * math.sin(az), zr * math.sin(el))


def inward_quad(mb, p, size, col, spin=0.0):
    """A small quad at p, square on to the middle of the arena."""
    from mathutils import Vector
    n = -Vector(p).normalized()
    u = n.cross(Vector((0, 0, 1)))
    if u.length < 1e-3:
        u = Vector((1, 0, 0))
    u.normalize()
    v = u.cross(n).normalized()
    c, s = math.cos(spin), math.sin(spin)
    a = u * c + v * s
    b = v * c - u * s
    P = Vector(p)
    mb.face([tuple(P + a * size), tuple(P + b * size), tuple(P - a * size), tuple(P - b * size)], col, hint=tuple(n))


def part_sky(mb):
    rng = random.Random(101)
    # The far fells: two rings of jagged black, the nearer one lower. Open at the back, seen from inside only.
    for r, base, spread, cols in ((SKY_R, 44.0, 44.0, ("#172438", "#16223A")), (SKY_R - 60.0, 18.0, 30.0, ("#121214", "#18181A"))):
        n = 72
        peaks = [base + rng.random() * spread for _ in range(n)]
        for i in range(n):
            q = (i + 1) % n
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * q / n
            x0, y0 = r * math.cos(a0), r * math.sin(a0)
            x1, y1 = r * math.cos(a1), r * math.sin(a1)
            mb.face([(x0, y0, SKY_BOTTOM), (x1, y1, SKY_BOTTOM), (x1, y1, peaks[q]), (x0, y0, peaks[i])], cols[i % 2], away=(x0 * 2, y0 * 2, 0))
    # Still curtains, far behind the moving ones the code draws: rows of palette green dying into the night.
    rows = [(0.0, "#8FC35A"), (22.0, "#4AA58E"), (56.0, "#2F6A32"), (104.0, "#1A5C28"), (168.0, "#172438")]
    for start, span in ((95.0, 70.0), (178.0, 58.0), (250.0, 64.0), (322.0, 52.0)):
        cols_n = int(span / 3.4)
        r = 505.0
        tops = [150.0 + 60.0 * vnoise(k * 0.55, start, 9) for k in range(cols_n + 1)]
        lows = [92.0 + 30.0 * vnoise(k * 0.3, start + 3, 4) for k in range(cols_n + 1)]
        for k in range(cols_n):
            a0 = math.radians(start + span * k / cols_n)
            a1 = math.radians(start + span * (k + 1) / cols_n)
            wob = lambda a: r + 16.0 * math.sin(a * 11.0 + start)
            for j in range(len(rows)):
                h0 = rows[j][0]
                f0 = min(1.0, h0 / rows[-1][0])
                z00 = lows[k] + tops[k] * f0
                z01 = lows[k + 1] + tops[k + 1] * f0
                if j + 1 < len(rows):
                    f1 = rows[j + 1][0] / rows[-1][0]
                else:
                    f1 = 1.28
                z10 = lows[k] + tops[k] * f1
                z11 = lows[k + 1] + tops[k + 1] * f1
                z10, z11 = min(z10, 372.0), min(z11, 372.0)
                r0, r1 = wob(a0), wob(a1)
                mb.face([(r0 * math.cos(a0), r0 * math.sin(a0), z00), (r1 * math.cos(a1), r1 * math.sin(a1), z01),
                         (r1 * math.cos(a1), r1 * math.sin(a1), z11), (r0 * math.cos(a0), r0 * math.sin(a0), z10)],
                        rows[j][1], away=(r0 * 2 * math.cos(a0), r0 * 2 * math.sin(a0), z00))
    # The stars, on a flattened dome behind it all; the highest is the box's top.
    for _ in range(290):
        az = rng.random() * 2 * math.pi
        el = math.asin(0.16 + rng.random() * 0.8)
        if abs((az - MOON_AZ + math.pi) % (2 * math.pi) - math.pi) < math.radians(9) and abs(math.degrees(el) - 38.0) < 11.0:
            continue
        p = sky_point(az, el)
        inward_quad(mb, p, 1.3 + rng.random() ** 3 * 2.4, ["#FFF2BF", "#F2F2ED", "#BFF3FF", "#D2FCFF"][rng.randrange(4)], rng.random() * 3)
    inward_quad(mb, (0.0, 0.0, SKY_TOP), 2.0, "#FFF2BF", 0.4)
    # The moon, with its seas a little in front of the disc.
    from mathutils import Vector
    m = Vector(sky_point(MOON_AZ, math.radians(38.0)))
    n = -m.normalized()
    u = n.cross(Vector((0, 0, 1))).normalized()
    v = u.cross(n).normalized()

    def disc(center, radius, col, sides):
        pts = [tuple(center + u * radius * math.cos(2 * math.pi * i / sides) + v * radius * math.sin(2 * math.pi * i / sides)) for i in range(sides)]
        for i in range(sides):
            mb.face([tuple(center), pts[i], pts[(i + 1) % sides]], col, hint=tuple(n))

    disc(m, 27.0, "#F0ECE0", 18)
    for ox, oy, rad in ((-9.0, 6.0, 8.0), (8.0, 10.0, 5.0), (5.0, -8.0, 10.0), (-11.0, -11.0, 4.0)):
        disc(m + n * 0.8 + u * ox + v * oy, rad, "#CFC8B6", 9)


# ---------------------------------------------------------------- main
PARTS = [
    ("TronAuroraStone", part_stone, (3.0, 2.0, 7.0), 400),
    ("TronAuroraRune", part_rune, None, 200),
    ("TronAuroraMoor", part_moor, (640.0, 640.0, 40.0), 12000),
    ("TronAuroraSky", part_sky, (1180.0, 1180.0, 450.0), 4000),
]


def main():
    A.new_scene()
    objs, tri_max = [], {}
    for key, fn, dims, tmax in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        if dims is None:  # the runes keep their true size: their box is whatever they came to
            mn = [min(v.co[i] for v in ob.data.vertices) for i in range(3)]
            mx = [max(v.co[i] for v in ob.data.vertices) for i in range(3)]
            dims = tuple(mx[i] - mn[i] for i in range(3))
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
        tri_max[key] = tmax
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": [round(v, 4) for v in dims], "raw": [round(v, 3) for v in raw], "raw_centre": [round(v, 3) for v in rc],
                    "raw_dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)],
                    "tris": tris, "tris_ok": tris <= tri_max[key], "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    for e in rep:
        print("PART", e["key"], e["raw"], e["raw_centre"], e["raw_dev_pct"], e["tris"], e["tris_ok"], e["uv_in_cells"])


if __name__ == "__main__":
    main()
