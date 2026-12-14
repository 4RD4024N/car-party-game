# -*- coding: utf-8 -*-
# garage_room.py: the building of the menu garage: shell, roof structure, services, lights, both doors, the outside.
# Unity space throughout (see MenuGarage.py). Set_Shell and Set_BuildingExterior are what cars collide with in the lobby and
# stay plain; everything fine sits in Set_Structure / Set_ExteriorDetail, which the game does not make solid.
from MenuGarage import *            # noqa: F401,F403  (the builder)
from garage_tex import WALL_TW, WALL_TH, SHEET_TW, SHEET_TH

X0, X1, Z0, Z1 = -ROOM_X, ROOM_X, ROOM_Z0, ROOM_Z1
STEEL, GALV, CHAR = "M_Steel_Structure", "M_Galvanised", "M_PaintedMetal_Charcoal"


def beam(mb, p0, p1, w, h, mat, up=(0, 1, 0), skip=("+z", "-z"), r=0.0):
    """A rectangular member from p0 to p1: w across, h along up (made square to the run)."""
    p0, p1 = Vector(p0), Vector(p1)
    az = (p1 - p0).normalized()
    ax = Vector(up).cross(az).normalized()
    ay = az.cross(ax)
    robox(mb, (p0 + p1) / 2, ax, ay, az, w / 2, h / 2, (p1 - p0).length / 2, mat, r, skip)


def conduit(mb, pts, r=0.011, mat=GALV, every=1.5, sides=6, rad=0.05):
    """A run of conduit with rounded bends and a coupling every so often."""
    tube(mb, fillet(pts, rad, 2), r, sides, mat)
    pts = [Vector(p) for p in pts]
    for a, b in zip(pts[:-1], pts[1:]):
        n = int((b - a).length / every)
        d = (b - a).normalized()
        for k in range(1, n + 1):
            c = a + (b - a) * (k / (n + 1.0))
            cyl(mb, c - d * 0.014, c + d * 0.014, r + 0.0045, sides, mat)


def jbox(mb, c, n, size=0.09, depth=0.05, mat=GALV):
    """A junction box on a surface: c on the surface, n out of it."""
    n = Vector(n).normalized()
    _, u, w = frame(n)
    robox(mb, Vector(c) + n * depth / 2, u, w, n, size / 2, size / 2, depth / 2, mat, 0.006, skip=("-z",))
    robox(mb, Vector(c) + n * (depth + 0.003), u, w, n, size / 2 - 0.008, size / 2 - 0.008, 0.003, mat, 0.002, skip=("-z",))


# ---------------------------------------------------------------- shell (solid to cars)
def inner_wall(mb, normal, a0, a1, holes, along, top):
    """A room wall as a grid of rectangles round its holes up to ROOM_H, then one piece up to the roof line `top`
    ((along, y) points from a0 to a1). The block texture runs 5.6 x 5.4 m: paint bands, dirt and all sit in it."""
    xs = sorted({a0, a1} | {v for hl in holes for v in hl[:2]})
    ys = sorted({0.0, ROOM_H} | {v for hl in holes for v in hl[2:]})

    def uv(a, y):
        return (a / WALL_TW, y / WALL_TH)
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            p0, p1, y0, y1 = xs[i], xs[i + 1], ys[j], ys[j + 1]
            if any(hl[0] <= (p0 + p1) / 2 <= hl[1] and hl[2] <= (y0 + y1) / 2 <= hl[3] for hl in holes):
                continue
            mb.face([along(p0, y0), along(p1, y0), along(p1, y1), along(p0, y1)], "M_Wall_Blockwork", out=normal,
                    uv=[uv(p0, y0), uv(p1, y0), uv(p1, y1), uv(p0, y1)])
    poly = [(a0, ROOM_H), (a1, ROOM_H)] + list(reversed(top))
    mb.face([along(a, y) for a, y in poly], "M_Wall_Blockwork", out=normal, uv=[uv(a, y) for a, y in poly])


def shell():
    mb = MB("Set_Shell")
    f = [(X0, 0, Z0), (X1, 0, Z0), (X1, 0, Z1), (X0, 0, Z1)]
    mb.face(f, "M_Concrete_Floor", out=(0, 1, 0), uv=[((p[0] - X0) / (X1 - X0), (p[2] - Z0) / (Z1 - Z0)) for p in f])
    gable = [(Z0, roof_under(Z0)), (RIDGE_Z, roof_under(RIDGE_Z)), (Z1, roof_under(Z1))]
    inner_wall(mb, (0, 0, -1), X0, X1, [ROLL, EXIT], lambda a, y: (a, y, Z1), [(X0, roof_under(Z1)), (X1, roof_under(Z1))])
    inner_wall(mb, (0, 0, 1), X0, X1, [], lambda a, y: (a, y, Z0), [(X0, roof_under(Z0)), (X1, roof_under(Z0))])
    inner_wall(mb, (1, 0, 0), Z0, Z1, [], lambda a, y: (X0, y, a), gable)
    inner_wall(mb, (-1, 0, 0), Z0, Z1, [], lambda a, y: (X1, y, a), gable)
    # reveals of the two openings
    D = WALL_T
    for x, n in ((ROLL[0], (1, 0, 0)), (ROLL[1], (-1, 0, 0))):
        mb.face([(x, 0, Z1), (x, ROLL[3], Z1), (x, ROLL[3], Z1 + D), (x, 0, Z1 + D)], "M_Concrete_Raw", out=n)
    mb.face([(ROLL[0], ROLL[3], Z1), (ROLL[1], ROLL[3], Z1), (ROLL[1], ROLL[3], Z1 + D), (ROLL[0], ROLL[3], Z1 + D)], "M_Concrete_Raw", out=(0, -1, 0))
    mb.face([(ROLL[0], 0, Z1), (ROLL[1], 0, Z1), (ROLL[1], 0, Z1 + D), (ROLL[0], 0, Z1 + D)], "M_Steel_TreadPlate", out=(0, 1, 0))
    # the exit's frame runs through the whole wall; the leaf (Door_Exit) swings out into the light box behind it
    for x, n in ((EXIT[0], (1, 0, 0)), (EXIT[1], (-1, 0, 0))):
        mb.face([(x, 0, Z1), (x, EXIT[3], Z1), (x, EXIT[3], Z1 + D), (x, 0, Z1 + D)], "M_PaintedMetal_Grey", out=n)
    mb.face([(EXIT[0], EXIT[3], Z1), (EXIT[1], EXIT[3], Z1), (EXIT[1], EXIT[3], Z1 + D), (EXIT[0], EXIT[3], Z1 + D)], "M_PaintedMetal_Grey", out=(0, -1, 0))
    mb.face([(EXIT[0], 0, Z1), (EXIT[1], 0, Z1), (EXIT[1], 0, Z1 + D), (EXIT[0], 0, Z1 + D)], "M_Steel", out=(0, 1, 0))
    build(mb, weighted=False)


