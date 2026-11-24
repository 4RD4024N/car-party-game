# -*- coding: utf-8 -*-
# build_bomb_factory.py - BOMBA modu: Bomba Fabrikasi parcalari, tasinan bomba ve arena tehlikeleri (34 FBX)
# Calistir: blender -b --factory-startup --python ArtSource/Party/_build/build_bomb_factory.py
# Cikti:
#   Assets/_Game/Art/Resources/Party/<Anahtar>.fbx
#   ArtSource/Party/BombFactory.blend
#   ArtSource/Renders/bomb_<Anahtar>.png
#   ArtSource/Party/_build/bomb_factory_report.json
# Not: sehir paleti dolu (bos hucre yok). Her renk paletteki en yakin mevcut renge oturtulur; palet degismez.
import bpy, bmesh, math, os, sys, json, random
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as A

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Resources", "Party")
OUT_REN = os.path.join(BASE, "ArtSource", "Renders")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Party", "BombFactory.blend")
OUT_REPORT = os.path.join(HERE, "bomb_factory_report.json")

# ---------------------------------------------------------------- palet: en yakin mevcut renk
_ORIG_CELL = A.cell_of
_SNAP = {}
_PAL = []


def near(h):
    h = h.lower().lstrip("#")
    if h in _SNAP:
        return _SNAP[h]
    if not _PAL:
        for cy in range(16):
            for cx in range(16):
                r, g, b, a = A._cellpx(cx, cy)
                _PAL.append(("%02x%02x%02x" % (r, g, b), (r, g, b)))
    rgb = tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
    best = min(_PAL, key=lambda e: sum((e[1][k] - rgb[k]) ** 2 for k in range(3)))
    _SNAP[h] = best[0]
    return best[0]


A.cell_of = lambda h: _ORIG_CELL(near(h))

# asph/asph_p/oil: the AsphaltWorn / Concrete surfaces (Art/Surfaces/surfaces.json), not PaintedMetal.
K = {
    "asph": "#55555E", "asph_p": "#5E605A", "oil": "#33373D", "mh": "#4A4F57",
    "conc": "#B9B8B0", "conc_l": "#D0CFC8", "conc_d": "#8E8D86", "conc_dd": "#7A7C74", "conc_dk": "#6B6E66",
    "wall": "#7A7C74", "wall_j": "#5E605A",
    "hz_y": "#F2C230", "hz_k": "#2B2B2B", "cap": "#4AA58E", "trim": "#5A5F66",
    "steel": "#8F979F", "steel_l": "#B6BDC4", "steel_d": "#5A5F66", "steel_dd": "#3A3C41",
    "rust": "#C9661A", "rust_d": "#A65C2A",
    "silver": "#C9CDD2", "silver_l": "#E6E6EA",
    "red": "#D9453A", "red_d": "#A82A22", "tail": "#D91F1F", "orange": "#F2801A",
    "blue": "#2A5FA8", "wood": "#B07A45", "wood_l": "#C48D55", "wood_d": "#8A6A2E",
    "card": "#C8B88C", "card_l": "#D8C68A", "tape": "#E2CFA3",
    "glass": "#3B4F60", "sky": "#A9C9E8", "lamp": "#FFF2BF", "white": "#EFEFEA", "plate": "#C9CDD2",
    "bomb": "#1F1F24", "bomb2": "#2A2A2E", "bomb_m": "#5A5F66", "bomb_l": "#9AA1A9",
    "rock1": "#8D8478", "rock2": "#7D746A", "rock3": "#9E9C94", "rock_d": "#5B5146", "moss": "#4F7A44", "moss2": "#6B9E5C",
    "tyre": "#2B2B2B", "tyre_t": "#33373D", "rim": "#18181A",
    "crane": "#E8502A", "upright": "#E8502A", "belt": "#2E2C2A", "cont_dk": "#33373D",
}
CONT = {"Red": "#9E2E24", "Blue": "#24579A", "Green": "#337342", "Orange": "#D9731A", "Grey": "#80858C", "Yellow": "#BFB333"}


def shade(h, f):
    h = near(h)
    return "#%02x%02x%02x" % tuple(max(0, min(255, int(int(h[i:i + 2], 16) * f))) for i in (0, 2, 4))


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


def bs(mb, a, b, ya, yb, z0, z1, col, **kw):
    b2(mb, min(a, b), max(a, b), min(ya, yb), max(ya, yb), z0, z1, col, **kw)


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


def loftX(mb, st, cy, cz, n, colfn, rot=None, cap0=None, cap1=None):
    rot = -math.pi / n if rot is None else rot
    rings = [[(x, cy + r * math.cos(rot + 2 * math.pi * i / n), cz + r * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]
             for (x, r) in st]
    for k in range(len(rings) - 1):
        xm = (st[k][0] + st[k + 1][0]) / 2
        for i in range(n):
            j = (i + 1) % n
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], colfn(i, k), away=(xm, cy, cz))
    if cap0:
        mb.face(rings[0], cap0, hint=(-1, 0, 0))
    if cap1:
        mb.face(rings[-1], cap1, hint=(1, 0, 0))


def revolve(mb, prof, n, cols, rot=0.0, cx=0.0, cy=0.0):
    # prof: (r, z) noktalari; kati cismin disi sagda kalacak sekilde (CCW) dolasilir
    for k in range(len(prof) - 1):
        a = prof[k]
        b = prof[k + 1]
        dr = b[0] - a[0]
        dz = b[1] - a[1]
        for i in range(n):
            t0 = rot + 2 * math.pi * i / n
            t1 = rot + 2 * math.pi * (i + 1) / n
            tm = (t0 + t1) / 2
            pts = [(cx + a[0] * math.cos(t0), cy + a[0] * math.sin(t0), a[1]), (cx + a[0] * math.cos(t1), cy + a[0] * math.sin(t1), a[1]),
                   (cx + b[0] * math.cos(t1), cy + b[0] * math.sin(t1), b[1]), (cx + b[0] * math.cos(t0), cy + b[0] * math.sin(t0), b[1])]
            mb.face(pts, cols[k], hint=(math.cos(tm) * dz, math.sin(tm) * dz, -dr))


def ext_y(mb, prof, ys, colfn, cap0=None, cap1=None):
    # prof: (x, z) CCW kesit; ys istasyonlari boyunca cekilir
    n = len(prof)
    for s in range(len(ys) - 1):
        ya, yb = ys[s], ys[s + 1]
        for e in range(n):
            a = prof[e]
            b = prof[(e + 1) % n]
            mb.face([(a[0], ya, a[1]), (b[0], ya, b[1]), (b[0], yb, b[1]), (a[0], yb, a[1])], colfn(e, s),
                    hint=(b[1] - a[1], 0, -(b[0] - a[0])))
    if cap0:
        mb.face([(p[0], ys[0], p[1]) for p in prof], cap0, hint=(0, -1, 0))
    if cap1:
        mb.face([(p[0], ys[-1], p[1]) for p in prof], cap1, hint=(0, 1, 0))


def beam(mb, p0, p1, w, col, h=None):
    h = h or w
    p0 = Vector(p0)
    p1 = Vector(p1)
    d = p1 - p0
    if d.length < 1e-6:
        return
    dn = d.normalized()
    ref = Vector((0, 0, 1)) if abs(dn.z) < 0.9 else Vector((1, 0, 0))
    a = dn.cross(ref).normalized() * (w / 2)
    b = dn.cross(a).normalized() * (h / 2)
    c = (p0 + p1) / 2
    q0 = [p0 + a + b, p0 - a + b, p0 - a - b, p0 + a - b]
    q1 = [p1 + a + b, p1 - a + b, p1 - a - b, p1 + a - b]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([q0[i], q0[j], q1[j], q1[i]], col, away=c)
    mb.face(q0, col, away=c)
    mb.face(q1, col, away=c)


def stripes(mb, O, U, V, u0, u1, v0, v1, w, cols, hint, slant=1.0):
    # sari-siyah capraz ikaz seridi: (u, v) duzleminde paralelkenarlar, u0..u1 arasina kirpilir
    h = (v1 - v0) * slant
    k = int(math.floor((u0 - h) / w)) - 1
    while k * w < u1:
        a = k * w
        poly = [(a, v0), (a + w, v0), (a + w + h, v1), (a + h, v1)]
        poly = A.clip_poly(poly, 0, u0, True)
        if len(poly) >= 3:
            poly = A.clip_poly(poly, 0, u1, False)
        if len(poly) >= 3:
            pts = [tuple(O[j] + p[0] * U[j] + p[1] * V[j] for j in range(3)) for p in poly]
            mb.face(pts, cols[k % 2], hint=hint)
        k += 1


