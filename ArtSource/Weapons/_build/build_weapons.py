
# Weapons / power-up models (PickupBox, 8 icons, Rocket, HomingRocket, Mine, OilSlick, ShieldBubble, ShockRing)
# Run: blender --background --python build_weapons.py
# One DECO_<Name> mesh per model, scale 1, metres, Z up, palette colours only. Projectiles: nose towards Blender -Y.
# Output: ArtSource/Weapons/Weapons.blend and Assets/_Game/Art/Resources/Weapons/<Name>.fbx (one FBX per model).
import sys, math, json, os, random
import bpy, bmesh
from mathutils import Vector
BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
sys.path.insert(0, BASE + r"\ArtSource\Arenas\_build")
import arena_lib as L
from arena_lib import MB

OUT_BLEND = BASE + r"\ArtSource\Weapons\Weapons.blend"
OUT_DIR = BASE + r"\Assets\_Game\Art\Resources\Weapons"

C_ROCKET, C_HOMING, C_GUN, C_MINE = "ff591a", "f2268c", "ffd933", "e61a1a"
C_OIL, C_SHOCK, C_NITRO, C_SHIELD = "40335a", "4d99ff", "33f2ff", "59ff73"
METAL, GRAY, WHITE, BLACK = "2b2b30", "8b8f93", "f2f2ed", "1f1f24"
GLASS, LIGHT = "bff3ff", "c9cccf"
SPOT, SHOCK_L, OIL_HL, SHIELD_L, FLAME = "7a4fc9", "a8d0ff", "9a7fd6", "a8ffb8", "d2fcff"
C_EMP, EMP_L = "b859ff", "e0c2ff"

class Ax:
    """orthonormal frame: o origin, w axis, u/v perpendicular (v = w x u)"""
    def __init__(s, o=(0, 0, 0), w=(0, 0, 1), u=(1, 0, 0)):
        s.o = Vector(o); s.w = Vector(w).normalized()
        u = Vector(u); u = (u - s.w * u.dot(s.w)).normalized()
        s.u = u; s.v = s.w.cross(u)
    def p(s, t, x=0.0, y=0.0):
        return tuple(s.o + s.w * t + s.u * x + s.v * y)
    def rp(s, t, r, a):
        return s.p(t, r * math.cos(a), r * math.sin(a))

def lathe(mb, ax, prof, n, cols, rot=0.0, cap_start=None, cap_end=None):
    """surface of revolution around ax.w. prof = [(t, r), ...] walked in +t order: outward normal = (dt, -dr)"""
    rings = [[ax.rp(t, r, rot + 2 * math.pi * i / n) for i in range(n)] for (t, r) in prof]
    for k in range(len(prof) - 1):
        (t0, r0), (t1, r1) = prof[k], prof[k + 1]
        dt, dr = t1 - t0, r1 - r0
        ln = math.hypot(dt, dr)
        if ln < 1e-9:
            continue
        nr, nt = dt / ln, -dr / ln
        for i in range(n):
            j = (i + 1) % n
            am = rot + 2 * math.pi * (i + 0.5) / n
            rad = ax.u * math.cos(am) + ax.v * math.sin(am)
            hint = tuple(rad * nr + ax.w * nt)
            if callable(cols):
                c = cols(k, i)
            elif isinstance(cols, (list, tuple)):
                c = cols[k % len(cols)]
            else:
                c = cols
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], c, hint=hint)
    if cap_start:
        mb.face(rings[0], cap_start, hint=tuple(-ax.w))
    if cap_end:
        mb.face(rings[-1], cap_end, hint=tuple(ax.w))

def annulus(mb, ax, ro, ri, t0, t1, n, col, col_in=None):
    lathe(mb, ax, [(t0, ri), (t0, ro), (t1, ro), (t1, ri), (t0, ri)], n, [col, col, col, col_in or col])

def prism_poly(mb, ax, poly, t0, t1, color, top=True, bottom=True, wall=None):
    P0 = [ax.p(t0, x, y) for x, y in poly]
    P1 = [ax.p(t1, x, y) for x, y in poly]
    m = len(poly)
    cx = sum(x for x, _ in poly) / m; cy = sum(y for _, y in poly) / m
    if top:
        mb.face(P1, color, hint=tuple(ax.w))
    if bottom:
        mb.face(P0, color, hint=tuple(-ax.w))
    for i in range(m):
        j = (i + 1) % m
        mb.face([P0[i], P0[j], P1[j], P1[i]], wall or color, away=ax.p((t0 + t1) / 2, cx, cy))

