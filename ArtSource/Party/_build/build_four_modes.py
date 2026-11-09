# -*- coding: utf-8 -*-
# build_four_modes.py - PARK USTASI / DEMOLITION DERBY / KRAL ARABASI / MAYIN TARLASI parcalari (33 FBX)
# Calistir: blender -b --factory-startup --python ArtSource/Party/_build/build_four_modes.py
# Cikti: Assets/_Game/Art/Resources/Party/<Anahtar>.fbx, ArtSource/Party/FourModes.blend,
#        ArtSource/Renders/modes_<Anahtar>.png, ArtSource/Party/_build/four_modes_report.json
# build_traffic.py ve build_hideouts.py'deki yardimcilari kullanir (palet doluysa en yakin mevcut renge dusme dahil).
# Sadece bazi parcalar: FM_KEYS=DerbyStand,KingWall (virgulle). Bu durumda FourModes.blend yazilmaz, renders atlanir
# (FM_RENDERS=1 ile acilir), rapor ilgili anahtarlar icin guncellenir.
# Z-fighting: es-duzlemli ust uste binen yuz kalmaz (ArtSource/ZFix3/_build/zscan_fbx.py ile 0 cift).
import bpy, math, os, sys, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_traffic as T
import build_hideouts as H

A = T.A
b2 = T.b2
OUT_BLEND = os.path.join(T.BASE, "ArtSource", "Party", "FourModes.blend")
OUT_REPORT = os.path.join(HERE, "four_modes_report.json")

K = {
    "asph": "#8E9094", "asph_d": "#7C7E82", "asph_l": "#A2A4A8", "oil": "#6E7074", "conc": "#B0AFA8", "conc_l": "#C8C7C0",
    "conc_d": "#8E8D86", "hz_y": "#F2C230", "hz_k": "#2B2B2B", "white": "#EFEFEA", "cream": "#F0E6D0", "gray_d": "#5A5F66",
    "gray_m": "#9AA1A9", "gray_l": "#C9CDD2", "metal": "#7C838B", "glass": "#3B4F60", "door": "#2A3A47", "roof": "#8A8D92",
    "roof_d": "#62666C", "blue": "#2F5E9E", "red": "#C8403A", "red_d": "#963028", "green": "#3CFF6E", "wood": "#A06A3A",
    "wood_d": "#6E4A2A", "lamp": "#FFE9A8", "tire": "#2E2C2A", "tire_l": "#4A4846", "dirt": "#A8845A", "dirt_d": "#8A6A44",
    "dirt_l": "#BE9C70", "smoke1": "#4A4A4A", "smoke2": "#6A6A6A", "smoke3": "#8E8E8E", "smoke4": "#AEAEAE", "yellow": "#F2C230",
    "stone": "#A89F8C", "stone_d": "#8A8270", "stone_l": "#BDB5A2", "grass": "#6FA84A", "grass_d": "#5B9040", "path": "#B08A5A",
    "gold": "#E0B030", "gold_d": "#B58A20", "velvet": "#B83A3A", "blue_f": "#3A66C8", "hedge": "#2F6A32", "hedge_m": "#3A7A3A",
    "hedge_t": "#4A8A42", "flame": "#F08A28", "flame2": "#F8D040", "iron": "#4A4E54", "mine_d": "#B89868", "mine_c": "#8A6E48",
    "khaki": "#8A8458", "sand": "#C2B280", "green2": "#3E8A48", "black": "#2A2A2A", "bone": "#E8E4D4", "burnt": "#2E2A28",
    "wire": "#8E949B", "post": "#7A5A3A",
}


def ring_pts(cx, cy, z, r, n, rot=0.0):
    return [(cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n), z) for i in range(n)]


def rev(mb, prof, n, cols, cx=0.0, cy=0.0, dz=0.0, rot=0.0):
    # T.revolve gibi, ama merkez/yukseklik kaydirmali
    for k in range(len(prof) - 1):
        a, b = prof[k], prof[k + 1]
        dr, dzz = b[0] - a[0], b[1] - a[1]
        for i in range(n):
            t0 = rot + 2 * math.pi * i / n
            t1 = rot + 2 * math.pi * (i + 1) / n
            tm = (t0 + t1) / 2
            pts = [(cx + a[0] * math.cos(t0), cy + a[0] * math.sin(t0), dz + a[1]), (cx + a[0] * math.cos(t1), cy + a[0] * math.sin(t1), dz + a[1]),
                   (cx + b[0] * math.cos(t1), cy + b[0] * math.sin(t1), dz + b[1]), (cx + b[0] * math.cos(t0), cy + b[0] * math.sin(t0), dz + b[1])]
            mb.face(pts, cols[k % len(cols)], hint=(math.cos(tm) * dzz, math.sin(tm) * dzz, -dr))


def hedge_gen(mb, w, hmax, length, col_s, col_m, col_t):
    hs = [0.93, 0.98, 0.91, 1.0, 0.94, 0.99, 0.92, 0.97]
    hs = [h * hmax for h in hs]
    ys = [-length / 2 + length * i / (len(hs) - 1) for i in range(len(hs))]
    ec = [col_s, col_m, col_m, col_t, col_m, col_m]

    def prof(h):
        return [(-w, 0.0), (w, 0.0), (w, 0.6 * h), (w * 0.8, h), (-w * 0.8, h), (-w, 0.6 * h)]

    for i in range(len(hs) - 1):
        pa, pb = prof(hs[i]), prof(hs[i + 1])
        for k in range(6):
            a, b = pa[k], pa[(k + 1) % 6]
            a2, b2_ = pb[k], pb[(k + 1) % 6]
            mb.face([(a[0], ys[i], a[1]), (b[0], ys[i], b[1]), (b2_[0], ys[i + 1], b2_[1]), (a2[0], ys[i + 1], a2[1])], ec[k],
                    hint=(b[1] - a[1], 0, -(b[0] - a[0])))
    mb.face([(p[0], ys[0], p[1]) for p in prof(hs[0])], col_m, hint=(0, -1, 0))
    mb.face([(p[0], ys[-1], p[1]) for p in prof(hs[-1])], col_m, hint=(0, 1, 0))


