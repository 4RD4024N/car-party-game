# -*- coding: utf-8 -*-
# DYNO map "Mahalle Sanayisi" (docs/MapPlan.md 3.22.2): a Turkish small-shop industrial-estate street at evening.
# Parts for the runtime-built hall (Assets/_Game/Scripts/Runtime/Modes/Party/DynoSanayiHall.cs).
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/DynoSanayi.py
# Out: Assets/_Game/Art/Resources/Party/DynoSanayi*.fbx, ArtSource/Maps/DynoSanayi.blend, ArtSource/Maps/_build/DynoSanayi_report.json
# dims (X, Y, Z) = Unity (x, z, y). Blender +X = Unity +X and Blender +Y = Unity +Z once ArenaKit has turned the model.
# Shops, shutters, signs: the door looks along Blender +Y (the street side); the C# yaws them to their side of the street.
# Sizes and offsets here are numbers in the C# file too (see the report's raw/center): change them together.
import bpy, math, os, sys, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism = F.b2, F.cyl, F.pprism

# ---- palette cells
ASPH_A, ASPH_B, ASPH_C, ASPH_W = "2f2c2a", "33333b", "2b2b30", "3b3b40"
CONC_A, CONC_B, CONC_C, CONC_D = "8c8c8c", "808080", "7a7c74", "55555b"
SHOP_A, SHOP_B, SHOP_C = "5a5a60", "62626a", "6b6b70"
GRAVEL, OIL, PAINT, PAINT_Y = "8c806b", "232428", "d9d9d3", "e0b030"
CREAM, CREAM_D, BRICK, BRICK_D = "f0e6d0", "cfc8b6", "8f4230", "7a3e30"
CORR, CORR_D, CORR_L, CORR_B = "62666c", "424c5c", "8a8d92", "292629"
TRIM_C, TRIM_L, CEIL = "b0afa8", "d0cfc8", "9a9a94"
RED, RED_D, BLUE, BLUE_D, GREEN, YELLOW, ORANGE = "cc1f1a", "9e2e24", "24579a", "30475c", "337342", "f5cc1a", "d9731a"
IRON, IRON_D, IRON_M, IRON_L, STEEL, STEEL_L = "2b2d33", "1f1f24", "4a4e54", "6b7380", "8e949b", "b6bdc4"
RUST, RUST_D = "8c3d24", "69391c"
GLASS, LIT, LAMP, NEON_C, NEON_O = "3b4f60", "ffe27a", "fff2bf", "22e6ff", "ff591a"
WOOD, WOOD_D, WOOD_L = "6e4a2a", "4b3524", "997040"
TYRE, TYRE_L, SCREEN = "1a1a1c", "2e2c2a", "121214"
WHITE, FLAG_R = "f2f2ed", "d62828"
DUSK_A, DUSK_B, DUSK_C, DUSK_D = "3a3a40", "45423d", "2c2e33", "40335a"
ROOF_T, TANK, SOLAR = "5a5a60", "9aa0a8", "172438"


def beam(mb, p0, p1, w, col):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    if d.length < 1e-6:
        return
    dn = d.normalized()
    ref = Vector((0, 0, 1)) if abs(dn.z) < 0.9 else Vector((1, 0, 0))
    a = dn.cross(ref).normalized() * (w / 2)
    b = dn.cross(a).normalized() * (w / 2)
    c = (p0 + p1) / 2
    q0 = [p0 + a + b, p0 - a + b, p0 - a - b, p0 + a - b]
    q1 = [p1 + a + b, p1 - a + b, p1 - a - b, p1 + a - b]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([q0[i], q0[j], q1[j], q1[i]], col, away=c)


def flat(mb, x0, x1, y0, y1, z, col):
    mb.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], col, hint=(0, 0, 1))


def tyres(mb, cx, cy, n, r=0.33, h=0.2, z0=0.0):
    """A stack: each tyre only its sides and top ring, nothing touching face to face."""
    for i in range(n):
        z = z0 + i * h
        cyl(mb, cx, cy, z, z + h * 0.5, r, r * 1.03, 8, TYRE, bottom=False, top=TYRE)
        cyl(mb, cx, cy, z + h * 0.5, z + h, r * 1.03, r, 8, TYRE_L, bottom=False, top=TYRE if i < n - 1 else IRON_M)


def drum(mb, cx, cy, col, r=0.3, h=0.9):
    cyl(mb, cx, cy, 0.0, h * 0.33, r, r, 10, col, bottom=False, top=col)
    cyl(mb, cx, cy, h * 0.33, h * 0.36, r * 1.03, r * 1.03, 10, IRON_M, bottom=False, top=IRON_M)
    cyl(mb, cx, cy, h * 0.36, h * 0.66, r, r, 10, col, bottom=False, top=col)
    cyl(mb, cx, cy, h * 0.66, h * 0.69, r * 1.03, r * 1.03, 10, IRON_M, bottom=False, top=IRON_M)
    cyl(mb, cx, cy, h * 0.69, h, r, r, 10, col, bottom=False, top=shade_top(col))


def shade_top(col):
    return F.shade(col, 0.82)


def window(mb, cx, z0, z1, w, y, frame, glass, nx=2):
    """On a wall whose face is y, looking along +Y."""
    b2(mb, cx - w / 2, cx + w / 2, y, y + 0.04, z0, z1, frame, skip=("-y",))
    b2(mb, cx - w / 2 + 0.07, cx + w / 2 - 0.07, y + 0.04, y + 0.06, z0 + 0.07, z1 - 0.07, glass, skip=("-y",))
    if nx == 2:
        b2(mb, cx - 0.025, cx + 0.025, y + 0.06, y + 0.075, z0 + 0.07, z1 - 0.07, frame, skip=("-y",))


# ---- a shop: 4.96 wide, door plane at y = 3.5 (street side), the housing out to 3.72
HW, YF, YB = 2.48, 3.5, -3.5
DOOR_HW, DOOR_H = 2.2, 3.4