def fin(mb, ax, ang, poly, th, color):
    """flat plate containing the axis; poly = [(radial, t)]"""
    ur = ax.u * math.cos(ang) + ax.v * math.sin(ang)
    ut = ax.w.cross(ur)
    P = [ax.o + ax.w * t + ur * r for (r, t) in poly]
    pf = [tuple(p + ut * th / 2) for p in P]
    pb = [tuple(p - ut * th / 2) for p in P]
    cen = sum(P, Vector()) / len(P)
    mb.face(pf, color, hint=tuple(ut))
    mb.face(pb, color, hint=tuple(-ut))
    for i in range(len(P)):
        j = (i + 1) % len(P)
        mb.face([pf[i], pf[j], pb[j], pb[i]], color, away=tuple(cen))

def hull_into(mb, pts, c, color):
    bm = bmesh.new()
    vs = [bm.verts.new(p) for p in pts]
    res = bmesh.ops.convex_hull(bm, input=vs)
    for f in [g for g in res["geom"] if isinstance(g, bmesh.types.BMFace)]:
        mb.face([tuple(v.co) for v in f.verts], color, away=c)
    bm.free()

# ---------------------------------------------------------------- rockets
def rocket_body(mb, ax, L_, R_, body, band, nose, n=8, fin_col=None, th=0.03):
    sl, sr = L_ / 1.4, R_ / 0.15
    raw = [(-0.70, 0.115), (-0.62, 0.085), (-0.55, 0.15), (-0.20, 0.15), (0.10, 0.15), (0.40, 0.15), (0.50, 0.125), (0.60, 0.075), (0.68, 0.03), (0.70, 0.0)]
    prof = [(t * sl, r * sr) for t, r in raw]
    lathe(mb, ax, prof, n, [METAL, GRAY, body, band, body, nose, nose, nose, nose], cap_start=BLACK)
    fp = [(r * sr, t * sl) for r, t in [(0.12, -0.28), (0.26, -0.54), (0.26, -0.68), (0.12, -0.62)]]
    for k in range(4):
        fin(mb, ax, math.pi / 2 * k, fp, th * sr, fin_col or band)

def homing_body(mb, ax, L_, R_, n=8, body=C_HOMING, th=0.03):
    sl, sr = L_ / 1.4, R_ / 0.15
    raw = [(-0.70, 0.115), (-0.62, 0.085), (-0.55, 0.15), (0.05, 0.15), (0.18, 0.15), (0.34, 0.15), (0.34, 0.17), (0.40, 0.17), (0.40, 0.145),
           (0.47, 0.135), (0.55, 0.11), (0.62, 0.075), (0.67, 0.04), (0.70, 0.0)]
    prof = [(t * sl, r * sr) for t, r in raw]
    lathe(mb, ax, prof, n, [METAL, GRAY, body, WHITE, body, METAL, METAL, METAL, GLASS, GLASS, GLASS, GLASS, GLASS], cap_start=BLACK)
    mid = [(r * sr, t * sl) for r, t in [(0.12, 0.02), (0.27, -0.05), (0.27, -0.17), (0.12, -0.24)]]
    for k in range(4):
        fin(mb, ax, math.pi / 2 * k, mid, th * sr, WHITE)
    tail = [(r * sr, t * sl) for r, t in [(0.12, -0.40), (0.24, -0.56), (0.24, -0.66), (0.12, -0.62)]]
    for k in range(4):
        fin(mb, ax, math.pi / 4 + math.pi / 2 * k, tail, th * sr, METAL)
    # short antenna on the +v side
    an = Ax(ax.p(0.26 * sl), ax.v, ax.u)
    lathe(mb, an, [(0.12 * sr, 0.014 * sr), (0.36 * sr, 0.014 * sr)], 4, METAL, rot=math.pi / 4, cap_end=METAL)

def rocket():
    mb = MB()
    rocket_body(mb, Ax((0, 0, 0), (0, -1, 0), (1, 0, 0)), 1.4, 0.15, WHITE, C_ROCKET, GRAY, n=8)
    return mb

def homing_rocket():
    mb = MB()
    homing_body(mb, Ax((0, 0, 0), (0, -1, 0), (1, 0, 0)), 1.4, 0.15, n=8)
    return mb

