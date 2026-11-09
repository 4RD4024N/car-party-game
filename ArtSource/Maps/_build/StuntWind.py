# -*- coding: utf-8 -*-
# AKROBASI YARISI map "Ruzgar Santrali" (docs/MapPlan.md 3.23.4): sea cliffs with turning wind turbines; the jumps cross
# between cliff tops. Parts for the code-built track (Assets/_Game/Scripts/Runtime/Modes/Party/StuntWindTrack.cs).
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/StuntWind.py
# Out: Assets/_Game/Art/Resources/Party/StuntWind*.fbx, ArtSource/Maps/StuntWind.blend, ArtSource/Maps/_build/StuntWind_report.json
# dims (X, Y, Z) = ArenaKit box (x, z, y). Blender +X = box +X and Blender +Y = box +Z once ArenaKit has turned the model.
# Numbers the C# repeats (constants there): the tower's hub height and hub offset, the rotor's box and where its hub sits
# in that box, the sock's pivot, the fan's sizes, the cliff top's share of the base.
import bpy, math, os, sys, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism, beam = F.b2, F.cyl, F.pprism, F.beam

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "StuntWind.blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "StuntWind_report.json")

# ---- palette cells
ROCK, ROCK_L, ROCK_D, ROCK_DD, ROCK_P = "7d746a", "8d8478", "665c52", "5b5146", "9e9c94"
SOIL, GRASS, GRASS_L, GRASS_D = "66543d", "579940", "6fa84a", "3f7a3a"
FOAM, FOAM_D = "f0ece0", "cfc8b6"
WHITE, WHITE_L, GREY = "e6e6ea", "f2f2f7", "b6bdc4"
RED, YEL, YEL_D = "cc1f1a", "f5cc1a", "d9b226"
STEEL, STEEL_D, DARK = "5a5f66", "3a3c41", "26262e"
RUST = "8c3d24"
CONC, CONC_L, CONC_D = "b0afa8", "c8c7c0", "8c8c8c"
SEA_A, SEA_B, SEA_C, SEA_D = "3380bf", "4f7fb0", "4c73b2", "58a6b8"
GLASS, LAMP = "3b4f60", "ffe27a"