# ---------------------------------------------------------------- roof structure and services (looks only)
PANEL = [Z0 + 1.1 * i for i in range(11)]       # the trusses' panel points, wall to wall


def chord_top(z):
    """Top of the trusses' top chords: the purlins (0.12 deep) sit between them and the sheet."""
    return roof_under(z) - 0.122


def truss(mb, x):
    cb = CHORD_Y + 0.05
    beam(mb, (x, cb, Z0), (x, cb, Z1), 0.1, 0.1, STEEL)
    for za, zb in ((Z0, RIDGE_Z), (RIDGE_Z, Z1)):
        beam(mb, (x, chord_top(za) - 0.05, za), (x, chord_top(zb) - 0.05, zb), 0.1, 0.1, STEEL)
    for i, z in enumerate(PANEL):
        zz = min(max(z, Z0 + 0.03), Z1 - 0.03)
        yb, yt = CHORD_Y + 0.1, chord_top(z) - 0.1
        if yt - yb > 0.02:
            beam(mb, (x, yb, zz), (x, yt, zz), 0.06, 0.06, STEEL, up=(1, 0, 0))
        if 0 < i < 10:
            # gusset plates either side of the bottom chord
            for s in (-1, 1):
                box(mb, x + s * 0.05 if s > 0 else x - 0.058, x + 0.058 if s > 0 else x - 0.05, CHORD_Y + 0.015, CHORD_Y + 0.2,
                    z - 0.11, z + 0.11, STEEL, skip=("-x" if s > 0 else "+x",))
    for i in range(10):
        # diagonals fall towards the middle of the span
        a, b = (i, i + 1) if i < 5 else (i + 1, i)
        beam(mb, (x, chord_top(PANEL[a]) - 0.1, PANEL[a]), (x, CHORD_Y + 0.1, PANEL[b]), 0.05, 0.05, STEEL, up=(1, 0, 0))
    # ridge plates, and a shoe on each wall
    for s in (-1, 1):
        box(mb, x + (0.05 if s > 0 else -0.058), x + (0.058 if s > 0 else -0.05), chord_top(RIDGE_Z) - 0.34, chord_top(RIDGE_Z) - 0.01,
            RIDGE_Z - 0.2, RIDGE_Z + 0.2, STEEL, skip=("-x" if s > 0 else "+x",))
    rbox(mb, x - 0.11, x + 0.11, CHORD_Y - 0.1, CHORD_Y, Z0, Z0 + 0.16, STEEL, 0.01, skip=("-z", "+y"))
    rbox(mb, x - 0.11, x + 0.11, CHORD_Y - 0.1, CHORD_Y, Z1 - 0.16, Z1, STEEL, 0.01, skip=("+z", "+y"))


def structure():
    mb = MB("Set_Structure")
    for x in TRUSS_X:
        truss(mb, x)
    # purlins on the top chords, tilted with the roof; the sheet lies on them (top face left out, 4 mm into the sheet)
    for i, z in enumerate(PANEL):
        for zz in ((RIDGE_Z - 0.14, RIDGE_Z + 0.14) if i == 5 else (min(max(z, Z0 + 0.07), Z1 - 0.07),)):
            sgn = 1 if zz > RIDGE_Z else -1
            up = Vector((0, 1, sgn * ROOF_SLOPE)).normalized()
            c = Vector((0, roof_under(zz), zz)) - up * 0.056
            az = Vector((1, 0, 0))
            ax = up.cross(az).normalized()
            obox(mb, c, ax, up, az, 0.03, 0.06, ROOM_X, STEEL, skip=("+y", "+z", "-z"))
    # a tie along the room at mid span, and rod bracing in the end bays under the purlins
    beam(mb, (X0, CHORD_Y + 0.05, RIDGE_Z + 0.09), (X1, CHORD_Y + 0.05, RIDGE_Z + 0.09), 0.06, 0.06, STEEL)
    for xa, xb in ((X0, TRUSS_X[0]), (TRUSS_X[-1], X1)):
        for za, zb in ((PANEL[1], PANEL[4]), (PANEL[6], PANEL[9])):
            for p, q in (((xa, za), (xb, zb)), ((xa, zb), (xb, za))):
                cyl(mb, (p[0], chord_top(p[1]) - 0.02, p[1]), (q[0], chord_top(q[1]) - 0.02, q[1]), 0.008, 5, STEEL, caps=False)

    # ---- electrics: a board by the exit, conduit to the lights, the door, the sockets
    zw = Z1 - 0.014                      # conduit on the front wall
    bx0, bx1, by0, by1 = 3.85, 4.35, 1.35, 2.05
    rbox(mb, bx0, bx1, by0, by1, Z1 - 0.15, Z1, "M_PaintedMetal_Grey", 0.01, skip=("+z",))
    rbox(mb, bx0 + 0.03, bx1 - 0.03, by0 + 0.03, by1 - 0.03, Z1 - 0.158, Z1 - 0.15, "M_PaintedMetal_Grey", 0.004, skip=("+z",))
    rcyl(mb, (bx1 - 0.09, 1.72, Z1 - 0.158), (bx1 - 0.09, 1.72, Z1 - 0.168), 0.045, 14, "M_PaintedMetal_Yellow", 0.003, caps=(False, True))
    robox(mb, (bx1 - 0.09, 1.72, Z1 - 0.18), (1, 0.6, 0), (-0.6, 1, 0), (0, 0, 1), 0.012, 0.04, 0.012, "M_Plastic_Red", 0.004, skip=("+z",))
    for y in (by0 + 0.12, by1 - 0.12):
        rcyl(mb, (bx0 + 0.02, y - 0.03, Z1 - 0.158), (bx0 + 0.02, y + 0.03, Z1 - 0.158), 0.008, 6, "M_Steel_Dark", 0.0)
    rcyl(mb, (bx0 + 0.09, 1.72, Z1 - 0.158), (bx0 + 0.09, 1.72, Z1 - 0.166), 0.012, 8, "M_Chrome", 0.002, caps=(False, True))
    yr = 4.2                              # the run along the walls
    # lights: up from the board, along the front wall, out along each truss to a box over every fitting
    conduit(mb, [(4.0, by1, zw), (4.0, yr, zw)], every=9)
    conduit(mb, [(TRUSS_X[-1] + 0.13, yr, zw), (TRUSS_X[0] + 0.13, yr, zw)])
    for tx in TRUSS_X:
        xc = tx + 0.064
        conduit(mb, [(tx + 0.13, yr, zw), (tx + 0.13, CHORD_Y + 0.05, zw), (xc, CHORD_Y + 0.05, zw - 0.14), (xc, CHORD_Y + 0.05, -1.6)], rad=0.04)
        jbox(mb, (tx + 0.13, yr, Z1), (0, 0, -1), 0.08, 0.04)
        for z in (-1.6, 2.3):
            jbox(mb, (tx + 0.05, CHORD_Y + 0.05, z), (1, 0, 0), 0.09, 0.045)
    # the door: across to its push buttons and up into the operator
    conduit(mb, [(bx0, 1.9, zw), (2.07, 1.9, zw)], every=9)
    conduit(mb, [(2.07, 1.5, zw), (2.07, 3.06, zw)], every=9)
    jbox(mb, (2.07, 1.9, Z1), (0, 0, -1), 0.08, 0.04)
    # the switch by the exit, the socket under the screen on the right wall
    xr = X1 - 0.014
    conduit(mb, [(4.2, by1, zw), (4.2, yr - 0.08, zw), (6.0, yr - 0.08, zw), (6.0, 1.42, zw)])
    rbox(mb, 5.95, 6.05, 1.28, 1.42, Z1 - 0.05, Z1, "M_Plastic_White", 0.006, skip=("+z",))
    rbox(mb, 5.985, 6.015, 1.325, 1.375, Z1 - 0.058, Z1 - 0.05, "M_Plastic_White", 0.003, skip=("+z",))
    conduit(mb, [(6.0, yr - 0.08, zw), (xr - 0.02, yr - 0.08, zw), (xr, yr - 0.08, Z1 - 0.06), (xr, yr - 0.08, 2.09), (xr, 1.14, 2.09)])
    rbox(mb, X1 - 0.035, X1, 1.0, 1.14, 2.02, 2.16, "M_Plastic_White", 0.006, skip=("+x",))
    jbox(mb, (6.0, yr - 0.08, Z1), (0, 0, -1), 0.08, 0.04)
    # the bench's socket on the left wall
    xl = X0 + 0.014
    conduit(mb, [(TRUSS_X[0] + 0.13, yr, zw), (xl + 0.02, yr, zw), (xl, yr, Z1 - 0.06), (xl, yr, 1.54), (xl, 1.1, 1.54)])
    build(mb, weighted=True)