# ------------------------------------------------------------ 1) PARK USTASI
def park_floor(mb):
    b2(mb, -66, 66, -66, 66, 0, 0.98, K["asph"])
    for x, y, w, d, c in ((-40, 30, 10, 6, "asph_d"), (20, -45, 12, 8, "asph_l"), (50, 40, 6, 6, "oil"), (-10, -20, 5, 4, "oil"), (-55, -55, 15, 10, "asph_l")):
        b2(mb, x - w / 2, x + w / 2, y - d / 2, y + d / 2, 0.98, 1.0, K[c], skip=("-z",))


def park_pillar(mb):
    for i, (z0, z1, c) in enumerate(((0, 0.3, "hz_y"), (0.3, 0.6, "hz_k"), (0.6, 0.9, "hz_y"))):
        T.pprism(mb, T.octa(0, 0, 0.4, 0.4, 0.08), z0, z1, K[c], bottom=(i == 0))
    T.pprism(mb, T.octa(0, 0, 0.38, 0.38, 0.08), 0.9, 3.6, K["conc"], bottom=False)
    T.pprism(mb, T.octa(0, 0, 0.4, 0.4, 0.08), 3.6, 4.0, K["conc_l"], bottom=False)


def _jw(z):
    if z <= 0.18:
        return 0.5
    if z <= 0.5:
        return 0.5 - (z - 0.18) / 0.32 * 0.18
    return 0.32 - (z - 0.5) / 0.7 * 0.12


def park_barrier(mb):
    def sl(za, zb, col):
        zs = [za] + [b for b in (0.18, 0.5) if za < b < zb] + [zb]
        pts = [(_jw(z), z) for z in zs] + [(-_jw(z), z) for z in reversed(zs)]
        H.ext_y(mb, pts, -5, 5, col)
    sl(0.0, 0.95, K["conc"])
    sl(0.95, 1.08, K["hz_y"])
    sl(1.08, 1.2, K["conc_l"])


def park_booth(mb):
    b2(mb, -1.5, 1.5, -1.5, 1.5, 0, 0.2, K["conc"], top=K["conc_l"])
    b2(mb, -1.1, 1.1, -1.1, 1.0, 0.2, 1.1, K["white"], skip=("-z",))
    b2(mb, -1.05, 1.05, -1.05, 0.95, 1.1, 2.5, K["glass"], skip=("-z", "+z"))
    for sx in (-1, 1):
        for sy in (-1, 1):
            xa, xb = sorted((sx * 0.95, sx * 1.1))
            ya, yb = sorted((sy * 0.95 - 0.05, sy * 1.1 - 0.05))
            b2(mb, xa, xb, ya, yb, 1.1, 2.5, K["white"], skip=("-z", "+z"))
    b2(mb, -1.5, 1.5, -1.5, 1.5, 2.5, 2.8, K["white"], top=K["roof"], bot=K["conc_d"])
    b2(mb, -1.2, 1.2, 0.9, 1.2, 2.8, 3.0, K["blue"], skip=("-z",))
    b2(mb, -1.0, 1.0, 1.2, 1.25, 2.85, 2.95, K["cream"])
    S0 = T.Side(0, 0, -0.05, 1.05, 1.0)
    T.win(mb, S0, 0.0, 1.4, 2.3, 1.4, 1.0, 0.1, 0.1, K["white"], K["door"])
    b2(mb, -0.9, 0.9, 1.0, 1.4, 1.05, 1.15, K["wood"], top=K["wood_d"])
    b2(mb, -1.35, -1.2, 1.2, 1.4, 0.2, 0.9, K["gray_d"], top=K["gray_m"], skip=("-z",))  # tabanin ustunde baslar
    H.stick(mb, (-1.28, 1.3, 0.9), (0.9, 1.3, 2.45), 0.12, K["red"])


def park_lamp(mb):
    b2(mb, -0.15, 0.15, -0.15, 0.15, 0, 0.15, K["gray_m"], top=K["gray_l"])
    T.cyl(mb, 0, 0, 0.15, 6.7, 0.07, 0.07, 8, K["gray_d"], top=K["gray_d"], bottom=False)
    b2(mb, -0.15, 0.15, -0.15, 0.15, 6.7, 7.0, K["gray_d"], top=K["gray_m"], bot=K["lamp"])


def park_wheelstop(mb):
    T.pprism(mb, T.octa(0, 0, 0.9, 0.125, 0.04), 0, 0.12, K["conc"], top=K["conc"])
    for i, (x0, x1, c) in enumerate(((-0.9, -0.62, "conc_l"), (-0.62, -0.42, "hz_y"), (-0.42, 0.42, "conc_l"), (0.42, 0.62, "hz_y"), (0.62, 0.9, "conc_l"))):
        b2(mb, x0, x1, -0.1, 0.1, 0.12, 0.15, K[c], skip=("-z",))