# ---------------------------------------------------------------- mine / oil / shock
def mine():
    mb = MB()
    ax = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))
    prof = [(0, 0.45), (0.05, 0.45), (0.09, 0.38), (0.10, 0.30), (0.10, 0.17), (0.12, 0.16), (0.14, 0.12), (0.15, 0.06), (0.15, 0.0)]
    lathe(mb, ax, prof, 16, [METAL, METAL, METAL, GRAY, C_MINE, C_MINE, C_MINE, C_MINE])
    for k in range(8):
        a = math.radians(22.5 + 45 * k)
        sp = Ax((0.40 * math.cos(a), 0.40 * math.sin(a), 0.05), (0, 0, 1), (1, 0, 0))
        lathe(mb, sp, [(0, 0.04), (0.10, 0.0)], 6, GRAY)
    return mb

def oil_slick():
    mb = MB()
    N = 72
    rng = random.Random(11)
    ph = [rng.uniform(0, 6.283) for _ in range(4)]
    vals = [1 + 0.045 * math.cos(2 * a + ph[0]) + 0.03 * math.cos(3 * a + ph[1]) + 0.02 * math.cos(5 * a + ph[2]) + 0.012 * math.cos(7 * a + ph[3])
            for a in [2 * math.pi * i / N for i in range(N)]]
    m = max(vals)
    R = [4.5 * v / m for v in vals]
    xs = [R[i] * math.cos(2 * math.pi * i / N) for i in range(N)]; ys = [R[i] * math.sin(2 * math.pi * i / N) for i in range(N)]
    kk = 9.0 / max(max(xs) - min(xs), max(ys) - min(ys))        # the larger bbox side is exactly 9 m
    R = [r * kk for r in R]
    fr = [(0.985, 0.03), (0.88, 0.04), (0.72, 0.04), (0.55, 0.04), (0.38, 0.04), (0.2, 0.04)]
    spots = [(-1.5, 1.0, 0.9), (1.8, -0.8, 0.7), (0.3, -2.3, 0.55), (-0.5, 2.4, 0.45), (2.5, 1.7, 0.35), (-2.6, -1.2, 0.5)]
    def pt(i, f, z):
        a = 2 * math.pi * i / N
        return (R[i] * f * math.cos(a), R[i] * f * math.sin(a), z)
    def col_for(q, k, i):
        xc = sum(p[0] for p in q) / len(q); yc = sum(p[1] for p in q) / len(q)
        for sx, sy, sr in spots:
            if (xc - sx) ** 2 + (yc - sy) ** 2 < sr * sr:
                return SPOT
        if k == 0:
            return BLACK
        return C_OIL
    for i in range(N):
        j = (i + 1) % N
        am = 2 * math.pi * (i + 0.5) / N
        mb.face([pt(i, 1.0, 0.0), pt(j, 1.0, 0.0), pt(j, *fr[0]), pt(i, *fr[0])], BLACK, hint=(math.cos(am), math.sin(am), 0))
        for k in range(len(fr) - 1):
            q = [pt(i, *fr[k]), pt(j, *fr[k]), pt(j, *fr[k + 1]), pt(i, *fr[k + 1])]
            mb.face(q, col_for(q, k, i), hint=(0, 0, 1))
        q = [pt(i, *fr[-1]), pt(j, *fr[-1]), (0, 0, 0.04)]
        mb.face(q, col_for(q, len(fr) - 1, i), hint=(0, 0, 1))
    return mb

def shock_ring():
    mb = MB()
    ax = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))
    lathe(mb, ax, [(-0.015, 0.44), (-0.015, 0.50), (0.015, 0.50), (0.015, 0.47), (0.015, 0.44), (-0.015, 0.44)], 48,
          [C_SHOCK, C_SHOCK, C_SHOCK, SHOCK_L, SHOCK_L])
    return mb

# ---------------------------------------------------------------- shield bubble (hex lattice)
extra_info = {}