def quad_uv(mb, O, U, V, u0, u1, v0, v1, col, hint):
    pts = [tuple(O[j] + u * U[j] + v * V[j] for j in range(3)) for (u, v) in ((u0, v0), (u1, v0), (u1, v1), (u0, v1))]
    mb.face(pts, col, hint=hint)


SIDES = [((1, 0, 0), (0, 1, 0)), ((-1, 0, 0), (0, -1, 0)), ((0, 1, 0), (-1, 0, 0)), ((0, -1, 0), (1, 0, 0))]


def banded_sides(mb, half, bands, w):
    # bands: [(z0, z1, renk | "stripe")]
    for n, t in SIDES:
        O = (n[0] * half, n[1] * half, 0.0)
        for z0, z1, kind in bands:
            if kind == "stripe":
                stripes(mb, O, t, (0, 0, 1), -half, half, z0, z1, w, (K["hz_y"], K["hz_k"]), n)
            else:
                quad_uv(mb, O, t, (0, 0, 1), -half, half, z0, z1, kind, n)


def grid_top(mb, x0, x1, y0, y1, z, cuts, seam, cplate, cseam):
    def iv(a, b):
        p = [a]
        for c in cuts:
            p += [c - seam / 2, c + seam / 2]
        p.append(b)
        return [(p[i], p[i + 1], i % 2 == 1) for i in range(len(p) - 1)]
    for xa, xb, sx in iv(x0, x1):
        for ya, yb, sy in iv(y0, y1):
            mb.face([(xa, ya, z), (xb, ya, z), (xb, yb, z), (xa, yb, z)], cseam if (sx or sy) else cplate, hint=(0, 0, 1))


def lattice(mb, cx, cy, h, z0, z1, npan, chord, brace, col, zsafe=False):
    # kare kafes kule: 4 kosebent, her panelde her yuzde kesisen caprazlar, panel aralarinda yatay bagi
    # zsafe: iki capraz ve yatay bag ayni duzlemde kesisiyor (z-fighting); kalinliklarini 8 mm farkla ayir,
    #        koselerde ust uste binen komsu yatay baglarin yuksekligini de 8 mm farkla ayir
    #        (dik caprazlarda beam() w/h eksenleri yer degistirir: ikinci caprazin iki olcusu de kalin)
    dw = 0.008 if zsafe else 0.0
    for sx in (-1, 1):
        for sy in (-1, 1):
            b2(mb, cx + sx * h - chord / 2, cx + sx * h + chord / 2, cy + sy * h - chord / 2, cy + sy * h + chord / 2, z0, z1, col)
    zs = [z0 + (z1 - z0) * k / npan for k in range(npan + 1)]
    cs = [(cx + h, cy - h), (cx + h, cy + h), (cx - h, cy + h), (cx - h, cy - h)]
    for k in range(npan):
        za, zb = zs[k], zs[k + 1]
        for f in range(4):
            a = cs[f]
            b = cs[(f + 1) % 4]
            beam(mb, (a[0], a[1], za), (b[0], b[1], zb), brace, col, h=brace)
            beam(mb, (b[0], b[1], za), (a[0], a[1], zb), brace + dw, col, h=brace + dw)
    for z in zs[1:-1]:
        for f in range(4):
            a = cs[f]
            b = cs[(f + 1) % 4]
            beam(mb, (a[0], a[1], z), (b[0], b[1], z), brace - dw, col, h=brace + (dw if f % 2 else 0.0))


def sector(mb, r0, r1, t0, t1, z0, z1, col, top=None):
    p = [(r0 * math.cos(t0), r0 * math.sin(t0)), (r1 * math.cos(t0), r1 * math.sin(t0)),
         (r1 * math.cos(t1), r1 * math.sin(t1)), (r0 * math.cos(t1), r0 * math.sin(t1))]
    pprism(mb, p, z0, z1, col, top=top)


def octagon(cx, cy, r, n=8, rot=0.0):
    return [(cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]


# ================================================================ 1) zemin, duvar, meydan
def floor(mb):
    # 144 x 144 x 1.0: koyu asfalt; ust yuz duz, yer yer 2 cm yama, rogar kapagi, yag lekesi
    b2(mb, -72, 72, -72, 72, 0, 0.98, K["asph"])
    for x, y, w, h in ((-40, -22, 9, 5), (28, 36, 6, 10), (-12, 50, 11, 4), (50, -44, 7, 7), (-56, 12, 5, 13), (18, -26, 4, 6)):
        b2(mb, x - w / 2, x + w / 2, y - h / 2, y + h / 2, 0.98, 1.0, K["asph_p"], skip=("-z",))
    for x, y in ((-30, 30), (36, -12), (6, 60), (-60, -58), (58, 22)):
        pprism(mb, octagon(x, y, 0.45), 0.98, 1.0, K["mh"], bottom=False)
    for x, y, s in ((-20, 16, 1.6), (40, 8, 2.2), (-46, -40, 1.8), (14, -54, 1.4)):
        pts = [(x + s * 1.0, y), (x + s * 0.5, y + s * 0.8), (x - s * 0.4, y + s * 0.7), (x - s * 1.1, y + s * 0.1),
               (x - s * 0.6, y - s * 0.7), (x + s * 0.5, y - s * 0.6)]
        pprism(mb, pts, 0.98, 1.0, K["oil"], bottom=False)


def wall(mb):
    # 1.5 x 10 x 3.2: prekast beton duvar; arena tarafi +X, iki uzun yuz bitmis; boyuna gerilir: Y'de tekrar yok
    L = 5.0
    b2(mb, -0.75, 0.75, -L, L, 0, 0.3, K["conc_dk"], top=K["conc_d"])
    b2(mb, -0.62, 0.62, -L, L, 0.3, 0.42, K["conc_dk"], top=K["conc_d"])
    b2(mb, -0.55, 0.55, -L, L, 0.42, 1.66, K["wall"])
    b2(mb, -0.52, 0.52, -L, L, 1.66, 1.74, K["wall_j"])
    b2(mb, -0.55, 0.55, -L, L, 1.74, 3.0, K["wall"])
    b2(mb, -0.6, 0.6, -L, L, 3.0, 3.2, K["conc"])


def plaza(mb):
    # 24 x 24 x 1.2: yukseltilmis beton meydan, pahli ust kenar, yanlarda capraz ikaz seridi, sig plaka derzleri
    S = 12.0
    banded_sides(mb, S, [(0.0, 0.25, K["conc_d"]), (0.25, 0.85, "stripe"), (0.85, 1.05, K["conc_d"])], 1.2)
    c = 11.85
    for (ax, ay), (bx, by) in (((S, -S), (S, S)), ((S, S), (-S, S)), ((-S, S), (-S, -S)), ((-S, -S), (S, -S))):
        sa = c / S
        mb.face([(ax, ay, 1.05), (bx, by, 1.05), (bx * sa, by * sa, 1.2), (ax * sa, ay * sa, 1.2)], K["conc"], away=(0, 0, 0))
    grid_top(mb, -c, c, -c, c, 1.2, (-6.0, 0.0, 6.0), 0.08, K["conc"], K["conc_d"])
    mb.face([(-S, -S, 0), (S, -S, 0), (S, S, 0), (-S, S, 0)], K["conc_d"], hint=(0, 0, -1))


def ramp(mb):
    # 8 x 10 x 0.5: beton rampa plakasi; iki yanda sari kenar bandi, ust yuz duz; boyuna gerilir
    b2(mb, -3.6, 3.6, -5, 5, 0, 0.5, K["conc_d"], top=K["conc_d"])
    for s in (-1, 1):
        bs(mb, s * 3.6, s * 4.0, -5, 5, 0, 0.5, K["hz_k"], top=K["hz_y"])


def kicker(mb):
    # 6 x 10 x 0.5: celik atlama rampasi; ust yuzde sari-siyah chevron (ucu +Y), yanlarda kalin celik kenar profili
    xw = 2.7
    b2(mb, -xw, xw, -5, 5, 0, 0.44, K["steel_d"], skip=("+z",))
    k = 0.55
    w = 0.8
    c = -5.0
    idx = 0
    while c < 5.0 + k * xw + w:
        for side in (-1, 1):
            pts = [(0.0, c), (side * xw, c - k * xw), (side * xw, c - k * xw + w), (0.0, c + w)]
            pts = A.clip_poly(pts, 1, -5.0, True)
            if len(pts) >= 3:
                pts = A.clip_poly(pts, 1, 5.0, False)
            if len(pts) >= 3:
                mb.face([(p[0], p[1], 0.44) for p in pts], K["hz_y"] if idx % 2 == 0 else K["hz_k"], hint=(0, 0, 1))
        c += w
        idx += 1
    for s in (-1, 1):
        bs(mb, s * xw, s * 3.0, -5, 5, 0, 0.5, K["steel_dd"], top=K["steel"])


def pedestal(mb):
    # 6 x 6 x 1.5: dev bombanin kaidesi; ust kenara yakin ikaz bandi, dort yuzde bos levha
    b2(mb, -3, 3, -3, 3, 0, 0.1, K["conc_dd"])
    banded_sides(mb, 2.95, [(0.1, 1.1, K["conc_dk"]), (1.1, 1.3, K["rust"]), (1.3, 1.4, K["conc_dk"])], 0.3)
    b2(mb, -3, 3, -3, 3, 1.4, 1.5, K["conc_dd"], top=K["conc_d"])
    for n, t in SIDES:
        a = (n[0] * 2.95, n[1] * 2.95)
        b = (n[0] * 2.996, n[1] * 2.996)  # bos levha (3.0) kabartmanin 4 mm onunde: ayni duzlemde degil
        ua = (t[0] * -1.5, t[1] * -1.5)
        ub = (t[0] * 1.5, t[1] * 1.5)
        xs = [a[0] + ua[0], a[0] + ub[0], b[0] + ua[0], b[0] + ub[0]]
        ys = [a[1] + ua[1], a[1] + ub[1], b[1] + ua[1], b[1] + ub[1]]
        b2(mb, min(xs), max(xs), min(ys), max(ys), 0.32, 0.98, K["conc_d"], top=K["conc_d"])
        xs2 = [a[0] + ua[0] * 0.95, a[0] + ub[0] * 0.95, b[0] * 1.0006 + ua[0] * 0.95, b[0] * 1.0006 + ub[0] * 0.95]
        quad_uv(mb, (n[0] * 3.0, n[1] * 3.0, 0), t, (0, 0, 1), -1.4, 1.4, 0.38, 0.92, K["plate"], n)
    # ust yuz ve alt yuz (kapali govde)
    mb.face([(-2.95, -2.95, 0.1), (2.95, -2.95, 0.1), (2.95, 2.95, 0.1), (-2.95, 2.95, 0.1)], K["conc_dk"], hint=(0, 0, -1))


def bomb(mb, nseg, nlat, rivet_rows, nriv, big):
    # cizgi film bombasi: koseli kure, perincli celik kusak, parlama lekesi; fitil ve tepe kapagi yok
    R = 2.9
    RZ = 3.0
    cz = 3.0
    lats = [-90 + 180.0 * k / nlat for k in range(nlat + 1)]
    rings = []
    for la in lats:
        a = math.radians(la)
        rings.append([(R * math.cos(a) * math.cos(2 * math.pi * i / nseg), R * math.cos(a) * math.sin(2 * math.pi * i / nseg),
                       cz + RZ * math.sin(a)) for i in range(nseg)])
    for k in range(nlat):
        lc = -90 + 180.0 * (k + 0.5) / nlat
        for i in range(nseg):
            ac = 360.0 * (i + 0.5) / nseg
            col = K["bomb2"] if lc < -25 else K["bomb"]
            if big:
                if 118 <= ac <= 165 and 26 <= lc <= 52:
                    col = K["bomb_l"]
                elif 100 <= ac <= 180 and 14 <= lc <= 66:
                    col = K["bomb_m"]
            else:
                if 125 <= ac <= 160 and 28 <= lc <= 50:
                    col = K["bomb_l"]
            j = (i + 1) % nseg
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], col, away=(0, 0, cz))
    cyl(mb, 0, 0, cz - 0.34, cz + 0.34, 2.98, 2.98, nseg, K["steel_dd"], top=K["steel_d"], bcol=K["steel_d"])
    for row in rivet_rows:
        for i in range(nriv):
            a = 2 * math.pi * (i + 0.5) / nriv
            beam(mb, (2.9 * math.cos(a), 2.9 * math.sin(a), cz + row), (2.99 * math.cos(a), 2.99 * math.sin(a), cz + row), 0.12, K["steel"])


