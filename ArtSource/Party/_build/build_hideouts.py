# -*- coding: utf-8 -*-
# build_hideouts.py - "GECE AVI" modu saklanma yerleri (12 FBX)
# Calistir: blender -b --factory-startup --python ArtSource/Party/_build/build_hideouts.py
# Cikti: Assets/_Game/Art/Resources/Party/<Anahtar>.fbx, ArtSource/Party/Hideouts.blend,
#        ArtSource/Renders/hideout_<Anahtar>.png, ArtSource/Party/_build/hideouts_report.json
# build_traffic.py'deki yardimcilari (b2, cyl, fit, export...) kullanir.
# Sadece bazi parcalar: HIDEOUT_KEYS=HauntBus,HauntTarp (virgulle). Bu durumda Hideouts.blend yazilmaz,
# rapor ilgili anahtarlar icin guncellenir, sadece o parcalar export/render edilir.
# z-fighting: es-duzlemli ust uste binen yuz birakilmaz (ArtSource/ZFix3/_build/zscan_fbx.py ile 0 cikar).
import bpy, math, os, sys, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_traffic as T

A = T.A
b2 = T.b2
BASE = T.BASE
OUT_REN = T.OUT_REN
OUT_BLEND = os.path.join(BASE, "ArtSource", "Party", "Hideouts.blend")
OUT_REPORT = os.path.join(HERE, "hideouts_report.json")


# Palet doluysa (bos hucre kalmadiysa) en yakin MEVCUT renge dusulur; mevcut hucreler asla degistirilmez.
SUBS = {}
_orig_cell_of = A.cell_of


def _cell_of_safe(h):
    try:
        return _orig_cell_of(h)
    except RuntimeError:
        key = h.lower().lstrip("#")
        if key in SUBS:
            return SUBS[key][0]
        rgb = tuple(int(key[i:i + 2], 16) for i in (0, 2, 4))
        best = None
        for cy in range(16):
            for cx in range(16):
                p = A._cellpx(cx, cy)
                if p == (128, 128, 128, 255):
                    continue
                d = sum((p[i] - rgb[i]) ** 2 for i in range(3))
                if best is None or d < best[0]:
                    best = (d, (cx, cy), p)
        SUBS[key] = (best[1], "#%02x%02x%02x" % tuple(best[2][:3]))
        return best[1]


A.cell_of = _cell_of_safe

K2 = {
    "wood": "#5A4332", "wood_d": "#45331F", "wood_l": "#6E5640", "stone": "#6B6E66", "stone_m": "#585C54",
    "stone_l": "#7C7F76", "moss": "#4C5A3A", "rust": "#8A4A24", "rust_d": "#69391C", "blood": "#5A1E22",
    "char": "#2A2826", "soot": "#3A3836", "brick": "#7A3E30", "straw": "#B8A56A", "straw_d": "#8E7F4C",
    "mold": "#5E6B3C", "khaki": "#6E6A44", "dead": "#6B4A2E", "dead_d": "#4B3524", "twig": "#5E4A36",
    "hole": "#141012", "soil": "#4A3A2C", "soil_d": "#3A2E22", "conc": "#7A7C74", "conc_d": "#5E605A",
    "metal": "#5C6068", "glass": "#2E3A40", "burnt": "#4A4034", "tarp": "#56603A", "tarp2": "#6A6640",
    "tire": "#2E2C2A", "steel": "#4A5560", "olive": "#4E5E48", "leaf1": "#7A5A30", "leaf2": "#6A4A28", "leaf3": "#8A6A38",
}


# ------------------------------------------------------------ yardimcilar
def hexa(mb, c, col, top=None, skip=()):
    ctr = tuple(sum(p[i] for p in c) / 8 for i in range(3))
    faces = (("t", (4, 5, 6, 7)), ("b", (0, 1, 2, 3)), ("s0", (0, 1, 5, 4)), ("s1", (1, 2, 6, 5)), ("s2", (2, 3, 7, 6)), ("s3", (3, 0, 4, 7)))
    for n, idx in faces:
        if n in skip:
            continue
        mb.face([c[i] for i in idx], (top or col) if n == "t" else col, away=ctr)


def slab(mb, p00, p10, p11, p01, th, col, top=None, skip=()):
    c = [(p[0], p[1], p[2] - th) for p in (p00, p10, p11, p01)] + [tuple(p) for p in (p00, p10, p11, p01)]
    hexa(mb, c, col, top, skip)