def shield_bubble():
    mb = MB()
    phi = (1 + 5 ** 0.5) / 2
    V = [Vector(v).normalized() for v in [(-1, phi, 0), (1, phi, 0), (-1, -phi, 0), (1, -phi, 0), (0, -1, phi), (0, 1, phi), (0, -1, -phi), (0, 1, -phi),
                                           (phi, 0, -1), (phi, 0, 1), (-phi, 0, -1), (-phi, 0, 1)]]
    F0 = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2),
          (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    f = 3
    verts, vidx, faces = [], {}, []
    def vid(p):
        p = p.normalized()
        k = (round(p.x, 5), round(p.y, 5), round(p.z, 5))
        if k not in vidx:
            vidx[k] = len(verts); verts.append(p)
        return vidx[k]
    for (a, b, c) in F0:
        A, B, C = V[a], V[b], V[c]
        P = lambda i, j: vid(A + (B - A) * (i / f) + (C - A) * (j / f))
        for i in range(f):
            for j in range(f - i):
                faces.append((P(i, j), P(i + 1, j), P(i, j + 1)))
                if i + j < f - 1:
                    faces.append((P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)))
    assert len(verts) == 92 and len(faces) == 180, (len(verts), len(faces))
    SC = Vector((2.3, 3.0, 1.5))
    cen = [((verts[a] + verts[b] + verts[c]) / 3).normalized() for (a, b, c) in faces]
    cen = [Vector((c.x * SC.x, c.y * SC.y, c.z * SC.z)) for c in cen]
    em = {}
    for fi, (a, b, c) in enumerate(faces):
        for e in ((a, b), (b, c), (c, a)):
            em.setdefault((min(e), max(e)), []).append(fi)
    rods = []
    for e, fl in em.items():
        assert len(fl) == 2
        P_, Q_ = cen[fl[0]], cen[fl[1]]
        rods.append(((P_ + Q_) / 2, P_, Q_, fl[0], fl[1]))
    rods.sort(key=lambda r: r[0].z)
    MAXR = 240                       # 6 tris per rod -> 1440 tris; the lowest rods (under the car) are dropped
    dropped = len(rods) - MAXR
    rods = rods[len(rods) - MAXR:]
    RAD, EXT = 0.085, 0.10
    # edge colouring: rods that meet in a node get different radial offsets (>= 3.1 cm apart) so their inner faces are never coplanar
    nodes = {}
    for ri, r in enumerate(rods):
        nodes.setdefault(r[3], []).append(ri); nodes.setdefault(r[4], []).append(ri)
    nbr = [set() for _ in rods]
    for lst in nodes.values():
        for a_ in lst:
            for b_ in lst:
                if a_ != b_:
                    nbr[a_].add(b_)
    order, seen = [], set()
    for st in range(len(rods)):
        if st in seen:
            continue
        q_ = [st]; seen.add(st)
        while q_:
            c_ = q_.pop(0); order.append(c_)
            for nb in sorted(nbr[c_]):
                if nb not in seen:
                    seen.add(nb); q_.append(nb)
    def colour(kmax):
        col = {}
        steps = [0]
        sys.setrecursionlimit(10000)
        def go(idx):
            if idx == len(order):
                return True
            steps[0] += 1
            if steps[0] > 400000:
                return False
            e = order[idx]
            used = {col[n] for n in nbr[e] if n in col}
            for c_ in range(kmax):
                if c_ not in used:
                    col[e] = c_
                    if go(idx + 1):
                        return True
                    del col[e]
            return False
        return col if go(0) else None
    col = colour(3)
    ncol = 3
    if col is None:
        col = colour(4); ncol = 4
    extra_info["shield_edge_colours"] = ncol
    for ri, (mid, P_, Q_, fa_, fb_) in enumerate(rods):
        o_ = Vector((mid.x / SC.x, mid.y / SC.y, mid.z / SC.z)).normalized()
        off = o_ * (0.055 * col[ri])
        P_ = P_ + off; Q_ = Q_ + off
        d = Q_ - P_
        ln = d.length
        dn = d / ln
        o = Vector((mid.x / SC.x, mid.y / SC.y, mid.z / SC.z)).normalized()
        u = o - dn * o.dot(dn)
        if u.length < 1e-6:
            u = Vector((0, 0, 1)) - dn * dn.z
        ax = Ax(P_ - dn * EXT, dn, u)
        lathe(mb, ax, [(0, RAD), (ln + 2 * EXT, RAD)], 3, lambda k, i: SHIELD_L if i == 0 else C_SHIELD)
    return mb, dropped