def strip_lights():
    """Six twin-tube shop lights on rods under the trusses' bottom chords."""
    mb = MB("Set_Lights")
    lamps = []
    W = "M_PaintedMetal_White"
    for z in (-1.6, 2.3):
        for x in TRUSS_X:
            y = 3.55
            rbox(mb, x - 0.055, x + 0.055, y + 0.01, y + 0.075, z - 0.78, z + 0.78, W, 0.008)
            # reflector wings, end plates, lamp holders, tubes
            for s in (-1, 1):
                a, b = Vector((x + s * 0.05, y + 0.05, z)), Vector((x + s * 0.155, y - 0.012, z))
                d = (b - a).normalized()
                obox(mb, (a + b) / 2, d, d.cross(Vector((0, 0, 1))), (0, 0, 1), (b - a).length / 2, 0.0025, 0.78, W, skip=("-x",))
                rbox(mb, x - 0.16, x + 0.16, y - 0.02, y + 0.08, z + s * 0.78 if s > 0 else z - 0.795, z + 0.795 if s > 0 else z - 0.78,
                     "M_Plastic_Grey", 0.006)
                for dx in (-0.04, 0.04):
                    rbox(mb, x + dx - 0.016, x + dx + 0.016, y - 0.018, y + 0.012, z + s * 0.745 if s > 0 else z - 0.78,
                         z + 0.78 if s > 0 else z - 0.745, "M_Plastic_White", 0.004, skip=("+y",))
            for dx in (-0.04, 0.04):
                cyl(mb, (x + dx, y - 0.004, z - 0.745), (x + dx, y - 0.004, z + 0.745), 0.0135, 10, "M_Emissive_Strip", caps=False)
            for dz in (-0.6, 0.6):
                cyl(mb, (x, y + 0.075, z + dz), (x, CHORD_Y, z + dz), 0.005, 5, "M_Steel", caps=False)
                rcyl(mb, (x, y + 0.075, z + dz), (x, y + 0.095, z + dz), 0.012, 8, "M_Steel", 0.003, caps=(False, True))
                rcyl(mb, (x, CHORD_Y - 0.02, z + dz), (x, CHORD_Y, z + dz), 0.014, 8, "M_Steel", 0.003, caps=(True, False))
            # the flex up to the junction box on the chord
            tube(mb, [(x + 0.02, y + 0.075, z + 0.3), (x + 0.07, y + 0.3, z + 0.22), (x + 0.11, y + 0.6, z + 0.08),
                      (x + 0.074, CHORD_Y + 0.005, z)], 0.007, 5, "M_Cable")
            lamps.append({"pos": (x, y - 0.05, z), "kind": "strip", "fixture": "M_Emissive_Strip", "length": 1.5, "axis": "z"})
    build(mb)
    return lamps