def shop(variant):
    def fn(mb):
        if variant == "A":
            wall, wall2, trim, H = CREAM, CREAM_D, RED_D, 5.6
        elif variant == "B":
            wall, wall2, trim, H = BRICK, BRICK_D, TRIM_C, 6.4
        else:
            wall, wall2, trim, H = CORR, CORR_L, BLUE_D, 4.8
        T = 0.3
        yi = YF - T
        # Front: piers and the band above the door.
        for s in (-1, 1):
            x0, x1 = (-HW, -DOOR_HW) if s < 0 else (DOOR_HW, HW)
            b2(mb, x0, x1, yi, YF, 0.0, DOOR_H, wall2 if variant != "B" else wall, skip=("-z", "+z"))
        b2(mb, -HW, HW, yi, YF, DOOR_H, H, wall, skip=("-y",), bot=IRON_M)
        # Sides, back, ceiling, roof: open at the bottom.
        for s in (-1, 1):
            x0, x1 = (-HW, -HW + 0.14) if s < 0 else (HW - 0.14, HW)
            b2(mb, x0, x1, YB, yi, 0.0, H, wall, skip=("-z", "+y"))
        b2(mb, -HW + 0.14, HW - 0.14, YB, YB + 0.2, 0.0, H, wall2, skip=("-z", "+x", "-x"))
        b2(mb, -HW + 0.14, HW - 0.14, YB + 0.2, yi, 3.9, 4.0, CEIL, skip=("+z", "+x", "-x", "+y", "-y"))
        flat(mb, -HW + 0.14, HW - 0.14, YB + 0.2, yi, H - 0.12, ROOF_T)
        # The shutter's housing and a trim line above the sign.
        b2(mb, -DOOR_HW - 0.08, DOOR_HW + 0.08, YF, YF + 0.22, DOOR_H + 0.02, DOOR_H + 0.42, CORR_D, skip=("-y",))
        for s in (-1, 1):
            b2(mb, s * DOOR_HW - 0.03, s * DOOR_HW + 0.03, YF, YF + 0.05, 0.0, DOOR_H, IRON_M, skip=("-y", "-z"))
        b2(mb, -HW + 0.02, HW - 0.02, YF, YF + 0.03, H - 0.3, H - 0.18, trim, skip=("-y",))
        if variant == "C":
            for s in (-1, 1):
                for k in range(2):
                    x = s * (DOOR_HW + 0.09 + k * 0.1)
                    b2(mb, x - 0.015, x + 0.015, YF, YF + 0.03, 0.0, DOOR_H, CORR_L, skip=("-y", "-z"))
        # Upper-floor windows, the small office over the shop.
        if variant == "A":
            window(mb, -1.25, 4.8, 5.25, 1.2, YF, TRIM_L, LIT)
            window(mb, 1.25, 4.8, 5.25, 1.2, YF, TRIM_L, GLASS)
        elif variant == "B":
            window(mb, -1.25, 4.9, 5.85, 1.3, YF, TRIM_C, GLASS)
            window(mb, 1.25, 4.9, 5.85, 1.3, YF, TRIM_C, LIT)
            b2(mb, 0.65, 1.85, YF, YF + 0.2, 4.78, 4.86, IRON_M, skip=("-y",))        # a little balcony sill
            b2(mb, 0.25, 0.65, YF, YF + 0.2, 4.95, 5.35, TRIM_L, skip=("-y",))        # the AC box

        # ---- inside
        yb = YB + 0.2
        b2(mb, -1.6, 1.3, yb, yb + 0.03, 1.15, 2.7, "e6c35a" if variant == "A" else WOOD_L, skip=("-y",))        # pegboard
        r = random.Random(11 if variant == "A" else 23 if variant == "B" else 37)
        for i in range(9):
            x = -1.42 + i * 0.3
            h0, h = r.uniform(1.3, 1.9), r.uniform(0.35, 0.7)
            b2(mb, x, x + r.uniform(0.05, 0.12), yb + 0.03, yb + 0.07, h0, h0 + h, r.choice([RED, STEEL, IRON_M, BLUE, ORANGE]), skip=("-y",))
        # Workbench on the left, with a vice and an engine block on it.
        bx0, bx1 = -HW + 0.14, -HW + 0.84
        by0, by1 = yb + 0.02, yb + 2.4
        b2(mb, bx0, bx1, by0, by1, 0.86, 0.96, WOOD, skip=("-x",))
        for yy in (by0 + 0.05, by1 - 0.13):
            b2(mb, bx0 + 0.05, bx1 - 0.05, yy, yy + 0.08, 0.0, 0.86, IRON_M, skip=("-z", "+z"))
        b2(mb, bx0 + 0.1, bx1 - 0.08, by0 + 0.3, by0 + 1.05, 0.96, 1.42, IRON_M, skip=("-z",))
        b2(mb, bx0 + 0.18, bx1 - 0.16, by0 + 0.4, by0 + 0.95, 1.42, 1.62, IRON, skip=("-z",))
        b2(mb, bx0 + 0.15, bx1 - 0.15, by1 - 0.55, by1 - 0.25, 0.96, 1.16, BLUE_D, skip=("-z",))
        # The red tool chest.
        tx0, tx1, ty0, ty1 = HW - 1.04, HW - 0.2, yb + 0.02, yb + 0.72
        b2(mb, tx0, tx1, ty0, ty1, 0.0, 1.12, RED, skip=("-z",))
        for k in range(4):
            z = 0.16 + k * 0.23
            b2(mb, tx0 + 0.06, tx1 - 0.06, ty1, ty1 + 0.02, z, z + 0.17, RED_D, skip=("-y",))
            b2(mb, tx0 + 0.25, tx1 - 0.25, ty1 + 0.02, ty1 + 0.04, z + 0.07, z + 0.1, STEEL_L, skip=("-y",))
        tyres(mb, HW - 0.55, yb + 1.45, 5)
        tyres(mb, HW - 0.55, yb + 2.25, 3)
        # A tube lamp under the ceiling.
        b2(mb, -0.7, 0.7, yb + 2.3, yb + 2.45, 3.82, 3.9, LAMP, skip=("+z",))

        # ---- on the roof
        rz = H - 0.12
        if variant in ("A", "B"):
            # The rooftop solar water heater of every Turkish neighbourhood: a tilted panel, a white tank.
            px0, px1, py0, py1 = -1.6, -0.2, -2.3, -1.2
            mb.face([(px0, py0, rz + 0.06), (px1, py0, rz + 0.06), (px1, py1, rz + 0.7), (px0, py1, rz + 0.7)], SOLAR, hint=(0, 0.5, 1))
            for x in (px0 + 0.05, px1 - 0.05):
                beam(mb, (x, py1 - 0.05, rz), (x, py1 - 0.05, rz + 0.66), 0.05, IRON_M)
            cyl(mb, -0.9, py1 + 0.35, rz + 0.45, rz + 0.95, 0.27, 0.27, 8, TANK, top=WHITE)
            for x in (-1.1, -0.7):
                beam(mb, (x, py1 + 0.35, rz), (x, py1 + 0.35, rz + 0.45), 0.05, IRON_M)
        if variant == "B":
            cyl(mb, 1.25, -1.6, rz, rz + 0.85, 0.42, 0.42, 8, BLUE, bottom=False, top=BLUE_D)
            beam(mb, (1.9, 1.5, rz), (1.9, 1.5, rz + 1.2), 0.04, IRON_M)
            beam(mb, (1.55, 1.5, rz + 1.1), (2.25, 1.5, rz + 1.1), 0.03, IRON_M)
        if variant == "C":
            cyl(mb, -1.0, -0.5, rz, rz + 0.53, 0.17, 0.17, 8, STEEL, bottom=False, top=STEEL)
            cyl(mb, -1.0, -0.5, rz + 0.5, rz + 0.72, 0.28, 0.1, 8, STEEL_L, bottom=True, top=STEEL_L)
            b2(mb, 0.5, 1.6, -2.0, -1.2, rz, rz + 0.55, CORR_D, skip=("-z",))
    return fn


