# -*- coding: utf-8 -*-
# DriftTeaKitBuild.py: buildings and structures for the Rize tea terraces (the DriftTea map), a kit the generator can pick from
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/DriftTeaKitBuild.py
# Writes Assets/_Game/Art/Arenas/DriftTeaKit*.fbx, ArtSource/Maps/DriftTeaKitBuild.blend, ArtSource/Maps/_build/DriftTeaKitBuild_report.json
# Same pipeline and palette as DriftTea.py. Blender (x, y, z) arrives as Unity (x, height z, y): model +Y is the part's forward.
# Each FBX is centred on its bounding box; DriftTeaBuilder.Bake() puts the foot at the box's lowest point.
# Parts (x, y, z in metres):
#   DriftTeaKitSerender      4 x 4 x 6          granary on four posts with rat-guard discs; door and ladder on +Y
#   DriftTeaKitHouse         8.6 x 7.8 x 8      stone ground floor, timber-framed white upper floor, balcony on +Y, red tin hip roof
#   DriftTeaKitWeighShed     6 x 4 x 4          leaf collection point: open on +Y, scale, sacks
#   DriftTeaKitBridge        4.5 x 26 x 7.5     single-span humpback, deck runs along Y. Decor only: see META
#   DriftTeaKitWallCornerOut 1.5 x 1.5 x 2.25   DriftTeaWall's section turned 90 degrees, course face on the outside of the turn
#   DriftTeaKitWallCornerIn  2.22 x 2.22 x 2.25 the same, course face on the inside of the turn
#   DriftTeaKitWallEndA/B    0.85 x 2 x 2.25    wall end with its pier at +Y (A) or -Y (B)
#   DriftTeaKitFence         0.2 x 4 x 1.25     two rails, posts at y = -1.9 and 0.1: tiles run on along Y
#   DriftTeaKitFencePost     0.2 x 0.2 x 1.25   the post alone, to close a run
#   DriftTeaKitGate          0.9 x 4 x 2.9      roofed farm gate, two closed leaves: takes one fence tile's place
#   DriftTeaKitFountain      1.5 x 0.8 x 2      roadside stone fountain, trough on +Y
#   DriftTeaKitFactory       40 x 25 x 18       far backdrop: tea factory with sawtooth hall, tower, silos and chimney; front on +Y
# Nothing has a bottom face where it stands on the ground; wall pieces are open where the next tile joins.
import bpy, bmesh, math, os, sys, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
F.OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "DriftTeaKitBuild.blend")
OUT_REPORT = os.path.join(HERE, "DriftTeaKitBuild_report.json")

UP = (0, 0, 1)
# DriftTea.py's colours, so the kit sits beside the hut and the stall
TEA_TOP = ["#78B35E", "#6FAE59", "#6B9E5C", "#78B35E"]
TEA_SIDE = ["#5C9E4D", "#4F8F45", "#4A8A42", "#5E9B4F"]
CONC = ["#9A9A94", "#8E8D86", "#B0AFA8"]
CONC_D = ["#7A7C74", "#6B6E66"]
JOINT = "#45423D"
MOSS = ["#4C7A38", "#4A7838", "#5B9040", "#3F7A3A"]
FERN = ["#579940", "#38853D", "#6FA84A"]
PLANK, PLANK_D, PLANK_L = "#5E4A36", "#4B3524", "#7A5A3C"
BATTEN = "#6B4A2E"
TIN, TIN_D, RUST = "#8A8D92", "#62666C", "#8A4A24"
GLASS, DARK = "#3B4F60", "#2A2A2A"
SACK, SACK2 = "#D8C68A", "#C8B88C"
STONE, STONE_D, STONE_L = "#8C8578", "#7C7F76", "#A89F8C"
PLASTER, PLASTER2, PLASTER3 = "#F0ECE0", "#EBDDBE", "#F4ECD8"
TILE, TILE2, TILE3 = "#AD5233", "#9E402E", "#8F4230"
IRON = "#3A3C41"
STEEL, STEEL_L = "#9AA0A8", "#B6BDC4"
RED, WHITE, GREEN, BRASS, WATER = "#C8403A", "#EFEFEA", "#337342", "#E0B030", "#4F7FB0"

# DriftTea.py wall(): (x, z) of the terrace wall, course face at x = 0, road level at z = 0
SEC = [(0.0, -0.4), (0.02, 0.32), (0.04, 0.9), (0.06, 1.42), (0.11, 1.5), (0.6, 1.5), (0.67, 1.42), (0.72, 0.5), (0.72, -0.4)]


def b2(*a, **k):
    return F.b2(*a, **k)


def proud(mb, side, plane, u0, u1, z0, z1, t, col, top=None, extra=()):
    # a slab standing t off a wall plane, its back face left off
    if side == "+y":
        b2(mb, u0, u1, plane, plane + t, z0, z1, col, top=top, skip=("-y",) + tuple(extra))
    elif side == "-y":
        b2(mb, u0, u1, plane - t, plane, z0, z1, col, top=top, skip=("+y",) + tuple(extra))
    elif side == "+x":
        b2(mb, plane, plane + t, u0, u1, z0, z1, col, top=top, skip=("-x",) + tuple(extra))
    else:
        b2(mb, plane - t, plane, u0, u1, z0, z1, col, top=top, skip=("+x",) + tuple(extra))


def wq(mb, side, plane, u0, u1, z0, z1, col):
    if side in ("+y", "-y"):
        pts = [(u0, plane, z0), (u1, plane, z0), (u1, plane, z1), (u0, plane, z1)]
        hint = (0, 1 if side == "+y" else -1, 0)
    else:
        pts = [(plane, u0, z0), (plane, u1, z0), (plane, u1, z1), (plane, u0, z1)]
        hint = (1 if side == "+x" else -1, 0, 0)
    mb.face(pts, col, hint=hint)


def window(mb, side, plane, uc, w, z0, z1, frame=PLANK_L, mullion=True):
    proud(mb, side, plane, uc - w / 2, uc + w / 2, z0, z1, 0.07, frame)
    proud(mb, side, plane, uc - w / 2 + 0.1, uc + w / 2 - 0.1, z0 + 0.1, z1 - 0.1, 0.09, GLASS)
    if mullion:
        proud(mb, side, plane, uc - 0.04, uc + 0.04, z0 + 0.1, z1 - 0.1, 0.11, frame, extra=("-z", "+z"))


def tri_ellipsoid(mb, c, r, col, nlat=3, nlon=6, colfn=None):
    rings = []
    for i in range(1, nlat):
        a = math.pi * i / nlat - math.pi / 2
        rings.append([(c[0] + r[0] * math.cos(a) * math.cos(2 * math.pi * j / nlon), c[1] + r[1] * math.cos(a) * math.sin(2 * math.pi * j / nlon),
                       c[2] + r[2] * math.sin(a)) for j in range(nlon)])
    bot, top = (c[0], c[1], c[2] - r[2]), (c[0], c[1], c[2] + r[2])
    for j in range(nlon):
        k = (j + 1) % nlon
        fc = colfn(j) if colfn else col
        mb.face([bot, rings[0][k], rings[0][j]], fc, away=c)
        mb.face([top, rings[-1][j], rings[-1][k]], fc, away=c)
        for i in range(len(rings) - 1):
            mb.face([rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j]], fc, away=c)