# ---------------------------------------------------------------- outside the roller door (the menu's own street)
def exterior():
    mb = MB("Set_Exterior")
    ZF = ROOM_Z1 + WALL_T
    mb.face([(-12, -0.02, ZF), (12, -0.02, ZF), (12, -0.02, 11.2), (-12, -0.02, 11.2)], "M_Asphalt", out=(0, 1, 0))
    # kerb and pavement across the road, a board fence behind it
    box(mb, -12, 12, -0.02, 0.1, 11.2, 11.38, "M_Concrete_Raw", skip=("-y", "-x", "+x", "+z"))
    mb.face([(-12, 0.09, 11.38), (12, 0.09, 11.38), (12, 0.09, 12.0), (-12, 0.09, 12.0)], "M_Concrete_Raw", out=(0, 1, 0))
    x = -12.0
    r = random.Random(4)
    while x < 12.0:
        w = 0.3
        h = 1.72 + r.uniform(-0.03, 0.03)
        box(mb, x + 0.02, x + w - 0.02, 0.09, h, 12.03, 12.06, "M_Wood_Dark", skip=("-y", "+z"))
        x += w
    for xp in range(-12, 13, 2):
        box(mb, xp - 0.05, xp + 0.05, 0.09, 1.82, 11.93, 12.03, "M_Wood_Dark", skip=("-y", "+z"))
    for y in (0.45, 1.35):
        box(mb, -12, 12, y, y + 0.1, 11.99, 12.03, "M_Wood_Dark", skip=("-x", "+x", "+z"))
    # hedge and a neighbour's roofs over the fence, a lit window
    for hx, hw, hh in ((-9.5, 2.4, 2.3), (-4.6, 1.6, 2.0), (7.5, 2.8, 2.5)):
        pillow(mb, (hx, hh / 2, 12.9), (1, 0, 0), (0, 1, 0), (0, 0, 1), hw, hh / 2, 0.6, "M_Hedge", r=0.45, k=2, skip=("-y",))
    for (ax, bx, h, zf, win) in ((-10.0, -3.5, 3.4, 15.0, (-8.6, -7.6, 1.5, 2.5)), (4.5, 11.0, 3.0, 15.6, (8.2, 9.0, 1.4, 2.2))):
        box(mb, ax, bx, -0.02, h, zf, zf + 2.5, CHAR, skip=("-y", "+y", "+z"))
        mid = (ax + bx) / 2
        prism(mb, [(ax - 0.3, h, zf - 0.3), (bx + 0.3, h, zf - 0.3), (bx + 0.3, h + 0.02, zf - 0.3), (mid, h + 1.5, zf - 0.3), (ax - 0.3, h + 0.02, zf - 0.3)],
              (0, 0, 3.0), "M_PaintedMetal_Black", caps=(True, False))
        wx0, wx1, wy0, wy1 = win
        mb.face([(wx0, wy0, zf - 0.02), (wx1, wy0, zf - 0.02), (wx1, wy1, zf - 0.02), (wx0, wy1, zf - 0.02)], "M_Emissive_Window", out=(0, 0, -1))
        box(mb, (wx0 + wx1) / 2 - 0.02, (wx0 + wx1) / 2 + 0.02, wy0, wy1, zf - 0.04, zf - 0.02, "M_PaintedMetal_Black", skip=("+z",))
        box(mb, wx0, wx1, (wy0 + wy1) / 2 - 0.02, (wy0 + wy1) / 2 + 0.02, zf - 0.045, zf - 0.02, "M_PaintedMetal_Black", skip=("+z",))
        box(mb, mid + 1.0, mid + 1.5, h + 0.6, h + 1.9, zf + 0.9, zf + 1.4, CHAR, skip=("-y",))
    # street lamp: tapered column, swept arm, the head with its lit underside
    lx, lz = 3.4, 10.5
    revolve(mb, (lx, -0.02, lz), (0, 1, 0), [(0.13, 0.0), (0.13, 0.25), (0.085, 0.32), (0.055, 4.5)], 10, "M_PaintedMetal_Black")
    tube(mb, fillet([(lx, 4.45, lz), (lx, 4.85, lz), (lx - 0.9, 4.85, lz)], 0.3, 4), 0.045, 8, "M_PaintedMetal_Black")
    pillow(mb, (lx - 1.08, 4.8, lz), (1, 0, 0), (0, 1, 0), (0, 0, 1), 0.3, 0.07, 0.15, "M_PaintedMetal_Black", r=0.05, k=2, skip=("-y",))
    mb.face([(lx - 1.33, 4.75, lz - 0.11), (lx - 0.83, 4.75, lz - 0.11), (lx - 0.83, 4.75, lz + 0.11), (lx - 1.33, 4.75, lz + 0.11)],
            "M_Emissive_StreetLamp", out=(0, -1, 0))
    # a wheelie bin on the pavement
    pillow(mb, (-2.2, 0.62, 11.72), (1, 0, 0), (0, 1, 0), (0, 0, 1), 0.27, 0.5, 0.3, "M_Plastic_Green", r=0.04, k=1, skip=("-y",))
    pillow(mb, (-2.2, 1.15, 11.7), (1, 0, 0), (0, 1, 0), (0, 0, 1), 0.29, 0.035, 0.33, "M_Plastic_Green", r=0.03, k=1)
    for sx in (-0.2, 0.2):
        rcyl(mb, (-2.2 + sx - 0.03, 0.19, 11.98), (-2.2 + sx + 0.03, 0.19, 11.98), 0.1, 10, "M_Rubber", 0.01)
    # the night behind it all
    mb.face([(-16, -0.5, 18), (16, -0.5, 18), (16, 12, 18), (-16, 12, 18)], "M_NightSky", out=(0, 0, -1))
    mb.face([(-12, -0.03, 11.2), (12, -0.03, 11.2), (12, -0.03, 18), (-12, -0.03, 18)], "M_Asphalt", out=(0, 1, 0))
    build(mb)
    return (2.3, 4.5, 10.5)


