# -*- coding: utf-8 -*-
# DRIFT KRALI "Terk Edilmis Havalimani" (docs/MapPlan.md 3.6 #4): an abandoned airfield at sunset.
# Parts for the scene built by Assets/_Game/Scripts/Editor/PrototypeBuilder.DriftAir.cs round DriftAirCourse.
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/DriftAir.py
# Out: Assets/_Game/Art/Arenas/DriftAir*.fbx, ArtSource/Maps/DriftAir.blend, ArtSource/Maps/_build/DriftAir_report.json
# dims (X, Y, Z) = Unity (x, z, y). Blender +X = Unity +X, Blender +Y = Unity +Z once the builder has turned the model 180 degrees.
# The hangar's inside faces stand 24.6 m out from its axis: the course's two lanes (26 m apart, 20 m road, 0.6 m to the
# barrier, 0.8 m of barrier) end at 24.4. The land is flat (z = 0) inside the fence (x +-345, y -195..255).
import bpy, math, os, sys, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism, beam = F.b2, F.cyl, F.pprism, F.beam

# ---- palette cells
CONC_A, CONC_B, CONC_C, CONC_D = "8e8d86", "7a7c74", "6b6e66", "9a9a94"
SEAM, CRACK, OIL = "45423d", "232428", "2b2b30"
PATCH_A, PATCH_B = "3d3d45", "55555e"
PAINT_W, PAINT_Y, PAINT_R = "d0cfc8", "e0b030", "9e2e24"
RUST_A, RUST_B, RUST_C, RUST_D = "a65c2a", "8a4a24", "69391c", "4c2b1a"
SHEET_A, SHEET_B, SHEET_D = "8a8d92", "62666c", "424c5c"
STEEL, STEEL_D, STEEL_L = "4a4f57", "2b2d33", "8e949b"
WEED_A, WEED_B, WEED_C, WEED_D = "4c7a38", "4d5c2b", "8e7f4c", "6b5c33"
LAND_A, LAND_B, LAND_C, LAND_D, LAND_E = "6b5c33", "8e7f4c", "4c4729", "8a6e48", "b89966"
HILL_A, HILL_B, HILL_C = "3f4d33", "5b5146", "35402f"
DIRT = "5c452e"
TOWER_A, TOWER_B, TOWER_C = "b0afa8", "9a9a94", "78736b"
GLASS, GLASS_D = "3b4f60", "232428"
AIR_W, AIR_G, AIR_L, AIR_B, AIR_R = "e6e6ea", "9aa0a8", "c9cdd2", "2a5fa8", "cc1f1a"
ORANGE, WHITE, YELLOW, BLACK, RUBBER = "ff731a", "f2f2ed", "f5cc1a", "18181a", "1a1a1c"
SOCK_O, SOCK_W = "e8502a", "e6e6e6"
TRUCK_R, TANK = "9e2e24", "c9cdd2"


def fr(mb, cx, cy, z0, z1, r0, r1, n, col, rot=0.0):
    """A frustum's side only: bands stacked with no caps between them."""
    for i in range(n):
        a0 = rot + 2 * math.pi * i / n
        a1 = rot + 2 * math.pi * (i + 1) / n
        mb.face([(cx + r0 * math.cos(a0), cy + r0 * math.sin(a0), z0), (cx + r0 * math.cos(a1), cy + r0 * math.sin(a1), z0),
                 (cx + r1 * math.cos(a1), cy + r1 * math.sin(a1), z1), (cx + r1 * math.cos(a0), cy + r1 * math.sin(a0), z1)],
                col, away=(cx, cy, (z0 + z1) / 2))


def disc(mb, cx, cy, z, r, n, col, up=True, rot=0.0):
    mb.face([(cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n), z) for i in range(n)],
            col, hint=(0, 0, 1 if up else -1))


# ================= The runway's tiles =================
TILE = 40.0
TOP = 0.15     # the slabs' top; seams 3 cm lower, cracks and paint 8 mm over the slabs


def slabs(mb, rnd, n=6, holes=()):
    """n x n concrete slabs over one seam face, each its own shade; (i, j) in holes are left out (broken away)."""
    h = TILE / 2
    b2(mb, -h, h, -h, h, 0.0, TOP - 0.03, SEAM, skip=("-z",))
    s = TILE / n
    g = 0.07
    for i in range(n):
        for j in range(n):
            if (i, j) in holes:
                continue
            x0, y0 = -h + i * s, -h + j * s
            col = rnd.choice((CONC_A, CONC_A, CONC_B, CONC_B, CONC_C, CONC_D))
            b2(mb, x0 + g, x0 + s - g, y0 + g, y0 + s - g, TOP - 0.03 + 0.002, TOP, col, skip=("-z",))


def crack(mb, rnd, x, y, length, heading, ladder):
    """A zigzag dark line lying 8 mm (and a little per crack) over the slabs."""
    z = TOP + 0.012 + 0.0025 * ladder     # every crack its own height: where two cross they never share a plane
    a = heading
    px, py = x, y
    w = 0.08
    lx, ly = px - math.sin(a) * w, py + math.cos(a) * w
    rx, ry = px + math.sin(a) * w, py - math.cos(a) * w
    for _ in range(int(length / 1.6)):
        a += rnd.uniform(-0.5, 0.5)
        qx, qy = px + math.cos(a) * 1.6, py + math.sin(a) * 1.6
        if abs(qx) > 19.5 or abs(qy) > 19.5:
            break
        w = rnd.uniform(0.05, 0.12)
        l2x, l2y = qx - math.sin(a) * w, qy + math.cos(a) * w
        r2x, r2y = qx + math.sin(a) * w, qy - math.cos(a) * w
        # One strip: each piece starts on the last one's end, so neighbours only share an edge.
        mb.face([(rx, ry, z), (r2x, r2y, z), (l2x, l2y, z), (lx, ly, z)], CRACK, hint=(0, 0, 1))
        px, py, lx, ly, rx, ry = qx, qy, l2x, l2y, r2x, r2y


