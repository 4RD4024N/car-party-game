# -*- coding: utf-8 -*-
# BAYRAK KAPMA map "Orman Kampi": the forest camp cut in two by a river gully. Parts for the code-built arena
# (CaptureTheFlagMode.CtfForestRiver.cs); the pines, tents, campfires, log piles, boulder and palisade stay the CtfForest* art.
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/CtfForestRiver.py
# Out: Assets/_Game/Art/Resources/Party/CtfForestRiver*.fbx, ArtSource/Maps/CtfForestRiver.blend,
#      ArtSource/Maps/_build/CtfForestRiver_report.json
# dims (X, Y, Z) = Unity (x, z, y). World heights, field top y = 0: gully shelf -3.0, channel bed -3.3, water -3.05 (5 cm below
# the shelf's lip, 25 cm deep), deck top +0.12.
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
import build_ctf_themes as C    # noqa: E402

A = F.A
K = C.K
b2, cyl, pprism, beam, octagon = F.b2, F.cyl, F.pprism, F.beam, F.octagon
J = C.J

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "CtfForestRiver.blend")
OUT_REPORT = os.path.join(HERE, "CtfForestRiver_report.json")

ROCKS = [K["rock1"], K["rock2"], K["rock3"], K["rock1"], K["stone_d"]]
MOSSY = (K["moss"], K["moss_l"])
RAMP_Z0, RAMP_Z1 = 11.5, 18.5    # the ramps' notches, on either side of z = 0
PEBBLE = "#8C806B"               # Gravel
SHINGLE, SHINGLE_D = "#A89F8C", "#8C8578"
WATER, WATER_D, WATER_L = "#79C3E8", "#58A6B8", "#BFEAFA"
LAMP = "#FFE27A"
RED, BLUE = "#D62828", "#2A5FA8"
SNOW = "#F4ECD8"
DARK = "#1F1D1C"
REED, REED_D = "#6FAE59", "#3A7A3A"


def in_notch(y, m=0.0):
    return RAMP_Z0 - m < abs(y) < RAMP_Z1 + m


