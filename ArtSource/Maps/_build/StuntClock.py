# -*- coding: utf-8 -*-
# AKROBASI YARISI map "Saat Kulesi" (docs/MapPlan.md 3.23.3): brass and copper clockwork around a climbing spiral.
# Parts for the code-built track (Assets/_Game/Scripts/Runtime/Modes/Party/StuntClockTrack.cs).
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/StuntClock.py
# Out: Assets/_Game/Art/Resources/Party/StuntClock*.fbx, ArtSource/Maps/StuntClock.blend, ArtSource/Maps/_build/StuntClock_report.json
# dims (X, Y, Z) = ArenaKit box (x, z, y). Blender +X = box +X and Blender +Y = box +Z once ArenaKit has turned the model.
# Numbers the C# repeats (kept together there as constants): the gears' tooth count and tip radius, the pendulum's pivot
# and frame heights, the dial's centre and the hand's pivot.
import bpy, math, os, sys, json
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism, beam = F.b2, F.cyl, F.pprism, F.beam

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "StuntClock.blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "StuntClock_report.json")

# ---- palette cells
BRASS, BRASS_L, BRASS_D = "b58a20", "e0b030", "a38d3e"
COPPER, COPPER_L, COPPER_D = "a65c2a", "c9661a", "8a4a24"
BRONZE, BRONZE_D = "4c2b1a", "69391c"
IRON, IRON_D = "3a3c41", "26262e"
PATINA, PATINA_D = "4aa58e", "5f7a6b"
BRICK, BRICK_D, BRICK_L = "8f4230", "7a3e30", "b5553c"
STONE, STONE_L, STONE_D = "b5ad98", "d8d1be", "8a8270"
DIAL, DIAL_D, INK = "f4ecd8", "ebddbe", "1f1f24"
LAMP, LAMP_W = "ffe27a", "fff2bf"


def rad(r, a):
    return r * math.cos(a), r * math.sin(a)


def gear_ring(mb, R, N, h, inner, z0, z1, top, side, in_side=None, bottom=True, fill=None):
    """A toothed ring about the Z axis: tooth k is centred on the angle 2 pi k / N from +X (the C# meshes gears by this)."""
    p = 2 * math.pi / N
    ang = []
    for k in range(N):
        a = k * p
        ang += [(R - h, a - 0.30 * p), (R, a - 0.18 * p), (R, a + 0.18 * p), (R - h, a + 0.30 * p)]
    out = [rad(r, a) for r, a in ang]
    inn = [rad(inner, a) for _, a in ang]
    n = len(out)
    zm = (z0 + z1) / 2
    for i in range(n):
        j = (i + 1) % n
        oi, oj, ii, ij = out[i], out[j], inn[i], inn[j]
        if fill is None:
            mb.face([(oi[0], oi[1], z1), (oj[0], oj[1], z1), (ij[0], ij[1], z1), (ii[0], ii[1], z1)], top, hint=(0, 0, 1))
            if bottom:
                mb.face([(oi[0], oi[1], z0), (oj[0], oj[1], z0), (ij[0], ij[1], z0), (ii[0], ii[1], z0)], top, hint=(0, 0, -1))
            mx, my = (ii[0] + ij[0]) / 2, (ii[1] + ij[1]) / 2
            mb.face([(ii[0], ii[1], z0), (ij[0], ij[1], z0), (ij[0], ij[1], z1), (ii[0], ii[1], z1)], in_side or side, hint=(-mx, -my, 0))
        ex, ey = oj[0] - oi[0], oj[1] - oi[1]
        mb.face([(oi[0], oi[1], z0), (oj[0], oj[1], z0), (oj[0], oj[1], z1), (oi[0], oi[1], z1)], side, hint=(ey, -ex, 0))
    if fill is not None:
        mb.face([(q[0], q[1], z1) for q in out], fill, hint=(0, 0, 1))


