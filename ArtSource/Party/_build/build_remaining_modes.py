# -*- coding: utf-8 -*-
# build_remaining_modes.py - kalan modlarin eksik parcalari (22 FBX):
#   KIRMIZI ISIK YESIL ISIK, BOYA SAVASI, DRIFT KRALI, TRON, AKROBASI YARISI, MAYIN TARLASI
# Calistir: blender -b --factory-startup --python ArtSource/Party/_build/build_remaining_modes.py
# Cikti:
#   Assets/_Game/Art/Resources/Party/<Anahtar>.fbx
#   ArtSource/Party/RemainingModes.blend
#   ArtSource/Renders/remaining_<Anahtar>.png
#   ArtSource/Party/_build/remaining_modes_report.json
# Ortak sekil yardimcilari ve palet (en yakin mevcut hucreye oturtma) build_bomb_factory.py'den gelir.
import bpy, bmesh, math, os, sys, json
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as A
import build_bomb_factory as BF
from build_bomb_factory import (b2, bs, ccw, pprism, cyl, cylY, revolve, ext_y, beam, stripes, quad_uv, banded_sides,
                                sector, octagon, fit, check_mesh)

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Resources", "Party")
OUT_REN = os.path.join(BASE, "ArtSource", "Renders")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Party", "RemainingModes.blend")
OUT_REPORT = os.path.join(HERE, "remaining_modes_report.json")

K = {
    "asph": "#4A4D55", "asph_p": "#55555E", "asph_d": "#2B2B30", "asph_dp": "#33373D", "skid": "#1F1F24",
    "white": "#EFEFEA", "cream": "#F0ECE0", "pink": "#F0B8C0", "pink_s": "#F0B8C0", "red": "#D62828", "red_d": "#963028",
    "hay": "#E6C35A", "hay_d": "#C99A12", "rope": "#8A6A2E",
    "steel": "#8F979F", "steel_l": "#B6BDC4", "steel_d": "#5A5F66", "steel_dd": "#3A3C41", "hz_y": "#F2C230", "hz_k": "#2B2B2B",
    "blk": "#1F1F24", "blk2": "#2A2A2E", "hole": "#18181A", "frame": "#3A3C41",
    "beige": "#D9C79E", "sand_l": "#E6D3A8",
    "orange": "#F2801A", "yellow": "#F5CC1A", "skin": "#F6C9A8", "hair": "#1C1C1E", "hair2": "#2A2826", "blush": "#F0B8C0",
    "mouth": "#963028",
    "silver": "#C9CDD2", "silver_l": "#E6E6EA", "p_red": "#E61A1A", "p_blue": "#1F66D9", "p_yel": "#FFD933", "p_grn": "#2E9E45",
    "purple": "#7A3CFF", "magenta": "#F2268C",
    "tyre": "#2B2B2B", "tyre_l": "#33373D", "cone": "#F2801A",
    "t_blk": "#050508", "t_navy": "#14123A", "t_navy2": "#1E2E52", "t_navy3": "#16223A", "cyan": "#22E6FF",
    "s_cyan": "#33F2FF", "s_cyan_d": "#24608F", "green": "#2E9E45", "green_l": "#59FF73",
    "khaki": "#8A8458", "sand": "#C2B280", "conc": "#B0AFA8", "conc_d": "#8E8D86",
}


# ---------------------------------------------------------------- ek yardimcilar
def tube(mb, p0, p1, r, n, col, cap0=None, cap1=None):
    p0 = Vector(p0)
    p1 = Vector(p1)
    d = (p1 - p0).normalized()
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
    a = d.cross(ref).normalized()
    b = d.cross(a).normalized()
    r0 = [p0 + (a * math.cos(2 * math.pi * i / n) + b * math.sin(2 * math.pi * i / n)) * r for i in range(n)]
    r1 = [p1 + (a * math.cos(2 * math.pi * i / n) + b * math.sin(2 * math.pi * i / n)) * r for i in range(n)]
    c = (p0 + p1) / 2
    for i in range(n):
        j = (i + 1) % n
        mb.face([r0[i], r0[j], r1[j], r1[i]], col, away=c)
    mb.face(r0, cap0 or col, hint=tuple(-d))
    mb.face(r1, cap1 or col, hint=tuple(d))


def prismY(mb, pts, y0, y1, col, cap=None):
    p = ccw(pts)
    ext_y(mb, p, [y0, y1], lambda e, s: col, cap0=col, cap1=cap or col)


def rsq(h, r, narc=4):
    pts = []
    for cx, cy, a0 in ((h - r, h - r, 0), (-(h - r), h - r, 90), (-(h - r), -(h - r), 180), (h - r, -(h - r), 270)):
        for k in range(narc + 1):
            a = math.radians(a0 + 90.0 * k / narc)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def densify(pts, step):
    out = []
    n = len(pts)
    for i in range(n):
        a = pts[i]
        b = pts[(i + 1) % n]
        L = math.hypot(b[0] - a[0], b[1] - a[1])
        if L < 1e-6:
            continue
        m = max(1, int(round(L / step)))
        for k in range(m):
            out.append((a[0] + (b[0] - a[0]) * k / m, a[1] + (b[1] - a[1]) * k / m))
    return out


def wall_ring(mb, pts, bands, alt=None):
    # dikey yan yuzler; bands: [(z0, z1, renk)], alt: (z0, z1, renk_a, renk_b) kenar basina sirayla
    n = len(pts)
    for i in range(n):
        a = pts[i]
        b = pts[(i + 1) % n]
        hint = (b[1] - a[1], a[0] - b[0], 0)
        for z0, z1, col in bands:
            mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=hint)
        if alt:
            z0, z1, ca, cb = alt
            mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], ca if i % 2 == 0 else cb, hint=hint)


def flat_floor(mb, hx, hy, base, patch, patches, extra=None):
    b2(mb, -hx, hx, -hy, hy, 0, 0.98, base)
    for x, y, w, h in patches:
        b2(mb, x - w / 2, x + w / 2, y - h / 2, y + h / 2, 0.98, 1.0, patch, skip=("-z",))
    if extra:
        extra(mb)


# ================================================================ 1) KIRMIZI ISIK, YESIL ISIK
def rl_floor(mb):
    # 42 x 430 x 1.0
    flat_floor(mb, 21, 215, K["asph"], K["asph_p"],
               ((-9, -150, 6, 9), (8, -60, 5, 14), (-4, 30, 8, 6), (11, 120, 6, 8), (-12, 175, 5, 10), (3, -190, 7, 5)))