def tuft(mb, rnd, x, y, z, r=0.5, blades=5, cols=(WEED_A, WEED_B, WEED_C)):
    """Blades of grass: thin three-sided spikes from one spot."""
    for _ in range(blades):
        a = rnd.uniform(0, 2 * math.pi)
        d = rnd.uniform(0.0, r)
        bx, by = x + math.cos(a) * d, y + math.sin(a) * d
        h = rnd.uniform(0.3, 0.75)
        w = rnd.uniform(0.05, 0.11)
        lean = rnd.uniform(0.05, 0.25)
        tip = (bx + math.cos(a) * lean, by + math.sin(a) * lean, z + h)
        base = [(bx + w * math.cos(k * 2.094 + a), by + w * math.sin(k * 2.094 + a), z) for k in range(3)]
        col = rnd.choice(cols)
        for k in range(3):
            mb.face([base[k], base[(k + 1) % 3], tip], col, away=(bx, by, z + h * 0.3))


def runway(mb):
    rnd = random.Random(31)
    slabs(mb, rnd)
    for k in range(9):
        crack(mb, rnd, rnd.uniform(-17, 17), rnd.uniform(-17, 17), rnd.uniform(5, 16), rnd.uniform(0, 6.28), k)
    # A faded side stripe, broken up.
    for k in range(6):
        y0 = -19 + k * 6.6
        mb.face([(-18.6, y0, TOP + 0.006), (-17.8, y0, TOP + 0.006), (-17.8, y0 + 4.6, TOP + 0.006), (-18.6, y0 + 4.6, TOP + 0.006)], PAINT_W, hint=(0, 0, 1))
    for k in range(6):
        tuft(mb, rnd, rnd.uniform(-16, 16), rnd.uniform(-16, 16), TOP, 0.4, 4)


def runway_b(mb):
    """The broken tile: slabs gone over a patch of dirt and weeds, a dark tar repair across."""
    rnd = random.Random(47)
    holes = {(1, 3), (1, 4), (2, 3), (2, 4), (2, 5), (3, 4), (4, 1)}
    slabs(mb, rnd, holes=holes)
    s = TILE / 6
    for i, j in holes:
        x0, y0 = -20 + i * s, -20 + j * s
        # The dirt in the hole, lying over the seam face and under the slabs' top.
        b2(mb, x0 + 0.07, x0 + s - 0.07, y0 + 0.07, y0 + s - 0.07, TOP - 0.03 + 0.002, TOP - 0.03 + 0.02, DIRT, skip=("-z", "+x", "-x", "+y", "-y"))
        for _ in range(4):
            tuft(mb, rnd, x0 + rnd.uniform(1, s - 1), y0 + rnd.uniform(1, s - 1), TOP - 0.01, 0.6, 5)
    for k in range(13):
        crack(mb, rnd, rnd.uniform(-18, 18), rnd.uniform(-18, 18), rnd.uniform(6, 20), rnd.uniform(0, 6.28), k)
    z = TOP + 0.006
    mb.face([(6, -18, z), (10, -18, z), (11, -6, z), (7, -6, z)], PATCH_A, hint=(0, 0, 1))
    mb.face([(-4, 8, z + 0.004), (2, 8, z + 0.004), (2, 13, z + 0.004), (-4, 13, z + 0.004)], PATCH_B, hint=(0, 0, 1))
    for k in range(6):
        tuft(mb, rnd, rnd.uniform(-18, 18), rnd.uniform(-18, 18), TOP, 0.4, 4)


DIGITS = {"0": "abcdef", "9": "abcdfg", "2": "abdeg", "7": "abc"}


def digit(mb, ch, x, y, w, h, t, z):
    """A seven-segment painted digit reading from -Y, lower left corner at (x, y). No segment overlaps another."""
    segs = {
        "a": (x + t, x + w - t, y + h - t, y + h),
        "g": (x + t, x + w - t, y + (h - t) / 2, y + (h + t) / 2),
        "d": (x + t, x + w - t, y, y + t),
        "f": (x, x + t, y + (h + t) / 2 - t * 0.5, y + h),
        "b": (x + w - t, x + w, y + (h + t) / 2 - t * 0.5, y + h),
        "e": (x, x + t, y, y + (h + t) / 2 - t * 0.5),
        "c": (x + w - t, x + w, y, y + (h + t) / 2 - t * 0.5),
    }
    for s in DIGITS[ch]:
        x0, x1, y0, y1 = segs[s]
        mb.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], PAINT_W, hint=(0, 0, 1))


def runway_end(mb, digits=("2", "7")):
    """The threshold: read looking along +Y, the piano keys first (the builder lays them outward), then the number."""
    rnd = random.Random(59)
    slabs(mb, rnd)
    z = TOP + 0.006
    for k in range(7):
        x0 = -18.5 + k * 5.4
        mb.face([(x0, -19, z), (x0 + 3.2, -19, z), (x0 + 3.2, -6, z), (x0, -6, z)], PAINT_W, hint=(0, 0, 1))
    digit(mb, digits[0], -11, 1, 8, 14, 1.5, z)
    digit(mb, digits[1], 3, 1, 8, 14, 1.5, z)
    for k in range(8):
        crack(mb, rnd, rnd.uniform(-18, 18), rnd.uniform(-18, 18), rnd.uniform(5, 14), rnd.uniform(0, 6.28), k)
    for k in range(5):
        tuft(mb, rnd, rnd.uniform(-17, 17), rnd.uniform(-5, 0), TOP, 0.4, 4)


# ================= The hangar =================
HW, HL, HE, HT = 25.0, 30.0, 9.0, 16.0   # half width, half length, eaves, ridge
WIN = 24.6   # the inside face of the walls


