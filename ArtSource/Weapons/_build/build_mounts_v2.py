
# The kits a car carries while it holds a power-up (combat race): the 9 old Mount_* models rebuilt and the 9 later ones.
#   build + export : blender -b --factory-startup --python build_mounts_v2.py
#   options (after "--"): --dry (no .blend, no FBX)   --check (re-import every FBX and measure it)
#                         --sheet (contact sheets)     --out <dir> (where --check / --sheet write; default: the temp dir)
# Same conventions as build_mounts.py: a DECO_<Key> mesh, metres, Z up, scale 1, the car's nose is Blender -Y.
#   roof kits: origin = the base centre on the roof.   tail kits: origin on the tail, they hang out towards +Y.
#   The game turns the WHOLE model about its origin to aim it (Modes/CombatKit.cs), so the kits that turn stand on a
#   round turntable.
# Moving parts: what the game animates when the kit is used (a barrel cluster that spins, a pod that recoils, a gate
#   that swings) is built inside "with mb.part(name, pivot)": a child mesh of the DECO_<Key> object, named
#   <Key without Mount_>_<name> (Gun_Barrels, Shield_Claw0 ...), its origin on the pivot and its axes those of the
#   transform (mb.xf) it was opened in. CombatKit.cs finds them by that name and moves them from their rest pose;
#   a part's local Blender (x, y, z) is Unity's local (-x, z, -y). Change a name or a pivot here and there together.
#   parent= names the part it rides (the barrels ride the gun): in the file both hang on the kit, the game hangs one
#   on the other (CombatKit.Riders).
# Palette: only colours that are already in city_palette.png. A colour that is not there falls back to the nearest
# cell that is (never a new cell: other builds run at the same time), and the file is never rewritten.
import sys, os, math, json, hashlib, tempfile
from contextlib import contextmanager
import bpy, bmesh
from mathutils import Vector, Matrix, Euler
BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
sys.path.insert(0, BASE + r"\ArtSource\Weapons\_build")
sys.path.insert(0, BASE + r"\ArtSource\Arenas\_build")
import build_weapons as W                      # guarded by __main__: importing it builds nothing
from build_weapons import Ax, lathe, annulus, prism_poly, rocket_body, export_one, fin
import arena_lib as L
from arena_lib import MB

OUT_BLEND = BASE + r"\ArtSource\Weapons\Mounts_v2.blend"
OUT_DIR = W.OUT_DIR

# ---------------------------------------------------------------- colours (all of them palette cells)
C_ROCKET, C_HOMING, C_GUN, C_MINE = W.C_ROCKET, W.C_HOMING, W.C_GUN, W.C_MINE
C_OIL, C_SHOCK, C_NITRO, C_SHIELD = W.C_OIL, W.C_SHOCK, W.C_NITRO, W.C_SHIELD
C_EMP, EMP_L, SHOCK_L, SHIELD_L, OIL_HL = W.C_EMP, W.EMP_L, W.SHOCK_L, W.SHIELD_L, W.OIL_HL
# the later nine: the cells the icons use for Weapons.Color (build_icons_new.py)
C_TELE, C_LEADER, C_HOOK = "4aa58e", "f2c726", "c9cdd2"
C_GHOST, C_SMOKE, C_FAKE = "bfeafa", "8a8d92", "ff73b3"
C_JUMP, C_THIEF, C_MIRROR = "8fc35a", "ff2bd6", "d2fcff"
METAL, GRAY, WHITE, BLACK, LIGHT = W.METAL, W.GRAY, W.WHITE, W.BLACK, W.LIGHT
IRON, GUNM, STEEL, STEEL_L, SILVER = "3a3a40", "4d4d52", "62626a", "9aa0a8", "b6bdc4"
RUBBER, RED, HAZ, GLASS, COPPER, COPPER_D, BRASS = "18181a", "e61a1a", "f5cc1a", "bff3ff", "c46a45", "b5553c", "a38d3e"

# ---------------------------------------------------------------- palette guard
PAL_MISS = {}
_TABLE = {}

def _safe_cell_of(hexstr):
    h = hexstr.lower().lstrip("#")
    c = L._P["cache"].get(h)
    if c:
        return c
    if not _TABLE:
        for cy in range(16):
            for cx in range(16):
                rgb = L._cellpx(cx, cy)[:3]
                if rgb != (128, 128, 128):          # a free cell: another build may claim it
                    _TABLE.setdefault(rgb, (cx, cy))
    rgb = tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
    found = _TABLE.get(rgb)
    if found is None:
        near = min(_TABLE, key=lambda q: sum((a - b) ** 2 for a, b in zip(q, rgb)))
        found = _TABLE[near]
        PAL_MISS[h] = "%02x%02x%02x" % near
    L._P["cache"][h] = found
    return found

L.cell_of = _safe_cell_of           # MB.face looks the name up in arena_lib at call time

def _md5(path):
    return hashlib.md5(open(path, "rb").read()).hexdigest()

# ---------------------------------------------------------------- builder with a transform stack
class KB(MB):
    def __init__(s):
        super().__init__()
        s._m = [Matrix.Identity(4)]
        s.parts = {}                    # name -> [MB, its frame in the kit's space, the part it hangs on (or None)]
        s._cur = None

    @contextmanager
    def part(s, name, pivot=(0, 0, 0), parent=None):
        """what is built inside goes to the moving part `name`: its frame is the current transform, moved to pivot
        (given in that transform). Opening a part again adds to it (its frame stays as first given)."""
        if name not in s.parts:
            s.parts[name] = [MB(), s._m[-1] @ Matrix.Translation(Vector(pivot)), parent]
        prev, s._cur = s._cur, s.parts[name][0]
        try:
            yield
        finally:
            s._cur = prev

    def face(s, pts, color, hint=None, away=None):
        if len(s._m) > 1:
            m = s._m[-1]
            r = m.to_3x3()
            pts = [tuple(m @ Vector(p)) for p in pts]
            if hint is not None:
                hint = tuple(r @ Vector(hint))
            if away is not None:
                away = tuple(m @ Vector(away))
        return MB.face(s._cur if s._cur is not None else s, pts, color, hint=hint, away=away)

    @contextmanager
    def xf(s, loc=(0, 0, 0), rx=0.0, ry=0.0, rz=0.0, mirror=False):
        m = Matrix.Translation(Vector(loc)) @ Euler((rx, ry, rz), "XYZ").to_matrix().to_4x4()
        if mirror:
            m = m @ Matrix.Scale(-1, 4, (1, 0, 0))
        s._m.append(s._m[-1] @ m)
        try:
            yield
        finally:
            s._m.pop()

Z = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))

def AZ(x=0.0, y=0.0, z=0.0):
    return Ax((x, y, z), (0, 0, 1), (1, 0, 0))

def AF(x=0.0, y=0.0, z=0.0):
    """t grows towards the car's nose (-Y); a polygon in this frame is (x, z)"""
    return Ax((x, y, z), (0, -1, 0), (1, 0, 0))

def AB(x=0.0, y=0.0, z=0.0):
    """t grows towards the tail (+Y)"""
    return Ax((x, y, z), (0, 1, 0), (1, 0, 0))

def AXX(x=0.0, y=0.0, z=0.0):
    """t grows towards +X; a polygon in this frame is (y, z)"""
    return Ax((x, y, z), (1, 0, 0), (0, 1, 0))

def perp(w):
    w = Vector(w).normalized()
    return Vector((1, 0, 0)) if abs(w.x) < 0.9 else Vector((0, 1, 0))

# ---------------------------------------------------------------- shape helpers
def bevp(segs, c):
    """chamfer the sharp corners of a lathe profile [(t, r, colour of the segment that leaves the point)]"""
    out, m = [], len(segs)
    for i, s in enumerate(segs):
        t, r = s[0], s[1]
        col = s[2] if len(s) > 2 else None
        if 0 < i < m - 1:
            a, b = segs[i - 1], segs[i + 1]
            d0 = (t - a[0], r - a[1]); d1 = (b[0] - t, b[1] - r)
            l0 = math.hypot(*d0); l1 = math.hypot(*d1)
            if l0 > 2.2 * c and l1 > 2.2 * c and (d0[0] * d1[0] + d0[1] * d1[1]) / (l0 * l1) < 0.5:
                out.append((t - d0[0] / l0 * c, r - d0[1] / l0 * c, col))
                out.append((t + d1[0] / l1 * c, r + d1[1] / l1 * c, col))
                continue
        out.append(s)
    return out

def lat(mb, ax, segs, n, rot=0.0, cap0=None, cap1=None, bev=0.0):
    """lathe with a colour per profile point (the segment that leaves it). Walking +t the surface looks outwards,
    -t inwards, +r towards -t, -r towards +t."""
    if bev:
        segs = bevp(segs, bev)
    prof = [(s[0], s[1]) for s in segs]
    last = segs[0][2]
    cols = []
    for s in segs[:-1]:
        if len(s) > 2 and s[2] is not None:
            last = s[2]
        cols.append(last)
    lathe(mb, ax, prof, n, cols, rot=rot, cap_start=cap0, cap_end=cap1)

def finprof(t0, t1, ri, ro, k, cf, cg):
    """k cooling fins (radius ro) on a core (ri) from t0; ends on the core at the last fin's far side"""
    p = (t1 - t0) / (2 * k + 1)
    out = []
    for i in range(k):
        a = t0 + 2 * i * p
        out += [(a, ri, cg), (a + p, ri, cf), (a + p, ro, cf), (a + 2 * p, ro, cf)]
    out.append((t0 + 2 * k * p, ri, cg))
    return out

def cyl(mb, p0, p1, r, col, n=8, r1=None, cap0=None, cap1=None, rot=0.0, u=None):
    w = Vector(p1) - Vector(p0)
    lathe(mb, Ax(p0, w, u or perp(w)), [(0.0, r), (w.length, r if r1 is None else r1)], n, col, rot=rot, cap_start=cap0, cap_end=cap1)

def disc(mb, ax, t0, t1, r, col, n=12, c=0.006, capcol=None, bevcol=None, cap0=True, cap1=True, rot=0.0):
    lat(mb, ax, [(t0, r - c, bevcol or col), (t0 + c, r, col), (t1 - c, r, bevcol or col), (t1, r - c)], n, rot=rot,
        cap0=(capcol or col) if cap0 else None, cap1=(capcol or col) if cap1 else None)

def bolt(mb, p, w, r=0.013, h=0.011, col=GRAY, n=6):
    w = Vector(w).normalized()
    lathe(mb, Ax(Vector(p) - w * 0.004, w, perp(w)), [(0.0, r), (h + 0.004, r)], n, col, cap_end=col)

def cb(mb, x0, x1, y0, y1, z0, z1, col, top=None, bottom=True, b=0.01):
    mb.box(x0, x1, y0, y1, z0, z1, col, top=top, bottom=bottom, bevel=b)

def sphere(mb, c, r, nlat, nseg, cols, w=(0, 0, 1), u=(1, 0, 0), sq=1.0):
    prof = [(-r * sq * math.cos(math.pi * k / nlat), r * math.sin(math.pi * k / nlat)) for k in range(nlat + 1)]
    lathe(mb, Ax(c, w, u), prof, nseg, cols)

def torus(mb, ax, R, r, nR, nr, cols):
    prof = [(-r * math.cos(2 * math.pi * k / nr), R + r * math.sin(2 * math.pi * k / nr)) for k in range(nr + 1)]
    lathe(mb, ax, prof, nR, cols)

def hexring(mb, ax, ro, ri, h, c, n, face, outer, inner, bevc=None, rot=0.0):
    """a flat ring with chamfered edges around ax.w (thickness 2h)"""
    bevc = bevc or face
    lat(mb, ax, [(-h + c, ri, bevc), (-h, ri + c, face), (-h, ro - c, bevc), (-h + c, ro, outer), (h - c, ro, bevc), (h, ro - c, face),
                 (h, ri + c, bevc), (h - c, ri, inner), (-h + c, ri)], n, rot=rot)

def ccw2(poly):
    a = sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly)))
    return list(poly) if a > 0 else list(poly)[::-1]

