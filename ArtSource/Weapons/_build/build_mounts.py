
# Vehicle-mounted power-up devices (8 models): Mount_Gun, Mount_Rocket, Mount_Homing, Mount_Shield, Mount_Shockwave (roof, origin = base centre)
# and Mount_Oil, Mount_Mine, Mount_Nitro (rear, origin = middle of the front-bottom edge, they extend towards +Y).
# Vehicle front = Blender -Y. Run: blender --background --python build_mounts.py
import sys, math, json, os
import bpy
from mathutils import Vector
BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
sys.path.insert(0, BASE + r"\ArtSource\Weapons\_build")
import build_weapons as W
from build_weapons import Ax, lathe, annulus, prism_poly, fin
import arena_lib as L
from arena_lib import MB
OUT_BLEND = BASE + r"\ArtSource\Weapons\Mounts.blend"
C_ROCKET, C_HOMING, C_GUN, C_MINE = W.C_ROCKET, W.C_HOMING, W.C_GUN, W.C_MINE
C_OIL, C_SHOCK, C_NITRO, C_SHIELD = W.C_OIL, W.C_SHOCK, W.C_NITRO, W.C_SHIELD
METAL, GRAY, WHITE, BLACK = W.METAL, W.GRAY, W.WHITE, W.BLACK
SHOCK_L, SHIELD_L, OIL_HL = W.SHOCK_L, W.SHIELD_L, W.OIL_HL
Z = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))

def pedestal(mb, r, h, col=METAL, ring=GRAY):
    lathe(mb, Z, [(0, r), (h * 0.55, r), (h * 0.55, r + 0.02), (h * 0.75, r + 0.02), (h * 0.75, r), (h, r), (h, 0.0)], 12,
          [col, ring, ring, ring, col, col], cap_start=col)

def sphere_lathe(mb, c, r, nlat, nseg, cols):
    prof = []
    for k in range(nlat + 1):
        a = math.pi * k / nlat
        prof.append((-r * math.cos(a), r * math.sin(a)))      # bottom -> top
    lathe(mb, Ax(c, (0, 0, 1), (1, 0, 0)), prof, nseg, cols)

# ------------------------------------------------------------------ roof mounts
def mount_gun():
    mb = MB()
    pedestal(mb, 0.32, 0.10)
    lathe(mb, Z, [(0.10, 0.27), (0.38, 0.27), (0.44, 0.20), (0.44, 0.0)], 8, [C_GUN, C_GUN, GRAY], cap_end=GRAY)
    # barrel shroud + three barrels (muzzle towards -Y)
    fr = Ax((0, 0, 0.30), (0, -1, 0), (1, 0, 0))
    lathe(mb, fr, [(0.12, 0.0), (0.12, 0.17), (0.30, 0.17), (0.30, 0.0)], 12, [C_GUN, C_GUN, C_GUN])
    for dx in (-0.095, 0.0, 0.095):
        b = Ax((dx, 0, 0.30 + (0.05 if dx == 0 else -0.035)), (0, -1, 0), (1, 0, 0))
        lathe(mb, b, [(0.05, 0.05), (0.56, 0.05)], 6, GRAY, cap_end=METAL)
    # ammo boxes on both sides
    for sx in (-1, 1):
        x0, x1 = (0.20, 0.44) if sx > 0 else (-0.44, -0.20)
        mb.box(x0, x1, -0.12, 0.20, 0.12, 0.31, METAL, top=C_GUN)
    return mb

def launcher(mb, col, r, xs, zs, y_front=-0.46, y_back=0.30, cradle_y=(-0.16, 0.25), rk=0.66):
    pedestal(mb, 0.30, 0.10)
    mb.box(-0.30, 0.30, cradle_y[0], cradle_y[1], 0.10, zs[0] - r * 0.4, METAL, top=GRAY)
    ax = Ax((0, 0, 0), (0, -1, 0), (1, 0, 0))                     # t grows towards the front (-Y)
    tf, tb = -y_front, -y_back
    for x in xs:
        for z in zs:
            a = Ax((x, 0, z), ax.w, ax.u)
            lathe(mb, a, [(tb, 0.0), (tb, r), (tf, r), (tf, r * 0.76), (tf - 0.25, r * 0.76), (tf - 0.25, 0.0)], 8, [METAL, col, METAL, METAL, METAL])
            lathe(mb, a, [(tf - 0.23, r * rk), (tf - 0.12, r * rk)], 8, WHITE)
            lathe(mb, a, [(tf - 0.12, r * rk), (tf - 0.04, r * rk * 0.64), (tf + 0.03, 0.0)], 8, col)