def shutter(mb):
    """Slats along X, the door's 4.4 x 3.4, 8 cm deep, seen on its +Y side. The C# squeezes it up into the housing."""
    W, H = 2.2, 3.4
    n = 17
    for i in range(n):
        z0, z1 = i * H / n, (i + 1) * H / n
        zm = (z0 + z1) / 2
        c0, c1 = (CORR_L, CORR) if i % 2 == 0 else (STEEL, CORR)
        if i in (4, 5, 6):
            c0, c1 = (BLUE, BLUE_D)
        # The ridged face: two faces per slat, either side.
        for sgn, y_out, y_mid in ((1, 0.04, 0.02), (-1, -0.04, -0.02)):
            mb.face([(-W, y_mid, z0), (W, y_mid, z0), (W, y_out, zm), (-W, y_out, zm)], c0, hint=(0, sgn, 0.5))
            mb.face([(-W, y_out, zm), (W, y_out, zm), (W, y_mid, z1), (-W, y_mid, z1)], c1, hint=(0, sgn, -0.5))
    # The heavy bottom bar and a padlock, on the street side.
    b2(mb, -W, W, 0.042, 0.06, 0.0, 0.14, CORR_D, skip=("-y",))
    b2(mb, -0.12, 0.12, 0.06, 0.08, 0.02, 0.12, YELLOW, skip=("-y",))
    for s in (-1, 1):
        mb.face([(s * W, -0.04, 0), (s * W, 0.04, 0), (s * W, 0.04, H), (s * W, -0.04, H)], IRON_M, hint=(s, 0, 0))
    mb.face([(-W, -0.04, H), (W, -0.04, H), (W, 0.04, H), (-W, 0.04, H)], IRON_M, hint=(0, 0, 1))
    mb.face([(-W, -0.04, 0), (W, -0.04, 0), (W, 0.04, 0), (-W, 0.04, 0)], IRON_M, hint=(0, 0, -1))


def sign(mb):
    """The fascia board: 4.6 x 0.14 x 0.8, open at the back (it sits on the wall). Text from the C#, on the panel."""
    W, H, D = 2.3, 0.8, 0.14
    b2(mb, -W, W, 0, D, 0, H, IRON_M, skip=("-y", "+y"))
    # Frame and panel: the panel set back from the frame's lip.
    lip = 0.05
    b2(mb, -W, W, D - 0.02, D, H - lip, H, RED_D, skip=("-y", "+z", "-x", "+x", "-z"))
    b2(mb, -W, W, D - 0.02, D, 0, lip, RED_D, skip=("-y", "+z", "-x", "+x", "-z"))
    b2(mb, -W, -W + lip, D - 0.02, D, lip, H - lip, RED_D, skip=("-y", "+z", "-x", "+x", "-z"))
    b2(mb, W - lip, W, D - 0.02, D, lip, H - lip, RED_D, skip=("-y", "+z", "-x", "+x", "-z"))
    mb.face([(-W + lip, D - 0.02, lip), (W - lip, D - 0.02, lip), (W - lip, D - 0.02, H - lip), (-W + lip, D - 0.02, H - lip)], "f4ecd8", hint=(0, 1, 0))
    # The inner lip of the frame.
    for a, b in (((-W + lip, lip), (W - lip, lip)), ((W - lip, lip), (W - lip, H - lip)), ((W - lip, H - lip), (-W + lip, H - lip)), ((-W + lip, H - lip), (-W + lip, lip))):
        mb.face([(a[0], D - 0.02, a[1]), (b[0], D - 0.02, b[1]), (b[0], D, b[1]), (a[0], D, a[1])], IRON_M, away=(0, D + 1, H / 2))


def sign_blade(mb):
    """A lit box sticking out of the wall, seen along the street: 1.4 x 0.22 x 1.1, the bracket at -X."""
    b2(mb, -0.5, 0.7, -0.11, 0.11, 0.0, 1.1, IRON_M, skip=())
    for sgn in (-1, 1):
        y = sgn * 0.11
        y2 = sgn * 0.125
        y0, y1 = (y2, y) if sgn < 0 else (y, y2)
        b2(mb, -0.44, 0.64, y0, y1, 0.06, 1.04, "fff2bf", skip=("-y" if sgn > 0 else "+y",))
    for z in (0.15, 0.95):
        beam(mb, (-0.7, 0, z), (-0.5, 0, z), 0.07, IRON)
    b2(mb, -0.7, -0.66, -0.09, 0.09, 0.05, 1.05, IRON, skip=("-x",))


def canopy(mb):
    """A tin awning over the door: 4.92 wide, out 1.2, sloping from 0.5 at the wall to 0 at the lip."""
    W, D, H, T = 2.46, 1.2, 0.46, 0.04
    n = 12
    for i in range(n):
        x0, x1 = -W + i * 2 * W / n, -W + (i + 1) * 2 * W / n
        col = CORR_L if i % 2 == 0 else "a6adb8"
        if i in (3, 8):
            col = RUST
        mb.face([(x0, 0, H + T), (x1, 0, H + T), (x1, D, T), (x0, D, T)], col, hint=(0, 0.3, 1))
        mb.face([(x0, 0, H), (x1, 0, H), (x1, D, 0), (x0, D, 0)], CORR_D, hint=(0, -0.3, -1))
    mb.face([(-W, D, 0), (W, D, 0), (W, D, T), (-W, D, T)], IRON_M, hint=(0, 1, 0))
    for s in (-1, 1):
        mb.face([(s * W, 0, H), (s * W, D, 0), (s * W, D, T), (s * W, 0, H + T)], IRON_M, hint=(s, 0, 0))


