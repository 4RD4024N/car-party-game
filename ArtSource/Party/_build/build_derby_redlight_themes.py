# -*- coding: utf-8 -*-
# build_derby_redlight_themes.py - YIKIM DERBISI: Ciftlik Camuru ve Liman Rihtimi; KIRMIZI ISIK: Sehir Caddesi ve Santiye
# Calistir: blender -b --factory-startup --python ArtSource/Party/_build/build_derby_redlight_themes.py
#   DR_ONLY=<Anahtar,Anahtar> yalnizca bu parcalari kurar ve disa aktarir (blend/rapor yazilmaz); DR_OUT=<klasor> FBX'leri oraya yazar
# Cikti:
#   Assets/_Game/Art/Resources/Party/<Anahtar>.fbx
#   ArtSource/Party/DerbyRedLightThemes.blend
#   ArtSource/Party/_build/derby_redlight_report.json
#   ArtSource/Renders/bomb_<Anahtar>.png (DR_RENDERS=1)
# Yardimcilar ve palet build_bomb_factory.py'den: renkler sehir paletinin en yakin hucresine oturur.
# Olculer (X, Y, Z) = Unity'de kutunun (x, z, y) boyutu; parca kutusuna birebir oturtulur.
# Duvar parcalari Y boyunca doser; ic (arena/yol) yuzu -X.
import bpy, math, os, sys, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism, revolve, beam, octagon = F.b2, F.cyl, F.pprism, F.revolve, F.beam, F.octagon
shade = F.shade
def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


D = {
    # farm
    "mud": "#66543D", "mud2": "#5C452E", "mud3": "#403326", "mudl": "#8A6E48", "puddle": "#4A4034",
    "hay": "#DBB85C", "hay_l": "#E6C35A", "hay_d": "#B89966", "hay_dd": "#8E7F4C", "hay_k": "#6B5C33",
    "grass": "#4A7838", "grass_l": "#5B9040", "grass_d": "#3F7A3A",
    "wood": "#7A5A3C", "wood_l": "#9E7A4C", "wood_d": "#5A4332", "wood_dd": "#45331F", "wood_g": "#6B4A2E",
    "barn": "#9E2E24", "barn_d": "#8C3D24", "trim": "#EFEFEA", "roof": "#3A3C41", "roof_d": "#2B2D33",
    "stone": "#8A8A85", "stone_d": "#7C7F76",
    "silo": "#8A8D92", "silo_l": "#B6BDC4", "silo_d": "#62666C",
    "tgreen": "#337342", "tyre": "#1A1A1C", "tyre2": "#2E2C2A", "hub": "#F5CC1A", "engine": "#4A4E54", "seat": "#18181A",
    "lamp": "#FFF2BF", "flag": "#C8403A", "tin": "#8A8D92", "tin_d": "#62666C",
    "skin": "#FADBBD", "skin2": "#C66A3D", "jeans": "#1E2E52",
    # dock
    "asph": "#2D2B29", "asph2": "#333339", "asph3": "#29292E", "conc": "#55555B", "conc2": "#62626A", "wet": "#3A3A40",
    "lw": "#E6E6E6", "ly": "#F5CC1A", "rail": "#8F979F", "sleeper": "#4B3524", "ballast": "#45454A", "hz_k": "#18181A",
    "jc": "#9A9A94", "jc_l": "#B0AFA8", "jc_d": "#808080", "oil": "#1F1D1C", "grate": "#232428",
    "steel": "#8F979F", "steel_l": "#B6BDC4", "steel_d": "#5A5F66", "steel_dd": "#3A3C41",
    "hull": "#172438", "hull_r": "#9E2E24", "white": "#E6E6EA", "deck": "#8C3D24", "cy": "#F5CC1A", "cr": "#CC1F1A",
    "glass": "#3B4F60", "beacon": "#FF591A", "orange_p": "#FF731A",
    # city
    "c_asph": "#333339", "c_asph2": "#2D2B29", "worn": "#55555E", "zebra": "#E6E6E6", "mh": "#4A4F57",
    "curb": "#9E9E98", "curb_l": "#B5AD98", "tile1": "#B0AFA8", "tile2": "#C8C7C0", "railc": "#3A444F",
    "planter": "#6B6B70", "soil": "#403326", "leaf": "#4A8442", "leaf2": "#5C9E4D", "leaf3": "#3A7A3A", "leaf4": "#2F6A32",
    "bar_r": "#D62828", "bar_w": "#F2F2ED", "cone": "#FF731A", "rubber": "#141417",
    "brick": "#8F4230", "brick_d": "#7A3E30", "cream": "#EBDDBE", "cream_d": "#D9C79E", "sandst": "#B5AD98", "sandst_d": "#A89F8C",
    "frame": "#E6E6E6", "frame_d": "#3A444F", "spandrel": "#4A5866", "mullion": "#C9CDD2", "shopbase": "#45454A",
    "roofc": "#62626A", "unit": "#8E949B", "trunk": "#6A4A28", "pole": "#2A3A47",
    # site
    "dirt": "#8C7F6B", "gravel": "#8C806B", "dirt_d": "#66543D", "dirt_dd": "#5C452E", "plate": "#5A5F66", "ply": "#B07A45",
    "sorange": "#D9731A", "swhite": "#F2F2ED", "feet": "#2E2C2A", "mesh": "#8F979F",
    "pipe": "#9A9A94", "pipe_d": "#8C8C8C", "pipe_in": "#6B6B70",
    "sbrick": "#B5553C", "sbrick_d": "#8F4230", "sbrick_dd": "#7A3E30", "pal": "#B07A45", "pal_d": "#8A6A2E",
    "strap": "#F2F2ED", "film": "#8FB4D9", "card": "#C8B88C",
    "slab": "#B9B8B0", "slab_d": "#9A9A94", "colc": "#A6ADB8", "rebar": "#8A4A24", "net": "#3E8A48", "net_d": "#4E5E48",
}
CONT = ["#9E2E24", "#24579A", "#337342", "#D9731A", "#8F979F"]
CLOTH = ["#C8403A", "#2A5FA8", "#FAD940", "#3E8A48", "#F28C26", "#EFEFEA", "#16223A", "#963028", "#8FB4D9", "#D62828"]
HAIR = ["#2A2A2A", "#5E3419", "#C99A12", "#38261A", "#9AA1A9"]


# ---------------------------------------------------------------- helpers
class Xf:
    """mb proxy: rotates about Z by ang, then offsets."""

    def __init__(self, mb, ang, off=(0, 0, 0)):
        self.mb, self.c, self.s, self.o = mb, math.cos(ang), math.sin(ang), off

    def tp(self, p):
        return (p[0] * self.c - p[1] * self.s + self.o[0], p[0] * self.s + p[1] * self.c + self.o[1], p[2] + self.o[2])

    def tv(self, v):
        return (v[0] * self.c - v[1] * self.s, v[0] * self.s + v[1] * self.c, v[2])

    def face(self, pts, color, hint=None, away=None):
        return self.mb.face([self.tp(p) for p in pts], color, hint=self.tv(hint) if hint is not None else None,
                            away=self.tp(away) if away is not None else None)


def flat(mb, pts, z, col):
    mb.face([(p[0], p[1], z) for p in pts], col, hint=(0, 0, 1))