def rbox(mb, cx, cy, cz, sx, sy, sz, col, rz=0.0, rx=0.0, top=None, skip=()):
    pts = []
    for dz in (-1, 1):
        for dx, dy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            x, y, z = dx * sx / 2, dy * sy / 2, dz * sz / 2
            y, z = y * math.cos(rx) - z * math.sin(rx), y * math.sin(rx) + z * math.cos(rx)
            x, y = x * math.cos(rz) - y * math.sin(rz), x * math.sin(rz) + y * math.cos(rz)
            pts.append((cx + x, cy + y, cz + z))
    hexa(mb, pts, col, top, skip)


def stick(mb, Pa, Pb, t, col, top=None):
    a = Vector(Pa)
    b = Vector(Pb)
    d = b - a
    if d.length < 1e-6:
        return
    d.normalize()
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((1, 0, 0))
    u = d.cross(ref).normalized() * (t / 2)
    v = d.cross(u).normalized() * (t / 2)
    c = []
    for base in (a, b):
        for su, sv in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            c.append(tuple(base + u * su + v * sv))
    hexa(mb, c, col, top)


def beam_y(mb, pts, t, col):
    # Y boyunca kesintisiz kiris: ardisik stick() parcalari kirik noktalarda yan yuzleri es-duzlemli
    # ust uste bindiriyordu (z-fighting). Ortak kesitli tek kiris: x yanlari ve ust/alt seritler kenar paylasir.
    h = t / 2
    secs = [[(x + dx * h, y, z + dz * h) for dx, dz in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for x, y, z in pts]
    for k in range(len(pts) - 1):
        a, b = secs[k], secs[k + 1]
        c = tuple((pts[k][i] + pts[k + 1][i]) / 2 for i in range(3))
        for i in range(4):
            j = (i + 1) % 4
            mb.face([a[i], a[j], b[j], b[i]], col, away=c)
    mb.face(secs[0], col, away=pts[1])
    mb.face(secs[-1], col, away=pts[-2])


def ext_y(mb, prof, y0, y1, col):
    prof = T.ccw(prof)
    n = len(prof)
    for i in range(n):
        a = prof[i]
        b = prof[(i + 1) % n]
        mb.face([(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])], col, hint=(b[1] - a[1], 0, -(b[0] - a[0])))
    mb.face([(p[0], y0, p[1]) for p in prof], col, hint=(0, -1, 0))
    mb.face([(p[0], y1, p[1]) for p in prof], col, hint=(0, 1, 0))