# ====================================================================== bank: one half of the field (x 5 .. 70), z 0 = y -1
def bank(mb):
    j = J(211)
    ground = K["dirt_d"]
    grass = K["grass"]
    # The ground in rows round the two notches; no bottoms, no faces against the gully or the notches (their art hides them).
    b2(mb, 15, 70, -38, 38, 0, 0.95, ground, top=grass, skip=("-x", "-z"))
    b2(mb, 5, 15, RAMP_Z1, 38, 0, 0.95, ground, top=grass, skip=("-x", "+x", "-y", "-z"))
    b2(mb, 5, 15, -RAMP_Z0, RAMP_Z0, 0, 0.95, ground, top=grass, skip=("-x", "+x", "-y", "+y", "-z"))
    b2(mb, 5, 15, -38, -RAMP_Z1, 0, 0.95, ground, top=grass, skip=("-x", "+x", "+y", "-z"))
    st = C.Stack()
    for r in ([(15, -38), (70, -38), (70, 38), (15, 38)], [(5, RAMP_Z1), (15, RAMP_Z1), (15, 38), (5, 38)],
              [(5, -RAMP_Z0), (15, -RAMP_Z0), (15, RAMP_Z0), (5, RAMP_Z0)], [(5, -38), (15, -38), (15, -RAMP_Z1), (5, -RAMP_Z1)]):
        st.add([r], 0.95, fixed=True)
    gcols = [K["grass_d"], K["grass_l"], K["grass_dd"], K["grass_ll"], K["grass_m"]]
    lvl = [0]

    def zz(b, step=0.00015):
        lvl[0] += 1
        return b + step * (lvl[0] % 30)
    # Grass patches, none reaching into a notch or past the lip.
    k = 0
    while k < 26:
        x, y = j(7, 67), j(-35, 35)
        r = j(2.0, 6.0)
        if x - r * 1.2 < 15.5 and abs(y) + r * 1.2 > RAMP_Z0 - 0.5 and abs(y) - r * 1.2 < RAMP_Z1 + 0.5:
            continue
        pts = [(x + r * j(0.7, 1.15) * math.cos(a), y + r * j(0.6, 1.0) * math.sin(a)) for a in [2 * math.pi * i / 9 for i in range(9)]]
        e = 0.2 + 0.003 * k
        pts = [(min(70 - e, max(5 + e, px)), min(38 - e, max(e - 38, py))) for px, py in pts]
        C.stack_prism(st, mb, pts, zz(0.951), gcols[k % len(gcols)])
        k += 1

    # Worn paths: from the base to each of the three bridges and to the two ramps.
    def curve(pts, step=2.6):
        out = []
        for i in range(len(pts) - 1):
            a, b = pts[i], pts[i + 1]
            n = max(1, int(math.hypot(b[0] - a[0], b[1] - a[1]) / step))
            for t in range(n):
                f = t / n
                out.append((a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f + 0.5 * math.sin((a[0] + (b[0] - a[0]) * f) * 0.45)))
        out.append(pts[-1])
        return out
    paths = [(curve([(7.5, 0), (18, 0.5), (19, 9), (29, 9), (31, 0), (48, 0)]), 3.8)]
    for s in (-1, 1):
        paths.append((curve([(7.5, s * 25), (20, s * 28.5), (37, s * 28), (47, s * 14), (50, s * 5)]), 3.0))
        paths.append((curve([(15.6, s * 15), (31, s * 17), (40, s * 12), (48, s * 3)]), 3.0))
    for P, w in paths:
        C.strip(mb, P, w, zz(0.958), K["dirt_d"], wfn=lambda i: 1.0 + 0.12 * math.sin(i * 1.7), stack=st)
    for P, w in paths:
        C.strip(mb, P, w * 0.62, zz(0.963), K["dirt"], wfn=lambda i: 1.0 + 0.18 * math.sin(i * 2.3 + 1), stack=st)
    # The base clearing and its stone ring (the base stands at x = 56).
    cx = 56
    C.stack_prism(st, mb, octagon(cx, 0, 7.8, 28), zz(0.969), K["dirt_d"])
    C.stack_prism(st, mb, octagon(cx, 0, 7.0, 28), zz(0.972), K["dirt_p"])
    C.stack_prism(st, mb, octagon(cx, 0, 3.0, 20, 0.2), zz(0.975), K["dirt"])
    for k in range(22):
        a = 2 * math.pi * k / 22 + j(-0.05, 0.05)
        r = 7.35 + j(-0.15, 0.15)
        rs = j(0.42, 0.62)
        top = 1.0 if k == 0 else j(0.985, 1.0)
        col = [K["stone"], K["stone_l"], K["stone_d"], K["rock1"]][k % 4]
        C.stack_stone(st, mb, cx + r * math.cos(a), r * math.sin(a), top, rs, rs * 0.68, 6, col, topcol=F.shade(col, 1.08), rot=j(0, 1))
    # Stones and flowers about the place.
    n = 0
    while n < 26:
        x, y = j(6.5, 68), j(-36, 36)
        if (abs(x - 56) < 9 and abs(y) < 9) or (x < 16.5 and in_notch(y, 1.0)):
            continue
        rs = j(0.25, 0.7)
        col = [K["stone"], K["stone_d"], K["rock2"]][int(j(0, 2.99))]
        C.stack_stone(st, mb, x, y, j(0.97, 0.995), rs, rs * 0.6, 5, col, rot=j(0, 1))
        n += 1
    n = 0
    while n < 16:
        x, y = j(7, 68), j(-36, 36)
        if x < 17 and in_notch(y, 1.5):
            continue
        col = [K["flame_y"], K["canvas_w"], "#F0B8C0"][int(j(0, 2.99))]
        for _k in range(4):
            C.stack_prism(st, mb, octagon(x + j(-0.8, 0.8), y + j(-0.8, 0.8), 0.09, 5), zz(0.966), col)
        n += 1
    st.resolve()


# ====================================================================== gully, z 0 = y -3.30
GZ = 3.30


