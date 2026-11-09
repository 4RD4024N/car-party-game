# -*- coding: utf-8 -*-
# GECE AVI map 4 - "Sular Altindaki Kasaba" (docs/MapPlan.md 3.18.4): a town half drowned by a dam lake. Causeway
# streets over shallow water, narrow piers over the deep canals, flat roofs with ramps, the dam to the north and the
# church tower sticking out of the town pool.
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/HauntDrown.py
# Out:   Assets/_Game/Art/Resources/Party/HauntDrown*.fbx, ArtSource/Maps/HauntDrown.blend, ArtSource/Maps/_build/HauntDrown_report.json
# Sizes are (X, Y, Z) = Unity box (x, z, y). A model's front is Blender +Y (ArenaKit turns it to the box's +Z), its +X
# stays the box's +X. HauntDrownArena.cs places these: keep the heights named below in step with it.
import bpy, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
TAU = 2 * math.pi

# Palette cells by what they are here.
COBBLE = ("#585C54", "#45454A", "#7C7F76", "#585C54", "#8A8A85")
FLAG = ("#8A8270", "#7C7F76", "#8C8578", "#A89F8C")
ROCK = ("#5B5146", "#665C52", "#7D746A")
ALGAE = "#2F4A2B"
ALGAE2 = "#3B5A35"
SILT = "#4C4729"
STAIN = "#66543D"
GLASS = "#3B4F60"
LIT = "#FFE27A"
FRAME = "#CFC8B6"
RUST = "#69391C"
RUST2 = "#8A4A24"
STEEL = "#5A5F66"
CONC = "#6B6B70"
CONC2 = "#8C8C8C"
CONC3 = "#808080"
CONC4 = "#6B6E66"
CONC5 = "#45423D"
TOWER = ("#8A8270", "#7C7F76", "#8C8578")
TAR = ("#2D2B29", "#333339", "#3D3D45", "#29292E")


def hash01(i, salt=0):
    v = math.sin(i * 12.9898 + salt * 78.233) * 43758.5453
    return v - math.floor(v)


def pick(cols, i, salt=0):
    return cols[int(hash01(i, salt) * len(cols)) % len(cols)]


def tiled_top(mb, x0, x1, y0, y1, z, nx, ny, cols, salt=0):
    """A flat top cut into tiles of varied colour (one plane, side by side: nothing overlaps)."""
    for i in range(nx):
        for j in range(ny):
            xa, xb = x0 + (x1 - x0) * i / nx, x0 + (x1 - x0) * (i + 1) / nx
            ya, yb = y0 + (y1 - y0) * j / ny, y0 + (y1 - y0) * (j + 1) / ny
            mb.face([(xa, ya, z), (xb, ya, z), (xb, yb, z), (xa, yb, z)], pick(cols, i * 37 + j, salt), hint=(0, 0, 1))


def proud(mb, side, a0, a1, z0, z1, plane, depth, col):
    """A panel standing proud of a wall. side: '+x','-x','+y','-y'; plane: the wall's coordinate on that axis; a: along it."""
    if side == "+x":
        F.b2(mb, plane, plane + depth, a0, a1, z0, z1, col, skip=("-x",))
    elif side == "-x":
        F.b2(mb, plane - depth, plane, a0, a1, z0, z1, col, skip=("+x",))
    elif side == "+y":
        F.b2(mb, a0, a1, plane, plane + depth, z0, z1, col, skip=("-y",))
    else:
        F.b2(mb, a0, a1, plane - depth, plane, z0, z1, col, skip=("+y",))


def window(mb, side, a, z0, z1, plane, width=1.1, lit=False, shut=False):
    proud(mb, side, a - width / 2, a + width / 2, z0, z1, plane, 0.05, FRAME)
    sign = 1 if side[0] == "+" else -1
    glass = "#6E4A2A" if shut else (LIT if lit else GLASS)
    proud(mb, side, a - width / 2 + 0.1, a + width / 2 - 0.1, z0 + 0.1, z1 - 0.1, plane + sign * 0.05, 0.03, glass)


def water_marks(mb, x0, x1, y0, y1, zb, z_algae, z_stain):
    """Band of algae at the waterline and a stain above it, each a little proud of the walls below it."""
    F.b2(mb, x0 - 0.04, x1 + 0.04, y0 - 0.04, y1 + 0.04, zb, z_algae, ALGAE, skip=("-z",))
    F.b2(mb, x0 - 0.02, x1 + 0.02, y0 - 0.02, y1 + 0.02, zb, z_stain, SILT, skip=("-z",))


