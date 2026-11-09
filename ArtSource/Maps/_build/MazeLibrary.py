# -*- coding: utf-8 -*-
# MazeLibrary.py - LABIRENT: "Dev Kutuphane". A grand old library at night: bookcase walls 4 m high, parquet, brass, green lamps.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/MazeLibrary.py
# Writes Assets/_Game/Art/Resources/Party/MazeLibrary*.fbx, ArtSource/Maps/MazeLibrary.blend, ArtSource/Maps/_build/MazeLibrary_report.json
#
# Blender (x, y, z) arrives in Unity as (x, z, height) through ArenaKit's half turn. Long pieces run along Blender Y.
# Models that stand against a wall have their back at -Y and their front at +Y (Unity +Z after the Box's rotation).
# The pivot's push side is -Y (it swings away toward +Y). Nothing has a bottom face where it stands on something.
import bpy, bmesh, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "MazeLibrary.blend")
OUT_REPORT = os.path.join(HERE, "MazeLibrary_report.json")

UP = (0, 0, 1)
WOOD_D, WOOD_M, WOOD_L, WOOD_B = "#38261A", "#5E3419", "#6E4330", "#4B3524"
BRASS, BRASS_D = "#E0B030", "#B58A20"
GREEN, BULB = "#3E8A48", "#FFE27A"
PAPER, PAPER_D = "#F0E6D0", "#D9C79E"
SPINES = ["#5A1618", "#6E2330", "#7A2024", "#1A2E4D", "#2F4468", "#3D5485", "#5F7A6B", "#5E6B3C", "#C46A45", "#9C4F32",
          "#40335A", "#5A4A7A", "#B5A784", "#8D8770", "#A38D3E", "#EBDDBE"]
SURFACES = (0.22, 0.87, 1.52, 2.17, 2.82)


class Side:
    """One long face of a case: d is the depth from the case's middle (0.16 back panel .. 0.5 outer face on a wall), u runs along it."""

    def __init__(self, mb, axis, sign, a=0.0, b=1.0):
        self.mb, self.axis, self.sign, self.a, self.b = mb, axis, sign, a, b

    def real(self, d):
        return self.sign * (self.a + self.b * d)

    def _skip(self, skip):
        ax = self.axis
        names = {"front": ("+" if self.sign > 0 else "-") + ax, "back": ("-" if self.sign > 0 else "+") + ax}
        other = "y" if ax == "x" else "x"
        names["u-"], names["u+"] = "-" + other, "+" + other
        return tuple(names.get(s, s) for s in skip)

    def box(self, d0, d1, u0, u1, z0, z1, col, top=None, skip=()):
        p, q = sorted((self.real(d0), self.real(d1)))
        sk = self._skip(skip)
        if self.axis == "x":
            F.b2(self.mb, p, q, u0, u1, z0, z1, col, top=top, skip=sk)
        else:
            F.b2(self.mb, u0, u1, p, q, z0, z1, col, top=top, skip=sk)

    def face(self, d, u0, u1, z0, z1, col):
        r = self.real(d)
        if self.axis == "x":
            self.mb.face([(r, u0, z0), (r, u1, z0), (r, u1, z1), (r, u0, z1)], col, hint=(self.sign, 0, 0))
        else:
            self.mb.face([(u0, r, z0), (u1, r, z0), (u1, r, z1), (u0, r, z1)], col, hint=(0, self.sign, 0))