def park_target(mb):
    b2(mb, -0.72, 0.72, -0.72, 0.72, 1.2, 2.4, K["green"], top=K["white"], bot=K["gray_d"])
    for k in range(4):
        S = T.Side(k, 0, 0, 0.72, 0.72)
        for u0, u1, z0, z1 in ((0.12, 0.3, 1.45, 2.15), (-0.32, 0.12, 1.99, 2.15), (-0.32, 0.12, 1.65, 1.81), (-0.32, -0.16, 1.81, 1.99)):
            T.lb(mb, S, u0, u1, 0.72, 0.8, z0, z1, K["white"])
    b2(mb, -0.2, 0.2, -0.2, 0.2, 0.55, 1.2, K["green"], skip=("-z",))
    H.hexa(mb, [(-0.55, -0.55, 0.55), (0.55, -0.55, 0.55), (0.55, 0.55, 0.55), (-0.55, 0.55, 0.55),
                (-0.04, -0.04, 0.0), (0.04, -0.04, 0.0), (0.04, 0.04, 0.0), (-0.04, 0.04, 0.0)], K["green"], top=K["green"], skip=("t",))


# ------------------------------------------------------------ 2) DEMOLITION DERBY
def derby_floor(mb):
    b2(mb, -65, 65, -49, 49, 0, 0.97, K["dirt"])
    for x0, x1, y0, y1, c in ((-40, 40, 30, 31.5, "dirt_d"), (-40, 40, -31.5, -30, "dirt_d"), (-48, -46, -25, 25, "dirt_d"),
                              (46, 48, -25, 25, "dirt_d"), (-12, -5, -8, 0, "dirt_l"), (15, 25, 5, 12, "dirt_l")):
        b2(mb, x0, x1, y0, y1, 0.97, 1.0, K[c], skip=("-z",))


def derby_barrier(mb):
    y0, y1 = -5, 5
    for z0, z1, xr, c in ((0, 0.5, 0.6, "conc_d"), (0.5, 0.9, 0.55, "white"), (0.9, 1.3, 0.6, "red"), (1.3, 1.7, 0.5, "white"), (1.7, 2.2, 0.58, "conc")):
        b2(mb, -0.6, xr, y0, y1, z0, z1, K[c], top=K["conc_l"] if z1 > 2.0 else None, skip=("-z",) if z0 > 0 else ())


def derby_tires(mb):
    prof = [(0.5, 0.0), (0.88, 0.0), (0.95, 0.08), (0.95, 0.42), (0.88, 0.5), (0.5, 0.5), (0.45, 0.42), (0.45, 0.08), (0.5, 0.0)]
    cols = [K["tire"], K["tire"], K["tire"], K["tire"], K["tire_l"], K["tire_l"], K["tire_l"], K["tire"]]
    for i, (dx, dy, rot) in enumerate(((0.0, 0.0, 0.0), (0.05, -0.04, 0.3), (-0.05, 0.05, 0.6))):
        rev(mb, prof, 12, cols, cx=dx, cy=dy, dz=0.5 * i, rot=rot)


def derby_smoke(mb):
    la = [-60, -20, 20, 60]
    for i, (cx, cy, cz, r, rz, c) in enumerate(((0.0, 0.0, 0.5, 0.5, 0.5, "smoke1"), (0.1, 0.0, 1.3, 0.6, 0.6, "smoke1"), (-0.15, 0.1, 2.1, 0.75, 0.7, "smoke2"),
                                              (0.15, -0.1, 3.0, 0.9, 0.8, "smoke3"), (-0.05, 0.05, 4.0, 0.95, 0.95, "smoke4"))):
        T.blob(mb, cx, cy, cz, r, r, rz, 8, la, [K[c]], rot=i * 0.4)


def derby_stand(mb):
    cols = ("red", "yellow", "blue")
    for k in range(6):
        ya = 5.0 - 1.2 * k
        yb = ya - 1.2
        top = 1.0 + k * 1.0
        b2(mb, -14, 14, yb, ya, 0, top - 0.15, K["conc"], skip=("-z",))
        for i in range(7):
            x0 = -14 + 4 * i
            b2(mb, x0 + 0.05, x0 + 3.95, yb, ya, top - 0.15, top, K[cols[(i + k) % 3]], skip=("-z",))
    b2(mb, -14, 14, -4.6, -2.2, 0, 7.6, K["conc_d"], skip=("-z", "+z"))
    px = [-13.5 + 27.0 * i / 7 for i in range(8)]
    for x in px:
        # arka yuz duvara, ust yuz catiya yaslanir
        b2(mb, x - 0.3, x + 0.3, -5.0, -4.6, 0, 7.6, K["conc"], skip=("-z", "+y", "+z"))
    # kiris kolonlarin arasinda parca parca: kolon yuzleriyle es-duzlemli ust uste binme olmaz
    edges = [-14.0] + [v for x in px for v in (x - 0.3, x + 0.3)] + [14.0]
    for i in range(0, len(edges), 2):
        xa, xb = edges[i], edges[i + 1]
        sk = ["+y"] + (["-x"] if i > 0 else []) + (["+x"] if i + 2 < len(edges) else [])
        b2(mb, xa, xb, -5.0, -4.6, 3.6, 4.0, K["conc"], skip=tuple(sk))
    b2(mb, -14, 14, -5.0, 1.0, 7.6, 8.0, K["roof_d"], top=K["roof"], bot=K["gray_d"])
    b2(mb, -14, 14, 0.9, 1.0, 7.4, 7.6, K["red"], skip=("-z",))