def tea(mb):
    """The tea corner (2.6 x 1.8 x 2.5): a table with a semaver and double pots, stools, a crate, a striped awning."""
    # Table, its top at 0.82.
    tx0, tx1, ty0, ty1 = -1.15, 0.45, -0.1, 0.72
    b2(mb, tx0, tx1, ty0, ty1, 0.76, 0.82, WOOD_L)
    for x in (tx0 + 0.06, tx1 - 0.12):
        for y in (ty0 + 0.06, ty1 - 0.12):
            b2(mb, x, x + 0.06, y, y + 0.06, 0.0, 0.76, WOOD_D, skip=("-z", "+z"))
    # The stove (semaver): stainless, tapered, a chimney, on the table.
    sx, sy = -0.6, 0.3
    cyl(mb, sx, sy, 0.82, 0.92, 0.22, 0.2, 10, IRON_M, bottom=False, top=IRON)
    cyl(mb, sx, sy, 0.92, 1.3, 0.19, 0.23, 10, STEEL_L, bottom=False, top=STEEL)
    cyl(mb, sx, sy, 1.3, 1.42, 0.23, 0.14, 10, STEEL, bottom=False, top=STEEL_L)
    cyl(mb, sx, sy, 1.42, 1.62, 0.07, 0.05, 8, IRON_L, bottom=False, top=IRON)
    b2(mb, sx - 0.03, sx + 0.03, sy + 0.2, sy + 0.32, 1.02, 1.08, YELLOW, skip=("-y",))              # the tap
    # The red double teapot on a gas ring, beside it.
    px, py = 0.0, 0.32
    cyl(mb, px, py, 0.82, 0.86, 0.17, 0.17, 8, IRON, bottom=False, top=IRON_M)
    cyl(mb, px, py, 0.88, 1.08, 0.16, 0.14, 8, RED, bottom=False, top=RED_D)
    cyl(mb, px, py, 1.1, 1.26, 0.1, 0.07, 8, FLAG_R, bottom=False, top=RED_D)
    # A tray of tulip glasses.
    b2(mb, 0.02, 0.4, ty0 + 0.02, ty0 + 0.26, 0.82, 0.835, STEEL, skip=("-z",))
    for i, x in enumerate((0.1, 0.21, 0.32)):
        cyl(mb, x, ty0 + 0.14, 0.835, 0.92, 0.025, 0.035, 6, NEON_O if i != 1 else "c9661a", bottom=False, top=RED_D)
    # A gas bottle under the table, stools in front.
    cyl(mb, -0.75, 0.42, 0.0, 0.5, 0.15, 0.15, 8, ORANGE, bottom=False, top=IRON_M)
    for (x, y) in ((-0.7, -0.62), (0.2, -0.62), (0.95, 0.1)):
        b2(mb, x - 0.17, x + 0.17, y - 0.17, y + 0.17, 0.38, 0.43, "b89966" if x < 0.9 else WOOD_L)
        for dx in (-0.12, 0.09):
            for dy in (-0.12, 0.09):
                b2(mb, x + dx, x + dx + 0.03, y + dy, y + dy + 0.03, 0.0, 0.38, WOOD_D, skip=("-z", "+z"))
    # Crates of bottled water on the right.
    b2(mb, 0.72, 1.28, 0.42, 0.88, 0.0, 0.34, RED_D, skip=("-z",))
    b2(mb, 0.76, 1.24, 0.46, 0.84, 0.34, 0.66, BLUE, skip=("-z",))
    # The awning on four poles, striped along X, at 2.2 sloping up to 2.5 at the back.
    for x in (-1.3 + 0.03, 1.3 - 0.03):
        for y, top in ((-0.87, 2.2), (0.87, 2.47)):
            beam(mb, (x, y, 0.0), (x, y, top), 0.05, IRON_M)
    n = 8
    for i in range(n):
        x0, x1 = -1.3 + i * 2.6 / n, -1.3 + (i + 1) * 2.6 / n
        col = FLAG_R if i % 2 == 0 else WHITE
        mb.face([(x0, -0.9, 2.2), (x1, -0.9, 2.2), (x1, 0.9, 2.5), (x0, 0.9, 2.5)], col, hint=(0, -0.1, 1))
        mb.face([(x0, -0.9, 2.17), (x1, -0.9, 2.17), (x1, 0.9, 2.47), (x0, 0.9, 2.47)], CREAM_D, hint=(0, 0.1, -1))