def cylX(mb, cy, cz, x0, x1, r, n, col, cap=None):
    ring = [(cy + r * math.cos(2 * math.pi * i / n), cz + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    xm = (x0 + x1) / 2
    for i in range(n):
        j = (i + 1) % n
        mb.face([(x0, ring[i][0], ring[i][1]), (x0, ring[j][0], ring[j][1]), (x1, ring[j][0], ring[j][1]), (x1, ring[i][0], ring[i][1])],
                col, away=(xm, cy, cz))
    mb.face([(x1, p[0], p[1]) for p in ring], cap or col, hint=(1, 0, 0))
    mb.face([(x0, p[0], p[1]) for p in ring], col, hint=(-1, 0, 0))


# ------------------------------------------------------------ 1) ICINE GIRILEN YERLER
def barn_wall(mb):
    y0, y1 = -5.0, 5.0
    b2(mb, -0.25, 0.25, y0, y1, 0, 0.8, K2["stone"], top=K2["stone_m"])
    for i in range(12):
        z = 0.8 + 0.4 * i
        if i in (3, 8):
            b2(mb, -0.12, 0.12, y0, y1, z, z + 0.4, K2["char"], skip=("-z", "+z"))
        else:
            w = (0.2, 0.17, 0.23)[i % 3]
            b2(mb, -w, w, y0, y1, z, z + 0.4, K2["wood"] if i % 2 == 0 else K2["wood_d"], skip=("-z",))
    for zb in (1.75, 3.35, 4.95):
        # kusak uclari tahta uclarindan 1 cm iceride (y=+-5'te es-duzlemli uc yuzu yok)
        b2(mb, -0.25, 0.25, y0 + 0.01, y1 - 0.01, zb, zb + 0.3, K2["wood_l"], skip=("-z",))
    b2(mb, -0.25, 0.25, y0, y1, 5.6, 6.0, K2["wood_d"], top=K2["wood_l"], skip=("-z",))


def _zt(x, y):
    ax = abs(x) / 7.5
    return 0.2 + 3.8 * (1 - ax) - 1.3 * math.exp(-(y / 3.5) ** 2) * (1 - ax)


def _purlin(x):
    # asik/mahya ekseni: ys[0]+0.01 .. ys[7]-0.01 (uc yuzleri catinin uc yuzlerinden 1 cm iceride)
    ys = [-10.49] + [-10.5 + 3.0 * j for j in range(1, 7)] + [10.49]
    return [(x, y, _zt(abs(x), y) - 0.32) for y in ys]


def barn_roof(mb):
    ys = [-10.5 + 3.0 * j for j in range(8)]
    xs = [0.0, 2.5, 5.0, 7.5]
    holes = {(1, 1, 3), (-1, 0, 1), (-1, 2, 5)}
    for s in (1, -1):
        for i in range(3):
            for j in range(7):
                if (s, i, j) in holes:
                    continue
                xa, xb = s * xs[i], s * xs[i + 1]
                p = lambda x, y: (x, y, _zt(x, y))
                slab(mb, p(xa, ys[j]), p(xb, ys[j]), p(xb, ys[j + 1]), p(xa, ys[j + 1]), 0.2,
                     K2["rust"] if (i + j) % 2 == 0 else K2["wood_d"], top=K2["rust_d"] if (i + j) % 2 == 0 else K2["wood"])
        for j in range(8):
            stick(mb, (s * 0.1, ys[j], _zt(0.1, ys[j]) - 0.3), (s * 7.0, ys[j], _zt(7.0, ys[j]) - 0.25), 0.25, K2["wood"])
        for x in (2.5, 5.0):
            beam_y(mb, _purlin(s * x), 0.2, K2["wood_d"])
    beam_y(mb, _purlin(0.0), 0.3, K2["wood"])


def big_crypt(mb):
    # ic bosluk x +-5, y -6..6, z 0..6 tamamen bos; giris +Y'de 5 x 6
    for s in (-1, 1):
        xa, xb = sorted((s * 5.0, s * 5.7))
        b2(mb, xa, xb, -7, 7, 0, 6, K2["stone"], skip=("-z",))
        xc, xd = sorted((s * 5.7, s * 6.0))
        for ya, yb in ((-7, -6.2), (-4.0, -3.2), (-0.4, 0.4), (3.2, 4.0), (6.2, 7)):
            b2(mb, xc, xd, ya, yb, 0, 6, K2["stone_m"], skip=("-z",))
        xa, xb = sorted((s * 2.5, s * 5.0))
        b2(mb, xa, xb, 6.0, 6.7, 0, 6, K2["stone"], skip=("-z",))
        xa, xb = sorted((s * 2.5, s * 3.3))
        b2(mb, xa, xb, 6.7, 7.0, 0, 6, K2["stone_l"], skip=("-z",))
    # arka duvar: dis levha + nisli ic katman
    b2(mb, -5, 5, -7, -6.5, 0, 6, K2["soot"], skip=("-z",))
    for xa, xb in ((-5, -3.9), (-2.1, -0.9), (0.9, 2.1), (3.9, 5)):
        b2(mb, xa, xb, -6.5, -6.0, 0, 6, K2["stone"], skip=("-z",))
    for xc in (-3.0, 0.0, 3.0):
        b2(mb, xc - 0.9, xc + 0.9, -6.5, -6.0, 0, 1.0, K2["stone_m"], skip=("-z",))
        b2(mb, xc - 0.9, xc + 0.9, -6.5, -6.0, 3.0, 6.0, K2["stone"], skip=("-z",))
    # tavan: beside alinlikli
    tp = [(-6, 6), (6, 6), (6, 6.4), (0, 6.8), (-6, 6.4)]
    ext_y(mb, tp, -7, 7, K2["stone_m"])
    b2(mb, -0.4, 0.4, 5.4, 6.4, 6.8, 7.0, K2["stone_l"], skip=("-z",))
    # yikilmis kapi kanatlari (alcak, 0.3 m)
    rbox(mb, -1.35, 4.9, 0.15, 2.3, 3.4, 0.28, K2["wood"], rz=0.1, top=K2["wood_l"])
    rbox(mb, 1.35, 4.9, 0.15, 2.3, 3.4, 0.28, K2["wood"], rz=-0.1, top=K2["wood_l"])


def culvert(mb):
    # ic: zeminde 4.0 genis, tepe 4.1; dis 5 x 4.6; uzun eksen Y; altta toprakta
    def prof(r):
        pts = [(-r, 0.0), (-r, 2.1)]
        for k in range(1, 12):
            a = math.pi - math.pi * k / 12
            pts.append((r * math.cos(a), 2.1 + r * math.sin(a)))
        pts += [(r, 2.1), (r, 0.0)]
        return pts

    def ring(po, pi_, y0, y1, colfn, skipk=()):
        n = len(po)
        for k in range(n - 1):
            if k in skipk:
                continue
            a, b = po[k], po[k + 1]
            c, d = pi_[k], pi_[k + 1]
            col = colfn(a, b)
            mb = _MB[0]
            mb.face([(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])], col, hint=(-(b[1] - a[1]), 0, (b[0] - a[0])))
            mb.face([(c[0], y0, c[1]), (d[0], y0, d[1]), (d[0], y1, d[1]), (c[0], y1, c[1])], K2["conc_d"], hint=((d[1] - c[1]), 0, -(d[0] - c[0])))
            mb.face([(a[0], y0, a[1]), (b[0], y0, b[1]), (d[0], y0, d[1]), (c[0], y0, c[1])], col, hint=(0, -1, 0))
            mb.face([(a[0], y1, a[1]), (b[0], y1, b[1]), (d[0], y1, d[1]), (c[0], y1, c[1])], col, hint=(0, 1, 0))
        mb = _MB[0]
        for sx in (-1, 1):
            xa, xb = sorted((sx * abs(po[0][0]), sx * abs(pi_[0][0])))
            mb.face([(xa, y0, 0), (xb, y0, 0), (xb, y1, 0), (xa, y1, 0)], K2["conc_d"], hint=(0, 0, -1))

    def cf(a, b):
        return K2["moss"] if (a[1] + b[1]) / 2 > 3.3 else K2["conc"]

    _MB[0] = mb
    pb_o, pb_i = prof(2.4), prof(2.0)
    pc_o, pc_i = prof(2.5), prof(2.0)
    ring(pb_o, pb_i, -5.0, 5.0, cf)
    ring(pc_o, pc_i, 5.0, 6.0, lambda a, b: K2["conc"], skipk=(3, 4))
    ring(pc_o, pc_i, -6.0, -5.0, lambda a, b: K2["conc"], skipk=(9, 10))
    for y, x0, x1 in ((-3.0, 1.1, 2.2), (0.5, -1.1, -2.2), (3.5, 1.1, 2.2)):
        stick(mb, (x0, y, 4.3), (x1, y, 3.2), 0.12, K2["dead_d"])


_MB = [None]


def tarp(mb):
    tops = {(1, 1): 3.0, (-1, 1): 2.85, (1, -1): 2.95, (-1, -1): 2.9}
    for (sx, sy), h in tops.items():
        stick(mb, (sx * 3.3, sy * 4.3, 0.0), (sx * 3.2, sy * 4.2, h), 0.2, K2["wood_d"])
    xs = [-3.5 + 1.75 * i for i in range(5)]
    yy = [-4.5 + 2.25 * j for j in range(5)]

    def z(x, y):
        u = (x + 3.5) / 7.0
        v = (y + 4.5) / 9.0
        zc = (tops[(-1, -1)] * (1 - u) * (1 - v) + tops[(1, -1)] * u * (1 - v) + tops[(-1, 1)] * (1 - u) * v + tops[(1, 1)] * u * v) - 0.12
        return zc - 0.85 * (1 - (x / 3.5) ** 2) * (1 - (y / 4.5) ** 2)

    for i in range(4):
        for j in range(4):
            if (i, j) in ((3, 1), (0, 2)):
                continue
            p = lambda x, y: (x, y, z(x, y))
            slab(mb, p(xs[i], yy[j]), p(xs[i + 1], yy[j]), p(xs[i + 1], yy[j + 1]), p(xs[i], yy[j + 1]), 0.05,
                 K2["tarp"] if (i + j) % 2 == 0 else K2["tarp2"], top=K2["tarp2"] if (i + j) % 2 == 0 else K2["tarp"])
    for x0, x1, y in ((-2.6, -1.9, 4.5), (0.6, 1.3, -4.5), (3.5, 3.5, 0.5)):
        if x0 == x1:
            zz = z(3.5, y)
            zb = max(1.85, zz - 0.9)
            # sarkan etek, branda kenar yuzunden 1 cm iceride (es-duzlemli degil)
            b2(mb, 3.43, 3.49, y - 0.35, y + 0.35, zb, zz, K2["tarp"], skip=("+z", "-z"))
        else:
            xm = (x0 + x1) / 2
            zz = z(xm, y)
            zb = max(1.85, zz - 0.9)
            b2(mb, x0, x1, y - 0.04 if y > 0 else y + 0.01, y - 0.01 if y > 0 else y + 0.04, zb, zz, K2["tarp"], skip=("+z", "-z"))


# ------------------------------------------------------------ 2) ARKASINA SAKLANILAN YERLER
def bus(mb):
    for y in (-3.6, 3.4):
        for s in (-1, 1):
            xa, xb = sorted((s * 0.95, s * 1.3))
            cylX(mb, y, 0.5, xa, xb, 0.5, 8, K2["tire"], cap=K2["metal"])
    # govde yanlari teker kapaklarindan (x=+-1.3) 1 cm iceride
    b2(mb, -1.29, 1.29, -5.45, 5.45, 0.3, 1.5, K2["burnt"], top=K2["soot"], skip=("-z",))
    b2(mb, -1.2, 1.2, -5.45, 5.45, 1.5, 2.5, K2["glass"], skip=("-z", "+z"))
    for k in range(9):
        y = -4.9 + 1.2 * k
        if k == 5:
            continue
        b2(mb, -1.3, 1.3, y - 0.12, y + 0.12, 1.5, 2.5, K2["burnt"] if k % 2 == 0 else K2["rust_d"], skip=("-z", "+z"))
    b2(mb, -1.25, 1.25, -5.45, -2.0, 2.5, 3.2, K2["soot"], top=K2["char"], skip=("-z",))
    b2(mb, -1.25, 1.25, -2.0, 1.5, 2.5, 2.75, K2["char"], top=K2["soot"], skip=("-z",))
    b2(mb, -1.25, 1.25, 1.5, 5.45, 2.5, 3.1, K2["soot"], top=K2["char"], skip=("-z",))
    b2(mb, -1.1, 1.1, 5.45, 5.5, 1.6, 2.4, K2["glass"])
    b2(mb, -1.1, 1.1, -5.5, -5.45, 1.6, 2.4, K2["glass"])
    b2(mb, -1.3, 1.3, 5.45, 5.5, 0.3, 1.0, K2["rust"], skip=("-z",))
    rbox(mb, 1.15, 4.3, 1.2, 0.08, 1.0, 1.8, K2["rust_d"], rz=0.28)


def wreck(mb):
    # govde yanlari teker kapaklarindan (x=+-1.2) 1 cm iceride
    b2(mb, -1.19, 1.19, -2.5, 2.5, 0.25, 1.0, K2["rust"], top=K2["rust_d"], skip=("-z",))
    b2(mb, -1.0, 1.0, -1.2, 0.9, 1.0, 1.35, K2["rust_d"], top=K2["wood_d"])
    for y in (-1.6, 1.6):
        cylX(mb, y, 0.35, 0.95, 1.2, 0.35, 8, K2["tire"], cap=K2["metal"])
        cylX(mb, y, 0.35, -1.2, -0.95, 0.35, 8, K2["tire"], cap=K2["metal"])
    rbox(mb, 0.0, 2.38, 0.45, 1.9, 0.24, 0.3, K2["metal"], rx=0.45)
    rbox(mb, 0.1, 0.2, 1.7, 1.9, 3.8, 0.7, K2["steel"], rz=0.1, rx=0.03, top=K2["rust_d"])
    rbox(mb, 0.1, -0.2, 2.25, 1.5, 1.9, 0.45, K2["olive"], rz=0.1, top=K2["rust"])
    rbox(mb, -0.1, -0.3, 2.75, 1.6, 3.4, 0.55, K2["rust"], rz=-0.15, top=K2["rust_d"])
    rbox(mb, -0.1, -0.5, 3.15, 1.3, 1.7, 0.5, K2["rust_d"], rz=-0.15, top=K2["steel"])
    rbox(mb, 0.0, 1.9, 1.5, 0.3, 0.1, 0.5, K2["char"], rz=0.2)


def ruin(mb):
    xe = [-2.7, -1.7, -0.75, 0.75, 1.7, 2.7]
    hh = [3.2, 4.5, 2.5, 4.5, 3.2]
    cc = [K2["soot"], K2["brick"], K2["char"], K2["brick"], K2["soot"]]
    for i in range(5):
        b2(mb, xe[i], xe[i + 1], -3.5, -2.7, 0, hh[i], cc[i], top=K2["char"], skip=("-z",))
    b2(mb, -0.75, 0.75, -2.7, -1.2, 0, 4.5, K2["brick"], skip=("-z",))
    b2(mb, -0.65, 0.65, -2.6, -1.3, 4.5, 6.7, K2["stone_m"])
    b2(mb, -0.75, 0.75, -2.7, -1.2, 6.7, 7.0, K2["soot"], top=K2["char"])
    # ocak agzi bacanin on yuzunden (y=-1.2) 1 cm disarida
    b2(mb, -0.45, 0.45, -1.25, -1.19, 0.2, 1.4, K2["char"], skip=("-y",))
    for s in (-1, 1):
        for (ya, yb, h, c) in ((-3.5, -2.5, 4.0, K2["char"]), (-2.5, -1.5, 3.2, K2["soot"]), (-1.5, -0.5, 2.0, K2["brick"])):
            xa, xb = sorted((s * 2.7, s * 3.5))
            b2(mb, xa, xb, ya, yb, 0, h, c, top=K2["char"], skip=("-z",))
    rb = [(-1.5, 0.8, 0.8, 0.6, 0.12), (1.5, 0.8, 0.8, 0.6, 0.12), (0.0, 3.2, 1.0, 0.6, 0.1), (-2.2, 2.2, 0.6, 0.5, 0.08), (2.2, 2.2, 0.6, 0.5, 0.08)]
    for x, y, sx, sy, h in rb:
        b2(mb, x - sx / 2, x + sx / 2, y - sy / 2, y + sy / 2, 0, h * 2, K2["soot"], top=K2["char"], skip=("-z",))


def hay_wall(mb):
    ext_y(mb, [(-1.5, 0.12), (-1.38, 0), (1.38, 0), (1.5, 0.12), (1.5, 0.88), (1.38, 1.0), (-1.38, 1.0), (-1.5, 0.88)], -5, 5, K2["mold"])
    ext_y(mb, [(-1.35, 1.1), (1.45, 1.1), (1.45, 1.9), (1.3, 2.0), (-1.25, 2.0), (-1.35, 1.9)], -5, 5, K2["straw_d"])
    ext_y(mb, [(-1.25, 2.0), (1.2, 2.0), (1.2, 2.8), (0.9, 3.0), (-0.6, 3.0), (-1.1, 2.6)], -5, 5, K2["straw"])
    b2(mb, -1.3, 1.3, -5, 5, 1.0, 1.1, K2["wood_d"], skip=("-z", "+z"))


# ------------------------------------------------------------ 3) ICINE GOMULUNEN YERLER
def bush(mb):
    R = random.Random(11)

    def pt(r, a, z):
        return (r * math.cos(a), r * math.sin(a), z)

    for i in range(55):
        a = R.uniform(0, 2 * math.pi)
        stick(mb, pt(R.uniform(0, 0.5), a, R.uniform(0.0, 0.3)), pt(R.uniform(0.9, 1.75), a + R.uniform(-0.5, 0.5), R.uniform(0.6, 1.65)),
              R.uniform(0.06, 0.1), R.choice([K2["dead"], K2["dead_d"], K2["twig"]]))
    for k in range(4):
        stick(mb, pt(0.2, k * math.pi / 2, 0.1), pt(1.75, k * math.pi / 2, 1.0), 0.08, K2["dead_d"])
    stick(mb, (0, 0, 0.1), (0.1, 0.1, 1.7), 0.09, K2["twig"])
    for i in range(45):
        a = R.uniform(0, 2 * math.pi)
        p = pt(R.uniform(0.4, 1.6), a, R.uniform(0.3, 1.5))
        rbox(mb, p[0], p[1], p[2], 0.28, 0.2, 0.04, R.choice([K2["leaf1"], K2["leaf2"], K2["leaf3"]]), rz=R.uniform(0, 3), rx=R.uniform(-0.8, 0.8))


def tall_grass(mb):
    R = random.Random(5)
    edge = [(2.8, 0.0), (-2.8, 0.0), (0.0, 2.8), (0.0, -2.8)]
    for c in range(34):
        if c >= 30:
            cx, cy = edge[c - 30]
        else:
            cr = 2.9 * math.sqrt(R.random())
            ca = R.uniform(0, 2 * math.pi)
            cx, cy = cr * math.cos(ca), cr * math.sin(ca)
        for k in range(5):
            bx = cx + R.uniform(-0.25, 0.25)
            by = cy + R.uniform(-0.25, 0.25)
            h = 1.8 if (c == 0 and k == 0) else R.uniform(1.2, 1.78)
            lean = R.uniform(0.1, 0.45)
            la = R.uniform(0, 2 * math.pi)
            tip = (bx + lean * math.cos(la), by + lean * math.sin(la), h)
            a0 = R.uniform(0, 2 * math.pi)
            base = [(bx + 0.09 * math.cos(a0 + 2 * math.pi * i / 3), by + 0.09 * math.sin(a0 + 2 * math.pi * i / 3), 0.0) for i in range(3)]
            col = (K2["straw"], K2["straw_d"], K2["mold"])[(c + k) % 3]
            ax = (bx + lean * 0.4 * math.cos(la), by + lean * 0.4 * math.sin(la), h * 0.33)
            for i in range(3):
                mb.face([base[i], base[(i + 1) % 3], tip], col, away=ax)


def grave_hole(mb):
    b2(mb, -1.0, -0.8, -1.6, 1.6, 0, 0.2, K2["soil"], top=K2["soil_d"], skip=("-z",))
    b2(mb, 0.0, 0.2, -1.6, 1.6, 0, 0.2, K2["soil"], top=K2["soil_d"], skip=("-z",))
    b2(mb, -0.8, 0.0, -1.6, -1.4, 0, 0.2, K2["soil"], top=K2["soil_d"], skip=("-z", "-x", "+x"))
    b2(mb, -0.8, 0.0, 1.4, 1.6, 0, 0.2, K2["soil"], top=K2["soil_d"], skip=("-z", "-x", "+x"))
    b2(mb, -1.0, 0.2, 1.6, 1.75, 0, 0.08, K2["soil_d"], skip=("-z",))
    b2(mb, -1.0, 0.2, -1.75, -1.6, 0, 0.08, K2["soil_d"], skip=("-z",))
    b2(mb, -1.0, 0.0, -1.4, 1.4, 0.02, 0.02 + 0.001, K2["hole"], skip=("-z", "+x", "-x", "+y", "-y"))
    b2(mb, 0.2, 1.0, -1.75, 1.75, 0, 0.08, K2["soil_d"], skip=("-z",))
    c = [(0.2, -1.1, 0), (1.0, -1.1, 0), (1.0, 1.1, 0), (0.2, 1.1, 0), (0.45, -0.6, 0.8), (0.85, -0.5, 0.78), (0.85, 0.6, 0.8), (0.45, 0.5, 0.74)]
    hexa(mb, c, K2["soil"], top=K2["soil_d"], skip=("b",))
    c2 = [(0.2, 0.4, 0), (0.95, 0.4, 0), (0.95, 1.5, 0), (0.2, 1.5, 0), (0.4, 0.7, 0.45), (0.8, 0.7, 0.4), (0.8, 1.2, 0.45), (0.4, 1.2, 0.4)]
    hexa(mb, c2, K2["soil_d"], top=K2["soil"], skip=("b",))
    stick(mb, (0.62, -0.05, 0.45), (0.72, 0.05, 0.78), 0.06, K2["wood"])
    rbox(mb, 0.58, -0.08, 0.3, 0.28, 0.04, 0.34, K2["rust"], rz=0.3)


# ------------------------------------------------------------ ANA AKIS
PARTS = [
    ("HauntBarnWall", barn_wall, (0.5, 10, 6.0)),
    ("HauntBarnRoof", barn_roof, (15, 21, 4)),
    ("HauntBigCrypt", big_crypt, (12, 14, 7)),
    ("HauntCulvert", culvert, (5, 12, 4.6)),
    ("HauntTarp", tarp, (7, 9, 3)),
    ("HauntBus", bus, (2.6, 11, 3.2)),
    ("HauntWreckPile", wreck, (2.4, 5, 3.4)),
    ("HauntRuinCorner", ruin, (7, 7, 7)),
    ("HauntHayWall", hay_wall, (3, 10, 3)),
    ("HauntBush", bush, (3.5, 3.5, 1.7)),
    ("HauntTallGrass", tall_grass, (6, 6, 1.8)),
    ("HauntGraveHole", grave_hole, (2, 3.5, 0.8)),
]

# (x, y, z) -> bosluk icinde mi?  z orijinal (alt = 0) koordinatta
VOIDS = {
    "HauntBigCrypt": [("ic", lambda x, y, z: abs(x) < 4.99 and -5.99 < y < 5.99 and 0.45 < z < 5.99),
                      ("giris", lambda x, y, z: abs(x) < 2.49 and 6.01 < y < 6.99 and 0.45 < z < 5.99)],
    "HauntCulvert": [("ic", lambda x, y, z: abs(y) < 5.99 and 0.02 < z < 4.1 and (abs(x) < 1.95 if z < 2.1 else x * x + (z - 2.1) ** 2 < 1.95 ** 2))],
    "HauntTarp": [("alt", lambda x, y, z: abs(x) < 3.0 and abs(y) < 4.0 and 0.02 < z < 1.8)],
    "HauntRuinCorner": [("on", lambda x, y, z: -0.39 < y < 3.5 and z > 0.33)],
}


def void_report(ob, key, dims):
    out = {}
    for name, fn in VOIDS.get(key, []):
        n = 0
        for p in ob.data.polygons:
            c = p.center
            if fn(c.x, c.y, c.z + dims[2] / 2):
                n += 1
        out[name] = n
    return out


def render_all(objs):
    os.makedirs(OUT_REN, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 32
    try:
        sc.cycles.use_denoising = False
    except Exception:
        pass
    sc.render.resolution_x = 512
    sc.render.resolution_y = 512
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("HW")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.03, 0.035, 0.05, 1.0)
    bg.inputs[1].default_value = 1.0
    sc.world = w
    gm = bpy.data.meshes.new("Ground")
    gm.from_pydata([(-400, -400, 0), (400, -400, 0), (400, 400, 0), (-400, 400, 0)], [], [(0, 1, 2, 3)])
    gm.update()
    g = bpy.data.objects.new("Ground", gm)
    sc.collection.objects.link(g)
    g.location = (0, 0, -0.005)
    mat = bpy.data.materials.new("GM")
    mat.use_nodes = True
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.09, 0.085, 0.075, 1.0)
    gm.materials.append(mat)
    ld = bpy.data.lights.new("Spot", "SPOT")
    ld.color = (1.0, 0.78, 0.35)
    ld.spot_size = math.radians(75)
    ld.spot_blend = 0.6
    ld.shadow_soft_size = 0.4
    sp = bpy.data.objects.new("Spot", ld)
    sc.collection.objects.link(sp)
    cd = bpy.data.cameras.new("Cam")
    cd.type = "ORTHO"
    cd.clip_end = 3000
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    for key, ob, dims, raw in objs:
        ob.hide_render = True
    for key, ob, dims, raw in objs:
        loc = ob.location.copy()
        ob.hide_render = False
        ob.location = (0, 0, dims[2] / 2)
        diag = math.sqrt(sum(d * d for d in dims))
        ctr = Vector((0, 0, dims[2] / 2))
        cam.location = ctr + Vector((0.3, 1.0, 0.45)).normalized() * diag * 2.5
        cam.rotation_euler = (ctr - cam.location).to_track_quat("-Z", "Y").to_euler()
        cd.ortho_scale = diag * 1.12
        r = diag * 1.3
        sp.location = ctr + Vector((0.9, 1.0, 0.8)).normalized() * r
        sp.rotation_euler = (ctr - sp.location).to_track_quat("-Z", "Y").to_euler()
        ld.energy = 60 * r * r
        sc.render.filepath = os.path.join(OUT_REN, "hideout_" + key + ".png")
        bpy.ops.render.render(write_still=True)
        ob.hide_render = True
        ob.location = loc