def derby_light(mb):
    def r(z):
        return 1.4 - 0.6 * z / 15.0
    for sx in (-1, 1):
        for sy in (-1, 1):
            H.stick(mb, (sx * 1.4, sy * 1.4, 0), (sx * 0.8, sy * 0.8, 15.0), 0.2, K["metal"])
    zs = [0, 3, 6, 9, 12, 15]
    for z in zs[1:]:
        rr = r(z)
        e = 0.06  # halka cubugu kose yerine bacagin icinde biter: koselerde ust uste binen ust/alt yuz kalmaz
        for (a, b) in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
            dx, dy = (b[0] - a[0]) / 2, (b[1] - a[1]) / 2
            H.stick(mb, (a[0] * rr + dx * e, a[1] * rr + dy * e, z), (b[0] * rr - dx * e, b[1] * rr - dy * e, z), 0.08, K["gray_d"])
    for i in range(5):
        r0, r1 = r(zs[i]), r(zs[i + 1])
        for (a, b) in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
            H.stick(mb, (a[0] * r0, a[1] * r0, zs[i]), (b[0] * r1, b[1] * r1, zs[i + 1]), 0.06, K["gray_d"])
    b2(mb, -1.0, 1.0, -1.0, 1.0, 15.0, 15.3, K["metal"])
    b2(mb, -1.5, 1.5, 1.1, 1.4, 15.8, 18.0, K["gray_d"], top=K["metal"])
    for sx in (-0.8, 0.8):
        H.stick(mb, (sx, 0.8, 15.3), (sx, 1.25, 15.8), 0.1, K["metal"])
    for i in range(3):
        for j in range(2):
            xc = -1.0 + i * 1.0
            z0 = 15.95 + j * 1.0
            b2(mb, xc - 0.42, xc + 0.42, 1.4, 1.5, z0, z0 + 0.9, K["lamp"], skip=("-y", "-z"))


def derby_flag(mb):
    b2(mb, -0.4, 0.4, -0.1, 0.1, 0, 0.15, K["gray_d"], top=K["gray_m"])
    b2(mb, -0.35, -0.25, -0.05, 0.05, 0.15, 5.0, K["metal"], top=K["gray_l"], skip=("-z",))
    for i in range(4):
        yo = 0.08 * math.sin(i * 1.6)
        for j in range(3):
            c = K["white"] if (i + j) % 2 == 0 else K["black"]
            x0 = -0.25 + 0.16 * i
            z0 = 3.8 + 0.38 * j
            b2(mb, x0, x0 + 0.16, yo - 0.02, yo + 0.02, z0, z0 + 0.38, c)


# ------------------------------------------------------------ 3) KRAL ARABASI
def king_floor(mb):
    b2(mb, -62, 62, -87, 87, 0, 0.97, K["grass"])
    b2(mb, -8, 8, -70, 70, 0.97, 1.0, K["path"], skip=("-z",))
    for sy in (-1, 1):
        ya, yb = sorted((sy * 70, sy * 87))
        b2(mb, -18, 18, ya, yb, 0.97, 1.0, K["stone_l"], skip=("-z",))
    for x, y, w, d in ((-35, 20, 14, 9), (40, -30, 10, 8), (-45, -50, 12, 7), (30, 45, 9, 9)):
        b2(mb, x - w / 2, x + w / 2, y - d / 2, y + d / 2, 0.97, 1.0, K["grass_d"], skip=("-z",))


def king_wall(mb):
    y0, y1 = -5, 5
    b2(mb, -0.75, 0.75, y0, y1, 0, 1.2, K["stone_d"], top=K["stone"])
    b2(mb, -0.65, 0.65, y0, y1, 1.2, 5.4, K["stone"], skip=("-z",))
    for z0 in (2.2, 3.8):
        # bant govdeye yaslanan iki serit: uc yuzleri govdenin uc yuzuyle ust uste binmez
        b2(mb, -0.7, -0.65, y0, y1, z0, z0 + 0.3, K["stone_l"], skip=("+x",))
        b2(mb, 0.65, 0.7, y0, y1, z0, z0 + 0.3, K["stone_l"], skip=("-x",))
    b2(mb, -0.75, 0.75, y0, y1, 5.4, 6.0, K["stone_l"], top=K["stone"], skip=("-z",))


def king_tower(mb):
    T.pprism(mb, T.octa(0, 0, 3.0, 3.0, 1.0), 0, 1.5, K["stone_d"])
    T.pprism(mb, T.octa(0, 0, 2.6, 2.6, 0.9), 1.5, 10.0, K["stone"], bottom=False)
    b2(mb, -3, 3, -3, 3, 10.0, 10.8, K["stone_l"], top=K["stone_d"], bot=K["stone_d"])
    xs = (-2.4, -0.8, 0.8, 2.4)
    for p in xs:
        for q in (-3.0, 3.0):
            b2(mb, p - 0.45, p + 0.45, q - 0.0 if q < 0 else q - 0.5, q + 0.5 if q > 0 else q + 0.0, 10.8, 12.0, K["stone_l"], top=K["stone"], skip=("-z",))
            xa, xb = (q - 0.0 if q < 0 else q - 0.5), (q + 0.5 if q > 0 else q + 0.0)
            if q > 0 and p > 0 and p + 0.45 > q - 0.5:
                # kose: ilk dongudeki dis (p=q) merlonuyla ust ust binen kisim ayri kutu olarak, onun disinda kalir
                b2(mb, p + 0.45, xb, p - 0.45, p + 0.45, 10.8, 12.0, K["stone_l"], top=K["stone"], skip=("-z", "-x"))
                b2(mb, xa, p + 0.45, p - 0.45, q - 0.5, 10.8, 12.0, K["stone_l"], top=K["stone"], skip=("-z", "+x", "+y"))
                continue
            b2(mb, xa, xb, p - 0.45, p + 0.45, 10.8, 12.0, K["stone_l"], top=K["stone"], skip=("-z",))
    for k in range(4):
        S = T.Side(k, 0, 0, 2.6, 2.6)
        for z0 in (3.5, 6.5, 8.6):
            T.lb(mb, S, -0.12, 0.12, 2.6, 2.66, z0, z0 + 1.2, K["door"])