def giant(mb):
    # 6 x 6 x 6
    bomb(mb, 24, 14, (-0.17, 0.17), 24, True)


def carried(mb):
    # 1.1 x 1.1 x 1.1: kucuk, sade, koyu; acik renk yuz az
    bomb(mb, 16, 10, (0.0,), 8, False)


# ================================================================ 2) konteyner sahalari ve hangarlar
def container(mb, body):
    # 2.45 x 12.2 x 2.6: 40'lik konteyner. +Y ucunda cift kapi, -Y ucu duz panel, alt yuz bitmis
    X = 1.225
    Y = 6.1
    H = 2.6
    c = body
    cd = shade(body, 0.78)
    dk = K["cont_dk"]
    st = K["steel_l"]
    P = 0.16
    for sx in (-1, 1):
        for sy in (-1, 1):
            xa, xb = sorted((sx * X, sx * (X - P)))
            ya, yb = sorted((sy * Y, sy * (Y - P)))
            b2(mb, xa, xb, ya, yb, 0, 0.12, dk)
            b2(mb, xa, xb, ya, yb, 0.12, H - 0.12, c)
            b2(mb, xa, xb, ya, yb, H - 0.12, H, dk)
    yi = Y - P
    for sx in (-1, 1):
        bs(mb, sx * (X - 0.12), sx * X, -yi, yi, 0, 0.18, c)
        bs(mb, sx * (X - 0.12), sx * X, -yi, yi, H - 0.15, H, c)
    # govde cekirdegi ve dikey sac oluklari
    b2(mb, -1.15, 1.15, -yi, yi, 0.18, H - 0.15, cd, top=c, bot=dk)
    yy = -yi + 0.08
    while yy + 0.15 <= yi - 0.05:
        for sx in (-1, 1):
            bs(mb, sx * 1.14, sx * 1.2, yy, yy + 0.15, 0.18, H - 0.15, c, skip=("+z", "-z"))  # uclari raylarin icinde
        yy += 0.3
    # tavan: hafif oluk
    b2(mb, -(X - 0.12), X - 0.12, -yi, yi, H - 0.15, H - 0.08, c)
    yy = -yi + 0.2
    while yy + 0.22 <= yi - 0.1:
        b2(mb, -1.08, 1.08, yy, yy + 0.22, H - 0.08, H - 0.05, cd, top=c, skip=("-z",))
        yy += 0.6
    # alt yuz: enine kirisler (vincten duserken gorunur)
    yy = -yi + 0.3
    while yy + 0.12 <= yi - 0.2:
        b2(mb, -(X - 0.12), X - 0.12, yy, yy + 0.12, 0.03, 0.18, dk, skip=("+z",))
        yy += 1.0
    for s in (-1, 1):
        bs(mb, -(X - 0.12), X - 0.12, s * 0.95, s * 1.35, 0.0, 0.18, dk, skip=("+z",))
    # uc cerceveleri
    for sy in (-1, 1):
        bs(mb, -(X - P), X - P, sy * yi, sy * Y, H - 0.2, H, c)
        bs(mb, -(X - P), X - P, sy * yi, sy * Y, 0, 0.2, c)
    # -Y: duz panel
    bs(mb, -(X - P), X - P, -(Y - 0.06), -yi, 0.2, H - 0.2, cd)
    # +Y: cift kapi
    b2(mb, -(X - P), X - P, yi, Y - 0.06, 0.2, H - 0.2, c)
    # kapi donanimi kapi yuzune (Y - 0.06) yaslanir: arka yuzleri gizli, cizilmez
    b2(mb, -0.012, 0.012, Y - 0.06, Y - 0.05, 0.2, H - 0.2, dk, skip=("-y",))
    for x in (-0.78, -0.3, 0.3, 0.78):
        b2(mb, x - 0.025, x + 0.025, Y - 0.06, Y - 0.015, 0.3, H - 0.3, st, skip=("-y",))
        b2(mb, x - 0.05, x + 0.05, Y - 0.06, Y, 0.24, 0.32, st, skip=("-y",))
        b2(mb, x - 0.05, x + 0.05, Y - 0.06, Y, H - 0.32, H - 0.24, st, skip=("-y",))
        sg = 1 if x > 0 else -1
        bs(mb, x, x - sg * 0.22, Y - 0.04, Y - 0.005, 1.18, 1.24, st)
    for sx in (-1, 1):
        for z in (0.45, 1.0, 1.55, 2.05):
            bs(mb, sx * 0.97, sx * (X - P), Y - 0.06, Y - 0.02, z, z + 0.12, dk, skip=("-y",))