def inset(poly, d):
    m, out = len(poly), []
    def nrm(a, b):
        dx, dy = b[0] - a[0], b[1] - a[1]
        l = math.hypot(dx, dy)
        return (dy / l, -dx / l)
    for i in range(m):
        n1, n2 = nrm(poly[i - 1], poly[i]), nrm(poly[i], poly[(i + 1) % m])
        s = max(1 + n1[0] * n2[0] + n1[1] * n2[1], 0.35)
        out.append((poly[i][0] - (n1[0] + n2[0]) / s * d, poly[i][1] - (n1[1] + n2[1]) / s * d))
    return out

def extr(mb, ax, poly, t0, t1, col, wall=None, bev=0.0, bevcol=None, cap0=True, cap1=True):
    """a simple polygon (in ax's u, v plane; may be concave) pushed along ax.w from t0 to t1, cap edges chamfered by bev"""
    poly = ccw2(poly)
    m = len(poly)
    wall = wall or col
    bevcol = bevcol or wall
    P = lambda q, t: [ax.p(t, x, y) for x, y in q]
    def wn(i):
        j = (i + 1) % m
        return ax.u * (poly[j][1] - poly[i][1]) - ax.v * (poly[j][0] - poly[i][0])
    inn = inset(poly, bev) if bev > 1e-6 else poly
    a0 = t0 + bev if (bev > 1e-6 and cap0) else t0
    a1 = t1 - bev if (bev > 1e-6 and cap1) else t1
    O0, O1 = P(poly, a0), P(poly, a1)
    for i in range(m):
        j = (i + 1) % m
        mb.face([O0[i], O0[j], O1[j], O1[i]], wall, hint=tuple(wn(i)))
    I0, I1 = P(inn, t0), P(inn, t1)
    if bev > 1e-6:
        for i in range(m):
            j = (i + 1) % m
            n = wn(i).normalized()
            if cap1:
                mb.face([O1[i], O1[j], I1[j], I1[i]], bevcol, hint=tuple(n + ax.w))
            if cap0:
                mb.face([O0[i], O0[j], I0[j], I0[i]], bevcol, hint=tuple(n - ax.w))
    if cap1:
        mb.face(I1, col, hint=tuple(ax.w))
    if cap0:
        mb.face(I0, col, hint=tuple(-ax.w))

def crspline(pts, sub):
    P = [Vector(p) for p in pts]
    if sub <= 1 or len(P) < 3:
        return P
    Q = [P[0]] + P + [P[-1]]
    out = []
    for i in range(1, len(Q) - 2):
        p0, p1, p2, p3 = Q[i - 1], Q[i], Q[i + 1], Q[i + 2]
        for k in range(sub):
            t = k / sub
            out.append(0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    out.append(P[-1])
    return out

def hose(mb, pts, r, col, n=6, sub=4, cap0=None, cap1=None, colfun=None):
    """a tube along a smooth path through pts; returns its last point and direction"""
    P = crspline(pts, sub)
    m = len(P)
    T = [(P[min(i + 1, m - 1)] - P[max(i - 1, 0)]).normalized() for i in range(m)]
    u = perp(T[0])
    rings = []
    for i in range(m):
        u = (u - T[i] * u.dot(T[i])).normalized()
        v = T[i].cross(u)
        rings.append([tuple(P[i] + (u * math.cos(2 * math.pi * k / n) + v * math.sin(2 * math.pi * k / n)) * r) for k in range(n)])
    for i in range(m - 1):
        c = colfun(i, m - 1) if colfun else col
        mid = tuple((P[i] + P[i + 1]) / 2)
        for k in range(n):
            j = (k + 1) % n
            mb.face([rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]], c, away=mid)
    if cap0:
        mb.face(rings[0], cap0, hint=tuple(-T[0]))
    if cap1:
        mb.face(rings[-1], cap1, hint=tuple(T[-1]))
    return P[-1], T[-1]

def slats(mb, x0, x1, z0, z1, y, k, col=GRAY, sgn=1, back=BLACK):
    """a louvre on a wall that looks towards sgn * Y: a dark panel and k bars"""
    mb.box(x0, x1, y - 0.01 * sgn, y + 0.003 * sgn, z0, z1, back)
    p = (z1 - z0) / (2 * k + 1)
    for i in range(k):
        a = z0 + p * (2 * i + 1)
        mb.box(x0 - 0.004, x1 + 0.004, y - 0.01 * sgn, y + 0.012 * sgn, a, a + p, col)

def lamp(mb, p, w, col, r=0.014, h=0.012, n=6):
    """a little signal light: a dark collar and a coloured cap"""
    w = Vector(w).normalized()
    ax = Ax(Vector(p) - w * 0.004, w, perp(w))
    lat(mb, ax, [(0.0, r + 0.006, METAL), (0.008, r + 0.006, METAL), (0.008, r, col), (h + 0.004, r * 0.8)], n, cap1=col)

def gauge(mb, p, w, r=0.035):
    """a pressure dial: dark rim, white face, a red needle"""
    w = Vector(w).normalized()
    ax = Ax(Vector(p) - w * 0.004, w, perp(w))
    lat(mb, ax, [(0.0, r, METAL), (0.018, r, METAL), (0.018, r * 0.8, METAL), (0.012, r * 0.8)], 10, cap1=WHITE)
    nd = [ax.p(0.0135, -0.004, -r * 0.1), ax.p(0.0135, 0.004, -r * 0.1), ax.p(0.0135, r * 0.45, r * 0.55)]
    mb.face(nd, RED, hint=tuple(w))

def turret_base(mb, r=0.29, accent=GRAY, nb=8, n=16):
    """the foot of a kit that turns: a flange bolted to the roof and the slewing ring on it. Returns the deck height."""
    lat(mb, Z, [(0.0, r, METAL), (0.02, r, METAL), (0.028, r - 0.008, IRON), (0.028, r - 0.062, STEEL), (0.044, r - 0.062, accent),
                (0.058, r - 0.062, STEEL), (0.074, r - 0.062, IRON), (0.082, r - 0.07)], n, cap1=IRON)
    for k in range(nb):
        a = 2 * math.pi * (k + 0.5) / nb
        bolt(mb, ((r - 0.034) * math.cos(a), (r - 0.034) * math.sin(a), 0.028), (0, 0, 1))
    return 0.082

def base_plate(mb, hx, hy, th=0.028, cut=0.05, col=METAL, bolts=True, bin_=0.05):
    """the foot of a fixed roof kit: a plate with clipped corners and four bolts"""
    poly = [(-hx + cut, -hy), (hx - cut, -hy), (hx, -hy + cut), (hx, hy - cut), (hx - cut, hy), (-hx + cut, hy), (-hx, hy - cut), (-hx, -hy + cut)]
    extr(mb, Z, poly, 0.0, th, IRON, wall=col, bev=0.007, bevcol=col, cap0=False)
    if bolts:
        for sx in (-1, 1):
            for sy in (-1, 1):
                bolt(mb, (sx * (hx - bin_), sy * (hy - bin_), th), (0, 0, 1))
    return th

def tail_mount(mb, hw, depth, hp, tray=True, gus=True, bolts=True):
    """the foot of a tail kit: a plate against the tail (y = 0), a tray out of it and two gussets"""
    cb(mb, -hw, hw, 0.0, 0.03, 0.0, hp, METAL, b=0.008)
    if tray:
        cb(mb, -hw, hw, 0.03, depth, 0.0, 0.03, IRON, b=0.008)
    if gus:
        for sx in (-1, 1):
            extr(mb, AXX(sx * (hw - 0.03)), [(0.03, 0.03), (min(depth - 0.06, 0.03 + hp * 0.9), 0.03), (0.03, hp - 0.03)], -0.012, 0.012, METAL, bev=0.004)
    if bolts:
        for sx in (-1, 1):
            for z in (hp - 0.045, hp * 0.5):
                bolt(mb, (sx * (hw - 0.075), 0.03, z), (0, 1, 0))

def missile(mb, ax, L_, R, body, band=WHITE, nose=GLASS, n=8, finc=None, fin_ang=math.pi / 4, mid=True, tail_k=2.3):
    """a missile with ax.o at its tail and the nose at t = L_; the nozzle is hollow"""
    lat(mb, ax, [(0.03 * L_, 0.0, BLACK), (0.03 * L_, 0.38 * R, BLACK), (0.0, 0.5 * R, GRAY), (0.0, 0.66 * R, IRON), (0.04 * L_, 0.6 * R, IRON),
                 (0.06 * L_, R, body), (0.30 * L_, R, band), (0.38 * L_, R, body), (0.62 * L_, R, IRON), (0.66 * L_, R, nose),
                 (0.80 * L_, 0.82 * R, nose), (0.90 * L_, 0.58 * R, nose), (0.96 * L_, 0.32 * R, nose), (L_, 0.0)], n)
    for k in range(4):
        fin(mb, ax, fin_ang + math.pi / 2 * k, [(0.9 * R, 0.22 * L_), (tail_k * R, 0.10 * L_), (tail_k * R, 0.02 * L_), (0.9 * R, 0.04 * L_)], 0.22 * R, finc or band)
        if mid:
            fin(mb, ax, fin_ang + math.pi / 2 * k, [(0.9 * R, 0.56 * L_), (1.7 * R, 0.50 * L_), (1.7 * R, 0.44 * L_), (0.9 * R, 0.42 * L_)], 0.2 * R, IRON)

# ================================================================== roof kits
def mount_gun():
    """rotary cannon between two trunnion cheeks; ammunition box with a feed chute on the left, drive box on the right"""
    mb = KB()
    C, CD = C_GUN, "c99a12"
    turret_base(mb, 0.30, C)
    for sx in (-1, 1):
        extr(mb, AXX(sx * 0.135), [(-0.12, 0.075), (0.16, 0.075), (0.16, 0.19), (0.07, 0.36), (-0.03, 0.36), (-0.12, 0.19)], -0.016, 0.016, IRON, bev=0.006)
        cyl(mb, (sx * 0.148, 0.02, 0.30), (sx * 0.178, 0.02, 0.30), 0.042, CD, n=8, cap1=CD)
        bolt(mb, (sx * 0.178, 0.02, 0.30), (sx, 0, 0), r=0.018, h=0.012)
    A = AF(0, 0, 0.30)
    with mb.part("Gun", pivot=(0, 0.02, 0.30)):                                        # tips on the trunnions
        cb(mb, -0.105, 0.105, -0.14, 0.20, 0.205, 0.395, C, b=0.016)                       # receiver
        cb(mb, -0.07, 0.07, -0.10, 0.16, 0.385, 0.412, IRON, b=0.005)                      # top cover
        for bx, by in ((-0.05, -0.07), (0.05, -0.07), (-0.05, 0.13), (0.05, 0.13)):
            bolt(mb, (bx, by, 0.412), (0, 0, 1), r=0.01, h=0.007)
        lat(mb, A, [(-0.335, 0.05, IRON), (-0.32, 0.07, IRON)] + finprof(-0.32, -0.20, 0.07, 0.09, 3, GUNM, BLACK) + [(-0.19, 0.07)], 10, cap0=IRON)   # motor
        lamp(mb, (0, 0.335, 0.30), (0, 1, 0), RED)
        lat(mb, A, [(0.13, 0.092, CD), (0.19, 0.092, CD), (0.20, 0.082, CD)], 12, cap1=IRON)   # barrel bearing
        with mb.part("Barrels", pivot=(0, 0, 0.30), parent="Gun"):                     # spins about the bore (local Y)
            for k in range(6):
                a = 2 * math.pi * k / 6
                lathe(mb, Ax(A.p(0.19, 0.056 * math.cos(a), 0.056 * math.sin(a)), A.w, A.u), [(0.0, 0.021), (0.41, 0.021)], 6, GUNM, cap_end=BLACK)
            disc(mb, A, 0.36, 0.385, 0.084, IRON)
            disc(mb, A, 0.535, 0.57, 0.086, C, bevcol=CD)
    # ammunition box (left) and its chute
    cb(mb, -0.43, -0.19, -0.10, 0.22, 0.09, 0.275, GUNM, b=0.012)
    cb(mb, -0.44, -0.18, -0.11, 0.23, 0.265, 0.32, C, b=0.012)
    for x0 in (-0.40, -0.255):
        mb.box(x0, x0 + 0.035, 0.222, 0.242, 0.225, 0.30, LIGHT)
    for y0 in (-0.04, 0.12):
        mb.box(-0.40, -0.22, y0, y0 + 0.03, 0.31, 0.329, CD)
    hose(mb, [(-0.31, 0.03, 0.31), (-0.285, 0.03, 0.40), (-0.18, 0.03, 0.44), (-0.08, 0.03, 0.385)], 0.044, STEEL_L, n=4, sub=3,
         colfun=lambda i, m: STEEL_L if i % 2 == 0 else GRAY)
    # drive box (right): louvre at the back, a cable to the motor
    cb(mb, 0.19, 0.40, -0.06, 0.22, 0.09, 0.25, IRON, b=0.012)
    slats(mb, 0.22, 0.37, 0.115, 0.225, 0.22, 4)
    mb.box(0.23, 0.36, -0.02, 0.04, 0.245, 0.262, C)
    hose(mb, [(0.30, 0.12, 0.245), (0.30, 0.17, 0.33), (0.18, 0.27, 0.345), (0.06, 0.27, 0.30)], 0.014, RUBBER, n=5, sub=4)
    # sight
    with mb.part("Gun"):
        cb(mb, -0.035, 0.035, -0.13, -0.01, 0.405, 0.465, IRON, b=0.008)
        cyl(mb, (0, -0.125, 0.437), (0, -0.146, 0.437), 0.022, METAL, n=8, cap1=GLASS)
        lamp(mb, (0, -0.01, 0.44), (0, 1, 0), RED, r=0.01)
    return mb