def shelf_face(side, u0, u1, rng, bays=3, top_z=3.42, widths=(0.16, 0.36), crown=True):
    side.face(0.16, u0, u1, 0.22, top_z, WOOD_D)
    side.box(0.16, 0.46, u0, u1, 0.0, 0.22, WOOD_M, skip=("back", "u-", "u+", "-z"))
    for z in SURFACES[1:]:
        side.box(0.16, 0.44, u0, u1, z - 0.05, z, WOOD_L, skip=("back", "u-", "u+"))
    step = (u1 - u0) / bays
    for i in range(1, bays):
        ub = u0 + i * step
        side.box(0.16, 0.47, ub - 0.06, ub + 0.06, 0.22, top_z, WOOD_M, skip=("back", "-z", "+z"))
    if crown:
        side.box(0.16, 0.47, u0, u1, top_z, top_z + 0.2, WOOD_M, skip=("back", "u-", "u+"))
        side.face(0.42, u0, u1, top_z + 0.2, 3.9, WOOD_B)
    for i in range(bays):
        ua, ub = u0 + i * step + 0.07, u0 + (i + 1) * step - 0.07
        for r, z in enumerate(SURFACES):
            ceiling = (SURFACES[r + 1] - 0.05) if r + 1 < len(SURFACES) else top_z
            u = ua + rng.uniform(0, 0.05)
            while u < ub - 0.1:
                w = min(rng.uniform(*widths), ub - u)
                if rng.random() < 0.07:  # a gap on the shelf
                    u += w
                    continue
                d = rng.uniform(0.32, 0.42)
                h = min(rng.uniform(0.36, 0.54), ceiling - z - 0.03)
                col = rng.choice(SPINES)
                side.box(0.16, d, u, u + w - 0.006, z, z + h, col, top=rng.choice((col, col, PAPER_D, PAPER)), skip=("back", "-z"))
                if rng.random() < 0.28 and w > 0.12:  # a gold band on the spine
                    side.face(d + 0.006, u + 0.012, u + w - 0.018, z + h * 0.7, z + h * 0.78, BRASS)
                u += w


def pillar(mb, x0, x1, y0, y1, H=4.0):
    """A carved post: core, plinth, capital and head, the bands proud of the core."""
    i = 0.02
    F.b2(mb, x0 + i, x1 - i, y0 + i, y1 - i, 0.25, H - 0.14, WOOD_B, skip=("-z", "+z"))
    F.b2(mb, x0, x1, y0, y1, 0.0, 0.25, WOOD_M, skip=("-z",))
    F.b2(mb, x0, x1, y0, y1, H - 0.4, H - 0.22, BRASS_D)
    F.b2(mb, x0, x1, y0, y1, H - 0.14, H, WOOD_M)


# ------------------------------------------------------------------ the bookcase wall (1 x 8 x 4)
def wall(mb):
    rng = random.Random(11)
    for s in (-1, 1):
        shelf_face(Side(mb, "x", s), -3.02, 3.02, rng)
    F.b2(mb, -0.49, 0.49, -3.02, 3.02, 3.9, 3.97, WOOD_M, skip=("-y", "+y"))
    for s in (-1, 1):
        pillar(mb, -0.5, 0.5, min(s * 4.0, s * 3.0), max(s * 4.0, s * 3.0))


# ------------------------------------------------------------------ the solid block on the region diagonals (7 x 7 x 4)
def block(mb):
    rng = random.Random(23)
    for axis, s in (("x", 1), ("x", -1), ("y", 1), ("y", -1)):
        shelf_face(Side(mb, axis, s, a=3.0, b=1.0), -3.0, 3.0, rng, widths=(0.32, 0.6))
    F.b2(mb, -3.49, 3.49, -3.49, 3.49, 3.9, 3.97, WOOD_M, skip=("-z",))
    for sx in (-1, 1):
        for sy in (-1, 1):
            pillar(mb, min(sx * 3.5, sx * 3.0), max(sx * 3.5, sx * 3.0), min(sy * 3.5, sy * 3.0), max(sy * 3.5, sy * 3.0))