# ---------------------------------------------------------------- pickup box (open cage)
def pickup_box():
    mb = MB()
    h, ch, cc, hw = 0.12, 0.05, 0.58, 0.06
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                c = (sx * cc, sy * cc, sz * cc)
                pts = []
                for ex in (-1, 1):
                    for ey in (-1, 1):
                        for ez in (-1, 1):
                            for pm in ((h, h, h - ch), (h, h - ch, h), (h - ch, h, h)):
                                pts.append(Vector((c[0] + ex * pm[0], c[1] + ey * pm[1], c[2] + ez * pm[2])))
                hull_into(mb, pts, c, LIGHT)
    axes = [((1, 0, 0), (0, 1, 0)), ((0, 1, 0), (0, 0, 1)), ((0, 0, 1), (1, 0, 0))]
    for w, u in axes:
        wv = Vector(w)
        others = [i for i in range(3) if abs(wv[i]) < 0.5]
        for s1 in (-1, 1):
            for s2 in (-1, 1):
                o = [0.0, 0.0, 0.0]
                o[others[0]] = s1 * cc; o[others[1]] = s2 * cc
                bx = Ax(o, w, u)
                # bars end inside the corner hulls but stop short of the corner centre (|t| <= cc - hw - 5 mm): the three bars
                # meeting at a corner used to run to cc, so their outer faces overlapped coplanar inside the hull (48 hidden pairs)
                be = cc - hw - 0.005
                lathe(mb, bx, [(-be, hw * math.sqrt(2)), (be, hw * math.sqrt(2))], 4, WHITE, rot=math.pi / 4)
    return mb

# ---------------------------------------------------------------- icons
def icon_rocket():
    mb = MB()
    rocket_body(mb, Ax((0, 0, 0), (0, 0, 1), (1, 0, 0)), 0.8, 0.15, C_ROCKET, WHITE, WHITE, n=10, fin_col=C_ROCKET, th=0.05)
    return mb

def icon_homing():
    mb = MB()
    rocket_body(mb, Ax((0, 0, 0), (1, 0, 1), (0, 1, 0)), 0.62, 0.09, C_HOMING, WHITE, WHITE, n=8, fin_col=C_HOMING, th=0.06)
    annulus(mb, Ax((0, 0, 0), (0, 1, 0), (1, 0, 0)), 0.40, 0.33, -0.07, 0.07, 24, C_HOMING, WHITE)
    for z0, z1 in ((0.20, 0.36), (-0.36, -0.20)):
        mb.box(-0.025, 0.025, -0.038, 0.038, z0, z1, METAL)
    for x0, x1 in ((0.20, 0.36), (-0.36, -0.20)):
        mb.box(x0, x1, -0.038, 0.038, -0.025, 0.025, METAL)
    return mb

def icon_gun():
    mb = MB()
    ax = Ax((0, 0, 0), (0, -1, 0), (1, 0, 0))     # t grows towards -Y (muzzle)
    lathe(mb, ax, [(-0.40, 0), (-0.40, 0.20), (-0.36, 0.22), (0.05, 0.22), (0.05, 0.0)], 10, [GRAY, C_GUN, C_GUN, C_GUN])
    for k in range(6):
        a = 2 * math.pi * k / 6
        b = Ax(ax.p(0.0, 0.12 * math.cos(a), 0.12 * math.sin(a)), ax.w, ax.u)
        lathe(mb, b, [(-0.0, 0.045), (0.40, 0.045)], 6, GRAY, cap_end=METAL)
    lathe(mb, ax, [(0.30, 0.0), (0.30, 0.19), (0.34, 0.19), (0.34, 0.0)], 10, C_GUN)
    mb.box(-0.06, 0.06, 0.10, 0.24, -0.34, -0.15, METAL)
    mb.box(-0.09, 0.09, 0.18, 0.36, 0.14, 0.30, METAL)
    return mb

def icon_mine():
    mb = MB()
    ax = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))
    lathe(mb, ax, [(-0.12, 0.36), (0.0, 0.36), (0.06, 0.28), (0.06, 0.0)], 16, [C_MINE, C_MINE, C_MINE], cap_start=METAL)
    for k in range(8):
        a = math.radians(45 * k)
        th = math.radians(18)
        w = (math.sin(th) * math.cos(a), math.sin(th) * math.sin(a), math.cos(th))
        sp = Ax((0.21 * math.cos(a), 0.21 * math.sin(a), 0.02), w, (1, 0, 0))
        lathe(mb, sp, [(0, 0.07), (0.28, 0.0)], 6, GRAY)
    lathe(mb, Ax((0, 0, 0.0), (0, 0, 1), (1, 0, 0)), [(0.0, 0.09), (0.36, 0.0)], 6, GRAY)
    return mb