def rl_wall(mb):
    # 1.2 x 10 x 2.4: pembe-beyaz yuvarlak koseli beton duvar; ust yuz duz ve bos; boyuna gerilir
    P = [(-0.6, 0.0), (0.6, 0.0), (0.6, 0.15), (0.6, 1.25)]
    for k in range(1, 5):
        a = math.radians(90.0 * k / 4)
        P.append((0.3 + 0.3 * math.cos(a) if k < 4 else 0.3, 2.1 + 0.3 * math.sin(a)))
    P = [(-0.6, 0.0), (0.6, 0.0), (0.6, 0.15), (0.6, 1.25), (0.6, 2.1)]
    for k in range(1, 4):
        a = math.radians(90.0 * k / 4)
        P.append((0.3 + 0.3 * math.cos(a), 2.1 + 0.3 * math.sin(a)))
    P += [(0.3, 2.4), (-0.3, 2.4)]
    for k in range(1, 4):
        a = math.radians(90.0 + 90.0 * k / 4)
        P.append((-0.3 + 0.3 * math.cos(a), 2.1 + 0.3 * math.sin(a)))
    P += [(-0.6, 2.1), (-0.6, 1.25), (-0.6, 0.15)]
    n = len(P)

    def cf(e, s):
        a = P[e]
        b = P[(e + 1) % n]
        zm = (a[1] + b[1]) / 2
        if e == 0:
            return K["steel_d"]
        if zm < 0.15:
            return K["steel_d"]
        if zm < 1.25:
            return K["pink_s"]
        return K["white"]
    ext_y(mb, P, [-5.0, 5.0], cf, cap0=K["white"], cap1=K["white"])
    # pembe ile beyaz arasinda ince pembe pervaz (yukseklik yonunde detay)
    for s in (-1, 1):
        bs(mb, s * 0.6, s * 0.6, -5, 5, 0, 0, K["white"])


