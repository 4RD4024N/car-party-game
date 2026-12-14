# -*- coding: utf-8 -*-
# garage_props.py: the workbench wall and the clutter that makes the menu garage somebody's: tyres, compressor, jack and
# stands, creeper, the sofa corner, fridge, rack, drum, ladder. Unity space (see MenuGarage.py). No labels, no brands.
from MenuGarage import *            # noqa: F401,F403
from garage_kit import *            # noqa: F401,F403
from garage_room import beam

X0, X1, Z0, Z1 = -ROOM_X, ROOM_X, ROOM_Z0, ROOM_Z1
WD, WP = "M_Wood_Dark", "M_Wood_Planks"
TOPR = {"+y": "r", "-y": "r"}      # boards running along z on a top


# ---------------------------------------------------------------- the bench wall
def workbench():
    mb = MB("Set_Workbench")
    z0, z1 = -1.6, 1.6
    xb = X0 + 0.72
    G, K = "M_PaintedMetal_Grey", "M_PaintedMetal_Black"
    # 60 mm board top on a steel frame, a splash board, a lower shelf
    rbox(mb, X0, xb, 0.87, 0.93, z0, z1, WP, 0.008, skip=("-x",), uv="r")
    rbox(mb, X0, X0 + 0.02, 0.93, 0.965, z0, z1, WD, 0.004, skip=("-x", "-y", "+y"))
    for x in (X0 + 0.06, xb - 0.06):
        for z in (z0 + 0.06, 0.0, z1 - 0.06):
            rbox(mb, x - 0.025, x + 0.025, 0.012, 0.87, z - 0.025, z + 0.025, G, 0.005, skip=("+y", "-y"))
            rcyl(mb, (x, 0.0, z), (x, 0.012, z), 0.032, 10, "M_Plastic_Black", 0.003, caps=(False, True))
    rbox(mb, xb - 0.075, xb - 0.045, 0.815, 0.87, z0 + 0.085, z1 - 0.085, G, 0.004, skip=("+y", "-z", "+z"))
    for z in (z0 + 0.06, z1 - 0.06):
        rbox(mb, X0 + 0.085, xb - 0.085, 0.815, 0.87, z - 0.015, z + 0.015, G, 0.004, skip=("+y", "-x", "+x"))
        rbox(mb, X0 + 0.085, xb - 0.085, 0.15, 0.18, z - 0.015, z + 0.015, G, 0.004, skip=("-x", "+x"))
    rbox(mb, X0 + 0.03, xb - 0.03, 0.18, 0.21, z0 + 0.03, z1 - 0.03, WD, 0.005, uv="r")
    # drawer unit under the far end
    da, db = z0 + 0.12, z0 + 0.72
    rbox(mb, X0 + 0.04, xb - 0.09, 0.44, 0.815, da, db, G, 0.006, skip=("+y", "-x"))
    for i in range(3):
        y = 0.455 + i * 0.12
        rbox(mb, xb - 0.09, xb - 0.076, y, y + 0.108, da + 0.012, db - 0.012, "M_PaintedMetal_Blue", 0.004, skip=("-x",))
        rbox(mb, xb - 0.076, xb - 0.062, y + 0.07, y + 0.088, da + 0.2, db - 0.2, "M_Aluminium", 0.004, skip=("-x",))
    # ---- pegboard in a wooden frame, tools on pegs
    xp = X0 + 0.025
    quad(mb, (xp, 1.65, 0), (1, 0, 0), (0, 1, 0), 3.0, 1.3, "M_Pegboard", uv="tile")
    frame_rect(mb, (X0, 1.65, 0), (1, 0, 0), (0, 1, 0), 3.0, 1.3, 0.035, 0.034, WD, 0.004)
    n = Vector((1, 0, 0))

    def peg(y, z, ln=0.035):
        cyl(mb, (xp, y, z), (xp + ln, y + 0.006, z), 0.003, 5, "M_Steel", caps=True)

    for i, ln in enumerate((0.15, 0.17, 0.19, 0.21, 0.24, 0.27)):
        z = -1.32 + i * 0.09
        spanner(mb, (xp + 0.012, 2.14 - ln / 2, z), (0, 1, 0), n, ln)
        peg(2.14 - (0.011 + ln * 0.036) * 0.2, z)
    hammer(mb, (xp, 2.05, -0.66), n)
    hammer(mb, (xp, 2.03, -0.47), n, "M_Rubber", L=0.3, mallet=True)
    for z in (-0.66, -0.47):
        peg(2.0, z - 0.03, 0.045)
        peg(2.0, z + 0.03, 0.045)
    rbox(mb, xp, xp + 0.05, 2.075, 2.09, -0.27, 0.17, "M_Steel", 0.003, skip=("-x",))
    for i, m in enumerate(("M_Plastic_Red", "M_Plastic_Yellow", "M_Plastic_Red", "M_Plastic_Blue", "M_Plastic_Yellow")):
        screwdriver(mb, (xp + 0.03, 2.2, -0.21 + i * 0.08), (0, -1, 0), 0.24 + 0.025 * (i % 3), m, r=0.013)
    for j, gm in enumerate(("M_Plastic_Red", "M_Plastic_Blue", "M_Plastic_Yellow")):
        z = 0.34 + j * 0.14
        pliers(mb, (xp + 0.004, 2.02, z), n, gm, 1.0 + 0.1 * j)
        peg(2.035, z, 0.03)
    # hand saw, steel square, tape, a spirit level along the bottom
    prism(mb, [(xp + 0.01, 1.3, 0.72), (xp + 0.01, 1.3, 1.26), (xp + 0.01, 1.46, 1.26), (xp + 0.01, 1.375, 0.72)], (0.002, 0, 0), "M_Steel")
    prism(mb, [(xp + 0.003, 1.27, 1.25), (xp + 0.003, 1.27, 1.39), (xp + 0.003, 1.33, 1.42), (xp + 0.003, 1.46, 1.4), (xp + 0.003, 1.5, 1.33), (xp + 0.003, 1.47, 1.25)],
          (0.02, 0, 0), "M_Wood_Handle")
    peg(1.5, 1.3, 0.04)
    sq = [(1.55, 0.72), (1.55, 1.02), (1.59, 1.02), (1.59, 0.765), (1.9, 0.765), (1.9, 0.72)]
    prism(mb, [(xp + 0.008, y, z) for y, z in sq], (0.003, 0, 0), "M_Steel")
    peg(1.91, 0.742, 0.03)
    rbox(mb, xp + 0.003, xp + 0.04, 1.93, 2.01, 1.12, 1.2, "M_Plastic_Yellow", 0.012)
    rbox(mb, xp + 0.04, xp + 0.046, 1.95, 1.99, 1.14, 1.18, "M_Plastic_Black", 0.003, skip=("-x",))
    peg(2.02, 1.16, 0.03)
    rbox(mb, xp + 0.006, xp + 0.03, 1.1, 1.155, -1.3, -0.5, "M_Plastic_Yellow", 0.004)
    for z in (-1.18, -0.9, -0.62):
        rbox(mb, xp + 0.03, xp + 0.033, 1.112, 1.143, z - 0.03, z + 0.03, "M_Plastic_Green", 0.001, skip=("-x",))
    for z in (-1.2, -0.6):
        peg(1.096, z, 0.04)
    # ---- a shelf over the board on three brackets: tins, cans, boxes
    sy = 2.5
    rbox(mb, X0, X0 + 0.26, sy - 0.03, sy, -1.5, 1.5, WP, 0.005, skip=("-x",), uv="r")
    for z in (-1.3, 0.0, 1.3):
        prism(mb, [(X0, sy - 0.03, z - 0.004), (X0 + 0.24, sy - 0.03, z - 0.004), (X0 + 0.24, sy - 0.045, z - 0.004), (X0, sy - 0.17, z - 0.004)],
              (0, 0, 0.008), K, skip=(0, 3))
    oil_tin(mb, (X0 + 0.11, sy, -1.25), "M_PaintedMetal_Green")
    oil_tin(mb, (X0 + 0.13, sy, -1.12), "M_PaintedMetal_Green")
    oil_tin(mb, (X0 + 0.1, sy, -0.98), "M_PaintedMetal_Cream", 0.045, 0.15)
    jug(mb, (X0 + 0.13, sy, -0.62), 0.12, 0.26, 0.27, "M_Plastic_Blue", yaw=90)
    paint_can(mb, (X0 + 0.13, sy, -0.22), "M_PaintedMetal_White")
    paint_can(mb, (X0 + 0.13, sy, -0.01), "M_PaintedMetal_White", 0.075, 0.16)
    carton(mb, X0 + 0.03, X0 + 0.24, sy, sy + 0.18, 0.2, 0.52)
    carton(mb, X0 + 0.04, X0 + 0.23, sy, sy + 0.12, 0.56, 0.8, yaw=6)
    for k, m in enumerate(("M_Plastic_Red", "M_Plastic_Black", "M_Plastic_Orange")):
        spray_can(mb, (X0 + 0.1 + 0.03 * (k % 2), sy, 0.95 + 0.085 * k), m)
    revolve(mb, (X0 + 0.13, sy, 1.36), (0, 1, 0), [(0.012, 0.0), (0.014, 0.07), (0.075, 0.14), (0.078, 0.15, "s"), (0.07, 0.146), (0.008, 0.07), (0.008, 0.0)],
            12, "M_Plastic_Orange")
    # a wall clock without numerals
    cc = Vector((X0, 2.62, 2.42))
    rcyl(mb, cc, cc + n * 0.035, 0.165, 20, K, 0.008, caps=(False, True), capmat="M_PaintedMetal_White")
    for k in range(12):
        a = k * math.pi / 6
        d = Vector((0, math.cos(a), math.sin(a)))
        robox(mb, cc + n * 0.0365 + d * 0.125, n, d, n.cross(d), 0.0015, 0.016 if k % 3 == 0 else 0.009, 0.004, K, 0, skip=("-x",))
    for a, ln, wd in ((0.9, 0.075, 0.006), (4.2, 0.115, 0.004)):
        d = Vector((0, math.cos(a), math.sin(a)))
        robox(mb, cc + n * 0.039 + d * (ln / 2 - 0.012), n, d, n.cross(d), 0.0015, ln / 2, wd, K, 0)
    rcyl(mb, cc + n * 0.035, cc + n * 0.043, 0.008, 8, "M_Steel", 0.002, caps=(False, True))
    # air hose coil on a hook, its coupler hanging
    pts = []
    for k in range(92):
        t = 2 * math.pi * k / 23.0
        pts.append((X0 + 0.055 + 0.014 * k / 23.0, 1.55 + 0.17 * math.sin(t), 2.25 + 0.17 * math.cos(t)))
    tube(mb, pts, 0.011, 6, "M_Plastic_Yellow")
    tube(mb, [pts[-1], (X0 + 0.11, 1.5, 2.44), (X0 + 0.1, 1.2, 2.45)], 0.011, 6, "M_Plastic_Yellow")
    rcyl(mb, (X0 + 0.1, 1.2, 2.45), (X0 + 0.1, 1.13, 2.45), 0.014, 8, "M_Brass", 0.003)
    rbox(mb, X0, X0 + 0.12, 1.7, 1.76, 2.2, 2.3, K, 0.008, skip=("-x",))
    rbox(mb, X0 + 0.1, X0 + 0.12, 1.76, 1.82, 2.2, 2.3, K, 0.008, skip=("-y",))
    # ---- on the top: vise, lamp, toolbox, drill, cans, a brake disc, a mug, a rag
    vz = -1.2
    VB = "M_PaintedMetal_Blue"
    rcyl(mb, (xb - 0.11, 0.93, vz), (xb - 0.11, 0.95, vz), 0.085, 14, VB, 0.004, caps=(False, True))
    rbox(mb, xb - 0.2, xb - 0.02, 0.95, 1.03, vz - 0.065, vz + 0.065, VB, 0.014, skip=("-y",))
    rbox(mb, xb - 0.065, xb - 0.02, 1.03, 1.1, vz - 0.08, vz + 0.08, VB, 0.008, skip=("-y",))
    rbox(mb, xb - 0.02, xb - 0.013, 1.065, 1.1, vz - 0.075, vz + 0.075, "M_Steel", 0.002, skip=("-x",))
    rbox(mb, xb - 0.2, xb - 0.085, 1.03, 1.048, vz - 0.05, vz + 0.05, "M_Steel", 0.004, skip=("-y",))
    rbox(mb, xb - 0.02, xb + 0.1, 0.972, 1.022, vz - 0.03, vz + 0.03, "M_Steel_Dark", 0.004, skip=("-x",))
    rbox(mb, xb + 0.036, xb + 0.085, 0.96, 1.1, vz - 0.08, vz + 0.08, VB, 0.008)
    rbox(mb, xb + 0.029, xb + 0.036, 1.065, 1.1, vz - 0.075, vz + 0.075, "M_Steel", 0.002, skip=("+x",))
    rcyl(mb, (xb + 0.085, 0.997, vz), (xb + 0.125, 0.997, vz), 0.022, 10, "M_Steel_Dark", 0.004, caps=(False, True))
    rcyl(mb, (xb + 0.108, 0.997, vz - 0.105), (xb + 0.108, 0.997, vz + 0.105), 0.0065, 8, "M_Steel", 0.0)
    for s in (-1, 1):
        rcyl(mb, (xb + 0.108, 0.997, vz + s * 0.105), (xb + 0.108, 0.997, vz + s * 0.12), 0.011, 8, "M_Steel", 0.003)
    for (bx, bz) in ((xb - 0.165, vz - 0.05), (xb - 0.165, vz + 0.05), (xb - 0.055, vz - 0.065), (xb - 0.055, vz + 0.065)):
        bolt(mb, (bx, 0.95, bz), (0, 1, 0), 0.008, 0.006)
    # desk lamp: weighted base, two arms on knuckles, shade, bulb
    lb = Vector((X0 + 0.3, 0.93, 1.15))
    rcyl(mb, lb, lb + Vector((0, 0.028, 0)), 0.085, 16, K, 0.008, caps=(False, True))
    j1 = lb + Vector((0.05, 0.4, -0.04))
    j2 = j1 + Vector((0.28, 0.12, -0.12))
    tube(mb, [lb + Vector((0, 0.02, 0)), j1], 0.009, 8, K)
    tube(mb, [j1, j2], 0.009, 8, K)
    for j in (j1, j2):
        rcyl(mb, j - Vector((0.0, 0, 0.02)), j + Vector((0.0, 0, 0.02)), 0.016, 10, "M_Steel_Dark", 0.003)
    sh_axis = Vector((0.35, -1, -0.15)).normalized()
    revolve(mb, j2, sh_axis, [(0.0, -0.012), (0.026, -0.012), (0.032, 0.0), (0.042, 0.03), (0.09, 0.138), (0.093, 0.142, "s"), (0.086, 0.14), (0.036, 0.032), (0.0, 0.03)],
            16, K, mats=[K] * 5 + ["M_PaintedMetal_White"] * 3)
    bulb = j2 + sh_axis * 0.085
    revolve(mb, j2 + sh_axis * 0.05, sh_axis, [(0.0, 0.0), (0.02, 0.012), (0.026, 0.035), (0.018, 0.055), (0.0, 0.062)], 10, "M_Emissive_Bulb")
    # steel toolbox with a lid and a handle
    ta, tb2 = -0.98, -0.6
    TB = "M_PaintedMetal_Green"
    rbox(mb, X0 + 0.12, X0 + 0.34, 0.93, 1.06, ta, tb2, TB, 0.008, skip=("-y", "+y"))
    rbox(mb, X0 + 0.115, X0 + 0.345, 1.06, 1.11, ta - 0.005, tb2 + 0.005, TB, 0.014, skip=("-y",))
    for z in (ta + 0.07, tb2 - 0.07):
        rbox(mb, X0 + 0.345, X0 + 0.352, 1.035, 1.085, z - 0.02, z + 0.02, "M_Steel", 0.002, skip=("-x",))
    tube(mb, fillet([(X0 + 0.23, 1.11, ta + 0.1), (X0 + 0.23, 1.145, ta + 0.1), (X0 + 0.23, 1.145, tb2 - 0.1), (X0 + 0.23, 1.11, tb2 - 0.1)], 0.02, 2), 0.007, 6, "M_Steel")
    # cordless drill on its side
    dc = Vector((X0 + 0.42, 0.965, 0.84))
    da2 = rotY((0, 0, 1), 28)
    rcyl(mb, dc - da2 * 0.09, dc + da2 * 0.07, 0.034, 12, "M_Plastic_Yellow", 0.008)
    revolve(mb, dc + da2 * 0.07, da2, [(0.027, 0.0), (0.027, 0.012), (0.022, 0.04), (0.012, 0.055), (0.004, 0.058), (0.004, 0.1), (0.0, 0.1)], 10, "M_Plastic_Black",
            mats=["M_Plastic_Black"] * 4 + ["M_Steel"] * 2)
    dh = rotY((1, 0, 0), 28)
    robox(mb, dc - da2 * 0.045 + dh * 0.085, dh, (0, 1, 0), da2, 0.07, 0.024, 0.022, "M_Plastic_Yellow", 0.01)
    robox(mb, dc - da2 * 0.04 + dh * 0.175, dh, (0, 1, 0), da2, 0.028, 0.033, 0.048, "M_Plastic_Black", 0.008)
    mug(mb, (X0 + 0.55, 0.93, 0.55), "M_PaintedMetal_White", yaw=140)
    for i, m in enumerate(("M_Plastic_Red", "M_Plastic_Blue", "M_Plastic_Yellow")):
        spray_can(mb, (X0 + 0.15 + 0.07 * i, 0.93, -0.45 + 0.03 * i), m)
    bd = Vector((X0 + 0.45, 0.93, -0.05))
    revolve(mb, bd, (0, 1, 0), [(0.032, 0.0, "s"), (0.16, 0.0, "s"), (0.16, 0.026, "s"), (0.094, 0.026, "s"), (0.086, 0.052), (0.032, 0.052, "s"), (0.032, 0.0)], 20, "M_Steel")
    for k in range(5):
        a = k * 2 * math.pi / 5
        rcyl(mb, bd + Vector((0.058 * math.cos(a), 0.052, 0.058 * math.sin(a))), bd + Vector((0.058 * math.cos(a), 0.055, 0.058 * math.sin(a))), 0.007, 6, "M_Rubber", 0.0, caps=(False, True))
    drape(mb, (X0 + 0.33, 0.93, 0.25), 0.27, 0.24, "M_Fabric_Rag", 3, yaw=-12)
    # ---- under it: boxes, a bucket, cans
    carton(mb, X0 + 0.1, X0 + 0.52, 0.21, 0.5, -0.75, -0.33, yaw=4)
    carton(mb, X0 + 0.2, X0 + 0.58, 0.21, 0.43, -0.22, 0.14, open_top=True)
    carton(mb, X0 + 0.14, X0 + 0.46, 0.21, 0.39, 0.9, 1.3, yaw=-7)
    paint_can(mb, (X0 + 0.32, 0.21, 0.45), "M_PaintedMetal_White", 0.09, 0.2)
    paint_can(mb, (X0 + 0.3, 0.41, 0.46), "M_PaintedMetal_White", 0.075, 0.15)
    jug(mb, (X0 + 0.5, 0.21, 0.7), 0.14, 0.3, 0.3, "M_Plastic_Grey", yaw=80)
    # wall socket and the extension cord over the floor to the lift's power unit
    rbox(mb, X0, X0 + 0.035, 0.98, 1.12, 1.6, 1.72, "M_Plastic_White", 0.006, skip=("-x",))
    rbox(mb, X0 + 0.035, X0 + 0.065, 1.02, 1.08, 1.63, 1.69, "M_Plastic_Black", 0.006, skip=("-x",))
    r = 0.011
    tube(mb, [(X0 + 0.06, 1.05, 1.66), (X0 + 0.1, 1.04, 1.665), (X0 + 0.12, 0.9, 1.67), (X0 + 0.1, 0.3, 1.69), (X0 + 0.13, 0.06, 1.7), (X0 + 0.22, r, 1.72),
              (X0 + 0.6, r, 1.82), (-5.6, r, 1.9), (-4.8, r, 1.5), (-4.1, r, 1.75), (-3.4, r, 1.2), (-2.9, r, 0.65),
              (-2.78, r, 0.4), (-2.67, 0.15, 0.14), (-2.6, 0.42, 0.06), (-2.585, 0.45, 0.05)], r, 6, "M_Plastic_Orange")
    # a shop stool pushed half under
    sc = Vector((X0 + 1.02, 0.0, 0.52))
    rcyl(mb, sc + Vector((0, 0.56, 0)), sc + Vector((0, 0.62, 0)), 0.17, 16, "M_Leather_Black", 0.02)
    rcyl(mb, sc + Vector((0, 0.535, 0)), sc + Vector((0, 0.56, 0)), 0.1, 10, "M_Steel_Dark", 0.004, caps=(True, False))
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        d = Vector((math.cos(a), 0, math.sin(a)))
        tube(mb, [sc + d * 0.09 + Vector((0, 0.54, 0)), sc + d * 0.21 + Vector((0, 0.008, 0))], 0.012, 6, "M_Chrome")
    tube(mb, [sc + Vector((0.165 * math.cos(a), 0.2, 0.165 * math.sin(a))) for a in [math.pi / 4 + k * math.pi / 8 for k in range(17)]], 0.009, 6, "M_Chrome")
    build(mb)
    return {"pos": tuple(bulb), "kind": "spot", "fixture": "M_Emissive_Bulb", "dir": tuple(sh_axis)}