def pallet(mb):
    # 2.2 x 2.2 x 1.2: ahsap palet, ustunde kayisla bagli koli ve sandik yigini
    W = 1.1
    for y in (-0.95, 0.0, 0.95):
        b2(mb, -W, W, y - 0.15, y + 0.15, 0, 0.03, K["wood_d"])
    for x in (-0.95, 0.0, 0.95):
        for y in (-0.95, 0.0, 0.95):
            b2(mb, x - 0.15, x + 0.15, y - 0.15, y + 0.15, 0.03, 0.13, K["wood"])
    for i in range(7):
        x = -W + 0.12 + i * (2 * W - 0.24) / 6
        b2(mb, x - 0.12, x + 0.12, -W, W, 0.13, 0.16, K["wood"], top=K["wood_l"])
    for x0, x1 in ((-1.05, -0.02), (0.02, 1.05)):
        for y0, y1 in ((-1.05, -0.02), (0.02, 1.05)):
            b2(mb, x0, x1, y0, y1, 0.16, 0.62, K["card"], top=K["card_l"])
    b2(mb, -1.05, -0.02, -1.05, -0.02, 0.62, 1.06, K["card"], top=K["card_l"])
    b2(mb, -1.05, -0.02, 0.02, 1.05, 0.62, 0.98, K["card"], top=K["card_l"])
    b2(mb, -1.05, -0.02, -0.57, -0.5, 1.06, 1.065, K["tape"], skip=("-z",))
    b2(mb, -1.05, -0.02, 0.5, 0.57, 0.98, 0.985, K["tape"], skip=("-z",))
    # sandik
    b2(mb, 0.05, 1.02, -1.02, 1.02, 0.62, 1.17, K["wood"], skip=("+z", "-z"))  # ust: kapak, alt: koyu bant ortuyor
    b2(mb, 0.02, 1.05, -1.05, 1.05, 1.17, 1.2, K["wood_l"])
    b2(mb, 0.02, 1.05, -1.05, 1.05, 0.62, 0.68, K["wood_d"])
    for x0, x1 in ((0.02, 0.1), (0.97, 1.05)):
        for y0, y1 in ((-1.05, -0.97), (0.97, 1.05)):
            b2(mb, x0, x1, y0, y1, 0.68, 1.17, K["wood_d"], skip=("+z", "-z"))
    # gerdirme kayislari
    for z in (0.34, 0.86):
        b2(mb, -1.08, 1.08, 1.05, 1.08, z, z + 0.05, K["blue"])
        b2(mb, -1.08, 1.08, -1.08, -1.05, z, z + 0.05, K["blue"])
        b2(mb, 1.05, 1.08, -1.05, 1.05, z, z + 0.05, K["blue"])
        b2(mb, -1.08, -1.05, -1.05, 1.05, z, z + 0.05, K["blue"])


def rack(mb):
    # 1.6 x 12 x 3.5: depo raf sistemi; turuncu-kirmizi dikmeler, mavi kirisler, 3 kat, kartonlar ve kasalar
    ys = [-5.95, -3.57, -1.19, 1.19, 3.57, 5.95]
    up = K["upright"]
    for y in ys:
        for sx in (-1, 1):
            bs(mb, sx * 0.7, sx * 0.8, y - 0.05, y + 0.05, 0.02, 3.5, up)
            bs(mb, sx * 0.66, sx * 0.8, y - 0.05, y + 0.05, 0.0, 0.02, K["steel_d"])
        zs = [0.2, 1.0, 1.8, 2.6, 3.4]
        for k in range(len(zs) - 1):
            xa, xb = (-0.72, 0.72) if k % 2 == 0 else (0.72, -0.72)
            # zikzak caprazlar uclarda ayni duzlemde ust uste biniyor: kalinliklar 8 mm farkli
            beam(mb, (xa, y, zs[k]), (xb, y, zs[k + 1]), 0.05 if k % 2 == 0 else 0.058, K["steel"], h=0.05)
        beam(mb, (-0.72, y, 0.2), (0.72, y, 0.2), 0.042, K["steel"], h=0.05)
        beam(mb, (-0.72, y, 3.4), (0.72, y, 3.4), 0.042, K["steel"], h=0.05)
    for L in (1.1, 2.2, 3.3):
        for sx in (-1, 1):
            bs(mb, sx * 0.71, sx * 0.79, -5.9, 5.9, L, L + 0.12, K["blue"])
        b2(mb, -0.71, 0.71, -5.9, 5.9, L + 0.08, L + 0.12, K["steel_l"])
    rnd = random.Random(11)
    cols = [K["card"], K["card_l"], K["wood"], K["blue"], K["card"], K["red"]]
    for b in range(5):
        y0 = ys[b] + 0.08
        y1 = ys[b + 1] - 0.08
        ym = (y0 + y1) / 2
        for zb, hmax in ((0.0, 0.95), (1.22, 0.88), (2.32, 0.88)):
            for ya, yb in ((y0, ym - 0.04), (ym + 0.04, y1)):
                hw = rnd.uniform(0.45, 0.64)
                h = rnd.uniform(0.45, hmax)
                col = cols[rnd.randrange(len(cols))]
                z0 = zb
                if zb == 0.0:
                    b2(mb, -0.62, 0.62, ya + 0.02, yb - 0.02, 0.0, 0.12, K["wood"], top=K["wood_l"])
                    z0 = 0.12
                    h = min(h, hmax - 0.12)
                top = K["card_l"] if col in (K["card"],) else None
                b2(mb, -hw, hw, ya + 0.05, yb - 0.05, z0, z0 + h, col, top=top)
                if rnd.random() < 0.5 and h < hmax - 0.35:
                    b2(mb, -hw * 0.7, hw * 0.6, ya + 0.15, ym if ya < ym else yb - 0.15, z0 + h, z0 + h + 0.3, K["card"], top=K["card_l"])


def conveyor(mb):
    # 1.8 x 8 x 1.0: celik sase, koyu bant, iki yanda korkuluk; bacaklar yalniz uclarda, boyuna makara sirasi yok
    for sx in (-1, 1):
        bs(mb, sx * 0.76, sx * 0.9, -4, 4, 0.5, 0.78, K["steel_d"], top=K["steel"])
    b2(mb, -0.76, 0.76, -3.86, 3.86, 0.6, 0.76, K["steel_dd"], top=K["belt"])
    for y in (-3.86, 3.86):
        loftX(mb, [(-0.752, 0.12), (0.752, 0.12)], y, 0.64, 10, lambda i, k: K["belt"], cap0=K["steel"], cap1=K["steel"])
    for y in (-3.6, 3.6):
        for sx in (-1, 1):
            bs(mb, sx * 0.78, sx * 0.88, y - 0.06, y + 0.06, 0.02, 0.5, K["steel"])
            bs(mb, sx * 0.74, sx * 0.9, y - 0.12, y + 0.12, 0.0, 0.02, K["steel_dd"])
        beam(mb, (-0.83, y, 0.22), (0.83, y, 0.22), 0.06, K["steel"])
    for sx in (-1, 1):
        bs(mb, sx * 0.84, sx * 0.9, -4, 4, 0.93, 1.0, K["rust"])
        for y in (-3.92, 3.92):
            bs(mb, sx * 0.84, sx * 0.9, y - 0.04, y + 0.04, 0.78, 0.93, K["rust"])
    b2(mb, -0.5, 0.5, 3.0, 3.5, 0.2, 0.5, K["blue"], top=K["steel_l"])