def gear(mb, R, N, h, T):
    # Rim +-0.4 T, spokes +-0.2 T, hub to +-0.5 T with a cap: the depths differ, so no face lies on another.
    inner = R - h - max(0.16 * R, 1.6)
    rt = T * 0.4
    gear_ring(mb, R, N, h, inner, -rt, rt, BRASS, BRASS_D, in_side=COPPER_D)
    hub = 0.2 * R
    spokes = 6 if R > 16 else 5
    for k in range(spokes):
        a = 2 * math.pi * (k + 0.5) / spokes
        w = 0.1 * R
        c, s = math.cos(a), math.sin(a)
        # Starting inside the hub, not at its middle, so the spokes never run through one another.
        r0, r1 = hub * 0.82, inner + 0.3
        nx, ny = -s * w / 2, c * w / 2
        pts = [(r0 * c + nx, r0 * s + ny), (r1 * c + nx, r1 * s + ny), (r1 * c - nx, r1 * s - ny), (r0 * c - nx, r0 * s - ny)]
        pprism(mb, pts, -T * 0.2, T * 0.2, COPPER, top=COPPER_L)
    cyl(mb, 0, 0, -T * 0.46, T * 0.46, hub, hub, 16, BRONZE, top=COPPER_D, rot=math.pi / 16)
    for z0, z1 in ((T * 0.44, T * 0.5), (-T * 0.44, -T * 0.5)):
        lo, hi = min(z0, z1), max(z0, z1)
        cyl(mb, 0, 0, lo, hi, hub * 0.5, hub * 0.5, 10, BRASS_L, top=BRASS_L, bottom=True)
    # Rivets on the rim, both faces.
    rr = (R - h + inner) / 2
    count = 12 if R > 16 else 8
    size = 0.035 * R if R > 16 else 0.05 * R
    for k in range(count):
        x, y = rad(rr, 2 * math.pi * (k + 0.25) / count)
        cyl(mb, x, y, rt - 0.02, rt + 0.1, size, size * 0.8, 6, BRONZE_D, bottom=False)
        cyl(mb, x, y, -rt - 0.1, -rt + 0.02, size * 0.8, size, 6, BRONZE_D, bottom=False) if False else None


def make_gear(mb):
    gear(mb, 24.0, 24, 2.4, 3.0)


def make_gear_small(mb):
    gear(mb, 12.0, 12, 2.4, 3.0)


def make_disc(mb):
    # A turntable let into the road: 11.6 across, 6 cm tall; its layers rise 1.5 cm each.
    R = 5.8
    gear_ring(mb, R, 18, 0.45, 0.0, 0.0, 0.03, COPPER, COPPER_D, fill=COPPER)
    ring = []
    for i in range(36):
        ring.append(rad(4.6, 2 * math.pi * i / 36))
    inner = [rad(3.9, 2 * math.pi * i / 36) for i in range(36)]
    for i in range(36):
        j = (i + 1) % 36
        mb.face([(ring[i][0], ring[i][1], 0.045), (ring[j][0], ring[j][1], 0.045), (inner[j][0], inner[j][1], 0.045),
                 (inner[i][0], inner[i][1], 0.045)], BRASS_L, hint=(0, 0, 1))
    # Swept arms, turning the way the disc turns (they show it is moving).
    for k in range(5):
        a = 2 * math.pi * k / 5
        pts = []
        for t in (1.0, 2.2, 3.4):
            pts.append((t, a + 0.16 * t))
        left = [rad(r, b + 0.12) for r, b in pts]
        right = [rad(r, b - 0.12) for r, b in pts]
        for i in range(2):
            mb.face([(left[i][0], left[i][1], 0.045), (left[i + 1][0], left[i + 1][1], 0.045),
                     (right[i + 1][0], right[i + 1][1], 0.045), (right[i][0], right[i][1], 0.045)], BRASS, hint=(0, 0, 1))
    hub = [rad(0.8, 2 * math.pi * i / 12) for i in range(12)]
    mb.face([(q[0], q[1], 0.06) for q in hub], LAMP, hint=(0, 0, 1))