def mount_rocket():
    """four-tube rocket pod in a yoke: nose cones at the front, exhaust nozzles at the back"""
    mb = KB()
    C, CD = C_ROCKET, "c9661a"
    turret_base(mb, 0.28, C)
    cb(mb, -0.31, 0.31, -0.10, 0.12, 0.076, 0.118, IRON, b=0.008)                     # yoke beam
    for sx in (-1, 1):
        extr(mb, AXX(sx * 0.292), [(-0.10, 0.11), (0.12, 0.11), (0.065, 0.47), (-0.045, 0.47)], -0.016, 0.016, IRON, bev=0.006)
        cyl(mb, (sx * 0.25, 0.0, 0.42), (sx * 0.33, 0.0, 0.42), 0.03, GRAY, n=8, cap1=GRAY)
        disc(mb, AXX(0, 0.0, 0.42), sx * 0.306 - 0.0 if sx > 0 else -0.326, sx * 0.326 if sx > 0 else -0.306, 0.05, CD, n=8)
    with mb.xf(loc=(0, 0.0, 0.42), rx=math.radians(-8)), mb.part("Pod"):              # tips on the trunnions; local -Y is the bore
        cb(mb, -0.245, 0.245, -0.26, 0.20, -0.225, 0.225, C, b=0.03)                  # the pod's shell
        for y0, y1 in ((-0.21, -0.165), (0.105, 0.15)):
            cb(mb, -0.256, 0.256, y0, y1, -0.236, 0.236, METAL, b=0.032)              # straps
        tb, tf, ro, ri = -0.34, 0.42, 0.098, 0.08
        for x in (-0.125, 0.125):
            for z in (-0.11, 0.11):
                a = AF(x, 0, z)
                lat(mb, a, [(tb + 0.10, 0.0, BLACK), (tb + 0.10, ri, BLACK), (tb, ri, GRAY), (tb, ro, IRON), (tb + 0.03, ro, IRON),
                            (tf - 0.035, ro, LIGHT), (tf, ro, GRAY), (tf, ri, BLACK), (tf - 0.14, ri, BLACK), (tf - 0.14, 0.0)], 10)
                with mb.part("Shell" if (x < 0 and z > 0) else "Pod", pivot=(x, 0, z), parent="Pod"):      # the one that is fired
                    lat(mb, a, [(tf - 0.14, 0.066, WHITE), (tf - 0.075, 0.066, C), (tf - 0.035, 0.04, C), (tf - 0.005, 0.0)], 8)        # the rocket's nose
                    lat(mb, a, [(tb + 0.10, 0.024, BLACK), (tb + 0.03, 0.05, GRAY), (tb + 0.03, 0.058, GRAY), (tb + 0.10, 0.032)], 8)  # its nozzle
        cb(mb, -0.03, 0.03, -0.22, 0.12, 0.215, 0.258, METAL, b=0.006)                # top rail and the sight on it
        cb(mb, -0.055, 0.055, -0.25, -0.13, 0.25, 0.31, IRON, b=0.008)
        cyl(mb, (0, -0.245, 0.28), (0, -0.264, 0.28), 0.022, METAL, n=8, cap1=GLASS)
        cb(mb, -0.04, 0.04, 0.19, 0.216, -0.04, 0.04, IRON, b=0.006)                  # junction between the four nozzles
        lamp(mb, (0, 0.216, 0), (0, 1, 0), RED)
        for sx in (-1, 1):
            for sy in (-0.10, 0.04):
                bolt(mb, (sx * 0.245, sy, 0.13), (sx, 0, 0), r=0.012)
                bolt(mb, (sx * 0.245, sy, -0.13), (sx, 0, 0), r=0.012)
    hose(mb, [(0.10, 0.13, 0.08), (0.11, 0.21, 0.13), (0.08, 0.20, 0.19), (0.06, 0.12, 0.21)], 0.015, RUBBER, n=5, sub=4)
    return mb

def mount_homing():
    """two guided missiles on rails each side of a tracking dish"""
    mb = KB()
    C, CL, CD = C_HOMING, "ff73b3", "6e2330"
    turret_base(mb, 0.28, C)
    lat(mb, Z, [(0.078, 0.11, IRON), (0.10, 0.11, IRON), (0.24, 0.085, GUNM), (0.25, 0.10, GUNM), (0.30, 0.10, GUNM)], 8, bev=0.005)
    cb(mb, -0.25, 0.25, -0.05, 0.07, 0.27, 0.34, IRON, b=0.01)                        # cross beam
    for sx in (-1, 1):
        bolt(mb, (sx * 0.12, -0.05, 0.305), (0, -1, 0)); bolt(mb, (sx * 0.12, 0.07, 0.305), (0, 1, 0))
        side = "L" if sx > 0 else "R"                                                 # the car's left is Blender +X
        with mb.xf(loc=(sx * 0.21, 0.01, 0.345), rx=math.radians(-10)), mb.part("Rail" + side):
            cb(mb, -0.028, 0.028, -0.30, 0.26, 0.0, 0.045, GUNM, b=0.006)             # rail
            cb(mb, -0.045, 0.045, -0.05, 0.07, -0.03, 0.012, METAL, b=0.006)          # its hinge block
            for y0 in (-0.20, 0.10):
                mb.box(-0.02, 0.02, y0, y0 + 0.06, 0.04, 0.062, LIGHT)
            with mb.part("Missile" + side, pivot=(0, 0.33, 0.117), parent="Rail" + side):     # slides off along local -Y
                missile(mb, AF(0, 0.33, 0.117), 0.76, 0.062, C, band=WHITE, nose=GLASS, n=8, finc=WHITE)
    # the dish: mast, bowl (ribs on its back), feed horn on three struts
    cyl(mb, (0, 0.03, 0.33), (0, 0.03, 0.56), 0.028, GUNM, n=6)
    cb(mb, -0.045, 0.045, -0.01, 0.07, 0.52, 0.585, IRON, b=0.008)
    d = Ax((0, 0.02, 0.60), (0, -0.82, 0.57), (1, 0, 0))
    with mb.part("Dish", pivot=(0, 0.02, 0.60)):                                      # scans about the mast (local Z)
        lat(mb, d, [(-0.055, 0.035, CD), (-0.03, 0.09, C), (0.005, 0.135, C), (0.03, 0.16, WHITE), (0.04, 0.16, WHITE), (0.04, 0.148, WHITE),
                    (0.015, 0.12, LIGHT), (-0.015, 0.075, WHITE), (-0.03, 0.03, LIGHT), (-0.03, 0.0)], 12, cap0=CD)
        for k in range(4):
            fin(mb, d, math.pi / 4 + math.pi / 2 * k, [(0.035, -0.052), (0.15, 0.022), (0.15, 0.0), (0.04, -0.078)], 0.012, METAL)
        for k in range(3):
            a = math.pi / 2 + 2 * math.pi * k / 3
            cyl(mb, d.rp(0.035, 0.145, a), d.rp(0.135, 0.012, a), 0.006, GRAY, n=3)
        lat(mb, d, [(0.115, 0.012, IRON), (0.125, 0.026, IRON), (0.15, 0.026, C), (0.165, 0.0)], 6, cap0=IRON)
    # control box behind the pedestal, whip aerial, a cable up the mast
    cb(mb, -0.11, 0.11, 0.09, 0.21, 0.078, 0.22, IRON, b=0.01)
    slats(mb, -0.085, 0.03, 0.105, 0.195, 0.21, 3)
    lamp(mb, (0.07, 0.21, 0.17), (0, 1, 0), C)
    cyl(mb, (0.075, 0.16, 0.215), (0.075, 0.19, 0.60), 0.007, GRAY, n=4, cap1=GRAY)
    sphere(mb, (0.075, 0.191, 0.61), 0.02, 4, 6, C)
    hose(mb, [(-0.06, 0.15, 0.215), (-0.06, 0.13, 0.30), (-0.04, 0.07, 0.40), (-0.02, 0.05, 0.50)], 0.013, RUBBER, n=5, sub=3)
    return mb

def mount_shield():
    """field generator: a finned drum, three claws holding a ring, the glowing core in the middle"""
    mb = KB()
    C, CD = C_SHIELD, "2e9e45"
    base_plate(mb, 0.29, 0.29, cut=0.085)
    lat(mb, Z, [(0.024, 0.215, METAL), (0.045, 0.215, METAL)] + finprof(0.045, 0.15, 0.20, 0.228, 3, GUNM, BLACK) +
        [(0.15, 0.20, IRON), (0.165, 0.215, C), (0.205, 0.215, IRON), (0.22, 0.20, IRON), (0.22, 0.09, GUNM), (0.30, 0.06, GRAY),
         (0.31, 0.085, GRAY), (0.352, 0.085, CD), (0.352, 0.0)], 12)
    for k in range(6):
        a = math.pi / 6 + math.pi / 3 * k
        bolt(mb, (0.15 * math.cos(a), 0.15 * math.sin(a), 0.22), (0, 0, 1), r=0.012)
    XZ = AF(0, 0, 0)
    for k in range(3):
        with mb.xf(rz=math.radians(30 + 120 * k)), mb.part("Claw%d" % k, pivot=(0.195, 0, 0.20)):    # opens about local Y (out is local +X)
            extr(mb, XZ, [(0.16, 0.20), (0.23, 0.20), (0.305, 0.33), (0.305, 0.535), (0.24, 0.535), (0.24, 0.455), (0.262, 0.455), (0.262, 0.345)],
                 -0.019, 0.019, IRON, bev=0.005)
            cb(mb, 0.232, 0.31, -0.024, 0.024, 0.50, 0.545, C, b=0.006)               # pad on the claw's tip
            bolt(mb, (0.283, -0.019, 0.40), (0, -1, 0), r=0.011); bolt(mb, (0.283, 0.019, 0.40), (0, 1, 0), r=0.011)
    with mb.part("Ring", pivot=(0, 0, 0.495)):
        hexring(mb, AZ(0, 0, 0.495), 0.262, 0.215, 0.022, 0.008, 16, C, CD, SHIELD_L, bevc=SHIELD_L)
    with mb.part("Core", pivot=(0, 0, 0.495)):
        sphere(mb, (0, 0, 0.495), 0.15, 6, 10, lambda k, i: WHITE if k == 5 else SHIELD_L if k >= 3 else C)
    # junction box at the back and two cables into the drum
    cb(mb, -0.085, 0.085, 0.19, 0.285, 0.024, 0.13, IRON, b=0.008)
    lamp(mb, (0.0, 0.285, 0.09), (0, 1, 0), C)
    for sx in (-1, 1):
        bolt(mb, (sx * 0.06, 0.285, 0.05), (0, 1, 0), r=0.01)
        hose(mb, [(sx * 0.085, 0.24, 0.10), (sx * 0.17, 0.25, 0.14), (sx * 0.20, 0.19, 0.22), (sx * 0.15, 0.12, 0.23)], 0.016, CD, n=5, sub=3)
    return mb