def street(mb):
    """The floor, 44 x 50, its top at z = 0 with the marks above it, centred as Unity z = -3 (-28 .. 22)."""
    r = random.Random(4)
    z0, z1, step = -28.0, 22.0, 2.5
    bands = [(0.0, 3.85, "road"), (3.85, 4.15, "gut"), (4.15, 6.6, "apron"), (6.6, 13.6, "shop"), (13.6, 22.0, "gravel")]
    n = int((z1 - z0) / step + 0.5)
    for k in range(n):
        y0 = z0 + k * step
        y1 = y0 + step
        plaza = y0 >= 10.0
        for s in (-1, 1):
            for b0, b1, kind in bands:
                if kind == "road":
                    col = r.choice([ASPH_A, ASPH_B, ASPH_C])
                elif kind == "gut":
                    col = CONC_D if not plaza else ASPH_W
                elif kind == "apron":
                    col = r.choice([CONC_A, CONC_B, CONC_C]) if not plaza else r.choice([ASPH_W, ASPH_A])
                elif kind == "shop":
                    col = r.choice([SHOP_A, SHOP_B, SHOP_C]) if not plaza else r.choice([ASPH_W, ASPH_C, ASPH_A])
                else:
                    col = GRAVEL
                x0, x1 = (b0, b1) if s > 0 else (-b1, -b0)
                flat(mb, x0, x1, y0, y1, 0.0, col)
    # The skirt round it.
    H = 0.3
    Wd = 22.0
    for s in (-1, 1):
        mb.face([(s * Wd, z0, -H), (s * Wd, z1, -H), (s * Wd, z1, 0), (s * Wd, z0, 0)], DUSK_C, hint=(s, 0, 0))
    for y, sgn in ((z0, -1), (z1, 1)):
        mb.face([(-Wd, y, -H), (Wd, y, -H), (Wd, y, 0), (-Wd, y, 0)], DUSK_C, hint=(0, sgn, 0))
    # Paint +0.015: the road's dashes; the yellow bay edges on the apron, in front of each of the eight doors.
    PZ = 0.015
    y = -27.0
    while y < 15.0:
        flat(mb, -0.08, 0.08, y, y + 2.0, PZ, PAINT)
        y += 4.5
    for row in (7.5, 2.5, -2.5, -7.5):
        for s in (-1, 1):
            xa, xb = (4.42, 6.55) if s > 0 else (-6.55, -4.42)
            for dy in (-2.3, 2.2):
                flat(mb, xa, xb, row + dy, row + dy + 0.1, PZ, PAINT_Y)
            xc = 4.42 if s > 0 else -4.52
            flat(mb, xc, xc + 0.1, row - 2.2, row + 2.2, PZ, PAINT_Y)
    # Patches +0.022 on the road, oil +0.03 on the aprons and shop floors, manholes +0.03 on the road (none over the paint at x = 0).
    for (x0, x1, y0, y1) in ((0.6, 3.1, -12.0, -8.2), (-3.4, -0.9, -4.0, -1.0), (1.0, 3.4, 4.4, 8.6), (-3.2, -0.6, 10.5, 13.5)):
        flat(mb, x0, x1, y0, y1, 0.022, ASPH_W)
    def stain(cx, cy, rad, seed):
        q = random.Random(seed)
        pts = []
        for i in range(9):
            a = 2 * math.pi * i / 9
            d = rad * q.uniform(0.6, 1.1)
            pts.append((cx + d * math.cos(a), cy + d * 0.8 * math.sin(a), 0.03))
        mb.face(pts, OIL, hint=(0, 0, 1))
    k = 0
    for row in (7.5, 2.5, -2.5, -7.5):
        for s in (-1, 1):
            k += 1
            stain(s * (5.4 + (k % 3) * 0.2), row + 0.9 - (k % 4) * 0.6, 0.42 + (k % 3) * 0.1, k)
            stain(s * 9.6, row - 0.8 + (k % 3) * 0.7, 0.6, k + 40)
    for (cx, cy) in ((-1.9, -6.5), (2.1, 1.0), (1.9, 12.5)):
        pts = [(cx + 0.42 * math.cos(2 * math.pi * i / 10), cy + 0.42 * math.sin(2 * math.pi * i / 10), 0.03) for i in range(10)]
        mb.face(pts, IRON, hint=(0, 0, 1))
        for dx in (-0.2, 0.0, 0.2):
            flat(mb, cx + dx - 0.035, cx + dx + 0.035, cy - 0.28, cy + 0.28, 0.036, IRON_M)


def end_block(mb):
    """The block closing the street: 44 x 3 x 10, its face along +Y: two floors of workshops' offices, loading doors."""
    W, D, H = 22.0, 1.5, 10.0
    b2(mb, -W, W, -D, D, 0.0, 3.5, CONC_C, skip=("-z", "+z"))
    b2(mb, -W, W, -D, D, 3.5, 6.0, CREAM_D, skip=("-z", "+z"))
    b2(mb, -W, W, -D, D, 6.0, H, CREAM, skip=("-z", "+z"))
    flat(mb, -W, W, -D, D, H, ROOF_T)
    # Cornice and floor bands.
    b2(mb, -W - 0.0, W + 0.0, D, D + 0.14, 3.42, 3.62, TRIM_C, skip=("-y",))
    b2(mb, -W, W, D, D + 0.14, 9.55, 9.8, TRIM_C, skip=("-y",))
    r = random.Random(9)
    for i in range(13):
        x = -19.2 + i * 3.2
        for z0 in (4.05, 6.75):
            window(mb, x, z0, z0 + 1.45, 1.7, D, TRIM_L, LIT if r.random() < 0.42 else GLASS)
    for x in (-18.0, -11.4, 11.4, 18.0):
        b2(mb, x - 2.0, x + 2.0, D, D + 0.05, 0.0, 2.9, IRON_M, skip=("-y", "-z"))
        for k in range(7):
            z = 0.1 + k * 0.39
            b2(mb, x - 1.9, x + 1.9, D + 0.05, D + 0.08, z, z + 0.3, CORR if k % 2 else CORR_L, skip=("-y", "-z"))


def fence(mb):
    """The plaza's side fence: corrugated sheets, along Y, 8 long, 3.2 high, with posts and rust."""
    L, H, T = 4.0, 3.2, 0.05
    n = 24
    r = random.Random(14)
    for i in range(n):
        y0, y1 = -L + i * 2 * L / n, -L + (i + 1) * 2 * L / n
        col = CORR if i % 2 == 0 else CORR_L
        if r.random() < 0.14:
            col = RUST
        for s in (-1, 1):
            mb.face([(s * T, y0, 0), (s * T, y1, 0), (s * T, y1, H), (s * T, y0, H)], col, hint=(s, 0, 0))
    mb.face([(-T, -L, H), (T, -L, H), (T, L, H), (-T, L, H)], IRON_M, hint=(0, 0, 1))
    for s in (-1, 1):
        mb.face([(-T, s * L, 0), (T, s * L, 0), (T, s * L, H), (-T, s * L, H)], IRON_M, hint=(0, s, 0))
    for y in (-3.6, -1.2, 1.2, 3.6):
        b2(mb, T, 0.13, y - 0.05, y + 0.05, 0, H, IRON_M, skip=("-z", "-x"))
        b2(mb, -0.13, -T, y - 0.05, y + 0.05, 0, H, IRON_M, skip=("-z", "+x"))