def king_gate(mb):
    b2(mb, -7, 7, -0.9, 0.9, 0.9, 1.85, K["stone"], bot=K["stone_d"], skip=("+z",))
    b2(mb, -7, 7, -0.95, 0.95, 1.85, 2.0, K["stone_l"], skip=("-z",))
    H.ext_y(mb, [(-0.55, 1.0), (0.55, 1.0), (0.55, 1.5), (0.0, 1.95), (-0.55, 1.5)], 0.9, 0.995, K["red"])  # altin 5 mm onde
    H.ext_y(mb, [(-0.35, 1.15), (0.35, 1.15), (0.35, 1.45), (0.0, 1.75), (-0.35, 1.45)], 0.98, 1.0, K["gold"])
    b2(mb, -5.2, 5.2, -0.05, 0.05, 0.7, 0.8, K["iron"])
    for i in range(13):
        x = -5.1 + i * 0.85
        b2(mb, x - 0.07, x + 0.07, -0.07, 0.07, 0.25, 0.9, K["iron"], skip=("+z",))
        H.hexa(mb, [(x - 0.07, -0.07, 0.25), (x + 0.07, -0.07, 0.25), (x + 0.07, 0.07, 0.25), (x - 0.07, 0.07, 0.25),
                    (x - 0.01, -0.01, 0.0), (x + 0.01, -0.01, 0.0), (x + 0.01, 0.01, 0.0), (x - 0.01, 0.01, 0.0)], K["iron"], skip=("b",))


def _banner(mb, cloth):
    b2(mb, -1.0, 1.0, -0.1, 0.1, 3.85, 4.0, K["wood_d"], top=K["gold_d"])
    H.ext_y(mb, [(-0.85, 3.85), (0.85, 3.85), (0.85, 0.0), (0.0, 0.7), (-0.85, 0.0)], -0.04, 0.04, cloth)
    b2(mb, -0.4, 0.4, 0.04, 0.09, 2.0, 2.25, K["gold"], skip=("-y",))
    for cx in (-0.3, 0.0, 0.3):
        H.ext_y(mb, [(cx - 0.1, 2.25), (cx + 0.1, 2.25), (cx, 2.7)], 0.04, 0.09, K["gold"])


def king_banner_red(mb):
    _banner(mb, K["velvet"])


def king_banner_blue(mb):
    _banner(mb, K["blue_f"])


def king_throne(mb):
    b2(mb, -1.5, 1.5, -1.0, 1.0, 0, 0.3, K["stone_d"], top=K["stone"])
    b2(mb, -1.25, 1.25, -0.8, 0.8, 0.3, 0.6, K["gold_d"], top=K["gold"], skip=("-z",))
    b2(mb, -0.7, 0.7, -0.4, 0.5, 0.6, 1.1, K["velvet"], top=K["velvet"], skip=("-z",))
    b2(mb, -0.8, 0.8, -0.7, -0.45, 0.6, 2.4, K["velvet"], skip=("-z",))
    for s in (-1, 1):
        xa, xb = sorted((s * 0.8, s * 0.95))
        b2(mb, xa, xb, -0.75, -0.4, 0.6, 2.5, K["gold"], top=K["gold_d"], skip=("-z",))
        xa, xb = sorted((s * 0.7, s * 0.95))
        b2(mb, xa, xb, -0.4, 0.5, 0.6, 1.2, K["gold"], top=K["velvet"], skip=("-z",))
    b2(mb, -0.8, 0.8, -0.75, -0.4, 2.4, 2.5, K["gold"], skip=("-z",))


def king_statue(mb):
    b2(mb, -1.5, 1.5, -1.5, 1.5, 0, 0.6, K["stone_d"], top=K["stone"])
    b2(mb, -1.0, 1.0, -1.0, 1.0, 0.6, 2.6, K["stone"], top=K["stone_l"], skip=("-z",))
    for s in (-1, 1):
        b2(mb, s * 0.1 if s > 0 else -0.5, 0.5 if s > 0 else -0.1, -0.3, 0.3, 2.6, 3.8, K["stone_l"], skip=("-z",))
    H.hexa(mb, [(-0.6, -0.4, 3.8), (0.6, -0.4, 3.8), (0.6, 0.4, 3.8), (-0.6, 0.4, 3.8), (-0.8, -0.45, 4.9), (0.8, -0.45, 4.9), (0.8, 0.45, 4.9), (-0.8, 0.45, 4.9)], K["stone"], skip=("b",))
    H.hexa(mb, [(-0.8, 0.45, 3.8), (0.8, 0.45, 3.8), (0.9, 0.7, 3.2), (-0.9, 0.7, 3.2), (-0.8, 0.45, 4.9), (0.8, 0.45, 4.9), (0.9, 0.65, 4.8), (-0.9, 0.65, 4.8)], K["velvet"], skip=("b",))
    H.stick(mb, (0.8, 0.0, 4.6), (1.1, 0.0, 5.3), 0.28, K["stone_l"])
    b2(mb, -0.3, 0.3, -0.3, 0.3, 4.9, 5.55, K["stone_l"], skip=("-z",))
    T.cyl(mb, 0, 0, 5.55, 5.75, 0.36, 0.36, 5, K["gold"], top=K["gold"], bottom=False)
    for k in range(5):
        a = 2 * math.pi * k / 5
        x, y = 0.3 * math.cos(a), 0.3 * math.sin(a)
        H.hexa(mb, [(x - 0.08, y - 0.08, 5.75), (x + 0.08, y - 0.08, 5.75), (x + 0.08, y + 0.08, 5.75), (x - 0.08, y + 0.08, 5.75),
                    (x - 0.01, y - 0.01, 6.0), (x + 0.01, y - 0.01, 6.0), (x + 0.01, y + 0.01, 6.0), (x - 0.01, y + 0.01, 6.0)], K["gold"], skip=("b",))