def roof_z(x):
    """The roof's height over x: a shallow arch from the eaves at +-25 to the ridge."""
    u = min(1.0, abs(x) / HW)
    return HE + (HT - HE) * math.sqrt(max(0.0, 1.0 - u * u))


def hangar(mb):
    rnd = random.Random(73)
    # The floor: a slab, its top 15 cm up.
    b2(mb, -HW, HW, -HL, HL, 0.0, 0.15, CONC_C, top=CONC_B, skip=("-z",))
    wall_cols = (SHEET_A, SHEET_B, SHEET_B, RUST_A, RUST_B, RUST_C)
    step = 2.5
    n = int(2 * HL / step)
    # The walls: sheets standing in two courses, inside and outside face apart, some gone in the upper course.
    for side in (-1, 1):
        for k in range(n):
            y0, y1 = -HL + k * step, -HL + (k + 1) * step
            for z0, z1, gone in ((0.15, 4.6, 0.0), (4.6, HE, 0.13)):
                if rnd.random() < gone:
                    continue
                col = rnd.choice(wall_cols)
                xo, xi = side * 24.8, side * WIN
                mb.face([(xo, y0, z0), (xo, y1, z0), (xo, y1, z1), (xo, y0, z1)], col, hint=(side, 0, 0))
                mb.face([(xi, y0, z0), (xi, y1, z0), (xi, y1, z1), (xi, y0, z1)], SHEET_D, hint=(-side, 0, 0))
    # The roof: an arch of sheets, a few holes the sunset comes through.
    seg = 12
    xs = [-HW + 2 * HW * i / seg for i in range(seg + 1)]
    for k in range(n):
        y0, y1 = -HL + k * step, -HL + (k + 1) * step
        for i in range(seg):
            x0, x1 = xs[i], xs[i + 1]
            if rnd.random() < 0.07:
                continue
            z0, z1 = roof_z(x0), roof_z(x1)
            col = rnd.choice((RUST_A, RUST_B, RUST_B, RUST_C, SHEET_B, SHEET_D))
            cx = (x0 + x1) / 2
            mb.face([(x0, y0, z0 + 0.0), (x1, y0, z1 + 0.0), (x1, y1, z1 + 0.0), (x0, y1, z0 + 0.0)], col, hint=(cx * 0.1, 0, 1))
            mb.face([(x0, y0, z0 - 0.18), (x1, y0, z1 - 0.18), (x1, y1, z1 - 0.18), (x0, y1, z0 - 0.18)], SHEET_D, hint=(-cx * 0.1, 0, -1))
    # The frames: an outside post each side, an arched rib under the roof, a tie and a brace across up high.
    for k in range(7):
        y = -HL + 0.25 + k * (2 * HL - 0.5) / 6
        for side in (-1, 1):
            b2(mb, min(side * 24.82, side * HW), max(side * 24.82, side * HW), y - 0.25, y + 0.25, 0.15, HE, STEEL, skip=("-z",))
        # The rib: one band under the roof, its segments sharing their corners (no two overlap at a bend).
        rib = [(x * 0.985, roof_z(x) - 0.2) for x in xs]
        for i in range(seg):
            (x0, z0), (x1, z1) = rib[i], rib[i + 1]
            mb.face([(x0, y - 0.15, z0 - 0.3), (x1, y - 0.15, z1 - 0.3), (x1, y - 0.15, z1), (x0, y - 0.15, z0)], STEEL_D, hint=(0, -1, 0))
            mb.face([(x0, y + 0.15, z0 - 0.3), (x1, y + 0.15, z1 - 0.3), (x1, y + 0.15, z1), (x0, y + 0.15, z0)], STEEL_D, hint=(0, 1, 0))
            mb.face([(x0, y - 0.15, z0 - 0.3), (x1, y - 0.15, z1 - 0.3), (x1, y + 0.15, z1 - 0.3), (x0, y + 0.15, z0 - 0.3)], STEEL, hint=(0, 0, -1))
        beam(mb, (-24.2, y, 9.6), (24.2, y, 9.6), 0.26, STEEL_D, 0.26)
        for x in (-16, -8, 0, 8, 16):
            top = roof_z(x) - 0.45
            if top > 9.8:
                beam(mb, (x + 0.03, y, 9.74), (x + 0.03, y, top), 0.14, STEEL, 0.14)
    # The gable over each door, sheets down to 11 m; the door's lintel; the number faded on it.
    for sidey in (-1, 1):
        y = sidey * (HL - 0.01)
        for i in range(seg):
            x0, x1 = xs[i], xs[i + 1]
            z0, z1 = roof_z(x0), roof_z(x1)
            if max(z0, z1) <= 11.0:
                continue
            col = rnd.choice((SHEET_A, SHEET_B, RUST_B))
            mb.face([(x0, y, 11.0), (x1, y, 11.0), (x1, y, max(z1 - 0.2, 11.0)), (x0, y, max(z0 - 0.2, 11.0))], col, hint=(0, sidey, 0))
            mb.face([(x0, y - sidey * 0.1, 11.0), (x1, y - sidey * 0.1, 11.0), (x1, y - sidey * 0.1, max(z1 - 0.2, 11.0)), (x0, y - sidey * 0.1, max(z0 - 0.2, 11.0))],
                    SHEET_D, hint=(0, -sidey, 0))
        b2(mb, -24.6, 24.6, sidey * HL - 0.5 if sidey > 0 else -HL, HL if sidey > 0 else -HL + 0.5, 10.4, 11.0, RUST_D)
        # A huge faded "3".
        yy = sidey * (HL + 0.0) + sidey * 0.015
        for (x0, x1, z0, z1) in ((-1.6, 1.6, 14.5, 15.0), (-1.6, 1.6, 13.0, 13.45), (-1.6, 1.6, 11.5, 12.0), (1.1, 1.6, 12.0, 13.0), (1.1, 1.6, 13.45, 14.5)):
            mb.face([(x0, yy, z0), (x1, yy, z0), (x1, yy, z1), (x0, yy, z1)], PAINT_W, hint=(0, sidey, 0))