# ---------------------------------------------------------------- the building from outside
def building_exterior():
    """The garage seen from the lobby: a concrete plinth, corrugated cladding, a shallow gable roof with an overhang and an
    apron in front of the roller door (Set_BuildingExterior, solid to cars), and its trims, gutters, vents and lamp
    (Set_ExteriorDetail)."""
    mb = MB("Set_BuildingExterior")
    XO, ZF, ZB, YB, PL = ROOM_X + WALL_T, ROOM_Z1 + WALL_T, ROOM_Z0 - WALL_T, -0.1, 0.45
    clad = "M_Cladding_Corrugated"

    def cuv(a, y):
        return (a / SHEET_TW, (y - PL) / SHEET_TH)

    def ext_wall(normal, a0, a1, holes, along, peak=None):
        xs = sorted({a0, a1} | {v for hl in holes for v in hl[:2]})
        ys = sorted({YB, PL, WALL_TOP} | {v for hl in holes for v in hl[2:]})
        for i in range(len(xs) - 1):
            for j in range(len(ys) - 1):
                p0, p1, y0, y1 = xs[i], xs[i + 1], ys[j], ys[j + 1]
                if any(hl[0] <= (p0 + p1) / 2 <= hl[1] and hl[2] <= (y0 + y1) / 2 <= hl[3] for hl in holes):
                    continue
                pts = [along(p0, y0), along(p1, y0), along(p1, y1), along(p0, y1)]
                if (y0 + y1) / 2 < PL:
                    mb.face(pts, "M_Concrete_Raw", out=normal)
                else:
                    mb.face(pts, clad, out=normal, uv=[cuv(p0, y0), cuv(p1, y0), cuv(p1, y1), cuv(p0, y1)])
        if peak:
            poly = [(a0, WALL_TOP), (a1, WALL_TOP), peak]
            mb.face([along(a, y) for a, y in poly], clad, out=normal, uv=[cuv(a, y) for a, y in poly])

    ext_wall((0, 0, 1), -XO, XO, [ROLL, EXIT], lambda a, y: (a, y, ZF))
    ext_wall((0, 0, -1), -XO, XO, [], lambda a, y: (a, y, ZB))
    for s in (-1, 1):
        ext_wall((s, 0, 0), ZB, ZF, [], lambda a, y, s=s: (s * XO, y, a), peak=(RIDGE_Z, roof_under(RIDGE_Z)))
    # roof: two slopes, 12 cm thick, overhanging the walls by EAVE
    RX, T = XO + EAVE, 0.12
    cos = 1 / math.sqrt(1 + ROOF_SLOPE ** 2)
    for zs in (ZF + EAVE, ZB - EAVE):
        sgn = 1 if zs > RIDGE_Z else -1
        ue, ur = roof_under(zs), roof_under(RIDGE_Z)
        ln = abs(zs - RIDGE_Z) / cos
        uvs = [(-RX / SHEET_TW, 0), (RX / SHEET_TW, 0), (RX / SHEET_TW, ln / SHEET_TH), (-RX / SHEET_TW, ln / SHEET_TH)]
        mb.face([(-RX, ue + T, zs), (RX, ue + T, zs), (RX, ur + T, RIDGE_Z), (-RX, ur + T, RIDGE_Z)], "M_Roof_Corrugated",
                out=(0, 1, sgn * ROOF_SLOPE), uv=uvs)
        mb.face([(-RX, ue, zs), (RX, ue, zs), (RX, ur, RIDGE_Z), (-RX, ur, RIDGE_Z)], "M_Roof_Underside",
                out=(0, -1, -sgn * ROOF_SLOPE), uv=uvs)
        mb.face([(-RX, ue, zs), (RX, ue, zs), (RX, ue + T, zs), (-RX, ue + T, zs)], CHAR, out=(0, 0, sgn))
        for x in (-RX, RX):
            mb.face([(x, ue, zs), (x, ur, RIDGE_Z), (x, ur + T, RIDGE_Z), (x, ue + T, zs)], CHAR, out=(x, 0, 0))
    # apron: a concrete pad from the roller door's sill, falling 15 mm towards the lobby
    AX, AZ = ROLL[1] + 0.5, ZF + 1.2
    mb.face([(-AX, 0.0, ZF), (AX, 0.0, ZF), (AX, -0.015, AZ), (-AX, -0.015, AZ)], "M_Concrete_Raw", out=(0, 1, 0))
    mb.face([(-AX, -0.015, AZ), (AX, -0.015, AZ), (AX, -0.12, AZ), (-AX, -0.12, AZ)], "M_Concrete_Raw", out=(0, 0, 1))
    for x in (-AX, AX):
        mb.face([(x, 0.0, ZF), (x, -0.015, AZ), (x, -0.12, AZ), (x, -0.12, ZF)], "M_Concrete_Raw", out=(x, 0, 0))
    build(mb, weighted=False)

    # ---- trims and fittings
    md = MB("Set_ExteriorDetail")
    for zs in (ZF + EAVE, ZB - EAVE):
        sgn = 1 if zs > RIDGE_Z else -1
        ue = roof_under(zs)
        # half-round gutter (inside and outside), stop ends, brackets, a fascia board behind it
        gz, gy, gr = zs + sgn * 0.075, ue - 0.005, 0.06
        for rr, flip in ((gr, 1), (gr - 0.006, -1)):
            rows = [[(x, gy - rr * math.sin(math.radians(a)), gz + sgn * rr * math.cos(math.radians(a))) for a in range(0, 181, 30)]
                    for x in (-RX, RX)]
            loft(md, rows, CHAR, away=(0, gy + flip * 5.0, gz))
        for x in (-RX, RX):
            md.face([(x, gy - gr * math.sin(math.radians(a)), gz + gr * math.cos(math.radians(a))) for a in range(0, 181, 30)], CHAR, out=(x, 0, 0))
        for k in range(9):
            x = -RX + 0.4 + k * (2 * RX - 0.8) / 8
            box(md, x - 0.015, x + 0.015, gy - gr - 0.004, gy + 0.01, gz - gr - 0.004, gz + gr + 0.004, "M_Steel_Dark", skip=("+y",))
        box(md, -RX + 0.01, RX - 0.01, ue - 0.15, ue - 0.002, min(zs - sgn * 0.03, zs - sgn * 0.004), max(zs - sgn * 0.03, zs - sgn * 0.004),
            CHAR, skip=("+y",))
        # downpipes on the wall near both corners: swan neck from the gutter, clips, a shoe at the foot
        wz = (ZF if sgn > 0 else ZB) + sgn * 0.06
        for x in (-(XO - 0.3), XO - 0.3):
            tube(md, fillet([(x, gy - gr + 0.01, gz), (x, gy - 0.22, gz), (x, gy - 0.42, wz), (x, 0.22, wz), (x, 0.09, wz + sgn * 0.13)], 0.05, 2),
                 0.04, 8, CHAR)
            for y in (0.9, 2.3, 3.7):
                box(md, x - 0.055, x + 0.055, y, y + 0.03, min(wz - sgn * 0.06, wz + sgn * 0.045), max(wz - sgn * 0.06, wz + sgn * 0.045),
                    "M_Steel_Dark", skip=("-z" if sgn > 0 else "+z",))
        # the drip flashing over the plinth
        box(md, -XO - 0.02, XO + 0.02, PL - 0.03, PL + 0.012, min(wz - sgn * 0.06, wz - sgn * 0.035), max(wz - sgn * 0.06, wz - sgn * 0.035),
            CHAR, skip=("-z" if sgn > 0 else "+z",))
    for s in (-1, 1):
        box(md, min(s * XO, s * (XO + 0.025)), max(s * XO, s * (XO + 0.025)), PL - 0.03, PL + 0.012, ZB, ZF, CHAR, skip=("-x" if s > 0 else "+x",))
        # corner trims
        for zc, sz in ((ZF, 1), (ZB, -1)):
            xa, xb = sorted((s * (XO - 0.06), s * (XO + 0.014)))
            za, zb = sorted((zc - sz * 0.06, zc + sz * 0.014))
            box(md, xa, xb, PL + 0.012, WALL_TOP, za, zb, CHAR, skip=("-y", "+y", "-x" if s > 0 else "+x", "-z" if sz > 0 else "+z"))
        # barge boards under the gable overhang, a louvred vent in each gable
        x = s * (RX - 0.03)
        for zs in (ZF + EAVE, ZB - EAVE):
            beam(md, (x, roof_under(zs) - 0.085, zs), (x, roof_under(RIDGE_Z) - 0.085, RIDGE_Z), 0.03, 0.16, CHAR, skip=("+y",))
        xf = s * XO
        za, zb, ya, yb = RIDGE_Z - 0.4, RIDGE_Z + 0.4, 4.78, 5.12
        xa, xb = sorted((xf, xf + s * 0.05))
        rbox(md, xa, xb, ya, yb, za, zb, CHAR, 0.008, skip=("-x" if s > 0 else "+x",))
        for k in range(5):
            y = ya + 0.045 + k * 0.058
            robox(md, (xf + s * 0.058, y, RIDGE_Z), (s, -0.8, 0), (0.8 * s, 1, 0) if s > 0 else (-0.8, 1, 0), (0, 0, 1), 0.018, 0.003, 0.36, "M_Galvanised", 0)
    # ridge capping
    for sgn in (-1, 1):
        up = Vector((0, 1, sgn * ROOF_SLOPE)).normalized()
        along = Vector((0, -sgn * ROOF_SLOPE, 1)).normalized() * sgn
        c = Vector((0, roof_under(RIDGE_Z) + 0.12, RIDGE_Z)) + along * 0.13 + up * 0.012
        obox(md, c, (1, 0, 0), up, along, RX + 0.01, 0.005, 0.13, CHAR, skip=("-y",))
    # steel surround of the roller opening, the exit's frame
    for s in (-1, 1):
        xa, xb = sorted((s * ROLL[1], s * (ROLL[1] + 0.12)))
        rbox(md, xa, xb, 0.0, ROLL[3] + 0.12, ZF, ZF + 0.04, CHAR, 0.006, skip=("-z", "-y"))
    rbox(md, ROLL[0], ROLL[1], ROLL[3], ROLL[3] + 0.12, ZF, ZF + 0.04, CHAR, 0.006, skip=("-z", "-x", "+x"))
    for xa, xb in ((EXIT[0] - 0.08, EXIT[0]), (EXIT[1], EXIT[1] + 0.08)):
        rbox(md, xa, xb, 0.0, EXIT[3] + 0.08, ZF, ZF + 0.034, "M_PaintedMetal_Grey", 0.005, skip=("-z", "-y"))
    rbox(md, EXIT[0], EXIT[1], EXIT[3], EXIT[3] + 0.08, ZF, ZF + 0.034, "M_PaintedMetal_Grey", 0.005, skip=("-z", "-x", "+x"))
    # barn lamp over the roller door on a swan neck
    lc = Vector((0.0, 3.2, ZF + 0.185))
    rcyl(md, (0, 3.78, ZF), (0, 3.78, ZF + 0.02), 0.06, 12, "M_PaintedMetal_Black", 0.004, caps=(False, True))
    tube(md, fillet([(0, 3.78, ZF + 0.02), (0, 3.86, ZF + 0.185), (0, 3.5, ZF + 0.185)], 0.09, 4), 0.014, 8, "M_PaintedMetal_Black")
    revolve(md, lc + Vector((0, 0.32, 0)), (0, -1, 0), [(0.0, 0.0), (0.035, 0.0), (0.045, 0.1), (0.1, 0.2), (0.2, 0.3), (0.205, 0.32, "s"),
                                                         (0.19, 0.32, "s"), (0.09, 0.22), (0.0, 0.2)], 16, "M_PaintedMetal_Black",
            mats=["M_PaintedMetal_Black"] * 6 + ["M_PaintedMetal_White"] * 2)
    revolve(md, lc + Vector((0, 0.11, 0)), (0, -1, 0), [(0.0, 0.0), (0.03, 0.0), (0.045, 0.04), (0.04, 0.09), (0.0, 0.11)], 10, "M_Emissive_Bulb")
    build(md)
    return {"pos": (0.0, 3.17, ZF + 0.185), "kind": "exterior_wall_lamp", "fixture": "M_Emissive_Bulb", "dir": (0, -1, 0)}, \
        {"walls_x": [-XO, XO], "walls_z": [ZB, ZF], "roof_x": [-RX, RX], "roof_z": [ZB - EAVE, ZF + EAVE], "apron_x": [-AX, AX],
         "apron_z": [ZF, AZ], "floor_y": 0.0, "ridge_y": roof_under(RIDGE_Z) + T}