# ------------------------------------------------------------------ parquet (266 x 266 x 1): basket weave in tiles a cell wide
def floor(mb):
    rng = random.Random(5)
    woods = ["#B07A45", "#A06A3A", "#997040", "#9E7A4C", "#8A4A22", "#734C2E", "#7A5A3C", "#C48D55"]
    half, X, cell, seam = 105.0, 133.0, 7.0, 0.05

    def plate(x0, x1, y0, y1, z, col):
        mb.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], col, hint=UP)

    for ix in range(-15, 15):
        for iy in range(-15, 15):
            x0, y0 = ix * cell, iy * cell
            pair = rng.sample(woods, 2)
            for k in range(4):
                a, b = k * cell / 4 + seam / 2, (k + 1) * cell / 4 - seam / 2
                col = pair[k % 2]
                if (ix + iy) % 2 == 0:
                    plate(x0 + seam / 2, x0 + cell - seam / 2, y0 + a, y0 + b, 0.0, col)
                else:
                    plate(x0 + a, x0 + b, y0 + seam / 2, y0 + cell - seam / 2, 0.0, col)
    # the plain margin outside the maze, round it
    plate(-X, X, half, X, 0.0, "#6E4A2A")
    plate(-X, X, -X, -half, 0.0, "#6E4A2A")
    plate(-X, -half, -half, half, 0.0, "#6E4A2A")
    plate(half, X, -half, half, 0.0, "#6E4A2A")
    # the dark bed in the seams, the block's sides down to its bottom (never seen; they give the model its metre)
    plate(-half, half, -half, half, -0.03, WOOD_D)
    for s in (-1, 1):
        mb.face([(s * X, -X, -1), (s * X, X, -1), (s * X, X, 0), (s * X, -X, 0)], WOOD_D, hint=(s, 0, 0))
        mb.face([(-X, s * X, -1), (X, s * X, -1), (X, s * X, 0), (-X, s * X, 0)], WOOD_D, hint=(0, s, 0))


# ------------------------------------------------------------------ the pivot bookcase (5.9 x 0.5 x 3.9): push side -Y
def pivot(mb):
    rng = random.Random(37)
    W, T = 2.95, 0.24
    a, b = T - 0.5 * ((T - 0.06) / 0.34), (T - 0.06) / 0.34
    u = W - 0.12
    shelf_face(Side(mb, "y", 1, a=a, b=b), -u, u, rng, crown=False)
    shelf_face(Side(mb, "y", -1, a=a, b=b), -u, u, rng, crown=False)
    # the frame: stiles at both ends, a head rail over the shelves
    F.b2(mb, -W, -u, -T, T, 0.0, 3.9, WOOD_M, skip=("-z",))
    F.b2(mb, u, W, -T, T, 0.0, 3.9, WOOD_M, skip=("-z",))
    F.b2(mb, -u, u, -T, T, 3.42, 3.9, WOOD_M, skip=("-x", "+x"))
    # the back looks like any other wall but for a thin rail (it also squares the model to its 0.5 m)
    F.b2(mb, -u, u, T, 0.25, 3.5, 3.6, WOOD_B, skip=("-y",))
    # the push side: brass all round, two lit green lamps, big chevrons - the only side that says "door"
    Y = -0.25
    for x0, x1, z0, z1 in ((-W, -W + 0.1, 0.0, 3.9), (W - 0.1, W, 0.0, 3.9), (-W + 0.1, W - 0.1, 3.72, 3.84), (-W + 0.1, W - 0.1, 3.44, 3.52)):
        F.b2(mb, x0, x1, Y, -T, z0, z1, BRASS, skip=("+y", "-z"))
    for x in (-1.7, 1.7):
        F.b2(mb, x - 0.26, x + 0.26, -0.245, -T, 3.0, 3.42, BRASS_D, skip=("+y",))
        mb.face([(x - 0.2, Y, 3.06), (x + 0.2, Y, 3.06), (x + 0.2, Y, 3.2), (x - 0.2, Y, 3.2)], BULB, hint=(0, -1, 0))
        mb.face([(x - 0.2, Y, 3.2), (x + 0.2, Y, 3.2), (x + 0.16, Y, 3.38), (x - 0.16, Y, 3.38)], GREEN, hint=(0, -1, 0))
    for z in (1.1, 1.9):
        pts = [(-1.0, z), (0.0, z + 0.62), (1.0, z), (1.0, z + 0.26), (0.0, z + 0.88), (-1.0, z + 0.26)]
        mb.face([(p[0], Y, p[1]) for p in pts], BRASS, hint=(0, -1, 0))
        for i in range(len(pts)):
            p, q = pts[i], pts[(i + 1) % len(pts)]
            mb.face([(p[0], Y, p[1]), (q[0], Y, q[1]), (q[0], -T + 0.05, q[1]), (p[0], -T + 0.05, p[1])], BRASS_D, away=(0.0, -T + 0.2, z + 0.4))