def leaf_sack(mb, cx, cy, z, rot):
    prof = [(0.26, z), (0.42, z + 0.2), (0.45, z + 0.55), (0.38, z + 0.92), (0.26, z + 1.08)]
    F.revolve(mb, prof, 8, [SACK, SACK2, SACK, SACK2], rot=rot, cx=cx, cy=cy)
    F.cyl(mb, cx, cy, z + 1.08, z + 1.27, 0.26, 0.05, 8, TEA_SIDE[0], top=TEA_TOP[0], rot=rot, bottom=False)


def sheet(i, rng, cols, rust):
    if rust and rng.random() < rust:
        return RUST
    return cols[i % 2]


def strip_face(mb, e0, e1, r0, r1, width, colfn, hint):
    # a roof slope between its eave e0-e1 and its ridge r0-r1, cut into sheets running up the slope
    E0, E1, R0, R1 = Vector(e0), Vector(e1), Vector(r0), Vector(r1)
    U = E1 - E0
    length = U.length
    U /= length
    V = (R0 - E0) - U * (R0 - E0).dot(U)
    V.normalize()
    poly = A.dedupe([(0.0, 0.0), (length, 0.0), ((R1 - E0).dot(U), (R1 - E0).dot(V)), ((R0 - E0).dot(U), (R0 - E0).dot(V))])
    n = max(1, int(round(length / width)))
    for i in range(n):
        p = A.clip_poly(poly, 0, length * i / n, True)
        if len(p) >= 3:
            p = A.clip_poly(p, 0, length * (i + 1) / n, False)
        if len(p) >= 3:
            mb.face([tuple(E0 + U * q[0] + V * q[1]) for q in p], colfn(i), hint=hint)


def hip_roof(mb, x0, x1, y0, y1, z0, z1, width, seed, cols=(TIN, TIN_D), rust=0.1, fascia=0.12, edge=TIN_D):
    rng = random.Random(seed)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    w, d = x1 - x0, y1 - y0
    ze = z0 + fascia
    if w >= d:
        r = (w - d) / 2
        a, b = (cx - r, cy, z1), (cx + r, cy, z1)
        faces = [((x0, y0, ze), (x1, y0, ze), a, b, (0, -1, 1)), ((x1, y1, ze), (x0, y1, ze), b, a, (0, 1, 1)),
                 ((x0, y1, ze), (x0, y0, ze), a, a, (-1, 0, 1)), ((x1, y0, ze), (x1, y1, ze), b, b, (1, 0, 1))]
    else:
        r = (d - w) / 2
        a, b = (cx, cy - r, z1), (cx, cy + r, z1)
        faces = [((x1, y0, ze), (x1, y1, ze), a, b, (1, 0, 1)), ((x0, y1, ze), (x0, y0, ze), b, a, (-1, 0, 1)),
                 ((x0, y0, ze), (x1, y0, ze), a, a, (0, -1, 1)), ((x1, y1, ze), (x0, y1, ze), b, b, (0, 1, 1))]
    for e0, e1, r0, r1, hint in faces:
        strip_face(mb, e0, e1, r0, r1, width, lambda i: sheet(i, rng, cols, rust), hint)
    wq(mb, "-y", y0, x0, x1, z0, ze, edge)
    wq(mb, "+y", y1, x0, x1, z0, ze, edge)
    wq(mb, "-x", x0, y0, y1, z0, ze, edge)
    wq(mb, "+x", x1, y0, y1, z0, ze, edge)
    mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], PLANK_D, hint=(0, 0, -1))


def mono_roof(mb, x0, x1, y0, z0, y1, z1, t, strips, seed, rust=0.1):
    rng = random.Random(seed)
    dx = (x1 - x0) / strips
    for i in range(strips):
        xa, xb = x0 + i * dx, x0 + (i + 1) * dx
        mb.face([(xa, y0, z0), (xb, y0, z0), (xb, y1, z1), (xa, y1, z1)], sheet(i, rng, (TIN, TIN_D), rust), hint=UP)
    mb.face([(x0, y0, z0 - t), (x1, y0, z0 - t), (x1, y1, z1 - t), (x0, y1, z1 - t)], PLANK_D, hint=(0, 0, -1))
    mb.face([(x0, y0, z0 - t), (x1, y0, z0 - t), (x1, y0, z0), (x0, y0, z0)], TIN_D, hint=(0, y0 - y1, 0))
    mb.face([(x0, y1, z1 - t), (x1, y1, z1 - t), (x1, y1, z1), (x0, y1, z1)], TIN_D, hint=(0, y1 - y0, 0))
    for s, x in ((-1, x0), (1, x1)):
        mb.face([(x, y0, z0 - t), (x, y1, z1 - t), (x, y1, z1), (x, y0, z0)], TIN_D, hint=(s, 0, 0))


def gable_y(mb, x0, x1, y0, y1, ze, zr, t, width, seed, rust=0.1):
    rng = random.Random(seed)
    cx = (x0 + x1) / 2
    for s, xe in ((-1, x0), (1, x1)):
        strip_face(mb, (xe, y0, ze), (xe, y1, ze), (cx, y0, zr), (cx, y1, zr), width, lambda i: sheet(i, rng, (TIN, TIN_D), rust), (s, 0, 1))
        mb.face([(xe, y0, ze - t), (xe, y1, ze - t), (cx, y1, zr - t), (cx, y0, zr - t)], PLANK_D, hint=(-s, 0, -1))
        mb.face([(xe, y0, ze - t), (xe, y1, ze - t), (xe, y1, ze), (xe, y0, ze)], TIN_D, hint=(s, 0, 0))
        for h, y in ((-1, y0), (1, y1)):
            mb.face([(xe, y, ze - t), (cx, y, zr - t), (cx, y, zr), (xe, y, ze)], TIN_D, hint=(0, h, 0))