# ================= The control tower =================
def tower(mb):
    rnd = random.Random(19)
    b2(mb, -5, 5, -5, 5, 0.0, 0.25, CONC_C, top=CONC_B, skip=("-z",))         # the pad
    b2(mb, -4.4, 4.4, -4.4, 4.4, 0.25, 4.2, TOWER_B, top=TOWER_C, skip=("-z",))
    # The base's door and ribbon windows: faces on the walls' planes pushed out 2 cm.
    for s in (-1, 1):
        y = s * 4.42
        mb.face([(-1.0, y, 0.25), (1.0, y, 0.25), (1.0, y, 2.6), (-1.0, y, 2.6)], RUST_C, hint=(0, s, 0))
        x = s * 4.42
        mb.face([(x, -3.2, 2.0), (x, 3.2, 2.0), (x, 3.2, 3.2), (x, -3.2, 3.2)], GLASS_D, hint=(s, 0, 0))
    # The shaft, stained in bands.
    z = 4.2
    for i, z1 in enumerate((7.0, 10.0, 13.0, 16.4)):
        for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            col = rnd.choice((TOWER_A, TOWER_B, TOWER_C))
            if sx:
                x = sx * 2.9
                mb.face([(x, -2.9, z), (x, 2.9, z), (x, 2.9, z1), (x, -2.9, z1)], col, hint=(sx, 0, 0))
            else:
                y = sy * 2.9
                mb.face([(-2.9, y, z), (2.9, y, z), (2.9, y, z1), (-2.9, y, z1)], col, hint=(0, sy, 0))
        # A slit window on each face.
        wz0, wz1 = z + 0.8, z1 - 0.8
        for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if sx:
                x = sx * 2.92
                mb.face([(x, -0.6, wz0), (x, 0.6, wz0), (x, 0.6, wz1), (x, -0.6, wz1)], GLASS, hint=(sx, 0, 0))
            else:
                y = sy * 2.92
                mb.face([(-0.6, y, wz0), (0.6, y, wz0), (0.6, y, wz1), (-0.6, y, wz1)], GLASS, hint=(0, sy, 0))
        z = z1
    # The gallery round the cab: a deck, its rail on posts.
    cyl(mb, 0, 0, 16.4, 16.8, 4.0, 5.41, 8, TOWER_C, top=TOWER_B, rot=math.radians(22.5), bottom=True)
    ring = [(5.2 * math.cos(math.radians(22.5 + 45 * i)), 5.2 * math.sin(math.radians(22.5 + 45 * i))) for i in range(8)]
    for i in range(8):
        a, b = ring[i], ring[(i + 1) % 8]
        beam(mb, (a[0], a[1], 16.74), (a[0], a[1], 18.0), 0.08, RUST_B)
        zr = 17.96 + 0.012 * (i % 2)   # each rail at its own height: their corners cross
        beam(mb, (a[0], a[1], zr), (b[0], b[1], zr), 0.07, RUST_B)
    # The cab: leaning glass, some of it dark where a pane has gone.
    n = 8
    for i in range(n):
        a0, a1 = math.radians(22.5 + 45 * i), math.radians(22.5 + 45 * (i + 1))
        r0, r1 = 3.7, 4.7
        col = GLASS_D if i in (2, 5) else GLASS
        mb.face([(r0 * math.cos(a0), r0 * math.sin(a0), 16.8), (r0 * math.cos(a1), r0 * math.sin(a1), 16.8),
                 (r1 * math.cos(a1), r1 * math.sin(a1), 20.6), (r1 * math.cos(a0), r1 * math.sin(a0), 20.6)], col, away=(0, 0, 18.5))
        beam(mb, (r0 * math.cos(a0) * 1.01, r0 * math.sin(a0) * 1.01, 16.74), (r1 * math.cos(a0) * 1.01, r1 * math.sin(a0) * 1.01, 20.6), 0.14, STEEL_D)
    # The roof, a kerb and its mast.
    cyl(mb, 0, 0, 20.6, 21.4, 4.9, 5.2, 8, TOWER_A, top=RUST_D, rot=math.radians(22.5), bottom=True)
    cyl(mb, 0, 0, 21.4, 21.9, 0.9, 0.7, 8, STEEL, top=STEEL_D, bottom=False)
    beam(mb, (2.8, 2.8, 21.34), (2.8, 2.8, 24.0), 0.12, STEEL_L)
    beam(mb, (2.3, 2.8, 23.2), (3.3, 2.8, 23.2), 0.05, STEEL_L)
    beam(mb, (2.8, 2.3, 22.7), (2.8, 3.3, 22.7), 0.05, STEEL_L)


def radar(mb):
    """The radar's scanner: a curved dish on a pedestal stub; turned by the builder."""
    fr(mb, 0, 0, 0.0, 0.5, 0.35, 0.28, 8, STEEL)
    disc(mb, 0, 0, 0.5, 0.28, 8, STEEL_D)
    # The dish: a bent grille facing +Y, two sheets apart.
    xs = [-1.5, -0.9, -0.3, 0.3, 0.9, 1.5]
    for i in range(5):
        x0, x1 = xs[i], xs[i + 1]
        y0, y1 = -0.55 + 0.26 * x0 * x0, -0.55 + 0.26 * x1 * x1
        for z0, z1 in ((0.5, 0.9), (0.9, 1.3)):
            col = RUST_A if (i + (z0 > 0.6)) % 2 else SHEET_A
            mb.face([(x0, y0, z0), (x1, y1, z0), (x1, y1, z1), (x0, y0, z1)], col, hint=(0, 1, 0))
            mb.face([(x0, y0 - 0.05, z0), (x1, y1 - 0.05, z0), (x1, y1 - 0.05, z1), (x0, y0 - 0.05, z1)], STEEL_D, hint=(0, -1, 0))
    beam(mb, (0, -0.6, 0.45), (0, -0.6, 0.95), 0.12, STEEL)
    beam(mb, (0, -0.15, 0.9), (0, 1.45, 0.9), 0.08, STEEL_L)
    b2(mb, -0.14, 0.14, 1.45, 1.5, 0.76, 1.04, STEEL_D)