def mount_shock():
    """coil machine: capacitor drum, coil column with a toroid, four spark electrodes on a rotor that spins"""
    mb = KB()
    C, CD = C_SHOCK, "1f66d9"
    lat(mb, Z, [(0.0, 0.27, METAL), (0.022, 0.27, METAL), (0.034, 0.258, IRON), (0.034, 0.225, GUNM), (0.05, 0.225, GUNM), (0.05, 0.215, METAL),
                (0.17, 0.215, C), (0.20, 0.215, IRON), (0.215, 0.20, IRON), (0.215, 0.105, STEEL), (0.235, 0.085)], 16)
    for k in range(8):
        with mb.xf(rz=2 * math.pi * k / 8):
            mb.box(0.205, 0.235, -0.022, 0.022, 0.05, 0.17, CD if k % 2 else GUNM, bottom=False)     # ribs round the drum
    # coil column
    seg = [(0.235, 0.085, STEEL)]
    for i in range(7):
        z = 0.24 + 0.03 * i
        seg += [(z, 0.085, C if i % 2 == 0 else SHOCK_L), (z + 0.015, 0.105, C if i % 2 == 0 else SHOCK_L), (z + 0.03, 0.085, CD)]
    seg += [(0.45, 0.085, STEEL), (0.47, 0.06, GRAY), (0.52, 0.06, GRAY)]
    lat(mb, Z, seg, 12)
    with mb.part("Toroid", pivot=(0, 0, 0.545)):
        torus(mb, AZ(0, 0, 0.545), 0.155, 0.068, 14, 6, lambda k, i: LIGHT if k in (2, 3) else SHOCK_L if k in (1, 4) else C)
        lat(mb, Z, [(0.50, 0.10, GUNM), (0.60, 0.10, GUNM), (0.62, 0.07, C), (0.66, 0.035, SHOCK_L), (0.69, 0.0)], 10, bev=0.004)
    # electrodes
    R = AXX(0, 0, 0.345)
    for k in range(4):
        with mb.part("Rotor", pivot=(0, 0, 0.345)), mb.xf(rz=math.pi / 2 * k):        # the arms and their struts, about local Z
            lat(mb, R, [(0.07, 0.034, METAL), (0.16, 0.034, METAL)] + finprof(0.16, 0.30, 0.03, 0.054, 3, WHITE, LIGHT) +
                [(0.30, 0.03, GRAY), (0.30, 0.016, GRAY), (0.36, 0.016, GRAY)], 6)
            sphere(mb, (0.375, 0, 0.345), 0.045, 4, 6, lambda kk, i: SHOCK_L if kk >= 2 else C, w=(1, 0, 0), u=(0, 1, 0))
            extr(mb, AF(0, 0, 0), [(0.14, 0.215), (0.21, 0.215), (0.175, 0.33), (0.14, 0.33)], -0.014, 0.014, IRON, bev=0.004)    # strut under the arm
    return mb

def mount_emp():
    """pulse emitter: a dish with a ringed spike, a capacitor bank behind it, in a yoke"""
    mb = KB()
    C, CD = C_EMP, "7a4fc9"
    turret_base(mb, 0.29, C)
    cb(mb, -0.295, 0.295, -0.09, 0.11, 0.076, 0.118, IRON, b=0.008)
    for sx in (-1, 1):
        extr(mb, AXX(sx * 0.275), [(-0.09, 0.11), (0.11, 0.11), (0.055, 0.48), (-0.035, 0.48)], -0.016, 0.016, IRON, bev=0.006)
        cyl(mb, (sx * 0.19, 0.0, 0.43), (sx * 0.305, 0.0, 0.43), 0.028, GRAY, n=8, cap1=GRAY)
        disc(mb, AXX(0, 0.0, 0.43), 0.289 if sx > 0 else -0.309, 0.309 if sx > 0 else -0.289, 0.048, CD, n=8)
    with mb.xf(loc=(0, 0.0, 0.43), rx=math.radians(-12)), mb.part("Emitter"):          # tips on the trunnions; local -Y is its aim
        A = AF(0, 0, 0)
        lat(mb, A, [(-0.10, 0.075, IRON), (-0.06, 0.12, GUNM), (-0.01, 0.20, C), (0.045, 0.24, C), (0.062, 0.24, METAL), (0.062, 0.225, EMP_L),
                    (0.02, 0.185, EMP_L), (-0.02, 0.12, C), (-0.04, 0.05, CD), (-0.04, 0.0)], 14, cap0=IRON)
        # the spike and its three rings
        with mb.part("Spike", parent="Emitter"):
            lat(mb, A, [(-0.04, 0.028, IRON), (0.05, 0.028, C), (0.05, 0.11, EMP_L), (0.07, 0.11, C), (0.07, 0.028, IRON), (0.12, 0.028, C),
                        (0.12, 0.085, EMP_L), (0.14, 0.085, C), (0.14, 0.028, IRON), (0.185, 0.028, C), (0.185, 0.06, EMP_L), (0.205, 0.06, C),
                        (0.205, 0.022, IRON), (0.25, 0.022)], 10)
            sphere(mb, (0, -0.265, 0), 0.045, 4, 8, lambda k, i: WHITE if k >= 2 else EMP_L, w=(0, -1, 0))
        # hub and the three capacitors round it
        lat(mb, A, [(-0.235, 0.04, IRON), (-0.22, 0.055, IRON)] + finprof(-0.22, -0.11, 0.05, 0.068, 2, GUNM, BLACK) + [(-0.09, 0.05)], 8, cap0=IRON)
        lamp(mb, (0, 0.235, 0), (0, 1, 0), C)
        for k in range(3):
            a = math.pi / 2 + 2 * math.pi * k / 3
            q = Ax(A.p(0.0, 0.118 * math.cos(a), 0.118 * math.sin(a)), A.w, A.u)
            lat(mb, q, [(-0.30, 0.04, LIGHT), (-0.285, 0.055, LIGHT), (-0.265, 0.055, C), (-0.20, 0.055, EMP_L), (-0.17, 0.055, C), (-0.02, 0.055)], 8, cap0=LIGHT)
            cyl(mb, q.p(-0.30), q.p(-0.32), 0.016, GRAY, n=6, cap1=GRAY)
    for sx in (-1, 1):
        hose(mb, [(sx * 0.10, 0.14, 0.08), (sx * 0.13, 0.25, 0.15), (sx * 0.12, 0.31, 0.24), (sx * 0.10, 0.27, 0.31)], 0.016, CD, n=5, sub=4)
    return mb

def mount_teleport():
    """a gate ring standing across the roof on a low generator, a crystal held in its middle"""
    mb = KB()
    C, CL, CLL = C_TELE, "9ff3ff", "d2fcff"
    base_plate(mb, 0.31, 0.21)
    cb(mb, -0.24, 0.24, -0.14, 0.14, 0.024, 0.155, IRON, top=GUNM, b=0.014)
    slats(mb, -0.19, -0.03, 0.05, 0.13, 0.14, 3)
    slats(mb, 0.03, 0.19, 0.05, 0.13, -0.14, 3, sgn=-1)
    lamp(mb, (0.07, 0.14, 0.105), (0, 1, 0), CL); lamp(mb, (0.13, 0.14, 0.105), (0, 1, 0), C)
    mb.box(0.04, 0.20, 0.136, 0.146, 0.05, 0.068, C)
    for sx in (-1, 1):
        for k in range(3):
            y0 = -0.09 + 0.07 * k
            mb.box(sx * 0.235, sx * 0.275, y0, y0 + 0.025, 0.04, 0.14, GUNM)          # heat sink
        cb(mb, sx * 0.12, sx * 0.21, -0.055, 0.055, 0.15, 0.265, METAL, b=0.01)       # the ring's cradle
        bolt(mb, (sx * 0.165, 0.055, 0.20), (0, 1, 0)); bolt(mb, (sx * 0.165, -0.055, 0.20), (0, -1, 0))
    R = Ax((0, 0, 0.46), (0, 1, 0), (1, 0, 0))
    with mb.part("Ring", pivot=(0, 0, 0.46)):                                         # spins about its own axis (local Y)
        hexring(mb, R, 0.29, 0.225, 0.04, 0.012, 20, C, METAL, CLL, bevc=CL)
        for k in range(6):
            with mb.xf(loc=(0, 0, 0.46), ry=math.radians(30 + 60 * k)):
                cb(mb, 0.278, 0.312, -0.054, 0.054, -0.045, 0.045, GUNM, b=0.008)     # clamps round the ring
                mb.box(0.21, 0.24, -0.02, 0.02, -0.02, 0.02, CL)                      # emitter studs inside it
    with mb.part("Crystal", pivot=(0, 0, 0.46)):                                      # spins about local Z
        lat(mb, AZ(0, 0, 0.46), [(-0.125, 0.0, CL), (0.0, 0.075, CLL), (0.125, 0.0)], 6)
    for sx in (-1, 1):
        cyl(mb, (sx * 0.05, 0, 0.46), (sx * 0.23, 0, 0.46), 0.008, GRAY, n=4)
        hose(mb, [(sx * 0.07, 0.10, 0.15), (sx * 0.08, 0.13, 0.22), (sx * 0.10, 0.08, 0.26), (sx * 0.12, 0.045, 0.24)], 0.014, RUBBER, n=5, sub=3)
    return mb

def mount_leader():
    """one big missile on a raised launch ramp: a gold body, a crown of spikes behind the nose"""
    mb = KB()
    C, CD, CDD = C_LEADER, "c99a12", "a38d3e"
    base_plate(mb, 0.24, 0.36)
    th = math.radians(-22)
    for sx in (-1, 1):
        cb(mb, sx * 0.175, sx * 0.215, 0.19, 0.31, 0.02, 0.20, IRON, bottom=False, b=0.008)       # hinge brackets
        cyl(mb, (sx * 0.152, -0.30, 0.02), (sx * 0.152, -0.314, 0.365), 0.018, GUNM, n=6)         # front posts and their braces
        cyl(mb, (sx * 0.152, -0.08, 0.02), (sx * 0.152, -0.30, 0.33), 0.013, GUNM, n=5)
        mb.box(sx * 0.12, sx * 0.185, -0.34, -0.26, 0.02, 0.045, IRON)
        bolt(mb, (sx * 0.215, 0.25, 0.165), (sx, 0, 0), r=0.02, h=0.012)
    cyl(mb, (-0.215, 0.25, 0.165), (0.215, 0.25, 0.165), 0.022, GRAY, n=6)
    with mb.xf(loc=(0, 0.25, 0.165), rx=th), mb.part("Ramp"):                         # tips on its hinge; local -Y is up the rails
        for sx in (-1, 1):
            cb(mb, sx * 0.135, sx * 0.17, -0.74, 0.03, -0.035, 0.012, GUNM, b=0.006)              # rails
        for y0 in (-0.72, -0.44, -0.14):
            mb.box(-0.14, 0.14, y0, y0 + 0.04, -0.03, 0.0, METAL)
        for y0 in (-0.62, -0.30):
            cb(mb, -0.075, 0.075, y0, y0 + 0.06, -0.012, 0.036, IRON, b=0.006)                    # saddles
        A = AF(0, 0.04, 0.115)
        R = 0.085
        with mb.part("Missile", pivot=(0, 0.04, 0.115), parent="Ramp"):               # leaves along local -Y
            lat(mb, A, [(0.045, 0.0, BLACK), (0.045, 0.022, BLACK), (0.0, 0.048, GRAY), (0.0, 0.068, IRON), (0.035, 0.06, IRON), (0.055, R, CD),
                        (0.085, R, C), (0.33, R, WHITE), (0.39, R, C), (0.60, R, CDD), (0.60, 0.094, CDD), (0.64, 0.094, CDD), (0.64, R, WHITE),
                        (0.74, 0.073, WHITE), (0.82, 0.05, WHITE), (0.865, 0.028, RED), (0.90, 0.0)], 10)
            for k in range(4):
                fin(mb, A, math.pi / 4 + math.pi / 2 * k, [(0.078, 0.20), (0.155, 0.075), (0.155, 0.015), (0.078, 0.035)], 0.018, CD)
            for k in range(5):
                a = math.pi / 2 + 2 * math.pi * k / 5
                fin(mb, A, a, [(0.08, 0.585), (0.08, 0.66), (0.138, 0.705), (0.112, 0.60)], 0.022, C)
                sphere(mb, A.rp(0.71, 0.14, a), 0.02, 4, 5, WHITE)
    # hydraulic ram that holds the ramp up
    cb(mb, -0.035, 0.035, -0.02, 0.05, 0.02, 0.08, IRON, bottom=False, b=0.006)
    p0, p1 = Vector((0, 0.015, 0.055)), Vector((0, -0.16, 0.31))
    pm = p0 + (p1 - p0) * 0.58
    cyl(mb, p0, pm, 0.032, GUNM, n=8, cap1=IRON)
    cyl(mb, pm, p1, 0.016, LIGHT, n=6)
    # control box under the tail
    cb(mb, -0.11, 0.11, 0.07, 0.17, 0.02, 0.10, IRON, bottom=False, b=0.008)
    slats(mb, -0.085, 0.02, 0.04, 0.085, 0.17, 2)
    lamp(mb, (0.065, 0.17, 0.062), (0, 1, 0), C)
    return mb

