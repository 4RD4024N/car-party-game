# -*- coding: utf-8 -*-
# KingDesertWadi.py - KRAL ARABASI: Cöl Kalesi, the wadi layout's parts. All numbers from KingDesertWadiLayout.py.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/KingDesertWadi.py
# Out: Assets/_Game/Art/Resources/Party/KingDesertWadi*.fbx, ArtSource/Maps/KingDesertWadi.blend, _build/KingDesertWadi_report.json
# Sizes (X, Y, Z) = Unity box (x, z, y); Blender +X = Unity +x, Blender +Y = Unity +z (ArenaKit.Dress turns them so).
#   Floor : 124 x 174 x 2.07, z -2 .. .07: exactly the collider's surface (the same rows), overlays a few cm over it.
#   Bank  : 1.9 x 6.4 x 1.97: rock on the bank's face, +X to the bed; no back, no bottom.
#   Bridge: 8.7 x 31 x 3.1, z -.7 .. 2.4; Y along its axis; deck top 1.5, the feet at Y +-15.5 meet the field.
#   Rock  : 2.8 x 2.2 x 2.6. Marker: 1 x 1 x 3. Dunes: 1100 x 1100 x 120, z -30 .. 90 (the world round the courtyard).
#   Vulture: 3.4 x 1.4 x .54 (+Y its head). Devil: 3 x 3 x 8. Flag*: .312 x 1.748 x 2.7 (the pole at X 0, Y 0; box centre .006, .826, 1.35).
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "Party", "_build")))
import build_bomb_factory as F  # noqa: E402
import KingDesertWadiLayout as L  # noqa: E402

A = F.A
b2, cyl, pprism, beam = F.b2, F.cyl, F.pprism, F.beam

OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Maps", "KingDesertWadi.blend")
OUT_REPORT = os.path.join(HERE, "KingDesertWadi_report.json")

SAND = "#E6D3A8"
SAND_PALE = "#EBDDBE"
SAND_WARM = ["#BE9C70", "#B89868"]
ADOBE = "#D9C79E"
ADOBE_D = "#B5A784"
COBBLE = ["#BDB5A2", "#B5AD98", "#A89F8C"]
ROAD = "#A8845A"
ROAD_RUT = "#8A6E48"
BED = ["#8C806B", "#A8845A", "#8A6E48", "#8C7F6B", "#8C806B"]
ROCK = ["#8D8478", "#7D746A", "#665C52", "#9E9C94", "#5B5146"]
STRATA = ["#8A6A44", "#7D746A", "#8D8478", "#66543D"]
RAMP_A, RAMP_B = "#B08A5A", "#8A6A44"
MUD = "#5C452E"
WATER = "#79C3E8"
GRASS_DRY, GRASS = "#C8D88A", "#6FA84A"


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
    return vnoise(x, y, seed) * 0.6 + vnoise(x * 2.1, y * 2.1, seed + 1) * 0.28 + vnoise(x * 4.3, y * 4.3, seed + 2) * 0.12


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- the floor
LAND_COLS = 14
OUTER_ROWS = 12


def land_colour(x, z):
    if abs(x) < 19.25 and abs(z) > 62.75:  # the castle's yard: cobbles
        return COBBLE[(int(math.floor(x / 3.0)) + int(math.floor(z / 3.0))) % 3]
    if abs(x) < 7.0 and 62.0 >= abs(z) > 60.5:
        return COBBLE[2]
    n = fbm(x / 13.0, z / 21.0, 5)
    ripple = vnoise(x / 3.0 + z / 7.0, z / 11.0, 8)
    if n > 0.66:
        return SAND_WARM[0] if ripple > 0.5 else SAND_WARM[1]
    if n < 0.34:
        return SAND_PALE
    return ADOBE if ripple > 0.74 else SAND


def tri2(mb, a, b, c, d, col):
    """The quad a b c d (counter-clockwise from above), split a-c as the collider is."""
    mb.face([a, b, c], col, hint=(0, 0, 1))
    mb.face([a, c, d], col, hint=(0, 0, 1))