def serender(mb):
    rng = random.Random(31)
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * 1.0, sy * 1.0
            b2(mb, x - 0.27, x + 0.27, y - 0.27, y + 0.27, 0, 0.25, STONE_D, top=STONE, skip=("-z",))
            b2(mb, x - 0.15, x + 0.15, y - 0.15, y + 0.15, 0.25, 1.85, PLANK_D, skip=("-z", "+z"))
            F.cyl(mb, x, y, 1.85, 2.0, 0.5, 0.5, 10, STONE_L, top=STONE, bcol=STONE_D, rot=0.3)
    for y in (-1.0, 1.0):
        b2(mb, -1.6, 1.6, y - 0.14, y + 0.14, 2.0, 2.26, PLANK_D)
    b2(mb, -1.65, 1.65, -1.65, 1.65, 2.26, 2.38, PLANK_L, bot=PLANK_D)
    bw, zf, zt = 1.25, 2.38, 4.2
    for side in ("+y", "-y", "+x", "-x"):
        plane = bw if side[0] == "+" else -bw
        for i in range(5):
            wq(mb, side, plane, -bw + 0.5 * i, -bw + 0.5 * (i + 1), zf, zt, rng.choice((PLANK, PLANK, BATTEN, PLANK_L)))
    for sx in (-1, 1):
        for sy in (-1, 1):
            xa, xb = sorted((sx * (bw - 0.12), sx * (bw + 0.05)))
            ya, yb = sorted((sy * (bw - 0.12), sy * (bw + 0.05)))
            b2(mb, xa, xb, ya, yb, zf, zt, PLANK_D, skip=("-z", "+z"))
    b2(mb, -bw - 0.06, bw + 0.06, -bw - 0.06, bw + 0.06, zt - 0.16, zt, PLANK_D, skip=("+z",))
    proud(mb, "+y", bw, -0.5, 0.5, zf, 3.8, 0.05, PLANK_D, extra=("-z",))
    proud(mb, "+y", bw, -0.4, 0.4, zf, 3.7, 0.08, PLANK_L, extra=("-z",))
    proud(mb, "+y", bw, 0.2, 0.3, 3.0, 3.14, 0.13, IRON)
    for side in ("+x", "-x"):
        plane = bw if side == "+x" else -bw
        proud(mb, side, plane, -0.32, 0.32, 3.2, 3.76, 0.05, PLANK_D)
        proud(mb, side, plane, -0.22, 0.22, 3.3, 3.66, 0.07, DARK)
    # balustrade: solid plank panels under a thick rail, open in front of the door
    e = 1.65
    panels = [(-e, e, -e, -e + 0.08), (-e, -e + 0.08, -e + 0.08, e - 0.08), (e - 0.08, e, -e + 0.08, e - 0.08), (-e, -0.6, e - 0.08, e), (0.6, e, e - 0.08, e)]
    for x0, x1, y0, y1 in panels:
        b2(mb, x0, x1, y0, y1, zf, 3.05, PLANK_L, skip=("-z", "+z"))
        b2(mb, x0 - 0.04, x1 + 0.04, y0 - 0.04, y1 + 0.04, 3.05, 3.15, PLANK_D)
    for x, y in ((-1.58, -1.58), (1.58, -1.58), (-1.58, 1.58), (1.58, 1.58), (-0.6, 1.58), (0.6, 1.58)):
        z0 = zf if abs(x) < 1.0 else 3.15
        b2(mb, x - 0.07, x + 0.07, y - 0.07, y + 0.07, z0, zt, PLANK_D, skip=("-z", "+z"))
    for sx in (-1, 1):
        F.beam(mb, (sx * 0.38, 1.92, 0.07), (sx * 0.38, 1.66, 2.5), 0.12, PLANK_D)
    for k in range(1, 6):
        f = k / 6
        y, z = 1.92 - 0.26 * f, 0.07 + 2.43 * f
        b2(mb, -0.38, 0.38, y - 0.045, y + 0.045, z - 0.045, z + 0.045, PLANK_L, skip=("-x", "+x"))
    hip_roof(mb, -2.0, 2.0, -2.0, 2.0, zt, 5.85, 0.5, 7, rust=0.12)
    F.cyl(mb, 0, 0, 5.78, 6.0, 0.14, 0.08, 6, TIN_D, top=IRON, bottom=False)


def house(mb):
    gx, gy0, gy1 = 3.4, -2.7, 2.5
    b2(mb, -gx - 0.1, gx + 0.1, gy0 - 0.1, gy1 + 0.1, 0, 0.45, STONE_D, skip=("-z",))
    b2(mb, -gx, gx, gy0, gy1, 0.45, 2.8, STONE, skip=("-z", "+z"))
    for sx in (-1, 1):
        for sy, yc in ((-1, gy0), (1, gy1)):
            for k in range(3):
                z = 0.6 + k * 0.72
                lx, ly = (0.62, 0.34) if k % 2 == 0 else (0.34, 0.62)
                xa, xb = sorted((sx * (gx + 0.05), sx * (gx - lx)))
                ya, yb = sorted((yc + sy * 0.05, yc - sy * ly))
                b2(mb, xa, xb, ya, yb, z, z + 0.42, STONE_L)
    proud(mb, "+y", gy1, -0.72, 0.72, 0, 2.3, 0.06, PLANK_D, extra=("-z",))
    proud(mb, "+y", gy1, -0.56, 0.56, 0, 2.14, 0.1, PLANK_L, extra=("-z",))
    proud(mb, "+y", gy1, 0.32, 0.42, 1.0, 1.16, 0.16, IRON)
    b2(mb, -1.0, 1.0, gy1, gy1 + 0.5, 0, 0.18, STONE_L, skip=("-z", "-y"))
    for x in (-2.2, 2.2):
        window(mb, "+y", gy1, x, 0.9, 1.25, 2.15, frame=PLANK_D, mullion=False)
        window(mb, "-y", gy0, x, 0.9, 1.25, 2.15, frame=PLANK_D, mullion=False)
    window(mb, "+x", gx, -0.1, 0.9, 1.25, 2.15, frame=PLANK_D, mullion=False)
    proud(mb, "-x", -gx, -0.9, 0.7, 0.45, 2.3, 0.06, PLANK_D)
    proud(mb, "-x", -gx, -0.76, 0.56, 0.45, 2.16, 0.1, PLANK)

    # upper floor: white infill in a coarse timber grid
    ux, uy0, uy1, z0, z1 = 3.7, -3.0, 2.8, 2.8, 5.6
    b2(mb, -ux - 0.06, ux + 0.06, uy0 - 0.06, uy1 + 0.06, z0, z0 + 0.22, PLANK_D)
    b2(mb, -ux, ux, uy0, uy1, z0 + 0.22, z1, PLASTER, skip=("-z", "+z"))

    def grid(side, plane, a0, a1, n):
        step = (a1 - a0 - 0.16) / n
        for i in range(n + 1):
            u = a0 + i * step
            proud(mb, side, plane, u, u + 0.16, z0 + 0.22, z1, 0.05, PLANK_D, extra=("-z", "+z"))
        for za in (3.85, 4.65):
            proud(mb, side, plane, a0, a1, za, za + 0.14, 0.04, PLANK_D)
        proud(mb, side, plane, a0, a1, z1 - 0.18, z1, 0.06, PLANK_D, extra=("+z",))
        return [a0 + (i + 0.5) * step + 0.08 for i in range(n)]

    front = grid("+y", uy1, -ux, ux, 6)
    back = grid("-y", uy0, -ux, ux, 6)
    right = grid("+x", ux, uy0, uy1, 5)
    left = grid("-x", -ux, uy0, uy1, 5)
    for i in (0, 1, 4, 5):
        window(mb, "+y", uy1, front[i], 0.86, 4.02, 5.3)
    for i in (1, 4):
        window(mb, "-y", uy0, back[i], 0.86, 4.02, 5.3)
    for i in (1, 3):
        window(mb, "+x", ux, right[i], 0.82, 4.02, 5.3)
        window(mb, "-x", -ux, left[i], 0.82, 4.02, 5.3)
    proud(mb, "+y", uy1, -0.62, 0.62, 3.02, 5.15, 0.07, PLANK_D)
    proud(mb, "+y", uy1, -0.48, 0.48, 3.02, 5.02, 0.1, PLANK_L)

    # balcony on posts, under the long front eave
    bx, by = 2.2, 3.9
    b2(mb, -bx, bx, uy1, by, 2.8, 3.02, PLANK_L, bot=PLANK_D, skip=("-y",))
    for sx in (-1, 1):
        x = sx * (bx - 0.14)
        b2(mb, x - 0.24, x + 0.24, by - 0.38, by + 0.1, 0, 0.2, STONE_D, top=STONE, skip=("-z",))
        b2(mb, x - 0.12, x + 0.12, by - 0.26, by - 0.02, 0.2, 2.8, PLANK_D, skip=("-z", "+z"))
        F.beam(mb, (x, by - 0.14, 2.0), (x - sx * 0.8, by - 0.14, 2.8), 0.14, PLANK_D)
    for x in (-bx + 0.11, -0.75, 0.75, bx - 0.11):
        b2(mb, x - 0.09, x + 0.09, by - 0.2, by - 0.02, 3.92, z1, PLANK_D, skip=("-z", "+z"))
    b2(mb, -bx, bx, by - 0.1, by - 0.02, 3.02, 3.8, PLANK, skip=("-z", "+z"))
    b2(mb, -bx - 0.02, bx + 0.02, by - 0.16, by + 0.04, 3.8, 3.92, PLANK_D)
    for sx in (-1, 1):
        xa, xb = sorted((sx * (bx - 0.1), sx * (bx - 0.02)))
        b2(mb, xa, xb, uy1, by - 0.1, 3.02, 3.8, PLANK, skip=("-z", "+z", "-y", "+y"))
        xa, xb = sorted((sx * (bx - 0.16), sx * (bx + 0.02)))
        b2(mb, xa, xb, uy1, by - 0.16, 3.8, 3.92, PLANK_D, skip=("-y", "+y"))

    hip_roof(mb, -4.3, 4.3, -3.6, 4.2, z1, 7.75, 0.72, 5, cols=(TILE, TILE2), rust=0.0, fascia=0.14, edge=TILE3)
    b2(mb, 1.7, 2.3, -1.5, -0.9, 6.2, 7.8, STONE, skip=("-z", "+z"))
    b2(mb, 1.62, 2.38, -1.58, -0.82, 7.8, 8.0, STONE_D)