def exit_light():
    """ExitLight: a short box past the exit door, white and very bright inside, plain outside."""
    mb = MB("ExitLight")
    x0, x1, h, z1 = EXIT_BOX
    z0 = ROOM_Z1 + WALL_T
    zn = z0 + 0.005  # its back wall stands 5 mm off the building's outer face
    L = "M_ExitLight"
    mb.face([(x0, 0, z0), (x1, 0, z0), (x1, 0, z1), (x0, 0, z1)], L, out=(0, 1, 0))
    mb.face([(x0, h, z0), (x1, h, z0), (x1, h, z1), (x0, h, z1)], L, out=(0, -1, 0))
    mb.face([(x0, 0, z0), (x0, h, z0), (x0, h, z1), (x0, 0, z1)], L, out=(1, 0, 0))
    mb.face([(x1, 0, z0), (x1, h, z0), (x1, h, z1), (x1, 0, z1)], L, out=(-1, 0, 0))
    mb.face([(x0, 0, z1), (x1, 0, z1), (x1, h, z1), (x0, h, z1)], L, out=(0, 0, -1))
    # back wall round the door opening
    for (a0, a1, b0, b1) in ((x0, EXIT[0], 0, h), (EXIT[1], x1, 0, h), (EXIT[0], EXIT[1], EXIT[3], h)):
        mb.face([(a0, b0, zn), (a1, b0, zn), (a1, b1, zn), (a0, b1, zn)], L, out=(0, 0, 1))
    # outside: 15 cm walls and a flat top
    t = 0.15
    box(mb, x0 - t, x1 + t, -0.1, h + t, z0, z1 + t, "M_Concrete_Raw", skip=("-z", "-y"))
    build(mb, weighted=False)