def boiler(mb):
    # 4 x 4 x 6: paslı turuncu-celik kazan; kusaklar, manometre ve vana (-Y), dikey boru (+X), merdiven (-X)
    cyl(mb, 0, 0, 0, 0.3, 1.75, 1.75, 16, K["conc_dk"], top=K["conc_d"])
    cyl(mb, 0, 0, 0.3, 5.2, 1.6, 1.6, 16, K["rust"])
    for z in (1.4, 2.9, 4.4):
        cyl(mb, 0, 0, z, z + 0.15, 1.66, 1.66, 16, K["steel_d"], top=K["steel"])
    cyl(mb, 0, 0, 5.2, 5.85, 1.6, 0.55, 16, K["rust_d"], bottom=False)
    cyl(mb, 0, 0, 5.85, 6.0, 0.55, 0.55, 16, K["steel"], top=K["steel_l"])
    # dikey boru
    cyl(mb, 1.85, 0, 0.3, 5.5, 0.15, 0.15, 10, K["steel"], top=K["steel_l"])
    for z in (0.8, 5.3):
        b2(mb, 1.55, 1.85, -0.1, 0.1, z, z + 0.18, K["steel"])  # ust kelepce boru agzindan 2 cm asagida
    # merdiven
    for y0, y1 in ((-0.26, -0.21), (0.21, 0.26)):
        b2(mb, -2.0, -1.94, y0, y1, 0.3, 5.6, K["steel_d"])
        for z in (1.0, 3.0, 5.0):
            b2(mb, -1.94, -1.58, y0, y1, z, z + 0.06, K["steel_d"])
    z = 0.6
    while z < 5.5:
        b2(mb, -1.99, -1.95, -0.21, 0.21, z, z + 0.04, K["steel_d"])
        z += 0.35
    # manometre
    b2(mb, -0.54, -0.46, -1.8, -1.58, 2.36, 2.44, K["steel"])
    cylY(mb, -0.5, 2.62, -1.84, -1.74, 0.22, 12, K["steel_dd"])
    cylY(mb, -0.5, 2.62, -1.88, -1.84, 0.18, 12, K["white"])
    b2(mb, -0.52, -0.38, -1.9, -1.88, 2.6, 2.64, K["red_d"])
    # vana
    cylY(mb, 0.6, 1.2, -1.92, -1.58, 0.07, 8, K["steel"])
    cylY(mb, 0.6, 1.2, -2.0, -1.92, 0.3, 8, K["tail"])
    # +Y: muayene kapagi ve flansli boru agzi
    cylY(mb, -0.6, 3.4, 1.55, 1.72, 0.42, 12, K["steel"], cap=K["steel_d"])
    cylY(mb, 0.6, 0.9, 1.55, 1.92, 0.12, 8, K["steel"])
    cylY(mb, 0.6, 0.9, 1.92, 2.0, 0.2, 8, K["steel_d"], cap=K["steel_d"])


def chimney(mb):
    # 1 x 1 x 6: celik baca; kusaklar, tepede halka, agzi is karasi
    cyl(mb, 0, 0, 0, 0.15, 0.5, 0.5, 16, K["steel_d"], top=K["steel"])
    cyl(mb, 0, 0, 0.15, 5.7, 0.42, 0.42, 16, K["steel"], top=K["oil"])
    for z in (1.8, 3.6):
        cyl(mb, 0, 0, z, z + 0.1, 0.46, 0.46, 16, K["steel_d"])
    revolve(mb, [(0.35, 5.7), (0.5, 5.7), (0.5, 6.0), (0.35, 6.0), (0.35, 5.7)], 16,
            [K["steel_d"], K["steel_dd"], K["steel_d"], K["oil"]])


def shed_roof(mb):
    # 27 x 25 x 0.4: duz oluklu sac cati; iki yuz bitmis, kenar profili, saydam isiklik panelleri
    b2(mb, -13.5, 13.5, 12.25, 12.5, 0, 0.4, K["steel_dd"], top=K["steel_d"])
    b2(mb, -13.5, 13.5, -12.5, -12.25, 0, 0.4, K["steel_dd"], top=K["steel_d"])
    b2(mb, 13.25, 13.5, -12.25, 12.25, 0, 0.4, K["steel_dd"], top=K["steel_d"])
    b2(mb, -13.5, -13.25, -12.25, 12.25, 0, 0.4, K["steel_dd"], top=K["steel_d"])
    b2(mb, -13.25, 13.25, -12.25, 12.25, 0.12, 0.28, K["steel_d"], top=K["steel"])
    x = -12.85
    while x < 13.0:
        b2(mb, x - 0.1, x + 0.1, -12.25, 12.25, 0.28, 0.35, K["steel_l"], skip=("-z",))
        x += 1.0
    for cx, cy in ((-6.5, -6.0), (6.5, -6.0), (-6.5, 6.0), (6.5, 6.0), (0.0, 0.0)):
        b2(mb, cx - 1.2, cx + 1.2, cy - 2.5, cy + 2.5, 0.1, 0.37, K["sky"])
    for y in (-8.0, -2.7, 2.7, 8.0):
        b2(mb, -13.25, 13.25, y - 0.08, y + 0.08, 0.0, 0.12, K["steel_dd"])


def shed_pillar(mb):
    # 0.8 x 0.8 x 7: celik I-profil kolon, taban plakasi, alt 1 m'de sari-siyah ikaz bandi
    b2(mb, -0.4, 0.4, -0.4, 0.4, 0, 0.06, K["steel_dd"], top=K["steel_d"])
    b2(mb, -0.3, 0.3, -0.3, 0.3, 6.94, 7.0, K["steel_dd"], top=K["steel_d"])
    zs = [0.06 + k * 0.188 for k in range(6)]
    for sy in (-1, 1):
        for k in range(5):
            bs(mb, -0.3, 0.3, sy * 0.24, sy * 0.3, zs[k], zs[k + 1], K["hz_y"] if k % 2 == 0 else K["hz_k"],
               skip=("-z",) if k == 0 else ())
        bs(mb, -0.3, 0.3, sy * 0.24, sy * 0.3, 1.0, 6.94, K["steel"])
    for k in range(5):
        b2(mb, -0.03, 0.03, -0.24, 0.24, zs[k], zs[k + 1], K["hz_y"] if k % 2 == 0 else K["hz_k"], skip=("-z",) if k == 0 else ())
    b2(mb, -0.03, 0.03, -0.24, 0.24, 1.0, 6.94, K["steel_d"])
    # taban berkitmeleri: ust uste binen iki levha yerine ayni yeri kaplayan tek levha (x -0.14..0.14)
    for sy in (-1, 1):
        beam(mb, (0.0, sy * 0.15, 0.06), (0.0, sy * 0.15, 0.4), 0.03, K["steel_dd"], h=0.28)


def shed_wall(mb):
    # 0.6 x 10 x 7: oluklu sac dis duvar; altta 1 m beton etek, ustte kenar profili; iki yuz bitmis
    b2(mb, -0.3, 0.3, -5, 5, 0, 1.0, K["conc_dk"], top=K["conc_d"])
    b2(mb, -0.2, 0.2, -5, 5, 1.0, 6.8, K["steel_d"], skip=("+z", "-z"))  # alt: beton etek, ust: kenar profili
    y = -4.85
    while y + 0.2 <= 4.95:
        for sx in (-1, 1):
            bs(mb, sx * 0.18, sx * 0.26, y, y + 0.2, 1.0, 6.8, K["steel"], skip=("+z", "-z"))
        y += 0.5
    b2(mb, -0.3, 0.3, -5, 5, 6.8, 7.0, K["steel_dd"], top=K["steel"])


# ================================================================ 3) caddeler
def barrel(mb, body, band):
    # 1.1 x 1.1 x 1.6: 200 litrelik celik varil, iki kaburga, kapakta tipa
    prof = [(0, 0), (0.53, 0), (0.55, 0.03), (0.55, 0.08), (0.52, 0.1), (0.52, 0.5), (0.55, 0.53), (0.55, 0.58), (0.52, 0.61),
            (0.52, 1.0), (0.55, 1.03), (0.55, 1.08), (0.52, 1.11), (0.52, 1.5), (0.55, 1.53), (0.55, 1.6), (0.49, 1.6),
            (0.49, 1.56), (0, 1.56)]
    cols = [K["steel_dd"]] + [body] * 17
    if band:
        cols[8] = K["hz_k"]
    revolve(mb, prof, 16, cols, rot=0.0)
    cyl(mb, 0.25, 0, 1.54, 1.6, 0.07, 0.07, 8, K["steel"], top=K["steel_l"])
    cyl(mb, -0.25, 0.05, 1.54, 1.58, 0.04, 0.04, 6, K["steel"])