def gable(mb, w, d, eave, ridge, o, roofs, wall):
    """A pitched roof, ridge along X, overhanging by o, in rows of tiles."""
    rows = 5
    for sgn in (1, -1):
        for r in range(rows):
            t0, t1 = r / rows, (r + 1) / rows
            ya, yb = sgn * (d / 2 + o) * (1 - t0), sgn * (d / 2 + o) * (1 - t1)
            za, zb = eave - 0.15 + (ridge - eave + 0.15) * t0, eave - 0.15 + (ridge - eave + 0.15) * t1
            cells = 6
            for c in range(cells):
                xa, xb = -w / 2 - o + (w + 2 * o) * c / cells, -w / 2 - o + (w + 2 * o) * (c + 1) / cells
                col = pick(roofs, r * 13 + c + (10 if sgn > 0 else 40), 3)
                mb.face([(xa, ya, za), (xb, ya, za), (xb, yb, zb), (xa, yb, zb)], col, hint=(0, sgn * 0.6, 0.8))
    # Gables, in the walls' planes, above the walls.
    for sgn in (1, -1):
        x = sgn * w / 2
        mb.face([(x, -d / 2, eave), (x, d / 2, eave), (x, 0, ridge - 0.12)], wall, hint=(sgn, 0, 0))
    # Under the eaves (seen from the street).
    mb.face([(-w / 2 - o, -d / 2 - o, eave - 0.15), (w / 2 + o, -d / 2 - o, eave - 0.15),
             (w / 2 + o, d / 2 + o, eave - 0.15), (-w / 2 - o, d / 2 + o, eave - 0.15)], "#38261A", hint=(0, 0, -1))
    # End boards of the overhang.
    for sgn in (1, -1):
        x = sgn * (w / 2 + o)
        mb.face([(x, -d / 2 - o, eave - 0.15), (x, d / 2 + o, eave - 0.15), (x, 0, ridge)], "#4B3524", hint=(sgn, 0, 0))