# ---------------------------------------------------------------- props
def tyre(mb, base, axis, R=0.33, r_in=0.215, w=0.22, seg=20, rim=None, ref=None):
    """A tyre round `axis`, centred on base: beads, bulged sidewalls, three grooves, a tread band with its own normal map.
    rim: a material for a steel wheel in it, face towards +axis."""
    a = w / 2
    half = [(r_in, a - 0.04), (r_in + 0.004, a - 0.014), (r_in + 0.03, a - 0.004), (R - 0.07, a + 0.006), (R - 0.028, a - 0.012), (R - 0.004, a - 0.04)]
    tread = []
    for g in (0.045, 0.0, -0.045):
        tread += [(R, g + 0.03), (R, g + 0.011), (R - 0.008, g + 0.006), (R - 0.008, g - 0.006), (R, g - 0.011)]
    tread += [(R, -0.075)]
    prof = [(r, -h) for r, h in half] + [(r, h) for r, h in reversed(tread)] + [(r, h) for r, h in reversed(half)] + [(r_in, -(a - 0.04))]
    # walk it so the surface faces out: bottom bead, out, up the tread, in, down the bore
    mats = []
    for k in range(len(prof) - 1):
        (r0, h0), (r1, h1) = prof[k], prof[k + 1]
        mats.append("M_Rubber_Tread" if min(r0, r1) > R - 0.009 and max(abs(h0), abs(h1)) < 0.08 else "M_Rubber")
    vs = [min(1.0, max(0.0, (h + 0.08) / 0.16)) for r, h in prof]
    revolve(mb, base, axis, prof, seg, "M_Rubber", mats=mats, uv=(30, vs), ref=ref)
    if rim:
        ax = Vector(axis).normalized()
        b = Vector(base)
        revolve(mb, b, ax, [(r_in + 0.004, a - 0.03), (r_in - 0.006, a - 0.036), (r_in - 0.02, a - 0.062), (0.165, a - 0.09), (0.08, a - 0.074), (0.062, a - 0.052),
                            (0.0, a - 0.052)], seg, rim)
        _, u, v = frame(ax)
        for k in range(5):
            t = k * 2 * math.pi / 5
            p = b + ax * (a - 0.082) + (u * math.cos(t) + v * math.sin(t)) * 0.115
            bolt(mb, p, ax, 0.011, 0.012, "M_Chrome")