def barrel_red(mb):
    barrel(mb, K["red"], False)
    # beyaz eskenar dortgen ikaz levhasi (-Y yuzu)
    zc = 0.805
    d = [(0, zc + 0.17), (-0.17, zc), (0, zc - 0.17), (0.17, zc)]
    y0, y1 = -0.535, -0.49
    mb.face([(p[0], y0, p[1]) for p in d], K["white"], hint=(0, -1, 0))
    mb.face([(p[0], y1, p[1]) for p in d], K["white"], hint=(0, 1, 0))
    for i in range(4):
        a = d[i]
        b = d[(i + 1) % 4]
        mb.face([(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])], K["white"], away=(0, -0.51, zc))
    d2 = [(0, zc + 0.1), (-0.1, zc), (0, zc - 0.1), (0.1, zc)]
    mb.face([(p[0], y0 - 0.004, p[1]) for p in d2], K["red_d"], hint=(0, -1, 0))


def barrel_yellow(mb):
    barrel(mb, K["blue"], True)


def tanker(mb):
    # 14 x 3.1 x 4.4, uzun eksen X, gerilmiyor. Carpisma: sase 14 x 2.6 (z 0.5-1.3), tank cap 3 / boy 13 / merkez z 2.9
    cz = 2.9
    n = 16

    def tc(i, k):
        if k != 1:
            return K["silver"]
        if i in (0, 8):
            return K["red"]
        if i in (3, 4, 5):
            return K["silver_l"]
        return K["silver"]
    loftX(mb, [(-6.8, 1.12), (-6.55, 1.5), (3.75, 1.5), (4.0, 1.12)], 0, cz, n, tc, cap0=K["silver"], cap1=K["silver"])
    for x in (-4.3, -1.4, 1.5):
        loftX(mb, [(x - 0.06, 1.525), (x + 0.06, 1.525)], 0, cz, n, lambda i, k: K["steel"], cap0=K["steel"], cap1=K["steel"])
    # ust yurume yolu ve yatik korkuluk
    b2(mb, -6.2, 3.4, -0.29, 0.29, 4.355, 4.4, K["steel_d"], top=K["steel"])
    for s in (-1, 1):
        bs(mb, -6.0, 3.2, s * 0.31, s * 0.37, 4.3, 4.37, K["steel_l"], skip=("-z",))  # alt yuzler tankin icinde
        for x in (-5.8, -3.0, -0.2, 2.6):
            bs(mb, x - 0.03, x + 0.03, s * 0.29, s * 0.34, 4.3, 4.39, K["steel_l"], skip=("-z",))
    # yanda merdiven (+Y, arka uca yakin)
    for x0 in (-6.05, -5.5):
        b2(mb, x0, x0 + 0.06, 1.48, 1.55, 1.2, 4.3, K["steel_l"])
    z = 1.45
    while z < 4.2:
        b2(mb, -5.99, -5.5, 1.5, 1.54, z, z + 0.04, K["steel_l"])
        z += 0.35
    # -Y: hortum dolabi ve yazi icin bos levha (oyun "YANICI" yaziyor)
    b2(mb, -2.6, 0.6, -1.54, -1.2, 1.15, 1.75, K["steel_d"], top=K["steel"])
    b2(mb, -1.02, -0.98, -1.55, -1.54, 1.2, 1.7, K["steel_dd"])
    b2(mb, -1.9, 1.9, -1.5, -1.3, 2.8, 3.4, K["red_d"])
    # uclarda ikaz levhalari
    b2(mb, -6.84, -6.8, -0.45, 0.45, 2.6, 3.0, K["orange"])
    b2(mb, 4.0, 4.04, -0.45, 0.45, 3.4, 3.8, K["orange"])
    # sase
    for s in (-1, 1):
        bs(mb, -6.9, 6.9, s * 0.42, s * 0.6, 0.75, 1.05, K["steel_dd"], skip=("+x",))  # +X ucu tamponun icinde
        bs(mb, -2.6, 3.0, s * 1.22, s * 1.3, 0.6, 0.9, K["steel_l"])
        bs(mb, -6.2, -2.8, s * 0.82, s * 1.32, 1.02, 1.1, K["steel_dd"])
    b2(mb, -6.9, 6.9, -0.42, 0.42, 0.85, 0.95, K["steel_dd"], skip=("+x",))
    for x in (-5.0, -2.0, 1.0, 3.3):
        b2(mb, x - 0.15, x + 0.15, -1.0, 1.0, 1.05, 1.75, K["steel_d"])
    b2(mb, -7.0, -6.85, -1.25, 1.25, 0.5, 0.8, K["hz_k"])
    for s in (-1, 1):
        bs(mb, -7.0, -6.95, s * 0.9, s * 1.2, 0.82, 0.95, K["tail"])
        bs(mb, -6.95, -6.85, s * 0.9, s * 1.2, 0.8, 0.82, K["hz_k"])
    # tekerlekler
    for x in (-5.6, -4.5, -3.4, 4.3, 6.2):
        cylY(mb, x, 0.5, -1.28, -0.85, 0.5, 12, K["tyre"])
        cylY(mb, x, 0.5, 0.85, 1.28, 0.5, 12, K["tyre"])
        cylY(mb, x, 0.5, -1.32, -1.28, 0.25, 8, K["steel_l"])
        cylY(mb, x, 0.5, 1.28, 1.32, 0.25, 8, K["steel_l"], cap=K["steel_l"])
    # cekici
    b2(mb, 3.9, 4.9, -0.7, 0.7, 1.05, 1.2, K["steel_dd"])
    b2(mb, 5.0, 6.9, -1.2, 1.2, 1.0, 3.4, K["orange"])
    b2(mb, 6.9, 6.93, -1.05, 1.05, 2.3, 3.2, K["glass"])
    for s in (-1, 1):
        bs(mb, 5.9, 6.7, s * 1.2, s * 1.23, 2.3, 3.1, K["glass"])
        bs(mb, 6.9, 6.96, s * 0.85, s * 1.1, 1.25, 1.45, K["lamp"])
        bs(mb, 5.1, 5.9, s * 1.2, s * 1.25, 1.0, 1.08, K["steel_d"])
    b2(mb, 6.9, 6.95, -0.75, 0.75, 1.2, 2.0, K["steel_dd"])
    b2(mb, 6.9, 7.0, -1.25, 1.25, 0.6, 1.05, K["steel_d"])
    b2(mb, 5.1, 5.9, -1.25, -0.95, 0.55, 0.95, K["steel_l"])
    ext_y(mb, [(5.0, 3.4), (6.6, 3.4), (6.3, 3.7), (5.0, 4.0)], [-1.1, 1.1], lambda e, s: K["orange"], cap0=K["orange"], cap1=K["orange"])
    cyl(mb, 4.75, 1.0, 1.1, 3.9, 0.08, 0.08, 8, K["steel_l"])


def jersey(mb):
    # 0.8 x 6 x 1.0: New Jersey bariyeri; kademeli profil, tek kirmizi-beyaz reflektor bandi, alt uclarda forklift yuvalari
    P = [(-0.4, 0), (0.4, 0), (0.4, 0.15), (0.26, 0.35), (0.18, 0.55), (0.16, 0.65), (0.12, 1.0), (-0.12, 1.0), (-0.16, 0.65),
         (-0.18, 0.55), (-0.26, 0.35), (-0.4, 0.15)]
    ys = [-3.0, -2.7, -2.2, -2.0, -1.0, 0.0, 1.0, 2.0, 2.2, 2.7, 3.0]

    def cf(e, s):
        ym = (ys[s] + ys[s + 1]) / 2
        if e in (4, 8):
            return K["red"] if int(math.floor(ym)) % 2 == 0 else K["white"]
        if e in (1, 11) and (2.2 <= abs(ym) <= 2.7):
            return K["steel_dd"]
        if e == 6:
            return K["conc_l"]
        return K["conc"]
    ext_y(mb, P, ys, cf, cap0=K["conc_d"], cap1=K["conc_d"])


