# -*- coding: utf-8 -*-
# build_maze_number_themes.py - LABIRENT: Misir Tarlasi ve Antik Tapinak; SAYI ZEMINI: Disko ve Gol (parcalar FBX)
# Calistir: blender -b --factory-startup --python ArtSource/Party/_build/build_maze_number_themes.py
#   (MN_RENDERS=1 ile onizlemeler, MN_ONLY=Anahtar1,Anahtar2 ile sadece bazi parcalar)
# Cikti:
#   Assets/_Game/Art/Resources/Party/<Anahtar>.fbx
#   ArtSource/Party/MazeNumberThemes.blend
#   ArtSource/Party/_build/maze_number_report.json
#   ArtSource/Renders/bomb_<Anahtar>.png (+ maze_scene_*.png sahne onizlemeleri)
# Yardimcilar ve palet build_bomb_factory.py'den: renkler sehir paletinin en yakin hucresine oturur, palet degismez.
# Olculer (X, Y, Z) = Unity'de kutunun (x, z, y) boyutu; parca kutusuna birebir oturtulur.
import bpy, math, os, sys, json, random
from mathutils import Vector, Euler

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism, revolve, beam, octagon = F.b2, F.cyl, F.pprism, F.revolve, F.beam, F.octagon
shade = F.shade

# Colours picked from palette cells whose surface suits them.
K = {
    # corn field
    # Map revision (ART_BIBLE §3, colour = surface): the soil's patches on RockCliff (they snapped to WoodPlanks: wood
    # grain in the dirt), the straw on Hay (#E6C35A / #DBB85C snapped to PaintedMetal: a metallic sheen).
    "dirt": "#8C7F6B", "dirt_d": "#5B5146", "dirt_m": "#7D746A", "dirt_dd": "#3D3A37",
    "hay": "#B8A56A", "hay2": "#8E7F4C", "hay_m": "#B89966", "hay_d": "#8E7F4C", "hay_r": "#B8A56A",
    "core": ["#2F4A2B", "#335C29", "#2E5C29", "#3B5A35", "#2F6A32"],
    "stalk": ["#6FA84A", "#579940", "#8FC35A", "#5B9040", "#6EAD4D", "#4A8442", "#5C9E4D", "#78B35E"],
    "leaf": ["#3F7A3A", "#4C7A38", "#6EAD4D", "#4A8A42", "#579940", "#3A7A3A", "#5E9B4F", "#4F8F45", "#8FC35A"],
    "husk": ["#8FC35A", "#6FA84A", "#C8D88A"],
    "weed": ["#4A7838", "#6FA84A", "#579940", "#3F7A3A"],
    # temple
    "ss": "#D8D1BE", "ss2": "#BDB5A2", "ss3": "#B5AD98", "ss4": "#A89F8C", "joint": "#8C8578",
    "gl1": "#8A8270", "gl2": "#7C7F76", "sand": "#E6D3A8",
    "iron": "#3A3C41", "iron_l": "#5A5F66", "flame": "#FF731A", "flame_y": "#FAD940",
    "clay": "#C46A45", "clay_d": "#9C4F32", "navy": "#1E2E52", "cream": "#EBDDBE",
    "basalt": "#45454A", "basalt_d": "#2C2E33", "basalt_l": "#585C54", "gold": "#D9B226",
    # disco
    "panel": "#E6E6EA", "panel2": "#D9D9D3", "frame": "#26262E", "pink": "#FF2BD6", "cyan": "#22E6FF",
    "silver": "#C9CDD2", "silver_d": "#9AA0A8", "silver_l": "#E6E6EA", "steel": "#8E949B",
    "cab": "#1F1F24", "grille": "#595961", "cone": "#2A2A2E", "rubber": "#2E2C2A",
    # raft / pond
    "plank": "#C48D55", "plank2": "#B07A45", "plank_d": "#5E4A36", "log": "#6B4A2E", "log_e": "#9E7A4C",
    "pad": ["#3F7A3A", "#4C7A38", "#579940"], "pad_l": "#6FA84A", "pad_d": "#266B33",
    "lotus": "#F0B8C0", "lotus_d": "#D64C6B",
    "frog": "#6FA84A", "frog_d": "#4C7A38", "frog_l": "#8FC35A", "belly": "#C8D88A", "eye_w": "#F2F2ED", "pupil": "#1F1F24",
    "reed": ["#4A7838", "#579940", "#6FA84A", "#3F7A3A", "#5B9040"], "cattail": "#6A4A28", "mud": "#403326",
    "rock": ["#5B5146", "#665C52", "#7D746A", "#8D8478", "#9E9C94"], "moss": "#4F7A44", "moss2": "#557A48",
}


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def pick(j, lst):
    return lst[min(len(lst) - 1, int(j(0, len(lst))))]


# ====================================================================== helpers
def tube(mb, pts, rs, n, col, rot=0.0, cap0=None, cap1=None, colfn=None):
    """Polyline tube with per-point radii (radius 0 = point)."""
    P = [Vector(p) for p in pts]
    D = (P[-1] - P[0]).normalized()
    ref = Vector((0, 0, 1)) if abs(D.z) < 0.8 else Vector((1, 0, 0))
    rings = []
    for k, p in enumerate(P):
        if k == 0:
            d = P[1] - P[0]
        elif k == len(P) - 1:
            d = P[-1] - P[-2]
        else:
            d = P[k + 1] - P[k - 1]
        d.normalize()
        a = d.cross(ref).normalized()
        b = d.cross(a).normalized()
        rings.append([p + (a * math.cos(rot + 2 * math.pi * i / n) + b * math.sin(rot + 2 * math.pi * i / n)) * rs[k] for i in range(n)])
    for k in range(len(P) - 1):
        cm = (P[k] + P[k + 1]) / 2
        for i in range(n):
            m = (i + 1) % n
            mb.face([rings[k][i], rings[k][m], rings[k + 1][m], rings[k + 1][i]], colfn(k, i) if colfn else col, away=cm)
    if cap0 and rs[0] > 1e-6:
        mb.face(rings[0], cap0, away=P[1])
    if cap1 and rs[-1] > 1e-6:
        mb.face(rings[-1], cap1, away=P[-2])


def ellipsoid(mb, c, r, nu=8, nv=6, col=None, colfn=None, rot=None, jit=None, zmin=None, open_base=False):
    """open_base: drop the faces flattened onto zmin (hidden underside; neighbours resting on the same ground overlap there)."""
    c = Vector(c)
    R = Euler(rot).to_matrix() if rot else None
    grid = []
    for i in range(nv + 1):
        ph = -math.pi / 2 + math.pi * i / nv
        row = []
        for k in range(nu):
            th = 2 * math.pi * k / nu
            p = Vector((r[0] * math.cos(ph) * math.cos(th), r[1] * math.cos(ph) * math.sin(th), r[2] * math.sin(ph)))
            if jit:
                p *= jit(i, 0 if i in (0, nv) else k)
            if R:
                p = R @ p
            p = c + p
            if zmin is not None and p.z < zmin:
                p.z = zmin
            row.append(p)
        grid.append(row)
    for i in range(nv):
        for k in range(nu):
            m = (k + 1) % nu
            q = [grid[i][k], grid[i][m], grid[i + 1][m], grid[i + 1][k]]
            fc = colfn(i, k, q) if colfn else col  # always drawn so seeded colour pickers stay in step
            if open_base and zmin is not None and all(p.z <= zmin + 1e-6 for p in q):
                continue
            mb.face(q, fc, away=c)


def eloft(mb, rings, n, colfn, cap_top=None, cap_bot=None):
    """Loft of horizontal ellipses: rings = [(cx, cy, z, rx, ry)]."""
    R = [[(cx + rx * math.cos(2 * math.pi * i / n), cy + ry * math.sin(2 * math.pi * i / n), z) for i in range(n)]
         for (cx, cy, z, rx, ry) in rings]
    for k in range(len(R) - 1):
        a = rings[k]
        b = rings[k + 1]
        cm = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2)
        for i in range(n):
            m = (i + 1) % n
            mb.face([R[k][i], R[k][m], R[k + 1][m], R[k + 1][i]], colfn(k, i), away=cm)
    if cap_top:
        mb.face(R[-1], cap_top, hint=(0, 0, 1))
    if cap_bot:
        mb.face(R[0], cap_bot, hint=(0, 0, -1))


def revolve2(mb, prof, n, colfn, cx=0.0, cy=0.0, rot=0.0):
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
            mb.face(pts, colfn(k, i), hint=(math.cos(tm) * dz, math.sin(tm) * dz, -dr))


def fan(mb, c, pts, z, col, lim=133.0):
    """Flat top-only patch (star-shaped polygon) as a triangle fan: safe for concave outlines."""
    pts = [(max(-lim, min(lim, x)), max(-lim, min(lim, y))) for x, y in pts]
    n = len(pts)
    for i in range(n):
        a = pts[i]
        b = pts[(i + 1) % n]
        mb.face([(c[0], c[1], z), (a[0], a[1], z), (b[0], b[1], z)], col, hint=(0, 0, 1))