def rl_haybale(mb):
    # 2.2 x 2.2 x 2.6: yuvarlak saman balyasi, ekseni Z; uclarda spiral sarim, govdede iki ip
    n = 16
    R = 1.07
    H = 2.6
    ring = [(R * math.cos(2 * math.pi * i / n), R * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        mb.face([(ring[i][0], ring[i][1], 0), (ring[j][0], ring[j][1], 0), (ring[j][0], ring[j][1], H), (ring[i][0], ring[i][1], H)],
                K["hay"] if i % 3 else K["hay_d"], away=(0, 0, H / 2))
    radii = [R, 0.8, 0.53, 0.27, 0.0]
    for z, sg in ((H, 1), (0.0, -1)):
        for k in range(len(radii) - 1):
            ra, rb = radii[k], radii[k + 1]
            for i in range(n):
                j = (i + 1) % n
                t0 = 2 * math.pi * i / n
                t1 = 2 * math.pi * j / n
                dark = ((i - 3 * k) % n) in (0, 1)
                col = K["hay_d"] if dark else K["hay"]
                pts = [(ra * math.cos(t0), ra * math.sin(t0), z), (ra * math.cos(t1), ra * math.sin(t1), z),
                       (rb * math.cos(t1), rb * math.sin(t1), z), (rb * math.cos(t0), rb * math.sin(t0), z)]
                mb.face(pts, col, hint=(0, 0, sg))
    for z in (0.78, 1.72):
        cyl(mb, 0, 0, z, z + 0.1, 1.1, 1.1, n, K["rope"])


def rl_gantry_post(mb):
    # 1.2 x 1.2 x 12: kutu profil celik ayak, taban plakasi, altta ikaz bandi
    b2(mb, -0.6, 0.6, -0.6, 0.6, 0, 0.1, K["steel_dd"], top=K["steel_d"])
    banded_sides(mb, 0.4, [(0.1, 0.3, K["steel_d"]), (0.3, 2.2, "stripe"), (2.2, 11.85, K["steel_d"])], 0.35)
    # alt yuz taban plakasinin ustune oturuyor (gorunmez) ve ayak kirislerinin alt kapaklariyla cakisiyordu: cizilmez
    mb.face([(-0.4, -0.4, 11.85), (0.4, -0.4, 11.85), (0.4, 0.4, 11.85), (-0.4, 0.4, 11.85)], K["steel_d"], hint=(0, 0, 1))
    for sx in (-1, 1):
        for sy in (-1, 1):
            bs(mb, sx * 0.4, sx * 0.48, sy * 0.4, sy * 0.48, 2.2, 11.85, K["steel_dd"])
    b2(mb, -0.6, 0.6, -0.6, 0.6, 11.85, 12.0, K["steel_dd"], top=K["steel_d"])
    for a in range(4):
        t = math.pi / 2 * a
        c, s = math.cos(t), math.sin(t)
        beam(mb, (0.4 * c, 0.4 * s, 0.1), (0.4 * c, 0.4 * s, 0.6), 0.04, K["steel_dd"], h=0.3)


def rl_gantry(mb):
    # 1.2 x 10 x 1.2: kutu profil kiris, boyuna ince bantlar; boyuna gerilir: Y'de tekrar yok
    P = [(-0.6, 0.0), (0.6, 0.0), (0.6, 0.07), (0.54, 0.07), (0.54, 0.52), (0.54, 0.58), (0.54, 0.62), (0.54, 0.68),
         (0.54, 1.13), (0.6, 1.13), (0.6, 1.2), (-0.6, 1.2), (-0.6, 1.13), (-0.54, 1.13), (-0.54, 0.68), (-0.54, 0.62),
         (-0.54, 0.58), (-0.54, 0.52), (-0.54, 0.07), (-0.6, 0.07)]

    def cf(e, s):
        if e in (5, 15):
            return K["hz_y"]
        if e in (4, 6, 14, 16):
            return K["steel_d"]
        if e in (0, 1, 2, 8, 9, 10, 11, 12, 18, 19):
            return K["steel"]
        return K["steel_dd"]
    ext_y(mb, P, [-5.0, 5.0], cf, cap0=K["steel_dd"], cap1=K["steel_dd"])


def ring_square(mb, cx, cz, hx, hz, R, n, y, col):
    # duz on yuzde yuvarlak delik: kare (hx, hz) ile R yaricapli cember arasini doldurur
    ca = math.atan2(hz, hx)
    corners = [(ca, (hx, hz)), (math.pi - ca, (-hx, hz)), (math.pi + ca, (-hx, -hz)), (2 * math.pi - ca, (hx, -hz))]

    def sq(t):
        c, s = math.cos(t), math.sin(t)
        k = min(hx / abs(c) if abs(c) > 1e-9 else 1e9, hz / abs(s) if abs(s) > 1e-9 else 1e9)
        return (c * k, s * k)
    for i in range(n):
        t0 = 2 * math.pi * i / n
        t1 = 2 * math.pi * (i + 1) / n
        p = [(R * math.cos(t0), R * math.sin(t0)), sq(t0)]
        for a, c in corners:
            if t0 < a < t1:
                p.append(c)
        p += [sq(t1), (R * math.cos(t1), R * math.sin(t1))]
        mb.face([(cx + q[0], y, cz + q[1]) for q in p], col, hint=(0, 1, 0))


def rl_housing(mb):
    # 5 x 2 x 13: dev trafik isigi govdesi; on (+Y) yuzde Z +4/0/-4'te 3.2 m capli uc lamba yuvasi, ustlerinde siperlik
    X = 2.5
    YB = -1.0
    YF = 0.6
    H = 13.0
    b2(mb, -X, X, YB, YF, 0, H, K["blk"], top=K["blk2"], skip=("+y", "-y"))
    # arka yuz: ortadaki baglanti kutusu paneli (frame) ve cevresi (blk) ayri yuzler; ust uste binmez
    for x0, x1, z0, z1, col in ((-X, X, 0.0, 5.5, K["blk"]), (-X, X, 7.5, H, K["blk"]), (-X, -1.2, 5.5, 7.5, K["blk"]),
                                (1.2, X, 5.5, 7.5, K["blk"]), (-1.2, 1.2, 5.5, 7.5, K["frame"])):
        mb.face([(x0, YB, z0), (x1, YB, z0), (x1, YB, z1), (x0, YB, z1)], col, hint=(0, -1, 0))
    for z0, z1 in ((0.0, 0.5), (12.5, 13.0)):
        mb.face([(-X, YF, z0), (X, YF, z0), (X, YF, z1), (-X, YF, z1)], K["frame"], hint=(0, 1, 0))
    R = 1.6
    n = 24
    for cz in (2.5, 6.5, 10.5):
        ring_square(mb, 0, cz, X, 2.0, R, n, YF, K["frame"])
        rg = [(R * math.cos(2 * math.pi * i / n), R * math.sin(2 * math.pi * i / n)) for i in range(n)]
        yd = YF - 0.35
        for i in range(n):
            j = (i + 1) % n
            tm = 2 * math.pi * (i + 0.5) / n
            mb.face([(rg[i][0], YF, cz + rg[i][1]), (rg[j][0], YF, cz + rg[j][1]), (rg[j][0], yd, cz + rg[j][1]), (rg[i][0], yd, cz + rg[i][1])],
                    K["blk2"], hint=(-math.cos(tm), 0, -math.sin(tm)))
        mb.face([(p[0], yd, cz + p[1]) for p in rg], K["hole"], hint=(0, 1, 0))
        m = n // 2 + 2
        for i in range(-1, m - 1):
            t0 = 2 * math.pi * i / n
            t1 = 2 * math.pi * (i + 1) / n
            pts = [(1.64 * math.cos(t0), cz + 1.64 * math.sin(t0)), (1.78 * math.cos(t0), cz + 1.78 * math.sin(t0)),
                   (1.78 * math.cos(t1), cz + 1.78 * math.sin(t1)), (1.64 * math.cos(t1), cz + 1.64 * math.sin(t1))]
            prismY(mb, pts, YF, YF + 0.4, K["blk2"])


def rl_stand(mb):
    # 16 x 16 x 2: iki kademeli yuvarlak koseli kaide, kenarinda kirmizi-beyaz bant
    p1 = densify(rsq(8.0, 2.0), 1.0)
    wall_ring(mb, p1, [(0.0, 0.75, K["cream"]), (1.05, 1.2, K["cream"])], alt=(0.75, 1.05, K["red"], K["white"]))
    mb.face([(p[0], p[1], 0.0) for p in p1], K["beige"], hint=(0, 0, -1))
    mb.face([(p[0], p[1], 1.2) for p in p1], K["beige"], hint=(0, 0, 1))
    p2 = densify(rsq(6.5, 1.5), 1.6)
    wall_ring(mb, p2, [(1.2, 1.85, K["sand_l"]), (1.85, 2.0, K["cream"])])
    mb.face([(p[0], p[1], 2.0) for p in p2], K["sand_l"], hint=(0, 0, 1))


def rl_watcher_body(mb):
    # 7 x 7 x 16: dev gozcu bebegin govdesi (kafa yok), onu +Y; turuncu kolsuz kalos elbise, sari tisort,
    # beyaz corapli bacaklar, ustte sari yuvarlak yaka (ust yuzu duz)
    n = 24
    for sx in (-1, 1):
        x = sx * 1.0
        b2(mb, x - 0.5, x + 0.5, -0.55, 0.95, 0.0, 0.45, K["blk"], top=K["blk2"])
        cyl(mb, x, 0, 0.45, 2.3, 0.55, 0.55, 10, K["white"], top=K["white"])
        cyl(mb, x, 0, 2.3, 4.6, 0.55, 0.55, 10, K["skin"])
    prof = [(0.0, 4.3), (3.4, 4.3), (3.5, 4.6), (3.0, 6.6), (2.45, 8.8), (2.05, 10.6), (1.8, 12.3), (1.55, 12.3),
            (1.8, 12.4), (1.95, 13.5), (1.4, 14.4), (0.0, 14.4)]
    cols = [K["orange"], K["orange"], K["orange"], K["orange"], K["orange"], K["orange"], K["orange"], K["yellow"],
            K["yellow"], K["yellow"], K["yellow"]]
    revolve(mb, prof, n, cols)
    # askilar ve dugmeler (on yuz +Y)
    for sx in (-1, 1):
        bs(mb, sx * 0.6, sx * 1.0, 1.55, 1.8, 12.3, 13.4, K["orange"])
        b2(mb, sx * 0.55 - 0.14, sx * 0.55 + 0.14, 1.9, 2.02, 11.0, 11.28, K["yellow"])
    # kollar (govdeye yapisik): kisa sari kollu, ten rengi kol, el
    for sx in (-1, 1):
        sh = (sx * 1.95, 0.0, 13.3)
        el = (sx * 2.2, 0.15, 12.4)
        hd = (sx * 2.4, 0.3, 9.9)
        tube(mb, sh, el, 0.5, 8, K["yellow"])
        tube(mb, el, hd, 0.42, 8, K["skin"])
        tube(mb, (hd[0], hd[1], hd[2] + 0.1), (hd[0], hd[1] + 0.05, hd[2] - 0.6), 0.36, 8, K["skin"])
    cyl(mb, 0, 0, 14.4, 15.25, 0.75, 0.75, 12, K["skin"])
    cyl(mb, 0, 0, 15.25, 16.0, 1.6, 1.6, n, K["yellow"], top=K["yellow"])


def rl_watcher_head(mb):
    # 8 x 8 x 8: kafa, yuzu -Y; ten rengi, siyah kut sac + kahkul, ense tamamen sac;
    # goz yuvalari X +-1.6, Z +0.3'te hafif cukur ve koyu; kucuk burun, basit agiz
    nseg = 32
    nlat = 24
    eyes = [(-1.6, 0.3), (1.6, 0.3)]

    def region(nv):
        p = nv * 4.0
        front = nv.y < -0.2
        if p.z > 1.05:
            return "hair"
        if not front and p.z > -1.9:
            return "hair"
        if front and abs(p.x) > 2.95 and p.z > -1.9:
            return "hair"
        return "skin"

    def eye_d(p):
        return min(math.hypot(p.x - ex, p.z - ez) for ex, ez in eyes)

    def pos(nv):
        r = 3.85 if (region(nv) == "skin" and nv.y < -0.3) else 4.0
        p = nv * r
        if nv.y < -0.3:
            d = eye_d(p)
            if d < 0.62:
                r -= 0.16 * (1.0 - d / 0.62)
                p = nv * r
        return p
    dirs = []
    for k in range(nlat + 1):
        la = math.radians(-90 + 180.0 * k / nlat)
        dirs.append([Vector((math.cos(la) * math.sin(2 * math.pi * i / nseg), -math.cos(la) * math.cos(2 * math.pi * i / nseg),
                             math.sin(la))) for i in range(nseg)])
    P = [[pos(d) for d in row] for row in dirs]
    for k in range(nlat):
        for i in range(nseg):
            j = (i + 1) % nseg
            cn = (dirs[k][i] + dirs[k][j] + dirs[k + 1][j] + dirs[k + 1][i])
            if cn.length < 1e-6:
                cn = dirs[k][i]
            cn = cn.normalized()
            p = cn * 3.9
            front = cn.y < -0.3
            reg = region(cn)
            if front and eye_d(p) < 0.55:
                col = K["hole"]
            elif front and abs(p.x) < 0.8 and -1.95 < p.z < -1.4:
                col = K["mouth"]
            elif front and min(math.hypot(p.x - bx, p.z + 0.9) for bx in (-2.35, 2.35)) < 0.45:
                col = K["blush"]
            elif reg == "hair":
                col = K["hair"] if (i + k) % 5 else K["hair2"]
            else:
                col = K["skin"]
            mb.face([P[k][i], P[k][j], P[k + 1][j], P[k + 1][i]], col, away=(0, 0, 0))
    # burun: kucuk piramit, ucu y = -4.0
    base = [(-0.22, -3.62, -0.38), (0.22, -3.62, -0.38), (0.22, -3.62, -0.85), (-0.22, -3.62, -0.85)]
    tip = (0.0, -4.0, -0.72)
    for a in range(4):
        b = (a + 1) % 4
        mb.face([base[a], base[b], tip], K["skin"], away=(0, -3.7, -0.6))
    mb.face(base, K["skin"], hint=(0, 1, 0))


# ================================================================ 2) BOYA SAVASI
def paint_rim(mb):
    # 1.2 x 10 x 1.4: beyaz pahli plastik bariyer; ustte boydan boya mor serit, yanlarda seyrek dikey boya damlalari
    P = [(-0.6, 0.0), (0.6, 0.0), (0.6, 0.9), (0.35, 1.3), (0.25, 1.4), (-0.25, 1.4), (-0.35, 1.3), (-0.6, 0.9)]
    n = len(P)
    W = K["white"]
    drips = {1: [(-3.2, 0.36, 0.3, K["magenta"]), (0.9, 0.26, 0.55, K["p_blue"]), (3.6, 0.4, 0.18, K["p_yel"])],
             7: [(-1.6, 0.3, 0.42, K["p_grn"]), (2.4, 0.34, 0.25, K["magenta"])]}
    chamf = {1: (2, 3), 7: (6, 5)}

    def hint_of(e):
        a = P[e]
        b = P[(e + 1) % n]
        return (b[1] - a[1], 0, -(b[0] - a[0]))

    def strip(e, ya, yb, col):
        a = P[e]
        b = P[(e + 1) % n]
        mb.face([(a[0], ya, a[1]), (b[0], ya, b[1]), (b[0], yb, b[1]), (a[0], yb, a[1])], col, hint=hint_of(e))
    for e in (0, 4):
        strip(e, -5.0, 5.0, K["purple"] if e == 4 else K["steel_l"])
    for side in (1, 7):
        x = P[side][0]
        ds = sorted(drips[side])
        ys = [-5.0]
        for yc, w, ze, col in ds:
            ys += [yc - w / 2, yc + w / 2]
        ys.append(5.0)
        di = {}
        for idx, (yc, w, ze, col) in enumerate(ds):
            di[1 + 2 * idx] = (yc, ze, col)
        for s in range(len(ys) - 1):
            ya, yb = ys[s], ys[s + 1]
            hs = hint_of(side)
            if s in di:
                yc, ze, col = di[s]
                tip = ze + 0.14
                mb.face([(x, ya, 0.0), (x, yb, 0.0), (x, yb, tip), (x, yc, ze), (x, ya, tip)], W, hint=hs)
                mb.face([(x, ya, tip), (x, yc, ze), (x, yb, tip), (x, yb, 0.9), (x, ya, 0.9)], col, hint=hs)
                for e in chamf[side]:
                    strip(e, ya, yb, col)
            else:
                mb.face([(x, ya, 0.0), (x, yb, 0.0), (x, yb, 0.9), (x, ya, 0.9)], W, hint=hs)
                for e in chamf[side]:
                    strip(e, ya, yb, W)
    mb.face([(p[0], -5.0, p[1]) for p in P], W, hint=(0, -1, 0))
    mb.face([(p[0], 5.0, p[1]) for p in P], W, hint=(0, 1, 0))


def open_sector(mb, r0, r1, t0, t1, z0, z1, col, top=True, bottom=True):
    p = [(r0 * math.cos(t0), r0 * math.sin(t0)), (r1 * math.cos(t0), r1 * math.sin(t0)),
         (r1 * math.cos(t1), r1 * math.sin(t1)), (r0 * math.cos(t1), r0 * math.sin(t1))]
    p = ccw(p)
    for i in range(4):
        a = p[i]
        b = p[(i + 1) % 4]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(b[1] - a[1], a[0] - b[0], 0))
    if top:
        mb.face([(q[0], q[1], z1) for q in p], col, hint=(0, 0, 1))
    if bottom:
        mb.face([(q[0], q[1], z0) for q in p], col, hint=(0, 0, -1))


def paint_pot(mb):
    # 4 x 4 x 4: dev boya kutusu, ekseni dik; gumus teneke, beyaz etiket bandi, tasan cok renkli kalin damlalar,
    # acik kapak kenari ve tutma kolu
    n = 16
    cyl(mb, 0, 0, 0.0, 0.12, 1.9, 1.9, n, K["steel"], top=K["steel"])
    cyl(mb, 0, 0, 0.12, 1.2, 1.85, 1.85, n, K["silver"], bottom=False, top=K["silver"])
    cyl(mb, 0, 0, 1.2, 2.6, 1.85, 1.85, n, K["white"], bottom=False, top=K["white"])
    cyl(mb, 0, 0, 2.6, 3.5, 1.85, 1.85, n, K["silver"], bottom=False, top=K["silver"])
    revolve(mb, [(1.62, 3.5), (2.0, 3.5), (2.0, 3.72), (1.62, 3.72), (1.62, 3.5)], n, [K["steel"], K["silver_l"], K["silver_l"], K["steel"]])
    pc = [K["p_red"], K["p_blue"], K["p_yel"], K["p_grn"]]
    for q in range(4):
        sector(mb, 0.0001, 1.63, q * math.pi / 2, (q + 1) * math.pi / 2, 3.38, 3.58, pc[q])
    drips = [(0.3, 0.42, 1.6, 0), (1.25, 0.32, 2.3, 1), (2.1, 0.5, 1.1, 2), (3.0, 0.36, 2.6, 3), (3.9, 0.44, 1.8, 0),
             (4.75, 0.3, 2.9, 2), (5.55, 0.4, 2.0, 1)]
    for t, w, ze, c in drips:
        col = pc[c]
        # damla govdesi kenar kapaginin altinda (3.72) biter: yan yuzleri kapagin yan yuzleriyle, ust yuzu kenar ustuyle cakismaz
        open_sector(mb, 1.83, 1.97, t - w / 2, t + w / 2, ze, 3.72, col, top=False)
        # damla ucu: ic yuzu govdenin ic yuzuyle ayni duzlemde olmasin diye 3 cm iceride (teneke icinde, gorunmez)
        sector(mb, 1.8, 1.99, t - w * 0.38, t + w * 0.38, ze - 0.22, ze + 0.15, col, top=col)
        sector(mb, 1.6, 2.0, t - w / 2, t + w / 2, 3.72, 3.8, col, top=col)
    pts = [(1.95 * math.cos(math.pi * k / 10), 0.0, 3.72 + 0.26 * math.sin(math.pi * k / 10)) for k in range(11)]
    # kol: tek parca gonyelenmis kare profil (ayri kirislerin yan yuzleri eklem yerlerinde ust uste biniyordu)
    hw = 0.035
    sec = []
    for k in range(11):
        a = Vector(pts[max(k - 1, 0)])
        b = Vector(pts[min(k + 1, 10)])
        t = (b - a).normalized()
        nm = Vector((t.z, 0.0, -t.x))
        if 0 < k < 10:
            ts = (Vector(pts[k + 1]) - Vector(pts[k])).normalized()
            nm = nm / max(nm.dot(Vector((ts.z, 0.0, -ts.x))), 0.5)
        P = Vector(pts[k])
        sec.append([P + nm * hw + Vector((0, hw, 0)), P - nm * hw + Vector((0, hw, 0)),
                    P - nm * hw - Vector((0, hw, 0)), P + nm * hw - Vector((0, hw, 0))])
    for k in range(10):
        c = (Vector(pts[k]) + Vector(pts[k + 1])) / 2
        for i in range(4):
            j = (i + 1) % 4
            mb.face([sec[k][i], sec[k][j], sec[k + 1][j], sec[k + 1][i]], K["steel_d"], away=c)
    mb.face(sec[0], K["steel_d"], away=Vector(pts[1]))
    mb.face(sec[10], K["steel_d"], away=Vector(pts[9]))
    for sx in (-1, 1):
        b2(mb, sx * 1.86 - 0.06, sx * 1.86 + 0.06, -0.12, 0.12, 3.3, 3.62, K["steel_d"])


# ================================================================ 3) DRIFT KRALI
def drift_floor(mb):
    # 304 x 236 x 1.0: koyu asfalt; birkac sig yama ve lastik izi lekesi
    def skids(mb):
        for cx, cy, r, a0, a1 in ((-90, 40, 22, 20, 150), (70, -50, 28, 200, 320), (10, 70, 18, -40, 80)):
            for off in (0.0, 1.7):
                rr = r + off
                for k in range(8):
                    t0 = math.radians(a0 + (a1 - a0) * k / 8)
                    t1 = math.radians(a0 + (a1 - a0) * (k + 1) / 8)
                    p = [(cx + rr * math.cos(t0), cy + rr * math.sin(t0)), (cx + (rr + 0.35) * math.cos(t0), cy + (rr + 0.35) * math.sin(t0)),
                         (cx + (rr + 0.35) * math.cos(t1), cy + (rr + 0.35) * math.sin(t1)), (cx + rr * math.cos(t1), cy + rr * math.sin(t1))]
                    mb.face([(q[0], q[1], 0.99) for q in p], K["skid"], hint=(0, 0, 1))
    flat_floor(mb, 152, 118, K["asph_d"], K["asph_dp"],
               ((-120, -80, 12, 8), (100, 90, 9, 14), (-30, -20, 14, 6), (40, 30, 8, 8), (130, -40, 7, 11), (-60, 95, 10, 5)), skids)


def drift_tyre_wall(mb):
    # 1.6 x 10 x 1.4: ust uste bantli lastik sirasi, yatay bantlarla; boyuna gerilir
    rows = [(0.0, 0.38), (0.45, 0.83), (0.9, 1.28)]
    bands = [(0.38, 0.45, K["white"]), (0.83, 0.9, K["red"]), (1.28, 1.4, K["white"])]
    right = []
    cols = []
    for (z0, z1), (b0, b1, bc) in zip(rows, bands):
        right += [(0.72, z0), (0.8, z0 + 0.08), (0.8, z1 - 0.08), (0.72, z1)]
        cols += [K["tyre_l"], K["tyre"], K["tyre_l"], K["tyre_l"]]
        right += [(0.74, b0), (0.74, b1)] if b1 < 1.39 else [(0.74, b0), (0.74, 1.4)]
        cols += [bc, K["tyre_l"]] if b1 < 1.39 else [bc, K["tyre"]]
    # sag taraf asagidan yukari, sol taraf yukaridan asagi
    pr = [(-0.72, 0.0)] + right[0:]
    P = []
    for p in right:
        P.append(p)
    left = [(-p[0], p[1]) for p in reversed(right)]
    P = right + left
    n = len(P)

    def cf(e, s):
        a = P[e]
        b = P[(e + 1) % n]
        zm = (a[1] + b[1]) / 2
        if abs(a[1] - b[1]) < 1e-6 and abs(zm - 1.4) < 1e-6:
            return K["tyre"]
        if abs(a[1] - b[1]) < 1e-6 and zm < 1e-6:
            return K["tyre"]
        for b0, b1, bc in bands:
            if b0 - 1e-6 <= min(a[1], b[1]) and max(a[1], b[1]) <= b1 + 1e-6 and abs(a[0]) < 0.745 and abs(b[0]) < 0.745 and abs(a[0] - b[0]) < 1e-6:
                return bc
        return K["tyre_l"] if abs(a[0] - b[0]) > 1e-6 else K["tyre"]
    ext_y(mb, P, [-5.0, 5.0], cf, cap0=K["tyre"], cap1=K["tyre"])


def drift_cone(mb):
    # 0.5 x 0.5 x 0.8: turuncu koni, iki beyaz reflektor bandi, kare siyah taban
    b2(mb, -0.25, 0.25, -0.25, 0.25, 0.0, 0.05, K["blk"], top=K["blk2"])
    prof = [(0.0, 0.05), (0.2, 0.05), (0.17, 0.25), (0.152, 0.35), (0.125, 0.48), (0.108, 0.56), (0.04, 0.8), (0.0, 0.8)]
    revolve(mb, prof, 12, [K["cone"], K["cone"], K["white"], K["cone"], K["white"], K["cone"], K["cone"]])


def drift_zone_post(mb):
    # 0.7 x 0.7 x 6: koyu celik direk, taban plakasi, ustte halka; tepe duz
    b2(mb, -0.35, 0.35, -0.35, 0.35, 0.0, 0.06, K["steel_dd"], top=K["steel_d"])
    # direk ve bilezik taban plakasina oturur: alt yuzleri gorunmez ve birbirleriyle cakisiyordu, cizilmez
    cyl(mb, 0, 0, 0.06, 6.0, 0.14, 0.14, 12, K["steel_dd"], top=K["steel_d"], bottom=False)
    cyl(mb, 0, 0, 0.06, 0.3, 0.2, 0.17, 12, K["steel_d"], bottom=False)
    revolve(mb, [(0.14, 5.5), (0.34, 5.55), (0.34, 5.65), (0.14, 5.7), (0.14, 5.5)], 16, [K["steel"], K["steel_l"], K["steel"], K["steel_d"]])


# ================================================================ 4) TRON
def tron_edge_wall(mb):
    # 1 x 10 x 3: siyah-lacivert panel duvar, iki ince camgobegi isik seridi, ince ust baslik; boyuna gerilir
    R = [(0.5, 0.0), (0.5, 0.22), (0.44, 0.28), (0.44, 1.0), (0.46, 1.0), (0.46, 1.07), (0.44, 1.07), (0.44, 2.0),
         (0.46, 2.0), (0.46, 2.07), (0.44, 2.07), (0.44, 2.8), (0.5, 2.85), (0.5, 3.0)]
    P = [(-0.5, 0.0)] + R + [(-p[0], p[1]) for p in reversed(R)][:-1]
    P = R + [(-p[0], p[1]) for p in reversed(R)]
    n = len(P)

    def cf(e, s):
        a = P[e]
        b = P[(e + 1) % n]
        if abs(a[0]) > 0.455 and abs(b[0]) > 0.455 and abs(a[0] - b[0]) < 1e-6 and 0.9 < a[1] < 2.2 and 0.9 < b[1] < 2.2:
            return K["cyan"]
        zm = (a[1] + b[1]) / 2
        if zm > 2.79:
            return K["t_navy2"]
        if zm < 0.29:
            return K["t_blk"]
        if 1.07 < zm < 2.0:
            return K["t_navy3"]
        return K["t_navy"]
    ext_y(mb, P, [-5.0, 5.0], cf, cap0=K["t_blk"], cap1=K["t_blk"])


# ================================================================ 5) AKROBASI YARISI
def banded_pole(mb, r, z0, z1, step, ca, cb, n=10):
    z = z0
    k = 0
    while z < z1 - 1e-6:
        zb = min(z1, z + step)
        cyl(mb, 0, 0, z, zb, r, r, n, ca if k % 2 == 0 else cb, bottom=(k == 0))
        z = zb
        k += 1


def stunt_takeoff(mb):
    # 0.55 x 0.55 x 4.4: turuncu isaret diregi, siyah-turuncu bantlar, ustte ok ucu
    b2(mb, -0.275, 0.275, -0.275, 0.275, 0.0, 0.06, K["blk"], top=K["blk2"])
    banded_pole(mb, 0.11, 0.06, 3.5, 0.43, K["orange"], K["blk"])
    prismY(mb, [(-0.275, 3.5), (0.275, 3.5), (0.0, 4.4)], -0.06, 0.06, K["orange"])
    prismY(mb, [(-0.12, 3.62), (0.12, 3.62), (0.0, 4.0)], 0.06, 0.075, K["blk"])
    prismY(mb, [(-0.12, 3.62), (0.12, 3.62), (0.0, 4.0)], -0.075, -0.06, K["blk"])


def stunt_landing(mb):
    # 0.55 x 0.55 x 5.2: yesil isaret diregi, beyaz bantlar, ustte halka
    b2(mb, -0.275, 0.275, -0.275, 0.275, 0.0, 0.06, K["blk"], top=K["blk2"])
    banded_pole(mb, 0.11, 0.06, 4.66, 0.46, K["green"], K["white"])
    m = 14
    cz = 4.93
    for k in range(m):
        t0 = 2 * math.pi * k / m
        t1 = 2 * math.pi * (k + 1) / m
        ro, ri = 0.275, 0.19
        pts = [(ri * math.cos(t0), cz + ri * math.sin(t0)), (ro * math.cos(t0), cz + ro * math.sin(t0)),
               (ro * math.cos(t1), cz + ro * math.sin(t1)), (ri * math.cos(t1), cz + ri * math.sin(t1))]
        prismY(mb, pts, -0.05, 0.05, K["green_l"] if k % 2 else K["green"])


def stunt_start_post(mb):
    # 0.7 x 0.7 x 6: camgobegi ve beyaz sporcu direk, taban plakasi
    b2(mb, -0.35, 0.35, -0.35, 0.35, 0.0, 0.1, K["white"], top=K["silver_l"])
    oc = octagon(0, 0, 0.24, 8, math.pi / 8)
    n = 8
    for i in range(n):
        a = oc[i]
        b = oc[(i + 1) % n]
        for z0, z1 in ((0.1, 2.0), (2.0, 2.3), (2.3, 4.2), (4.2, 4.5), (4.5, 5.8)):
            stripe = (z1 - z0) < 0.5
            col = K["white"] if (stripe or i in (1, 5)) else K["s_cyan"]
            mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(b[1] - a[1], a[0] - b[0], 0))
    mb.face([(p[0], p[1], 0.1) for p in oc], K["white"], hint=(0, 0, -1))
    b2(mb, -0.3, 0.3, -0.3, 0.3, 5.8, 6.0, K["white"], top=K["s_cyan_d"])