# ------------------------------------------------------------------ the post a pivot hangs on (0.88 x 0.88 x 3.92)
def post(mb):
    w = 0.44
    F.b2(mb, -w + 0.02, w - 0.02, -w + 0.02, w - 0.02, 0.2, 3.5, WOOD_B, skip=("-z", "+z"))
    F.b2(mb, -w, w, -w, w, 0.0, 0.2, WOOD_M, skip=("-z",))
    F.b2(mb, -w, w, -w, w, 3.5, 3.62, BRASS_D)
    F.b2(mb, -w + 0.02, w - 0.02, -w + 0.02, w - 0.02, 3.62, 3.8, WOOD_B, skip=("-z", "+z"))
    F.b2(mb, -w, w, -w, w, 3.8, 3.92, WOOD_M)


# ------------------------------------------------------------------ the brass chevrons on the floor before a pivot (4.6 x 2.6 x 0.02)
def pivot_mark(mb):
    for y, col in ((-1.3, BRASS_D), (-0.5, BRASS), (0.34, "#FFCC33")):
        wing, rise, thick = 2.3, 0.6, 0.36
        pts = [(-wing, y), (-wing, y + thick), (0.0, y + thick + rise), (wing, y + thick), (wing, y), (0.0, y + rise)]
        # the chevron in two convex halves, so the triangulator never bridges its notch
        for half in ((pts[0], pts[1], pts[2], pts[5]), (pts[2], pts[3], pts[4], pts[5])):
            mb.face([(p[0], p[1], 0.02) for p in half], col, hint=UP)
        for i in range(6):
            p, q = pts[i], pts[(i + 1) % 6]
            mb.face([(p[0], p[1], 0.0), (q[0], q[1], 0.0), (q[0], q[1], 0.02), (p[0], p[1], 0.02)], col, hint=(q[1] - p[1], p[0] - q[0], 0))


# ------------------------------------------------------------------ the rolling ladder (1.2 x 0.55 x 3.7): back to the wall at -Y
def ladder(mb):
    col, dark = "#8A4A22", "#5E3419"
    yb, yt = 0.2, -0.2
    for x in (-0.46, 0.46):
        F.beam(mb, (x, yb, 0.12), (x, yt, 3.62), 0.09, col)
    for i in range(9):
        k = (i + 0.7) / 9.6
        z = 0.12 + 3.5 * k
        F.beam(mb, (-0.44, yb + (yt - yb) * k, z), (0.44, yb + (yt - yb) * k, z), 0.06, BRASS_D)
    # the rail head that runs on the shelf, its hooks, and the wheels on the floor
    F.b2(mb, -0.6, 0.6, -0.275, -0.17, 3.58, 3.7, BRASS)
    for x in (-0.46, 0.46):
        F.cylY(mb, x, 0.1, 0.2, 0.275, 0.1, 8, dark)
        F.b2(mb, x - 0.05, x + 0.05, 0.12, 0.2, 0.1, 0.24, BRASS_D, skip=("+y",))


# ------------------------------------------------------------------ the green reading lamp on a wall (0.9 x 0.55 x 0.75)
def lamp(mb):
    # the plate on the shelf, the arm, the green glass shade, the lit underside
    F.b2(mb, -0.14, 0.14, -0.275, -0.24, 0.0, 0.42, BRASS_D, skip=("-y",))
    F.beam(mb, (0, -0.25, 0.22), (0, 0.04, 0.48), 0.05, BRASS)
    W, Y0, Y1, Z0, Z1 = 0.45, -0.14, 0.275, 0.42, 0.75
    pts = [(Y0, Z1 - 0.02), (Y1 - 0.06, Z1), (Y1, Z0 + 0.1), (Y1 - 0.04, Z0), (Y0 + 0.05, Z0), (Y0, Z0 + 0.08)]
    x0, x1 = -W, W
    for i in range(6):
        p, q = pts[i], pts[(i + 1) % 6]
        col = BULB if i == 3 else GREEN
        mb.face([(x0, p[0], p[1]), (x1, p[0], p[1]), (x1, q[0], q[1]), (x0, q[0], q[1])], col, away=(0, 0.06, 0.58))
    for x, nx in ((x0, -1), (x1, 1)):
        mb.face([(x, p[0], p[1]) for p in pts], BRASS, hint=(nx, 0, 0))