# ---------------------------------------------------------------- roller door and its frame
def door_roller():
    """Door_Roller: curved interlocking slats, end locks, an aluminium bottom bar on a rubber seal. Pivot at the top: the
    game rolls it up by scaling towards that."""
    mb = MB("Door_Roller")
    x0, x1, top = ROLL[0] - 0.025, ROLL[1] + 0.025, 2.95       # the ends run inside the guides
    zf = ROOM_Z1 - 0.07
    yb = 0.078
    n = 28
    hgt = (top - yb) / n
    D = "M_RollerDoor"
    for i in range(n):
        y0 = yb + i * hgt
        inner = [(y0, zf - 0.004), (y0 + 0.012, zf - 0.015), (y0 + hgt * 0.36, zf - 0.022), (y0 + hgt * 0.7, zf - 0.02),
                 (y0 + hgt - 0.012, zf - 0.012), (y0 + hgt, zf - 0.004)]
        loft(mb, [[(x0, y, z) for y, z in inner], [(x1, y, z) for y, z in inner]], D, out=(0, 0, -1))
        outer = [(y0, zf + 0.004), (y0 + hgt * 0.3, zf + 0.014), (y0 + hgt * 0.72, zf + 0.014), (y0 + hgt, zf + 0.004)]
        loft(mb, [[(x0, y, z) for y, z in outer], [(x1, y, z) for y, z in outer]], D, out=(0, 0, 1))
        if i % 2 == 1:
            for s in (-1, 1):
                xa, xb = sorted((s * (ROLL[1] - 0.05), s * (ROLL[1] - 0.004)))
                box(mb, xa, xb, y0 + 0.022, y0 + hgt - 0.022, zf - 0.031, zf - 0.018, "M_Steel_Dark", skip=("+z", "+x" if s > 0 else "-x"))
    # bottom bar, its seal, lift handles, slide bolts
    rbox(mb, x0, x1, 0.024, yb, zf - 0.036, zf + 0.018, "M_Aluminium", 0.005, skip=("-x", "+x"))
    rbox(mb, x0, x1, 0.003, 0.024, zf - 0.022, zf + 0.006, "M_Rubber", 0.007, skip=("-x", "+x", "+y"))
    for hx in (-0.95, 0.95):
        tube(mb, fillet([(hx - 0.07, 0.052, zf - 0.036), (hx - 0.07, 0.052, zf - 0.075), (hx + 0.07, 0.052, zf - 0.075), (hx + 0.07, 0.052, zf - 0.036)], 0.012, 2),
             0.0055, 6, "M_Steel")
    for s in (-1, 1):
        xa, xb = sorted((s * 1.3, s * 1.52))
        rbox(mb, xa, xb, 0.034, 0.068, zf - 0.052, zf - 0.036, "M_Steel_Dark", 0.004, skip=("+z",))
        cyl(mb, (s * 1.36, 0.051, zf - 0.058), (s * 1.66, 0.051, zf - 0.058), 0.006, 6, "M_Steel")
        cyl(mb, (s * 1.42, 0.051, zf - 0.058), (s * 1.42, 0.051, zf - 0.082), 0.005, 6, "M_Steel")
    # the pull handle at hand height
    tube(mb, fillet([(-0.16, 0.97, zf - 0.02), (-0.16, 0.97, zf - 0.07), (0.16, 0.97, zf - 0.07), (0.16, 0.97, zf - 0.02)], 0.02, 3),
         0.009, 8, "M_Aluminium")
    build(mb, pivot=(0, top, zf))
    return {"pivot": (0, top, zf), "height": top, "width": ROLL[1] - ROLL[0]}


def hot_freedrive():
    """Hot_FreeDrive: the door's guides, its hood with the operator on the right end, the push-button station."""
    mb = MB("Hot_FreeDrive")
    top = 2.95
    for s in (-1, 1):
        # C-section guides, the door running in the slot; yellow to knee height
        sec = [(1.70, Z1 - 0.13), (1.86, Z1 - 0.13), (1.86, Z1), (1.70, Z1), (1.70, Z1 - 0.045), (1.83, Z1 - 0.045),
               (1.83, Z1 - 0.105), (1.70, Z1 - 0.105)]
        for ya, yb2, m in ((0.0, 0.6, "M_PaintedMetal_Yellow"), (0.6, top, GALV)):
            prism(mb, [(s * x, ya, z) for x, z in sec], (0, yb2 - ya, 0), m, caps=(False, False), skip=(2,))
        for y in (0.35, 1.5, 2.65):
            xa, xb = sorted((s * 1.86, s * 1.93))
            rbox(mb, xa, xb, y, y + 0.07, Z1 - 0.05, Z1, "M_Steel_Dark", 0.004, skip=("+z", "-x" if s > 0 else "+x"))
            rcyl(mb, (s * 1.9, y + 0.035, Z1 - 0.05), (s * 1.9, y + 0.035, Z1 - 0.058), 0.012, 6, "M_Steel", 0.002, caps=(False, True))
    # hood: folded sheet with chamfered front edges, heavier end plates
    sec = [(top, Z1), (top, Z1 - 0.44), (top + 0.08, Z1 - 0.52), (top + 0.42, Z1 - 0.52), (top + 0.5, Z1 - 0.44), (top + 0.5, Z1)]
    prism(mb, [(-1.955, y, z) for y, z in sec], (3.91, 0, 0), "M_PaintedMetal_Grey", caps=(False, False), skip=(5,))
    for s in (-1, 1):
        big = [(top - 0.012, Z1), (top - 0.012, Z1 - 0.445), (top + 0.075, Z1 - 0.532), (top + 0.425, Z1 - 0.532), (top + 0.512, Z1 - 0.445), (top + 0.512, Z1)]
        prism(mb, [(s * 1.955, y, z) for y, z in big], (s * 0.03, 0, 0), CHAR, skip=(5,))
        for (y, z) in ((top + 0.09, Z1 - 0.42), (top + 0.41, Z1 - 0.42), (top + 0.09, Z1 - 0.1), (top + 0.41, Z1 - 0.1)):
            rcyl(mb, (s * 1.985, y, z), (s * 1.993, y, z), 0.012, 6, "M_Steel", 0.002, caps=(False, True))
    for x in (-0.66, 0.66):
        box(mb, x - 0.02, x + 0.02, top + 0.08, top + 0.42, Z1 - 0.524, Z1 - 0.52, "M_PaintedMetal_Grey", skip=("+z", "-y", "+y"))
    rcyl(mb, (-1.985, top + 0.25, Z1 - 0.26), (-2.02, top + 0.25, Z1 - 0.26), 0.06, 12, "M_Steel_Dark", 0.006, caps=(False, True))
    # the operator on the right end: gearbox, motor with ribs, a limit box
    gx = 1.985
    rbox(mb, gx, gx + 0.13, top + 0.1, top + 0.4, Z1 - 0.42, Z1 - 0.1, CHAR, 0.012, skip=("-x",))
    rcyl(mb, (gx + 0.13, top + 0.25, Z1 - 0.26), (gx + 0.36, top + 0.25, Z1 - 0.26), 0.095, 16, "M_PaintedMetal_Blue", 0.012, caps=(False, True))
    for k in range(4):
        x = gx + 0.17 + k * 0.035
        rcyl(mb, (x, top + 0.25, Z1 - 0.26), (x + 0.012, top + 0.25, Z1 - 0.26), 0.103, 16, "M_PaintedMetal_Blue", 0.003)
    rbox(mb, gx + 0.14, gx + 0.3, top + 0.3, top + 0.42, Z1 - 0.2, Z1 - 0.06, "M_Plastic_Black", 0.008, skip=("-y",))
    rbox(mb, 2.02, 2.12, top + 0.04, top + 0.1, Z1 - 0.07, Z1, CHAR, 0.006, skip=("+z", "+y"))
    # an amber beacon on the hood
    rcyl(mb, (1.6, top + 0.5, Z1 - 0.3), (1.6, top + 0.53, Z1 - 0.3), 0.055, 12, "M_Plastic_Black", 0.004, caps=(False, True))
    revolve(mb, (1.6, top + 0.53, Z1 - 0.3), (0, 1, 0), [(0.045, 0.0), (0.045, 0.06), (0.035, 0.085), (0.0, 0.095)], 12, "M_Plastic_Orange")
    # push-button station beside the door
    rbox(mb, 1.98, 2.16, 1.25, 1.5, Z1 - 0.085, Z1, "M_PaintedMetal_Yellow", 0.01, skip=("+z",))
    for y, m in ((1.445, "M_Plastic_Green"), (1.375, "M_Plastic_Red"), (1.305, "M_Plastic_Black")):
        rcyl(mb, (2.07, y, Z1 - 0.085), (2.07, y, Z1 - 0.093), 0.026, 12, "M_Aluminium", 0.003, caps=(False, True))
        rcyl(mb, (2.07, y, Z1 - 0.093), (2.07, y, Z1 - 0.106), 0.018, 12, m, 0.004, caps=(False, True))
    build(mb)