def stunt_start_banner(mb):
    # 15.1 x 0.4 x 1.0: sari-camgobegi pankart, ortada bos levha; iki uzun yuz bitmis
    b2(mb, -7.55, 7.55, -0.15, 0.15, 0.0, 1.0, K["s_cyan"])
    for s in (-1, 1):
        bs(mb, -7.55, 7.55, s * 0.15, s * 0.2, 0.0, 0.12, K["yellow"])
        bs(mb, -7.55, 7.55, s * 0.15, s * 0.2, 0.88, 1.0, K["yellow"])
        for x0 in (-7.55, 7.43):
            bs(mb, x0, x0 + 0.12, s * 0.15, s * 0.2, 0.12, 0.88, K["yellow"])
        bs(mb, -3.0, 3.0, s * 0.15, s * 0.18, 0.22, 0.78, K["white"])
        for xc in (-5.6, 5.6):
            prismY(mb, [(xc - 0.6, 0.3), (xc + 0.0, 0.3), (xc + 0.6, 0.5), (xc + 0.0, 0.7), (xc - 0.6, 0.7), (xc + 0.0, 0.5)],
                   *(sorted((s * 0.15, s * 0.18))), K["yellow"])


def stunt_checkpoint(mb):
    # 0.45 x 0.45 x 4.8: camgobegi govde, tepede sari baslik
    b2(mb, -0.2, 0.2, -0.2, 0.2, 0.0, 0.05, K["steel_d"], top=K["steel"])
    cyl(mb, 0, 0, 0.05, 4.4, 0.12, 0.12, 10, K["s_cyan"])
    oc = octagon(0, 0, 0.225 / math.cos(math.pi / 8), 8, math.pi / 8)
    pprism(mb, oc, 4.4, 4.62, K["yellow"])
    pprism(mb, octagon(0, 0, 0.17, 8, math.pi / 8), 4.62, 4.8, K["yellow"], top=K["hz_y"])