def crane(mb):
    # 34 x 4 x 23.2, gerilmiyor. Kule ekseni x=0 (bbox X: -9..25 => pivot kulenin 8 m +X'inde)
    # Carpisma: 4 x 4 x 1 beton taban, kule ekseninde 1.8 x 1.8 x 22 kule
    C = K["crane"]
    b2(mb, -2, 2, -2, 2, 0, 1.0, K["conc_dk"], top=K["conc_d"])
    for sx in (-1, 1):
        for sy in (-1, 1):
            bs(mb, sx * 0.6, sx * 1.05, sy * 0.6, sy * 1.05, 1.0, 1.1, K["steel_dd"])
    lattice(mb, 0, 0, 0.825, 1.1, 21.6, 7, 0.15, 0.07, C, zsafe=True)
    b2(mb, -1.1, 1.1, -1.1, 1.1, 21.6, 22.0, K["steel_d"], top=K["steel"])
    # bom (jib): ucgen kafes, -9..+25
    for y in (-0.55, 0.55):
        b2(mb, -9.0, 25.0, y - 0.075, y + 0.075, 22.0, 22.15, C)
    b2(mb, -9.0, 25.0, -0.075, 0.075, 23.05, 23.2, C)
    xs = [-8.9, -6.0, -3.0, 0.0, 2.5, 5.0, 7.5, 10.0, 12.5, 15.0, 17.5, 20.0, 22.5, 24.9]
    for i in range(len(xs) - 1):
        xa, xb = xs[i], xs[i + 1]
        for y in (-0.55, 0.55):
            # tepede bulusan zikzak caprazlar ayni duzlemde: kalinliklar 8 mm farkli
            if i % 2 == 0:
                beam(mb, (xa, y, 22.075), (xb, 0, 23.125), 0.06, C)
            else:
                beam(mb, (xa, 0, 23.125), (xb, y, 22.075), 0.068, C, h=0.06)
    for x in xs:
        beam(mb, (x, -0.55, 22.075), (x, 0.55, 22.075), 0.05, C)
    for y in (-0.55, 0.55):
        ew = 0.06 if y < 0 else 0.068  # iki uc dikmesi tepede ayni duzlemde bulusuyor
        beam(mb, (-8.95, y, 22.1), (-8.95, 0, 23.1), ew, C, h=0.06)
        beam(mb, (24.95, y, 22.1), (24.95, 0, 23.1), ew, C, h=0.06)
    # karsi agirlik bloklari (karsi kolun altinda)
    for x0 in (-8.6, -7.6, -6.6):
        b2(mb, x0, x0 + 0.9, -0.85, 0.85, 20.3, 21.95, K["conc"], top=K["conc_d"])
    b2(mb, -8.7, -5.6, -0.65, 0.65, 21.95, 22.0, K["steel_dd"])
    # operator kabini
    b2(mb, 1.1, 1.25, -0.3, 0.3, 21.6, 22.0, K["steel_dd"], skip=("-x",))  # tablanin +X yuzune yaslanir
    b2(mb, 0.95, 2.45, -0.75, 0.75, 20.3, 21.6, K["white"], top=K["steel"])
    b2(mb, 2.45, 2.48, -0.62, 0.62, 20.7, 21.45, K["glass"])
    for s in (-1, 1):
        bs(mb, 1.2, 2.3, s * 0.75, s * 0.78, 20.7, 21.45, K["glass"])
    # araba (trolley): kuleden +20 m
    b2(mb, 19.4, 20.6, -0.7, 0.7, 21.55, 21.98, K["steel_dd"], top=K["steel_d"])
    for x in (19.6, 20.4):
        for s in (-1, 1):
            bs(mb, x - 0.1, x + 0.1, s * 0.48, s * 0.62, 21.98, 22.02, K["steel"])


def bridge_deck(mb):
    # 9 x 20 x 0.5: beton tabla; yanlarda damlalik, iki kisa uc yuzunde (+-Y) capraz ikaz seridi
    b2(mb, -4.5, 4.5, -10, 10, 0.15, 0.5, K["conc_d"], top=K["conc"], skip=("+y", "-y"))
    b2(mb, -4.38, 4.38, -10, 10, 0, 0.15, K["conc_dd"], skip=("+z",), bot=K["conc_dd"])
    for s in (-1, 1):
        stripes(mb, (0.0, s * 10.0, 0.0), (1, 0, 0), (0, 0, 1), -4.5, 4.5, 0.15, 0.5, 0.45, (K["hz_y"], K["hz_k"]), (0, s, 0))


def bridge_pillar(mb):
    # 0.9 x 0.9 x 3.7: celik kolon, taban ve baslik plakasi
    b2(mb, -0.45, 0.45, -0.45, 0.45, 0, 0.08, K["steel_dd"], top=K["steel_d"])
    pprism(mb, octagon(0, 0, 0.3, 8, math.pi / 8), 0.08, 3.62, K["steel"])
    b2(mb, -0.45, 0.45, -0.45, 0.45, 3.62, 3.7, K["steel_dd"], top=K["steel_d"])
    for a in range(4):
        t = math.pi / 2 * a
        c, s = math.cos(t), math.sin(t)
        beam(mb, (0.3 * c, 0.3 * s, 0.08), (0.42 * c, 0.42 * s, 0.08), 0.04, K["steel_d"], h=0.01)
        beam(mb, (0.36 * c, 0.36 * s, 0.08), (0.3 * c, 0.3 * s, 0.4), 0.032, K["steel_d"], h=0.032)  # taban seridinden 8 mm ince
        beam(mb, (0.36 * c, 0.36 * s, 3.62), (0.3 * c, 0.3 * s, 3.3), 0.032, K["steel_d"], h=0.032)


def bridge_rail(mb):
    # 0.25 x 20 x 0.9: sari celik bariyer; dikmeler ve iki yatay boru
    y = -9.85
    while y <= 9.86:
        b2(mb, -0.06, 0.06, y - 0.06, y + 0.06, 0.02, 0.9, K["cap"])
        b2(mb, -0.125, 0.125, y - 0.125, y + 0.125, 0, 0.02, K["steel_d"])
        y += 2.19
    for z in (0.45, 0.8):
        cylY(mb, 0, z, -10, 10, 0.05, 8, K["cap"])


def tyre(mb):
    # 2.2 x 2.2 x 0.6: yatirilmis kamyon lastigi; radyal dis bloklari, ortasi koyu bos jant deligi
    prof = [(0.55, 0.1), (0.68, 0.0), (0.96, 0.0), (1.03, 0.08), (1.03, 0.52), (0.96, 0.6), (0.68, 0.6), (0.55, 0.5), (0.55, 0.1)]
    revolve(mb, prof, 20, [K["tyre_t"], K["tyre"], K["tyre_t"], K["tyre"], K["tyre_t"], K["tyre"], K["tyre_t"], K["rim"]])
    for i in range(0, 20, 2):
        sector(mb, 1.02, 1.1, 2 * math.pi * i / 20, 2 * math.pi * (i + 1) / 20, 0.1, 0.5, K["tyre_t"])


def light_mast(mb):
    # 0.7 x 0.7 x 16: kafes direk, +X yuzunde tirmanma merdiveni, taban plakasi
    b2(mb, -0.35, 0.35, -0.35, 0.35, 0, 0.08, K["steel_dd"], top=K["steel_d"])
    lattice(mb, 0, 0, 0.2, 0.08, 15.9, 8, 0.08, 0.035, K["steel"], zsafe=True)
    b2(mb, -0.35, 0.35, -0.35, 0.35, 15.9, 16.0, K["steel_dd"], top=K["steel_d"])
    for y0, y1 in ((-0.2, -0.16), (0.16, 0.2)):
        b2(mb, 0.29, 0.33, y0, y1, 0.1, 15.9, K["steel_d"])
    z = 0.4
    while z < 15.7:
        b2(mb, 0.29, 0.33, -0.16, 0.16, z, z + 0.035, K["steel_d"])
        z += 0.45
    for z in (2.0, 6.0, 10.0, 14.0):
        for y in (-0.18, 0.18):
            b2(mb, 0.24, 0.29, y - 0.018, y + 0.018, z, z + 0.05, K["steel_d"], skip=("-x",))  # kosebentten merdivene


def light_head(mb):
    # 4 x 0.6 x 1.6: 2 x 4 projektor; lamba yuzleri acik sari ve +Y'ye bakiyor
    F = K["steel_dd"]
    for x0, x1 in ((-2.0, -1.94), (1.94, 2.0)):
        b2(mb, x0, x1, -0.3, -0.2, 0, 1.6, F)
    for z0 in (0.0, 0.76, 1.52):
        b2(mb, -1.94, 1.94, -0.3, -0.2, z0, z0 + 0.08, F)
    for zc in (0.42, 1.18):
        for xc in (-1.45, -0.48, 0.48, 1.45):
            b2(mb, xc - 0.44, xc + 0.44, -0.2, 0.24, zc - 0.32, zc + 0.32, K["steel_d"], top=K["steel"])
            b2(mb, xc - 0.38, xc + 0.38, 0.24, 0.28, zc - 0.26, zc + 0.26, K["lamp"])
            for (a, b, c, d) in ((-0.44, 0.44, 0.26, 0.32), (-0.44, 0.44, -0.32, -0.26), (-0.44, -0.38, -0.26, 0.26), (0.38, 0.44, -0.26, 0.26)):
                b2(mb, xc + a, xc + b, 0.24, 0.3, zc + c, zc + d, K["steel_dd"])


