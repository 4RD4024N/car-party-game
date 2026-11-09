# -*- coding: utf-8 -*-
# build_traffic.py - "TRAFIKTE SAKLAMBAC" modu sehir parcalari (16 FBX)
# Calistir: blender -b --factory-startup --python ArtSource/Party/_build/build_traffic.py
# Cikti:
#   Assets/_Game/Art/Resources/Party/<Anahtar>.fbx
#   ArtSource/Party/Traffic.blend
#   ArtSource/Renders/traffic_<Anahtar>.png
#   ArtSource/Party/_build/traffic_report.json
# Sadece bazi parcalar: TRAFFIC_KEYS=TrafficTowerA,TrafficShop (virgulle). Bu durumda Traffic.blend yazilmaz,
# rapor ilgili anahtarlar icin guncellenir.
import bpy, bmesh, math, os, sys, json
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as A

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Resources", "Party")
OUT_REN = os.path.join(BASE, "ArtSource", "Renders")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Party", "Traffic.blend")
OUT_REPORT = os.path.join(HERE, "traffic_report.json")

K = {
    "cream": "#EBDDBE", "cream_l": "#F4ECD8", "sand": "#E2CFA3", "brick": "#B5553C", "brick_d": "#8F4230",
    "stone": "#D8D1BE", "stone_d": "#B5AD98", "white": "#EFEFEA",
    "conc": "#B9B8B0", "conc_d": "#8E8D86", "conc_l": "#D0CFC8", "curb": "#4A4F57",
    "gray_l": "#C9CDD2", "gray_m": "#9AA1A9", "gray_d": "#5A5F66", "gray_dd": "#33373D",
    "glass": "#3B4F60", "glassb": "#46657D", "lobby": "#5F8FAE", "door": "#2A3A47",
    "roof": "#8A8D92", "roof_d": "#62666C",
    "terra": "#C46A45", "terra_d": "#9C4F32", "sage": "#9DB08A",
    "blue": "#2F5E9E", "blue_l": "#8FB4D9", "beacon": "#2E7DFF",
    "red": "#D9453A", "yellow": "#F2C230", "green": "#3FAF5B",
    "lamp": "#FFE9A8", "hz_y": "#F2C230", "hz_k": "#2B2B2B", "metal": "#8F979F", "metal_l": "#B6BDC4",
    "leaf1": "#5E9B4F", "leaf2": "#78B35E", "leaf3": "#4A8442", "trunk": "#7A5A3C",
    "hedge": "#4F8F45", "hedge_m": "#5C9E4D", "hedge_t": "#6FAE59", "water": "#79C3E8",
    "wood": "#B07A45", "wood_l": "#C48D55", "park_blue": "#2A5FA8",
}


# ---------------------------------------------------------------- z-fighting korumasi
class TMB(A.MB):
    # hide_down: bu z duzlemlerinde asagi bakan yatay yuzler uretilmez. Zemine (z=0) oturan kutularin
    # ve bir kademenin catisina oturan ust kademenin alt yuzleri hep gizlidir; ust uste binen bu
    # es-duzlemli alt yuzler z-fighting sayilir. Yan yuzler z0'a indigi icin olculer degismez.
    def __init__(self, hide_down=(0.0,)):
        super().__init__()
        self.hide_down = tuple(hide_down)

    def face(self, pts, color, hint=None, away=None):
        z = pts[0][2]
        if all(abs(p[2] - z) < 1e-6 for p in pts) and any(abs(z - h) < 1e-6 for h in self.hide_down):
            down = (hint[2] < 0) if hint is not None else (away is not None and away[2] > z)
            if down:
                return None
        return super().face(pts, color, hint, away)


# ---------------------------------------------------------------- temel sekiller
def b2(mb, x0, x1, y0, y1, z0, z1, col, top=None, skip=(), bot=None):
    if x1 - x0 < 1e-5 or y1 - y0 < 1e-5 or z1 - z0 < 1e-5:
        return
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    sk = set(skip)
    if "+z" not in sk:
        mb.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col, away=c)
    if "-z" not in sk:
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], bot or col, away=c)
    if "+x" not in sk:
        mb.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], col, away=c)
    if "-x" not in sk:
        mb.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], col, away=c)
    if "+y" not in sk:
        mb.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], col, away=c)
    if "-y" not in sk:
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], col, away=c)


def ccw(pts):
    a = 0.0
    n = len(pts)
    for i in range(n):
        x0, y0 = pts[i][0], pts[i][1]
        x1, y1 = pts[(i + 1) % n][0], pts[(i + 1) % n][1]
        a += x0 * y1 - x1 * y0
    return list(pts) if a > 0 else list(reversed(pts))


def pprism(mb, pts, z0, z1, col, top=None, bottom=True):
    pts = ccw(pts)
    n = len(pts)
    for i in range(n):
        a = pts[i]
        b = pts[(i + 1) % n]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col,
                hint=(b[1] - a[1], a[0] - b[0], 0))
    mb.face([(p[0], p[1], z1) for p in pts], top or col, hint=(0, 0, 1))
    if bottom:
        mb.face([(p[0], p[1], z0) for p in pts], col, hint=(0, 0, -1))