def gully(mb):
    j = J(223)
    ys = sorted(set([round(-29 + 58 * k / 36, 3) for k in range(37)] + [s * v for s in (-1, 1) for v in (RAMP_Z0, RAMP_Z1)]))
    # The bed in strips along the river: the channel, then a shingle slope up each side, then the shelf.
    prof = [(-5.0, -3.0), (-4.5, -3.0), (-2.0, -3.3), (2.0, -3.3), (4.5, -3.0), (5.0, -3.0)]
    cols = [SHINGLE, PEBBLE, PEBBLE, PEBBLE, SHINGLE]
    alt = [SHINGLE_D, K["stone_d"], "#8C7F6B", K["stone_d"], SHINGLE_D]
    for i in range(len(ys) - 1):
        for p in range(5):
            (x0, h0), (x1, h1) = prof[p], prof[p + 1]
            c = cols[p] if (i + p * 3) % 3 else alt[p]
            mb.face([(x0, ys[i], h0 + GZ), (x1, ys[i], h1 + GZ), (x1, ys[i + 1], h1 + GZ), (x0, ys[i + 1], h0 + GZ)], c, hint=(0, 0, 1))
    # The rock faces of both banks: a jittered sheet behind the shelf, its rows in strata, moss along the top. They stand a
    # hair inside the bank's collider at most 12 cm; none where a ramp's notch opens.
    rows = [-3.0, -2.15, -1.2, -0.45, 0.04]
    strata = [K["rock_d"], K["rock2"], K["rock1"], K["moss"]]
    for s in (-1, 1):
        off = {(iy, ir): j(0.0, 0.12) for iy in range(len(ys)) for ir in range(len(rows))}
        for i in range(len(ys) - 1):
            if in_notch((ys[i] + ys[i + 1]) / 2):
                continue
            for r in range(len(rows) - 1):
                a = (s * (5.0 - off[(i, r)]), ys[i], rows[r] + GZ)
                b = (s * (5.0 - off[(i + 1, r)]), ys[i + 1], rows[r] + GZ)
                c = (s * (5.0 - off[(i + 1, r + 1)]), ys[i + 1], rows[r + 1] + GZ)
                d = (s * (5.0 - off[(i, r + 1)]), ys[i], rows[r + 1] + GZ)
                col = strata[r] if (i + r) % 4 else strata[(r + 1) % 3]
                mb.face([a, b, c], col, hint=(-s, 0, 0))
                mb.face([a, c, d], col, hint=(-s, 0, 0))
        # Masonry where the bridges land, 28 cm proud.
        for y0, y1 in ((-7.0, 7.0), (21.0, 29.0), (-29.0, -21.0)):
            cy = y0
            while cy < y1 - 1e-6:
                ln = min(1.6, y1 - cy)
                for row, (z0, z1) in enumerate(((-3.0, -2.3), (-2.3, -1.6), (-1.6, -0.95))):
                    dy = 0.0 if row % 2 == 0 else 0.4
                    a0, a1 = max(y0, cy + dy), min(y1, cy + dy + ln)
                    if a1 - a0 < 0.05:
                        continue
                    xin = 4.72 + 0.012 * ((int(cy * 10) + row) % 4)
                    x0, x1 = (xin, 4.99) if s > 0 else (-4.99, -xin)
                    b2(mb, x0, x1, a0 + 0.015, a1 - 0.015, z0 + GZ + 0.012, z1 + GZ - 0.012,
                       [K["stone"], K["stone_l"], K["stone_d"]][(int(cy) + row) % 3], skip=("+x" if s > 0 else "-x", "-z"))
                cy += ln
        # Lip stones above the rock.
        n = 0
        while n < 34:
            y = j(-28.6, 28.6)
            if in_notch(y, 0.7) or abs(y) < 7.2 or 21.5 < abs(y):
                continue
            rs = j(0.12, 0.2)
            cyl(mb, s * (5.2 - rs), y, 3.1, 3.31 + 0.0025 * (n * 13 % 34), rs, rs * 0.6, 5, ROCKS[n % 5], rot=j(0, 1), bottom=False)
            n += 1
        # Reeds and pebbles on the shelf, ankle high.
        for k in range(26):
            y = j(-28, 28)
            if in_notch(y, 0.5) or abs(y) < 7.2 or 21.5 < abs(y) < 28.5:
                continue
            x = s * j(4.3, 4.85)
            z0 = GZ - 3.0 - 0.02  # the reeds root just under the shelf
            for q in range(4):
                a = q * 1.57 + j(0, 1)
                t = (x + 0.14 * math.cos(a), y + 0.14 * math.sin(a), z0 + j(0.4, 0.75))
                mb.face([(x + 0.05 * math.sin(a), y - 0.05 * math.cos(a), z0), (x - 0.05 * math.sin(a), y + 0.05 * math.cos(a), z0), t],
                        REED if q % 2 else REED_D, away=(x, y, z0 - 2))
    # Explicit corners of the box: 58 long, 10.4 wide, top at y = +0.10.
    for s in (-1, 1):
        cyl(mb, s * 5.05, 9.0 * s, 3.1, 3.40, 0.15, 0.09, 5, K["rock1"], bottom=False)


