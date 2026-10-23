
import math, random
import arena_lib as L
from arena_lib import MB, mk, offset_path, face_dir_deg
import sumo_lib as S
from sumo_lib import *

HILL_R = 6.0    # King-of-the-hill ring radius (was 4.5); Unity reads it from MK_HILL scale.x

def new_meta(nn, tag):
    return dict(nn=nn, name=tag, road=[], solid=[], deco=[], rot=[], brk=[], env=[], island=[], obstacles=[], flush_ok=[])

# ------------------------------------------------------------ 01 DOHYO
def a01(nn, root, ctx):
    tag = "dohyo"
    N, R = 64, 20.5          # was 18
    q = R / 18.0
    RB = 16.0 * q            # sand / outer-band boundary
    meta = new_meta(nn, tag)
    mb = MB()
    band_faces(mb, 0, HILL_R, N, lambda i: "9a5a3c")
    band_faces(mb, HILL_R, RB, N, lambda i: "e6d3a8" if (i // 2) % 2 == 0 else "d8c68a")
    band_faces(mb, RB, R, N, lambda i: "9a5a3c")
    meta["road"].append(mb.build("ROAD_dohyo_floor", parent=root).name)

    mb = MB()
    band_faces(mb, HILL_R - 0.25, HILL_R + 0.25, N, lambda i: GOLD, z=0.01)
    crown(mb, 0, 0, 0.01, 2.0)
    band_faces(mb, RB - 0.25, RB + 0.25, N, lambda i: "d9a441" if i % 2 == 0 else "a6402f", z=0.01)
    meta["deco"].append(mb.build("DECO_dohyo_decals", parent=root).name)

    mb = MB()
    P = circle(N, R)
    rim_from(mb, P, offset_loop(P, 0.6), True)
    meta["solid"].append(mb.build("SOLID_dohyo_rim", parent=root).name)

    mb = MB()
    c16 = lambda r, z: ringz(circle(16, r), z)
    loft_out(mb, [c16(R - 0.1, -0.05), c16(R - 0.1, -0.8), c16(13 * q, -4), c16(8 * q, -9), c16(3 * q, -14), c16(0.8 * q, -17)],
             ["9a5a3c", "6e4330", "8d8478", "6e4330", "9a5a3c"], cap_bottom="6e4330")
    meta["island"].append(mb.build("DECO_dohyo_island", parent=root).name)

    th = theme(rock=["9a5a3c", "6e4330", "8d8478"], top="d8c68a", post="d91f1f", bar="1f1f24", banner="f2f2ed")
    meta["env"] += add_env(root, tag, R, th, ctx["rnd"])
    TH, RS = 45.0, 12.5
    spawns = ring_spawns(RS, TH, 0.3)
    markers(root, nn, spawns, hill=(0, 0, 0.0), hill_r=HILL_R)
    meta.update(spawns=spawns, hill=(0, 0, 0.0), hill_r=HILL_R, rmax=R, top=0.08, layout="ring", theta=TH, ring_r=RS, shifts=None)
    return meta

# ------------------------------------------------------------ 02 HEXAGON
# 8 spawns at 45 deg cannot clear 6 bumpers at 60 deg on one ring, so the bumpers move out to the rim:
# one per side, flush against the rim at the side midpoints (30 + 60k), and the spawn ring sits between hill and rim.
HX = dict(R=26.0, RS=17.0, TH=52.5, SH=[10, 10, -10, -10, 10, 10, 5, 5], BPHI=30.0)
HX["BR"] = HX["R"] * math.cos(math.radians(30)) - 1.0

def a02(nn, root, ctx):
    tag = "hexagon"
    R = HX["R"]
    q = R / 22.0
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

    # low hill: flat top grows with the ring (r = HILL_R + 0.5), same 3 ramp rings (13.8 / 10 / 6 deg), 0.6 m high
    top_r = HILL_R + 0.5
    prof = [(top_r, 0.6)]
    r = top_r
    for rise, ang in ((0.2, 13.8), (0.2, 10), (0.2, 6)):
        r += rise / math.tan(math.radians(ang))
        prof.append((r, prof[-1][1] - rise))
    NH = 48
    mb = MB()
    band_faces(mb, 0, top_r, NH, lambda i: "24204f", z=0.6)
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
    hp17 = circle(6, 17.0 * q)
    flat_strips(mb, hp17, offset_loop(hp17, 0.2), True, 0.01, lambda i: "ff2bd6", 2.0)
    for k in range(6):
        a = math.radians(30 + 60 * k)
        ux, uy = math.cos(a), math.sin(a)
        nx, ny = -uy, ux
        tip = (14.5 * q * ux, 14.5 * q * uy, 0.012)
        b1 = (16.4 * q * ux + 0.9 * nx, 16.4 * q * uy + 0.9 * ny, 0.012)
        b2 = (16.4 * q * ux - 0.9 * nx, 16.4 * q * uy - 0.9 * ny, 0.012)
        mb.face([tip, b1, b2], "ff2bd6", hint=UP)
    band_faces(mb, HILL_R - 0.25, HILL_R + 0.25, 48, lambda i: GOLD, z=0.61)
    crown(mb, 0, 0, 0.61, 2.0)
    meta["deco"].append(mb.build("DECO_hexagon_decals", parent=root).name)

    mb = MB()
    rim_from(mb, hexP, offset_loop(hexP, 0.6), True)
    meta["solid"].append(mb.build("SOLID_hexagon_rim", parent=root).name)

    for k in range(6):
        a = math.radians(60 * k + HX["BPHI"])
        mb = MB()
        cyl(mb, 1.0, 0, 1.5, 16, "ff2bd6", top_color="22e6ff", ch=0.15)
        nm = mb.build("SOLID_hexagon_bumper_%d" % (k + 1), loc=(HX["BR"] * math.cos(a), HX["BR"] * math.sin(a), 0.0), parent=root).name
        meta["solid"].append(nm)
        meta["obstacles"].append(nm)
        meta["flush_ok"].append(nm)

    mb = MB()
    c6 = lambda r, z: ringz(circle(6, r), z)
    loft_out(mb, [c6(R - 0.1, -0.05), c6(R - 0.1, -1.2), c6(14 * q, -6), c6(6 * q, -12), c6(1.5 * q, -15)],
             ["29292e", "4d4d52", "7a3cff", "29292e"], cap_bottom="14123a")
    meta["island"].append(mb.build("DECO_hexagon_island", parent=root).name)

    th = theme(rock=["29292e", "4d4d52", "7a3cff"], top="24204f", post="7a3cff", bar="22e6ff", banner="ff2bd6",
               shirts=["22e6ff", "ff2bd6", "7a3cff", "f2f2ed", "1a2e4d", "f5cc1a"], cloud=["5a4a7a", "24204f"])
    meta["env"] += add_env(root, tag, R, th, ctx["rnd"])
    spawns = ring_spawns(HX["RS"], HX["TH"], 0.3, HX["SH"])
    markers(root, nn, spawns, hill=(0, 0, 0.6), hill_r=HILL_R)
    meta.update(spawns=spawns, hill=(0, 0, 0.6), hill_r=HILL_R, rmax=R, top=1.5, layout="ring", theta=HX["TH"], ring_r=HX["RS"],
                shifts=HX["SH"], bumper_r=HX["BR"], bumper_phi=HX["BPHI"])
    return meta

# ------------------------------------------------------------ 03 CROSS
CR_C, CR_W, CR_S, CR_E, CR_F = 11.0, 6.5, 22.0, 28.0, 8.5   # was 10 / 5 / 20 / 26 / 7
CR_SW = 8.8                                                  # sweeper half length (was 8)
CR_DO, CR_DI, CR_A = 22.0, 13.3, 1.75                        # outer / inner spawn distance, lateral stagger

def cross_outline(c=CR_C, w=CR_W, s=CR_S, e=CR_E, f=CR_F):
    base = [(c, -w), (s, -w), (e, -f), (e, f), (s, w), (c, w), (c, c)]
    out = []
    for k in range(4):
        out += [rot2(p, k) for p in base]
    return out

def a03(nn, root, ctx):
    tag = "cross"
    meta = new_meta(nn, tag)
    c, w, s_, e, f = CR_C, CR_W, CR_S, CR_E, CR_F
    outline = cross_outline()
    mb = MB()
    ck = ["6f7f95", "4d4d52"]
    gx = [-c, -w, 0.0, w, c]     # grid lines meet the arm edges (no T-junctions)
    for ix in range(4):
        for iy in range(4):
            x0, x1, y0, y1 = gx[ix], gx[ix + 1], gx[iy], gx[iy + 1]
            mb.face([(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], ck[(ix + iy) % 2], hint=UP)
    for k in range(4):
        st = [rot2(p, k) for p in [(c, -w), (s_, -w), (s_, w), (c, w), (c, 0.0)]]   # (c,0) matches the centre grid
        fl = [rot2(p, k) for p in [(s_, -w), (e, -f), (e, f), (s_, w)]]
        mb.face([(x, y, 0) for x, y in st], "4d4d52", hint=UP)
        mb.face([(x, y, 0) for x, y in fl], "29292e", hint=UP)
    meta["road"].append(mb.build("ROAD_cross_floor", parent=root).name)

    mb = MB()
    flat_strips(mb, offset_loop(outline, 0.7), offset_loop(outline, 1.5), True, 0.01, lambda i: "f2c726" if i % 2 == 0 else "1f1f24", 1.0)
    band_faces(mb, CR_SW + 0.4, CR_SW + 0.8, 48, lambda i: "f2c726", z=0.01)
    meta["deco"].append(mb.build("DECO_cross_decals", parent=root).name)

    mb = MB()
    rim_from(mb, outline, offset_loop(outline, 0.6), True)
    meta["solid"].append(mb.build("SOLID_cross_rim", parent=root).name)

    # sweeper: 8 bar segments over the new length; exported resting on the diagonal (between the arms)
    mb = MB()
    seg = 2 * CR_SW / 8
    for k in range(8):
        bar_seg(mb, -CR_SW + seg * k, -CR_SW + seg * (k + 1), 0.6, 0.3, 1.3, 0.12, "f2c726" if k % 2 == 0 else "1f1f24", cap0=(k == 0), cap1=(k == 7))
    sw = mb.build("ROT_35_sweeper", loc=(0, 0, 0), parent=root)
    from mathutils import Matrix
    sw.data.transform(Matrix.Rotation(math.radians(45.0), 4, "Z"))
    sw.data.update()
    meta["rot"].append(sw.name)

    mb = MB()
    loft_out(mb, [ringz(scaled(outline, s), z) for s, z in ((0.98, -0.05), (0.98, -0.8), (0.72, -5), (0.45, -10), (0.22, -14))],
             ["4d4d52", "7a7f86", "29292e", "4d4d52"], cap_bottom="29292e")
    meta["island"].append(mb.build("DECO_cross_island", parent=root).name)

    RMAX = math.hypot(e, f)
    th = theme(rock=["7a7f86", "4d4d52", "29292e"], top="8b8f93", post="f2c726", bar="1f1f24", banner="f2c726",
               shirts=["f2c726", "f2801a", "f2f2ed", "1f66d9", "d91f1f", "1a8c40"], cloud=["8b8f93", "a6adb8"])
    meta["env"] += add_env(root, tag, RMAX, th, ctx["rnd"])

    for (x, y) in ((9.3, 9.3), (-9.3, 9.3), (-9.3, -9.3), (9.3, -9.3)):
        meta["brk"].append(make_brk(root, ctx, "cone", (x, y, 0.0)))
    for k, col in enumerate(("d91f1f", "f5cc1a", "1f47b8", "1a8c40")):
        x, y = rot2((26.5, 6.8), k)
        meta["brk"].append(make_brk(root, ctx, "barrel", (x, y, 0.0), col))
    for k in range(4):
        x, y = rot2((25.5, -6.0), k)
        meta["brk"].append(make_brk(root, ctx, "crate", (x, y, 0.0)))
    # 2 per arm, staggered either side of the arm axis, pattern 90-deg rotationally symmetric
    outer = [rot2((CR_DO, CR_A), k) for k in range(4)]     # +X, +Y, -X, -Y
    inner = [rot2((CR_DI, -CR_A), k) for k in range(4)]
    order = [outer[0], outer[2], outer[1], outer[3], inner[1], inner[3], inner[2], inner[0]]
    spawns = [(x, y, 0.3) for x, y in order]
    markers(root, nn, spawns)
    meta.update(spawns=spawns, hill=None, hill_r=None, rmax=RMAX, top=1.3, layout="cross", theta=0.0, sweeper_r=CR_SW,
                arm_pairs=[[1, 8], [3, 5], [2, 7], [4, 6]])
    return meta