# ------------------------------------------------------------------ the reading desk for a dead end (3 x 1.2 x 1.4)
def desk(mb):
    W, D = 1.5, 0.6
    F.b2(mb, -W, W, -D, D, 0.72, 0.8, "#6E4330")
    F.b2(mb, -W + 0.08, W - 0.08, -D + 0.08, D - 0.08, 0.66, 0.72, WOOD_D, skip=("+z",))
    for s in (-1, 1):
        x0, x1 = sorted((s * 0.95, s * 1.4))
        F.b2(mb, x0, x1, -0.5, 0.5, 0.0, 0.66, WOOD_M, skip=("-z", "+z"))
        for z in (0.12, 0.38):
            F.b2(mb, x0 + 0.05, x1 - 0.05, 0.5, 0.52, z, z + 0.2, "#997040", skip=("-y", "-z"))
            F.b2(mb, x0 + 0.17, x1 - 0.17, 0.52, 0.55, z + 0.08, z + 0.12, BRASS, skip=("-y",))
    # the open book
    for s in (-1, 1):
        x0, x1 = sorted((s * 0.02, s * 0.46))
        F.b2(mb, x0, x1, -0.26, 0.16, 0.8, 0.86, PAPER, skip=("-z",))
    F.b2(mb, -0.5, 0.5, -0.28, 0.18, 0.8, 0.83, "#6E2330", skip=("-z", "+z"))
    # a pile of books
    z = 0.8
    for i, (w, col) in enumerate(((0.62, "#1A2E4D"), (0.54, "#7A2024"), (0.48, "#A38D3E"))):
        x, y = -1.0 + i * 0.03, -0.1 + i * 0.03
        F.b2(mb, x - w / 2, x + w / 2, y - 0.2, y + 0.2, z, z + 0.1, col, top=PAPER_D if i == 2 else col, skip=("-z",))
        z += 0.1
    # the banker's lamp
    F.cyl(mb, 0.98, 0.1, 0.8, 0.84, 0.16, 0.12, 8, BRASS_D, bottom=False)
    F.beam(mb, (0.98, 0.1, 0.84), (0.98, 0.1, 1.28), 0.04, BRASS)
    pts = [(-0.14, 1.4), (0.14, 1.4), (0.2, 1.26), (0.16, 1.22), (-0.16, 1.22), (-0.2, 1.26)]
    for i in range(6):
        p, q = pts[i], pts[(i + 1) % 6]
        col = BULB if i == 3 else GREEN
        mb.face([(0.66, 0.1 + p[0], p[1]), (1.3, 0.1 + p[0], p[1]), (1.3, 0.1 + q[0], q[1]), (0.66, 0.1 + q[0], q[1])], col, away=(0.98, 0.1, 1.3))
    for x, nx in ((0.66, -1), (1.3, 1)):
        mb.face([(x, 0.1 + p[0], p[1]) for p in pts], BRASS, hint=(nx, 0, 0))


# ------------------------------------------------------------------ the great globe on its stand (1.66 x 1.66 x 2.16); its ball turns (1.2 m)
def globe_stand(mb):
    col, cen = "#5E3419", 1.45
    for i in range(4):
        a = math.radians(i * 90)
        c, d = math.cos(a), math.sin(a)
        F.beam(mb, (0.75 * c, 0.75 * d, 0.03), (0.14 * c, 0.14 * d, 0.66), 0.1, col)
        F.b2(mb, 0.75 * c - 0.08, 0.75 * c + 0.08, 0.75 * d - 0.08, 0.75 * d + 0.08, 0.0, 0.05, BRASS_D, skip=("-z",))
    F.cyl(mb, 0, 0, 0.62, 0.74, 0.2, 0.17, 8, WOOD_B, bottom=False)
    # the post up to the meridian, and the meridian all round the ball in the X-Z plane
    F.cyl(mb, 0, 0, 0.74, cen - 0.68, 0.05, 0.05, 6, BRASS_D, bottom=False)
    n, r0, r1, w = 20, 0.65, 0.71, 0.03

    def at(r, i, y):
        t = 2 * math.pi * i / n
        return (r * math.cos(t), y, cen + r * math.sin(t))

    for i in range(n):
        j = i + 1
        mb.face([at(r1, i, -w), at(r1, j, -w), at(r0, j, -w), at(r0, i, -w)], BRASS, hint=(0, -1, 0))
        mb.face([at(r1, i, w), at(r1, j, w), at(r0, j, w), at(r0, i, w)], BRASS, hint=(0, 1, 0))
        mb.face([at(r1, i, -w), at(r1, j, -w), at(r1, j, w), at(r1, i, w)], BRASS_D, away=(0, 0, cen))
        mb.face([at(r0, i, -w), at(r0, j, -w), at(r0, j, w), at(r0, i, w)], BRASS_D, hint=(-math.cos(2 * math.pi * (i + 0.5) / n), 0, -math.sin(2 * math.pi * (i + 0.5) / n)))