# ================= The airliner, a wreck =================
def fuselage_z(y):
    # The nose gear gone, the nose on its belly; the tail a little up.
    return 2.75 + (y + 20) * 0.022


def plane(mb):
    rnd = random.Random(101)
    # Stations along Y (tail at +Y end upswept): y, radius.
    stations = [(-20.0, 0.25), (-19.3, 0.95), (-18.2, 1.55), (-16.8, 1.95), (-15.0, 2.15)]
    y = -15.0
    while y < 8.0:
        y += 2.0
        stations.append((y, 2.15))
    stations += [(10.5, 2.05), (13.0, 1.75), (15.5, 1.35), (17.5, 0.95), (19.0, 0.55), (20.0, 0.2)]
    def ring(y, r):
        cz = fuselage_z(y)
        if y > 8.0:
            cz += (y - 8.0) * 0.1   # the tail sweeps up
        return [(r * math.cos(2 * math.pi * k / 12), y, cz + r * math.sin(2 * math.pi * k / 12)) for k in range(12)]
    rings = [ring(*s) for s in stations]
    for i in range(len(rings) - 1):
        a, b = rings[i], rings[i + 1]
        ymid = (stations[i][0] + stations[i + 1][0]) / 2
        win = i % 2 == 0
        mid = (0, ymid, fuselage_z(ymid) + (max(0.0, ymid - 8.0) * 0.1))
        for k in range(12):
            j = (k + 1) % 12
            ang = (k + 0.5) * 30.0
            s = math.sin(math.radians(ang))
            col = AIR_W
            if s < -0.5:
                col = AIR_G
            elif -0.5 <= s < -0.1:
                col = AIR_B                 # the cheatline
            if 0.1 < s < 0.6 and -13 < ymid < 11:
                col = GLASS_D if win else AIR_W
            if -17.5 < ymid < -15.5 and 0.1 < s < 0.8:
                col = GLASS                 # the cockpit's windows
            if rnd.random() < 0.13 and not col.startswith("3"):
                col = rnd.choice((RUST_A, RUST_B, AIR_G, CONC_B))
            mb.face([a[k], a[j], b[j], b[k]], col, away=mid)
    # The nose's and tail's points.
    for rg, tip in ((rings[0], (0, -20.0, fuselage_z(-20.0))), (rings[-1], (0, 20.0, fuselage_z(20.0) + 1.2))):
        for k in range(12):
            mb.face([rg[k], rg[(k + 1) % 12], tip], AIR_G, away=(0, 0, 3))

    def wing(side, x_tip, y_le_root, y_te_root, y_le_tip, y_te_tip, z_root, z_tip, x_root=1.6, col=AIR_L):
        x0, x1 = side * x_root, side * x_tip
        t0, t1 = 0.34, 0.1
        top = [(x0, y_le_root, z_root + t0), (x0, y_te_root, z_root + t0), (x1, y_te_tip, z_tip + t1), (x1, y_le_tip, z_tip + t1)]
        bot = [(x0, y_le_root, z_root), (x0, y_te_root, z_root), (x1, y_te_tip, z_tip), (x1, y_le_tip, z_tip)]
        c = ((x0 + x1) / 2, (y_le_root + y_te_tip) / 2, z_root)
        mb.face(top, col, hint=(0, 0, 1))
        mb.face(bot, AIR_G, hint=(0, 0, -1))
        for i in range(4):
            j = (i + 1) % 4
            mb.face([top[i], top[j], bot[j], bot[i]], RUST_B if i == 3 else AIR_G, away=c)

    z_w = fuselage_z(0) - 1.2
    # The right wing whole, to its tip; the left broken off at 12 m, its outer part fallen where it broke.
    wing(1, 18.0, -3.5, 4.5, 6.0, 8.2, z_w, z_w + 1.3)
    def yle(x):
        return -3.5 + (6.0 + 3.5) * (x - 1.6) / (18.0 - 1.6)
    def yte(x):
        return 4.5 + (8.2 - 4.5) * (x - 1.6) / (18.0 - 1.6)
    wing(-1, 12.0, -3.5, 4.5, yle(12.0), yte(12.0), z_w, z_w + 0.82)
    # The fallen part, tilted to the ground.
    fp = [(-12.6, yle(12.3) + 2.2, 0.55), (-12.6, yte(12.3) + 2.2, 0.2), (-18.0, yte(17.8) + 2.8, 0.1), (-18.0, yle(17.8) + 2.8, 0.7)]
    mb.face(fp, AIR_L, hint=(0, 0, 1))
    mb.face([(p[0], p[1], p[2] - 0.12) for p in fp], AIR_G, hint=(0, 0, -1))
    # The right engine on its pylon; the left's bare pylon and the engine lying on the ground ahead of it.
    def nacelle(cx, cy, cz):
        F.cylY(mb, cx, cz, cy - 2.2, cy - 1.6, 0.92, 10, AIR_G, cap=STEEL_D)
        F.cylY(mb, cx, cz, cy - 1.59, cy + 1.2, 0.98, 10, AIR_L, cap=STEEL_D)
        F.cylY(mb, cx, cz, cy + 1.21, cy + 1.8, 0.62, 8, RUST_B, cap=BLACK)
    nacelle(6.5, -1.6, z_w - 0.75)
    beam(mb, (6.5, -1.6, z_w - 0.1), (6.5, 0.2, z_w + 0.12), 0.26, AIR_G)
    beam(mb, (-6.5, 0.0, z_w + 0.02), (-6.5, -1.4, z_w - 0.7), 0.26, RUST_B)
    nacelle(-9.5, -9.5, 0.98)
    # The main gear, the tyres burst.
    for s in (-1, 1):
        beam(mb, (s * 3.2, 2.0, z_w + 0.05), (s * 3.2, 2.0, 0.7), 0.28, STEEL)
        F.cylY(mb, s * 3.2 - 0.0, 0.62, 1.4, 1.75, 0.62, 8, RUBBER, cap=STEEL_D)
        F.cylY(mb, s * 3.2 - 0.0, 0.62, 2.25, 2.6, 0.62, 8, RUBBER, cap=STEEL_D)
    # The tail: a fin to 12 m and two stabilisers, the fin's flash in faded red.
    zf0 = fuselage_z(14) + 0.6 + 1.2
    fin = [(0, 12.5, zf0), (0, 19.2, zf0 + 1.1), (0, 19.6, 12.0), (0, 16.9, 12.0)]
    for s in (-1, 1):
        q = [(s * 0.14 * (1.0 if i < 2 else 0.4), p[1], p[2]) for i, p in enumerate(fin)]
        mb.face(q, AIR_W, hint=(s, 0, 0))
        band = [(s * 0.16 * 0.7, 15.1, 8.0), (s * 0.16 * 0.7, 19.0, 8.0), (s * 0.16 * 0.5, 19.35, 10.0), (s * 0.16 * 0.5, 16.55, 10.0)]
        mb.face(band, AIR_R, hint=(s, 0, 0))
    mb.face([(-0.056, 16.9, 12.0), (0.056, 16.9, 12.0), (0.056, 19.6, 12.0), (-0.056, 19.6, 12.0)], AIR_G, hint=(0, 0, 1))
    mb.face([(-0.14, 12.5, zf0), (0.14, 12.5, zf0), (0.056, 16.9, 12.0), (-0.056, 16.9, 12.0)], AIR_G, hint=(0, -1, 0.3))
    mb.face([(-0.14, 19.2, zf0 + 1.1), (0.14, 19.2, zf0 + 1.1), (0.056, 19.6, 12.0), (-0.056, 19.6, 12.0)], AIR_G, hint=(0, 1, 0))
    zs = fuselage_z(17) + 0.9 + 0.7
    for s in (-1, 1):
        wing(s, 7.0, 15.0, 18.8, 18.3, 19.8, zs, zs + 0.5, x_root=0.25)