# ================================================================ 4) tehlike
def boulder(mb):
    # 3.4 x 3.4 x 3.4: koseli, catlakli gri-kahve kaya, birkac yosun lekesi; her yonden iyi gorunur
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.7)
    for v in bm.verts:
        n = v.co.normalized()
        d = 1.0 + 0.17 * noise.noise(n * 1.6 + Vector((3.1, 1.2, 0.4))) + 0.06 * noise.noise(n * 4.2 + Vector((0.7, 5.3, 2.2)))
        v.co = n * 1.7 * d
    rock = [K["rock1"], K["rock2"], K["rock3"], K["rock1"]]
    for f in bm.faces:
        c = f.calc_center_median()
        cn = c.normalized()
        m = noise.noise(cn * 2.3 + Vector((9.0, 2.0, 4.0)))
        cr = noise.noise(cn * 5.5 + Vector((1.0, 7.0, 3.0)))
        if m > 0.52:
            col = K["moss"] if m > 0.6 else K["moss2"]
        elif abs(cr) < 0.06:
            col = K["rock_d"]
        else:
            col = rock[int((noise.noise(cn * 3.1) + 1.0) * 2) % 4]
        mb.face([tuple(v.co) for v in f.verts], col, away=(0, 0, 0))
    bm.free()


# ---------------------------------------------------------------- ANA AKIS
PARTS = [
    ("BombFloor", floor, (144, 144, 1.0)),
    ("BombWall", wall, (1.5, 10, 3.2)),
    ("BombPlaza", plaza, (24, 24, 1.2)),
    ("BombRamp", ramp, (8, 10, 0.5)),
    ("BombKicker", kicker, (6, 10, 0.5)),
    ("BombPedestal", pedestal, (6, 6, 1.5)),
    ("BombGiant", giant, (6, 6, 6)),
]
for _name, _hex in CONT.items():
    PARTS.append(("BombContainer" + _name, (lambda h: (lambda mb: container(mb, h)))(_hex), (2.45, 12.2, 2.6)))
PARTS += [
    ("BombPallet", pallet, (2.2, 2.2, 1.2)),
    ("BombRack", rack, (1.6, 12, 3.5)),
    ("BombConveyor", conveyor, (1.8, 8, 1.0)),
    ("BombBoiler", boiler, (4, 4, 6)),
    ("BombChimney", chimney, (1, 1, 6)),
    ("BombShedRoof", shed_roof, (27, 25, 0.4)),
    ("BombShedPillar", shed_pillar, (0.8, 0.8, 7)),
    ("BombShedWall", shed_wall, (0.6, 10, 7)),
    ("BombBarrelRed", barrel_red, (1.1, 1.1, 1.6)),
    ("BombBarrelYellow", barrel_yellow, (1.1, 1.1, 1.6)),
    ("BombTanker", tanker, (14, 3.1, 4.4)),
    ("BombJersey", jersey, (0.8, 6, 1.0)),
    ("BombCrane", crane, (34, 4, 23.2)),
    ("BombBridgeDeck", bridge_deck, (9, 20, 0.5)),
    ("BombBridgePillar", bridge_pillar, (0.9, 0.9, 3.7)),
    ("BombBridgeRail", bridge_rail, (0.25, 20, 0.9)),
    ("BombTyre", tyre, (2.2, 2.2, 0.6)),
    ("BombLightMast", light_mast, (0.7, 0.7, 16)),
    ("BombLightHead", light_head, (4, 0.6, 1.6)),
    ("BombCarried", carried, (1.1, 1.1, 1.1)),
    ("HazardBoulder", boulder, (3.4, 3.4, 3.4)),
]
TRI_MAX = {"BombFloor": 300, "BombCarried": 800, "HazardBoulder": 800}
TRI_MIN = {"HazardBoulder": 300}
CAM_DIR = {"BombTanker": (1.0, -0.75, 0.55), "BombCrane": (0.35, 1.0, 0.45), "BombLightMast": (0.9, 0.6, 0.35)}


def fit(ob, dims):
    me = ob.data
    mn = [min(v.co[i] for v in me.vertices) for i in range(3)]
    mx = [max(v.co[i] for v in me.vertices) for i in range(3)]
    raw = [mx[i] - mn[i] for i in range(3)]
    c = [(mx[i] + mn[i]) / 2 for i in range(3)]
    for v in me.vertices:
        v.co = Vector(((v.co[i] - c[i]) * dims[i] / raw[i] for i in range(3)))
    me.update()
    return raw, c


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
    return tris, uv_ok


def export_all(objs):
    os.makedirs(OUT_FBX, exist_ok=True)
    for key, ob, dims, raw, rc in objs:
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
    w = bpy.data.worlds.new("BombWorld")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.66, 0.72, 0.78, 1.0)
    bg.inputs[1].default_value = 0.55
    sc.world = w
    gm = bpy.data.meshes.new("Ground")
    gm.from_pydata([(-400, -400, 0), (400, -400, 0), (400, 400, 0), (-400, 400, 0)], [], [(0, 1, 2, 3)])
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
    cd.clip_end = 3000
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    for key, ob, dims, raw, rc in objs:
        ob.hide_render = True
    for key, ob, dims, raw, rc in objs:
        loc = ob.location.copy()
        ob.hide_render = False
        ob.location = (0, 0, dims[2] / 2)
        diag = math.sqrt(dims[0] ** 2 + dims[1] ** 2 + dims[2] ** 2)
        ctr = Vector((0, 0, dims[2] / 2))
        d = Vector(CAM_DIR.get(key, (0.8, 1.0, 0.75))).normalized()
        cam.location = ctr + d * diag * 2.0
        cam.rotation_euler = (ctr - cam.location).to_track_quat("-Z", "Y").to_euler()
        cd.ortho_scale = diag * 1.1
        sc.render.filepath = os.path.join(OUT_REN, "bomb_" + key + ".png")
        bpy.ops.render.render(write_still=True)
        ob.hide_render = True
        ob.location = loc


def main():
    # BOMB_ONLY=BombCrane,BombRack : export/render only these keys (all parts are still built so the .blend and report stay whole)
    # BOMB_OUT=<dir>               : export the FBX there instead of Assets (scratch builds); skips the .blend, report and renders
    # BOMB_RENDERS=0               : skip the renders
    global OUT_FBX
    only = [k.strip() for k in os.environ.get("BOMB_ONLY", "").split(",") if k.strip()]
    scratch = bool(os.environ.get("BOMB_OUT"))
    if scratch:
        OUT_FBX = os.environ["BOMB_OUT"]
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
    sel = [o for o in objs if not only or o[0] in only]
    if scratch:
        export_all(sel)
        print("EXPORTED", len(sel), "->", OUT_FBX)
        return
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    new_cells = A.finish(OUT_BLEND)
    export_all(sel)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = check_mesh(ob)
        d = [round(ob.dimensions[i], 4) for i in range(3)]
        e = {"key": key, "target": list(dims), "measured": d, "raw_before_fit": [round(r, 3) for r in raw],
             "raw_dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)],
             "within_1pct": all(abs(d[i] / dims[i] - 1) <= 0.01 for i in range(3)),
             "tris": tris, "tris_ok": TRI_MIN.get(key, 20) <= tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok,
             "materials": [m.name for m in ob.data.materials]}
        if key == "BombCrane":
            e["tower_axis_from_pivot_x"] = round(-(rc[0]) * dims[0] / raw[0], 3)
        if key == "BombTanker":
            e["long_axis"] = "X" if d[0] == max(d) else "?"
        rep.append(e)
    snapped = {("#" + k).upper(): ("#" + v).upper() for k, v in _SNAP.items() if k != v}
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "palette_cells_added": {k: list(v) for k, v in (new_cells or {}).items()},
                   "palette_note": "Palet dolu (bos hucre yok); renkler en yakin mevcut hucreye oturtuldu, palet degismedi.",
                   "snapped_colors": snapped, "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)
    if os.environ.get("BOMB_RENDERS") == "0":
        return
    try:
        render_all(sel)
        print("RENDERS_DONE")
    except Exception as e:
        print("RENDER_FAILED", repr(e))


if __name__ == "__main__":
    main()
