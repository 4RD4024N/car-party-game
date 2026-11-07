
import math, random
import arena_lib as L
from arena_lib import MB, mk, offset_path, face_dir_deg
import sumo_lib as S
from sumo_lib import *
from sumo_arenas_a import new_meta, HILL_R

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
        # spoke is split where it crosses the 15 m ring line (14.85-15.15) so the two decals never stack (z-fight).
        # The ring is a 64-gon with a vertex on each spoke axis, so the cut follows its chords (u = R - |l| tan(d/2)).
        tq = math.tan(math.pi / N)
        def P(u, l):
            return (u * ux + l * nx, u * uy + l * ny, 0.01)
        mb.face([P(9.5, w), P(14.85 - w * tq, w), P(14.85, 0), P(14.85 - w * tq, -w), P(9.5, -w)], "58a6b8", hint=UP)
        for sg in (1, -1):
            mb.face([P(15.15, 0), P(15.15 - w * tq, sg * w), P(22.5, sg * w), P(22.5, 0)], "58a6b8", hint=UP)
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

    # cones sit in the angular gaps between spawns (49/131/229/311 deg)
    for a_deg in (49.0, 131.0, 229.0, 311.0):
        a = math.radians(a_deg)
        meta["brk"].append(make_brk(root, ctx, "cone", (20 * math.cos(a), 20 * math.sin(a), 0.0)))
    for (x, y, c) in ((0, 13, "1f47b8"), (0, -13, "d91f1f")):
        meta["brk"].append(make_brk(root, ctx, "barrel", (x, y, 0.0), c))
    for (x, y) in ((13, 0), (-13, 0)):
        meta["brk"].append(make_brk(root, ctx, "crate", (x, y, 0.0)))
    # 8 spawns on r=16; theta 22.5, the four next to the walls (0/180 deg) pushed 8 deg away from them
    TH, RS, SH = 22.5, 16.0, [8, 8, 0, 0, 0, 0, -8, -8]
    spawns = ring_spawns(RS, TH, 0.3, SH)
    markers(root, nn, spawns)
    meta.update(spawns=spawns, hill=None, hill_r=None, rmax=RO, top=1.0, layout="ring", theta=TH, ring_r=RS, shifts=SH)
    return meta

# ------------------------------------------------------------ 05 TIERS
TIERS_H = 23.0   # floor half size (was 20); ramps, deck and slopes keep their size