def cyl_y(mb, cx, cz, y0, y1, r, n, col, cap=None):
    F.cylY(mb, cx, cz, y0, y1, r, n, col, cap=cap)


def make_pendulum(mb):
    # Pivot at the origin; bob's middle 16.6 below it: 3.4 x 1.0 x 18.9 (z from -18.3 to +0.6).
    b2(mb, -0.24, 0.24, -0.2, 0.2, -15.6, -0.2, BRONZE)
    for z in (-3.5, -7.5, -11.5):
        b2(mb, -0.36, 0.36, -0.3, 0.3, z - 0.3, z + 0.3, BRASS)
    cyl_y(mb, 0, 0, -0.5, 0.5, 0.6, 12, COPPER, cap=BRASS_L)
    # The bob: a brass lens with a copper boss front and back.
    cyl_y(mb, 0, -16.6, -0.34, 0.34, 1.7, 20, BRASS, cap=BRASS_L)
    cyl_y(mb, 0, -16.6, -0.42, 0.42, 1.25, 16, COPPER, cap=COPPER_L)
    cyl_y(mb, 0, -16.6, -0.5, 0.5, 0.55, 10, BRONZE, cap=LAMP)
    b2(mb, -0.3, 0.3, -0.26, 0.26, -15.3, -14.75, COPPER_D)


def make_frame(mb):
    # 23 x 3 x 22 (z from -1.6, under the road's slab, to 20.4; the road's top is z = 0; the pivot at z = 18.6).
    for y0, y1 in ((-1.5, -0.9), (0.9, 1.5)):
        for sx in (-1, 1):
            x0, x1 = (10.5, 11.5) if sx > 0 else (-11.5, -10.5)
            b2(mb, x0, x1, y0, y1, -1.6, 20.4, COPPER, top=BRONZE)
            # A gusset into the top beam.
            beam(mb, (sx * 10.6, (y0 + y1) / 2, 15.2), (sx * 6.8, (y0 + y1) / 2, 19.3), 0.3, BRONZE)
        b2(mb, -10.5, 10.5, y0, y1, 19.4, 20.4, BRASS, top=BRASS_L, skip=("+x", "-x"))
        b2(mb, -10.5, 10.5, y0, y1, -1.6, -0.9, BRONZE, skip=("+x", "-x"))
    # Ties between the two arches (not in the arm's way, near the posts).
    for sx in (-1, 1):
        for z in (3.0, 8.0, 13.0):
            b2(mb, sx * 11.0 - 0.3, sx * 11.0 + 0.3, -0.9, 0.9, z, z + 0.4, BRONZE_D, skip=("+y", "-y"))
        b2(mb, sx * 8.0 - 0.3, sx * 8.0 + 0.3, -0.9, 0.9, 19.5, 20.2, BRONZE_D, skip=("+y", "-y"))
    # The axle the arm hangs from and its bearings.
    cyl_y(mb, 0, 18.6, -1.5, 1.5, 0.35, 10, IRON, cap=BRASS_L)
    for y0, y1 in ((-1.46, -0.84), (0.84, 1.46)):
        b2(mb, -0.55, 0.55, y0, y1, 18.0, 19.6, BRONZE)
    # Lamps at the top corners (under the beam's top).
    for sx in (-1, 1):
        b2(mb, sx * 11.0 - 0.32, sx * 11.0 + 0.32, -0.9, 0.9, 17.2, 17.9, LAMP, skip=("+y", "-y"))


def make_rail(mb):
    # 0.72 x 6 x 0.5 riding on the road's rail: a riveted brass cap with a toothed crest.
    b2(mb, -0.36, 0.36, -3.0, 3.0, 0.0, 0.3, BRASS, top=BRASS_L)
    for i in range(5):
        y = -2.4 + i * 1.2
        b2(mb, -0.14, 0.14, y - 0.32, y + 0.32, 0.28, 0.5, COPPER, top=COPPER_L, skip=("-z",))