def globe_ball(mb):
    rng = random.Random(9)
    nlat, nlon, r = 8, 14, 0.6
    sea, lands = "#2F4468", ("#B5A784", "#A38D3E", "#8D8770", "#C46A45")
    blobs = [(rng.uniform(0.2, 0.8), rng.uniform(0, 1), rng.choice(lands)) for _ in range(7)]

    def col(i, j):
        la, lo = (i + 0.5) / nlat, (j + 0.5) / nlon
        for bl, bo, c in blobs:
            dlo = min(abs(lo - bo), 1 - abs(lo - bo))
            if (la - bl) ** 2 * 3 + dlo ** 2 * 4 < 0.05:
                return c
        return sea

    def P(i, j):
        a = math.pi * i / nlat - math.pi / 2
        b = 2 * math.pi * j / nlon
        return (r * math.cos(a) * math.cos(b), r * math.cos(a) * math.sin(b), r * math.sin(a))

    for i in range(nlat):
        for j in range(nlon):
            c = col(i, j)
            k = (j + 1) % nlon
            if i == 0:
                mb.face([P(0, 0), P(1, k), P(1, j)], c, away=(0, 0, 0))
            elif i == nlat - 1:
                mb.face([P(nlat, 0), P(i, j), P(i, k)], c, away=(0, 0, 0))
            else:
                mb.face([P(i, j), P(i, k), P(i + 1, k), P(i + 1, j)], c, away=(0, 0, 0))


# ------------------------------------------------------------------ a giant's pile of books (1.8 x 1.4 x 1.2)
def book_pile(mb):
    spec = [(0.0, 0.0, 1.8, 1.4, 0.34, "#6E2330"), (0.08, -0.05, 1.5, 1.14, 0.3, "#1A2E4D"), (-0.1, 0.06, 1.2, 0.96, 0.28, "#5E6B3C"), (0.05, 0.0, 0.9, 0.7, 0.28, "#C46A45")]
    z = 0.0
    for x, y, w, d, h, col in spec:
        hw, hd = w / 2, d / 2
        # the cover, the page block inset on three sides
        F.b2(mb, x - hw, x + hw, y - hd, y + hd, z + h - 0.04, z + h, col, skip=("-z",))
        F.b2(mb, x - hw + 0.03, x + hw - 0.03, y - hd + 0.03, y + hd, z + 0.04, z + h - 0.04, PAPER, skip=("-z", "+z", "+y"))
        F.b2(mb, x - hw, x + hw, y - hd, y + hd, z, z + 0.04, col, skip=("-z",))
        F.b2(mb, x - hw, x + hw, y + hd - 0.05, y + hd, z + 0.04, z + h - 0.04, col, skip=("-z", "+z"))
        z += h