def icon_oil():
    mb = MB()
    ax = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))
    raw = [(0.40, 0), (0.34, .03), (0.26, .07), (0.18, .12), (0.10, .18), (0.02, .24), (-0.06, .28), (-0.14, .30), (-0.22, .28), (-0.30, .22), (-0.36, .13), (-0.40, 0)]
    prof = [(t, r * 1.2) for t, r in reversed(raw)]
    lathe(mb, ax, prof, 12, lambda k, i: OIL_HL if (i in (8, 9) and 3 <= k <= 6) else C_OIL)
    return mb

def icon_shock():
    mb = MB()
    ax = Ax((0, 0, 0), (0, 1, 0), (1, 0, 0))
    for ro, ri in ((0.40, 0.33), (0.28, 0.21), (0.16, 0.09)):
        annulus(mb, ax, ro, ri, -0.05, 0.05, 24, C_SHOCK, SHOCK_L)
    lathe(mb, ax, [(-0.05, 0.0), (-0.05, 0.05), (0.05, 0.05), (0.05, 0.0)], 8, [C_SHOCK, SHOCK_L, C_SHOCK])
    return mb

def icon_nitro():
    mb = MB()
    ax = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))
    prof = [(-0.40, 0), (-0.40, 0.12), (-0.37, 0.16), (-0.34, 0.17), (-0.22, 0.17), (-0.22, 0.18), (-0.12, 0.18), (-0.12, 0.17), (0.04, 0.17),
            (0.08, 0.13), (0.10, 0.07), (0.10, 0.05), (0.15, 0.05)]
    lathe(mb, ax, prof, 12, [C_NITRO] * 4 + [WHITE] * 3 + [C_NITRO] * 3 + [METAL] * 2)
    lathe(mb, ax, [(0.15, 0.08), (0.20, 0.13), (0.27, 0.12), (0.33, 0.07), (0.38, 0.03), (0.40, 0.0)], 8, [WHITE, FLAME, FLAME, C_NITRO, C_NITRO], cap_start=WHITE)
    return mb

def icon_shield():
    mb = MB()
    ax = Ax((0, 0, 0), (0, -1, 0), (1, 0, 0))     # polygon in the XZ plane, front = -Y
    poly = [(-0.34, 0.38), (0.0, 0.32), (0.34, 0.38), (0.36, 0.06), (0.24, -0.20), (0.0, -0.40), (-0.24, -0.20), (-0.36, 0.06)]
    prism_poly(mb, ax, poly, -0.06, 0.06, C_SHIELD, wall=SHIELD_L)
    emb = [(x * 0.6, y * 0.6 - 0.02) for x, y in poly]
    prism_poly(mb, ax, emb, 0.06, 0.10, WHITE, top=True, bottom=False)
    prism_poly(mb, ax, emb, -0.10, -0.06, WHITE, top=False, bottom=True)
    return mb


# ---------------------------------------------------------------- EMP icon + mystery icon
def ext_poly(mb, poly, y0, y1, cap_col, wall_col, chamfer=None):
    """closed prism of a simple CCW polygon given in (x, z); extruded along Y from y0 (front, -Y side) to y1. (non-convex safe: wall normals from the 2D outline)"""
    m = len(poly)
    mb.face([(x, y0, z) for x, z in poly], cap_col, hint=(0, -1, 0))
    mb.face([(x, y1, z) for x, z in poly], cap_col, hint=(0, 1, 0))
    for i in range(m):
        j = (i + 1) % m
        dx, dz = poly[j][0] - poly[i][0], poly[j][1] - poly[i][1]
        mb.face([(poly[i][0], y0, poly[i][1]), (poly[j][0], y0, poly[j][1]), (poly[j][0], y1, poly[j][1]), (poly[i][0], y1, poly[i][1])], wall_col, hint=(dz, 0, -dx))

def icon_emp():
    mb = MB()
    chip = [(-0.19, -0.25), (0.19, -0.25), (0.25, -0.19), (0.25, 0.19), (0.19, 0.25), (-0.19, 0.25), (-0.25, 0.19), (-0.25, -0.19)]
    ext_poly(mb, chip, -0.06, 0.06, C_EMP, SPOT)
    for p in (-0.16, -0.055, 0.055, 0.16):
        mb.box(0.24, 0.34, -0.025, 0.025, p - 0.025, p + 0.025, GRAY)
        mb.box(-0.34, -0.24, -0.025, 0.025, p - 0.025, p + 0.025, GRAY)
        mb.box(p - 0.025, p + 0.025, -0.025, 0.025, 0.24, 0.34, GRAY)
        mb.box(p - 0.025, p + 0.025, -0.025, 0.025, -0.34, -0.24, GRAY)
    bolt = [(0.05, 0.38), (-0.17, -0.04), (-0.03, -0.04), (-0.12, -0.38), (0.20, 0.07), (0.07, 0.07), (0.17, 0.38)]
    ext_poly(mb, bolt, -0.095, 0.095, EMP_L, EMP_L)
    return mb