def make_strut(mb):
    # 3.12 x 3.12 x 60: a riveted lattice column. Long ways it stretches with the height the C# asks for.
    for sx in (-1, 1):
        for sy in (-1, 1):
            b2(mb, sx * 1.3 - 0.2, sx * 1.3 + 0.2, sy * 1.3 - 0.2, sy * 1.3 + 0.2, 0, 60, BRONZE)
    for k in range(10):
        z0, z1 = k * 6.0, k * 6.0 + 6.0
        off = 0.08 if k % 2 else 0.0
        # A zigzag on each face; every other run stands a little proud, so where they meet no face lies on another.
        x0, x1 = (-1.25, 1.25) if k % 2 else (1.25, -1.25)
        for sy in (-1, 1):
            beam(mb, (x0, sy * (1.3 + off), z0), (x1, sy * (1.3 + off), z1), 0.16, COPPER_D)
            beam(mb, (sy * (1.3 + off), x0, z0), (sy * (1.3 + off), x1, z1), 0.16, COPPER_D)
        b2(mb, -1.56, 1.56, -1.56, 1.56, z0 + 2.8, z0 + 3.1, BRASS, skip=()) if k % 3 == 0 else None


def ring_quads(mb, c, u, v, n_dir, r0, r1, n, col, seg=48):
    """A flat ring on a plane through c spanned by u, v, facing n_dir."""
    for i in range(seg):
        a0, a1 = 2 * math.pi * i / seg, 2 * math.pi * (i + 1) / seg
        pts = [c + u * (r0 * math.cos(a0)) + v * (r0 * math.sin(a0)), c + u * (r1 * math.cos(a0)) + v * (r1 * math.sin(a0)),
               c + u * (r1 * math.cos(a1)) + v * (r1 * math.sin(a1)), c + u * (r0 * math.cos(a1)) + v * (r0 * math.sin(a1))]
        mb.face([tuple(p) for p in pts], col, hint=tuple(n_dir))


def disc_face(mb, c, u, v, n_dir, r, col, seg=48):
    mb.face([tuple(c + u * (r * math.cos(2 * math.pi * i / seg)) + v * (r * math.sin(2 * math.pi * i / seg))) for i in range(seg)], col, hint=tuple(n_dir))


def drum(mb, c, u, v, n_dir, r, depth, col, cap, seg=48):
    """A short cylinder standing out of a wall: from c back (hidden) to c + n_dir * depth, capped."""
    top = c + n_dir * depth
    for i in range(seg):
        a0, a1 = 2 * math.pi * i / seg, 2 * math.pi * (i + 1) / seg
        d0, d1 = u * math.cos(a0) + v * math.sin(a0), u * math.cos(a1) + v * math.sin(a1)
        mb.face([tuple(c + d0 * r), tuple(c + d1 * r), tuple(top + d1 * r), tuple(top + d0 * r)], col, hint=tuple((d0 + d1)))
    disc_face(mb, top, u, v, n_dir, r, cap, seg)


def dial(mb, c, u, v, n_dir, R, unit):
    """A clock's dial on a wall plane through c: bezel ring, cream face, hour marks, an inner ring, numerals as bars."""
    drum(mb, c - n_dir * (2.0 * unit), u, v, n_dir, R * 1.075, 6.0 * unit, BRASS, BRASS_L, seg=48)   # bezel: its cap is at +4
    face = c + n_dir * (4.0 * unit)
    disc_face(mb, face + n_dir * (0.25 * unit), u, v, n_dir, R, DIAL, seg=48)
    ring_quads(mb, face + n_dir * (0.5 * unit), u, v, n_dir, R * 0.60, R * 0.625, 48, DIAL_D, seg=36)
    ring_quads(mb, face + n_dir * (0.5 * unit), u, v, n_dir, R * 0.96, R * 0.985, 48, INK, seg=48)
    for k in range(60):
        a = 2 * math.pi * k / 60
        d = u * math.cos(a) + v * math.sin(a)
        s = v * math.cos(a) - u * math.sin(a)
        big = k % 5 == 0
        r0, r1 = (R * 0.74, R * 0.94) if big else (R * 0.905, R * 0.945)
        w = (R * 0.035) if big else (R * 0.006)
        if big and k % 15 == 0:
            w *= 1.8
        q = face + n_dir * (0.75 * unit)
        if not big and R < 20:
            continue
        mb.face([tuple(q + d * r0 - s * w), tuple(q + d * r1 - s * w), tuple(q + d * r1 + s * w), tuple(q + d * r0 + s * w)], INK if big else BRONZE, hint=tuple(n_dir))