def mount_hook():
    """harpoon launcher: winch drum with the wound cable at the back, the barrel and a four-fluke grapnel in front"""
    mb = KB()
    C = C_HOOK
    turret_base(mb, 0.28, STEEL_L)
    cb(mb, -0.22, 0.22, -0.26, 0.29, 0.076, 0.10, IRON, b=0.008)
    D = AXX(0, 0.14, 0.215)
    for sx in (-1, 1):
        extr(mb, AXX(sx * 0.17), [(0.0, 0.095), (0.27, 0.095), (0.27, 0.21), (0.20, 0.345), (0.08, 0.345), (0.0, 0.21)], -0.012, 0.012, IRON, bev=0.005)
    seg = [(-0.158, 0.115, LIGHT), (-0.14, 0.115, C), (-0.14, 0.082, STEEL)]
    for k in range(1, 15):
        seg.append((-0.14 + 0.02 * k, 0.082 if k % 2 == 0 else 0.094, STEEL if k % 2 == 0 else STEEL_L))
    seg += [(0.14, 0.115, LIGHT), (0.158, 0.115)]
    seg[-3] = (0.14, 0.082, C)
    with mb.part("Drum", pivot=(0, 0.14, 0.215)):                                     # the cable drum, about local X
        lat(mb, D, seg, 12)
    lat(mb, D, [(0.182, 0.075, GUNM)] + finprof(0.182, 0.27, 0.06, 0.078, 3, GUNM, BLACK) + [(0.27, 0.06, C), (0.30, 0.06, C), (0.31, 0.05)], 10, cap1=C)   # motor
    lat(mb, D, [(-0.22, 0.075, GUNM), (-0.21, 0.085, GUNM), (-0.182, 0.085)], 10, cap0=GUNM)                                                            # gear case
    for k in range(4):
        a = math.pi / 4 + math.pi / 2 * k
        bolt(mb, D.rp(-0.22, 0.058, a), (-1, 0, 0), r=0.011)
    bolt(mb, D.p(-0.22), (-1, 0, 0), r=0.022, h=0.016, col=C)
    # launcher
    cb(mb, -0.065, 0.065, -0.24, -0.02, 0.095, 0.205, GUNM, bottom=False, b=0.01)
    A = AF(0, 0, 0.255)
    lat(mb, A, [(-0.012, 0.055, IRON), (0.0, 0.07, IRON), (0.11, 0.07, IRON), (0.12, 0.05, GUNM), (0.19, 0.05, LIGHT), (0.205, 0.05, GUNM),
                (0.32, 0.05, C), (0.32, 0.064, C), (0.37, 0.064, C), (0.37, 0.04, BLACK), (0.31, 0.04, BLACK), (0.31, 0.016)], 10, cap0=IRON)
    for sx in (-1, 1):
        bolt(mb, (sx * 0.065, -0.07, 0.15), (sx, 0, 0)); bolt(mb, (sx * 0.065, -0.19, 0.15), (sx, 0, 0))
    with mb.part("Grapnel", pivot=tuple(A.p(0.31))):                                  # shot out along local -Y
        cyl(mb, A.p(0.31), A.p(0.56), 0.018, STEEL_L, n=6, cap0=STEEL)
        lat(mb, A, [(0.53, 0.018, C), (0.55, 0.032, C), (0.60, 0.032, LIGHT), (0.64, 0.0)], 6)
        fl = [(0.625, 0.0), (0.607, 0.06), (0.562, 0.115), (0.50, 0.148), (0.415, 0.158), (0.49, 0.122), (0.545, 0.09), (0.572, 0.05), (0.578, 0.0)]
        for k in range(4):
            a = math.pi / 4 + math.pi / 2 * k
            rho = A.u * math.cos(a) + A.v * math.sin(a)
            extr(mb, Ax(A.o, A.w.cross(rho), A.w), fl, -0.012, 0.012, C, wall=WHITE)
    # the cable from the drum into the breech, an air bottle beside the barrel
    hose(mb, [(0, 0.14, 0.325), (0, 0.06, 0.365), (0, 0.012, 0.345), (0, 0.004, 0.30)], 0.012, STEEL, n=5, sub=3)
    mb.box(-0.02, 0.02, 0.03, 0.075, 0.30, 0.352, IRON)
    T = AF(0.135, 0, 0.165)
    lat(mb, T, [(0.02, 0.03, GRAY), (0.04, 0.05, C), (0.10, 0.05, RED), (0.125, 0.05, C), (0.24, 0.05, C), (0.265, 0.03)], 8, cap0=GRAY, cap1=C, bev=0.004)
    hose(mb, [(0.135, -0.02, 0.165), (0.135, 0.01, 0.20), (0.10, 0.01, 0.245), (0.06, -0.04, 0.255)], 0.011, RUBBER, n=5, sub=3)
    return mb

def mount_ghost():
    """a containment lantern with the ghost inside (eyes to the front and to the back)"""
    mb = KB()
    C, CL, CD = C_GHOST, "d2fcff", "8cbfe6"
    base_plate(mb, 0.26, 0.26, cut=0.075)
    lat(mb, Z, [(0.024, 0.215, METAL), (0.045, 0.215, IRON), (0.05, 0.20, IRON), (0.07, 0.20, C), (0.085, 0.20, IRON), (0.115, 0.20, GUNM),
                (0.13, 0.185, GUNM), (0.13, 0.125, CD), (0.14, 0.11)], 12, cap1=CL)
    slats(mb, -0.06, 0.06, 0.088, 0.118, 0.198, 2)
    for k in range(4):
        a = math.pi / 4 + math.pi / 2 * k
        cyl(mb, (0.185 * math.cos(a), 0.185 * math.sin(a), 0.125), (0.185 * math.cos(a), 0.185 * math.sin(a), 0.565), 0.013, STEEL, n=5)
        bolt(mb, (0.185 * math.cos(a), 0.185 * math.sin(a), 0.13), (0, 0, 1), r=0.022, h=0.012, col=GUNM)
    with mb.part("Lid", pivot=(0, 0.215, 0.565)):                                     # hinged at the back, about local X
        lat(mb, Z, [(0.555, 0.0, IRON), (0.555, 0.215, METAL), (0.575, 0.215, IRON), (0.585, 0.20, IRON), (0.645, 0.085, GUNM), (0.665, 0.085, GUNM),
                    (0.675, 0.05)], 12, cap1=C)
        torus(mb, Ax((0, 0, 0.705), (0, 1, 0), (1, 0, 0)), 0.038, 0.011, 10, 5, GRAY)
    # the ghost
    with mb.part("Ghost", pivot=(0, 0, 0.185)):                                       # bobs, and leaves upwards (local Z)
        n, r, z0, z1 = 12, 0.125, 0.185, 0.525
        H = z1 - z0
        rows = [(1.0, 0.0, CL), (0.955, 0.45, CL), (0.86, 0.78, C), (0.70, 0.97, C), (0.45, 1.0, C), (0.22, 1.06, CD)]
        rings = [[(r * rf * math.cos(2 * math.pi * i / n), r * rf * math.sin(2 * math.pi * i / n), z0 + H * hf) for i in range(n)] for hf, rf, _ in rows]
        rings.append([(r * (1.24 if i % 2 == 0 else 1.06) * math.cos(2 * math.pi * i / n), r * (1.24 if i % 2 == 0 else 1.06) * math.sin(2 * math.pi * i / n),
                       z0 + (0.0 if i % 2 == 0 else H * 0.12)) for i in range(n)])
        for k in range(len(rings) - 1):
            zc = (rings[k][0][2] + rings[k + 1][1][2]) / 2
            for i in range(n):
                j = (i + 1) % n
                mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], rows[k][2], away=(0, 0, zc))
        mb.face(rings[5], CD, hint=(0, 0, -1))
        for sy in (-1, 1):
            for sx in (-1, 1):
                a = math.radians(90 * sy + 23 * sx)
                w = Vector((math.cos(a), math.sin(a), 0))
                lathe(mb, Ax(w * (r * 0.9) + Vector((0, 0, z0 + H * 0.67)), w, (0, 0, 1)), [(0.0, 0.026), (0.016, 0.026)], 6, BLACK, cap_end=BLACK)
            w = Vector((0, sy, 0))
            lathe(mb, Ax(w * (r * 0.93) + Vector((0, 0, z0 + H * 0.47)), w, (0, 0, 1)), [(0.0, 0.018), (0.016, 0.018)], 6, BLACK, cap_end=BLACK)
    # feed pipe and a gauge on the base
    hose(mb, [(0.16, 0.16, 0.03), (0.215, 0.215, 0.05), (0.225, 0.14, 0.075), (0.19, 0.06, 0.085)], 0.015, RUBBER, n=5, sub=3)
    gauge(mb, (-0.12, 0.158, 0.095), (-0.55, 0.83, 0), r=0.03)
    return mb