def hot_quit():
    """Hot_Quit: the exit's steel frame and the running-figure-free exit sign over it (an arrow and a door, no text)."""
    mb = MB("Hot_Quit")
    x0, x1, h = EXIT[0], EXIT[1], EXIT[3]
    W = "M_PaintedMetal_White"
    rbox(mb, x0 - 0.08, x0, 0.0, h + 0.08, Z1 - 0.025, Z1, W, 0.006, skip=("+z", "-y"))
    rbox(mb, x1, x1 + 0.08, 0.0, h + 0.08, Z1 - 0.025, Z1, W, 0.006, skip=("+z", "-y"))
    rbox(mb, x0, x1, h, h + 0.08, Z1 - 0.025, Z1, W, 0.006, skip=("+z", "-x", "+x"))
    # the stop the leaf shuts against, inside the reveal
    for xa, xb in ((x0, x0 + 0.012), (x1 - 0.012, x1)):
        box(mb, xa, xb, 0.0, h, Z1 + 0.005, Z1 + 0.028, "M_PaintedMetal_Grey", skip=("-y", "+y", "-x" if xa == x0 else "+x"))
    # exit sign: a lit green box on two stand-offs, a white arrow and a door shape on its face
    cx, cy = (x0 + x1) / 2, 2.42
    sz = Z1 - 0.1
    rbox(mb, cx - 0.27, cx + 0.27, cy - 0.13, cy + 0.13, sz + 0.012, Z1 - 0.03, W, 0.01)
    box(mb, cx - 0.25, cx + 0.25, cy - 0.11, cy + 0.11, sz, sz + 0.012, "M_Emissive_ExitSign", skip=("+z",))
    for dx in (-0.18, 0.18):
        box(mb, cx + dx - 0.02, cx + dx + 0.02, cy - 0.02, cy + 0.02, Z1 - 0.03, Z1, "M_Steel_Dark", skip=("+z", "-z"))
    zf = sz - 0.004
    arrow = [(-0.2, -0.018), (-0.04, -0.018), (-0.04, -0.06), (0.03, 0.0), (-0.04, 0.06), (-0.04, 0.018), (-0.2, 0.018)]
    prism(mb, [(cx + a, cy + b, zf) for a, b in arrow], (0, 0, 0.004), "M_Emissive_SignWhite", caps=(True, False))
    box(mb, cx + 0.07, cx + 0.2, cy - 0.08, cy + 0.08, zf, sz, "M_Emissive_SignWhite", skip=("+z",))
    box(mb, cx + 0.095, cx + 0.175, cy - 0.06, cy + 0.06, zf - 0.005, zf, "M_Emissive_ExitSign", skip=("+z",))
    hot = build(mb)
    door_exit(hot)
    return (cx, cy, Z1 - 0.3)


def door_exit(parent):
    """Door_Exit: the leaf, pivot at the bottom of its hinge edge (x = EXIT[1] side). Turning it +DOOR_SWING degrees about
    its local +Y swings the free edge out through the wall into ExitLight."""
    mb = MB("Door_Exit")
    x0, x1, h = EXIT[0] + 0.005, EXIT[1] - 0.005, EXIT[3] - 0.005
    za, zb = Z1 + 0.03, Z1 + 0.075
    G = "M_PaintedMetal_Green"
    rbox(mb, x0, x1, 0.005, h, za, zb, G, 0.004)
    # pressed panels on the room side, a kick plate, the closer's body at the top
    for ya, yb2 in ((0.42, 0.9), (1.2, 1.95)):
        rbox(mb, x0 + 0.12, x1 - 0.12, ya, yb2, za - 0.006, za, G, 0.005, skip=("+z",))
    rbox(mb, x0 + 0.04, x1 - 0.04, 0.04, 0.3, za - 0.004, za, "M_Steel", 0.002, skip=("+z",))
    rbox(mb, x1 - 0.42, x1 - 0.1, h - 0.1, h - 0.03, za - 0.055, za, "M_Aluminium", 0.008, skip=("+z",))
    rbox(mb, x1 - 0.55, x1 - 0.36, h - 0.062, h - 0.05, za - 0.07, za - 0.055, "M_Steel_Dark", 0.003)
    # push bar on the room side: two housings and the bar
    for x in (x0 + 0.1, x1 - 0.1):
        rbox(mb, x - 0.035, x + 0.035, 0.96, 1.08, Z1 - 0.045, za, "M_PaintedMetal_Black", 0.008, skip=("+z",))
    rcyl(mb, (x0 + 0.1, 1.02, Z1 - 0.05), (x1 - 0.1, 1.02, Z1 - 0.05), 0.02, 10, "M_Chrome", 0.004)
    # outside: a pull handle, the hinge knuckles on the hinge edge, a steel push plate
    tube(mb, fillet([(x0 + 0.09, 0.92, zb), (x0 + 0.09, 0.92, zb + 0.05), (x0 + 0.09, 1.18, zb + 0.05), (x0 + 0.09, 1.18, zb)], 0.015, 2),
         0.01, 8, "M_Chrome")
    rbox(mb, x0 + 0.05, x0 + 0.13, 0.86, 1.24, zb, zb + 0.003, "M_Steel", 0.001, skip=("-z",))
    for y in (0.25, 1.05, 1.85):
        rcyl(mb, (x1 - 0.004, y - 0.05, zb + 0.008), (x1 - 0.004, y + 0.05, zb + 0.008), 0.009, 8, "M_Steel_Dark", 0.002)
    pivot = (x1, 0.0, zb)
    build(mb, pivot=pivot, fwd=(0, 0, 1), parent=parent)
    return pivot