def mount_rocket():
    mb = MB()
    launcher(mb, C_ROCKET, 0.105, (-0.125, 0.125), (0.31, 0.56))
    return mb

def mount_homing():
    mb = MB()
    launcher(mb, C_HOMING, 0.085, (-0.11, 0.11), (0.30, 0.47), y_back=0.28, cradle_y=(-0.16, 0.40), rk=0.56)
    # radar mast + dish (concave side facing forward/up) + whip antenna
    lathe(mb, Ax((0, 0.33, 0.28), (0, 0, 1), (1, 0, 0)), [(0.0, 0.03), (0.30, 0.03)], 6, METAL, cap_end=METAL)
    d = Ax((0, 0.33, 0.60), (0, -0.55, 0.83), (1, 0, 0))
    lathe(mb, d, [(0, 0), (0.035, 0.10), (0.060, 0.15), (0.070, 0.17), (0.070, 0.145), (0.045, 0.085), (0.015, 0)], 10, [C_HOMING, C_HOMING, C_HOMING, WHITE, WHITE, WHITE])
    lathe(mb, Ax((0.22, 0.38, 0.28), (0, 0, 1), (1, 0, 0)), [(0.0, 0.014), (0.40, 0.014)], 4, GRAY, rot=math.pi / 4, cap_end=C_HOMING)
    return mb

def mount_shield():
    mb = MB()
    pedestal(mb, 0.28, 0.10)
    lathe(mb, Z, [(0.10, 0.07), (0.30, 0.07), (0.30, 0.0)], 8, [GRAY], cap_end=METAL)
    sphere_lathe(mb, (0, 0, 0.46), 0.17, 8, 12, lambda k, i: SHIELD_L if k < 4 else C_SHIELD)
    c = Vector((0, 0, 0.46))
    ang = [(0.0, (1, 0, 0), 0.30, 0.265), (math.radians(62), (1, 0, 0), 0.255, 0.22), (math.radians(-62), (0, 1, 0), 0.21, 0.175)]
    for tilt, axis, ro, ri in ang:
        w = Vector((0, 0, 1))
        w.rotate(__import__("mathutils").Matrix.Rotation(tilt, 3, Vector(axis)))
        annulus(mb, Ax(c, w, (1, 0, 0) if axis != (1, 0, 0) else (0, 1, 0)), ro, ri, -0.018, 0.018, 20, C_SHIELD, SHIELD_L)
    return mb

def mount_shock():
    mb = MB()
    lathe(mb, Z, [(0, 0.28), (0.04, 0.28), (0.04, 0.30), (0.08, 0.30), (0.08, 0.28), (0.26, 0.28), (0.26, 0.31), (0.30, 0.31), (0.30, 0.0)], 12,
          [METAL, METAL, METAL, METAL, C_SHOCK, GRAY, GRAY, GRAY], cap_start=METAL, cap_end=METAL)
    lathe(mb, Z, [(0.30, 0.06), (0.46, 0.06)], 8, GRAY)
    sphere_lathe(mb, (0, 0, 0.56), 0.14, 8, 12, lambda k, i: SHOCK_L if k >= 4 else C_SHOCK)
    for sx in (-1, 1):
        # forked electrode: arm out of the body, two tines
        x0, x1 = (0.27, 0.46) if sx > 0 else (-0.46, -0.27)
        mb.box(x0, x1, -0.045, 0.045, 0.17, 0.25, METAL)
        for sy in (-1, 1):
            tx = sx * 0.425
            y0, y1 = (0.012, 0.075) if sy > 0 else (-0.075, -0.012)
            xa, xb = (tx - 0.035, tx + 0.035)
            mb.box(xa, xb, y0, y1, 0.25, 0.52, GRAY, bottom=False)
            tip = Ax((tx, (y0 + y1) / 2, 0.52), (0, 0, 1), (1, 0, 0))
            lathe(mb, tip, [(0.0, 0.04), (0.10, 0.0)], 4, C_SHOCK, rot=math.pi / 4)
    return mb