def mount_thief():
    """horseshoe electromagnet with wound coils, a siphon funnel between the poles and the tank it fills"""
    mb = KB()
    C, CL = C_THIEF, "f0b8c0"
    turret_base(mb, 0.28, C)
    cb(mb, -0.09, 0.09, -0.10, 0.10, 0.076, 0.26, IRON, b=0.012)
    for sx in (-1, 1):
        bolt(mb, (sx * 0.09, -0.05, 0.15), (sx, 0, 0)); bolt(mb, (sx * 0.09, 0.05, 0.15), (sx, 0, 0))
    yc, yt = -0.02, -0.34
    out = [(0.26, yt), (0.26, yc)] + [(0.26 * math.cos(math.radians(a)), yc + 0.26 * math.sin(math.radians(a))) for a in range(20, 180, 20)] + [(-0.26, yc), (-0.26, yt)]
    inn = [(-0.14, yt), (-0.14, yc)] + [(0.14 * math.cos(math.radians(a)), yc + 0.14 * math.sin(math.radians(a))) for a in range(150, 0, -30)] + [(0.14, yc), (0.14, yt)]
    with mb.part("Magnet", pivot=(0, 0, 0.31)):                                       # thrusts along local -Y
        extr(mb, AZ(0, 0, 0), out + inn, 0.25, 0.37, C, bev=0.014, bevcol=CL)
        for sx in (-1, 1):
            cb(mb, sx * 0.14, sx * 0.26, -0.46, -0.335, 0.25, 0.37, WHITE, b=0.014)   # pole tips
            mb.box(sx * 0.134, sx * 0.266, -0.348, -0.326, 0.244, 0.376, METAL)
            for k in range(5):
                y0 = -0.29 + 0.036 * k
                g = 0.012 if k % 2 == 0 else 0.004
                mb.box(sx * (0.14 - g), sx * (0.26 + g), y0, y0 + 0.036, 0.25 - g, 0.37 + g, COPPER if k % 2 == 0 else COPPER_D)   # coil
        # funnel in the horseshoe's throat
        F = AF(0, 0.11, 0.31)
        lat(mb, F, [(0.0, 0.03, GRAY), (0.05, 0.035, GRAY), (0.10, 0.075, GRAY), (0.10, 0.062, BLACK), (0.05, 0.024, BLACK), (0.05, 0.0)], 8)
    # the tank on two saddles, a gauge on its back, the hoses that feed it
    T = AXX(0, 0.17, 0.455)
    with mb.part("Tank", pivot=(0, 0.17, 0.455)):                                     # swells as it fills
        lat(mb, T, [(-0.17, 0.05, METAL), (-0.155, 0.075, METAL), (-0.12, 0.075, C), (-0.035, 0.075, CL), (0.035, 0.075, C), (0.12, 0.075, METAL),
                    (0.155, 0.075, METAL), (0.17, 0.05)], 12, cap0=LIGHT, cap1=LIGHT)
    for sx in (-1, 1):
        cb(mb, sx * 0.07, sx * 0.105, 0.105, 0.22, 0.355, 0.42, IRON, bottom=False, b=0.006)
        hose(mb, [(sx * 0.17, 0.17, 0.455), (sx * 0.23, 0.17, 0.45), (sx * 0.25, 0.10, 0.41), (sx * 0.21, 0.04, 0.365)], 0.018, RUBBER, n=6, sub=4)
    gauge(mb, (0, 0.245, 0.455), (0, 1, 0), r=0.036)
    cyl(mb, (0, 0.17, 0.52), (0, 0.17, 0.55), 0.02, GRAY, n=6, cap1=RED)
    return mb

def mount_mirror():
    """a round mirror in a gilded frame on a fork (the kit turns, the mirror flips in the fork): glass and glare on both faces"""
    mb = KB()
    C, GD, GDD, GL = C_MIRROR, "a38d3e", "8a6a2e", "ffe27a"
    G = C_LEADER
    lat(mb, Z, [(0.0, 0.22, METAL), (0.022, 0.22, METAL), (0.034, 0.208, IRON), (0.034, 0.13, GUNM), (0.065, 0.11, GUNM), (0.065, 0.06, GDD),
                (0.075, 0.048, GD), (0.17, 0.042, G), (0.17, 0.07, G), (0.20, 0.07, GD), (0.20, 0.045, GD), (0.235, 0.045)], 16, bev=0.004)
    XZ = AF(0, 0, 0)
    extr(mb, XZ, [(-0.31, 0.49), (-0.31, 0.30), (-0.22, 0.215), (0.22, 0.215), (0.31, 0.30), (0.31, 0.49), (0.276, 0.49), (0.276, 0.315),
                  (0.205, 0.252), (-0.205, 0.252), (-0.276, 0.315), (-0.276, 0.49)], -0.026, 0.026, GD, bev=0.006, bevcol=GL)
    for sx in (-1, 1):
        cyl(mb, (sx * 0.24, 0, 0.47), (sx * 0.325, 0, 0.47), 0.02, GDD, n=6)
        disc(mb, AXX(0, 0, 0.47), 0.31 if sx > 0 else -0.335, 0.335 if sx > 0 else -0.31, 0.036, G, n=8, bevcol=GL)
    R = Ax((0, 0, 0.47), (0, 1, 0), (1, 0, 0))
    with mb.part("Glass", pivot=(0, 0, 0.47)):                                        # flips on the trunnions (local X)
        hexring(mb, R, 0.27, 0.222, 0.03, 0.01, 16, G, GD, GDD, bevc=GL)
        # the glass, cut into diagonal bands (no face lies on another): pale glass, two glare stripes
        N, rg = 16, 0.226
        circ = [(rg * math.cos(2 * math.pi * i / N), rg * math.sin(2 * math.pi * i / N)) for i in range(N)]
        cs, sn = math.cos(math.radians(45)), math.sin(math.radians(45))
        bands = [(-1.0, -0.115, "a9c9e8"), (-0.115, -0.035, WHITE), (-0.035, 0.055, C), (0.055, 0.09, WHITE), (0.09, 1.0, GLASS)]
        for lo, hi, col in bands:
            q = L.clip_poly(L.clip_poly(circ, 0, lo, True), 0, hi, False)
            if len(q) < 3:
                continue
            pts = [(p * cs - s * sn, p * sn + s * cs) for p, s in q]
            for sy in (-1, 1):
                mb.face([(x, sy * 0.014, 0.47 + z) for x, z in pts], col, hint=(0, sy, 0))
        # crest on top of the frame
        lat(mb, AZ(0, 0, 0.47), [(0.262, 0.03, GD), (0.285, 0.03, G), (0.30, 0.012, GL), (0.315, 0.0)], 6)
    return mb

# ================================================================== tail kits
def mine_body(mb, y):
    """a mine on the rack's deck (local frame: the deck is z = 0)"""
    a = AZ(0, y, 0.016)
    lat(mb, a, [(0.0, 0.152, METAL), (0.012, 0.165, METAL), (0.036, 0.165, IRON), (0.05, 0.146, GRAY), (0.056, 0.12, GRAY), (0.056, 0.102, C_MINE),
                (0.078, 0.086, C_MINE), (0.092, 0.05, "a82a22"), (0.092, 0.03, HAZ), (0.106, 0.022)], 12, cap1=HAZ)
    for k in range(6):
        g = math.pi / 6 + math.pi / 3 * k
        w = (math.cos(g) * 0.5, math.sin(g) * 0.5, 0.866)
        lathe(mb, Ax((0.132 * math.cos(g), y + 0.132 * math.sin(g), 0.016 + 0.045), w, (0, 0, 1) if abs(w[2]) < 0.9 else (1, 0, 0)),
              [(0.0, 0.024), (0.075, 0.0)], 5, LIGHT)

def mount_mine():
    """a sloped roller rack with two mines waiting behind a hinged gate"""
    mb = KB()
    C, CD = C_MINE, "a82a22"
    cb(mb, -0.31, 0.31, 0.0, 0.03, 0.0, 0.33, METAL, b=0.008)
    for sx in (-1, 1):
        bolt(mb, (sx * 0.285, 0.03, 0.29), (0, 1, 0), r=0.011)
        extr(mb, AXX(sx * 0.215), [(0.03, 0.0), (0.72, 0.0), (0.72, 0.035), (0.03, 0.235)], -0.012, 0.012, IRON, bev=0.004)     # side supports
    mb.box(-0.23, 0.23, 0.65, 0.71, 0.0, 0.03, IRON)
    th = math.atan2(0.22, 0.75)
    with mb.xf(loc=(0, 0.03, 0.275), rx=-th):
        mb.box(-0.21, 0.21, 0.0, 0.745, -0.03, 0.0, GUNM)                             # deck
        for sx in (-1, 1):
            cb(mb, sx * 0.205, sx * 0.25, 0.0, 0.745, -0.03, 0.075, C, b=0.008)       # rails
            for y in (0.06, 0.36, 0.66):
                bolt(mb, (sx * 0.25, y, 0.02), (sx, 0, 0), r=0.012)
            cyl(mb, (sx * 0.262, 0.725, 0.085), (sx * 0.19, 0.725, 0.085), 0.02, GRAY, n=6, cap0=GRAY)        # gate hinge
        for k in range(5):
            cyl(mb, (-0.205, 0.07 + 0.15 * k, 0.0), (0.205, 0.07 + 0.15 * k, 0.0), 0.017, GRAY, n=6)          # rollers
        with mb.part("Mine1", pivot=(0, 0.21, 0.016)):                                # the next one up the rack
            mine_body(mb, 0.21)
        with mb.part("Mine0", pivot=(0, 0.545, 0.016)):                               # the one at the gate: rolls off along local +Y
            mine_body(mb, 0.545)
        with mb.part("Gate", pivot=(0, 0.725, 0.085)):                                # swings on its hinge (local X)
            cb(mb, -0.25, 0.25, 0.722, 0.75, 0.02, 0.105, HAZ, b=0.006)
            for x0 in (-0.17, -0.02, 0.13):
                mb.box(x0, x0 + 0.05, 0.718, 0.754, 0.016, 0.109, METAL)
        cb(mb, -0.25, 0.25, 0.0, 0.03, 0.02, 0.10, CD, b=0.006)                       # back stop
    return mb

def mount_oil():
    """an oil drum on its side in two saddles, strapped down, with a tap at the low corner"""
    mb = KB()
    C, CL, CD = C_OIL, "5a4a7a", "24204f"
    tail_mount(mb, 0.40, 0.56, 0.30, gus=False)
    mb.box(-0.39, 0.39, 0.535, 0.555, 0.025, 0.055, IRON)
    yc, zc, r = 0.30, 0.31, 0.245
    for sx in (-1, 1):
        arc = [(yc + (r - 0.004) * math.cos(math.radians(a)), zc + (r - 0.004) * math.sin(math.radians(a))) for a in range(-25, -156, -26)]
        extr(mb, AXX(sx * 0.225), [(0.06, 0.03), (0.54, 0.03), (0.54, arc[0][1])] + arc + [(0.06, arc[-1][1])], -0.016, 0.016, IRON, bev=0.005)
    D = AXX(0, yc, zc)
    n = 14
    rot = -math.pi / n
    with mb.part("Drum", pivot=(0, yc, zc)):                                          # rocks about its axis (local X)
        lat(mb, D, [(-0.355, 0.0, CL), (-0.355, 0.232, CD), (-0.37, 0.232, CD), (-0.37, 0.255, CD), (-0.345, 0.255, CD), (-0.345, r, C),
                    (-0.145, r, CL), (-0.145, 0.258, CL), (-0.115, 0.258, CL), (-0.115, r, C), (0.115, r, CL), (0.115, 0.258, CL), (0.145, 0.258, CL),
                    (0.145, r, C), (0.345, r, CD), (0.345, 0.255, CD), (0.37, 0.255, CD), (0.37, 0.232, CD), (0.355, 0.232, CL), (0.355, 0.0)], n, rot=rot)
        # the drop on the facet that looks back
        ap = r * math.cos(math.pi / n)
        dr = [(0.0, 0.085), (0.022, 0.042), (0.043, 0.005), (0.043, -0.025), (0.026, -0.05), (0.0, -0.058), (-0.026, -0.05), (-0.043, -0.025), (-0.043, 0.005), (-0.022, 0.042)]
        extr(mb, Ax((0, yc + ap, zc - 0.008), (0, 1, 0), (-1, 0, 0)), dr, -0.02, 0.012, OIL_HL, cap0=False)
        for sx in (-1, 1):
            lat(mb, D, [(sx * 0.285 - 0.02, r - 0.004, GRAY), (sx * 0.285 - 0.02, 0.264, GRAY), (sx * 0.285 + 0.02, 0.264, GRAY), (sx * 0.285 + 0.02, r - 0.004)], n, rot=rot)   # straps
            cb(mb, sx * 0.285 - 0.03, sx * 0.285 + 0.03, yc + 0.05, yc + 0.13, zc + 0.215, zc + 0.262, STEEL_L, b=0.006)                                                # buckle
        cyl(mb, (-0.355, yc + 0.10, zc + 0.10), (-0.375, yc + 0.10, zc + 0.10), 0.03, GRAY, n=8, cap1=LIGHT)      # bung
    # tap: out of the lid, a valve with a red lever, the spout down
    hose(mb, [(0.35, 0.40, 0.145), (0.405, 0.40, 0.145), (0.43, 0.43, 0.125), (0.43, 0.455, 0.06)], 0.026, BRASS, n=6, sub=3, cap1=BLACK)
    cb(mb, 0.385, 0.435, 0.375, 0.43, 0.155, 0.185, GRAY, b=0.005)
    with mb.part("Lever", pivot=(0.41, 0.4025, 0.185)):                               # the tap's lever, about local Z
        mb.box(0.395, 0.425, 0.36, 0.50, 0.185, 0.203, RED)
    return mb