def water(mb):
    # 8.6 x 58 x 0.03: flat, its edges under the shingle at y -3.05; mottled bands, flecks of light a few mm above.
    j = J(229)
    nx, ny = 6, 18
    for i in range(nx):
        for k in range(ny):
            x0, x1 = -4.3 + 8.6 * i / nx, -4.3 + 8.6 * (i + 1) / nx
            y0, y1 = -29 + 58 * k / ny, -29 + 58 * (k + 1) / ny
            mid = i in (2, 3)
            col = WATER_D if ((i + k) % 4 == 0) != mid else WATER
            mb.face([(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], col, hint=(0, 0, 1))
    n = 40
    for k in range(n):
        y = -28.5 + 57 * (k + 0.5) / n
        x = j(-3.2, 3.2)
        ln, w = j(0.5, 1.4), j(0.05, 0.11)
        z = 0.006 + (0.024 if k == 0 else 0.018 * (k % 7) / 7)
        mb.face([(x - w, y - ln / 2, z), (x + w, y - ln / 2, z), (x + w * 0.5, y + ln / 2, z), (x - w * 0.5, y + ln / 2, z)], WATER_L, hint=(0, 0, 1))


# ====================================================================== bridges, z 0 = y -3.30, along Blender Y
def deck_h(y):
    return 0.12 if abs(y) <= 5 else 0.12 * (7 - abs(y)) / 2


def bridge(mb, W, wide):
    j = J(241 if wide else 251)
    hw = W / 2
    D = 3.3
    # Log stringers, their ends buried in the banks.
    stringers = [-4.4, -2.2, 0.0, 2.2, 4.4] if wide else [-1.6, 0.0, 1.6]
    for x in stringers:
        C.log(mb, (x, -6.98, D - 0.28), (x, 6.98, D - 0.28), 0.22, K["bark"], n=7, rot=j(0, 1), decal=False)
    # Bents standing in the river at Y = +-3.6: piles, a cap log, cross braces.
    piles = [-4.6, -1.55, 1.55, 4.6] if wide else [-1.9, 1.9]
    for y in (-3.6, 3.6):
        for x in piles:
            cyl(mb, x, y, 0.0, 2.45, 0.27, 0.24, 8, K["bark3"], rot=j(0, 1), bottom=True)
        b2(mb, -hw + 0.2, hw - 0.2, y - 0.17, y + 0.17, 2.42, 2.78, K["bark"], top=K["bark3"])
        for i in range(len(piles) - 1):
            x0, x1 = piles[i], piles[i + 1]
            ofs = 0.3 if i % 2 else 0.31
            beam(mb, (x0, y + ofs, 0.7), (x1, y + ofs, 2.1), 0.09, K["bark2"])
            beam(mb, (x1, y - ofs, 0.7), (x0, y - ofs, 2.1), 0.09, K["bark2"])
    # Planks across, on a slight hump that meets the banks at nothing.
    n = 28
    pal = [K["plank"], K["plank2"], K["plank3"], K["plank4"]]
    for i in range(n):
        y0, y1 = -7 + 14 * i / n + 0.012, -7 + 14 * (i + 1) / n - 0.012
        if i == 0:
            y0 = -7.0
        if i == n - 1:
            y1 = 7.0
        off = 0.004 * (i % 2)
        ha = hw if i % 5 == 0 else hw - j(0.0, 0.1)
        hb = hw if i % 5 == 2 else hw - j(0.0, 0.1)
        C.slab(mb, [(-ha, y0, D + deck_h(y0) + off), (hb, y0, D + deck_h(y0) + off), (hb, y1, D + deck_h(y1) + off), (-ha, y1, D + deck_h(y1) + off)],
               0.1, pal[int(j(0, 3.99))], under=K["plank_d"], sides=K["plank_d"])
    # Rails, inside the outer edge: posts every few metres, two log rails.
    rx = hw - 0.13
    for s in (-1, 1):
        ypost = [-6.6, -3.3, 0.0, 3.3, 6.6]
        for y in ypost:
            cyl(mb, s * rx, y, D + 0.02, D + 1.2, 0.12, 0.1, 7, K["bark_h"], top=K["log_end"], rot=j(0, 1), bottom=False)
        for z in (0.62, 1.02):
            C.log(mb, (s * rx, -6.8, D + z), (s * rx, 6.8, D + z), 0.075, K["bark2"], n=6, decal=False)
    if wide:
        # The gate at each end: two tall trunks, a beam, a little shingled roof, the team's pennant and two lanterns.
        for sy, team in ((-1, RED), (1, BLUE)):
            y = sy * 6.3
            for s in (-1, 1):
                cyl(mb, s * 5.75, y, D + 0.02, D + 4.9, 0.21, 0.17, 8, K["bark"], rot=j(0, 1), bottom=False)
                for z in (1.6, 3.1):  # rope bands
                    cyl(mb, s * 5.75, y, D + z, D + z + 0.14, 0.215, 0.205, 8, K["rope"], bottom=False)
            b2(mb, -6.0, 6.0, y - 0.22, y + 0.22, D + 4.75, D + 5.15, K["bark3"], top=K["bark"])
            # Shingled roof over the beam: two slopes, overhanging.
            for s in (-1, 1):
                w = 0.01 if s > 0 else 0.0  # the slabs overlap under the ridge: their end faces apart
                C.slab(mb, [(-5.9 - w, y + s * 0.62, D + 5.13), (5.9 + w, y + s * 0.62, D + 5.13), (5.9 + w, y, D + 5.59), (-5.9 - w, y, D + 5.59)], 0.05,
                       K["plank3"] if s < 0 else K["plank2"], under=K["plank_d"])
            cyl(mb, -6.0 + 0.1, y, D + 5.3, D + 5.6, 0.04, 0.0, 5, K["log_end"])
            # The pennant hanging from the beam, a board, painted, on both faces: well above a car.
            b2(mb, -1.6, 1.6, y - 0.05, y + 0.05, D + 4.1, D + 4.74, team, top=K["bark3"])
            pts = [(-1.6, D + 4.1), (0.0, D + 3.65), (1.6, D + 4.1)]
            for sd in (-1, 1):
                mb.face([(p[0], y + sd * 0.05, p[1]) for p in pts], team, hint=(0, sd, 0))
            mb.face([(pts[0][0], y - 0.05, pts[0][1]), (pts[1][0], y - 0.05, pts[1][1]), (pts[1][0], y + 0.05, pts[1][1]), (pts[0][0], y + 0.05, pts[0][1])], team, hint=(-0.3, 0, -1))
            mb.face([(pts[2][0], y - 0.05, pts[2][1]), (pts[1][0], y - 0.05, pts[1][1]), (pts[1][0], y + 0.05, pts[1][1]), (pts[2][0], y + 0.05, pts[2][1])], team, hint=(0.3, 0, -1))
            for s in (-1, 1):
                x = s * 4.3
                b2(mb, x - 0.012, x + 0.012, y - 0.012, y + 0.012, D + 3.95, D + 4.74, K["metal_dd"], skip=("+z", "-z"))
                b2(mb, x - 0.14, x + 0.14, y - 0.14, y + 0.14, D + 3.62, D + 3.92, LAMP)
                b2(mb, x - 0.18, x + 0.18, y - 0.18, y + 0.18, D + 3.92, D + 3.97, K["metal_dd"])
    else:
        # Two lantern poles, one at each end, on opposite rails; raw height 6.5 (y +3.2).
        for sy, sx in ((-1, 1), (1, -1)):
            x, y = sx * rx, sy * 5.0
            cyl(mb, x, y, D + 0.02, D + 3.2, 0.1, 0.07, 7, K["bark_h"], bottom=False)
            b2(mb, x - 0.03 if sx < 0 else x - 0.68, x + 0.68 if sx < 0 else x + 0.03, y - 0.03, y + 0.03, D + 2.88, D + 2.95, K["bark"])
            lx = x + (-sx) * 0.55
            b2(mb, lx - 0.01, lx + 0.01, y - 0.01, y + 0.01, D + 2.6, D + 2.88, K["metal_dd"], skip=("+z", "-z"))
            b2(mb, lx - 0.13, lx + 0.13, y - 0.13, y + 0.13, D + 2.32, D + 2.58, LAMP)
            b2(mb, lx - 0.17, lx + 0.17, y - 0.17, y + 0.17, D + 2.58, D + 2.62, K["metal_dd"])


def bridge_wide(mb):
    bridge(mb, 12.0, True)


def bridge_narrow(mb):
    bridge(mb, 5.0, False)


# ====================================================================== ramp: low end -Y, high end +Y; z 0 = y -3.12
def ramp(mb):
    # 8 x 10.03 x 3.27: a plank road down the notch, between faces of rock; stones along the rim.
    j = J(257)
    H = 3.0
    z_at = lambda y: 0.12 + H * (y + 5) / 10 + 0.01
    n = 22
    pal = [K["plank"], K["plank2"], K["plank3"], K["plank4"]]
    for i in range(n):
        y0, y1 = -5 + 10 * i / n + 0.01, -5 + 10 * (i + 1) / n - 0.01
        if i == 0:
            y0 = -5.0
        if i == n - 1:
            y1 = 5.0
        off = 0.004 * (i % 2)
        ha = 3.5 - j(0.02, 0.1)
        C.slab(mb, [(-ha, y0, z_at(y0) + off), (ha, y0, z_at(y0) + off), (ha, y1, z_at(y1) + off), (-ha, y1, z_at(y1) + off)], 0.12,
               pal[int(j(0, 3.99))], under=K["plank_d"], sides=K["plank_d"])
    # The rock sides of the cut, just behind the collider's edge.
    ys = [-5 + 10 * k / 7 for k in range(8)]
    rows = [0.0, 0.87, 1.67, 2.47, 3.16]
    strata = [K["rock_d"], K["rock2"], K["rock1"], K["moss"]]
    for s in (-1, 1):
        off = {(i, r): j(0.0, 0.1) for i in range(8) for r in range(5)}
        for i in range(7):
            for r in range(4):
                a = (s * (3.52 + off[(i, r)]), ys[i], rows[r])
                b = (s * (3.52 + off[(i + 1, r)]), ys[i + 1], rows[r])
                c = (s * (3.52 + off[(i + 1, r + 1)]), ys[i + 1], rows[r + 1])
                d = (s * (3.52 + off[(i, r + 1)]), ys[i], rows[r + 1])
                col = strata[r] if (i + r) % 4 else strata[(r + 1) % 3]
                mb.face([a, b, c], col, hint=(-s, 0, 0))
                mb.face([a, c, d], col, hint=(-s, 0, 0))
        for k in range(9):
            y = -4.6 + 9.2 * k / 8 + j(-0.2, 0.2)
            rs = 0.15 if k == 0 else j(0.1, 0.15)
            cyl(mb, s * (4.0 - rs), y, 3.02, 3.27 if k == 0 else 3.12 + j(0.05, 0.14), rs, rs * 0.6, 5, ROCKS[k % 5], rot=j(0, 1), bottom=False)


# ====================================================================== the gully's two ends
def boulders(mb, seed):
    C.rock(mb, 0.0, 0.0, 5.5, 4.66, 6.0, 0.0, seed, ROCKS, sub=3, p=4.0, amp=0.07, mossy=MOSSY, moss_t=0.65)
    C.rock(mb, -2.2, 1.4, 3.1, 2.8, 7.7, 0.0, seed + 2, ROCKS, sub=2, p=2.8, amp=0.14, mossy=MOSSY)
    C.rock(mb, 2.9, 1.6, 2.4, 2.5, 6.6, 0.0, seed + 4, ROCKS, sub=2, p=2.6, amp=0.14, mossy=MOSSY)
    # A small pine on top, and foot stones that close the box.
    x, y = 1.2, 2.2
    cyl(mb, x, y, 5.6, 6.8, 0.14, 0.1, 6, K["bark_h"], bottom=False)
    for z0, z1, r, col in ((6.3, 7.5, 0.95, K["pine"]), (7.0, 8.1, 0.72, K["pine_l"]), (7.6, 8.6, 0.5, K["pine_ll"])):
        cyl(mb, x, y, z0, z1, r, 0.0, 8, col, rot=z0, bottom=True, bcol=K["pine_d"])
    for s in (-1, 1):
        cyl(mb, s * 5.2, -2.0, 0.0, 1.3, 0.3, 0.2, 5, K["rock2"], bottom=False)


def falls(mb):
    # 11 x 9.52 x 8.6: a rock face at the gully's north end, -Y to the water; water comes over a log sill.
    boulders(mb, 31)
    yf = -4.72
    bands = [(-1.8, -1.0), (-1.0, -0.2), (-0.2, 0.6), (0.6, 1.8)]
    cols = [WATER, WATER_L, WATER_D, WATER]
    steps = [0.2, 1.4, 2.6, 3.8, 5.0, 6.05]
    for bi, (x0, x1) in enumerate(bands):
        for i in range(len(steps) - 1):
            c = cols[(bi + i) % 4]
            mb.face([(x0, yf, steps[i]), (x1, yf, steps[i]), (x1, yf, steps[i + 1]), (x0, yf, steps[i + 1])], c, hint=(0, -1, 0))
    C.log(mb, (-2.2, yf + 0.1, 6.15), (2.2, yf + 0.1, 6.15), 0.2, K["bark"], n=7, rot=0.4)
    # The closing plate at the back, hidden in the palisade.
    b2(mb, -1.0, 1.0, 4.6, 4.72, 0.0, 2.0, K["rock_d"], skip=("-z",))


def cave(mb):
    # 11 x 9.7 x 8.6: the same rock at the gully's south end, +Y to the water: the river goes in behind a log grating.
    boulders(mb, 47)
    yf = 4.72
    arch = [(-2.6, 0.2), (2.6, 0.2), (2.6, 2.1), (1.5, 3.1), (-1.5, 3.1), (-2.6, 2.1)]
    mb.face([(p[0], yf, p[1]) for p in arch], DARK, hint=(0, 1, 0))
    for k in range(7):
        x = -2.3 + 4.6 * k / 6
        top = 2.1 + (1.0 if abs(x) < 1.5 else 1.0 - (abs(x) - 1.5) * 0.9)
        C.log(mb, (x, yf + 0.06, 0.0), (x, yf + 0.06, top), 0.06, K["bark3"], n=5, decal=False)
    # A lintel of logs and the closing plate at the back.
    C.log(mb, (-2.95, yf + 0.04, 3.2), (2.95, yf + 0.04, 3.2), 0.1, K["bark"], n=6, rot=0.2)
    b2(mb, -1.0, 1.0, -4.84, -4.6, 0.0, 2.0, K["rock_d"], skip=("-z",))


# ====================================================================== small things that move, and the far ridge
def drift_log(mb):
    # 0.7 x 3.23 x 0.66: a log going down the river, a stub of a branch and a clump of moss on it.
    C.log(mb, (0, -1.6, 0.3), (0, 1.6, 0.3), 0.3, K["bark"], n=8, rot=0.2,
          barkfn=lambda i: [K["bark"], K["bark2"], K["moss"], K["bark_h"], K["bark"], K["bark3"], K["moss_l"], K["bark2"]][i % 8])
    C.log(mb, (0.15, 0.5, 0.4), (0.35, 0.9, 0.62), 0.05, K["bark2"], n=5, decal=False)


def bird(mb):
    # 1.4 x 0.6 x 0.3: a dark bird with its wings up.
    col, dk = "#2A2A2A", "#16223A"
    beam(mb, (0, -0.3, 0.12), (0, 0.3, 0.12), 0.1, col, h=0.08)
    for s in (-1, 1):
        C.slab(mb, [(0.02 * s, -0.1, 0.13), (s * 0.7, -0.05, 0.3), (s * 0.7, 0.08, 0.3), (0.02 * s, 0.14, 0.13)], 0.012, dk if s > 0 else col, under=col)
    b2(mb, -0.02, 0.02, -0.02, 0.02, 0.0, 0.08, dk, skip=("+z", "-z"))


def ridge(mb):
    # 220 x 30 x 60: a far mountain chain: forest below, bare rock, snow on the peaks. Open underneath.
    j = J(271)
    nx, ny = 16, 3
    hs = {}
    for i in range(nx + 1):
        t = i / nx
        crest = 14 + 38 * abs(math.sin(t * 7.3 + 0.5)) * (0.55 + 0.45 * math.sin(t * math.pi))
        for k in range(ny + 1):
            hs[(i, k)] = max(0.0, crest * ((0.0, 0.8, 1.0, 0.45)[k])) if k else 0.0
    hs[(8, 2)] = 60.0
    for i in range(nx):
        for k in range(ny):
            pts = [(-110 + 220 * (i + u) / nx, 15 - 30 * (k + v) / ny, hs[(i + u, k + v)]) for u, v in ((0, 0), (1, 0), (1, 1), (0, 1))]
            for tri in ((pts[0], pts[1], pts[2]), (pts[0], pts[2], pts[3])):
                z = sum(p[2] for p in tri) / 3
                col = SNOW if z > 40 else (K["rock2"] if z > 30 else (K["rock_d"] if z > 22 else (K["pine"] if int(j(0, 2)) else K["pine_d"])))
                mb.face(list(tri), col, hint=(0, -1, 0.4))


PARTS = [
    ("CtfForestRiverBank", bank, (65.0, 76.0, 1.0), 9000),
    ("CtfForestRiverGully", gully, (10.4, 58.0, 3.4), 9000),
    ("CtfForestRiverWater", water, (8.6, 58.0, 0.03), 800),
    ("CtfForestRiverBridgeWide", bridge_wide, (12.0, 14.0, 8.9), 5000),
    ("CtfForestRiverBridgeNarrow", bridge_narrow, (5.0, 14.0, 6.5), 3000),
    ("CtfForestRiverRamp", ramp, (8.0, 10.03, 3.27), 2000),
    ("CtfForestRiverFalls", falls, (11.0, 9.52, 8.6), 5000),
    ("CtfForestRiverCave", cave, (11.0, 9.7, 8.6), 5000),
    ("CtfForestRiverLog", drift_log, (0.7, 3.23, 0.66), 300),
    ("CtfForestRiverBird", bird, (1.4, 0.6, 0.3), 100),
    ("CtfForestRiverRidge", ridge, (220.0, 30.0, 60.0), 1000),
]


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
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "centre": [round(v, 3) for v in rc], "tris": tris,
                    "tris_ok": tris <= limits[key], "uv_in_cells": uv_ok})
        print("PART", key, "raw", [round(v, 3) for v in raw], "dims", dims, "c", [round(v, 2) for v in rc], "tris", tris, "uv", uv_ok, flush=True)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)


if __name__ == "__main__":
    main()