# ------------------------------------------------------------------ a runner for the corridor (5.4 x 3.2 x 0.02)
def rug(mb):
    X, Y = 2.7, 1.6
    ring = ((X, Y, "#7A2024"), (X - 0.2, Y - 0.2, "#D9C79E"), (X - 0.32, Y - 0.32, "#5A1618"), (X - 0.9, Y - 0.8, "#A38D3E"), (X - 1.05, Y - 0.95, "#6E2330"))

    def frame(a, b, col):
        ax, ay = a
        bx, by = b
        for q in (((-ax, -ay), (ax, -ay), (bx, -by), (-bx, -by)), ((ax, -ay), (ax, ay), (bx, by), (bx, -by)),
                  ((ax, ay), (-ax, ay), (-bx, by), (bx, by)), ((-ax, ay), (-ax, -ay), (-bx, -by), (-bx, by))):
            mb.face([(p[0], p[1], 0.02) for p in q], col, hint=UP)

    for i in range(len(ring) - 1):
        frame(ring[i][:2], ring[i + 1][:2], ring[i][2])
    c = ring[-1]
    mb.face([(-c[0], -c[1], 0.02), (c[0], -c[1], 0.02), (c[0], c[1], 0.02), (-c[0], c[1], 0.02)], c[2], hint=UP)
    mb.face([(-X, -Y, 0), (X, -Y, 0), (X, -Y, 0.02), (-X, -Y, 0.02)], "#5A1618", hint=(0, -1, 0))
    mb.face([(-X, Y, 0), (X, Y, 0), (X, Y, 0.02), (-X, Y, 0.02)], "#5A1618", hint=(0, 1, 0))
    mb.face([(-X, -Y, 0), (-X, Y, 0), (-X, Y, 0.02), (-X, -Y, 0.02)], "#5A1618", hint=(-1, 0, 0))
    mb.face([(X, -Y, 0), (X, Y, 0), (X, Y, 0.02), (X, -Y, 0.02)], "#5A1618", hint=(1, 0, 0))


# ------------------------------------------------------------------ the 5 m outer wall: panelling, tall moonlit windows (1 x 8 x 5)
def outer(mb):
    H = 5.0
    for s in (-1, 1):
        S = Side(mb, "x", s)
        S.box(0.16, 0.46, -3.02, 3.02, 0.0, 1.3, WOOD_M, top=WOOD_L, skip=("back", "u-", "u+", "-z"))
        for u in (-2.2, 0.0, 2.2):
            S.box(0.46, 0.475, u - 0.85, u + 0.85, 0.2, 1.1, "#6E4330", skip=("back", "-z"))
        S.face(0.1, -3.02, 3.02, 1.3, 4.4, "#79C3E8")
        for u in (-2.0, -1.0, 0.0, 1.0, 2.0):
            S.box(0.1, 0.2, u - 0.05, u + 0.05, 1.3, 4.4, WOOD_D, skip=("back", "-z", "+z"))
        for z in (2.3, 3.35):
            S.box(0.1, 0.18, -3.02, 3.02, z - 0.04, z + 0.04, WOOD_D, skip=("back", "u-", "u+"))
        S.box(0.1, 0.47, -3.02, 3.02, 4.4, 4.7, WOOD_M, skip=("back", "u-", "u+"))
        S.face(0.42, -3.02, 3.02, 4.7, 4.9, WOOD_B)
    F.b2(mb, -0.49, 0.49, -3.02, 3.02, 4.9, 4.97, WOOD_M, skip=("-y", "+y"))
    for s in (-1, 1):
        pillar(mb, -0.5, 0.5, min(s * 4.0, s * 3.0), max(s * 4.0, s * 3.0), H)


PARTS = [
    ("MazeLibraryWall", wall, (1, 8, 4)),
    ("MazeLibraryBlock", block, (7, 7, 4)),
    ("MazeLibraryFloor", floor, (266, 266, 1)),
    ("MazeLibraryPivot", pivot, (5.9, 0.5, 3.9)),
    ("MazeLibraryPost", post, (0.88, 0.88, 3.92)),
    ("MazeLibraryPivotMark", pivot_mark, (4.6, 2.6, 0.02)),
    ("MazeLibraryLadder", ladder, (1.2, 0.55, 3.7)),
    ("MazeLibraryLamp", lamp, (0.9, 0.55, 0.75)),
    ("MazeLibraryDesk", desk, (3.0, 1.2, 1.4)),
    ("MazeLibraryGlobeStand", globe_stand, (1.66, 1.66, 2.16)),
    ("MazeLibraryGlobeBall", globe_ball, (1.2, 1.2, 1.2)),
    ("MazeLibraryBookPile", book_pile, (1.8, 1.4, 1.2)),
    ("MazeLibraryRug", rug, (5.4, 3.2, 0.02)),
    ("MazeLibraryOuter", outer, (1, 8, 5)),
]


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
        x += dims[0] / 2 + 8
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "dims": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "centre": [round(v, 3) for v in rc], "tris": tris, "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


main()