def jack_stand(mb, x, z, yaw=0.0):
    c = Vector((x, 0.0, z))
    revolve(mb, c, (0, 1, 0), [(0.17, 0.0), (0.17, 0.012), (0.045, 0.24), (0.0, 0.24)], 4, "M_PaintedMetal_Red", smooth=False, ref=rotY((1, 0, 0), yaw + 45))
    ax, az = rotY((1, 0, 0), yaw), rotY((0, 0, 1), yaw)
    robox(mb, c + Vector((0, 0.31, 0)), ax, (0, 1, 0), az, 0.019, 0.08, 0.019, "M_Steel_Dark", 0.003, skip=("-y",))
    robox(mb, c + Vector((0, 0.397, 0)), ax, (0, 1, 0), az, 0.05, 0.008, 0.026, "M_Steel_Dark", 0.003)
    for s in (-1, 1):
        robox(mb, c + Vector((0, 0.416, 0)) + ax * (s * 0.043), ax, (0, 1, 0), az, 0.007, 0.012, 0.026, "M_Steel_Dark", 0.002, skip=("-y",))
    rcyl(mb, c + Vector((0, 0.2, 0)) + az * 0.03, c + Vector((0, 0.2, 0)) + az * 0.11, 0.006, 6, "M_Steel", 0.0)