def king_pillar(mb):
    b2(mb, -0.7, 0.7, -0.7, 0.7, 0, 0.4, K["stone_d"], top=K["stone"])
    T.cyl(mb, 0, 0, 0.4, 2.9, 0.5, 0.5, 8, K["stone"], top=K["stone"], bottom=False, rot=math.pi / 8)
    b2(mb, -0.7, 0.7, -0.7, 0.7, 2.9, 3.2, K["stone_l"], top=K["stone"], skip=("-z",))
    T.cyl(mb, 0, 0, 3.2, 3.5, 0.3, 0.55, 8, K["iron"], top=K["gray_d"], bottom=False)
    T.cyl(mb, 0, 0, 3.5, 4.0, 0.4, 0.0, 6, K["flame"], bottom=False)
    T.cyl(mb, 0, 0, 3.5, 3.85, 0.2, 0.0, 6, K["flame2"], bottom=False)


def king_hedge(mb):
    hedge_gen(mb, 0.75, 2.0, 10.0, K["hedge"], K["hedge_m"], K["hedge_t"])


def king_crown(mb):
    T.cyl(mb, 0, 0, 0, 0.35, 0.55, 0.55, 10, K["gold"], top=K["gold_d"], rot=math.pi / 10)
    for k in range(5):
        a = 2 * math.pi * k / 5
        x, y = 0.45 * math.cos(a), 0.45 * math.sin(a)
        H.hexa(mb, [(x - 0.12, y - 0.12, 0.35), (x + 0.12, y - 0.12, 0.35), (x + 0.12, y + 0.12, 0.35), (x - 0.12, y + 0.12, 0.35),
                    (x - 0.02, y - 0.02, 0.7), (x + 0.02, y - 0.02, 0.7), (x + 0.02, y + 0.02, 0.7), (x - 0.02, y + 0.02, 0.7)], K["gold"], skip=("b",))
        b2(mb, x - 0.05, x + 0.05, y - 0.05, y + 0.05, 0.7, 0.8, K["red"] if k % 2 == 0 else K["blue_f"], skip=("-z",))
        a2 = a + math.pi / 5
        gx, gy = 0.56 * math.cos(a2), 0.56 * math.sin(a2)
        b2(mb, gx - 0.04, gx + 0.04, gy - 0.04, gy + 0.04, 0.1, 0.25, K["blue_f"] if k % 2 == 0 else K["red"])


# ------------------------------------------------------------ 4) MAYIN TARLASI
def mine_floor(mb):
    b2(mb, -26, 26, -285, 285, 0, 0.98, K["mine_d"])
    for x0, x1, y0, y1 in ((-20, -8, -200, -199.5), (5, 18, -90, -89.5), (-14, 2, 40, 40.5), (8, 22, 160, 160.5), (-10, 12, 250, 250.5),
                           (-24, -22, -120, -60), (14, 16, 90, 140), (-6, -4, -250, -210)):
        b2(mb, x0, x1, y0, y1, 0.98, 1.0, K["mine_c"], skip=("-z",))


def mine_wall(mb):
    prof = [(-0.6, 0.06), (-0.54, 0), (0.54, 0), (0.6, 0.06), (0.6, 0.34), (0.54, 0.4), (-0.54, 0.4), (-0.6, 0.34)]
    for i in range(5):
        w = 0.6 if i % 2 == 0 else 0.52
        sh = 0.0 if i % 2 == 0 else 0.04
        p = [(x * (w / 0.6) + sh, z + 0.4 * i) for x, z in prof]
        H.ext_y(mb, p, -5, 5, K["khaki"] if i % 2 == 0 else K["sand"])


def mine_sign(mb):
    H.stick(mb, (0, -0.04, 0.0), (0, -0.04, 2.1), 0.12, K["post"])
    H.ext_y(mb, [(-0.7, 1.5), (0.7, 1.5), (0.0, 3.0)], -0.03, 0.03, K["red"])
    H.stick(mb, (-0.32, 0.05, 1.7), (0.32, 0.05, 2.15), 0.05, K["bone"])
    H.stick(mb, (0.32, 0.046, 1.7), (-0.32, 0.046, 2.15), 0.05, K["bone"])  # capraz kemik 4 mm geride: on yuzler ayni duzlemde degil
    b2(mb, -0.18, 0.18, 0.03, 0.1, 2.0, 2.4, K["bone"], skip=("-y",))
    b2(mb, -0.12, 0.12, 0.03, 0.1, 1.82, 2.0, K["bone"], skip=("-y",))
    for x in (-0.07, 0.07):
        b2(mb, x - 0.04, x + 0.04, 0.1, 0.105, 2.15, 2.27, K["black"], skip=("-y", "-z"))