# ================================================================ 6) MAYIN TARLASI
def sandbag(mb, cx, cy, lx, ly, z0, h, col, c=0.07):
    pts = [(cx - lx / 2 + c, cy - ly / 2), (cx + lx / 2 - c, cy - ly / 2), (cx + lx / 2, cy - ly / 2 + c), (cx + lx / 2, cy + ly / 2 - c),
           (cx + lx / 2 - c, cy + ly / 2), (cx - lx / 2 + c, cy + ly / 2), (cx - lx / 2, cy + ly / 2 - c), (cx - lx / 2, cy - ly / 2 + c)]
    inner = [(cx + (p[0] - cx) * 0.85, cy + (p[1] - cy) * 0.8) for p in pts]
    # yalnizca yan yuzler: alt yuz (zeminde / alttaki sirada) ve omuz hizasindaki kapak (torbanin icinde) gorunmez,
    # ic ice gecen torbalarda birbirleriyle cakisiyordu
    for i in range(8):
        a, b = pts[i], pts[(i + 1) % 8]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z0 + h * 0.7), (a[0], a[1], z0 + h * 0.7)], col, away=(cx, cy, z0))
    for i in range(8):
        a, b = pts[i], pts[(i + 1) % 8]
        ai, bi = inner[i], inner[(i + 1) % 8]
        mb.face([(a[0], a[1], z0 + h * 0.7), (b[0], b[1], z0 + h * 0.7), (bi[0], bi[1], z0 + h), (ai[0], ai[1], z0 + h)], col,
                away=(cx, cy, z0))
    mb.face([(p[0], p[1], z0 + h) for p in inner], col, hint=(0, 0, 1))