def weigh_shed(mb):
    b2(mb, -2.8, 2.8, -1.8, 1.8, 0, 0.22, CONC_D[0], top=CONC[2], skip=("-z",))
    for x in (-2.6, 0.0, 2.6):
        b2(mb, x - 0.11, x + 0.11, -1.71, -1.49, 0.22, 2.96, PLANK_D, skip=("-z", "+z"))
    for sx in (-1, 1):
        x = sx * 2.6
        b2(mb, x - 0.11, x + 0.11, 1.49, 1.71, 0.22, 3.55, PLANK_D, skip=("-z", "+z"))
        F.beam(mb, (x, 1.6, 2.75), (x - sx * 0.8, 1.6, 3.55), 0.13, PLANK_D)
    b2(mb, -2.9, 2.9, 1.5, 1.7, 3.55, 3.75, PLANK_L)
    b2(mb, -2.9, 2.9, -1.7, -1.5, 2.96, 3.16, PLANK_L)
    mono_roof(mb, -3.0, 3.0, -2.0, 3.25, 2.0, 4.0, 0.14, 12, 4)
    b2(mb, -2.6, 2.6, -1.66, -1.56, 0.22, 1.5, PLANK, skip=("-z", "+z"))
    b2(mb, -2.66, 2.66, -1.7, -1.52, 1.5, 1.62, PLANK_D)
    b2(mb, -2.65, -2.55, -1.56, 0.2, 0.22, 1.5, PLANK, skip=("-z", "+z", "-y"))
    b2(mb, -2.69, -2.51, -1.52, 0.24, 1.5, 1.62, PLANK_D, skip=("-y",))
    # the scale: steel platform, red column, white dial facing the open side
    b2(mb, -1.9, -0.5, -0.7, 0.7, 0.22, 0.36, IRON, top=STEEL, skip=("-z",))
    b2(mb, -1.3, -1.1, -1.0, -0.8, 0.22, 1.7, RED, skip=("-z", "+z"))
    F.cylY(mb, -1.2, 2.0, -1.02, -0.78, 0.4, 10, RED, cap=WHITE)
    b2(mb, -1.23, -1.17, -0.78, -0.75, 2.0, 2.3, DARK, skip=("-y",))
    zs = 0.22 + 0.34
    for i, (x, y, z) in enumerate(((1.3, -0.95, zs), (2.15, -0.95, zs), (1.72, -0.97, zs + 0.56), (2.1, -0.1, zs))):
        tri_ellipsoid(mb, (x, y, z), (0.44, 0.38, 0.36), SACK, colfn=lambda j: SACK if (j + i) % 2 else SACK2)
    leaf_sack(mb, 0.55, 0.95, 0.22, 0.2)
    leaf_sack(mb, 1.5, 0.75, 0.22, 0.6)