def make_face(mb):
    # 270 x 60 x 360: the clock tower's great wall, the backdrop. y -30 .. 30; the wall's front y = 26; the dial's middle at
    # z = +30 about the model's centre, radius 110; its numerals at y about 28.3; the hands go at y = 29 (the C#).
    H0, H1 = -180.0, 180.0
    b2(mb, -120, 120, -30, 26, H0, 140, BRICK, top=BRICK_D, skip=("+x", "-x"))
    # Pilasters at the sides and their caps.
    for sx in (-1, 1):
        x0, x1 = (120, 135) if sx > 0 else (-135, -120)
        b2(mb, x0, x1, -30, 29, H0, 150, STONE, top=STONE_D, skip=("+z",))
        for z in (-120, -60, 0, 60, 120):
            b2(mb, x0 - 0.8 if sx > 0 else x0 - 0.8, x1 + 0.8 if sx < 0 else x1 + 0.8, -30.8 + 2.0, 30.0, z, z + 3, STONE_L,
               skip=("+x",) if sx < 0 and False else ())
    # Stone courses across the front.
    b2(mb, -120, 120, 25, 27.5, -96, -91, STONE_L, skip=("+x", "-x", "-y"))
    b2(mb, -120, 120, 25, 27.5, 150 - 8, 150 - 3, STONE_L, skip=("+x", "-x", "-y"))
    # Lit windows in rows under the dial, in stone reveals.
    for row, z in enumerate((-170, -135)):
        for i in range(7):
            x = -96 + i * 32
            b2(mb, x - 11, x + 11, 25.5, 26.6, z - 1.5, z + 29.5, STONE_D, skip=("-y",))
            b2(mb, x - 9, x + 9, 26.4, 26.9, z, z + 28, LAMP if (row + i) % 3 else LAMP_W, skip=("-y",))
            b2(mb, x - 0.4, x + 0.4, 26.7, 27.05, z + 0.2, z + 27.8, IRON_D, skip=("-y",))
    # Round windows on the sides of the wall's rear half.
    # The dial: its bezel's cap stands at y = 30.
    c = Vector((0, 26, 30))
    u, v, n = Vector((1, 0, 0)), Vector((0, 0, 1)), Vector((0, 1, 0))
    dial(mb, c, u, v, n, 110.0, 0.5)
    # Spandrel cogs in the dial's four corners.
    for sx in (-1, 1):
        for sz in (-1, 1):
            cc = Vector((sx * 100, 25.5, 30 + sz * 95))
            drum(mb, cc, u, v, n, 16.0, 1.5, COPPER, BRASS, seg=16)
            drum(mb, cc + n * 1.0, u, v, n, 6.0, 1.3, BRONZE, BRASS_L, seg=12)
    # The roof: a copper gable from z = 150 to the top, with a parapet and a finial block.
    b2(mb, -120, 120, -29, 25.5, 140, 150, STONE_D, skip=("-z", "+z", "+x", "-x"))
    gx, gy0, gy1 = 135.0, -30.0, 30.0
    apex = (0.0, 0.0)
    verts = [(-gx, gy0), (gx, gy0), (gx, gy1), (-gx, gy1)]
    mb.face([(-gx, gy1, 150), (gx, gy1, 150), (40, 8, 176), (-40, 8, 176)], PATINA, hint=(0, 1, 1))
    mb.face([(-gx, gy0, 150), (gx, gy0, 150), (40, -8, 176), (-40, -8, 176)], PATINA_D, hint=(0, -1, 1))
    mb.face([(gx, gy0, 150), (gx, gy1, 150), (40, 8, 176), (40, -8, 176)], PATINA_D, hint=(1, 0, 1))
    mb.face([(-gx, gy0, 150), (-gx, gy1, 150), (-40, 8, 176), (-40, -8, 176)], PATINA_D, hint=(-1, 0, 1))
    mb.face([(-gx, gy0, 150), (gx, gy0, 150), (gx, gy1, 150), (-gx, gy1, 150)], BRONZE_D, hint=(0, 0, -1))
    b2(mb, -40, 40, -8, 8, 176, 178, BRASS, top=BRASS_L, skip=("-z",))
    b2(mb, -6, 6, -4, 4, 177, 180, BRASS_L, skip=("-z",))