def mine_arch_post(mb):
    # 1.5 x 1.5 x 8: kum torbalariyla desteklenmis beton kolon; altta torba yigini, ortada ikaz bandi, ustte duz baslik
    banded_sides(mb, 0.45, [(0.0, 3.5, K["conc"]), (3.5, 4.5, "stripe"), (4.5, 7.55, K["conc"])], 0.3)
    mb.face([(-0.45, -0.45, 0.0), (0.45, -0.45, 0.0), (0.45, 0.45, 0.0), (-0.45, 0.45, 0.0)], K["conc_d"], hint=(0, 0, -1))
    b2(mb, -0.75, 0.75, -0.75, 0.75, 7.55, 8.0, K["conc_d"], top=K["conc"])
    b2(mb, -0.6, 0.6, -0.6, 0.6, 7.4, 7.55, K["conc_d"])
    rows = [(0.0, 0.75, 0.0), (0.3, 0.72, 0.18), (0.6, 0.66, 0.0), (0.9, 0.6, 0.18)]
    for r, (z0, h, off) in enumerate(rows):
        for side in range(4):
            for k, u in enumerate((-0.38 + off, 0.38 + off) if off == 0 else (-0.36, 0.36)):
                col = K["sand"] if (r + k + side) % 2 == 0 else K["khaki"]
                d = h - 0.15
                # yan 1/3 torbalari koselerde yan 0/2 torbalarina girer: pah ve ust yuz 5 mm farkli ki ayni duzlemde olmasinlar
                ex = {} if side % 2 == 0 else {"c": 0.08}
                hh = 0.3 if side % 2 == 0 else 0.305
                if side == 0:
                    sandbag(mb, u * h / 0.75, d, 0.7 * h / 0.75, 0.3, z0, hh, col, **ex)
                elif side == 1:
                    sandbag(mb, -d, u * h / 0.75, 0.3, 0.7 * h / 0.75, z0, hh, col, **ex)
                elif side == 2:
                    sandbag(mb, -u * h / 0.75, -d, 0.7 * h / 0.75, 0.3, z0, hh, col, **ex)
                else:
                    sandbag(mb, d, -u * h / 0.75, 0.3, 0.7 * h / 0.75, z0, hh, col, **ex)