def skyline(mb):
    """The far town at dusk: 140 wide, only its street side, blocks with a few lit windows, a minaret, a chimney, a crane."""
    r = random.Random(77)
    x = -70.0
    D = 1.0
    while x < 70.0:
        w = min(r.uniform(6.0, 13.0), 70.0 - x)
        h = r.uniform(12.0, 26.0)
        col = r.choice([DUSK_A, DUSK_B, DUSK_C, DUSK_D])
        b2(mb, x, x + w, -D, D, 0.0, h, col, skip=("-z", "-y"))
        for wy in range(int(h / 3.2)):
            for wx in range(int(w / 2.4)):
                if r.random() < 0.26:
                    wx0, wz0 = x + 0.7 + wx * 2.4, 1.2 + wy * 3.2
                    mb.face([(wx0, D + 0.02, wz0), (wx0 + 1.1, D + 0.02, wz0), (wx0 + 1.1, D + 0.02, wz0 + 1.5), (wx0, D + 0.02, wz0 + 1.5)], LIT, hint=(0, 1, 0))
        x += w
    # A minaret left of the middle, a factory chimney right, in front of the blocks.
    mx, my = -16.0, 1.6
    cyl(mb, mx, my, 0.0, 30.0, 1.1, 0.95, 8, "b5ad98", bottom=False, top=DUSK_A)
    cyl(mb, mx, my, 30.0, 31.0, 0.95, 1.5, 8, "9e9e98", bottom=False, top=DUSK_A)
    cyl(mb, mx, my, 31.0, 35.0, 0.8, 0.8, 8, "b5ad98", bottom=False, top=DUSK_A)
    cyl(mb, mx, my, 35.0, 42.0, 0.85, 0.0, 8, DUSK_B, bottom=False)
    cx, cy = 28.0, 1.6
    cyl(mb, cx, cy, 0.0, 36.0, 1.5, 1.0, 8, BRICK_D, bottom=False, top=IRON_D)
    cyl(mb, cx, cy, 36.0, 37.0, 1.0, 1.18, 8, IRON_M, bottom=False, top=IRON_D)
    # A tower crane.
    kx, ky = 46.0, 1.6
    beam(mb, (kx, ky, 0.0), (kx, ky, 40.0), 0.9, ORANGE)
    beam(mb, (kx - 8.0, ky, 39.0), (kx + 18.0, ky, 39.0), 0.6, ORANGE)
    b2(mb, kx - 8.0, kx - 5.5, ky - 0.7, ky + 0.7, 36.8, 38.7, DUSK_A, skip=())
    beam(mb, (kx + 12.0, ky, 38.7), (kx + 12.0, ky, 30.0), 0.1, IRON_D)


def rig(mb):
    """The dyno deck: 2.9 x 5.8 x 0.32, tread plate over the rollers, hazard edges, wheel-stop rails. No bottom."""
    W, L, H = 1.45, 2.9, 0.32
    b2(mb, -W, W, -L, L, 0.0, H - 0.08, IRON, skip=("-z", "+z"))
    # Deck top in strips of tread plate, a hazard band at each end, a sunken slot where each axle's rollers show.
    k = 0
    ys = [-L, -L + 0.3, -2.3, -0.25, 0.25, 2.3, L - 0.3, L]
    # (the deck is off-centre on the car by -0.15 in the C#: the slots still clear every wheelbase's rollers)
    for a, b in zip(ys, ys[1:]):
        hazard = a in (-L, L - 0.3)
        slot = abs(a + 2.3) < 0.01 or abs(a - 0.25) < 0.01
        if hazard:
            n = 8
            for i in range(n):
                xa, xb = -W + i * 2 * W / n, -W + (i + 1) * 2 * W / n
                flat(mb, xa, xb, a, b, H - 0.08, "f5cc1a" if i % 2 == 0 else IRON_D)
        elif slot:
            flat(mb, -W + 0.22, W - 0.22, a, b, H - 0.22, IRON_D)
            for s in (-1, 1):
                flat(mb, s * W - (0.22 if s > 0 else 0), s * W + (0.22 if s < 0 else 0), a, b, H - 0.08, IRON_M)
            for x, sgn in ((-W + 0.22, 1), (W - 0.22, -1)):
                mb.face([(x, a, H - 0.22), (x, b, H - 0.22), (x, b, H - 0.08), (x, a, H - 0.08)], IRON, hint=(sgn, 0, 0))
            for y, sgn in ((a, 1), (b, -1)):
                mb.face([(-W + 0.22, y, H - 0.22), (W - 0.22, y, H - 0.22), (W - 0.22, y, H - 0.08), (-W + 0.22, y, H - 0.08)], IRON, hint=(0, sgn, 0))
        else:
            flat(mb, -W, W, a, b, H - 0.08, IRON_M)
    # Two rails, raised.
    for s in (-1, 1):
        b2(mb, s * W - (0.1 if s > 0 else 0), s * W + (0.1 if s < 0 else 0), -L, L, H - 0.08, H, STEEL if s > 0 else STEEL, skip=("-z",))


