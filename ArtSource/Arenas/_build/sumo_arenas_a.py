
import math, random
import arena_lib as L
from arena_lib import MB, mk, offset_path, face_dir_deg
import sumo_lib as S
from sumo_lib import *

def new_meta(nn, tag):
    return dict(nn=nn, name=tag, road=[], solid=[], deco=[], rot=[], brk=[], env=[], island=[], obstacles=[], flush_ok=[])

# ------------------------------------------------------------ 01 DOHYO
def a01(nn, root, ctx):
    tag = "dohyo"
    N, R = 64, 18.0
    meta = new_meta(nn, tag)
    mb = MB()
    band_faces(mb, 0, 4.5, N, lambda i: "9a5a3c")
    band_faces(mb, 4.5, 16.0, N, lambda i: "e6d3a8" if (i // 2) % 2 == 0 else "d8c68a")
    band_faces(mb, 16.0, R, N, lambda i: "9a5a3c")
    meta["road"].append(mb.build("ROAD_dohyo_floor", parent=root).name)

    mb = MB()
    band_faces(mb, 4.25, 4.75, N, lambda i: GOLD, z=0.01)
    crown(mb, 0, 0, 0.01, 1.5)
    band_faces(mb, 15.75, 16.25, N, lambda i: "d9a441" if i % 2 == 0 else "a6402f", z=0.01)
    meta["deco"].append(mb.build("DECO_dohyo_decals", parent=root).name)

    mb = MB()
    P = circle(N, R)
    rim_from(mb, P, offset_loop(P, 0.6), True)
    meta["solid"].append(mb.build("SOLID_dohyo_rim", parent=root).name)

    mb = MB()
    c16 = lambda r, z: ringz(circle(16, r), z)
    loft_out(mb, [c16(17.9, -0.05), c16(17.9, -0.8), c16(13, -4), c16(8, -9), c16(3, -14), c16(0.8, -17)],
             ["9a5a3c", "6e4330", "8d8478", "6e4330", "9a5a3c"], cap_bottom="6e4330")
    meta["island"].append(mb.build("DECO_dohyo_island", parent=root).name)

    th = theme(rock=["9a5a3c", "6e4330", "8d8478"], top="d8c68a", post="d91f1f", bar="1f1f24", banner="f2f2ed")
    meta["env"] += add_env(root, tag, R, th, ctx["rnd"])
    sp = 11 * math.cos(math.pi / 4)
    spawns = [(sp, sp, 0.3), (-sp, sp, 0.3), (-sp, -sp, 0.3), (sp, -sp, 0.3)]
    markers(root, nn, spawns, hill=(0, 0, 0.0))
    meta.update(spawns=spawns, hill=(0, 0, 0.0), rmax=R, top=0.08)
    return meta

# ------------------------------------------------------------ 02 HEXAGON
def a02(nn, root, ctx):
    tag = "hexagon"
    R = 22.0
    meta = new_meta(nn, tag)
    hexP = circle(6, R)
    mb = MB()
    cols = ["14123a", "24204f"]
    for k in range(6):
        a, b = hexP[k], hexP[(k + 1) % 6]
        ia, ib = (a[0] * 0.55, a[1] * 0.55), (b[0] * 0.55, b[1] * 0.55)
        mb.face([(0, 0, 0), (ia[0], ia[1], 0), (ib[0], ib[1], 0)], cols[k % 2], hint=UP)
        mb.face([(ia[0], ia[1], 0), (a[0], a[1], 0), (b[0], b[1], 0), (ib[0], ib[1], 0)], cols[(k + 1) % 2], hint=UP)
    meta["road"].append(mb.build("ROAD_hexagon_floor", parent=root).name)

    # low hill: flat top r=5, 3 smooth ramp rings (14 / 10 / 6 deg), 0.6 m high
    prof = [(5.0, 0.6)]
    r = 5.0
    for rise, ang in ((0.2, 13.8), (0.2, 10), (0.2, 6)):
        r += rise / math.tan(math.radians(ang))
        prof.append((r, prof[-1][1] - rise))
    NH = 48
    mb = MB()
    band_faces(mb, 0, 5.0, NH, lambda i: "24204f", z=0.6)
    hc = ["22e6ff", "7a3cff", "5a4a7a"]
    for k in range(3):
        ra, za = prof[k]
        rb, zb = prof[k + 1]
        for i in range(NH):
            a, b = 2 * math.pi * i / NH, 2 * math.pi * (i + 1) / NH
            mb.face([(ra * math.cos(a), ra * math.sin(a), za), (rb * math.cos(a), rb * math.sin(a), zb),
                     (rb * math.cos(b), rb * math.sin(b), zb), (ra * math.cos(b), ra * math.sin(b), za)], hc[k], hint=UP)
    meta["road"].append(mb.build("ROAD_hexagon_hill", parent=root).name)
    meta["hill_base_r"] = prof[-1][0]

    mb = MB()
    flat_strips(mb, offset_loop(hexP, 1.4), offset_loop(hexP, 1.6), True, 0.01, lambda i: "22e6ff", 2.0)
    hp17 = circle(6, 17.0)
    flat_strips(mb, hp17, offset_loop(hp17, 0.2), True, 0.01, lambda i: "ff2bd6", 2.0)
    for k in range(6):
        a = math.radians(30 + 60 * k)
        ux, uy = math.cos(a), math.sin(a)
        nx, ny = -uy, ux
        tip = (14.5 * ux, 14.5 * uy, 0.012)
        b1 = (16.4 * ux + 0.9 * nx, 16.4 * uy + 0.9 * ny, 0.012)
        b2 = (16.4 * ux - 0.9 * nx, 16.4 * uy - 0.9 * ny, 0.012)
        mb.face([tip, b1, b2], "ff2bd6", hint=UP)
    band_faces(mb, 4.25, 4.75, 48, lambda i: GOLD, z=0.61)
    crown(mb, 0, 0, 0.61, 1.5)
    meta["deco"].append(mb.build("DECO_hexagon_decals", parent=root).name)

    mb = MB()
    rim_from(mb, hexP, offset_loop(hexP, 0.6), True)
    meta["solid"].append(mb.build("SOLID_hexagon_rim", parent=root).name)

    for k in range(6):
        a = math.radians(60 * k)
        mb = MB()
        cyl(mb, 1.0, 0, 1.5, 16, "ff2bd6", top_color="22e6ff", ch=0.15)
        nm = mb.build("SOLID_hexagon_bumper_%d" % (k + 1), loc=(13.8 * math.cos(a), 13.8 * math.sin(a), 0.0), parent=root).name
        meta["solid"].append(nm)
        meta["obstacles"].append(nm)

    mb = MB()
    c6 = lambda r, z: ringz(circle(6, r), z)
    loft_out(mb, [c6(21.9, -0.05), c6(21.9, -1.2), c6(14, -6), c6(6, -12), c6(1.5, -15)],
             ["29292e", "4d4d52", "7a3cff", "29292e"], cap_bottom="14123a")
    meta["island"].append(mb.build("DECO_hexagon_island", parent=root).name)

    th = theme(rock=["29292e", "4d4d52", "7a3cff"], top="24204f", post="7a3cff", bar="22e6ff", banner="ff2bd6",
               shirts=["22e6ff", "ff2bd6", "7a3cff", "f2f2ed", "1a2e4d", "f5cc1a"], cloud=["5a4a7a", "24204f"])
    meta["env"] += add_env(root, tag, R, th, ctx["rnd"])
    sx, sy = 13 * math.cos(math.radians(30)), 13 * math.sin(math.radians(30))
    spawns = [(-sx, -sy, 0.3), (sx, -sy, 0.3), (-sx, sy, 0.3), (sx, sy, 0.3)]
    markers(root, nn, spawns, hill=(0, 0, 0.6))
    meta.update(spawns=spawns, hill=(0, 0, 0.6), rmax=R, top=1.5)
    return meta

# ------------------------------------------------------------ 03 CROSS
def cross_outline():
    base = [(10, -5), (20, -5), (26, -7), (26, 7), (20, 5), (10, 5), (10, 10)]
    out = []
    for k in range(4):
        out += [rot2(p, k) for p in base]
    return out

def a03(nn, root, ctx):
    tag = "cross"
    meta = new_meta(nn, tag)
    outline = cross_outline()
    mb = MB()
    ck = ["6f7f95", "4d4d52"]
    for ix in range(4):
        for iy in range(4):
            x0, y0 = -10 + 5 * ix, -10 + 5 * iy
            mb.face([(x0, y0, 0), (x0 + 5, y0, 0), (x0 + 5, y0 + 5, 0), (x0, y0 + 5, 0)], ck[(ix + iy) % 2], hint=UP)
    for k in range(4):
        st = [rot2(p, k) for p in [(10, -5), (20, -5), (20, 5), (10, 5)]]
        fl = [rot2(p, k) for p in [(20, -5), (26, -7), (26, 7), (20, 5)]]
        mb.face([(x, y, 0) for x, y in st], "4d4d52", hint=UP)
        mb.face([(x, y, 0) for x, y in fl], "29292e", hint=UP)
    meta["road"].append(mb.build("ROAD_cross_floor", parent=root).name)

    mb = MB()
    flat_strips(mb, offset_loop(outline, 0.7), offset_loop(outline, 1.5), True, 0.01, lambda i: "f2c726" if i % 2 == 0 else "1f1f24", 1.0)
    band_faces(mb, 8.4, 8.8, 48, lambda i: "f2c726", z=0.01)
    meta["deco"].append(mb.build("DECO_cross_decals", parent=root).name)

    mb = MB()
    rim_from(mb, outline, offset_loop(outline, 0.6), True)
    meta["solid"].append(mb.build("SOLID_cross_rim", parent=root).name)

    mb = MB()
    for k in range(8):
        bar_seg(mb, -8 + 2 * k, -6 + 2 * k, 0.6, 0.3, 1.3, 0.12, "f2c726" if k % 2 == 0 else "1f1f24", cap0=(k == 0), cap1=(k == 7))
    meta["rot"].append(mb.build("ROT_35_sweeper", loc=(0, 0, 0), parent=root).name)

    mb = MB()
    loft_out(mb, [ringz(scaled(outline, s), z) for s, z in ((0.98, -0.05), (0.98, -0.8), (0.72, -5), (0.45, -10), (0.22, -14))],
             ["4d4d52", "7a7f86", "29292e", "4d4d52"], cap_bottom="29292e")
    meta["island"].append(mb.build("DECO_cross_island", parent=root).name)

    th = theme(rock=["7a7f86", "4d4d52", "29292e"], top="8b8f93", post="f2c726", bar="1f1f24", banner="f2c726",
               shirts=["f2c726", "f2801a", "f2f2ed", "1f66d9", "d91f1f", "1a8c40"], cloud=["8b8f93", "a6adb8"])
    meta["env"] += add_env(root, tag, 27.0, th, ctx["rnd"])

    for (x, y) in ((8.2, 8.2), (-8.2, 8.2), (-8.2, -8.2), (8.2, -8.2)):
        meta["brk"].append(make_brk(root, ctx, "cone", (x, y, 0.0)))
    for (x, y, c) in ((17, 3.4, "d91f1f"), (-17, -3.4, "1f47b8"), (-3.4, 17, "f5cc1a"), (3.4, -17, "1a8c40")):
        meta["brk"].append(make_brk(root, ctx, "barrel", (x, y, 0.0), c))
    for (x, y) in ((23, 3.5), (-23, -3.5), (-3.5, 23), (3.5, -23)):
        meta["brk"].append(make_brk(root, ctx, "crate", (x, y, 0.0)))
    spawns = [(14, 0, 0.3), (0, 14, 0.3), (-14, 0, 0.3), (0, -14, 0.3)]
    markers(root, nn, spawns)
    meta.update(spawns=spawns, hill=None, rmax=27.0, top=1.3)
    return meta