# ---------------------------------------------------------------- ANA AKIS
PARTS = [
    ("RedLightFloor", rl_floor, (42, 430, 1.0)),
    ("RedLightWall", rl_wall, (1.2, 10, 2.4)),
    ("RedLightHayBale", rl_haybale, (2.2, 2.2, 2.6)),
    ("RedLightGantryPost", rl_gantry_post, (1.2, 1.2, 12)),
    ("RedLightGantry", rl_gantry, (1.2, 10, 1.2)),
    ("RedLightHousing", rl_housing, (5, 2, 13)),
    ("RedLightStand", rl_stand, (16, 16, 2)),
    ("RedLightWatcherBody", rl_watcher_body, (7, 7, 16)),
    ("RedLightWatcherHead", rl_watcher_head, (8, 8, 8)),
    ("PaintRim", paint_rim, (1.2, 10, 1.4)),
    ("PaintPot", paint_pot, (4, 4, 4)),
    ("DriftFloor", drift_floor, (304, 236, 1.0)),
    ("DriftTyreWall", drift_tyre_wall, (1.6, 10, 1.4)),
    ("DriftCone", drift_cone, (0.5, 0.5, 0.8)),
    ("DriftZonePost", drift_zone_post, (0.7, 0.7, 6)),
    ("TronEdgeWall", tron_edge_wall, (1, 10, 3)),
    ("StuntTakeoffBeacon", stunt_takeoff, (0.55, 0.55, 4.4)),
    ("StuntLandingBeacon", stunt_landing, (0.55, 0.55, 5.2)),
    ("StuntStartPost", stunt_start_post, (0.7, 0.7, 6)),
    ("StuntStartBanner", stunt_start_banner, (15.1, 0.4, 1.0)),
    ("StuntCheckpointPost", stunt_checkpoint, (0.45, 0.45, 4.8)),
    ("MineArchPost", mine_arch_post, (1.5, 1.5, 8)),
]
TRI_MAX = {"RedLightFloor": 300, "DriftFloor": 300}
CAM_DIR = {"RedLightWatcherHead": (0.55, -1.0, 0.25), "RedLightWatcherBody": (0.5, 1.0, 0.35), "RedLightHousing": (0.45, 1.0, 0.2),
           "StuntStartBanner": (0.25, 1.0, 0.3)}