def roller(mb):
    """A drum along X: 2.35 long, 0.46 across, its facets two-tone so it reads as turning, a collar each end."""
    Lh, R = 1.175, 0.23
    n = 12
    def ring(x, r):
        return [(x, r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    stations = [(-Lh, R), (-Lh + 0.1, R), (-Lh + 0.1, R * 0.93), (Lh - 0.1, R * 0.93), (Lh - 0.1, R), (Lh, R)]
    for k in range(len(stations) - 1):
        a = ring(*stations[k])
        b = ring(*stations[k + 1])
        for i in range(n):
            j = (i + 1) % n
            if stations[k][1] == stations[k + 1][1] and abs(stations[k][1] - R) > 1e-6:
                col = STEEL_L if i % 2 == 0 else IRON_L
            else:
                col = IRON_M
            mb.face([a[i], a[j], b[j], b[i]], col, away=(0, 0, 0)) if stations[k][0] != stations[k + 1][0] else mb.face([a[i], a[j], b[j], b[i]], col, hint=(1 if stations[k][1] > stations[k + 1][1] else -1, 0, 0))
    mb.face(ring(-Lh, R), IRON_M, hint=(-1, 0, 0))
    mb.face(ring(Lh, R), IRON_M, hint=(1, 0, 0))


def fan_stand(mb):
    """A neighbourhood pedestal fan as the dyno's cooling fan: 1.1 x 0.6 x 1.75, its cage ring centred at z = 1.2."""
    cz, R = 1.2, 0.55
    # Foot: a cross on the ground. Column. Motor behind the rotor.
    b2(mb, -0.5, 0.5, -0.06, 0.06, 0.0, 0.05, IRON_D, skip=("-z",))
    b2(mb, -0.06, 0.06, -0.3, -0.06, 0.0, 0.05, IRON_D, skip=("-z", "+y"))
    b2(mb, -0.06, 0.06, 0.06, 0.3, 0.0, 0.05, IRON_D, skip=("-z", "-y"))
    cyl(mb, 0, 0, 0.05, cz - 0.22, 0.05, 0.05, 6, STEEL, bottom=False, top=STEEL)
    F.cylY(mb, 0, cz, -0.26, -0.08, 0.13, 8, IRON_M, STEEL)
    n = 16
    def ring(y, r0, r1, col):
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            p = lambda r, a: (r * math.cos(a), y, cz + r * math.sin(a))
            mb.face([p(r0, a0), p(r0, a1), p(r1, a1), p(r1, a0)], col, hint=(0, 1, 0))
            mb.face([p(r1, a0), p(r1, a1), p(r0, a1), p(r0, a0)], col, hint=(0, -1, 0))
    # The cage's outer band (the fan's rotor turns inside it, between y = -0.05 and 0.05).
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        p = lambda r, a, y: (r * math.cos(a), y, cz + r * math.sin(a))
        mb.face([p(R, a0, -0.1), p(R, a1, -0.1), p(R, a1, 0.1), p(R, a0, 0.1)], STEEL_L, away=(0, 0, cz))
        mb.face([p(R - 0.04, a0, 0.1), p(R - 0.04, a1, 0.1), p(R - 0.04, a1, -0.1), p(R - 0.04, a0, -0.1)], IRON_M, hint=(-math.cos(a0 + math.pi / n), 0, -math.sin(a0 + math.pi / n)))
    ring(0.1, R - 0.04, R, STEEL)
    ring(-0.1, R - 0.04, R, STEEL)
    # Grille bars on the street and car sides.
    for k in range(12):
        a = k * math.pi / 6 + 0.26
        ca, sa = math.cos(a), math.sin(a)
        for y in (0.12, -0.12):
            beam(mb, (0.13 * ca, y, cz + 0.13 * sa), ((R - 0.03) * ca, y, cz + (R - 0.03) * sa), 0.012, STEEL)
    # So the model is 0.6 deep and the foot wide: nothing more, the foot's y arms are the deepest thing.


def fan_blade(mb):
    """The rotor: 0.92 across, 0.1 deep, turning about Blender Y. Four orange blades and a hub."""
    cz = 0.0
    F.cylY(mb, 0, cz, -0.05, 0.05, 0.1, 8, IRON_M, YELLOW)
    R = 0.46
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.2
        pts = []
        for r, da, y in ((0.09, -0.26, -0.03), (R, -0.38, 0.03), (R, 0.24, -0.03), (0.09, 0.2, 0.03)):
            pts.append((r * math.cos(a + da), y, r * math.sin(a + da)))
        mb.face(pts, "ff731a", hint=(0, 1, 0))
        mb.face(list(reversed(pts)), "f28c26", hint=(0, -1, 0))


def lamp(mb):
    """A street lamp: 6.6 tall, the arm out along +X to the head at x = 1.65 (the model's x from -0.2 to 1.9)."""
    b2(mb, -0.2, 0.2, -0.2, 0.2, 0.0, 0.5, CONC_B, skip=("-z",))
    cyl(mb, 0, 0, 0.5, 6.3, 0.08, 0.05, 8, IRON_M, bottom=False, top=IRON_M)
    beam(mb, (0, 0, 6.2), (1.5, 0, 6.5), 0.08, IRON_M)
    b2(mb, 1.4, 1.9, -0.11, 0.11, 6.42, 6.6, IRON_L, skip=("-z",))
    mb.face([(1.42, -0.09, 6.42), (1.88, -0.09, 6.42), (1.88, 0.09, 6.42), (1.42, 0.09, 6.42)], LAMP, hint=(0, 0, -1))


def junk(mb):
    """Yard clutter: 2.2 x 1.6 x 1.3: stacked tyres, drums, a pallet, an old bumper against them."""
    b2(mb, -1.05, -0.05, -0.75, 0.2, 0.09, 0.14, WOOD_L, skip=("-z",))
    for x in (-1.0, -0.6, -0.15):
        b2(mb, x, x + 0.1, -0.75, 0.2, 0.0, 0.09, WOOD_D, skip=("-z", "+z"))
    tyres(mb, -0.75, 0.42, 6, r=0.36)
    tyres(mb, -0.08, 0.5, 4, r=0.3)
    drum(mb, 0.72, 0.42, BLUE, r=0.3, h=0.92)
    drum(mb, 0.62, -0.32, RED_D, r=0.28, h=0.86)
    cyl(mb, -0.55, -0.3, 0.14, 0.44, 0.25, 0.22, 8, IRON_M, bottom=False, top=IRON)
    beam(mb, (0.15, -0.78, 0.06), (1.08, -0.6, 0.22), 0.1, STEEL)


def bunting(mb):
    """String of little flags, along Y, 13.4 long: a wire sagging 0.42, triangles hanging from it (both sides)."""
    L, S = 6.7, 0.42
    n = 24
    def wy(t):
        return -L + 2 * L * t
    def wz(t):
        return 0.9 - S * (1 - (2 * t - 1) ** 2)
    for i in range(n):
        t0, t1 = i / n, (i + 1) / n
        beam(mb, (0, wy(t0), wz(t0)), (0, wy(t1), wz(t1)), 0.02, IRON_D)
        tm = (t0 + t1) / 2
        ya, yb = wy(t0) + 0.05, wy(t1) - 0.05
        za, zb = wz(t0) - 0.012, wz(t1) - 0.012
        tip = (0, wy(tm), wz(tm) - 0.42)
        col = FLAG_R if i % 2 == 0 else WHITE
        mb.face([(0, ya, za), (0, yb, zb), tip], col, hint=(1, 0, 0))
        mb.face([(0, ya, za), (0, yb, zb), tip], F.shade(col, 0.9), hint=(-1, 0, 0))


def screen(mb):
    """The dyno board on scaffolding: x +-9, its dark face (17 x 8) along +Y at y = 0.35, bottom at 4.2, top 12.2; lamps over."""
    SW, SB, ST, YFC = 8.5, 4.2, 12.2, 0.35
    # Back plate and bezel.
    b2(mb, -SW - 0.25, SW + 0.25, -0.05, 0.25, SB - 0.25, ST + 0.25, IRON, skip=())
    mb.face([(-SW, YFC, SB), (SW, YFC, SB), (SW, YFC, ST), (-SW, YFC, ST)], SCREEN, hint=(0, 1, 0))
    for (x0, x1, z0, z1) in ((-SW - 0.25, SW + 0.25, SB - 0.25, SB), (-SW - 0.25, SW + 0.25, ST, ST + 0.25), (-SW - 0.25, -SW, SB, ST), (SW, SW + 0.25, SB, ST)):
        mb.face([(x0, 0.4, z0), (x1, 0.4, z0), (x1, 0.4, z1), (x0, 0.4, z1)], IRON_M, hint=(0, 1, 0))
    # The bezel's lip from 0.25 to 0.4, and the face's rebate from 0.35 to 0.4.
    for (x0, z0, x1, z1) in ((-SW - 0.25, SB - 0.25, SW + 0.25, SB - 0.25), (SW + 0.25, SB - 0.25, SW + 0.25, ST + 0.25), (SW + 0.25, ST + 0.25, -SW - 0.25, ST + 0.25), (-SW - 0.25, ST + 0.25, -SW - 0.25, SB - 0.25)):
        mb.face([(x0, 0.25, z0), (x1, 0.25, z1), (x1, 0.4, z1), (x0, 0.4, z0)], IRON_M, away=(0, 0.3, (SB + ST) / 2))
    for (x0, z0, x1, z1) in ((-SW, SB, SW, SB), (SW, SB, SW, ST), (SW, ST, -SW, ST), (-SW, ST, -SW, SB)):
        mb.face([(x0, YFC, z0), (x1, YFC, z1), (x1, 0.4, z1), (x0, 0.4, z0)], IRON, hint=(-(x0 + x1) / 2 / max(abs((x0 + x1) / 2), 1e-3) if abs(x0 + x1) > 1 else 0, 0, -((z0 + z1) / 2 - (SB + ST) / 2) / max(abs((z0 + z1) / 2 - (SB + ST) / 2), 1e-3) if abs(x0 + x1) <= 1 else 0))
    # Scaffold: six legs behind it, braces, a walkway under it.
    for x in (-8.8, -3.0, 3.0, 8.8):
        for y in (-0.55, 0.12):
            beam(mb, (x, y, 0.0), (x, y, ST + 0.2), 0.12, RUST if x in (-3.0, 8.8) else IRON_M)
        beam(mb, (x, -0.55, 0.1), (x, 0.12, 2.1), 0.05, IRON_L)
        beam(mb, (x + 0.055, 0.12, 2.1), (x + 0.055, -0.55, 4.0), 0.05, IRON_L)
    for (a, b) in ((-8.8, -3.0), (-3.0, 3.0), (3.0, 8.8)):
        beam(mb, (a, -0.55, 0.2), (b, -0.55, 3.9), 0.06, IRON_L)
        beam(mb, (b, -0.47, 0.2), (a, -0.47, 3.9), 0.06, IRON_L)
    b2(mb, -9.0, 9.0, -0.6, 0.6, 3.56, 3.68, IRON_M)
    for x in (-8.9, 8.9):
        b2(mb, x - 0.1, x + 0.1, 0.42, 0.58, 3.68, 3.94, STEEL_L, skip=("-z",))
    b2(mb, -8.95, 8.95, 0.47, 0.53, 3.92, 3.95, STEEL_L, skip=())
    # Four lamps on arms over the top.
    for x in (-6.0, -2.0, 2.0, 6.0):
        beam(mb, (x, 0.0, ST + 0.25), (x, 0.42, ST + 0.72), 0.05, IRON_M)
        b2(mb, x - 0.32, x + 0.32, 0.25, 0.6, ST + 0.62, ST + 0.8, IRON_L)
        mb.face([(x - 0.28, 0.28, ST + 0.615), (x + 0.28, 0.28, ST + 0.615), (x + 0.28, 0.57, ST + 0.615), (x - 0.28, 0.57, ST + 0.615)], LAMP, hint=(0, 0, -1))


PIVOTED = set()
PARTS = [
    ("DynoSanayiStreet", street, (44.0, 50.0, 0.336), 4000),
    ("DynoSanayiShop", shop("A"), (4.96, 7.22, 6.43), 2500),
    ("DynoSanayiShopB", shop("B"), (4.96, 7.22, 7.48), 2500),
    ("DynoSanayiShopC", shop("C"), (4.96, 7.22, 5.4), 2500),
    ("DynoSanayiShutter", shutter, (4.4, 0.12, 3.4), 400),
    ("DynoSanayiSign", sign, (4.6, 0.14, 0.8), 200),
    ("DynoSanayiSignBlade", sign_blade, (1.4, 0.25, 1.1), 200),
    ("DynoSanayiCanopy", canopy, (4.92, 1.2, 0.5), 200),
    ("DynoSanayiTea", tea, (2.6, 1.8, 2.5), 1500),
    ("DynoSanayiScreen", screen, (18.0, 1.21, 13.0), 1500),
    ("DynoSanayiEnd", end_block, (44.0, 3.14, 10.0), 2500),
    ("DynoSanayiFence", fence, (0.26, 8.0, 3.2), 300),
    ("DynoSanayiSkyline", skyline, (140.0, 4.1, 42.0), 2500),
    ("DynoSanayiRig", rig, (2.9, 5.8, 0.32), 300),
    ("DynoSanayiRoller", roller, (2.35, 0.46, 0.46), 300),
    ("DynoSanayiFan", fan_stand, (1.1, 0.6, 1.75), 600),
    ("DynoSanayiFanBlade", fan_blade, (0.905, 0.1, 0.905), 150),
    ("DynoSanayiLamp", lamp, (2.1, 0.4, 6.6), 200),
    ("DynoSanayiJunk", junk, (2.218, 1.64, 1.2), 1000),
    ("DynoSanayiBunting", bunting, (0.02, 13.4, 0.849), 500),
]
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "DynoSanayi.blend")
OUT_REPORT = os.path.join(HERE, "DynoSanayi_report.json")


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
        rep.append({"key": key, "target": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "center": [round(v, 3) for v in rc], "tris": tris,
                    "tris_ok": tris <= limits[key], "uv_in_cells": uv_ok})
        print("PART", key, "raw", [round(v, 3) for v in raw], "c", [round(v, 3) for v in rc], "dims", [round(v, 2) for v in dims], "tris", tris, flag_, flush=True)
    print("PARTS_FLAGGED", bad, flush=True)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)


if __name__ == "__main__":
    main()