def props():
    mb = MB("Set_Props")
    K = "M_PaintedMetal_Black"
    rr = random.Random(12)
    # ---- tyre stack left of the roller door, a wheel leaning on the wall, a wheel brace and two chocks
    for i in range(4):
        tyre(mb, (-2.85 + rr.uniform(-0.012, 0.012), 0.116 + i * 0.234, ROOM_Z1 - 0.55 + rr.uniform(-0.012, 0.012)), (0, 1, 0),
             ref=rotY((1, 0, 0), rr.uniform(0, 90)))
    tyre(mb, (-3.75, 0.35, ROOM_Z1 - 0.21), Vector((0.0, 0.25, -1.0)).normalized(), seg=24, rim="M_PaintedMetal_Charcoal")
    for a in (35, 125):
        d = rotY((1, 0, 0), a)
        rcyl(mb, Vector((-3.25, 0.018, 5.05)) - d * 0.2, Vector((-3.25, 0.018, 5.05)) + d * 0.2, 0.011, 6, "M_Steel_Dark", 0.002)
        for s in (-1, 1):
            rcyl(mb, Vector((-3.25, 0.018, 5.05)) + d * (s * 0.2), Vector((-3.25, 0.018, 5.05)) + d * (s * 0.235), 0.016, 6, "M_Steel_Dark", 0.003)
    for (cx, cz, yw) in ((-1.78, 4.98, 20), (-1.52, 5.22, 35)):
        ax, az = rotY((1, 0, 0), yw), rotY((0, 0, 1), yw)
        c = Vector((cx, 0, cz))
        prism(mb, [c - ax * 0.07 - az * 0.1, c - ax * 0.07 + az * 0.1, c - ax * 0.07 + az * 0.085 + Vector((0, 0.12, 0)), c - ax * 0.07 + az * 0.05 + Vector((0, 0.13, 0))],
              ax * 0.14, "M_Rubber", skip=(0,))
    # traffic cone
    cb = Vector((-1.2, 0, 4.6))
    rbox(mb, cb.x - 0.18, cb.x + 0.18, 0.0, 0.03, cb.z - 0.18, cb.z + 0.18, "M_Rubber", 0.008, skip=("-y",))
    revolve(mb, cb + Vector((0, 0.03, 0)), (0, 1, 0), [(0.15, 0.0), (0.14, 0.012), (0.112, 0.18), (0.088, 0.32), (0.034, 0.55), (0.03, 0.558, "s"), (0.02, 0.558)], 16,
            "M_Plastic_Orange", mats=["M_Plastic_Orange"] * 2 + ["M_PaintedMetal_White", "M_Plastic_Orange", "M_Plastic_Orange", "M_Rubber"])
    # ---- oil drain pan by the lift, with what was used on it
    op = Vector((2.75, 0.0, 2.6))
    revolve(mb, op, (0, 1, 0), [(0.27, 0.0), (0.3, 0.012), (0.32, 0.085), (0.326, 0.092, "s"), (0.31, 0.092, "s"), (0.292, 0.03), (0.0, 0.03)], 20, "M_Plastic_Black")
    revolve(mb, op, (0, 1, 0), [(0.3, 0.058), (0.0, 0.058)], 20, "M_Oil")
    revolve(mb, op + Vector((0.36, 0, -0.22)), (0, 1, 0), [(0.085, 0.0), (0.082, 0.01, "s"), (0.02, 0.085), (0.013, 0.17), (0.011, 0.17, "s"), (0.016, 0.09), (0.07, 0.012),
                                                             (0.07, 0.0)], 12, "M_Plastic_Orange")
    jug(mb, op + Vector((0.42, 0, 0.12)), 0.1, 0.2, 0.26, "M_Plastic_Grey", yaw=35)
    drape(mb, op + Vector((-0.02, 0, 0.47)), 0.26, 0.2, "M_Fabric_Rag", 21, yaw=40, amp=0.016)
    spanner(mb, op + Vector((-0.42, 0.006, 0.18)), rotY((0, 0, 1), 60), (0, 1, 0), 0.22)
    # ---- boltless rack in the back-left corner
    rx0, rx1, rz0, rz1 = X0 + 0.05, X0 + 1.85, ROOM_Z0 + 0.05, ROOM_Z0 + 0.55
    for x in (rx0, rx1 - 0.045):
        for z in (rz0, rz1 - 0.045):
            rbox(mb, x, x + 0.045, 0.0, 2.02, z, z + 0.045, "M_PaintedMetal_Blue", 0.005, skip=("-y",))
        for (ya, yb) in ((0.2, 1.0), (1.0, 1.8)):
            beam(mb, (x + 0.022, ya, rz0 + 0.045), (x + 0.022, yb, rz1 - 0.045), 0.004, 0.025, "M_PaintedMetal_Blue", up=(1, 0, 0))
    levels = (0.12, 0.62, 1.12, 1.62)
    for y in levels:
        for z in (rz0, rz1 - 0.03):
            rbox(mb, rx0 + 0.045, rx1 - 0.045, y - 0.05, y + 0.01, z + 0.004, z + 0.026, "M_PaintedMetal_Orange", 0.004, skip=("-x", "+x"))
        box(mb, rx0 + 0.045, rx1 - 0.045, y, y + 0.018, rz0 + 0.03, rz1 - 0.03, WP, skip=("-x", "+x", "-z", "+z"))
    for k, y in enumerate(levels):
        ys = y + 0.018
        x = rx0 + 0.08
        while x < rx1 - 0.34:
            wdt = rr.uniform(0.24, 0.42)
            hgt = rr.uniform(0.18, 0.36)
            pick = rr.random()
            if pick < 0.2:
                jug(mb, (x + 0.09, ys, rz0 + 0.24), 0.15, 0.3, 0.31, ("M_Plastic_Red", "M_Plastic_Blue", "M_Plastic_Grey")[rr.randrange(3)], yaw=rr.uniform(-8, 8))
                wdt = 0.2
            elif pick < 0.36:
                paint_can(mb, (x + 0.1, ys, rz0 + 0.2), "M_PaintedMetal_White")
                paint_can(mb, (x + 0.11, ys, rz0 + 0.39), "M_PaintedMetal_White", 0.07, 0.15)
                wdt = 0.22
            elif pick < 0.46 and k < 2:
                # a car battery
                rbox(mb, x, x + 0.26, ys, ys + 0.19, rz0 + 0.12, rz0 + 0.3, "M_Plastic_Black", 0.008, skip=("-y",))
                rbox(mb, x - 0.003, x + 0.263, ys + 0.15, ys + 0.165, rz0 + 0.117, rz0 + 0.303, "M_Plastic_Grey", 0.003, skip=("-y", "+y"))
                for bx, m in ((x + 0.05, "M_Plastic_Red"), (x + 0.21, "M_Plastic_Blue")):
                    rcyl(mb, (bx, ys + 0.19, rz0 + 0.17), (bx, ys + 0.212, rz0 + 0.17), 0.012, 8, m, 0.003, caps=(False, True))
                wdt = 0.28
            else:
                carton(mb, x, x + wdt, ys, ys + hgt, rz0 + 0.05, rz1 - 0.07, yaw=rr.uniform(-4, 4))
            x += wdt + 0.05
    # ---- air compressor against the back wall
    cxp, cz = -3.0, ROOM_Z0 + 0.45
    CB = "M_PaintedMetal_Blue"
    revolve(mb, (cxp - 0.42, 0.4, cz), (1, 0, 0), [(0.0, 0.0), (0.12, 0.012), (0.19, 0.045), (0.22, 0.1), (0.22, 0.74), (0.19, 0.795), (0.12, 0.828), (0.0, 0.84)], 18, CB)
    for x in (cxp - 0.31, cxp + 0.31):
        rcyl(mb, (x - 0.006, 0.4, cz), (x + 0.006, 0.4, cz), 0.2235, 18, CB, 0.002, caps=(False, False))
    for s in (-1, 1):
        rcyl(mb, (cxp - 0.28, 0.095, cz + s * 0.2), (cxp - 0.28, 0.095, cz + s * 0.26), 0.095, 14, "M_Rubber", 0.012)
        rcyl(mb, (cxp - 0.28, 0.095, cz + s * 0.268), (cxp - 0.28, 0.095, cz + s * 0.19), 0.045, 10, "M_Plastic_Grey", 0.003)
        beam(mb, (cxp - 0.28, 0.1, cz + s * 0.17), (cxp - 0.28, 0.27, cz + s * 0.12), 0.05, 0.012, K, up=(1, 0, 0))
        rbox(mb, cxp + 0.27, cxp + 0.33, 0.0, 0.26, cz + s * 0.13 - 0.02, cz + s * 0.13 + 0.02, K, 0.006, skip=("-y",))
    tube(mb, fillet([(cxp + 0.34, 0.5, cz - 0.14), (cxp + 0.62, 0.74, cz - 0.14), (cxp + 0.62, 0.74, cz + 0.14), (cxp + 0.34, 0.5, cz + 0.14)], 0.06, 3), 0.013, 8, K)
    rbox(mb, cxp - 0.26, cxp + 0.26, 0.61, 0.628, cz - 0.14, cz + 0.14, K, 0.005)
    rcyl(mb, (cxp + 0.0, 0.72, cz + 0.02), (cxp + 0.2, 0.72, cz + 0.02), 0.085, 14, "M_PaintedMetal_Grey", 0.01)
    for k in range(4):
        x = cxp + 0.03 + k * 0.035
        rcyl(mb, (x, 0.72, cz + 0.02), (x + 0.012, 0.72, cz + 0.02), 0.092, 14, "M_PaintedMetal_Grey", 0.003)
    rcyl(mb, (cxp + 0.2, 0.72, cz + 0.02), (cxp + 0.235, 0.72, cz + 0.02), 0.07, 12, K, 0.01, caps=(False, True))
    rbox(mb, cxp - 0.22, cxp - 0.07, 0.628, 0.74, cz - 0.06, cz + 0.08, "M_PaintedMetal_Grey", 0.012, skip=("-y",))
    for k in range(5):
        y = 0.75 + k * 0.024
        rbox(mb, cxp - 0.205, cxp - 0.085, y, y + 0.012, cz - 0.05, cz + 0.07, "M_Aluminium", 0.003)
    rbox(mb, cxp - 0.19, cxp - 0.1, 0.74, 0.87, cz - 0.035, cz + 0.055, "M_Aluminium", 0, skip=("-y", "+y"))
    rbox(mb, cxp - 0.2, cxp - 0.09, 0.87, 0.9, cz - 0.045, cz + 0.065, K, 0.006)
    pillow(mb, (cxp - 0.02, 0.72, cz - 0.11), (1, 0, 0), (0, 1, 0), (0, 0, 1), 0.2, 0.1, 0.02, K, r=0.02, k=1)
    tube(mb, fillet([(cxp - 0.14, 0.9, cz + 0.01), (cxp - 0.14, 0.95, cz + 0.01), (cxp - 0.34, 0.95, cz + 0.01), (cxp - 0.34, 0.6, cz + 0.01)], 0.04, 2), 0.007, 6, "M_Brass")
    gz = cz + 0.215
    rcyl(mb, (cxp + 0.08, 0.5, gz), (cxp + 0.08, 0.5, gz + 0.035), 0.042, 14, K, 0.004, caps=(False, True), capmat="M_PaintedMetal_White")
    robox(mb, (cxp + 0.088, 0.512, gz + 0.0375), (0.6, 0.8, 0), (-0.8, 0.6, 0), (0, 0, 1), 0.018, 0.0025, 0.0015, "M_Plastic_Red", 0)
    rcyl(mb, (cxp - 0.08, 0.5, gz), (cxp - 0.08, 0.5, gz + 0.045), 0.024, 10, "M_Plastic_Red", 0.004, caps=(False, True))
    rcyl(mb, (cxp - 0.2, 0.42, gz - 0.005), (cxp - 0.2, 0.42, gz + 0.05), 0.012, 8, "M_Brass", 0.002)
    tube(mb, [(cxp - 0.2, 0.42, gz + 0.05), (cxp - 0.34, 0.3, cz + 0.42), (cxp - 0.7, 0.011, cz + 0.62), (cxp - 0.9, 0.011, cz + 0.8), (cxp - 0.5, 0.011, cz + 0.98),
              (cxp + 0.15, 0.011, cz + 0.8)], 0.011, 6, "M_Plastic_Yellow")
    # ---- trolley jack and two stands behind the lift
    jx, jz = 1.2, -3.6
    JR = "M_PaintedMetal_Red"
    side = [(0.035, jz - 0.36), (0.035, jz + 0.3), (0.14, jz + 0.3), (0.175, jz + 0.05), (0.105, jz - 0.3), (0.07, jz - 0.36)]
    for s in (-1, 1):
        prism(mb, [(jx + s * 0.13 - 0.006, y, z) for y, z in side], (0.012, 0, 0), JR)
        rcyl(mb, (jx + s * 0.138, 0.04, jz - 0.31), (jx + s * 0.175, 0.04, jz - 0.31), 0.04, 12, "M_Steel_Dark", 0.004)
        caster(mb, (jx + s * 0.155, 0.085, jz + 0.25), 0.03, yaw=20 * s, simple=True)
        rbox(mb, min(jx + s * 0.124, jx + s * 0.19), max(jx + s * 0.124, jx + s * 0.19), 0.085, 0.097, jz + 0.2, jz + 0.3, JR, 0.003)
    box(mb, jx - 0.124, jx + 0.124, 0.04, 0.052, jz - 0.34, jz + 0.29, JR, skip=("-x", "+x"))
    beam(mb, (jx, 0.125, jz + 0.1), (jx, 0.185, jz - 0.3), 0.11, 0.045, JR, skip=(), r=0.008)
    revolve(mb, (jx, 0.2, jz - 0.31), (0, 1, 0), [(0.0, 0.0), (0.05, 0.0), (0.06, 0.012), (0.06, 0.03, "s"), (0.05, 0.03, "s"), (0.046, 0.018), (0.0, 0.018)], 14, "M_Steel_Dark")
    rcyl(mb, (jx, 0.1, jz + 0.04), (jx, 0.1, jz + 0.25), 0.045, 12, "M_Steel_Dark", 0.006)
    h0, h1 = Vector((jx, 0.13, jz + 0.27)), Vector((jx + 0.05, 0.85, jz + 0.95))
    hd = (h1 - h0).normalized()
    rcyl(mb, h0 - hd * 0.03, h0 + hd * 0.1, 0.027, 10, JR, 0.004)
    rcyl(mb, h0 + hd * 0.08, h1 - hd * 0.2, 0.015, 8, "M_Chrome", 0.0, caps=(False, False))
    rcyl(mb, h1 - hd * 0.2, h1, 0.019, 10, "M_Rubber", 0.005)
    jack_stand(mb, 0.5, -4.3, 15)
    jack_stand(mb, 0.92, -4.52, -30)
    # ---- creeper by the lift
    cx2, cz2, cyaw = -3.3, -2.1, 20
    ax, az = rotY((1, 0, 0), cyaw), rotY((0, 0, 1), cyaw)
    cc = Vector((cx2, 0, cz2))
    ring = [cc + ax * (sx * 0.23) + az * (sz * 0.5) + Vector((0, 0.085, 0)) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    loop = fillet(ring + ring[:2], 0.07, 3)[1:-1]
    tube(mb, loop + [loop[0]], 0.012, 6, JR)
    for sz in (-0.17, 0.17):
        rcyl(mb, cc + ax * (-0.23) + az * sz + Vector((0, 0.085, 0)), cc + ax * 0.23 + az * sz + Vector((0, 0.085, 0)), 0.01, 6, JR, 0.0, caps=(False, False))
    for k, zc in enumerate((-0.12, 0.2)):
        pillow(mb, cc + az * zc + Vector((0, 0.118, 0)), ax, (0, 1, 0), az, 0.2, 0.022, 0.15, "M_Leather_Black", r=0.02, k=2, bulge=0.006, sub=2)
    hdn = (Vector((0, 1, 0)) * 0.95 + az * 0.3).normalized()
    pillow(mb, cc + az * (-0.4) + Vector((0, 0.15, 0)), ax, hdn, ax.cross(hdn), 0.17, 0.03, 0.085, "M_Leather_Black", r=0.028, k=2, bulge=0.008, sub=2)
    for sx in (-1, 1):
        for sz in (-1, 0, 1):
            p = cc + ax * (sx * 0.2) + az * (sz * 0.44)
            caster(mb, (p.x, 0.074, p.z), 0.027, yaw=cyaw + 40 * sx + 25 * sz, simple=True)
    # ---- the sofa corner: worn leather two-seater, blanket, cushion, rug, a crate for a table
    sx0, sx1, sz0 = 2.6, 4.9, ROOM_Z0 + 0.04
    LS = "M_Leather_Sofa"
    mid = (sx0 + sx1) / 2
    ex, ey, ez = (1, 0, 0), (0, 1, 0), (0, 0, 1)
    for x in (sx0 + 0.1, sx1 - 0.1):
        for z in (sz0 + 0.09, sz0 + 0.76):
            revolve(mb, (x, 0.0, z), (0, 1, 0), [(0.0, 0.0), (0.02, 0.0), (0.032, 0.1)], 8, WD)
    pillow(mb, (mid, 0.21, sz0 + 0.43), ex, ey, ez, 1.15, 0.115, 0.42, LS, r=0.05, k=2)
    pillow(mb, (mid, 0.6, sz0 + 0.12), ex, ey, ez, 0.985, 0.33, 0.11, LS, r=0.07, k=2)
    for s in (-1, 1):
        pillow(mb, (mid + s * 1.065, 0.43, sz0 + 0.43), ex, ey, ez, 0.088, 0.235, 0.425, LS, r=0.085, k=3)
        pillow(mb, (mid + s * 0.49, 0.385, sz0 + 0.55), ex, ey, ez, 0.485, 0.07, 0.31, LS, r=0.045, k=2, bulge=0.022, sub=3)
        by, bz = Vector((0, 0.97, -0.24)).normalized(), Vector((0, 0.24, 0.97)).normalized()
        pillow(mb, (mid + s * 0.49, 0.67, sz0 + 0.29), ex, by, bz, 0.475, 0.21, 0.075, LS, r=0.06, k=2, bulge=0.03, sub=3)
    # a throw over the arm: follows the arm's round top, hangs longer outside
    axc, ar = mid + 1.065, 0.095
    rows = []
    for i in range(7):
        t = i / 6.0
        z = sz0 + 0.23 + 0.52 * t
        hem_in = 0.47 + 0.018 * math.sin(5.0 * t + 0.6)
        hem_out = 0.33 + 0.03 * math.sin(4.2 * t + 2.0)
        rip = 0.004 * math.sin(9.0 * t)
        row = [(axc - ar - rip, hem_in, z), (axc - ar, 0.58, z)]
        for k in range(1, 6):
            a = math.pi * (1 - k / 6.0)
            row.append((axc + (ar + rip * 0.5) * math.cos(a), 0.58 + ar * math.sin(a), z))
        row += [(axc + ar, 0.58, z), (axc + ar + rip, 0.46, z + 0.004), (axc + ar - rip, hem_out, z)]
        rows.append(row)
    loft(mb, rows, "M_Fabric_Blanket", away=(axc, 0.5, sz0 + 0.49), soft=True)
    cu = Vector((0.25, 0.9, 0.35)).normalized()
    cr = Vector((1, 0, 0)) - cu * cu.x
    cr.normalize()
    pillow(mb, (sx0 + 0.47, 0.64, sz0 + 0.42), cr, cu.cross(cr), cu, 0.2, 0.2, 0.06, "M_Fabric_Cushion", r=0.05, k=2, bulge=0.04, sub=3)
    rz0, rz1 = sz0 + 0.95, sz0 + 2.3
    quad(mb, (3.7, 0.012, (rz0 + rz1) / 2), (0, 1, 0), (0, 0, 1), 2.6, rz1 - rz0, "M_Fabric_Rug")
    box(mb, 2.4, 5.0, 0.0, 0.012, rz0, rz1, "M_Fabric_Rag", skip=("-y", "+y"))
    tx0, tx1, tz0, tz1, th = 3.3, 4.1, sz0 + 1.3, sz0 + 1.85, 0.45
    for x in (tx0, tx1 - 0.04):
        for z in (tz0, tz1 - 0.04):
            rbox(mb, x, x + 0.04, 0.012, th - 0.02, z, z + 0.04, WD, 0.004, skip=("-y", "+y"))
    for k in range(3):
        y = 0.07 + k * 0.125
        for z in (tz0 - 0.012, tz1):
            rbox(mb, tx0 - 0.006, tx1 + 0.006, y, y + 0.095, z, z + 0.012, WP, 0.003)
        for x in (tx0 - 0.012, tx1):
            rbox(mb, x, x + 0.012, y, y + 0.095, tz0, tz1, WP, 0.003, skip=("-z", "+z"))
    box(mb, tx0 + 0.005, tx1 - 0.005, 0.02, th - 0.03, tz0 + 0.005, tz1 - 0.005, WD, skip=("-y", "+y"))
    for k in range(5):
        z = tz0 - 0.02 + k * 0.119
        rbox(mb, tx0 - 0.02, tx1 + 0.02, th - 0.02, th, z, z + 0.113, WP, 0.004)
    mug(mb, (3.52, th, sz0 + 1.47), "M_PaintedMetal_Red", yaw=200)
    for k, (m, yw) in enumerate((("M_Plastic_Blue", 8), ("M_Paper", -6), ("M_Plastic_Orange", 14))):
        robox(mb, (3.84, th + 0.004 + 0.008 * k, sz0 + 1.6), rotY(ex, yw), ey, rotY(ez, yw), 0.105, 0.004, 0.145, m, 0.002, skip=("-y",) if k == 0 else ())
    robox(mb, (3.62, th + 0.009, sz0 + 1.72), rotY(ex, -35), ey, rotY(ez, -35), 0.024, 0.009, 0.085, "M_Plastic_Black", 0.006, skip=("-y",))
    # a target board over the sofa with two darts in it
    tb = Vector((3.75, 1.78, ROOM_Z0))
    revolve(mb, tb, (0, 0, 1), [(0.24, 0.0), (0.24, 0.028, "s"), (0.225, 0.034), (0.17, 0.034), (0.11, 0.034), (0.05, 0.034), (0.0, 0.034)], 24, K,
            mats=[K, K, "M_PaintedMetal_Cream", "M_Plastic_Red", "M_PaintedMetal_Cream", "M_Plastic_Red"])
    for (dx, dy) in ((0.03, 0.02), (-0.09, 0.07)):
        p = tb + Vector((dx, dy, 0.034))
        d = Vector((0.05 + dx, 0.2, 1)).normalized()
        cyl(mb, p, p + d * 0.09, 0.0035, 5, "M_Brass")
        for q in ((1, 0, 0), (0, 1, 0)):
            robox(mb, p + d * 0.115, q, Vector(q).cross(d), d, 0.014, 0.0008, 0.025, "M_Plastic_Yellow", 0)
    # ---- fridge in the corner, a cactus and a box on it
    fx0, fx1, fz0, fz1 = X1 - 0.62, X1 - 0.04, ROOM_Z0 + 0.04, ROOM_Z0 + 0.62
    FC = "M_PaintedMetal_Cream"
    fm_ = ((fx0 + fx1) / 2, (fz0 + fz1) / 2)
    pillow(mb, (fm_[0], 0.735, fm_[1]), ex, ey, ez, 0.29, 0.715, 0.29, FC, r=0.05, k=2)
    for yc, hh in ((1.215, 0.2), (0.515, 0.47)):
        pillow(mb, (fm_[0], yc, fz1 + 0.012), ex, ey, ez, 0.275, hh, 0.022, FC, r=0.02, k=2, skip=("-z",))
        hy0, hy1 = (yc - 0.12, yc + 0.12) if yc > 1 else (yc + 0.16, yc + 0.4)
        rcyl(mb, (fx0 + 0.07, hy0, fz1 + 0.07), (fx0 + 0.07, hy1, fz1 + 0.07), 0.011, 8, "M_Chrome", 0.003)
        for y in (hy0 + 0.025, hy1 - 0.025):
            cyl(mb, (fx0 + 0.07, y, fz1 + 0.03), (fx0 + 0.07, y, fz1 + 0.07), 0.007, 6, "M_Chrome", caps=False)
    for (mx, my, m) in ((0.3, 1.28, "M_Plastic_Red"), (0.38, 1.16, "M_Plastic_Yellow"), (0.24, 0.82, "M_Plastic_Blue"), (0.42, 0.7, "M_Plastic_Green")):
        rbox(mb, fx0 + mx, fx0 + mx + 0.035, my, my + 0.035, fz1 + 0.034, fz1 + 0.04, m, 0.002, skip=("-z",))
    for x in (fx0 + 0.05, fx1 - 0.05):
        for z in (fz0 + 0.05, fz1 - 0.05):
            rcyl(mb, (x, 0.0, z), (x, 0.03, z), 0.02, 8, "M_Rubber", 0.0, caps=(False, False))
    carton(mb, fx0 + 0.05, fx0 + 0.33, 1.45, 1.63, fz0 + 0.12, fz0 + 0.42, yaw=10)
    pot = Vector((fx1 - 0.14, 1.45, fz0 + 0.38))
    revolve(mb, pot, (0, 1, 0), [(0.0, 0.0), (0.04, 0.0), (0.055, 0.075), (0.06, 0.08), (0.06, 0.095, "s"), (0.05, 0.095, "s"), (0.05, 0.08), (0.0, 0.08)], 12, "M_Terracotta",
            mats=["M_Terracotta"] * 6 + ["M_Wood_Dark"])
    pillow(mb, pot + Vector((0, 0.17, 0)), ex, ey, ez, 0.034, 0.1, 0.034, "M_Plant", r=0.034, k=2)
    pillow(mb, pot + Vector((0.045, 0.17, 0)), ex, ey, ez, 0.018, 0.045, 0.018, "M_Plant", r=0.018, k=2)
    # ---- fire extinguisher on its bracket by the exit
    ex_, ez_ = X1 - 0.14, ROOM_Z1 - 0.45
    eb = Vector((ex_, 0.45, ez_))
    revolve(mb, eb, (0, 1, 0), [(0.0, 0.0), (0.078, 0.0), (0.088, 0.008), (0.09, 0.02), (0.09, 0.4), (0.084, 0.445), (0.058, 0.49), (0.03, 0.515), (0.03, 0.545),
                                (0.0, 0.545)], 16, "M_PaintedMetal_Red", mats=["M_Rubber"] * 2 + ["M_PaintedMetal_Red"] * 5 + ["M_Steel"] * 2)
    revolve(mb, eb, (0, 1, 0), [(0.0935, 0.17, "s"), (0.0935, 0.3, "s")], 16, "M_PaintedMetal_Cream")
    rbox(mb, ex_ - 0.025, ex_ + 0.025, 0.995, 1.04, ez_ - 0.03, ez_ + 0.03, K, 0.006, skip=("-y",))
    robox(mb, (ex_ - 0.05, 1.06, ez_), (1, 0.25, 0), (-0.25, 1, 0), (0, 0, 1), 0.075, 0.004, 0.012, "M_Steel", 0.002)
    robox(mb, (ex_ - 0.05, 1.025, ez_), (1, -0.12, 0), (0.12, 1, 0), (0, 0, 1), 0.07, 0.004, 0.012, "M_Steel", 0.002)
    rcyl(mb, (ex_, 1.015, ez_ + 0.03), (ex_, 1.015, ez_ + 0.045), 0.017, 10, "M_Steel", 0.003, caps=(False, True), capmat="M_PaintedMetal_White")
    tube(mb, fillet([(ex_ - 0.025, 1.01, ez_), (ex_ - 0.1, 1.0, ez_ + 0.04), (ex_ - 0.105, 0.72, ez_ + 0.06), (ex_ - 0.1, 0.62, ez_ + 0.06)], 0.04, 3), 0.011, 8, "M_Rubber")
    revolve(mb, (ex_ - 0.1, 0.62, ez_ + 0.06), (0, -1, 0), [(0.013, 0.0), (0.02, 0.07), (0.018, 0.075), (0.0, 0.075)], 8, "M_Plastic_Black")
    rbox(mb, X1 - 0.012, X1, 0.58, 0.98, ez_ - 0.035, ez_ + 0.035, "M_Steel_Dark", 0.003, skip=("+x",))
    rbox(mb, ex_ - 0.1, X1 - 0.012, 0.76, 0.8, ez_ - 0.1, ez_ - 0.094, "M_Steel_Dark", 0.0, skip=("+x",))
    rbox(mb, ex_ - 0.1, X1 - 0.012, 0.76, 0.8, ez_ + 0.094, ez_ + 0.1, "M_Steel_Dark", 0.0, skip=("+x",))
    rbox(mb, ex_ - 0.1, ex_ - 0.094, 0.76, 0.8, ez_ - 0.094, ez_ + 0.094, "M_Steel_Dark", 0.0, skip=("-z", "+z"))
    # a first-aid cabinet by the exit: green, a white cross
    rbox(mb, 6.2, 6.5, 1.45, 1.83, ROOM_Z1 - 0.11, ROOM_Z1, "M_Plastic_Green", 0.012, skip=("+z",))
    zc = ROOM_Z1 - 0.11
    box(mb, 6.325, 6.375, 1.56, 1.72, zc - 0.003, zc, "M_PaintedMetal_White", skip=("+z",))
    for xa, xb in ((6.27, 6.325), (6.375, 6.43)):
        box(mb, xa, xb, 1.615, 1.665, zc - 0.003, zc, "M_PaintedMetal_White", skip=("+z", "+x" if xa < 6.3 else "-x"))
    # ---- posters, 5 mm off the walls, three of them framed
    pw, ph = 0.62, 0.93
    third = 1.0 / 3.0
    for (c, nn, sc, uv, framed) in (((X0 + 0.005, 1.95, 3.55), (1, 0, 0), 1.0, (0.0, 0, third, 1), True),
                                    ((X0 + 0.005, 1.95, 4.5), (1, 0, 0), 1.0, (third, 0, 2 * third, 1), False),
                                    ((-4.6, 1.95, ROOM_Z1 - 0.005), (0, 0, -1), 1.0, (2 * third, 0, 1.0, 1), True),
                                    ((X1 - 0.005, 2.0, 5.1), (-1, 0, 0), 0.8, (third, 0, 2 * third, 1), True),
                                    ((5.6, 2.1, ROOM_Z0 + 0.005), (0, 0, 1), 1.0, (0.0, 0, third, 1), False)):
        quad(mb, c, nn, (0, 1, 0), pw * sc, ph * sc, "M_Poster", uv=uv)
        if framed:
            frame_rect(mb, Vector(c) - Vector(nn) * 0.005, nn, (0, 1, 0), pw * sc, ph * sc, 0.016, 0.014, K, 0.003)
    # ---- extension reel by the back wall
    rc = Vector((-1.2, 0.2, ROOM_Z0 + 0.22))
    for zf, sgn in ((-0.1, 1), (0.1, -1)):
        revolve(mb, rc + Vector((0, 0, zf)), (0, 0, sgn), [(0.0, 0.0), (0.185, 0.0), (0.19, 0.005), (0.19, 0.012), (0.185, 0.016), (0.0, 0.016)], 18, "M_Plastic_Red")
    revolve(mb, rc + Vector((0, 0, -0.084)), (0, 0, 1), [(0.12, 0.0), (0.135, 0.03), (0.128, 0.06), (0.138, 0.09), (0.13, 0.13), (0.125, 0.168)], 16, "M_Plastic_Orange")
    tube(mb, fillet([(rc.x - 0.16, 0.012, rc.z - 0.13), (rc.x, 0.2, rc.z - 0.13), (rc.x + 0.16, 0.012, rc.z - 0.13)], 0.03, 2), 0.01, 6, K)
    tube(mb, fillet([(rc.x - 0.16, 0.012, rc.z + 0.13), (rc.x, 0.2, rc.z + 0.13), (rc.x + 0.16, 0.012, rc.z + 0.13)], 0.03, 2), 0.01, 6, K)
    rcyl(mb, rc + Vector((0, 0, -0.14)), rc + Vector((0, 0, 0.14)), 0.012, 6, "M_Steel_Dark", 0.0)
    tube(mb, fillet([rc + Vector((0, 0, 0.116)), rc + Vector((0.1, 0.02, 0.15)), rc + Vector((0.1, 0.02, 0.2))], 0.015, 2), 0.007, 6, "M_Steel")
    # ---- front-left corner: a drum with rags over its rim, a fuel can, a bucket, a broom, a ladder on the side wall
    dr = Vector((-6.3, 0.0, 5.32))
    revolve(mb, dr, (0, 1, 0), [(0.0, 0.0), (0.275, 0.0), (0.285, 0.01), (0.285, 0.27), (0.297, 0.285), (0.297, 0.3), (0.285, 0.315), (0.285, 0.57), (0.297, 0.585),
                                (0.297, 0.6), (0.285, 0.615), (0.285, 0.865), (0.292, 0.875), (0.292, 0.885, "s"), (0.272, 0.885, "s"), (0.272, 0.86), (0.0, 0.86)],
            20, "M_PaintedMetal_Blue")
    rcyl(mb, dr + Vector((0.15, 0.86, 0.1)), dr + Vector((0.15, 0.875, 0.1)), 0.035, 10, "M_Steel", 0.003, caps=(False, True))
    rcyl(mb, dr + Vector((-0.17, 0.86, -0.08)), dr + Vector((-0.17, 0.872, -0.08)), 0.018, 8, "M_Steel", 0.003, caps=(False, True))
    drape(mb, dr + Vector((-0.05, 0.862, 0.13)), 0.3, 0.26, "M_Fabric_Rag", 9, yaw=25, amp=0.02)
    jug(mb, (-5.72, 0.0, 5.55), 0.17, 0.36, 0.44, "M_Plastic_Red", cap="M_Plastic_Yellow", yaw=75)
    bk = Vector((-5.15, 0.0, 5.62))
    revolve(mb, bk, (0, 1, 0), [(0.0, 0.0), (0.105, 0.0), (0.11, 0.006), (0.14, 0.27), (0.145, 0.275), (0.145, 0.283, "s"), (0.134, 0.283, "s"), (0.105, 0.012), (0.0, 0.012)],
            14, "M_Plastic_Black")
    tube(mb, [bk + Vector((0.143 * math.cos(t), 0.27 - 0.1 * math.sin(t), 0.06 * math.sin(t))) for t in np.linspace(0, math.pi, 9)], 0.004, 4, "M_Steel")
    b0, b1 = Vector((-6.86, 0.108, 4.52)), Vector((-6.955, 1.5, 4.42))
    cyl(mb, b0, b1, 0.013, 6, "M_Wood_Handle")
    bd2 = (b1 - b0).normalized()
    robox(mb, b0 - bd2 * 0.01, (0, 0, 1), bd2, Vector((0, 0, 1)).cross(bd2), 0.16, 0.022, 0.03, "M_Plastic_Red", 0.006)
    robox(mb, b0 - bd2 * 0.065, (0, 0, 1), bd2, Vector((0, 0, 1)).cross(bd2), 0.165, 0.035, 0.028, "M_Wood_Dark", 0, skip=("+y",))
    for z in (5.02, 5.42):
        beam(mb, (X0 + 0.58, 0.02, z), (X0 + 0.07, 2.15, z), 0.07, 0.025, "M_Aluminium", up=(0, 0, 1), skip=(), r=0.004)
        rbox(mb, X0 + 0.54, X0 + 0.63, 0.0, 0.03, z - 0.018, z + 0.018, "M_Rubber", 0.005, skip=("-y",))
    for k in range(7):
        t = 0.1 + k * 0.125
        p = Vector((X0 + 0.58, 0.02, 0)) + (Vector((X0 + 0.07, 2.15, 0)) - Vector((X0 + 0.58, 0.02, 0))) * t
        rbox(mb, p.x - 0.014, p.x + 0.014, p.y - 0.012, p.y + 0.012, 5.03, 5.41, "M_Aluminium", 0.004, skip=("-z", "+z"))
    # ---- new parts by the back wall: boxes, one open with an air filter in it, a silencer leaning
    carton(mb, -2.32, -1.82, 0.0, 0.34, ROOM_Z0 + 0.08, ROOM_Z0 + 0.5, yaw=3)
    carton(mb, -2.25, -1.87, 0.34, 0.6, ROOM_Z0 + 0.1, ROOM_Z0 + 0.46, yaw=-9)
    carton(mb, -1.72, -1.4, 0.0, 0.2, ROOM_Z0 + 0.5, ROOM_Z0 + 0.82, open_top=True, yaw=14)
    fc = Vector((-1.56, 0.03, ROOM_Z0 + 0.66))
    revolve(mb, fc, (0, 1, 0), [(0.05, 0.0), (0.105, 0.0), (0.108, 0.01), (0.108, 0.11), (0.105, 0.12, "s"), (0.05, 0.12, "s"), (0.05, 0.0)], 14, "M_Plastic_Yellow",
            mats=["M_Plastic_Black", "M_Plastic_Black", "M_Plastic_Yellow", "M_Plastic_Black", "M_Plastic_Black", "M_Plastic_Black"])
    m0, m1 = Vector((0.0, 0.03, ROOM_Z0 + 0.44)), Vector((0.12, 1.0, ROOM_Z0 + 0.13))
    md = (m1 - m0).normalized()
    mx = Vector((1, 0, 0))
    pillow(mb, (m0 + m1) / 2, mx, mx.cross(md) * -1, md, 0.11, 0.065, 0.27, "M_Galvanised", r=0.06, k=2)
    cyl(mb, m0, m0 + md * 0.26, 0.026, 8, "M_Steel_Dark")
    cyl(mb, m1 - md * 0.26, m1 + md * 0.1, 0.026, 8, "M_Steel_Dark")
    build(mb)