def _stroke(center, hw, capn=4):
    n = len(center)
    def nrm(a, b):
        dx, dz = b[0] - a[0], b[1] - a[1]
        l = math.hypot(dx, dz)
        return (dx / l, dz / l)
    T = [nrm(center[i], center[i + 1]) for i in range(n - 1)]
    L, R = [], []
    for i in range(n):
        if i == 0:
            t = T[0]; sc = 1.0
        elif i == n - 1:
            t = T[-1]; sc = 1.0
        else:
            a, b = T[i - 1], T[i]
            na, nb = (-a[1], a[0]), (-b[1], b[0])
            nx, nz = na[0] + nb[0], na[1] + nb[1]
            l = math.hypot(nx, nz)
            nx, nz = nx / l, nz / l
            sc = 1.0 / (nx * nb[0] + nz * nb[1])
            L.append((center[i][0] + nx * hw * sc, center[i][1] + nz * hw * sc))
            R.append((center[i][0] - nx * hw * sc, center[i][1] - nz * hw * sc))
            continue
        nx, nz = -t[1], t[0]
        L.append((center[i][0] + nx * hw, center[i][1] + nz * hw))
        R.append((center[i][0] - nx * hw, center[i][1] - nz * hw))
    te, ts = T[-1], T[0]
    ne, ns = (-te[1], te[0]), (-ts[1], ts[0])
    ce, cs = center[-1], center[0]
    capE = [(ce[0] + hw * (ne[0] * math.cos(math.pi * k / capn) + te[0] * math.sin(math.pi * k / capn)),
             ce[1] + hw * (ne[1] * math.cos(math.pi * k / capn) + te[1] * math.sin(math.pi * k / capn))) for k in range(1, capn)]
    capS = [(cs[0] + hw * (-ns[0] * math.cos(math.pi * k / capn) - ts[0] * math.sin(math.pi * k / capn)),
             cs[1] + hw * (-ns[1] * math.cos(math.pi * k / capn) - ts[1] * math.sin(math.pi * k / capn))) for k in range(1, capn)]
    poly = L + capE + R[::-1] + capS
    ar = sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly)))
    return poly if ar > 0 else poly[::-1]

def icon_mystery():
    mb = MB()
    cen = [(0.20 * math.cos(math.radians(a)), 0.17 + 0.20 * math.sin(math.radians(a))) for a in range(195, -46, -15)]
    cen += [(0.0, -0.045), (0.0, -0.14)]
    HW, TH, CH = 0.09, 0.10, 0.022
    outer = _stroke(cen, HW)
    inner = _stroke(cen, HW - CH)
    rd, zd = 0.09, -0.375
    zs = [p[1] for p in outer] + [zd - rd]
    zs += [max(p[1] for p in outer)]
    zmid = (max(p[1] for p in outer) + (zd - rd)) / 2
    height = max(p[1] for p in outer) - (zd - rd)
    s = 0.78 / height
    tf = lambda q: [((x * s), (z - zmid) * s) for x, z in q]
    outer, inner = tf(outer), tf(inner)
    T, C = TH * s, CH * s
    m = len(outer)
    mb.face([(x, -T, z) for x, z in inner], WHITE, hint=(0, -1, 0))
    mb.face([(x, T, z) for x, z in inner], WHITE, hint=(0, 1, 0))
    for i in range(m):
        j = (i + 1) % m
        dx, dz = outer[j][0] - outer[i][0], outer[j][1] - outer[i][1]
        mb.face([(outer[i][0], -(T - C), outer[i][1]), (outer[j][0], -(T - C), outer[j][1]), (outer[j][0], T - C, outer[j][1]), (outer[i][0], T - C, outer[i][1])], WHITE, hint=(dz, 0, -dx))
        for sy in (-1, 1):
            q = [(outer[i][0], sy * (T - C), outer[i][1]), (outer[j][0], sy * (T - C), outer[j][1]), (inner[j][0], sy * T, inner[j][1]), (inner[i][0], sy * T, inner[i][1])]
            mb.face(q, LIGHT, hint=(dz, sy, -dx))
    r, c = rd * s, CH * s
    ax = Ax((0, 0, (zd - zmid) * s), (0, -1, 0), (1, 0, 0))
    lathe(mb, ax, [(-T, r - c), (-T + c, r), (T - c, r), (T, r - c)], 16, [LIGHT, WHITE, LIGHT], cap_start=WHITE, cap_end=WHITE)
    return mb