def house_common(mb, w, d, eave, ridge, wall, roofs, floors, salt):
    zb, o = -1.0, 0.35
    F.b2(mb, -w / 2, w / 2, -d / 2, d / 2, zb, eave, wall, skip=("-z", "+z"))
    water_marks(mb, -w / 2, w / 2, -d / 2, d / 2, zb, 0.3, 0.95)
    gable(mb, w, d, eave, ridge, o, roofs, wall)
    # Chimney through the roof.
    cx, cy = w * 0.22, d * 0.2
    F.b2(mb, cx - 0.5, cx + 0.5, cy - 0.5, cy + 0.5, eave, ridge - 0.25, "#7A3E30", skip=("-z", "+z"))
    F.b2(mb, cx - 0.6, cx + 0.6, cy - 0.6, cy + 0.6, ridge - 0.25, ridge - 0.05, "#45454A", skip=("-z",))
    # Windows: a lit one here and there (somebody never left), shutters on others.
    for f, (z0, z1) in enumerate(floors):
        for side, plane, length in (("+y", d / 2, w), ("-y", -d / 2, w), ("+x", w / 2, d), ("-x", -w / 2, d)):
            n = max(1, int(length // 3.2))
            for i in range(n):
                a = -length / 2 + length * (i + 0.5) / n
                h = hash01(i * 7 + f * 3 + len(side) + int(plane * 3), salt)
                window(mb, side, a, z0, z1, plane, lit=h > 0.86, shut=h < 0.28)
    # The door, its upper half out of the water.
    proud(mb, "+y", -0.8, 0.8, 0.0, 2.1, d / 2 + 0.05, 0.05, "#5E3419")


def house_a(mb):
    # Two floors under water to the sills. World: -1 .. 8 (ridge), walls 12 x 10.
    house_common(mb, 12, 10, 5.6, 8.0, "#B5A784", ("#7A3E30", "#8F4230", "#5A4332", "#7A3E30"),
                 [(1.35, 2.75), (3.5, 4.9)], 11)


def house_b(mb):
    # Tall and narrow: World -1 .. 10, walls 8 x 9.
    house_common(mb, 8, 9, 7.6, 10.0, "#5F7A6B", ("#3A3836", "#45454A", "#5A4332", "#3A3836"),
                 [(1.35, 2.75), (3.5, 4.8), (5.5, 6.9)], 23)


def garage(mb):
    # A flooded workshop to hide in: 3 walls, a tin roof, open to +Y. World: -1 .. 4.6. Inside 8 wide, 11.4 deep, under 4 m.
    w, d, zb = 9.0, 12.0, -1.0
    wall, t = "#8C8578", 0.5
    F.b2(mb, -w / 2, -w / 2 + t, -d / 2, d / 2, zb, 4.2, wall, skip=("-z", "+z"))
    F.b2(mb, w / 2 - t, w / 2, -d / 2, d / 2, zb, 4.2, wall, skip=("-z", "+z"))
    F.b2(mb, -w / 2 + t, w / 2 - t, -d / 2, -d / 2 + t, zb, 4.2, wall, skip=("-z", "+z", "-x", "+x"))
    # Algae outside only.
    proud(mb, "+x", -d / 2, d / 2, zb, 0.4, w / 2, 0.04, ALGAE)
    proud(mb, "-x", -d / 2, d / 2, zb, 0.4, -w / 2, 0.04, ALGAE)
    proud(mb, "-y", -w / 2, w / 2, zb, 0.4, -d / 2, 0.04, ALGAE)
    # Corrugated roof: strips, one a little off the other, rusty.
    n = 7
    for i in range(n):
        xa, xb = -w / 2 - 0.2 + (w + 0.4) * i / n, -w / 2 - 0.2 + (w + 0.4) * (i + 1) / n
        z = 4.3 if i % 2 == 0 else 4.45
        F.b2(mb, xa, xb, -d / 2 - 0.2, d / 2 + 0.2, 4.2, z, RUST if i % 3 == 0 else "#62666C", skip=("-z",))
    mb.face([(-w / 2 - 0.2, -d / 2 - 0.2, 4.2), (w / 2 + 0.2, -d / 2 - 0.2, 4.2), (w / 2 + 0.2, d / 2 + 0.2, 4.2),
             (-w / 2 - 0.2, d / 2 + 0.2, 4.2)], "#292629", hint=(0, 0, -1))
    # Beam over the mouth, and the sign's frame on it; one bent shutter hanging up under the roof.
    F.b2(mb, -w / 2 + t, w / 2 - t, d / 2 - 0.3, d / 2, 3.65, 4.2, "#4A4E54", skip=("+z",))
    # The chimney-vent that gives the bbox its top.
    F.b2(mb, 2.0, 2.8, -2.0, -1.2, 4.45, 4.6, "#26262E", skip=("-z",))
    for side, a in (("+x", -3.0), ("+x", 2.5), ("-x", -3.0), ("-x", 2.5)):
        window(mb, side, a, 1.5, 2.9, w / 2 if side == "+x" else -w / 2, width=1.6, shut=(a > 0))


def roof_block(mb):
    # A flat-roofed block one drives on. Deck at local z = 4.6 from the waterline's z 0: World -1 .. 5 (parapet), deck 4.6.
    w, d, zb, deck = 8.0, 15.0, -1.0, 4.6
    wall = "#CFC8B6"
    F.b2(mb, -w / 2, w / 2, -d / 2, d / 2, zb, deck, wall, skip=("-z", "+z"))
    water_marks(mb, -w / 2, w / 2, -d / 2, d / 2, zb, 0.3, 0.95)
    tiled_top(mb, -w / 2 + 0.25, w / 2 - 0.25, -d / 2, d / 2, deck, 4, 6, TAR, salt=5)
    for sgn in (1, -1):
        xa, xb = sorted((sgn * (w / 2 - 0.25), sgn * w / 2))
        F.b2(mb, xa, xb, -d / 2, d / 2, deck, 5.0, "#8C8C8C", skip=("-z",))
    for side, plane, length in (("+x", w / 2, d), ("-x", -w / 2, d)):
        for i in range(5):
            a = -length / 2 + length * (i + 0.5) / 5
            h = hash01(i, 3 + int(plane))
            window(mb, side, a, 1.35, 3.6, plane, width=1.4, lit=h > 0.82, shut=h < 0.25)
    for side, plane in (("+y", d / 2), ("-y", -d / 2)):
        for a in (-2.2, 2.2):
            window(mb, side, a, 1.35, 3.6, plane, width=1.6)


def ramp(mb):
    # Planks on a trestle: deck from z 0 at -Y up to z 5 at +Y, the legs down to z -1.2. HauntDrownArena scales it.
    w, L, H, foot = 8.0, 15.0, 5.0, -1.2
    surf = lambda y: H * (y + L / 2) / L
    n = 12
    for i in range(n):
        ya, yb = -L / 2 + L * i / n, -L / 2 + L * (i + 1) / n
        col = "#D9B226" if i == n - 1 else ("#6A3A1C" if i % 2 else "#734C2E")
        mb.face([(-w / 2, ya, surf(ya)), (w / 2, ya, surf(ya)), (w / 2, yb, surf(yb)), (-w / 2, yb, surf(yb))], col, hint=(0, -0.3, 1))
        # The underside, a little below.
        mb.face([(-w / 2, ya, surf(ya) - 0.22), (w / 2, ya, surf(ya) - 0.22), (w / 2, yb, surf(yb) - 0.22), (-w / 2, yb, surf(yb) - 0.22)],
                "#38261A", hint=(0, 0.3, -1))
    # Stringers along the sides.
    for x in (-w / 2, w / 2):
        mb.face([(x, -L / 2, 0), (x, L / 2, H), (x, L / 2, H - 0.22), (x, -L / 2, -0.22)], "#4B3524", hint=(1 if x > 0 else -1, 0, 0))
    # The high end's face.
    mb.face([(-w / 2, L / 2, H), (w / 2, L / 2, H), (w / 2, L / 2, H - 0.22), (-w / 2, L / 2, H - 0.22)], "#4B3524", hint=(0, 1, 0))
    # Trestle bents.
    for k, y in enumerate((-4.6, -1.5, 1.6, 4.7, 7.2)):
        top = surf(y) - 0.2
        for x in (-3.4, 3.4):
            F.b2(mb, x - 0.16, x + 0.16, y - 0.16, y + 0.16, foot, top, "#45331F", skip=("-z", "+z"))
        F.b2(mb, -3.25, 3.25, y - 0.1, y + 0.1, top - 0.4, top - 0.12, "#5A4332")
        if top > 1.6:
            F.beam(mb, (-3.25, y, foot + 0.2), (3.25, y, top - 0.5), 0.12, "#38261A")


def tower(mb):
    # The church tower: 8 x 8 x 30. World: -2 .. 28, the town pool's quay at z 2.6, the water at z 2. Belfry floor at z 20,
    # its roof slab under z 24.5 (HauntDrownArena hangs the bell at z 24.4).
    hw, zt = 3.7, 19.6
    # Plinth up to the first string course: the widest part.
    F.b2(mb, -4, 4, -4, 4, 0, 5.0, "#585C54", skip=("-z", "+z"))
    F.b2(mb, -hw, hw, -hw, hw, 5.0, zt, TOWER[0], skip=("-z", "+z"))
    # Top of the plinth, around the shaft.
    for (xa, xb, ya, yb) in ((-4, 4, hw, 4), (-4, 4, -4, -hw), (hw, 4, -hw, hw), (-4, -hw, -hw, hw)):
        mb.face([(xa, ya, 5.0), (xb, ya, 5.0), (xb, yb, 5.0), (xa, yb, 5.0)], "#7C7F76", hint=(0, 0, 1))
    # Algae and silt up from the water.
    for side, plane in (("+x", 4), ("-x", -4), ("+y", 4), ("-y", -4)):
        proud(mb, side, -4, 4, 0, 3.3, plane, 0.03, ALGAE)
    # Courses in the stone, each band a hair proud, stacking no faces.
    for k, z in enumerate((7.5, 10.5, 13.5)):
        F.b2(mb, -hw - 0.04, hw + 0.04, -hw - 0.04, hw + 0.04, z, z + 0.3, "#A89F8C", skip=("-z", "+z"))
    # Lancet windows, dark, and the clock on all four sides.
    for side, plane in (("+x", hw), ("-x", -hw), ("+y", hw), ("-y", -hw)):
        sign = 1 if side[0] == "+" else -1
        for z0 in (8.0, 11.0):
            proud(mb, side, -0.55, 0.55, z0, z0 + 2.2, plane, 0.05, "#45454A")
            proud(mb, side, -0.35, 0.35, z0 + 0.15, z0 + 1.95, plane + sign * 0.05, 0.03, GLASS)
        # Clock disc (a ring of quads), glowing a dull yellow: the only clock left in town.
        cz, r = 16.3, 1.45
        n = 12
        ring = lambda t, rr, off: (
            (plane + sign * off, rr * math.cos(t), cz + rr * math.sin(t)) if side[1] == "x"
            else (rr * math.cos(t), plane + sign * off, cz + rr * math.sin(t)))
        normal = (sign, 0, 0) if side[1] == "x" else (0, sign, 0)
        for i in range(n):
            t0, t1 = TAU * i / n, TAU * (i + 1) / n
            mb.face([ring(t0, r, 0.04), ring(t1, r, 0.04), ring(t1, r * 1.15, 0.0), ring(t0, r * 1.15, 0.0)], "#45454A", away=(0, 0, cz))
        mb.face([ring(TAU * i / n, r, 0.04) for i in range(n)], "#FFF2BF", hint=normal)
        # Hands stopped at the hour the water came.
        if side[1] == "x":
            F.b2(mb, min(plane + sign * 0.04, plane + sign * 0.07), max(plane + sign * 0.04, plane + sign * 0.07), -0.06, 0.06, cz, cz + 1.1, "#121214",
                 skip=("-x",) if sign > 0 else ("+x",))
            F.b2(mb, min(plane + sign * 0.04, plane + sign * 0.1), max(plane + sign * 0.04, plane + sign * 0.1), -0.75, 0.0, cz - 0.05, cz + 0.05, "#121214",
                 skip=("-x",) if sign > 0 else ("+x",))
        else:
            F.b2(mb, -0.06, 0.06, min(plane + sign * 0.04, plane + sign * 0.07), max(plane + sign * 0.04, plane + sign * 0.07), cz, cz + 1.1, "#121214",
                 skip=("-y",) if sign > 0 else ("+y",))
            F.b2(mb, -0.75, 0.0, min(plane + sign * 0.04, plane + sign * 0.1), max(plane + sign * 0.04, plane + sign * 0.1), cz - 0.05, cz + 0.05, "#121214",
                 skip=("-y",) if sign > 0 else ("+y",))
    # The door in the south side, half drowned (the quay's top at z 2.6).
    proud(mb, "-y", -1.0, 1.0, 2.0, 4.8, -4, 0.06, "#38261A")
    # String course under the belfry: its floor.
    F.b2(mb, -4, 4, -4, 4, zt, 20.0, "#A89F8C", top="#585C54")
    # Four corner pillars with the arches' open sides between them, a warm light glowing up from the floor.
    for sx in (-1, 1):
        for sy in (-1, 1):
            xa, xb = sorted((sx * 3.8, sx * 2.4))
            ya, yb = sorted((sy * 3.8, sy * 2.4))
            F.b2(mb, xa, xb, ya, yb, 20.0, 24.3, TOWER[2], skip=("-z", "+z"))
    F.b2(mb, -1.4, 1.4, -1.4, 1.4, 20.0, 20.08, LIT, skip=("-z",))
    # The roof slab, the beam the bell hangs from under it.
    F.b2(mb, -4, 4, -4, 4, 24.3, 24.8, "#7C7F76", top="#3A444F")
    F.b2(mb, -2.45, 2.45, -0.2, 0.2, 24.0, 24.3, "#38261A", skip=("+z",))
    # The spire, a pyramid in rows of slate, then a bent cross.
    rows = 4
    zs, zr = 24.8, 28.9
    for r in range(rows):
        a0, a1 = 3.6 * (1 - r / rows) + 0.06, 3.6 * (1 - (r + 1) / rows) + 0.06
        z0, z1 = zs + (zr - zs) * r / rows, zs + (zr - zs) * (r + 1) / rows
        col = "#3A444F" if r % 2 == 0 else "#2A3A47"
        for s in range(4):
            c0, s0 = math.cos(TAU * s / 4 + TAU / 8) * math.sqrt(2), math.sin(TAU * s / 4 + TAU / 8) * math.sqrt(2)
            c1, s1 = math.cos(TAU * (s + 1) / 4 + TAU / 8) * math.sqrt(2), math.sin(TAU * (s + 1) / 4 + TAU / 8) * math.sqrt(2)
            mb.face([(a0 * c0, a0 * s0, z0), (a0 * c1, a0 * s1, z0), (a1 * c1, a1 * s1, z1), (a1 * c0, a1 * s0, z1)], col, away=(0, 0, (z0 + z1) / 2))
    F.b2(mb, -0.07, 0.07, -0.07, 0.07, 28.9, 30.0, "#4A4E54", skip=("-z",))
    F.b2(mb, -0.4, 0.4, -0.05, 0.05, 29.3, 29.42, "#4A4E54")


def bell(mb):
    # Hangs from its top (z 2.0); HauntDrownArena swings it about there.
    prof = [(0.01, 0.0), (0.9, 0.0), (0.76, 0.28), (0.55, 1.0), (0.45, 1.55), (0.24, 1.9), (0.01, 2.0)]
    F.revolve(mb, prof, 10, ["#4C2B1A", "#B58A20", "#B58A20", "#8A6A2E", "#B58A20", "#8A6A2E"])


def causeway(mb):
    # A banked street: 10 m of cobbles between stone banks going under the water. Top at z 0 (World +0.6), down to z -1;
    # the banks 2.667 m wide each side, the same slope as HauntDrownArena's colliders. No end caps: pieces butt.
    L, top, run = 20.0, 5.0, 2.6667
    tiled_top(mb, -top, top, -L / 2, L / 2, 0.0, 5, 8, COBBLE, salt=1)
    n = 8
    for sgn in (1, -1):
        for j in range(n):
            ya, yb = -L / 2 + L * j / n, -L / 2 + L * (j + 1) / n
            x0, x1, x2 = sgn * top, sgn * (top + run * 0.45), sgn * (top + run)
            z1 = -0.45
            mb.face([(x0, ya, 0), (x0, yb, 0), (x1, yb, z1), (x1, ya, z1)], pick(ROCK, j, 7 + sgn), hint=(sgn * 0.37, 0, 1))
            mb.face([(x1, ya, z1), (x1, yb, z1), (x2, yb, -1.0), (x2, ya, -1.0)], ALGAE if j % 3 else ALGAE2, hint=(sgn * 0.37, 0, 1))


def street_end(mb):
    # The slope at a street's dead end: from z 0 at +Y (the street's top) down to z -1 at -Y.
    top, run, w = 5.0, 2.6667, 15.3333
    n = 5
    for i in range(n):
        xa, xb = -w / 2 + w * i / n, -w / 2 + w * (i + 1) / n
        mb.face([(xa, run / 2, 0), (xb, run / 2, 0), (xb, run * 0.05, -0.45), (xa, run * 0.05, -0.45)], pick(ROCK, i, 2), hint=(0, 0.37, 1))
        mb.face([(xa, run * 0.05, -0.45), (xb, run * 0.05, -0.45), (xb, -run / 2, -1), (xa, -run / 2, -1)], ALGAE if i % 2 else ALGAE2, hint=(0, 0.37, 1))


def bridge(mb):
    # A narrow pier over the deep water: 8 wide (usable 7 between the rails), 20 long, top at z 0 (World +0.6) to z -6.9.
    # No end caps: pieces butt. Coping at the top, the wider part; the walls 0.3 in.
    L, w, zb = 20.0, 4.0, -6.9
    tiled_top(mb, -w, w, -L / 2, L / 2, 0.0, 3, 8, ("#3B3B40", "#55555E", "#3A2E22", "#4A3A2C"), salt=9)
    for sgn in (1, -1):
        xa, xb = sorted((sgn * w, sgn * 3.7))
        # The coping, its top the deck's edge (deck runs to the coping's outside).
        mb.face([(sgn * w, -L / 2, 0), (sgn * w, L / 2, 0), (sgn * w, L / 2, -0.45), (sgn * w, -L / 2, -0.45)], "#8A8A85", hint=(sgn, 0, 0))
        mb.face([(xa, -L / 2, -0.45), (xb, -L / 2, -0.45), (xb, L / 2, -0.45), (xa, L / 2, -0.45)], "#585C54", hint=(0, 0, -1))
        # The wall, blackened by the lake.
        for j in range(4):
            ya, yb = -L / 2 + L * j / 4, -L / 2 + L * (j + 1) / 4
            x = sgn * 3.7
            mb.face([(x, ya, -0.45), (x, yb, -0.45), (x, yb, -0.75), (x, ya, -0.75)], STAIN, hint=(sgn, 0, 0))
            mb.face([(x, ya, -0.75), (x, yb, -0.75), (x, yb, zb), (x, ya, zb)], ALGAE if j % 2 else "#45423D", hint=(sgn, 0, 0))
        # A buttress at the middle.
        xc0, xc1 = sorted((sgn * 3.7, sgn * 3.95))
        F.b2(mb, xc0, xc1, -0.6, 0.6, zb, -0.5, "#585C54", skip=("-z", "-x" if sgn > 0 else "+x"))


def quay(mb):
    # The drowned churchyard's raised stone: 26 x 30, top at z 0 (World +0.6) to z -6.9. Faces all closed.
    hx, hy, zb = 13.0, 15.0, -6.9
    tiled_top(mb, -hx, hx, -hy, hy, 0.0, 10, 12, FLAG, salt=2)
    for (side, plane, length) in (("x", hx, hy), ("x", -hx, hy), ("y", hy, hx), ("y", -hy, hx)):
        n = 6
        for j in range(n):
            a0, a1 = -length + 2 * length * j / n, -length + 2 * length * (j + 1) / n
            for z0, z1, col in ((-0.45, 0.0, "#8A8A85"), (-0.75, -0.45, STAIN), (zb, -0.75, ALGAE if j % 2 else "#45423D")):
                if side == "x":
                    mb.face([(plane, a0, z0), (plane, a1, z0), (plane, a1, z1), (plane, a0, z1)], col, hint=(1 if plane > 0 else -1, 0, 0))
                else:
                    mb.face([(a0, plane, z0), (a1, plane, z0), (a1, plane, z1), (a0, plane, z1)], col, hint=(0, 1 if plane > 0 else -1, 0))


def dam(mb):
    # A module of the dam: thick 12 in X, 40 along Y, 18 tall (World -1 .. 17). The +X side faces the town (south, once the
    # arena turns the piece a quarter): a slope from x 6 at the foot to x 2 at the road on top (z 17), a sluice gate in
    # the middle at z 8..12, parapets to z 18. No end caps: pieces butt.
    L = 40.0
    road, zr = 2.0, 17.0
    x_at = lambda z: 6.0 - (6.0 - road) * z / zr
    nz, ny = 6, 8
    for i in range(nz):
        z0, z1 = zr * i / nz, zr * (i + 1) / nz
        for j in range(ny):
            ya, yb = -L / 2 + L * j / ny, -L / 2 + L * (j + 1) / ny
            if abs((ya + yb) / 2) < 5 and 7.5 < (z0 + z1) / 2 < 12.5:
                pass
            col = CONC5 if i == 0 else (CONC4 if (i + j * 3) % 5 == 0 else (CONC3 if (i * 2 + j) % 3 else CONC2))
            mb.face([(x_at(z0), ya, z0), (x_at(z0), yb, z0), (x_at(z1), yb, z1), (x_at(z1), ya, z1)], col, hint=(0.9, 0, 0.23))
    # Buttress ribs, proud of the slope.
    for y in (-15.0, -5.0, 5.0, 15.0):
        for sy, (ya, yb) in enumerate(((y - 0.7, y + 0.7),)):
            foot, head = 13.0, 0.0
            mb.face([(x_at(head) + 0.5, ya, head), (x_at(head) + 0.5, yb, head), (x_at(foot) + 0.5, yb, foot), (x_at(foot) + 0.5, ya, foot)], "#B0AFA8", hint=(1, 0, 0.23))
            for yy, sg in ((ya, -1), (yb, 1)):
                mb.face([(x_at(head), yy, head), (x_at(head) + 0.5, yy, head), (x_at(foot) + 0.5, yy, foot), (x_at(foot), yy, foot)], "#8E8D86", hint=(0, sg, 0))
            mb.face([(x_at(foot), ya, foot), (x_at(foot) + 0.5, ya, foot), (x_at(foot) + 0.5, yb, foot), (x_at(foot), yb, foot)], "#8E8D86", hint=(0, 0, 1))
    # Sluice gate in the middle: a steel frame, proud, on the slope.
    gz0, gz1 = 8.0, 12.0
    p = 0.35
    mb.face([(x_at(gz0) + p, -3, gz0), (x_at(gz0) + p, 3, gz0), (x_at(gz1) + p, 3, gz1), (x_at(gz1) + p, -3, gz1)], "#30475C", hint=(1, 0, 0.23))
    for yy, sg in ((-3, -1), (3, 1)):
        mb.face([(x_at(gz0), yy, gz0), (x_at(gz0) + p, yy, gz0), (x_at(gz1) + p, yy, gz1), (x_at(gz1), yy, gz1)], "#4A5866", hint=(0, sg, 0))
    for zz, sg in ((gz0, -1), (gz1, 1)):
        mb.face([(x_at(zz), -3, zz), (x_at(zz) + p, -3, zz), (x_at(zz) + p, 3, zz), (x_at(zz), 3, zz)], "#4A5866", hint=(0, 0, sg))
    # Rust bars on the gate.
    for k in range(4):
        z = gz0 + 0.6 + k * 0.95
        F.beam(mb, (x_at(z) + p + 0.04, -2.9, z), (x_at(z) + p + 0.04, 2.9, z), 0.1, RUST2)
    # The road, and the far (lake) side, plain.
    tiled_top(mb, -6.0, road, -L / 2, L / 2, zr, 3, 6, ("#3D3D45", "#33333B"), salt=4)
    mb.face([(-6, -L / 2, 0), (-6, L / 2, 0), (-6, L / 2, zr), (-6, -L / 2, zr)], CONC5, hint=(-1, 0, 0))
    # Parapets to z 18, posts of lamps standing on the town side.
    for x0, x1 in ((-6.0, -5.5), (road - 0.5, road)):
        F.b2(mb, x0, x1, -L / 2, L / 2, zr, 18.0, CONC2, skip=("-z", "-y", "+y"))
    for y in (-10.0, 10.0):
        proud(mb, "+x", y - 0.7, y + 0.7, 17.2, 17.9, road, 0.08, LIT)
    # A control cabin at the middle of the road (on one of every module: it reads as a row of them from far).
    F.b2(mb, -4.5, -0.8, -2.2, 2.2, zr, 17.9, "#9A9A94", skip=("-z",), top="#3A3A40")


def rail_common(mb, h):
    # A safety fence, 0.5 x 10 x h, on a curb. Stands in the shallows and on the piers. No end caps: pieces butt.
    L = 10.0
    F.b2(mb, -0.18, 0.18, -L / 2, L / 2, 0.0, 0.5, "#6B6B70", skip=("-z", "-y", "+y"))
    proud(mb, "+x", -L / 2, L / 2, 0.0, 0.28, 0.18, 0.02, ALGAE)
    proud(mb, "-x", -L / 2, L / 2, 0.0, 0.28, -0.18, 0.02, ALGAE)
    for y in (-L / 2 + 0.28, 0.0):
        F.b2(mb, -0.25, 0.25, y - 0.14, y + 0.14, 0.0, h, CONC4, skip=("-z",), top="#9A9A94")
    n = 3 if h < 3 else 5
    for k in range(n):
        z = 0.75 + (h - 1.0) * k / (n - 1)
        F.b2(mb, -0.05, 0.05, -L / 2, L / 2, z, z + 0.1, RUST if k % 2 else RUST2, skip=("-y", "+y"))
    # Uprights between the bars: a fence, not a wall.
    m = 10
    for i in range(m):
        y = -L / 2 + L * (i + 0.5) / m
        F.b2(mb, -0.025, 0.025, y - 0.025, y + 0.025, 0.5, h - 0.15, "#4C2B1A", skip=("-z", "+z"))
    # A warning sign.
    proud(mb, "+x", 1.6, 2.6, 1.15, 1.85, 0.05, 0.02, "#E0B030")
    proud(mb, "-x", -2.6, -1.6, 1.15, 1.85, -0.05, 0.02, "#E0B030")


def rail(mb):
    rail_common(mb, 2.4)


def rail_tall(mb):
    rail_common(mb, 3.5)


def town_wall(mb):
    # The town's edge: an old flood wall, 1.2 x 20 x 6 (World -1 .. 5). No end caps: pieces butt.
    L = 20.0
    F.b2(mb, -0.5, 0.5, -L / 2, L / 2, 0.0, 5.6, "#7C7F76", skip=("-z", "+z", "-y", "+y"))
    F.b2(mb, -0.6, 0.6, -L / 2, L / 2, 5.6, 6.0, "#A89F8C", skip=("-z", "-y", "+y"))
    for side, plane in (("+x", 0.5), ("-x", -0.5)):
        proud(mb, side, -L / 2, L / 2, 0.0, 1.35, plane, 0.04, ALGAE)
        for k in range(5):
            a = -L / 2 + 2 + k * 4
            proud(mb, side, a - 1.0, a + 1.0, 1.35 + (k % 2) * 0.9, 2.2 + (k % 3) * 0.8, plane, 0.025, STAIN)
        # Buttresses.
        sign = 1 if side[0] == "+" else -1
        for a in (-5.0, 5.0):
            xa, xb = sorted((plane, plane + sign * 0.09))
            F.b2(mb, xa, xb, a - 0.4, a + 0.4, 0.0, 5.6, "#585C54", skip=("-z", "+z", "-x" if sign > 0 else "+x"))


def lamp(mb):
    # A street lamp in the flood: 1.4 x 1.4 x 5.6 (World -0.6 .. 5), the lantern out on its arm at z 4.8 .. 5.4, +Y.
    F.cyl(mb, 0, -0.4, 0, 5.3, 0.12, 0.09, 6, "#2A2A2E", bottom=False)
    F.cyl(mb, 0, -0.4, 0, 1.25, 0.2, 0.17, 6, "#3A3C41", bottom=False)
    F.beam(mb, (0, -0.4, 5.2), (0, 0.45, 5.4), 0.08, "#2A2A2E")
    F.b2(mb, -0.28, 0.28, 0.42, 0.98, 4.86, 5.42, LIT)
    F.b2(mb, -0.36, 0.36, 0.34, 1.06, 5.42, 5.6, "#2A2A2E")
    # The foot of the arm's bbox, so the piece fills its box.
    F.b2(mb, -0.7, 0.7, -0.7, -0.5, 0.0, 0.04, "#3A3C41", skip=("-z",))


def boat(mb):
    # An empty rowing boat: 2.4 x 6 x 1.4. Rides on the water with its keel in it.
    st = [(-3.0, 0.1, 0.55), (-2.1, 0.75, 0.15), (-0.6, 1.15, 0.0), (0.9, 1.2, 0.0), (2.2, 1.0, 0.1), (3.0, 0.75, 0.3)]
    cols = ("#6A3A1C", "#734C2E", "#2F5E9E", "#2A5FA8", "#734C2E")
    gun = 1.4
    for k in range(len(st) - 1):
        y0, w0, z0 = st[k]
        y1, w1, z1 = st[k + 1]
        for sgn in (1, -1):
            mb.face([(sgn * w0, y0, gun), (sgn * w1, y1, gun), (sgn * w1 * 0.6, y1, z1 + 0.2), (sgn * w0 * 0.6, y0, z0 + 0.2)], cols[k], hint=(sgn, 0, 0))
            mb.face([(sgn * w0 * 0.6, y0, z0 + 0.2), (sgn * w1 * 0.6, y1, z1 + 0.2), (0, y1, z1), (0, y0, z0)], "#45331F", hint=(sgn * 0.5, 0, -1))
            # Inside.
            mb.face([(sgn * w0 * 0.9, y0, gun - 0.05), (sgn * w1 * 0.9, y1, gun - 0.05), (sgn * w1 * 0.55, y1, z1 + 0.4), (sgn * w0 * 0.55, y0, z0 + 0.4)], "#4B3524", hint=(-sgn, 0, 0.4))
            mb.face([(sgn * w0 * 0.55, y0, z0 + 0.4), (sgn * w1 * 0.55, y1, z1 + 0.4), (0, y1, z1 + 0.35), (0, y0, z0 + 0.35)], "#38261A", hint=(0, 0, 1))
    # The transom, and a seat across.
    y, w, z = st[-1]
    mb.face([(-w, y, gun), (w, y, gun), (w * 0.6, y, z + 0.2), (-w * 0.6, y, z + 0.2)], "#5A4332", hint=(0, 1, 0))
    F.b2(mb, -1.0, 1.0, -0.35, 0.05, 0.95, 1.05, "#B07A45")
    F.b2(mb, -0.95, 0.95, 1.2, 1.55, 0.95, 1.05, "#B07A45")


def snag(mb):
    # A drowned dead tree: 4 x 4 x 6 (World -0.5 .. 5.5). Collider only for the trunk.
    bark = ("#211F14", "#2E5C29")
    F.cyl(mb, 0, 0, 0, 3.2, 0.45, 0.26, 7, bark[0], bottom=False)
    F.cyl(mb, 0, 0, 0, 0.95, 0.5, 0.47, 7, ALGAE, bottom=False)
    limbs = [((0, 0, 3.1), (1.2, 0.3, 4.7)), ((0, 0, 2.9), (-1.5, 0.5, 4.3)), ((0.5, 0.1, 3.8), (2.0, -0.2, 4.9)),
             ((-0.8, 0.25, 3.6), (-2.0, -0.6, 5.4)), ((0, 0, 3.2), (-0.2, -1.5, 5.0)), ((0.1, -0.7, 4.0), (0.6, -2.0, 4.4)),
             ((0, 0, 3.2), (0.2, 1.6, 4.9)), ((0.1, 1.0, 4.1), (-0.5, 2.0, 6.0))]
    for a, b in limbs:
        F.beam(mb, a, b, 0.16, bark[0])


def sign(mb):
    # A road sign that outlived the road: 1.6 x 0.3 x 3.2 (World -0.3 .. 2.9).
    F.b2(mb, -0.07, 0.07, -0.07, 0.07, 0.0, 2.2, "#4A4E54", skip=("-z",))
    F.b2(mb, -0.8, 0.8, -0.1, 0.1, 2.2, 3.2, "#E8C547", top="#3A3C41")
    proud(mb, "+y", -0.55, 0.55, 2.4, 2.98, 0.1, 0.02, "#26262E")
    proud(mb, "-y", -0.7, 0.7, 2.25, 3.15, -0.1, 0.02, "#7C828A")
    F.b2(mb, -0.08, 0.08, -0.15, 0.15, 0.0, 0.25, ALGAE, skip=("-z",))


PARTS = [
    ("HauntDrownHouse", house_a, (12.7, 10.7, 9.0)),
    ("HauntDrownHouseTall", house_b, (8.7, 9.7, 11.0)),
    ("HauntDrownGarage", garage, (9.4, 12.4, 5.6)),
    ("HauntDrownRoof", roof_block, (8.16, 15.16, 6.0)),
    ("HauntDrownRamp", ramp, (8.0, 15.0, 6.2)),
    ("HauntDrownTower", tower, (8.06, 8.09, 30.0)),
    ("HauntDrownBell", bell, (1.8, 1.71, 2.0)),
    ("HauntDrownCauseway", causeway, (15.33, 20.0, 1.0)),
    ("HauntDrownStreetEnd", street_end, (15.33, 2.67, 1.0)),
    ("HauntDrownBridge", bridge, (8.0, 20.0, 6.9)),
    ("HauntDrownQuay", quay, (26.0, 30.0, 6.9)),
    ("HauntDrownDam", dam, (12.5, 40.0, 18.0)),
    ("HauntDrownRail", rail, (0.5, 10.0, 2.4)),
    ("HauntDrownRailTall", rail_tall, (0.5, 10.0, 3.5)),
    ("HauntDrownWall", town_wall, (1.2, 20.0, 6.0)),
    ("HauntDrownLamp", lamp, (1.4, 1.76, 5.6)),
    ("HauntDrownBoat", boat, (2.4, 6.0, 1.4)),
    ("HauntDrownSnag", snag, (4.16, 4.15, 6.04)),
    ("HauntDrownSign", sign, (1.6, 0.3, 3.2)),
]
TRI_MAX = {"HauntDrownDam": 2500, "HauntDrownTower": 2500, "HauntDrownHouse": 2500, "HauntDrownHouseTall": 2500,
           "HauntDrownRoof": 2500, "HauntDrownCauseway": 2500, "HauntDrownQuay": 2500}
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "HauntDrown.blend")
OUT_REPORT = os.path.join(HERE, "HauntDrown_report.json")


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
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 2) for v in raw], "tris": tris,
                    "tris_ok": tris <= TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
