
import math, random
import arena_lib as L
from arena_lib import MB, mk, offset_path, face_dir_deg
import sumo_lib as S
from sumo_lib import *
from sumo_arenas_a import new_meta

# ------------------------------------------------------------ 04 DONUT
def a04(nn, root, ctx):
    tag = "donut"
    N, RO, RI = 64, 23.9, 8.0
    meta = new_meta(nn, tag)
    mb = MB()
    for r0, r1, cs in ((RI, 12.0, ("a9c9e8", "8cbfe6")), (12.0, 18.0, ("ededeb", "f2f2ed")), (18.0, RO, ("a9c9e8", "8cbfe6"))):
        band_faces(mb, r0, r1, N, lambda i, cs=cs: cs[(i // 2) % 2])
    meta["road"].append(mb.build("ROAD_donut_floor", parent=root).name)

    mb = MB()
    for k in range(8):
        a = math.radians(22.5 + 45 * k)
        ux, uy = math.cos(a), math.sin(a)
        nx, ny, w = -uy, ux, 0.15
        r0, r1 = 9.5, 22.5
        mb.face([(r0 * ux + w * nx, r0 * uy + w * ny, 0.01), (r1 * ux + w * nx, r1 * uy + w * ny, 0.01),
                 (r1 * ux - w * nx, r1 * uy - w * ny, 0.01), (r0 * ux - w * nx, r0 * uy - w * ny, 0.01)], "58a6b8", hint=UP)
    band_faces(mb, 14.85, 15.15, N, lambda i: "58a6b8", z=0.01)
    meta["deco"].append(mb.build("DECO_donut_decals", parent=root).name)

    mb = MB()
    Po = circle(N, RO)
    rim_from(mb, Po, offset_loop(Po, 0.6), True)
    Pi = circle(N, RI, ccw=False)
    rim_from(mb, Pi, offset_loop(Pi, 0.6), True)
    meta["solid"].append(mb.build("SOLID_donut_rim", parent=root).name)

    for k, (x0, x1) in enumerate(((16.6, 17.6), (-17.6, -16.6)), 1):
        mb = MB()
        cbox(mb, x0, x1, -3.0, 3.0, 0, 1.0, "8cbfe6", top_color="ededeb", ch=0.15)
        nm = mb.build("SOLID_donut_wall_%d" % k, parent=root).name
        meta["solid"].append(nm)
        meta["obstacles"].append(nm)

    mb = MB()
    n = 32
    outer = [(23.8, -0.05), (23.8, -0.8), (20.0, -5), (17.0, -10), (15.0, -14)]
    inner = [(11.0, -0.05), (11.0, -0.8), (12.5, -5), (14.0, -10), (14.2, -14)]
    loft_out(mb, [ringz(circle(n, r), z) for r, z in outer], ["58a6b8", "8cbfe6", "3380bf", "58a6b8"])
    loft_out(mb, [ringz(circle(n, r), z) for r, z in inner], ["8cbfe6", "58a6b8", "3380bf", "8cbfe6"], inward=True)
    co, ci = circle(n, outer[-1][0]), circle(n, inner[-1][0])
    lo, li = circle(n, 23.8), circle(n, 8.0)
    for i in range(n):
        j = (i + 1) % n
        mb.face([(co[i][0], co[i][1], -14), (co[j][0], co[j][1], -14), (ci[j][0], ci[j][1], -14), (ci[i][0], ci[i][1], -14)], "1a2e4d", hint=(0, 0, -1))
        mb.face([(lo[i][0], lo[i][1], -0.06), (lo[j][0], lo[j][1], -0.06), (li[j][0], li[j][1], -0.06), (li[i][0], li[i][1], -0.06)], "3380bf", hint=(0, 0, -1))
    meta["island"].append(mb.build("DECO_donut_island", parent=root).name)

    th = theme(rock=["8cbfe6", "58a6b8", "3380bf"], top="ededeb", post="58a6b8", bar="8cbfe6", banner="f2f2ed",
               shirts=["d91f1f", "1f47b8", "f2f2ed", "f5cc1a", "4aa58e", "f2801a"], cloud=["f2f2ed", "ededeb"])
    meta["env"] += add_env(root, tag, RO, th, ctx["rnd"])

    for k in range(4):
        a = math.radians(22.5 + 90 * k)
        meta["brk"].append(make_brk(root, ctx, "cone", (20 * math.cos(a), 20 * math.sin(a), 0.0)))
    for (x, y, c) in ((0, 13, "1f47b8"), (0, -13, "d91f1f")):
        meta["brk"].append(make_brk(root, ctx, "barrel", (x, y, 0.0), c))
    for (x, y) in ((13, 0), (-13, 0)):
        meta["brk"].append(make_brk(root, ctx, "crate", (x, y, 0.0)))
    sp = 16 * math.cos(math.pi / 4)
    spawns = [(-sp, -sp, 0.3), (sp, -sp, 0.3), (-sp, sp, 0.3), (sp, sp, 0.3)]
    markers(root, nn, spawns)
    meta.update(spawns=spawns, hill=None, rmax=RO, top=1.0)
    return meta

# ------------------------------------------------------------ 05 TIERS
def a05(nn, root, ctx):
    tag = "tiers"
    meta = new_meta(nn, tag)
    mb = MB()
    for ix in range(10):
        for iy in range(10):
            x0, y0 = -20 + 4 * ix, -20 + 4 * iy
            mb.face([(x0, y0, 0), (x0 + 4, y0, 0), (x0 + 4, y0 + 4, 0), (x0, y0 + 4, 0)], ("eae6dc", "d9c79e")[(ix + iy) % 2], hint=UP)
    meta["road"].append(mb.build("ROAD_tiers_floor", parent=root).name)

    mb = MB()
    for ix in range(4):
        for iy in range(4):
            x0, y0 = -8 + 4 * ix, -8 + 4 * iy
            mb.face([(x0, y0, 2.5), (x0 + 4, y0, 2.5), (x0 + 4, y0 + 4, 2.5), (x0, y0 + 4, 2.5)], ("f0ece0", "eae6dc")[(ix + iy) % 2], hint=UP)
    meta["road"].append(mb.build("ROAD_tiers_deck", parent=root).name)

    prof = [(8.0, 2.5)]
    for rise, ang in ((0.17, 8), (1.08, 13), (1.08, 13), (0.17, 8)):
        prof.append((prof[-1][0] + rise / math.tan(math.radians(ang)), prof[-1][1] - rise))
    prof[-1] = (prof[-1][0], 0.0)
    uend = prof[-1][0]
    meta["ramp_end"] = uend
    mb = MB()
    cols = ["d9c79e", "eae6dc", "d9c79e", "eae6dc"]
    for k in range(4):
        for i in range(4):
            (ua, za), (ub, zb) = prof[i], prof[i + 1]
            q = [rot2((ua, -4.0), k), rot2((ub, -4.0), k), rot2((ub, 4.0), k), rot2((ua, 4.0), k)]
            mb.face([(q[0][0], q[0][1], za), (q[1][0], q[1][1], zb), (q[2][0], q[2][1], zb), (q[3][0], q[3][1], za)], cols[i], hint=UP)
    meta["road"].append(mb.build("ROAD_tiers_ramps", parent=root).name)

    mb = MB()
    for k in range(4):
        for side in (-1, 1):
            v = 4.0 * side
            poly = [(8.0, 0.0), (uend, 0.0)] + [prof[i] for i in range(len(prof) - 2, -1, -1)]
            pts = []
            for (u, z) in poly:
                x, y = rot2((u, v), k)
                pts.append((x, y, z))
            h = rot2((0, side), k)
            mb.face(pts, "9e9c94", hint=(h[0], h[1], 0))
    meta["solid"].append(mb.build("SOLID_tiers_ramp_sides", parent=root).name)

    mb = MB()
    for k in range(4):
        for (v0, v1) in ((-8.0, -4.0), (4.0, 8.0)):
            a, b = rot2((8.0, v0), k), rot2((8.0, v1), k)
            h = rot2((1, 0), k)
            mb.face([(a[0], a[1], 0), (b[0], b[1], 0), (b[0], b[1], 2.5), (a[0], a[1], 2.5)], "8d8478", hint=(h[0], h[1], 0))
    meta["solid"].append(mb.build("SOLID_tiers_deck_sides", parent=root).name)

    mb = MB()
    for k in range(4):
        for (v0, v1) in ((-8.0, -4.0), (4.0, 8.0)):
            P = [rot2((8.0, v0), k), rot2((8.0, v1), k)]
            rim_from(mb, P, offset_path(P, 0.6), False, z0=2.5)
        for (v0, v1) in ((-20.0, -4.5), (4.5, 20.0)):
            P = [rot2((20.0, v0), k), rot2((20.0, v1), k)]
            rim_from(mb, P, offset_path(P, 0.6), False, z0=0.0)
    meta["solid"].append(mb.build("SOLID_tiers_rim", parent=root).name)

    for k, (sx, sy) in enumerate(((-1, -1), (1, -1), (-1, 1), (1, 1)), 1):
        mb = MB()
        xa, xb = sorted((sx * 17.0, sx * 20.0))
        ya, yb = sorted((sy * 17.0, sy * 20.0))
        cbox(mb, xa, xb, ya, yb, 0, 1.2, "9e9c94", top_color="d9c79e", ch=0.2)
        nm = mb.build("SOLID_tiers_block_%d" % k, parent=root).name
        meta["solid"].append(nm)
        meta["obstacles"].append(nm)
        meta["flush_ok"].append(nm)

    mb = MB()
    band_faces(mb, 4.25, 4.75, 64, lambda i: GOLD, z=2.51)
    crown(mb, 0, 0, 2.51, 1.5)
    meta["deco"].append(mb.build("DECO_tiers_decals", parent=root).name)

    mb = MB()
    rr = lambda z, s=20.0: ringz(rect(s, s), z)
    loft_out(mb, [ringz(rect(20, 20), -0.05), ringz(rect(20, 20), -1.0), ringz(rect(16, 16), -5), ringz(rect(10, 10), -10), ringz(rect(5, 5), -14)],
             ["8d8478", "9e9c94", "8d8478", "6e4330"], cap_bottom="6e4330")
    mb.face(ringz(rect(20, 20), -0.06), "8d8478", hint=(0, 0, -1))
    meta["island"].append(mb.build("DECO_tiers_island", parent=root).name)

    th = theme(rock=["8d8478", "9e9c94", "6e4330"], top="d9c79e", post="9e9c94", bar="d9ad33", banner="a6402f",
               columns=["eae6dc", "d9c79e"], shirts=["a6402f", "d9ad33", "eae6dc", "1f66d9", "4aa58e", "f2f2ed"])
    meta["env"] += add_env(root, tag, 28.3, th, ctx["rnd"])

    for (x, y) in ((9, 17), (-9, 17), (9, -17), (-9, -17)):
        meta["brk"].append(make_brk(root, ctx, "cone", (x, y, 0.0)))
    for (x, y, c) in ((17, 9, "d91f1f"), (-17, 9, "1f47b8"), (17, -9, "f5cc1a"), (-17, -9, "1a8c40")):
        meta["brk"].append(make_brk(root, ctx, "barrel", (x, y, 0.0), c))
    spawns = [(-14, -14, 0.3), (14, -14, 0.3), (-14, 14, 0.3), (14, 14, 0.3)]
    markers(root, nn, spawns, hill=(0, 0, 2.5))
    meta.update(spawns=spawns, hill=(0, 0, 2.5), rmax=28.3, top=2.5)
    return meta

# ------------------------------------------------------------ 06 ISLANDS
RIS = 8.0
DEL = math.asin(3.5 / RIS)

def _dd(a, phi):
    return (a - phi + math.pi) % (2 * math.pi) - math.pi

def island_angles(dirs, n=64):
    ang = [2 * math.pi * i / n for i in range(n)]
    for ph in dirs:
        for s in (-1, 1):
            ang.append((ph + s * DEL) % (2 * math.pi))
    ang.sort()
    out = []
    for a in ang:
        if not out or a - out[-1] > 1e-6:
            out.append(a)
    if len(out) > 1 and out[-1] - out[0] > 2 * math.pi - 1e-6:
        out.pop()
    return out

def in_arc(a, dirs):
    return any(abs(_dd(a, ph)) <= DEL + 1e-6 for ph in dirs)

def a06(nn, root, ctx):
    tag = "islands"
    meta = new_meta(nn, tag)
    D = 30.0
    Rc = D / math.sqrt(3)
    C = {"A": (0.0, Rc), "B": (-D / 2, -Rc / 2), "C": (D / 2, -Rc / 2)}
    pairs = [("A", "B"), ("A", "C"), ("B", "C")]
    dirs = {k: [] for k in C}
    for a, b in pairs:
        dirs[a].append(math.atan2(C[b][1] - C[a][1], C[b][0] - C[a][0]))
        dirs[b].append(math.atan2(C[a][1] - C[b][1], C[a][0] - C[b][0]))
    angs = {k: island_angles(dirs[k]) for k in C}
    def rimpt(k, a, r=RIS):
        return (C[k][0] + r * math.cos(a), C[k][1] + r * math.sin(a))

    mb = MB()
    for k in C:
        al = angs[k]
        n = len(al)
        for i in range(n):
            a0, a1 = al[i], al[(i + 1) % n]
            p0i, p1i = rimpt(k, a0, 5.0), rimpt(k, a1, 5.0)
            p0o, p1o = rimpt(k, a0), rimpt(k, a1)
            c1 = "e6d3a8" if i % 2 == 0 else "f3e3a0"
            c2 = "f3e3a0" if i % 2 == 0 else "e6d3a8"
            mb.face([(C[k][0], C[k][1], 0), (p0i[0], p0i[1], 0), (p1i[0], p1i[1], 0)], c1, hint=UP)
            mb.face([(p0i[0], p0i[1], 0), (p0o[0], p0o[1], 0), (p1o[0], p1o[1], 0), (p1i[0], p1i[1], 0)], c2, hint=UP)
    meta["road"].append(mb.build("ROAD_islands_floor", parent=root).name)

    mb = MB()
    zr = lambda r: 0.3 * (1 - (r / 4.0) ** 2)
    radii = [0.0, 1.4, 2.6, 3.5, 4.0]
    ND = 32
    for k in C:
        cx, cy = C[k]
        for j in range(4):
            ra, rb = radii[j], radii[j + 1]
            for i in range(ND):
                a, b = 2 * math.pi * i / ND, 2 * math.pi * (i + 1) / ND
                pb = [(cx + rb * math.cos(b), cy + rb * math.sin(b), zr(rb)), (cx + rb * math.cos(a), cy + rb * math.sin(a), zr(rb))]
                if ra == 0:
                    mb.face([(cx, cy, zr(0)), pb[1], pb[0]], "8fc35a", hint=UP)
                else:
                    pa = [(cx + ra * math.cos(a), cy + ra * math.sin(a), zr(ra)), (cx + ra * math.cos(b), cy + ra * math.sin(b), zr(ra))]
                    mb.face([pa[0], pb[1], pb[0], pa[1]], "8fc35a" if j % 2 == 0 else "6ead4d", hint=UP)
    meta["road"].append(mb.build("ROAD_islands_domes", parent=root).name)

    mb = MB()
    for a, b in pairs:
        phi = math.atan2(C[b][1] - C[a][1], C[b][0] - C[a][0])
        L1 = sorted([(_dd(x, phi), x) for x in angs[a] if abs(_dd(x, phi)) <= DEL + 1e-6])
        L2 = sorted([(_dd(x, phi + math.pi), x) for x in angs[b] if abs(_dd(x, phi + math.pi)) <= DEL + 1e-6])
        P1 = [rimpt(a, x) for _, x in L1]
        P2 = [rimpt(b, x) for _, x in L2]
        poly = [P1[0]] + P2[::-1] + P1[::-1][:-1]
        mb.face([(x, y, 0.0) for x, y in poly], "9a5a3c", hint=UP)
    meta["road"].append(mb.build("ROAD_islands_bridges", parent=root).name)

    mb = MB()
    for a, b in pairs:
        dx, dy = C[b][0] - C[a][0], C[b][1] - C[a][1]
        ang = math.atan2(dy, dx)
        ux, uy = math.cos(ang), math.sin(ang)
        nx, ny = -uy, ux
        t = 9.0
        while t <= 21.01:
            cx, cy = C[a][0] + ux * t, C[a][1] + uy * t
            w, hw = 0.4, 3.35
            mb.face([(cx - ux * w + nx * hw, cy - uy * w + ny * hw, 0.01), (cx + ux * w + nx * hw, cy + uy * w + ny * hw, 0.01),
                     (cx + ux * w - nx * hw, cy + uy * w - ny * hw, 0.01), (cx - ux * w - nx * hw, cy - uy * w - ny * hw, 0.01)], "c66a3d", hint=UP)
            t += 1.5
    for k in C:
        al = angs[k]
        n = len(al)
        for i in range(n):
            if i % 2:
                continue
            a0, a1 = al[i], al[(i + 1) % n]
            if in_arc(a0, dirs[k]) and in_arc(a1, dirs[k]):
                continue
            q = [rimpt(k, a0, 6.2), rimpt(k, a1, 6.2), rimpt(k, a1, 6.5), rimpt(k, a0, 6.5)]
            mb.face([(x, y, 0.01) for x, y in q], "4aa58e", hint=UP)
    meta["deco"].append(mb.build("DECO_islands_decals", parent=root).name)

    mb = MB()
    for k in C:
        al = angs[k]
        P = [rimpt(k, a) for a in al]
        n = len(al)
        rim_from(mb, P, offset_loop(P, 0.6), True, skip=lambda i, k=k, al=al, n=n: in_arc(al[i], dirs[k]) and in_arc(al[(i + 1) % n], dirs[k]))
    meta["solid"].append(mb.build("SOLID_islands_rim", parent=root).name)

    mb = MB()
    for k in C:
        cx, cy = C[k]
        rings = [ringz(circle(12, r, cx, cy), z) for r, z in ((7.9, -0.05), (7.9, -0.8), (6.0, -4), (3.5, -9), (1.5, -14))]
        loft_out(mb, rings, ["9a5a3c", "6e4330", "8d8478", "6e4330"], cap_bottom="6e4330")
        mb.face(rings[0], "9a5a3c", hint=(0, 0, -1))
    for a, b in pairs:
        ang = math.atan2(C[b][1] - C[a][1], C[b][0] - C[a][0])
        mx, my = (C[a][0] + C[b][0]) / 2, (C[a][1] + C[b][1]) / 2
        obox(mb, mx, my, ang, 7.5, 3.3, -0.8, -0.02, "734d29")
    meta["island"].append(mb.build("DECO_islands_island", parent=root).name)

    th = theme(rock=["9a5a3c", "6e4330", "8d8478"], top="f3e3a0", post="4aa58e", bar="f2801a", banner="f6c9a8", palms=True, islet_z=-16.0,
               cloud=["f2f2ed", "ededeb"])
    meta["env"] += add_env(root, tag, 25.5, th, ctx["rnd"])

    A_, B_, C_ = C["A"], C["B"], C["C"]
    meta["brk"].append(make_brk(root, ctx, "crate", (A_[0] - 5.0, A_[1], 0.0)))
    meta["brk"].append(make_brk(root, ctx, "barrel", (A_[0] + 5.0, A_[1], 0.0), "1f66d9"))
    meta["brk"].append(make_brk(root, ctx, "barrier", (A_[0], A_[1] + 5.2, 0.0)))
    meta["brk"].append(make_brk(root, ctx, "cone", (B_[0] + 2.0, B_[1] + 2.5, 0.0)))
    meta["brk"].append(make_brk(root, ctx, "cone", (C_[0] - 2.0, C_[1] + 2.5, 0.0)))

    sp = []
    for (cx, cy) in (B_, C_):
        pass
    def sp_pt(c, deg):
        return (c[0] + 6.2 * math.cos(math.radians(deg)), c[1] + 6.2 * math.sin(math.radians(deg)), 0.3)
    spawns = [sp_pt(B_, 120), sp_pt(B_, 300), sp_pt(C_, 60), sp_pt(C_, 240)]
    markers(root, nn, spawns)
    meta.update(spawns=spawns, hill=None, rmax=25.5, top=0.3, centers=C, bridge_pairs=pairs)
    meta["centers"] = {k: list(v) for k, v in C.items()}
    return meta