def stairs(mb):
    """The airliner's boarding stairs, on a rusted truck frame."""
    b2(mb, -1.3, 1.3, -3.5, 3.5, 0.55, 0.95, RUST_B, top=RUST_C)
    for x in (-1.3, 1.3):
        for y in (-2.4, 2.4):
            b2(mb, x - 0.16 if x > 0 else x - 0.14, x + 0.14 if x < 0 else x + 0.16, y - 0.42, y + 0.42, 0.0, 0.82, RUBBER)
    n = 11
    for k in range(n):
        y0 = 3.2 - k * 0.5
        z = 1.05 + k * 0.3
        b2(mb, -0.8, 0.8, y0 - 0.5, y0, z - 0.12, z, STEEL_L)
    for x in (-0.86, 0.86):
        beam(mb, (x * 1.01, 3.3, 1.0), (x * 1.01, -2.35, 4.2), 0.1, RUST_A, 0.3)
        beam(mb, (x * 0.98, 3.3, 2.1), (x * 0.98, -2.35, 5.0), 0.05, WHITE)
    b2(mb, -0.96, 0.96, -3.5, -2.3, 4.0, 4.2, RUST_A, top=STEEL_L)
    for x in (-0.86, 0.86):
        beam(mb, (x, -3.4, 0.9), (x, -3.4, 4.03), 0.14, RUST_B)
        beam(mb, (x, -3.42, 4.15), (x, -3.42, 5.03), 0.05, WHITE)
    beam(mb, (-0.86, -3.37, 4.98), (0.86, -3.37, 4.98), 0.05, WHITE)


def fuel_truck(mb):
    """An old refuelling bowser, flat tyres, its red going to rust."""
    b2(mb, -1.25, 1.25, -4.5, 4.5, 0.75, 1.05, STEEL_D, skip=("-z",))
    for y in (-3.4, 1.4, 3.3):
        for x in (-1.25, 1.25):
            b2(mb, x - 0.32 if x > 0 else x - 0.03, x + 0.03 if x > 0 else x + 0.32, y - 0.5, y + 0.5, 0.0, 0.9, RUBBER)
    # The cab at -Y.
    b2(mb, -1.25, 1.25, -4.5, -2.1, 1.06, 2.2, TRUCK_R, top=RUST_C)
    b2(mb, -1.15, 1.15, -4.2, -2.3, 2.2, 3.1, TRUCK_R, top=RUST_B, skip=("-z",))
    mb.face([(-1.0, -4.22, 2.3), (1.0, -4.22, 2.3), (1.0, -4.22, 3.0), (-1.0, -4.22, 3.0)], GLASS_D, hint=(0, -1, 0))
    for s in (-1, 1):
        mb.face([(s * 1.17, -3.9, 2.3), (s * 1.17, -2.6, 2.3), (s * 1.17, -2.6, 3.0), (s * 1.17, -3.9, 3.0)], GLASS, hint=(s, 0, 0))
    # The tank: a long lying drum in bands of faded white and rust.
    for i, (y0, y1, col) in enumerate(((-1.9, -0.7, TANK), (-0.7, 0.3, RUST_A), (0.3, 1.6, TANK), (1.6, 2.6, RUST_B), (2.6, 4.3, TANK))):
        cols = 10
        for k in range(cols):
            a0, a1 = 2 * math.pi * k / cols, 2 * math.pi * (k + 1) / cols
            p = [(1.15 * math.cos(a0), y0, 2.3 + 1.1 * math.sin(a0)), (1.15 * math.cos(a1), y0, 2.3 + 1.1 * math.sin(a1)),
                 (1.15 * math.cos(a1), y1, 2.3 + 1.1 * math.sin(a1)), (1.15 * math.cos(a0), y1, 2.3 + 1.1 * math.sin(a0))]
            mb.face(p, col, away=(0, (y0 + y1) / 2, 2.3))
    for y, s in ((-1.9, -1), (4.3, 1)):
        mb.face([(1.15 * math.cos(2 * math.pi * k / 10), y, 2.3 + 1.1 * math.sin(2 * math.pi * k / 10)) for k in range(10)], RUST_D, hint=(0, s, 0))
    b2(mb, -0.3, 0.3, 1.0, 1.8, 3.38, 3.4, STEEL)
    beam(mb, (0, 1.4, 3.38), (0.0, 4.5, 3.38), 0.08, STEEL_L)


