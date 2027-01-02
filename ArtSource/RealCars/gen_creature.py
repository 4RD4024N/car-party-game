"""The night hunt's creature ("Yaratık"): a hearse that something has grown into.

Built for Unity (ARABA_MODELI_TEKNIK.md) from carskin surfaces: the flayed face, mouth, eyes, torn flanks, gashes and seams are
drawn into the skin; teeth, bones, fingers, chains and veins are parts; wheels from carwheels.py. The two flanks are not alike.
Flesh, bone, teeth and rust are drawn in one texture (creature_atlas.py), written beside the .blend.

  blender -b --python gen_creature.py -- <out .blend>

The game's measures stay: wheels at x 0.90, y -1.55 / 1.45, radius 0.38; the hull is the box round everything but the
wheels, less 0.2 (X_MAX, Y_MIN, Y_MAX): outermost thorns, fangs and tail bones are set on it. The eyes are the
headlamps; their lenses, the claw marks and the turn-lamp boils glow by themselves.

The lower jaw is a node of its own, body_jaw (skin, teeth, tongue, the throat's floor), and so are the strings of flesh at
the mouth's corners, body_strings. The game swings the one about JAW_HINGE and stretches the other from STRINGS_TOP
(CreatureMotion.cs holds the same numbers). It opens 17 degrees at most: past that the underside
shows over the jaw. JAW=<degrees> builds it open, to look at.
"""
import bpy, bmesh, math, sys, os, random
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
import carskin as sk
import cargrid as cg
from creature_atlas import CreatureAtlas
from mathutils.kdtree import KDTree
from carparts import Geo, lerp, lin, clamp, smooth01
from carskin import Pchip, Region, Line
from mathutils import Vector

NAME = "creature"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None

cp.reset()
ATLAS = CreatureAtlas(NAME)
cg.materials(ATLAS,
             Glass=((0.012, 0.013, 0.016), 0.0, 0.10, 1.0),
             Flesh=((0.17, 0.024, 0.022), 0.0, 0.45),
             FleshDark=((0.060, 0.010, 0.012), 0.0, 0.50),
             Throat=((0.016, 0.003, 0.004), 0.0, 0.60),
             Vein=((0.055, 0.006, 0.022), 0.0, 0.35),
             Bone=((0.40, 0.33, 0.21), 0.0, 0.70),
             Teeth=((0.46, 0.35, 0.15), 0.0, 0.40),
             Claw=((0.020, 0.015, 0.013), 0.0, 0.40),
             Chain=((0.070, 0.066, 0.066), 0.5, 0.50),
             Rust=((0.10, 0.040, 0.018), 0.3, 0.80),
             Tire=((0.065, 0.065, 0.065), 0.0, 0.95),
             Rim=((0.115, 0.060, 0.034), 0.4, 0.70),
             RimShade=((0.045, 0.024, 0.015), 0.3, 0.80),
             RimDark=((0.012, 0.009, 0.008), 0.0, 0.80),
             Pupil=((0.006, 0.004, 0.003), 0.0, 0.40),
             EyeLens=((0.5, 0.33, 0.04), 0.0, 0.20, 1.0, (1.0, 0.62, 0.08, 1.6)),
             TailLens=((0.45, 0.04, 0.03), 0.0, 0.20, 1.0, (0.9, 0.05, 0.02, 0.8)),
             TurnLens=((0.5, 0.27, 0.04), 0.0, 0.20, 1.0, (1.0, 0.5, 0.05, 0.8)))

WX, WR = 0.90, 0.38
YA_F, YA_R = -1.55, 1.45
X_MAX = 1.0426                      # box round everything but the wheels
Y_MIN, Y_MAX = -2.480, 2.5265
Z_MAX = 2.30
HOOD_CAMERA = (0.0, -1.13, 1.41)
ARCH = 0.48
YF, YR, HW = -2.400, 2.400, 1.000


def crv(pts, steps=4):
    P = [Vector(p) for p in pts]
    if len(P) < 3 or steps <= 1:
        return P
    out = []
    for i in range(len(P) - 1):
        p0 = P[i - 1] if i > 0 else P[i] * 2 - P[i + 1]
        p1, p2 = P[i], P[i + 1]
        p3 = P[i + 2] if i + 2 < len(P) else P[i + 1] * 2 - P[i]
        for s in range(steps):
            t = s / steps
            out.append(0.5 * (p1 * 2 + (p2 - p0) * t + (p0 * 2 - p1 * 5 + p2 * 4 - p3) * (t * t) + (p1 * 3 - p0 - p2 * 3 + p3) * (t ** 3)))
    out.append(P[-1])
    return out


OUTW = {'top': Vector((0, 0, 1)), 'front': Vector((0, -1, 0)), 'rear': Vector((0, 1, 0))}


def skin(surf, view, a, b, sx=1):
    """(point, outward normal) of the skin under a point of a flat view - 'side' (y, z) on the side sx; 'top' (x, y),
    'front' / 'rear' (x, z) - or None."""
    h = surf.side(a, b, sx) if view == 'side' else surf.view(view, a, b)
    if h is None:
        return None
    n = h[1].normalized()
    if n.dot(Vector((sx, 0, 0)) if view == 'side' else OUTW[view]) < 0:
        n = -n
    return h[0].copy(), n


GRAIN = []            # (point, turn round the horn 0..1, way along it 0..1)