def a05(nn, root, ctx):
    tag = "tiers"
    H = TIERS_H
    tl = 2 * H / 10
    meta = new_meta(nn, tag)
    mb = MB()
    for ix in range(10):
        for iy in range(10):
            x0, y0 = -H + tl * ix, -H + tl * iy
            mb.face([(x0, y0, 0), (x0 + tl, y0, 0), (x0 + tl, y0 + tl, 0), (x0, y0 + tl, 0)], ("eae6dc", "d9c79e")[(ix + iy) % 2], hint=UP)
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
        for (v0, v1) in ((-H, -4.5), (4.5, H)):
            P = [rot2((H, v0), k), rot2((H, v1), k)]
            rim_from(mb, P, offset_path(P, 0.6), False, z0=0.0)
    meta["solid"].append(mb.build("SOLID_tiers_rim", parent=root).name)

    for k, (sx, sy) in enumerate(((-1, -1), (1, -1), (-1, 1), (1, 1)), 1):
        mb = MB()
        xa, xb = sorted((sx * (H - 3.0), sx * H))
        ya, yb = sorted((sy * (H - 3.0), sy * H))
        cbox(mb, xa, xb, ya, yb, 0, 1.2, "9e9c94", top_color="d9c79e", ch=0.2)
        nm = mb.build("SOLID_tiers_block_%d" % k, parent=root).name
        meta["solid"].append(nm)
        meta["obstacles"].append(nm)
        meta["flush_ok"].append(nm)

    mb = MB()
    band_faces(mb, HILL_R - 0.25, HILL_R + 0.25, 64, lambda i: GOLD, z=2.51)
    crown(mb, 0, 0, 2.51, 2.0)
    meta["deco"].append(mb.build("DECO_tiers_decals", parent=root).name)

    mb = MB()
    rr = lambda z, s=20.0: ringz(rect(s, s), z)
    q = H / 20.0
    loft_out(mb, [ringz(rect(H, H), -0.05), ringz(rect(H, H), -1.0), ringz(rect(16 * q, 16 * q), -5), ringz(rect(10 * q, 10 * q), -10), ringz(rect(5 * q, 5 * q), -14)],
             ["8d8478", "9e9c94", "8d8478", "6e4330"], cap_bottom="6e4330")
    mb.face(ringz(rect(H, H), -0.06), "8d8478", hint=(0, 0, -1))
    meta["island"].append(mb.build("DECO_tiers_island", parent=root).name)

    th = theme(rock=["8d8478", "9e9c94", "6e4330"], top="d9c79e", post="9e9c94", bar="d9ad33", banner="a6402f",
               columns=["eae6dc", "d9c79e"], shirts=["a6402f", "d9ad33", "eae6dc", "1f66d9", "4aa58e", "f2f2ed"])
    meta["env"] += add_env(root, tag, H * math.sqrt(2), th, ctx["rnd"])

    # props flank each ramp foot (beyond the ramp end, either side of the rim gap)
    for k in range(4):
        x, y = rot2((21.5, 6.0), k)
        meta["brk"].append(make_brk(root, ctx, "cone", (x, y, 0.0)))
    for k, c in enumerate(("d91f1f", "1f47b8", "f5cc1a", "1a8c40")):
        x, y = rot2((21.5, -6.0), k)
        meta["brk"].append(make_brk(root, ctx, "barrel", (x, y, 0.0), c))
    # ring r=19 on the lower floor; theta 22.5 keeps every spawn off the ramp axes and each one is
    # pushed 10 deg further toward its diagonal so the ramp foot stays >= 3.5 m away
    TH, RS, SH = 22.5, 19.0, [10, 10, 10, 10, -10, -10, -10, -10]
    spawns = ring_spawns(RS, TH, 0.3, SH)
    markers(root, nn, spawns, hill=(0, 0, 2.5), hill_r=HILL_R)
    meta.update(spawns=spawns, hill=(0, 0, 2.5), hill_r=HILL_R, rmax=H * math.sqrt(2), top=2.5, layout="ring", theta=TH, ring_r=RS, shifts=SH, half=H)
    return meta