def cone(mb):
    b2(mb, -0.3, 0.3, -0.3, 0.3, 0.0, 0.05, BLACK, skip=("-z",))
    fr(mb, 0, 0, 0.05, 0.32, 0.23, 0.17, 10, ORANGE)
    fr(mb, 0, 0, 0.32, 0.58, 0.17, 0.11, 10, WHITE)
    fr(mb, 0, 0, 0.58, 0.9, 0.11, 0.035, 10, ORANGE)
    disc(mb, 0, 0, 0.9, 0.035, 10, ORANGE)


def fence(mb):
    """A 10 m panel of the perimeter fence along Y: posts, rails, chain link as a thin lattice, three strands of barbed wire."""
    rnd = random.Random(11)
    for y in (-4.92, 4.92):
        b2(mb, -0.08, 0.08, y - 0.08, y + 0.08, 0.0, 3.5, RUST_B, skip=("-z",))
        beam(mb, (0.0, y, 3.5), (0.25, y, 4.0), 0.07, RUST_C)
    for z, t in ((0.1, 0.06), (3.38, 0.06)):
        b2(mb, -0.03, 0.03, -4.88, 4.88, z - t / 2, z + t / 2, RUST_B)
    # The link: one way on the +x side, the other on the -x side, so they never share a plane.
    n = 7
    for k in range(n):
        y0 = -4.84 + k * 9.68 / n
        y1 = y0 + 9.68 / n
        beam(mb, (0.022, y0, 0.14), (0.022, y1, 3.34), 0.012, RUST_A, 0.03)
        beam(mb, (-0.022, y1, 0.14), (-0.022, y0, 3.34), 0.012, RUST_B, 0.03)
    for z in (3.64, 3.82, 4.0):
        x = 0.25 * (z - 3.5) / 0.5
        beam(mb, (x, -5.0, z - 0.012), (x, 5.0, z - 0.012), 0.02, STEEL_D)


def weeds(mb):
    rnd = random.Random(5)
    for _ in range(4):
        tuft(mb, rnd, rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), 0.0, 0.45, 4, (WEED_A, WEED_B, WEED_C, WEED_D))
    # Fixed corners, so the part's bounds come out at its dims.
    for x, y in ((-0.8, -0.8), (0.8, 0.8)):
        h = 0.9
        mb.face([(x + (0.05 if x < 0 else -0.05), y, 0), (x, y + (0.05 if y < 0 else -0.05), 0), (x * 0.9, y * 0.9, h)], WEED_C, away=(0, 0, 0))
        mb.face([(x + (0.05 if x < 0 else -0.05), y, 0), (x, y + (0.05 if y < 0 else -0.05), 0), (x * 0.9, y * 0.9, h)], WEED_D, away=(x * 2, y * 2, 0))


def beacon(mb):
    """An approach light on its mast, cracked orange and white."""
    b2(mb, -0.4, 0.4, -0.4, 0.4, 0.0, 0.2, CONC_C, skip=("-z",))
    for i, (z0, z1, col) in enumerate(((0.2, 0.9, ORANGE), (0.9, 1.6, WHITE), (1.6, 2.1, RUST_A))):
        fr(mb, 0, 0, z0, z1, 0.1, 0.1, 6, col)
    b2(mb, -0.24, 0.24, -0.16, 0.16, 2.1, 2.5, STEEL_D)
    mb.face([(-0.18, -0.17, 2.16), (0.18, -0.17, 2.16), (0.18, -0.17, 2.44), (-0.18, -0.17, 2.44)], "ffe27a", hint=(0, -1, 0))


def sock_pole(mb):
    b2(mb, -0.3, 0.3, -0.3, 0.3, 0.0, 0.3, CONC_C, skip=("-z",))
    fr(mb, 0, 0, 0.3, 7.3, 0.08, 0.05, 6, RUST_A)
    fr(mb, 0, 0, 7.3, 8.0, 0.05, 0.03, 6, RUST_B)
    disc(mb, 0, 0, 8.0, 0.03, 6, RUST_B)