def strip(mb, x0a, x0b, y0a, y0b, z0, x1a, x1b, y1a, y1b, z1, n, colour):
    """A band across the rows: from (x0a, y0a) to (x0b, y0b) on row z0, the same on row z1; n columns, colour(i, cx, cz)."""
    for i in range(n):
        t0, t1 = i / n, (i + 1) / n
        p = [(x0a + (x0b - x0a) * t0, z0, y0a + (y0b - y0a) * t0), (x0a + (x0b - x0a) * t1, z0, y0a + (y0b - y0a) * t1),
             (x1a + (x1b - x1a) * t1, z1, y1a + (y1b - y1a) * t1), (x1a + (x1b - x1a) * t0, z1, y1a + (y1b - y1a) * t0)]
        cx = sum(q[0] for q in p) / 4
        cz = sum(q[1] for q in p) / 4
        tri2(mb, p[0], p[1], p[2], p[3], colour(i, cx, cz))


def art_rows():
    out = []
    for k in range(len(L.ROWS) - 1):
        a, b = L.ROWS[k], L.ROWS[k + 1]
        out.append(a)
        if b[0] - a[0] > 10.0:
            for i in range(1, OUTER_ROWS):
                t = i / OUTER_ROWS
                out.append(tuple(a[j] + (b[j] - a[j]) * t for j in range(6)))
    out.append(L.ROWS[-1])
    return out


def floor_ground(mb):
    rows = art_rows()
    fx = L.FLOOR_X
    for k in range(len(rows) - 1):
        z0, a1, a2, a3, a4, ay = rows[k]
        z1, b1, b2_, b3, b4, by = rows[k + 1]
        land = lambda i, cx, cz: land_colour(cx, cz)
        strip(mb, -fx, a1, 0, 0, z0, -fx, b1, 0, 0, z1, LAND_COLS, land)
        strip(mb, a4, fx, 0, 0, z0, b4, fx, 0, 0, z1, LAND_COLS, land)
        if ay > -1e-6 and by > -1e-6:  # past the head: only field
            strip(mb, a1, a4, 0, 0, z0, b1, b4, 0, 0, z1, 6, land)
            continue
        zm = (z0 + z1) / 2
        head = ay > -L.DEPTH + 1e-6 or by > -L.DEPTH + 1e-6

        def bed(i, cx, cz):
            if head:
                return RAMP_A if k % 2 else RAMP_B
            n = fbm(cx / 5.0, cz / 5.0, 21)
            return BED[min(4, int(n * 5))]

        strip(mb, a2, a3, ay, ay, z0, b2_, b3, by, by, z1, 4, bed)

        def rock(i, cx, cz):
            return STRATA[(i + int(abs(cz) / 6.0)) % len(STRATA)]

        ramp_right = L.RAMP_Z[0] - 1e-6 <= z0 and z1 <= L.RAMP_Z[1] + 1e-6
        ramp_left = L.RAMP_Z[0] - 1e-6 <= -z1 and -z0 <= L.RAMP_Z[1] + 1e-6
        stripes = lambda i, cx, cz: RAMP_A if i % 2 else RAMP_B
        strip(mb, a1, a2, 0, ay, z0, b1, b2_, 0, by, z1, 6 if ramp_left else 2, stripes if ramp_left else rock)
        strip(mb, a3, a4, ay, 0, z0, b3, b4, by, 0, z1, 6 if ramp_right else 2, stripes if ramp_right else rock)


def lay(mb, points, y, col):
    """A flat convex patch at y over the ground."""
    mid = (sum(p[0] for p in points) / len(points), sum(p[1] for p in points) / len(points), y)
    for i in range(len(points)):
        p, q = points[i], points[(i + 1) % len(points)]
        mb.face([mid, (p[0], p[1], y), (q[0], q[1], y)], col, hint=(0, 0, 1))


def blob(cx, cy, r, seed, n=12):
    rng = random.Random(seed)
    return [(cx + r * (0.8 + rng.random() * 0.3) * math.cos(2 * math.pi * i / n), cy + r * (0.8 + rng.random() * 0.3) * math.sin(2 * math.pi * i / n)) for i in range(n)]