# ------------------------------------------------------------------ rear mounts (origin on the front-bottom edge, extend towards +Y)
def mount_oil():
    mb = MB()
    n = 12
    ax = Ax((0, 0.29, 0.33), (1, 0, 0), (0, 1, 0))
    rot = math.pi / 2 - math.pi / n          # a flat facet looks straight to +Y
    lathe(mb, ax, [(-0.45, 0.0), (-0.45, 0.22), (-0.42, 0.26), (0.42, 0.26), (0.45, 0.22), (0.45, 0.0)], n, [BLACK, C_OIL, C_OIL, C_OIL, BLACK], rot=rot)
    for x in (-0.22, 0.22):
        annulus(mb, ax, 0.285, 0.245, x - 0.035, x + 0.035, n, METAL, METAL) if False else None
        lathe(mb, Ax((x, 0.29, 0.33), (1, 0, 0), (0, 1, 0)), [(-0.035, 0.245), (-0.035, 0.30), (0.035, 0.30), (0.035, 0.245), (-0.035, 0.245)], n,
              [METAL, METAL, METAL, METAL], rot=rot)
    # drop emblem on the +Y facet (back face omitted, it is sunk 2 cm into the barrel)
    ap = 0.26 * math.cos(math.pi / n)
    dr = [(0.0, 0.17), (0.045, 0.085), (0.085, 0.015), (0.085, -0.045), (0.05, -0.095), (0.0, -0.11), (-0.05, -0.095), (-0.085, -0.045), (-0.085, 0.015), (-0.045, 0.085)]
    dax = Ax((0, 0.29 + ap, 0.33), (0, 1, 0), (-1, 0, 0))
    prism_poly(mb, dax, dr, -0.02, 0.04, OIL_HL, top=True, bottom=False)
    # tap pointing down
    lathe(mb, Ax((0.30, 0.29, 0.00), (0, 0, 1), (1, 0, 0)), [(0.0, 0.028), (0.04, 0.028), (0.04, 0.045), (0.14, 0.045), (0.14, 0.0)], 8, [GRAY, METAL, METAL, METAL], cap_start=BLACK)
    mb.box(0.275, 0.325, 0.20, 0.34, 0.145, 0.175, GRAY) if False else None
    return mb

def mount_mine():
    mb = MB()
    ax = Ax((0, 0, 0), (1, 0, 0), (0, 1, 0))          # poly in (y, z), extrusion along +X
    deck = [(0.0, 0.0), (0.80, 0.0), (0.80, 0.07), (0.0, 0.30)]
    rail = [(0.0, 0.0), (0.80, 0.0), (0.80, 0.14), (0.0, 0.37)]
    prism_poly(mb, ax, deck, -0.20, 0.20, METAL)
    for x0, x1 in ((-0.31, -0.20), (0.20, 0.31)):
        prism_poly(mb, ax, rail, x0, x1, C_MINE)
    th = math.atan2(0.30 - 0.07, 0.80)
    w = (0, math.sin(th), math.cos(th))
    for y in (0.27, 0.58):
        zs = 0.30 - (0.30 - 0.07) * y / 0.80
        o = Vector((0, y, zs)) - Vector(w) * 0.012
        a = Ax(o, w, (1, 0, 0))
        lathe(mb, a, [(0.0, 0.17), (0.022, 0.17), (0.038, 0.14), (0.045, 0.11), (0.045, 0.06), (0.058, 0.055), (0.07, 0.03), (0.075, 0.0)], 12,
              [METAL, METAL, METAL, GRAY, C_MINE, C_MINE, C_MINE])
        for k in range(5):
            ang = 2 * math.pi * k / 5 + 0.3
            sp = Ax(a.p(0.028, 0.125 * math.cos(ang), 0.125 * math.sin(ang)), w, (1, 0, 0))
            lathe(mb, sp, [(0.0, 0.026), (0.075, 0.0)], 5, GRAY)
    return mb

def mount_nitro():
    mb = MB()
    for sx in (-1, 1):
        a = Ax((sx * 0.22, 0.03, 0.21), (0, 1, 0), (1, 0, 0))
        prof = [(0.0, 0.0), (0.03, 0.12), (0.07, 0.18), (0.11, 0.20), (0.30, 0.20), (0.30, 0.21), (0.35, 0.21), (0.35, 0.20), (0.53, 0.20),
                (0.57, 0.15), (0.61, 0.08), (0.63, 0.08), (0.75, 0.14), (0.75, 0.115), (0.65, 0.06), (0.65, 0.0)]
        cols = [C_NITRO, C_NITRO, C_NITRO, C_NITRO, WHITE, WHITE, WHITE, C_NITRO, C_NITRO, METAL, METAL, GRAY, BLACK, BLACK, BLACK]
        lathe(mb, a, prof, 12, cols)
        # front valve cap
        lathe(mb, Ax((sx * 0.22, 0.03, 0.21), (0, 1, 0), (1, 0, 0)), [(-0.03, 0.0), (-0.03, 0.045), (0.0, 0.045)], 8, [METAL], cap_start=METAL)
    lathe(mb, Ax((-0.22, 0.23, 0.21), (1, 0, 0), (0, 1, 0)), [(0.0, 0.04), (0.44, 0.04)], 8, GRAY)
    return mb