def blob(j, cx, cy, r, n, rough=0.3, sx=1.0, sy=1.0, rot=0.0):
    return [(cx + sx * r * (1 + j(-rough, rough)) * math.cos(rot + 2 * math.pi * i / n),
             cy + sy * r * (1 + j(-rough, rough)) * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]


def _clip_area(A_, B_):
    """Overlap area of two convex 2D polygons (Sutherland-Hodgman)."""
    out = _clip_poly(A_, B_)
    n = len(out)
    if n < 3:
        return 0.0
    return 0.5 * abs(sum(out[i][0] * out[(i + 1) % n][1] - out[(i + 1) % n][0] * out[i][1] for i in range(n)))


def _clip_poly(A_, B_):
    """Overlap polygon of two convex 2D polygons (Sutherland-Hodgman)."""
    def ccw2(P):
        a = sum(P[i][0] * P[(i + 1) % len(P)][1] - P[(i + 1) % len(P)][0] * P[i][1] for i in range(len(P)))
        return list(P) if a > 0 else list(reversed(P))
    out = ccw2(A_)
    C = ccw2(B_)
    for i in range(len(C)):
        a, b = C[i], C[(i + 1) % len(C)]
        ex, ey = b[0] - a[0], b[1] - a[1]
        inp, out = out, []
        if not inp:
            return []
        for k in range(len(inp)):
            p, q = inp[k], inp[(k + 1) % len(inp)]
            sp = ex * (p[1] - a[1]) - ey * (p[0] - a[0])
            sq = ex * (q[1] - a[1]) - ey * (q[0] - a[0])
            if sp >= 0:
                out.append(p)
            if (sp >= 0) != (sq >= 0):
                t = sp / (sp - sq)
                out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
    return out


def _leaf_clash(quads, placed, gap=0.004):
    """quads/placed: [(uz polygon, v at each vertex)]. True if an overlapping pair comes closer than gap in v."""
    def vat(P, V, pt):  # v of the planar quad at (u, z), from its first triangle
        (u0, z0), (u1, z1), (u2, z2) = P[0], P[1], P[2]
        d = (u1 - u0) * (z2 - z0) - (u2 - u0) * (z1 - z0)
        if abs(d) < 1e-12:
            return sum(V) / len(V)
        a = ((pt[0] - u0) * (z2 - z0) - (u2 - u0) * (pt[1] - z0)) / d
        b = ((u1 - u0) * (pt[1] - z0) - (pt[0] - u0) * (z1 - z0)) / d
        return V[0] + a * (V[1] - V[0]) + b * (V[2] - V[0])
    for P, V in quads:
        for Q, W in placed:
            if max(p[0] for p in P) <= min(q[0] for q in Q) or max(q[0] for q in Q) <= min(p[0] for p in P):
                continue
            if max(p[1] for p in P) <= min(q[1] for q in Q) or max(q[1] for q in Q) <= min(p[1] for p in P):
                continue
            ov = _clip_poly(P, Q)
            if len(ov) < 3 or _clip_area(P, Q) < 1e-6:
                continue
            dv = [vat(P, V, o) - vat(Q, W, o) for o in ov]
            if min(abs(x) for x in dv) < gap:
                return True
    return False


class Decals:
    """Flat top-facing patches laid on a floor, in painter order (later = on top).
    Each item (a list of convex polygons) is lifted one step above every earlier item it really overlaps,
    so no two overlapping patches share a plane (4 mm apart, no z-fighting). The highest level lands exactly on z_top
    (keeps the part's bounding box); returns the z of the lowest level so the base can sit a step below it."""

    def __init__(self, cell=4.0):
        self.items = []
        self.cell = cell

    def add(self, polys, col):
        self.items.append(([[(p[0], p[1]) for p in q] for q in polys], col))

    def fan(self, c, pts, col, lim=133.0):
        pts = [(max(-lim, min(lim, x)), max(-lim, min(lim, y))) for x, y in pts]
        self.add([[c, pts[i], pts[(i + 1) % len(pts)]] for i in range(len(pts))], col)

    def levels(self):
        grid = {}
        lv = []
        for idx, (polys, _c) in enumerate(self.items):
            lvl = 0
            for q in polys:
                seen = set()  # pieces already tested against this polygon (it may span several grid cells)
                xs, ys = [p[0] for p in q], [p[1] for p in q]
                bb = (min(xs), max(xs), min(ys), max(ys))
                cells = [(gx, gy) for gx in range(int(math.floor(bb[0] / self.cell)), int(math.floor(bb[1] / self.cell)) + 1)
                         for gy in range(int(math.floor(bb[2] / self.cell)), int(math.floor(bb[3] / self.cell)) + 1)]
                for ce in cells:
                    for (o, ob, oq) in grid.get(ce, ()):
                        if (o, id(oq)) in seen or lv[o] + 1 <= lvl:
                            continue
                        seen.add((o, id(oq)))
                        if ob[0] < bb[1] and bb[0] < ob[1] and ob[2] < bb[3] and bb[2] < ob[3] and _clip_area(q, oq) > 1e-7:
                            lvl = lv[o] + 1
            lv.append(lvl)
            for q in polys:
                xs, ys = [p[0] for p in q], [p[1] for p in q]
                bb = (min(xs), max(xs), min(ys), max(ys))
                for gx in range(int(math.floor(bb[0] / self.cell)), int(math.floor(bb[1] / self.cell)) + 1):
                    for gy in range(int(math.floor(bb[2] / self.cell)), int(math.floor(bb[3] / self.cell)) + 1):
                        grid.setdefault((gx, gy), []).append((idx, bb, q))
        return lv

    def emit(self, mb, z_top, step=0.004):
        lv = self.levels()
        top = max(lv) if lv else 0
        for (polys, col), l in zip(self.items, lv):
            z = z_top - (top - l) * step
            for q in polys:
                mb.face([(p[0], p[1], z) for p in q], col, hint=(0, 0, 1))
        print("DECALS", len(self.items), "levels", top + 1)
        return z_top - top * step


class Side:
    """Local frame on an axis-aligned vertical face: u along the face, v out of it, z up."""

    def __init__(self, O, N, U):
        self.O, self.N, self.U = O, N, U

    def p(self, u, v, z):
        return (self.O[0] + self.N[0] * v + self.U[0] * u, self.O[1] + self.N[1] * v + self.U[1] * u, z)

    def box(self, mb, u0, u1, v0, v1, z0, z1, col, top=None, skip_in=True, skip=()):
        a = self.p(u0, v0, z0)
        b = self.p(u1, v1, z1)
        sk = list(skip)
        if skip_in:
            sk.append({(1, 0): "-x", (-1, 0): "+x", (0, 1): "-y", (0, -1): "+y"}[tuple(self.N)])
        b2(mb, min(a[0], b[0]), max(a[0], b[0]), min(a[1], b[1]), max(a[1], b[1]), z0, z1, col, top=top, skip=tuple(sk))

    def quad(self, mb, u0, u1, z0, z1, v, col):
        mb.face([self.p(u0, v, z0), self.p(u1, v, z0), self.p(u1, v, z1), self.p(u0, v, z1)], col, hint=(self.N[0], self.N[1], 0))


def sides_of(half_x, half_y=None):
    half_y = half_x if half_y is None else half_y
    return [Side((half_x, 0), (1, 0), (0, 1)), Side((-half_x, 0), (-1, 0), (0, -1)),
            Side((0, half_y), (0, 1), (-1, 0)), Side((0, -half_y), (0, -1), (1, 0))]


# ====================================================================== MISIR TARLASI
def corn_side(mb, S, L, seed, core_h=12.4, vmax=0.22, nleaf=None):
    """Corn on one face of the core: background stalk strips, front stalks, drooping leaves, ears, tassels."""
    j = J(seed)
    h = L / 2
    # background: vertical strips of shadowy greens (stalks behind stalks)
    ns = max(2, int(round(L / 0.5)))
    zb = [0.3, 3.2, 6.6, 9.8, core_h]
    for i in range(ns):
        u0, u1 = -h + i * L / ns, -h + (i + 1) * L / ns
        for k in range(len(zb) - 1):
            S.quad(mb, u0, u1, zb[k], zb[k + 1], 0.0, pick(j, K["core"]))
    # front stalks
    nst = max(2, int(round(L / 0.5)))
    tops = []
    for i in range(nst):
        u = -h + (i + 0.5) * L / nst + j(-0.08, 0.08)
        c = S.p(u, 0.065, 0)
        ht = j(12.5, 13.15)
        col = pick(j, K["stalk"])
        cyl(mb, c[0], c[1], 0.3, ht, 0.085, 0.055, 5, col, rot=j(0, 1), bottom=False)
        tops.append((u, ht))
        # tassel: 3 thin spikes, leaning along the face or inward only
        for k in range(3):
            du = j(-0.25, 0.25)
            dv = -j(0.0, 0.15)
            ln = j(0.55, 0.85)
            tube(mb, [S.p(u, 0.065, ht - 0.05), S.p(u + du, 0.065 + dv, ht + ln)],
                 [0.035, 0.0], 3, pick(j, [K["hay"], K["hay2"], K["hay_m"], K["hay_r"]]), rot=j(0, 2))
    # drooping leaves lying along the face
    nleaf = nleaf or int(L * 6.5)
    placed = []
    for _ in range(nleaf):
        Ll = j(1.0, 1.9)
        u0 = j(-h + 0.15, h - 0.15)
        z0 = j(0.9, 12.2)
        du = 1 if j(0, 1) < 0.5 else -1
        if not (-h + 0.05 <= u0 + du * Ll <= h - 0.05):
            du = -du
        if not (-h + 0.05 <= u0 + du * Ll <= h - 0.05):
            Ll = max(0.5, min(h - 0.05 - u0, u0 + h - 0.05))
        s = j(0.85, 1.0) * vmax / 0.22
        ws = [0.07, 0.22, 0.17, 0.0]
        col = pick(j, K["leaf"])

        def leaf_quads(s):
            sp = [(u0, 0.14 * s, z0), (u0 + du * 0.35 * Ll, 0.19 * s, z0 + 0.24 * Ll),
                  (u0 + du * 0.7 * Ll, 0.215 * s, z0 + 0.13 * Ll), (u0 + du * Ll, 0.22 * s, z0 - 0.3 * Ll)]
            Lq, Rq = [], []
            for k in range(4):
                a = sp[max(0, k - 1)]
                b = sp[min(3, k + 1)]
                du_, dz_ = b[0] - a[0], b[2] - a[2]
                ln = math.hypot(du_, dz_) or 1
                pu, pz = -dz_ / ln, du_ / ln
                w = ws[k] / 2
                Lq.append((sp[k][0] + pu * w, sp[k][1], sp[k][2] + pz * w))
                Rq.append((sp[k][0] - pu * w, sp[k][1], sp[k][2] - pz * w))
            quads = [([(p[0], p[2]) for p in (Lq[k], Rq[k], Rq[k + 1], Lq[k + 1])], [p[1] for p in (Lq[k], Rq[k], Rq[k + 1], Lq[k + 1])])
                     for k in range(3)]
            return Lq, Rq, quads
        # depth: the drawn one if it clears the leaves already on this face, else the nearest that does (no coplanar leaves)
        smax, smin = vmax / 0.22, 0.6 * vmax / 0.22
        for t in range(40):
            sc = s + (0.012 * ((t + 1) // 2) * (1 if t % 2 else -1) if t else 0.0)
            if not (smin <= sc <= smax):
                continue
            Lq, Rq, quads = leaf_quads(sc)
            if not _leaf_clash(quads, placed):
                break
        else:
            Lq, Rq, quads = leaf_quads(s)
        placed.extend(quads)
        L_ = [S.p(*p) for p in Lq]
        R_ = [S.p(*p) for p in Rq]
        for k in range(3):
            mb.face([L_[k], R_[k], R_[k + 1], L_[k + 1]], col, hint=(S.N[0], S.N[1], 0))
    # ears of corn on some stalks, wrapped in husks
    for _ in range(max(2, int(L * 0.6))):
        u, _ht = tops[int(j(0, len(tops) - 0.01))]
        z = j(3.5, 9.0)
        du = j(-0.18, 0.18)
        p0 = Vector(S.p(u, 0.10, z))
        p1 = Vector(S.p(u + du, 0.125, z + 0.72))
        tube(mb, [p0, p0 + (p1 - p0) * 0.15, p0 + (p1 - p0) * 0.75, p1], [0.035, 0.07, 0.06, 0.0], 5,
             pick(j, [K["hay"], K["hay2"]]), rot=j(0, 1))
        hc = pick(j, K["husk"])
        for sgn in (-1, 1):  # husk leaves hugging the ear
            q0 = Vector(S.p(u + sgn * 0.05, 0.13, z - 0.05))
            q1 = Vector(S.p(u + du * 0.5 + sgn * 0.075, 0.145, z + 0.35))
            q2 = Vector(S.p(u + du * 0.9 + sgn * 0.02, 0.15, z + 0.62))
            mb.face([q0, q1, q2], hc, hint=(S.N[0], S.N[1], 0))
        tube(mb, [p1 - (p1 - p0) * 0.05, p1 + (p1 - p0).normalized() * 0.18], [0.02, 0.0], 3, K["hay_d"])
    return tops


def corn_wall(mb):
    # 1 x 8 x 14: dev misir duvari; ince toprak taban, yogun saplar, sarkan yapraklar, kocanlar, puskuller
    b2(mb, -0.5, 0.5, -4, 4, 0, 0.3, K["dirt_d"], top=K["dirt_m"])
    b2(mb, -0.28, 0.28, -4, 4, 0.3, 12.4, K["core"][0], top=K["core"][1], skip=("+x", "-x", "-z"))
    for s, S in enumerate(sides_of(0.28)[:2]):
        corn_side(mb, S, 8.0, 100 + s)
    j = J(7)
    for i in range(10):  # a middle row poking out of the top
        y = -3.6 + i * 0.8 + j(-0.1, 0.1)
        ht = j(12.8, 13.3)
        cyl(mb, j(-0.08, 0.08), y, 12.2, ht, 0.08, 0.055, 5, pick(j, K["stalk"]), rot=j(0, 1), bottom=False)
        for k in range(3):
            dx, dy = j(-0.15, 0.15), j(-0.25, 0.25)
            tube(mb, [(0, y, ht - 0.05), (dx, y + dy, ht + 0.68)], [0.035, 0.0], 3,
                 pick(j, [K["hay"], K["hay2"], K["hay_m"]]), rot=j(0, 2))


def corn_block(mb):
    # 7 x 7 x 14: dort yani ayni misir blogu
    b2(mb, -3.5, 3.5, -3.5, 3.5, 0, 0.3, K["dirt_d"], top=K["dirt_m"])
    b2(mb, -3.28, 3.28, -3.28, 3.28, 0.3, 12.4, K["core"][0], top=K["core"][1], skip=("+x", "-x", "+y", "-y", "-z"))
    for s, S in enumerate(sides_of(3.28)):
        corn_side(mb, S, 6.56, 200 + s, nleaf=36)
    j = J(9)
    for (x, y) in ((3.33, 3.33), (-3.33, 3.33), (3.33, -3.33), (-3.33, -3.33)):
        cyl(mb, x, y, 0.3, j(12.6, 13.1), 0.09, 0.06, 5, pick(j, K["stalk"]), bottom=False)
    for i in range(16):  # crowns above the top
        x, y = j(-2.6, 2.6), j(-2.6, 2.6)
        ht = j(12.8, 13.3)
        cyl(mb, x, y, 12.2, ht, 0.08, 0.055, 5, pick(j, K["stalk"]), rot=j(0, 1), bottom=False)
        for k in range(3):
            dx, dy = j(-0.25, 0.25), j(-0.25, 0.25)
            tube(mb, [(x, y, ht - 0.05), (x + dx, y + dy, ht + 0.68)], [0.035, 0.0], 3,
                 pick(j, [K["hay"], K["hay2"], K["hay_m"]]), rot=j(0, 2))


def scatter(j, n, half, rmin, rmax, avoid, tries=40):
    """Non-overlapping circles inside the square (and away from previously placed ones of the same layer)."""
    out = []
    for _ in range(n):
        for _t in range(tries):
            r = j(rmin, rmax)
            x, y = j(-half + r, half - r), j(-half + r, half - r)
            if all((x - a) ** 2 + (y - b) ** 2 > (r + c + 0.3) ** 2 for a, b, c in out + avoid):
                out.append((x, y, r))
                break
    return out


def corn_floor(mb):
    # 266 x 266 x 1: tarla zemini; toprak, koyu lekeler, iz cukurlari, saman tutamlari, yabani ot
    # Lekeler/izler/saman/otlar Decals ile katmanlanir: ust uste binen her yama bir oncekinden 4 mm yukarida.
    H = 133.0
    D = Decals()
    j = J(31)
    for (x, y, r) in scatter(j, 70, H, 3, 11, []):
        D.fan((x, y), blob(j, x, y, r, 10, 0.3, rot=j(0, 1)), K["dirt_d"])
    for (x, y, r) in scatter(j, 110, H, 1.5, 6, []):
        D.fan((x, y), blob(j, x, y, r, 8, 0.3, rot=j(0, 1)), K["dirt_m"])
    # tyre ruts: pairs of wavy dark lines, along Y and along X
    for k in range(10):
        along_x = k % 2 == 1
        c0 = j(-120, 120)
        amp, ph, fq = j(2, 7), j(0, 6), j(0.02, 0.05)
        for off in (-0.95, 0.95):
            pts = []
            for i in range(28):
                t = -H + i * (2 * H) / 27
                pts.append((t, c0 + off + amp * math.sin(fq * t + ph)))
            line = []
            for i in range(27):
                (t0, s0), (t1, s1) = pts[i], pts[i + 1]
                w = 0.2
                q = [(t0, s0 - w), (t1, s1 - w), (t1, s1 + w), (t0, s0 + w)]
                if along_x:
                    q = [(a, b) for a, b in q]
                else:
                    q = [(b, a) for a, b in q]
                line.append([(max(-H, min(H, a)), max(-H, min(H, b))) for a, b in q])
            D.add(line, K["dirt_d"])
    # straw tufts: little clusters of crossed straw bits
    for (x, y, r) in scatter(j, 150, H, 0.6, 1.4, []):
        for k in range(4):
            a = j(0, math.pi)
            L = r * j(0.6, 1.0)
            c, s = math.cos(a) * L, math.sin(a) * L
            w = 0.06
            nx, ny = -math.sin(a) * w, math.cos(a) * w
            D.add([[(x - c - nx, y - s - ny), (x + c - nx, y + s - ny), (x + c + nx, y + s + ny), (x - c + nx, y - s + ny)]],
                  pick(j, [K["hay"], K["hay2"], K["hay_m"], K["hay_r"]]))
    # weeds: small green stars
    for (x, y, r) in scatter(j, 140, H, 0.3, 0.8, []):
        n = 5
        pts = []
        for i in range(2 * n):
            rr = r if i % 2 == 0 else r * 0.3
            a = math.pi * i / n + x
            pts.append((x + rr * math.cos(a), y + rr * math.sin(a)))
        D.fan((x, y), pts, pick(j, K["weed"]))
    z0 = D.emit(mb, 1.0)
    b2(mb, -H, H, -H, H, 0, min(0.97, z0 - 0.005), K["dirt_m"], top=K["dirt"])


# ====================================================================== ANTIK TAPINAK
GLYPH_KINDS = 6


def glyph(mb, S, u, z0, hh, kind, v, cols, dv_sun=0.0):
    """dv_sun > 0 lifts the sun disc of kind 4 off the bars it may cover (small glyphs: the disc does not scale with hh)."""
    c1, c2 = cols

    def r(a, b, za, zb, col=c1):
        S.quad(mb, u + a, u + b, z0 + za * hh, z0 + zb * hh, v, col)
    if kind == 0:  # eye
        r(-0.24, 0.24, 0.55, 0.68)
        r(-0.08, 0.08, 0.38, 0.55, c2)
        r(-0.03, 0.03, 0.12, 0.38)
        r(0.08, 0.24, 0.30, 0.36)
    elif kind == 1:  # looped cross
        r(-0.035, 0.035, 0.0, 0.55)
        r(-0.18, 0.18, 0.55, 0.63)
        r(-0.13, -0.06, 0.63, 0.93, c2)
        r(0.06, 0.13, 0.63, 0.93, c2)
        r(-0.13, 0.13, 0.93, 1.0, c2)
    elif kind == 2:  # water
        for k in range(3):
            o = 0.06 if k % 2 else -0.06
            r(-0.2 + o, 0.2 + o, 0.2 + k * 0.25, 0.3 + k * 0.25, c1 if k != 1 else c2)
    elif kind == 3:  # bird
        r(-0.18, 0.12, 0.35, 0.62)
        r(0.12, 0.24, 0.55, 0.72, c2)
        r(-0.28, -0.18, 0.40, 0.52)
        r(-0.06, -0.02, 0.05, 0.35)
        r(0.03, 0.07, 0.05, 0.35)
    elif kind == 4:  # sun over a bar
        pts = octagon(0, 0, 0.17, 8)
        mb.face([S.p(u + px, v + dv_sun, z0 + 0.68 * hh + py) for px, py in pts], c2, hint=(S.N[0], S.N[1], 0))
        r(-0.24, 0.24, 0.15, 0.25)
        r(-0.04, 0.04, 0.25, 0.42)
    else:  # reed
        r(-0.03, 0.03, 0.0, 0.75)
        r(-0.1, 0.1, 0.75, 1.0, c2)
        r(-0.12, -0.04, 0.3, 0.38)


def torch(mb, S, u, z):
    """Wall torch: plate, arm, cup and a two-tone flame; reaches 0.26 m out of the face."""
    S.box(mb, u - 0.12, u + 0.12, 0, 0.035, z - 0.4, z + 0.25, K["iron"])
    S.box(mb, u - 0.16, u + 0.16, 0, 0.045, z - 0.45, z - 0.38, K["iron_l"])
    beam(mb, S.p(u, 0.03, z - 0.25), S.p(u, 0.16, z + 0.02), 0.06, K["iron"])
    c = S.p(u, 0.16, 0)
    cyl(mb, c[0], c[1], z - 0.02, z + 0.2, 0.05, 0.1, 6, K["iron"], top=K["flame"])
    cyl(mb, c[0], c[1], z + 0.2, z + 0.45, 0.095, 0.0, 6, K["flame_y"])
    cyl(mb, c[0], c[1], z + 0.28, z + 0.85, 0.075, 0.0, 5, K["flame"], rot=0.4)
    for du, dz in ((-0.05, 0.6), (0.05, 0.66)):
        p = S.p(u + du, 0.16, 0)
        cyl(mb, p[0], p[1], z + 0.25, z + dz, 0.045, 0.0, 4, K["flame"], rot=0.9)


def masonry(mb, S, L, z0, z1, j, course=0.9, blk=2.0, umin=None, umax=None):
    """Staggered sandstone blocks on a face: proud of the joint-coloured core by 2-3.5 cm."""
    umin = -L / 2 if umin is None else umin
    umax = L / 2 if umax is None else umax
    nc = max(1, int(round((z1 - z0) / course)))
    ch = (z1 - z0) / nc
    g = 0.035
    for r in range(nc):
        za, zb = z0 + r * ch + g / 2, z0 + (r + 1) * ch - g / 2
        u = umin
        first = True
        while u < umax - 1e-6:
            ln = blk / 2 if (first and r % 2 == 1) else blk * j(0.85, 1.15)
            ub = min(umax, u + ln)
            if umax - ub < 0.4:
                ub = umax
            col = pick(j, [K["ss"], K["ss"], K["ss"], K["ss2"], K["ss2"], K["ss3"]])
            S.box(mb, u + (g / 2 if u > umin + 1e-6 else 0), ub - (g / 2 if ub < umax - 1e-6 else 0), 0, j(0.02, 0.035), za, zb, col)
            u = ub
            first = False


def temple_wall(mb):
    # 1 x 8 x 14: kumtasi duvar; kaide, sirali taslar, 2/3 yukseklikte oyma bant, korniş, iki yuzde mesale
    j = J(41)
    b2(mb, -0.24, 0.24, -4, 4, 0.6, 12.6, K["joint"], skip=("-z", "+z"))
    b2(mb, -0.34, 0.34, -4, 4, 0, 0.32, K["ss4"], top=K["ss3"])
    b2(mb, -0.29, 0.29, -4, 4, 0.32, 0.6, K["ss3"], top=K["ss2"])
    for s, S in enumerate(sides_of(0.24)[:2]):
        masonry(mb, S, 8.0, 0.6, 8.8, j)
        masonry(mb, S, 8.0, 9.9, 12.6, j)
        # carved band
        S.box(mb, -4, 4, 0, 0.05, 8.8, 9.9, K["ss3"], top=K["ss2"], skip=("-z",))
        S.box(mb, -4, 4, 0.05, 0.065, 8.8, 8.88, K["ss2"])
        S.box(mb, -4, 4, 0.05, 0.065, 9.82, 9.9, K["ss2"], top=K["ss"])
        for i in range(10):
            u = -3.6 + i * 0.8
            glyph(mb, S, u, 8.97, 0.78, (i * 5 + s * 2) % GLYPH_KINDS, 0.052, (K["gl1"], K["gl2"]))
        torch(mb, S, 0.0, 4.0)
        # dentils under the cornice
        for i in range(16):
            u = -3.75 + i * 0.5
            S.box(mb, u - 0.12, u + 0.12, 0.03, 0.1, 12.72, 12.98, K["ss2"], skip=("-z",))
    b2(mb, -0.27, 0.27, -4, 4, 12.6, 13.0, K["ss2"], skip=("-z",))
    b2(mb, -0.42, 0.42, -4, 4, 13.0, 13.42, K["ss"], top=K["ss2"], bot=K["ss4"])
    b2(mb, -0.36, 0.36, -4, 4, 13.42, 14.0, K["ss3"], top=K["ss"], skip=("-z",))


def temple_block(mb):
    # 7 x 7 x 14: basamakli kumtasi ayak; dort yuzde oyma pano ve mesale
    j = J(43)
    b2(mb, -3.5, 3.5, -3.5, 3.5, 0, 0.5, K["ss4"], top=K["ss3"])
    b2(mb, -3.25, 3.25, -3.25, 3.25, 0.5, 1.0, K["ss3"], top=K["ss2"], skip=("-z",))
    b2(mb, -3.0, 3.0, -3.0, 3.0, 1.0, 12.4, K["joint"], skip=("-z", "+z"))
    for s, S in enumerate(sides_of(3.0)):
        masonry(mb, S, 6.0, 1.0, 12.4, j, blk=2.0)
        # carved panel: frame, recessed field, a column of glyphs and a sun disc on top
        S.box(mb, -1.5, 1.5, 0, 0.12, 5.4, 11.4, K["ss2"], top=K["ss"])
        S.box(mb, -1.25, 1.25, 0.12, 0.13, 5.65, 11.15, K["ss3"])
        for k in range(4):
            glyph(mb, S, -0.55, 6.0 + k * 1.05, 0.85, (k * 2 + s) % GLYPH_KINDS, 0.134, (K["gl1"], K["gl2"]), dv_sun=0.004)
            glyph(mb, S, 0.55, 6.0 + k * 1.05, 0.85, (k * 2 + s + 3) % GLYPH_KINDS, 0.134, (K["gl2"], K["gl1"]), dv_sun=0.004)
        S.quad(mb, -0.04, 0.04, 5.9, 10.2, 0.134, K["gl1"])
        mb.face([S.p(px, 0.138, 10.62 + py) for px, py in octagon(0, 0, 0.36, 12)], K["gl2"], hint=(S.N[0], S.N[1], 0))
        mb.face([S.p(px, 0.142, 10.62 + py) for px, py in octagon(0, 0, 0.2, 12)], K["gl1"], hint=(S.N[0], S.N[1], 0))
        torch(mb, S, 0.0, 3.6)
        for i in range(11):
            u = -2.75 + i * 0.55
            S.box(mb, u - 0.12, u + 0.12, 0.03, 0.12, 12.55, 12.85, K["ss2"], skip=("-z",))
    b2(mb, -3.05, 3.05, -3.05, 3.05, 12.4, 12.9, K["ss2"], skip=("-z",))
    b2(mb, -3.5, 3.5, -3.5, 3.5, 12.9, 13.45, K["ss"], top=K["ss2"], bot=K["ss4"])
    b2(mb, -3.3, 3.3, -3.3, 3.3, 13.45, 14.0, K["ss3"], top=K["ss"], skip=("-z",))


def temple_floor(mb):
    # 266 x 266 x 1: buyuk kumtasi plakalar (sepet orgusu), catlaklar, kum birikintileri
    # Plakalar, catlaklar ve kum Decals ile katmanlanir (ust uste binen yamalar ayri duzlemlerde).
    H = 133.0
    j = J(47)
    D = Decals()
    n = 38
    s = 2 * H / n
    g = 0.07
    cols = [K["ss"], K["ss"], K["ss"], K["ss2"], K["ss2"], K["ss3"]]
    for a in range(n):
        for b in range(n):
            x0, y0 = -H + a * s, -H + b * s
            for k in range(2):
                if (a + b) % 2 == 0:
                    q = (x0 + k * s / 2 + g, x0 + (k + 1) * s / 2 - g, y0 + g, y0 + s - g)
                else:
                    q = (x0 + g, x0 + s - g, y0 + k * s / 2 + g, y0 + (k + 1) * s / 2 - g)
                D.add([[(q[0], q[2]), (q[1], q[2]), (q[1], q[3]), (q[0], q[3])]], pick(j, cols))
    # cracks: thin zigzags on the slabs
    for _ in range(140):
        x, y = j(-H + 4, H - 4), j(-H + 4, H - 4)
        a = j(0, math.pi * 2)
        for k in range(3):
            L = j(0.6, 1.4)
            a += j(-0.7, 0.7)
            x1, y1 = max(-H + 1, min(H - 1, x + math.cos(a) * L)), max(-H + 1, min(H - 1, y + math.sin(a) * L))
            w = j(0.03, 0.05)
            nx, ny = -math.sin(a) * w, math.cos(a) * w
            D.add([[(x - nx, y - ny), (x1 - nx, y1 - ny), (x1 + nx, y1 + ny), (x + nx, y + ny)]], pick(j, [K["gl1"], K["gl2"]]))
            x, y = x1, y1
    # sand drifts
    for (x, y, r) in scatter(j, 45, H, 2.0, 7.0, []):
        rot = j(0, 3)
        sx = j(1.0, 1.8)
        D.fan((x, y), blob(j, x, y, r, 12, 0.25, sx=sx, sy=1 / sx, rot=rot), K["sand"])
        D.fan((x, y), blob(j, x, y, r * 0.5, 9, 0.2, sx=sx, sy=1 / sx, rot=rot), K["cream"])
    z0 = D.emit(mb, 1.0)
    b2(mb, -H, H, -H, H, 0, min(0.96, z0 - 0.005), K["ss4"], top=K["joint"])


def temple_urn(mb):
    # 1.2 x 1.2 x 1.6: boyali kil amfora; ayak, karin bandi, boyun halkalari, iki kulp
    prof = [(0.0, 0.0), (0.26, 0.0), (0.28, 0.06), (0.22, 0.12), (0.33, 0.22), (0.5, 0.42), (0.59, 0.62), (0.6, 0.76),
            (0.54, 0.94), (0.4, 1.1), (0.24, 1.23), (0.18, 1.34), (0.19, 1.46), (0.26, 1.52), (0.26, 1.6), (0.2, 1.6),
            (0.16, 1.5), (0.0, 1.45)]

    def col(k, i):
        if k in (0, 1, 2):
            return K["clay_d"]
        if k == 5 or k == 6:  # belly band: checker of navy and cream triangles
            return K["navy"] if (i + k) % 2 else K["cream"]
        if k in (4, 7):
            return K["clay_d"]
        if k in (12, 13):
            return K["navy"]
        if k >= 15:
            return K["basalt_d"]
        return K["clay"]
    revolve2(mb, prof, 14, col)
    for sgn in (-1, 1):  # handles: neck to shoulder
        pts = [(sgn * 0.2, 0, 1.36), (sgn * 0.44, 0, 1.38), (sgn * 0.555, 0, 1.22), (sgn * 0.5, 0, 1.0)]
        tube(mb, pts, [0.045, 0.045, 0.045, 0.045], 5, K["clay"])


def temple_statue(mb):
    # 2 x 2 x 4: kaidede oturan kedi heykeli; koyu tas, altin gerdanlik ve kupeler (ozgun tasarim)
    j = J(53)
    D, Dd, G = K["basalt"], K["basalt_d"], K["gold"]
    # plinth: sandstone with a gold band and a glyph row
    b2(mb, -1.0, 1.0, -1.0, 1.0, 0, 0.18, K["ss4"], top=K["ss3"])
    b2(mb, -0.9, 0.9, -0.9, 0.9, 0.18, 0.5, K["ss2"], skip=("-z",))
    b2(mb, -0.92, 0.92, -0.92, 0.92, 0.34, 0.4, G, skip=("-z", "+z"))
    b2(mb, -0.96, 0.96, -0.96, 0.96, 0.5, 0.6, K["ss3"], top=K["ss"])
    S = Side((0, -0.9), (0, -1), (1, 0))
    for i in range(3):
        glyph(mb, S, -0.55 + i * 0.55, 0.2, 0.13, (i * 2) % GLYPH_KINDS, 0.005, (K["gl1"], K["gl2"]), dv_sun=0.004)
    z0 = 0.6
    # body: seated, haunches wide at the back, chest up front (-Y)
    rings = [(0, 0.12, z0, 0.6, 0.7), (0, 0.1, z0 + 0.339, 0.66, 0.74), (0, 0.06, z0 + 0.791, 0.6, 0.64), (0, -0.04, z0 + 1.243, 0.48, 0.5),
             (0, -0.14, z0 + 1.695, 0.38, 0.4), (0, -0.2, z0 + 2.091, 0.31, 0.33), (0, -0.23, z0 + 2.316, 0.25, 0.26), (0, -0.26, z0 + 2.62, 0.22, 0.22)]
    eloft(mb, rings, 12, lambda k, i: D if (k + i) % 5 else Dd, cap_top=D)
    # front legs and paws
    for sx in (-1, 1):
        tube(mb, [(sx * 0.19, -0.5, z0 + 0.056), (sx * 0.18, -0.52, z0 + 0.904), (sx * 0.17, -0.44, z0 + 1.751)], [0.12, 0.11, 0.1], 6, D)
        ellipsoid(mb, (sx * 0.19, -0.62, z0 + 0.068), (0.13, 0.19, 0.08), 7, 4, col=D, zmin=z0)
        ellipsoid(mb, (sx * 0.5, -0.3, z0 + 0.079), (0.13, 0.24, 0.08), 7, 4, col=D, zmin=z0)  # hind paws
    # tail curling round to the front on the right
    tp = []
    for k in range(9):
        a = math.pi / 2 - k * (math.pi * 0.95) / 8
        tp.append((0.78 * math.cos(a) * (1 if k else 0.3), 0.12 + 0.78 * math.sin(a), z0 + 0.102))
    tube(mb, tp, [0.09] * 8 + [0.04], 6, D, cap0=D)
    # collar: gold band with a pendant
    eloft(mb, [(0, -0.21, z0 + 2.057, 0.335, 0.355), (0, -0.215, z0 + 2.170, 0.32, 0.34), (0, -0.22, z0 + 2.283, 0.29, 0.305)], 12,
          lambda k, i: G)
    ellipsoid(mb, (0, -0.56, z0 + 2.057), (0.09, 0.04, 0.11), 6, 4, col=G)
    # head
    hz = z0 + 2.712
    ellipsoid(mb, (0, -0.28, hz), (0.34, 0.32, 0.31), 10, 7, col=D)
    ellipsoid(mb, (0, -0.55, hz - 0.1), (0.16, 0.13, 0.11), 8, 5, col=D)  # muzzle
    ellipsoid(mb, (0, -0.67, hz - 0.05), (0.045, 0.03, 0.03), 5, 3, col=Dd)  # nose
    for sx in (-1, 1):
        # ears: tall pointed, reaching the top
        tube(mb, [(sx * 0.17, -0.24, hz + 0.16), (sx * 0.22, -0.24, hz + 0.42), (sx * 0.25, -0.24, 4.0)], [0.15, 0.09, 0.0], 4, D,
             rot=math.pi / 4)
        # gold eyes
        ellipsoid(mb, (sx * 0.14, -0.565, hz + 0.06), (0.075, 0.03, 0.045), 6, 3, col=G)
        ellipsoid(mb, (sx * 0.14, -0.585, hz + 0.06), (0.02, 0.012, 0.035), 4, 3, col=Dd)
        # earrings: gold hoops below the ears
        tube(mb, [(sx * 0.31, -0.24, hz + 0.22), (sx * 0.35, -0.24, hz + 0.1), (sx * 0.31, -0.24, hz - 0.0)], [0.025, 0.03, 0.025], 5, G)
        ellipsoid(mb, (sx * 0.31, -0.24, hz - 0.03), (0.05, 0.05, 0.05), 6, 4, col=G)


# ====================================================================== SAYI ZEMINI: DISKO
def disco_cell(mb):
    # 4.92 x 4.92 x 1: dans pisti karosu; koyu cerceve, olukta pembe/camgobegi isik seridi, acik renk parlak pano
    h = 2.46
    f0, f1, f2 = 2.29, 2.19, 2.13
    b2(mb, -h, h, -h, h, 0, 0.9, K["frame"])
    # outer frame ring (top flat at 1.0)
    for (x0, x1, y0, y1) in ((-h, h, -h, -f0), (-h, h, f0, h), (-h, -f0, -f0, f0), (f0, h, -f0, f0)):
        b2(mb, x0, x1, y0, y1, 0.9, 1.0, K["frame"], skip=("-z",))
    # light strip in the groove: pink on X sides, cyan on Y sides
    mb.face([(-f0, -f0, 0.975), (f0, -f0, 0.975), (f1, -f1, 0.975), (-f1, -f1, 0.975)], K["cyan"], hint=(0, 0, 1))
    mb.face([(-f0, f0, 0.975), (f0, f0, 0.975), (f1, f1, 0.975), (-f1, f1, 0.975)], K["cyan"], hint=(0, 0, 1))
    mb.face([(-f0, -f0, 0.975), (-f0, f0, 0.975), (-f1, f1, 0.975), (-f1, -f1, 0.975)], K["pink"], hint=(0, 0, 1))
    mb.face([(f0, -f0, 0.975), (f0, f0, 0.975), (f1, f1, 0.975), (f1, -f1, 0.975)], K["pink"], hint=(0, 0, 1))
    # inner lip and the panel
    for (x0, x1, y0, y1) in ((-f1, f1, -f1, -f2), (-f1, f1, f2, f1), (-f1, -f2, -f2, f2), (f2, f1, -f2, f2)):
        b2(mb, x0, x1, y0, y1, 0.9, 1.0, K["frame"], skip=("-z",))
    m = 0.02
    for qx in (0, 1):
        for qy in (0, 1):
            x0 = -f2 if qx == 0 else m
            x1 = -m if qx == 0 else f2
            y0 = -f2 if qy == 0 else m
            y1 = -m if qy == 0 else f2
            b2(mb, x0, x1, y0, y1, 0.9, 1.0, K["panel"] if (qx + qy) % 2 == 0 else K["panel2"], skip=("-z",))
    # thin cross seam between the four panes
    mb.face([(-f2, -m, 0.99), (f2, -m, 0.99), (f2, m, 0.99), (-f2, m, 0.99)], K["frame"], hint=(0, 0, 1))
    mb.face([(-m, -f2, 0.988), (m, -f2, 0.988), (m, -m, 0.988), (-m, -m, 0.988)], K["frame"], hint=(0, 0, 1))
    mb.face([(-m, m, 0.988), (m, m, 0.988), (m, f2, 0.988), (-m, f2, 0.988)], K["frame"], hint=(0, 0, 1))
    # side: a lit band all round
    for S in sides_of(h):
        S.quad(mb, -h + 0.1, h - 0.1, 0.45, 0.55, 0.003, K["pink"] if S.N[0] else K["cyan"])


def disco_ball(mb):
    # 4 x 4 x 4: ayna top; kucuk gumus/gri karolar, kisa cubuk ve tavan kapagi
    j = J(61)
    R = 1.94
    c = Vector((0, 0, R))
    nu, nv = 24, 14
    cols = [K["silver"], K["silver"], K["silver_d"], K["silver_l"], K["silver_l"], K["steel"]]
    grid = []
    for i in range(nv + 1):
        ph = -math.pi / 2 + math.pi * i / nv
        grid.append([c + Vector((R * math.cos(ph) * math.cos(2 * math.pi * k / nu), R * math.cos(ph) * math.sin(2 * math.pi * k / nu),
                                 R * math.sin(ph))) for k in range(nu)])
    for i in range(nv):
        for k in range(nu):
            m = (k + 1) % nu
            mb.face([grid[i][k], grid[i][m], grid[i + 1][m], grid[i + 1][k]], pick(j, cols), away=c)
    cyl(mb, 0, 0, 2 * R - 0.08, 3.98, 0.07, 0.07, 6, K["steel"])  # top hidden inside the cap
    cyl(mb, 0, 0, 2 * R - 0.03, 2 * R + 0.05, 0.2, 0.16, 8, K["iron"])
    cyl(mb, 0, 0, 3.96, 4.0, 0.18, 0.18, 8, K["iron"])


def rect_hole_plate(mb, cx, cz, y, hx, hz, r, n, col, sgn=-1):
    """Front plate (facing sgn*Y) of half size hx x hz with a round hole of radius r."""
    def onrect(t):
        c, s = math.cos(t), math.sin(t)
        k = min(hx / abs(c) if abs(c) > 1e-9 else 1e9, hz / abs(s) if abs(s) > 1e-9 else 1e9)
        return (cx + c * k, cz + s * k)
    corners = [(math.atan2(hz, hx), (cx + hx, cz + hz)), (math.pi - math.atan2(hz, hx), (cx - hx, cz + hz)),
               (math.pi + math.atan2(hz, hx), (cx - hx, cz - hz)), (2 * math.pi - math.atan2(hz, hx), (cx + hx, cz - hz))]
    for i in range(n):
        t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        c0 = (cx + r * math.cos(t0), y, cz + r * math.sin(t0))
        c1 = (cx + r * math.cos(t1), y, cz + r * math.sin(t1))
        s0, s1 = onrect(t0), onrect(t1)
        mid = [cp for (a, cp) in corners if t0 + 1e-9 < a < t1 - 1e-9]
        if mid:
            cp = mid[0]
            mb.face([c0, (s0[0], y, s0[1]), (cp[0], y, cp[1]), c1], col, hint=(0, sgn, 0))
            mb.face([c1, (cp[0], y, cp[1]), (s1[0], y, s1[1])], col, hint=(0, sgn, 0))
        else:
            mb.face([c0, (s0[0], y, s0[1]), (s1[0], y, s1[1]), c1], col, hint=(0, sgn, 0))


def cone_y(mb, cx, cz, y, prof, n, cols, sgn=-1):
    """Speaker cone facing sgn*Y: prof = [(r, d)], d > 0 means out of the plate."""
    for k in range(len(prof) - 1):
        (ra, da), (rb, db) = prof[k], prof[k + 1]
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            mb.face([(cx + ra * math.cos(t0), y + sgn * da, cz + ra * math.sin(t0)), (cx + ra * math.cos(t1), y + sgn * da, cz + ra * math.sin(t1)),
                     (cx + rb * math.cos(t1), y + sgn * db, cz + rb * math.sin(t1)), (cx + rb * math.cos(t0), y + sgn * db, cz + rb * math.sin(t0))],
                    cols[k], hint=(0, sgn, 0))


def speaker_cab(mb, hx, hy, z0, z1, plates):
    """Black cabinet, front (-Y) covered by grey grille plates [(z0, z1, kind, r)], metal corners and side handles."""
    b2(mb, -hx, hx, -hy, hy, z0, z1, K["cab"], skip=("-y",))
    fy = -hy - 0.05
    for (pz0, pz1, kind, r) in plates:
        cz = (pz0 + pz1) / 2
        hz = (pz1 - pz0) / 2
        # plate rim sides
        b2(mb, -hx, hx, fy, -hy, pz0, pz1, K["grille"], skip=("-y", "+y"))
        if kind == "cone":
            rect_hole_plate(mb, 0, cz, fy, hx, hz, r, 16, K["grille"])
            cone_y(mb, 0, cz, fy, [(r, 0.0), (r * 0.93, 0.05), (r * 0.85, 0.0), (r * 0.82, -0.02), (r * 0.32, -0.32),
                                    (r * 0.3, -0.32), (r * 0.16, -0.26), (0.0, -0.24)], 16,
                   [K["rubber"], K["rubber"], K["cone"], K["cone"], K["cone"], K["steel"], K["steel"]])
            # bolts round the cone
            for k in range(8):
                a = 2 * math.pi * k / 8 + math.pi / 8
                bx, bz = (r + 0.08) * math.cos(a), cz + (r + 0.08) * math.sin(a)
                if abs(bx) < hx - 0.04 and abs(bz - cz) < hz - 0.04:
                    b2(mb, bx - 0.03, bx + 0.03, fy - 0.02, fy, bz - 0.03, bz + 0.03, K["steel"], skip=("+y",))
        else:  # horn: flared rectangular mouth
            ax, az = hx * 0.75, hz * 0.6
            for (x0, x1, za, zb) in ((-hx, hx, pz0, cz - az), (-hx, hx, cz + az, pz1), (-hx, -ax, cz - az, cz + az), (ax, hx, cz - az, cz + az)):
                mb.face([(x0, fy, za), (x1, fy, za), (x1, fy, zb), (x0, fy, zb)], K["grille"], hint=(0, -1, 0))
            bx, bz = 0.14, 0.07
            o = [(-ax, cz - az), (ax, cz - az), (ax, cz + az), (-ax, cz + az)]
            i_ = [(-bx, cz - bz), (bx, cz - bz), (bx, cz + bz), (-bx, cz + bz)]
            for k in range(4):
                m = (k + 1) % 4
                mb.face([(o[k][0], fy, o[k][1]), (o[m][0], fy, o[m][1]), (i_[m][0], fy + 0.35, i_[m][1]), (i_[k][0], fy + 0.35, i_[k][1])],
                        K["cone"], hint=(0, -1, 0))
            mb.face([(p[0], fy + 0.35, p[1]) for p in i_], K["pupil"], hint=(0, -1, 0))
    # metal corners
    c = 0.14
    for sx in (-1, 1):
        for sy in (-1, 1):
            for z in (z0, z1 - c):
                x0, x1 = (hx - c, hx + 0.03) if sx > 0 else (-hx - 0.03, -hx + c)
                y0, y1 = (hy - c, hy + 0.03) if sy > 0 else (-hy - 0.08, -hy - 0.05 + c)
                b2(mb, x0, x1, y0, y1, z - (0.02 if z == z0 else 0), z + c + (0.02 if z != z0 else 0), K["steel"])
    # side handles
    zc = (z0 + z1) / 2
    for sx in (-1, 1):
        x0, x1 = (hx, hx + 0.02) if sx > 0 else (-hx - 0.02, -hx)
        b2(mb, x0, x1, -0.4, 0.4, zc - 0.12, zc + 0.12, K["iron"])


def disco_speaker(mb):
    # 3 x 3 x 5: iki kabinli hoparlor kulesi; altta bas, ustte orta ve korna
    for sx in (-1, 1):
        for sy in (-1, 1):
            b2(mb, sx * 1.2 - 0.15, sx * 1.2 + 0.15, sy * 1.1 - 0.15, sy * 1.1 + 0.15, 0, 0.14, K["rubber"])
    speaker_cab(mb, 1.47, 1.42, 0.14, 2.74, [(0.22, 2.66, "cone", 0.98)])
    speaker_cab(mb, 1.32, 1.25, 2.77, 4.97, [(2.85, 3.95, "cone", 0.46), (3.95, 4.89, "horn", 0)])
    # a little LED strip between the cabinets
    b2(mb, -1.3, 1.3, -1.32, -1.28, 2.74, 2.77, K["pink"])


# ====================================================================== SAYI ZEMINI: GOL
def raft_cell(mb):
    # 4.92 x 4.92 x 1: kare sal; iki kutuk uzerine bagli acik renk tahtalar, ip baglar; ust duz z=1
    h = 2.46
    j = J(71)
    for x in (-1.45, 1.45):  # logs along Y
        F.cylY(mb, x, 0.375, -h + 0.05, h - 0.05, 0.35, 8, K["log"], cap=K["log_e"])
        # end grain on the -Y end as well
        ring = [(x + 0.35 * math.cos(2 * math.pi * i / 8), 0.375 + 0.35 * math.sin(2 * math.pi * i / 8)) for i in range(8)]
        mb.face([(p[0], -h + 0.05 - 0.0, p[1]) for p in ring], K["log_e"], hint=(0, -1, 0))
        for y in (-2.05, -0.62, 0.62, 2.05):  # rope lashings round the logs
            F.cylY(mb, x, 0.375, y - 0.07, y + 0.07, 0.375, 8, K["hay_r"], cap=K["hay_r"])
    b2(mb, -h + 0.15, h - 0.15, -h + 0.1, h - 0.1, 0.62, 0.72, K["plank_d"])  # dark under-board seen through the gaps
    n = 8
    g = 0.045
    p = 2 * h / n
    for i in range(n):
        y0, y1 = -h + i * p + g / 2, -h + (i + 1) * p - g / 2
        if i == 0:
            y0 = -h
        if i == n - 1:
            y1 = h
        col = K["plank"] if i % 2 == 0 else K["plank2"]
        b2(mb, -h, h, y0, y1, 0.72, 1.0, col, skip=("+z",))
        # plank top cut around the wooden pegs; the pegs fill the holes flush at z=1 (no face under them)
        yc = (y0 + y1) / 2
        xs = [-h, -1.51, -1.39, 1.39, 1.51, h]
        ys = [y0, yc - 0.06, yc + 0.06, y1]
        for a in range(len(xs) - 1):
            for b in range(len(ys) - 1):
                peg = a in (1, 3) and b == 1
                mb.face([(xs[a], ys[b], 1.0), (xs[a + 1], ys[b], 1.0), (xs[a + 1], ys[b + 1], 1.0), (xs[a], ys[b + 1], 1.0)],
                        K["log"] if peg else col, hint=(0, 0, 1))


def pond_reeds(mb):
    # 4 x 4 x 3: sudan cikan saz ve hasir otu kumesi
    j = J(81)
    ellipsoid(mb, (0, 0, 0.0), (0.95, 0.85, 0.22), 9, 4, colfn=lambda i, k, q: K["mud"] if i < 3 else pick(j, ["#2F3A27", "#35402F", "#4C4729"]), zmin=0.0)
    # reed blades: three-sided, bending out
    for k in range(34):
        a = j(0, 2 * math.pi) if k >= 4 else math.pi / 2 * k + j(-0.05, 0.05)
        r0 = j(0.0, 0.7)
        bx, by = r0 * math.cos(a), r0 * math.sin(a)
        ht = j(1.4, 2.7) if k >= 4 else j(1.2, 1.6)
        lean = j(0.35, 1.0) * (2.0 - r0) * 0.55
        lean = min(lean, 1.95 - r0) if k >= 4 else 1.99 - r0
        tx, ty = (r0 + lean) * math.cos(a), (r0 + lean) * math.sin(a)
        mx, my = (r0 + lean * 0.3) * math.cos(a), (r0 + lean * 0.3) * math.sin(a)
        tube(mb, [(bx, by, 0.1), (mx, my, ht * 0.6), (tx, ty, ht)], [0.06, 0.04, 0.0], 3, pick(j, K["reed"]), rot=j(0, 2))
    # cattails: stem, brown head, spike
    for k in range(8):
        a = j(0, 2 * math.pi)
        r0 = j(0.0, 0.55)
        bx, by = r0 * math.cos(a), r0 * math.sin(a)
        lean = j(0.1, 0.45)
        tx, ty = (r0 + lean) * math.cos(a), (r0 + lean) * math.sin(a)
        ht = j(2.35, 2.62)
        tube(mb, [(bx, by, 0.1), (tx, ty, ht)], [0.03, 0.025], 4, pick(j, K["reed"]))
        d = Vector((tx - bx, ty - by, ht - 0.1)).normalized()
        p0 = Vector((tx, ty, ht))
        tube(mb, [p0 - d * 0.02, p0 + d * 0.05, p0 + d * 0.3, p0 + d * 0.38, p0 + d * (3.0 - ht) / d.z], [0.04, 0.085, 0.085, 0.04, 0.0], 6,
             K["cattail"], cap0=K["cattail"])


def lily_pad(mb, cx, cy, r, z, rot, col, n=14):
    notch = 0.32
    pts = [(cx + r * math.cos(rot + notch + (2 * math.pi - 2 * notch) * i / n), cy + r * math.sin(rot + notch + (2 * math.pi - 2 * notch) * i / n))
           for i in range(n + 1)]
    c = (cx + r * 0.05 * math.cos(rot), cy + r * 0.05 * math.sin(rot))
    ring = [c] + pts
    m = len(ring)
    for i in range(m):  # rim
        a = ring[i]
        b = ring[(i + 1) % m]
        mb.face([(a[0], a[1], z - 0.05), (b[0], b[1], z - 0.05), (b[0], b[1], z), (a[0], a[1], z)], K["pad_d"],
                away=(cx - 0.3 * r * math.cos(rot), cy - 0.3 * r * math.sin(rot), z - 0.025))
    for i in range(n):
        mb.face([(c[0], c[1], z), (pts[i][0], pts[i][1], z), (pts[i + 1][0], pts[i + 1][1], z)], col, hint=(0, 0, 1))
        mb.face([(c[0], c[1], z - 0.05), (pts[i][0], pts[i][1], z - 0.05), (pts[i + 1][0], pts[i + 1][1], z - 0.05)], K["pad_d"], hint=(0, 0, -1))
    # veins: thin lighter spokes on top, 4 mm above the pad; they start a little out from the centre so they never overlap
    for i in range(0, n + 1, 3):
        p = pts[i]
        dx, dy = p[0] - c[0], p[1] - c[1]
        L = math.hypot(dx, dy)
        nx, ny = -dy / L * 0.015, dx / L * 0.015
        s0 = (c[0] + dx * 0.15, c[1] + dy * 0.15)
        e = (c[0] + dx * 0.85, c[1] + dy * 0.85)
        zv = z + 0.004
        mb.face([(s0[0] - nx, s0[1] - ny, zv), (e[0] - nx, e[1] - ny, zv), (e[0] + nx, e[1] + ny, zv),
                 (s0[0] + nx, s0[1] + ny, zv)], K["pad_l"], hint=(0, 0, 1))


def pond_lily(mb):
    # 3 x 3 x 0.6: nilufer yapraklari ve bir pembe lotus cicegi
    lily_pad(mb, -0.55, 0.45, 0.95, 0.05, 2.0, K["pad"][0])
    lily_pad(mb, 0.82, -0.3, 0.68, 0.06, 4.2, K["pad"][2])
    lily_pad(mb, -0.35, -1.0, 0.5, 0.055, 0.8, K["pad"][1], n=12)
    lily_pad(mb, 1.05, 1.07, 0.42, 0.045, 3.3, K["pad"][1], n=12)
    # lotus on the big pad
    cx, cy, z = -0.6, 0.45, 0.05
    cyl(mb, cx, cy, z, z + 0.08, 0.16, 0.14, 8, K["pad_l"], bottom=False)  # sits on the pad
    for ring, (npet, r0, r1, zt, w, col, rot) in enumerate(((9, 0.1, 0.5, 0.42, 0.2, K["lotus"], 0.0),
                                                            (7, 0.06, 0.32, 0.54, 0.17, K["lotus"], 0.4),
                                                            (5, 0.03, 0.16, 0.54, 0.12, K["lotus_d"], 0.9))):
        for k in range(npet):
            a = rot + 2 * math.pi * k / npet
            ca, sa = math.cos(a), math.sin(a)
            px, py = -sa, ca
            b = (cx + ca * r0, cy + sa * r0, z + 0.07)
            m = (cx + ca * (r0 + r1) * 0.55, cy + sa * (r0 + r1) * 0.55, z + 0.07 + zt * 0.45)
            t = (cx + ca * r1, cy + sa * r1, z + zt)
            ml = (m[0] + px * w / 2, m[1] + py * w / 2, m[2] - 0.03)
            mr = (m[0] - px * w / 2, m[1] - py * w / 2, m[2] - 0.03)
            out = (ca, sa, 0.3)
            mb.face([b, mr, m], col, hint=out)
            mb.face([b, m, ml], col, hint=out)
            mb.face([m, mr, t], col, hint=out)
            mb.face([m, t, ml], col, hint=out)
            mb.face([b, m, mr], col, hint=(-ca, -sa, -0.3))
            mb.face([b, ml, m], col, hint=(-ca, -sa, -0.3))
            mb.face([m, t, mr], col, hint=(-ca, -sa, -0.3))
            mb.face([m, ml, t], col, hint=(-ca, -sa, -0.3))
    cyl(mb, cx, cy, z + 0.08, z + 0.3, 0.09, 0.1, 8, K["flame_y"], top=K["flame_y"])


def pond_frog(mb):
    # 1 x 1 x 0.8: oturan sevimli kurbaga; acik karin, iri gozler
    Gc, Gd, Gl = K["frog"], K["frog_d"], K["frog_l"]
    j = J(91)
    ellipsoid(mb, (0, 0.06, 0.3), (0.33, 0.38, 0.27), 10, 7, colfn=lambda i, k, q: Gd if (i >= 4 and (k * 7 + i * 3) % 5 == 0) else Gc,
              rot=(-0.35, 0, 0), zmin=0.0)
    ellipsoid(mb, (0, -0.2, 0.47), (0.3, 0.25, 0.18), 10, 6, col=Gc)  # head
    ellipsoid(mb, (0, -0.24, 0.26), (0.23, 0.15, 0.2), 8, 5, col=K["belly"])  # pale belly
    ellipsoid(mb, (0, -0.36, 0.43), (0.21, 0.1, 0.06), 8, 4, col=K["belly"])  # chin
    for sx in (-1, 1):
        ellipsoid(mb, (sx * 0.16, -0.24, 0.66), (0.12, 0.12, 0.12), 8, 5, col=Gc)  # eye bump
        ellipsoid(mb, (sx * 0.17, -0.31, 0.68), (0.08, 0.06, 0.08), 7, 4, col=K["eye_w"])
        ellipsoid(mb, (sx * 0.175, -0.36, 0.69), (0.05, 0.03, 0.055), 6, 4, col=K["pupil"])
        ellipsoid(mb, (sx * 0.18, -0.387, 0.71), (0.015, 0.006, 0.015), 4, 3, col=K["eye_w"])  # glint
        ellipsoid(mb, (sx * 0.2, -0.38, 0.47), (0.06, 0.02, 0.035), 6, 3, col=K["lotus"])  # blush
        # hind legs: thigh, shin, big flat foot with toes
        ellipsoid(mb, (sx * 0.33, 0.2, 0.17), (0.15, 0.3, 0.15), 8, 5, col=Gc, rot=(0.2, 0, sx * 0.25))
        ellipsoid(mb, (sx * 0.39, -0.12, 0.06), (0.1, 0.22, 0.06), 7, 4, col=Gl, zmin=0.0)
        for t in (-1, 0, 1):
            tube(mb, [(sx * 0.39, -0.25, 0.03), (sx * (0.4 + 0.06 * t), -0.5, 0.02)], [0.025, 0.035], 4, Gl)
        # front legs
        tube(mb, [(sx * 0.2, -0.3, 0.3), (sx * 0.23, -0.38, 0.12), (sx * 0.22, -0.4, 0.03)], [0.06, 0.05, 0.045], 5, Gc)
        for t in (-1, 0, 1):
            tube(mb, [(sx * 0.22, -0.4, 0.025), (sx * (0.22 + 0.06 * t), -0.47, 0.02)], [0.02, 0.028], 4, Gl)
    # smile
    tube(mb, [(-0.15, -0.415, 0.47), (0.0, -0.45, 0.445), (0.15, -0.415, 0.47)], [0.012, 0.012, 0.012], 4, K["frog_d"])
    for sx in (-1, 1):  # back spots
        ellipsoid(mb, (sx * 0.14, 0.2, 0.52), (0.07, 0.07, 0.03), 6, 3, col=Gd, rot=(-0.6, 0, 0))


def pond_rock(mb):
    # 6 x 6 x 2: su kiyisinda yosunlu kaya kumesi
    j = J(101)
    rocks = [((0.2, 0.1, 0.35), (1.9, 1.6, 1.65)), ((-1.75, 1.0, 0.1), (1.25, 1.1, 0.95)), ((1.9, -1.2, 0.0), (1.05, 1.2, 0.85)),
             ((-0.9, -2.15, 0.0), (1.0, 0.85, 0.65)), ((1.6, 1.7, 0.0), (0.8, 0.7, 0.55)), ((-2.4, -0.4, 0.0), (0.6, 0.65, 0.45)),
             ((0.3, 2.3, 0.0), (0.7, 0.6, 0.4))]
    for n_, ((x, y, z), r) in enumerate(rocks):
        js = J(200 + n_)
        jt = {}

        def jit(i, k, jt=jt, js=js):
            if (i, k) not in jt:
                jt[(i, k)] = js(0.82, 1.12)
            return jt[(i, k)]

        def colfn(i, k, q, js=js):
            e1 = q[1] - q[0]
            e2 = q[2] - q[0]
            nrm = e1.cross(e2)
            if nrm.length < 1e-9:
                e2 = q[3] - q[0]
                nrm = e1.cross(e2)
            nrm = nrm.normalized() if nrm.length > 1e-9 else Vector((0, 0, 1))
            cz = sum((p.z for p in q), 0.0) / 4
            if abs(nrm.z) > 0.55 and cz > 0.35 and js(0, 1) < 0.8:
                return K["moss"] if js(0, 1) < 0.6 else K["moss2"]
            if cz < 0.22:
                return K["rock"][0]
            return pick(js, K["rock"][1:])
        ellipsoid(mb, (x, y, z), r, 9, 6, colfn=colfn, rot=(0, 0, j(0, 3)), jit=jit, zmin=0.0, open_base=True)
    # pebbles at the water line
    for _ in range(10):
        a = j(0, 2 * math.pi)
        rr = j(2.0, 2.7)
        ellipsoid(mb, (rr * math.cos(a), rr * math.sin(a), 0.0), (j(0.12, 0.25), j(0.12, 0.25), j(0.08, 0.15)), 6, 3,
                  col=pick(j, K["rock"]), zmin=0.0, open_base=True)


PARTS = [
    ("MazeCornWall", corn_wall, (1.0, 8.0, 14.0)),
    ("MazeCornBlock", corn_block, (7.0, 7.0, 14.0)),
    ("MazeCornFloor", corn_floor, (266.0, 266.0, 1.0)),
    ("MazeTempleWall", temple_wall, (1.0, 8.0, 14.0)),
    ("MazeTempleBlock", temple_block, (7.0, 7.0, 14.0)),
    ("MazeTempleFloor", temple_floor, (266.0, 266.0, 1.0)),
    ("MazeTempleUrn", temple_urn, (1.2, 1.2, 1.6)),
    ("MazeTempleStatue", temple_statue, (2.0, 2.0, 4.0)),
    ("NumberDiscoCell", disco_cell, (4.92, 4.92, 1.0)),
    ("NumberRaftCell", raft_cell, (4.92, 4.92, 1.0)),
    ("NumberDiscoBall", disco_ball, (4.0, 4.0, 4.0)),
    ("NumberDiscoSpeaker", disco_speaker, (3.0, 3.0, 5.0)),
    ("NumberPondReeds", pond_reeds, (4.0, 4.0, 3.0)),
    ("NumberPondLily", pond_lily, (3.0, 3.0, 0.6)),
    ("NumberPondFrog", pond_frog, (1.0, 1.0, 0.8)),
    ("NumberPondRock", pond_rock, (6.0, 6.0, 2.0)),
]
TRI_MAX = {"MazeCornFloor": 9000, "MazeTempleFloor": 9000, "MazeCornWall": 2500, "MazeTempleWall": 2500,
           "MazeCornBlock": 4500, "MazeTempleBlock": 4500, "NumberDiscoCell": 600, "NumberRaftCell": 900}
OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Party", "MazeNumberThemes.blend")
OUT_REPORT = os.path.join(HERE, "maze_number_report.json")

F.CAM_DIR.update({"NumberDiscoSpeaker": (0.75, -1.0, 0.45), "NumberPondFrog": (0.6, -1.0, 0.6), "MazeTempleStatue": (0.7, -1.0, 0.45),
                  "MazeCornWall": (1.0, 0.55, 0.45), "MazeTempleWall": (1.0, 0.55, 0.45), "NumberPondLily": (0.6, -1.0, 0.9),
                  "NumberRaftCell": (0.8, -1.0, 0.7)})


def scene_renders(objs):
    """Extra previews: corridors of each maze theme seen from a camera inside, and close-ups of the floors."""
    by = {k: ob for k, ob, d, r, c in objs}
    sc = bpy.context.scene
    cd = bpy.data.cameras.new("SceneCam")
    cd.lens = 20
    cd.clip_end = 3000
    cam = bpy.data.objects.new("SceneCam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    temp = []

    def place(key, loc, rz=0.0):
        ob = by[key].copy()
        sc.collection.objects.link(ob)
        ob.location = loc
        ob.rotation_euler = (0, 0, rz)
        ob.hide_render = False
        temp.append(ob)

    def shoot(name, eye, at):
        cam.location = eye
        cam.rotation_euler = (Vector(at) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(F.OUT_REN, name + ".png")
        bpy.ops.render.render(write_still=True)

    for theme in ("Corn", "Temple"):
        if not all(("Maze%s%s" % (theme, p)) in by for p in ("Wall", "Block", "Floor")):
            continue
        place("Maze%sFloor" % theme, (0, 0, 0.5))
        for y in (-12, -4, 4, 12):
            place("Maze%sWall" % theme, (4, y, 8.0))
            place("Maze%sWall" % theme, (-4, y, 8.0))
        place("Maze%sBlock" % theme, (0, 20, 8.0))
        place("Maze%sBlock" % theme, (-8, 20, 8.0))
        place("Maze%sWall" % theme, (-8, 12.5, 8.0), math.pi / 2)
        if theme == "Temple" and "MazeTempleUrn" in by:
            place("MazeTempleUrn", (2.6, -2, 1.8))
            place("MazeTempleUrn", (2.6, -0.6, 1.8))
            place("MazeTempleStatue", (-2.2, 9, 3.0))
        sc.render.resolution_x, sc.render.resolution_y = 768, 512
        shoot("maze_scene_%s_corridor" % theme, (0.5, -15, 9.5), (0, 6, 2.0))
        shoot("maze_scene_%s_down" % theme, (1.5, -2, 11.0), (-1.0, 4, 1.0))
        for ob in temp:
            bpy.data.objects.remove(ob)
        temp.clear()
    if "NumberDiscoCell" in by:
        for a in range(3):
            for b in range(3):
                place("NumberDiscoCell", (-9 + a * 5, -5 + b * 5, 0.5))
                place("NumberRaftCell", (6 + a * 5, -5 + b * 5, 0.5))
        place("NumberDiscoBall", (-4, 0, 9))
        place("NumberDiscoSpeaker", (-14, 4, 2.5))
        place("NumberPondReeds", (19, 6, 1.5))
        place("NumberPondLily", (18.5, -4, 0.3))
        place("NumberPondFrog", (11, -3.0, 1.4))
        place("NumberPondRock", (21, -2, 1.0))
        sc.render.resolution_x, sc.render.resolution_y = 1024, 512
        shoot("number_scene", (3, -26, 16), (3, 0, 0.5))
        for ob in temp:
            bpy.data.objects.remove(ob)
        temp.clear()
    sc.render.resolution_x, sc.render.resolution_y = 512, 512


def main():
    only = os.environ.get("MN_ONLY", "")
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
        print("BUILT", key)
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    if only:  # partial build: keep the full .blend, only refresh the palette image
        A.save_palette()
    else:
        A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        dev = [round((raw[i] / dims[i] - 1) * 100, 1) for i in range(3)]
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "raw_dev_pct": dev,
                    "raw_ok": all(abs(d) <= 3.0 for d in dev), "tris": tris,
                    "tris_ok": tris <= TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
    if only and os.path.exists(OUT_REPORT):  # partial build: update these parts in the existing report
        with open(OUT_REPORT, encoding="utf-8") as f:
            old = json.load(f).get("parts", [])
        new = {r["key"]: r for r in rep}
        rep = [new.pop(r["key"], r) for r in old] + list(new.values())
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(rep), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)
    if os.environ.get("MN_RENDERS") == "1":
        F.OUT_REN = os.path.join(F.BASE, "ArtSource", "Renders")
        F.render_all(objs)
        scene_renders(objs)


if __name__ == "__main__":
    main()