def mine_wire(mb):
    n = 8
    turns = 7
    segs = turns * n
    y0, y1 = -4.9, 4.9
    pts = []
    for k in range(segs + 1):
        a = 2 * math.pi * k / n
        y = y0 + (y1 - y0) * k / segs
        pts.append((0.28 * math.cos(a), y, 0.72 + 0.72 * math.sin(a)))
    for k in range(segs):
        # ayna simetrik ardisik cubuklarin yan yuzleri ayni duzleme duser: kesitleri zit yone 12 derece dondurulur
        _twist_stick(mb, pts[k], pts[k + 1], 0.05, K["wire"], math.radians(12 if k % 2 == 0 else -12))


def _twist_stick(mb, Pa, Pb, t, col, ang):
    # H.stick gibi, kesit cubuk ekseni etrafinda ang kadar dondurulmus
    a, b = Vector(Pa), Vector(Pb)
    d = b - a
    if d.length < 1e-6:
        return
    d.normalize()
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((1, 0, 0))
    u0 = d.cross(ref).normalized()
    v0 = d.cross(u0).normalized()
    u = (u0 * math.cos(ang) + v0 * math.sin(ang)) * (t / 2)
    v = (v0 * math.cos(ang) - u0 * math.sin(ang)) * (t / 2)
    c = []
    for base in (a, b):
        for su, sv in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            c.append(tuple(base + u * su + v * sv))
    H.hexa(mb, c, col)


def mine_start_arch(mb):
    cols = ["green2", "white", "green2", "white", "green2"]
    for i in range(5):
        b2(mb, -22.5, 22.5, -0.7, 0.7, 0.3 * i, 0.3 * (i + 1), K[cols[i]], skip=("-z",) if i else ())
    for sgn in (-1, 1):
        ya, yb = sorted((sgn * 0.7, sgn * 0.745))  # cerceve 5 mm geride: krem pano onunde, ayni duzlemde degil
        b2(mb, -8.2, 8.2, ya, yb, 0.15, 1.35, K["gray_d"], skip=("-y" if sgn > 0 else "+y",))
        ya, yb = sorted((sgn * 0.7, sgn * 0.75))
        b2(mb, -8.0, 8.0, ya, yb, 0.25, 1.25, K["cream"], skip=("-y" if sgn > 0 else "+y",))


def mine_finish_arch(mb):
    b2(mb, -22.5, 22.5, -0.75, 0.75, 0, 1.2, K["black"], skip=("-z", "+y", "-y"))
    ncol = 30
    cw = 45.0 / ncol
    for sgn in (-1, 1):
        for r in range(2):
            for c in range(ncol):
                col = K["white"] if (r + c) % 2 == 0 else K["black"]
                x0 = -22.5 + c * cw
                z0 = 0.6 * r
                mb.face([(x0, sgn * 0.75, z0), (x0 + cw, sgn * 0.75, z0), (x0 + cw, sgn * 0.75, z0 + 0.6), (x0, sgn * 0.75, z0 + 0.6)], col, hint=(0, sgn, 0))
    for sx in (-1, 1):
        H.stick(mb, (sx * 21.5, 0, 1.2), (sx * 21.5, 0, 1.5), 0.05, K["metal"])
        xa, xb = sorted((sx * 21.475, sx * 21.0))  # bayrak direge yaslanir, icine girmez
        b2(mb, xa, xb, -0.01, 0.01, 1.25, 1.5, K["red"] if sx > 0 else K["blue_f"], skip=("+x" if sx > 0 else "-x",))


def mine_tracks(mb):
    R = random.Random(3)
    ys = [-2.2 + 4.4 * i / 16 for i in range(17)]
    for s in (-1, 1):
        def xc(y):
            return s * 1.5 + 0.3 * math.sin(y * 1.1 + (0.7 if s > 0 else 0))
        for i in range(16):
            xa0, xb0 = xc(ys[i]), xc(ys[i + 1])
            hw = 0.3
            H.slab(mb, (xa0 - hw, ys[i], 0.02), (xa0 + hw, ys[i], 0.02), (xb0 + hw, ys[i + 1], 0.02), (xb0 - hw, ys[i + 1], 0.02), 0.02,
                   K["mine_c"], top=K["dirt_d"] if i % 3 else K["mine_c"], skip=("b",))
    # Topaklar iz seritlerinin 2.5 mm+ altinda; birbirine binenler ayri kademede (alt yuzler zeminde, uretilmez).
    placed = []
    for i in range(10):
        x = R.uniform(-0.85, 0.85)
        y = R.uniform(-2.0, 2.0)
        used = {lv for (px, py, lv) in placed if abs(px - x) < 0.3 and abs(py - y) < 0.24}
        lv = min(l for l in range(10) if l not in used)
        placed.append((x, y, lv))
        zt = 0.0175 - 0.0025 * lv
        H.slab(mb, (x - 0.15, y - 0.12, zt), (x + 0.15, y - 0.12, zt), (x + 0.15, y + 0.12, zt), (x - 0.15, y + 0.12, zt), zt, K["mine_d"], top=K["dirt_l"], skip=("b",))
    for sx in (-1, 1):
        xa, xb = sorted((sx * 2.05, sx * 2.2))
        b2(mb, xa, xb, -0.15, 0.15, 0, 0.0175, K["mine_c"], skip=("-z",))