def ribbon(mb, pts, width, y, col, rut):
    """A road along the points, its middle a rut colour. Checked to lie on the flat field."""
    left, right = [], []
    for i, p in enumerate(pts):
        a = pts[max(i - 1, 0)]
        b = pts[min(i + 1, len(pts) - 1)]
        dx, dz = b[0] - a[0], b[1] - a[1]
        n = math.hypot(dx, dz)
        nx, nz = -dz / n, dx / n
        if not L.land_clear(p[0], p[1], width / 2):
            raise RuntimeError("road point off the field: %s" % (p,))
        left.append((p[0] + nx * width / 2, p[1] + nz * width / 2))
        right.append((p[0] - nx * width / 2, p[1] - nz * width / 2))
    for i in range(len(pts) - 1):
        a, b, c, d = right[i], right[i + 1], left[i + 1], left[i]
        mb.face([(a[0], a[1], y), (b[0], b[1], y), (c[0], c[1], y)], col, hint=(0, 0, 1))
        mb.face([(a[0], a[1], y), (c[0], c[1], y), (d[0], d[1], y)], col, hint=(0, 0, 1))
        ma = ((a[0] * 0.7 + d[0] * 0.3), (a[1] * 0.7 + d[1] * 0.3))
        mb_ = ((b[0] * 0.7 + c[0] * 0.3), (b[1] * 0.7 + c[1] * 0.3))
        mc = ((b[0] * 0.3 + c[0] * 0.7), (b[1] * 0.3 + c[1] * 0.7))
        md = ((a[0] * 0.3 + d[0] * 0.7), (a[1] * 0.3 + d[1] * 0.7))
        yy = y + 0.008
        mb.face([(ma[0], ma[1], yy), (mb_[0], mb_[1], yy), (mc[0], mc[1], yy)], rut, hint=(0, 0, 1))
        mb.face([(ma[0], ma[1], yy), (mc[0], mc[1], yy), (md[0], md[1], yy)], rut, hint=(0, 0, 1))


def floor_overlays(mb):
    for s in (1, -1):
        m = lambda pts: [(s * x, s * z) for x, z in pts]
        # Ladder: roads .02 / .032 / .044 (each with its rut 8 mm up), oasis .055 / .0625, pool .07, bed puddles a little over the bed.
        ribbon(mb, m([(0.0, 62.0), (0.0, 55.0), (0.0, 48.5)]), 7.0, 0.02, ROAD, ROAD_RUT)
        foot = (-L.U[0] * 15.6, -L.U[1] * 15.6)
        ribbon(mb, m([foot, (-14.0, 19.0), (-15.0, 28.0), (-12.5, 42.0), (-5.0, 52.0)]), 5.5, 0.032, ROAD, ROAD_RUT)
        ribbon(mb, m([(40.0, 20.0), (46.0, 23.0), (47.0, 38.0), (37.0, 53.0), (22.0, 56.0)]), 6.0, 0.044, ROAD, ROAD_RUT)
        wx, wz = L.WELLS[0]
        lay(mb, blob(s * wx, s * wz, 10.5, 3), 0.055, GRASS_DRY)
        lay(mb, blob(s * wx, s * wz, 7.0, 4), 0.0625, GRASS)
        lay(mb, blob(s * wx, s * wz, 3.5, 5, 10), 0.07, WATER)
        for z, off, r in ((13.0, 2.5, 2.3), (24.0, 3.0, 2.8)):
            cx = L.centre(z) + off
            lay(mb, blob(s * cx, s * z, r + 0.9, int(z)), -L.DEPTH + 0.02, MUD)
            lay(mb, blob(s * cx, s * z, r, int(z) + 1), -L.DEPTH + 0.04, WATER)


def part_floor(mb):
    floor_ground(mb)
    floor_overlays(mb)