def sock(mb):
    """The windsock along +Y from its mouth at -Y, its tail end thin and hanging a little."""
    cols = (SOCK_O, SOCK_W, SOCK_O, SOCK_W, SOCK_O)
    ys = [-2.0, -1.2, -0.4, 0.4, 1.2, 2.0]
    rs = [0.55, 0.47, 0.4, 0.33, 0.26, 0.2]
    dz = [0.0, -0.03, -0.09, -0.17, -0.27, -0.35]
    for i in range(5):
        for k in range(8):
            a0, a1 = 2 * math.pi * k / 8, 2 * math.pi * (k + 1) / 8
            r0, r1 = rs[i], rs[i + 1]
            z0, z1 = dz[i], dz[i + 1]
            p = [(r0 * math.cos(a0), ys[i], z0 + r0 * math.sin(a0)), (r0 * math.cos(a1), ys[i], z0 + r0 * math.sin(a1)),
                 (r1 * math.cos(a1), ys[i + 1], z1 + r1 * math.sin(a1)), (r1 * math.cos(a0), ys[i + 1], z1 + r1 * math.sin(a0))]
            mb.face(p, cols[i], away=(0, (ys[i] + ys[i + 1]) / 2, (z0 + z1) / 2))
    # The inside, seen down its mouth.
    mb.face([(0.55 * math.cos(2 * math.pi * k / 8), -2.0, 0.55 * math.sin(2 * math.pi * k / 8)) for k in range(8)], RUST_D, hint=(0, -1, 0))
    mb.face([(0.2 * math.cos(2 * math.pi * k / 8), 2.0, -0.35 + 0.2 * math.sin(2 * math.pi * k / 8)) for k in range(8)], RUST_D, hint=(0, 1, 0))


# ================= The land: flat dead grass inside the fence, low hills round it =================
LS = 1900.0
LN = 58


def hills_at(x, y, rnd_field):
    dx = max(0.0, abs(x) - 345.0)
    dy = max(0.0, (y - 255.0) if y > 30 else (-195.0 - y))
    d = math.hypot(dx, dy)
    if d <= 0.0:
        return 0.0
    u = min(1.0, d / 260.0)
    s = u * u * (3 - 2 * u)
    wave = 0.5 + 0.5 * math.sin(x * 0.011 + 1.3) * math.cos(y * 0.013 - 0.6)
    wave2 = 0.5 + 0.5 * math.sin(x * 0.027 + y * 0.019)
    return s * (10.0 + 38.0 * wave + 16.0 * wave2)


def land(mb):
    rnd = random.Random(2024)
    cell = LS / LN
    pts = {}
    for i in range(LN + 1):
        for j in range(LN + 1):
            x = -LS / 2 + i * cell
            y = -LS / 2 + j * cell
            if 0 < i < LN and 0 < j < LN:
                x += rnd.uniform(-cell * 0.28, cell * 0.28)
                y += rnd.uniform(-cell * 0.28, cell * 0.28)
            pts[(i, j)] = (x, y, hills_at(x, y, None))
    for i in range(LN):
        for j in range(LN):
            a, b, c, d = pts[(i, j)], pts[(i + 1, j)], pts[(i + 1, j + 1)], pts[(i, j + 1)]
            for tri in ((a, b, c), (a, c, d)):
                z = max(p[2] for p in tri)
                cx, cy = sum(p[0] for p in tri) / 3, sum(p[1] for p in tri) / 3
                n = 0.5 + 0.5 * math.sin(cx * 0.019 + 0.7) * math.sin(cy * 0.023 - 0.2) + rnd.uniform(-0.22, 0.22)
                if z > 0.5:
                    col = HILL_B if z > 44 else (HILL_C if n > 0.5 else HILL_A)
                else:
                    col = LAND_C if n < 0.28 else LAND_A if n < 0.52 else LAND_B if n < 0.76 else LAND_D if n < 0.9 else LAND_E
                mb.face(tri, col, hint=(0, 0, 1))


# (key, function, dims, triangle limit)
PARTS = [
    ("DriftAirRunway", runway, (40, 40, None), 2600),
    ("DriftAirRunwayB", runway_b, (40, 40, None), 2800),
    ("DriftAirRunwayEnd", runway_end, (40, 40, None), 2600),
    ("DriftAirRunwayEnd09", lambda mb: runway_end(mb, ("0", "9")), (40, 40, None), 2600),
    ("DriftAirHangar", hangar, (50, 60, 16), 9000),
    ("DriftAirTower", tower, (10, 10, 24), 1500),
    ("DriftAirRadar", radar, (3, 2.16, 1.3), 300),
    ("DriftAirPlane", plane, (36, 40, 12), 3000),
    ("DriftAirStairs", stairs, (2.9, 7, 5.03), 700),
    ("DriftAirFuelTruck", fuel_truck, (2.56, 9, 3.42), 700),
    ("DriftAirCone", cone, (0.6, 0.6, 0.9), 100),
    ("DriftAirFence", fence, (0.36, 10, 4.02), 300),
    ("DriftAirWeeds", weeds, (1.6, 1.6, 0.9), 150),
    ("DriftAirBeacon", beacon, (0.8, 0.8, 2.5), 100),
    ("DriftAirSockPole", sock_pole, (0.6, 0.6, 8), 80),
    ("DriftAirSock", sock, (1.1, 4, 1.1), 120),
    ("DriftAirLand", land, (LS, LS, None), 8000),
]

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "DriftAir.blend")
OUT_REPORT = os.path.join(HERE, "DriftAir_report.json")
F.OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")


def main():
    A.new_scene()
    objs = []
    for key, fn, dims, _ in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        me = ob.data
        lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
        hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
        if dims[2] is None:
            dims = (dims[0], dims[1], hi[2] - lo[2])   # as tall as it comes out (its hills, its weeds); the builder places it by its bounds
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
        rep.append({"key": key, "target": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "center": [round(v, 3) for v in rc], "tris": tris,
                    "tris_ok": tris <= limits[key], "uv_in_cells": uv_ok})
        print("PART", key, "raw", [round(v, 2) for v in raw], "dims", [round(v, 2) for v in dims], "tris", tris, flag_, flush=True)
    print("PARTS_FLAGGED", bad, flush=True)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)


if __name__ == "__main__":
    main()