def make_hand(mb):
    # 9 x 0.6 x 100: a spade-tipped hand; z from -14 (its tail) to 86; the pivot at z = 0. Faces +Y and -Y (a thin slab).
    pts = [(-1.6, -10), (1.6, -10), (1.6, 58), (4.5, 66), (0.8, 78), (0.0, 86), (-0.8, 78), (-4.5, 66), (-1.6, 58)]
    def prism(pts, y0, y1, col):
        n = len(pts)
        mb.face([(p[0], y1, p[1]) for p in pts], col, hint=(0, 1, 0))
        mb.face([(p[0], y0, p[1]) for p in pts], col, hint=(0, -1, 0))
        for i in range(n):
            a, b = pts[i], pts[(i + 1) % n]
            mb.face([(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])], col, hint=(b[1] - a[1], 0, a[0] - b[0]))
    prism(pts, -0.25, 0.25, INK)
    prism([(-3.2, -14), (3.2, -14), (3.2, -9), (-3.2, -9)], -0.2, 0.2, BRONZE_D)
    cyl_y(mb, 0, 0, -0.3, 0.3, 4.5, 16, BRASS, cap=BRASS_L)


def make_tower(mb):
    # 28 x 28 x 170, the column the spiral climbs around. z = 0 sits below the haze; the model's own z runs 0 .. 170.
    R = 14.0
    rot = math.pi / 8
    H = [(0, 62, BRICK_D), (62, 64, STONE_L), (64, 112, BRICK), (112, 114, STONE_L), (114, 124.5, BRICK_L)]
    for z0, z1, col in H:
        r = R * (0.98 if col == STONE_L else 0.92)
        pprism(mb, F.octagon(0, 0, r, 8, rot), z0, z1, col, top=STONE_D, bottom=False)
    # Brass ribs on the corners.
    for k in range(8):
        a = rot + k * math.pi / 4
        x, y = rad(R * 0.92, a)
        c, s = math.cos(a), math.sin(a)
        pts = [(x - s * 0.5 - c * 0.4, y + c * 0.5 - s * 0.4), (x + s * 0.5 - c * 0.4, y - c * 0.5 - s * 0.4),
               (x + s * 0.5 + c * 0.45, y - c * 0.5 + s * 0.45), (x - s * 0.5 + c * 0.45, y + c * 0.5 + s * 0.45)]
        for z0, z1 in ((0, 61.5), (64.5, 111.5)):
            pprism(mb, pts, z0, z1, COPPER, top=COPPER_D, bottom=False)
    # Lit window slits on the eight faces.
    apothem = R * 0.92 * math.cos(math.pi / 8)
    for k in range(8):
        a = rot + math.pi / 8 + k * math.pi / 4
        c, s = math.cos(a), math.sin(a)
        n, t = Vector((c, s, 0)), Vector((-s, c, 0))
        for z in (20, 34, 48, 72, 86, 100):
            base = n * apothem
            for d, w, col in ((0.06, 1.3, STONE_D), (0.12, 0.8, LAMP)):
                q = base + n * d
                hgt = 4.5 if col == LAMP else 5.1
                mb.face([tuple(q + t * (-w) + Vector((0, 0, z))), tuple(q + t * w + Vector((0, 0, z))),
                         tuple(q + t * w + Vector((0, 0, z + hgt))), tuple(q + t * (-w) + Vector((0, 0, z + hgt)))], col, hint=tuple(n))
    # The clock chamber: square, a dial on each side.
    b2(mb, -R, R, -R, R, 124, 150, STONE, top=STONE_D)
    for vec, u in ((Vector((1, 0, 0)), Vector((0, 1, 0))), (Vector((-1, 0, 0)), Vector((0, -1, 0))),
                   (Vector((0, 1, 0)), Vector((-1, 0, 0))), (Vector((0, -1, 0)), Vector((1, 0, 0)))):
        c = vec * (R - 0.2) + Vector((0, 0, 137))
        # Set into the wall: the drum's cap, then the numerals, stay inside the chamber's 28 m width.
        cc = vec * (R - 0.32) + Vector((0, 0, 137))
        drum(mb, cc, u, Vector((0, 0, 1)), vec, 10.8, 0.25, BRASS, BRASS_L, seg=24)
        p = cc + vec * 0.26
        disc_face(mb, p, u, Vector((0, 0, 1)), vec, 9.8, DIAL, seg=24)
        for k in range(12):
            a = 2 * math.pi * k / 12
            d = u * math.cos(a) + Vector((0, 0, 1)) * math.sin(a)
            s = Vector((0, 0, 1)) * math.cos(a) - u * math.sin(a)
            q = p + vec * 0.015
            mb.face([tuple(q + d * 7.4 - s * 0.32), tuple(q + d * 9.3 - s * 0.32), tuple(q + d * 9.3 + s * 0.32), tuple(q + d * 7.4 + s * 0.32)], INK, hint=tuple(vec))
        # Fixed hands (this little dial only reads the hour).
        q = p + vec * 0.03
        s = Vector((0, 0, 1))
        mb.face([tuple(q - u * 0.3), tuple(q + u * 0.3), tuple(q + u * 0.3 + s * 7.0), tuple(q - u * 0.3 + s * 7.0)], INK, hint=tuple(vec))
        q2 = p + vec * 0.045
        mb.face([tuple(q2 - s * 0.35), tuple(q2 + s * 0.35), tuple(q2 + s * 0.35 + u * 5.0), tuple(q2 - s * 0.35 + u * 5.0)], BRONZE_D, hint=tuple(vec))
    # The copper spire, patinated, to z = 170.
    stages = [(14.0, 150.0), (11.0, 156.0), (6.0, 162.0), (2.0, 168.0)]
    for i in range(len(stages) - 1):
        r0, z0 = stages[i]
        r1, z1 = stages[i + 1]
        cyl(mb, 0, 0, z0 + (0.02 if i == 0 else 0.0), z1, r0 * (1.0 if i else 1.0) * 1.0, r1, 8, PATINA if i % 2 == 0 else PATINA_D, top=PATINA_D, rot=rot, bottom=False)
    cyl(mb, 0, 0, 168, 170, 1.2, 0.3, 8, BRASS_L, top=BRASS_L, bottom=False)


PARTS = [
    ("StuntClockGear", make_gear, (48.0, 48.0, 3.0), 1500),
    ("StuntClockGearSmall", make_gear_small, (24.0, 24.0, 3.0), 1000),
    ("StuntClockDisc", make_disc, (11.6, 11.6, 0.06), 800),
    ("StuntClockPendulum", make_pendulum, (3.4, 1.0, 18.9), 500),
    ("StuntClockFrame", make_frame, (23.0, 3.0, 22.0), 700),
    ("StuntClockRail", make_rail, (0.72, 6.0, 0.5), 150),
    ("StuntClockStrut", make_strut, (3.12, 3.12, 60.0), 900),
    ("StuntClockFace", make_face, (270.0, 60.0, 360.0), 3000),
    ("StuntClockHand", make_hand, (9.0, 0.6, 100.0), 200),
    ("StuntClockTower", make_tower, (28.0, 28.0, 170.0), 3000),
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