MODELS = [("PickupBox", pickup_box), ("Icon_Rocket", icon_rocket), ("Icon_Homing", icon_homing), ("Icon_Gun", icon_gun), ("Icon_Mine", icon_mine),
          ("Icon_Oil", icon_oil), ("Icon_Shockwave", icon_shock), ("Icon_Nitro", icon_nitro), ("Icon_Shield", icon_shield),
          ("Rocket", rocket), ("HomingRocket", homing_rocket), ("Mine", mine), ("OilSlick", oil_slick), ("ShieldBubble", None), ("ShockRing", shock_ring),
          ("Icon_Emp", icon_emp), ("Icon_Mystery", icon_mystery)]

def export_one(ob):
    keep = ob.location.copy()
    ob.location = (0, 0, 0)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    path = os.path.join(OUT_DIR, ob.name[5:] + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type='FACE',
                             add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
    ob.location = keep
    return path

if __name__ == "__main__":
    os.makedirs(OUT_DIR, exist_ok=True)
    L.new_scene()
    INFO, objs, extra = {}, [], {}
    for idx, (name, fn) in enumerate(MODELS):
        if name == "ShieldBubble":
            mb, dropped = shield_bubble()
            extra["shield_rods_dropped"] = dropped; extra.update(extra_info)
        else:
            mb = fn()
        x = {"OilSlick": 90.0, "ShieldBubble": 110.0, "Icon_Emp": 130.0, "Icon_Mystery": 136.0}.get(name, 6.0 * idx)
        ob = mb.build("DECO_" + name, loc=(x, 0, 0))
        objs.append((ob, x))
    # exact size for the shield (rod thickness included): non-uniform scale of the vertices, bbox centred on the origin
    for ob, x in objs:
        if ob.name == "DECO_ShieldBubble":
            vs = [v.co.copy() for v in ob.data.vertices]
            lo = [min(c[i] for c in vs) for i in range(3)]; hi = [max(c[i] for c in vs) for i in range(3)]
            tgt = (4.6, 6.0, 3.0) if False else (4.6, 6.0, 3.0)
            # X = width 4.6, Y = length 6.0, Z = height 3.0 (nodes were built with scale (2.3, 3.0, 1.5))
            for v in ob.data.vertices:
                for i in range(3):
                    v.co[i] = (v.co[i] - (lo[i] + hi[i]) / 2) * (tgt[i] / (hi[i] - lo[i]))
            ob.data.update()
    bpy.context.view_layer.update()
    for ob, x in objs:
        vs = [v.co for v in ob.data.vertices]
        bb = [(min(c[i] for c in vs), max(c[i] for c in vs)) for i in range(3)]
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        INFO[ob.name[5:]] = {"size_xyz": [round(b - a, 4) for a, b in bb], "bbox": [[round(a, 4), round(b, 4)] for a, b in bb], "tris": tris,
                             "bbox_centre": [round((a + b) / 2, 4) for a, b in bb], "origin": [round(c - (x if i == 0 else 0), 4) for i, c in enumerate(ob.location)],
                             "scale": [round(c, 4) for c in ob.scale], "faces": len(ob.data.polygons)}
    new = L.finish(OUT_BLEND)
    paths = {}
    # WEAPONS_KEYS="PickupBox,Mine" -> export only these FBX (the .blend still holds every model)
    only = [k.strip() for k in os.environ.get("WEAPONS_KEYS", "").split(",") if k.strip()]
    for ob, x in objs:
        if only and ob.name[5:] not in only:
            continue
        paths[ob.name[5:]] = export_one(ob)
    INFO["_palette_new_cells"] = new
    INFO["_fbx"] = {ob.name[5:]: os.path.getsize(os.path.join(OUT_DIR, ob.name[5:] + ".fbx")) for ob, x in objs if os.path.exists(os.path.join(OUT_DIR, ob.name[5:] + ".fbx"))}
    INFO["_extra"] = extra
    json.dump(INFO, open(BASE + r"\ArtSource\Weapons\_build\weapons_info.json", "w", encoding="utf-8"))
    print("WEAPONS_INFO " + json.dumps(INFO))