def mount_nitro():
    """two bottles strapped to a tray, each feeding a thruster bell; valves, braided lines and a gauge on top"""
    mb = KB()
    C, CL, CD = C_NITRO, "d2fcff", "58a6b8"
    tail_mount(mb, 0.37, 0.50, 0.30)
    r = 0.12
    for sx in (-1, 1):
        a = AB(sx * 0.20, 0, 0.175)
        with mb.part("Bottle" + ("L" if sx > 0 else "R"), pivot=(sx * 0.20, 0, 0.175)):   # kicks along its axis (local Y); the bell's mouth is at y = 0.74
            lat(mb, a, [(0.035, 0.03, GRAY), (0.075, 0.03, GRAY), (0.075, 0.05, METAL), (0.09, 0.05, METAL), (0.11, 0.088, C), (0.14, 0.11, C),
                        (0.17, r, C), (0.26, r, WHITE), (0.33, r, C), (0.45, r, METAL), (0.49, r, METAL), (0.525, 0.075, IRON), (0.555, 0.052, IRON),
                        (0.65, 0.088, GUNM), (0.665, 0.10, GRAY), (0.68, 0.10, GUNM), (0.74, 0.118, GUNM), (0.74, 0.104, BLACK), (0.60, 0.042, CD),
                        (0.60, 0.0)], 12, cap0=GRAY)
            lat(mb, a, [(0.60, 0.042, CL), (0.66, 0.02, CL), (0.69, 0.0)], 6)         # pilot flame deep in the bell
            lat(mb, a, [(0.028, 0.046, RED), (0.044, 0.046, RED)], 6, cap0=RED, cap1=RED)  # handwheel
        for t0 in (0.19, 0.385):
            lat(mb, a, [(t0, r - 0.004, GRAY), (t0, r + 0.008, GRAY), (t0 + 0.03, r + 0.008, GRAY), (t0 + 0.03, r - 0.004)], 12)       # straps
            cb(mb, sx * 0.20 - 0.035, sx * 0.20 + 0.035, t0 - 0.005, t0 + 0.035, 0.025, 0.075, IRON, bottom=False, b=0.005)       # cradle
            bolt(mb, (sx * 0.20, t0 + 0.015, 0.175 + r + 0.008), (0, 0, 1), r=0.012)
    # manifold between the bottles
    cb(mb, -0.055, 0.055, 0.09, 0.23, 0.185, 0.265, IRON, b=0.008)
    lat(mb, AZ(0, 0.14, 0.26), [(0.0, 0.034, CD), (0.05, 0.034, CD), (0.06, 0.024, GRAY)], 8, cap1=GRAY)
    gauge(mb, (0, 0.23, 0.228), (0, 1, 0), r=0.034)
    cb(mb, -0.02, 0.02, 0.03, 0.10, 0.03, 0.20, METAL, bottom=False, b=0.004)
    for sx in (-1, 1):
        hose(mb, [(sx * 0.055, 0.14, 0.235), (sx * 0.11, 0.10, 0.275), (sx * 0.19, 0.065, 0.265), (sx * 0.20, 0.058, 0.21)], 0.014, STEEL_L, n=5, sub=4,
             colfun=lambda i, m: STEEL_L if i % 2 == 0 else GRAY)
    return mb

def mount_smoke():
    """a pressure tank and three sooty exhaust stacks that bend back and flare"""
    mb = KB()
    C, CL, CD = C_SMOKE, "b6bdc4", "5a5f66"
    tail_mount(mb, 0.38, 0.46, 0.30)
    T = AXX(0, 0.165, 0.165)
    lat(mb, T, [(-0.34, 0.07, CD), (-0.32, 0.10, CD), (-0.30, 0.12, C), (-0.20, 0.12, CL), (-0.16, 0.12, C), (0.16, 0.12, CL), (0.20, 0.12, C),
                (0.30, 0.12, CD), (0.32, 0.10, CD), (0.34, 0.07)], 12, cap0=CD, cap1=CD)
    for sx in (-1, 1):
        cb(mb, sx * 0.27 - 0.03, sx * 0.27 + 0.03, 0.07, 0.26, 0.025, 0.085, IRON, bottom=False, b=0.006)     # saddles
        lat(mb, T, [(sx * 0.27 - 0.018, 0.116, GUNM), (sx * 0.27 - 0.018, 0.128, GUNM), (sx * 0.27 + 0.018, 0.128, GUNM), (sx * 0.27 + 0.018, 0.116)], 12)
        bolt(mb, (sx * 0.34, 0.165, 0.165), (sx, 0, 0), r=0.02, h=0.014)
    for i, x in enumerate((-0.2, 0.0, 0.2)):
        xe = x * 1.5
        with mb.part("Stack%d" % i, pivot=(x, 0.20, 0.25)):                           # kicks as it puffs; its mouth is at (xe, 0.44, 0.40)
            end, tan = hose(mb, [(x, 0.20, 0.25), (x, 0.24, 0.33), (x + (xe - x) * 0.35, 0.33, 0.385), (xe, 0.44, 0.40)], 0.052, C, n=8, sub=3,
                            colfun=lambda k, m: CD if k >= m - 2 else CL if k == 3 else C)
            q = Ax(end, tan, perp(tan))
            lat(mb, q, [(-0.005, 0.052, CD), (0.05, 0.08, GUNM), (0.065, 0.08, METAL), (0.065, 0.066, BLACK), (-0.03, 0.04, BLACK), (-0.03, 0.0)], 8)
        lat(mb, AZ(x, 0.20, 0.0), [(0.25, 0.066, GUNM), (0.275, 0.066, GUNM), (0.285, 0.056)], 8)       # collar where the stack leaves the tank
    # filler cap, gauge and the valve box
    cyl(mb, (-0.10, 0.11, 0.26), (-0.10, 0.09, 0.30), 0.03, GRAY, n=8, cap1=RED)
    gauge(mb, (0.10, 0.259, 0.236), (0, 0.8, 0.6), r=0.034)
    cb(mb, -0.07, 0.07, 0.28, 0.40, 0.025, 0.10, IRON, bottom=False, b=0.008)
    slats(mb, -0.05, 0.05, 0.04, 0.085, 0.40, 2)
    return mb

def mount_fakebox():
    """a look-alike pickup cage with a spiked charge inside, on a drop fork under a release clamp"""
    mb = KB()
    C, CL, CD = C_FAKE, "f0b8c0", "6e2330"
    cb(mb, -0.28, 0.28, 0.0, 0.03, 0.0, 0.30, METAL, b=0.008)
    cb(mb, -0.07, 0.07, 0.0, 0.03, 0.29, 0.505, METAL, b=0.008)
    for sx in (-1, 1):
        bolt(mb, (sx * 0.235, 0.03, 0.25), (0, 1, 0)); bolt(mb, (sx * 0.235, 0.03, 0.06), (0, 1, 0))
        cb(mb, sx * 0.09, sx * 0.135, 0.03, 0.51, 0.0, 0.034, STEEL, b=0.006)          # fork tines
        mb.box(sx * 0.085, sx * 0.14, 0.47, 0.515, -0.0, 0.04, HAZ)
        extr(mb, AXX(sx * 0.16), [(0.03, 0.03), (0.22, 0.03), (0.03, 0.22)], -0.01, 0.01, METAL, bev=0.004)
    cb(mb, -0.17, 0.17, 0.03, 0.14, 0.0, 0.03, IRON, b=0.006)
    # the cage
    S, cz, cy, hc, hw = 0.165, 0.24, 0.32, 0.042, 0.019
    with mb.part("Cage", pivot=(0, cy, cz)):                                          # drops off the fork
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1):
                    x, y, z = sx * S, cy + sy * S, cz + sz * S
                    cb(mb, x - hc, x + hc, y - hc, y + hc, z - hc, z + hc, C, b=0.012)
        be = S - hc + 0.006
        o = Vector((0, cy, cz))
        for w, u in (((1, 0, 0), (0, 1, 0)), ((0, 1, 0), (0, 0, 1)), ((0, 0, 1), (1, 0, 0))):
            wv, uv = Vector(w), Vector(u)
            vv = wv.cross(uv)
            for s1 in (-1, 1):
                for s2 in (-1, 1):
                    lathe(mb, Ax(o + uv * (s1 * S) + vv * (s2 * S), w, u), [(-be, hw * math.sqrt(2)), (be, hw * math.sqrt(2))], 4, WHITE, rot=math.pi / 4)
        # the charge
        sphere(mb, tuple(o), 0.088, 6, 8, lambda k, i: C if k in (2, 3) else IRON)
        for w in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)):
            wv = Vector(w)
            lathe(mb, Ax(o + wv * 0.07, w, perp(w)), [(0.0, 0.03), (0.085, 0.0)], 5, LIGHT)
        for k in range(4):
            a = math.pi / 4 + math.pi / 2 * k
            lamp(mb, o + Vector((math.cos(a) * 0.058, math.sin(a) * 0.058, 0.058)), (math.cos(a), math.sin(a), 1), RED, r=0.012, h=0.008)
    # release clamp over the cage
    cyl(mb, (-0.085, 0.045, 0.477), (0.085, 0.045, 0.477), 0.024, GRAY, n=8, cap0=GRAY, cap1=GRAY)
    with mb.part("Clamp", pivot=(0, 0.045, 0.477)):                                   # lifts on its hinge (local X)
        cb(mb, -0.03, 0.03, 0.04, 0.36, 0.462, 0.492, IRON, b=0.006)
        cb(mb, -0.06, 0.06, 0.26, 0.38, 0.44, 0.47, HAZ, b=0.006)
    return mb

def mount_jump():
    """a big coil spring under a pressure cap, guided by two rams, with its air bottle"""
    mb = KB()
    C, CL, CD = C_JUMP, "c8d88a", "579940"
    tail_mount(mb, 0.29, 0.50, 0.40)
    yc = 0.28
    lat(mb, AZ(0, yc, 0), [(0.025, 0.15, IRON), (0.045, 0.15, IRON), (0.055, 0.14, GUNM), (0.055, 0.07, GUNM), (0.09, 0.06)], 12, cap1=GUNM)
    R, turns, steps = 0.105, 4, 10
    z0, z1 = 0.065, 0.335
    pts = [(R * math.cos(2 * math.pi * i / steps), yc + R * math.sin(2 * math.pi * i / steps), z0 + (z1 - z0) * i / (turns * steps)) for i in range(turns * steps + 1)]
    with mb.part("Spring", pivot=(0, yc, z0)):                                        # squeezed and let go: scaled along local Z from its foot
        hose(mb, pts, 0.023, C, n=5, sub=1, cap0=CD, cap1=CD)
    for sx in (-1, 1):
        a = AZ(sx * 0.20, yc, 0)
        lat(mb, a, [(0.025, 0.045, IRON), (0.04, 0.045, IRON), (0.05, 0.036, GUNM), (0.20, 0.036, GRAY), (0.215, 0.036, GUNM), (0.215, 0.021)], 8, bev=0.003)
        bolt(mb, (sx * 0.20, yc + 0.036, 0.12), (0, 1, 0), r=0.01)
    with mb.part("Cap", pivot=(0, yc, z1)):                                           # rides the spring's top (local Z), the rams' rods with it
        lat(mb, AZ(0, yc, 0), [(0.32, 0.0, GUNM), (0.32, 0.145, IRON), (0.345, 0.155, CD), (0.375, 0.155, C), (0.39, 0.14, C), (0.39, 0.06, HAZ), (0.405, 0.05)], 12, cap1=HAZ)
        for sx in (-1, 1):
            lat(mb, AZ(sx * 0.20, yc, 0), [(0.07, 0.02, LIGHT), (0.36, 0.02)], 8, cap0=LIGHT)
            bolt(mb, (sx * 0.20, yc, 0.392), (0, 0, 1), r=0.016)
        cb(mb, -0.235, 0.235, yc - 0.03, yc + 0.03, 0.352, 0.392, IRON, b=0.008)         # the yoke that ties the rams to the cap
    # air bottle on the plate and its line
    T = AXX(0, 0.08, 0.25)
    lat(mb, T, [(-0.19, 0.03, GRAY), (-0.175, 0.05, METAL), (-0.15, 0.05, CL), (-0.04, 0.05, C), (0.04, 0.05, CL), (0.15, 0.05, METAL), (0.175, 0.05, METAL), (0.19, 0.03)], 10,
        cap0=GRAY, cap1=GRAY)
    for sx in (-1, 1):
        cb(mb, sx * 0.11 - 0.015, sx * 0.11 + 0.015, 0.025, 0.14, 0.19, 0.31, IRON, b=0.005)
    hose(mb, [(0.19, 0.08, 0.25), (0.245, 0.085, 0.22), (0.25, 0.13, 0.12), (0.20, 0.20, 0.06), (0.13, 0.24, 0.05)], 0.013, RUBBER, n=5, sub=3)
    return mb

