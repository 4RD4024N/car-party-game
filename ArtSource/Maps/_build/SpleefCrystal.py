# COKEN ZEMIN map 1: "Kristal Magara" (MapPlan 3.8.1). Parts for the code-built arena SpleefMode.Arena.SpleefCrystal.cs,
# exported to Assets/_Game/Art/Resources/Party/<Key>.fbx (PartyArt picks every FBX there up by file name).
#
# X = Unity x, Y = Unity z, Z = height (ArenaKit.Dress's half turn undoes the export's flip: Blender (x, y) lands on
# Unity (x, z)). Every part's box is what the code stretches it to, so raw stays at dims.
#
# The cell has no flat bottom face. Its underside is a shallow rock keel, because the upper floor is seen from below by
# the cars on the lower floor; a bare open bottom would show the top of the cell culled away (a see-through floor).
#
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefCrystal.py
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
from build_bomb_factory import cyl, pprism  # noqa: E402
A = F.A

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SpleefCrystal.blend")
OUT_REPORT = os.path.join(HERE, "SpleefCrystal_report.json")

# Palette cells only (see the models brief). Amethyst: Plaster; rock: Stone + Plaster dark; lights: flat neon.
AM_D, AM, AM_M, AM_L, AM_XL, AM_W = "#40335A", "#5A4A7A", "#7A4FC9", "#9A7FD6", "#CDB7E6", "#E0C2FF"
NEON, NEON2, CYAN = "#B859FF", "#7A3CFF", "#22E6FF"
INDIGO, NAVY, BLUE, BLUE_M, BLUE_L = "#24204F", "#1A2E4D", "#2F4468", "#3D5485", "#4C73B2"
ROCK_D, ROCK_M, ROCK_L = "#2C2E33", "#3A3836", "#45454A"
PEBBLE, BANK = "#585C54", "#4A4034"
SILT, WATER_D = "#1A2E4D", "#2F4468"


# The river's line, shared with the code (SpleefMode.Arena.SpleefCrystal.cs: CrystalRiverZ), at the 440 m cave's scale.
def river_y(x):
    return 42.0 * math.sin(x / 70.0) + 18.0 * math.sin(x / 31.0 + 1.0)


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def crystal(mb, cx, cy, z0, r, h, tilt, rot, cols, n=6, tip=0.26, tipcol=None):
    """A pointed hexagonal crystal from (cx, cy, z0): tilt off the vertical towards heading rot. No bottom face."""
    ax = (math.sin(tilt) * math.cos(rot), math.sin(tilt) * math.sin(rot), math.cos(tilt))
    ref = (0.0, 0.0, 1.0) if abs(ax[2]) < 0.9 else (1.0, 0.0, 0.0)
    ux = (ax[1] * ref[2] - ax[2] * ref[1], ax[2] * ref[0] - ax[0] * ref[2], ax[0] * ref[1] - ax[1] * ref[0])
    ul = math.sqrt(sum(v * v for v in ux))
    ux = tuple(v / ul for v in ux)
    vx = (ax[1] * ux[2] - ax[2] * ux[1], ax[2] * ux[0] - ax[0] * ux[2], ax[0] * ux[1] - ax[1] * ux[0])
    base = (cx, cy, z0)

    def ring(d, rad):
        c = tuple(base[k] + ax[k] * d for k in range(3))
        return c, [tuple(c[k] + rad * (math.cos(2 * math.pi * i / n + 0.4) * ux[k] + math.sin(2 * math.pi * i / n + 0.4) * vx[k]) for k in range(3))
                   for i in range(n)]

    c0, r0 = ring(0.0, r * 0.82)
    c1, r1 = ring(h * (1 - tip), r)
    pt = tuple(base[k] + ax[k] * h for k in range(3))
    tips = tipcol or cols
    for i in range(n):
        k = (i + 1) % n
        mb.face([r0[i], r0[k], r1[k], r1[i]], cols[i % len(cols)], away=tuple((c0[q] + c1[q]) / 2 for q in range(3)))
        mb.face([r1[i], r1[k], pt], tips[(i + 1) % len(tips)], away=c1)