def mount_emp():
    mb = MB()
    C_EMP, EMP_L = W.C_EMP, W.EMP_L
    pedestal(mb, 0.30, 0.10)
    lathe(mb, Z, [(0.10, 0.07), (0.30, 0.07), (0.30, 0.0)], 8, [GRAY], cap_start=GRAY, cap_end=METAL)
    mb.box(-0.09, 0.09, -0.02, 0.16, 0.30, 0.38, METAL)                     # swivel head
    tilt = math.radians(25)
    a = (0.0, -math.cos(tilt), math.sin(tilt))
    cpt = Vector((0, 0.0, 0.40))
    dish = Ax(cpt, a, (1, 0, 0))
    prof = [(-0.12, 0.06), (-0.10, 0.14), (-0.05, 0.23), (0.02, 0.30), (0.06, 0.31), (0.07, 0.285), (0.02, 0.235), (-0.03, 0.17), (-0.06, 0.09), (-0.07, 0.045)]
    lathe(mb, dish, prof, 16, [GRAY, GRAY, C_EMP, METAL, EMP_L, EMP_L, EMP_L, EMP_L, EMP_L], cap_start=GRAY, cap_end=EMP_L)
    lathe(mb, dish, [(-0.05, 0.028), (0.10, 0.028)], 8, METAL, cap_start=METAL, cap_end=METAL)          # feed arm
    sphere_lathe(mb, tuple(cpt + Vector(a) * 0.10), 0.085, 8, 12, lambda k, i: EMP_L if k >= 4 else C_EMP)
    for t0, ro, ri in ((0.035, 0.145, 0.12), (0.10, 0.16, 0.135), (0.165, 0.145, 0.12)):
        annulus(mb, dish, ro, ri, t0 - 0.01, t0 + 0.01, 16, C_EMP, EMP_L)
    mb.box(-0.18, 0.18, 0.17, 0.40, 0.10, 0.27, METAL)                      # power box at the back
    mb.box(-0.12, 0.12, 0.40, 0.43, 0.15, 0.22, GRAY)
    mb.box(-0.05, 0.05, 0.29 - 0.0, 0.34, 0.27, 0.30, C_EMP)
    return mb

MODELS = [("Mount_Gun", mount_gun), ("Mount_Rocket", mount_rocket), ("Mount_Homing", mount_homing), ("Mount_Shield", mount_shield),
          ("Mount_Shockwave", mount_shock), ("Mount_Oil", mount_oil), ("Mount_Mine", mount_mine), ("Mount_Nitro", mount_nitro), ("Mount_Emp", mount_emp)]

if __name__ == "__main__":
    L.new_scene()
    objs, INFO = [], {}
    for idx, (name, fn) in enumerate(MODELS):
        mb = fn()
        x = 4.0 * idx
        objs.append((mb.build("DECO_" + name, loc=(x, 0, 0)), x))
    bpy.context.view_layer.update()
    for ob, x in objs:
        vs = [v.co for v in ob.data.vertices]
        bb = [(min(c[i] for c in vs), max(c[i] for c in vs)) for i in range(3)]
        INFO[ob.name[5:]] = {"size_xyz": [round(b - a, 4) for a, b in bb], "bbox": [[round(a, 4), round(b, 4)] for a, b in bb],
                             "tris": sum(len(p.vertices) - 2 for p in ob.data.polygons), "scale": [round(c, 4) for c in ob.scale],
                             "origin": [round(c - (x if i == 0 else 0), 4) for i, c in enumerate(ob.location)]}
    new = L.finish(OUT_BLEND)
    for ob, x in objs:
        W.export_one(ob)
    INFO["_palette_new_cells"] = new
    json.dump(INFO, open(BASE + r"\ArtSource\Weapons\_build\mounts_info.json", "w", encoding="utf-8"))
    print("MOUNTS_INFO " + json.dumps(INFO))