def mine_crater(mb):
    prof = [(0.0, 0.0), (2.0, 0.0), (1.6, 0.4), (1.2, 0.4), (0.9, 0.02), (0.0, 0.02)]
    rev(mb, prof, 16, [K["mine_c"], K["mine_c"], K["dirt_l"], K["burnt"], K["burnt"]], rot=0.2)
    for x, y, s in ((1.5, 0.6, 0.25), (-1.4, -0.9, 0.3), (0.5, -1.6, 0.2), (-0.8, 1.5, 0.22)):
        H.rbox(mb, x, y, s * 0.4, s, s * 0.8, s * 0.8, K["stone"], rz=x + y, skip=("b",))  # alt yuz krater tabaninda
    for x, y in ((1.0, 1.1), (-1.0, 0.7), (0.3, -1.3)):
        H.rbox(mb, x, y, 0.05 + 0.2, 0.28, 0.12, 0.12, K["burnt"], rz=x * 2)


PARTS = [
    ("ParkFloor", park_floor, (132, 132, 1.0)), ("ParkPillar", park_pillar, (0.8, 0.8, 4.0)), ("ParkBarrier", park_barrier, (1.0, 10, 1.2)),
    ("ParkBooth", park_booth, (3, 3, 3)), ("ParkLamp", park_lamp, (0.3, 0.3, 7.0)), ("ParkWheelStop", park_wheelstop, (1.8, 0.25, 0.15)),
    ("ParkTargetSign", park_target, (1.6, 1.6, 2.4)),
    ("DerbyFloor", derby_floor, (130, 98, 1.0)), ("DerbyBarrier", derby_barrier, (1.2, 10, 2.2)), ("DerbyTires", derby_tires, (2.0, 2.0, 1.5)),
    ("DerbySmoke", derby_smoke, (2, 2, 5)), ("DerbyStand", derby_stand, (28, 10, 8)), ("DerbyLight", derby_light, (3, 3, 18)),
    ("DerbyFlag", derby_flag, (0.8, 0.2, 5.0)),
    ("KingFloor", king_floor, (124, 174, 1.0)), ("KingWall", king_wall, (1.5, 10, 6)), ("KingTower", king_tower, (6, 6, 12)),
    ("KingGate", king_gate, (14, 2, 2)), ("KingBannerRed", king_banner_red, (2, 0.2, 4)), ("KingBannerBlue", king_banner_blue, (2, 0.2, 4)),
    ("KingThrone", king_throne, (3, 2, 2.5)), ("KingStatue", king_statue, (3, 3, 6)), ("KingPillar", king_pillar, (1.4, 1.4, 4)),
    ("KingHedge", king_hedge, (1.5, 10, 2)), ("KingCrown", king_crown, (1.2, 1.2, 0.8)),
    ("MineFloor", mine_floor, (52, 570, 1.0)), ("MineWall", mine_wall, (1.2, 10, 2.0)), ("MineSign", mine_sign, (1.4, 0.2, 3.0)),
    ("MineWire", mine_wire, (0.6, 10, 1.5)), ("MineStartArch", mine_start_arch, (45, 1.5, 1.5)), ("MineFinishArch", mine_finish_arch, (45, 1.5, 1.5)),
    ("MineTracks", mine_tracks, (4.4, 4.4, 0.02)), ("MineCrater", mine_crater, (4, 4, 0.4)),
]


def main():
    A.new_scene()
    only = [k.strip() for k in os.environ.get("FM_KEYS", "").split(",") if k.strip()]
    px0 = list(A._px())
    objs = []
    for key, fn, dims in PARTS:
        if only and key not in only:
            continue
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw = T.fit(ob, dims)
        objs.append((key, ob, dims, raw))
    x = 0.0
    for key, ob, dims, raw in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    new_cells = A.save_palette() if only else A.finish(OUT_BLEND)
    px1 = A._P["px"]
    changed = sum(1 for i in range(0, len(px0), 4) if tuple(px0[i:i + 4]) != (128, 128, 128, 255) and tuple(px0[i:i + 4]) != tuple(px1[i:i + 4]))
    T.export_all(objs)
    rep = []
    for key, ob, dims, raw in objs:
        tris, uv_ok, outp = T.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "measured": [round(ob.dimensions[i], 4) for i in range(3)],
                    "raw_dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)], "tris": tris, "uv_in_cells": uv_ok,
                    "materials": [m.name for m in ob.data.materials]})
    subs = {"#" + k: v[1] for k, v in H.SUBS.items()}
    if only and os.path.exists(OUT_REPORT):
        with open(OUT_REPORT, encoding="utf-8") as f:
            old = json.load(f)
        got = {r["key"]: r for r in rep}
        rep = [got.pop(r["key"], r) for r in old.get("parts", [])] + list(got.values())
        subs = dict(old.get("palette_substitutions", {}), **subs)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"palette_old_pixels_changed": changed, "new_palette_cells": len(new_cells or {}),
                   "palette_substitutions": subs, "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN")
    if only and os.environ.get("FM_RENDERS") != "1":
        return
    try:
        T.render_all(objs)
        for key, ob, dims, raw in objs:
            src = os.path.join(T.OUT_REN, "traffic_" + key + ".png")
            if os.path.exists(src):
                os.replace(src, os.path.join(T.OUT_REN, "modes_" + key + ".png"))
        print("RENDERS_DONE")
    except Exception as e:
        print("RENDER_FAILED", repr(e))


if __name__ == "__main__":
    main()