# ---------------------------------------------------------------- a piece of the bank
def part_bank(mb):
    rng = random.Random(14)
    HX = 3.2
    ys = [-HX, -2.2, -1.1, 0.0, 1.1, 2.2, HX]
    zs = [0.0, 0.62, 1.28, 1.97]
    prof = [0.86, 0.46, 0.0, -0.58]  # x of the face at each z: the bank's slope, a little proud of it
    cols = [ROCK[0], STRATA[0], ROCK[1], ROCK[2], STRATA[3]]
    grid = []
    for j, z in enumerate(zs):
        line = []
        for i, y in enumerate(ys):
            jx = (rng.random() - 0.5) * (0.22 if 0 < i < len(ys) - 1 else 0.0)
            jz = (rng.random() - 0.5) * (0.14 if 0 < j < len(zs) - 1 and 0 < i < len(ys) - 1 else 0.0)
            jy = (rng.random() - 0.5) * (0.25 if 0 < i < len(ys) - 1 else 0.0)
            line.append((prof[j] + jx if j else prof[j] + abs(jx) * 0.2, y + jy, z + jz))
        grid.append(line)
    # The widest points pin the box (X -.95 .. .95).
    grid[0][3] = (0.95, grid[0][3][1], 0.0)
    for j in range(len(zs) - 1):
        for i in range(len(ys) - 1):
            a, b, c, d = grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]
            col = cols[(j * 2 + i + (i * j) % 3) % len(cols)]
            mb.face([a, b, c], col, hint=(1, 0, 0.3))
            mb.face([a, c, d], col, hint=(1, 0, 0.3))
    # The ledge on top, back into the ground; the ends back to the rear.
    back = -0.95
    for i in range(len(ys) - 1):
        p, q = grid[-1][i], grid[-1][i + 1]
        mb.face([p, (back, p[1], p[2]), (back, q[1], q[2]), q], ROCK[1], hint=(0, 0, 1))
    for i, sign in ((0, -1), (len(ys) - 1, 1)):
        col = ROCK[2]
        for j in range(len(zs) - 1):
            p, q = grid[j][i], grid[j + 1][i]
            mb.face([p, q, (back, q[1], q[2]), (back, p[1], p[2])], col, hint=(0, sign, 0))


# ---------------------------------------------------------------- the bridge
def arch_z(y):
    t = min(1.0, abs(y) / 7.7)
    return -0.7 + 1.8 * (1 - t * t)