def cyl(mb, cx, cy, z0, z1, r0, r1, n, col, top=None, rot=0.0, bottom=True, bcol=None):
    ra = [(cx + r0 * math.cos(rot + 2 * math.pi * i / n), cy + r0 * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]
    rb = [(cx + r1 * math.cos(rot + 2 * math.pi * i / n), cy + r1 * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]
    zm = (z0 + z1) / 2
    for i in range(n):
        j = (i + 1) % n
        mb.face([(ra[i][0], ra[i][1], z0), (ra[j][0], ra[j][1], z0), (rb[j][0], rb[j][1], z1), (rb[i][0], rb[i][1], z1)],
                col, away=(cx, cy, zm))
    if r1 > 1e-6:
        mb.face([(p[0], p[1], z1) for p in rb], top or col, hint=(0, 0, 1))
    if bottom and r0 > 1e-6:
        mb.face([(p[0], p[1], z0) for p in ra], bcol or col, hint=(0, 0, -1))


def cylY(mb, cx, cz, y0, y1, r, n, col, cap=None):
    ring = [(cx + r * math.cos(2 * math.pi * i / n), cz + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    ym = (y0 + y1) / 2
    for i in range(n):
        j = (i + 1) % n
        mb.face([(ring[i][0], y0, ring[i][1]), (ring[j][0], y0, ring[j][1]), (ring[j][0], y1, ring[j][1]), (ring[i][0], y1, ring[i][1])],
                col, away=(cx, ym, cz))
    mb.face([(p[0], y1, p[1]) for p in ring], cap or col, hint=(0, 1, 0))
    mb.face([(p[0], y0, p[1]) for p in ring], col, hint=(0, -1, 0))


def revolve(mb, prof, n, cols, rot=0.0):
    # prof: (r, z) noktalari, kati cismin disi sagda kalacak sekilde (CCW) dolasilir
    for k in range(len(prof) - 1):
        a = prof[k]
        b = prof[k + 1]
        dr = b[0] - a[0]
        dz = b[1] - a[1]
        for i in range(n):
            t0 = rot + 2 * math.pi * i / n
            t1 = rot + 2 * math.pi * (i + 1) / n
            tm = (t0 + t1) / 2
            pts = [(a[0] * math.cos(t0), a[0] * math.sin(t0), a[1]), (a[0] * math.cos(t1), a[0] * math.sin(t1), a[1]),
                   (b[0] * math.cos(t1), b[0] * math.sin(t1), b[1]), (b[0] * math.cos(t0), b[0] * math.sin(t0), b[1])]
            mb.face(pts, cols[k], hint=(math.cos(tm) * dz, math.sin(tm) * dz, -dr))


def blob(mb, cx, cy, cz, rx, ry, rz, n, angs, cols, rot=0.0):
    rings = []
    for a in angs:
        ar = math.radians(a)
        rings.append([(cx + rx * math.cos(ar) * math.cos(rot + 2 * math.pi * i / n),
                       cy + ry * math.cos(ar) * math.sin(rot + 2 * math.pi * i / n),
                       cz + rz * math.sin(ar)) for i in range(n)])
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        zq = (r0[0][2] + r1[0][2]) / 2
        for i in range(n):
            j = (i + 1) % n
            mb.face([r0[i], r0[j], r1[j], r1[i]], cols[k % len(cols)], away=(cx, cy, zq))
    mb.face(rings[0], cols[0], hint=(0, 0, -1))
    mb.face(rings[-1], cols[-1], hint=(0, 0, 1))


# ---------------------------------------------------------------- cephe yardimcilari
class Side:
    # k: 0 = +Y (on), 1 = -X, 2 = -Y, 3 = +X.  u: cephe boyunca, w: merkezden disa mesafe
    def __init__(s, k, cx, cy, hx, hy):
        a = math.radians(90 + 90 * k)
        s.n = (int(round(math.cos(a))), int(round(math.sin(a))))
        s.t = (int(round(math.sin(a))), -int(round(math.cos(a))))
        s.hn = abs(s.n[0]) * hx + abs(s.n[1]) * hy
        s.ht = abs(s.t[0]) * hx + abs(s.t[1]) * hy
        s.cx = cx
        s.cy = cy

    def P(s, u, w, z):
        return (s.cx + s.t[0] * u + s.n[0] * w, s.cy + s.t[1] * u + s.n[1] * w, z)


_IN = {(0, 1): "-y", (0, -1): "+y", (1, 0): "-x", (-1, 0): "+x"}


def lb(mb, S, u0, u1, w0, w1, z0, z1, col, top=None, skip=(), full=False, bot=None):
    a = S.P(u0, w0, z0)
    b = S.P(u1, w1, z1)
    sk = set(skip)
    if not full:
        sk.add(_IN[S.n])
    b2(mb, min(a[0], b[0]), max(a[0], b[0]), min(a[1], b[1]), max(a[1], b[1]), z0, z1, col, top, sk, bot)


def lq(mb, S, u0, u1, w, z0, z1, col):
    mb.face([S.P(u0, w, z0), S.P(u1, w, z0), S.P(u1, w, z1), S.P(u0, w, z1)], col, hint=(S.n[0], S.n[1], 0))


def win(mb, S, uc, z0, z1, ww, w_wall, depth, fr, kframe, kglass, mull=0.0):
    u0 = uc - ww / 2
    u1 = uc + ww / 2
    lq(mb, S, u0, u1, w_wall + 0.02, z0, z1, kglass)
    lb(mb, S, u0 - fr, u0, w_wall, w_wall + depth, z0 - fr, z1 + fr, kframe)
    lb(mb, S, u1, u1 + fr, w_wall, w_wall + depth, z0 - fr, z1 + fr, kframe)
    lb(mb, S, u0, u1, w_wall, w_wall + depth, z1, z1 + fr, kframe)
    lb(mb, S, u0, u1, w_wall, w_wall + depth, z0 - fr, z0, kframe)
    if mull > 0:
        lb(mb, S, uc - mull / 2, uc + mull / 2, w_wall, w_wall + depth * 0.8, z0, z1, kframe)


def lextrude(mb, S, prof, u0, u1, col, capl=True, capr=True):
    # prof: (w, z) noktalari, cephe duzleminde kesit; u0..u1 arasi cekilir
    prof = ccw(prof)
    n = len(prof)
    for i in range(n):
        a = prof[i]
        b = prof[(i + 1) % n]
        ow = b[1] - a[1]
        oz = -(b[0] - a[0])
        mb.face([S.P(u0, a[0], a[1]), S.P(u1, a[0], a[1]), S.P(u1, b[0], b[1]), S.P(u0, b[0], b[1])], col,
                hint=(S.n[0] * ow, S.n[1] * ow, oz))
    if capl:
        mb.face([S.P(u0, w, z) for (w, z) in prof], col, hint=(-S.t[0], -S.t[1], 0))
    if capr:
        mb.face([S.P(u1, w, z) for (w, z) in prof], col, hint=(S.t[0], S.t[1], 0))


def octa(cx, cy, hx, hy, c=0.0):
    if c <= 0:
        pts = [(hx, -hy), (hx, hy), (-hx, hy), (-hx, -hy)]
    else:
        pts = [(hx, -hy + c), (hx, hy - c), (hx - c, hy), (-hx + c, hy), (-hx, hy - c), (-hx, -hy + c), (-hx + c, -hy), (hx - c, -hy)]
    return [(cx + x, cy + y) for x, y in pts]


def inset_poly(P, t):
    n = len(P)
    out = []

    def nin(a, b):
        dx = b[0] - a[0]
        dy = b[1] - a[1]
        l = math.hypot(dx, dy)
        return (-dy / l, dx / l)

    for i in range(n):
        n1 = nin(P[i - 1], P[i])
        n2 = nin(P[i], P[(i + 1) % n])
        s = 1 + n1[0] * n2[0] + n1[1] * n2[1]
        out.append((P[i][0] + (n1[0] + n2[0]) / s * t, P[i][1] + (n1[1] + n2[1]) / s * t))
    return out


def ring_wall(mb, outer, inner, z0, z1, col, topcol=None, incol=None):
    n = len(outer)
    for i in range(n):
        j = (i + 1) % n
        a, b = outer[i], outer[j]
        c, d = inner[i], inner[j]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(b[1] - a[1], a[0] - b[0], 0))
        mb.face([(c[0], c[1], z0), (d[0], d[1], z0), (d[0], d[1], z1), (c[0], c[1], z1)], incol or col, hint=(c[1] - d[1], d[0] - c[0], 0))
        mb.face([(a[0], a[1], z1), (b[0], b[1], z1), (d[0], d[1], z1), (c[0], c[1], z1)], topcol or col, hint=(0, 0, 1))


def parapet(mb, cx, cy, hx, hy, c, z0, h, t, col, topcol=None, incol=None):
    outer = octa(cx, cy, hx, hy, c)
    inner = inset_poly(outer, t)
    ring_wall(mb, outer, inner, z0, z0 + h, col, topcol, incol)


def tier(mb, cx, cy, hx, hy, z0, z1, nfl, p, c=0.0, band_h=1.0, gap=3.5, rib_w=0.5,
         kcore="#3F5566", kband="#CFC8B6", krib="#CFC8B6", kcorner="#CFC8B6", kroof="#8A8D92",
         cw=0.7, top_h=None, ktop=None, kfirst=None, bottom=True, gap_fb=None):
    # cam cekirdek + cikintili bant (spandrel) + dikey nervur: oyma pencere gorunumu verir.
    # hx, hy cekirdegin yari olculeri; dis yuz = hx + p. c > 0 ise koseler pahli.
    top_h = band_h * 0.6 if top_h is None else top_h
    ktop = ktop or kband
    kfirst = kfirst or kband
    pb = p - 0.06
    pprism(mb, octa(cx, cy, hx, hy, c), z0, z1, kcore, top=kroof, bottom=bottom)
    fh = (z1 - z0) / nfl
    for k in range(4):
        S = Side(k, cx, cy, hx, hy)
        ft = S.ht - (c if c > 0 else cw)
        g = gap_fb if (gap_fb and k in (0, 2)) else gap
        for f in range(nfl):
            za = z0 + f * fh
            lb(mb, S, -ft, ft, S.hn, S.hn + pb, za, min(za + band_h, z1), kfirst if f == 0 else kband)
        lb(mb, S, -ft, ft, S.hn, S.hn + p, z1 - top_h, z1, ktop)
        n = max(1, int(round(2 * ft / g)))
        for i in range(1, n):
            u = -ft + 2 * ft * i / n
            lb(mb, S, u - rib_w / 2, u + rib_w / 2, S.hn, S.hn + p, z0, z1 - top_h, krib)
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        if c > 0:
            Ap = (cx + sx * hx, cy + sy * (hy - c))
            Aa = (cx + sx * (hx + p), cy + sy * (hy - c))
            Bb = (cx + sx * (hx - c), cy + sy * (hy + p))
            Bp = (cx + sx * (hx - c), cy + sy * hy)
            pprism(mb, [Ap, Aa, Bb, Bp], z0, z1, kcorner, bottom=bottom)
        else:
            xa, xb = sorted((cx + sx * hx, cx + sx * (hx + p)))
            xc, xd = sorted((cx + sx * (hx - cw), cx + sx * (hx + p)))
            ya, yb = sorted((cy + sy * hy, cy + sy * (hy + p)))
            yc, yd = sorted((cy + sy * (hy - cw), cy + sy * hy))
            sk = () if bottom else ("-z",)
            b2(mb, xc, xd, ya, yb, z0, z1, kcorner, skip=sk)
            b2(mb, xa, xb, yc, yd, z0, z1, kcorner, skip=sk)


# ---------------------------------------------------------------- 1) BINALAR
def tower_a(mb):
    # 22 x 22 x 42: lobi + saçak, 3 kademe cam kule, taç (helikopter pisti + anten)
    tier(mb, 0, 0, 10.2, 10.2, 0, 4.4, 1, 0.8, 0, band_h=1.0, gap=3.4, rib_w=0.55,
         kcore=K["lobby"], kband=K["stone"], krib=K["stone_d"], kcorner=K["stone_d"], kroof=K["stone"], cw=0.9, top_h=0.5)
    b2(mb, -11, 11, -11, 11, 4.4, 4.85, K["stone"], top=K["roof"], bot=K["stone_d"])
    S0 = Side(0, 0, 0, 10.2, 10.2)
    lb(mb, S0, -1.4, 1.4, 10.2, 10.98, 0, 3.5, K["door"])
    lb(mb, S0, -1.55, -1.4, 10.2, 10.98, 0, 3.6, K["white"])
    lb(mb, S0, 1.4, 1.55, 10.2, 10.98, 0, 3.6, K["white"])
    tier(mb, 0, 0, 9.9, 9.9, 4.85, 26.0, 6, 0.6, 0, band_h=1.15, gap=3.3, rib_w=0.45,
         kcore=K["glassb"], kband=K["white"], krib=K["stone_d"], kcorner=K["stone_d"], kroof=K["roof"], cw=0.7, top_h=0.7, bottom=False)
    S2 = Side(2, 0, 0, 9.9, 9.9)
    lb(mb, S2, -2.2, 2.2, 9.9, 10.9, 4.85, 25.0, K["stone_d"])
    for zz in (9.0, 15.0, 21.0):
        lb(mb, S2, -2.3, 2.3, 9.9, 11.0, zz, zz + 0.4, K["white"])
    tier(mb, 0, 0, 7.9, 7.9, 26.0, 36.0, 3, 0.6, 0, band_h=1.1, gap=3.3, rib_w=0.45,
         kcore=K["glassb"], kband=K["white"], krib=K["stone_d"], kcorner=K["stone_d"], kroof=K["roof"], cw=0.7, top_h=0.7, bottom=False)
    tier(mb, 0, 0, 5.4, 5.4, 36.0, 40.2, 1, 0.6, 0, band_h=1.0, gap=3.2, rib_w=0.45,
         kcore=K["glassb"], kband=K["white"], krib=K["stone_d"], kcorner=K["stone_d"], kroof=K["roof"], cw=0.7, top_h=0.7, bottom=False)
    # taç
    parapet(mb, 0, 0, 6.0, 6.0, 0, 40.2, 0.6, 0.4, K["stone_d"], K["white"])
    cyl(mb, 0, 0, 40.2, 40.35, 3.9, 3.9, 16, K["roof_d"], top=K["roof_d"], bottom=False)
    cyl(mb, 0, 0, 40.35, 40.42, 3.3, 3.3, 16, K["white"], top=K["white"], bottom=False)
    cyl(mb, 0, 0, 40.42, 40.5, 2.9, 2.9, 16, K["roof_d"], top=K["roof_d"], bottom=False)
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        xa, xb = sorted((sx * 5.0, sx * 6.0))
        ya, yb = sorted((sy * 5.0, sy * 6.0))
        b2(mb, xa, xb, ya, yb, 40.8, 41.7, K["stone_d"], top=K["white"], skip=("-z",))
    b2(mb, 3.4, 3.8, -3.8, -3.4, 40.2, 42.0, K["gray_d"], top=K["red"], skip=("-z",))
    b2(mb, 2.8, 4.4, -3.7, -3.5, 41.1, 41.25, K["gray_d"], skip=("-z",))
    b2(mb, -3.8, -3.5, 3.5, 3.8, 40.2, 41.2, K["gray_m"], top=K["gray_l"], skip=("-z",))


def tower_b(mb):
    # 22 x 22 x 30: tas cerceveli pencere izgarasi, pahli koseler, catida korkuluk
    tier(mb, 0, 0, 10.2, 10.2, 0, 29.2, 8, 0.6, 1.8, band_h=1.1, gap=3.4, rib_w=0.75,
         kcore=K["glass"], kband=K["stone"], krib=K["stone"], kcorner=K["stone_d"], kroof=K["roof"], top_h=0.7, kfirst=K["stone_d"])
    parapet(mb, 0, 0, 11.0, 11.0, 2.4, 29.2, 0.8, 0.5, K["stone_d"], K["stone"])
    S0 = Side(0, 0, 0, 10.2, 10.2)
    lb(mb, S0, -1.2, 1.2, 10.2, 10.85, 1.1, 3.4, K["door"])
    lb(mb, S0, -1.2, 1.2, 10.2, 10.9, 3.4, 3.6, K["white"])
    lb(mb, S0, -3.0, 3.0, 10.2, 11.0, 3.6, 3.95, K["stone_d"], top=K["stone"])
    for sgn in (-1, 1):
        lb(mb, S0, sgn * 1.2, sgn * 1.55, 10.2, 10.9, 1.1, 3.4, K["white"])
    # cati: merdiven kulesi ve havalandirma
    b2(mb, -6, -2.5, -5, -1.5, 29.2, 30.0, K["gray_l"], top=K["roof_d"], skip=("-z",))
    b2(mb, 3, 6, 2, 5, 29.2, 29.9, K["gray_m"], top=K["roof_d"], skip=("-z",))
    b2(mb, 3.5, 5.5, -6, -4.5, 29.2, 29.8, K["gray_l"], top=K["roof_d"], skip=("-z",))


def office(mb):
    # 22 x 22 x 20: yatay serit pencereler, tugla, girişte kolonlu saçak
    cy = -1.0
    hx = 10.6
    hy = 9.6
    tier(mb, 0, cy, hx, hy, 0, 19.2, 5, 0.4, 0, band_h=1.5, gap=3.1, rib_w=0.5,
         kcore=K["glass"], kband=K["brick"], krib=K["cream"], kcorner=K["cream"], kroof=K["roof"], cw=0.8, top_h=0.9,
         ktop=K["cream"], kfirst=K["brick_d"])
    parapet(mb, 0, cy, 11.0, 10.0, 0, 19.2, 0.8, 0.45, K["brick_d"], K["cream"])
    S0 = Side(0, 0, cy, hx, hy)
    lb(mb, S0, -5.4, 5.4, hy, hy + 0.55, 0.0, 3.6, K["door"])
    for u in (-5.4, -2.7, 0.0, 2.7, 5.4):
        lb(mb, S0, u - 0.1, u + 0.1, hy, hy + 0.65, 0.0, 3.7, K["cream"], skip=("+z", "-z"))
    b2(mb, -6.8, 6.8, 8.6, 11.0, 3.7, 4.2, K["cream"], top=K["roof"], bot=K["stone"])
    b2(mb, -6.8, 6.8, 10.8, 11.0, 4.2, 4.7, K["brick"], top=K["cream"], skip=("-z",))
    for x in (-6.2, -3.7, -1.2, 1.2, 3.7, 6.2):
        cyl(mb, x, 10.4, 0.35, 3.7, 0.28, 0.28, 8, K["cream"], top=K["cream"], bottom=False)
    b2(mb, -6.8, 6.8, 9.0, 11.0, 0, 0.35, K["conc"], top=K["conc_l"])
    # cati
    b2(mb, -7, -3.5, -7, -3.5, 19.2, 20.0, K["gray_l"], top=K["roof_d"], skip=("-z",))
    b2(mb, 3, 5.5, -2, 1, 19.2, 19.9, K["gray_m"], top=K["roof_d"], skip=("-z",))
    b2(mb, 5, 8, -8, -6, 19.2, 19.8, K["gray_l"], top=K["roof_d"], skip=("-z",))


def apartment(mb):
    # 10 x 22 x 16: dar on cephe +Y'de, balkonlar, giris, saçak
    cy = -0.35
    hx = 4.3
    hy = 10.35
    tier(mb, 0, cy, hx, hy, 0, 15.0, 5, 0.3, 0, band_h=0.9, gap=3.1, rib_w=0.4, gap_fb=30.0,
         kcore=K["glass"], kband=K["cream"], krib=K["sand"], kcorner=K["sand"], kroof=K["roof"], cw=0.5, top_h=0.5,
         kfirst=K["brick"])
    b2(mb, -5, 5, -11, 11, 15.0, 15.4, K["terra"], top=K["roof"], bot=K["terra_d"])
    S0 = Side(0, 0, cy, hx, hy)
    for f in range(1, 5):
        z = f * 3.0
        for sgn in (-1, 1):
            u0, u1 = (0.7, 4.0) if sgn > 0 else (-4.0, -0.7)
            lb(mb, S0, u0, u1, hy, hy + 1.0, z + 0.02, z + 0.2, K["conc"], top=K["conc_l"])
            lb(mb, S0, u0, u1, hy + 0.85, hy + 1.0, z + 0.2, z + 1.0, K["cream"], top=K["sand"])
            lb(mb, S0, u0, u0 + 0.15, hy, hy + 0.85, z + 0.2, z + 1.0, K["cream"], top=K["sand"])
            lb(mb, S0, u1 - 0.15, u1, hy, hy + 0.85, z + 0.2, z + 1.0, K["cream"], top=K["sand"])
    lb(mb, S0, -0.9, 0.9, hy, hy + 0.34, 0, 2.6, K["door"])
    lb(mb, S0, -1.1, -0.9, hy, hy + 0.36, 0, 2.7, K["white"])
    lb(mb, S0, 0.9, 1.1, hy, hy + 0.36, 0, 2.7, K["white"])
    lb(mb, S0, -1.7, 1.7, hy, hy + 0.9, 2.75, 2.95, K["terra"], top=K["terra_d"])
    b2(mb, -1.2, 0.0, -9.0, -7.2, 15.4, 16.0, K["gray_l"], top=K["roof_d"], skip=("-z",))
    b2(mb, 1.5, 2.3, -4.0, -3.2, 15.4, 15.9, K["brick"], top=K["roof_d"], skip=("-z",))


def shop(mb):
    # 10 x 10 x 7: vitrin, renkli tente, bos tabela bandi, ust katta iki pencere
    cy = -0.6
    hx = 4.8
    hy = 4.2
    b2(mb, -hx, hx, cy - hy, cy + hy, 0, 6.6, K["sand"], top=K["roof"])
    S = [Side(k, 0, cy, hx, hy) for k in range(4)]
    for s in S:
        ft = s.ht - 0.4
        lb(mb, s, -ft, ft, s.hn, s.hn + 0.2, 0, 0.7, K["stone_d"])
        lb(mb, s, -ft, ft, s.hn, s.hn + 0.2, 6.1, 6.6, K["cream_l"])
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        xa, xb = sorted((sx * 4.8, sx * 5.0))
        xc, xd = sorted((sx * 4.4, sx * 5.0))
        ya, yb = sorted((cy + sy * hy, cy + sy * (hy + 0.2)))
        yc, yd = sorted((cy + sy * (hy - 0.4), cy + sy * hy))
        b2(mb, xc, xd, ya, yb, 0, 6.6, K["cream_l"], skip=("-z",))
        b2(mb, xa, xb, yc, yd, 0, 6.6, K["cream_l"], skip=("-z",))
    parapet(mb, 0, cy, 5.0, 4.4, 0, 6.6, 0.4, 0.3, K["cream_l"], K["stone_d"])
    s0, s1, s2, s3 = S
    # on cephe
    win(mb, s0, 0.0, 0.8, 3.0, 7.6, hy, 0.18, 0.25, K["white"], K["glass"])
    for m in (-1.27, 1.27):
        lb(mb, s0, m - 0.06, m + 0.06, hy, hy + 0.18, 0.8, 3.0, K["white"])
    lb(mb, s0, -4.25, 4.25, hy, hy + 0.12, 3.55, 4.65, K["terra_d"])
    lb(mb, s0, -3.95, 3.95, hy + 0.12, hy + 0.2, 3.75, 4.45, K["cream_l"])
    for uc in (-2.3, 2.3):
        win(mb, s0, uc, 4.95, 5.85, 1.5, hy, 0.18, 0.12, K["white"], K["glass"])
    prof = [(hy, 3.45), (hy + 1.4, 2.75), (hy + 1.4, 2.4), (hy, 3.1)]
    for i in range(8):
        lextrude(mb, s0, prof, -4.4 + i * 1.1, -4.4 + (i + 1) * 1.1, K["terra"] if i % 2 == 0 else K["cream_l"],
                 capl=(i == 0), capr=(i == 7))
    # yan ve arka cepheler
    for s in (s1, s3):
        for uc in (-1.8, 1.8):
            win(mb, s, uc, 1.2, 2.6, 1.3, hx, 0.18, 0.12, K["white"], K["glass"])
            win(mb, s, uc, 4.95, 5.85, 1.3, hx, 0.18, 0.12, K["white"], K["glass"])
    for uc in (-2.4, 2.4):
        win(mb, s2, uc, 4.95, 5.85, 1.3, hy, 0.18, 0.12, K["white"], K["glass"])
    lb(mb, s2, -0.7, 0.7, hy, hy + 0.15, 0, 2.3, K["door"], skip=("+z",))
    lb(mb, s2, -0.85, -0.7, hy, hy + 0.18, 0, 2.4, K["white"])
    lb(mb, s2, 0.7, 0.85, hy, hy + 0.18, 0, 2.4, K["white"])
    lb(mb, s2, -0.7, 0.7, hy, hy + 0.18, 2.3, 2.4, K["white"], skip=("+x", "-x", "-z"))


def police(mb):
    # 44 x 18 x 12: mavi-beyaz karakol, cikintili giris + merdiven, tabela bandi, mavi tepe lambasi
    cy = -2.0
    hx = 21.5
    hy = 6.5
    tier(mb, 0, cy, hx, hy, 0, 8.6, 2, 0.5, 0, band_h=1.3, gap=3.4, rib_w=0.55,
         kcore=K["glass"], kband=K["white"], krib=K["white"], kcorner=K["white"], kroof=K["roof"], cw=0.8,
         top_h=0.9, ktop=K["blue"], kfirst=K["blue"])
    parapet(mb, 0, cy, 22.0, 7.0, 0, 8.6, 0.6, 0.35, K["white"], K["blue"])
    # giris blogu
    b2(mb, -6.5, 6.5, 4.5, 8.0, 0, 8.4, K["white"], top=K["roof"], skip=("-z",))
    SE = Side(0, 0, 6.25, 6.5, 1.75)
    win(mb, SE, 0.0, 1.3, 4.0, 4.2, 1.75, 0.25, 0.35, K["white"], K["door"], mull=0.15)
    for uc in (-4.9, 4.9):
        win(mb, SE, uc, 1.6, 3.6, 1.2, 1.75, 0.2, 0.2, K["white"], K["glass"])
    for sgn in (-1, 1):
        lb(mb, SE, sgn * 2.7, sgn * 3.5 if sgn > 0 else sgn * 3.5, 1.75, 2.0, 0.9, 7.4, K["white"])
    lb(mb, SE, -6.5, 6.5, 1.75, 2.05, 7.4, 8.4, K["blue"], top=K["blue"])
    lb(mb, SE, -4.6, 4.6, 1.75, 1.95, 4.6, 6.6, K["white"])
    lb(mb, SE, -4.3, 4.3, 1.95, 2.05, 4.9, 6.3, K["blue_l"])
    b2(mb, -4.0, 4.0, 8.0, 9.0, 0, 0.3, K["conc_l"], top=K["conc_l"], skip=("-y",))
    b2(mb, -4.0, 4.0, 8.0, 8.67, 0.3, 0.6, K["conc_l"], top=K["conc_l"], skip=("-y",))
    b2(mb, -4.0, 4.0, 8.0, 8.33, 0.6, 0.9, K["conc_l"], top=K["conc_l"], skip=("-y",))
    # tepe: alin + mavi lamba
    b2(mb, -4.2, 4.2, 4.5, 7.6, 8.4, 10.8, K["white"], top=K["roof"], skip=("-z",))
    SP = Side(0, 0, 6.05, 4.2, 1.55)
    win(mb, SP, 0.0, 9.0, 10.1, 3.0, 1.55, 0.15, 0.2, K["blue"], K["glass"])
    lb(mb, SP, -4.2, 4.2, 1.55, 1.75, 10.4, 10.8, K["blue"])
    cyl(mb, 0, 6.0, 10.8, 11.1, 0.8, 0.8, 12, K["gray_d"], top=K["gray_d"], bottom=False)
    cyl(mb, 0, 6.0, 11.1, 11.7, 0.55, 0.55, 12, K["beacon"], top=K["beacon"], bottom=False)
    cyl(mb, 0, 6.0, 11.7, 12.0, 0.45, 0.45, 12, K["gray_d"], top=K["gray_d"], bottom=False)
    # bayrak diregi
    b2(mb, -18.1, -17.9, -2.1, -1.9, 8.6, 12.0, K["gray_m"], top=K["gray_l"], skip=("-z",))
    b2(mb, -17.9, -16.5, -2.04, -1.96, 10.9, 11.9, K["blue"])
    # cati makineleri
    b2(mb, -12, -9, -6, -3, 8.6, 9.5, K["gray_l"], top=K["roof_d"], skip=("-z",))
    b2(mb, 9, 12, -6, -3, 8.6, 9.4, K["gray_m"], top=K["roof_d"], skip=("-z",))
    b2(mb, 14, 16.5, 0, 2, 8.6, 9.3, K["gray_l"], top=K["roof_d"], skip=("-z",))
    b2(mb, -16.5, -14, 0, 2, 8.6, 9.3, K["gray_l"], top=K["roof_d"], skip=("-z",))


# ---------------------------------------------------------------- 2) SOKAK DONANIMI
def roof_unit(mb):
    # 3 x 3 x 2: havalandirma kutusu, fan izgarasi, borular
    b2(mb, -1.5, 1.5, -1.5, 1.5, 0, 0.2, K["gray_m"])
    b2(mb, -1.3, 1.3, -1.3, 1.3, 0.2, 1.3, K["gray_l"], top=K["gray_m"], skip=("-z",))
    cyl(mb, 0, 0, 1.3, 1.42, 0.95, 0.95, 12, K["gray_d"], top=K["gray_d"], bottom=False)
    cyl(mb, 0, 0, 1.42, 1.5, 0.7, 0.7, 12, K["gray_m"], top=K["gray_dd"], bottom=False)
    b2(mb, -0.65, 0.65, -0.07, 0.07, 1.5, 1.57, K["gray_dd"], skip=("-z",))
    b2(mb, -0.07, 0.07, -0.65, -0.07, 1.5, 1.57, K["gray_dd"], skip=("-z",))
    b2(mb, -0.07, 0.07, 0.07, 0.65, 1.5, 1.57, K["gray_dd"], skip=("-z",))
    for i in range(4):
        z = 0.45 + i * 0.22
        b2(mb, -0.9, 0.9, 1.3, 1.4, z, z + 0.1, K["gray_d"], skip=("-y", "-z"))
    cyl(mb, 1.0, -1.0, 1.3, 1.85, 0.2, 0.2, 8, K["metal"], top=K["metal"], bottom=False)
    cyl(mb, 1.0, -1.0, 1.85, 2.0, 0.32, 0.32, 8, K["gray_d"], top=K["gray_d"], bottom=False)
    cyl(mb, -1.0, -0.9, 1.3, 1.7, 0.12, 0.12, 8, K["metal"], top=K["metal_l"], bottom=False)


def street_lamp(mb):
    # 1.6 x 0.4 x 7.0: direk bbox ortasinda, 0.3 m'yi gecmez; iki yana simetrik kol ve armatur
    b2(mb, -0.14, 0.14, -0.14, 0.14, 0, 0.5, K["gray_m"], top=K["gray_l"])
    cyl(mb, 0, 0, 0.5, 6.7, 0.11, 0.11, 8, K["gray_d"], top=K["gray_d"], bottom=False)
    cyl(mb, 0, 0, 6.7, 7.0, 0.14, 0.05, 8, K["gray_d"], top=K["gray_m"], bottom=False)
    b2(mb, -0.75, 0.75, -0.06, 0.06, 6.5, 6.64, K["gray_d"], skip=("-z",))
    for sx in (-1, 1):
        xa, xb = sorted((sx * 0.45, sx * 0.8))
        b2(mb, xa, xb, -0.2, 0.2, 6.28, 6.5, K["gray_d"], top=K["gray_m"], bot=K["lamp"])


def signal(mb):
    # 0.6 x 0.6 x 4.4: ince direk, ustte uc lambali kutu; lamba yuzleri +Y
    b2(mb, -0.3, 0.3, -0.3, 0.3, 0, 0.12, K["gray_m"], top=K["gray_l"])
    cyl(mb, 0, 0, 0.12, 3.1, 0.125, 0.125, 8, K["gray_d"], top=K["gray_d"], bottom=False)
    b2(mb, -0.24, 0.24, -0.2, 0.26, 3.05, 4.4, K["gray_dd"], top=K["gray_d"])
    for zc, col in ((4.07, K["red"]), (3.73, K["yellow"]), (3.39, K["green"])):
        cylY(mb, 0, zc, 0.26, 0.3, 0.12, 10, col)
        b2(mb, -0.17, 0.17, 0.26, 0.3, zc + 0.13, zc + 0.17, K["gray_dd"], skip=("-z",))


def fence(mb):
    # 0.3 x 10 x 1.0: beton bordur + sari-siyah ikaz bandi + tek yatay metal lama; boyuna tekrar yok
    y0, y1 = -5.0, 5.0
    b2(mb, -0.15, 0.15, y0, y1, 0, 0.25, K["conc"], top=K["conc_l"])
    b2(mb, -0.1, 0.1, y0, y1, 0.25, 0.43, K["hz_y"], skip=("-z",))
    b2(mb, -0.1, 0.1, y0, y1, 0.43, 0.57, K["hz_k"], skip=("-z",))
    b2(mb, -0.1, 0.1, y0, y1, 0.57, 0.75, K["hz_y"], skip=("-z",))
    b2(mb, -0.05, 0.05, y0, y1, 0.75, 0.85, K["gray_d"], skip=("-z",))
    b2(mb, -0.13, 0.13, y0, y1, 0.85, 1.0, K["metal"], top=K["metal_l"], skip=("-z",))


def parking_sign(mb):
    # 3 x 0.2 x 1.6: mavi zemin, beyaz kabartma "P", ince cerceve; yazili yuz +Y
    b2(mb, -1.2, -1.05, -0.1, 0.1, 0, 0.5, K["gray_d"], top=K["gray_m"])
    b2(mb, 1.05, 1.2, -0.1, 0.1, 0, 0.5, K["gray_d"], top=K["gray_m"])
    b2(mb, -1.5, 1.5, -0.1, 0.0, 0.5, 1.6, K["park_blue"])
    b2(mb, -1.5, 1.5, 0.0, 0.05, 1.5, 1.6, K["white"], skip=("-y",))
    b2(mb, -1.5, 1.5, 0.0, 0.05, 0.5, 0.6, K["white"], skip=("-y",))
    b2(mb, -1.5, -1.4, 0.0, 0.05, 0.6, 1.5, K["white"], skip=("-y",))
    b2(mb, 1.4, 1.5, 0.0, 0.05, 0.6, 1.5, K["white"], skip=("-y",))
    # +Y'den bakan gozun sagi -X'tir: sap +X tarafinda, kursun yuvarlagi -X'e dogru
    b2(mb, 0.12, 0.30, 0.0, 0.1, 0.65, 1.45, K["white"], skip=("-y",))
    b2(mb, -0.32, 0.12, 0.0, 0.1, 1.31, 1.45, K["white"], skip=("-y",))
    b2(mb, -0.32, 0.12, 0.0, 0.1, 0.95, 1.09, K["white"], skip=("-y",))
    b2(mb, -0.32, -0.16, 0.0, 0.1, 1.09, 1.31, K["white"], skip=("-y",))


def wall(mb):
    # 1.0 x 10 x 3: koyu bordur + beton govde + acik baslik bandi; boyuna tekrar yok
    y0, y1 = -5.0, 5.0
    b2(mb, -0.5, 0.5, y0, y1, 0, 0.4, K["curb"], top=K["gray_d"])
    b2(mb, -0.42, 0.42, y0, y1, 0.4, 1.45, K["conc"], skip=("-z",))
    b2(mb, -0.38, 0.38, y0, y1, 1.45, 1.6, K["conc_d"], skip=("-z",))
    b2(mb, -0.42, 0.42, y0, y1, 1.6, 2.55, K["conc"], skip=("-z",))
    b2(mb, -0.5, 0.5, y0, y1, 2.55, 3.0, K["conc_l"], top=K["white"])


# ---------------------------------------------------------------- 3) PARK
def tree(mb):
    # 5 x 5 x 8: govde ortada 0.56 m, ustte katmanli low-poly yaprak kumesi
    cyl(mb, 0, 0, 0, 3.4, 0.28, 0.24, 8, K["trunk"], top=K["trunk"])
    la = [-62, -22, 22, 62]
    g = [K["leaf3"], K["leaf1"], K["leaf2"]]
    blob(mb, 0, 0, 5.2, 2.1, 2.1, 2.6, 8, la, g)
    blob(mb, 0, 0, 6.5, 1.3, 1.3, 1.4, 8, la, g, rot=math.radians(22.5))
    for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        blob(mb, sx * 1.45, sy * 1.45, 4.5, 1.15, 1.15, 1.0, 8, la, g)
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        blob(mb, sx * 1.1, sy * 1.1, 5.7, 1.0, 1.0, 0.9, 8, la, g, rot=math.radians(22.5))


def hedge(mb):
    # 1.0 x 21 x 1.0: budanmis cit, hafif dalgali ust yuz
    hs = [0.93, 0.98, 0.91, 1.0, 0.94, 0.99, 0.92, 0.97]
    ys = [-10.5 + 21.0 * i / (len(hs) - 1) for i in range(len(hs))]
    ec = [K["hedge"], K["hedge_m"], K["hedge_m"], K["hedge_t"], K["hedge_m"], K["hedge_m"]]

    def prof(h):
        return [(-0.5, 0.0), (0.5, 0.0), (0.5, 0.6 * h), (0.4, h), (-0.4, h), (-0.5, 0.6 * h)]

    for i in range(len(hs) - 1):
        pa = prof(hs[i])
        pb = prof(hs[i + 1])
        for k in range(6):
            a, b = pa[k], pa[(k + 1) % 6]
            a2, b2_ = pb[k], pb[(k + 1) % 6]
            dx, dz = b[0] - a[0], b[1] - a[1]
            mb.face([(a[0], ys[i], a[1]), (b[0], ys[i], b[1]), (b2_[0], ys[i + 1], b2_[1]), (a2[0], ys[i + 1], a2[1])],
                    ec[k], hint=(dz, 0, -dx))
    p0 = prof(hs[0])
    p1 = prof(hs[-1])
    mb.face([(p[0], ys[0], p[1]) for p in p0], K["hedge_m"], hint=(0, -1, 0))
    mb.face([(p[0], ys[-1], p[1]) for p in p1], K["hedge_m"], hint=(0, 1, 0))


def fountain(mb):
    # 7 x 7 x 1.0: 20 kenarli tas havuz, kalin bordur, mavi su, alcak kaide
    prof = [(0, 0), (3.5, 0), (3.5, 0.8), (3.5, 1.0), (2.75, 1.0), (2.75, 0.72), (0.9, 0.72), (0.9, 0.88),
            (0.5, 0.88), (0.5, 1.0), (0, 1.0)]
    cols = [K["conc_d"], K["stone_d"], K["stone"], K["conc_l"], K["stone_d"], K["water"], K["stone"], K["stone_d"],
            K["stone"], K["conc_l"]]
    revolve(mb, prof, 20, cols)


def bench(mb):
    # 2.0 x 0.7 x 0.9: metal ayaklar, tahta oturak ve arkalik; oturak onu +Y
    for sx in (-1, 1):
        xa, xb = sorted((sx * 0.88, sx * 1.0))
        b2(mb, xa, xb, -0.35, -0.25, 0, 0.9, K["gray_dd"], top=K["gray_d"], skip=("-z",))
        b2(mb, xa, xb, 0.25, 0.35, 0, 0.62, K["gray_dd"], top=K["gray_d"], skip=("-z",))
        b2(mb, xa, xb, -0.25, 0.35, 0.62, 0.68, K["gray_d"], top=K["metal"], skip=("-z",))
        b2(mb, xa, xb, -0.25, 0.25, 0.36, 0.42, K["gray_d"], skip=("-z",))
    for y0, y1 in ((-0.30, -0.10), (-0.07, 0.13), (0.16, 0.35)):
        b2(mb, -0.88, 0.88, y0, y1, 0.42, 0.48, K["wood"], top=K["wood_l"])
    for z0, z1 in ((0.50, 0.60), (0.64, 0.74), (0.78, 0.88)):
        b2(mb, -0.88, 0.88, -0.34, -0.28, z0, z1, K["wood"], top=K["wood_l"])


# ---------------------------------------------------------------- ANA AKIS
PARTS = [
    ("TrafficTowerA", tower_a, (22, 22, 42), (0.0, 4.85, 26.0, 36.0)),
    ("TrafficTowerB", tower_b, (22, 22, 30), (0.0,)),
    ("TrafficOffice", office, (22, 22, 20), (0.0,)),
    ("TrafficApartment", apartment, (10, 22, 16), (0.0,)),
    ("TrafficShop", shop, (10, 10, 7), (0.0,)),
    ("TrafficPoliceStation", police, (44, 18, 12), (0.0,)),
    ("TrafficRoofUnit", roof_unit, (3, 3, 2)),
    ("TrafficStreetLamp", street_lamp, (1.6, 0.4, 7.0)),
    ("TrafficSignal", signal, (0.6, 0.6, 4.4)),
    ("TrafficFence", fence, (0.3, 10, 1.0)),
    ("TrafficParkingSign", parking_sign, (3, 0.2, 1.6)),
    ("TrafficWall", wall, (1.0, 10, 3)),
    ("TrafficTree", tree, (5, 5, 8)),
    ("TrafficHedge", hedge, (1.0, 21, 1.0)),
    ("TrafficFountain", fountain, (7, 7, 1.0)),
    ("TrafficBench", bench, (2.0, 0.7, 0.9)),
]


def fit(ob, dims):
    # sinir kutusunu eksen eksen istenen olcuye oturtur, pivotu kutu merkezine alir
    me = ob.data
    mn = [min(v.co[i] for v in me.vertices) for i in range(3)]
    mx = [max(v.co[i] for v in me.vertices) for i in range(3)]
    raw = [mx[i] - mn[i] for i in range(3)]
    c = [(mx[i] + mn[i]) / 2 for i in range(3)]
    for v in me.vertices:
        v.co = Vector(((v.co[i] - c[i]) * dims[i] / raw[i] for i in range(3)))
    me.update()
    return raw


def check_mesh(ob):
    me = ob.data
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    uvl = me.uv_layers.active.data
    uv_ok = True
    for p in me.polygons:
        cells = set()
        for li in p.loop_indices:
            u, v = uvl[li].uv
            cells.add((int(u * 16), int(v * 16)))
            if not (0.0 <= u <= 1.0 and 0.0 <= v <= 1.0):
                uv_ok = False
        if len(cells) != 1:
            uv_ok = False
    # normal yonu sagligi: yuz normali, mesh merkezinden yuz merkezine bakan vektorle ayni yonde mi
    out = 0
    for p in me.polygons:
        if p.normal.dot(p.center) >= 0:
            out += 1
    return tris, uv_ok, round(100.0 * out / max(1, len(me.polygons)), 1)


def export_all(objs):
    os.makedirs(OUT_FBX, exist_ok=True)
    for key, ob, dims, raw in objs:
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
    w = bpy.data.worlds.new("TrafficWorld")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.62, 0.68, 0.74, 1.0)
    bg.inputs[1].default_value = 0.6
    sc.world = w
    gm = bpy.data.meshes.new("Ground")
    gm.from_pydata([(-300, -300, 0), (300, -300, 0), (300, 300, 0), (-300, 300, 0)], [], [(0, 1, 2, 3)])
    gm.update()
    g = bpy.data.objects.new("Ground", gm)
    sc.collection.objects.link(g)
    g.location = (0, 0, -0.005)
    mat = bpy.data.materials.new("GroundMat")
    mat.use_nodes = True
    bs = mat.node_tree.nodes["Principled BSDF"]
    bs.inputs["Base Color"].default_value = (0.66, 0.66, 0.66, 1.0)
    bs.inputs["Roughness"].default_value = 1.0
    gm.materials.append(mat)
    ld = bpy.data.lights.new("Sun", "SUN")
    ld.energy = 3.2
    ld.angle = 0.02
    sun = bpy.data.objects.new("Sun", ld)
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(-35), 0, math.radians(25))
    cd = bpy.data.cameras.new("Cam")
    cd.type = "ORTHO"
    cd.clip_end = 2000
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    for key, ob, dims, raw in objs:
        ob.hide_render = True
    for key, ob, dims, raw in objs:
        loc = ob.location.copy()
        ob.hide_render = False
        ob.location = (0, 0, dims[2] / 2)
        diag = math.sqrt(dims[0] ** 2 + dims[1] ** 2 + dims[2] ** 2)
        ctr = Vector((0, 0, dims[2] / 2))
        d = Vector((0.8, 1.0, 0.75)).normalized()
        cam.location = ctr + d * diag * 2.0
        cam.rotation_euler = (ctr - cam.location).to_track_quat("-Z", "Y").to_euler()
        cd.ortho_scale = diag * 1.12
        sc.render.filepath = os.path.join(OUT_REN, "traffic_" + key + ".png")
        bpy.ops.render.render(write_still=True)
        ob.hide_render = True
        ob.location = loc


def main():
    A.new_scene()
    only = [k.strip() for k in os.environ.get("TRAFFIC_KEYS", "").split(",") if k.strip()]
    objs = []
    for part in PARTS:
        key, fn, dims = part[:3]
        if only and key not in only:
            continue
        mb = TMB(part[3]) if len(part) > 3 else A.MB()
        fn(mb)
        ob = mb.build(key)
        raw = fit(ob, dims)
        objs.append((key, ob, dims, raw))
    x = 0.0
    for key, ob, dims, raw in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    if only:
        new_cells = A.save_palette()
    else:
        new_cells = A.finish(OUT_BLEND)
    export_all(objs)
    rep = []
    for key, ob, dims, raw in objs:
        tris, uv_ok, outp = check_mesh(ob)
        d = [round(ob.dimensions[i], 4) for i in range(3)]
        rep.append({"key": key, "target": list(dims), "measured": d, "raw_before_fit": [round(r, 3) for r in raw],
                    "raw_dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)],
                    "tris": tris, "uv_in_cells": uv_ok, "normals_outward_pct": outp,
                    "materials": [m.name for m in ob.data.materials]})
    if only and os.path.exists(OUT_REPORT):
        with open(OUT_REPORT, encoding="utf-8") as f:
            old = json.load(f)
        got = {r["key"]: r for r in rep}
        merged = [got.pop(r["key"], r) for r in old.get("parts", [])]
        rep = merged + list(got.values())
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"new_palette_cells": {k: list(v) for k, v in (new_cells or {}).items()}, "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)
    try:
        render_all(objs)
        print("RENDERS_DONE")
    except Exception as e:
        print("RENDER_FAILED", repr(e))


if __name__ == "__main__":
    main()