def main():
    A.new_scene()
    only = [k.strip() for k in os.environ.get("HIDEOUT_KEYS", "").split(",") if k.strip()]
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
    changed = 0
    for i in range(0, len(px0), 4):
        old = tuple(px0[i:i + 4])
        if old != (128, 128, 128, 255) and old != tuple(px1[i:i + 4]):
            changed += 1
    T.export_all(objs)
    rep = []
    for key, ob, dims, raw in objs:
        tris, uv_ok, outp = T.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "measured": [round(ob.dimensions[i], 4) for i in range(3)],
                    "raw_dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)], "tris": tris,
                    "uv_in_cells": uv_ok, "normals_outward_pct": outp, "void_faces_inside": void_report(ob, key, dims),
                    "materials": [m.name for m in ob.data.materials]})
    if only and os.path.exists(OUT_REPORT):
        with open(OUT_REPORT, encoding="utf-8") as f:
            old = json.load(f)
        got = {r["key"]: r for r in rep}
        rep = [got.pop(r["key"], r) for r in old.get("parts", [])] + list(got.values())
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"palette_old_pixels_changed": changed, "new_palette_cells": len(new_cells or {}), "palette_substitutions": {"#" + k: v[1] for k, v in SUBS.items()}, "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN")
    try:
        render_all(objs)
        print("RENDERS_DONE")
    except Exception as e:
        print("RENDER_FAILED", repr(e))


if __name__ == "__main__":
    main()