def rock_loft(mb, rings, n, colfn, seed, rot=0.0, top=None, jit=0.08):
    """Rings of (z, r) lofted with a jitter, outward faces; a top cap of colour top (None: open)."""
    j = J(seed)
    pts = []
    for (z, r) in rings:
        pts.append([(r * (1 + j(-jit, jit)) * math.cos(rot + 2 * math.pi * i / n), r * (1 + j(-jit, jit)) * math.sin(rot + 2 * math.pi * i / n), z)
                    for i in range(n)])
    for a in range(len(rings) - 1):
        zm = (rings[a][0] + rings[a + 1][0]) / 2
        for i in range(n):
            k = (i + 1) % n
            mb.face([pts[a][i], pts[a][k], pts[a + 1][k], pts[a + 1][i]], colfn(a, i), away=(0, 0, zm))
    if top:
        mb.face(pts[-1], top, hint=(0, 0, 1))


# ------------------------------------------------------------------------------------------------- the floor's cell
def cell(mb, seed, facets, bevel, side, keel, keel_d, veins):
    # 8 x 8 x 1. Faceted amethyst top (a fan, its middle highest), bright bevel, a dark rim, a rock keel below.
    j = J(seed)
    r = 3.62
    loop = [(-r, -r), (j(-1.4, 1.4), -r), (r, -r), (r, j(-1.4, 1.4)), (r, r), (j(-1.4, 1.4), r), (-r, r), (-r, j(-1.4, 1.4))]
    middle = (j(-1.0, 1.0), j(-1.0, 1.0), 0.99)
    zt = [0.962 + 0.012 * (k % 2) for k in range(8)]
    for k in range(8):
        n = (k + 1) % 8
        a = (loop[k][0], loop[k][1], zt[k])
        b = (loop[n][0], loop[n][1], zt[n])
        mb.face([a, b, middle], facets[k % len(facets)], hint=(0, 0, 1))
    # Bevel down to the square outline (exactly +-4, what the fit reads).
    outer = []
    for x, y in loop:
        outer.append((4.0 if x >= r - 1e-4 else -4.0 if x <= -r + 1e-4 else x, 4.0 if y >= r - 1e-4 else -4.0 if y <= -r + 1e-4 else y))
    for k in range(8):
        n = (k + 1) % 8
        mx, my = (outer[k][0] + outer[n][0]) / 2, (outer[k][1] + outer[n][1]) / 2
        mb.face([(loop[k][0], loop[k][1], zt[k]), (loop[n][0], loop[n][1], zt[n]), (outer[n][0], outer[n][1], 0.80), (outer[k][0], outer[k][1], 0.80)],
                bevel[k % len(bevel)], hint=(mx, my, 3.0))
    corners = [(-4, -4), (4, -4), (4, 4), (-4, 4)]
    for k in range(4):
        a, b = corners[k], corners[(k + 1) % 4]
        mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        mb.face([(a[0], a[1], 0.55), (b[0], b[1], 0.55), (b[0], b[1], 0.80), (a[0], a[1], 0.80)], side, hint=(mx, my, 0))
    # The keel: seen from the lower floor. Rough facets down to a blunt point, no flat bottom.
    inner = [(j(-2.6, -2.0), j(-2.6, -2.0)), (j(2.0, 2.6), j(-2.6, -2.0)), (j(2.0, 2.6), j(2.0, 2.6)), (j(-2.6, -2.0), j(2.0, 2.6))]
    zi = [j(0.22, 0.34) for _ in range(4)]
    apex = (j(-0.7, 0.7), j(-0.7, 0.7), 0.0)
    for k in range(4):
        n = (k + 1) % 4
        a, b = corners[k], corners[n]
        mb.face([(a[0], a[1], 0.55), (b[0], b[1], 0.55), (inner[n][0], inner[n][1], zi[n]), (inner[k][0], inner[k][1], zi[k])],
                keel, hint=((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, -3.0))
        mb.face([(inner[k][0], inner[k][1], zi[k]), (inner[n][0], inner[n][1], zi[n]), apex], keel_d,
                hint=((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, -6.0))
    # Glowing veins across the top: raised a hair, each its own height so two that cross share no plane.
    for q in range(3):
        x, y = j(-1.9, 1.9), j(-1.9, 1.9)
        a = j(0, math.pi)
        L = j(1.1, 1.6)
        c, s = math.cos(a) * L, math.sin(a) * L
        w = j(0.05, 0.085)
        nx, ny = -math.sin(a) * w, math.cos(a) * w
        pts = [(x - c - nx, y - s - ny), (x + c - nx, y + s - ny), (x + c + nx, y + s + ny), (x - c + nx, y - s + ny)]
        pprism(mb, pts, 0.955, 1.0 - 0.0035 * q, veins[q % len(veins)], bottom=False)


def upper_cell(mb):
    cell(mb, 101, (AM_M, AM, AM_L, AM_M, AM, AM_M, AM_L, AM), (AM_L, AM_XL, AM_L, AM_M), AM_D, ROCK_L, ROCK_D, (NEON, AM_W, NEON))


def lower_cell(mb):
    cell(mb, 103, (BLUE_M, BLUE, BLUE_L, BLUE_M, BLUE, BLUE_M, BLUE_L, BLUE), (BLUE_L, AM_L, BLUE_L, BLUE_M), NAVY, ROCK_D, INDIGO, (CYAN, AM_XL, CYAN))


# ------------------------------------------------------------------------------------------------- crystals and rock
def cluster(mb):
    # 4 x 4 x 6: a rock foot, a tall middle crystal, a crown of smaller ones leaning out.
    cyl(mb, 0, 0, 0, 0.55, 2.0, 1.75, 8, ROCK_L, top=ROCK_M, bottom=False)
    cyl(mb, 0.1, -0.05, 0.55, 1.05, 1.6, 1.05, 7, ROCK_M, top=ROCK_D, rot=0.5, bottom=False)
    crystal(mb, 0.05, 0.0, 0.4, 0.74, 5.6, 0.03, 0.8, (AM_M, AM_L, AM, AM_L), tipcol=(AM_XL, AM_W, AM_L))
    crown = [(0.0, 0.55, 3.9, 0.20, 0.52), (1.05, 0.55, 3.1, 0.25, 0.46), (2.15, 0.50, 2.5, 0.27, 0.40), (3.2, 0.62, 3.5, 0.22, 0.50),
             (4.25, 0.50, 2.2, 0.28, 0.36), (5.3, 0.58, 2.9, 0.24, 0.44)]
    for a, d, h, t, r in crown:
        crystal(mb, d * math.cos(a), d * math.sin(a), 0.5, r, h, t, a, (AM, AM_M, AM_L, AM_M), tipcol=(AM_L, AM_XL, AM_W))
    # Small shards at the foot.
    for a, d in ((0.5, 1.3), (2.6, 1.32), (4.6, 1.28)):
        crystal(mb, d * math.cos(a), d * math.sin(a), 0.32, 0.17, 0.95, 0.42, a, (NEON2, AM_M), tipcol=(NEON, AM_XL), n=5)


def stalactite(mb):
    # 2 x 2 x 10 hanging: top z 10 goes into the ceiling (open), a rock cone, a crystal tip down to z 0.
    def col(a, i):
        return (ROCK_L, ROCK_M, ROCK_D)[(a + i) % 3] if a < 3 else (AM_D, ROCK_M)[(a + i) % 2]
    rock_loft(mb, [(10.0, 1.0), (7.8, 0.84), (5.6, 0.62), (3.9, 0.42), (2.7, 0.27)], 8, col, 211, jit=0.0)
    crystal(mb, 0.0, 0.0, 3.1, 0.33, 3.1, math.pi, 0.0, (AM_M, AM_L, AM), tipcol=(AM_XL, AM_L), tip=0.4)
    crystal(mb, 0.35, 0.1, 6.2, 0.16, 1.5, math.pi - 0.18, 0.3, (AM_M, AM), tipcol=(AM_L,), n=5)
    crystal(mb, -0.3, -0.2, 5.0, 0.13, 1.25, math.pi - 0.2, 3.5, (AM_M, AM), tipcol=(AM_L,), n=5)


def heart(mb):
    # 14 x 14 x 22: the Kristal Kalp, a floating double-pointed amethyst with three shards circling it (all one model;
    # the code turns the whole). Pointed at both ends, nothing to sit on.
    n = 8
    rings = [(0.0, 0.0), (4.6, 3.0), (10.2, 4.7), (12.0, 4.7), (17.4, 3.0), (22.0, 0.0)]
    pts = []
    for z, r in rings:
        pts.append([(r * math.cos(2 * math.pi * i / n + 0.3), r * math.sin(2 * math.pi * i / n + 0.3), z) for i in range(n)])
    cols = [(AM, AM_M), (AM_M, AM_L), (NEON, NEON2), (AM_L, AM_XL), (AM_XL, AM_W)]
    for a in range(5):
        zm = (rings[a][0] + rings[a + 1][0]) / 2
        for i in range(n):
            k = (i + 1) % n
            q = [pts[a][i], pts[a][k], pts[a + 1][k], pts[a + 1][i]]
            if a == 0:
                q = [pts[0][0], pts[1][k], pts[1][i]]
            elif a == 4:
                q = [pts[4][i], pts[4][k], pts[5][0]]
            mb.face(q, cols[a][i % 2], away=(0, 0, zm))
    # The shards, reaching the 14 m box's sides. Double-pointed: two crystals base to base.
    for a, z, s in ((0.0, 8.0, 1.0), (math.pi / 2, 14.2, 1.0), (math.pi, 10.8, 1.0), (3 * math.pi / 2, 12.6, 1.0)):
        x, y = 6.1 * math.cos(a), 6.1 * math.sin(a)
        crystal(mb, x, y, z, 0.8 * s, 2.5 * s, 0.14, a, (AM_M, AM_L), tipcol=(AM_XL,), n=5)
        crystal(mb, x, y, z - 0.01, 0.8 * s, 2.0 * s, math.pi - 0.14, a, (AM, AM_M), tipcol=(AM_L,), n=5)


def outcrop(mb):
    # 16 x 16 x 38: a rock pillar out of the chasm; the code stands cluster crystals on its top. Strata in dark rock with
    # amethyst seams, shards growing out of its flank. Ring radii at the foot fill the 16 m box.
    def col(a, i):
        return AM_D if a % 3 == 2 and i % 2 else (ROCK_L, ROCK_M, ROCK_D, ROCK_M)[(a + i) % 4]
    rock_loft(mb, [(0.0, 8.0), (7.0, 7.3), (13.0, 7.7), (20.0, 6.6), (27.0, 6.9), (33.0, 6.0), (37.0, 6.4), (38.0, 5.5)], 12, col, 223, top=ROCK_M, jit=0.0)
    j = J(229)
    for k in range(9):
        a = j(0, 2 * math.pi)
        z = j(8, 33)
        crystal(mb, 5.3 * math.cos(a), 5.3 * math.sin(a), z, j(0.35, 0.65), j(2.0, 3.0), j(0.8, 1.1), a, (AM_M, AM_L, AM), tipcol=(AM_XL, AM_L), n=5)


# ------------------------------------------------------------------------------------------------- the cave round it all
WIDTH = 440.0
CEIL = 90.0
# The model's z 0 is at 42 m below the floor, z 90 at 48 m above it, so the code's box centre is 3 m above the floor. The
# river's glowing surface (code, 37 m below the floor) is at z 5 here: under the banks, above the channel's bed.


def bed_h(x, y):
    d = abs(y - river_y(x))
    n = 0.5 + 0.25 * math.sin(x * 0.083 + y * 0.041) * math.cos(y * 0.067 - x * 0.029) + 0.25 * math.sin(x * 0.19 - y * 0.17)
    if d < 14.0:
        return 1.2 + 1.8 * n
    if d < 34.0:
        t = (d - 14.0) / 20.0
        return 3.0 + t * 6.0 + 2.0 * n * t
    return 9.0 + 7.0 * n


def ceil_z(x, y):
    # A vault: highest over the arena, sagging to the walls.
    q = max(abs(x), abs(y)) / (WIDTH / 2)
    n = 0.5 + 0.25 * math.sin(x * 0.051 - y * 0.037 + 1.0) * math.cos(y * 0.043 + x * 0.023) + 0.25 * math.sin(x * 0.11 + y * 0.09)
    return CEIL - 1.5 - 7.0 * n - 16.0 * q * q * q


def cave(mb):
    j = J(241)
    half = WIDTH / 2
    # The chasm's bed: a grid, finer than the river's width, the river a channel down it.
    grid = 44
    step = WIDTH / grid
    hts = [[bed_h(-half + i * step, -half + k * step) for k in range(grid + 1)] for i in range(grid + 1)]
    for i in range(grid):
        for k in range(grid):
            x0, y0 = -half + i * step, -half + k * step
            x1, y1 = x0 + step, y0 + step
            zs = (hts[i][k], hts[i + 1][k], hts[i + 1][k + 1], hts[i][k + 1])
            mz = sum(zs) / 4
            col = SILT if mz < 4 else WATER_D if mz < 5.2 else BANK if mz < 8 else PEBBLE if (i * 7 + k * 3) % 5 == 0 else (ROCK_M if (i + k) % 2 else ROCK_L)
            mb.face([(x0, y0, zs[0]), (x1, y0, zs[1]), (x1, y1, zs[2])], col, hint=(0, 0, 1))
            mb.face([(x0, y0, zs[0]), (x1, y1, zs[2]), (x0, y1, zs[3])], col, hint=(0, 0, 1))

    # Perimeter: 20 segments a side round the square, going up in rows and leaning inward; the ceiling's edge is its top.
    seg = 20
    inner = half - 34.0

    def perim(k):
        # k along the square's outline, 0..4*seg
        s, t = divmod(k % (4 * seg), seg)
        u = -1.0 + 2.0 * t / seg
        return [(u, -1.0), (1.0, u), (-u, 1.0), (-1.0, -u)][s]

    rows = [(0.0, 0.0), (20.0, 3.0), (42.0, 10.0), (60.0, 21.0)]
    jr = J(251)
    ring = []
    for ri, (z, inset) in enumerate(rows):
        row = []
        for k in range(4 * seg):
            u, v = perim(k)
            sway = 0.0 if ri == 0 else jr(0.0, 3.5)
            lift = 0.0 if ri == 0 else jr(-3.0, 3.0)
            row.append((u * (half - inset - sway), v * (half - inset - sway), z + lift))
        ring.append(row)
    ring.append([(perim(k)[0] * inner, perim(k)[1] * inner, ceil_z(perim(k)[0] * inner, perim(k)[1] * inner)) for k in range(4 * seg)])
    WALL = (ROCK_L, AM_D, ROCK_M, AM_D, ROCK_D)
    for ri in range(len(ring) - 1):
        for k in range(4 * seg):
            n = (k + 1) % (4 * seg)
            a, b, c, d = ring[ri][k], ring[ri][n], ring[ri + 1][n], ring[ri + 1][k]
            col = WALL[(ri * 2 + k * 3 + (k // 7)) % 5]
            mb.face([a, b, c], col, hint=(-(a[0] + b[0]), -(a[1] + b[1]), 0))
            mb.face([a, c, d], col, hint=(-(a[0] + b[0]), -(a[1] + b[1]), 0))

    # The ceiling inside the wall's top edge: the same 20 steps a side, faces down.
    def cp(i, k):
        x = -inner + 2 * inner * i / seg
        y = -inner + 2 * inner * k / seg
        return (x, y, ceil_z(x, y))
    for i in range(seg):
        for k in range(seg):
            a, b, c, d = cp(i, k), cp(i + 1, k), cp(i + 1, k + 1), cp(i, k + 1)
            col = (ROCK_D, ROCK_M, AM_D, ROCK_D, INDIGO)[(i * 3 + k * 5) % 5]
            mb.face([a, b, c], col, hint=(0, 0, -1))
            mb.face([a, c, d], col, hint=(0, 0, -1))

    # Amethyst growing out of the walls and the ceiling.
    for q in range(46):
        k = int(j(0, 4 * seg))
        u, v = perim(k)
        z = j(14, 58)
        ins = 3.0 + 22.0 * (z / 62.0) ** 2
        a = math.atan2(-v, -u)
        crystal(mb, u * (half - ins), v * (half - ins), z, j(1.6, 3.6), j(8, 18), j(0.75, 1.15), a, (AM_M, AM_L, AM, NEON2), tipcol=(AM_XL, AM_W, AM_L))
    for q in range(26):
        x, y = j(-150, 150), j(-150, 150)
        crystal(mb, x, y, ceil_z(x, y) + 0.8, j(1.2, 2.6), j(5, 11), math.pi - j(0.0, 0.3), j(0, 6.28), (AM_M, AM_L, AM), tipcol=(AM_XL, AM_L))
    # And on the river's banks, with a few boulders.
    for q in range(34):
        x = j(-205, 205)
        side = 1 if q % 2 else -1
        y = river_y(x) + side * j(20, 44)
        if abs(y) > 205:
            continue
        crystal(mb, x, y, bed_h(x, y) - 1.0, j(1.0, 2.3), j(5, 13), j(0.05, 0.4), j(0, 6.28), (AM_M, AM_L, AM, NEON2), tipcol=(AM_XL, AM_W))
    for q in range(16):
        x = j(-205, 205)
        y = river_y(x) + (1 if q % 2 else -1) * j(18, 60)
        if abs(y) > 205:
            continue
        cyl(mb, x, y, bed_h(x, y) - 1.5, bed_h(x, y) + j(1.5, 3.2), j(3.0, 5.0), j(1.5, 2.5), 6, ROCK_L, top=ROCK_M, rot=j(0, 1), bottom=False)
    # The box's two extremes (what the fit reads): a nick in the river's bed and one small boss in the crown of the vault.
    mb.face([(-2, river_y(0.0) - 2, 1.0), (2, river_y(0.0) - 2, 1.0), (0, river_y(0.0), 0.0)], SILT, hint=(0, 0, 1))
    zc = ceil_z(0.0, 0.0)
    mb.face([(-5, -5, zc - 0.5), (5, -5, zc - 0.5), (0, 0, CEIL)], ROCK_D, hint=(0, -1, -1))


PARTS = [
    ("SpleefCrystalCell", upper_cell, (8, 8, 1)),
    ("SpleefCrystalCellLow", lower_cell, (8, 8, 1)),
    ("SpleefCrystalCluster", cluster, (4, 4, 6)),
    ("SpleefCrystalStalactite", stalactite, (2, 2, 10)),
    ("SpleefCrystalHeart", heart, (14, 14, 22)),
    ("SpleefCrystalOutcrop", outcrop, (16, 16, 38)),
    ("SpleefCrystalCaveBackdrop", cave, (WIDTH, WIDTH, CEIL)),
]
TRI_MAX = {"SpleefCrystalCell": 200, "SpleefCrystalCellLow": 200, "SpleefCrystalCaveBackdrop": 9000, "SpleefCrystalCluster": 1500,
           "SpleefCrystalStalactite": 600, "SpleefCrystalHeart": 800, "SpleefCrystalOutcrop": 1500}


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
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 2) for v in raw], "tris": tris, "tris_ok": tris <= TRI_MAX[key], "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