def part_bridge(mb):
    wide, par, top = L.BRIDGE_WIDE, L.PARAPET, L.BRIDGE_TOP
    span, foot = L.BRIDGE_SPAN, L.BRIDGE_FOOT
    # The deck: cobble rows, a worn middle.
    n = 14
    for i in range(n):
        y0, y1 = -span + 2 * span * i / n, -span + 2 * span * (i + 1) / n
        for k, (x0, x1) in enumerate(((-wide, -1.6), (-1.6, 1.6), (1.6, wide))):
            col = COBBLE[(i + k) % 3] if k != 1 else (COBBLE[2] if i % 2 else "#8C8578")
            mb.face([(x0, y0, top), (x1, y0, top), (x1, y1, top), (x0, y1, top)], col, hint=(0, 0, 1))
    # The approaches: the same, falling to the field at the foot; their sides down into the ground.
    for s in (-1, 1):
        steps = 5
        for i in range(steps):
            t0, t1 = i / steps, (i + 1) / steps
            y0, y1 = s * (span + (foot - span) * t0), s * (span + (foot - span) * t1)
            z0, z1 = top * (1 - t0), top * (1 - t1)
            for k, (x0, x1) in enumerate(((-wide, -1.6), (-1.6, 1.6), (1.6, wide))):
                col = COBBLE[(i + k) % 3] if k != 1 else ("#8C8578" if i % 2 else COBBLE[2])
                mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z1), (x0, y1, z1)], col, hint=(0, 0, 1))
            for xs in (-1, 1):
                col = ADOBE if i % 2 else ADOBE_D
                # Each side down past the ground (.02 under, so no sliver of it shows at the foot).
                mb.face([(xs * wide, y0, z0), (xs * wide, y1, z1), (xs * wide, y1, -0.05), (xs * wide, y0, -0.05)], col, hint=(xs, 0, 0))
    # The arch: both faces, the vault between.
    steps = 14
    for i in range(steps):
        y0, y1 = -span + 2 * span * i / steps, -span + 2 * span * (i + 1) / steps
        z0, z1 = arch_z(y0), arch_z(y1)
        for xs in (-1, 1):
            col = ADOBE if (i // 2) % 2 else "#CFC8B6"
            mb.face([(xs * wide, y0, z0), (xs * wide, y1, z1), (xs * wide, y1, top), (xs * wide, y0, top)], col, hint=(xs, 0, 0))
        mb.face([(-wide, y0, z0), (wide, y0, z0), (wide, y1, z1), (-wide, y1, z1)], ADOBE_D if i % 2 else "#A38D3E" if i == 7 else "#8D8770", hint=(0, 0, -1))
        # Voussoirs: a band proud of each face, following the arch.
        for xs in (-1, 1):
            xx = xs * (wide + 0.04)
            col = "#BDB5A2" if i % 2 else "#A89F8C"
            band = 0.42
            mb.face([(xx, y0, z0), (xx, y1, z1), (xx, y1, min(z1 + band, top - 0.02)), (xx, y0, min(z0 + band, top - 0.02))], col, hint=(xs, 0, 0))
            # Its underside, so the band has thickness from below.
            mb.face([(xs * wide, y0, z0), (xx, y0, z0), (xx, y1, z1), (xs * wide, y1, z1)], col, hint=(0, 0, -1))
    # Parapets along the span, merlons on them (their faces in from the wall's, bottoms in the wall).
    for xs in (-1, 1):
        x0, x1 = (wide, wide + par) if xs > 0 else (-wide - par, -wide)
        b2(mb, x0, x1, -span, span, top, L.PARAPET_TOP, ADOBE, top="#CFC8B6", skip=("-z",))
        for i in range(9):
            y = -span + 0.55 + i * (2 * span - 1.1) / 8
            b2(mb, x0 + 0.03, x1 - 0.03, y - 0.42, y + 0.42, L.PARAPET_TOP - 0.03, 2.4, ADOBE, top="#CFC8B6", skip=("-z",))


# ---------------------------------------------------------------- small things
def part_rock(mb):
    rng = random.Random(9)
    # A boulder: an irregular base, a rough shoulder, a slanted top. The widest ring pins the box.
    rings = [(0.0, 1.0), (0.9, 1.0), (1.75, 0.72), (2.6, 0.3)]
    sides = 8
    jit = [0.9 + rng.random() * 0.1 for _ in range(sides)]
    pts = []
    for z, f in rings:
        line = []
        for i in range(sides):
            a = 2 * math.pi * i / sides + 0.2
            r = f * jit[i] * (1.0 if z < 1 else (0.86 + rng.random() * 0.2))
            line.append((1.4 * r * math.cos(a), 1.1 * r * math.sin(a), z if z < 2.5 else z - (i % 3) * 0.12))
        pts.append(line)
    pts[1][0] = (1.4, 0.0, 0.9)
    pts[1][4] = (-1.4, pts[1][4][1], 0.9)
    pts[1][2] = (pts[1][2][0], 1.1, 0.9)
    pts[1][6] = (pts[1][6][0], -1.1, 0.9)
    pts[3][1] = (pts[3][1][0], pts[3][1][1], 2.6)
    cols = [ROCK[0], ROCK[1], ROCK[2], STRATA[0], ROCK[3]]
    for j in range(len(rings) - 1):
        for i in range(sides):
            q = (i + 1) % sides
            col = cols[(i + j * 2) % len(cols)]
            a, b, c, d = pts[j][i], pts[j][q], pts[j + 1][q], pts[j + 1][i]
            mb.face([a, b, c], col, away=(0, 0, a[2] + 0.2))
            mb.face([a, c, d], col, away=(0, 0, a[2] + 0.2))
    mid = (sum(p[0] for p in pts[3]) / sides, sum(p[1] for p in pts[3]) / sides, sum(p[2] for p in pts[3]) / sides + 0.0)
    for i in range(sides):
        mb.face([mid, pts[3][i], pts[3][(i + 1) % sides]], ROCK[3] if i % 2 else ROCK[0], hint=(0, 0, 1))


def part_marker(mb):
    # A tall adobe waymark with a red cloth band and a lantern, to read a ramp from afar.
    b2(mb, -0.5, 0.5, -0.5, 0.5, 0.0, 0.5, ADOBE_D, top=ADOBE, skip=("-z",))
    b2(mb, -0.34, 0.34, -0.34, 0.34, 0.48, 2.3, ADOBE, skip=("-z", "+z"))
    b2(mb, -0.37, 0.37, -0.37, 0.37, 1.35, 1.8, "#C8403A", top="#963028", bot="#963028")
    b2(mb, -0.44, 0.44, -0.44, 0.44, 2.3, 2.42, ADOBE_D, top=ADOBE)
    b2(mb, -0.14, 0.14, -0.14, 0.14, 2.4, 2.72, "#FFE27A", top="#E0B030", skip=("-z",))
    cyl(mb, 0, 0, 2.7, 3.0, 0.3, 0.02, 6, "#8A4A22", top="#8A4A22", bottom=True)


def dune_height(x, y):
    d = max(abs(x) - 72.0, abs(y) - 96.0)
    if d <= 0.0:
        return -30.0
    ridge = 0.5 + 0.5 * math.sin(x / 42.0 + 1.7 * math.sin(y / 67.0)) * math.cos(y / 53.0 + 0.8 * math.sin(x / 90.0))
    n = fbm(x / 110.0 + 5.0, y / 110.0 - 3.0, 41)
    return -30.0 + smooth(0.0, 320.0, d) * (18.0 + 78.0 * ridge * n)


def part_dunes(mb):
    half = 550.0
    n = 42
    xs = [-half + 2 * half * i / n for i in range(n + 1)]
    for i in range(n):
        for j in range(n):
            x0, x1, y0, y1 = xs[i], xs[i + 1], xs[j], xs[j + 1]
            cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
            a = (x0, y0, dune_height(x0, y0))
            b = (x1, y0, dune_height(x1, y0))
            c = (x1, y1, dune_height(x1, y1))
            d = (x0, y1, dune_height(x0, y1))
            # Slip faces: shade by the slope toward the low sun.
            lean = (c[2] + b[2]) - (a[2] + d[2])
            if abs(cx) < 72 and abs(cy) < 96:
                col = "#B89868"
            elif lean > 3.0:
                col = SAND_WARM[0]
            elif lean < -3.0:
                col = SAND_PALE
            else:
                col = SAND if (i + j) % 3 else ADOBE
            mb.face([a, b, c], col, hint=(0, 0, 1))
            mb.face([a, c, d], col, hint=(0, 0, 1))
    rng = random.Random(53)

    def mesa(x, y, w, tall):
        z = dune_height(x, y) - 2.0
        levels = 3
        for k in range(levels):
            r = w * (1.0 - k * 0.2)
            pts = [(x + r * (0.8 + rng.random() * 0.3) * math.cos(2 * math.pi * i / 8 + 0.2), y + r * (0.8 + rng.random() * 0.3) * math.sin(2 * math.pi * i / 8 + 0.2)) for i in range(8)]
            z1 = z + (tall - z) * (k + 1) / levels if k < levels - 1 else tall
            pprism(mb, pts, z, z1, ROCK[k % 2] if k < 2 else STRATA[0], top=STRATA[0], bottom=False)
            z = z1 - 0.3

    # A ring of mesas; the far one's top is the box's: 90.
    mesa(-430.0, 330.0, 42.0, 90.0)
    mesa(420.0, -380.0, 36.0, 82.0)
    mesa(-300.0, -470.0, 50.0, 74.0)
    mesa(470.0, 240.0, 38.0, 70.0)
    mesa(180.0, 480.0, 30.0, 58.0)
    mesa(-490.0, -80.0, 40.0, 66.0)
    # A far kasbah on the dunes: blocks and towers.
    for (x, y) in ((-260.0, 300.0), (300.0, 180.0), (-210.0, -330.0), (250.0, -280.0)):
        base = dune_height(x, y) - 1.0
        for _ in range(7):
            ox, oy = rng.uniform(-22.0, 22.0), rng.uniform(-22.0, 22.0)
            w = rng.uniform(5.0, 9.0)
            h = rng.uniform(8.0, 15.0)
            b2(mb, x + ox - w, x + ox + w, y + oy - w, y + oy + w, base, base + h, ADOBE, top=ADOBE_D, skip=("-z",))
        for ox, oy in ((-26.0, -26.0), (26.0, -24.0), (-24.0, 27.0), (27.0, 25.0)):
            b2(mb, x + ox - 3.5, x + ox + 3.5, y + oy - 3.5, y + oy + 3.5, base, base + 24.0, ADOBE_D, top=ADOBE, skip=("-z",))


def part_vulture(mb):
    dark, light = "#221E19", "#4B3524"
    # Body along Y, head to +Y; wings out along X, tips up. Seen from below mostly: both sides.
    body = [(0.0, 0.7, 0.05), (0.18, 0.1, 0.0), (0.0, -0.7, 0.04), (-0.18, 0.1, 0.0)]
    mb.face(body, dark, hint=(0, 0, 1))
    mb.face([(x, y, z - 0.12) for x, y, z in body], light, hint=(0, 0, -1))
    for s in (-1, 1):
        for x0, x1, z0, z1, wide in ((0.1, 0.9, 0.0, 0.1, 0.55), (0.9, 1.7, 0.1, 0.42, 0.34)):
            a, b, c, d = (s * x0, 0.3, z0), (s * x1, 0.3 - (0.55 - wide), z1), (s * x1, 0.3 - (0.55 - wide) - wide * 0.8, z1), (s * x0, -0.25, z0)
            mb.face([a, b, c, d], dark, hint=(0, 0, 1))
            mb.face([(p[0], p[1], p[2] - 0.08) for p in (a, b, c, d)], light, hint=(0, 0, -1))


def part_devil(mb):
    # Sand spun up: rings widening with height, each its own, turned from the last. Shown see-through in game.
    n = 7
    for k in range(n):
        t0, t1 = k / n, (k + 1) / n
        z0, z1 = 8.0 * t0, 8.0 * t1 - 0.12
        r0 = 0.25 + 1.25 * t0 * t0
        r1 = 0.3 + 1.25 * t1 * t1
        if k == n - 1:
            z1 = 8.0
            r1 = 1.5
        ox, oy = 0.22 * math.sin(k * 1.9), 0.22 * math.cos(k * 1.3)
        if k == n - 1:
            ox, oy = 0.0, 0.0
        cyl(mb, ox, oy, z0, z1, r0, r1, 8, SAND if k % 2 else ADOBE, top=None, rot=k * 0.5, bottom=False)


def flag(colour, dark):
    def build(mb):
        cyl(mb, 0, 0, 0.0, 2.6, 0.05, 0.035, 5, "#6B4A2E", top="#E0B030", bottom=False)
        n = 5
        for i in range(n):
            t0, t1 = i / n, (i + 1) / n
            y0, y1 = 0.04 + 1.66 * t0, 0.04 + 1.66 * t1
            x0, x1 = 0.15 * math.sin(t0 * 7.0) * t0 ** 0.5, 0.15 * math.sin(t1 * 7.0) * t1 ** 0.5
            if i == n - 1:
                x1 = 0.15
            h0, h1 = 0.5 * (1 - t0 * 0.8), 0.5 * (1 - t1 * 0.8)
            zc = 2.2
            col = colour if i % 2 == 0 else dark
            th = 0.012
            mb.face([(x0 + th, y0, zc - h0), (x1 + th, y1, zc - h1), (x1 + th, y1, zc + h1), (x0 + th, y0, zc + h0)], col, hint=(1, 0, 0))
            mb.face([(x0 - th, y0, zc - h0), (x1 - th, y1, zc - h1), (x1 - th, y1, zc + h1), (x0 - th, y0, zc + h0)], col, hint=(-1, 0, 0))
        mb.face([(-0.15, 1.7, 2.2), (-0.15, 1.7, 2.21), (-0.14, 1.69, 2.21)], colour, hint=(0, 1, 0))  # pins the box's -X
    return build


# ---------------------------------------------------------------- main
PARTS = [
    ("KingDesertWadiFloor", part_floor, (124.0, 174.0, 2.07), 9000),
    ("KingDesertWadiBank", part_bank, (1.9, 6.4, 1.97), 300),
    ("KingDesertWadiBridge", part_bridge, (8.7, 31.0, 3.1), 2500),
    ("KingDesertWadiRock", part_rock, (2.8, 2.2, 2.6), 300),
    ("KingDesertWadiMarker", part_marker, (1.0, 1.0, 3.0), 300),
    ("KingDesertWadiDunes", part_dunes, (1100.0, 1100.0, 120.0), 7000),
    ("KingDesertWadiVulture", part_vulture, (3.4, 1.4, 0.54), 60),
    ("KingDesertWadiDevil", part_devil, (3.0, 3.0, 8.0), 300),
    ("KingDesertWadiFlagRed", flag("#C8403A", "#963028"), (0.312, 1.748, 2.7), 100),
    ("KingDesertWadiFlagBlue", flag("#2A5FA8", "#1E2E52"), (0.312, 1.748, 2.7), 100),
    ("KingDesertWadiFlagGold", flag("#FAD940", "#F28C26"), (0.312, 1.748, 2.7), 100),
]


def main():
    A.new_scene()
    objs, tri_max = [], {}
    for key, fn, dims, tmax in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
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