def bridge(mb):
    rng = random.Random(17)
    HW, PX, IN = 2.15, 2.25, 1.75
    PIER, R, RO, L = 2.0, 6.5, 7.05, 13.0
    zc = PIER - 2.5

    def deck(y):
        return 2.3 + 2.15 * (1 + math.cos(math.pi * y / L))

    def intr(y):
        return zc + math.sqrt(max(0.0, R * R - y * y))

    ys = [-L + i for i in range(27)]
    bands = [0.0, 1.3, 2.6, 3.9, 5.2, 6.5, 9.0]
    blocks = {}
    for i in range(26):
        ya, yb = ys[i], ys[i + 1]
        arch = abs((ya + yb) / 2) < 6.0
        la, lb = (intr(ya), intr(yb)) if arch else (0.0, 0.0)
        da, db = deck(ya), deck(yb)
        poly = [(ya, la), (yb, lb), (yb, db + 0.7), (ya, da + 0.7)]
        for k in range(len(bands) - 1):
            p = A.clip_poly(poly, 1, bands[k], True)
            if len(p) >= 3:
                p = A.clip_poly(p, 1, bands[k + 1], False)
            if len(p) < 3:
                continue
            for s in (-1, 1):
                key = (s, k, (i + k % 2) // 2)
                if key not in blocks:
                    blocks[key] = MOSS[1] if k == 0 and rng.random() < 0.35 else rng.choice((STONE, STONE, STONE, STONE_D, STONE_L))
                mb.face([(s * HW, q[0], q[1]) for q in p], blocks[key], hint=(s, 0, 0))
        for s in (-1, 1):
            cop = MOSS[2] if rng.random() < 0.14 else STONE_L
            mb.face([(s * HW, ya, da + 0.7), (s * HW, yb, db + 0.7), (s * PX, yb, db + 0.7), (s * PX, ya, da + 0.7)], STONE_D, hint=(0, 0, -1))
            mb.face([(s * PX, ya, da + 0.7), (s * PX, yb, db + 0.7), (s * PX, yb, db + 0.9), (s * PX, ya, da + 0.9)], STONE_L, hint=(s, 0, 0))
            mb.face([(s * IN, ya, da + 0.9), (s * IN, yb, db + 0.9), (s * PX, yb, db + 0.9), (s * PX, ya, da + 0.9)], cop, hint=UP)
            mb.face([(s * IN, ya, da), (s * IN, yb, db), (s * IN, yb, db + 0.9), (s * IN, ya, da + 0.9)], STONE, hint=(-s, 0, 0))
        mb.face([(-IN, ya, da), (IN, ya, da), (IN, yb, db), (-IN, yb, db)], STONE_D, hint=UP)

    # voussoir ring standing proud of the spandrel, the soffit under it
    th0 = math.asin(2.5 / R)
    n = 13
    for j in range(n):
        ta, tb = th0 + (math.pi - 2 * th0) * j / n, th0 + (math.pi - 2 * th0) * (j + 1) / n
        tm = (ta + tb) / 2
        ia, ib = (R * math.cos(ta), zc + R * math.sin(ta)), (R * math.cos(tb), zc + R * math.sin(tb))
        oa, ob = (RO * math.cos(ta), zc + RO * math.sin(ta)), (RO * math.cos(tb), zc + RO * math.sin(tb))
        col = STONE_L if j % 2 == 0 else CONC[2]
        mb.face([(-PX, ia[0], ia[1]), (PX, ia[0], ia[1]), (PX, ib[0], ib[1]), (-PX, ib[0], ib[1])], CONC_D[0] if j % 2 else STONE_D,
                hint=(0, -math.cos(tm), -math.sin(tm)))
        for s in (-1, 1):
            mb.face([(s * PX, ia[0], ia[1]), (s * PX, ib[0], ib[1]), (s * PX, ob[0], ob[1]), (s * PX, oa[0], oa[1])], col, hint=(s, 0, 0))
            mb.face([(s * HW, oa[0], oa[1]), (s * HW, ob[0], ob[1]), (s * PX, ob[0], ob[1]), (s * PX, oa[0], oa[1])], col,
                    hint=(0, math.cos(tm), math.sin(tm)))
    for th, sy in ((th0, 1), (math.pi - th0, -1)):
        i0, o0 = (R * math.cos(th), zc + R * math.sin(th)), (RO * math.cos(th), zc + RO * math.sin(th))
        for s in (-1, 1):
            mb.face([(s * HW, i0[0], i0[1]), (s * PX, i0[0], i0[1]), (s * PX, o0[0], o0[1]), (s * HW, o0[0], o0[1])], STONE_L,
                    hint=(0, sy * math.sin(th0), -math.cos(th0)))
    for sy in (-1, 1):
        mb.face([(-HW, sy * 6.0, 0), (HW, sy * 6.0, 0), (HW, sy * 6.0, PIER), (-HW, sy * 6.0, PIER)], STONE_D, hint=(0, -sy, 0))
        y, d = sy * L, deck(L)
        mb.face([(-HW, y, 0), (HW, y, 0), (HW, y, d), (-HW, y, d)], STONE, hint=(0, sy, 0))
        for s in (-1, 1):
            mb.face([(s * IN, y, d), (s * HW, y, d), (s * HW, y, d + 0.7), (s * IN, y, d + 0.7)], STONE, hint=(0, sy, 0))
            mb.face([(s * IN, y, d + 0.7), (s * PX, y, d + 0.7), (s * PX, y, d + 0.9), (s * IN, y, d + 0.9)], STONE_L, hint=(0, sy, 0))


def wall_col(i, rng):
    if i == 0:
        return rng.choice(MOSS[:2]) if rng.random() < 0.3 else CONC_D[1]
    if i == 1:
        return rng.choice(CONC)
    if i == 2:
        return rng.choice(MOSS) if rng.random() < 0.45 else rng.choice(CONC)
    if i in (3, 4):
        return rng.choice(MOSS[:3]) if rng.random() < 0.55 else CONC_D[0]
    return CONC_D[rng.randrange(2)]


def wall_run(mb, xf, ta, tb, rng, col=None):
    # the wall's section between two along-values; either may depend on the depth s, which is how a mitre is cut
    fa = ta if callable(ta) else (lambda s: ta)
    fb = tb if callable(tb) else (lambda s: tb)
    tm = (fa(0.36) + fb(0.36)) / 2
    for i in range(len(SEC) - 1):
        a, b = SEC[i], SEC[i + 1]
        pts = [(a[0], fa(a[0]), a[1]), (b[0], fa(b[0]), b[1]), (b[0], fb(b[0]), b[1]), (a[0], fb(a[0]), a[1])]
        mb.face([xf(*p) for p in pts], col or wall_col(i, rng), away=xf(0.36, tm, 0.5))


def moss_lump(mb, xf, tc, ln, s0, s1, k):
    zt = 1.53 + (k % 3) * 0.015
    pts = [(s0, tc - ln * 0.6), (s1 - 0.1, tc - ln), (s1, tc - ln * 0.3), (s1, tc + ln * 0.4), (s1 - 0.12, tc + ln), (s0 + 0.05, tc + ln * 0.5)]
    low = 1.47 if s1 > 0.7 else 1.49
    mb.face([xf(p[0], p[1], zt) for p in pts], MOSS[k % 4], hint=UP)
    n = len(pts)
    mid = xf(sum(p[0] for p in pts) / n, tc, 1.5)
    for i in range(n):
        a, b = pts[i], pts[(i + 1) % n]
        mb.face([xf(a[0], a[1], low), xf(b[0], b[1], low), xf(b[0], b[1], zt), xf(a[0], a[1], zt)], MOSS[(k + 1) % 4], away=mid)


def fern(mb, xf, tc, k):
    sc = 0.5
    for a in (0.3, 1.35, 2.4):
        ds, dt = math.cos(a) * 0.16, math.sin(a) * 0.16
        tip = Vector(xf(sc + 0.12, tc, 1.85 if a == 1.35 else 1.72))
        p0, p1 = Vector(xf(sc - ds, tc - dt, 1.5)), Vector(xf(sc + ds, tc + dt, 1.5))
        nrm = (p1 - p0).cross(tip - p0).normalized()
        mb.face([p0, p1, tip], FERN[k % 3], hint=nrm)
        off = nrm * 0.0008
        mb.face([p0 - off, p1 - off, tip - off], FERN[k % 3], hint=-nrm)


def wall_corner_out(mb):
    rng = random.Random(41)
    L = 1.5
    leg1 = lambda s, t, z: (s, t, z)
    leg2 = lambda s, t, z: (t, -s, z)
    wall_run(mb, leg1, -L, lambda s: -s, rng)
    wall_run(mb, leg2, lambda s: s, L, rng)
    moss_lump(mb, leg1, -1.05, 0.34, 0.26, 0.78, 0)
    moss_lump(mb, leg2, 1.1, 0.3, 0.3, 0.66, 1)
    moss_lump(mb, leg1, -0.42, 0.22, 0.24, 0.4, 2)
    fern(mb, leg2, 0.72, 0)


def wall_corner_in(mb):
    rng = random.Random(44)
    L = 1.5
    leg1 = lambda s, t, z: (s, t, z)
    leg2 = lambda s, t, z: (t, s, z)
    wall_run(mb, leg1, -L, lambda s: s, rng)
    wall_run(mb, leg2, -L, lambda s: s, rng)
    moss_lump(mb, leg1, -0.95, 0.34, 0.24, 0.66, 1)
    moss_lump(mb, leg2, -0.8, 0.3, 0.3, 0.66, 2)
    moss_lump(mb, leg1, 0.3, 0.2, 0.4, 0.62, 3)
    fern(mb, leg1, -0.3, 1)


def wall_end(mb, flip):
    rng = random.Random(43 if flip else 42)
    m = -1.0 if flip else 1.0
    xf = lambda s, t, z: (s, m * t, z)
    wall_run(mb, xf, -1.0, 0.39, rng)
    wall_run(mb, xf, 0.39, 0.45, rng, col=JOINT)
    ya, yb = sorted((m * 0.45, m * 1.0))
    b2(mb, 0.0, 0.85, ya, yb, -0.4, 1.6, CONC[0], skip=("-z", "+z"))
    c = (0.425, (ya + yb) / 2, 1.0)
    lo = [(0.0, ya, 1.6), (0.85, ya, 1.6), (0.85, yb, 1.6), (0.0, yb, 1.6)]
    hi = [(0.1, ya + 0.1, 1.74), (0.75, ya + 0.1, 1.74), (0.75, yb - 0.1, 1.74), (0.1, yb - 0.1, 1.74)]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([lo[i], lo[j], hi[j], hi[i]], CONC[2], away=c)
    mb.face(hi, MOSS[2], hint=UP)
    moss_lump(mb, xf, -0.5, 0.3, 0.26, 0.78, 0 if flip else 2)
    fern(mb, xf, 0.02, 2 if flip else 0)


def fence_post(mb, y, h=1.25):
    b2(mb, -0.1, 0.1, y - 0.1, y + 0.1, 0, h - 0.12, PLANK_D, skip=("-z", "+z"))
    ring = [(-0.1, y - 0.1, h - 0.12), (0.1, y - 0.1, h - 0.12), (0.1, y + 0.1, h - 0.12), (-0.1, y + 0.1, h - 0.12)]
    for i in range(4):
        mb.face([ring[i], ring[(i + 1) % 4], (0, y, h)], PLANK, away=(0, y, h - 0.4))


def fence(mb):
    for y in (-1.9, 0.1):
        fence_post(mb, y)
    b2(mb, -0.04, 0.04, -2.0, 2.0, 0.45, 0.61, PLANK_L)
    b2(mb, -0.04, 0.04, -2.0, 2.0, 0.92, 1.08, PLANK)


def post(mb):
    fence_post(mb, 0.0)


def gate(mb):
    for sy in (-1, 1):
        y = sy * 1.75
        b2(mb, -0.25, 0.25, y - 0.25, y + 0.25, 0, 0.2, STONE_D, top=STONE, skip=("-z",))
        b2(mb, -0.15, 0.15, y - 0.15, y + 0.15, 0.2, 2.25, PLANK_D, skip=("-z", "+z"))
        F.beam(mb, (0, y - sy * 0.15, 1.75), (0, y - sy * 0.65, 2.25), 0.12, PLANK_D)
    b2(mb, -0.13, 0.13, -2.0, 2.0, 2.25, 2.5, PLANK_L)
    b2(mb, -0.06, 0.06, -1.96, 1.96, 2.5, 2.83, PLANK_D, skip=("-z", "+z"))
    gable_y(mb, -0.45, 0.45, -2.0, 2.0, 2.55, 2.9, 0.08, 0.5, 6)
    for sy in (-1, 1):
        ya, yb = (0.02, 1.58) if sy > 0 else (-1.58, -0.02)
        b2(mb, -0.025, 0.025, ya + 0.14, yb - 0.14, 0.29, 1.41, PLANK, skip=("-y", "+y", "-z", "+z"))
        b2(mb, -0.05, 0.05, ya, ya + 0.14, 0.15, 1.55, PLANK_D)
        b2(mb, -0.05, 0.05, yb - 0.14, yb, 0.15, 1.55, PLANK_D)
        b2(mb, -0.05, 0.05, ya + 0.14, yb - 0.14, 0.15, 0.29, PLANK_D, skip=("-y", "+y"))
        b2(mb, -0.05, 0.05, ya + 0.14, yb - 0.14, 1.41, 1.55, PLANK_D, skip=("-y", "+y"))
        hinge, latch = (yb - 0.14, ya + 0.14) if sy > 0 else (ya + 0.14, yb - 0.14)
        F.beam(mb, (0, hinge, 0.29), (0, latch, 1.41), 0.09, PLANK_L, h=0.13)
    b2(mb, -0.075, 0.075, -0.13, 0.13, 0.95, 1.07, IRON)


def fountain(mb):
    yb, yf = -0.4, -0.05
    b2(mb, -0.7, 0.7, yb, yf, 0, 1.6, STONE, skip=("-z", "+z"))
    F.ext_y(mb, [(-0.75, 1.6), (0.75, 1.6), (0.75, 1.74), (0.0, 2.0), (-0.75, 1.74)], [yb, 0.0], lambda e, s: STONE_L, cap0=STONE_L, cap1=STONE_L)
    zc, ri, ro, yp = 1.0, 0.36, 0.5, yf + 0.06
    for sx in (-1, 1):
        xa, xb = sorted((sx * ri, sx * ro))
        proud(mb, "+y", yf, xa, xb, 0.55, zc, 0.06, STONE_L, extra=("-z", "+z"))
    n = 6
    arc = [(math.cos(math.pi * i / n), math.sin(math.pi * i / n)) for i in range(n + 1)]
    for i in range(n):
        a, b = arc[i], arc[i + 1]
        mx, mz = a[0] + b[0], a[1] + b[1]
        mb.face([(ri * a[0], yp, zc + ri * a[1]), (ro * a[0], yp, zc + ro * a[1]), (ro * b[0], yp, zc + ro * b[1]), (ri * b[0], yp, zc + ri * b[1])],
                STONE_L, hint=(0, 1, 0))
        mb.face([(ro * a[0], yf, zc + ro * a[1]), (ro * a[0], yp, zc + ro * a[1]), (ro * b[0], yp, zc + ro * b[1]), (ro * b[0], yf, zc + ro * b[1])],
                STONE_L, hint=(mx, 0, mz))
        mb.face([(ri * a[0], yf, zc + ri * a[1]), (ri * a[0], yp, zc + ri * a[1]), (ri * b[0], yp, zc + ri * b[1]), (ri * b[0], yf, zc + ri * b[1])],
                STONE_L, hint=(-mx, 0, -mz))
    mb.face([(-ri, yf + 0.012, 0.55), (ri, yf + 0.012, 0.55)] + [(ri * a[0], yf + 0.012, zc + ri * a[1]) for a in arc], STONE_D, hint=(0, 1, 0))
    F.cylY(mb, 0.0, 0.9, yf, 0.17, 0.055, 6, BRASS)
    # trough: three walls against the slab, water a little under the rim
    x0, x1, y1, zt, zw = -0.65, 0.65, 0.4, 0.55, 0.42
    xi0, xi1, yi1 = -0.53, 0.53, 0.28
    b2(mb, x0, x1, yf, y1, 0, zt, STONE_D, skip=("-z", "+z", "-y"))
    mb.face([(x0, yf, zt), (xi0, yf, zt), (xi0, y1, zt), (x0, y1, zt)], STONE_L, hint=UP)
    mb.face([(xi1, yf, zt), (x1, yf, zt), (x1, y1, zt), (xi1, y1, zt)], STONE_L, hint=UP)
    mb.face([(xi0, yi1, zt), (xi1, yi1, zt), (xi1, y1, zt), (xi0, y1, zt)], STONE_L, hint=UP)
    wq(mb, "+x", xi0, yf, yi1, zw, zt, STONE)
    wq(mb, "-x", xi1, yf, yi1, zw, zt, STONE)
    wq(mb, "-y", yi1, xi0, xi1, zw, zt, STONE)
    mb.face([(xi0, yf, zw), (xi1, yf, zw), (xi1, yi1, zw), (xi0, yi1, zw)], WATER, hint=UP)


def factory(mb):
    def walls(x0, x1, y0, y1, bands):
        for z0, z1, col in bands:
            wq(mb, "-y", y0, x0, x1, z0, z1, col)
            wq(mb, "+y", y1, x0, x1, z0, z1, col)
            wq(mb, "-x", x0, y0, y1, z0, z1, col)
            wq(mb, "+x", x1, y0, y1, z0, z1, col)

    # hall under a sawtooth roof, its glazing facing -X
    hx0, hx1, hy0, hy1, hz = -20.0, 8.0, -9.0, 7.0, 9.0
    walls(hx0, hx1, hy0, hy1, [(0, 1.4, GREEN), (1.4, 8.4, PLASTER2), (8.4, hz, TIN_D)])
    rng = random.Random(23)
    for k in range(4):
        xa, xb = hx0 + 7.0 * k, hx0 + 7.0 * (k + 1)
        wq(mb, "-x", xa, hy0, hy1, hz, hz + 0.5, PLASTER2)
        wq(mb, "-x", xa, hy0, hy1, hz + 0.5, hz + 2.3, GLASS)
        wq(mb, "-x", xa, hy0, hy1, hz + 2.3, hz + 2.6, TIN_D)
        strip_face(mb, (xb, hy0, hz), (xb, hy1, hz), (xa, hy0, hz + 2.6), (xa, hy1, hz + 2.6), 2.0, lambda i: sheet(i, rng, (TIN, TIN_D), 0.0), (1, 0, 1))
        for h, y in ((-1, hy0), (1, hy1)):
            mb.face([(xa, y, hz), (xb, y, hz), (xa, y, hz + 2.6)], PLASTER2, hint=(0, h, 0))
    for i in range(6):
        x = -17.5 + i * 4.4
        proud(mb, "+y", hy1, x - 1.4, x + 1.4, 5.4, 7.6, 0.1, GLASS)
        proud(mb, "-y", hy0, x - 1.4, x + 1.4, 5.4, 7.6, 0.1, GLASS)
    proud(mb, "+y", hy1, -9.8, -4.2, 0, 4.0, 0.1, TIN_D, extra=("-z",))
    proud(mb, "+y", hy1, -9.4, -4.6, 0, 3.6, 0.16, STEEL, extra=("-z",))
    b2(mb, -16.0, 2.0, hy1, 12.5, 4.3, 4.8, TIN_D, top=TIN, skip=("-y",))
    for x in (-15.4, -7.0, 1.4):
        b2(mb, x - 0.3, x + 0.3, 11.6, 12.2, 0, 4.3, CONC[0], skip=("-z", "+z"))

    # process tower
    tx0, tx1, ty0, ty1, tz = 8.0, 19.9, -9.0, 5.0, 14.0
    walls(tx0, tx1, ty0, ty1, [(0, 1.4, GREEN), (1.4, 13.2, PLASTER), (13.2, tz, TIN_D)])
    hip_roof(mb, tx0, tx1, ty0, ty1, tz, 16.2, 2.0, 9, rust=0.0, fascia=0.3)
    for za in (3.0, 6.6, 10.2):
        for x in (10.5, 14.0, 17.5):
            proud(mb, "+y", ty1, x - 1.1, x + 1.1, za, za + 2.0, 0.1, GLASS)
        for y in (-6.0, -2.0, 2.0):
            proud(mb, "+x", tx1, y - 1.1, y + 1.1, za, za + 2.0, 0.1, GLASS)
    for x in (11.5, 16.5):
        F.cyl(mb, x, 8.6, 0, 10.0, 2.3, 2.3, 10, STEEL_L, bottom=False)
        F.cyl(mb, x, 8.6, 10.0, 11.2, 2.3, 0.4, 10, STEEL, top=TIN_D, bottom=False)

    # brick chimney on its plinth, one white band
    cx, cy = -14.0, -10.5
    b2(mb, cx - 2.0, cx + 2.0, -12.5, -8.5, 0, 4.0, TILE3, top=STONE_L, skip=("-z",))
    rad = lambda z: 1.6 - 0.55 * (z - 4.0) / 12.6
    for z0, z1, col in ((4.0, 9.0, TILE), (9.0, 10.2, PLASTER3), (10.2, 16.6, TILE)):
        F.cyl(mb, cx, cy, z0, z1, rad(z0), rad(z1), 8, col, bottom=False)
    F.cyl(mb, cx, cy, 16.6, 17.2, 1.3, 1.3, 8, PLASTER3, bcol=STONE_L)
    F.cyl(mb, cx, cy, 17.2, 18.0, 1.12, 1.12, 8, TILE2, top=DARK, bottom=False)


PARTS = [
    ("DriftTeaKitSerender", serender, (4.0, 4.0, 6.0)),
    ("DriftTeaKitHouse", house, (8.6, 7.8, 8.0)),
    ("DriftTeaKitWeighShed", weigh_shed, (6.0, 4.0, 4.0)),
    ("DriftTeaKitBridge", bridge, (4.5, 26.0, 7.5)),
    ("DriftTeaKitWallCornerOut", wall_corner_out, (1.5, 1.5, 2.25)),
    ("DriftTeaKitWallCornerIn", wall_corner_in, (2.22, 2.22, 2.25)),
    ("DriftTeaKitWallEndA", lambda mb: wall_end(mb, False), (0.85, 2.0, 2.25)),
    ("DriftTeaKitWallEndB", lambda mb: wall_end(mb, True), (0.85, 2.0, 2.25)),
    ("DriftTeaKitFence", fence, (0.2, 4.0, 1.25)),
    ("DriftTeaKitFencePost", post, (0.2, 0.2, 1.25)),
    ("DriftTeaKitGate", gate, (0.9, 4.0, 2.9)),
    ("DriftTeaKitFountain", fountain, (1.5, 0.8, 2.0)),
    ("DriftTeaKitFactory", factory, (40.0, 25.0, 18.0)),
]
TRI_MAX = {"DriftTeaKitSerender": 1000, "DriftTeaKitHouse": 2500, "DriftTeaKitWeighShed": 1000, "DriftTeaKitBridge": 1500,
           "DriftTeaKitWallCornerOut": 340, "DriftTeaKitWallCornerIn": 340, "DriftTeaKitWallEndA": 340, "DriftTeaKitWallEndB": 340,
           "DriftTeaKitFence": 200, "DriftTeaKitFencePost": 40, "DriftTeaKitGate": 600, "DriftTeaKitFountain": 400, "DriftTeaKitFactory": 4000}

# What the generator needs beyond the size. Points are model coordinates (x, y, z) before centring; the report adds the same
# points as DriftTeaBuilder.Bake() leaves them: Unity (x, height above the foot, z), origin over the box centre.
WALL_NOTE = "Section is DriftTeaWall's: bake with feet -0.4 like the wall tile, the road level is 0.4 above the foot."
META = {
    "DriftTeaKitSerender": {"notes": "Door and ladder face +Y. Stands on four stone pads at x, y = +-1.0."},
    "DriftTeaKitHouse": {"notes": "Balcony and front door face +Y. The roof box is not centred on the walls: see joints.",
                         "joints": {"ground_floor_centre": (0.0, -0.1, 0.0), "front_door": (0.0, 2.5, 0.0)}},
    "DriftTeaKitWeighShed": {"notes": "Open side faces +Y, plank wall at the back. Slab top is 0.22 above the foot."},
    "DriftTeaKitBridge": {"decor_only": True,
                          "notes": "Decor only, no collider is implied; the generator decides. Deck runs along Y, 3.5 wide between parapets. "
                                   "The foot is the stream bed: the deck ends are 2.3 above it, so sink the part 2.3 under the road or bank it meets. "
                                   "Clear span 12 between y = -6 and 6, springing 2.0 above the foot, crown of the arch 6.0, deck crown 6.6, parapet 0.9.",
                          "joints": {"deck_end_back": (0.0, -13.0, 2.3), "deck_end_front": (0.0, 13.0, 2.3), "deck_crown": (0.0, 0.0, 6.6)}},
    "DriftTeaKitWallCornerOut": {"notes": WALL_NOTE + " Course face on the outside of the turn. One wall arrives along +Y with its face on the -X side, "
                                 "the other leaves along +X with its face on the +Y side. Open ends at y = -1.5 and x = 1.5.",
                                 "joints": {"face_corner": (0.0, 0.0, 0.0), "open_end_1_face": (0.0, -1.5, 0.0), "open_end_2_face": (1.5, 0.0, 0.0)}},
    "DriftTeaKitWallCornerIn": {"notes": WALL_NOTE + " Course face on the inside of the turn. One wall arrives along +Y with its face on the -X side, "
                                "the other arrives along +X with its face on the -Y side. Open ends at y = -1.5 and x = -1.5.",
                                "joints": {"face_corner": (0.0, 0.0, 0.0), "open_end_1_face": (0.0, -1.5, 0.0), "open_end_2_face": (-1.5, 0.0, 0.0)}},
    "DriftTeaKitWallEndA": {"notes": WALL_NOTE + " Course face at the box's min x, as the tile. Open end at y = -1, pier closes +Y.",
                            "joints": {"open_end_face": (0.0, -1.0, 0.0)}},
    "DriftTeaKitWallEndB": {"notes": WALL_NOTE + " Course face at the box's min x, as the tile. Open end at y = +1, pier closes -Y.",
                            "joints": {"open_end_face": (0.0, 1.0, 0.0)}},
    "DriftTeaKitFence": {"notes": "Runs along Y, 4 m pitch. Posts at y = -1.9 and 0.1, none at the +Y end: the next tile or DriftTeaKitFencePost closes it.",
                         "joints": {"start": (0.0, -2.0, 0.0), "end": (0.0, 2.0, 0.0)}},
    "DriftTeaKitFencePost": {"notes": "The fence post alone. Put its centre 0.1 past a run's last tile."},
    "DriftTeaKitGate": {"notes": "Runs along Y like the fence and takes one tile's place. Leaves are modelled closed; clear width between posts 3.2."},
    "DriftTeaKitFountain": {"notes": "Trough and spout face +Y, flat back at the box's min y: stand it against a wall or bank."},
    "DriftTeaKitFactory": {"notes": "Far backdrop. Front (loading canopy, silos) faces +Y, chimney at the back left. Sawtooth glazing faces -X."},
}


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
    bad = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        dims_ok = all(abs(raw[i] - dims[i]) < 0.005 for i in range(3))
        entry = {"key": key, "dims": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "dims_ok": dims_ok, "tris": tris,
                 "max": TRI_MAX[key], "uv_in_cells": uv_ok, "forward": "+Y (Unity +Z after DriftTeaBuilder's half turn)",
                 "model_centre": [round(v, 3) for v in rc], "foot_z": round(rc[2] - raw[2] / 2, 3)}
        meta = dict(META.get(key, {}))
        joints = meta.pop("joints", None)
        entry.update(meta)
        if joints:
            foot = rc[2] - raw[2] / 2
            entry["joints_model"] = {k: [round(c, 3) for c in p] for k, p in joints.items()}
            entry["joints_unity"] = {k: [round(p[0] - rc[0], 3), round(p[2] - foot, 3), round(p[1] - rc[1], 3)] for k, p in joints.items()}
        rep.append(entry)
        if not dims_ok or not uv_ok or tris > TRI_MAX[key]:
            bad.append(key)
        print("PART", key, "raw", [round(v, 3) for v in raw], "tris", tris, "/", TRI_MAX[key], "uv", uv_ok, "dims_ok", dims_ok)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)
    if bad:
        print("CHECK_FAILED", bad)
        sys.exit(1)
    print("ALL_OK", len(objs))


if __name__ == "__main__":
    main()
