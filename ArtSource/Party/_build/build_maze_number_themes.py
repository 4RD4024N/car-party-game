# -*- coding: utf-8 -*-
# number floors (disco, raft, pond) parts; the labyrinth's art is the MazeKit (ArtSource/Maze)
# blender -b --factory-startup --python ArtSource/Party/_build/build_maze_number_themes.py
# MN_RENDERS=1 for previews, MN_ONLY=Key1,Key2 for a partial build
# sizes (X, Y, Z) = Unity box (x, z, y); colours snap to the nearest city palette cell
import bpy, math, os, sys, json, random
from mathutils import Vector, Euler

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism, revolve, beam, octagon = F.b2, F.cyl, F.pprism, F.revolve, F.beam, F.octagon
shade = F.shade

# palette cells chosen by surface type
K = {
    "dirt": "#8C7F6B", "dirt_d": "#5C452E", "dirt_m": "#66543D", "dirt_dd": "#403326",
    "hay": "#E6C35A", "hay2": "#DBB85C", "hay_m": "#B89966", "hay_d": "#8E7F4C", "hay_r": "#B8A56A",
    "core": ["#2F4A2B", "#335C29", "#2E5C29", "#3B5A35", "#2F6A32"],
    "stalk": ["#6FA84A", "#579940", "#8FC35A", "#5B9040", "#6EAD4D", "#4A8442", "#5C9E4D", "#78B35E"],
    "leaf": ["#3F7A3A", "#4C7A38", "#6EAD4D", "#4A8A42", "#579940", "#3A7A3A", "#5E9B4F", "#4F8F45", "#8FC35A"],
    "husk": ["#8FC35A", "#6FA84A", "#C8D88A"],
    "weed": ["#4A7838", "#6FA84A", "#579940", "#3F7A3A"],
    "ss": "#D8D1BE", "ss2": "#BDB5A2", "ss3": "#B5AD98", "ss4": "#A89F8C", "joint": "#8C8578",
    "gl1": "#8A8270", "gl2": "#7C7F76", "sand": "#E6D3A8",
    "iron": "#3A3C41", "iron_l": "#5A5F66", "flame": "#FF731A", "flame_y": "#FAD940",
    "clay": "#C46A45", "clay_d": "#9C4F32", "navy": "#1E2E52", "cream": "#EBDDBE",
    "basalt": "#45454A", "basalt_d": "#2C2E33", "basalt_l": "#585C54", "gold": "#D9B226",
    "panel": "#E6E6EA", "panel2": "#D9D9D3", "frame": "#26262E", "pink": "#FF2BD6", "cyan": "#22E6FF",
    "silver": "#C9CDD2", "silver_d": "#9AA0A8", "silver_l": "#E6E6EA", "steel": "#8E949B",
    "cab": "#1F1F24", "grille": "#595961", "cone": "#2A2A2E", "rubber": "#2E2C2A",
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


def tube(mb, pts, rs, n, col, rot=0.0, cap0=None, cap1=None, colfn=None):
    """polyline tube with per-point radii (0 = point)"""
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
    """open_base drops the faces flattened onto zmin (hidden, neighbours on the same ground overlap there)"""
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


class Side:
    """local frame on a vertical face: u along it, v out of it, z up"""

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


def disco_cell(mb):
    # 4.92 x 4.92 x 1
    h = 2.46
    f0, f1, f2 = 2.29, 2.19, 2.13
    b2(mb, -h, h, -h, h, 0, 0.9, K["frame"])
    for (x0, x1, y0, y1) in ((-h, h, -h, -f0), (-h, h, f0, h), (-h, -f0, -f0, f0), (f0, h, -f0, f0)):
        b2(mb, x0, x1, y0, y1, 0.9, 1.0, K["frame"], skip=("-z",))
    mb.face([(-f0, -f0, 0.975), (f0, -f0, 0.975), (f1, -f1, 0.975), (-f1, -f1, 0.975)], K["cyan"], hint=(0, 0, 1))
    mb.face([(-f0, f0, 0.975), (f0, f0, 0.975), (f1, f1, 0.975), (-f1, f1, 0.975)], K["cyan"], hint=(0, 0, 1))
    mb.face([(-f0, -f0, 0.975), (-f0, f0, 0.975), (-f1, f1, 0.975), (-f1, -f1, 0.975)], K["pink"], hint=(0, 0, 1))
    mb.face([(f0, -f0, 0.975), (f0, f0, 0.975), (f1, f1, 0.975), (f1, -f1, 0.975)], K["pink"], hint=(0, 0, 1))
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
    mb.face([(-f2, -m, 0.99), (f2, -m, 0.99), (f2, m, 0.99), (-f2, m, 0.99)], K["frame"], hint=(0, 0, 1))
    mb.face([(-m, -f2, 0.988), (m, -f2, 0.988), (m, -m, 0.988), (-m, -m, 0.988)], K["frame"], hint=(0, 0, 1))
    mb.face([(-m, m, 0.988), (m, m, 0.988), (m, f2, 0.988), (-m, f2, 0.988)], K["frame"], hint=(0, 0, 1))
    for S in sides_of(h):
        S.quad(mb, -h + 0.1, h - 0.1, 0.45, 0.55, 0.003, K["pink"] if S.N[0] else K["cyan"])


def disco_ball(mb):
    # 4 x 4 x 4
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
    """front plate (facing sgn*Y) of half size hx x hz with a round hole of radius r"""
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
    """speaker cone facing sgn*Y, prof = [(r, d)], d > 0 is out of the plate"""
    for k in range(len(prof) - 1):
        (ra, da), (rb, db) = prof[k], prof[k + 1]
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            mb.face([(cx + ra * math.cos(t0), y + sgn * da, cz + ra * math.sin(t0)), (cx + ra * math.cos(t1), y + sgn * da, cz + ra * math.sin(t1)),
                     (cx + rb * math.cos(t1), y + sgn * db, cz + rb * math.sin(t1)), (cx + rb * math.cos(t0), y + sgn * db, cz + rb * math.sin(t0))],
                    cols[k], hint=(0, sgn, 0))


def speaker_cab(mb, hx, hy, z0, z1, plates):
    """cabinet with grille plates [(z0, z1, kind, r)] on the -Y front"""
    b2(mb, -hx, hx, -hy, hy, z0, z1, K["cab"], skip=("-y",))
    fy = -hy - 0.05
    for (pz0, pz1, kind, r) in plates:
        cz = (pz0 + pz1) / 2
        hz = (pz1 - pz0) / 2
        b2(mb, -hx, hx, fy, -hy, pz0, pz1, K["grille"], skip=("-y", "+y"))
        if kind == "cone":
            rect_hole_plate(mb, 0, cz, fy, hx, hz, r, 16, K["grille"])
            cone_y(mb, 0, cz, fy, [(r, 0.0), (r * 0.93, 0.05), (r * 0.85, 0.0), (r * 0.82, -0.02), (r * 0.32, -0.32),
                                    (r * 0.3, -0.32), (r * 0.16, -0.26), (0.0, -0.24)], 16,
                   [K["rubber"], K["rubber"], K["cone"], K["cone"], K["cone"], K["steel"], K["steel"]])
            for k in range(8):
                a = 2 * math.pi * k / 8 + math.pi / 8
                bx, bz = (r + 0.08) * math.cos(a), cz + (r + 0.08) * math.sin(a)
                if abs(bx) < hx - 0.04 and abs(bz - cz) < hz - 0.04:
                    b2(mb, bx - 0.03, bx + 0.03, fy - 0.02, fy, bz - 0.03, bz + 0.03, K["steel"], skip=("+y",))
        else:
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
    c = 0.14
    for sx in (-1, 1):
        for sy in (-1, 1):
            for z in (z0, z1 - c):
                x0, x1 = (hx - c, hx + 0.03) if sx > 0 else (-hx - 0.03, -hx + c)
                y0, y1 = (hy - c, hy + 0.03) if sy > 0 else (-hy - 0.08, -hy - 0.05 + c)
                b2(mb, x0, x1, y0, y1, z - (0.02 if z == z0 else 0), z + c + (0.02 if z != z0 else 0), K["steel"])
    zc = (z0 + z1) / 2
    for sx in (-1, 1):
        x0, x1 = (hx, hx + 0.02) if sx > 0 else (-hx - 0.02, -hx)
        b2(mb, x0, x1, -0.4, 0.4, zc - 0.12, zc + 0.12, K["iron"])


def disco_speaker(mb):
    # 3 x 3 x 5
    for sx in (-1, 1):
        for sy in (-1, 1):
            b2(mb, sx * 1.2 - 0.15, sx * 1.2 + 0.15, sy * 1.1 - 0.15, sy * 1.1 + 0.15, 0, 0.14, K["rubber"])
    speaker_cab(mb, 1.47, 1.42, 0.14, 2.74, [(0.22, 2.66, "cone", 0.98)])
    speaker_cab(mb, 1.32, 1.25, 2.77, 4.97, [(2.85, 3.95, "cone", 0.46), (3.95, 4.89, "horn", 0)])
    b2(mb, -1.3, 1.3, -1.32, -1.28, 2.74, 2.77, K["pink"])


def raft_cell(mb):
    # 4.92 x 4.92 x 1
    h = 2.46
    j = J(71)
    for x in (-1.45, 1.45):
        F.cylY(mb, x, 0.375, -h + 0.05, h - 0.05, 0.35, 8, K["log"], cap=K["log_e"])
        ring = [(x + 0.35 * math.cos(2 * math.pi * i / 8), 0.375 + 0.35 * math.sin(2 * math.pi * i / 8)) for i in range(8)]
        mb.face([(p[0], -h + 0.05 - 0.0, p[1]) for p in ring], K["log_e"], hint=(0, -1, 0))
        for y in (-2.05, -0.62, 0.62, 2.05):
            F.cylY(mb, x, 0.375, y - 0.07, y + 0.07, 0.375, 8, K["hay_r"], cap=K["hay_r"])
    b2(mb, -h + 0.15, h - 0.15, -h + 0.1, h - 0.1, 0.62, 0.72, K["plank_d"])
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
        # plank top cut around the pegs, which fill the holes flush at z=1
        yc = (y0 + y1) / 2
        xs = [-h, -1.51, -1.39, 1.39, 1.51, h]
        ys = [y0, yc - 0.06, yc + 0.06, y1]
        for a in range(len(xs) - 1):
            for b in range(len(ys) - 1):
                peg = a in (1, 3) and b == 1
                mb.face([(xs[a], ys[b], 1.0), (xs[a + 1], ys[b], 1.0), (xs[a + 1], ys[b + 1], 1.0), (xs[a], ys[b + 1], 1.0)],
                        K["log"] if peg else col, hint=(0, 0, 1))


def pond_reeds(mb):
    # 4 x 4 x 3
    j = J(81)
    def mud_col(i, k, q):
        if i < 3:
            return K["mud"]
        pick(j, ["#2F3A27", "#35402F", "#4C4729"])  # drawn to keep the stream
        return "#2F3A27"
    ellipsoid(mb, (0, 0, 0.0), (0.95, 0.85, 0.22), 9, 4, colfn=mud_col, zmin=0.0)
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
    for i in range(m):
        a = ring[i]
        b = ring[(i + 1) % m]
        mb.face([(a[0], a[1], z - 0.05), (b[0], b[1], z - 0.05), (b[0], b[1], z), (a[0], a[1], z)], K["pad_d"],
                away=(cx - 0.3 * r * math.cos(rot), cy - 0.3 * r * math.sin(rot), z - 0.025))
    for i in range(n):
        mb.face([(c[0], c[1], z), (pts[i][0], pts[i][1], z), (pts[i + 1][0], pts[i + 1][1], z)], col, hint=(0, 0, 1))
        mb.face([(c[0], c[1], z - 0.05), (pts[i][0], pts[i][1], z - 0.05), (pts[i + 1][0], pts[i + 1][1], z - 0.05)], K["pad_d"], hint=(0, 0, -1))
    # veins 4 mm above the pad, starting off-centre so they never overlap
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
    # 3 x 3 x 0.6
    lily_pad(mb, -0.55, 0.45, 0.95, 0.05, 2.0, K["pad"][0])
    lily_pad(mb, 0.82, -0.3, 0.68, 0.06, 4.2, K["pad"][2])
    lily_pad(mb, -0.35, -1.0, 0.5, 0.055, 0.8, K["pad"][1], n=12)
    lily_pad(mb, 1.05, 1.07, 0.42, 0.045, 3.3, K["pad"][1], n=12)
    cx, cy, z = -0.6, 0.45, 0.05
    cyl(mb, cx, cy, z, z + 0.08, 0.16, 0.14, 8, K["pad_l"], bottom=False)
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
    # 1 x 1 x 0.8
    Gc, Gd, Gl = K["frog"], K["frog_d"], K["frog_l"]
    j = J(91)
    ellipsoid(mb, (0, 0.06, 0.3), (0.33, 0.38, 0.27), 10, 7, colfn=lambda i, k, q: Gd if (i >= 4 and (k * 7 + i * 3) % 5 == 0) else Gc,
              rot=(-0.35, 0, 0), zmin=0.0)
    ellipsoid(mb, (0, -0.2, 0.47), (0.3, 0.25, 0.18), 10, 6, col=Gc)
    ellipsoid(mb, (0, -0.24, 0.26), (0.23, 0.15, 0.2), 8, 5, col=K["belly"])
    ellipsoid(mb, (0, -0.36, 0.43), (0.21, 0.1, 0.06), 8, 4, col=K["belly"])
    for sx in (-1, 1):
        ellipsoid(mb, (sx * 0.16, -0.24, 0.66), (0.12, 0.12, 0.12), 8, 5, col=Gc)
        ellipsoid(mb, (sx * 0.17, -0.31, 0.68), (0.08, 0.06, 0.08), 7, 4, col=K["eye_w"])
        ellipsoid(mb, (sx * 0.175, -0.36, 0.69), (0.05, 0.03, 0.055), 6, 4, col=K["pupil"])
        ellipsoid(mb, (sx * 0.18, -0.387, 0.71), (0.015, 0.006, 0.015), 4, 3, col=K["eye_w"])
        ellipsoid(mb, (sx * 0.2, -0.38, 0.47), (0.06, 0.02, 0.035), 6, 3, col=K["lotus"])
        ellipsoid(mb, (sx * 0.33, 0.2, 0.17), (0.15, 0.3, 0.15), 8, 5, col=Gc, rot=(0.2, 0, sx * 0.25))
        ellipsoid(mb, (sx * 0.39, -0.12, 0.06), (0.1, 0.22, 0.06), 7, 4, col=Gl, zmin=0.0)
        for t in (-1, 0, 1):
            tube(mb, [(sx * 0.39, -0.25, 0.03), (sx * (0.4 + 0.06 * t), -0.5, 0.02)], [0.025, 0.035], 4, Gl)
        tube(mb, [(sx * 0.2, -0.3, 0.3), (sx * 0.23, -0.38, 0.12), (sx * 0.22, -0.4, 0.03)], [0.06, 0.05, 0.045], 5, Gc)
        for t in (-1, 0, 1):
            tube(mb, [(sx * 0.22, -0.4, 0.025), (sx * (0.22 + 0.06 * t), -0.47, 0.02)], [0.02, 0.028], 4, Gl)
    tube(mb, [(-0.15, -0.415, 0.47), (0.0, -0.45, 0.445), (0.15, -0.415, 0.47)], [0.012, 0.012, 0.012], 4, K["frog_d"])
    for sx in (-1, 1):
        ellipsoid(mb, (sx * 0.14, 0.2, 0.52), (0.07, 0.07, 0.03), 6, 3, col=Gd, rot=(-0.6, 0, 0))


def pond_rock(mb):
    # 6 x 6 x 2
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
            if abs(nrm.z) > 0.55 and cz > 0.35:
                if js(0, 1) < 0.8:
                    js(0, 1)  # drawn to keep the stream
                else:
                    pick(js, K["rock"][1:])  # drawn to keep the stream
                return K["moss"]
            if cz < 0.22:
                return K["rock"][0]
            pick(js, K["rock"][1:])  # drawn to keep the stream
            return K["rock"][1]
        ellipsoid(mb, (x, y, z), r, 9, 6, colfn=colfn, rot=(0, 0, j(0, 3)), jit=jit, zmin=0.0, open_base=True)
    for _ in range(10):
        a = j(0, 2 * math.pi)
        rr = j(2.0, 2.7)
        ellipsoid(mb, (rr * math.cos(a), rr * math.sin(a), 0.0), (j(0.12, 0.25), j(0.12, 0.25), j(0.08, 0.15)), 6, 3,
                  col=pick(j, K["rock"]), zmin=0.0, open_base=True)


PARTS = [
    ("NumberDiscoCell", disco_cell, (4.92, 4.92, 1.0)),
    ("NumberRaftCell", raft_cell, (4.92, 4.92, 1.0)),
    ("NumberDiscoBall", disco_ball, (4.0, 4.0, 4.0)),
    ("NumberDiscoSpeaker", disco_speaker, (3.0, 3.0, 5.0)),
    ("NumberPondReeds", pond_reeds, (4.0, 4.0, 3.0)),
    ("NumberPondLily", pond_lily, (3.0, 3.0, 0.6)),
    ("NumberPondFrog", pond_frog, (1.0, 1.0, 0.8)),
    ("NumberPondRock", pond_rock, (6.0, 6.0, 2.0)),
]
TRI_MAX = {"NumberDiscoCell": 600, "NumberRaftCell": 900}
OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Party", "MazeNumberThemes.blend")
OUT_REPORT = os.path.join(HERE, "maze_number_report.json")

F.CAM_DIR.update({"NumberDiscoSpeaker": (0.75, -1.0, 0.45), "NumberPondFrog": (0.6, -1.0, 0.6), "NumberPondLily": (0.6, -1.0, 0.9),
                  "NumberRaftCell": (0.8, -1.0, 0.7)})


def scene_renders(objs):
    """extra preview: the number floors together"""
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
    if only:  # partial build: only refresh the palette image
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
    if only and os.path.exists(OUT_REPORT):  # partial build: update only these parts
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