def ring_pts(cx, cy, rx, ry, n, rot=0.0):
    return [(cx + rx * math.cos(rot + 2 * math.pi * i / n), cy + ry * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]


def rock(mb, X, Y, H, seed, n, profile, cols, top_cols, ledges=10, tufts=6):
    """A rock stack: rings of a lumpy n-gon. profile: (z share, width share); the bottom ring fills X by Y exactly and the
    last ring lies at H with a flat grass top."""
    rnd = random.Random(seed)
    # A lump per corner, the same up the height with some wander, so the strata read as one rock.
    lump = [0.88 + 0.12 * rnd.random() for _ in range(n)]
    base = ring_pts(0, 0, 1, 1, n, 0.2)
    base = [(p[0] * lump[i], p[1] * lump[i]) for i, p in enumerate(base)]
    # Fill the box exactly: the bottom ring's extremes on its sides.
    x0, x1 = min(p[0] for p in base), max(p[0] for p in base)
    y0, y1 = min(p[1] for p in base), max(p[1] for p in base)
    base = [((p[0] - (x0 + x1) / 2) * 2 / (x1 - x0), (p[1] - (y0 + y1) / 2) * 2 / (y1 - y0)) for p in base]
    mx, my = 1.0, 1.0
    rings = []
    for k, (zs, ws) in enumerate(profile):
        pts = []
        for i, p in enumerate(base):
            wander = 1.0 if k == 0 or k == len(profile) - 1 else 0.94 + 0.12 * rnd.random()
            pts.append((p[0] / mx * X / 2 * ws * wander, p[1] / my * Y / 2 * ws * wander, zs * H))
        rings.append(pts)
    for k in range(len(rings) - 1):
        lo, hi = rings[k], rings[k + 1]
        col = cols[k % len(cols)]
        for i in range(n):
            j = (i + 1) % n
            mid = ((lo[i][0] + lo[j][0]) / 2, (lo[i][1] + lo[j][1]) / 2, 0.0)
            shade = col if (i * 7 + k * 3) % 5 else ROCK_D
            mb.face([lo[i], lo[j], hi[j], hi[i]], shade, hint=mid)
    # The top: a rim of soil, the turf in from it, a little inset and a hair lower so no face lies on another.
    top = rings[-1]
    inner = [(p[0] * 0.86, p[1] * 0.86, H) for p in top]
    for i in range(n):
        j = (i + 1) % n
        mb.face([top[i], top[j], inner[j], inner[i]], top_cols[1], hint=(0, 0, 1))
    mb.face(inner, top_cols[0], hint=(0, 0, 1))
    # Ledges and boulders: lumps standing proud of the strata, lower down the wider; tufts at the top, outside the road.
    for k in range(ledges):
        a = 2 * math.pi * rnd.random()
        zs = 0.12 + 0.72 * rnd.random()
        ws = 0.98 * next(p1[1] + (p0[1] - p1[1]) * (p1[0] - zs) / (p1[0] - p0[0]) for p0, p1 in zip(profile, profile[1:]) if p0[0] <= zs <= p1[0])
        c, s = math.cos(a), math.sin(a)
        r = 1.2 + 1.8 * rnd.random()
        cx, cy = c * X / 2 * ws * 0.93, s * Y / 2 * ws * 0.93
        pts = [(cx + r * math.cos(t + a), cy + r * 0.8 * math.sin(t + a)) for t in (0.0, 1.3, 2.6, 3.9, 5.2)]
        cx2 = [(q[0], q[1]) for q in pts]
        zc = zs * H
        pprism(mb, cx2, zc, zc + r * (0.8 + rnd.random()), ROCK_P if k % 2 else ROCK_DD, top=GRASS_D if k % 3 == 0 else ROCK_L)
    for k in range(tufts):
        side = 1 if k % 2 else -1
        y = (-0.75 + 1.5 * (k + 0.5) / tufts) * (Y / 2) * 0.6
        x = side * (8.0 + 1.0 * rnd.random())
        pprism(mb, F.octagon(x, y, 0.5 + 0.4 * rnd.random(), 5, rnd.random()), H - 0.02, H + 0.7, top_cols[2], top=top_cols[2], bottom=False)


# Cliff top's width is the last share: 0.66 of the base (the C# keeps the road inside it).
STACK = [(0.0, 1.0), (0.05, 0.96), (0.2, 0.86), (0.42, 0.78), (0.62, 0.74), (0.8, 0.70), (0.92, 0.68), (1.0, 0.66)]
STACK_B = [(0.0, 1.0), (0.05, 0.94), (0.17, 0.90), (0.36, 0.80), (0.5, 0.78), (0.72, 0.72), (0.9, 0.70), (1.0, 0.66)]
STRATA = [FOAM, ROCK_DD, ROCK_D, ROCK, ROCK_L, ROCK, ROCK_P]


def make_cliff(mb):
    rock(mb, 30.0, 34.0, 70.0, 11, 14, STACK, STRATA, (GRASS, SOIL, GRASS_D))


def make_cliff_b(mb):
    rock(mb, 30.0, 34.0, 70.0, 23, 12, STACK_B, [FOAM, ROCK_DD, ROCK_L, ROCK_D, ROCK_P, ROCK, ROCK_L], (GRASS_L, SOIL, GRASS))


def make_headland(mb):
    # The far coast: 170 x 320 x 80, a long ragged block. Turbines stand on its top (z = 80, turf out to about 0.6 of the size).
    rnd = random.Random(5)
    n = 18
    rings = []
    prof = [(0.0, 1.0), (0.04, 0.97), (0.18, 0.88), (0.4, 0.8), (0.65, 0.72), (0.85, 0.66), (1.0, 0.6)]
    base = []
    for i in range(n):
        a = 2 * math.pi * i / n
        # A superellipse: a blunt block, not an egg.
        c, s = math.cos(a), math.sin(a)
        e = 0.55
        x = math.copysign(abs(c) ** e, c)
        y = math.copysign(abs(s) ** e, s)
        l = 0.9 + 0.1 * rnd.random()
        base.append((x * l, y * l))
    mx, my = max(abs(p[0]) for p in base), max(abs(p[1]) for p in base)
    cols = [FOAM, ROCK_DD, ROCK_D, ROCK, ROCK_L, ROCK_P]
    for k, (zs, ws) in enumerate(prof):
        rings.append([(p[0] / mx * 85 * ws * (1.0 if k in (0, len(prof) - 1) else 0.96 + 0.08 * rnd.random()),
                       p[1] / my * 160 * ws * (1.0 if k in (0, len(prof) - 1) else 0.96 + 0.08 * rnd.random()), zs * 80.0) for p in base])
    for k in range(len(rings) - 1):
        lo, hi = rings[k], rings[k + 1]
        for i in range(n):
            j = (i + 1) % n
            mid = ((lo[i][0] + lo[j][0]) / 2, (lo[i][1] + lo[j][1]) / 2, 0.0)
            mb.face([lo[i], lo[j], hi[j], hi[i]], cols[k] if (i + k) % 4 else ROCK_D, hint=mid)
    top = rings[-1]
    inner = [(p[0] * 0.9, p[1] * 0.9, 80.0) for p in top]
    for i in range(n):
        j = (i + 1) % n
        mb.face([top[i], top[j], inner[j], inner[i]], SOIL, hint=(0, 0, 1))
    mb.face(inner, GRASS_D, hint=(0, 0, 1))


def make_turbine(mb):
    # 8 x 12 x 92.5: the tower and nacelle (the rotor is its own part). The hub's axis: z = 90 about the base, y = +6.65 the
    # rotor's back; the tower stands at x = y = 0, so the box's middle is the tower's axis.
    n = 16
    cyl(mb, 0, 0, 0.0, 5.0, 3.3, 3.1, n, YEL, top=YEL_D, bottom=False)
    # The access deck on the transition piece, with its rail posts.
    cyl(mb, 0, 0, 4.7, 5.25, 4.0, 4.0, n, STEEL, top=GREY)
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        x, y = 3.8 * math.cos(a), 3.8 * math.sin(a)
        b2(mb, x - 0.05, x + 0.05, y - 0.05, y + 0.05, 5.2, 6.3, YEL_D, skip=("-z",))
    # The tower in three drums, each a hair inside the last.
    cyl(mb, 0, 0, 5.2, 34.0, 2.3, 1.95, n, WHITE, top=GREY, bottom=False)
    cyl(mb, 0, 0, 33.9, 62.0, 1.93, 1.65, n, WHITE_L, top=GREY, bottom=False)
    cyl(mb, 0, 0, 61.9, 87.6, 1.63, 1.35, n, WHITE, top=GREY, bottom=False)
    # A red band and a lit door low on the tower.
    cyl(mb, 0, 0, 74.0, 78.0, 1.62, 1.5, n, RED, top=RED, bottom=False, rot=0.1)
    b2(mb, -0.6, 0.6, 2.27, 2.5, 6.0, 8.2, DARK, skip=("-y",))
    # The nacelle: a long white box with a darker belly and a cooler on its back.
    b2(mb, -1.6, 1.6, -5.2, 5.0, 87.5, 92.0, WHITE_L, top=WHITE)
    b2(mb, -1.3, 1.3, -6.0, -5.1, 88.0, 91.5, GREY, skip=("+y",))
    b2(mb, -1.72, 1.72, -3.6, 3.4, 87.1, 88.5, STEEL_D)
    b2(mb, -1.1, 1.1, -4.6, -1.8, 91.95, 92.42, GREY, skip=("-z",))
    # The bearing the rotor turns on.
    F.cylY(mb, 0, 90.0, 4.9, 6.0, 1.1, 12, STEEL, cap=STEEL_D)
    # A red aviation lamp.
    b2(mb, 0.5, 0.9, -4.3, -3.9, 92.4, 92.5, RED, skip=("-z",))


def blade(mb, a, R):
    # One blade in the rotor's plane (x, z), along the angle a from +Z toward +X.
    d = Vector((math.sin(a), 0, math.cos(a)))
    s = Vector((math.cos(a), 0, -math.sin(a)))
    stations = [(1.2, 0.7), (4.5, 1.25), (12.0, 1.05), (22.0, 0.6), (27.0, 0.38), (R, 0.2)]
    for k in range(len(stations) - 1):
        r0, w0 = stations[k]
        r1, w1 = stations[k + 1]
        col = RED if r0 >= 22.0 else WHITE_L
        # A flat diamond section: leading edge in y, so it catches the light as it turns.
        pts0 = [d * r0 + s * w0, d * r0 + Vector((0, 0.32 - 0.22 * r0 / R, 0)), d * r0 - s * w0, d * r0 - Vector((0, 0.32 - 0.22 * r0 / R, 0))]
        pts1 = [d * r1 + s * w1, d * r1 + Vector((0, 0.32 - 0.22 * r1 / R, 0)), d * r1 - s * w1, d * r1 - Vector((0, 0.32 - 0.22 * r1 / R, 0))]
        c = d * ((r0 + r1) / 2)
        for i in range(4):
            j = (i + 1) % 4
            mb.face([tuple(pts0[i]), tuple(pts0[j]), tuple(pts1[j]), tuple(pts1[i])], col if i % 2 == 0 else (GREY if col == WHITE_L else RED), away=tuple(c))
    tip = d * R
    p1 = [d * R + s * 0.2, d * R + Vector((0, 0.1, 0)), d * R - s * 0.2, d * R - Vector((0, 0.1, 0))]
    mb.face([tuple(q) for q in p1], RED, away=tuple(tip - d))


def make_rotor(mb):
    # 52.16 x 3.2 x 45.17; the hub at the origin, its nose toward +Y; one blade straight up. The box's middle is 7.415 above
    # the hub (the C# puts the box there on a pivot at the hub).
    R = 30.0
    for k in range(3):
        blade(mb, 2 * math.pi * k / 3, R)
    F.cylY(mb, 0, 0, -1.6, 0.5, 1.5, 14, WHITE, cap=GREY)
    # The spinner's nose: a cone from the drum to the front.
    n = 14
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        p0 = (1.45 * math.cos(a0), 0.49, 1.45 * math.sin(a0))
        p1 = (1.45 * math.cos(a1), 0.49, 1.45 * math.sin(a1))
        q0 = (0.4 * math.cos(a0), 1.6, 0.4 * math.sin(a0))
        q1 = (0.4 * math.cos(a1), 1.6, 0.4 * math.sin(a1))
        mb.face([p0, p1, q1, q0], WHITE_L, away=(0, 0, 0))
    mb.face([(0.4 * math.cos(2 * math.pi * i / n), 1.6, 0.4 * math.sin(2 * math.pi * i / n)) for i in range(n)], RED, hint=(0, 1, 0))


def make_rail(mb):
    # 0.62 x 6 x 0.62 riding on the road's rail: a steel beam on two posts with a red-and-white marker in the middle.
    for y in (-2.2, 2.2):
        b2(mb, -0.08, 0.08, y - 0.08, y + 0.08, 0.0, 0.34, STEEL_D, skip=("-z",))
    b2(mb, -0.16, 0.16, -3.0, 3.0, 0.3, 0.5, GREY, top=WHITE)
    b2(mb, -0.31, 0.31, -0.2, 0.2, 0.0, 0.36, WHITE_L, skip=("-z",))
    b2(mb, -0.2, 0.2, -0.24, 0.24, 0.48, 0.62, RED, skip=("-z",))


def make_pier(mb):
    # 9 x 4 x 60: a pale concrete bent under the road. Long ways it stretches with the height the C# asks for.
    for sx in (-1, 1):
        # A leg leaning in to the head: tapered, so nothing lies along the next bent's faces.
        x0, x1 = sx * 3.6, sx * 2.9
        pts_low = [(x0 - 0.8, -1.4), (x0 + 0.8, -1.4), (x0 + 0.8, 1.4), (x0 - 0.8, 1.4)]
        pts_top = [(x1 - 0.6, -1.0), (x1 + 0.6, -1.0), (x1 + 0.6, 1.0), (x1 - 0.6, 1.0)]
        for i in range(4):
            j = (i + 1) % 4
            mb.face([(pts_low[i][0], pts_low[i][1], 0), (pts_low[j][0], pts_low[j][1], 0), (pts_top[j][0], pts_top[j][1], 57.5), (pts_top[i][0], pts_top[i][1], 57.5)], CONC,
                    away=(sx * 3.2, 0, 30))
    # Ties between the legs, darker at the foot.
    for z, col, h in ((8.0, RUST, 1.4), (22.0, CONC_D, 1.1), (36.0, CONC_D, 1.0), (49.0, CONC_D, 0.9)):
        t = z / 57.5
        half = 3.6 + (2.9 - 3.6) * t - 0.5
        b2(mb, -half, half, -0.75, 0.75, z, z + h, col, skip=("+x", "-x"))
    # The head that carries the road.
    b2(mb, -4.5, 4.5, -2.0, 2.0, 57.5, 60.0, CONC_L, top=CONC_D)
    # A yellow tide band at the waterline.
    for sx in (-1, 1):
        cx = sx * 3.6
        b2(mb, cx - 0.95, cx + 0.95, -1.55, 1.55, 0.0, 3.0, YEL_D, top=STEEL_D, skip=("-z",))


def make_sweeper(mb):
    # 10.2 x 0.9 x 1.2: a spare turbine blade on the road, bolted to a hub, white with red ends.
    pts = [(-5.1, -0.15), (-1.0, -0.45), (1.0, -0.45), (5.1, -0.15), (5.1, 0.15), (1.0, 0.45), (-1.0, 0.45), (-5.1, 0.15)]
    n = len(pts)
    for z0, z1, col, lo, hi in ((0.0, 1.2, WHITE_L, -3.6, 3.6),):
        pprism(mb, [(p[0] * 3.6 / 5.1, p[1]) for p in pts], z0, z1, col, top=WHITE)
    for sx in (-1, 1):
        x0, x1 = (3.5, 5.1) if sx > 0 else (-5.1, -3.5)
        y0 = 0.28 if sx else 0
        pprism(mb, [(x0, -0.32), (x1, -0.15), (x1, 0.15), (x0, 0.32)] if sx > 0 else [(x0, -0.15), (x1, -0.32), (x1, 0.32), (x0, 0.15)], 0.08, 1.12, RED, top=RED)


def make_sea(mb):
    # 1020 x 1400 x 1.2: a faceted sea, the swell only a little over a metre, in four blues. Nothing else lies at its height.
    nx, ny = 34, 46
    X, Y = 1020.0, 1400.0
    rnd = random.Random(9)
    h = [[rnd.random() for _ in range(ny + 1)] for _ in range(nx + 1)]
    # Keep the corners at the top and bottom of the range: the box is exact.
    h[0][0], h[nx][0] = 0.0, 1.0
    cols = [SEA_A, SEA_B, SEA_C, SEA_D]

    def v(i, j):
        return (-X / 2 + X * i / nx, -Y / 2 + Y * j / ny, h[i][j] * 1.2)

    for i in range(nx):
        for j in range(ny):
            a, b, c, d = v(i, j), v(i + 1, j), v(i + 1, j + 1), v(i, j + 1)
            mb.face([a, b, c], cols[(i * 3 + j * 5) % 4], hint=(0, 0, 1))
            mb.face([a, c, d], cols[(i * 5 + j * 3 + 1) % 4], hint=(0, 0, 1))


def make_sock_pole(mb):
    # 0.5 x 0.5 x 7.5: the mast; the sock turns on a pivot at its top (the C#).
    pprism(mb, F.octagon(0, 0, 0.25, 8), 0.0, 1.4, STEEL_D, top=STEEL)
    pprism(mb, F.octagon(0, 0, 0.13, 8), 1.3, 7.2, WHITE, top=GREY, bottom=False)
    pprism(mb, F.octagon(0, 0, 0.19, 8), 7.1, 7.5, RED, top=RED, bottom=False)


def make_sock(mb):
    # 1.2 x 4.4 x 1.14: a striped sock along +Y from its mouth at y = -2.2 (the C#'s pivot is at the mouth).
    n = 10
    stations = [(-2.2, 0.6, RED), (-1.3, 0.5, WHITE_L), (-0.4, 0.42, RED), (0.5, 0.34, WHITE_L), (1.4, 0.27, RED), (2.2, 0.2, None)]
    for k in range(len(stations) - 1):
        y0, r0, col = stations[k]
        y1, r1, _ = stations[k + 1]
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            mb.face([(r0 * math.cos(a0), y0, r0 * math.sin(a0)), (r0 * math.cos(a1), y0, r0 * math.sin(a1)),
                     (r1 * math.cos(a1), y1, r1 * math.sin(a1)), (r1 * math.cos(a0), y1, r1 * math.sin(a0))], col,
                    away=(0, (y0 + y1) / 2, 0))
    # The mouth's ring, so it reads from behind as well.
    mb.face([(0.6 * math.cos(2 * math.pi * i / n), -2.2, 0.6 * math.sin(2 * math.pi * i / n)) for i in range(n)], DARK, hint=(0, -1, 0))


def make_fan(mb):
    # 22 x 22 x 4: the vent's housing, a ring set on a rock; the blades turn inside it (StuntWindFanBlades).
    n = 24
    R0, R1 = 11.0, 9.6
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        o0, o1 = (R0 * math.cos(a0), R0 * math.sin(a0)), (R0 * math.cos(a1), R0 * math.sin(a1))
        n0, n1 = (R1 * math.cos(a0), R1 * math.sin(a0)), (R1 * math.cos(a1), R1 * math.sin(a1))
        col = YEL if i % 2 == 0 else DARK
        mb.face([(o0[0], o0[1], 0), (o1[0], o1[1], 0), (o1[0], o1[1], 3.97), (o0[0], o0[1], 3.97)], STEEL, away=(0, 0, 2))
        mb.face([(o0[0], o0[1], 3.97), (o1[0], o1[1], 3.97), (n1[0], n1[1], 3.97), (n0[0], n0[1], 3.97)], col, hint=(0, 0, 1))
        mb.face([(n0[0], n0[1], 0.6), (n1[0], n1[1], 0.6), (n1[0], n1[1], 3.97), (n0[0], n0[1], 3.97)], STEEL_D, hint=(-n0[0] - n1[0], -n0[1] - n1[1], 0))
    # The floor of the duct and the motor post in the middle.
    mb.face([(R1 * math.cos(2 * math.pi * i / n), R1 * math.sin(2 * math.pi * i / n), 0.6) for i in range(n)], DARK, hint=(0, 0, 1))
    pprism(mb, F.octagon(0, 0, 1.2, 8), 0.6, 2.0, STEEL, top=GREY, bottom=False)
    # Lamps round the rim.
    for k in range(6):
        a = 2 * math.pi * k / 6 + 0.13
        x, y = 10.3 * math.cos(a), 10.3 * math.sin(a)
        pprism(mb, F.octagon(x, y, 0.3, 6), 3.9, 4.0, LAMP, top=LAMP, bottom=False)


def make_fan_blades(mb):
    # 17.43 x 18.4 x 0.8 about the middle: six blades, an even count, so the box's middle is the axis.
    for k in range(6):
        a = 2 * math.pi * k / 6 + math.pi / 6
        c, s = math.cos(a), math.sin(a)
        # The tip's corners fix the box; the same radius on each blade.
        r0, r1 = 1.0, 9.2
        w0, w1 = 0.7, 1.5
        tilt = 0.25
        p = lambda r, w, z: (r * c - w * s, r * s + w * c, z)
        for sign in (1, -1):
            mb.face([p(r0, w0, tilt), p(r1, w1, tilt), p(r1, -w1, -tilt), p(r0, -w0, -tilt)], STEEL if k % 2 else GREY, hint=(0, 0, sign))
    pprism(mb, F.octagon(0, 0, 1.1, 8), -0.4, 0.4, DARK, top=YEL)


def make_gull(mb):
    # 2.6 x 1.2 x 0.34: a gull in flight toward +Y; its wings a shallow M.
    pts = [(-1.3, -0.15, 0.17), (-0.55, 0.15, 0.34), (0.0, 0.1, 0.1), (0.55, 0.15, 0.34), (1.3, -0.15, 0.17)]
    back = [(-1.3, -0.3, 0.17), (-0.55, -0.25, 0.34), (0.0, -0.2, 0.1), (0.55, -0.25, 0.34), (1.3, -0.3, 0.17)]
    for i in range(4):
        col = DARK if i in (0, 3) else WHITE_L
        mb.face([pts[i], pts[i + 1], back[i + 1], back[i]], col, hint=(0, 0, 1))
        mb.face([pts[i], pts[i + 1], back[i + 1], back[i]], WHITE, hint=(0, 0, -1))
    # The body.
    b2(mb, -0.1, 0.1, -0.6, 0.6, 0.0, 0.17, WHITE_L)


def make_platform(mb):
    # 26 x 26 x 28: the offshore substation: four legs in the sea, a double deck, a block and a helipad.
    for sx in (-1, 1):
        for sy in (-1, 1):
            pprism(mb, F.octagon(sx * 10.6, sy * 10.6, 1.0, 8), 0.0, 14.1, YEL_D, top=STEEL, bottom=False)
            beam(mb, (sx * 10.6, sy * 10.6 + sx * 0.3, 2.0), (-sx * 10.6 * 0.72, sy * 10.6 + sx * 0.3, 11.5), 0.5, STEEL)
    b2(mb, -13.0, 13.0, -13.0, 13.0, 14.0, 15.2, STEEL_D, top=GREY)
    b2(mb, -9.5, 9.5, -9.5, 9.5, 15.2, 22.0, WHITE, top=GREY, skip=("-z",))
    for k in range(4):
        y = -6.6 + k * 4.4
        b2(mb, 9.48, 9.6, y - 1.2, y + 1.2, 18.0, 20.0, GLASS, skip=("-x",))
        b2(mb, -9.6, -9.48, y - 1.2, y + 1.2, 18.0, 20.0, GLASS, skip=("+x",))
    # The helipad on posts.
    for sx in (-1, 1):
        for sy in (-1, 1):
            b2(mb, sx * 5.0 - 0.3, sx * 5.0 + 0.3, sy * 5.0 - 0.3, sy * 5.0 + 0.3, 21.9, 24.1, STEEL_D, skip=("-z",))
    n = 18
    pprism(mb, F.octagon(0, 0, 8.6, n), 24.0, 24.3, STEEL, top=DARK)
    pprism(mb, F.octagon(0, 0, 7.6, n), 24.3, 24.34, YEL, top=YEL, bottom=False)
    pprism(mb, F.octagon(0, 0, 7.0, n), 24.34, 24.38, DARK, top=DARK, bottom=False)
    for x0, x1, y0, y1 in ((-2.6, -1.6, -3.0, 3.0), (1.6, 2.6, -3.0, 3.0), (-1.6, 1.6, -0.5, 0.5)):
        b2(mb, x0, x1, y0, y1, 24.38, 24.42, WHITE_L, skip=("-z",))
    # The mast with its lamp.
    pprism(mb, F.octagon(-11.5, -11.5, 0.3, 6), 15.2, 28.0, RED, top=LAMP, bottom=False)
    # The corners that fix the box: fenders at deck height, wider than the deck.
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * 12.5, sy * 12.5
            b2(mb, cx - 0.5, cx + 0.5, cy - 0.5, cy + 0.5, 13.6, 13.96, YEL)


PARTS = [
    ("StuntWindTurbine", make_turbine, (8.0, 12.0, 92.5), 900),
    ("StuntWindRotor", make_rotor, (52.16, 3.2, 45.17), 400),
    ("StuntWindCliff", make_cliff, (30.0, 34.0, 70.7), 700),
    ("StuntWindCliffB", make_cliff_b, (30.0, 34.0, 70.7), 700),
    ("StuntWindHeadland", make_headland, (170.0, 320.0, 80.0), 500),
    ("StuntWindRail", make_rail, (0.62, 6.0, 0.62), 80),
    ("StuntWindPier", make_pier, (9.0, 4.0, 60.0), 150),
    ("StuntWindSweeper", make_sweeper, (10.2, 0.9, 1.2), 60),
    ("StuntWindSea", make_sea, (1020.0, 1400.0, 1.2), 3200),
    ("StuntWindSockPole", make_sock_pole, (0.5, 0.5, 7.5), 80),
    ("StuntWindSock", make_sock, (1.2, 4.4, 1.14), 150),
    ("StuntWindFan", make_fan, (22.0, 22.0, 4.0), 320),
    ("StuntWindFanBlades", make_fan_blades, (17.43, 18.4, 0.8), 120),
    ("StuntWindGull", make_gull, (2.6, 1.2, 0.34), 60),
    ("StuntWindPlatform", make_platform, (26.0, 26.0, 28.0), 600),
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