# REMAINING_KEYS="A,B": yalnizca bu anahtarlar disa aktarilir ve render edilir (hepsi yine kurulur, .blend ve rapor tam kalir)
ONLY = set(k.strip() for k in os.environ.get("REMAINING_KEYS", "").split(",") if k.strip())


def selected(key):
    return not ONLY or key in ONLY


def export_all(objs):
    os.makedirs(OUT_FBX, exist_ok=True)
    for key, ob, dims, raw, rc in objs:
        if not selected(key):
            continue
        loc = ob.location.copy()
        ob.location = (0, 0, 0)
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT_FBX, key + ".fbx"), use_selection=True, object_types={"MESH"},
                                 apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                                 bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE",
                                 add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
        ob.location = loc


def render_all(objs):
    os.makedirs(OUT_REN, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 24
    try:
        sc.cycles.use_denoising = False
    except Exception:
        pass
    sc.render.resolution_x = 512
    sc.render.resolution_y = 512
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("RemWorld")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.66, 0.72, 0.78, 1.0)
    bg.inputs[1].default_value = 0.55
    sc.world = w
    gm = bpy.data.meshes.new("Ground")
    gm.from_pydata([(-600, -600, 0), (600, -600, 0), (600, 600, 0), (-600, 600, 0)], [], [(0, 1, 2, 3)])
    gm.update()
    g = bpy.data.objects.new("Ground", gm)
    sc.collection.objects.link(g)
    g.location = (0, 0, -0.005)
    mat = bpy.data.materials.new("GroundMat")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.7, 0.7, 0.7, 1.0)
    bsdf.inputs["Roughness"].default_value = 1.0
    gm.materials.append(mat)
    ld = bpy.data.lights.new("Sun", "SUN")
    ld.energy = 3.4
    ld.angle = 0.02
    sun = bpy.data.objects.new("Sun", ld)
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(-32), 0, math.radians(28))
    cd = bpy.data.cameras.new("Cam")
    cd.type = "ORTHO"
    cd.clip_end = 4000
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    for key, ob, dims, raw, rc in objs:
        ob.hide_render = True
    for key, ob, dims, raw, rc in objs:
        if not selected(key):
            continue
        loc = ob.location.copy()
        ob.hide_render = False
        ob.location = (0, 0, dims[2] / 2)
        diag = math.sqrt(dims[0] ** 2 + dims[1] ** 2 + dims[2] ** 2)
        ctr = Vector((0, 0, dims[2] / 2))
        d = Vector(CAM_DIR.get(key, (0.8, 1.0, 0.75))).normalized()
        cam.location = ctr + d * diag * 2.0
        cam.rotation_euler = (ctr - cam.location).to_track_quat("-Z", "Y").to_euler()
        cd.ortho_scale = diag * 1.1
        sc.render.filepath = os.path.join(OUT_REN, "remaining_" + key + ".png")
        bpy.ops.render.render(write_still=True)
        ob.hide_render = True
        ob.location = loc


def color_centroid(ob, hexcol):
    # verilen renk hucresine oturan yuzlerin agirlik merkezi (goz yuvasi denetimi icin)
    me = ob.data
    cx, cy = A.cell_of(hexcol)
    uvl = me.uv_layers.active.data
    pts = []
    for p in me.polygons:
        u, v = uvl[p.loop_indices[0]].uv
        if int(u * 16) == cx and int(v * 16) == cy:
            pts.append(p.center.copy())
    return pts


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
        print("BUILT", key)
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    new_cells = A.finish(OUT_BLEND)
    export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = check_mesh(ob)
        d = [round(ob.dimensions[i], 4) for i in range(3)]
        e = {"key": key, "target": list(dims), "measured": d, "raw_before_fit": [round(r, 3) for r in raw],
             "raw_dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)],
             "within_1pct": all(abs(d[i] / dims[i] - 1) <= 0.01 for i in range(3)),
             "tris": tris, "tris_ok": 20 <= tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok,
             "materials": [m.name for m in ob.data.materials]}
        if key == "RedLightWatcherHead":
            pts = color_centroid(ob, K["hole"])
            L = [p for p in pts if p.x < 0]
            R = [p for p in pts if p.x > 0]
            if L and R:
                cl = sum(L, Vector()) / len(L)
                cr = sum(R, Vector()) / len(R)
                e["eye_sockets"] = [[round(c.x, 2), round(c.y, 2), round(c.z, 2)] for c in (cl, cr)]
        rep.append(e)
    snapped = {("#" + k).upper(): ("#" + v).upper() for k, v in BF._SNAP.items() if k != v}
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "palette_cells_added": {k: list(v) for k, v in (new_cells or {}).items()},
                   "palette_note": "Palet dolu (bos hucre yok); renkler en yakin mevcut hucreye oturtuldu, palet degismedi.",
                   "snapped_colors": snapped, "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)
    try:
        render_all(objs)
        print("RENDERS_DONE")
    except Exception as e:
        print("RENDER_FAILED", repr(e))


if __name__ == "__main__":
    main()