def tagged_sweep(g, path, r, mat, N, scale, up=None, t0=0.0, t1=1.0):
    """A round sweep whose points go into GRAIN; t0..t1: the stretch of the texture's length it takes."""
    n0 = len(g.bm.verts)
    fs = g.sweep(path, cp.circle(r, N), mat, up=up, scale=scale)
    new = list(g.bm.verts)[n0:]
    rings = len(new) // N
    for i, v in enumerate(new):
        GRAIN.append((v.co.copy(), (i % N) / N, lerp(t0, t1, (i // N) / max(1, rings - 1))))
    return fs


def bone(g, pts, r, mat="Bone", N=7, steps=3, joints=(), swell=0.45, ends=(0.8, 0.5), up=None, flat=1.0, t=(0.25, 0.75), fade=(0.10, 0.10)):
    """A long bone or a finger through the points: thick at its joints (0..1 along it), its ends 'ends' of r; fade: how much of
    each end thins away into the flesh."""
    def sc(i, s):
        k = lerp(ends[0], ends[1], s) * (1.0 + sum(swell * math.exp(-((s - j) / 0.045) ** 2) for j in joints))
        k *= max(0.22, min(1.0, s / fade[0], (1.0 - s) / fade[1]) ** 0.6)
        return (k * flat, k)
    return tagged_sweep(g, crv(pts, steps), r, mat, N, sc, up, *t)


def horn(g, pts, r, mat="Bone", N=7, steps=3, power=0.85, tip=0.07, up=None, flat=1.0, knob=0.0):
    """A horn through the points (smoothed), round at its root (radius r; 'flat' squeezes it across 'up'), tapering
    to its tip; knob swells the root."""
    def sc(i, t):
        s = max(tip, (1.0 - t) ** power)
        if knob:
            s *= 1.0 + knob * math.exp(-(t / 0.10) ** 2)
        return (s * flat, s)
    return tagged_sweep(g, crv(pts, steps), r, mat, N, sc, up)


VEIN_TO = {"where": None, "geos": {}}      # where(point) -> a crash panel's name or None, and the Geos the parts on panels go to


def vein(g, surf, view, pts, r=0.013, sx=1, mat="Vein", N=5, steps=4, taper=0.55):
    """A vein crawling over the skin along the points of a flat view, half sunk, thinning toward its end. Where it
    crosses onto a crash panel (VEIN_TO) it is cut there, both ends sunk, the panel's piece in the panel's Geo."""
    P = [h for h in (skin(surf, view, p[0], p[1], sx) for p in crv(pts, steps)) if h is not None]
    low = [h for h in P if view == 'top' and h[0].z < sh.top.z(h[0].x, h[0].y) - 0.05]     # fell past the skin into a bay
    if low:
        print("VEIN %d point(s) under the skin left out, first at (%.3f %.3f %.3f)" % ((len(low),) + tuple(low[0][0])))
        P = [h for h in P if not any(h is q for q in low)]
    if len(P) < 3:
        return []
    keys = [VEIN_TO["where"](p) if VEIN_TO["where"] else None for p, n in P]
    runs = []
    for i, k in enumerate(keys):
        if runs and runs[-1][0] == k:
            runs[-1][2] = i + 1
        else:
            runs.append([k, i, i + 1])
    for i in range(len(runs) - 1, 0, -1):      # a run of fewer than 3 points joins the one before
        if runs[i][2] - runs[i][1] < 3 or runs[i - 1][2] - runs[i - 1][1] < 3:
            runs[i - 1][2] = runs[i][2]
            del runs[i]
    n, out = len(P), []
    for k, a, b in runs:
        Q = P[a:min(b + 1, n)]
        path = [p + nr * (r * 0.30) for p, nr in Q]
        path[0] = Q[0][0] - Q[0][1] * r
        path[-1] = Q[-1][0] - Q[-1][1] * r
        t0, t1 = a / (n - 1), (a + len(Q) - 1) / (n - 1)
        tg = VEIN_TO["geos"].setdefault(k, Geo()) if k else g
        out += tg.tube(path, r, mat, N, scale=lambda i, t, t0=t0, t1=t1: (1.0 - taper * (t0 + (t1 - t0) * t),) * 2)
    return out


def along(P, s):
    acc = 0.0
    for a, b in zip(P, P[1:]):
        l = (b - a).length
        if s <= acc + l or b is P[-1]:
            return a + (b - a) * clamp((s - acc) / l, 0.0, 1.0), (b - a).normalized()
        acc += l


def chain(g, pts, pitch=0.086, w=0.048, r=0.0068, mat="Chain", ref=(1, 0, 0), steps=4):
    """Links along the points (smoothed), every other one turned a quarter. Returns the last link's far end."""
    P = crv(pts, steps)
    total = sum((b - a).length for a, b in zip(P, P[1:]))
    n = max(1, int(round(total / pitch)))
    step = total / n
    half = 0.72 * step
    ra, st = w / 2 - r, max(0.0, half - w / 2)
    section = cp.circle(r, 4, math.pi / 4)
    for i in range(n):
        c, T = along(P, (i + 0.5) * step)
        B = Vector(ref) - T * Vector(ref).dot(T)
        if B.length < 1e-4:
            B = cp._perp(T)[0]
        B.normalize()
        A = B if i % 2 == 0 else T.cross(B).normalized()
        path = [c + T * (st + ra * math.cos(a)) + A * (ra * math.sin(a)) for a in (math.radians(-90 + 60 * k) for k in range(4))]
        path += [c + T * (-st + ra * math.cos(a)) + A * (ra * math.sin(a)) for a in (math.radians(90 + 60 * k) for k in range(4))]
        g.sweep(path, section, mat, up=T.cross(A).normalized(), closed=True)
    return P[-1]


def hook(g, top, size=0.09, mat="Rust", turn=0.0):
    c, s = math.cos(turn), math.sin(turn)
    pts = [Vector(top) + Vector((u * size * c, u * size * s, v * size))
           for u, v in ((0.0, 0.2), (0.0, -0.45), (0.10, -0.80), (0.38, -1.0), (0.68, -0.80), (0.80, -0.42))]
    return horn(g, pts, 0.011, mat, N=5, steps=2, power=0.5, tip=0.14)


def leaf(a, b, w, n=7, belly=0.0, power=0.8):
    """A leaf (a slit eye, a claw mark, a gash) from a to b in a flat view: w wide in the middle. belly (-1..1) moves
    the width to one side."""
    A, B = Vector(a), Vector(b)
    t = (B - A).normalized()
    nr = Vector((-t.y, t.x))
    L = (B - A).length
    one = [A + t * (L * s) + nr * (w * 0.5 * (1 + belly) * math.sin(math.pi * s) ** power) for s in lin(0.0, 1.0, n)]
    two = [A + t * (L * s) - nr * (w * 0.5 * (1 - belly) * math.sin(math.pi * s) ** power) for s in lin(0.0, 1.0, n)]
    return [tuple(p) for p in two] + [tuple(p) for p in reversed(one[1:-1])]


def ragged(R, seed, N=44):
    """A torn wheel opening: a circle of about R, uneven; [(dy, dz)] about the wheel's centre, counter-clockwise seen
    from the car's left, from 12 degrees under the rear of the axle line."""
    rnd = random.Random(seed)
    p1, p2, p3 = (rnd.uniform(0.0, 2 * math.pi) for _ in range(3))
    out = []
    for i in range(N):
        t = 2 * math.pi * i / N - math.radians(12)
        rr = R * (1.0 + 0.030 * math.sin(3 * t + p1) + 0.020 * math.sin(7 * t + p2) + 0.010 * math.sin(13 * t + p3))
        out.append((rr * math.cos(t), rr * math.sin(t)))
    return out


def blobpoly(c, r, seed, aspect=1.0, rot=0.0, N=16, wob=0.22):
    rnd = random.Random(1000 + seed)
    ph = [rnd.uniform(0.0, 2 * math.pi) for _ in range(3)]
    cr, sr = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    out = []
    for i in range(N):
        t = 2 * math.pi * i / N
        rr = r * (1.0 + wob * (0.5 * math.sin(2 * t + ph[0]) + 0.3 * math.sin(3 * t + ph[1]) + 0.2 * math.sin(5 * t + ph[2])))
        u, v = rr * math.cos(t) * aspect, rr * math.sin(t)
        out.append((c[0] + u * cr - v * sr, c[1] + u * sr + v * cr))
    return out


WID = Pchip([-2.40, -2.10, -1.55, -0.60, 1.45, 2.05, 2.40], [0.940, 0.985, 1.000, 0.995, 0.995, 0.985, 0.955])


def outline(x, y):
    k = x / HW
    y2 = y + 0.035 * k * k * smooth01((-1.95 - y) / 0.45) - 0.020 * k * k * smooth01((y - 1.95) / 0.45)
    return x * WID(clamp(y, YF, YR)) / HW, y2


G = sk.Guide([outline(p.x, p.y) for p in sk.arc_path([(0, YF), (HW, YF), (HW, YR), (0, YR)], [0.17, 0.15], 0.004)])
G.T[0], G.T[-1] = (1.0, 0.0), (-1.0, 0.0)
assert np.all(np.diff(G.P[:, 1]) > -1e-9), "outline folds back"
U = G.U
uy = G.u_of_y
UN, UT = 0.60, 0.62


# flanks dented inward only, so the body is never wider than drawn
def dent(y, z):
    n1 = math.sin(2.3 * y + 1.1) * math.cos(3.1 * z + 0.4)
    n2 = math.sin(5.1 * y - 0.7) * math.sin(2.0 * z + 1.3)
    return 0.016 * 0.5 * (1.0 - n1) + 0.006 * 0.5 * (1.0 - n2)


def heave(x, y):
    ax = abs(x)
    return (1.0 - smooth01((ax - 0.70) / 0.20)) * (0.012 * math.sin(1.7 * y + 0.9) * math.cos(2.9 * ax + 0.6)
                                                 + 0.005 * math.sin(5.1 * y - 0.7) * math.sin(4.3 * ax + 1.3))


class _Sec:
    def __init__(self, base, y):
        self.b, self.y = base, y

    def __call__(self, z):
        return self.b(z) + dent(self.y, z)

    def d(self, z):
        return self.b.d(z) + (dent(self.y, z + 1e-3) - dent(self.y, z - 1e-3)) / 2e-3


class Dented(sk.Side):
    def sec(self, u):
        return _Sec(sk.Side.sec(self, u), self.g.at(u)[1])


ZB = Pchip([-2.50, -2.40, -2.10, -1.55, -0.60, 1.45, 2.10, 2.40, 2.50], [0.400, 0.400, 0.360, 0.330, 0.315, 0.315, 0.345, 0.385, 0.385])
ZC = Pchip([-2.60, -2.40, -2.00, -1.40, -0.93, -0.60, 0.50, 2.60], [1.075, 1.105, 1.135, 1.158, 1.168, 1.168, 1.000, 0.800])
ZE = Pchip([-2.60, -2.40, -2.00, -1.40, -0.93, -0.60, 0.50, 2.60], [1.075, 1.090, 1.108, 1.126, 1.136, 1.136, 1.000, 0.800])
ZP = sk.profile([(-1.40, 0.700), (-0.24, 1.830), (1.50, 1.930), (2.05, 1.900), (2.62, 1.380)], [0.22, 3.0, 0.40])


def t_low(x, y):
    t = min(abs(x) / 0.86, 1.05)
    return ZE(y) + (ZC(y) - ZE(y)) * (1.0 - t ** 2.5) + heave(x, y)


def t_can(x, y):
    ax = abs(x)
    return ZP(y - 0.05 * (ax / 0.8) ** 2 * (1.0 - smooth01((y + 0.30) / 0.40))) - 0.05 * x * x + heave(x, y)


def zedge(y):
    x = WID(y) - 0.022
    return max(t_low(x, y), t_can(x, y))


def section(y, kind):
    """(z, inward offset) rows, bottom to top. 0-2: the lower edge tucked under; 3-4: the slab of a flank up to its
    crease (the thorns' line); then 'wing': 5-6 the bonnet's edge, on past it - 'cabin': 5-6 the sill, 7 the foot of
    the glass, the upright side leaning in a little to the roof (9) and on."""
    zb = ZB(y)
    rows = [(zb, 0.050), (zb + 0.04, 0.020), (zb + 0.12, 0.004), (0.70, 0.0), (0.98, 0.0)]
    if kind == 'cabin':
        return rows + [(1.10, 0.004), (1.155, 0.012), (1.175, 0.045), (1.48, 0.085), (1.76, 0.120), (1.92, 0.22), (2.15, 0.45)]
    ze = zedge(y)
    return rows + [(ze - 0.04, 0.008), (ze, 0.022), (ze + 0.04, 0.045), (ze + 0.12, 0.10), (ze + 0.25, 0.22), (ze + 0.45, 0.42), (ze + 0.70, 0.67)]


NOSE = [(0.400, 0.030), (0.430, 0.010), (0.480, 0.000), (0.700, 0.000), (0.980, 0.004), (1.045, 0.012), (1.090, 0.028), (1.125, 0.060),
        (1.20, 0.16), (1.33, 0.32), (1.53, 0.55), (1.80, 0.85)]
TAIL = [(0.385, 0.030), (0.415, 0.010), (0.470, 0.000), (0.700, 0.000), (0.980, 0.000), (1.100, 0.004), (1.155, 0.010), (1.175, 0.014),
        (1.48, 0.030), (1.70, 0.10), (1.86, 0.19), (2.10, 0.45)]
Y_W, Y_C = -0.96, -0.82
SECT = [(-2.05, 'wing'), (-1.55, 'wing'), (-1.15, 'wing'), (Y_W, 'wing'), (Y_C, 'cabin'), (-0.40, 'cabin'), (0.40, 'cabin'), (1.45, 'cabin'),
        (2.05, 'cabin')]
side = Dented(G, [(0.0, NOSE), (UN, NOSE)] + [(uy(y), section(y, k)) for y, k in SECT] + [(U - UT, TAIL), (U, TAIL)],
              kinks={4: [(0.0, 0.0), (UN, 0.0), (uy(-2.05), 0.5), (uy(2.05), 0.5), (U - UT, 0.0), (U, 0.0)],
                     6: [(0.0, 0.0), (uy(Y_W), 0.0), (uy(Y_C), 1.0), (uy(2.05), 1.0), (U - UT, 0.0), (U, 0.0)],
                     7: [(0.0, 0.0), (uy(Y_W), 0.0), (uy(Y_C), 1.0), (uy(2.05), 1.0), (U - UT, 0.0), (U, 0.0)]})

SETBACK = Pchip([0.0, UN, uy(-2.05), uy(-1.15), uy(Y_C), uy(-0.40), uy(1.45), uy(2.05), U - UT, U],
                [0.025, 0.028, 0.035, 0.035, 0.022, 0.030, 0.035, 0.040, 0.035, 0.035])
ZROWS = [0.44, 0.50, 0.56, 0.62, 0.76, 0.83, 0.90, 1.04, 1.24, 1.30, 1.36, 1.42, 1.54, 1.60, 1.66, 1.82]
sh = sk.Shell(side, t_low, t_can, sk.stations(G, 0.092, 0.040, at=[UN, uy(Y_W), uy(Y_C), U - UT]), SETBACK, k=3, zrows=ZROWS,
              top_step=0.105, top_w=1.0)
Y_COWL = sh.feet[0]
uAF, uAR = uy(YA_F), uy(YA_R)
ZT_TAIL = sh.z_top(U)
print("TAIL top", round(ZT_TAIL, 3), "cowl", round(Y_COWL, 3))


def zrow(k, y):
    return side.zf[k](uy(y))


def zt(y):
    return sh.z_top(uy(y))


def SV(pts):
    return [(uy(p[0]), p[1]) for p in pts]


def TP(pts):
    return [(U - p[0], p[1]) for p in pts]


def same(pts):
    return [(p[0], p[1]) for p in pts]


def gash(R, conv, a, b, w, seed=0, torn=0.0):
    lf = leaf(a, b, w, 11 if torn else 9, belly=0.25 * math.sin(seed * 1.7))
    if torn:
        rnd = random.Random(300 + seed)
        mid = Vector(((a[0] + b[0]) / 2, (a[1] + b[1]) / 2))
        along_ = (Vector(b) - Vector(a)).normalized()
        out = []
        for p in lf:
            v = Vector(p) - mid
            u = along_ * v.dot(along_)
            out.append(tuple(mid + u + (v - u) * (1.0 + torn * 2.4 * (rnd.random() - 0.5)) + along_ * 0.02 * (rnd.random() - 0.5)))
        lf = out
    R.append(Region(conv(sk.offset_poly(lf, 0.024)), inner=conv(sk.offset_poly(lf, 0.008)), level=0.012, mat="Flesh", ramp_mat="Flesh",
                    sharp=(False, False), step=0.04))
    R.append(Region(conv(lf), level=-0.014, ramp=0.008, mat="FleshDark", ramp_mat="FleshDark", sharp=(False, True), step=0.04))


def seam(R, L, path, closed=False):
    rg, ln = sk.groove(path, closed=closed, width=0.026, depth=0.012, mat="FleshDark", step=0.05)
    R += rg
    L += ln


# crash panels' shut lines (flesh seams; cut along their middle). Side view (y, z) / tail (distance from its centre line, z)
DOOR_PATH = [(-0.52, 0.25), (-0.52, 1.10), (0.40, 1.10), (0.40, 0.25)]          # the door: the old seams joined over the top
GATE_PATH = [(-0.20, 1.14), (0.47, 1.14), (0.47, 0.60), (0.40, 0.555), (-0.20, 0.555)]       # the tailgate under the rear glass
RG = 0.60           # the bumpers' cut round the torn wheel openings
Z_FB, U_FB = 0.80, 0.722        # the front corners: under the flank's swellings, between the mouth's lip and the turn lamp
Z_RB = 0.53                     # the rear bumper: the tail's lower band under the turn lamps


def wheel_arc(uc, a0, a1, n=12):
    return [(uc + RG * math.cos(math.radians(a)), WR + RG * math.sin(math.radians(a))) for a in np.linspace(a0, a1, n)]


def bumper_front_path():
    a0 = 180.0 - math.degrees(math.asin((Z_FB - WR) / RG))
    u1 = uAF + RG * math.cos(math.radians(a0))
    pts = [(U_FB, 0.25), (U_FB, Z_FB)] + [(u, Z_FB) for u in np.linspace(U_FB, u1, 8)[1:-1]]
    pts = [(p.x, p.y) for p in sk.round_poly(pts, [0.0, 0.04] + [0.0] * (len(pts) - 2), 4, closed=False)]
    return pts + wheel_arc(uAF, a0, 215.0)


def bumper_rear_path():
    a0 = math.degrees(math.asin((Z_RB - WR) / RG))
    u1 = uAR + RG * math.cos(math.radians(a0))
    pts = TP([(0.40, 0.555), (0.52, Z_RB)]) + [(u, Z_RB) for u in np.arange(U - 0.60, u1 + 0.04, -0.10)]
    return pts + wheel_arc(uAR, a0, -35.0)


def closed_below(path, z=-1.0):
    return list(path) + [(path[-1][0], z), (path[0][0], z)]


MW = 0.645


def z_up(x):
    """The upper lip: high under the nose, down to the corners."""
    return 0.872 - 0.050 * (abs(x) / MW) ** 1.6


def z_lo(x):
    return 0.462 + 0.105 * (abs(x) / MW) ** 2.4


def mouth_outline(n=16, jag=0.007):
    xs = lin(-0.58, 0.58, n + 1)
    lower = [(x, z_lo(x) + (jag if i % 2 else -jag)) for i, x in enumerate(xs)]
    upper = [(x, z_up(x) + (jag if i % 2 else -jag)) for i, x in enumerate(reversed(xs))]
    zl, zu = z_lo(0.58), z_up(0.58)
    right = [(0.625, zl + 0.055), (MW, 0.5 * (zl + zu)), (0.625, zu - 0.055)]
    left = [(-x, z) for x, z in reversed(right)]
    return lower + right + upper + left


MOUTH = mouth_outline()
JAW_HINGE = (-1.950, 0.600)     # y, z of the line across the creature the jaw swings about, by the back of the throat
STRINGS_TOP = 0.838
# the jaw is cut along the bumper's seam up to the height of the mouth's corner, then across to it
Z_JAW = 0.5 * (z_lo(0.58) + z_up(0.58))
EYE = leaf((0.180, 0.938), (0.545, 1.030), 0.064, 9, belly=-0.50)
EYE_C = (0.350, 0.968)
SOCKET = 0.030
RAG_F, RAG_R = ragged(ARCH, 3), ragged(ARCH, 8)
# small eyes round the two great ones, (u, z, radius): the sides differ
SMALL_EYES = {True: [(0.640, 1.012, 0.0165), (0.660, 0.945, 0.0120)], False: [(0.632, 1.000, 0.0125), (0.672, 0.962, 0.0180)]}
# the skin gone from the whole face: a torn edge over the brow, down the cheek (clear of the bumper's cut) and under the jaw
FACE = [(0.0, 1.062), (0.10, 1.050), (0.20, 1.066), (0.33, 1.052), (0.45, 1.070), (0.56, 1.056), (0.66, 1.066), (0.755, 1.040), (0.80, 1.046), (0.90, 1.000),
        (1.00, 1.012), (1.12, 0.985), (1.27, 0.975), (1.18, 0.955), (1.30, 0.930), (1.17, 0.915), (1.10, 0.880), (0.98, 0.872), (0.90, 0.850), (0.80, 0.852),
        (0.700, 0.838), (0.696, 0.760), (0.702, 0.680), (0.693, 0.600), (0.700, 0.520), (0.680, 0.446), (0.50, 0.424), (0.25, 0.418), (0.0, 0.420)]
CHEEK = leaf((0.700, 0.880), (1.175, 0.940), 0.052, 9, belly=0.2)       # the mouth's corner torn on round the cheek


def ragged_poly(y0, y1, z0, z1, seed, n=9):
    """An uneven tear about a box in the side view."""
    rnd = random.Random(seed)
    j = lambda k: (rnd.random() - 0.5) * k
    low = [(lerp(y0, y1, i / n) + j(0.05), z0 + (0.055 if i % 2 else 0.0) + j(0.04)) for i in range(n + 1)]
    high = [(lerp(y1, y0, i / n) + j(0.05), z1 - (0.050 if i % 2 else 0.0) + j(0.04)) for i in range(n + 1)]
    return low + [(y1 + 0.07, 0.5 * (z0 + z1) + j(0.08))] + high + [(y0 - 0.07, 0.5 * (z0 + z1) + j(0.08))]


# torn open flanks and the ribs over them (side view)
WOUND = {True: [(0.66, 1.94, 1.235, 1.635, 5)], False: [(0.98, 1.92, 1.235, 1.640, 9)]}
RIBS = {True: (0.74, 0.93, 1.12, 1.31, 1.50, 1.69, 1.86), False: (1.05, 1.23, 1.42, 1.61, 1.80)}
# claw strokes over the doors: from, to, width
SLASH = {True: [((-0.40, 1.010), (0.02, 0.560), 0.046), ((-0.26, 1.030), (0.19, 0.500), 0.060), ((-0.08, 1.010), (0.31, 0.590), 0.042)],
         False: [((0.31, 1.020), (-0.05, 0.640), 0.044), ((0.18, 1.040), (-0.25, 0.500), 0.058), ((0.00, 1.020), (-0.38, 0.560), 0.048)]}
# bonnet and roof (top view of each half): torn places, centre, radius, aspect, turn
CROWN = {True: [((0.45, -1.62), 0.17, 1.5, 62), ((0.40, 0.55), 0.17, 1.7, 80)], False: [((0.43, -1.36), 0.15, 1.7, 100), ((0.42, 1.25), 0.19, 1.6, 95)]}
BROOD = (1.30, 1.44)
BROOD_EYES = [(-0.110, 0.030, 0.030), (0.080, 0.060, 0.022), (0.075, -0.070, 0.027), (-0.115, -0.080, 0.017), (0.27, 0.010, 0.020)]
# rust: centre, radius, aspect, turn
RUST = {True: [((-0.30, 0.36), 0.085, 3.0, 0), ((2.20, 0.90), 0.13, 0.7, 0), ((0.62, 1.02), 0.075, 2.2, 0)],
        False: [((0.10, 0.36), 0.085, 3.2, 0), ((2.22, 1.02), 0.12, 0.8, 0), ((0.70, 0.80), 0.10, 1.0, 40)]}
RUST_TOP = {True: [((0.62, 1.30), 0.10, 2.4, 88), ((0.60, -1.22), 0.08, 2.0, 85)], False: [((0.52, -1.86), 0.10, 1.8, 30), ((0.62, 0.55), 0.10, 2.2, 86)]}
CUR = {"left": True}


def band(y0, y1, lo, m, r=0.0, step=0.06):
    """A side window's outline: from 'lo' over the foot of the glass to 'm' under the roof's edge."""
    ys = list(np.arange(y0, y1 - 1e-6, step)) + [y1]
    n = len(ys)
    pts = [(y, zrow(7, y) + lo) for y in ys] + [(y, zt(y) - m) for y in reversed(ys)]
    if r > 0:
        rr = [0.0] * (2 * n)
        for k in (0, n - 1, n, 2 * n - 1):
            rr[k] = r
        pts = [(p.x, p.y) for p in sk.round_poly(pts, rr, 3)]
    return pts


def side_regions(left):
    CUR["left"] = left
    R, L = [], []
    us = sh.us
    L.append(Line([(u, side.zf[4](u)) for u in us if uy(-2.0) <= u <= uy(2.0)], sharp=True, step=0.3))
    for k in (6, 7):
        L.append(Line([(u, side.zf[k](u)) for u in us if uy(Y_C) <= u <= uy(2.0) and sh.z_top(u) > side.zf[k](u) + 0.05], sharp=True, step=0.3))
    for i, (c, r, asp, rot) in enumerate(RUST[left]):
        R.append(Region(SV(blobpoly(c, r, 140 + i + (0 if left else 20), asp, rot, N=26, wob=0.75)), level=None, mat="Rust", step=0.05))
    for box in WOUND[left]:
        w = SV(ragged_poly(*box))
        R.append(Region(sk.offset_poly(w, 0.016), inner=w, level=0.010, mat="FleshDark", ramp_mat="CarPaint", sharp=(False, True), step=0.06))
        R.append(Region(w, inner=sk.offset_poly(w, -0.030), level=-0.052, mat="FleshDark", ramp_mat="FleshDark", sharp=(True, False), step=0.06))
    for i, (a, b, w) in enumerate(SLASH[left]):
        gash(R, SV, a, b, w, i + (1 if left else 4), 0.30)
    if left:
        for dy, dz, r in BROOD_EYES:
            c = (BROOD[0] + dy, BROOD[1] + dz)
            R.append(Region(SV(sk.ring(c, 1.35 * r, 12)), inner=SV(sk.ring(c, 0.62 * r, 10)), level=-0.026, mat="EyeLens", ramp_mat="Flesh",
                            sharp=(False, False), step=0.2))
            R.append(Region(SV(leaf((c[0], c[1] - 0.50 * r), (c[0], c[1] + 0.50 * r), 0.42 * r, 5)), level=-0.025, mat="Pupil", step=0.2))
    for uc, rag in ((uAF, RAG_F), (uAR, RAG_R)):
        R.append(Region([(uc + 1.115 * dy, WR + 1.115 * dz) for dy, dz in rag], inner=[(uc + dy, WR + dz) for dy, dz in rag], level=0.020,
                        hole=True, ramp_mat="Flesh", sharp=(False, True), step=0.2, name="arch"))
    R.append(Region(FACE + [(-x, z) for x, z in reversed(FACE[1:-1])], level=-0.007, ramp=0.010, mat="Flesh", ramp_mat="FleshDark", sharp=(True, False), step=0.06))
    R.append(Region(sk.offset_poly(MOUTH, 0.030), inner=same(MOUTH), level=0.014, hole=True, ramp_mat="FleshDark", sharp=(False, True), step=0.05,
                    name="mouth"))
    R.append(Region(sk.offset_poly(CHEEK, 0.020), inner=CHEEK, level=0.006, mat="FleshDark", ramp_mat="Flesh", sharp=(False, True), step=0.05))
    R.append(Region(CHEEK, level=-0.034, ramp=0.012, mat="Throat", ramp_mat="FleshDark", sharp=(True, False), step=0.05))
    for u_, z_, r in SMALL_EYES[left]:
        R.append(Region(sk.ring((u_, z_), 1.7 * r, 12), inner=sk.ring((u_, z_), r, 12), level=-0.012, mat="EyeLens", ramp_mat="FleshDark", sharp=(False, True), step=0.2))
        R.append(Region(leaf((u_, z_ - 0.8 * r), (u_, z_ + 0.8 * r), 0.50 * r, 5), level=-0.011, mat="Pupil", step=0.2))
    R.append(Region(sk.offset_poly(EYE, SOCKET), inner=sk.offset_poly(EYE, 0.005), level=-0.034, mat="FleshDark", ramp_mat="FleshDark",
                    sharp=(False, False), step=0.05, name="socket"))
    R.append(Region(same(EYE), level=-0.029, ramp=0.006, mat="TailLens", ramp_mat="FleshDark", sharp=(True, False), step=0.05))       # bloodshot round the lit part
    R.append(Region(sk.offset_poly(EYE, -0.0095), level=-0.024, ramp=0.010, mat="EyeLens", ramp_mat="EyeLens", sharp=(True, False), step=0.05, name="Headlight"))
    # the slit stands through the lit shell (cp.lamp_shell, 5 mm out), so a burning eye still has its pupil
    R.append(Region(leaf((EYE_C[0] + 0.006, EYE_C[1] - 0.026), (EYE_C[0] - 0.006, EYE_C[1] + 0.024), 0.030, 7), level=-0.0135, ramp=0.0025, mat="Pupil", ramp_mat="Pupil",
                    sharp=(True, True), step=0.05))
    R.append(Region(leaf((0.040, 0.905), (0.078, 0.965), 0.030, 7), level=-0.030, ramp=0.006, mat="Throat", ramp_mat="FleshDark", step=0.05))
    R.append(Region(sk.ring((0.800, 0.600), 0.052, 14), inner=sk.ring((0.800, 0.600), 0.038, 14), level=0.006, mat="FleshDark", ramp_mat="FleshDark",
                    sharp=(False, False), step=0.2))
    R.append(Region(sk.ring((0.800, 0.600), 0.036, 14), inner=sk.ring((0.800, 0.600), 0.014, 8), level=0.022, mat="TurnLens", ramp_mat="TurnLens",
                    sharp=(False, False), step=0.2, name="TurnFront"))
    for i in range(3):
        lf = leaf((0.548 + 0.092 * i, 0.838), (0.648 + 0.092 * i, 1.152), 0.052, 7)
        R.append(Region(TP(sk.offset_poly(lf, 0.016)), inner=TP(sk.offset_poly(lf, 0.002)), level=-0.010, mat="FleshDark", ramp_mat="FleshDark",
                        sharp=(False, False), step=0.05))
        R.append(Region(TP(lf), level=-0.004, ramp=0.006, mat="TailLens", ramp_mat="TailLens", step=0.05, name="Brake"))
    R.append(Region(TP(sk.ring((0.770, 0.630), 0.064, 14)), inner=TP(sk.ring((0.770, 0.630), 0.050, 14)), level=0.006, mat="FleshDark",
                    ramp_mat="FleshDark", sharp=(False, False), step=0.2))
    R.append(Region(TP(sk.ring((0.770, 0.630), 0.048, 14)), inner=TP(sk.ring((0.770, 0.630), 0.018, 8)), level=0.024, mat="TurnLens",
                    ramp_mat="TurnLens", sharp=(False, False), step=0.2, name="TurnRear"))
    g = band(-0.50, 0.34, 0.035, 0.085, r=0.03)
    R.append(Region(SV(sk.offset_poly(g, 0.022)), level=0.002, mat="Rust", step=0.06))
    R.append(Region(SV(g), level=-0.006, ramp=0.004, mat="Glass", ramp_mat="Rust", step=0.06, name="glass_side"))
    zw = min(1.56, ZT_TAIL - 0.07)
    g = [(p.x, p.y) for p in sk.round_poly([(-0.20, 1.245), (0.66, 1.245), (0.60, zw), (-0.20, zw)], [0, 0.04, 0.04, 0], 3)]
    R.append(Region(TP(sk.offset_poly(g, 0.022)), level=0.002, mat="Rust", step=0.06))
    R.append(Region(TP(g), level=-0.006, ramp=0.004, mat="Glass", ramp_mat="Rust", step=0.06, name="glass_rear"))
    seam(R, L, SV(DOOR_PATH))
    seam(R, L, TP(GATE_PATH))
    if left:                                                    # raked across the tailgate too
        gash(R, TP, (0.050, 0.640), (0.300, 1.060), 0.050, 11, 0.30)
        gash(R, TP, (0.200, 0.620), (0.405, 0.960), 0.040, 12, 0.30)
    else:
        gash(R, TP, (0.330, 0.650), (0.130, 1.000), 0.046, 13, 0.30)
    L.append(Line([(u, Z_JAW) for u in lin(MW + 0.004, U_FB, 4)], sharp=True, step=0.03))
    seam(R, L, bumper_front_path())
    seam(R, L, bumper_rear_path())
    return R, L


def sym(half):
    half = [(max(0.0, float(p[0])), float(p[1])) for p in half]
    half[0], half[-1] = (0.0, half[0][1]), (0.0, half[-1][1])
    return half + [(-x, y) for x, y in reversed(half) if x > 1e-6]


def screen(e1, e2, xs_of, r=0.05, n1=7):
    """A pane's outline between two edges y = e(x) and its sides x = xs_of(y)."""
    x1 = x2 = 0.5
    for _ in range(12):
        x1 = xs_of(e1(x1))
        x2 = xs_of(e2(x2))
    pts = [(x, e1(x)) for x in np.linspace(0.0, x1, n1)]
    pts += [(xs_of(y), y) for y in np.linspace(e1(x1), e2(x2), 7)[1:-1]]
    pts += [(x, e2(x)) for x in np.linspace(x2, 0.0, 6)]
    rr = [0.0] * len(pts)
    rr[n1 - 1] = rr[n1 + 5] = r
    return sym([(p.x, p.y) for p in sk.round_poly(pts, rr, 4, closed=False)])


def top_regions():
    R, L = [], []
    for c in sh.creases:
        L.append(Line(c, sharp=True, step=0.2))
    for i, (c, r, asp, rot) in enumerate(RUST_TOP[CUR["left"]]):
        R.append(Region(blobpoly(c, r, 180 + i + (0 if CUR["left"] else 20), asp, rot, N=26, wob=0.75), level=None, mat="Rust", step=0.05))
    for i, (c, r, asp, rot) in enumerate(CROWN[CUR["left"]]):
        w = blobpoly(c, r, 60 + i + (0 if CUR["left"] else 20), asp, rot, N=22, wob=0.62)
        R.append(Region(w, level=-0.012, ramp=0.012, mat="FleshDark", ramp_mat="Flesh", sharp=(True, False), step=0.06))
    g = screen(lambda x: sh.ycr(0, x) + 0.065, lambda x: -0.385 + 0.05 * (x / 0.8) ** 2, lambda y: sh.xB(y) - 0.075)
    R.append(Region(sk.offset_poly(g, 0.024), level=0.002, mat="Rust", step=0.06))
    R.append(Region(g, level=-0.006, ramp=0.004, mat="Glass", ramp_mat="Rust", step=0.06, name="glass_front"))
    seam(R, L, BONNET, closed=True)
    return R, L


BONNET = sym([(p.x, p.y) for p in sk.round_poly([(0.0, -2.20), (0.74, -2.20), (0.76, -1.05), (0.0, -1.05)], [0, 0.09, 0.09, 0], 3, closed=False)])
Z_BAY = 0.66        # the engine bay's floor: above the throat behind the mouth
PANELS = [
    sk.Panel("headlamp", side=sk.offset_poly(EYE, SOCKET), per_side=True, cavity=0.030, cavity_mat="FleshDark"),      # the eye with its socket; its hollow is dark flesh
    sk.Panel("jaw", side=[(-0.1, -1.0), (U_FB, -1.0), (U_FB, Z_JAW), (-0.1, Z_JAW)], cavity=None),       # no crash part: renamed below
    sk.Panel("bumper_front", side=closed_below(bumper_front_path()), cavity_mat="FleshDark"),
    sk.Panel("bumper_rear", side=closed_below(TP([(-0.20, 0.555)]) + bumper_rear_path()), cavity_mat="FleshDark"),
    sk.Panel("boot", side=TP(GATE_PATH), cavity=None),        # its hold is built below (a box: the gate stands upright)
    sk.Panel("door", side=SV([(-0.52, -1.0)] + DOOR_PATH[1:3] + [(0.40, -1.0)]), per_side=True, cavity=0.030, cavity_mat="FleshDark"),
    sk.Panel("bonnet", top=BONNET, cavity=sk.Tub(Z_BAY, 0.55, -1.90, -1.15, wall="FleshDark", floor_mat="Throat")),
]

root = cp.empty(NAME)
skin_, T = sh.build(side_regions, top_regions, PANELS)
lamps = {}
for s in "LR":
    lamps["Headlight_" + s] = [f for f in sh.tagged(s, "Headlight", "Headlight~") if sh.skin.slots[f.material_index] != "Pupil"]
    lamps["TurnFront_" + s] = sh.tagged(s, "TurnFront", "TurnFront~")
    lamps["Brake_" + s] = sh.tagged(s, "Brake", "Brake~")
    lamps["TurnRear_" + s] = sh.tagged(s, "TurnRear", "TurnRear~")
rig = cp.lamp_rig(root, lamps)
body, panes = sh.finish(root, [("glass_front", "LR", "body_glass_front"), ("glass_rear", "LR", "body_glass_rear"),
                               ("glass_side", "L", "body_glass_L"), ("glass_side", "R", "body_glass_R")])
PO = sh.panel_objs
S = cp.Surf(body, *panes, *PO.values())


def in_poly(x, y, poly):
    return bool(sk.pip(np.array([(x, y)]), sk.as_poly(poly))[0])


def where(p):
    """The crash panel a part at p sits on (bones, chains, staples, veins go with it), or None."""
    if abs(p.x) > 0.55 and -0.535 <= p.y <= 0.415 and 0.25 < p.z < 1.11:
        return "body_panel_door_" + ("L" if p.x > 0 else "R")
    if p.z > 1.0 and in_poly(p.x, p.y, BONNET):
        return "body_panel_bonnet"
    if p.y > 1.9 and p.z < Z_RB:
        return "body_panel_bumper_rear"
    return None


def split_geo(g, where):
    """Moves every connected piece of a Geo whose middle where() puts on a panel into that panel's object."""
    bm, seen, out = g.bm, set(), {}
    for f in list(bm.faces):
        if f in seen:
            continue
        comp, todo = [], [f]
        seen.add(f)
        while todo:
            x = todo.pop()
            comp.append(x)
            for v in x.verts:
                for y in v.link_faces:
                    if y not in seen:
                        seen.add(y)
                        todo.append(y)
        vs = list({v for x in comp for v in x.verts})
        key = where(sum((v.co for v in vs), Vector()) / len(vs))
        if key is None:
            continue
        t = out.setdefault(key, Geo())
        vm = {v: t.bm.verts.new(v.co) for v in vs}
        for x in comp:
            t._face([vm[v] for v in x.verts], g.slots[x.material_index], x.smooth)
            for e in x.edges:
                if not e.smooth:
                    ne = t.bm.edges.get((vm[e.verts[0]], vm[e.verts[1]]))
                    if ne:
                        ne.smooth = False
        bmesh.ops.delete(bm, geom=comp, context='FACES')
    return out


def onto_panels(parts):
    for key, t in parts.items():
        cp.merge_into(PO[key], t)
        t.bm.free()


def face(x, z, lift=0.0):
    p = side.P(abs(x), z, lift)
    return Vector((math.copysign(p.x, x) if x else 0.0, p.y, p.z))


FY = face(0.0, 0.95).y
RY = side.P(U, 0.80).y
print("face y", round(FY, 4), "tail y", round(RY, 4))

dt = Geo()
jw = Geo()          # what the lower jaw carries
st = Geo()          # the strings at the mouth's corners
bn = Geo()
ch = Geo()
fl = Geo()

MC = Vector((0.0, 0.0, 0.66))
rings = []
for back, shrink, drop in ((0.006, 1.02, 0.0), (0.060, 1.02, 0.0), (0.180, 0.90, 0.01), (0.310, 0.62, 0.02), (0.430, 0.26, 0.01)):
    ring = []
    for x, z in MOUTH:
        p = face(x, z)
        ring.append(Vector((x * shrink, p.y + back, MC.z + (z - MC.z) * shrink - drop)))
    rings.append(ring)
# MOUTH runs 17 points along the lower lip, 3 up the left corner, 17 along the upper, 3 down the right: cut at the corners' middles
N_LOW = 17
upper = [r[N_LOW + 1:-1] for r in rings]              # one corner's middle to the other's
lower = []
for k, r in enumerate(rings):
    low = [r[-2], r[-1]] + list(r[:N_LOW]) + [r[N_LOW], r[N_LOW + 1]]
    # cheeks standing up from the jaw, hidden outside the upper half until it drops
    tall, dy = ((0.200, 0.045), (0.190, 0.012), (0.150, 0.004), (0.100, 0.0), (0.050, 0.0))[k]
    a, b = low[0], low[-1]
    low = [a + Vector((-0.024, dy, tall)), a + Vector((-0.020, dy, 0.0))] + low + [b + Vector((0.020, dy, 0.0)), b + Vector((0.024, dy, tall))]
    lower.append(low)
inward = lambda c: Vector((-c.x, 0.0, MC.z - c.z)) + Vector((0.0, -0.2, 0.0))
for k, name in enumerate(("Flesh", "FleshDark", "Throat", "Throat")):
    dt.grid([upper[k], upper[k + 1]], name, inward)
    jw.grid([lower[k], lower[k + 1]], name, inward)
    for side_ in (slice(0, 4), slice(-4, None)):       # the cheeks are seen from behind too, through the cut beside the jaw
        jw.grid([[p + Vector((math.copysign(0.002, p.x), 0.0, 0.0)) for p in lower[i][side_]] for i in (k, k + 1)], "FleshDark", lambda c: -inward(c))
# dark flesh behind the cut between the jaw and the bumper's corners: no daylight through it when the mouth opens
for sx in (1, -1):
    veil = []
    for z in (0.40, 0.56, 0.72, 0.86):
        row = [side.P(u, z, -0.060 - 0.10 * max(0.0, 0.70 - z)) for u in (0.655, 0.70, 0.74, 0.80)]
        veil.append([Vector((sx * p.x, p.y, p.z)) for p in row])
    dt.grid(veil, "FleshDark", (0.3 * sx, -1.0, 0.0))
# the chin from below
jw.poly([(-0.66, FY + 0.10, 0.392), (0.66, FY + 0.10, 0.392), (0.62, JAW_HINGE[0], 0.400), (-0.62, JAW_HINGE[0], 0.400)], "FleshDark", (0, 0, -1))
dt.poly(rings[-1], "Throat", (0, -1, 0))
# the tongue hangs over the lower teeth, off the middle
jw.sweep(crv([(0.0, FY + 0.32, 0.560), (-0.02, FY + 0.18, 0.590), (-0.06, FY + 0.06, 0.565), (-0.10, FY - 0.030, 0.500), (-0.115, FY - 0.052, 0.405),
              (-0.10, FY - 0.048, 0.330)], 4),
         cp.rounded_rect(0.20, 0.042, 0.018, 2), "Flesh", up=(0, 0, 1), scale=lambda i, t: ((1.0 - 0.25 * t) * (1.0 - smooth01((t - 0.72) / 0.28) * 0.86), 1.0 - 0.45 * t))


def tooth(x, up, ln, r, out, lean, bend=0.0, N=6, steps=2):
    """One tooth of the outer rows, never like its neighbour: 'out' how far before the face its point stands."""
    sg, zr = (-1, z_up(x) + 0.010) if up else (1, z_lo(x) - 0.010)
    yr = face(x, zr).y + 0.020
    y1 = max(FY - out, Y_MIN + 0.012)
    horn(dt if up else jw, [(x, yr, zr - sg * 0.022), (x + 0.45 * lean + bend, lerp(yr, y1, 0.75), zr + sg * 0.42 * ln), (x + lean, y1, zr + sg * ln)], r, "Teeth", N=N, steps=steps, power=0.72,
         tip=0.05, flat=0.86)


rnd = random.Random(21)
UPPER = (0.09, 0.20, 0.12, 0.07, 0.26, 0.13, 0.10, 0.17, 0.08, 0.15, 0.11, 0.05, 0.22, 0.10, 0.18, 0.12, 0.08)
LOWER = (0.10, 0.19, 0.08, 0.14, 0.27, 0.10, 0.07, 0.05, 0.12, 0.23, 0.09, 0.30, 0.12, 0.17, 0.10)
for row, up in ((UPPER, True), (LOWER, False)):
    for k, ln in enumerate(row):
        x = lerp(-0.575, 0.575, k / (len(row) - 1)) + 0.030 * (rnd.random() - 0.5)
        if not up and -0.20 < x < -0.01:                                # where the tongue lies
            ln = min(ln, 0.06)
        tooth(x, up, ln * (1.0 if up else 1.05), 0.019 + 0.060 * ln + 0.004 * rnd.random(), 0.030 + 0.16 * ln * rnd.random(), 0.09 * (rnd.random() - 0.5), 0.03 * (rnd.random() - 0.5),
              N=6 if ln > 0.15 else 5, steps=3 if ln > 0.15 else 2)
for back, n, size in ((0.115, 11, 0.10), (0.225, 7, 0.095)):              # two more rows, down into the throat
    k0 = 1.0 - 0.55 * back
    for k in range(n):
        x = lerp(-0.47, 0.47, k / (n - 1)) * (1.0 - back) + 0.03 * (rnd.random() - 0.5)
        for up in (True, False):
            if not up and abs(x + 0.03) < 0.12:
                continue
            ln = size * (0.55 + 0.75 * rnd.random())
            sg = -1 if up else 1
            zr = MC.z + ((z_up(x) if up else z_lo(x)) - MC.z) * k0 - 0.03 * back
            horn(dt if up else jw, [(x, FY + back + 0.02, zr - sg * 0.012), (x, FY + back - 0.005, zr + sg * 0.5 * ln), (x + 0.02 * (rnd.random() - 0.5), FY + back - 0.012, zr + sg * ln)],
                 0.018, "Teeth", N=5, steps=1)
for sx in (1, -1):
    # fangs: their points are the foremost of the creature; the right one is broken off short
    zr = z_up(0.44) + 0.028
    if sx > 0:
        horn(dt, [(0.435, face(0.44, zr).y + 0.010, zr), (0.450, FY - 0.040, 0.755), (0.462, FY - 0.074, 0.620), (0.452, Y_MIN + 0.0013, 0.455)], 0.050, "Teeth",
             N=8, steps=3, power=0.70, tip=0.05)
    else:
        horn(dt, [(-0.435, face(0.44, zr).y + 0.010, zr), (-0.455, FY - 0.038, 0.770), (-0.470, FY - 0.060, 0.690)], 0.054, "Teeth", N=8, steps=3, power=0.42, tip=0.34)
    # gums, thick and uneven, over the roots
    for zf, seed in ((lambda x: z_up(x) + 0.006, 1), (lambda x: z_lo(x) - 0.004, 2)):
        path = [Vector((sx * x, face(x, zf(x)).y - 0.002, zf(x))) for x in lin(0.0 if sx > 0 else 0.004, 0.60, 13)]
        path[0].x = 0.0
        (dt if seed == 1 else jw).sweep(path, cp.circle(0.026, 6), "Flesh", up=(0, -1, 0),
                 scale=lambda i, t, seed=seed, sx=sx: (0.85 + 0.30 * math.sin(2.7 * i + seed) * (i > 0), 0.85 + 0.25 * math.sin(3.9 * i + 2 * seed) * (i > 0)))
    # strings of flesh still holding the corners of the jaws together
    for x0, bow, r, off in ((0.500, 0.050, 0.007, 0.03), (0.545, 0.034, 0.010, -0.025), (0.585, 0.022, 0.014, 0.010), (0.620, 0.010, 0.017, 0.0)):
        x0 += 0.008 * sx
        a, b = Vector((sx * x0, FY + 0.010, z_up(x0) - 0.004)), Vector((sx * (x0 - off), FY + 0.010, z_lo(x0 - off) + 0.004))
        st.sweep(crv([a, a.lerp(b, 0.3) + Vector((0, -0.5 * bow, 0)), a.lerp(b, 0.62) + Vector((sx * 0.012, -0.5 * bow, 0.0)), b], 2), cp.circle(r, 4), "Flesh",
                 scale=lambda i, t: (0.35 + 0.65 * abs(2 * t - 1) ** 1.6,) * 2)
    # teeth in the torn cheek
    for k in range(8):
        t = (k + 0.6) / 8.6
        c = Vector((lerp(0.700, 1.175, t), lerp(0.880, 0.940, t)))
        hw = 0.027 * math.sin(math.pi * t) ** 0.8
        sg = 1 if k % 2 else -1
        pts = [side.P(c.x, c.y + sg * (hw + 0.010), -0.004), side.P(c.x + 0.006, c.y + sg * 0.3 * hw, 0.012), side.P(c.x + 0.010, c.y - sg * (0.7 * hw + 0.006), 0.010)]
        horn(dt, [Vector((sx * p.x, p.y, p.z)) for p in pts], 0.0125 + 0.003 * rnd.random(), "Teeth", N=5, steps=1)

    # the skull coming through: a heavy brow that dives between the eyes, the cheekbone, the jaw
    def F(x, z, lift, sx=sx):
        p = side.P(x, min(z, 1.085), lift)
        return Vector((sx * p.x, p.y, z))
    bone(bn, [F(0.030, 0.925, -0.006), F(0.075, 0.990, 0.016), F(0.190, 1.036, 0.030), F(0.360, 1.066, 0.034), F(0.530, 1.106, 0.026), F(0.700, 1.140, -0.004)],
         0.040, N=8, steps=2, joints=(0.42, 0.80), swell=0.14, ends=(0.80, 1.20), up=(0, -1, 0), flat=1.22, t=(0.22, 0.60), fade=(0.30, 0.04))
    bone(bn, [F(0.130, 0.893, -0.012), F(0.260, 0.903, 0.008), F(0.430, 0.922, 0.016), F(0.590, 0.962, 0.010), F(0.720, 1.022, 0.000), F(0.830, 1.070, -0.018)],
         0.021, N=7, steps=2, joints=(0.55,), swell=0.45, ends=(0.9, 1.1), up=(0, -1, 0), flat=1.3, t=(0.20, 0.55), fade=(0.35, 0.30))
    # horns out of the brow's ends: the left whole, the right snapped
    root_ = F(0.690, 1.125, -0.030)
    whole = [root_, Vector((sx * 0.845, -2.270, 1.185)), Vector((sx * 0.965, -2.090, 1.300)), Vector((sx * 0.975, -1.880, 1.450)), Vector((sx * 0.900, -1.730, 1.610)),
             Vector((sx * 0.790, -1.690, 1.745))]
    if sx > 0:
        horn(bn, whole, 0.082, "Claw", N=8, steps=3, power=0.62, tip=0.04, knob=0.25)
    else:
        horn(bn, whole[:4], 0.082, "Claw", N=9, steps=4, power=0.34, tip=0.42, knob=0.25)
# the nose bone between the eyes, split at its end
bone(bn, [(0.0, face(0.0, 1.07).y + 0.010, 1.085), (0.0, face(0.0, 1.0).y - 0.012, 1.020), (0.004, FY - 0.020, 0.955), (0.0, FY + 0.004, 0.892)], 0.032, N=8, steps=3, ends=(1.0, 0.8),
     joints=(0.45,), swell=0.18, up=(0, -1, 0), t=(0.25, 0.60), fade=(0.30, 0.45))

for sx in (1, -1):
    c = Vector((sx * 0.46, Y_MAX - 0.027, 0.44))
    r = 0.072
    dt.lathe([(-0.36, r * 0.92), (-0.03, r), (0.0, r * 1.07), (0.0, r * 0.80), (-0.30, r * 0.74)], ["Rust", "Rust", "Rust", "Underbody"],
             c, (0, 1, 0), 12)
    dt.disc(c - Vector((0, 0.30, 0)), (0, 1, 0), r * 0.74, "Underbody", 12)
    dt.torus(c - Vector((0, 0.112, 0)), (0, 1, 0), r + 0.012, 0.012, "Chain", 12, 5)
ch.bar((-0.64, RY + 0.045, 0.610), (0.64, RY + 0.045, 0.640), 0.085, 0.055, "Rust", (0, 1, 0), 0.014)
for x in (-0.30, 0.30):
    ch.box((x - 0.035, RY - 0.02, 0.595), (x + 0.035, RY + 0.030, 0.655), "Rust")
for i, x in enumerate((-0.55, 0.0, 0.58)):
    zb = 0.625 + 0.015 * x / 0.64
    ch.torus((x, RY + 0.045, zb), (1, 0, 0), 0.064, 0.007, "Chain", 12, 4)
    end = chain(ch, [(x, RY + 0.060, zb - 0.075), (x + 0.03, RY + 0.085, 0.47), (x + 0.02, RY + 0.100, 0.38), (x + 0.06, RY + 0.105, 0.29),
                     (x + 0.05, RY + 0.100, 0.215)])
    hook(ch, end, 0.085, turn=(3.5, 0.0, 2.8)[i])

# ---- the back: one backbone from the bonnet over the roof, no two spines alike
def ridge_bone(ys, r, lift, seed):
    path = [Vector((0.0, y, S.z(0.0, y) + lift)) for y in ys]
    bone(bn, path, r, N=6, steps=1, joints=[(i + 0.5) / len(ys) for i in range(0, len(ys), 2)], swell=0.42, ends=(0.8, 1.0), up=(0, 0, 1), t=(0.30, 0.62), fade=(0.06, 0.06))


ridge_bone(list(np.linspace(-2.15, -1.08, 15)), 0.040, 0.006, 1)
ridge_bone(list(np.linspace(-0.27, 2.06, 27)), 0.052, 0.010, 2)
for y, h, lean, x in ((-2.08, 0.070, 0.10, 0.0), (-1.93, 0.115, 0.14, 0.012), (-1.76, 0.090, 0.10, -0.010), (-1.60, 0.155, 0.17, 0.008), (-1.43, 0.120, 0.13, -0.016), (-1.25, 0.185, 0.15, 0.01)):
    z = S.z(0.0, y)
    horn(bn, [(0.0, y, z), (x, y + 0.35 * lean, z + 0.62 * h), (2 * x, y + lean, z + h)], 0.034 + 0.05 * h, "Claw", N=6, steps=2, power=0.75, up=(0, 1, 0), flat=0.55)
SPINES = ((-0.18, 0.19, 0.20, 0.02), (0.04, 0.33, 0.30, -0.03), (0.22, 0.20, 0.16, 0.05), (0.42, 0.40, 0.34, 0.02), (0.60, 0.13, 0.05, 0.0), (0.80, 0.37, 0.36, -0.05),
          (1.02, 0.25, 0.22, 0.04), (1.22, 0.38, 0.40, 0.01), (1.45, 0.17, 0.16, -0.05), (1.62, 0.31, 0.36, 0.03), (1.86, 0.22, 0.30, -0.02))
for k, (y, h, lean, x) in enumerate(SPINES):               # the tallest reaches Z_MAX, the fifth is broken
    z = S.z(0.0, y)
    top = Z_MAX - 0.004 if k == 3 else min(z + h, Z_MAX - 0.02)
    broken = k == 4
    horn(bn, [(0.0, y - 0.02, z), (0.5 * x, y + 0.25 * lean, lerp(z, top, 0.55)), (x, y + lean, top)], 0.050 + 0.045 * h, "Claw", N=6, steps=3, power=0.35 if broken else 0.72,
         tip=0.45 if broken else 0.04, up=(0, 1, 0), flat=0.50)
rnd = random.Random(5)
for k in range(16):                                        # low ones either side of it
    sx = 1 if k % 2 else -1
    y = -0.10 + 0.135 * k + 0.04 * rnd.random()
    x, ln = 0.10 + 0.05 * rnd.random(), 0.08 + 0.09 * rnd.random()
    z = S.z(sx * x, y)
    horn(bn, [(sx * x, y, z - 0.01), (sx * (x + 0.35 * ln), y + 0.3 * ln, z + 0.45 * ln), (sx * (x + 0.55 * ln), y + 1.1 * ln, z + 0.85 * ln)], 0.022 + 0.06 * ln, "Claw", N=5, steps=1, power=0.8)

# ---- ribs over the torn flanks: out of the roof's edge, bowed over the hollow, back in under it
for sx in (1, -1):
    for k, y in enumerate(RIBS[sx > 0]):
        snapped = (sx > 0 and k == 2) or (sx < 0 and k == 3)
        zs = (1.700, 1.600, 1.490, 1.380, 1.285) if snapped else (1.700, 1.600, 1.480, 1.350, 1.235, 1.165)
        lifts = (-0.012, 0.026, 0.040, 0.034, 0.050) if snapped else (-0.012, 0.026, 0.038, 0.034, 0.018, -0.014)
        pts = []
        for z, l in zip(zs, lifts):
            t = (1.70 - z) / 0.53
            h = side.P(uy(y + 0.10 * math.sin(math.pi * 0.8 * t) + (0.03 if k % 2 else -0.01) * t), z, l)
            pts.append(Vector((sx * h.x, h.y, h.z)))
        if snapped:
            horn(bn, pts, 0.028, "Bone", N=6, steps=2, power=0.40, tip=0.30)
        else:
            bone(bn, pts, (0.027, 0.034, 0.022, 0.030, 0.025, 0.033, 0.021)[k], N=6, steps=2, ends=(1.0, 0.72), up=(0, 1, 0), flat=0.72, t=(0.10, 0.60), fade=(0.08, 0.30))

# ---- fingers of what sits on the roof: three a side, down over the glass, claws in the doors
def on_side(y, z, lift, sx):
    p = side.P(uy(y), z, lift)
    return Vector((sx * p.x, p.y, p.z))


for sx, hand in ((1, ((-0.30, -0.42, 1.075), (-0.06, -0.13, 0.985), (0.19, 0.22, 1.045))), (-1, ((-0.27, -0.36, 1.010), (0.00, 0.03, 1.060), (0.24, 0.31, 0.960)))):
    for k, (y0, y1, z1) in enumerate(hand):
        ye = lerp(y0, y1, 0.35)
        pts = [Vector((sx * 0.05, y0 + 0.12, S.z(sx * 0.05, y0 + 0.12) + 0.012)), Vector((sx * 0.30, y0 + 0.05, S.z(sx * 0.30, y0 + 0.05) + 0.075)),
               Vector((sx * 0.60, y0, S.z(sx * 0.60, y0) + 0.105))]
        pts += [on_side(ye, 1.64, 0.066, sx), on_side(lerp(y0, y1, 0.6), 1.44, 0.040, sx), on_side(y1, 1.25, 0.066, sx)]
        bone(bn, pts, 0.025, N=7, steps=3, joints=(0.30, 0.62, 0.95), swell=0.95, ends=(1.15, 0.85), t=(0.15, 0.62), fade=(0.12, 0.02))
        horn(bn, [pts[-1], on_side(y1 + 0.004, lerp(1.25, z1, 0.45), 0.056, sx), on_side(y1 - 0.01, z1, -0.006, sx)], 0.034, "Claw", N=6, steps=3, power=0.6, tip=0.06)

# ---- hooked thorns torn out of the flanks: groups of unlike ones, the longest reach X_MAX
for sx, thorns in ((1, ((-2.02, 1.015, 0.30, 0.10), (-1.80, 1.030, 0.42, 0.13), (-1.55, 1.010, 0.30, 0.05), (-1.33, 1.035, 0.46, 0.11), (-0.98, 1.000, 0.26, 0.05), (1.98, 1.010, 0.36, 0.12),
                        (1.72, 1.030, 0.26, 0.05), (2.10, 0.850, 0.24, 0.05))),
                   (-1, ((-1.98, 1.025, 0.40, 0.14), (-1.72, 1.005, 0.26, 0.04), (-1.52, 1.035, 0.44, 0.10), (-1.18, 1.010, 0.34, 0.07), (0.56, 1.010, 0.34, 0.10), (0.74, 0.985, 0.24, 0.03),
                         (1.80, 1.020, 0.40, 0.12), (2.06, 0.900, 0.30, 0.08)))):
    for k, (y, z, ln, rise) in enumerate(thorns):
        xb = S.x(y, z, sx, default=0.98)
        xm = S.x(y + 0.45 * ln, z + 0.35 * rise, sx, default=xb)
        xt = X_MAX - 0.003 if k == 1 else min(S.x(y + ln, z + rise, sx, default=xb) + 0.040, X_MAX - 0.006)
        horn(bn, [(sx * (xb - 0.016), y, z), (sx * min(xm + 0.030, X_MAX - 0.012), y + 0.45 * ln, z + 0.30 * rise), (sx * xt, y + ln, z + rise)], 0.018 + 0.062 * ln, "Claw", N=6, steps=2, power=0.62,
             tip=0.04, up=(0, 0, 1), flat=0.55)
    # two talons a side hold each front wheel's opening
    for a, ln in ((62, 0.20), (100, 0.25), (134, 0.18)):
        ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
        q = [(uAF + rr * ca, WR + rr * sa) for rr in (0.60, 0.60 - 0.45 * ln, 0.60 - 0.80 * ln)]
        p = [side.P(q[0][0], q[0][1], -0.010), side.P(q[1][0], q[1][1], 0.036), side.P(q[2][0], q[2][1], 0.004)]
        horn(bn, [Vector((sx * v.x, v.y, v.z)) for v in p], 0.030, "Claw", N=6, steps=2, power=0.7, flat=0.8)
for k, (x1, z1, y0) in enumerate(((-0.62, 0.10, 2.10), (-0.40, 0.02, 2.14), (-0.13, 0.13, 2.12), (0.10, -0.01, 2.14), (0.33, 0.09, 2.10), (0.60, 0.05, 2.12))):          # the rearmost points of the creature
    x0 = 0.78 * x1
    z0 = S.z(x0, y0)
    horn(bn, [(x0, y0, z0 - 0.02), (0.92 * x1, 2.31, z0 + 0.55 * z1 + 0.05), (x1, Y_MAX - (0.0015 if k == 2 else 0.02), z0 + z1 + 0.02)], 0.050, "Claw", N=6, steps=2, power=0.72,
         up=(0, 0, 1), flat=0.70)

# ---- something else looks out through the windscreen
for x, y, r in ((0.30, -0.66, 0.030), (0.40, -0.72, 0.021), (0.24, -0.76, 0.016), (0.37, -0.60, 0.014), (0.47, -0.63, 0.017), (0.33, -0.80, 0.012)):
    p, n = skin(S, 'top', x, y)
    dt.lathe([(-0.004, 0.0), (-0.004, r * 1.25), (0.006, r * 1.05), (0.006, 0.92 * r)], "FleshDark", p, n, 10)
    dt.lathe([(0.004, 0.92 * r), (0.010, 0.60 * r), (0.013, 0.0)], "EyeLens", p, n, 10)
    slit = Vector((0, 0, 1)) - n * n.z
    slit.normalize()
    across = n.cross(slit)
    q = p + n * 0.0145
    dt.poly([q - slit * 0.62 * r, q - across * 0.16 * r, q + slit * 0.62 * r, q + across * 0.16 * r], "Pupil", n)

# ---- what is left of the hearse's chains: one torn off end a side
for sx in (1, -1):
    def flank(y, z, sx=sx):
        return Vector((sx * min(S.x(y, z, sx, default=1.0) + 0.022, X_MAX - 0.0290), y, z))
    y0, z1 = (0.52, 0.52) if sx > 0 else (-0.80, 0.56)
    end = chain(ch, [flank(y0 + 0.03 * s, lerp(0.965, z1, s)) for s in lin(0.0, 1.0, 5)], ref=(sx, 0, 0), steps=1)
    hook(ch, end, 0.085, turn=math.pi / 2)

# ---- veins: rooted in the face, over the bonnet and up the windscreen; and out of the torn flanks
VEIN_TO["where"] = where
rnd = random.Random(44)
for k, x0 in enumerate((-0.60, -0.36, -0.16, 0.14, 0.33, 0.57)):
    x, pts = x0, []
    for i in range(12):
        pts.append((x, -2.12 + 0.155 * i))
        x = clamp(x + (rnd.random() - 0.5) * 0.15 + 0.012 * (1 if x0 > 0 else -1), -0.70, 0.70)
        if abs(x) < 0.10:
            x = math.copysign(0.10, x0)
    n = (12, 8, 11, 9, 12, 8)[k]
    vein(fl, S, 'top', pts[:n], 0.0195 - 0.0011 * k, steps=2, taper=0.75)
    for i, sg in ((2, 1), (5, -1)):
        x, y = pts[i]
        vein(fl, S, 'top', [(x, y), (x + sg * 0.06, y + 0.08), (x + sg * 0.10, y + 0.19), (clamp(x + sg * 0.17, -0.80, 0.80), y + 0.27)], 0.0105 - 0.0004 * k, steps=2, taper=0.75)
for sx, roots in ((1, ((0.72, 1.24, -0.10), (0.98, 1.22, 0.06), (1.30, 1.22, -0.04), (1.66, 1.23, 0.10), (1.90, 1.26, 0.08))),
                  (-1, ((1.04, 1.24, -0.16), (1.24, 1.22, -0.05), (1.52, 1.22, 0.05), (1.86, 1.24, 0.12)))):
    for i, (y, z, dy) in enumerate(roots):
        b = 0.035 * math.sin(2.1 * i + sx)
        vein(fl, S, 'side', [(y, z), (y + 0.35 * dy + b, z - 0.09), (y + 0.6 * dy - b, z - 0.18), (y + dy + b, z - 0.29)], 0.0165 - 0.0008 * i, sx, steps=2, taper=0.75)
        vein(fl, S, 'side', [(y + 0.35 * dy + b, z - 0.09), (y + 0.35 * dy + b + 0.05, z - 0.15), (y + 0.35 * dy + b + 0.06, z - 0.24)], 0.0095, sx, steps=2, taper=0.75)

for g_ in (bn, ch, dt, jw, st):       # nothing outside the box the game measures
    for v in g_.bm.verts:
        v.co.x, v.co.y = clamp(v.co.x, -X_MAX, X_MAX), clamp(v.co.y, Y_MIN - 0.001, Y_MAX)
onto_panels(split_geo(bn, where))
onto_panels(split_geo(ch, where))
onto_panels(VEIN_TO["geos"])
dt.to_object("body_details", body)
st.to_object("body_strings", body)
jaw = PO["body_panel_jaw"]
cp.merge_into(jaw, jw)
jaw.name = jaw.data.name = "body_jaw"
cp.PROTECT[cp.PROTECT.index("body_panel_jaw")] = "body_jaw"
bn.to_object("body_bones", body)
fl.to_object("body_flesh", body)
ch.to_object("body_chains", body)

# under the bonnet: a heart in a fleshy bay, its arteries running into the bay's walls
eg = Geo()
xe, ye0, ye1 = 0.34, -1.86, -1.24
ztop = min(t_low(x, y) for x in lin(-xe, xe, 7) for y in lin(ye0, ye1, 7)) - 0.012 - 0.040
cp.engine(eg, (-xe, ye0, Z_BAY), (xe, ye1, ztop), layout="heart", mats={"block": "Flesh", "cover": "FleshDark", "hose": "Vein"})
hc = Vector((0.0, 0.5 * (ye0 + ye1), Z_BAY + 0.45 * (ztop - Z_BAY)))
eg.tube(crv([hc + Vector((0.02, 0.05, 0.12)), (0.06, -1.42, ztop - 0.02), (0.10, -1.24, ztop - 0.05), (0.11, -1.225, Z_BAY + 0.12)], 3), 0.034, "Flesh", 8,
        scale=lambda i, t: (1.0 - 0.3 * t,) * 2)
for sx in (1, -1):
    eg.tube(crv([hc + Vector((sx * 0.10, -0.08, 0.02)), (sx * 0.30, -1.80, Z_BAY + 0.12), (sx * 0.44, -1.84, Z_BAY + 0.045)], 3), 0.016, "Vein", 6)
    eg.tube(crv([hc + Vector((sx * 0.12, 0.10, -0.04)), (sx * 0.34, -1.30, Z_BAY + 0.05), (sx * 0.44, -1.235, Z_BAY + 0.045)], 3), 0.013, "Vein", 6)
eg.to_object("body_engine", body)

# behind the tailgate: the hold, a box wider and taller than the opening so its rim hides behind the skin
hg = Geo()
xh, y0h, y1h, z0h, z1h = 0.50, 1.76, RY - 0.035, 0.525, 1.17
hg.poly([(-xh, y0h, z0h), (xh, y0h, z0h), (xh, y1h, z0h), (-xh, y1h, z0h)], "Throat", (0, 0, 1))
hg.poly([(-xh, y0h, z1h), (xh, y0h, z1h), (xh, y1h, z1h), (-xh, y1h, z1h)], "FleshDark", (0, 0, -1))
hg.poly([(-xh, y0h, z0h), (xh, y0h, z0h), (xh, y0h, z1h), (-xh, y0h, z1h)], "FleshDark", (0, 1, 0))
for sx in (1, -1):
    hg.poly([(sx * xh, y0h, z0h), (sx * xh, y1h, z0h), (sx * xh, y1h, z1h), (sx * xh, y0h, z1h)], "FleshDark", (-sx, 0, 0))
hg.to_object("body_hold", body)

ul = Geo()
wells = []
for uc, yc, rag in ((uAF, YA_F, RAG_F), (uAR, YA_R, RAG_R)):
    rim = [side.P(uc + dy, WR + dz, 0.020) for dy, dz in rag[2:-3] if dz > -0.05]
    wells.append((rim, (yc, WR)))
sh.underside(ul, wells, 0.60, 0.34, mat="FleshDark")
u = Geo()
u.both(ul)
ul.bm.free()
for ya in (YA_F, YA_R):
    u.cyl((-0.80, ya, WR), (0.80, ya, WR), 0.036, "Chassis", 8)
    for sx in (1, -1):
        u.cyl((sx * 0.66, ya + 0.07, 0.83), (sx * 0.73, ya + 0.02, WR + 0.03), 0.024, "Rust", 8)
        u.tube(crv([(sx * 0.63, ya - 0.15, 0.80), (sx * 0.67, ya - 0.10, 0.62), (sx * 0.74, ya - 0.03, WR + 0.02)], 3), 0.017, "Flesh", 6)
        u.tube(crv([(sx * 0.62, ya + 0.20, 0.74), (sx * 0.66, ya + 0.13, 0.58), (sx * 0.75, ya + 0.04, WR)], 3), 0.014, "FleshDark", 6)
u.ball((0.0, YA_R, WR), 0.11, "Chassis", 10, 5)
u.to_object("body_under", body)

W = 0.256                # with the side walls' bulge the tyre is 0.28 wide, as it was
RIM = 0.20
af = cw.flange_a(W)
wheel = dict(R=WR, W=W, rim_R=RIM, N=28, lip=0.016, barrel_drop=0.030, valve=False,
             tyre=dict(grooves=0, crown=0.006, bulge=0.012),
             face=[dict(kind="disc", prof=[(af - 0.050, 0.040), (af - 0.050, 0.095), (af - 0.030, 0.120), (af - 0.030, 0.168), (af - 0.012, RIM - 0.012)],
                        th=0.008, mat="Rim", wall="RimShade", holes=dict(n=5, shape="trap", r0=0.124, r1=0.164, w0=0.020, w1=0.032, fillet=0.006)),
                   dict(kind="ring", prof=[(af - 0.052, 0.062), (af - 0.040, 0.058), (af - 0.020, 0.036), (0.136, 0.0)], mat="Claw", N=6),
                   dict(kind="lugs", n=5, r=0.076, a=af - 0.052, mat="Chain", size=0.012, h=0.016, phase=18.0)])
cw.add_wheels(root, wheel, wheel, WX, WX, YA_F, YA_R)

cp.empty("HoodCamera", root).location = HOOD_CAMERA

# ---- one texture: horns and bones by GRAIN, flesh and rust by where they are, the rest one square a colour
KEPT = ("CarPaint", "Glass", "EyeLens", "TailLens", "TurnLens", "Tire", "Rim")
HORNED = {"Bone": "bone", "Teeth": "teeth", "Claw": "claw"}
DRAWN = {"Flesh": "flesh", "FleshDark": "fleshdark", "Rust": "rust"}
kd = KDTree(len(GRAIN))
for i, (p, _s, _t) in enumerate(GRAIN):
    kd.insert(p, i)
kd.balance()
shared_to_atlas = cg.to_atlas
cg.KEEP.update({n: n for n in KEPT})
cg.KEEP["RimShade"] = cg.KEEP["RimDark"] = "Trim_Atlas"


def to_atlas(ob, wheel, dial=None):
    me = ob.data
    names = [m.name for m in me.materials]
    drawn = {}
    for p in me.polygons:
        n = names[p.material_index]
        co = [me.vertices[i].co for i in p.vertices]
        at = None
        if n in HORNED:
            hit = [kd.find(c) for c in co]
            if all(h[2] < 0.006 for h in hit):
                at = ATLAS.horn_uv(HORNED[n], [GRAIN[h[1]][1:] for h in hit])
        elif n in DRAWN:
            at = ATLAS.box_uv(DRAWN[n], co, p.normal)
        if at:
            drawn[p.index] = at
    shared_to_atlas(ob, wheel, dial)
    uv = me.uv_layers[0].data
    final = [m.name for m in me.materials]
    for p in me.polygons:                    # what has no picture shares one place, or every face would keep its own vertices
        if final[p.material_index] not in ("Trim_Atlas", "Tire"):
            for li in p.loop_indices:
                uv[li].uv = (0.0, 0.0)
    for k, at in drawn.items():
        for li, q in zip(me.polygons[k].loop_indices, at):
            uv[li].uv = q


cg.to_atlas = to_atlas
cg.finish(root, rig, NAME, OUT, (WR, W, RIM),
          panels=("bumper_front", "bumper_rear", "bonnet", "boot", "door_L", "door_R", "headlamp_L", "headlamp_R"))
if os.environ.get("JAW"):
    a_ = math.radians(float(os.environ["JAW"]))
    h_ = Vector((0.0, *JAW_HINGE))
    from mathutils import Matrix
    for v in jaw.data.vertices:
        v.co = h_ + Matrix.Rotation(a_, 3, 'X') @ (v.co - h_)
    k_ = 1.0 + 0.45 * math.sin(a_) / 0.29
    for v in bpy.data.objects["body_strings"].data.vertices:
        v.co.z = STRINGS_TOP + (v.co.z - STRINGS_TOP) * k_
cg.save(OUT)