# ------------------------------------------------------------ 06 ISLANDS
# 3 islets cannot hold point-symmetric spawn pairs (opposite of an islet is always a bridge), so the set
# is now 4 islets on the axes joined by 4 bridges. Bridge span (rim to rim) is kept at the old value.
RIS = 11.0
DEL = math.asin(3.5 / RIS)
OLD_RIS = 8.0
SPAN = 30.0 - 2 * OLD_RIS * math.cos(math.asin(3.5 / OLD_RIS))   # 15.62 m, unchanged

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
    D = SPAN + 2 * RIS * math.cos(DEL)
    Rc = D / math.sqrt(2)
    C = {"E": (Rc, 0.0), "N": (0.0, Rc), "W": (-Rc, 0.0), "S": (0.0, -Rc)}
    pairs = [("E", "N"), ("N", "W"), ("W", "S"), ("S", "E")]
    dirs = {k: [] for k in C}
    for a, b in pairs:
        dirs[a].append(math.atan2(C[b][1] - C[a][1], C[b][0] - C[a][0]))
        dirs[b].append(math.atan2(C[a][1] - C[b][1], C[a][0] - C[b][0]))
    angs = {k: island_angles(dirs[k]) for k in C}
    def rimpt(k, a, r=RIS):
        return (C[k][0] + r * math.cos(a), C[k][1] + r * math.sin(a))
    RIN = 5.0 * RIS / OLD_RIS

    mb = MB()
    for k in C:
        al = angs[k]
        n = len(al)
        for i in range(n):
            a0, a1 = al[i], al[(i + 1) % n]
            p0i, p1i = rimpt(k, a0, RIN), rimpt(k, a1, RIN)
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
    t0 = RIS * math.cos(DEL) + 1.81
    for a, b in pairs:
        dx, dy = C[b][0] - C[a][0], C[b][1] - C[a][1]
        ang = math.atan2(dy, dx)
        ux, uy = math.cos(ang), math.sin(ang)
        nx, ny = -uy, ux
        t = t0
        while t <= D - t0 + 0.01:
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
            q = [rimpt(k, a0, RIS - 1.8), rimpt(k, a1, RIS - 1.8), rimpt(k, a1, RIS - 1.5), rimpt(k, a0, RIS - 1.5)]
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
    q = RIS / OLD_RIS
    for k in C:
        cx, cy = C[k]
        rings = [ringz(circle(12, r, cx, cy), z) for r, z in ((RIS - 0.1, -0.05), (RIS - 0.1, -0.8), (6.0 * q, -4), (3.5 * q, -9), (1.5 * q, -14))]
        loft_out(mb, rings, ["9a5a3c", "6e4330", "8d8478", "6e4330"], cap_bottom="6e4330")
        mb.face(rings[0], "9a5a3c", hint=(0, 0, -1))
    for a, b in pairs:
        ang = math.atan2(C[b][1] - C[a][1], C[b][0] - C[a][0])
        mx, my = (C[a][0] + C[b][0]) / 2, (C[a][1] + C[b][1]) / 2
        obox(mb, mx, my, ang, SPAN / 2 - 0.3, 3.3, -0.8, -0.02, "734d29")
    meta["island"].append(mb.build("DECO_islands_island", parent=root).name)

    RMAX = Rc + RIS
    th = theme(rock=["9a5a3c", "6e4330", "8d8478"], top="f3e3a0", post="4aa58e", bar="f2801a", banner="f6c9a8", palms=True, islet_z=-16.0,
               cloud=["f2f2ed", "ededeb"])
    meta["env"] += add_env(root, tag, RMAX, th, ctx["rnd"])

    # one prop on the outer side of every islet, a cone on the inner side
    for k, (kind, col) in zip(("E", "N", "W", "S"), (("crate", None), ("barrel", "1f66d9"), ("barrier", None), ("barrel", "d91f1f"))):
        cx, cy = C[k]
        ux, uy = cx / Rc, cy / Rc
        loc = (cx + ux * 7.0, cy + uy * 7.0, 0.0)
        meta["brk"].append(make_brk(root, ctx, kind, loc, col) if col else make_brk(root, ctx, kind, loc))
        meta["brk"].append(make_brk(root, ctx, "cone", (cx - ux * 7.0, cy - uy * 7.0, 0.0)))

    # two cars per islet, either side of the dome (lateral +-6 m, 1 m toward the centre)
    def sp_pt(k, side):
        cx, cy = C[k]
        ux, uy = cx / Rc, cy / Rc
        px, py = -uy, ux
        return (cx - ux * 1.0 + px * side * 6.0, cy - uy * 1.0 + py * side * 6.0, 0.3)
    spawns = [sp_pt("E", 1), sp_pt("W", 1), sp_pt("N", 1), sp_pt("S", 1), sp_pt("E", -1), sp_pt("W", -1), sp_pt("N", -1), sp_pt("S", -1)]
    markers(root, nn, spawns)
    meta.update(spawns=spawns, hill=None, hill_r=None, rmax=RMAX, top=0.3, bridge_pairs=pairs, layout="islands", islet_r=RIS, bridge_span=SPAN)
    meta["centers"] = {k: list(v) for k, v in C.items()}
    return meta