MODELS = [("Mount_Rocket", mount_rocket), ("Mount_Homing", mount_homing), ("Mount_Gun", mount_gun), ("Mount_Mine", mount_mine), ("Mount_Oil", mount_oil),
          ("Mount_Shockwave", mount_shock), ("Mount_Nitro", mount_nitro), ("Mount_Shield", mount_shield), ("Mount_Emp", mount_emp),
          ("Mount_Teleport", mount_teleport), ("Mount_Leader", mount_leader), ("Mount_Hook", mount_hook), ("Mount_Ghost", mount_ghost),
          ("Mount_Smoke", mount_smoke), ("Mount_FakeBox", mount_fakebox), ("Mount_Jump", mount_jump), ("Mount_BoostThief", mount_thief),
          ("Mount_Mirror", mount_mirror)]
TAIL = ("Mount_Mine", "Mount_Oil", "Mount_Nitro", "Mount_Smoke", "Mount_FakeBox", "Mount_Jump")

# ================================================================== build / check / sheet
def family(ob):
    """the kit's object and its moving parts"""
    return [ob] + [c for c in ob.children_recursive if c.type == "MESH"]

def _cut_ngons(bm):
    """concave caps: cut them here rather than leave it to the importer. Returns the area gained (> 0: a triangle left its polygon)"""
    bm.normal_update()                             # the polyfill projects along the face normal: it must be there
    ng = [f for f in bm.faces if len(f.verts) > 4]
    if not ng:
        return 0.0
    before = sum(f.calc_area() for f in ng)
    out = bmesh.ops.triangulate(bm, faces=ng, quad_method="BEAUTY", ngon_method="EAR_CLIP")
    return sum(f.calc_area() for f in out["faces"]) - before

def export_kit(ob):
    """export_one's settings, the kit's parts with it (children of the one root, so Unity keeps them as its children)"""
    keep = ob.location.copy()
    ob.location = (0, 0, 0)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    for o in family(ob):
        o.select_set(True)
    bpy.context.view_layer.objects.active = ob
    path = os.path.join(OUT_DIR, ob.name[5:] + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type='FACE',
                             add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
    ob.location = keep
    return path

def build_all():
    L.new_scene()
    _TABLE.clear()
    objs, info, fill = [], {}, {}
    for idx, (name, fn) in enumerate(MODELS):
        mb = fn()
        gained = _cut_ngons(mb.bm)
        x = 4.0 * idx
        ob = mb.build("DECO_" + name, loc=(x, 0, 0))
        objs.append((ob, x))
        # the moving parts: children of the kit, each in its own frame. All of them hang on the kit itself in the file
        # (the exporter's baked axes go wrong one level further down); a part that rides another (parent=) is hung on
        # it by the game when the kit is made (CombatKit.Riders).
        for pname, (pmb, frame, parent) in mb.parts.items():
            assert len(pmb.bm.faces), "empty part %s of %s" % (pname, name)
            assert parent is None or parent in mb.parts, "%s of %s rides a part that is not there" % (pname, name)
            bmesh.ops.transform(pmb.bm, matrix=frame.inverted(), verts=pmb.bm.verts)
            gained += _cut_ngons(pmb.bm)
            child = pmb.build("%s_%s" % (name[6:], pname), parent=ob)
            child.matrix_parent_inverse = Matrix.Identity(4)
            child.matrix_basis = frame
            child["rides"] = parent or ""
        fill[name] = round(gained, 7)
    bpy.context.view_layer.update()
    for ob, x in objs:
        vs = [o.matrix_world @ v.co - Vector((x, 0, 0)) for o in family(ob) for v in o.data.vertices]
        bb = [(min(c[i] for c in vs), max(c[i] for c in vs)) for i in range(3)]
        name = ob.name[5:]
        tris = sum(len(p.vertices) - 2 for o in family(ob) for p in o.data.polygons)
        warn = []
        if bb[2][0] < -1e-5:
            warn.append("below z=0")
        if not 600 <= tris <= 3000:
            warn.append("tris")
        if abs(fill.get(name, 0.0)) > 1e-5:
            warn.append("cap fill %s" % fill[name])
        if name in TAIL and (bb[1][0] < -1e-5 or bb[1][1] > 0.80):
            warn.append("tail reach")
        if name not in TAIL and bb[2][1] > 0.80:
            warn.append("too tall")
        info[name] = {"size_xyz": [round(b - a, 4) for a, b in bb], "bbox": [[round(a, 4), round(b, 4)] for a, b in bb], "tris": tris,
                      "scale": [round(c, 4) for c in ob.scale], "origin": [round(c - (x if i == 0 else 0), 4) for i, c in enumerate(ob.location)], "warn": warn,
                      "parts": {o.name: {"at": [round(c, 4) for c in o.matrix_world.translation - Vector((x, 0, 0))],
                                         "euler_deg": [round(math.degrees(a), 2) for a in o.matrix_world.to_euler()],
                                         "rides": o.get("rides", "")} for o in family(ob)[1:]}}
    return objs, info

def readback(out_dir, built):
    from io_scene_fbx import parse_fbx
    pal = bpy.data.images.load(L.PAL_PATH)
    px = [int(round(v * 255)) for v in pal.pixels[:]]
    def cellrgb(cx, cy):
        i = ((cy * 16 + 8) * 256 + cx * 16 + 8) * 4
        return tuple(px[i:i + 3])
    res = {}
    for name, _ in MODELS:
        path = os.path.join(OUT_DIR, name + ".fbx")
        root, ver = parse_fbx.parse(path)
        gs = {}
        for e in root.elems:
            if e.id == b"GlobalSettings":
                for sub in e.elems:
                    if sub.id == b"Properties70":
                        for p in sub.elems:
                            if p.props and p.props[0] in (b"UpAxis", b"FrontAxis", b"CoordAxis", b"UnitScaleFactor"):
                                gs[p.props[0].decode()] = p.props[4]
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=path)
        ms = [o for o in bpy.data.objects if o.type == "MESH"]
        vs = [o.matrix_world @ v.co for o in ms for v in o.data.vertices]
        bb = [[round(min(v[i] for v in vs), 4), round(max(v[i] for v in vs), 4)] for i in range(3)]
        bad_uv, cells, mats = 0, set(), set()
        for o in ms:
            uv = o.data.uv_layers.active.data
            mats.update(s.material.name if s.material else "-" for s in o.material_slots)
            for p in o.data.polygons:
                cs = set()
                for li in p.loop_indices:
                    u, v = uv[li].uv
                    fu, fv = u * 256.0, v * 256.0
                    cs.add((int(fu // 16), int(fv // 16)))
                    if not (0.5 <= fu % 16 <= 15.5 and 0.5 <= fv % 16 <= 15.5):
                        bad_uv += 1
                if len(cs) != 1:
                    bad_uv += 1
                cells |= cs
        free = [c for c in cells if cellrgb(*c) == (128, 128, 128)]
        b0 = built.get(name, {}).get("bbox")
        same = bool(b0) and all(abs(b0[i][k] - bb[i][k]) < 2e-3 for i in range(3) for k in range(2))
        res[name] = {"reimport_bbox_xyz": bb, "size_xyz": [round(b[1] - b[0], 4) for b in bb], "base_z": bb[2][0], "matches_build": same, "meshes": len(ms),
                     "names": [o.name for o in ms], "scale": [round(c, 4) for o in ms for c in o.scale][:3],
                     "parts": {o.name: {"at": [round(c, 4) for c in o.matrix_world.translation],
                                        "euler_deg": [round(math.degrees(a), 2) for a in o.matrix_world.to_euler()],
                                        "local_at": [round(c, 4) for c in o.matrix_local.translation],
                                        "parent": o.parent.name if o.parent else None} for o in ms},
                     "loc": [round(c, 4) for o in ms for c in o.location][:3], "tris": sum(len(p.vertices) - 2 for o in ms for p in o.data.polygons),
                     "uv_outside_cell": bad_uv, "cells_used": len(cells), "free_cells_used": free, "materials": sorted(mats), "file_axes": gs,
                     "fbx_bytes": os.path.getsize(path)}
    json.dump(res, open(os.path.join(out_dir, "mounts_v2_readback.json"), "w", encoding="utf-8"), indent=1)
    return res

def sheet(out_dir, objs):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.render.image_settings.file_format = "PNG"
    sh = sc.display.shading
    sh.light = "STUDIO"; sh.color_type = "TEXTURE"; sh.show_cavity = True; sh.show_shadows = False; sh.show_object_outline = False
    sh.show_backface_culling = True
    w = bpy.data.worlds.new("W"); w.color = (0.42, 0.47, 0.52); sc.world = w
    cd = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("_cam_tmp", cd); sc.collection.objects.link(cam)
    cd.type = "ORTHO"; cd.clip_start = 0.05; cd.clip_end = 200; sc.camera = cam
    DX, DZ, COLS, ROWS = 1.5, 1.3, 3, 3
    keep = [(ob, ob.location.copy()) for ob, _ in objs]
    for half in range(2):
        part = objs[half * 9:(half + 1) * 9]
        for ob, _ in objs:
            for o in family(ob):
                o.hide_render = True
        for i, (ob, _) in enumerate(part):
            for o in family(ob):
                o.hide_render = False
            ob.location = ((i % COLS) * DX, 0.0, -(i // COLS) * DZ)
        bpy.context.view_layer.update()
        c = Vector(((COLS - 1) * DX / 2, 0.15, -(ROWS - 1) * DZ / 2 + 0.3))
        for tag, az, el in (("rear", math.radians(24), math.radians(24)), ("front", math.radians(180 - 28), math.radians(20))):
            d = Vector((math.sin(az) * math.cos(el), math.cos(az) * math.cos(el), math.sin(el)))
            cam.location = c + d * 30
            cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
            cd.ortho_scale = 4.6
            sc.render.resolution_x, sc.render.resolution_y = 1800, 1560
            sc.render.filepath = os.path.join(out_dir, "mounts_v2_%s_%d.png" % (tag, half + 1))
            bpy.ops.render.render(write_still=True)
    for ob, loc in keep:
        ob.location = loc
        for o in family(ob):
            o.hide_render = False
    bpy.data.objects.remove(cam)

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out_dir = argv[argv.index("--out") + 1] if "--out" in argv else tempfile.gettempdir()
    os.makedirs(out_dir, exist_ok=True)
    pal_before = _md5(L.PAL_PATH)
    objs, INFO = build_all()
    INFO["_palette_fallbacks"] = dict(PAL_MISS)
    assert not L._P["new"], "the build must not add palette cells: %r" % (L._P["new"],)
    if "--dry" not in argv:
        new = L.finish(OUT_BLEND)
        assert not new
        for ob, x in objs:
            export_kit(ob)
    if "--sheet" in argv:
        sheet(out_dir, objs)
    INFO["_palette_new_cells"] = dict(L._P["new"])
    INFO["_palette_file_unchanged"] = _md5(L.PAL_PATH) == pal_before
    json.dump(INFO, open(os.path.join(out_dir, "mounts_v2_info.json"), "w", encoding="utf-8"), indent=1)
    print("MOUNTS_V2_INFO " + json.dumps(INFO))
    if "--check" in argv:
        RB = readback(out_dir, INFO)
        print("MOUNTS_V2_READBACK " + json.dumps(RB))