def blob(cx, cy, r, n, j, sx=1.0, sy=1.0, rot=0.0):
    return [(cx + r * sx * (1 + j(-0.22, 0.18)) * math.cos(rot + 2 * math.pi * i / n),
             cy + r * sy * (1 + j(-0.22, 0.18)) * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]


def rect(cx, cy, w, h, a=0.0):
    c, s = math.cos(a), math.sin(a)
    return [(cx + c * u - s * v, cy + s * u + c * v) for (u, v) in ((-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2))]


def ellipse(rx, ry, n, wob=None):
    pts = []
    for i in range(n):
        a = 2 * math.pi * i / n
        k = wob(a) if wob else 1.0
        pts.append((rx * k * math.cos(a), ry * k * math.sin(a)))
    return pts


def ribbon(pts, w, closed=False):
    """Quads of a flat ribbon of width w along a polyline (mitred, shared edges), as 2D polygons."""
    n = len(pts)
    L, R = [], []
    for i in range(n):
        p = pts[i]
        a = pts[i - 1] if (i > 0 or closed) else None
        b = pts[(i + 1) % n] if (i < n - 1 or closed) else None
        tx, ty = 0.0, 0.0
        for q0, q1 in ((a, p), (p, b)):
            if q0 is None or q1 is None:
                continue
            dx, dy = q1[0] - q0[0], q1[1] - q0[1]
            l = math.hypot(dx, dy) or 1
            tx += dx / l
            ty += dy / l
        l = math.hypot(tx, ty) or 1
        nx, ny = -ty / l * w / 2, tx / l * w / 2
        L.append((p[0] + nx, p[1] + ny))
        R.append((p[0] - nx, p[1] - ny))
    return [[L[i], R[i], R[(i + 1) % n], L[(i + 1) % n]] for i in range(n if closed else n - 1)]


def _hull(pts):
    P = sorted(set((round(p[0], 6), round(p[1], 6)) for p in pts))
    if len(P) < 3:
        return P

    def cr(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo, hi = [], []
    for p in P:
        while len(lo) >= 2 and cr(lo[-2], lo[-1], p) <= 0:
            lo.pop()
        lo.append(p)
    for p in reversed(P):
        while len(hi) >= 2 and cr(hi[-2], hi[-1], p) <= 0:
            hi.pop()
        hi.append(p)
    return lo[:-1] + hi[:-1]


def _sep(A, B, eps=1e-4):
    """True when convex polygons A and B do not overlap by more than a touch (separating axis)."""
    for P in (A, B):
        n = len(P)
        for i in range(n):
            ax, ay = P[(i + 1) % n][1] - P[i][1], P[i][0] - P[(i + 1) % n][0]
            l = math.hypot(ax, ay)
            if l < 1e-12:
                continue
            ax, ay = ax / l, ay / l
            pa = [q[0] * ax + q[1] * ay for q in A]
            pb = [q[0] * ax + q[1] * ay for q in B]
            if min(pa) >= max(pb) - eps or min(pb) >= max(pa) - eps:
                return True
    return False


class Cap:
    """mb stand-in that keeps flat faces as 2D polygons (to feed helpers like F.stripes into a Deck)."""

    def __init__(self):
        self.polys, self.cols = [], []

    def face(self, pts, color, hint=None, away=None):
        self.polys.append([(p[0], p[1]) for p in pts])
        self.cols.append(color)


class Deck:
    """Flat floor decals laid in painting order. Each one is lifted at least `step` above every earlier decal
    (and the ground top `base`) it overlaps, so no two overlapping decals share a plane (no z-fighting).
    Decals keep their wanted height when nothing below is in the way. With `top`, the stack is stretched so its
    highest decal lands exactly on `top` (the part's raw height, and so its F.fit scale, stay as before)."""

    def __init__(self, base, step=0.0035, top=None, cell=4.0):
        self.base, self.step, self.top, self.cell = base, step, top, cell
        self.units = []

    def add(self, polys, cols, z=0.0, extra=None):
        """polys: 2D polygons painted as one decal at one height; cols: colour or list; extra(mb, z): side walls etc."""
        if not isinstance(cols, (list, tuple)):
            cols = [cols] * len(polys)  # None: only takes up room, extra() draws it
        self.units.append((polys, cols, z, extra))

    def cap(self, c, z):
        self.add(c.polys, c.cols, z)

    def block(self, pts, z):
        """Something already standing at height z (not drawn): decals over it go above it."""
        self.units.append(([pts], None, z, "block"))

    def flat(self, pts, z, col, extra=None):
        self.add([pts], col, z, extra)

    def band(self, pts, w, z, col, closed=False):
        self.add(ribbon(pts, w, closed), col, z)

    def flush(self, mb):
        grid = {}
        hz = []
        for ui, (polys, cols, zw, extra) in enumerate(self.units):
            hulls = [_hull(p) for p in polys]
            z = zw if extra == "block" else max(zw, self.base + self.step)
            keys = []
            for h in hulls:
                seen = set()
                xs, ys = [q[0] for q in h], [q[1] for q in h]
                bb = (min(xs), max(xs), min(ys), max(ys))
                ks = [(i, k) for i in range(int(math.floor(bb[0] / self.cell)), int(math.floor(bb[1] / self.cell)) + 1)
                      for k in range(int(math.floor(bb[2] / self.cell)), int(math.floor(bb[3] / self.cell)) + 1)]
                keys.append((ks, bb, h))
                for kk in ks:
                    for (uj, bj, hj) in grid.get(kk, ()):
                        if (uj, id(hj)) in seen or hz[uj] + self.step <= z:
                            continue
                        seen.add((uj, id(hj)))
                        if bj[0] >= bb[1] or bb[0] >= bj[1] or bj[2] >= bb[3] or bb[2] >= bj[3]:
                            continue
                        if extra != "block" and not _sep(h, hj):
                            z = max(z, hz[uj] + self.step)
                            if self.units[uj][3] == "block":
                                print("DECK lifted over a block: unit", ui, "z", round(z, 4))
            hz.append(z)
            for ks, bb, h in keys:
                for kk in ks:
                    grid.setdefault(kk, []).append((ui, bb, h))
        zmax = max([z for z, u in zip(hz, self.units) if u[3] != "block"] or [self.base])
        k = 1.0
        if self.top is not None and zmax > self.base:
            k = (self.top - self.base) / (zmax - self.base)
        self.levels = []
        for (polys, cols, zw, extra), z in zip(self.units, hz):
            z = self.base + (z - self.base) * k
            self.levels.append(z)
            if extra == "block":
                continue
            for p, c in zip(polys, cols):
                if c is not None:
                    flat(mb, p, z, c)
            if extra:
                extra(mb, z)
        if os.environ.get("DR_DECKCHK"):
            for ui, (polys, cols, zw, extra) in enumerate(self.units):
                if extra == "block":
                    continue
                hs = [_hull(p) for p in polys]
                for a in range(len(hs)):
                    for b in range(a + 2, len(hs)):
                        if not _sep(hs[a], hs[b]):
                            print("DECKSELF unit", ui, "polys", a, b, hs[a][0])
            allp = [(ui, _hull(p), self.levels[ui]) for ui, u in enumerate(self.units) for p in u[0] if u[3] != "block"]
            for a in range(len(allp)):
                for b in range(a + 1, len(allp)):
                    if allp[a][0] != allp[b][0] and abs(allp[a][2] - allp[b][2]) < 0.002 and not _sep(allp[a][1], allp[b][1]):
                        print("DECKX", allp[a][0], allp[b][0], allp[a][2], allp[a][1][0], allp[b][1][0])
        print("DECK base %.4f units %d top %.5f stretch %.3f" % (self.base, len(self.units), max(self.levels or [0]), k))


def ext_x(mb, prof, xs, colfn, cap0=None, cap1=None):
    """Extrude a (y, z) profile along X through stations xs. colfn(e, s) -> colour, edges in CCW (y, z) order."""
    prof = F.ccw(prof)
    n = len(prof)
    for s in range(len(xs) - 1):
        xa, xb = xs[s], xs[s + 1]
        for e in range(n):
            a = prof[e]
            b = prof[(e + 1) % n]
            mb.face([(xa, a[0], a[1]), (xb, a[0], a[1]), (xb, b[0], b[1]), (xa, b[0], b[1])], colfn(e, s),
                    hint=(0, b[1] - a[1], -(b[0] - a[0])))
    if cap0:
        mb.face([(xs[0], p[0], p[1]) for p in prof], cap0, hint=(-1, 0, 0))
    if cap1:
        mb.face([(xs[-1], p[0], p[1]) for p in prof], cap1, hint=(1, 0, 0))


def revolve_y(mb, prof, n, cols, cx=0.0, cz=0.0):
    """Revolve an (r, y) profile (CCW, outside on the right) about the Y axis through (cx, cz)."""
    for k in range(len(prof) - 1):
        a, b = prof[k], prof[k + 1]
        dr, dy = b[0] - a[0], b[1] - a[1]
        for i in range(n):
            t0 = 2 * math.pi * i / n
            t1 = 2 * math.pi * (i + 1) / n
            tm = (t0 + t1) / 2
            pts = [(cx + a[0] * math.cos(t0), a[1], cz + a[0] * math.sin(t0)), (cx + a[0] * math.cos(t1), a[1], cz + a[0] * math.sin(t1)),
                   (cx + b[0] * math.cos(t1), b[1], cz + b[0] * math.sin(t1)), (cx + b[0] * math.cos(t0), b[1], cz + b[0] * math.sin(t0))]
            col = cols[k](i) if callable(cols[k]) else cols[k]
            mb.face(pts, col, hint=(math.cos(tm) * dy, -dr, math.sin(tm) * dy))


def sphere(mb, cx, cy, cz, r, cols, n=8, rot=0.0):
    prof = [(0.0, cz - r), (0.71 * r, cz - 0.71 * r), (r, cz), (0.71 * r, cz + 0.71 * r), (0.0, cz + r)]
    revolve(mb, prof, n, cols, rot=rot, cx=cx, cy=cy)


def seated(mb, x, y, z, j, face=-1):
    col = CLOTH[int(j(0, len(CLOTH) - 0.01))]
    b2(mb, x - 0.21, x + 0.21, y - 0.14, y + 0.14, z, z + 0.56, col, skip=("-z",))
    skin = D["skin"] if j(0, 1) < 0.7 else D["skin2"]
    b2(mb, x - 0.12, x + 0.12, y - 0.12, y + 0.12, z + 0.58, z + 0.84, skin, top=HAIR[int(j(0, len(HAIR) - 0.01))], skip=("-z",))
    if j(0, 1) < 0.28:
        for s in (-1, 1):
            beam(mb, (x + s * 0.2, y, z + 0.48), (x + s * 0.34, y + face * 0.05, z + 1.12), 0.09, col)


def standing(mb, x, y, z, j, face=-1):
    col = CLOTH[int(j(0, len(CLOTH) - 0.01))]
    b2(mb, x - 0.18, x + 0.18, y - 0.11, y + 0.11, z, z + 0.78, D["jeans"] if j(0, 1) < 0.7 else D["hz_k"], skip=("-z",))
    b2(mb, x - 0.22, x + 0.22, y - 0.14, y + 0.14, z + 0.78, z + 1.36, col, skip=("-z",))
    skin = D["skin"] if j(0, 1) < 0.7 else D["skin2"]
    b2(mb, x - 0.12, x + 0.12, y - 0.12, y + 0.12, z + 1.38, z + 1.64, skin, top=HAIR[int(j(0, len(HAIR) - 0.01))], skip=("-z",))
    if j(0, 1) < 0.35:
        s = 1 if j(0, 1) < 0.5 else -1
        beam(mb, (x + s * 0.2, y, z + 1.25), (x + s * 0.32, y + face * 0.05, z + 1.9), 0.09, col)


# ====================================================================== DERBY: CIFTLIK CAMURU
def farm_floor(mb):
    # 130 x 98 x 1: camur cukuru; dis kenarda cimen, ortada kazilmis camur, tekerlek izleri, birikintiler, saman
    j = J(101)
    b2(mb, -65, 65, -49, 49, 0, 0.95, D["mud3"], top=D["grass"])
    dk = Deck(0.95, top=1.0 + 0.0004 * 39)  # every decal in painting order; the straw's old peak keeps the raw height
    for _ in range(46):  # grass tones outside the oval
        r = j(1.5, 4.5)
        x, y = j(-65 + r * 1.3, 65 - r * 1.3), j(-49 + r * 1.3, 49 - r * 1.3)
        if (x / 58) ** 2 + (y / 42) ** 2 < 1:
            continue
        dk.flat(blob(x, y, r, 7, j, rot=j(0, 1)), 0.951, D["grass_l"] if j(0, 1) < 0.6 else D["grass_d"])

    def wob(ph, amp):
        return lambda a: 1 + amp * math.sin(5 * a + ph) + amp * 0.7 * math.sin(9 * a + 2 * ph)
    dk.flat(ellipse(54.5, 38.5, 64, wob(1.3, 0.025)), 0.956, D["mud2"])
    for _ in range(26):  # mud chunks thrown onto the grass edge
        a = j(0, 2 * math.pi)
        k = j(1.02, 1.1)
        dk.flat(blob(54 * k * math.cos(a), 38 * k * math.sin(a), j(0.8, 2.0), 6, j, rot=j(0, 1)), 0.957, D["mud2"])
    dk.flat(ellipse(52, 36, 64, wob(0.4, 0.018)), 0.962, D["mud"])
    for _ in range(30):  # colour patches inside
        a, k = j(0, 2 * math.pi), j(0, 0.8)
        x, y = 50 * k * math.cos(a), 34 * k * math.sin(a)
        col = [D["mud2"], D["mud3"], D["mudl"], D["mud2"]][int(j(0, 3.99))]
        dk.flat(blob(x, y, j(2.5, 7), 9, j, sx=j(0.8, 1.6), rot=j(0, 3)), 0.964, col)
    # tyre ruts circling the pit (pairs of tracks, broken here and there)
    for s, ph in ((0.38, 0.0), (0.6, 0.7), (0.8, 1.9)):
        for off in (-0.85, 0.85):
            pts = []
            for i in range(73):
                a = 2 * math.pi * i / 72 + ph
                w = 1 + 0.04 * math.sin(3 * a + ph)
                pts.append(((52 * s * w + off) * math.cos(a), (36 * s * w + off) * math.sin(a)))
            run = []
            for i, p in enumerate(pts):
                gap = math.sin(i * 0.9 + ph * 3 + s * 7) > 0.72
                if gap:
                    if len(run) > 1:
                        dk.band(run, 0.42, 0.982, D["mud3"])
                    run = []
                else:
                    run.append(p)
            if len(run) > 1:
                dk.band(run, 0.42, 0.982, D["mud3"])
    for k in range(5):  # tracks crossing the pit
        a0 = j(0, math.pi)
        c, sn = math.cos(a0), math.sin(a0)
        bend = j(-8, 8)
        for off in (-0.85, 0.85):
            pts = []
            for i in range(13):
                t = -1 + 2 * i / 12
                x = c * t * 40 - sn * (bend * (1 - t * t) + off)
                y = sn * t * 26 + c * (bend * (1 - t * t) + off)
                pts.append((x, y))
            dk.band(pts, 0.38, 0.984 + 0.002 * k, D["mud3"] if k % 2 else D["mud2"])
    # puddles with darker rims
    for _ in range(11):
        a, k = j(0, 2 * math.pi), j(0.1, 0.85)
        x, y = 48 * k * math.cos(a), 32 * k * math.sin(a)
        r = j(1.6, 4.0)
        sx, rot = j(0.9, 1.8), j(0, 3)
        dk.flat(blob(x, y, r * 1.15, 9, j, sx=sx, rot=rot), 0.976, D["mud3"])
        dk.flat(blob(x, y, r, 9, j, sx=sx, rot=rot), 0.993, D["puddle"])
    # straw: clumps and loose stalks
    for _ in range(22):
        a, k = j(0, 2 * math.pi), j(0.2, 1.08)
        dk.flat(blob(52 * k * math.cos(a), 36 * k * math.sin(a), j(0.6, 1.5), 6, j, rot=j(0, 1)), 0.99,
             D["hay_d"] if j(0, 1) < 0.5 else D["hay_dd"])
    for _ in range(170):
        a, k = j(0, 2 * math.pi), j(0.1, 1.12)
        x, y = 52 * k * math.cos(a), 36 * k * math.sin(a)
        dk.flat(rect(x, y, j(0.8, 1.8), 0.14, j(0, math.pi)), 1.0, D["hay"] if j(0, 1) < 0.6 else D["hay_l"])
    dk.flush(mb)


def farm_fence(mb):
    # 1.2 x 7.5 x 2.2: kalin ahsap cit; direkler, uc kalin kusak, ic (-X) yuzune yigili saman balyalari (Y boyunca doser)
    j = J(103)
    for y in (-2.5, 0.0, 2.5):
        b2(mb, 0.17, 0.6, y - 0.19, y + 0.19, 0, 2.02, D["wood_d"], top=D["wood_l"])
        cyl(mb, 0.385, y, 2.02, 2.2, 0.3, 0.03, 4, D["wood_g"], rot=math.pi / 4)
        for z in (0.55, 1.2, 1.85):  # bolts
            b2(mb, -0.02, 0.0, y - 0.06, y + 0.06, z - 0.06, z + 0.06, D["steel_dd"], skip=("+x",))
    for i, (z0, z1) in enumerate(((0.38, 0.72), (1.03, 1.37), (1.68, 2.02))):
        for k, (y0, y1) in enumerate(((-3.75, 0.0), (0.0, 3.75))):
            col = D["wood"] if (i + k) % 2 == 0 else D["wood_g"]
            b2(mb, 0.0, 0.17, y0 + 0.01, y1 - 0.01, z0, z1, col, top=D["wood_l"])
            b2(mb, -0.004, 0.0, y0 + 0.3, y1 - 0.3, (z0 + z1) / 2 - 0.012, (z0 + z1) / 2 + 0.012, D["wood_dd"], skip=("+x",))  # grain line

    def bale(x0, x1, y0, y1, z0, z1, skip=()):
        b2(mb, x0, x1, y0, y1, z0, z1, D["hay"], top=D["hay_l"], skip=skip)
        for yb in (y0 + (y1 - y0) / 3, y0 + 2 * (y1 - y0) / 3):  # twine
            if y1 - y0 < 0.8:
                yb = (y0 + y1) / 2
            b2(mb, x0 - 0.012, x1 - 0.01, yb - 0.03, yb + 0.03, z0 + 0.002, z1 + 0.012, D["hay_k"], skip=("-z",))
            if y1 - y0 < 0.8:
                break
        prev = None
        for _ in range(2):  # stray straw on the face
            zz, yy = j(z0 + 0.1, z1 - 0.15), j(y0 + 0.1, y1 - 0.3)
            ye = yy + j(0.15, 0.3)
            if prev and prev[1] > yy and ye > prev[0] and abs(zz - prev[2]) < 0.06:
                zz = prev[2] + (0.07 if prev[2] + 0.12 < z1 else -0.07)  # crossing straws would share their faces
            b2(mb, x0 - 0.006, x0, yy, ye, zz, zz + 0.05, D["hay_d"], skip=("+x",))
            prev = (yy, ye, zz)
    for k in range(6):
        y0 = -3.75 + 1.25 * k
        bale(-0.6 + j(0, 0.04), -0.02, y0 + 0.02, y0 + 1.23, 0, 0.7 - j(0, 0.04))
    for k in range(6):
        y0 = -3.125 + 1.25 * k
        y1 = min(3.75, y0 + 1.25)
        y0 = max(-3.75, y0)
        if k == 0:
            bale(-0.52, -0.02, -3.75, -3.125 - 0.02, 0.7, 1.4, skip=("-z",))
        bale(-0.52 + j(0, 0.04), -0.02, y0 + 0.02, y1 - (0.02 if y1 < 3.75 else 0), 0.7, 1.4 - j(0, 0.05), skip=("-z",))


def farm_bale(mb):
    # 2 x 2 x 1.6: rulo saman balyasi, duz ucu ustunde; ustte sarmal halkalar, yanda ag bantlari
    j = J(105)
    revolve(mb, [(0, 0), (0.96, 0), (1.0, 0.06), (1.0, 1.52), (0.95, 1.6), (0, 1.6)], 14,
            [D["hay_d"], D["hay_d"], "#B8A56A", D["hay_d"], D["hay"]])
    for r0, r1, col in ((0.86, 0.78, D["hay_d"]), (0.6, 0.53, D["hay_d"]), (0.35, 0.29, D["hay_dd"]), (0.14, 0.0, D["hay_d"])):
        revolve(mb, [(r0, 1.603), (r1, 1.603)], 14, [col])
    for z in (0.3, 0.68, 1.06, 1.4):
        revolve(mb, [(1.0, z), (1.012, z), (1.012, z + 0.045), (1.0, z + 0.045)], 14, [D["hay_dd"]] * 3)
    for _ in range(10):  # streaks of straw along the side
        a = j(0, 2 * math.pi)
        z0 = j(0.1, 0.9)
        h = j(0.3, 0.6)
        c, s = math.cos(a), math.sin(a)
        r = 1.006 * math.cos(math.pi / 14)
        w = 0.08
        mb.face([(r * c - s * w, r * s + c * w, z0), (r * c + s * w, r * s - c * w, z0), (r * c + s * w, r * s - c * w, z0 + h),
                 (r * c - s * w, r * s + c * w, z0 + h)], D["hay_l"], hint=(c, s, 0))


def farm_stand(mb):
    # 28 x 10 x 8: ahsap tribun (+Y'ye yukselir, on yuz -Y arenaya bakar), oturan seyirciler, direkler ustunde teneke cati
    j = J(107)
    for k in range(6):
        y0 = -4.6 + 1.4 * k
        y1 = y0 + 1.4
        top = 0.7 + 0.55 * k
        b2(mb, -13.6, 13.6, y0, y1, 0, top, D["wood_d"], top=D["wood_l"], skip=("-z",) if k == 5 else ("-z", "+y"))
        b2(mb, -13.6, 13.6, y0 - 0.006, y0, top * 0.45, top * 0.45 + 0.06, D["wood_dd"], skip=("+x", "-x") if k else ())  # riser seam
        b2(mb, -13.62, 13.62, y0 + 0.02, y0 + 0.42, top, top + 0.08, D["wood"], top=D["wood_l"], skip=("-z",))  # bench plank
        for x in (-13.62, 13.6):  # end boards
            b2(mb, x, x + 0.02, y0 + 0.1, y1 - 0.1, 0.1, top - 0.1, D["wood_g"])
        for i in range(27):
            x = -13.0 + i + j(-0.12, 0.12)
            if j(0, 1) < 0.3:
                continue
            seated(mb, x, y0 + 0.62, top + 0.08, j)
    b2(mb, -13.8, 13.8, 3.8, 4.4, 0, 4.6, D["wood_d"], top=D["wood_l"], skip=("-z",))  # back wall
    for i in range(6):  # front hoardings, red and white
        x0 = -14 + i * 28 / 6
        b2(mb, x0 + 0.03, x0 + 28 / 6 - 0.03, -5.0, -4.75, 0, 1.1, D["barn"] if i % 2 == 0 else D["trim"], top=D["wood_l"], skip=("-z",))
        b2(mb, x0 + 0.6, x0 + 28 / 6 - 0.6, -5.006, -5.0, 0.35, 0.75, D["trim"] if i % 2 == 0 else D["barn"])
    for x in (-13.7, -4.6, 4.6, 13.7):
        b2(mb, x - 0.13, x + 0.13, -4.93, -4.67, 0, 6.85, D["wood_dd"], skip=("-z",))
        b2(mb, x - 0.13, x + 0.13, 4.45, 4.71, 0, 7.82, D["wood_dd"], skip=("-z",))
        beam(mb, (x, -4.8, 6.82), (x, 4.6, 7.75), 0.2, D["wood_g"])
    roof = [(-5.0, 6.92), (5.0, 7.86), (5.0, 7.96), (-5.0, 7.02)]
    ext_x(mb, roof, [-14.0, 14.0], lambda e, s: D["tin_d"] if e != 2 else D["tin"], cap0=D["tin_d"], cap1=D["tin_d"])
    for i in range(28):
        x = -13.75 + i * 27.5 / 27
        rib = [(-5.0, 7.02), (5.0, 7.96), (5.0, 8.0), (-5.0, 7.06)]
        ext_x(mb, rib, [x - 0.12, x + 0.12], lambda e, s: D["tin"], cap0=D["tin"], cap1=D["tin"])


def farm_light(mb):
    # 3 x 3 x 18: uzun ahsap direk, capraz kol ve iki projektor; tabanda dort payanda
    b2(mb, -0.6, 0.6, -0.6, 0.6, 0, 0.35, D["stone_d"], top=D["stone"])
    cyl(mb, 0, 0, 0.35, 17.6, 0.24, 0.17, 8, D["wood_g"], top=D["wood_l"])
    cyl(mb, 0, 0, 17.6, 17.75, 0.2, 0.2, 8, D["steel_dd"])
    cyl(mb, 0, 0, 17.75, 18.0, 0.04, 0.0, 4, D["steel_dd"])
    for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        beam(mb, (dx * 1.32, dy * 1.32, 0.12), (dx * 0.2, dy * 0.2, 3.3), 0.17, D["wood_d"])
        b2(mb, dx * 1.32 - 0.18, dx * 1.32 + 0.18, dy * 1.32 - 0.18, dy * 1.32 + 0.18, 0, 0.18, D["stone_d"], top=D["stone"])
    b2(mb, -1.5, 1.5, -0.11, 0.11, 16.4, 16.66, D["wood_d"], top=D["wood_l"])
    for s in (-1, 1):
        beam(mb, (s * 0.12, 0, 15.608), (s * 1.0, 0, 16.4), 0.12, D["wood_d"])  # starts inside the pole, apart from its twin
        x = s * 1.1
        b2(mb, x - 0.05, x + 0.05, -0.08, 0.08, 16.25, 16.4, D["steel_dd"])
        b2(mb, x - 0.38, x + 0.38, -0.5, 0.15, 15.65, 16.25, D["steel_dd"], top=D["steel_d"])
        b2(mb, x - 0.31, x + 0.31, -0.52, -0.5, 15.72, 16.18, D["lamp"])
        b2(mb, x - 0.4, x + 0.4, -0.75, -0.5, 16.22, 16.27, D["steel_dd"])  # visor
    b2(mb, 0.15, 0.4, -0.15, 0.15, 1.3, 1.9, D["steel_d"], top=D["steel_l"])  # junction box
    b2(mb, 0.16, 0.22, -0.03, 0.03, 1.9, 16.4, D["seat"])  # conduit
    z = 3.6
    k = 0
    while z < 15.4:  # climbing pegs
        a = 0.6 if k % 2 == 0 else -0.6
        beam(mb, (0.15 * math.cos(a + math.pi / 2), 0.15 * math.sin(a + math.pi / 2), z),
             (0.42 * math.cos(a + math.pi / 2), 0.42 * math.sin(a + math.pi / 2), z), 0.05, D["steel_d"])
        z += 0.5
        k += 1


def farm_flag(mb):
    # 0.8 x 0.2 x 5: ince direk ve tepeye yakin kirmizi ucgen flama
    cyl(mb, -0.3, 0, 0, 4.86, 0.1, 0.065, 8, D["wood_l"], top=D["wood_l"])
    cyl(mb, -0.3, 0, 0, 0.35, 0.1, 0.1, 8, D["wood_dd"], bottom=False)
    cyl(mb, -0.3, 0, 4.86, 5.0, 0.075, 0.0, 6, D["hub"])
    tri = [(-0.24, 4.7), (0.4, 4.18), (-0.24, 3.66)]
    for y, h in ((0.012, 1), (-0.012, -1)):
        mb.face([(p[0], y, p[1]) for p in tri], D["flag"], hint=(0, h, 0))
    for k in range(3):
        a, b = tri[k], tri[(k + 1) % 3]
        mb.face([(a[0], -0.012, a[1]), (b[0], -0.012, b[1]), (b[0], 0.012, b[1]), (a[0], 0.012, a[1])], D["flag"],
                away=(0.0, 0, 4.18))
    st = [(-0.22, 4.3), (0.1, 4.18), (-0.22, 4.06)]
    for y, h in ((0.016, 1), (-0.016, -1)):
        mb.face([(p[0], y, p[1]) for p in st], D["trim"], hint=(0, h, 0))
    for z in (4.68, 3.68):  # ties
        b2(mb, -0.33, -0.2, -0.03, 0.03, z - 0.03, z + 0.03, D["hay_k"])


def farm_barn(mb):
    # 20 x 14 x 12: kirmizi ambar; beyaz kenar citalari, kirma (gambrel) cati, X destekli buyuk kapilar, samanlik kapisi, kubbe
    W, H = 9.4, 6.6
    b2(mb, -W - 0.15, W + 0.15, -H - 0.15, H + 0.15, 0, 0.5, D["stone_d"], top=D["stone"], skip=("-z",))
    b2(mb, -W, W, -H, H, 0.5, 5.1, D["barn"], skip=("+z", "-z", "+x", "-x"))
    gable = [(-H, 0.5), (H, 0.5), (H, 5.1), (4.6, 8.1), (0, 10.1), (-4.6, 8.1), (-H, 5.1)]
    for sx in (-1, 1):
        mb.face([(sx * W, y, z) for y, z in gable], D["barn"], hint=(sx, 0, 0))
    # roof: four slabs, standing seams, ridge cap
    O = [(-7.0, 4.85), (-4.6, 8.45), (0.0, 10.45), (4.6, 8.45), (7.0, 4.85)]
    for i in range(4):
        a, b = O[i], O[i + 1]
        ext_x(mb, [(a[0], a[1] - 0.3), (b[0], b[1] - 0.3), (b[0], b[1]), (a[0], a[1])], [-10, 10],
              lambda e, s: D["roof"], cap0=D["trim"], cap1=D["trim"])
        dy, dz = b[0] - a[0], b[1] - a[1]
        L = math.hypot(dy, dz)
        ny, nz = -dz / L, dy / L
        if nz < 0:
            ny, nz = -ny, -nz
        for k in range(11):
            x = -9.5 + k * 1.9
            prof = [(a[0], a[1]), (b[0], b[1]), (b[0] + ny * 0.05, b[1] + nz * 0.05), (a[0] + ny * 0.05, a[1] + nz * 0.05)]
            ext_x(mb, prof, [x - 0.05, x + 0.05], lambda e, s: D["roof_d"], cap0=D["roof_d"], cap1=D["roof_d"])
    ext_x(mb, [(-0.35, 10.2), (0.35, 10.2), (0.35, 10.5), (-0.35, 10.5)], [-9.97, 9.97], lambda e, s: D["roof_d"],
          cap0=D["roof_d"], cap1=D["roof_d"])
    # white trim under the roof edges on the gables, corner boards, eave boards
    I = [(y, z - 0.3) for y, z in O]
    for sx in (-1, 1):
        x = sx * (W + 0.04)
        for i in range(4):
            a, b = I[i], I[i + 1]
            ya, yb = max(-H, min(H, a[0])), max(-H, min(H, b[0]))
            za = a[1] + (b[1] - a[1]) * (ya - a[0]) / (b[0] - a[0])
            zb = a[1] + (b[1] - a[1]) * (yb - a[0]) / (b[0] - a[0])
            mb.face([(x, ya, za), (x, yb, zb), (x, yb, zb - 0.4), (x, ya, za - 0.4)], D["trim"], hint=(sx, 0, 0))
    for sx in (-1, 1):
        for sy in (-1, 1):
            b2(mb, sx * W - 0.18, sx * W + 0.18, sy * H - 0.18, sy * H + 0.18, 0.5, 5.15, D["trim"])
    for sy in (-1, 1):
        b2(mb, -W, W, sy * H - 0.04 if sy > 0 else -H - 0.04, sy * H + 0.04 if sy > 0 else -H + 0.04, 4.75, 5.05, D["trim"],
           skip=("+x", "-x"))  # ends lie on the gables, inside the corner boards
        x = -W + 0.5
        while x < W - 0.4:  # battens
            b2(mb, x - 0.05, x + 0.05, sy * H - 0.03 if sy > 0 else -H - 0.03, sy * H + 0.03 if sy > 0 else -H + 0.03,
               0.5, 4.75, D["barn_d"], skip=("+z", "-z"))
            x += 1.0
        for xc in (-6.5, -2.2, 2.2, 6.5):  # windows with white frames and cross
            d = 0.06 * sy
            yw = sy * H
            mb.face([(xc - 0.6, yw + sy * 0.035, 2.0), (xc + 0.6, yw + sy * 0.035, 2.0), (xc + 0.6, yw + sy * 0.035, 3.3),
                     (xc - 0.6, yw + sy * 0.035, 3.3)], D["glass"], hint=(0, sy, 0))
            for (x0, x1, z0, z1) in ((xc - 0.72, xc + 0.72, 1.86, 2.0), (xc - 0.72, xc + 0.72, 3.3, 3.44), (xc - 0.72, xc - 0.6, 2.0, 3.3),
                                     (xc + 0.6, xc + 0.72, 2.0, 3.3), (xc - 0.04, xc + 0.04, 2.0, 3.3),
                                     (xc - 0.6, xc - 0.04, 2.61, 2.69), (xc + 0.04, xc + 0.6, 2.61, 2.69)):  # cross bar split at the mullion
                b2(mb, x0, x1, min(yw, yw + d * 1.2), max(yw, yw + d * 1.2), z0, z1, D["trim"])
    def brace(x0, sx, bi):
        """X-brace boards: one lapped over the other, both off the frame's planes (frame is 0.08..0.12 off the wall)."""
        d0, d1 = ((0.084, 0.124), (0.09, 0.132))[bi % 2]
        return x0 + sx * (d0 + d1) / 2, d1 - d0
    # big doors on both gables with X braces, track and hayloft door
    for sx in (-1, 1):
        x0 = sx * W
        xo = x0 + sx * 0.08
        for (ya, yb) in ((-2.6, 0.0), (0.0, 2.6)):
            b2(mb, min(x0, xo), max(x0, xo), ya + 0.02, yb - 0.02, 0.5, 4.5, D["barn"])
            xf = xo + sx * 0.04
            xa, xb = min(xo, xf), max(xo, xf)
            for (y0, y1, z0, z1) in ((ya, yb, 0.5, 0.72), (ya, yb, 4.28, 4.5), (ya, ya + 0.22, 0.72, 4.28), (yb - 0.22, yb, 0.72, 4.28),
                                     (ya + 0.22, yb - 0.22, 2.4, 2.6)):  # rails, stiles between them, mid rail between stiles
                b2(mb, xa, xb, y0, y1, z0, z1, D["trim"])
            for bi, (p, q) in enumerate((((ya + 0.2, 0.7), (yb - 0.2, 2.42)), ((yb - 0.2, 0.7), (ya + 0.2, 2.42)),
                                         ((ya + 0.2, 2.58), (yb - 0.2, 4.3)), ((yb - 0.2, 2.58), (ya + 0.2, 4.3)))):
                xc_, h_ = brace(x0, sx, bi)
                beam(mb, (xc_, p[0], p[1]), (xc_, q[0], q[1]), 0.16, D["trim"], h=h_)
        b2(mb, min(x0, x0 + sx * 0.2), max(x0, x0 + sx * 0.2), -5.4, 5.4, 4.6, 4.75, D["steel_dd"])
        # hayloft
        if sx > 0:
            b2(mb, min(x0, xo), max(x0, xo), -1.1, 1.1, 5.9, 7.8, D["barn"])
            xf = xo + sx * 0.04
            xa, xb = min(xo, xf), max(xo, xf)
            for (y0, y1, z0, z1) in ((-1.1, 1.1, 5.9, 6.05), (-1.1, 1.1, 7.65, 7.8), (-1.1, -0.95, 6.05, 7.65), (0.95, 1.1, 6.05, 7.65)):
                b2(mb, xa, xb, y0, y1, z0, z1, D["trim"])
            for bi, (ya_, yb_) in enumerate(((-0.95, 0.95), (0.95, -0.95))):
                xc_, h_ = brace(x0, sx, bi)
                beam(mb, (xc_, ya_, 6.05), (xc_, yb_, 7.65), 0.14, D["trim"], h=h_)
        else:
            mb.face([(x0 - 0.01, -1.1, 5.9), (x0 - 0.01, 1.1, 5.9), (x0 - 0.01, 1.1, 7.8), (x0 - 0.01, -1.1, 7.8)], D["seat"], hint=(-1, 0, 0))
            b2(mb, x0 - 0.2, x0 - 0.01, -0.9, 0.9, 5.9, 6.6, D["hay"], top=D["hay_l"])
            for (y0, y1, z0, z1) in ((-1.25, 1.25, 5.75, 5.9), (-1.25, 1.25, 7.8, 7.95), (-1.25, -1.1, 5.9, 7.8), (1.1, 1.25, 5.9, 7.8)):
                b2(mb, x0 - 0.06, x0, y0, y1, z0, z1, D["trim"])
        b2(mb, min(x0, x0 + sx * 0.6), max(x0, x0 + sx * 0.6), -0.15, 0.15, 8.9, 9.2, D["wood_d"])  # hoist beam
    # cupola and weather vane
    b2(mb, -0.8, 0.8, -0.8, 0.8, 9.9, 11.0, D["trim"])
    for (ax, ay) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        for z in (10.2, 10.45, 10.7):
            if ax:
                b2(mb, min(ax * 0.8, ax * 0.81), max(ax * 0.8, ax * 0.81), -0.55, 0.55, z, z + 0.12, D["roof_d"],
                   skip=("-z",) if z < 10.3 else ())  # the lowest slat's underside lies on the ridge cap's
            else:
                b2(mb, -0.55, 0.55, min(ay * 0.8, ay * 0.81), max(ay * 0.8, ay * 0.81), z, z + 0.12, D["roof_d"])
    cyl(mb, 0, 0, 11.0, 11.72, 1.4, 0.0, 4, D["roof"], rot=math.pi / 4)
    cyl(mb, 0, 0, 11.6, 12.0, 0.03, 0.03, 4, D["steel_dd"])
    b2(mb, -0.45, 0.35, -0.02, 0.02, 11.88, 11.94, D["steel_dd"])
    pprism(mb, [(0.35, -0.02), (0.5, 0.0), (0.35, 0.02)], 11.84, 11.98, D["steel_dd"])


def farm_silo(mb):
    # 6 x 6 x 16: oluklu metal tahil silosu; beton taban, kubbe kapak, havalandirma, kafesli merdiven
    n = 16
    cyl(mb, 0, 0, 0, 0.6, 3.0, 3.0, n, D["jc"], top=D["jc_l"], rot=math.pi / n)
    R = 2.72
    zs = [0.6 + 1.25 * k for k in range(11)]
    for k in range(10):
        z0, z1 = zs[k], zs[k + 1]
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            col = D["silo"] if i % 2 else D["silo_l"]
            mb.face([(R * math.cos(a0), R * math.sin(a0), z0), (R * math.cos(a1), R * math.sin(a1), z0),
                     (R * math.cos(a1), R * math.sin(a1), z1), (R * math.cos(a0), R * math.sin(a0), z1)], col, away=(0, 0, (z0 + z1) / 2))
        if k > 0:
            revolve(mb, [(R, z0 - 0.05), (R + 0.06, z0 - 0.05), (R + 0.06, z0 + 0.05), (R, z0 + 0.05)], n, [D["silo_d"]] * 3)
    revolve(mb, [(R, 13.0), (2.88, 13.0), (2.88, 13.15), (2.78, 13.15)], n, [D["silo_d"]] * 3)
    revolve(mb, [(2.78, 13.15), (2.5, 14.0), (1.75, 14.85), (0.62, 15.4), (0.0, 15.42)], n,
            [D["silo_l"], D["silo"], D["silo_l"], D["silo"]])
    cyl(mb, 0, 0, 15.38, 15.72, 0.55, 0.5, 8, D["silo_d"])
    cyl(mb, 0, 0, 15.72, 16.0, 0.75, 0.0, 8, D["silo"])
    # ladder with cage on +X
    for y in (-0.25, 0.25):
        b2(mb, 2.72, 2.78, y - 0.03, y + 0.03, 0.6, 14.4, D["steel_dd"])
    bands = [zs[k] + d for k in range(1, 10) for d in (-0.05, 0.05)]
    z = 0.9
    while z < 14.2:  # rungs between the rails; nudged off the hoop bands' faces
        zr = z + 0.01 if any(abs(z - b) < 0.004 or abs(z + 0.04 - b) < 0.004 for b in bands) else z
        b2(mb, 2.725, 2.765, -0.22, 0.22, zr, zr + 0.04, D["steel_d"])
        z += 0.35
    z = 3.0
    while z < 14.0:  # cage hoops: two sides and a back, butted
        b2(mb, 2.78, 2.94, -0.37, -0.33, z, z + 0.05, D["steel_dd"])
        b2(mb, 2.78, 2.94, 0.33, 0.37, z, z + 0.05, D["steel_dd"])
        b2(mb, 2.94, 2.98, -0.37, 0.37, z, z + 0.05, D["steel_dd"])
        z += 1.4
    for y in (-0.35, 0.0, 0.35):  # cage bars, a little inside the hoops
        b2(mb, 2.945 if y == 0 else 2.79, 2.975 if y == 0 else 2.97, y - 0.015, y + 0.015, 3.02, 14.05, D["steel_dd"])
    # hatch at the bottom and a feed spout
    c, s = math.cos(math.pi), math.sin(math.pi)
    mb.face([(-R * 0.985, -0.55, 0.8), (-R * 0.985, 0.55, 0.8), (-R * 0.985, 0.55, 1.9), (-R * 0.985, -0.55, 1.9)], D["seat"], hint=(-1, 0, 0))
    b2(mb, -2.8, -2.68, -0.65, 0.65, 0.7, 2.0, D["silo_d"], skip=("+x",))
    b2(mb, -2.5, 2.5, -0.7, 0.7, 0.6, 0.61, D["silo_d"]) if False else None


def farm_tractor(mb):
    # 3 x 5 x 3: eski traktor (+Y ileri); yesil govde, buyuk arka ve kucuk on tekerlekler, egzoz bacasi
    def wheel(x0, x1, cy, cz, r, n):
        F.loftX(mb, [(x0, r * 0.9), (x0 + 0.04, r), (x1 - 0.04, r), (x1, r * 0.9)], cy, cz, n,
                lambda i, k: D["tyre"] if (i + k) % 2 == 0 or k != 1 else D["tyre2"], cap0=D["tyre2"], cap1=D["tyre2"])
        for xs in (x0 - 0.02, x1 + 0.02):  # hub discs: no cap against the tyre wall
            xa, xb = sorted((xs, x0 if xs < x0 else x1))
            F.loftX(mb, [(xa, r * 0.55), (xb, r * 0.55)], cy, cz, n, lambda i, k: D["hub"],
                    cap0=D["hub"] if xs < x0 else None, cap1=D["hub"] if xs > x1 else None)
        xm = x1 + 0.04 if x0 > 0 else x0 - 0.04
        xa, xb = sorted((xm, x1 if x0 > 0 else x0))
        F.loftX(mb, [(xa, r * 0.18), (xb, r * 0.18)], cy, cz, 6, lambda i, k: D["steel_dd"],
                cap0=D["steel_dd"] if x0 < 0 else None, cap1=D["steel_dd"] if x0 > 0 else None)
    for s in (-1, 1):
        x0, x1 = sorted((s * 0.98, s * 1.44))
        wheel(x0, x1, -1.2, 0.85, 0.85, 14)
        x0, x1 = sorted((s * 0.7, s * 0.98))
        wheel(x0, x1, 1.6, 0.48, 0.48, 12)
        # rear fenders (arc over the wheel)
        xa, xb = sorted((s * 0.93, s * 1.5))
        for k in range(7):
            t0 = math.pi * k / 7
            t1 = math.pi * (k + 1) / 7
            r0, r1 = 0.95, 1.02
            prof = [(-1.2 + r0 * math.cos(t0), 0.85 + r0 * math.sin(t0)), (-1.2 + r1 * math.cos(t0), 0.85 + r1 * math.sin(t0)),
                    (-1.2 + r1 * math.cos(t1), 0.85 + r1 * math.sin(t1)), (-1.2 + r0 * math.cos(t1), 0.85 + r0 * math.sin(t1))]
            ext_x(mb, prof, [xa, xb], lambda e, s_: D["tgreen"], cap0=D["tgreen"], cap1=D["tgreen"])
    b2(mb, -0.4, 0.4, -1.3, 2.25, 0.45, 0.92, D["engine"], top=D["engine"], skip=("+z",))  # top hidden under platform and hood
    b2(mb, -0.48, 0.48, 0.0, 2.3, 0.92, 1.6, D["tgreen"], top=D["tgreen"])
    for s in (-1, 1):  # side vents and a yellow stripe
        x = s * 0.48
        for z in (1.1, 1.22, 1.34):
            b2(mb, min(x, x + s * 0.01), max(x, x + s * 0.01), 1.4, 2.1, z, z + 0.06, D["seat"])
        b2(mb, min(x, x + s * 0.01), max(x, x + s * 0.01), 0.0, 2.3, 1.48, 1.54, D["hub"])
    b2(mb, -0.42, 0.42, 2.3, 2.34, 0.95, 1.56, D["steel_dd"], skip=("-y",))
    for x in (-0.3, -0.15, 0.0, 0.15, 0.3):
        b2(mb, x - 0.03, x + 0.03, 2.34, 2.37, 1.0, 1.48, D["steel_d"], skip=("-y",))
    for s in (-1, 1):
        b2(mb, s * 0.32 - 0.08, s * 0.32 + 0.08, 2.3, 2.38, 1.38, 1.5, D["lamp"], skip=("-y",))
    b2(mb, -0.5, 0.5, 2.34, 2.5, 0.42, 0.88, D["steel_d"], top=D["steel_l"])
    b2(mb, -0.75, 0.75, 1.5, 1.7, 0.38, 0.58, D["steel_dd"])
    b2(mb, -1.0, 1.0, -1.45, 0.0, 0.92, 1.08, D["tgreen"], top=D["steel_dd"])  # platform
    b2(mb, -0.6, 0.6, -1.5, -1.1, 0.3, 0.92, D["engine"], skip=("+z",))  # differential housing (top under the platform)
    b2(mb, -0.99, 0.99, -1.32, -1.08, 0.72, 0.98, D["steel_dd"])  # rear axle, ends buried in the wheels
    b2(mb, -0.3, 0.3, -1.2, -0.7, 1.08, 1.24, D["seat"])
    b2(mb, -0.3, 0.3, -1.28, -1.16, 1.24, 1.75, D["seat"])
    b2(mb, -0.06, 0.06, -1.5, -1.2, 1.0, 1.5, D["steel_dd"])
    beam(mb, (0, 0.05, 1.5), (0, -0.45, 1.88), 0.06, D["steel_dd"])
    cyl(mb, 0, -0.48, 1.86, 1.92, 0.23, 0.23, 8, D["seat"])
    cyl(mb, 0.3, 1.65, 1.6, 2.94, 0.07, 0.07, 8, D["steel_dd"])
    cyl(mb, 0.3, 1.65, 2.94, 3.0, 0.1, 0.1, 8, D["seat"])
    cyl(mb, -0.28, 1.35, 1.6, 2.0, 0.05, 0.05, 6, D["steel_d"])
    cyl(mb, -0.28, 1.35, 2.0, 2.25, 0.13, 0.11, 8, D["steel_l"])
    b2(mb, -0.2, 0.2, -2.5, -1.45, 0.45, 0.6, D["steel_dd"])
    b2(mb, -0.08, 0.08, -2.5, -2.36, 0.6, 0.75, D["steel_dd"])


# ====================================================================== DERBY: LIMAN RIHTIMI
def dock_floor(mb):
    # 130 x 98 x 1: islak koyu asfalt/beton; yer yer serit ve tarama boyalari, birikintiler, oval disinda demiryolu
    j = J(201)
    b2(mb, -65, 65, -49, 49, 0, 0.95, D["asph3"], top=D["asph"])
    dk = Deck(0.95)  # every decal in painting order, each just above what it covers
    dk.block([(-65, 39.5), (65, 39.5), (65, 46.5), (-65, 46.5)], 0.966)  # the rail ballast
    for _ in range(30):  # asphalt repair patches
        x, y = j(-60, 60), j(-44, 44)
        pr = rect(x, y, j(3, 12), j(2, 8), j(-0.1, 0.1))
        parts = [A.clip_poly(pr, 1, 39.5, False), A.clip_poly(pr, 1, 46.5, True)]  # the ballast hides the middle
        dk.add([q for q in parts if len(q) >= 3], D["asph2"] if j(0, 1) < 0.7 else D["asph3"], 0.951)
    # concrete quay slabs along the -Y edge and at the ends
    x = -65
    while x < 65:
        for (y0, y1) in ((-49, -43), (-43, -37.5)):
            xe = min(65.0, x + 6.0)
            dk.flat([(x + 0.08, y0 + 0.08), (xe - 0.08, y0 + 0.08), (xe - 0.08, y1 - 0.08), (x + 0.08, y1 - 0.08)], 0.958,
                 D["conc"] if int((x + 65) / 6 + y0) % 3 else D["conc2"])
        x += 6
    for sx in (-1, 1):
        for y in range(-36, 36, 6):
            for (x0, x1) in ((60, 65),):
                xa, xb = sorted((sx * x0, sx * x1))
                dk.flat([(xa + 0.08, y + 0.08), (xb - 0.08, y + 0.08), (xb - 0.08, y + 5.92), (xa + 0.08, y + 5.92)], 0.958,
                     D["conc"] if (y // 6) % 2 else D["conc2"])
    # rail track along +Y, outside the oval
    b2(mb, -65, 65, 39.5, 46.5, 0.95, 0.966, D["ballast"], skip=("-z",))
    x = -64.6
    while x < 65:
        b2(mb, x - 0.14, x + 0.14, 40.9, 45.1, 0.966, 0.984, D["sleeper"], skip=("-z",))
        x += 1.0
    for y in (42.25, 43.75):
        b2(mb, -65, 65, y - 0.05, y + 0.05, 0.966, 1.0, D["rail"], top=D["steel_l"], skip=("-z",))
    # painted lines: a yellow safety line by the track, white dashes on the quay, hatched zones at the corners
    dk.flat([(-65, 37.9), (65, 37.9), (65, 38.15), (-65, 38.15)], 0.96, D["ly"])
    x = -63
    while x < 63:
        dk.flat([(x, -40.6), (x + 3, -40.6), (x + 3, -40.4), (x, -40.4)], 0.962, D["lw"])
        x += 5
    for (cx, cy) in ((-50, 31), (50, 31), (-50, -31), (50, -31)):
        x0, x1, y0, y1 = cx - 7, cx + 7, cy - 4, cy + 4
        hatch = Cap()
        F.stripes(hatch, (0, y0, 0.963), (1, 0, 0), (0, 1, 0), x0, x1, 0.0, y1 - y0, 0.9, (D["ly"], D["asph3"]), (0, 0, 1))
        dk.cap(hatch, 0.963)
        for (a, b, c, d) in ((x0, x1, y0 - 0.25, y0), (x0, x1, y1, y1 + 0.25), (x0 - 0.25, x0, y0 - 0.25, y1 + 0.25), (x1, x1 + 0.25, y0 - 0.25, y1 + 0.25)):
            dk.flat([(a, c), (b, c), (b, d), (a, d)], 0.965, D["ly"])
    for k in range(9):  # old parking bay ticks inside the oval, half worn
        x = -20 + k * 5
        dk.flat([(x, -26), (x + 0.2, -26), (x + 0.2, -20 + j(-2, 0)), (x, -20 + j(-2, 0))], 0.962, D["lw"])
        dk.flat([(x, 20 - j(-2, 0)), (x + 0.2, 20 - j(-2, 0)), (x + 0.2, 26), (x, 26)], 0.962, D["lw"])
    dk.flat([(-22, -26.2), (24, -26.2), (24, -26.0), (-22, -26.0)], 0.962, D["lw"])
    dk.flat([(-22, 26.0), (24, 26.0), (24, 26.2), (-22, 26.2)], 0.962, D["lw"])
    # skid-mark donuts and long black tyre marks
    for _ in range(7):
        cx, cy, r = j(-35, 35), j(-20, 20), j(3, 7)
        for off in (-0.8, 0.8):
            pts = [(cx + (r + off) * math.cos(a), cy + (r + off) * 0.8 * math.sin(a)) for a in [2 * math.pi * i / 24 for i in range(24)]]
            dk.band(pts, 0.3, 0.966, D["oil"], closed=True)
    for _ in range(14):  # oil stains
        dk.flat(blob(j(-50, 50), j(-34, 34), j(0.6, 1.8), 7, j, rot=j(0, 2)), 0.968, D["oil"])
    for (x, y) in ((-40, 0), (40, 0), (0, -32), (0, 32), (-28, -18), (28, 18)):  # drain grates
        dk.flat(rect(x, y, 1.2, 0.8), 0.97, D["steel_d"])
        dk.add([rect(x - 0.4 + k * 0.2, y, 0.1, 0.6) for k in range(5)], D["grate"], 0.972)
    for (x, y) in ((-55, -10), (55, 12), (-10, 40.5 - 6), (30, -45), (-30, 36)):
        dk.flat(octagon(x, y, 0.5, 10), 0.97, D["mh"])
        dk.flat(octagon(x, y, 0.38, 10), 0.972, D["steel_d"])
    for _ in range(16):  # puddles (wet concrete), on top of everything
        r, sx = j(1.2, 3.8), j(0.9, 1.8)
        x, y = j(-62 + r * sx * 1.3, 62 - r * sx * 1.3), j(-36, 36)
        dk.flat(blob(x, y, r, 9, j, sx=sx, rot=j(0, 3)), 0.98, D["wet"])
    dk.flush(mb)


def dock_wall(mb):
    # 1.2 x 7.5 x 2.2: yuksek beton jersey bariyer; ic (-X) yuzunde sari-siyah ikaz seritleri (Y boyunca doser)
    P = [(-0.6, 0), (0.6, 0), (0.6, 0.18), (0.42, 0.45), (0.25, 0.95), (0.2, 2.2), (-0.2, 2.2), (-0.25, 0.95), (-0.42, 0.45), (-0.6, 0.18)]
    ys = [-3.75, -3.68, 3.68, 3.75]

    def cf(e, s):
        if s != 1:
            return D["jc_d"]
        if e == 5:
            return D["jc_l"]
        return D["jc"]
    F.ext_y(mb, P, ys, cf, cap0=D["jc_d"], cap1=D["jc_d"])
    k = 0.05 / 1.25  # slope of the upper -X face (dx per dz)
    ox = -0.25 - 0.95 * k * -1  # x at z=0 of the plane through (-0.25, 0.95) and (-0.2, 2.2)
    ox = -0.25 - 0.95 * k
    F.stripes(mb, (ox - 0.012, 0, 0), (0, 1, 0), (k, 0, 1), -3.68, 3.68, 1.12, 2.05, 0.375, (D["ly"], D["hz_k"]), (-1, 0, 0))
    k2 = 0.17 / 0.5  # lower face from (-0.42,0.45) to (-0.25,0.95)
    ox2 = -0.42 - 0.45 * k2
    for (y0, y1) in ((-3.3, -2.3), (2.3, 3.3)):  # reflectors on the inner foot
        F.quad_uv(mb, (ox2 - 0.01, 0, 0), (0, 1, 0), (k2, 0, 1), y0, y1, 0.6, 0.78, D["lw"], (-1, 0, 0))
    for s in (-1, 1):  # forklift slots
        for (y0, y1) in ((-2.6, -1.8), (1.8, 2.6)):
            b2(mb, s * 0.6 - 0.006 if s > 0 else -0.606, s * 0.6 + 0.006 if s > 0 else -0.594, y0, y1, 0.03, 0.15, D["hz_k"])
    for y in (-2.4, 2.4):  # lifting pockets on top: a dark plate around the bar, flush with the bar's top
        for (x0, x1, y0, y1) in ((-0.11, -0.025, y - 0.2, y + 0.2), (0.025, 0.11, y - 0.2, y + 0.2),
                                 (-0.025, 0.025, y - 0.2, y - 0.12), (-0.025, 0.025, y + 0.12, y + 0.2)):
            flat(mb, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], 2.203, D["hz_k"])
        b2(mb, -0.025, 0.025, y - 0.12, y + 0.12, 2.19, 2.203, D["steel_d"])
    j = J(203)
    for _ in range(5):  # grime streaks on the outer face
        y = j(-3.2, 3.2)
        F.quad_uv(mb, (0.25 + 0.95 * k + 0.008, 0, 0), (0, 1, 0), (-k, 0, 1), y, y + j(0.2, 0.5), j(1.3, 1.6), 2.15, D["jc_d"], (1, 0, 0))


def container(mb, x0, x1, y0, y1, z0, col, ribs=(), doors=(), H=2.9):
    cd = shade(col, 0.8)
    dk = D["steel_dd"]
    b2(mb, x0, x1, y0, y1, z0, z0 + 0.15, dk, skip=("-z",))
    b2(mb, x0, x1, y0, y1, z0 + H - 0.15, z0 + H, cd, top=col)
    b2(mb, x0 + 0.06, x1 - 0.06, y0 + 0.06, y1 - 0.06, z0 + 0.15, z0 + H - 0.15, col, skip=("+z", "-z"))
    for xa, xb in ((x0, x0 + 0.18), (x1 - 0.18, x1)):
        for ya, yb in ((y0, y0 + 0.18), (y1 - 0.18, y1)):
            b2(mb, xa, xb, ya, yb, z0 + 0.15, z0 + H - 0.15, cd, skip=("+z", "-z"))
    for side in ribs:
        x = x0 + 0.35
        while x + 0.2 < x1 - 0.3:
            if side == "-y":
                b2(mb, x, x + 0.2, y0, y0 + 0.06, z0 + 0.15, z0 + H - 0.15, cd, skip=("+z", "-z", "+y"))
            else:
                b2(mb, x, x + 0.2, y1 - 0.06, y1, z0 + 0.15, z0 + H - 0.15, cd, skip=("+z", "-z", "-y"))
            x += 0.45
    for side in doors:
        xe = x1 if side == "+x" else x0
        s = 1 if side == "+x" else -1
        xa, xb = sorted((xe - s * 0.06, xe - s * 0.02))
        ym = (y0 + y1) / 2
        b2(mb, xa, xb, ym - 0.01, ym + 0.01, z0 + 0.2, z0 + H - 0.2, dk)
        for yy in (y0 + 0.45, ym - 0.35, ym + 0.35, y1 - 0.45):
            b2(mb, xa, xb, yy - 0.03, yy + 0.03, z0 + 0.25, z0 + H - 0.25, D["steel_l"])
            la, lb = sorted((xe - s * 0.064, xe - s * 0.016))
            b2(mb, la, lb, yy - 0.1, yy + 0.04, z0 + 1.2, z0 + 1.28, D["steel_l"])


def dock_stand(mb):
    # 28 x 10 x 8: iki kat yigilmis konteynerlerden basamakli tribun; onde tek, arkada iki kat; ustlerinde seyirci
    j = J(205)
    cols = list(CONT)
    rows = [(-5.0, -2.52), (-2.48, -0.02), (0.02, 2.48), (2.52, 5.0)]
    ci = 0
    for ri, (y0, y1) in enumerate(rows):
        levels = 1 if ri < 2 else 2
        for lv in range(levels):
            for (x0, x1) in ((-14.0, -0.1), (0.1, 14.0)):
                col = cols[[0, 1, 3, 2, 4, 1, 0, 3, 2, 4, 1, 3][ci % 12]]
                ci += 1
                ribs = []
                if ri == 0 or (ri == 2 and lv == 1):
                    ribs.append("-y")
                if ri == 3:
                    ribs.append("+y")
                doors = ("-x",) if x0 < 0 else ("+x",)
                container(mb, x0, x1, y0, y1, lv * 2.9, col, ribs=ribs, doors=doors)
    # guard rails on the tier edges
    for (yr, z) in ((-4.9, 2.9), (0.12, 5.8)):
        x = -13.8
        while x <= 13.85:
            b2(mb, x - 0.04, x + 0.04, yr - 0.04, yr + 0.04, z, z + 1.05, D["cy"])
            x += 2.3
        for zz in (z + 0.5, z + 1.0):
            b2(mb, -13.85, 13.85, yr - 0.03, yr + 0.03, zz, zz + 0.06, D["cy"])
    # crowd standing on top
    for (ya, yb, z) in ((-4.5, -0.5, 2.9), (0.6, 4.6, 5.8)):
        spots = []
        for i in range(40):
            x = j(-13.3, 13.3)
            y = j(ya, yb)
            if j(0, 1) < 0.25:
                continue
            for _ in range(60):  # step aside until clear of everyone already standing (bodies would share faces)
                if all(abs(x - px) > 0.7 or abs(y - py) > 0.5 for px, py in spots):
                    break
                x = x + 0.75 if x + 0.75 < 13.3 else x - 26.0
            spots.append((x, y))
            standing(mb, x, y, z, j)
    # light poles at the back corners
    for x in (-13.6, 13.6):
        b2(mb, x - 0.08, x + 0.08, 4.6, 4.76, 5.8, 7.7, D["steel_d"])
        b2(mb, x - 0.4, x + 0.4, 4.4, 4.8, 7.6, 8.0, D["steel_dd"])
        b2(mb, x - 0.34, x + 0.34, 4.38, 4.4, 7.66, 7.94, D["lamp"])
    # stair up to the first tier at the -X end
    for k in range(6):
        z = 0.48 * (k + 1)
        b2(mb, -14.0, -12.9, -5.0 - 0.0, -5.0 + 0.001, 0, 0.001, D["steel_dd"]) if False else None


def dock_light(mb):
    # 3 x 3 x 18: konik kafes celik projektor diregi; tepede platform, cok lambali kafa, ortada tirmanma merdiveni
    S = D["steel"]

    def hw(z):
        return 1.2 + (0.38 - 1.2) * (z - 0.3) / (15.95 - 0.3)
    for sx in (-1, 1):
        for sy in (-1, 1):
            b2(mb, sx * 1.2 - 0.3, sx * 1.2 + 0.3, sy * 1.2 - 0.3, sy * 1.2 + 0.3, 0, 0.3, D["jc"], top=D["jc_l"], skip=("-z",))
            beam(mb, (sx * 1.2, sy * 1.2, 0.3), (sx * 0.38, sy * 0.38, 15.95), 0.14, S)
    zs = [0.3 + (15.95 - 0.3) * k / 8 for k in range(9)]
    cs = [(1, -1), (1, 1), (-1, 1), (-1, -1)]
    for k in range(8):
        za, zb = zs[k], zs[k + 1]
        ha, hb = hw(za), hw(zb)
        for f in range(4):
            a, b = cs[f], cs[(f + 1) % 4]
            beam(mb, (a[0] * ha, a[1] * ha, za), (b[0] * hb, b[1] * hb, zb), 0.06, S)
            ax, ay = (b[0] - a[0]) / 2, (b[1] - a[1]) / 2  # unit step along the side: start half a width in (butt joints)
            beam(mb, (a[0] * hb + ax * 0.03, a[1] * hb + ay * 0.03, zb), (b[0] * hb, b[1] * hb, zb), 0.06, S)
    b2(mb, -0.9, 0.9, -0.9, 0.9, 15.95, 16.1, D["steel_dd"], top=D["steel_d"])
    for (x0, x1, y0, y1) in ((-0.9, 0.9, 0.84, 0.9), (-0.9, -0.84, -0.9, 0.84), (0.84, 0.9, -0.9, 0.84)):
        b2(mb, x0, x1, y0, y1, 16.95, 17.02, D["cy"])
        b2(mb, x0, x1, y0, y1, 16.5, 16.55, D["cy"])
    for (x, y) in ((-0.87, -0.87), (0.87, -0.87), (-0.87, 0.87), (0.87, 0.87), (0, 0.87)):
        b2(mb, x - 0.025, x + 0.025, y - 0.025, y + 0.025, 16.1, 17.0, D["cy"])
    # lamp head: frame facing -Y, two rows of three lamps
    for x0, x1 in ((-1.5, -1.42), (1.42, 1.5)):
        b2(mb, x0, x1, -1.05, -0.9, 16.1, 18.0, D["steel_dd"])
    for z in (16.1, 17.02, 17.92):
        b2(mb, -1.42, 1.42, -1.05, -0.9, z, z + 0.08, D["steel_dd"])
    for zc in (16.6, 17.5):
        for xc in (-0.95, 0.0, 0.95):
            b2(mb, xc - 0.42, xc + 0.42, -1.36, -1.05, zc - 0.36, zc + 0.36, D["steel_d"], top=D["steel"])
            b2(mb, xc - 0.36, xc + 0.36, -1.38, -1.36, zc - 0.3, zc + 0.3, D["lamp"])
            b2(mb, xc - 0.44, xc + 0.44, -1.5, -1.36, zc + 0.32, zc + 0.37, D["steel_dd"])
    # ladder up the middle
    for x in (-0.2, 0.2):
        b2(mb, x - 0.025, x + 0.025, 0.3, 0.35, 0.3, 15.95, D["cy"])
    z = 0.6
    while z < 15.8:
        b2(mb, -0.2, 0.2, 0.31, 0.34, z, z + 0.03, D["cy"])
        z += 0.4
    b2(mb, 0.25, 0.55, 0.5, 0.75, 0.5, 1.4, D["steel_d"], top=D["steel_l"])  # switch box
    cyl(mb, 0, 0.9, 17.02, 17.4, 0.06, 0.06, 6, D["steel_dd"])
    cyl(mb, 0, 0.9, 17.4, 17.55, 0.08, 0.08, 6, D["cr"])


def dock_flag(mb):
    # 0.8 x 0.2 x 5: kirmizi-beyaz cizgili direk, tepede turuncu ikaz lambasi; taban plakasi
    b2(mb, -0.4, 0.4, -0.1, 0.1, 0, 0.06, D["steel_dd"], top=D["steel_d"], skip=("-z",))
    for x in (-0.32, 0.32):
        cyl(mb, x, 0, 0.06, 0.1, 0.035, 0.035, 6, D["steel_l"])
    for s in (-1, 1):
        pts = [(s * 0.07, 0.06), (s * 0.3, 0.06), (s * 0.07, 0.42)]
        for yy, h in ((0.012, 1), (-0.012, -1)):
            mb.face([(p[0], yy, p[1]) for p in pts], D["steel_d"], hint=(0, h, 0))
    z = 0.06
    k = 0
    while z < 4.62 - 1e-6:
        z1 = min(4.62, z + 0.38)
        cyl(mb, 0, 0, z, z1, 0.065, 0.065, 8, D["cr"] if k % 2 == 0 else D["white"], bottom=False)
        z = z1
        k += 1
    cyl(mb, 0, 0, 4.62, 4.68, 0.1, 0.1, 10, D["steel_dd"])
    cyl(mb, 0, 0, 4.68, 4.9, 0.09, 0.09, 10, D["beacon"])
    for a in range(4):
        t = math.pi / 2 * a + math.pi / 4
        b2(mb, 0.09 * math.cos(t) - 0.012, 0.09 * math.cos(t) + 0.012, 0.09 * math.sin(t) - 0.012, 0.09 * math.sin(t) + 0.012, 4.685, 4.895,
           D["steel_dd"])
    cyl(mb, 0, 0, 4.9, 5.0, 0.1, 0.03, 10, D["steel_dd"])


def dock_crane(mb):
    # 20 x 10 x 30: rihtim konteyner vinci; sari bacaklar ve A-cerceve, kirmizi bom, makine dairesi, kabin, halatlar, spreader ve konteyner
    Y, R = D["cy"], D["cr"]
    legx = (-6.5, 1.5)
    for x in legx:
        for sy in (-1, 1):
            y = sy * 4.2
            b2(mb, x - 0.45, x + 0.45, y - 0.45, y + 0.45, 1.1, 18.6, Y)  # up to the cross girder
            b2(mb, x - 0.7, x + 0.7, sy * 3.3 if sy < 0 else 3.3, sy * 5.0 if sy < 0 else 5.0, 0.35, 1.1, D["steel_dd"], top=D["steel_d"])
            ya, yb = sorted((sy * 3.3, sy * 5.0))
            b2(mb, x - 0.7, x + 0.7, ya, yb, 0.35, 1.1, D["steel_dd"], top=D["steel_d"])
            for yw in (ya + 0.35, yb - 0.35):
                F.loftX(mb, [(x - 0.55, 0.32), (x + 0.55, 0.32)], yw, 0.35, 8, lambda i, k: D["tyre"], cap0=D["steel_d"], cap1=D["steel_d"])
        b2(mb, x - 0.5, x + 0.5, -4.65, 4.65, 18.6, 20.0, Y)
        b2(mb, x - 0.35, x + 0.35, -3.85, 3.85, 9.0, 9.7, Y)  # between the side ties
    for sy in (-1, 1):
        y = sy * 4.2
        b2(mb, legx[0], legx[1], y - 0.35, y + 0.35, 9.0, 9.7, Y)
        beam(mb, (legx[0] + 0.4, y, 1.6), (legx[1] - 0.4, y, 9.0), 0.35, Y)
        beam(mb, (legx[0] + 0.4, y, 9.7), (legx[1] - 0.4, y, 18.6), 0.35, Y)
        # A-frame
        beam(mb, (legx[0], y, 20.0), (-2.5, sy * 2.6, 29.4), 0.5, Y)
        beam(mb, (legx[1], y, 20.0), (-2.5, sy * 2.6, 29.4), 0.46, Y)  # a touch slimmer: the two legs cross at the apex
    b2(mb, -3.0, -2.0, -3.0, 3.0, 29.3, 30.0, Y)
    # boom: two red box girders with cross ties
    for y in (-1.7, 1.7):
        b2(mb, -10.0, 10.0, y - 0.4, y + 0.4, 20.0, 21.4, R, top=shade(R, 1.0))
        b2(mb, -6.8, 10.0, y - 0.1, y + 0.1, 21.4, 21.5, D["steel_d"])  # rail from the machinery house out
    x = -9.5
    while x < 10:
        b2(mb, x - 0.15, x + 0.15, -1.3, 1.3, 20.2, 20.6, R)
        x += 2.5
    # stays from the apex
    for y in (-1.7, 1.7):
        beam(mb, (-2.5, y * 1.4, 29.6), (9.6, y, 21.4), 0.1, D["steel_dd"])
        beam(mb, (-2.5, y * 1.4, 29.6), (2.8, y, 21.4), 0.1, D["steel_dd"])
        beam(mb, (-2.5, y * 1.4, 29.6), (-9.6, y, 21.4), 0.1, D["steel_dd"])
    # machinery house on the back reach
    b2(mb, -10.0, -6.8, -2.3, 2.3, 21.4, 24.2, D["white"], top=D["steel_l"])
    b2(mb, -10.02, -6.78, -2.32, 2.32, 22.3, 22.6, R, skip=("+z", "-z"))
    for x in (-9.4, -8.6, -7.8):
        b2(mb, x, x + 0.5, -2.34, -2.3, 23.0, 23.8, D["steel_d"])
    # trolley, cab and spreader with a container
    b2(mb, 4.6, 7.0, -2.3, 2.3, 21.5, 22.4, D["steel_d"], top=D["steel_l"])
    b2(mb, 3.0, 5.0, -1.0, 1.0, 17.9, 19.8, D["white"], top=D["steel_l"])
    b2(mb, 5.0, 5.02, -0.85, 0.85, 18.5, 19.6, D["glass"])
    for s in (-1, 1):
        ya, yb = sorted((s * 1.0, s * 1.02))
        b2(mb, 3.3, 4.85, ya, yb, 18.6, 19.6, D["glass"])
    mb.face([(3.2, -0.85, 17.89), (4.85, -0.85, 17.89), (4.85, 0.85, 17.89), (3.2, 0.85, 17.89)], D["glass"], hint=(0, 0, -1))
    b2(mb, 3.6, 4.4, -0.2, 0.2, 19.8, 20.0, D["steel_dd"])
    for (x, y) in ((5.0, -1.4), (5.0, 1.4), (6.6, -1.4), (6.6, 1.4)):
        beam(mb, (x, y, 21.5), (x + (5.8 - x) * 0.1, y * 0.85, 14.0), 0.05, D["steel_dd"])
    b2(mb, 4.6, 7.0, -3.1, 3.1, 13.5, 14.0, Y)
    container(mb, 4.6, 7.0, -3.05, 3.05, 10.9, CONT[1], ribs=("-y",), H=2.6) if False else None
    b2(mb, 4.62, 6.98, -3.05, 3.05, 10.9, 13.5, CONT[1], top=shade(CONT[1], 0.85))
    y = -2.8
    while y < 2.8:
        for xx in (4.6, 6.98):
            b2(mb, xx, xx + 0.02, y, y + 0.2, 11.0, 13.4, shade(CONT[1], 0.8))
        y += 0.45
    for (x, y) in ((8.0, -1.7), (8.0, 1.7), (0.0, -1.7), (0.0, 1.7)):  # floodlights under the boom
        b2(mb, x - 0.3, x + 0.3, y - 0.2, y + 0.2, 19.75, 20.0, D["steel_dd"])
        mb.face([(x - 0.25, y - 0.15, 19.74), (x + 0.25, y - 0.15, 19.74), (x + 0.25, y + 0.15, 19.74), (x - 0.25, y + 0.15, 19.74)],
                D["lamp"], hint=(0, 0, -1))
    # stair tower platforms on a landside leg
    for z in (6.0, 12.0, 16.0):
        b2(mb, legx[0] - 1.6, legx[0] - 0.45, 3.6, 4.8, z, z + 0.1, D["steel_d"])
        b2(mb, legx[0] - 1.6, legx[0] - 1.55, 3.6, 4.8, z + 0.1, z + 1.0, Y)


def dock_ship(mb):
    # 60 x 14 x 18: uzaktan gorulen yuk gemisi; lacivert govde, kirmizi karina, kicta beyaz kopru ustu, guvertede konteynerler
    j = J(207)
    deck = [(-30, -6.2), (-29.4, -7.0), (20, -7.0), (25, -5.6), (28.4, -3.0), (30, 0), (28.4, 3.0), (25, 5.6), (20, 7.0), (-29.4, 7.0), (-30, 6.2)]

    def ring(z, sy, bow):
        return [((x if x < 20 else 20 + (x - 20) * bow) + (0.8 if x < -29 else 0.0) * (1 - sy), y * sy, z) for x, y in deck]
    levels = [(0.0, 0.8, 0.72), (2.8, 0.97, 0.94), (3.2, 0.98, 0.96), (9.0, 1.0, 1.0)]
    rings = [ring(z, sy, bw) for z, sy, bw in levels]
    cols = [D["hull_r"], D["white"], D["hull"]]
    for k in range(3):
        r0, r1 = rings[k], rings[k + 1]
        zm = (levels[k][0] + levels[k + 1][0]) / 2
        for i in range(len(deck)):
            m = (i + 1) % len(deck)
            mb.face([r0[i], r0[m], r1[m], r1[i]], cols[k], away=(0, 0, zm))
    mb.face(rings[0], D["hull_r"], hint=(0, 0, -1))
    mb.face(rings[-1], D["deck"], hint=(0, 0, 1))
    # forecastle
    fc = [p for p in deck if p[0] >= 20]
    pprism(mb, [(20, -7.0)] + fc[1:-1] + [(20, 7.0)], 9.0, 10.6, D["hull"], top=D["deck"], bottom=False)
    b2(mb, 19.6, 20.0, -6.6, 6.6, 9.0, 11.2, D["white"], skip=("-z",))
    cyl(mb, 25.5, 0, 10.6, 15.5, 0.15, 0.1, 6, D["white"])
    b2(mb, 25.3, 25.7, -1.0, 1.0, 14.2, 14.3, D["white"])
    for s in (-1, 1):  # anchors
        ya, yb = sorted((s * 5.0, s * 5.15))
        b2(mb, 25.0, 26.0, ya, yb, 6.6, 7.6, D["seat"])
    # superstructure at the stern
    b2(mb, -28.5, -21.5, -6.0, 6.0, 9.0, 15.4, D["white"], top=D["white"], skip=("-z",))
    for z in (10.1, 11.7, 13.3):
        b2(mb, -28.52, -21.48, -6.02, 6.02, z, z + 0.6, D["glass"], skip=("+z", "-z"))
        for zz in (z - 0.32,):
            b2(mb, -28.56, -21.44, -6.06, 6.06, zz, zz + 0.1, D["steel_l"], skip=())
    b2(mb, -27.0, -22.0, -6.97, 6.97, 15.4, 16.6, D["white"], top=D["steel_l"], skip=("-z",))
    b2(mb, -21.98, -21.96, -6.8, 6.8, 15.65, 16.3, D["glass"])
    for s in (-1, 1):
        ya, yb = sorted((s * 6.97, s * 6.99))
        b2(mb, -26.5, -22.5, ya, yb, 15.65, 16.3, D["glass"])
    b2(mb, -29.0, -27.2, -1.4, 1.4, 15.4, 17.4, D["hull"], top=D["seat"], skip=("-z",))
    b2(mb, -29.04, -27.16, -1.44, 1.44, 17.4, 18.0, D["seat"], top=D["seat"], skip=("-z",))
    b2(mb, -29.03, -27.17, -1.43, 1.43, 16.5, 16.9, D["hull_r"], skip=("+z", "-z"))
    cyl(mb, -24.5, 0, 16.6, 17.8, 0.08, 0.06, 6, D["white"])
    b2(mb, -25.2, -23.8, -0.1, 0.1, 17.6, 17.7, D["steel_dd"])
    for s in (-1, 1):  # lifeboats
        ya, yb = sorted((s * 6.1, s * 6.9))
        b2(mb, -27.5, -23.5, ya, yb, 11.2, 12.0, D["orange_p"], top=D["white"])
    # containers on deck: 7 bays x 5 rows, 1-3 high
    for bay in range(7):
        x0 = -20.8 + bay * 5.95
        for row in range(5):
            y0 = -6.2 + row * 2.48
            h = int(j(1, 3.99))
            for lv in range(h):
                col = CONT[int(j(0, len(CONT) - 0.01))] if j(0, 1) < 0.85 else D["white"]
                z0 = 9.0 + lv * 2.6
                b2(mb, x0, x0 + 5.85, y0, y0 + 2.42, z0, z0 + 2.58, col, top=shade(col, 0.85), skip=("-z",))  # sits on deck or box
    # waterline marks, hull name band
    b2(mb, 24.0, 24.4, -7.04, 7.04, 1.0, 3.0, D["white"], skip=("+z", "-z", "+x", "-x")) if False else None


# ====================================================================== KIRMIZI ISIK: SEHIR CADDESI
def city_floor(mb):
    # 42 x 430 x 1: asfalt cadde; asinmis yamalar, her ~80 m'de yaya gecidi, rogarlar, ortada tramvay raylari, yag lekeleri
    j = J(301)
    b2(mb, -21, 21, -215, 215, 0, 0.95, D["c_asph2"], top=D["c_asph"])
    dk = Deck(0.95, top=0.97 + 0.0004 * 39)  # every decal in painting order; the old peak keeps the raw height
    for _ in range(46):
        x, y = j(-19, 19), j(-212, 212)
        dk.flat(rect(x, y, j(2, 7), j(3, 14)), 0.952, D["worn"] if j(0, 1) < 0.5 else D["c_asph2"])
    dk.flat([(-1.5, -215), (1.5, -215), (1.5, 215), (-1.5, 215)], 0.956, D["c_asph2"])  # tram strip, under the crossings
    for y in (-160, -80, 0, 80, 160):
        x = -20.4
        bars = []
        while x < 20.4:
            bars.append([(x, y - 2.0), (x + 0.6, y - 2.0), (x + 0.6, y + 2.0), (x, y + 2.0)])
            x += 1.2
        dk.add(bars, D["zebra"], 0.958)
    for s in (-1, 1):
        xa, xb = sorted((s * 0.68, s * 0.76))
        dk.flat([(xa, -215), (xb, -215), (xb, 215), (xa, 215)], 0.962, D["rail"])
        xa, xb = sorted((s * 0.62, s * 0.68))
        dk.flat([(xa, -215), (xb, -215), (xb, 215), (xa, 215)], 0.962, D["oil"])
    for k in range(22):
        x = j(4, 18) * (1 if k % 2 else -1)
        y = -205 + k * 19.5 + j(-4, 4)
        dk.flat(octagon(x, y, 0.42, 10), 0.966, D["mh"])
        dk.flat(octagon(x, y, 0.32, 10), 0.968, D["steel_d"])
    for s in (-1, 1):
        y = -200
        while y < 210:
            x = s * 20.3
            dk.flat(rect(x, y, 0.5, 1.0), 0.966, D["steel_d"])
            dk.add([rect(x, y - 0.36 + k * 0.24, 0.4, 0.1) for k in range(4)], D["grate"], 0.968)
            y += 30
    for _ in range(50):
        x = j(-17, 17)
        if abs(x) < 2:
            continue
        dk.flat(blob(x, j(-212, 212), j(0.4, 1.2), 7, j, sy=j(1, 2.4), rot=j(0, 2)), 0.97, D["oil"])
    for _ in range(26):  # tar-sealed cracks
        x, y = j(-18, 18), j(-212, 212)
        pts = [(x, y)]
        for i in range(4):
            x += j(-1.5, 1.5)
            y += j(1.0, 3.0)
            pts.append((x, y))
        dk.band(pts, 0.09, 0.97, D["oil"])
    dk.flush(mb)


def city_wall(mb):
    # 1.2 x 10 x 2.4: yukseltilmis kaldirim kenari; bordur, kaldirim taslari, korkuluk ve cicekli saksilar (Y boyunca doser, yol -X)
    j = J(303)
    b2(mb, -0.6, -0.45, -5, 5, 0, 0.32, D["curb"], top=D["curb_l"])  # butts the kerb block (they used to overlap)
    b2(mb, -0.45, 0.6, -5, 5, 0, 0.95, D["jc"], top=D["jc_l"])
    for y in (-3.75, -1.25, 1.25, 3.75):  # drainage slots in the face
        b2(mb, -0.452, -0.45, y - 0.3, y + 0.3, 0.42, 0.52, D["grate"])
    b2(mb, -0.5, -0.28, -5, 5, 0.95, 1.0, D["curb"], top=D["curb_l"], skip=("-z",))
    for k in range(16):
        y0 = -5 + k * 0.625
        for i, (x0, x1) in enumerate(((-0.28, 0.16), (0.16, 0.6))):
            col = D["tile1"] if (k + i) % 2 else D["tile2"]
            b2(mb, x0 + 0.01, x1 - (0.01 if x1 < 0.6 else 0), y0 + 0.01, y0 + 0.615, 0.95, 0.97, col, skip=("-z",))
    # planters with shrubs and flowers
    for yc in (-3.75, -1.25, 1.25, 3.75):
        b2(mb, -0.2, 0.55, yc - 1.05, yc + 1.05, 0.97, 1.55, D["planter"], top=D["soil"], skip=("-z",))
        b2(mb, -0.22, 0.57, yc - 1.07, yc + 1.07, 1.5, 1.58, D["jc_l"], skip=("-z",))
        blooms = []
        for k in range(3):
            y = yc - 0.65 + k * 0.65 + j(-0.08, 0.08)
            r = j(0.3, 0.36)
            cyl(mb, 0.18, y, 1.55, 1.95 + j(-0.05, 0.08), r, r * 0.55, 6, D["leaf"] if k % 2 else D["leaf3"], top=D["leaf2"], rot=j(0, 1),
                bottom=False)  # stands on the soil; neighbours overlap
            for f in range(3):  # flowers, each a little higher than the last so touching ones never share a face
                fx, fy = 0.18 + j(-0.2, 0.2), y + j(-0.2, 0.2)
                col = [D["bar_r"], "#FAD940", "#F0B8C0", "#E63326", "#EFEFEA"][int(j(0, 4.99))]
                while any(abs(fx - qx) < 0.004 for qx, qy in blooms):
                    fx += 0.005
                while any(abs(fy - qy) < 0.004 for qx, qy in blooms):
                    fy += 0.005
                blooms.append((fx, fy))
                dz = 0.003 * (3 * k + f)
                b2(mb, fx - 0.06, fx + 0.06, fy - 0.06, fy + 0.06, 1.88 + dz, 2.02 + dz, col)
    # railing on the road side
    for k in range(8):
        y = -5 + 0.625 + 1.25 * k
        b2(mb, -0.5, -0.42, y - 0.04, y + 0.04, 1.0, 2.3, D["railc"], skip=("-z",))
        b2(mb, -0.52, -0.4, y - 0.06, y + 0.06, 1.0, 1.06, D["railc"], skip=("-z",))
    b2(mb, -0.52, -0.38, -5, 5, 2.3, 2.4, D["railc"], top=D["steel_d"])
    for z in (1.12, 1.7):
        b2(mb, -0.49, -0.43, -5, 5, z, z + 0.05, D["railc"])
    y = -4.8
    while y < 5:
        if min(abs(y - (-5 + 0.625 + 1.25 * k)) for k in range(8)) > 0.08:
            b2(mb, -0.475, -0.445, y - 0.015, y + 0.015, 1.17, 2.3, D["railc"], skip=("+z", "-z"))
        y += 0.25


def city_barrier(mb):
    # 4 x 1.2 x 1.2: kirmizi/beyaz suyla doldurulan plastik yol bariyeri (iki 2 m'lik birim)
    P = [(-0.6, 0), (0.6, 0), (0.6, 0.22), (0.45, 0.35), (0.3, 1.05), (0.2, 1.18), (-0.2, 1.18), (-0.3, 1.05), (-0.45, 0.35), (-0.6, 0.22)]
    for i, (x0, x1) in enumerate(((-2.0, -0.03), (0.03, 2.0))):
        col = D["bar_r"] if i == 0 else D["bar_w"]
        oth = D["bar_w"] if i == 0 else D["bar_r"]
        ext_x(mb, P, [x0, x1], lambda e, s: col, cap0=shade(col, 0.85), cap1=shade(col, 0.85))
        xm = (x0 + x1) / 2
        cyl(mb, xm, 0, 1.18, 1.22, 0.14, 0.13, 8, oth)
        for s in (-1, 1):
            # recessed panel on the sloped face (+-Y), and a reflector
            a, b = (s * 0.45, 0.35), (s * 0.3, 1.05)
            dy, dz = b[0] - a[0], b[1] - a[1]
            L = math.hypot(dy, dz)
            ny, nz = s * dz / L * (1 if s > 0 else -1) * s, abs(dy) / L
            ny = s * abs(dz) / L
            off = 0.008
            pts = []
            for (u, t) in ((x0 + 0.25, 0.15), (x1 - 0.25, 0.15), (x1 - 0.25, 0.85), (x0 + 0.25, 0.85)):
                pts.append((u, a[0] + dy * t + ny * off, a[1] + dz * t + nz * off))
            mb.face(pts, oth, hint=(0, ny, nz))
            pts = []
            for (u, t) in ((xm - 0.25, 0.4), (xm + 0.25, 0.4), (xm + 0.25, 0.6), (xm - 0.25, 0.6)):
                pts.append((u, a[0] + dy * t + ny * 0.014, a[1] + dz * t + nz * 0.014))
            mb.face(pts, D["lamp"] if i else D["bar_w"], hint=(0, ny, nz))
            for (ua, ub) in ((x0 + 0.3, x0 + 0.75), (x1 - 0.75, x1 - 0.3)):  # fork slots
                ya, yb = sorted((s * 0.6, s * 0.606))
                b2(mb, ua, ub, ya, yb, 0.04, 0.17, D["rubber"])
    for z in (0.3, 0.95):  # interlocking knuckles at the joint
        b2(mb, -0.08, 0.08, -0.12, 0.12, z, z + 0.18, D["rubber"])


def city_cones(mb):
    # 3 x 3 x 1.2: lastik tabanli dort trafik konisi ve aralarinda bir koni cubugu
    def cone(x, y, h):
        b2(mb, x - 0.3, x + 0.3, y - 0.3, y + 0.3, 0, 0.06, D["rubber"], top=D["tyre2"])
        r0, r1 = 0.24, 0.035
        cyl(mb, x, y, 0.06, h, r0, r1, 10, D["cone"])

        def r(z):
            return r0 + (r1 - r0) * (z - 0.06) / (h - 0.06)
        for (fa, fb) in ((0.45, 0.58), (0.68, 0.76)):
            za, zb = 0.06 + (h - 0.06) * fa, 0.06 + (h - 0.06) * fb
            cyl(mb, x, y, za, zb, r(za) + 0.006, r(zb) + 0.006, 10, D["bar_w"], bottom=False)
    pos = [(-1.2, -1.2, 1.2), (1.2, -1.18, 1.08), (1.18, 1.2, 1.12), (-1.2, 1.2, 1.15)]
    for x, y, h in pos:
        cone(x, y, h)
    (xa, ya, ha), (xb, yb, hb) = pos[0], pos[1]
    n = 6
    for k in range(n):
        t0, t1 = k / n, (k + 1) / n
        p0 = (xa + (xb - xa) * t0, ya + (yb - ya) * t0, 0.9 + (0.82 - 0.9) * t0)
        p1 = (xa + (xb - xa) * t1, ya + (yb - ya) * t1, 0.9 + (0.82 - 0.9) * t1)
        beam(mb, p0, p1, 0.06, D["bar_r"] if k % 2 == 0 else D["bar_w"])


def city_block(mb):
    # 30 x 30 x 44: sehir binasi; dort cephe farkli: tugla, cam giydirme, krem balkonlu, tas bantli; zeminde tenteli dukkanlar
    j = J(305)
    H = 14.0
    SIDES = [((1, 0, 0), (0, 1, 0)), ((-1, 0, 0), (0, -1, 0)), ((0, 1, 0), (-1, 0, 0)), ((0, -1, 0), (1, 0, 0))]
    styles = ["brick", "glass", "cream", "stone"]
    wallcol = {"brick": D["brick"], "glass": D["spandrel"], "cream": D["cream"], "stone": D["sandst"]}
    AWN = [("#C8403A", "#F2F2ED"), ("#2A5FA8", "#F2F2ED"), ("#3E8A48", "#FAD940"), ("#F28C26", "#F2F2ED"), ("#963028", "#E2CFA3")]

    def W(n, t, u, d, z):
        return (n[0] * (H + d) + t[0] * u, n[1] * (H + d) + t[1] * u, z)

    def lquad(n, t, u0, u1, z0, z1, d, col):
        mb.face([W(n, t, u0, d, z0), W(n, t, u1, d, z0), W(n, t, u1, d, z1), W(n, t, u0, d, z1)], col, hint=n)

    def lbox(n, t, u0, u1, d0, d1, z0, z1, col, top=None, skip=()):
        a = W(n, t, u0, d0, z0)
        b = W(n, t, u1, d1, z1)
        if d0 == 0.0:  # the back face lies on the facade: hidden, and it would share the plane with every other trim piece
            skip = tuple(skip) + ({(1, 0): "-x", (-1, 0): "+x", (0, 1): "-y", (0, -1): "+y"}[(n[0], n[1])],)
        b2(mb, min(a[0], b[0]), max(a[0], b[0]), min(a[1], b[1]), max(a[1], b[1]), z0, z1, col, top=top, skip=skip)
    floors = [5.2 + 3.3 * k for k in range(11)]
    for si, (n, t) in enumerate(SIDES):
        st = styles[si]
        lquad(n, t, -H, H, 4.6, 41.4, 0.0, wallcol[st])
        lquad(n, t, -H, H, 0.0, 4.6, 0.0, D["shopbase"])
        # shop fronts: 5 per side
        for k in range(5):
            u0 = -H + 0.5 + k * 5.5
            u1 = u0 + 4.6
            lquad(n, t, u0, u1, 0.3, 3.2, 0.02, D["glass"])
            lbox(n, t, u0 - 0.1, u1 + 0.1, 0.0, 0.08, 0.0, 0.3, D["frame_d"])
            lbox(n, t, u0 + 1.7, u0 + 1.78, 0.0, 0.06, 0.3, 3.2, D["frame_d"])
            lbox(n, t, u0 + 3.2, u0 + 3.28, 0.0, 0.06, 0.3, 3.2, D["frame_d"])
            ac = AWN[(k + si * 2) % len(AWN)]
            lbox(n, t, u0, u1, 0.0, 0.06, 3.5, 4.2, ac[0] if k % 2 else D["cream_d"])
            nst = 4
            for m in range(nst):
                ua = u0 - 0.1 + (u1 - u0 + 0.2) * m / nst
                ub = u0 - 0.1 + (u1 - u0 + 0.2) * (m + 1) / nst
                col = ac[m % 2]
                p = [W(n, t, ua, 0.06, 4.4), W(n, t, ub, 0.06, 4.4), W(n, t, ub, 0.98, 3.75), W(n, t, ua, 0.98, 3.75)]
                mb.face(p, col, hint=(n[0] * 0.6, n[1] * 0.6, 1))
                mb.face([(q[0], q[1], q[2] - 0.03) for q in p], shade(col, 0.8), hint=(-n[0] * 0.6, -n[1] * 0.6, -1))
                mb.face([W(n, t, ua, 0.98, 3.75), W(n, t, ub, 0.98, 3.75), W(n, t, ub, 0.98, 3.45), W(n, t, ua, 0.98, 3.45)], col, hint=n)
        # upper floors
        if st == "brick":
            for z in floors:
                for k in range(7):
                    uc = -H + 2.0 + k * 4.0
                    lquad(n, t, uc - 0.7, uc + 0.7, z + 0.4, z + 2.3, 0.02, D["glass"])
                    lbox(n, t, uc - 0.85, uc + 0.85, 0.0, 0.12, z + 0.25, z + 0.4, D["frame"])
                    lbox(n, t, uc - 0.85, uc + 0.85, 0.0, 0.06, z + 2.3, z + 2.5, D["brick_d"])
                    lbox(n, t, uc - 0.04, uc + 0.04, 0.0, 0.04, z + 0.4, z + 2.3, D["frame"])
            for z in floors[::3]:
                lbox(n, t, -H, H, 0.0, 0.1, z - 0.2, z, D["brick_d"])
        elif st == "glass":
            for z in floors:
                lquad(n, t, -H + 0.3, H - 0.3, z + 0.5, z + 3.0, 0.02, D["glass"])
                lbox(n, t, -H, H, 0.0, 0.1, z + 3.0, z + 3.3 if z < floors[-1] else z + 3.2, D["spandrel"])
            for k in range(15):
                u = -H + 0.3 + k * (2 * H - 0.6) / 14
                lbox(n, t, u - 0.06, u + 0.06, 0.0, 0.14, 5.0, 41.38, D["mullion"])  # from the ground cornice up under the roof one
        elif st == "cream":
            for fi, z in enumerate(floors):
                for k in range(6):
                    uc = -H + 2.4 + k * 4.65
                    lquad(n, t, uc - 0.8, uc + 0.8, z + 0.1, z + 2.4, 0.01, D["frame"])
                    lquad(n, t, uc - 0.68, uc + 0.68, z + 0.2, z + 2.3, 0.02, D["glass"])
                    if k in (1, 4) or (k in (2, 3) and fi % 2 == 0):
                        lbox(n, t, uc - 1.1, uc + 1.1, 0.0, 0.9, z - 0.05, z + 0.1, D["cream_d"], top=D["tile1"])
                        lbox(n, t, uc - 1.04, uc + 1.04, 0.84, 0.9, z + 0.1, z + 1.1, D["railc"])  # front rail between the side rails
                        lbox(n, t, uc - 1.1, uc - 1.04, 0.0, 0.9, z + 0.1, z + 1.1, D["railc"])
                        lbox(n, t, uc + 1.04, uc + 1.1, 0.0, 0.9, z + 0.1, z + 1.1, D["railc"])
                        if j(0, 1) < 0.4:
                            cyl(mb, *W(n, t, uc + 0.6, 0.55, 0)[:2], z + 0.1, z + 0.6, 0.18, 0.22, 6, D["clay"] if "clay" in D else "#C46A45",
                                top=D["leaf"])
        else:
            for z in floors:
                lquad(n, t, -H + 1.2, H - 1.2, z + 0.9, z + 2.4, 0.02, D["glass"])
                lbox(n, t, -H + 1.0, H - 1.0, 0.0, 0.16, z + 0.7, z + 0.9, D["sandst_d"])
            for k in range(7):
                u = -H + 1.0 + k * (2 * H - 2.0) / 6
                lbox(n, t, u - 0.35, u + 0.35, 0.0, 0.22, 5.0, 41.4, D["sandst_d"])  # pilasters stand on the ground cornice
    # ring bands: ground floor cornice and roof cornice
    b2(mb, -H - 0.2, H + 0.2, -H - 0.2, H + 0.2, 4.6, 5.0, D["jc_l"], skip=())
    b2(mb, -H - 0.3, H + 0.3, -H - 0.3, H + 0.3, 41.4, 42.0, D["jc_l"], top=D["roofc"])
    for (x0, x1, y0, y1) in ((-H - 0.3, H + 0.3, -H - 0.3, -H + 0.1), (-H - 0.3, H + 0.3, H - 0.1, H + 0.3),
                             (-H - 0.3, -H + 0.1, -H + 0.1, H - 0.1), (H - 0.1, H + 0.3, -H + 0.1, H - 0.1)):
        b2(mb, x0, x1, y0, y1, 42.0, 42.9, D["jc"], top=D["jc_l"], skip=("-z",))
    # rooftop units
    b2(mb, -6, 2, -4, 3, 42.0, 44.0, D["jc"], top=D["roofc"], skip=("-z",))
    for (x, y) in ((6, 6), (9, 6), (6, -8), (9, -8), (-9, 8)):
        b2(mb, x - 1.2, x + 1.2, y - 1.0, y + 1.0, 42.0, 43.4, D["unit"], top=D["steel_l"], skip=("-z",))
        cyl(mb, x, y, 43.4, 43.5, 0.6, 0.6, 8, D["steel_dd"])
    for (x, y) in ((-9.8, -7.2), (-8.2, -7.2), (-9.8, -5.6), (-8.2, -5.6)):
        b2(mb, x - 0.08, x + 0.08, y - 0.08, y + 0.08, 42.0, 42.8, D["steel_dd"])
    cyl(mb, -9.0, -6.4, 42.8, 44.0, 1.2, 1.2, 10, D["wood_g"], top=D["wood_d"])


def city_tree(mb):
    # 4 x 4 x 7: kare saksida sokak agaci; yuvarlak yaprakli tac
    b2(mb, -0.9, 0.9, -0.9, 0.9, 0, 0.55, D["jc"], top=D["soil"], skip=("-z",))
    for (x0, x1, y0, y1) in ((-0.95, 0.95, -0.95, -0.8), (-0.95, 0.95, 0.8, 0.95), (-0.95, -0.8, -0.8, 0.8), (0.8, 0.95, -0.8, 0.8)):
        b2(mb, x0, x1, y0, y1, 0.0, 0.62, D["jc_l"], skip=("-z",))
    cyl(mb, 0, 0, 0.55, 3.6, 0.17, 0.12, 7, D["trunk"])
    for (dx, dy, z) in ((0.8, 0.4, 4.0), (-0.7, -0.5, 4.2), (0.2, -0.8, 4.5), (-0.3, 0.8, 4.7)):
        beam(mb, (0, 0, 2.9), (dx, dy, z), 0.1, D["trunk"])
    c = [D["leaf4"], D["leaf3"], D["leaf"], D["leaf2"]]
    for (x, y, z, r) in ((0, 0, 5.0, 1.6), (1.0, 0.6, 4.4, 1.0), (-0.9, -0.7, 4.6, 1.1), (0.4, -1.0, 5.5, 1.0),
                         (-0.5, 0.9, 5.7, 1.0), (0.0, 0.0, 6.0, 1.0), (-1.0, 0.3, 5.3, 0.9)):
        sphere(mb, x, y, z, r, c, n=8)


def city_lamp(mb):
    # 1 x 3 x 8: sokak lambasi; direk +Y ucunda, kol -Y'ye uzanir (kutu olculeri kolu Y boyunca ister), ucta genis lamba kafasi
    py = 1.2
    cyl(mb, 0, py, 0, 0.5, 0.28, 0.2, 8, D["pole"], top=D["pole"])
    cyl(mb, 0, py, 0.5, 7.6, 0.1, 0.075, 8, D["pole"])
    for z in (0.9, 3.0):
        cyl(mb, 0, py, z, z + 0.12, 0.13, 0.13, 8, D["steel_d"])
    cyl(mb, 0, py, 7.6, 7.8, 0.1, 0.06, 8, D["pole"])
    cyl(mb, 0, py, 7.8, 8.0, 0.04, 0.0, 6, D["pole"])
    pts = [(py, 7.25), (0.8, 7.62), (0.2, 7.8), (-0.6, 7.86), (-1.05, 7.82)]
    for i, (a, b) in enumerate(zip(pts[:-1], pts[1:])):
        beam(mb, (0, a[0], a[1]), (0, b[0], b[1]), 0.08 if i % 2 == 0 else 0.072, D["pole"])
    beam(mb, (0, py, 6.7), (0, 0.6, 7.6), 0.05, D["pole"])
    b2(mb, -0.5, 0.5, -1.5, -0.95, 7.68, 7.86, D["pole"], top=D["steel_d"])
    b2(mb, -0.42, 0.42, -1.45, -1.0, 7.64, 7.68, D["lamp"])
    # banner on the pole
    b2(mb, -0.02, 0.02, py - 0.75, py - 0.08, 5.6, 5.64, D["steel_d"])
    b2(mb, -0.012, 0.012, py - 0.72, py - 0.1, 4.2, 5.58, "#2A5FA8")
    b2(mb, -0.016, 0.016, py - 0.66, py - 0.16, 4.7, 5.2, "#FAD940")


# ====================================================================== KIRMIZI ISIK: SANTIYE
def site_floor(mb):
    # 42 x 430 x 1: sikistirilmis toprak ve cakil; teker izleri, celik yol plakalari, kontrplak levhalar
    j = J(401)
    b2(mb, -21, 21, -215, 215, 0, 0.95, D["dirt_d"], top=D["dirt"])
    dk = Deck(0.95, top=0.985)  # every decal in painting order; the steel plates stay on top at 0.985
    for _ in range(40):
        r = j(3, 6)
        dk.flat(blob(j(-20 + r * 1.5, 20 - r * 1.5), j(-200, 200), r, 9, j, sx=j(0.8, 1.2), sy=j(1.2, 2.0), rot=0.0), 0.952,
             D["gravel"] if j(0, 1) < 0.6 else D["dirt_d"])
    for xc in (-15.0, -5.0, 5.0, 15.0):
        for off in (-0.9, 0.9):
            pts = []
            y = -215.0
            while y <= 215.0:
                pts.append((xc + off + 1.4 * math.sin(y * 0.03 + xc) + 0.6 * math.sin(y * 0.11), y))
                y += 10.0
            dk.band(pts, 0.45, 0.962 + (0.002 if off > 0 else 0), D["dirt_dd"])
    for _ in range(10):  # puddles
        dk.flat(blob(j(-18, 18), j(-210, 210), j(1, 2.5), 8, j, sx=j(1, 1.8), rot=j(0, 3)), 0.966, D["puddle"])
    placed = []
    plates = []
    for k in range(14):  # steel road plates
        for _ in range(20):
            x, y = j(-16, 16), -200 + k * 29 + j(-6, 6)
            if all(abs(y - py) > 8 for px, py in placed):
                break
        placed.append((x, y))
        plates.append(rect(x, y, 2.4, 6.0, j(-0.15, 0.15) + (math.pi / 2 if k % 3 == 0 else 0)))
    for k in range(12):  # plywood sheets
        x, y = j(-18, 18), -195 + k * 34 + j(-5, 5)
        sh = rect(x, y, 1.22, 2.44, j(0, math.pi))
        dk.add([sh], None, 0.975, extra=lambda mb_, z, sh=sh: pprism(mb_, sh, 0.95, z, D["pal_d"], top=D["ply"], bottom=False))
    for pl in plates:  # laid last: plywood under a plate stays under it
        dk.add([pl], None, 0.985, extra=lambda mb_, z, pl=pl: pprism(mb_, pl, 0.95, z, D["plate"], top=D["plate"], bottom=False))
    dk.flush(mb)


def site_wall(mb):
    # 1.2 x 10 x 2.4: ayakli turuncu/beyaz santiye bariyer panelleri ve ustunde tel orgu cit (Y boyunca doser)
    O, Wt = D["sorange"], D["swhite"]
    joints = [-5, -3, -1, 1, 3, 5]
    for yj in joints:
        ya, yb = max(-5, yj - 0.22), min(5, yj + 0.22)
        b2(mb, -0.6, 0.6, ya, yb, 0, 0.16, D["feet"], top=D["tyre2"])
        if -5 < yj < 5:
            b2(mb, -0.035, 0.035, yj - 0.035, yj + 0.035, 0.16, 2.395, D["mesh"])
            b2(mb, -0.06, 0.06, yj - 0.06, yj + 0.06, 1.2, 1.32, D["steel_dd"])
        else:
            ya, yb = (yj, yj + 0.035) if yj < 0 else (yj - 0.035, yj)
            b2(mb, -0.035, 0.035, ya, yb, 0.16, 2.395, D["mesh"])
    for i in range(5):
        y0, y1 = joints[i], joints[i + 1]
        b2(mb, -0.05, 0.05, y0 + 0.06, y1 - 0.06, 0.2, 0.28, O)
        b2(mb, -0.05, 0.05, y0 + 0.06, y1 - 0.06, 1.12, 1.2, O)
        b2(mb, -0.05, 0.05, y0 + 0.06, y0 + 0.14, 0.28, 1.12, O)  # stiles between the rails
        b2(mb, -0.05, 0.05, y1 - 0.14, y1 - 0.06, 0.28, 1.12, O)
        for k in range(5):
            z0 = 0.28 + k * 0.168
            b2(mb, -0.03, 0.03, y0 + 0.14, y1 - 0.14, z0, z0 + 0.168, O if k % 2 == 0 else Wt, skip=("+z", "-z"))
        b2(mb, -0.03, 0.03, y0 + 0.14, y1 - 0.14, 0.279, 1.121, Wt, skip=("+x", "-x", "+y", "-y"))
        for s in (-1, 1):  # feet struts
            beam(mb, (s * 0.45, y0 + 0.1 if y0 > -5 else y0 + 0.12, 0.16), (s * 0.04, y0 + 0.1 if y0 > -5 else y0 + 0.12, 0.7), 0.05, D["steel_dd"])
    xs = [-0.6, 0.6]
    b2(mb, -0.6, 0.6, -0.4, 0.4, 0.16, 0.3, D["steel_dd"]) if False else None
    sign = [(-0.06, -0.4), (-0.06, 0.4)]
    b2(mb, -0.07, -0.05, -0.45, 0.45, 0.45, 0.95, "#F5CC1A")
    b2(mb, -0.075, -0.07, -0.3, 0.3, 0.55, 0.85, D["hz_k"])
    # mesh fence on top
    b2(mb, -0.02, 0.02, -5, 5, 1.3, 1.35, D["mesh"], skip=("+y", "-y"))  # ends inside the end posts
    b2(mb, -0.025, 0.025, -5, 5, 2.34, 2.4, D["mesh"], skip=("+y", "-y"))
    z = 1.55
    while z < 2.3:
        b2(mb, -0.008, 0.008, -5, 5, z, z + 0.016, D["mesh"], skip=("+y", "-y"))
        z += 0.25
    y = -4.9
    while y < 5:
        if all(abs(y - yj) > 0.06 for yj in joints):
            b2(mb, -0.005, 0.005, y - 0.008, y + 0.008, 1.35, 2.34, D["mesh"], skip=("+z", "-z"))  # thinner than the cross wires
        y += 0.2


def site_pipe(mb):
    # 2.4 x 4 x 2.4: Y boyunca yatan bos beton drenaj borusu (bir ucu muflu), takozlar
    n = 16
    prof = [(0.92, -2.0), (1.1, -2.0), (1.1, 1.1), (1.2, 1.25), (1.2, 2.0), (1.0, 2.0), (1.0, 1.4), (0.92, 1.4), (0.92, -2.0)]
    cols = [D["pipe_d"], lambda i: D["pipe"] if i % 2 else D["pipe_d"], D["pipe_d"], lambda i: D["pipe"] if i % 3 else D["pipe_d"],
            D["pipe_d"], D["pipe_in"], D["pipe_in"], D["pipe_in"]]
    revolve_y(mb, prof, n, cols, cz=1.2)
    for s in (-1, 1):
        for y in (-1.3, 0.6):
            prof2 = [(s * 0.55, 0), (s * 1.0, 0), (s * 0.55, 0.32)]
            pts = F.ccw([(p[0], p[1]) for p in prof2])
            F.ext_y(mb, pts, [y - 0.15, y + 0.15], lambda e, s_: D["pal_d"], cap0=D["pal"], cap1=D["pal"])
    # spray marking
    a0, a1 = math.radians(60), math.radians(80)
    r = 1.106
    mb.face([(r * math.cos(a0), -1.2, 1.2 + r * math.sin(a0)), (r * math.cos(a0), 0.2, 1.2 + r * math.sin(a0)),
             (r * math.cos(a1), 0.2, 1.2 + r * math.sin(a1)), (r * math.cos(a1), -1.2, 1.2 + r * math.sin(a1))], "#2A5FA8",
            hint=(math.cos(1.22), 0, math.sin(1.22)))


def site_pallet(mb):
    # 3 x 3 x 1.6: ahsap palet uzerinde streç bantli tugla yigini
    j = J(405)
    for x in (-1.2, 0.0, 1.2):  # bottom boards
        b2(mb, x - 0.3 if abs(x) < 1 else (x - 0.3 if x > 0 else -1.5), x + 0.3 if abs(x) < 1 else (1.5 if x > 0 else x + 0.3),
           -1.5, 1.5, 0, 0.05, D["pal_d"], top=D["pal"])
    for x in (-1.32, 0.0, 1.32):
        for y in (-1.32, 0.0, 1.32):
            b2(mb, x - 0.17, x + 0.17, y - 0.17, y + 0.17, 0.05, 0.2, D["pal_d"], top=D["pal"])
    for k in range(7):
        y0 = -1.5 + k * 3.0 / 7
        b2(mb, -1.5, 1.5, y0 + 0.03, y0 + 3.0 / 7 - 0.03, 0.2, 0.26, D["pal"], top=D["pal"] if k % 2 else D["wood_l"])
    X = 1.4
    z0, z1 = 0.26, 1.555
    b2(mb, -X, X, -X, X, z0, z1, D["sbrick_dd"], top=D["sbrick_dd"], skip=("-z",))
    cols = [D["sbrick"], D["sbrick_d"], D["sbrick"], D["sbrick"]]
    nc = 6
    ch = (z1 - z0) / nc
    for (nx, ny), (tx, ty) in (((1, 0), (0, 1)), ((-1, 0), (0, -1)), ((0, 1), (-1, 0)), ((0, -1), (1, 0))):
        for c in range(nc):
            zb = z0 + c * ch
            off = 0.0 if c % 2 == 0 else 0.23
            u = -X + off - (0.46 if off else 0)
            while u < X:
                ua, ub = max(-X, u + 0.015), min(X, u + 0.46 - 0.015)
                if ub - ua > 0.05:
                    col = cols[int(j(0, 3.99))]
                    d = X + 0.01
                    pts = [(nx * d + tx * ua, ny * d + ty * ua, zb + 0.015), (nx * d + tx * ub, ny * d + ty * ub, zb + 0.015),
                           (nx * d + tx * ub, ny * d + ty * ub, zb + ch - 0.015), (nx * d + tx * ua, ny * d + ty * ua, zb + ch - 0.015)]
                    mb.face(pts, col, hint=(nx, ny, 0))
                u += 0.46
    for r in range(6):  # top course
        y0 = -X + r * 2 * X / 6
        for c in range(3):
            x0 = -X + c * 2 * X / 3
            flat(mb, [(x0 + 0.02, y0 + 0.02), (x0 + 2 * X / 3 - 0.02, y0 + 0.02), (x0 + 2 * X / 3 - 0.02, y0 + 2 * X / 6 - 0.02),
                      (x0 + 0.02, y0 + 2 * X / 6 - 0.02)], z1 + 0.008, cols[int(j(0, 3.99))])
    # film wrap bands, straps and card corners
    for (za, zb) in ((0.3, 0.62), (0.66, 0.8)):
        b2(mb, -X - 0.02, X + 0.02, -X - 0.02, X + 0.02, za, zb, D["film"], skip=("+z", "-z"))
    for v in (-0.7, 0.7):
        b2(mb, -X - 0.03, X + 0.03, v - 0.03, v + 0.03, 0.21, z1 + 0.035, D["strap"], skip=("-z",))
        b2(mb, v - 0.03, v + 0.03, -X - 0.035, X + 0.035, 0.21, z1 + 0.045, D["strap"], skip=("-z",))
    for sx in (-1, 1):
        for sy in (-1, 1):
            for (x0, x1, y0, y1) in ((sx * X, sx * (X + 0.04), sy * (X - 0.12), sy * (X + 0.04)),
                                     (sx * (X - 0.12), sx * X, sy * X, sy * (X + 0.04))):  # two legs of the angle, butted
                b2(mb, min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), 0.26, z1 + 0.01, D["card"])


def lattice(mb, cx, cy, h, z0, z1, npan, chord, brace, col):
    """F.lattice without shared faces: in each panel face the two crossing braces differ in width, and the ring ties
    (a third width) butt into each other at the corners instead of overlapping."""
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
            beam(mb, (a[0], a[1], za), (b[0], b[1], zb), brace, col)
            beam(mb, (b[0], b[1], za), (a[0], a[1], zb), brace * 0.8, col)
    tie = brace * 0.9
    for z in zs[1:-1]:
        for f in range(4):
            a = cs[f]
            b = cs[(f + 1) % 4]
            ux, uy = (b[0] - a[0]) / (2 * h), (b[1] - a[1]) / (2 * h)
            beam(mb, (a[0] + ux * tie / 2, a[1] + uy * tie / 2, z), (b[0] - ux * tie / 2, b[1] - uy * tie / 2, z), tie, col)


def site_crane(mb):
    # 24 x 24 x 60: kule vinc; sari kafes kule, capraz (45 derece) bom ve karsi bom, karsi agirlik, kabin, araba ve kanca
    C = D["cy"]
    b2(mb, -3, 3, -3, 3, 0, 1.0, D["jc"], top=D["jc_l"], skip=("-z",))
    for sx in (-1, 1):
        for sy in (-1, 1):
            b2(mb, sx * 1.6 - 0.5, sx * 1.6 + 0.5, sy * 1.6 - 0.5, sy * 1.6 + 0.5, 1.0, 1.6, D["jc_d"], skip=("-z",))
    lattice(mb, 0, 0, 1.0, 1.0, 50.0, 16, 0.24, 0.1, C)
    b2(mb, -1.3, 1.3, -1.3, 1.3, 50.0, 50.9, D["steel_dd"], top=D["steel_d"])
    R = Xf(mb, math.pi / 4)
    Lj, Lc = 23.0, 9.2
    # tower head (A-frame) to the apex
    for sx in (-1, 1):
        for sy in (-1, 1):  # legs from opposite corners meet in one plane at the apex: one of each pair a little slimmer
            beam(R, (sx * 0.9, sy * 0.9, 50.9), (0, 0, 59.6), 0.22 if sx > 0 else 0.2, C)
    cyl(R, 0, 0, 59.4, 60.0, 0.35, 0.2, 6, C)
    b2(R, -0.7, 0.7, -0.7, 0.7, 55.0, 55.2, C)
    # jib: triangular lattice along +x
    zb, zt, hw = 51.0, 52.8, 0.8
    for y in (-hw, hw):
        b2(R, 1.0, Lj, y - 0.09, y + 0.09, zb, zb + 0.18, C)
    b2(R, 1.0, Lj, -0.09, 0.09, zt - 0.18, zt, C)
    xs = [1.0 + k * (Lj - 1.0) / 10 for k in range(11)]
    for i in range(10):
        xa, xb = xs[i], xs[i + 1]
        for y in (-hw, hw):
            beam(R, (xa, y, zb + 0.09), (xb, 0, zt - 0.09), 0.08, C)
        beam(R, (xb, -hw, zb + 0.09), (xb, hw, zb + 0.09), 0.08, C)
    beam(R, (Lj, -hw, zb + 0.09), (Lj, 0, zt - 0.09), 0.07, C)  # end frame: neither as wide as the last cross tie
    beam(R, (Lj, hw, zb + 0.09), (Lj, 0, zt - 0.09), 0.064, C)
    # counter-jib: flat frame, walkway, counterweights, winch
    for y in (-1.0, 1.0):
        b2(R, -Lc, -1.0, y - 0.12, y + 0.12, 50.9, 51.5, C)
    b2(R, -Lc + 0.2, -1.0, -0.8, 0.8, 51.0, 51.06, D["steel_d"])
    for k in range(4):
        x0 = -Lc + 0.1 + k * 0.75
        b2(R, x0, x0 + 0.7, -1.3, 1.3, 48.4, 51.0, D["jc"], top=D["jc_l"])
    b2(R, -5.0, -3.0, -0.7, 0.7, 51.06, 52.2, D["steel_d"], top=D["steel_l"])
    F.loftX(R, [(-4.8, 0.4), (-3.2, 0.4)], 0, 52.6, 8, lambda i, k: D["steel_dd"], cap0=D["cr"], cap1=D["cr"]) if False else None
    # pendants
    def pendant(p1, w, t0):
        p0 = (p1[0] * t0, p1[1] * t0, 59.6 + (p1[2] - 59.6) * t0)  # start a little way down the cable from the apex
        beam(R, p0, p1, w, D["steel_dd"])
    for y in (-hw, hw):  # pendant pairs leave the apex together: different gauges, and their end caps staggered
        pendant((Lj * 0.62, y * 0.2, zt), 0.06 if y < 0 else 0.05, 0.0 if y < 0 else 0.006)
        pendant((-Lc + 0.4, y, 51.5), 0.06 if y < 0 else 0.05, 0.0 if y < 0 else 0.008)
    # cab on the side of the slewing ring
    b2(R, 1.0, 2.8, -2.4, -1.0, 49.2, 51.0, D["white"], top=D["steel_l"])
    b2(R, 2.8, 2.82, -2.3, -1.1, 49.6, 50.8, D["glass"])
    b2(R, 1.2, 2.7, -2.42, -2.4, 49.8, 50.8, D["glass"])
    # trolley, cables and hook
    xt = Lj * 0.55
    b2(R, xt - 0.6, xt + 0.6, -0.9, 0.9, 50.6, 51.0, D["steel_dd"], top=D["steel_d"])
    for y in (-0.25, 0.25):
        beam(R, (xt, y, 50.6), (xt, y * 0.6, 35.0), 0.04, D["steel_dd"])
    b2(R, xt - 0.35, xt + 0.35, -0.35, 0.35, 34.0, 35.0, C)
    b2(R, xt - 0.36, xt + 0.36, -0.36, 0.36, 34.4, 34.6, D["hz_k"], skip=("+z", "-z"))
    beam(R, (xt, 0, 34.0), (xt, 0, 33.4), 0.1, D["steel_dd"])
    beam(R, (xt, 0, 33.4), (xt + 0.3, 0, 33.1), 0.09, D["steel_dd"])  # hook bends: alternate gauges
    beam(R, (xt + 0.3, 0, 33.1), (xt + 0.35, 0, 33.5), 0.1, D["steel_dd"])
    # ladder inside the mast and a sign
    for y in (-0.25, 0.25):
        b2(mb, 0.86, 0.9, y - 0.02, y + 0.02, 1.0, 50.0, D["steel_dd"])
    b2(R, -Lc + 0.1, -Lc + 3.0, -1.32, -1.3, 49.0, 50.5, D["cr"])


def site_scaffold(mb):
    # 20 x 6 x 20: yarim kalmis betonarme bina iskeleti; on (-Y) yuzde yesil fileli is iskelesi, tepede filizli demirler
    j = J(407)
    levels = [0.0, 4.2, 8.4, 12.6, 16.8]
    colx = [-9.4, -4.7, 0.0, 4.7, 9.4]
    coly = [-0.9, 2.7]
    for li, z in enumerate(levels):
        if li == 0:
            b2(mb, -9.8, 9.8, -1.2, 3.0, 0, 0.3, D["slab_d"], top=D["slab"], skip=("-z",))
        elif li < 4:
            b2(mb, -9.8, 9.8, -1.2, 3.0, z, z + 0.3, D["slab_d"], top=D["slab"])
        else:
            b2(mb, -9.8, 1.2, -1.2, 3.0, z, z + 0.3, D["slab_d"], top=D["slab"])
            for k in range(6):  # formwork deck being built
                x0 = 1.2 + k * 1.4
                if k < 3:
                    b2(mb, x0 + 0.03, x0 + 1.37, -1.2, 3.0, z + 0.2, z + 0.3, D["pal_d"], top=D["ply"])
            for x in (2.0, 3.5, 5.0, 6.5):
                for y in (-0.6, 1.0, 2.5):
                    b2(mb, x - 0.05, x + 0.05, y - 0.05, y + 0.05, 12.9, 16.98, D["pal_d"])
    for li in range(4):
        z0 = levels[li] + 0.3
        z1 = levels[li + 1]
        for x in colx:
            for y in coly:
                b2(mb, x - 0.22, x + 0.22, y - 0.22, y + 0.22, z0, z1, D["colc"])
    for x in colx[:3]:  # top storey: column formwork, rebar elsewhere
        for y in coly:
            b2(mb, x - 0.3, x + 0.3, y - 0.3, y + 0.3, 17.1, 20.0, D["pal_d"], top=D["ply"])
    for x in colx[3:]:
        for y in coly:
            for dx in (-0.12, 0.12):
                for dy in (-0.12, 0.12):
                    j(0, 0.4)  # (these bars were buried in the storey's columns; dropped, the random stream kept)
    for x in (-9.0, -6.0, -3.0, 0.5):  # starter bars on the top slab
        for y in (-0.6, 2.4):
            b2(mb, x - 0.02, x + 0.02, y - 0.02, y + 0.02, 17.1, 18.4, D["rebar"])
    # brick infill on the lower floors (back and part of the front)
    for li in range(2):
        z0, z1 = levels[li] + 0.3, levels[li + 1]
        for k in range(4):
            x0, x1 = colx[k] + 0.22, colx[k + 1] - 0.22
            b2(mb, x0, x1, 2.6, 2.84, z0, z1 if li == 0 or k < 2 else z0 + 1.6, D["sbrick"], top=D["sbrick_d"])
            if li == 0 and k in (0, 3):
                b2(mb, x0, x1, -1.02, -0.78, z0, z1 if k == 0 else z0 + 2.0, D["sbrick"], top=D["sbrick_d"])
                if k == 0:
                    b2(mb, (x0 + x1) / 2 - 0.8, (x0 + x1) / 2 + 0.8, -1.04, -0.76, z0 + 1.0, z0 + 2.4, D["glass"])
    # scaffold: standards, ledgers, transoms, boards, bracing, netting
    T = D["mesh"]
    sx = [-10.0 + 2.5 * k for k in range(9)]
    sy = (-2.95, -1.55)
    for x in sx:
        for y in sy:
            b2(mb, x - 0.03, x + 0.03, y - 0.03, y + 0.03, 0.03, 18.95, T)  # stands on its base plate, tops out over the last ledger
            b2(mb, x - 0.08, x + 0.08, y - 0.08, y + 0.08, 0, 0.03, D["steel_dd"])
    lifts = [2.1 * k for k in range(1, 10)]
    for z in lifts:
        for y in sy:
            b2(mb, -10.0, 10.0, y - 0.025, y + 0.025, z - 0.05, z, T)
        if z < 18.0:
            for x in sx:
                b2(mb, x - 0.025, x + 0.025, -3.0, -1.0, z - 0.1, z - 0.05, T)
            for k in range(8):
                x0 = sx[k]
                b2(mb, x0 + 0.04, x0 + 2.46, -2.9, -1.6, z, z + 0.05, D["pal_d"], top=D["ply"])
                b2(mb, x0 + 0.04, x0 + 2.46, -2.98, -2.95, z + 0.05, z + 0.2, D["ply"])
        for y in sy:
            b2(mb, -10.0, 10.0, y - 0.02, y + 0.02, z + 0.5, z + 0.54, T) if y < -2 else None
            b2(mb, -10.0, 10.0, y - 0.02, y + 0.02, z + 1.0, z + 1.04, T) if y < -2 else None
    for k in range(4):  # the upper brace of a chevron sits 5 mm further out so the two don't share faces where they meet
        x0 = sx[2 * k]
        beam(mb, (x0, -2.98, 0.1), (x0 + 5.0, -2.98, 8.4), 0.05, T)
        beam(mb, (x0 + 5.0, -2.985, 8.4), (x0, -2.985, 16.8), 0.05, T)
    # green netting panels on the outer face
    for (x0, x1, z0, z1) in ((-10.0, 2.5, 8.4, 18.9), (2.5, 10.0, 12.6, 18.9), (-10.0, -5.0, 2.1, 8.4), (5.0, 10.0, 4.2, 8.4)):
        b2(mb, x0, x1, -3.02, -3.0, z0, z1, D["net"])
        x = x0 + 1.25
        while x < x1 - 0.5:  # seams and hems lie on the net's outer face
            b2(mb, x - 0.03, x + 0.03, -3.03, -3.02, z0, z1, D["net_d"], skip=("+y",))
            x += 2.5
        for z in (z0 + 0.1, z1 - 0.1):
            b2(mb, x0, x1, -3.035, -3.02, z - 0.04, z + 0.04, D["net_d"], skip=("+y",))
    # material hoist mast at the +X end
    for (x, y) in ((9.7, -0.2), (9.7, 0.6)):
        b2(mb, x - 0.05, x + 0.05, y - 0.05, y + 0.05, 0.3, 19.5, D["cy"], skip=("-z",))
    b2(mb, 9.4, 10.0, -0.4, 0.8, 0.3, 1.6, D["cy"])


PARTS = [
    ("DerbyFarmFloor", farm_floor, (130.0, 98.0, 1.0)),
    ("DerbyFarmFence", farm_fence, (1.2, 7.5, 2.2)),
    ("DerbyFarmBale", farm_bale, (2.0, 2.0, 1.6)),
    ("DerbyFarmStand", farm_stand, (28.0, 10.0, 8.0)),
    ("DerbyFarmLight", farm_light, (3.0, 3.0, 18.0)),
    ("DerbyFarmFlag", farm_flag, (0.8, 0.2, 5.0)),
    ("DerbyFarmBarn", farm_barn, (20.0, 14.0, 12.0)),
    ("DerbyFarmSilo", farm_silo, (6.0, 6.0, 16.0)),
    ("DerbyFarmTractor", farm_tractor, (3.0, 5.0, 3.0)),
    ("DerbyDockFloor", dock_floor, (130.0, 98.0, 1.0)),
    ("DerbyDockWall", dock_wall, (1.2, 7.5, 2.2)),
    ("DerbyDockStand", dock_stand, (28.0, 10.0, 8.0)),
    ("DerbyDockLight", dock_light, (3.0, 3.0, 18.0)),
    ("DerbyDockFlag", dock_flag, (0.8, 0.2, 5.0)),
    ("DerbyDockCrane", dock_crane, (20.0, 10.0, 30.0)),
    ("DerbyDockShip", dock_ship, (60.0, 14.0, 18.0)),
    ("RedLightCityFloor", city_floor, (42.0, 430.0, 1.0)),
    ("RedLightCityWall", city_wall, (1.2, 10.0, 2.4)),
    ("RedLightCityBarrier", city_barrier, (4.0, 1.2, 1.2)),
    ("RedLightCityCones", city_cones, (3.0, 3.0, 1.2)),
    ("RedLightCityBlock", city_block, (30.0, 30.0, 44.0)),
    ("RedLightCityTree", city_tree, (4.0, 4.0, 7.0)),
    ("RedLightCityLamp", city_lamp, (1.0, 3.0, 8.0)),
    ("RedLightSiteFloor", site_floor, (42.0, 430.0, 1.0)),
    ("RedLightSiteWall", site_wall, (1.2, 10.0, 2.4)),
    ("RedLightSitePipe", site_pipe, (2.4, 4.0, 2.4)),
    ("RedLightSitePallet", site_pallet, (3.0, 3.0, 1.6)),
    ("RedLightSiteCrane", site_crane, (24.0, 24.0, 60.0)),
    ("RedLightSiteScaffold", site_scaffold, (20.0, 6.0, 20.0)),
]
TRI_MAX = {"DerbyFarmFloor": 9000, "DerbyDockFloor": 9000, "RedLightCityFloor": 9000, "RedLightSiteFloor": 9000,
           "DerbyFarmFence": 2500, "DerbyDockWall": 2500, "RedLightCityWall": 2500, "RedLightSiteWall": 2500,
           "DerbyFarmStand": 7000, "DerbyDockStand": 7000, "DerbyFarmBarn": 5000, "DerbyDockCrane": 5000, "DerbyDockShip": 5000,
           "RedLightCityBlock": 9000, "RedLightSiteCrane": 9000, "RedLightSiteScaffold": 8000, "DerbyFarmSilo": 3000,
           "DerbyFarmLight": 2000, "DerbyDockLight": 3000, "DerbyFarmTractor": 2500}
OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Party", "DerbyRedLightThemes.blend")
OUT_REPORT = os.path.join(HERE, "derby_redlight_report.json")
F.CAM_DIR.update({
    "DerbyFarmFence": (-1.0, 0.7, 0.55), "DerbyDockWall": (-1.0, 0.7, 0.55), "RedLightCityWall": (-1.0, 0.7, 0.55),
    "RedLightSiteWall": (-1.0, 0.7, 0.55), "DerbyFarmStand": (0.55, -1.0, 0.6), "DerbyDockStand": (0.55, -1.0, 0.6),
    "DerbyFarmLight": (0.6, -1.0, 0.45), "DerbyDockLight": (0.6, -1.0, 0.45), "RedLightCityLamp": (1.0, -0.5, 0.45),
    "DerbyDockShip": (0.7, -1.0, 0.5), "DerbyDockCrane": (0.9, -1.0, 0.5), "RedLightSiteScaffold": (0.5, -1.0, 0.5),
    "RedLightCityFloor": (1.0, 0.25, 1.4), "RedLightSiteFloor": (1.0, 0.25, 1.4), "DerbyFarmBarn": (1.0, -0.8, 0.55),
    "RedLightCityBarrier": (0.6, -1.0, 0.7), "DerbyFarmFlag": (0.4, -1.0, 0.4), "DerbyDockFlag": (0.4, -1.0, 0.4),
    "DerbyFarmTractor": (0.9, 1.0, 0.7), "RedLightSiteCrane": (1.0, -0.55, 0.45),
})


def render_close(objs, keys, out_dir):
    """Close-up of the long floors (the full render shows them as a thin strip)."""
    sc = bpy.context.scene
    cam = sc.camera
    for key, ob, dims, raw, rc in objs:
        if key not in keys:
            continue
        loc = ob.location.copy()
        ob.hide_render = False
        ob.location = (0, 0, dims[2] / 2)
        ctr = Vector((0, 0, 0.5))
        d = Vector((0.6, -0.5, 0.8)).normalized()
        cam.location = ctr + d * 200
        cam.rotation_euler = (ctr - cam.location).to_track_quat("-Z", "Y").to_euler()
        cam.data.ortho_scale = 70 if dims[1] > 200 else 140
        sc.render.filepath = os.path.join(out_dir, "close_" + key + ".png")
        bpy.ops.render.render(write_still=True)
        ob.hide_render = True
        ob.location = loc


def main():
    only = os.environ.get("DR_ONLY", "")
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        if only and key not in only.split(","):
            continue
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
        print("BUILT", key, "raw", [round(float(v), 6) for v in raw])
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    if os.environ.get("DR_OUT"):  # export elsewhere (scratch builds)
        F.OUT_FBX = os.environ["DR_OUT"]
    if not only:
        A.finish(OUT_BLEND)
    F.export_all(objs)  # DR_ONLY=<key,key> re-exports just those parts
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        err = max(abs(raw[i] - dims[i]) / dims[i] for i in range(3))
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "max_err_pct": round(100 * err, 2),
                    "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
        print("PART %-22s raw %-28s err %5.2f%% tris %5d" % (key, [round(v, 2) for v in raw], 100 * err, tris))
    if not only:
        with open(OUT_REPORT, "w", encoding="utf-8") as f:
            json.dump({"count": len(objs), "parts": rep}, f, indent=1)
        print("REPORT_WRITTEN", OUT_REPORT)
    if os.environ.get("DR_RENDERS") == "1":
        F.OUT_REN = os.path.join(F.BASE, "ArtSource", "Renders")
        F.render_all(objs)
        cdir = os.environ.get("DR_CLOSE_DIR")
        if cdir:
            render_close(objs, ("DerbyFarmFloor", "DerbyDockFloor", "RedLightCityFloor", "RedLightSiteFloor"), cdir)


if __name__ == "__main__":
    main()
